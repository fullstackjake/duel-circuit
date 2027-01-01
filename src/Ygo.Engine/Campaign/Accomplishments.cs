using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ygo.Engine.Data;

namespace Ygo.Engine.Campaign
{
    /// <summary>What an entry is counted over. <see cref="Event"/>: a screen event finds it (<see cref="Accomplishments.Raise"/>), not a duel; hidden entries only.</summary>
    public enum AccScope { Duel, Day, Week, Career, Event }

    /// <summary>The kind of duel a counted result came from (data's <c>mode:</c> names: the lower-case name).</summary>
    public enum CareerMode { Circuit, Tag, Guest, Cup, Final, Locals, Ladder, Alley, Bracket, Road, Weekend, Capsule }

    /// <summary>How a counted duel ended: naturally (LP, deck-out...), at the alley's turn cap, by a Yata-lock, conceded, or left mid-way.</summary>
    public enum DuelEnd { Natural, TurnCap, YataLock, Conceded, Left }

    /// <summary>A counted duel's facts the Career needs beside its <see cref="DuelStats"/>, built by whoever settles the duel.</summary>
    public sealed class DuelContext
    {
        public CareerMode Mode;
        public DuelEnd End;
        /// <summary>0 you, 1 them, 2 a draw.</summary>
        public int Winner;
        /// <summary>Character ids; tag: the lead opponent and your partner.</summary>
        public string Opponent = "", Partner = "";
        /// <summary>Loaner: a loaner, lent or rental deck.</summary>
        public bool Tag, Loaner;
        public string DeckName = "";
        /// <summary>Base codes, for the deck table and Many Hands (the caller resolves them).</summary>
        public IReadOnlyList<uint> MainDeck = Array.Empty<uint>();
        /// <summary>Your Extra Deck, base codes (<c>decksigs</c>); empty: none, or unknown.</summary>
        public IReadOnlyList<uint> ExtraDeck = Array.Empty<uint>();
        /// <summary>An opponent's scouting report was opened today (<see cref="Secrets.ScoutedToday"/>; tag: either opponent's).</summary>
        public bool Scouted;
        /// <summary>With no <see cref="MainDeck"/> (a duel left mid-way): the played main's <see cref="CareerStats.Hash"/>, for Deck
        /// Whisperer's run (<see cref="LiveDuel.MainHash"/>); 0: not known.</summary>
        public uint MainHash;
        /// <summary><see cref="MainHash"/> is your own deck's though <see cref="Loaner"/> is set (your partner's deck was the loaner):
        /// the run counts it, nothing else changes. Set by <see cref="LiveDuels.Settle"/>.</summary>
        internal bool OwnMain;
        /// <summary>The recorded result; null for the Road and settled alley stakes.</summary>
        public DuelReward? Reward;
        public DateTime When = DateTime.Now;
        /// <summary>Losses in a row at this match before this duel; -1: none known.</summary>
        public int LostRun = -1;
        /// <summary>The <c>bigevent</c> flag (CALENDAR-SPEC 7.2): set by the caller for a Locals title, a Library cup cleared by this
        /// win, or a Ladder rung first climbed.</summary>
        public bool BigEvent;
        /// <summary>A circuit's last match (<see cref="CareerMode.Circuit"/>).</summary>
        public bool Boss;
        /// <summary>The opponent's main deck, base codes; tag: the lead's; empty: unknown.</summary>
        public IReadOnlyList<uint> TheirMain = Array.Empty<uint>();
        /// <summary>You were given the choice (the toss won, or the series' loser) and chose to go second.</summary>
        public bool ChoseSecond;
        /// <summary>Set by <see cref="Accomplishments.AfterDuel"/>: this duel is counted; a second call with it counts nothing. Not saved.</summary>
        internal bool Counted;

        /// <summary>DuelRunner.Result.Reason as the Career's end (0 or any core reason: Natural).</summary>
        public static DuelEnd EndOf(int runnerReason) => runnerReason switch
        {
            DuelRunner.ReasonConceded => DuelEnd.Conceded,
            DuelRunner.ReasonTurnCap => DuelEnd.TurnCap,
            DuelRunner.ReasonYataLock => DuelEnd.YataLock,
            _ => DuelEnd.Natural,
        };
    }

    /// <summary>One reward: dp, tokens, title, poster, album, scene, keepsake, back, tint or recipe; <see cref="Amount"/> for dp and tokens, <see cref="Code"/> and
    /// <see cref="Rarity"/> for a keepsake, <see cref="Id"/> for the rest.</summary>
    public sealed class AccReward
    {
        public string Kind = "", Id = "";
        public int Amount;
        /// <summary>A keepsake: reward's card and rarity (its <see cref="Id"/> stays "").</summary>
        public uint Code;
        public Rarity Rarity;
        public override string ToString() => Kind == "dp" || Kind == "tokens" ? $"{Kind}:{Amount}"
            : Kind == "keepsake" ? $"{Kind}:{Code}:{RarityWord(Rarity)}" : $"{Kind}:{Id}";

        /// <summary>The rarity words a keepsake: reward takes.</summary>
        internal static readonly IReadOnlyDictionary<string, Rarity> RarityWords = new Dictionary<string, Rarity>
        {
            ["common"] = Rarity.Common, ["rare"] = Rarity.Rare, ["super"] = Rarity.SuperRare, ["ultra"] = Rarity.UltraRare, ["secret"] = Rarity.SecretRare,
        };

        private static string RarityWord(Rarity rarity) => RarityWords.Where(w => w.Value == rarity).Select(w => w.Key).FirstOrDefault() ?? rarity.ToString();
    }

    /// <summary>One entry of campaign/accomplishments.txt.</summary>
    public sealed class AccDef
    {
        public string Id = "", Name = "", Text = "", Count = "", HiddenHint = "", HiddenWhere = "";
        /// <summary>How many players are expected to find it: "most", "curious" or "few"; hidden entries only.</summary>
        public string Find = "";
        /// <summary>The data gave it a <c>find:</c> line (for the problems).</summary>
        internal bool FindSet;
        public AccScope Scope;
        public bool Tag, Hidden;
        public IReadOnlyList<string> Need = Array.Empty<string>();
        public IReadOnlyList<int> Tiers = Array.Empty<int>();
        /// <summary>Duel scope: one group (the first earning). Career: one group per tier.</summary>
        public IReadOnlyList<IReadOnlyList<AccReward>> Pays = Array.Empty<IReadOnlyList<AccReward>>();
        public IReadOnlyList<AccReward> Repeat = Array.Empty<AccReward>();
        public IReadOnlyList<string> Days = Array.Empty<string>();
        /// <summary>Whether it has a repeat reward (repeat pay counts it as eligible).</summary>
        public bool Repeats => Repeat.Count > 0;
        /// <summary>Its own repeat amount (the <c>repeat: dp:</c> reward), 0 when it has none.</summary>
        public int RepeatDp => Repeat.Where(r => r.Kind == "dp").Sum(r => r.Amount);
    }

    public sealed class TitleDef { public string Id = "", Text = ""; }

    /// <summary>
    /// The repeat pay's numbers (the data's <c>rule:</c> lines): <see cref="Unit"/> is the step every <c>repeat: dp:</c> amount is a
    /// multiple of and the cap rounds down to; <see cref="Slots"/> how many repeats a win can pay; <see cref="Share"/> the cap as a
    /// part of the win's DP (1: the whole win, 2: half).
    /// </summary>
    public sealed class AccRules { public int Unit = 25, Slots = 4, Share = 1; public bool RepeatRematches = true; }

    /// <summary>One thing a duel earned: a first-time (<see cref="First"/>), a repeat, or a career tier (<see cref="Tier"/> &gt; 0).</summary>
    public sealed class AccEarned
    {
        public AccDef Def = new AccDef();
        public int Tier;
        public bool First, Backfill;
        public List<AccReward> Rewards = new List<AccReward>();
    }

    /// <summary>What one <see cref="Accomplishments.AfterDuel"/> (or <see cref="Accomplishments.Backfill"/>) counted and paid.</summary>
    public sealed class CareerResult
    {
        /// <summary>First-times, repeats (First false) and tiers, in that order; then the challenges this duel paid (Stage 2:
        /// First true, Tier 0, Def.Scope Day or Week, rewards the dp actually paid, none when the week cap left nothing).</summary>
        public List<AccEarned> Earned = new List<AccEarned>();
        /// <summary>The secrets this result found: <see cref="Earned"/> where Def.Hidden and (First or Tier &gt; 0).</summary>
        public IReadOnlyList<AccEarned> Finds => Earned.Where(e => e.Def.Hidden && (e.First || e.Tier > 0)).ToList();
        public int FirstDp, RepeatDp, CareerDp, BackfillDp;
        /// <summary>Calendar DP paid by this result (CALENDAR-SPEC 7.3): daily challenges and weekly challenges settled. Each one paid
        /// is also in <see cref="Earned"/> (First true, its rewards the dp actually paid; none when the week cap was reached).</summary>
        public int DayDp, WeekDp;
        /// <summary>Day and week challenges this duel met (paid now, or held until the duel minimum is reached).</summary>
        public List<AccDef> ChallengesMet = new List<AccDef>();
        /// <summary>Card Tokens paid: the tokens: rewards of the first-times and tiers earned.</summary>
        public int Tokens => Earned.Where(e => e.First || e.Tier > 0).SelectMany(e => e.Rewards).Where(r => r.Kind == "tokens").Sum(r => r.Amount);
        /// <summary>Keys of 3.3 that this duel set.</summary>
        public List<string> NewBests = new List<string>();
        /// <summary>Story triggers of 4.5: "scorebook", "accomplish:&lt;id&gt;", "careertrophy", "careerbackfill", and after a save's
        /// first find <see cref="Secrets.FirstEvent"/>.</summary>
        public List<string> Events = new List<string>();
        /// <summary>Added: the scenes a <c>scene:</c> reward asks to play (story.txt scene ids; none in the shipped data).</summary>
        public List<string> Scenes = new List<string>();
        public int Dp => FirstDp + RepeatDp + CareerDp + BackfillDp + DayDp + WeekDp;
    }

    /// <summary>
    /// Accomplishments (docs/dev/CAREER-SPEC-2026-12-01.md): the data (campaign/accomplishments.txt), the rules (first-time pay,
    /// repeat pay, career tiers, the streak, Many Hands, the back-fill) and the one entry point after a duel settles,
    /// <see cref="AfterDuel"/>, called outside every record method. Every DP move is <see cref="Profile.Earn"/> with one of the six
    /// accomplish kinds; tokens are the tiers' (and any reward's) <c>profile.Tokens += n</c>; no EXP. Day and week entries are the
    /// week calendar's daily and weekly challenges (docs/dev/CALENDAR-SPEC-2026-12-01.md 7): they never pay or list while no
    /// calendar runs (<see cref="NullCalendar"/>) or its schedule sets no challenge rules, never enter <see cref="CareerStats.Earned"/>
    /// (their records are <see cref="CareerStats.DayAccs"/> and <see cref="CareerStats.WeekAccs"/>) and are never back-filled.
    /// </summary>
    public sealed class Accomplishments
    {
        public const string FileName = "accomplishments.txt";
        /// <summary>The Seen key a career poster waits for in the Locker: written the tier before the poster's.</summary>
        public const string PosterSeenPrefix = "career-poster:";
        public const int NameMax = 32, TextMax = 70, TitleMax = 22;

        /// <summary>No data: nothing counts as earned, nothing pays (results are still counted).</summary>
        public static readonly Accomplishments Empty = new Accomplishments();

        private readonly List<AccDef> _all = new List<AccDef>();
        private readonly List<TitleDef> _titles = new List<TitleDef>();
        private readonly List<Poster> _posters = new List<Poster>();
        private readonly List<string> _problems = new List<string>();

        public IReadOnlyList<AccDef> All => _all;
        public IReadOnlyList<TitleDef> Titles => _titles;
        public IReadOnlyList<Poster> Posters => _posters;
        public AccRules Rules { get; } = new AccRules();
        public IReadOnlyList<string> Problems => _problems;
        /// <summary>What secret conditions and rewards read beyond the save and the duel (read when a check runs, not at parsing).</summary>
        public SecretFacts Facts { get; set; } = new SecretFacts();

        private Accomplishments() { }

        public AccDef? Find(string id) => _all.FirstOrDefault(a => a.Id == id);

        // ---- The data ----------------------------------------------------------------------------------

        private static readonly string[] Weekdays = { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };
        private static readonly string[] Modes = Enum.GetNames(typeof(CareerMode)).Select(n => n.ToLowerInvariant()).ToArray();
        private static readonly string[] Flags = { "won", "second", "tag", "own", "newdeck", "revenge", "bigevent", "boss", "boxdeck", "starterdeck", "gemfinish", "ngplus", "firsttry", "scouted", "tpack" };
        /// <summary>The <see cref="Flags"/> only secrets read.</summary>
        private static readonly string[] SecretFlags = { "boss", "boxdeck", "starterdeck", "gemfinish", "ngplus", "firsttry", "scouted", "tpack" };
        private static readonly string[] RewardKinds = { "dp", "tokens", "title", "poster", "album", "scene", "keepsake", "back", "tint", "recipe" };
        private static readonly string[] FindWords = { "most", "curious", "few" };
        /// <summary>Per-duel keys <see cref="Met"/> reads itself, not <see cref="DuelStats.Value"/> (the <see cref="DuelContext"/>'s, <see cref="DuelTally.FinisherTheirs"/>, the save's deck run and partner table, and the deck's age and signatures from the <see cref="Facts"/>), for secrets only.</summary>
        private static readonly string[] ContextKeys = { "lostrun", "decksize", "theirs", "mirror", "deckrun", "partnerduels", "deckage", "decksigs" };

        /// <summary>Reads campaign/accomplishments.txt from <paramref name="campaignDir"/> (none there: <see cref="Empty"/>) and makes its
        /// posters <see cref="Campaign.Posters.CareerPosters"/>.</summary>
        public static Accomplishments Load(string campaignDir, Func<string, bool>? sceneExists = null)
        {
            var path = Path.Combine(campaignDir, FileName);
            var data = File.Exists(path) ? Parse(File.ReadAllText(path), sceneExists) : Empty;
            Campaign.Posters.CareerPosters = data._posters.Count > 0 ? (Func<Profile, IEnumerable<Poster>>)(p => data._posters) : null;
            return data;
        }

        /// <summary>Parses the data (format: the file's header, spec 5.1). Problems go to <see cref="Problems"/>; it never throws.</summary>
        public static Accomplishments Parse(string text, Func<string, bool>? sceneExists = null)
        {
            var data = new Accomplishments();
            try { data.Read(text, sceneExists); }
            catch (Exception ex) { data._problems.Add("unreadable: " + ex.Message); }
            return data;
        }

        private void Read(string text, Func<string, bool>? sceneExists)
        {
            AccDef? current = null;
            var need = new List<string>();
            List<int>? tiers = null;
            List<IReadOnlyList<AccReward>>? pays = null;
            var seen = new HashSet<string>();
            var posterRefs = new List<(AccDef def, string id)>();
            var titleRefs = new List<(AccDef def, string id)>();
            var rulesSeen = new HashSet<string>();
            bool countSet = false, daysSet = false, dropCurrent = false, scopeKnown = true;

            void Close()
            {
                if (current == null) return;
                var d = current;
                d.Need = need.ToList();
                d.Tiers = tiers ?? new List<int>();
                d.Pays = pays ?? new List<IReadOnlyList<AccReward>>();
                if (d.Name.Length == 0) _problems.Add($"{d.Id}: no name");
                if (d.Name.Length > NameMax) _problems.Add($"{d.Id}: name over {NameMax} characters");
                if (d.Text.Length == 0) _problems.Add($"{d.Id}: no text:");
                if (d.Text.Length > TextMax) _problems.Add($"{d.Id}: text over {TextMax} characters");
                if (d.Scope == AccScope.Career)
                {
                    if (!countSet || d.Count.Length == 0) _problems.Add($"{d.Id}: count: missing");
                    if (d.Tiers.Count == 0) _problems.Add($"{d.Id}: tiers: missing");
                    for (int i = 1; i < d.Tiers.Count; i++)
                        if (d.Tiers[i] <= d.Tiers[i - 1]) { _problems.Add($"{d.Id}: tiers not ascending"); break; }
                    if (d.Tiers.Count > 0 && d.Tiers[0] <= 0) _problems.Add($"{d.Id}: a tier must be above 0");
                    if (d.Pays.Count != d.Tiers.Count) _problems.Add($"{d.Id}: {d.Tiers.Count} tiers but {d.Pays.Count} pays: groups");
                    if (d.Need.Count > 0) _problems.Add($"{d.Id}: need: on a career entry");
                }
                else
                {
                    if (countSet) _problems.Add($"{d.Id}: count: on {AScope(d.Scope)} entry");
                    if (tiers != null) _problems.Add($"{d.Id}: tiers: on {AScope(d.Scope)} entry");
                    if (d.Pays.Count != 1) _problems.Add($"{d.Id}: {AScope(d.Scope)} entry pays one group");
                    if (d.Need.Count == 0) _problems.Add($"{d.Id}: need: missing");
                }
                if (d.Repeat.Count > 0 && d.Scope != AccScope.Duel) _problems.Add($"{d.Id}: repeat: on {AScope(d.Scope)} entry");
                // A card: stunt (ECONOMY-TARGETS 4): your own deck's plays in a duel you won.
                if (d.Scope != AccScope.Event && d.Need.Any(IsCardCheck))   // an event entry's is reported below
                {
                    if (d.Scope != AccScope.Duel) _problems.Add($"{d.Id}: card: on a {Scope(d.Scope)} entry (duel entries only)");
                    if (!d.Need.Contains("won") || !d.Need.Contains("own")) _problems.Add($"{d.Id}: a card: entry needs won and own");
                }
                // A challenge pays calendar DP under the week cap: one dp: reward and nothing else.
                if ((d.Scope == AccScope.Day || d.Scope == AccScope.Week) && d.Pays.Count == 1 && (d.Pays[0].Count != 1 || d.Pays[0][0].Kind != "dp"))
                    _problems.Add($"{d.Id}: a {Scope(d.Scope)} entry pays one dp: reward only");
                if (d.Scope == AccScope.Day && !daysSet) _problems.Add($"{d.Id}: a day entry needs days:");
                if (d.Scope != AccScope.Day && daysSet) _problems.Add($"{d.Id}: days: on {AScope(d.Scope)} entry");
                foreach (var check in d.Need)
                    if (IdCheck(check, out var word, out var ids) && word == "found" && ids.Length == 1 && ids[0] == d.Id) _problems.Add($"{d.Id}: {check} names its own entry");
                if (d.Hidden && d.Find.Length == 0) _problems.Add($"{d.Id}: a hidden entry needs find: {string.Join(", ", FindWords)}");
                if (!d.Hidden && d.FindSet && d.Scope != AccScope.Event) _problems.Add($"{d.Id}: find: on an entry that isn't hidden");
                // A challenge can be met by several duels, so what only one duel's facts can answer has no place in it.
                if (d.Scope == AccScope.Day || d.Scope == AccScope.Week)
                    foreach (var check in d.Need.Where(c => IsSecretCheck(c) && CheckProblem(c) == null)) _problems.Add($"{d.Id}: {check} on a {Scope(d.Scope)} entry");
                if (d.Scope == AccScope.Event) CloseEvent(d);
                // A day or week entry's event: is reported above, a career entry's need: too.
                else if (d.Scope == AccScope.Duel && scopeKnown)
                    foreach (var check in d.Need.Where(c => IsEventCheck(c) && CheckProblem(c) == null)) _problems.Add($"{d.Id}: {check} on a duel entry (event entries only)");
                if (d.Scope != AccScope.Career) ReportImpossible(d);
                if (d.Hidden && d.Pays.Any(g => g.Any(r => r.Kind == "dp"))) _problems.Add($"{d.Id}: a hidden entry pays no dp:");
                if (d.Hidden && d.Scope != AccScope.Event && d.Repeat.Any(r => r.Kind == "dp")) _problems.Add($"{d.Id}: a hidden entry has no repeat: dp:");
                foreach (var group in d.Pays)
                    foreach (var r in group)
                    {
                        if (r.Kind == "poster") posterRefs.Add((d, r.Id));
                        if (r.Kind == "title") titleRefs.Add((d, r.Id));
                        if (r.Kind == "scene" && sceneExists != null && !sceneExists(r.Id)) _problems.Add($"{d.Id}: scene:{r.Id} isn't in story.txt");
                    }
                if (!dropCurrent) _all.Add(d);
                current = null;
                dropCurrent = false;
            }

            int lineNo = 0;
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int colon = line.IndexOf(':');
                if (colon <= 0) { _problems.Add($"line {lineNo}: not a \"key: value\" line"); continue; }
                var key = line.Substring(0, colon).Trim();
                var value = line.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "rule":
                        ReadRule(value, lineNo, rulesSeen);
                        break;
                    case "title":
                    {
                        var f = value.Split('|').Select(s => s.Trim()).ToArray();
                        if (f.Length != 2 || f[0].Length == 0 || f[1].Length == 0) { _problems.Add($"line {lineNo}: title: <id> | <text>"); break; }
                        if (!ValidId(f[0])) { _problems.Add($"title {f[0]}: an id is lower-case letters, digits and - only (not loaded)"); break; }
                        if (_titles.Any(t => t.Id == f[0])) _problems.Add($"title {f[0]}: duplicate id");
                        if (f[1].Length > TitleMax) _problems.Add($"title {f[0]}: text over {TitleMax} characters");
                        _titles.Add(new TitleDef { Id = f[0], Text = f[1] });
                        break;
                    }
                    case "poster":
                    {
                        var f = value.Split('|').Select(s => s.Trim()).ToArray();
                        if (f.Length != 4 || f[0].Length == 0 || f[1].Length == 0) { _problems.Add($"line {lineNo}: poster: <id> | <title> | <tagline> | <#RRGGBB>"); break; }
                        if (!ValidId(f[0])) { _problems.Add($"poster {f[0]}: an id is lower-case letters, digits and - only (not loaded)"); break; }
                        if (_posters.Any(p => p.Id == f[0])) _problems.Add($"poster {f[0]}: duplicate id");
                        if (Campaign.Posters.Find(f[0]) != null) _problems.Add($"poster {f[0]}: the id is a built-in poster's");
                        if (!IsInk(f[3])) _problems.Add($"poster {f[0]}: ink must be #RRGGBB");
                        _posters.Add(MakePoster(f[0], f[1], f[2], f[3]));
                        break;
                    }
                    case "acc":
                    {
                        Close();
                        need.Clear(); tiers = null; pays = null; countSet = daysSet = false; scopeKnown = true;
                        var f = value.Split('|').Select(s => s.Trim()).ToArray();
                        if (f.Length != 3 || f[0].Length == 0) { _problems.Add($"line {lineNo}: acc: <id> | <scope> | <name>"); current = null; break; }
                        current = new AccDef { Id = f[0], Name = f[2] };
                        // An id the save can't hold (acc <id> ... splits on spaces) would re-pay after every load: never loaded.
                        dropCurrent = !ValidId(f[0]);
                        if (dropCurrent) _problems.Add($"{f[0]}: an id is lower-case letters, digits and - only (not loaded)");
                        if (!seen.Add(f[0])) { _problems.Add($"{f[0]}: duplicate id"); dropCurrent = true; }
                        switch (f[1])
                        {
                            case "duel": current.Scope = AccScope.Duel; break;
                            case "day": current.Scope = AccScope.Day; break;
                            case "week": current.Scope = AccScope.Week; break;
                            case "career": current.Scope = AccScope.Career; break;
                            case "event": current.Scope = AccScope.Event; break;
                            default: _problems.Add($"{f[0]}: unknown scope {f[1]}"); scopeKnown = false; break;
                        }
                        break;
                    }
                    default:
                        if (current == null) { _problems.Add($"line {lineNo}: {key}: outside an acc: block"); break; }
                        ReadEntryLine(current, key, value, lineNo, need, ref tiers, ref pays, ref countSet, ref daysSet);
                        break;
                }
            }
            Close();

            foreach (var (def, id) in posterRefs)
                if (!_posters.Any(p => p.Id == id)) _problems.Add($"{def.Id}: poster:{id} has no poster: line");
            foreach (var (def, id) in titleRefs)
                if (!_titles.Any(t => t.Id == id)) _problems.Add($"{def.Id}: title:{id} has no title: line");
            // Each entry repeats at its own amount, in steps of rule: repeat-unit (the cap rounds down to that step too).
            foreach (var d in _all)
                foreach (var r in d.Repeat)
                    if (r.Kind == "dp" && r.Amount % Rules.Unit != 0) _problems.Add($"{d.Id}: repeat: dp:{r.Amount} isn't a multiple of the repeat-unit ({Rules.Unit})");
            // How each poster is earned, for the Locker (read once every entry is in).
            foreach (var poster in _posters) poster.Unlock = UnlockText("poster", poster.Id);
        }

        private static string Scope(AccScope scope) => scope.ToString().ToLowerInvariant();

        /// <summary>"a duel", "an event": a scope with its article, for the problems.</summary>
        private static string AScope(AccScope scope) => (scope == AccScope.Event ? "an " : "a ") + Scope(scope);

        /// <summary>An event entry's own rules: hidden, exactly one <c>event:</c>, and no check that only a duel can answer.</summary>
        private void CloseEvent(AccDef d)
        {
            if (!d.Hidden) _problems.Add($"{d.Id}: an event entry must be hidden");
            int events = d.Need.Count(IsEventCheck);
            if (d.Need.Count > 0 && events != 1) _problems.Add($"{d.Id}: an event entry needs exactly one event:<name>, not {events}");   // no need: at all is reported already
            foreach (var check in d.Need.Where(c => CheckProblem(c) == null && !IsEventEntryCheck(c)))
                _problems.Add($"{d.Id}: {check} on an event entry (only event: seen: found: on: ngplus day.duels)");
        }

        /// <summary>
        /// JAK-230: checks of one entry that can't hold together: comparisons with a number on one key that no number meets
        /// ("endlp&gt;=5 endlp&lt;=1"), and on: checks with no day in common. One problem a key. Checks already reported are left out.
        /// </summary>
        private void ReportImpossible(AccDef d)
        {
            bool challenge = d.Scope == AccScope.Day || d.Scope == AccScope.Week;
            var ranges = new Dictionary<string, (int low, int high)>(StringComparer.Ordinal);
            var keys = new List<string>();   // in the entry's order
            HashSet<string>? days = null;
            foreach (var check in d.Need)
            {
                if (CheckProblem(check) != null || (challenge && IsSecretCheck(check)) || (d.Scope == AccScope.Event && !IsEventEntryCheck(check))) continue;
                if (IdCheck(check, out var word, out var ids))
                {
                    if (word != "on") continue;
                    if (days == null) days = new HashSet<string>(ids); else days.IntersectWith(ids);
                    continue;
                }
                if (!SplitCheck(check, out var key, out var op, out var n)) continue;
                if (!ranges.TryGetValue(key, out var r)) { r = (int.MinValue, int.MaxValue); keys.Add(key); }
                if (op != "<=") r.low = Math.Max(r.low, n);
                if (op != ">=") r.high = Math.Min(r.high, n);
                ranges[key] = r;
            }
            foreach (var key in keys)
                if (ranges[key].low > ranges[key].high) _problems.Add($"{d.Id}: no number meets every {key} check ({string.Join(" ", d.Need.Where(c => SplitCheck(c, out var k, out _, out _) && k == key))})");
            if (days != null && days.Count == 0) _problems.Add($"{d.Id}: no day meets every on: check ({string.Join(" ", d.Need.Where(c => c.StartsWith("on:", StringComparison.Ordinal)))})");
        }

        private void ReadRule(string value, int lineNo, HashSet<string> seen)
        {
            var f = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length != 2) { _problems.Add($"line {lineNo}: rule: <name> <value>"); return; }
            if (!seen.Add(f[0])) _problems.Add($"rule {f[0]}: given twice");
            bool Range(int lo, int hi, out int n)
            {
                if (int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= lo && n <= hi) return true;
                _problems.Add($"rule {f[0]}: {f[1]} is out of range ({lo}-{hi})");
                return false;
            }
            switch (f[0])
            {
                case "repeat-unit": if (Range(5, 100, out var unit)) Rules.Unit = unit; break;
                case "repeat-slots": if (Range(0, 5, out var slots)) Rules.Slots = slots; break;
                case "repeat-share": if (Range(1, 12, out var share)) Rules.Share = share; break;
                case "repeat-rematches":
                    if (f[1] == "yes") Rules.RepeatRematches = true;
                    else if (f[1] == "no") Rules.RepeatRematches = false;
                    else _problems.Add($"rule repeat-rematches: yes or no, not {f[1]}");
                    break;
                default: _problems.Add($"rule {f[0]}: unknown rule"); break;
            }
        }

        private void ReadEntryLine(AccDef d, string key, string value, int lineNo, List<string> need, ref List<int>? tiers,
            ref List<IReadOnlyList<AccReward>>? pays, ref bool countSet, ref bool daysSet)
        {
            switch (key)
            {
                case "text": d.Text = value; break;
                case "need":
                    foreach (var check in value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (CheckProblem(check) is string problem) _problems.Add($"{d.Id}: {problem}");
                        need.Add(check);
                    }
                    break;
                case "count":
                    countSet = true;
                    d.Count = value;
                    if (!ValidCount(value)) _problems.Add($"{d.Id}: count: {value} isn't career.<key> or best.<key>");
                    break;
                case "tiers":
                    tiers = new List<int>();
                    foreach (var t in value.Split(','))
                    {
                        var s = t.Trim();
                        if (int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) tiers.Add(n);
                        else _problems.Add($"{d.Id}: tier {s} isn't a number");
                    }
                    break;
                case "pays":
                    pays = new List<IReadOnlyList<AccReward>>();
                    foreach (var group in value.Split(';'))
                        pays.Add(ReadRewards(d, group));
                    break;
                case "repeat":
                    if (value == "none") { d.Repeat = Array.Empty<AccReward>(); break; }
                    var repeat = ReadRewards(d, value);
                    if (repeat.Count != 1 || repeat[0].Kind != "dp") _problems.Add($"{d.Id}: repeat: dp:<n> or none");
                    d.Repeat = repeat;
                    break;
                case "tag":
                    if (value == "yes") d.Tag = true;
                    else if (value == "no") d.Tag = false;
                    else _problems.Add($"{d.Id}: tag: yes or no");
                    break;
                case "days":
                    daysSet = true;
                    var days = value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                    if (days.Count == 0) _problems.Add($"{d.Id}: days: empty");
                    foreach (var day in days)
                        if (day != "any" && !Weekdays.Contains(day)) _problems.Add($"{d.Id}: unknown day {day}");
                    d.Days = days;
                    break;
                case "hidden":
                {
                    var f = value.Split('|').Select(s => s.Trim()).ToArray();
                    if (f.Length != 2 || f[0].Length == 0) _problems.Add($"{d.Id}: hidden: <hint> | <where>");
                    d.Hidden = true;
                    d.HiddenHint = f.Length > 0 ? f[0] : "";
                    d.HiddenWhere = f.Length > 1 ? f[1] : "";
                    break;
                }
                case "find":
                    if (d.FindSet) { _problems.Add($"{d.Id}: a second find: line (line {lineNo})"); break; }
                    d.FindSet = true;
                    d.Find = FindWords.Contains(value) ? value : "";
                    break;
                default:
                    _problems.Add($"{d.Id}: unknown key {key}: (line {lineNo})");
                    break;
            }
        }

        private List<AccReward> ReadRewards(AccDef d, string group)
        {
            var list = new List<AccReward>();
            int problemsBefore = _problems.Count;
            foreach (var token in group.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = token.IndexOf(':');
                var kind = colon > 0 ? token.Substring(0, colon) : token;
                var arg = colon > 0 ? token.Substring(colon + 1) : "";
                if (!RewardKinds.Contains(kind) || arg.Length == 0) { _problems.Add($"{d.Id}: unknown reward {token}"); continue; }
                if (kind == "dp" || kind == "tokens")
                {
                    if (!int.TryParse(arg, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n <= 0) { _problems.Add($"{d.Id}: {token}: not a positive number"); continue; }
                    list.Add(new AccReward { Kind = kind, Amount = n });
                }
                else if (kind == "keepsake")
                {
                    var f = arg.Split(':');
                    if (f.Length != 2 || !IsCardCode(f[0], out var code)) { _problems.Add($"{d.Id}: {token}: keepsake:<card id>:<rarity>"); continue; }
                    if (!AccReward.RarityWords.TryGetValue(f[1], out var rarity)) { _problems.Add($"{d.Id}: {token}: a rarity is {string.Join(", ", AccReward.RarityWords.Keys)}"); continue; }
                    list.Add(new AccReward { Kind = kind, Code = code, Rarity = rarity });
                }
                else if ((kind == "back" || kind == "tint") && !ValidId(arg)) _problems.Add($"{d.Id}: {token}: an id is lower-case letters, digits and - only");
                else if (kind == "recipe" && !RecipeBook.IsGift(arg)) _problems.Add($"{d.Id}: {token} isn't a gift recipe");
                else list.Add(new AccReward { Kind = kind, Id = arg });
            }
            if (list.Count == 0 && _problems.Count == problemsBefore) _problems.Add($"{d.Id}: an empty pays: group");   // a bad reward is reported once
            return list;
        }

        private static bool ValidCount(string value)
        {
            if (value.StartsWith("career.", StringComparison.Ordinal)) return CareerStats.Keys.Contains(value.Substring(7));
            if (value.StartsWith("best.", StringComparison.Ordinal)) return CareerStats.BestKeys.Contains(value.Substring(5));
            return false;
        }

        /// <summary>What's wrong with one need: check, or null.</summary>
        private static string? CheckProblem(string check)
        {
            if (Flags.Contains(check)) return null;
            if (IsCardCheck(check))
            {
                var list = check.Substring(5).Split(',');
                foreach (var c in list)
                    if (!uint.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var code) || code == 0)
                        return c.Length == 0 ? $"an empty card in {check}" : $"{c} in {check} isn't a card id";
                return list.Select(c => uint.Parse(c, CultureInfo.InvariantCulture)).Distinct().Count() == list.Length ? null : $"a card named twice in {check}";
            }
            if (check.StartsWith("mode:", StringComparison.Ordinal))
            {
                var list = check.Substring(5).Split(',');
                foreach (var m in list)
                    if (!Modes.Contains(m)) return m.Length == 0 ? $"an empty mode in {check}" : $"unknown mode {m}";
                return list.Distinct().Count() == list.Length ? null : $"a mode named twice in {check}";
            }
            if (IdCheck(check, out var word, out var ids))
            {
                if (word == "on")
                {
                    foreach (var day in ids)
                        if (!Weekdays.Contains(day)) return day.Length == 0 ? $"an empty day in {check}" : $"unknown day {day} in {check}";
                    return ids.Distinct().Count() == ids.Length ? null : $"a day named twice in {check}";
                }
                if (word != "vs" && ids.Length != 1) return $"{check}: one id only";
                foreach (var id in ids)
                    if (!ValidId(id)) return id.Length == 0 ? $"an empty id in {check}" : $"{id} in {check} isn't an id";
                return null;
            }
            if (check.StartsWith(FinisherPrefix, StringComparison.Ordinal))
            {
                var card = check.Substring(FinisherPrefix.Length);
                bool ok = card.StartsWith("code:", StringComparison.Ordinal) ? IsCardCode(card.Substring(5), out _)
                    : card.StartsWith("sig:", StringComparison.Ordinal) && ValidId(card.Substring(4));
                return ok ? null : $"{check}: finisher:code:<card id> or finisher:sig:<character id>";
            }
            if (check.StartsWith(UsedPrefix, StringComparison.Ordinal))
                return UsedCheck(check, out _, out _, out _) ? null : $"{check}: usedorplayed:code:<card id><op><number>, the operator >=, <= or ==";
            if (SplitKeys(check, out _, out _, out _)) return null;
            if (!SplitCheck(check, out var key, out _, out _)) return $"unknown flag or check {check}";
            return ContextKeys.Contains(key) || KnownKey(key) ? null : $"unknown key {key}";
        }

        private static bool KnownKey(string key)
        {
            if (key.StartsWith("career.", StringComparison.Ordinal)) return CareerStats.Keys.Contains(key.Substring(7));
            if (key.StartsWith("best.", StringComparison.Ordinal)) return CareerStats.BestKeys.Contains(key.Substring(5));
            // The calendar's buckets (7.2): a day keeps every per-duel key and duels, wins; a week keeps duels, wins and its four sets.
            if (key.StartsWith("day.", StringComparison.Ordinal)) return CareerStats.IsDayBucketKey(key.Substring(4));
            if (key.StartsWith("week.", StringComparison.Ordinal)) return CareerStats.IsWeekKey(key.Substring(5));
            return IsDuelKey(key);
        }

        /// <summary>A key <see cref="DuelStats.Value"/> reads.</summary>
        private static bool IsDuelKey(string key) => DuelStats.Keys.Contains(key) || DuelStats.SecretKeys.Contains(key);

        // ---- Checks for secrets (SECRETS-R1-SPEC 3.2) --------------------------------------------------

        private const string FinisherPrefix = "finisher:", UsedPrefix = "usedorplayed:";
        private static readonly string[] IdWords = { "vs", "partner", "seen", "found", "event", "on" };

        private static bool IsCardCode(string s, out uint code) => uint.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out code) && code != 0;

        /// <summary><c>vs:&lt;id&gt;[,&lt;id&gt;]</c>, <c>partner:&lt;id&gt;</c>, <c>seen:&lt;scene&gt;</c>, <c>found:&lt;entry&gt;</c>, <c>event:&lt;name&gt;</c>, <c>on:&lt;day&gt;[,&lt;day&gt;]</c>.</summary>
        private static bool IdCheck(string check, out string word, out string[] ids)
        {
            int colon = check.IndexOf(':');
            word = colon > 0 ? check.Substring(0, colon) : "";
            ids = Array.Empty<string>();
            if (!IdWords.Contains(word)) return false;
            ids = check.Substring(colon + 1).Split(',');
            return true;
        }

        /// <summary>"key&gt;=key", "key&lt;=key", "key==key": two per-duel keys of the same duel.</summary>
        private static bool SplitKeys(string check, out string left, out string op, out string right)
        {
            left = op = right = "";
            if (!SplitOp(check, out left, out op, out right)) return false;
            return IsDuelKey(left) && IsDuelKey(right);
        }

        private static bool IsEventCheck(string check) => IdCheck(check, out var word, out _) && word == "event";

        /// <summary>One of the checks an event entry can have: those with an answer when no duel was played.</summary>
        private static bool IsEventEntryCheck(string check) =>
            check == "ngplus" || (IdCheck(check, out var word, out _) ? word == "event" || word == "seen" || word == "found" || word == "on"
                : SplitCheck(check, out var key, out _, out _) && key == "day.duels");

        /// <summary>One of the checks a day or week entry can't have.</summary>
        private static bool IsSecretCheck(string check) =>
            SecretFlags.Contains(check) || IdCheck(check, out _, out _) || check.StartsWith(FinisherPrefix, StringComparison.Ordinal)
            || check.StartsWith(UsedPrefix, StringComparison.Ordinal) || SplitKeys(check, out _, out _, out _)
            || (SplitCheck(check, out var key, out _, out _) && (ContextKeys.Contains(key) || DuelStats.SecretKeys.Contains(key)));

        /// <summary>
        /// <c>finisher:code:&lt;n&gt;</c> or <c>finisher:sig:&lt;character&gt;</c>: the card that took their last LP, by base code, on
        /// your side (your team's in a tag duel: <see cref="DuelTally.FinisherTheirs"/>). A win with no finishing card, or a character with no signature (the default <see cref="Facts"/>), never meets it.
        /// </summary>
        private bool FinishedBy(string check, DuelStats? s)
        {
            if (s == null || s.Tally.FinisherCode == 0 || s.Tally.FinisherTheirs) return false;
            uint Same(uint code) => Facts.BaseCode(s.Base(code));
            var card = check.Substring(FinisherPrefix.Length);
            uint want = card.StartsWith("sig:", StringComparison.Ordinal) ? Facts.SignatureOf(card.Substring(4))
                : card.StartsWith("code:", StringComparison.Ordinal) && IsCardCode(card.Substring(5), out var n) ? CardRenumbers.Current.Map(n) : 0;
            return want != 0 && Same(want) == Same(s.Tally.FinisherCode);
        }

        /// <summary><c>usedorplayed:code:&lt;n&gt;&lt;op&gt;&lt;k&gt;</c>'s parts; false when malformed.</summary>
        private static bool UsedCheck(string check, out uint code, out string op, out int n)
        {
            code = 0;
            n = 0;
            return SplitOp(check.Substring(UsedPrefix.Length), out var card, out op, out var right) && card.StartsWith("code:", StringComparison.Ordinal)
                && IsCardCode(card.Substring(5), out code) && int.TryParse(right, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        /// <summary>The larger of your plays and your activations of a card (a set card is a play, an effect used in the hand an activation).</summary>
        private static int UsedOrPlayed(DuelStats s, uint code)
        {
            var b = s.Base(CardRenumbers.Current.Map(code));
            return Math.Max(s.Plays.TryGetValue(b, out var plays) ? plays : 0, s.Used.TryGetValue(b, out var used) ? used : 0);
        }

        /// <summary><c>gemfinish</c>: you own a Slab 10 copy (any of them) of the card that took their last LP, on your side.</summary>
        private bool GemFinish(Profile profile, DuelStats? s)
        {
            if (s == null || s.Tally.FinisherCode == 0 || s.Tally.FinisherTheirs) return false;
            uint finisher = Facts.BaseCode(s.Base(s.Tally.FinisherCode));
            return profile.Collection.All.Any(c => c.Slab == 10 && Facts.BaseCode(s.Base(c.Code)) == finisher);
        }

        /// <summary>Whether two main decks are the same cards, copies counted; an unknown (empty) one never is.</summary>
        private static bool SameMain(IReadOnlyList<uint> a, IReadOnlyList<uint> b) => a.Count > 0 && a.Count == b.Count && Secrets.Shared(a, b) == a.Count;

        private static bool Compare(int value, string op, int n) => op == ">=" ? value >= n : op == "<=" ? value <= n : value == n;

        private static bool IsCardCheck(string check) => check.StartsWith("card:", StringComparison.Ordinal);

        /// <summary>
        /// <c>card:&lt;id&gt;[,&lt;id&gt;...]</c>: you played one of the cards this duel (<see cref="DuelStats.Plays"/>: your own plays, by
        /// base code, so every printing counts; a listed id that was renumbered reads as its new one). Only in a duel that ended
        /// naturally, with your own deck (a loaner, lent or rental deck never meets it).
        /// </summary>
        private static bool PlayedAny(string check, DuelStats? s, DuelContext context)
        {
            if (s == null || context.End != DuelEnd.Natural || context.Loaner) return false;
            foreach (var c in check.Substring(5).Split(','))
                if (uint.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var code) && code != 0
                    && s.Plays.TryGetValue(s.Base(CardRenumbers.Current.Map(code)), out var n) && n > 0) return true;
            return false;
        }

        /// <summary>"key&gt;=n", "key&lt;=n", "key==n".</summary>
        private static bool SplitCheck(string check, out string key, out string op, out int n)
        {
            n = 0;
            return SplitOp(check, out key, out op, out var right) && int.TryParse(right, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
        }

        /// <summary>A check's two sides and its operator, whatever the right side is.</summary>
        private static bool SplitOp(string check, out string key, out string op, out string right)
        {
            key = op = right = "";
            foreach (var o in new[] { ">=", "<=", "==" })
            {
                int at = check.IndexOf(o, StringComparison.Ordinal);
                if (at <= 0) continue;
                key = check.Substring(0, at);
                op = o;
                right = check.Substring(at + 2);
                return true;
            }
            return false;
        }

        /// <summary>An id the data and the save can hold: lower-case letters, digits and "-" only.</summary>
        public static bool ValidId(string id) => id.Length > 0 && id.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-');

        private static bool IsInk(string ink) =>
            ink.Length == 7 && ink[0] == '#' && ink.Skip(1).All(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f'));

        /// <summary>A trophy poster: ink only (Card 0), earned with the reward that names it, listed once its Seen key is written.</summary>
        private Poster MakePoster(string id, string title, string tagline, string ink) => new Poster
        {
            Id = id, Title = title, Tagline = tagline, Card = 0, Ink = ink, HiddenUntil = PosterSeenPrefix + id,
            Earned = (c, p) => Owns(p, "poster", id),
        };

        /// <summary>"Reach Trapsmith IV" / "Earn Long Haul": what earns a title or poster, for the Locker.</summary>
        private string UnlockText(string kind, string id)
        {
            foreach (var d in _all)
                for (int g = 0; g < d.Pays.Count; g++)
                    if (d.Pays[g].Any(r => r.Kind == kind && r.Id == id))
                        return d.Scope == AccScope.Career ? $"Reach {d.Name} {Roman(g + 1)}" : $"Earn {d.Name}";
            return "";
        }

        /// <summary>I, II, III, IV, V... for tiers.</summary>
        public static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", _ => n.ToString(CultureInfo.InvariantCulture) };

        // ---- Owned cosmetics ---------------------------------------------------------------------------

        /// <summary>Whether the save owns a title or poster: an entry whose earned group (a first-time, or a tier reached) names it.</summary>
        private bool Owns(Profile profile, string kind, string id)
        {
            foreach (var d in _all)
            {
                if (!profile.Career.Earned.TryGetValue(d.Id, out var rec)) continue;
                int reached = d.Scope == AccScope.Career ? Math.Min(rec.Tier, d.Pays.Count) : rec.Times > 0 && d.Pays.Count > 0 ? 1 : 0;
                for (int g = 0; g < reached; g++)
                    if (d.Pays[g].Any(r => r.Kind == kind && r.Id == id)) return true;
            }
            return false;
        }

        public IReadOnlyList<TitleDef> TitlesOwned(Profile profile) => _titles.Where(t => Owns(profile, "title", t.Id)).ToList();

        /// <summary>The titles the Locker may name: owned, or paid by some entry that isn't hidden.</summary>
        public IReadOnlyList<TitleDef> TitlesListed(Profile profile) =>
            _titles.Where(t => Owns(profile, "title", t.Id) || _all.Any(d => !d.Hidden && Pays(d, "title", t.Id))).ToList();

        /// <summary>Whether every entry paying a reward is hidden (and one does).</summary>
        public bool SecretOnly(string rewardKind, string id)
        {
            var payers = _all.Where(d => Pays(d, rewardKind, id)).ToList();
            return payers.Count > 0 && payers.All(d => d.Hidden);
        }

        private static bool Pays(AccDef d, string kind, string id) => d.Pays.Any(g => g.Any(r => r.Kind == kind && r.Id == id));

        /// <summary>Wears an owned title (null or "": takes it off). False for a title not owned (nothing changes).</summary>
        public bool WearTitle(Profile profile, string? id)
        {
            if (string.IsNullOrEmpty(id)) { profile.Career.Title = ""; return true; }
            if (!_titles.Any(t => t.Id == id) || !Owns(profile, "title", id!)) return false;
            profile.Career.Title = id!;
            return true;
        }

        /// <summary>The worn title's text, if it's still owned and in the data.</summary>
        public string? TitleText(Profile profile)
        {
            var id = profile.Career.Title;
            if (id.Length == 0) return null;
            var t = _titles.FirstOrDefault(x => x.Id == id);
            return t != null && Owns(profile, "title", id) ? t.Text : null;
        }

        // ---- Read-outs ----------------------------------------------------------------------------------

        /// <summary>A career value: career.&lt;key&gt;, best.&lt;key&gt;, or a bare key (beaten, owndeckswon, any career total). Unknown: 0.</summary>
        public int Value(Profile profile, string key)
        {
            if (key.StartsWith("best.", StringComparison.Ordinal))
                return profile.Career.Bests.TryGetValue(key.Substring(5), out var b) ? b.Value : 0;
            if (key.StartsWith("career.", StringComparison.Ordinal)) key = key.Substring(7);
            if (key == "beaten") return profile.Wins.Count(w => w.Value > 0);
            return profile.Career.Total(key);
        }

        /// <summary>A career line's tier reached, its value, and the next tier's threshold (0 once every tier is reached).</summary>
        public (int tier, int value, int next) Progress(Profile profile, AccDef line)
        {
            int tier = profile.Career.Earned.TryGetValue(line.Id, out var rec) ? rec.Tier : 0;
            int value = line.Count.Length > 0 ? Value(profile, line.Count) : 0;
            int next = tier < line.Tiers.Count ? line.Tiers[tier] : 0;
            return (tier, value, next);
        }

        private static bool IsEarned(Profile profile, AccDef d) =>
            profile.Career.Earned.TryGetValue(d.Id, out var rec) && (rec.Times > 0 || rec.Tier > 0);

        /// <summary>What the list shows: duel and career entries (a secret once earned), event entries once found; day and week ones only while a calendar runs.</summary>
        public IReadOnlyList<AccDef> Listed(Profile profile, IGameCalendar? calendar = null)
        {
            bool running = calendar?.Running == true && ChallengesOn(calendar);
            return _all.Where(d => d.Scope == AccScope.Event ? IsEarned(profile, d)
                : (d.Scope == AccScope.Duel || d.Scope == AccScope.Career || running) && (!d.Hidden || IsEarned(profile, d))).ToList();
        }

        /// <summary>For F12 and tests: finds one secret with no condition read. Rewards, record and events are a duel's;
        /// an unknown, listed or already found id gives an empty result. The caller saves.</summary>
        public CareerResult FindNow(Profile profile, string id)
        {
            var result = new CareerResult();
            var d = Find(id);
            // A hidden day or week entry has no record to find it in.
            if (d == null || !d.Hidden || Secrets.Found(profile, id) || d.Scope == AccScope.Day || d.Scope == AccScope.Week) return result;
            int foundBefore = Secrets.FoundCount(profile, this);
            var career = profile.Career;
            if (!career.Earned.TryGetValue(id, out var rec)) career.Earned[id] = rec = new AccRecord { Id = id };
            if (d.Scope == AccScope.Career) rec.Tier = 1; else rec.Times = 1;
            FirstTime(profile, d, rec, CareerStats.Day(DateTime.Now), result);
            NoteFirstFind(profile, foundBefore, result);
            return result;
        }

        /// <summary>A screen event happened: finds each hidden event entry that names it and whose checks hold. Found ones are skipped. The caller saves.</summary>
        /// <remarks>In file order, each find on the save before the next is checked. An unknown name gives an empty result. Counts no duel, and moves
        /// no DP and no calendar; a found entry never gives again, so raising an event over and over is worth nothing.</remarks>
        public CareerResult Raise(Profile profile, string name, IGameCalendar? calendar)
        {
            var result = new CareerResult();
            if (string.IsNullOrEmpty(name)) return result;
            int foundBefore = Secrets.FoundCount(profile, this);
            var career = profile.Career;
            bool anyEarnedBefore = career.Earned.Values.Any(a => a.Times > 0 || a.Tier > 0);
            var date = CareerStats.Day(DateTime.Now);
            var nobody = new DuelContext { Winner = 2 };   // no duel: nothing is won
            foreach (var d in _all)
            {
                if (d.Scope != AccScope.Event || !d.Hidden || !d.Need.Contains("event:" + name) || Secrets.Found(profile, d.Id)) continue;
                if (!Met(profile, d, null, nobody, null, calendar, name)) continue;
                if (!career.Earned.TryGetValue(d.Id, out var rec)) career.Earned[d.Id] = rec = new AccRecord { Id = d.Id };
                rec.Times = 1;
                FirstTime(profile, d, rec, date, result);
            }
            NoteFirstFind(profile, foundBefore, result);
            // The Scorebook's scene, as AfterDuel's: the save's first accomplishment, unless its third duel brought it already.
            if (result.Earned.Count > 0 && !anyEarnedBefore && career.Total("duels") < 3) result.Events.Insert(0, "scorebook");
            return result;
        }

        /// <summary>What only the loaded game can tell: character ids and card codes the data names that don't exist. Adds to Problems; returns the new ones.</summary>
        /// <remarks>A card is looked up by its code after renumbering, as the checks read it. With no card data loaded, pass <c>_ => true</c> for the
        /// cards. <c>vs:alley-regular</c> is a duelist without a profile (<see cref="BackAlley.RegularId"/>), never a partner. A signature is asked of
        /// the <see cref="Facts"/>, so set them first: while they know none, a <c>finisher:sig:</c> is only checked for its character.
        /// A second call adds nothing.</remarks>
        public IReadOnlyList<string> CheckNames(Func<string, bool> characterExists, Func<uint, bool> cardExists)
        {
            var added = new List<string>();
            bool signatures = Facts.Signatures().Any(c => c != 0);
            void Report(string problem)
            {
                if (_problems.Contains(problem)) return;
                _problems.Add(problem);
                added.Add(problem);
            }
            bool Character(AccDef d, string where, string id)
            {
                if (characterExists(id)) return true;
                Report($"{d.Id}: {where}: no character {id}");
                return false;
            }
            void Card(AccDef d, string where, uint code) { if (!cardExists(CardRenumbers.Current.Map(code))) Report($"{d.Id}: {where}: no card {code}"); }
            foreach (var d in _all)
            {
                foreach (var check in d.Need.Where(c => CheckProblem(c) == null))   // a malformed one is reported already
                {
                    if (IdCheck(check, out var word, out var ids))
                    {
                        // Every regular at an alley table or in an alley bracket sits as alley-regular.
                        if (word == "vs" || word == "partner") foreach (var id in ids.Where(i => word != "vs" || i != BackAlley.RegularId)) Character(d, check, id);
                    }
                    else if (IsCardCheck(check))
                        foreach (var c in check.Substring(5).Split(',')) Card(d, check, uint.Parse(c, CultureInfo.InvariantCulture));
                    else if (check.StartsWith(FinisherPrefix, StringComparison.Ordinal))
                    {
                        var card = check.Substring(FinisherPrefix.Length);
                        if (card.StartsWith("sig:", StringComparison.Ordinal))
                        {
                            var who = card.Substring(4);
                            if (Character(d, check, who) && signatures && Facts.SignatureOf(who) == 0) Report($"{d.Id}: {check}: {who} has no signature card");
                        }
                        else if (IsCardCode(card.Substring(5), out var code)) Card(d, check, code);
                    }
                    else if (check.StartsWith(UsedPrefix, StringComparison.Ordinal) && UsedCheck(check, out var used, out _, out _)) Card(d, check, used);
                }
                foreach (var r in d.Pays.SelectMany(g => g))
                    if (r.Kind == "keepsake") Card(d, r.ToString(), r.Code);
            }
            return added;
        }

        /// <summary>An entry's first meeting (its record already raised): its date, its first reward group, its place in the result and its event.</summary>
        private void FirstTime(Profile profile, AccDef d, AccRecord rec, string date, CareerResult result)
        {
            rec.First = date;
            var earned = new AccEarned { Def = d, First = true, Tier = d.Scope == AccScope.Career ? rec.Tier : 0, Rewards = d.Pays.Count > 0 ? d.Pays[0].ToList() : new List<AccReward>() };
            Grant(profile, d, earned.Rewards, Ledger.AccomplishDuel, result, tierIndex: 0);
            result.Earned.Add(earned);
            result.Events.Add("accomplish:" + d.Id);
        }

        /// <summary>Asks for the save's first find's scene, after every accomplish: event so far.</summary>
        private void NoteFirstFind(Profile profile, int foundBefore, CareerResult result)
        {
            if (foundBefore == 0 && Secrets.FoundCount(profile, this) > 0) result.Events.Add(Secrets.FirstEvent);
        }

        /// <summary>Secrets (hidden entries) of a scope earned so far.</summary>
        public int FoundSecrets(Profile profile, AccScope scope) => _all.Count(d => d.Hidden && d.Scope == scope && IsEarned(profile, d));

        /// <summary>
        /// Repeat pay alone (ECONOMY-TARGETS 4, choice c): the repeats met, each at its own amount, highest first, at most
        /// <c>repeat-slots</c> of them, the total capped at the win's DP divided by <c>repeat-share</c> and rounded down to the
        /// <c>repeat-unit</c>. Reads no level, no level-up and no EXP: only <see cref="DuelReward.WinDp"/> and, under
        /// <c>repeat-rematches no</c>, <see cref="DuelReward.FirstWin"/>.
        /// </summary>
        public int RepeatPay(DuelReward reward, IEnumerable<int> amounts)
        {
            int unit = Rules.Unit, w = Math.Max(0, reward.WinDp);
            int cap = w / Rules.Share / unit * unit;
            if (!Rules.RepeatRematches && !reward.FirstWin) cap = 0;
            long sum = (amounts ?? Array.Empty<int>()).Where(a => a > 0).OrderByDescending(a => a).Take(Math.Max(0, Rules.Slots)).Sum(a => (long)a);
            return (int)Math.Max(0, Math.Min(cap, sum));
        }

        // ---- The rules ---------------------------------------------------------------------------------

        /// <summary>
        /// The one entry point after a duel settles; outside Circuits.Record. Null stats (a concession, a quit, a settled stake)
        /// count only the result. Pays through Profile.Earn with the four kinds; the caller saves. Order: the result (duels,
        /// wins/losses/draws, conceded/left, the deck table and its runs, the partner table, the secret counters, the streak); then, for a duel that ended naturally
        /// with stats, its plays, the card table, bests (one-on-one only) and Many Hands; in-duel accomplishments (wins only) with
        /// first-time pay; repeat pay; career tiers; events.
        /// </summary>
        public CareerResult AfterDuel(Profile profile, DuelStats? stats, DuelContext context, IGameCalendar? calendar = null)
        {
            var result = new CareerResult();
            // One duel counts once: the same context, or the same stats on the same profile, a second time counts and pays nothing.
            if (context.Counted || (stats != null && ReferenceEquals(stats.CountedOn, profile))) return result;
            context.Counted = true;
            if (stats != null) stats.CountedOn = profile;
            // The match's losses in a row before this duel: always taken, so none waits for a later duel. The Road and the Time
            // Capsule keep no run of their own.
            int run = profile.TakeLossRunBefore();
            if (context.Mode == CareerMode.Road || context.Mode == CareerMode.Capsule) context.LostRun = -1;
            else if (context.LostRun < 0) context.LostRun = run;
            int foundBefore = Secrets.FoundCount(profile, this);
            var career = profile.Career;
            var date = CareerStats.Day(context.When);
            career.Since ??= context.When.Date;
            bool anyEarnedBefore = career.Earned.Values.Any(a => a.Times > 0 || a.Tier > 0);
            int duelsBefore = career.Total("duels");
            bool won = context.Winner == 0, lost = context.Winner == 1;
            // A duel ended by a concession counts no plays and pays nothing, whoever gave up. "conceded" counts yours only: the
            // runner's reason doesn't say who conceded, and a CPU's concession (only checks make one) is a plain win in the record.
            bool conceded = context.End == DuelEnd.Conceded && !won;
            bool quit = context.End == DuelEnd.Conceded || context.End == DuelEnd.Left;
            bool plays = stats != null && !quit;
            // An ending the duel itself reached: LP, a deck-out, a card's own win, or the Yata-lock (a deck-out called early). The alley's
            // turn cap only compares LP. Only these find a secret or add to a secret's counter.
            bool real = context.End == DuelEnd.Natural || context.End == DuelEnd.YataLock;

            // The result.
            career.Add("duels", 1);
            career.Add(won ? "wins" : lost ? "losses" : "draws", 1);
            if (conceded) career.Add("conceded", 1);
            if (context.End == DuelEnd.Left) career.Add("left", 1);
            bool lent = context.Loaner && !context.OwnMain;   // for the deck's run only
            if (context.DeckName.Length > 0)
            {
                if (!career.Decks.TryGetValue(context.DeckName, out var deck)) career.Decks[context.DeckName] = deck = new CareerDeck { Name = context.DeckName };
                deck.Duels = CareerStats.Sat(deck.Duels, 1);
                if (won) deck.Wins = CareerStats.Sat(deck.Wins, 1);
                deck.Loaner = context.Loaner;
                uint stored = deck.Hash;   // read before it is overwritten: an edited main deck starts a new run
                if (context.MainDeck.Count > 0) deck.Hash = CareerStats.Hash(context.MainDeck);
                // Known only by its hash (left mid-way): that list's run, not the name's, which may be another deck's or have no line yet.
                else if (context.MainHash != 0) stored = context.MainHash;
                if (!lent) DeckRun(career, stored, context.MainDeck.Count > 0 ? deck.Hash : stored, won && real, lost);
            }
            else if (!lent && context.MainDeck.Count == 0) DeckRun(career, 0, context.MainHash, false, lost);
            if (!quit)
            {
                if (context.Loaner) { career.Add("loanerduels", 1); if (won) career.Add("loanerwins", 1); }
                if (context.Tag) { career.Add("tagduels", 1); if (won) career.Add("tagwins", 1); }
                // The partner table, as tagduels: a concession or a quit moves only duels, losses, conceded/left and the deck's duels.
                if (context.Tag && CareerStats.IsSafeId(context.Partner))
                {
                    var (pd, pw) = career.Partners.TryGetValue(context.Partner, out var pr) ? pr : (0, 0);
                    career.Partners[context.Partner] = (CareerStats.Sat(pd, 1), CareerStats.Sat(pw, won ? 1 : 0));
                }
            }
            // The secrets' counters (SECRETS-R2-SPEC 2.2).
            if (conceded) career.Totals.Remove("sinceconcede");
            else if (lost && real) career.Add("sinceconcede", 1);
            // Your partner's hit: YouFinished is false after a deck-out too, so a hit must have landed.
            if (won && real && context.Tag && stats != null && stats.LastHit > 0 && !stats.YouFinished && !stats.Tally.FinisherTheirs) career.Add("assists", 1);
            if (won && real && context.ChoseSecond) career.Add("choosesecondwins", 1);
            Streak(profile, context, won, lost, result, date);

            // Stage 2 (CALENDAR-SPEC 7): only a counted duel under a calendar whose challenges are on. Its flags are read before
            // this duel's buckets, sets and last result are written; its challenges are checked after them.
            bool stage2 = calendar != null && calendar.Running && ChallengesOn(calendar) && GameCalendar.Counts(context.End);
            var facts = stage2 ? CountCalendar(profile, stats, context, calendar!, won, lost) : null;

            if (plays) CountPlays(profile, stats!, context, won, result, date);

            // In-duel accomplishments (wins of a duel that ended naturally, with stats), then the repeat pay.
            var metDuel = new List<string>();
            if (plays && won)
            {
                var amounts = new List<int>();
                var repeats = new List<AccEarned>();
                foreach (var d in _all)
                {
                    if (d.Hidden && !real) continue;
                    if (d.Scope != AccScope.Duel || (context.Tag && !d.Tag) || !Met(profile, d, stats!, context, facts, calendar)) continue;
                    // Not a secret: the week's set feeds a weekly challenge, and a secret never leads to DP.
                    if (!d.Hidden) metDuel.Add(d.Id);
                    // A record that is already there was earned at least once, whatever its count says (a hand-edited "acc <id> 0 ...").
                    if (!career.Earned.TryGetValue(d.Id, out var rec)) career.Earned[d.Id] = rec = new AccRecord { Id = d.Id };
                    else if (rec.Times <= 0) rec.Times = 1;
                    rec.Times = CareerStats.Sat(rec.Times, 1);
                    if (rec.Times == 1) FirstTime(profile, d, rec, date, result);
                    else if (!d.Hidden)   // a secret met again: counted, nothing shown or given
                    {
                        if (d.Repeats) amounts.Add(d.RepeatDp);
                        repeats.Add(new AccEarned { Def = d, Rewards = d.Repeat.ToList() });
                    }
                }
                result.Earned.AddRange(repeats);
                if (context.Reward != null)
                {
                    int repeat = RepeatPay(context.Reward, amounts);
                    profile.Earn(Ledger.AccomplishRepeat, repeat);
                    result.RepeatDp = repeat;
                }
            }

            // Career tiers, read after this duel's counts: every counted duel but a concession or a quit (null stats included,
            // so a win counted without stats pays its tier now, not on a later duel).
            if (!quit) Tiers(profile, Ledger.AccomplishCareer, result, date, backfill: false, secrets: real);
            NoteFirstFind(profile, foundBefore, result);

            // Stage 2: this duel's in-duel accomplishments join the week's set (one-on-one), then the challenges and Settle.
            if (stage2)
            {
                if (!context.Tag) foreach (var id in metDuel) profile.Career.WeekSetAdd(CareerStats.Accs, id);
                CheckChallenges(profile, stats, context, calendar!, facts!, result);
                Settle(profile, calendar!, result);
            }

            // The Scorebook's scene: the save's first accomplishment, or its third counted duel if none came first.
            bool anyEarnedNow = career.Earned.Values.Any(a => a.Times > 0 || a.Tier > 0);
            if (!(anyEarnedBefore || duelsBefore >= 3) && (anyEarnedNow || career.Total("duels") >= 3)) result.Events.Insert(0, "scorebook");
            return result;
        }

        /// <summary>
        /// Deck Whisperer's run of wins with one unchanged main deck (SECRETS-R2-SPEC 2.2), after a counted duel with your own deck:
        /// <paramref name="stored"/> is the deck line's hash before this duel, <paramref name="now"/> after it (in a duel left mid-way
        /// both are the played list's, <see cref="DuelContext.MainHash"/>, or the deck line's when that isn't known). A replaced list's run is dropped unless another deck line has that list.
        /// </summary>
        private static void DeckRun(CareerStats career, uint stored, uint now, bool win, bool lost)
        {
            if (stored != 0 && stored != now && !career.Decks.Values.Any(d => d.Hash == stored)) career.Totals.Remove(CareerStats.DeckRunKey(stored));
            if (now == 0) return;
            if (lost) career.Totals.Remove(CareerStats.DeckRunKey(now));
            else if (win) career.Add(CareerStats.DeckRunKey(now), 1);
        }

        /// <summary>
        /// On a Roll (4.3): a counted win extends the run, except a repeatable-rate win in circuit, tag, guest, cup, final or
        /// Ladder (!FirstWin || Champion), which neither extends nor breaks it; every counted loss breaks it; a draw keeps it.
        /// </summary>
        private static void Streak(Profile profile, DuelContext context, bool won, bool lost, CareerResult result, string date)
        {
            var career = profile.Career;
            if (lost) { career.Totals.Remove("streak"); return; }
            if (!won) return;
            bool winKind = context.Mode == CareerMode.Circuit || context.Mode == CareerMode.Tag || context.Mode == CareerMode.Guest
                           || context.Mode == CareerMode.Cup || context.Mode == CareerMode.Final || context.Mode == CareerMode.Ladder;
            if (winKind && context.Reward is DuelReward r && (!r.FirstWin || r.Champion)) return;
            career.Add("streak", 1);
            SetBest(profile, "streak", career.Total("streak"), context, date, result);
        }

        /// <summary>A duel's plays into the totals (your plays always; the team's to the Tag section in a tag duel), the card table, bests and Many Hands.</summary>
        private static void CountPlays(Profile profile, DuelStats s, DuelContext context, bool won, CareerResult result, string date)
        {
            var career = profile.Career;
            // Your plays.
            career.Add("monsters", s.Monsters);
            career.Add("effectmon", s.EffectMonsters);
            career.Add("normalmon", s.NormalMonsters);
            career.Add("spells", s.Spells);
            career.Add("traps", s.Traps);
            for (int i = 0; i < CareerStats.SpellKindKeys.Length && i < s.SpellKinds.Length; i++) career.Add(CareerStats.SpellKindKeys[i], s.SpellKinds[i]);
            for (int i = 0; i < CareerStats.TrapKindKeys.Length && i < s.TrapKinds.Length; i++) career.Add(CareerStats.TrapKindKeys[i], s.TrapKinds[i]);
            career.Add("summons", s.Summons);
            career.Add("specialsum", s.SpecialSummons);
            career.Add("fusion", s.Fusion);
            career.Add("synchro", s.Synchro);
            career.Add("xyz", s.Xyz);
            career.Add("link", s.Link);
            career.Add("tribute", s.Tribute);
            career.Add("ritual", s.Ritual);
            career.Add("links", s.Links);
            career.Add("drawn", s.Drawn);
            career.Add("extradraws", s.ExtraDraws);
            career.Add("direct", s.Direct);
            career.Add("attacks", s.Attacks);
            career.Add("battlekills", s.BattleKills);
            foreach (var play in s.Plays)
            {
                var (plays, finishes) = career.Cards.TryGetValue(play.Key, out var c) ? c : (0, 0);
                career.Cards[play.Key] = (CareerStats.Sat(plays, play.Value), finishes);
            }

            if (context.Tag)
            {
                // The team's numbers go to the Tag section only.
                career.Add("tagdealt", s.Dealt);
                if (won && s.YouFinished && s.Tally.FinisherCode != 0 && !s.Tally.FinisherTheirs) AddFinish(career, s.Base(s.Tally.FinisherCode));
            }
            else
            {
                career.Add("dealt", s.Dealt);
                career.Add("battledmg", s.BattleDamage);
                career.Add("taken", s.Tally.DamageTaken);
                career.Add("paid", s.Paid);
                career.Add("gained", s.Gained);
                career.Add("turns", s.Tally.Turns);
                if (s.Tally.FirstPlayer >= 0)
                {
                    bool second = s.Tally.WentSecond;
                    career.Add(second ? "second" : "first", 1);
                    if (won) career.Add(second ? "secondwins" : "firstwins", 1);
                }
                if (won)
                {
                    switch (s.Tally.Finisher)
                    {
                        case DuelTally.Finish.Normal: career.Add("finnormal", 1); break;
                        case DuelTally.Finish.Extra: career.Add("finextra", 1); break;
                        case DuelTally.Finish.Battle: career.Add("finbattle", 1); break;
                        case DuelTally.Finish.Effect: career.Add("fineffect", 1); break;
                    }
                    if (s.Tally.FinisherCode != 0 && s.Tally.Finisher != DuelTally.Finish.None && !s.Tally.FinisherTheirs) AddFinish(career, s.Base(s.Tally.FinisherCode));
                    if (s.Tally.DamageTaken == 0) career.Add("flawless", 1);
                    if (s.LowestLpDamage <= 1000) career.Add("comeback", 1);
                }

                // Bests (one-on-one only). A tie is not a new best.
                foreach (var key in new[] { "bighit", "turndmg", "dealt", "turnsummons", "effectmon", "traps", "spells", "chainlen", "turnextradraws" })
                    SetBest(profile, key, s.Value(key), context, date, result);
                SetBest(profile, "longest", s.Tally.Turns, context, date, result);
                if (won)
                {
                    SetBest(profile, "fastest", s.Tally.Turns, context, date, result);
                    if (s.LowestLpDamage < 8000) SetBest(profile, "lowlp", s.LowestLpDamage, context, date, result);
                    SetBest(profile, "gap", s.BiggestGap, context, date, result);
                }
            }

            // Many Hands (4.4): an own deck's win counts when its main deck differs by 10 or more cards from every one counted.
            if (won && !context.Loaner && context.MainDeck.Count > 0 && career.Hands.All(h => Diff(h.Main, context.MainDeck) >= 10))
                career.Hands.Add(new CareerHand { Date = date, Name = context.DeckName, Main = context.MainDeck.OrderBy(c => c).ToList() });
        }

        private static void AddFinish(CareerStats career, uint code)
        {
            var (plays, finishes) = career.Cards.TryGetValue(code, out var c) ? c : (0, 0);
            career.Cards[code] = (plays, CareerStats.Sat(finishes, 1));
        }

        /// <summary>Many Hands' distance: max(|a|, |b|) - |a ∩ b| (multiset).</summary>
        public static int Diff(IReadOnlyList<uint> a, IReadOnlyList<uint> b)
        {
            var left = a.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
            int common = 0;
            foreach (var code in b)
                if (left.TryGetValue(code, out var n) && n > 0) { left[code] = n - 1; common++; }
            return Math.Max(a.Count, b.Count) - common;
        }

        /// <summary>Records a best when it beats the old one (a value of 0 never sets a higher-is-better best).</summary>
        private static void SetBest(Profile profile, string key, int value, DuelContext context, string date, CareerResult result)
        {
            bool lower = CareerStats.LowerIsBetter(key);
            if (!lower && value <= 0) return;
            if (profile.Career.Bests.TryGetValue(key, out var old) && (lower ? value >= old.Value : value <= old.Value)) return;
            profile.Career.Bests[key] = new CareerBest
            {
                Key = key, Value = value, Date = date, Cycle = profile.Cycle, Mode = context.Mode.ToString().ToLowerInvariant(),
                Opponent = context.Opponent, Deck = context.DeckName,
            };
            if (!result.NewBests.Contains(key)) result.NewBests.Add(key);
        }

        /// <summary>
        /// Whether an entry's need: holds for this duel. Null stats (a counted duel without them): a per-duel key or "second" fails.
        /// Null facts (no calendar challenges): newdeck, revenge and day./week. operands fail, but
        /// day.duels: it and on: read <paramref name="calendar"/>, and fail when none runs. <paramref name="raised"/>: the screen event
        /// happening now ("" after a duel), for event:.
        /// </summary>
        private bool Met(Profile profile, AccDef d, DuelStats? s, DuelContext context, CalendarFacts? facts, IGameCalendar? calendar, string raised = "")
        {
            foreach (var check in d.Need)
            {
                switch (check)
                {
                    case "won": if (context.Winner != 0) return false; continue;
                    case "second": if (s == null || !s.Tally.WentSecond) return false; continue;
                    case "tag": if (!context.Tag) return false; continue;
                    case "own": if (context.Loaner) return false; continue;
                    case "newdeck": if (facts == null || !facts.NewDeck) return false; continue;
                    case "revenge": if (facts == null || !facts.Revenge) return false; continue;
                    case "bigevent": if (!context.BigEvent) return false; continue;
                    case "boss": if (!context.Boss || context.Mode != CareerMode.Circuit) return false; continue;
                    case "boxdeck": if (context.MainDeck.Count == 0 || !Facts.BoxMains().Any(m => SameMain(context.MainDeck, m))) return false; continue;
                    case "starterdeck": if (context.MainDeck.Count == 0 || !Secrets.StartersOf(profile, Facts).Any(l => SameMain(context.MainDeck, l.Main))) return false; continue;
                    case "gemfinish": if (!GemFinish(profile, s)) return false; continue;
                    case "ngplus": if (profile.Cycle < 1) return false; continue;
                    // A rematch isn't a first win; the Road and the Time Capsule have no reward to say so.
                    case "firsttry": if (context.LostRun != 0 || context.Reward?.FirstWin != true) return false; continue;
                    case "scouted": if (!context.Scouted) return false; continue;
                    // A Tournament Pack's set bought today, with a copy of yours from it played (TournamentShelf.FreshToday).
                    case "tpack": if (context.Loaner || !TournamentShelf.FreshToday(profile, context.MainDeck.Concat(context.ExtraDeck).ToList(), Facts.BaseCode)) return false; continue;
                }
                if (IsCardCheck(check))
                {
                    if (!PlayedAny(check, s, context)) return false;
                    continue;
                }
                if (check.StartsWith("mode:", StringComparison.Ordinal))
                {
                    var mode = context.Mode.ToString().ToLowerInvariant();
                    if (!check.Substring(5).Split(',').Contains(mode)) return false;
                    continue;
                }
                if (IdCheck(check, out var word, out var ids))
                {
                    bool holds = word == "vs" ? ids.Contains(context.Opponent)
                        : word == "partner" ? context.Tag && ids.Contains(context.Partner)
                        : word == "seen" ? ids.All(profile.Seen.Contains)
                        : word == "event" ? ids.Length == 1 && ids[0] == raised
                        // NullCalendar's weekday is a Monday: only a running calendar has a day.
                        : word == "on" ? calendar != null && calendar.Running && ids.Contains(Weekdays[((calendar.Weekday % 7) + 7) % 7])
                        : ids.All(id => Secrets.Found(profile, id));
                    if (!holds) return false;
                    continue;
                }
                if (check.StartsWith(FinisherPrefix, StringComparison.Ordinal))
                {
                    if (!FinishedBy(check, s)) return false;
                    continue;
                }
                if (check.StartsWith(UsedPrefix, StringComparison.Ordinal))
                {
                    if (s == null || !UsedCheck(check, out var used, out var usedOp, out var times) || !Compare(UsedOrPlayed(s, used), usedOp, times)) return false;
                    continue;
                }
                if (SplitKeys(check, out var left, out var between, out var right))
                {
                    if (s == null || !Compare(s.Value(left), between, s.Value(right))) return false;
                    continue;
                }
                if (!SplitCheck(check, out var key, out var op, out var n)) return false;
                int value;
                var career = profile.Career;
                if (key.StartsWith("career.", StringComparison.Ordinal) || key.StartsWith("best.", StringComparison.Ordinal)) value = Value(profile, key);
                else if (key == "day.duels")
                {
                    // The clock's count (this duel included), so a save loaded mid-day still reads its real day.
                    if (calendar == null || !calendar.Running) return false;
                    value = calendar.DuelsToday;
                }
                else if (key.StartsWith("day.", StringComparison.Ordinal))
                {
                    if (facts == null) return false;
                    value = career.DayBuckets.TryGetValue(key.Substring(4), out var dv) ? dv : 0;
                }
                else if (key.StartsWith("week.", StringComparison.Ordinal))
                {
                    if (facts == null) return false;
                    var wk = key.Substring(5);
                    value = wk == "duels" ? facts.Calendar.DuelsThisWeek
                        : CareerStats.WeekSetNames.Contains(wk) ? career.WeekSetSize(wk) : career.WeekBuckets.TryGetValue(wk, out var wv) ? wv : 0;
                }
                else if (key == "lostrun")
                {
                    if (context.LostRun < 0) return false;   // none known
                    value = context.LostRun;
                }
                else if (key == "theirs")
                {
                    if (s == null) return false;
                    value = s.Tally.FinisherTheirs ? 1 : 0;   // no finishing card: 0
                }
                else if (key == "decksize")
                {
                    if (context.MainDeck.Count == 0) return false;   // the deck isn't known
                    value = context.MainDeck.Count;
                }
                else if (key == "mirror")
                {
                    if (context.MainDeck.Count == 0 || context.TheirMain.Count == 0) return false;   // either deck isn't known
                    value = Secrets.Shared(context.MainDeck, context.TheirMain);
                }
                else if (key == "deckage")
                {
                    value = Secrets.DeckAge(profile, context.MainDeck, Facts);
                    if (value < 0) return false;   // the deck or the shop's year isn't known
                }
                else if (key == "decksigs")
                {
                    if (context.MainDeck.Count == 0 && context.ExtraDeck.Count == 0) return false;   // the deck isn't known
                    value = Secrets.DeckSignatures(context.MainDeck, context.ExtraDeck, Facts);
                }
                // The run and the partner table are written before the entries are checked: this duel is in both.
                else if (key == "deckrun") value = context.Loaner ? 0 : Secrets.DeckRun(profile, context.MainDeck);
                else if (key == "partnerduels") value = context.Tag && career.Partners.TryGetValue(context.Partner, out var with) ? with.duels : 0;
                else if (IsDuelKey(key))
                {
                    if (s == null) return false;
                    value = s.Value(key);
                }
                else return false;
                if (!Compare(value, op, n)) return false;
            }
            return true;
        }

        // ---- Stage 2: daily and weekly challenges (docs/dev/CALENDAR-SPEC-2026-12-01.md 7) ------------------------------

        /// <summary>A day or week challenge's state today / this week.</summary>
        public enum ChallengeState { Open, Held, Paid }

        /// <summary>A counted duel's Stage 2 flags, read before the duel's own buckets, sets and last result are written.</summary>
        private sealed class CalendarFacts { public bool NewDeck, Revenge; public IGameCalendar Calendar = NullCalendar.Instance; }

        /// <summary>The calendar's challenges run: its schedule set the Stage 2 rules (a Stage 1 file: none).</summary>
        private static bool ChallengesOn(IGameCalendar? calendar) =>
            calendar != null && calendar.Running && (calendar.DailyMin > 0 || calendar.WeeklyMin > 0 || calendar.WeekCap > 0);

        /// <summary>The week entries, in file order.</summary>
        public IReadOnlyList<AccDef> Weeklies => _all.Where(d => d.Scope == AccScope.Week).ToList();

        /// <summary>
        /// 7.4: the day entries that can be offered today: <c>days:</c> names today's weekday or "any", every <c>mode:</c> check
        /// names a mode open in this save (circuit always; <paramref name="modeOpen"/> for the rest), not hidden; sorted by id
        /// (ordinal). Empty while no calendar runs or its challenges are off.
        /// </summary>
        public IReadOnlyList<AccDef> Offerable(IGameCalendar calendar, Func<string, bool> modeOpen)
        {
            if (!ChallengesOn(calendar)) return Array.Empty<AccDef>();
            var weekday = Weekdays[((calendar.Weekday % 7) + 7) % 7];
            bool Open(string mode) => mode == "circuit" || (modeOpen != null && modeOpen(mode));
            return _all.Where(d => d.Scope == AccScope.Day && !d.Hidden && (d.Days.Contains("any") || d.Days.Contains(weekday))
                                   && d.Need.Where(c => c.StartsWith("mode:", StringComparison.Ordinal)).All(c => c.Substring(5).Split(',').Any(Open)))
                .OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// Today's daily (7.4): <c>Offerable[Seed(DailySalt) % count]</c>, written as <c>calendardaily &lt;Day&gt; &lt;id or -&gt;</c>;
        /// returns the id (null for "-", or when challenges are off: nothing written). Fixed at the day's start: a daily already
        /// saved for today is kept and returned, so a mode opening mid-day changes nothing until tomorrow.
        /// </summary>
        public string? ChooseDaily(Profile profile, GameCalendar calendar, Func<string, bool> modeOpen)
        {
            if (!calendar.ChallengesOn) return null;
            var state = calendar.State;
            if (state.DailyDay != state.Day)
            {
                var list = Offerable(calendar, modeOpen);
                state.DailyId = list.Count == 0 ? "-" : list[(int)(calendar.Seed(GameCalendar.DailySalt) % (uint)list.Count)].Id;
                state.DailyDay = state.Day;
            }
            return state.DailyId == "-" || state.DailyId.Length == 0 ? null : state.DailyId;
        }

        /// <summary>
        /// The <see cref="GameCalendar.DayStarted"/> step (the app subscribes): held dailies are forfeited and today's buckets
        /// dropped; on a new week held weeklies are forfeited and <c>calendarpaid</c>, the week's buckets and sets dropped; then
        /// the new day's daily is chosen. Pays nothing; the caller saves.
        /// </summary>
        public void OnDayStarted(Profile profile, GameCalendar calendar, int oldDay, int newDay, Func<string, bool> modeOpen)
        {
            var career = profile.Career;
            career.StartDay(newDay);
            var state = profile.Calendar;
            int newWeek = state.WeekOf(newDay);
            if (state.WeekOf(oldDay) != newWeek || (career.ChallengeWeek >= 0 && career.ChallengeWeek != newWeek))
            {
                career.StartWeek(newWeek);
                state.PaidWeek = -1;
                state.PaidDp = 0;
            }
            ChooseDaily(profile, calendar, modeOpen);
        }

        /// <summary>At load: chooses today's daily when its line is missing (a Stage 1 save, or a first load); true when it wrote.</summary>
        public bool EnsureDaily(Profile profile, GameCalendar calendar, Func<string, bool> modeOpen)
        {
            if (!calendar.ChallengesOn || calendar.State.DailyDay == calendar.State.Day) return false;
            ChooseDaily(profile, calendar, modeOpen);
            return true;
        }

        /// <summary>Today's offered day entry, or null.</summary>
        public AccDef? DailyDef(IGameCalendar calendar)
        {
            var id = ChallengesOn(calendar) ? calendar.DailyOffer : null;
            return id == null ? null : _all.FirstOrDefault(d => d.Id == id && d.Scope == AccScope.Day);
        }

        /// <summary>Open, Held (met, waiting for the duel minimum) or Paid, for today (a day entry) or this week (a week entry).</summary>
        public ChallengeState StateOf(Profile profile, IGameCalendar calendar, AccDef def)
        {
            var career = profile.Career;
            if (calendar == null || !calendar.Running) return ChallengeState.Open;
            bool paid;
            if (def.Scope == AccScope.Day && def.Id == calendar.DailyOffer && career.ChallengeDay == calendar.Day && career.DayAccs.TryGetValue(def.Id, out paid))
                return paid ? ChallengeState.Paid : ChallengeState.Held;
            if (def.Scope == AccScope.Week && calendar.WeekliesOpen && career.ChallengeWeek == calendar.Week && career.WeekAccs.TryGetValue(def.Id, out paid))
                return paid ? ChallengeState.Paid : ChallengeState.Held;
            return ChallengeState.Open;
        }

        /// <summary>Calendar DP paid this week (<c>calendarpaid</c>), never above the week cap.</summary>
        public int PaidThisWeek(Profile profile, IGameCalendar calendar)
        {
            var state = profile.Calendar;
            if (calendar == null || !calendar.Running || state.PaidWeek != calendar.Week) return 0;
            return Math.Max(0, Math.Min(state.PaidDp, calendar.WeekCap));
        }

        /// <summary>
        /// Close up's line (7.4): what it forfeits, or null when nothing is held. "Trap Day is met but needs one more duel today to
        /// pay." Weeklies are named only when Close up ends the week ("... this week to pay.").
        /// </summary>
        public string? ForfeitNote(Profile profile, IGameCalendar calendar)
        {
            if (!ChallengesOn(calendar)) return null;
            var career = profile.Career;
            var lines = new List<string>();
            if (career.ChallengeDay == calendar.Day)
            {
                var held = career.DayAccs.Where(a => !a.Value && a.Key == calendar.DailyOffer).Select(a => Find(a.Key)).Where(d => d != null && d.Scope == AccScope.Day)
                    .OrderBy(d => d!.Id, StringComparer.Ordinal).Select(d => d!.Name).ToList();
                if (held.Count > 0) lines.Add(HeldLine(held, Math.Max(1, calendar.DailyMin - calendar.DuelsToday), "today"));
            }
            bool endsWeek = profile.Calendar.WeekOf(calendar.Day + 1) != calendar.Week;
            if (endsWeek && calendar.WeekliesOpen && career.ChallengeWeek == calendar.Week)
            {
                var held = Weeklies.Where(d => career.WeekAccs.TryGetValue(d.Id, out var paid) && !paid).Select(d => d.Name).ToList();
                if (held.Count > 0) lines.Add(HeldLine(held, Math.Max(1, calendar.WeeklyMin - calendar.DuelsThisWeek), "this week"));
            }
            return lines.Count == 0 ? null : string.Join(" ", lines);
        }

        /// <summary>The chip's tooltip line: "Today: Trap Day · Play 4 Trap Cards today", then " · met, pays after one more duel" or " · paid"; null when no daily.</summary>
        public string? DailyLine(Profile profile, IGameCalendar calendar)
        {
            var d = DailyDef(calendar);
            if (d == null) return null;
            var line = $"Today: {d.Name} · {d.Text}";
            switch (StateOf(profile, calendar, d))
            {
                case ChallengeState.Held: return $"{line} · met, pays after {MoreDuels(Math.Max(1, calendar.DailyMin - calendar.DuelsToday))}";
                case ChallengeState.Paid: return $"{line} · paid";
                default: return line;
            }
        }

        private static string HeldLine(IReadOnlyList<string> names, int more, string when) =>
            $"{JoinNames(names)} {(names.Count == 1 ? "is" : "are")} met but need{(names.Count == 1 ? "s" : "")} {MoreDuels(more)} {when} to pay.";

        /// <summary>"A", "A and B", "A, B and C".</summary>
        private static string JoinNames(IReadOnlyList<string> names) =>
            names.Count <= 1 ? string.Join("", names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

        private static readonly string[] Numbers = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        /// <summary>"one more duel", "two more duels", "15 more duels".</summary>
        private static string MoreDuels(int n) =>
            $"{(n >= 0 && n < Numbers.Length ? Numbers[n] : n.ToString(CultureInfo.InvariantCulture))} more duel{(n == 1 ? "" : "s")}";

        /// <summary>
        /// 7.2 for one counted duel: moves the records to today and this week, reads the flags (newdeck, revenge), then adds the
        /// buckets (one-on-one with stats: every per-duel key; every duel: duels, wins), the week sets (a win: the weekday and the
        /// opponent; an own-deck one-on-one win: the deck) and the last result against this opponent (one-on-one).
        /// </summary>
        private static CalendarFacts CountCalendar(Profile profile, DuelStats? stats, DuelContext context, IGameCalendar calendar, bool won, bool lost)
        {
            var career = profile.Career;
            career.StartDay(calendar.Day);
            career.StartWeek(calendar.Week);
            var opponent = context.Opponent ?? "";
            var deck = context.DeckName ?? "";
            bool safeOpponent = CareerStats.IsSafeId(opponent) && !opponent.Contains(',');
            var facts = new CalendarFacts
            {
                Calendar = calendar,
                NewDeck = !context.Loaner && deck.Length > 0 && !career.WeekSetHas(CareerStats.OwnDecks, deck),
                Revenge = safeOpponent && career.Last.TryGetValue(opponent, out var last) && last == 'L',
            };

            CareerStats.AddTo(career.DayBuckets, "duels", 1);
            CareerStats.AddTo(career.WeekBuckets, "duels", 1);
            if (won)
            {
                CareerStats.AddTo(career.DayBuckets, "wins", 1);
                CareerStats.AddTo(career.WeekBuckets, "wins", 1);
                career.WeekSetAdd(CareerStats.WinDays, (((calendar.Weekday % 7) + 7) % 7).ToString(CultureInfo.InvariantCulture));
                if (safeOpponent) career.WeekSetAdd(CareerStats.Beaten, opponent);
            }
            if (!context.Tag)
            {
                if (stats != null)
                    foreach (var key in DuelStats.Keys)
                        if (key != "duels" && key != "wins") CareerStats.AddTo(career.DayBuckets, key, Math.Max(0, stats.Value(key)));
                if (won && !context.Loaner && deck.Length > 0 && deck.Length <= CareerStats.DeckNameMax) career.WeekSetAdd(CareerStats.OwnDecks, deck);
                if (safeOpponent) career.Last[opponent] = won ? 'W' : lost ? 'L' : 'D';
            }
            return facts;
        }

        /// <summary>The offered daily and (when <see cref="IGameCalendar.WeekliesOpen"/>) each weekly, checked once per day / week id: met, held.</summary>
        private void CheckChallenges(Profile profile, DuelStats? stats, DuelContext context, IGameCalendar calendar, CalendarFacts facts, CareerResult result)
        {
            var career = profile.Career;
            var daily = DailyDef(calendar);
            if (daily != null && !career.DayAccs.ContainsKey(daily.Id) && (!context.Tag || daily.Tag) && Met(profile, daily, stats, context, facts, calendar))
            {
                career.DayAccs[daily.Id] = false;
                result.ChallengesMet.Add(daily);
            }
            if (!calendar.WeekliesOpen) return;
            foreach (var w in Weeklies)
            {
                if (career.WeekAccs.ContainsKey(w.Id) || (context.Tag && !w.Tag) || !Met(profile, w, stats, context, facts, calendar)) continue;
                career.WeekAccs[w.Id] = false;
                result.ChallengesMet.Add(w);
            }
        }

        /// <summary>
        /// 7.3's Settle: today's counted duels at the daily minimum pay the held dailies, this week's at the weekly minimum the held
        /// weeklies; each pays min(prize, week cap - paid this week) under accomplish.day / accomplish.week and is marked paid (once
        /// per day or week id, even when the cap leaves it nothing).
        /// </summary>
        private void Settle(Profile profile, IGameCalendar calendar, CareerResult result)
        {
            var career = profile.Career;
            var state = profile.Calendar;
            int cap = Math.Max(0, calendar.WeekCap);
            void Pay(Dictionary<string, bool> records, AccScope scope, string kind)
            {
                foreach (var id in records.Where(r => !r.Value).Select(r => r.Key).OrderBy(k => k, StringComparer.Ordinal).ToList())
                {
                    if (scope == AccScope.Day && id != calendar.DailyOffer) continue;
                    var def = _all.FirstOrDefault(d => d.Id == id && d.Scope == scope);
                    if (def == null) continue;   // no longer in the data: held, never paid
                    int prize = def.Pays.Count > 0 ? def.Pays[0].Where(r => r.Kind == "dp").Sum(r => r.Amount) : 0;
                    int pay = Math.Max(0, Math.Min(prize, cap - PaidThisWeek(profile, calendar)));
                    records[id] = true;
                    profile.Earn(kind, pay);
                    if (state.PaidWeek != calendar.Week) { state.PaidWeek = calendar.Week; state.PaidDp = 0; }
                    state.PaidDp = CareerStats.Sat(Math.Min(state.PaidDp, cap), pay);
                    if (scope == AccScope.Day) result.DayDp += pay; else result.WeekDp += pay;
                    var rewards = pay > 0 ? new List<AccReward> { new AccReward { Kind = "dp", Amount = pay } } : new List<AccReward>();
                    result.Earned.Add(new AccEarned { Def = def, First = true, Rewards = rewards });
                }
            }
            // Only today's offered daily pays (a held record of another id, from a hand-edited or stale save, never does), and
            // weeklies only while they are open.
            if (career.ChallengeDay == calendar.Day && calendar.DuelsToday >= calendar.DailyMin) Pay(career.DayAccs, AccScope.Day, Ledger.AccomplishDay);
            if (career.ChallengeWeek == calendar.Week && calendar.WeekliesOpen && calendar.DuelsThisWeek >= calendar.WeeklyMin) Pay(career.WeekAccs, AccScope.Week, Ledger.AccomplishWeek);
        }

        /// <summary>Career tiers newly met, paid under <paramref name="kind"/> (a tier crossed in play, or the back-fill's).
        /// Hidden entries only with <paramref name="secrets"/>: after a duel that really ended, never on load.</summary>
        private void Tiers(Profile profile, string kind, CareerResult result, string date, bool backfill, bool secrets)
        {
            var career = profile.Career;
            bool trophyBefore = TrophyReached(profile);
            foreach (var d in _all)
            {
                if (d.Scope != AccScope.Career || d.Count.Length == 0) continue;
                if (d.Hidden && !secrets) continue;
                int value = Value(profile, d.Count);
                career.Earned.TryGetValue(d.Id, out var rec);
                int tier = rec?.Tier ?? 0;
                while (tier < d.Tiers.Count && tier < d.Pays.Count && value >= d.Tiers[tier])
                {
                    if (rec == null) career.Earned[d.Id] = rec = new AccRecord { Id = d.Id, First = date };
                    if (rec.First.Length == 0) rec.First = date;
                    var earned = new AccEarned { Def = d, Tier = tier + 1, Backfill = backfill, Rewards = d.Pays[tier].ToList() };
                    Grant(profile, d, earned.Rewards, kind, result, tier);
                    tier++;
                    rec.Tier = tier;
                    result.Earned.Add(earned);
                    if (tier == 1) result.Events.Add("accomplish:" + d.Id);
                }
                // A poster on a later tier is listed in the Locker from the tier before it.
                if (rec != null)
                    for (int g = 0; g < d.Pays.Count; g++)
                        foreach (var r in d.Pays[g])
                            if (r.Kind == "poster" && rec.Tier >= Math.Max(1, g)) profile.Seen.Add(PosterSeenPrefix + r.Id);
            }
            if (!trophyBefore && TrophyReached(profile)) result.Events.Add("careertrophy");
        }

        /// <summary>Some listed career line reached a tier paying a poster (the save's first T4, in the shipped data).</summary>
        private bool TrophyReached(Profile profile) =>
            _all.Any(d => d.Scope == AccScope.Career && !d.Hidden && profile.Career.Earned.TryGetValue(d.Id, out var rec)
                          && d.Pays.Take(Math.Min(rec.Tier, d.Pays.Count)).Any(g => g.Any(r => r.Kind == "poster")));

        /// <summary>Pays one reward group: DP under <paramref name="kind"/>, tokens, a scene, a keepsake, a card back or a mat tint (owned, not put on), a gift recipe; titles and
        /// posters are owned by the record, a poster listed in the Locker from here.</summary>
        private void Grant(Profile profile, AccDef d, List<AccReward> rewards, string kind, CareerResult result, int tierIndex)
        {
            foreach (var r in rewards)
            {
                switch (r.Kind)
                {
                    case "dp" when kind == Ledger.AccomplishDuel:
                        profile.Earn(Ledger.AccomplishDuel, r.Amount);
                        result.FirstDp += r.Amount;
                        break;
                    case "dp" when kind == Ledger.AccomplishCareer:
                        profile.Earn(Ledger.AccomplishCareer, r.Amount);
                        result.CareerDp += r.Amount;
                        break;
                    case "dp" when kind == Ledger.AccomplishBackfill:
                        profile.Earn(Ledger.AccomplishBackfill, r.Amount);
                        result.BackfillDp += r.Amount;
                        break;
                    case "tokens":
                        profile.Tokens += r.Amount;   // the one token write (no ledger for tokens, as every grant today)
                        break;
                    case "scene":
                        if (!result.Scenes.Contains(r.Id)) result.Scenes.Add(r.Id);
                        break;
                    case "poster":
                        profile.Seen.Add(PosterSeenPrefix + r.Id);
                        break;
                    case "keepsake":
                        Facts.GiveKeepsake(profile, r.Code, r.Rarity, Keepsakes.SecretPrefix + d.Id);
                        break;
                    case "back":
                    case "tint":
                        profile.Road.Souvenirs.Add(r.Id);
                        break;
                    case "recipe":
                        RecipeBook.GiveGift(profile, r.Id);
                        break;
                }
            }
        }

        /// <summary>
        /// The one-time back-fill (6.3), called by the app at load: an old save's wins and losses from its record (approximate,
        /// "from Gus's memory"), counted since today, and every career tier now met paid once under accomplish.backfill.
        /// Nothing when <see cref="CareerStats.BackfillDone"/>; the caller saves.
        /// </summary>
        public CareerResult Backfill(Profile profile)
        {
            var result = new CareerResult();
            var career = profile.Career;
            if (career.BackfillDone) return result;
            // Summed wide and capped, so a hand-edited save with absurd counts still loads (old saves must load).
            const int cap = CareerStats.Cap;
            int wins = (int)Math.Min(cap, profile.Wins.Values.Sum(v => (long)Math.Max(0, v)));
            int losses = (int)Math.Min(cap, profile.Losses.Values.Sum(v => (long)Math.Max(0, v)));
            var filled = new List<string>();
            void Fill(string key, int value)
            {
                if (value <= 0) return;
                if (value > career.Total(key)) career.Totals[key] = value;
                filled.Add(key);
            }
            Fill("wins", wins);
            Fill("losses", losses);
            Fill("duels", CareerStats.Sat(wins, losses));
            var today = DateTime.Now;
            career.Since = today.Date;
            career.BackfillDone = true;
            career.FromMemory.Clear();
            career.FromMemory.AddRange(filled);
            Tiers(profile, Ledger.AccomplishBackfill, result, CareerStats.Day(today), backfill: true, secrets: false);
            if (result.Earned.Count > 0) result.Events.Add("careerbackfill");
            return result;
        }
    }
}

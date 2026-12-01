using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    public enum AccScope { Duel, Day, Week, Career }

    /// <summary>The kind of duel a counted result came from (data's <c>mode:</c> names: the lower-case name).</summary>
    public enum CareerMode { Circuit, Tag, Guest, Cup, Final, Locals, Ladder, Alley, Bracket, Road }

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
        /// <summary>The recorded result; null for the Road and settled alley stakes.</summary>
        public DuelReward? Reward;
        public DateTime When = DateTime.Now;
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

    /// <summary>One reward: dp, tokens, title, poster, album or scene; <see cref="Amount"/> for dp and tokens, <see cref="Id"/> for the rest.</summary>
    public sealed class AccReward
    {
        public string Kind = "", Id = "";
        public int Amount;
        public override string ToString() => Kind == "dp" || Kind == "tokens" ? $"{Kind}:{Amount}" : $"{Kind}:{Id}";
    }

    /// <summary>One entry of campaign/accomplishments.txt.</summary>
    public sealed class AccDef
    {
        public string Id = "", Name = "", Text = "", Count = "", HiddenHint = "", HiddenWhere = "";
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
    }

    public sealed class TitleDef { public string Id = "", Text = ""; }

    /// <summary>The repeat pay's numbers (the data's <c>rule:</c> lines).</summary>
    public sealed class AccRules { public int Unit = 25, Slots = 3, Share = 2; public bool RepeatRematches = true; }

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
        /// <summary>First-times, repeats (First false) and tiers, in that order.</summary>
        public List<AccEarned> Earned = new List<AccEarned>();
        public int FirstDp, RepeatDp, CareerDp, BackfillDp;
        /// <summary>Card Tokens paid: the tokens: rewards of the first-times and tiers earned.</summary>
        public int Tokens => Earned.Where(e => e.First || e.Tier > 0).SelectMany(e => e.Rewards).Where(r => r.Kind == "tokens").Sum(r => r.Amount);
        /// <summary>Keys of 3.3 that this duel set.</summary>
        public List<string> NewBests = new List<string>();
        /// <summary>Story triggers of 4.5: "scorebook", "accomplish:&lt;id&gt;", "careertrophy", "careerbackfill".</summary>
        public List<string> Events = new List<string>();
        /// <summary>Added: the scenes a <c>scene:</c> reward asks to play (story.txt scene ids; none in the shipped data).</summary>
        public List<string> Scenes = new List<string>();
        public int Dp => FirstDp + RepeatDp + CareerDp + BackfillDp;
    }

    /// <summary>
    /// Accomplishments (docs/dev/CAREER-SPEC-2026-12-01.md): the data (campaign/accomplishments.txt), the rules (first-time pay,
    /// repeat pay, career tiers, the streak, Many Hands, the back-fill) and the one entry point after a duel settles,
    /// <see cref="AfterDuel"/>, called outside every record method. Every DP move is <see cref="Profile.Earn"/> with one of the four
    /// accomplish kinds; tokens are the tiers' (and any reward's) <c>profile.Tokens += n</c>; no EXP. Day and week entries parse
    /// and validate and never pay or list until a calendar runs (<see cref="NullCalendar"/>).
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

        private Accomplishments() { }

        public AccDef? Find(string id) => _all.FirstOrDefault(a => a.Id == id);

        // ---- The data ----------------------------------------------------------------------------------

        private static readonly string[] Weekdays = { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };
        private static readonly string[] Modes = Enum.GetNames(typeof(CareerMode)).Select(n => n.ToLowerInvariant()).ToArray();
        private static readonly string[] Flags = { "won", "second", "tag", "own" };
        private static readonly string[] RewardKinds = { "dp", "tokens", "title", "poster", "album", "scene" };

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
            bool countSet = false, daysSet = false, dropCurrent = false;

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
                    if (countSet) _problems.Add($"{d.Id}: count: on a {Scope(d.Scope)} entry");
                    if (tiers != null) _problems.Add($"{d.Id}: tiers: on a {Scope(d.Scope)} entry");
                    if (d.Pays.Count != 1) _problems.Add($"{d.Id}: a {Scope(d.Scope)} entry pays one group");
                    if (d.Need.Count == 0) _problems.Add($"{d.Id}: need: missing");
                }
                if (d.Repeat.Count > 0 && d.Scope != AccScope.Duel) _problems.Add($"{d.Id}: repeat: on a {Scope(d.Scope)} entry");
                if (d.Scope == AccScope.Day && !daysSet) _problems.Add($"{d.Id}: a day entry needs days:");
                if (d.Scope != AccScope.Day && daysSet) _problems.Add($"{d.Id}: days: on a {Scope(d.Scope)} entry");
                if (d.Hidden && d.Pays.Any(g => g.Any(r => r.Kind == "dp"))) _problems.Add($"{d.Id}: a hidden entry pays no dp:");
                if (d.Hidden && d.Repeat.Any(r => r.Kind == "dp")) _problems.Add($"{d.Id}: a hidden entry has no repeat: dp:");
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
                        need.Clear(); tiers = null; pays = null; countSet = daysSet = false;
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
                            default: _problems.Add($"{f[0]}: unknown scope {f[1]}"); break;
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
            // A repeat: amount is paid as rule: repeat-unit, so any other amount would be silently ignored: say so.
            foreach (var d in _all)
                foreach (var r in d.Repeat)
                    if (r.Kind == "dp" && r.Amount != Rules.Unit) _problems.Add($"{d.Id}: repeat: dp:{r.Amount} isn't the repeat-unit ({Rules.Unit}): repeats pay by the rule: lines");
            // How each poster is earned, for the Locker (read once every entry is in).
            foreach (var poster in _posters) poster.Unlock = UnlockText("poster", poster.Id);
        }

        private static string Scope(AccScope scope) => scope.ToString().ToLowerInvariant();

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
                default:
                    _problems.Add($"{d.Id}: unknown key {key}: (line {lineNo})");
                    break;
            }
        }

        private List<AccReward> ReadRewards(AccDef d, string group)
        {
            var list = new List<AccReward>();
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
                else list.Add(new AccReward { Kind = kind, Id = arg });
            }
            if (list.Count == 0) _problems.Add($"{d.Id}: an empty pays: group");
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
            if (check.StartsWith("mode:", StringComparison.Ordinal))
                return Modes.Contains(check.Substring(5)) ? null : $"unknown mode {check.Substring(5)}";
            if (!SplitCheck(check, out var key, out _, out _)) return $"unknown flag or check {check}";
            return KnownKey(key) ? null : $"unknown key {key}";
        }

        private static bool KnownKey(string key)
        {
            if (key.StartsWith("career.", StringComparison.Ordinal)) return CareerStats.Keys.Contains(key.Substring(7));
            if (key.StartsWith("best.", StringComparison.Ordinal)) return CareerStats.BestKeys.Contains(key.Substring(5));
            if (key.StartsWith("day.", StringComparison.Ordinal)) return DuelStats.Keys.Contains(key.Substring(4)) || CareerStats.Keys.Contains(key.Substring(4));
            if (key.StartsWith("week.", StringComparison.Ordinal)) return DuelStats.Keys.Contains(key.Substring(5)) || CareerStats.Keys.Contains(key.Substring(5));
            return DuelStats.Keys.Contains(key);
        }

        /// <summary>"key&gt;=n", "key&lt;=n", "key==n".</summary>
        private static bool SplitCheck(string check, out string key, out string op, out int n)
        {
            key = op = ""; n = 0;
            foreach (var o in new[] { ">=", "<=", "==" })
            {
                int at = check.IndexOf(o, StringComparison.Ordinal);
                if (at <= 0) continue;
                key = check.Substring(0, at);
                op = o;
                return int.TryParse(check.Substring(at + 2), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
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

        /// <summary>What the list shows: duel and career entries (a secret once earned); day and week ones only while a calendar runs.</summary>
        public IReadOnlyList<AccDef> Listed(Profile profile, IGameCalendar? calendar = null)
        {
            bool running = calendar?.Running == true;
            return _all.Where(d => (d.Scope == AccScope.Duel || d.Scope == AccScope.Career || running) && (!d.Hidden || IsEarned(profile, d))).ToList();
        }

        /// <summary>Secrets (hidden entries) of a scope earned so far.</summary>
        public int FoundSecrets(Profile profile, AccScope scope) => _all.Count(d => d.Hidden && d.Scope == scope && IsEarned(profile, d));

        /// <summary>
        /// Repeat pay (4.1) alone: min(slots x unit, half of the win's DP in units, unit x eligible). Reads no level, no
        /// level-up and no EXP: only <see cref="DuelReward.WinDp"/> and, under <c>repeat-rematches no</c>, <see cref="DuelReward.FirstWin"/>.
        /// </summary>
        public int RepeatPay(DuelReward reward, int eligible)
        {
            int unit = Rules.Unit, w = Math.Max(0, reward.WinDp);
            int half = w / Rules.Share / unit * unit;
            if (!Rules.RepeatRematches && !reward.FirstWin) half = 0;
            return Math.Max(0, Math.Min(Rules.Slots * unit, Math.Min(half, unit * Math.Max(0, eligible))));
        }

        // ---- The rules ---------------------------------------------------------------------------------

        /// <summary>
        /// The one entry point after a duel settles; outside Circuits.Record. Null stats (a concession, a quit, a settled stake)
        /// count only the result. Pays through Profile.Earn with the four kinds; the caller saves. Order: the result (duels,
        /// wins/losses/draws, conceded/left, the deck and partner tables, the streak); then, for a duel that ended naturally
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

            // The result.
            career.Add("duels", 1);
            career.Add(won ? "wins" : lost ? "losses" : "draws", 1);
            if (conceded) career.Add("conceded", 1);
            if (context.End == DuelEnd.Left) career.Add("left", 1);
            if (context.DeckName.Length > 0)
            {
                if (!career.Decks.TryGetValue(context.DeckName, out var deck)) career.Decks[context.DeckName] = deck = new CareerDeck { Name = context.DeckName };
                deck.Duels = CareerStats.Sat(deck.Duels, 1);
                if (won) deck.Wins = CareerStats.Sat(deck.Wins, 1);
                deck.Loaner = context.Loaner;
                if (context.MainDeck.Count > 0) deck.Hash = CareerStats.Hash(context.MainDeck);
            }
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
            Streak(profile, context, won, lost, result, date);

            if (plays) CountPlays(profile, stats!, context, won, result, date);

            // In-duel accomplishments (wins of a duel that ended naturally, with stats), then the repeat pay.
            if (plays && won)
            {
                int eligible = 0;
                var repeats = new List<AccEarned>();
                foreach (var d in _all)
                {
                    if (d.Scope != AccScope.Duel || (context.Tag && !d.Tag) || !Met(profile, d, stats!, context)) continue;
                    // A record that is already there was earned at least once, whatever its count says (a hand-edited "acc <id> 0 ...").
                    if (!career.Earned.TryGetValue(d.Id, out var rec)) career.Earned[d.Id] = rec = new AccRecord { Id = d.Id };
                    else if (rec.Times <= 0) rec.Times = 1;
                    rec.Times = CareerStats.Sat(rec.Times, 1);
                    if (rec.Times == 1)
                    {
                        rec.First = date;
                        var earned = new AccEarned { Def = d, First = true, Rewards = d.Pays.Count > 0 ? d.Pays[0].ToList() : new List<AccReward>() };
                        Grant(profile, d, earned.Rewards, Ledger.AccomplishDuel, result, tierIndex: 0);
                        result.Earned.Add(earned);
                        result.Events.Add("accomplish:" + d.Id);
                    }
                    else
                    {
                        if (d.Repeats) eligible++;
                        repeats.Add(new AccEarned { Def = d, Rewards = d.Repeat.ToList() });
                    }
                }
                result.Earned.AddRange(repeats);
                if (context.Reward != null)
                {
                    int repeat = RepeatPay(context.Reward, eligible);
                    profile.Earn(Ledger.AccomplishRepeat, repeat);
                    result.RepeatDp = repeat;
                }
            }

            // Career tiers, read after this duel's counts: every counted duel but a concession or a quit (null stats included,
            // so a win counted without stats pays its tier now, not on a later duel).
            if (!quit) Tiers(profile, Ledger.AccomplishCareer, result, date, backfill: false);

            // The Scorebook's scene: the save's first accomplishment, or its third counted duel if none came first.
            bool anyEarnedNow = career.Earned.Values.Any(a => a.Times > 0 || a.Tier > 0);
            if (!(anyEarnedBefore || duelsBefore >= 3) && (anyEarnedNow || career.Total("duels") >= 3)) result.Events.Insert(0, "scorebook");
            return result;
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
                if (won && s.YouFinished && s.Tally.FinisherCode != 0) AddFinish(career, s.Base(s.Tally.FinisherCode));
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
                    if (s.Tally.FinisherCode != 0 && s.Tally.Finisher != DuelTally.Finish.None) AddFinish(career, s.Base(s.Tally.FinisherCode));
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

        /// <summary>Whether an entry's need: holds for this duel.</summary>
        private bool Met(Profile profile, AccDef d, DuelStats s, DuelContext context)
        {
            foreach (var check in d.Need)
            {
                switch (check)
                {
                    case "won": if (context.Winner != 0) return false; continue;
                    case "second": if (!s.Tally.WentSecond) return false; continue;
                    case "tag": if (!context.Tag) return false; continue;
                    case "own": if (context.Loaner) return false; continue;
                }
                if (check.StartsWith("mode:", StringComparison.Ordinal))
                {
                    if (context.Mode.ToString().ToLowerInvariant() != check.Substring(5)) return false;
                    continue;
                }
                if (!SplitCheck(check, out var key, out var op, out var n)) return false;
                int value;
                if (key.StartsWith("career.", StringComparison.Ordinal) || key.StartsWith("best.", StringComparison.Ordinal)) value = Value(profile, key);
                else if (key.StartsWith("day.", StringComparison.Ordinal) || key.StartsWith("week.", StringComparison.Ordinal)) return false;   // no calendar yet
                else if (DuelStats.Keys.Contains(key)) value = s.Value(key);
                else return false;
                bool ok = op == ">=" ? value >= n : op == "<=" ? value <= n : value == n;
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>Career tiers newly met, paid under <paramref name="kind"/> (a tier crossed in play, or the back-fill's).</summary>
        private void Tiers(Profile profile, string kind, CareerResult result, string date, bool backfill)
        {
            var career = profile.Career;
            bool trophyBefore = TrophyReached(profile);
            foreach (var d in _all)
            {
                if (d.Scope != AccScope.Career || d.Count.Length == 0) continue;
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

        /// <summary>Some career line reached a tier paying a poster (the save's first T4, in the shipped data).</summary>
        private bool TrophyReached(Profile profile) =>
            _all.Any(d => d.Scope == AccScope.Career && profile.Career.Earned.TryGetValue(d.Id, out var rec)
                          && d.Pays.Take(Math.Min(rec.Tier, d.Pays.Count)).Any(g => g.Any(r => r.Kind == "poster")));

        /// <summary>Pays one reward group: DP under <paramref name="kind"/>, tokens, a scene; titles and posters are owned by the record.</summary>
        private static void Grant(Profile profile, AccDef d, List<AccReward> rewards, string kind, CareerResult result, int tierIndex)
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
            Tiers(profile, Ledger.AccomplishBackfill, result, CareerStats.Day(today), backfill: true);
            if (result.Earned.Count > 0) result.Events.Add("careerbackfill");
            return result;
        }
    }
}

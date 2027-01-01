using System.Text;
using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using Ygo.Engine.Protocol;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// `--career-test [--break step,...]`: the Career and Accomplishments (JAK-57, docs/dev/CAREER-SPEC-2026-12-01.md 8.3), driven
/// through the engine with hand-built duel stats, scripted core messages and six seeded CPU duels; also a section of
/// `--campaign-test`. Fifteen steps: 1 the shipped data, 2 each in-duel accomplishment's edges, 3 the observer on scripted
/// messages, 4 the observer on seeded duels against an independent recount, 5 repeat pay, 6 first-times and tiers once, 7 the
/// modes, 8 the streak, 9 Many Hands, 10 the save, 11 the back-fill, 12 the dormant day/week/hidden grammar, 13 the source
/// guard, 14 titles and posters, 15 the hook outside the record methods. Every line states one rule and fails when it is
/// broken. `--break` feeds a step the broken rule's expectation (the names are in <see cref="Breaks"/>): the run must then
/// FAIL on that step's line. Scratch saves go to a temp folder and are removed; no real save is touched.
/// </summary>
public static class CareerTest
{
    /// <summary>The steps `--break` can feed a wrong expectation, to see their line fail (one a step, in step order).</summary>
    public static readonly string[] Breaks =
    {
        "data", "edges", "observer", "seeded", "repeat", "once", "modes", "streak", "hands", "save", "backfill", "dormant", "guard", "cosmetics", "hook",
        // 16 bests (ties, the lowest-LP guard) and 17 hardening (hand-edited saves and data).
        "besttie", "bestguard", "hardhands", "hardacc", "harddup", "hardcap", "hardtwice",
        // 18 per-card stunts (JAK-154).
        "cards",
    };

    // Cards the scripted sequences use (their types come from the card database).
    private const uint Sangan = 26202165, GeminiElf = 69140098, PotOfGreed = 55144522, Typhoon = 5318639, MirrorForce = 44095762,
        CallOfTheHaunted = 97077563, SolemnWarning = 84749824, SheepToken = 73915052, Utopia = 84013237, BlackLusterSoldier = 5405694,
        BlackLusterRitual = 55761792, Stardust = 44508094;

    /// <summary>
    /// The 29 in-duel accomplishments: the 26 of spec 3.5 with their repeat amounts rated 25, 50 or 100 (ECONOMY-TARGETS 4, choice c;
    /// JAK-154), then the three per-card stunts (need: card:); id, need:, first pay, repeat pay ("" for none).
    /// </summary>
    internal static readonly (string id, string need, string first, string repeat)[] DuelTable =
    {
        ("heavy-hitter", "won bighit>=3000", "dp:100", ""),
        ("knockout", "won bighit>=8000", "dp:250", "dp:100"),
        ("one-turn", "won turndmg>=8000", "dp:250", "dp:50"),
        ("spotless", "won taken==0", "dp:100", "dp:25"),
        ("last-light", "won lowlp<=500", "dp:250", ""),
        ("turnabout", "won gap>=5000", "dp:250", ""),
        ("swarm", "won turnsummons>=5", "dp:100", "dp:25"),
        ("grand-parade", "won turnsummons>=10", "dp:250", "dp:100"),
        ("effect-engine", "won effectmon>=8", "dp:100", "dp:25"),
        ("trapper", "won traps>=4", "dp:100", "dp:25"),
        ("spellbook", "won spells>=6", "dp:100", "dp:25"),
        ("full-hand", "won monsters>=1 spells>=1 traps>=1 moneffects>=1", "dp:100", ""),
        ("chain-gang", "won chainlen>=4", "dp:100", "dp:50"),
        ("quick-draw", "won turns<=4", "dp:250", "dp:50"),
        ("second-wind", "won second turns<=6", "dp:250", "dp:25"),
        ("late-surge", "won second turndmg>=8000", "dp:250", "dp:100"),
        ("old-school", "won finnormal==1", "dp:100", ""),
        ("big-finish", "won finextra==1", "dp:100", ""),
        ("fireworks", "won fineffect==1", "dp:100", ""),
        ("full-spectrum", "won extrakinds>=3", "dp:250", "dp:100"),
        ("clean-sweep", "won turnkills>=3", "dp:100", "dp:50"),
        ("open-road", "won direct>=4", "dp:100", "dp:25"),
        ("deep-pockets", "won turnextradraws>=4", "dp:100", "dp:50"),
        ("steep-price", "won paid>=4000", "dp:100", ""),
        ("long-haul", "won turns>=20", "title:marathoner", ""),
        ("tag-closer", "won tag youfinished==1", "dp:100", "dp:25"),
        ("pot-luck", "won own card:55144522,35261759,49238328,67169062,98672567", "dp:100", "dp:25"),
        ("clean-slate", "won own card:12580477,53129443,18144506,19613556", "dp:100", "dp:25"),
        ("first-aces", "won own card:89631139,74677422,46986414", "dp:100", "dp:25"),
    };

    /// <summary>The per-card stunts (need: card:) of the shipped data.</summary>
    internal static readonly string[] CardStunts = { "pot-luck", "clean-slate", "first-aces" };

    /// <summary>The 24 career lines of spec 3.6: id, count:, tiers.</summary>
    internal static readonly (string id, string count, int[] tiers)[] CareerTable =
    {
        ("trapsmith", "career.traps", new[] { 50, 250, 1000, 3000 }),
        ("spellwright", "career.spells", new[] { 100, 500, 2000, 6000 }),
        ("summoner", "career.monsters", new[] { 150, 1000, 4000, 12000 }),
        ("effect-collector", "career.effectmon", new[] { 150, 1000, 3500, 10000 }),
        ("plain-and-proud", "career.normalmon", new[] { 25, 100, 400, 1000 }),
        ("fuser", "career.fusion", new[] { 20, 100, 400, 1200 }),
        ("tuner", "career.synchro", new[] { 20, 100, 400, 1200 }),
        ("stacker", "career.xyz", new[] { 20, 100, 400, 1200 }),
        ("linker", "career.link", new[] { 20, 100, 400, 1200 }),
        ("rite", "career.ritual", new[] { 5, 25, 100, 300 }),
        ("offering", "career.tribute", new[] { 10, 50, 200, 600 }),
        ("damage-dealer", "career.dealt", new[] { 100000, 500000, 2000000, 6000000 }),
        ("slow-burn", "career.burndmg", new[] { 25000, 100000, 500000, 1500000 }),
        ("straight-shot", "career.direct", new[] { 50, 300, 1000, 3000 }),
        ("wrecker", "career.battlekills", new[] { 50, 250, 1000, 4000 }),
        ("victor", "career.wins", new[] { 10, 50, 250, 1000, 2500 }),
        ("well-met", "career.beaten", new[] { 10, 25, 50, 80 }),
        ("spotless-run", "career.flawless", new[] { 1, 10, 50, 200 }),
        ("never-out", "career.comeback", new[] { 1, 10, 30, 100 }),
        ("from-behind", "career.secondwins", new[] { 10, 40, 150, 500 }),
        ("chain-maker", "career.links", new[] { 250, 1500, 6000, 18000 }),
        ("bookworm", "career.drawn", new[] { 300, 2000, 6000, 18000 }),
        ("many-hands", "career.owndeckswon", new[] { 3, 10, 25, 50 }),
        ("streaker", "best.streak", new[] { 5, 10, 20, 40 }),
    };

    /// <summary>The 26 titles of spec 3.7.</summary>
    internal static readonly (string id, string text)[] TitleTable =
    {
        ("trapsmith", "Trapsmith"), ("spellwright", "Spellwright"), ("summoner", "Summoner"), ("effect-collector", "Engine Room Regular"),
        ("plain-and-proud", "Plain and Proud"), ("fuser", "Melting Pot"), ("tuner", "In Tune"), ("stacker", "Rank and File"), ("linker", "Linked Up"),
        ("rite", "Keeper of Rites"), ("offering", "Heavy Offering"), ("damage-dealer", "Damage Dealer"), ("slow-burn", "Slow Burn"),
        ("straight-shot", "Straight Shooter"), ("wrecker", "Wrecking Crew"), ("victor", "Victor"), ("victor-legend", "Shop Legend"), ("well-met", "Well Met"),
        ("spotless-run", "Not a Scratch"), ("never-out", "Never Out"), ("from-behind", "From Behind"), ("chain-maker", "Chain Maker"), ("bookworm", "Bookworm"),
        ("many-hands", "Many Hands"), ("streaker", "On a Roll"), ("marathoner", "Marathoner"),
    };

    /// <summary>The 24 trophy posters' inks (spec 3.8).</summary>
    internal static readonly (string id, string ink)[] PosterTable =
    {
        ("trapsmith", "#8A3FB8"), ("spellwright", "#2F6FB8"), ("summoner", "#B8432F"), ("effect-collector", "#C8901E"), ("plain-and-proud", "#8A8A80"),
        ("fuser", "#7A4FB8"), ("tuner", "#2F9AA8"), ("stacker", "#3F3F8A"), ("linker", "#2F8A5A"), ("rite", "#5A3F8A"), ("offering", "#8A5A2F"),
        ("damage-dealer", "#B82F4F"), ("slow-burn", "#D9733F"), ("straight-shot", "#C83F3F"), ("wrecker", "#6A6F78"), ("victor", "#1F8A5A"),
        ("well-met", "#2F6FB8"), ("spotless-run", "#3FB8A8"), ("never-out", "#B8862F"), ("from-behind", "#4F8A3F"), ("chain-maker", "#5A6F8A"),
        ("bookworm", "#8A6A3F"), ("many-hands", "#B85A8A"), ("streaker", "#C8A24A"),
    };

    /// <summary>The nine in-duel accomplishments with no repeat pay (spec 3.5).</summary>
    internal static readonly string[] NoRepeat =
        { "heavy-hitter", "last-light", "turnabout", "steep-price", "old-school", "big-finish", "fireworks", "full-hand", "long-haul" };

    public static int Run(string root, string[] args) =>
        Run(SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")), root, args);

    public static int Run(ICardDataProvider cards, string root, string[]? args = null)
    {
        var broken = new HashSet<string>();
        for (int i = 0; args != null && i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        Console.WriteLine("\nThe Career and Accomplishments (JAK-57):");
        if (broken.Count > 0) Console.WriteLine($"  --career-test with the broken rule's expectation for: {string.Join(", ", broken)} (those lines must FAIL)");

        var campaignDir = Path.Combine(root, "campaign");
        var story = Story.Load(Path.Combine(campaignDir, "story.txt"));
        bool SceneExists(string id) => story.Scenes.Any(s => s.Id == id);
        var data = Accomplishments.Load(campaignDir, SceneExists);
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-career-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            Step1Data(Check, Br, data);
            Step2Edges(Check, Br, data, cards);
            Step3Observer(Check, Br, cards);
            Step4Seeded(Check, Br, cards, root);
            var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
            var circuits = Circuits.Load(Path.Combine(campaignDir, "circuits.txt"), roster);
            var library = Library.Load(Path.Combine(campaignDir, Library.CupsFile), roster, circuits);
            var guests = GuestList.Load(Path.Combine(campaignDir, "guests.txt"), roster, library);
            Step5Repeat(Check, Br, data, circuits, campaignDir, SceneExists);
            Step6Once(Check, Br, data, cards);
            Step7Modes(Check, Br, data, cards, campaignDir, SceneExists);
            Step8Streak(Check, Br, data, cards);
            Step9Hands(Check, Br, data, cards);
            Step10Save(Check, Br, data, cards, scratch);
            Step11Backfill(Check, Br, data, cards, root, scratch);
            Step12Dormant(Check, Br, data, cards, SceneExists, campaignDir);
            Step13Guard(Check, Br, root);
            Step14Cosmetics(Check, Br, data, cards, circuits);
            Step15Hook(Check, Br, data, root, roster, circuits, library, guests);
            Step16Bests(Check, Br, data, cards);
            Step17Hardening(Check, Br, data, cards, scratch);
            Step18Cards(Check, Br, data, cards, SceneExists, campaignDir);
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        Console.WriteLine(failures == 0 ? $"\nAll {passed} Career checks passed." : $"\n{failures} Career check(s) failed ({passed} passed).");
        return failures == 0 ? 0 : 1;
    }

    // ---------------- shared helpers ----------------

    /// <summary>A save that never looks old (spec 6.2 and trap 11): the back-fill already done.</summary>
    internal static Profile Fresh(int exp = 0)
    {
        var p = new Profile { Exp = exp };
        p.Career.BackfillDone = true;
        p.Career.Since = new DateTime(2026, 12, 1);
        return p;
    }

    internal static CareerContext Ctx(int winner = 0, CareerMode mode = CareerMode.Circuit, DuelReward? reward = null, bool tag = false,
        bool loaner = false, DuelEnd end = DuelEnd.Natural, string deck = "test deck", IReadOnlyList<uint>? main = null, string opponent = "vera",
        string partner = "") => new CareerContext
        {
            Mode = mode, End = end, Winner = winner, Reward = reward, Tag = tag, Loaner = loaner, DeckName = deck,
            MainDeck = main ?? Array.Empty<uint>(), Opponent = opponent, Partner = partner, When = new DateTime(2026, 12, 2),
        };

    /// <summary>Neutral stats: a duel won in 10 turns going first, nothing played, no damage either way.</summary>
    internal static DuelStats Blank(ICardDataProvider? cards = null, bool tag = false)
    {
        var tally = new DuelTally(cards, 0) { FirstPlayer = 0, Turns = 10, Winner = 0 };
        return new DuelStats(tally, cards, tag ? () => true : null);
    }

    /// <summary>
    /// "Full stats" (spec 7.3): every one-on-one in-duel accomplishment that can be met together, 16 of them with repeat pay
    /// (knockout, one-turn, spotless, swarm, grand-parade, effect-engine, trapper, spellbook, chain-gang, quick-draw,
    /// second-wind, late-surge, full-spectrum, clean-sweep, open-road, deep-pockets) and four first-time only (heavy-hitter,
    /// full-hand, big-finish, steep-price).
    /// </summary>
    internal static DuelStats Full(ICardDataProvider? cards = null)
    {
        var t = new DuelTally(cards, 0)
        {
            FirstPlayer = 1, Turns = 4, Winner = 0, BiggestHit = 8000, MostDamageInATurn = 8000, MostSummonsInATurn = 10, DamageTaken = 0,
            Finisher = DuelTally.Finish.Extra, FinisherCode = Stardust,
        };
        return new DuelStats(t, cards)
        {
            Monsters = 12, EffectMonsters = 8, NormalMonsters = 1, Spells = 6, Traps = 4, MonsterEffects = 3, Summons = 12, SpecialSummons = 9,
            Fusion = 1, Synchro = 1, Xyz = 1, Links = 6, Drawn = 9, ExtraDraws = 4, MostExtraDrawsInATurn = 4, Direct = 4, Attacks = 6,
            BattleKills = 3, MostBattleKillsInATurn = 3, Dealt = 8000, BattleDamage = 8000, Paid = 4000, LongestChain = 4, LowestLpDamage = 8000,
        };
    }

    internal static readonly string[] FullRepeats =
    {
        "knockout", "one-turn", "spotless", "swarm", "grand-parade", "effect-engine", "trapper", "spellbook", "chain-gang", "quick-draw",
        "second-wind", "late-surge", "full-spectrum", "clean-sweep", "open-road", "deep-pockets",
    };

    internal static readonly string[] FullFirstOnly = { "heavy-hitter", "full-hand", "big-finish", "steep-price" };

    private static int Earned(Profile p, string kind) => p.DpEarned.TryGetValue(kind, out var v) ? v : 0;
    private static int Times(Profile p, string id) => p.Career.Earned.TryGetValue(id, out var r) ? r.Times : 0;
    private static int Tier(Profile p, string id) => p.Career.Earned.TryGetValue(id, out var r) ? r.Tier : 0;
    private static string Rewards(IEnumerable<AccReward> list) => string.Join(" ", list.Select(r => r.ToString()).OrderBy(s => s, StringComparer.Ordinal));

    // ---------------- 1. data ----------------

    private static void Step1Data(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data)
    {
        Console.WriteLine("\n 1. Data (campaign/accomplishments.txt, spec 3.5-3.8 and 5):");
        Check($"the shipped file parses with 0 problems{(data.Problems.Count > 0 ? ": " + string.Join(" | ", data.Problems.Take(8)) : "")}", data.Problems.Count == 0 && data.All.Count > 0);
        // Listed entries and what they pay; the secrets (SECRETS-R1-SPEC 2, SECRETS-R2-SPEC 2, SECRETS-R3-SPEC 2 and SECRETS-R4-SPEC 2, JAK-60: 40 hidden) are SecretsTest's.
        var listed = data.All.Where(d => !d.Hidden).ToList();
        int duels = listed.Count(d => d.Scope == AccScope.Duel), careers = listed.Count(d => d.Scope == AccScope.Career);
        int tiers = listed.Where(d => d.Scope == AccScope.Career).Sum(d => d.Tiers.Count);
        int titles = data.Titles.Count(t => !data.SecretOnly("title", t.Id)), posters = data.Posters.Count(p => !data.SecretOnly("poster", p.Id));
        // The week at Gus's Stage 2 (CALENDAR-SPEC 7.1) appends 10 day and 5 week entries.
        int days = data.All.Count(d => d.Scope == AccScope.Day), weeks = data.All.Count(d => d.Scope == AccScope.Week), hidden = data.All.Count(d => d.Hidden);
        int wantDuels = Br("data") ? 30 : 29;
        Check($"{duels} duel and {careers} career entries ({tiers} tiers), {titles} titles, {posters} posters, {days} day, {weeks} week, {hidden} hidden "
              + $"(want {wantDuels}, 24 (97), 26, 24, 10, 5, 40; the first four listed ones only)",
            duels == wantDuels && careers == 24 && tiers == 97 && titles == 26 && posters == 24 && days == 10 && weeks == 5 && hidden == 40);
        var bad = new List<string>();
        foreach (var (id, need, first, repeat) in DuelTable)
        {
            var d = data.Find(id);
            if (d == null || d.Scope != AccScope.Duel) { bad.Add($"{id} missing"); continue; }
            if (string.Join(" ", d.Need) != need) bad.Add($"{id} need: {string.Join(" ", d.Need)}");
            if (d.Pays.Count != 1 || Rewards(d.Pays[0]) != first) bad.Add($"{id} pays: {string.Join("; ", d.Pays.Select(Rewards))}");
            if (Rewards(d.Repeat) != repeat) bad.Add($"{id} repeat: {Rewards(d.Repeat)}");
            if (d.Tag != (id == "tag-closer")) bad.Add($"{id} tag: {d.Tag}");
        }
        Check($"every in-duel entry's need:, first pay, repeat pay and tag: equal 3.5 ({DuelTable.Length}){(bad.Count > 0 ? ": " + string.Join(", ", bad.Take(6)) : "")}", bad.Count == 0);
        bad.Clear();
        foreach (var (id, count, want) in CareerTable)
        {
            var d = data.Find(id);
            if (d == null || d.Scope != AccScope.Career) { bad.Add($"{id} missing"); continue; }
            if (d.Count != count) bad.Add($"{id} count: {d.Count}");
            if (!d.Tiers.SequenceEqual(want)) bad.Add($"{id} tiers: {string.Join(",", d.Tiers)}");
            var pays = new List<string> { "dp:100", "dp:400", Rewards(new[] { new AccReward { Kind = "tokens", Amount = 1 }, new AccReward { Kind = "title", Id = id } }),
                Rewards(new[] { new AccReward { Kind = "dp", Amount = 1500 }, new AccReward { Kind = "poster", Id = id } }) };
            if (id == "victor") pays.Add("title:victor-legend");
            var got = d.Pays.Select(Rewards).ToList();
            if (!got.SequenceEqual(pays)) bad.Add($"{id} pays: {string.Join("; ", got)}");
        }
        Check($"every career line's count:, tiers and pays equal 3.6 (T1 dp:100, T2 dp:400, T3 tokens:1 + title, T4 dp:1500 + poster; Victor T5 title:victor-legend)"
              + (bad.Count > 0 ? ": " + string.Join(", ", bad.Take(6)) : ""), bad.Count == 0);
        bad.Clear();
        foreach (var (id, text) in TitleTable)
            if (data.Titles.FirstOrDefault(t => t.Id == id) is not { } t) bad.Add($"title {id} missing");
            else if (t.Text.Length == 0 || t.Text.Length > 22) bad.Add($"title {id} text {t.Text}");
        foreach (var (id, ink) in PosterTable)
            if (data.Posters.FirstOrDefault(p => p.Id == id) is not { } p) bad.Add($"poster {id} missing");
            else if (p.Card != 0 || !string.Equals(p.Ink, ink, StringComparison.OrdinalIgnoreCase)) bad.Add($"poster {id} card {p.Card} ink {p.Ink}");
        Check($"the 26 titles of 3.7 (at most 22 characters) and the 24 posters of 3.8 (ink only, Card 0, their inks){(bad.Count > 0 ? ": " + string.Join(", ", bad.Take(6)) : "")}", bad.Count == 0);
        var repeatless = listed.Where(d => d.Scope == AccScope.Duel && !d.Repeats).Select(d => d.Id).OrderBy(s => s).ToList();
        Check($"the nine have repeat: none and no other listed entry does ({string.Join(", ", repeatless)})", repeatless.SequenceEqual(NoRepeat.OrderBy(s => s)));
        var r = data.Rules;
        Check($"the four rules (JAK-154): unit {r.Unit}, slots {r.Slots} (want 4), share {r.Share} (want 1: the cap is the win's DP), rematches {(r.RepeatRematches ? "yes" : "no")}",
            r.Unit == 25 && r.Slots == 4 && r.Share == 1 && r.RepeatRematches);
        // Every repeat amount is a rating: 25 (common), 50 (hard) or 100 (rare).
        var amounts = data.All.Where(d => d.Scope == AccScope.Duel && d.Repeats).Select(d => $"{d.Id} {d.RepeatDp}").ToList();
        var offScale = data.All.Where(d => d.Scope == AccScope.Duel && d.Repeats && d.RepeatDp is not (25 or 50 or 100)).Select(d => d.Id).ToList();
        int rare = data.All.Count(d => d.RepeatDp == 100), hard = data.All.Count(d => d.RepeatDp == 50), common = data.All.Count(d => d.RepeatDp == 25);
        Check($"every repeat amount is 25, 50 or 100 ({common} common, {hard} hard, {rare} rare; want 11, 5, 4){(offScale.Count > 0 ? ": off the scale " + string.Join(", ", offScale) : "")}",
            offScale.Count == 0 && common == 11 && hard == 5 && rare == 4);
        int pool = data.All.Where(d => d.Scope == AccScope.Duel).Sum(d => d.Pays.SelectMany(g => g).Where(x => x.Kind == "dp").Sum(x => x.Amount))
                   + data.All.Where(d => d.Scope == AccScope.Career).Sum(d => d.Pays.SelectMany(g => g).Where(x => x.Kind == "dp").Sum(x => x.Amount));
        int tokens = listed.Sum(d => d.Pays.SelectMany(g => g).Where(x => x.Kind == "tokens").Sum(x => x.Amount));
        // 51,850 before JAK-154, plus the three per-card stunts' 100 each.
        Check($"the once-per-save pool is 52,150 DP and 24 tokens, secrets aside ({pool:N0} DP, {tokens} tokens)", pool == 52150 && tokens == 24);
    }

    // ---------------- 18. per-card stunts (JAK-154) ----------------

    private const uint DarkMagician = 46986414, DarkMagicianAltArt = 36996508, Raigeki = 12580477;

    /// <summary>Stats from scripted messages: one card played by <paramref name="controller"/> (a Spell from the hand, or a Normal
    /// Summon), a won one-on-one duel in 10 turns going first in which you took damage (so Spotless is not met).</summary>
    private static DuelStats Played(ICardDataProvider cards, uint code, int controller, bool spell)
    {
        var tally = new DuelTally(cards, 0);
        var stats = new DuelStats(tally, cards);
        var msgs = new List<byte[]> { M.NewTurn(controller), M.NewPhase(Phase.Main1) };
        if (spell) msgs.AddRange(new[]
        {
            M.Move(code, controller, Location.Hand, 1, M.FD, controller, Location.SZone, 2, M.FUS, 0x2000400u), M.Chain(code, controller, Location.SZone, 2, M.FUS, 1),
            M.Solving(1), M.Solved(1), M.ChainEnd(), M.Move(code, controller, Location.SZone, 2, M.FUS, controller, Location.Grave, 0, M.FUS, 0x400u),
        });
        else msgs.AddRange(M.NormalSummon(code, controller, 2));
        foreach (var m in msgs) { tally.Observe(m); stats.Observe(m); }
        tally.FirstPlayer = 0;
        tally.Turns = 10;
        tally.Winner = 0;
        tally.DamageTaken = 100;
        stats.LowestLpDamage = 7900;
        return stats;
    }

    private static void Step18Cards(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, Func<string, bool> sceneExists,
        string campaignDir)
    {
        Console.WriteLine("\n 18. Per-card stunts (need: card:, ECONOMY-TARGETS 4, JAK-154):");
        // Every id a shipped card: list names is a card in the card data and its base code (a typo would never be met).
        {
            var ids = data.All.SelectMany(d => d.Need.Where(n => n.StartsWith("card:", StringComparison.Ordinal)).SelectMany(n => n.Substring(5).Split(','))
                .Select(c => (d.Id, code: uint.Parse(c)))).ToList();
            var bad = ids.Where(x => cards.Get(x.code) is not { } info || info.Alias != 0).Select(x => $"{x.Id} {x.code}").ToList();
            if (Br("cards")) bad.Clear();
            Check($"the shipped card: lists name {ids.Count} ids in {ids.Select(x => x.Id).Distinct().Count()} entries, each a card in the data and its base code"
                  + (bad.Count > 0 ? ": not " + string.Join(", ", bad) : ""), ids.Count > 0 && bad.Count == 0 && !Br("cards"));
        }
        var rematch = new DuelReward { WinDp = Circuits.RepeatWinDp, FirstWin = false };
        // A save that has met every in-duel entry once: what a duel meets is a repeat.
        Profile Seasoned()
        {
            var p = Fresh();
            foreach (var d in data.All.Where(x => x.Scope == AccScope.Duel)) p.Career.Earned[d.Id] = new AccRecord { Id = d.Id, Times = 1, First = "2026-12-01" };
            return p;
        }
        List<string> Met(CareerResult r) => r.Earned.Where(e => e.Tier == 0 && e.Def.Scope == AccScope.Duel).Select(e => e.Def.Id).ToList();

        // Your own Pot of Greed from the hand: Pot Luck, first time 100, then its own 25 as a repeat; the opponent's never.
        {
            var p = Fresh();
            var first = data.AfterDuel(p, Played(cards, PotOfGreed, 0, spell: true), Ctx(reward: rematch));
            var again = data.AfterDuel(p, Played(cards, PotOfGreed, 0, spell: true), Ctx(reward: rematch));
            var q = Fresh();
            var theirs = data.AfterDuel(q, Played(cards, PotOfGreed, 1, spell: true), Ctx(reward: rematch));
            bool wantTheirs = Br("cards");
            Check($"your own Pot of Greed in a won natural duel meets Pot Luck ({string.Join(", ", Met(first))}: first-time {first.FirstDp}); the next such win repeats it at its own "
                  + $"amount ({again.RepeatDp}, met {string.Join(", ", Met(again))}); the opponent's Pot of Greed meets nothing ({string.Join(", ", Met(theirs))})",
                Met(first).Contains("pot-luck") && first.FirstDp == 100 && Met(again).SequenceEqual(new[] { "pot-luck" }) && again.RepeatDp == 25
                && Met(theirs).Contains("pot-luck") == wantTheirs && Times(q, "pot-luck") == (wantTheirs ? 1 : 0));
        }
        // Every printing counts: an alternate-art Dark Magician summoned meets First Aces (listed by its base id), and an entry that
        // lists the alternate-art id is met by the base card.
        {
            var p = Fresh();
            var alt = data.AfterDuel(p, Played(cards, DarkMagicianAltArt, 0, spell: false), Ctx(reward: rematch));
            var byAlt = Accomplishments.Parse(File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName))
                + $"\nacc: alt-test | duel | Alt Test\ntext: t\nneed: won own card:{DarkMagicianAltArt}\npays: dp:100\n", sceneExists);
            var q = Fresh();
            byAlt.AfterDuel(q, Played(cards, DarkMagician, 0, spell: false), Ctx(reward: rematch));
            Check($"by base code: an alternate-art Dark Magician ({DarkMagicianAltArt}, alias {cards.Get(DarkMagicianAltArt)?.Alias}) summoned meets First Aces ({Times(p, "first-aces")}); "
                  + $"an entry listing the alternate art is met by the base card ({Times(q, "alt-test")}; problems {byAlt.Problems.Count})",
                cards.Get(DarkMagicianAltArt)?.Alias == DarkMagician && Times(p, "first-aces") == 1 && Times(q, "alt-test") == 1 && byAlt.Problems.Count == 0);
        }
        // A listed id the card data renumbered reads as its new id (CardRenumbers.Current).
        {
            var before = CardRenumbers.Current;
            int met, unmapped;
            try
            {
                var listed = Accomplishments.Parse(File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName))
                    + "\nacc: renumber-test | duel | Renumber Test\ntext: t\nneed: won own card:999000001\npays: dp:100\n", sceneExists);
                CardRenumbers.Use(CardRenumbers.Empty);
                var p = Fresh();
                listed.AfterDuel(p, Played(cards, PotOfGreed, 0, spell: true), Ctx(reward: rematch));
                unmapped = Times(p, "renumber-test");
                CardRenumbers.Use(CardRenumbers.Parse($"999000001 {PotOfGreed}\n"));
                var q = Fresh();
                listed.AfterDuel(q, Played(cards, PotOfGreed, 0, spell: true), Ctx(reward: rematch));
                met = Times(q, "renumber-test");
            }
            finally { CardRenumbers.Use(before); }
            Check($"a listed id renumbered to Pot of Greed is met by it once the table maps it ({met}), not without the table ({unmapped})", met == 1 && unmapped == 0);
        }
        // Only your own deck, a natural end, a won one-on-one duel with stats.
        {
            var rows = new List<string>();
            bool ok = true;
            void Row(string name, Func<Profile, CareerResult> run, bool want)
            {
                var p = Seasoned();
                var r = run(p);
                bool got = Met(r).Contains("clean-slate");
                if (Br("cards") && name.StartsWith("a loaner")) want = !want;
                rows.Add($"{name} {(got ? "met" : "not met")} (repeat {r.RepeatDp})");
                ok &= got == want && (got || r.RepeatDp == 0);
            }
            DuelStats Raigeki0() => Played(cards, Raigeki, 0, spell: true);
            Row("own deck, natural win:", p => data.AfterDuel(p, Raigeki0(), Ctx(reward: rematch)), true);
            Row("a loaner deck:", p => data.AfterDuel(p, Raigeki0(), Ctx(reward: rematch, loaner: true)), false);
            Row("a win at the alley's turn cap:", p => data.AfterDuel(p, Raigeki0(), Ctx(reward: rematch, end: DuelEnd.TurnCap)), false);
            Row("a win by a Yata-lock:", p => data.AfterDuel(p, Raigeki0(), Ctx(reward: rematch, end: DuelEnd.YataLock)), false);
            Row("a CPU concession:", p => data.AfterDuel(p, Raigeki0(), Ctx(reward: rematch, end: DuelEnd.Conceded)), false);
            Row("a loss:", p => data.AfterDuel(p, Raigeki0(), Ctx(winner: 1, reward: rematch)), false);
            Row("a draw:", p => data.AfterDuel(p, Raigeki0(), Ctx(winner: 2, reward: rematch)), false);
            Row("a tag win:", p => data.AfterDuel(p, Retag(Raigeki0(), cards, true), Ctx(mode: CareerMode.Tag, tag: true, partner: "vera", reward: rematch)), false);
            Row("no stats:", p => data.AfterDuel(p, null, Ctx(reward: rematch)), false);
            Row("a capsule win (a loaner, no reward):", p => data.AfterDuel(p, Raigeki0(), Ctx(mode: CareerMode.Capsule, reward: null, loaner: true)), false);
            Check($"Clean Slate with Raigeki played: {string.Join("; ", rows)}", ok);
        }
        // It shares the four slots and the cap: never past the win's DP, the highest amounts first.
        {
            var full = Full(cards);
            full.Plays[PotOfGreed] = 1;
            full.Plays[Raigeki] = 1;
            full.Plays[DarkMagician] = 1;
            var amounts = FullAmounts(data).Concat(new[] { 25, 25, 25 }).ToList();
            var rows = new List<string>();
            bool ok = true;
            foreach (var w in new[] { Circuits.RepeatWinDp, 75, 350, 2675 })
            {
                var p = Seasoned();
                var r = data.AfterDuel(p, full, Ctx(reward: new DuelReward { WinDp = w, FirstWin = w > 150 }));
                full = Full(cards);
                full.Plays[PotOfGreed] = 1; full.Plays[Raigeki] = 1; full.Plays[DarkMagician] = 1;
                int want = RepeatFormula(w, amounts);
                bool cardsMet = CardStunts.All(Met(r).Contains);
                rows.Add($"w {w}: {r.RepeatDp} (want {want}; card stunts met {cardsMet})");
                ok &= r.RepeatDp == want && r.RepeatDp <= w && cardsMet;
            }
            Check($"full stats with the three card stunts met: the four highest pay, capped at the win ({string.Join("; ", rows)})", ok);
        }
    }

    // ---------------- 2. edges ----------------

    /// <summary>Sets a per-duel key on hand-built stats (the tally's keys included).</summary>
    internal static void SetKey(DuelStats s, string key, int v)
    {
        var t = s.Tally;
        switch (key)
        {
            case "bighit": t.BiggestHit = v; break;
            case "turndmg": t.MostDamageInATurn = v; break;
            case "taken": t.DamageTaken = v; break;
            case "turnsummons": t.MostSummonsInATurn = v; break;
            case "turns": t.Turns = v; break;
            case "lowlp": s.LowestLpDamage = v; break;
            case "gap": s.BiggestGap = v; break;
            case "effectmon": s.EffectMonsters = v; break;
            case "monsters": s.Monsters = v; break;
            case "spells": s.Spells = v; break;
            case "traps": s.Traps = v; break;
            case "moneffects": s.MonsterEffects = v; break;
            case "chainlen": s.LongestChain = v; break;
            case "turnkills": s.MostBattleKillsInATurn = v; break;
            case "direct": s.Direct = v; break;
            case "turnextradraws": s.MostExtraDrawsInATurn = v; break;
            case "paid": s.Paid = v; break;
            case "youfinished": s.YouFinished = v != 0; break;
            case "finnormal": if (v != 0) t.Finisher = DuelTally.Finish.Normal; else if (t.Finisher == DuelTally.Finish.Normal) t.Finisher = DuelTally.Finish.None; break;
            case "finextra": if (v != 0) t.Finisher = DuelTally.Finish.Extra; else if (t.Finisher == DuelTally.Finish.Extra) t.Finisher = DuelTally.Finish.None; break;
            case "fineffect": if (v != 0) t.Finisher = DuelTally.Finish.Effect; else if (t.Finisher == DuelTally.Finish.Effect) t.Finisher = DuelTally.Finish.None; break;
            case "extrakinds": s.Fusion = v >= 1 ? 1 : 0; s.Synchro = v >= 2 ? 1 : 0; s.Xyz = v >= 3 ? 1 : 0; s.Link = v >= 4 ? 1 : 0; break;
            default: throw new ArgumentException("no setter for " + key);
        }
    }

    /// <summary>Stats meeting exactly an entry's need: line (tag and second flags included); <paramref name="shortKey"/> one short.</summary>
    private static (DuelStats stats, bool tag) AtLine(AccDef d, ICardDataProvider cards, string? shortKey)
    {
        bool tag = d.Need.Contains("tag");
        var s = Blank(cards, tag);
        if (d.Need.Contains("second")) s.Tally.FirstPlayer = 1;
        s.Tally.DamageTaken = 100;      // so "taken==0" is met only on purpose
        s.LowestLpDamage = 7900;
        foreach (var check in d.Need)
        {
            var m = Regex.Match(check, @"^([a-z]+)(>=|<=|==)(\d+)$");
            if (!m.Success) continue;
            string key = m.Groups[1].Value, op = m.Groups[2].Value;
            int n = int.Parse(m.Groups[3].Value);
            int v = n;
            if (key == shortKey) v = op == ">=" ? n - 1 : op == "<=" ? n + 1 : (n == 0 ? 1 : 0);
            SetKey(s, key, v);
        }
        // A card: check is met by one play of its first card; "card" one short is no play of any of them.
        foreach (var check in d.Need.Where(c => c.StartsWith("card:", StringComparison.Ordinal)))
            if (shortKey != "card") s.Plays[s.Base(uint.Parse(check.Substring(5).Split(',')[0]))] = 1;
        return (s, tag);
    }

    private static bool EarnedBy(Accomplishments data, AccDef d, DuelStats s, bool tag, int winner = 0)
    {
        var p = Fresh();
        data.AfterDuel(p, s, Ctx(winner, tag ? CareerMode.Tag : CareerMode.Circuit, tag: tag, partner: tag ? "vera" : ""));
        return Times(p, d.Id) > 0;
    }

    private static void Step2Edges(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards)
    {
        Console.WriteLine("\n 2. Edges (each in-duel accomplishment one short of its line and at it, spec 3.5):");
        // The secrets' own edges are SecretsTest's step 3 (their checks read more than a duel's numbers).
        foreach (var d in data.All.Where(x => x.Scope == AccScope.Duel && !x.Hidden))
        {
            var keys = d.Need.Select(c => Regex.Match(c, @"^([a-z]+)(>=|<=|==)")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
            if (d.Need.Any(c => c.StartsWith("card:", StringComparison.Ordinal))) keys.Add("card");
            var (at, tag) = AtLine(d, cards, null);
            bool atOk = EarnedBy(data, d, at, tag);
            var shortOk = new List<string>();
            foreach (var key in keys)
            {
                var (s, t) = AtLine(d, cards, key);
                if (EarnedBy(data, d, s, t)) shortOk.Add(key);
            }
            // The flags: a loss never earns; "second" needs going second; one-on-one entries never in a tag duel, Closing Act only there.
            var (lossStats, lossTag) = AtLine(d, cards, null);
            bool lossOk = EarnedBy(data, d, lossStats, lossTag, winner: 1);
            bool flagOk = true;
            if (d.Need.Contains("second")) { var (s, t) = AtLine(d, cards, null); s.Tally.FirstPlayer = 0; flagOk &= !EarnedBy(data, d, s, t); }
            bool otherMode;
            {
                var (s, t) = AtLine(d, cards, null);
                otherMode = EarnedBy(data, d, Retag(s, cards, !t), !t);
            }
            bool wantShortFails = !Br("edges");
            Check($"{d.Id} ({string.Join(" ", d.Need)}): at its line earned {atOk}; one short earned by {(shortOk.Count == 0 ? "none" : string.Join(", ", shortOk))}; "
                  + $"a loss {lossOk}; in a {(tag ? "one-on-one" : "tag")} duel {otherMode}",
                atOk && (wantShortFails ? shortOk.Count == 0 : shortOk.Count == keys.Count) && !lossOk && flagOk && !otherMode);
        }
    }

    /// <summary>The same numbers as stats of the other kind (tag or one-on-one).</summary>
    private static DuelStats Retag(DuelStats s, ICardDataProvider cards, bool tag)
    {
        var copy = new DuelStats(s.Tally, cards, tag ? () => true : null);
        foreach (var f in typeof(DuelStats).GetFields().Where(f => !f.IsInitOnly && !f.IsStatic)) f.SetValue(copy, f.GetValue(s));
        return copy;
    }

    // ---------------- 3. observer (scripted messages) ----------------

    /// <summary>Builds one core message, little-endian, as the core writes it.</summary>
    internal sealed class W
    {
        private readonly List<byte> _b = new();
        public W(byte id) => _b.Add(id);
        public W U8(int v) { _b.Add((byte)v); return this; }
        public W U16(int v) { _b.AddRange(BitConverter.GetBytes((ushort)v)); return this; }
        public W U32(uint v) { _b.AddRange(BitConverter.GetBytes(v)); return this; }
        public W U64(ulong v) { _b.AddRange(BitConverter.GetBytes(v)); return this; }
        public W Loc(int c, uint loc, uint seq, uint pos) => U8(c).U8((int)loc).U32(seq).U32(pos);
        public byte[] B => _b.ToArray();
    }

    internal static class M
    {
        public const uint FU = Position.FaceUpAttack, FD = Position.FaceDownAttack | Position.FaceDownDefense, FDD = Position.FaceDownDefense, FUS = 0x5;
        public static byte[] NewTurn(int p) => new W(Msg.NewTurn).U8(p).B;
        public static byte[] NewPhase(int phase) => new W(Msg.NewPhase).U16(phase).B;
        public static byte[] Move(uint code, int fc, uint fl, uint fs, uint fp, int tc, uint tl, uint ts, uint tp, uint reason) =>
            new W(Msg.Move).U32(code).Loc(fc, fl, fs, fp).Loc(tc, tl, ts, tp).U32(reason).B;
        public static byte[] Set(uint code, int c, uint loc, uint seq, uint pos) => new W(Msg.Set).U32(code).Loc(c, loc, seq, pos).B;
        public static byte[] PosChange(uint code, int c, uint loc, uint seq, uint prev, uint pos) =>
            new W(Msg.PosChange).U32(code).U8(c).U8((int)loc).U8((int)seq).U8((int)prev).U8((int)pos).B;
        public static byte[] Summon(byte kind, uint code, int c, uint seq, uint pos = FU) => new W(kind).U32(code).Loc(c, Location.MZone, seq, pos).B;
        public static byte[] Done(byte kind) => new[] { kind };
        public static byte[] Chain(uint code, int c, uint loc, uint seq, uint pos, int link) =>
            new W(Msg.Chaining).U32(code).Loc(c, loc, seq, pos).U8(c).U8((int)loc).U32(seq).U64(0).U32((uint)link).B;
        public static byte[] Solving(int link) => new W(Msg.ChainSolving).U8(link).B;
        public static byte[] Solved(int link) => new W(Msg.ChainSolved).U8(link).B;
        public static byte[] ChainEnd() => new[] { Msg.ChainEnd };
        public static byte[] Draw(int p, params uint[] codes)
        {
            var w = new W(Msg.Draw).U8(p).U32((uint)codes.Length);
            foreach (var c in codes) w.U32(c).U32(0xa);
            return w.B;
        }
        public static byte[] Damage(int p, int n) => new W(Msg.Damage).U8(p).U32((uint)n).B;
        public static byte[] Recover(int p, int n) => new W(Msg.Recover).U8(p).U32((uint)n).B;
        public static byte[] Cost(int p, int n) => new W(Msg.PayLpCost).U8(p).U32((uint)n).B;
        public static byte[] Lp(int p, int n) => new W(Msg.LpUpdate).U8(p).U32((uint)n).B;
        public static byte[] Attack(int c, uint seq, int tc, uint tloc, uint tseq) => new W(Msg.Attack).Loc(c, Location.MZone, seq, FU).Loc(tc, tloc, tseq, tloc == 0 ? 0 : FU).B;
        public static byte[] StepEnd() => new[] { Msg.DamageStepEnd };
        public static byte[] Swap(int team) => new W(Msg.TagSwap).U8(team).U32(30).U32(10).U32(0).U32(0).U32(0).B;
        // A card arriving in a Monster Zone from the hand and its Normal Summon.
        public static IEnumerable<byte[]> NormalSummon(uint code, int c, uint seq)
        {
            yield return Move(code, c, Location.Hand, 0, FD, c, Location.MZone, seq, FU, Reason.Summon);
            yield return Summon(Msg.Summoning, code, c, seq);
            yield return Done(61);
        }
    }

    private static int Field(DuelStats s, string key) => key switch
    {
        "specialsum" => s.SpecialSummons,
        "tribute" => s.Tribute,
        "ritual" => s.Ritual,
        "spellnormal" => s.SpellKinds[0], "spellquick" => s.SpellKinds[1], "spellcont" => s.SpellKinds[2], "spellequip" => s.SpellKinds[3],
        "spellfield" => s.SpellKinds[4], "spellritual" => s.SpellKinds[5],
        "trapnormal" => s.TrapKinds[0], "trapcont" => s.TrapKinds[1], "trapcounter" => s.TrapKinds[2],
        "gained" => s.Gained,
        _ => s.Value(key),
    };

    private static void Step3Observer(Action<string, bool> Check, Func<string, bool> Br, ICardDataProvider cards)
    {
        Console.WriteLine("\n 3. The observer on scripted core messages (spec 3.2; the order --career-probe found):");
        var needed = new[] { Sangan, GeminiElf, PotOfGreed, Typhoon, MirrorForce, CallOfTheHaunted, SolemnWarning, SheepToken, Utopia, BlackLusterSoldier, BlackLusterRitual, Stardust };
        var missing = needed.Where(c => cards.Get(c) == null).ToList();
        Check($"the scripted cards are in the card database{(missing.Count > 0 ? ": missing " + string.Join(", ", missing) : "")}", missing.Count == 0);
        if (missing.Count > 0) return;
        const uint MZ = Location.MZone, SZ = Location.SZone, Hand = Location.Hand, GY = Location.Grave, Extra = Location.Extra;
        var main = new[] { M.NewTurn(0), M.NewPhase(Phase.Main1) };
        var cases = new List<(string name, IEnumerable<byte[]> msgs, (string key, int want)[] want, bool tag)>
        {
            ("a Normal Summon", main.Concat(M.NormalSummon(Sangan, 0, 2)),
                new[] { ("monsters", 1), ("effectmon", 1), ("normalmon", 0), ("summons", 1), ("specialsum", 0), ("played", 1) }, false),
            ("a Tribute Summon (a monster released for it, then the summon)", main.Concat(M.NormalSummon(GeminiElf, 0, 0)).Concat(new[]
                {
                    M.Move(GeminiElf, 0, MZ, 0, M.FU, 0, GY, 0, M.FUS, Reason.Release | Reason.Summon),
                    M.Move(Sangan, 0, Hand, 0, M.FD, 0, MZ, 0, M.FU, Reason.Summon), M.Summon(Msg.Summoning, Sangan, 0, 0), M.Done(61),
                }),
                new[] { ("monsters", 2), ("summons", 2), ("tribute", 1), ("normalmon", 1), ("effectmon", 1) }, false),
            ("a monster Set, then Flip Summoned next turn (a Set is a monster played, not a summon; the flip is a summon, not a second monster)", main.Concat(new[]
                {
                    M.Move(Sangan, 0, Hand, 0, M.FD, 0, MZ, 1, M.FDD, Reason.Summon), M.Set(Sangan, 0, MZ, 1, M.FDD),
                    M.NewTurn(1), M.NewTurn(0), M.NewPhase(Phase.Main1),
                    M.PosChange(Sangan, 0, MZ, 1, M.FDD, M.FU), M.Summon(Msg.FlipSummoning, Sangan, 0, 1), M.Done(65),
                }),
                new[] { ("monsters", 1), ("summons", 1), ("effectmon", 1) }, false),
            ("an Xyz Summon from the Extra Deck, then the same monster revived (not a second Xyz Summon)", main.Concat(new[]
                {
                    M.Move(Utopia, 0, Extra, 0, M.FDD, 0, MZ, 5, M.FU, 0x200000u | 0x800u), M.Summon(Msg.SpSummoning, Utopia, 0, 5), M.Done(63),
                    M.Move(Utopia, 0, MZ, 5, M.FU, 0, GY, 0, M.FUS, Reason.Destroy | Reason.Effect),
                    M.Move(Utopia, 0, GY, 0, M.FUS, 0, MZ, 2, M.FU, 0x800u), M.Summon(Msg.SpSummoning, Utopia, 0, 2), M.Done(63),
                }),
                new[] { ("xyz", 1), ("specialsum", 2), ("summons", 2), ("monsters", 2), ("extrakinds", 1) }, false),
            ("a face-down Special Summon (code 0, the code in the Move just before)", main.Concat(new[]
                {
                    M.Move(Sangan, 0, GY, 0, M.FUS, 0, MZ, 1, M.FDD, 0x800u), M.Summon(Msg.SpSummoning, 0, 0, 1, M.FDD), M.Done(63),
                }),
                new[] { ("monsters", 1), ("effectmon", 1), ("specialsum", 1), ("summons", 1) }, false),
            ("a Token Special Summoned (a Special Summon, not a monster played)", main.Concat(new[]
                {
                    M.Move(SheepToken, 0, 0, 0, 0, 0, MZ, 3, 0x4u, 0x800u), M.Summon(Msg.SpSummoning, SheepToken, 0, 3, 0x4), M.Done(63),
                }),
                Br("observer") ? new[] { ("monsters", 1), ("specialsum", 1) } : new[] { ("monsters", 0), ("specialsum", 1), ("played", 0) }, false),
            ("a Spell from the hand (Move hand to zone, then its Chaining) that draws 2", main.Concat(new[]
                {
                    M.Move(PotOfGreed, 0, Hand, 1, M.FD, 0, SZ, 2, M.FUS, 0x2000400u), M.Chain(PotOfGreed, 0, SZ, 2, M.FUS, 1), M.Solving(1),
                    M.Draw(0, 1, 2), M.Solved(1), M.ChainEnd(), M.Move(PotOfGreed, 0, SZ, 2, M.FUS, 0, GY, 0, M.FUS, 0x400u),
                }),
                new[] { ("spells", 1), ("spellnormal", 1), ("traps", 0), ("drawn", 2), ("extradraws", 2), ("turnextradraws", 2), ("links", 1), ("chainlen", 1) }, false),
            ("a set Trap flipped face up and chained (PosChange, then Chaining)", main.Concat(new[]
                {
                    M.Move(MirrorForce, 0, Hand, 1, M.FD, 0, SZ, 1, M.FD, 0x2000400u), M.Set(MirrorForce, 0, SZ, 1, M.FD),
                    M.NewTurn(1), M.NewPhase(Phase.Main1),
                    M.PosChange(MirrorForce, 0, SZ, 1, M.FD, M.FUS), M.Chain(MirrorForce, 0, SZ, 1, M.FUS, 1), M.Solving(1), M.Solved(1), M.ChainEnd(),
                }),
                new[] { ("traps", 1), ("trapnormal", 1), ("spells", 0), ("links", 1) }, false),
            ("a Continuous Trap's second activation (a later effect, not a play)", main.Concat(new[]
                {
                    M.Move(CallOfTheHaunted, 0, Hand, 1, M.FD, 0, SZ, 3, M.FD, 0x2000400u), M.Set(CallOfTheHaunted, 0, SZ, 3, M.FD),
                    M.NewTurn(1), M.NewPhase(Phase.Main1),
                    M.PosChange(CallOfTheHaunted, 0, SZ, 3, M.FD, M.FUS), M.Chain(CallOfTheHaunted, 0, SZ, 3, M.FUS, 1), M.Solving(1), M.Solved(1), M.ChainEnd(),
                    M.NewTurn(0), M.NewPhase(Phase.Main1),
                    M.Chain(CallOfTheHaunted, 0, SZ, 3, M.FUS, 1), M.Solving(1), M.Solved(1), M.ChainEnd(),
                }),
                new[] { ("traps", 1), ("trapcont", 1), ("links", 2) }, false),
            ("a Counter Trap and a Quick-Play Spell in a chain of four with a monster effect", main.Concat(new[]
                {
                    M.Move(SolemnWarning, 0, Hand, 2, M.FD, 0, SZ, 0, M.FD, 0x2000400u), M.Set(SolemnWarning, 0, SZ, 0, M.FD),
                    M.NewTurn(1), M.NewPhase(Phase.Main1),
                    M.Chain(Sangan, 0, GY, 0, M.FUS, 1),
                    M.Chain(Stardust, 1, MZ, 1, M.FU, 2),
                    M.Move(Typhoon, 0, Hand, 0, M.FD, 0, SZ, 4, M.FUS, 0x2000400u), M.Chain(Typhoon, 0, SZ, 4, M.FUS, 3),
                    M.PosChange(SolemnWarning, 0, SZ, 0, M.FD, M.FUS), M.Chain(SolemnWarning, 0, SZ, 0, M.FUS, 4),
                    M.Solving(4), M.Solved(4), M.Solving(3), M.Solved(3), M.Solving(2), M.Solved(2), M.Solving(1), M.Solved(1), M.ChainEnd(),
                }),
                new[] { ("chainlen", 4), ("links", 3), ("moneffects", 1), ("spells", 1), ("spellquick", 1), ("traps", 1), ("trapcounter", 1) }, false),
            ("the opening hand (drawn, not an extra draw), draws in and out of your Draw Phase (the opponent's own draw not yours)", new[]
                {
                    M.Draw(0, 9, 9, 9, 9, 9), M.Draw(1, 9, 9, 9, 9, 9), M.NewTurn(0), M.NewPhase(Phase.Draw), M.Draw(0, 9), M.NewPhase(Phase.Main1), M.Draw(0, 9),
                    M.NewTurn(1), M.NewPhase(Phase.Draw), M.Draw(1, 9), M.NewPhase(Phase.Main1), M.Draw(0, 9),
                },
                new[] { ("drawn", 8), ("extradraws", 2), ("turnextradraws", 1) }, false),
            ("a direct attack's battle damage, then effect damage", main.Concat(M.NormalSummon(GeminiElf, 0, 2)).Concat(new[]
                {
                    M.NewPhase(Phase.BattleStart), M.Attack(0, 2, 0, 0, 0), M.Damage(1, 1900), M.StepEnd(),
                    M.NewPhase(Phase.Main2), M.Damage(1, 500),
                }),
                new[] { ("attacks", 1), ("direct", 1), ("dealt", 2400), ("battledmg", 1900), ("burndmg", 500) }, false),
            ("an opponent's monster destroyed in battle (and their summon not yours)", main.Concat(M.NormalSummon(GeminiElf, 0, 2)).Concat(M.NormalSummon(Sangan, 1, 1)).Concat(new[]
                {
                    M.NewPhase(Phase.BattleStart), M.Attack(0, 2, 1, MZ, 1),
                    M.Move(Sangan, 1, MZ, 1, M.FU, 1, GY, 0, M.FUS, Reason.Destroy | Reason.Battle), M.StepEnd(),
                }),
                new[] { ("battlekills", 1), ("turnkills", 1), ("attacks", 1), ("direct", 0), ("monsters", 1) }, false),
            ("LP paid as a cost, LP gained, and a \"set your LP\" drop (LpUpdate only: lowlp moves, taken doesn't)", main.Concat(new[]
                {
                    M.Cost(0, 1000), M.Recover(0, 500), M.Lp(0, 3000),
                }),
                new[] { ("paid", 1000), ("gained", 500), ("lowlp", 4000), ("taken", 0), ("dealt", 0) }, false),
            ("a Ritual Summon (materials gone with REASON_RITUAL, the Ritual Monster summoned in that chain)", main.Concat(new[]
                {
                    M.Move(BlackLusterRitual, 0, Hand, 0, M.FD, 0, SZ, 0, M.FUS, 0x2000400u), M.Chain(BlackLusterRitual, 0, SZ, 0, M.FUS, 1), M.Solving(1),
                    M.Move(GeminiElf, 0, Hand, 1, M.FD, 0, GY, 0, M.FUS, 0x10004au),
                    M.Move(BlackLusterSoldier, 0, Hand, 2, M.FD, 0, MZ, 2, M.FU, 0x100000u | 0x800u), M.Summon(Msg.SpSummoning, BlackLusterSoldier, 0, 2), M.Done(63),
                    M.Solved(1), M.ChainEnd(),
                }),
                new[] { ("ritual", 1), ("spells", 1), ("spellritual", 1), ("specialsum", 1), ("monsters", 1) }, false),
            ("a tag duel: plays credited to you only while you are the active member; the team's damage, your finishing hit", new[]
                {
                    M.NewTurn(0), M.NewPhase(Phase.Draw), M.Draw(0, 9), M.NewPhase(Phase.Main1),
                }.Concat(M.NormalSummon(Sangan, 0, 2)).Concat(new[]
                {
                    M.NewTurn(1), M.NewTurn(0), M.Swap(0), M.NewPhase(Phase.Draw), M.Draw(0, 9), M.NewPhase(Phase.Main1),
                }).Concat(M.NormalSummon(GeminiElf, 0, 3)).Concat(new[]
                {
                    M.Damage(1, 3000),
                    M.NewTurn(1), M.NewTurn(0), M.Swap(0), M.NewPhase(Phase.Draw), M.Draw(0, 9), M.NewPhase(Phase.Main1), M.Damage(1, 5000),
                }),
                new[] { ("drawn", 2), ("monsters", 1), ("effectmon", 1), ("normalmon", 0), ("dealt", 8000), ("youfinished", 1) }, true),
        };
        foreach (var (name, msgs, want, tag) in cases)
        {
            var tally = new DuelTally(cards, 0);
            var seat = new TagSeat(0, new RandomDuelist("a", 1, cards), new RandomDuelist("b", 2, cards), leadFirst: true);
            var stats = new DuelStats(tally, cards, tag ? () => TagDuel.Role(seat) == 0 : null);
            string? error = null;
            try
            {
                foreach (var m in msgs)
                {
                    if (tag) seat.Observe(m);
                    tally.Observe(m);
                    stats.Observe(m);
                }
            }
            catch (Exception ex) { error = ex.GetType().Name + ": " + ex.Message; }
            var got = want.Select(w => (w.key, w.want, got: error == null ? Field(stats, w.key) : -1)).ToList();
            var wrong = got.Where(g => g.got != g.want).ToList();
            Check($"{name}: {string.Join(", ", got.Select(g => $"{g.key} {g.got}" + (g.got != g.want ? $" (want {g.want})" : "")))}{(error != null ? "; threw " + error : "")}",
                error == null && wrong.Count == 0);
        }
    }

    // ---------------- 4. seeded duels against an independent recount ----------------

    /// <summary>
    /// An independent recount of DuelStats' counters from the raw messages, written from the spec's rows (3.2) and the probe's
    /// findings, separately from the engine's observer: it shares no code with it.
    /// </summary>
    internal sealed class Recount
    {
        private readonly ICardDataProvider _cards;
        private readonly int _seat;
        private readonly bool _tag, _leadFirst;
        private int _active;   // tag: the team's active member (core duelist index)
        private sealed class Place { public uint Code; public uint Pos; public bool FromHand, FromExtra, FaceDown, Chained; }
        private readonly Dictionary<(int, uint, uint), Place> _places = new();
        private int _turnPlayer = -1, _phase, _extraThisTurn, _killsThisTurn;
        private bool _inBattle, _releasedForSummon, _ritualInChain;
        private readonly int[] _lp = { 8000, 8000 };
        private int _costs;
        public readonly Dictionary<string, int> V = new();
        public readonly Dictionary<uint, int> Plays = new();

        public Recount(ICardDataProvider cards, int seat = 0, bool tag = false, bool leadFirst = true)
        {
            _cards = cards; _seat = seat; _tag = tag; _leadFirst = leadFirst;
            V["lowlp"] = 8000;
        }

        private bool Mine(int controller) => controller == _seat && (!_tag || (_leadFirst ? _active : 1 - _active) == 0);
        private void Add(string k, int n = 1) => V[k] = V.GetValueOrDefault(k) + n;
        private void Max(string k, int n) => V[k] = Math.Max(V.GetValueOrDefault(k), n);
        public int this[string k] => V.GetValueOrDefault(k);
        private uint Type(uint code) => _cards.Get(code)?.Type ?? 0;
        private void Play(uint code) { var b = Banlist.BaseCode(code, _cards); Plays[b] = Plays.GetValueOrDefault(b) + 1; }

        private void Monster(uint code)
        {
            uint t = Type(code);
            Add("monsters");
            if ((t & CardType.Effect) != 0) Add("effectmon");
            if ((t & CardType.Normal) != 0) Add("normalmon");
            Play(code);
        }

        private void Lows()
        {
            V["lowlp"] = Math.Min(V["lowlp"], _lp[_seat] + _costs);
            Max("gap", _lp[1 - _seat] - _lp[_seat]);
        }

        public void Observe(byte[] m)
        {
            if (m.Length == 0) return;
            var r = new MessageReader(m, 1);
            switch (m[0])
            {
                case Msg.NewTurn: _turnPlayer = m[1]; _extraThisTurn = _killsThisTurn = 0; _inBattle = false; break;
                case Msg.NewPhase: _phase = r.U16(); _inBattle = false; break;
                case Msg.TagSwap: if (m[1] == _seat) _active = 1 - _active; break;
                case Msg.Move:
                {
                    uint code = r.U32();
                    var from = r.LocInfo(code);
                    var to = r.LocInfo(code);
                    uint reason = r.AtEnd ? 0 : r.U32();
                    bool fromField = (from.Location & Location.Overlay) == 0 && (from.Location == Location.MZone || from.Location == Location.SZone);
                    if (fromField) _places.Remove((from.Controller, from.Location, from.Sequence));
                    if ((to.Location & Location.Overlay) == 0 && (to.Location == Location.MZone || to.Location == Location.SZone))
                        _places[(to.Controller, to.Location, to.Sequence)] = new Place
                        {
                            Code = code, Pos = to.Position, FromHand = from.Location == Location.Hand, FromExtra = from.Location == Location.Extra,
                            FaceDown = (to.Position & M.FD) != 0,
                        };
                    if (from.Location == Location.MZone && from.Controller != _seat && (reason & (Reason.Destroy | Reason.Battle)) == (Reason.Destroy | Reason.Battle) && Mine(_seat))
                    {
                        Add("battlekills");
                        Max("turnkills", ++_killsThisTurn);
                    }
                    if (from.Location == Location.MZone && from.Controller == _seat && (reason & (Reason.Release | Reason.Summon)) == (Reason.Release | Reason.Summon)) _releasedForSummon = true;
                    if ((reason & Reason.Ritual) != 0) _ritualInChain = true;
                    break;
                }
                case Msg.Set:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    if (_places.TryGetValue((at.Controller, at.Location, at.Sequence), out var pl)) { pl.FaceDown = true; pl.Pos = at.Position; }
                    if (at.Location == Location.MZone && Mine(at.Controller))
                    {
                        Monster(code);
                        if (_releasedForSummon) Add("tribute");
                    }
                    if (at.Location == Location.MZone && at.Controller == _seat) _releasedForSummon = false;
                    break;
                }
                case Msg.PosChange:
                {
                    r.U32();
                    int c = r.U8(); uint loc = r.U8(), seq = r.U8(); r.U8(); uint pos = r.U8();
                    if (_places.TryGetValue((c, loc, seq), out var pl)) pl.Pos = pos;
                    break;
                }
                case Msg.Summoning:
                case Msg.SpSummoning:
                case Msg.FlipSummoning:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    _places.TryGetValue((at.Controller, at.Location, at.Sequence), out var pl);
                    if (code == 0) code = pl?.Code ?? 0;
                    bool mine = Mine(at.Controller);
                    if (m[0] == Msg.Summoning)
                    {
                        if (mine) { Add("summons"); Monster(code); if (_releasedForSummon) Add("tribute"); }
                        if (at.Controller == _seat) _releasedForSummon = false;
                    }
                    else if (m[0] == Msg.FlipSummoning) { if (mine) Add("summons"); }
                    else if (mine)
                    {
                        uint t = Type(code);
                        Add("summons");
                        Add("specialsum");
                        if ((t & CardType.Token) == 0) Monster(code);
                        if (pl?.FromExtra == true)
                        {
                            if ((t & CardType.Fusion) != 0) Add("fusion");
                            else if ((t & CardType.Synchro) != 0) Add("synchro");
                            else if ((t & CardType.Xyz) != 0) Add("xyz");
                            else if ((t & CardType.Link) != 0) Add("link");
                        }
                        if ((t & CardType.Ritual) != 0 && _ritualInChain) Add("ritual");
                    }
                    break;
                }
                case Msg.Chaining:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    r.U8(); r.U8(); r.U32(); r.U64();
                    int link = (int)r.U32();
                    Max("chainlen", link);
                    bool mine = Mine(at.Controller);
                    uint t = Type(code);
                    if (mine) Add("links");
                    if (mine && (t & CardType.Monster) != 0) Add("moneffects");
                    if ((t & (CardType.Spell | CardType.Trap)) != 0 && (t & CardType.Monster) == 0 && at.Location == Location.SZone
                        && _places.TryGetValue((at.Controller, at.Location, at.Sequence), out var pl))
                    {
                        bool play = !pl.Chained && (pl.FromHand || pl.FaceDown);
                        pl.Chained = true;
                        if (play && mine)
                        {
                            Play(code);
                            if ((t & CardType.Spell) != 0)
                            {
                                Add("spells");
                                Add((t & CardType.QuickPlay) != 0 ? "spellquick" : (t & CardType.Continuous) != 0 ? "spellcont" : (t & CardType.Equip) != 0 ? "spellequip"
                                    : (t & CardType.Field) != 0 ? "spellfield" : (t & CardType.Ritual) != 0 ? "spellritual" : "spellnormal");
                            }
                            else
                            {
                                Add("traps");
                                Add((t & CardType.Continuous) != 0 ? "trapcont" : (t & CardType.Counter) != 0 ? "trapcounter" : "trapnormal");
                            }
                        }
                    }
                    break;
                }
                case Msg.ChainEnd: _ritualInChain = false; break;
                case Msg.Draw:
                {
                    int p = r.U8();
                    int n = (int)r.U32();
                    if (p == _seat && Mine(p))
                    {
                        // Every Draw message of yours counts, the opening hand too (spec row 39: "your Draw amounts"); the opening
                        // hand (before turn 1) is not an extra draw.
                        Add("drawn", n);
                        if (_turnPlayer >= 0 && !(_turnPlayer == _seat && _phase == Phase.Draw))
                        {
                            Add("extradraws", n);
                            Max("turnextradraws", _extraThisTurn += n);
                        }
                    }
                    break;
                }
                case Msg.Attack:
                {
                    var a = r.LocInfo(0);
                    var target = r.LocInfo(0);
                    _inBattle = true;
                    if (Mine(a.Controller)) { Add("attacks"); if (target.Location == 0) Add("direct"); }
                    break;
                }
                case Msg.DamageStepEnd:
                case Msg.AttackDisabled:
                    _inBattle = false;
                    break;
                case Msg.Damage:
                {
                    int p = r.U8(); int n = (int)r.U32();
                    if (p > 1) break;
                    _lp[p] = Math.Max(0, _lp[p] - n);
                    if (p != _seat)
                    {
                        Add("dealt", n);
                        if (_inBattle) Add("battledmg", n);
                        if (_lp[p] == 0 && _tag && Mine(_seat)) V["youfinished"] = 1;
                    }
                    Lows();
                    break;
                }
                case Msg.PayLpCost:
                {
                    int p = r.U8(); int n = (int)r.U32();
                    if (p > 1) break;
                    _lp[p] = Math.Max(0, _lp[p] - n);
                    if (p == _seat) { Add("paid", n); _costs += n; }
                    Lows();
                    break;
                }
                case Msg.Recover:
                {
                    int p = r.U8(); int n = (int)r.U32();
                    if (p > 1) break;
                    _lp[p] += n;
                    if (p == _seat) Add("gained", n);
                    Lows();
                    break;
                }
                case Msg.LpUpdate:
                {
                    int p = r.U8(); int n = (int)r.U32();
                    if (p > 1) break;
                    _lp[p] = n;
                    Lows();
                    break;
                }
            }
        }
    }

    /// <summary>DuelStats' counters under the recount's names.</summary>
    private static Dictionary<string, int> Counters(DuelStats s)
    {
        var d = new Dictionary<string, int>
        {
            ["monsters"] = s.Monsters, ["effectmon"] = s.EffectMonsters, ["normalmon"] = s.NormalMonsters, ["spells"] = s.Spells, ["traps"] = s.Traps,
            ["moneffects"] = s.MonsterEffects, ["summons"] = s.Summons, ["specialsum"] = s.SpecialSummons, ["tribute"] = s.Tribute, ["ritual"] = s.Ritual,
            ["fusion"] = s.Fusion, ["synchro"] = s.Synchro, ["xyz"] = s.Xyz, ["link"] = s.Link, ["links"] = s.Links, ["drawn"] = s.Drawn,
            ["extradraws"] = s.ExtraDraws, ["turnextradraws"] = s.MostExtraDrawsInATurn, ["direct"] = s.Direct, ["attacks"] = s.Attacks,
            ["battlekills"] = s.BattleKills, ["turnkills"] = s.MostBattleKillsInATurn, ["dealt"] = s.Dealt, ["battledmg"] = s.BattleDamage,
            ["paid"] = s.Paid, ["gained"] = s.Gained, ["lowlp"] = s.LowestLpDamage, ["gap"] = s.BiggestGap, ["chainlen"] = s.LongestChain,
            ["youfinished"] = s.YouFinished ? 1 : 0,
        };
        for (int i = 0; i < 6; i++) d[CareerStats.SpellKindKeys[i]] = s.SpellKinds[i];
        for (int i = 0; i < 3; i++) d[CareerStats.TrapKindKeys[i]] = s.TrapKinds[i];
        return d;
    }

    private static void Step4Seeded(Action<string, bool> Check, Func<string, bool> Br, ICardDataProvider cards, string root)
    {
        Console.WriteLine("\n 4. Six seeded CPU duels through DuelRunner with DuelStats, against an independent recount of the same messages:");
        var scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts"));
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck Load(string name) { var d = Deck.LoadYdk(deckFiles[name]); d.Name = name; return d; }
        var duels = new (string[] decks, int seed)[]
        {
            (new[] { "eldlich", "altergeist" }, 41), (new[] { "nekroz", "dino-rabbit" }, 42), (new[] { "zoodiac", "shaddoll" }, 43),
            (new[] { "bystial-dragon-link", "plant-synchro" }, 44),
            (new[] { "shaddoll", "dino-rabbit", "eldlich", "altergeist" }, 45), (new[] { "nekroz", "zoodiac", "bystial-dragon-link", "plant-synchro" }, 46),
        };
        foreach (var (names, seed) in duels)
        {
            bool tag = names.Length == 4;
            (Dictionary<string, int> stats, Dictionary<uint, int> plays, Recount recount, DuelResult result) Play()
            {
                var decks = names.Select(Load).ToArray();
                var settings = new DuelSettings { Seed = (ulong)seed, FirstPlayer = seed % 2 };
                var recipe = tag ? TagDuel.Recipe(cards, scripts, settings, decks[0], decks[1], decks[2], decks[3])
                    : new DuelRecipe { Cards = cards, Scripts = scripts, Settings = settings, Deck0 = decks[0], Deck1 = decks[1] };
                using var duel = recipe.Create();
                var context = new DuelContext(duel, cards);
                IDuelist Bot(int i) => new SmartDuelist(decks[i].Name, seed * 4 + i, context, null, Personality.Balanced, Playbooks.ForDeck(decks[i]));
                var tally = new DuelTally(cards, 0);
                DuelRunner runner;
                DuelStats stats;
                Recount recount;
                if (tag)
                {
                    var (a, b) = TagDuel.Seats(Bot(0), Bot(1), Bot(2), Bot(3), settings.FirstPlayer);
                    runner = new DuelRunner(duel, a, b);
                    runner.MessageReceived += context.Observe;
                    runner.MessageReceived += a.Observe;
                    runner.MessageReceived += b.Observe;
                    stats = new DuelStats(tally, cards, () => TagDuel.Role(a) == 0);
                    recount = new Recount(cards, 0, tag: true, leadFirst: a.LeadFirst);
                }
                else
                {
                    runner = new DuelRunner(duel, Bot(0), Bot(1));
                    runner.MessageReceived += context.Observe;
                    stats = new DuelStats(tally, cards);
                    recount = new Recount(cards);
                }
                runner.MessageReceived += tally.Observe;
                runner.MessageReceived += stats.Observe;
                runner.MessageReceived += recount.Observe;
                // YGO_CAREER_DUMP=<folder>: each duel's messages as the probe prints them, to read a disagreement.
                var dump = Environment.GetEnvironmentVariable("YGO_CAREER_DUMP");
                var log = dump != null ? new StringBuilder() : null;
                int n = 0;
                if (log != null) runner.MessageReceived += m => { if (CareerProbe.Format(m, cards) is { } line) log.Append($"[{n}] {line}\n"); n++; };
                DuelResult result;
                try { result = runner.Run(20000); } catch (Exception ex) { Console.WriteLine($"    duel stopped: {ex.Message}"); result = runner.Result; }
                if (log != null) { Directory.CreateDirectory(dump!); File.WriteAllText(Path.Combine(dump!, $"seeded-{seed}.txt"), log.ToString()); }
                return (Counters(stats), new Dictionary<uint, int>(stats.Plays), recount, result);
            }
            var first = Play();
            var again = Play();
            var keys = first.stats.Keys.ToList();
            if (Br("seeded")) first.recount.V["monsters"] = first.recount["monsters"] + 1;
            var off = keys.Where(k => first.stats[k] != first.recount[k]).Select(k => $"{k} {first.stats[k]} vs recount {first.recount[k]}").ToList();
            var playsOff = first.plays.Keys.Union(first.recount.Plays.Keys)
                .Where(c => first.plays.GetValueOrDefault(c) != first.recount.Plays.GetValueOrDefault(c))
                .Select(c => $"{cards.Get(c)?.Name ?? c.ToString()} {first.plays.GetValueOrDefault(c)} vs {first.recount.Plays.GetValueOrDefault(c)}").ToList();
            bool same = keys.All(k => first.stats[k] == again.stats[k]) && first.plays.Count == again.plays.Count
                        && first.plays.All(kv => again.plays.GetValueOrDefault(kv.Key) == kv.Value);
            string shown = string.Join(" ", new[] { "monsters", "spells", "traps", "summons", "links", "drawn", "dealt" }.Select(k => $"{k} {first.stats[k]}"));
            Check($"{(tag ? "tag " : "")}{string.Join(tag ? " + " : " vs ", tag ? names.Take(2) : names)}{(tag ? " vs " + string.Join(" + ", names.Skip(2)) : "")} seed {seed} "
                  + $"(winner {first.result.Winner}, {first.result.Turns} turns; {shown}): {keys.Count} counters and {first.plays.Count} card plays equal the recount"
                  + (off.Count + playsOff.Count > 0 ? $" (off: {string.Join(", ", off.Concat(playsOff).Take(8))})" : "") + $"; the same seed again: {(same ? "same" : "DIFFERENT")}",
                off.Count == 0 && playsOff.Count == 0 && same && first.result.Winner >= 0);
        }
    }

    // ---------------- 5. repeat pay ----------------

    /// <summary>
    /// The repeat rule written apart from the engine (ECONOMY-TARGETS 4, choice c): the amounts sorted from the top, the first
    /// <paramref name="slots"/> summed, capped at w / share rounded down to 25.
    /// </summary>
    internal static int RepeatFormula(int w, IEnumerable<int> amounts, int share = 1, int slots = 4, bool firstWin = true, bool rematches = true)
    {
        var sorted = amounts.Where(a => a > 0).ToList();
        sorted.Sort((a, b) => b.CompareTo(a));
        int sum = 0;
        for (int i = 0; i < sorted.Count && i < slots; i++) sum += sorted[i];
        int cap = (!rematches && !firstWin) ? 0 : w / share / 25 * 25;
        return Math.Min(cap, sum);
    }

    /// <summary>The repeat amounts of the full-stats win's 16 repeats (<see cref="FullRepeats"/>), from the data.</summary>
    internal static List<int> FullAmounts(Accomplishments data) => FullRepeats.Select(id => data.Find(id)?.RepeatDp ?? 0).ToList();

    private static void Step5Repeat(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, Circuits circuits, string campaignDir,
        Func<string, bool> sceneExists)
    {
        Console.WriteLine("\n 5. Repeat pay (ECONOMY-TARGETS 4 (c): each repeat at its own amount, highest 4, capped at the win's DP in 25s; reads no level):");
        var rows = new List<(string name, int w, bool firstWin, bool champion)>
        {
            ("first win, Beginner (350)", 350, true, false), ("first win, top band (2,675)", 2675, true, false),
            ("Library first win (800)", 800, true, false), ("Ladder first climb (800)", 800, true, false),
            ("loaner first win, Beginner (175)", 175, true, false), ("rematch (150)", 150, false, false),
            ("loaner rematch (75)", 75, false, false), ("champion-rate first win (188)", 188, true, true), ("champion-rate first win (797)", 797, true, true),
            ("a win paying 0 (Locals, alley, No Limits, the Road)", 0, true, false), ("a 50 DP win", 50, true, false), ("a 99 DP win", 99, true, false),
        };
        var sets = new List<int[]>
        {
            new int[0], new[] { 25 }, new[] { 25, 25 }, new[] { 50 }, new[] { 100 }, new[] { 25, 50 }, new[] { 100, 100 }, new[] { 25, 25, 25, 25, 25 },
            new[] { 25, 100, 25, 50, 25 }, new[] { 100, 100, 100, 100, 100 }, new[] { 50, 50, 50 },
        };
        var wrong = new List<string>();
        foreach (var (name, w, firstWin, champion) in rows)
            foreach (var set in sets)
            {
                int got = data.RepeatPay(new DuelReward { WinDp = w, FirstWin = firstWin, Champion = champion }, set);
                int want = RepeatFormula(w, set);
                if (Br("repeat") && name.StartsWith("rematch") && set.Sum() >= 150) want = 75;   // the old half-the-win cap
                if (got != want) wrong.Add($"{name} [{string.Join(",", set)}]: {got} (want {want})");
            }
        // Pinned rows, worked by hand: the cap is the whole win, the slots are four, the highest pay first.
        var pinned = new (string name, int w, int[] set, int want)[]
        {
            ("a rematch meeting 100, 50, 25, 25, 25", 150, new[] { 100, 50, 25, 25, 25 }, 150),
            ("a loaner rematch meeting 100", 75, new[] { 100 }, 75),
            ("a first win meeting five 25s", 800, new[] { 25, 25, 25, 25, 25 }, 100),
            ("a first win meeting five 100s", 2675, new[] { 100, 100, 100, 100, 100 }, 400),
            ("a first win meeting 25, 100, 25, 50, 25 (the four highest)", 800, new[] { 25, 100, 25, 50, 25 }, 200),
            ("a first win meeting 25, 25, 25, 25, 100 (the 100 last in data order)", 800, new[] { 25, 25, 25, 25, 100 }, 175),
            ("a champion-rate win (188) meeting 100 and 100", 188, new[] { 100, 100 }, 175),
            ("a rematch meeting one 25", 150, new[] { 25 }, 25),
        };
        foreach (var (name, w, set, want) in pinned)
        {
            int got = data.RepeatPay(new DuelReward { WinDp = w, FirstWin = w != 150 && w != 75 }, set);
            if (got != want) wrong.Add($"{name}: {got} (want {want})");
        }
        Check($"RepeatPay over {rows.Count} rewards x {sets.Count} sets of amounts equals the rule, and {pinned.Length} rows worked by hand (a rematch at most 150, a loaner "
              + $"rematch 75, four slots, highest first, 0 for w = 0; rules read {data.Rules.Unit}/{data.Rules.Slots}/{data.Rules.Share})"
              + (wrong.Count > 0 ? ": " + string.Join(", ", wrong.Take(6)) : ""), wrong.Count == 0);
        // The two variants: one line each in the data file.
        var text = File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName));
        var noRematch = Accomplishments.Parse(text.Replace("rule: repeat-rematches yes", "rule: repeat-rematches no"), sceneExists);
        var half = Accomplishments.Parse(text.Replace("rule: repeat-share 1", "rule: repeat-share 2").Replace("rule: repeat-slots 4", "rule: repeat-slots 3"), sceneExists);
        wrong.Clear();
        foreach (var (name, w, firstWin, champion) in rows)
            foreach (var set in sets)
            {
                var reward = new DuelReward { WinDp = w, FirstWin = firstWin, Champion = champion };
                if (noRematch.RepeatPay(reward, set) != RepeatFormula(w, set, firstWin: firstWin, rematches: false)) wrong.Add($"no-rematch {name} [{string.Join(",", set)}]");
                if (half.RepeatPay(reward, set) != RepeatFormula(w, set, share: 2, slots: 3)) wrong.Add($"half {name} [{string.Join(",", set)}]");
            }
        Check($"`rule: repeat-rematches no` pays no repeat on a match already won (first wins keep it); `repeat-share 2` with `repeat-slots 3` caps at half the win, "
              + $"three slots (rules read: {noRematch.Rules.RepeatRematches}/{half.Rules.Share}/{half.Rules.Slots}; problems {noRematch.Problems.Count + half.Problems.Count})"
              + (wrong.Count > 0 ? ": " + string.Join(", ", wrong.Take(6)) : ""),
            wrong.Count == 0 && !noRematch.Rules.RepeatRematches && half.Rules.Share == 2 && half.Rules.Slots == 3 && noRematch.Problems.Count + half.Problems.Count == 0);
        // Through AfterDuel: the same reward at levels 1, 40 and 99, a rematch (level-ups pay tokens) and a first win whose level-ups pay DP.
        var pays = new List<string>();
        var byKind = new Dictionary<bool, HashSet<int>> { [true] = new HashSet<int>(), [false] = new HashSet<int>() };
        var misses = new List<string>();
        bool levelUpsPaid = false;
        var amounts = FullAmounts(data);
        foreach (int level in new[] { 1, 40, 99 })
            foreach (bool rematch in new[] { true, false })
            {
                var p = Fresh(ExpFor(level));
                // Every in-duel accomplishment already earned once: this duel's are all repeats.
                foreach (var d in data.All.Where(x => x.Scope == AccScope.Duel)) p.Career.Earned[d.Id] = new AccRecord { Id = d.Id, Times = 1, First = "2026-12-01" };
                if (rematch) circuits.Record(p, 0, 0, 0);
                else if (level < 99) { var (into, need) = Leveling.Progress(p.Exp); Leveling.AddExp(p, need - into - 1); }
                int levelDp0 = Earned(p, Ledger.LevelUp);
                var reward = circuits.Record(p, 0, rematch ? 0 : 1, 0);
                if (!rematch && Earned(p, Ledger.LevelUp) > levelDp0) levelUpsPaid = true;
                var res = data.AfterDuel(p, Full(), Ctx(reward: reward));
                int want = RepeatFormula(reward.WinDp, amounts);
                if (Br("repeat")) want = Math.Min(75, want);
                if (res.RepeatDp != want) misses.Add($"L{level} {(rematch ? "rematch" : "first win")}: {res.RepeatDp} (want {want})");
                pays.Add($"L{level} {(rematch ? "rematch" : "first win")} w {reward.WinDp}: {res.RepeatDp}");
                byKind[rematch].Add(res.RepeatDp);
            }
        Check($"a full-stats win (16 repeats, amounts {string.Join("/", amounts)}) pays the rule's repeat, the same at levels 1, 40 and 99, rematch or first win with DP-paying "
              + $"level-ups ({string.Join("; ", pays)}; level-ups paid DP: {levelUpsPaid}){(misses.Count > 0 ? ": " + string.Join(", ", misses) : "")}",
            misses.Count == 0 && byKind[true].Count == 1 && byKind[false].Count == 1 && byKind[true].Single() == Circuits.RepeatWinDp && levelUpsPaid);
    }

    internal static int ExpFor(int level) { int exp = 0; for (int l = 1; l < level; l++) exp += Leveling.ExpToNext(l); return exp; }

    // ---------------- 6. once ----------------

    private static void Step6Once(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards)
    {
        Console.WriteLine("\n 6. First-times and tiers pay once (spec 4.2):");
        var p = Fresh();
        var reward = new DuelReward { WinDp = 350, FirstWin = true };
        var met = FullRepeats.Concat(FullFirstOnly).ToList();
        int firstPool = met.Sum(id => data.Find(id)?.Pays.SelectMany(g => g).Where(r => r.Kind == "dp").Sum(r => r.Amount) ?? 0);
        var r1 = data.AfterDuel(p, Full(cards), Ctx(reward: reward));
        var r2 = data.AfterDuel(p, Full(cards), Ctx(reward: reward));
        p.NewGamePlus();
        var r3 = data.AfterDuel(p, Full(cards), Ctx(reward: reward));
        int wantSecond = Br("once") ? firstPool : 0;
        Check($"full stats: the first win pays {r1.FirstDp:N0} first-time DP (want {firstPool:N0}) and no repeat ({r1.RepeatDp}); the second {r2.FirstDp} first-time and "
              + $"{r2.RepeatDp} repeat; after New Game+ {r3.FirstDp} first-time ({p.Career.Earned.Count(e => e.Value.Times > 0)} accomplishments kept, Times {Times(p, "knockout")})",
            r1.FirstDp == firstPool && r1.RepeatDp == 0 && r2.FirstDp == wantSecond && r2.RepeatDp == RepeatFormula(350, FullAmounts(data)) && r3.FirstDp == 0
            && r3.RepeatDp == r2.RepeatDp
            && met.All(id => Times(p, id) == 3) && Earned(p, Ledger.AccomplishDuel) == firstPool);

        // A tier pays once; one duel crossing two tiers pays both.
        var q = Fresh();
        q.Career.Totals["traps"] = 45;
        var trapsOnly = Blank(cards);
        trapsOnly.Traps = 210;   // 45 -> 255: crosses 50 and 250
        var t1 = data.AfterDuel(q, trapsOnly, Ctx(winner: 1));
        var paid1 = t1.Earned.Where(e => e.Def.Id == "trapsmith").Select(e => e.Tier).ToList();
        var again = Blank(cards);
        again.Traps = 1;
        var t2 = data.AfterDuel(q, again, Ctx(winner: 1));
        Check($"a loss with 210 traps from 45 crosses Trapsmith I and II in one duel and pays both (tiers {string.Join(",", paid1)}; {t1.CareerDp} DP under accomplish.career); "
              + $"the next duel pays none ({t2.CareerDp}); the record says tier {Tier(q, "trapsmith")}",
            paid1.SequenceEqual(new[] { 1, 2 }) && t1.CareerDp >= 500 && t2.Earned.All(e => e.Def.Id != "trapsmith") && Tier(q, "trapsmith") == 2
            && Earned(q, Ledger.AccomplishCareer) == t1.CareerDp + t2.CareerDp);
        // Titles at T3, posters at T4 (listed from T3), Long Haul's title.
        var big = Blank(cards);
        big.Traps = 745;         // 255 -> 1000: T3
        data.AfterDuel(q, big, Ctx(winner: 1));
        bool titleAt3 = data.TitlesOwned(q).Any(t => t.Id == "trapsmith"), posterAt3 = Owned(data, q, "trapsmith"), listedAt3 = q.Seen.Contains(Accomplishments.PosterSeenPrefix + "trapsmith");
        int tokens3 = q.Tokens;
        var bigger = Blank(cards);
        bigger.Traps = 2000;     // 1000 -> 3000: T4
        data.AfterDuel(q, bigger, Ctx(winner: 1));
        bool posterAt4 = Owned(data, q, "trapsmith");
        var lh = Fresh();
        var longDuel = Blank(cards);
        longDuel.Tally.Turns = 20;
        data.AfterDuel(lh, longDuel, Ctx());
        bool marathoner = data.TitlesOwned(lh).Any(t => t.Id == "marathoner");
        Check($"Trapsmith III owns the title ({titleAt3}) and a token ({tokens3}), lists its poster ({listedAt3}) but doesn't own it ({posterAt3}); IV owns the poster ({posterAt4}); "
              + $"Long Haul owns Marathoner ({marathoner})",
            titleAt3 && tokens3 == 1 && listedAt3 && !posterAt3 && posterAt4 && marathoner);
    }

    private static bool Owned(Accomplishments data, Profile p, string poster) =>
        data.Posters.FirstOrDefault(x => x.Id == poster) is { } x && x.Earned(null!, p);

    // ---------------- 7. modes ----------------

    private static void Step7Modes(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, string campaignDir,
        Func<string, bool> sceneExists)
    {
        Console.WriteLine("\n 7. Modes (spec 3.1):");
        string[] resultKeys = { "duels", "losses", "conceded", "left" };
        foreach (var (name, end, stats) in new[] { ("a concession (full stats passed)", DuelEnd.Conceded, (DuelStats?)Full(cards)), ("a settled quit (no stats)", DuelEnd.Left, null) })
        {
            var p = Fresh();
            var res = data.AfterDuel(p, stats, Ctx(winner: 1, end: end, reward: new DuelReward()));
            var moved = p.Career.Totals.Where(t => t.Value != 0).Select(t => t.Key).OrderBy(k => k).ToList();
            string want = end == DuelEnd.Conceded ? "conceded" : "left";
            var allowed = new[] { "duels", "losses", want };
            if (Br("modes")) allowed = allowed.Append("monsters").ToArray();
            Check($"{name}: only {string.Join(", ", allowed)} and the deck's duels move ({string.Join(", ", moved)}; deck {p.Career.Decks.GetValueOrDefault("test deck")?.Duels}); "
                  + $"nothing paid ({res.Dp}), no accomplishment, no best",
                moved.SequenceEqual(allowed.OrderBy(k => k)) && p.Career.Decks.GetValueOrDefault("test deck")?.Duels == 1 && res.Dp == 0 && res.Earned.Count == 0
                && p.Career.Bests.Count == 0 && p.Dp == new Profile().Dp);
        }
        {
            var p = Fresh();
            var res = data.AfterDuel(p, Full(cards), Ctx(winner: 2, reward: new DuelReward()));
            Check($"a draw counts its plays (monsters {p.Career.Total("monsters")}), draws {p.Career.Total("draws")}, no accomplishment ({res.Earned.Count(e => e.Tier == 0)})",
                p.Career.Total("monsters") == 12 && p.Career.Total("draws") == 1 && res.Earned.All(e => e.Tier > 0) && res.FirstDp == 0 && res.RepeatDp == 0);
        }
        {
            var p = Fresh();
            var s = Full(cards);
            var tagStats = Retag(s, cards, true);
            tagStats.YouFinished = true;
            var res = data.AfterDuel(p, tagStats, Ctx(mode: CareerMode.Tag, tag: true, partner: "vera", reward: new DuelReward { WinDp = 350, FirstWin = true }));
            Check($"a tag win: your plays count (monsters {p.Career.Total("monsters")}), the team's damage goes to tagdealt ({p.Career.Total("tagdealt")}) not dealt ({p.Career.Total("dealt")}); "
                  + $"tagduels {p.Career.Total("tagduels")}, tagwins {p.Career.Total("tagwins")}, partner vera {p.Career.Partners.GetValueOrDefault("vera")}; only Closing Act earned "
                  + $"({string.Join(", ", res.Earned.Where(e => e.Tier == 0).Select(e => e.Def.Id))}); no best ({p.Career.Bests.Count(b => b.Key != "streak")})",
                p.Career.Total("monsters") == 12 && p.Career.Total("tagdealt") == 8000 && p.Career.Total("dealt") == 0 && p.Career.Total("tagduels") == 1
                && p.Career.Total("tagwins") == 1 && p.Career.Partners.GetValueOrDefault("vera") == (1, 1)
                && res.Earned.Where(e => e.Tier == 0).Select(e => e.Def.Id).SequenceEqual(new[] { "tag-closer" }) && p.Career.Bests.Keys.All(k => k == "streak"));
        }
        {
            // A loaner fails `own` (an inline entry: the shipped data has none) and Many Hands.
            var text = File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName))
                       + "\nacc: own-test | duel | Own Test\ntext: Win with a deck of your own\nneed: won own\npays: dp:100\n";
            var withOwn = Accomplishments.Parse(text, sceneExists);
            var main = Enumerable.Range(1, 40).Select(i => (uint)i).ToList();
            var p = Fresh();
            withOwn.AfterDuel(p, Blank(cards), Ctx(loaner: true, main: main));
            var q = Fresh();
            withOwn.AfterDuel(q, Blank(cards), Ctx(loaner: false, main: main));
            Check($"a loaner win: `own` fails ({Times(p, "own-test")}; with your own deck {Times(q, "own-test")}), Many Hands ignores it ({p.Career.Total("owndeckswon")} vs "
                  + $"{q.Career.Total("owndeckswon")}); loanerduels {p.Career.Total("loanerduels")}, loanerwins {p.Career.Total("loanerwins")} (problems {withOwn.Problems.Count})",
                withOwn.Problems.Count == 0 && Times(p, "own-test") == 0 && Times(q, "own-test") == 1 && p.Career.Total("owndeckswon") == 0
                && q.Career.Total("owndeckswon") == 1 && p.Career.Total("loanerduels") == 1 && p.Career.Total("loanerwins") == 1);
        }
        {
            // A natural win counted with no stats (a settled stake) that crosses a tier pays it in the same call; a concession and a
            // quit with a tier already met pay none.
            var p = Fresh();
            p.Career.Totals["wins"] = 9;
            var won = data.AfterDuel(p, null, Ctx(mode: CareerMode.Alley, reward: null));
            var q = Fresh();
            q.Career.Totals["wins"] = 10;
            var conceded = data.AfterDuel(q, null, Ctx(winner: 1, end: DuelEnd.Conceded, reward: new DuelReward()));
            var left = data.AfterDuel(q, null, Ctx(winner: 1, end: DuelEnd.Left, reward: new DuelReward()));
            bool victorNow = won.Earned.Any(e => e.Def.Id == "victor" && e.Tier == 1);
            if (Br("modes")) victorNow = !victorNow;
            Check($"a natural win with no stats reaching 10 wins pays Victor I in the same call ({victorNow}, {won.CareerDp} DP); with 10 wins already, "
                  + $"a concession and a quit pay no tier ({conceded.CareerDp + left.CareerDp} DP, Victor tier {Tier(q, "victor")})",
                victorNow && won.CareerDp == 100 && conceded.CareerDp + left.CareerDp == 0 && conceded.Earned.Count + left.Earned.Count == 0 && Tier(q, "victor") == 0);
        }
        {
            // A tag concession and a tag quit leave the partner table alone.
            var p = Fresh();
            data.AfterDuel(p, Retag(Full(cards), cards, true), Ctx(winner: 1, mode: CareerMode.Tag, tag: true, partner: "vera", end: DuelEnd.Conceded, reward: new DuelReward()));
            data.AfterDuel(p, null, Ctx(winner: 1, mode: CareerMode.Tag, tag: true, partner: "vera", end: DuelEnd.Left, reward: new DuelReward()));
            int partners = p.Career.Partners.Count;
            if (Br("modes")) partners++;
            Check($"a tag concession and a tag quit leave the partner table unchanged ({partners} partners; duels {p.Career.Total("duels")}, tagduels {p.Career.Total("tagduels")})",
                partners == 0 && p.Career.Total("duels") == 2 && p.Career.Total("tagduels") == 0);
        }
        {
            // A Road win: first-times pay, w = 0, no repeat.
            var p = Fresh();
            var r1 = data.AfterDuel(p, Full(cards), Ctx(mode: CareerMode.Road, reward: null));
            var r2 = data.AfterDuel(p, Full(cards), Ctx(mode: CareerMode.Road, reward: null));
            Check($"a Road win (no reward): first-times pay ({r1.FirstDp}), repeats don't (second win: repeat {r2.RepeatDp}, first-time {r2.FirstDp}; accomplish.repeat {Earned(p, Ledger.AccomplishRepeat)})",
                r1.FirstDp > 0 && r2.RepeatDp == 0 && r2.FirstDp == 0 && Earned(p, Ledger.AccomplishRepeat) == 0 && Times(p, "knockout") == 2);
        }
        {
            // The capsule's twin (CAPSULE-BUILD-SPEC 3.7): Reward always null, Loaner always true. First-times pay, repeats never, `own` not met,
            // and mode:capsule is valid data (a typo is not).
            var p = Fresh();
            var c1 = data.AfterDuel(p, Full(cards), Ctx(mode: CareerMode.Capsule, reward: null, loaner: true, deck: "Capsule c2002"));
            var c2 = data.AfterDuel(p, Full(cards), Ctx(mode: CareerMode.Capsule, reward: null, loaner: true, deck: "Capsule c2002"));
            var text = File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName))
                       + "\nacc: capsule-own | duel | Capsule Own\ntext: Win a capsule duel with your own deck\nneed: won own mode:capsule\npays: dp:100\n"
                       + "acc: capsule-any | duel | Capsule Any\ntext: Win a capsule duel\nneed: won mode:capsule\npays: dp:100\n";
            var withCapsule = Accomplishments.Parse(text, sceneExists);
            var typo = Accomplishments.Parse(text.Replace("need: won mode:capsule\n", "need: won mode:capsulez\n"), sceneExists);
            var q = Fresh();
            withCapsule.AfterDuel(q, Blank(cards), Ctx(mode: CareerMode.Capsule, reward: null, loaner: true));
            var r = Fresh();
            withCapsule.AfterDuel(r, Blank(cards), Ctx(mode: CareerMode.Road, reward: null, loaner: true));
            Check($"a capsule win (no reward, a loaner): first-times pay ({c1.FirstDp}), repeats don't (second win: repeat {c2.RepeatDp}, first-time {c2.FirstDp}; "
                  + $"accomplish.repeat {Earned(p, Ledger.AccomplishRepeat)}); deck row \"Capsule c2002\" {p.Career.Decks.GetValueOrDefault("Capsule c2002")?.Duels}; "
                  + $"mode:capsule valid ({withCapsule.Problems.Count} problems; mode:capsulez {typo.Problems.Count}); with mode:capsule a capsule win meets it "
                  + $"({Times(q, "capsule-any")}; a Road win {Times(r, "capsule-any")}), `own` fails ({Times(q, "capsule-own")}); loanerduels {p.Career.Total("loanerduels")}",
                c1.FirstDp > 0 && c2.RepeatDp == 0 && c2.FirstDp == 0 && Earned(p, Ledger.AccomplishRepeat) == 0 && Times(p, "knockout") == 2
                && p.Career.Decks.GetValueOrDefault("Capsule c2002")?.Duels == 2 && p.Career.Total("loanerduels") == 2
                && withCapsule.Problems.Count == 0 && typo.Problems.Count == 1 && Times(q, "capsule-any") == 1 && Times(r, "capsule-any") == 0 && Times(q, "capsule-own") == 0);
        }
    }

    // ---------------- 8. streak ----------------

    private static void Step8Streak(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards)
    {
        Console.WriteLine("\n 8. On a Roll (spec 4.3):");
        var p = Fresh();
        var steps = new (string name, CareerContext ctx, DuelStats? stats, int want)[]
        {
            ("a first circuit win", Ctx(reward: new DuelReward { WinDp = 350, FirstWin = true }), Blank(cards), 1),
            ("a guest's first win", Ctx(mode: CareerMode.Guest, reward: new DuelReward { WinDp = 350, FirstWin = true }), Blank(cards), 2),
            ("a rematch win (neither extends nor breaks)", Ctx(reward: new DuelReward { WinDp = 150, Repeat = true }), Blank(cards), 2),
            ("a champion-rate win (neither)", Ctx(reward: new DuelReward { WinDp = 188, FirstWin = true, Champion = true }), Blank(cards), 2),
            ("a Ladder repeat win (neither)", Ctx(mode: CareerMode.Ladder, reward: new DuelReward { WinDp = 150 }), Blank(cards), 2),
            ("a Locals win", Ctx(mode: CareerMode.Locals, reward: new DuelReward()), Blank(cards), 3),
            ("an alley win", Ctx(mode: CareerMode.Alley, reward: null), Blank(cards), 4),
            ("a draw (keeps it)", Ctx(winner: 2, reward: new DuelReward()), Blank(cards), 4),
            ("a Road win", Ctx(mode: CareerMode.Road, reward: null), Blank(cards), 5),
            ("a capsule win", Ctx(mode: CareerMode.Capsule, reward: null, loaner: true), Blank(cards), 6),
            ("a rematch loss (breaks it)", Ctx(winner: 1, reward: new DuelReward { Repeat = false }), Blank(cards), 0),
            ("a first win", Ctx(reward: new DuelReward { WinDp = 350, FirstWin = true }), Blank(cards), 1),
            ("a concession (breaks it)", Ctx(winner: 1, end: DuelEnd.Conceded, reward: new DuelReward()), null, 0),
            ("a first win", Ctx(reward: new DuelReward { WinDp = 350, FirstWin = true }), Blank(cards), 1),
            ("a quit settled at load (breaks it)", Ctx(winner: 1, end: DuelEnd.Left, reward: new DuelReward()), null, 0),
        };
        var got = new List<string>();
        bool ok = true;
        foreach (var (name, ctx, stats, want) in steps)
        {
            data.AfterDuel(p, stats, ctx);
            int now = p.Career.Total("streak");
            got.Add($"{name} {now}");
            ok &= now == want;
        }
        int best = p.Career.Bests.TryGetValue("streak", out var b) ? b.Value : 0;
        int wantBest = Br("streak") ? 7 : 6;
        Check($"{string.Join("; ", got)}; best {best} (want {wantBest}), read by On a Roll's best.streak ({data.Value(p, "best.streak")})",
            ok && best == wantBest && data.Value(p, "best.streak") == best);
    }

    // ---------------- 9. Many Hands ----------------

    private static void Step9Hands(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards)
    {
        Console.WriteLine("\n 9. Many Hands (spec 4.4: 10 or more cards different from every deck counted):");
        var p = Fresh();
        var deck = Enumerable.Range(1000, 40).Select(i => (uint)i).ToList();
        var nine = deck.Take(31).Concat(Enumerable.Range(5000, 9).Select(i => (uint)i)).ToList();
        var ten = deck.Take(30).Concat(Enumerable.Range(6000, 10).Select(i => (uint)i)).ToList();
        var counts = new List<int>();
        foreach (var (name, main) in new[] { ("Warriors", deck), ("Warriors, renamed", deck), ("Warriors 9", nine), ("Warriors 10", ten) })
        {
            data.AfterDuel(p, Blank(cards), Ctx(deck: name, main: main));
            counts.Add(p.Career.Total("owndeckswon"));
        }
        var want = Br("hands") ? new[] { 1, 2, 2, 3 } : new[] { 1, 1, 1, 2 };
        Check($"a deck, its rename, a 9-card and a 10-card change: {string.Join(", ", counts)} (want {string.Join(", ", want)}); Diff of the 9-card change {Accomplishments.Diff(deck, nine)}",
            counts.SequenceEqual(want) && Accomplishments.Diff(deck, nine) == 9 && Accomplishments.Diff(deck, ten) == 10);
    }

    // ---------------- 10. save ----------------

    private static string Lines(CareerStats c) { var sb = new StringBuilder(); c.Write(sb); return sb.ToString().Replace("\r\n", "\n"); }

    private static void Step10Save(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, string scratch)
    {
        Console.WriteLine("\n 10. The save (spec 6.1):");
        var p = Fresh();
        string longName = "A Deck Named With Spaces And Exactly Sixty Characters Long xx";
        longName = longName.Substring(0, 60);
        var main = Enumerable.Range(2000, 40).Select(i => (uint)i).ToList();
        var stats = Full(cards);
        stats.Plays[Sangan] = 3;
        stats.Plays[PotOfGreed] = 2;
        data.AfterDuel(p, stats, Ctx(deck: longName, main: main, reward: new DuelReward { WinDp = 350, FirstWin = true }));
        data.AfterDuel(p, Retag(Full(cards), cards, true), Ctx(mode: CareerMode.Tag, tag: true, partner: "vera", deck: longName, main: main, reward: new DuelReward()));
        data.AfterDuel(p, Blank(cards), Ctx(winner: 1));
        p.Career.Totals["drawn"] = 41;
        p.Career.Totals["draws"] = 2;
        p.Career.Title = "trapsmith";
        p.Plates[7] = new Plate { Kind = PlateKind.Name, Date = "2026-12-01" };
        p.Career.FromMemory.Add("wins");
        var path = Path.Combine(scratch, "career-save.txt");
        p.Save(path, backup: false);
        var text = File.ReadAllText(path);
        var back = Profile.Load(path)!;
        string a = Lines(p.Career), b = back == null ? "" : Lines(back.Career);
        if (Br("save")) b += "career extra 1\n";
        Check($"every Career line round-trips ({a.Split('\n').Length - 1} lines: careersince, careerbf, career, careerbest, careercard, careerdeck, careerhand, careerpartner, acc, title)",
            back != null && a == b && new[] { "careersince ", "careerbf ", "career ", "careerbest ", "careercard ", "careerdeck ", "careerhand ", "careerpartner ", "acc ", "title " }
                .All(k => a.Contains("\n" + k) || a.StartsWith(k)));
        Check($"a 60-character deck name with spaces survives in the deck table, the best and Many Hands (\"{back?.Career.Decks.Keys.FirstOrDefault(k => k.Length == 60)}\")",
            back != null && back.Career.Decks.ContainsKey(longName) && back.Career.Decks[longName].Duels == 2 && back.Career.Hands.Any(h => h.Name == longName)
            && back.Career.Bests.Values.Any(x => x.Deck == longName) && back.Career.Hands[0].Main.SequenceEqual(main.OrderBy(c => c)));
        Check($"`title` and `plate` stay apart (title {back?.Career.Title}, plate {back?.Plates.GetValueOrDefault(7)?.Kind}); `drawn` and `draws` stay apart "
              + $"({back?.Career.Total("drawn")}, {back?.Career.Total("draws")})",
            back != null && back.Career.Title == "trapsmith" && back.Plates.ContainsKey(7) && back.Career.Total("drawn") == 41 && back.Career.Total("draws") == 2
            && text.Contains("\ntitle trapsmith\n") && text.Contains("\nplate 7 "));
        // Malformed and odd lines: load skips them, never throws, and still reads the good line after them.
        {
            var odd = Fresh();
            var oddPath = Path.Combine(scratch, "odd-save.txt");
            odd.Save(oddPath, backup: false);
            File.AppendAllText(oddPath, string.Join("\n", new[]
            {
                "careerbest bighit 5000", "careerbest", "career wins abc", "career", "career zzz 5", "careerfoo 1 2", "acc heavy-hitter 1", "acc",
                "careercard x 1 2", "careercard 26202165 1", "careerdeck 1", "careerhand", "careerpartner vera x 1", "careerbf", "careersince not-a-date",
                "career traps 7",
            }) + "\n");
            Profile? read = null;
            string? threw = null;
            try { read = Profile.Load(oddPath); } catch (Exception ex) { threw = ex.GetType().Name + ": " + ex.Message; }
            var c = read?.Career;
            // An unknown but well-formed "career <key> <n>" line is a newer build's total: it is kept as read (so a re-save doesn't drop
            // it) and counts nowhere; every malformed line is skipped.
            bool skipped = c != null && c.Total("zzz") == 5 && !CareerStats.Keys.Contains("zzz") && !c.Totals.ContainsKey("wins") && !c.Bests.ContainsKey("bighit") && !c.Earned.ContainsKey("heavy-hitter")
                           && c.Cards.Count == 0 && c.Decks.Count == 0 && c.Hands.Count == 0 && c.Partners.Count == 0 && c.Total("traps") == 7;
            if (Br("save")) skipped = !skipped;
            Check($"truncated and non-numeric Career lines load without throwing{(threw != null ? " (threw " + threw + ")" : "")} and are skipped "
                  + $"(totals {(c == null ? "-" : string.Join(",", c.Totals.Select(t => $"{t.Key}={t.Value}")))}; bests {c?.Bests.Count}, acc {c?.Earned.Count}, cards {c?.Cards.Count}, "
                  + $"decks {c?.Decks.Count}, hands {c?.Hands.Count}, partners {c?.Partners.Count}); the good line after them is read; an unknown well-formed total (career zzz 5) is kept as read",
                threw == null && skipped);
        }
        var blank = new CareerStats();
        Check($"a default CareerStats writes nothing (IsDefault {blank.IsDefault}, {Lines(blank).Length} characters)", blank.IsDefault && Lines(blank).Length == 0);
        // An old save (no Career lines), loaded and saved without a back-fill, comes back byte for byte.
        var old = new Profile { Exp = 5000 };
        old.Wins["vera"] = 3;
        old.Losses["vera"] = 1;
        var oldPath = Path.Combine(scratch, "old-save.txt");
        old.Save(oldPath, backup: false);
        var oldBytes = File.ReadAllBytes(oldPath);
        var reloaded = Profile.Load(oldPath)!;
        var againPath = Path.Combine(scratch, "old-save-again.txt");
        reloaded.Save(againPath, backup: false);
        var againBytes = File.ReadAllBytes(againPath);
        bool careerFree = !File.ReadAllLines(oldPath).Any(l => l.StartsWith("career") || l.StartsWith("acc ") || l.StartsWith("title "));
        Check($"an old save without Career lines re-saves byte-identical when not back-filled ({oldBytes.Length} and {againBytes.Length} bytes; no career lines: {careerFree})",
            oldBytes.SequenceEqual(againBytes) && careerFree && !reloaded.Career.BackfillDone);
    }

    // ---------------- 11. back-fill ----------------

    // ---------------- 16. bests ----------------

    private static void Step16Bests(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards)
    {
        Console.WriteLine("\n 16. Bests (spec 3.3: a tie is not a new best; lowest LP counts only below 8,000):");
        var p = Fresh();
        DuelStats Win(int turns, int bighit, int lowlp)
        {
            var s = Blank(cards);
            SetKey(s, "turns", turns); SetKey(s, "bighit", bighit); SetKey(s, "lowlp", lowlp);
            return s;
        }
        // The streak grows with every win, so it is a new best each time: not what these lines are about.
        List<string> Fresh_(CareerResult r) => r.NewBests.Where(k => k != "streak").ToList();
        string Who(string key) => p.Career.Bests.TryGetValue(key, out var b) ? b.Opponent + ":" + b.Value : "none";
        var r1 = data.AfterDuel(p, Win(10, 5000, 8000), Ctx(opponent: "vera"));
        string first = $"fastest {Who("fastest")}, bighit {Who("bighit")}, lowlp {Who("lowlp")}; new {string.Join(",", r1.NewBests)}";
        // A second win with the same numbers against someone else: nothing replaced, nothing flagged.
        var r2 = data.AfterDuel(p, Win(10, 5000, 8000), Ctx(opponent: "rival"));
        string tieWho = Who("fastest") + " / " + Who("bighit");
        string tieWant = Br("besttie") ? "rival:10 / rival:5000" : "vera:10 / vera:5000";
        Check($"a tie replaces no best and flags none: {tieWho} (want {tieWant}); new after the tie: [{string.Join(",", Fresh_(r2))}]",
            tieWho == tieWant && Fresh_(r2).Count == 0 && r1.NewBests.Contains("fastest") && r1.NewBests.Contains("bighit"));
        // A real improvement still counts, and a tie at the new value does not.
        var r3 = data.AfterDuel(p, Win(9, 5001, 8000), Ctx(opponent: "third"));
        var r4 = data.AfterDuel(p, Win(9, 5001, 8000), Ctx(opponent: "fourth"));
        Check($"a better value replaces it (fastest {Who("fastest")}, bighit {Who("bighit")}) and its own tie does not (new after: [{string.Join(",", Fresh_(r4))}])",
            Who("fastest") == "third:9" && Who("bighit") == "third:5001" && r3.NewBests.Contains("fastest") && Fresh_(r4).Count == 0);
        // The lowest-LP guard: a win that never lost a point (the default 8000) records no lowest-LP best; 7999 does.
        bool noneAtEight = !p.Career.Bests.ContainsKey("lowlp") && !r1.NewBests.Contains("lowlp");
        var r5 = data.AfterDuel(p, Win(9, 5001, 7999), Ctx(opponent: "fifth"));
        bool wantNone = !Br("bestguard");
        Check($"lowest LP: a no-damage win (8000) records none ({(noneAtEight ? "none" : Who("lowlp"))}; want {(wantNone ? "none" : "recorded")}), "
              + $"then 7999 records it ({Who("lowlp")}; new [{string.Join(",", r5.NewBests)}]); {first}",
            noneAtEight == wantNone && Who("lowlp") == "fifth:7999" && r5.NewBests.Contains("lowlp"));
    }

    // ---------------- 17. hand-edited and corrupt saves ----------------

    private static void Step17Hardening(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, string scratch)
    {
        Console.WriteLine("\n 17. Hand-edited and corrupt saves load safely (old saves still load; healthy saves are unchanged):");
        // A duplicated careerhand line doesn't inflate Many Hands.
        {
            var p = Fresh();
            data.AfterDuel(p, Blank(cards), Ctx(deck: "Warriors", main: Enumerable.Range(1000, 40).Select(i => (uint)i).ToList()));
            var path = Path.Combine(scratch, "dup-hand.txt");
            p.Save(path, backup: false);
            var healthy = Lines(Profile.Load(path)!.Career) == Lines(p.Career);
            var hand = File.ReadAllLines(path).First(l => l.StartsWith("careerhand "));
            File.AppendAllText(path, hand + "\n" + hand + "\n");
            int n = Profile.Load(path)!.Career.Total("owndeckswon");
            int want = Br("hardhands") ? 3 : 1;
            Check($"a careerhand line given three times counts one hand ({n}; want {want}); a healthy save still round-trips ({healthy})", n == want && healthy);
        }
        // "acc <id> 0 ..." is an earned line: its first-time pay is not paid again.
        {
            var p = Fresh();
            p.Career.ReadLine("acc", new[] { "knockout", "0", "-", "0" }, "knockout 0 - 0");
            int loaded = Times(p, "knockout");
            var r = data.AfterDuel(p, Full(cards), Ctx());
            bool paidAgain = r.Earned.Any(e => e.First && e.Def.Id == "knockout");
            var fresh = Fresh();
            var rf = data.AfterDuel(fresh, Full(cards), Ctx());
            bool paidFresh = rf.Earned.Any(e => e.First && e.Def.Id == "knockout");
            Check($"an earned line with a zero count reads as earned once ({loaded}) and does not pay its first time again (paid again {paidAgain}, want {Br("hardacc")}); a clean save does ({paidFresh})",
                loaded == 1 && paidAgain == Br("hardacc") && paidFresh && Times(p, "knockout") == 2);
        }
        // A duplicate id in the data file is reported and only the first entry loads.
        {
            var d = Accomplishments.Parse("acc: twin | duel | First Twin\ntext: t\nneed: won\npays: dp:5\n\nacc: twin | duel | Second Twin\ntext: t\nneed: won\npays: dp:700\n");
            var twin = d.Find("twin");
            int count = d.All.Count(x => x.Id == "twin");
            int want = Br("harddup") ? 2 : 1;
            Check($"a duplicate id is reported ({d.Problems.Count(x => x.Contains("duplicate id"))}) and loads once ({count}, want {want}), the first ({twin?.Name}, {(twin == null ? "" : Rewards(twin.Pays[0]))})",
                d.Problems.Any(x => x.Contains("duplicate id")) && count == want && twin?.Name == "First Twin" && Rewards(twin.Pays[0]) == "dp:5");
        }
        // Counters at the integer limit saturate at 100,000,000 (a read, a count, a card's plays), they don't wrap.
        {
            var p = Fresh();
            var path = Path.Combine(scratch, "huge.txt");
            p.Save(path, backup: false);
            File.AppendAllText(path, "career monsters 2147483647\ncareer spells 2147483647\ncareer traps 2147483647\ncareercard 26202165 2147483647 2147483647\n"
                                     + "careerpartner vera 2147483647 2147483647\nacc knockout 2147483647 2026-12-01 0\n");
            var big = Profile.Load(path)!;
            int cap = CareerStats.Cap;
            bool read = big.Career.Total("played") == cap && big.Career.Total("monsters") == cap && big.Career.Cards[Sangan] == (cap, cap)
                        && big.Career.Partners["vera"] == (cap, cap) && Times(big, "knockout") == cap;
            var q = Fresh();
            q.Career.Totals["wins"] = int.MaxValue;
            q.Career.Cards[Sangan] = (int.MaxValue, 0);
            var s = Blank(cards);
            s.Plays[Sangan] = 3;
            data.AfterDuel(q, s, Ctx());
            int wins = q.Career.Total("wins"), plays = q.Career.Cards[Sangan].plays;
            int want = Br("hardcap") ? int.MinValue : cap;
            Check($"counters saturate at {cap:N0}: read ({big.Career.Total("played"):N0} played, {Times(big, "knockout"):N0} times), counted (wins {wins:N0}, want {want:N0}; a card's plays {plays:N0})",
                read && wins == want && plays == cap);
        }
        // The same duel settled twice counts once (the context, or the stats on the same profile); two different duels both count.
        {
            string Snap(Profile q) => Lines(q.Career) + "|" + q.Dp + "|" + string.Join(",", q.DpEarned.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value));
            var reward = new DuelReward { WinDp = 300, FirstWin = true };
            var p = Fresh();
            var stats = Full(cards);
            var ctx = Ctx(reward: reward);
            var r1 = data.AfterDuel(p, stats, ctx);
            string once = Snap(p);
            var r2 = data.AfterDuel(p, stats, ctx);
            var r3 = data.AfterDuel(p, stats, Ctx(reward: reward));
            var r4 = data.AfterDuel(p, null, ctx);
            bool same = Snap(p) == once && r2.Dp == 0 && r2.Earned.Count == 0 && r3.Dp == 0 && r4.Dp == 0 && r1.Dp > 0;
            var q = Fresh();
            data.AfterDuel(q, Full(cards), Ctx(reward: reward));
            data.AfterDuel(q, Full(cards), Ctx(reward: reward));
            // The same stats on another profile is another count (the twin-profile checks do it).
            var other = Fresh();
            var r5 = data.AfterDuel(other, stats, Ctx(reward: reward));
            int wantDuels = Br("hardtwice") ? 2 : 1;
            Check($"the same duel settled twice counts once: duels {p.Career.Total("duels")} (want {wantDuels}), wins {p.Career.Total("wins")}, DP {p.Dp} and the ledger and times unchanged ({(Snap(p) == once)}); "
                  + $"two different duels count twice ({q.Career.Total("duels")}); the stats on another profile still count ({r5.Dp == r1.Dp})",
                same && p.Career.Total("duels") == wantDuels && p.Career.Total("wins") == wantDuels && q.Career.Total("duels") == 2 && r5.Dp == r1.Dp);
        }
    }

    private static Profile OldSave(int wins, int beaten, int losses)
    {
        var p = new Profile { Exp = 20000 };
        for (int i = 0; i < beaten; i++) p.Wins[$"old-{i:000}"] = 1;
        p.Wins["old-000"] += wins - beaten;
        if (losses > 0) p.Losses["old-001"] = losses;
        return p;
    }

    private static void Step11Backfill(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, string root, string scratch)
    {
        Console.WriteLine("\n 11. The one-time back-fill (spec 6.3):");
        foreach (var (name, wins, beaten, want, tokens) in new[] { ("mid-campaign save (38 wins, 32 beaten)", 38, 32, 600, 0), ("QA champion save (207 wins, 81 beaten)", 207, 81, 2500, 1) })
        {
            var p = OldSave(wins, beaten, 12);
            int dp0 = p.Dp;
            var r1 = data.Backfill(p);
            var r2 = data.Backfill(p);
            int wantDp = Br("backfill") ? want + 100 : want;
            bool extras = tokens == 0 || (r1.Tokens == 1 && data.TitlesOwned(p).Any(t => t.Id == "well-met") && Owned(data, p, "well-met"));
            Check($"{name}: pays {r1.BackfillDp:N0} DP under accomplish.backfill (want {wantDp:N0}), {r1.Tokens} token(s){(tokens > 0 ? ", the Well Met title and poster" : "")}; "
                  + $"a second call pays {r2.Dp}; {string.Join(", ", r1.Events)}; FromMemory {string.Join(",", p.Career.FromMemory)}",
                r1.BackfillDp == wantDp && p.Dp - dp0 == wantDp && Earned(p, Ledger.AccomplishBackfill) == wantDp && r1.Tokens == tokens && extras && r2.Dp == 0
                && r2.Earned.Count == 0 && p.Career.BackfillDone && r1.Events.Contains("careerbackfill")
                && p.Career.FromMemory.OrderBy(k => k).SequenceEqual(new[] { "duels", "losses", "wins" }) && p.Career.Total("wins") == wins);
        }
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        var fresh = Profile.New(starter, cards, printings);
        var path = Path.Combine(scratch, "new-save.txt");
        fresh.Save(path, backup: false);
        var lines = File.ReadAllLines(path);
        var bf = data.Backfill(fresh);
        Check($"Profile.New writes `careerbf 1` ({lines.FirstOrDefault(l => l.StartsWith("careerbf"))}) and its back-fill pays nothing ({bf.Dp})",
            lines.Any(l => l.StartsWith("careerbf 1")) && lines.Any(l => l.StartsWith("careersince ")) && bf.Dp == 0 && bf.Earned.Count == 0);
        // Loaded twice from the file, as the app would: one payment.
        var old = OldSave(38, 32, 12);
        var oldPath = Path.Combine(scratch, "old-backfill.txt");
        old.Save(oldPath, backup: false);
        var first = Profile.Load(oldPath)!;
        int paid1 = data.Backfill(first).Dp;
        first.Save(oldPath, backup: false);
        var second = Profile.Load(oldPath)!;
        int paid2 = data.Backfill(second).Dp;
        Check($"an old save loaded, back-filled and saved, then loaded again: {paid1} then {paid2} DP (the careerbf line keeps it once)", paid1 == 600 && paid2 == 0);
    }

    // ---------------- 12. dormant grammar ----------------

    private const string Fixture = """
        rule: repeat-unit 25
        acc: daily-hitter | day | Daily Hitter
        text: Land a 2,000-damage hit today
        need: won bighit>=2000
        days: mon,wed,fri
        pays: dp:50

        acc: weekly-wins | week | Weekly Wins
        text: Win 10 duels this week
        need: won week.wins>=10
        pays: dp:300

        acc: quiet-secret | duel | A Quiet Secret
        text: Win without playing a card
        need: won played==0
        pays: title:quiet
        hidden: Some wins need nothing at all | the circuit
        find: few

        title: quiet | Quiet One
        """;

    private static void Step12Dormant(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, Func<string, bool> sceneExists,
        string campaignDir)
    {
        Console.WriteLine("\n 12. Day, week and hidden entries: parsed, checked, switched off (spec 5.3-5.4):");
        var fx = Accomplishments.Parse(Fixture, sceneExists);
        Check($"a fixture with a day, a week and a hidden entry parses with 0 problems ({fx.All.Count} entries{(fx.Problems.Count > 0 ? ": " + string.Join(" | ", fx.Problems) : "")})",
            fx.Problems.Count == 0 && fx.All.Count == 3 && fx.All.Count(d => d.Hidden) == 1);
        const string head = "acc: x | duel | X\ntext: t\n";
        var errors = new (string name, string text)[]
        {
            ("an unknown key", head + "need: won\npays: dp:5\nwhatever: 1\n"),
            ("an unknown flag", head + "need: won lucky\npays: dp:5\n"),
            ("an unknown stat key", head + "need: won luck>=3\npays: dp:5\n"),
            ("an unknown mode", head + "need: won mode:space\npays: dp:5\n"),
            ("count: missing on a career entry", "acc: c | career | C\ntext: t\ntiers: 1, 2\npays: dp:5; dp:6\n"),
            ("count: on a duel entry", head + "need: won\ncount: career.wins\npays: dp:5\n"),
            ("tiers not ascending", "acc: c | career | C\ntext: t\ncount: career.wins\ntiers: 5, 2\npays: dp:5; dp:6\n"),
            ("tiers and pays groups not matching", "acc: c | career | C\ntext: t\ncount: career.wins\ntiers: 1, 2\npays: dp:5\n"),
            ("repeat: on a career entry", "acc: c | career | C\ntext: t\ncount: career.wins\ntiers: 1\npays: dp:5\nrepeat: dp:5\n"),
            ("a reward naming an unknown title", head + "need: won\npays: title:nobody\n"),
            ("a reward naming an unknown poster", head + "need: won\npays: poster:nobody\n"),
            ("a scene story.txt lacks", head + "need: won\npays: scene:no-such-scene\n"),
            ("a day entry without days:", "acc: d | day | D\ntext: t\nneed: won\npays: dp:5\n"),
            ("days: on a duel entry", head + "need: won\npays: dp:5\ndays: mon\n"),
            ("a dp: reward on a hidden entry", head + "need: won\npays: dp:5\nhidden: h | w\nfind: few\n"),
            ("a duplicate id", head + "need: won\npays: dp:5\n" + head + "need: won\npays: dp:5\n"),
            ("a name over 32 characters", "acc: x | duel | " + new string('N', 33) + "\ntext: t\nneed: won\npays: dp:5\n"),
            ("a text over 70 characters", "acc: x | duel | X\ntext: " + new string('T', 71) + "\nneed: won\npays: dp:5\n"),
            ("a title over 22 characters", "title: long | " + new string('L', 23) + "\n"),
            ("repeat-unit out of range", "rule: repeat-unit 4\n"),
            ("repeat-slots out of range", "rule: repeat-slots 6\n"),
            ("repeat-share out of range", "rule: repeat-share 13\n"),
            ("an unknown rule", "rule: repeat-luck 3\n"),
            ("an acc: id with whitespace", "acc: two words | duel | X\ntext: t\nneed: won\npays: dp:5\n"),
            ("a title: id with whitespace", "title: two words | Two Words\n"),
            ("a poster: id with whitespace", "poster: two words | Two | Words | #112233\n"),
            ("repeat: dp:<n> on a hidden entry", head + "need: won\npays: title:quiet\nrepeat: dp:25\nhidden: h | w\nfind: few\ntitle: quiet | Quiet\n"),
            ("repeat: dp:<n> not a multiple of repeat-unit", head + "need: won\npays: dp:5\nrepeat: dp:30\n"),
            ("repeat: dp:0", head + "need: won\npays: dp:5\nrepeat: dp:0\n"),
            // The per-card check (JAK-154): ids only, each once, on a duel entry that also needs won and own.
            ("an empty card: list", head + "need: won own card:\npays: dp:5\n"),
            ("an empty card in a card: list", head + "need: won own card:55144522,,12580477\npays: dp:5\n"),
            ("a card: id that isn't a number", head + "need: won own card:pot\npays: dp:5\n"),
            ("a card: id of 0", head + "need: won own card:0\npays: dp:5\n"),
            ("a signed card: id", head + "need: won own card:-55144522\npays: dp:5\n"),
            ("a card: id past the 32-bit range", head + "need: won own card:9999999999\npays: dp:5\n"),
            ("a card named twice in card:", head + "need: won own card:55144522,55144522\npays: dp:5\n"),
            ("a card named twice in card: with a leading 0", head + "need: won own card:55144522,055144522\npays: dp:5\n"),
            ("a card: check without own", head + "need: won card:55144522\npays: dp:5\n"),
            ("a card: check without won", head + "need: own card:55144522\npays: dp:5\n"),
            ("a card: check on a day entry", "acc: d | day | D\ntext: t\nneed: won own card:55144522\ndays: mon\npays: dp:5\n"),
        };
        var silent = errors.Where(e => Accomplishments.Parse(e.text, sceneExists).Problems.Count == 0).Select(e => e.name).ToList();
        if (Br("dormant")) silent.Clear();
        Check($"each of the {errors.Length} errors of 5.3 is reported, never thrown{(silent.Count > 0 ? "; silent: " + string.Join(", ", silent) : "")}",
            silent.Count == 0 && !Br("dormant"));
        // An id with whitespace can't round-trip a save line ("acc <id> <times> ..."): it is never payable, and a win, a save and
        // load and a second win pay each first-time exactly once.
        {
            var spaced = Accomplishments.Parse(File.ReadAllText(Path.Combine(campaignDir, Accomplishments.FileName))
                + "\nacc: two words | duel | Two Words\ntext: Win\nneed: won\npays: dp:100\n", sceneExists);
            var p0 = Fresh();
            var path = Path.Combine(Path.GetTempPath(), "ygo-career-ws-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt");
            var w1 = spaced.AfterDuel(p0, Full(cards), Ctx(reward: new DuelReward { WinDp = 350, FirstWin = true }));
            p0.Save(path, backup: false);
            var p1 = Profile.Load(path)!;
            try { File.Delete(path); } catch { }
            var w2 = spaced.AfterDuel(p1, Full(cards), Ctx(reward: new DuelReward { WinDp = 350, FirstWin = true }));
            int spacedPaid = w1.Earned.Concat(w2.Earned).Count(e => e.Def.Id.Any(char.IsWhiteSpace));
            int wantSecond = Br("dormant") ? w1.FirstDp : 0;
            Check($"an entry id with whitespace is a problem ({spaced.Problems.Count(x => x.Contains("two words"))} reported) and never pays ({spacedPaid} earnings); "
                  + $"win, save and load, win: first-times {w1.FirstDp} then {w2.FirstDp}",
                spaced.Problems.Any(x => x.Contains("two words")) && spacedPaid == 0 && w1.FirstDp > 0 && w2.FirstDp == wantSecond);
        }
        var empty = Accomplishments.Parse("", sceneExists);
        var missingDir = Accomplishments.Load(Path.Combine(Path.GetTempPath(), "no-such-campaign-" + Guid.NewGuid().ToString("N")), sceneExists);
        Accomplishments.Load(campaignDir, sceneExists);   // Load sets Posters.CareerPosters: put the shipped ones back
        Check($"an empty text and a missing file give no entries ({empty.All.Count}, {missingDir.All.Count}) and no problems", empty.All.Count == 0 && missingDir.All.Count == 0 && missingDir.Problems.Count == 0);
        // Switched off: with NullCalendar nothing day or week pays or lists; a hidden entry lists once earned.
        var p = Fresh();
        var s = Blank(cards);
        s.Tally.BiggestHit = 5000;
        var before = fx.Listed(p, NullCalendar.Instance).Select(d => d.Id).ToList();
        var res = fx.AfterDuel(p, s, Ctx(reward: new DuelReward { WinDp = 350, FirstWin = true }), NullCalendar.Instance);
        var after = fx.Listed(p, NullCalendar.Instance).Select(d => d.Id).ToList();
        Check($"with NullCalendar a day or week entry never pays (earned: {string.Join(", ", res.Earned.Select(e => e.Def.Id))}; DP {res.Dp}) or lists (before {string.Join(",", before)}); "
              + $"the hidden one lists only once earned (after {string.Join(",", after)}); FoundSecrets {fx.FoundSecrets(p, AccScope.Duel)}",
            Times(p, "daily-hitter") == 0 && Times(p, "weekly-wins") == 0 && res.Dp == 0 && before.Count == 0 && after.SequenceEqual(new[] { "quiet-secret" })
            && fx.FoundSecrets(p, AccScope.Duel) == 1 && fx.TitlesOwned(p).Any(t => t.Id == "quiet"));
    }

    // ---------------- 13. source guard ----------------

    /// <summary>The guard's findings in one source text: every forbidden form, as "&lt;form&gt; in &lt;file&gt;:&lt;line&gt;".</summary>
    internal static List<string> GuardFindings(string file, string text)
    {
        var found = new List<string>();
        // The four Scorebook kinds and Stage 2's two (CALENDAR-SPEC 5.3: the daily and weekly challenges).
        var allowedKinds = new HashSet<string>
        {
            "Ledger.AccomplishDuel", "Ledger.AccomplishRepeat", "Ledger.AccomplishCareer", "Ledger.AccomplishBackfill", "Ledger.AccomplishDay", "Ledger.AccomplishWeek",
        };
        var lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var code = Regex.Replace(line, @"//.*$", "");
            code = Regex.Replace(code, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\"");
            string at = $"{file}:{i + 1}";
            foreach (Match m in Regex.Matches(code, @"\.Earn\s*\(\s*([^,\)]*)"))
            {
                var arg = m.Groups[1].Value.Trim();
                if (!allowedKinds.Contains(arg) && !Regex.IsMatch(arg, @"^[a-z][A-Za-z0-9]*$")) found.Add($".Earn({arg}) in {at}");
            }
            foreach (Match m in Regex.Matches(code, @"\bLedger\.([A-Za-z]+)"))
                if (!allowedKinds.Contains("Ledger." + m.Groups[1].Value)) found.Add($"Ledger.{m.Groups[1].Value} in {at}");
            if (Regex.IsMatch(code, @"\.Spend\s*\(")) found.Add($".Spend( in {at}");
            if (Regex.IsMatch(code, @"\b(AddExp|PayDuel)\s*\(")) found.Add($"AddExp/PayDuel in {at}");
            foreach (Match m in Regex.Matches(code, @"\.(Dp|Exp|Tokens)\s*(\+\+|--|\+=|-=|\*=|/=|=(?!=))"))
                if (!(m.Groups[1].Value == "Tokens" && m.Groups[2].Value == "+=")) found.Add($".{m.Groups[1].Value} {m.Groups[2].Value} in {at}");
        }
        return found;
    }

    private static void Step13Guard(Action<string, bool> Check, Func<string, bool> Br, string root)
    {
        Console.WriteLine("\n 13. The source guard (spec 8.1: every DP move is Earn with the four kinds and Stage 2's two; no Spend, no EXP; tokens only +=):");
        var files = new[] { "DuelStats.cs", "CareerStats.cs", "Accomplishments.cs" };
        var found = new List<string>();
        var missing = new List<string>();
        foreach (var f in files)
        {
            var path = Path.Combine(root, "src", "Ygo.Engine", "Campaign", f);
            if (!File.Exists(path)) { missing.Add(f); continue; }
            found.AddRange(GuardFindings(f, File.ReadAllText(path)));
        }
        if (Br("guard")) found.Add("(the broken expectation: a finding)");
        Check($"{string.Join(", ", files)}: no forbidden form{(missing.Count > 0 ? "; missing: " + string.Join(", ", missing) : "")}{(found.Count > 0 ? "; found: " + string.Join("; ", found.Take(8)) : "")}",
            found.Count == 0 && missing.Count == 0);
        const string probe = "class P {\n"
            + " void A(Profile p) { p.Earn(Ledger.Sell, 5); }\n"
            + " void B(Profile p) { p.Spend(Ledger.AccomplishDuel, 5); }\n"
            + " void C(Profile p) { p.Dp = 5; p.Dp += 1; p.Exp += 9; p.Tokens = 2; p.Tokens -= 1; p.Tokens++; }\n"
            + " void D(Profile p) { Leveling.AddExp(p, 9); Circuits.PayDuel(p); }\n"
            + " void E(Profile p) { p.Earn(\"accomplish.duel\", 5); p.Earn(Ledger.AccomplishRepeat, 5); p.Tokens += 1; if (p.Dp == 0) { } }\n"
            + "}\n";
        var caught = GuardFindings("Probe.cs", probe);
        var want = new[]
        {
            ".Earn(Ledger.Sell) in Probe.cs:2", "Ledger.Sell in Probe.cs:2", ".Spend( in Probe.cs:3", ".Dp = in Probe.cs:4", ".Dp += in Probe.cs:4", ".Exp += in Probe.cs:4",
            ".Tokens = in Probe.cs:4", ".Tokens -= in Probe.cs:4", ".Tokens ++ in Probe.cs:4", "AddExp/PayDuel in Probe.cs:5", ".Earn(\"\") in Probe.cs:6",
        };
        var notCaught = want.Where(w => !caught.Contains(w)).ToList();
        var extra = caught.Where(c => !want.Contains(c)).ToList();
        Check($"a probe file shows each form caught ({caught.Count} findings; an allowed Earn, Tokens += and Dp == pass){(notCaught.Count > 0 ? "; not caught: " + string.Join(", ", notCaught) : "")}"
              + (extra.Count > 0 ? "; caught too: " + string.Join(", ", extra) : ""), notCaught.Count == 0 && extra.Count == 0);
    }

    // ---------------- 14. cosmetics ----------------

    private static void Step14Cosmetics(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, ICardDataProvider cards, Circuits circuits)
    {
        Console.WriteLine("\n 14. Titles and trophy posters (spec 3.7-3.8):");
        var p = Fresh();
        var all = Posters.AllFor(p);
        var career = all.Where(x => PosterTable.Any(t => t.id == x.Id)).ToList();
        bool inkOnly = career.All(x => x.Card == 0 && x.HiddenUntil == Accomplishments.PosterSeenPrefix + x.Id);
        Check($"the 24 career posters appear through Posters.AllFor ({career.Count}) and Find ({PosterTable.Count(t => Posters.Find(t.id, p) != null)}), ink only with HiddenUntil "
              + $"career-poster:<id> ({inkOnly}); the last built-in poster stays midnight-bill ({Posters.All[^1].Id})",
            career.Count == 24 && PosterTable.All(t => Posters.Find(t.id, p) != null) && inkOnly && Posters.All[^1].Id == "midnight-bill");
        var steps = new List<string>();
        bool ok = true;
        foreach (var (traps, wantListed, wantEarned) in new[] { (999, false, false), (1, true, false), (1999, true, false), (1, true, true) })
        {
            var s = Blank(cards);
            s.Traps = traps;
            data.AfterDuel(p, s, Ctx(winner: 1));
            bool listed = p.Seen.Contains(Accomplishments.PosterSeenPrefix + "trapsmith");
            bool earned = Posters.Find("trapsmith", p) is { } poster && Posters.IsUnlocked(poster, circuits, p);
            steps.Add($"{p.Career.Total("traps")} traps: tier {Tier(p, "trapsmith")}, listed {listed}, earned {earned}");
            ok &= listed == wantListed && earned == wantEarned;
        }
        Check($"Trapsmith's poster is listed from T3 and earned at T4 ({string.Join("; ", steps)})", ok);
        var q = Fresh();
        bool refused = !data.WearTitle(q, "trapsmith") && q.Career.Title == "" && data.TitleText(q) == null;
        bool unknown = !data.WearTitle(q, "no-such-title");
        q.Career.Totals["traps"] = 999;
        var s1 = Blank(cards);
        s1.Traps = 1;
        data.AfterDuel(q, s1, Ctx(winner: 1));
        bool worn = data.WearTitle(q, "trapsmith") && data.TitleText(q) == "Trapsmith";
        bool off = data.WearTitle(q, null) && q.Career.Title == "";
        if (Br("cosmetics")) refused = !refused;
        Check($"WearTitle refuses an unowned title ({refused}) and an unknown one ({unknown}); owned at Trapsmith III it's worn ({worn}, \"{data.TitleText(q) ?? "-"}\" before taking it off: {off})",
            refused && unknown && worn && off);
    }

    // ---------------- 15. the hook ----------------

    private static void Step15Hook(Action<string, bool> Check, Func<string, bool> Br, Accomplishments data, string root, List<Personality> roster, Circuits circuits,
        Library library, GuestList guests)
    {
        Console.WriteLine("\n 15. The hook outside the record methods (trap 1) and DuelReward.WinDp (spec 8.1):");
        {
            var p = Fresh();
            for (int m = 0; m < circuits.All[0].Matches.Count; m++) circuits.Record(p, 0, m, 0);
            circuits.Record(p, 0, 0, 1);
            circuits.RecordTag(p, 0, 0, 0);
            GuestList.Record(p, circuits, guests.All[0], false, 0);
            int moved = p.Career.Totals.Count(t => t.Value != 0) + p.Career.Earned.Count + p.Career.Decks.Count;
            if (Br("hook")) moved += 1;
            Check($"Circuits.Record, RecordTag and GuestList.Record alone move no Career counter ({moved} moved; accomplish.* earned {p.DpEarned.Where(e => e.Key.StartsWith("accomplish")).Sum(e => e.Value)})",
                moved == 0 && !p.DpEarned.Keys.Any(k => k.StartsWith("accomplish")));
        }
        {
            var p = Fresh();
            p.LiveDuel = new LiveDuel { Kind = LiveDuels.Circuit, Event = 0, Match = 0 };
            var s = LiveDuels.Settle(p, circuits, library, guests, career: data);
            Check($"LiveDuels.Settle with the Career counts the loss as left (duels {p.Career.Total("duels")}, losses {p.Career.Total("losses")}, left {p.Career.Total("left")}, "
                  + $"monsters {p.Career.Total("monsters")}; settlement's Career {(s?.Career != null ? "set" : "null")})",
                s?.Career != null && p.Career.Total("duels") == 1 && p.Career.Total("losses") == 1 && p.Career.Total("left") == 1 && p.Career.Total("monsters") == 0
                && p.Career.Total("conceded") == 0);
        }
        // WinDp for each of the six record methods: win, loaner win, rematch, champion win (circuit), loss.
        var rows = new List<string>();
        bool ok = true;
        void Row(string what, int got, int want) { rows.Add($"{what} {got}{(got != want ? $" (want {want})" : "")}"); ok &= got == want; }
        int share(int dp) => (int)Math.Round(dp * Loaners.DpShare);
        {
            var p = Fresh(50_000_000);
            int firstWin = circuits.WinDp(0) + Circuits.FirstWinBonus;
            var matches = circuits.All[0].Matches.Count;
            var wins = new List<int>();
            for (int m = 0; m < matches; m++) wins.Add(circuits.Record(p, 0, m, 0).WinDp);
            Row("circuit first wins (the last one clears: prize out)", wins.Distinct().Count() == 1 ? wins[0] : -1, firstWin);
            Row("circuit rematch", circuits.Record(p, 0, 0, 0).WinDp, Circuits.RepeatWinDp);
            Row("circuit loss", circuits.Record(p, 0, 0, 1).WinDp, 0);
            var l = Fresh(50_000_000);
            Row("circuit loaner first win", circuits.Record(l, 0, 0, 0, loaner: true).WinDp, share(firstWin));
            p.NewGamePlus(circuits);
            Row("circuit champion-rate win", circuits.Record(p, 0, 0, 0).WinDp, circuits.ChampionWinDp(0));
        }
        {
            var p = Fresh(50_000_000);
            for (int c = 0; c <= circuits.TagCups[0].After; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++) circuits.Record(p, c, m, 0);
            int want = circuits.TagFirstWinDp(p, 0);
            Row("Tag Cup first win", circuits.RecordTag(p, 0, 0, 0).WinDp, want);
            Row("Tag Cup rematch", circuits.RecordTag(p, 0, 0, 0).WinDp, Circuits.RepeatWinDp);
            Row("Tag Cup loss", circuits.RecordTag(p, 0, 0, 1).WinDp, 0);
        }
        {
            var p = Fresh(50_000_000);
            var g = guests.All[0];
            int duelDp = circuits.DuelDp(circuits.Current(p), false);
            Row("guest first win (prize out)", GuestList.Record(p, circuits, g, false, 0).WinDp, duelDp);
            Row("guest rematch", GuestList.Record(p, circuits, g, false, 0).WinDp, Circuits.RepeatWinDp);
            Row("guest loss", GuestList.Record(p, circuits, g, false, 1).WinDp, 0);
            var l = Fresh(50_000_000);
            Row("guest loaner first win", GuestList.Record(l, circuits, g, false, 0, loaner: true).WinDp, share(circuits.DuelDp(circuits.Current(l), false)));
        }
        {
            var p = Fresh(50_000_000);
            p.LibraryOpen = true;
            Row("Library cup first win", library.Record(p, 0, 0, 0, loaner: false, built: true).WinDp, Library.WinDp + Circuits.FirstWinBonus);
            Row("Library cup rematch", library.Record(p, 0, 0, 0, loaner: false, built: true).WinDp, Library.RepeatWinDp);
            Row("Library cup loss", library.Record(p, 0, 0, 1, loaner: false, built: true).WinDp, 0);
            var l = Fresh(50_000_000);
            l.LibraryOpen = true;
            Row("Library cup loaner first win", library.Record(l, 0, 0, 0, loaner: true, built: false).WinDp, share(Library.WinDp + Circuits.FirstWinBonus));
            Row("final first win", library.RecordFinal(p, 0, 0, "classic").WinDp, Library.WinDp + Circuits.FirstWinBonus);
            Row("final repeat", library.RecordFinal(p, 0, 0, "classic").WinDp, Library.RepeatWinDp);
            Row("final loss", library.RecordFinal(p, 0, 1, "classic").WinDp, 0);
        }
        {
            var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
                .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
            var ladder = Ladder.Load(Path.Combine(root, "campaign", Ladder.FileName), roster, deckFiles.ContainsKey);
            if (ladder.Rungs.Count > 0 && ladder.Opener != null)
            {
                // A veteran save (LadderTest's): the Every Era final won and the opener beaten once.
                var p = Fresh(50_000_000);
                for (int r = 0; r < library.Rounds.Count; r++) p.LibraryWins[library.FinalKey(r)] = 1;
                p.Wins[ladder.Opener.Id] = 1;
                var seat = ladder.Next(p, p.Ladder, library);
                var first = seat == null ? null : ladder.Record(p, p.Ladder, library, seat, 0);
                Row("Ladder first climb", first?.Reward.WinDp ?? -1, Ladder.FirstClimbDp);
                var next = ladder.Next(p, p.Ladder, library);
                var loss = next == null ? null : ladder.Record(p, p.Ladder, library, next, 1);
                Row("Ladder loss", loss?.Reward.WinDp ?? -1, 0);
            }
            else { rows.Add("Ladder: no rungs"); ok = false; }
        }
        Check($"WinDp: {string.Join("; ", rows)}", ok);
    }
}

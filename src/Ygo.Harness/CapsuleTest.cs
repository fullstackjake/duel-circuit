using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.AI;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// `--capsule-test [--break name,...]`: Gus's Time Capsule (JAK-54; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.5). Part 1
/// (stage T1): the sealed builder's rules on hand-made piles and real packs, the buildable gate, the vault file's round trip
/// and every loader rule, and the box lines of campaign/capsules.txt (no later stage's Run is ever called here). Part 2 (stage T4) is the rules of the mode.
/// Every line states one rule and fails when it is broken; `--break` feeds a rule a deliberately wrong expectation (the names
/// are in <see cref="Breaks"/>): the run must then FAIL on that line. Piles are picked from the card data at run time by
/// property (type, level, value), never from a list of names written here. Writes no file.
/// </summary>
public static class CapsuleTest
{
    /// <summary>The rules `--break` can feed a wrong expectation, to see their line fail.</summary>
    public static readonly string[] Breaks =
    {
        "determinism", "outside", "copies", "size", "gate", "roundtrip", "problems", "boxes", "fixture", "ritual", "fusion", "extra", "tribute",
        "target", "link", "xyz", "synchro",
    };

    /// <summary>What both parts share: the card data, the catalog, the check counters and the breaks.</summary>
    public sealed class Context
    {
        public string Root = "";
        public ICardDataProvider Cards = null!;
        public PackCatalog Catalog = null!;
        public Action<string, bool> Check = null!;
        public Func<string, bool> Br = null!;
    }

    public static int Run(string root, string[] args)
    {
        var broken = new HashSet<string>();
        for (int i = 0; args != null && i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
        int failures = 0, passed = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else failures++;
        }
        if (broken.Count > 0) Console.WriteLine($"--capsule-test with deliberately wrong expectations for: {string.Join(", ", broken)} (those lines must FAIL)");
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var ctx = new Context { Root = root, Cards = cards, Catalog = new PackCatalog(printings, cards), Check = Check, Br = broken.Contains };
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            Part1(ctx);
        }
        catch (Exception e)
        {
            Check($"part 1 ran to the end (threw {e.GetType().Name}: {e.Message})", false);
        }
        Part2(ctx);
        Console.WriteLine($"  ({timer.Elapsed.TotalSeconds:F1} s)");
        Console.WriteLine(failures == 0 ? $"\nCapsule test: all {passed} checks passed." : $"\nCapsule test: {passed} passed, {failures} failed.");
        return failures == 0 ? 0 : 1;
    }

    /// <summary>The names `--break` can feed a wrong expectation in part 2 (stage T4).</summary>
    public static readonly string[] Breaks2 =
    {
        "data", "words", "parse", "empty", "trigger", "unlock", "shelf", "stars", "entry", "free", "blocked", "double", "pile", "reveal",
        "autobuild", "deckrules", "offset", "clamp", "pairing", "reload", "gus", "toss", "knobs", "characters", "levels", "record", "draw",
        "settle", "forfeit", "finish", "guard", "frame", "roundtrip2", "default", "malformed", "broken", "ngplus", "resume", "oldsave",
        "zeropay", "count", "retire", "reroll", "noseat", "rerate", "forfeitlive", "tamper", "levelline",
        "packcards", "runtape", "opentape", "honestruns", "shippedsaves", "honestchanges", "editedruns", // JAK-121
        "fullstrength", "fiverounds", "reloadmet", "repile", // JAK-120
        "deposit", "cletter", "forfeitpay", "paytable", "sittingpay", "payparse", "depositline", "olddeposit", "freepay", "freeline", "freerule", "bigdeposit", "stranded", "freeflag", "freecap", "coffset", // JAK-153
    };

    /// <summary>The old-save fixture (JAK-54 T4): a rich save with no capsule activity, written by Profile's save code.</summary>
    public const string OldSaveFixture = "src/Ygo.Harness/fixtures/capsule/save-257e264.txt";

    /// <summary>
    /// The save the old-save fixture holds: circuit, tag and guest results, the Library open, a Road run paid and forfeited, a bus
    /// stage, a counted Scorebook duel and the week's calendar, nothing of the capsule. Fixed salt and start date; no real names.
    /// </summary>
    internal static Profile RichSave(CalendarTest.Env env)
    {
        var p = Profile.New(env.Starter, env.Cards, env.Printings);
        p.Started = new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc);
        p.Career.Since = p.Started.Date;
        p.Collection.Salt = 0x257E264u;
        env.Circuits.Record(p, 0, 0, 1);
        for (int m = 0; m < env.Circuits.All[0].Matches.Count; m++) env.Circuits.Record(p, 0, m, 0);
        env.Circuits.Record(p, 0, 0, 2);
        if (env.Circuits.TagCups.Count > 0) env.Circuits.RecordTag(p, 0, 0, 0);
        if (env.Guests.All.Count > 0) GuestList.Record(p, env.Circuits, env.Guests.All[0], false, 0);
        p.LibraryOpen = true;
        p.Earn(Ledger.Debug, 30000);
        var road = Road.Load(env.CampaignDir, env.Roster);
        if (road.Pool.Count > 0 && RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]) != null) RoadPlay.Forfeit(p);
        if (road.BusStages.Count > 0) RoadPlay.PayBus(p, road);
        env.Career.AfterDuel(p, CareerTest.Blank(env.Cards), CareerTest.Ctx(winner: 0, mode: CareerMode.Circuit, deck: p.Deck, opponent: "vera"));
        p.Seen.Add("start");
        return p;
    }

    /// <summary>Part 2, stage T4: the mode's data, state and rules (build spec 3.3, 3.4, 3.7, section 5).</summary>
    public static void Part2(Context ctx)
    {
        var cards = ctx.Cards;
        var Check = ctx.Check;
        var Br = ctx.Br;
        var root = ctx.Root;
        var scratch = Path.Combine(Path.GetTempPath(), $"ygo-capsule-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(scratch);
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var capsulesText = File.ReadAllText(Path.Combine(root, "campaign", Capsules.FileName));
        var env = new CalendarTest.Env(root, cards) { Scratch = scratch };

        // ---- Hidden: --write-fixture rewrites the old-save fixture from RichSave ---------------------------------------
        var fixturePath = Path.Combine(root, OldSaveFixture);
        if (Environment.GetCommandLineArgs().Contains("--write-fixture"))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fixturePath)!);
            var rich = RichSave(env);
            File.WriteAllText(fixturePath, CapsuleCheck.SaveText(rich, scratch).Replace("\r", ""));
            Console.WriteLine($"\n(wrote {fixturePath})");
        }

        Console.WriteLine("\npart 2 (stage T4): the data file, campaign/capsules.txt (build spec 3.3):");
        var real = Capsules.Load(Path.Combine(root, "campaign"), roster, c => cards.Get(c) != null);
        var lv = real.Levels;
        string LevelsText(Capsules d) => string.Join(" / ", d.Levels.Select(l => $"{l.Level}:{l.Shift}:{l.Toss}:{(l.Gus ? "gus" : "-")}:{(l.AutoBuild ? "auto" : "-")}"));
        var wantLevels = "0:0:Random:-:auto / 1:50:Random:-:auto / 2:50:Cpu:-:auto / 3:50:Cpu:gus:auto / 4:100:Cpu:gus:-";
        if (Br("data")) wantLevels = wantLevels.Replace("1:50:Random", "1:50:Cpu");
        var r0 = real.Rules;
        Check($"capsules.txt reads with no Problems: host {real.Host}, seats {string.Join(" ", real.Seats)}, levels {LevelsText(real)}; the rules are the spec's "
              + $"(packs {r0.Packs}, shelf {r0.Shelf}, rounds {r0.Rounds}, entry {r0.Entry}+{r0.EntryStep}, frame {r0.Frame}, free below {r0.FreeBelow}, offset {r0.OffsetStart} "
              + $"+{r0.WinStep}/{r0.LossStep} in {r0.OffsetMin}..{r0.OffsetMax}, window {r0.Window} widen {r0.Widen} at least {r0.MinCandidates}, margin {r0.ClampMargin}, "
              + $"gus-floor {r0.GusFloor}, open-at {r0.OpenAt})" + (real.Problems.Count > 0 ? ": " + string.Join("; ", real.Problems) : ""),
            real.Problems.Count == 0 && real.Host == "old-gus" && real.Seats.SequenceEqual(new[] { "brask", "ines", "tink", "vera", "kit", "odile", "hollis", "rookie-ryo" })
            && LevelsText(real) == wantLevels && r0.Packs == 12 && r0.Shelf == 3 && r0.Rounds == 5 && r0.Entry == 700 && r0.EntryStep == 200 && r0.Frame == 2500
            && r0.FreeBelow == 1450 && r0.OffsetStart == -160 && r0.WinStep == 20 && r0.LossStep == -30 && r0.OffsetMin == -220 && r0.OffsetMax == 60
            && r0.Window == 60 && r0.Widen == 20 && r0.MinCandidates == 3 && r0.ClampMargin == 60 && Math.Abs(r0.GusFloor - 0.30) < 1e-9 && r0.OpenAt == 4
            && real.Boxes.Count == 8 && real.Boxes.All(b => b.Note.Length > 0 && b.Ships == CapsuleCheck.HasShippedVault(root, b.Id, c => cards.Get(c) != null)));
        var missingKeys = Capsules.LineKeys.Where(k => !real.LineKeysPresent.Contains(k)).ToList();
        if (Br("words")) missingKeys.Add("broken");
        var strangers = real.SeatLineCharacters.Where(c => c != real.Host && !real.Seats.Contains(c)).Distinct().ToList();
        Check($"every line: key the code asks for is in the file ({string.Join(" ", Capsules.LineKeys)}), every seatline: is for a seat or the host, an arc: line exists"
              + (missingKeys.Count + strangers.Count > 0 ? $"; missing {string.Join(",", missingKeys)}, strangers {string.Join(",", strangers)}" : ""),
            missingKeys.Count == 0 && strangers.Count == 0 && real.ArcLine(1) != null && real.Line("r4", new Dictionary<string, string> { ["wins"] = "3" }).Contains("3")
            && real.Line("nope") == "" && real.SeatLine("vera", "open", 7).Length > 0 && real.SeatLine("vera", "lose", 7) == "");

        Capsules P(string text, Func<string, string?>? vault = null) => Capsules.Parse(text, roster, vault ?? (_ => null));
        string baseText = string.Join("\n", capsulesText.Split('\n').Where(l => !l.StartsWith("box:") || l.StartsWith("box: c2002 "))
            .Select(l => l.StartsWith("box:") ? l.Replace("| ships yes", "| ships no") : l));
        var bad = new (string what, string text, Func<string, string?>? vault)[]
        {
            ("toss coin", baseText.Replace("level: 1 | shift 50  | toss random", "level: 1 | shift 50  | toss coin"), null),
            ("an unknown key", baseText + "\nnonsense: 1\n", null),
            ("a seatline for a stranger", baseText + "\nseatline: augie | open | hello\n", null),
            ("a seat with no profile", baseText.Replace("seats: brask", "seats: nobody-here brask"), null),
            ("a missing level", baseText.Replace("level: 2 |", "# level: 2 |"), null),
            ("an unknown rule", baseText + "\nrule: shelves 4\n", null),
            ("ships yes with no vault", baseText.Replace("| ships no", "| ships yes"), null),
            ("ships yes on an unrated vault", baseText.Replace("| ships no", "| ships yes"), id => string.Join("\n", CapsuleCheck.FixtureVaultText(cards, ctx.Catalog, capsulesText).Split('\n').Where(l => !l.StartsWith("elo ") && !l.StartsWith("rated:")))),
        };
        var badRows = bad.Select(b => (b.what, n: P(b.text, b.vault).Problems.Count)).ToList();
        int cleanProblems = P(baseText).Problems.Count;
        Check($"a bad capsules.txt is named in Problems, never thrown ({string.Join(", ", badRows.Select(b => $"{b.what}: {b.n}"))}; the file itself: {cleanProblems})",
            badRows.All(b => b.n > 0) && cleanProblems == (Br("parse") ? 1 : 0));

        var emptyDir = Path.Combine(scratch, "no-campaign-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(emptyDir);
        var shut = Capsules.Load(emptyDir, roster);
        Directory.Delete(emptyDir);
        var shutSave = CapsuleCheck.NewSave(0x5u);
        string shutBefore = CapsuleCheck.SaveText(shutSave, scratch);
        var shutShelf = CapsulePlay.Shelf(shutSave, shut, CapsuleCheck.FixtureBox, 0);
        var shutStart = CapsulePlay.Start(shutSave, shut, CapsuleCheck.FixtureBox, 0, 0);
        Check("a missing capsules.txt gives Capsules.Empty: the mode is shut, the shelf empty, Start refused and the save unchanged",
            ReferenceEquals(shut, Capsules.Empty) && !shut.IsOpen(shutSave) && shutShelf.Count == 0 && shutStart == null
            && (CapsuleCheck.SaveText(shutSave, scratch) == shutBefore) != Br("empty"));

        var data = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
        const string box = CapsuleCheck.FixtureBox;
        var vault = data.Box(box)!.Vault;
        var usable = CapsulePlay.Usable(vault);
        var good = new[] { "capsule", "capsuledone:0", "capsuledone:5", "capsulepin", "capsuleall" };
        var refused = new[] { "capsuledone:6", "capsuledone:-1", "capsuledone:", "capsuledone:05", "capsules", "capsule-unlock", "capsuledone" };
        if (Br("trigger")) refused = refused.Append("capsulepin").ToArray();
        Check($"IsTrigger accepts {string.Join(", ", good)} and refuses {string.Join(", ", refused)}",
            good.All(real.IsTrigger) && good.All(data.IsTrigger) && !refused.Any(real.IsTrigger) && Enumerable.Range(0, 6).All(n => real.IsTrigger("capsuledone:" + n)));
        var closed = new Profile();
        var opened = CapsuleCheck.NewSave(0x6u);
        bool dueBefore = data.OpenDue(opened);
        opened.Seen.Add(Capsules.UnlockScene);
        Check($"the unlock: open only with the Library open and a shipped Playable box; OpenDue until capsule-unlock is seen; the real file is open exactly when a box ships ({real.Boxes.Count(b => b.Ships)} ship)",
            !data.IsOpen(closed) && data.IsOpen(opened) && dueBefore && !data.OpenDue(opened) && real.IsOpen(opened) == real.Boxes.Any(b => b.Ships) && (data.IsOpen(opened) != Br("unlock")));

        // ---- The shelf --------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe shelf, the entry and the free seat:");
        var a1 = CapsuleCheck.NewSave(0xA1u); var a2 = CapsuleCheck.NewSave(0xA1u); var b1 = CapsuleCheck.NewSave(0xB1u);
        var shelfA = CapsulePlay.Shelf(a1, data, box, 0); var shelfA2 = CapsulePlay.Shelf(a1, data, box, 1); var shelfB = CapsulePlay.Shelf(a2, data, box, 0);
        var lapA = CapsulePlay.LapOrder(0xA1u, vault, box, 0);
        var wantShelf = lapA.Take(3).ToList();
        if (Br("shelf")) wantShelf.Reverse();
        Check($"a shelf shows 3 capsules, the first of the save's lap ({string.Join(",", shelfA.Select(l => l.Pool))}); read again it shows the same; the same salt gives the same shelf, "
              + $"another salt another ({string.Join(",", CapsulePlay.Shelf(b1, data, box, 0).Select(l => l.Pool))}); labels carry the entry ({shelfA[0].Entry}, {shelfA2[0].Entry} at level 1) and the note",
            shelfA.Select(l => l.Pool).SequenceEqual(wantShelf) && shelfA2.Select(l => l.Pool).SequenceEqual(wantShelf) && shelfB.Select(l => l.Pool).SequenceEqual(wantShelf)
            && !CapsulePlay.Shelf(b1, data, box, 0).Select(l => l.Pool).SequenceEqual(wantShelf) && shelfA[0].Entry == 700 && shelfA2[0].Entry == 900 && shelfA[0].Note == data.Box(box)!.Note
            && shelfA.All(l => l.Box == box && !l.FreeSeat) && CapsulePlay.Shelf(a1, data, "c2004", 0).Count == 0 && !a1.Capsule.Boxes.ContainsKey("c2004"));
        var starCounts = Enumerable.Range(1, 5).Select(s => usable.Count(x => CapsulePlay.Stars(vault, x) == s)).ToList();
        var weakest = usable.OrderBy(x => x.Elo).First(); var strongest = usable.OrderByDescending(x => x.Elo).First();
        Check($"stars are the pool's Elo quintile in its box: {string.Join("/", starCounts)} pools at 1-5 stars; the weakest 1, the strongest 5",
            starCounts.All(n => n >= 8 && n <= 11) && CapsulePlay.Stars(vault, weakest) == 1 && CapsulePlay.Stars(vault, strongest) == (Br("stars") ? 4 : 5)
            && usable.All(x => usable.All(y => x.Elo >= y.Elo || CapsulePlay.Stars(vault, x) <= CapsulePlay.Stars(vault, y))));
        var entries = Enumerable.Range(0, 5).Select(l => CapsulePlay.Entry(data, l)).ToList();
        Check($"the entry is 700 + 200 x level ({string.Join(", ", entries)})", entries.SequenceEqual(Br("entry") ? new[] { 700, 900, 1100, 1300, 1600 } : new[] { 700, 900, 1100, 1300, 1500 }));

        // Paid, then the free seat either side of its line (1,449 / 1,450 DP).
        var paid = CapsuleCheck.NewSave(0xC1u, dp: 5000);
        var paidShelf = CapsulePlay.Shelf(paid, data, box, 0).Select(l => l.Pool).ToList();
        var run1 = CapsulePlay.Start(paid, data, box, paidShelf[1], 0);
        Check($"a paid seat spends 700 under {Ledger.CapsuleEntry} and the 750 deposit under {Ledger.CapsuleDeposit} ({5000 - paid.Dp} DP; the run holds {run1?.Deposit}), "
              + "the counter goes to 1, the run is the shelf's capsule; the ledger balances",
            run1 != null && paid.Dp == 3550 && paid.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == 700 && paid.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) == 750
            && run1.Deposit == (Br("deposit") ? 0 : 750) && paid.Capsule.Counter == 1 && run1.Counter == 1 && !run1.Free
            && run1.Pool == paidShelf[1] && run1.Seed == Hash.Mix(Hash.Mix(Hash.Mix(0xC1u, Capsules.Salt, CardUnlocks.StableHash(box)), (uint)paidShelf[1], 0u), 0x121u) && Ledger.Net(paid) == paid.Dp - Profile.StartingDp);
        Profile Broke(int dp, uint salt)
        {
            var p = new Profile { LibraryOpen = true };
            p.Collection.Salt = salt;
            p.Spend(Ledger.Mats, p.Dp - dp);
            return p;
        }
        // JAK-153: the free seat's line is Tape 0's seat plus its deposit (700 + 750 = 1,450, read here from R2, not from the game), so
        // every DP either has the free seat or can pay Tape 0: 1,449 is free, 1,450 pays and is left with 0.
        int line = CapsuleCheck.R2FreeBelow;
        Profile At(int dp, uint salt) { var q = Broke(Math.Min(dp, 999), salt); if (dp > 999) q.Earn(Ledger.Debug, dp - 999); return q; }
        var b1449 = At(line - 1, 0xF1u); var b1450 = At(line, 0xF1u);
        var s1449 = CapsulePlay.Shelf(b1449, data, box, 0); var s1450 = CapsulePlay.Shelf(b1450, data, box, 0);
        var free = CapsulePlay.Start(b1449, data, box, s1449[0].Pool, 0);
        var paid1450 = CapsulePlay.Start(b1450, data, box, s1450[0].Pool, 0);
        // Level 1 at 1,449: not free, and its seat with its deposit (900 + 1,250) unpayable: blocked, the message names both.
        var b1449l1 = At(line - 1, 0xF2u); b1449l1.Capsule.LevelOpen = 1;
        CapsulePlay.Shelf(b1449l1, data, box, 1);
        bool level1Free = CapsulePlay.FreeSeat(b1449l1, data, 1);
        var whyL1 = CapsulePlay.Blocked(b1449l1, data, box, b1449l1.Capsule.Boxes[box].Shelf[0], 1) ?? "";
        var level1Start = CapsulePlay.Start(b1449l1, data, box, b1449l1.Capsule.Boxes[box].Shelf[0], 1);
        var held = Broke(500, 0xF3u);
        held.HoldStake(new AnteLive { Held = 0 });
        CapsulePlay.Shelf(held, data, box, 0);
        // No dead zone: at every DP from 0 to 3,000, level 0 is either the free seat (below the line) or payable (at it and above).
        var sweep = At(0, 0xF5u);
        int sweepPool = CapsulePlay.Shelf(sweep, data, box, 0)[0].Pool, dead = 0, wrongSide = 0;
        for (int dp = 0; dp <= 3000; dp++)
        {
            sweep.Dp = dp;   // a probe of the rules only: nothing starts, so the ledger isn't asked to balance here
            bool isFree = CapsulePlay.FreeSeat(sweep, data, 0);
            if (!isFree && CapsulePlay.Blocked(sweep, data, box, sweepPool, 0) != null) dead++;
            if (isFree != (dp < (Br("freeline") ? line - 1 : line))) wrongSide++;
        }
        Check($"the free seat: under {line:N0} DP (Tape 0's seat plus its deposit; CapsulePlay.FreeBelow {CapsulePlay.FreeBelow(data):N0}, the rules {data.Rules.FreeBelow:N0}) it is offered "
              + $"and taken with no Spend and no deposit (at {line - 1:N0}: DP {b1449.Dp}, deposit {free?.Deposit}, counter {b1449.Capsule.Counter}); at {line:N0} it closes and Tape 0 is paid "
              + $"({b1450.Dp} DP left); DP 0-3,000: {dead} with no capsule to play, {wrongSide} on the wrong side of the line; not at level 1 (\"{whyL1}\"), not with an alley stake held",
            s1449[0].FreeSeat && free != null && free.Free && free.Deposit == 0 && b1449.Dp == line - 1 && !b1449.DpSpent.ContainsKey(Ledger.CapsuleEntry)
            && !b1449.DpSpent.ContainsKey(Ledger.CapsuleDeposit) && b1449.Capsule.Counter == 1 && line == 1450
            && CapsulePlay.FreeBelow(data) == line && data.Rules.FreeBelow == line && dead == 0 && wrongSide == 0
            && !s1450[0].FreeSeat && paid1450 != null && !paid1450.Free && paid1450.Deposit == 750 && b1450.Dp == 0
            && !level1Free && level1Start == null && whyL1.Contains("900 DP") && whyL1.Contains("1,250 DP deposit") && b1449l1.Dp == line - 1
            && !CapsulePlay.FreeSeat(held, data, 0) && !CapsulePlay.FreeSeat(b1449, data, 0) && b1449.Dp == (Br("free") ? 0 : line - 1));
        // JAK-153: the free seat pays nothing as rounds land; at the finish it pays the table less the 700 seat (a 5-0 at tape 0: 6,300 - 700).
        {
            var fp = Broke(699, 0xF4u);
            var fs = CapsulePlay.Shelf(fp, data, box, 0);
            var frun = CapsulePlay.Start(fp, data, box, fs[0].Pool, 0);
            var dps = new List<int>();
            if (frun != null)
            {
                CapsuleCheck.QuickDeck(fp, data);
                for (int r = 0; r < 5; r++) { CapsuleCheck.Play(fp, data, 0); dps.Add(fp.Dp); }
            }
            int wantFree = CapsuleCheck.Table(data, 0, "WWWWW", free: true).Total;
            // And a winless one, played out (the table, 650, is under the seat): it pays nothing at all, no capsule line.
            var fp0 = Broke(699, 0xF6u);
            var frun0 = CapsulePlay.Start(fp0, data, box, CapsulePlay.Shelf(fp0, data, box, 0)[0].Pool, 0);
            if (frun0 != null) { CapsuleCheck.QuickDeck(fp0, data); for (int r = 0; r < 5; r++) CapsuleCheck.Play(fp0, data, 1); }
            bool winlessNothing = frun0 != null && frun0.Free && fp0.Capsule.Active == null && fp0.Dp == 699 && !fp0.DpEarned.Keys.Any(k => k.StartsWith("capsule."));
            Check($"a free seat's 5-0 pays nothing as the rounds land (DP after each round {string.Join("/", dps)}) and {wantFree:N0} at the finish (the table's 6,300 less the 700 seat), "
                  + $"all under {Ledger.CapsuleFinish} (round pay {fp.DpEarned.GetValueOrDefault(Ledger.CapsuleRound)}, deposit back {fp.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack)}); "
                  + $"a free 0-5 played out pays nothing ({winlessNothing}: DP {fp0.Dp})",
                frun != null && frun.Free && dps.Count == 5 && dps.Take(4).All(d => d == 699) && dps[4] == 699 + (Br("freepay") ? 0 : wantFree) && wantFree == 5600
                && !fp.DpEarned.ContainsKey(Ledger.CapsuleRound) && !fp.DpEarned.ContainsKey(Ledger.CapsuleDepositBack)
                && fp.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == 5600 && Ledger.Net(fp) == fp.Dp - Profile.StartingDp && winlessNothing);
        }

        // JAK-153 (evidence pass, X4): pay-max binds the free seat too. The shipped pay-max never binds Tape 0, so a fixture cuts it to
        // 2,500: for each record, what CapsulePlay.SittingPay says the table pays must be what the game paid at the finish, free and paid
        // (the paid seat's pay is its capsule earnings less the deposit back), and the cap must bind on the free seat at least once.
        {
            var capData = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
            capData.Rules.PayMax = 2500;
            void PlayRecord(Profile q, string record)
            {
                foreach (var c in record) CapsuleCheck.Play(q, capData, c == 'W' ? 0 : 1, c == 'C' ? DuelEnd.Conceded : DuelEnd.Natural);
            }
            var capRows = new List<string>();
            bool capOk = true, bound = false;
            uint salt = 0xCA90u;
            foreach (var record in new[] { "WWWWW", "WWWWL", "WWWLL", "WWLLL", "WWWWC", "CWWWW", "LLLLL", "CCCCC" })
            {
                var fq = Broke(699, salt++);
                var fr = CapsulePlay.Start(fq, capData, box, CapsulePlay.Shelf(fq, capData, box, 0)[0].Pool, 0);
                if (fr == null || !fr.Free) { capOk = false; capRows.Add($"{record}: no free seat"); continue; }
                CapsuleCheck.QuickDeck(fq, capData);
                PlayRecord(fq, record);
                int freeGot = fq.Dp - 699, freeTable = CapsulePlay.SittingPay(capData, 0, record, true);
                var pq = CapsuleCheck.NewSave(salt++, dp: 5000);
                var pr = CapsulePlay.Start(pq, capData, box, CapsulePlay.Shelf(pq, capData, box, 0)[0].Pool, 0);
                if (pr == null || pr.Free) { capOk = false; capRows.Add($"{record}: no paid seat"); continue; }
                CapsuleCheck.QuickDeck(pq, capData);
                PlayRecord(pq, record);
                int paidGot = pq.DpEarned.Where(k => k.Key.StartsWith("capsule.") && k.Key != Ledger.CapsuleDepositBack).Sum(k => k.Value);
                int paidTable = CapsulePlay.SittingPay(capData, 0, record, false);
                bool binds = CapsulePlay.SittingPay(data, 0, record, true) > freeTable;
                bound |= binds && freeTable > 0;
                bool ok = fq.Capsule.Active == null && pq.Capsule.Active == null && freeGot == freeTable && paidGot == paidTable && paidTable <= 2500
                          && freeTable == Math.Max(0, paidTable - 700) && Ledger.Net(fq) == fq.Dp - Profile.StartingDp && Ledger.Net(pq) == pq.Dp - Profile.StartingDp;
                capOk &= ok;
                capRows.Add($"{record} free {freeGot}/{freeTable} paid {paidGot}/{paidTable}{(binds ? " (capped)" : "")}{(ok ? "" : " MISMATCH")}");
            }
            if (Br("freecap")) capOk = !capOk;
            Check($"pay-max binds the free seat as it binds a paid one (a fixture at pay-max 2,500; the game's finish / SittingPay): {string.Join("; ", capRows)}; the cap bites a free seat that pays ({bound})",
                capOk && bound);
        }

        // Blocked: nothing changes.
        var blockRows = new List<string>();
        bool blockOk = true;
        void Blocked(string what, Action<Profile> setUp, int level = 0, int? pool = null)
        {
            var p = CapsuleCheck.NewSave(0xB10u, dp: 5000);
            var shelf = CapsulePlay.Shelf(p, data, box, 0).Select(l => l.Pool).ToList();
            setUp(p);
            var before = CapsuleCheck.SaveText(p, scratch);
            var why = CapsulePlay.Blocked(p, data, box, pool ?? shelf[0], level);
            var r = CapsulePlay.Start(p, data, box, pool ?? shelf[0], level);
            bool ok = why != null && r == null && CapsuleCheck.SaveText(p, scratch) == before;
            blockOk &= ok;
            blockRows.Add($"{what}: {(ok ? why : "NOT BLOCKED")}");
        }
        Blocked("a level not open", p => { }, level: 1);
        Blocked("a pool not on the shelf", p => { }, pool: usable.Select(x => x.Index).First(i => !p_shelf(i)));
        bool p_shelf(int i) => CapsulePlay.Shelf(CapsuleCheck.NewSave(0xB10u), data, box, 0).Any(l => l.Pool == i);
        Blocked("a road duel live", p => p.Road.LiveDuel = "x");
        Blocked("another duel live", p => p.LiveDuel = new LiveDuel { Kind = LiveDuels.Circuit });
        Blocked("an alley stake held", p => p.HoldStake(new AnteLive { Held = 0 }));
        Blocked("the Library shut", p => p.LibraryOpen = false);
        Blocked("a capsule duel live", p => p.Capsule.Live = "1.1.0");
        // Short of DP can only bite above level 0 (under 1,450 DP, Tape 0's seat plus deposit, level 0 is the free seat).
        Blocked("short of DP at level 1", p => { p.Capsule.LevelOpen = 1; p.Spend(Ledger.Mats, p.Dp - 850); }, level: 1);
        if (Br("blocked")) blockOk = false;
        Check($"Start returns null and the save is unchanged when blocked ({string.Join("; ", blockRows)})", blockOk);
        int dpAfter = paid.Dp;
        var second = CapsulePlay.Start(paid, data, box, paidShelf[0], 0);
        Check($"a second Start while a capsule is active is refused, never a second charge (DP {paid.Dp}, counter {paid.Capsule.Counter})",
            second == null && paid.Dp == dpAfter && paid.Capsule.Counter == (Br("double") ? 2 : 1) && paid.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == 700);

        // ---- Packs, pile, deck --------------------------------------------------------------------------------------
        Console.WriteLine("\nThe packs, the pile and the deck:");
        var pool1 = vault.Pools.First(x => x.Index == run1!.Pool);
        int colCount = paid.Collection.Total, colNext = paid.Collection.NextId;
        var pile = run1!.Pile;
        var pileCards = pile.Codes.SelectMany(c => Enumerable.Repeat(c, pile.Count(c))).OrderBy(c => c).ToList();
        Check($"the pile is the pool's 12 packs as stored ({pileCards.Count} cards), a standalone Collection: Profile.Collection unchanged ({paid.Collection.Total} copies, next id {paid.Collection.NextId})",
            pileCards.SequenceEqual(pool1.Cards.OrderBy(c => c)) && pileCards.Count == 108 && !ReferenceEquals(pile, paid.Collection)
            && paid.Collection.Total == colCount + (Br("pile") ? 1 : 0) && paid.Collection.NextId == colNext);
        var phases = new List<CapsulePhase>();
        for (int i = 0; i < 12; i++) { phases.Add(run1.Phase); CapsulePlay.RevealPack(paid.Capsule); }
        phases.Add(run1.Phase);
        Check($"the packs open one at a time: Open while {run1.Packs.Count} packs are unrevealed, Build after the 12th (opened {run1.Opened})",
            phases.Take(12).All(x => x == CapsulePhase.Open) && phases[12] == (Br("reveal") ? CapsulePhase.Open : CapsulePhase.Build) && run1.Opened == 12);
        var auto = CapsulePlay.AutoBuild(paid.Capsule, cards);
        var sealedDeck = AutoDeck.BuildSealed(run1.Pile, cards).Deck;
        bool SameCards(Deck x, Deck y) => x.Main.OrderBy(c => c).SequenceEqual(y.Main.OrderBy(c => c)) && x.Extra.OrderBy(c => c).SequenceEqual(y.Extra.OrderBy(c => c));
        Check($"Auto-build is AutoDeck.BuildSealed over the pile, the par deck the vault stores for the pool ({auto.Main.Count} Main, {auto.Extra.Count} Extra)",
            SameCards(auto, sealedDeck) && SameCards(auto, pool1.Deck) != Br("autobuild") && CapsulePlay.DeckProblems(paid.Capsule, auto, cards).Count == 0);
        Deck Edit(Action<Deck> change) { var d = auto.Clone(); change(d); return d; }
        uint notInPile = usable.SelectMany(x => x.Cards).First(c => pile.Count(c) == 0 && cards.Get(c) is CardInfo ci && !ci.IsExtraDeckMonster);
        var badDecks = new (string what, Deck deck)[]
        {
            ("39 Main", Edit(d => d.Main.RemoveAt(0))),
            ("61 Main", Edit(d => { while (d.Main.Count < 61) d.Main.Add(pile.Codes.First(c => cards.Get(c) is CardInfo ci && !ci.IsExtraDeckMonster)); })),
            ("a Side card", Edit(d => d.Side.Add(d.Main[0]))),
            ("a card not in the pile", Edit(d => { d.Main.RemoveAt(0); d.Main.Add(notInPile); })),
            ("more copies than pulled", Edit(d => { var key = auto.Main.GroupBy(c => c).First(g => g.Count() >= Math.Min(3, pile.Count(g.Key))).Key; d.Main.Remove(d.Main.First(c => c != key)); d.Main.Add(key); })),
            ("16 Extra", Edit(d => { for (int i = 0; i < 16; i++) d.Extra.Add(d.Main[0]); })),
        };
        if (auto.Main.Count != 40) badDecks[0] = ("a Main short of 40", Edit(d => d.Main.RemoveRange(0, d.Main.Count - 39)));
        var deckRows = badDecks.Select(b => (b.what, n: CapsulePlay.DeckProblems(paid.Capsule, b.deck, cards).Count, set: CapsulePlay.SetDeck(paid.Capsule, b.deck, cards))).ToList();
        Check($"DeckProblems names a bad deck and SetDeck refuses it unchanged ({string.Join(", ", deckRows.Select(r => $"{r.what}: {r.n}"))})",
            deckRows.All(r => r.n > 0 && !r.set) && run1.Deck == null && CapsulePlay.SetDeck(paid.Capsule, auto, cards) != Br("deckrules") && run1.Deck != null);
        CapsulePlay.ToSeat(paid.Capsule);
        var reloaded = CapsuleCheck.Reload(paid, scratch);
        Check($"the deck is saved on the save (capsulerundeck) and comes back after a load, phase {reloaded.Capsule.Active?.Phase}",
            reloaded.Capsule.Active?.Deck is Deck back && SameCards(back, auto) && reloaded.Capsule.Active!.Phase == CapsulePhase.Seat
            && reloaded.Dp == paid.Dp && reloaded.Capsule.Counter == 1 && (Br("roundtrip2") == false));

        // ---- Pairing ----------------------------------------------------------------------------------------------
        Console.WriteLine("\nPairing, the offset, Gus, the toss, levels:");
        var clampText = capsulesText.Replace("rule: offset-start -160", "rule: offset-start 40");
        var clampData = Capsules.Parse(clampText, roster, _ => null);
        var wwl = new CapsuleRun { Results = "WWL" }; var lww = new CapsuleRun { Results = "LWW" };
        int oWWL = CapsulePlay.Offset(wwl, clampData), oLWW = CapsulePlay.Offset(lww, clampData);
        var offs = Enumerable.Range(0, 5).Select(l => CapsulePlay.Offset(new CapsuleRun { Level = l, Results = "WL" }, data)).ToList();
        Check($"the offset replays the results in order, clamped after each step: from 40, WWL gives {oWWL} (60 clamped, then -30), LWW {oLWW}; from -160 WL gives {offs[0]}; "
              + $"the level shift adds {string.Join("/", offs.Select(o => o - offs[0]))}",
            oWWL == 30 && oLWW == (Br("offset") ? 30 : 50) && offs.SequenceEqual(new[] { -170, -120, -120, -120, -70 })
            && CapsulePlay.Offset(new CapsuleRun { Results = "LLLL" }, data) == -220 && CapsulePlay.Offset(new CapsuleRun(), data) == -160);
        // JAK-153 (evidence pass, X5): a C steps the offset as an L does (LossStep), never as a W. By the rule alone, and through the game:
        // after a round won, lost or conceded, the sitting's offset and the next seat's centre are the start plus that step.
        {
            int o0 = CapsulePlay.Offset(new CapsuleRun(), data), win = data.Rules.WinStep, loss = data.Rules.LossStep;
            double lo0 = vault.MinElo + data.Rules.ClampMargin, hi0 = vault.MaxElo - data.Rules.ClampMargin;
            var unit = new[] { ("W", o0 + win), ("L", o0 + loss), ("C", o0 + loss), ("WC", o0 + win + loss), ("CW", o0 + loss + win), ("CC", o0 + 2 * loss), ("WCL", o0 + win + 2 * loss) };
            var unitRows = unit.Select(u => (u.Item1, got: CapsulePlay.Offset(new CapsuleRun { Results = u.Item1 }, data), want: u.Item2)).ToList();
            var gameRows = new List<string>();
            bool gameOk = true;
            uint salt = 0xC0F5u;
            foreach (var (letter, winner, end, step) in new[] { ('W', 0, DuelEnd.Natural, win), ('L', 1, DuelEnd.Natural, loss), ('C', 1, DuelEnd.Conceded, loss), ('C', 1, DuelEnd.Left, loss) })
            {
                var q = CapsuleCheck.NewSave(salt++, dp: 5000);
                var run = CapsulePlay.Start(q, data, box, CapsulePlay.Shelf(q, data, box, 0)[0].Pool, 0);
                if (run == null) { gameOk = false; gameRows.Add($"{letter}: no seat"); continue; }
                CapsuleCheck.QuickDeck(q, data);
                CapsuleCheck.Play(q, data, winner, end);
                var a = q.Capsule.Active;
                int got = a == null ? int.MinValue : CapsulePlay.Offset(a, data);
                double centre = a == null ? double.NaN : CapsulePlay.Centre(a, data, vault), wantCentre = a == null ? double.NaN : Math.Max(lo0, Math.Min(hi0, a.Par + o0 + step));
                bool ok = a != null && a.Results == letter.ToString() && got == o0 + step && Math.Abs(centre - wantCentre) < 1e-9;
                gameOk &= ok;
                gameRows.Add($"{letter} ({end}): results \"{a?.Results}\", offset {got}, centre {centre:F0} (want {o0 + step}, {wantCentre:F0}){(ok ? "" : " MISMATCH")}");
            }
            bool unitOk = unitRows.All(u => u.got == u.want);
            if (Br("coffset")) unitOk = !unitOk;
            Check($"a concession steps the offset as a loss ({loss:+#;-#}), a win by {win:+#;-#}: {string.Join(", ", unitRows.Select(u => $"{u.Item1} {u.got} (want {u.want})"))}; "
                  + $"through the game, the next seat after one round: {string.Join("; ", gameRows)}", unitOk && gameOk);
        }
        double lo = vault.MinElo + 60, hi = vault.MaxElo - 60;
        var topRun = new CapsuleRun { Par = vault.MaxElo, Results = "WWWW" }; var lowRun = new CapsuleRun { Par = vault.MinElo };
        Check($"the centre is par + offset, clamped to the vault's {vault.MinElo:F0}+60 .. {vault.MaxElo:F0}-60 ({CapsulePlay.Centre(topRun, data, vault):F0}, {CapsulePlay.Centre(lowRun, data, vault):F0})",
            Math.Abs(CapsulePlay.Centre(topRun, data, vault) - Math.Min(hi, vault.MaxElo - 80)) < 1e-9 && Math.Abs(CapsulePlay.Centre(lowRun, data, vault) - (Br("clamp") ? lowRun.Par - 160 : lo)) < 1e-9);

        // Pairing over whole capsules: every seat within the narrowest window holding 3 fit pools, least recently met, never yours,
        // never met this capsule, never Gus's before round 5.
        int seatsChecked = 0, seatsOk = 0;
        var pairBad = new List<string>();
        // JAK-120: the seat Next hands the duel, at every level and Gus's round too, plays at full strength (owner rule).
        int strongSeats = 0;
        var weakSeats = new List<string>();
        var levelsSeen = new HashSet<int>();
        // JAK-120: a sitting is always five rounds: still on after rounds 1-4 whatever the results, over after round 5.
        int fiveOk = 0;
        var fiveBad = new List<string>();
        for (int k = 0; k < 24; k++)
        {
            var p = CapsuleCheck.NewSave(Hash.Mix(0x9A1Bu, (uint)k), dp: 50000);
            p.Capsule.LevelOpen = 4;
            int level = k % 5;
            var shelf = CapsulePlay.Shelf(p, data, box, level).Select(l => l.Pool).ToList();
            // A met-history: half the pools met in earlier capsules (counters 1..9).
            foreach (var x in usable.Where(x => Hash.Mix((uint)k, (uint)x.Index) % 2 == 0)) p.Capsule.Boxes[box].Met[x.Index] = 1 + (int)(Hash.Mix((uint)x.Index, (uint)k) % 9);
            p.Capsule.Counter = 10;
            var run = CapsulePlay.Start(p, data, box, shelf[k % 3], level)!;
            CapsuleCheck.QuickDeck(p, data);
            for (int r = 0; r < 5; r++)
            {
                var seat = CapsulePlay.Next(p.Capsule, data, roster);
                seatsChecked++;
                bool gusRound = data.Level(level)!.Gus && r == 4;
                bool fit(VaultPool x) => x.Index != run.Pool && !run.SeatsMet.Contains(x.Index) && x.Index != run.GusPool;
                double centre = CapsulePlay.Centre(run, data, vault);
                int w = 0;
                while (w < 20 && usable.Count(x => fit(x) && Math.Abs(x.Elo - centre) <= 60 + 20 * w) < 3) w++;
                var window = usable.Where(x => fit(x) && Math.Abs(x.Elo - centre) <= 60 + 20 * w).ToList();
                int Met(VaultPool x) => run.MetAtStart.TryGetValue(x.Index, out var m) ? m : 0;
                bool ok = gusRound ? seat.IsGus && seat.Pool == run.GusPool && seat.Opponent.Id == "old-gus"
                                   : !seat.IsGus && window.Any(x => x.Index == seat.Pool) && Met(usable.First(x => x.Index == seat.Pool)) == window.Min(Met) && seat.Pool != run.GusPool;
                if (Br("pairing") && r == 2) ok = ok && Met(usable.First(x => x.Index == seat.Pool)) > window.Min(Met);
                if (ok) seatsOk++; else if (pairBad.Count < 3) pairBad.Add($"save {k} round {r + 1}: pool {seat.Pool}");
                var cpu = seat.Opponent;
                bool strong = cpu.Skill == Capsules.Skill && cpu.Aggression == 0.5 && cpu.Caution == 0.5 && cpu.Patience == 0.5 && cpu.Spending == 0.5;
                if (Br("fullstrength") && level == 0) strong = strong && cpu.Skill < Capsules.Skill;
                if (strong) strongSeats++; else if (weakSeats.Count < 3) weakSeats.Add($"level {level} round {r + 1} {cpu.Id}: skill {cpu.Skill}, knobs {cpu.Aggression}/{cpu.Caution}/{cpu.Patience}/{cpu.Spending}");
                levelsSeen.Add(level);
                // Every result pattern the hash gives, all-loss and all-win included (k = 0 plays 0-5 or 5-0 by the hash).
                CapsuleCheck.Play(p, data, k < 2 ? k : (int)(Hash.Mix((uint)k, (uint)r, 3u) & 1));
                bool on = p.Capsule.Active != null;
                bool want = r < 4;
                if (Br("fiverounds") && r == 3) want = false;
                if (on == want) fiveOk++; else if (fiveBad.Count < 3) fiveBad.Add($"save {k} after round {r + 1}: sitting {(on ? "still on" : "over")}");
            }
        }
        Check($"every seat Next hands the duel plays at full strength: Skill {Capsules.Skill} and Aggression/Caution/Patience/Spending 0.5 "
              + $"({strongSeats} of {seatsChecked} seats, levels {string.Join(",", levelsSeen.OrderBy(x => x))}, Gus's round included){(weakSeats.Count > 0 ? ": " + string.Join("; ", weakSeats) : "")}",
            strongSeats == seatsChecked && seatsChecked == 120 && levelsSeen.SetEquals(new[] { 0, 1, 2, 3, 4 }));
        Check($"a sitting is always five rounds: on after rounds 1-4 and over after round 5, all-loss and all-win included "
              + $"({fiveOk} of {seatsChecked} rounds){(fiveBad.Count > 0 ? ": " + string.Join("; ", fiveBad) : "")}",
            fiveOk == seatsChecked && seatsChecked == 120);
        Check($"pairing: every seat sits inside the narrowest window around the round's centre holding 3 fit pools, is the least recently met of them, never your pool, "
              + $"a seat met this capsule or Gus's deck before round 5 ({seatsOk} of {seatsChecked} seats over 24 capsules at levels 0-4){(pairBad.Count > 0 ? ": " + string.Join("; ", pairBad) : "")}",
            seatsOk == seatsChecked && seatsChecked == 120);

        // Next recomputed after a save and load, and a draw keeps the seat.
        var rs = CapsuleCheck.NewSave(0x5EA7u, dp: 5000);
        var rsRun = CapsulePlay.Start(rs, data, box, CapsulePlay.Shelf(rs, data, box, 0)[0].Pool, 0)!;
        CapsuleCheck.QuickDeck(rs, data);
        CapsuleCheck.Play(rs, data, 0);
        var seatBefore = CapsulePlay.Next(rs.Capsule, data, roster);
        var rsBack = CapsuleCheck.Reload(rs, scratch);
        var seatAfter = CapsulePlay.Next(rsBack.Capsule, data, roster);
        var drawRes = CapsuleCheck.Play(rsBack, data, 2);
        var seatDraw = CapsulePlay.Next(rsBack.Capsule, data, roster);
        Check($"Next is recomputed from the save: round 2's seat is pool {seatBefore.Pool} ({seatBefore.Opponent.Id}) before and after a save and load; after a draw it is still {seatDraw.Pool}",
            seatAfter.Pool == seatBefore.Pool && seatAfter.Opponent.Id == seatBefore.Opponent.Id && seatAfter.Round == 2 && Math.Abs(seatAfter.Chance - seatBefore.Chance) < 1e-12
            && (seatDraw.Pool == seatBefore.Pool) != Br("reload") && seatDraw.Round == 2 && drawRes.Draw);

        // JAK-120: the same on a box with met-history: two capsules finished, then a third reloaded before every round sits the
        // same five seats as a copy never reloaded (the met-history the sitting started from is on the save, capsulerunmet).
        {
            int same = 0, rounds = 0, withHistory = 0;
            var metBad = new List<string>();
            for (int k = 0; k < 60; k++)
            {
                var p = CapsuleCheck.NewSave(Hash.Mix(0x3D0Bu, (uint)k), dp: 50000);
                for (int c = 0; c < 2; c++)
                {
                    var shelf = CapsulePlay.Shelf(p, data, box, 0);
                    CapsulePlay.Start(p, data, box, shelf[(k + c) % shelf.Count].Pool, 0);
                    CapsuleCheck.QuickDeck(p, data);
                    for (int r = 0; r < 5; r++) CapsuleCheck.Play(p, data, (int)(Hash.Mix((uint)k, (uint)c, (uint)r) & 1));
                }
                var thirdShelf = CapsulePlay.Shelf(p, data, box, 0);
                var run3 = thirdShelf.Count == 0 ? null : CapsulePlay.Start(p, data, box, thirdShelf[k % thirdShelf.Count].Pool, 0);
                if (run3 == null) { if (metBad.Count < 3) metBad.Add($"save {k}: no third capsule"); continue; }
                if (run3.MetAtStart.Count > 0) withHistory++;
                CapsuleCheck.QuickDeck(p, data);
                var q = CapsuleCheck.Reload(p, scratch);
                for (int r = 0; r < 5; r++)
                {
                    int winner = (int)(Hash.Mix((uint)k, 7u, (uint)r) & 1);
                    var kept = CapsulePlay.Next(p.Capsule, data, roster);
                    q = CapsuleCheck.Reload(q, scratch);
                    var afterLoad = CapsulePlay.Next(q.Capsule, data, roster);
                    rounds++;
                    if (afterLoad.Pool == kept.Pool && afterLoad.Opponent.Id == kept.Opponent.Id && afterLoad.IsGus == kept.IsGus) same++;
                    else if (metBad.Count < 3) metBad.Add($"save {k} round {r + 1}: pool {kept.Pool} ({kept.Opponent.Id}) kept, {afterLoad.Pool} ({afterLoad.Opponent.Id}) reloaded");
                    CapsuleCheck.Play(p, data, winner);
                    CapsuleCheck.Play(q, data, winner);
                }
            }
            Check($"a third capsule of a box with met-history, reloaded before every round, sits the same seats as a copy never reloaded "
                  + $"({same} of {rounds} rounds, {withHistory} of 60 sittings started with a met-history){(metBad.Count > 0 ? ": " + string.Join("; ", metBad) : "")}",
                (same == rounds) != Br("reloadmet") && rounds == 300 && withHistory == 60);
        }

        // Gus.
        var gusRows = new List<string>();
        bool gusOk = true;
        foreach (var level in new[] { 0, 2, 3, 4 })
        {
            var p = CapsuleCheck.NewSave(Hash.Mix(0x6050u, (uint)level), dp: 50000);
            p.Capsule.LevelOpen = 4;
            var run = CapsulePlay.Start(p, data, box, CapsulePlay.Shelf(p, data, box, level)[1].Pool, level)!;
            var me = vault.Pools.First(x => x.Index == run.Pool);
            var you = new RatedDeck { Elo = run.Par, FirstPct = me.FirstPct, SecondPct = me.SecondPct, Turns = me.Turns };
            var toss = data.Level(level)!.Toss;
            var others = usable.Where(x => x.Index != run.Pool).ToList();
            var fair = others.Where(x => TossCall.P(you, x.AsRated, toss, vault.SecondEdge) >= 0.30).OrderByDescending(x => x.Elo).ThenBy(x => x.Index).FirstOrDefault();
            int? want = data.Level(level)!.Gus ? (fair ?? others.OrderBy(x => x.Elo).First()).Index : (int?)null;
            if (Br("gus") && want != null) want = others.OrderBy(x => x.Elo).First().Index == want ? others.OrderByDescending(x => x.Elo).First().Index : others.OrderBy(x => x.Elo).First().Index;
            CapsuleCheck.QuickDeck(p, data);
            var seen = new List<(int pool, bool gus, string who)>();
            for (int r = 0; r < 5; r++) { var s = CapsulePlay.Next(p.Capsule, data, roster); seen.Add((s.Pool, s.IsGus, s.Opponent.Id)); CapsuleCheck.Play(p, data, 0); }
            bool ok = run.GusPool == want && (want == null
                ? seen.All(x => !x.gus && x.who != "old-gus")
                : seen.Take(4).All(x => x.pool != want && !x.gus && x.who != "old-gus") && seen[4].gus && seen[4].pool == want && seen[4].who == "old-gus");
            gusOk &= ok;
            gusRows.Add($"level {level}: gus {(run.GusPool?.ToString() ?? "-")}, round 5 {seen[4].pool} {seen[4].who}");
        }
        Check($"Gus sits round 5 at levels with gus yes, with the highest-rated deck leaving p >= 0.30 against par (else the weakest), fixed at Start and kept out of rounds 1-4 "
              + $"({string.Join("; ", gusRows)})", gusOk);

        var tossRows = new List<string>();
        bool tossOk = true;
        foreach (var level in new[] { 0, 1, 2, 3 })
        {
            var p = CapsuleCheck.NewSave(Hash.Mix(0x7055u, (uint)level), dp: 50000);
            p.Capsule.LevelOpen = 4;
            var run = CapsulePlay.Start(p, data, box, CapsulePlay.Shelf(p, data, box, level)[0].Pool, level)!;
            CapsuleCheck.QuickDeck(p, data);
            var seat = CapsulePlay.Next(p.Capsule, data, roster);
            var me = vault.Pools.First(x => x.Index == run.Pool);
            var you = new RatedDeck { Elo = run.Par, FirstPct = me.FirstPct, SecondPct = me.SecondPct, Turns = me.Turns };
            var sp = vault.Pools.First(x => x.Index == seat.Pool);
            int? want = data.Level(level)!.Toss == TossMode.Cpu ? (TossCall.CpuWantsPlayerFirst(you, sp.AsRated, vault.SecondEdge) ? 0 : 1) : (int?)null;
            if (Br("toss") && level == 2) want = want == 0 ? 1 : 0;
            var got = CapsulePlay.FirstPlayer(p.Capsule, data);
            tossOk &= got == want && Math.Abs(seat.Chance - TossCall.P(you, sp.AsRated, data.Level(level)!.Toss, vault.SecondEdge)) < 1e-12;
            tossRows.Add($"level {level}: {(got?.ToString() ?? "coin")}");
        }
        Check($"the toss: a coin (null) at toss random, the seat's call (TossCall.CpuWantsPlayerFirst on both decks' splits) at toss cpu; the seat's chance under the level's toss "
              + $"({string.Join(", ", tossRows)})", tossOk);

        var knobBad = new List<string>();
        foreach (var c in roster)
        {
            var o = CapsulePlay.Opponent(c, c.Id);
            bool ok = o.Skill == 1.0 && o.Aggression == 0.5 && o.Caution == 0.5 && o.Patience == 0.5 && o.Spending == (Br("knobs") ? 0.6 : 0.5)
                      && o.Id == c.Id && o.Name == c.Name && ReferenceEquals(o.Lines, c.Lines) && !ReferenceEquals(o, c);
            if (!ok && knobBad.Count < 3) knobBad.Add(c.Id);
        }
        var orphan = CapsulePlay.Opponent(null, "ghost");
        int changedKnobs = roster.Count(c => c.Aggression != 0.5 || c.Caution != 0.5 || c.Patience != 0.5 || c.Spending != 0.5 || c.Skill != 1.0);
        Check($"every roster character ({roster.Count}, {changedKnobs} with their own knobs or skill) sits as a Copy() at Skill 1.0 with Aggression/Caution/Patience/Spending 0.5, "
              + $"name and lines kept, the profile untouched{(knobBad.Count > 0 ? ": " + string.Join(",", knobBad) : "")}",
            knobBad.Count == 0 && orphan.Id == "ghost" && orphan.Skill == 1.0 && changedKnobs > 0 && roster.Any(c => c.Spending != 0.5 || c.Aggression != 0.5));

        int charOk = 0;
        for (int k = 0; k < 50; k++)
        {
            var p = CapsuleCheck.NewSave(Hash.Mix(0xCAAu, (uint)k), dp: 5000);
            var run = CapsulePlay.Start(p, data, box, CapsulePlay.Shelf(p, data, box, 0)[0].Pool, 0)!;
            var five = CapsulePlay.Characters(run, data);
            CapsuleCheck.QuickDeck(p, data);
            var ids = new List<string>();
            for (int r = 0; r < 5; r++) { ids.Add(CapsulePlay.Next(p.Capsule, data, roster).Opponent.Id); CapsuleCheck.Play(p, data, 1); }
            if (five.Count == 5 && five.Distinct().Count() == (Br("characters") ? 4 : 5) && five.All(data.Seats.Contains) && ids.SequenceEqual(five)) charOk++;
        }
        Check($"the five characters come from seats: with no repeat and sit in that order ({charOk} of 50 capsules)", charOk == 50);

        // Levels.
        var lvlSave = CapsuleCheck.NewSave(0x1E7u, dp: 100000);
        var lvlRows = new List<string>();
        int Sit(int level, string results)
        {
            CapsulePlay.Start(lvlSave, data, box, CapsulePlay.Shelf(lvlSave, data, box, level)[0].Pool, level);
            CapsuleCheck.QuickDeck(lvlSave, data);
            foreach (var c in results) CapsuleCheck.Play(lvlSave, data, c == 'W' ? 0 : 1);
            lvlRows.Add($"{level}:{results} -> {lvlSave.Capsule.LevelOpen}");
            return lvlSave.Capsule.LevelOpen;
        }
        var opens = new List<int> { Sit(0, "WWWLL"), Sit(0, "WLWWW"), Sit(1, "WWWWL"), Sit(0, "WWWWW"), Sit(2, "LLLLL"), Sit(2, "WWWWW"), Sit(3, "WWWWW"), Sit(4, "WWWWW") };
        Check($"levels open on {data.Rules.OpenAt}+ wins at the level just played, never fall, never pass 4 ({string.Join(", ", lvlRows)})",
            opens.SequenceEqual(Br("levels") ? new[] { 1, 1, 2, 2, 2, 3, 4, 4 } : new[] { 0, 1, 2, 2, 2, 3, 4, 4 }));

        // ---- Results -----------------------------------------------------------------------------------------------
        Console.WriteLine("\nResults, draws, live duels, forfeits, the Log:");
        var rec = CapsuleCheck.NewSave(0x4ECu, dp: 5000);
        CapsulePlay.Start(rec, data, box, CapsulePlay.Shelf(rec, data, box, 0)[0].Pool, 0);
        CapsuleCheck.QuickDeck(rec, data);
        var recBefore = CapsuleCheck.SaveText(rec, scratch);
        var unmarked = CapsulePlay.RecordDuel(rec, data, 0, DuelEnd.Natural);
        bool unchanged = CapsuleCheck.SaveText(rec, scratch) == recBefore;
        CapsulePlay.BeginDuel(rec.Capsule, data);
        string token = rec.Capsule.Live ?? "";
        var once = CapsulePlay.RecordDuel(rec, data, 0, DuelEnd.Natural);
        var twice = CapsulePlay.RecordDuel(rec, data, 0, DuelEnd.Natural);
        Check($"a result lands only for a duel BeginDuel marked (token {token}), once: unmarked Recorded {unmarked.Recorded}, then {once.Recorded} ({once.Wins}-{once.Losses}), "
              + $"again {twice.Recorded}; nothing changes when it doesn't land",
            !unmarked.Recorded && unchanged && token == $"{rec.Capsule.Counter}.1.0" && once.Recorded && once.Won && once.Wins == 1 && once.Round == 2
            && !twice.Recorded && rec.Capsule.Active!.Results == (Br("record") ? "WW" : "W") && rec.Capsule.Live == null);
        CapsulePlay.BeginDuel(rec.Capsule, data);
        var seatR2 = CapsulePlay.Next(rec.Capsule, data, roster).Pool;
        var draw = CapsulePlay.RecordDuel(rec, data, 2, DuelEnd.Natural);
        bool liveCleared = rec.Capsule.Live == null;
        CapsulePlay.BeginDuel(rec.Capsule, data);
        string token2 = rec.Capsule.Live ?? "";
        Check($"a draw replays the round against the same seat: Replays {rec.Capsule.Active!.Replays}, Live cleared, round {draw.Round}, a new token {token2}, no letter added",
            draw.Recorded && draw.Draw && !draw.Won && liveCleared && rec.Capsule.Active.Replays == 1 && draw.Round == 2 && rec.Capsule.Active.Results == "W"
            && CapsulePlay.Next(rec.Capsule, data, roster).Pool == seatR2 && token2 == $"{rec.Capsule.Counter}.2.1" && token2 != token && !Br("draw"));
        // Left live: save, load, settle; a second settle finds nothing; the next duel is round 3.
        var left = CapsuleCheck.Reload(rec, scratch);
        var settled = CapsulePlay.SettleLive(left, data);
        var settled2 = CapsulePlay.SettleLive(left, data);
        var leftBack = CapsuleCheck.Reload(left, scratch);
        var settled3 = CapsulePlay.SettleLive(leftBack, data);
        CapsulePlay.BeginDuel(leftBack.Capsule, data);
        Check($"a duel left live is a loss exactly once, as left (a C, unpaid: round pay {settled?.RoundPay}, played {settled?.Played}): settled after a load ({settled?.Wins}-{settled?.Losses}), "
              + $"a second settle and a settle after another load find nothing; the C round-trips through the save (\"{leftBack.Capsule.Active?.Results}\"); "
              + $"started again, it is round {leftBack.Capsule.Active?.Round} (token {leftBack.Capsule.Live})",
            settled != null && settled.Recorded && !settled.Won && settled.Losses == (Br("settle") ? 0 : 1) && settled2 == null && settled3 == null
            && !settled.Played && settled.RoundPay == 0 && left.Dp == rec.Dp
            && leftBack.Capsule.Active?.Results == (Br("cletter") ? "WL" : "WC") && leftBack.Capsule.Live == $"{leftBack.Capsule.Counter}.3.0" && leftBack.Dp == rec.Dp);
        // LiveDuels.CapsuleBlocked and its six call sites beside RoadBlocked: each start succeeds with no capsule duel live and is
        // refused, with the capsule's words where it gives words, with one (the Road's pattern, RoadTest's mirror rows).
        {
            const string live = "1.1.0";
            string words = "A capsule duel is still live.";
            var wenv = new WeekendTest.Env(root);
            var lib = wenv.Library;
            var rows = new List<string>();
            bool all = true;
            void Site(string where, bool gFree, bool refused, string got)
            {
                bool ok = gFree && refused;
                if (Br("guard") && where.StartsWith("WeekendCup.StartYours")) ok = false;
                all &= ok;
                rows.Add($"{where}: {(gFree ? "free" : "NOT FREE")} / {(refused ? got : "NOT REFUSED (" + got + ")")}");
            }
            Profile LocalsSave(uint salt)
            {
                var q = CapsuleCheck.NewSave(salt, dp: 50000);
                for (int m = 0; m < lib.Cups[0].Matches.Count; m++) q.LibraryWins[lib.Key(0, m)] = 1;
                return q;
            }
            // Ante.cs (Ante.Blocked, through Hold): an alley stake.
            {
                var setup = AlleyTest.Load(cards, root, env.Printings, roster, lib);
                Profile Alley() { var q = AlleyTest.Opened(env.Starter, cards, env.Printings, lib, 0x6A2D1); q.Earn(Ledger.Debug, 20000); return q; }
                int table = setup.Data.IndexOf("dumpster-row");
                var q1 = Alley();
                var o1 = BackAlley.Lineup(q1, setup.Data, table, setup.Ctx).First(x => x.Seat == BackAlley.NextSeat(q1, setup.Data, table));
                var heldFree = Ante.Hold(q1, setup.Data, table, o1, null, _ => 0, setup.Ctx);
                if (heldFree != null) Ante.SettleAbandoned(q1, setup.Ctx);
                var q2 = Alley(); q2.Capsule.Live = live;
                var o2 = BackAlley.Lineup(q2, setup.Data, table, setup.Ctx).First(x => x.Seat == BackAlley.NextSeat(q2, setup.Data, table));
                var heldLive = Ante.Hold(q2, setup.Data, table, o2, null, _ => 0, setup.Ctx);
                var why = Ante.Blocked(q2, BackAlley.TierOf(setup.Data, table), null, null, _ => 0, setup.Ctx);
                Site("Ante.Blocked (an alley stake)", heldFree != null, heldLive == null && why == words, why ?? "null");
            }
            // Brackets.cs: the Locals entry and its StartYours.
            {
                var q1 = LocalsSave(0x6A2D2); var q2 = LocalsSave(0x6A2D2); q2.Capsule.Live = live;
                var gFree = Brackets.EnterBlocked(q1, lib, 0); var why = Brackets.EnterBlocked(q2, lib, 0);
                Site("Brackets.EnterBlocked (Locals)", gFree == null, why == words, why ?? "null");
                var gb1 = Brackets.EnterLocals(LocalsSave(0x6A2D3) is var e1 ? e1 : null!, lib, 0, wenv.Ratings);
                var e2 = LocalsSave(0x6A2D3);
                var gb2 = Brackets.EnterLocals(e2, lib, 0, wenv.Ratings);
                uint startFree = gb1 == null ? 0 : Brackets.StartYours(e1, gb1);
                e2.Capsule.Live = live;
                uint startLive = gb2 == null ? 1 : Brackets.StartYours(e2, gb2);
                Site("Brackets.StartYours (a bracket game)", startFree != 0, startLive == 0 && gb2 != null && gb2.LiveMatch < 0, $"marks {startLive}");
            }
            // Brackets.cs: an alley bracket's entry (the Brawl, else the Invitational on ready data).
            {
                var setup = AlleyTest.Load(cards, root, env.Printings, roster, lib);
                string kind = Brackets.BrawlKind;
                Func<Profile> Open = () => AlleyTest.NoLimitsOpen(env.Starter, cards, env.Printings, lib, 0x6A2D4);
                var gFree = Brackets.EnterBlocked(Open(), setup.Data, kind);
                if (gFree != null)
                {
                    setup = AlleyTest.ReadyInvitational(setup, cards);
                    kind = Brackets.InvitationalKind;
                    Open = () => AlleyTest.ClearNoLimits(AlleyTest.NoLimitsOpen(env.Starter, cards, env.Printings, lib, 0x6A2D4));
                    gFree = Brackets.EnterBlocked(Open(), setup.Data, kind);
                }
                var q2 = Open(); q2.Capsule.Live = live;
                var why = Brackets.EnterBlocked(q2, setup.Data, kind);
                Site($"Brackets.EnterBlocked (alley {kind})", gFree == null, why == words, why ?? "null");
            }
            // WeekendCup.cs: the cup's entry and its StartYours.
            {
                var div = wenv.Div("advanced");
                var gr1 = new WeekendTest.Rig(wenv, wenv.Save(salt: 0x6A2D5));
                var gr2 = new WeekendTest.Rig(wenv, wenv.Save(salt: 0x6A2D5));
                gr2.P.Capsule.Live = live;
                var gFree = gr1.Cup.EnterBlocked(gr1.P, gr1.Cal, div, "my deck"); var why = gr2.Cup.EnterBlocked(gr2.P, gr2.Cal, div, "my deck");
                Site("WeekendCup.EnterBlocked", gFree == null, why == words, why ?? "null");
                var s1 = new WeekendTest.Rig(wenv, wenv.Save(salt: 0x6A2D6)); var s2 = new WeekendTest.Rig(wenv, wenv.Save(salt: 0x6A2D6));
                bool entered = s1.Enter("advanced") != null && s2.Enter("advanced") != null;
                uint seedFree = entered ? s1.Cup.StartYours(s1.P) : 0;
                s2.P.Capsule.Live = live;
                uint seedLive = entered ? s2.Cup.StartYours(s2.P) : 1;
                Site("WeekendCup.StartYours", seedFree != 0, seedLive == 0 && entered, $"seed {seedLive}");
            }
            var plainGuard = CapsuleCheck.NewSave(0x6A2D7);
            string? helperFree = LiveDuels.CapsuleBlocked(plainGuard);
            plainGuard.Capsule.Live = live;
            Check($"LiveDuels.CapsuleBlocked (\"{LiveDuels.CapsuleBlocked(plainGuard)}\", null with nothing live) at all six call sites, each free without a capsule duel live and refused with one: "
                  + string.Join("; ", rows), all && rows.Count == 6 && helperFree == null && LiveDuels.CapsuleBlocked(plainGuard) == words);
        }

        // Forfeit.
        var ff = CapsuleCheck.NewSave(0xFFu, dp: 5000);
        var ffShelf = CapsulePlay.Shelf(ff, data, box, 0).Select(l => l.Pool).ToList();
        var ffRun = CapsulePlay.Start(ff, data, box, ffShelf[2], 0)!;
        CapsuleCheck.QuickDeck(ff, data);
        CapsuleCheck.Play(ff, data, 0); CapsuleCheck.Play(ff, data, 1);
        var metSeats = ffRun.SeatsMet.ToList();
        int ffDp = ff.Dp;
        CapsulePlay.Forfeit(ff, data);
        var ffBox = ff.Capsule.Boxes[box];
        Check($"a forfeit ends the sitting with no refund ({ff.Dp} DP: the seat and the 750 deposit lost, the round pay landed kept, {ff.DpEarned.GetValueOrDefault(Ledger.CapsuleRound)} = 600 + 50; "
              + $"no finish, no deposit back), no Log, no level, the same capsule on the shelf, the seats met ({string.Join(",", metSeats)}) in the box's history",
            ff.Capsule.Active == null && ff.Dp == ffDp && ff.Dp == (Br("forfeitpay") ? 5000 - 1450 + 650 + 750 : 5000 - 1450 + 650) && ffBox.Played == 0 && ffBox.BestWins == -1 && ff.Capsule.Finished == 0 && ff.Capsule.LevelOpen == 0
            && ffBox.Shelf.SequenceEqual(ffShelf) && metSeats.Count == 2 && metSeats.All(m => ffBox.Met.TryGetValue(m, out var c) && c == ffRun.Counter) != Br("forfeit")
            && ff.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) == 650 && ff.DpEarned.Keys.Count(k => k.StartsWith("capsule")) == 1);

        // Finishing: the Log, the pin, the events.
        var fin = CapsuleCheck.NewSave(0xF15u, dp: 50000);
        var finShelf = CapsulePlay.Shelf(fin, data, box, 0).Select(l => l.Pool).ToList();
        CapsulePlay.Start(fin, data, box, finShelf[0], 0); CapsuleCheck.QuickDeck(fin, data);
        var deck1 = fin.Capsule.Active!.Deck!.Clone();
        CapsuleDuelResult last = new CapsuleDuelResult();
        for (int r = 0; r < 5; r++) last = CapsuleCheck.Play(fin, data, 0);
        var finBox = fin.Capsule.Boxes[box];
        var firstEvents = last.Events.ToList();
        bool pinned1 = fin.Capsule.Pins.Count == 1 && fin.Capsule.Pins[0].Level == 0 && SameCards(fin.Capsule.Pins[0].List, deck1) && fin.Capsule.Pins[0].Counter == 1;
        CapsulePlay.Start(fin, data, box, finBox.Shelf[0], 0); CapsuleCheck.QuickDeck(fin, data);
        var deck2 = fin.Capsule.Active!.Deck!.Clone();
        for (int r = 0; r < 5; r++) last = CapsuleCheck.Play(fin, data, 0);
        bool pinReplaced = fin.Capsule.Pins.Count == 1 && fin.Capsule.Pins[0].Counter == 2 && SameCards(fin.Capsule.Pins[0].List, deck2);
        CapsulePlay.Start(fin, data, box, finBox.Shelf[0], 0); CapsuleCheck.QuickDeck(fin, data);
        foreach (var c in "WLWLL") last = CapsuleCheck.Play(fin, data, c == 'W' ? 0 : 1);
        var logLine = CapsuleCheck.SaveText(fin, scratch).Split('\n').FirstOrDefault(l => l.StartsWith("capsulelog ")) ?? "";
        Check($"finishing round 5: Finished {fin.Capsule.Finished}, the Log ({logLine}), a 5-0 pins its list (replaced by the next 5-0 at that box and level), events "
              + $"{string.Join(" ", firstEvents)} then {string.Join(" ", last.Events)}",
            last.Over && fin.Capsule.Active == null && fin.Capsule.Finished == 3 && pinned1 && pinReplaced
            && firstEvents.SequenceEqual(Br("finish") ? new[] { "capsuledone:5" } : new[] { "capsuledone:5", Capsules.PinEvent, Capsules.AllEvent })
            && last.Events.SequenceEqual(new[] { "capsuledone:2" }) && logLine == $"capsulelog {box} wins=5 level=0 played=3 best5=0" && last.Wins == 2 && last.Losses == 3);

        // A framed list hangs for good (U3 review, owner decision pending: the frame keeps the list it was frBought for): a later 5-0 at the
        // framed box and level still counts as a pin (its events, its records) but leaves the framed list up; an old save's pin and frame load as they were.
        {
            var fr = CapsuleCheck.NewSave(0xF16u, dp: 50000);
            var frShelf = CapsulePlay.Shelf(fr, data, box, 0).Select(l => l.Pool).ToList();
            CapsulePlay.Start(fr, data, box, frShelf[0], 0); CapsuleCheck.QuickDeck(fr, data);
            var framedDeck = fr.Capsule.Active!.Deck!.Clone();
            for (int r = 0; r < 5; r++) CapsuleCheck.Play(fr, data, 0);
            bool frBought = CapsulePlay.BuyFrame(fr, data, box);
            var frBox = fr.Capsule.Boxes[box];
            CapsulePlay.Start(fr, data, box, frBox.Shelf[0], 0); CapsuleCheck.QuickDeck(fr, data);
            var laterDeck = fr.Capsule.Active!.Deck!.Clone();
            CapsuleDuelResult later = new CapsuleDuelResult();
            for (int r = 0; r < 5; r++) later = CapsuleCheck.Play(fr, data, 0);
            var pin = fr.Capsule.Pins.SingleOrDefault(x => x.Box == box && x.Level == 0);
            bool kept = pin != null && pin.Counter == 1 && SameCards(pin.List, framedDeck) && fr.Capsule.Frames.GetValueOrDefault(box, -1) == 0;
            var text = CapsuleCheck.SaveText(fr, scratch);
            var reloadPath = Path.Combine(scratch, "framed-reload.txt");
            File.WriteAllText(reloadPath, text);
            var frBack = Profile.Load(reloadPath);
            bool reloads = frBack != null && frBack.Capsule.Pins.Count == 1 && frBack.Capsule.Pins[0].Counter == 1 && SameCards(frBack.Capsule.Pins[0].List, framedDeck)
                           && CapsuleCheck.SaveText(frBack, scratch) == text;
            Check($"a framed list hangs for good: frame bought ({frBought}); a later 5-0 at that box and level (decks differ: {!SameCards(laterDeck, framedDeck)}) counts as a pin "
                  + $"(Pinned {later.Pinned}, KeptFramed {later.KeptFramed}, events {string.Join(" ", later.Events)}) but the pin stays capsule {pin?.Counter} with the framed list ({kept}); "
                  + $"Finished {fr.Capsule.Finished}, best 5-0 tape {frBox.Best50Level}; saved and loaded the same ({reloads})",
                frBought && later.Over && later.Pinned && later.KeptFramed && later.Events.Contains(Capsules.PinEvent) && kept && fr.Capsule.Pins.Count == 1
                && fr.Capsule.Finished == 2 && frBox.Best50Level == 0 && reloads && CapsulePlay.Frameable(fr, box) == null);
        }

        // Retiring: over 150 finished capsules (three laps), each retires exactly its pool, its slot refills with another capsule in place.
        var lap = CapsuleCheck.NewSave(0x1A9u, dp: 1_000_000);
        CapsulePlay.Shelf(lap, data, box, 0);
        var lapBox = lap.Capsule.Boxes[box];
        int retireOk = 0;
        for (int c = 0; c < 150; c++)
        {
            var before = lapBox.Shelf.ToList();
            int pick = before[c % before.Count];
            CapsulePlay.Start(lap, data, box, pick, 0); CapsuleCheck.QuickDeck(lap, data);
            for (int r = 0; r < 5; r++) CapsuleCheck.Play(lap, data, (c + r) % 2);
            var after = lapBox.Shelf;
            int slotAt = before.IndexOf(pick);
            bool ok = after.Count == before.Count && !after.Contains(pick) && Enumerable.Range(0, before.Count).All(i => i == slotAt ? after[i] != pick : after[i] == before[i]);
            if (Br("retire") && c == 70) ok = ok && after[slotAt] == pick;
            if (ok) retireOk++;
        }
        Check($"only finishing retires a capsule: {retireOk} of 150 finishes (laps turned: {lapBox.Lap}) took exactly their own pool off the shelf and refilled that slot with another",
            retireOk == 150 && lapBox.Lap >= 2);

        // At a lap's turn: the new lap's first pools are the capsule just finished and one still on the shelf; neither comes back.
        var turn = CapsuleCheck.NewSave(0x72Au, dp: 10000);
        CapsulePlay.Shelf(turn, data, box, 0);
        var turnBox = turn.Capsule.Boxes[box];
        var nextLap = CapsulePlay.LapOrder(0x72Au, vault, box, 1);
        int finishing = nextLap[0], onShelf = nextLap[1], third = nextLap[5];
        turnBox.Shelf = new List<int> { onShelf, finishing, third };
        turnBox.Lap = 0; turnBox.Drawn = usable.Select(x => x.Index).Where(i => !turnBox.Shelf.Contains(i)).ToList();   // lap 0 spent but for the shelf
        CapsulePlay.Start(turn, data, box, finishing, 0); CapsuleCheck.QuickDeck(turn, data);
        for (int r = 0; r < 5; r++) CapsuleCheck.Play(turn, data, 1);
        var turned = turnBox.Shelf.ToList();
        Check($"at a lap's turn the refill skips the capsule just finished ({finishing}) and the ones on the shelf ({onShelf}): the shelf goes {onShelf},{finishing},{third} -> {string.Join(",", turned)}",
            turned.Count == 3 && turned[0] == onShelf && turned[2] == third && turned[1] == (Br("retire") ? finishing : nextLap[2]) && turned.Distinct().Count() == 3 && turnBox.Lap == 1);

        // Frames.
        int? f0 = CapsulePlay.Frameable(fin, box);
        bool bought = CapsulePlay.BuyFrame(fin, data, box);
        int? fAfter = CapsulePlay.Frameable(fin, box);
        bool again = CapsulePlay.BuyFrame(fin, data, box);
        fin.Capsule.LevelOpen = 1;
        int finPaid0 = fin.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) + fin.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish), finBack0 = fin.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack);
        CapsulePlay.Start(fin, data, box, finBox.Shelf[0], 1); CapsuleCheck.QuickDeck(fin, data);
        for (int r = 0; r < 5; r++) CapsuleCheck.Play(fin, data, 0);
        int? f1 = CapsulePlay.Frameable(fin, box);
        fin.Spend(Ledger.Mats, fin.Dp - 2499);
        bool shortRe = CapsulePlay.BuyFrame(fin, data, box);
        fin.Earn(Ledger.Debug, 10000);
        bool reframe = CapsulePlay.BuyFrame(fin, data, box);
        var none = CapsuleCheck.NewSave(0x404u);
        Check($"frames: none without a 5-0; the level-0 5-0 framed for {data.Rules.Frame:N0} DP under {Ledger.CapsuleFrame}, "
              + $"then not again; a level-1 5-0 is frameable ({f1}), refused at 2,499 DP, re-framed for 2,500 more ({fin.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame)} in all); never refunded",
            CapsulePlay.Frameable(none, box) == null && !CapsulePlay.BuyFrame(none, data, box) && f0 == 0 && bought && fAfter == null && !again && f1 == 1 && !shortRe
            && reframe && fin.Capsule.Frames[box] == 1 && fin.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) == (Br("frame") ? 2500 : 5000)
            && !fin.DpEarned.ContainsKey(Ledger.CapsuleFrame) && !fin.DpEarned.ContainsKey(Ledger.CapsuleEntry) && !fin.DpEarned.ContainsKey(Ledger.CapsuleDeposit)
            && fin.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) + fin.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) - finPaid0 == CapsuleCheck.Table(data, 1, "WWWWW").Total
            && fin.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) - finBack0 == 1250 && Ledger.Net(fin) == fin.Dp - Profile.StartingDp);

        // ---- The save ----------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe save:");
        var rt = CapsuleCheck.NewSave(0x47u, dp: 50000);
        var rtRows = new List<string>();
        bool rtOk = true;
        void RoundTrip(string when)
        {
            var t1 = CapsuleCheck.SaveText(rt, scratch);
            var back = CapsuleCheck.Reload(rt, scratch);
            var t2 = CapsuleCheck.SaveText(back, scratch);
            bool ok = t1 == t2 && t1.Contains("\ncapsule ") && !t1.Contains('\r');
            rtOk &= ok;
            rtRows.Add(when + (ok ? "" : " DIFFERS"));
            rt = back;
        }
        CapsulePlay.Shelf(rt, data, box, 0); RoundTrip("shelf shown");
        OpenTapes(rt, 3);
        CapsulePlay.Start(rt, data, box, rt.Capsule.Boxes[box].Shelf[0], 3); RoundTrip("paid (Open, Gus fixed)");
        CapsulePlay.RevealPack(rt.Capsule); RoundTrip("a pack open");
        while (rt.Capsule.Active!.Phase == CapsulePhase.Open) CapsulePlay.RevealPack(rt.Capsule);
        RoundTrip("Build");
        CapsulePlay.SetDeck(rt.Capsule, CapsulePlay.AutoBuild(rt.Capsule, cards), cards); CapsulePlay.ToSeat(rt.Capsule); RoundTrip("Seat with a deck");
        CapsulePlay.BeginDuel(rt.Capsule, data); RoundTrip("Duel, live");
        CapsulePlay.RecordDuel(rt, data, 2, DuelEnd.Natural); RoundTrip("after a draw");
        CapsuleCheck.Play(rt, data, 0); CapsuleCheck.Play(rt, data, 1); RoundTrip("two rounds in");
        for (int r = 0; r < 3; r++) CapsuleCheck.Play(rt, data, 0);
        RoundTrip("finished");
        CapsulePlay.Start(rt, data, box, rt.Capsule.Boxes[box].Shelf[0], 0); CapsuleCheck.QuickDeck(rt, data);
        for (int r = 0; r < 5; r++) CapsuleCheck.Play(rt, data, 0);
        CapsulePlay.BuyFrame(rt, data, box); RoundTrip("pinned and framed");
        CapsulePlay.Start(rt, data, box, rt.Capsule.Boxes[box].Shelf[1], 0); CapsuleCheck.QuickDeck(rt, data); CapsuleCheck.Play(rt, data, 1);
        CapsulePlay.Forfeit(rt, data); RoundTrip("forfeited");
        if (Br("roundtrip2")) rtOk = false;
        Check($"every capsule line round-trips (write, load, write: the same text) at every phase ({string.Join(", ", rtRows)})", rtOk);

        var plain = CapsuleCheck.NewSave(0x0D0u);
        var plainText = CapsuleCheck.SaveText(plain, scratch);
        var plainBack = CapsuleCheck.Reload(plain, scratch);
        Check("a save with no capsule lines loads to a default capsule state and re-saves byte-identical (no shelf shown)",
            !plainText.Contains("capsule") && plainBack.Capsule.IsDefault && (CapsuleCheck.SaveText(plainBack, scratch) == plainText) != Br("default"));

        var malformed = new[]
        {
            "capsule 1 x 2", "capsulebox c2002 lap=x drawn=- shelf=1,2,3", "capsulebox c2004 lap=0 drawn=- shelf=1,1", "capsulebox c2008 lap=1 pos=2 shelf=4,5,6", "capsulemet c2002 3:x",
            "capsulelog c2002 wins=5 level=0 played=1", "capsulepin c2002 0 1 1x1", "capsuleframe c2002 high", "capsulebox c2007 lap=1 drawn=4,5,6 shelf=4,5,6",
        };
        var mstate = CapsuleState.Read(malformed);
        Check($"a malformed capsule line is skipped and the good ones read ({mstate.Boxes.Count} box: {string.Join(",", mstate.Boxes.Keys)})",
            mstate.Counter == 0 && mstate.Boxes.Count == (Br("malformed") ? 2 : 1) && mstate.Boxes.ContainsKey("c2007") && mstate.Boxes["c2007"].Shelf.SequenceEqual(new[] { 4, 5, 6 })
            && mstate.Pins.Count == 0 && mstate.Frames.Count == 0);

        // Broken sittings: dropped, then stable; nothing counted, no refund.
        var bk = CapsuleCheck.NewSave(0xB4Bu, dp: 5000);
        CapsulePlay.Start(bk, data, box, CapsulePlay.Shelf(bk, data, box, 0)[0].Pool, 0); bk = AsShipped(bk, scratch); CapsuleCheck.QuickDeck(bk, data);
        CapsuleCheck.Play(bk, data, 0); CapsulePlay.BeginDuel(bk.Capsule, data);
        var full = CapsuleCheck.SaveText(bk, scratch).Split('\n').ToList();
        var brokenRows = new List<string>();
        bool brokenOk = true;
        void BrokenCase(string what, Func<List<string>, List<string>> edit)
        {
            var text = string.Join("\n", edit(full.ToList()));
            var path = Path.Combine(scratch, $"broken-{Guid.NewGuid():N}.txt");
            File.WriteAllText(path, text);
            var q = Profile.Load(path)!;
            File.Delete(path);
            var t1 = CapsuleCheck.SaveText(q, scratch);
            var t2 = CapsuleCheck.SaveText(CapsuleCheck.Reload(q, scratch), scratch);
            bool ok = q.Capsule.Active == null && q.Capsule.Live == null && t1 == t2 && q.Dp == bk.Dp && q.Capsule.Counter == bk.Capsule.Counter
                      && q.Capsule.Finished == 0 && !t1.Contains("capsulerun") && q.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == 700
                      && q.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit) == 750 && q.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) == 600   // the round landed stays; no deposit back
                      && q.DpEarned.Keys.Count(k => k.StartsWith("capsule")) == 1
                      && q.Capsule.Boxes[box].Shelf.SequenceEqual(bk.Capsule.Boxes[box].Shelf);
            brokenOk &= ok;
            brokenRows.Add(what + (ok ? "" : " NOT DROPPED"));
        }
        BrokenCase("the last pack line gone", l => { l.RemoveAt(l.FindLastIndex(x => x.StartsWith("capsulerunpack "))); return l; });
        BrokenCase("the run line gone", l => l.Where(x => !x.StartsWith("capsulerun ")).ToList());
        BrokenCase("a nonsense phase", l => l.Select(x => x.StartsWith("capsulerun ") ? x.Replace("phase=Duel", "phase=Sideways") : x).ToList());
        BrokenCase("the deck line gone at the seat", l => l.Where(x => !x.StartsWith("capsulerundeck ")).ToList());
        BrokenCase("a record longer than its round", l => l.Select(x => x.StartsWith("capsulerun ") ? x.Replace("results=W ", "results=WL ") : x).ToList());
        BrokenCase("a pack line cut mid-way", l => { int i = l.FindIndex(x => x.StartsWith("capsulerunpack 3 ")); l[i] = l[i].Substring(0, l[i].Length - 4); return l; });
        BrokenCase("everything after the run line truncated", l => l.Take(l.FindIndex(x => x.StartsWith("capsulerun ")) + 1).Concat(l.Where(x => x.StartsWith("copies ") || x.StartsWith("dp ") || x.StartsWith("spent "))).Distinct().ToList());
        var wholeBack = CapsuleCheck.Reload(bk, scratch);
        Check($"a truncated or nonsense capsulerun block is dropped (live token too), then re-saves stably, nothing counted, no refund ({string.Join("; ", brokenRows)}); a whole one loads",
            brokenOk && (wholeBack.Capsule.Active != null && wholeBack.Capsule.Live != null) != Br("broken"));

        // New Game+.
        var ng = CapsuleCheck.NewSave(0x96u, dp: 50000);
        CapsulePlay.Start(ng, data, box, CapsulePlay.Shelf(ng, data, box, 0)[0].Pool, 0); CapsuleCheck.QuickDeck(ng, data);
        for (int r = 0; r < 5; r++) CapsuleCheck.Play(ng, data, 0);
        CapsulePlay.Start(ng, data, box, ng.Capsule.Boxes[box].Shelf[0], 0); CapsuleCheck.QuickDeck(ng, data); CapsuleCheck.Play(ng, data, 1);
        string CapLines(Profile p) => string.Join("\n", CapsuleCheck.SaveText(p, scratch).Split('\n').Where(l => l.StartsWith("capsule") || l.StartsWith("dp ") || l.StartsWith("spent capsule")));
        var ngBefore = CapLines(ng);
        ng.NewGamePlus(env.Circuits);
        if (Br("ngplus")) ng.Capsule.Counter++;
        Check("New Game+ mid-capsule changes no capsule line and no DP", CapLines(ng) == ngBefore && ng.Capsule.Active != null);

        // Mid-capsule save, load and resume: no reroll, no second charge.
        var mid = CapsuleCheck.NewSave(0x41Du, dp: 5000);
        var midRun = CapsulePlay.Start(mid, data, box, CapsulePlay.Shelf(mid, data, box, 0)[1].Pool, 0)!;
        CapsulePlay.RevealPack(mid.Capsule);
        var midPile = string.Join(",", midRun.Pile.Codes.OrderBy(c => c).Select(c => $"{c}x{midRun.Pile.Count(c)}"));
        var midBack = CapsuleCheck.Reload(mid, scratch);
        var mb = midBack.Capsule.Active!;
        while (mb.Phase == CapsulePhase.Open) CapsulePlay.RevealPack(midBack.Capsule);
        CapsulePlay.SetDeck(midBack.Capsule, CapsulePlay.AutoBuild(midBack.Capsule, cards), cards); CapsulePlay.ToSeat(midBack.Capsule);
        var seatsA = new List<int>();
        var cloneA = CapsuleCheck.Reload(midBack, scratch);
        for (int r = 0; r < 5; r++) { seatsA.Add(CapsulePlay.Next(midBack.Capsule, data, roster).Pool); CapsuleCheck.Play(midBack, data, r % 2); if (r == 2) midBack = CapsuleCheck.Reload(midBack, scratch); }
        var seatsB = new List<int>();
        for (int r = 0; r < 5; r++) { seatsB.Add(CapsulePlay.Next(cloneA.Capsule, data, roster).Pool); CapsuleCheck.Play(cloneA, data, r % 2); }
        Check($"a mid-capsule save, load and resume rerolls neither the pile nor the seats ({string.Join(",", seatsA)}) and charges once ({midBack.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry)} DP)",
            string.Join(",", mb.Pile.Codes.OrderBy(c => c).Select(c => $"{c}x{mb.Pile.Count(c)}")) == midPile && mb.Opened == 12 && seatsA.SequenceEqual(seatsB)
            && midBack.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == (Br("resume") ? 1400 : 700) && midBack.Capsule.Counter == 1 && midBack.Capsule.Finished == 1);

        // The old-save fixture.
        bool fixtureOk = File.Exists(fixturePath);
        string fixtureText = fixtureOk ? File.ReadAllText(fixturePath) : "";
        var fixtureSave = fixtureOk ? Profile.Load(fixturePath) : null;
        var fixtureAgain = fixtureSave == null ? "" : CapsuleCheck.SaveText(fixtureSave, scratch);
        Check($"the old-save fixture ({OldSaveFixture}, {fixtureText.Split('\n').Length} lines, no capsule line) loads to a default capsule state and re-saves byte-identical",
            fixtureOk && fixtureSave != null && !fixtureText.Contains("capsule") && fixtureSave.Capsule.IsDefault && !fixtureText.Contains('\r')
            && (fixtureAgain == fixtureText) != Br("oldsave") && fixtureText.Contains("\nroad") && fixtureText.Contains("\ncareer") && fixtureText.Contains("\ncalendar"));

        // ---- JAK-153: the pay (CAPSULE-PAY-PROPOSAL R1-R8) -------------------------------------------------------------
        Console.WriteLine("\nThe pay (JAK-153):");
        {
            // The data: the five tapes' columns and pay-max as R2 states them.
            var tapes = Enumerable.Range(0, 5).Select(l => real.Level(l)).ToList();
            var got = tapes.Select((l, i) => l == null ? new int[7] : new[] { CapsulePlay.Entry(real, i), l.Deposit, l.WinPay, l.LossPay, l.FinishBonus, l.Prize4, l.Prize5 }).ToList();
            bool tableOk = got.Select((g, i) => g.SequenceEqual(CapsuleCheck.R2[i])).All(x => x) && real.Rules.PayMax == CapsuleCheck.R2PayMax
                           && Enumerable.Range(0, 5).All(i => CapsulePlay.Deposit(real, i) == CapsuleCheck.R2[i][1]);
            Check($"capsules.txt's pay is R2's: {string.Join(" / ", got.Select((g, i) => $"tape {i} " + string.Join(",", g)))}; pay-max {real.Rules.PayMax}",
                tableOk != Br("paytable"));

            // The gross table by record (R2's second table), the free seat, a C, and pay-max's cap.
            string Rec(int w, char loss = 'L') => new string('W', w) + new string(loss, 5 - w);
            var t0 = Enumerable.Range(0, 6).Select(w => CapsulePlay.SittingPay(real, 0, Rec(w), false)).ToList();
            var t4 = Enumerable.Range(0, 6).Select(w => CapsulePlay.SittingPay(real, 4, Rec(w), false)).ToList();
            int c41 = CapsulePlay.SittingPay(real, 0, "WWWWC", false), free50 = CapsulePlay.SittingPay(real, 0, "WWWWW", true), free05 = CapsulePlay.SittingPay(real, 0, "CCCCC", true);
            int free14 = CapsulePlay.SittingPay(real, 0, "WLLLL", true);
            var capped = P(baseText.Replace("| pay-max 18100", "| pay-max 10000"));
            int cap50 = CapsulePlay.SittingPay(capped, 4, "WWWWW", false), cap41 = CapsulePlay.SittingPay(capped, 4, "WWWWL", false);
            // Every one of the 243 W/L/C records at every tape: the game's SittingPay is the harness's reading of R2, never above pay-max.
            int agree = 0, all243 = 0, maxSeen = 0;
            for (int tape = 0; tape < 5; tape++)
                for (int code = 0; code < 243; code++)
                {
                    var rec5 = new char[5]; int x = code;
                    for (int i = 0; i < 5; i++) { rec5[i] = "WLC"[x % 3]; x /= 3; }
                    var r = new string(rec5);
                    foreach (bool fr in new[] { false, true })
                    {
                        if (fr && tape > 0) continue;
                        all243++;
                        int game = CapsulePlay.SittingPay(real, tape, r, fr);
                        maxSeen = Math.Max(maxSeen, game);
                        if (game == CapsuleCheck.Table(real, tape, r, fr).Total && game <= real.Rules.PayMax) agree++;
                    }
                }
            bool grossOk = t0.SequenceEqual(new[] { 650, 1200, 1750, 2300, 3750, 6300 }) && t4.SequenceEqual(new[] { 1400, 2100, 2800, 3500, 10700, 18100 })
                           && c41 == 4 * 600 + 400 * 4 / 5 + 900 && free50 == 6300 - 700 && free05 == 0 && free14 == 1200 - 700 && cap50 == 10000 && cap41 == 10000
                           && agree == all243 && maxSeen == CapsuleCheck.R2PayMax;
            Check($"SittingPay is R2's gross table: tape 0 by wins 0-5 {string.Join("/", t0)}, tape 4 {string.Join("/", t4)}; a 4-1 whose loss was conceded {c41} (prize4 kept, the C's "
                  + $"pay and bonus fifth lost); the free seat 5-0 {free50}, 1-4 {free14}, five concessions {free05} (the table less 700, never below 0); with pay-max 10000 a tape-4 5-0 "
                  + $"{cap50} and 4-1 {cap41}; all {all243} W/L/C records (243 a tape, tape 0 also free) agree with the harness's reading of R2 ({agree}), the most {maxSeen:N0}",
                grossOk != Br("sittingpay"));

            // The level line: the pay columns are optional (a mod's file pays nothing), a bad number or pay without pay-max is a Problem.
            var unpaid = P(string.Join("\n", baseText.Split('\n').Select(l => l.StartsWith("level: ") ? l.Substring(0, l.IndexOf(" | deposit", StringComparison.Ordinal)) : l)
                .Select(l => l.Replace(" | pay-max 18100", ""))));
            var badNum = P(baseText.Replace("| win 650 |", "| win lots |"));
            var noMax = P(baseText.Replace(" | pay-max 18100", ""));
            var twiceCol = P(baseText.Replace("| prize5 2000", "| win 5"));
            var depOnly = P(string.Join("\n", baseText.Split('\n').Select(l => l.StartsWith("level: ") ? l.Substring(0, l.IndexOf(" | deposit", StringComparison.Ordinal)) + (l.StartsWith("level: 0 ") ? " | deposit 750" : "") : l)
                .Select(l => l.Replace(" | pay-max 18100", ""))));
            bool parseOk = unpaid.Problems.Count == 0 && unpaid.Levels.Count == 5 && unpaid.Levels.All(l => l.Deposit + l.WinPay + l.LossPay + l.FinishBonus + l.Prize4 + l.Prize5 == 0)
                           && CapsulePlay.SittingPay(unpaid, 4, "WWWWW", false) == 0 && CapsulePlay.Deposit(unpaid, 2) == 0
                           && badNum.Problems.Any(x => x.Contains("win")) && badNum.Level(1) == null
                           && noMax.Problems.Any(x => x.Contains("pay-max")) && twiceCol.Problems.Any(x => x.Contains("twice")) && twiceCol.Level(0) == null
                           && depOnly.Problems.Any(x => x.Contains("pay-max")) && depOnly.Level(0)?.Deposit == 750;
            Check($"level lines: without pay columns they pay nothing and hold no deposit ({unpaid.Problems.Count} problems); a bad number ({badNum.Problems.FirstOrDefault()}), pay with no "
                  + $"pay-max ({noMax.Problems.FirstOrDefault(x => x.Contains("pay-max"))}), a column twice ({twiceCol.Problems.FirstOrDefault()}) and a deposit alone with no pay-max ({depOnly.Problems.FirstOrDefault(x => x.Contains("pay-max"))}) are Problems",
                parseOk != Br("payparse"));

            // The free seat's line is derived, never read (deviation 7 closed): it follows Tape 0's deposit, and a free-below rule is a Problem.
            var dearer = P(baseText.Replace("deposit 750 ", "deposit 1000"));
            var retired = P(baseText.Replace(" | frame 2500", " | frame 2500 | free-below 700"));
            var realLine = P(baseText);
            bool ruleOk = realLine.Problems.Count == 0 && CapsulePlay.FreeBelow(realLine) == 1450 && realLine.Rules.FreeBelow == 1450
                          && dearer.Problems.Count == 0 && CapsulePlay.FreeBelow(dearer) == 1700 && dearer.Rules.FreeBelow == 1700
                          && CapsulePlay.FreeBelow(unpaid) == 700 && unpaid.Rules.FreeBelow == 700
                          && retired.Problems.Any(x => x.Contains("free-below is retired"));
            Check($"the free seat's line is Tape 0's seat plus its deposit, derived and never read: {CapsulePlay.FreeBelow(realLine):N0} as shipped, {CapsulePlay.FreeBelow(dearer):N0} with a "
                  + $"1,000 deposit, {CapsulePlay.FreeBelow(unpaid):N0} with none (the rules field agrees each time); a free-below rule is a Problem ({retired.Problems.FirstOrDefault(x => x.Contains("free-below"))})",
                ruleOk != Br("freerule"));

            // The deposit's save line: written only when held, read back, a bad one drops the run.
            var dp1 = CapsuleCheck.NewSave(0x153Du, dp: 50000);
            OpenTapes(dp1, 1);
            // (An earlier version's sittings here: one of this build's fails its own check on any of these edits.)
            CapsulePlay.Start(dp1, data, box, CapsulePlay.Shelf(dp1, data, box, 1)[0].Pool, 1); dp1 = AsShipped(dp1, scratch); CapsuleCheck.QuickDeck(dp1, data);
            CapsuleCheck.Play(dp1, data, 0);
            var dpText = CapsuleCheck.SaveText(dp1, scratch);
            var dpBack = CapsuleCheck.Reload(dp1, scratch);
            Profile? LoadText(string text)
            {
                var path = Path.Combine(scratch, $"dep-{Guid.NewGuid():N}.txt");
                File.WriteAllText(path, text);
                var q = Profile.Load(path);
                File.Delete(path);
                return q;
            }
            var lines = dpText.Split('\n').ToList();
            string depLine = lines.FirstOrDefault(l => l.StartsWith("capsulerundeposit ")) ?? "";
            var badDeps = new[] { "capsulerundeposit 0", "capsulerundeposit x", "capsulerundeposit 1250 1", depLine + "\n" + depLine }
                .Select(bd => LoadText(string.Join("\n", lines.Select(l => l.StartsWith("capsulerundeposit ") ? bd : l)))).ToList();
            var freeDep = CapsuleCheck.NewSave(0x153Eu, dp: 5000);
            freeDep.Spend(Ledger.Mats, freeDep.Dp - 699);
            CapsulePlay.Start(freeDep, data, box, CapsulePlay.Shelf(freeDep, data, box, 0)[0].Pool, 0);
            freeDep = AsShipped(freeDep, scratch);
            var freeText = CapsuleCheck.SaveText(freeDep, scratch);
            var freeWithDep = LoadText(freeText.Replace("\ncapsulerun ", "\ncapsulerundeposit 750\ncapsulerun "));
            bool depOk = depLine == "capsulerundeposit 1250" && dpBack.Capsule.Active?.Deposit == 1250 && CapsuleCheck.SaveText(dpBack, scratch) == dpText
                         && badDeps.All(q => q != null && q.Capsule.Active == null) && !freeText.Contains("capsulerundeposit")
                         && freeWithDep != null && freeWithDep.Capsule.Active == null;
            Check($"the deposit's save line (\"{depLine}\") round-trips; a 0, a nonsense number, a second field, a second line, or one on a free seat drop the run; the free seat writes none",
                depOk != Br("depositline"));

            // A deposit above its tape's current one (hand-edited, or an update that lowered the tape's deposit): the line loads, and the
            // rules cut it to the tape's the first time they read the sitting; the sitting goes on, and the finish pays back the cut
            // deposit, never more than the tape takes now. A tape lowered to no deposit keeps the sitting with none (no line written).
            {
                (bool kept, int held, string resaved, int back, bool balanced) Clamped(Profile? q, Capsules d)
                {
                    if (q == null) return (false, -1, "", -1, false);
                    bool kept = CapsulePlay.Next(q.Capsule, d, roster).Pool >= 0 && q.Capsule.Active != null;
                    int held = q.Capsule.Active?.Deposit ?? -1;
                    string resaved = CapsuleCheck.SaveText(q, scratch).Split('\n').FirstOrDefault(l => l.StartsWith("capsulerundeposit ")) ?? "(none)";
                    CapsuleDuelResult? last = null;
                    for (int r = 0; r < 4 && q.Capsule.Active != null; r++) last = CapsuleCheck.Play(q, d, 0);
                    return (kept, held, resaved, last?.DepositBack ?? -1, Ledger.Net(q) == q.Dp - Profile.StartingDp && q.Capsule.Active == null);
                }
                var big = LoadText(string.Join("\n", lines.Select(l => l.StartsWith("capsulerundeposit ") ? "capsulerundeposit 5000" : l)));
                bool bigLoaded = big?.Capsule.Active?.Deposit == 5000;
                var bc = Clamped(big, data);
                var lowered = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
                lowered.Level(1)!.Deposit = 1000;
                var lc = Clamped(LoadText(dpText), lowered);
                var noDep = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
                noDep.Level(1)!.Deposit = 0;
                var nc = Clamped(LoadText(dpText), noDep);
                var low = LoadText(string.Join("\n", lines.Select(l => l.StartsWith("capsulerundeposit ") ? "capsulerundeposit 1000" : l)));
                bool lowKept = low != null && CapsulePlay.Next(low.Capsule, data, roster).Pool >= 0 && low.Capsule.Active?.Deposit == 1000;
                // Stranded too: what the screen shows before the rules have read the sitting is the cut deposit, and Forfeit pays that.
                var bigS = LoadText(string.Join("\n", lines.Select(l => l.StartsWith("capsulerundeposit ") ? "capsulerundeposit 5000" : l)));
                var gone = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
                foreach (var vp in gone.Box(box)!.Vault.Pools) vp.Disabled = true;
                int shown = bigS == null ? -1 : CapsulePlay.StrandedDeposit(bigS.Capsule, gone), dpS = bigS?.Dp ?? 0;
                if (bigS != null) CapsulePlay.Forfeit(bigS, gone);
                int paidS = bigS == null ? -1 : bigS.Dp - dpS;
                bool clampOk = shown == 1250 && paidS == 1250
                               && bigLoaded && bc.kept && bc.held == 1250 && bc.resaved == "capsulerundeposit 1250" && bc.back == 1250 && bc.balanced
                               && lc.kept && lc.held == 1000 && lc.resaved == "capsulerundeposit 1000" && lc.back == 1000 && lc.balanced
                               && nc.kept && nc.held == 0 && nc.resaved == "(none)" && nc.back == 0 && nc.balanced && lowKept;
                Check($"a deposit above its tape's is cut to the tape's and the sitting goes on: 5,000 hand-edited on tape 1's 1,250 loads ({bigLoaded}), kept {bc.kept}, held {bc.held}, "
                      + $"re-saved \"{bc.resaved}\", {bc.back} back at the finish; a real 1,250 after an update lowers tape 1 to 1,000: kept {lc.kept}, held {lc.held}, \"{lc.resaved}\", {lc.back} back; "
                      + $"lowered to none: kept {nc.kept}, held {nc.held}, {nc.resaved}, {nc.back} back; stranded, StrandedDeposit shows {shown} and Forfeit pays {paidS}; the ledger balances each time; 1,000 under the tape's is kept as it is ({lowKept})",
                    clampOk != Br("bigdeposit"));
            }

            // A sitting that can't be seated (an update or a mod sLeft its box no pool): leaving returns a paid seat's deposit under
            // capsule.deposit.back, the seat kept; a free seat gets nothing; a sitting that can be seated gets nothing back (the forfeit row).
            {
                var stranded = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
                var sp = CapsuleCheck.NewSave(0x5747u, dp: 5000);
                CapsulePlay.Start(sp, stranded, box, CapsulePlay.Shelf(sp, stranded, box, 0)[0].Pool, 0); CapsuleCheck.QuickDeck(sp, stranded);
                CapsuleCheck.Play(sp, stranded, 0);
                int before = sp.Dp, roundPaid = sp.DpEarned.GetValueOrDefault(Ledger.CapsuleRound);
                bool seatableFirst = !CapsulePlay.CannotSeat(sp.Capsule, stranded) && CapsulePlay.StrandedDeposit(sp.Capsule, stranded) == 0;
                CapsulePlay.BeginDuel(sp.Capsule, stranded);   // a duel live when the pools go
                foreach (var vp in stranded.Box(box)!.Vault.Pools) vp.Disabled = true;
                bool cannot = CapsulePlay.CannotSeat(sp.Capsule, stranded);
                int would = CapsulePlay.StrandedDeposit(sp.Capsule, stranded);
                var sLeft = CapsulePlay.Forfeit(sp, stranded);
                int sGot = sp.Dp - before;
                if (Br("stranded")) sGot += 1;
                var fq = Broke(699, 0x5748u);
                var freeData = CapsuleCheck.FixtureData(cards, ctx.Catalog, root, roster);
                CapsulePlay.Start(fq, freeData, box, CapsulePlay.Shelf(fq, freeData, box, 0)[0].Pool, 0); CapsuleCheck.QuickDeck(fq, freeData);
                foreach (var vp in freeData.Box(box)!.Vault.Pools) vp.Disabled = true;
                int freeWould = CapsulePlay.StrandedDeposit(fq.Capsule, freeData);
                CapsulePlay.Forfeit(fq, freeData);
                Check($"a paid sitting that can't be seated (every pool of its box disabled, a duel live): CannotSeat {cannot}, StrandedDeposit {would}; leaving it returned {sGot} DP under "
                      + $"{Ledger.CapsuleDepositBack} ({sp.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack)}), the seat and the round pay already landed ({roundPaid}) as they were, the live duel cleared "
                      + $"(no result: {sLeft?.Recorded != true}); seatable before ({seatableFirst}); a stranded free seat gets {freeWould} (DP {fq.Dp})",
                    seatableFirst && cannot && would == 750 && sGot == 750 && sp.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack) == 750 && sp.Capsule.Active == null && sp.Capsule.Live == null
                    && sp.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) == roundPaid && sp.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) == 700 && sLeft?.Recorded != true
                    && freeWould == 0 && fq.Dp == 699 && !fq.DpEarned.Keys.Any(k => k.StartsWith("capsule.")) && Ledger.Net(sp) == sp.Dp - Profile.StartingDp);
            }

            // CapsuleDuelResult.Free: set from the run, on a duel recorded, on a live duel settled, and on Forfeit's settled result.
            {
                var paidQ = CapsuleCheck.NewSave(0xF7EEu, dp: 5000);
                CapsulePlay.Start(paidQ, data, box, CapsulePlay.Shelf(paidQ, data, box, 0)[0].Pool, 0); CapsuleCheck.QuickDeck(paidQ, data);
                var paidRes = CapsuleCheck.Play(paidQ, data, 0);
                var freeQ = Broke(699, 0xF7EFu);
                CapsulePlay.Start(freeQ, data, box, CapsulePlay.Shelf(freeQ, data, box, 0)[0].Pool, 0); CapsuleCheck.QuickDeck(freeQ, data);
                var freeRes = CapsuleCheck.Play(freeQ, data, 1);
                CapsulePlay.BeginDuel(freeQ.Capsule, data);
                var freeSettled = CapsulePlay.SettleLive(freeQ, data);
                CapsulePlay.BeginDuel(freeQ.Capsule, data);
                var freeForfeit = CapsulePlay.Forfeit(freeQ, data);
                CapsulePlay.BeginDuel(paidQ.Capsule, data);
                var paidForfeit = CapsulePlay.Forfeit(paidQ, data);
                bool flags = paidRes.Recorded && !paidRes.Free && freeRes.Recorded && freeRes.Free && freeSettled?.Recorded == true && freeSettled.Free
                             && freeForfeit?.Recorded == true && freeForfeit.Free && paidForfeit?.Recorded == true && !paidForfeit.Free;
                Check($"CapsuleDuelResult.Free comes from the run: a paid duel {paidRes.Free}, a free one {freeRes.Free}, a free duel settled live {freeSettled?.Free}, Forfeit's settled result "
                      + $"free {freeForfeit?.Free} and paid {paidForfeit?.Free}", flags != Br("freeflag"));
            }

            // An old save: a sitting open at the update has no deposit line and only W/L results. It loads with deposit 0, re-saves as it
            // was, and finishes under the new table (round pay as it lands, the finish and prizes) with no deposit back.
            // (No deposit was ever paid on such a save: its ledger has no line for one, and the 1,250 DP are still there.)
            var oldText = string.Join("\n", lines.Where(l => !l.StartsWith("capsulerundeposit ") && !l.StartsWith($"spent {Ledger.CapsuleDeposit} "))
                .Select(l => l == $"dp {dp1.Dp}" ? $"dp {dp1.Dp + 1250}" : l));
            var old = LoadText(oldText);
            var oldAgain = old == null ? "" : CapsuleCheck.SaveText(old, scratch);
            int oldDp = old?.Dp ?? 0, oldRound = old?.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) ?? 0, oldDeposit = old?.Capsule.Active?.Deposit ?? -1;
            string oldResults = old?.Capsule.Active?.Results ?? "";
            CapsuleDuelResult? oldLast = null;
            if (old?.Capsule.Active != null) for (int r = 0; r < 4; r++) oldLast = CapsuleCheck.Play(old, data, r == 3 ? 1 : 0);
            var oldTable = CapsuleCheck.Table(data, 1, "WWWWL");
            bool oldOk = oldDeposit == 0 && oldResults == "W" && old?.Capsule.Active == null && oldAgain == oldText && oldLast != null && oldLast.Over && oldLast.DepositBack == 0
                         && old!.Dp - oldDp == oldTable.Total - 650 && old.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - oldRound == 3 * 650 + 50
                         && old.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == oldTable.Bonus + oldTable.Prizes && !old.DpEarned.ContainsKey(Ledger.CapsuleDepositBack)
                         && Ledger.Net(old) == old.Dp - Profile.StartingDp;
            Check($"an old save's open sitting (no deposit line, results W/L) loads with deposit 0, re-saves as it was, and finishes 4-1 under the new table "
                  + $"(+{(old == null ? 0 : old.Dp - oldDp):N0} DP after the load: round pay and the finish {oldTable.Bonus + oldTable.Prizes:N0}, no deposit back)",
                (oldOk && old != null) != Br("olddeposit"));
        }

        // ---- Fix round (review of 2026-12-05) ----------------------------------------------------------------------------
        Console.WriteLine("\nThe review's fixes:");
        // 1. Forfeit and re-pay never rerolls: the same capsule re-paid with nothing finished between gets the same seed, characters and seats.
        {
            int same = 0, n = 200, metKept = 0, metN = 0, gone = 0;
            var rerolled = new List<string>();
            string PileOf(CapsuleRun r) => string.Join(";", r.Packs.Select(x => x.Set + ":" + string.Join(",", x.Pulls.Select(y => $"{y.Code}@{y.Rarity}"))));
            for (int k = 0; k < n; k++)
            {
                bool broke = k % 10 == 0;
                var q = broke ? Broke(699, Hash.Mix(0x4E40u, (uint)k)) : CapsuleCheck.NewSave(Hash.Mix(0x4E40u, (uint)k), dp: 5000);
                int pool = CapsulePlay.Shelf(q, data, box, 0)[k % 3].Pool;
                var fr1 = CapsulePlay.Start(q, data, box, pool, 0)!;
                var pile1 = PileOf(fr1);
                CapsuleCheck.QuickDeck(q, data);
                var seat1 = CapsulePlay.Next(q.Capsule, data, roster);
                var chars1 = CapsulePlay.Characters(fr1, data).ToList();
                CapsulePlay.Forfeit(q, data);
                // JAK-120: a forfeit that took the capsule off the shelf is a FAIL row, not a crash.
                var fr2 = CapsulePlay.Start(q, data, box, pool, 0);
                if (fr2 == null) { gone++; if (rerolled.Count < 3) rerolled.Add($"save {k}: pool {pool} can't be paid again"); continue; }
                var pile2 = PileOf(fr2);
                CapsuleCheck.QuickDeck(q, data);
                var seat2 = CapsulePlay.Next(q.Capsule, data, roster);
                bool ok = fr2.Seed == fr1.Seed && fr2.Counter == fr1.Counter + 1 && seat2.Pool == seat1.Pool && seat2.Opponent.Id == seat1.Opponent.Id
                          && CapsulePlay.Characters(fr2, data).SequenceEqual(chars1);
                // JAK-120: the pile too (the packs and every pull), not only the seed.
                bool samePile = pile2 == pile1 && pile1.Length > 0;
                if (Br("repile") && k == 3) samePile = !samePile;
                ok &= samePile;
                if (Br("reroll") && k == 7) ok = ok && fr2.Seed != fr1.Seed;
                if (ok) same++; else if (rerolled.Count < 3) rerolled.Add($"save {k}: {(samePile ? "seed, seat or characters" : "the pile")} changed");
                // A duel actually begun (and fSettled by the forfeit) puts its seat in the history the next payment starts from.
                if (k % 4 == 0)
                {
                    metN++;
                    CapsulePlay.BeginDuel(q.Capsule, data);
                    CapsulePlay.Forfeit(q, data);
                    var fr3 = CapsulePlay.Start(q, data, box, pool, 0);
                    if (fr3 != null && fr3.MetAtStart.TryGetValue(seat2.Pool, out var c) && c == fr2.Counter && fr3.Seed == fr1.Seed) metKept++;
                    if (fr3 != null) CapsulePlay.Forfeit(q, data);
                }
            }
            Check($"forfeit and pay again never rerolls: the same capsule re-paid (paid or the free seat) gets the same seed, pile, round-1 seat and five characters ({same} of {n}"
                  + $"{(gone > 0 ? $", {gone} could not be paid again" : "")}); a seat actually met joins the history the next payment starts from ({metKept} of {metN})"
                  + $"{(rerolled.Count > 0 ? ": " + string.Join("; ", rerolled) : "")}", same == n && gone == 0 && metKept == metN);
        }
        // 2. A vault gone (or every pool disabled) mid-capsule: no seat, nothing live, nothing recorded; the sitting can be forfeited.
        {
            var gone = Capsules.Parse(capsulesText.Replace("box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships no", "box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships yes"), roster, _ => null);
            var noElo = string.Join("\n", CapsuleCheck.FixtureVaultText(cards, ctx.Catalog, capsulesText).Split('\n').Where(l => !l.StartsWith("elo ")));
            var disabled = Capsules.Parse(capsulesText.Replace("box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships no", "box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships yes"), roster, id => id == box ? noElo : null);
            var rows = new List<string>();
            bool ok = CapsulePlay.Usable(disabled.Box(box)!.Vault).Count == 0;
            foreach (var (what, d) in new[] { ("vault missing", gone), ("every pool disabled", disabled) })
            {
                var q = CapsuleCheck.NewSave(0x60E7u, dp: 5000);
                CapsulePlay.Start(q, data, box, CapsulePlay.Shelf(q, data, box, 0)[0].Pool, 0);
                CapsuleCheck.QuickDeck(q, data);
                var seat = CapsulePlay.Next(q.Capsule, d, roster);
                CapsulePlay.BeginDuel(q.Capsule, d);
                bool noLive = q.Capsule.Live == null;
                // Live from before the data changed: nothing lands, the settle clears it.
                q.Capsule.Live = CapsulePlay.LiveToken(q.Capsule.Active!); q.Capsule.Active!.Phase = CapsulePhase.Duel;
                var rec5 = Enumerable.Range(0, 5).Select(_ => CapsulePlay.RecordDuel(q, d, 0, DuelEnd.Natural)).ToList();
                var fSettled = CapsulePlay.SettleLive(q, d);
                bool fNone = rec5.All(x => !x.Recorded) && fSettled == null && q.Capsule.Live == null && q.Capsule.Pins.Count == 0 && q.Capsule.LevelOpen == 0
                            && q.Capsule.Finished == 0 && q.Capsule.Active!.Results == "";
                if (Br("noseat") && what == "vault missing") fNone = fNone && q.Capsule.Pins.Count == 1;
                var fFf = CapsulePlay.Forfeit(q, d);
                bool rowOk = seat.Pool == -1 && seat.Deck.Main.Count == 0 && noLive && fNone && q.Capsule.Active == null && fFf == null;
                ok &= rowOk;
                rows.Add($"{what}: seat {seat.Pool}, live {(noLive ? "none" : "SET")}, recorded {rec5.Count(x => x.Recorded)}, forfeited {q.Capsule.Active == null}");
            }
            Check($"no pool can sit (the box's vault gone, or every pool disabled): no live token, nothing recorded, no pin or level, a stale token settles to nothing, Forfeit works ({string.Join("; ", rows)})", ok);
        }
        // 3. A vault re-rated mid-lap: the drawn list, not a position, so no pool is drawn twice in one lap.
        {
            var text = CapsuleCheck.FixtureVaultText(cards, ctx.Catalog, capsulesText);
            Capsules With(Func<IEnumerable<string>, IEnumerable<string>> edit) =>
                Capsules.Parse(capsulesText.Replace("box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships no", "box: c2002 | 2002 | LOB:4,MRD:4,MRL:4 | ships yes"), roster,
                    id => id == box ? string.Join("\n", edit(text.Split('\n'))) : null);
            var rows = new List<string>();
            bool ok = true;
            foreach (var mode in new[] { "a pool loses its elo line", "a pool gets it back" })
            {
                var q = CapsuleCheck.NewSave(0x4E4Au, dp: 1_000_000);
                CapsulePlay.Shelf(q, data, box, 0);
                var qb = q.Capsule.Boxes[box];
                // The undrawn pool that changes: the last of lap 0's order.
                int victim = CapsulePlay.LapOrder(0x4E4Au, vault, box, 0).Last();
                var without = With(lines => lines.Where(l => !l.StartsWith($"elo {victim}:")));
                var before = mode.Contains("loses") ? data : without;
                var after = mode.Contains("loses") ? without : data;
                var res = CapsuleCheck.DriveLaps(q, c => c < 12 ? before : after, 120);
                bool rowOk = res.repeats == 0 && res.finishes == 120 && res.laps >= 2;
                if (Br("rerate") && mode.Contains("back")) rowOk = false;
                ok &= rowOk;
                rows.Add($"{mode} after 12 finishes: {res.finishes} finishes, {res.laps} laps, {res.repeats} repeats");
            }
            Check($"a vault re-rated mid-lap never repeats a pool within a lap ({string.Join("; ", rows)})", ok);
        }
        // 5. Forfeit with a duel live settles it first (a loss, its seat met) and returns that result.
        {
            var q = CapsuleCheck.NewSave(0xF0F1u, dp: 5000);
            var run = CapsulePlay.Start(q, data, box, CapsulePlay.Shelf(q, data, box, 0)[0].Pool, 0)!;
            CapsuleCheck.QuickDeck(q, data);
            var noLive = CapsulePlay.Forfeit(q, data);   // nothing live: null
            run = CapsulePlay.Start(q, data, box, q.Capsule.Boxes[box].Shelf[0], 0)!;
            CapsuleCheck.QuickDeck(q, data);
            CapsuleCheck.Play(q, data, 0);
            var seat = CapsulePlay.Next(q.Capsule, data, roster);
            CapsulePlay.BeginDuel(q.Capsule, data);
            var res = CapsulePlay.Forfeit(q, data);
            var fAgain = CapsulePlay.Forfeit(q, data);
            var met = q.Capsule.Boxes[box].Met;
            Check($"Forfeit with a duel live settles it first: a loss ({res?.Wins}-{res?.Losses}) returned for the caller to count as left, its seat ({seat.Pool}) in the box's history; "
                  + "null with nothing live; the sitting is gone",
                noLive == null && res != null && res.Recorded && !res.Won && res.Losses == (Br("forfeitlive") ? 0 : 1) && res.Wins == 1 && fAgain == null
                && met.TryGetValue(seat.Pool, out var c) && c == run.Counter && q.Capsule.Active == null && q.Capsule.Live == null);
        }
        // 6. Hand-edited but well-formed sittings.
        {
            // (An earlier version's sitting: one of this build's fails its own check on any of these edits.)
            var src = CapsuleCheck.NewSave(0x7A3Bu, dp: 5000);
            CapsulePlay.Start(src, data, box, CapsulePlay.Shelf(src, data, box, 0)[0].Pool, 0);
            src = AsShipped(src, scratch);
            CapsuleCheck.QuickDeck(src, data);
            CapsuleCheck.Play(src, data, 0);
            var seatText = CapsuleCheck.SaveText(src, scratch).Split('\n').ToList();
            CapsulePlay.BeginDuel(src.Capsule, data);
            var duelText = CapsuleCheck.SaveText(src, scratch).Split('\n').ToList();
            var pileSet = new HashSet<uint>(src.Capsule.Active!.Pile.Codes);
            uint outsider = usable.SelectMany(x => x.Cards).First(c => !pileSet.Contains(c));
            Profile Load(List<string> lines, Func<List<string>, List<string>> edit)
            {
                var path = Path.Combine(scratch, $"tamper-{Guid.NewGuid():N}.txt");
                File.WriteAllText(path, string.Join("\n", edit(lines.ToList())));
                var q = Profile.Load(path)!;
                File.Delete(path);
                return q;
            }
            bool Stable(Profile q) => CapsuleCheck.SaveText(q, scratch) == CapsuleCheck.SaveText(CapsuleCheck.Reload(q, scratch), scratch);
            var rows = new List<string>();
            bool ok = true;
            void Row(string what, bool good) { ok &= good; rows.Add(what + (good ? "" : " WRONG")); }
            var noLiveLine = Load(duelText, l => l.Where(x => !x.StartsWith("capsulelive ")).ToList());
            Row("phase Duel with its capsulelive line deleted: dropped", noLiveLine.Capsule.Active == null && noLiveLine.Capsule.Live == null && Stable(noLiveLine));
            var wrongToken = Load(duelText, l => l.Select(x => x.StartsWith("capsulelive ") ? "capsulelive 1.1.0" : x).ToList());
            Row("a live token for another round: dropped", wrongToken.Capsule.Active == null && wrongToken.Capsule.Live == null && Stable(wrongToken));
            var strayLive = Load(seatText, l => l.Append($"capsulelive {src.Capsule.Live}").ToList());
            Row("a live token at the seat card (phase Seat): dropped", strayLive.Capsule.Active == null && Stable(strayLive));
            var badDeck = Load(seatText, l => l.Select(x => x.StartsWith("capsulerundeck ") ? x.Replace("capsulerundeck ", $"capsulerundeck {outsider}x1 ").Replace($" {src.Capsule.Active!.Deck!.Main.Max()}x", " 999x") : x).ToList());
            Row("a deck card not in the pile: the deck dropped, back to Build", badDeck.Capsule.Active != null && badDeck.Capsule.Active.Deck == null && badDeck.Capsule.Active.Phase == CapsulePhase.Build && Stable(badDeck));
            var fourCopies = Load(seatText, l => l.Select(x => x.StartsWith("capsulerundeck ") ? System.Text.RegularExpressions.Regex.Replace(x, @"x[123] ", "x4 ", System.Text.RegularExpressions.RegexOptions.None) : x).ToList());
            Row("more copies than pulled (x4): the deck dropped", fourCopies.Capsule.Active != null && fourCopies.Capsule.Active.Deck == null && Stable(fourCopies));
            var shortDeck = Load(seatText, l => l.Select(x => x.StartsWith("capsulerundeck ") ? "capsulerundeck " + string.Join(" ", x.Substring(15).Split(' ').Skip(3)) : x).ToList());
            Row("a Main under 40: the deck dropped", shortDeck.Capsule.Active != null && shortDeck.Capsule.Active.Deck == null && Stable(shortDeck));
            var huge = Load(seatText, l => l.Select(x => x.StartsWith("capsule ") ? "capsule 99999999999999999999 0 99999999999" : x).ToList());
            Row($"an overflowing counter: clamped ({huge.Capsule.Counter})", huge.Capsule.Counter == CapsuleState.Cap && huge.Capsule.Finished == CapsuleState.Cap && huge.Capsule.Active != null && Stable(huge));
            CapsulePlay.Forfeit(huge, data);
            var hugeRun = CapsulePlay.Start(huge, data, box, huge.Capsule.Boxes[box].Shelf[0], 0);
            Row("a payment at the cap stays at the cap", hugeRun != null && huge.Capsule.Counter == CapsuleState.Cap);
            var pastEnd = Load(seatText, l => l.Select(x => x.StartsWith("capsulerun ") ? x.Replace("round=2", "round=9").Replace("results=W ", "results=WWWWWWWW ") : x.StartsWith("capsulerunseats ") ? "capsulerunseats 1 2 3 4 5 6 7 8" : x).ToList());
            bool loadedPast = pastEnd.Capsule.Active != null;
            var pastSeat = CapsulePlay.Next(pastEnd.Capsule, data, roster);
            CapsulePlay.BeginDuel(pastEnd.Capsule, data);
            var pastRec = CapsulePlay.RecordDuel(pastEnd, data, 0, DuelEnd.Natural);
            Row("round 9 of 5 (well formed, the state alone can't see it): CapsulePlay drops it, nothing recorded, no event",
                loadedPast && pastSeat.Pool == -1 && !pastRec.Recorded && pastRec.Events.Count == 0 && pastEnd.Capsule.Active == null && pastEnd.Capsule.Finished == 0 && Stable(pastEnd));
            var longRecord = Load(seatText, l => l.Select(x => x.StartsWith("capsulerunseats ") ? x + " 47 46" : x).ToList());
            Row("more seats met than rounds played: dropped", longRecord.Capsule.Active == null && Stable(longRecord));
            const string nine = "capsulelog c2002 wins=4 level=3 played=9 best5=-";
            var highLevel = CapsuleState.Read(new[] { "capsule 9 99 9", nine });
            Row("a saved level above the last reads as the last (the level-4 cover can't be opened past the levels there are)",
                highLevel.LevelOpen == CapsuleState.MaxLevel && CapsuleState.Read(new[] { "capsule 9 3 9", nine }).LevelOpen == 3);
            if (Br("tamper")) ok = false;
            Check($"a hand-edited sitting is dropped or repaired, and re-saves stably ({string.Join("; ", rows)})", ok);

            // JAK-121: a pack line that lost (or gained) a card. The card is one the saved deck doesn't use, so only the pack's size can
            // tell; every pack of the pile, then a pile with no deck saved yet.
            bool Dropped(Profile q) => q.Capsule.Active == null && q.Capsule.Live == null && Stable(q) && q.Capsule.Counter == src.Capsule.Counter && q.Capsule.Finished == 0
                && q.Dp == src.Dp && Ledger.Net(q) == Ledger.Net(src) && q.Capsule.Boxes[box].Shelf.SequenceEqual(src.Capsule.Boxes[box].Shelf);
            List<string> EditPack(List<string> l, int k, Func<List<string>, List<string>> change)
            {
                int i = l.FindIndex(x => x.StartsWith($"capsulerunpack {k} "));
                var w = l[i].Split(' ').ToList();
                l[i] = string.Join(" ", w.Take(3).Concat(change(w.Skip(3).ToList())));
                return l;
            }
            var used = new HashSet<uint>(src.Capsule.Active!.Deck!.Main.Concat(src.Capsule.Active.Deck.Extra));
            int packs = src.Capsule.Active.Packs.Count, tried = 0, lostDropped = 0;
            for (int k = 0; k < packs; k++)
            {
                var spare = src.Capsule.Active.Packs[k].Pulls.FirstOrDefault(x => !used.Contains(x.Code));
                if (spare == null) continue;
                tried++;
                if (Dropped(Load(seatText, l => EditPack(l, k, w => { w.RemoveAt(w.FindIndex(x => x.StartsWith($"{spare.Code}@"))); return w; })))) lostDropped++;
            }
            var openText = seatText.Where(x => !x.StartsWith("capsulerundeck ") && !x.StartsWith("capsulerunseats "))
                .Select(x => x.StartsWith("capsulerun ") ? x.Replace("round=2", "round=1").Replace("results=W ", "results=- ").Replace("phase=Seat", "phase=Open").Replace("opened=12", "opened=3") : x).ToList();
            var openWhole = Load(openText, l => l);
            var openLost = Load(openText, l => EditPack(l, 7, w => w.Skip(1).ToList()));
            var gained = Load(seatText, l => EditPack(l, 0, w => w.Append(w[0]).ToList()));
            var whole = Load(seatText, l => l);
            Check($"a pack line that lost a card the deck doesn't use drops the sitting, DP and the shelf as they were ({lostDropped} of {tried} packs with a spare card), as does one with no deck saved yet "
                  + $"({openLost.Capsule.Active == null}) and one that gained a card ({gained.Capsule.Active == null}); the whole ones load ({whole.Capsule.Active?.Pile.Total} cards, {openWhole.Capsule.Active?.Pile.Total})",
                (tried >= 6 && lostDropped == tried && Dropped(openLost) && Dropped(gained) && whole.Capsule.Active != null && openWhole.Capsule.Active?.Phase == CapsulePhase.Open) != Br("packcards"));

            // JAK-121: a tape the save hasn't opened (it would pay that tape's table), and a free seat above tape 0.
            // (The open tapes are on the Log, as finishes that opened them would be.)
            Profile Tape(int open, int level, bool free) => Load(seatText, l => l.Where(x => !free || !x.StartsWith("capsulerundeposit ")).Append($"capsulelog c2004 wins=4 level=0 played={open} best5=-").Select(x =>
                x.StartsWith("capsule ") ? $"capsule {src.Capsule.Counter} {open} {open}" : x.StartsWith("capsulerun ") ? x.Replace(" level=0 ", $" level={level} ").Replace(" free=0 ", $" free={(free ? 1 : 0)} ") : x).ToList());
            var tapeRows = new (string what, int open, int level, bool free, bool kept)[]
            {
                ("tape 1 with 0 open", 0, 1, false, false), ("tape 4 with 1 open", 1, 4, false, false), ("tape 9 with 3 open", 3, 9, false, false),
                ("tape 1 with 1 open", 1, 1, false, true), ("tape 0 with 4 open", 4, 0, false, true), ("tape 4 with 4 open", 4, 4, false, true),
                ("tape 5 of a mod's six, its open level read as 4", 5, 5, false, true),
                ("a free seat on tape 1", 1, 1, true, false), ("a free seat on tape 0", 1, 0, true, true),
            };
            var tapes = tapeRows.Select(t => (t.what, t.kept, q: Tape(t.open, t.level, t.free))).ToList();
            Check($"a sitting on a tape the save hasn't opened, or free above tape 0, is dropped at load; the others are left to the data and the ledger ({string.Join("; ", tapes.Select(t => $"{t.what}: {(t.q.Capsule.Active != null ? "kept" : "dropped")}"))})",
                tapes.All(t => (t.q.Capsule.Active != null) == t.kept && Stable(t.q) && t.q.Dp == src.Dp) != Br("runtape"));
        }
        EditedRuns(ctx, data, real, roster, scratch);
        // 7. level: lines need each field exactly once; AutoBuildAllowed reads the active level's flag.
        {
            var dup = P(baseText.Replace("level: 1 | shift 50  | toss random | gus no  | autobuild yes", "level: 1 | shift 100 | shift 100 | gus no | toss random"));
            var missing = P(baseText.Replace("level: 1 | shift 50  | toss random | gus no  | autobuild yes", "level: 1 | shift 50 | toss random | gus no | gus no"));
            var q = CapsuleCheck.NewSave(0xAB1u, dp: 50000);
            q.Capsule.LevelOpen = 4;
            bool noneActive = CapsulePlay.AutoBuildAllowed(q.Capsule, data);
            CapsulePlay.Start(q, data, box, CapsulePlay.Shelf(q, data, box, 4)[0].Pool, 4);
            bool at4 = CapsulePlay.AutoBuildAllowed(q.Capsule, data);
            CapsulePlay.Forfeit(q, data);
            CapsulePlay.Start(q, data, box, q.Capsule.Boxes[box].Shelf[0], 0);
            bool at0 = CapsulePlay.AutoBuildAllowed(q.Capsule, data);
            Check($"a level: line with a field twice or missing is a Problem and the level isn't taken ({dup.Problems.Count} and {missing.Problems.Count} problems; levels {dup.Levels.Count}, {missing.Levels.Count}); "
                  + $"AutoBuildAllowed: no sitting {noneActive}, level 4 {at4}, level 0 {at0}",
                dup.Problems.Any(x => x.Contains("twice")) && missing.Problems.Any(x => x.Contains("no \"autobuild\"")) && dup.Level(1) == null && missing.Level(1) == null
                && !noneActive && !at4 && at0 != Br("levelline"));
        }

        // ---- The pay: exactly the table, nothing else ------------------------------------------------------------------
        Console.WriteLine("\nThe pay (the table, nothing else) and the count:");
        var zp = RichSave(env);
        zp.Earn(Ledger.Debug, 100000);
        zp.Capsule.LevelOpen = 4;
        var zBefore = CapsuleCheck.SaveText(zp, scratch).Split('\n').ToList();
        int zDp = zp.Dp, zTokens = zp.Tokens, zExp = zp.Exp, zDuels = zp.DuelsPlayed, zCount = zp.Collection.Total, zNext = zp.Collection.NextId;
        var zEarned = zp.DpEarned.ToDictionary(k => k.Key, k => k.Value);
        int zSpentCapsule = 0, zRound = 0, zFinish = 0, zBack = 0;
        bool zResults = true;   // every result's RoundPay / FinishPay / PrizePay / DepositBack the table's
        var seqs = new[] { "WWWWW", "LLLLL", "WLWLW", "LWLWL", "WWWWL", "CCCCC", "WWWWC", "CLWLC" };
        DuelEnd EndOf(char c) => c == 'C' ? (zSpentCapsule % 2 == 0 ? DuelEnd.Conceded : DuelEnd.Left) : c == 'L' && zSpentCapsule % 3 == 0 ? DuelEnd.TurnCap : DuelEnd.Natural;
        for (int level = 0; level < 5; level++)
            foreach (var seq in seqs)
            {
                CapsulePlay.Shelf(zp, data, box, level);
                if (CapsulePlay.Start(zp, data, box, zp.Capsule.Boxes[box].Shelf[0], level) == null) continue;
                zSpentCapsule += CapsulePlay.Entry(data, level) + CapsuleCheck.R2[level][1];
                CapsuleCheck.QuickDeck(zp, data);
                string so = "";
                foreach (var c in seq)
                {
                    CapsulePlay.BeginDuel(zp.Capsule, data);
                    if (c == 'W') { var dr = CapsulePlay.RecordDuel(zp, data, 2, DuelEnd.Natural); zResults &= dr.RoundPay + dr.FinishPay + dr.PrizePay + dr.DepositBack == 0; }   // a draw first, then the real result
                    var r = CapsuleCheck.Play(zp, data, c == 'W' ? 0 : 1, EndOf(c));
                    var before = CapsuleCheck.Table(data, level, so);
                    so += c;
                    var after = CapsuleCheck.Table(data, level, so);
                    zResults &= r.RoundPay == after.Round - before.Round && r.Played == (c != 'C');
                    if (so.Length == 5) zResults &= r.FinishPay == after.Bonus && r.PrizePay == after.Prizes && r.DepositBack == CapsuleCheck.R2[level][1];
                    else zResults &= r.FinishPay + r.PrizePay + r.DepositBack == 0;
                }
                var t = CapsuleCheck.Table(data, level, so);
                zRound += t.Round; zFinish += t.Bonus + t.Prizes; zBack += CapsuleCheck.R2[level][1];
                if (CapsulePlay.BuyFrame(zp, data, box)) zSpentCapsule += data.Rules.Frame;
            }
        // Then a sitting forfeited after a win and a duel left: the win's pay kept, the seat and deposit lost, no finish.
        CapsulePlay.Start(zp, data, box, zp.Capsule.Boxes[box].Shelf[0], 0); zSpentCapsule += 700 + 750; CapsuleCheck.QuickDeck(zp, data); CapsuleCheck.Play(zp, data, 0);
        zRound += 600;
        CapsulePlay.BeginDuel(zp.Capsule, data); var zs = CapsulePlay.SettleLive(zp, data); var zf = CapsulePlay.Forfeit(zp, data);
        zResults &= zs != null && zs.RoundPay + zs.FinishPay + zs.PrizePay + zs.DepositBack == 0 && zf == null && zp.Capsule.Active == null;
        var zAfter = CapsuleCheck.SaveText(zp, scratch).Split('\n').ToList();
        bool Allowed(string l) => l.StartsWith("capsule") || l.StartsWith("dp ") || l.StartsWith("spent capsule.") || l.StartsWith("earned capsule.");
        var zDiff = zBefore.Except(zAfter).Concat(zAfter.Except(zBefore)).Where(l => !Allowed(l)).ToList();
        if (Br("zeropay")) zDiff.Add("broken");
        int zgRound = zp.DpEarned.GetValueOrDefault(Ledger.CapsuleRound), zgFinish = zp.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish), zgBack = zp.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack);
        var zOther = zp.DpEarned.Where(e => !zEarned.ContainsKey(e.Key) && e.Key != Ledger.CapsuleRound && e.Key != Ledger.CapsuleFinish && e.Key != Ledger.CapsuleDepositBack).Select(e => e.Key).ToList();
        Check($"{zp.Capsule.Finished} whole capsules through CapsulePlay alone (levels 0-4, eight records each with W, L, TurnCap L, C conceded and left, draws, frames; then a settle and "
              + $"a forfeit) pay exactly the table's three kinds: {Ledger.CapsuleRound} {zgRound:N0} = {zRound:N0}, {Ledger.CapsuleFinish} {zgFinish:N0} = {zFinish:N0}, "
              + $"{Ledger.CapsuleDepositBack} {zgBack:N0} = {zBack:N0}, every result's own pay the table's ({zResults}); DP moved by those less the entries, deposits and frames "
              + $"({zp.Dp - zDp:N0}); no other DpEarned key, tokens, EXP, duels played, wins, losses, match wins, Library wins, loss streaks, the collection "
              + $"({zp.Collection.Total} copies, next id {zp.Collection.NextId}), the Scorebook and the calendar unchanged; the save differs only in capsule lines, dp, spent and earned capsule.*"
              + (zDiff.Count > 0 || zOther.Count > 0 ? ": " + string.Join(" | ", zDiff.Concat(zOther).Take(4)) : ""),
            zDiff.Count == 0 && zOther.Count == 0 && zgRound == zRound && zgFinish == zFinish && zgBack == zBack && zResults
            && zp.Dp - zDp == zRound + zFinish + zBack - zSpentCapsule && zEarned.All(e => zp.DpEarned.GetValueOrDefault(e.Key) == e.Value)
            && zp.Tokens == zTokens && zp.Exp == zExp && zp.DuelsPlayed == zDuels && zp.Collection.Total == zCount && zp.Collection.NextId == zNext
            && zp.Capsule.Finished == 40 && Ledger.Net(zp) == zp.Dp - Profile.StartingDp);

        // ---- The count as the app does it (spec 3.7, C10c) ------------------------------------------------------------
        CareerContext Ctx(Profile p, CapsuleSeat seat, int winner, DuelEnd end = DuelEnd.Natural) => new CareerContext
        {
            Mode = CareerMode.Capsule, End = end, Winner = winner, Reward = null, Loaner = true, DeckName = "Capsule " + box,
            Opponent = seat.Opponent.Id, MainDeck = p.Capsule.Active?.Deck?.Main.ToList() ?? new List<uint>(), Tag = false, BigEvent = false, When = new DateTime(2026, 12, 2),
        };
        var cs = env.Save(0, salt: 0xC10Cu);
        cs.LibraryOpen = true;
        cs.Earn(Ledger.Debug, 20000);
        var f = env.Drive(cs);
        CapsulePlay.Start(f.P, data, box, CapsulePlay.Shelf(f.P, data, box, 0)[0].Pool, 0);
        CapsuleCheck.QuickDeck(f.P, data);
        int Duels(Profile p) => p.Career.Totals.GetValueOrDefault("duels");
        int duels0 = Duels(f.P), today0 = f.C.DuelsToday;
        var seatC = CapsulePlay.Next(f.P.Capsule, data, roster);
        CapsulePlay.BeginDuel(f.P.Capsule, data);
        var r1 = CapsulePlay.RecordDuel(f.P, data, 0, DuelEnd.Natural);
        if (r1.Recorded) f.Duel(Ctx(f.P, seatC, 0), CalendarTest.Challenges.Big(cards), CalendarEvents.Capsule);
        int duels1 = Duels(f.P), today1 = f.C.DuelsToday;
        var r2 = CapsulePlay.RecordDuel(f.P, data, 0, DuelEnd.Natural);
        if (r2.Recorded || Br("count")) f.Duel(Ctx(f.P, seatC, 0), CalendarTest.Challenges.Big(cards), CalendarEvents.Capsule);
        int duels2 = Duels(f.P), today2 = f.C.DuelsToday;
        // Left live, then settled at load and again at the screen's opening: one loss as left, no day event.
        var seatL = CapsulePlay.Next(f.P.Capsule, data, roster);
        CapsulePlay.BeginDuel(f.P.Capsule, data);
        f.Reload();
        foreach (var attempt in new[] { "load", "screen" })
            if (CapsulePlay.SettleLive(f.P, data) is CapsuleDuelResult sr && sr.Recorded)
                f.Duel(Ctx(f.P, seatL, 1, DuelEnd.Left), null);
        int duels3 = Duels(f.P), left3 = f.P.Career.Totals.GetValueOrDefault("left"), today3 = f.C.DuelsToday;
        // A forfeit counts nothing (nothing calls the count).
        CapsulePlay.Forfeit(f.P, data);
        int duels4 = Duels(f.P);
        var deckRow = f.P.Career.Decks.TryGetValue("Capsule " + box, out var cd) ? cd : null;
        Check($"the count as the app does it (GameCalendar.Count then Accomplishments.AfterDuel, mode capsule, Reward null, loaner, deck \"Capsule {box}\", day event capsule): "
              + $"a recorded duel counts once (Scorebook duels {duels0} -> {duels1} -> {duels2}, the day's {today0} -> {today1} -> {today2}); a duel left and settled twice counts one loss as left "
              + $"(duels {duels3}, left {left3}, the day's {today3}); a forfeit counts nothing ({duels4}); repeat pay {f.P.DpEarned.GetValueOrDefault(Ledger.AccomplishRepeat)}; "
              + $"earned keys: {string.Join(", ", f.P.DpEarned.Keys.OrderBy(k => k))}",
            r1.Recorded && !r2.Recorded && duels1 == duels0 + 1 && duels2 == duels1 && today1 == today0 + 1 && today2 == today1 && duels3 == duels2 + 1 && left3 == 1
            && today3 == today2 && duels4 == duels3 && f.P.DpEarned.GetValueOrDefault(Ledger.AccomplishRepeat) == 0
            && f.P.DpEarned.Keys.All(k => k == Ledger.Debug || k.StartsWith("accomplish.") || k == Ledger.CapsuleRound) && f.P.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) == 600 && deckRow != null && deckRow.Loaner && deckRow.Duels == 2
            && f.P.Exp == 0 && f.P.DuelsPlayed == 0 && f.P.Wins.Count == 0 && f.P.Losses.Count == 0);

        try { if (Directory.Exists(scratch)) Directory.Delete(scratch, recursive: true); } catch { }
    }

    /// <summary>Part 1, stage T1: the sealed builder, the gate, the vault file, the box lines.</summary>
    public static void Part1(Context ctx)
    {
        var cards = ctx.Cards;
        var catalog = ctx.Catalog;
        var Check = ctx.Check;
        var Br = ctx.Br;

        // Real booster cards only (in a catalog set's pool, no alternate art), in id order.
        var real = new HashSet<uint>(catalog.Sets.SelectMany(s => s.Pool.Values.SelectMany(x => x)));
        var pool = cards.All.Where(c => c.Alias == 0 && real.Contains(c.Code)).OrderBy(c => c.Code).ToList();
        var byName = new Dictionary<string, CardInfo>(StringComparer.Ordinal);
        foreach (var c in pool) byName.TryAdd(c.Name, c);
        var taken = new HashSet<uint>();
        // The n lowest-id real cards matching a property, each card used by one pick only (so piles don't overlap by accident).
        List<CardInfo> Pick(int n, Func<CardInfo, bool> pred, string what)
        {
            var list = pool.Where(c => !taken.Contains(c.Code) && pred(c)).Take(n).ToList();
            if (list.Count < n) throw new InvalidOperationException($"the card data has only {list.Count} of {n} {what}");
            foreach (var c in list) taken.Add(c.Code);
            return list;
        }
        const uint NormalMonster = CardType.Monster | CardType.Normal;
        bool Spell(CardInfo c) => (c.Type & CardType.Spell) != 0;
        bool NoRitual(CardInfo c) => (c.Type & CardType.Ritual) == 0;
        bool NoFusionText(CardInfo c) => c.Text.IndexOf("Fusion Summon", StringComparison.Ordinal) < 0;
        bool Normal(CardInfo c, int lo, int hi) => c.Type == NormalMonster && c.Level >= lo && c.Level <= hi;
        var strong = Pick(30, c => Normal(c, 4, 4) && AutoDeck.Value(c) >= 18, "Level-4 Normal monsters of Value >= 18");
        var medium = Pick(20, c => Normal(c, 3, 4) && AutoDeck.Value(c) >= 10 && AutoDeck.Value(c) <= 12, "Level 3-4 Normal monsters of Value 10-12");
        var weak = Pick(10, c => Normal(c, 1, 4) && AutoDeck.Value(c) <= 7, "Level 1-4 Normal monsters of Value <= 7");
        var tribute = Pick(5, c => Normal(c, 5, 6) && AutoDeck.Value(c) >= 10, "Level 5-6 Normal monsters of Value >= 10");
        var plain = Pick(10, c => Spell(c) && NoRitual(c) && NoFusionText(c) && AutoDeck.Value(c) == 8, "Spells with no role (Value 8)");
        var role = Pick(12, c => (Spell(c) || (c.Type & CardType.Trap) != 0) && NoRitual(c) && NoFusionText(c) && AutoDeck.Value(c) >= 15 && AutoDeck.Value(c) <= 17,
            "Spells or Traps of Value 15-17");
        Console.WriteLine($"\nPiles from the card data: {strong.Count} strong, {medium.Count} medium, {weak.Count} weak, {tribute.Count} tribute Normal monsters; "
                          + $"{plain.Count} plain and {role.Count} role spells/traps.");

        Collection Pile(IEnumerable<(CardInfo card, int n)> parts, bool reverse = false)
        {
            var list = parts.SelectMany(p => Enumerable.Repeat(p.card.Code, p.n)).ToList();
            if (reverse) list.Reverse();
            var pile = new Collection();
            foreach (var code in list) pile.Add(code, Rarity.Common);
            return pile;
        }
        IEnumerable<(CardInfo, int)> Each(IEnumerable<CardInfo> list, int n) => list.Select(c => (c, n));
        List<uint> Cards(Collection pile) => pile.Codes.SelectMany(c => Enumerable.Repeat(c, pile.Count(c))).ToList();
        int MonstersIn(Deck d) => d.Main.Count(c => (cards.Get(c)?.Type & CardType.Monster) != 0);
        var outside = new List<string>();
        // Every deck the test builds: nothing outside the pile, never over what it holds or 3, no token, Extra only Extra Deck monsters.
        List<string> Audit(Deck d, Collection pile, string label)
        {
            var found = new List<string>();
            foreach (var g in d.Main.Concat(d.Extra).GroupBy(c => c))
                if (g.Count() > Math.Min(pile.Count(g.Key), Collection.DeckCopies) || (cards.Get(g.Key)?.Type & CardType.Token) != 0)
                    found.Add($"{label}: {g.Key} x{g.Count()} (pile {pile.Count(g.Key)})");
            foreach (var e in d.Extra.Distinct())
                if (cards.Get(e) is not CardInfo ei || !ei.IsExtraDeckMonster) found.Add($"{label}: {e} in the Extra Deck is not an Extra Deck monster");
            if (d.Extra.Count > 15) found.Add($"{label}: Extra {d.Extra.Count}");
            return found;
        }
        Deck Build(Collection pile, AutoDeck.SealedOptions? o = null, string label = "")
        {
            var d = AutoDeck.BuildSealed(pile, cards, "capsule test", o).Deck;
            outside.AddRange(Audit(d, pile, label));
            return d;
        }
        uint fake = 1;
        while (cards.Get(fake) != null) fake++;
        bool Same(Deck a, Deck b) => a.Main.SequenceEqual(b.Main) && a.Extra.SequenceEqual(b.Extra);

        // ---- 1. The sealed builder -----------------------------------------------------------------------------------------
        Console.WriteLine("\nThe sealed builder (CAPSULE-LEVEL section 7, CAPSULE-BUILD-SPEC 3.1):");
        (Collection pile, List<(uint code, Rarity rarity)> pulls) Real(uint year, params string[] sets)
        {
            var pulls = new List<(uint, Rarity)>();
            int k = 0;
            foreach (var code in sets)
            {
                var set = catalog.Find(code) ?? throw new InvalidOperationException($"set {code} is not in the pack catalog");
                for (int n = 0; n < 4; n++, k++)
                    foreach (var pull in PackCatalog.Open(set, new Random((int)(Hash.Mix(0xCAFEu, year, (uint)k) & 0x7FFFFFFF))))
                        pulls.Add((pull.Code, pull.Rarity));
            }
            var pile = new Collection();
            foreach (var (c, r) in pulls) pile.Add(c, r);
            return (pile, pulls);
        }
        var (p2002, pulls2002) = Real(2002, "LOB", "MRD", "MRL");
        var (p2020, pulls2020) = Real(2020, "ETCO", "ROTD", "PHRA");
        var rev2002 = new Collection();
        foreach (var (c, r) in Enumerable.Reverse(pulls2002)) rev2002.Add(c, r);
        var d2002 = Build(p2002, label: "c2002");
        var d2002b = Build(p2002, label: "c2002 again");
        var d2002r = Build(rev2002, label: "c2002 reversed");
        var d2020 = Build(p2020, label: "c2020");
        var d2020b = Build(p2020, label: "c2020 again");
        if (Br("determinism")) d2002r.Main.Reverse();
        Check($"the same pile gives the same deck twice, and in reverse order of adding (c2002 and c2020 real packs: {pulls2002.Count} and {pulls2020.Count} pulls)",
            Same(d2002, d2002b) && Same(d2002, d2002r) && Same(d2020, d2020b));
        int links = pulls2020.Count(p => (cards.Get(p.code)?.Type & CardType.Link) != 0), pends = pulls2020.Count(p => (cards.Get(p.code)?.Type & CardType.Pendulum) != 0);
        var realAudit = Audit(d2002, p2002, "c2002").Concat(Audit(d2020, p2020, "c2020")).ToList();
        int realOutside = AutoDeck.Gate(Cards(p2002), d2002, cards).Outside + AutoDeck.Gate(Cards(p2020), d2020, cards).Outside;
        Check($"real packs build: c2002 Main {d2002.Main.Count} ({MonstersIn(d2002)} monsters) Extra {d2002.Extra.Count}; c2020 Main {d2020.Main.Count} "
              + $"({MonstersIn(d2020)} monsters) Extra {d2020.Extra.Count}, its pile holding {links} Link and {pends} Pendulum pulls; every card in the pile and within "
              + $"its count, the Extra only Extra Deck monsters ({realAudit.Count} faults), the gate's outside count {realOutside}",
            links > 0 && pends > 0 && d2002.Main.Count == 40 && d2020.Main.Count == 40 && realAudit.Count == 0 && realOutside == 0);
        int sizeWant = Br("size") ? 41 : 40;
        Check($"a 108-card pile gives a Main of exactly 40 and an Extra of at most 15 ({d2002.Main.Count}/{d2002.Extra.Count}, {d2020.Main.Count}/{d2020.Extra.Count})",
            pulls2002.Count == 108 && d2002.Main.Count == sizeWant && d2020.Main.Count == sizeWant && d2002.Extra.Count <= 15 && d2020.Extra.Count <= 15);
        var plainA = AutoDeck.Build(p2002, Ygo.Engine.DeckBuilding.Banlist.None, cards).Deck;
        var plainB = AutoDeck.Build(rev2002, Ygo.Engine.DeckBuilding.Banlist.None, cards).Deck;
        var plainC = AutoDeck.Build(p2002, Ygo.Engine.DeckBuilding.Banlist.None, cards).Deck;
        Check($"AutoDeck.Build on the same pile still gives 40 cards and the same deck twice ({plainA.Main.Count}, Extra {plainA.Extra.Count})",
            plainA.Main.Count == sizeWant && Same(plainA, plainC) && plainB.Main.Count == 40);

        // Copies: 5 held of one card, 2 of another.
        var five = strong[0];
        var two = strong[1];
        var copiesPile = new Collection();
        copiesPile.Add(five.Code, Rarity.Common, 3);
        copiesPile.Add(five.Code, Rarity.Rare, 2);
        copiesPile.Add(two.Code, Rarity.Common, 2);
        foreach (var c in medium.Take(15)) copiesPile.Add(c.Code, Rarity.Common, 3);
        var dCopies = Build(copiesPile, label: "copies");
        int nFive = dCopies.Main.Count(c => c == five.Code), nTwo = dCopies.Main.Count(c => c == two.Code);
        Check($"a pile holding 5 of a card (really held: {copiesPile.Count(five.Code)}) plays 3 of it, and a card held twice plays 2 ({nFive}, {nTwo})",
            copiesPile.Count(five.Code) == 5 && nFive == (Br("copies") ? 4 : 3) && nTwo == 2);

        // 39 playable cards: a Main of 39.
        var p39 = Pile(Each(strong.Take(13), 3));
        var d39 = Build(p39, label: "39");
        var g39 = AutoDeck.Gate(Cards(p39), d39, cards);
        Check($"a pile of 39 cards gives a Main of 39 and the gate fails with \"main 39\" ({d39.Main.Count}; {string.Join(", ", g39.Fails)})",
            d39.Main.Count == (Br("size") ? 40 : 39) && !g39.Ok && g39.Fails.Contains("main 39"));
        var pSpells = Pile(Each(plain, 3).Concat(Each(role.Take(5), 3)));
        var dSpells = Build(pSpells, label: "spells");
        var gSpells = AutoDeck.Gate(Cards(pSpells), dSpells, cards);
        Check($"a pile of spells and traps only builds a Main of {dSpells.Main.Count} and fails the gate on monsters ({string.Join(", ", gSpells.Fails)})",
            dSpells.Main.Count == 40 && !gSpells.Ok && gSpells.Fails.Contains("monsters 0") && gSpells.Fails.Contains("low monsters 0"));
        var pMon = Pile(Each(strong.Take(20), 3));
        var dMon = Build(pMon, label: "monsters");
        var gMon = AutoDeck.Gate(Cards(pMon), dMon, cards);
        Check($"a pile of monsters only builds 40 monsters; the gate says {(gMon.Ok ? "ok" : string.Join(", ", gMon.Fails))}",
            dMon.Main.Count == 40 && MonstersIn(dMon) == 40);
        var dEmpty = Build(new Collection(), label: "empty");
        var gEmpty = AutoDeck.Gate(new List<uint>(), dEmpty, cards);
        Check($"an empty pile gives an empty deck without throwing (gate: {string.Join(", ", gEmpty.Fails)})", dEmpty.Main.Count == 0 && dEmpty.Extra.Count == 0 && !gEmpty.Ok);

        // Rules 3 and 4 can leave the Main short of a pile of 40+: 11 Level 1-4 Normals and 20 different Level 5-6 Normals x 3.
        var big = Pick(20, c => Normal(c, 5, 6), "Level 5-6 Normal monsters");
        var pShort = Pile(Each(strong.Take(11), 1).Concat(Each(big, 3)));
        Deck? dShort = null;
        string shortThrew = "";
        try { dShort = Build(pShort, label: "short"); } catch (Exception e) { shortThrew = e.GetType().Name; }
        var gShort = dShort == null ? null : AutoDeck.Gate(Cards(pShort), dShort, cards);
        Check($"the tribute floor and caps can leave the Main short ({pShort.Total} cards, 11 no-tribute: Main {dShort?.Main.Count}{shortThrew}); the gate fails on main "
              + $"({(gShort == null ? "-" : string.Join(", ", gShort.Fails))})",
            shortThrew.Length == 0 && dShort != null && dShort.Main.Count < 40 && gShort != null && gShort.Fails.Contains($"main {dShort.Main.Count}") != Br("size"));
        // A token and an id the card data doesn't know: skipped.
        var token = cards.All.Where(c => c.Alias == 0 && (c.Type & CardType.Token) != 0).OrderBy(c => c.Code).First();
        var pOdd = Pile(Each(strong.Take(13), 3));
        pOdd.Add(token.Code, Rarity.Common, 3);
        pOdd.Add(fake, Rarity.Common, 3);
        Deck? dOdd = null;
        string oddThrew = "";
        try { dOdd = Build(pOdd, label: "token and unknown id"); } catch (Exception e) { oddThrew = e.GetType().Name; }
        Check($"a pile holding a token ({token.Code}) and an unknown id ({fake}) builds without them ({dOdd?.Main.Count} cards{oddThrew})",
            oddThrew.Length == 0 && dOdd != null && dOdd.Main.Count == 39 && !dOdd.Main.Contains(token.Code) && !dOdd.Main.Contains(fake) && !dOdd.Extra.Contains(fake));

        // Rituals: pairs from the card data (either card quotes the other's name).
        bool Pair(CardInfo s, CardInfo m) => s.Text.Contains("\"" + m.Name + "\"") || m.Text.Contains("\"" + s.Name + "\"");
        var ritualSpells = pool.Where(c => Spell(c) && !NoRitual(c)).ToList();
        var ritualMon = pool.Where(c => (c.Type & CardType.Monster) != 0 && !NoRitual(c) && c.Attack >= 2500
                                         && ritualSpells.Any(s => Pair(s, c))).First();
        var ritualSpell = ritualSpells.First(s => Pair(s, ritualMon));
        var loneSpell = ritualSpells.First(s => !Pair(s, ritualMon));
        var pLone = Pile(Each(strong.Take(13), 3).Append((loneSpell, 1)));
        var dLone = Build(pLone, label: "lone ritual spell");
        Check($"a lone Ritual Spell never enters (13 x 3 monsters and one Ritual Spell: Main {dLone.Main.Count}, the spell {dLone.Main.Count(c => c == loneSpell.Code)})",
            dLone.Main.Count == 39 && !dLone.Main.Contains(loneSpell.Code) && !Br("ritual"));
        var pPair = Pile(Each(medium, 2).Append((ritualMon, 2)).Append((ritualSpell, 1)));
        var dPair = Build(pPair, label: "ritual pair");
        var pNoSpell = Pile(Each(medium, 2).Append((ritualMon, 2)));
        var dNoSpell = Build(pNoSpell, label: "ritual monster alone");
        int pm = dPair.Main.Count(c => c == ritualMon.Code), ps = dPair.Main.Count(c => c == ritualSpell.Code);
        Check($"a Ritual pair enters together or not at all (2 monsters, 1 spell: {pm} and {ps} in the Main; without the spell, {dNoSpell.Main.Count(c => c == ritualMon.Code)} monsters; "
              + $"dead Ritual cards {AutoDeck.Gate(Cards(pPair), dPair, cards).DeadRituals})",
            pm == 1 && ps == (Br("ritual") ? 0 : 1) && !dNoSpell.Main.Contains(ritualMon.Code) && AutoDeck.Gate(Cards(pPair), dPair, cards).DeadRituals == 0);

        // Fusions: one whose material line names two Level 1-4 Normal monsters, with a "Fusion Summon 1 Fusion Monster" spell.
        List<string> Named(CardInfo f) => Regex.Matches(f.Text.TrimStart().Split('\n')[0], "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        var poly = pool.First(c => Spell(c) && NoRitual(c) && c.Text.Contains("Fusion Summon 1 Fusion Monster"));
        var fusions = pool.Where(c => (c.Type & CardType.Fusion) != 0).ToList();
        var fusion = fusions.First(f => Named(f) is var n && n.Count == 2 && n[0] != n[1]
                                        && n.All(x => byName.TryGetValue(x, out var m) && Normal(m, 1, 4) && !taken.Contains(m.Code)));
        var mats = Named(fusion).Select(x => byName[x]).ToList();
        var fillers = strong.Where(c => !mats.Contains(c)).Take(13).ToList();
        var fusion2 = fusions.First(f => f != fusion && Named(f) is var n && n.Count >= 1 && n.All(byName.ContainsKey)
                                         && n.All(x => !mats.Any(m => m.Name == x) && !fillers.Any(m => m.Name == x)));
        var generic = fusions.First(f => Named(f).Count == 0);
        // 36 + 1 fillers, 2 materials, the spell: exactly 40 Main Deck cards.
        var fusionParts = Each(fillers.Take(12), 3).Append((fillers[12], 1)).Concat(Each(mats, 1)).Append((fusion, 1)).Append((fusion2, 1)).Append((generic, 1)).ToList();
        var dFusion = Build(Pile(fusionParts.Append((poly, 1))), label: "fusion");
        var dNoPoly = Build(Pile(fusionParts.Append((strong[13], 1))), label: "fusion without its spell");
        Check($"a Fusion with its spell and named materials enters the Extra; one whose materials are missing, a generic one, and the same Fusion without the spell stay out "
              + $"(Extra {dFusion.Extra.Count}: {string.Join(" ", dFusion.Extra)}; without the spell {dNoPoly.Extra.Count})",
            dFusion.Main.Contains(poly.Code) && dFusion.Extra.Contains(fusion.Code) && !dFusion.Extra.Contains(fusion2.Code) && !dFusion.Extra.Contains(generic.Code)
            && dNoPoly.Extra.Count == (Br("fusion") ? 1 : 0));
        var dPolyAlone = Build(Pile(Each(strong.Take(13), 3).Append((poly, 1)).Append((fusion2, 1))), label: "fusion spell with no target");
        Check($"a Fusion spell with no summonable target never enters (Main {dPolyAlone.Main.Count}, the spell {dPolyAlone.Main.Count(c => c == poly.Code)})",
            dPolyAlone.Main.Count == 39 && !dPolyAlone.Main.Contains(poly.Code) && !Br("fusion"));
        // The spell over 40 medium monsters (20 x 2), with a Fusion whose named materials the pile lacks. Step 1's material check keeps
        // it out; with that check gone the Extra-time check and the redo still would, so this row catches only both gone together.
        bool InPile(IEnumerable<CardInfo> pileCards, string name) => pileCards.Any(c => c.Name == name);
        var fusionNoMats = fusions.First(f => Named(f) is var n && n.Count >= 1 && n.All(byName.ContainsKey) && !n.Any(x => InPile(medium, x)));
        var dNoMats = Build(Pile(Each(medium, 2).Append((poly, 1)).Append((fusionNoMats, 1))), label: "fusion spell, materials missing");
        Check($"a Fusion spell whose only Fusion lacks its named materials in the pile stays out over 40 other cards (Main {dNoMats.Main.Count}, "
              + $"the spell {dNoMats.Main.Count(c => c == poly.Code)}, its score {AutoDeck.Value(poly) + 9:0} against medium {medium.Max(AutoDeck.Value):0} + 4)",
            dNoMats.Main.Count == 40 && !dNoMats.Main.Contains(poly.Code) && dNoMats.Extra.Count == 0 && !Br("fusion"));
        // The spell, its Fusion and the Fusion's materials all in the pile, but the materials too weak to make the Main: the first fill
        // takes the spell, the Extra can't take the Fusion, and the redo drops the spell and refills to 40.
        bool WeakMain(CardInfo m) => (m.Type & CardType.Monster) != 0 && !m.IsExtraDeckMonster && NoRitual(m) && AutoDeck.Value(m) <= 9 && !medium.Contains(m);
        var fusionWeak = fusions.First(f => Named(f) is var n && n.Count >= 1 && n.All(x => byName.TryGetValue(x, out var m) && WeakMain(m)));
        var weakMats = Named(fusionWeak).GroupBy(x => x).Select(g => (byName[g.Key], g.Count())).ToList();
        var dWeak = Build(Pile(Each(medium, 2).Concat(weakMats).Append((poly, 1)).Append((fusionWeak, 1))), label: "fusion, weak materials");
        Check($"a Fusion spell whose Fusion's materials don't make the Main is dropped and the Main refilled to 40 (Main {dWeak.Main.Count}, the spell "
              + $"{dWeak.Main.Count(c => c == poly.Code)}, materials {string.Join(",", weakMats.Select(m => $"{m.Item1.Code}:{AutoDeck.Value(m.Item1):0}"))}, Extra {dWeak.Extra.Count})",
            dWeak.Main.Count == 40 && !dWeak.Main.Contains(poly.Code) && !dWeak.Extra.Contains(fusionWeak.Code) && !Br("fusion"));

        // Ties go to the lower id: two archetype-less Normal monsters of one Level, ATK and DEF, and 39 better cards; one slot left.
        var twin = pool.Where(c => !taken.Contains(c.Code) && Normal(c, 1, 4) && c.Setcodes.All(s => s == 0) && AutoDeck.Value(c) < 15)
            .GroupBy(c => (c.Level, c.Attack, c.Defense)).Where(g => g.Count() >= 2).OrderBy(g => g.Min(c => c.Code)).First().OrderBy(c => c.Code).Take(2).ToList();
        var dTie = Build(Pile(Each(strong.Take(13), 3).Append((twin[1], 1)).Append((twin[0], 1))), label: "tie");
        Check($"a tie for the last slot goes to the lower id ({twin[0].Code} and {twin[1].Code}, Level {twin[0].Level} {twin[0].Attack}/{twin[0].Defense}: "
              + $"{(dTie.Main.Contains(twin[0].Code) ? "the lower" : "")}{(dTie.Main.Contains(twin[1].Code) ? " the higher" : "")} in the Main of {dTie.Main.Count})",
            dTie.Main.Count == 40 && dTie.Main.Contains(twin[Br("determinism") ? 1 : 0].Code) && !dTie.Main.Contains(twin[Br("determinism") ? 0 : 1].Code));

        // Synchro, Xyz, Link (sealed-2: read from the material line, its first line). Real Extra Deck cards picked by the shape
        // of that line; Mains hand-made from real cards, each pile exactly 40 Main Deck cards so every one of them plays.
        string Line(CardInfo e)
        {
            var t = e.Text;
            int at = t.IndexOf("[ Monster Effect ]", StringComparison.Ordinal);
            if (at >= 0) t = t.Substring(at + "[ Monster Effect ]".Length);
            return t.TrimStart().Split('\n')[0].TrimEnd('\r');
        }
        CardInfo ExtraWith(uint type, string pattern, string what) =>
            pool.FirstOrDefault(c => (c.Type & type) != 0 && Regex.IsMatch(Line(c), pattern)) ?? throw new InvalidOperationException($"the card data has no {what}");
        // The monsters given, then plain spells to 40, then the Extra Deck cards.
        Collection Forty(IEnumerable<(CardInfo card, int n)> monsters, params CardInfo[] extra)
        {
            var parts = monsters.ToList();
            int left = 40 - parts.Sum(p => p.n);
            for (int i = 0; left > 0; i++) { int k = Math.Min(3, left); parts.Add((plain[i], k)); left -= k; }
            return Pile(parts.Concat(extra.Select(e => (e, 1))));
        }
        string Kept(Deck d, CardInfo e) => d.Extra.Contains(e.Code) ? "in" : "out";

        // Synchro: one Tuner is enough when its Level and 1-3 of the Main's Level-4 non-Tuners sum to the Synchro's; two Tuners
        // are not when no sum does (sealed-1 asked for 2 Tuners and no sum).
        var tunerPool = pool.Where(c => !taken.Contains(c.Code) && c.Type == (CardType.Monster | CardType.Effect | 0x1000u) && c.Level >= 1 && c.Level <= 4).ToList();
        bool Reach(int need) => need == 4 || need == 8 || need == 12;   // 1-3 Level-4 non-Tuners
        var synCase = pool.Where(c => (c.Type & CardType.Synchro) != 0 && Regex.IsMatch(Line(c), "^1 Tuner \\+ 1(\\+| or more) non-Tuner monsters$"))
            .Select(s => (s, a: tunerPool.FirstOrDefault(t => Reach((int)s.Level - (int)t.Level)),
                          bc: tunerPool.Where(t => !Reach((int)s.Level - (int)t.Level)).Take(2).ToList()))
            .First(x => x.a != null && x.bc.Count == 2);
        var synchro = synCase.s;
        foreach (var t in synCase.bc.Append(synCase.a!)) taken.Add(t.Code);
        var dSyn1 = Build(Forty(Each(strong.Take(14), 1).Append((synCase.a!, 1)), synchro), label: "synchro 1 tuner");
        var dSyn2 = Build(Forty(Each(strong.Take(14), 1).Concat(Each(synCase.bc, 1)), synchro), label: "synchro 2 tuners");
        Check($"a Level-{synchro.Level} Synchro (\"1 Tuner + 1+ non-Tuner\") enters with one Level-{synCase.a!.Level} Tuner and 14 Level-4 non-Tuners, "
              + $"and stays out with two Tuners of Levels {string.Join(" and ", synCase.bc.Select(t => t.Level))} that reach no sum ({Kept(dSyn1, synchro)}, {Kept(dSyn2, synchro)})",
            dSyn1.Extra.Contains(synchro.Code) != Br("synchro") && !dSyn2.Extra.Contains(synchro.Code));

        // Xyz: exactly the line's count of no-tribute monsters of its Level (Levels 1-3, so the Level-4 fillers never count).
        var xyz2 = ExtraWith(CardType.Xyz, "^2\\+? Level [1-3] monsters$", "Xyz of \"2 Level 1-3 monsters\"");
        var lv2 = Pick(2, c => Normal(c, (int)xyz2.Level, (int)xyz2.Level), $"Level-{xyz2.Level} Normal monsters");
        var dXyz1 = Build(Forty(Each(strong.Take(15), 1).Append((lv2[0], 1)), xyz2), label: "xyz 1");
        var dXyz2 = Build(Forty(Each(strong.Take(15), 1).Concat(Each(lv2, 1)), xyz2), label: "xyz 2");
        Check($"a Rank-{xyz2.Level} Xyz (\"{Line(xyz2)}\") stays out with 1 Level-{xyz2.Level} monster in the Main and enters with 2 ({Kept(dXyz1, xyz2)}, {Kept(dXyz2, xyz2)})",
            !dXyz1.Extra.Contains(xyz2.Code) && dXyz2.Extra.Contains(xyz2.Code) != Br("xyz"));
        var xyz3 = ExtraWith(CardType.Xyz, "^3 Level [1-3] monsters$", "Xyz of \"3 Level 1-3 monsters\"");
        var lv3 = Pick(3, c => Normal(c, (int)xyz3.Level, (int)xyz3.Level), $"Level-{xyz3.Level} Normal monsters");
        var dXyz32 = Build(Forty(Each(strong.Take(15), 1).Concat(Each(lv3.Take(2), 1)), xyz3), label: "xyz 3 at 2");
        var dXyz33 = Build(Forty(Each(strong.Take(15), 1).Concat(Each(lv3, 1)), xyz3), label: "xyz 3 at 3");
        Check($"a Rank-{xyz3.Level} Xyz whose line asks for 3 (\"{Line(xyz3)}\") stays out at 2 and enters at 3 ({Kept(dXyz32, xyz3)}, {Kept(dXyz33, xyz3)})",
            !dXyz32.Extra.Contains(xyz3.Code) != Br("xyz") && dXyz33.Extra.Contains(xyz3.Code));

        // Link, generic line: 16+ Main monsters, as before.
        var link = ExtraWith(CardType.Link, "^2\\+? monsters$", "Link of \"2 monsters\"");
        var dLink15 = Build(Pile(Each(strong.Take(15), 1).Concat(Each(plain.Take(8), 3)).Append((plain[8], 1)).Append((link, 1))), label: "link 15");
        var dLink16 = Build(Pile(Each(strong.Take(16), 1).Concat(Each(plain.Take(8), 3)).Append((link, 1))), label: "link 16");
        Check($"a Link with a generic line (\"{Line(link)}\") stays out below 16 Main monsters and enters at 16 ({MonstersIn(dLink15)}: {dLink15.Extra.Count}; {MonstersIn(dLink16)}: {dLink16.Extra.Count})",
            MonstersIn(dLink15) == 15 && !dLink15.Extra.Contains(link.Code) && MonstersIn(dLink16) == 16 && dLink16.Extra.Contains(link.Code) != Br("extra"));
        // Link naming an archetype or card: out without a monster whose name holds it, in with one (or the line's count of them).
        bool Holds(string name, string q) => Regex.IsMatch(name, "(^|[^A-Za-z0-9])" + Regex.Escape(q) + "($|[^A-Za-z0-9])");
        var named = pool.Where(c => (c.Type & CardType.Link) != 0 && Regex.Match(Line(c), "^([12]) \"([^\"]+)\" monsters?$") is var m && m.Success
                                    && !strong.Take(16).Any(s => Holds(s.Name, m.Groups[2].Value)))
            .Select(c => (link: c, need: int.Parse(Regex.Match(Line(c), "^([12])").Value), q: Regex.Match(Line(c), "\"([^\"]+)\"").Groups[1].Value))
            .Select(x => (x.link, x.need, x.q, member: pool.FirstOrDefault(c => !taken.Contains(c.Code) && (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster
                                                                             && NoRitual(c) && c.Level >= 1 && c.Level <= 4 && Holds(c.Name, x.q))))
            .First(x => x.member != null);
        taken.Add(named.member!.Code);
        var dNamed0 = Build(Forty(Each(strong.Take(16), 1).Append((strong[16], named.need)), named.link), label: "link named, none");
        var dNamed1 = Build(Forty(Each(strong.Take(16), 1).Append((named.member, named.need)), named.link), label: "link named");
        Check($"a Link naming \"{named.q}\" (\"{Line(named.link)}\") stays out over 16+ Main monsters with none, and enters with {named.need} {named.member.Code} "
              + $"({Kept(dNamed0, named.link)}, {Kept(dNamed1, named.link)})",
            !dNamed0.Extra.Contains(named.link.Code) != Br("link") && dNamed1.Extra.Contains(named.link.Code));
        // Link needing "including a <Attribute> monster": out with none of that Attribute, in with one.
        var attrLink = ExtraWith(CardType.Link, "^2\\+? monsters, including an? (EARTH|WATER|FIRE|WIND|LIGHT|DARK) monster$", "Link of \"2 monsters, including an <Attribute> monster\"");
        var attrName = Regex.Match(Line(attrLink), "(EARTH|WATER|FIRE|WIND|LIGHT|DARK)").Value;
        uint attrBit = Ygo.Engine.Interactive.DuelText.Attributes.First(a => a.name == attrName).bit;
        var others = Pick(17, c => Normal(c, 1, 4) && (c.Attribute & attrBit) == 0, $"Level 1-4 Normal monsters not {attrName}");
        var ofAttr = Pick(1, c => Normal(c, 1, 4) && (c.Attribute & attrBit) != 0, $"Level 1-4 {attrName} Normal monsters")[0];
        var dAttr0 = Build(Forty(Each(others, 1), attrLink), label: "link attribute, none");
        var dAttr1 = Build(Forty(Each(others.Take(16), 1).Append((ofAttr, 1)), attrLink), label: "link attribute");
        Check($"a Link needing a {attrName} monster (\"{Line(attrLink)}\") stays out over 17 Main monsters of other Attributes and enters with one {attrName} "
              + $"({Kept(dAttr0, attrLink)}, {Kept(dAttr1, attrLink)})",
            !dAttr0.Extra.Contains(attrLink.Code) != Br("link") && dAttr1.Extra.Contains(attrLink.Code));
        // Link whose line has a requirement the reader can't check: out even over 16+ Main monsters (sealed-1 let it in).
        var odd = ExtraWith(CardType.Link, "^2\\+? monsters .*Special Summoned", "Link whose materials must be Special Summoned");
        var dOdd16 = Build(Forty(Each(strong.Take(20), 1), odd), label: "link unprovable");
        Check($"a Link whose line the reader can't check (\"{Line(odd)}\") stays out over {MonstersIn(dOdd16)} Main monsters ({Kept(dOdd16, odd)})",
            dOdd16.Extra.Contains(odd.Code) == Br("link"));

        // After the review (T2b): more of the reader's rules, each on a real card picked by its line's shape (from all cards
        // when no booster card has that shape), or named by id where the review named one.
        var allCards = cards.All.Where(c => c.Alias == 0).OrderBy(c => c.Code).ToList();
        CardInfo ExtraAny(uint type, string pattern, string what, Func<CardInfo, bool>? also = null) =>
            pool.Concat(allCards).FirstOrDefault(c => (c.Type & type) != 0 && Regex.IsMatch(Line(c), pattern) && (also == null || also(c)))
            ?? throw new InvalidOperationException($"the card data has no {what}");
        bool NoCondition(CardInfo c) => !Regex.IsMatch(c.Text, "Cannot be [A-Za-z ]*Summoned[^.]*unless|Must be Special|Must first be|materials? must");
        var tunersLeft = pool.Where(c => !taken.Contains(c.Code) && c.Type == (CardType.Monster | CardType.Effect | 0x1000u) && c.Level >= 1 && c.Level <= 4).ToList();
        var genericSyn = pool.Where(c => (c.Type & CardType.Synchro) != 0 && NoCondition(c) && Regex.IsMatch(Line(c), "^1 Tuner \\+ 1(\\+| or more) non-Tuner monsters$")).ToList();

        // A summoning condition after the line keeps the card out: a "1 Effect Monster" Link that "Cannot be Link Summoned
        // unless ..." (id 2815176) over 17 Effect monsters, against an "N Effect Monsters" Link with no condition (the only other
        // "1 Effect Monster" Link has the same condition).
        var effects = Pick(17, c => c.Type == (CardType.Monster | CardType.Effect) && c.Level >= 1 && c.Level <= 4, "Level 1-4 Effect monsters (no Tuner)");
        var condLink = cards.Get(2815176) ?? throw new InvalidOperationException("the card data has no 2815176");
        var plainLink = ExtraAny(CardType.Link, "^[12] Effect Monsters?$", "Link of \"1-2 Effect Monsters\" with no condition", NoCondition);
        var dCond = Build(Forty(Each(effects, 1), condLink, plainLink), label: "link with a summoning condition");
        Check($"a Link with a summoning condition after its line ({condLink.Code}, \"{Line(condLink)}\" then \"Cannot be Link Summoned unless\") stays out over 17 Effect monsters; "
              + $"{plainLink.Code}, \"{Line(plainLink)}\" with no condition, enters ({Kept(dCond, condLink)}, {Kept(dCond, plainLink)})",
            dCond.Extra.Contains(condLink.Code) == Br("link") && dCond.Extra.Contains(plainLink.Code));
        // ...and a Synchro whose materials "must be the same Attribute" (id 41659072, Level 8) out of a Main that sums its Level
        // (a Level-4 Tuner and Level-4 non-Tuners), against a Level-8 Synchro of the same line with no condition.
        var condSyn = cards.Get(41659072) ?? throw new InvalidOperationException("the card data has no 41659072");
        var plainSyn8 = genericSyn.First(c => c.Level == condSyn.Level);
        var tuner4 = tunersLeft.First(t => t.Level == 4);
        taken.Add(tuner4.Code);
        var dCondSyn = Build(Forty(Each(strong.Take(14), 1).Append((tuner4, 1)), condSyn, plainSyn8), label: "synchro with a materials condition");
        Check($"a Synchro whose text says its materials must share an Attribute ({condSyn.Code}, Level {condSyn.Level}) stays out of a Main with a Level-4 Tuner "
              + $"and Level-4 non-Tuners; {plainSyn8.Code}, Level {plainSyn8.Level} with no condition, enters ({Kept(dCondSyn, condSyn)}, {Kept(dCondSyn, plainSyn8)})",
            dCondSyn.Extra.Contains(condSyn.Code) == Br("synchro") && dCondSyn.Extra.Contains(plainSyn8.Code));

        // A Tuner is never a non-Tuner: two Tuners whose Levels add up to the Synchro's, and no sum with the Level-4 non-Tuners.
        var twoTuners = genericSyn.SelectMany(s => tunersLeft.SelectMany(a => tunersLeft.Where(b => b.Code > a.Code)
                .Where(b => a.Level + b.Level == s.Level && !Reach((int)s.Level - (int)a.Level) && !Reach((int)s.Level - (int)b.Level))
                .Select(b => (s, a, b)))).First();
        var dTwoTuners = Build(Forty(Each(strong.Take(14), 1).Append((twoTuners.a, 1)).Append((twoTuners.b, 1)), twoTuners.s), label: "synchro tuner as non-tuner");
        Check($"a Tuner is not counted as a non-Tuner: a Level-{twoTuners.s.Level} Synchro stays out with Tuners of Levels {twoTuners.a.Level} and {twoTuners.b.Level} "
              + $"and only Level-4 non-Tuners ({Kept(dTwoTuners, twoTuners.s)})",
            dTwoTuners.Extra.Contains(twoTuners.s.Code) == Br("synchro"));

        // Tribute monsters are not materials: an Xyz whose two fitting monsters are Level 5-6, and a Synchro whose only fitting
        // non-Tuner is a Level 5-6 monster.
        var xyzTrib = ExtraAny(CardType.Xyz, "^2 Level [56] monsters$", "Xyz of \"2 Level 5-6 monsters\"", NoCondition);
        var tribMats = Pick(2, c => Normal(c, (int)xyzTrib.Level, (int)xyzTrib.Level), $"Level-{xyzTrib.Level} Normal monsters");
        var dXyzTrib = Build(Forty(Each(strong.Take(14), 1).Concat(Each(tribMats, 1)), xyzTrib), label: "xyz tribute materials");
        Check($"a Rank-{xyzTrib.Level} Xyz (\"{Line(xyzTrib)}\") stays out with 2 Level-{xyzTrib.Level} monsters in the Main, which need a tribute "
              + $"({dXyzTrib.Main.Count(c => tribMats.Any(t => t.Code == c))} of them in the Main; {Kept(dXyzTrib, xyzTrib)})",
            dXyzTrib.Main.Count(c => tribMats.Any(t => t.Code == c)) == 2 && dXyzTrib.Extra.Contains(xyzTrib.Code) == Br("xyz"));
        var bigNormals = pool.Where(c => !taken.Contains(c.Code) && Normal(c, 5, 6)).ToList();
        var synTrib = genericSyn.SelectMany(s => tunersLeft.Where(a => !Reach((int)s.Level - (int)a.Level))
                .SelectMany(a => bigNormals.Where(t => a.Level + t.Level == s.Level).Take(1).Select(t => (s, a, t)))).First();
        var dSynTrib = Build(Forty(Each(strong.Take(14), 1).Append((synTrib.a, 1)).Append((synTrib.t, 1)), synTrib.s), label: "synchro tribute non-tuner");
        Check($"a Level-{synTrib.s.Level} Synchro stays out when its only fitting non-Tuner (Level {synTrib.t.Level}, with a Level-{synTrib.a.Level} Tuner) needs a tribute "
              + $"(in the Main: {dSynTrib.Main.Contains(synTrib.t.Code)}; {Kept(dSynTrib, synTrib.s)})",
            dSynTrib.Main.Contains(synTrib.t.Code) && dSynTrib.Extra.Contains(synTrib.s.Code) == Br("synchro"));

        // "with different names": three copies of one fitting card are not enough, three different ones are.
        var diffLink = ExtraAny(CardType.Link, "^([2-9])\\+? [A-Z][A-Za-z-]+ monsters with different names$", "Link of \"N <Type> monsters with different names\"", NoCondition);
        var diffRace = Ygo.Engine.Interactive.DuelText.Races.First(r => Line(diffLink).Contains(" " + r.name + " monsters")).bit;
        int diffNeed = int.Parse(Line(diffLink).Substring(0, 1));
        var diffFill = Pick(16, c => Normal(c, 1, 4) && (c.Race & diffRace) == 0, "Level 1-4 Normal monsters of another Type");
        var diffMats = Pick(diffNeed, c => Normal(c, 1, 4) && (c.Race & diffRace) != 0, $"Level 1-4 Normal monsters of Type {diffRace:x}");
        var dDiffSame = Build(Forty(Each(diffFill, 1).Append((diffMats[0], diffNeed)), diffLink), label: "link different names, one card");
        var dDiffMany = Build(Forty(Each(diffFill, 1).Concat(Each(diffMats, 1)), diffLink), label: "link different names");
        Check($"\"{Line(diffLink)}\" ({diffLink.Code}): {diffNeed} copies of one fitting card are not enough, {diffNeed} different ones are ({Kept(dDiffSame, diffLink)}, {Kept(dDiffMany, diffLink)})",
            dDiffSame.Extra.Contains(diffLink.Code) == Br("link") && dDiffMany.Extra.Contains(diffLink.Code));

        // A quoted name matches whole words only: a Main monster whose longer word starts with it doesn't fit (a real pair; a
        // quoted name ending in a letter, so not a "Gem-" style prefix).
        bool Prefixed(string name, string q) => Regex.IsMatch(name, "(^|[^A-Za-z0-9])" + Regex.Escape(q) + "[A-Za-z0-9]") && !Holds(name, q);
        var prefix = pool.Concat(allCards).Where(c => (c.Type & (CardType.Xyz | CardType.Link)) != 0 && NoCondition(c))
            .Select(c => (e: c, m: Regex.Match(Line(c), (c.Type & CardType.Xyz) != 0 ? "^2\\+? Level ([1-4]) \"([^\"]+)\" monsters$" : "^([12])\\+? \"([^\"]+)\" monsters?$")))
            .Where(x => x.m.Success && char.IsLetter(x.m.Groups[2].Value[^1]) && !strong.Take(16).Any(s => s.Name.Contains(x.m.Groups[2].Value)))
            .Select(x => (x.e, q: x.m.Groups[2].Value, member: pool.FirstOrDefault(c => !taken.Contains(c.Code) && (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster && NoRitual(c)
                && c.Level >= 1 && c.Level <= 4 && ((x.e.Type & CardType.Xyz) == 0 || c.Level == uint.Parse(x.m.Groups[1].Value)) && Prefixed(c.Name, x.m.Groups[2].Value))))
            .First(x => x.member != null);
        var dPrefix = Build(Forty(Each(strong.Take(16), 1).Append((prefix.member!, 3)), prefix.e), label: "whole-word name");
        Check($"\"{prefix.q}\" ({prefix.e.Code}, \"{Line(prefix.e)}\") does not match \"{prefix.member!.Name}\": 3 of it and 16 others leave it out ({Kept(dPrefix, prefix.e)})",
            dPrefix.Extra.Contains(prefix.e.Code) == Br("link"));

        // "including a \"<name>\" monster": out without one, in with one.
        var incLink = pool.Concat(allCards).Where(c => (c.Type & CardType.Link) != 0 && NoCondition(c))
            .Select(c => (e: c, m: Regex.Match(Line(c), "^2\\+? monsters, including an? \"([^\"]+)\" monster$")))
            .Where(x => x.m.Success && !strong.Take(16).Any(s => s.Name.Contains(x.m.Groups[1].Value)))
            .Select(x => (x.e, q: x.m.Groups[1].Value, member: pool.FirstOrDefault(c => !taken.Contains(c.Code) && (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster
                && NoRitual(c) && c.Level >= 1 && c.Level <= 4 && Holds(c.Name, x.m.Groups[1].Value))))
            .First(x => x.member != null);
        taken.Add(incLink.member!.Code);
        var dInc0 = Build(Forty(Each(strong.Take(16), 1), incLink.e), label: "link including name, none");
        var dInc1 = Build(Forty(Each(strong.Take(16), 1).Append((incLink.member, 1)), incLink.e), label: "link including name");
        Check($"\"{Line(incLink.e)}\" ({incLink.e.Code}): out over 16 monsters with no \"{incLink.q}\", in with one ({Kept(dInc0, incLink.e)}, {Kept(dInc1, incLink.e)})",
            dInc0.Extra.Contains(incLink.e.Code) == Br("link") && dInc1.Extra.Contains(incLink.e.Code));

        // A Type list ("A, B, and/or C" or "A and/or B"): a monster of the last Type counts as well as one of the first.
        var listLink = ExtraAny(CardType.Link, "^2 [A-Z][A-Za-z -]+(, [A-Z][A-Za-z -]+)*,? and/or [A-Z][A-Za-z -]+ monsters$", "Link of \"2 <Type> and/or <Type> monsters\"", NoCondition);
        var listNames = Regex.Split(Line(listLink).Substring(2, Line(listLink).Length - 2 - " monsters".Length), ",? and/or |, ");
        ulong RaceOf(string n) => Ygo.Engine.Interactive.DuelText.Races.First(r => r.name == n).bit;
        ulong listBits = listNames.Aggregate(0UL, (acc, n) => acc | RaceOf(n));
        var listFill = Pick(16, c => Normal(c, 1, 4) && (c.Race & listBits) == 0, "Level 1-4 Normal monsters outside the Type list");
        var firstOf = Pick(1, c => (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster && NoRitual(c) && c.Level >= 1 && c.Level <= 4 && (c.Race & RaceOf(listNames[0])) != 0, listNames[0])[0];
        var lastOf = Pick(1, c => (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster && NoRitual(c) && c.Level >= 1 && c.Level <= 4 && (c.Race & RaceOf(listNames[^1])) != 0, listNames[^1])[0];
        var dList1 = Build(Forty(Each(listFill, 1).Append((firstOf, 1)), listLink), label: "link type list, one");
        var dList2 = Build(Forty(Each(listFill, 1).Append((firstOf, 1)).Append((lastOf, 1)), listLink), label: "link type list");
        Check($"\"{Line(listLink)}\" ({listLink.Code}): out with one {listNames[0]} monster, in with one {listNames[0]} and one {listNames[^1]} ({Kept(dList1, listLink)}, {Kept(dList2, listLink)})",
            !dList1.Extra.Contains(listLink.Code) && dList2.Extra.Contains(listLink.Code) != Br("link"));

        // The tribute floor.
        bool HasTribute(Deck d) => d.Main.Any(c => tribute.Any(t => t.Code == c));
        var dTrib11 = Build(Pile(Each(strong.Take(11), 1).Concat(Each(tribute.Take(3), 1)).Concat(Each(plain, 3))), label: "tribute 11");
        var dTrib12 = Build(Pile(Each(strong.Take(12), 1).Concat(Each(tribute.Take(3), 1)).Concat(Each(plain, 3))), label: "tribute 12");
        Check($"no tribute monster below 12 no-tribute monsters (11: {dTrib11.Main.Count(c => tribute.Any(t => t.Code == c))} tributes; "
              + $"12: {dTrib12.Main.Count(c => tribute.Any(t => t.Code == c))})",
            !HasTribute(dTrib11) && HasTribute(dTrib12) != Br("tribute"));

        // The monster target and the soft ceiling.
        var pTarget = Pile(Each(weak, 3).Concat(Each(role, 3)));
        int m14 = MonstersIn(Build(pTarget, new AutoDeck.SealedOptions { MonsterTarget = 14 }, "target 14"));
        int m18 = MonstersIn(Build(pTarget, null, "target default"));
        int m22 = MonstersIn(Build(pTarget, new AutoDeck.SealedOptions { MonsterTarget = 22 }, "target 22"));
        Check($"MonsterTarget sets the monster count when spells outscore the monsters (14 / default / 22: {m14} / {m18} / {m22})",
            m14 == 14 && m18 == (Br("target") ? 17 : 18) && m22 == 22);
        // 30 monsters of Value >= 18 outscore every role spell (15-17): all 30 play unless the ceiling holds them to 24.
        var pCeil = Pile(Each(strong, 1).Concat(Each(role.Take(6), 3)));
        int cOff = MonstersIn(Build(pCeil, null, "ceiling off")), cOn = MonstersIn(Build(pCeil, new AutoDeck.SealedOptions { SoftCeiling = true }, "ceiling on"));
        Check($"SoftCeiling holds the Main to 24 monsters when the pile has 16+ spells/traps with a role ({cOff} off, {cOn} on)", cOff > 24 && cOn == (Br("target") ? 25 : 24));

        // ---- 2. The gate --------------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe buildable gate (CAPSULE-LEVEL section 2; one rule broken at a time):");
        void GateRow(string what, Collection pile, Deck deck, string[] want)
        {
            var g = AutoDeck.Gate(Cards(pile), deck, cards);
            if (Br("gate") && want.Length > 0) want = new[] { want[0] + "0" };
            Check($"{what}: {(g.Ok ? "ok" : string.Join(", ", g.Fails))} (main {g.Main}, monsters {g.Monsters}, low {g.LowMonsters}, playable {g.Playable}, dead ritual {g.DeadRituals})",
                g.Ok == (want.Length == 0) && g.Fails.SequenceEqual(want));
        }
        var pGood = Pile(Each(strong.Take(15), 3));
        GateRow("a good pile passes", pGood, Build(pGood, label: "good"), Array.Empty<string>());
        GateRow("rule 1 alone: a Main of 39", pGood, new Deck { Main = Cards(pGood).Take(39).ToList() }, new[] { "main 39" });
        var pR2 = Pile(Each(strong.Take(15), 1).Concat(Each(role.Take(9), 3)));
        GateRow("rule 2 alone: 15 monsters", pR2, Build(pR2, label: "rule 2"), new[] { "monsters 15" });
        var pR2b = Pile(Each(strong.Take(12), 1).Concat(Each(tribute, 1)).Concat(Each(role.Take(9), 3)));
        GateRow("rule 2 alone: 12 low monsters (5 tributes)", pR2b, Build(pR2b, label: "rule 2 low"), new[] { "low monsters 12" });
        var pR3 = Pile(Each(strong.Take(13), 1).Concat(Each(weak, 1)).Concat(Each(plain.Take(7), 3)));
        GateRow("rule 3 alone: 13 playable cards", pR3, Build(pR3, label: "rule 3"), new[] { "playable 13" });
        // The 3-copy cap decides it: 13 playable cards x 3 and 2 more copies of one (41 copies, 39 counted).
        var pCap = Pile(Each(strong.Take(13), 3).Append((strong[0], 2)));
        GateRow("the playable count caps copies at 3 (13 x 3 + 2 more of one)", pCap, Build(pCap, label: "cap"), new[] { "main 39", "playable 39" });
        var pR4 = Pile(Each(strong.Take(15), 3).Append((loneSpell, 1)));
        var dR4 = Build(pGood, label: "rule 4");
        dR4.Main[39] = loneSpell.Code;
        GateRow("rule 4 alone: a Ritual Spell with no monster in the Main", pR4, dR4, new[] { "dead ritual 1" });
        var dForeign = Build(pGood, label: "foreign");
        dForeign.Main[0] = strong[20].Code; // a real monster the pile doesn't hold
        GateRow("rule 1's \"from the pool\" alone: a deck with one card not in the pile", pGood, dForeign, new[] { "outside 1" });
        if (Br("outside"))
        {
            // Real state: a built deck with a foreign card, through the same audit as every deck above.
            var broken = d2002.Clone();
            broken.Main[0] = fake;
            outside.AddRange(Audit(broken, p2002, "c2002 with a foreign card"));
        }
        Check($"no deck card outside its pile, over what the pile holds or over 3, and no token, over every deck built above ({outside.Count}: {string.Join("; ", outside.Take(3))})",
            outside.Count == 0);

        // ---- 3. The vault file -------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe vault file (CAPSULE-BUILD-SPEC 3.2):");
        var mix2002 = new List<(string, int)> { ("LOB", 4), ("MRD", 4), ("MRL", 4) };
        var text = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 1);
        var again = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 1);
        var other = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 2);
        var vault = CapsuleVault.Parse(text, c => cards.Get(c) != null);
        foreach (var pr in vault.Problems) Console.WriteLine($"    problem: {pr}");
        Check($"the fixture vault (c2002, 6 pools) parses with no problems ({vault.Problems.Count}), {vault.Pools.Count} pools, none disabled, all rated, marked \"fit fixture\"",
            vault.Problems.Count == 0 && vault.Pools.Count == 6 && vault.Pools.All(p => !p.Disabled && p.Rated) && vault.RatedStamp.Contains("fit fixture")
            && vault.Made.Contains("builder " + AutoDeck.SealedVersion));
        var written = vault.Write();
        Check($"Write(Parse(text)) gives the text back byte for byte ({written.Length} and {text.Length} chars), with no \\r",
            written == (Br("roundtrip") ? text + "\n" : text) && !text.Contains('\r') && CapsuleVault.Parse(written).Write() == written);
        if (Br("fixture"))
        {
            // Real state: one byte of the second text changed.
            int at = again.IndexOf("@Common", StringComparison.Ordinal);
            again = again.Substring(0, at - 1) + (again[at - 1] == '0' ? '1' : '0') + again.Substring(at);
        }
        Check("the same arguments give the same text, another seed another text", text == again && text != other);
        var v0 = vault.Pools[0];
        Check($"Cards holds 108 ids for 12 packs ({v0.Cards.Count()}); AsRated carries the pool's numbers ({v0.AsRated.Slug} {v0.AsRated.Elo} {v0.AsRated.FirstPct}/{v0.AsRated.SecondPct} {v0.AsRated.Turns})",
            v0.Packs.Count == 12 && v0.Cards.Count() == 108 && v0.AsRated.Slug == "capsule:c2002:0" && v0.AsRated.Elo == v0.Elo && v0.AsRated.Turns == v0.Turns
            && v0.AsRated.FirstPct == v0.FirstPct && v0.AsRated.SecondPct == v0.SecondPct && v0.Deck.Main.Count == 40);
        var t48 = System.Diagnostics.Stopwatch.StartNew();
        var text48 = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002);
        var v48 = CapsuleVault.Parse(text48, c => cards.Get(c) != null);
        Check($"a 48-pool fixture is Playable ({v48.Pools.Count} pools, {v48.Problems.Count} problems, Elo {v48.MinElo}-{v48.MaxElo}, edge {v48.SecondEdge:0.000}, "
              + $"{t48.Elapsed.TotalSeconds:F1} s; made: {v48.Made}); the 6-pool one is not (MinPools {CapsuleVault.MinPools})",
            v48.Playable != Br("fixture") && !vault.Playable && v48.Problems.Count == 0 && v48.MinElo <= v48.MaxElo && vault.MinElo <= vault.MaxElo && v48.MinElo < v48.MaxElo
            && CapsuleVault.Parse(text48).Write() == text48);

        // Each loader rule, by editing the fixture's text: a Problems line naming the pool, that pool disabled and no other, never a throw.
        var lines = text.Split('\n').ToList();
        int LineOf(string prefix) => lines.FindIndex(l => l.StartsWith(prefix, StringComparison.Ordinal));
        string Edited(Action<List<string>> edit) { var l = new List<string>(lines); edit(l); return string.Join("\n", l); }
        List<uint> PoolCards(int i) => vault.Pools[i].Cards.ToList();
        void Rule(string what, string edited, int[] disabled, string problem, Func<uint, bool>? exists = null, int pools = 6, string[]? kept = null)
        {
            CapsuleVault? v = null;
            string threw = "";
            try { v = CapsuleVault.Parse(edited, exists ?? (c => cards.Get(c) != null)); } catch (Exception e) { threw = e.GetType().Name; }
            var want = Br("problems") && disabled.Length > 0 ? disabled.Select(d => d + 1).ToArray() : disabled;
            var off = v?.Pools.Where(p => p.Disabled).Select(p => p.Index).OrderBy(x => x).ToArray() ?? Array.Empty<int>();
            var named = v?.Problems.Where(p => p.Contains(problem)).ToList() ?? new List<string>();
            bool namesPool = disabled.All(d => named.Any(p => p.StartsWith($"pool {d}:", StringComparison.Ordinal)));
            // kept: lines Write must give back as read (a disabled pool is never repaired on a rewrite).
            string writeThrew = "";
            var back = new HashSet<string>();
            try { if (v != null) back = new HashSet<string>(v.Write().Split('\n')); } catch (Exception e) { writeThrew = e.GetType().Name; }
            bool keptOk = kept == null || kept.All(back.Contains);
            Check($"{what}: {(threw.Length > 0 ? "threw " + threw : named.FirstOrDefault() ?? "no problem line")}; disabled [{string.Join(",", off)}]"
                  + (kept != null ? $"; Write gives its lines back as read: {(keptOk ? "yes" : "no")}" : "") + (writeThrew.Length > 0 ? $"; Write threw {writeThrew}" : ""),
                threw.Length == 0 && writeThrew.Length == 0 && v != null && named.Count > 0 && namesPool && off.SequenceEqual(want) && v.Pools.Count == pools && keptOk);
        }
        // An unknown id: a pull of pool 1 its deck doesn't play.
        var notPlayed = PoolCards(1).First(c => !vault.Pools[1].Deck.Main.Contains(c) && !vault.Pools[1].Deck.Extra.Contains(c));
        int packOf = vault.Pools[1].Packs.FindIndex(p => p.Pulls.Any(x => x.Code == notPlayed));
        Rule("an unknown card id", Edited(l => { int at = l.FindIndex(x => x.StartsWith($"pack 1.{packOf}: ")); l[at] = Regex.Replace(l[at], $" {notPlayed}@", $" {fake}@"); }),
            new[] { 1 }, "unknown card id");
        Rule("a pack with 8 pulls", Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 2.11: ")); l[at] = l[at].Substring(0, l[at].LastIndexOf(' ')); }), new[] { 2 }, "has 8 pulls");
        var foreign = PoolCards(0).First(c => !PoolCards(3).Contains(c));
        Rule("a deck with a card not in its packs", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 3: ")); l[at] = l[at].Replace("deck 3: ", $"deck 3: {foreign}x1 "); }),
            new[] { 3 }, "not drawn from its packs");
        var pulled4 = PoolCards(4).GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var main4 = vault.Pools[4].Deck.Main.GroupBy(c => c).First(g => pulled4[g.Key] == g.Count());
        Rule("a deck with more copies than pulled", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 4: ")); l[at] = Regex.Replace(l[at], $"\\b{main4.Key}x{main4.Count()}\\b", $"{main4.Key}x{main4.Count() + 1}"); }),
            new[] { 4 }, "not drawn from its packs");
        var main5 = vault.Pools[5].Deck.Main.GroupBy(c => c).First();
        Rule("a Main of 39", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 5: ")); l[at] = Regex.Replace(l[at], $"\\b{main5.Key}x{main5.Count()}( |$)", main5.Count() == 1 ? "" : $"{main5.Key}x{main5.Count() - 1} "); }),
            new[] { 5 }, "Main Deck 39");
        Rule("an Extra of 16 (by text)", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 0: ")); l[at] = l[at].Substring(0, l[at].IndexOf('|')) + "| " + string.Join(" ", PoolCards(0).Take(16).Select(c => c + "x1")); }),
            new[] { 0 }, "Extra Deck 16");
        Rule("an elo line with no deck line", Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("deck 1: ")))), new[] { 1 }, "elo line with no deck line");
        Rule("a pool with no elo line in a rated vault", Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("elo 2: ")))), new[] { 2 }, "no elo line");
        Rule("a pack index given twice", Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 3.5: ")); l.Insert(at + 1, l[at]); }), new[] { 3 }, "given twice");
        Rule("a pool's deck line given twice", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 4: ")); l.Insert(at + 1, l[at]); }), new[] { 4 }, "a second deck line");
        Rule("a pool whose packs don't match the mix", Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 5.0: ")); l[at] = l[at].Replace("pack 5.0: LOB ", "pack 5.0: MRD "); }),
            new[] { 5 }, "don't match the box's mix");
        Rule("a pool's line that can't be read", Edited(l => { int at = l.FindIndex(x => x.StartsWith("deck 2: ")); l[at] = "deck 2: 12xx | ?"; }), new[] { 2 }, "can't read");
        Rule("a garbage line (named by its line number, no pool disabled)", Edited(l => l.Insert(LineOf("made: ") + 1, "this is not a vault line")), Array.Empty<int>(), "can't read");
        var noRated = Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("rated: "))));
        Rule("elo lines with no rated: line (no pool disabled)", noRated, Array.Empty<int>(), "no rated: line");
        Check("... and that vault is not Playable, nor a 48-pool one without its rated: line",
            !CapsuleVault.Parse(noRated).Playable && !CapsuleVault.Parse(string.Join("\n", text48.Split('\n').Where(x => !x.StartsWith("rated: ")))).Playable != Br("problems"));
        Rule("no box: line (no pool disabled)", Edited(l => l.RemoveAt(l.FindIndex(x => x.StartsWith("box: ")))), Array.Empty<int>(), "no box line");
        Rule("an elo line given twice", Edited(l => { int at = l.FindIndex(x => x.StartsWith("elo 1: ")); l.Insert(at + 1, l[at]); }), new[] { 1 }, "a second elo line");
        Rule("a pack line for a pool with no deck and no elo line", Edited(l => l.Add("pack 9.0: " + l[l.FindIndex(x => x.StartsWith("pack 0.0: "))].Substring("pack 0.0: ".Length))),
            new[] { 9 }, "pack lines with no deck line", pools: 7);
        // Over 3 alone: pool 3's packs made to hold 4 of a card its deck plays, and the deck playing all 4.
        var x3 = vault.Pools[3].Deck.Main.GroupBy(c => c).OrderBy(g => g.Key).First();
        var deck3 = new HashSet<uint>(vault.Pools[3].Deck.Main.Concat(vault.Pools[3].Deck.Extra));
        Rule("a deck playing 4 of a card pulled 4 times (over 3 alone)", Edited(l =>
            {
                int need = 4 - PoolCards(3).Count(c => c == x3.Key);
                for (int i = 0; i < l.Count && need > 0; i++)
                {
                    if (!l[i].StartsWith("pack 3.")) continue;
                    var tokens = l[i].Split(' ');
                    for (int t = 2; t < tokens.Length && need > 0; t++)
                        if (uint.TryParse(tokens[t].Split('@')[0], out var c) && !deck3.Contains(c)) { tokens[t] = $"{x3.Key}@Common"; need--; }
                    l[i] = string.Join(" ", tokens);
                }
                int at = l.FindIndex(x => x.StartsWith("deck 3: "));
                l[at] = Regex.Replace(l[at], $"\\b{x3.Key}x{x3.Count()}\\b", $"{x3.Key}x4");
            }), new[] { 3 }, "(over 3)");
        string EloEdited(int pool, Func<string, string> edit, out string line)
        {
            var l = new List<string>(lines);
            int at = l.FindIndex(x => x.StartsWith($"elo {pool}: "));
            line = l[at] = edit(l[at]);
            return string.Join("\n", l);
        }
        var overflow = EloEdited(0, x => Regex.Replace(x, "games [0-9]+$", "games 99999999999"), out var overflowLine);
        Rule("an elo line with an overflowing number", overflow, new[] { 0 }, "can't read", kept: new[] { overflowLine });
        var arabic = EloEdited(1, x => Regex.Replace(x, "^elo 1: -?[0-9]+", "elo 1: ١٥٠٠"), out var arabicLine);
        Rule("an elo line with non-ASCII digits", arabic, new[] { 1 }, "can't read", kept: new[] { arabicLine });
        var hugeBox = Edited(l => l[l.FindIndex(x => x.StartsWith("box: "))] = "box: c2002 | 2002 | LOB:2000000000,MRD:4,MRL:4");
        Rule("a box line with a huge pack count (no throw, no pool disabled)", hugeBox, Array.Empty<int>(), "can't read the box line");
        string boxesThrew = "";
        int hugeBoxes = -1;
        try { hugeBoxes = CapsuleVault.Boxes(hugeBox + "\nbox: c1 | 1 | LOB:2000000000,MRD:2000000000\n").Count; } catch (Exception e) { boxesThrew = e.GetType().Name; }
        Check($"Boxes skips a huge pack count without throwing ({hugeBoxes} boxes{boxesThrew})", boxesThrew.Length == 0 && hugeBoxes == 0);

        // More round trips: an unrated vault, a vault with no pool, and the fixture under a comma-decimal culture.
        var unrated = string.Join("\n", lines.Where(x => !x.StartsWith("rated: ") && !x.StartsWith("elo ")));
        var vUnrated = CapsuleVault.Parse(unrated);
        var empty = new CapsuleVault { Box = "c2002", Years = "2002", Made = $"{CapsuleFixtures.Date} seed 1 builder {AutoDeck.SealedVersion} pools 0 rejected 0" };
        empty.Mix.AddRange(mix2002);
        var emptyText = empty.Write();
        var vEmpty = CapsuleVault.Parse(emptyText);
        Check($"an unrated vault and a vault with no pool round-trip byte for byte ({vUnrated.Problems.Count} and {vEmpty.Problems.Count} problems; {vUnrated.Pools.Count(p => p.Rated)} rated)",
            vUnrated.Problems.Count == 0 && vUnrated.Pools.Count == 6 && vUnrated.Pools.All(p => !p.Rated && !p.Disabled) && vUnrated.Write() == (Br("roundtrip") ? unrated + "\n" : unrated)
            && vEmpty.Problems.Count == 0 && vEmpty.Pools.Count == 0 && vEmpty.Write() == emptyText && !vUnrated.Playable);
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        string deText, deRound;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            deText = CapsuleFixtures.VaultText(cards, catalog, "c2002", mix2002, pools: 6, seed: 1);
            deRound = CapsuleVault.Parse(deText).Write();
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
        Check($"under de-DE the fixture text and its round trip are byte-identical to the invariant run ({deText.Length} chars)", deText == text && deRound == text);

        // A vault whose decks have an Extra Deck (c2020): the Main | Extra separator and the Extra read back.
        var text2020 = CapsuleFixtures.VaultText(cards, catalog, "c2020", new List<(string, int)> { ("ETCO", 4), ("ROTD", 4), ("PHRA", 4) }, pools: 3, seed: 1);
        var v2020 = CapsuleVault.Parse(text2020, c => cards.Get(c) != null);
        bool extrasMatch = text2020.Split('\n').Where(l => l.StartsWith("deck ")).All(l =>
        {
            try
            {
                int i = int.Parse(l.Substring(5, l.IndexOf(':') - 5));
                var written = l.Substring(l.IndexOf('|') + 1).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .SelectMany(t => Enumerable.Repeat(uint.Parse(t.Split('x')[0]), int.Parse(t.Split('x')[1]))).OrderBy(c => c);
                return v2020.Pools.Single(p => p.Index == i).Deck.Extra.OrderBy(c => c).SequenceEqual(written);
            }
            catch (FormatException) { return false; } // a deck line not in the spec's form
        });
        Check($"a c2020 fixture (3 pools, Extras {string.Join("/", v2020.Pools.Select(p => p.Deck.Extra.Count))}) parses with no problems ({v2020.Problems.Count}), "
              + "each Extra as written, and round-trips byte for byte",
            v2020.Problems.Count == 0 && v2020.Pools.Count == 3 && v2020.Pools.Any(p => p.Deck.Extra.Count > 0) && extrasMatch
            && v2020.Write() == (Br("roundtrip") ? text2020 + "\n" : text2020));

        // The exact line format (spec 3.2), from a one-pool vault built by hand with fixed numbers.
        var handPulls = strong.Take(9).Select((c, k) => new VaultPull { Code = c.Code, Rarity = k == 8 ? Rarity.SuperRare : Rarity.Common }).ToList();
        uint a = strong[0].Code, b = strong[1].Code;
        var hand = new CapsuleVault { Box = "c2002", Years = "2002", Made = "2026-12-10 seed 2002 builder sealed-1 pools 1 rejected 0", RatedStamp = "2026-12-11 6768 duels skilled seed 1 fit bt-1" };
        hand.Mix.Add(("LOB", 1));
        var handPool = new VaultPool
        {
            Index = 0, Rated = true, Elo = 1534.4, Se = 21.2, HalfA = 1541.3, HalfB = 1525.6, FirstPct = 55.4, SecondPct = 47.6, Turns = 13.84, Games = 282,
            Deck = new Deck { Main = new List<uint> { b, a, b }, Extra = new List<uint> { fusion.Code } },
        };
        handPool.Packs.Add(new VaultPack { Set = "LOB", Pulls = handPulls });
        hand.Add(handPool);
        var handLines = hand.Write().Split('\n').Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
        var (lo, hi) = a < b ? (a, b) : (b, a);
        var wantLines = new List<string>
        {
            "box: c2002 | 2002 | LOB:1",
            "made: 2026-12-10 seed 2002 builder sealed-1 pools 1 rejected 0",
            "rated: 2026-12-11 6768 duels skilled seed 1 fit bt-1",
            "pack 0.0: LOB " + string.Join(" ", handPulls.Select(p => $"{p.Code}@{p.Rarity}")),
            $"deck 0: {lo}x{(lo == a ? 1 : 2)} {hi}x{(hi == a ? 1 : 2)} | {fusion.Code}x1",
            Br("roundtrip") ? "elo 0: 1534.4" : "elo 0: 1534 se 21 halves 1541/1526 first 55 second 48 turns 13.8 games 282",
        };
        Check($"a hand-built vault writes the spec's exact lines ({string.Join(" / ", handLines.Skip(4))})", handLines.SequenceEqual(wantLines));

        var broken8 = CapsuleVault.Parse(Edited(l => { int at = l.FindIndex(x => x.StartsWith("pack 2.11: ")); l[at] = l[at].Substring(0, l[at].LastIndexOf(' ')); }));
        var rewritten = broken8.Write();
        var short8 = lines[LineOf("pack 2.11: ")];
        short8 = short8.Substring(0, short8.LastIndexOf(' '));
        Check($"a disabled pool survives Write as read (its short pack line kept; {CapsuleVault.Parse(rewritten).Pools.Count(p => p.Disabled)} disabled after a re-read)",
            rewritten.Split('\n').Contains(short8) != Br("roundtrip") && CapsuleVault.Parse(rewritten).Pools.Single(p => p.Index == 2).Disabled
            && CapsuleVault.Parse(rewritten).Pools.Count == 6 && CapsuleVault.Parse(rewritten).Write() == rewritten);
        var missing = CapsuleVault.Load(Path.Combine(ctx.Root, "build", "capsule-t1", "no-such-vault-" + Guid.NewGuid().ToString("N") + ".txt"));
        Check($"Load on a missing path gives an empty vault with one problem ({missing.Problems.FirstOrDefault()})",
            missing.Pools.Count == 0 && missing.Problems.Count == (Br("problems") ? 2 : 1) && !missing.Playable);

        // ---- 4. The box lines --------------------------------------------------------------------------------------------
        Console.WriteLine("\nThe box lines (campaign/capsules.txt, CAPSULE-BUILD-SPEC 3.3):");
        var capsulesPath = Path.Combine(ctx.Root, "campaign", "capsules.txt");
        var capsules = File.ReadAllText(capsulesPath);
        var boxes = CapsuleVault.Boxes(capsules);
        var wantIds = new[] { "c2002", "c2004", "c2007", "c2008", "c2010", "c2012", "c2017", "c2020" };
        if (Br("boxes")) wantIds = wantIds.Reverse().ToArray();
        var missingSets = boxes.SelectMany(b => b.mix).Where(m => catalog.Find(m.set) == null).Select(m => m.set).ToList();
        Check($"the eight boxes in order, three sets of 4 packs each, every set in the pack catalog ({string.Join("; ", boxes.Select(b => $"{b.id} {b.years} {string.Join(",", b.mix.Select(m => m.set + ":" + m.packs))}"))})",
            boxes.Select(b => b.id).SequenceEqual(wantIds) && boxes.All(b => b.mix.Count == 3 && b.mix.All(m => m.packs == 4) && b.years == b.id.Substring(1))
            && missingSets.Count == 0);
        var shipsWrong = capsules.Split('\n').Where(l => l.StartsWith("box:"))
            .Where(l => l.Contains("| ships yes") != CapsuleCheck.HasShippedVault(ctx.Root, l.Substring(5).Split('|')[0].Trim(), c => ctx.Cards.Get(c) != null)).ToList();
        Check($"capsules.txt has no \\r, starts with a comment, and a box line says ships yes exactly when campaign/capsule-vault/<box>.txt loads and is rated"
              + (shipsWrong.Count > 0 ? ": wrong on " + string.Join(", ", shipsWrong.Select(l => l.Substring(5).Split('|')[0].Trim())) : ""),
            !capsules.Contains('\r') && capsules.StartsWith("#") && shipsWrong.Count == 0);
        var withBad = capsules + "box: broken | | LOB:x\nbox: c1999 1999 LOB:4\nbox: c9999 | 1999 | LOB:4\n";
        var badBoxes = CapsuleVault.Boxes(withBad);
        Check($"a box line that can't be read is skipped ({badBoxes.Count} boxes from 8 good, 2 bad and 1 more good line)",
            badBoxes.Count == (Br("boxes") ? 11 : 9) && badBoxes.Last().id == "c9999");
    }

    /// <summary>Opens tapes as finished capsules would: the open level, and as many finishes on the Log of a box the fixture doesn't ship.</summary>
    private static void OpenTapes(Profile p, int level)
    {
        p.Capsule.LevelOpen = level;
        p.Capsule.Finished += level;
        p.Capsule.Boxes["c2004"] = new CapsuleBoxState { BestWins = 4, Played = level };
    }

    /// <summary>
    /// The save as v0.3.0 would have it (JAK-121), its sitting just begun: that version's seed for it, and no "paid=" or "check=".
    /// </summary>
    private static Profile AsShipped(Profile p, string scratch)
    {
        var a = p.Capsule.Active!;
        if (a.Results.Length > 0) throw new InvalidOperationException("only a sitting with no round played: the seed picks the seats");
        uint seed = Hash.Mix(Hash.Mix(p.Collection.Salt, Capsules.Salt, CardUnlocks.StableHash(a.Box)), (uint)a.Pool, (uint)p.Capsule.Boxes[a.Box].Played);
        var text = System.Text.RegularExpressions.Regex.Replace(CapsuleCheck.SaveText(p, scratch), "(\ncapsulerun [^\n]*) paid=[0-9]+ check=[0-9a-f]{8}(?=\r?\n)", "$1").Replace($" seed={a.Seed:x8} ", $" seed={seed:x8} ");
        var path = Path.Combine(scratch, $"shipped-{Guid.NewGuid():N}.txt");
        File.WriteAllText(path, text);
        var q = Profile.Load(path)!;
        File.Delete(path);
        if (q.Capsule.Active == null || CapsuleCheck.SaveText(q, scratch) != text) throw new InvalidOperationException("an earlier version's sitting didn't load as it was");
        return q;
    }

    /// <summary>
    /// JAK-121: a sitting on a hand-edited save that would gain by the edit is dropped (nothing recorded, no DP moved), and every honest
    /// one goes on: those this build plays and saves at every step, those saved by the versions that shipped, and those whose vault or
    /// tapes changed since. Edits are made on the save's text, as a player would.
    /// </summary>
    private static void EditedRuns(Context ctx, Capsules fixture, Capsules real, List<Personality> roster, string scratch)
    {
        var Check = ctx.Check;
        var Br = ctx.Br;
        Profile LoadText(string text)
        {
            var path = Path.Combine(scratch, $"edited-{Guid.NewGuid():N}.txt");
            File.WriteAllText(path, text);
            var q = Profile.Load(path)!;
            File.Delete(path);
            return q;
        }
        string CapLines(string text) => string.Join("\n", text.Split('\n').Where(l => l.StartsWith("capsule") || l.StartsWith("dp ") || l.StartsWith("spent capsule") || l.StartsWith("earned capsule")));
        Profile Sit(Profile p, Capsules d, string box, int level, int slot, string results, bool shipped = false)
        {
            var label = CapsulePlay.Shelf(p, d, box, level)[slot];
            if (CapsulePlay.Start(p, d, box, label.Pool, level) == null) throw new InvalidOperationException($"no seat at tape {level}: {CapsulePlay.Blocked(p, d, box, label.Pool, level)}");
            if (shipped) p = AsShipped(p, scratch);
            CapsuleCheck.QuickDeck(p, d);
            foreach (var c in results) CapsuleCheck.Play(p, d, c == 'W' ? 0 : 1, c == 'C' ? DuelEnd.Conceded : DuelEnd.Natural);
            return p;
        }
        // A save that opened its tapes by 4-1s, then sat at this one: begun by this build, or by a version that shipped.
        Profile Open(uint salt, Capsules d, string box, int tapes, int level, string results, bool shipped = true)
        {
            var p = CapsuleCheck.NewSave(salt, dp: 100_000);
            for (int l = 0; l < tapes; l++) Sit(p, d, box, l, l % 3, "WWLWW");
            return Sit(p, d, box, level, 0, results, shipped);
        }

        // ---- Honest sittings, reloaded at every step: nothing dropped, nothing changed, the same seats as without the reload ------------
        {
            int steps = 0, sittings = 0, flips = 0, flipsTold = 0, flipsShipped = 0, flipsShippedTold = 0;
            var bad = new List<string>();
            var perTape = new int[5];
            foreach (var (name, d, boxes, shipped) in new[] { false, true }.SelectMany(old => new[] { ("fixture", fixture, new[] { CapsuleCheck.FixtureBox }, old), ("real", real, real.Open.Select(b => b.Id).ToArray(), old) }))
                for (uint k = 0; k < 6; k++)
                {
                    var rng = new SeedRng(Hash.Mix(0x121Au, k, (uint)boxes.Length));
                    var p = CapsuleCheck.NewSave(Hash.Mix(0x121Bu, k), dp: 200_000);
                    void Reload(string at)
                    {
                        steps++;
                        var text = CapsuleCheck.SaveText(p, scratch);
                        var want = CapsulePlay.Next(p.Capsule, d, roster).Pool;
                        var q = LoadText(text);
                        var got = CapsulePlay.Next(q.Capsule, d, roster).Pool;
                        if ((q.Capsule.Active == null || got != want || CapsuleCheck.SaveText(q, scratch) != text) && bad.Count < 4) bad.Add($"{name} save {k} {at}: seat {got} for {want}");
                        p = q;
                    }
                    for (int n = 0; n < 12; n++)
                    {
                        string box = boxes[rng.Next(boxes.Length)];
                        int level = rng.Next(p.Capsule.LevelOpen + 1);
                        if (n % 5 == 4) { level = 0; if (p.Dp > 700) p.Spend(Ledger.Mats, p.Dp - 700); } else if (p.Dp < 20_000) p.Earn(Ledger.Debug, 100_000);
                        if (CapsulePlay.Start(p, d, box, CapsulePlay.Shelf(p, d, box, level)[rng.Next(3)].Pool, level) == null) { bad.Add($"{name} save {k}: no seat"); break; }
                        sittings++; perTape[level]++;
                        if (shipped) p = AsShipped(p, scratch);
                        Reload($"sitting {n} paid");
                        CapsuleCheck.QuickDeck(p, d);
                        for (int r = 0; r < 5 && p.Capsule.Active != null; r++)
                        {
                            Reload($"sitting {n} round {r + 1}");
                            if (p.Capsule.Active == null) break;
                            CapsulePlay.BeginDuel(p.Capsule, d);
                            Reload($"sitting {n} round {r + 1} live");
                            if (rng.Next(6) == 0) { CapsulePlay.RecordDuel(p, d, 2, DuelEnd.Natural); Reload($"sitting {n} after a draw"); CapsulePlay.BeginDuel(p.Capsule, d); }
                            int roll = rng.Next(10);
                            if (!CapsulePlay.RecordDuel(p, d, roll < 7 ? 0 : 1, roll == 9 ? DuelEnd.Left : DuelEnd.Natural).Recorded && bad.Count < 4) bad.Add($"{name} save {k} sitting {n} round {r + 1}: not recorded");
                            // A loss turned into a win: always told on this build's sittings; on an earlier version's, as often as the seats or the ledger give it away.
                            if (p.Capsule.Active is CapsuleRun a && a.Results.Contains('L'))
                            {
                                var chars = a.Results.ToCharArray(); chars[a.Results.IndexOf('L')] = 'W';
                                var f = LoadText(CapsuleCheck.SaveText(p, scratch).Replace($" results={a.Results} ", $" results={new string(chars)} "));
                                CapsulePlay.BeginDuel(f.Capsule, d);
                                bool told = !CapsulePlay.RecordDuel(f, d, 0, DuelEnd.Natural).Recorded;
                                if (shipped) { flipsShipped++; if (told) flipsShippedTold++; } else { flips++; if (told) flipsTold++; }
                            }
                            if (n % 6 == 3 && r == 2) { CapsulePlay.Forfeit(p, d); break; }
                        }
                    }
                }
            if (Br("honestruns")) bad.Add("broken");
            Check($"{sittings} honest sittings (tapes 0-4: {string.Join("/", perTape)}; the fixture box and the {real.Open.Count()} shipped ones, free seats, draws, forfeits, duels left) saved and loaded {steps} times on the way: "
                  + $"each load kept, re-saved the same and seated the same pool{(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")} (half begun as an earlier version would; a loss rewritten as a win was told {flipsTold} times of {flips} on this build's sittings, {flipsShippedTold} of {flipsShipped} on the earlier version's)",
                bad.Count == 0 && perTape.All(x => x > 0) && steps > 500 && flips > 100 && flipsTold == flips && flipsShippedTold > 0);
        }

        // ---- Sittings saved by the versions that shipped (written by those versions' own code: 502c571, the mode's first, before deposits; v0.3.0) ----
        {
            var files = Directory.GetFiles(Path.Combine(ctx.Root, "src", "Ygo.Harness", "fixtures", "capsule"), "sitting-*.txt").OrderBy(f => f, StringComparer.Ordinal).ToList();
            var rows = new List<string>();
            bool ok = files.Count == 10;
            foreach (var f in files)
            {
                var text = File.ReadAllText(f);
                var q = LoadText(text);
                var a = q.Capsule.Active;
                bool live = q.Capsule.Live != null;
                int seat = CapsulePlay.Next(q.Capsule, real, roster).Pool;
                bool same = CapLines(CapsuleCheck.SaveText(q, scratch)) == CapLines(text);
                if (a != null && a.Phase == CapsulePhase.Open) CapsuleCheck.QuickDeck(q, real);
                CapsuleDuelResult? last = null;
                while (q.Capsule.Active != null && last?.Recorded != false) last = CapsuleCheck.Play(q, real, 0);
                bool good = a != null && seat >= 0 && same && last != null && last.Over && last.DepositBack == a.Deposit && Ledger.Net(q) == q.Dp - Profile.StartingDp;
                if (Br("shippedsaves") && rows.Count == 0) good = !good;
                ok &= good;
                rows.Add($"{Path.GetFileNameWithoutExtension(f).Substring(8)} {(a == null ? "DROPPED" : $"{a.Box} tape {a.Level}{(a.Free ? " free" : "")}{(live ? " live" : "")} deposit {a.Deposit}, finished {last?.Wins}-{last?.Losses}")}{(good ? "" : " WRONG")}");
            }
            Check($"open sittings saved by shipped versions load unchanged and finish ({string.Join("; ", rows)}); if a rule, a tape or the pairing was changed on purpose, CapsulePlay.FitsData and FitsProfile must let these through", ok);
        }

        // ---- What an update or a mod may change under an open sitting ------------------------------------------------------------------
        {
            var rows = new List<string>();
            bool ok = true;
            foreach (bool shipped in new[] { false, true })
            {
            var src = CapsuleCheck.SaveText(Open(0x121Cu, fixture, CapsuleCheck.FixtureBox, 3, 3, "WL", shipped), scratch);
            var run = LoadText(src).Capsule.Active!;
            uint card = run.Packs[0].Pulls[0].Code;
            rows.Add(shipped ? "an earlier version's" : "this build's");
            void Kept(string what, Action<Capsules, CapsuleVault> change, bool seat = true)
            {
                var d = CapsuleCheck.FixtureData(ctx.Cards, ctx.Catalog, ctx.Root, roster);
                change(d, d.Box(CapsuleCheck.FixtureBox)!.Vault);
                var q = LoadText(src);
                int pool = CapsulePlay.Next(q.Capsule, d, roster).Pool;
                bool good = q.Capsule.Active != null && pool >= 0 == seat && (!seat || CapsuleCheck.Play(q, d, 0).Recorded);
                ok &= good;
                rows.Add(what + (good ? "" : " DROPPED"));
            }
            Kept("re-rated", (d, v) => { v.RatedStamp += " again"; foreach (var x in v.Pools) x.Elo += x.Index % 2 == 0 ? 40 : -40; });
            Kept("a seat met disabled", (d, v) => v.Pools.First(x => x.Index == run.SeatsMet[0]).Disabled = true);
            Kept("Gus's pool disabled", (d, v) => v.Pools.First(x => x.Index == run.GusPool).Disabled = true);
            Kept("your pool disabled", (d, v) => v.Pools.First(x => x.Index == run.Pool).Disabled = true);
            Kept("the whole vault disabled", (d, v) => { foreach (var x in v.Pools) x.Disabled = true; }, seat: false);
            Kept("the tape's deposit raised", (d, v) => d.Level(3)!.Deposit += 500);
            Kept("the tape's deposit lowered", (d, v) => d.Level(3)!.Deposit -= 500);
            Kept("the tape's deposit gone", (d, v) => d.Level(3)!.Deposit = 0);
            var table = CardRenumbers.Current;
            CardRenumbers.Use(CardRenumbers.Parse($"999999901 {card}"));
            try { Kept("a card of the pile renumbered, the vault not yet", (d, v) => { foreach (var x in v.Pools.SelectMany(z => z.Packs).SelectMany(z => z.Pulls).Where(z => z.Code == card)) x.Code = 999999901; }); }
            finally { CardRenumbers.Use(table); }
            if (shipped) continue;
            // This build's sittings don't depend on the rules staying as they were, nor on a pool that was away when a seat was picked.
            Kept("the pairing, Gus's floor and the pay changed", (d, v) => { d.Rules.OffsetStart = -40; d.Rules.WinStep = 50; d.Rules.Window = 30; d.Rules.GusFloor = 0.45; foreach (var l in d.Levels) { l.WinPay *= 3; l.Shift += 30; } });
            {
                int back = 0;
                for (uint k = 0; k < 40; k++)
                {
                    var away = CapsuleCheck.FixtureData(ctx.Cards, ctx.Catalog, ctx.Root, roster);
                    var p = CapsuleCheck.NewSave(0x1400u + k);
                    CapsulePlay.Start(p, away, CapsuleCheck.FixtureBox, CapsulePlay.Shelf(p, away, CapsuleCheck.FixtureBox, 0)[0].Pool, 0);
                    CapsuleCheck.QuickDeck(p, away);
                    away.Box(CapsuleCheck.FixtureBox)!.Vault.Pools.First(x => x.Index == CapsulePlay.Next(p.Capsule, away, roster).Pool).Disabled = true;   // the seat that would have sat
                    CapsuleCheck.Play(p, away, 0);
                    var q = LoadText(CapsuleCheck.SaveText(p, scratch));
                    if (CapsuleCheck.Play(q, fixture, 0).Recorded) back++;
                }
                ok &= back == 40;
                rows.Add($"a pool away in round 1 and back since: {back} of 40 kept");
            }
            }
            Check($"an open sitting goes on when its vault or its tape changed under it ({string.Join("; ", rows)})", ok != Br("honestchanges"));
        }

        // ---- The open tape against the Log ---------------------------------------------------------------------------------------------
        {
            string box = CapsuleCheck.FixtureBox;
            var p = CapsuleCheck.NewSave(0x121Du, dp: 100_000);
            Sit(p, fixture, box, 0, 0, "WWLWW");
            Sit(p, fixture, box, 0, 0, "LLLLL");
            var text = CapsuleCheck.SaveText(p, scratch);
            int honest = LoadText(text).Capsule.LevelOpen;
            var raised = LoadText(text.Replace($"\ncapsule {p.Capsule.Counter} 1 2", $"\ncapsule {p.Capsule.Counter} 4 9"));
            var never = CapsuleState.Read(new[] { "capsule 1 4 4" });
            Check($"an open tape past the capsules finished on the Log is lowered to their count: 4 typed in after 2 finishes reads {raised.Capsule.LevelOpen}, after none {never.LevelOpen}; the honest one stays {honest}",
                (honest == 1 && raised.Capsule.LevelOpen == 2 && never.LevelOpen == 0) != Br("opentape"));
        }

        // ---- Edits that would gain: each dropped before anything is recorded or paid ----------------------------------------------------
        {
            string box = CapsuleCheck.FixtureBox;
            var vault = fixture.Box(box)!.Vault;
            var usable = CapsulePlay.Usable(vault);
            string Text(Profile p) => CapsuleCheck.SaveText(p, scratch);
            string RunField(string text, string field, string to) => System.Text.RegularExpressions.Regex.Replace(text, $"(\ncapsulerun (?:[^\n]* )?{field}=)[^ \n]*", "${1}" + to);
            string Line(string text, string key, string? to) => string.Join("\n", text.Split('\n').Where(l => to != null || !l.StartsWith(key + " ")).Select(l => l.StartsWith(key + " ") ? key + " " + to : l));
            string PackLines(string text, VaultPool pool)
            {
                var l = text.Split('\n').Where(x => !x.StartsWith("capsulerunpack ") && !x.StartsWith("capsulerundeck ")).ToList();
                l.InsertRange(l.FindIndex(x => x.StartsWith("capsulerun ")) + 1, pool.Packs.Select((k, i) => $"capsulerunpack {i} {k.Set} " + string.Join(" ", k.Pulls.Select(x => $"{x.Code}@{x.Rarity}"))));
                var deck = pool.Deck.Clone(); deck.Main.Sort(); deck.Extra.Sort();
                string Part(List<uint> cards) => string.Join(" ", cards.GroupBy(c => c).Select(g => $"{g.Key}x{g.Count()}"));
                l.Insert(l.FindLastIndex(x => x.StartsWith("capsulerun")) + 1, $"capsulerundeck {Part(deck.Main)} | {Part(deck.Extra)}".TrimEnd());
                return string.Join("\n", l);
            }
            string Inv(double x) => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

            var fresh = Open(0x1210u, fixture, box, 4, 0, "");          // every tape open, sat at tape 0, nothing played
            var tape3 = Open(0x1211u, fixture, box, 4, 3, "WL");
            var tape3Fresh = Open(0x1216u, fixture, box, 4, 3, "");
            var first = Open(0x1212u, fixture, box, 0, 0, "LLLL");       // the save's first sitting
            var free = CapsuleCheck.NewSave(0x1213u); free.Spend(Ledger.Mats, free.Dp - 600); free = Sit(free, fixture, box, 0, 0, "W", shipped: true);
            var freeLater = Open(0x1214u, fixture, box, 1, 0, ""); CapsulePlay.Forfeit(freeLater, fixture); freeLater.Spend(Ledger.Mats, freeLater.Dp - 600); freeLater = Sit(freeLater, fixture, box, 0, 0, "W", shipped: true);
            // An established save where the seats met tell a first loss rewritten as a win (not every save does).
            var seats = Enumerable.Range(0, 40).Select(i => Open(0x1300u + (uint)i, fixture, box, 2, 0, "LLL")).First(p =>
            {
                var a = p.Capsule.Active!;
                var won = new CapsuleRun { Box = a.Box, Pool = a.Pool, Par = a.Par, Seed = a.Seed, MetAtStart = a.MetAtStart, Results = "W", Round = 2, SeatsMet = { a.SeatsMet[0] } };
                return CapsulePlay.Next(new CapsuleState { Active = won }, fixture, roster).Pool != a.SeatsMet[1];
            });
            int own = fresh.Capsule.Active!.Pool;
            var top = usable.Where(x => x.Index != own).OrderByDescending(x => x.Elo).First();
            int weak = usable.Where(x => x.Index != tape3.Capsule.Active!.Pool && x.Index != tape3.Capsule.Active.GusPool && !tape3.Capsule.Active.SeatsMet.Contains(x.Index)).OrderBy(x => x.Elo).First().Index;
            var t3 = Text(tape3);
            var swap = tape3.Capsule.Active!.SeatsMet.ToList(); swap.Reverse();
            var met = tape3.Capsule.Boxes[box].Met;
            string otherCard(string text)
            {
                int i = text.IndexOf("\ncapsulerunpack 5 "), at = text.IndexOf('@', i), from = text.LastIndexOf(' ', at) + 1;
                uint had = uint.Parse(text.Substring(from, at - from)), to = top.Cards.First(c => c != had);
                return text.Substring(0, from) + to + text.Substring(at);
            }
            // This build's own sittings, on a save with every tape open, a tape 2 seat given up and plenty of round pay behind it.
            Profile Now(uint salt, int level, string results)
            {
                var p = Open(salt, fixture, box, 4, 2, "", shipped: false);
                CapsulePlay.Forfeit(p, fixture);
                return Sit(p, fixture, box, level, 0, results);
            }
            var now3 = Now(0x1220u, 3, "WLLW"); var now0 = Now(0x1221u, 0, ""); var nowW = Now(0x1222u, 0, "WWWW"); var nowL = Now(0x1223u, 0, "LLLL"); var nowC = Now(0x1224u, 1, "CCCC");
            var nowLive = Now(0x1225u, 0, "WL"); CapsulePlay.BeginDuel(nowLive.Capsule, fixture);
            var nowFree = CapsuleCheck.NewSave(0x1226u); nowFree.Spend(Ledger.Mats, nowFree.Dp - 600); Sit(nowFree, fixture, box, 0, 0, "LLLL");
            string Rewound(string text) => Line(RunField(RunField(text, "results", "-"), "round", "1"), "capsulerunseats", null);
            string Unsigned(string text) => System.Text.RegularExpressions.Regex.Replace(text, "(\ncapsulerun [^\n]*) paid=[0-9]+ check=[0-9a-f]{8}", "$1");
            string Met(string text, string key)
            {
                var m = now3.Capsule.Active!.MetAtStart; int last = m.OrderByDescending(x => x.Value).First().Key;
                return Line(text, key, (key == "capsulemet" ? box + " " : "") + string.Join(" ", m.OrderBy(x => x.Key).Select(x => $"{x.Key}:{(x.Key == last ? 0 : x.Value)}")));
            }
            // This sitting's lines as they were before a round that paid, over the ones there are.
            var early = Now(0x1227u, 0, "");
            var earlyLines = Text(early).Split('\n').Where(l => l.StartsWith("capsulerun")).ToList();
            CapsuleCheck.Play(early, fixture, 0); CapsuleCheck.Play(early, fixture, 1);
            var pasted = Text(early).Split('\n').Where(l => !l.StartsWith("capsulerun")).ToList();
            pasted.InsertRange(pasted.FindLastIndex(l => l.StartsWith("capsule")) + 1, earlyLines);

            var cases = new (string what, Profile from, string text)[]
            {
                ("this build's: rewound to round 1", now3, Rewound(Text(now3))),
                ("rewound, the check deleted", now3, Unsigned(Rewound(Text(now3)))),
                ("the check deleted alone", now3, Unsigned(Text(now3))),
                ("its lines from before a paid round pasted back", early, string.Join("\n", pasted)),
                ("a paid seat marked free", nowW, Line(RunField(Text(nowW), "free", "1"), "capsulerundeposit", null)),
                ("raised to 2 with its deposit, one of tape 2's lost before", now0, Line(RunField(Text(now0), "level", "2"), "capsulerundeposit", "2250")),
                ("a last loss rewritten as a win", nowL, RunField(Text(nowL), "results", "LLLW")),
                ("the same on the free seat", nowFree, RunField(Text(nowFree), "results", "LLLW")),
                ("concessions rewritten as losses", nowC, RunField(Text(nowC), "results", "LLLL")),
                ("both met-histories rewritten", now3, Met(Met(Text(now3), "capsulemet"), "capsulerunmet")),
                ("a live duel turned back into its seat card", nowLive, Line(RunField(Text(nowLive), "phase", "Seat"), "capsulelive", null)),
                ("a stamp typed in with a lower par", now0, RunField(RunField(Text(now0), "stamp", "00000000"), "par", "1000")),
                ("a card of its pile swapped", now0, otherCard(Text(now0))),
                ("the round pay typed in", now0, RunField(Text(now0), "paid", "0")),
                ("an earlier version's: the met-history at payment deleted before round 1", tape3Fresh, Line(Text(tape3Fresh), "capsulerunmet", null)),
                ("tape 0's sitting raised to 4", fresh, RunField(Text(fresh), "level", "4")),
                ("tape 0's sitting raised to 1", fresh, RunField(Text(fresh), "level", "1")),
                ("raised to 1 and the deposit with it", fresh, Line(RunField(Text(fresh), "level", "1"), "capsulerundeposit", "1250")),
                ("raised to 1 and the deposit line deleted", fresh, Line(RunField(Text(fresh), "level", "1"), "capsulerundeposit", null)),
                ("a first sitting's last loss rewritten as a win", first, RunField(Text(first), "results", "LLLW")),
                ("an earlier loss rewritten as a win", seats, RunField(Text(seats), "results", "WLL")),
                ("a card of the pile swapped", fresh, otherCard(Text(fresh))),
                ("a lower par", fresh, RunField(Text(fresh), "par", Inv(fresh.Capsule.Active.Par - 100))),
                ("another pool with its packs and par", fresh, RunField(RunField(PackLines(Text(fresh), top), "pool", top.Index.ToString()), "par", Inv(top.Elo))),
                ("a box the save never had", fresh, RunField(Text(fresh), "box", "c2001")),
                ("another seed", fresh, RunField(Text(fresh), "seed", "00000001")),
                ("a weaker deck for Gus", tape3, RunField(t3, "gus", weak.ToString())),
                ("no deck for Gus", tape3, RunField(t3, "gus", "-")),
                ("the seats met rewritten", tape3, Line(t3, "capsulerunseats", string.Join(" ", swap))),
                ("the met-history at payment rewritten", tape3, Line(t3, "capsulerunmet", string.Join(" ", met.OrderBy(m => m.Key).Select(m => $"{m.Key}:{(m.Key == met.Keys.Min() ? m.Value + 1 : m.Value)}")))),
                ("the met-history at payment deleted", tape3, Line(t3, "capsulerunmet", null)),
                ("the free seat marked paid, on a save that never paid one", free, RunField(Text(free), "free", "0")),
                ("the free seat marked paid, on a save that has", freeLater, RunField(Text(freeLater), "free", "0")),
            };
            var rows = new List<string>();
            bool ok = true;
            foreach (var (what, from, text) in cases)
            {
                var q = LoadText(text);
                string when = q.Capsule.Active == null ? "at load" : "";
                CapsulePlay.Next(q.Capsule, fixture, roster);
                if (when == "" && q.Capsule.Active == null) when = "against the vault";
                CapsulePlay.BeginDuel(q.Capsule, fixture);
                var r = CapsulePlay.RecordDuel(q, fixture, 0, DuelEnd.Natural);
                if (when == "" && q.Capsule.Active == null) when = "against the ledger";
                // The same edit left mid-duel, and given up: neither pays or records anything either.
                var left = LoadText(text); CapsulePlay.BeginDuel(left.Capsule, fixture); var settled = CapsulePlay.SettleLive(left, fixture);
                var given = LoadText(text); CapsulePlay.Forfeit(given, fixture);
                bool good = text != Text(from) && when != "" && !r.Recorded && settled == null && given.Capsule.Active == null
                    && new[] { q, left, given }.All(x => x.Capsule.Active == null && x.Capsule.Live == null && x.Dp == from.Dp && Ledger.Net(x) == Ledger.Net(from) && x.Capsule.Finished == from.Capsule.Finished
                                                        && x.Capsule.LevelOpen == from.Capsule.LevelOpen && x.Capsule.Pins.Count == from.Capsule.Pins.Count && x.Capsule.Boxes[box].Shelf.SequenceEqual(from.Capsule.Boxes[box].Shelf));
                // The save as it was goes on.
                var kept = LoadText(Text(from)); CapsulePlay.BeginDuel(kept.Capsule, fixture);
                good &= CapsulePlay.RecordDuel(kept, fixture, 0, DuelEnd.Natural).Recorded;
                ok &= good;
                rows.Add($"{what}: {(good ? "dropped " + when : "NOT DROPPED")}");
            }
            // Giving up a sitting nobody can seat hands its deposit back: only one the ledger says is out.
            {
                var gone = CapsuleCheck.FixtureData(ctx.Cards, ctx.Catalog, ctx.Root, roster);
                foreach (var x in gone.Box(box)!.Vault.Pools) x.Disabled = true;
                var q = LoadText(Line(RunField(Text(fresh), "level", "4"), "capsulerundeposit", "3500"));
                int dp = q.Dp; CapsulePlay.Forfeit(q, gone);
                var h = LoadText(Text(fresh));
                int dpH = h.Dp; CapsulePlay.Forfeit(h, gone);
                bool good = q.Dp == dp && h.Dp - dpH == 750;
                ok &= good;
                rows.Add($"a raised deposit given up with no seat left: {(good ? "nothing" : "PAID " + (q.Dp - dp))} (the honest one {h.Dp - dpH})");
            }
            // Every capsule line as it was before the last round, pasted over the ones the finish left: nothing is paid twice, whether the
            // last round paid (a win), or only the finish did (the free seat, whose rounds pay nothing; a last round conceded).
            {
                var freeSat = CapsuleCheck.NewSave(0x1228u); freeSat.Spend(Ledger.Mats, freeSat.Dp - 600);
                freeSat = Sit(freeSat, fixture, box, 0, 0, "WWWW");
                foreach (var (what, p, lost) in new[] { ("a paid seat", Now(0x1229u, 0, "WWWW"), false), ("tape 4, the last round conceded", Now(0x122Au, 4, "WWWW"), true),
                    ("tape 4, every round conceded (only the deposit back is paid)", Now(0x122Bu, 4, "CCCC"), true), ("the free seat", freeSat, false) })
                {
                    var block = Text(p).Split('\n').Where(l => l.StartsWith("capsule")).ToList();
                    CapsuleCheck.Play(p, fixture, lost ? 1 : 0, lost ? DuelEnd.Conceded : DuelEnd.Natural);
                    var lines = Text(p).Split('\n').ToList();
                    int at = lines.FindIndex(l => l.StartsWith("capsule"));
                    lines.RemoveAll(l => l.StartsWith("capsule"));
                    lines.InsertRange(at, block);
                    var q = LoadText(string.Join("\n", lines));
                    bool there = q.Capsule.Active != null;
                    CapsulePlay.BeginDuel(q.Capsule, fixture);
                    bool good = there && p.Capsule.Active == null && !CapsulePlay.RecordDuel(q, fixture, 0, DuelEnd.Natural).Recorded && q.Capsule.Active == null && q.Dp == p.Dp;
                    ok &= good;
                    rows.Add($"finished, then every capsule line from before pasted back, {what}: {(good ? "dropped" : "NOT DROPPED")}");
                }
            }
            // A paid sitting's capsule lines put into the save as it was before it was paid for (its seat and deposit would be free), and a
            // sitting given up unplayed, pasted back once a later one was paid for.
            {
                string Pasted(string text, List<string> block)
                {
                    var lines = text.Split('\n').ToList();
                    int at = lines.FindIndex(l => l.StartsWith("capsule"));
                    lines.RemoveAll(l => l.StartsWith("capsule"));
                    lines.InsertRange(at, block);
                    return string.Join("\n", lines);
                }
                List<string> Block(Profile p) => Text(p).Split('\n').Where(l => l.StartsWith("capsule")).ToList();
                var p1 = Now(0x122Cu, 0, "WWWWW");
                string before = Text(p1);
                Sit(p1, fixture, box, 4, 0, "");
                var p2 = Now(0x122Du, 4, "");
                var given = Block(p2);
                CapsulePlay.Forfeit(p2, fixture);
                Sit(p2, fixture, box, 0, 0, "");
                foreach (var (what, text, dp) in new[] { ("a paid sitting pasted into the save from before it was paid for", Pasted(before, Block(p1)), LoadText(before).Dp),
                    ("one given up, pasted back after a later one was paid for", Pasted(Text(p2), given), p2.Dp) })
                {
                    var q = LoadText(text);
                    bool there = q.Capsule.Active != null;
                    CapsulePlay.BeginDuel(q.Capsule, fixture);
                    bool good = there && !CapsulePlay.RecordDuel(q, fixture, 0, DuelEnd.Natural).Recorded && q.Capsule.Active == null && q.Dp == dp;
                    ok &= good;
                    rows.Add($"{what}: {(good ? "dropped" : "NOT DROPPED")}");
                }
            }
            Check($"a hand-edited sitting that would gain is dropped, nothing recorded, no DP moved, and the save it was made from goes on ({string.Join("; ", rows)})", ok != Br("editedruns"));
        }
    }
}

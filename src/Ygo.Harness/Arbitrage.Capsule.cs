using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using CareerContext = Ygo.Engine.Campaign.DuelContext;

namespace Ygo.Harness;

public static partial class Arbitrage
{
    /// <summary>
    /// The break names of <see cref="CapsuleLoops"/> (`--arbitrage --only Capsule --capsule-break name[,name]`, or the environment
    /// variable CAPSULE_BREAK): each feeds one loop a wrong state or a sabotaged step, so that loop (and only it) reports FAIL.
    /// c1 an entry charged twice for one counter value (C1); ledger a Dp write with no ledger line (C1); savetext a wishlist line
    /// changed beside a capsule (C1's save-text invariant); collection a pile card added to the collection (C1); c2 a refund after a
    /// forfeit (C2); shelf the shelf reordered by a forfeit (C2); c3 the seat rerolled at a reload mid-duel (C3); c4 a second charge
    /// after a reload (C4); capsulekey an Earn under capsule.x (C4); c5 the free seat charging 1 DP (C5); c6 a frame refunded (C6);
    /// c7 New Game+ changing a capsule line (C7); c8 an alley stake settled for more than was held (C8); c9 a win that earns DP in the
    /// action search (C9); c10a an Earn under a kind the count may not pay (C10a); freestop the free seat still offered at 1,450 DP or
    /// more (C10a, Tape 0's deposit fed wrong); c5edge the free seat's edge on a winless record off the table by 1 (C5); c5fish a free forfeit paid as if its rest were played-out losses, fed to the fishing walk (C5f); weekcap a week paid over its cap (C10a); repeat a capsule duel counted with a reward, so
    /// repeat pay appears (C10a); pool first-time and tier pay over the save-wide pool (C10a); c10b a level-0 entry of 0 DP (C10b: a
    /// week where DP rises); twin the twin save fed losses only, so the capsule out-earns it (C10b); c10c a forfeit with nothing live
    /// counted (C10c); doublecount a result counted twice (C10c); tokens a token granted that no newly earned reward pays (C10a); prices the entry step
    /// read as 150 (C0b, the owner's numbers). JAK-153: paytable Tape 4's 5-0 extra read as 6,800 (C0b); c1pay a round paid 1 DP over the table
    /// (C1); c2live the deposit back paid 1 DP over at round 5 settled live (C2); c5pay the free seat paid as a round lands (C5); c11 a concession
    /// paid as a played loss, and the restart walk run without the deposit (C11); c12 pay-max 30,000 and Tape 4's 5-0 extra 2,000 higher (C12).
    /// </summary>
    public static readonly string[] Breaks =
    {
        "c1", "ledger", "savetext", "collection", "c2", "shelf", "c3", "c4", "capsulekey", "c5", "c6", "c7", "c8", "c9",
        "c10a", "freestop", "weekcap", "repeat", "pool", "tokens", "c10b", "twin", "c10c", "doublecount", "prices",
        "paytable", "c1pay", "c2live", "c5pay", "c11", "c12", "c5edge", "c5fish", // JAK-153
    };

    /// <summary>
    /// Gus's Time Capsule's loops C1-C10 (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 5; CAPSULE-ECONOMY-2026-11-30.md 7 and 8), all on
    /// the in-memory fixture vault (<see cref="CapsuleCheck.FixtureData"/>: box c2002 shipped in memory, 48 made-up-rated pools; one
    /// box, no second fixture box is needed: frames are one a box and nothing here reads capsuleall). C1-C9 drive
    /// <see cref="CapsulePlay"/> alone, every step through one guard: DP moves only by -entry (capsule.entry) or -frame
    /// (capsule.frame); DpEarned never changes (so never gains a capsule.* key); Tokens, Exp, Wins, Losses, MatchWins, LibraryWins,
    /// Unlocks, DuelsPlayed and loss streaks never change; the collection (count, copy ids, NextId) never changes; the Scorebook's
    /// totals and the calendar's day never move; Ledger.Net == Dp - 1,000 (plus a held alley stake); the scratch folder gains no file.
    /// C1 each level x all 32 results of five, and a draw replay at each round; C2 a forfeit at every step, then the same capsule paid
    /// again; C3 quit and reload mid-duel at each round; C4 a save and load after every step against a twin that never reloads; C5 the
    /// free seat; C6 frames and re-frames; C7 New Game+ at every phase; C8 an alley stake held around a capsule; C9 every sequence of
    /// 1-3 of 24 actions from seven start states. The save-text invariant runs over whole capsules in C1-C6 and, against a control run of the same
    /// New Game+, save and stake steps without the capsule, in C8 and at the end of every C9 sequence. C0b pins the owner's prices; every expected price
    /// is computed from the rules here, never from CapsulePlay. C10 alone adds
    /// the count as the app does it (GameCalendar.Count then Accomplishments.AfterDuel, through <see cref="CalendarTest.Challenges"/>):
    /// C10a free-seat capsules from 0 DP, C10b 28 days of paid capsules plus two stretched capsules against a twin that plays the same
    /// results as free single duels, C10c nothing counted twice. <see cref="Breaks"/> makes each loop fail. Returns the loops that fail.
    /// </summary>
    private static int CapsuleLoops(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library, int seed)
    {
        // The run's own scratch folder, removed however the run ends.
        var scratchRoot = Path.Combine(root, "build", "capsule-t5", "arbitrage-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        try { return CapsuleLoopsIn(cards, root, printings, roster, circuits, library, seed, scratchRoot); }
        // A loop that throws (an engine bug can leave a state a loop does not expect) is a failed run, reported as one: an unhandled
        // exception would skip the finally below and the rest of --arbitrage.
        catch (Exception e)
        {
            Console.WriteLine($"  FAIL the capsule loops threw before finishing ({e.GetType().Name}: {e.Message}); the loops after it did not run\n{e.StackTrace}");
            return 1;
        }
        finally { try { if (Directory.Exists(scratchRoot)) Directory.Delete(scratchRoot, recursive: true); } catch { } }
    }

    private static int CapsuleLoopsIn(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library, int seed,
        string scratchRoot)
    {
        Console.WriteLine("\nGus's Time Capsule (CAPSULE-BUILD-SPEC 5, C1-C12; JAK-153): the capsule's own code pays exactly its table (round pay, the finish, the deposit back), never above pay-max; the calendar and the Scorebook pay inside their bounds:");
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int bad = 0;

        // ---- breaks ------------------------------------------------------------------------------------------------------------
        var breaks = new HashSet<string>(StringComparer.Ordinal);
        {
            var argv = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(argv, "--capsule-break");
            var raw = new List<string>();
            if (at >= 0 && at + 1 < argv.Length) raw.Add(argv[at + 1]);
            if (Environment.GetEnvironmentVariable("CAPSULE_BREAK") is string env && env.Length > 0) raw.Add(env);
            foreach (var name in raw.SelectMany(r => r.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))) breaks.Add(name);
            var unknown = breaks.Where(b => !Breaks.Contains(b)).ToList();
            if (unknown.Count > 0) { Console.WriteLine($"  FAIL unknown capsule break {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 1; }
            if (breaks.Count > 0) Console.WriteLine($"  (breaking on purpose: {string.Join(", ", breaks)})");
        }
        bool Br(string name) => breaks.Contains(name);

        // ---- the data, the scratch folder, the saves -----------------------------------------------------------------------------
        var catalog = new PackCatalog(printings, cards);
        var data = CapsuleCheck.FixtureData(cards, catalog, root, roster);
        const string box = CapsuleCheck.FixtureBox;
        if (data.Problems.Count > 0 || data.Box(box) is not CapsuleBox fixtureBox || !fixtureBox.Vault.Playable)
        {
            Console.WriteLine($"  FAIL the fixture vault does not load ({string.Join("; ", data.Problems)}): nothing to prove");
            return 1;
        }
        var vault = fixtureBox.Vault;
        var scratch = Path.Combine(scratchRoot, "steps");     // must hold no file after any guarded step
        var scratchSaves = Path.Combine(scratchRoot, "saves"); // templates, the count's reloads, save texts
        Directory.CreateDirectory(scratch);
        Directory.CreateDirectory(scratchSaves);
        var decksDir = Path.Combine(root, "decks");
        int decksBefore = Directory.Exists(decksDir) ? Directory.GetFiles(decksDir, "*", SearchOption.AllDirectories).Length : 0;
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        Profile Prep(Profile p)
        {
            p.Collection.CommonestOf = Commonest;
            p.Collection.Printings = printings;
            return p;
        }
        Profile RoundTrip(Profile p)
        {
            var path = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".txt");
            p.Save(path, backup: false);
            var back = Profile.Load(path)!;
            File.Delete(path);
            return Prep(back);
        }
        string SaveText(Profile p) => CapsuleCheck.SaveText(p, scratchSaves);
        Profile LoadFile(string path) => Prep(Profile.Load(path)!);

        // The template: a save with the Library cleared (so the alley and the back room are open), a starter collection, records.
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        starter.Name = "Starter";
        var alley = AlleyTest.Load(cards, root, printings, roster, library);
        int alleyTable = alley.Data.IndexOf("dumpster-row");
        int none(uint _) => 0;
        var templatePath = Path.Combine(scratchSaves, "template.txt");
        {
            var t = AlleyTest.Opened(starter, cards, printings, library, (uint)seed * 2654435761u + 0xC45u);
            t.Exp = 50_000;
            t.Tokens = 5;
            t.MatchWins["x"] = 1;
            t.LossStreaks["y"] = 2;
            t.Unlocks.Add("z");
            t.DuelsPlayed = 7;
            t.Save(templatePath, backup: false);
        }
        Profile Fresh(int dp = 2_000_000, int levelOpen = 4)
        {
            var p = LoadFile(templatePath);
            if (dp > p.Dp) p.Earn(Ledger.Debug, dp - p.Dp);
            else if (dp < p.Dp) p.Spend(Ledger.Mats, p.Dp - dp);
            p.Capsule.LevelOpen = levelOpen;
            // (The finishes that opened them, on the Log of a box the fixture doesn't ship: a load lowers an open tape the Log can't account for, JAK-121.)
            p.Capsule.Finished = levelOpen;
            p.Capsule.Boxes["c2004"] = new CapsuleBoxState { BestWins = 4, Played = levelOpen };
            CapsulePlay.Shelf(p, data, box, 0); // the shelf shown once: its capsulebox line is written before any snapshot
            return p;
        }
        if (!data.IsOpen(Fresh())) { Console.WriteLine("  FAIL the back room is not open on the template save"); return 1; }

        var noDp = new Dictionary<string, int>();   // (never written: the empty spend or pay)
        // ---- the table's pay for one step (JAK-153), from the rules here (CapsuleCheck.Table), never from CapsulePlay --------------
        // The sitting before the step: its counter, level, record, free seat; and how many sittings had finished.
        (int counter, int level, string results, bool free, int finished)? RunOf(Profile p) =>
            p.Capsule.Active is CapsuleRun a ? (a.Counter, a.Level, a.Results, a.Free, p.Capsule.Finished) : null;
        // What a step that may land <lands> pays: nothing if no result landed (the record didn't grow and no sitting finished); else
        // the letter's round pay (none on the free seat), and where round 5 settled the finish share, the prizes and the deposit back.
        Dictionary<string, int> CapsulePayOf(Capsules d, (int counter, int level, string results, bool free, int finished)? rb, Profile after, char? lands)
        {
            if (rb is not { } b || lands is not char x) return noDp;
            var s = after.Capsule;
            bool finished = s.Finished == b.finished + 1;
            bool landed = finished || s.Active is CapsuleRun a && a.Counter == b.counter && a.Results.Length == b.results.Length + 1;
            if (!landed) return noDp;
            var t0 = CapsuleCheck.Table(d, b.level, b.results, b.free);
            var t1 = CapsuleCheck.Table(d, b.level, b.results + x, b.free);
            var pay = new Dictionary<string, int>();
            if (!b.free && t1.Round > t0.Round) pay[Ledger.CapsuleRound] = t1.Round - t0.Round;
            if (finished)
            {
                if (t1.Bonus + t1.Prizes > 0) pay[Ledger.CapsuleFinish] = t1.Bonus + t1.Prizes;
                if (!b.free && ExpectDeposit(d, b.level) > 0) pay[Ledger.CapsuleDepositBack] = ExpectDeposit(d, b.level);
            }
            return pay;
        }

        // ---- the step guard (C1-C9) ----------------------------------------------------------------------------------------------
        string Show<TK>(IReadOnlyDictionary<TK, int> d) where TK : notnull =>
            string.Join(",", d.Select(x => x.Key + "=" + x.Value).OrderBy(x => x, StringComparer.Ordinal));
        int Held(Profile p) => p.AnteLive?.Held ?? 0;
        string Sorted(IEnumerable<string> xs) => string.Join(",", xs.OrderBy(x => x, StringComparer.Ordinal));
        string CapsuleSig(Profile p)
        {
            var s = p.Capsule;
            var a = s.Active;
            string run = a == null ? "-" : $"{a.Box}/{a.Pool}/{a.Level}/{a.Round}/{a.Results}/{a.Phase}/{a.Opened}/{a.Replays}/{a.Free}/{a.Counter}/{a.Seed}/"
                                           + $"{string.Join(".", a.SeatsMet)}/{(a.Deck == null ? "-" : string.Join(".", a.Deck.Main) + "|" + string.Join(".", a.Deck.Extra))}";
            string boxes = string.Join(";", s.Boxes.OrderBy(b => b.Key, StringComparer.Ordinal).Select(b =>
                $"{b.Key}:{b.Value.Lap}:{string.Join(".", b.Value.Drawn)}:{string.Join(".", b.Value.Shelf)}:{Show(b.Value.Met)}:{b.Value.Played}:{b.Value.BestWins}:{b.Value.BestLevel}:{b.Value.Best50Level}"));
            return $"{s.Counter}|{s.LevelOpen}|{s.Finished}|{run}|{s.Live}|{string.Join(";", s.Pins.OrderBy(x => x.Box, StringComparer.Ordinal).ThenBy(x => x.Level).Select(x => $"{x.Box}:{x.Level}:{x.Counter}:{string.Join(".", x.List.Main)}"))}|{Show(s.Frames)}|{boxes}";
        }
        // Everything of value or of record on a save, in fields so each kind of step can be allowed what it may change.
        Dictionary<string, string> Snap(Profile p) => new Dictionary<string, string>
        {
            ["dp"] = p.Dp.ToString(), ["held"] = Held(p).ToString(), ["earned"] = Show(p.DpEarned), ["spent"] = Show(p.DpSpent),
            ["value"] = $"{p.Tokens}|{p.Exp}|{Show(p.LibraryWins)}|{p.DuelsPlayed}|{p.AlleyDuels}",
            ["record"] = $"{Show(p.Wins)}|{Show(p.Losses)}",
            ["ngplus"] = $"{Show(p.MatchWins)}|{Sorted(p.Unlocks)}|{Show(p.LossStreaks)}|{p.Cycle}",
            ["seen"] = Sorted(p.Seen),
            ["extra"] = $"{Show(p.Wishlist)}|{p.WishlistFor}|{Sorted(p.CoversBought)}|{p.CoverWorn}|{p.Poster}|{p.Career.Title}|{p.StoryQueue.Count}:"
                        + $"{string.Join(".", p.StoryQueue.SelectMany(b => b.Events))}|{p.Plates.Count}|{Show(p.VoiceCounts)}",
            ["copies"] = $"{p.Collection.Total}|{p.Collection.NextId}|{string.Join(",", p.Collection.All.Select(c => c.Id + ":" + c.Code).OrderBy(x => x, StringComparer.Ordinal))}",
            ["book"] = $"{Show(p.Career.Totals)}|{string.Join(",", p.Career.Earned.Select(e => $"{e.Key}:{e.Value.Times}:{e.Value.Tier}").OrderBy(x => x, StringComparer.Ordinal))}|{p.Career.Decks.Count}|"
                       + $"{p.Calendar.Day}.{p.Calendar.Spent}.{p.Calendar.DuelsToday}.{p.Calendar.DuelsWeek}.{p.Calendar.PaidDp}",
            ["capsule"] = CapsuleSig(p),
            ["ante"] = p.AnteLive == null ? "-" : $"{p.AnteLive.Table}.{p.AnteLive.Seat}.{p.AnteLive.Held}",
        };
        var failRows = new Dictionary<string, List<string>>();
        void Fail(string loop, string why)
        {
            if (!failRows.TryGetValue(loop, out var list)) failRows[loop] = list = new List<string>();
            if (list.Count < 3) list.Add(why);
        }
        int steps = 0;
        Dictionary<string, int> SpentOf(string shown) =>
            shown.Length == 0 ? new Dictionary<string, int>() : shown.Split(',').ToDictionary(x => x.Substring(0, x.LastIndexOf('=')), x => int.Parse(x.Substring(x.LastIndexOf('=') + 1)));
        string[] stakeKinds = { Ledger.AlleyStake, Ledger.NoLimitsStake };
        // The rules of one step, by its kind:
        //  capsule: DP moves only by -price into sink (capsule.entry, capsule.deposit or capsule.frame) and +the table's pay (JAK-153: the
        //           round pay where a W or a played L lands, the finish share, the prizes and the deposit back where round 5 settles, each
        //           computed here from the rules and the result the step lands, never from CapsulePlay); only the capsule's own state may change.
        //  ngplus:  New Game+'s own fields (match wins, unlocks, loss streaks, the cycle, opponent "seen" keys) may change; nothing of value, nothing of the capsule.
        //  stake:   an alley stake held or settled: Dp + held falls by exactly what was spent under alley.stake/nolimits.stake; the record (wins, losses,
        //           streaks), the alley duel count and the stake itself may change; no DP earned, nothing of the capsule, no copy.
        //           stake-win as stake, and their card may join the collection (one copy).
        //  reload:  a save and load: nothing changes at all.
        // Where two long values first differ: a few characters each side.
        string Around(string x, string y)
        {
            int i = 0;
            while (i < x.Length && i < y.Length && x[i] == y[i]) i++;
            int from = Math.Max(0, i - 30);
            string Cut(string v) => v.Substring(Math.Min(from, v.Length), Math.Min(80, Math.Max(0, v.Length - from)));
            return x.Length + y.Length < 200 ? $"{x} -> {y}" : $"...{Cut(x)}... -> ...{Cut(y)}...";
        }
        int changedSteps = 0;   // steps after which some field of the save differed (the rest were refused or did nothing)
        var capsuleSinks = new HashSet<string> { Ledger.CapsuleEntry, Ledger.CapsuleDeposit, Ledger.CapsuleFrame };
        void Judge(string loop, Dictionary<string, string> b, Dictionary<string, string> a, Profile p, Dictionary<string, int> spends, Dictionary<string, int> earns, string kind)
        {
            steps++;
            if (b.Any(x => a[x.Key] != x.Value)) changedSteps++;
            var why = new List<string>();
            bool Same(params string[] keys) { foreach (var k in keys) if (a[k] != b[k]) { why.Add($"{k}: {Around(b[k], a[k])}"); return false; } return true; }
            int dp(Dictionary<string, string> s) => int.Parse(s["dp"]) + int.Parse(s["held"]);
            switch (kind)
            {
                case "capsule":
                {
                    int price = spends.Values.Sum(), pay = earns.Values.Sum();
                    if (int.Parse(a["dp"]) != int.Parse(b["dp"]) - price + pay)
                        why.Add($"DP {int.Parse(a["dp"]) - int.Parse(b["dp"]):+#,0;-#,0;0} (want {pay - price:+#,0;-#,0;0}: -{price} spent, +{pay} the table's pay)");
                    var want = SpentOf(b["spent"]);
                    foreach (var (k, v) in spends) if (v > 0) want[k] = want.GetValueOrDefault(k) + v;
                    if (a["spent"] != Show(want)) why.Add($"spent {b["spent"]} -> {a["spent"]}");
                    var wantEarned = SpentOf(b["earned"]);
                    foreach (var (k, v) in earns) if (v > 0) wantEarned[k] = wantEarned.GetValueOrDefault(k) + v;
                    if (a["earned"] != Show(wantEarned)) why.Add($"earned {Around(b["earned"], a["earned"])} (want +{Show(earns.Where(e => e.Value > 0).ToDictionary(e => e.Key, e => e.Value))})");
                    foreach (var k in spends.Keys.Where(k => spends[k] > 0 && !capsuleSinks.Contains(k))) why.Add($"a spend under {k}");
                    Same("held", "value", "record", "ngplus", "seen", "extra", "copies", "book", "ante");
                    break;
                }
                case "ngplus":
                    Same("dp", "held", "earned", "spent", "value", "record", "extra", "copies", "book", "capsule", "ante");
                    break;
                case "stake":
                case "stake-win":   // a stake won: their card joins the collection (one copy at most)
                {
                    var s0 = SpentOf(b["spent"]); var s1 = SpentOf(a["spent"]);
                    int lost = 0;
                    foreach (var k in s0.Keys.Union(s1.Keys))
                    {
                        int d = s1.GetValueOrDefault(k) - s0.GetValueOrDefault(k);
                        if (d == 0) continue;
                        if (!stakeKinds.Contains(k) || d < 0) why.Add($"spent {k} {d:+#,0;-#,0}");
                        else lost += d;
                    }
                    if (dp(a) != dp(b) - lost) why.Add($"Dp + held {dp(b)} -> {dp(a)} with {lost} lost");
                    Same("earned", "extra", "book", "capsule");
                    if (kind == "stake") Same("copies");
                    else if (int.Parse(a["copies"].Split('|')[0]) - int.Parse(b["copies"].Split('|')[0]) is < 0 or > 1) why.Add($"copies {b["copies"].Split('|')[0]} -> {a["copies"].Split('|')[0]}");
                    // Tokens, EXP and Library wins never move; an alley duel settled counts in DuelsPlayed and AlleyDuels.
                    if (a["value"].Split('|').Take(3).SequenceEqual(b["value"].Split('|').Take(3)) == false) why.Add($"value {b["value"]} -> {a["value"]}");
                    break;
                }
                case "reload":
                    Same("dp", "held", "earned", "spent", "value", "record", "ngplus", "seen", "extra", "copies", "book", "capsule", "ante");
                    break;
            }
            if (Ledger.Net(p) != p.Dp + Held(p) - Profile.StartingDp) why.Add($"ledger {Ledger.Net(p)} != Dp {p.Dp} + held {Held(p)} - 1000");
            if (!LedgerCheck.CapsuleEarnedOnlySources(p)) why.Add("a capsule.* key earned other than its three sources");
            if (Directory.GetFiles(scratch).Length > 0) why.Add("a file left in the scratch folder");
            if (why.Count > 0) Fail(loop, string.Join("; ", why));
        }
        // A capsule step. lands: the letter the step lands if a result lands (W, L for a loss played out, C conceded or left; null where no
        // result can land): the pay it may earn is the table's for that letter, computed here (CapsulePayOf), 0 if nothing landed.
        T Step<T>(string loop, Profile p, Func<T> act, int price = 0, string? sink = null, char? lands = null)
        {
            var b = Snap(p);
            var rb = RunOf(p);
            var r = act();
            Judge(loop, b, Snap(p), p, price > 0 ? new Dictionary<string, int> { [sink ?? "?"] = price } : noDp, CapsulePayOf(data, rb, p, lands), "capsule");
            return r;
        }
        // A capsule step whose spends depend on what it did (Start, BuyFrame): the loop's own expectation, given the result.
        T StepR<T>(string loop, Profile p, Func<T> act, Func<T, Dictionary<string, int>> spendsOf)
        {
            var b = Snap(p);
            var r = act();
            Judge(loop, b, Snap(p), p, spendsOf(r), noDp, "capsule");
            return r;
        }
        // A step that is not the capsule's (New Game+, a stake held or settled), with its own allowance.
        void StepAs(string loop, Profile p, Action act, string kind)
        {
            var b = Snap(p);
            act();
            Judge(loop, b, Snap(p), p, noDp, noDp, kind);
        }
        Profile Reload(string loop, Profile p)
        {
            var b = Snap(p);
            var back = RoundTrip(p);
            Judge(loop, b, Snap(back), back, noDp, noDp, "reload");
            return back;
        }
        void Verdict(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) bad++;
        }
        string Fails(string prefix) => string.Join(" | ", failRows.Where(f => f.Key.StartsWith(prefix, StringComparison.Ordinal)).Select(f => $"{f.Key}: {string.Join(" / ", f.Value)}"));
        bool Clean(string prefix) => !failRows.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal));
        string Tail(string prefix) => Clean(prefix) ? "" : "; " + Fails(prefix);

        // ---- the prices, computed here from the rules (never from CapsulePlay.Entry or FreeSeat) -----------------------------------
        int ExpectEntry(Capsules d, int level) => d.Rules.Entry + d.Rules.EntryStep * level;
        int ExpectDeposit(Capsules d, int level) => d.Level(level)?.Deposit ?? 0;
        // JAK-153: the free seat's line is Tape 0's seat plus its deposit, read from R2 here (CapsuleCheck.R2FreeBelow), never from the game.
        bool ExpectFree(Profile p, Capsules d, int level) => level == 0 && p.Dp < CapsuleCheck.R2FreeBelow && p.Capsule.Active == null && p.AnteLive == null;
        Dictionary<string, int> SeatSpends(Capsules d, int level, bool free) => free ? noDp
            : new Dictionary<string, int> { [Ledger.CapsuleEntry] = ExpectEntry(d, level), [Ledger.CapsuleDeposit] = ExpectDeposit(d, level) };
        bool PlayedEnd(DuelEnd e) => e == DuelEnd.Natural || e == DuelEnd.TurnCap || e == DuelEnd.YataLock;
        char? Letter(int winner, DuelEnd end) => winner == 0 ? 'W' : winner == 1 ? (PlayedEnd(end) ? 'L' : 'C') : null;
        int CapPay(Profile p) => p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) + p.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) + p.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack);

        // ---- capsule actions, each one guarded step ----------------------------------------------------------------------------
        CapsuleRun? StartPool(string loop, Profile p, int pool, int level, Action? sabotage = null)
        {
            bool free = ExpectFree(p, data, level);
            int entry = ExpectEntry(data, level);
            var run = StepR(loop, p, () => { var r = CapsulePlay.Start(p, data, box, pool, level); sabotage?.Invoke(); return r; }, r => r == null ? noDp : SeatSpends(data, level, free));
            if (run != null && run.Deposit != (free ? 0 : ExpectDeposit(data, level))) Fail(loop, $"the run holds a deposit of {run.Deposit}, the rules say {(free ? 0 : ExpectDeposit(data, level))}");
            if (run != null && run.Free != free) Fail(loop, $"the run says Free {run.Free}, the rules say {free}");
            return run;
        }
        CapsuleRun? Start(string loop, Profile p, int level, int slot = 0, Action? sabotage = null)
        {
            var shelf = CapsulePlay.Shelf(p, data, box, level);
            if (shelf.Count == 0) { Fail(loop, "an empty shelf"); return null; }
            return StartPool(loop, p, shelf[slot % shelf.Count].Pool, level, sabotage);
        }
        bool BuyFrame(string loop, Profile p) => StepR(loop, p, () => CapsulePlay.BuyFrame(p, data, box), ok => ok ? new Dictionary<string, int> { [Ledger.CapsuleFrame] = data.Rules.Frame } : noDp);
        VaultPool PoolOf(CapsuleRun a) => vault.Pools.First(x => x.Index == a.Pool);
        string DeckKey(Deck d) => string.Join(".", d.Main.OrderBy(c => c)) + "|" + string.Join(".", d.Extra.OrderBy(c => c)) + "|" + d.Side.Count;
        int autoBuilds = 0, autoMatches = 0;
        // Reveals every pack (one step each), then saves a deck through SetDeck (which must take it) and goes to the seat: the pool's stored deck,
        // or with auto AutoBuild's deck, which must equal the vault's stored one.
        void Build(string loop, Profile p, bool auto = false)
        {
            // Only where a deck can be saved: packs to open, building, or at the seat with nothing live (SetDeck refuses the rest by design).
            if (p.Capsule.Active is not CapsuleRun a || a.Phase == CapsulePhase.Duel || p.Capsule.Live != null) return;
            for (int k = 0; k < 20 && a.Phase == CapsulePhase.Open; k++) Step(loop, p, () => { CapsulePlay.RevealPack(p.Capsule); return 0; });
            var deck = PoolOf(a).Deck.Clone();
            if (auto)
            {
                var built = Step(loop, p, () => CapsulePlay.AutoBuild(p.Capsule, cards));
                autoBuilds++;
                if (DeckKey(built) == DeckKey(deck)) autoMatches++;
                else Fail(loop, "AutoBuild's deck differs from the vault's stored deck");
                deck = built;
            }
            bool set = Step(loop, p, () => CapsulePlay.SetDeck(p.Capsule, deck, cards));
            Step(loop, p, () => { CapsulePlay.ToSeat(p.Capsule); return 0; });
            if (!set || a.Phase != CapsulePhase.Seat) Fail(loop, $"SetDeck refused the pool's own deck ({string.Join("; ", CapsulePlay.DeckProblems(p.Capsule, deck, cards).Take(2))})");
        }
        CapsuleDuelResult? Round(string loop, Profile p, int winner, DuelEnd end = DuelEnd.Natural, Action? sabotage = null)
        {
            if (p.Capsule.Active == null) return null;
            Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
            return Step(loop, p, () => { var r = CapsulePlay.RecordDuel(p, data, winner, end); sabotage?.Invoke(); return r; }, lands: Letter(winner, end));
        }
        // A forfeit settles a live duel as left (a C) first.
        CapsuleDuelResult? ForfeitStep(string loop, Profile p, Action? sabotage = null) =>
            Step(loop, p, () => { var r = CapsulePlay.Forfeit(p, data); sabotage?.Invoke(); return r; }, lands: 'C');
        AlleyOpponent? AlleySeat(Profile q) => BackAlley.Lineup(q, alley.Data, alleyTable, alley.Ctx).FirstOrDefault(x => x.Seat == BackAlley.NextSeat(q, alley.Data, alleyTable));
        bool HoldStake(string loop, Profile p)
        {
            bool held = false;
            StepAs(loop, p, () => { var o = AlleySeat(p); held = o != null && Ante.Hold(p, alley.Data, alleyTable, o, null, none, alley.Ctx) != null; }, "stake");
            return held;
        }
        string Pile(CapsuleRun a) => string.Join(";", a.Packs.Select(k => k.Set + ":" + string.Join(",", k.Pulls.Select(x => $"{x.Code}@{x.Rarity}"))));
        string ShelfOf(Profile p) => p.Capsule.Boxes.TryGetValue(box, out var b) ? string.Join(",", b.Shelf) : "";
        string Seq(int bits) => new string(Enumerable.Range(0, 5).Select(i => (bits >> i & 1) == 1 ? 'W' : 'L').ToArray());

        // The save-text invariant: lines that may differ around capsules played through CapsulePlay alone.
        bool CapsuleLine(string l) => l.StartsWith("capsule", StringComparison.Ordinal) || l.StartsWith("dp ", StringComparison.Ordinal)
                                      || l.StartsWith("spent capsule.", StringComparison.Ordinal) || l.StartsWith("earned capsule.", StringComparison.Ordinal)
                                      || l.StartsWith("seen ", StringComparison.Ordinal)
                                      || l.StartsWith("voice ", StringComparison.Ordinal);
        List<string> TextDiff(string before, string after, Func<string, bool> allowed)
        {
            var b = before.Split('\n').GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var a = after.Split('\n').GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            var diff = new List<string>();
            foreach (var key in b.Keys.Union(a.Keys))
                if (b.GetValueOrDefault(key) != a.GetValueOrDefault(key) && !allowed(key))
                    diff.Add((b.GetValueOrDefault(key) > a.GetValueOrDefault(key) ? "-" : "+") + key);
            return diff;
        }
        var textDiffs = new Dictionary<string, List<string>>();
        int textChecks = 0;
        void Record(string loop, List<string> d)
        {
            if (d.Count == 0) return;
            if (!textDiffs.TryGetValue(loop, out var list)) textDiffs[loop] = list = new List<string>();
            list.AddRange(d.Take(4 - Math.Min(4, list.Count)));
        }
        void SaveInvariant(string loop, string before, Profile p)
        {
            textChecks++;
            Record(loop, TextDiff(before, SaveText(p), CapsuleLine));
        }
        // The narrower rule where New Game+ or an alley stake ran too: a control run of the same non-capsule steps from the same start. A line may
        // differ between start and end only if it is a capsule line, or it differs the same way between start and the control's end.
        void ControlInvariant(string loop, string start, string end, string control)
        {
            textChecks++;
            var allowed = new HashSet<string>(TextDiff(start, control, _ => false));
            Record(loop, TextDiff(start, end, _ => false).Where(x => !CapsuleLine(x.Substring(1)) && !allowed.Contains(x)).ToList());
        }
        string TextTail(string loop) => textDiffs.TryGetValue(loop, out var l) && l.Count > 0 ? "; save lines changed: " + string.Join(" | ", l) : "";
        bool TextClean(string prefix) => !textDiffs.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal));


        // ---- C0. The guard itself -------------------------------------------------------------------------------------------------
        {
            var g = Fresh();
            uint code = vault.Pools[0].Packs[0].Pulls[0].Code;
            Step("C0 earn", g, () => { g.Earn(Ledger.Sell, 5); return 0; });
            Step("C0 token", g, () => g.Tokens++);
            Step("C0 win", g, () => g.Wins["vera"] = g.Wins.GetValueOrDefault("vera") + 1);
            Step("C0 copy", g, () => { g.Collection.Add(code, Rarity.Common, 1, CopySource.Shop, 0); return 0; });
            Step("C0 unquoted", g, () => g.Spend(Ledger.CapsuleEntry, 700));
            Step("C0 other sink", g, () => g.Spend(Ledger.Mats, 700), 700, Ledger.Mats);
            Step("C0 career", g, () => g.Career.Totals["duels"] = 1);
            Step("C0 no line", g, () => g.Dp -= 1, 1, Ledger.CapsuleEntry);
            var h = Fresh();
            Step("C0 seen", h, () => h.Seen.Add("capsule-test"));
            Step("C0 wishlist", h, () => h.Wishlist[code] = 1);
            Step("C0 cover", h, () => h.CoversBought.Add("x"));
            Step("C0 title", h, () => h.Career.Title = "x");
            Step("C0 tier", h, () => h.Career.Earned["victor"] = new AccRecord { Id = "victor", Tier = 1, First = "2026-12-01" });
            Step("C0 round pay unlanded", h, () => { h.Earn(Ledger.CapsuleRound, 600); return 0; });
            var q = Fresh();
            Step("C0 entry", q, () => q.Spend(Ledger.CapsuleEntry, 700), 700, Ledger.CapsuleEntry);
            Step("C0 deposit", q, () => q.Spend(Ledger.CapsuleDeposit, 750), 750, Ledger.CapsuleDeposit);
            Step("C0 frame", q, () => q.Spend(Ledger.CapsuleFrame, 2500), 2500, Ledger.CapsuleFrame);
            // JAK-153: a real round's table pay passes; one DP more, a W paid as an L, a C paid, are each caught.
            var w = Fresh();
            Start("C0 round", w, 0); Build("C0 round", w);
            Round("C0 round", w, 0); Round("C0 round", w, 1, DuelEnd.TurnCap);
            Round("C0 round +1", w, 0, sabotage: () => w.Earn(Ledger.CapsuleRound, 1));
            Round("C0 C paid", w, 1, DuelEnd.Conceded, sabotage: () => w.Earn(Ledger.CapsuleRound, 50));
            Round("C0 finish short", w, 0, sabotage: () => w.Spend(Ledger.Mats, 1));
            var names = new[] { "C0 earn", "C0 token", "C0 win", "C0 copy", "C0 unquoted", "C0 other sink", "C0 career", "C0 no line", "C0 seen", "C0 wishlist", "C0 cover", "C0 title", "C0 tier",
                                "C0 round pay unlanded", "C0 round +1", "C0 C paid", "C0 finish short" };
            var caught = names.Where(failRows.ContainsKey).ToList();
            bool ok = caught.Count == names.Length && !failRows.ContainsKey("C0 entry") && !failRows.ContainsKey("C0 deposit") && !failRows.ContainsKey("C0 frame") && !failRows.ContainsKey("C0 round");
            foreach (var k in failRows.Keys.Where(k => k.StartsWith("C0", StringComparison.Ordinal)).ToList()) failRows.Remove(k);
            Verdict($"C0 the step guard catches a DP grant, a token, a win, a copy added, an unquoted spend, a spend under another kind, a Scorebook move, a Dp write "
                    + $"with no ledger line, a seen key, a wishlist line, a cover, a title, a career tier, round pay with no round landed, a round paid 1 DP over the table, a C paid "
                    + $"and a finish short ({caught.Count} of {names.Length}), and passes a quoted entry, deposit and frame and a sitting's real round pay", ok);
        }

        // ---- C0b. The owner's decided numbers, read from campaign/capsules.txt (CAPSULE-ECONOMY 1-3) -----------------------------
        {
            var pr = data;
            if (Br("prices")) { pr = CapsuleCheck.FixtureData(cards, catalog, root, roster); pr.Rules.EntryStep = 150; }
            var text = File.ReadAllText(Path.Combine(root, "campaign", Capsules.FileName));
            int Field(string name)
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^rule:.*?(?:^|\|)\s*" + System.Text.RegularExpressions.Regex.Escape(name) + @"\s+(\d+)\s*(?:\||$)");
                return m.Success ? int.Parse(m.Groups[1].Value) : -1;
            }
            int entry = Field("entry"), step = Field("entry-step"), frame = Field("frame"), freeBelow = Field("free-below"), payMax = Field("pay-max");
            var byLevel = Enumerable.Range(0, 5).Select(l => CapsulePlay.Entry(pr, l)).ToList();
            var byRules = Enumerable.Range(0, 5).Select(l => ExpectEntry(pr, l)).ToList();
            // JAK-153: the pay columns of each level: line, read from the text and as parsed, against R2.
            if (Br("paytable")) { if (ReferenceEquals(pr, data)) pr = CapsuleCheck.FixtureData(cards, catalog, root, roster); pr.Level(4)!.Prize5 = 6800; }
            int LevelField(int level, string name)
            {
                var m = System.Text.RegularExpressions.Regex.Match(text, @"(?m)^level:\s*" + level + @"\s*\|.*?\|\s*" + System.Text.RegularExpressions.Regex.Escape(name) + @"\s+(\d+)\s*(?:\||$)");
                return m.Success ? int.Parse(m.Groups[1].Value) : -1;
            }
            string[] payKeys = { "deposit", "win", "loss", "finish", "prize4", "prize5" };
            var inText = Enumerable.Range(0, 5).Select(l => payKeys.Select(k => LevelField(l, k)).ToArray()).ToList();
            var parsed = Enumerable.Range(0, 5).Select(l => pr.Level(l) is CapsuleLevel lv ? new[] { lv.Deposit, lv.WinPay, lv.LossPay, lv.FinishBonus, lv.Prize4, lv.Prize5 } : new int[6]).ToList();
            bool payOk = Enumerable.Range(0, 5).All(l => inText[l].SequenceEqual(CapsuleCheck.R2[l].Skip(1)) && parsed[l].SequenceEqual(inText[l]))
                         && payMax == CapsuleCheck.R2PayMax && pr.Rules.PayMax == payMax && Enumerable.Range(0, 5).All(l => CapsuleCheck.R2[l][0] == byLevel[l]);
            // The free seat's line is derived (Tape 0's seat plus its deposit): no free-below rule in the text, 1,450 parsed and derived.
            bool ok = entry == 700 && step == 200 && frame == 2500 && freeBelow == -1
                      && pr.Rules.Entry == entry && pr.Rules.EntryStep == step && pr.Rules.Frame == frame
                      && pr.Rules.FreeBelow == CapsuleCheck.R2FreeBelow && CapsulePlay.FreeBelow(pr) == CapsuleCheck.R2FreeBelow
                      && byLevel.SequenceEqual(new[] { 700, 900, 1100, 1300, 1500 }) && byRules.SequenceEqual(byLevel) && payOk;
            Verdict($"C0b the owner's numbers in campaign/capsules.txt: entry {entry}, entry-step {step}, frame {frame}, free-below {(freeBelow < 0 ? "none (derived)" : freeBelow.ToString())}; "
                    + $"parsed {pr.Rules.Entry}/{pr.Rules.EntryStep}/{pr.Rules.Frame}, the free seat's line {pr.Rules.FreeBelow}/{CapsulePlay.FreeBelow(pr)} (rules/derived); the entry by level {string.Join("/", byLevel)} (CapsulePlay.Entry) and {string.Join("/", byRules)} (the rules, here) "
                    + "(want 700/900/1,100/1,300/1,500, frame 2,500, the free seat under 1,450 = Tape 0's seat plus its deposit); the pay (JAK-153 R2: deposit, win, loss, finish, prize4, prize5 a tape) in the text "
                    + $"{string.Join(" / ", inText.Select(x => string.Join(",", x)))}, parsed the same ({Enumerable.Range(0, 5).Count(l => parsed[l].SequenceEqual(inText[l]))} of 5), pay-max {payMax} (want R2's)", ok);
        }

        // ---- C1. Each level x all 243 W/L/C results of five, and a draw replay at each round ----------------------------------------
        {
            var p = Fresh();
            int capsules = 0, badDelta = 0, badCounter = 0, refusedSecond = 0, finishedWrong = 0, draws = 0, pins = 0, shelfWrong = 0, overMax = 0, gameDiffers = 0, mostPaid = 0;
            var charges = new Dictionary<int, int>();
            var plans = new List<(int level, string seq, int drawAt)>();
            // JAK-153: W a win, L a loss played out (Natural, TurnCap and YataLock in turn), C a loss conceded or left (in turn).
            string Seq3(int code) { var c = new char[5]; for (int i = 0; i < 5; i++) { c[i] = "WLC"[code % 3]; code /= 3; } return new string(c); }
            for (int level = 0; level <= 4; level++)
            {
                for (int code = 0; code < 243; code++) plans.Add((level, Seq3(code), -1));
                for (int r = 0; r < 5; r++) plans.Add((level, "WLWLW", r));
            }
            var lossEnds = new[] { DuelEnd.Natural, DuelEnd.TurnCap, DuelEnd.YataLock };
            var cEnds = new[] { DuelEnd.Conceded, DuelEnd.Left };
            int endTurn = 0;
            int planNo = 0;
            foreach (var (level, seq, drawAt) in plans)
            {
                string loop = $"C1 L{level} {seq}" + (drawAt >= 0 ? $" draw@{drawAt + 1}" : "");
                CapsulePlay.Shelf(p, data, box, level);
                string before = SaveText(p);
                int dp0 = p.Dp, counter0 = p.Capsule.Counter, entrySpent0 = p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry), finished0 = p.Capsule.Finished;
                int entry = ExpectEntry(data, level);
                bool breakHere = planNo++ == 7, firstOfLevel = drawAt < 0 && seq == "WWWWW";
                var shelfBefore = p.Capsule.Boxes[box].Shelf.ToList();
                var run = Start(loop, p, level, planNo, Br("c1") && breakHere ? () => p.Spend(Ledger.CapsuleEntry, entry) : null);
                if (run == null) { Fail(loop, "could not start: " + CapsulePlay.Blocked(p, data, box, p.Capsule.Boxes[box].Shelf[0], level)); continue; }
                capsules++;
                int counter = p.Capsule.Counter;
                if (counter != counter0 + 1 || run.Counter != counter) badCounter++;
                charges[counter] = charges.GetValueOrDefault(counter) + (p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry) - entrySpent0) / Math.Max(1, entry);
                if (Start(loop, p, level) == null) refusedSecond++; // a second payment while one is active: refused, nothing charged
                Build(loop, p, auto: firstOfLevel);
                for (int r = 0; r < 5; r++)
                {
                    if (r == drawAt) { var d = Round(loop, p, 2); if (d?.Draw == true) draws++; }
                    char c = seq[r];
                    var end = c == 'W' ? DuelEnd.Natural : c == 'L' ? lossEnds[endTurn++ % 3] : cEnds[endTurn++ % 2];
                    var res = Round(loop, p, c == 'W' ? 0 : 1, end, Br("c1pay") && planNo == 10 && r == 2 ? () => p.Earn(Ledger.CapsuleRound, 1) : null);
                    if (r == 4 && (res == null || !res.Over || res.Wins != seq.Count(x => x == 'W'))) finishedWrong++;
                    if (r == 4 && res?.Pinned == true) pins++;
                }
                if (breakHere && Br("ledger")) Step(loop, p, () => p.Dp -= 1);
                if (breakHere && Br("collection")) Step(loop, p, () => { p.Collection.Add(run.Packs[0].Pulls[0].Code, Rarity.Common, 1, CopySource.Shop, 0); return 0; });
                if (breakHere && Br("savetext")) p.Wishlist[run.Packs[0].Pulls[0].Code] = 1;
                // The whole sitting: DP moved by the table's pay less the seat (the deposit came back), never above pay-max; the game's SittingPay agrees.
                int table = CapsuleCheck.Table(data, level, seq).Total;
                mostPaid = Math.Max(mostPaid, table);
                if (table > data.Rules.PayMax) overMax++;
                if (CapsulePlay.SittingPay(data, level, seq, false) != table) gameDiffers++;
                if (p.Dp - dp0 != table - entry) badDelta++;
                if (p.Capsule.Finished != finished0 + 1 || p.Capsule.Active != null) finishedWrong++;
                // The shelf after a finish: the finished pool leaves its slot for a pool that was not on the shelf; the other slots stay.
                var shelfAfter = p.Capsule.Boxes[box].Shelf;
                int slotOf = shelfBefore.IndexOf(run.Pool);
                if (slotOf < 0 || shelfAfter.Count != shelfBefore.Count || shelfBefore.Contains(shelfAfter[slotOf])
                    || Enumerable.Range(0, shelfBefore.Count).Any(i => i != slotOf && shelfAfter[i] != shelfBefore[i])) shelfWrong++;
                SaveInvariant("C1", before, p);
            }
            int twice = charges.Count(c => c.Value > 1);
            Verdict($"C1 each level 0-4 x all 243 W/L/C results of five (L played out Natural, TurnCap or YataLock; C conceded or left) and a draw replay at each round: {capsules} capsules "
                    + $"({draws} draws replayed, {pins} 5-0s pinned), {steps} steps guarded so far, each round's and each finish's pay the table's; per capsule DP = the table's pay - the seat "
                    + $"exactly ({badDelta} not; the deposit back), never above pay-max {data.Rules.PayMax:N0} ({overMax} over; the most {mostPaid:N0}), CapsulePlay.SittingPay the same ({gameDiffers} not); "
                    + $"the counter +1 a seat ({badCounter} not), {twice} counter values charged twice, a second payment while active refused "
                    + $"{refusedSecond} of {capsules}; the finished pool's slot refilled with a pool not on the shelf, the other two kept ({capsules - shelfWrong} of {capsules}); AutoBuild run for "
                    + $"real on the first capsule of each level and equal to the vault's stored deck ({autoMatches} of {autoBuilds}); the save text around each whole capsule differs only in "
                    + $"capsule, dp, spent and earned capsule.*, seen and voice lines ({textChecks} capsules)"
                    + Tail("C1") + TextTail("C1"),
                Clean("C1") && !textDiffs.ContainsKey("C1") && capsules == plans.Count && badDelta == 0 && badCounter == 0 && twice == 0 && refusedSecond == capsules
                && finishedWrong == 0 && draws == 25 && charges.Count == capsules && shelfWrong == 0 && autoBuilds == 5 && autoMatches == 5 && overMax == 0 && gameDiffers == 0
                && mostPaid == data.Rules.PayMax);
        }

        // ---- C2. A forfeit at every step, then the same capsule paid again --------------------------------------------------------
        {
            var p = Fresh();
            var points = new List<string> { "paid" };
            for (int k = 1; k <= data.Rules.Packs; k++) points.Add("pack " + k);
            points.AddRange(new[] { "build", "seat", "live" });
            for (int r = 1; r < data.Rules.Rounds; r++) points.Add("round " + r);
            int samePile = 0, sameShelf = 0, sameSeed = 0, liveSettled = 0, refunds = 0, badDp = 0, i = 0;
            int seat1 = ExpectEntry(data, 1) + ExpectDeposit(data, 1);
            foreach (var point in points)
            {
                string loop = "C2 " + point;
                CapsulePlay.Shelf(p, data, box, 1);
                string shelf0 = ShelfOf(p), before = SaveText(p);
                int dp0 = p.Dp, slot = i++ % 3;
                int earned0 = p.DpEarned.Values.Sum(), round0 = p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound);
                string landed = "";   // the letters the point lands before the forfeit (the rounds below play r % 2: odd a loss, even a win)
                var first = Start(loop, p, 1, slot);
                if (first == null) { Fail(loop, "could not start"); continue; }
                string pile1 = Pile(first);
                uint seed1 = first.Seed;
                bool shelfOk = ShelfOf(p) == shelf0;
                // Up to the point.
                if (point.StartsWith("pack ")) for (int k = int.Parse(point.Substring(5)); k > 0; k--) Step(loop, p, () => { CapsulePlay.RevealPack(p.Capsule); return 0; });
                if (point == "build") while (first.Phase == CapsulePhase.Open) Step(loop, p, () => { CapsulePlay.RevealPack(p.Capsule); return 0; });
                if (point is "seat" or "live" || point.StartsWith("round ")) Build(loop, p);
                if (point == "live") Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                if (point.StartsWith("round ")) for (int r = int.Parse(point.Substring(6)); r > 0; r--) { Round(loop, p, r % 2); landed += r % 2 == 0 ? 'W' : 'L'; }
                var settled = ForfeitStep(loop, p, Br("c2") && point == "seat" ? () => p.Earn(Ledger.CapsuleEntry, ExpectEntry(data, 1)) : null);
                if (Br("shelf") && point == "pack 3") { var bs = p.Capsule.Boxes[box]; bs.Shelf.Reverse(); }
                if (point == "live" && settled?.Recorded == true && !settled.Won) liveSettled++;
                if (point != "live" && settled != null) Fail(loop, "a forfeit with nothing live returned a result");
                shelfOk &= ShelfOf(p) == shelf0;
                p = RoundTrip(p);
                shelfOk &= ShelfOf(p) == shelf0;
                int pool = first.Pool;
                var pp = p;
                var again = StartPool(loop, pp, pool, 1);
                shelfOk &= ShelfOf(p) == shelf0;
                if (again != null && Pile(again) == pile1) samePile++;
                if (again != null && again.Seed == seed1) sameSeed++;
                if (shelfOk) sameShelf++;
                ForfeitStep(loop, p);
                // JAK-153: the round pay landed is kept, nothing else earned (no refund, no finish, no deposit back); the seat and deposit lost twice.
                int roundPay = CapsuleCheck.Table(data, 1, landed).Round;
                if (p.DpEarned.Values.Sum() - earned0 != roundPay || p.DpEarned.GetValueOrDefault(Ledger.CapsuleRound) - round0 != roundPay) refunds++;
                if (p.Dp - dp0 != -2 * seat1 + roundPay) badDp++;
                SaveInvariant("C2", before, p);
            }
            // Round 5 left live and the sitting forfeited: the live duel settles as left (a C, no loss pay), which finishes the sitting, so the
            // finish share for the four played, the prizes and the deposit come back (R7).
            var liveRows = new List<string>();
            int liveOk = 0;
            foreach (var four in new[] { "WWWW", "WLWL" })
            {
                string loop = "C2 round 5 live " + four;
                CapsulePlay.Shelf(p, data, box, 1);
                string before = SaveText(p);
                int dp0 = p.Dp;
                if (Start(loop, p, 1) == null) { Fail(loop, "could not start"); continue; }
                Build(loop, p);
                foreach (var c in four) Round(loop, p, c == 'W' ? 0 : 1);
                Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                var settled = ForfeitStep(loop, p, Br("c2live") && four == "WWWW" ? () => p.Earn(Ledger.CapsuleDepositBack, 1) : null);
                var t = CapsuleCheck.Table(data, 1, four + "C");
                bool good = settled != null && settled.Recorded && settled.Over && !settled.Played && settled.RoundPay == 0 && settled.FinishPay == t.Bonus && settled.PrizePay == t.Prizes
                            && settled.DepositBack == ExpectDeposit(data, 1) && p.Capsule.Active == null && p.Dp - dp0 == t.Total - ExpectEntry(data, 1);
                if (good) liveOk++;
                liveRows.Add($"{four}+C {p.Dp - dp0:+#,0;-#,0;0} (finish {settled?.FinishPay}, prizes {settled?.PrizePay}, deposit {settled?.DepositBack})");
                SaveInvariant("C2", before, p);
            }
            Verdict($"C2 a forfeit at every step ({points.Count} points: paid, each of {data.Rules.Packs} packs, build, seat, a live duel, after rounds 1-{data.Rules.Rounds - 1}), then the same capsule "
                    + $"paid again: no refund, finish or deposit back, only the round pay landed kept ({refunds} earned otherwise), DP -2 seats and deposits plus that pay each ({badDp} not), the shelf "
                    + $"identical before Start, after Start, after Forfeit, after a save and load and after the second payment ({sameShelf} of {points.Count}), the same pile ({samePile}) and seed "
                    + $"({sameSeed}); the live duel settled as a loss ({liveSettled}); round 5 left live and forfeited settles as left and finishes, paying the finish, the prizes and the deposit "
                    + $"but no loss pay ({liveOk} of 2: {string.Join(", ", liveRows)}); the save text differs only in capsule, dp, spent and earned capsule.* lines" + Tail("C2") + TextTail("C2"),
                Clean("C2") && !textDiffs.ContainsKey("C2") && refunds == 0 && badDp == 0 && sameShelf == points.Count && samePile == points.Count && sameSeed == points.Count && liveSettled == 1
                && liveOk == 2);
        }

        // ---- C3. Quit and reload mid-duel at each round ------------------------------------------------------------------------
        {
            var p = Fresh();
            int settledLoss = 0, sameSeat = 0, secondNull = 0, noCharge = 0, kept = 0;
            for (int round = 1; round <= data.Rules.Rounds; round++)
            {
                string loop = "C3 round " + round;
                CapsulePlay.Shelf(p, data, box, 2);
                string before = SaveText(p);
                if (Start(loop, p, 2, round) == null) { Fail(loop, "could not start"); continue; }
                Build(loop, p);
                for (int r = 1; r < round; r++) Round(loop, p, 0);
                var a0 = p.Capsule.Active!;
                string pile = Pile(a0);
                uint seedBefore = a0.Seed;
                int counter = a0.Counter, dp0 = p.Dp;
                var seat = CapsulePlay.Next(p.Capsule, data, roster);
                Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                p = RoundTrip(p);
                if (Br("c3")) p.Capsule.Active!.Seed ^= 0x5EEDu;
                var pp = p;
                var seatAfter = CapsulePlay.Next(pp.Capsule, data, roster);
                var res = Step(loop, pp, () => CapsulePlay.SettleLive(pp, data), lands: 'C');
                var again = Step(loop, pp, () => CapsulePlay.SettleLive(pp, data), lands: 'C');
                if (res?.Recorded == true && !res.Won && !res.Draw) settledLoss++;
                if (again == null) secondNull++;
                // The seat the settled loss was recorded against is the one shown before the duel: the run's last seat met, or (round 5, the capsule over)
                // the box's met-history marking that pool with this capsule's counter.
                bool metIt = p.Capsule.Active is CapsuleRun ar ? ar.SeatsMet.Count == round && ar.SeatsMet[^1] == seat.Pool
                             : p.Capsule.Boxes[box].Met.TryGetValue(seat.Pool, out var metAt) && metAt == counter;
                if (seatAfter.Pool == seat.Pool && seatAfter.Opponent.Id == seat.Opponent.Id && metIt) sameSeat++;
                // No second charge: DP moved only by the table's pay for the settle (a C: nothing, or at round 5 the finish and the deposit).
                if (p.Dp - dp0 == (res?.FinishPay ?? 0) + (res?.PrizePay ?? 0) + (res?.DepositBack ?? 0) && (res?.RoundPay ?? 1) == 0) noCharge++;
                if (p.Capsule.Active is CapsuleRun a && (Pile(a) != pile || a.Seed != seedBefore || a.Counter != counter)) Fail(loop, "the pile, seed or counter changed across the reload");
                else kept++;
                for (int g = 0; g < 6 && p.Capsule.Active != null; g++) Round(loop, p, 0);
                SaveInvariant("C3", before, p);
            }
            Verdict($"C3 quit and reload with a duel live at each round 1-{data.Rules.Rounds}: settled as one loss ({settledLoss}), a second SettleLive finds nothing ({secondNull}), "
                    + $"no second charge ({noCharge}), the same seat and character before and after ({sameSeat}), pile, seed and counter kept ({kept}); the save text around each "
                    + "capsule differs only in capsule, dp, spent and earned capsule.*, seen and voice lines" + Tail("C3") + TextTail("C3"),
                Clean("C3") && TextClean("C3") && settledLoss == data.Rules.Rounds && secondNull == data.Rules.Rounds && noCharge == data.Rules.Rounds && sameSeat == data.Rules.Rounds && kept == data.Rules.Rounds);
        }

        // ---- C4. A save and load after every step, against a twin that never reloads ---------------------------------------------------
        {
            int sameTrace = 0, sameText = 0, runs = 0, reloads = 0;
            var firstDiff = new List<string>();
            foreach (var (level, seq) in new[] { (0, "WLWWL"), (1, "WWWWW"), (2, "LLLLL"), (3, "WWWWL"), (4, "WWWWW") })
            {
                string loop = $"C4 L{level} {seq}";
                var start = Fresh();
                var startPath = Path.Combine(scratchSaves, $"c4-{level}.txt");
                start.Save(startPath, backup: false);
                (string text, List<string> trace) Drive(bool reload, bool sabotage)
                {
                    var p = LoadFile(startPath);
                    var trace = new List<string>();
                    string before = SaveText(p);
                    void After()
                    {
                        var a = p.Capsule.Active;
                        var seat = a != null && a.Phase is CapsulePhase.Seat or CapsulePhase.Duel ? CapsulePlay.Next(p.Capsule, data, roster) : null;
                        trace.Add($"dp {p.Dp} spent {p.DpSpent.GetValueOrDefault(Ledger.CapsuleEntry)} phase {a?.Phase} round {a?.Round} results {a?.Results} pool {a?.Pool} "
                                  + $"seat {seat?.Pool}:{seat?.Opponent.Id} live {p.Capsule.Live} counter {p.Capsule.Counter} shelf {ShelfOf(p)}");
                        if (reload) { p = RoundTrip(p); reloads++; }
                    }
                    CapsulePlay.Shelf(p, data, box, level);
                    var pool = p.Capsule.Boxes[box].Shelf[level % 3];
                    StartPool(loop, p, pool, level);
                    After();
                    if (sabotage && Br("c4")) Step(loop, p, () => p.Spend(Ledger.CapsuleEntry, ExpectEntry(data, level)));
                    if (sabotage && Br("capsulekey")) Step(loop, p, () => { p.Earn("capsule.x", 1); return 0; });
                    while (p.Capsule.Active?.Phase == CapsulePhase.Open) { Step(loop, p, () => { CapsulePlay.RevealPack(p.Capsule); return 0; }); After(); }
                    var a0 = p.Capsule.Active!;
                    if (!Step(loop, p, () => CapsulePlay.SetDeck(p.Capsule, PoolOf(p.Capsule.Active!).Deck.Clone(), cards))) Fail(loop, "SetDeck refused the pool's own deck"); After();
                    Step(loop, p, () => { CapsulePlay.ToSeat(p.Capsule); return 0; }); After();
                    for (int r = 0; r < 5 && p.Capsule.Active != null; r++)
                    {
                        if (r == 1)
                        {
                            Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; }); After();
                            Step(loop, p, () => CapsulePlay.RecordDuel(p, data, 2, DuelEnd.Natural), lands: null); After();
                        }
                        Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; }); After();
                        Step(loop, p, () => CapsulePlay.RecordDuel(p, data, seq[r] == 'W' ? 0 : 1, DuelEnd.Natural), lands: seq[r] == 'W' ? 'W' : 'L'); After();
                    }
                    SaveInvariant("C4", before, p);
                    return (SaveText(p), trace);
                }
                var twin = Drive(reload: false, sabotage: false);
                var hopped = Drive(reload: true, sabotage: true);
                runs++;
                if (twin.trace.SequenceEqual(hopped.trace)) sameTrace++;
                else if (firstDiff.Count < 2) firstDiff.Add(twin.trace.Zip(hopped.trace).Where(x => x.First != x.Second).Select(x => $"{x.First} / {x.Second}").FirstOrDefault() ?? "trace lengths differ");
                if (twin.text == hopped.text) sameText++;
                else if (firstDiff.Count < 3) firstDiff.Add("final save: " + string.Join(" | ", TextDiff(twin.text, hopped.text, _ => false).Take(3)));
            }
            Verdict($"C4 a save and load after every step of {runs} whole capsules (levels 0-4, a draw each, {reloads} reloads) against a twin that never reloads: the same DP, entry, "
                    + $"phase, round, pool, seat and character after every step ({sameTrace} of {runs}) and the same final save text ({sameText} of {runs}): no second charge, no reroll"
                    + (firstDiff.Count > 0 ? "; first difference: " + string.Join(" | ", firstDiff) : "") + Tail("C4") + TextTail("C4"),
                Clean("C4") && !textDiffs.ContainsKey("C4") && sameTrace == runs && sameText == runs && runs == 5);
        }

        // ---- C5. The free seat ------------------------------------------------------------------------------------------------------
        // JAK-153: no deposit, nothing as rounds land, at the finish the table less the level-0 seat (never below 0); a forfeit pays nothing.
        {
            int seat0 = ExpectEntry(data, 0), dep0 = ExpectDeposit(data, 0), line = CapsuleCheck.R2FreeBelow, low = line - 1;
            var p699 = Fresh(low, levelOpen: 0);
            string before699 = SaveText(p699);
            bool offered699 = CapsulePlay.FreeSeat(p699, data, 0);
            var free = Start("C5 699", p699, 0, 0, Br("c5") ? () => p699.Spend(Ledger.CapsuleEntry, 1) : null);
            bool freeOk = free != null && free.Free && free.Deposit == 0 && p699.Dp == low;
            bool refusedActive = !CapsulePlay.FreeSeat(p699, data, 0) && Start("C5 699", p699, 0, 1) == null;
            Build("C5 699", p699);
            bool quiet = true;
            for (int r = 0; r < 5; r++)
            {
                Round("C5 699", p699, 0, sabotage: Br("c5pay") && r == 1 ? () => p699.Earn(Ledger.CapsuleRound, CapsuleCheck.R2[0][2]) : null);
                if (r < 4) quiet &= p699.Dp == low && CapPay(p699) == 0;
            }
            int freePay = CapsuleCheck.Table(data, 0, "WWWWW").Total - seat0;
            bool paid50 = quiet && p699.Dp == low + freePay && p699.DpEarned.GetValueOrDefault(Ledger.CapsuleFinish) == freePay && CapPay(p699) == freePay;
            SaveInvariant("C5", before699, p699);
            // A winless free sitting played out (the table, 650, is under the seat): nothing at all, through the game.
            var pz = Fresh(low, levelOpen: 0);
            string beforeZ = SaveText(pz);
            var freeZ = Start("C5 0-5", pz, 0, 2);
            bool zeroOk = false;
            if (freeZ != null)
            {
                Build("C5 0-5", pz);
                for (int r = 0; r < 5; r++) Round("C5 0-5", pz, 1, DuelEnd.Natural);
                zeroOk = freeZ.Free && pz.Capsule.Active == null && pz.Dp == low && CapPay(pz) == 0;
            }
            SaveInvariant("C5", beforeZ, pz);
            // At level 1 the free seat is never offered (1,449 DP, level 1 open: blocked, its seat and deposit, 2,150, unpayable).
            var p699l1 = Fresh(low, levelOpen: 1);
            bool refusedL1 = !CapsulePlay.FreeSeat(p699l1, data, 1) && Start("C5 699 level 1", p699l1, 1) == null && p699l1.Dp == low;

            // 1,450 DP (the line): the free seat closes and Tape 0 is paid, DP 0.
            var p1450 = Fresh(line, levelOpen: 0);
            CapsulePlay.Shelf(p1450, data, box, 0);
            bool offered700 = CapsulePlay.FreeSeat(p1450, data, 0);
            string before1450 = SaveText(p1450);
            var paid = Start("C5 1450", p1450, 0);
            bool paidOk = paid != null && !paid.Free && paid.Deposit == dep0 && p1450.Dp == 0 && line == seat0 + dep0;
            // No dead zone (the probe sets DP directly, outside the guard): at every DP 0-3,000 level 0 is the free seat or payable, and
            // the free seat is offered exactly below the line.
            var sweep = Fresh(0, levelOpen: 0);
            int sweepPool = CapsulePlay.Shelf(sweep, data, box, 0)[0].Pool, dead = 0, wrongSide = 0;
            for (int dp = 0; dp <= 3000; dp++)
            {
                sweep.Dp = dp;
                bool isFree = CapsulePlay.FreeSeat(sweep, data, 0);
                if (!isFree && CapsulePlay.Blocked(sweep, data, box, sweepPool, 0) != null) dead++;
                if (isFree != ExpectFree(sweep, data, 0)) wrongSide++;
            }
            // The free seat's edge over a paid seat of the same record (CapsulePlay.SittingPay, both): free pays max(0, table - seat), a paid
            // seat nets table - seat. They differ only when the table is under the seat (no win, or one win and four concessions), where
            // the free seat pays 0: it shields a losing night and pays nothing for one, so there is nothing to farm.
            int edgeWin = 0, edgePlayed = 0, edgeAll = 0, freeNoWinPaid = 0, edgeOff = 0;
            foreach (var rec in Enumerable.Range(0, 243).Select(code => { var c = new char[5]; for (int i = 0; i < 5; i++) { c[i] = "WLC"[code % 3]; code /= 3; } return new string(c); }))
            {
                int fr = CapsulePlay.SittingPay(data, 0, rec, true), net = CapsulePlay.SittingPay(data, 0, rec, false) - seat0, edge = fr - net;
                if (Br("c5edge") && rec == "LLLLL") edge += 1;
                if (edge != Math.Max(0, -(CapsuleCheck.Table(data, 0, rec).Total - seat0))) edgeOff++;
                if (rec.Contains('W')) edgeWin = Math.Max(edgeWin, edge);
                else if (fr > 0) freeNoWinPaid++;
                if (!rec.Contains('C')) edgePlayed = Math.Max(edgePlayed, edge);
                edgeAll = Math.Max(edgeAll, edge);
            }
            ForfeitStep("C5 1450", p1450);
            SaveInvariant("C5", before1450, p1450);

            // An alley stake held: the free seat isn't offered and Start is refused.
            var ps = Fresh(low, levelOpen: 0);
            bool held = HoldStake("C5 stake", ps);
            bool refusedStake = held && !CapsulePlay.FreeSeat(ps, data, 0) && !ExpectFree(ps, data, 0) && Start("C5 stake", ps, 0) == null;
            if (held) StepAs("C5 stake", ps, () => Ante.SettleAbandoned(ps, alley.Ctx), "stake");

            // 30 rides, each from 1,449 DP (spent down before each, outside the guard): every one free; each pays at its finish exactly the table less
            // the seat, which is what a paid seat of the same record nets (the free seat never beats it); every fifth is forfeited after two rounds
            // and pays nothing.
            var r30 = Fresh(5_000, levelOpen: 0);
            int rides = 0, everFree = 0, freeEqualsPaid = 0, forfeits = 0, forfeitPaid = 0, ridePay = 0;
            for (int n = 0; n < 30; n++)
            {
                if (r30.Dp > low) r30.Spend(Ledger.Mats, r30.Dp - low);
                var run = Start("C5 ride", r30, 0, n);
                if (run == null) break;
                if (run.Free) everFree++;
                rides++;
                Build("C5 ride", r30);
                int dpRide = r30.Dp, pay0 = CapPay(r30);
                string rec = "";
                bool forfeit = n % 5 == 4;
                for (int r = 0; r < (forfeit ? 2 : 5); r++)
                {
                    int w = (int)(Hash.Mix((uint)seed, (uint)n, (uint)r) % 3 == 0 ? 1u : 0u);
                    var end = w == 1 && r % 2 == 1 ? DuelEnd.Conceded : DuelEnd.Natural;
                    Round("C5 ride", r30, w, end);
                    rec += Letter(w, end);
                }
                if (forfeit)
                {
                    ForfeitStep("C5 ride", r30);
                    forfeits++;
                    if (CapPay(r30) != pay0 || r30.Dp != dpRide) forfeitPaid++;
                    continue;
                }
                int got = r30.Dp - dpRide;
                ridePay += got;
                if (got == CapsuleCheck.Table(data, 0, rec, free: true).Total && got == Math.Max(0, CapsuleCheck.Table(data, 0, rec).Total - seat0)) freeEqualsPaid++;
            }
            int wholeRides = rides - forfeits;
            Verdict($"C5 the free seat: offered at {low:N0} DP ({offered699}) and taken free with no deposit (DP {low:N0}, Free {free?.Free}, deposit {free?.Deposit}), refused while a capsule is active "
                    + $"({refusedActive}) and at level 1 ({refusedL1}); its 5-0 paid nothing as the rounds landed ({quiet}) and {freePay:N0} at the finish (the table less {seat0}: {paid50}); "
                    + $"at {line:N0} (Tape 0's seat plus its deposit) not offered ({!offered700}) and paid (DP {p1450.Dp} before the forfeit: {paidOk}); DP 0-3,000: {dead} with no capsule to "
                    + $"play, {wrongSide} on the wrong side of the line; its edge over a paid seat of the same record (only where the table is under the seat): at most {edgeWin} with a win "
                    + $"(W and four concessions), {edgePlayed} played out, "
                    + $"{edgeAll} at most (five concessions), {freeNoWinPaid} winless records paid ({edgeOff} off the table); a free 0-5 played out "
                    + $"through the game paid {CapPay(pz)} (DP {pz.Dp:N0}: {zeroOk}); "
                    + $"refused with an alley stake held ({refusedStake}); 30 rides from {low:N0} DP: {rides} capsules, {everFree} free, {freeEqualsPaid} of {wholeRides} finished ones paid exactly "
                    + $"the table less {seat0} (= a paid seat's net for the same record; {ridePay:N0} in all), {forfeits} forfeited paying nothing ({forfeitPaid} paid); the save text of each "
                    + "save differs only in capsule, dp, spent and earned capsule.*, seen and voice lines" + Tail("C5") + TextTail("C5"),
                Clean("C5") && TextClean("C5") && offered699 && freeOk && refusedActive && refusedL1 && paid50 && !offered700 && paidOk && refusedStake
                && dead == 0 && wrongSide == 0 && edgeWin < CapsuleCheck.R2[0][0] - CapsuleCheck.R2[0][2] && edgePlayed <= CapsuleCheck.R2[0][0] && edgeAll <= CapsuleCheck.R2[0][0] && freeNoWinPaid == 0 && edgeOff == 0 && zeroOk
                && rides == 30 && everFree == 30 && freeEqualsPaid == wholeRides && forfeitPaid == 0 && forfeits == 6);
        }

        // ---- C5f. Fishing on the free seat (JAK-153 review finding 2) ----------------------------------------------------------------
        // Under 1,450 DP the free seat stays open after a small payout, and a free forfeit costs nothing: does quitting to fish for a
        // 5-0 beat playing every free sitting out? What a free forfeit pays is measured through the game after every record of 0-4
        // results; the payouts are CapsulePlay.SittingPay's; the walk is C11's Elo model at level 0. The best forfeit policy (the rate a
        // player could reach quitting wherever it pays to) must stay within 10% of playing out, at par, +200 and +300. Time: 14 minutes a
        // round and nothing to open or build (the reading most in fishing's favour).
        {
            const double SeatBias = 25, MinutesARound = 14;
            int low = CapsuleCheck.R2FreeBelow - 1;
            var forfeitPay = new Dictionary<(int w, int l), int>();
            for (int n = 0; n <= 4; n++)
                for (int w = 0; w <= n; w++)
                {
                    var q = Fresh(low, levelOpen: 0);
                    if (Start("C5f", q, 0, (n * 5 + w) % 3) == null) { Fail("C5f", "could not start"); continue; }
                    Build("C5f", q);
                    for (int r = 0; r < n; r++) Round("C5f", q, r < w ? 0 : 1);
                    int dp0 = q.Dp;
                    ForfeitStep("C5f", q);
                    // The break: a free forfeit settled as if the rest were played-out losses (the table less the seat): fishing then pays.
                    forfeitPay[(w, n - w)] = q.Dp - dp0 + (Br("c5fish") ? CapsulePlay.SittingPay(data, 0, new string('W', w) + new string('L', data.Rules.Rounds - w), true) : 0);
                }
            var r0 = data.Rules;
            var lv0 = data.Level(0)!;
            int R5 = r0.Rounds;
            int Up(int off, bool won) => Math.Min(r0.OffsetMax, Math.Max(r0.OffsetMin, off + (won ? r0.WinStep : r0.LossStep)));
            double Pw(int off, int gap) => 1 / (1 + Math.Pow(10, (off + lv0.Shift + SeatBias - gap) / 400.0));
            int Out(int w) => CapsulePlay.SittingPay(data, 0, new string('W', w) + new string('L', R5 - w), true);
            var fishRows = new List<string>();
            bool fishOk = forfeitPay.Count == 15 && forfeitPay.Values.All(v => v == 0 || Br("c5fish"));
            foreach (int gap in new[] { 0, 200, 300 })
            {
                // Playing every sitting out: the expected payout over the walk.
                double playOut = 0;
                void Walk(int r, int w, int off, double pr)
                {
                    if (r > R5) { playOut += pr * Out(w); return; }
                    double q = Pw(off, gap);
                    Walk(r + 1, w + 1, Up(off, true), pr * q);
                    Walk(r + 1, w, Up(off, false), pr * (1 - q));
                }
                Walk(1, 0, r0.OffsetStart, 1);
                double playRate = playOut / (R5 * MinutesARound) * 60;
                // Quitting at the first loss (a loss after k wins is forfeited for its measured pay).
                double rounds = 0, alive = 1, firstPay = 0;
                int o = r0.OffsetStart;
                for (int r = 1; r <= R5; r++)
                {
                    rounds += alive;
                    double q = Pw(o, gap);
                    if (r < R5) firstPay += alive * (1 - q) * forfeitPay.GetValueOrDefault((r - 1, 1));
                    else firstPay += alive * (1 - q) * Out(R5 - 1);
                    alive *= q; o = Up(o, true);
                }
                double firstLoss = (firstPay + alive * Out(R5)) / (rounds * MinutesARound) * 60;
                // The best policy: the largest rate rho (DP a minute) at which some quitting policy still breaks even; a forfeit is worth
                // its measured pay, and a fresh sitting after it is worth 0 at that rate.
                bool BreaksEven(double rho)
                {
                    var memo = new Dictionary<(int, int, int), double>();
                    double V(int r, int w, int off)
                    {
                        if (r > R5) return Out(w);
                        if (memo.TryGetValue((r, w, off), out var v)) return v;
                        double q = Pw(off, gap);
                        double go = -rho * MinutesARound + q * V(r + 1, w + 1, Up(off, true)) + (1 - q) * V(r + 1, w, Up(off, false));
                        v = Math.Max(go, forfeitPay.GetValueOrDefault((w, r - 1 - w)));
                        memo[(r, w, off)] = v;
                        return v;
                    }
                    return V(1, 0, r0.OffsetStart) > 1e-9;
                }
                double lo = 0, hi = 1000;
                for (int i = 0; i < 60; i++) { double mid = (lo + hi) / 2; if (BreaksEven(mid)) lo = mid; else hi = mid; }
                double best = lo * 60;
                fishOk &= best <= playRate * 1.10 && firstLoss < playRate;
                fishRows.Add($"{gap:+#;-#;0}: play out {playRate:N0} DP/h, quit at the first loss {firstLoss:N0} ({firstLoss / playRate - 1:+0%;-0%}), the best quitting policy {best:N0} ({best / playRate - 1:+0%;-0%})");
            }
            Verdict($"C5f fishing on the free seat: a free forfeit pays {string.Join(" ", forfeitPay.OrderBy(k => k.Key.w + k.Key.l).ThenBy(k => k.Key.w).Select(k => $"{k.Key.w}-{k.Key.l}:{k.Value}"))} "
                    + $"(measured, after 0-4 results); over C11's Elo walk at level 0 (14 minutes a round, nothing to build): {string.Join("; ", fishRows)}; "
                    + (fishOk ? "the best within 10% of playing out and quitting at the first loss below it, so no guard is needed"
                              : "want the best within 10% of playing out, quitting at the first loss below it, and every free forfeit paying 0") + Tail("C5f"),
                Clean("C5f") && fishOk);
        }

        // ---- C6. Frames and re-frames -----------------------------------------------------------------------------------------------
        {
            var p = Fresh();
            void FiveOh(int level)
            {
                Start("C6", p, level);
                Build("C6", p);
                for (int r = 0; r < 5; r++) Round("C6", p, 0);
            }
            int frame = data.Rules.Frame;
            string before = SaveText(p);
            bool nothingFirst = !BuyFrame("C6", p);
            FiveOh(0);
            int? at0 = CapsulePlay.Frameable(p, box);
            bool framed0 = BuyFrame("C6", p);
            bool second = BuyFrame("C6", p);
            FiveOh(2);
            int? at2 = CapsulePlay.Frameable(p, box);
            bool reframed = BuyFrame("C6", p);
            if (Br("c6")) Step("C6", p, () => { p.Earn(Ledger.Debug, frame); return 0; });
            FiveOh(1);
            bool lower = BuyFrame("C6", p);
            // No path refunds a frame: a forfeit, New Game+, a save and load.
            Start("C6", p, 0);
            ForfeitStep("C6", p);
            SaveInvariant("C6", before, p);
            int spentFrames = p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame), dp = p.Dp;
            StepAs("C6", p, () => p.NewGamePlus(circuits), "ngplus");
            p = Reload("C6", p);
            bool survives = p.Capsule.Frames.TryGetValue(box, out var lv) && lv == 2 && p.DpSpent.GetValueOrDefault(Ledger.CapsuleFrame) == spentFrames && p.Dp == dp;
            Verdict($"C6 frames: none before a 5-0 ({nothingFirst}), a level-0 5-0 framed (Frameable {at0}, bought {framed0}), a second frame refused ({!second}), a level-2 5-0 re-framed "
                    + $"(Frameable {at2}, bought {reframed}), a lower level refused ({!lower}); {spentFrames:N0} DP under {Ledger.CapsuleFrame} (2 frames), nothing refunded by a forfeit, "
                    + $"New Game+ or a save and load; the frame survives them ({survives}); the save text differs only in "
                    + "capsule, dp, spent and earned capsule.*, seen and voice lines" + Tail("C6") + TextTail("C6"),
                Clean("C6") && TextClean("C6") && nothingFirst && at0 == 0 && framed0 && !second && at2 == 2 && reframed && !lower && survives && spentFrames == 2 * frame);
        }

        // ---- C7. New Game+ mid-capsule, at each phase ------------------------------------------------------------------------------
        {
            int phases = 0, linesKept = 0, dpKept = 0, finishedFree = 0;
            foreach (var phase in new[] { "open", "build", "seat", "live", "between rounds", "round 5 live" })
            {
                string loop = "C7 " + phase;
                var p = Fresh();
                if (Start(loop, p, 3) == null) { Fail(loop, "could not start"); continue; }
                if (phase != "open")
                {
                    if (phase == "build") while (p.Capsule.Active!.Phase == CapsulePhase.Open) Step(loop, p, () => { CapsulePlay.RevealPack(p.Capsule); return 0; });
                    else Build(loop, p);
                }
                if (phase == "between rounds") { Round(loop, p, 0); Round(loop, p, 1); }
                if (phase == "round 5 live") for (int r = 0; r < 4; r++) Round(loop, p, 0);
                if (phase.EndsWith("live")) Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                var before = SaveText(p).Split('\n').Where(l => l.StartsWith("capsule", StringComparison.Ordinal)).ToList();
                int dp0 = p.Dp;
                string spent0 = Show(p.DpSpent), earned0 = Show(p.DpEarned);
                StepAs(loop, p, () => p.NewGamePlus(circuits), "ngplus");
                if (Br("c7") && phase == "seat") p.Capsule.LevelOpen = 0;
                var after = SaveText(p).Split('\n').Where(l => l.StartsWith("capsule", StringComparison.Ordinal)).ToList();
                phases++;
                if (before.SequenceEqual(after)) linesKept++;
                if (p.Dp == dp0 && Show(p.DpSpent) == spent0 && Show(p.DpEarned) == earned0) dpKept++;
                // Finishing afterwards costs nothing more and earns exactly the table's rest (a live token is settled first, as the app does,
                // as a C): the rounds still to land, the finish, the prizes and the deposit back.
                int dpAfter = p.Dp;
                string r0 = p.Capsule.Active?.Results ?? "";
                string rest = p.Capsule.Live != null ? "C" : "";
                if (p.Capsule.Live != null) Step(loop, p, () => CapsulePlay.SettleLive(p, data), lands: 'C');
                if (p.Capsule.Active?.Phase == CapsulePhase.Open || p.Capsule.Active?.Phase == CapsulePhase.Build) Build(loop, p);
                for (int g = 0; g < 8 && p.Capsule.Active != null; g++) Round(loop, p, 0);
                string final = (r0 + rest).PadRight(data.Rules.Rounds, 'W');
                int owed = CapsuleCheck.Table(data, 3, final).Total - CapsuleCheck.Table(data, 3, r0).Round + ExpectDeposit(data, 3);
                if (p.Capsule.Active == null && p.Dp - dpAfter == owed) finishedFree++;
            }
            Verdict($"C7 New Game+ at {phases} points of a capsule (packs unopened, building, at the seat, a duel live, between rounds, round 5 live): no capsule line changed "
                    + $"({linesKept}), DP and the ledger unchanged by New Game+ itself ({dpKept}), the capsule finished afterwards for no charge and exactly the table's rest of its pay "
                    + $"({finishedFree})" + Tail("C7"),
                Clean("C7") && phases == 6 && linesKept == 6 && dpKept == 6 && finishedFree == 6);
        }

        // ---- C8. An alley stake held across a capsule ---------------------------------------------------------------------------
        {
            // The same alley steps run twice from one start: with the capsule's steps between them, and (the control) without. The save text of
            // the first may differ from the start only in capsule lines and in lines the control's alley steps changed the same way.
            var startPath = Path.Combine(scratchSaves, "c8.txt");
            Fresh(50_000).Save(startPath, backup: false);
            string startText = SaveText(LoadFile(startPath));
            (string text, int pairs, int over, int blockedStarts, int heldOnLive, List<string> rows) Run8(bool withCapsule)
            {
                var p = LoadFile(startPath);
                int pairs = 0, over = 0, blockedStarts = 0, heldOnLive = 0;
                var rows = new List<string>();
                string L(string s) => withCapsule ? s : "C8 control " + s;
                // Each pair: hold, (Start refused), settle as win, draw, loss or quit; DP after the settle never above DP before the hold.
                foreach (var outcome in new[] { "win", "draw", "loss", "quit" })
                {
                    string loop = L("C8 " + outcome);
                    int dpBefore = p.Dp;
                    if (!HoldStake(loop, p)) { Fail(loop, "no stake could be held"); continue; }
                    if (withCapsule && Start(loop, p, 0) == null) blockedStarts++;
                    StepAs(loop, p, () =>
                    {
                        if (outcome == "quit") Ante.SettleAbandoned(p, alley.Ctx);
                        else Ante.Settle(p, outcome == "win" ? 0 : outcome == "draw" ? 2 : 1, false, alley.Ctx);
                    }, outcome == "win" ? "stake-win" : "stake");
                    if (withCapsule && Br("c8") && outcome == "win") p.Earn(Ledger.Debug, 1);
                    pairs++;
                    if (p.Dp > dpBefore) over++;
                    rows.Add($"{outcome} {p.Dp - dpBefore:+#,0;-#,0;0}");
                }
                // A capsule active (between rounds): a stake may be held; the capsule's steps run with it held; with a capsule duel live a stake is refused.
                {
                    string loop = L("C8 during");
                    if (withCapsule) { Start(loop, p, 0); Build(loop, p); Round(loop, p, 0); }
                    int dpBefore = p.Dp, pay0 = CapPay(p);
                    if (HoldStake(loop, p))
                    {
                        if (withCapsule) { Round(loop, p, 1); Round(loop, p, 0); }
                        StepAs(loop, p, () => Ante.SettleAbandoned(p, alley.Ctx), "stake");
                        pairs++;
                        // The capsule's own round pay (each step's the table's, guarded) is set aside: the stake itself never returns more than was held.
                        if (p.Dp - (CapPay(p) - pay0) > dpBefore) over++;
                        rows.Add($"held across two capsule rounds, quit {p.Dp - (CapPay(p) - pay0) - dpBefore:+#,0;-#,0;0} (the capsule's round pay {CapPay(p) - pay0} aside)");
                    }
                    else Fail(loop, "no stake could be held between capsule rounds");
                    if (withCapsule)
                    {
                        Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                        if (HoldStake(loop, p)) { heldOnLive++; StepAs(loop, p, () => Ante.SettleAbandoned(p, alley.Ctx), "stake"); }
                        Step(loop, p, () => CapsulePlay.RecordDuel(p, data, 0, DuelEnd.Natural), lands: 'W');
                        for (int g = 0; g < 4 && p.Capsule.Active != null; g++) Round(loop, p, 0);
                    }
                }
                return (SaveText(p), pairs, over, blockedStarts, heldOnLive, rows);
            }
            var full = Run8(true);
            var control = Run8(false);
            ControlInvariant("C8", startText, full.text, control.text);
            Verdict($"C8 an alley stake held around a capsule: Start refused while a stake is held ({full.blockedStarts} of 4); {full.pairs} stakes held and settled "
                    + $"({string.Join(", ", full.rows)}), {full.over} returned more than was held; a stake held between capsule rounds keeps every capsule step guarded; a stake refused "
                    + $"while a capsule duel is live ({full.heldOnLive} held); the save text differs from a control run of the same alley steps without the capsule only in capsule lines"
                    + Tail("C8") + TextTail("C8"),
                Clean("C8") && TextClean("C8") && full.blockedStarts == 4 && full.pairs == 5 && full.over == 0 && full.heldOnLive == 0 && control.pairs == 5);
        }

        // ---- C9. Every sequence of 1-3 actions from seven start states ---------------------------------------------------------------
        {
            const string loop = "C9";
            Profile StartAt(Profile p, int level)
            {
                var shelf = CapsulePlay.Shelf(p, data, box, level);
                if (shelf.Count > 0) StartPool(loop, p, shelf[0].Pool, level);
                return p;
            }
            Profile Play(Profile p, int winner, DuelEnd end = DuelEnd.Natural)
            {
                Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                Step(loop, p, () => CapsulePlay.RecordDuel(p, data, winner, end), lands: Letter(winner, end));
                if (Br("c9") && winner == 0) p.Earn(Ledger.Debug, 10);
                return p;
            }
            bool CanSetDeck(Profile p) => p.Capsule.Active is CapsuleRun a && (a.Phase == CapsulePhase.Build || a.Phase == CapsulePhase.Seat) && p.Capsule.Live == null;
            // SetDeck through the guard; the answer must be what the rules say (taken where a deck can be saved and the deck is legal, else refused,
            // the saved deck then unchanged).
            void SetDeckStep(Profile p, Deck deck, bool legal)
            {
                bool want = legal && CanSetDeck(p);
                string before = p.Capsule.Active?.Deck is Deck d0 ? DeckKey(d0) : "-";
                bool got = Step(loop, p, () => CapsulePlay.SetDeck(p.Capsule, deck, cards));
                string after = p.Capsule.Active?.Deck is Deck d1 ? DeckKey(d1) : "-";
                if (got != want) Fail(loop, $"SetDeck answered {got}, the rules say {want} (legal {legal})");
                if (!got && after != before) Fail(loop, "a refused SetDeck changed the saved deck");
                if (got && after != DeckKey(deck)) Fail(loop, "SetDeck saved another deck than it was given");
            }
            bool MainCard(uint c) => cards.Get(c) is CardInfo i && !i.IsExtraDeckMonster && (i.Type & CardType.Token) == 0;
            // The deck with one Main card swapped for another copy the pile holds (legal), or for a card the pile doesn't hold (illegal).
            Deck? Swapped(CapsuleRun a, bool legal)
            {
                var cur = a.Deck ?? PoolOf(a).Deck;
                var pile = a.Pile;
                var main = cur.Main.ToList();
                uint add = 0;
                if (legal)
                    add = pile.All.Select(c => c.Code).Distinct().OrderBy(c => c)
                        .FirstOrDefault(c => MainCard(c) && main.Count(x => x == c) < Math.Min(Collection.DeckCopies, pile.Count(c)));
                else
                    add = vault.Pools.SelectMany(x => x.Packs).SelectMany(k => k.Pulls).Select(x => x.Code).Distinct().OrderBy(c => c)
                        .FirstOrDefault(c => MainCard(c) && pile.Count(c) == 0);
                if (add == 0 || main.Count == 0) return null;
                main.Remove(main.First(x => x != add));
                main.Add(add);
                return new Deck { Name = "capsule:you", Campaign = true, Main = main, Extra = cur.Extra.ToList() };
            }
            var autoTime = new System.Diagnostics.Stopwatch();
            int c9Auto = 0, c9AutoMatch = 0;
            var actions = new List<(string name, bool capsule, Func<Profile, Profile> act)>
            {
                ("start L0", true, p => StartAt(p, 0)), ("start L1", true, p => StartAt(p, 1)), ("start L2", true, p => StartAt(p, 2)), ("start L3", true, p => StartAt(p, 3)),
                ("start L4", true, p => StartAt(p, 4)),
                ("start free seat", true, p => ExpectFree(p, data, 0) ? StartAt(p, 0) : p),
                ("reveal a pack", true, p => { Step(loop, p, () => { CapsulePlay.RevealPack(p.Capsule); return 0; }); return p; }),
                ("build and go to the seat", true, p => { Build(loop, p); return p; }),
                ("back to building", true, p => { Step(loop, p, () => { CapsulePlay.ToBuild(p.Capsule); return 0; }); return p; }),
                ("SetDeck, a legal swap", true, p => { if (p.Capsule.Active is CapsuleRun a && Swapped(a, true) is Deck d) SetDeckStep(p, d, true); return p; }),
                ("SetDeck, a card not in the pile", true, p => { if (p.Capsule.Active is CapsuleRun a && Swapped(a, false) is Deck d) SetDeckStep(p, d, false); return p; }),
                ("AutoBuild, then SetDeck", true, p =>
                {
                    autoTime.Start();
                    var built = Step(loop, p, () => CapsulePlay.AutoBuild(p.Capsule, cards));
                    autoTime.Stop();
                    if (p.Capsule.Active is CapsuleRun a)
                    {
                        c9Auto++;
                        if (DeckKey(built) == DeckKey(PoolOf(a).Deck)) c9AutoMatch++; else Fail(loop, "AutoBuild's deck differs from the vault's stored deck");
                        SetDeckStep(p, built, true);
                    }
                    return p;
                }),
                ("win", true, p => Play(p, 0)), ("lose", true, p => Play(p, 1)), ("concede", true, p => Play(p, 1, DuelEnd.Conceded)), ("draw", true, p => Play(p, 2)),
                ("forfeit", true, p => { ForfeitStep(loop, p); return p; }),
                ("buy a frame", true, p => { BuyFrame(loop, p); return p; }),
                ("New Game+", false, p => { StepAs(loop, p, () => p.NewGamePlus(circuits), "ngplus"); return p; }),
                ("save and load", false, p => Reload(loop, p)),
                ("begin a duel (left live)", true, p => { Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; }); return p; }),
                ("settle a live duel", true, p => { Step(loop, p, () => CapsulePlay.SettleLive(p, data), lands: 'C'); return p; }),
                ("leave a duel live, reload, settle", true, p =>
                {
                    Step(loop, p, () => { CapsulePlay.BeginDuel(p.Capsule, data); return 0; });
                    var back = Reload(loop, p);
                    Step(loop, back, () => CapsulePlay.SettleLive(back, data), lands: 'C');
                    return back;
                }),
                ("hold an alley stake", false, p => { if (p.AnteLive == null) HoldStake(loop, p); return p; }),   // a refused hold still deals the table's binder
                ("settle the stake", false, p => { if (p.AnteLive != null) StepAs(loop, p, () => Ante.SettleAbandoned(p, alley.Ctx), "stake"); return p; }),
            };
            // The start states, saved once.
            var states = new List<(string name, string path)>();
            {
                var rich = Fresh();
                var poor = Fresh(699, levelOpen: 0);
                var mid = Fresh();
                Start("C9 setup", mid, 1);
                Build("C9 setup", mid);
                Round("C9 setup", mid, 0);
                Round("C9 setup", mid, 1);
                var pinned = Fresh();
                Start("C9 setup", pinned, 2);
                Build("C9 setup", pinned);
                for (int r = 0; r < 5; r++) Round("C9 setup", pinned, 0);
                var four = Fresh(levelOpen: 0);           // WWWW at the seat of level 0: a 5-0, its pin, level 1 opening and the shelf retiring happen inside the search
                Start("C9 setup", four, 0);
                Build("C9 setup", four);
                for (int r = 0; r < 4; r++) Round("C9 setup", four, 0);
                var threeOne = Fresh(levelOpen: 0);       // WWWL at level 0: a 4-1 opens level 1 inside the search
                Start("C9 setup", threeOne, 0);
                Build("C9 setup", threeOne);
                foreach (var w in new[] { 0, 0, 0, 1 }) Round("C9 setup", threeOne, w);
                var framed = Fresh();                     // pins at levels 0 and 2, the frame on level 0: a re-frame is reachable
                foreach (var level in new[] { 0, 2 })
                {
                    Start("C9 setup", framed, level);
                    Build("C9 setup", framed);
                    for (int r = 0; r < 5; r++) Round("C9 setup", framed, 0);
                    if (level == 0) BuyFrame("C9 setup", framed);
                }
                bool setupOk = four.Capsule.Active?.Results == "WWWW" && threeOne.Capsule.Active?.Results == "WWWL" && four.Capsule.LevelOpen == 0
                               && framed.Capsule.Pins.Count == 2 && framed.Capsule.Frames.GetValueOrDefault(box, -1) == 0 && CapsulePlay.Frameable(framed, box) == 2;
                if (!setupOk) Fail("C9 setup", "a start state is not what it should be");
                foreach (var (name, prof) in new[] { ("a rich save", rich), ("699 DP", poor), ("a capsule mid-way", mid), ("a pinned 5-0", pinned),
                             ("WWWW at the seat, level 0", four), ("WWWL at the seat, level 0", threeOne), ("pins at 0 and 2, framed at 0", framed) })
                {
                    var path = Path.Combine(scratchSaves, $"c9-{states.Count}.txt");
                    prof.Save(path, backup: false);
                    states.Add((name, path));
                }
            }
            int seqs = 0, rises = 0, netRises = 0, unbalanced = 0, earnedCapsule = 0, c9Steps = 0, noOps = 0, steps0 = steps, controlSteps = 0, textSkipped = 0;
            var noOpBy = new Dictionary<string, int>();
            int best = int.MinValue;
            string worst = "";
            int n = actions.Count;
            IEnumerable<int[]> Sequences()
            {
                for (int a = 0; a < n; a++) yield return new[] { a };
                for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) yield return new[] { a, b };
                for (int a = 0; a < n; a++) for (int b = 0; b < n; b++) for (int c = 0; c < n; c++) yield return new[] { a, b, c };
            }
            var controls = new Dictionary<string, string>();
            var c9Timer = System.Diagnostics.Stopwatch.StartNew();
            var textTimer = new System.Diagnostics.Stopwatch();
            for (int si = 0; si < states.Count; si++)
            {
                var (stateName, path) = states[si];
                string startText = SaveText(LoadFile(path));
                foreach (var seq in Sequences())
                {
                    var p = LoadFile(path);
                    int dp0 = p.Dp + Held(p), capPay0 = CapPay(p);
                    var heldAt = new List<bool>();
                    bool capsuleMoved = false;
                    foreach (var i in seq)
                    {
                        int changed0 = changedSteps;
                        bool stakeBefore = p.AnteLive != null;
                        p = actions[i].act(p);
                        if (actions[i].name == "hold an alley stake") heldAt.Add(!stakeBefore && p.AnteLive != null);
                        c9Steps++;
                        if (actions[i].capsule && changedSteps != changed0) capsuleMoved = true;
                        if (changedSteps == changed0) { noOps++; noOpBy[actions[i].name] = noOpBy.GetValueOrDefault(actions[i].name) + 1; }
                        if (Ledger.Net(p) != p.Dp + Held(p) - Profile.StartingDp) unbalanced++;
                        if (!LedgerCheck.CapsuleEarnedOnlySources(p)) earnedCapsule++;
                    }
                    seqs++;
                    int delta = p.Dp + Held(p) - dp0;
                    if (delta > 0) rises++;
                    // JAK-153 narrows the rule: DP may rise only by the capsule's own pay (each step of it the table's, guarded above); net of it, never.
                    if (delta - (CapPay(p) - capPay0) > 0) netRises++;
                    if (delta > best) { best = delta; worst = $"{stateName}: " + string.Join(" > ", seq.Select(i => actions[i].name)); }
                    // The save text: against the control run of the sequence's non-capsule actions alone (cached; for most sequences that is the start).
                    // Skipped (and counted) when every capsule action of the sequence changed nothing the step guard sees: then the run is the control.
                    if (!capsuleMoved) { textSkipped++; continue; }
                    // A hold the capsule refused (a capsule duel live) is mirrored as a hold not taken: the table's binder dealt, nothing held.
                    var others = seq.Where(i => !actions[i].capsule).ToArray();
                    string key = si + ":" + string.Join(",", others) + ":" + string.Join("", heldAt.Select(h => h ? 'h' : '-'));
                    if (!controls.TryGetValue(key, out var control))
                    {
                        int s0 = steps, hold = 0;
                        var q = LoadFile(path);
                        foreach (var i in others)
                            if (actions[i].name == "hold an alley stake" && !heldAt[hold++])
                            {
                                // The same refusal as the full run's (a capsule duel live): the table's binder dealt by Ante.Hold, nothing held.
                                if (q.AnteLive == null && AlleySeat(q) is AlleyOpponent o)
                                {
                                    q.Capsule.Live = "mirror";
                                    Ante.Hold(q, alley.Data, alleyTable, o, null, none, alley.Ctx);
                                    q.Capsule.Live = null;
                                }
                            }
                            else q = actions[i].act(q);
                        controls[key] = control = SaveText(q);
                        controlSteps += steps - s0;
                    }
                    textTimer.Start();
                    ControlInvariant("C9", startText, SaveText(p), control);
                    textTimer.Stop();
                }
            }
            int want = states.Count * (n + n * n + n * n * n);
            var topNoOps = noOpBy.OrderByDescending(x => x.Value).Take(4).Select(x => $"{x.Key} {x.Value:N0}");
            Verdict($"C9 every sequence of 1-3 of {n} actions from {states.Count} start states ({string.Join("; ", states.Select(s => s.name))}): {seqs:N0} sequences, {c9Steps:N0} actions "
                    + $"({noOps:N0} refused or changing nothing, most {string.Join(", ", topNoOps)}), {steps - steps0 - controlSteps:N0} guarded steps (New Game+, save and load and the "
                    + $"stake among them, each with its own allowance, every capsule pay the table's round pay at a recording or the table at the finish); {rises} gain DP, all by the "
                    + $"capsule's own table pay ({netRises} gain DP net of it), {unbalanced} actions where Ledger.Net != Dp + held - 1,000, {earnedCapsule} with a capsule.* key earned other than its three sources; "
                    + $"AutoBuild run {c9Auto:N0} times on a sitting ({c9AutoMatch:N0} equal to the stored deck, {autoTime.Elapsed.TotalSeconds:0.0} s); the save text at every sequence's end "
                    + $"differs from a control run of its non-capsule actions only in capsule, dp, spent and earned capsule.*, seen and voice lines ({seqs - textSkipped:N0} sequences compared, "
                    + $"{textSkipped:N0} skipped where no capsule action changed anything the guard sees; {controls.Count} controls); best DP change "
                    + $"{best:+#,0;-#,0;0} ({worst}); {c9Timer.Elapsed.TotalSeconds:0} s, the save texts {textTimer.Elapsed.TotalSeconds:0} s" + Tail("C9") + TextTail("C9"),
                Clean("C9") && TextClean("C9") && seqs == want && netRises == 0 && unbalanced == 0 && earnedCapsule == 0 && c9Auto == c9AutoMatch);
        }

        // ---- C10. The count, as the app does it ----------------------------------------------------------------------------------
        {
            var campaignDir = Path.Combine(root, "campaign");
            var acc = Accomplishments.Load(campaignDir);
            var schedule = CalendarSchedule.Load(campaignDir);
            var countScratch = Path.Combine(scratchSaves, "count");
            Directory.CreateDirectory(countScratch);
            CalendarTest.Challenges Drive(Profile p) => new CalendarTest.Challenges(p, acc, schedule, circuits, library, countScratch, cards);
            int pool = acc.All.Where(d => d.Scope is AccScope.Duel or AccScope.Career).Sum(d => d.Pays.SelectMany(g => g).Where(x => x.Kind == "dp").Sum(x => x.Amount));
            int cap = schedule.WeekCap;
            Profile CalSave(int dp, bool poolUsed)
            {
                var p = Fresh(dp);
                p.Capsule.LevelOpen = 0;
                p.Career.BackfillDone = true;
                p.Calendar = CalendarState.NewSave();
                p.Calendar.StartWeekday = 0;
                p.Calendar.FirstDay = false;
                if (poolUsed)
                    foreach (var e in acc.All)
                        p.Career.Earned[e.Id] = e.Scope == AccScope.Duel ? new AccRecord { Id = e.Id, Times = 1, First = "2026-12-01" }
                            : new AccRecord { Id = e.Id, Tier = e.Tiers.Count, First = "2026-12-01" };
                return p;
            }
            var mayPay = new HashSet<string> { Ledger.AccomplishDuel, Ledger.AccomplishCareer, Ledger.AccomplishDay, Ledger.AccomplishWeek };
            bool CountLine(string l) => CapsuleLine(l) || l.StartsWith("career", StringComparison.Ordinal) || l.StartsWith("acc ", StringComparison.Ordinal)
                                        || l.StartsWith("title ", StringComparison.Ordinal) || l.StartsWith("accday ", StringComparison.Ordinal)
                                        || l.StartsWith("accweek ", StringComparison.Ordinal) || l.StartsWith("calendar", StringComparison.Ordinal)
                                        || l.StartsWith("earned accomplish.", StringComparison.Ordinal) || l.StartsWith("tokens ", StringComparison.Ordinal);
            var countDiffs = new Dictionary<string, List<string>>();
            void CountInvariant(string loop, string before, Profile p)
            {
                var d = TextDiff(before, SaveText(p), CountLine);
                if (d.Count == 0) return;
                if (!countDiffs.TryGetValue(loop, out var list)) countDiffs[loop] = list = new List<string>();
                list.AddRange(d.Take(4 - Math.Min(4, list.Count)));
            }
            string CountTail(string loop) => countDiffs.TryGetValue(loop, out var l) && l.Count > 0 ? "; save lines changed: " + string.Join(" | ", l) : "";
            // Week pay as the ledger sees it (accomplish.day + accomplish.week), by the in-game week the step started in.
            var weekPay = new Dictionary<string, Dictionary<int, int>>();
            int CalDp(Profile p) => p.DpEarned.GetValueOrDefault(Ledger.AccomplishDay) + p.DpEarned.GetValueOrDefault(Ledger.AccomplishWeek);
            // The count's step guard: DpEarned may move only under the four kinds (never down); no repeat pay; the record, EXP, duels played and the
            // collection never move; DP moves by what was earned minus the quoted price; the ledger balances.
            // Tokens a step may grant: the tokens:<n> rewards of what it newly earned (a duel accomplishment's first earning, career tiers newly reached).
            int TokensOwed(Dictionary<string, (int times, int tier)> before, Profile p)
            {
                int owed = 0;
                foreach (var def in acc.All)
                {
                    var (t0, tier0) = before.GetValueOrDefault(def.Id);
                    var rec = p.Career.Earned.TryGetValue(def.Id, out var r) ? r : null;
                    if (rec == null) continue;
                    IEnumerable<IReadOnlyList<AccReward>> groups = def.Scope == AccScope.Career ? def.Pays.Skip(tier0).Take(Math.Max(0, rec.Tier - tier0))
                        : t0 == 0 && rec.Times > 0 ? def.Pays.Take(1) : Enumerable.Empty<IReadOnlyList<AccReward>>();
                    owed += groups.SelectMany(g => g).Where(x => x.Kind == "tokens").Sum(x => x.Amount);
                }
                return owed;
            }
            // The count's step guard: DpEarned may move only under the four kinds (never down); no repeat pay; tokens only by what was newly earned;
            // EXP, the record, duels played, the collection and the stake never move; DP moves by what was earned minus the quoted price; the ledger balances.
            // JAK-153: the capsule's own three sources may move too, each by exactly the table's pay for the result the step lands (lands, as in Step).
            var capsuleSources = new HashSet<string> { Ledger.CapsuleRound, Ledger.CapsuleFinish, Ledger.CapsuleDepositBack };
            T Step10<T>(string loop, CalendarTest.Challenges f, Func<T> act, Func<T, Dictionary<string, int>>? spendsOf = null, Capsules? dd = null, char? lands = null)
            {
                var p = f.P;
                int week = f.C.Week, cal0 = CalDp(p), tokens0 = p.Tokens;
                var b = Snap(p);
                var rb = RunOf(p);
                var earned0 = new Dictionary<string, int>(p.DpEarned);
                var acc0 = p.Career.Earned.ToDictionary(e => e.Key, e => (e.Value.Times, e.Value.Tier));
                var r = act();
                p = f.P;
                var a = Snap(p);
                var spends = spendsOf?.Invoke(r) ?? noDp;
                int price = spends.Values.Sum();
                var capWant = CapsulePayOf(dd ?? data, rb, p, lands);
                steps++;
                var why = new List<string>();
                int gained = 0;
                foreach (var k in earned0.Keys.Union(p.DpEarned.Keys).Union(capWant.Keys))
                {
                    int d = p.DpEarned.GetValueOrDefault(k) - earned0.GetValueOrDefault(k);
                    if (capsuleSources.Contains(k)) { if (d != capWant.GetValueOrDefault(k)) why.Add($"earned {k} {d:+#,0;-#,0;0} (the table's {capWant.GetValueOrDefault(k)})"); }
                    else if (d != 0 && (!mayPay.Contains(k) || d < 0)) why.Add($"earned {k} {d:+#,0;-#,0}");
                    gained += d;
                }
                if (int.Parse(a["dp"]) != int.Parse(b["dp"]) + gained - price) why.Add($"DP {int.Parse(a["dp"]) - int.Parse(b["dp"]):+#,0;-#,0;0} (earned {gained}, price {price})");
                var want = SpentOf(b["spent"]);
                foreach (var (k, v) in spends) if (v > 0) want[k] = want.GetValueOrDefault(k) + v;
                if (a["spent"] != Show(want)) why.Add($"spent {b["spent"]} -> {a["spent"]}");
                int owed = TokensOwed(acc0, p);
                if (p.Tokens - tokens0 != owed) why.Add($"tokens {p.Tokens - tokens0:+#,0;-#,0;0} (the rewards newly earned grant {owed})");
                string NoTokens(string v) => v.Substring(v.IndexOf('|') + 1);
                if (NoTokens(a["value"]) != NoTokens(b["value"])) why.Add($"EXP, Library wins, duels played or alley duels moved ({b["value"]} -> {a["value"]})");
                foreach (var k in new[] { "held", "record", "ngplus", "copies", "ante" }) if (a[k] != b[k]) why.Add($"{k}: {b[k]} -> {a[k]}");
                if (p.DpEarned.GetValueOrDefault(Ledger.AccomplishRepeat) != 0) why.Add("repeat pay");
                if (Ledger.Net(p) != p.Dp + Held(p) - Profile.StartingDp) why.Add("ledger");
                if (!LedgerCheck.CapsuleEarnedOnlySources(p)) why.Add("a capsule.* key earned other than its three sources");
                if (why.Count > 0) Fail(loop, string.Join("; ", why));
                if (!weekPay.TryGetValue(loop, out var wp)) weekPay[loop] = wp = new Dictionary<int, int>();
                wp[week] = wp.GetValueOrDefault(week) + CalDp(p) - cal0;
                return r;
            }
            CareerContext Ctx(Profile p, string opponent, int winner, DuelEnd end = DuelEnd.Natural, DuelReward? reward = null) => new CareerContext
            {
                Mode = CareerMode.Capsule, End = end, Winner = winner, Reward = reward, Loaner = true, DeckName = "Capsule " + box,
                Opponent = opponent, MainDeck = p.Capsule.Active?.Deck?.Main.ToList() ?? new List<uint>(), Tag = false, BigEvent = false, When = new DateTime(2026, 12, 2),
            };
            DuelStats Stats(int winner)
            {
                var s = CalendarTest.Challenges.Big(cards, winner == 0);
                s.Tally.Winner = winner;
                return s;
            }
            // One capsule duel as FinishCapsuleDuel does it: the seat, BeginDuel, RecordDuel, and only when Recorded the count with the capsule's event.
            (CapsuleDuelResult res, CareerResult? counted) CountedDuel(string loop, CalendarTest.Challenges f, int winner, Capsules d, DuelReward? reward = null, Action? sabotage = null)
            {
                return Step10(loop, f, () =>
                {
                    var p = f.P;
                    var seat = CapsulePlay.Next(p.Capsule, d, roster);
                    CapsulePlay.BeginDuel(p.Capsule, d);
                    var main = p.Capsule.Active?.Deck?.Main.ToList();
                    var res = CapsulePlay.RecordDuel(p, d, winner, DuelEnd.Natural);
                    CareerResult? c = null;
                    if (res.Recorded)
                    {
                        var ctx = Ctx(p, seat.Opponent.Id, winner, reward: winner == 0 ? reward : null);
                        ctx.MainDeck = main ?? new List<uint>();
                        c = f.Duel(ctx, Stats(winner), CalendarEvents.Capsule);
                    }
                    sabotage?.Invoke();
                    return (res, c);
                }, dd: d, lands: Letter(winner, DuelEnd.Natural));
            }
            CapsuleRun? StartCount(string loop, CalendarTest.Challenges f, Capsules d, int level = 0)
            {
                var p = f.P;
                var shelf = CapsulePlay.Shelf(p, d, box, level);
                if (shelf.Count == 0) return null;
                int pl = shelf[0].Pool;
                bool free = ExpectFree(p, d, level);
                int entry = ExpectEntry(d, level);
                var run = Step10(loop, f, () => CapsulePlay.Start(p, d, box, pl, level), r => r == null ? noDp : SeatSpends(d, level, free), d);
                if (run == null) return null;
                if (run.Free != free) Fail(loop, $"the run says Free {run.Free}, the rules say {free}");
                // The deck through the real calls: every pack revealed, the pool's stored deck through SetDeck (which must take it), the seat.
                bool set = Step10(loop, f, () =>
                {
                    while (run.Phase == CapsulePhase.Open) CapsulePlay.RevealPack(p.Capsule);
                    bool ok = CapsulePlay.SetDeck(p.Capsule, d.Box(box)!.Vault.Pools.First(x => x.Index == run.Pool).Deck.Clone(), cards);
                    CapsulePlay.ToSeat(p.Capsule);
                    return ok;
                });
                if (!set || run.Phase != CapsulePhase.Seat) Fail(loop, "SetDeck refused the pool's own deck");
                return run;
            }
            int Kind(Profile p, string k) => p.DpEarned.GetValueOrDefault(k);
            string Kinds(Profile p, Profile start) =>
                string.Join(", ", new[] { Ledger.AccomplishDuel, Ledger.AccomplishCareer, Ledger.AccomplishDay, Ledger.AccomplishWeek, Ledger.AccomplishRepeat }
                    .Select(k => $"{k} {Kind(p, k) - Kind(start, k):N0}"));

            // ---- C10a. Free-seat capsules from 0 DP, with full stats --------------------------------------------------------
            {
                var rows = new List<string>();
                bool ok = true;
                foreach (var (variant, poolUsed) in new[] { ("a fresh Scorebook", false), ("first-times and tiers used up", true) })
                {
                    string loop = "C10a " + variant;
                    var d = Br("freestop") ? CapsuleCheck.FixtureData(cards, catalog, root, roster) : data;
                    if (Br("freestop")) d.Level(0)!.Deposit = 1_000_000;   // the line (seat + deposit) fed wrong: the free seat never closes
                    int line = CapsuleCheck.R2FreeBelow;
                    var start = CalSave(0, poolUsed);
                    var startCopy = RoundTrip(start);
                    var f = Drive(start);
                    var rng = new SeedRng(Hash.Mix((uint)seed, 0xC10Au, poolUsed ? 1u : 0u));
                    int maxDp = 0, freeCaps = 0, paidCaps = 0, openAtOrAbove = 0, closedAt = -1, capsDone = 0, notFreeBelow = 0;
                    string stopBranch = "";
                    for (int c = 0; c < 200; c++)
                    {
                        var p = f.P;
                        CapsulePlay.Shelf(p, d, box, 0);
                        bool offered = CapsulePlay.FreeSeat(p, d, 0);
                        if (offered && p.Dp >= line) openAtOrAbove++;
                        if (!offered && p.Dp < line && p.Capsule.Active == null && p.AnteLive == null) notFreeBelow++;
                        if (!offered && closedAt < 0)
                        {
                            closedAt = p.Dp;
                            stopBranch = $"stop: {freeCaps} free capsules, DP {p.Dp:N0}";
                        }
                        if (!offered && p.Dp < CapsulePlay.Entry(d, 0) + ExpectDeposit(d, 0)) break;   // can neither ride free nor pay the seat and its deposit: stop
                        if (paidCaps >= 10) { stopBranch += (stopBranch.Length > 0 ? "; " : "") + "stopped after 10 paid"; break; }   // the paid seat is C10b's
                        string before = SaveText(p);
                        var run = StartCount(loop, f, d);
                        if (run == null) { Fail(loop, "could not start"); break; }
                        if (run.Free) freeCaps++; else paidCaps++;
                        if (!run.Free && offered) Fail(loop, "offered free but charged");
                        for (int r = 0; r < 5 && f.P.Capsule.Active != null; r++)
                        {
                            int w = rng.Next(100) < 55 ? 0 : 1;
                            bool sab = c == 3 && r == 0;
                            CountedDuel(loop, f, w, d, Br("repeat") ? new DuelReward { Dp = 2000, WinDp = 2000, FirstWin = true } : null,
                                sab && Br("c10a") ? () => f.P.Earn(Ledger.Debug, 5)
                                : sab && Br("weekcap") ? () => f.P.Earn(Ledger.AccomplishWeek, cap + 1)
                                : sab && Br("pool") ? () => f.P.Earn(Ledger.AccomplishCareer, pool + 1)
                                : sab && Br("tokens") ? () => f.P.Tokens += 1 : null);
                        }
                        capsDone++;
                        maxDp = Math.Max(maxDp, f.P.Dp);
                        CountInvariant(loop, before, f.P);
                    }
                    var end = f.P;
                    var weeks = weekPay.GetValueOrDefault(loop) ?? new Dictionary<int, int>();
                    int worstWeek = weeks.Count == 0 ? 0 : weeks.Values.Max();
                    int poolPaid = Kind(end, Ledger.AccomplishDuel) - Kind(startCopy, Ledger.AccomplishDuel) + Kind(end, Ledger.AccomplishCareer) - Kind(startCopy, Ledger.AccomplishCareer);
                    int repeat = Kind(end, Ledger.AccomplishRepeat);
                    bool vOk = Clean(loop) && !countDiffs.ContainsKey(loop) && openAtOrAbove == 0 && notFreeBelow == 0 && worstWeek <= cap && poolPaid <= pool && repeat == 0
                               && freeCaps > 0 && capsDone > 0;
                    ok &= vOk;
                    rows.Add($"{variant}: {capsDone} capsules ({freeCaps} free and {paidCaps} paid in all; DP at most {maxDp:N0}), the seat closed at {(closedAt < 0 ? "never" : $"{closedAt:N0} DP")} "
                             + $"({stopBranch}{(stopBranch.Length > 0 ? "; " : "")}pay: DP {end.Dp:N0} after the {paidCaps} paid), offered at {line:N0}+ {openAtOrAbove} times, refused below it {notFreeBelow}; "
                             + $"earned {Kinds(end, startCopy)}; the most a week paid {worstWeek:N0} of the {cap:N0} cap over {weeks.Count} weeks; first-times and tiers {poolPaid:N0} of the "
                             + $"save-wide {pool:N0}" + Tail(loop) + CountTail(loop));
                }
                Verdict("C10a free-seat capsules from 0 DP with full stats, counted as the app does it: " + string.Join(" || ", rows), ok);
            }

            // ---- C10b. 28 days of one paid level-0 capsule a day; the stretched capsules; the twin -------------------------------
            {
                var d = data;
                if (Br("c10b")) { d = CapsuleCheck.FixtureData(cards, catalog, root, roster); d.Rules.Entry = 0; }
                // The twin: the same results, the same stats, as free single duels (CareerMode.Ladder, own deck, no event, no reward).
                void TwinDuel(string loop, CalendarTest.Challenges t, string opponent, int winner)
                {
                    bool sabotage = Br("twin") && loop == "C10b 28 days";
                    if (sabotage) winner = 1;
                    var ctx = CareerTest.Ctx(winner: winner, mode: CareerMode.Ladder, deck: "Twin deck", opponent: opponent);
                    t.Duel(ctx, sabotage ? CalendarTest.Challenges.Loss(cards) : Stats(winner));
                }
                (int capsuleDp, int twinDp, List<string> weeks, bool falls, int worst, int capsules, int dpChange) Run(string loop, Func<int, (int draws, bool closeUp, int rounds, string? force)> dayPlan, int days, bool newCapsuleEachDay)
                {
                    var start = CalSave(100_000, poolUsed: true);
                    var twinStart = RoundTrip(start);
                    int dpStart = start.Dp;
                    var f = Drive(start);
                    var t = Drive(twinStart);
                    var rng = new SeedRng(Hash.Mix((uint)seed, 0xC10Bu, (uint)days));
                    var weekRows = new List<string>();
                    bool falls = true;
                    int weekStartDp = f.P.Dp, weekNow = f.C.Week, weekCalDp = CalDp(f.P), capsules = 0;
                    // JAK-153: the capsule pays for itself now, so "DP falls every week" is read net of the capsule's own pay: DP less the capsule's
                    // three sources, the deposits put back in (their spend comes back as capsule.deposit.back): what the calendar's pay does against the entries.
                    int Net(Profile q) => q.Dp - CapPay(q) + q.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit);
                    int weekStartNet = Net(f.P);
                    int capsuleCal0 = CalDp(f.P), twinCal0 = CalDp(t.P);
                    string? pending = null;
                    for (int day = 0; day < days; day++)
                    {
                        var plan = dayPlan(day);
                        if (plan.force != null) { f.Force(plan.force); t.Force(plan.force); }
                        if (f.P.Capsule.Active == null && (newCapsuleEachDay || capsules == 0))
                        {
                            pending = SaveText(f.P);
                            if (StartCount(loop, f, d) == null) { Fail(loop, "could not start"); break; }
                            capsules++;
                        }
                        int dayNow = f.P.Calendar.Day;
                        for (int k = 0; k < plan.draws && f.P.Capsule.Active != null && f.P.Calendar.Day == dayNow; k++)
                        {
                            var opp = CapsulePlay.Next(f.P.Capsule, d, roster).Opponent.Id;
                            CountedDuel(loop, f, 2, d);
                            TwinDuel(loop, t, opp, 2);
                        }
                        for (int r = 0; r < plan.rounds && f.P.Capsule.Active != null; r++)
                        {
                            int w = rng.Next(100) < 50 ? 0 : 1;
                            var opp = CapsulePlay.Next(f.P.Capsule, d, roster).Opponent.Id;
                            CountedDuel(loop, f, w, d);
                            TwinDuel(loop, t, opp, w);
                        }
                        if (f.P.Capsule.Active == null && pending != null) { CountInvariant(loop, pending, f.P); pending = null; }
                        if (plan.closeUp && f.P.Calendar.Day == dayNow) f.C.CloseUp();
                        // The twin keeps the capsule save's day where it can (Close up when it is behind).
                        for (int g = 0; g < 3 && t.P.Calendar.Day < f.P.Calendar.Day; g++) if (!t.C.CloseUp()) break;
                        if (f.C.Week != weekNow)
                        {
                            int pay = CalDp(f.P) - weekCalDp;
                            weekRows.Add($"week {weekNow + 1}: DP {f.P.Dp - weekStartDp:+#,0;-#,0;0}, net of the capsule's pay {Net(f.P) - weekStartNet:+#,0;-#,0;0}, calendar pay {pay:N0}");
                            if (Net(f.P) >= weekStartNet) falls = false;
                            weekStartDp = f.P.Dp; weekStartNet = Net(f.P); weekNow = f.C.Week; weekCalDp = CalDp(f.P);
                        }
                    }
                    var wp = weekPay.GetValueOrDefault(loop) ?? new Dictionary<int, int>();
                    return (CalDp(f.P) - capsuleCal0 + Kind(f.P, Ledger.AccomplishDuel) + Kind(f.P, Ledger.AccomplishCareer) - Kind(twinStart, Ledger.AccomplishDuel) - Kind(twinStart, Ledger.AccomplishCareer),
                            CalDp(t.P) - twinCal0 + Kind(t.P, Ledger.AccomplishDuel) + Kind(t.P, Ledger.AccomplishCareer) - Kind(twinStart, Ledger.AccomplishDuel) - Kind(twinStart, Ledger.AccomplishCareer),
                            weekRows, falls, wp.Count == 0 ? 0 : wp.Values.Max(), capsules, f.P.Dp - dpStart);
                }
                var main = Run("C10b 28 days", _ => (0, false, 5, null), 28, newCapsuleEachDay: true);
                // Stretched 1: one capsule kept open a week by draw replays (8 counted draws a day, the eighth turns the day), finished on day 7.
                var drawn = Run("C10b draws", day => day < 6 ? (8, false, 0, null) : (0, false, 5, null), 7, newCapsuleEachDay: false);
                // Stretched 2: one capsule split over two days, 2 rounds then Close up, then 3; each day's daily forced to Heavy Day (20,000 dealt today, two of
                // these duels), so both days pass daily-min 2 and pay, on both sides of the twin.
                var split = Run("C10b split", day => day == 0 ? (0, true, 2, "heavy-day") : (0, false, 3, "heavy-day"), 2, newCapsuleEachDay: false);
                bool mainOk = Clean("C10b 28 days") && !countDiffs.ContainsKey("C10b 28 days") && main.falls && main.weeks.Count >= 4 && main.worst <= cap && main.capsuleDp <= main.twinDp && main.capsules == 28;
                bool drawnOk = Clean("C10b draws") && !countDiffs.ContainsKey("C10b draws") && drawn.worst <= cap && drawn.capsuleDp <= drawn.twinDp;
                bool splitOk = Clean("C10b split") && !countDiffs.ContainsKey("C10b split") && split.worst <= cap && split.capsuleDp <= split.twinDp && split.capsuleDp > 0 && split.twinDp > 0;
                int entry0 = ExpectEntry(d, 0);
                if (!(drawnOk && splitOk) || main.capsuleDp > main.twinDp)
                    Console.WriteLine("    !!! A CAPSULE DUEL OUT-EARNED THE SAME DUEL PLAYED FREE, OR A WEEK PAID OVER ITS CAP: stop and report (CAPSULE-BUILD-SPEC 3.7). !!!");
                Verdict($"C10b 28 days of one paid level-0 capsule a day ({main.capsules} capsules, first-times and tiers used up): DP net of the capsule's own table pay falls over every whole week "
                        + $"({string.Join("; ", main.weeks)}), the most a week paid {main.worst:N0} of the {cap:N0} cap, against {entry0 * 7:N0} of entries a week; calendar pay {main.capsuleDp:N0} "
                        + $"against a twin playing the same results as free single duels {main.twinDp:N0}" + Tail("C10b 28 days") + CountTail("C10b 28 days"),
                    mainOk);
                Verdict($"C10b stretched (measured, asserted only within the cap and never above the twin): one capsule ({entry0} DP) kept open a week by 48 counted draw "
                        + $"replays, finished on day 7: calendar pay {drawn.capsuleDp:N0} ({string.Join("; ", drawn.weeks)}; the most a week paid {drawn.worst:N0} of {cap:N0}), the twin "
                        + $"{drawn.twinDp:N0}: DP ROSE that week by {drawn.dpChange:+#,0;-#,0;0}, the owner's call, NOT a pass of the DP-falls-every-week rule; one capsule split over two days "
                        + $"(2 rounds, Close up, 3 rounds; Heavy Day forced each day): calendar pay {split.capsuleDp:N0} (most a week {split.worst:N0}, DP {split.dpChange:+#,0;-#,0;0}), "
                        + $"the twin {split.twinDp:N0}"
                        + Tail("C10b draws") + Tail("C10b split") + CountTail("C10b draws") + CountTail("C10b split"),
                    drawnOk && splitOk);
            }

            // ---- C10c. Nothing counted twice ------------------------------------------------------------------------------------------
            {
                const string loop = "C10c";
                var f = Drive(CalSave(50_000, poolUsed: false));
                int Duels() => f.P.Career.Totals.GetValueOrDefault("duels");
                int Left() => f.P.Career.Totals.GetValueOrDefault("left");
                int Week() => f.C.DuelsThisWeek;
                var rows = new List<string>();
                bool ok = true;
                void Expect(string what, int dDuels, int dWeek, Action act, int dLeft = 0)
                {
                    int d0 = Duels(), w0 = Week(), l0 = Left();
                    act();
                    int dd = Duels() - d0, dw = Week() - w0, dl = Left() - l0;
                    bool good = dd == dDuels && dw == dWeek && dl == dLeft;
                    ok &= good;
                    rows.Add($"{what} {dd}/{dw}{(dLeft != 0 || dl != 0 ? $" left {dl}" : "")}{(good ? "" : $" (want {dDuels}/{dWeek})")}");
                }
                StartCount(loop, f, data);
                // A result recorded twice: the second RecordDuel returns Recorded false and nothing is counted.
                Expect("a win", 1, 1, () => CountedDuel(loop, f, 0, data));
                Expect("the same result again", 0, 0, () => Step10(loop, f, () =>
                {
                    var r2 = CapsulePlay.RecordDuel(f.P, data, 0, DuelEnd.Natural);
                    if (r2.Recorded || Br("doublecount")) f.Duel(Ctx(f.P, "again", 0), Stats(0), CalendarEvents.Capsule);
                    return 0;
                }, lands: 'W'));
                // A draw replay: each played duel counted once.
                Expect("a draw", 1, 1, () => CountedDuel(loop, f, 2, data));
                Expect("its replay", 1, 1, () => CountedDuel(loop, f, 1, data));
                // A save and load between rounds changes no count.
                Expect("a save and load", 0, 0, () => f.Reload());
                // Left live, settled at load and again at the screen's opening: one loss as left, no time.
                Expect("a duel left, settled twice", 1, 0, () =>
                {
                    var opp = CapsulePlay.Next(f.P.Capsule, data, roster).Opponent.Id;
                    CapsulePlay.BeginDuel(f.P.Capsule, data);
                    f.Reload();
                    foreach (var _ in new[] { "load", "screen" })
                        Step10(loop, f, () =>
                        {
                            if (CapsulePlay.SettleLive(f.P, data) is CapsuleDuelResult sr && sr.Recorded) f.Duel(Ctx(f.P, opp, 1, DuelEnd.Left), null);
                            return 0;
                        }, lands: 'C');
                }, dLeft: 1);
                // A forfeit with nothing live counts nothing.
                Expect("a forfeit, nothing live", 0, 0, () => Step10(loop, f, () =>
                {
                    var fr = CapsulePlay.Forfeit(f.P, data);
                    if (fr != null || Br("c10c")) f.Duel(Ctx(f.P, "nobody", 1, DuelEnd.Left), null);
                    return 0;
                }, lands: 'C'));
                // A forfeit with a duel live counts that duel as left, once.
                StartCount(loop, f, data);
                CountedDuel(loop, f, 0, data);
                Expect("a forfeit with a duel live", 1, 0, () =>
                {
                    var opp = CapsulePlay.Next(f.P.Capsule, data, roster).Opponent.Id;
                    CapsulePlay.BeginDuel(f.P.Capsule, data);
                    Step10(loop, f, () =>
                    {
                        if (CapsulePlay.Forfeit(f.P, data) is CapsuleDuelResult fr && fr.Recorded) f.Duel(Ctx(f.P, opp, 1, DuelEnd.Left), null);
                        return 0;
                    }, lands: 'C');
                    Step10(loop, f, () => { CapsulePlay.Forfeit(f.P, data); return 0; }, lands: 'C');
                }, dLeft: 1);
                var deckRow = f.P.Career.Decks.TryGetValue("Capsule " + box, out var cd) ? cd : null;
                Verdict($"C10c nothing counted twice (the Scorebook's duels / the week's counted duels): {string.Join("; ", rows)}; one Scorebook deck row \"Capsule {box}\" "
                        + $"({deckRow?.Duels} duels, loaner {deckRow?.Loaner})" + Tail(loop),
                    ok && Clean(loop) && deckRow != null && deckRow.Loaner);
            }
            try { Directory.Delete(countScratch, recursive: true); } catch { }
        }

        // ---- C11. No pay for not playing; finishing beats restarting (JAK-153 R5, R6, R7) -------------------------------------------
        {
            var rows = new List<string>();
            bool concOk = true, zeroOk = true, cOk = true;
            for (int level = 0; level <= 4; level++)
            {
                // Five concessions or quits: the sitting finishes, the deposit comes back, the seat is lost, nothing is paid.
                var p = Fresh();
                CapsulePlay.Shelf(p, data, box, level);
                int dp0 = p.Dp, pay0 = CapPay(p);
                if (Start("C11 concessions", p, level) == null) { Fail("C11 concessions", "could not start"); continue; }
                Build("C11 concessions", p);
                for (int r = 0; r < 5; r++)
                {
                    var end = Br("c11") && level == 2 && r == 3 ? DuelEnd.Natural : r % 2 == 0 ? DuelEnd.Conceded : DuelEnd.Left;
                    var res = Round("C11 concessions", p, 1, end);
                    cOk &= res != null && res.RoundPay == 0 && !res.Played;
                }
                concOk &= p.Capsule.Active == null && p.Dp - dp0 == -ExpectEntry(data, level) && CapPay(p) - pay0 == ExpectDeposit(data, level);
                // A played-out 0-5: DP-negative (the loss pay and the bonus stay under the seat).
                var q = Fresh();
                CapsulePlay.Shelf(q, data, box, level);
                int dq0 = q.Dp;
                Start("C11 thrown", q, level); Build("C11 thrown", q);
                for (int r = 0; r < 5; r++) Round("C11 thrown", q, 1, r % 3 == 0 ? DuelEnd.TurnCap : DuelEnd.Natural);
                int thrown = q.Dp - dq0;
                zeroOk &= q.Capsule.Active == null && thrown < 0 && thrown == CapsuleCheck.Table(data, level, "LLLLL").Total - ExpectEntry(data, level);
                rows.Add($"tape {level}: five concessions {p.Dp - dp0:+#,0;-#,0;0}, a played 0-5 {thrown:+#,0;-#,0;0}");
            }
            // The walk (CAPSULE-PAY-PROPOSAL R5, econ/forfeit2.py with the deposit): over the pairing's Elo model (the offsets from the rules,
            // each tape's shift, Gus in round 5 where the tape seats him), at every state after round 1 the expected rest of the sitting must be
            // worth at least a fresh sitting's net a duel times the duels left: then forfeiting and paying again never beats playing on.
            // The model is CapsuleWalk's (shared with C12): its constants, the seat's mean Elo above the offset and Gus's edge over par.
            var r0 = data.Rules;
            var walkRows = new List<string>();
            int badUpTo300 = 0, at400 = 0;
            for (int level = 0; level <= 4; level++)
            {
                var lv = data.Level(level)!;
                int deposit = Br("c11") ? 0 : lv.Deposit;   // the break: no deposit, so restarting pays (R5: "Why the deposit")
                foreach (int gap in new[] { 0, 100, 200, 300, 400 })
                {
                    var V = CapsuleWalk(data, level, gap, deposit);
                    double rate = (V(1, 0, r0.OffsetStart) - ExpectEntry(data, level) - deposit) / r0.Rounds;
                    var worse = new SortedSet<string>(StringComparer.Ordinal);
                    void Walk(int r, int w, int off, string h)
                    {
                        if (r > r0.Rounds) return;
                        if (r > 1 && V(r, w, off) < rate * (r0.Rounds + 1 - r)) worse.Add(h);
                        Walk(r + 1, w + 1, Math.Min(r0.OffsetMax, Math.Max(r0.OffsetMin, off + r0.WinStep)), h + "W");
                        Walk(r + 1, w, Math.Min(r0.OffsetMax, Math.Max(r0.OffsetMin, off + r0.LossStep)), h + "L");
                    }
                    Walk(1, 0, r0.OffsetStart, "");
                    if (gap <= 300) badUpTo300 += worse.Count; else at400 += worse.Count;
                    if (worse.Count > 0) walkRows.Add($"tape {level} {gap:+#;-#;0}: {string.Join(",", worse.Take(4))}");
                }
            }
            Verdict($"C11 no pay for not playing: five concessions or quits lose exactly the seat at every tape ({concOk}), each C paid nothing ({cOk}), a played-out 0-5 is DP-negative ({zeroOk}): "
                    + $"{string.Join("; ", rows)}; restarting never beats playing on, gaps 0 to +300 at every tape, over the pairing's Elo model ({badUpTo300} states where it does; "
                    + $"measured at +400: {at400}; {string.Join("; ", walkRows)})" + Tail("C11"),
                Clean("C11") && concOk && cOk && zeroOk && badUpTo300 == 0);
        }

        // ---- C12. The band row (ECONOMY-TARGETS 6; JAK-155's Bands table): the most a sitting can net at a 50-minute sitting (the fastest pace),
        // failing above twice the end-game band's ceiling; par (Elo gap 0) at its best tape at a 70-minute sitting (normal pace) for the floor,
        // over C11's Elo model of the pairing. The capsule pays no one-time DP of its own (its duels pass no reward: no first wins, no repeat pay).
        {
            const int FastMinutes = 50, NormalMinutes = 70;   // CAPSULE-PAY-PROPOSAL 2: the 70-minute sitting, 50 the worst case
            var d = data;
            if (Br("c12") || BandBroken("c12")) { d = CapsuleCheck.FixtureData(cards, catalog, root, roster); d.Rules.PayMax = 30_000; d.Level(4)!.Prize5 += 2_000; }
            int bestNet = int.MinValue, bestLevel = -1, sittings = 0;
            string bestRec = "";
            for (int level = 0; level <= 4; level++)
                for (int code = 0; code < 243; code++)
                {
                    var c = new char[5]; int x = code;
                    for (int i = 0; i < 5; i++) { c[i] = "WLC"[x % 3]; x /= 3; }
                    var rec = new string(c);
                    int net = CapsulePlay.SittingPay(d, level, rec, false) - ExpectEntry(d, level);
                    sittings++;
                    if (net > bestNet) { bestNet = net; bestLevel = level; bestRec = rec; }
                }
            // Par: the expected net of a sitting played out at gap 0, each tape, over C11's walk (CapsuleWalk: the offset moves with each result,
            // Gus in round 5; the whole sitting paid through CapsulePlay.SittingPay, so pay-max applies), less the seat; the deposit comes back.
            var parRows = new List<string>();
            double parBest = double.MinValue;
            int parLevel = -1;
            for (int level = 0; level <= 4; level++)
            {
                int deposit = d.Level(level)!.Deposit;
                double net = CapsuleWalk(d, level, 0, deposit)(1, 0, d.Rules.OffsetStart) - ExpectEntry(d, level) - deposit;
                parRows.Add($"tape {level} {net:+#,0;-#,0}");
                if (net > parBest) { parBest = net; parLevel = level; }
            }
            double fast = Math.Max(0, bestNet) * 60.0 / FastMinutes, normal = parBest * 60.0 / NormalMinutes;
            Console.WriteLine($"    C12 band inputs: the most any sitting nets {bestNet:N0} DP (tape {bestLevel}, {bestRec}, pay-max {d.Rules.PayMax:N0} less the seat), {fast:N0} an hour "
                              + $"at {FastMinutes} minutes; par a sitting by tape (model): {string.Join(", ", parRows)}; the best, tape {parLevel}, {normal:N0} an hour at {NormalMinutes} minutes");
            Band("c12", sittings, normal, fast, 0, Verdict, "none: no first wins or repeat pay in a capsule duel");
        }

        int decksAfter = Directory.Exists(decksDir) ? Directory.GetFiles(decksDir, "*", SearchOption.AllDirectories).Length : 0;
        Verdict($"no deck file was written ({decksBefore} files under decks/ before and {decksAfter} after) and each guarded step checked the scratch folder empty", decksAfter == decksBefore);
        Console.WriteLine($"    (the capsule's loops: {steps:N0} guarded steps, {textChecks:N0} save texts compared line by line, {timer.Elapsed.TotalSeconds:0} s)");
        return bad;
    }

    /// <summary>The capsule pairing's Elo model (CAPSULE-PAY-PROPOSAL R5; C11 and C12): the seat's mean Elo above the offset, Gus's edge over par.</summary>
    private const double CapsuleSeatBias = 25, CapsuleGusEdge = 123;

    /// <summary>
    /// C11's walk, shared with C12: V(r, w, off) is the expected rest of a sitting played out (every round W or L) at round
    /// <paramref name="gap"/> Elo above par, from round r with w wins so far and the pairing at offset off: the round pay still to come,
    /// the finish and prizes, and <paramref name="deposit"/> back. The whole sitting is paid by the game's own
    /// <see cref="CapsulePlay.SittingPay"/> (pay-max applied), less the table pay of the rounds already played.
    /// </summary>
    private static Func<int, int, int, double> CapsuleWalk(Capsules d, int level, int gap, int deposit)
    {
        var r0 = d.Rules;
        var lv = d.Level(level)!;
        int rounds = r0.Rounds;
        var total = Enumerable.Range(0, rounds + 1).Select(w => CapsulePlay.SittingPay(d, level, new string('W', w) + new string('L', rounds - w), false) + (double)deposit).ToArray();
        var memo = new Dictionary<(int, int, int), double>();
        // E: the expected whole-sitting pay (and the deposit) from a state.
        double E(int r, int w, int off)
        {
            if (r > rounds) return total[w];
            if (memo.TryGetValue((r, w, off), out var v)) return v;
            double q = lv.Gus && r == rounds ? 1 / (1 + Math.Pow(10, (CapsuleGusEdge - gap) / 400.0)) : 1 / (1 + Math.Pow(10, (off + lv.Shift + CapsuleSeatBias - gap) / 400.0));
            int up = Math.Min(r0.OffsetMax, Math.Max(r0.OffsetMin, off + r0.WinStep)), down = Math.Min(r0.OffsetMax, Math.Max(r0.OffsetMin, off + r0.LossStep));
            v = q * E(r + 1, w + 1, up) + (1 - q) * E(r + 1, w, down);
            memo[(r, w, off)] = v;
            return v;
        }
        return (r, w, off) => E(r, w, off) - (w * (double)Math.Max(0, lv.WinPay) + (r - 1 - w) * (double)Math.Max(0, lv.LossPay));
    }
}

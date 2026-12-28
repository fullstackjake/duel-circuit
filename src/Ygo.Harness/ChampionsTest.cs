using System.Reflection;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--champions-test [--break step,...]`: the Champion's Circuit (JAK-31, docs/dev/CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md section
/// 6.4), driven through the engine with no Unity and no duel (the winner passed in); also a section of `--campaign-test`. Ten
/// steps: 1 the data, 2 the champion lap and its opponents, 3 the pay of a first lap and a champion lap, 4 the early farm, 5 the
/// guests, 6 the Recipe Book across New Game+, 7 the save migration, 8 the advice keys, 9 the No Limits gate, 10 the tag
/// partners. Every line states one rule and fails when it is broken. `--break` feeds a step the broken rule's expectation
/// (the names are in <see cref="Breaks"/>): the run must then FAIL on that step's line, which shows the line can fail.
/// Scratch saves go to a temp folder and are removed; no real save is touched. A missing hand-written scouting entry is
/// reported, not failed.
/// </summary>
public static class ChampionsTest
{
    /// <summary>The steps `--break` can feed a wrong expectation, to see their line fail.</summary>
    public static readonly string[] Breaks =
    {
        "data", "lap", "pay", "firstlap", "farm", "guests", "recipes", "bare", "champrecipes", "migrate", "inserted", "advice", "gate", "partners", "guestpartner",
    };

    private const int Top = 50_000_000; // past level 99: no level-up DP or tokens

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
        Console.WriteLine("\nThe Champion's Circuit (JAK-31):");
        if (broken.Count > 0) Console.WriteLine($"  --champions-test with the broken rule's expectation for: {string.Join(", ", broken)} (those lines must FAIL)");

        var roster = Personality.LoadFolder(Path.Combine(root, "personalities"));
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var guests = GuestList.Load(Path.Combine(root, "campaign", "guests.txt"), roster);
        var story = Story.Load(Path.Combine(root, "campaign", "story.txt"));
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        var ratings = DeckRatings.Load(Path.Combine(root, "campaign", DeckRatings.FileName));
        var peak = DeckRatings.Load(Path.Combine(root, "campaign", DeckRatings.PeakFileName));
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        Rarity Commonest(uint c) => printings.Commonest(c, cards.Get(c)?.Alias ?? 0);
        string Slug(string name) => Playbooks.Slug(name);
        Deck? LoadDeck(string n) { if (!deckFiles.TryGetValue(n, out var f)) return null; var d = Deck.LoadYdk(f); d.Name = n; return d; }
        Profile Fresh(int cycle = 0, bool champion = false)
        {
            var p = new Profile { Exp = Top, Cycle = cycle };
            p.Collection.CommonestOf = Commonest;
            p.Collection.Printings = printings;
            if (champion) p.Unlocks.Add(Circuits.ChampionKey);
            return p;
        }
        string Label(int c, int m) => $"{c}.{m} {circuits.All[c].Name} {m + 1}";
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-champions-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            // ---- 1. Data ------------------------------------------------------------------------------------------------------
            Console.WriteLine("\n 1. Data (circuits.txt's ngplus:, ngfinalline: and ngline: lines):");
            // Every seat: (label, character, own deck, champion deck, gated deck, pilot, row key for the exception list).
            var seats = new List<(string label, string who, string own, string ng, string nl, string pilot, string row)>();
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                {
                    var x = circuits.All[c].Matches[m];
                    seats.Add((Label(c, m), x.Character.Id, x.Deck, x.NgPlusDeck, x.NgPlusNoLimitsDeck, x.NgPlusNoLimitsPilot, $"{circuits.All[c].Name}|{m + 1}"));
                }
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                {
                    var (lead, second) = circuits.TagCups[t].Matches[m];
                    seats.Add(($"tag{t}.{m} {circuits.TagCups[t].Name} {m + 1} (lead)", lead.Character.Id, lead.Deck, lead.NgPlusDeck, lead.NgPlusNoLimitsDeck, lead.NgPlusNoLimitsPilot, $"{circuits.TagCups[t].Name}|{m + 1}|lead"));
                    seats.Add(($"tag{t}.{m} {circuits.TagCups[t].Name} {m + 1} (partner)", second.Character.Id, second.Deck, second.NgPlusDeck, second.NgPlusNoLimitsDeck, second.NgPlusNoLimitsPilot, $"{circuits.TagCups[t].Name}|{m + 1}|partner"));
                }
            string Rel(string path) => Path.GetRelativePath(Path.Combine(root, "decks"), path).Replace('\\', '/');
            bool Under(string deck, string folder) => deckFiles.TryGetValue(deck, out var f) && Rel(f).StartsWith(folder + "/");
            bool Shipped(string deck) => deckFiles.ContainsKey(deck) && !Under(deck, "no-limits") && !Under(deck, "alley") && deck != "mekk-knight-invoked";
            var missing = seats.Where(s => s.ng.Length == 0).Select(s => s.label).ToList();
            Check($"every circuit match and Tag Cup seat has an ngplus: deck ({seats.Count - missing.Count} of {seats.Count}{(missing.Count > 0 ? "; missing: " + string.Join(", ", missing.Take(8)) + (missing.Count > 8 ? "..." : "") : "")})",
                missing.Count == 0 && seats.Count > 0);
            var badFile = seats.Where(s => s.ng.Length > 0 && !Shipped(s.ng)).Select(s => $"{s.label}: {s.ng}").ToList();
            var unrated = seats.Where(s => s.ng.Length > 0 && !ratings.ContainsKey(s.ng)).Select(s => $"{s.label}: {s.ng}").Distinct().ToList();
            Check($"each champion deck is a .ydk under decks/ (not no-limits/, alley/ or the starter) and rated in {DeckRatings.FileName}"
                  + (badFile.Count + unrated.Count > 0 ? $" (no file: {string.Join(", ", badFile.Take(6))}; unrated: {string.Join(", ", unrated.Take(6))})" : ""),
                badFile.Count == 0 && unrated.Count == 0);
            // The No Limits builds: "build: <pilot>" ... "deck: <deck>" in alley-events.txt.
            var builds = new Dictionary<string, string>();
            {
                string? pilotNow = null;
                foreach (var raw in File.ReadAllLines(Path.Combine(root, "campaign", "alley-events.txt")))
                {
                    var line = raw.Split('#')[0].Trim();
                    if (line.StartsWith("build:")) pilotNow = line.Substring(6).Trim();
                    else if (line.StartsWith("headliner:")) pilotNow = null;
                    else if (pilotNow != null && line.StartsWith("deck:")) { builds[pilotNow] = line.Substring(5).Trim(); pilotNow = null; }
                }
            }
            var gated = seats.Where(s => s.nl.Length > 0 || s.pilot.Length > 0).ToList();
            var badGates = gated.Where(s => !Under(s.nl, "no-limits") || !peak.ContainsKey(s.nl) || !builds.TryGetValue(s.pilot, out var d) || d != s.nl)
                .Select(s => $"{s.label}: {s.nl} {s.pilot}").ToList();
            // Section 2.6: exactly these four rows carry a gated deck.
            var expectedGates = new[]
            {
                ("Master League: Graveyard Kings|3", "nl-snake-eye", "junia"), ("Master League: Graveyard Kings|4", "nl-vanquish-soul", "augie"),
                ("Master League: Houston 2026|3", "nl-branded", "imogen"), ("Master Tag Cup|3|partner", "nl-branded", "imogen"),
            };
            var gateRows = gated.Select(s => (s.row, s.nl, s.pilot)).OrderBy(x => x.row).ToList();
            if (Br("data")) gateRows.RemoveAt(0);
            Check($"exactly the four gated rows of 2.6 carry \"| nolimits <deck> <pilot>\", each a .ydk under decks/no-limits/, rated in {DeckRatings.PeakFileName}, "
                  + $"and its pilot's build: plays it ({string.Join("; ", gated.Select(s => $"{s.label}: {s.nl} {s.pilot}"))}{(badGates.Count > 0 ? "; bad: " + string.Join(", ", badGates) : "")})",
                badGates.Count == 0 && gateRows.SequenceEqual(expectedGates.OrderBy(x => x.Item1)));
            var dupes = new List<string>();
            for (int c = 0; c < circuits.All.Count; c++)
                foreach (var g in circuits.All[c].Matches.Where(x => x.NgPlusDeck.Length > 0).GroupBy(x => x.NgPlusDeck).Where(g => g.Count() > 1))
                    dupes.Add($"{circuits.All[c].Name}: {g.Key} x{g.Count()}");
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                    if (circuits.TagCups[t].Matches[m].lead.NgPlusDeck is { Length: > 0 } a && a == circuits.TagCups[t].Matches[m].partner.NgPlusDeck)
                        dupes.Add($"{circuits.TagCups[t].Name} {m + 1}: {a} twice");
            Check($"no champion deck twice in a circuit or in a tag match{(dupes.Count > 0 ? ": " + string.Join("; ", dupes) : "")}", dupes.Count == 0);
            // Section 2.4: Elo at least the old deck's, except the rows picked by measurement (15.0 and 18.3, both blitzclique).
            var eloExceptions = new HashSet<string> { "Expert Series: The New Wave|1", "Master League: Graveyard Kings|4" };
            double Elo(string d) => ratings.TryGetValue(d, out var e) ? e : 0;
            var weaker = seats.Where(s => s.ng.Length > 0 && Elo(s.ng) < Elo(s.own) && !(eloExceptions.Contains(s.row) && s.ng == "blitzclique"))
                .Select(s => $"{s.label}: {s.ng} {Elo(s.ng):0} < {s.own} {Elo(s.own):0}").ToList();
            Check($"every champion deck rates at least the old deck, except 15.0 and 18.3 (blitzclique){(weaker.Count > 0 ? ": " + string.Join("; ", weaker) : "")}", weaker.Count == 0);
            var finals = circuits.All.Select(c => (c.Name, c.NgFinalLine)).ToList();
            var badFinals = finals.Where(f => f.NgFinalLine.Length == 0 || f.NgFinalLine.Length > 100).Select(f => $"{f.Name} ({f.NgFinalLine.Length})").ToList();
            Check($"every circuit has an ngfinalline: of at most 100 characters{(badFinals.Count > 0 ? ": " + string.Join(", ", badFinals) : "")}", badFinals.Count == 0);
            var bands = circuits.All.Select(c => c.Band).Distinct().ToList();
            // Section 7 writes 2 lines for each of six bands; the Gauntlet (one circuit) has none and its rows fall back to the intro.
            var linedBands = bands.Where(b => b != "Gauntlet").ToList();
            var noLines = linedBands.Where(b => !circuits.NgLines.TryGetValue(b, out var l) || l.Count == 0).ToList();
            var longLines = circuits.NgLines.SelectMany(kv => kv.Value.Where(l => l.Length > 100 || l.Length == 0).Select(l => $"{kv.Key}: {l.Length}")).ToList();
            Check($"every band has ngline: lines, each at most 100 characters ({string.Join(", ", linedBands.Select(b => $"{b} {(circuits.NgLines.TryGetValue(b, out var l) ? l.Count : 0)}"))}"
                  + $"{(noLines.Count > 0 ? "; none: " + string.Join(", ", noLines) : "")}{(longLines.Count > 0 ? "; bad: " + string.Join(", ", longLines) : "")})",
                noLines.Count == 0 && longLines.Count == 0);
            if (bands.Contains("Gauntlet"))
                Console.WriteLine($"  info the Gauntlet band has {(circuits.NgLines.TryGetValue("Gauntlet", out var gl) ? gl.Count : 0)} ngline: lines (section 7 counts six bands; without lines its non-final rows show the intro)");
            var scouted = File.ReadAllLines(Path.Combine(root, "campaign", "scouting.txt")).Select(l => l.Split('#')[0].Trim())
                .Where(l => l.StartsWith("deck:")).Select(l => l.Substring(5).Trim()).ToHashSet();
            var unscouted = seats.Select(s => s.ng).Where(d => d.Length > 0 && !scouted.Contains(d)).Distinct().OrderBy(d => d).ToList();
            Console.WriteLine($"  {(unscouted.Count == 0 ? "ok  " : "info")} every champion deck has a hand-written scouting entry (reported, not failed)"
                              + (unscouted.Count > 0 ? $": missing {string.Join(", ", unscouted)}" : ""));

            // ---- 2. The champion lap and its opponents ---------------------------------------------------------------------------
            Console.WriteLine("\n 2. The champion lap (Circuits.IsChampionLap, Opponent, TagOpponents):");
            var skills = roster.ToDictionary(p => p.Id, p => p.Skill);
            var cycle0 = Fresh(0, champion: true);
            var unmarked = Fresh(1);
            var champ = Fresh(1, champion: true);
            bool lapRule = !Circuits.IsChampionLap(Fresh(0)) && !Circuits.IsChampionLap(cycle0) && Circuits.IsChampionLap(unmarked) == Br("lap") && Circuits.IsChampionLap(champ) != Br("lap");
            Check("IsChampionLap: false at cycle 0 (even with the mark), false at cycle 1 without the champion mark, true with it", lapRule);
            var notSame = new List<string>();
            var wrongCopy = new List<string>();
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                {
                    var own = circuits.All[c].Matches[m];
                    if (!ReferenceEquals(circuits.Opponent(cycle0, c, m), own) || !ReferenceEquals(circuits.Opponent(unmarked, c, m), own)) notSame.Add(Label(c, m));
                    var o = circuits.Opponent(champ, c, m);
                    string want = own.NgPlusDeck.Length > 0 ? own.NgPlusDeck : own.Deck;
                    if (ReferenceEquals(o, own) || o.Deck != want || o.Character.Id != own.Character.Id || Math.Abs(o.Character.Skill - Circuits.ChampionSkill) > 1e-9)
                        wrongCopy.Add($"{Label(c, m)}: {o.Deck} at {o.Character.Skill:0.00}");
                }
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                {
                    var (lead, second) = circuits.TagCups[t].Matches[m];
                    var first = circuits.TagOpponents(cycle0, t, m);
                    if (!ReferenceEquals(first.lead, lead) || !ReferenceEquals(first.partner, second)) notSame.Add($"tag{t}.{m}");
                    var (cl, cp) = circuits.TagOpponents(champ, t, m);
                    foreach (var (o, own) in new[] { (cl, lead), (cp, second) })
                        if (ReferenceEquals(o, own) || o.Deck != (own.NgPlusDeck.Length > 0 ? own.NgPlusDeck : own.Deck) || Math.Abs(o.Character.Skill - Circuits.ChampionSkill) > 1e-9)
                            wrongCopy.Add($"tag{t}.{m}: {o.Deck} at {o.Character.Skill:0.00}");
                }
            var ryo = circuits.Opponent(champ, 0, 0);
            Check($"outside a champion lap Opponent and TagOpponents return the match itself (same instance){(notSame.Count > 0 ? ": not for " + string.Join(", ", notSame.Take(6)) : "")}", notSame.Count == 0);
            bool rosterKept = roster.All(p => p.Skill == skills[p.Id]) && circuits.All[0].Matches[0].Character.Skill == skills[circuits.All[0].Matches[0].Character.Id];
            Check($"in a champion lap they return a copy with the ngplus: deck at skill {Circuits.ChampionSkill:0.0} (0.0: {ryo.Character.Name} {ryo.Deck} at {ryo.Character.Skill:0.00}; "
                  + $"the roster's {circuits.All[0].Matches[0].Character.Name} still {circuits.All[0].Matches[0].Character.Skill:0.00}){(wrongCopy.Count > 0 ? ": wrong " + string.Join(", ", wrongCopy.Take(6)) : "")}",
                wrongCopy.Count == 0 && rosterKept);

            // ---- 3. Pay: a first lap at today's rates, then a champion lap ------------------------------------------------------
            Console.WriteLine("\n 3. Pay (FirstWinDp, ChampionWinDp, the prize keys):");
            string PrizeLedger = Ledger.Prize(Ledger.Circuit), TagPrizeLedger = Ledger.Prize(Ledger.Tag);
            int Earned(Profile p, string kind) => p.DpEarned.TryGetValue(kind, out var v) ? v : 0;
            var lapper = Fresh();
            var payWrong = new List<string>();
            int lapTokens = 0;
            void PlayLap(Profile p, bool champion, List<string> wrong, ref int tokens, bool brokenExpectation = false)
            {
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    {
                        bool last = m == circuits.All[c].Matches.Count - 1;
                        int dp0 = p.Dp, tok0 = p.Tokens;
                        var r = circuits.Record(p, c, m, 0);
                        int win = champion && !brokenExpectation ? circuits.ChampionWinDp(c) : circuits.WinDp(c) + Circuits.FirstWinBonus;
                        int want = win + (last && !champion ? circuits.All[c].Prize : 0);
                        int wantTokens = last ? circuits.TokensForClearing(c) : 0;
                        bool summary = !champion || (r.Summary.Contains("champion's first win") && (!last || r.Summary.Contains("prize paid on your first lap")));
                        if (r.Dp != want || p.Dp - dp0 != want || r.Tokens != wantTokens || p.Tokens - tok0 != wantTokens || !r.FirstWin || r.Champion != champion || !summary)
                            wrong.Add($"{Label(c, m)}: {r.Dp} (want {want}), tokens {r.Tokens}, champion {r.Champion}, \"{r.Summary}\"");
                        tokens += r.Tokens;
                    }
                for (int t = 0; t < circuits.TagCups.Count; t++)
                    for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                    {
                        bool last = m == circuits.TagCups[t].Matches.Count - 1;
                        int dp0 = p.Dp;
                        var r = circuits.RecordTag(p, t, m, 0);
                        int after = circuits.TagCups[t].After;
                        int win = champion && !brokenExpectation ? circuits.ChampionWinDp(after) : circuits.WinDp(after) + Circuits.FirstWinBonus;
                        int want = win + (last && !champion ? circuits.TagCups[t].Prize : 0);
                        int wantTokens = last ? Circuits.TagCupClearTokens : 0;
                        if (r.Dp != want || p.Dp - dp0 != want || r.Tokens != wantTokens || r.Champion != champion)
                            wrong.Add($"tag{t}.{m}: {r.Dp} (want {want}), tokens {r.Tokens}, champion {r.Champion}");
                        tokens += r.Tokens;
                    }
            }
            bool dueBefore = Enumerable.Range(0, circuits.All.Count).All(c => circuits.PrizeDue(lapper, c) && circuits.FirstWinDp(lapper, c) == circuits.WinDp(c) + Circuits.FirstWinBonus)
                             && Enumerable.Range(0, circuits.TagCups.Count).All(t => circuits.TagPrizeDue(lapper, t)
                                 && circuits.TagFirstWinDp(lapper, t) == circuits.WinDp(circuits.TagCups[t].After) + Circuits.FirstWinBonus);
            PlayLap(lapper, false, payWrong, ref lapTokens);
            Check($"a scripted first lap pays exactly today's numbers at every match and cup (WinDp + {Circuits.FirstWinBonus}, the prize at the clear, the clear tokens: {lapTokens})"
                  + (payWrong.Count > 0 ? ": " + string.Join("; ", payWrong.Take(5)) : ""), payWrong.Count == 0 && dueBefore);
            var keysWanted = circuits.All.Select(Circuits.PrizeKey).Concat(circuits.TagCups.Select(Circuits.TagPrizeKey)).Append(Circuits.ChampionKey).ToList();
            var keysMissing = keysWanted.Where(k => !lapper.Unlocks.Contains(k)).ToList();
            Check($"the clears write every prize: and tagprize: key and champion ({keysWanted.Count - keysMissing.Count} of {keysWanted.Count}; e.g. {Circuits.PrizeKey(circuits.All[1])}, "
                  + $"{(circuits.TagCups.Count > 0 ? Circuits.TagPrizeKey(circuits.TagCups[0]) : "")}){(keysMissing.Count > 0 ? ": missing " + string.Join(", ", keysMissing.Take(5)) : "")}",
                keysMissing.Count == 0 && Circuits.PrizeKey(circuits.All[1]) == "prize:" + Slug(circuits.All[1].Name)
                && (circuits.TagCups.Count == 0 || Circuits.TagPrizeKey(circuits.TagCups[0]) == "tagprize:" + Slug(circuits.TagCups[0].Name)));
            int prize0 = Earned(lapper, PrizeLedger), tagPrize0 = Earned(lapper, TagPrizeLedger), spent0 = lapper.DpSpent.Values.Sum();
            lapper.NewGamePlus(circuits);
            var champWrong = new List<string>();
            int champTokens = 0;
            bool championLap = Circuits.IsChampionLap(lapper);
            PlayLap(lapper, true, champWrong, ref champTokens, Br("pay"));
            bool formula = Enumerable.Range(0, circuits.All.Count).All(c => circuits.ChampionWinDp(c) == Circuits.RepeatWinDp + (int)Math.Round(circuits.WinDp(c) * Circuits.ChampionShare)
                                                                         && !circuits.PrizeDue(lapper, c) && circuits.FirstWinDp(Fresh(1, true).Also(p => p.Unlocks.Add(Circuits.PrizeKey(circuits.All[c]))), c) == circuits.ChampionWinDp(c));
            Check($"after NewGamePlus(circuits) (a champion lap: {championLap}) a full lap pays ChampionWinDp per first win ({circuits.ChampionWinDp(0)} in the {circuits.All[0].Name} to "
                  + $"{circuits.ChampionWinDp(circuits.All.Count - 1)} in the {circuits.All[^1].Name}), no prize, the clear tokens ({champTokens} of {lapTokens}); "
                  + $"the circuit.prize ({prize0:N0}) and tag.prize ({tagPrize0:N0}) totals don't move" + (champWrong.Count > 0 ? ": " + string.Join("; ", champWrong.Take(5)) : ""),
                championLap && champWrong.Count == 0 && formula && champTokens == lapTokens && circuits.ChampionWinDp(0) == 188 && circuits.ChampionWinDp(circuits.All.Count - 1) == 797
                && Earned(lapper, PrizeLedger) == prize0 && Earned(lapper, TagPrizeLedger) == tagPrize0 && lapper.DpSpent.Values.Sum() == spent0);

            // e. The first lap's words are today's, character for character; a loaner's champion win pays its share; a guest with only pre-mark history.
            {
                var words = Fresh();
                var w0 = circuits.Record(words, 0, 0, 0);
                for (int m = 1; m < circuits.All[0].Matches.Count - 1; m++) circuits.Record(words, 0, m, 0);
                var wClear = circuits.Record(words, 0, circuits.All[0].Matches.Count - 1, 0);
                // Today's strings, written out (Circuits.WinPart and Record before JAK-31): "+350 DP (first win)", then the clear's parts.
                string want0 = $"+{circuits.WinDp(0) + Circuits.FirstWinBonus} DP (first win)";
                string wantClear = $"+{circuits.WinDp(0) + Circuits.FirstWinBonus} DP (first win) · {circuits.All[0].Name} cleared! +{circuits.All[0].Prize} DP prize · +1 Card Token · {circuits.All[1].Name} unlocked";
                if (Br("firstlap")) want0 = want0.Replace("(first win)", "(champion's first win)");
                Check($"the first lap's results read as today: \"{w0.Summary}\" and \"{wClear.Summary}\"", w0.Summary == want0 && wClear.Summary == wantClear);
                var lent = Fresh(1, champion: true);
                lent.Unlocks.Add(Circuits.PrizeKey(circuits.All[0]));
                var lr = circuits.Record(lent, 0, 0, 0, loaner: true);
                int lentWant = (int)Math.Round(188 * Loaners.DpShare); // 150 + a quarter of the Beginner Circuit's 150, then the loaner's share
                if (Br("firstlap")) lentWant = 188;
                Check($"a loaner win in a champion lap pays round(188 x {Loaners.DpShare}) = {lentWant} ({lr.Dp}: \"{lr.Summary}\")", lr.Dp == lentWant && lr.Champion);
                // A save from before the guest marks existed: cycle 1, this cycle's wins cleared, Ines beaten in an earlier cycle (Wins), no
                // guestprize key. The engine reads only the key, so it can't tell her prize was paid: the win pays the prize again (the
                // first-lap rate), once, and writes the key. Section 4's migration writes no guestprize key from Wins.
                var inesG = guests.All.FirstOrDefault(g => g.Character.Id == "ines");
                if (inesG != null)
                {
                    var old = Fresh(1);
                    old.Wins["ines"] = 2;
                    circuits.Migrate(old);
                    var or = GuestList.Record(old, circuits, inesG, false, 0);
                    var again = GuestList.Record(old, circuits, inesG, false, 0);
                    bool paidAgain = or.FirstWin && or.Dp == circuits.WinDp(circuits.Current(old)) + inesG.Prize && old.Unlocks.Contains(GuestList.PrizeKey("ines"));
                    Check($"a cycle-1 save with only pre-mark history against Ines (Wins 2, no guestprize key) is paid her prize again, once ({or.Dp:N0}: \"{or.Summary}\"; then {again.Dp} {(again.Repeat ? "rematch" : "")})",
                        paidAgain != Br("firstlap") && again.Repeat && again.Dp == Circuits.RepeatWinDp);
                }
            }

            // ---- 4. The early farm -------------------------------------------------------------------------------------------
            Console.WriteLine("\n 4. The early New Game+ farm:");
            var farmer = Fresh();
            for (int m = 0; m < circuits.All[0].Matches.Count; m++) circuits.Record(farmer, 0, m, 0);
            int farmPrize = Earned(farmer, PrizeLedger), farmDp = farmer.Dp, farmTokens = farmer.Tokens;
            farmer.NewGamePlus(circuits);
            DuelReward? farmClear = null;
            for (int m = 0; m < circuits.All[0].Matches.Count; m++) farmClear = circuits.Record(farmer, 0, m, 0);
            int farmWant = Br("farm") ? circuits.All[0].Matches.Count * (circuits.WinDp(0) + Circuits.FirstWinBonus) + circuits.All[0].Prize
                : circuits.All[0].Matches.Count * circuits.ChampionWinDp(0);
            Check($"clear the {circuits.All[0].Name}, New Game+, clear it again: the second clear pays {farmer.Dp - farmDp:N0} DP "
                  + $"({circuits.All[0].Matches.Count} x {circuits.ChampionWinDp(0)}), no prize, its clear token (\"{farmClear?.Summary}\")",
                farmer.Dp - farmDp == farmWant && farmWant == circuits.All[0].Matches.Count * 188 && Earned(farmer, PrizeLedger) == farmPrize
                && farmClear?.ClearedCircuit != null && farmer.Tokens - farmTokens == circuits.TokensForClearing(0));
            // Outside a champion lap (no mark) the champion rate is worded neutrally (owner, 2026-11-30).
            Check("that save isn't in a champion lap, so its win reads \"(first win, prize already paid)\", never \"champion's\"",
                !Circuits.IsChampionLap(farmer) && farmClear != null && farmClear.Champion
                && farmClear.Summary.Contains(Br("farm") ? "(champion's first win)" : "(first win, prize already paid)") && (Br("farm") || !farmClear.Summary.Contains("champion's")));

            // ---- 5. Guests ---------------------------------------------------------------------------------------------------
            Console.WriteLine("\n 5. Guests (every prize once per save; a guest beaten in an earlier cycle is a rematch):");
            var ilse = guests.All.FirstOrDefault(g => g.Character.Id == "ilse");
            var ines = guests.All.FirstOrDefault(g => g.Character.Id == "ines");
            if (ilse == null || ines == null || !ines.HasTag) Check("Ilse and Ines (with a tag partner) are guests", false);
            else
            {
                var host = Fresh();
                string GuestPrize = Ledger.Prize(Ledger.Guest);
                var firsts = new[] { (ilse, false), (ines, false), (ines, true) }.Select(x => (x, r: GuestList.Record(host, circuits, x.Item1, x.Item2, 0))).ToList();
                bool firstPaid = firsts.All(f => f.r.FirstWin && f.r.Dp == circuits.WinDp(circuits.Current(host)) + f.x.Item1.Prize);
                int guestPrize0 = Earned(host, GuestPrize);
                host.NewGamePlus(circuits);
                // Partway through the next lap, so the first-lap rate (WinDp of the current circuit) differs from RepeatWinDp.
                for (int c = 0; c <= 4; c++) for (int m = 0; m < circuits.All[c].Matches.Count; m++) host.MatchWins[Profile.MatchKey(c, m)] = 1;
                var problems = new List<string>();
                int level = 20;
                foreach (var (g, tag) in new[] { (ilse, false), (ines, false), (ines, true) })
                {
                    bool due = GuestList.PrizeDue(g, host, tag);
                    host.Exp = ExpFor(level) - 1; // the win crosses a level: it must pay Card Tokens only
                    int dp0 = host.Dp;
                    var r = GuestList.Record(host, circuits, g, tag, 0);
                    int want = Br("guests") ? circuits.WinDp(circuits.Current(host)) : Circuits.RepeatWinDp;
                    if (due || r.FirstWin || !r.Repeat || r.Dp != want || host.Dp - dp0 != want || r.LevelUps.Count == 0 || r.LevelUps.Any(u => u.Dp != 0 || u.Tokens < 1))
                        problems.Add($"{g.Character.Id}{(tag ? " tag" : "")}: due {due}, {r.Dp} DP, repeat {r.Repeat}, level-ups {string.Join("/", r.LevelUps.Select(u => $"{u.Dp}dp+{u.Tokens}t"))}");
                    level += 3;
                }
                Check($"beat Ilse (\"once\"), Ines and Ines's tag duel, New Game+, beat them again: {Circuits.RepeatWinDp} DP each, no prize (guest.prize stays {guestPrize0:N0}), "
                      + $"token-only level-ups{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}",
                    firstPaid && problems.Count == 0 && Earned(host, GuestPrize) == guestPrize0 && host.Unlocks.Contains(GuestList.TagPrizeKey("ines")));
            }

            // ---- 6. Recipes across New Game+ ----------------------------------------------------------------------------------
            Console.WriteLine("\n 6. The Recipe Book across New Game+:");
            var reader = Fresh();
            var firstRecipe = circuits.Record(reader, 0, 0, 0) is var _ ? RecipeBook.JustUnlocked(circuits, reader, 0, 0) : null;
            for (int c = 0; c < 4; c++) for (int m = 0; m < circuits.All[c].Matches.Count; m++) circuits.Record(reader, c, m, 0);
            if (circuits.TagCups.Count > 0) for (int m = 0; m < circuits.TagCups[0].Matches.Count; m++) circuits.RecordTag(reader, 0, m, 0);
            var before = RecipeBook.Unlocked(circuits, reader).Select(r => r.Key).ToList();
            reader.NewGamePlus(circuits);
            var after = RecipeBook.Unlocked(circuits, reader).Select(r => r.Key).ToList();
            var readerBack = SaveLoad(reader, scratch);
            var afterLoad = RecipeBook.Unlocked(circuits, readerBack).Select(r => r.Key).ToList();
            bool keptKeys = RecipeBook.Unlocked(circuits, reader).All(r => reader.Unlocks.Contains(RecipeBook.KeptKey(r)) && RecipeBook.KeptKey(r) == "recipekept:" + r.Key);
            circuits.Record(reader, 0, 0, 0);
            var notNew = RecipeBook.JustUnlocked(circuits, reader, 0, 0);
            var notNewTag = circuits.TagCups.Count > 0 && circuits.RecordTag(reader, 0, 0, 0) is var _ ? RecipeBook.JustUnlockedTag(circuits, reader, 0, 0) : new List<Recipe>();
            if (Br("recipes")) after = after.Skip(1).ToList();
            Check($"the {before.Count} recipes unlocked stay unlocked after NewGamePlus(circuits) ({after.Count}) and a save/load ({afterLoad.Count}); RecipeBook.Unlocked (the loaners' "
                  + $"source) is the same list; a first-lap first win still announces its recipe ({firstRecipe?.Key}); a kept recipe's win announces nothing ({notNew?.Key ?? "null"}, tag {notNewTag.Count})",
                before.Count > 0 && before.SequenceEqual(after) && before.SequenceEqual(afterLoad) && keptKeys && firstRecipe != null && notNew == null && notNewTag.Count == 0);
            // NewGamePlus() without circuits (the harness's old callers): the next load's migration restores them through the Cycle >= 1 proxy.
            // The save is migrated first (as every loaded save is), so it holds prizes:2026-12: NewGamePlus() must drop that gate or the
            // next load's MigrateChampion would skip the save and the recipes would stay dark.
            var bare = Fresh();
            circuits.Migrate(bare);
            bool bareGated = bare.Unlocks.Contains(Circuits.PrizesMigrated);
            for (int c = 0; c < 4; c++) for (int m = 0; m < circuits.All[c].Matches.Count; m++) circuits.Record(bare, c, m, 0);
            var bareBefore = RecipeBook.Unlocked(circuits, bare).Select(r => r.Key).ToList();
            bare.NewGamePlus();
            int bareDark = RecipeBook.Unlocked(circuits, bare).Count;
            var bareLoaded = SaveLoad(bare, scratch);
            circuits.Migrate(bareLoaded);
            var bareAfter = RecipeBook.Unlocked(circuits, bareLoaded).Select(r => r.Key).ToList();
            if (Br("bare")) bareAfter.Clear();
            Check($"on a migrated save (gate key held: {bareGated}), NewGamePlus() without circuits relocks ({bareDark} of {bareBefore.Count}) until the next load's Migrate "
                  + $"brings every one back ({bareAfter.Count})",
                bareGated && bareBefore.Count > 0 && bareDark < bareBefore.Count && bareBefore.All(bareAfter.Contains));
            // c. A champion deck unlocks no recipe; a "same" row still does; old-deck wins before the mark stay open after it.
            {
                int novice = Enumerable.Range(0, circuits.TagCups.Count).First(t => circuits.TagCups[t].Name.StartsWith("Novice"));
                var (nl, np) = circuits.TagCups[novice].Matches[0];
                var tagChamp = Fresh(1, champion: true);
                circuits.RecordTag(tagChamp, novice, 0, 0);
                var tagNews = RecipeBook.JustUnlockedTag(circuits, tagChamp, novice, 0).Select(r => r.Key).ToList();
                var tagUnlocked = RecipeBook.Unlocked(circuits, tagChamp).Select(r => r.Key).ToList();
                string oldLead = RecipeBook.Key(nl.Character.Id, nl.Deck), oldPartner = RecipeBook.Key(np.Character.Id, np.Deck);
                if (Br("champrecipes")) tagUnlocked.Add(oldLead);
                Check($"a champion save's first win at tag{novice}.0 ({nl.NgPlusDeck} + {np.NgPlusDeck}) unlocks and announces nothing (not {oldLead} or {oldPartner}): "
                      + $"announced [{string.Join(", ", tagNews)}], unlocked [{string.Join(", ", tagUnlocked)}]",
                    tagNews.Count == 0 && tagUnlocked.Count == 0);
                int sc = -1, sm = -1;
                for (int c = 0; c < circuits.All.Count && sc < 0; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                        if (circuits.All[c].Matches[m].NgPlusDeck == circuits.All[c].Matches[m].Deck && circuits.All[c].Matches[m].NgPlusNoLimitsDeck.Length == 0) { sc = c; sm = m; break; }
                var same = sc >= 0 ? circuits.All[sc].Matches[sm] : null;
                var sameSave = Fresh(1, champion: true);
                if (sc >= 0) circuits.Record(sameSave, sc, sm, 0);
                var sameNew = sc >= 0 ? RecipeBook.JustUnlocked(circuits, sameSave, sc, sm) : null;
                string sameKey = same == null ? "" : RecipeBook.Key(same.Character.Id, same.Deck);
                Check($"a \"same\" row ({(sc >= 0 ? Label(sc, sm) : "none")}: {same?.Deck}) won on a champion save unlocks and announces its own recipe {sameKey} ({sameNew?.Key ?? "null"})",
                    same != null && sameNew?.Key == sameKey && RecipeBook.Unlocked(circuits, sameSave).Any(r => r.Key == sameKey));
                // A cycle-1 save without the mark: first-lap wins against the old decks, then the Gauntlet's clear writes the mark.
                var late = Fresh(1);
                circuits.Migrate(late);
                circuits.Record(late, 0, 0, 0);
                circuits.Record(late, 0, 1, 0);
                string ryoClassic = RecipeBook.Key(circuits.All[0].Matches[0].Character.Id, circuits.All[0].Matches[0].Deck);
                string braskWarriors = RecipeBook.Key(circuits.All[0].Matches[1].Character.Id, circuits.All[0].Matches[1].Deck);
                bool openBefore = RecipeBook.Unlocked(circuits, late).Select(r => r.Key).ToHashSet().IsSupersetOf(new[] { ryoClassic, braskWarriors });
                int g = circuits.All.Count - 1;
                for (int m = 0; m < circuits.All[g].Matches.Count; m++) circuits.Record(late, g, m, 0);
                var lateOpen = RecipeBook.Unlocked(circuits, late).Select(r => r.Key).ToHashSet();
                if (Br("champrecipes")) lateOpen.Remove(ryoClassic);
                Check($"a cycle-1 save without the mark that beat {ryoClassic} and {braskWarriors} (old decks: {openBefore}) and then clears the {circuits.All[g].Name} "
                      + $"(mark {late.Unlocks.Contains(Circuits.ChampionKey)}) keeps both open ({lateOpen.Contains(ryoClassic)}, {lateOpen.Contains(braskWarriors)})",
                    openBefore && late.Unlocks.Contains(Circuits.ChampionKey) && Circuits.IsChampionLap(late) && lateOpen.Contains(ryoClassic) && lateOpen.Contains(braskWarriors));
            }

            // ---- 7. Migration ------------------------------------------------------------------------------------------------
            Console.WriteLine("\n 7. Save migration (Circuits.MigrateChampion through Migrate):");
            static bool Ours(string k) => !k.StartsWith("wasdone:") && !k.StartsWith(RecipeBook.FormerPrefix);
            IEnumerable<string> PrizesTo(int last) => Enumerable.Range(0, last + 1).Select(i => Circuits.PrizeKey(circuits.All[i]));
            IEnumerable<string> KeptOf(IEnumerable<Recipe> rs) => rs.Select(RecipeBook.KeptKey);
            var cases = new List<(string name, Func<Profile> make, Func<Profile, HashSet<string>> expect)>();
            cases.Add(("cycle 0, mid-band (circuits 0-4 cleared, two wins in 5, the first Tag Cup)", () =>
            {
                var p = Fresh();
                for (int c = 0; c <= 4; c++) for (int m = 0; m < circuits.All[c].Matches.Count; m++) p.MatchWins[Profile.MatchKey(c, m)] = 1;
                p.MatchWins[Profile.MatchKey(5, 0)] = 1; p.MatchWins[Profile.MatchKey(5, 1)] = 1;
                for (int m = 0; m < circuits.TagCups[0].Matches.Count; m++) p.MatchWins[Circuits.TagKey(0, m)] = 1;
                return p;
            }, p => PrizesTo(4).Append(Circuits.TagPrizeKey(circuits.TagCups[0])).Concat(KeptOf(RecipeBook.Unlocked(circuits, p))).ToHashSet()));
            cases.Add(("cycle 1 champion (Seen: champion, tag-night-clear; one win this cycle; Brask beaten; Vera's book page seen)", () =>
            {
                var p = Fresh(1);
                p.Seen.Add("champion"); p.Seen.Add("tag-night-clear"); p.Seen.Add("recipe:" + RecipeBook.Key("vera", "warriors"));
                p.MatchWins[Profile.MatchKey(0, 0)] = 1; p.Wins["brask"] = 2;
                return p;
            }, p => PrizesTo(circuits.All.Count - 1).Append(Circuits.ChampionKey).Append(Circuits.TagPrizeKey(circuits.TagCups[0]))
                // 0.0 won (Ryo's classic), Brask beaten (his fury-from-the-deep, and through the swaps his warriors and gadgets: every
                // pairing of his), Vera's warriors page seen.
                .Concat(new[] { "rookie-ryo|classic", "brask|fury-from-the-deep", "brask|warriors", "brask|gadgets", "vera|warriors" }.Select(k => RecipeBook.KeptPrefix + k)).ToHashSet()));
            cases.Add(("cycle 1 that stopped at circuit 3 (Seen: beginner-clear, rookie-cup-clear, novice; Ryo beaten)", () =>
            {
                var p = Fresh(1);
                p.Seen.Add("beginner-clear"); p.Seen.Add("rookie-cup-clear"); p.Seen.Add("novice");
                p.Wins["rookie-ryo"] = 1;
                return p;
            }, p => PrizesTo(3).Concat(new[] { "rookie-ryo|classic", "rookie-ryo|classic-2011", "rookie-ryo|warriors" }.Select(k => RecipeBook.KeptPrefix + k)).ToHashSet())); // Ryo's pairings (warriors through its was: line)
            // An old cycle-0 save that cleared the Gauntlet before Fall Format and October 2026 were inserted: their clear scenes unseen.
            var inserted = new[] { "Expert Series: Fall Format", "Master League: October 2026" };
            Profile OldGauntlet(int cycle)
            {
                var p = Fresh(cycle);
                foreach (var c in circuits.All.Where(c => !inserted.Contains(c.Name)))
                    foreach (var sc in story.Scenes.Where(sc => sc.Trigger == "clear:" + c.Name)) p.Seen.Add(sc.Id);
                return p;
            }
            // At cycle 0 only circuits shown cleared earn a key: with no wins, those whose clear scene (story.txt) was seen.
            var notInserted = circuits.All.Where(c => !inserted.Contains(c.Name) && story.Scenes.Any(sc => sc.Trigger == "clear:" + c.Name)).Select(Circuits.PrizeKey).ToList();
            cases.Add(("cycle 0 that cleared the Gauntlet before Fall Format and October 2026 (their clear scenes unseen, no wins): no key for those two", () => OldGauntlet(0),
                p => notInserted.Append(Circuits.ChampionKey).ToHashSet()));
            cases.Add(("the same save at cycle 1 (every prize up to the furthest clear)", () => OldGauntlet(1),
                p => PrizesTo(circuits.All.Count - 1).Append(Circuits.ChampionKey).ToHashSet()));
            cases.Add(("a save with a guesttag: win", () =>
            {
                var p = Fresh();
                p.MatchWins["guesttag:ines"] = 1;
                return p;
            }, p => new HashSet<string> { GuestList.TagPrizeKey("ines") }));
            foreach (var (name, make, expect) in cases)
            {
                var p = make();
                var want = expect(p);
                want.Add(Circuits.PrizesMigrated);
                if (Br("migrate")) want.Remove(want.First());
                var start = p.Unlocks.ToHashSet();
                circuits.Migrate(p);
                var gained = p.Unlocks.Where(k => !start.Contains(k) && Ours(k)).ToHashSet();
                // Migrate's deck-swap step runs first: a former recipe it restores (formerrecipe:) is unlocked by the time MigrateChampion keeps them.
                var fromSwaps = p.Unlocks.Where(k => !start.Contains(k) && k.StartsWith(RecipeBook.FormerPrefix)).Select(f => "recipekept:" + f.Substring(RecipeBook.FormerPrefix.Length)).ToHashSet();
                want.UnionWith(fromSwaps);
                var once = p.Unlocks.ToHashSet();
                circuits.Migrate(p);
                bool stable = p.Unlocks.SetEquals(once);
                // The same through MigrateChampion with the story (the app's Migrate passes none; alone, without the swap step's recipes).
                var q = make();
                var qStart = q.Unlocks.ToHashSet();
                circuits.MigrateChampion(q, story);
                var qGained = q.Unlocks.Where(k => !qStart.Contains(k) && Ours(k)).ToHashSet();
                // Byte check: a migrated save re-saves byte-identical after a load and another Migrate.
                var path = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".txt");
                p.Save(path, backup: false);
                var bytes = File.ReadAllBytes(path);
                var back = Profile.Load(path)!;
                circuits.Migrate(back);
                back.Save(path, backup: false);
                bool same = bytes.SequenceEqual(File.ReadAllBytes(path));
                // MigrateChampion alone gives every key but the swap-restored ones; a former recipe that is also met elsewhere (Vera's
                // warriors: a was: line and a Tag Night pairing, JAK-186) comes from both, so it may be in qGained too.
                bool agrees = qGained.IsSubsetOf(gained) && gained.Except(qGained).All(fromSwaps.Contains);
                var extra = gained.Except(want).ToList();
                var lacking = want.Except(gained).ToList();
                Check($"migration, {name}: exactly the listed keys ({gained.Count}: {string.Join(", ", gained.Where(k => !k.StartsWith("recipekept:")).OrderBy(k => k).Take(6))}"
                      + $"{(gained.Count(k => !k.StartsWith("recipekept:")) > 6 ? "..." : "")} + {gained.Count(k => k.StartsWith("recipekept:"))} recipekept:); a second Migrate adds nothing; "
                      + $"MigrateChampion(story) agrees ({agrees}); stable ({stable}); re-saved byte-identical ({same})"
                      + (extra.Count > 0 ? $"; extra: {string.Join(", ", extra.Take(5))}" : "") + (lacking.Count > 0 ? $"; lacking: {string.Join(", ", lacking.Take(5))}" : ""),
                    extra.Count == 0 && lacking.Count == 0 && stable && agrees && same);
            }
            // That old cycle-0 save's first win at an inserted circuit pays the first-lap rate, its prize still owed.
            {
                var p = OldGauntlet(0);
                circuits.Migrate(p);
                var bad = new List<string>();
                foreach (var name in inserted)
                {
                    int c = circuits.All.ToList().FindIndex(x => x.Name == name);
                    if (c < 0) { bad.Add(name + ": missing"); continue; }
                    var r = circuits.Record(p, c, 0, 0);
                    string want = $"+{circuits.WinDp(c) + Circuits.FirstWinBonus} DP (first win)";
                    if (Br("inserted")) want = $"+{circuits.ChampionWinDp(c)} DP (champion's first win)";
                    if (r.Dp != circuits.WinDp(c) + Circuits.FirstWinBonus || r.Summary != want || r.Champion || !circuits.PrizeDue(p, c)) bad.Add($"{name}: \"{r.Summary}\" (want \"{want}\")");
                }
                Check($"on it, a first win at {string.Join(" and ", inserted)} pays WinDp + {Circuits.FirstWinBonus} \"(first win)\", the prize still due{(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}",
                    bad.Count == 0);
            }
            // A save that holds the gate key and changes nothing else re-saves byte-identical (section 4's byte check).
            {
                var p = Fresh(1);
                p.Unlocks.Add(Circuits.PrizesMigrated);
                p.Seen.Add("champion");
                var path = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".txt");
                circuits.Migrate(p); // first: the layout lines
                p.Save(path, backup: false);
                var bytes = File.ReadAllBytes(path);
                var back = Profile.Load(path)!;
                circuits.Migrate(back);
                back.Save(path, backup: false);
                Check("a save holding prizes:2026-12 gains nothing on load (no champion from its Seen) and re-saves byte-identical",
                    bytes.SequenceEqual(File.ReadAllBytes(path)) && !back.Unlocks.Contains(Circuits.ChampionKey));
            }
            // Circuits.ClearScenes (when Part A keeps the scene ids in code): every id is a story.txt scene whose trigger is a clear:.
            var clearScenes = typeof(Circuits).GetField("ClearScenes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IEnumerable<string>
                              ?? typeof(Circuits).GetProperty("ClearScenes", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IEnumerable<string>;
            if (clearScenes == null) Console.WriteLine("  info Circuits has no ClearScenes list (Migrate reads the story itself)");
            else
            {
                var stale = clearScenes.Where(id => !story.Scenes.Any(s => s.Id == id && (s.Trigger.StartsWith("clear:") || s.Trigger.StartsWith("cupclear:")))).ToList();
                Check($"Circuits.ClearScenes ({clearScenes.Count()} ids) are all story.txt clear: or cupclear: scenes{(stale.Count > 0 ? ": stale " + string.Join(", ", stale) : "")}", stale.Count == 0);
            }

            // ---- 8. AdviceKey ------------------------------------------------------------------------------------------------
            Console.WriteLine("\n 8. The advice keys:");
            string k1 = Profile.MatchKey(3, 1), kt = Circuits.TagKey(2, 0);
            Check($"AdviceKey: \"{circuits.AdviceKey(champ, k1)}\" and \"{circuits.AdviceKey(champ, kt)}\" in a champion lap, \"{circuits.AdviceKey(unmarked, k1)}\" otherwise",
                circuits.AdviceKey(champ, k1) == (Br("advice") ? k1 : "ng:" + k1) && circuits.AdviceKey(champ, kt) == "ng:" + kt
                && circuits.AdviceKey(unmarked, k1) == k1 && circuits.AdviceKey(Fresh(), k1) == k1 && circuits.AdviceKey(cycle0, kt) == kt);

            // ---- 9. The No Limits gate ----------------------------------------------------------------------------------------
            Console.WriteLine("\n 9. The No Limits gate (Headliners[pilot].Beaten):");
            // A character's first match in campaign order (circuits, then Tag Cups) as it plays in a champion lap.
            string FirstDeckOf(Profile p, string id)
            {
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                        if (circuits.All[c].Matches[m].Character.Id == id) return circuits.Opponent(p, c, m).Deck;
                for (int t = 0; t < circuits.TagCups.Count; t++)
                    for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                    {
                        var (l, s) = circuits.TagOpponents(p, t, m);
                        if (l.Character.Id == id) return l.Deck;
                        if (s.Character.Id == id) return s.Deck;
                    }
                return "";
            }
            var gateRowsAt = new List<(int c, int m)>();
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    if (circuits.All[c].Matches[m].NgPlusNoLimitsDeck.Length > 0) gateRowsAt.Add((c, m));
            if (gateRowsAt.Count == 0) Check("the gated rows exist (circuits.txt's \"| nolimits\" suffixes)", false);
            foreach (var (c, m) in gateRowsAt)
            {
                var row = circuits.All[c].Matches[m];
                var who = row.Character;
                var shut = Fresh(1, champion: true);
                var open = Fresh(1, champion: true);
                open.Headliners[row.NgPlusNoLimitsPilot] = new HeadlinerState { Beaten = 1 };
                var early = Fresh(0);
                early.Headliners[row.NgPlusNoLimitsPilot] = new HeadlinerState { Beaten = 1 };
                string shutDeck = circuits.Opponent(shut, c, m).Deck, openDeck = circuits.Opponent(open, c, m).Deck;
                string shutOf = circuits.ChampionDeckOf(shut, who), openOf = circuits.ChampionDeckOf(open, who);
                bool firstLap = ReferenceEquals(circuits.Opponent(early, c, m), row);
                // The Tag Cup seats carrying the same gate.
                var tagSeats = new List<string>();
                for (int t = 0; t < circuits.TagCups.Count; t++)
                    for (int tm = 0; tm < circuits.TagCups[t].Matches.Count; tm++)
                    {
                        var (l, s) = circuits.TagCups[t].Matches[tm];
                        var (ol, os) = circuits.TagOpponents(open, t, tm);
                        var (sl, ss) = circuits.TagOpponents(shut, t, tm);
                        foreach (var (own, o, sh) in new[] { (l, ol, sl), (s, os, ss) })
                            if (own.NgPlusNoLimitsPilot == row.NgPlusNoLimitsPilot && own.NgPlusNoLimitsDeck.Length > 0)
                                tagSeats.Add(o.Deck == own.NgPlusNoLimitsDeck && sh.Deck == own.NgPlusDeck ? "ok" : $"tag{t}.{tm}: {sh.Deck}/{o.Deck}");
                    }
                string wantOpen = Br("gate") ? row.NgPlusDeck : row.NgPlusNoLimitsDeck;
                // As the duel seats it (DuelController.PlaysAs, the studies): by the deck's recipe note ("#recipe branded-despia").
                var nlDeck = LoadDeck(row.NgPlusNoLimitsDeck);
                var playbook = nlDeck == null ? null : Playbooks.ForDeck(Playbooks.RecipeOf(nlDeck));
                Check($"{Label(c, m)} ({who.Name}): {shutDeck} until {row.NgPlusNoLimitsPilot}'s build is beaten at No Limits, then {openDeck}; ChampionDeckOf {shutOf} -> {openOf} "
                      + $"(their first match's); at cycle 0 with the gate met, the first-lap deck ({row.Deck}: {firstLap}); tag seats [{string.Join(", ", tagSeats)}]; "
                      + $"its playbook resolves through its recipe note ({(nlDeck == null ? "no deck" : Playbooks.RecipeOf(nlDeck))}: {playbook?.GetType().Name ?? "none"})",
                    shutDeck == row.NgPlusDeck && openDeck == wantOpen && shutOf == FirstDeckOf(shut, who.Id) && openOf == FirstDeckOf(open, who.Id) && shutOf.Length > 0
                    && (openOf == row.NgPlusNoLimitsDeck) == (FirstDeckOf(open, who.Id) == row.NgPlusNoLimitsDeck) && firstLap && tagSeats.All(s => s == "ok") && playbook != null);
            }
            // A win at the Houston final (or the last gated row) with the gate met leaks nothing next to the same win without it.
            if (gateRowsAt.Count > 0)
            {
                var (c, m) = gateRowsAt.FirstOrDefault(x => circuits.All[x.c].Name.Contains("Houston"), gateRowsAt[^1]);
                var row = circuits.All[c].Matches[m];
                var unlocks = new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), LoadDeck);
                (Profile p, List<Grant> grants, DuelReward r) Win(bool gate)
                {
                    var p = Fresh(1, champion: true);
                    if (gate) p.Headliners[row.NgPlusNoLimitsPilot] = new HeadlinerState { Beaten = 1 };
                    var r = circuits.Record(p, c, m, 0);
                    return (p, unlocks.AfterDuel(p, r, circuits.All[c].Band, null, false, false), r);
                }
                var (gp, gGrants, gr) = Win(true);
                var (np, nGrants, nr) = Win(false);
                string G(List<Grant> gs) => string.Join(";", gs.Select(g => $"{g.Kind}:{g.Character}:{g.Code}"));
                var nlCodes = LoadDeck(row.NgPlusNoLimitsDeck)!.Main.Concat(LoadDeck(row.NgPlusNoLimitsDeck)!.Extra).ToHashSet();
                var ungatedCodes = LoadDeck(row.NgPlusDeck)!.Main.Concat(LoadDeck(row.NgPlusDeck)!.Extra).ToHashSet();
                var leaked = gGrants.Where(g => nlCodes.Contains(g.Code) && !ungatedCodes.Contains(g.Code)).Select(g => g.Code).ToList();
                var nlRecipes = RecipeBook.Unlocked(circuits, gp).Where(r => r.Deck.StartsWith("nl-") || r.Deck == row.NgPlusNoLimitsDeck).Select(r => r.Key).ToList();
                bool sameState = G(gGrants) == G(nGrants) && gp.Seen.SetEquals(np.Seen) && gp.Unlocks.SetEquals(np.Unlocks) && gp.Dp == np.Dp
                                 && gp.Headliners.Count == 1 && gp.Headliners[row.NgPlusNoLimitsPilot].Beaten == 1 && gp.UnlistedPages.Count == 0 && np.UnlistedPages.Count == 0;
                Check($"a {Label(c, m)} win with the gate met ({circuits.Opponent(gp, c, m).Deck}) unlocks no recipe or loaner named {row.NgPlusNoLimitsDeck} ([{string.Join(", ", nlRecipes)}]), "
                      + $"grants no card of it ({gGrants.Count} grants, as without the gate: {G(gGrants) == G(nGrants)}), and leaves Headliners, the Unlisted pages and Seen as the same win without the gate",
                    nlRecipes.Count == 0 && leaked.Count == 0 && sameState);
            }

            // ---- 10. Tag partners ---------------------------------------------------------------------------------------------
            Console.WriteLine("\n10. Tag partners in a champion lap (TagPartners, section 2.7):");
            var brask = roster.First(p => p.Id == "brask");
            var kit = roster.First(p => p.Id == TagPartners.ShopRegularId);
            var yourDecks = new[] { "my-deck", "my-other-deck" };
            Profile Partnered(int cycle, bool champion, int wins)
            {
                var p = Fresh(cycle, champion);
                p.Deck = "my-deck";
                if (wins > 0) p.Wins["brask"] = wins;
                return p;
            }
            var champOne = Partnered(1, true, 1);
            var firstOne = Partnered(0, false, 1);
            string braskChampion = FirstDeckOf(champOne, "brask");
            var champChoices = TagPartners.DeckChoices(brask, circuits, champOne, yourDecks);
            var firstChoices = TagPartners.DeckChoices(brask, circuits, firstOne, yourDecks);
            double champSkill = TagPartners.Playing(brask, champOne).Skill, firstSkill = TagPartners.Playing(brask, firstOne).Skill;
            var wantChamp = Br("partners") ? new List<string> { brask.Decks[0] } : new List<string> { braskChampion };
            Check($"Brask beaten once: a champion lap offers [{string.Join(", ", champChoices)}] (his first match's champion deck, ChampionDeckOf {circuits.ChampionDeckOf(champOne, brask)}) "
                  + $"at skill {champSkill:0.00} (the roster's {brask.Skill:0.00}); cycle 0 [{string.Join(", ", firstChoices)}] at {firstSkill:0.00}",
                champChoices.SequenceEqual(wantChamp) && braskChampion.Length > 0 && circuits.ChampionDeckOf(champOne, brask) == braskChampion
                && Math.Abs(champSkill - Circuits.ChampionSkill) < 1e-9 && brask.Skill == skills["brask"]
                && firstChoices.SequenceEqual(new[] { brask.Decks[0] }) && firstSkill == Personality.FullSkill);
            var keptKey = "recipekept:" + RecipeBook.Key("brask", "gadgets");
            var bondChamp = Partnered(1, true, 3); bondChamp.Unlocks.Add(keptKey);
            var bondFirst = Partnered(0, false, 3); bondFirst.Unlocks.Add(keptKey);
            var bondChampChoices = TagPartners.DeckChoices(brask, circuits, bondChamp, yourDecks);
            var bondFirstChoices = TagPartners.DeckChoices(brask, circuits, bondFirst, yourDecks);
            Check($"at bond 3 with recipekept:brask|gadgets and no win this cycle, gadgets is a choice in both laps ([{string.Join(", ", bondChampChoices)}] / [{string.Join(", ", bondFirstChoices)}])",
                bondChampChoices.Contains("gadgets") && bondFirstChoices.Contains("gadgets") && bondChampChoices.FirstOrDefault() == braskChampion);
            var picked = Partnered(1, true, 1);
            picked.PartnerDecks["brask"] = brask.Decks[0];
            Check($"a first-lap pick of {brask.Decks[0]} below bond 3 gives way to the champion deck ({TagPartners.DeckFor(brask, circuits, picked, yourDecks)})",
                TagPartners.DeckFor(brask, circuits, picked, yourDecks) == braskChampion);
            var kitDiffs = new List<string>();
            foreach (bool own in new[] { false, true })
            {
                var a = Partnered(1, true, 0);
                var b = Partnered(0, false, 0);
                if (own) { a.Road.Cleared.Add(TagPartners.OwnDeckRank); b.Road.Cleared.Add(TagPartners.OwnDeckRank); }
                a.Wins["kit"] = 4; b.Wins["kit"] = 4;
                string Describe(Profile p)
                {
                    var choices = TagPartners.DeckChoices(kit, circuits, p, yourDecks);
                    var playing = TagPartners.Playing(kit, p);
                    return $"[{string.Join(",", choices)}] {TagPartners.DeckFor(kit, circuits, p, yourDecks)} {playing.Skill:0.00} {playing.Id} | {TagPartners.Bond(kit, p)} | "
                           + string.Join(" / ", choices.Select(d => TagPartners.Greeting(kit, d, d, yourDecks.Contains(d), p)));
                }
                string da = Describe(a), db = Describe(b);
                if (da != db) kitDiffs.Add($"own deck {own}: {da} <> {db}");
            }
            Check($"Kit's DeckChoices, DeckFor, Playing, Greeting and Bond are the same on a champion save and a cycle-0 save, with and without her own deck"
                  + (kitDiffs.Count > 0 ? ": " + string.Join("; ", kitDiffs) : ""), kitDiffs.Count == 0);
            // Section 2.7's picker lines.
            string gift = brask.Signature.Length > 0 ? $"bond {TagPartners.SharpBond}: their {brask.Signature}" : "";
            var bondLines = new List<(int wins, string want)>
            {
                (1, $"beaten 1x · champion's deck · 2 more wins: pick their deck · bond {TagPartners.DeckBond}: one trade{(gift.Length > 0 ? " · " + gift : "")}"),
                (2, $"beaten 2x · champion's deck · 1 more win: pick their deck · bond {TagPartners.DeckBond}: one trade{(gift.Length > 0 ? " · " + gift : "")}"),
                (3, $"beaten 3x · champion's deck · bond: any deck you've beaten them with{(gift.Length > 0 ? " · " + gift : "")}"),
                (5, "beaten 5x · champion's deck · bond: any deck you've beaten them with"),
            };
            var badBonds = bondLines.Where(x => TagPartners.Bond(brask, Partnered(1, true, x.wins)) != x.want)
                .Select(x => $"{x.wins}: \"{TagPartners.Bond(brask, Partnered(1, true, x.wins))}\"").ToList();
            bool firstLapBond = TagPartners.Bond(brask, Partnered(0, false, 1)).StartsWith("beaten 1x · 2 more wins: pick their deck");
            Check($"the champion-lap Bond lines of 2.7 exactly (bond 1: \"{TagPartners.Bond(brask, champOne)}\"); first-lap lines unchanged{(badBonds.Count > 0 ? "; wrong: " + string.Join("; ", badBonds) : "")}",
                badBonds.Count == 0 && firstLapBond);
            // d. A guest-only partner (Ilse: no circuit or Tag Cup match, so no champion deck) plays and reads as in the first lap.
            var ilseP = roster.First(p => p.Id == "ilse");
            bool guestOnly = !circuits.All.SelectMany(c => c.Matches).Any(x => x.Character.Id == "ilse")
                && !circuits.TagCups.SelectMany(t => t.Matches).Any(x => x.lead.Character.Id == "ilse" || x.partner.Character.Id == "ilse");
            var ilseChamp = Fresh(1, champion: true); ilseChamp.Wins["ilse"] = 1;
            var ilseFirst = Fresh(0); ilseFirst.Wins["ilse"] = 1;
            string ilseBond = TagPartners.Bond(ilseP, ilseChamp);
            double ilseSkill = TagPartners.Playing(ilseP, ilseChamp).Skill;
            Check($"a guest-only partner (Ilse, in no match: {guestOnly}) on a champion save gets the first-lap Bond line (\"{ilseBond}\") and the first lap's full strength, skill {ilseSkill:0.00} (the roster's {ilseP.Skill:0.00})",
                guestOnly && ilseBond == TagPartners.Bond(ilseP, ilseFirst) && ilseBond.Contains("champion's deck") == Br("guestpartner") && ilseSkill == TagPartners.Playing(ilseP, ilseFirst).Skill && ilseSkill == Personality.FullSkill
                && TagPartners.DeckChoices(ilseP, circuits, ilseChamp, yourDecks).SequenceEqual(TagPartners.DeckChoices(ilseP, circuits, ilseFirst, yourDecks)));
        }
        finally
        {
            try { Directory.Delete(scratch, true); } catch (IOException) { }
        }

        Console.WriteLine($"\n{(failures == 0 ? $"All {passed} Champion's Circuit checks passed." : $"{failures} of {passed + failures} Champion's Circuit checks failed.")}");
        return failures == 0 ? 0 : 1;
    }

    private static int ExpFor(int level) { int exp = 0; for (int l = 1; l < level; l++) exp += Leveling.ExpToNext(l); return exp; }

    private static Profile SaveLoad(Profile p, string scratch)
    {
        var path = Path.Combine(scratch, Guid.NewGuid().ToString("N") + ".txt");
        p.Save(path, backup: false);
        var back = Profile.Load(path)!;
        File.Delete(path);
        return back;
    }

    private static T Also<T>(this T value, Action<T> act) { act(value); return value; }
}

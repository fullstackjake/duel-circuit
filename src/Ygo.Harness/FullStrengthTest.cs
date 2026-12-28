using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Harness;

/// <summary>
/// Part of `--campaign-test`: every CPU seat plays at full strength (JAK-186, docs/dev/FULL-STRENGTH-SPEC-2026-12-27.md stage 1).
/// (a) every seat the campaign data can fill (circuit matches, Tag Cup seats, guests and their partners, Library cups and the
/// Every Era final, the alley's tables, encores, closers and brackets, the Weekend Cup's and the Locals' entrants, tag partners
/// at every bond, Kit) seats at <see cref="Personality.FullSkill"/>, planning ahead and knowing its deck; (b)
/// <see cref="Personality.AtFullStrength"/> leaves the roster's object untouched; (c) with
/// <see cref="Personality.EnforceFullStrength"/> off (the harness's --profile-skill) a 0.3 profile, an alley table and a bonded
/// partner seat at their old skills, and the flag is put back; (d) a source guard: no file under unity/Assets/Scripts or
/// src/Ygo.Engine (outside the app checks and Qa) builds a <see cref="SmartDuelist"/> or <see cref="TurnPlanner"/> on a
/// personality that didn't come through AtFullStrength (<see cref="Allowed"/> aside); (e) the bond line no longer promises
/// sharper play. (b) and (c) run on personalities made here (a parsed 0.3 profile, a made-up partner at 0.5), so they hold
/// when every profile says 1.0.
/// What this does not test: the app's wiring. (a) seats each personality through AtFullStrength() itself, as
/// DuelController.Character does; it would still pass if Character seated the raw profile. The wiring is covered by the
/// source guard (d) and by -championscheck's row 1b (the live seat of a real duel, with -championsmutant rawseat failing it).
/// </summary>
public static class FullStrengthTest
{
    /// <summary>`--full-strength-test`: these checks alone (they also run in --campaign-test). Exit 0 when all pass.</summary>
    public static int RunAlone(ICardDataProvider cards, string root)
    {
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities"));
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var library = Library.Load(Path.Combine(root, "campaign", Library.CupsFile), roster, circuits);
        var guests = GuestList.Load(Path.Combine(root, "campaign", "guests.txt"), roster, library);
        var starter = Deck.LoadYdk(Path.Combine(root, "decks", "classic.ydk"));
        int failures = Run(cards, root, printings, roster, circuits, library, guests, starter);
        Console.WriteLine($"\n{(failures == 0 ? "All full-strength checks passed." : $"{failures} full-strength checks failed.")}");
        return failures == 0 ? 0 : 1;
    }

    public static int Run(ICardDataProvider cards, string root, PrintingIndex printings, List<Personality> roster, Circuits circuits, Library library,
        GuestList guests, Deck starter)
    {
        int failures = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (!ok) failures++;
        }
        Console.WriteLine("\nFull strength everywhere (JAK-186): every CPU seat at skill 1.0");
        bool enforced = Personality.EnforceFullStrength;
        Personality.EnforceFullStrength = true; // the game's rule, whatever --profile-skill asked for
        try
        {
            var skills = roster.ToDictionary(p => p.Id, p => p.Skill);
            var below = roster.Where(p => p.Skill < Personality.FullSkill).ToList();
            // Personalities this test makes itself, so (a)-(c) keep meaning something once every profile says 1.0 (stage 3):
            // a 0.3 profile parsed from text (Ryo's old knobs and skill), and a partner below the old sharp level.
            var low = Personality.Parse("name: Test Low\nskill: 0.3\naggression: 0.9\ncaution: 0.1\npatience: 0.2\nspending: 0.8\ndecks: classic, warriors\n",
                "jak186-test-low");
            var lowPartner = Personality.Parse("name: Test Partner\nskill: 0.5\ndecks: warriors\n", "jak186-test-partner");
            var made = new[] { low, lowPartner };

            // ---- (a) every seat the data can fill ----------------------------------------------------------------------------
            var seats = new List<(string where, Personality seated)>();
            // The app seats every CPU through DuelController's Character, which seats style.AtFullStrength(); these are the
            // personalities each mode hands it.
            void Seat(string where, Personality p) => seats.Add((where, p.AtFullStrength()));
            var fresh = Profile.New(starter, cards, printings);
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    Seat($"circuit {c}.{m} {circuits.All[c].Matches[m].Character.Id}", circuits.Opponent(fresh, c, m).Character);
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                {
                    var (lead, second) = circuits.TagOpponents(fresh, t, m);
                    Seat($"tag {t}.{m} lead {lead.Character.Id}", lead.Character);
                    Seat($"tag {t}.{m} partner {second.Character.Id}", second.Character);
                }
            foreach (var g in guests.All)
            {
                Seat($"guest {g.Character.Id}", g.Character);
                if (g.HasTag) Seat($"guest {g.Character.Id}'s partner {g.Partner.Id}", g.Partner);
            }
            // The Library's cups (their seats are the Weekend Cup's and the Locals' entrants too, with the circuits': WeekendCup's pool).
            for (int c = 0; c < library.Cups.Count; c++)
                for (int m = 0; m < library.Cups[c].Matches.Count; m++)
                    Seat($"library {c}.{m} {library.Cups[c].Matches[m].Character.Id}", library.Cups[c].Matches[m].Character);
            for (int r = 0; r < library.Rounds.Count; r++) Seat($"every era {r} {library.Rounds[r].Match.Character.Id}", library.Rounds[r].Match.Character);
            for (int c = 0; c < library.Cups.Count; c++)
                foreach (var e in Brackets.LocalsField(library, c, new Dictionary<string, double>()))
                    if (roster.FirstOrDefault(p => p.Id == e.Character) is Personality local) Seat($"locals {c} {local.Id}", local);
            // Tag partners, as TagPartners.Playing seats them (no AtFullStrength on top: Playing itself must give full strength).
            foreach (var p in roster.Concat(made)) // the made-up ones too: a partner below 1.0 whatever the profiles say
                foreach (int wins in new[] { 0, 1, TagPartners.DeckBond, TagPartners.SharpBond })
                {
                    var save = Profile.New(starter, cards, printings);
                    if (wins > 0) save.Wins[p.Id] = wins;
                    seats.Add(($"partner {p.Id} at {wins} wins", TagPartners.Playing(p, save)));
                }
            // The alley: each table's regulars over a few nights, its closer and encores, the authored seats; each bracket's field.
            int alleySeats = 0;
            // The alley's own record of a seat (AlleyOpponent.Skill, shown on its screens and read by PersonalityOf) says 1.0 too.
            var alleyRecords = new List<string>();
            void AlleyRecord(string where, AlleyOpponent o) { if (o.Skill != Personality.FullSkill) alleyRecords.Add($"{where} records {o.Skill:0.00}"); }
            try
            {
                var a = AlleyTest.Load(cards, root, printings, roster, library);
                for (int ti = 0; ti < a.Data.Tables.Count; ti++)
                {
                    var t = a.Data.Tables[ti];
                    var save = AlleyTest.Opened(starter, cards, printings, library, 17u + (uint)ti);
                    foreach (var other in a.Data.Tables.Where(x => x != t)) save.AlleyTables[other.Id] = new AlleyTableState { Cleared = true };
                    void Alley(string what, AlleyOpponent o)
                    {
                        // BackAlley.PersonalityOf must give full strength itself (no AtFullStrength on top).
                        seats.Add(($"alley {t.Id} {what} {o.Handle} ({o.Kind})", BackAlley.PersonalityOf(o, a.Ctx)));
                        AlleyRecord($"alley {t.Id} {what} {o.Handle}", o);
                        alleySeats++;
                    }
                    for (int night = 0; night < 3; night++)
                    {
                        save.AlleyTables[t.Id] = new AlleyTableState { Night = night };
                        foreach (var o in BackAlley.Lineup(save, a.Data, ti, a.Ctx)) Alley($"night {night} seat {o.Seat}", o);
                    }
                    foreach (var h in t.Headliners.Select(a.Data.FindHeadliner).OfType<Headliner>().Where(h => h.Ready)) save.Headliners[h.Id] = new HeadlinerState { Beaten = 1 };
                    save.AlleyTables[t.Id] = new AlleyTableState { Night = 20 };
                    foreach (var o in BackAlley.Lineup(save, a.Data, ti, a.Ctx)) Alley("closer night", o);
                    foreach (var h in t.Headliners.Select(a.Data.FindHeadliner).OfType<Headliner>().Where(h => h.Ready))
                        if (BackAlley.Encore(save, a.Data, ti, h.Id, a.Ctx) is AlleyOpponent enc) Alley("encore", enc);
                }
                var bracketSave = AlleyTest.Opened(starter, cards, printings, library, 91u);
                foreach (var t in a.Data.Tables) bracketSave.AlleyTables[t.Id] = new AlleyTableState { Cleared = true };
                foreach (var spec in a.Data.Brackets)
                {
                    var b = Brackets.TryCreateAlley(a.Data, spec.Kind, bracketSave, a.Ctx, 4242u);
                    if (b == null) continue;
                    bracketSave.Bracket = b;
                    for (int slot = 0; slot < b.Size; slot++)
                    {
                        if (BackAlley.BracketOpponent(bracketSave, slot, a.Ctx) is AlleyOpponent o)
                        {
                            seats.Add(($"bracket {spec.Kind} slot {slot} {o.Handle}", BackAlley.PersonalityOf(o, a.Ctx)));
                            AlleyRecord($"bracket {spec.Kind} slot {slot} {o.Handle}", o);
                            alleySeats++;
                        }
                        else if (b.Slots[slot] is BracketEntrant e && !e.You && roster.FirstOrDefault(p => p.Id == e.Character) is Personality cast)
                            Seat($"bracket {spec.Kind} slot {slot} {cast.Id}", cast);
                    }
                    bracketSave.Bracket = null;
                }
            }
            catch (Exception ex) { Check($"the alley's seats could be drawn ({ex.GetType().Name}: {ex.Message})", false); }
            // The modes that set skill themselves: the Ladder, the Road, the Capsule, a champion lap.
            var champ = Profile.New(starter, cards, printings);
            champ.Cycle = 1;
            champ.Unlocks.Add(Circuits.ChampionKey);
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    seats.Add(($"champion lap {c}.{m}", circuits.Opponent(champ, c, m).Character));
            foreach (var p in below.Take(3).Concat(made))
            {
                seats.Add(($"ladder holder {p.Id}", Ladder.Opponent(new LadderSeat { Character = p })));
                seats.Add(($"capsule seat {p.Id}", CapsulePlay.Opponent(p, p.Id)));
            }
            var wrong = seats.Where(s => s.seated.Skill != Personality.FullSkill || !s.seated.PlansAhead || !s.seated.KnowsDeck)
                .Select(s => $"{s.where} at {s.seated.Skill:0.00}").Concat(alleyRecords).ToList();
            Check($"(a) all {seats.Count} seats the data can fill ({alleySeats} of them the alley's) play at skill {Personality.FullSkill:0.0}, plan ahead and know their deck "
                  + $"({below.Count} of {roster.Count} profiles say less, and 2 made-up ones as partners, Ladder holders and Capsule seats){(wrong.Count > 0 ? ": wrong " + string.Join("; ", wrong.Take(8)) + (wrong.Count > 8 ? $" (+{wrong.Count - 8})" : "") : "")}",
                wrong.Count == 0 && seats.Count > 300 && alleySeats > 0);

            // ---- (b) the roster is untouched ---------------------------------------------------------------------------------
            var ryo = low; // made here (above), not the roster's: Ryo's profile may say 1.0 (stage 3)
            var ryoSeat = ryo.AtFullStrength();
            var full = roster.FirstOrDefault(p => p.Skill == Personality.FullSkill) ?? Personality.Balanced;
            bool untouched = roster.All(p => p.Skill == skills[p.Id]) && ryo.Skill < Personality.FullSkill && !ReferenceEquals(ryoSeat, ryo)
                && ryoSeat.Id == ryo.Id && ryoSeat.Name == ryo.Name && ryoSeat.Aggression == ryo.Aggression && ryoSeat.Caution == ryo.Caution
                && ryoSeat.Patience == ryo.Patience && ryoSeat.Spending == ryo.Spending && ReferenceEquals(ryoSeat.Decks, ryo.Decks)
                && ReferenceEquals(full.AtFullStrength(), full);
            Check($"(b) AtFullStrength leaves the roster as loaded ({ryo.Name} still {ryo.Skill:0.00}, seated as a copy at {ryoSeat.Skill:0.00} with the same knobs and decks; "
                  + $"{full.Name}, already at {full.Skill:0.00}, seats as itself)", untouched);

            // ---- (c) --profile-skill is real ---------------------------------------------------------------------------------
            Personality.EnforceFullStrength = false;
            var old = ryo.AtFullStrength();
            var bonded = Profile.New(starter, cards, printings);
            var partner = lowPartner; // made here: no roster partner need be below the sharp level
            if (partner != null) bonded.Wins[partner.Id] = TagPartners.SharpBond;
            var oldPartner = partner != null ? TagPartners.Playing(partner, bonded).Skill : -1;
            double oldTable = -1;
            try
            {
                var a = AlleyTest.Load(cards, root, printings, roster, library);
                int dumpster = a.Data.Tables.ToList().FindIndex(t => t.Seats.Count == 0 && t.Ready);
                if (dumpster >= 0)
                {
                    var save = AlleyTest.Opened(starter, cards, printings, library, 23u);
                    save.AlleyTables[a.Data.Tables[dumpster].Id] = new AlleyTableState { Night = 0 };
                    var o = BackAlley.Lineup(save, a.Data, dumpster, a.Ctx).FirstOrDefault(x => x.Kind == "regular" && x.Seat < BackAlley.Matches);
                    if (o != null) { o.Skill = 0; oldTable = BackAlley.PersonalityOf(o, a.Ctx).Skill; }
                }
            }
            catch (Exception) { }
            Personality.EnforceFullStrength = true;
            bool restored = ryo.AtFullStrength().Skill == Personality.FullSkill;
            Check($"(c) with EnforceFullStrength off (--profile-skill) {ryo.Name} seats at {old.Skill:0.00} (as itself: {ReferenceEquals(old, ryo)}), "
                  + $"{partner?.Name ?? "(no partner below the sharp level)"} at bond {TagPartners.SharpBond} at {oldPartner:0.00}, a first-table regular at {oldTable:0.00}; back on: {restored}",
                ReferenceEquals(old, ryo) && old.Skill == ryo.Skill && ryo.Skill < Personality.FullSkill && partner != null && oldPartner == TagPartners.SharpSkill
                && oldTable > 0 && oldTable < Personality.FullSkill && restored);

            // ---- (d) the source guard ----------------------------------------------------------------------------------------
            var unseated = new List<string>();
            int sites = 0, files = 0;
            var perFile = new Dictionary<string, int>();
            var guarded = new[] { Path.Combine(root, "unity", "Assets", "Scripts"), Path.Combine(root, "src", "Ygo.Engine") };
            foreach (var folder in guarded.Where(Directory.Exists))
                foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                {
                    if (IsCheckOrQa(Path.GetFileName(file))) continue;
                    files++;
                    var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                    int before = sites;
                    foreach (var problem in Unseated(File.ReadAllText(file), rel, ref sites)) unseated.Add(problem);
                    perFile[rel] = sites - before;
                }
            // The scan must see the seats it knows (a literal it misreads would blank the rest of a file and hide them).
            var known = new Dictionary<string, int> { ["unity/Assets/Scripts/DuelController.cs"] = 5, ["src/Ygo.Engine/DeckBuilding/DeckTester.cs"] = 2,
                ["src/Ygo.Engine/Replays/ReplayMoments.cs"] = 3, ["src/Ygo.Engine/AI/TurnPlanner.cs"] = 2 };
            var unseen = known.Where(k => perFile.GetValueOrDefault(k.Key) < k.Value).Select(k => $"{k.Key} shows {perFile.GetValueOrDefault(k.Key)} of {k.Value} sites").ToList();
            unseated.AddRange(unseen);
            Check($"(d) the source guard: {sites} SmartDuelist and TurnPlanner sites in {files} files under unity/Assets/Scripts and src/Ygo.Engine (the app checks "
                  + $"and Qa aside) seat a personality that is X.AtFullStrength() or a local only ever assigned one in its method, or none (Balanced, skill "
                  + $"{Personality.Balanced.Skill:0.0}), {Allowed.Length} allowed by name{(unseated.Count > 0 ? ": not " + string.Join("; ", unseated) : "")}",
                guarded.All(Directory.Exists) && sites >= 8 && unseated.Count == 0 && Personality.Balanced.Skill == Personality.FullSkill);

            // ---- (e) the bond's words --------------------------------------------------------------------------------------------
            var brask = roster.FirstOrDefault(p => p.Id == "brask");
            var bondLines = new List<string>();
            if (brask != null)
                foreach (int wins in new[] { 1, 2, 3, 4, 5, 9 })
                {
                    var save = Profile.New(starter, cards, printings);
                    save.Wins[brask.Id] = wins;
                    bondLines.Add(TagPartners.Bond(brask, save));
                }
            Check($"(e) the partner bond's words promise no sharper play ({string.Join(" | ", bondLines.Skip(2).Take(3))})",
                bondLines.Count == 6 && bondLines.All(l => !l.Contains("sharp", StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            Personality.EnforceFullStrength = enforced;
        }
        return failures;
    }

    /// <summary>An app check or the QA play's file (DuelController.*Check*.cs, ArtCheck.cs, DuelController.Qa.cs): left out of the guard.</summary>
    private static bool IsCheckOrQa(string name) =>
        Regex.IsMatch(name, @"Check(\.[A-Za-z0-9]+)?\.cs$") || name.Contains(".Qa.") || name.EndsWith("Qa.cs", StringComparison.Ordinal);

    /// <summary>
    /// The guard's allow-list, by file and exact text: a personality argument (`arg`) or a local's assignment (`assign`, the
    /// text from the name to the ';') that need not end in AtFullStrength. Each says why.
    /// </summary>
    internal static readonly (string file, string kind, string text, string why)[] Allowed =
    {
        ("unity/Assets/Scripts/DuelController.cs", "assign", "seated = DebugRawSeat ? style : style.AtFullStrength()",
            "-championsmutant rawseat only (row 1b must fail): DebugRawSeat is set by no other path"),
        ("src/Ygo.Engine/Replays/ReplayMoments.cs", "assign", "expert = new Personality { Id = owner.Id, Name = owner.Name, Skill = 1.0,",
            "the Replay Lesson's stand-in for you (not a CPU seat), built at skill 1.0"),
        ("src/Ygo.Engine/AI/TurnPlanner.cs", "arg", "_style", "the planner's rollout of its own seat: _style is the TurnPlanner's argument, guarded where it is built"),
        ("src/Ygo.Engine/AI/TurnPlanner.Combo.cs", "arg", "_style", "the same, in the combo search"),
    };

    /// <summary>
    /// Each `new SmartDuelist(` / `new TurnPlanner(` in <paramref name="text"/> (comments and strings blanked first) whose
    /// personality (SmartDuelist: the `personality:` argument or the fifth; TurnPlanner: the third) is not absent, null,
    /// `Personality.Balanced`, a seated expression (`receiver.AtFullStrength()`, the receiver one plain member/call chain or one
    /// parenthesised expression: never a ternary or `??` that only seats one side), or a local whose every assignment in the
    /// method (or local function or lambda) around the site is a seated expression; <see cref="Allowed"/> aside:
    /// "file:line: the call".
    /// </summary>
    internal static IEnumerable<string> Unseated(string raw, string file, ref int sites)
    {
        var found = new List<string>();
        var text = Blank(raw);
        bool AllowedAs(string kind, string what) => Allowed.Any(a => a.file == file && a.kind == kind
            && (kind == "arg" ? what == a.text : Squash(what).StartsWith(Squash(a.text), StringComparison.Ordinal)));
        foreach (var (kind, position) in new[] { ("SmartDuelist", 4), ("TurnPlanner", 2) })
        {
            int at = 0;
            string open = $"new {kind}(";
            while ((at = text.IndexOf(open, at, StringComparison.Ordinal)) >= 0)
            {
                int site = at, start = at + open.Length;
                var args = Arguments(text, start);
                int line = text.Take(site).Count(ch => ch == '\n') + 1;
                at = start;
                sites++;
                string? style = kind == "SmartDuelist"
                    ? args.FirstOrDefault(a => a.StartsWith("personality:"))?.Substring("personality:".Length).Trim()
                      ?? (args.Count > position && !args[position].Contains(':') ? args[position] : null)
                    : args.Count > position ? args[position] : null;
                if (style == null || style == "null" || style == "Personality.Balanced" || IsSeated(style) || AllowedAs("arg", style)) continue;
                if (!Regex.IsMatch(style, @"^[A-Za-z_][A-Za-z0-9_]*$")) { found.Add($"{file}:{line}: {kind} on {Squash(style)}"); continue; }
                // A local: every assignment to it in the method around the site must seat it (and there must be one).
                var (from, to) = EnclosingMethod(text, site);
                var body = text.Substring(from, to - from);
                var assigns = Regex.Matches(body, $@"(?<![\w.]){Regex.Escape(style)}\s*=(?![=>])([^;]*);").Cast<Match>().ToList();
                var bad = assigns.Where(m => !IsSeated(m.Groups[1].Value.Trim()) && !AllowedAs("assign", m.Value)).ToList();
                if (assigns.Count == 0) found.Add($"{file}:{line}: {kind} on {style} (never assigned in its method: a parameter or a field)");
                foreach (var m in bad)
                    found.Add($"{file}:{line}: {kind} on {style}, assigned \"{Squash(m.Value)}\" at line {text.Take(from + m.Index).Count(ch => ch == '\n') + 1}");
            }
        }
        return found.Distinct();
    }

    /// <summary>`receiver.AtFullStrength()` where the receiver is one member/call chain (`a.b`, `F()`, `a?.b`) or one parenthesised expression.</summary>
    private static bool IsSeated(string expression)
    {
        const string tail = ".AtFullStrength()";
        var e = expression.Trim();
        if (!e.EndsWith(tail, StringComparison.Ordinal)) return false;
        var receiver = e.Substring(0, e.Length - tail.Length).Trim();
        if (receiver.StartsWith("(") && Arguments(receiver, 1) is { Count: 1 } && ClosesAtEnd(receiver)) return true;
        return Regex.IsMatch(receiver, @"^[A-Za-z_][A-Za-z0-9_]*(\(\))?(\??\.[A-Za-z_][A-Za-z0-9_]*(\(\))?)*$");
    }

    /// <summary>Whether the '(' at 0 closes at the string's last character.</summary>
    private static bool ClosesAtEnd(string s)
    {
        int depth = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')' && --depth == 0) return i == s.Length - 1;
        }
        return false;
    }

    /// <summary>
    /// The body (from its '{' to its '}') of the innermost method, local function or lambda around <paramref name="at"/>: the
    /// innermost enclosing block whose header ends in ')' (not if/for/foreach/while/switch/using/lock/catch/fixed) or in '=>'.
    /// The whole text when there is none.
    /// </summary>
    private static (int from, int to) EnclosingMethod(string text, int at)
    {
        int depth = 0;
        for (int i = at - 1; i >= 0; i--)
        {
            if (text[i] == '}') depth++;
            else if (text[i] == '{')
            {
                if (depth > 0) { depth--; continue; }
                int h = i - 1;
                while (h >= 0 && text[h] != ';' && text[h] != '{' && text[h] != '}') h--;
                var header = text.Substring(h + 1, i - h - 1).Trim();
                var first = Regex.Match(header, @"^[A-Za-z_]+").Value;
                bool block = new[] { "if", "else", "for", "foreach", "while", "switch", "using", "lock", "catch", "fixed", "do", "try", "finally" }.Contains(first);
                if ((!block && header.EndsWith(")")) || header.EndsWith("=>")) return (i, Close(text, i));
            }
        }
        return (0, text.Length);
    }

    private static int Close(string text, int open)
    {
        int depth = 0;
        for (int i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return i + 1;
        }
        return text.Length;
    }

    private static string Squash(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    /// <summary>
    /// The index of the '"' that ends the string literal starting at <paramref name="quote"/> (its @ and $ prefixes are read
    /// before it). An interpolated string's holes are code: their own strings, chars and braces are skipped as such.
    /// </summary>
    private static int EndOfString(string text, int quote)
    {
        int p = quote - 1; bool verbatim = false, interpolated = false;
        while (p >= 0 && (text[p] == '@' || text[p] == '$')) { verbatim |= text[p] == '@'; interpolated |= text[p] == '$'; p--; }
        int e = quote + 1;
        while (e < text.Length)
        {
            char c = text[e];
            if (!verbatim && c == '\\') { e += 2; continue; }
            if (c == '"') { if (verbatim && e + 1 < text.Length && text[e + 1] == '"') { e += 2; continue; } return e; }
            if (interpolated && c == '{')
            {
                if (e + 1 < text.Length && text[e + 1] == '{') { e += 2; continue; }
                int depth = 1; e++;
                while (e < text.Length && depth > 0)
                {
                    char h = text[e];
                    if (h == '"') { e = EndOfString(text, e) + 1; continue; }
                    if (h == '\'') { e++; while (e < text.Length && text[e] != '\'') e += text[e] == '\\' ? 2 : 1; e++; continue; }
                    if (h == '{') depth++;
                    else if (h == '}') depth--;
                    e++;
                }
                continue;
            }
            e++;
        }
        return text.Length - 1;
    }

    /// <summary>The text with comments, strings and char literals blanked (same length, line breaks kept), so braces and names in them don't count.</summary>
    private static string Blank(string text)
    {
        var b = text.ToCharArray();
        void Clear(int from, int to) { for (int k = from; k < to && k < b.Length; k++) if (b[k] != '\n') b[k] = ' '; }
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '/' && i + 1 < text.Length && text[i + 1] == '/') { int e = text.IndexOf('\n', i); e = e < 0 ? text.Length : e; Clear(i, e); i = e; }
            else if (ch == '/' && i + 1 < text.Length && text[i + 1] == '*') { int e = text.IndexOf("*/", i + 2, StringComparison.Ordinal); e = e < 0 ? text.Length : e + 2; Clear(i, e); i = e - 1; }
            else if (ch == '\'')
            {
                int e = i + 1;
                while (e < text.Length && text[e] != '\'') e += text[e] == '\\' ? 2 : 1;
                Clear(i, e + 1); i = e;
            }
            else if (ch == '"') { int e = EndOfString(text, i); Clear(i, e + 1); i = e; }
        }
        return new string(b);
    }

    /// <summary>The top-level arguments of a call whose '(' ends just before <paramref name="start"/>, trimmed.</summary>
    private static List<string> Arguments(string text, int start)
    {
        var args = new List<string>();
        int depth = 0, from = start;
        for (int i = start; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch == '"') { i = SkipString(text, i); continue; }
            if (ch is '(' or '{' or '[') depth++;
            else if (ch is ')' or '}' or ']')
            {
                if (depth == 0) { args.Add(text.Substring(from, i - from).Trim()); break; }
                depth--;
            }
            else if (ch == ',' && depth == 0) { args.Add(text.Substring(from, i - from).Trim()); from = i + 1; }
        }
        // Blanked strings leave empty arguments: kept, so positions hold ("()" alone is no argument).
        return args.Count == 1 && args[0].Length == 0 ? new List<string>() : args;
    }

    private static int SkipString(string text, int quote)
    {
        for (int i = quote + 1; i < text.Length; i++)
        {
            if (text[i] == '\\') { i++; continue; }
            if (text[i] == '"') return i;
        }
        return text.Length;
    }
}

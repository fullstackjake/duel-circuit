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
/// partner seat at their old skills, and the flag is put back; (d) a source guard: no file under unity/Assets/Scripts (outside
/// the app checks and Qa) builds a <see cref="SmartDuelist"/> or <see cref="TurnPlanner"/> on a personality that didn't come
/// through AtFullStrength; (e) the bond line no longer promises sharper play.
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
            foreach (var p in roster)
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
            foreach (var p in below.Take(3))
            {
                seats.Add(($"ladder holder {p.Id}", Ladder.Opponent(new LadderSeat { Character = p })));
                seats.Add(($"capsule seat {p.Id}", CapsulePlay.Opponent(p, p.Id)));
            }
            var wrong = seats.Where(s => s.seated.Skill != Personality.FullSkill || !s.seated.PlansAhead || !s.seated.KnowsDeck)
                .Select(s => $"{s.where} at {s.seated.Skill:0.00}").Concat(alleyRecords).ToList();
            Check($"(a) all {seats.Count} seats the data can fill ({alleySeats} of them the alley's) play at skill {Personality.FullSkill:0.0}, plan ahead and know their deck "
                  + $"({below.Count} of {roster.Count} profiles say less){(wrong.Count > 0 ? ": wrong " + string.Join("; ", wrong.Take(8)) + (wrong.Count > 8 ? $" (+{wrong.Count - 8})" : "") : "")}",
                wrong.Count == 0 && seats.Count > 300 && alleySeats > 0 && below.Count > 0);

            // ---- (b) the roster is untouched ---------------------------------------------------------------------------------
            var ryo = roster.FirstOrDefault(p => p.Id == "rookie-ryo") ?? new Personality { Id = "rookie-ryo", Name = "Ryo", Skill = 0.3 };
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
            var partner = below.FirstOrDefault(p => !TagPartners.IsShopRegular(p) && p.Skill < TagPartners.SharpSkill);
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
            var scripts = Path.Combine(root, "unity", "Assets", "Scripts");
            var unseated = new List<string>();
            int sites = 0;
            if (Directory.Exists(scripts))
                foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                {
                    if (IsCheckOrQa(Path.GetFileName(file))) continue;
                    foreach (var problem in Unseated(File.ReadAllText(file), Path.GetRelativePath(root, file), ref sites)) unseated.Add(problem);
                }
            Check($"(d) the source guard: {sites} SmartDuelist and TurnPlanner sites under unity/Assets/Scripts (the app checks and Qa aside) seat a personality "
                  + $"through AtFullStrength or none (Balanced, skill {Personality.Balanced.Skill:0.0}){(unseated.Count > 0 ? ": not " + string.Join("; ", unseated) : "")}",
                Directory.Exists(scripts) && sites >= 3 && unseated.Count == 0 && Personality.Balanced.Skill == Personality.FullSkill);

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
    /// Each `new SmartDuelist(` / `new TurnPlanner(` in <paramref name="text"/> whose personality (SmartDuelist: the `personality:`
    /// argument or the fifth; TurnPlanner: the third) isn't null, isn't absent, isn't `x.AtFullStrength()` and isn't a variable
    /// assigned from an expression ending in `.AtFullStrength()` in the same file: "file:line: the call".
    /// </summary>
    internal static IEnumerable<string> Unseated(string text, string file, ref int sites)
    {
        var found = new List<string>();
        foreach (var (kind, position) in new[] { ("SmartDuelist", 4), ("TurnPlanner", 2) })
        {
            int at = 0;
            string open = $"new {kind}(";
            while ((at = text.IndexOf(open, at, StringComparison.Ordinal)) >= 0)
            {
                int start = at + open.Length;
                var args = Arguments(text, start);
                int line = text.Take(at).Count(ch => ch == '\n') + 1;
                at = start;
                // Not a call site: a comment or a doc mention (the line starts with //).
                var lineStart = text.LastIndexOf('\n', Math.Max(0, at - 1)) + 1;
                if (text.Substring(lineStart, at - lineStart).TrimStart().StartsWith("//")) continue;
                sites++;
                string? style = kind == "SmartDuelist"
                    ? args.FirstOrDefault(a => a.StartsWith("personality:"))?.Substring("personality:".Length).Trim()
                      ?? (args.Count > position && !args[position].Contains(':') ? args[position] : null)
                    : args.Count > position ? args[position] : null;
                if (style == null || style == "null" || style.EndsWith(".AtFullStrength()", StringComparison.Ordinal)) continue;
                bool seated = Regex.IsMatch(style, @"^[A-Za-z_][A-Za-z0-9_]*$")
                    && Regex.IsMatch(text, $@"\b{style}\s*=[^;=][^;]*\.AtFullStrength\(\)\s*;");
                if (!seated) found.Add($"{file}:{line}: {kind} on {style}");
            }
        }
        return found;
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
        return args.Where(a => a.Length > 0).ToList();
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

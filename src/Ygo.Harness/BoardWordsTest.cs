using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Data;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;
using Ygo.Engine.Replays;

namespace Ygo.Harness;

/// <summary>
/// `--board-words-test [--mutant oldlog|zonenumbers|six|leak] [--replays folder] [--verbose]`: the duel board's words of
/// JAK-94 stage 1 (docs/dev/BOARD-STAGE1-SPEC-2026-12-17.md items 3 and 6). W1 the attack lines on staged duels (real core),
/// W2 no face-down card of a hidden seat named, W3 zone words with no numbers, W4 the owner tags, W5 recorded replays play
/// to the same end (prompt answers are indexes, not labels). A mutant turns one rule off to show its row fails: oldlog W1,
/// zonenumbers W3, six W4, leak W2. `--replays folder` adds every `.replay` in it to W5 (read only).
/// </summary>
public static class BoardWordsTest
{
    private const uint DarkMagician = 46986414, CyberDragon = 70095154, ManEaterBug = 54652250, Hamon = 50251045, Stone = 13039848;
    /// <summary>DUEL_ATTACK_FIRST_TURN (ocgapi_constants.h): the first player may attack on turn 1.</summary>
    private const ulong AttackFirstTurn = 0x02;

    private static bool _verbose;

    public static int Run(string root, string[] args)
    {
        string mutant = ArgAfter(args, "--mutant") ?? "";
        _verbose = args.Contains("--verbose");
        var mustFail = mutant switch { "oldlog" => "W1", "leak" => "W2", "zonenumbers" => "W3", "six" => "W4", "" => "", _ => "?" };
        if (mustFail == "?")
        {
            Console.Error.WriteLine($"unknown mutant '{mutant}' (oldlog, zonenumbers, six, leak)");
            return 2;
        }
        Console.WriteLine($"ocgcore version {Duel.CoreVersion}");
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts"));
        if (mustFail.Length > 0) Console.WriteLine($"board words: mutant {mutant}: row {mustFail} must fail");

        DuelNarrator.DebugOldAttackLines = mutant == "oldlog";
        DuelNarrator.DebugNoViewerGuard = mutant == "leak";
        DuelText.DebugZoneNumbers = mutant == "zonenumbers";
        OwnerTags.DebugSixLetters = mutant == "six";
        var failed = new List<string>();
        try
        {
            void Row(string id, string what, (bool ok, string detail) result)
            {
                Console.WriteLine($"board words: {(result.ok ? "ok  " : "FAIL")} {id} {what}{(result.detail.Length > 0 ? ": " + result.detail : "")}");
                if (!result.ok) failed.Add(id);
            }
            Row("W1", "attack lines name cards (six templates on staged duels, the 90-character rule)", AttackLines(cards, scripts));
            Row("W2", "no face-down card of another seat is named; watching, none at all", NoLeak(cards, scripts));
            Row("W3", "zone words: leftmost..rightmost as the viewer sees them, no zone numbers, positions only where needed", ZoneWords(cards, scripts));
            Row("W4", "owner tags: first names up to 8 letters, no title, all distinct", Tags(root));
            Row("W5", "recorded replays play to the same winner and turn count; words never change a response", Replays(cards, scripts, ArgAfter(args, "--replays")));
        }
        finally
        {
            DuelNarrator.DebugOldAttackLines = false;
            DuelNarrator.DebugNoViewerGuard = false;
            DuelText.DebugZoneNumbers = false;
            OwnerTags.DebugSixLetters = false;
        }
        if (mustFail.Length > 0)
        {
            bool shown = failed.Contains(mustFail);
            Console.WriteLine($"board words: mutant {mutant}: row {mustFail} {(shown ? "failed, as it must" : "PASSED: the row does not catch this mutant")}");
            return shown ? 1 : 3;
        }
        Console.WriteLine(failed.Count == 0 ? "board words test: all passed" : $"board words test: {failed.Count} failed ({string.Join(", ", failed)})");
        return failed.Count == 0 ? 0 : 1;
    }

    private static string? ArgAfter(string[] args, string flag) => Array.IndexOf(args, flag) is var at and >= 0 && at + 1 < args.Length ? args[at + 1] : null;

    // ---------------------------------------------------------------- W1, W2: attack lines on staged duels

    /// <summary>One staged attack on turn 1: the attacker's monster in its Monster Zone 2 attacks the defender's in zone 1 (or directly).</summary>
    private sealed record Stage(int AttackerSeat, uint Attacker, uint Target, bool TargetFaceDown, string Name0, string Name1, int Viewer,
        bool AnyCodeAt = true, bool AttackerUnknown = false, int HiddenPlayer = -1);

    private sealed class Staged
    {
        public string Line = "";
        /// <summary>Seats <see cref="DuelNarrator.AnyCodeAt"/> was asked about.</summary>
        public List<int> Asked = new();
        /// <summary>At the attack message: the target's public code and facing as the core reports them then (for the report).</summary>
        public string AtAttack = "";
    }

    private static Staged Play(ICardDataProvider cards, IScriptProvider scripts, Stage s)
    {
        var filler = new Deck { Name = "filler" };
        while (filler.Main.Count < 40) filler.Main.Add(Stone);
        var recipe = new DuelRecipe
        {
            Cards = cards, Scripts = scripts,
            Settings = new DuelSettings { Flags = DuelFlags.ModeMR5 | AttackFirstTurn, Seed = 17, StartingHand = 0, FirstPlayer = s.AttackerSeat },
            Deck0 = filler, Deck1 = filler.Clone(),
        };
        byte attacker = (byte)s.AttackerSeat, defender = (byte)(1 - s.AttackerSeat);
        recipe.Setup.Add(new PlacedCard(attacker, s.Attacker, Location.MZone, 2, Position.FaceUpAttack));
        if (s.Target != 0)
            recipe.Setup.Add(new PlacedCard(defender, s.Target, Location.MZone, 1, s.TargetFaceDown ? Position.FaceDownDefense : Position.FaceUpAttack));
        using var duel = recipe.Create();
        var seats = new IDuelist[2];
        seats[attacker] = new ScriptedDuelist(5, cards) { Attacks = true };
        seats[defender] = new ScriptedDuelist(7, cards);
        var runner = new DuelRunner(duel, seats[0], seats[1]);
        var result = new Staged();
        var narrator = new DuelNarrator(cards, s.Name0, s.Name1) { Viewer = s.Viewer, HiddenPlayer = s.HiddenPlayer };
        narrator.CodeAt = place => s.AttackerUnknown && place.Controller == attacker ? 0 : BoardState.PublicCodeAt(duel, place);
        if (s.AnyCodeAt)
            narrator.AnyCodeAt = place => { result.Asked.Add(place.Controller); return BoardState.CodeAt(duel, place); };
        bool attacked = false;
        runner.MessageReceived += m =>
        {
            if (m[0] != Msg.Attack) return;
            attacked = true;
            var r = new MessageReader(m, 1);
            r.LocInfo(0);
            var t = r.LocInfo(0);
            result.AtAttack = t.Location == 0 ? "direct" : $"position 0x{t.Position:x} in the message, public code then {BoardState.PublicCodeAt(duel, t)}";
        };
        narrator.Line += l => { if (attacked && result.Line.Length == 0 && l.Contains(" attacks ")) result.Line = l; };
        runner.MessageReceived += narrator.Handle;
        for (int steps = 0; steps < 400 && result.Line.Length == 0 && runner.Result.Turns <= 1 && runner.Step(); steps++) { }
        if (_verbose) Console.WriteLine($"       [{result.Line}] ({result.AtAttack}; AnyCodeAt asked for seats [{string.Join(",", result.Asked)}])");
        return result;
    }

    private static (bool, string) AttackLines(ICardDataProvider cards, IScriptProvider scripts)
    {
        string hamon = cards.Get(Hamon)?.Name ?? "";
        var cases = new (string what, Stage stage, string expect)[]
        {
            ("face-up into face-up, yours", new Stage(0, DarkMagician, CyberDragon, false, "You", "Mika", 0), "  Your Dark Magician attacks Mika's Cyber Dragon"),
            ("face-up into face-up, theirs", new Stage(1, CyberDragon, DarkMagician, false, "You", "Mika", 0), "  Mika's Cyber Dragon attacks your Dark Magician"),
            ("into a face-down card you don't know", new Stage(0, DarkMagician, ManEaterBug, true, "You", "Mika", 0, HiddenPlayer: 1), "  Your Dark Magician attacks Mika's face-down monster"),
            ("into your own face-down card (named)", new Stage(1, CyberDragon, ManEaterBug, true, "You", "Mika", 0, HiddenPlayer: 1), "  Mika's Cyber Dragon attacks your face-down Man-Eater Bug"),
            ("direct, yours", new Stage(0, DarkMagician, 0, false, "You", "Mika", 0), "  Your Dark Magician attacks Mika directly"),
            ("direct, theirs", new Stage(1, CyberDragon, 0, false, "You", "Mika", 0), "  Mika's Cyber Dragon attacks you directly"),
            ("watching", new Stage(0, CyberDragon, ManEaterBug, true, "Mika", "Shepherd Wren", -1), "  Mika's Cyber Dragon attacks Shepherd Wren's face-down monster"),
            ("an unknown attacker", new Stage(1, CyberDragon, DarkMagician, false, "You", "Mika", 0, AnyCodeAt: false, AttackerUnknown: true), "  Mika's monster attacks your Dark Magician"),
            ("two 63-character names (the owner goes, the names stay whole)", new Stage(0, Hamon, Hamon, false, "Mika", "Shepherd Wren", -1), $"  {hamon} attacks Shepherd's {hamon}"),
        };
        var bad = new List<string>();
        foreach (var (what, stage, expect) in cases)
        {
            var got = Play(cards, scripts, stage).Line;
            if (got != expect) bad.Add($"{what}: got \"{got}\", want \"{expect}\"");
            if (stage.Viewer < 0 && got.Contains("your", StringComparison.OrdinalIgnoreCase)) bad.Add($"{what}: watching, the line says \"your\"");
        }
        // The rule's middle step, from names alone: first words make it fit, so the attacker's owner stays.
        var mid = DuelNarrator.AttackText("Shepherd Wren", "Dark Magician", "Captain Mae Tolliver", false, "Dark Magician Girl the Dragon Knight", false);
        const string midWant = "  Shepherd's Dark Magician attacks Captain's Dark Magician Girl the Dragon Knight";
        if (mid != midWant) bad.Add($"the 90-character rule's first step: got \"{mid}\", want \"{midWant}\"");
        var full = DuelNarrator.AttackText("Shepherd Wren", "Dark Magician", "Mika", false, "Dark Magician Girl the Dragon Knight", false);
        if (full != "  Shepherd Wren's Dark Magician attacks Mika's Dark Magician Girl the Dragon Knight") bad.Add($"a line under 90 keeps full names: got \"{full}\"");
        if (hamon.Length != 63) bad.Add($"Hamon's name is {hamon.Length} characters, not 63");
        return (bad.Count == 0, bad.Count == 0 ? $"{cases.Length} staged lines and 2 name-only lines as designed" : string.Join("; ", bad));
    }

    private static (bool, string) NoLeak(ICardDataProvider cards, IScriptProvider scripts)
    {
        string bug = cards.Get(ManEaterBug)!.Name;
        var bad = new List<string>();
        var notes = new List<string>();
        // You at seat 0 attack seat 1's face-down Man-Eater Bug (it flips in the damage step, maybe in the same batch).
        var mine = Play(cards, scripts, new Stage(0, DarkMagician, ManEaterBug, true, "You", "Mika", 0, HiddenPlayer: 1));
        if (mine.Line.Length == 0) bad.Add("no attack line with the viewer at seat 0");
        if (mine.Line.Contains(bug)) bad.Add($"viewer at seat 0 names seat 1's face-down card: \"{mine.Line}\"");
        if (mine.Asked.Any(seat => seat != 0)) bad.Add("AnyCodeAt was asked about seat 1");
        notes.Add($"seat 0 viewing: {mine.AtAttack}");
        // Watching: neither seat's face-down card is named, and AnyCodeAt is never asked.
        foreach (var seat in new[] { 0, 1 })
        {
            var watched = Play(cards, scripts, new Stage(seat, CyberDragon, ManEaterBug, true, "Mika", "Shepherd Wren", -1));
            if (watched.Line.Length == 0) bad.Add($"no attack line watching seat {seat} attack");
            if (watched.Line.Contains(bug)) bad.Add($"watching, seat {1 - seat}'s face-down card is named: \"{watched.Line}\"");
            if (watched.Asked.Count > 0) bad.Add($"watching, AnyCodeAt was asked {watched.Asked.Count}x");
            notes.Add($"watching seat {1 - seat}'s card: {watched.AtAttack}");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    // ---------------------------------------------------------------- W3: zone words

    /// <summary>
    /// A number where the old words had one: any digit, except in the design's own ordinal "2nd" (decision 9: "2nd from
    /// left"), so "Zone 3", "zone 1" and "Monster Zone 3" all count.
    /// </summary>
    private static bool HasNumber(string text) => text.Replace("2nd from", "").Any(char.IsDigit);

    private static (bool, string) ZoneWords(ICardDataProvider cards, IScriptProvider scripts)
    {
        var bad = new List<string>();
        var words = DuelText.ColumnWords;
        void Want(string got, string want, string what) { if (got != want) bad.Add($"{what}: \"{got}\", want \"{want}\""); }
        foreach (var viewer in new[] { 0, 1 })
        {
            byte you = (byte)viewer, them = (byte)(1 - viewer);
            for (uint seq = 0; seq < 5; seq++)
            {
                Want(DuelText.Zone(new CardRef(0, you, Location.MZone, seq), viewer), $"your Monster Zone, {words[seq]}", $"viewer {viewer} own MZ {seq}");
                Want(DuelText.Zone(new CardRef(0, them, Location.MZone, seq), viewer), $"opponent's Monster Zone, {words[4 - seq]}", $"viewer {viewer} opp MZ {seq}");
                Want(DuelText.Zone(new CardRef(0, you, Location.SZone, seq), viewer), $"your Spell & Trap Zone, {words[seq]}", $"viewer {viewer} own S/T {seq}");
                Want(DuelText.Zone(new CardRef(0, them, Location.SZone, seq), viewer), $"opponent's Spell & Trap Zone, {words[4 - seq]}", $"viewer {viewer} opp S/T {seq}");
            }
            Want(DuelText.Zone(new CardRef(0, you, Location.MZone, 5), viewer), "your left Extra Monster Zone", $"viewer {viewer} own EMZ 5");
            Want(DuelText.Zone(new CardRef(0, you, Location.MZone, 6), viewer), "your right Extra Monster Zone", $"viewer {viewer} own EMZ 6");
            Want(DuelText.Zone(new CardRef(0, them, Location.MZone, 5), viewer), "opponent's right Extra Monster Zone", $"viewer {viewer} opp EMZ 5");
            Want(DuelText.Zone(new CardRef(0, them, Location.MZone, 6), viewer), "opponent's left Extra Monster Zone", $"viewer {viewer} opp EMZ 6");
            Want(DuelText.Zone(new CardRef(0, you, Location.SZone, 5), viewer), "your Field Zone", $"viewer {viewer} own Field Zone");
            Want(DuelText.Zone(new CardRef(0, them, Location.SZone, 5), viewer), "opponent's Field Zone", $"viewer {viewer} opp Field Zone");
            Want(DuelText.CardPlace(new CardRef(0, you, Location.MZone, 0), viewer, false), "your Monster Zone", $"viewer {viewer} a card's place");
        }

        // No digit in any zone's words, with or without the position, for every viewer.
        int labels = 0;
        foreach (var viewer in new[] { 0, 1, -1 })
            foreach (byte owner in new byte[] { 0, 1 })
                foreach (var (loc, count) in new[] { (Location.MZone, 7u), (Location.SZone, 8u), (Location.Hand, 1u), (Location.Grave, 1u), (Location.Removed, 1u), (Location.Extra, 1u), (Location.Deck, 1u) })
                    for (uint seq = 0; seq < count; seq++)
                        foreach (var with in new[] { true, false })
                        {
                            var text = DuelText.CardPlace(new CardRef(0, owner, loc, seq), viewer, with);
                            labels++;
                            if (HasNumber(text)) bad.Add($"a number in \"{text}\"");
                        }

        // The prompts: every free zone of a "Choose a zone", and card lists with two cards that would read the same.
        var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = 3 } };
        using var duel = recipe.Create();
        var presenter = new PromptPresenter(new DuelContext(duel, cards)) { AskForZones = true };
        foreach (byte player in new byte[] { 0, 1 })
        {
            var zones = presenter.Present(new PlacePrompt { Player = player, Count = 1 });
            foreach (var c in zones.Choices)
            {
                labels++;
                if (HasNumber(c.Label)) bad.Add($"a number in the zone choice \"{c.Label}\"");
            }
            if (zones.Choices.Select(c => c.Label).Distinct().Count() != zones.Choices.Count) bad.Add($"two zone choices read the same for seat {player}");
        }
        CardRef Card(uint code, byte owner, uint seq, uint pos = Position.FaceUpAttack) => new(code, owner, Location.MZone, seq, pos);
        var list = presenter.Present(new SelectCardPrompt
        {
            Player = 0, Min = 1, Max = 1,
            Cards = { Card(DarkMagician, 0, 0), Card(DarkMagician, 0, 3), Card(CyberDragon, 1, 1), Card(ManEaterBug, 1, 0, Position.FaceDownDefense), Card(ManEaterBug, 1, 4, Position.FaceDownDefense) },
        }).Choices.Select(c => c.Label).ToList();
        var listWant = new[]
        {
            "Dark Magician (your Monster Zone, leftmost)", "Dark Magician (your Monster Zone, 2nd from right)", "Cyber Dragon (opponent's Monster Zone)",
            "a face-down card (opponent's Monster Zone, rightmost)", "a face-down card (opponent's Monster Zone, leftmost)",
        };
        for (int i = 0; i < listWant.Length; i++) Want(i < list.Count ? list[i] : "", listWant[i], $"card list choice {i}");
        var picked = presenter.Present(new SelectUnselectPrompt
        {
            Player = 1, Min = 1, Max = 2, Selectable = { Card(DarkMagician, 1, 1) }, Unselectable = { Card(DarkMagician, 1, 2) },
        }).Choices.Select(c => c.Label).ToList();
        Want(picked.ElementAtOrDefault(0) ?? "", "Dark Magician (your Monster Zone, 2nd from left)", "select/unselect choice 0");
        Want(picked.ElementAtOrDefault(1) ?? "", "Dark Magician (your Monster Zone, middle) (picked, choose to remove)", "select/unselect choice 1");
        foreach (var l in list.Concat(picked)) if (HasNumber(l)) bad.Add($"a number in the card choice \"{l}\"");
        if (_verbose) foreach (var l in list.Concat(picked)) Console.WriteLine("       " + l);
        return (bad.Count == 0, bad.Count == 0 ? $"{labels} zone words and prompt labels, none with a number; same-named cards told apart"
            : string.Join("; ", bad.Take(8)) + (bad.Count > 8 ? $" (+{bad.Count - 8} more)" : ""));
    }

    // ---------------------------------------------------------------- W4: owner tags

    private static (bool, string) Tags(string root)
    {
        var bad = new List<string>();
        var examples = new (string name, string tag)[]
        {
            ("Shepherd Wren", "SHEPHERD"), ("Coralie Fenn", "CORALIE"), ("Captain Mae Tolliver", "MAE"), ("Professor Hollis", "HOLLIS"),
            ("Harpist Celandine", "CELANDI…"), ("Baz \"the Bell\" Calloway", "BAZ"), ("", ""),
        };
        foreach (var (name, tag) in examples)
            if (OwnerTags.Short(name) != tag) bad.Add($"\"{name}\" -> \"{OwnerTags.Short(name)}\", want \"{tag}\"");
        var names = Personality.LoadFolder(Path.Combine(root, "personalities")).Select(p => p.Name).ToList();
        var titles = new HashSet<string>(OwnerTags.Titles.Select(t => t.ToUpperInvariant()));
        var tags = names.Select(n => (name: n, tag: OwnerTags.Short(n))).ToList();
        foreach (var (name, tag) in tags)
        {
            if (tag.Length == 0 || tag.Length > OwnerTags.MaxLength) bad.Add($"\"{name}\" -> \"{tag}\" ({tag.Length} characters)");
            if (titles.Contains(tag)) bad.Add($"\"{name}\" -> \"{tag}\" is a title");
        }
        foreach (var clash in tags.GroupBy(t => t.tag).Where(g => g.Count() > 1))
            bad.Add($"{string.Join(" and ", clash.Select(c => c.name))} all read \"{clash.Key}\"");
        if (_verbose) Console.WriteLine("       " + string.Join(", ", tags.Select(t => t.tag)));
        return (bad.Count == 0, bad.Count == 0 ? $"{names.Count} profile names, {tags.Select(t => t.tag).Distinct().Count()} distinct tags; the design note's examples"
            : string.Join("; ", bad.Take(8)) + (bad.Count > 8 ? $" (+{bad.Count - 8} more)" : ""));
    }

    // ---------------------------------------------------------------- W5: replays

    /// <summary>
    /// Replays the owner played in the app before this change (copied from the replay folder on 2026-12-17; they are
    /// codes, no card pictures): each plays to its recorded winner and turn count.
    /// </summary>
    private static readonly (string title, string code)[] Recorded =
    {
        ("2026-11-02 2058 You vs Old Gus",
            "YGOR1:iwwK8GFhAIIXTCCywUGegYEVyGAEYjYGCGCOzC9lrswvlfZNzc7W9c7LTM8oUfDMK8vPTk1RcC3LzylLTdFg0JdUYoXhRx" +
            "e3MsIwZ7wlHP-z1WQB4edv6liPXUtiVr5xgHG98j0GGDZlb2aC4eMmHswgfF1qPuP-zutMMLxLJosFhHnaBMA4NvMeEwgfOl7ECM" +
            "K_7ogwRlYnsyh5zGSA4VWLn7LyM8SeqGEB4WVndzOIbTjDWlV4juFM02cmj47NDHWdzsyzQoWYetVnMF_c7cVSMiWO6ZTUfsYjLo" +
            "qsx3_4MrL756QouJcWs-fnpOimA-nknMTi4sxkDYbFK8NZYVi9QIgRhhkTBZhAmJs5DIzX265kgOFzMyYygfDSfHfm7y6czGa_5j" +
            "GBcMsqVzBe8VSfFYQtjy5iAOF3qv9YnO39Wd6rBzLsXZ7P2HT9JgsIlxg6MIDwpNdWjEI3FzD1-25jXmV8nAWEixf-ZgJhJoZLyn" +
            "mMrc8vAmPyPz-QkGiW-udreZ9jkzUDgw0w1ln-AwGEYGdA4WIjQEmDmYGFGaskKNVwMMKSDQMLG1ZVLGBJDmY0jWBTGXG5gA1VAq" +
            "c60gkmdJMZIX5A9wwrSigQDDdmkC5GFiYCyhD-AlnFwwC1mIF6_mPGZRQr2IUcTIQtZQVFOlAlQghFD9ibaDGC3XAG5DDlwGsn3G" +
            "As4gObQhDRCHUjIzB1ELILNTUB9eD2NAMLCwEPoiQVKnoUZ1KhfSpFhDH-QogVUnggqUAJCLSYYAGXVihFDStuD8CFMYoEMkon2g" +
            "YSNi4RpTdaOOLO_MRn6UERHFi8ji1PQmseJjRPEUoODJjeAZrOBDYOTRzBxVa6wesWBgbcdQuy2xhxOQc1C-B0EqoKgtUaqg_gFq" +
            "IVC6iFAZXiEmfRg6qEiBoVQUB9iFGaouUbcDCjpFFUBeCAZcQVBvCIpV4KxxENTDD_Y6Q7OljOiNNyuhR1WNqMRBR3xJdYLMDQRW" +
            "3hEGM-E0oGxd0CAVuLJ6Rw5TQmFBPQSjQ0v-B3Lr68w2gOLBHOpExcBqSqrjjsBlLihSHdQMogI6cNSO2JPfUJSAl6JnwGUvLvHN" +
            "uB1Oai5GYgdeKRjCIDK0dNoPgaIJXmw_ELSDUx5cYzMHFYxd26DaQ6Ir_uB6oUeHbmD5BiOrlWF0jd8VoD9AHHlK9bgR0Tjo70-7" +
            "ZA6sdCz2dADeuublIEUucu10gCBbnyc_8Beb-_7P8LpC5sFagHUky6gSD7QhfO-wGkeC9OngdUqbzvxl4glf0pzQRIfcybEQ-k7n" +
            "E-VARSTfa3QI6fLzRDGEjtEjmhA6T-bmY5CaTSVEwyQDwnFWCXiKPM44QDAxeH_8dLM4BGL1db8QpIfb75URooeEh1zTsgr5drvQ" +
            "2Qd1H2zw8gpf9WVwQo2Ka3TAOoPfCQuQ-Qd_6Nij2Q9-nmET2gc39xshgCVc5ayJsAFOTfpKcHVJIYfk0OSP0MdHViYAAA"),
        ("2026-11-22 0201 You vs Shepherd Wren",
            "YGOR1:zVYNTBRHFJ6dmcXFn0rhRCN_Z38sIEdq4w-CtBQsFMVAJSlebSQErqCl3vXgtCa1qbUk9ocQqE2jNRTbUGhRQ6rVxgRKaj" +
            "HFtA1gpQFpG4MKmCIJ6kW4pvTN3h3c7u3uHVHbbvLm25nZffPeN9-8XeOmnKwABNcQZm1bShRCPNxwYOIIXMRotpHdZtvitJICc5" +
            "neoDcWlBcYssyFL-ujrabCbRZTTAwyrgzhJs8YaeeFQRr-lYA3H3wFj9qb6brEVrqt_xP6_s1AXF19mUvf_TFa2VnFFQa_jhqME1" +
            "yEYRAxc-R9TpvH49E3Fcno7Ae9HLOB5lhSPasJj8e00ol-HXfj0b_p6GPPIWbpulK63pJJLGcT6B77t6ipr5gyW3aiBSfvr8RJmR" +
            "383tDjZNPtCbpxaxtiNh_l_thOmdmLutCFrJPc6N4h9OGvoYTZnueLyCOXy-ikOYz_8sZD3ODIHey2DWs7yLzcEpOlxGQt0udZTT" +
            "vmFpsLyg2F5h3lVnOppBMtcrG-Wo96whdEVjY_TRelGkT7qLIMMS4arak844JZcMSCyLEUWyTjoqYrBDO7aO9B7rzLM5ZxvXlR1G" +
            "H4HjNjuf8Cfpm5878E925j-ac9lU1Z_lm74vDX5w-Qqo2nSHBvHR6HdRyHlpNpHvIr4_jSS0HcuxWr6NVjY6TOkcgzLla8ms8zHt" +
            "z5nwPPbgNFBIO9EDO8_aVn_xDIWoTqQSpUlApHMZ2ES2zmIpeS2DU97NFQ8R0Bew9x3kPEY2iWgkemW4IEtZU4-aRriCq6dWbj-T" +
            "zkxoERMJYnVVxGO0LtxhU_VpxEYrAqq7ITLEYsZRwpD3s6VZ2TrRUwNcnNOC8_GuLbqbe8FMPDU3faGyC6A3Z8uOOAGt8yvptmmk" +
            "-t3ZAmLk7KOFMLznf0LmY5H4HynuGpqkAqlPtB3T0UoL9i4Z2VQu1kikryJcz7cm6mE1Cob9JidjeH6j-gnDjrnWfNd6XoqVM_ii" +
            "zv-sQI3jKUqFOkQZZogLSLpV0_Fsd-xifJKoiFg12hyUIg3mLzufMse4UPg3-0qciGU5cNLy-ZQopWAeAVI1R6UptvNarFIs85ae" +
            "OcN-6dFoue4F1GVb-zPPiSpoY1Ap56ktdU1T2ok1Ov-6E32SMU3pn5oZqiyp8xlQ1XFY9_atB0469UnLvtz3JKE95HNxy5tnse2H" +
            "ywB5Hzb3mRxiYj-YH5P3xN8Iz-lrU2SOWfQVY_CKzoXY-9vWmVcex-jUoDk5ZDlcMi-xmUnEqZP6VGdUO8_x0k9V1WG3gn8USNNF" +
            "aZtD9S_-Yf60waLgHKJcnNTwdIqJvzGcJCkCPvRYDlb_Q4YDC4vjMJIAK_uQQg_U5hLMCZMUM9wJyMbDhRQkNV0VKAtPjfdQgF7n" +
            "x7eBf0liZuvwVw7q-czQAXC_rPA6w5UrsfoCjo4E2AjIcXPgBQkd4yANB2ym4AGBkOPA1ejuRsOYZ4IdbauwJisVXlvcaW1f0QB3" +
            "NrBhqHEJp9ZbH9HehlLjy8E-ZOTBraAR4P2NoAEHX96CqAyX1hLQCzb0VUA_x5JboGoOnkT7Xg89o1Uz68bo3vfhIGk2psqSgoMP" +
            "S7sOvQ-1lf3AWQfDyyD2CLuZu5zhjtMwF0N78XAnBA17IaIDv1qgXgaGvTbYC32p9gq8eFra4FGPrNZkF8oK7jixHo6Ro39AIctv" +
            "e1ATyzT0hk7K6LY0R-OpxzmoniHw"),
        ("2026-12-15 0823 You vs Fern Vasquez",
            "YGOR1:tZQLTJNXFMfPfXy1VZkEGtzsmFWUCaNEzFTksTjUIpNFBpvYuWm60qiT0a5YBxsuOjVxPoJV3MJG8DUHDkeIoBg3kM1ghL" +
            "gFMWjaoAvhzYYkio1St-7cRhqec0vcl_zP7zvn3ntu77nnqy45KVEG-HRRYRcvng4g4QtBeSL4MJ3JyrJN1mlLNuhNmWqNWqffrN" +
            "ckmgyb1HMsRsNGszEkBHTz_Yn7go43XO_kz5-R09X5H9A-ZxlfGlXNNzYf4fvuKajN1kK02V_D_IZcYvDLgSLdAAnUdIKQK_VbXv" +
            "YwHM7vioVLh-xEqLUslNkmlNCHIdV8oFlJ7sz-i_e9-AYIaZXp_DVzAjNfiuRbnRehxLGeC71UXkVjd--n0Ql10vaAUpZ8f4C_vr" +
            "YGhKZAytVaLuRMuwbXEytI3_YuOHwzgAltXZXGZrVkcrdJJX13Zybp7H1AB7Uipo5N1hotGepV-swPrcaPfczp-ozNmszsDMMGi2" +
            "m4FwLtBS3g-1OeR7NS_KQ_n-2Bd2VtHp2Zd1USUvlL3JL-DS1u7_AoQpYPg0pULSdColA5r5ZDk_MGiGLUnnLwA_l76dBCHJAFQf" +
            "DvwIVaF7RIQuLwt9-K4Gfr89iRTQB-9qPUxbMohPtIQq6vItgUSL57nsfUHybPHd9D2r78gVRefI_vtLvpj28-8qiibi5pol_QbT" +
            "mH-IymLFIdVETD-oOYEHaIaJO4_Z_YSt_-Tc5iACrQ5yLIQA7cjc9Iw7GtcJCPDg2dP0HkGWu5x4i2ZITT0fFxVokRRuR0dIgMCc" +
            "m8y8k_bv-fDPWmetKZRNEGzzTuSf5FEsLJmIMEyywnj79n74unjuOddzI8_hvwJh4xUxrm4gw2csbQopKnVdSneD__81WPe5Fjme" +
            "E9MMIM707vzdAnbkUi8bpZyjotIvLopBNA5b6u1HcQEZ_ecGHQ72RDNCKQbpuB0D4whCIu3NWcREyKX-mDKMpNC0YsCb-tBFBs2d" +
            "n9EXrBUe_3Iy4_SlqNaNI31yMWHSvcjUjzzb-HiA-a-gxil7aqFVFzzqlB9HYrKjHLsaQ134MkD7XYX8bfYs1NzRLbKq-E4dii1u" +
            "IugIlt05yfo5cwtWALjpW7NbWIubK1RYjpPacXINw7VFWIif2BNsQfbXMOIkoqfinEnB0dxnW43BLe-AoGow9a48BXEfCzqge9X9" +
            "XrryFiS19wINaYGkXq-D6HEdFYttcfkaesWohYGdduRpyuLrmP-Kx2ntg9TLWwENF1y2oGSaGsO9WLnrJ4hR1R4HTUIJbtkEeJ6i" +
            "4NE4U83p1UKW7obw"),
    };

    private static (bool, string) Replays(ICardDataProvider cards, IScriptProvider scripts, string? folder)
    {
        var all = Recorded.Select(r => (r.title, Replay.FromCode(r.code))).ToList();
        if (folder != null)
            foreach (var file in Directory.GetFiles(folder, "*.replay").OrderBy(f => f))
                all.Add((Path.GetFileNameWithoutExtension(file), Replay.Load(file)));
        var bad = new List<string>();
        int matched = 0, attackLines = 0;
        foreach (var (title, replay) in all)
        {
            if (replay == null) { bad.Add($"{title}: not a replay"); continue; }
            // Twice: with today's words, and with the old ones (zone numbers, the old attack line). Every message the core
            // sends must be the same both times, and the end the one recorded.
            var now = PlayReplay(cards, scripts, replay, oldWords: false);
            var old = PlayReplay(cards, scripts, replay, oldWords: true);
            bool same = now.hash == old.hash && now.result.Winner == old.result.Winner && now.result.Turns == old.result.Turns;
            bool recorded = now.result.Winner == replay.Winner && now.result.Turns == replay.Turns;
            if (_verbose || !recorded || !same)
                Console.WriteLine($"       {title}: recorded {replay.Winner}/{replay.Turns}, now {now.result.Winner}/{now.result.Turns}, old words {old.result.Winner}/{old.result.Turns}, "
                                  + $"{now.labels} labels, {now.lines} log lines, messages {(same ? "identical" : "DIFFER")}");
            if (!same) bad.Add($"{title}: the words changed the duel");
            // The lookups reflect the board at the attack: a face-up card is never "monster" (unknown) in a real duel.
            attackLines += now.attacks.Count;
            foreach (var line in now.attacks.Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"(?<!face-down )monster\b")))
                bad.Add($"{title}: an unknown face-up card in \"{line}\"");
            if (_verbose) foreach (var line in now.attacks) Console.WriteLine("         " + line);
            if (!recorded) bad.Add($"{title}: recorded winner {replay.Winner} turn {replay.Turns}, now winner {now.result.Winner} turn {now.result.Turns}");
            else matched++;
        }
        if (all.Count == 0) bad.Add("no replay to play");
        return (bad.Count == 0, bad.Count == 0 ? $"{matched} of {all.Count} replays (recorded in the app before this change) end as recorded; old and new words give identical messages; {attackLines} attack lines, every face-up card named"
            : string.Join("; ", bad));
    }

    /// <summary>A replay's seats; the player's prompts are also shown as the app shows them (the labels), which must not matter.</summary>
    private sealed class LabelledReplaySeat : IDuelist
    {
        private readonly ReplayDuelist _seat;
        private readonly PromptPresenter? _presenter;
        public int Labels;

        public LabelledReplaySeat(ReplayFeed feed, PromptPresenter? presenter)
        {
            _seat = new ReplayDuelist(feed);
            _presenter = presenter;
        }

        public void OnPhaseChanged() { }

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (_presenter != null && attempt == 0)
            {
                try { Labels += _presenter.Present(prompt).Choices.Count; }
                catch (NotSupportedException) { }
            }
            return _seat.Respond(prompt, attempt);
        }
    }

    private static (DuelResult result, ulong hash, int labels, int lines, List<string> attacks) PlayReplay(ICardDataProvider cards, IScriptProvider scripts, Replay replay, bool oldWords)
    {
        bool oldZones = DuelText.DebugZoneNumbers, oldLines = DuelNarrator.DebugOldAttackLines;
        DuelText.DebugZoneNumbers |= oldWords;
        DuelNarrator.DebugOldAttackLines |= oldWords;
        try
        {
            using var duel = replay.Recipe(cards, scripts).Create();
            var context = new DuelContext(duel, cards);
            var feed = new ReplayFeed(replay.Responses);
            int human = replay.HumanSeat is 0 or 1 ? replay.HumanSeat : 0;
            var presenter = new PromptPresenter(context) { AskForZones = true };
            var seats = new[] { new LabelledReplaySeat(feed, human == 0 ? presenter : null), new LabelledReplaySeat(feed, human == 1 ? presenter : null) };
            var runner = new DuelRunner(duel, seats[0], seats[1]);
            runner.MessageReceived += context.Observe;
            YataLock.Attach(runner, duel);
            if (replay.Turns == TurnCap.AlleyTurns && replay.Winner >= 0) TurnCap.Attach(runner, duel);
            ulong hash = 14695981039346656037UL;
            runner.MessageReceived += m => { foreach (var b in m) { hash ^= b; hash *= 1099511628211UL; } };
            int lines = 0;
            var narrator = new DuelNarrator(cards, replay.Names[0], replay.Names[1]) { Viewer = replay.HumanSeat is 0 or 1 ? human : -1, HiddenPlayer = replay.HumanSeat is 0 or 1 ? 1 - human : -1 };
            narrator.CodeAt = place => BoardState.PublicCodeAt(duel, place);
            narrator.AnyCodeAt = place => BoardState.CodeAt(duel, place);
            var attacks = new List<string>();
            narrator.Line += l => { lines++; if (l.Contains(" attacks ")) attacks.Add(l); };
            runner.MessageReceived += narrator.Handle;
            // Out of answers: a conceded duel ends as the app ends it (DuelController's step: the recorded winner wins by
            // concession); otherwise the replay no longer fits the engine and the runner would wait for ever, so stop there.
            bool conceded = false;
            for (int steps = 0; steps < 200000 && runner.Step(); steps++)
            {
                if (!runner.IsWaiting || !feed.Finished) continue;
                if (conceded || replay.Winner is not (0 or 1)) break;
                runner.Concede(1 - replay.Winner, DuelRunner.ReasonConceded);
                conceded = true;
            }
            return (runner.Result, hash, seats[0].Labels + seats[1].Labels, lines, attacks);
        }
        finally
        {
            DuelText.DebugZoneNumbers = oldZones;
            DuelNarrator.DebugOldAttackLines = oldLines;
        }
    }
}

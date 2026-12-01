// The Career's Ygo.Engine.Campaign.DuelContext (docs/dev/CAREER-SPEC-2026-12-01.md 8.1) shares its name with the CPU's
// Ygo.Engine.AI.DuelContext; harness files that import both namespaces mean the CPU's. Career code names the other in full.
global using DuelContext = Ygo.Engine.AI.DuelContext;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Data;
using Ygo.Engine.Protocol;
using AiContext = Ygo.Engine.AI.DuelContext;

namespace Ygo.Harness;

/// <summary>
/// `--career-probe [--games N] [--seed S] [--out file] [--dump folder]`: the message order the Career's observer relies on
/// (docs/dev/CAREER-SPEC-2026-12-01.md 8.3 and 15.1), read from the raw core messages of seeded CPU duels: N duels
/// (default 12: two thirds one-on-one over a trap deck, a ritual deck, an Xyz deck and a Link deck, against decks
/// with summon-negating Counter Traps, face-down Special Summons and "lose LP" cards; a third tag), plus two short
/// scripted duels that force the rare cases (a negated summon, a face-down Special Summon, a "set your LP" card, a
/// Spell from the hand, a set Trap). Prints one verdict line a question with counts and writes the report to
/// build/career/probe-report.md (`--dump` also writes each duel's message stream). Read only: it changes no engine file and no save.
/// </summary>
public static class CareerProbe
{
    // The six questions of spec 15.1.
    private const int QTag = 0, QFlip = 1, QFaceDown = 2, QSetLp = 3, QNegated = 4, QHandSpell = 5;
    private static readonly string[] Titles =
    {
        "Tag swap vs the draw",
        "Face-up timing of a set Spell/Trap activated from the field",
        "Face-down Special Summons",
        "\"Set your LP\" effects",
        "A negated summon",
        "A Spell from the hand",
    };

    // Summon-negating cards seen in the probe's decks (scripts calling Duel.NegateSummon).
    private static readonly HashSet<uint> SummonNegators = new()
    {
        41420027, // Solemn Judgment
        84749824, // Solemn Warning
        40605147, // Solemn Strike
        50323155, // Black Horn of Heaven
        71564252, // Thunder King Rai-Oh
        74294676, // Laggia, Dinomight Knight
        93016201, // Royal Oppression
    };

    private const uint PotOfGreed = 55144522, FoolishBurial = 81439173, SoulCharge = 54447022, ShaddollFalco = 37445295,
        GeminiElf = 69140098, SolemnWarning = 84749824, Fissure = 66788016;

    /// <summary>Counts and the first raw excerpt of each case, for one question.</summary>
    private sealed class Question
    {
        public readonly SortedDictionary<string, int> Counts = new();
        public readonly Dictionary<string, (string where, List<string> lines)> Examples = new();
        public void Add(string what, string where, Func<List<string>> excerpt)
        {
            Counts[what] = Counts.TryGetValue(what, out var n) ? n + 1 : 1;
            if (!Examples.ContainsKey(what)) Examples[what] = (where, excerpt());
        }
        public int this[string what] => Counts.TryGetValue(what, out var n) ? n : 0;
    }

    private sealed class Probe
    {
        public readonly Question[] Q = Enumerable.Range(0, 6).Select(_ => new Question()).ToArray();
    }

    public static int Run(string root, string[] args)
    {
        string? Arg(string flag) => Array.IndexOf(args, flag) is var at and >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        int games = int.TryParse(Arg("--games"), out var g0) ? Math.Max(1, g0) : 12;
        int seed = int.TryParse(Arg("--seed"), out var s0) ? s0 : 1;
        string outPath = Arg("--out") ?? Path.Combine(root, "build", "career", "probe-report.md");
        _dumpFolder = Arg("--dump");

        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var scripts = new FileScriptProvider(Path.Combine(root, "vendor", "CardScripts"));
        var deckFiles = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck Load(string name)
        {
            var deck = Deck.LoadYdk(deckFiles[name]);
            deck.Name = name;
            return deck;
        }

        var cpu = new Probe();
        var scripted = new Probe();
        int tagGames = games / 3, soloGames = games - tagGames;
        var pairs = new[]
        {
            ("eldlich", "altergeist"),            // trap-heavy against Solemn Judgment/Warning/Strike
            ("nekroz", "dino-rabbit"),            // ritual against Xyz with Solemns and Laggia
            ("zoodiac", "shaddoll"),              // Xyz against face-down Special Summons (Falco) and Soul Charge
            ("bystial-dragon-link", "plant-synchro"), // Link against Synchro with Solemns and Rai-Oh
        };
        var teams = new[]
        {
            new[] { "shaddoll", "dino-rabbit", "eldlich", "altergeist" },
            new[] { "nekroz", "zoodiac", "bystial-dragon-link", "plant-synchro" },
        };
        var log = new StringBuilder();
        Console.WriteLine($"Career probe: {soloGames} one-on-one and {tagGames} tag CPU duels from seed {seed}, then 2 scripted duels");
        for (int g = 0; g < soloGames; g++)
        {
            var (a, b) = pairs[g % pairs.Length];
            if ((g / pairs.Length) % 2 == 1) (a, b) = (b, a);
            int gameSeed = seed + g;
            var msgs = new List<byte[]>();
            var decks = new[] { Load(a), Load(b) };
            var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)gameSeed }, Deck0 = decks[0], Deck1 = decks[1] };
            DuelResult result;
            using (var duel = recipe.Create())
            {
                var context = new AiContext(duel, cards);
                IDuelist Bot(int seat) => new SmartDuelist(decks[seat].Name, gameSeed * 2 + seat, context, null, Personality.Balanced, Playbooks.ForDeck(decks[seat]));
                var runner = new DuelRunner(duel, Bot(0), Bot(1));
                runner.MessageReceived += context.Observe;
                runner.MessageReceived += m => msgs.Add((byte[])m.Clone());
                try { result = runner.Run(20000); } catch (Exception ex) { result = runner.Result; Console.WriteLine($"  duel {g} stopped: {ex.Message}"); }
            }
            string where = $"one-on-one {a} vs {b}, seed {gameSeed}";
            Console.WriteLine($"  {where}: winner {result.Winner}, {result.Turns} turns, {msgs.Count} messages");
            Analyze(cpu, msgs, cards, where, tag: false);
        }
        for (int g = 0; g < tagGames; g++)
        {
            var names = teams[g % teams.Length];
            int gameSeed = seed + 100 + g;
            var decks = names.Select(Load).ToArray();
            var settings = new DuelSettings { Seed = (ulong)gameSeed, FirstPlayer = g % 2 };
            var recipe = TagDuel.Recipe(cards, scripts, settings, decks[0], decks[1], decks[2], decks[3]);
            var msgs = new List<byte[]>();
            DuelResult result;
            using (var duel = recipe.Create())
            {
                var context = new AiContext(duel, cards);
                IDuelist Bot(int i) => new SmartDuelist(decks[i].Name, gameSeed * 4 + i, context, null, Personality.Balanced, Playbooks.ForDeck(decks[i]));
                var (ta, tb) = TagDuel.Seats(Bot(0), Bot(1), Bot(2), Bot(3), settings.FirstPlayer);
                var runner = new DuelRunner(duel, ta, tb);
                runner.MessageReceived += context.Observe;
                runner.MessageReceived += ta.Observe;
                runner.MessageReceived += tb.Observe;
                runner.MessageReceived += m => msgs.Add((byte[])m.Clone());
                try { result = runner.Run(20000); } catch (Exception ex) { result = runner.Result; Console.WriteLine($"  tag duel {g} stopped: {ex.Message}"); }
            }
            string where = $"tag {names[0]}+{names[1]} vs {names[2]}+{names[3]}, seed {gameSeed}, team {settings.FirstPlayer} first";
            Console.WriteLine($"  {where}: winner {result.Winner}, {result.Turns} turns, {msgs.Count} messages");
            Analyze(cpu, msgs, cards, where, tag: true);
        }

        // Scripted duel 1: a Spell from the hand (Pot of Greed), then a Normal Summon negated by a set Solemn Warning.
        {
            var filler = new Deck { Name = "filler" };
            for (int i = 0; i < 40; i++) filler.Main.Add(Fissure);
            var recipe = new DuelRecipe
            {
                Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)seed, FirstPlayer = 0 },
                Deck0 = filler.Clone(), Deck1 = filler.Clone(),
            };
            recipe.Setup.Add(new PlacedCard(0, PotOfGreed, Location.Hand));
            recipe.Setup.Add(new PlacedCard(0, GeminiElf, Location.Hand));
            recipe.Setup.Add(new PlacedCard(1, SolemnWarning, Location.SZone, 2, Position.FaceDownDefense));
            var p0 = new ScriptedDuelist(seed, cards);
            p0.Activate.Add(PotOfGreed);
            p0.NormalSummon.Add(GeminiElf);
            var p1 = new ScriptedDuelist(seed + 1, cards);
            p1.Activate.Add(SolemnWarning);
            Analyze(scripted, RunScripted(recipe, p0, p1), cards, "scripted: Pot of Greed from the hand, Gemini Elf summoned into a set Solemn Warning", tag: false);
        }
        // Scripted duel 2: Soul Charge from the hand ("lose 1000 LP" through Duel.SetLP), Foolish Burial sending Shaddoll
        // Falco to the GY, which Special Summons itself face-down.
        {
            var deck = new Deck { Name = "falco" };
            deck.Main.Add(ShaddollFalco);
            for (int i = 0; i < 39; i++) deck.Main.Add(Fissure);
            var filler = new Deck { Name = "filler" };
            for (int i = 0; i < 40; i++) filler.Main.Add(Fissure);
            var recipe = new DuelRecipe
            {
                Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)seed + 7, FirstPlayer = 0, StartingHand = 0 },
                Deck0 = deck, Deck1 = filler,
            };
            recipe.Setup.Add(new PlacedCard(0, SoulCharge, Location.Hand));
            recipe.Setup.Add(new PlacedCard(0, FoolishBurial, Location.Hand));
            recipe.Setup.Add(new PlacedCard(0, GeminiElf, Location.Grave));
            var p0 = new ScriptedDuelist(seed, cards);
            p0.Activate.UnionWith(new[] { SoulCharge, FoolishBurial, ShaddollFalco });
            var p1 = new ScriptedDuelist(seed + 1, cards);
            Analyze(scripted, RunScripted(recipe, p0, p1), cards, "scripted: Soul Charge and Foolish Burial (Shaddoll Falco) from the hand", tag: false);
        }

        // Verdicts.
        var report = new StringBuilder();
        report.Append("# Career probe report\n\n");
        report.Append($"Made by `--career-probe --games {games} --seed {seed}` (src/Ygo.Harness/CareerProbe.cs), {DateTime.Now:yyyy-MM-dd}. ");
        report.Append($"{soloGames} one-on-one and {tagGames} tag CPU duels (SmartDuelist with each deck's playbook, no planner), then two scripted ");
        report.Append("duels that force the rare cases. Counts are message cases, not duels. Spec: docs/dev/CAREER-SPEC-2026-12-01.md 15.1.\n\n");
        Console.WriteLine();
        for (int q = 0; q < 6; q++)
        {
            var (verdict, meaning) = Verdict(q, cpu.Q[q], scripted.Q[q]);
            string counts = $"CPU duels: {Counts(cpu.Q[q])}; scripted: {Counts(scripted.Q[q])}";
            Console.WriteLine($"Q{q + 1} {Titles[q]}: {verdict} [{counts}]");
            report.Append($"## {q + 1}. {Titles[q]}\n\n");
            report.Append($"**Verdict:** {verdict}\n\n");
            report.Append($"**Counts.** {counts}.\n\n");
            report.Append($"**What this means for DuelStats:** {meaning}\n\n");
            foreach (var (source, probe) in new[] { ("CPU", cpu), ("scripted", scripted) })
                foreach (var (what, ex) in probe.Q[q].Examples.OrderBy(e => e.Key))
                {
                    report.Append($"Excerpt ({source}, case \"{what}\"; {ex.where}):\n\n```\n");
                    foreach (var line in ex.lines) report.Append(line).Append('\n');
                    report.Append("```\n\n");
                }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        File.WriteAllText(outPath, report.ToString().Replace("\r\n", "\n"));
        Console.WriteLine($"\nReport written to {Path.GetRelativePath(root, Path.GetFullPath(outPath))}");
        return 0;
    }

    private static string Counts(Question q) => q.Counts.Count == 0 ? "none seen" : string.Join(", ", q.Counts.Select(kv => $"{kv.Key} {kv.Value}"));

    private static List<byte[]> RunScripted(DuelRecipe recipe, IDuelist p0, IDuelist p1)
    {
        var msgs = new List<byte[]>();
        using var duel = recipe.Create();
        var runner = new DuelRunner(duel, p0, p1);
        runner.MessageReceived += m => msgs.Add((byte[])m.Clone());
        try
        {
            for (int i = 0; i < 4000 && runner.Step() && runner.Result.Turns <= 2; i++) { }
        }
        catch (Exception ex) { Console.WriteLine($"  scripted duel stopped: {ex.Message}"); }
        return msgs;
    }

    private static (string verdict, string meaning) Verdict(int q, Question cpu, Question scripted)
    {
        int C(string k) => cpu[k] + scripted[k];
        bool observed(params string[] keys) => keys.Sum(C) > 0;
        switch (q)
        {
            case QTag:
            {
                int before = C("swap before draw"), after = C("draw before swap");
                if (before + after == 0) return ("not observed (no tag turn with both a swap and a draw).", "Keep the inferred rule from TagSeat's comment: the swap comes first.");
                if (after == 0)
                    return ($"the team's TagSwap comes BEFORE its Draw for the new turn in {before} of {before} turns with both.",
                        "the Draw-Phase draw belongs to the member who plays the turn: credit `drawn` with `youActive` read at the Draw, after TagSeat.Observe has handled the swap (subscribe DuelStats after the seats).");
                if (before == 0)
                    return ($"the team's Draw comes BEFORE its TagSwap in {after} of {after} turns with both.",
                        "a Draw-Phase draw is made by the member who played the previous turn: credit it to the member who swaps in (the one about to play), not to whoever is active at the Draw message.");
                return ($"mixed: swap first {before}, draw first {after}.", "the order varies: decide the drawing member by the turn, not by message order.");
            }
            case QFlip:
            {
                int before = C("set card: flip PosChange before Chaining"), after = C("set card: face-down at Chaining, flip after"),
                    noFlip = C("set card: face-down at Chaining, no flip seen");
                int shown = C("set card: face-down state shown before the flip"), notShown = C("set card: flip without a face-down state before it");
                if (before + after + noFlip == 0) return ("not observed.", "Use the last-known-face rule both ways.");
                string v = after + noFlip == 0
                    ? $"a set Spell/Trap is flipped face up by a PosChange BEFORE its Chaining in {before} of {before} cases"
                    : $"mixed: flip before Chaining {before}, after {after}, no flip seen {noFlip}";
                v += $"; the face-down state (Set, face-down Move or PosChange) shows before the flip in {shown} of {shown + notShown}"
                     + (notShown > 0 && notShown == scripted["set card: flip without a face-down state before it"]
                         ? " (the others are the scripted duel's Solemn Warning, put face-down by the duel's setup, which sends no Set message)." : ".");
                return (v, after + noFlip == 0
                    ? "a Spell/Trap Chaining in the Spell/Trap Zone is a play when the place's previous face (before the PosChange that flipped it) was face-down; keep the face from Move/Set/PosChange and look at the PosChange's previous position, not the face at Chaining time (it is already face-up)."
                    : "the flip's place varies: treat a Chaining as a card play when the last face before the most recent flip, or at Chaining, was face-down.");
            }
            case QFaceDown:
            {
                int zero = C("code 0, Move just before carries the code"), zeroOther = C("code 0, Move before has no code") + C("code 0, no Move into the zone before"),
                    withCode = C("face-down position but code given");
                if (zero + zeroOther + withCode == 0) return ("not observed in these duels; read in operations.cpp (read, not observed): SpSummoning writes code 0 when the position is face-down.", "take the code from the Move into the zone before the SpSummoning.");
                string v = $"a face-down Special Summon sends code 0 in SpSummoning ({zero + zeroOther} cases); the Move into that zone before it carries the real code in {zero} of {zero + zeroOther}; face-down with a code: {withCode}.";
                return (v, "on SpSummoning with code 0, read the code from the last Move into (controller, Monster Zone, sequence); count the monster once there.");
            }
            case QSetLp:
            {
                int setNoDamage = C("LP set, no Damage around it"), setWithDamage = C("LP set, Damage beside it"), same = C("LpUpdate equal to tracked LP"),
                    damageFollowed = C("Damage followed by an LpUpdate");
                if (setNoDamage + setWithDamage + same == 0) return ("not observed; read in libduel.cpp (read, not observed): Duel.SetLP writes only MSG_LPUPDATE.", "lowlp follows LpUpdate; taken counts Damage only.");
                string v = $"\"set LP\" changes arrive as LpUpdate alone in {setNoDamage} of {setNoDamage + setWithDamage}; Damage messages followed by an LpUpdate: {damageFollowed}; LpUpdate repeating the tracked LP: {same}.";
                return (v, setWithDamage == 0
                    ? "a \"set your LP\" drop moves real LP (lowlp, gap) through LpUpdate only and is never damage: `taken`, `dealt`, `bighit` read Damage messages; `lowlp` must apply LpUpdate as an absolute value."
                    : "some LP sets come with a Damage beside them: don't count the LpUpdate's drop as damage twice.");
            }
            case QNegated:
            {
                int neg = C("summon message, then negation (card left before Summoned)"), negNoMsg = C("negator chained with no summon pending"),
                    chainDuring = C("summon negator chained while a summon was pending");
                if (neg == 0) return ("not observed (no summon left the field before its Summoned message).", "read in operations.cpp: MSG_SUMMONING is written before the summon's negation window.");
                return ($"the summon message comes BEFORE the negation in {neg} of {neg} negated summons (the card left its zone before any Summoned message); a summon negator was chained while a summon was pending {chainDuring} times, with none pending {negNoMsg} times (those negated Spells/Traps or effects).",
                    "count `monsters`/`summons` at the summon message (Summoning/SpSummoning/FlipSummoning), not at Summoned: a negated summon counts, as the spec says.");
            }
            case QHandSpell:
            {
                int moveBefore = C("Move hand to zone before Chaining"), adjacent = C("Move is the message right before Chaining"),
                    none = C("no Move from the hand before Chaining (unknown place)"), after = C("Move hand to zone after Chaining");
                if (moveBefore + none + after == 0) return ("not observed.", "track last-known place from Move.");
                string v = after + none == 0
                    ? $"a Spell from the hand is moved hand -> Spell/Trap Zone by a Move BEFORE its Chaining in {moveBefore} of {moveBefore} ({adjacent} with the Move the message right before)"
                    : $"mixed: Move before {moveBefore}, after {after}, none {none}";
                return (v + ". A face-up Spell chained again with no Move or flip since its last Chaining is a later effect (the probe marks it apart).", "when a Spell's Chaining arrives in the Spell/Trap or Field Zone, its last known place before that Move was the hand: keep the place a card had before its latest Move into the zone, and count the play from the hand; Chaining's own location is the zone, never the hand. A Chaining at a place already chained since its last Move/flip is a later effect, not a play.");
            }
        }
        return ("", "");
    }

    // ---------------- analysis ----------------

    private readonly record struct Touch(int Index, string Kind, uint Code, uint FromLoc, uint Position, uint PrevPosition);

    /// <summary>Set by `--dump folder`: every analysed duel's formatted message stream goes there, one file a duel.</summary>
    private static string? _dumpFolder;
    private static int _dumped;

    private static void Analyze(Probe probe, List<byte[]> ms, ICardDataProvider cards, string where, bool tag)
    {
        if (_dumpFolder != null)
        {
            Directory.CreateDirectory(_dumpFolder);
            var sb = new StringBuilder(where).Append('\n');
            for (int k = 0; k < ms.Count; k++) if (Format(ms[k], cards) is { } line) sb.Append($"[{k}] {line}\n");
            File.WriteAllText(Path.Combine(_dumpFolder, $"duel-{++_dumped:00}.txt"), sb.ToString());
        }
        List<string> Excerpt(int from, int to)
        {
            var lines = new List<string>();
            for (int k = Math.Max(0, from); k <= Math.Min(ms.Count - 1, to); k++)
            {
                var text = Format(ms[k], cards);
                if (text != null) lines.Add($"[{k}] {text}");
            }
            return lines;
        }
        int Next(int from, Func<byte[], bool> match, int limit = int.MaxValue)
        {
            for (int k = from; k < ms.Count && (long)k < (long)from + limit; k++) if (match(ms[k])) return k;
            return -1;
        }

        var history = new Dictionary<(int c, uint loc, uint seq), List<Touch>>();
        void Touch((int, uint, uint) place, Touch t)
        {
            if (!history.TryGetValue(place, out var list)) history[place] = list = new List<Touch>();
            list.Add(t);
        }
        var chain = new List<uint>();
        uint resolving = 0;
        var lp = new[] { 8000, 8000 };
        // Pending summons: place -> (summon message index, code).
        var pending = new Dictionary<(int c, uint seq), (int index, uint code)>();

        for (int i = 0; i < ms.Count; i++)
        {
            var m = ms[i];
            if (m.Length == 0) continue;
            var r = new MessageReader(m, 1);
            switch (m[0])
            {
                case Msg.NewTurn when tag:
                {
                    int p = m[1];
                    int end = Next(i + 1, x => x.Length > 0 && x[0] == Msg.NewTurn);
                    if (end < 0) end = ms.Count;
                    int swap = Next(i + 1, x => x.Length > 1 && x[0] == Msg.TagSwap && x[1] == p, end - i - 1);
                    int draw = Next(i + 1, x => x.Length > 1 && x[0] == Msg.Draw && x[1] == p, end - i - 1);
                    string what = swap >= 0 && draw >= 0 ? (swap < draw ? "swap before draw" : "draw before swap")
                        : swap >= 0 ? "swap, no draw this turn" : draw >= 0 ? "draw, no swap this turn" : "neither";
                    int lastShown = Math.Max(swap, draw);
                    probe.Q[QTag].Add(what, where, () => Excerpt(i, lastShown >= 0 ? Math.Min(lastShown + 1, i + 12) : i + 4));
                    if (swap >= 0)
                    {
                        int phase = Next(i + 1, x => x.Length > 0 && x[0] == Msg.NewPhase, end - i - 1);
                        probe.Q[QTag].Add(phase < 0 || swap < phase ? "swap before the turn's first NewPhase" : "swap after the turn's first NewPhase", where, () => Excerpt(i, swap + 1));
                    }
                    break;
                }
                case Msg.NewTurn:
                    pending.Clear();
                    break;
                case Msg.Move:
                {
                    uint code = r.U32();
                    var from = r.LocInfo(code);
                    var to = r.LocInfo(code);
                    uint reason = r.AtEnd ? 0 : r.U32();
                    if (IsField(from.Location)) Touch((from.Controller, from.Location & 0x7f, from.Sequence), new Touch(i, "MoveOut", code, from.Location, 0, from.Position));
                    if (IsField(to.Location)) Touch((to.Controller, to.Location & 0x7f, to.Sequence), new Touch(i, "MoveIn", code, from.Location & 0x7f, to.Position, from.Position));
                    // A pending summon whose card leaves its zone before its Summoned message: negated.
                    if ((from.Location & 0x7f) == Location.MZone && (from.Location & Location.Overlay) == 0
                        && pending.TryGetValue((from.Controller, from.Sequence), out var p) && (p.code == 0 || p.code == code))
                    {
                        pending.Remove((from.Controller, from.Sequence));
                        int start = p.index;
                        probe.Q[QNegated].Add("summon message, then negation (card left before Summoned)", where, () => Excerpt(start - 1, i + 1));
                    }
                    // A Spell from the hand moved into its zone after its Chaining (the other order).
                    if ((from.Location & 0x7f) == Location.Hand && (to.Location & 0x7f) == Location.SZone && i > 0 && cards.Get(code) is { } info
                        && (info.Type & CardType.Spell) != 0)
                    {
                        int prev = i - 1;
                        while (prev >= 0 && ms[prev].Length > 0 && ms[prev][0] == Msg.Hint) prev--;
                        if (prev >= 0 && ms[prev].Length > 0 && ms[prev][0] == Msg.Chaining && ChainCode(ms[prev]) == code)
                            probe.Q[QHandSpell].Add("Move hand to zone after Chaining", where, () => Excerpt(prev - 2, i + 1));
                    }
                    break;
                }
                case Msg.Set:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    Touch((at.Controller, at.Location & 0x7f, at.Sequence), new Touch(i, "Set", code, 0, at.Position, 0));
                    break;
                }
                case Msg.PosChange:
                {
                    uint code = r.U32();
                    int c = r.U8();
                    uint loc = r.U8(), seq = r.U8(), prevPos = r.U8(), pos = r.U8();
                    Touch((c, loc & 0x7f, seq), new Touch(i, "PosChange", code, 0, pos, prevPos));
                    break;
                }
                case Msg.Summoning:
                case Msg.SpSummoning:
                case Msg.FlipSummoning:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    if ((at.Location & 0x7f) == Location.MZone) pending[(at.Controller, at.Sequence)] = (i, code);
                    if (m[0] == Msg.SpSummoning)
                    {
                        bool faceDown = (at.Position & (Position.FaceDownAttack | Position.FaceDownDefense)) != 0;
                        if (code == 0)
                        {
                            var touches = history.TryGetValue((at.Controller, at.Location & 0x7f, at.Sequence), out var list) ? list : null;
                            var moveIn = touches?.LastOrDefault(t => t.Kind == "MoveIn");
                            string what = moveIn is not { Kind: "MoveIn" } ? "code 0, no Move into the zone before"
                                : moveIn.Value.Code != 0 ? "code 0, Move just before carries the code" : "code 0, Move before has no code";
                            int from = moveIn is { Kind: "MoveIn" } ? moveIn.Value.Index : i;
                            probe.Q[QFaceDown].Add(what, where, () => Excerpt(from - 1, i + 1));
                            if (moveIn is { Kind: "MoveIn" } mv)
                            {
                                int gap = i - mv.Index;
                                probe.Q[QFaceDown].Add(gap == 1 ? "Move is the message right before" : $"Move {gap} messages before", where, () => Excerpt(mv.Index - 1, i + 1));
                            }
                        }
                        else if (faceDown) probe.Q[QFaceDown].Add("face-down position but code given", where, () => Excerpt(i - 2, i + 1));
                    }
                    break;
                }
                case 61: // MSG_SUMMONED
                case 63: // MSG_SPSUMMONED
                case 65: // MSG_FLIPSUMMONED
                    pending.Clear();
                    break;
                case Msg.Chaining:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    r.U8(); r.U8(); r.U32();
                    r.U64();
                    int link = (int)r.U32();
                    while (chain.Count < link - 1) chain.Add(0);
                    if (link >= 1 && link <= chain.Count) chain[link - 1] = code; else chain.Add(code);
                    if (SummonNegators.Contains(code))
                        probe.Q[QNegated].Add(pending.Count > 0 ? "summon negator chained while a summon was pending" : "negator chained with no summon pending", where, () => Excerpt(i - 3, i + 1));
                    var info = cards.Get(code);
                    if (info == null || (info.Type & (CardType.Spell | CardType.Trap)) == 0) break;
                    if ((at.Location & 0x7f) != Location.SZone) break;
                    var place = (at.Controller, Location.SZone, at.Sequence);
                    var list = history.TryGetValue(place, out var l) ? l : new List<Touch>();
                    var last = list.Count > 0 ? list[^1] : (Touch?)null;
                    var beforeLast = list.Count > 1 ? list[^2] : (Touch?)null;
                    // Mark the place: a later Chaining with nothing between is a face-up card's later effect.
                    Touch(place, new Touch(i, "Chained", code, 0, at.Position, at.Position));
                    if (last is { Kind: "Chained" })
                    {
                        probe.Q[QFlip].Add("face-up card chained again (no Move or flip since its last Chaining): a later effect", where, () => Excerpt(i - 1, i));
                        break;
                    }
                    bool spell = (info.Type & CardType.Spell) != 0;
                    if (last == null)
                    {
                        if (spell) probe.Q[QHandSpell].Add("no Move from the hand before Chaining (unknown place)", where, () => Excerpt(i - 3, i + 1));
                        break;
                    }
                    var t = last.Value;
                    if (t.Kind == "MoveIn" && t.FromLoc == Location.Hand)
                    {
                        if (spell)
                        {
                            int moveAt = t.Index;
                            probe.Q[QHandSpell].Add("Move hand to zone before Chaining", where, () => Excerpt(moveAt - 1, i + 1));
                            int prev = i - 1;
                            while (prev > moveAt && ms[prev].Length > 0 && ms[prev][0] == Msg.Hint) prev--;
                            if (prev == moveAt) probe.Q[QHandSpell].Add("Move is the message right before Chaining", where, () => Excerpt(moveAt - 1, i + 1));
                            else probe.Q[QHandSpell].Add("other messages between the Move and the Chaining", where, () => Excerpt(moveAt - 1, i + 1));
                        }
                        break;
                    }
                    if (t.Kind == "PosChange" && IsFaceDown(t.PrevPosition) && !IsFaceDown(t.Position))
                    {
                        int flipAt = t.Index;
                        // Recent flip (this chain window): a set card activated.
                        if (i - flipAt <= 8)
                        {
                            probe.Q[QFlip].Add("set card: flip PosChange before Chaining", where, () => Excerpt(flipAt - 2, i + 1));
                            if (beforeLast is { } b && IsFaceDown(b.Position) && b.Kind != "MoveOut")
                                probe.Q[QFlip].Add("set card: face-down state shown before the flip", where, () => Excerpt(b.Index, b.Index));
                            else
                                probe.Q[QFlip].Add("set card: flip without a face-down state before it", where, () => Excerpt(flipAt - 4, i + 1));
                        }
                        else probe.Q[QFlip].Add("face-up card (flipped more than 8 messages before, no Chaining since): counted apart", where, () => Excerpt(flipAt - 1, i));
                        break;
                    }
                    if (IsFaceDown(t.Position) && t.Kind != "MoveOut")
                    {
                        int flip = Next(i + 1, x => x.Length > 9 && x[0] == Msg.PosChange && x[5] == at.Controller && (x[6] & 0x7f) == Location.SZone && x[7] == at.Sequence, 30);
                        probe.Q[QFlip].Add(flip >= 0 ? "set card: face-down at Chaining, flip after" : "set card: face-down at Chaining, no flip seen", where,
                            () => Excerpt(i - 2, flip >= 0 ? flip + 1 : i + 2));
                        break;
                    }
                    probe.Q[QFlip].Add("face-up card already on the field: a later effect", where, () => Excerpt(i - 1, i));
                    break;
                }
                case Msg.ChainSolving:
                {
                    int link = m.Length > 1 ? m[1] : 0;
                    resolving = link >= 1 && link <= chain.Count ? chain[link - 1] : 0;
                    break;
                }
                case Msg.ChainSolved:
                    resolving = 0;
                    break;
                case Msg.ChainEnd:
                    chain.Clear();
                    resolving = 0;
                    break;
                case Msg.Damage:
                case Msg.PayLpCost:
                case Msg.Recover:
                {
                    int p = r.U8();
                    int amount = (int)r.U32();
                    if (p > 1) break;
                    lp[p] += m[0] == Msg.Recover ? amount : -amount;
                    if (lp[p] < 0) lp[p] = 0;
                    if (m[0] == Msg.Damage)
                    {
                        int up = Next(i + 1, x => x.Length > 1 && x[0] == Msg.LpUpdate && x[1] == p, 2);
                        if (up >= 0) probe.Q[QSetLp].Add("Damage followed by an LpUpdate", where, () => Excerpt(i - 1, up + 1));
                    }
                    break;
                }
                case Msg.LpUpdate:
                {
                    int p = r.U8();
                    int value = (int)r.U32();
                    if (p > 1) break;
                    if (value == lp[p])
                    {
                        probe.Q[QSetLp].Add("LpUpdate equal to tracked LP", where, () => Excerpt(i - 2, i + 1));
                        break;
                    }
                    bool damage = false;
                    for (int k = Math.Max(0, i - 3); k <= Math.Min(ms.Count - 1, i + 3); k++)
                        if (k != i && ms[k].Length > 1 && ms[k][0] == Msg.Damage && ms[k][1] == p) damage = true;
                    uint by = resolving;
                    int before = lp[p];
                    probe.Q[QSetLp].Add(damage ? "LP set, Damage beside it" : "LP set, no Damage around it", where, () =>
                    {
                        var lines = Excerpt(i - 3, i + 1);
                        lines.Add($"(tracked LP of player {p} before: {before}; resolving: {Name(by, cards)})");
                        return lines;
                    });
                    lp[p] = value;
                    break;
                }
            }
        }
    }

    private static uint ChainCode(byte[] m) => BitConverter.ToUInt32(m, 1);
    private static bool IsField(uint loc) => (loc & Location.Overlay) == 0 && ((loc & 0x7f) == Location.MZone || (loc & 0x7f) == Location.SZone);
    private static bool IsFaceDown(uint pos) => (pos & (Position.FaceDownAttack | Position.FaceDownDefense)) != 0;

    private static string Name(uint code, ICardDataProvider cards) => code == 0 ? "code 0" : $"{cards.Get(code)?.Name ?? "?"} ({code})";

    private static string Place(CardRef c) => $"p{c.Controller} {Location.Name(c.Location)}{((c.Location & Location.Overlay) != 0 ? " (material)" : "")} #{c.Sequence} pos 0x{c.Position:x}";

    /// <summary>One message as a line, or null for messages the probe doesn't show (hints, prompts, data updates).</summary>
    internal static string? Format(byte[] m, ICardDataProvider cards)
    {
        if (m.Length == 0) return null;
        var r = new MessageReader(m, 1);
        try
        {
            switch (m[0])
            {
                case Msg.NewTurn: return $"NewTurn player {m[1]}";
                case Msg.NewPhase: return $"NewPhase 0x{r.U16():x}";
                case Msg.TagSwap: return $"TagSwap team {m[1]}";
                case Msg.Draw: { int p = r.U8(); uint n = r.U32(); return $"Draw player {p} x{n}"; }
                case Msg.Move:
                {
                    uint code = r.U32();
                    var from = r.LocInfo(code);
                    var to = r.LocInfo(code);
                    uint reason = r.AtEnd ? 0 : r.U32();
                    return $"Move {Name(code, cards)}: {Place(from)} -> {Place(to)} reason 0x{reason:x}";
                }
                case Msg.Set: { uint code = r.U32(); return $"Set {Name(code, cards)} at {Place(r.LocInfo(code))}"; }
                case Msg.PosChange:
                {
                    uint code = r.U32();
                    int c = r.U8(); uint loc = r.U8(), seq = r.U8(), prev = r.U8(), pos = r.U8();
                    return $"PosChange {Name(code, cards)} at p{c} {Location.Name(loc)} #{seq}: 0x{prev:x} -> 0x{pos:x}";
                }
                case Msg.Summoning: case Msg.SpSummoning: case Msg.FlipSummoning:
                {
                    uint code = r.U32();
                    string kind = m[0] == Msg.Summoning ? "Summoning" : m[0] == Msg.SpSummoning ? "SpSummoning" : "FlipSummoning";
                    return $"{kind} {Name(code, cards)} at {Place(r.LocInfo(code))}";
                }
                case 61: return "Summoned";
                case 63: return "SpSummoned";
                case 65: return "FlipSummoned";
                case Msg.Chaining:
                {
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    r.U8(); r.U8(); r.U32(); r.U64();
                    return $"Chaining {Name(code, cards)} at {Place(at)} link {r.U32()}";
                }
                case Msg.ChainSolving: return $"ChainSolving link {m[1]}";
                case Msg.ChainSolved: return $"ChainSolved link {m[1]}";
                case Msg.ChainEnd: return "ChainEnd";
                case Msg.ChainNegated: return $"ChainNegated link {m[1]}";
                case Msg.ChainDisabled: return $"ChainDisabled link {m[1]}";
                case Msg.Damage: { int p = r.U8(); return $"Damage player {p} {r.U32()}"; }
                case Msg.Recover: { int p = r.U8(); return $"Recover player {p} {r.U32()}"; }
                case Msg.PayLpCost: { int p = r.U8(); return $"PayLpCost player {p} {r.U32()}"; }
                case Msg.LpUpdate: { int p = r.U8(); return $"LpUpdate player {p} -> {r.U32()}"; }
                case Msg.Attack: { var a = r.LocInfo(0); var t = r.LocInfo(0); return $"Attack {Place(a)} -> {(t.Location == 0 ? "direct" : Place(t))}"; }
                case Msg.Win: return $"Win {m[1]}";
                default: return null;
            }
        }
        catch (Exception) { return $"msg {m[0]} (unreadable)"; }
    }
}

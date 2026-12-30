using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using CareerContext = Ygo.Engine.Campaign.DuelContext;
using M = Ygo.Harness.CareerTest.M;

namespace Ygo.Harness;

/// <summary>
/// `--secrets-test [--break step,...]`: the duel secrets (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.4). Ten steps on built duels
/// and scratch saves; `--break` feeds a step the broken rule's expectation, and the run must then fail on that step.
/// </summary>
public static class SecretsTest
{
    /// <summary>The steps `--break` can feed a broken rule's expectation (that step must then fail).</summary>
    public static readonly string[] Breaks = { "data", "grammar", "edges", "once", "losses", "keepsake", "save", "listing", "triggers", "guard" };

    internal const uint MysticalElf = 15025844;
    /// <summary>Celtic Guardian, a card that is nobody's signature: the near misses' finisher; and a monster bigger than Gearfried.</summary>
    private const uint OtherFinisher = 91152256, BlueEyes = 89631139;

    /// <summary>Section 2's table: id, name, need, tag, pays, find.</summary>
    internal static readonly (string id, string name, string need, bool tag, string pays, string find)[] Table =
    {
        ("second-cup", "Second Cup", "won lostrun>=1", true, "scene:gus-second-cup", "most"),
        ("plain-truth", "Plain Truth", "won monsters>=5 monsters==normalmon extrakinds==0", false, "poster:plain-truth", "curious"),
        ("fortress", "Fortress Patience", "won vs:old-gus attacks==0", false, "scene:gus-patience", "few"),
        ("keychain", "The Keychain", "won vs:vera finisher:sig:vera", false, "poster:keychain scene:vera-keychain", "curious"),
        ("patience-weapon", "Patience Is a Weapon", "won finisher:sig:hollis", false, "scene:hollis-patience", "curious"),
        ("exact-change", "Exact Change", "won exact==1 lasthit<=1000 theirs==0", false, "poster:exact-change", "curious"),
        ("one-to-spare", "One to Spare", "won endlp==1", false, "title:one-to-spare", "few"),
        ("stubborn", "Stubborn", "won lostrun>=5", true, "scene:vera-stubborn title:stubborn", "curious"),
        ("thousand-cuts", "Thousand Cuts", "won bighit<=500 dealt>=8000", false, "title:thousand-cuts", "few"),
        ("first-page", "The First Page", "won vs:old-gus seen:gift-ines", false, "scene:gus-2005", "curious"),
        ("sixty-cards", "Sixty Cards", "won vs:ines decksize==60 found:first-page", false, "scene:ines-2005 poster:first-page", "curious"),
        ("last-line", "The Last Line", "won tag vs:ines partner:goat-control found:sixty-cards", true, "keepsake:15025844:super scene:ines-last-line", "few"),
        ("four-hours", "Four Hours", "won vs:goat-control turns>=30", false, "scene:wren-four-hours title:four-hours", "few"),
        ("overkill", "Overkill", "won bighit>=20000", false, "tokens:1", "few"),
    };

    /// <summary>The spec's text: column (SECRETS-SPEC-2026-12-01.md 3.2), unchanged by R1.</summary>
    private static readonly (string id, string text)[] TextTable =
    {
        ("second-cup", "Win a match whose last result was your loss"),
        ("plain-truth", "Win after playing five monsters, every one a Normal Monster"),
        ("fortress", "Beat Gus without declaring a single attack"),
        ("keychain", "Beat Vera with her own Gearfried the Swordmaster"),
        ("patience-weapon", "Win with Wave-Motion Cannon's damage"),
        ("exact-change", "Win with a last hit of 1,000 or less that matched their LP"),
        ("one-to-spare", "Win with exactly 1 LP left"),
        ("stubborn", "Win a match after losing it five times in a row"),
        ("thousand-cuts", "Win after dealing 8,000 damage with no hit over 500"),
        ("first-page", "Beat Gus after you've beaten Ines"),
        ("sixty-cards", "Beat Ines with a sixty-card deck"),
        ("last-line", "With Wren as your partner, beat Ines and Gus"),
        ("four-hours", "Beat Shepherd Wren in a duel of 30 turns or more"),
        ("overkill", "Win after landing one hit of 20,000 damage or more"),
    };

    private static readonly (string id, string text)[] TitleTable =
        { ("one-to-spare", "One to Spare"), ("stubborn", "Stubborn"), ("thousand-cuts", "Thousand Cuts"), ("four-hours", "Four Hours") };

    private static readonly (string id, string title, string tagline, string ink)[] PosterTable =
    {
        ("plain-truth", "Plain Truth", "No tricks. Just the cards.", "#8A8A80"),
        ("exact-change", "Exact Change", "Paid to the point. Some folks keep one back.", "#C8A24A"),
        ("keychain", "The Keychain", "Her sword, your swing", "#B8432F"),
        ("first-page", "The First Page", "Kept in pencil", "#5A6F8A"),
    };

    private static readonly string[] HintIds = { "plain-truth", "exact-change", "one-to-spare", "stubborn", "thousand-cuts", "first-page" };

    /// <summary>
    /// The shop's lines as they were numbered before the secrets (ef9944c: shop.txt, then shop-hours.txt merged): per hook, four hex
    /// digits a line (<see cref="LineHash"/>), "shopline:&lt;hook&gt;#0" first. Every save made so far holds those keys, so each must go on
    /// naming its line. Never insert here or re-order: a reworded line gets its new four digits (the failure prints them), and a new
    /// line isn't listed at all.
    /// </summary>
    private static readonly (string hook, string lines)[] HeardRecord =
    {
        ("footer", "1f551992bab676b9382cc5fadf6f2aac9e9d86214dbe37ec2e140cbca8a2079690e3487b21f918d1f1038941c8a716a2dc609edee69c2e6da711479a"
            + "27eb75b6d1daeeed360aa0d180c7a06b53e2e25548a372b4c6c368ff9ac698ac858dc20c344dccf9f79fd39117eae1b78c6afffb36968382b584c216"
            + "91df4ac8ecc01591b11f5408561daa19883393cfb92bacfa442bd44a13263b24c9e9ceb01363a0fcc4ad8535043aeebff89ba9c65a8790f548704faa"
            + "8856fa27f693699a140d740c59e98a51b931ec9a73046111f7f26c78"),
        ("kit-hello", "704e"),
        ("pull:ultra", "7d73e52900fe"),
        ("pull:secret", "b0b719d14b84"),
        ("pull:ultimate", "8445"),
        ("pull:collectors", "a265"),
        ("pull:ghost", "8121095f"),
        ("pull:quarter-century", "cd0b"),
        ("pull:starlight", "b0617a37"),
        ("pull:opponent", "918e8360513feb6264082df587b28ce1f55f"),
        ("pull:opponent:old-gus", "3652"),
        ("pull:opponent:vera", "37b1"),
        ("pull:opponent:hollis", "2f0a"),
        ("pull:opponent:tink", "b72c"),
        ("pull:recipe", "a6ff1774"),
        ("pull:deck", "05ef29b5"),
        ("prize-pull", "eb520759"),
        ("arrival:2005", "be30"),
        ("arrival:2011", "b874"),
        ("arrival:2015", "7074"),
        ("arrival:2019", "abae"),
        ("arrival:2023", "77a0"),
        ("arrival:2026", "41fd"),
        ("arrival", "5ca2430c1221"),
        ("shelf:Beginner Circuit", "74b1"),
        ("shelf:Rookie Cup", "c621"),
        ("shelf:Town Tournament", "6435"),
        ("shelf:Regional Qualifier", "98fb"),
        ("shelf:Underdog Open", "4688"),
        ("shelf:Trap Masters Cup", "246e"),
        ("shelf:Small Engines Invitational", "b79e"),
        ("shelf:Synchro Dawn Classic", "c187"),
        ("shelf:Xyz and Link Regionals", "2804"),
        ("shelf:Link Age Open", "d92f"),
        ("shelf:Golden Age Championship", "760d"),
        ("shelf:Control Kings Cup", "0b3b"),
        ("shelf:Hybrid Engines Invitational", "4f89"),
        ("shelf:Expert Series: Shadows and Storms", "d7a2"),
        ("shelf:Expert Series: Rituals and Fire", "98d4"),
        ("shelf:Expert Series: The New Wave", "919b"),
        ("shelf:Expert Series: Fall Format", "7f7f"),
        ("shelf:Master League: Link Wars", "d63d"),
        ("shelf:Master League: Graveyard Kings", "230a"),
        ("shelf:Master League: Houston 2026", "1cf0"),
        ("shelf:Master League: October 2026", "dcac"),
        ("shelf:Tier 0 Gauntlet", "cb8c"),
        ("back-shelves", "d330"),
        ("box", "b0df51482845"),
        ("box-best", "8830"),
        ("odds", "8cbe2b70"),
        ("dayturn", "e5e7d2fc987faf418149ea7869332280539ccfe19ba498f6c5ad43f20da5293ed0d5d99a76c3d8f8fff6"),
        ("slotturn", "1ac27fd274df8a1982d8613bc6fc31ec998b55bee5987c76"),
        ("lastcall:one-short", "779aa973bfd1"),
        ("lastcall:box-end", "575a5e74abd1"),
        ("lastcall:bag", "d8885c8ed49d"),
        ("lastcall:binder", "c7a9b6e3b683"),
        ("lastcall:last-tp", "c6d8fb059cb9"),
        ("overtime", "628cd72451ea"),
        ("weekend:enter", "63f06649e05a"),
        ("weekend:cut", "5e9531d348d3"),
        ("weekend:board", "56ed2c669d84"),
    };

    /// <summary>The same for the 21 footers the secrets brought, "shopline:footer+#0" first (shop.txt's numbered:). New ones go after them.</summary>
    private const string LateRecord = "63b8b34f6ba187e34aff4e46ff759d9c1ee8e1cd35f705cdd6ac21bc2b99c701d62e4da62b38bfa4dcce";

    public static int Run(string root, string[] args) =>
        Run(SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB")), root, args);

    public static int Run(ICardDataProvider cards, string root, string[]? args = null)
    {
        var broken = new HashSet<string>();
        for (int i = 0; args != null && i + 1 < args.Length; i++)
            if (args[i] == "--break") foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
        var unknown = broken.Where(b => !Breaks.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown step(s) {string.Join(", ", unknown)} (known: {string.Join(", ", Breaks)})"); return 2; }
        bool Br(string name) => broken.Contains(name);
        int failures = 0, passed = 0;
        var failed = new List<string>();
        string step = "";
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            if (ok) passed++; else { failures++; failed.Add(step); }
        }
        Console.WriteLine("\nThe secrets (SECRETS-R1-SPEC 3.4):");
        if (broken.Count > 0) Console.WriteLine($"  --secrets-test with the broken rule's expectation for: {string.Join(", ", broken)} (those steps must FAIL)");
        var scratch = Path.Combine(Path.GetTempPath(), "ygo-secrets-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(scratch);
        try
        {
            Env? env = null;
            step = "data";
            try { env = new Env(root, cards, scratch); }
            catch (Exception ex) { Check($"the campaign and the card data load ({ex.GetType().Name}: {ex.Message})", false); }
            if (env != null)
            {
                var steps = new (string name, Action run)[]
                {
                    ("data", () => Step1Data(Check, Br, env)),
                    ("grammar", () => Step2Grammar(Check, Br, env)),
                    ("edges", () => Step3Edges(Check, Br, env)),
                    ("once", () => Step4Once(Check, Br, env)),
                    ("losses", () => Step5Losses(Check, Br, env)),
                    ("keepsake", () => Step6Keepsake(Check, Br, env)),
                    ("save", () => Step7Save(Check, Br, env)),
                    ("listing", () => Step8Listing(Check, Br, env)),
                    ("triggers", () => Step9Triggers(Check, Br, env)),
                    ("guard", () => Step10Guard(Check, Br, env)),
                };
                foreach (var (name, run) in steps)
                {
                    step = name;
                    // A step that throws is one failure, and the rest still run.
                    try { run(); }
                    catch (Exception ex) { Check($"step {name} ran to its end (it threw {ex.GetType().Name}: {ex.Message})", false); }
                }
            }
        }
        finally
        {
            try { Directory.Delete(scratch, recursive: true); } catch { }
        }
        var byStep = failed.GroupBy(f => f).Select(g => $"{g.Key} {g.Count()}").ToList();
        Console.WriteLine(failures == 0 ? $"\nAll {passed} secrets checks passed."
            : $"\n{failures} secrets check(s) failed ({passed} passed); by step: {string.Join(", ", byStep)}.");
        return failures == 0 ? 0 : 1;
    }

    // ---------------- shared helpers (Arbitrage.Secrets.cs uses them too) ----------------

    /// <summary>The campaign as the app loads it, with the secrets' facts bound to real card unlocks.</summary>
    internal sealed class Env
    {
        public readonly string Root, Scratch, Text;
        public readonly ICardDataProvider Cards;
        public readonly CalendarTest.Env Camp;
        public readonly CardUnlocks Unlocks;
        public readonly Story Story;
        /// <summary>The shipped data; <see cref="Listed"/> is the same file with its hidden entries cut out.</summary>
        public readonly Accomplishments Data, Listed;
        public readonly IReadOnlyList<(string id, Func<Profile, (DuelStats stats, CareerContext context)> make)> Duels;
        private int _saves;

        public Env(string root, ICardDataProvider cards, string scratch)
        {
            Root = root;
            Cards = cards;
            Scratch = scratch;
            Camp = new CalendarTest.Env(root, cards) { Scratch = scratch };
            Unlocks = UnlocksOf(cards, root, Camp.Printings, Camp.Catalog, Camp.Roster, Camp.Circuits);
            Story = Story.Load(Path.Combine(root, "campaign", "story.txt"));
            Text = File.ReadAllText(Path.Combine(root, "campaign", Accomplishments.FileName));
            Data = Parse(Text);
            Listed = Parse(WithoutHidden(Text));
            Duels = Fixtures(cards, Unlocks.SignatureOf);
        }

        public bool SceneExists(string id) => Story.Scenes.Any(s => s.Id == id);

        public Accomplishments Parse(string text)
        {
            var data = Accomplishments.Parse(text, SceneExists);
            data.Facts = FactsOf(Unlocks, Cards);
            return data;
        }

        public string Save(Profile p)
        {
            var path = Path.Combine(Scratch, $"save-{++_saves}.txt");
            p.Save(path, backup: false);
            var text = File.ReadAllText(path);
            File.Delete(path);
            return text;
        }

        public Profile Load(string text)
        {
            var path = Path.Combine(Scratch, $"save-{++_saves}.txt");
            File.WriteAllText(path, text);
            var p = Profile.Load(path)!;
            File.Delete(path);
            return p;
        }

        public Profile Reload(Profile p) => Load(Save(p));

        /// <summary>One result of <paramref name="id"/>'s built duel on this save.</summary>
        public CareerResult Meet(Profile p, string id, Accomplishments? data = null)
        {
            var (stats, context) = Duels.First(d => d.id == id).make(p);
            return (data ?? Data).AfterDuel(p, stats, context);
        }
    }

    internal static CardUnlocks UnlocksOf(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, IEnumerable<Personality> roster, Circuits circuits)
    {
        var files = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck? LoadDeck(string name) { if (!files.TryGetValue(name, out var f)) return null; var d = Deck.LoadYdk(f); d.Name = name; return d; }
        return new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), LoadDeck, catalog);
    }

    /// <summary>The facts as the app binds them (3.2, 3.5): the signature, the base code, the keepsake with no slab.</summary>
    internal static SecretFacts FactsOf(CardUnlocks unlocks, ICardDataProvider cards) => new SecretFacts
    {
        SignatureOf = unlocks.SignatureOf,
        BaseCode = c => Banlist.BaseCode(c, cards),
        GiveKeepsake = (p, code, rarity, id) => unlocks.GiveKeepsake(p, code, rarity, 0, id),
    };

    /// <summary>accomplishments.txt with every hidden entry's block cut out (titles and posters stay).</summary>
    internal static string WithoutHidden(string text)
    {
        var kept = new List<string>();
        var block = new List<string>();
        void Flush()
        {
            if (!block.Any(l => l.StartsWith("hidden:", StringComparison.Ordinal))) kept.AddRange(block);
            block.Clear();
        }
        foreach (var line in text.Replace("\r", "").Split('\n'))
        {
            if (Regex.IsMatch(line, @"^(acc|title|poster|rule):") || line.Length == 0) Flush();
            block.Add(line);
        }
        Flush();
        return string.Join("\n", kept);
    }

    /// <summary>A won one-on-one duel's stats from scripted core messages (its tally watched too).</summary>
    private static DuelStats Scripted(ICardDataProvider cards, params byte[][] messages) => Scripted(cards, null, messages);

    /// <summary>The same for a tag duel when <paramref name="youActive"/> is given (false: your partner is playing).</summary>
    private static DuelStats Scripted(ICardDataProvider cards, Func<bool>? youActive, params byte[][] messages)
    {
        var tally = new DuelTally(cards, 0);
        var stats = new DuelStats(tally, cards, youActive);
        foreach (var m in new[] { M.NewTurn(0), M.NewPhase(Phase.Main1) }.Concat(messages)) { tally.Observe(m); stats.Observe(m); }
        tally.FirstPlayer = 0;
        tally.Turns = 10;
        tally.Winner = 0;
        return stats;
    }

    /// <summary>A plain win that meets no accomplishment, secret or listed: three attacks and 100 damage taken.</summary>
    private static DuelStats Plain(ICardDataProvider cards, bool tag = false)
    {
        var s = CareerTest.Blank(cards, tag);
        s.Attacks = 3;
        s.Tally.DamageTaken = 100;
        s.LowestLpDamage = 7900;
        return s;
    }

    private static CareerContext Won(string opponent, int run = 0, bool tag = false, string partner = "", int deck = 40)
    {
        var c = CareerTest.Ctx(mode: tag ? CareerMode.Tag : CareerMode.Circuit, tag: tag, opponent: opponent, partner: partner,
            main: Enumerable.Repeat(MysticalElf, deck).ToList());
        c.LostRun = run;
        return c;
    }

    private const int DamageStepStart = 113, Battle = 111, SwapPlaces = 55;   // the core's messages Msg has no names for

    /// <summary>A monster (or a face-up card in the Spell/Trap Zone) already on a side's field.</summary>
    private static byte[] Place(uint code, int c, uint seq, uint loc = Location.MZone) => M.Move(code, c, Location.Hand, 0, M.FD, c, loc, seq, M.FU, 0);

    /// <summary>
    /// A battle as the core sends it: the attack, what chains to it, the damage step, the damage calculation (MSG_BATTLE), the damage
    /// and the step's end. <paramref name="target"/> -1: a direct attack. <paramref name="after"/>: chained after the calculation.
    /// </summary>
    private static IEnumerable<byte[]> Fight(int c, uint seq, int target, int loser, int damage, IEnumerable<byte[]>? before = null, IEnumerable<byte[]>? after = null)
    {
        int tc = target < 0 ? 0 : 1 - c;
        uint tloc = target < 0 ? 0 : Location.MZone, tseq = target < 0 ? 0 : (uint)target;
        yield return M.Attack(c, seq, tc, tloc, tseq);
        foreach (var m in before ?? Enumerable.Empty<byte[]>()) yield return m;
        yield return M.Done((byte)DamageStepStart);
        yield return new CareerTest.W((byte)Battle).Loc(c, Location.MZone, seq, M.FU).U32(0).U32(0).U8(0)
            .Loc(tc, tloc, tseq, target < 0 ? 0 : M.FU).U32(0).U32(0).U8(0).B;
        if (damage > 0) yield return M.Damage(loser, damage);
        foreach (var m in after ?? Enumerable.Empty<byte[]>()) yield return m;
        yield return M.StepEnd();
    }

    /// <summary>A chain of effects from the Spell/Trap Zone, link 1 first; each does its messages as it resolves, the last link first.</summary>
    private static IEnumerable<byte[]> Chained(params (uint code, int c, byte[][] does)[] links)
    {
        for (int i = 0; i < links.Length; i++) yield return M.Chain(links[i].code, links[i].c, Location.SZone, (uint)i, M.FU, i + 1);
        for (int i = links.Length; i >= 1; i--)
        {
            yield return M.Solving(i);
            foreach (var m in links[i - 1].does) yield return m;
            yield return M.Solved(i);
        }
        yield return M.ChainEnd();
    }

    private static byte[][] Hits(params int[] damage) => damage.Select(d => M.Damage(1, d)).ToArray();

    /// <summary>A quiet win (hits of 900 or less, a new turn, then the end) finished by your monster's direct attack or your card's effect.</summary>
    private static DuelStats Ended(ICardDataProvider cards, uint code, bool battle) => Scripted(cards,
        Enumerable.Repeat(M.Damage(1, 900), 8).Prepend(M.Damage(0, 100)).Append(M.NewTurn(1)).Append(M.NewTurn(0))
            .Concat(battle ? Fight(0, 2, -1, 1, 2600).Prepend(Place(code, 0, 2)) : Chained((code, 0, Hits(2600)))).ToArray());

    private static void MarkFound(Profile p, string id)
    {
        if (!p.Career.Earned.TryGetValue(id, out var rec)) p.Career.Earned[id] = new AccRecord { Id = id, Times = 1, First = "2026-12-01" };
        else if (rec.Times == 0) rec.Times = 1;
    }

    /// <summary>One built duel per secret that meets it (the spec's section 2 order); Arbitrage.Secrets reads them.</summary>
    internal static IReadOnlyList<(string id, Func<Profile, (DuelStats stats, CareerContext context)> make)> Fixtures(ICardDataProvider cards, string root)
    {
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var circuits = Circuits.Load(Path.Combine(root, "campaign", "circuits.txt"), roster);
        var printings = PrintingIndex.Load(Path.Combine(root, "unity", "Assets", "StreamingAssets", "printings.bin"));
        return Fixtures(cards, UnlocksOf(cards, root, printings, new PackCatalog(printings, cards), roster, circuits).SignatureOf);
    }

    /// <summary>
    /// The same, with the signatures given. A fixture first puts on the save what its condition reads there (a scene seen, an earlier
    /// secret found), then returns new stats and a new context: one duel, counted once.
    /// </summary>
    internal static IReadOnlyList<(string id, Func<Profile, (DuelStats stats, CareerContext context)> make)> Fixtures(ICardDataProvider cards, Func<string, uint> signatureOf)
    {
        DuelStats With(Action<DuelStats> set, bool tag = false) { var s = Plain(cards, tag); set(s); return s; }
        return new (string id, Func<Profile, (DuelStats stats, CareerContext context)> make)[]
        {
            ("second-cup", _ => (Plain(cards), Won("ryo", run: 1))),
            ("plain-truth", _ => (With(s => s.Monsters = s.NormalMonsters = 5), Won("ryo"))),
            ("fortress", _ => (With(s => s.Attacks = 0), Won("old-gus"))),
            ("keychain", _ => (Ended(cards, signatureOf("vera"), battle: true), Won("vera"))),
            ("patience-weapon", _ => (Ended(cards, signatureOf("hollis"), battle: false), Won("ryo"))),
            ("exact-change", _ => (Scripted(cards, Enumerable.Repeat(M.Damage(1, 900), 8).Prepend(M.Damage(0, 100)).Append(M.NewTurn(1)).Append(M.NewTurn(0))
                .Append(M.Damage(1, 800)).ToArray()), Won("ryo"))),
            ("one-to-spare", _ => (Scripted(cards, M.Damage(0, 7999)), Won("ryo"))),
            ("stubborn", _ => (Plain(cards), Won("ryo", run: 5))),
            ("thousand-cuts", _ => (With(s => { s.Tally.BiggestHit = 500; s.Dealt = 8000; }), Won("ryo"))),
            ("first-page", p => { p.Seen.Add("gift-ines"); return (Plain(cards), Won("old-gus")); }),
            ("sixty-cards", p => { MarkFound(p, "first-page"); return (Plain(cards), Won("ines", deck: 60)); }),
            ("last-line", p => { MarkFound(p, "sixty-cards"); return (Plain(cards, tag: true), Won("ines", tag: true, partner: "goat-control")); }),
            ("four-hours", _ => (With(s => s.Tally.Turns = 30), Won("goat-control"))),
            ("overkill", _ => (With(s => { s.Tally.BiggestHit = 20000; s.Dealt = 20000; }), Won("ryo"))),
        };
    }

    private static string Ids(IEnumerable<AccEarned> list) => string.Join(", ", list.Select(e => e.Def.Id));
    private static string Short(IReadOnlyCollection<string> bad, int n = 6) => bad.Count == 0 ? "" : ": " + string.Join("; ", bad.Take(n));

    // ---------------- 1. data ----------------

    private static void Step1Data(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 1. The data (section 2, 3.3):");
        var data = env.Data;
        var hidden = Secrets.All(data);
        Check($"accomplishments.txt parses with 0 problems{Short(data.Problems.ToList())}", data.Problems.Count == 0);
        int want = Br("data") ? 15 : 14;
        Check($"{hidden.Count} secrets (want {want}), in the spec's order", hidden.Count == want && hidden.Select(d => d.Id).SequenceEqual(Table.Select(t => t.id)));
        var bad = new List<string>();
        foreach (var t in Table)
        {
            var d = data.Find(t.id);
            if (d == null) { bad.Add($"{t.id} missing"); continue; }
            void Same(string what, string got, string wanted) { if (got != wanted) bad.Add($"{t.id} {what} \"{got}\" (want \"{wanted}\")"); }
            Same("scope", d.Scope.ToString(), "Duel");
            Same("name", d.Name, t.name);
            Same("need", string.Join(" ", d.Need), t.need);
            Same("tag", d.Tag.ToString(), t.tag.ToString());
            Same("pays", d.Pays.Count == 1 ? string.Join(" ", d.Pays[0]) : d.Pays.Count + " groups", t.pays);
            Same("find", d.Find, t.find);
            if (d.HiddenHint.Length == 0 || d.HiddenWhere.Length == 0) bad.Add($"{t.id} has no note or place");
        }
        Check($"each of the 14 has the spec's scope, name, need, tag, pays and find{Short(bad)}", bad.Count == 0);
        var worded = TextTable.Select(t => (t.id, want: t.text + (Br("data") && t.id == "overkill" ? "." : ""), got: data.Find(t.id)?.Text ?? "")).Where(t => t.got != t.want)
            .Select(t => $"{t.id} \"{t.got}\" (want \"{t.want}\")").ToList();
        Check($"each of the 14 text: lines is the spec's{Short(worded)}", worded.Count == 0 && TextTable.Select(t => t.id).SequenceEqual(Table.Select(t => t.id)));
        Check("none pays or repeats DP", hidden.All(d => d.Repeat.Count == 0 && !d.Pays.Any(g => g.Any(r => r.Kind == "dp"))));

        var paidTitles = hidden.SelectMany(d => d.Pays.SelectMany(g => g)).Where(r => r.Kind == "title").Select(r => r.Id).ToHashSet();
        var paidPosters = hidden.SelectMany(d => d.Pays.SelectMany(g => g)).Where(r => r.Kind == "poster").Select(r => r.Id).ToHashSet();
        Check($"the 4 titles ({string.Join(", ", paidTitles)}), by id and words",
            paidTitles.SetEquals(TitleTable.Select(t => t.id)) && TitleTable.All(t => data.Titles.Count(x => x.Id == t.id && x.Text == t.text) == 1));
        Check($"the 4 posters ({string.Join(", ", paidPosters)}), by title, tagline and ink, no card",
            paidPosters.SetEquals(PosterTable.Select(t => t.id))
            && PosterTable.All(t => data.Posters.Count(x => x.Id == t.id && x.Title == t.title && x.Tagline == t.tagline && x.Ink == t.ink && x.Card == 0) == 1));

        var people = env.Camp.Roster.Select(r => r.Id).ToHashSet();
        var refs = new List<string>();
        foreach (var d in hidden)
        {
            foreach (var check in d.Need)
            {
                int colon = check.IndexOf(':');
                if (colon < 0) continue;
                string word = check.Substring(0, colon), arg = check.Substring(colon + 1);
                foreach (var id in arg.Split(','))
                    if (word is "vs" or "partner" && !people.Contains(id)) refs.Add($"{d.Id}: no character {id}");
                    else if (word == "seen" && !env.SceneExists(id)) refs.Add($"{d.Id}: no scene {id}");
                    else if (word == "found" && data.Find(id)?.Hidden != true) refs.Add($"{d.Id}: no secret {id}");
                    else if (word == "finisher" && id.StartsWith("sig:") && (!people.Contains(id.Substring(4)) || env.Unlocks.SignatureOf(id.Substring(4)) == 0)) refs.Add($"{d.Id}: no signature for {id}");
            }
            foreach (var r in d.Pays.SelectMany(g => g))
            {
                if (r.Kind == "scene" && env.Story.Scenes.FirstOrDefault(s => s.Id == r.Id)?.Trigger != "accomplish:" + d.Id) refs.Add($"{d.Id}: scene {r.Id} isn't on accomplish:{d.Id}");
                if (r.Kind == "keepsake" && (env.Cards.Get(r.Code) == null || !env.Camp.Printings.Of(r.Code, 0).Any(x => x.Rarity == r.Rarity))) refs.Add($"{d.Id}: {r.Code} has no {r.Rarity} printing");
            }
        }
        Check($"every character, signature, scene, secret and printing it names is there, each scene: reward on its own accomplish:{Short(refs)}", refs.Count == 0);

        // The hints, over shop.txt and the pools merged into it.
        var campaign = Path.Combine(env.Root, "campaign");
        var shopText = File.ReadAllText(Path.Combine(campaign, "shop.txt"));
        var voice = ShopVoice.Parse(shopText);
        voice.Merge(ShopVoice.Parse(File.ReadAllText(Path.Combine(campaign, "shop-hours.txt"))));
        var hints = voice.SecretPools.Where(p => p.hint.Length > 0).ToList();
        var named = voice.SecretPools.SelectMany(p => p.found.Concat(p.unfound).Append(p.hint)).Where(s => s.Length > 0).ToList();
        Check($"{hints.Count} hint pools, all footers: {string.Join(", ", hints.Select(h => h.hint))}; every id a secret's",
            hints.Count == 6 && hints.All(h => h.hook == "footer") && hints.Select(h => h.hint).OrderBy(s => s).SequenceEqual(HintIds.OrderBy(s => s))
            && named.All(id => data.Find(id)?.Hidden == true));
        var ids = env.Data.All.Where(d => d.Hidden).Select(d => d.Id).ToHashSet();
        var problems = ShopVoice.Parse(shopText + "\npool: footer\nhint: no-such-secret\nold-gus: Hm.\n")
            .Problems(env.Camp.Roster, env.Story.Scenes.Select(s => s.Id), env.Camp.Circuits, isSecret: ids.Contains)
            .Except(ShopVoice.Parse(shopText).Problems(env.Camp.Roster, env.Story.Scenes.Select(s => s.Id), env.Camp.Circuits, isSecret: ids.Contains)).ToList();
        Check($"a hint for an unknown secret is one problem{Short(problems)}", problems.Count == 1);

        // Plain: an any-time footer line, gated by nothing but its band. Hints: the most that can wait at once, whatever is found.
        var pools = FooterPools(shopText);
        var bands = env.Camp.Circuits.All.Select(c => c.Band).Distinct().ToList();
        var rows = new List<string>();
        bool rare = true;
        foreach (var band in bands)
        {
            bool In(FooterPool p) => p.Band.Length == 0 || (p.Band.EndsWith("+") ? bands.IndexOf(band) >= bands.IndexOf(p.Band.TrimEnd('+')) : p.Band == band);
            foreach (var mode in new[] { "era", "open" })
            {
                int plain = pools.Where(p => p.Free && In(p)).Sum(p => p.Count(mode));
                int most = 0;
                for (int bits = 0; bits < 1 << Table.Length; bits++)
                {
                    bool Got(string id) => (bits >> Array.FindIndex(Table, t => t.id == id) & 1) != 0;
                    most = Math.Max(most, pools.Where(p => p.Hint.Length > 0 && In(p) && !Got(p.Hint) && p.Found.All(Got) && !p.Unfound.Any(Got)).Sum(p => p.Count(mode)));
                }
                if (most == 0 || plain < 4 * most) rare = false;
                if (mode == "era") rows.Add($"{band} {most}:{plain}");
            }
        }
        Check($"in every band at most 1 hint line to 4 plain ones ({string.Join(", ", rows)})", rare && bands.Count > 0);

        // The numbers old saves know the lines by.
        var hoursText = File.ReadAllText(Path.Combine(campaign, "shop-hours.txt"));
        string Inserted(string text)
        {
            int at = text.IndexOf("\npool: footer\n", StringComparison.Ordinal);
            return text.Substring(0, at) + "\n\npool: footer\nold-gus: A line put in the middle of the file.\n" + text.Substring(at);
        }
        shopText = shopText.Replace("\r", "");
        hoursText = hoursText.Replace("\r", "");
        HeardNumbers(Check, env, Br("data") ? Inserted(shopText) : shopText, hoursText, out _);
        foreach (var (what, shop, hours) in new[] { ("shop.txt", Inserted(shopText), hoursText), ("shop-hours.txt", shopText, Inserted(hoursText)) })
        {
            HeardNumbers(null, env, shop, hours, out int moved);
            Check($"a footer put in the middle of {what} is caught ({moved} old numbers name another line)", moved > 0);
        }
    }

    /// <summary>A shop line's four digits in <see cref="HeardRecord"/>: FNV-1a over "speaker|text", digits and {packs} left out.</summary>
    private static string LineHash(string speaker, string text)
    {
        uint h = 2166136261;
        foreach (var b in System.Text.Encoding.UTF8.GetBytes(speaker + "|" + Regex.Replace(text.Replace("{packs}", ""), "[0-9]", ""))) h = unchecked((h ^ b) * 16777619);
        return ((h ^ (h >> 16)) & 0xffff).ToString("x4");
    }

    /// <summary>
    /// The heard keys against <see cref="HeardRecord"/>, through <see cref="ShopVoice.Pick"/> alone, so however the engine numbers
    /// its lines: each line of both files is picked on a save where its pool plays, and the key the pick adds is what names it. An
    /// old key names the line it always did, and a line the record doesn't have has a key no old save can hold.
    /// </summary>
    private static void HeardNumbers(Action<string, bool>? Check, Env env, string shopText, string hoursText, out int moved)
    {
        var circuits = env.Camp.Circuits;
        var known = new Dictionary<string, string>();
        foreach (var (hook, lines) in HeardRecord)
            for (int i = 0; i * 4 < lines.Length; i++) if (lines.Substring(i * 4, 4) != "----") known[$"shopline:{hook}#{i}"] = lines.Substring(i * 4, 4);
        var old = known.GroupBy(k => k.Key.Substring(0, k.Key.LastIndexOf('#'))).ToDictionary(g => g.Key, g => g.Select(k => k.Value).ToHashSet());

        var pools = VoicePools(shopText).Concat(VoicePools(hoursText)).ToList();
        int? day = null;
        string? slot = null;
        var found = new List<string>();
        ShopVoice Voice()
        {
            var v = ShopVoice.Parse(shopText);
            v.Merge(ShopVoice.Parse(hoursText));
            v.Weekday = () => day;
            v.Slot = () => slot;
            v.SecretFound = id => found.Contains(id);
            return v;
        }
        // A save where a pool plays: its scenes seen, its band reached, its day, part of the day and secrets.
        Profile Where(VoicePool pool, bool era)
        {
            var p = CareerTest.Fresh();
            p.EraLimited = era;
            p.Seen.Add("shop:" + ShopVoice.KitHello);
            foreach (var s in pool.After) p.Seen.Add(s);
            if (pool.Band.Length > 0)
                for (int c = 0; c < circuits.All.Count && circuits.All[c].Band != pool.Band.TrimEnd('+'); c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++) p.MatchWins[Profile.MatchKey(c, m)] = 1;
            day = pool.Day.Length > 0 ? GameCalendar.ParseWeekday(pool.Day) : null;
            slot = pool.Slot.Length > 0 ? pool.Slot : null;
            found = pool.Found;
            return p;
        }
        // Every unheard line a hook has on a save, with the key that marks it heard.
        List<(string key, VoiceLine line)> Hear(ShopVoice voice, string hook, Profile p)
        {
            var heard = new List<(string, VoiceLine)>();
            for (int i = 0; i < 2000; i++)
            {
                var before = p.Seen.ToHashSet();
                var line = voice.Pick(hook, p, circuits, new Dictionary<string, string>());
                var key = p.Seen.FirstOrDefault(s => !before.Contains(s) && s.StartsWith("shopline:", StringComparison.Ordinal));
                if (line == null || key == null) break;
                heard.Add((key, line));
            }
            return heard;
        }

        var voice = Voice();
        var names = new Dictionary<string, (string hash, string text)>();
        var twice = new HashSet<string>();
        var states = pools.Where(p => p.Lines.Any(l => l.speaker != "-")).GroupBy(p => p.State).Select(g => g.First()).ToList();
        foreach (var pool in states)
            foreach (bool era in new[] { true, false })
                foreach (var (key, line) in Hear(voice, pool.Hook, Where(pool, era)))
                {
                    var hash = LineHash(line.Speaker, line.Text);
                    if (names.TryGetValue(key, out var had) && had.hash != hash) twice.Add(key);
                    names[key] = (hash, line.Text);
                }
        string Cut(string t) => t.Length > 40 ? t.Substring(0, 40) + "..." : t;
        var wrong = known.Where(k => names.TryGetValue(k.Key, out var n) && n.hash != k.Value).Select(k => $"{k.Key} is now {names[k.Key].hash} \"{Cut(names[k.Key].text)}\"").ToList();
        var gone = known.Keys.Where(k => !names.ContainsKey(k)).ToList();
        moved = wrong.Count + gone.Count;
        if (Check == null) return;
        Check($"each of the {known.Count} lines saves already number (shopline:<hook>#<n>, both files) keeps its number: {wrong.Count} name another line, {gone.Count} name none; "
              + $"{twice.Count} keys name two lines{Short(wrong.Concat(gone).Concat(twice).ToList(), 3)}", moved == 0 && twice.Count == 0);

        // An old save that has heard every line there was: each line added since is still new to it.
        var added = pools.SelectMany(p => p.Lines.Where(l => l.speaker != "-").Select(l => (pool: p, l.speaker, l.text, l.mode, hash: LineHash(l.speaker, l.text))))
            .Where(l => !(old.TryGetValue("shopline:" + l.pool.Hook, out var set) && set.Contains(l.hash))).ToList();
        var dead = new List<string>();
        foreach (var line in added)
        {
            var p = Where(line.pool, line.mode == "era");
            foreach (var key in known.Keys) p.Seen.Add(key);
            if (!Hear(voice, line.pool.Hook, p).Any(x => LineHash(x.line.Speaker, x.line.Text) == line.hash)) dead.Add($"{line.speaker}: {Cut(line.text)}");
        }
        // The engine's own list of its keys agrees (ShopVoice.LineKeys), and the lines added since have numbers of their own.
        var listed = voice.LineKeys;
        var fresh = listed.Where(l => l.speaker != "-" && !(old.TryGetValue("shopline:" + l.hook, out var set) && set.Contains(LineHash(l.speaker, l.text)))).ToList();
        var strays = fresh.Where(l => known.ContainsKey(l.key) || !l.key.StartsWith("shopline:footer+#", StringComparison.Ordinal)).Select(l => $"{l.key} {Cut(l.text)}").ToList();
        var late = Enumerable.Range(0, LateRecord.Length / 4).Where(i => !listed.Any(l => l.key == $"shopline:footer+#{i}" && LineHash(l.speaker, l.text) == LateRecord.Substring(i * 4, 4))).ToList();
        var apart = known.Where(k => !listed.Any(l => l.key == k.Key && LineHash(l.speaker, l.text) == k.Value)).Select(k => k.Key).ToList();
        Check($"LineKeys: {listed.Count} keys, all different; the {known.Count} old ones on their old lines{Short(apart, 3)}; the {fresh.Count} added since on shopline:footer+# and on no old key{Short(strays, 3)}; "
              + $"footer+#0 to #{LateRecord.Length / 4 - 1} in their order ({late.Count} moved)",
            listed.Select(l => l.key).Distinct().Count() == listed.Count && apart.Count == 0 && fresh.Count >= 21 && strays.Count == 0 && late.Count == 0);
        Check($"a save that has heard all of those still hears each of the {added.Count} lines added since (want 21 or more) as new; {dead.Count} start out heard{Short(dead, 3)}", added.Count >= 21 && dead.Count == 0);
    }

    /// <summary>A pool of shop.txt or shop-hours.txt read on its own: its gates (the first day and slot) and lines.</summary>
    private sealed class VoicePool
    {
        public string Hook = "", Band = "", Day = "", Slot = "", Hint = "";
        public List<string> After = new(), Before = new(), Found = new();
        public List<(string speaker, string text, string mode)> Lines = new();
        public string State => string.Join("|", Hook, Band, Day, Slot, string.Join(",", After), string.Join(",", Before), string.Join(",", Found), Hint);
    }

    private static List<VoicePool> VoicePools(string text)
    {
        var pools = new List<VoicePool>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            int colon = line.IndexOf(':');
            if (line.Length == 0 || line[0] == '#' || colon <= 0) continue;
            string key = line.Substring(0, colon).Trim(), value = line.Substring(colon + 1).Trim();
            if (key == "pool") { pools.Add(new VoicePool { Hook = value }); continue; }
            if (pools.Count == 0) continue;   // a key for the whole file
            var now = pools[^1];
            switch (key)
            {
                case "band": now.Band = value; break;
                case "day": now.Day = value.Split(',')[0].Trim(); break;
                case "at": now.Slot = value.Split(',')[0].Trim(); break;
                case "after": now.After.Add(value); break;
                case "before": now.Before.Add(value); break;
                case "hint": now.Hint = value; break;
                case "found": now.Found.Add(value); break;
                case "unfound": break;
                default:
                    var m = Regex.Match(key, @"^(.*?)\s*\[(era|open)\]$");
                    now.Lines.Add((m.Success ? m.Groups[1].Value : key, value, m.Groups[2].Value));
                    break;
            }
        }
        return pools;
    }

    private sealed class FooterPool
    {
        public string Band = "", Hint = "";
        public List<string> Found = new(), Unfound = new(), Lines = new();
        public bool Gated;
        public bool Free => !Gated && Hint.Length == 0 && Found.Count == 0 && Unfound.Count == 0;
        public int Count(string mode) => Lines.Count(l => l.Length == 0 || l == mode);
    }

    /// <summary>shop.txt's footer pools, read on their own (the engine keeps them private); a line is its [era]/[open] mode.</summary>
    private static List<FooterPool> FooterPools(string text)
    {
        var pools = new List<FooterPool>();
        FooterPool? now = null;
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            int colon = line.IndexOf(':');
            if (line.Length == 0 || line[0] == '#' || colon < 0) continue;
            string key = line.Substring(0, colon).Trim(), value = line.Substring(colon + 1).Trim();
            if (key == "pool") { now = value == "footer" ? new FooterPool() : null; if (now != null) pools.Add(now); continue; }
            if (now == null) continue;
            switch (key)
            {
                case "band": now.Band = value; break;
                case "hint": now.Hint = value; break;
                case "found": now.Found.Add(value); break;
                case "unfound": now.Unfound.Add(value); break;
                case "after": case "before": case "day": case "at": now.Gated = true; break;
                default: now.Lines.Add(Regex.Match(key, @"\[(era|open)\]").Groups[1].Value); break;
            }
        }
        return pools;
    }

    // ---------------- 2. grammar ----------------

    private static void Step2Grammar(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 2. The grammar: one bad line, one problem (3.2):");
        const string tail = "title: t | T\n";
        string Entry(string need = "won", string pays = "title:t", string more = "hidden: note | place\nfind: few\n") =>
            $"acc: x | duel | X\ntext: t\nneed: {need}\npays: {pays}\n{more}{tail}";
        string Challenge(string scope, string check) => $"acc: x | {scope} | X\ntext: t\nneed: won {check}\n{(scope == "day" ? "days: any\n" : "")}pays: dp:50\n";
        var checks = new[]
        {
            "vs:vera", "vs:vera,kit", "partner:kit", "seen:gift-ines", "found:other", "finisher:code:15025844", "finisher:sig:vera", "lostrun>=1",
            "endlp==1", "lasthit<=1000", "exact==1", "theirs==0", "decksize==60", "monsters==normalmon", "dealt>=taken", "taken<=dealt",
        };
        List<string> Problems(string text) => env.Parse(text).Problems.ToList();
        var good = checks.Select(c => (c, Problems(Entry("won " + c))))
            .Concat(new[] { "common", "rare", "super", "ultra", "secret" }.Select(r => ("keepsake " + r, Problems(Entry(pays: "keepsake:15025844:" + r)))))
            .Concat(new[] { "most", "curious", "few" }.Select(f => ("find " + f, Problems(Entry(more: $"hidden: note | place\nfind: {f}\n")))))
            .Where(x => x.Item2.Count > 0).Select(x => $"{x.Item1}: {x.Item2[0]}").ToList();
        Check($"all {checks.Length} new checks, 5 rarities and 3 find: words parse clean{Short(good)}", good.Count == 0);
        var kept = env.Parse(Entry(pays: "keepsake:15025844:super")).All[0].Pays[0][0];
        Check($"keepsake:15025844:super reads as {kept.Kind}, code {kept.Code}, {kept.Rarity}, id \"{kept.Id}\" and prints as {kept}",
            kept.Kind == "keepsake" && kept.Code == MysticalElf && kept.Rarity == Rarity.SuperRare && kept.Id == "" && kept.ToString() == "keepsake:15025844:super");

        var bad = new List<(string what, string text)>
        {
            ("hidden with no find:", Entry(more: "hidden: note | place\n")),
            ("find: with a bad word", Entry(more: "hidden: note | place\nfind: nobody\n")),
            ("a second find:", Entry(more: "hidden: note | place\nfind: few\nfind: most\n")),
            ("found: naming its own entry", Entry("won found:x")),
            ("find: on a listed entry", Entry(more: "find: few\n")),
            ("keepsake: with no number", Entry(pays: "keepsake:elf:super")),
            ("keepsake: with code 0", Entry(pays: "keepsake:0:super")),
            ("keepsake: with no rarity", Entry(pays: "keepsake:15025844")),
            ("keepsake: with a bad rarity", Entry(pays: "keepsake:15025844:shiny")),
            ("an empty vs:", Entry("won vs:")),
            ("an empty id in vs:", Entry("won vs:vera,")),
            ("a bad id in vs:", Entry("won vs:Vera!")),
            ("an empty partner:", Entry("won partner:")),
            ("a bad id in partner:", Entry("won partner:K!t")),
            ("an empty seen:", Entry("won seen:")),
            ("a bad id in seen:", Entry("won seen:Gift!")),
            ("an empty found:", Entry("won found:")),
            ("a bad id in found:", Entry("won found:Other!")),
            ("finisher: with neither code: nor sig:", Entry("won finisher:vera")),
            ("finisher:code: with no number", Entry("won finisher:code:elf")),
            ("finisher:sig: with no id", Entry("won finisher:sig:")),
            ("an unknown key on the left", Entry("won luck==monsters")),
            ("an unknown key on the right", Entry("won monsters==luck")),
        };
        foreach (var scope in new[] { "day", "week" })
            foreach (var c in new[] { "vs:vera", "partner:kit", "seen:gift-ines", "found:other", "finisher:sig:vera", "lostrun>=1", "endlp==1", "lasthit<=9", "exact==1", "theirs==0", "decksize==60", "monsters==normalmon" })
                bad.Add(($"{c} on a {scope} entry", Challenge(scope, c)));
        var wrong = bad.Select(b => (b.what, got: Problems(b.text))).Where(b => b.got.Count != 1).Select(b => $"{b.what}: {b.got.Count} problems ({string.Join(" / ", b.got)})").ToList();
        Check($"each of the {bad.Count} bad lines is exactly one problem{Short(wrong)}", wrong.Count == 0);
        Check("the same day and week entries without the check are clean", Problems(Challenge("day", "traps>=1")).Count == 0 && Problems(Challenge("week", "week.wins>=1")).Count == 0);
        var token = Problems(Entry("won sparkle"));
        int want = Br("grammar") ? 0 : 1;
        Check($"an unknown token is {token.Count} problem (want {want}){Short(token)}", token.Count == want);
    }

    // ---------------- 3. edges ----------------

    private static void Step3Edges(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 3. Each secret's edges (3.4):");
        var cards = env.Cards;
        Check($"a fixture for each of the 14, in order", env.Duels.Select(d => d.id).SequenceEqual(Table.Select(t => t.id)));
        var bad = new List<string>();
        foreach (var (id, _) in env.Duels)
        {
            var got = env.Meet(CareerTest.Fresh(), id).Finds.Select(e => e.Def.Id).ToList();
            // Five losses in a row are also one: Stubborn's duel finds Second Cup on a save without it.
            var want = id == "stubborn" ? new[] { "second-cup", "stubborn" } : new[] { id };
            if (!got.SequenceEqual(want)) bad.Add($"{id} found [{string.Join(", ", got)}]");
        }
        Check($"each fixture finds its own secret and no other (Stubborn's also Second Cup){Short(bad)}", bad.Count == 0);

        (DuelStats stats, CareerContext context) Near(Profile p, string id, Action<DuelStats, CareerContext>? change = null)
        {
            var made = env.Duels.First(d => d.id == id).make(p);
            change?.Invoke(made.stats, made.context);
            return made;
        }
        var misses = new (string id, string what, Func<Profile, (DuelStats, CareerContext)> make)[]
        {
            ("second-cup", "no loss before (run 0)", p => Near(p, "second-cup", (s, c) => c.LostRun = 0)),
            ("plain-truth", "4 monsters", p => Near(p, "plain-truth", (s, c) => s.Monsters = s.NormalMonsters = 4)),
            ("plain-truth", "one of 5 with an effect", p => Near(p, "plain-truth", (s, c) => { s.NormalMonsters = 4; s.EffectMonsters = 1; })),
            ("fortress", "1 attack", p => Near(p, "fortress", (s, c) => s.Attacks = 1)),
            ("fortress", "another opponent", p => Near(p, "fortress", (s, c) => c.Opponent = "ryo")),
            ("keychain", "another finisher", _ => (Ended(cards, OtherFinisher, battle: true), Won("vera"))),
            ("keychain", "no finishing card", p => Near(p, "keychain", (s, c) => s.Tally.FinisherCode = 0)),
            ("patience-weapon", "another finisher", _ => (Ended(cards, OtherFinisher, battle: false), Won("ryo"))),
            ("exact-change", "1 LP over", _ => (Scripted(cards, M.Damage(1, 7200), M.Damage(1, 801)), Won("ryo"))),
            ("exact-change", "exact, but a hit of 1,001", _ => (Scripted(cards, M.Damage(1, 6999), M.Damage(1, 1001)), Won("ryo"))),
            ("one-to-spare", "2 LP", _ => (Scripted(cards, M.Damage(0, 7998)), Won("ryo"))),
            ("stubborn", "4 losses in a row", p => Near(p, "stubborn", (s, c) => c.LostRun = 4)),
            ("thousand-cuts", "a 501 hit", p => Near(p, "thousand-cuts", (s, c) => s.Tally.BiggestHit = 501)),
            ("thousand-cuts", "7,999 dealt", p => Near(p, "thousand-cuts", (s, c) => s.Dealt = 7999)),
            ("first-page", "gift-ines unseen", p => { var made = Near(p, "first-page"); p.Seen.Remove("gift-ines"); return made; }),
            ("sixty-cards", "59 cards", p => Near(p, "sixty-cards", (s, c) => c.MainDeck = c.MainDeck.Take(59).ToList())),
            ("sixty-cards", "The First Page unfound", p => { var made = Near(p, "sixty-cards"); p.Career.Earned.Remove("first-page"); return made; }),
            ("last-line", "another partner", p => Near(p, "last-line", (s, c) => c.Partner = "kit")),
            ("four-hours", "29 turns", p => Near(p, "four-hours", (s, c) => s.Tally.Turns = 29)),
            ("overkill", "19,999", p => Near(p, "overkill", (s, c) => s.Tally.BiggestHit = 19999)),
        };
        bad.Clear();
        foreach (var (id, what, make) in misses)
        {
            var p = CareerTest.Fresh();
            var (stats, context) = make(p);
            bool found = env.Data.AfterDuel(p, stats, context).Finds.Any(e => e.Def.Id == id);
            // The broken rule: one attack still counts for Fortress Patience.
            bool want = Br("edges") && what == "1 attack";
            if (found != want) bad.Add($"{id} at {what}: {(found ? "found" : "not found")}");
        }
        Check($"each of the {misses.Length} near misses finds nothing of it, all 14 covered{Short(bad)}", bad.Count == 0 && misses.Select(m => m.id).Distinct().Count() == 14);
        var lost = CareerTest.Fresh();
        var lostDuels = env.Duels.SelectMany(d => { var (s, c) = d.make(lost); s.Tally.Winner = 1; c.Winner = 1; return new[] { (d.id, s, c) }; }).ToList();
        lost.Career.Earned.Clear();
        Check("the same 14 duels lost find nothing", lostDuels.All(x => env.Data.AfterDuel(lost, x.s, x.c).Finds.Count == 0) && Secrets.FoundCount(lost, env.Data) == 0);

        var set = Scripted(cards, M.Damage(0, 3000), M.Lp(0, 1));
        var paid = Scripted(cards, M.Damage(0, 3000), M.Cost(0, 1000), M.Recover(0, 500));
        bool setFinds = env.Data.AfterDuel(CareerTest.Fresh(), set, Won("ryo")).Finds.Select(e => e.Def.Id).SequenceEqual(new[] { "one-to-spare" });
        Check($"a \"set your LP\" effect moves endlp ({set.Value("endlp")}, want 1) and finds One to Spare; a hit, a cost and a gain leave {paid.Value("endlp")} (want 4,500)",
            set.Value("endlp") == 1 && setFinds && paid.Value("endlp") == 4500);
        var exact = Scripted(cards, M.Damage(1, 3000), M.Lp(1, 700), M.Damage(1, 700));
        Check($"their LP set to 700, then 700 dealt: exact {exact.Value("exact")}, lasthit {exact.Value("lasthit")} (want 1, 700)", exact.Value("exact") == 1 && exact.Value("lasthit") == 700);
        var deckOut = Scripted(cards, M.Damage(1, 800));
        Check($"a deck-out win: exact {deckOut.Value("exact")}, lasthit {deckOut.Value("lasthit")} (want 0, 0), nothing found",
            deckOut.Value("exact") == 0 && deckOut.Value("lasthit") == 0 && env.Data.AfterDuel(CareerTest.Fresh(), deckOut, Won("ryo")).Finds.Count == 0);
        Finishers(Check, Br, env);
        Endings(Check, Br, env);
    }

    /// <summary>Whose card ended the duel, from the core's messages: attack, chain, battle and damage, never a field set by hand.</summary>
    private static void Finishers(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        var cards = env.Cards;
        uint sword = env.Unlocks.SignatureOf("vera"), cannon = env.Unlocks.SignatureOf("hollis");
        const uint SZ = Location.SZone, MZ = Location.MZone;
        // The same two checks for a tag duel (no shipped secret with a finisher counts in one).
        var tagged = env.Parse(string.Concat(new[] { ("keychain", "vera"), ("patience-weapon", "hollis") }.Select(x =>
            $"acc: {x.Item1} | duel | X\ntext: t\ntag: yes\nneed: won tag finisher:sig:{x.Item2}\npays: title:t\nhidden: note | place\nfind: few\n")) + "title: t | T\n");
        Check($"the tag copies of the two finisher checks parse{Short(tagged.Problems.ToList())}; Gearfried is {sword}, Wave-Motion Cannon {cannon}", tagged.Problems.Count == 0 && sword == 57046845 && cannon != 0);

        // One duel: the messages, and whether it finds the secret (one line each).
        void Duel(string id, bool want, string what, IEnumerable<byte[]> messages, bool? partner = null)
        {
            bool tag = partner != null;
            var s = Scripted(cards, tag ? () => partner == false : null, messages.ToArray());
            var c = Won(id == "keychain" ? "vera" : "ryo", tag: tag, partner: tag ? "kit" : "");
            bool found = (tag ? tagged : env.Data).AfterDuel(CareerTest.Fresh(), s, c).Finds.Any(e => e.Def.Id == id);
            if (Br("edges")) want = !want;
            Check($"{what}: {id} {(found ? "found" : "not found")} (want {(want ? "found" : "not found")}); finisher {s.Tally.FinisherCode} {cards.Get(s.Tally.FinisherCode)?.Name ?? "none"}", found == want);
        }
        byte[] To(int lp) => M.Damage(1, 8000 - lp);   // their LP, before the last battle or chain
        IEnumerable<byte[]> Burn(uint code, int damage, int c = 0) => Chained((code, c, Hits(damage)));

        Duel("keychain", false, "she attacks with her own Gearfried into your bigger monster and dies", new[] { To(300), Place(sword, 1, 1), Place(BlueEyes, 0, 2), M.NewTurn(1) }.Concat(Fight(1, 1, 2, 1, 400)));
        Duel("keychain", true, "she attacks into your Gearfried and dies", new[] { To(300), Place(MysticalElf, 1, 1), Place(sword, 0, 2), M.NewTurn(1) }.Concat(Fight(1, 1, 2, 1, 1800)));
        Duel("keychain", true, "your Gearfried attacks for the end", new[] { To(300), Place(sword, 0, 2) }.Concat(Fight(0, 2, -1, 1, 2600)));
        Duel("keychain", true, "her own Gearfried, taken, attacks for you", new[] { To(300), Place(sword, 1, 1), M.Move(sword, 1, MZ, 1, M.FU, 0, MZ, 2, M.FU, 0) }.Concat(Fight(0, 2, -1, 1, 2600)));
        Duel("keychain", false, "your other monster attacks her Gearfried for the end", new[] { To(300), Place(sword, 1, 1), Place(BlueEyes, 0, 2) }.Concat(Fight(0, 2, 1, 1, 400)));
        Duel("keychain", false, "another card's effect ends it while your Gearfried attacks", new[] { To(300), Place(sword, 0, 2), Place(OtherFinisher, 0, 0, SZ) }.Concat(Fight(0, 2, -1, 1, 0, before: Burn(OtherFinisher, 400))));
        Duel("keychain", true, "your Gearfried's attack ends it after a chain in the same battle", new[] { To(1000), Place(sword, 0, 2), Place(OtherFinisher, 0, 0, SZ) }.Concat(Fight(0, 2, -1, 1, 2600, before: Burn(OtherFinisher, 400))));

        Duel("patience-weapon", true, "your Wave-Motion Cannon ends it outside battle", new[] { To(300), Place(cannon, 0, 0, SZ) }.Concat(Burn(cannon, 1000)));
        Duel("patience-weapon", true, "your Wave-Motion Cannon ends it during your monster's attack", new[] { To(300), Place(BlueEyes, 0, 2), Place(cannon, 0, 0, SZ) }.Concat(Fight(0, 2, -1, 1, 0, before: Burn(cannon, 1000))));
        Duel("patience-weapon", true, "the same after the battle's own damage", new[] { To(1300), Place(BlueEyes, 0, 2), Place(MysticalElf, 1, 1), Place(cannon, 0, 0, SZ) }.Concat(Fight(0, 2, 1, 1, 1000, after: Burn(cannon, 1000))));
        Duel("patience-weapon", false, "her Wave-Motion Cannon hits her", new[] { To(300), Place(cannon, 1, 0, SZ) }.Concat(Burn(cannon, 1000, c: 1)));
        Duel("patience-weapon", false, "your other card in the Cannon's chain ends it first", new[] { To(300), Place(cannon, 0, 0, SZ), Place(OtherFinisher, 0, 1, SZ) }.Concat(Chained((cannon, 0, Hits(1000)), (OtherFinisher, 0, Hits(400)))));
        Duel("patience-weapon", true, "the Cannon ends it first in the other's chain", new[] { To(300), Place(cannon, 0, 1, SZ), Place(OtherFinisher, 0, 0, SZ) }.Concat(Chained((OtherFinisher, 0, Hits(400)), (cannon, 0, Hits(1000)))));

        // A tag duel: the team's side, whoever of the two is playing.
        Duel("patience-weapon", true, "tag: your partner's Wave-Motion Cannon ends it", new[] { To(300), Place(cannon, 0, 0, SZ) }.Concat(Burn(cannon, 1000)), partner: true);
        Duel("keychain", true, "tag: they attack into your partner's Gearfried", new[] { To(300), Place(MysticalElf, 1, 1), Place(sword, 0, 2), M.NewTurn(1) }.Concat(Fight(1, 1, 2, 1, 1800)), partner: true);
        Duel("patience-weapon", false, "tag: their own Wave-Motion Cannon hits them", new[] { To(300), Place(cannon, 1, 0, SZ) }.Concat(Burn(cannon, 1000, c: 1)), partner: false);

        // Their LP reaches 0 and comes back in the same chain: that hit didn't end it, the later one did.
        foreach (var (how, back) in new (string, Func<int, byte[]>)[] { ("a gain", n => M.Recover(1, n)), ("a \"set your LP\"", n => M.Lp(1, n)) })
        {
            IEnumerable<byte[]> Comeback(uint first, int hit, int lp, int now) => new[] { To(lp), Place(first, 0, 0, SZ), Place(MysticalElf, 1, 1, SZ) }
                .Concat(Chained((MysticalElf, 1, new[] { back(now) }), (first, 0, Hits(hit))));
            Duel("patience-weapon", false, $"the Cannon takes them to 0, {how} brings them back, another card ends it", Comeback(cannon, 1000, 300, 700).Concat(Burn(OtherFinisher, 900)));
            Duel("patience-weapon", true, $"another card takes them to 0, {how} brings them back, the Cannon ends it", Comeback(OtherFinisher, 400, 300, 700).Concat(Burn(cannon, 1000)));
            Duel("keychain", true, $"another card takes them to 0, {how} brings them back, your Gearfried ends it", Comeback(OtherFinisher, 400, 300, 700).Append(Place(sword, 0, 2)).Concat(Fight(0, 2, -1, 1, 2600)));
            Duel("patience-weapon", false, $"the Cannon takes them to 0, {how} brings them back, they deck out", Comeback(cannon, 1000, 300, 700));

            void Hit(string what, IEnumerable<byte[]> messages, int last, int exact)
            {
                var s = Scripted(cards, messages.ToArray());
                bool found = env.Data.AfterDuel(CareerTest.Fresh(), s, Won("ryo")).Finds.Any(e => e.Def.Id == "exact-change");
                if (Br("edges")) exact = 1 - exact;
                Check($"{what}: lasthit {s.Value("lasthit")}, exact {s.Value("exact")} (want {last}, {exact}), exact-change {(found ? "found" : "not found")}",
                    s.Value("lasthit") == last && s.Value("exact") == exact && found == (exact == 1));
            }
            Hit($"400 over their 300, {how} to 700, then 700", Comeback(OtherFinisher, 400, 300, 700).Concat(Burn(OtherFinisher, 700)), 700, 1);
            Hit($"exactly their 300, {how} to 700, then 900", Comeback(OtherFinisher, 300, 300, 700).Concat(Burn(OtherFinisher, 900)), 900, 0);
            Hit($"exactly their 300, {how} to 700, then a deck-out", Comeback(OtherFinisher, 300, 300, 700), 0, 0);
            var before = new[] { Array.Empty<byte[]>(), Burn(OtherFinisher, 900).ToArray() }.Select(end => Scripted(cards, Comeback(OtherFinisher, 400, 300, 700).Concat(end).ToArray()).LpBeforeLastHit).ToList();
            var wantBefore = Br("edges") ? new[] { 300, 900 } : new[] { 0, 700 };
            Check($"400 over their 300, {how} to 700: LpBeforeLastHit {before[0]}, then {before[1]} once 900 ends it (want {string.Join(", ", wantBefore)})", before.SequenceEqual(wantBefore));
        }
        int lpBefore = Scripted(cards, new[] { To(300) }.Concat(Burn(OtherFinisher, 400)).ToArray()).LpBeforeLastHit, wantLp = Br("edges") ? 400 : 300;
        Check($"a 400 hit on their last 300: LpBeforeLastHit {lpBefore} (want {wantLp})", lpBefore == wantLp);

        // How it ended (the fin... keys, Fireworks, the Scorebook's counters): an effect is an effect whatever the card, a battle is its monster's.
        const uint Stardust = 44508094;
        foreach (var (what, kind, messages) in new (string, DuelTally.Finish, IEnumerable<byte[]>)[]
                 {
                     ("a Trap or Spell's effect", DuelTally.Finish.Effect, Burn(cannon, 1000)),
                     ("a Normal Monster's code resolving an effect", DuelTally.Finish.Effect, Burn(OtherFinisher, 1000)),
                     ("an Extra Deck monster's effect", DuelTally.Finish.Effect, Burn(Stardust, 1000)),
                     ("an effect during your monster's attack", DuelTally.Finish.Effect, new[] { Place(BlueEyes, 0, 2) }.Concat(Fight(0, 2, -1, 1, 0, before: Burn(cannon, 1000)))),
                     ("a Normal Monster's attack", DuelTally.Finish.Normal, new[] { Place(BlueEyes, 0, 2) }.Concat(Fight(0, 2, -1, 1, 3000))),
                     ("an Extra Deck monster's attack", DuelTally.Finish.Extra, new[] { Place(Stardust, 0, 2) }.Concat(Fight(0, 2, -1, 1, 2500))),
                     ("an Effect Monster's attack", DuelTally.Finish.Battle, new[] { Place(sword, 0, 2) }.Concat(Fight(0, 2, -1, 1, 2600))),
                 })
        {
            var s = Scripted(cards, messages.Prepend(To(300)).ToArray());
            var p = CareerTest.Fresh();
            bool fireworks = env.Data.AfterDuel(p, s, Won("ryo")).Earned.Any(e => e.Def.Id == "fireworks");
            var keys = new[] { ("finnormal", DuelTally.Finish.Normal), ("finextra", DuelTally.Finish.Extra), ("finbattle", DuelTally.Finish.Battle), ("fineffect", DuelTally.Finish.Effect) };
            bool agree = keys.All(k => s.Value(k.Item1) == (k.Item2 == kind ? 1 : 0) && p.Career.Total(k.Item1) == (k.Item2 == kind ? 1 : 0));
            bool wantFireworks = (kind == DuelTally.Finish.Effect) != Br("edges");
            Check($"ended by {what}: {s.Tally.Finisher} (want {kind}), its fin... key and counter alone at 1: {(agree ? "yes" : "no")}; Fireworks {(fireworks ? "earned" : "not earned")} (want {(wantFireworks ? "earned" : "not earned")})",
                s.Tally.Finisher == kind && agree && fireworks == wantFireworks);
        }

        // Another printing's code is the same card, on either side of the check.
        const uint BlueEyesAlt = 89631140;
        foreach (var (named, played, same) in new[] { (BlueEyes, BlueEyesAlt, true), (BlueEyesAlt, BlueEyes, true), (BlueEyesAlt, OtherFinisher, false) })
        {
            var data = env.Parse($"acc: x | duel | X\ntext: t\nneed: won finisher:code:{named}\npays: title:t\nhidden: note | place\nfind: few\ntitle: t | T\n");
            bool found = data.AfterDuel(CareerTest.Fresh(), Ended(cards, played, battle: true), Won("ryo")).Finds.Count == 1;
            bool want = same != Br("edges");
            Check($"finisher:code:{named}, ended by {played}: {(found ? "found" : "not found")} (want {(want ? "found" : "not found")})", data.Problems.Count == 0 && found == want);
        }

        // Two monsters trading places (MSG_SWAP: each card with the place it leaves).
        byte[] Trade(uint yours, uint hers) => new CareerTest.W((byte)SwapPlaces).U32(yours).Loc(0, MZ, 2, M.FU).U32(hers).Loc(1, MZ, 1, M.FU).B;
        Duel("keychain", true, "your monster and her Gearfried trade places, and it attacks for you", new[] { To(300), Place(MysticalElf, 0, 2), Place(sword, 1, 1), Trade(MysticalElf, sword) }.Concat(Fight(0, 2, -1, 1, 2600)));
        Duel("keychain", false, "your Gearfried and her monster trade places, and hers attacks for you", new[] { To(300), Place(sword, 0, 2), Place(MysticalElf, 1, 1), Trade(sword, MysticalElf) }.Concat(Fight(0, 2, -1, 1, 800)));

        // Whose card it was: Exact Change and the Scorebook's finishes are for yours alone (in a tag duel, the hit that you were playing for).
        foreach (bool mine in new[] { true, false })
        {
            string whose = mine ? "your own card's" : "her own card's";
            var burn = new[] { To(300), Place(OtherFinisher, mine ? 0 : 1, 0, SZ) }.Concat(Burn(OtherFinisher, 300, c: mine ? 0 : 1)).ToArray();
            var p = CareerTest.Fresh();
            var s = Scripted(cards, burn);
            bool found = env.Data.AfterDuel(p, s, Won("ryo")).Finds.Any(e => e.Def.Id == "exact-change");
            bool want = mine != Br("edges");
            Check($"{whose} effect takes exactly their 300: Exact Change {(found ? "found" : "not found")} (want {(want ? "found" : "not found")}); exact {s.Value("exact")}, lasthit {s.Value("lasthit")}",
                found == want && s.Value("exact") == 1 && s.Value("lasthit") == 300);
            var t = CareerTest.Fresh();
            env.Data.AfterDuel(t, Scripted(cards, () => true, burn), Won("ryo", tag: true, partner: "kit"));
            int Finishes(Profile q) => q.Career.Cards.TryGetValue(OtherFinisher, out var c) ? c.finishes : 0;
            int count = want ? 1 : 0;
            Check($"{whose} effect ends it: {Finishes(p)} finish in the Scorebook, {Finishes(t)} in a tag duel (want {count}, {count})", Finishes(p) == count && Finishes(t) == count);
        }
    }

    /// <summary>A win by the turn cap or a concession finds nothing; LP, a deck-out (a Yata-lock too) and a card's own win condition do.</summary>
    private static void Endings(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        // What each duel finds when it ended so: the runner's reason, as the app reads it.
        List<string> Found(int reason, CareerMode? mode = null, int turns = 0)
        {
            var found = new List<string>();
            foreach (var (id, make) in env.Duels)
            {
                var p = CareerTest.Fresh();
                var (s, c) = make(p);
                int before = Secrets.FoundCount(p, env.Data);
                c.End = CareerContext.EndOf(reason);
                if (mode is CareerMode m && !c.Tag) c.Mode = m;
                if (turns > 0) s.Tally.Turns = turns;
                var r = env.Data.AfterDuel(p, s, c);
                if (r.Finds.Count > 0 || Secrets.FoundCount(p, env.Data) != before) found.Add(id);
            }
            return found;
        }
        int ends = Br("edges") ? 14 : 0;
        void None(string what, List<string> found) => Check($"{what}: {found.Count} of the 14 found (want {ends}){Short(found)}", found.Count == ends);
        var cap = Scripted(env.Cards, M.Damage(0, 7999), M.Damage(1, 7999));
        var capped = Won("ryo");
        capped.End = CareerContext.EndOf(DuelRunner.ReasonTurnCap);
        cap.Tally.Turns = 40;
        bool spare = env.Data.AfterDuel(CareerTest.Fresh(), cap, capped).Finds.Any();
        Check($"a turn-cap win at 1 LP ({cap.Value("endlp")}): One to Spare {(spare ? "found" : "not found")} (want {(Br("edges") ? "found" : "not found")})", cap.Value("endlp") == 1 && spare == Br("edges"));
        None("won by the turn cap", Found(DuelRunner.ReasonTurnCap));
        None("the alley's decision after turn 40", Found(DuelRunner.ReasonTurnCap, CareerMode.Alley, 40));
        {
            // What isn't a secret still counts on a turn-cap win.
            List<string> Listed(int reason)
            {
                var c = CareerTest.Ctx(opponent: "kit");
                c.End = CareerContext.EndOf(reason);
                return env.Data.AfterDuel(CareerTest.Fresh(), CareerTest.Full(env.Cards), c).Earned.Where(e => !e.Def.Hidden).Select(e => e.Def.Id).ToList();
            }
            var natural = Listed(1);
            var atCap = Listed(DuelRunner.ReasonTurnCap);
            Check($"a full duel won by the turn cap still earns {atCap.Count} listed accomplishments (by LP {natural.Count}, want {(Br("edges") ? "none" : "the same")})", natural.Count > 0 && (Br("edges") ? atCap.Count == 0 : atCap.SequenceEqual(natural)));
        }
        None("the other side conceding", Found(DuelRunner.ReasonConceded));

        // The core's reasons: LP 0 (1), no cards left (2), Exodia (0x10). Only the first has a finishing hit.
        var byLp = new[] { "keychain", "patience-weapon", "exact-change" };
        foreach (var (what, reason, want) in new[] { ("their LP at 0", 1, env.Duels.Select(d => d.id).ToList()), ("a deck-out", 2, env.Duels.Select(d => d.id).Except(byLp).ToList()),
                     ("Exodia", 0x10, env.Duels.Select(d => d.id).Except(byLp).ToList()), ("a Yata-lock (a deck-out called early)", DuelRunner.ReasonYataLock, env.Duels.Select(d => d.id).Except(byLp).ToList()) })
        {
            var found = Found(reason).Where(want.Contains).ToList();
            Check($"won by {what}: {found.Count} of {want.Count} found (want {(Br("edges") ? 0 : want.Count)})", found.Count == (Br("edges") ? 0 : want.Count));
        }
        Check($"in the alley by LP: {Found(1, CareerMode.Alley).Count} of the 14 found (want {(Br("edges") ? 0 : 14)})", Found(1, CareerMode.Alley).Count == (Br("edges") ? 0 : 14));
        var decked = Scripted(env.Cards, M.Damage(1, 800));
        var context = Won("ryo", run: 1);
        context.End = CareerContext.EndOf(2);
        var got = env.Data.AfterDuel(CareerTest.Fresh(), decked, context).Finds.Select(e => e.Def.Id).ToList();
        Check($"a deck-out at 7,200 LP after a loss finds [{string.Join(", ", got)}] (want {(Br("edges") ? "nothing" : "second-cup")})", got.SequenceEqual(Br("edges") ? Array.Empty<string>() : new[] { "second-cup" }));
    }

    // ---------------- 4. once ----------------

    private static void Step4Once(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 4. Found once a save (3.2):");
        var data = env.Data;
        int Copies(Profile p) => p.Collection.All.Count();
        // Meets every secret again: what each meeting did beyond raising Times by one.
        List<string> Again(Profile p)
        {
            var bad = new List<string>();
            foreach (var (id, _) in env.Duels)
            {
                int times = p.Career.Earned[id].Times, tokens = p.Tokens, copies = Copies(p);
                int seen = p.Seen.Count;
                var r = env.Meet(p, id);
                var said = r.Events.Where(e => e == Secrets.FirstEvent || Secrets.All(data).Any(d => e == "accomplish:" + d.Id)).ToList();
                if (p.Career.Earned[id].Times != times + 1) bad.Add($"{id}: Times {times} then {p.Career.Earned[id].Times}");
                if (r.Earned.Any(e => e.Def.Hidden) || r.Finds.Count > 0) bad.Add($"{id}: in Earned again");
                if (said.Count > 0 || r.Scenes.Count > 0) bad.Add($"{id}: raised {string.Join(" ", said.Concat(r.Scenes))}");
                if (p.Tokens - tokens != r.Earned.Where(e => !e.Def.Hidden && (e.First || e.Tier > 0)).SelectMany(e => e.Rewards).Where(x => x.Kind == "tokens").Sum(x => x.Amount)) bad.Add($"{id}: a token");
                if (Copies(p) != copies) bad.Add($"{id}: a copy");
                if (p.Seen.Count != seen && !r.Earned.Any()) bad.Add($"{id}: a Seen key");
            }
            return bad;
        }
        var save = CareerTest.Fresh();
        int secretTokens = 0;
        var finds = new List<string>();
        foreach (var (id, _) in env.Duels)
        {
            var r = env.Meet(save, id);
            finds.AddRange(r.Finds.Select(e => e.Def.Id));
            secretTokens += r.Finds.SelectMany(e => e.Rewards).Where(x => x.Kind == "tokens").Sum(x => x.Amount);
        }
        Check($"the 14 duels in order find all 14, each once ({finds.Count}), one keepsake among {Copies(save)} copy", finds.Count == 14 && finds.Distinct().Count() == 14
            && Secrets.FoundCount(save, data) == 14 && Copies(save) == 1);
        var bad = Again(save);
        Check($"met again: Times + 1 and nothing in Earned, no token, event, scene, copy or key{Short(bad)}", bad.Count == 0);
        save = env.Reload(save);
        bad = Again(save);
        Check($"the same after save and load{Short(bad)}", bad.Count == 0);
        save.NewGamePlus(env.Camp.Circuits);
        bad = Again(save);
        Check($"the same in New Game+{Short(bad)}", bad.Count == 0 && Secrets.FoundCount(save, data) == 14);

        var one = CareerTest.Fresh();
        int t0 = one.Tokens;
        env.Meet(one, "overkill");
        int first = one.Tokens - t0;
        env.Meet(one, "overkill");
        int want = Br("once") ? 2 : 1;
        Check($"Overkill twice pays {one.Tokens - t0} token (want {want}); the 14 pay {secretTokens}", one.Tokens - t0 == want && first == 1 && secretTokens == 1);
        Check("a new save finds it again", env.Meet(CareerTest.Fresh(), "overkill").Finds.Count == 1);

        // The week's set feeds Variety Show (dp:300): a secret in it would lead to DP.
        var run = env.Camp.Drive(env.Camp.Save(0), data: data);
        var held = new HashSet<string>();
        void Note() { foreach (var d in data.All) if (run.P.Career.WeekSetHas(CareerStats.Accs, d.Id)) held.Add(d.Id); }
        run.Duel(CareerTest.Ctx(opponent: "kit"), CareerTest.Full(env.Cards));
        Note();
        bool listed = held.Count > 0;
        foreach (var (_, make) in env.Duels) { var (s, c) = make(run.P); run.Duel(c, s); Note(); }
        var leaked = held.Where(id => data.Find(id)!.Hidden).ToList();
        Check($"no secret is in the week's set after all 14 with the calendar on ({Secrets.FoundCount(run.P, data)} found; {held.Count - leaked.Count} listed ones were){Short(leaked)}",
            listed && leaked.Count == 0 && Secrets.FoundCount(run.P, data) == 14);
    }

    // ---------------- 5. losses ----------------

    private static void Step5Losses(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 5. The losses in a row before a duel, through the real record methods (3.2):");
        var camp = env.Camp;
        var circuits = camp.Circuits;
        var library = camp.Library;
        Profile Veteran()
        {
            var p = CareerTest.Fresh(50_000_000);
            p.LibraryOpen = true;
            for (int r = 0; r < library.Rounds.Count; r++) p.LibraryWins[library.FinalKey(r)] = 1;
            return p;
        }
        // A loss, a conceded loss, a win: the runs before them are 0, 1, 2. The broken rule reads the run after the record.
        var want = Br("losses") ? new[] { 1, 2, 0 } : new[] { 0, 1, 2 };
        void Runs(string mode, Profile p, Action<int, bool> record)
        {
            p.TakeLossRunBefore();
            var got = new List<int>();
            var twice = new List<int>();
            foreach (var (winner, conceded) in new[] { (1, false), (1, true), (0, false) })
            {
                record(winner, conceded);
                got.Add(p.TakeLossRunBefore());
                twice.Add(p.TakeLossRunBefore());
            }
            Check($"{mode}: a loss, a conceded loss, a win read {string.Join(", ", got)} (want {string.Join(", ", want)}), then {string.Join(", ", twice)} once taken",
                got.SequenceEqual(want) && twice.All(t => t == -1));
        }
        var c1 = CareerTest.Fresh();
        Check("no result yet: -1", c1.TakeLossRunBefore() == -1);
        Runs("circuit", c1, (w, c) => circuits.Record(c1, 0, 0, w, conceded: c));
        var c2 = CareerTest.Fresh();
        Runs("Tag Cup", c2, (w, c) => circuits.RecordTag(c2, 0, 0, w, conceded: c));
        var c3 = CareerTest.Fresh();
        Runs("guest", c3, (w, c) => GuestList.Record(c3, circuits, camp.Guests.All[0], false, w, conceded: c));
        var c4 = Veteran();
        Runs("Library cup", c4, (w, c) => library.Record(c4, 0, 0, w, loaner: false, built: true, conceded: c));
        var c5 = Veteran();
        Runs("Every Era", c5, (w, c) => library.RecordFinal(c5, 0, w, "classic", conceded: c));
        var decks = Directory.GetFiles(Path.Combine(env.Root, "decks"), "*.ydk", SearchOption.AllDirectories).Select(f => Path.GetFileNameWithoutExtension(f)!).ToHashSet();
        var ladder = Ladder.Load(Path.Combine(env.Root, "campaign", Ladder.FileName), camp.Roster, decks.Contains);
        var c6 = Veteran();
        if (ladder.Opener != null) c6.Wins[ladder.Opener.Id] = 1;
        var seat = ladder.Next(c6, c6.Ladder, library)!;
        Runs("Ladder", c6, (w, c) => ladder.Record(c6, c6.Ladder, library, seat, w, conceded: c));

        var alley = AlleyTest.Load(env.Cards, env.Root, camp.Printings, camp.Roster, library);
        var c7 = AlleyTest.Opened(camp.Starter, env.Cards, camp.Printings, library, 0x5EC2);
        int table = alley.Data.IndexOf("dumpster-row");
        Runs("alley", c7, (w, c) =>
        {
            var o = BackAlley.Lineup(c7, alley.Data, table, alley.Ctx).First(x => x.Seat == BackAlley.NextSeat(c7, alley.Data, table));
            if (Ante.Hold(c7, alley.Data, table, o, null, _ => 0, alley.Ctx) == null) throw new InvalidOperationException("the alley duel couldn't start");
            BackAlley.Record(c7, alley.Data, table, w, 12, 0, alley.Ctx, conceded: c);
        });

        // A bracket's loss ends it, so the run comes from entering the same Locals again: until a match you lost before is won.
        {
            var p = Veteran();
            p.Earn(Ledger.Debug, 1_000_000);
            var ratings = DeckRatings.Load(Path.Combine(env.Root, "campaign", DeckRatings.FileName));
            for (int c = 0; c < library.Cups.Count; c++) for (int m = 0; m < library.Cups[c].Matches.Count; m++) library.Record(p, c, m, 0, loaner: false, built: true, deck: "mine");
            int cup = Enumerable.Range(0, library.Cups.Count).First(c => library.Cups[c].Locals.Count == Brackets.LocalsPerCup);
            p.TakeLossRunBefore();
            var got = new List<int>();
            var wanted = new List<int>();
            for (int entry = 0; entry < 60 && !(got.Count > 0 && wanted[^1] > 0); entry++)
            {
                var b = Brackets.EnterLocals(p, library, cup, ratings, "mine") ?? throw new InvalidOperationException("Locals couldn't be entered");
                int before = p.LossesInARow(Brackets.Key(b, b.YourMatch()));
                Brackets.StartYours(b);
                Brackets.RecordYours(p, library, b, before > 0 ? 0 : 1, loaner: false);
                wanted.Add(Br("losses") ? before + 1 : before);
                got.Add(p.TakeLossRunBefore());
                Brackets.SkipToEnd(b);
                Brackets.Finish(p, library, b, null);
            }
            Check($"Locals entered {got.Count} times, lost at new matches, won at one lost before: {string.Join(", ", got)} (want {string.Join(", ", wanted)}); then {p.TakeLossRunBefore()}",
                got.SequenceEqual(wanted) && got[^1] >= 1);
        }

        // The Weekend Cup's final is best of three: a game lost, then one won, at one match.
        {
            var w = new WeekendTest.Env(env.Root) { Scratch = env.Scratch };
            var rig = new WeekendTest.Rig(w, w.Save());
            if (rig.Enter("intermediate") == null) throw new InvalidOperationException("the Weekend Cup couldn't be entered");
            for (int i = 0; i < 3; i++) if (rig.Duel(0) == null) throw new InvalidOperationException($"no Swiss round {i + 1}");
            rig.CloseUp();
            if (rig.Duel(0) == null) throw new InvalidOperationException("no semi-final");
            rig.P.TakeLossRunBefore();
            var got = new List<int>();
            foreach (var winner in new[] { 1, 0 })
            {
                if (rig.Duel(winner) == null) throw new InvalidOperationException("no final game");
                got.Add(rig.P.TakeLossRunBefore());
            }
            var wanted = Br("losses") ? new[] { 1, 0 } : new[] { 0, 1 };
            Check($"Weekend Cup final, a game lost then one won: {string.Join(", ", got)} (want {string.Join(", ", wanted)}); then {rig.P.TakeLossRunBefore()}", got.SequenceEqual(wanted));
        }

        // A duel left mid-way is settled as a conceded loss at the next load (LiveDuels.Settle): it counts in the run, and AfterDuel takes
        // the run it leaves, so nothing waits for the next duel.
        {
            var guest = camp.Guests.All[0];
            var kinds = new (string what, Profile p, LiveDuel live, Action<Profile> win)[]
            {
                ("circuit", CareerTest.Fresh(), new LiveDuel { Kind = LiveDuels.Circuit, Event = 0, Match = 0 }, p => circuits.Record(p, 0, 0, 0)),
                ("Tag Cup", CareerTest.Fresh(), new LiveDuel { Kind = LiveDuels.TagCup, Event = 0, Match = 0 }, p => circuits.RecordTag(p, 0, 0, 0)),
                ("guest", CareerTest.Fresh(), new LiveDuel { Kind = LiveDuels.Guest, Guest = guest.Character.Id }, p => GuestList.Record(p, circuits, guest, false, 0)),
                ("Library cup", Veteran(), new LiveDuel { Kind = LiveDuels.Cup, Event = 0, Match = 0 }, p => library.Record(p, 0, 0, 0, loaner: false, built: true)),
                ("Every Era", Veteran(), new LiveDuel { Kind = LiveDuels.Round, Event = 0 }, p => library.RecordFinal(p, 0, 0, "classic")),
                ("Ladder", Veteran(), new LiveDuel { Kind = LiveDuels.Ladder, Guest = seat.Key }, p => ladder.Record(p, p.Ladder, library, seat, 0)),
            };
            foreach (var (what, p, live, win) in kinds)
            {
                if (what == "Ladder" && ladder.Opener != null) p.Wins[ladder.Opener.Id] = 1;
                p.TakeLossRunBefore();
                var left = new List<string>();
                for (int i = 0; i < 5; i++)
                {
                    p.LiveDuel = new LiveDuel { Kind = live.Kind, Event = live.Event, Match = live.Match, Guest = live.Guest };
                    var s = LiveDuels.Settle(p, circuits, library, camp.Guests, ladder: ladder, career: env.Data);
                    int waiting = p.TakeLossRunBefore();
                    if (s?.Career == null || s.Career.Finds.Count > 0 || waiting != -1 || p.LiveDuel != null)
                        left.Add($"settle {i + 1}: {(s?.Career == null ? "not counted" : $"found [{Ids(s.Career.Finds)}]")}, {waiting} waiting");
                }
                win(p);
                var context = Won("ryo");
                context.LostRun = -1;
                context.Mode = CareerMode.Circuit;
                context.Reward = new DuelReward();
                var finds = env.Data.AfterDuel(p, Plain(env.Cards), context).Finds.Select(e => e.Def.Id).ToList();
                int wantRun = Br("losses") ? 4 : 5;
                Check($"{what} left mid-way five times, then won: the settling finds nothing and leaves no run{Short(left, 2)}; the win's LostRun {context.LostRun} (want {wantRun}) finds [{string.Join(", ", finds)}]",
                    left.Count == 0 && context.LostRun == wantRun && finds.SequenceEqual(new[] { "second-cup", "stubborn" }));
            }
        }

        // AfterDuel takes it: no part of the app has to pass it on.
        {
            var p = CareerTest.Fresh();
            CareerContext last = null!;
            CareerResult Play(int winner, bool conceded = false, CareerMode mode = CareerMode.Circuit, bool record = true)
            {
                var reward = record ? circuits.Record(p, 0, 0, winner, conceded: conceded) : null;
                var s = Plain(env.Cards);
                s.Tally.Winner = winner;
                last = CareerTest.Ctx(winner: winner, mode: mode, reward: reward, end: conceded ? DuelEnd.Conceded : DuelEnd.Natural, opponent: "ryo");
                return env.Data.AfterDuel(p, s, last);
            }
            Play(1);
            for (int i = 0; i < 4; i++) Play(1, conceded: true);
            var won = Play(0);
            Check($"one loss and four concessions, then the win: LostRun {last.LostRun} (want 5), found {Ids(won.Finds)}; the run is taken ({p.TakeLossRunBefore()})",
                last.LostRun == 5 && won.Finds.Select(e => e.Def.Id).SequenceEqual(new[] { "second-cup", "stubborn" }) && p.TakeLossRunBefore() == -1);
            foreach (var mode in new[] { CareerMode.Road, CareerMode.Capsule })
            {
                p = CareerTest.Fresh();
                for (int i = 0; i < 6; i++) circuits.Record(p, 0, 0, i < 5 ? 1 : 0);   // a run of 5 waits, untaken
                var r = Play(0, mode: mode, record: false);
                int after = p.TakeLossRunBefore();
                Check($"{mode} with a stale run of 5 waiting: LostRun {last.LostRun} (want -1), found [{Ids(r.Finds)}], none left ({after})", last.LostRun == -1 && r.Finds.Count == 0 && after == -1);
            }
        }
    }

    // ---------------- 6. keepsake ----------------

    private static void Step6Keepsake(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 6. The Last Line's keepsake (3.2):");
        const string id = Keepsakes.SecretPrefix + "last-line";
        var valid = new[] { "secret:last-line", "secret:a", "secret:" + new string('a', 40) };
        var invalid = new[] { "secret:", "secret:A b", "secret:Last-line", "secret:" + new string('a', 41), "secret:a:b", "Secret:a" };
        var wrong = valid.Where(v => !Keepsakes.ValidId(v)).Concat(invalid.Where(Keepsakes.ValidId)).Select(v => $"\"{v}\"").ToList();
        Check($"valid ids: {string.Join(", ", valid.Take(2))} and one of 40; not \"secret:\", \"secret:A b\" or one of 41{Short(wrong)}", wrong.Count == 0);

        var alley = AlleyTest.Load(env.Cards, env.Root, env.Camp.Printings, env.Camp.Roster, env.Camp.Library);
        var p = AlleyTest.OrvelOpen(env.Camp.Starter, env.Cards, env.Camp.Printings, env.Camp.Library, 0x5EC6);
        p.Career.BackfillDone = true;
        var before = p.Collection.All.Select(c => c.Id).ToHashSet();
        env.Meet(p, "last-line");
        var given = p.Collection.All.Where(c => !before.Contains(c.Id)).ToList();
        Check($"finding it gives {given.Count} copy", given.Count == 1);
        if (given.Count != 1) return;
        var k = given[0];
        Check($"it is {k.Code}, {k.Rarity}, slab {k.Slab}, paid {k.Paid}, \"{k.Keepsake}\"", k.Code == MysticalElf && k.Rarity == Rarity.SuperRare && k.Slab == 0 && k.Paid == 0
            && k.Keepsake == id && k.IsKeepsake && Keepsakes.IsSecret(k) && !Keepsakes.IsRoad(k) && p.Seen.Contains(Keepsakes.SeenKey(id)));
        Refusals(p, k, "as given");
        k.Paid = 5000;
        Refusals(p, k, "with Paid raised to 5,000 by hand");
        k.Paid = 0;
        var q = env.Reload(p);
        var back = q.Collection.All.Where(c => c.Keepsake == id).ToList();
        Check($"it survives save and load ({back.Count} copy)", back.Count == 1 && back[0].Id == k.Id && back[0].Code == k.Code && back[0].Rarity == k.Rarity && back[0].Slab == 0
            && back[0].Paid == 0 && back[0].Grade == k.Grade && Keepsakes.IsSecret(back[0]));
        if (back.Count == 1) Refusals(q, back[0], "after the load");

        void Refusals(Profile save, CardCopy copy, string when)
        {
            int none(uint _) => 0;
            int dp = save.Dp;
            string sellWant = Br("keepsake") ? Keepsakes.SellGus : Keepsakes.SellSecret;
            var sell = SellDesk.Blocked(save, copy, none);
            int paid = SellDesk.Sell(save, copy, none);
            var desk = GradingDesk.Blocked(save, copy, false, none);
            var express = GradingDesk.Blocked(save, copy, true, none);
            GradingDesk.Submit(save, copy, false, none);
            var ante = Ante.Blocked(save, AlleyTier.Orvel, null, copy, none, alley.Ctx);
            // A trade that would take it, were it not a keepsake: the cheapest card someone offers.
            var trader = env.Camp.Roster.Select(r => r.Id).OrderBy(x => x, StringComparer.Ordinal).First(who => { save.Unlocks.Add("bondtrade:" + who); return env.Unlocks.TradeOffers(save, who).Count > 0; });
            var trade = env.Unlocks.Trade(save, trader, env.Unlocks.TradeOffers(save, trader).Last(), copy, none, out var refused);
            Check($"{when}: the Sell desk says \"{sell}\" (want \"{sellWant}\") and pays {paid}; the Grading Desk \"{desk}\"; Orvel and {trader}'s trade refuse; SellPrice {save.Collection.SellPrice(copy)}",
                sell == sellWant && paid == 0 && desk == Keepsakes.DeskSecret && express == Keepsakes.DeskSecret && !copy.AtDesk && ante == Keepsakes.OrvelRefusal && trade == null
                && refused == Keepsakes.TradeRefusal && save.Collection.SellPrice(copy) == 0 && save.Dp == dp && save.Collection.All.Contains(copy)
                && !Ante.Stakeable(save, none, 0).Contains(copy));
        }
    }

    // ---------------- 7. save ----------------

    private static void Step7Save(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 7. The save (section 5: no new line):");
        Check($"the twin data has no secret and every listed entry ({env.Listed.All.Count})", Secrets.All(env.Listed).Count == 0 && env.Listed.All.Select(d => d.Id).SequenceEqual(env.Data.All.Where(d => !d.Hidden).Select(d => d.Id)));
        string Played(Accomplishments data)
        {
            var p = CareerTest.Fresh();
            p.Collection.Salt = 0x5EC7;
            p.Started = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < 6; i++)
            {
                var s = CareerTest.Full(env.Cards);
                int winner = i == 3 ? 1 : 0;
                s.Tally.Winner = winner;
                var c = CareerTest.Ctx(winner: winner, opponent: "kit", reward: env.Camp.Circuits.Record(p, 0, i % 3, winner));
                c.LostRun = 0;
                data.AfterDuel(p, s, c);
            }
            return env.Save(p);
        }
        string with = Played(env.Data), without = Played(env.Listed);
        if (Br("save")) without += "secretlog 1\n";
        Check($"six duels with nothing found write the same {with.Length:N0} bytes with and without the secrets' data (want {without.Length:N0})", with == without);

        var found = AlleyTest.Opened(env.Camp.Starter, env.Cards, env.Camp.Printings, env.Camp.Library, 0x5EC8);
        found.Career.BackfillDone = true;
        foreach (var (id, _) in env.Duels) env.Meet(found, id);
        string text = env.Save(found);
        var loaded = env.Load(text);
        Check($"a save with all 14 found loads back equal ({text.Length:N0} bytes)", env.Save(loaded) == text && Secrets.FoundCount(loaded, env.Data) == 14);
        var keys = text.Split('\n').Select(l => l.Split(' ')[0]).Distinct().Except(with.Split('\n').Select(l => l.Split(' ')[0])).Where(k => k.StartsWith("secret")).ToList();
        Check($"no line of its own{Short(keys)}", keys.Count == 0);

        // The save says found, but the rewards are gone (an older build, a hand edit): the load gives none of them.
        foreach (bool old in new[] { false, true })
        {
            var stripped = string.Join("\n", text.Split('\n').Where(l => !l.Contains("secret:last-line") && !l.Contains(Accomplishments.PosterSeenPrefix)));
            var p = env.Load(stripped);
            if (old) p.Career.BackfillDone = false;
            int tokens = p.Tokens, copies = p.Collection.All.Count(), seen = p.Seen.Count;
            string earned = string.Join(",", p.Career.Earned.Where(e => env.Data.Find(e.Key)?.Hidden == true).Select(e => $"{e.Key} {e.Value.Times}"));
            var r = env.Data.Backfill(p);
            // The old save's back-fill pays listed tiers' tokens, never a secret's.
            int due = r.Earned.SelectMany(e => e.Rewards).Where(x => x.Kind == "tokens").Sum(x => x.Amount);
            bool clean = r.Finds.Count == 0 && !r.Earned.Any(e => e.Def.Hidden) && p.Tokens == tokens + due && p.Collection.All.Count() == copies
                         && string.Join(",", p.Career.Earned.Where(e => env.Data.Find(e.Key)?.Hidden == true).Select(e => $"{e.Key} {e.Value.Times}")) == earned
                         && !p.Seen.Any(s => s.Contains("secret:") || PosterTable.Any(t => s == Accomplishments.PosterSeenPrefix + t.id)) && (old || p.Seen.Count == seen);
            Check($"loading grants nothing for finds whose rewards are gone{(old ? ", the back-fill due too" : "")}: {p.Tokens - tokens - due} tokens, {p.Collection.All.Count() - copies} copies, no key", clean);
        }
    }

    // ---------------- 8. listing ----------------

    private static void Step8Listing(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 8. What the lists show (3.2):");
        var data = env.Data;
        var p = CareerTest.Fresh();
        Check($"Listed hides all 14 on a new save", !data.Listed(p).Any(d => d.Hidden) && data.Listed(p).Count > 0);
        bool Titled(string id) => data.TitlesListed(p).Any(t => t.Id == id);
        bool wantTitle = Br("listing");
        Check($"TitlesListed has {data.TitlesListed(p).Count} titles (want 26) and names no secret's (One to Spare listed: {Titled("one-to-spare")}, want {wantTitle})",
            data.TitlesListed(p).Count == 26 && Titled("one-to-spare") == wantTitle && !TitleTable.Skip(1).Any(t => Titled(t.id)));
        env.Meet(p, "one-to-spare");
        Check("once found, it is in Listed and its title in TitlesListed; the other three aren't", data.Listed(p).Where(d => d.Hidden).Select(d => d.Id).SequenceEqual(new[] { "one-to-spare" })
            && Titled("one-to-spare") && !TitleTable.Skip(1).Any(t => Titled(t.id)) && data.TitlesListed(p).Count == 27);
        Check("SecretOnly: the 4 titles and 4 posters, no listed one, nothing unknown", TitleTable.All(t => data.SecretOnly("title", t.id)) && PosterTable.All(t => data.SecretOnly("poster", t.id))
            && data.Titles.Count(t => data.SecretOnly("title", t.Id)) == 4 && data.Posters.Count(t => data.SecretOnly("poster", t.Id)) == 4 && !data.SecretOnly("title", "nobody"));
        string key = Accomplishments.PosterSeenPrefix + "exact-change";
        bool early = p.Seen.Contains(key);
        env.Meet(p, "exact-change");
        Check($"Exact Change's poster key: {(early ? "there" : "absent")} before the find, {(p.Seen.Contains(key) ? "there" : "absent")} after; no other secret's", !early && p.Seen.Contains(key)
            && !PosterTable.Where(t => t.id != "exact-change").Any(t => p.Seen.Contains(Accomplishments.PosterSeenPrefix + t.id)));

        string Career(string id, bool hidden) => $"acc: {id} | career | {id}\ntext: t\ncount: career.wins\ntiers: 1\npays: poster:{id}\n{(hidden ? "hidden: note | place\nfind: few\n" : "")}poster: {id} | P | T | #112233\n";
        foreach (bool hidden in new[] { true, false })
        {
            var fx = env.Parse(Career("line", hidden));
            var old = new Profile();
            old.Wins["vera"] = 5;
            var back = fx.Backfill(old);
            var next = CareerTest.Fresh();
            var r = fx.AfterDuel(next, Plain(env.Cards), Won("ryo"));
            if (hidden) Check($"a hidden career line: the back-fill skips it ({back.Earned.Count} earned); a win finds it with no careertrophy ({string.Join(" ", r.Events)})",
                fx.Problems.Count == 0 && back.Earned.Count == 0 && !Secrets.Found(old, "line") && r.Finds.Count == 1 && r.Events.Contains("accomplish:line") && !r.Events.Contains("careertrophy"));
            else Check($"the same line listed: back-filled, and a win raises careertrophy ({string.Join(" ", r.Events)})", fx.Problems.Count == 0 && back.Earned.Count == 1 && r.Events.Contains("careertrophy"));
        }

        var three = new[] { "endlp", "lasthit", "exact" };
        var run = env.Camp.Drive(env.Camp.Save(0), data: data);
        var (stats, context) = env.Duels.First(d => d.id == "exact-change").make(run.P);
        run.Duel(context, stats);
        Check($"endlp, lasthit and exact are SecretKeys, not in Keys nor the day's {run.P.Career.DayBuckets.Count} buckets", DuelStats.SecretKeys.SequenceEqual(three) && !DuelStats.Keys.Intersect(three).Any()
            && !three.Any(CareerStats.IsDayBucketKey) && run.P.Career.DayBuckets.Count > 0 && !run.P.Career.DayBuckets.Keys.Intersect(three).Any());

        // FindNow (F12): a duel's rewards, record and events, once.
        var f = CareerTest.Fresh();
        var now = data.FindNow(f, "overkill");
        Check($"FindNow finds once ({string.Join(" ", now.Events)}, {f.Tokens} token); again, a listed or an unknown id: nothing",
            now.Finds.Count == 1 && f.Tokens == 1 && now.Events.SequenceEqual(new[] { "accomplish:overkill", Secrets.FirstEvent }) && Secrets.Found(f, "overkill")
            && new[] { "overkill", "knockout", "nobody" }.All(id => data.FindNow(f, id) is var r && r.Earned.Count == 0 && r.Events.Count == 0) && f.Tokens == 1);
    }

    // ---------------- 9. triggers ----------------

    private static void Step9Triggers(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 9. The scenes and the hints (3.2, 3.3):");
        var cups = new[] { "gus-second-cup", "gus-back-pages", "gus-second-cup-again" };
        // One result's scenes, as the app plays them: due from its events, then seen.
        List<string> Play(Profile p, CareerResult r)
        {
            var due = env.Story.Pending(p, r.Events);
            foreach (var s in due) Story.MarkSeen(p, s);
            return due.Select(s => s.Id).ToList();
        }
        var a = CareerTest.Fresh();
        var r1 = env.Meet(a, "plain-truth");
        Play(a, r1);
        var r2 = env.Meet(a, "exact-change");
        int first = r1.Events.IndexOf(Secrets.FirstEvent);
        Check($"the first find raises {string.Join(" ", r1.Events)}; the second {string.Join(" ", r2.Events)}: {Secrets.FirstEvent} once, after accomplish:",
            first > r1.Events.IndexOf("accomplish:plain-truth") && r1.Events.Count(e => e == Secrets.FirstEvent) == 1 && !r2.Events.Contains(Secrets.FirstEvent) && r2.Events.Contains("accomplish:exact-change"));

        void Order(string what, string[][] want, params Func<Profile, CareerResult>[] duels)
        {
            var p = CareerTest.Fresh();
            var got = duels.Select(d => Play(p, d(p)).Where(cups.Contains).ToArray()).ToList();
            Check($"{what}: {string.Join(" / ", got.Select(g => g.Length == 0 ? "none" : string.Join(" + ", g)))} (want {string.Join(" / ", want.Select(g => g.Length == 0 ? "none" : string.Join(" + ", g)))})",
                got.Count == want.Length && got.Zip(want, (g, w) => g.SequenceEqual(w)).All(x => x));
        }
        CareerResult Cup(Profile p) => env.Meet(p, "second-cup");
        CareerResult Truth(Profile p) => env.Meet(p, "plain-truth");
        CareerResult Both(Profile p)
        {
            var (s, c) = env.Duels.First(d => d.id == "plain-truth").make(p);
            c.LostRun = 1;
            return env.Data.AfterDuel(p, s, c);
        }
        Order("Second Cup first, then another", new[] { new[] { cups[0] }, Array.Empty<string>() }, Cup, Truth);
        // The broken rule: both variants play.
        Order("another first, then Second Cup", new[] { new[] { cups[1] }, Br("triggers") ? new[] { cups[0], cups[2] } : new[] { cups[2] } }, Truth, Cup);
        Order("both in one duel", new[] { new[] { cups[0] } }, Both);
        Order("Second Cup met again", new[] { new[] { cups[0] }, Array.Empty<string>() }, Cup, Cup);

        const string text = "pool: footer\nhint: a\nold-gus: Hint\n\npool: footer\nfound: a\nfound: b\nold-gus: Found\n\npool: footer\nunfound: a\nunfound: b\nold-gus: Unfound\n\npool: footer\nold-gus: Plain\n";
        var own = ShopVoice.Parse(text);
        var merged = ShopVoice.Parse("pool: footer\nold-gus: Host\n");
        merged.Merge(ShopVoice.Parse(text));
        foreach (var (what, voice, host) in new[] { ("a voice", own, ""), ("a merged voice", merged, "Host ") })
        {
            string Lines(params string[]? found)
            {
                voice.SecretFound = found == null ? null : id => found.Contains(id);
                var p = CareerTest.Fresh();
                return string.Join(" ", Enumerable.Range(0, 40).Select(t => voice.Peek("footer", p, env.Camp.Circuits, new Dictionary<string, string>(), t)?.Text ?? "").Where(s => s.Length > 0).Distinct().OrderBy(s => s, StringComparer.Ordinal));
            }
            string none = Lines(null), start = Lines(), one = Lines("a"), two = Lines("a", "b");
            string Want(params string[] w) => string.Join(" ", w.Concat(host.Length > 0 ? new[] { host.Trim() } : Array.Empty<string>()).OrderBy(s => s, StringComparer.Ordinal));
            Check($"{what}'s gates: unbound [{none}], nothing found [{start}], a [{one}], a and b [{two}]", none == Want("Plain") && start == Want("Plain", "Hint", "Unfound") && one == Want("Plain")
                && two == Want("Plain", "Found") && voice.SecretPools.Count == 3);
        }
    }

    // ---------------- 10. guard ----------------

    /// <summary>Every form Secrets.cs may not hold (it writes no DP), and in Accomplishments.cs a keepsake given past the facts.</summary>
    private static List<string> Findings(string file, string text, bool secrets)
    {
        var found = new List<string>();
        var lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var code = Regex.Replace(Regex.Replace(lines[i], "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\""), @"//.*$", "");
            void Add(string what) => found.Add($"{what} in {file}:{i + 1}");
            if (secrets)
            {
                if (Regex.IsMatch(code, @"\.Earn\s*\(")) Add(".Earn(");
                if (Regex.IsMatch(code, @"\.Spend\s*\(")) Add(".Spend(");
                if (Regex.IsMatch(code, @"\bDp\s*(\+\+|--|[-+*/]?=(?!=))|(\+\+|--)\s*[\w.]*\bDp\b")) Add("a DP write");
                if (Regex.IsMatch(code, @"\b(DpEarned|DpSpent)\b")) Add("the ledger's totals");
            }
            else
                foreach (Match m in Regex.Matches(code, @"(\w+\s*\.\s*)?\bGiveKeepsake\b"))
                    if (Regex.Replace(m.Groups[1].Value, @"\s", "") != "Facts.") Add("GiveKeepsake past Facts");
        }
        return found;
    }

    private static void Step10Guard(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 10. The source guard (3.4):");
        string Source(string f) => File.ReadAllText(Path.Combine(env.Root, "src", "Ygo.Engine", "Campaign", f));
        var secrets = Findings("Secrets.cs", Source("Secrets.cs"), secrets: true);
        Check($"Secrets.cs has no .Earn(, .Spend( or DP write{Short(secrets)}", secrets.Count == 0);
        var acc = Findings("Accomplishments.cs", Source("Accomplishments.cs"), secrets: false);
        int uses = Regex.Matches(Source("Accomplishments.cs"), @"\bFacts\.GiveKeepsake\(").Count;
        Check($"Accomplishments.cs gives keepsakes only through Facts ({uses} call){Short(acc)}", acc.Count == 0 && uses == 1);
        var forms = new[] { "p.Earn(kind, 5);", "p.Spend(kind, 5);", "p.Dp += 5;", "p.Dp = 5;", "p.Dp++;", "p.Dp -= 5;", "p.DpEarned[kind] = 5;" };
        var clean = new[] { "// p.Earn(kind, 5);", "var s = \".Earn(\";", "if (p.Dp == 5) return;", "int n = p.Dp;" };
        int caught = forms.Count(f => Findings("probe", f, secrets: true).Count > 0);
        int past = new[] { "unlocks.GiveKeepsake(p, 1, r, 0, id);", "GiveKeepsake(p, 1, r, id);" }.Count(f => Findings("probe", f, secrets: false).Count == 1);
        int false1 = clean.Count(f => Findings("probe", f, secrets: true).Count > 0) + Findings("probe", "Facts.GiveKeepsake(p, 1, r, id);", secrets: false).Count;
        int want = Br("guard") ? 0 : forms.Length;
        Check($"a probe: {caught} of {forms.Length} DP forms caught (want {want}), {past} of 2 keepsake forms, {false1} false alarms", caught == want && past == 2 && false1 == 0);
    }
}

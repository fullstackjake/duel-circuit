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
    /// <summary>A card that is nobody's signature: the near misses' finisher.</summary>
    private const uint OtherFinisher = 91152256;

    /// <summary>Section 2's table: id, name, need, tag, pays, find.</summary>
    internal static readonly (string id, string name, string need, bool tag, string pays, string find)[] Table =
    {
        ("second-cup", "Second Cup", "won lostrun>=1", true, "scene:gus-second-cup", "most"),
        ("plain-truth", "Plain Truth", "won monsters>=5 monsters==normalmon extrakinds==0", false, "poster:plain-truth", "curious"),
        ("fortress", "Fortress Patience", "won vs:old-gus attacks==0", false, "scene:gus-patience", "few"),
        ("keychain", "The Keychain", "won vs:vera finisher:sig:vera", false, "poster:keychain scene:vera-keychain", "curious"),
        ("patience-weapon", "Patience Is a Weapon", "won finisher:sig:hollis", false, "scene:hollis-patience", "curious"),
        ("exact-change", "Exact Change", "won exact==1 lasthit<=1000", false, "poster:exact-change", "curious"),
        ("one-to-spare", "One to Spare", "won endlp==1", false, "title:one-to-spare", "few"),
        ("stubborn", "Stubborn", "won lostrun>=5", true, "scene:vera-stubborn title:stubborn", "curious"),
        ("thousand-cuts", "Thousand Cuts", "won bighit<=500 dealt>=8000", false, "title:thousand-cuts", "few"),
        ("first-page", "The First Page", "won vs:old-gus seen:gift-ines", false, "scene:gus-2005", "curious"),
        ("sixty-cards", "Sixty Cards", "won vs:ines decksize==60 found:first-page", false, "scene:ines-2005 poster:first-page", "curious"),
        ("last-line", "The Last Line", "won tag vs:ines partner:goat-control found:sixty-cards", true, "keepsake:15025844:super scene:ines-last-line", "few"),
        ("four-hours", "Four Hours", "won vs:goat-control turns>=30", false, "scene:wren-four-hours title:four-hours", "few"),
        ("overkill", "Overkill", "won bighit>=20000", false, "tokens:1", "few"),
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
    private static DuelStats Scripted(ICardDataProvider cards, params byte[][] messages)
    {
        var tally = new DuelTally(cards, 0);
        var stats = new DuelStats(tally, cards);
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

    private static void Finisher(DuelStats s, uint code)
    {
        s.Tally.FinisherCode = code;
        s.Tally.Finisher = DuelTally.Finish.Effect;
    }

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
            ("keychain", _ => (With(s => Finisher(s, signatureOf("vera"))), Won("vera"))),
            ("patience-weapon", _ => (With(s => Finisher(s, signatureOf("hollis"))), Won("ryo"))),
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
            "endlp==1", "lasthit<=1000", "exact==1", "decksize==60", "monsters==normalmon", "dealt>=taken", "taken<=dealt",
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
            foreach (var c in new[] { "vs:vera", "partner:kit", "seen:gift-ines", "found:other", "finisher:sig:vera", "lostrun>=1", "endlp==1", "lasthit<=9", "exact==1", "decksize==60", "monsters==normalmon" })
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
            ("keychain", "another finisher", p => Near(p, "keychain", (s, c) => Finisher(s, OtherFinisher))),
            ("keychain", "no finishing card", p => Near(p, "keychain", (s, c) => s.Tally.FinisherCode = 0)),
            ("patience-weapon", "another finisher", p => Near(p, "patience-weapon", (s, c) => Finisher(s, OtherFinisher))),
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

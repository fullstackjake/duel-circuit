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
/// `--secrets-test [--break step,...]`: the secrets (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.4 and SECRETS-R2-SPEC-2026-12-30.md and
/// SECRETS-R3-SPEC-2026-12-30.md and SECRETS-R4-SPEC-2026-12-30.md 3.4). Twenty-three steps on built duels and scratch saves; `--break` feeds a step the broken rule's expectation
/// (R4's five: data or a save that breaks the rule itself, the expectation as it was), and the run must then fail on that step.
/// </summary>
public static class SecretsTest
{
    /// <summary>The steps `--break` can feed a broken rule's expectation (that step must then fail).</summary>
    public static readonly string[] Breaks = { "data", "grammar", "edges", "once", "losses", "keepsake", "save", "listing", "triggers", "guard", "counters", "decks", "looks", "gift", "events", "week", "bryony", "names",
        "bigweek", "tpack", "oldtimers", "tagcup", "leaks" };

    internal const uint MysticalElf = 15025844;
    /// <summary>Celtic Guardian, a card that is nobody's signature: the near misses' finisher; and a monster bigger than Gearfried.</summary>
    private const uint OtherFinisher = 91152256, BlueEyes = 89631139, BlueEyesAlt = 89631140, Kuriboh = 40640057;

    /// <summary>Section 2's tables, R1's, R2's, R3's then R4's: id, name, need (a career entry's: count: and tiers:), tag, pays, find.</summary>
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
        ("plays-it-out", "Plays It Out", "count career.sinceconcede 15", false, "title:plays-it-out", "curious"),
        ("first-dragon", "First Dragon", "won boss finisher:sig:rookie-ryo", false, "scene:ryos-dragon poster:first-dragon", "curious"),
        ("still-starts", "Still Starts", "won finisher:sig:tink lowlp<=1000", false, "back:machine-oil", "curious"),
        ("no-retreat", "No Retreat", "won vs:brask attacks>=10", false, "back:dented-armor", "curious"),
        ("lend-a-hand", "Lend a Hand", "count career.assists 5", false, "scene:kit-corkboard", "most"),
        ("out-of-the-box", "Out of the Box", "won own boxdeck mode:locals,bracket,weekend", false, "scene:mika-box title:out-of-the-box", "curious"),
        ("mirror", "Mirror Match", "won mirror>=20 seen:tag-night", false, "title:mirror", "curious"),
        ("gem-finish", "Gem Finish", "won gemfinish", false, "scene:odile-gem poster:gem-finish", "few"),
        ("top-of-the-deck", "Top of the Deck", "won seen:penny-lost usedorplayed:code:40640057>=1", false, "scene:penny-top poster:lucky-common", "curious"),
        ("after-you", "After You", "count career.choosesecondwins 10", false, "title:after-you", "curious"),
        ("whisperer", "Deck Whisperer", "won own deckrun>=10", false, "tokens:1", "curious"),
        ("kits-binder", "The Bottom of the Binder", "won tag partner:kit partnerduels>=25 seen:kit-own-deck", true, "recipe:kit-swordsoul scene:kit-binder", "curious"),
        ("rookie-again", "Rookie Again", "ngplus won own vs:rookie-ryo starterdeck", false, "scene:ryo-rookie-again poster:where-it-started", "few"),
        ("ring-the-bell", "Ring the Bell", "event:bell seen:finale", false, "scene:gus-bell title:rang-the-bell", "few"),
        ("twice-on-purpose", "Twice, On Purpose", "event:lessonagain", false, "scene:vera-twice title:on-purpose", "curious"),
        ("early-delivery", "Early Delivery", "event:pickbought on:mon day.duels==0", false, "scene:bryony-arrives", "curious"),
        ("signed-for", "Signed For", "won vs:bryony", false, "keepsake:37265642:common scene:bryony-signed", "most"),
        ("return-address", "Return Address", "event:postcard on:mon found:signed-for", false, "back:parcel-tape scene:bryony-postcard", "few"),
        ("throwback", "Throwback", "on:tue won own deckage>=10", false, "scene:gus-throwback", "curious"),
        ("trade-night", "Trade Night", "on:wed won own decksigs>=3 seen:tag-night", false, "back:trade-binder", "curious"),
        ("homework", "Did the Homework", "on:thu won firsttry scouted", false, "title:homework", "curious"),
        ("ryos-night", "Ryo's Night", "on:fri won tag partner:rookie-ryo youfinished==0 theirs==0 lasthit>=1", true, "scene:ryos-night poster:ryos-night", "curious"),
        ("by-the-window", "By the Window", "on:sun won turns>=20 vs:old-gus,hollis,goat-control", false, "tint:window-seat", "curious"),
        ("counter-fresh", "Fresh Off the Counter", "won mode:weekend tpack", false, "title:counter-fresh", "few"),
        ("all-week", "All Week Long", "won week.windays>=7", true, "poster:all-week", "curious"),
        ("old-timers", "Old Timers' Night", "won found:fortress found:first-page found:four-hours found:throwback", true, "scene:gus-old-timers", "few"),
    };

    /// <summary>The career secrets: the total each counts and its one tier. Every other secret is a duel's or an event's.</summary>
    private static readonly (string id, string key, int tier)[] CareerSecrets =
        { ("plays-it-out", "sinceconcede", 15), ("lend-a-hand", "assists", 5), ("after-you", "choosesecondwins", 10) };

    private static bool IsCareer(string id) => CareerSecrets.Any(c => c.id == id);

    /// <summary>The event secrets, each found by <see cref="Accomplishments.Raise"/> with its event's name, never by a duel.</summary>
    internal static readonly (string id, string raise)[] EventSecrets =
        { ("ring-the-bell", "bell"), ("twice-on-purpose", "lessonagain"), ("early-delivery", "pickbought"), ("return-address", "postcard") };

    internal static bool IsEvent(string id) => EventSecrets.Any(e => e.id == id);

    /// <summary>The secrets that want a day of the week (0 Monday .. 6 Sunday).</summary>
    private static readonly (string id, int day)[] DaySecrets =
        { ("early-delivery", 0), ("return-address", 0), ("throwback", 1), ("trade-night", 2), ("homework", 3), ("ryos-night", 4), ("by-the-window", 6) };

    /// <summary>The secrets that ask for no day by name but are met on one: the Tournament Pack is Saturday's, and All Week Long's fixture has won Monday to Saturday.</summary>
    private static readonly (string id, int day)[] MetOn = { ("counter-fresh", 5), ("all-week", 6) };

    /// <summary>The four stories Old Timers' Night waits for, in the data's order.</summary>
    private static readonly string[] Stories = { "fortress", "first-page", "four-hours", "throwback" };

    /// <summary>The spec's text: column (SECRETS-SPEC-2026-12-01.md 3.2, unchanged by R1; R2 spec 3.3).</summary>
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
        ("plays-it-out", "Play out 15 losses without conceding one in between"),
        ("first-dragon", "Win a circuit final with Ryo's Luster Dragon"),
        ("still-starts", "Finish with Cyber Dragon after falling to 1,000 LP or less"),
        ("no-retreat", "Beat Brask after declaring ten attacks"),
        ("lend-a-hand", "Win five tag duels where your partner lands the last hit"),
        ("out-of-the-box", "Win a bracket duel with a starter or structure deck as sold"),
        ("mirror", "Win with a deck that shares 20 cards with your opponent's"),
        ("gem-finish", "Finish with a card you also own as a Gem Mint 10 slab"),
        ("top-of-the-deck", "Win after playing or using Kuriboh, once Penny let hers go"),
        ("after-you", "Win ten times after winning the toss and choosing to go second"),
        ("whisperer", "Win ten in a row with one deck of yours, unchanged"),
        ("kits-binder", "Play 25 tag duels with Kit, after Kit brings their own deck"),
        ("rookie-again", "In New Game+, beat Ryo with your starter deck, unchanged"),
        ("ring-the-bell", "Ring the shop's old bell in the alley"),
        ("twice-on-purpose", "Pass each of Gus's three lessons twice"),
        ("early-delivery", "On a Monday, buy Gus's Pick before your first duel"),
        ("signed-for", "Beat Bryony on her Monday run"),
        ("return-address", "On a Monday, send a postcard from the Road"),
        ("throwback", "On a Tuesday, win with every card ten years old or more"),
        ("trade-night", "On a Wednesday, win with three rivals' signature cards"),
        ("homework", "On a Thursday, scout an opponent, then win at the first try"),
        ("ryos-night", "On a Friday, let Ryo land the last hit of a tag win"),
        ("by-the-window", "On a Sunday, beat Gus, Hollis or Wren in 20 turns or more"),
        ("counter-fresh", "On a Saturday, win a Weekend Cup round with a card from the day's pack"),
        ("all-week", "Win on every day of one week, Monday to Sunday"),
        ("old-timers", "Hear four of the old crowd's stories"),
    };

    private static readonly (string id, string text)[] TitleTable =
        { ("one-to-spare", "One to Spare"), ("stubborn", "Stubborn"), ("thousand-cuts", "Thousand Cuts"), ("four-hours", "Four Hours"),
          ("plays-it-out", "Plays It Out"), ("out-of-the-box", "Out of the Box"), ("mirror", "Mirror Match"), ("after-you", "After You"),
          ("rang-the-bell", "Rang the Bell"), ("on-purpose", "On Purpose"), ("homework", "Did the Homework"), ("counter-fresh", "Fresh Off the Counter") };

    private static readonly (string id, string title, string tagline, string ink)[] PosterTable =
    {
        ("plain-truth", "Plain Truth", "No tricks. Just the cards.", "#8A8A80"),
        ("exact-change", "Exact Change", "Paid to the point. Some folks keep one back.", "#C8A24A"),
        ("keychain", "The Keychain", "Her sword, your swing", "#B8432F"),
        ("first-page", "The First Page", "Kept in pencil", "#5A6F8A"),
        ("first-dragon", "First Dragon", "Page one of Ryo's notebook, finally", "#2F6FB8"),
        ("gem-finish", "Gem Finish", "Out of the slab and onto the table", "#3FB8A8"),
        ("lucky-common", "Penny's Common", "It likes the top of the deck", "#C8901E"),
        ("where-it-started", "Where It Started", "The deck you walked in with", "#4F8A3F"),
        ("ryos-night", "Ryo's Night", "He got the last hit. He'll tell you.", "#F2C14E"),
        ("all-week", "All Week Long", "Seven squares, seven stars, Gus's pencil", "#1F8A5A"),
    };

    /// <summary>R2's 7 new scenes, R3's 7 and R4's one, each on its secret's find (R2 spec 6; R3's and R4's words files 4).</summary>
    private static readonly (string id, string scene)[] SceneTable =
    {
        ("first-dragon", "ryos-dragon"), ("lend-a-hand", "kit-corkboard"), ("out-of-the-box", "mika-box"), ("gem-finish", "odile-gem"),
        ("top-of-the-deck", "penny-top"), ("kits-binder", "kit-binder"), ("rookie-again", "ryo-rookie-again"),
        ("ring-the-bell", "gus-bell"), ("twice-on-purpose", "vera-twice"), ("early-delivery", "bryony-arrives"), ("signed-for", "bryony-signed"),
        ("return-address", "bryony-postcard"), ("throwback", "gus-throwback"), ("ryos-night", "ryos-night"), ("old-timers", "gus-old-timers"),
    };

    /// <summary>The seven starters' decks, both editions (CampaignState.Starters in the app, which the harness can't read).</summary>
    private static readonly string[] StarterNames = { "classic", "classic-2011", "warriors", "warriors-2011", "zombies", "zombies-2011", "mekk-knight-invoked" };

    private const string GiftDeck = "kit-swordsoul", BrawlHook = "stream:brawl:quarter-final";

    private static readonly string[] HintIds = { "plain-truth", "exact-change", "one-to-spare", "stubborn", "thousand-cuts", "first-page", "first-dragon", "mirror", "after-you",
        "ring-the-bell", "early-delivery", "throwback", "trade-night", "homework", "ryos-night", "all-week", "old-timers" };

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

    /// <summary>The same for the 72 footers the secrets brought (21 in R1, 15 in R2, 30 in R3, 6 in R4), "shopline:footer+#0" first (shop.txt's numbered:). New ones go after them.</summary>
    private const string LateRecord = "63b8b34f6ba187e34aff4e46ff759d9c1ee8e1cd35f705cdd6ac21bc2b99c701d62e4da62b38bfa4dcce"
        + "ac58e1f8c33170e9056b06d41a7820237fc443d165a6f3dd02cc83a1e87d"
        + "afa649c9f382fb1886fdb8fddc9a2370db787c14623438529450c958c487"
        + "cead9be1b89c4666a52e71b28c0eec56ba10d3a98ef0aeee5a8b0b0ffa79"
        + "305db522fd69723ebf1b183c";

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
        Console.WriteLine("\nThe secrets (SECRETS-R1-SPEC, SECRETS-R2-SPEC, SECRETS-R3-SPEC and SECRETS-R4-SPEC 3.4):");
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
                    ("counters", () => Step11Counters(Check, Br, env)),
                    ("decks", () => Step12Decks(Check, Br, env)),
                    ("looks", () => Step13Looks(Check, Br, env)),
                    ("gift", () => Step14Gift(Check, Br, env)),
                    ("events", () => Step15Events(Check, Br, env)),
                    ("week", () => Step16Week(Check, Br, env)),
                    ("bryony", () => Step17Bryony(Check, Br, env)),
                    ("names", () => Step18Names(Check, Br, env)),
                    ("bigweek", () => Step19BigWeek(Check, Br, env)),
                    ("tpack", () => Step20Tpack(Check, Br, env)),
                    ("oldtimers", () => Step21OldTimers(Check, Br, env)),
                    ("tagcup", () => Step22TagCup(Check, Br, env)),
                    ("leaks", () => Step23Leaks(Check, Br, env)),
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

    /// <summary>
    /// How a secret is met: a built duel (<see cref="Make"/>), or a screen event (<see cref="Raise"/>) raised on a save made ready for it.
    /// <see cref="Weekday"/>: the day it wants, or null for any (met with no calendar, then).
    /// </summary>
    internal sealed class Meeting
    {
        public string Id = "", Raise = "";
        public int? Weekday;
        public Func<Profile, (DuelStats stats, CareerContext context)>? Make;
        /// <summary>An event's save: what its other checks read there.</summary>
        public Action<Profile> Ready = _ => { };
    }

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
        /// <summary>How each secret is met, in the data's order; <see cref="Duels"/> is the ones a duel meets.</summary>
        public readonly IReadOnlyList<Meeting> Meetings;
        public readonly IReadOnlyList<(string id, Func<Profile, (DuelStats stats, CareerContext context)> make)> Duels;
        /// <summary>The seven starters and every deck sold ready to play (them and the structure decks), base codes, as the app gives them.</summary>
        public readonly IReadOnlyList<StarterList> Starters;
        public readonly IReadOnlyList<IReadOnlyList<uint>> Boxes;
        public readonly Road Road;
        private readonly SecretFacts _facts;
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
            Starters = StarterNames.Select(n =>
            {
                var d = DeckFile(n);
                return new StarterList { Name = n, Main = Base(d.Main), All = Base(d.Main.Concat(d.Extra).Concat(d.Side)) };
            }).ToList();
            Boxes = Starters.Select(s => s.Main).Concat(Directory.GetFiles(Path.Combine(root, "decks", "structure"), "*.ydk").OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => (IReadOnlyList<uint>)Base(Deck.LoadYdk(f).Main))).ToList();
            Road = Road.Load(Path.Combine(root, "campaign"), Camp.Roster);
            _facts = FactsOf(Unlocks, Cards, Boxes, Starters, Camp.Printings, Camp.Circuits);
            Data = Parse(Text);
            Listed = Parse(WithoutHidden(Text));
            Meetings = Fixtures(cards, _facts, Camp.Circuits);
            Duels = Meetings.Where(m => m.Make != null).Select(m => (m.Id, m.Make!)).ToList();
        }

        public bool SceneExists(string id) => Story.Scenes.Any(s => s.Id == id);

        public Accomplishments Parse(string text)
        {
            var data = Accomplishments.Parse(text, SceneExists);
            data.Facts = _facts;
            return data;
        }

        public SecretFacts Facts => _facts;

        public List<uint> Base(IEnumerable<uint> codes) => codes.Select(c => Banlist.BaseCode(c, Cards)).ToList();

        /// <summary>A shipped deck by its file name.</summary>
        public Deck DeckFile(string name)
        {
            var d = Deck.LoadYdk(Directory.GetFiles(Path.Combine(Root, "decks"), name + ".ydk", SearchOption.AllDirectories).Single());
            d.Name = name;
            return d;
        }

        public StarterList Starter(string name) => Starters.Single(s => s.Name == name);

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

        public Meeting How(string id) => Meetings.First(m => m.Id == id);

        /// <summary>A real calendar over the save, on that day of the week.</summary>
        public GameCalendar On(Profile p, int weekday)
        {
            var c = Camp.Cal(p);
            c.WeekdayOverride = weekday;
            return c;
        }

        /// <summary>The calendar a secret is met with: its day of the week's, or none when any day will do.</summary>
        public GameCalendar? Day(Profile p, string id) => How(id).Weekday is int day ? On(p, day) : null;

        /// <summary><see cref="Accomplishments.AfterDuel"/> on <paramref name="id"/>'s day.</summary>
        public CareerResult After(Profile p, string id, DuelStats stats, CareerContext context, Accomplishments? data = null) => (data ?? Data).AfterDuel(p, stats, context, Day(p, id));

        /// <summary>One result of <paramref name="id"/>'s built duel on this save, or of its event.</summary>
        public CareerResult Meet(Profile p, string id, Accomplishments? data = null)
        {
            var how = How(id);
            if (how.Make == null)
            {
                how.Ready(p);
                return (data ?? Data).Raise(p, how.Raise, Day(p, id));
            }
            var (stats, context) = how.Make(p);
            return After(p, id, stats, context, data);
        }

        /// <summary>
        /// The same through a driver's own calendar, its day of the week set for the meeting. <paramref name="morning"/>: the Pick's event waits
        /// for a day with no duel yet (Close up ends today).
        /// </summary>
        public CareerResult Drive(CalendarTest.Challenges run, Meeting how, bool morning = true)
        {
            if (how.Raise == "pickbought" && morning && run.C.DuelsToday > 0) run.C.CloseUp();
            run.C.WeekdayOverride = how.Weekday;
            try
            {
                if (how.Make != null) { var (s, c) = how.Make(run.P); return run.Duel(c, s); }
                how.Ready(run.P);
                return run.Data.Raise(run.P, how.Raise, run.C);
            }
            finally { run.C.WeekdayOverride = null; }
        }
    }

    internal static CardUnlocks UnlocksOf(ICardDataProvider cards, string root, PrintingIndex printings, PackCatalog catalog, IEnumerable<Personality> roster, Circuits circuits)
    {
        var files = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileNameWithoutExtension).ToDictionary(g => g.Key!, g => g.First());
        Deck? LoadDeck(string name) { if (!files.TryGetValue(name, out var f)) return null; var d = Deck.LoadYdk(f); d.Name = name; return d; }
        return new CardUnlocks(cards, printings, circuits, roster, new HashSet<uint>(), LoadDeck, catalog);
    }

    /// <summary>The facts as the app binds them (3.2, 3.5; R2 3.6; R3 3.2, 3.6): the signature, the base code, the keepsake with no slab, the decks sold.</summary>
    internal static SecretFacts FactsOf(CardUnlocks unlocks, ICardDataProvider cards, IReadOnlyList<IReadOnlyList<uint>> boxes, IReadOnlyList<StarterList> starters,
        PrintingIndex printings, Circuits circuits) => new SecretFacts
    {
        SignatureOf = unlocks.SignatureOf,
        BaseCode = c => Banlist.BaseCode(c, cards),
        GiveKeepsake = (p, code, rarity, id) => unlocks.GiveKeepsake(p, code, rarity, 0, id),
        BoxMains = () => boxes,
        Starters = () => starters,
        FirstYear = c => printings.FirstYear(c, cards.Get(c)?.Alias ?? 0),
        ShopYear = circuits.ShopYear,
        Signatures = () => unlocks.Signatures.Values.Where(c => c != 0).Distinct().ToList(),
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
    internal static DuelStats Plain(ICardDataProvider cards, bool tag = false)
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

    internal static void MarkFound(Profile p, string id)
    {
        if (!p.Career.Earned.TryGetValue(id, out var rec)) p.Career.Earned[id] = new AccRecord { Id = id, Times = 1, First = "2026-12-01" };
        else if (rec.Times == 0) rec.Times = 1;
    }

    /// <summary>A main deck of its own for a fixture: Mystical Elves and one marked card, so no two fixtures share a run of wins.</summary>
    private static List<uint> Elves(int mark, int size = 40) => Enumerable.Repeat(MysticalElf, size - 1).Append((uint)(1000 + mark)).ToList();

    /// <summary>
    /// One built duel (or event) per secret that meets it, in the data's order; Arbitrage.Secrets reads them. A fixture first puts on the save what
    /// its condition reads there (a scene seen, an earlier secret found, a total one short), then returns new stats and a new context:
    /// one duel, counted once.
    /// </summary>
    internal static IReadOnlyList<Meeting> Fixtures(ICardDataProvider cards, SecretFacts facts, Circuits circuits)
    {
        DuelStats With(Action<DuelStats> set, bool tag = false) { var s = Plain(cards, tag); set(s); return s; }
        uint Sig(string who) => facts.SignatureOf(who);
        var made = new (string id, Func<Profile, (DuelStats stats, CareerContext context)> make)[]
        {
            ("second-cup", _ => (Plain(cards), Won("ryo", run: 1))),
            ("plain-truth", _ => (With(s => s.Monsters = s.NormalMonsters = 5), Won("ryo"))),
            ("fortress", _ => (With(s => s.Attacks = 0), Won("old-gus"))),
            ("keychain", _ => (Ended(cards, Sig("vera"), battle: true), Won("vera"))),
            ("patience-weapon", _ => (Ended(cards, Sig("hollis"), battle: false), Won("ryo"))),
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
            ("plays-it-out", p =>
            {
                p.Career.Totals["sinceconcede"] = 14;
                var c = Won("ryo");
                c.Winner = 1;
                return (With(s => s.Tally.Winner = 1), c);
            }),
            ("first-dragon", _ => { var c = Won("ryo"); c.Boss = true; return (Ended(cards, Sig("rookie-ryo"), battle: true), c); }),
            ("still-starts", _ => (Low(cards, Sig("tink"), 1000), Won("ryo"))),
            ("no-retreat", _ => (With(s => s.Attacks = 10), Won("brask"))),
            ("lend-a-hand", p => { p.Career.Totals["assists"] = 4; return (TagHit(cards, you: false), Won("ryo", tag: true, partner: "vera")); }),
            ("out-of-the-box", _ => { var c = Won("ryo"); c.Mode = CareerMode.Locals; c.MainDeck = facts.BoxMains().Last().Reverse().ToList(); return (Plain(cards), c); }),
            ("mirror", p =>
            {
                p.Seen.Add("tag-night");
                var c = Won("ryo");
                c.TheirMain = Enumerable.Repeat(MysticalElf, 20).Concat(Enumerable.Repeat(OtherFinisher, 20)).ToList();
                return (Plain(cards), c);
            }),
            ("gem-finish", p => { GiveSlab(p, OtherFinisher, 10); return (Ended(cards, OtherFinisher, battle: true), Won("ryo")); }),
            ("top-of-the-deck", p => { p.Seen.Add("penny-lost"); return (Scripted(cards, M.Damage(0, 100), FromHand(Kuriboh, 0)), Won("ryo")); }),
            ("after-you", p =>
            {
                p.Career.Totals["choosesecondwins"] = 9;
                var c = Won("ryo");
                c.ChoseSecond = true;
                return (With(s => s.Tally.FirstPlayer = 1), c);
            }),
            // The deck whose nine wins it follows is the one the wrapper below gives this fixture.
            ("whisperer", _ => (Plain(cards), Won("ryo"))),
            ("kits-binder", p =>
            {
                p.Seen.Add("kit-own-deck");
                p.Career.Partners["kit"] = (24, 12);
                return (Plain(cards, tag: true), Won("ryo", tag: true, partner: "kit"));
            }),
            ("rookie-again", p =>
            {
                p.Cycle = Math.Max(1, p.Cycle);
                GiveStarter(p, facts.Starters().First(s => s.Name == "classic"));
                var c = Won("rookie-ryo");
                c.MainDeck = facts.Starters().First(s => s.Name == "classic").Main;
                return (Plain(cards), c);
            }),
            ("signed-for", _ => (Plain(cards), Won("bryony"))),
            // The shop far enough on for a deck of 2002's cards; no marked card, whose year nobody knows.
            ("throwback", p => { OpenShop(p, facts, circuits, 2012); var c = Won("ryo"); c.MainDeck = Old(39, OtherFinisher); return (Plain(cards), c); }),
            ("trade-night", p => { p.Seen.Add("tag-night"); var c = Won("ryo"); c.MainDeck = Old(37, Sig("hollis"), Sig("brask"), Sig("tink")); return (Plain(cards), c); }),
            ("homework", _ => { var c = Won("ryo"); c.Reward = new DuelReward { FirstWin = true }; c.Scouted = true; return (Plain(cards), c); }),
            ("ryos-night", _ => (TagHit(cards, you: false), Won("ryo", tag: true, partner: "rookie-ryo"))),
            ("by-the-window", _ => (With(s => s.Tally.Turns = 20), Won("hollis"))),
            // A card from today's Tournament Pack in the deck, the pack marked as the counter's Buy marks it (step tpack buys real ones).
            ("counter-fresh", p =>
            {
                TournamentShelf.MarkFresh(p.Calendar, new PackSet { Info = new SetInfo { Code = PackSetCode } });
                GivePrinted(p, Kuriboh, PackSetCode);
                var c = Won("ryo");
                c.Mode = CareerMode.Weekend;
                c.MainDeck = Old(39, Kuriboh);
                return (Plain(cards), c);
            }),
            ("all-week", p => { WonOn(p, 0, 1, 2, 3, 4, 5); return (Plain(cards), Won("ryo")); }),
            ("old-timers", p => { foreach (var id in Stories) MarkFound(p, id); return (Plain(cards), Won("ryo")); }),
        };
        var events = new (string id, Action<Profile> ready)[]
        {
            ("ring-the-bell", p => p.Seen.Add("finale")),
            ("twice-on-purpose", _ => { }),
            ("early-delivery", _ => { }),
            ("return-address", p => MarkFound(p, "signed-for")),
        };
        int? Weekday(string id) => DaySecrets.Any(d => d.id == id) ? DaySecrets.First(d => d.id == id).day : MetOn.Any(d => d.id == id) ? MetOn.First(d => d.id == id).day : null;
        var duels = made.Select((d, i) => (d.id, make: (Func<Profile, (DuelStats stats, CareerContext context)>)(p =>
        {
            var (s, c) = d.make(p);
            if (c.MainDeck.All(x => x == MysticalElf)) c.MainDeck = Elves(i, c.MainDeck.Count);
            if (d.id == "whisperer") p.Career.Totals[CareerStats.DeckRunKey(CareerStats.Hash(c.MainDeck))] = 9;
            return (s, c);
        }))).ToList();
        return Table.Where(t => duels.Any(d => d.id == t.id) || events.Any(e => e.id == t.id)).Select(t => IsEvent(t.id)
            ? new Meeting { Id = t.id, Weekday = Weekday(t.id), Raise = EventSecrets.First(e => e.id == t.id).raise, Ready = events.First(e => e.id == t.id).ready }
            : new Meeting { Id = t.id, Weekday = Weekday(t.id), Make = duels.First(d => d.id == t.id).make }).ToList();
    }

    /// <summary>Mystical Elves and these cards.</summary>
    private static List<uint> Old(int elves, params uint[] more) => Enumerable.Repeat(MysticalElf, elves).Concat(more).ToList();

    /// <summary>Circuits won, from the first, until the shop sells that year's sets.</summary>
    private static void OpenShop(Profile p, SecretFacts facts, Circuits circuits, int year)
    {
        for (int c = 0; c < circuits.All.Count && facts.ShopYear(p) < year; c++) Clear(p, circuits, c);
    }

    internal static void Clear(Profile p, Circuits circuits, int circuit)
    {
        for (int m = 0; m < circuits.All[circuit].Matches.Count; m++)
            if (!p.HasWon(circuit, m)) p.MatchWins[Profile.MatchKey(circuit, m)] = 1;
    }

    private const string PackSetCode = "TU06";

    /// <summary>This week's days won, on the save as a running calendar writes them (another week's records dropped, as it does).</summary>
    private static void WonOn(Profile p, params int[] days)
    {
        var career = p.Career;
        int week = p.Calendar.WeekOf(p.Calendar.Day);
        if (career.ChallengeWeek != week) { career.WeekBuckets.Clear(); career.WeekSets.Clear(); career.WeekAccs.Clear(); }
        career.ChallengeWeek = week;
        career.WeekSets[CareerStats.WinDays] = new SortedSet<string>(days.Select(d => d.ToString()), StringComparer.Ordinal);
    }

    /// <summary>A copy of a card printed in that set, once.</summary>
    private static void GivePrinted(Profile p, uint code, string set)
    {
        if (p.Collection.CopiesOf(code).Any(c => PrintingIndex.SetPrefix(c.Set) == set)) return;
        var copy = p.Collection.NewCopy(code, Rarity.Common, CopySource.Pack);
        copy.Set = set + "-EN001";
        copy.Printed = "2011-06";
        p.Collection.Insert(copy);
    }

    /// <summary>A slab of a card on the save, once.</summary>
    private static void GiveSlab(Profile p, uint code, int slab)
    {
        if (p.Collection.CopiesOf(code).Any(c => c.Slab == slab)) return;
        var copy = p.Collection.NewCopy(code, Rarity.Common, CopySource.Reward);
        copy.Slab = slab;
        p.Collection.Insert(copy);
    }

    /// <summary>A starter deck's copies, as <see cref="Profile.New"/> gives them (3 of a card at most), on a save with none.</summary>
    private static void GiveStarter(Profile p, StarterList starter)
    {
        if (p.Collection.All.Any(c => c.Source == CopySource.Starter)) return;
        foreach (var g in starter.All.GroupBy(c => c)) p.Collection.Add(g.Key, Rarity.Common, Math.Min(Collection.DeckCopies, g.Count()), CopySource.Starter);
    }

    /// <summary>An effect activated in the hand (Kuriboh's), by side <paramref name="c"/>.</summary>
    private static byte[] FromHand(uint code, int c) => M.Chain(code, c, Location.Hand, 0, M.FU, 1);

    /// <summary>A win by your monster's attack after damage left you at <paramref name="lp"/> LP; never 5,000 LP behind.</summary>
    private static DuelStats Low(ICardDataProvider cards, uint code, int lp) => Scripted(cards,
        Enumerable.Repeat(M.Damage(1, 900), 8).Append(M.Damage(0, 8000 - lp)).Append(M.NewTurn(1)).Append(M.NewTurn(0)).Append(Place(code, 0, 2)).Concat(Fight(0, 2, -1, 1, 2100)).ToArray());

    /// <summary>A tag win on their LP: by your side's effect while you (or your partner) play, or by their own card's.</summary>
    private static DuelStats TagHit(ICardDataProvider cards, bool you, bool theirs = false) => Scripted(cards, () => you,
        Enumerable.Repeat(M.Damage(1, 900), 8).Prepend(M.Damage(0, 100)).Append(M.NewTurn(1)).Append(M.NewTurn(0))
            .Concat(Chained((OtherFinisher, theirs ? 1 : 0, Hits(2600)))).ToArray());

    private static string Ids(IEnumerable<AccEarned> list) => string.Join(", ", list.Select(e => e.Def.Id));
    private static string Short(IReadOnlyCollection<string> bad, int n = 6) => bad.Count == 0 ? "" : ": " + string.Join("; ", bad.Take(n));

    // ---------------- 1. data ----------------

    private static void Step1Data(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 1. The data (section 2, 3.3):");
        var data = env.Data;
        var hidden = Secrets.All(data);
        Check($"accomplishments.txt parses with 0 problems{Short(data.Problems.ToList())}", data.Problems.Count == 0);
        int want = Table.Length + (Br("data") ? 1 : 0);
        Check($"{hidden.Count} secrets (want {want}), in the spec's order", hidden.Count == want && hidden.Select(d => d.Id).SequenceEqual(Table.Select(t => t.id)));
        var bad = new List<string>();
        foreach (var t in Table)
        {
            var d = data.Find(t.id);
            if (d == null) { bad.Add($"{t.id} missing"); continue; }
            void Same(string what, string got, string wanted) { if (got != wanted) bad.Add($"{t.id} {what} \"{got}\" (want \"{wanted}\")"); }
            Same("scope", d.Scope.ToString(), IsCareer(t.id) ? "Career" : IsEvent(t.id) ? "Event" : "Duel");
            Same("name", d.Name, t.name);
            Same("need", d.Scope == AccScope.Career ? $"count {d.Count} {string.Join(",", d.Tiers)}" : string.Join(" ", d.Need), t.need);
            Same("tag", d.Tag.ToString(), t.tag.ToString());
            Same("pays", d.Pays.Count == 1 ? string.Join(" ", d.Pays[0]) : d.Pays.Count + " groups", t.pays);
            Same("find", d.Find, t.find);
            if (d.HiddenHint.Length == 0 || d.HiddenWhere.Length == 0) bad.Add($"{t.id} has no note or place");
        }
        Check($"each of the {Table.Length} has the spec's scope, name, need, tag, pays and find{Short(bad)}", bad.Count == 0);
        var order = data.All.Select(d => d.Id).ToList();
        Check($"old-timers stands after its four stories ({string.Join(", ", Stories.Append("old-timers").Select(id => order.IndexOf(id)))}), so the duel that finds the fourth finds it", Stories.All(id => order.IndexOf(id) >= 0 && order.IndexOf(id) < order.IndexOf("old-timers")));
        var worded = TextTable.Select(t => (t.id, want: t.text + (Br("data") && t.id == "overkill" ? "." : ""), got: data.Find(t.id)?.Text ?? "")).Where(t => t.got != t.want)
            .Select(t => $"{t.id} \"{t.got}\" (want \"{t.want}\")").ToList();
        Check($"each of the {Table.Length} text: lines is the spec's{Short(worded)}", worded.Count == 0 && TextTable.Select(t => t.id).SequenceEqual(Table.Select(t => t.id)));
        Check("none pays or repeats DP", hidden.All(d => d.Repeat.Count == 0 && !d.Pays.Any(g => g.Any(r => r.Kind == "dp"))));

        var paidTitles = hidden.SelectMany(d => d.Pays.SelectMany(g => g)).Where(r => r.Kind == "title").Select(r => r.Id).ToHashSet();
        var paidPosters = hidden.SelectMany(d => d.Pays.SelectMany(g => g)).Where(r => r.Kind == "poster").Select(r => r.Id).ToHashSet();
        Check($"the {TitleTable.Length} titles ({string.Join(", ", paidTitles)}), by id and words",
            paidTitles.SetEquals(TitleTable.Select(t => t.id)) && TitleTable.All(t => data.Titles.Count(x => x.Id == t.id && x.Text == t.text) == 1));
        Check($"the {PosterTable.Length} posters ({string.Join(", ", paidPosters)}), by title, tagline and ink, no card",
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
                if (word == "usedorplayed" && !(uint.TryParse(Regex.Match(arg, @"^code:(\d+)").Groups[1].Value, out var used) && used == Kuriboh && env.Cards.Get(used)?.Name == "Kuriboh")) refs.Add($"{d.Id}: {check} isn't Kuriboh");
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
                if (r.Kind == "recipe" && !(RecipeBook.IsGift(r.Id) && Directory.GetFiles(Path.Combine(env.Root, "decks"), r.Id + ".ydk", SearchOption.AllDirectories).Length == 1)) refs.Add($"{d.Id}: {r.Id} isn't a gift with a deck file");
            }
        }
        Check($"every character, signature, scene, secret and printing it names is there, each scene: reward on its own accomplish:{Short(refs)}", refs.Count == 0);

        // The card backs and the tint: a secret's is price 0 and opens with that secret, and every such item is some secret's.
        var paidBacks = hidden.SelectMany(d => d.Pays.SelectMany(g => g).Where(r => r.Kind is "back" or "tint").Select(r => $"{r.Id} {r.Kind} 0 secret {d.Id}")).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var roadBacks = env.Road.SouvenirSpecs.Where(x => x.Price == 0 || x.Open.StartsWith("secret", StringComparison.Ordinal)).Select(x => $"{x.Id} {x.Kind} {x.Price} {x.Open}").OrderBy(x => x, StringComparer.Ordinal).ToList();
        Check($"the {paidBacks.Count} card backs and tints the secrets pay (want 4 and 1) are road.txt's {roadBacks.Count} price-0 ones, each opened by the same secret: {string.Join(", ", roadBacks)}{Short(env.Road.Problems.ToList(), 2)}",
            paidBacks.Count(x => x.Contains(" back ")) == 4 && paidBacks.Count(x => x.Contains(" tint ")) == 1 && paidBacks.SequenceEqual(roadBacks) && env.Road.Problems.Count == 0);
        var dares = env.Story.Scenes.Where(s => s.Id == "ngplus-beginner-clear").SelectMany(s => s.Lines).ToList();
        var dare = dares.Count > 0 ? dares[^1] : default;
        Check($"New Game+'s Beginner Circuit scene ends on Ryo's dare (\"{dare.Text}\")", dare.Speaker == "rookie-ryo" && dare.Text.Contains("the deck you first walked in with"));

        // The hints, over shop.txt and the pools merged into it.
        var campaign = Path.Combine(env.Root, "campaign");
        var shopText = File.ReadAllText(Path.Combine(campaign, "shop.txt"));
        var voice = ShopVoice.Parse(shopText);
        voice.Merge(ShopVoice.Parse(File.ReadAllText(Path.Combine(campaign, "shop-hours.txt"))));
        var hints = voice.SecretPools.Where(p => p.hint.Length > 0).ToList();
        var named = voice.SecretPools.SelectMany(p => p.found.Concat(p.unfound).Append(p.hint)).Where(s => s.Length > 0).ToList();
        Check($"{hints.Count} hint pools, all footers: {string.Join(", ", hints.Select(h => h.hint))}; every id a secret's",
            hints.Count == HintIds.Length && hints.All(h => h.hook == "footer") && hints.Select(h => h.hint).OrderBy(s => s).SequenceEqual(HintIds.OrderBy(s => s))
            && named.All(id => data.Find(id)?.Hidden == true));
        var ids = env.Data.All.Where(d => d.Hidden).Select(d => d.Id).ToHashSet();
        var problems = ShopVoice.Parse(shopText + "\npool: footer\nhint: no-such-secret\nold-gus: Hm.\n")
            .Problems(env.Camp.Roster, env.Story.Scenes.Select(s => s.Id), env.Camp.Circuits, isSecret: ids.Contains)
            .Except(ShopVoice.Parse(shopText).Problems(env.Camp.Roster, env.Story.Scenes.Select(s => s.Id), env.Camp.Circuits, isSecret: ids.Contains)).ToList();
        Check($"a hint for an unknown secret is one problem{Short(problems)}", problems.Count == 1);

        // The alley's one hint, in its own file.
        var alleyText = File.ReadAllText(Path.Combine(campaign, "alley-voice.txt"));
        var alleyPools = ShopVoice.Parse(alleyText).SecretPools;
        Check($"alley-voice.txt has {alleyPools.Count} hint pool: {string.Join(", ", alleyPools.Select(h => $"{h.hint} on {h.hook}"))} (want out-of-the-box on {BrawlHook})",
            alleyPools.Count == 1 && alleyPools[0].hook == BrawlHook && alleyPools[0].hint == "out-of-the-box" && alleyPools[0].found.Count == 0 && alleyPools[0].unfound.Count == 0);

        // Plain: an any-time footer line, gated by nothing but its band. Hints: the most that can wait at once, whatever is found.
        var bands = env.Camp.Circuits.All.Select(c => c.Band).Distinct().ToList();
        var rows = new List<string>();
        bool rare = true;
        foreach (var (pools, hook) in new[] { (FooterPools(shopText), "footer"), (FooterPools(alleyText, BrawlHook), BrawlHook) })
        {
            // Only the secrets some pool names: every subset of all of them is 2 to the 40th.
            var gates = pools.SelectMany(p => p.Found.Concat(p.Unfound).Append(p.Hint)).Where(id => id.Length > 0).Distinct().ToList();
            var parts = new List<string>();
            foreach (var band in bands)
            {
                bool In(FooterPool p) => p.Band.Length == 0 || (p.Band.EndsWith("+") ? bands.IndexOf(band) >= bands.IndexOf(p.Band.TrimEnd('+')) : p.Band == band);
                foreach (var mode in new[] { "era", "open" })
                {
                    int plain = pools.Where(p => p.Free && In(p)).Sum(p => p.Count(mode));
                    int most = 0;
                    for (int bits = 0; bits < 1 << gates.Count; bits++)
                    {
                        bool Got(string id) => (bits >> gates.IndexOf(id) & 1) != 0;
                        most = Math.Max(most, pools.Where(p => p.Hint.Length > 0 && In(p) && !Got(p.Hint) && p.Found.All(Got) && !p.Unfound.Any(Got)).Sum(p => p.Count(mode)));
                    }
                    if (most == 0 || plain < 4 * most) rare = false;
                    if (mode == "era") parts.Add($"{band} {most}:{plain}");
                }
            }
            rows.Add($"{hook}: {string.Join(", ", parts)}");
        }
        Check($"on each hook with a hint, in every band, at most 1 hint line to 4 plain ones ({string.Join("; ", rows)})", rare && bands.Count > 0);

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
            listed.Select(l => l.key).Distinct().Count() == listed.Count && apart.Count == 0 && fresh.Count >= 72 && strays.Count == 0 && late.Count == 0);
        Check($"a save that has heard all of those still hears each of the {added.Count} lines added since (want 72 or more) as new; {dead.Count} start out heard{Short(dead, 3)}", added.Count >= 72 && dead.Count == 0);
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

    /// <summary>One hook's pools (shop.txt's footers), read on their own (the engine keeps them private); a line is its [era]/[open] mode.</summary>
    private static List<FooterPool> FooterPools(string text, string hook = "footer")
    {
        var pools = new List<FooterPool>();
        FooterPool? now = null;
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            int colon = line.IndexOf(':');
            if (line.Length == 0 || line[0] == '#' || colon < 0) continue;
            string key = line.Substring(0, colon).Trim(), value = line.Substring(colon + 1).Trim();
            if (key == "pool") { now = value == hook ? new FooterPool() : null; if (now != null) pools.Add(now); continue; }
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
            "boss", "boxdeck", "starterdeck", "gemfinish", "ngplus", "mirror>=20", "deckrun>=10", "partnerduels>=25", "usedorplayed:code:40640057>=1", "usedorplayed:code:40640057==0",
            "tpack", "on:mon", "on:sat,sun", "on:mon,tue on:tue", "firsttry", "scouted", "deckage>=10", "decksigs>=3", "endlp>=1 endlp<=5", "endlp==3 endlp<=3", "endlp>=5 dealt<=1",
        };
        string Event(string need, string more = "hidden: note | place\nfind: few\n") => Entry(need, more: more).Replace("| duel |", "| event |");
        var eventChecks = new[] { "event:bell", "event:no-such-event", "event:bell seen:gift-ines", "event:bell found:other", "event:bell on:mon,tue", "event:bell ngplus", "event:bell day.duels==0" };
        string Counter(string count) => $"acc: x | career | X\ntext: t\ncount: {count}\ntiers: 15\npays: title:t\nhidden: note | place\nfind: few\n{tail}";
        List<string> Problems(string text) => env.Parse(text).Problems.ToList();
        var good = checks.Select(c => (c, Problems(Entry("won " + c))))
            .Concat(new[] { "common", "rare", "super", "ultra", "secret" }.Select(r => ("keepsake " + r, Problems(Entry(pays: "keepsake:15025844:" + r)))))
            .Concat(new[] { "back:machine-oil", "tint:window-seat", "recipe:kit-swordsoul" }.Select(x => (x, Problems(Entry(pays: x)))))
            .Concat(eventChecks.Select(c => (c, Problems(Event(c)))))
            .Concat(new[] { "career.sinceconcede", "career.assists", "career.choosesecondwins" }.Select(k => (k, Problems(Counter(k)))))
            .Concat(new[] { "most", "curious", "few" }.Select(f => ("find " + f, Problems(Entry(more: $"hidden: note | place\nfind: {f}\n")))))
            .Where(x => x.Item2.Count > 0).Select(x => $"{x.Item1}: {x.Item2[0]}").ToList();
        Check($"all {checks.Length} new checks, {eventChecks.Length} event entries, 5 rarities, a back, a tint, a recipe, the 3 counters and 3 find: words parse clean{Short(good)}", good.Count == 0);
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
            ("usedorplayed: with no code:", Entry("won usedorplayed:40640057>=1")),
            ("usedorplayed:code: with a word", Entry("won usedorplayed:code:kuriboh>=1")),
            ("usedorplayed:code: with code 0", Entry("won usedorplayed:code:0>=1")),
            ("usedorplayed: with no operator", Entry("won usedorplayed:code:40640057")),
            ("usedorplayed: with a bad operator", Entry("won usedorplayed:code:40640057>1")),
            ("usedorplayed: with no number", Entry("won usedorplayed:code:40640057>=")),
            ("usedorplayed: with a word for its number", Entry("won usedorplayed:code:40640057>=one")),
            ("recipe: with a deck that isn't a gift", Entry(pays: "recipe:classic")),
            ("back: with a bad id", Entry(pays: "back:Machine!")),
            ("a deck run in a count:", Counter(CareerStats.DeckRunKey(5))),
            ("a lesson in a count:", Counter("career." + CareerStats.LessonPrefix + "last-in-first-out")),
            ("a scouted report in a count:", Counter("career." + CareerStats.ScoutedPrefix + "vera")),
            ("tint: with a bad id", Entry(pays: "tint:Window!")),
            ("an empty on:", Entry("won on:")),
            ("on: with no such day", Entry("won on:noday")),
            ("on: with a day twice", Entry("won on:mon,mon")),
            ("two on: with no day in common", Entry("won on:mon on:tue")),
            ("on: with a bad day on an event entry", Event("event:bell on:noday")),
            ("a range no number is in", Entry("won endlp>=5 endlp<=1")),
            ("two numbers on one key", Entry("won turns==5 turns==6")),
            ("a number under its own floor", Entry("won turns==5 turns>=9")),
            ("the same on day.duels", Event("event:bell day.duels>=2 day.duels<=1")),
            ("an event entry that isn't hidden", Event("event:bell", more: "")),
            ("an event entry with no event:", Event("seen:gift-ines")),
            ("an event entry with two", Event("event:bell event:postcard")),
            ("an empty event:", Event("event:")),
            ("a colon in an event's name", Event("event:shopbuy:pick")),
            ("event: on a duel entry", Entry("won event:bell")),
        };
        foreach (var c in new[] { "won", "own", "tag", "tpack", "vs:vera", "partner:kit", "turns>=5", "lostrun>=1", "firsttry", "scouted", "deckage>=10", "decksigs>=3", "finisher:sig:vera", "boss", "day.wins>=1" })
            bad.Add(($"{c} on an event entry", Event("event:bell " + c)));
        foreach (var scope in new[] { "day", "week" })
            foreach (var c in new[] { "on:mon", "tpack", "firsttry", "scouted", "deckage>=10", "decksigs>=3", "event:bell", "vs:vera", "partner:kit", "seen:gift-ines", "found:other", "finisher:sig:vera", "lostrun>=1", "endlp==1", "lasthit<=9", "exact==1", "theirs==0", "decksize==60", "monsters==normalmon",
                         "boss", "boxdeck", "starterdeck", "gemfinish", "ngplus", "mirror>=20", "deckrun>=10", "partnerduels>=25", "usedorplayed:code:40640057>=1" })
                bad.Add(($"{c} on a {scope} entry", Challenge(scope, c)));
        var wrong = bad.Select(b => (b.what, got: Problems(b.text))).Where(b => b.got.Count != 1).Select(b => $"{b.what}: {b.got.Count} problems ({string.Join(" / ", b.got)})").ToList();
        Check($"each of the {bad.Count} bad lines is exactly one problem{Short(wrong)}", wrong.Count == 0);
        Check("the same day and week entries without the check are clean", Problems(Challenge("day", "traps>=1")).Count == 0 && Problems(Challenge("week", "week.wins>=1")).Count == 0);
        // road.txt's souvenirs: the shipped file, and one line more.
        var campaign = Path.Combine(env.Root, "campaign");
        string roadText = File.ReadAllText(Path.Combine(campaign, Road.FileName)), ratings = File.ReadAllText(Path.Combine(campaign, DeckRatings.FileName)), history = File.ReadAllText(Path.Combine(campaign, "history.json"));
        List<string> RoadProblems(string souvenir) => Road.Parse(roadText.TrimEnd('\n') + "\n" + souvenir + "\n", env.Camp.Roster, ratings, history).Problems.ToList();
        const string look = "bg=#17110A fg=#E8A15A accent=#5A3A1A motif=grid";
        var souvenirs = new (string what, string line, int want)[]
        {
            ("no line", "", 0), ("a secret back at 0", $"souvenir: back | x | X | 0 | secret overkill | {look}", 0), ("a sold back", $"souvenir: back | x | X | 100 | kitwins 1 | {look}", 0),
            ("a secret back with a price", $"souvenir: back | x | X | 100 | secret overkill | {look}", 1), ("price 0 with no secret", $"souvenir: back | x | X | 0 | - | {look}", 1),
            ("price 0 for a Kit win", $"souvenir: back | x | X | 0 | kitwins 1 | {look}", 1), ("a secret tint", "souvenir: tint | x | X | 0 | secret overkill | bg=#17110A motif=wash", 0),
            ("a secret tint with a price", "souvenir: tint | x | X | 100 | secret overkill | bg=#17110A motif=wash", 1),
            ("a secret frame", $"souvenir: frame | x | X | 0 | secret overkill | {look}", 1), ("secret with no id", $"souvenir: back | x | X | 0 | secret | {look}", 1),
        };
        var lines = souvenirs.Select(x => (x.what, x.want, got: RoadProblems(x.line))).Where(x => x.got.Count != x.want).Select(x => $"{x.what}: {x.got.Count} (want {x.want}) {string.Join(" / ", x.got)}").ToList();
        Check($"road.txt's souvenirs: {souvenirs.Count(x => x.want == 0)} good lines are clean and {souvenirs.Count(x => x.want == 1)} bad ones are one problem each{Short(lines)}", lines.Count == 0);
        // circuits.txt's hidden: line on a cup: a bad one is one problem, and the cup stays hidden whatever is found.
        // The broken rule (--break grammar): the problem is told, but of another reading of the file, so the cup in play isn't held back.
        IReadOnlyList<string> Told(Circuits circuits, Circuits twin, Accomplishments data) => (Br("grammar") ? twin : circuits).HiddenCupProblems(data);
        {
            string circuitsText = CircuitsText(env.Root);
            var everything = CareerTest.Fresh();
            for (int c = 0; c < env.Camp.Circuits.All.Count; c++) Clear(everything, env.Camp.Circuits, c);
            foreach (var d in env.Data.All) MarkFound(everything, d.Id);   // the ordinary entries too: Trapsmith is one
            var faults = new List<string>();
            var said = new List<string>();
            var badLines = new[] { "hidden: secret:nobody", "hidden: yes", "hidden:", "hidden: secret:", "hidden: secret:Old Timers!", "hidden: old-timers", "hidden: secret:trapsmith" };
            foreach (var line in badLines)
            {
                var got = Circuits.Parse(CupLine(circuitsText, line + "\n"), env.Camp.Roster);
                int cup = CupOf(got);
                var told = Told(got, Circuits.Parse(CupLine(circuitsText, line + "\n"), env.Camp.Roster), env.Data);
                said.AddRange(told);
                bool shows = got.IsTagCupListed(cup, everything), open = got.IsTagCupOpen(cup, everything);
                if (told.Count != 1 || !told[0].StartsWith(OldTimersCup, StringComparison.Ordinal) || !got.TagCups[cup].Hidden || shows || open) faults.Add($"\"{line}\": {told.Count} problems, hidden {got.TagCups[cup].Hidden}, listed {shows}, open {open}");
            }
            var shipped = env.Camp.Circuits.HiddenCupProblems(env.Data);
            Check($"a cup with each of {badLines.Length} bad hidden: lines is one problem (\"{said.FirstOrDefault()}\") and neither listed nor open with every one of the {env.Data.All.Count} entries earned and every circuit cleared; the shipped file gives {shipped.Count}{Short(faults.Concat(shipped).ToList(), 3)}",
                faults.Count == 0 && shipped.Count == 0 && env.Camp.Circuits.IsTagCupOpen(CupOf(env.Camp.Circuits), everything));
        }
        // The secret found, then its entry gone from the data (a mod took it out): the cup goes too, and leaves nothing behind.
        {
            string entries = env.Text.Replace("\r", ""), circuitsText = CircuitsText(env.Root);
            int from = entries.IndexOf("acc: old-timers |", StringComparison.Ordinal), to = entries.IndexOf("\n\n", from, StringComparison.Ordinal) + 2;
            var gone = env.Parse(entries.Remove(from, to - from));
            var roster = env.Camp.Roster;
            Circuits with = Circuits.Parse(circuitsText, roster), without = Circuits.Parse(WithoutCup(circuitsText), roster);
            int cup = CupOf(with);
            Profile Ready(Circuits circuits, bool champion)
            {
                var p = CareerTest.Fresh();
                circuits.Migrate(p);
                foreach (var d in env.Data.All) MarkFound(p, d.Id);
                foreach (var who in roster) p.AddWin(who.Id, new DuelReward());
                if (champion) p.NewGamePlus(circuits);
                for (int c = 0; c < circuits.All.Count; c++) Clear(p, circuits, c);
                if (champion) p.Unlocks.Add(Circuits.ChampionKey);
                return p;
            }
            // Before the check the cup is there, so the rows below aren't empty; after it, on the same save, it isn't.
            bool before = with.HiddenCupProblems(env.Data).Count == 0 && with.IsTagCupListed(cup, Ready(with, false)) && with.IsTagCupOpen(cup, Ready(with, false));
            var told = Told(with, Circuits.Parse(circuitsText, roster), gone);
            string only = $"{OldTimersCup}: hidden: secret:old-timers names no secret";
            Check($"old-timers taken out of the data ({env.Data.All.Count} entries, then {gone.All.Count}): the cup was listed and open {before}; now {told.Count} problem{Short(told)}",
                before && gone.All.Count == env.Data.All.Count - 1 && gone.Find("old-timers") == null && told.SequenceEqual(new[] { only }));
            foreach (bool champion in new[] { false, true })
            {
                Profile x = Ready(with, champion), y = Ready(without, champion);
                bool listed = with.IsTagCupListed(cup, x), open = with.IsTagCupOpen(cup, x);
                x.MatchWins[Circuits.TagKey(cup, 0)] = 1;   // a match won there before the entry went
                bool still = with.IsTagCupListed(cup, x) || with.IsTagCupOpen(cup, x);
                Check($"a save that found it{(champion ? ", in a champion lap" : "")}: the cup listed {listed}, open {open}, with a match won there {still} (want False three times), {with.ListedTagCups(x).Count} cups listed (want 7), found on the save still {Secrets.Found(x, "old-timers")}",
                    !listed && !open && !still && with.ListedTagCups(x).SequenceEqual(Enumerable.Range(0, 7)) && Secrets.Found(x, "old-timers") && Circuits.IsChampionLap(x) == champion);
                var decks = Directory.GetFiles(Path.Combine(env.Root, "decks"), "*.ydk", SearchOption.AllDirectories).Select(f => Path.GetFileNameWithoutExtension(f)!).Distinct().ToList();
                CardUnlocks a = UnlocksOf(env.Cards, env.Root, env.Camp.Printings, env.Camp.Catalog, roster, with), b = UnlocksOf(env.Cards, env.Root, env.Camp.Printings, env.Camp.Catalog, roster, without);
                var apart = new List<string>();
                void Same(string what, Func<Circuits, Profile, CardUnlocks, IEnumerable<string>> read)
                {
                    var (l, r) = (read(with, x, a).ToList(), read(without, y, b).ToList());
                    if (l.Count == 0 || !l.SequenceEqual(r)) apart.Add($"{what} ({l.Count}, {r.Count})");
                }
                Same("recipes", (c, p, u) => RecipeBook.All(c).Select(q => $"{q.Key} {q.Circuit} {q.Where}"));
                Same("unlocked recipes", (c, p, u) => RecipeBook.Unlocked(c, p).Select(q => q.Key));
                Same("prices", (c, p, u) => decks.Select(d => $"{d} {RecipeShop.PackPriceFor(d, c)} {SelectionPacks.PriceFor(d, c)}"));
                Same("partners", (c, p, u) => c.Partners(p).Select(q => q.Id));
                Same("partners' decks", (c, p, u) => roster.Select(q => $"{q.Id} {c.ChampionDeckOf(p, q)} {string.Join(",", TagPartners.DeckChoices(q, c, p, Array.Empty<string>()))}"));
                Same("meetings", (c, p, u) => roster.Select(q => $"{q.Id} {u.MeetCircuit(q.Id)} {u.SignatureOf(q.Id)} {string.Join(",", u.DecksOf(q.Id).OrderBy(d => d, StringComparer.Ordinal))}"));
                Check($"... and its recipes, prices, partners and meetings are those of a campaign without the cup: {apart.Count} apart{Short(apart)}", apart.Count == 0);
            }
            bool none = Told(with, Circuits.Parse(circuitsText, roster), Accomplishments.Empty).Count == 1 && !with.IsTagCupListed(cup, Ready(with, false));
            bool back = with.HiddenCupProblems(env.Data).Count == 0 && with.IsTagCupOpen(cup, Ready(with, false));
            Check($"with no accomplishments at all it's one problem and hidden ({none}); checked against the whole data again it's back ({back})", none && back);
        }
        var token = Problems(Entry("won sparkle"));
        int want = Br("grammar") ? 0 : 1;
        Check($"an unknown token is {token.Count} problem (want {want}){Short(token)}", token.Count == want);
    }

    // ---------------- 3. edges ----------------

    private static void Step3Edges(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 3. Each secret's edges (3.4):");
        var cards = env.Cards;
        Check($"a fixture for each of the {Table.Length}, in order", env.Meetings.Select(d => d.Id).SequenceEqual(Table.Select(t => t.id)) && env.Meetings.Where(m => m.Make == null).Select(m => m.Id).SequenceEqual(EventSecrets.Select(e => e.id)));
        var bad = new List<string>();
        foreach (var id in env.Meetings.Select(m => m.Id))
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
        uint Sig(string who) => env.Unlocks.SignatureOf(who);
        // Ryo's report opened on day 5, read on day 6 as the app reads it.
        bool Yesterday(Profile p)
        {
            p.Calendar.Day = 5;
            Secrets.NoteScouted(p, "ryo", env.On(p, 2));
            bool today = Secrets.ScoutedToday(p, "ryo", env.On(p, 2));
            p.Calendar.Day = 6;
            return !today || Secrets.ScoutedToday(p, "ryo", env.On(p, 3));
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
            ("plays-it-out", "the 14th loss", p => Near(p, "plays-it-out", (s, c) => p.Career.Totals["sinceconcede"] = 13)),
            ("first-dragon", "a circuit's last match but one", p => Near(p, "first-dragon", (s, c) => c.Boss = false)),
            ("first-dragon", "another finisher", p => { var made = Near(p, "first-dragon"); return (Ended(cards, OtherFinisher, battle: true), made.context); }),
            ("first-dragon", "their own Luster Dragon", p => Near(p, "first-dragon", (s, c) => s.Tally.FinisherTheirs = true)),
            ("still-starts", "1,001 LP", p => { var made = Near(p, "still-starts"); return (Low(cards, env.Unlocks.SignatureOf("tink"), 1001), made.context); }),
            ("still-starts", "another finisher", p => { var made = Near(p, "still-starts"); return (Low(cards, OtherFinisher, 1000), made.context); }),
            ("no-retreat", "9 attacks", p => Near(p, "no-retreat", (s, c) => s.Attacks = 9)),
            ("no-retreat", "another opponent", p => Near(p, "no-retreat", (s, c) => c.Opponent = "vera")),
            ("lend-a-hand", "the 4th assist", p => Near(p, "lend-a-hand", (s, c) => p.Career.Totals["assists"] = 3)),
            ("out-of-the-box", "one card off", p => Near(p, "out-of-the-box", (s, c) => c.MainDeck = c.MainDeck.Skip(1).Append(OtherFinisher).ToList())),
            ("out-of-the-box", "one card more", p => Near(p, "out-of-the-box", (s, c) => c.MainDeck = c.MainDeck.Append(c.MainDeck[0]).ToList())),
            ("out-of-the-box", "one card short", p => Near(p, "out-of-the-box", (s, c) => c.MainDeck = c.MainDeck.Skip(1).ToList())),
            ("out-of-the-box", "an unknown deck", p => Near(p, "out-of-the-box", (s, c) => c.MainDeck = Array.Empty<uint>())),
            ("out-of-the-box", "on loan", p => Near(p, "out-of-the-box", (s, c) => c.Loaner = true)),
            ("out-of-the-box", "in a circuit match", p => Near(p, "out-of-the-box", (s, c) => c.Mode = CareerMode.Circuit)),
            ("mirror", "19 shared cards", p => Near(p, "mirror", (s, c) => c.TheirMain = c.TheirMain.Skip(1).Append(OtherFinisher).ToList())),
            ("mirror", "tag-night unseen", p => { var made = Near(p, "mirror"); p.Seen.Remove("tag-night"); return made; }),
            ("gem-finish", "a Slab 9", p => { var made = Near(p, "gem-finish"); foreach (var c in p.Collection.CopiesOf(OtherFinisher)) c.Slab = 9; return made; }),
            ("gem-finish", "a Slab 10 of another card", p => { GiveSlab(p, BlueEyes, 10); return (Ended(cards, OtherFinisher, battle: true), Won("ryo")); }),
            ("gem-finish", "no finishing card", p => Near(p, "gem-finish", (s, c) => s.Tally.FinisherCode = 0)),
            ("gem-finish", "their own card", p => Near(p, "gem-finish", (s, c) => s.Tally.FinisherTheirs = true)),
            ("top-of-the-deck", "Kuriboh used by the opponent", p => { var made = Near(p, "top-of-the-deck"); return (Scripted(cards, M.Damage(0, 100), FromHand(Kuriboh, 1)), made.context); }),
            ("top-of-the-deck", "another card used", p => { var made = Near(p, "top-of-the-deck"); return (Scripted(cards, M.Damage(0, 100), FromHand(BlueEyes, 0)), made.context); }),
            ("top-of-the-deck", "penny-lost unseen", p => { var made = Near(p, "top-of-the-deck"); p.Seen.Remove("penny-lost"); return made; }),
            ("after-you", "the 9th win", p => Near(p, "after-you", (s, c) => p.Career.Totals["choosesecondwins"] = 8)),
            ("whisperer", "9 wins in a row", p => Near(p, "whisperer", (s, c) => p.Career.Totals[CareerStats.DeckRunKey(CareerStats.Hash(c.MainDeck))] = 8)),
            ("whisperer", "on loan", p => Near(p, "whisperer", (s, c) => c.Loaner = true)),
            ("kits-binder", "24 duels with Kit", p => Near(p, "kits-binder", (s, c) => p.Career.Partners["kit"] = (23, 23))),
            ("kits-binder", "25 with someone else", p => Near(p, "kits-binder", (s, c) => { c.Partner = "vera"; p.Career.Partners["vera"] = (24, 24); })),
            ("kits-binder", "kit-own-deck unseen", p => { var made = Near(p, "kits-binder"); p.Seen.Remove("kit-own-deck"); return made; }),
            ("rookie-again", "the first cycle", p => Near(p, "rookie-again", (s, c) => p.Cycle = 0)),
            ("rookie-again", "another opponent", p => Near(p, "rookie-again", (s, c) => c.Opponent = "vera")),
            ("rookie-again", "on loan", p => Near(p, "rookie-again", (s, c) => c.Loaner = true)),
            ("rookie-again", "the other edition of the starter", p => Near(p, "rookie-again", (s, c) => c.MainDeck = env.Starter("classic-2011").Main)),
            ("rookie-again", "another starter", p => Near(p, "rookie-again", (s, c) => c.MainDeck = env.Starter("zombies").Main)),
            ("rookie-again", "one card changed", p => Near(p, "rookie-again", (s, c) => c.MainDeck = c.MainDeck.Skip(1).Append(OtherFinisher).ToList())),
            ("rookie-again", "no starter known", p => { var made = Near(p, "rookie-again"); foreach (var c in p.Collection.All.ToList()) p.Collection.Remove(c); return made; }),
            ("signed-for", "another opponent", p => Near(p, "signed-for", (s, c) => c.Opponent = "kit")),
            ("throwback", "a loaner", p => Near(p, "throwback", (s, c) => c.Loaner = true)),
            ("throwback", "one card 9 years old", p => Near(p, "throwback", (s, c) => c.MainDeck = Old(39, Printed(env, env.Facts.ShopYear(p) - 9)))),
            ("throwback", "a card with no year", p => Near(p, "throwback", (s, c) => c.MainDeck = Old(39, 1007))),
            ("throwback", "an empty deck", p => Near(p, "throwback", (s, c) => c.MainDeck = Array.Empty<uint>())),
            ("throwback", "the shop still in its first year", p => { var made = Near(p, "throwback"); p.MatchWins.Clear(); return made; }),
            ("trade-night", "2 signatures", p => Near(p, "trade-night", (s, c) => c.MainDeck = Old(38, Sig("hollis"), Sig("brask")))),
            ("trade-night", "2 signatures, one of them three times", p => Near(p, "trade-night", (s, c) => c.MainDeck = Old(36, Sig("hollis"), Sig("brask"), Sig("brask"), Sig("brask")))),
            ("trade-night", "one of the three also in the Extra Deck, two in all", p => Near(p, "trade-night", (s, c) => { c.MainDeck = Old(38, Sig("hollis"), Sig("brask")); c.ExtraDeck = new[] { Sig("brask") }; })),
            ("trade-night", "a loaner", p => Near(p, "trade-night", (s, c) => c.Loaner = true)),
            ("trade-night", "tag-night unseen", p => { var made = Near(p, "trade-night"); p.Seen.Remove("tag-night"); return made; }),
            ("homework", "one loss before", p => Near(p, "homework", (s, c) => c.LostRun = 1)),
            ("homework", "a rematch", p => Near(p, "homework", (s, c) => c.Reward = new DuelReward { Repeat = true })),
            ("homework", "a duel with no match behind it", p => Near(p, "homework", (s, c) => c.Reward = null)),
            ("homework", "no report opened", p => Near(p, "homework", (s, c) => c.Scouted = false)),
            ("homework", "a report opened yesterday", p => Near(p, "homework", (s, c) => c.Scouted = Yesterday(p))),
            ("ryos-night", "you land the last hit", p => { var made = Near(p, "ryos-night"); return (TagHit(cards, you: true), made.context); }),
            ("ryos-night", "their own card ends it", p => { var made = Near(p, "ryos-night"); return (TagHit(cards, you: false, theirs: true), made.context); }),
            ("ryos-night", "Ryo wins by deck-out", p => { var made = Near(p, "ryos-night"); return (Scripted(cards, () => false, M.Damage(1, 800)), made.context); }),
            ("ryos-night", "another partner", p => Near(p, "ryos-night", (s, c) => c.Partner = "kit")),
            ("by-the-window", "19 turns", p => Near(p, "by-the-window", (s, c) => s.Tally.Turns = 19)),
            ("by-the-window", "another opponent", p => Near(p, "by-the-window", (s, c) => c.Opponent = "vera")),
            // One condition short each time (the real purchases, days and stories are steps 19 to 21).
            ("counter-fresh", "no pack bought today", p => Near(p, "counter-fresh", (s, c) => p.Calendar.Bought.Clear())),
            ("counter-fresh", "a copy from another set alone", p => Near(p, "counter-fresh", (s, c) => { foreach (var x in p.Collection.CopiesOf(Kuriboh)) x.Set = "TU08-EN001"; })),
            ("counter-fresh", "the card not in the deck", p => Near(p, "counter-fresh", (s, c) => c.MainDeck = Old(40))),
            ("counter-fresh", "on loan", p => Near(p, "counter-fresh", (s, c) => c.Loaner = true)),
            ("counter-fresh", "in the Locals", p => Near(p, "counter-fresh", (s, c) => c.Mode = CareerMode.Locals)),
            ("all-week", "one day short", p => Near(p, "all-week", (s, c) => WonOn(p, 0, 1, 2, 4, 5))),
            ("all-week", "the seven days were last week's", p => Near(p, "all-week", (s, c) => { WonOn(p, 0, 1, 2, 3, 4, 5, 6); p.Career.ChallengeWeek--; })),
            ("old-timers", "Fortress Patience unfound", p => Near(p, "old-timers", (s, c) => p.Career.Earned.Remove("fortress"))),
            ("old-timers", "The First Page unfound", p => Near(p, "old-timers", (s, c) => p.Career.Earned.Remove("first-page"))),
            ("old-timers", "Four Hours unfound", p => Near(p, "old-timers", (s, c) => p.Career.Earned.Remove("four-hours"))),
            ("old-timers", "Throwback unfound", p => Near(p, "old-timers", (s, c) => p.Career.Earned.Remove("throwback"))),
        };
        bad.Clear();
        foreach (var (id, what, make) in misses)
        {
            var p = CareerTest.Fresh();
            var (stats, context) = make(p);
            bool found = env.After(p, id, stats, context).Finds.Any(e => e.Def.Id == id);
            // The broken rules: one attack still counts for Fortress Patience, nine do for No Retreat, and 19 turns for By the Window.
            bool want = Br("edges") && (what == "1 attack" || what == "9 attacks" || what == "19 turns");
            if (found != want) bad.Add($"{id} at {what}: {(found ? "found" : "not found")}");
        }
        Check($"each of the {misses.Length} near misses finds nothing of it, all {env.Duels.Count} duels covered{Short(bad)}", bad.Count == 0 && misses.Select(m => m.id).Distinct().Count() == env.Duels.Count);
        // Each on a save of its own (the counters move on every loss). Plays It Out is the one a loss finds, so it is won.
        bad.Clear();
        foreach (var (id, make) in env.Duels)
        {
            var p = CareerTest.Fresh();
            var (s, c) = make(p);
            int had = Secrets.FoundCount(p, env.Data);
            s.Tally.Winner = c.Winner = 1 - c.Winner;
            if (env.After(p, id, s, c).Finds.Count > 0 || Secrets.FoundCount(p, env.Data) != had) bad.Add(id);
        }
        Check($"the same {env.Duels.Count} duels with the other result find nothing{Short(bad)}", bad.Count == 0);
        Readings(Check, env);
        Days(Check, env);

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

    /// <summary>A card first printed that year.</summary>
    private static uint Printed(Env env, int year) => env.Cards.All.Where(c => c.Alias == 0 && env.Facts.FirstYear(c.Code) == year).Min(c => c.Code);

    /// <summary>R3's days and decks: every on: on its day alone and never without a calendar; what still counts at the edge of each near miss.</summary>
    private static void Days(Action<string, bool> Check, Env env)
    {
        var bad = new List<string>();
        int count = 0;
        foreach (var (id, day) in DaySecrets)
        {
            var how = env.How(id);
            bool Found(Func<Profile, IGameCalendar?> calendar)
            {
                count++;
                var p = CareerTest.Fresh();
                if (how.Make == null) { how.Ready(p); return env.Data.Raise(p, how.Raise, calendar(p)).Finds.Any(e => e.Def.Id == id); }
                var (s, c) = how.Make(p);
                return env.Data.AfterDuel(p, s, c, calendar(p)).Finds.Any(e => e.Def.Id == id);
            }
            for (int d = 0; d < 7; d++)
                if (Found(p => env.On(p, d)) != (d == day)) bad.Add($"{id} on a {GameCalendar.DayName(d)}");
            if (Found(_ => null)) bad.Add($"{id} with no calendar");
            if (Found(_ => NullCalendar.Instance)) bad.Add($"{id} with the null calendar");
        }
        Check($"the {DaySecrets.Length} secrets with a day, {count} tries: found on their own, on none of the other six (the day before and after too) and never without a running calendar{Short(bad)}",
            bad.Count == 0 && DaySecrets.Select(d => d.id).SequenceEqual(Table.Where(t => t.need.Contains("on:")).Select(t => t.id)));

        uint Sig(string who) => env.Unlocks.SignatureOf(who);
        bad.Clear();
        var hits = new (string id, string what, Action<Profile, DuelStats, CareerContext> change)[]
        {
            ("throwback", "one card exactly 10 years old", (p, s, c) => c.MainDeck = Old(39, Printed(env, env.Facts.ShopYear(p) - 10))),
            ("trade-night", "a signature only in the Extra Deck", (p, s, c) => { c.MainDeck = Old(38, Sig("hollis"), Sig("brask")); c.ExtraDeck = new[] { Sig("blackwing") }; }),
            ("trade-night", "all three only in the Extra Deck", (p, s, c) => { c.MainDeck = Old(40); c.ExtraDeck = new[] { Sig("hollis"), Sig("brask"), Sig("blackwing") }; }),
            ("trade-night", "4 signatures", (p, s, c) => c.MainDeck = Old(36, Sig("hollis"), Sig("brask"), Sig("tink"), Sig("vera"))),
            ("by-the-window", "Gus", (p, s, c) => c.Opponent = "old-gus"),
            ("by-the-window", "Wren, 25 turns", (p, s, c) => { c.Opponent = "goat-control"; s.Tally.Turns = 25; }),
        };
        foreach (var (id, what, change) in hits)
        {
            var p = CareerTest.Fresh();
            var (s, c) = env.How(id).Make!(p);
            change(p, s, c);
            if (!env.After(p, id, s, c).Finds.Any(e => e.Def.Id == id)) bad.Add($"{id}: {what}");
        }
        Check($"what still counts: {string.Join("; ", hits.Select(h => h.what))}{Short(bad)}", bad.Count == 0);

        // The facts themselves, and a tag duel's second opponent as the app asks for him (the shipped entry is one-on-one).
        {
            var p = CareerTest.Fresh();
            OpenShop(p, env.Facts, env.Camp.Circuits, 2012);
            int year = env.Facts.ShopYear(p);
            var ages = new[] { Old(40), Old(39, Printed(env, year - 9)), Old(39, Printed(env, year)), Old(39, Printed(env, year + 3)), Old(39, 1007), Old(0) }.Select(d => Secrets.DeckAge(p, d, env.Facts)).ToList();
            var ofElf = year - env.Facts.FirstYear(MysticalElf);
            var none = new SecretFacts { FirstYear = env.Facts.FirstYear };
            Check($"the shop in {year}: DeckAge of 2002's cards {ages[0]}, one 9 years old {ages[1]}, one of this year {ages[2]}, one newer than the shop {ages[3]}, one with no year {ages[4]}, no deck {ages[5]}, no shop year {Secrets.DeckAge(p, Old(40), none)} (want {ofElf}, 9, 0, 0, 0, -1, -1)",
                ages.SequenceEqual(new[] { ofElf, 9, 0, 0, 0, -1 }) && ofElf >= 10 && Secrets.DeckAge(p, Old(40), none) == -1);
            var any = env.Parse("acc: x | duel | X\ntext: t\ntag: yes\nneed: won deckage<=100\npays: title:t\nhidden: note | place\nfind: few\ntitle: t | T\n");
            var c = Won("ryo");
            c.MainDeck = Array.Empty<uint>();
            bool unknown = any.AfterDuel(p, Plain(env.Cards), c).Finds.Count > 0;
            var d = Won("ryo");
            bool known = any.AfterDuel(p, Plain(env.Cards), d).Finds.Count > 0;
            Check($"deckage<=100: an unknown deck {(unknown ? "meets" : "doesn't meet")} it, a known one {(known ? "does" : "doesn't")}", any.Problems.Count == 0 && !unknown && known);
            var few = env.Parse("acc: x | duel | X\ntext: t\ntag: yes\nneed: won decksigs<=100\npays: title:t\nhidden: note | place\nfind: few\ntitle: t | T\n");
            var e = Won("ryo");
            e.MainDeck = Array.Empty<uint>();
            unknown = few.AfterDuel(CareerTest.Fresh(), Plain(env.Cards), e).Finds.Count > 0;
            known = few.AfterDuel(CareerTest.Fresh(), Plain(env.Cards), Won("ryo")).Finds.Count > 0;
            Check($"decksigs<=100: an unknown deck {(unknown ? "meets" : "doesn't meet")} it, a known one with none {(known ? "does" : "doesn't")}", few.Problems.Count == 0 && !unknown && known);
        }
        {
            var tagged = env.Parse("acc: x | duel | X\ntext: t\ntag: yes\nneed: on:thu won firsttry scouted\npays: title:t\nhidden: note | place\nfind: few\ntitle: t | T\n");
            var p = CareerTest.Fresh();
            var calendar = env.On(p, 3);
            Secrets.NoteScouted(p, "kit", calendar);
            bool Finds(params string[] opponents)
            {
                var c = Won("vera", tag: true, partner: "rookie-ryo");
                c.Reward = new DuelReward { FirstWin = true };
                c.Scouted = opponents.Any(o => Secrets.ScoutedToday(p, o, calendar));
                return tagged.AfterDuel(p, Plain(env.Cards, tag: true), c, calendar).Finds.Count > 0;
            }
            bool first = Finds("vera"), second = Finds("vera", "kit");
            Check($"tag, only the second opponent's report opened: the first alone {(first ? "counts" : "doesn't count")}, either of the two {(second ? "counts" : "doesn't")}", tagged.Problems.Count == 0 && !first && second);
        }
    }

    /// <summary>R2's checks one at a time (R2 spec 2.1): what each reads at its edges, on data made for it.</summary>
    private static void Readings(Action<string, bool> Check, Env env)
    {
        var cards = env.Cards;
        var bad = new List<string>();
        int count = 0;
        void Row(string need, bool want, string what, Action<Profile, DuelStats, CareerContext>? change = null, DuelStats? stats = null, bool tag = false)
        {
            count++;
            var data = env.Parse($"acc: x | duel | X\ntext: t\ntag: yes\nneed: won {need}\npays: title:t\nhidden: note | place\nfind: few\ntitle: t | T\n");
            var p = CareerTest.Fresh();
            var s = stats ?? Plain(cards, tag);
            var c = Won("ryo", tag: tag, partner: tag ? "kit" : "");
            change?.Invoke(p, s, c);
            bool found = data.AfterDuel(p, s, c).Finds.Count == 1;
            if (data.Problems.Count > 0 || found != want) bad.Add($"{need}, {what}: {(data.Problems.Count > 0 ? data.Problems[0] : found ? "found" : "not found")}");
        }
        List<uint> Of(params (uint code, int n)[] cs) => cs.SelectMany(x => Enumerable.Repeat(x.code, x.n)).ToList();
        void Decks(CareerContext c, List<uint> mine, List<uint> theirs) { c.MainDeck = mine; c.TheirMain = theirs; }

        Row("boss", true, "a circuit's last match", (p, s, c) => c.Boss = true);
        Row("boss", false, "any other", (p, s, c) => c.Boss = false);
        Row("boxdeck", true, "each box deck in any order", (p, s, c) => c.MainDeck = env.Boxes[0].OrderByDescending(x => x).ToList());
        Row("boxdeck", false, "the same cards in other counts", (p, s, c) =>
        {
            var g = env.Boxes[0].GroupBy(x => x).OrderByDescending(x => x.Count()).ToList();
            c.MainDeck = env.Boxes[0].OrderBy(x => x == g[0].Key ? 0 : 1).Skip(1).Append(g[^1].Key).ToList();
        });
        Row("boxdeck", false, "an unknown deck", (p, s, c) => c.MainDeck = Array.Empty<uint>());
        Row("starterdeck", false, "an unknown deck", (p, s, c) => { GiveStarter(p, env.Starter("classic")); c.MainDeck = Array.Empty<uint>(); });
        Row("starterdeck", true, "a loaner, with no own: beside it", (p, s, c) => { GiveStarter(p, env.Starter("zombies")); c.MainDeck = env.Starter("zombies").Main; c.Loaner = true; });
        Row("gemfinish", true, "another art of the finishing card in a Slab 10", (p, s, c) => GiveSlab(p, BlueEyes, 10), Ended(cards, BlueEyesAlt, battle: true));
        Row("gemfinish", true, "your effect's card, a copy not in the deck", (p, s, c) => GiveSlab(p, OtherFinisher, 10), Ended(cards, OtherFinisher, battle: false));
        Row("gemfinish", false, "a Raw copy", (p, s, c) => p.Collection.Add(OtherFinisher, Rarity.Common), Ended(cards, OtherFinisher, battle: true));
        Row("ngplus", false, "the first cycle");
        Row("ngplus", true, "the second", (p, s, c) => p.Cycle = 1);
        Row("ngplus", true, "the third", (p, s, c) => p.Cycle = 2);
        Row("mirror==2", true, "3 copies and 2 share 2", (p, s, c) => Decks(c, Of((BlueEyes, 3), (MysticalElf, 1)), Of((BlueEyes, 2), (Kuriboh, 5))));
        Row("mirror==2", true, "2 copies and 3 share 2", (p, s, c) => Decks(c, Of((BlueEyes, 2), (Kuriboh, 5)), Of((BlueEyes, 3), (MysticalElf, 1))));
        Row("mirror==0", true, "nothing shared", (p, s, c) => Decks(c, Of((BlueEyes, 3)), Of((Kuriboh, 3))));
        Row("mirror<=60", false, "their deck unknown", (p, s, c) => Decks(c, Of((BlueEyes, 3)), Of()));
        Row("mirror<=60", false, "your deck unknown", (p, s, c) => Decks(c, Of(), Of((BlueEyes, 3))));
        Row("deckrun==1", true, "a deck's first win");
        Row("deckrun==0", true, "a loaner whose list has a run of five", (p, s, c) => { c.Loaner = true; p.Career.Totals[CareerStats.DeckRunKey(CareerStats.Hash(c.MainDeck))] = 5; });
        Row("deckrun==0", true, "an unknown deck", (p, s, c) => c.MainDeck = Array.Empty<uint>());
        Row("partnerduels==1", true, "the first tag duel with Kit", tag: true);
        Row("partnerduels==8", true, "an old save's 7 and this one", (p, s, c) => p.Career.Partners["kit"] = (7, 0), tag: true);
        Row("partnerduels==0", true, "one-on-one", (p, s, c) => { c.Partner = "kit"; p.Career.Partners["kit"] = (7, 0); });
        string used = $"usedorplayed:code:{Kuriboh}";
        Row(used + "==0", true, "never seen");
        Row(used + "==2", true, "2 plays and 1 use", (p, s, c) => { s.Plays[Kuriboh] = 2; s.Used[Kuriboh] = 1; });
        Row(used + "==2", true, "1 play and 2 uses", (p, s, c) => { s.Plays[Kuriboh] = 1; s.Used[Kuriboh] = 2; });
        Row(used + "==2", true, "used twice from the hand", stats: Scripted(cards, FromHand(Kuriboh, 0), M.ChainEnd(), FromHand(Kuriboh, 0), M.ChainEnd()));
        Row(used + "==1", true, "Set, never flipped", stats: Scripted(cards, M.Move(Kuriboh, 0, Location.Hand, 0, M.FD, 0, Location.MZone, 1, M.FDD, 0), M.Set(Kuriboh, 0, Location.MZone, 1, M.FDD)));
        Row(used + "==0", true, "used and played by the opponent", stats: Scripted(cards, FromHand(Kuriboh, 1), M.ChainEnd()));
        Row(used + "==0", true, "used by your tag partner", stats: Scripted(cards, () => false, FromHand(Kuriboh, 0), M.ChainEnd()), tag: true);
        Row($"usedorplayed:code:{BlueEyes}==1", true, "another art used", stats: Scripted(cards, FromHand(BlueEyesAlt, 0), M.ChainEnd()));
        Row($"usedorplayed:code:{BlueEyesAlt}==1", true, "another art named", stats: Scripted(cards, FromHand(BlueEyes, 0), M.ChainEnd()));
        Row($"usedorplayed:code:{OtherFinisher}==1", true, "a Spell or Trap Zone effect", stats: Scripted(cards, Chained((OtherFinisher, 0, Hits(100))).ToArray()));
        Check($"R2's nine checks read right at {count} edges: any order and counts of a deck, other art, Raw copies, shared copies, unknown decks, loaners, uses and plays{Short(bad)}", bad.Count == 0);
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
                var r = env.After(p, id, s, c);
                if (r.Finds.Count > 0 || Secrets.FoundCount(p, env.Data) != before) found.Add(id);
            }
            return found;
        }
        int ends = Br("edges") ? env.Duels.Count : 0;
        void None(string what, List<string> found) => Check($"{what}: {found.Count} of the {env.Duels.Count} found (want {ends}){Short(found)}", found.Count == ends);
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
        var byLp = new[] { "keychain", "patience-weapon", "exact-change", "first-dragon", "still-starts", "gem-finish", "lend-a-hand", "ryos-night" };
        foreach (var (what, reason, want) in new[] { ("their LP at 0", 1, env.Duels.Select(d => d.id).ToList()), ("a deck-out", 2, env.Duels.Select(d => d.id).Except(byLp).ToList()),
                     ("Exodia", 0x10, env.Duels.Select(d => d.id).Except(byLp).ToList()), ("a Yata-lock (a deck-out called early)", DuelRunner.ReasonYataLock, env.Duels.Select(d => d.id).Except(byLp).ToList()) })
        {
            var found = Found(reason).Where(want.Contains).ToList();
            Check($"won by {what}: {found.Count} of {want.Count} found (want {(Br("edges") ? 0 : want.Count)})", found.Count == (Br("edges") ? 0 : want.Count));
        }
        // First Dragon's flag is a circuit's, Out of the Box wants a bracket and Fresh Off the Counter the Weekend Cup: the alley can't have any.
        var alley = Found(1, CareerMode.Alley).Except(new[] { "first-dragon", "out-of-the-box", "counter-fresh" }).ToList();
        int alleyWant = Br("edges") ? 0 : env.Duels.Count - 3;
        Check($"in the alley by LP: {alley.Count} of the {env.Duels.Count - 3} that can be are found (want {alleyWant})", alley.Count == alleyWant);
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
        // Meets every secret again: what each meeting did beyond raising Times by one (a career one's Tier stays 1).
        List<string> Again(Profile p)
        {
            var bad = new List<string>();
            // An event raised again changes not one byte.
            foreach (var how in env.Meetings.Where(m => m.Make == null))
            {
                how.Ready(p);
                var text = env.Save(p);
                var r = data.Raise(p, how.Raise, env.Day(p, how.Id));
                if (r.Earned.Count > 0 || r.Events.Count > 0 || r.Scenes.Count > 0 || env.Save(p) != text) bad.Add($"{how.Id}: raised again");
            }
            foreach (var (id, make) in env.Duels)
            {
                var (s, c) = make(p);
                int times = p.Career.Earned[id].Times, tokens = p.Tokens, copies = Copies(p), seen = p.Seen.Count, unlocks = p.Unlocks.Count, backs = p.Road.Souvenirs.Count;
                var r = env.After(p, id, s, c);
                var said = r.Events.Where(e => e == Secrets.FirstEvent || Secrets.All(data).Any(d => e == "accomplish:" + d.Id)).ToList();
                var rec = p.Career.Earned[id];
                if (IsCareer(id) ? rec.Times != times || rec.Tier != 1 : rec.Times != times + 1) bad.Add($"{id}: Times {times} then {rec.Times}, tier {rec.Tier}");
                if (r.Earned.Any(e => e.Def.Hidden) || r.Finds.Count > 0) bad.Add($"{id}: in Earned again");
                if (said.Count > 0 || r.Scenes.Count > 0) bad.Add($"{id}: raised {string.Join(" ", said.Concat(r.Scenes))}");
                if (p.Tokens - tokens != r.Earned.Where(e => !e.Def.Hidden && (e.First || e.Tier > 0)).SelectMany(e => e.Rewards).Where(x => x.Kind == "tokens").Sum(x => x.Amount)) bad.Add($"{id}: a token");
                if (Copies(p) != copies) bad.Add($"{id}: a copy");
                if (p.Unlocks.Count != unlocks || p.Road.Souvenirs.Count != backs) bad.Add($"{id}: a recipe or a back");
                if (p.Seen.Count != seen && !r.Earned.Any()) bad.Add($"{id}: a Seen key");
            }
            return bad;
        }
        var save = CareerTest.Fresh();
        int secretTokens = 0;
        var finds = new List<string>();
        var stray = new List<string>();
        foreach (var id in env.Meetings.Select(m => m.Id))
        {
            var r = env.Meet(save, id);
            var got = r.Finds.Select(e => e.Def.Id).ToList();
            // Throwback is the fourth story here, so its duel finds Old Timers' Night too, whose own then finds nothing (R4 spec 3.4).
            var want1 = id == "throwback" ? new[] { "throwback", "old-timers" } : id == "old-timers" ? Array.Empty<string>() : new[] { id };
            if (!got.SequenceEqual(want1)) stray.Add($"{id}'s duel found [{string.Join(", ", got)}]");
            finds.AddRange(got);
            secretTokens += r.Finds.SelectMany(e => e.Rewards).Where(x => x.Kind == "tokens").Sum(x => x.Amount);
        }
        int all = Table.Length, kept = save.Collection.All.Count(c => c.IsKeepsake);
        Check($"the {all} duels and events in order each find their own, Throwback's Old Timers' Night too ({finds.Count}), {kept} keepsakes, {save.Road.Souvenirs.Count} backs and tints, {RecipeBook.Gifts(env.Camp.Circuits, save).Count} recipe{Short(stray)}",
            finds.Count == all && stray.Count == 0 && Secrets.FoundCount(save, data) == all && kept == 2 && save.Road.Souvenirs.SetEquals(new[] { "machine-oil", "dented-armor", "parcel-tape", "trade-binder", "window-seat" })
            && RecipeBook.Gifts(env.Camp.Circuits, save).Count == 1);
        var bad = Again(save);
        Check($"met again: Times + 1 and nothing in Earned, no token, event, scene, copy, back, recipe or key{Short(bad)}", bad.Count == 0);
        save = env.Reload(save);
        bad = Again(save);
        Check($"the same after save and load{Short(bad)}", bad.Count == 0);
        save.NewGamePlus(env.Camp.Circuits);
        bad = Again(save);
        Check($"the same in New Game+{Short(bad)}", bad.Count == 0 && Secrets.FoundCount(save, data) == all);

        // A total already over its tier (a turn-cap ending or a concession met it first): only a duel that ended by itself finds it.
        foreach (var (id, key, tier) in CareerSecrets)
        {
            var p = CareerTest.Fresh();
            var got = new List<string>();
            foreach (var end in new[] { DuelEnd.TurnCap, DuelEnd.Conceded, DuelEnd.Natural })
            {
                p.Career.Totals[key] = tier + 3;
                var c = Won("ryo");
                c.End = end;
                got.Add(data.AfterDuel(p, Plain(env.Cards), c).Finds.Any(e => e.Def.Id == id) ? "found" : "not");
            }
            Check($"{key} at {tier + 3} on a turn-cap win, their concession, then a win by LP: {string.Join(", ", got)} (want not, not, found)", got.SequenceEqual(new[] { "not", "not", "found" }));
        }

        var one = CareerTest.Fresh();
        int t0 = one.Tokens;
        env.Meet(one, "overkill");
        int first = one.Tokens - t0;
        env.Meet(one, "overkill");
        int want = Br("once") ? 3 : 2;
        Check($"Overkill twice pays {one.Tokens - t0} token; the {all} pay {secretTokens} (want {want})", one.Tokens - t0 == 1 && first == 1 && secretTokens == want);
        Check("a new save finds it again", env.Meet(CareerTest.Fresh(), "overkill").Finds.Count == 1);

        // The week's set feeds Variety Show (dp:300): a secret in it would lead to DP.
        var run = env.Camp.Drive(env.Camp.Save(0), data: data);
        var held = new HashSet<string>();
        void Note() { foreach (var d in data.All) if (run.P.Career.WeekSetHas(CareerStats.Accs, d.Id)) held.Add(d.Id); }
        run.Duel(CareerTest.Ctx(opponent: "kit"), CareerTest.Full(env.Cards));
        Note();
        bool listed = held.Count > 0;
        foreach (var how in env.Meetings) { env.Drive(run, how); Note(); }
        var leaked = held.Where(id => data.Find(id)!.Hidden).ToList();
        Check($"no secret is in the week's set after all {all} with the calendar on ({Secrets.FoundCount(run.P, data)} found; {held.Count - leaked.Count} listed ones were){Short(leaked)}",
            listed && leaked.Count == 0 && Secrets.FoundCount(run.P, data) == all);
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
        foreach (var how in env.Meetings) env.Meet(found, how.Id);
        string text = env.Save(found);
        var loaded = env.Load(text);
        Check($"a save with all {Table.Length} found loads back equal ({text.Length:N0} bytes)", env.Save(loaded) == text && Secrets.FoundCount(loaded, env.Data) == Table.Length
            && loaded.Road.Souvenirs.SetEquals(found.Road.Souvenirs) && loaded.Road.Souvenirs.Count == 5 && RecipeBook.Gifts(env.Camp.Circuits, loaded).Count == 1);
        // A save from before R2 has none of its totals: it loads and writes back as it was, and none of them appears.
        bool New(string l) => l.StartsWith("career ", StringComparison.Ordinal) && (CareerSecrets.Any(c => l.StartsWith($"career {c.key} ", StringComparison.Ordinal)) || l.StartsWith("career " + CareerStats.DeckRunPrefix, StringComparison.Ordinal));
        string older = string.Join("\n", with.Split('\n').Where(l => !New(l)));
        int dropped = with.Split('\n').Count(New);
        var oldSave = env.Load(older);
        Check($"a save from before R2 ({older.Length:N0} bytes, {dropped} new line taken out) loads and writes the same bytes, nothing found", dropped > 0 && env.Save(oldSave) == older && Secrets.FoundCount(oldSave, env.Data) == 0);
        // A save from before R3 has no lesson or report counted: six duels add none, and it writes back the same bytes.
        int r3 = with.Split('\n').Count(l => l.StartsWith("career " + CareerStats.LessonPrefix, StringComparison.Ordinal) || l.StartsWith("career " + CareerStats.ScoutedPrefix, StringComparison.Ordinal));
        Check($"an R2 save ({with.Length:N0} bytes, {r3} of R3's totals in it, want 0) loads and writes the same bytes", r3 == 0 && env.Save(env.Load(with)) == with);
        // Nor has a save from before R4 a tpack: line.
        Check($"an R3 save has no line of R4's ({with.Split('\n').Count(l => l.Contains(TournamentShelf.FreshPrefix))} tpack: lines in it, want 0); the one with everything found has {text.Split('\n').Count(l => l.StartsWith("calendarbought ", StringComparison.Ordinal) && l.Contains(" tpack:"))} (want 1)",
            !with.Contains("tpack:") && text.Split('\n').Count(l => l.StartsWith("calendarbought ", StringComparison.Ordinal) && l.Contains(" tpack:")) == 1);
        var keys = text.Split('\n').Select(l => l.Split(' ')[0]).Distinct().Except(with.Split('\n').Select(l => l.Split(' ')[0])).Where(k => k.StartsWith("secret")).ToList();
        Check($"no line of its own{Short(keys)}", keys.Count == 0);

        // The save says found, but the rewards are gone (an older build, a hand edit): the load gives none of them.
        foreach (bool old in new[] { false, true })
        {
            var stripped = string.Join("\n", text.Split('\n').Where(l => !l.Contains("secret:last-line") && !l.Contains("secret:signed-for") && !l.Contains(Accomplishments.PosterSeenPrefix)
                && !new[] { "machine-oil", "dented-armor", "parcel-tape", "trade-binder", "window-seat" }.Any(l.Contains) && !l.Contains(RecipeBook.GiftPrefix)));
            var p = env.Load(stripped);
            if (old) p.Career.BackfillDone = false;
            int tokens = p.Tokens, copies = p.Collection.All.Count(), seen = p.Seen.Count;
            string earned = string.Join(",", p.Career.Earned.Where(e => env.Data.Find(e.Key)?.Hidden == true).Select(e => $"{e.Key} {e.Value.Times}"));
            var r = env.Data.Backfill(p);
            // The old save's back-fill pays listed tiers' tokens, never a secret's.
            int due = r.Earned.SelectMany(e => e.Rewards).Where(x => x.Kind == "tokens").Sum(x => x.Amount);
            bool looks = p.Road.Souvenirs.Count == 0 && !p.Unlocks.Any(u => u.StartsWith(RecipeBook.GiftPrefix, StringComparison.Ordinal));
            bool clean = looks && r.Finds.Count == 0 && !r.Earned.Any(e => e.Def.Hidden) && p.Tokens == tokens + due && p.Collection.All.Count() == copies
                         && string.Join(",", p.Career.Earned.Where(e => env.Data.Find(e.Key)?.Hidden == true).Select(e => $"{e.Key} {e.Value.Times}")) == earned
                         && !p.Seen.Any(s => s.Contains("secret:") || PosterTable.Any(t => s == Accomplishments.PosterSeenPrefix + t.id)) && (old || p.Seen.Count == seen);
            Check($"loading grants nothing for finds whose rewards are gone{(old ? ", the back-fill due too" : "")}: {p.Tokens - tokens - due} tokens, {p.Collection.All.Count() - copies} copies, no back, recipe or key", clean);
        }
    }

    // ---------------- 8. listing ----------------

    private static void Step8Listing(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 8. What the lists show (3.2):");
        var data = env.Data;
        var p = CareerTest.Fresh();
        Check($"Listed hides all {Table.Length} on a new save", !data.Listed(p).Any(d => d.Hidden) && data.Listed(p).Count > 0);
        bool Titled(string id) => data.TitlesListed(p).Any(t => t.Id == id);
        bool wantTitle = Br("listing");
        Check($"TitlesListed has {data.TitlesListed(p).Count} titles (want 26) and names no secret's (One to Spare listed: {Titled("one-to-spare")}, want {wantTitle})",
            data.TitlesListed(p).Count == 26 && Titled("one-to-spare") == wantTitle && !TitleTable.Skip(1).Any(t => Titled(t.id)));
        env.Meet(p, "one-to-spare");
        Check("once found, it is in Listed and its title in TitlesListed; the other eleven aren't", data.Listed(p).Where(d => d.Hidden).Select(d => d.Id).SequenceEqual(new[] { "one-to-spare" })
            && Titled("one-to-spare") && !TitleTable.Skip(1).Any(t => Titled(t.id)) && data.TitlesListed(p).Count == 27);
        Check("SecretOnly: the 12 titles and 10 posters, no listed one, nothing unknown", TitleTable.All(t => data.SecretOnly("title", t.id)) && PosterTable.All(t => data.SecretOnly("poster", t.id))
            && data.Titles.Count(t => data.SecretOnly("title", t.Id)) == 12 && data.Posters.Count(t => data.SecretOnly("poster", t.Id)) == 10 && !data.SecretOnly("title", "nobody"));
        // The event secrets: in no list before they're found, and then in Listed, one by one.
        {
            var e = CareerTest.Fresh();
            var rows = new List<string>();
            foreach (var (id, _) in EventSecrets)
            {
                bool before = data.Listed(e).Any(d => d.Id == id);
                env.Meet(e, id);
                bool there = data.Listed(e).Any(d => d.Id == id);
                rows.Add($"{id} {before} then {there}");
                if (before || !there) rows[^1] += " WRONG";
            }
            var others = data.Listed(e).Where(d => d.Hidden).Select(d => d.Id).ToList();
            Check($"event secrets in Listed: {string.Join(", ", rows)}; {data.FoundSecrets(e, AccScope.Event)} found of the scope, nothing else hidden shown",
                !rows.Any(x => x.EndsWith("WRONG")) && data.FoundSecrets(e, AccScope.Event) == 4 && others.All(id => Secrets.Found(e, id)) && data.All.Count(d => d.Scope == AccScope.Event) == 4);
        }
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

        // The three career secrets, their totals far over the tier in an old save: the back-fill leaves them, and finding them is no trophy.
        {
            var old = new Profile();
            old.Wins["vera"] = 500;
            foreach (var c in CareerSecrets) old.Career.Totals[c.key] = 500;
            var back = data.Backfill(old);
            var after = CareerSecrets.Select(c => old.Career.Total(c.key)).ToList();
            var r = data.AfterDuel(old, Plain(env.Cards), Won("ryo"));
            Check($"the back-fill earns {back.Earned.Count} listed tiers and none of the 3 career secrets at 500 ({Secrets.FoundCount(old, data)} found with the next win), which raise no careertrophy",
                back.Earned.Count > 0 && !back.Earned.Any(e => e.Def.Hidden) && back.Events.All(e => !CareerSecrets.Any(c => e == "accomplish:" + c.id)) && after.All(n => n == 500)
                && r.Finds.Select(e => e.Def.Id).SequenceEqual(CareerSecrets.Select(c => c.id)) && !r.Events.Contains("careertrophy"));
        }

        var three = new[] { "endlp", "lasthit", "exact" };
        var run = env.Camp.Drive(env.Camp.Save(0), data: data);
        var (stats, context) = env.Duels.First(d => d.id == "exact-change").make(run.P);
        run.Duel(context, stats);
        Check($"endlp, lasthit and exact are SecretKeys, not in Keys nor the day's {run.P.Career.DayBuckets.Count} buckets", DuelStats.SecretKeys.SequenceEqual(three) && !DuelStats.Keys.Intersect(three).Any()
            && !three.Any(CareerStats.IsDayBucketKey) && run.P.Career.DayBuckets.Count > 0 && !run.P.Career.DayBuckets.Keys.Intersect(three).Any());

        var (usedStats, usedContext) = env.Duels.First(d => d.id == "top-of-the-deck").make(run.P);
        run.Duel(usedContext, usedStats);
        var odd = run.P.Career.DayBuckets.Keys.Where(k => !CareerStats.IsDayBucketKey(k) || k.Contains("used")).ToList();
        Check($"the cards you used ({usedStats.Used.Count}) are no per-duel key and in no day bucket{Short(odd)}", usedStats.Used.Count == 1 && usedStats.Used.GetValueOrDefault(Kuriboh) == 1
            && !DuelStats.Keys.Concat(DuelStats.SecretKeys).Any(k => k.StartsWith("used", StringComparison.Ordinal)) && odd.Count == 0);

        // FindNow (F12): a duel's rewards, record and events, once.
        var f = CareerTest.Fresh();
        var now = data.FindNow(f, "overkill");
        Check($"FindNow finds once ({string.Join(" ", now.Events)}, {f.Tokens} token), an event secret too; again, a listed or an unknown id: nothing",
            now.Finds.Count == 1 && f.Tokens == 1 && now.Events.SequenceEqual(new[] { "accomplish:overkill", Secrets.FirstEvent }) && Secrets.Found(f, "overkill")
            && data.FindNow(f, "ring-the-bell").Finds.Count == 1 && Secrets.Found(f, "ring-the-bell")
            && new[] { "overkill", "ring-the-bell", "knockout", "nobody" }.All(id => data.FindNow(f, id) is var r && r.Earned.Count == 0 && r.Events.Count == 0) && f.Tokens == 1);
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

        // The new scenes: each on its own find, once.
        var bad = new List<string>();
        foreach (var (id, scene) in SceneTable)
        {
            var p = CareerTest.Fresh();
            var mine = SceneTable.Select(t => t.scene).ToList();
            var first1 = Play(p, env.Meet(p, id)).Where(mine.Contains).ToList();
            var again = Play(p, env.Meet(p, id)).Where(mine.Contains).ToList();
            if (!first1.SequenceEqual(new[] { scene }) || again.Count > 0) bad.Add($"{id}: [{string.Join(", ", first1)}] then [{string.Join(", ", again)}]");
        }
        Check($"each of the {SceneTable.Length} new scenes plays on its find and not when it is met again{Short(bad)}", bad.Count == 0);

        // Mika's hint, in the alley's own file: only while Out of the Box is unfound, and never with nothing bound.
        {
            var alley = ShopVoice.Load(Path.Combine(env.Root, "campaign", "alley-voice.txt"));
            List<string> Heard(Func<string, bool>? found)
            {
                alley.SecretFound = found;
                var p = CareerTest.Fresh();
                return Enumerable.Range(0, 40).Select(t => alley.Peek(BrawlHook, p, env.Camp.Circuits, new Dictionary<string, string>(), t)?.Text ?? "").Where(t => t.Length > 0).Distinct().ToList();
            }
            var unbound = Heard(null);
            var before = Heard(_ => false);
            var after = Heard(id => id == "out-of-the-box");
            var hint = before.Except(after).ToList();
            Check($"{BrawlHook}: {before.Count} lines while Out of the Box is unfound, {after.Count} once found, {unbound.Count} unbound (want 5, 4, 4); the difference is \"{string.Join(" / ", hint)}\"",
                before.Count == 5 && after.Count == 4 && unbound.SequenceEqual(after) && hint.Count == 1 && hint[0].Contains("straight out of the box"));
        }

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

    /// <summary>The lines that add to the Road's souvenirs or give a gift recipe outside the Grant method, and how many are in it.</summary>
    private static List<string> Givers(string text, out int inside)
    {
        var found = new List<string>();
        inside = 0;
        bool grant = false;
        var lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var code = Regex.Replace(Regex.Replace(lines[i], "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\""), @"//.*$", "");
            if (Regex.IsMatch(code, @"\bvoid Grant\s*\(")) grant = true;
            if (Regex.IsMatch(code, @"\bSouvenirs\s*\.\s*(Add|UnionWith)\s*\(|\bGiveGift\b"))
            {
                if (grant) inside++;
                else found.Add($"line {i + 1}: {code.Trim()}");
            }
            if (grant && code == "        }") grant = false;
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
        // A back or a gift recipe is given in Grant alone.
        var giving = Givers(Source("Accomplishments.cs"), out int inGrant);
        Check($"Accomplishments.cs adds a souvenir and gives a recipe only in Grant ({inGrant} lines there, want 2){Short(giving)}", giving.Count == 0 && inGrant == 2);
        const string grant = "        private void Grant(int x)\n        {\n            profile.Road.Souvenirs.Add(r.Id);\n        }\n";
        int strays = Givers(grant + "        private void Other()\n        {\n            profile.Road.Souvenirs.Add(id);\n            RecipeBook.GiveGift(profile, id);   // GiveGift\n            // GiveGift(\n        }\n", out int inside).Count;
        Check($"a probe: {inside} giver in Grant, {strays} outside it (want 1, 2)", inside == 1 && strays == 2);
        var forms = new[] { "p.Earn(kind, 5);", "p.Spend(kind, 5);", "p.Dp += 5;", "p.Dp = 5;", "p.Dp++;", "p.Dp -= 5;", "p.DpEarned[kind] = 5;" };
        var clean = new[] { "// p.Earn(kind, 5);", "var s = \".Earn(\";", "if (p.Dp == 5) return;", "int n = p.Dp;" };
        int caught = forms.Count(f => Findings("probe", f, secrets: true).Count > 0);
        int past = new[] { "unlocks.GiveKeepsake(p, 1, r, 0, id);", "GiveKeepsake(p, 1, r, id);" }.Count(f => Findings("probe", f, secrets: false).Count == 1);
        int false1 = clean.Count(f => Findings("probe", f, secrets: true).Count > 0) + Findings("probe", "Facts.GiveKeepsake(p, 1, r, id);", secrets: false).Count;
        int want = Br("guard") ? 0 : forms.Length;
        Check($"a probe: {caught} of {forms.Length} DP forms caught (want {want}), {past} of 2 keepsake forms, {false1} false alarms", caught == want && past == 2 && false1 == 0);
    }

    // ---------------- 11. counters ----------------

    /// <summary>Every cell of R2 spec 2.2's table for the three totals, through AfterDuel; each row checks all three.</summary>
    private static void Step11Counters(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 11. The three totals (R2 spec 2.2):");
        var cards = env.Cards;
        const int S = 7, A = 2, C = 4;   // each short of its tier, whatever a row adds
        CareerContext Context(int winner, DuelEnd end, bool tag, string partner, bool chose)
        {
            var c = Won("ryo", tag: tag, partner: partner);
            c.Winner = winner;
            c.End = end;
            c.ChoseSecond = chose;
            return c;
        }
        // One row: the duel, and what it does to sinceconcede, assists and choosesecondwins.
        void Row(string what, (int s, int a, int c) want, int winner, DuelEnd end = DuelEnd.Natural, bool tag = false, bool chose = false, DuelStats? stats = null, string partner = "vera")
        {
            var p = CareerTest.Fresh();
            p.Career.Totals["sinceconcede"] = S;
            p.Career.Totals["assists"] = A;
            p.Career.Totals["choosesecondwins"] = C;
            if (end != DuelEnd.Left)
            {
                stats ??= Plain(cards, tag);
                stats.Tally.Winner = winner;
            }
            env.Data.AfterDuel(p, end == DuelEnd.Left ? null : stats, Context(winner, end, tag, tag ? partner : "", chose));
            var got = (p.Career.Total("sinceconcede"), p.Career.Total("assists"), p.Career.Total("choosesecondwins"));
            Check($"{what}: {got} (want {want})", got == want);
        }
        var same = (S, A, C);
        Row("a loss played out", (S + 1, A, C), 1);
        Row("a loss to a Yata-lock", (S + 1, A, C), 1, DuelEnd.YataLock);
        Row("a tag loss played out", (S + 1, A, C), 1, tag: true);
        // The broken rule: a concession leaves the run alone.
        int conceded = Br("counters") ? S : 0;
        Row("your own concession", (conceded, A, C), 1, DuelEnd.Conceded, chose: true);
        Row("your concession in a tag duel", (conceded, A, C), 1, DuelEnd.Conceded, tag: true);
        Row("a win", same, 0);
        Row("a draw", same, 2, chose: true);
        Row("a duel left mid-way", same, 1, DuelEnd.Left, chose: true);
        Row("a turn-cap loss", same, 1, DuelEnd.TurnCap, chose: true);
        Row("their concession", same, 0, DuelEnd.Conceded, chose: true);

        Row("tag: your partner's hit ends it", (S, A + 1, C), 0, tag: true, stats: TagHit(cards, you: false));
        Row("tag: another partner's (Kit's)", (S, A + 1, C), 0, tag: true, stats: TagHit(cards, you: false), partner: "kit");
        Row("tag: your own hit ends it", same, 0, tag: true, stats: TagHit(cards, you: true));
        Row("tag: their own card ends it", same, 0, tag: true, stats: TagHit(cards, you: false, theirs: true));
        Row("tag: a deck-out, nobody's hit", same, 0, tag: true, stats: Scripted(cards, () => false, M.Damage(1, 800)));
        Row("tag: a partner's hit, but a turn-cap win", same, 0, DuelEnd.TurnCap, tag: true, stats: TagHit(cards, you: false));
        Row("tag: a partner's hit, but their concession", same, 0, DuelEnd.Conceded, tag: true, stats: TagHit(cards, you: false));
        Row("tag: a partner's hit, but the duel lost", (S + 1, A, C), 1, tag: true, stats: TagHit(cards, you: false));
        Row("one-on-one: the same hit", same, 0, stats: Ended(cards, OtherFinisher, battle: false));

        DuelStats Second(bool tag = false) { var s = Plain(cards, tag); s.Tally.FirstPlayer = 1; return s; }
        Row("a win after choosing second", (S, A, C + 1), 0, chose: true, stats: Second());
        Row("the same by a Yata-lock", (S, A, C + 1), 0, DuelEnd.YataLock, chose: true, stats: Second());
        Row("the same in a tag duel", (S, A, C + 1), 0, tag: true, chose: true, stats: Second(true));
        Row("a win going second without choosing it", same, 0, stats: Second());
        Row("a loss after choosing second", (S + 1, A, C), 1, chose: true, stats: Second());
        Row("a turn-cap win after choosing second", same, 0, DuelEnd.TurnCap, chose: true, stats: Second());

        // Plays It Out over whole duels: 14 losses, a concession, then 15 more, a win and a quit among them.
        var run = CareerTest.Fresh();
        string Lose(DuelEnd end = DuelEnd.Natural, int winner = 1)
        {
            var s = Plain(cards);
            s.Tally.Winner = winner;
            return Ids(env.Data.AfterDuel(run, end == DuelEnd.Left ? null : s, Context(winner, end, false, "", false)).Finds);
        }
        var finds = new List<string>();
        for (int i = 0; i < 14; i++) finds.Add(Lose());
        finds.Add(Lose(DuelEnd.Conceded));
        bool conceding = Br("counters") ? run.Career.Total("sinceconcede") == 14 : run.Career.Total("sinceconcede") == 0;
        for (int i = 0; i < 7; i++) finds.Add(Lose());
        finds.Add(Lose(winner: 0));
        finds.Add(Lose(DuelEnd.Left));
        for (int i = 0; i < 7; i++) finds.Add(Lose());
        bool none = finds.All(f => !f.Contains("plays-it-out"));
        var last = Lose();
        Check($"14 losses, a concession, 14 more (a win and a quit between) find nothing of Plays It Out, the 15th finds [{last}]", conceding && none && last == "plays-it-out");

        // Kept by the save, and nothing worked out from the past.
        var q = CareerTest.Fresh();
        q.Career.Totals["sinceconcede"] = 3;
        q.Career.Totals["assists"] = 2;
        q.Career.Totals["choosesecondwins"] = 1;
        var text = env.Save(q);
        var back = env.Load(text);
        Check("the three totals come back from the save, one career line each", CareerSecrets.Select(c => back.Career.Total(c.key)).SequenceEqual(new[] { 3, 2, 1 })
            && CareerSecrets.All(c => text.Split('\n').Count(l => l.TrimEnd('\r').StartsWith($"career {c.key} ", StringComparison.Ordinal)) == 1) && CareerSecrets.All(c => CareerStats.Keys.Contains(c.key)));
        var old = new Profile();
        old.Losses["vera"] = 500;
        old.Wins["vera"] = 500;
        env.Data.Backfill(old);
        var start = CareerSecrets.Select(c => old.Career.Total(c.key)).ToList();
        var (ls, lc) = (Plain(cards), Context(1, DuelEnd.Natural, false, "", false));
        ls.Tally.Winner = 1;
        env.Data.AfterDuel(old, ls, lc);
        Check($"an old save with 500 losses ({old.Career.Total("losses")} now) starts at {string.Join(", ", start)}, then counts {old.Career.Total("sinceconcede")}, nothing found",
            old.Career.Total("losses") == 501 && start.All(n => n == 0) && old.Career.Total("sinceconcede") == 1 && Secrets.FoundCount(old, env.Data) == 0);
    }

    // ---------------- 12. decks ----------------

    private static void Step12Decks(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 12. A deck's run of wins, and the starter a save began with (R2 spec 2.2, 3.2):");
        var cards = env.Cards;
        List<uint> one = Elves(501), two = Elves(502), three = Elves(503);
        CareerResult Play(Profile p, IReadOnlyList<uint> main, int winner = 0, DuelEnd end = DuelEnd.Natural, string name = "mine", bool loaner = false, CareerMode mode = CareerMode.Circuit, uint hash = 0)
        {
            bool tag = mode == CareerMode.Tag;
            var s = Plain(cards, tag);
            s.Tally.Winner = winner;
            var c = CareerTest.Ctx(winner: winner, mode: mode, tag: tag, loaner: loaner, end: end, deck: name, main: main, opponent: "ryo", partner: tag ? "vera" : "");
            c.LostRun = 0;
            c.MainHash = hash;
            return env.Data.AfterDuel(p, end == DuelEnd.Left ? null : s, c);
        }
        uint H(List<uint> main) => CareerStats.Hash(main);
        int Run(Profile p, List<uint> main) => Secrets.DeckRun(p, main);
        List<string> Lines(Profile p) => p.Career.Totals.Where(t => t.Key.StartsWith(CareerStats.DeckRunPrefix, StringComparison.Ordinal) && t.Value != 0).Select(t => t.Key).ToList();
        Profile Five(string name = "mine")
        {
            var p = CareerTest.Fresh();
            for (int i = 0; i < 5; i++) Play(p, one, name: name);
            return p;
        }

        // Ten in a row, in any mode, tag included.
        {
            var p = CareerTest.Fresh();
            var modes = new[] { CareerMode.Circuit, CareerMode.Locals, CareerMode.Tag, CareerMode.Ladder, CareerMode.Alley, CareerMode.Road, CareerMode.Guest, CareerMode.Cup, CareerMode.Weekend };
            bool early = modes.Any(m => Play(p, one, mode: m).Finds.Any(e => e.Def.Id == "whisperer"));
            int nine = Run(p, one);
            bool found = Play(p, one).Finds.Any(e => e.Def.Id == "whisperer");
            Check($"nine wins in nine modes: a run of {nine}, Deck Whisperer {(early ? "found" : "not found")}; the 10th ({Run(p, one)}) {(found ? "finds" : "doesn't find")} it, one token ({p.Tokens})",
                nine == 9 && !early && Run(p, one) == 10 && found && p.Tokens == 1);
            var key = CareerStats.DeckRunKey(CareerStats.Hash(one));
            var text = env.Save(p);
            Check($"the run is one line, \"career {key} 10\", kept by the save; the list's order doesn't matter; another list has none",
                key == "deckrun-" + CareerStats.Hash(one).ToString(System.Globalization.CultureInfo.InvariantCulture) && Lines(p).SequenceEqual(new[] { key }) && text.Split('\n').Any(l => l.TrimEnd('\r') == $"career {key} 10")
                && Run(env.Load(text), one) == 10 && Secrets.DeckRun(p, Enumerable.Reverse(one)) == 10 && Run(p, two) == 0 && Secrets.DeckRun(p, Array.Empty<uint>()) == 0
                && !CareerStats.Keys.Any(k => k.StartsWith("deckrun", StringComparison.Ordinal)));
        }

        // From a run of five: what one more duel makes of it.
        void After(string what, int want, Action<Profile> play)
        {
            var p = Five();
            play(p);
            Check($"5 wins, then {what}: {Run(p, one)} (want {want}), {Lines(p).Count} line(s)", Run(p, one) == want && (want > 0) == Lines(p).Contains(CareerStats.DeckRunKey(CareerStats.Hash(one))));
        }
        After("a loss", 0, p => Play(p, one, 1));
        After("a tag loss", 0, p => Play(p, one, 1, mode: CareerMode.Tag));
        After("a turn-cap loss", 0, p => Play(p, one, 1, DuelEnd.TurnCap));
        After("a concession", 0, p => Play(p, one, 1, DuelEnd.Conceded));
        After("a duel left mid-way, with no deck list", 0, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left));
        After("a draw", 5, p => Play(p, one, 2));
        After("a turn-cap win", 5, p => Play(p, one, 0, DuelEnd.TurnCap));
        After("their concession", 5, p => Play(p, one, 0, DuelEnd.Conceded));
        After("a Yata-lock win", 6, p => Play(p, one, 0, DuelEnd.YataLock));
        After("a loss with another deck", 5, p => Play(p, two, 1, name: "other"));
        After("another deck left mid-way", 5, p => { Play(p, two, name: "other"); Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "other"); });
        After("a win with a loaner of the same list", 5, p => Play(p, one, 0, name: "lent", loaner: true));
        After("a loss with a loaner of the same list", 5, p => Play(p, one, 1, name: "lent", loaner: true));
        After("a win after a rename", 6, p => Play(p, one, name: "renamed"));
        After("a win with the list in another order", 6, p => Play(p, Enumerable.Reverse(one).ToList()));
        // Left mid-way, a deck is known by its name and, since the live duel keeps it, by its list's hash: the hash wins.
        After("a renamed deck left mid-way, known by its hash", 0, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "never", hash: H(one)));
        After("the deck left mid-way with no name, known by its hash", 0, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "", hash: H(one)));
        After("another list left mid-way under this deck's name", 5, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, hash: H(two)));
        After("a loaner of the same list left mid-way", 5, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "lent", loaner: true, hash: H(one)));
        After("a loaner with no name left mid-way", 5, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "", loaner: true, hash: H(one)));
        After("a deck never played left mid-way, its list unknown", 5, p => Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "never"));

        // The same through the save and LiveDuels.Settle, as a launch after a quit does it.
        {
            var guests = new GuestList(new List<Guest>());
            LiveDuel Live(uint hash) => new LiveDuel { Kind = LiveDuels.Circuit, Event = 0, Match = 0, MainHash = hash };
            string LiveLine(string text) => text.Split('\n').Select(l => l.TrimEnd('\r')).SingleOrDefault(l => l.StartsWith("liveduel ", StringComparison.Ordinal)) ?? "";
            bool Settle(Profile p) => LiveDuels.Settle(p, env.Camp.Circuits, env.Camp.Library, guests, career: env.Data)?.Career != null && p.LiveDuel == null && p.Career.Total("left") == 1;
            Profile Nine(string name)
            {
                var p = CareerTest.Fresh();
                for (int i = 0; i < 9; i++) Play(p, one, name: name);
                p.Deck = name;
                return p;
            }

            var p = Nine("old");
            p.Deck = "new";
            p.LiveDuel = Live(H(one));
            var line = LiveLine(env.Save(p));
            p = env.Reload(p);
            bool settled = Settle(p);
            int run = Run(p, one);
            var next = Play(p, one, name: "new");
            Check($"nine wins, the deck renamed, a duel quit, saved as \"{line}\", loaded and settled ({settled}): a run of {run}; a win makes it {Run(p, one)}, Deck Whisperer not found (want 0, 1)",
                line == $"liveduel circuit 0 0 0 0 - {H(one).ToString(System.Globalization.CultureInfo.InvariantCulture)}" && settled && run == 0 && Run(p, one) == 1 && next.Finds.Count == 0);

            p = Nine("mine");
            for (int i = 0; i < 9; i++) Play(p, two, name: "other");
            p.Deck = "other";
            p.LiveDuel = Live(H(one));
            p = env.Reload(p);
            settled = Settle(p);
            Check($"a duel quit, then settled with another deck picked ({settled}): the played deck's run {Run(p, one)}, the picked one's {Run(p, two)}, whose line keeps its own list {p.Career.Decks["other"].Hash == H(two)} (want 0, 9, True)",
                settled && Run(p, one) == 0 && Run(p, two) == 9 && p.Career.Decks["other"].Hash == H(two));

            // A save from before the hash: six fields, written back the same; the deck p.Deck names loses its run. A bad hash is none.
            const string six = "liveduel circuit 0 0 0 0 -";
            p = Nine("mine");
            p.LiveDuel = Live(0);
            var text = env.Save(p);
            line = LiveLine(text);
            var rows = new List<string>();
            bool ok = line == six;
            foreach (var given in new[] { six, six + " x", six + " -5", six + " 99999999999" })
            {
                var q = env.Load(text.Replace(line, given));
                bool read = q.LiveDuel is LiveDuel d && d.Kind == LiveDuels.Circuit && d.Event == 0 && d.Match == 0 && d.MainHash == 0 && LiveLine(env.Save(q)) == six;
                bool done = Settle(q);
                ok &= read && done && Run(q, one) == 0;
                rows.Add($"\"{given}\" read {read}, settled {done}, run {Run(q, one)}");
            }
            Check($"a live duel with no hash is written \"{line}\"; {string.Join("; ", rows)} (want run 0 each)", ok);

            // A tag duel's Loaner is also a partner's: the hash says the main was yours, for the run alone. Two loads of one save, that line apart.
            p = Nine("mine");
            p.LiveDuel = new LiveDuel { Kind = LiveDuels.TagCup, Event = 0, Match = 0, Loaner = true, MainHash = H(one) };
            text = env.Save(p);
            line = LiveLine(text);
            Profile yours = env.Load(text), lent = env.Load(text.Replace(line, "liveduel tag 0 0 1 0 -"));
            bool same = lent.LiveDuel is LiveDuel l && l.Loaner && l.MainHash == 0;
            settled = Settle(yours);
            Check($"a tag duel quit, your own deck beside a partner's loaner (\"{line}\", {settled}): a run of {Run(yours, one)} (want 0)", settled && Run(yours, one) == 0);
            settled = Settle(lent);
            Check($"a tag duel quit with a loaner of your own (no hash), or an older save's line ({same}, {settled}): a run of {Run(lent, one)} (want 9)", same && settled && Run(lent, one) == 9);
            List<string> Rest(Profile q) => env.Save(q).Split('\n').Where(x => !x.StartsWith("career " + CareerStats.DeckRunPrefix, StringComparison.Ordinal) && !x.StartsWith("started ", StringComparison.Ordinal)).ToList();
            List<string> ra = Rest(yours), rb = Rest(lent);
            var apart = ra.Except(rb).Concat(rb.Except(ra)).ToList();
            Check($"the run apart, the two saves are equal line for line ({ra.Count} and {rb.Count}): the same pay and counts, both counted as a loaner's ({yours.Career.Decks["mine"].Loaner}, {lent.Career.Decks["mine"].Loaner}){Short(apart)}",
                ra.SequenceEqual(rb) && yours.Career.Decks["mine"].Loaner && lent.Career.Decks["mine"].Loaner);
        }

        {
            var p = Five();
            Play(p, two);
            int changed = Run(p, two), old = Run(p, one), lines = Lines(p).Count;
            Play(p, one);
            Check($"one card changed: the new list at {changed}, the old one at {old}, {lines} line; changed back: {Run(p, one)} (want 1, 0, 1; 1)", changed == 1 && old == 0 && lines == 1 && Run(p, one) == 1 && Lines(p).Count == 1);
            p = Five();
            Play(p, two, 1);
            Check($"one card changed, then lost: {Lines(p).Count} lines (want 0)", Lines(p).Count == 0);
            p = Five();
            Play(p, two, 2);
            Check($"one card changed, then drawn: {Lines(p).Count} lines (want 0)", Lines(p).Count == 0);

            // Two decks, one list: one run; it goes only when neither has the list.
            p = Five();
            Play(p, one, name: "twin");
            int both = Run(p, one);
            Play(p, two);
            int still = Run(p, one);
            Play(p, three, name: "twin");
            Check($"two decks with one list share its run ({both}); one changed: {still}; both changed: {Run(p, one)}, {Lines(p).Count} lines (want 6, 6, 0, 2)", both == 6 && still == 6 && Run(p, one) == 0 && Lines(p).Count == 2);
            p = Five();
            Play(p, one, name: "twin");
            Play(p, Array.Empty<uint>(), 1, DuelEnd.Left, "twin");
            Check($"the second of them left mid-way ends it for both: {Run(p, one)}", Run(p, one) == 0);
        }
        Check($"Shared: {Secrets.Shared(new uint[] { 1, 1, 1, 2 }, new uint[] { 1, 1, 3 })} of 3 and 2 copies, {Secrets.Shared(new uint[] { 1, 1, 3 }, new uint[] { 1, 1, 1, 2 })} the other way, "
              + $"{Secrets.Shared(one, one)} with itself, {Secrets.Shared(one, Array.Empty<uint>())} with nothing (want 2, 2, 40, 0)",
            Secrets.Shared(new uint[] { 1, 1, 1, 2 }, new uint[] { 1, 1, 3 }) == 2 && Secrets.Shared(new uint[] { 1, 1, 3 }, new uint[] { 1, 1, 1, 2 }) == 2 && Secrets.Shared(one, one) == 40 && Secrets.Shared(one, Array.Empty<uint>()) == 0);

        // The starter: every one of the seven, new and after four copies are sold. The broken rule: the best share of distinct cards, strictly.
        string Strictly(Profile p)
        {
            var mine = env.Base(p.Collection.All.Where(c => c.Source == CopySource.Starter).Select(c => c.Code)).ToHashSet();
            var shares = env.Starters.Select(s => (s.Name, share: mine.Count(s.All.Contains) / (double)Math.Max(1, mine.Count))).OrderByDescending(x => x.share).ToList();
            return shares[0].share > shares[1].share ? shares[0].Name : "";
        }
        string Named(Profile p) => string.Join("+", Secrets.StartersOf(p, env.Facts).Select(s => s.Name));
        foreach (bool sold in new[] { false, true })
        {
            var rows = new List<string>();
            var wrong = new List<string>();
            foreach (var name in StarterNames)
            {
                var p = Profile.New(env.DeckFile(name), cards, env.Camp.Printings);
                if (sold) foreach (var c in p.Collection.All.OrderBy(c => c.Id).Take(4).ToList()) p.Collection.Remove(c);
                // Cards bought since aren't the starter's.
                foreach (var code in env.Starter(name == "zombies" ? "warriors" : "zombies").Main.Distinct()) p.Collection.Add(code, Rarity.Common, 1, CopySource.Shop, 40);
                string got = Named(p), want = Br("decks") ? Strictly(p) : name;
                rows.Add(got);
                if (got != want) wrong.Add($"{name}: \"{got}\" (want \"{want}\")");
            }
            Check($"StartersOf names each of the {StarterNames.Length} starters{(sold ? " with four of its copies sold" : "")}: {string.Join(", ", rows)}{Short(wrong)}", wrong.Count == 0);
        }
        {
            var none = CareerTest.Fresh();
            foreach (var code in env.Starter("classic").Main.Distinct()) none.Collection.Add(code, Rarity.Common, 3);
            var few = CareerTest.Fresh();
            foreach (var code in env.Starter("classic").All.Distinct().Take(5)) few.Collection.Add(code, Rarity.Common, 1, CopySource.Starter);
            var twins = new SecretFacts { BaseCode = env.Facts.BaseCode, Starters = () => new[] { env.Starter("classic"), new StarterList { Name = "again", Main = env.Starter("classic").Main, All = env.Starter("classic").All } } };
            var p = CareerTest.Fresh();
            GiveStarter(p, env.Starter("classic"));
            var tie = Secrets.StartersOf(p, twins).Select(s => s.Name).ToList();
            Check($"no starter copies: \"{Named(none)}\"; five of one: \"{Named(few)}\"; two that tie: {string.Join(" and ", tie)} (want none, none, both)",
                Named(none) == "" && Named(few) == "" && tie.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "again", "classic" }));
        }
    }

    // ---------------- 13. looks ----------------

    private static void Step13Looks(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 13. The card backs and the tint a secret opens (R2 spec 3.2, R3 spec 3.4):");
        var road = env.Road;
        var backs = new[] { ("still-starts", "machine-oil", "back"), ("no-retreat", "dented-armor", "back"), ("return-address", "parcel-tape", "back"), ("trade-night", "trade-binder", "back"), ("by-the-window", "window-seat", "tint") };
        Souvenir? Item(Profile p, string id) => Souvenirs.Catalogue(road, p.Road).FirstOrDefault(x => x.Id == id);
        foreach (var (secret, id, kind) in backs)
        {
            var other = backs.First(b => b.Item2 != id).Item2;
            var p = CareerTest.Fresh();
            p.Road.EarnMiles(5000);
            int listed = Souvenirs.Catalogue(road, p.Road).Count;
            bool bought = Souvenirs.Buy(p.Road, road, id), wore = Souvenirs.Equip(p.Road, road, kind, id), want = Br("looks");
            Check($"{id} unfound: {(Item(p, id) == null ? "not in the stand" : "IN THE STAND")}, Buy {bought} (want {want}), Equip {wore}, {p.Road.MilesSpent} Miles spent",
                Item(p, id) == null && bought == want && !wore && p.Road.MilesSpent == 0 && p.Road.Miles == 5000 && p.Road.Souvenirs.Count == 0);
            int dp = p.Dp, tokens = p.Tokens;
            var r = env.Meet(p, secret);
            int paid = p.Dp - dp - r.FirstDp - r.CareerDp - r.DayDp - r.WeekDp;
            var item = Item(p, id);
            Check($"{secret} found: {id} owned {item?.Owned}, open {item?.Open}, price {item?.Price}, one item more ({Souvenirs.Catalogue(road, p.Road).Count - listed}), not worn; {other} still unseen; no Miles, DP {paid}",
                item != null && item.Owned && item.Open && item.Price == 0 && item.Kind == kind && item.LockReason == "" && Souvenirs.Catalogue(road, p.Road).Count == listed + 1 && !p.Road.Equipped.ContainsKey(kind)
                && Item(p, other) == null && p.Road.Miles == 5000 && p.Road.MilesSpent == 0 && paid == 0 && p.Road.Souvenirs.SetEquals(new[] { id }));
            bool again = Souvenirs.Buy(p.Road, road, id);
            bool on = Souvenirs.Equip(p.Road, road, kind, id) && p.Road.Equipped.GetValueOrDefault(kind) == id && !Souvenirs.Equip(p.Road, road, kind, other) && !Souvenirs.Equip(p.Road, road, kind == "back" ? "tint" : "back", id);
            var q = env.Reload(p);
            q.NewGamePlus(env.Camp.Circuits);
            var kept = env.Reload(q);
            bool off = Souvenirs.Equip(kept.Road, road, kind, null) && kept.Road.Souvenirs.Contains(id);
            Check($"bought again {again} (want False); worn {on}; after a save, a load and New Game+ owned {Item(kept, id)?.Owned}, still worn {q.Road.Equipped.GetValueOrDefault(kind) == id}; taken off and kept {off}",
                !again && on && Item(kept, id)?.Owned == true && q.Road.Equipped.GetValueOrDefault(kind) == id && off && kept.Road.MilesSpent == 0 && tokens <= kept.Tokens);
        }
    }

    // ---------------- 14. gift ----------------

    private static void Step14Gift(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 14. Kit's recipe (R2 spec 3.2):");
        var circuits = env.Camp.Circuits;
        const string key = "kit|" + GiftDeck;
        bool Kit(Recipe r) => r.Owner.Id == "kit" && r.Deck == GiftDeck;
        // Some recipes of the campaign's own first: the first two matches won.
        var p = CareerTest.Fresh();
        p.MatchWins[Profile.MatchKey(0, 0)] = p.MatchWins[Profile.MatchKey(0, 1)] = 1;
        RecipeBook.Stamp(circuits, p);
        int unlocked = RecipeBook.Unlocked(circuits, p).Count, fresh = RecipeBook.New(circuits, p), all = RecipeBook.All(circuits).Count, seq = p.RecipeSeq;
        var orders = new[] { RecipeOrder.Newest, RecipeOrder.Strongest, RecipeOrder.Circuit };
        int Power(Recipe r) => Kit(r) ? 2000 : 1500;
        List<RecipeGroup> Groups(Profile q, RecipeOrder o) => RecipeBook.Ordered(circuits, q, o, r => Power(r));
        Check($"unfound: {RecipeBook.Gifts(circuits, p).Count} gifts; in none of {unlocked} unlocked, {all} recipes and the 3 orders", RecipeBook.Gifts(circuits, p).Count == 0 && unlocked >= 1
            && !RecipeBook.Unlocked(circuits, p).Any(Kit) && !RecipeBook.All(circuits).Any(r => Kit(r) || r.Gift || r.Circuit < 0) && !orders.Any(o => Groups(p, o).Any(g => g.Name == "GIFTS" || g.Rows.Any(Kit))));
        Check("IsGift: kit-swordsoul alone", RecipeBook.IsGift(GiftDeck) && !new[] { "", "classic", "swordsoul", "kit", "kit-own-deck" }.Any(RecipeBook.IsGift));

        int dp = p.Dp, miles = p.Road.Miles;
        var res = env.Meet(p, "kits-binder");
        var gifts = RecipeBook.Gifts(circuits, p);
        var gift = gifts.FirstOrDefault() ?? new Recipe();
        Check($"found: {gifts.Count} gift, {gift.Owner.Id}'s {gift.Deck}, circuit {gift.Circuit}, \"{gift.Where}\"; unlocked {RecipeBook.IsUnlocked(gift, circuits, p)}; no DP or Miles",
            gifts.Count == 1 && Kit(gift) && gift.Gift && gift.Circuit == -1 && gift.Where == "A gift from Kit" && !gift.Boss && !gift.Former && RecipeBook.IsUnlocked(gift, circuits, p)
            && p.Unlocks.Contains(RecipeBook.GiftPrefix + GiftDeck) && p.Dp - dp == res.FirstDp + res.CareerDp && p.Road.Miles == miles);
        if (gifts.Count != 1) return;
        Check($"not in All ({RecipeBook.All(circuits).Count}); last in Unlocked ({RecipeBook.Unlocked(circuits, p).Count}, one more), New {RecipeBook.New(circuits, p)} (one more), first in Newest",
            RecipeBook.All(circuits).Count == all && !RecipeBook.All(circuits).Any(Kit) && RecipeBook.Unlocked(circuits, p).Count == unlocked + 1 && Kit(RecipeBook.Unlocked(circuits, p)[^1])
            && RecipeBook.New(circuits, p) == fresh + 1 && Kit(RecipeBook.Newest(circuits, p)[0]));
        int stamp = p.RecipeStamps.GetValueOrDefault(key);
        bool twice = RecipeBook.GiveGift(p, GiftDeck);
        Check($"its stamp is {stamp} (want {seq + 1}), and giving it again changes nothing ({twice}, {p.RecipeStamps.GetValueOrDefault(key)}, {p.RecipeSeq}); no other deck can be given",
            stamp == seq + 1 && !twice && p.RecipeStamps[key] == stamp && p.RecipeSeq == stamp && !RecipeBook.GiveGift(p, "classic") && !p.Unlocks.Contains(RecipeBook.GiftPrefix + "classic"));

        List<string> Where(RecipeOrder o) => Groups(p, o).Where(g => g.Rows.Any(Kit)).Select(g => $"{g.Name} #{g.Rows.FindIndex(Kit) + 1} of {g.Rows.Count(Kit)}").ToList();
        var asNew = Where(RecipeOrder.Newest);
        var strong = Where(RecipeOrder.Strongest);
        p.Seen.Add(RecipeBook.SeenKey(gift));
        var asSeen = Where(RecipeOrder.Newest);
        var circuitOrder = Groups(p, RecipeOrder.Circuit);
        Check($"the orders: Newest {string.Join(", ", asNew)}, opened {string.Join(", ", asSeen)}; Strongest {string.Join(", ", strong)}; Circuit {string.Join(" / ", circuitOrder.Select(g => $"\"{g.Name}\" {g.Rows.Count}"))}",
            asNew.SequenceEqual(new[] { "NEW #1 of 1" }) && asSeen.SequenceEqual(new[] { "UNLOCKED #1 of 1" }) && strong.SequenceEqual(new[] { "UNLOCKED #1 of 1" })
            && circuitOrder.Count == 2 && circuitOrder[0].Name == "" && !circuitOrder[0].Rows.Any(Kit) && circuitOrder[1].Name == "GIFTS" && circuitOrder[1].Rows.Count == 1 && Kit(circuitOrder[1].Rows[0]));

        int pack = RecipeShop.PackPriceFor(GiftDeck, circuits), house = SelectionPacks.PriceFor(GiftDeck, circuits), want = Br("gift") ? 300 : 2500;
        Check($"its packs cost {pack:N0} DP (want {want:N0}), its house pack {house} (want {ShopPrices.Selection("Master")}, Master's); a deck nobody plays stays at {RecipeShop.PackPriceFor("nobody", circuits)} and {SelectionPacks.PriceFor("nobody", circuits)}",
            pack == want && house == ShopPrices.Selection("Master") && house != ShopPrices.Selection(null) && RecipeShop.PackPriceFor("nobody", circuits) == RecipeShop.BasePackPrice && SelectionPacks.PriceFor("nobody", circuits) == ShopPrices.Selection(null));

        // Save, load, New Game+: still there, with no kept line of its own (the campaign's recipes have theirs).
        var next = env.Reload(p);
        next.NewGamePlus(circuits);
        next = env.Reload(next);
        var keptLines = next.Unlocks.Where(u => u.StartsWith(RecipeBook.KeptPrefix, StringComparison.Ordinal)).ToList();
        Check($"after a save, a load and New Game+: {RecipeBook.Gifts(circuits, next).Count} gift, stamp {next.RecipeStamps.GetValueOrDefault(key)}; {keptLines.Count} recipes kept, Kit's not among them",
            RecipeBook.Gifts(circuits, next).Count == 1 && next.RecipeStamps.GetValueOrDefault(key) == stamp && keptLines.Count == unlocked && !keptLines.Any(l => l.Contains(GiftDeck)));
        // The champion mark keeps this cycle's recipes too: the last circuit cleared in a New Game+ cycle.
        {
            var q = CareerTest.Fresh();
            q.Cycle = 1;
            RecipeBook.GiveGift(q, GiftDeck);
            int last = circuits.All.Count - 1, matches = circuits.All[last].Matches.Count;
            for (int c = 0; c <= last; c++) for (int m = 0; m < circuits.All[c].Matches.Count; m++) if (c < last || m < matches - 1) q.MatchWins[Profile.MatchKey(c, m)] = 1;
            circuits.Record(q, last, matches - 1, 0);
            var marked = q.Unlocks.Where(u => u.StartsWith(RecipeBook.KeptPrefix, StringComparison.Ordinal)).ToList();
            Check($"the champion mark ({q.Unlocks.Contains(Circuits.ChampionKey)}) keeps {marked.Count} recipes, Kit's not among them, and it stays a gift",
                q.Unlocks.Contains(Circuits.ChampionKey) && marked.Count > 0 && !marked.Any(l => l.Contains(GiftDeck)) && RecipeBook.Gifts(circuits, q).Count == 1);
        }
        // No Kit in the roster (a mod's): nothing to list, and nothing breaks.
        var without = Circuits.Load(Path.Combine(env.Root, "campaign", "circuits.txt"), env.Camp.Roster.Where(r => r.Id != "kit").ToList());
        Check($"no Kit in the roster: {RecipeBook.Gifts(without, p).Count} gifts, {RecipeBook.Unlocked(without, p).Count} unlocked, New and the 3 orders run",
            circuits.Character("kit")?.Id == "kit" && circuits.Character("nobody") == null && without.Character("kit") == null && RecipeBook.Gifts(without, p).Count == 0
            && RecipeBook.Unlocked(without, p).Count == unlocked && RecipeBook.New(without, p) == fresh && RecipeBook.Newest(without, p).Count == unlocked
            && orders.All(o => RecipeBook.Ordered(without, p, o).All(g => g.Name != "GIFTS" && !g.Rows.Any(Kit))));
    }

    // ---------------- 15. events ----------------

    private static void Step15Events(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 15. The screen events (R3 spec 3.2):");
        var data = env.Data;
        string CalendarLines(Profile p) => string.Join("|", env.Save(p).Split('\n').Where(l => l.StartsWith("calendar", StringComparison.Ordinal)));
        int again = Br("events") ? 1 : 0;   // the broken rule: the second raise pays again
        foreach (var (id, raise) in EventSecrets)
        {
            var p = env.Camp.Save(0);
            env.How(id).Ready(p);
            int dp = p.Dp, tokens = p.Tokens;
            var calendar = CalendarLines(p);
            var one = data.Raise(p, raise, env.On(p, 0));
            var text = env.Save(p);
            var two = data.Raise(p, raise, env.On(p, 0));
            bool same = env.Save(p) == text;
            Check($"\"{raise}\" finds [{Ids(one.Finds)}], events {string.Join(" ", one.Events)}; again {two.Finds.Count} (want {again}), the save {(same ? "the same" : "CHANGED")}; {p.Dp - dp} DP, {p.Tokens - tokens} tokens, Times {p.Career.Earned.GetValueOrDefault(id)?.Times}",
                one.Finds.Select(e => e.Def.Id).SequenceEqual(new[] { id }) && one.Earned.Count == 1 && one.Dp == 0 && one.Events.SequenceEqual(new[] { "scorebook", "accomplish:" + id, Secrets.FirstEvent }.Where(e => id != "return-address" || e.StartsWith("accomplish:")))
                && two.Finds.Count == again && two.Events.Count == 0 && same && p.Dp == dp && p.Tokens == tokens && p.Career.Earned[id].Times == 1 && CalendarLines(p) == calendar);
            // The next save load knows it too.
            var q = env.Reload(p);
            var r = data.Raise(q, raise, env.On(q, 0));
            if (r.Earned.Count > 0 || !Secrets.Found(q, id)) Check($"\"{raise}\" after a save and a load finds nothing", false);
        }

        // Nothing for a name nobody has, an entry's own id, a listed entry, another day, or a check unmet.
        var bad = new List<string>();
        int tries = 0;
        void Nothing(string what, string raise, Func<Profile, IGameCalendar?> calendar, Action<Profile>? ready = null)
        {
            tries++;
            var p = env.Camp.Save(0);
            ready?.Invoke(p);
            var text = env.Save(p);
            var r = data.Raise(p, raise, calendar(p));
            if (r.Earned.Count > 0 || r.Events.Count > 0 || r.Scenes.Count > 0 || env.Save(p) != text) bad.Add(what);
        }
        foreach (var name in new[] { "nothing-has-this", "", "Bell", "bell ", "event:bell", "ring-the-bell", "knockout", "overkill", "signed-for", "won" }) Nothing($"\"{name}\"", name, p => env.On(p, 0), p => { p.Seen.Add("finale"); MarkFound(p, "first-page"); });
        foreach (var id in new[] { "early-delivery", "return-address" })
        {
            var how = env.How(id);
            for (int d = 1; d < 7; d++) { int day = d; Nothing($"{how.Raise} on a {GameCalendar.DayName(d)}", how.Raise, p => env.On(p, day), how.Ready); }
            Nothing(how.Raise + " with no calendar", how.Raise, _ => null, how.Ready);
            Nothing(how.Raise + " with the null calendar", how.Raise, _ => NullCalendar.Instance, how.Ready);
        }
        Nothing("the bell before the finale", "bell", p => env.On(p, 0));
        Nothing("a postcard before Signed For", "postcard", p => env.On(p, 0));
        Check($"{tries} raises that name nothing, a listed entry or a duel's, or come on another day, find nothing and leave the save as it was{Short(bad)}", bad.Count == 0);
        {
            // With no calendar the two that want no day still work.
            var p = CareerTest.Fresh();
            env.How("ring-the-bell").Ready(p);
            var got = new[] { "bell", "lessonagain" }.SelectMany(n => data.Raise(p, n, null).Finds.Select(e => e.Def.Id)).ToList();
            Check($"with no calendar: {string.Join(", ", got)} (want the bell and the lessons)", got.SequenceEqual(new[] { "ring-the-bell", "twice-on-purpose" }));
        }

        // "day.duels" alone, with no "on:" beside it to need a calendar too: 0 duels today is only true where a day is running.
        {
            const string text = "acc: x | event | X\ntext: t\nneed: event:probe day.duels==0\npays: title:t\nhidden: note | place\nfind: few\ntitle: t | T\n";
            foreach (var (what, calendar, want) in new (string, Func<Profile, IGameCalendar?>, int)[]
                     {
                         ("no calendar", _ => null, again),
                         ("the null calendar", _ => NullCalendar.Instance, again),
                         ("a stopped calendar on a Wednesday", _ => new StoppedCalendar(), again),
                         ("a running one", p => env.On(p, 2), 1 - again),
                     })
            {
                var probe = env.Parse(text);
                var p = env.Camp.Save(0);
                var c = calendar(p);
                int finds = probe.Raise(p, "probe", c).Finds.Count;
                Check($"day.duels==0 with no \"on:\", {what} ({(c == null ? "none" : $"running {c.Running}, {c.DuelsToday} duels today")}): {finds} finds (want {want})",
                    probe.Problems.Count == 0 && finds == want && (c == null || c.DuelsToday == 0));
            }
        }

        // The Scorebook's scene is the first accomplishment's, unless the third duel brought it already.
        foreach (var (duels, scene) in new[] { (0, true), (2, true), (3, false), (40, false) })
        {
            var p = env.Camp.Save(0);
            env.How("ring-the-bell").Ready(p);
            if (duels > 0) p.Career.Totals["duels"] = duels;
            bool nothing = p.Career.Earned.Count == 0;
            var r = data.Raise(p, "bell", env.On(p, 0));
            bool want = scene != (again == 1);
            Check($"the first find of a save with {p.Career.Total("duels")} duels and nothing earned: events {string.Join(" ", r.Events)} (want the Scorebook's scene: {(want ? "yes, first" : "no")})",
                nothing && r.Finds.Count == 1 && r.Events.Count(e => e == "scorebook") == (want ? 1 : 0) && (!want || r.Events[0] == "scorebook"));
        }

        // A hundred times each, all four, beside the save as it was before.
        {
            var p = env.Camp.Save(0);
            foreach (var (id, _) in EventSecrets) env.How(id).Ready(p);
            int dp = p.Dp, tokens = p.Tokens, exp = p.Exp, finds = 0, copies = p.Collection.All.Count();
            var calendar = CalendarLines(p);
            int Week() => p.Career.WeekSets.Values.Sum(v => v.Count);
            for (int i = 0; i < 100; i++) foreach (var (_, raise) in EventSecrets) finds += data.Raise(p, raise, env.On(p, 0)).Finds.Count;
            Check($"100 raises of each: {finds} finds (want 4), {p.Dp - dp} DP, {p.Tokens - tokens} tokens, {p.Exp - exp} EXP, {p.Collection.All.Count() - copies} copies, {p.DpEarned.Values.Sum()} DP in the ledger, {Week()} in the week's sets; the calendar {(CalendarLines(p) == calendar ? "as it was" : "MOVED")}",
                finds == 4 && p.Dp == dp && p.Tokens == tokens && p.Exp == exp && copies == p.Collection.All.Count() && p.DpEarned.Values.Sum() == 0 && Week() == 0 && CalendarLines(p) == calendar && calendar.Length > 0
                && p.Career.Total("duels") == 0);
        }

        // The lessons: twice each from nothing; once more each where an old save has them seen and none counted.
        var lessons = ChainLessons.All;
        List<bool> Pass(Profile p, IEnumerable<ChainLesson> order) => order.Select(l =>
        {
            bool before = p.Seen.Contains(l.SeenKey);
            p.Seen.Add(l.SeenKey);
            return Secrets.PassLesson(p, l.Id, before);
        }).ToList();
        string Said(IEnumerable<bool> passes) => string.Join(" ", passes.Select(x => x ? "yes" : "no"));
        {
            var p = CareerTest.Fresh();
            var got = Pass(p, lessons.Concat(lessons));
            var third = Pass(p, lessons.Take(1));
            Check($"a new save, the {lessons.Count} lessons twice: {Said(got)} (want yes at the 6th alone), then {Said(third)}; totals {string.Join(", ", lessons.Select(l => p.Career.Total(CareerStats.LessonPrefix + l.Id)))}",
                lessons.Count == 3 && got.SequenceEqual(new[] { false, false, false, false, false, true }) && third[0] && lessons.Select(l => p.Career.Total(CareerStats.LessonPrefix + l.Id)).SequenceEqual(new[] { 3, 2, 2 })
                && data.Raise(p, "lessonagain", null).Finds.Count == 1);
            var one = CareerTest.Fresh();
            var six = Pass(one, Enumerable.Repeat(lessons[0], 6));
            Check($"one lesson six times: {Said(six)} (want no)", !six.Any(x => x));
        }
        {
            var old = CareerTest.Fresh();
            foreach (var l in lessons) old.Seen.Add(l.SeenKey);
            var got = Pass(old, lessons);
            int first = old.Career.Total(CareerStats.LessonPrefix + lessons[0].Id);
            Pass(old, lessons.Take(1));
            int then = old.Career.Total(CareerStats.LessonPrefix + lessons[0].Id);
            Check($"an old save, each once more: {Said(got)} (want yes at the 3rd); the old pass is counted once ({first}, then {then}; want 2, 3)", got.SequenceEqual(new[] { false, false, true }) && first == 2 && then == 3);
            var part = CareerTest.Fresh();
            part.Seen.Add(lessons[0].SeenKey);
            var mixed = Pass(part, lessons.Concat(lessons.Skip(1)));
            Check($"an old save with one lesson seen: {Said(mixed)} (want yes at the 5th, one more of it and two of the others)", mixed.SequenceEqual(new[] { false, false, false, false, true }));
            int totals = part.Career.Totals.Count;
            Check("a lesson that isn't one of the three counts nothing", !Secrets.PassLesson(part, "first-duel", true) && part.Career.Totals.Count == totals);
        }

        // The Pick before the first duel: the driver's calendar counts one, and Monday is over for it.
        {
            var run = env.Camp.Drive(env.Camp.Save(0), data: data);
            run.Duel(Won("ryo"), Plain(env.Cards));
            int duels = run.C.DuelsToday, weekday = run.C.Weekday;
            bool late = data.Raise(run.P, "pickbought", run.C).Finds.Count > 0;
            var fresh = env.Camp.Drive(env.Camp.Save(0), data: data);
            bool early = data.Raise(fresh.P, "pickbought", fresh.C).Finds.Count > 0;
            Check($"the Pick bought on {GameCalendar.DayName(weekday)} after {duels} duel: {(late ? "found" : "not found")}; before it: {(early ? "found" : "not found")}", duels == 1 && weekday == 0 && !late && early);
        }
    }

    /// <summary>A calendar that isn't running, on a day that isn't a new save's Monday.</summary>
    private sealed class StoppedCalendar : IGameCalendar
    {
        public bool Running => false;
        public int Day => 9;
        public int Week => 1;
        public int Weekday => 2;
        public int DuelsToday => 0;
        public int DuelsThisWeek => 0;
        public string? DailyOffer => null;
        public bool WeekliesOpen => false;
        public int DailyMin => 0;
        public int WeeklyMin => 0;
        public int WeekCap => 0;
        public event Action<int, int>? DayStarted { add { } remove { } }
    }

    // ---------------- 16. week ----------------

    private static void Step16Week(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 16. The day of the week and the reports, through a real calendar (R3 spec 3.2):");
        // The day's last duel, with no override: Count, AfterDuel, then the turn. It still has the day it was played on.
        foreach (var (id, day) in DaySecrets.Where(d => !IsEvent(d.id)))
        {
            (bool found, int before, int after) Last(int weekday)
            {
                var run = env.Camp.Drive(env.Camp.Save(weekday), data: env.Data);
                while (run.C.TimeLeft > 1) run.Duel(Won("kit"), Plain(env.Cards));
                int before = run.C.Weekday;
                var (s, c) = env.How(id).Make!(run.P);
                bool found = run.Duel(c, s).Finds.Any(e => e.Def.Id == id);
                return (found, before, run.C.Weekday);
            }
            var own = Last(day);
            var eve = Last((day + 6) % 7);
            // The broken rule: the next day's weekday, so the eve's last duel counts and the day's own doesn't.
            bool want = !Br("week");
            Check($"{id}: {GameCalendar.DayName(own.before)}'s last duel (it is {GameCalendar.DayName(own.after)} after) {(own.found ? "finds" : "doesn't find")} it, {GameCalendar.DayName(eve.before)}'s {(eve.found ? "does" : "doesn't")} (want {(want ? "finds, doesn't" : "doesn't, does")})",
                own.before == day && own.after == (day + 1) % 7 && eve.after == day && own.found == want && eve.found == !want);
        }

        // The reports: today's kept, other days' dropped by the next one opened.
        {
            var run = env.Camp.Drive(env.Camp.Save(3), data: env.Data);
            var p = run.P;
            string Totals() => string.Join(" ", p.Career.Totals.Where(t => t.Key.StartsWith(CareerStats.ScoutedPrefix, StringComparison.Ordinal)).OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Key} {t.Value}"));
            Secrets.NoteScouted(p, "vera", null);
            Secrets.NoteScouted(p, "vera", NullCalendar.Instance);
            string none = Totals();
            Secrets.NoteScouted(p, "vera", run.C);
            Secrets.NoteScouted(p, "kit", run.C);
            Secrets.NoteScouted(p, "kit", run.C);
            string today = Totals();
            bool both = Secrets.ScoutedToday(p, "vera", run.C) && Secrets.ScoutedToday(p, "kit", run.C) && !Secrets.ScoutedToday(p, "hollis", run.C) && !Secrets.ScoutedToday(p, "vera", null) && !Secrets.ScoutedToday(p, "vera", NullCalendar.Instance);
            while (run.C.Day == 0) run.Duel(Won("ryo"), Plain(env.Cards));
            bool stale = Secrets.ScoutedToday(p, "vera", run.C) || Secrets.ScoutedToday(p, "kit", run.C);
            Secrets.NoteScouted(p, "hollis", run.C);
            string next = Totals();
            Check($"reports opened with no calendar: [{none}]; on day 1: [{today}]; next day none counts ({!stale}), and one more opened leaves [{next}]",
                none == "" && today == "scouted-kit 1 scouted-vera 1" && both && !stale && next == "scouted-hollis 2" && Secrets.ScoutedToday(p, "hollis", run.C));

            foreach (var l in ChainLessons.All.Take(2)) Secrets.PassLesson(p, l.Id, false);
            var text = env.Save(p);
            var back = env.Load(text);
            var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("career " + CareerStats.LessonPrefix, StringComparison.Ordinal) || l.StartsWith("career " + CareerStats.ScoutedPrefix, StringComparison.Ordinal)).ToList();
            Check($"both totals in the save: {string.Join(", ", lines)}; loaded and written the same",
                lines.OrderBy(l => l, StringComparer.Ordinal).SequenceEqual(ChainLessons.All.Take(2).Select(l => $"career lesson-{l.Id} 1").Append("career scouted-hollis 2").OrderBy(l => l, StringComparer.Ordinal))
                && env.Save(back) == text && Secrets.ScoutedToday(back, "hollis", env.Camp.Cal(back)) && !CareerStats.Keys.Any(k => k.StartsWith(CareerStats.LessonPrefix) || k.StartsWith(CareerStats.ScoutedPrefix)));
        }
    }

    // ---------------- 17. bryony ----------------

    private static void Step17Bryony(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 17. Bryony (R3 spec 3.2, 3.3):");
        var circuits = env.Camp.Circuits;
        var guests = env.Camp.Guests;
        var guest = guests.All.FirstOrDefault(g => g.Character.Id == "bryony");
        Check($"guests.txt has Bryony: {guest?.Deck}, {guest?.Unlock}, hidden {guest?.Hidden}, rematch rate {guest?.RateRematch}, prize {guest?.Prize}, tag {guest?.HasTag}",
            guest != null && guest.Decks.SequenceEqual(new[] { "dinosaurs-rage" }) && guest.Unlock == "secret:early-delivery" && guest.Hidden && guest.RateRematch && guest.Prize == 0 && !guest.HasTag
            && guests.All.Count(g => g.Hidden || g.RateRematch) == 1);
        if (guest == null) return;
        // A save a few circuits on, where a first win would pay more than a rematch.
        Profile Save()
        {
            var p = env.Camp.Save(0);
            for (int c = 0; c < 3; c++) Clear(p, circuits, c);
            return p;
        }
        {
            var p = Save();
            bool There() => guests.Listed(circuits, p).Contains(guest);
            int shown = guests.Listed(circuits, p).Count;
            bool before = There() || GuestList.IsUnlocked(guest, circuits, p);
            // Everything else done: still not there, and nothing says what opens her.
            for (int c = 0; c < circuits.All.Count; c++) Clear(p, circuits, c);
            foreach (var l in ChainLessons.All) p.Seen.Add(l.SeenKey);
            foreach (var t in Table) if (t.id != "early-delivery") MarkFound(p, t.id);
            bool cleared = There() || GuestList.IsUnlocked(guest, circuits, p);
            string text = GuestList.UnlockText(guest, p);
            p = Save();
            env.Meet(p, "early-delivery");
            Check($"a new save shows {shown} guests, Bryony {(before ? "among them" : "not")}; every circuit, lesson and other secret done, {(cleared ? "there" : "still not")} (\"{text}\"); after Early Delivery listed {There()}, unlocked {GuestList.IsUnlocked(guest, circuits, p)}",
                !before && !cleared && text == "" && shown == guests.All.Count - 1 && There() && GuestList.IsUnlocked(guest, circuits, p) && guests.Listed(circuits, p).Count == guests.All.Count);
        }
        {
            var p = Save();
            var says = Enumerable.Range(0, 7).Select(d => env.On(p, d).StartBlocked("guest:bryony")).ToList();
            var off = new GameCalendar(CalendarSchedule.Empty, p, () => true, _ => false);
            var other = Enumerable.Range(0, 7).Select(d => env.On(p, d).StartBlocked("guest:kit")).ToList();
            Check($"her Mondays: {string.Join(", ", says.Select((s, d) => $"{GameCalendar.ShortName(d)} {(s == null ? "open" : $"\"{s}\"")}"))}; with no calendar {off.StartBlocked("guest:bryony") ?? "open"}; other guests open every day",
                says[0] == null && says.Skip(1).All(s => !string.IsNullOrEmpty(s) && s!.StartsWith("Mondays")) && says[6]!.Contains("tomorrow") && off.StartBlocked("guest:bryony") == null && other.All(s => s == null));
            var targets = env.Camp.Schedule.Events.Where(e => e.Target.StartsWith("guest:", StringComparison.Ordinal)).Select(e => e.Target.Substring(6)).ToList();
            Check($"calendar.txt's guest targets: {string.Join(", ", targets)}, each a guest; the schedule has {env.Camp.Schedule.Problems.Count} problems", targets.SequenceEqual(new[] { "bryony" }) && targets.All(t => guests.All.Any(g => g.Character.Id == t)) && env.Camp.Schedule.Problems.Count == 0);
        }

        // Ten wins, the first among them: the rematch rate. The broken rule: the first at the circuit's.
        {
            var p = Save();
            env.Meet(p, "early-delivery");
            int circuit = circuits.Current(p), full = circuits.DuelDp(circuit, false);
            var pay = new List<int>();
            bool repeat = true, first = false;
            int dp = p.Dp;
            for (int i = 0; i < 10; i++)
            {
                if (GuestList.PrizeDue(guest, p)) first = true;
                var r = GuestList.Record(p, circuits, guest, false, 0);
                pay.Add(r.Dp);
                repeat &= r.Repeat && !r.Summary.Contains("prize");
                first |= r.FirstWin;
                dp += r.Dp;   // her level-ups pay tokens alone
            }
            var want = Enumerable.Repeat(Circuits.RepeatWinDp, 10).ToList();
            if (Br("bryony")) want[0] = full;
            Check($"ten wins pay {string.Join(" ", pay)} (want {string.Join(" ", want)}; the circuit's rate is {full}); all rematches {repeat}, a prize or first win {first}; the save has {p.Dp - dp} DP more", pay.SequenceEqual(want) && repeat && !first && full > Circuits.RepeatWinDp && p.Dp == dp && Circuits.RepeatWinDp == 150);
            int loss = GuestList.Record(p, circuits, guest, false, 1).Dp, quit = GuestList.Record(p, circuits, guest, false, 1, conceded: true).Dp, lent = GuestList.Record(p, circuits, guest, false, 0, loaner: true).Dp;
            var q = Save();
            int loss0 = GuestList.Record(q, circuits, guest, false, 1).Dp, quit0 = GuestList.Record(q, circuits, guest, false, 1, conceded: true).Dp, lent0 = GuestList.Record(q, circuits, guest, false, 0, loaner: true).Dp;
            Check($"a loss {loss}, a concession {quit}, a loaner's win {lent}; the same before any win: {loss0}, {quit0}, {lent0} (want 50, 0, 75 twice)", (loss, quit, lent) == (50, 0, 75) && (loss0, quit0, lent0) == (50, 0, 75));
            // One loss short of a level: her level-ups pay Card Tokens, never DP, also before she is ever beaten; an ordinary guest's first pays DP.
            (int dp, int tokens, int ups) Level(Guest against)
            {
                var s = Save();
                s.Exp = Enumerable.Range(1, 2_000_000).First(x => Leveling.LevelFor(x + 1) >= 6);
                int dp0 = s.Dp, tokens0 = s.Tokens;
                var got = GuestList.Record(s, circuits, against, false, 1);
                return (s.Dp - dp0 - got.Dp, s.Tokens - tokens0, got.LevelUps.Count);
            }
            var hers = Level(guest);
            var ines = Level(guests.All[0]);
            Check($"a level gained by a loss to her, never beaten: {hers.ups} level, {hers.dp} DP and {hers.tokens} tokens; to {guests.All[0].Character.Name}, {ines.dp} DP and {ines.tokens} tokens", hers.ups == 1 && ines.ups == 1 && hers.dp == 0 && hers.tokens > 0 && ines.dp > 0);
            p.NewGamePlus(circuits);
            var plus = GuestList.Record(p, circuits, guest, false, 0);
            Check($"New Game+: she is still there {guests.Listed(circuits, p).Contains(guest)}, and a win pays {plus.Dp} (want 150)", guests.Listed(circuits, p).Contains(guest) && plus.Dp == 150 && plus.Repeat && !plus.FirstWin);
        }

        // The first win, as the app records it on a Monday: Signed For, and one keepsake.
        {
            const uint Sabersaurus = 37265642;
            var run = env.Camp.Drive(Save(), data: env.Data);
            env.Meet(run.P, "early-delivery");
            List<string> Win()
            {
                var reward = GuestList.Record(run.P, circuits, guest, false, 0);
                return run.Duel(CareerTest.Ctx(mode: CareerMode.Guest, opponent: "bryony", reward: reward), Plain(env.Cards), "guest:bryony").Finds.Select(e => e.Def.Id).ToList();
            }
            int day = run.C.Weekday, left = run.C.TimeLeft;
            var first = Win();
            int spent = left - run.C.TimeLeft;
            var second = Win();
            var copies = run.P.Collection.All.Where(c => c.Code == Sabersaurus).ToList();
            Check($"her first win, on a {GameCalendar.DayName(day)}, finds [{string.Join(", ", first)}] and costs {spent}; the second finds {second.Count}; {copies.Count} {env.Cards.Get(Sabersaurus)?.Name}: {string.Join(", ", copies.Select(c => $"{c.Rarity} \"{c.Keepsake}\" paid {c.Paid}"))}",
                first.SequenceEqual(new[] { "signed-for" }) && second.Count == 0 && spent == 1 && copies.Count == 1 && copies[0].Rarity == Rarity.Common && copies[0].Keepsake == Keepsakes.SecretPrefix + "signed-for" && copies[0].Paid == 0
                && Keepsakes.IsSecret(copies[0]) && env.Cards.Get(Sabersaurus)?.Name == "Sabersaurus");
        }
    }

    // ---------------- 18. names ----------------

    /// <summary>JAK-230: a character or a card the data names that isn't there, and a range no number is in.</summary>
    private static void Step18Names(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 18. The names and numbers the data gives (JAK-230, R3 spec 3.2):");
        var people = env.Camp.Roster.Select(r => r.Id).ToHashSet();
        IReadOnlyList<string> Names(Accomplishments data) => data.CheckNames(people.Contains, c => env.Cards.Get(c) != null);
        bool broken = Br("names");   // the broken rule: a fault is no problem, and a sound entry is one
        string Entry(string need, string pays = "title:t") => $"acc: x | duel | X\ntext: t\nneed: won{need}\npays: {pays}\nhidden: note | place\nfind: few\ntitle: t | T\n";
        foreach (var (what, text, atLoad, faults) in new[]
                 {
                     ("finisher:sig:nobody", Entry(" finisher:sig:nobody"), 0, 1),
                     ("finisher:sig:kit, who has no signature card", Entry(" finisher:sig:kit"), 0, 1),
                     ("finisher:sig:vera, who has one", Entry(" finisher:sig:vera"), 0, 0),
                     ("vs:alley-regular, who has no profile", Entry(" vs:alley-regular"), 0, 0),
                     ("partner:alley-regular, who is never one", Entry(" partner:alley-regular"), 0, 1),
                     ("keepsake:99999999:common", Entry("", "keepsake:99999999:common"), 0, 1),
                     ("endlp>=5 endlp<=1", Entry(" endlp>=5 endlp<=1"), 1, 1),
                     ("vs:vera,nobody", Entry(" vs:vera,nobody"), 0, 1),
                     ("partner:nobody", Entry(" partner:nobody"), 0, 1),
                     ("finisher:code:99999999", Entry(" finisher:code:99999999"), 0, 1),
                     ("usedorplayed:code:99999999>=1", Entry(" usedorplayed:code:99999999>=1"), 0, 1),
                     ("card:99999999", Entry(" own card:99999999"), 0, 1),
                 })
        {
            var data = env.Parse(text);
            int parsed = data.Problems.Count;
            var added = Names(data);
            var again = Names(data);
            int want = broken ? 1 - faults : faults;
            Check($"{what}: {parsed} problem at the load, {added.Count} more from the names, {data.Problems.Count} in all (want {want}), a second call {again.Count} more{Short(data.Problems.ToList(), 2)}",
                data.Problems.Count == want && parsed == atLoad && added.Count == faults - atLoad && added.All(data.Problems.Contains) && again.Count == 0);
        }
        {
            // A fresh parse, so no other step's call is in its problems.
            var data = env.Parse(env.Text);
            var added = Names(data);
            var again = Names(data);
            Check($"the shipped file: {data.Problems.Count} problems, {added.Count} from the names, {again.Count} from a second call{Short(data.Problems.ToList())}", data.Problems.Count == 0 && added.Count == 0 && again.Count == 0);
            var blind = env.Parse(Entry(" finisher:code:99999999", "keepsake:99999999:common"));
            Check("with no card data to ask, no card is a problem", blind.CheckNames(people.Contains, _ => true).Count == 0 && blind.Problems.Count == 0);
        }
        // A renumbered card is looked up by its new number.
        var table = CardRenumbers.Current;
        try
        {
            CardRenumbers.Use(CardRenumbers.Parse($"99999999 {MysticalElf}\n"));
            var data = env.Parse(Entry(" finisher:code:99999999", "keepsake:99999999:common"));
            Check($"99999999 renumbered to {MysticalElf}: {Names(data).Count} problems (want 0)", data.Problems.Count == 0);
        }
        finally { CardRenumbers.Use(table); }
    }

    // ---------------- R4: what the four steps on the cup and the pack share ----------------

    internal const string OldTimersCup = "Old Timers' Night";
    private const string CupHidden = "hidden: secret:old-timers\n";

    internal static string CircuitsText(string root) => File.ReadAllText(Path.Combine(root, "campaign", "circuits.txt")).Replace("\r", "");

    /// <summary>circuits.txt without the hidden cup: it is the file's last block.</summary>
    internal static string WithoutCup(string text)
    {
        int at = text.IndexOf($"\ntagcup: {OldTimersCup}\n", StringComparison.Ordinal);
        if (at < 0 || text.IndexOf("\ntagcup:", at + 1, StringComparison.Ordinal) >= 0) throw new InvalidOperationException($"{OldTimersCup} isn't circuits.txt's last Tag Cup");
        return text.Substring(0, at + 1);
    }

    /// <summary>circuits.txt with the cup an ordinary one (another <paramref name="line"/> in place of its hidden: line, or none).</summary>
    internal static string CupLine(string text, string line = "")
    {
        if (text.Split(CupHidden).Length != 2) throw new InvalidOperationException($"circuits.txt has no single \"{CupHidden.TrimEnd()}\"");
        return text.Replace(CupHidden, line);
    }

    private static int CupOf(Circuits circuits) => circuits.TagCups.ToList().FindIndex(t => t.Name == OldTimersCup);

    private static int GoldenAge(Circuits circuits) => circuits.All.ToList().FindIndex(c => c.Name == "Golden Age Championship");

    // ---------------- 19. bigweek ----------------

    private static void Step19BigWeek(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 19. All Week Long, through a real calendar (R4 spec 2.1, 3.4):");
        // One letter a day from the save's first: W a win, T a tag win, L a loss, B a loss then a win, O a win with the calendar off.
        // The days (0 the first) whose duel found it. The broken rule: the days won are never dropped when the week turns.
        (List<int> found, CalendarTest.Challenges run) Days(int start, string plan, bool reload = false)
        {
            var run = env.Camp.Drive(env.Camp.Save(start), data: env.Data);
            var found = new List<int>();
            var kept = new SortedSet<string>(StringComparer.Ordinal);
            CareerResult Play(bool won, bool tag, bool off)
            {
                var s = Plain(env.Cards, tag);
                var c = Won("ryo", tag: tag, partner: tag ? "kit" : "");
                s.Tally.Winner = c.Winner = won ? 0 : 1;
                if (!off) return run.Duel(c, s);
                run.C.Count(DuelEnd.Natural, null);   // the day still has its duel, so it can be closed
                return run.Data.AfterDuel(run.P, s, c, NullCalendar.Instance);
            }
            for (int i = 0; i < plan.Length; i++)
            {
                if (run.C.Day != i || run.C.Weekday != (start + i) % 7) throw new InvalidOperationException($"day {run.C.Day}, a {GameCalendar.DayName(run.C.Weekday)}, where day {i} was wanted");
                if (reload) run.Reload();
                if (Br("bigweek") && kept.Count > 0)
                {
                    if (!run.P.Career.WeekSets.TryGetValue(CareerStats.WinDays, out var days)) run.P.Career.WeekSets[CareerStats.WinDays] = days = new SortedSet<string>(StringComparer.Ordinal);
                    days.UnionWith(kept);
                    run.P.Career.ChallengeWeek = run.C.Week;
                }
                if (plan[i] == 'B') Play(false, false, false);
                if (Play(plan[i] != 'L', plan[i] == 'T', plan[i] == 'O').Finds.Any(e => e.Def.Id == "all-week")) found.Add(i);
                if (run.P.Career.WeekSets.TryGetValue(CareerStats.WinDays, out var now)) kept.UnionWith(now);
                run.C.CloseUp();
            }
            return (found, run);
        }
        foreach (var (what, start, plan, reload, want) in new (string, int, string, bool, int[])[]
                 {
                     ("a win on each day, Monday to Sunday", 0, "WWWWWWW", false, new[] { 6 }),
                     ("the same, saved and loaded before every duel", 0, "WWWWWWW", true, new[] { 6 }),
                     ("seven tag wins", 0, "TTTTTTT", false, new[] { 6 }),
                     ("tag wins and others mixed, a loss before Thursday's win", 0, "WTWBTWT", false, new[] { 6 }),
                     ("Thursday lost", 0, "WWWLWWW", false, Array.Empty<int>()),
                     ("Sunday lost", 0, "WWWWWWL", false, Array.Empty<int>()),
                     ("Thursday won with the calendar off", 0, "WWWOWWW", false, Array.Empty<int>()),
                     ("Sunday won with the calendar off", 0, "WWWWWWO", false, Array.Empty<int>()),
                     ("seven in a row over two weeks, from a Wednesday", 2, "WWWWWWW", false, Array.Empty<int>()),
                     ("a new save's Wednesday, then the first whole week", 2, "WWWWWWWWWWWW", false, new[] { 11 }),
                     ("two whole weeks: found in the first alone", 0, "WWWWWWWWWWWWWW", false, new[] { 6 }),
                 })
        {
            var (found, _) = Days(start, plan, reload);
            string Said(IReadOnlyCollection<int> days) => days.Count == 0 ? "never" : string.Join(" and ", days.Select(d => $"day {d + 1}"));
            Check($"{what} ({plan}): found {Said(found)} (want {Said(want)})", found.SequenceEqual(want));
        }
        {
            var run = env.Camp.Drive(env.Camp.Save(0), data: env.Data);
            foreach (char d in "WLT")
            {
                var s = Plain(env.Cards, d == 'T');
                var c = Won("ryo", tag: d == 'T', partner: d == 'T' ? "kit" : "");
                s.Tally.Winner = c.Winner = d == 'L' ? 1 : 0;
                run.Duel(c, s);
                run.C.CloseUp();
            }
            var career = run.P.Career;
            var now = career.WonDays(0);
            var back = env.Reload(run.P).Career.WonDays(0);
            Check($"Monday won, Tuesday lost, Wednesday won with a partner: WonDays [{string.Join(", ", now)}], after a load [{string.Join(", ", back)}] (want 0, 2); of the week after [{string.Join(", ", career.WonDays(1))}], of none [{string.Join(", ", career.WonDays(-1))}]",
                now.SequenceEqual(new[] { 0, 2 }) && back.SequenceEqual(new[] { 0, 2 }) && career.WonDays(1).Count == 0 && career.WonDays(-1).Count == 0);
            // Last week's days, still on the save on a new Monday morning.
            var p = env.Camp.Save(0);
            WonOn(p, 6, 0, 3);
            p.Calendar.Day = 7;
            Check($"last week's days still on the save: this week's WonDays [{string.Join(", ", p.Career.WonDays(1))}] (want none), last week's [{string.Join(", ", p.Career.WonDays(0))}] (want 0, 3, 6); a new save's [{string.Join(", ", new CareerStats().WonDays(0))}]",
                p.Career.WonDays(1).Count == 0 && p.Career.WonDays(0).SequenceEqual(new[] { 0, 3, 6 }) && new CareerStats().WonDays(0).Count == 0);
        }
    }

    // ---------------- 20. tpack ----------------

    private static void Step20Tpack(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 20. Fresh Off the Counter: a card of a pack bought today (R4 spec 2.2, 3.4):");
        // The broken rule: any Weekend Cup win, the bought pack not asked for.
        const string need = "need: won mode:weekend tpack\n";
        string text = env.Text.Replace("\r", "");
        Check("counter-fresh alone asks for tpack", text.Split(need).Length == 2 && env.Data.All.Count(d => d.Need.Contains("tpack")) == 1);
        var data = Br("tpack") ? env.Parse(text.Replace(need, "need: won mode:weekend\n")) : env.Data;
        var camp = env.Camp;
        var circuits = camp.Circuits;
        var printings = camp.Printings;
        var texts = CardTexts.Load(Path.Combine(env.Root, "campaign", CardTexts.File), env.Cards);
        var shelf = new TournamentShelf(printings, CalendarTest.GameCards(env.Root), camp.Schedule.TournamentPrice);
        var product = camp.Schedule.ProductToday(5)!;
        PackSet Set(string code) => shelf.Sets.Single(s => s.Info.Code == code);
        PackSet tu06 = Set("TU06"), op12 = Set("OP12");
        Profile Attach(Profile p) { p.Collection.Printings = printings; p.Collection.Texts = texts; return p; }
        // A Saturday morning with DP to spend.
        (Profile p, GameCalendar c) Saturday(int dp = 20_000)
        {
            var p = Attach(camp.Save(0));
            p.Calendar.Day = 5;
            if (dp > 0) p.Earn(Ledger.Debug, dp);
            return (p, camp.Cal(p));
        }
        CardCopy Pull(Profile p, PackSet set, uint code)
        {
            var rarity = set.Pool.First(x => x.Value.Contains(code)).Key;
            var (setCode, printed) = Profile.PackPrint(set, new Pull(code, rarity), printings);
            return p.Collection.AddPulled(code, rarity, CopySource.Pack, 0, setCode, printed).Copy!;
        }
        bool Extra(uint code) => (env.Cards.Get(code)!.Type & 0x4802040) != 0;
        uint Pick(PackSet set, PackSet not, bool extra = false) => set.Pool.Values.SelectMany(x => x).Where(x => Extra(x) == extra && !not.Pool.Values.Any(v => v.Contains(x))).Min();
        uint card = Pick(tu06, op12), other = Pick(op12, tu06), fusion = Pick(tu06, op12, extra: true);
        bool Found(Profile p, GameCalendar? c, uint[] main, uint[]? extra = null, Action<DuelStats, CareerContext>? change = null)
        {
            var s = Plain(env.Cards);
            var x = Won("ryo");
            x.Mode = CareerMode.Weekend;
            x.MainDeck = Old(40 - main.Length, main);
            x.ExtraDeck = extra ?? Array.Empty<uint>();
            change?.Invoke(s, x);
            return data.AfterDuel(p, s, x, c).Finds.Any(e => e.Def.Id == "counter-fresh");
        }
        int Marks(Profile p) => p.Calendar.Bought.Where(b => b.Key.StartsWith("tpack:", StringComparison.Ordinal)).Sum(b => b.Value.Count);
        void Row(string what, bool want, bool got) => Check($"{what}: {(got ? "found" : "not found")} (want {(want ? "found" : "not found")})", got == want);
        // The whole act but one thing: a pack of TU06 bought at the counter, its card pulled and in the main deck.
        (Profile p, GameCalendar c) Bought(bool pull = true)
        {
            var (p, c) = Saturday();
            if (!shelf.Buy(p, c, product, tu06)) throw new InvalidOperationException("the counter sold no pack");
            if (pull) Pull(p, tu06, card);
            return (p, c);
        }

        // Found.
        { var (p, c) = Bought(); Row("a pack bought, its card in the main deck", true, Found(p, c, new[] { card })); }
        { var (p, c) = Bought(pull: false); Pull(p, tu06, fusion); Row($"its card ({env.Cards.Get(fusion)!.Name}) in the Extra Deck alone", true, Found(p, c, Array.Empty<uint>(), new[] { fusion })); }
        { var (p, c) = Bought(pull: false); GivePrinted(p, BlueEyesAlt, "TU06"); Row("the copy another art of the card in the deck", true, Found(p, c, new[] { BlueEyes })); }
        { var (p, _) = Bought(); var q = Attach(env.Reload(p)); Row("after a save and a load", true, Found(q, camp.Cal(q), new[] { card })); }
        {
            var (p, c) = Saturday();
            OpenShop(p, env.Facts, circuits, 2011);
            var before = shelf.For(circuits.ShopYear(p))!;
            shelf.Buy(p, c, product, before);
            uint of = Pick(before, before == op12 ? tu06 : op12);
            Pull(p, before, of);
            OpenShop(p, env.Facts, circuits, circuits.ShopYear(p) + 4);
            var after = shelf.For(circuits.ShopYear(p))!;
            Check($"the shop's year moved the counter's set from {before.Info.Code} to {after.Info.Code} after the purchase", before.Info.Code != after.Info.Code);
            Row("a card of the pack that was bought", true, Found(p, c, new[] { of }));
        }
        foreach (bool first in new[] { true, false })
        {
            var (p, c) = Saturday();
            shelf.Buy(p, c, product, tu06);
            shelf.Buy(p, c, product, op12);
            Pull(p, first ? tu06 : op12, first ? card : other);
            Row($"packs of two sets bought, a card of the {(first ? "first" : "second")} in the deck", true, Found(p, c, new[] { first ? card : other }));
        }

        // Not found: one thing missing each time.
        { var (p, c) = Saturday(); Pull(p, tu06, card); Row("no pack bought today, the copy owned and in the deck", false, Found(p, c, new[] { card })); }
        { var (p, c) = Bought(pull: false); Row("a pack bought, the card in the deck, no copy of it", false, Found(p, c, new[] { card })); }
        { var (p, c) = Bought(pull: false); GivePrinted(p, card, "TU08"); Row("the only copy from another set", false, Found(p, c, new[] { card })); }
        { var (p, c) = Bought(pull: false); p.Collection.Add(card, Rarity.Common); Row("the only copy with no printing known", false, Found(p, c, new[] { card })); }
        { var (p, c) = Bought(pull: false); Pull(p, op12, other); Row("a copy of a set not bought, a pack of a set you own nothing of", false, Found(p, c, new[] { other })); }
        { var (p, c) = Bought(); GivePrinted(p, other, "OP12"); Row("a card of the pack pulled but not played, the card played from another set", false, Found(p, c, new[] { other })); }
        // DuelContext has no side deck: a card there alone reaches the check as this.
        { var (p, c) = Bought(); Row("the card in neither the main nor the Extra Deck (the side deck isn't passed)", false, Found(p, c, Array.Empty<uint>(), new[] { fusion })); }
        { var (p, c) = Bought(); Row("a loaned deck", false, Found(p, c, new[] { card }, change: (s, x) => x.Loaner = true)); }
        { var (p, c) = Bought(); Row("a loss", false, Found(p, c, new[] { card }, change: (s, x) => s.Tally.Winner = x.Winner = 1)); }
        {
            var got = Enum.GetValues<CareerMode>().Where(m => m != CareerMode.Weekend && Bought() is var (p, c) && Found(p, c, new[] { card }, change: (s, x) => x.Mode = m)).ToList();
            Check($"the same win in each of the {Enum.GetValues<CareerMode>().Length - 1} other modes, the Locals among them: found in [{string.Join(", ", got)}] (want none)", got.Count == 0);
        }
        { var (p, c) = Bought(); foreach (var b in p.Calendar.Bought.Values) b.Day--; Row("yesterday's purchase still on the save", false, Found(p, c, new[] { card })); }
        {
            // The same set bought yesterday, its mark not cleared, and again today.
            var (p, c) = Bought();
            foreach (var b in p.Calendar.Bought.Values) b.Day--;
            bool sold = shelf.Buy(p, c, product, tu06);
            Check($"yesterday's mark of the set still there, then bought today ({sold}): {Marks(p)} marked, {shelf.Left(c, product)} left (want 1, 4)", sold && Marks(p) == 1 && shelf.Left(c, product) == 4);
            Row("with today's pack", true, Found(p, c, new[] { card }));
        }
        {
            // Saturday's last duel turns the day.
            var (p, c) = Bought();
            int marks = Marks(p);
            while (c.Weekday == 5) { c.Count(DuelEnd.Natural, null); c.TurnIfDue(); }
            Check($"the day turned: {marks} mark, then {Marks(p)} (want 1, 0), none of it in the save", marks == 1 && Marks(p) == 0 && !env.Save(p).Contains("tpack:"));
            Row("the next day", false, Found(p, c, new[] { card }));
        }
        {
            // The real cup: bought before the entry, three rounds, and Sunday's cut.
            var w = new WeekendTest.Env(env.Root) { Scratch = env.Scratch };
            var rig = new WeekendTest.Rig(w, w.Save());
            Attach(rig.P);
            bool bought = shelf.Buy(rig.P, rig.Cal, product, tu06);
            Pull(rig.P, tu06, card);
            if (rig.Enter("intermediate") == null) throw new InvalidOperationException("the Weekend Cup couldn't be entered");
            var round = Attach(env.Reload(rig.P));
            bool saturday = Found(round, camp.Cal(round), new[] { card });
            for (int i = 0; i < 3; i++) if (rig.Duel(0) == null) throw new InvalidOperationException($"no Swiss round {i + 1}");
            rig.CloseUp();
            bool sunday = Found(rig.P, rig.Cal, new[] { card });
            Check($"the Weekend Cup entered with it (bought {bought}): a round on Saturday {(saturday ? "finds" : "doesn't find")} it, the cut on {GameCalendar.DayName(rig.Cal.Weekday)} {(sunday ? "does" : "doesn't")} (want finds, doesn't)",
                bought && saturday && !sunday && rig.Cal.Weekday == 6 && rig.Duel(0) != null);
        }

        // The counter's own count, the marks beside it, and the save.
        {
            var (p, c) = Saturday();
            var rows = new List<string>();
            bool ok = true;
            for (int i = 1; i <= product.Limit + 1; i++)
            {
                int dp = p.Dp;
                bool sold = shelf.Buy(p, c, product, tu06);
                int n = Math.Min(i, product.Limit), counted = p.Calendar.Bought["product:" + product.Id].Count, left = shelf.Left(c, product);
                ok &= sold == (i <= product.Limit) && left == product.Limit - n && counted == n && Marks(p) == n && dp - p.Dp == (sold ? tu06.Price : 0);
                rows.Add($"{left} left, {counted} counted, {Marks(p)} marked");
            }
            Check($"six packs asked for, one after the other: {string.Join("; ", rows)} (want 4 3 2 1 0 left, the sixth refused and unmarked)", ok && product.Limit == 5);
            (p, c) = Saturday();
            shelf.Buy(p, c, product, tu06);
            shelf.Buy(p, c, product, op12);
            Check($"one of each of two sets: {shelf.Left(c, product)} left (want 3), {string.Join(", ", p.Calendar.Bought.OrderBy(b => b.Key, StringComparer.Ordinal).Select(b => $"{b.Key} {b.Value.Count}"))}",
                shelf.Left(c, product) == 3 && Marks(p) == 2 && p.Calendar.Bought["tpack:TU06"].Count == 1 && p.Calendar.Bought["tpack:OP12"].Count == 1 && p.Calendar.Bought.Count == 3);
            var saved = env.Save(p);
            var lines = saved.Split('\n').Where(l => l.StartsWith("calendarbought", StringComparison.Ordinal)).ToList();
            var q = env.Load(saved);
            var stale = env.Load(saved.Replace("calendarbought 5 1 tpack:", "calendarbought 4 1 tpack:"));
            Check($"the save's lines: {string.Join(" / ", lines)}; loaded and written the same; {shelf.Left(camp.Cal(q), product)} left after a load; the two dated yesterday load as {Marks(stale)}",
                lines.Contains("calendarbought 5 1 tpack:TU06") && lines.Contains("calendarbought 5 1 tpack:OP12") && lines.Contains("calendarbought 5 2 product:tournament-pack") && lines.Count == 3
                && env.Save(q) == saved && Marks(q) == 2 && shelf.Left(camp.Cal(q), product) == 3 && Marks(stale) == 0);
            (p, c) = Saturday(dp: 0);
            p.Dp = 0;
            bool poor = shelf.Buy(p, c, product, tu06);
            Check($"with {p.Dp} DP the pack is refused ({!poor}) and leaves {p.Calendar.Bought.Count} lines", !poor && p.Calendar.Bought.Count == 0);
        }

        // A real pack of each set the shop's years sell: its copies carry the set's code, and one of them does it.
        {
            var rows = new List<string>();
            bool ok = true;
            foreach (var code in new[] { "TP7", "TU06", "TU08", "OP12", "OP23", "UP02" })
            {
                var (p, c) = Saturday();
                var set = Set(code);
                bool sold = shelf.Buy(p, c, product, set);
                p.OpenPack(set, new Random(0x5EC20), set.Price, out _);
                var copies = p.Collection.All.ToList();
                int coded = copies.Count(x => PrintingIndex.SetPrefix(x.Set) == code);
                bool found = Found(p, c, new[] { copies[^1].Code });
                ok &= sold && copies.Count == 9 && coded == 9 && found;
                rows.Add($"{code} {coded} of {copies.Count}{(found ? "" : " NOT FOUND")}");
            }
            Check($"a pack bought and opened, by copies with the set's code: {string.Join(", ", rows)} (want 9 of 9), and a pulled card in the deck finds it", ok);
            var years = new[] { 2005, 2011, 2015, 2019, 2023, 2026 }.Select(y => shelf.For(y)!.Info.Code).ToList();
            Check($"the counter's sets in 2005, 2011, 2015, 2019, 2023 and 2026: {string.Join(", ", years)}", years.SequenceEqual(new[] { "TP7", "TU06", "TU08", "OP12", "OP23", "UP02" }));
        }

        // Last Call's Last Tournament Pack is one of today's; its other packs aren't.
        {
            var day = new DaytimeTest.Env(env.Root) { Scratch = env.Scratch };
            var d = day.D2;
            foreach (var (kind, weekday) in new[] { (LastCall.LastTp, 5), (LastCall.BoxEnd, 2), (LastCall.Bag, 2) })
            {
                var p = Attach(d.Rich(day: 4, weekday: weekday));
                var c = day.Cal(p);
                var shelves = d.Shelves(p);
                GusPick.Choose(c, shelves);
                var shop = d.Shop(p, c, null, shelves);
                var offer = LastCall.Choose(c, p, shop, null, kind);
                p.Calendar.Spent = 3;
                var got = LastCall.Buy(p, c, shop) ?? throw new InvalidOperationException($"Last Call sold no {kind} ({(offer == null ? "no offer" : LastCall.BuyBlocked(p, c, offer, shop))})");
                bool last = kind == LastCall.LastTp;
                string marks = string.Join(", ", p.Calendar.Bought.Keys.Where(k => k.StartsWith("tpack:", StringComparison.Ordinal)));
                if (last)
                {
                    bool found = Found(p, c, new[] { got.Packs[0][^1].pull.Code });
                    Check($"Last Call's Last Tournament Pack, {got.Sets[0].Info.Code}: marked [{marks}], a pulled card in the deck {(found ? "finds" : "doesn't find")} it", marks == "tpack:" + got.Sets[0].Info.Code && Marks(p) == 1 && found);
                }
                else Check($"Last Call's {kind}, {got.Packs.Count} packs: marked [{marks}] (want none)", marks == "" && got.Packs.Count > 0);
            }
        }
    }

    // ---------------- 21. oldtimers ----------------

    private static void Step21OldTimers(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 21. Old Timers' Night: the four stories (R4 spec 2.1, 3.4):");
        // The broken rule: the entry read before the stories it waits for, so the duel that finds the fourth is one too early.
        string text = env.Text.Replace("\r", "");
        var data = env.Data;
        if (Br("oldtimers"))
        {
            int from = text.IndexOf("acc: old-timers |", StringComparison.Ordinal), to = text.IndexOf("\n\n", from, StringComparison.Ordinal) + 2;
            string entry = text.Substring(from, to - from);
            data = env.Parse(text.Remove(from, to - from).Replace("acc: fortress |", entry + "acc: fortress |"));
        }
        var scenes = new Dictionary<string, string> { ["fortress"] = "gus-patience", ["first-page"] = "gus-2005", ["four-hours"] = "wren-four-hours", ["throwback"] = "gus-throwback" };
        List<string> Ids(CareerResult r) => r.Finds.Select(e => e.Def.Id).ToList();
        CareerResult Play(Profile p, bool tag = false, int winner = 0, DuelEnd end = DuelEnd.Natural)
        {
            var s = Plain(env.Cards, tag);
            var c = Won("ryo", tag: tag, partner: tag ? "kit" : "");
            s.Tally.Winner = c.Winner = winner;
            c.End = end;
            return data.AfterDuel(p, s, c);
        }
        Profile With(IEnumerable<string> stories) { var p = CareerTest.Fresh(); foreach (var id in stories) MarkFound(p, id); return p; }
        foreach (var fourth in Stories)
        {
            var p = With(Stories.Where(s => s != fourth));
            var early = Ids(Play(p));
            var r = env.Meet(p, fourth, data);
            var due = env.Story.Pending(p, r.Events).Select(s => s.Id).ToList();
            var then = Ids(Play(p));
            Check($"{fourth} the fourth: with three, a win finds [{string.Join(", ", early)}]; its duel finds [{string.Join(", ", Ids(r))}], scenes {string.Join(" + ", due)}; the next win finds [{string.Join(", ", then)}] (want none; both, in that order; none)",
                early.Count == 0 && Ids(r).SequenceEqual(new[] { fourth, "old-timers" }) && due.Where(s => s == scenes[fourth] || s == "gus-old-timers").SequenceEqual(new[] { scenes[fourth], "gus-old-timers" }) && then.Count == 0);
        }
        // All four already, one loaded save for each ending: only a win that ends by itself finds it.
        string all = env.Save(With(Stories));
        foreach (var (what, find, play) in new (string, bool, Func<Profile, CareerResult>)[]
                 {
                     ("a win", true, p => Play(p)), ("a tag win", true, p => Play(p, tag: true)), ("a loss", false, p => Play(p, winner: 1)), ("a tag loss", false, p => Play(p, tag: true, winner: 1)),
                     ("your concession", false, p => Play(p, winner: 1, end: DuelEnd.Conceded)), ("their concession", false, p => Play(p, end: DuelEnd.Conceded)),
                     ("a win by the turn cap", false, p => Play(p, end: DuelEnd.TurnCap)), ("a draw", false, p => Play(p, winner: 2)), ("the back-fill", false, p => { p.Career.BackfillDone = false; return data.Backfill(p); }),
                     ("the shop's bell", false, p => data.Raise(p, "bell", null)),
                 })
        {
            var p = env.Load(all);
            bool loaded = Secrets.Found(p, "old-timers");
            var got = Ids(play(p));
            var next = Ids(Play(p));
            Check($"all four found before: after the load {(loaded ? "found" : "not found")}; {what} finds [{string.Join(", ", got)}], the win after it [{string.Join(", ", next)}]",
                !loaded && got.SequenceEqual(find ? new[] { "old-timers" } : Array.Empty<string>()) && next.SequenceEqual(find ? Array.Empty<string>() : new[] { "old-timers" }));
        }
        {
            var p = env.Load(all);
            Play(p);
            var events = Enumerable.Range(0, 20).SelectMany(_ => Play(p).Events).Where(e => e == "accomplish:old-timers").ToList();
            p = env.Reload(p);
            p.NewGamePlus(env.Camp.Circuits);
            Check($"found, then won 20 times more, loaded, New Game+ and won: raised {events.Count} times more, found again {Ids(Play(p)).Count} times, still found {Secrets.Found(p, "old-timers")}",
                events.Count == 0 && Ids(Play(p)).Count == 0 && Secrets.Found(p, "old-timers"));
        }
    }

    // ---------------- 22. tagcup ----------------

    private static void Step22TagCup(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 22. The hidden Tag Cup (R4 spec 2.4, 2.5, 3.4):");
        // The broken rule: the cup is an ordinary one, open without the find.
        string text = CircuitsText(env.Root);
        var circuits = Br("tagcup") ? Circuits.Parse(CupLine(text), env.Camp.Roster) : env.Camp.Circuits;
        int cup = CupOf(circuits), golden = GoldenAge(circuits);
        Check($"{OldTimersCup} is Tag Cup {cup + 1} of {circuits.TagCups.Count}, the last; hidden until \"{(cup < 0 ? "" : circuits.TagCups[cup].HiddenUntil)}\"; the other seven aren't hidden",
            cup == 7 && circuits.TagCups.Count == 8 && circuits.TagCups[cup].Hidden && circuits.TagCups[cup].HiddenUntil == "old-timers" && circuits.TagCups.Take(7).All(t => !t.Hidden && t.HiddenUntil == ""));
        if (cup < 0) return;
        var c = circuits.TagCups[cup];
        Check($"after {circuits.All[c.After].Name}, prize {c.Prize:N0}: {string.Join("; ", c.Matches.Select(m => $"{m.lead.Character.Id} {m.lead.Deck} + {m.partner.Character.Id} {m.partner.Deck}"))}",
            c.After == golden && golden == 10 && c.Prize == 3800 && c.Matches.Select(m => $"{m.lead.Character.Id} {m.lead.Deck} + {m.partner.Character.Id} {m.partner.Deck}")
                .SequenceEqual(new[] { "tink kozmo + brask k9-vanquish-soul", "goat-control radiant-typhoon + hollis kashtira", "ines chaos-ritual + old-gus eldlich" }));
        string id = CalendarEvents.TagCup(c);
        string See(Profile p) => $"{(circuits.IsTagCupListed(cup, p) ? "listed" : "not listed")}, {(circuits.IsTagCupOpen(cup, p) ? "open" : "not open")}, {(CalendarEvents.InProgress(p, circuits, env.Camp.Library, id) ? "in progress" : "not in progress")}, {circuits.ListedTagCups(p).Count} listed in all";
        void Sees(string what, Profile p, string want) => Check($"{what}: {See(p)} (want {want})", See(p) == want);
        const string Nothing = "not listed, not open, not in progress, 7 listed in all";

        // Unfound.
        Sees("a new save", CareerTest.Fresh(), Nothing);
        var q = CareerTest.Fresh();
        Clear(q, circuits, golden);
        Sees("Golden Age cleared, the secret unfound", q, Nothing);
        for (int i = 0; i < circuits.All.Count; i++) Clear(q, circuits, i);
        foreach (var t in Table) if (t.id != "old-timers") MarkFound(q, t.id);
        Sees("every circuit cleared and every other secret found", q, Nothing);
        Check($"the seven are the ordinary ones, in order: {string.Join(", ", circuits.ListedTagCups(q))}", circuits.ListedTagCups(q).SequenceEqual(Enumerable.Range(0, 7)));
        q.MatchWins[Circuits.TagKey(cup, 0)] = 1;
        Sees("a match there on the save already", q, Nothing);

        // Found.
        var p = CareerTest.Fresh();
        MarkFound(p, "old-timers");
        Sees("found, Golden Age not cleared", p, "listed, not open, not in progress, 8 listed in all");
        Clear(p, circuits, golden);
        Sees("found and Golden Age cleared", p, "listed, open, in progress, 8 listed in all");
        Check($"out of range: {circuits.IsTagCupListed(-1, p)}, {circuits.IsTagCupListed(8, p)}; listed in order {string.Join(", ", circuits.ListedTagCups(p))}", !circuits.IsTagCupListed(-1, p) && !circuits.IsTagCupListed(8, p) && circuits.ListedTagCups(p).SequenceEqual(Enumerable.Range(0, 8)));
        {
            var says = Enumerable.Range(0, 7).Select(d => env.On(p, d).StartBlocked(id)).ToList();
            var off = new GameCalendar(CalendarSchedule.Empty, p, () => true, _ => false);
            var ev = env.Camp.Schedule.EventFor(id);
            Check($"its days: {string.Join(", ", says.Select((s, d) => $"{GameCalendar.ShortName(d)} {(s == null ? "open" : $"\"{s}\"")}"))}; with no calendar {off.StartBlocked(id) ?? "open"}; event {ev?.Id}, cost {ev?.Cost}",
                says[6] == null && says.Take(6).All(s => s != null && s.StartsWith("Sundays", StringComparison.Ordinal)) && says[5]!.Contains("tomorrow") && off.StartBlocked(id) == null && ev?.Id == "old-timers" && ev.Cost == 2);
        }
        // The poster, through the scenes that show and earn it.
        var poster = Posters.Find("old-timers");
        string Hangs(Profile s) => poster == null ? "missing" : !Posters.Shown(poster, s) ? "hidden" : Posters.IsUnlocked(poster, circuits, s) ? "earned" : "waiting";
        void See2(Profile s, string ev) { foreach (var x in env.Story.Pending(s, new[] { ev })) Story.MarkSeen(s, x); }
        var states = new List<string> { Hangs(p) };
        See2(p, "accomplish:old-timers");
        states.Add(Hangs(p));
        for (int m = 0; m < 3; m++) { states.Add(Hangs(p)); circuits.RecordTag(p, cup, m, 0); }
        Sees("won", p, "listed, open, not in progress, 8 listed in all");
        See2(p, "cupclear:" + c.Name);
        states.Add(Hangs(p));
        p.NewGamePlus(circuits);
        states.Add(Hangs(p));
        Check($"the poster: {string.Join(", ", states)} (want hidden, waiting four times until the cup is won, earned, and still in New Game+); {Posters.All[^1].Id} is the last of them",
            states.SequenceEqual(new[] { "hidden", "waiting", "waiting", "waiting", "waiting", "earned", "earned" }) && Posters.All[^1].Id == "midnight-bill");
        Sees("New Game+", p, "listed, not open, not in progress, 8 listed in all");
        Clear(p, circuits, golden);
        Sees("Golden Age cleared again", p, "listed, open, in progress, 8 listed in all");
        Check($"its champion lap plays the same six decks: {string.Join("; ", Enumerable.Range(0, 3).Select(m => { var t = circuits.TagOpponents(p, cup, m); return $"{t.lead.Deck} + {t.partner.Deck}"; }))}",
            Enumerable.Range(0, 3).All(m => { var t = circuits.TagOpponents(p, cup, m); return t.lead.Deck == c.Matches[m].lead.Deck && t.partner.Deck == c.Matches[m].partner.Deck; }));
    }

    // ---------------- 23. leaks ----------------

    private static void Step23Leaks(Action<string, bool> Check, Func<string, bool> Br, Env env)
    {
        Console.WriteLine("\n 23. The hidden cup is never a source (R4 spec 2.5, 2.7, 3.4):");
        // The broken rule: the cup is an ordinary one, so its decks, prices and meetings count.
        string text = CircuitsText(env.Root);
        var roster = env.Camp.Roster;
        var with = Br("leaks") ? Circuits.Parse(CupLine(text), roster) : env.Camp.Circuits;
        var without = Circuits.Parse(WithoutCup(text), roster);
        int cup = CupOf(with);
        Check($"the shipped circuits have {with.TagCups.Count} Tag Cups, the twin {without.TagCups.Count}, the rest the same", with.TagCups.Count == 8 && without.TagCups.Count == 7 && cup == 7 && with.All.Select(c => c.Name).SequenceEqual(without.All.Select(c => c.Name)));

        // What no save changes.
        List<string> Rows(Circuits c) => RecipeBook.All(c).Select(r => $"{r.Key} {r.Circuit} {r.Where} {r.Boss} {r.Former}").ToList();
        List<string> Apart(IReadOnlyList<string> a, IReadOnlyList<string> b) => a.Except(b).Concat(b.Except(a)).ToList();
        var extra = Apart(Rows(with), Rows(without));
        Check($"{Rows(with).Count} recipe rows, {Rows(without).Count} without the cup (want 104 both){Short(extra)}", extra.Count == 0 && Rows(with).SequenceEqual(Rows(without)) && Rows(without).Count == 104);
        var decks = Directory.GetFiles(Path.Combine(env.Root, "decks"), "*.ydk", SearchOption.AllDirectories).Select(f => Path.GetFileNameWithoutExtension(f)!).Distinct().OrderBy(d => d, StringComparer.Ordinal).ToList();
        var packs = decks.Where(d => RecipeShop.PackPriceFor(d, with) != RecipeShop.PackPriceFor(d, without)).Select(d => $"{d} {RecipeShop.PackPriceFor(d, without)} to {RecipeShop.PackPriceFor(d, with)}").ToList();
        var houses = decks.Where(d => SelectionPacks.PriceFor(d, with) != SelectionPacks.PriceFor(d, without)).Select(d => $"{d} {SelectionPacks.PriceFor(d, without)} to {SelectionPacks.PriceFor(d, with)}").ToList();
        Check($"{decks.Count} decks: {packs.Count} recipe pack prices and {houses.Count} house pack prices moved{Short(packs.Concat(houses).ToList())}", packs.Count == 0 && houses.Count == 0);
        var six = new[] { ("kozmo", 1500, 750), ("radiant-typhoon", 1500, 750), ("k9-vanquish-soul", 2500, 1250), ("kashtira", 2500, 1250), ("chaos-ritual", 2500, 1250), ("eldlich", 2500, 1250) };
        var wrong = six.Where(x => RecipeShop.PackPriceFor(x.Item1, with) != x.Item2 || SelectionPacks.PriceFor(x.Item1, with) != x.Item3).Select(x => $"{x.Item1} {RecipeShop.PackPriceFor(x.Item1, with)} and {SelectionPacks.PriceFor(x.Item1, with)}").ToList();
        Check($"the cup's six decks keep their prices (Expert's 1,500 and 750 for two, Master's 2,500 and 1,250 for four){Short(wrong)}", wrong.Count == 0);
        CardUnlocks a = UnlocksOf(env.Cards, env.Root, env.Camp.Printings, env.Camp.Catalog, roster, with), b = UnlocksOf(env.Cards, env.Root, env.Camp.Printings, env.Camp.Catalog, roster, without);
        string Meets(CardUnlocks u, string id) => $"{id}: circuit {u.MeetCircuit(id)}, signature {u.SignatureOf(id)}, decks {string.Join(",", u.DecksOf(id).OrderBy(d => d, StringComparer.Ordinal))}";
        var met = roster.Where(r => Meets(a, r.Id) != Meets(b, r.Id)).Select(r => $"{Meets(a, r.Id)} ({Meets(b, r.Id)})").ToList();
        Check($"{roster.Count} characters: {met.Count} met elsewhere, or with another signature or other decks{Short(met, 3)}", met.Count == 0);
        // Who has a champion deck is kept for the whole process, and the Library seats Ines: someone met in a hidden cup alone, made up here.
        {
            bool Seated(string id, bool hidden)
            {
                var who = roster.First(r => r.Id == "ines").Copy();
                who.Id = id;
                string cupText = CupLine(text, Br("leaks") || !hidden ? "" : CupHidden).Replace("tag: ines chaos-ritual", $"tag: {id} chaos-ritual");
                var campaign = Circuits.Parse(cupText, roster.Append(who).ToList());
                if (!campaign.TagCups[cup].Matches.Any(m => m.lead.Character.Id == id)) throw new InvalidOperationException($"{id} isn't in the cup");
                return Circuits.HasChampionDeck(who);
            }
            bool apart = Seated("r4-hidden-only", true), seated = Seated("r4-cup-only", false);
            Check($"someone who plays only in the hidden cup has a champion deck: {apart} (want False); in the same cup unhidden: {seated} (want True)", !apart && seated);
        }
        var events = Enumerable.Range(0, with.All.Count).Where(i =>
        {
            List<string> Of(Circuits c) => Story.Events(c, i, new DuelReward { ClearedCircuit = c.All[i] });
            return !Of(with).SequenceEqual(Of(without));
        }).Select(i => with.All[i].Name).ToList();
        Check($"the story events at each of the {with.All.Count} clears are the same{Short(events)}", events.Count == 0);

        // Every kind of save, the secret unfound and found, Ines beaten or not: loaded with the cup and without it.
        Profile Cleared()
        {
            var p = CareerTest.Fresh();
            without.Migrate(p);
            for (int c = 0; c < without.All.Count; c++) for (int m = 0; m < without.All[c].Matches.Count; m++) without.Record(p, c, m, 0);
            for (int t = 0; t < without.TagCups.Count; t++) for (int m = 0; m < without.TagCups[t].Matches.Count; m++) without.RecordTag(p, t, m, 0);
            return p;
        }
        // As a build from before the Champion's Circuit left it: none of its marks, no kept recipe, no recipe numbered.
        void Before(Profile p)
        {
            p.Unlocks.Remove(Circuits.PrizesMigrated);
            p.Unlocks.Remove(Circuits.ChampionKey);
            p.Unlocks.RemoveWhere(u => u.StartsWith(RecipeBook.KeptPrefix, StringComparison.Ordinal));
            p.RecipeStamps.Clear();
            p.RecipeSeq = 0;
        }
        var saves = new (string what, Func<Profile> make)[]
        {
            ("a new save", () => CareerTest.Fresh()),
            ("everything cleared, today's build", Cleared),
            ("everything cleared, from before the Champion's Circuit", () => { var p = Cleared(); Before(p); return p; }),
            ("New Game+, from before the Champion's Circuit", () => { var p = Cleared(); p.NewGamePlus(); Before(p); return p; }),
            ("New Game+, a champion lap", () => { var p = Cleared(); p.NewGamePlus(without); return p; }),
            ("a champion lap with everything cleared again", () => { var p = Cleared(); p.NewGamePlus(without); for (int c = 0; c < without.All.Count; c++) Clear(p, without, c); return p; }),
            ("all four stories found", () => { var p = Cleared(); foreach (var s in Stories) MarkFound(p, s); return p; }),
        };
        foreach (var (what, make) in saves)
            foreach (bool found in new[] { false, true })
            {
                var bad = new List<string>();
                int kept = 0, stamps = 0, champions = 0;
                foreach (bool ines in new[] { false, true })
                {
                    var p0 = make();
                    if (ines) p0.AddWin("ines", new DuelReward());
                    if (found) MarkFound(p0, "old-timers");
                    string saved = env.Save(p0);
                    Profile x = env.Load(saved), y = env.Load(saved);
                    int dp = x.Dp, tokens = x.Tokens;
                    var seen = x.Seen.ToHashSet();
                    var had = Table.Where(t => Secrets.Found(x, t.id)).Select(t => t.id).ToList();
                    with.Migrate(x);
                    without.Migrate(y);
                    void Same(string name, Func<Profile, Circuits, IEnumerable<string>> read)
                    {
                        var (l, r) = (read(x, with).ToList(), read(y, without).ToList());
                        if (!l.SequenceEqual(r)) bad.Add($"{name}{(ines ? ", Ines beaten" : "")}: {string.Join(" ", Apart(l, r).DefaultIfEmpty("another order").Take(4))}");
                    }
                    Same("unlocked recipes", (p, c) => RecipeBook.Unlocked(c, p).Select(r => r.Key));
                    Same("new recipes", (p, c) => new[] { RecipeBook.New(c, p).ToString() });
                    Same("marks", (p, c) => p.Unlocks.OrderBy(u => u, StringComparer.Ordinal));
                    Same("stamps", (p, c) => p.RecipeStamps.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => $"{s.Key}={s.Value}").Append($"seq={p.RecipeSeq}"));
                    Same("partners", (p, c) => c.Partners(p).Select(r => r.Id));
                    Same("champion decks", (p, c) => roster.Select(r => $"{r.Id} {c.ChampionDeckOf(p, r)}"));
                    Same("partners' decks", (p, c) => roster.Select(r => $"{r.Id} {string.Join(",", TagPartners.DeckChoices(r, c, p, Array.Empty<string>()))}"));
                    if (x.Dp != dp || x.Tokens != tokens || !x.Seen.SetEquals(seen)) bad.Add($"the load moved DP {x.Dp - dp}, tokens {x.Tokens - tokens}, {x.Seen.Count - seen.Count} seen");
                    if (!Table.Where(t => Secrets.Found(x, t.id)).Select(t => t.id).SequenceEqual(had)) bad.Add("the load found a secret");
                    kept = x.Unlocks.Count(u => u.StartsWith(RecipeBook.KeptPrefix, StringComparison.Ordinal));
                    stamps = x.RecipeStamps.Count;
                    champions = roster.Count(r => with.ChampionDeckOf(x, r).Length > 0);
                    if (!RoundTrip(x)) bad.Add("written again it differs");
                }
                bool RoundTrip(Profile p) { var t = env.Save(p); return env.Save(env.Load(t)) == t; }
                Check($"{what}, the secret {(found ? "found" : "unfound")}: the same with the cup and without it ({kept} recipes kept, {stamps} numbered, {champions} champion decks); the load gives nothing{Short(bad, 3)}", bad.Count == 0);
            }
        {
            // The spec's own save (2.7): everything won once, New Game+, and the champion migration never run.
            Profile Old()
            {
                var o = new Profile();
                for (int c = 0; c < without.All.Count; c++) for (int m = 0; m < without.All[c].Matches.Count; m++) without.Record(o, c, m, 0);
                for (int t = 0; t < without.TagCups.Count; t++) for (int m = 0; m < without.TagCups[t].Matches.Count; m++) without.RecordTag(o, t, m, 0);
                o.CircuitLayout = without.All.Select(c => c.Name).ToList();
                o.TagCupLayout = without.TagCups.Select(c => c.Name).ToList();
                o.NewGamePlus(without);
                o.Unlocks.Remove(Circuits.PrizesMigrated);
                return o;
            }
            var p = Old();
            var had = p.Unlocks.ToHashSet();
            int seq = p.RecipeSeq;
            with.Migrate(p);
            var added = p.Unlocks.Except(had).ToList();
            int recipes = added.Count(u => u.StartsWith(RecipeBook.KeptPrefix, StringComparison.Ordinal));
            var ines = roster.First(r => r.Id == "ines");
            p.AddWin("ines", new DuelReward());
            string brings = string.Join(",", TagPartners.DeckChoices(ines, with, p, Array.Empty<string>()));
            Check($"New Game+ from before the Champion's Circuit: its load adds {added.Count} marks (want 64), {recipes} of them recipes, and numbers {p.RecipeSeq - seq} (want 16); Ines beside you in a champion lap brings {brings} (want goat-control)",
                added.Count == 64 && p.RecipeSeq - seq == 16 && Circuits.IsChampionLap(p) && brings == "goat-control");
        }

        // Winning there gives no recipe either: on a save with nothing else won, though some of these pairs are recipes met elsewhere...
        foreach (bool champion in new[] { false, true })
        {
            var p = CareerTest.Fresh();
            MarkFound(p, "old-timers");
            with.Migrate(p);
            if (champion) { p.Unlocks.Add(Circuits.ChampionKey); p.Cycle = 1; }
            var pairs = with.TagCups[cup].Matches.SelectMany(m => new[] { m.lead, m.partner }).Select(m => RecipeBook.Key(m.Character.Id, m.Deck)).ToList();
            var elsewhere = RecipeBook.All(without).Select(r => r.Key).Where(pairs.Contains).ToList();
            var just = new List<string>();
            for (int m = 0; m < 3; m++) { with.RecordTag(p, cup, m, 0); just.AddRange(RecipeBook.JustUnlockedTag(with, p, cup, m).Select(r => r.Key)); }
            var open = RecipeBook.Unlocked(with, p).Select(r => r.Key).ToList();
            Check($"the cup won and nothing else{(champion ? ", in a champion lap" : "")}: {open.Count} recipes unlocked, {just.Count} told, {p.RecipeSeq} numbered (want 0; {elsewhere.Count} of its pairs are met elsewhere{Short(elsewhere)}){Short(open.Concat(just).ToList())}",
                with.IsTagCupCleared(cup, p) && Circuits.IsChampionLap(p) == champion && open.Count == 0 && just.Count == 0 && p.RecipeSeq == 0);
        }
        // ... nor a meeting: nobody new is beaten there (the app's guest partners, "Guests beaten"), while the cup pays and clears as an
        // ordinary one does; those beaten elsewhere still count their wins (TagPartners' bonds).
        {
            var ordinary = Circuits.Parse(CupLine(text), roster);
            var seats = with.TagCups[cup].Matches.SelectMany(m => new[] { m.lead.Character.Id, m.partner.Character.Id }).ToList();
            (Profile p, int dp, List<string> added) Won(Circuits c, string beaten)
            {
                var p = CareerTest.Fresh();
                MarkFound(p, "old-timers");
                c.Migrate(p);
                if (beaten.Length > 0) p.AddWin(beaten, new DuelReward());
                int dp = p.Dp;
                var added = new List<string>();
                for (int m = 0; m < 3; m++) added.AddRange(c.RecordTag(p, cup, m, 0).WinsAdded.Select(w => $"{w.id} {w.wins}"));
                return (p, p.Dp - dp, added);
            }
            var (p, dp, added) = Won(with, "");
            var (q, paid, all) = Won(ordinary, "");
            var guests = env.Camp.Guests.All.Where(g => p.HasBeaten(g.Character.Id)).Select(g => g.Character.Id).ToList();
            Check($"the cup won by a save that had beaten nobody: beaten {string.Join(", ", seats.Where(p.HasBeaten).DefaultIfEmpty("nobody"))}, guests beaten {guests.Count}, {added.Count} wins told (want nobody, 0, 0; {all.Count} in the same cup unhidden); "
                  + $"cleared {with.IsTagCupCleared(cup, p)}, {dp:N0} DP and {p.Tokens} token(s) ({paid:N0} and {q.Tokens} unhidden), prize still due {with.TagPrizeDue(p, cup)}",
                seats.Count == 6 && !seats.Any(p.HasBeaten) && guests.Count == 0 && added.Count == 0 && all.Count == 6 && seats.All(q.HasBeaten)
                && with.IsTagCupCleared(cup, p) && dp == paid && p.Tokens == q.Tokens && p.Exp == q.Exp && !with.TagPrizeDue(p, cup));
            var (r, _, told) = Won(with, "tink");
            Check($"the same with Tink beaten elsewhere first: told {string.Join(", ", told)}, Brask beside him {(r.HasBeaten("brask") ? "beaten" : "not beaten")} (want tink 2 alone)",
                told.SequenceEqual(new[] { "tink 2" }) && r.WinsAgainst("tink") == 2 && !r.HasBeaten("brask"));
        }
        // ... a made-up cup where one of the pairs is a circuit's too (none of the shipped six is) ...
        {
            const string Pair = "tag: tink kozmo + brask k9-vanquish-soul";
            string shared = Br("leaks") ? CupLine(text) : text;
            if (shared.Split(Pair).Length != 2) throw new InvalidOperationException($"no single \"{Pair}\"");
            var campaign = Circuits.Parse(shared.Replace(Pair, "tag: tink stall-burn + brask k9-vanquish-soul"), roster);
            var (circuit, match) = Enumerable.Range(0, campaign.All.Count).SelectMany(c => Enumerable.Range(0, campaign.All[c].Matches.Count).Select(m => (c, m)))
                .First(x => campaign.All[x.c].Matches[x.m] is var seat && seat.Character.Id == "tink" && seat.Deck == "stall-burn");
            string key = RecipeBook.Key("tink", "stall-burn");
            var p = CareerTest.Fresh();
            campaign.Migrate(p);
            campaign.RecordTag(p, cup, 0, 0);
            bool cupOpens = RecipeBook.Unlocked(campaign, p).Any(r => r.Key == key);
            int cupTells = RecipeBook.JustUnlockedTag(campaign, p, cup, 0).Count;
            campaign.Record(p, circuit, match, 0);
            bool circuitTells = RecipeBook.JustUnlocked(campaign, p, circuit, match)?.Key == key;
            campaign.RecordTag(p, cup, 0, 0);
            int again = RecipeBook.JustUnlockedTag(campaign, p, cup, 0).Count;
            Check($"tink's stall-burn in the cup and in {campaign.All[circuit].Name}: beaten in the cup it's {(cupOpens ? "unlocked" : "locked")}, {cupTells} told; then in the circuit it's told {circuitTells}; the cup again tells {again} (want locked, 0, True, 0)",
                !cupOpens && cupTells == 0 && circuitTells && again == 0);
        }
        // ... and on one with everything else won.
        foreach (bool champion in new[] { false, true })
        {
            var p = Cleared();
            MarkFound(p, "old-timers");
            if (champion) { p.NewGamePlus(without); Clear(p, without, GoldenAge(with)); }
            foreach (var r in roster) p.AddWin(r.Id, new DuelReward());   // everyone beaten already, so only a new source could add one
            RecipeBook.Stamp(without, p);
            string Read() => string.Join(" ", RecipeBook.Unlocked(with, p).Select(r => r.Key)) + $" / {p.RecipeSeq} / {p.Unlocks.Count(u => u.StartsWith(RecipeBook.KeptPrefix, StringComparison.Ordinal))} / {string.Join(" ", with.Partners(p).Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal))}";
            string before = Read();
            var just = new List<string>();
            for (int m = 0; m < 3; m++) { with.RecordTag(p, cup, m, 0); just.AddRange(RecipeBook.JustUnlockedTag(with, p, cup, m).Select(r => r.Key)); }
            Check($"the cup won{(champion ? " in a champion lap" : "")}: {just.Count} recipes unlocked by it, recipes, numbers and partners {(Read() == before ? "as before" : "MOVED")}", with.IsTagCupCleared(cup, p) && just.Count == 0 && Read() == before);
        }
    }
}

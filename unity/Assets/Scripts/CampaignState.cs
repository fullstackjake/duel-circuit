using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>A deck you can start the campaign with.</summary>
    public sealed class StarterDeck
    {
        public string Deck = "", Title = "", Blurb = "";
        /// <summary>One line on its era and feel, above the title (for players picking by what they know).</summary>
        public string Tag = "";
        /// <summary>A ribbon across the top of its tile ("Best first deck"), or empty.</summary>
        public string Badge = "";
        /// <summary>Cards shown on its tile.</summary>
        public uint[] Showcase = System.Array.Empty<uint>();
        /// <summary>
        /// The edition a Historic Rules campaign starts with ("classic-2011": legal under the first list, every card released
        /// by its format's end), or empty to start with <see cref="Deck"/> either way.
        /// </summary>
        public string HistoricDeck = "";
    }

    /// <summary>
    /// The campaign save (mods/save/profile.txt) plus what's built from game data: the circuits and the card shop's
    /// stock. There's no save until you pick a starter deck; its cards become your collection and your first campaign deck.
    /// </summary>
    public sealed partial class CampaignState
    {
        public static readonly StarterDeck[] Starters =
        {
            new StarterDeck { Deck = "classic", HistoricDeck = "classic-2011", Title = "Legendary Dragons", Tag = "Classic era · big monsters, simple plays",
                Blurb = "Lord of D. and The Flute of Summoning Dragon call Blue-Eyes straight from your hand; Trade-In and Silver's Cry turn spare dragons into cards and comebacks.",
                Showcase = new uint[] { 89631139, 17985575, 43973174 } },
            new StarterDeck { Deck = "warriors", HistoricDeck = "warriors-2011", Title = "Warrior's Charge", Tag = "Classic era · equip and attack", Badge = "Best first deck",
                Blurb = "Gearfried the Swordmaster destroys a monster each time you equip it; Marauding Captain and Command Knight keep it safe.",
                Showcase = new uint[] { 57046845, 423705, 10375182 } },
            new StarterDeck { Deck = "zombies", HistoricDeck = "zombies-2011", Title = "Undead Legion", Tag = "Classic era · comebacks from the Graveyard",
                Blurb = "Zombie World and Book of Life keep your undead coming back; Pyramid Turtle and Goblin Zombie fetch the next one whenever one falls.",
                Showcase = new uint[] { 5186893, 4064256, 77044671 } },
            new StarterDeck { Deck = "mekk-knight-invoked", Title = "Mekk-Knight Invoked Evolved", Tag = "Modern · makes the early circuits easy",
                Blurb = "A modern deck that's best going second: cards from your hand stop the opponent's big turn, then you break their field and strike back. Strong from the first duel, but its plays take practice.",
                Showcase = new uint[] { 86120751, 28692962, 75286621 } },
        };

        private readonly string _modsRoot;
        private readonly ICardDataProvider _cards;
        private readonly PrintingIndex? _printings;
        private readonly DeckLibrary _library;

        private readonly IReadOnlyList<Banlist> _banlists;

        public Profile? Profile { get; private set; }
        public Circuits Circuits { get; }
        public PackCatalog? Shop { get; }
        /// <summary>The card shop's OCG import shelf (campaign/ocg-imports.txt): cards the TCG never printed.</summary>
        public ImportShelf Imports { get; }
        public string SavePath { get; }
        public string ModsRoot => _modsRoot;

        /// <summary>Kit, who partners you in the Tag Cups with one of your own decks (null if the profile is missing).</summary>
        public Personality? ShopRegular { get; }

        /// <summary>The special guests (campaign/guests.txt).</summary>
        public GuestList Guests { get; }

        /// <summary>Measured deck strength (campaign/deck-ratings.txt: bot-vs-bot Elo by deck), for advice; 0 when unrated.</summary>
        public double Rating(string deck) => _ratings.TryGetValue(Ygo.Engine.Campaign.Loaners.RecipeOf(deck), out var elo) ? elo : 0;
        private readonly Dictionary<string, double> _ratings;

        /// <summary>The deck ratings as read (<see cref="DeckRatings.Load"/>): bracket seeding and odds take them as they are.</summary>
        public IReadOnlyDictionary<string, double> Ratings => _ratings;

        /// <summary>Measured head-to-head results (campaign/matchups.txt, once a study writes it; empty before): bracket odds blend them in.</summary>
        public Matchups Matchups { get; }

        /// <summary>
        /// The Prize Packs a finished bracket opens (<see cref="Brackets.Finish"/>): built on first use (it reads every
        /// printing), null without printings.bin.
        /// </summary>
        public PrizePacks? Prizes => _printings == null ? null
            : _prizes ??= new PrizePacks(_cards, _printings, name => _library.Contains(name) ? _library.Load(name) : null);
        private PrizePacks? _prizes;

        /// <summary>Scouting reports (campaign/scouting.txt), for the versus screen and after a loss.</summary>
        public Scouting Scouting { get; }

        /// <summary>What the wall study measured at the hard matches (campaign/wall-advice.txt), for the Stuck? advice.</summary>
        public WallAdvice Advice { get; }
        /// <summary>The coin toss's measured tips at circuit matches (campaign/toss-advice.txt, `--circuit-study --write`).</summary>
        public WallAdvice TossAdvice { get; }

        /// <summary>The Format Library's cups (campaign/library.txt), open after the Tier 0 Gauntlet.</summary>
        public Library Library { get; }

        /// <summary>The card text timeline (campaign/texts.txt): where an original text plays as printed (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md).</summary>
        public CardTexts Texts { get; }
        /// <summary>What `--library-study` measured at each cup match (campaign/library-advice.txt, keyed by cup and match index).</summary>
        public WallAdvice LibraryAdvice { get; }

        /// <summary>How many copies of a card (by name, any printing) you own.</summary>
        public int Owned(string cardName)
        {
            if (Profile == null) return 0;
            var card = _cards.All.FirstOrDefault(c => c.Name == cardName);
            return card == null ? 0 : Profile.Collection.Count(Banlist.BaseCode(card.Code, _cards));
        }

        /// <summary>
        /// The scouting report on a deck as <paramref name="character"/> plays it (written for the late walls, put together from
        /// the deck otherwise; a report written for one character only reaches them).
        /// </summary>
        public ScoutReport Scout(string deck, string character = "") =>
            Scouting.For(deck, _library.Contains(Ygo.Engine.Campaign.Loaners.RecipeOf(deck)) ? _library.Load(Ygo.Engine.Campaign.Loaners.RecipeOf(deck)) : new Deck(), _cards, character);

        /// <summary>Who can partner you in a tag duel: everyone you've beaten (best record first), guests you've beaten, then Kit.</summary>
        public List<Personality> TagPartnerChoices()
        {
            var list = Profile == null ? new List<Personality>() : Circuits.Partners(Profile);
            if (Profile != null)
                list.AddRange(Guests.All.Select(g => g.Character).Where(c => Profile.HasBeaten(c.Id) && list.All(p => p.Id != c.Id)));
            if (ShopRegular != null) list.Add(ShopRegular);
            return list;
        }

        /// <summary>
        /// The decks a partner can bring (see <see cref="TagPartners"/>): Kit's from your campaign decks, then any recipe
        /// you can borrow (a loaner, made legal for the duel's ban list).
        /// </summary>
        public List<string> PartnerDeckChoices(Personality partner)
        {
            var yours = _library.CampaignNames.Where(IsYours);
            if (TagPartners.IsShopRegular(partner)) yours = yours.Concat(LoanerDecks());
            var choices = TagPartners.DeckChoices(partner, Circuits, Profile!, yours)
                .Where(d => _library.Contains(d) || Ygo.Engine.Campaign.Loaners.IsLoaner(d)).ToList();
            // Then the decks of theirs you edited.
            if (!TagPartners.IsShopRegular(partner))
                choices.AddRange(_library.CampaignNames.Where(d => PartnerEditOf(d) == partner.Id && !choices.Contains(d)));
            return choices;
        }

        /// <summary>Whose deck a campaign deck is an edit of (its "#partner" note), or "" when it's simply yours.</summary>
        public string PartnerEditOf(string deck) => _library.Contains(deck) ? Ygo.Engine.Campaign.Loaners.PartnerEditOf(_library.Load(deck)) : "";

        /// <summary>
        /// A saved deck you built (<see cref="Ygo.Engine.Campaign.Loaners.IsYours"/>: no loaner, custom or not, and not your
        /// edit of a partner's deck). The final's rounds and the alley take only these, and a Library cup's Format Master
        /// stamp counts only these (<see cref="Library.CountsForStamp"/>), so they all agree. False for a loaner name.
        /// </summary>
        public bool IsYours(string deck) => _library.Contains(deck) && Ygo.Engine.Campaign.Loaners.IsYours(_library.Load(deck));

        /// <summary>
        /// Why a deck can't play an "Every Era" round, or nothing when it can: a deck you built (<see cref="IsYours"/>), legal
        /// under the round's list and pool with no Ban Passes. The final's panel and the round's versus both ask this.
        /// </summary>
        public List<DeckProblem> RoundProblems(string deck, int round)
        {
            if (IsLoanerDeck(deck))
                return new List<DeckProblem> { new DeckProblem { Message = "It's a loaner: the final takes only decks you built." } };
            if (!_library.Contains(deck)) return new List<DeckProblem> { new DeckProblem { Message = "Build a deck first (New deck)." } };
            if (!IsYours(deck))
                return new List<DeckProblem> { new DeckProblem { Message = "It's your edit of a partner's deck, theirs to bring: the final takes only decks you built." } };
            return Problems(_library.Load(deck), RoundRules(round));
        }

        /// <summary>
        /// Your edit of the deck <paramref name="partner"/> brings: the edit itself if that's what they bring, else a copy of
        /// their deck saved as a deck of yours ("Vera's Warriors (your edit)"). It plays by their deck's playbook, uses your
        /// collection plus their deck's own cards (<see cref="CollectionFor"/>), and answers to the ban lists like your decks,
        /// unlike their own deck, which plays as built. The partner then brings it. Null when they have no deck of their own.
        /// </summary>
        public string? EditPartnerDeck(Personality partner)
        {
            if (Profile == null || TagPartners.IsShopRegular(partner)) return null;
            var current = PartnerDeck(partner);
            // A gated No Limits build (a champion lap's upgrade, spec 2.6) plays as built: never cloned into a deck of yours.
            if (IsNoLimitsBuild(current)) return null;
            if (PartnerEditOf(current) == partner.Id) return current;
            if (!_library.Contains(current) || _library.IsCampaign(current)) return null;
            var deck = _library.Load(current).Clone();
            var title = $"{partner.Name}'s {DeckTitle(current)}";
            var file = DeckLibrary.SafeName(title);
            deck.Name = $"{file} (your edit)";
            for (int n = 2; _library.Contains(deck.Name); n++) deck.Name = $"{file} (your edit {n})";
            deck.Campaign = true;
            deck.Notes.Remove("loaner");
            deck.Notes["title"] = $"{title} (your edit)";
            deck.Notes["recipe"] = Ygo.Engine.AI.Playbooks.Playbooks.RecipeOf(_library.Load(current)); // their playbook still
            deck.Notes["partner"] = partner.Id;
            _library.Save(deck);
            Profile.PartnerDecks[partner.Id] = deck.Name;
            Save();
            return deck.Name;
        }

        /// <summary>
        /// Whether <paramref name="deck"/> is a match's gated No Limits build (circuits.txt "| nolimits"): a champion lap's
        /// upgrade that plays as built, never an editor deck (CHAMPIONS-CIRCUIT-SPEC 2.6).
        /// </summary>
        public bool IsNoLimitsBuild(string deck) => deck.Length > 0
            && (Circuits.All.Any(c => c.Matches.Any(m => m.NgPlusNoLimitsDeck == deck))
                || Circuits.TagCups.Any(t => t.Matches.Any(m => m.lead.NgPlusNoLimitsDeck == deck || m.partner.NgPlusNoLimitsDeck == deck)));

        /// <summary>The partner brings their own deck again (it plays as built); your edits stay among their choices.</summary>
        public void UsePartnersOwnDeck(Personality partner)
        {
            if (Profile == null) return;
            var own = PartnerDeckChoices(partner).FirstOrDefault(d => PartnerEditOf(d).Length == 0);
            if (own == null) return;
            Profile.PartnerDecks[partner.Id] = own;
            Save();
        }

        public string PartnerDeck(Personality partner)
        {
            var choices = PartnerDeckChoices(partner);
            return Profile!.PartnerDecks.TryGetValue(partner.Id, out var picked) && choices.Contains(picked) ? picked : choices.FirstOrDefault() ?? "";
        }

        public CampaignState(string modsRoot, string circuitsFile, ICardDataProvider cards, PrintingIndex? printings,
            DeckLibrary library, IEnumerable<Personality> roster, IReadOnlyList<Banlist>? banlists = null)
        {
            _banlists = banlists ?? new List<Banlist>();
            _modsRoot = modsRoot;
            _cards = cards;
            _printings = printings;
            _library = library;
            SavePath = Path.Combine(modsRoot, "save", "profile.txt");
            MyRecipes = new MyRecipes(SavePath);
            Circuits = File.Exists(circuitsFile) ? Circuits.Load(circuitsFile, roster) : new Circuits(new List<Circuit>());
            ShopRegular = roster.FirstOrDefault(p => p.Id == TagPartners.ShopRegularId);
            // The Library before the guests: Ilse's "final" unlock asks it.
            Library = Library.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", Library.CupsFile), roster, Circuits);
            Guests = GuestList.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", "guests.txt"), roster, Library);
            // The Champion's Ladder after them: its opening asks the final (and Ilse beaten). CampaignState.Ladder.
            LoadLadder(Path.GetDirectoryName(circuitsFile) ?? "", roster);
            // The Borrowed Road after it (CampaignState.Road): shut until the Library opens, absent without campaign/road.txt.
            LoadRoad(Path.GetDirectoryName(circuitsFile) ?? "", roster);
            // Gus's Time Capsule after it (CampaignState.Capsule): shut until the Library opens and a box ships, absent without campaign/capsules.txt.
            LoadCapsules(Path.GetDirectoryName(circuitsFile) ?? "", roster);
            // Gus's Scorebook (CampaignState.Career): campaign/accomplishments.txt, before the save (its load back-fills and settles).
            LoadCareer(Path.GetDirectoryName(circuitsFile) ?? "");
            Scouting = Scouting.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", "scouting.txt"));
            Advice = WallAdvice.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", "wall-advice.txt"));
            TossAdvice = WallAdvice.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", "toss-advice.txt"));
            Texts = CardTexts.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", CardTexts.File), cards);
            LibraryAdvice = WallAdvice.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", Library.AdviceFile));
            // The peak builds' ratings (No Limits) merge over the field's.
            _ratings = DeckRatings.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", DeckRatings.FileName),
                Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", DeckRatings.PeakFileName));
            Matchups = Matchups.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", Matchups.FileName));
            Shop = printings != null ? new PackCatalog(printings, cards) : null;
            Imports = ImportShelf.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", "ocg-imports.txt"), cards);
            _roster = roster.ToList();
            Featured = FeaturedShelves.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", FeaturedShelves.FileName));
            Voice = ShopVoice.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", ShopVoice.FileName));
            Voice.CardName = code => cards.Get(code)?.Name ?? code.ToString();
            // The week at Gus's (CampaignState.Calendar): campaign/calendar.txt, checked against the circuits and the Library.
            LoadCalendar(Path.GetDirectoryName(circuitsFile) ?? "");
            // Gus's Weekend Cup (CampaignState.Weekend): campaign/weekend.txt after the calendar; its problems turn off only the cup.
            LoadWeekend(Path.GetDirectoryName(circuitsFile) ?? "");
            // The Album's covers (JAK-41: campaign/covers.txt; a missing file draws Gus's Old Album only).
            Covers = CoverCatalog.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", CoverCatalog.FileName));
            // The Album's themed spreads (JAK-44: campaign/spreads.txt; a missing file shows no Spreads shelf).
            Spreads = SpreadCatalog.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", SpreadCatalog.FileName));
            NoPass = BanPasses.LoadNoPass(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", "no-pass.txt"), cards);
            // Card unlocks (rivals' gifts, bonds, Gus's bounties, set completion); this also names the set posters.
            Unlocks = new CardUnlocks(cards, printings, Circuits, roster, NoPass, name => _library.Contains(name) ? _library.Load(name) : null, Shop,
                BountyBoard.Load(Path.Combine(Path.GetDirectoryName(circuitsFile) ?? "", BountyBoard.FileName)), Guests, Library);
                StartupLog.Split("campaign: data files"); // JAK-198
            // The duel secrets' facts (CampaignState.Secrets): after Unlocks, before the save.
            BindSecrets();
            _dataFolder = Path.GetDirectoryName(circuitsFile) ?? "";
            LoadSave();
        }

        /// <summary>The campaign data's folder (circuits.txt's), for the Back Alley's files.</summary>
        private readonly string _dataFolder;
        private bool _alleyLoaded;

        /// <summary>
        /// The save at <see cref="SavePath"/> loaded as a launch loads it: its migrations (the key moves, the Champion's Circuit's),
        /// the Ban Pass refund and the Library's opening saved, the card unlocks' catch-up, the Back Alley (its data the first
        /// time) and a duel left live settled as a loss. The constructor and <see cref="DebugLoadSave"/> both load through it.
        /// </summary>
        private void LoadSave()
        {
            Profile = Profile.Load(SavePath);
            StartupLog.Split("campaign: save read (Profile.Load)"); // JAK-198
            WireCollection(Profile);
            // Saves count circuits by position: move their wins if circuits were added in between since.
            if (Profile != null) Circuits.Migrate(Profile);
            // Ban Pass slots bought when they were sold came back as DP at load: keep that.
            if (Profile?.PassRefund > 0) Save();
            // A champion's save from before the Library: it opens now (the story's "library" scene plays on the campaign screen).
            if (Profile != null && Library.Open(Profile, Circuits)) Save();
            CatchUpUnlocks();
            // The Back Alley (CampaignState.Alley.cs): its tables, the Alley list, and a save left mid-duel settled as a loss.
            // (It reads the save's story queue back too, so it comes before anything that queues a scene.)
            if (!_alleyLoaded) { InitAlley(_dataFolder); _alleyLoaded = true; }
            else AfterAlleyLoad();
            // An old save's Scorebook: its milestones already met, paid once (CampaignState.Career), after the queue is read back.
            CatchUpCareer();
            // Any other campaign duel left mid-way settles as a loss too (CampaignState.LiveDuel.cs).
            AfterLiveLoad();
            // The week at Gus's: an old save's first day, today's Pick, a day that's due (CampaignState.Calendar).
            CalendarAfterLoad();
        }

        // ---- Card unlocks -------------------------------------------------------------------------------

        /// <summary>Card unlocks (see <see cref="CardUnlocks"/>): what a result, a set or a Recipe pays.</summary>
        public CardUnlocks Unlocks { get; }

        /// <summary>Every grant paid, held or offered, as it happens (the QA stand-in logs them).</summary>
        public event Action<Grant>? Granted;

        /// <summary>
        /// What an old save was paid when it loaded (<see cref="CardUnlocks.CatchUp"/>): "Gus kept these for you: ..." for
        /// the campaign screen to show once; "" when nothing.
        /// </summary>
        public string CatchUpNote = "";

        /// <summary>The grants as one status line ("" when there are none).</summary>
        public static string GrantsLine(IEnumerable<Grant> grants) => string.Join("  ·  ", grants.Select(g => g.Text));

        private List<Grant> Announce(List<Grant> grants)
        {
            foreach (var g in grants) Granted?.Invoke(g);
            return grants;
        }

        /// <summary>A save from before card unlocks: the gifts it already earned, once, then saved.</summary>
        private void CatchUpUnlocks()
        {
            if (Profile == null || Profile.UnlocksCaughtUp) return;
            var grants = Announce(Unlocks.CatchUp(Profile));
            Save();
            if (grants.Count > 0) CatchUpNote = "Gus kept these for you: " + GrantsLine(grants);
        }

        /// <summary>
        /// A campaign result's unlocks (call after the result is recorded, before saving): <paramref name="band"/> is the
        /// circuit's band for a one-on-one circuit duel, "" otherwise. The grants are on <see cref="DuelReward.Grants"/> too.
        /// <paramref name="career"/> (with the duel's <paramref name="stats"/>, null for a duel without them) counts the duel in
        /// Gus's Scorebook once, after the unlocks and stamps (<see cref="Accomplishments.AfterDuel"/>); its result is
        /// <see cref="LastCareer"/> until a results screen takes it. Without one the last count is forgotten.
        /// <paramref name="dayEvent"/> is the calendar event the duel belongs to (CalendarEvents.ForTag/ForCup/ForRound/ForBracket;
        /// null: a single duel): with a context, the day's time is spent first (the Scorebook sees today's count) and the day
        /// turns last, if due, before the caller's save (<see cref="TurnLine"/>; docs/dev/CALENDAR-SPEC-2026-12-01.md 9.2).
        /// </summary>
        public List<Grant> AfterDuel(DuelReward reward, string band, DuelTally? tally, bool loaner, bool tag,
            Ygo.Engine.Campaign.DuelContext? career = null, DuelStats? stats = null, string? dayEvent = null)
        {
            if (Profile == null) return new List<Grant>();
            int oldDay = Calendar?.Day ?? 0;
            bool counted = career != null && Calendar?.Count(career.End, dayEvent) == true;
            if (counted) CalendarCounted(career!, dayEvent);
            LastAfterDuel = (reward, tally);
            var grants = Announce(Unlocks.AfterDuel(Profile, reward, band, tally, loaner, tag));
            // A stamp met by the duel (its gifts, its drops): one results row (LINES 2.3), on every results screen through the
            // reward's grants (display only: no card, no event, never announced as a card grant).
            int stamps = CheckStamps().Count;
            if (stamps > 0) reward.Grants.Add(new Grant { Kind = GrantKind.BountyToken, Character = StampRowCharacter, Text = StampResultsRow(stamps) });
            if (career != null) DebugLastContext = career;
            // (With the running calendar: Stage 2's challenges are checked and settled after today's count.)
            KeepCareer(career != null ? Career.AfterDuel(Profile, stats, career, Calendar) : null, reward);
            _finisherEcho = FinisherEcho(stats, career);
            // Last: the day turns when its time is spent and no event holds it (DayStarted writes the new day's Pick), only on a
            // result that counted: a concession never moves the clock, even when it ends a hold (a past-due day turns at the next
            // counted result, at Close up or at load).
            var heldBefore = HeldChallenges(); // (read only: what the turn may drop, for the results' note)
            TurnLine = counted && Calendar?.TurnIfDue() == true ? Calendar!.TurnText(oldDay) : null;
            NoteTurnForfeits(heldBefore, TurnLine != null);
            _turnReward = reward;
            _turnShown = false;
            // The Weekend Cup opened by this result on its Saturday: its scene queued (CampaignState.Weekend).
            CupAfterResult();
            return grants;
        }

        /// <summary>
        /// Set completion after the collection grew (packs, structure decks, trades, the used market): saves; the grants' line,
        /// with the Album stamp clause when a stamp was met (ALBUM-NEXT-DESIGN 2.2 "Told": "…and a new Album stamp.").
        /// </summary>
        public string CheckSets()
        {
            if (Profile == null) return "";
            var grants = Announce(Unlocks.CheckSets(Profile));
            if (grants.Count > 0) Save();
            return WithStampClause(GrantsLine(grants), CheckStamps().Count);
        }

        /// <summary>What's held and can be paid now (a Recipe set, the campaign screen opened): saves; the grants' line.</summary>
        public string PayOwed()
        {
            if (Profile == null) return "";
            var grants = Announce(Unlocks.PayOwed(Profile));
            grants.AddRange(Announce(Unlocks.CheckSets(Profile)));
            if (grants.Count > 0) Save();
            return WithStampClause(GrantsLine(grants), CheckStamps().Count);
        }

        // ---- The Album's stamps and covers (JAK-41) ----------------------------------------------------------------------

        /// <summary>The Album's covers (campaign/covers.txt).</summary>
        public CoverCatalog Covers { get; private set; } = CoverCatalog.Empty;

        /// <summary>Today's date for a stamp (a check can set its own).</summary>
        public static Func<DateTime> Today = () => DateTime.Today;

        /// <summary>
        /// Records the Album stamps the cheap measures now meet (cards, sets, slabs, Gem Mint, Gus's ten: AlbumStamps.Check
        /// with no index), saving when any was; the ids recorded. Called wherever set completion is checked and after every
        /// duel result. Moves no DP and writes no ledger line.
        /// </summary>
        public IReadOnlyList<string> CheckStamps()
        {
            if (Profile == null || Shop == null) return Array.Empty<string>();
            // No index here: the spreads' own stamps wait for the Album's (CheckAlbumStamps); spread-1 / spreads-6 count what's recorded.
            // With the context, a spread whose opens: now hold is kept open (marked) even while the Album is closed.
            var ids = AlbumStamps.Check(Profile, null, Shop, Today(), Unlocks, Spreads, SpreadContextFor(null));
            // A progress-only save (the backup isn't rotated mid-result): the caller's own save follows.
            if (ids.Count > 0) { SaveProgress(); StampsChecked?.Invoke(ids.Count); }
            return ids;
        }

        /// <summary>The Album's themed spreads (campaign/spreads.txt; JAK-44).</summary>
        public SpreadCatalog Spreads { get; private set; } = SpreadCatalog.Empty;

        /// <summary>A character's display name from the roster (its id when unknown).</summary>
        public string CharacterName(string id) => _roster.FirstOrDefault(p => p.Id == id)?.Name ?? id;

        /// <summary>
        /// Everything the spread rules need beside the profile and the index (JAK-44): the level, the shop's year, the Library,
        /// the starter deck's cards (its copies' codes), signatures from the rival data, who you've met and beaten, what a
        /// pack on sale has (the index's shelves), the scenes seen. Null before a campaign.
        /// </summary>
        public SpreadContext? SpreadContextFor(AlbumIndex? index)
        {
            if (Profile == null) return null;
            var profile = Profile;
            // Met: anyone in a match of a circuit you've unlocked (the circuits' own rule for "met"), or beaten anywhere.
            var met = new HashSet<string>(Circuits.All.Where((c, ci) => Circuits.IsUnlocked(ci, profile)).SelectMany(c => c.Matches).Select(m => m.Character.Id));
            return new SpreadContext
            {
                Level = profile.Level,
                ShopYear = ShopYear,
                LibraryOpen = profile.LibraryOpen,
                RoadOpen = AlbumRoad.IsOpen(profile),
                StarterCodes = StarterCodes(profile),
                SignatureOf = id => Unlocks.SignatureOf(id),
                RivalMet = id => met.Contains(id) || profile.HasBeaten(id),
                RivalBeaten = id => profile.HasBeaten(id),
                OnSale = code => index != null && index.OnSale(code),
                ScenesSeen = profile.Seen,
                Cards = _cards,
                NameOf = CharacterName,
            };
        }

        /// <summary>
        /// The starter deck's cards (base codes) for the spreads' starter rule, from the shipped starter decks only (never the
        /// player's own decks: a card added to the campaign deck later isn't "from your starter deck"). A save doesn't record
        /// which starter it began with, so the starter is the shipped deck (<see cref="StarterDeck.Deck"/> or its Historic
        /// edition) whose distinct cards most overlap the copies that came with the starter (<see cref="CopySource.Starter"/>),
        /// when at least half of its cards do. No such deck (an old or edited save, a modded starter): the starter copies'
        /// own codes (Match's fallback).
        /// </summary>
        private HashSet<uint> StarterCodes(Profile profile)
        {
            // Worked out once per save and starter copy count (the cheap stamp checks ask after every duel and shop action).
            int key = profile.Collection.All.Count(c => c.Source == CopySource.Starter);
            if (_starterFor == profile && _starterKey == key && _starterCodes != null) return _starterCodes;
            _starterFor = profile;
            _starterKey = key;
            return _starterCodes = WorkOutStarterCodes(profile);
        }

        private Profile? _starterFor;
        private int _starterKey = -1;
        private HashSet<uint>? _starterCodes;

        private HashSet<uint> WorkOutStarterCodes(Profile profile)
        {
            var given = new HashSet<uint>(profile.Collection.All.Where(c => c.Source == CopySource.Starter).Select(c => c.Code));
            HashSet<uint>? best = null;
            int bestHits = 0;
            foreach (var name in Starters.SelectMany(s => new[] { s.Deck, s.HistoricDeck }).Where(n => n.Length > 0).Distinct())
            {
                if (!_library.Contains(name)) continue;
                var deck = _library.Load(name);
                var cards = new HashSet<uint>(deck.Main.Concat(deck.Extra).Concat(deck.Side).Select(code => Banlist.BaseCode(code, _cards)));
                int hits = cards.Count(given.Contains);
                if (cards.Count > 0 && hits * 2 >= cards.Count && hits > bestHits) { best = cards; bestHits = hits; }
            }
            return best ?? given;
        }

        /// <summary>
        /// The Album's stamp check with its index (JAK-44): the spreads first (newly open ones kept open, finished ones stamped),
        /// then every bookplate stamp, master sets and spread-1 / spreads-6 included. <paramref name="ctx"/> null: no spreads
        /// checked (the bookplate's count still reads the recorded ones). The bookplate ids recorded.
        /// </summary>
        public IReadOnlyList<string> CheckAlbumStamps(AlbumIndex? index, SpreadContext? ctx)
        {
            if (Profile == null || Shop == null) return Array.Empty<string>();
            var ids = AlbumStamps.Check(Profile, index, Shop, Today(), Unlocks, Spreads, ctx);
            if (ids.Count > 0) StampsChecked?.Invoke(ids.Count);
            return ids;
        }

        /// <summary>Raised with how many stamps were just recorded (the campaign header redraws its Album button's mark).</summary>
        public event Action<int>? StampsChecked;

        /// <summary>Stamps recorded and not yet landed on the bookplate (the Album button's mark while any wait).</summary>
        public int StampsWaiting => Profile == null ? 0 : AlbumStamps.Waiting(Profile).Count;

        /// <summary>LINES 2.3: "…and a new Album stamp." / "…and {n} new Album stamps.", appended to a status line.</summary>
        public static string StampClause(int n) => n <= 0 ? "" : n == 1 ? "…and a new Album stamp." : $"…and {n} new Album stamps.";

        /// <summary>A status line with the stamp clause after it ("" stays "" with no stamp).</summary>
        public static string WithStampClause(string line, int stamps) =>
            stamps <= 0 ? line : line.Length == 0 ? StampClause(stamps) : $"{line}  ·  {StampClause(stamps)}";

        /// <summary>The results row's marker: a display-only grant that no story batch, queue or save ever carries.</summary>
        public const string StampRowCharacter = "album-stamp-row";

        /// <summary>A result's grants without the stamp row (what a story batch and the saved queue may carry).</summary>
        public static IReadOnlyList<Grant> WithoutStampRow(IEnumerable<Grant> grants) => grants.Where(g => g.Character != StampRowCharacter).ToList();

        /// <summary>LINES 2.3, the duel results row: "A new stamp waits in your Album." / "{n} new stamps wait in your Album."</summary>
        public static string StampResultsRow(int n) => n == 1 ? "A new stamp waits in your Album." : $"{n} new stamps wait in your Album.";

        /// <summary>
        /// The bond 3 trade: <paramref name="give"/> for <paramref name="take"/> (a copy a saved deck needs is refused), then
        /// sets checked and saved. The grants (the trade first), or null with the reason in <paramref name="refused"/>.
        /// </summary>
        public List<Grant>? BondTrade(string id, uint take, CardCopy give, out string? refused)
        {
            refused = "no campaign";
            if (Profile == null) return null;
            var trade = Unlocks.Trade(Profile, id, take, give, NeededByDecks, out refused);
            if (trade == null) return null;
            var grants = new List<Grant> { trade };
            grants.AddRange(Unlocks.CheckSets(Profile));
            Save();
            return Announce(grants);
        }

        /// <summary>
        /// A loaded or new save's collection hooked up to the game's data: its value floors (<see cref="Collection.CommonestOf"/>),
        /// and the text timeline and printings its new copies are stamped by (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 4.1-4.3:
        /// <see cref="Collection.Texts"/>, <see cref="Collection.Printings"/>), which Assign and the 4th-copy rule tell texts apart by.
        /// </summary>
        private void WireCollection(Profile? profile)
        {
            if (profile == null) return;
            profile.Collection.CommonestOf = Commonest;
            profile.Collection.Texts = Texts;
            profile.Collection.Printings = _printings;
        }

        /// <summary>A card's commonest printing (base code): its value floor.</summary>
        private Rarity Commonest(uint code) => _printings?.Commonest(code, _cards.Get(code)?.Alias ?? 0) ?? Rarity.Common;

        /// <summary>
        /// How many copies of a card your saved decks need at most (main, extra and side, partner edits included): the
        /// Grading Desk and the Sell desk won't take a copy that leaves one short.
        /// </summary>
        public int NeededByDecks(uint baseCode)
        {
            int most = 0;
            foreach (var name in _library.CampaignNames)
            {
                if (IsLoanerDeck(name)) continue;
                var deck = _library.Load(name);
                most = Math.Max(most, deck.Main.Concat(deck.Extra).Concat(deck.Side).Count(c => Banlist.BaseCode(c, _cards) == baseCode));
            }
            return most;
        }

        /// <summary>Your saved campaign decks (not loaners), loaded once: what <see cref="NeededByDecks"/> reads, and the decks' picks.</summary>
        public List<Deck> SavedDecks()
        {
            var decks = new List<Deck>();
            foreach (var name in _library.CampaignNames)
            {
                if (IsLoanerDeck(name)) continue;
                var deck = _library.Load(name);
                deck.Name = name;
                decks.Add(deck);
            }
            return decks;
        }

        /// <summary>
        /// <see cref="NeededByDecks"/> for every card at once, from one load of each deck (Sell spares and the long copy lists:
        /// NeededByDecks loads every deck per call).
        /// </summary>
        public Func<uint, int> NeededByDecksNow(IReadOnlyList<Deck>? decks = null)
        {
            var most = new Dictionary<uint, int>();
            foreach (var deck in decks ?? SavedDecks())
                foreach (var g in deck.Main.Concat(deck.Extra).Concat(deck.Side).GroupBy(c => Banlist.BaseCode(c, _cards)))
                    most[g.Key] = Math.Max(most.TryGetValue(g.Key, out var n) ? n : 0, g.Count());
            return code => most.TryGetValue(code, out var n) ? n : 0;
        }

        /// <summary>
        /// What Sell spares would sell now (docs/dev/KEEP-COPIES-SPEC-2026-11-28.md section 3): <see cref="Collection.Spares"/>
        /// with what your saved decks need and every copy they pick (<see cref="CopyPins.PinnedIds"/>), and, per picked copy, the
        /// decks that pick it (the Sell tabs' "picked in" tags). Computed on a redraw, never per frame.
        /// </summary>
        public (List<CardCopy> spares, Func<uint, int> needed, Dictionary<int, List<string>> pickedIn) SparesNow()
        {
            SparesNowCalls++;
            var decks = SavedDecks();
            var needed = NeededByDecksNow(decks);
            var pickedIn = new Dictionary<int, List<string>>();
            foreach (var deck in decks)
                foreach (var id in CopyPins.Read(deck).Values.Distinct())
                {
                    if (!pickedIn.TryGetValue(id, out var names)) pickedIn[id] = names = new List<string>();
                    names.Add(DeckTitle(deck.Name));
                }
            var spares = Profile?.Collection.Spares(needed, CopyPins.PinnedIds(decks)) ?? new List<CardCopy>();
            return (spares, needed, pickedIn);
        }

        /// <summary>How many times <see cref="SparesNow"/> ran (for the checks: never on every key).</summary>
        public int SparesNowCalls { get; private set; }

        /// <summary>Every saved deck that plays a card (for the desks' warnings).</summary>
        public List<string> DecksUsing(uint baseCode) =>
            _library.CampaignNames.Where(n => !IsLoanerDeck(n) && _library.Load(n).Main.Concat(_library.Load(n).Extra).Any(c => Banlist.BaseCode(c, _cards) == baseCode)).ToList();

        private List<uint>? _marketPool;

        /// <summary>The cards the used market deals in: every card the campaign's duelists play (base codes).</summary>
        public IReadOnlyList<uint> MarketPool => _marketPool ??= RecipeBook.All(Circuits).Select(r => r.Deck)
            .Where(_library.Contains).SelectMany(d => { var deck = _library.Load(d); return deck.Main.Concat(deck.Extra); })
            .Select(c => Banlist.BaseCode(c, _cards)).Distinct().OrderBy(c => c).ToList();

        /// <summary>The used market's listings now.</summary>
        public List<Listing> MarketListings() =>
            Profile == null || _printings == null ? new List<Listing>() : UsedMarket.Listings(Profile, MarketPool, ShopYear, _printings, _cards);

        /// <summary>Starts a new campaign with a starter deck: its cards are your collection, the deck your first campaign deck.</summary>
        public void Start(StarterDeck starter, bool eraLimited = false)
        {
            // Under Historic Rules a classic starter comes in its 2011 edition, so it's legal at the first list.
            var source = eraLimited && starter.HistoricDeck.Length > 0 && _library.Contains(starter.HistoricDeck) ? starter.HistoricDeck : starter.Deck;
            var deck = _library.Contains(source) ? _library.Load(source) : new Deck();
            deck.Name = source == starter.Deck ? starter.Title : $"{starter.Title} (2011)";
            deck.Campaign = true;
            while (_library.Contains(deck.Name) && !_library.IsCampaign(deck.Name)) deck.Name += " (campaign)";
            _library.Save(deck);
            // A new game starts with no story queued and no notice: the last run's never play here (CampaignState.Alley).
            _storyQueue.Clear();
            _storyInHand.Clear();
            AlleyNotice = "";
            PendingUnlocks.Clear();
            LastAfterDuel = null;
            ForgetCareer();
            Profile = Profile.New(deck, _cards, _printings, Texts);
            WireCollection(Profile);
            Profile.EraLimited = eraLimited;
            Circuits.Migrate(Profile);
            CalendarAfterStart(); // day 0's Pick (CampaignState.Calendar)
            Save();
        }

        /// <summary>Starts over: the save is kept as a dated backup next to it, and the next screen picks a starter deck.</summary>
        public void StartOver()
        {
            if (File.Exists(SavePath))
                File.Copy(SavePath, Path.Combine(Path.GetDirectoryName(SavePath)!, $"profile-{DateTime.Now:yyyyMMdd-HHmmss}.txt"), overwrite: true);
            if (File.Exists(SavePath)) File.Delete(SavePath);
            Profile = null;
            _calendar = null; // the next save's calendar is built for it (CampaignState.Calendar)
            TurnLine = null;
            // The old run's queued story and notice go with it (cleared as they are: there's no save to write now).
            _storyQueue.Clear();
            _storyInHand.Clear();
            AlleyNotice = "";
            PendingUnlocks.Clear();
            LastAfterDuel = null;
            ForgetCareer();
            _cupNews.Clear(); // (the old run's cup lines: CampaignState.Weekend)
            _cupLeftMatch = -1;
        }

        /// <summary>New Game+: circuits from the start, keeping everything earned (the Recipe Book's unlocks too: Circuits.KeepRecipes).</summary>
        public void NewGamePlus()
        {
            Profile?.NewGamePlus(Circuits);
            // The day carries on; a cup event no longer in progress stops holding it (CALENDAR-SPEC 3.8).
            Calendar?.AfterNewGamePlus();
            Save();
        }

        /// <summary>A champion lap (JAK-31): New Game+ after the Tier 0 Gauntlet was cleared once in this save.</summary>
        public bool ChampionLap => Profile != null && Circuits.IsChampionLap(Profile);

        /// <summary>
        /// For checks: <paramref name="file"/> (a copy of a real save) put in this campaign's save slot and loaded the way a
        /// launch loads it (<see cref="LoadSave"/>). The source is only read; the caller makes sure the slot is a scratch folder's.
        /// </summary>
        /// <returns>Whether a save loaded (false: the copy isn't a save).</returns>
        public bool DebugLoadSave(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath)!);
            File.Copy(file, SavePath, overwrite: true);
            LoadSave();
            return Profile != null;
        }

        public void Save()
        {
            if (Profile == null) return;
            try { Profile.Save(SavePath); }
            catch (IOException ex) { Debug.LogWarning($"Could not save the campaign: {ex.Message}"); }
        }

        /// <summary>A deck's name to show: its #title, else the file name in words ("stall-burn" is "Stall Burn").</summary>
        public string DeckTitle(string deck)
        {
            if (MyRecipes.IsMine(deck)) return MyRecipes.NameOf(deck); // one of your own recipes (CampaignState.MyRecipes)
            if (deck.StartsWith("capsule:", StringComparison.Ordinal)) return CapsuleDeckTitle(deck); // Gus's Time Capsule (CampaignState.Capsule)
            if (Alley.IsAlleyDeck(deck)) return AlleyDeckTitle(deck);
            if (Ygo.Engine.Campaign.Loaners.IsLoaner(deck)) return $"{DeckTitle(Ygo.Engine.Campaign.Loaners.RecipeOf(deck))} (loaner)";
            var title = _library.Contains(deck) ? _library.Load(deck).Note("title") : "";
            return title.Length > 0 ? title : SlugTitle(deck);
        }

        /// <summary>
        /// A deck's name as a duelist says it in a story line: its title without a copy's suffix ("Mekk-Knight Invoked
        /// Evolved (new)" is "Mekk-Knight Invoked Evolved", "Warriors (2)" is "Warriors").
        /// </summary>
        public string SpokenTitle(string deck) =>
            System.Text.RegularExpressions.Regex.Replace(DeckTitle(deck), @"\s*\((\d+|new|copy|campaign|loaner|custom loaner( \d+)?|recipe( \d+)?)\)$", "");

        /// <summary>A file slug ("stall-burn") in words ("Stall Burn"); a name you gave a deck ("Mekk-Knight Invoked (new)") stays as it is.</summary>
        public static string SlugTitle(string deck)
        {
            return deck.All(c => char.IsLower(c) || char.IsDigit(c) || c == '-')
                ? string.Join(" ", deck.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w.Substring(1)))
                : deck;
        }

        /// <summary>
        /// The ban list your team answers to at a circuit: its era's list in era-limited play, none otherwise (null; also
        /// when the list isn't installed). The CPUs never answer to one: they play their decks as they were built. In a champion
        /// lap every circuit answers to the last circuit's list (the Gauntlet's, as the Ladder does: JAK-31 decision 5).
        /// </summary>
        public Banlist? ListFor(int circuit) =>
            (DebugListsApply ?? Profile?.EraLimited == true) ? CircuitList(ChampionLap && circuit >= 0 ? LadderRulesCircuit : circuit) : null;

        /// <summary>For automated checks: the lists apply (true) or don't (false) whatever the mode; null follows the mode.</summary>
        public bool? DebugListsApply;

        /// <summary>The list a circuit's era played under (circuits.txt), whatever the campaign's mode.</summary>
        public Banlist? CircuitList(int circuit) =>
            circuit >= 0 && circuit < Circuits.All.Count && Circuits.All[circuit].Banlist.Length > 0
                ? _banlists.FirstOrDefault(b => b.Name == Circuits.All[circuit].Banlist) : null;

        /// <summary>Cards a Ban Pass can never cover (campaign/no-pass.txt).</summary>
        public HashSet<uint> NoPass { get; } = new HashSet<uint>();

        /// <summary>How many Ban Passes a deck may use now (3, plus one per Advanced / Expert band cleared).</summary>
        public int PassAllowance => Profile == null ? BanPasses.Starting : BanPasses.Allowance(Circuits, Profile);

        /// <summary>
        /// The rules your deck answers to at a circuit: its list in era-limited play (see <see cref="ListFor"/>), the
        /// format's card pool in era-limited play, your Ban Passes, and its texts (<see cref="CircuitTexts"/>, either mode).
        /// </summary>
        public FormatRules Rules(int circuit)
        {
            var list = ListFor(circuit);
            return new FormatRules
            {
                List = list, Passes = PassAllowance,
                Pool = Profile?.EraLimited == true ? DeckRules.FormatEnd(list ?? Banlist.None, _banlists) : "",
                Texts = CircuitTexts(circuit),
            };
        }

        /// <summary>
        /// The texts a circuit's tables play (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 5.1): its era's list in both modes
        /// (texts are rules, not restrictions: F2), else the end of its era (the Beginner band has no list); today's texts
        /// for no circuit. Tag Cups and guests play their circuit's. In an era-limited champion lap every circuit plays the
        /// Gauntlet's texts, as it answers to its list (<see cref="ListFor"/>; owner, 2026-11-30, as the Champion's Ladder does).
        /// </summary>
        public TextRules CircuitTexts(int circuit)
        {
            if (circuit < 0 || circuit >= Circuits.All.Count) return TextRules.Today;
            if ((DebugListsApply ?? Profile?.EraLimited == true) && ChampionLap) circuit = LadderRulesCircuit;
            return TextRules.ForList(CircuitList(circuit), _banlists, "", Circuits.All[circuit].Era);
        }

        /// <summary>
        /// The versus screen's note when slots of your deck that ask for originals play current text here (spec 5.5, D3: a
        /// note, not a refusal), else "". The same mapping the duel's start makes (<see cref="PlayTexts.ForTable"/> over
        /// <see cref="Collection.Assign"/>'s copies): an original past its errata at this table, or one you don't own enough
        /// original copies of (<see cref="CollectionRules.TextShortfalls"/>, named again after the list). In a tag duel,
        /// <paramref name="partnerDeck"/> (the deck your partner brings) adds its cards when it is one of yours
        /// (<see cref="PlaysYourTexts"/>).
        /// </summary>
        public string TextsLine(Deck deck, FormatRules rules, string partnerDeck = "") => TextsLine(deck, rules.Texts, Profile?.Collection, partnerDeck);

        /// <summary>The versus line for a deck at a table's texts, played from <paramref name="owned"/>'s copies (null: as written, no collection).</summary>
        public string TextsLine(Deck deck, TextRules texts, Collection? owned, string partnerDeck = "")
        {
            var down = new List<uint>();
            var byList = new List<uint>();
            var shortOf = new List<uint>();
            void Map(Deck d, bool yours)
            {
                // Your deck honours its copy picks (#pins); your deck in a partner's hands doesn't (pins are your seat's only).
                PlayTexts.ForTable(d, owned?.Assign(d, _cards, usePins: yours), texts, Texts, _cards, out var played);
                down.AddRange(played.Where(c => !down.Contains(c)));
                // The cards the table itself plays as current text (owning every copy wouldn't help).
                PlayTexts.ForTable(d, null, texts, Texts, _cards, out var listed);
                byList.AddRange(listed.Where(c => !byList.Contains(c)));
                if (owned != null)
                    shortOf.AddRange(CollectionRules.TextShortfalls(d, owned, Texts, _cards).Select(p => p.Code).Where(c => !shortOf.Contains(c)));
            }
            Map(deck, yours: true);
            if (PlaysYourTexts(partnerDeck)) Map(_library.Load(partnerDeck), yours: false);
            if (down.Count == 0) return "";
            string Names(IEnumerable<uint> codes) => string.Join(", ", codes.Select(c => _cards.Get(c)?.Name ?? c.ToString()));
            var line = down.Count == 1 ? $"1 card plays its current text here: {Names(down)}." : $"{down.Count} cards play their current text here: {Names(down)}.";
            // Those whose original would play here but you're short of original copies of: say why.
            var shortHere = down.Where(c => shortOf.Contains(c) && !byList.Contains(c)).ToList();
            if (shortHere.Count > 0) line += $" You own too few original copies of {Names(shortHere)}.";
            return line;
        }

        /// <summary>A Library cup's rules: its list and pool whatever the mode, and 5 Ban Passes.</summary>
        public FormatRules CupRules(int cup) => Library.Rules(cup, _banlists);

        /// <summary>An "Every Era" final round's rules: its cup's list and pool, no Ban Passes.</summary>
        public FormatRules RoundRules(int round) => Library.RoundRules(round, _banlists);

        /// <summary>A circuit's ban list as it applies to this deck, with the deck's Ban Passes.</summary>
        public Banlist ListForDeck(Deck deck, int circuit) => ListForDeck(deck, Rules(circuit));

        public Banlist ListForDeck(Deck deck, FormatRules rules) =>
            BanPasses.For(deck, rules.List ?? Banlist.None, rules.Passes, NoPass, _cards);

        /// <summary>
        /// Problems that stop a deck from being used in the campaign: deck rules, the circuit's ban list (when
        /// <paramref name="circuit"/> is given), and cards you don't own.
        /// </summary>
        public List<DeckProblem> Problems(Deck deck, int circuit = -1) => Problems(deck, Rules(circuit));

        /// <summary>The same under a set of rules (a Library cup's): its list, its pool, and cards you don't own.</summary>
        public List<DeckProblem> Problems(Deck deck, FormatRules rules)
        {
            // The ban list as it applies to this deck: its Ban Passes let some cards past it.
            var list = ListForDeck(deck, rules);
            var problems = DeckRules.Validate(deck, list, _cards);
            if (Profile != null) problems.AddRange(CollectionRules.Validate(deck, CollectionFor(deck), _cards));
            // A format's pool (era-limited play, a Library cup) keeps out cards that weren't released yet.
            if (rules.Pool.Length > 0) problems.AddRange(DeckRules.Releases(deck, list, rules.Pool, _printings, _cards));
            return problems;
        }

        /// <summary>Ban Passes a deck uses under a cup's list (a Format Master stamp needs none).</summary>
        public int PassesUsed(Deck deck, FormatRules rules) => BanPasses.Used(deck, rules.List ?? Banlist.None, _cards, NoPass);

        /// <summary>Whether a card is in a pool ("" = any).</summary>
        public bool InPool(uint code, string pool) => DeckRules.Released(code, pool, _printings, _cards);

        /// <summary>
        /// Where to get a card (base code): the first Card Shop set on sale that has it, a set that goes on sale later, or
        /// a Card Token at the Card Trader.
        /// </summary>
        public string WhereToGet(uint baseCode)
        {
            int year = Profile == null ? 2005 : Circuits.ShopYear(Profile);
            var sets = Shop?.Sets.Where(s => s.Pool.Values.Any(p => p.Contains(baseCode))).ToList() ?? new List<PackSet>();
            var now = sets.FirstOrDefault(s => int.TryParse(s.Year, out var y) && y <= year);
            int cost = CardTrader.Cost(baseCode, _printings, _cards);
            var tokens = $"{cost} Card Token{(cost == 1 ? "" : "s")}";
            if (now != null) return $"in {now.Info.Name} ({now.Price} DP a pack), or {tokens}";
            var later = sets.FirstOrDefault();
            return later != null ? $"in {later.Info.Name} (on sale from {later.Year}), or {tokens}" : $"{tokens} at the Card Trader";
        }

        /// <summary>Your best copy of a card, for foils.</summary>
        public Rarity? Owned(uint baseCode) => Profile?.Collection.Best(baseCode);

        /// <summary>The OCG import packs on sale: from the Expert band on, never in era-limited play.</summary>
        public IReadOnlyList<PackSet> ImportPackSets() =>
            Profile != null && ImportShelf.IsOpen(Profile, Circuits) ? Imports.Packs : (IReadOnlyList<PackSet>)Array.Empty<PackSet>();

        public int OwnedFromSet(PackSet set) =>
            Profile == null ? 0 : set.Pool.Values.SelectMany(c => c).Distinct().Count(Profile.Collection.Owns);

        public PrintingIndex? Printings => _printings;
        public int ShopYear => Profile == null ? 2005 : Circuits.ShopYear(Profile);

        // ---- Decks you don't own: loaners and recipe packs ----------------------------------------------------

        /// <summary>The unlocked recipes you can borrow, as loaner deck names ("loaner:tearlaments"), in campaign order.</summary>
        public List<string> LoanerDecks() => Profile == null ? new List<string>()
            : RecipeBook.Unlocked(Circuits, Profile).Select(r => r.Deck).Concat(LibraryRecipes()).Where(_library.Contains).Distinct()
                .Select(Ygo.Engine.Campaign.Loaners.NameFor).ToList();

        /// <summary>The Library decks you've beaten (Hollis's Machine Re-Volt, Pepe's Performapal...), lent like any recipe.</summary>
        private IEnumerable<string> LibraryRecipes() =>
            Enumerable.Range(0, Library.Cups.Count).SelectMany(c => Enumerable.Range(0, Library.Cups[c].Matches.Count)
                .Where(m => Library.HasWon(Profile!, c, m)).Select(m => Library.Cups[c].Matches[m].Deck));

        /// <summary>The newest circuit you've opened (where you'd take a deck now).</summary>
        public int CurrentCircuit => Profile == null ? 0 : Math.Max(0, Enumerable.Range(0, Circuits.All.Count).LastOrDefault(i => Circuits.IsUnlocked(i, Profile)));

        /// <summary>What a circuit's ban list changes in a loaner ("Removed Pot of Prosperity (Forbidden)", "Added ...").</summary>
        public List<string> LoanerChanges(string recipeDeck, int circuit) => LoanerChanges(recipeDeck, Rules(circuit));

        public List<string> LoanerChanges(string recipeDeck, FormatRules rules)
        {
            var recipe = _library.Load(recipeDeck);
            recipe.Name = recipeDeck;
            return Ygo.Engine.Campaign.Loaners.Adjust(recipe, rules.List ?? Banlist.None, _cards, LoanerPool(rules)).Changes;
        }

        /// <summary>The pool a loaner keeps to: a Library cup's (circuits lend recipes as built, list aside).</summary>
        private Func<uint, bool>? LoanerPool(FormatRules rules) =>
            rules.Forced && rules.Pool.Length > 0 ? c => InPool(c, rules.Pool) : (Func<uint, bool>?)null;

        /// <summary>Saves a custom loaner of a recipe (adjusted for the current circuit's list) and returns its deck name.</summary>
        public string CustomizeLoaner(string recipeDeck, string title)
        {
            var recipe = _library.Load(recipeDeck);
            recipe.Name = recipeDeck;
            var deck = Ygo.Engine.Campaign.Loaners.Customize(recipe, title, ListFor(CurrentCircuit) ?? Banlist.None, _cards);
            for (int n = 2; _library.Contains(deck.Name); n++) deck.Name = $"{title} (custom loaner {n})";
            _library.Save(deck);
            return deck.Name;
        }

        /// <summary>
        /// Owning a loaner's deck (the Stuck? advice's purchase): <see cref="Price"/> DP buys the cards you're missing from
        /// the list the loaner plays at the circuit, so you'd play the very deck that was measured. <see cref="StandIns"/>:
        /// cards the shop doesn't sell yet (era-limited play), filled from your collection. <see cref="Existing"/>: a deck
        /// of yours already built from this recipe (use it instead; nothing to buy).
        /// </summary>
        public sealed class OwnQuote
        {
            public string Recipe = "", Existing = "";
            public int Price, Cards, StandIns;
            /// <summary>The loaner's list at this circuit (what gets saved as yours).</summary>
            public Deck Deck = new Deck();
        }

        /// <summary>What owning <paramref name="loaner"/> ("loaner:tearlaments") at <paramref name="circuit"/> takes; null when it can't be priced.</summary>
        public OwnQuote? QuoteOwn(string loaner, int circuit) => QuoteOwn(loaner, Rules(circuit));

        /// <summary>
        /// The same under a set of rules. At a Library cup the loaner already keeps to the cup's list and pool, so its
        /// cards are the ones to buy, whatever the shop's era (the Library's own format sets the pool, not your band).
        /// </summary>
        public OwnQuote? QuoteOwn(string loaner, FormatRules rules)
        {
            var recipe = Ygo.Engine.Campaign.Loaners.RecipeOf(loaner);
            if (Profile == null || _printings == null || !Ygo.Engine.Campaign.Loaners.IsLoaner(loaner) || !_library.Contains(recipe)) return null;
            var deck = Loaner(loaner, rules);
            var wants = AutoDeck.Wants(deck, Banlist.None, _cards);
            int year = OwnYear(rules);
            return new OwnQuote
            {
                Recipe = recipe, Deck = deck,
                Existing = _library.CampaignNames.FirstOrDefault(d => _library.Load(d).Note("recipe") == recipe) ?? "",
                Price = RecipeShop.CompletePrice(deck, Profile, Banlist.None, year, _printings, _cards, RecipeShop.PackPriceFor(recipe, Circuits)),
                Cards = RecipeShop.Missing(deck, Profile, Banlist.None, year, _printings, _cards).Values.Sum(),
                StandIns = rules.Forced ? 0 : wants.Where(w => !RecipeShop.InEra(w.Key, Profile, ShopYear, _printings, _cards))
                    .Sum(w => Math.Max(0, w.Value - Profile.Collection.Count(w.Key))),
            };
        }

        /// <summary>The shop year Make it yours buys at: yours, or any year at a Library cup (its loaner is in its pool already).</summary>
        private int OwnYear(FormatRules rules) => rules.Forced ? 9999 : ShopYear;

        /// <summary>
        /// Buys what <paramref name="quote"/> prices and saves the loaner's list (no Side Deck: those cards weren't bought) as
        /// your campaign deck ("Tearlaments (recipe)", full DP, yours to edit). When some cards aren't sold yet, or the list
        /// isn't legal here for you (era-limited play), it's built from your collection instead, stand-ins and all. Returns
        /// its name, or null when the purchase didn't go through (nothing is spent then).
        /// </summary>
        public string? Own(OwnQuote quote, int circuit) => Own(quote, Rules(circuit));

        public string? Own(OwnQuote quote, FormatRules rules)
        {
            if (Profile == null || _printings == null || Profile.Dp < quote.Price) return null;
            if (quote.Price > 0 && RecipeShop.Complete(quote.Deck, Profile, Banlist.None, OwnYear(rules), _printings, _cards, RecipeShop.PackPriceFor(quote.Recipe, Circuits),
                    Ygo.Engine.Campaign.Ledger.MakeItYours) == 0) return null;
            var deck = quote.Deck.Clone();
            deck.Side.Clear();
            if (quote.StandIns > 0 || Problems(deck, rules).Count > 0)
            {
                var list = rules.List ?? Banlist.None;
                deck = AutoDeck.FromRecipe(quote.Deck, Profile.Collection, list, _cards, c => DeckRules.Released(c, rules.Pool, _printings, _cards)).Deck;
                deck.Side.Clear();
            }
            // Named as the library saves it ("Fire King Snake-Eye / Azamina" has to lose its slash), so your deck is found.
            var title = DeckTitle(quote.Recipe);
            var file = DeckLibrary.SafeName(title);
            deck.Name = $"{file} (recipe)";
            for (int n = 2; _library.Contains(deck.Name); n++) deck.Name = $"{file} (recipe {n})";
            deck.Campaign = true;
            foreach (var key in Deck.NoteKeys) if (quote.Deck.Note(key) is { Length: > 0 } v && key != "loaner") deck.Notes[key] = v;
            deck.Notes.Remove("loaner");
            deck.Notes["title"] = title;
            deck.Notes["recipe"] = quote.Recipe; // it plays by its recipe's playbook
            _library.Save(deck);
            Profile.Deck = deck.Name;
            Save();
            return deck.Name;
        }

        /// <summary>A deck that's a loaner (borrowed recipe) or a custom loaner: half DP, no Ban Passes.</summary>
        public bool IsLoanerDeck(string name) =>
            Ygo.Engine.Campaign.Loaners.IsLoaner(name) || (_library.Contains(name) && _library.Load(name).Note("loaner").Length > 0);

        /// <summary>
        /// The cards a deck may use: your collection, plus its recipe's cards for a custom loaner or for your edit of a
        /// partner's deck (their own cards stay theirs to bring).
        /// </summary>
        public Collection CollectionFor(Deck deck)
        {
            var owned = Profile?.Collection ?? new Collection();
            var recipe = deck.Note("loaner").Length > 0 ? deck.Note("loaner") : deck.Note("partner").Length > 0 ? deck.Note("recipe") : "";
            if (recipe.Length == 0 || !_library.Contains(recipe)) return owned;
            return Ygo.Engine.Campaign.Loaners.Borrowed(_library.Load(recipe), _cards, owned);
        }

        /// <summary>
        /// Your partner's deck as it plays at a circuit: a loaner made legal for the list. A partner's own recipe is their
        /// exhibition deck and plays as built under any list, as the CPUs' decks do. Your decks (lent to Kit, or a partner's
        /// deck you edited) play as they are: the Tag Cup checks them like yours.
        /// </summary>
        public Deck PartnerPlays(string name, int circuit)
        {
            if (Ygo.Engine.Campaign.Loaners.IsLoaner(name)) return Loaner(name, Rules(circuit));
            return _library.Contains(name) ? _library.Load(name) : new Deck();
        }

        /// <summary>
        /// Whether a partner's deck plays the table's texts as yours do (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 5.2): one of
        /// your campaign decks lent to Kit, or your edit of a partner's deck ("#partner"). A roster deck and a loaner play
        /// as authored (5.6: CPU decks keep full strength).
        /// </summary>
        public bool PlaysYourTexts(string partnerDeck) =>
            partnerDeck.Length > 0 && _library.Contains(partnerDeck) && _library.IsCampaign(partnerDeck) && !IsLoanerDeck(partnerDeck);

        /// <summary>What a list changes in a partner's deck (see <see cref="PartnerPlays"/>): only a loaner's; empty otherwise.</summary>
        public List<string> PartnerChanges(string name, int circuit) =>
            Ygo.Engine.Campaign.Loaners.IsLoaner(name) ? LoanerChanges(Ygo.Engine.Campaign.Loaners.RecipeOf(name), circuit) : new List<string>();

        /// <summary>A loaner deck for a circuit: the recipe, made legal for its ban list.</summary>
        public Deck Loaner(string name, int circuit) => Loaner(name, Rules(circuit));

        public Deck Loaner(string name, FormatRules rules)
        {
            var recipe = _library.Load(Ygo.Engine.Campaign.Loaners.RecipeOf(name));
            recipe.Name = Ygo.Engine.Campaign.Loaners.RecipeOf(name);
            return Ygo.Engine.Campaign.Loaners.Build(recipe, rules.List ?? Banlist.None, _cards, LoanerPool(rules));
        }

        // ---- The card shop: shelves, house packs, tags and Gus's lines (SHOP-REWORK-SPEC) --------------------------

        /// <summary>The featured shelves (campaign/featured.txt): the sets Gus puts up front for each circuit.</summary>
        public FeaturedShelves Featured { get; }
        /// <summary>The shop's lines (campaign/shop.txt): Gus and Kit, the house pack labels.</summary>
        public ShopVoice Voice { get; }
        private readonly List<Personality> _roster;
        /// <summary>Old Gus, who owns the shop (his house packs read house-pack:about-gus).</summary>
        public const string GusId = "old-gus";

        /// <summary>A speaker's short name for a shop line: the last word of their name ("Old Gus" is "Gus", "Professor Hollis" is "Hollis").</summary>
        public string SpeakerName(string id)
        {
            var name = _roster.FirstOrDefault(p => p.Id == id)?.Name ?? id;
            var words = name.Split(' ');
            return words[words.Length - 1];
        }

        /// <summary>"Captain Brask, Ryo and Vera": names joined as a line says them.</summary>
        public static string JoinNames(IReadOnlyList<string> names) =>
            names.Count <= 1 ? string.Join("", names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];

        private readonly Dictionary<(string deck, int year), PackSet> _housePacks = new Dictionary<(string, int), PackSet>();

        /// <summary>
        /// Gus's house packs (the code's selection packs): one per deck of a match not yet won in the current circuit and
        /// the next one (<see cref="Circuits.HouseMatches"/>), built from that deck's cards within the shop's era, priced by
        /// the deck's band (<see cref="SelectionPacks.PriceFor"/>) and named by the house-pack:name line. None in the post-game.
        /// </summary>
        public List<PackSet> HousePackSets()
        {
            var packs = new List<PackSet>();
            if (Profile == null || _printings == null) return packs;
            int year = ShopYear;
            foreach (var (_, _, m) in Circuits.HouseMatches(Profile))
            {
                if (!_library.Contains(m.Deck)) continue;
                if (!_housePacks.TryGetValue((m.Deck, year), out var set))
                {
                    var deck = _library.Load(m.Deck);
                    var title = DeckTitle(m.Deck);
                    var pool = deck.Main.Concat(deck.Extra).Select(c => Banlist.BaseCode(c, _cards));
                    var name = Voice.Pick("house-pack:name", Profile, Circuits, new Dictionary<string, string> { ["deck"] = title })?.Text;
                    set = Ygo.Engine.Campaign.SelectionPacks.Build(title, "SP-" + m.Deck, pool, Profile, year, _printings, _cards,
                        Ygo.Engine.Campaign.SelectionPacks.PriceFor(m.Deck, Circuits), name);
                    _housePacks[(m.Deck, year)] = set;
                }
                if (set.CardCount > 0) packs.Add(set);
            }
            return packs;
        }

        /// <summary>
        /// A house pack's description line: house-pack:about with every character who plays its deck ({opponents}), or
        /// house-pack:about-gus when Old Gus is one of them; "" for any other pack.
        /// </summary>
        public string HouseAbout(PackSet set)
        {
            if (Profile == null || !Ygo.Engine.Campaign.SelectionPacks.IsHousePack(set)) return "";
            var deck = set.Info.Code.Substring(3);
            var players = Circuits.PlayersOf(deck);
            var fill = new Dictionary<string, string> { ["opponents"] = JoinNames(players.Select(p => p.Name).ToList()), ["deck"] = DeckTitle(deck) };
            bool gus = players.Any(p => p.Id == GusId);
            return (gus ? Voice.Pick("house-pack:about-gus", Profile, Circuits, fill) : null)?.Text
                   ?? Voice.Pick("house-pack:about", Profile, Circuits, fill)?.Text ?? "";
        }

        /// <summary>
        /// A deck of yours was renamed in the editor (its file moved): every stored reference to its old name follows, the deck
        /// you play, the Tag Cup partners' picks, the wishlist's deck, the Library cups' winning decks and your seat in a bracket under way; the save is
        /// written when one changed. False when nothing named it.
        /// </summary>
        public bool RenameDeckReferences(string oldName, string newName)
        {
            if (Profile == null || oldName == newName) return false;
            bool changed = false;
            if (Profile.Deck == oldName) { Profile.Deck = newName; changed = true; }
            foreach (var partner in Profile.PartnerDecks.Where(p => p.Value == oldName).Select(p => p.Key).ToList())
            {
                Profile.PartnerDecks[partner] = newName;
                changed = true;
            }
            if (Profile.WishlistFor == oldName) { Profile.WishlistFor = newName; changed = true; }
            foreach (var decks in Profile.LibraryDecks.Values)
                if (decks.Remove(oldName)) { decks.Add(newName); changed = true; }
            // A bracket under way: the deck you entered with.
            if (Profile.Bracket?.Slots is BracketEntrant[] slots)
                foreach (var seat in slots.Where(e => e != null && e.You && e.Deck == oldName)) { seat.Deck = newName; changed = true; }
            if (changed) Save();
            return changed;
        }

        /// <summary>The shop's list for this visit: the featured shelf, New arrivals, house packs, imports and the back shelves.</summary>
        public ShopShelves? Shelves() =>
            Profile == null || Shop == null ? null : ShopShelves.Build(Profile, Circuits, Shop, Featured, HousePackSets(), ImportPackSets());

        /// <summary>What the shop's tags know this visit: your wishlist, the house-pack opponents' cards, your decks' cards.</summary>
        public TagContext? Tags()
        {
            if (Profile == null) return null;
            var names = _library.CampaignNames.Append(Profile.Deck).Where(_library.Contains).Distinct();
            var decks = names.Select(n => { var d = _library.Load(n); d.Name = n; return d; }).ToList();
            return TagContext.Build(Profile, Circuits, decks, name => _library.Contains(name) ? _library.Load(name) : null, DeckTitle, _cards, Scouting);
        }

        /// <summary>
        /// The Album's index (JAK-39, docs/dev/ALBUM-SPEC-2026-11-29.md): the collection with every copy's value and flags worked
        /// out once, the shop's sets as checklists (open by the shop's own shelves and year), the themes from the editor's
        /// archetype names, the picks of your saved decks and what they need (one load of each deck). Also, per picked copy,
        /// the decks that pick it (the pocket panel's "Picked in"), and the shop's shelves it was built with. Null index before a campaign starts or without card-set data.
        /// </summary>
        public (AlbumIndex? index, Dictionary<int, List<string>> pickedIn, ShopShelves? shelves) BuildAlbum(Archetypes? archetypes, CardSearch? search)
        {
            var pickedIn = new Dictionary<int, List<string>>();
            if (Profile == null || _printings == null || Shop == null) return (null, pickedIn, null);
            var decks = SavedDecks();
            foreach (var deck in decks)
                foreach (var id in CopyPins.Read(deck).Values.Distinct())
                {
                    if (!pickedIn.TryGetValue(id, out var names)) pickedIn[id] = names = new List<string>();
                    names.Add(DeckTitle(deck.Name));
                }
            // One shelves per build: the index's open sets and the Album's where-to-get and Find in packs read the same one.
            var shelves = Shelves();
            var index = AlbumIndex.Build(Profile, _cards, _printings, Shop, shelves, ShopYear, CopyPins.PinnedIds(decks), NeededByDecksNow(decks), archetypes, search);
            return (index, pickedIn, shelves);
        }

        /// <summary>A shop set's progress as set completion counts it (owned, total); (0, 0) for house packs and imports.</summary>
        public (int owned, int total) SetProgress(PackSet set) => Profile == null ? (0, 0) : Unlocks.Progress(Profile, set.Info.Code);

        // ---- Rewards that feel like rewards (JAK-34 part R): a result's unlock cards, notes and next line ----------------

        /// <summary>
        /// Unlock cards a results screen's Rematch or Card Shop left waiting (REWARDS-UI 2.1, U4): the next campaign screen
        /// shows them before its queued story. Memory only, never in the save: a quit drops them (they only announce).
        /// </summary>
        public List<UnlockCard> PendingUnlocks { get; } = new List<UnlockCard>();

        /// <summary>
        /// The last result <see cref="AfterDuel"/> saw, with its duel's tally: a results screen built without its reward (the
        /// ladder's, a guest's, the alley's, a bracket's) takes its typed grants, level-ups and tally from it when they match.
        /// </summary>
        public (DuelReward reward, DuelTally? tally)? LastAfterDuel { get; private set; }

        /// <summary>Story batches queued or taken and not played yet (for checks: the queue is empty after a results screen's story).</summary>
        public int StoryWaiting => _storyQueue.Count + _storyInHand.Count;

        /// <summary>A name that starts with whose it is ("Old Timers' Night"): it takes no "the".</summary>
        private static readonly System.Text.RegularExpressions.Regex OwnedName = new System.Text.RegularExpressions.Regex(@"^[^.]*\w(?:'s|s') ");
        private static readonly System.Text.RegularExpressions.Regex LevelLineRx =
            new System.Text.RegularExpressions.Regex(@"^Level (\d+)!(?: \((\d+) levels up\))?(?: \+(\d+) Card Tokens?)?");
        private static readonly System.Text.RegularExpressions.Regex ClearedRx =
            new System.Text.RegularExpressions.Regex(@"^(.+?) cleared!(?: \+(\d+) Card Tokens?)?");
        private static readonly System.Text.RegularExpressions.Regex WonPrizeRx =
            new System.Text.RegularExpressions.Regex(@"^(.+?) won! \+(\d+) Card Tokens?");
        private static readonly System.Text.RegularExpressions.Regex StampTokensRx =
            new System.Text.RegularExpressions.Regex(@"^★ Format Master stamp: (.+?)! \+(\d+) Card Tokens?");
        private static readonly System.Text.RegularExpressions.Regex TopRx =
            new System.Text.RegularExpressions.Regex(@"^The top of the Champion's Ladder! \+(\d+) Card Tokens?");
        private static readonly System.Text.RegularExpressions.Regex StampRowRx =
            new System.Text.RegularExpressions.Regex(@"^(?:A new stamp waits|(\d+) new stamps wait) in your Album\.$");

        /// <summary>Lines that inform but give nothing (REWARDS-UI 1.5 item 4): notes under the facts, never cards.</summary>
        private static readonly System.Text.RegularExpressions.Regex[] NoteRx =
        {
            new System.Text.RegularExpressions.Regex(@"^A (loss|draw) keeps your rung"),
            new System.Text.RegularExpressions.Regex(@"^A lost round is just played again"),
            new System.Text.RegularExpressions.Regex(@"^This win doesn't count toward"),
            new System.Text.RegularExpressions.Regex(@"^A draw: the "),
            new System.Text.RegularExpressions.Regex(@"^The night's over"),
            new System.Text.RegularExpressions.Regex(@"^Through to the "),
            new System.Text.RegularExpressions.Regex(@"^Game \d+ to "),
            new System.Text.RegularExpressions.Regex(@"^Turn \d+: "),
            new System.Text.RegularExpressions.Regex(@"^The sitting starts again"),
            new System.Text.RegularExpressions.Regex(@"· \+[\d,]+ DP$"),
            new System.Text.RegularExpressions.Regex(@" won!.*Your prizes wait on the bracket"),
            new System.Text.RegularExpressions.Regex(@"^[^:“]{1,40}: “"),
            // JAK-156: the finish bonus's words (the DP itself is the earnings panel's row).
            new System.Text.RegularExpressions.Regex(@"^Finish bonus \+[\d,]+ DP \("),
            new System.Text.RegularExpressions.Regex(@"^No finish bonus: "),
        };

        /// <summary>Lines that say what's next (the ladder's, the final's): the results' next line, never a card.</summary>
        private static readonly System.Text.RegularExpressions.Regex[] NextRx =
        {
            new System.Text.RegularExpressions.Regex(@"^Next: "),
            new System.Text.RegularExpressions.Regex(@"^Round \d+ is next: "),
            new System.Text.RegularExpressions.Regex(@"^Back to the climb: "),
            new System.Text.RegularExpressions.Regex(@"^Next visitor: "),
            new System.Text.RegularExpressions.Regex(@" is visiting: beat them to go on$"),
            new System.Text.RegularExpressions.Regex(@"^Next in the sitting: "),
        };

        /// <summary>"a", "a and b", "a, b and c".</summary>
        public static string JoinAnd(IReadOnlyList<string> items) =>
            items.Count == 0 ? "" : items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[items.Count - 1];

        /// <summary>
        /// A results screen's unlock cards, notes and next line, from its <see cref="CampaignScenes.Results.Unlocks"/> strings
        /// (kept exactly as they were) and the typed result: <paramref name="reward"/>'s grants and level-ups (null: the last
        /// <see cref="AfterDuel"/>'s when its grants, level-ups and EXP match the screen's, else the lines alone) and what the
        /// builder knows (<paramref name="hints"/>). Every line lands in exactly one place (<see cref="CampaignScenes.Results.NewsOf"/>):
        /// a card, a card it folds into, the Card Tokens card's sources, a note, or the next line. Cards come in REWARDS-UI 2.3's order.
        /// </summary>
        public void FillNews(CampaignScenes.Results r, DuelReward? reward = null, NewsHints? hints = null)
        {
            hints ??= new NewsHints();
            var profile = Profile;
            var lines = r.Unlocks;
            int levelLines = lines.Count(l => LevelLineRx.IsMatch(l));
            DuelTally? tally = r.Tally;
            if (reward == null && LastAfterDuel is { } last && last.reward.Exp == r.Exp.earned && last.reward.LevelUps.Count == levelLines
                && last.reward.Grants.All(g => lines.Contains(g.Text)))
            {
                reward = last.reward;
                if (!r.TallyKnown) tally = last.tally;
            }
            if (!r.TallyKnown) { r.Tally = tally; r.TallyKnown = true; }
            var cards = new List<UnlockCard>();
            r.NewsOf.Clear();
            var grants = new Dictionary<string, Grant>();
            if (reward != null) foreach (var g in reward.Grants) grants[g.Text] = g;
            var levels = new List<(int level, int dp, int tokens)>();
            var levelSources = new List<string>();
            var tokenSources = new List<string>();
            var tokenLines = new List<string>();
            int parsedTokens = 0, bountyTokens = 0;
            UnlockCard? circuitCard = null, shopCard = null;
            var tagCups = new List<string>();
            string banLine = "", ocgLine = "";
            foreach (var line in lines)
            {
                System.Text.RegularExpressions.Match m;
                if (grants.TryGetValue(line, out var g))
                {
                    if (g.Character == StampRowCharacter) { cards.Add(StampCard(line)); r.NewsOf[line] = "card:Stamp"; continue; }
                    var card = GrantCard(g);
                    if (g.Kind == GrantKind.BountyToken) { bountyTokens++; tokenSources.Add("Gus's bounty"); }
                    cards.Add(card);
                    r.NewsOf[line] = "card:" + card.Kind;
                    continue;
                }
                if (StampRowRx.IsMatch(line)) { cards.Add(StampCard(line)); r.NewsOf[line] = "card:Stamp"; continue; }
                if ((m = LevelLineRx.Match(line)).Success)
                {
                    int lv = int.Parse(m.Groups[1].Value);
                    int tk = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0;
                    levels.Add((lv, 0, tk));
                    levelSources.Add(line);
                    r.NewsOf[line] = "card:Level";
                    continue;
                }
                if ((m = StampTokensRx.Match(line)).Success)
                {
                    tokenSources.Add($"the {m.Groups[1].Value} stamp");
                    parsedTokens += int.Parse(m.Groups[2].Value);
                    tokenLines.Add(line);
                    r.NewsOf[line] = "tokens";
                    continue;
                }
                if ((m = TopRx.Match(line)).Success)
                {
                    tokenSources.Add("the top of the ladder");
                    parsedTokens += int.Parse(m.Groups[1].Value);
                    tokenLines.Add(line);
                    r.NewsOf[line] = "tokens";
                    continue;
                }
                if ((m = WonPrizeRx.Match(line)).Success)
                {
                    tokenSources.Add($"the {m.Groups[1].Value} prize");
                    parsedTokens += int.Parse(m.Groups[2].Value);
                    tokenLines.Add(line);
                    r.NewsOf[line] = "tokens";
                    continue;
                }
                if ((m = ClearedRx.Match(line)).Success)
                {
                    // A circuit, cup or table cleared is the results screen's own celebration, not a card; its tokens go on the Card Tokens card.
                    if (m.Groups[2].Success)
                    {
                        tokenSources.Add($"the {m.Groups[1].Value} prize");
                        parsedTokens += int.Parse(m.Groups[2].Value);
                    }
                    tokenLines.Add(line);
                    r.NewsOf[line] = "tokens";
                    continue;
                }
                if (line.StartsWith("Recipe unlocked: ")) { cards.Add(RecipeCard(line, hints)); r.NewsOf[line] = "card:Recipe"; continue; }
                if (line.StartsWith("Loaner unlocked: "))
                {
                    var what = line.Substring("Loaner unlocked: ".Length);
                    int dot = what.IndexOf(". ", StringComparison.Ordinal);
                    cards.Add(new UnlockCard
                    {
                        Kind = UnlockKind.Recipe, Chip = "LOANER", Title = "Loaner: " + (dot >= 0 ? what.Substring(0, dot) : what),
                        Lines = { "Borrow it with the arrows on any versus screen. Loaners pay half DP." }, Sources = { line },
                    });
                    r.NewsOf[line] = "card:Recipe";
                    continue;
                }
                if (line.StartsWith("New circuit: ")) { circuitCard = CircuitCard(line, hints); cards.Add(circuitCard); r.NewsOf[line] = "card:Circuit"; continue; }
                if (line.StartsWith("New Tag Cup: ")) { tagCups.Add(line); continue; }
                if (line.StartsWith("New ban list ahead: ")) { banLine = line; continue; }
                if (line.StartsWith("Card Shop: sets up to ")) { shopCard = ShopCard(line, hints); cards.Add(shopCard); r.NewsOf[line] = "card:Shop"; continue; }
                if (line.StartsWith("Card Shop: the OCG import shelf")) { ocgLine = line; continue; }
                if (PlaceCard(line) is UnlockCard place) { cards.Add(place); r.NewsOf[line] = "card:Place"; continue; }
                if (line.StartsWith("New poster: ") || line.StartsWith("Combo Breaker!")) { cards.Add(PosterCard(line)); r.NewsOf[line] = "card:Poster"; continue; }
                if (NextRx.Any(rx => rx.IsMatch(line)))
                {
                    if (r.Next.Length == 0) r.Next = line;
                    else r.Notes.Add((line, false));
                    r.NewsOf[line] = "next";
                    continue;
                }
                if (line.StartsWith("Moth's rail:")) { r.Notes.Add((line, true)); r.NewsOf[line] = "note"; continue; }
                if (NoteRx.Any(rx => rx.IsMatch(line))) { r.Notes.Add((line, false)); r.NewsOf[line] = "note"; continue; }
                cards.Add(new UnlockCard { Kind = UnlockKind.News, Chip = "NEWS", Title = line, Sources = { line } });
                r.NewsOf[line] = "card:News";
            }

            // New Tag Cups and a ban list ahead fold into the New circuit card; the OCG shelf into New in the Card Shop.
            foreach (var cupLine in tagCups)
            {
                var cup = cupLine.Substring("New Tag Cup: ".Length);
                int dot = cup.IndexOf(". ", StringComparison.Ordinal);
                if (dot >= 0) cup = cup.Substring(0, dot);
                if (circuitCard != null) { circuitCard.Lines.Add($"Also open: {(OwnedName.IsMatch(cup) && !SecretsMutant("cupthe") ? "" : "the ")}{cup}. Team up with a duelist you've beaten."); circuitCard.Sources.Add(cupLine); r.NewsOf[cupLine] = "fold:Circuit"; }
                else
                {
                    cards.Add(new UnlockCard { Kind = UnlockKind.Place, Chip = "NEW PLACE", Title = cup, Plaque = cup, Lines = { "Team up with a duelist you've beaten." }, Sources = { cupLine } });
                    r.NewsOf[cupLine] = "card:Place";
                }
            }
            if (banLine.Length > 0)
            {
                var ban = System.Text.RegularExpressions.Regex.Match(banLine, @"^New ban list ahead: (.+?)(?: \((\d+) cards? in your deck must go\))?$");
                string list = ban.Success ? ban.Groups[1].Value : banLine.Substring("New ban list ahead: ".Length);
                int must = ban.Success && ban.Groups[2].Success ? int.Parse(ban.Groups[2].Value) : 0;
                var warn = $"New ban list ahead: {list}." + (must > 0 ? $" {must} card{(must == 1 ? "" : "s")} in your deck must go." : "");
                if (circuitCard != null)
                {
                    circuitCard.Lines.Add(warn);
                    circuitCard.WarnLine = circuitCard.Lines.Count - 1;
                    circuitCard.Sources.Add(banLine);
                    if (must > 0) { circuitCard.Action = UnlockAction.Deck; circuitCard.ActionLabel = "Open my deck"; circuitCard.Key = profile?.Deck ?? ""; }
                    r.NewsOf[banLine] = "fold:Circuit";
                }
                else
                {
                    cards.Add(new UnlockCard { Kind = UnlockKind.News, Chip = "NEWS", Title = warn, Sources = { banLine } });
                    r.NewsOf[banLine] = "card:News";
                }
            }
            if (ocgLine.Length > 0)
            {
                const string Ocg = "The OCG import shelf is open: packs of cards the TCG never printed.";
                if (shopCard != null) { shopCard.Lines.Add(Ocg); shopCard.Sources.Add(ocgLine); r.NewsOf[ocgLine] = "fold:Shop"; }
                else
                {
                    cards.Add(new UnlockCard { Kind = UnlockKind.Shop, Chip = "CARD SHOP", Title = "The OCG import shelf is open", Lines = { "Packs of cards the TCG never printed." },
                        Action = UnlockAction.Shop, ActionLabel = "Visit the shop", Sources = { ocgLine } });
                    r.NewsOf[ocgLine] = "card:Shop";
                }
            }

            // Level up: every level of this result on one card (typed from the reward when there is one).
            if (reward != null && reward.LevelUps.Count == levels.Count && levels.Count > 0)
                levels = reward.LevelUps.Select(u => (u.Level, u.Dp, u.Tokens)).ToList();
            if (levels.Count > 0) cards.Add(LevelCard(levels, levelSources));
            // Card Tokens: every token of this result on one card (levels, the clear's prize, a bounty, a stamp, the top).
            int levelTokens = levels.Sum(l => l.tokens);
            int tokens = levelTokens + (reward != null ? reward.Tokens + bountyTokens : parsedTokens + bountyTokens);
            if (tokens > 0)
            {
                var sources = levels.Where(l => l.tokens > 0).Select(l => $"Level {l.level}").Concat(tokenSources).Distinct().ToList();
                cards.Add(TokensCard(tokens, sources, tokenLines, profile?.Tokens ?? tokens));
            }
            if (r.Tier == null && r.Won) LegacyTier(r);
            // REWARDS-UI 2.3's order (a stable sort: two gifts keep theirs).
            r.Cards = cards.Select((c, i) => (c, i)).OrderBy(p => p.c.Order).ThenBy(p => p.i).Select(p => p.c).ToList();
        }

        /// <summary>
        /// The celebration of a result whose builder doesn't set one (the ladder's, a bracket's, the alley's: REWARDS-UI 1.4), from
        /// its lines and rows, as those builders write them: the top of the ladder is the Crown; a rung taken, a bracket title and
        /// a table's first clear are the Clear.
        /// </summary>
        private static void LegacyTier(CampaignScenes.Results r)
        {
            System.Text.RegularExpressions.Match m;
            if (r.Unlocks.FirstOrDefault(l => TopRx.IsMatch(l)) is string top)
            {
                int tokens = int.Parse(TopRx.Match(top).Groups[1].Value);
                int prize = r.Earnings.Where(e => e.what == "The top: prize").Select(e => e.dp).FirstOrDefault();
                r.Tier = RewardTier.Crown;
                r.Ribbon = "THE TOP OF THE LADDER";
                r.CrownOver = "THE CHAMPION'S LADDER";
                r.CrownBig = "THE TOP";
                r.CrownOpens = "No one stands above you.";
                r.CrownPrize = (prize > 0 ? $"+{prize:N0} DP prize · " : "") + $"+{tokens} Card Token{(tokens == 1 ? "" : "s")}";
                return;
            }
            foreach (var line in r.Unlocks)
            {
                if ((m = System.Text.RegularExpressions.Regex.Match(line, @"^(.+?) won!.*Your prizes wait on the bracket")).Success)
                { r.Tier = RewardTier.Clear; r.Ribbon = $"TITLE WON · {m.Groups[1].Value}"; return; }
                if (r.Stakes.Count > 0 && (m = ClearedRx.Match(line)).Success)
                { r.Tier = RewardTier.Clear; r.Ribbon = $"TABLE CLEARED · {m.Groups[1].Value}"; return; }
            }
            if (r.Earnings.Select(e => System.Text.RegularExpressions.Regex.Match(e.what, @"^Rung (\d+)$")).FirstOrDefault(x => x.Success) is { } rung)
            { r.Tier = RewardTier.Clear; r.Ribbon = $"RUNG {rung.Groups[1].Value} TAKEN"; }
        }

        /// <summary>The Album stamp card: "A new stamp waits in your Album." (nothing spoiled: the Album shows which).</summary>
        private static UnlockCard StampCard(string line)
        {
            var m = StampRowRx.Match(line);
            return new UnlockCard
            {
                Kind = UnlockKind.Stamp, Chip = "ALBUM STAMP", Title = line, Count = m.Success && m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : 1,
                Lines = { "Open the Album to watch it land." }, Action = UnlockAction.Album, ActionLabel = "Open the Album", Sources = { line },
            };
        }

        /// <summary>"You have {T} token(s)." (the Card Tokens card's last line, redrawn with the count when the card shows).</summary>
        public static string TokensHave(int have) => $"You have {have} token{(have == 1 ? "" : "s")}.";

        /// <summary>The Card Tokens card: every token of a result (or of several, merged) on one card.</summary>
        private static UnlockCard TokensCard(int tokens, List<string> sources, IEnumerable<string> lines, int have) => new UnlockCard
        {
            Kind = UnlockKind.Tokens, Chip = tokens == 1 ? "CARD TOKEN" : "CARD TOKENS", Count = tokens,
            Title = tokens == 1 ? "+1 Card Token" : $"+{tokens} Card Tokens",
            Lines =
            {
                sources.Count > 0 ? $"From {JoinAnd(sources)}." : "Yours to spend.",
                "Trade a token at the Card Trader for one copy of any card.",
                "Most cards cost 1 token. Cards printed only as Super or Ultra cost 2, only Secret or rarer 3.",
                TokensHave(have),
            },
            Action = UnlockAction.Trader, ActionLabel = tokens == 1 ? "Spend token" : "Spend tokens",
            Sources = lines.ToList(), TokenSources = sources.ToList(),
        };

        /// <summary>
        /// Cards from more than one result (held by a Rematch, then a new result's): one Level card for all the levels and one
        /// Card Tokens card for all the tokens, in REWARDS-UI 2.3's order; the rest as they are.
        /// </summary>
        public static List<UnlockCard> MergeUnlocks(IEnumerable<UnlockCard> all, int have)
        {
            var list = all.ToList();
            // (One card for the same news twice, a recipe or a circuit held and announced again; levels and tokens add up below.)
            var merged = list.Where(c => c.Kind != UnlockKind.Level && c.Kind != UnlockKind.Tokens && c.Kind != UnlockKind.Accomplishment)
                .GroupBy(c => (c.Kind, c.Title, c.Key, c.Code)).Select(g => g.First()).ToList();
            // Accomplishments: one card for all of them ("3 accomplishments", CampaignState.Career). Secrets keep theirs (above).
            var feats = list.Where(c => c.Kind == UnlockKind.Accomplishment).ToList();
            if (feats.Count > 0) merged.Add(MergeAccomplishments(feats));
            var levels = list.Where(c => c.Kind == UnlockKind.Level).ToList();
            if (levels.Count == 1) merged.Add(levels[0]);
            else if (levels.Count > 1)
                merged.Add(LevelCard(levels.SelectMany(c => c.Levels).GroupBy(l => l.level).Select(g => g.First()).OrderBy(l => l.level).ToList(),
                    levels.SelectMany(c => c.Sources).ToList()));
            var tokens = list.Where(c => c.Kind == UnlockKind.Tokens).ToList();
            if (tokens.Count == 1) merged.Add(tokens[0]);
            else if (tokens.Count > 1)
                merged.Add(TokensCard(tokens.Sum(c => c.Count), tokens.SelectMany(c => c.TokenSources).Distinct().ToList(), tokens.SelectMany(c => c.Sources), have));
            return merged.Select((c, i) => (c, i)).OrderBy(p => p.c.Order).ThenBy(p => p.i).Select(p => p.c).ToList();
        }

        private static UnlockCard LevelCard(List<(int level, int dp, int tokens)> levels, List<string> sources)
        {
            int top = levels.Max(l => l.level), low = levels.Min(l => l.level), dp = levels.Sum(l => l.dp);
            var card = new UnlockCard { Kind = UnlockKind.Level, Chip = "LEVEL UP", Title = $"Level {top}", Level = top, Count = levels.Count, Sources = sources.ToList(), Levels = levels.ToList() };
            if (dp > 0) card.Lines.Add($"+{dp:N0} DP");
            if (levels.Count == 2) card.Lines.Add($"Two levels at once: Level {low} and Level {top}.");
            else if (levels.Count > 2) card.Lines.Add($"{levels.Count} levels at once: Level {low} to Level {top}.");
            if (top >= Leveling.MaxLevel) card.Lines.Add("Max level. Your EXP keeps counting.");
            else
            {
                var next = Leveling.RewardFor(top + 1);
                card.Lines.Add($"Level {top + 1} pays {next.Dp} DP" + (next.Tokens == 1 ? " and a Card Token" : next.Tokens > 1 ? $" and {next.Tokens} Card Tokens" : "") + ".");
            }
            return card;
        }

        /// <summary>A card unlock's card: a gift, a spare, a trade, a bounty, a set completed.</summary>
        private UnlockCard GrantCard(Grant g)
        {
            var who = g.Character.Length > 0 ? CharacterName(g.Character) : "Gus";
            string name = g.CardName.Length > 0 ? g.CardName : g.Code != 0 ? _cards.Get(g.Code)?.Name ?? "" : "";
            string look = g.Copy != null ? $"{Rarities.Name(g.Copy.Rarity)} · {Grades.Describe(g.Copy)}" : Rarities.Name(g.Rarity);
            var card = new UnlockCard { Code = g.Code, Rarity = g.Copy?.Rarity ?? g.Rarity, Copy = g.Copy, Owed = g.Owed, Sources = { g.Text }, Title = name };
            string Bounty() { var m = System.Text.RegularExpressions.Regex.Match(g.Text, @"^Gus's bounty \((.+?)\)"); return m.Success ? m.Groups[1].Value : "Gus's bounty"; }
            switch (g.Kind)
            {
                case GrantKind.RivalGift:
                case GrantKind.BondGift:
                case GrantKind.Drop:
                    card.Kind = UnlockKind.Gift;
                    card.Chip = g.Kind == GrantKind.RivalGift ? "GIFT" : g.Kind == GrantKind.BondGift ? "BOND GIFT" : "A SPARE";
                    card.Lines.Add(g.Kind == GrantKind.RivalGift ? $"{who}'s gift for your first win: their signature card."
                        : g.Kind == GrantKind.BondGift ? $"{who} trusts you with their signature card, at its rarest printing." : $"{who} had a spare.");
                    if (g.Owed) card.Lines.Add("Gus holds it at the counter until the shop's era reaches it.");
                    else { card.Lines.Add(look); card.Action = UnlockAction.Album; card.ActionLabel = "See it in the Album"; }
                    break;
                case GrantKind.BondTrade when g.Code == 0:
                    card.Kind = UnlockKind.TradeOffer;
                    card.Chip = "TRADE OFFER";
                    card.Title = $"{who} will trade";
                    card.Portrait = g.Character;
                    card.Lines.Add("Bond 3: one trade for a card from their decks.");
                    card.Lines.Add("Find Trade beside the partner picker on a Tag Cup.");
                    break;
                case GrantKind.BondTrade:
                    card.Kind = UnlockKind.Gift;
                    card.Chip = "TRADE";
                    card.Lines.Add($"{who} traded it to you.");
                    card.Lines.Add(look);
                    card.Action = UnlockAction.Album;
                    card.ActionLabel = "See it in the Album";
                    break;
                case GrantKind.Bounty:
                    card.Kind = UnlockKind.Bounty;
                    card.Chip = "BOUNTY";
                    card.Title = Bounty();
                    card.Lines.Add(g.Owed || g.Code == 0 ? "Set a Recipe and Gus pays it from there." : $"Gus pays a card your Recipe still needs: {name}.");
                    if (!g.Owed && g.Code != 0) card.Lines.Add(look);
                    break;
                case GrantKind.BountyToken:
                    card.Kind = UnlockKind.Bounty;
                    card.Chip = "BOUNTY";
                    card.Title = Bounty();
                    card.Code = 0;
                    card.Lines.Add("No Recipe set, so Gus paid a Card Token.");
                    break;
                case GrantKind.SetComplete:
                    card.Kind = UnlockKind.SetComplete;
                    card.Chip = "SET COMPLETE";
                    card.Title = $"{(g.SetName.Length > 0 ? g.SetName : g.SetCode)} complete!";
                    if (g.Code != 0 && name.Length > 0) card.Lines.Add($"Gus framed a {name} for you · {look}.");
                    card.Lines.Add("Its poster is in your Locker.");
                    card.Key = Posters.SetPrefix + g.SetCode;
                    card.Action = UnlockAction.Poster;
                    card.ActionLabel = "Hang it on my plate";
                    break;
                default:
                    card.Kind = UnlockKind.News;
                    card.Chip = "NEWS";
                    card.Title = g.Text;
                    break;
            }
            return card;
        }

        private UnlockCard RecipeCard(string line, NewsHints hints)
        {
            var recipe = hints.Recipe ?? RecipeBook.All(Circuits).FirstOrDefault(rc => line.StartsWith($"Recipe unlocked: {rc.Owner.Name}'s {DeckTitle(rc.Deck)}"));
            var title = line.Substring("Recipe unlocked: ".Length);
            int dot = title.IndexOf(". ", StringComparison.Ordinal);
            if (dot >= 0) title = title.Substring(0, dot);
            bool ownsAll = line.Contains("You already own every card in it.");
            var card = new UnlockCard
            {
                Kind = UnlockKind.Recipe, Chip = "RECIPE", Title = recipe != null ? $"{recipe.Owner.Name}'s {DeckTitle(recipe.Deck)}" : title,
                Lines = { "You beat it, so you can build it.", ownsAll ? "You already own every card in it." : "The Recipe Book lists its cards and sells recipe packs of them." },
                Action = UnlockAction.RecipeBook, ActionLabel = "Open Recipe Book", Key = recipe?.Key ?? "", Sources = { line },
            };
            if (recipe != null && _library.Contains(recipe.Deck)) card.Codes = CampaignScenes.ShowcaseOf(_library.Load(recipe.Deck), _cards);
            return card;
        }

        private UnlockCard CircuitCard(string line, NewsHints hints)
        {
            var m = System.Text.RegularExpressions.Regex.Match(line, @"^New circuit: (.+) \(([^()]+)\)$");
            string name = m.Success ? m.Groups[1].Value : line.Substring("New circuit: ".Length);
            int at = hints.UnlockedIndex >= 0 ? hints.UnlockedIndex : Circuits.All.ToList().FindIndex(c => c.Name == name);
            var card = new UnlockCard { Kind = UnlockKind.Circuit, Chip = "NEW CIRCUIT", Title = name, Sources = { line } };
            if (at < 0) return card;
            var c = Circuits.All[at];
            bool newBand = at > 0 && Circuits.All[at - 1].Band != c.Band;
            if (newBand) card.Chip = "NEW BAND";
            card.Plaque = c.Band;
            card.Lines.Add($"{c.Band} band · {c.Matches.Count} match{(c.Matches.Count == 1 ? "" : "es")} · prize {c.Prize:N0} DP");
            if (c.Matches.Count > 0) { card.Lines.Add($"First up: {c.Matches[0].Character.Name}."); card.Portrait = c.Matches[0].Character.Id; }
            if (newBand) card.Lines.Add("A new band: harder decks, bigger prizes.");
            return card;
        }

        private UnlockCard ShopCard(string line, NewsHints hints)
        {
            var m = System.Text.RegularExpressions.Regex.Match(line, @"sets up to (\d{4})");
            int year = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            var card = new UnlockCard
            {
                Kind = UnlockKind.Shop, Chip = "CARD SHOP", Title = year > 0 ? $"Sets up to {year} are on sale" : line, SignYear = year > 0 ? year.ToString() : "",
                Action = UnlockAction.Shop, ActionLabel = "Visit the shop", Sources = { line },
            };
            if (year > 0 && hints.ShopBefore > 0 && Shop != null)
            {
                int Year(PackSet s) => s.Info.Date.Length >= 4 && int.TryParse(s.Info.Date.Substring(0, 4), out var y) ? y : 0;
                int fresh = Shop.Sets.Count(s => Year(s) > hints.ShopBefore && Year(s) <= year);
                if (fresh > 0) card.Lines.Add($"{fresh} new set{(fresh == 1 ? "" : "s")} on the New arrivals shelf.");
            }
            return card;
        }

        /// <summary>A place that opens (REWARDS-UI 2.4 "A place opens"), or null when the line isn't one.</summary>
        private static UnlockCard? PlaceCard(string line)
        {
            UnlockCard Place(string title, string plaque, params string[] text)
            {
                var card = new UnlockCard { Kind = UnlockKind.Place, Chip = "NEW PLACE", Title = title, Plaque = plaque, Sources = { line } };
                card.Lines.AddRange(text);
                return card;
            }
            System.Text.RegularExpressions.Match m;
            if ((m = System.Text.RegularExpressions.Regex.Match(line, @"^The Format Library is open: (\d+) historic cups")).Success)
                return Place("The Format Library is open", "The Format Library", $"{m.Groups[1].Value} historic cups, each under its year's list.", "Find it under Library on the circuit map.");
            if ((m = System.Text.RegularExpressions.Regex.Match(line, @"^Every cup cleared: the (.+?) final is open")).Success)
                return Place($"The {m.Groups[1].Value} final is open", m.Groups[1].Value, "Every cup cleared. Duchess Ilse's six rounds wait on the Library shelf.");
            if (line.StartsWith("A new district: the Back Alley"))
                return Place("The Back Alley", "The Back Alley", "A new district, beside the Library on the map.");
            if (line.StartsWith("New table: "))
                return Place(line, line.Substring("New table: ".Length));
            if ((m = System.Text.RegularExpressions.Regex.Match(line, @"^(.+) can partner you in tag duels now")).Success)
                return Place($"{m.Groups[1].Value} can partner you", m.Groups[1].Value, "Pick them for tag duels.");
            return null;
        }

        private UnlockCard PosterCard(string line)
        {
            var card = new UnlockCard { Kind = UnlockKind.Poster, Chip = "NEW POSTER", Sources = { line } };
            var m = System.Text.RegularExpressions.Regex.Match(line, @"^New poster: (.+?)\. ");
            if (m.Success)
            {
                card.Title = $"New poster: {m.Groups[1].Value}";
                card.Lines.Add("It's in your Locker, to hang on your plate.");
                var poster = Profile == null ? null : Posters.AllFor(Profile).FirstOrDefault(p => p.Title == m.Groups[1].Value);
                if (poster != null) { card.Key = poster.Id; card.Action = UnlockAction.Poster; card.ActionLabel = "Hang it on my plate"; }
                return card;
            }
            card.Title = "Combo Breaker!";
            card.Lines.Add(line.Substring("Combo Breaker!".Length).Trim());
            return card;
        }

        /// <summary>A poster card's Hang it: the poster on your plate now (saved); false when it can't be hung.</summary>
        public bool HangPoster(string id)
        {
            if (Profile == null || Posters.Find(id, Profile) is not Poster poster || !Posters.IsUnlocked(poster, Circuits, Profile)) return false;
            Profile.Poster = id;
            Save();
            return true;
        }
    }

    /// <summary>What a result's builder knows beside its lines, for its unlock cards (<see cref="CampaignState.FillNews"/>).</summary>
    public sealed class NewsHints
    {
        /// <summary>The recipe this win unlocked (its key for the Recipe Book, its showcase).</summary>
        public Recipe? Recipe;
        /// <summary>The shop's year before the result (New in the Card Shop counts the sets after it), -1 unknown.</summary>
        public int ShopBefore = -1;
        /// <summary>The circuit this win opened (its index), -1 none or unknown.</summary>
        public int UnlockedIndex = -1;
    }

    /// <summary>An unlock card's kind. <see cref="UnlockCard.Order"/> puts them in REWARDS-UI 2.3's order.</summary>
    public enum UnlockKind { Gift, TradeOffer, Bounty, Level, Tokens, Recipe, Circuit, Shop, Place, SetComplete, Poster, Stamp, News, Accomplishment, Secret }

    /// <summary>What an unlock card's action button opens (or does in place: <see cref="Poster"/> hangs it).</summary>
    public enum UnlockAction { None, Trader, RecipeBook, Shop, Album, Deck, Poster, Scorebook }

    /// <summary>
    /// One unlock, as its own card after the results screen (REWARDS-UI 2.2, 2.4): typed beside
    /// <see cref="CampaignScenes.Results.Unlocks"/>, which keeps its strings for the logs and the older checks.
    /// </summary>
    public sealed class UnlockCard
    {
        public UnlockKind Kind;
        /// <summary>The kind chip's words ("LEVEL UP", "CARD TOKENS", "GIFT"...).</summary>
        public string Chip = "";
        public string Title = "";
        /// <summary>Up to four lines under the title; <see cref="WarnLine"/> (or -1) is drawn as a warning.</summary>
        public List<string> Lines = new List<string>();
        public int WarnLine = -1;
        public UnlockAction Action;
        public string ActionLabel = "";
        /// <summary>A card it shows (a gift, a bounty's card, the framed card), its rarity and copy; held at the counter when owed.</summary>
        public uint Code;
        public Rarity Rarity;
        public CardCopy? Copy;
        public bool Owed;
        /// <summary>Levels gained, tokens paid or stamps waiting; the level now for the level card.</summary>
        public int Count, Level;
        /// <summary>The recipe's three showcase cards.</summary>
        public List<uint> Codes = new List<uint>();
        /// <summary>The action's target: a recipe's key, a poster's id, a deck's name.</summary>
        public string Key = "";
        /// <summary>A character whose portrait it shows (a new circuit's first match, a trade partner), and a plaque's words without one.</summary>
        public string Portrait = "", Plaque = "";
        /// <summary>The shop sign's year.</summary>
        public string SignYear = "";
        /// <summary>The results lines it stands for.</summary>
        public List<string> Sources = new List<string>();
        /// <summary>A Level card's levels (level, DP, tokens) and a Card Tokens card's sources, for merging cards of two results.</summary>
        public List<(int level, int dp, int tokens)> Levels = new List<(int, int, int)>();
        public List<string> TokenSources = new List<string>();
        /// <summary>An Accomplishment card's feats (its line, the entry's id, its condition), for merging the cards of two results; a Secret card's finds (the name in place of the line).</summary>
        public List<(string line, string id, string text)> Feats = new List<(string, string, string)>();

        /// <summary>REWARDS-UI 2.3's place: gifts, a bounty, the level, tokens, a recipe, a circuit, the shop, places, secrets, sets and posters, stamps, news.</summary>
        public int Order => Kind switch
        {
            UnlockKind.Gift or UnlockKind.TradeOffer => 1,
            UnlockKind.Bounty => 2,
            UnlockKind.Level => 3,
            UnlockKind.Tokens => 4,
            UnlockKind.Recipe => 5,
            UnlockKind.Circuit => 6,
            UnlockKind.Shop => 7,
            UnlockKind.Place => 8,
            UnlockKind.Secret => 9,
            UnlockKind.SetComplete or UnlockKind.Poster or UnlockKind.Accomplishment => 10,
            UnlockKind.Stamp => 11,
            _ => 12,
        };
    }
}

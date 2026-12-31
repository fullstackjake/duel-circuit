using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The campaign's moments around a duel: a versus screen before it (who you face, their deck and their opening line)
    /// and a results screen after it (their reaction, DP earned, circuit progress, and anything that just unlocked).
    /// </summary>
    public sealed class CampaignScenes : MonoBehaviour, IPadScreen
    {
        /// <summary>One side of the versus screen.</summary>
        public sealed class Side
        {
            public string Name = "", Title = "", Deck = "", DeckNote = "", Detail = "", Quote = "";
            public List<uint> Showcase = new List<uint>();
            /// <summary>Character ids whose portraits stand on this side (one, or two for a tag team).</summary>
            public List<string> Portraits = new List<string>();
            /// <summary>A label over the show-off cards ("CONTRABAND" in the alley), or none.</summary>
            public string ShowcaseLabel = "";
            /// <summary>
            /// A label over each show-off card by its position (No Limits: "UNBANNED" over a restored card, "CONTRABAND" over a
            /// pick, "" over the rest); set, it replaces <see cref="ShowcaseLabel"/>.
            /// </summary>
            public List<string> ShowcaseLabels = new List<string>();
            /// <summary>A chip at the bottom of the side (an alley stake: the card and its value), or none.</summary>
            public string Chip = "";
        }

        /// <summary>A scouting report on one opposing deck, as the Scout panel shows it.</summary>
        public sealed class Scout
        {
            public string Who = "", Deck = "", Plan = "", Counters = "", Turn = "";
            /// <summary>The character's id, "" when it's nobody's on the roster (an alley regular).</summary>
            public string Id = "";
            public List<string> Keys = new List<string>();
            /// <summary>Cards to build with against it, each with how many you own ("D.D. Crow (you have 2)").</summary>
            public List<string> Build = new List<string>();
        }

        /// <summary>
        /// The Stuck? advice's purchase (under its tips): own the deck it names. <see cref="Confirm"/> set: a second click on
        /// the same button within a few seconds buys it (it spends DP); else one click does. Not <see cref="Enabled"/>: dimmed,
        /// and a click says why (<see cref="Refused"/>).
        /// </summary>
        public sealed class StuckOffer
        {
            public string Label = "", Note = "", Confirm = "", ConfirmNote = "", Refused = "";
            public bool Enabled = true;
            public Action Act = () => { };
        }

        public sealed class Results
        {
            public string Headline = "", Quote = "", Speaker = "", Circuit = "";
            public bool Won;
            public List<(string what, int dp)> Earnings = new List<(string, int)>();
            public int TotalDp;
            /// <summary>One entry per match in the circuit: won at least once.</summary>
            public List<bool> Progress = new List<bool>();
            /// <summary>What the chips count and their header ("Round" and "FINAL PROGRESS" for the Every Era final).</summary>
            public string ProgressItem = "Match", ProgressTitle = "CIRCUIT PROGRESS";
            public string Record = "";
            /// <summary>Big news: circuit cleared, a circuit opened, new card shop sets, a new ban list.</summary>
            public List<string> Unlocks = new List<string>();
            /// <summary>EXP earned, the level now, and progress into it.</summary>
            public (int earned, int level, int into, int needed) Exp;
            /// <summary>An alley duel's stakes in place of the DP lines: what, how it went, in which color.</summary>
            public List<(string what, string value, Color color)> Stakes = new List<(string, string, Color)>();

            // ---- Rewards that feel like rewards (JAK-34 part R, REWARDS-UI-2026-11-30) ----

            /// <summary>The celebration the builder set (Clear or Crown; Quiet for a loss); null: worked out (<see cref="TierOf"/>).</summary>
            public RewardTier? Tier;
            /// <summary>The Clear or Crown ribbon's words ("CIRCUIT CLEARED · Rookie Cup"); Standout's come from the tally.</summary>
            public string Ribbon = "";
            /// <summary>The crown moment's lines (tier Crown): the over-line, the big word, what opens, the prize.</summary>
            public string CrownOver = "", CrownBig = "", CrownOpens = "", CrownPrize = "";
            /// <summary>The opponent's character id, for their portrait (none: a plate with <see cref="Speaker"/>).</summary>
            public string Portrait = "";
            /// <summary>The duel's tally (the facts strip, Standout), null in a replay or a recorded win; Known once decided.</summary>
            public DuelTally? Tally;
            public bool TallyKnown;
            /// <summary>What's next ("Next: Match 3 against Vera"), under the facts.</summary>
            public string Next = "";
            /// <summary>Lines that inform but give nothing (warnings drawn in T.Warn).</summary>
            public List<(string text, bool warn)> Notes = new List<(string, bool)>();
            /// <summary>The unlock cards Continue shows one at a time, typed beside <see cref="Unlocks"/> (null: filled when shown).</summary>
            public List<UnlockCard>? Cards;
            /// <summary>Where each of <see cref="Unlocks"/>'s lines went ("card:Level", "fold:Circuit", "tokens", "note", "next").</summary>
            public Dictionary<string, string> NewsOf = new Dictionary<string, string>();
            /// <summary>This match's chip, and whether this result lit it (it lands last in a clear's step), -1 none.</summary>
            public int ProgressAt = -1;
            public bool ProgressNew;
            /// <summary>The earning row that's the clear's prize (it counts last, with a brighter chime), -1 none.</summary>
            public int PrizeRow = -1;
            /// <summary>The profile's EXP after the duel (the count-up's bar fills from this less <see cref="Exp"/>'s earned), -1 unknown.</summary>
            public int ExpTotal = -1;
            /// <summary>The button that plays it again (a loss's primary) among custom buttons; -1: Rematch's place, or none for custom ones.</summary>
            public int RetryButton = -1;
            /// <summary>
            /// What Gus's Scorebook counted for this duel (CampaignState.AttachCareer): the badges, the BEST tags and, when it paid,
            /// the "Accomplishments" row (<see cref="CareerRow"/>, -1 none: it counts in 0.2 s and takes no slot of its own).
            /// </summary>
            public CareerResult? Career;
            public int CareerRow = -1;
            /// <summary>What the finisher chip adds ("(they had 2,300)": the last hit only just overshot), "" for nothing (AttachCareer).</summary>
            public string FinisherEcho = "";
        }

        private RectTransform _root = null!;
        private ICardDataProvider _cards = null!;

        /// <summary>The results last shown, for automated checks.</summary>
        public Results? LastResults;
        /// <summary>The versus screen's sides last shown, and the guests screen's rows, for automated checks.</summary>
        public (Side you, Side them)? LastVersus;
        public IReadOnlyList<GuestRow> LastGuestRows { get; private set; } = new List<GuestRow>();

        /// <summary>The deck line's width beside the deck arrows: it ends 70 px short of the "&lt;" (at 700 on a 1920 screen).</summary>
        private const float DeckLineWithArrows = 520;
        /// <summary>Where a side's "&lt;" deck arrow starts, from the side's left edge (1920 x 1080 layout).</summary>
        private const float DeckArrowAt = 620;
        private Text? _arrowsDeckLine;
        private float _arrowsDeckRight, _arrowsDeckGap;
        /// <summary>The side arrows: drawn this far above the line they step, this tall.</summary>
        private const float ArrowRise = 6, ArrowHeight = 44;
        /// <summary>
        /// For checks: where the lowest "&lt;" / "&gt;" button on the versus ends, as drawn, and where your side's detail (under the
        /// deck line) starts, both from the screen's top in 1920 x 1080 layout px.
        /// </summary>
        public (float arrowsBottom, float detailTop) VersusArrowsClear
        {
            get
            {
                var corners = new Vector3[4];
                _root.GetWorldCorners(corners);
                float top = corners[1].y, scale = (corners[1].y - corners[0].y) / Mathf.Max(1f, _root.rect.height);
                float Layout(float worldY) => (top - worldY) / Mathf.Max(0.0001f, scale);
                float bottom = 0;
                foreach (var rt in _arrowRects)
                {
                    if (rt == null) continue;
                    rt.GetWorldCorners(corners);
                    bottom = Mathf.Max(bottom, Layout(corners[0].y));
                }
                float detail = _youDetail != null ? Layout(WorldTop(_youDetail.rectTransform)) : -1;
                return (bottom, detail);
            }
        }
        private Text? _youDetail;
        private readonly List<RectTransform> _arrowRects = new List<RectTransform>();
        private static float WorldTop(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return c[1].y; }

        /// <summary>
        /// For checks: the last versus's deck line beside the arrows: its text, where its box ends and the room left to the
        /// "&lt;" arrow (layout px), the size it came out at, and whether all of it fits its box (none cut off). Read a frame
        /// after drawing. Null when that versus had no deck arrows.
        /// </summary>
        public (string text, float right, float gap, int size, bool whole)? VersusDeckFit
        {
            get
            {
                if (_arrowsDeckLine == null) return null;
                var t = _arrowsDeckLine;
                var plain = System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "");
                int size = t.cachedTextGenerator.fontSizeUsedForBestFit > 0
                    ? Mathf.RoundToInt(t.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, t.pixelsPerUnit)) : t.fontSize;
                var box = t.rectTransform.rect;
                bool whole = CardView.TextHeight(t, plain, size, box.width) <= box.height + 0.5f;
                return (plain, _arrowsDeckRight, _arrowsDeckGap, size, whole);
            }
        }

        /// <summary>The last results screen's EXP line under the bar, for automated checks.</summary>
        public string ExpLine { get; private set; } = "";

        /// <summary>"120 / 450 EXP to level 7"; "Max level" at the level cap (the EXP past it leads nowhere).</summary>
        public static string ExpToNext(int level, int into, int needed) =>
            level >= Leveling.MaxLevel ? "Max level" : $"{into} / {needed} EXP to level {level + 1}";

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        /// <summary>The screen's root (a Picker opened over it goes beside its canvas).</summary>
        public RectTransform? ScreenRoot => _root;
        /// <summary>The last versus screen's texts line ("" when none of your originals changes text there), for checks.</summary>
        public string TextsLine { get; private set; } = "";
        /// <summary>For automated checks: the buttons of the screen showing, by label.</summary>
        public Dictionary<string, Action> Buttons { get; } = new Dictionary<string, Action>();

        public void Init(ICardDataProvider cards)
        {
            _cards = cards;
            _root = Ui.Overlay(transform, "CampaignScenes", 14);
            _root.gameObject.SetActive(false);
#if ENABLE_INPUT_SYSTEM
            // The Highlight style: the found buttons, starting on the screen's primary (Duel!, the results' first choice).
            PadFocus.Zones(_root, new PadZone { Id = "scenes", Area = _root, StartAt = () => _padStart != null ? _padStart : _primaryButton != null ? (RectTransform)_primaryButton.transform : null });
            PadFocus.Register(this);
#endif
        }

        // ---- The controller's Highlight style (PadFocus) ---------------------------------------------------------------

        /// <summary>
        /// What the screen shows, for the Highlight style (the resolver names it "scenes:&lt;view&gt;", a Frame screen): "versus",
        /// "results", "guests", and since C4c (JAK-77, spec E.10.4 Part 1) "toss", "free", "lessons", "offer", "lessonresult" and
        /// "scout" (the report on its own); null for the others.
        /// </summary>
        public string? PadView { get; private set; }
        private string _versusCircuit = "", _versusMatch = "";
        /// <summary>The screen's red action (Duel!), the start of the Highlight style's focus.</summary>
        private RectTransform? _padStart;
        /// <summary>The coin toss shown last was won (Go first / Go second), not lost (Continue): its hint line.</summary>
        private bool _tossWon;

        /// <summary>
        /// For checks (`-padmutant s:&lt;name&gt;`, -padcheck's Scenes rows S1 to S11): the one Part 1 behaviour switched off ("" none):
        /// s:toss, s:free, s:lessons, s:offer, s:scout, s:back, s:tag, s:replays, s:prep. Set and cleared by those rows only.
        /// </summary>
        internal static string DebugPadMutant = "";

        /// <summary>A view's name for the Highlight style, unless a check's mutant switched that view off (then null: the pointer).</summary>
        private static string? PadViewUnless(string view, string mutant) => DebugPadMutant == mutant ? null : view;

        /// <summary>A moment that any button finishes is running (the crown, the count-up, an unlock card).</summary>
        public bool CeremonyRunning => IsOpen && (_crown != null || (_count != null && !_count.Done && _count.Start >= 0) || (_cardLayer != null && _cardAt >= 0));

        RectTransform IPadScreen.Owner => _root;
        bool IPadScreen.PadMove(Vector2Int dir, bool repeat) => CeremonyRunning; // nothing moves under a moment

        /// <summary>
        /// While a moment runs, A only finishes it (as any button does: Update reads it), never clicks under it; B is taken too
        /// (it never reaches the duel's prompt under the screen), except on an unlock card, where B stays its Skip all
        /// (DuelController.ControllerBack). Otherwise B is the view's (C4c, E.10.4 Part 1): Back on the versus page, the guests,
        /// Free Duel and the lessons list, "Lessons" on a lesson's result, Close on the scout report (on the versus page and the
        /// guests an open scouting panel closes first); nothing on the coin toss, the first-duel offer and the results (a choice
        /// is needed), but taken. Y on Free Duel: Random opponent. Every other button the screen has no use for (LB/RB, Y, View,
        /// LT/RT, R3) is taken and does nothing, so none reaches DuelController's handlers (the duel's prompt paged, its phase bar
        /// or Skip to my turn, between a match's games); A, X, Start and L3 are left to the frame, the pause and the style switch.
        /// Nothing while a Picker or the keyboard is open.
        /// </summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            if (CeremonyRunning)
            {
                if (action == PadAction.Select) return true;
                // An unlock card: B (Skip all) and Y (its action) are DuelController's, as before.
                if (UnlockShowing) return false;
                return action == PadAction.Back || Unused(action);
            }
            if (Picker.AnyOpen || PadView == null) return false;
            if (action == PadAction.Extra && PadView == "free")
            {
                if (DebugPadMutant == "s:free") return false;
                Run("Random opponent");
                return true;
            }
            if (action != PadAction.Back) return Unused(action);
            if (KeyConfirm.AnyOpen) return false;
            switch (PadView)
            {
                case "versus":
                case "guests":
                    if (DebugPadMutant == "s:back") return false;
                    if (_scouting != null) Run("Close scouting");
                    else Run("Back");
                    return true;
                case "free":
                    if (DebugPadMutant == "s:free") return false;
                    Run("Back");
                    return true;
                case "lessons":
                    if (DebugPadMutant == "s:lessons") return false;
                    Run("Back");
                    return true;
                case "lessonresult":
                    Run("Lessons");
                    return true;
                case "scout":
                    if (_scouting != null) Run("Close scouting");
                    return true;
                default:
                    return true; // the toss, the offer, the results: a choice is needed
            }
        }

        /// <summary>
        /// A button a scene screen has no use for, taken so it does nothing (LB/RB, Y, View, LT/RT, R3); never A, X, B, Start or L3.
        /// The check's mutant s:keys leaves them to fall through (as before the fix round).
        /// </summary>
        internal static bool Unused(PadAction action) => DebugPadMutant != "s:keys"
            && action is PadAction.PagePrev or PadAction.PageNext or PadAction.Extra or PadAction.Terms or PadAction.Ask or PadAction.CheckField or PadAction.Reader;

        /// <summary>A button of the screen showing, by its label (as a click on it does); nothing when there's none.</summary>
        private void Run(string label)
        {
            if (Buttons.TryGetValue(label, out var act)) act();
        }

        string? IPadScreen.PadLegend
        {
            get
            {
                if (CeremonyRunning) return "Any button  finish";
                switch (PadView)
                {
                    case "toss":
                        return _tossWon
                            ? ControllerBindings.Cached("scenes.toss", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}")
                            : ControllerBindings.Cached("scenes.tosslost", () => $"{ControllerBindings.Label(PadAction.Select)}  continue  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "free":
                        return ControllerBindings.Cached("scenes.free", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
                            + $"{ControllerBindings.Label(PadAction.Extra)}  random  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "lessons":
                        return ControllerBindings.Cached("scenes.lessons", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
                            + $"D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "offer":
                        return ControllerBindings.Cached("scenes.offer", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "lessonresult":
                        return ControllerBindings.Cached("scenes.lessonresult", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  lessons  ·  "
                            + $"D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "scout":
                        // (No right-stick entry: the report is a fixed panel sized to the screen, with no scroll view to scroll.)
                        return ControllerBindings.Cached("scenes.scout", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  close  ·  "
                            + $"{ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "versus":
                    case "guests":
                        // (The style's own line would offer LB/RB, which these screens take and leave unused.)
                        return ControllerBindings.Cached("scenes.versus", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
                            + $"D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    case "results":
                        return ControllerBindings.Cached("scenes.results", () => $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");
                    default:
                        return null;
                }
            }
        }

        /// <summary>
        /// The Highlight style's focus goes to a button: now when the pad is driving (or once the button can be reached), else
        /// when the pad next takes over on this screen (<see cref="PadStartWhenDriving"/>): a mouse at work moves no focus, and
        /// the focus memory of an earlier visit doesn't win over the screen's start.
        /// </summary>
        private void PadFocusOn(Component? target)
        {
            _padWanted = null;
#if ENABLE_INPUT_SYSTEM
            if (target == null || !(target.transform is RectTransform rt)) return;
            if (PadFocus.Driving) PadFocus.FocusOn(rt);
            else _padWanted = rt;
#endif
        }

        /// <summary>A start the pad wasn't driving for when it was drawn (PadFocusOn): taken when the pad drives this screen; a new screen drops it.</summary>
        private RectTransform? _padWanted;

        /// <summary>Called every frame: the start waiting for the pad, once it drives with this screen in front.</summary>
        private void PadStartWhenDriving()
        {
#if ENABLE_INPUT_SYSTEM
            if (_padWanted == null || !PadFocus.Driving || PadFocus.FrontRoot != _root) return;
            var target = _padWanted;
            _padWanted = null;
            if (target != null && target.gameObject.activeInHierarchy) PadFocus.FocusOn(target);
#endif
        }

        public void Close() => _root.gameObject.SetActive(false);

        private RectTransform Fresh()
        {
            for (int i = _root.childCount - 1; i >= 0; i--) Destroy(_root.GetChild(i).gameObject);
            Buttons.Clear();
            _arrowRects.Clear();
            _youDetail = null;
            _arrowsDeckLine = null;
            _deckBox = null;
            _scouting = null;
            _scoutClose = null;
            // A results screen's moments and cards go with it.
            _count = null;
            _crown = null;
            _crownBig = null;
            _crownParts.Clear();
            _cardLayer = null;
            _card = null;
            _cardAt = -1;
            _awayNext = -1;
            _cardEntering = false;
            _primaryButton = null;
            _padStart = null;
            _padWanted = null;
            PadView = null;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Ui.Image(Ui.Stretched("Background", _root, Vector2.zero, Vector2.one), UiTheme.Current.Deep);
            return _root;
        }

        private RectTransform Button(float x, float y, float w, float h, string label, Action onClick, int size = 22, Color? color = null)
        {
            Action act = () => { Close(); onClick(); };
            var button = Ui.BoxButton(_root, x, y, w, h, label, act, Mathf.Max(UiTheme.Mapped(size), UiTheme.Size(TextRole.Label)));
            button.targetGraphic.color = color ?? UiTheme.Current.Button;
            Buttons[label] = act;
            if (color is Color c && c == UiTheme.Current.Primary) _padStart = (RectTransform)button.transform;
            return (RectTransform)button.transform;
        }

        // ---------------------------------------------------------------- Versus

        /// <summary>
        /// Before a duel: your side against theirs. <paramref name="scouts"/> adds a Scout button (a report on each of their
        /// decks); <paramref name="stuck"/>, when not empty, puts that advice on top of it (after a run of losses), and opens it at
        /// once unless <paramref name="quiet"/> (the screen shown again after the deck arrows).
        /// </summary>
        public void ShowVersus(string circuit, string match, Side you, Side them, Action start, Action back, Action<int>? cycleDeck = null,
            List<Scout>? scouts = null, List<string>? stuck = null, bool quiet = false, StuckOffer? offer = null, string note = "", string arrowsHint = "",
            string texts = "", (string label, Action click)? action = null, Action? openDeck = null)
        {
            // The same match's versus drawn again (a deck stepped or picked) keeps the Highlight focus where it was; a new one starts on Duel!.
            bool again = IsOpen && PadView == "versus" && circuit == _versusCircuit && match == _versusMatch;
            _versusCircuit = circuit;
            _versusMatch = match;
            var root = Fresh();
            var T = UiTheme.Current;
            PadView = "versus";
            LastVersus = (you, them);
            _arrowsDeckLine = null;
            _openDeck = cycleDeck != null ? openDeck : null;
            Ui.Image(Ui.Box(root, 0, 0, 1920, 120), T.Base);
            Typography.Strong(Ui.Text(Ui.Box(root, 0, 18, 1920, 50), circuit.ToUpperInvariant(), TextRole.Title, T.Sign));
            Ui.Text(Ui.Box(root, 0, 68, 1920, 34), match, TextRole.Label, T.TextMuted);

            DrawSide(you, 80, Ui.Hex("#4C8DFF"), arrows: cycleDeck != null, openDeck: _openDeck);
            DrawSide(them, 1060, Ui.Hex("#FF5A5A"));
            var vs = Ui.Text(Ui.Box(root, 860, 360, 200, 160), "VS", TextRole.Display, T.Text);
            Typography.Strong(vs);
            vs.gameObject.AddComponent<Outline>().effectColor = T.Scrim.WithAlpha(0.8f);

            // Originals in your deck this table plays as current text (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 5.5): a note
            // under your side, never a refusal.
            TextsLine = texts;
            if (texts.Length > 0)
            {
                var line = Ui.Text(Ui.Box(root, 80, 904, 780, 36), texts, TextRole.Body, T.Warn, TextAnchor.MiddleLeft); // two Floor lines fit: a long list of names used to be cut
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = UiTheme.Floor;
                line.resizeTextMaxSize = UiTheme.Size(TextRole.Body);
            }

            Button(760, 940, 400, 80, "Duel!", start, 32, T.Primary);
            Button(80, 960, 180, 56, "Back", back, 20);
            // A fix the screen offers for your deck (the Alley's "Make it Alley-legal"), between Back and Duel!.
            if (action is { } extra) Button(280, 960, 320, 56, extra.label, extra.click, 20);
            // Your deck: your own campaign decks, then the recipes you can borrow (loaners).
            if (cycleDeck != null)
            {
                Arrow(80 + DeckArrowAt, 650, "<", () => cycleDeck(-1));
                Arrow(80 + DeckArrowAt + 80, 650, ">", () => cycleDeck(+1));
                // (After a purchase on the Stuck? panel, what it did, in its place.)
                var hint = Ui.Text(Ui.Box(root, 110, 836, 700, 40), note.Length > 0 ? note : arrowsHint.Length > 0 ? arrowsHint
                    : _openDeck != null ? "Change deck: pick one of yours, or borrow a recipe you've unlocked (a loaner win pays half DP)."
                    : "Arrows: switch decks, or borrow a recipe you've unlocked (a loaner win pays half DP).", TextRole.Small,
                    note.Length > 0 ? T.Good : T.TextFaint, TextAnchor.MiddleLeft);
                hint.supportRichText = true;
                hint.resizeTextForBestFit = true;
                hint.resizeTextMinSize = UiTheme.Floor; // two lines at the floor fit
                hint.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            }
            if (scouts != null && scouts.Count > 0)
            {
                void Open() => ShowScouting(scouts, stuck ?? new List<string>(), null, offer);
                Ui.BoxButton(root, 1660, 960, 180, 56, stuck != null && stuck.Count > 0 ? "Stuck? Scout" : "Scout", Open, TextRole.Label).targetGraphic.color = T.Button;
                Buttons["Scout"] = Open;
                if (stuck != null && stuck.Count > 0 && !quiet) Open();
            }
            if (!again) PadFocusOn(_padStart);
        }

        /// <summary>The scouting panel over the versus screen: a column per opposing deck, and advice when you're stuck.</summary>
        public bool ScoutingOpen => _scouting != null;
        private RectTransform? _scouting;

        /// <summary>
        /// The scouting panel on its own (from the campaign screen or the guests, before you choose to duel): Close goes
        /// <paramref name="back"/>. <paramref name="over"/>: on top of the screen showing now (the guests) instead of a fresh one.
        /// </summary>
        public void ShowScoutReport(List<Scout> scouts, Action back, bool over = false)
        {
            if (!over) Fresh();
            ShowScouting(scouts, new List<string>(), over ? null : () => { Close(); back(); });
            // On its own (the campaign page, Kit's bus, a bracket, the Weekend Cup): a Frame screen of its own, starting on Close.
            if (over) return;
            PadView = PadViewUnless("scout", "s:scout");
            PadFocusOn(_scoutClose);
        }

        /// <summary>The scouting panel's Close, as last drawn (null: none); for the Highlight style's start and for checks.</summary>
        private RectTransform? _scoutClose;
        internal RectTransform? DebugScoutClose => _scoutClose;

        private void ShowScouting(List<Scout> scouts, List<string> stuck, Action? closed, StuckOffer? offer = null)
        {
            var T = UiTheme.Current;
            if (_scouting != null) Destroy(_scouting.gameObject);
            var overlay = Ui.Stretched("Scouting", _root, Vector2.zero, Vector2.one);
            _scouting = overlay;
            var shown = scouts.Select(s => s.Id).Where(id => id.Length > 0).Distinct().ToList();
            if (shown.Count > 0) ScoutShown?.Invoke(shown);
            Ui.Image(overlay, T.Scrim.WithAlpha(0.82f));
            // Sized to its content once the text is in (centered, Close at the bottom), up to the screen's height.
            const float MaxHeight = 1040;
            var panel = Ui.Box(overlay, 200, 20, 1520, MaxHeight);
            Ui.Pane(panel, T.PanelDeep);
            float top = 24;
            if (stuck.Count > 0)
            {
                Typography.Strong(Ui.Text(Ui.Box(panel, 40, top, 1440, 40), "STUCK? HERE'S WHAT HELPS", TextRole.Heading, T.Gold, TextAnchor.MiddleLeft));
                // The first line says why it opened; the rest are the tips.
                var text = string.Join("\n", stuck.Select((s, i) => i == 0 ? s : "•  " + s));
                var tips = Ui.Text(Ui.Box(panel, 40, top + 44, 1440, 25 * stuck.Count + 10), text, TextRole.Body, T.TextBright, TextAnchor.UpperLeft);
                tips.supportRichText = true;
                top += 74 + 25 * stuck.Count;
                if (offer != null)
                {
                    OfferRow(panel, top, offer);
                    top += 84;
                }
            }
            Typography.Strong(Ui.Text(Ui.Box(panel, 40, top, 1440, 40), "SCOUTING REPORT", TextRole.Heading, T.Info, TextAnchor.MiddleLeft));
            top += 50;
            float width = (1440 - 40 * (scouts.Count - 1)) / (float)scouts.Count, bodyTop = top + 40, tallest = 0;
            var bodies = new List<Text>();
            for (int i = 0; i < scouts.Count; i++)
            {
                var s = scouts[i];
                float x = 40 + i * (width + 40);
                Typography.Strong(Ui.Text(Ui.Box(panel, x, top, width, 34), $"{s.Who}: {s.Deck}", TextRole.Subhead, T.Text, TextAnchor.MiddleLeft));
                var lines = new List<string>();
                if (s.Plan.Length > 0) lines.Add(s.Plan);
                if (s.Keys.Count > 0) lines.Add($"<color={T.GoldHex}>Watch for:</color> {string.Join(" · ", s.Keys)}");
                if (s.Counters.Length > 0) lines.Add($"<color={T.GoodHex}>What beats it:</color> {s.Counters}");
                if (s.Build.Count > 0) lines.Add($"<color={T.VioletSoftHex}>Build against it:</color> {string.Join(" · ", s.Build)}");
                if (s.Turn.Length > 0) lines.Add($"<color={T.InfoHex}>If you win the toss:</color> {s.Turn}");
                var body = Ui.Text(Ui.Box(panel, x, bodyTop, width, MaxHeight - bodyTop - 100), string.Join("\n\n", lines), TextRole.Body,
                    T.TextSoft, TextAnchor.UpperLeft);
                body.supportRichText = true;
                bodies.Add(body);
                tallest = Mathf.Max(tallest, body.preferredHeight);
            }
            float height = Mathf.Clamp(bodyTop + tallest + 120, 400, MaxHeight);
            panel.sizeDelta = new Vector2(1520, height);
            panel.anchoredPosition = new Vector2(200, -(1080 - height) / 2);
            foreach (var column in bodies) column.rectTransform.sizeDelta = new Vector2(width, height - bodyTop - 100);
            void CloseScouting()
            {
                if (_scouting != null) Destroy(_scouting.gameObject);
                _scouting = null;
                closed?.Invoke();
            }
            _scoutClose = (RectTransform)Ui.BoxButton(panel, 1520 / 2 - 110, height - 76, 220, 56, "Close", CloseScouting, TextRole.Label).transform;
            Buttons["Close scouting"] = CloseScouting;
        }

        /// <summary>
        /// The Stuck? purchase row: a gold-edged secondary button (Duel! stays the screen's one red action) and a line beside
        /// it saying what it does. A purchase arms on the first click (gold, "Confirm") and goes through on the second, within
        /// <see cref="ConfirmSeconds"/>.
        /// </summary>
        private void OfferRow(RectTransform panel, float top, StuckOffer offer)
        {
            var T = UiTheme.Current;
            var row = Ui.Box(panel, 40, top - 6, 1440, 72);
            Ui.Image(row, T.RowB);
            Ui.Image(Ui.Box(row, 0, 0, 4, 72), T.Highlight).raycastTarget = false;
            var status = Ui.Text(Ui.Box(row, 416, 6, 1008, 60), offer.Note, TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            status.supportRichText = true;
            status.resizeTextForBestFit = true;
            status.resizeTextMinSize = 14;
            status.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
            Button? button = null;
            Text? label = null;
            float armedAt = -1;
            void Show(bool armed)
            {
                armedAt = armed ? Time.realtimeSinceStartup : -1;
                button!.targetGraphic.color = armed ? T.Highlight : T.Button;
                label!.text = armed ? offer.Confirm : offer.Label;
                label.color = armed ? T.OnAccent : T.Text;
                status.text = armed ? offer.ConfirmNote : offer.Note;
            }
            void Click()
            {
                if (!offer.Enabled) { status.text = offer.Refused; return; }
                if (offer.Confirm.Length > 0 && (armedAt < 0 || Time.realtimeSinceStartup - armedAt > ConfirmSeconds))
                {
                    Show(true);
                    StartCoroutine(Disarm(armedAt));
                    return;
                }
                // (A double-click isn't a confirmation: the second click has to come a moment after the button turns gold.)
                if (offer.Confirm.Length > 0 && Time.realtimeSinceStartup - armedAt < ConfirmDelay) return;
                offer.Act();
            }
            System.Collections.IEnumerator Disarm(float armed)
            {
                yield return new WaitForSecondsRealtime(ConfirmSeconds);
                if (button != null && armedAt == armed) Show(false);
            }
            button = Ui.BoxButton(row, 16, 8, 380, 56, offer.Label, Click, TextRole.Label);
            label = button.GetComponentInChildren<Text>();
            var edge = button.targetGraphic.gameObject.AddComponent<Outline>();
            edge.effectColor = T.Highlight;
            edge.effectDistance = new Vector2(2, -2);
            if (!offer.Enabled) button.gameObject.AddComponent<CanvasGroup>().alpha = 0.4f;
            Buttons["Own stuck deck"] = Click;
        }

        /// <summary>How long a purchase stays armed for its confirming click, and how soon that click may come.</summary>
        public const float ConfirmSeconds = 5f, ConfirmDelay = 0.4f;

        // ---------------------------------------------------------------- Coin toss

        /// <summary>
        /// Before a duel: the coin toss. The coin spins (it doesn't with Reduced motion), then whoever won chooses who
        /// takes the first turn: you with Go first / Go second, the other side's choice shown with Continue (it carries
        /// on by itself after a moment). <paramref name="done"/> gets whether you (the left side) go first. A best-of-three's
        /// later game has no toss of its own: the last game's loser chooses (<paramref name="title"/> "GAME 2", its
        /// <paramref name="subtitle"/>, and <paramref name="won"/> "lost game 1" for "won the toss"). <paramref name="noCoin"/>:
        /// no coin at all, no coin sounds, the choice at once (First Light's call, DAYTIME-SPEC 13.1). <paramref name="subtitle2"/>:
        /// a second subtitle line, Small and muted, under the first (the missed First Light's).
        /// </summary>
        public void ShowCoinToss(string you, string them, bool youWin, bool themFirst, string hint, Action<bool> done,
            string title = "COIN TOSS", string subtitle = "The winner chooses who takes the first turn.", string won = "won the toss",
            bool noCoin = false, string subtitle2 = "")
        {
            var root = Fresh();
            var T = UiTheme.Current;
            // The Highlight style: a Frame screen; its buttons come after the coin's flight (the frame finds them then).
            PadView = PadViewUnless("toss", "s:toss");
            _tossWon = youWin;
            Ui.Image(Ui.Box(root, 0, 0, 1920, 120), T.Base);
            Typography.Strong(Ui.Text(Ui.Box(root, 0, 18, 1920, 50), title, TextRole.Title, T.Sign));
            Ui.Text(Ui.Box(root, 0, 68, 1920, 34), subtitle, TextRole.Label, T.TextMuted);
            if (subtitle2.Length > 0)
            {
                // Inside the header band (the subtitle's box ends at 102, the band at 120).
                var line2Box = Ui.Box(root, 0, 98, 1920, 24);
                line2Box.name = "TossLine2";
                Ui.OneLine(Ui.Text(line2Box, subtitle2, TextRole.Small, T.TextMuted), UiTheme.Floor);
            }
            // The coin: art/coin's two faces (blue for the left side, red for the right, like the board), or a plain
            // gold coin marked Y and T without them. It flies up and flips end over end inside its box.
            var coin = Ui.Box(root, 830, 190, 260, 260);
            var (blueFace, redFace) = CoinFaces();
            var flier = Ui.Placed("Coin", coin, Vector2.zero, new Vector2(260, 260));
            if (noCoin) coin.gameObject.SetActive(false); // (kept, inactive: the flight below reads it)
            RawImage? art = null;
            Text? face = null;
            if (blueFace != null && redFace != null)
            {
                art = flier.gameObject.AddComponent<RawImage>();
                art.texture = blueFace;
            }
            else
            {
                flier.sizeDelta = new Vector2(200, 200);
                Ui.Image(flier, Ui.Hex("#D8A93A"));
                var edge = flier.gameObject.AddComponent<Outline>();
                edge.effectColor = Ui.Hex("#7A5A12");
                edge.effectDistance = new Vector2(4, -4);
                face = Ui.Text(flier, "?", TextRole.Display, Ui.Hex("#5A3F0A"));
                Typography.Strong(face);
            }
            void ShowFace(bool left)
            {
                if (art != null) art.texture = left ? blueFace : redFace;
                if (face != null) face.text = left ? "Y" : "T";
            }
            var result = Ui.Text(Ui.Box(root, 260, 500, 1400, 60), "", TextRole.Title, T.Text);
            Typography.Strong(result);
            var detail = Ui.Text(Ui.Box(root, 260, 566, 1400, 90), "", TextRole.Label, T.TextSoft);
            detail.supportRichText = true;
            const string First = "Going first: set up before they can act (no draw and no attack on turn 1).";
            const string Second = "Going second: a sixth card, and the first chance to attack and break their setup.";
            // Once only: a click and the automatic Continue mustn't both start the duel.
            bool chosen = false;
            void Choose(bool youFirst) { if (chosen) return; chosen = true; done(youFirst); }
            StartCoroutine(Toss());

            System.Collections.IEnumerator Toss()
            {
                // Up and down again, flipping end over end, landing on the winner's side (the winner's face up last).
                const float Flight = 1.3f;
                if (!FxSettings.ReducedMotion && !noCoin) Sounds.Play("coin_spin", 0.8f);
                if (!FxSettings.ReducedMotion && !noCoin)
                    for (float t = 0; t < Flight && flier != null; t += Time.unscaledDeltaTime)
                    {
                        float k = t / Flight;
                        float spin = k * 7f * Mathf.PI; // three and a half turns
                        float flip = Mathf.Cos(spin);
                        flier.localScale = new Vector3(1, Mathf.Max(0.04f, Mathf.Abs(flip)), 1) * (1f + 0.25f * Mathf.Sin(k * Mathf.PI));
                        flier.anchoredPosition = new Vector2(0, Mathf.Sin(k * Mathf.PI) * 150f);
                        // Three and a half turns end on the other face: start on the loser's so it lands on the winner's.
                        ShowFace((flip >= 0) != youWin);
                        yield return null;
                    }
                if (flier == null) yield break;
                flier.localScale = Vector3.one;
                flier.anchoredPosition = Vector2.zero;
                ShowFace(youWin);
                if (!noCoin) Sounds.Play("coin_land", 0.7f);
                Sounds.PlayLater(0.12f, youWin ? "win" : "turn");
                if (youWin)
                {
                    result.text = $"{you} {won}!";
                    detail.text = $"{First}\n{Second}" + (hint.Length > 0 ? $"\n<color={T.GoldHex}>{hint}</color>" : "");
                    // Neither side is pushed unless the tip recommends one.
                    int tipped = TipSide(hint);
                    var goFirst = Button(560, 700, 360, 80, "Go first", () => Choose(true), 28, tipped == 1 ? T.Primary : T.Button);
                    Button(1000, 700, 360, 80, "Go second", () => Choose(false), 28, tipped == 2 ? T.Primary : T.Button);
                    // The Highlight style starts on the side the tip names (the red one), else on Go first.
                    if (_padStart == null) _padStart = goFirst;
                    PadFocusOn(_padStart);
                    yield break;
                }
                var other = you == "You" ? "you" : you;
                result.text = $"{them} {won} and {(themFirst ? "goes first" : $"lets {other} go first")}.";
                detail.text = you != "You" ? "" : themFirst ? Second.Replace("Going second", "You go second") : First.Replace("Going first", "You go first");
                Button(760, 700, 400, 80, "Continue", () => Choose(!themFirst), 28, T.Primary);
                PadFocusOn(_padStart);
                // On by itself after a moment, unless clicked (or another screen has replaced this one: the coin is gone).
                // It closes the screen first, as the button does: without that the duel started under the coin screen.
                yield return new WaitForSecondsRealtime(2.5f);
                if (!chosen && IsOpen && flier != null) { Close(); Choose(!themFirst); }
            }
        }

        /// <summary>The side a toss tip recommends: 1 first, 2 second, 0 neither (whichever the tip names first).</summary>
        private static int TipSide(string hint)
        {
            int At(params string[] words) => words.Select(w => hint.IndexOf(w, StringComparison.OrdinalIgnoreCase)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();
            int first = At("go first", "going first"), second = At("go second", "going second");
            if (first >= 0 && (second < 0 || first < second)) return 1;
            return second >= 0 ? 2 : 0;
        }

        private static bool _coinLoaded;
        private static Texture2D? _blueFace, _redFace;

        /// <summary>
        /// The coin's faces: you.png (blue, the left side) and them.png (red) from the game's StreamingAssets/coin, or
        /// the repo's art/coin when run from the editor. Null when missing.
        /// </summary>
        private static (Texture2D? blue, Texture2D? red) CoinFaces()
        {
            if (_coinLoaded) return (_blueFace, _redFace);
            _coinLoaded = true;
            Texture2D? Load(string name)
            {
                foreach (var folder in new[]
                         {
                             System.IO.Path.Combine(Application.streamingAssetsPath, "coin"),
                             System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "art", "coin")),
                         })
                {
                    var path = System.IO.Path.Combine(folder, name + ".png");
                    if (!System.IO.File.Exists(path)) continue;
                    var tex = new Texture2D(2, 2) { wrapMode = TextureWrapMode.Clamp };
                    if (tex.LoadImage(System.IO.File.ReadAllBytes(path))) return tex;
                }
                return null;
            }
            _blueFace = Load("you");
            _redFace = Load("them");
            return (_blueFace, _redFace);
        }

        // ---------------------------------------------------------------- Free Duel

        /// <summary>
        /// Free Duel setup, versus style: each side's duelist and deck, each a select box that opens its Picker (PICKERS spec
        /// A6: <paramref name="character"/> and <paramref name="deck"/> open them for a seat; the left side can be you), then
        /// Duel! (or Watch, when two characters play), a random opponent, or Back. Buttons "duelist0/1" and "deck0/1" for checks.
        /// </summary>
        public void ShowFreeDuel(Side left, Side right, bool youPlay, Action<int> character, Action<int> deck, Action random,
            Action start, Action back)
        {
            var root = Fresh();
            var T = UiTheme.Current;
            // The Highlight style: a Frame screen starting on Duel! / Watch; redrawn after a Picker's choice or Random opponent, the
            // frame keeps its item by key (label and place).
            PadView = "free";
            Ui.Image(Ui.Box(root, 0, 0, 1920, 120), T.Base);
            Typography.Strong(Ui.Text(Ui.Box(root, 0, 18, 1920, 50), "FREE DUEL", TextRole.Title, T.Sign));
            Ui.Text(Ui.Box(root, 0, 68, 1920, 34), "Pick who plays and with which deck. The left side can be you, or a character to watch.", TextRole.Label,
                T.TextMuted);
            // Each side's deck line is a select box (its Picker); "arrows: true" keeps the deck line's room as it was beside the
            // arrows these replaced (the line ends short of where the "<" stood).
            _freeBoxes.Clear();
            DrawSide(left, 80, Ui.Hex("#4C8DFF"), arrows: true, openDeck: () => deck(0));
            _freeBoxes["deck0"] = _deckBox;
            Buttons["deck0"] = () => deck(0);
            DrawSide(right, 1060, Ui.Hex("#FF5A5A"), arrows: true, openDeck: () => deck(1));
            _freeBoxes["deck1"] = _deckBox;
            Buttons["deck1"] = () => deck(1);
            Buttons.Remove("Change deck");
            var vs = Ui.Text(Ui.Box(root, 860, 360, 200, 160), "VS", TextRole.Display, T.Text);
            Typography.Strong(vs);
            vs.gameObject.AddComponent<Outline>().effectColor = T.Scrim.WithAlpha(0.8f);
            // The duelist's select box where the name's arrows stood (beside the name): it opens CHOOSE A DUELIST.
            for (int seat = 0; seat < 2; seat++)
            {
                float x = seat == 0 ? 80 : 1060;
                int s = seat;
                var box = Picker.SelectBox(_root, x + 620, 186 - ArrowRise, 144, ArrowHeight, "", () => character(s), "Choose a duelist", 144, "Change ▾");
                box.name = $"DuelistBox{s}";
                _freeBoxes[$"duelist{s}"] = box;
                Buttons[$"duelist{s}"] = () => character(s);
            }
            Button(760, 940, 400, 80, youPlay ? "Duel!" : "Watch", start, 32, T.Primary);
            Button(1200, 950, 300, 60, "Random opponent", random, 20);
            Button(80, 960, 180, 56, "Back", back, 20);
        }

        private void Arrow(float x, float y, string label, Action click)
        {
            var T = UiTheme.Current;
            // Level with the line it steps (the deck line at 650 is 36 tall), and ending above the detail under it (at 690):
            // a 52-tall arrow ran down over the detail's first line ("last picked on a" under the "<").
            var b = Ui.BoxButton(_root, x, y - ArrowRise, 64, ArrowHeight, label, click, TextRole.Heading);
            b.targetGraphic.color = T.Button;
            Buttons[$"{label}@{x}:{y}"] = click;
            _arrowRects.Add((RectTransform)b.transform);
        }

        /// <summary>The Free Duel's select boxes ("duelist0", "deck1"...), as last drawn.</summary>
        private readonly Dictionary<string, RectTransform?> _freeBoxes = new Dictionary<string, RectTransform?>();

        /// <summary>For checks: the centre on screen of a Free Duel select box ("duelist0", "duelist1", "deck0", "deck1"); null when not drawn.</summary>
        public Vector2? DebugFreeBoxOnScreen(string key) => _freeBoxes.TryGetValue(key, out var rt) && rt != null && rt.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)) : (Vector2?)null;

        /// <summary>For checks: a Free Duel select box itself ("duelist0", "deck1"...), as last drawn; null when not drawn.</summary>
        internal RectTransform? DebugFreeBox(string key) => _freeBoxes.TryGetValue(key, out var rt) && rt != null ? rt : null;

        /// <summary>For checks: the button of the screen showing with this label (its RectTransform), or null.</summary>
        internal RectTransform? DebugButton(string label)
        {
            if (_root == null) return null;
            foreach (var b in _root.GetComponentsInChildren<UnityEngine.UI.Button>())
                if (b.GetComponentInChildren<Text>() is Text t && t.text == label) return (RectTransform)b.transform;
            return null;
        }

        /// <summary>The versus deck line's Picker (PICKERS spec B.1): its select box opens it; null when that versus has none.</summary>
        private Action? _openDeck;
        private RectTransform? _deckBox;

        /// <summary>For checks: the versus deck line's select box (its centre on screen; null when none), and opening it as a click does.</summary>
        public Vector2? DebugDeckBoxOnScreen => _deckBox != null && _deckBox.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, _deckBox.TransformPoint(_deckBox.rect.center)) : (Vector2?)null;
        public bool DebugOpenDeck()
        {
            if (_openDeck == null || !IsOpen) return false;
            _openDeck();
            return true;
        }

        /// <summary>The select box's width beside the deck arrows (it ends 20 px short of the "&lt;"), and its "Change ▾" segment.</summary>
        private const float DeckBoxWidth = 570, DeckBoxSegment = 150;

        /// <summary>
        /// One side of the versus screen; <paramref name="arrows"/>: the deck arrows sit at the end of its deck line;
        /// <paramref name="openDeck"/>: the deck line is a select box that opens the deck Picker.
        /// </summary>
        private void DrawSide(Side side, float x, Color accent, bool arrows = false, Action? openDeck = null)
        {
            var T = UiTheme.Current;
            var panel = Ui.Box(_root, x, 160, 780, 740);
            Ui.Pane(panel, T.PanelDeep);
            Ui.Image(Ui.Box(panel, 0, 0, 780, 6), accent);
            var name = Ui.Text(Ui.Box(panel, 30, 26, 720, 54), side.Name, TextRole.Title, T.Text, TextAnchor.MiddleLeft);
            Typography.Strong(name);
            if (side.Title.Length > 0)
                Typography.Italic(Ui.Text(Ui.Box(panel, 30, 80, 720, 32), side.Title, TextRole.Label, T.TextSoft, TextAnchor.MiddleLeft));

            // The duelists' portraits with two of their cards beside them; without portraits, three cards.
            var portraits = side.Portraits.Where(YgoCampaign.Game.Portraits.Has).ToList();
            int cardCount = portraits.Count > 0 ? 2 : 3;
            float cardX = 30, cardW = 230, cardH = 336, cardY = 134, gap = 250;
            if (portraits.Count > 0)
            {
                float each = portraits.Count == 1 ? 420 : 250;
                for (int i = 0; i < portraits.Count; i++)
                    YgoCampaign.Game.Portraits.Place(Ui.Box(panel, 20 + i * 180, 112, each, 368), portraits[i], mirror: x > 900);
                cardX = portraits.Count == 1 ? 460 : 470;
                cardW = 140; cardH = 204; cardY = 200; gap = 152;
            }
            if (side.ShowcaseLabels.Count == 0 && side.ShowcaseLabel.Length > 0 && side.Showcase.Count > 0)
            {
                // A sign over the cards (neon is for signs): what they're showing off.
                var label = Ui.Text(Ui.Box(panel, cardX, cardY - 26, 3 * gap, 24), side.ShowcaseLabel, TextRole.Small, T.Sign, TextAnchor.LowerLeft);
                Typography.Strong(label);
            }
            for (int i = 0; i < side.Showcase.Count && i < cardCount; i++)
            {
                // A sign over this card (No Limits: UNBANNED over a restored card, CONTRABAND over a pick).
                if (i < side.ShowcaseLabels.Count && side.ShowcaseLabels[i].Length > 0)
                {
                    var over = Ui.Text(Ui.Box(panel, cardX + i * gap, cardY - 26, cardW, 24), side.ShowcaseLabels[i], TextRole.Small, T.Sign, TextAnchor.LowerLeft);
                    Typography.Strong(over);
                    over.resizeTextForBestFit = true;
                    over.resizeTextMinSize = UiTheme.Floor;
                    over.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
                }
                var slot = Ui.Box(panel, cardX + i * gap, cardY, cardW, cardH);
                Ui.Well(slot, T.Well);
                // The picture, or the plain card (foiled as a picture is).
                var image = Ui.Stretched("Art", slot, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                image.raycastTarget = false;
                var info = _cards.Get(side.Showcase[i]);
                CardFace.Draw(image, side.Showcase[i], info, new Vector2(cardW, cardH));
                CardFoil.Apply(image, info, 1f);
            }

            // (Well short of the deck arrows, shrinking to fit: a tag team's two deck names are long, and a line that ran to
            // the arrows read as running into the "<".)
            float deckWidth = arrows ? DeckLineWithArrows : 720;
            var line = $"Deck: <b>{side.Deck}</b>{(side.DeckNote.Length > 0 ? $"  <color={T.TextDimHex}>{side.DeckNote}</color>" : "")}";
            Text deck;
            if (openDeck != null)
            {
                // The deck line is the select box (level with the arrows beside it): "Deck: <title>  <note>" and "Change ▾".
                var box = Picker.SelectBox(panel, 30, 484, DeckBoxWidth, ArrowHeight, line, openDeck, "Choose a deck", DeckBoxSegment, "Change ▾");
                _deckBox = box;
                Buttons["Change deck"] = openDeck;
                deck = box.Find("Label").GetComponentInChildren<Text>();
                deckWidth = DeckBoxWidth - DeckBoxSegment - 22;
                if (arrows && _arrowsDeckLine == null) { _arrowsDeckLine = deck; _arrowsDeckRight = x + 30 + 14 + deckWidth; _arrowsDeckGap = x + DeckArrowAt - _arrowsDeckRight; }
            }
            else
            {
                deck = Ui.Text(Ui.Box(panel, 30, 490, deckWidth, 36), line, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
                deck.supportRichText = true;
                deck.resizeTextForBestFit = true;
                deck.resizeTextMinSize = UiTheme.Floor;
                deck.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
            }
            // (For the checks: the first side drawn with arrows, yours.)
            if (arrows && _arrowsDeckLine == null) { _arrowsDeckLine = deck; _arrowsDeckRight = x + 30 + deckWidth; _arrowsDeckGap = x + DeckArrowAt - _arrowsDeckRight; }
            var detail = Ui.Text(Ui.Box(panel, 30, 528, 720, 72), side.Detail, TextRole.Body, T.TextMuted, TextAnchor.UpperLeft);
            if (arrows && _youDetail == null) _youDetail = detail;
            detail.supportRichText = true;
            // Three lines of Body don't fit the 60 under the deck line: a long detail (seed, wallet, ban list) shrinks to the floor.
            detail.resizeTextForBestFit = true;
            detail.resizeTextMinSize = UiTheme.Floor;
            detail.resizeTextMaxSize = detail.fontSize;
            if (side.Quote.Length > 0)
            {
                // (Clear of the arrows' hint line under it: a long quote shrinks instead.)
                var quote = Ui.Text(Ui.Box(panel, 30, 602, 720, 74), $"“{side.Quote}”", TextRole.Heading, T.Quote, TextAnchor.MiddleLeft);
                Typography.Italic(quote);
                quote.resizeTextForBestFit = true;
                quote.resizeTextMinSize = 18;
                quote.resizeTextMaxSize = UiTheme.Size(TextRole.Heading);
            }
            if (side.Chip.Length > 0)
            {
                // The stake chip along the bottom of the side: a well with a gold edge.
                var chip = Ui.Box(panel, 30, 684, 720, 42);
                Ui.Well(chip, T.Well);
                Ui.Image(Ui.Box(chip, 0, 0, 4, 42), T.Highlight).raycastTarget = false;
                var text = Ui.Text(Ui.Box(chip, 16, 8, 696, 26), side.Chip, TextRole.Body, T.Text, TextAnchor.MiddleLeft); // one line: it shrinks rather than wraps
                text.supportRichText = true;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = UiTheme.Floor;
                text.resizeTextMaxSize = UiTheme.Size(TextRole.Body);
            }
        }

        // ---------------------------------------------------------------- Guests

        /// <summary>A special guest as the guests screen lists them.</summary>
        public sealed class GuestRow
        {
            public string Id = "", Name = "", Blurb = "", Decks = "", Status = "";
            /// <summary>Unlocked for one on one; TagLocked: its tag duel waits for a milestone (the button shows dimmed).</summary>
            public bool Unlocked, TagLocked;
            /// <summary>Whether they have a tag duel at all (a partner): without one there's no Tag button and no "Tag:&lt;id&gt;".</summary>
            public bool HasTag = true;
            /// <summary>They don't come by today (Status says when): Duel shows dimmed, and this is the row's hover. "" on their day.</summary>
            public string AwayTip = "";
        }

        /// <summary>The guests screen's rows as laid out, for the checks: each row's top and bottom (1920 x 1080 layout).</summary>
        public IReadOnlyList<(float top, float bottom)> GuestRowBoxes => _guestRowBoxes;
        private readonly List<(float top, float bottom)> _guestRowBoxes = new List<(float, float)>();
        /// <summary>The guests screen's Back button's top (1920 x 1080 layout).</summary>
        public const float GuestsBackTop = 960;

        /// <summary>
        /// The special guests: who they are, what they play, and a Duel and a Tag duel button once unlocked (else the
        /// milestone that unlocks them). Buttons are also keyed "Duel:&lt;id&gt;" and "Tag:&lt;id&gt;" for checks (no Tag for a guest
        /// without a partner). Up to four rows take the full height; five a shorter step; six or more a denser one still (rows
        /// from 128 at a step of 136: six end at 936; seven at a step of 118, their lines closer: 948), so the last clears Back at 1920x1080 and, scaled, at 1280x720.
        /// </summary>
        public void ShowGuests(IReadOnlyList<GuestRow> guests, Action<int> duel, Action<int> tag, Action back, Action<int>? scout = null)
        {
            var root = Fresh();
            PadView = "guests";
            var T = UiTheme.Current;
            Ui.Image(Ui.Box(root, 0, 0, 1920, 120), T.Base);
            Typography.Strong(Ui.Text(Ui.Box(root, 0, 18, 1920, 50), "SPECIAL GUESTS", TextRole.Title, T.Sign));
            Ui.Text(Ui.Box(root, 0, 68, 1920, 34), "Duelists outside the circuits. Take them on alone or in a tag duel; beat one and they can partner you in the Tag Cups.",
                TextRole.Label, T.TextMuted);
            // Four rows at full height; five at a shorter step (rows 150, 310 ... 790-940), six or more denser (128, 264 ...
            // 808-936 for six), seven tighter still (128, 246 ... 836-948), each clear of Back at 960.
            bool compact = guests.Count > 4, dense = guests.Count > 5, tight = guests.Count > 6;
            LastGuestRows = guests.ToList();
            float first = dense ? 128 : 150, step = tight ? 118 : dense ? 136 : compact ? 160 : 200, height = tight ? 112 : dense ? 128 : compact ? 150 : 180;
            float faceW = dense ? 100 : compact ? 118 : 140, textX = dense ? 148 : compact ? 168 : 190;
            _guestRowBoxes.Clear();
            for (int i = 0; i < guests.Count; i++)
            {
                var g = guests[i];
                float top = first + i * step;
                _guestRowBoxes.Add((top, top + height));
                var panel = Ui.Box(root, 120, top, 1680, height);
                Ui.Pane(panel, T.PanelDeep);
                Ui.Image(Ui.Box(panel, 0, 0, 8, height), g.Unlocked ? T.Brass : T.Locked);
                var face = Ui.Box(panel, 24, dense ? 8 : 10, faceW, height - (dense ? 16 : 20));
                Ui.Well(face, T.Well);
                if (!g.Unlocked) Ui.Text(face, "?", TextRole.Display, T.Text.WithAlpha(0.35f));
                else if (!YgoCampaign.Game.Portraits.Place(face, g.Id))
                {
                    // Unlocked but no portrait: a gold initial on a framed tile, so it doesn't read as a locked slot.
                    float faceH = height - (dense ? 16 : 20);
                    Ui.Image(Ui.Box(face, 0, 0, faceW, faceH), T.Brass);
                    var tile = Ui.Box(face, 2, 2, faceW - 4, faceH - 4);
                    Ui.Image(tile, T.Placeholder);
                    Typography.Strong(Ui.Text(tile, g.Name.Substring(0, 1), TextRole.Display, T.Gold));
                }
                // The name, the blurb, then the decks and status lines (moved up in a compact row; in a dense one the blurb is one line).
                var name = Ui.Text(Ui.Box(panel, textX, tight ? 1 : dense ? 4 : compact ? 8 : 14, 1100, tight ? 32 : dense ? 36 : compact ? 40 : 46), g.Unlocked ? g.Name : "???",
                    UiTheme.Mapped(dense ? 26 : compact ? 28 : 30), g.Unlocked ? T.Text : T.Text.WithAlpha(0.5f), TextAnchor.MiddleLeft);
                Typography.Strong(name);
                Ui.Text(Ui.Box(panel, textX, tight ? 33 : dense ? 40 : compact ? 50 : 60, 1140, dense ? 26 : compact ? 42 : 50), g.Blurb, TextRole.Body, T.TextSoft,
                    dense ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft);
                if (g.Unlocked) Ui.Text(Ui.Box(panel, textX, tight ? 58 : dense ? 66 : compact ? 90 : 108, 1140, dense ? 24 : compact ? 26 : 28), g.Decks, TextRole.Small, T.TextQuiet, TextAnchor.MiddleLeft).supportRichText = true;
                Ui.Text(Ui.Box(panel, textX, tight ? 82 : dense ? 92 : compact ? 116 : 138, 1140, dense ? 28 : compact ? 28 : 30), g.Status, TextRole.Body, g.Unlocked && g.AwayTip.Length == 0 ? T.Good : T.TextQuiet, TextAnchor.MiddleLeft)
                    .supportRichText = true;
                if (!g.Unlocked) continue;
                int index = i;
                Action fight = () => { Close(); duel(index); }, team = () => { Close(); tag(index); };
                float buttonY = tight ? 8 : dense ? 12 : compact ? 18 : 36, buttonH = dense ? 50 : compact ? 54 : 60;
                var duelButton = Ui.BoxButton(panel, 1330, buttonY, 150, buttonH, "Duel", fight, TextRole.Subhead);
                duelButton.targetGraphic.color = g.AwayTip.Length > 0 ? T.ButtonOff : T.Primary;
                if (g.AwayTip.Length > 0)
                {
                    // Not their day: it reads as locked, and the row and its hover say when they're back.
                    duelButton.GetComponentInChildren<Text>().color = T.Text.WithAlpha(0.45f);
                    foreach (var over in new[] { panel.gameObject, duelButton.gameObject })
                    {
                        var tip = over.AddComponent<TipOnHover>();
                        (tip.Title, tip.Body) = (g.Name, g.AwayTip);
                    }
                }
                Buttons[$"Duel:{g.Id}"] = fight;
                if (g.HasTag)
                {
                    // A locked tag duel stays clickable (it says what opens it) but reads as locked.
                    var tagButton = Ui.BoxButton(panel, 1500, buttonY, 160, buttonH, g.TagLocked ? "Tag locked" : "Tag duel", team, TextRole.Subhead);
                    tagButton.targetGraphic.color = g.TagLocked ? T.ButtonOff : T.Button;
                    if (g.TagLocked) tagButton.GetComponentInChildren<Text>().color = T.Text.WithAlpha(0.45f);
                    Buttons[$"Tag:{g.Id}"] = team;
                }
                if (scout != null)
                {
                    Action look = () => scout(index);
                    Ui.BoxButton(panel, 1330, tight ? 64 : dense ? 72 : compact ? 88 : 112, 330, dense ? 40 : compact ? 42 : 44, g.HasTag ? "Scout their decks" : "Scout the next deck", look, TextRole.Label).targetGraphic.color = T.Button;
                    Buttons[$"Scout:{g.Id}"] = look;
                }
            }
            Button(80, GuestsBackTop, 180, 56, "Back", back, 20);
        }

        // ---------------------------------------------------------------- Lessons

        /// <summary>Gus's chain lessons: each with what it teaches, a card, and whether you've passed it.</summary>
        public void ShowLessons(IReadOnlyList<ChainLesson> lessons, Func<ChainLesson, bool> passed, Action<int> start, Action back)
        {
            var root = Fresh();
            var T = UiTheme.Current;
            Ui.Image(Ui.Box(root, 0, 0, 1920, 120), T.Base);
            Typography.Strong(Ui.Text(Ui.Box(root, 0, 18, 1920, 50), "GUS'S LESSONS", TextRole.Title, T.Sign));
            Ui.Text(Ui.Box(root, 0, 68, 1920, 34), "Short duels from a set position. Gus plays only what each lesson needs.", TextRole.Label, T.TextMuted);
            if (YgoCampaign.Game.Portraits.Has("old-gus")) YgoCampaign.Game.Portraits.Place(Ui.Box(root, 60, 200, 520, 700), "old-gus");
            // The guided first duel (if listed) comes first and isn't numbered; the chain lessons are 1, 2, 3.
            int numbered = 0;
            const float top = 146, step = 200, height = 182;
            // One primary: the first lesson not passed yet.
            int nextUp = -1;
            for (int i = 0; i < lessons.Count && nextUp < 0; i++) if (!passed(lessons[i])) nextUp = i;
            for (int i = 0; i < lessons.Count; i++)
            {
                var lesson = lessons[i];
                bool first = lesson == ChainLessons.FirstDuel;
                if (!first) numbered++;
                bool done = passed(lesson);
                var panel = Ui.Box(root, 640, top + i * step, 1200, height);
                Ui.Pane(panel, T.PanelDeep);
                Ui.Image(Ui.Box(panel, 0, 0, 8, height), done ? T.GoodStripe : T.Brass);
                var slot = Ui.Box(panel, 30, 14, 106, 154);
                Ui.Well(slot, T.Well);
                if (lesson.Showcase != 0)
                {
                    // The picture, or the plain card.
                    var image = Ui.Stretched("Art", slot, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    CardFace.Draw(image, lesson.Showcase, _cards.Get(lesson.Showcase), new Vector2(106, 154));
                }
                var title = Ui.Text(Ui.Box(panel, 166, 16, 780, 46), first ? lesson.Title : $"{numbered}.  {lesson.Title}", TextRole.Title, T.Text, TextAnchor.MiddleLeft);
                Typography.Strong(title);
                Ui.Text(Ui.Box(panel, 166, 66, 780, 60), lesson.Teaches, TextRole.Subhead, T.TextSoft, TextAnchor.UpperLeft);
                // The mark says it in words too, not only in green.
                Ui.Text(Ui.Box(panel, 166, 130, 500, 36), done ? "✓  Passed" : "Not passed yet", TextRole.Label, done ? T.Good : T.TextQuiet, TextAnchor.MiddleLeft);
                int index = i;
                Button(640 + 960, top + i * step + 55, 200, 72, first ? "First duel" : $"Lesson {numbered}", () => start(index), 22, i == nextUp ? T.Primary : T.Button);
            }
            Button(80, 960, 180, 56, "Back", back, 20);
            // The Highlight style: a Frame screen starting on the next-up lesson (its red button); B is Back.
            PadView = "lessons";
            PadFocusOn(_padStart);
        }

        /// <summary>
        /// A new campaign, after the opening scene: Gus offers his guided first duel, or straight on to the circuits.
        /// </summary>
        public void ShowFirstDuelOffer(Action practice, Action skip)
        {
            var root = Fresh();
            var T = UiTheme.Current;
            if (YgoCampaign.Game.Portraits.Has("old-gus")) YgoCampaign.Game.Portraits.Place(Ui.Box(root, 120, 180, 560, 760), "old-gus");
            var head = Ui.Text(Ui.Box(root, 740, 196, 1100, 78), "Before your first circuit", TextRole.Display, T.Gold, TextAnchor.MiddleLeft);
            Typography.Strong(head);
            var quote = Ui.Text(Ui.Box(root, 740, 300, 1060, 120),
                "Gus: “New to dueling, or just new to the shop? I can walk you through a practice duel first: the board, the phases, and how to answer a card. Three minutes, tops.”",
                TextRole.Heading, T.Quote, TextAnchor.UpperLeft);
            Typography.Italic(quote);
            Ui.Text(Ui.Box(root, 740, 430, 1060, 40), "You can play it any time from Lessons, at the top of the campaign screen.", TextRole.Subhead, T.TextMuted, TextAnchor.MiddleLeft);
            Button(740, 510, 320, 76, "Practice duel", practice, 26, T.Primary);
            Button(1090, 510, 380, 76, "Skip: I know how to play", skip, 22);
            // The Highlight style: a Frame screen starting on Practice duel; B does nothing (a choice is needed).
            PadView = PadViewUnless("offer", "s:offer");
            PadFocusOn(_padStart);
        }

        /// <summary>After a lesson: Gus's verdict and what to do next (<paramref name="next"/>: the next lesson, or where the first duel leads).</summary>
        public void ShowLessonResult(ChainLesson lesson, bool passed, string detail, Action again, Action? next, Action back, string nextLabel = "Next lesson")
        {
            var root = Fresh();
            var T = UiTheme.Current;
            if (YgoCampaign.Game.Portraits.Has("old-gus")) YgoCampaign.Game.Portraits.Place(Ui.Box(root, 120, 180, 560, 760), "old-gus");
            var head = Ui.Text(Ui.Box(root, 740, 220, 1100, 90), passed ? "Lesson passed!" : "Not quite", TextRole.Display, passed ? T.Good : T.BadWarm, TextAnchor.MiddleLeft);
            Typography.Strong(head);
            Ui.Text(Ui.Box(root, 740, 316, 1100, 44), lesson.Title, TextRole.Heading, T.Gold, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(root, 740, 380, 1060, 120), detail, UiTheme.Size(TextRole.Heading), T.TextBody, TextAnchor.UpperLeft); // a paragraph: the body face
            if (passed)
            {
                var quote = Ui.Text(Ui.Box(root, 740, 520, 1060, 160), $"Gus: “{lesson.PassLine}”", TextRole.Heading, T.Quote, TextAnchor.UpperLeft);
                Typography.Italic(quote);
            }
            if (next != null && passed)
            {
                Button(740, 760, 300, 76, nextLabel, next, 26, T.Primary);
                Button(1070, 760, 260, 76, "Play it again", again, 24);
            }
            else
            {
                // Not passed: trying again comes first; a way on (the first duel's skip) beside it.
                Button(740, 760, 260, 76, passed ? "Play it again" : "Try again", again, 24, passed ? T.Button : T.Primary);
                if (next != null) Button(1030, 760, 300, 76, nextLabel, next, 24);
            }
            Button(80, 960, 180, 56, "Lessons", back, 20);
            // The Highlight style: a Frame screen starting on its red button (Next lesson, or Try again); B is "Lessons".
            PadView = PadViewUnless("lessonresult", "s:offer");
            PadFocusOn(_padStart);
        }

        /// <summary>Up to three cards that show a deck off: its starters first, then its strongest monsters, then anything.</summary>
        public static List<uint> ShowcaseOf(Deck deck, ICardDataProvider cards)
        {
            var picks = new List<uint>();
            void Take(IEnumerable<uint> codes)
            {
                foreach (var code in codes)
                    if (picks.Count < 3 && cards.Get(code) != null && !picks.Contains(code)) picks.Add(code);
            }
            Take(deck.Starters);
            Take(deck.Extra.Concat(deck.Main).Where(c => cards.Get(c) is CardInfo i && (i.Type & CardType.Monster) != 0)
                .OrderByDescending(c => cards.Get(c)!.Attack));
            Take(deck.Main);
            return picks;
        }

        // ---------------------------------------------------------------- Results (REWARDS-UI-2026-11-30 sections 1 and 2)

        /// <summary>
        /// Checks: the results' moments (the crown, the count-up, a card's entrance) are drawn at their end at once, as under
        /// Reduced motion, unless a step turns this off (REWARDS-UI 0, as the Album's closed cover). On in every `-*check`.
        /// </summary>
        public static bool DebugSkipCeremony;
        /// <summary>Checks: Continue goes straight on and Rematch holds nothing, as before the unlock cards (a step turns it off).</summary>
        public static bool DebugSkipUnlockCards;
        /// <summary>For checks: inputs (or button clicks) that finished a moment here.</summary>
        public int DebugCeremoniesFinished { get; private set; }

        /// <summary>Fills a results screen's unlock cards, notes and next line when its builder didn't (CampaignState.FillNews).</summary>
        public Action<Results>? FillNews;
        /// <summary>Puts the last Scorebook count on a results screen (its row, badges, BEST tags, cards: CampaignState.AttachCareer).</summary>
        public Action<Results>? AttachCareer;
        /// <summary>A scouting report was shown: the ids of the characters on it, empty ones left out (not called when none is left).</summary>
        public Action<IReadOnlyList<string>>? ScoutShown;
        /// <summary>
        /// An unlock card's action: true when it opened a screen over the results (that screen's Back or Close comes back
        /// through <see cref="ResumeUnlocks"/>), false when it did its work in place (a poster hung) or couldn't.
        /// </summary>
        public Func<UnlockCard, bool>? RunCardAction;
        /// <summary>Where Rematch and Card Shop leave the cards still to show (CampaignState.PendingUnlocks).</summary>
        public List<UnlockCard>? Pending;
        /// <summary>The Card Tokens you have now (the tokens card says so when it shows: a spend at the Trader may come between).</summary>
        public Func<int>? TokensNow;

        private static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("<.*?>");

        /// <summary>The celebration a result earned (REWARDS-UI 1.4): a loss's quiet, a win's, a standout duel's, a clear's, a crown's.</summary>
        public static RewardTier TierOf(Results r)
        {
            if (!r.Won) return RewardTier.Quiet;
            if (r.Tier is RewardTier.Clear or RewardTier.Crown) return r.Tier.Value;
            if (r.Tally is DuelTally t && (t.DamageTaken == 0 || t.LowestLp <= ComebackLp)) return RewardTier.Standout;
            return RewardTier.Win;
        }

        /// <summary>Standout's comeback line: your LP fell this low and you won.</summary>
        public const int ComebackLp = 1000;

        /// <summary>The ribbon's words for a result (none for Quiet and Win).</summary>
        public static string RibbonOf(Results r)
        {
            var tier = TierOf(r);
            if (tier == RewardTier.Standout && r.Tally is DuelTally t)
                return t.DamageTaken == 0 ? "FLAWLESS · You took no damage" : $"COMEBACK · Won from {t.LowestLp:N0} LP";
            return tier is RewardTier.Clear or RewardTier.Crown ? r.Ribbon : "";
        }

        /// <summary>The facts strip's four chips (label, value, drawn in T.Good) from the duel's tally (REWARDS-UI 1.5).</summary>
        public List<(string label, string value, bool good)> FactsOf(Results r)
        {
            var chips = new List<(string, string, bool)>();
            if (r.Tally is not DuelTally t) return chips;
            if (r.Won)
            {
                bool flawless = t.DamageTaken == 0, comeback = !flawless && t.LowestLp <= ComebackLp;
                chips.Add(("TURNS", $"{t.Turns}", false));
                chips.Add(("BIGGEST HIT", $"{t.BiggestHit:N0}", false));
                var finisher = t.FinisherCode != 0 ? _cards.Get(t.FinisherCode)?.Name ?? "" : "";
                if (finisher.Length > 0 && r.FinisherEcho.Length > 0) finisher += $" {r.FinisherEcho}";
                if (finisher.Length > 0)
                    // (Their own card, turned on them: said so, since it isn't your play.)
                    chips.Add(("FINISHER", t.FinisherTheirs ? $"Their {finisher}" : t.Finisher == DuelTally.Finish.Effect ? $"Burn: {finisher}" : finisher, false));
                else chips.Add(("MOST IN ONE TURN", $"{t.MostDamageInATurn:N0}", false));
                if (comeback) chips.Add(("LOWEST LP", $"{t.LowestLp:N0}", true));
                else chips.Add(("DAMAGE TAKEN", $"{t.DamageTaken:N0}", flawless));
            }
            else
            {
                chips.Add(("TURNS", $"{t.Turns}", false));
                chips.Add(("YOUR BIGGEST HIT", $"{t.BiggestHit:N0}", false));
                chips.Add(("MOST IN ONE TURN", $"{t.MostDamageInATurn:N0}", false));
                chips.Add(("LOWEST LP", $"{t.LowestLp:N0}", false));
            }
            return chips;
        }

        // ---- Gus's Scorebook on the results (docs/dev/CAREER-SPEC-2026-12-01.md 9.3) --------------------------------------

        /// <summary>The fact chip whose number is a new best this duel set (a win's TURNS, BIGGEST HIT, MOST IN ONE TURN only).</summary>
        private static string? BestOfChip(string label) => label switch
        {
            "TURNS" => "fastest",
            "BIGGEST HIT" => "bighit",
            "MOST IN ONE TURN" => "turndmg",
            _ => null,
        };

        private static bool BestTagged(Results r, string label) =>
            r.Won && r.Career != null && BestOfChip(label) is string key && r.Career.NewBests.Contains(key);

        /// <summary>The bests' names as a badge's hover says them ("Best: most traps in one duel").</summary>
        private static string BestName(string key) => key switch
        {
            "bighit" => "biggest hit",
            "turndmg" => "most damage in one turn",
            "dealt" => "most damage in one duel",
            "turnsummons" => "most summons in one turn",
            "effectmon" => "most Effect Monsters in one duel",
            "traps" => "most traps in one duel",
            "spells" => "most spells in one duel",
            "chainlen" => "longest chain",
            "turnextradraws" => "most extra draws in one turn",
            "fastest" => "fastest win",
            "longest" => "longest duel",
            "lowlp" => "lowest LP you won from",
            "gap" => "biggest deficit overturned",
            "streak" => "best win streak",
            _ => key,
        };

        /// <summary>
        /// A win's badges, in order: first-times (gold, "1"), tiers (green, the numeral), bests without a chip of their own (blue,
        /// "B"), repeats (soft gold, "+"); each (mark, colour, name, the hover's line). A loss has none, and a secret never has one.
        /// </summary>
        private static List<(string mark, Color color, string name, string body)> BadgesOf(Results r, List<(string label, string value, bool good)> facts)
        {
            var T = UiTheme.Current;
            var list = new List<(string, Color, string, string)>();
            if (!r.Won || r.Career is not CareerResult c) return list;
            var earned = c.Earned.Where(e => !e.Def.Hidden || CampaignState.SecretsMutant("badge")).ToList();
            foreach (var e in earned.Where(e => e.First)) list.Add(("1", T.Gold, e.Def.Name, e.Def.Text));
            foreach (var e in earned.Where(e => e.Tier > 0)) list.Add((Accomplishments.Roman(e.Tier), T.Good, $"{e.Def.Name} {Accomplishments.Roman(e.Tier)}", e.Def.Text));
            var tagged = facts.Select(f => BestOfChip(f.label)).Where(k => k != null).ToList();
            foreach (var key in c.NewBests.Where(k => !tagged.Contains(k))) list.Add(("B", T.Info, $"Best: {BestName(key)}", "A new personal best in Gus's Scorebook."));
            foreach (var e in earned.Where(e => !e.First && e.Tier == 0)) list.Add(("+", T.GoldSoft, $"{e.Def.Name} again", e.Def.Text));
            return list;
        }

        /// <summary>
        /// The badges in the tray's row (y 892, or where the tray would sit), right-aligned from x 1840: up to three 32 px discs,
        /// 8 apart, then "+n more". They come in with the tray's first tile (no time of their own). A duel that found a secret has
        /// Gus's seal at the far right, the badges left of it.
        /// </summary>
        private void Badges(RectTransform root, Results r, List<(string label, string value, bool good)> facts, CountUp count)
        {
            var T = UiTheme.Current;
            var all = BadgesOf(r, facts);
            DebugBadges = all.Take(3).Select(b => (b.mark, b.name)).ToList();
            DebugBadgeMore = all.Count > 3 ? $"+{all.Count - 3} more" : "";
            DebugSeal = null;
            DebugSealCount = "";
            DebugSealCountText = null;
            int finds = r.Career is CareerResult counted ? CampaignState.FindsOf(counted).Count : 0;
            if (all.Count == 0 && finds == 0) return;
            float y = facts.Count > 0 ? 892 : 816;
            var row = Ui.Box(root, 1240, y, 600, 44); // (in the tray's row, right of its tiles: not a layout box of its own)
            count.Badges = row.gameObject.AddComponent<CanvasGroup>();
            float x = 600;
            if (finds > 0)
            {
                x = Seal(row, finds, count) - 8;
            }
            if (DebugBadgeMore.Length > 0)
            {
                var more = Ui.Text(Ui.Box(row, x - 110, 0, 110, 44), DebugBadgeMore, TextRole.Small, T.GoldSoft, TextAnchor.MiddleRight);
                Typography.Strong(more);
                x -= Mathf.Min(110, more.preferredWidth + 2) + 8;
            }
            for (int i = Math.Min(3, all.Count) - 1; i >= 0; i--)
            {
                var (mark, color, name, body) = all[i];
                x -= 32;
                var disc = Ui.Box(row, x, 6, 32, 32);
                var image = Ui.Image(disc, color);
                image.sprite = AlbumMaterials.Disc;
                Typography.Strong(Ui.Text(disc, mark, TextRole.Caption, T.Deep)).raycastTarget = false;
                var tip = disc.gameObject.AddComponent<TipOnHover>();
                tip.Title = name;
                tip.Body = body;
                // The Highlight style's frame may rest on it (A clicks nothing there): the parked pointer shows the tip (C4c).
                disc.gameObject.AddComponent<PadHoverStop>();
                x -= 8;
            }
        }

        private const float SealSize = 40;

        /// <summary>
        /// One seal for however many secrets the duel found ("×2" beside it, on its left); its hover names none of them. Returns the
        /// row's x where it begins. The count is Title size (its digits still clear the text floor at 720p) and well apart from the
        /// badges, so it reads with the seal and not with their "+2 more".
        /// </summary>
        private float Seal(RectTransform row, int finds, CountUp count)
        {
            var T = CampaignState.SecretColors;
            float x = 600 - SealSize;
            var seal = Centered(SecretSeal.Draw(row, x, -4, SealSize));
            count.Seal = seal.gameObject.AddComponent<SealPress>();
            seal.Find("Wax").GetComponent<Image>().raycastTarget = true; // (the hover's)
            var tip = seal.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Something for the back pages";
            seal.gameObject.AddComponent<PadHoverStop>(); // as a badge's
            DebugSeal = seal;
            if (finds < 2) return x;
            DebugSealCount = $"×{finds}";
            var times = Ui.Text(Ui.Box(row, x - 6 - 72, -8, 72, 48), DebugSealCount, TextRole.Title, T.Gold, TextAnchor.MiddleRight); // (on the seal's middle)
            DebugSealCountText = times.rectTransform;
            return x - 6 - Mathf.Min(72, times.preferredWidth) - 20; // (and the 8 between all of the row's)
        }

        /// <summary>A Leveling level and the EXP into it, as a total from level 1.</summary>
        private static int ExpTotalOf(int level, int into)
        {
            int total = into;
            for (int l = 1; l < level && l < Leveling.MaxLevel; l++) total += Leveling.ExpToNext(l);
            return total;
        }

        /// <summary>A sound the count-up plays at a time on its clock.</summary>
        private sealed class Cue
        {
            public float At;
            public string Name = "";
            public float Volume = 1, Pitch = 1;
            public bool Played;
            public bool Exact;
        }

        /// <summary>One results screen's count-up (REWARDS-UI 1.3): every element's state is a function of its clock.</summary>
        private sealed class CountUp
        {
            public Results R = null!;
            public float Speed = 1, End;
            public float Start = -1;
            public int StartFrame = -10;
            public bool Done;
            public RectTransform Headline = null!;
            public CanvasGroup HeadlineGroup = null!, Panels = null!, Portrait = null!, Quote = null!;
            public RectTransform PortraitRt = null!;
            public RectTransform? RibbonMask;
            public float RibbonAt = -1, RibbonLen;
            public readonly List<(Image image, Text text, RectTransform rt, float at, string lit)> Chips = new List<(Image, Text, RectTransform, float, string)>();
            public readonly List<(CanvasGroup group, RectTransform rt, float top, Text? amount, int dp, float appear, float count, float len)> Rows =
                new List<(CanvasGroup, RectTransform, float, Text?, int, float, float, float)>();
            public Text Total = null!;
            public int TotalFrom, TotalTo;
            public float TotalAt = -1;
            public Text Level = null!;
            public Image Bar = null!;
            public Text ExpText = null!;
            public RectTransform? LevelUp;
            public double PFrom, PTo;
            public int LevelAfter, Earned;
            public bool Maxed;
            public float ExpAt, ExpLen;
            public readonly List<float> Wraps = new List<float>();
            public readonly List<CanvasGroup> After = new List<CanvasGroup>();
            public float AfterAt;
            public readonly List<(RectTransform tile, float at)> Tiles = new List<(RectTransform, float)>();
            public CanvasGroup? TrayLabel;
            /// <summary>The Scorebook's badges (they come in with the tray's first tile, or with the facts).</summary>
            public CanvasGroup? Badges;
            /// <summary>The seal of a duel that found a secret, pressed as the badges come in.</summary>
            public SealPress? Seal;
            public float SealAt;
            public readonly List<Cue> Cues = new List<Cue>();
            public bool Leveled;
            public string FinalChime = "dp";
            public float FinalChimeVolume = 1;
            public Button? Primary;
            public int ShownDp, ShownRows;
            public float BarFill;
            // What's drawn now, so a frame rebuilds a string only when its value changed (no garbage per frame).
            public int[] RowShown = Array.Empty<int>();
            public int[] ChipLit = Array.Empty<int>();
            public int TotalShown = int.MinValue, LevelShown = -1, ExpShown = -1, IntoShown = -1;
            public bool ExpLineShown;
            /// <summary>Every progress chip's fill (the drawn state, for checks).</summary>
            public readonly List<Image> AllChips = new List<Image>();
        }

        private CountUp? _count;
        /// <summary>The crown moment in front of the results (REWARDS-UI 1.4), its start and the frame it began.</summary>
        private RectTransform? _crown;
        private float _crownStart;
        private int _crownFrame = -10;
        private readonly List<(Graphic g, float a)> _crownParts = new List<(Graphic, float)>();
        private RectTransform? _crownBig;
        private readonly List<Cue> _crownCues = new List<Cue>();
        /// <summary>The frame an input finished a moment: the primary's highlight lands the frame after (that key presses nothing).</summary>
        private int _focusFrame = -10;
        private Results? _shown;
        private Button? _primaryButton;
        private readonly List<(string name, Rect box)> _layout = new List<(string, Rect)>();

        // ---- For checks ----
        /// <summary>The count-up is running (not played out or finished).</summary>
        public bool DebugCountUpRunning => _count != null && !_count.Done;
        /// <summary>"You have" as drawn now, and the EXP bar's fill (0 to 1).</summary>
        public int DebugShownDp => _count?.ShownDp ?? -1;
        /// <summary>The DP rows' amounts as drawn now, added up.</summary>
        public int DebugShownRows => _count?.ShownRows ?? -1;
        /// <summary>A button on this screen by its label (for a check's test mouse), or null.</summary>
        public RectTransform? DebugButtonRect(string label) => _root.GetComponentsInChildren<Button>(false)
            .FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == label)?.transform as RectTransform;
        public float DebugBarFill => _count?.BarFill ?? -1;
        public RewardTier DebugTier => _shown == null ? RewardTier.Quiet : TierOf(_shown);
        public string DebugRibbon => _shown == null ? "" : RibbonOf(_shown);
        public Color DebugHeadlineColor { get; private set; }
        /// <summary>The primary button's label, and whether it has the keyboard's highlight.</summary>
        public string DebugPrimary { get; private set; } = "";
        public bool DebugPrimaryFocused => _primaryButton != null && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _primaryButton.gameObject;
        /// <summary>The crown moment: showing now, and the over-line and big word last shown.</summary>
        public bool DebugCrownShowing => _crown != null;
        public (string over, string big) DebugCrownWords { get; private set; } = ("", "");
        /// <summary>The fact chips drawn (label, value, drawn in T.Good); none when the result had no tally.</summary>
        public List<(string label, string value, bool good)> DebugFacts { get; private set; } = new List<(string, string, bool)>();
        public string DebugNextLine { get; private set; } = "";
        public List<string> DebugNotes { get; private set; } = new List<string>();
        /// <summary>The layout boxes drawn (name, 1920x1080 rect), for overlap checks.</summary>
        public IReadOnlyList<(string name, Rect box)> DebugLayout => _layout;
        /// <summary>The progress chips drawn lit now (their fill, not the result's list).</summary>
        public int DebugChipsLit => _count?.AllChips.Count(i => i != null && i.color == UiTheme.Current.PipOn) ?? 0;
        public int DebugChipsDrawn => _count?.AllChips.Count ?? 0;
        public bool DebugPortraitDrawn { get; private set; }
        /// <summary>Finishes the count-up as an input would (the sound included).</summary>
        public void DebugFinishCountUp() => FinishCountUp(byInput: true);
        /// <summary>The count-up's length as it plays (its clock's end over its speed), -1 with none.</summary>
        public float DebugCountUpLength => _count == null ? -1 : _count.End * _count.Speed;
        /// <summary>The fact chips that carry a BEST tag, and the Scorebook's badges drawn (mark, name) with the "+n more" ("" none).</summary>
        public List<string> DebugBestTags { get; private set; } = new List<string>();
        public List<(string mark, string name)> DebugBadges { get; private set; } = new List<(string, string)>();
        public string DebugBadgeMore { get; private set; } = "";
        /// <summary>The seal on the results (null: this duel found no secret), and its "×2" ("" for one).</summary>
        public RectTransform? DebugSeal { get; private set; }
        public string DebugSealCount { get; private set; } = "";
        /// <summary>The "×2" itself (null for one), to measure it clear of the seal.</summary>
        public RectTransform? DebugSealCountText { get; private set; }

        private static RectTransform Centered(RectTransform rt)
        {
            var size = rt.sizeDelta;
            var pos = rt.anchoredPosition;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(pos.x + size.x / 2, pos.y - size.y / 2);
            return rt;
        }

        private RectTransform LaidOut(string name, Transform parent, float x, float y, float w, float h)
        {
            if (parent == _root) _layout.Add((name, new Rect(x, y, w, h)));
            return Ui.Box(parent, x, y, w, h);
        }

        /// <param name="buttons">
        /// Buttons in place of Continue / Rematch / Card Shop (a bracket's result: "Skip to the end" and "Follow the
        /// bracket"); the first is the primary.
        /// </param>
        public void ShowResults(Results r, Action continueAction, Action rematch, Action shop, IReadOnlyList<(string label, Action act)>? buttons = null)
        {
            var root = Fresh();
            PadView = "results";
            var T = UiTheme.Current;
            if (r.Cards == null) FillNews?.Invoke(r);
            r.Cards ??= new List<UnlockCard>();
            AttachCareer?.Invoke(r);
            _shown = r;
            _layout.Clear();
            var tier = TierOf(r);
            var ribbonText = RibbonOf(r);
            var count = new CountUp { R = r };
            _count = count;

            // Headline, ribbon, circuit line.
            var headBox = Centered(LaidOut("headline", root, 0, 40, 1920, 96));
            count.Headline = headBox;
            count.HeadlineGroup = headBox.gameObject.AddComponent<CanvasGroup>();
            DebugHeadlineColor = r.Won ? T.Gold : T.Text;
            var headline = Ui.Text(headBox, r.Headline, TextRole.Display, DebugHeadlineColor);
            Typography.Strong(headline);
            headline.gameObject.AddComponent<Outline>().effectColor = T.Scrim.WithAlpha(0.8f);
            if (ribbonText.Length > 0)
            {
                var mask = LaidOut("ribbon", root, 560, 138, 800, 44);
                mask.gameObject.AddComponent<RectMask2D>();
                var band = Ui.Box(mask, 0, 0, 800, 44);
                Ui.Image(band, tier == RewardTier.Standout ? T.Unlock : T.Gold).raycastTarget = false;
                var words = Ui.Text(band, ribbonText, TextRole.Subhead, tier == RewardTier.Standout ? T.GoldSoft : T.Deep);
                Typography.Strong(words);
                count.RibbonMask = mask;
            }
            Ui.Text(LaidOut("circuit", root, 0, 188, 1920, 30), r.Circuit, TextRole.Label, T.TextMuted);

            // The opponent's portrait, else a plate with their name.
            var portrait = LaidOut("portrait", root, 80, 232, 340, 560);
            count.PortraitRt = portrait;
            count.Portrait = portrait.gameObject.AddComponent<CanvasGroup>();
            DebugPortraitDrawn = r.Portrait.Length > 0 && YgoCampaign.Game.Portraits.Has(r.Portrait) && YgoCampaign.Game.Portraits.Place(Ui.Box(portrait, 0, 0, 340, 560), r.Portrait);
            if (!DebugPortraitDrawn)
            {
                var plate = Ui.Box(portrait, 0, 0, 340, 560);
                Ui.Pane(plate, T.PanelDeep).raycastTarget = false;
                var name = Ui.Text(Ui.Box(plate, 20, 0, 300, 560), r.Speaker, TextRole.Title, T.TextMuted);
                Typography.Strong(name);
            }
            var quoteBox = LaidOut("quote", root, 460, 232, 1380, 56);
            count.Quote = quoteBox.gameObject.AddComponent<CanvasGroup>();
            if (r.Quote.Length > 0)
            {
                var quote = Ui.Text(quoteBox, $"{r.Speaker}: “{r.Quote}”", TextRole.Heading, T.Quote);
                Typography.Italic(quote);
                quote.resizeTextForBestFit = true;
                quote.resizeTextMinSize = UiTheme.Size(TextRole.Body);
                quote.resizeTextMaxSize = UiTheme.Size(TextRole.Heading);
            }

            // The panels: what you earned, and progress.
            var panels = Ui.Stretched("Panels", root, Vector2.zero, Vector2.one);
            count.Panels = panels.gameObject.AddComponent<CanvasGroup>();
            count.Panels.blocksRaycasts = false;
            var earned = LaidOut("dp panel", root, 460, 300, 660, 400);
            earned.SetParent(panels, false);
            Ui.Pane(earned, T.PanelDeep).raycastTarget = false;
            Ui.Text(Ui.Box(earned, 30, 20, 600, 30), r.Stakes.Count > 0 ? "STAKES" : "DUEL POINTS", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            for (int i = 0; i < r.Stakes.Count; i++)
            {
                var row = Ui.Box(earned, 30, 64 + i * 64, 600, 60);
                var group = row.gameObject.AddComponent<CanvasGroup>();
                Ui.Text(Ui.Box(row, 0, 0, 600, 26), r.Stakes[i].what, TextRole.Body, T.TextMuted, TextAnchor.MiddleLeft);
                var value = Ui.Text(Ui.Box(row, 0, 24, 600, 34), r.Stakes[i].value, TextRole.Subhead, r.Stakes[i].color, TextAnchor.MiddleLeft);
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 14;
                value.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
                count.Rows.Add((group, row, 64 + i * 64, null, 0, 0, 0, 0));
            }
            for (int i = 0; i < r.Earnings.Count; i++)
            {
                var row = Ui.Box(earned, 30, 64 + i * 44, 600, 40);
                var group = row.gameObject.AddComponent<CanvasGroup>();
                Ui.Text(Ui.Box(row, 0, 0, 420, 40), r.Earnings[i].what, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
                var amount = Ui.Text(Ui.Box(row, 420, 0, 180, 40), $"+{r.Earnings[i].dp:N0}", TextRole.Heading, T.Gold, TextAnchor.MiddleRight);
                count.Rows.Add((group, row, 64 + i * 44, amount, r.Earnings[i].dp, 0, 0, 0));
            }
            Ui.Image(Ui.Box(earned, 30, 320, 600, 2), T.Divider).raycastTarget = false;
            Ui.Text(Ui.Box(earned, 30, 334, 300, 50), "You have", TextRole.Subhead, T.TextMuted, TextAnchor.MiddleLeft);
            count.Total = Typography.Hero(Typography.Counter(Typography.Strong(Ui.Text(Ui.Box(earned, 290, 334, 340, 50), $"{r.TotalDp:N0} DP", 30, T.Gold, TextAnchor.MiddleRight))));
            count.TotalTo = r.TotalDp;
            count.TotalFrom = r.TotalDp - r.Earnings.Sum(e => e.dp);

            var progress = LaidOut("progress panel", root, 1180, 300, 660, 400);
            progress.SetParent(panels, false);
            Ui.Pane(progress, T.PanelDeep).raycastTarget = false;
            bool chips = r.Progress.Count > 0;
            Ui.Text(Ui.Box(progress, 30, 20, 600, 30), chips ? r.ProgressTitle : "RECORD", TextRole.Small, T.Caption, TextAnchor.MiddleLeft);
            float chipStep = Math.Min(150, 616f / Math.Max(1, r.Progress.Count));
            var animated = new List<int>();
            if (tier is RewardTier.Clear or RewardTier.Crown && r.ProgressNew && r.ProgressAt >= 0 && r.ProgressAt < r.Progress.Count && r.Progress[r.ProgressAt]) animated.Add(r.ProgressAt);
            for (int i = 0; i < r.Progress.Count; i++)
            {
                var pip = Centered(Ui.Box(progress, 30 + i * chipStep, 60, chipStep - 16, 90));
                var image = Ui.Image(pip, r.Progress[i] ? T.PipOn : T.Inset);
                image.raycastTarget = false;
                count.AllChips.Add(image);
                string lit = $"{r.ProgressItem} {i + 1}\n<b>WON</b>";
                var text = Ui.Text(pip, r.Progress[i] ? lit : $"{r.ProgressItem} {i + 1}\n-", chipStep < 150 ? TextRole.Body : TextRole.Label, r.Progress[i] ? T.Good : T.TextFaint);
                text.supportRichText = true;
                if (animated.Contains(i)) count.Chips.Add((image, text, pip, 0, lit));
            }
            Ui.Text(Ui.Box(progress, 30, chips ? 170 : 60, 600, 80), r.Record, TextRole.Subhead, T.Text, TextAnchor.UpperLeft).supportRichText = true;
            count.Level = Typography.Counter(Ui.Text(Ui.Box(progress, 30, 270, 600, 30), "", TextRole.Body, T.Text, TextAnchor.MiddleLeft));
            count.Level.supportRichText = true;
            var bar = Ui.Box(progress, 30, 306, 600, 22);
            Ui.Well(bar, T.Well).raycastTarget = false;
            count.Maxed = r.Exp.level >= Leveling.MaxLevel;
            var fillBox = Ui.Box(bar, 0, 0, 600, 22);
            count.Bar = Ui.Image(fillBox, T.Meter);
            count.Bar.raycastTarget = false;
            ExpLine = ExpToNext(r.Exp.level, r.Exp.into, r.Exp.needed);
            count.ExpText = Ui.Text(Ui.Box(progress, 30, 336, 600, 26), ExpLine, TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            // The EXP before the duel: the total now (the profile's, or worked out from the level and EXP into it) less what it earned.
            int totalAfter = r.ExpTotal >= 0 ? r.ExpTotal : ExpTotalOf(r.Exp.level, r.Exp.into);
            int totalBefore = Math.Max(0, totalAfter - r.Exp.earned);
            int levelBefore = Leveling.LevelFor(totalBefore);
            var (intoBefore, neededBefore) = Leveling.Progress(totalBefore);
            count.LevelAfter = r.Exp.level;
            count.Earned = r.Exp.earned;
            int gained = Math.Max(0, r.Exp.level - levelBefore);
            count.Leveled = gained > 0;
            count.PTo = r.Exp.level + (count.Maxed ? 0 : r.Exp.needed > 0 ? Math.Min(0.9999, (double)r.Exp.into / r.Exp.needed) : 0);
            count.PFrom = gained > 3 ? r.Exp.level - 3 : levelBefore + (neededBefore > 0 ? (double)intoBefore / neededBefore : 0);
            if (count.Maxed && gained == 0) count.PFrom = count.PTo;
            if (gained > 0)
            {
                var up = Centered(Ui.Box(progress, 470, 268, 160, 32));
                Ui.Image(up, T.Good).raycastTarget = false;
                Typography.Strong(Ui.Text(up, "LEVEL UP!", TextRole.Small, T.Deep));
                count.LevelUp = up;
            }

            // Under the panels: the facts, the next line, notes, the tray of what's next.
            float y = 716;
            var facts = FactsOf(r);
            DebugFacts = facts;
            DebugBestTags = new List<string>();
            if (facts.Count > 0)
            {
                for (int i = 0; i < facts.Count; i++)
                {
                    var chip = LaidOut($"fact {i + 1}", root, 460 + i * 350, 716, 330, 64);
                    count.After.Add(chip.gameObject.AddComponent<CanvasGroup>());
                    Ui.Image(chip, T.Inset).raycastTarget = false;
                    Ui.Text(Ui.Box(chip, 16, 6, 298, 20), facts[i].label, TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
                    var value = Ui.Text(Ui.Box(chip, 16, 26, 298, 32), facts[i].value, TextRole.Subhead, facts[i].good ? T.Good : T.Text, TextAnchor.MiddleLeft);
                    value.resizeTextForBestFit = true;
                    value.resizeTextMinSize = UiTheme.Size(TextRole.Small);
                    value.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
                    // A new personal best the chip shows (its number is the best's): a gold BEST tag at its top right (9.3).
                    if (BestTagged(r, facts[i].label))
                    {
                        var tag = Ui.Box(chip, 330 - 54 - 6, 5, 54, 18);
                        Ui.Image(tag, T.Gold).raycastTarget = false;
                        Typography.Strong(Ui.Text(tag, "BEST", TextRole.Caption, T.Deep));
                        DebugBestTags.Add(facts[i].label);
                    }
                }
                y = 792;
            }
            DebugNextLine = r.Next;
            if (r.Next.Length > 0)
            {
                var next = LaidOut("next", root, 460, y, 1380, 34);
                count.After.Add(next.gameObject.AddComponent<CanvasGroup>());
                var line = Ui.Text(next, r.Next, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = UiTheme.Size(TextRole.Small);
                line.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
                y += 38;
            }
            // Two note lines at most: the rest join the second.
            var notes = r.Notes.Take(1).Select(n => n).ToList();
            if (r.Notes.Count > 1) notes.Add((string.Join("  ·  ", r.Notes.Skip(1).Select(n => n.text)), r.Notes.Skip(1).Any(n => n.warn)));
            DebugNotes = r.Notes.Select(n => n.text).ToList();
            foreach (var (text, warn) in notes)
            {
                var box = LaidOut("note", root, 460, y, 1380, 30);
                count.After.Add(box.gameObject.AddComponent<CanvasGroup>());
                var line = Ui.Text(box, text, TextRole.Small, warn ? T.Warn : T.TextSoft, TextAnchor.MiddleLeft);
                line.supportRichText = true;
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = UiTheme.Floor;
                line.resizeTextMaxSize = UiTheme.Size(TextRole.Small);
                y += 30;
            }
            if (r.Cards.Count > 0)
            {
                float trayY = facts.Count > 0 ? 892 : Math.Max(y + 8, 816);
                var tray = LaidOut("tray", root, 460, trayY, 1380, 44);
                for (int i = 0; i < r.Cards.Count; i++)
                {
                    var tile = Centered(Ui.Box(tray, i * 52, 0, 44, 44));
                    Ui.Image(tile, T.Inset).raycastTarget = false;
                    var dot = Ui.Box(tile, 8, 8, 28, 28);
                    var disc = Ui.Image(dot, KindColor(r.Cards[i]));
                    disc.sprite = AlbumMaterials.Disc;
                    disc.raycastTarget = false;
                    count.Tiles.Add((tile, 0));
                }
                var labelBox = Ui.Box(tray, r.Cards.Count * 52 + 8, 0, 600, 44);
                count.TrayLabel = labelBox.gameObject.AddComponent<CanvasGroup>();
                var label = Ui.Text(labelBox, r.Cards.Count == 1 ? "1 unlock next" : $"{r.Cards.Count} unlocks next", TextRole.Small,
                    T.GoldSoft, TextAnchor.MiddleLeft);
                Typography.Strong(label);
                y = trayY + 44;
            }
            Badges(root, r, facts, count);

            // The buttons: on the content column, at the bottom (higher when nothing is under the panels).
            bool empty = facts.Count == 0 && r.Next.Length == 0 && r.Notes.Count == 0 && r.Cards.Count == 0;
            float by = empty ? 740 : 952;
            var labels = buttons != null && buttons.Count > 0 ? buttons.ToList() : new List<(string label, Action act)> { ("Continue", continueAction), ("Rematch", rematch), ("Card Shop", shop) };
            // A loss's primary is its try-again button (owner decision 3: Rematch, the ladder's or the alley's own label); else the first.
            int retry = r.RetryButton >= 0 ? r.RetryButton : buttons == null || buttons.Count == 0 ? 1 : -1;
            int primary = tier == RewardTier.Quiet && retry >= 0 && retry < labels.Count ? retry : 0;
            DebugPrimary = labels[primary].label;
            _primaryButton = null;
            for (int i = 0; i < labels.Count; i++)
            {
                float x, w;
                if (buttons == null || buttons.Count == 0) { x = i == 0 ? 750 : i == 1 ? 1050 : 1310; w = i == 0 ? 280 : 240; }
                else { w = 300; x = 1150 - (labels.Count * w + (labels.Count - 1) * 20) / 2 + i * (w + 20); }
                var act = labels[i].act;
                // Continue (or a bracket's first button) shows the unlock cards first; the others keep them for the next campaign screen.
                bool onward = i == 0;
                Action click = () =>
                {
                    FinishCountUp(byInput: true);
                    if (onward && !DebugSkipUnlockCards && (r.Cards.Count > 0 || (Pending?.Count ?? 0) > 0))
                    {
                        var all = (Pending ?? new List<UnlockCard>()).Concat(r.Cards).ToList();
                        Pending?.Clear();
                        ShowUnlockCards(all, act);
                        return;
                    }
                    if (!onward && !DebugSkipUnlockCards && Pending != null && r.Cards.Count > 0) Pending.AddRange(r.Cards.Where(c => !Pending.Contains(c)));
                    Close();
                    act();
                };
                var b = Ui.BoxButton(root, x, by, w, 70, labels[i].label, click, Mathf.Max(UiTheme.Mapped(i == primary ? 26 : 22), UiTheme.Size(TextRole.Label)));
                b.targetGraphic.color = i == primary ? T.Primary : T.Button;
                _layout.Add(($"button {labels[i].label}", new Rect(x, by, w, 70)));
                Buttons[labels[i].label] = click;
                if (i == primary) _primaryButton = b;
            }
            count.Primary = _primaryButton;
            BuildTimeline(count, tier);
            // No button has the highlight while the count-up runs (Enter or A finishes it without leaving).
            EventSystem.current?.SetSelectedGameObject(null!);

            bool skip = FxSettings.ReducedMotion || DebugSkipCeremony;
            if (tier == RewardTier.Crown && !skip && r.CrownBig.Length > 0) StartCrown(r);
            else BeginCount(count);
            if (skip)
            {
                // Reduced motion (and checks): the end state on the first frame, one sound for the reward.
                count.Done = true;
                foreach (var c in count.Cues) c.Played = true;
                DrawCount(count, count.End + 1);
                Sounds.Play(count.Leveled ? "level_up" : count.FinalChime, count.Leveled ? 1 : count.FinalChimeVolume);
                FocusPrimary();
            }
            else DrawCount(count, 0);
        }

        private void BeginCount(CountUp count)
        {
            count.Start = Time.unscaledTime;
            count.StartFrame = Time.frameCount;
        }

        /// <summary>Works out when each step of the count-up runs and what it sounds like (REWARDS-UI 1.3).</summary>
        private static void BuildTimeline(CountUp c, RewardTier tier)
        {
            var r = c.R;
            bool quiet = tier == RewardTier.Quiet;
            float tickVol = quiet ? 0.15f : 0.25f, chimeVol = quiet ? 0.5f : 0.8f;
            var cues = new List<Cue>();
            void Cue(float at, string name, float volume = 1, float pitch = 1, bool exact = false) => cues.Add(new Cue { At = at, Name = name, Volume = volume, Pitch = pitch, Exact = exact });
            float t = 0.40f;
            // 2. Clear: the chips not yet lit, one by one, the last landing; then the ribbon. 2b. Standout: the ribbon.
            if (tier is RewardTier.Clear or RewardTier.Crown)
            {
                for (int i = 0; i < c.Chips.Count; i++)
                {
                    var chip = c.Chips[i];
                    c.Chips[i] = (chip.image, chip.text, chip.rt, t, chip.lit);
                    bool last = i == c.Chips.Count - 1;
                    Cue(t, last ? "stamp" : "place", last ? 1 : 0.5f);
                    t += 0.12f;
                }
                if (c.RibbonMask != null) { c.RibbonAt = t; c.RibbonLen = 0.35f; Cue(t, "rare", 0.7f); t += 0.35f; }
            }
            else if (tier == RewardTier.Standout && c.RibbonMask != null)
            {
                c.RibbonAt = t;
                c.RibbonLen = 0.30f;
                Cue(t, "rare", 0.6f);
                t += 0.30f;
            }
            // 3. The DP rows (a stake row only appears), each counting from 0.
            // (The Scorebook's row takes no slot of its own: it counts in 0.2 s after a 0.05 s entrance, 0.25 s in all.)
            int careerRow = r.Stakes.Count == 0 && r.CareerRow >= 0 && r.CareerRow < r.Earnings.Count ? r.CareerRow + r.Stakes.Count : -1;
            float rowTime = Math.Min(0.45f, 1.8f / Math.Max(1, r.Earnings.Count - (careerRow >= 0 ? 1 : 0)));
            for (int i = 0; i < c.Rows.Count; i++)
            {
                var row = c.Rows[i];
                bool counts = row.amount != null && row.dp != 0;
                float lead = i == careerRow ? 0.05f : 0.15f;
                float len = !counts ? 0 : i == careerRow ? 0.2f : rowTime;
                c.Rows[i] = (row.group, row.rt, row.top, row.amount, row.dp, t, t + lead, len);
                if (counts)
                {
                    int ticks = Mathf.Max(1, Mathf.FloorToInt(len / 0.07f));
                    for (int k = 0; k < ticks; k++) Cue(t + lead + k * 0.07f, "lp_tick", tickVol, 1f + 0.25f * k / Math.Max(1, ticks - 1), exact: true);
                    bool prize = i == r.PrizeRow;
                    Cue(t + lead + len, "dp", prize && !quiet ? 1f : chimeVol);
                }
                t += lead + len;
            }
            // 4. The total.
            if (c.TotalFrom != c.TotalTo && r.Stakes.Count == 0)
            {
                c.TotalAt = t;
                for (int k = 0; k < 7; k++) Cue(t + k * 0.07f, "lp_tick", tickVol, 1f + 0.04f * k, exact: true);
                Cue(t + 0.5f, "dp", quiet ? 0.5f : 1f);
                c.FinalChimeVolume = quiet ? 0.5f : 1f;
                t += 0.5f;
            }
            else c.FinalChimeVolume = chimeVol;
            // 5. EXP: the bar fills from the EXP before the duel; each level wraps it (three at most), the first with the fanfare.
            c.ExpAt = t;
            int wraps = Math.Max(0, Mathf.FloorToInt((float)c.PTo) - Mathf.FloorToInt((float)c.PFrom));
            c.ExpLen = c.PTo > c.PFrom ? 0.6f + 0.35f * Math.Min(3, wraps) : c.Earned > 0 ? 0.4f : 0;
            if (c.PTo > c.PFrom)
            {
                for (int level = Mathf.FloorToInt((float)c.PFrom) + 1; level <= Mathf.FloorToInt((float)c.PTo); level++)
                {
                    double k = (level - c.PFrom) / (c.PTo - c.PFrom);
                    float u = 1f - Mathf.Sqrt(Mathf.Clamp01(1f - (float)k)); // the inverse of the ease out
                    c.Wraps.Add(t + u * c.ExpLen);
                }
                for (float k = 0; k < c.ExpLen; k += 0.09f) Cue(t + k, "lp_tick", quiet ? 0.15f : 0.2f, 1f + 0.2f * k / c.ExpLen, exact: true);
                if (c.Wraps.Count > 0) Cue(c.Wraps[0], "level_up");
            }
            t += c.ExpLen;
            // 6. The facts, the next line and notes; 7. the tray, a tile at a time.
            c.AfterAt = t;
            if (c.After.Count > 0) t += 0.2f;
            for (int i = 0; i < c.Tiles.Count; i++)
            {
                c.Tiles[i] = (c.Tiles[i].tile, t);
                Cue(t, "place", 0.35f);
                t += 0.08f;
            }
            if (c.Seal != null)
            {
                c.SealAt = c.Tiles.Count > 0 ? c.Tiles[0].at : c.AfterAt;
                Cue(c.SealAt, "stamp");
            }
            c.End = t;
            // A loss is softer and shorter; nothing runs past 4.5 s.
            c.Speed = quiet ? 0.7f : 1f;
            if (c.End * c.Speed > 4.5f) c.Speed = 4.5f / c.End;
            foreach (var cue in cues) c.Cues.Add(cue);
        }

        private static float Part(float t, float at, float len) => len <= 0 ? (t >= at ? 1 : 0) : Mathf.Clamp01((t - at) / len);
        private static float EaseOut(float u) => 1 - (1 - u) * (1 - u);

        /// <summary>The count-up drawn at <paramref name="t"/> s on its own clock (normal-speed units).</summary>
        private void DrawCount(CountUp c, float t)
        {
            var T = UiTheme.Current;
            var r = c.R;
            float k = Part(t, 0, 0.25f);
            c.HeadlineGroup.alpha = k;
            c.Headline.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, EaseOut(k));
            c.Panels.alpha = Part(t, 0, 0.2f);
            k = EaseOut(Part(t, 0.15f, 0.30f));
            c.Portrait.alpha = k;
            c.PortraitRt.anchoredPosition = new Vector2(80 - 40 * (1 - k), c.PortraitRt.anchoredPosition.y);
            c.Quote.alpha = k;
            if (c.ChipLit.Length != c.Chips.Count) { c.ChipLit = new int[c.Chips.Count]; for (int i = 0; i < c.ChipLit.Length; i++) c.ChipLit[i] = -1; }
            for (int i = 0; i < c.Chips.Count; i++)
            {
                var chip = c.Chips[i];
                bool lit = t >= chip.at;
                if (c.ChipLit[i] != (lit ? 1 : 0))
                {
                    c.ChipLit[i] = lit ? 1 : 0;
                    chip.image.color = lit ? T.PipOn : T.Inset;
                    chip.text.text = lit ? chip.lit : chip.lit.Replace("<b>WON</b>", "-");
                    chip.text.color = lit ? T.Good : T.TextFaint;
                }
                chip.rt.localScale = Vector3.one * (lit ? Mathf.Lerp(1.5f, 1f, EaseOut(Part(t, chip.at, 0.12f))) : 1f);
            }
            if (c.RibbonMask != null)
                c.RibbonMask.sizeDelta = new Vector2(c.RibbonAt < 0 ? 800 : 800 * EaseOut(Part(t, c.RibbonAt, c.RibbonLen)), 44);
            c.ShownRows = 0;
            if (c.RowShown.Length != c.Rows.Count) { c.RowShown = new int[c.Rows.Count]; for (int i = 0; i < c.RowShown.Length; i++) c.RowShown[i] = -1; }
            for (int i = 0; i < c.Rows.Count; i++)
            {
                var row = c.Rows[i];
                float a = EaseOut(Part(t, row.appear, 0.15f));
                row.group.alpha = a;
                row.rt.anchoredPosition = new Vector2(row.rt.anchoredPosition.x, -(row.top + 16 * (1 - a)));
                if (row.amount == null) continue;
                int amount = Mathf.RoundToInt(row.dp * Part(t, row.count, row.len));
                c.ShownRows += amount;
                if (c.RowShown[i] != amount) { c.RowShown[i] = amount; row.amount.text = $"+{amount:N0}"; }
            }
            int shown = c.TotalAt < 0 ? c.TotalTo : Mathf.RoundToInt(Mathf.Lerp(c.TotalFrom, c.TotalTo, Part(t, c.TotalAt, 0.5f)));
            if (c.TotalAt >= 0 && t < c.TotalAt) shown = c.TotalFrom;
            c.ShownDp = shown;
            if (c.TotalShown != shown) { c.TotalShown = shown; c.Total.text = $"{shown:N0} DP"; }
            // EXP: p counts in levels (the level, and the fraction of it), eased out.
            float u = c.ExpLen <= 0 ? 1 : EaseOut(Part(t, c.ExpAt, c.ExpLen));
            double p = c.PFrom + (c.PTo - c.PFrom) * u;
            bool atEnd = u >= 1;
            int level = atEnd ? c.LevelAfter : Math.Min(c.LevelAfter, (int)Math.Floor(p));
            float fill = c.Maxed && atEnd ? 1 : atEnd ? (r.Exp.needed > 0 ? Mathf.Clamp01((float)r.Exp.into / r.Exp.needed) : 0) : (float)(p - Math.Floor(p));
            if (c.Maxed && level >= Leveling.MaxLevel) fill = 1;
            c.BarFill = fill;
            c.Bar.rectTransform.sizeDelta = new Vector2(600 * fill, 22);
            bool flash = false;
            for (int i = 0; i < c.Wraps.Count; i++) flash |= t >= c.Wraps[i] && t < c.Wraps[i] + 0.15f;
            c.Bar.color = flash ? T.Gold : T.Meter;
            int exp = Mathf.RoundToInt(c.Earned * Part(t, c.ExpAt, 0.4f));
            if (level != c.LevelShown || exp != c.ExpShown)
            {
                c.LevelShown = level;
                c.ExpShown = exp;
                c.Level.text = $"LEVEL {level}   <color={T.GoodHex}>+{exp} EXP</color>";
            }
            if (atEnd) { if (!c.ExpLineShown) { c.ExpLineShown = true; c.ExpText.text = ExpLine; } }
            else if (level < Leveling.MaxLevel)
            {
                int into = Mathf.RoundToInt(fill * Leveling.ExpToNext(level));
                if (into != c.IntoShown || c.ExpLineShown) { c.IntoShown = into; c.ExpLineShown = false; c.ExpText.text = ExpToNext(level, into, Leveling.ExpToNext(level)); }
            }
            if (c.LevelUp != null)
            {
                bool up = c.Wraps.Count > 0 && t >= c.Wraps[0];
                c.LevelUp.gameObject.SetActive(up || (atEnd && c.Leveled));
                c.LevelUp.localScale = Vector3.one * (up ? Mathf.Lerp(1.4f, 1f, EaseOut(Part(t, c.Wraps[0], 0.15f))) : 1f);
            }
            float after = Part(t, c.AfterAt, 0.2f);
            foreach (var g in c.After) g.alpha = after;
            // The tray's words come in with its first tile; the Scorebook's badges too (with the facts when there's no tray).
            if (c.TrayLabel != null) c.TrayLabel.alpha = c.Tiles.Count > 0 ? Part(t, c.Tiles[0].at, 0.08f) : 1;
            if (c.Badges != null) c.Badges.alpha = c.Tiles.Count > 0 ? Part(t, c.Tiles[0].at, 0.08f) : after;
            if (c.Seal != null && t >= c.SealAt && !FxSettings.ReducedMotion && !DebugSkipCeremony) c.Seal.Press();
            foreach (var (tile, at) in c.Tiles)
            {
                float pop = Part(t, at, 0.08f);
                tile.localScale = Vector3.one * (t < at ? 0 : Mathf.Lerp(0.6f, 1f, EaseOut(pop)));
            }
        }

        /// <summary>
        /// The count-up drawn at its end now (an input, a button, a check): every step at once. Finished by an input, the one
        /// most important sound not played yet plays (level_up when a level was gained, else dp), so the reward is heard.
        /// </summary>
        private void FinishCountUp(bool byInput)
        {
            if (_crown != null) EndCrown();
            var c = _count;
            if (c == null || c.Done) return;
            c.Done = true;
            DrawCount(c, c.End + 1);
            bool levelPlayed = c.Cues.Any(q => q.Name == "level_up" && q.Played);
            var lastDp = c.Cues.Where(q => q.Name == "dp").OrderBy(q => q.At).LastOrDefault();
            bool dpPlayed = lastDp != null && lastDp.Played;
            foreach (var q in c.Cues) q.Played = true;
            if (byInput)
            {
                DebugCeremoniesFinished++;
                if (c.Leveled && !levelPlayed) Sounds.Play("level_up");
                else if (!dpPlayed) Sounds.Play("dp", c.FinalChimeVolume);
                _focusFrame = Time.frameCount + 1;
            }
            else FocusPrimary();
        }

        private void FocusPrimary()
        {
            if (_primaryButton != null && _primaryButton.gameObject.activeInHierarchy) EventSystem.current?.SetSelectedGameObject(_primaryButton.gameObject);
            PadFocusOn(_primaryButton); // the Highlight style's frame too, once the moment's gone
        }

        // ---- The crown moment ---------------------------------------------------------------------------------------

        private void StartCrown(Results r)
        {
            var T = UiTheme.Current;
            _crownParts.Clear();
            _crownCues.Clear();
            var crown = Ui.Stretched("Crown", _root, Vector2.zero, Vector2.one);
            _crown = crown;
            _crownStart = Time.unscaledTime;
            _crownFrame = Time.frameCount;
            DebugCrownWords = (r.CrownOver, r.CrownBig);
            Graphic Layer(Graphic g, float alpha) { g.raycastTarget = false; _crownParts.Add((g, alpha)); return g; }
            // The scrim catches the pointer: a click during the crown only finishes it (the buttons under it wait for the results).
            Layer(Ui.Image(Ui.Stretched("Scrim", crown, Vector2.zero, Vector2.one), T.Scrim.WithAlpha(0.9f)), 0.9f).raycastTarget = true;
            var glow = Ui.Box(crown, 0, 140, 1920, 800).gameObject.AddComponent<RawImage>();
            glow.texture = BoardFx.Textures.Glow;
            glow.color = T.Gold.WithAlpha(0);
            Layer(glow, 0.55f);
            Layer(Typography.Strong(Ui.Text(Ui.Box(crown, 0, 300, 1920, 40), r.CrownOver, TextRole.Subhead, T.TextMuted)), 1);
            _crownBig = Centered(Ui.Box(crown, 0, 350, 1920, 150));
            var big = Typography.Strong(Ui.Text(_crownBig, r.CrownBig, TextRole.Display, T.Gold));
            big.gameObject.AddComponent<Outline>().effectColor = T.Scrim.WithAlpha(0.8f);
            Layer(big, 1);
            Layer(Ui.Text(Ui.Box(crown, 0, 520, 1920, 40), r.CrownOpens, TextRole.Heading, T.Text), 1);
            Layer(Ui.Text(Ui.Box(crown, 0, 576, 1920, 32), r.CrownPrize, TextRole.Body, T.GoldSoft), 1);
            _crownCues.Add(new Cue { At = 0.3f, Name = "burst" });
            _crownCues.Add(new Cue { At = 0.5f, Name = "prize_starlight" });
            DrawCrown(0);
        }

        private const float CrownLength = 1.8f;

        private void DrawCrown(float t)
        {
            if (_crown == null) return;
            for (int i = 0; i < _crownParts.Count; i++)
            {
                var (g, alpha) = _crownParts[i];
                // The scrim at once; the glow and over-line by 0.3 s; the big word from 0.3 s; the lines from 0.7 s.
                float k = i == 0 ? 1 : i <= 2 ? Part(t, 0, 0.3f) : i == 3 ? Part(t, 0.3f, 0.25f) : Part(t, 0.7f, 0.2f);
                var color = g.color;
                color.a = alpha * k;
                g.color = color;
            }
            if (_crownBig != null) _crownBig.localScale = Vector3.one * Mathf.Lerp(2.2f, 1.6f, EaseOut(Part(t, 0.3f, 0.25f)));
            foreach (var cue in _crownCues)
                if (!cue.Played && t >= cue.At) { cue.Played = true; Sounds.Play(cue.Name, cue.Volume); }
        }

        /// <summary>The crown moment's end (played out or finished): the results screen and its count-up start now.</summary>
        private void EndCrown()
        {
            if (_crown == null) return;
            Destroy(_crown.gameObject);
            _crown = null;
            _crownBig = null;
            _crownParts.Clear();
            if (_count != null && !_count.Done) BeginCount(_count);
        }

        // ---- Each frame: the moments, and any input finishing the ones running ----

        private void Update()
        {
            if (!IsOpen) return;
            PadStartWhenDriving();
            int frame = Time.frameCount;
            bool input = AnyInputThisFrame() && InFrontHere();
            if (_crown != null)
            {
                if (input && _crownFrame < frame) { DebugCeremoniesFinished++; EndCrown(); return; } // the count-up starting now plays its frames
                float ct = Time.unscaledTime - _crownStart;
                DrawCrown(ct);
                if (ct >= CrownLength) EndCrown();
                return;
            }
            if (_cardLayer != null && _cardAt >= 0) { UpdateCard(input, frame); return; }
            if (_count is CountUp c && !c.Done && c.Start >= 0)
            {
                if (input && c.StartFrame < frame) { FinishCountUp(byInput: true); return; }
                float t = (Time.unscaledTime - c.Start) / Math.Max(0.01f, c.Speed);
                foreach (var cue in c.Cues)
                    if (!cue.Played && t >= cue.At)
                    {
                        cue.Played = true;
                        if (cue.Exact) Sounds.PlayExact(cue.Name, cue.Volume, cue.Pitch);
                        else Sounds.Play(cue.Name, cue.Volume, cue.Pitch);
                    }
                DrawCount(c, t);
                if (t >= c.End) { c.Done = true; DrawCount(c, c.End + 1); FocusPrimary(); }
                return;
            }
            if (frame == _focusFrame) FocusPrimary();
        }

        /// <summary>Whether this screen is the one in front (a screen opened over it hears its own keys).</summary>
        private bool InFrontHere()
        {
            var events = EventSystem.current;
            if (events == null || _root == null) return false;
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = new Vector2(Screen.width / 2f, Screen.height / 2f) }, hits);
            return hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(_root);
        }

        /// <summary>Any key, mouse button or pad button pressed this frame (the Album's rule: AlbumScreen.AnyInputThisFrame).</summary>
        private static bool AnyInputThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!device.enabled) continue;
                if (device is UnityEngine.InputSystem.Keyboard k && EnterKey.AnyDown(k)) return true;
                if (device is UnityEngine.InputSystem.Mouse m && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
                if (device is UnityEngine.InputSystem.Gamepad g)
                    foreach (var c in g.allControls)
                        if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.wasPressedThisFrame && !b.synthetic) return true;
            }
            return false;
#else
            return Input.anyKeyDown;
#endif
        }

        private static bool EscapeThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled && k.escapeKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        // ---------------------------------------------------------------- Unlock cards, one at a time (REWARDS-UI 2)

        private RectTransform? _cardLayer, _card;
        private List<UnlockCard> _unlockList = new List<UnlockCard>();
        private int _cardAt = -1;
        private Action? _cardsThen;
        /// <summary>The card to show when the screen a card's action opened closes (-1: none away).</summary>
        private int _awayNext = -1;
        private float _cardStart;
        private int _cardFrame = -10;
        private bool _cardEntering;
        private CanvasGroup? _cardGroup;
        private RectTransform? _turnFace, _turnBack;
        private bool _turnSounded;
        private Button? _nextButton, _actionButton;
        private Text? _actionLabel;

        // ---- For checks ----
        /// <summary>An unlock card is up (not away behind a screen its action opened).</summary>
        public bool UnlockShowing => _cardLayer != null && _cardAt >= 0 && IsOpen;
        /// <summary>The kinds of the cards in the sequence showing, in order; the one showing (0-based), and how many sit on screen.</summary>
        public List<UnlockKind> DebugUnlockKinds => _unlockList.Select(c => c.Kind).ToList();
        public int DebugCardIndex => _cardAt;
        public int DebugCardsOnScreen => _cardLayer == null ? 0 : _cardLayer.GetComponentsInChildren<RectTransform>(false).Count(t => t.name == "UnlockCard");
        public UnlockCard? DebugCard => _cardAt >= 0 && _cardAt < _unlockList.Count ? _unlockList[_cardAt] : null;
        public string DebugPager { get; private set; } = "";
        public string DebugNextLabel => _nextButton != null ? _nextButton.GetComponentInChildren<Text>().text : "";
        public string DebugActionLabel => _actionLabel != null ? _actionLabel.text : "";
        public bool DebugActionEnabled => _actionButton != null && _actionButton.interactable;
        public bool DebugCardEntering => _cardEntering;
        /// <summary>A turning card's face is up (true for a card that doesn't turn).</summary>
        public bool DebugCardFaceUp => _turnFace == null || _turnFace.gameObject.activeSelf;
        /// <summary>The card face on the card showing (its code), 0 for none.</summary>
        public uint DebugCardFace { get; private set; }
        /// <summary>The highlighted card button's label ("" when none).</summary>
        public string DebugCardFocus => EventSystem.current?.currentSelectedGameObject is GameObject go && _card != null && go.transform.IsChildOf(_card)
            ? go.GetComponentInChildren<Text>()?.text ?? "" : "";
        public void DebugNext() => NextCard();
        public void DebugSkipAll() => SkipAll();
        public void DebugCardAction() => CardAction();

        /// <summary>
        /// The unlock cards, one at a time (REWARDS-UI 2.1): Next goes on, Skip all to the end; after the last (or Skip all)
        /// <paramref name="then"/> runs (the story, then the campaign screen). Over the results when they show, else on a
        /// screen of its own (cards a Rematch held, shown as the next campaign screen opens).
        /// </summary>
        public void ShowUnlockCards(List<UnlockCard> cards, Action then)
        {
            if (cards.Count == 0) { Close(); then(); return; }
            if (!IsOpen) { Fresh(); _count = null; _shown = null; }
            // Held cards and a new result's: one Level card and one Card Tokens card for them all.
            _unlockList = CampaignState.MergeUnlocks(cards, TokensNow?.Invoke() ?? -1);
            _cardsThen = then;
            _awayNext = -1;
            if (_cardLayer != null) Destroy(_cardLayer.gameObject);
            _cardLayer = Ui.Stretched("Unlocks", _root, Vector2.zero, Vector2.one);
            Ui.Image(_cardLayer, UiTheme.Current.Scrim.WithAlpha(0.72f)); // the results stay behind; their buttons wait
            ShowCard(0);
        }

        /// <summary>
        /// A screen a card's action opened has closed (its Closed handler asks first): the next card shows, or after the last the
        /// cards end (the story, then the campaign screen). False when no card waits on that screen.
        /// </summary>
        public bool ResumeUnlocks()
        {
            if (_awayNext < 0 || _cardLayer == null) return false;
            int next = _awayNext;
            _awayNext = -1;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            if (next < _unlockList.Count) ShowCard(next);
            else EndCards();
            return true;
        }

        /// <summary>A card a screen opened over: while it's up, the cards wait (its Closed comes back through ResumeUnlocks).</summary>
        public bool UnlocksAway => _awayNext >= 0 && _cardLayer != null;

        /// <summary>
        /// A Replay Lesson started from the Recipe Book a card opened: the results step aside while it plays (true when they did);
        /// <see cref="StepBack"/> puts them behind the book again when it ends.
        /// </summary>
        public bool StepAside()
        {
            if (!UnlocksAway || !_root.gameObject.activeSelf) return false;
            _root.gameObject.SetActive(false);
            return true;
        }

        public void StepBack()
        {
            if (!UnlocksAway) return;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
        }

        private void NextCard()
        {
            if (_cardLayer == null || _cardAt < 0) return;
            FinishEntrance(false);
            if (_cardAt + 1 < _unlockList.Count) ShowCard(_cardAt + 1);
            else EndCards();
        }

        /// <summary>Skip all (Esc, the pad's B): to the end of the cards (the story, then the campaign screen).</summary>
        public void SkipAll()
        {
            if (_cardLayer == null || _cardAt < 0) return;
            EndCards();
        }

        private void EndCards()
        {
            if (_cardLayer != null) Destroy(_cardLayer.gameObject);
            _cardLayer = null;
            _card = null;
            _cardAt = -1;
            _awayNext = -1;
            var then = _cardsThen;
            _cardsThen = null;
            _unlockList = new List<UnlockCard>();
            Close();
            then?.Invoke();
        }

        /// <summary>The card's action (its first button, or the pad's Y).</summary>
        public void CardAction()
        {
            if (_cardLayer == null || _cardAt < 0 || _cardAt >= _unlockList.Count) return;
            var card = _unlockList[_cardAt];
            if (card.Action == UnlockAction.None || (_actionButton != null && !_actionButton.interactable)) return;
            FinishEntrance(false);
            if (card.Action == UnlockAction.Poster)
            {
                // Hung in place: no screen change; the button says so and stays off.
                if (RunCardAction?.Invoke(card) == true && _actionLabel != null && _actionButton != null)
                {
                    _actionLabel.text = "On your plate";
                    _actionButton.interactable = false;
                    _actionButton.targetGraphic.color = UiTheme.Current.ButtonOff;
                    EventSystem.current?.SetSelectedGameObject(_nextButton != null ? _nextButton.gameObject : null!);
                }
                return;
            }
            if (RunCardAction?.Invoke(card) != true) return;
            // Away: the card goes; that screen's Back or Close brings the next one (U3).
            _awayNext = _cardAt + 1;
            if (_card != null) Destroy(_card.gameObject);
            _card = null;
            _cardAt = -1;
            foreach (Transform child in _cardLayer) Destroy(child.gameObject);
            // The shop shares this screen's sort order and the deck editor is under it: the results step aside for them.
            if (card.Action is UnlockAction.Shop or UnlockAction.Deck) _root.gameObject.SetActive(false);
        }

        private void UpdateCard(bool input, int frame)
        {
            if (_cardEntering)
            {
                if (input && _cardFrame < frame) { DebugCeremoniesFinished++; FinishEntrance(true); }
                else DrawEntrance(Time.unscaledTime - _cardStart);
            }
            if (EscapeThisFrame() && _cardFrame < frame && InFrontHere()) SkipAll();
        }

        private static Color KindColor(UnlockCard card)
        {
            var T = UiTheme.Current;
            return card.Kind switch
            {
                UnlockKind.Level => T.Good,
                UnlockKind.Tokens or UnlockKind.TradeOffer or UnlockKind.Bounty => T.GoldSoft,
                UnlockKind.Recipe or UnlockKind.Shop or UnlockKind.Place => T.Info,
                UnlockKind.Circuit or UnlockKind.SetComplete or UnlockKind.Poster => T.Gold,
                UnlockKind.Gift => Ui.Hex(CardFoil.RarityHex(card.Rarity)),
                UnlockKind.Stamp => Ui.Hex("#D9433F"),
                UnlockKind.Accomplishment => T.Gold,
                UnlockKind.Secret => CampaignState.SecretColors.Primary,
                _ => T.TextMuted,
            };
        }

        /// <summary>The card's arrival sound (REWARDS-UI 2.4); a gift's (or a bounty card's) is its turn, at 0.25 s.</summary>
        private static void CardSound(UnlockCard card)
        {
            switch (card.Kind)
            {
                case UnlockKind.Level: Sounds.Play("rare", 0.6f); break;
                case UnlockKind.Tokens: Sounds.Play("token"); break;
                case UnlockKind.Recipe: Sounds.Play("pageturn"); break;
                case UnlockKind.Circuit: Sounds.Play("rare", 0.7f); break;
                case UnlockKind.Shop: Sounds.Play("rare", 0.6f); break;
                case UnlockKind.Place: Sounds.Play("pageturn_2"); break;
                case UnlockKind.SetComplete: case UnlockKind.Poster: Sounds.Play("burst", 0.8f); break;
                case UnlockKind.Stamp: Sounds.Play("stamp"); break;
                case UnlockKind.Bounty when card.Code == 0: Sounds.Play("token"); break;
                case UnlockKind.TradeOffer: Sounds.Play("rare", 0.6f); break;
                case UnlockKind.Accomplishment: case UnlockKind.Secret: Sounds.Play("stamp"); break;
            }
        }

        /// <summary>Whether a card arrives face down and turns over (a gift, a bounty's card, the framed card).</summary>
        private static bool Turns(UnlockCard card) => card.Code != 0 && !card.Owed && card.Kind is UnlockKind.Gift or UnlockKind.Bounty or UnlockKind.SetComplete;

        private void ShowCard(int index)
        {
            var T = UiTheme.Current;
            if (_cardLayer == null) return;
            foreach (Transform child in _cardLayer) Destroy(child.gameObject);
            _cardAt = index;
            var card = _unlockList[index];
            int n = _unlockList.Count;
            if (card.Kind == UnlockKind.Tokens && TokensNow != null && card.Lines.Count > 0 && card.Lines[card.Lines.Count - 1].StartsWith("You have "))
                card.Lines[card.Lines.Count - 1] = CampaignState.TokensHave(TokensNow());
            bool lastCard = index == n - 1;
            DebugCardFace = 0;
            _turnFace = _turnBack = null;
            _turnSounded = false;

            var frame = Ui.Box(_cardLayer, 558, 168, 804, 684);
            frame.name = "UnlockCard";
            _card = frame;
            _cardGroup = frame.gameObject.AddComponent<CanvasGroup>();
            Ui.Image(frame, KindColor(card)); // the 2 px border in the kind's colour
            var panel = Ui.Box(frame, 2, 2, 800, 680);
            Ui.Pane(panel, T.Panel);
            float chipW = Ui.LineWidth(card.Chip, Typography.Font(Typography.FaceOf(TextRole.Caption)), UiTheme.Size(TextRole.Caption)) + 24;
            var chip = Ui.Box(panel, 40, 24, chipW, 32);
            Ui.Image(chip, KindColor(card)).raycastTarget = false;
            Typography.Strong(Ui.Text(chip, card.Chip, TextRole.Caption, card.Kind == UnlockKind.Secret ? T.Text : T.Deep)); // (dark words don't read on the seal's red)
            DebugPager = $"{index + 1} of {n}";
            Ui.Text(Ui.Box(panel, 600, 24, 160, 32), DebugPager, TextRole.Small, T.TextMuted, TextAnchor.MiddleRight);

            bool picture = card.Kind != UnlockKind.News;
            if (picture) DrawPicture(Ui.Box(panel, 0, 72, 800, 300), card);
            float titleY = picture ? 388 : 238;
            bool named = card.Code != 0 && card.Kind is UnlockKind.Gift && !card.Owed;
            var title = Ui.Text(Ui.Box(panel, 40, titleY, 720, 52), card.Title, TextRole.Title, named ? Ui.Hex(CardFoil.RarityHex(card.Rarity)) : T.Text);
            Typography.Strong(title);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = UiTheme.Size(TextRole.Heading);
            title.resizeTextMaxSize = UiTheme.Size(TextRole.Title);
            var lines = card.Lines.Take(4).ToList();
            if (lines.Count > 0)
            {
                float ly = titleY + 60;
                var first = Ui.Text(Ui.Box(panel, 60, ly, 680, 32), lines[0], TextRole.Subhead, card.WarnLine == 0 ? T.Warn : T.Text);
                first.resizeTextForBestFit = true;
                first.resizeTextMinSize = UiTheme.Size(TextRole.Small);
                first.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
                if (lines.Count > 1)
                {
                    var rest = string.Join("\n", lines.Skip(1).Select((l, i) => card.WarnLine == i + 1 ? $"<color={T.WarnHex}>{l}</color>" : l));
                    var more = Ui.Text(Ui.Box(panel, 60, ly + 34, 680, 98), rest, TextRole.Body, T.TextSoft, TextAnchor.UpperCenter);
                    more.supportRichText = true;
                    more.resizeTextForBestFit = true;
                    more.resizeTextMinSize = UiTheme.Floor;
                    more.resizeTextMaxSize = UiTheme.Size(TextRole.Body);
                }
            }

            // Buttons: the action and Next, or Next alone; Next reads Continue on the last card.
            _actionButton = null;
            _actionLabel = null;
            Buttons.Clear();
            if (card.Action != UnlockAction.None && card.ActionLabel.Length > 0)
            {
                _actionButton = Ui.BoxButton(panel, 120, 596, 270, 60, card.ActionLabel, CardAction, TextRole.Label);
                _actionButton.targetGraphic.color = T.Button;
                _actionLabel = _actionButton.GetComponentInChildren<Text>();
                Buttons[card.ActionLabel] = CardAction;
            }
            string nextLabel = lastCard ? "Continue" : "Next";
            _nextButton = Ui.BoxButton(panel, _actionButton != null ? 410 : 265, 596, 270, 60, nextLabel, NextCard, TextRole.Label);
            _nextButton.targetGraphic.color = T.Primary;
            Buttons[nextLabel] = NextCard;
            // The dots, one a card; Skip all under them (not on the last card).
            float dotsW = n * 10 + (n - 1) * 8, dx = 560 + (800 - dotsW) / 2;
            for (int i = 0; i < n; i++)
            {
                var dot = Ui.Box(_cardLayer, dx + i * 18, 867, 10, 10);
                var d = Ui.Image(dot, i == index ? T.Gold : T.Inset);
                d.sprite = AlbumMaterials.Disc;
                d.raycastTarget = false;
            }
            Button? skip = null;
            if (!lastCard)
            {
                skip = Ui.BoxButton(_cardLayer, 860, 892, 200, 48, "Skip all", SkipAll, TextRole.Label);
                skip.targetGraphic.color = T.Button;
                Buttons["Skip all"] = SkipAll;
            }
            // The keys: Left / Right between the card's buttons, Down to Skip all (REWARDS-UI 2.5); Next has the highlight.
            void Nav(Button b, Selectable? left, Selectable? right, Selectable? down, Selectable? up)
            {
                b.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left!, selectOnRight = right!, selectOnDown = down!, selectOnUp = up! };
            }
            Nav(_nextButton, _actionButton, null, skip, null);
            if (_actionButton != null) Nav(_actionButton, null, _nextButton, skip, null);
            if (skip != null) Nav(skip, null, null, null, _nextButton);
            EventSystem.current?.SetSelectedGameObject(_nextButton.gameObject);

            // The entrance: up 24 px and in over 0.25 s; a turning card turns at 0.25 s.
            _cardStart = Time.unscaledTime;
            _cardFrame = Time.frameCount;
            _cardEntering = true;
            CardSound(card);
            if (FxSettings.ReducedMotion || DebugSkipCeremony) FinishEntrance(false);
            else DrawEntrance(0);
        }

        private const float EntranceLength = 0.25f, TurnLength = 0.26f;

        private void DrawEntrance(float t)
        {
            if (_card == null || _cardGroup == null) return;
            var card = _unlockList[_cardAt];
            float k = EaseOut(Part(t, 0, EntranceLength));
            _cardGroup.alpha = k;
            _card.anchoredPosition = new Vector2(558, -(168 + 24 * (1 - k)));
            bool turning = _turnFace != null && _turnBack != null;
            if (turning)
            {
                // Squash 0.12 s, swap, unsquash 0.14 s (the pack's turn).
                float tt = t - EntranceLength;
                bool faceUp = tt >= 0.12f;
                _turnBack!.gameObject.SetActive(!faceUp);
                _turnFace!.gameObject.SetActive(faceUp);
                float sx = tt < 0 ? 1 : tt < 0.12f ? 1 - tt / 0.12f : Mathf.Clamp01((tt - 0.12f) / 0.14f);
                (faceUp ? _turnFace : _turnBack).localScale = new Vector3(Mathf.Max(0.02f, sx), 1, 1);
                if (faceUp && !_turnSounded) { _turnSounded = true; PackSounds.Turned(card.Rarity, card.Rarity >= Rarity.SuperRare); }
            }
            float end = EntranceLength + (turning ? TurnLength : 0);
            if (t >= end) FinishEntrance(false);
        }

        /// <summary>The card at its end state (played out, an input, Next or the action): a turning card face up, its turn heard.</summary>
        private void FinishEntrance(bool byInput)
        {
            if (!_cardEntering) return;
            _cardEntering = false;
            if (_card != null) _card.anchoredPosition = new Vector2(558, -168);
            if (_cardGroup != null) _cardGroup.alpha = 1;
            if (_turnFace != null && _turnBack != null)
            {
                _turnBack.gameObject.SetActive(false);
                _turnFace.gameObject.SetActive(true);
                _turnFace.localScale = Vector3.one;
                if (!_turnSounded && _cardAt >= 0 && _cardAt < _unlockList.Count) { _turnSounded = true; PackSounds.Turned(_unlockList[_cardAt].Rarity, _unlockList[_cardAt].Rarity >= Rarity.SuperRare); }
            }
        }

        /// <summary>A card face (the player's picture or the plain card), foiled at the copy's rarity; or its back, with a ribbon.</summary>
        private RectTransform Face(RectTransform parent, float x, float y, float w, float h, uint code, Rarity rarity, CardCopy? copy, string ribbon = "")
        {
            var T = UiTheme.Current;
            var slot = Ui.Box(parent, x, y, w, h);
            Ui.Well(slot, T.Well).raycastTarget = false;
            if (ribbon.Length > 0 || code == 0)
            {
                // A card back: a framed plate (the card isn't yours yet), with its gold ribbon.
                Ui.Image(Ui.Box(slot, 6, 6, w - 12, h - 12), T.Brass).raycastTarget = false;
                Ui.Pane(Ui.Box(slot, 12, 12, w - 24, h - 24), T.PanelDeep).raycastTarget = false;
                if (ribbon.Length > 0)
                {
                    var band = Ui.Box(slot, 0, h / 2 - 20, w, 40);
                    Ui.Image(band, T.Gold).raycastTarget = false;
                    Typography.Strong(Ui.Text(band, ribbon, TextRole.Label, T.Deep));
                }
                return slot;
            }
            var image = Ui.Stretched("Art", slot, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            var info = _cards.Get(code);
            CardFace.Draw(image, code, info, new Vector2(w, h));
            CardFoil.Apply(image, info, rarity, 1f, copy?.Look ?? default);
            DebugCardFace = code;
            return slot;
        }

        /// <summary>A plate with words on it (a place, a band, the shop's sign, a poster).</summary>
        private static void Plaque(RectTransform parent, float x, float y, float w, float h, string words, string under = "")
        {
            var T = UiTheme.Current;
            var plate = Ui.Box(parent, x, y, w, h);
            Ui.Pane(plate, T.PanelDeep).raycastTarget = false;
            Ui.Image(Ui.Box(plate, 0, 0, w, 4), T.Brass).raycastTarget = false;
            var text = Ui.Text(Ui.Box(plate, 16, under.Length > 0 ? 20 : 0, w - 32, under.Length > 0 ? 70 : h), words, TextRole.Title, T.Text);
            Typography.Strong(text);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = UiTheme.Size(TextRole.Heading);
            text.resizeTextMaxSize = UiTheme.Size(TextRole.Title);
            if (under.Length > 0) Typography.Strong(Ui.Text(Ui.Box(plate, 0, 90, w, h - 100), under, TextRole.Display, T.Gold));
        }

        private static Image Disc(RectTransform parent, float x, float y, float size, Color color)
        {
            var image = Ui.Image(Ui.Box(parent, x, y, size, size), color);
            image.sprite = AlbumMaterials.Disc;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A card's picture in its 800 x 300 box (REWARDS-UI 2.4).</summary>
        private void DrawPicture(RectTransform box, UnlockCard card)
        {
            var T = UiTheme.Current;
            switch (card.Kind)
            {
                case UnlockKind.Level:
                {
                    var disc = Disc(box, 300, 50, 200, T.Gold);
                    Typography.Strong(Ui.Text((RectTransform)disc.transform, $"{card.Level}", TextRole.Display, T.Deep));
                    if (card.Count >= 2)
                    {
                        var rim = Ui.Box(box, 460, 52, 70, 34);
                        Ui.Image(rim, T.Good).raycastTarget = false;
                        Typography.Strong(Ui.Text(rim, $"+{card.Count}", TextRole.Label, T.Deep));
                    }
                    break;
                }
                case UnlockKind.Tokens:
                {
                    var coin = Disc(box, 250, 60, 180, T.Gold);
                    Typography.Strong(Ui.Text((RectTransform)coin.transform, "★", TextRole.Display, T.Deep));
                    Typography.Strong(Ui.Text(Ui.Box(box, 460, 100, 260, 100), $"×{card.Count}", TextRole.Display, T.Gold, TextAnchor.MiddleLeft));
                    break;
                }
                case UnlockKind.Recipe when card.Codes.Count > 0:
                {
                    for (int i = 0; i < card.Codes.Count && i < 3; i++)
                    {
                        float cx = 400 + (i - (Math.Min(3, card.Codes.Count) - 1) / 2f) * 150;
                        var slot = Face(box, cx - 75, 41, 150, 218, card.Codes[i], (_cards.Get(card.Codes[i]) is CardInfo ci ? CardFoil.RarityOf(ci) : Rarity.Common), null);
                        Centered(slot).localRotation = Quaternion.Euler(0, 0, (Math.Min(3, card.Codes.Count) == 1 ? 0 : (i - 1)) * -8f);
                    }
                    DebugCardFace = 0;
                    break;
                }
                case UnlockKind.Recipe:
                    Plaque(box, 200, 60, 400, 180, "RECIPE");
                    break;
                case UnlockKind.Circuit:
                case UnlockKind.TradeOffer:
                {
                    var face = Ui.Box(box, 290, 0, 220, 300);
                    if (card.Portrait.Length == 0 || !YgoCampaign.Game.Portraits.Has(card.Portrait) || !YgoCampaign.Game.Portraits.Place(face, card.Portrait))
                        Plaque(box, 200, 60, 400, 180, card.Plaque.Length > 0 ? card.Plaque : card.Title);
                    break;
                }
                case UnlockKind.Shop:
                    Plaque(box, 200, 30, 400, 240, "NEW ARRIVALS", card.SignYear);
                    break;
                case UnlockKind.Place:
                    Plaque(box, 200, 60, 400, 180, card.Plaque.Length > 0 ? card.Plaque : card.Title);
                    break;
                case UnlockKind.Gift:
                case UnlockKind.Bounty:
                {
                    if (card.Kind == UnlockKind.Bounty && card.Code == 0 && !card.Owed)
                    {
                        var coin = Disc(box, 310, 60, 180, T.Gold);
                        Typography.Strong(Ui.Text((RectTransform)coin.transform, "★", TextRole.Display, T.Deep));
                        break;
                    }
                    if (card.Owed || card.Code == 0) { Face(box, 302, 7, 196, 286, 0, card.Rarity, null, card.Kind == UnlockKind.Bounty ? "OWED" : "HELD"); break; }
                    TurningFace(box, 302, 7, card);
                    break;
                }
                case UnlockKind.SetComplete:
                {
                    if (card.Code != 0) TurningFace(box, 190, 7, card);
                    Plaque(box, 410, 7, 200, 286, "POSTER");
                    break;
                }
                case UnlockKind.Poster:
                    Plaque(box, 250, 20, 300, 260, "POSTER");
                    break;
                case UnlockKind.Accomplishment:
                {
                    // Gus's book, open on the page: a plate, with how many feats it holds.
                    Plaque(box, 200, 30, 400, 240, "SCOREBOOK", card.Count > 1 ? $"×{card.Count}" : "");
                    break;
                }
                case UnlockKind.Secret when card.Code != 0:
                    SecretSeal.Draw(box, 227, 95, 110);
                    Face(box, 377, 7, 196, 286, card.Code, card.Rarity, card.Copy);
                    break;
                case UnlockKind.Secret:
                    SecretSeal.Draw(box, 320, 70, 160);
                    break;
                case UnlockKind.Stamp:
                {
                    var ink = Disc(box, 300, 50, 200, Ui.Hex("#D9433F"));
                    Typography.Strong(Ui.Text((RectTransform)ink.transform, "?", TextRole.Display, T.Text));
                    break;
                }
            }
        }

        /// <summary>A card that arrives face down and turns over at 0.25 s (the pack's turn), face foiled at its rarity.</summary>
        private void TurningFace(RectTransform box, float x, float y, UnlockCard card)
        {
            var T = UiTheme.Current;
            var face = Centered(Face(box, x, y, 196, 286, card.Code, card.Rarity, card.Copy));
            var back = Centered(Ui.Box(box, x, y, 196, 286));
            Ui.Image(back, T.Brass).raycastTarget = false;
            Ui.Pane(Ui.Box(back, 8, 8, 180, 270), T.PanelDeep).raycastTarget = false;
            Disc(back, 58, 103, 80, T.Brass);
            _turnFace = face;
            _turnBack = back;
            face.gameObject.SetActive(false);
        }
    }

    /// <summary>A results screen's celebration (REWARDS-UI 1.4): it scales with what the result was.</summary>
    public enum RewardTier { Quiet, Win, Standout, Clear, Crown }
}

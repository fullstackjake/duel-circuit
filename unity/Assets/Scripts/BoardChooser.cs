using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The first-run Board display chooser (JAK-96, docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md part A, design note E): over the
    /// board, before a duel of your own takes its first step, Classic and Clear side by side, each with a small live board
    /// built by <see cref="CardView"/> from plain card faces inside <see cref="BoardDisplay.As"/>, and a button under each.
    /// Modal: a scrim, the focus kept inside. Mouse: the buttons. Keys: Left / Right move, Enter or Space picks. Pad: the
    /// D-pad (and the stick in the Highlight style) moves, A picks. Picking calls <see cref="BoardDisplay.Choose"/>, closes,
    /// then runs the caller's <c>done</c> once. Dismissing (Esc, pad B, a click on the scrim; owner decision 2026-12-20)
    /// keeps the mode the player already has (<see cref="BoardDisplay.KeepAsIs"/>) and counts as an answer.
    /// </summary>
    public sealed class BoardChooser : MonoBehaviour, IPadSource
    {
        public const int SortOrder = 38;
        public const string Title = "How do you want the board to look?";
        public const string SubLine = "Shown once, the first time you start a duel. You can change it at any time in Settings.";
        public const string CustomLine = "Want parts of each? In Settings, Board display has a Custom mode where each part is its own switch.";
        public const string ClassicWords = "The interface stays out of the way of the cards, their art and their names. Stats sit in a small strip on each card.";
        public const string ClearWords = "Bigger text and labels: Level, ATK and DEF in a plate on each card's bottom edge, and word tags on what you can play.";
        public const string PillWords = "Turn 3 · Your turn · Main Phase 1";

        /// <summary>The card data the little boards are drawn from (DuelController sets it at start).</summary>
        public static ICardDataProvider? Cards;

        private static BoardChooser? _open;
        /// <summary>The chooser is up.</summary>
        public static bool IsOpen => _open != null;
        /// <summary>The frame it closed on: the key or button that closed it is not also the screen's under it (this frame and the next).</summary>
        public static int ClosedFrame = -10;
        /// <summary>Open, or closed this frame or the last (what's under it leaves the input alone meanwhile).</summary>
        public static bool Blocking => IsOpen || Time.frameCount - ClosedFrame <= 1;
        /// <summary>For checks: the open chooser (null when none).</summary>
        public static BoardChooser? Current => _open;

        private RectTransform _root = null!, _panel = null!, _scrim = null!;
        private CanvasGroup _group = null!;
        private readonly RectTransform[] _cards = new RectTransform[2];
        private readonly RectTransform[] _buttons = new RectTransform[2];
        private readonly RectTransform[] _boards = new RectTransform[2];
        private readonly Image[] _cardImages = new Image[2], _buttonImages = new Image[2];
        private RectTransform? _pill;
        private RectTransform _focusFrame = null!;
        private Text _title = null!, _custom = null!, _prompts = null!;
        private Action<BoardMode>? _done;
        private int _focus;
        private int _openFrame;
        private float _openedAt;
        private bool _picked;
        private bool _promptsPad;
#if ENABLE_INPUT_SYSTEM
        private bool _stickRested = true;
#endif

        /// <summary>Opens the chooser over <paramref name="canvas"/>; <paramref name="done"/> runs once with the mode picked (the mode kept when it is dismissed).</summary>
        public static BoardChooser Open(RectTransform canvas, Action<BoardMode> done)
        {
            if (_open != null) _open.Close();
            // Its own canvas beside the board's (not inside it): the board is then not "in front" for the pad and the clicks.
            var rootCanvas = canvas != null ? canvas.GetComponentInParent<Canvas>()?.rootCanvas : null;
            Transform owner = rootCanvas != null && rootCanvas.transform.parent != null ? rootCanvas.transform.parent : (Transform)canvas!;
            var canvasGo = new GameObject("BoardChooserCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(owner, false);
            var c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.overrideSorting = true;
            c.sortingOrder = SortOrder;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var chooser = canvasGo.AddComponent<BoardChooser>();
            chooser._done = done;
            chooser.Build();
            _open = chooser;
#if ENABLE_INPUT_SYSTEM
            PadFocus.AddSource(chooser);
#endif
            return chooser;
        }

        /// <summary>The focused option: 0 Classic, 1 Clear.</summary>
        public int Focus => _focus;

        // ---- Building ---------------------------------------------------------------------------------------------------

        private static readonly Color Muted = Ui.Hex("#AEB7C8"), Described = Ui.Hex("#C9D1DE"), PromptGrey = Ui.Hex("#9AA6BA");

        private void Build()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "board-chooser"); // this screen stays navy in every palette for now (JAK-214)
            _openFrame = Time.frameCount;
            _openedAt = Time.unscaledTime;
            _root = Ui.Stretched("BoardChooser", transform, Vector2.zero, Vector2.one);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _scrim = Ui.Stretched("Scrim", _root, Vector2.zero, Vector2.one);
            Ui.Image(_scrim, new Color(0x05 / 255f, 0x07 / 255f, 0x0C / 255f, 0.78f));
            Ui.Clickable(_scrim, Dismiss); // (owner decision 2026-12-20: a click outside keeps the board as it is)

            _panel = Ui.Placed("Panel", _root, Vector2.zero, new Vector2(1240, 776));
            Rounded(_panel, 12, Ui.Hex("#121722"), Ui.Hex("#2A3346"), 1.5f).raycastTarget = true; // (clicks on the panel stay here)

            _title = Typography.Strong(Ui.Text(Ui.Box(_panel, 40, 40, 1160, 44), Title, TextRole.Title, Color.white));
            _title.font = Typography.Font(Face.CondensedBold);
            Ui.Text(Ui.Box(_panel, 40, 92, 1160, 26), SubLine, TextRole.Body, Muted);

            for (int i = 0; i < 2; i++) BuildOption(i);

            _custom = Ui.Text(Ui.Box(_panel, 40, 688, 1160, 26), CustomLine, TextRole.Body, Muted);
            // The one hint line while the chooser is open (the pad's strip is away: ControllerSupport). Body: 12 px at 1280x720.
            // (`-boardmutant smallhint`: Caption in a 22 box, as it was.)
            bool small = BoardView.DebugStage1Mutant == "smallhint";
            _prompts = Ui.Text(Ui.Box(_panel, 40, small ? 726 : 724, 1160, small ? 22 : 26), "", small ? TextRole.Caption : TextRole.Body, PromptGrey);
            _prompts.font = Typography.Font(Face.Condensed);
            UpdatePrompts(force: true);

            // The focus: the game's white double frame (FocusMark), 10 outside the option card, with the gold diamond at its
            // lower right; hidden while the mouse is in use (KeyFrame), as every keyboard highlight is.
            _focusFrame = Ui.Rect("Focus", _panel);
            FocusMark.Build(_focusFrame);
            var diamond = ControllerSupportDiamond(_focusFrame);
            diamond.anchorMin = diamond.anchorMax = new Vector2(1, 0);
            diamond.anchoredPosition = Vector2.zero;
            _focusFrame.gameObject.AddComponent<KeyFrame>();
            PlaceFocus();
            if (BoardView.DebugStage1Mutant == "noframe") _focusFrame.gameObject.SetActive(false); // (`-boardmutant noframe`: nothing shows the focus)

            // The entrance: 0.2 s, alpha and a 0.96 -> 1 scale; none in Reduced motion.
            if (FxSettings.ReducedMotion) { _group.alpha = 1; _panel.localScale = Vector3.one; }
            else { _group.alpha = 0; _panel.localScale = Vector3.one * 0.96f; }
        }

        private static RectTransform ControllerSupportDiamond(Transform parent)
        {
#if ENABLE_INPUT_SYSTEM
            return ControllerSupport.Diamond("Marker", parent);
#else
            var rt = Ui.Rect("Marker", parent);
            rt.sizeDelta = new Vector2(26, 26);
            rt.localRotation = Quaternion.Euler(0, 0, 45);
            Ui.Image(rt, Ui.Hex("#FFC940")).raycastTarget = false;
            return rt;
#endif
        }

        private static Image Rounded(RectTransform rt, float radius, Color fill, Color edge, float edgeWidth)
        {
            var image = Ui.Image(rt, Color.white);
            image.sprite = SlabTextures.RoundRect(radius, 0, fill, edge, edgeWidth);
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            return image;
        }

        private void BuildOption(int i)
        {
            bool clear = i == 1;
            // x from the panel's left (its centre is 620): Classic 60..600, Clear 640..1180; y 146..646.
            var card = Ui.Box(_panel, clear ? 640 : 60, 146, 540, 500);
            card.name = clear ? "Clear" : "Classic";
            // Both options look the same at rest, card and button (JAK-141): only the focus frame says which one Enter picks.
            // (`-boardmutant blueclear`: Clear's button filled blue in a blue-edged card, as it was.)
            bool blue = clear && BoardView.DebugStage1Mutant == "blueclear";
            Color quiet = Ui.Hex("#1A2030"), quietEdge = Ui.Hex("#7A8499");
            _cardImages[i] = Rounded(card, 8, quiet, blue ? BoardTheme.PillBlueEdge : quietEdge, 2);
            _cards[i] = card;

            var board = Ui.Box(card, 20, 20, 500, 270);
            board.name = "Board";
            _boards[i] = board;
            BuildBoard(board, clear);

            var name = Ui.Text(Ui.Box(card, 20, 306, 500, 34), clear ? "Clear" : "Classic", TextRole.Heading, Color.white);
            name.font = Typography.Font(Face.CondensedBold);
            Ui.Text(Ui.Box(card, 20, 348, 500, 46), clear ? ClearWords : ClassicWords, TextRole.Body, Described);

            var buttonRt = Ui.Box(card, 150, 414, 240, 52);
            buttonRt.name = clear ? "UseClear" : "UseClassic";
            var image = Rounded(buttonRt, 4, blue ? BoardTheme.PillBlue : quiet, quietEdge, 2);
            image.raycastTarget = true;
            var button = buttonRt.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            var mode = clear ? BoardMode.Clear : BoardMode.Classic;
            button.onClick.AddListener(() => { Sounds.Play("click"); Pick(mode); });
            var swap = buttonRt.gameObject.AddComponent<HoverSwap>();
            swap.Image = image;
            swap.Normal = image.sprite;
            swap.Hover = SlabTextures.RoundRect(4, 0, Ui.Hex("#232B3D"), quietEdge, 2);
            swap.Entered = () => { if (_focus != i) { _focus = i; PlaceFocus(); } };
            var words = Ui.Text(Ui.Stretched("Label", buttonRt, Vector2.zero, Vector2.one), clear ? "Use Clear" : "Use Classic", TextRole.Label, Ui.Hex("#E8ECF4"));
            words.font = Typography.Font(Face.Condensed);
            _buttons[i] = buttonRt;
            _buttonImages[i] = image;
        }

        /// <summary>
        /// A little board (500 x 270, design note E): four empty zone frames and four cards built as the board builds them,
        /// in the mode's look (<see cref="BoardDisplay.As"/>) and from plain faces only (<see cref="CardView.PlainFaces"/>),
        /// whatever pictures are installed. Clear's has the turn header pill too (a look-alike of the board's). Pictures of a
        /// board, not a board: nothing in it takes the pointer.
        /// </summary>
        private void BuildBoard(RectTransform board, bool clear)
        {
            Rounded(board, 4, Ui.Hex("#24303D"), Ui.Hex("#3A4660"), 1);
            var still = board.gameObject.AddComponent<CanvasGroup>();
            still.blocksRaycasts = false;
            still.interactable = false;
            var middle = Ui.Stretched("Field", board, Vector2.zero, Vector2.one);
            foreach (float x in new[] { -182f, -56f, 70f, 190f })
            {
                var slot = Ui.Placed("Zone", middle, new Vector2(x, 0), CardView.FieldSize);
                FrameGraphic.Make("Edge", slot, 0, 1.5f, new Color(1, 1, 1, 0.10f));
            }
            var picks = MiniCards();
            bool plain0 = CardView.PlainFaces;
            // (`-boardmutant picturechooser`: the boards use the installed pictures.)
            CardView.PlainFaces = BoardView.DebugStage1Mutant != "picturechooser";
            try
            {
                using (BoardDisplay.As(clear ? BoardDisplay.Switches.Clear : BoardDisplay.Switches.Classic))
                {
                    if (picks.attack is CardInfo a)
                        CardView.Create(middle, new Vector2(-182, 0), CardView.FieldSize, Field(a, 0x1), a, 0, true, null);
                    if (picks.defense is CardInfo d)
                        CardView.Create(middle, new Vector2(-56, 0), CardView.FieldSize, Field(d, 0x4), d, 0, true, null);
                    if (picks.trap is CardInfo t)
                        CardView.Create(middle, new Vector2(70, 0), CardView.FieldSize, Field(t, 0x8), t, 0, true, null, genericBack: true);
                    if (picks.spell is CardInfo s)
                        CardView.Create(middle, new Vector2(190, 3), new Vector2(90, 126), Field(s, 0x1), s, 0, true, null,
                            offField: true, highlight: true, hand: true);
                }
            }
            finally { CardView.PlainFaces = plain0; }
            foreach (var g in middle.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            if (clear) _pill = Pill(board);
        }

        private static FieldCard Field(CardInfo info, uint position) => new FieldCard
        {
            Code = info.Code, Position = position, Type = info.Type, Level = info.Level & 0xff, Attack = info.Attack, Defense = info.Defense,
            IsPublic = position != 0x8,
        };

        /// <summary>The board's turn header pill as it looks on your turn (design note G): drawn here, not BoardView's own.</summary>
        private static RectTransform Pill(RectTransform board)
        {
            var font = Typography.Font(Face.CondensedBold);
            float width = Ui.LineWidth(PillWords, font, 20) + 32;
            var pill = Ui.Placed("Pill", board, new Vector2(0, 105), new Vector2(width, 34));
            BoardView.PillLook(pill, blue: true);
            var words = Ui.Text(Ui.Stretched("Words", pill, Vector2.zero, Vector2.one), PillWords, 20, Color.white);
            words.font = font;
            words.horizontalOverflow = HorizontalWrapMode.Overflow;
            return pill;
        }

        /// <summary>
        /// The four cards (real ids from the loaded data, first by id): a Level 4 Normal Monster at 1800 / 1200 (else the
        /// nearest), an Effect Monster, a Normal Trap, a Normal Spell. A card the data lacks is left out.
        /// </summary>
        internal static (CardInfo? attack, CardInfo? defense, CardInfo? trap, CardInfo? spell) MiniCards()
        {
            if (_picks is { } known) return known;
            var all = Cards?.All?.Where(c => c != null && c.Name.Length > 0 && c.Alias == 0).OrderBy(c => c.Code).ToList() ?? new List<CardInfo>();
            const uint Extra = CardType.ExtraDeckTypes | CardType.Pendulum | CardType.Token | CardType.Ritual;
            bool MainMonster(CardInfo c) => (c.Type & CardType.Monster) != 0 && (c.Type & Extra) == 0;
            var normals = all.Where(c => MainMonster(c) && (c.Type & CardType.Normal) != 0 && (c.Level & 0xff) == 4).ToList();
            var attack = normals.FirstOrDefault(c => c.Attack == 1800 && c.Defense == 1200)
                         ?? normals.OrderBy(c => Math.Abs(c.Attack - 1800) + Math.Abs(c.Defense - 1200)).FirstOrDefault()
                         ?? all.FirstOrDefault(MainMonster);
            var defense = all.FirstOrDefault(c => MainMonster(c) && (c.Type & CardType.Effect) != 0 && (c.Level & 0xff) == 4 && c.Attack >= 0 && c.Defense >= 0)
                          ?? all.FirstOrDefault(c => MainMonster(c) && c != attack);
            var trap = all.FirstOrDefault(c => c.Type == CardType.Trap) ?? all.FirstOrDefault(c => (c.Type & CardType.Trap) != 0);
            var spell = all.FirstOrDefault(c => c.Type == CardType.Spell) ?? all.FirstOrDefault(c => (c.Type & CardType.Spell) != 0);
            _picks = (attack, defense, trap, spell);
            return _picks.Value;
        }
        private static (CardInfo?, CardInfo?, CardInfo?, CardInfo?)? _picks;

        // ---- Focus and input --------------------------------------------------------------------------------------------

        private void PlaceFocus()
        {
            var card = _cards[_focus];
            const float out10 = FocusMark.Total; // 10: the frame sits outside the card
            _focusFrame.anchorMin = card.anchorMin;
            _focusFrame.anchorMax = card.anchorMax;
            _focusFrame.pivot = card.pivot;
            _focusFrame.anchoredPosition = card.anchoredPosition + new Vector2(-out10, out10);
            _focusFrame.sizeDelta = card.sizeDelta + new Vector2(2 * out10, 2 * out10);
            _focusFrame.SetAsLastSibling();
            FocusMark.Resnap(_focusFrame);
        }

        private void Move(int to)
        {
            if (to < 0 || to > 1) return;
            _focus = to;
            PlaceFocus();
            InputMode.KeysUsed(); // the frame shows
        }

        private void Update()
        {
            if (_picked) return;
            // The entrance.
            if (!FxSettings.ReducedMotion && _group.alpha < 1)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - _openedAt) / 0.2f);
                float e = 1 - Mathf.Pow(1 - t, 3);
                _group.alpha = e;
                _panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1, e);
            }
            else if (_group.alpha < 1) { _group.alpha = 1; _panel.localScale = Vector3.one; }
            UpdatePrompts();
            // Nothing else is selected under it (its keys are read here).
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null) events.SetSelectedGameObject(null);
            if (Time.frameCount == _openFrame) return; // the press that opened it doesn't act in it
            ReadInput();
        }

        private void ReadInput()
        {
            int move = 0;
            bool pick = false, dismiss = false;
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k) || !k.enabled) continue;
                if (k.leftArrowKey.wasPressedThisFrame) move = -1;
                if (k.rightArrowKey.wasPressedThisFrame) move = +1;
                pick |= EnterKey.Down(k) || k.spaceKey.wasPressedThisFrame;
                dismiss |= k.escapeKey.wasPressedThisFrame && BoardView.DebugStage1Mutant != "deadesc"; // (`-boardmutant deadesc`: Esc does nothing)
            }
            // (`-boardmutant deadpad`: the pad does nothing in the chooser.)
            if (UnityEngine.InputSystem.Gamepad.current is UnityEngine.InputSystem.Gamepad pad && pad.enabled && BoardView.DebugStage1Mutant != "deadpad")
            {
                bool padUsed = false;
                if (pad.dpad.left.wasPressedThisFrame) { move = -1; padUsed = true; }
                if (pad.dpad.right.wasPressedThisFrame) { move = +1; padUsed = true; }
                // The Highlight style: the left stick past half tilt moves too, once per push (the Cursor style's stick moves the pointer).
                var stick = PadFocus.StickDirection(pad.leftStick.ReadValue());
                if (PadSettings.Style == PadStyle.Highlight)
                {
                    if (stick.x != 0 && _stickRested) { move = stick.x; padUsed = true; _stickRested = false; }
                    else if (stick == Vector2Int.zero) _stickRested = true;
                }
                if (ControllerSupport.WasPressed(PadAction.Select)) { pick = true; padUsed = true; }
                if (ControllerSupport.WasPressed(PadAction.Back)) { dismiss = true; padUsed = true; }
                if (padUsed) InputMode.KeysUsed();
            }
#else
            if (Input.GetKeyDown(KeyCode.LeftArrow)) move = -1;
            if (Input.GetKeyDown(KeyCode.RightArrow)) move = +1;
            pick = EnterKey.Down() || Input.GetKeyDown(KeyCode.Space);
            dismiss = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (dismiss) { Dismiss(); return; }
            if (pick) { Sounds.Play("click"); Pick(_focus == 1 ? BoardMode.Clear : BoardMode.Classic); return; }
            if (move != 0 && _focus + move is int to && to >= 0 && to <= 1 && to != _focus) { Sounds.Play("click"); Move(to); }
            else if (move != 0) InputMode.KeysUsed();
        }

        private void UpdatePrompts(bool force = false)
        {
            bool pad = false;
#if ENABLE_INPUT_SYSTEM
            pad = ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive;
#endif
            if (!force && pad == _promptsPad) return;
            _promptsPad = pad;
            _prompts.text = pad ? PadWords() : KeyWords;
        }

        public const string KeepWords = "keep the board as it is";
        public const string KeyWords = "Enter  choose  ·  Esc  " + KeepWords + "  ·  ←  →  move";
        public static string PadWords() =>
#if ENABLE_INPUT_SYSTEM
            $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  {KeepWords}  ·  D-pad  move";
#else
            "A  choose  ·  B  " + KeepWords + "  ·  D-pad  move";
#endif

        // ---- Picking and closing ----------------------------------------------------------------------------------------

        private void Pick(BoardMode mode)
        {
            if (_picked) return;
            _picked = true;
            BoardDisplay.Choose(mode);
            var done = _done;
            _done = null;
            Close();
            done?.Invoke(mode);
        }

        /// <summary>Esc, pad B or a click outside: the mode the player has stays (owner decision 2026-12-20).</summary>
        private void Dismiss()
        {
            if (_picked) return;
            _picked = true;
            var kept = BoardDisplay.KeepAsIs();
            var done = _done;
            _done = null;
            Close();
            done?.Invoke(kept);
        }

        /// <summary>Closes without an answer (a check putting things back; nothing is written).</summary>
        public void Close()
        {
#if ENABLE_INPUT_SYSTEM
            PadFocus.RemoveSource(this);
#endif
            if (_open == this) _open = null;
            ClosedFrame = Time.frameCount;
            _picked = true;
            if (this != null && gameObject != null) Destroy(gameObject);
        }

        PadScreen? IPadSource.PadScreenNow() =>
#if ENABLE_INPUT_SYSTEM
            _open == this && _root != null && PadFocus.InFront(_root) ? new PadScreen("chooser", PadKind.Own, _root) : (PadScreen?)null;
#else
            null;
#endif

        // ---- Checks ---------------------------------------------------------------------------------------------------

        /// <summary>For checks: the two option cards, their buttons (screen pixels), the focus, the title and the Custom line.</summary>
        public (Rect classic, Rect clear, Rect classicButton, Rect clearButton, int focus, string title, string customLine)? DebugLayout =>
            _root == null ? ((Rect, Rect, Rect, Rect, int, string, string)?)null
                : (ScreenRect(_cards[0]), ScreenRect(_cards[1]), ScreenRect(_buttons[0]), ScreenRect(_buttons[1]), _focus, _title.text, _custom.text);

        /// <summary>For checks: picks as a click on that button would.</summary>
        public void DebugPick(BoardMode mode) => Pick(mode);

        /// <summary>For checks: dismisses as Esc would.</summary>
        public void DebugDismiss() => Dismiss();

        /// <summary>For checks: the little boards' cards (0 Classic, 1 Clear) and whether the Clear board's pill is there.</summary>
        public IReadOnlyList<CardView> DebugCards(int board) => _boards[board].GetComponentsInChildren<CardView>(true);
        public RectTransform? DebugPill => _pill;
        public RectTransform DebugPanel => _panel;
        public RectTransform DebugRoot => _root;
        public RectTransform DebugFocusFrame => _focusFrame;
        /// <summary>For checks: the focus frame is on the screen (built whole, on, and not faded out).</summary>
        public bool DebugFrameShown
        {
            get
            {
                if (_focusFrame == null || !_focusFrame.gameObject.activeInHierarchy || FocusMark.Read(_focusFrame).Count < FocusMark.Bands) return false;
                float alpha = 1;
                foreach (var group in _focusFrame.GetComponentsInParent<CanvasGroup>()) alpha *= group.alpha;
                return alpha > 0.5f;
            }
        }
        public RectTransform DebugBoard(int board) => _boards[board];
        public float DebugAlpha => _group.alpha;
        public string DebugPrompts => _prompts.text;
        /// <summary>For checks: the hint line's size (layout units) and its size on screen (pixels).</summary>
        public (int size, float px) DebugPromptsSize => (_prompts.fontSize, _prompts.fontSize * _prompts.transform.lossyScale.y);
        /// <summary>For checks: an option's look as drawn now: its card's and its button's shapes (hovered or not), their tints, and the button's words' colour.</summary>
        public (Sprite card, Color cardTint, Sprite button, Color buttonTint, Color words) DebugOptionLook(int i) =>
            (_cardImages[i].sprite, _cardImages[i].color, _buttonImages[i].sprite, _buttonImages[i].color, _buttons[i].GetComponentInChildren<Text>().color);

        internal static Rect ScreenRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 a = RectTransformUtility.WorldToScreenPoint(null, corners[0]), b = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>
        /// A button's look on hover: its hover sprite; moving onto it brings the focus there too. Only while the pointer is in use
        /// (<see cref="InputMode.Pointer"/>): one resting over a button, hidden by the pad or left behind by the keys, neither lights
        /// it nor takes the focus; once it moves again, what it is over does.
        /// </summary>
        private sealed class HoverSwap : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Image Image = null!;
            public Sprite Normal = null!, Hover = null!;
            public Action? Entered;
            private bool _over, _lit;
            public void OnPointerEnter(PointerEventData e) => _over = true;
            public void OnPointerExit(PointerEventData e) => _over = false;

            // After every Update: the pad's highlight mode and InputMode have settled by then, on the frame the chooser opens too.
            private void LateUpdate()
            {
                // (`-boardmutant hiddenhover`: a hidden pointer hovers too, as it was.)
                bool lit = _over && (InputMode.Pointer || BoardView.DebugStage1Mutant == "hiddenhover");
                if (lit == _lit) return;
                _lit = lit;
                Image.sprite = lit ? Hover : Normal;
                if (lit) Entered?.Invoke();
            }
        }

        private void OnDestroy()
        {
#if ENABLE_INPUT_SYSTEM
            PadFocus.RemoveSource(this);
#endif
            if (_open == this) { _open = null; ClosedFrame = Time.frameCount; }
        }
    }
}

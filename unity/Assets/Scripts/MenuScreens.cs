using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>The game's name, version, and the fan-project notice shown on the title and menu.</summary>
    public static class GameInfo
    {
        public const string Title = "DUEL CIRCUIT";
        public const string Subtitle = "a solo dueling campaign";
        public static string Version => $"v{Application.version}";
        /// <summary>The one-line notice under the title and the menus (AGPL 5(d): copyright, no warranty, where the license is).</summary>
        public const string Notice =
            "Copyright (C) 2026 Jake Joseph and the Duel Circuit authors. Free software under the GNU AGPL v3 or later, with NO WARRANTY. "
            + "An unofficial fan game, not made or approved by Konami. Licenses, credits and source code: About, in the main menu.";
    }

    /// <summary>
    /// Title screen: drifting card pictures (some foiled), the logo, and a glowing "press any button". After a while
    /// idle it fades into attract mode, letting a bot duel play behind the logo, until any button brings you to the menu.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public const float AttractAfter = 45f;

        private RectTransform _root = null!, _drift = null!, _logo = null!;
        private Image _shade = null!;
        private Text _press = null!;
        private RawImage _logoGlow = null!, _pressGlow = null!;
        private CanvasGroup _driftGroup = null!;
        private readonly List<RectTransform> _cards = new List<RectTransform>();
        private float _shown, _attractBlend;
        private ICardDataProvider _data = null!;

        /// <summary>Any button pressed: go to the main menu.</summary>
        public event Action? Continue;
        /// <summary>Attract mode turned on (true) or off (false): a duel should play behind the title.</summary>
        public event Action<bool>? Attract;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public bool InAttract { get; private set; }
        /// <summary>The screen's root (the controller's Highlight style: any button continues, as before).</summary>
        public RectTransform Root => _root;

        public void Init(ICardDataProvider data)
        {
            _data = data;
            Build();
            _root.gameObject.SetActive(false);
        }

        /// <summary>The wall's cards: what each shows (its faces are drawn while the title is open and let go when it closes).</summary>
        private readonly List<(RawImage image, uint code, CardInfo? info, Rarity rarity)> _wall = new List<(RawImage, uint, CardInfo?, Rarity)>();

        private void DrawWall()
        {
            _wallPending.Clear();
            var art = CardView.Art;
            for (int i = 0; i < _wall.Count; i++)
            {
                var code = _wall[i].code;
                // A picture in memory or the disk cache at once (never an HD file: the faces are small and dimmed, JAK-198);
                // the rest show the plain card at most CardFace.WallWidth wide (the game's face for a card without a picture)
                // and fill in a few a frame after the title is up (FillWall). Faces past the plain cards' frame budget fill in
                // over the next frames.
                bool pending = false;
                var picture = art != null ? art.WallPicture(code, decode: false, out pending) : null;
                if (pending) _wallPending.Add(i);
                ShowFace(i, picture);
            }
            DebugWallPendingAtOpen = _wallPending.Count;
            _wallFilledAt = _wallPending.Count == 0 ? 0 : -1;
        }

        /// <summary>Draws one wall face: its picture, else the plain card.</summary>
        private void ShowFace(int i, Texture? picture)
        {
            var (image, code, info, rarity) = _wall[i];
            if (image == null) return;
            image.texture = picture != null ? picture : CardFace.WallPlain(code, info, image.rectTransform.sizeDelta);
            if (CardFace.IsPlain(image.texture)) image.uvRect = new Rect(0, 0, 1, 1);
            CardFace.Tag(image, code, image.rectTransform.sizeDelta, CardFit.Normal, info);
            CardFoil.Apply(image, info, rarity, 0.8f); // about a third foiled; the rest for their rounded corners
        }

        /// <summary>The wall faces whose pictures are still to be decoded (indices into the wall).</summary>
        private readonly List<int> _wallPending = new List<int>();
        private Coroutine? _filling;
        private float _wallOpenedAt;
        private static bool _fillLogged;
        private int _fillDecoded, _fillFrames;
        /// <summary>For checks: seconds from the title opening to its last face filled (0: none was left; -1: not yet).</summary>
        internal float DebugWallFilledAfter => _wallFilledAt;
        private float _wallFilledAt = -1;
        /// <summary>For checks: a fill was stopped with faces left (the title closed, or a duel started).</summary>
        internal bool DebugWallStopped;
        /// <summary>For checks: faces still waiting for their picture.</summary>
        internal int DebugWallPending => _wallPending.Count;
        /// <summary>For checks: faces that waited for their picture when the title opened, and when that was (Time.realtimeSinceStartup).</summary>
        internal int DebugWallPendingAtOpen { get; private set; }
        internal float DebugWallOpenedAt => _wallOpenedAt;
        /// <summary>
        /// For checks (JAK-199), of the last fill: the longest main-thread wall work in one frame (ms), the longest whole frame
        /// (ms, real time), the frames, and the faces done.
        /// </summary>
        internal (double work, double frame, int frames, int decoded) DebugWallFrames => (_fillWorstWork, _fillWorstFrame, _fillFrames, _fillDecoded);
        private double _fillWorstWork, _fillWorstFrame;
        /// <summary>For checks: the wall's faces, and how many show a picture (not the plain card).</summary>
        internal (int faces, int pictures) DebugWallPictures =>
            (_wall.Count, _wall.Count(w => w.image != null && w.image.texture != null && !CardFace.IsPlain(w.image.texture)));
        /// <summary>"nowallfill" (-startupmutant): the wall's faces are never filled in (the fill row must fail).</summary>
        private static readonly bool NoFillMutant = StartupLog.HasMutant("nowallfill");
        /// <summary>About this much of each frame decodes wall pictures.</summary>
        private const double FillBudgetMs = 4;

        /// <summary>The pictures the fill's work in flight belongs to (dropped there when the fill stops).</summary>
        private CardArt? _fillArt;

        /// <summary>
        /// Fills the faces left plain, a few a frame, while the title is open (stopped by Close and by a duel starting). HD
        /// pictures come from workers (JAK-199): a face waiting for one is asked again next frame, and one HD file a frame is decoded.
        /// </summary>
        private System.Collections.IEnumerator FillWall()
        {
            var work = new System.Diagnostics.Stopwatch();
            var whole = new System.Diagnostics.Stopwatch();
            while (_wallPending.Count > 0 && IsOpen)
            {
                yield return null;
                if (whole.IsRunning) _fillWorstFrame = Math.Max(_fillWorstFrame, whole.Elapsed.TotalMilliseconds);
                whole.Restart();
                _fillFrames++;
                work.Restart();
                var art = CardView.Art;
                if (art != _fillArt) _fillArt?.DropWallWork();
                _fillArt = art;
                for (int at = 0; at < _wallPending.Count && work.Elapsed.TotalMilliseconds < FillBudgetMs && IsOpen;)
                {
                    int i = _wallPending[at];
                    if (art == null || i >= _wall.Count || _wall[i].image == null) { _wallPending.RemoveAt(at); continue; }
                    // The size it is drawn at, in pixels (a Retina or 4K screen's too).
                    if (!art.TryWallPicture(_wall[i].code, ShownHeight(i), out var picture)) { at++; continue; }
                    _wallPending.RemoveAt(at);
                    _fillDecoded++;
                    if (picture != null) ShowFace(i, picture);
                }
                if (_wallPending.Count > 0 && work.Elapsed.TotalMilliseconds < FillBudgetMs) art?.DecodeNextWall(ShownHeight(_wallPending[0]));
                _fillWorstWork = Math.Max(_fillWorstWork, work.Elapsed.TotalMilliseconds);
            }
            if (_wallPending.Count == 0 && _wallFilledAt < 0)
            {
                _wallFilledAt = Time.realtimeSinceStartup - _wallOpenedAt;
                // (Once a session: the launch's fill, after the startup summary.)
                if (!_fillLogged) Debug.Log($"startup: title wall filled in {_wallFilledAt * 1000:0} ms after the title opened ({_fillDecoded} decoded, {_fillFrames} frames; "
                    + $"longest wall work in a frame {_fillWorstWork:0.0} ms, longest frame {_fillWorstFrame:0.0} ms)");
                _fillLogged = true;
                yield return null; // (the last frame's length, for the checks)
                _fillWorstFrame = Math.Max(_fillWorstFrame, whole.Elapsed.TotalMilliseconds);
            }
            _filling = null;
        }

        /// <summary>A wall face's height on screen in pixels.</summary>
        private int ShownHeight(int i) => CardFace.PixelWidth(CardLayout.Standard, _wall[i].image.rectTransform.sizeDelta.y);

        /// <summary>Stops filling the wall (a duel is starting: its frames are its own). The faces left stay plain until the next opening.</summary>
        public void StopWallFill()
        {
            if (_wallPending.Count > 0) DebugWallStopped = true;
            if (_filling != null) StopCoroutine(_filling);
            _filling = null;
            _wallPending.Clear();
            _fillArt?.DropWallWork();
            _fillArt = null;
        }

        /// <summary>Lets go of the wall's faces (a hidden title holds no cache memory).</summary>
        private void ReleaseWall()
        {
            StopWallFill();
            foreach (var (image, code, _, _) in _wall)
            {
                if (image == null) continue;
                image.texture = null;
                CardFace.Tag(image, code, image.rectTransform.sizeDelta, CardFit.Normal); // (no texture: the tag goes)
            }
            CardView.Art?.ReleaseWall();
        }

        public void Open()
        {
            int decoded = ArtLoader.Decoded, cached = ArtLoader.CacheHits;
            DrawWall();
            if (StartupLog.Active)
            {
                int pictures = _wall.Count(w => w.image.texture != null && !CardFace.IsPlain(w.image.texture));
                StartupLog.Split($"title: wall drawn ({_wall.Count} faces, {pictures} pictures at once, {ArtLoader.CacheHits - cached} from the disk cache, "
                    + $"{ArtLoader.Decoded - decoded} decoded; {_wallPending.Count} to fill in after)");
            }
            _root.gameObject.SetActive(true);
            StartupLog.Title(); // JAK-108: the title's first opening at launch is a startup mark
            _shown = Time.unscaledTime;
            _wallOpenedAt = Time.realtimeSinceStartup;
            SetAttract(false);
            _attractBlend = 0;
            if (_filling != null) StopCoroutine(_filling);
            DebugWallStopped = false;
            (_fillWorstWork, _fillWorstFrame, _fillFrames, _fillDecoded) = (0, 0, 0, 0);
            _filling = _wallPending.Count > 0 && !NoFillMutant ? StartCoroutine(FillWall()) : null;
        }

        public void Close()
        {
            SetAttract(false);
            _root.gameObject.SetActive(false);
            ReleaseWall();
        }

        /// <summary>
        /// For checks (JAK-198): the wall drawn again from these cards (closed, re-picked in order, opened), as a launch draws it.
        /// </summary>
        internal void DebugRedrawWall(IReadOnlyList<uint> codes)
        {
            Close();
            for (int i = 0; i < _wall.Count && codes.Count > 0; i++)
            {
                var code = codes[i % codes.Count];
                _wall[i] = (_wall[i].image, code, _data.Get(code), _wall[i].rarity);
            }
            Open();
        }

        private void Build()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "title"); // this screen stays navy in every palette for now (JAK-214)
            _root = Ui.Overlay(transform, "Title", 40);
            _shade = Ui.Image(_root, Ui.Hex("#07090E"));

            // Card faces drifting slowly up in tilted columns: your pictures; with fewer than 12 installed, plain cards of the
            // starter and built-in decks' showcase cards too (owner decision N4).
            _drift = Ui.Stretched("Drift", _root, Vector2.zero, Vector2.one);
            _driftGroup = _drift.gameObject.AddComponent<CanvasGroup>();
            _driftGroup.blocksRaycasts = false;
            var art = CardView.Art;
            var installed = art?.Installed ?? (IReadOnlyList<uint>)Array.Empty<uint>();
            var codes = installed.ToList();
            if (installed.Count < 12) codes.AddRange(ShowcaseCodes().Where(c => !codes.Contains(c)));
            PosterView.Cards ??= _data; // posters draw plain cards too (they're built without the card data)
            var rng = new System.Random(Environment.TickCount);
            var tilt = Ui.Placed("Tilt", _drift, Vector2.zero, new Vector2(2600, 2000));
            tilt.localRotation = Quaternion.Euler(0, 0, 12);
            var rarities = new[] { Rarity.UltraRare, Rarity.SecretRare, Rarity.StarlightRare, Rarity.SuperRare, Rarity.PrismaticSecretRare, Rarity.GhostRare };
            for (int col = 0; col < 9; col++)
                for (int row = 0; row < 6; row++)
                {
                    var rt = Ui.Placed("Card", tilt, new Vector2((col - 4) * 270, (row - 2.5f) * 380 + (col % 2) * 190), new Vector2(236, 344));
                    var image = rt.gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    if (codes.Count > 0)
                    {
                        // Its card, drawn when the title opens (DrawWall); about a third in foil.
                        var code = codes[rng.Next(codes.Count)];
                        bool foiled = rng.NextDouble() < 0.35;
                        _wall.Add((image, code, _data.Get(code), foiled ? rarities[rng.Next(rarities.Length)] : Rarity.Common));
                    }
                    else image.color = Ui.Hex("#2A2016");
                    _cards.Add(rt);
                }
            Ui.Image(Ui.Stretched("Darken", _drift, Vector2.zero, Vector2.one), new Color(0.02f, 0.03f, 0.06f, 0.72f)).raycastTarget = false;

            _logo = Ui.Placed("Logo", _root, new Vector2(0, 110), new Vector2(1600, 300));
            float subtitleY = -80;
            if (GameLogo.Texture is Texture2D logoArt)
            {
                // The logo art (art/logo/logo.png): its red and blue halves get a matching glow behind them.
                _logoGlow = Glow(_logo, new Vector2(0, 60), new Vector2(1500, 700), new Color(0.75f, 0.45f, 0.95f, 0.30f));
                const float height = 520;
                var logoImage = Ui.Placed("LogoArt", _logo, new Vector2(0, 60), new Vector2(GameLogo.WidthFor(height), height)).gameObject.AddComponent<RawImage>();
                logoImage.texture = logoArt;
                logoImage.raycastTarget = false;
                subtitleY = -230;
            }
            else
            {
                _logoGlow = Glow(_logo, Vector2.zero, new Vector2(1500, 520), new Color(1f, 0.75f, 0.3f, 0.35f));
                var title = Typography.Hero(Ui.Text(Ui.Placed("Title", _logo, new Vector2(0, 30), new Vector2(1600, 170)), GameInfo.Title, 140, Color.white));
                Typography.Strong(title);
                title.horizontalOverflow = HorizontalWrapMode.Overflow;
                var outline = title.gameObject.AddComponent<Outline>();
                outline.effectColor = Ui.Hex("#C8901E");
                outline.effectDistance = new Vector2(4, -4);
                title.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -10);
            }
            Typography.Italic(Ui.Text(Ui.Placed("Subtitle", _logo, new Vector2(0, subtitleY), new Vector2(1200, 50)), GameInfo.Subtitle.ToUpperInvariant(), TextRole.Title,
                new Color(0.85f, 0.88f, 0.95f)));

            _pressGlow = Glow(_root, new Vector2(0, -250), new Vector2(900, 200), new Color(0.4f, 0.65f, 1f, 0.3f));
            _press = Ui.Text(Ui.Placed("Press", _root, new Vector2(0, -250), new Vector2(1200, 70)), "CLICK OR PRESS ANY KEY", TextRole.Title, Color.white);
            Typography.Strong(_press);
            _press.gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0.4f, 0.9f, 0.8f);

            // The attract duel plays behind: the notice gets a strip of its own so it doesn't run over the hand.
            Ui.Image(Ui.Box(_root, 0, 1028, 1920, 52), new Color(0, 0, 0, 0.75f)).raycastTarget = false;
            Ui.Text(Ui.Box(_root, 30, 1040, 1860, 30), $"{GameInfo.Version}   ·   {GameInfo.Notice}", TextRole.Caption, new Color(1, 1, 1, 0.6f));
        }

        /// <summary>The title wall's plain cards: the starter decks' showcase cards, then the built-in decks' (CampaignScenes.ShowcaseOf).</summary>
        private List<uint> ShowcaseCodes()
        {
            var codes = new List<uint>();
            void Add(uint code) { if (code != 0 && _data.Get(code) != null && !codes.Contains(code)) codes.Add(code); }
            foreach (var starter in CampaignState.Starters)
                foreach (var code in starter.Showcase) Add(code);
            // The built-in decks (StreamingAssets in a build, the repo's decks/ in the editor), top level only.
            var folder = System.IO.Path.Combine(Application.streamingAssetsPath, "decks");
            if (!System.IO.Directory.Exists(folder)) folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "decks"));
            if (System.IO.Directory.Exists(folder))
                foreach (var file in System.IO.Directory.GetFiles(folder, "*.ydk").OrderBy(f => f, StringComparer.Ordinal))
                {
                    try { foreach (var code in CampaignScenes.ShowcaseOf(Deck.LoadYdk(file), _data)) Add(code); }
                    catch (Exception e) { Debug.LogWarning($"Title wall: skipped {file}: {e.Message}"); }
                }
            return codes;
        }

        private static RawImage Glow(Transform parent, Vector2 at, Vector2 size, Color color)
        {
            var glow = Ui.Placed("Glow", parent, at, size).gameObject.AddComponent<RawImage>();
            glow.texture = BoardFx.Textures.Glow;
            glow.color = color;
            glow.raycastTarget = false;
            return glow;
        }

        private void Update()
        {
            if (!IsOpen) return;
            var t = Time.unscaledTime;
            // The cards drift up and wrap around.
            foreach (var card in _cards)
            {
                var p = card.anchoredPosition;
                p.y += Time.unscaledDeltaTime * 22f;
                if (p.y > 1150) p.y -= 6 * 380;
                card.anchoredPosition = p;
            }
            var pulse = 0.5f + 0.5f * Mathf.Sin(t * 3.2f);
            _press.color = new Color(1, 1, 1, Mathf.Lerp(0.35f, 1f, pulse));
            _pressGlow.color = new Color(0.4f, 0.65f, 1f, Mathf.Lerp(0.08f, 0.38f, pulse));
            _logoGlow.color = new Color(1f, 0.75f, 0.3f, 0.25f + 0.1f * Mathf.Sin(t * 1.3f));
            _logo.localScale = Vector3.one * (1 + 0.012f * Mathf.Sin(t * 1.3f));

            if (!InAttract && t - _shown > AttractAfter) SetAttract(true);
            // Attract mode: the background fades so the duel behind shows through (under a scrim, so it reads as a
            // backdrop to the logo, prompt and footer); the logo moves up out of the way.
            _attractBlend = Mathf.MoveTowards(_attractBlend, InAttract ? 1 : 0, Time.unscaledDeltaTime * 0.8f);
            _driftGroup.alpha = 1 - _attractBlend;
            _shade.color = new Color(0.03f, 0.04f, 0.06f, Mathf.Lerp(1f, 0.55f, _attractBlend));
            _logo.anchoredPosition = new Vector2(0, Mathf.Lerp(110, 330, _attractBlend));
            _logo.localScale *= Mathf.Lerp(1f, 0.6f, _attractBlend);

            // Not before input is ready (JAK-197): a key or click made while the loading screen showed mustn't skip the title.
            if (!DuelController.InputOpen || !AnyButton()) return;
            DebugPresses++;
            Continue?.Invoke();
        }

        /// <summary>For -startupcheck: presses the title acted on (JAK-197's keys row).</summary>
        internal static int DebugPresses;

        /// <summary>For automated checks: go into attract mode now.</summary>
        public void DebugAttract() => SetAttract(true);

        /// <summary>For automated checks: as if a button was pressed.</summary>
        public void DebugPress() => Continue?.Invoke();

        private void SetAttract(bool on)
        {
            if (InAttract == on) return;
            InAttract = on;
            Attract?.Invoke(on);
        }

        /// <summary>Any key, mouse button, or controller button this frame.</summary>
        public static bool AnyButton()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && EnterKey.AnyDown(keyboard)) return true;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)) return true;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null)
                foreach (var control in pad.allControls)
                    if (control is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b.wasPressedThisFrame && !(control.parent is UnityEngine.InputSystem.Controls.StickControl))
                        return true;
            return false;
#else
            return Input.anyKeyDown;
#endif
        }
    }

    /// <summary>
    /// The main menu: Campaign at the top (with where you are in it), then free play, the deck editor, replays, settings,
    /// About (licenses, credits, source code) and quit. Mouse, arrow keys + Enter, or a controller (the d-pad jumps between options).
    /// </summary>
    public sealed class MainMenu : MonoBehaviour, IPadScreen
    {
        public enum Choice { Campaign, FreeDuel, TagDuel, DeckEditor, Replays, Settings, Quit, BackToDuel, Concede, About, ImportCards, NewGame, Scorebook }

        private sealed class Item
        {
            public Choice Home, Choice;
            public string Label = "";
            public Image Background = null!;
            public Text Title = null!, Subtitle = null!;
            public RectTransform Box = null!;
            public bool Locked;
            /// <summary>Shown now (the Scorebook only with a campaign save and never over a duel).</summary>
            public bool Shown = true;
        }

        /// <summary>
        /// For checks: each option's box, title box and subtitle box in the 1920x1080 layout from its top-left, with its texts,
        /// and where the notice line at the bottom starts.
        /// </summary>
        public (List<(Choice choice, Rect box, Rect title, Rect subtitle, Text titleText, Text subtitleText)> items, float noticeTop) DebugGeometry()
        {
            var corners = new Vector3[4];
            Rect Of(RectTransform rt)
            {
                rt.GetWorldCorners(corners);
                var a = _root.InverseTransformPoint(corners[0]);
                var b = _root.InverseTransformPoint(corners[2]);
                var size = _root.rect.size;
                return Rect.MinMaxRect(a.x + size.x / 2, size.y / 2 - b.y, b.x + size.x / 2, size.y / 2 - a.y);
            }
            var list = _items.Where(i => i.Shown).Select(i => (i.Choice, Of(i.Box), Of(i.Title.rectTransform), Of(i.Subtitle.rectTransform), i.Title, i.Subtitle)).ToList();
            return (list, Of(_notice).yMin);
        }
        private RectTransform _notice = null!;

        private RectTransform _root = null!, _showcase = null!;
        private readonly List<Item> _items = new List<Item>();
        private int _focus, _openedFrame = -10;
        /// <summary>The option the keys (not the mouse) are on: the Highlight style's start.</summary>
        private int _keyFocus;
        private Text _stats = null!;
        private Func<string>[] _subtitles = Array.Empty<Func<string>>();

        public event Action<Choice>? Chosen;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public RectTransform Root => _root;
        /// <summary>Over a duel (the pause menu): the first option is Back to the duel.</summary>
        public bool OverDuel => _items.Count > 0 && _items[0].Choice == Choice.BackToDuel;

        // ---- The controller's Highlight style (PadFocus): the options top to bottom, New game beside Campaign --------------

        RectTransform IPadScreen.Owner => _root;
        bool IPadScreen.PadMove(Vector2Int dir, bool repeat) => false;
        /// <summary>B over a duel goes back to it (as Esc does); elsewhere it does what it did.</summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            if (action != PadAction.Back || !OverDuel || KeyConfirm.AnyOpen || !ArrowNav.InFront(_root, _root)) return false;
            Choose(0);
            return true;
        }
        string? IPadScreen.PadLegend => null;

        private readonly List<(string key, RectTransform rt)> _padItems = new List<(string, RectTransform)>();

        private IReadOnlyList<(string key, RectTransform rt)> PadItems()
        {
            _padItems.Clear();
            foreach (var item in _items)
            {
                if (!item.Shown) continue;
                _padItems.Add(("menu." + item.Home, item.Box));
                if (item.Home == Choice.Campaign && _newGame != null && _newGame.gameObject.activeInHierarchy)
                    _padItems.Add(("menu.NewGame", (RectTransform)_newGame.transform));
            }
            return _padItems;
        }

        /// <summary>Lines under each option, filled in when the menu opens (campaign progress and so on).</summary>
        public Func<string> CampaignLine = () => "", FreeDuelLine = () => "", StatsLine = () => "";
        /// <summary>
        /// Over a duel that has to be finished first (a campaign duel): a line for the way back, or null for the usual menu.
        /// Then the top two options are Back to the duel and Concede (a loss), Settings and Quit stay, and the others are shut.
        /// </summary>
        public Func<string?> MidDuel = () => null;
        /// <summary>Whether that duel can be conceded (not a watched one).</summary>
        public Func<bool> CanConcede = () => true;
        /// <summary>Whether quitting now loses a duel (the save has it live: the next launch settles it, CampaignState.LiveDuel).</summary>
        public Func<bool> QuitLoses = () => false;
        /// <summary>
        /// Whether a campaign save exists: the Campaign item then shows New game on its right (ALBUM-UI 12.3; owner decision 16
        /// moved it here from the campaign header). Hidden over a duel.
        /// </summary>
        public Func<bool> HasCampaign = () => false;
        /// <summary>Whether Gus's Scorebook has a save to show (its item, between Replays and Settings, is hidden without one).</summary>
        public Func<bool> HasScorebook = () => false;
        private Button _newGame = null!;
        private Outline _newGameRing = null!;
        /// <summary>The keys' focus is on New game (Right on the Campaign item; Left goes back).</summary>
        private bool _newGameFocus;

        /// <summary>For checks: New game shows in the Campaign item, and whether the keys are on it.</summary>
        public (bool shown, bool focused) DebugNewGame => (_newGame != null && _newGame.gameObject.activeInHierarchy, _newGameFocus);

        /// <summary>For checks: each option as shown (its title, and whether it's shut).</summary>
        public List<(Choice choice, string title, bool locked)> DebugItems => _items.Where(i => i.Shown).Select(i => (i.Choice, i.Title.text, i.Locked)).ToList();

        /// <summary>For checks: the option the keys are on.</summary>
        public Choice DebugFocused => _items[_focus].Choice;

        /// <summary>For checks: picks an option as a click would (a shut one does nothing).</summary>
        public void DebugChoose(Choice choice)
        {
            var at = _items.FindIndex(i => i.Choice == choice);
            if (at >= 0) Choose(at);
        }

        /// <summary>The card shown turning on the right, and the rarity to show it at.</summary>
        public Func<(uint code, Rarity rarity)?> Showcase = () => null;

        public void Init()
        {
            _subtitles = new Func<string>[]
            {
                () => CampaignLine(),
                () => FreeDuelLine(),
                () => "Team up with a duelist: two against two on a shared field, Tag Force style.",
                () => "Build with every card. Your campaign decks are here too, as recipes to copy.",
                () => "Watch and share recorded duels.",
                () => "Gus's record of every duel you've played",
                () => "Foils, animation speed, window mode, card pictures.",
                () => "Add your own card pictures: a zip or image files.",
                () => "Licenses, credits and the source code.",
                () => "",
            };
            Build();
            _root.gameObject.SetActive(false);
#if ENABLE_INPUT_SYSTEM
            // The Highlight style starts on the current option (the first, as the menu opens) and remembers the last one.
            // (Its own keys' choice, not a hover's: a pointer resting where the last screen's item was mustn't pick the start.)
            PadFocus.Zones(_root, new PadZone { Id = "menu", Area = _root, Items = PadItems, Start = () => "menu." + _items[_keyFocus].Home });
            PadFocus.Register(this);
#endif
        }

        public void Open()
        {
            _root.gameObject.SetActive(true);
            _openedFrame = Time.frameCount;
            var midDuel = MidDuel();
            // Gus's Scorebook: with a campaign save, never over a duel. Shown, the small items sit closer to make its room.
            bool scorebook = midDuel == null && HasScorebook();
            foreach (var item in _items.Where(i => i.Home == Choice.Scorebook)) item.Shown = scorebook;
            Layout();
            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                item.Choice = item.Home;
                item.Locked = false;
                var title = item.Label;
                var subtitle = _subtitles[i]();
                if (midDuel != null)
                {
                    switch (item.Home)
                    {
                        case Choice.Campaign: item.Choice = Choice.BackToDuel; title = "Back to the duel"; subtitle = midDuel; break;
                        case Choice.FreeDuel:
                            item.Choice = Choice.Concede;
                            title = "Concede";
                            item.Locked = !CanConcede();
                            subtitle = item.Locked ? "You're watching this duel: it plays to the end." : "Give up this duel. It counts as a loss.";
                            break;
                        case Choice.TagDuel: case Choice.DeckEditor: case Choice.Replays: case Choice.ImportCards:
                            item.Locked = true;
                            subtitle = "Finish or concede your duel first.";
                            break;
                        case Choice.Quit when QuitLoses(): subtitle = "Close the game. Your duel counts as a loss."; break;
                    }
                }
                item.Title.text = title.ToUpperInvariant();
                item.Title.color = item.Locked ? new Color(1, 1, 1, 0.35f) : Color.white;
                item.Subtitle.text = subtitle;
            }
            // New game, inside the Campaign item: with a save, and not over a duel. The subtitle wraps before it.
            bool newGame = midDuel == null && HasCampaign();
            _newGame.gameObject.SetActive(newGame);
            _newGameFocus = false;
            if (_items.Count > 0) _items[0].Subtitle.rectTransform.sizeDelta = new Vector2(newGame ? 490 : 700, 50);
            _stats.text = StatsLine();
            ShowCard();
            Focus(_keyFocus = 0);
        }

        public void Close() => _root.gameObject.SetActive(false);

        private void Build()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "menu"); // this screen stays navy in every palette for now (JAK-214)
            _root = Ui.Overlay(transform, "Menu", 35);
            Ui.Image(_root, Ui.Hex("#0B0E15"));
            var glow = Ui.Placed("Glow", _root, new Vector2(520, 40), new Vector2(1300, 1300)).gameObject.AddComponent<RawImage>();
            glow.texture = BoardFx.Textures.Glow;
            glow.color = new Color(0.3f, 0.4f, 0.9f, 0.14f);
            glow.raycastTarget = false;

            if (GameLogo.Texture is Texture2D logoArt)
            {
                // The logo art in the header's place, left-aligned with the menu below it.
                const float height = 170;
                var logoImage = Ui.Box(_root, 90, 30, GameLogo.WidthFor(height), height).gameObject.AddComponent<RawImage>();
                logoImage.texture = logoArt;
                logoImage.raycastTarget = false;
            }
            else
            {
                var title = Typography.Hero(Ui.Text(Ui.Box(_root, 110, 60, 1000, 110), GameInfo.Title, 76, Color.white, TextAnchor.MiddleLeft));
                Typography.Strong(title);
                var outline = title.gameObject.AddComponent<Outline>();
                outline.effectColor = Ui.Hex("#C8901E");
                outline.effectDistance = new Vector2(3, -3);
            }

            var labels = new[] { ("Campaign", Choice.Campaign), ("Free Duel", Choice.FreeDuel), ("Tag Duel", Choice.TagDuel), ("Deck Editor", Choice.DeckEditor),
                ("Replays", Choice.Replays), ("Scorebook", Choice.Scorebook), ("Settings", Choice.Settings), ("Import Cards", Choice.ImportCards), ("About", Choice.About), ("Quit", Choice.Quit) };
            float y = 210;
            for (int i = 0; i < labels.Length; i++)
            {
                var (label, choice) = labels[i];
                bool big = i == 0;
                // (Placed by Layout: nine options 80 apart, ten 72 apart.)
                var h = big ? 150f : 80f;
                var rt = Ui.Box(_root, 110, y, 760, h - 12);
                var bg = Ui.Image(rt, Ui.Hex("#1A2030"));
                // The first item stands out: Title (34) against Heading (26) for the rest (it was 46 against 30 before the scale).
                var text = Ui.Text(Ui.Box(rt, 36, big ? 14 : 6, 700, big ? 70 : 36), label.ToUpperInvariant(), big ? TextRole.Title : TextRole.Heading, Color.white, TextAnchor.MiddleLeft);
                Typography.Strong(text);
                var sub = Ui.Text(Ui.Box(rt, 38, big ? 84 : 44, 700, big ? 50 : 22), "", big ? UiTheme.Size(TextRole.Label) : UiTheme.Size(TextRole.Small), new Color(0.72f, 0.76f, 0.86f), TextAnchor.UpperLeft);
                sub.supportRichText = true;
                int index = i;
                Ui.Clickable(rt, () => Choose(index), hover: () => Focus(index));
                _items.Add(new Item { Home = choice, Choice = choice, Label = label, Background = bg, Title = text, Subtitle = sub, Box = rt });
                y += h + (big ? 18 : 0);
                if (big)
                {
                    _newGame = Ui.BoxButton(rt, 540, 14, 196, 46, "New game", () => { _newGameFocus = true; Chosen?.Invoke(Choice.NewGame); }, TextRole.Label);
                    _newGame.name = "NewGame";
                    _newGame.GetComponentInChildren<Text>().color = UiTheme.Current.Bad;
                    var tip = _newGame.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "New game";
                    tip.Body = "Start a new campaign. You're asked before anything is replaced.";
                    _newGameRing = _newGame.gameObject.AddComponent<Outline>();
                    _newGameRing.effectColor = UiTheme.Current.Gold;
                    _newGameRing.effectDistance = new Vector2(2, -2);
                    _newGameRing.enabled = false;
                }
            }

            _showcase = Ui.Placed("Showcase", _root, new Vector2(470, 40), new Vector2(380, 554));
            _stats = Ui.Text(Ui.Placed("Stats", _root, new Vector2(470, -300), new Vector2(700, 90)), "", TextRole.Body, new Color(0.8f, 0.83f, 0.9f));
            _stats.supportRichText = true;
            _notice = Ui.Box(_root, 30, 1040, 1860, 30);
            Ui.Text(_notice, $"{GameInfo.Version}   ·   {GameInfo.Notice}", TextRole.Caption, new Color(1, 1, 1, 0.6f));
            foreach (var item in _items.Where(i => i.Home == Choice.Scorebook)) item.Shown = false;
            Layout();
        }

        /// <summary>
        /// The options top to bottom, the hidden ones leaving no gap: Campaign 150 tall, the rest 80 apart (68 tall) as nine
        /// options, or 72 apart (60 tall, title and subtitle drawn closer) as ten, so the last ends by 1014, clear of the notice at 1040.
        /// </summary>
        private void Layout()
        {
            int small = _items.Count(i => i.Shown) - 1;
            float step = small > 8 ? 72 : 80;
            float y = 210;
            foreach (var item in _items)
            {
                item.Box.gameObject.SetActive(item.Shown);
                if (!item.Shown) continue;
                bool big = item.Home == Choice.Campaign;
                float h = big ? 150 : step;
                item.Box.anchoredPosition = new Vector2(110, -y);
                item.Box.sizeDelta = new Vector2(760, h - 12);
                if (!big)
                {
                    bool tight = step < 80;
                    item.Title.rectTransform.anchoredPosition = new Vector2(36, tight ? -4 : -6);
                    item.Title.rectTransform.sizeDelta = new Vector2(700, tight ? 32 : 36);
                    item.Subtitle.rectTransform.anchoredPosition = new Vector2(38, tight ? -36 : -44);
                }
                y += h + (big ? 18 : 0);
            }
        }

        /// <summary>The next shown option from <paramref name="from"/> going <paramref name="by"/> (1 down, -1 up), wrapping.</summary>
        private int Step(int from, int by)
        {
            for (int k = 1; k <= _items.Count; k++)
            {
                int i = ((from + by * k) % _items.Count + _items.Count) % _items.Count;
                if (_items[i].Shown) return i;
            }
            return from;
        }

        private void ShowCard()
        {
            for (int i = _showcase.childCount - 1; i >= 0; i--) Destroy(_showcase.GetChild(i).gameObject);
            if (Showcase() is not { } pick) return;
            // The picture when there is one, else the plain card (Full at the showcase's size).
            var image = Ui.Stretched("Card", _showcase, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            CardFace.Draw(image, pick.code, FindInfo(pick.code), _showcase.sizeDelta);
            CardFoil.Apply(image, FindInfo(pick.code), pick.rarity, 1f);
            CardFoil.Tilting(image);
        }

        /// <summary>Card data for the showcase (set by the controller).</summary>
        public Func<uint, CardInfo?> FindInfo = _ => null;

        private void Update()
        {
            if (!IsOpen) return;
            // A slow turn, like a card on a stand.
            _showcase.localRotation = Quaternion.Euler(0, 18 * Mathf.Sin(Time.unscaledTime * 0.6f), 2 * Mathf.Sin(Time.unscaledTime * 0.4f));
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            // Not on the frame it opened: the Esc or Enter that closed the screen over it (About, Settings) isn't read twice.
            // Not before input is ready (JAK-197): a key pressed while the loading screen showed mustn't choose here.
            if (k == null || Time.frameCount == _openedFrame || !DuelController.InputOpen) return;
            if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) Focus(_keyFocus = Step(_focus, 1));
            if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Focus(_keyFocus = Step(_focus, -1));
            // On the Campaign item: Right to New game, Left back (the d-pad too: ControllerSupport snaps the cursor to it).
            if (_focus == 0 && _newGame.gameObject.activeInHierarchy && k.rightArrowKey.wasPressedThisFrame) { _newGameFocus = true; Focus(0); }
            if (_newGameFocus && k.leftArrowKey.wasPressedThisFrame) { _newGameFocus = false; Focus(0); }
            if ((EnterKey.Down(k) || k.spaceKey.wasPressedThisFrame) && _newGameFocus && _focus == 0) Chosen?.Invoke(Choice.NewGame);
            else if (EnterKey.Down(k) || k.spaceKey.wasPressedThisFrame) Choose(_focus);
            // Over a duel, Esc goes back to it.
            else if (k.escapeKey.wasPressedThisFrame && _items.Count > 0 && _items[0].Choice == Choice.BackToDuel) Choose(0);
#endif
        }

        private void Focus(int index)
        {
            if (index != 0) _newGameFocus = false;
            _focus = index;
            if (_newGameRing != null) _newGameRing.enabled = _newGameFocus;
            for (int i = 0; i < _items.Count; i++)
                _items[i].Background.color = i == index ? Ui.Hex(_items[i].Locked ? "#242A38" : "#2F3F66") : Ui.Hex("#1A2030");
        }

        private void Choose(int index)
        {
            Focus(index);
            if (_items[index].Locked) return; // shut while a campaign duel is under way
            Chosen?.Invoke(_items[index].Choice);
        }
    }

    /// <summary>Settings: foils, default animation speed, window mode, where card pictures come from and the preferred art style.</summary>
    public sealed class SettingsScreen : MonoBehaviour, IPadScreen
    {
        private RectTransform _root = null!, _rows = null!;
        public event Action? Closed;
        /// <summary>Speed choices (events per second) and the one in use; set by the controller.</summary>
        public float[] Speeds = Array.Empty<float>();
        public Func<int> GetSpeed = () => 0;
        public Action<int> SetSpeed = _ => { };

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public RectTransform Root => _root;
        private ScrollRect _scroll = null!;

        // ---- The controller's Highlight style (PadFocus): every row is an item, kept by its name across Refresh ------------

        /// <summary>The rows of the last Refresh (by name), each row's value button, and its steps back and forth.</summary>
        private readonly List<(string key, RectTransform rt)> _padRows = new List<(string, RectTransform)>();
        private readonly Dictionary<RectTransform, RectTransform> _rowValue = new Dictionary<RectTransform, RectTransform>();
        private readonly Dictionary<RectTransform, (Action? back, Action? forward, bool repeats)> _rowSteps = new Dictionary<RectTransform, (Action?, Action?, bool)>();

        RectTransform IPadScreen.Owner => _root;

        /// <summary>Left / Right on a row step its value back and forth (a volume repeats while held; the others step once a press).</summary>
        bool IPadScreen.PadMove(Vector2Int dir, bool repeat)
        {
#if ENABLE_INPUT_SYSTEM
            if (dir.x == 0) return false;
            var current = PadFocus.Current;
            if (current == null || !_rowSteps.TryGetValue(current, out var steps)) return current != null && current.IsChildOf(_root);
            if (repeat && !steps.repeats) return true;
            (dir.x < 0 ? steps.back : steps.forward)?.Invoke();
            return true;
#else
            return false;
#endif
        }

        /// <summary>B closes Settings (as its Back button does).</summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            // (Not while a button is being bound, a confirm is up, or anything covers the screen.)
            bool capturing = ControllerBindings.Capturing != null;
#if ENABLE_INPUT_SYSTEM
            if (PadFocus.DebugNoSettingsGate) capturing = false; // (checks: the other guard alone)
#endif
            if (action != PadAction.Back || capturing || KeyConfirm.AnyOpen || !ArrowNav.InFront(_root, _root)) return false;
            Back();
            return true;
        }

        string? IPadScreen.PadLegend => ControllerBindings.Cached("settings", () =>
            $"{ControllerBindings.Label(PadAction.Select)}  change  ·  D-pad left / right  step  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  "
            + $"D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");

        /// <summary>For checks: the rows' names in order (as the Highlight style sees them).</summary>
        public List<string> DebugPadRows() => _padRows.Select(r => r.key).ToList();

        /// <summary>For checks: a row by name (null: none).</summary>
        public RectTransform? DebugPadRow(string name)
        {
            foreach (var (key, rt) in _padRows)
                if (key == name && rt != null) return rt;
            return null;
        }

        /// <summary>For checks: a row's value as shown (its button's or value's text), without scrolling.</summary>
        public string? DebugRowValue(string name)
        {
            foreach (var (key, rt) in _padRows)
            {
                if (key != name || rt == null) continue;
                var texts = rt.GetComponentsInChildren<Text>();
                return texts.Length > 0 ? texts[texts.Length - 1].text : null;
            }
            return null;
        }

        /// <summary>For checks: scrolls the rows (1 = top, 0 = bottom).</summary>
        public void DebugScroll(float position) { Canvas.ForceUpdateCanvases(); _scroll.verticalNormalizedPosition = position; }

        /// <summary>For checks: scrolls a row into view and returns its button's (or value's) text, or null if there's no such row.</summary>
        public string? DebugShowRow(string name)
        {
            Canvas.ForceUpdateCanvases();
            foreach (Transform row in _rows)
            {
                var texts = row.GetComponentsInChildren<Text>();
                if (texts.Length < 2 || texts[0].text != name) continue;
                float room = _rows.rect.height - ((RectTransform)_scroll.viewport).rect.height;
                float top = -((RectTransform)row).anchoredPosition.y - 200;
                _scroll.verticalNormalizedPosition = room <= 0 ? 1 : Mathf.Clamp01(1 - top / room);
                return texts[texts.Length - 1].text;
            }
            return null;
        }

        public void Init()
        {
            _root = Ui.Overlay(transform, "Settings", 36);
            _ground = Ui.Image(_root, Ground);
            Typography.Strong(Ui.Text(Ui.Box(_root, 110, 60, 1000, 100), "SETTINGS", TextRole.Display, UiTheme.Current.Highlight, TextAnchor.MiddleLeft));
            // More settings than fit: the rows scroll.
            var viewport = Ui.Box(_root, 110, 180, 1700, 760);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            _rows = Ui.Rect("Rows", viewport);
            _rows.anchorMin = new Vector2(0, 1);
            _rows.anchorMax = new Vector2(1, 1);
            _rows.pivot = new Vector2(0.5f, 1);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll = scroll;
            scroll.viewport = viewport;
            scroll.content = _rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            // A fade at the list's bottom edge: more rows below (the list ends with room to scroll the last one clear of it).
            var fade = Ui.Box(_root, 110, 180 + 760 - 48, 1700, 48).gameObject.AddComponent<RawImage>();
            fade.texture = FadeTexture(Ground);
            fade.raycastTarget = false;
            _fade = fade;
            Ui.BoxButton(_root, 110, 960, 240, 60, "Back", Back, TextRole.Subhead);
            _notice = Ui.Text(Ui.Box(_root, 30, 1040, 1860, 30), $"{GameInfo.Version}   ·   {GameInfo.Notice}", TextRole.Caption, NoticeColor);
            _root.gameObject.SetActive(false);
            UiTheme.Changed += Recolor;
#if ENABLE_INPUT_SYSTEM
            // The rows are one zone (Back, outside it, is found below them); A clicks a row's value button.
            PadFocus.Zones(_root, new PadZone
            {
                Id = "rows", Area = viewport, Items = () => _padRows,
                Start = () => _padRows.Count > 0 ? _padRows[0].key : null,
                ClickTarget = rt => _rowValue.TryGetValue(rt, out var value) ? value : null,
            });
            PadFocus.Register(this);
#endif
        }

        private Image _ground = null!;
        private RawImage _fade = null!;
        private Text _notice = null!;

        /// <summary>The screen's own dark: Classic's is no theme role (docs/dev/PALETTES-DESIGN-2026-12-29.md, section 7).</summary>
        private static Color Ground => UiTheme.Current.Pick(Ui.Hex("#0B0E15"), UiTheme.Current.Deep);
        private static Color NoticeColor => UiTheme.Current.Pick(new Color(1, 1, 1, 0.6f), UiTheme.Current.TextMuted);

        /// <summary>
        /// What stands outside the rows, in the palette now (the Colors row changes it with this screen open): the ground, the
        /// list's bottom fade and the notice. The rows are drawn again by every step; Back repaints itself (<see cref="UiHover"/>).
        /// </summary>
        private void Recolor()
        {
            if (_ground == null || _ground.color == Ground || PaletteMutant.Is("settings")) return;
            _ground.color = Ground;
            _notice.color = NoticeColor;
            if (_fade.texture != null) Destroy(_fade.texture);
            _fade.texture = FadeTexture(Ground);
        }

        private void OnDestroy() => UiTheme.Changed -= Recolor;

        public void Open()
        {
            _root.gameObject.SetActive(true);
            Recolor();
            _scroll.StopMovement();
            _rows.anchoredPosition = new Vector2(_rows.anchoredPosition.x, 0); // opened, it starts at the top; a redraw stays where it is
            Refresh();
        }

        public void Close() => _root.gameObject.SetActive(false);

        /// <summary>The Back button: closes the screen and returns to wherever it was opened from.</summary>
        public void Back()
        {
            _root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        /// <summary>
        /// The row the keys are on (the UI's selection) and which of the row's controls it is; null: none, or not to be kept.
        /// A controller's frame keeps its own row (<see cref="PadFocus"/>), and while a button is being bound the UI still hears
        /// the controller, so nothing may be selected for it to move from or press.
        /// </summary>
        private (string row, int control)? SelectedControl()
        {
            if (ControllerBindings.Capturing != null && WindowSize.DebugMutant != "bindpress") return null;
#if ENABLE_INPUT_SYSTEM
            if (PadFocus.Driving) return null;
#endif
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            if (selected == null || !selected.transform.IsChildOf(_rows)) return null;
            foreach (var (key, rt) in _padRows)
                if (rt != null && selected.transform.IsChildOf(rt))
                    return (key, Array.FindIndex(rt.GetComponentsInChildren<Selectable>(), s => s.gameObject == selected));
            return null;
        }

        /// <summary>Selects that control on the rows as drawn now (a row that's gone: nothing).</summary>
        private void SelectControl((string row, int control)? kept)
        {
            if (kept is null || WindowSize.DebugMutant == "rowlost" || EventSystem.current.alreadySelecting) return;
            var (row, control) = kept.Value;
            foreach (var (key, rt) in _padRows)
            {
                if (key != row) continue;
                var controls = rt.GetComponentsInChildren<Selectable>();
                if (control >= 0 && control < controls.Length) EventSystem.current.SetSelectedGameObject(controls[control].gameObject);
                return;
            }
        }

        /// <summary>
        /// A row's button: does it, and draws the rows again. Pressed by Enter it stays selected, to be pressed again; a click
        /// selects its button unseen, and Enter must not press that one (not told by <see cref="InputMode"/>: F11 moves the
        /// window under a resting mouse, which then looks used).
        /// </summary>
        private void Press(Action change)
        {
            bool byEnter = false;
#if ENABLE_INPUT_SYSTEM
            byEnter = EventSystem.current != null && EventSystem.current.currentInputModule is UnityEngine.InputSystem.UI.InputSystemUIInputModule module
                && module.submit != null && module.submit.action != null && module.submit.action.WasPerformedThisDynamicUpdate(); // (the module's own test)
#endif
            if (!byEnter) ArrowNav.DropButtonFocus(_rows);
            change();
            Refresh();
        }

        /// <summary>Draws every row again. The list stays where it is scrolled to, and the selected row stays selected (JAK-221).</summary>
        private void Refresh()
        {
            var kept = SelectedControl();
            for (int i = _rows.childCount - 1; i >= 0; i--) Destroy(_rows.GetChild(i).gameObject);
            _padRows.Clear();
            _rowValue.Clear();
            _rowSteps.Clear();
            var T = UiTheme.Current;
            Color words = T.Pick(Color.white, T.Text), helpWords = T.Pick(new Color(0.72f, 0.76f, 0.86f), T.TextMuted);
            float y = 0;
            void Heading(string text)
            {
                Typography.Strong(Ui.Text(Ui.Box(_rows, 6, y + 10, 1000, 34), text, TextRole.Body, T.Highlight, TextAnchor.MiddleLeft));
                y += 48;
            }
            string OnOff(bool on) => on ? "On" : "Off";
            // A row: its name, help and value. A click (or the pad's A) steps the value forward; the pad's Left steps it back
            // (`back`: for a two-way value, the same step; `steps` false: a button that isn't a value, such as a binding).
            void Row(string name, string value, string help, Action? change, Action? back = null, bool steps = true)
            {
                var rt = Ui.Box(_rows, 0, y, 1700, 94);
                Ui.Pane(rt, T.Pick(Ui.Hex("#1A2030"), T.Panel));
                Typography.Strong(Ui.Text(Ui.Box(rt, 30, 8, 500, 42), name, TextRole.Heading, words, TextAnchor.MiddleLeft));
                Ui.Text(Ui.Box(rt, 30, 50, 1100, 40), help, TextRole.Small, helpWords, TextAnchor.UpperLeft);
                _padRows.Add((name, rt));
                if (change != null)
                {
                    var button = Ui.BoxButton(rt, 1260, 19, 400, 56, value, () => Press(change), TextRole.Label);
                    _rowValue[rt] = (RectTransform)button.transform;
                    var backStep = back ?? change;
                    if (steps) _rowSteps[rt] = (() => { Sounds.Play("click"); backStep(); Refresh(); }, () => { Sounds.Play("click"); change(); Refresh(); }, false);
                }
                else Ui.Text(Ui.Box(rt, 1160, 0, 500, 94), value, TextRole.Body, words, TextAnchor.MiddleRight);
                y += 104;
            }
            // A Board display switch's row (JAK-96, design note A): inset under "Board display", a step darker, its name a size
            // smaller; its value button in the same column as every row's (x 1260..1660 of the list).
            void SubRow(string name, string value, string help, Action change)
            {
                var rt = Ui.Box(_rows, 48, y, 1652, 94);
                Ui.Pane(rt, T.Pick(Ui.Hex("#151A27"), T.PanelDeep));
                Typography.Strong(Ui.Text(Ui.Box(rt, 30, 10, 500, 38), name, TextRole.Subhead, words, TextAnchor.MiddleLeft));
                Ui.Text(Ui.Box(rt, 30, 50, 1052, 40), help, TextRole.Small, helpWords, TextAnchor.UpperLeft);
                _padRows.Add((name, rt));
                var button = Ui.BoxButton(rt, 1212, 19, 400, 56, value, () => Press(change), TextRole.Label);
                _rowValue[rt] = (RectTransform)button.transform;
                _rowSteps[rt] = (() => { Sounds.Play("click"); change(); Refresh(); }, () => { Sounds.Play("click"); change(); Refresh(); }, false);
                y += 104;
            }
            void Times(int n, Action step) { for (int i = 0; i < n; i++) step(); }
            Heading("GAME");
            var foils = CardFoil.ModeLabel.Replace("Foils: ", "");
            Row("Foils", foils.Length > 0 ? char.ToUpperInvariant(foils[0]) + foils.Substring(1) : foils,
                "On: each card at your best copy (campaign) or its rarest classic printing. Showcase: rarest printing of all. Off: plain.",
                CardFoil.CycleMode, () => Times(2, CardFoil.CycleMode));
            Row("Foil intensity", FxSettings.FoilIntensityLabel,
                "How strongly foil cards shine: Subtle, Standard or Vivid. Their names, rainbow and the flash where the light catches them all follow it.",
                () => FxSettings.FoilIntensity = (FxSettings.FoilIntensity + 1) % 3, () => FxSettings.FoilIntensity = (FxSettings.FoilIntensity + 2) % 3);
            Row("Card tilt", OnOff(FxSettings.CardTilt) + (FxSettings.ReducedMotion ? " (reduced motion)" : ""),
                "In the card detail and the reading view, the card tilts a little toward the pointer and its foil catches the light as it turns.",
                () => FxSettings.CardTilt = !FxSettings.CardTilt);
            Row("Card grades", CardWear.Mode == CardWear.Display.Full ? "Full" : "Label only",
                "Full: your copies show their condition (soft corners at Near Mint, scratches when Played, creases when Damaged). "
                + "Label only: cards look pristine; the condition shows in words.",
                CardWear.CycleMode);
            Row("Prized moments", OnOff(FxSettings.PrizedMoments),
                "A Gem Mint Secret Rare or better of yours sparkles and chimes (in the music's key) when it lands face-up, once a duel.",
                () => FxSettings.PrizedMoments = !FxSettings.PrizedMoments);
            var speed = Speeds.Length > 0 ? Speeds[GetSpeed()] : 0;
            Row("Duel speed", $"{speed:0.#} events / s", "How fast duels play (the +/- buttons change it during a duel). Animations are full length up to 4.",
                () => SetSpeed((GetSpeed() + 1) % Speeds.Length), () => SetSpeed((GetSpeed() + Speeds.Length - 1) % Speeds.Length));
            Row("Chain prompts", DuelController.ResponseSetting.ToString(),
                "When a duel stops to ask \"Chain?\". Auto: when your opponent plays something, or one of your effects suits the moment. "
                + "On: every chance. Off: only your own cards' effects right after your plays. Hold Shift (or LT) to be asked once. Also on the board.",
                () => { DuelController.ResponseSetting = DuelController.ResponseSetting switch { Ygo.Engine.Interactive.ResponseMode.Auto => Ygo.Engine.Interactive.ResponseMode.On, Ygo.Engine.Interactive.ResponseMode.On => Ygo.Engine.Interactive.ResponseMode.Off, _ => Ygo.Engine.Interactive.ResponseMode.Auto }; },
                () => { DuelController.ResponseSetting = DuelController.ResponseSetting switch { Ygo.Engine.Interactive.ResponseMode.Auto => Ygo.Engine.Interactive.ResponseMode.Off, Ygo.Engine.Interactive.ResponseMode.Off => Ygo.Engine.Interactive.ResponseMode.On, _ => Ygo.Engine.Interactive.ResponseMode.Auto }; });
            Heading("DUEL PRESENTATION");
            BoardDisplayRows(Row, SubRow, () => y, OnOff);
            Row("Repeated animations", FxSettings.ShorterRepeats ? "Shorter" : "Full every time",
                "Summon scenes and spotlights play in full the first time in a duel and quicker after; an ace's cut-in plays once.",
                () => FxSettings.ShorterRepeats = !FxSettings.ShorterRepeats);
            Row("Reduced motion", OnOff(FxSettings.ReducedMotion),
                "Turns off screen shake, flashes, summon scenes, cut-ins and drifting particles in one go. Everything that happens still shows.",
                () => FxSettings.ReducedMotion = !FxSettings.ReducedMotion);
            Row("Summon scenes", OnOff(FxSettings.SummonScenesOn) + (FxSettings.ReducedMotion ? " (reduced motion)" : ""),
                "The Fusion vortex, Synchro rings, Xyz galaxy, Link arrows and Ritual circle before an Extra Deck or Ritual monster lands.",
                () => FxSettings.SummonScenesOn = !FxSettings.SummonScenesOn);
            Row("Ace cut-ins", OnOff(FxSettings.CutInsOn) + (FxSettings.ReducedMotion ? " (reduced motion)" : ""),
                "The full-width banner with the card's art when a Level 8+ or 3000+ ATK monster arrives.",
                () => FxSettings.CutInsOn = !FxSettings.CutInsOn);
            Row("Screen shake", OnOff(FxSettings.ShakeOn) + (FxSettings.ReducedMotion ? " (reduced motion)" : ""),
                "The board shakes on big hits and big summons.", () => FxSettings.ShakeOn = !FxSettings.ShakeOn);
            Row("Flashes", OnOff(FxSettings.FlashesOn) + (FxSettings.ReducedMotion ? " (reduced motion)" : ""),
                "Full-screen color flashes when you take damage and on the final blow.", () => FxSettings.FlashesOn = !FxSettings.FlashesOn);
            Row("Slow down for combos", OnOff(FxSettings.SlowForCombos),
                "While a headliner's combo plays, the duel runs at Normal speed even when you've set it faster, so you can follow it. Off keeps your speed.",
                () => FxSettings.SlowForCombos = !FxSettings.SlowForCombos);
            Row("Card text size", FxSettings.TextSizeLabel,
                "Larger text for card effects, the duel log, dialogs and the deck editor's reading view.",
                () => FxSettings.TextSize = (FxSettings.TextSize + 1) % 3, () => FxSettings.TextSize = (FxSettings.TextSize + 2) % 3);
            Row("Card term help", OnOff(FxSettings.CardTermHelp),
                "Card-text terms (Quick Effect, once per turn, negate the activation...) in blue in the card detail; point at one to see what it means.",
                () => FxSettings.CardTermHelp = !FxSettings.CardTermHelp);
            Heading("SOUND AND SCREEN");
            int soundFirst = _rows.childCount;
            y = SettingsSound.Build(_rows, y, Refresh);
            PadSoundRows(soundFirst);
            var colors = ColorSettings.Palette;
            Row("Colors", ColorSettings.Label(colors), ColorSettings.Help(colors),
                () => ColorSettings.Palette = colors == Palette.Classic ? Palette.InkBlack : Palette.Classic);
            Swatches(_padRows[_padRows.Count - 1].rt, Palette.Classic, 20, colors);
            Swatches(_padRows[_padRows.Count - 1].rt, Palette.InkBlack, 52, colors);
            Row("Window", Screen.fullScreen ? "Full screen" : "Windowed", "Switch between full screen and a window. The window can be dragged to any size; its size is kept for next time. " + WindowSize.KeysLine,
                WindowSize.Toggle);
            _shownFull = Screen.fullScreen;
            var (shownW, shownH) = WindowSize.ShownSize();
            _shownSize = (shownW, shownH);
            bool macFull = WindowSize.FullScreenIsDisplaysOwn; // (a Mac keeps a full screen at the display's own size: JAK-107 round 2)
            Row("Resolution", macFull ? "Display's own" : $"{shownW} x {shownH}",
                macFull
                    ? $"On a Mac, full screen is always the display's own size ({shownW} x {shownH}). A size picked here applies in a window. Kept for next time."
                    : "Display's own, or one of its sizes. In a window it resizes the window. Kept for next time.",
                OpenResolutionPicker, steps: false);
            var art = CardView.Art;
            Row("Card pictures", $"{art?.Installed.Count ?? 0} installed",
                art == null ? "No picture folders." : $"From: {string.Join("  +  ", art.Folders.Select(f => Shorten(f, 56)))}. Add <card id>.jpg files to the first.", null);
            if (art != null)
            {
                var styles = art.Styles;
                Row("Prefer style", art.Preferred.Length == 0 ? "(none)" : CardArt.Label(art.Preferred),
                    styles.Count == 0
                        ? $"Alternate pictures (extended art, manga...) go in {Shorten(art.StylesRoot, 56)}/<style>/<card id>.jpg; each folder is a style."
                        : $"{string.Join(", ", styles.Select(CardArt.Label))}, from {Shorten(art.StylesRoot, 56)}. For cards with no Artwork choice of their own.",
                    styles.Count == 0 ? null : art.CyclePreferred, () => Times(styles.Count, art.CyclePreferred));
            }
            Heading("CONTROLLER");
            Row("Controller style", PadSettings.StyleLabel(PadSettings.Style),
                "Highlight: the D-pad or left stick moves a frame from item to item, and A chooses. Cursor: the left stick moves a pointer "
                + $"that A clicks, and the D-pad jumps it. Hold {ControllerBindings.Label(PadAction.SwitchStyle)} (Switch style) to swap them on any screen.",
                PadSettings.ToggleStyleAndSay);
            Row("Button names", PadSettings.NamesLabel(PadSettings.Names),
                "The names the button hints use. Auto: the controller's own (Xbox when it can't tell). The bottom button always chooses.",
                () => PadSettings.Names = (PadNames)(((int)PadSettings.Names + 1) % 4), () => PadSettings.Names = (PadNames)(((int)PadSettings.Names + 3) % 4));
            foreach (PadAction action in Enum.GetValues(typeof(PadAction)))
            {
                var a = action;
                bool waiting = ControllerBindings.Capturing == a;
                Row(ControllerBindings.Name(a), waiting ? "Press a button..." : ControllerBindings.Label(a), ControllerBindings.Help(a),
                    () =>
                    {
                        if (ControllerBindings.Capturing != null) return;
                        var kept = SelectedControl();
                        ControllerBindings.BeginCapture(a, () => { Refresh(); SelectControl(kept); });
                    }, steps: false);
            }
            Row("Reset buttons", "Reset", "Back to A select, B back, X right-click, Y extra, LB/RB pages, Start pause, LT ask, RT check field, View card terms, hold L3 switch style and R3 read card.",
                ControllerBindings.Reset, steps: false);
            _rows.sizeDelta = new Vector2(0, y + 48);
            SelectControl(kept);
        }

        /// <summary>
        /// A palette's strip on the Colors row: ground, panel, words, you, them. Read from that palette's own theme, so both show
        /// whichever is on; the one in use has a gold frame. No words in it (the row's value is its last text), no clicks.
        /// </summary>
        private static void Swatches(RectTransform row, Palette palette, float y, Palette current)
        {
            var theme = UiTheme.Resolve(palette, Place.MainStreet);
            var strip = Ui.Box(row, 1140, y, 108, 22);
            strip.name = $"Swatches {ColorSettings.Label(palette)}";
            var fills = new[] { theme.Base, theme.Panel, theme.Text, Ui.Hex("#4FA3FF"), Ui.Hex("#FF5A5A") };
            for (int i = 0; i < fills.Length; i++)
            {
                var swatch = Ui.Box(strip, i * 22, 0, 20, 22);
                Ui.Image(swatch, fills[i]).raycastTarget = false;
                Frame(Ui.Stretched("Edge", swatch, Vector2.zero, Vector2.one), 1, Ui.Hex("#5A606B"));
            }
            if (palette == current) Frame(Ui.Box(strip, -4, -4, 116, 30), 2, UiTheme.Current.Highlight);

            static void Frame(RectTransform rt, float thickness, Color color)
            {
                var frame = rt.gameObject.AddComponent<FrameGraphic>();
                frame.Thickness = thickness;
                frame.color = color;
                frame.raycastTarget = false;
            }
        }

        /// <summary>
        /// Board display (JAK-96, design note A): its row first under DUEL PRESENTATION, stepping Classic, Clear, Custom; in
        /// Custom its six switches under it (the old "Playable card tabs" row is Custom's Action tags now), with a rule down
        /// their left edge. Stepping into Custom the first time starts its switches from what was showing (MakeCustom).
        /// </summary>
        private void BoardDisplayRows(Action<string, string, string, Action?, Action?, bool> row, Action<string, string, string, Action> subRow,
            Func<float> y, Func<bool, string> onOff)
        {
            static void StepMode(int by)
            {
                var next = (BoardMode)(((int)BoardDisplay.Mode + by + 3) % 3);
                if (next == BoardMode.Custom && !BoardDisplay.CustomSaved) BoardDisplay.MakeCustom();
                else BoardDisplay.Mode = next;
            }
            var mode = BoardDisplay.Mode;
            row("Board display", BoardDisplay.Name(mode),
                "How the duel board looks. Classic keeps it as it is. Clear makes stats, labels and tags bigger where they are hard to read. "
                + "Custom lets you switch each part on or off.",
                () => StepMode(+1), () => StepMode(-1), true);
            if (mode != BoardMode.Custom || BoardView.DebugStage1Mutant == "norows") return; // (the mutant: Custom shows no switch rows)
            float top = y();
            static void Flip(Func<BoardDisplay.Switches, BoardDisplay.Switches> change) => BoardDisplay.Custom = change(BoardDisplay.Custom);
            var c = BoardDisplay.Custom;
            subRow("Card stats", c.LargeStats ? "Large" : "Small",
                "Large puts Level, ATK and DEF in one bigger plate on the bottom edge of each card on the field. It never covers a card's art or name.",
                () => Flip(s => { s.LargeStats = !s.LargeStats; return s; }));
            subRow("Label size", c.LargeLabels ? "Large" : "Standard",
                "Larger words under the piles, in the decision panel, on the waiting line, in the duel log and in the board's hints.",
                () => Flip(s => { s.LargeLabels = !s.LargeLabels; return s; }));
            subRow("Action tags", onOff(c.ActionTags),
                "A word above each card you can use right now: CAN PLAY, or TARGET when you are choosing cards.",
                () => Flip(s => { s.ActionTags = !s.ActionTags; return s; }));
            subRow("Turn header", onOff(c.TurnHeader),
                "A bar at the top right that says the turn, whose turn it is and the phase.",
                () => Flip(s => { s.TurnHeader = !s.TurnHeader; return s; }));
            subRow("Set card labels", onOff(c.SetLabels),
                "Your own face-down cards show their name and whether they are a Spell, a Trap or a monster. Off keeps the small name tag.",
                () => Flip(s => { s.SetLabels = !s.SetLabels; return s; }));
            subRow("Hit effects", FxSettings.ReducedMotion ? "Gentle (reduced motion)" : c.GentleHits ? "Gentle" : "Bold",
                "Bold: big hits shake the board and the final blow holds longest. Gentle: softer flashes, never two close together, and only the final blow shakes. Reduced motion always uses Gentle, with no flashes.",
                () => Flip(s => { s.GentleHits = !s.GentleHits; return s; }));
            // The rule: 4 wide at x 20..24, from the first switch row's top to the last one's bottom.
            var rule = Ui.Image(Ui.Box(_rows, 20, top, 4, y() - top - 10), UiTheme.Current.Pick(Ui.Hex("#6878A0"), UiTheme.Current.ControlEdge));
            rule.raycastTarget = false;
            rule.name = "BoardDisplayRule";
        }

        /// <summary>For checks: the Board display switch rows' rule (its rect in the list), or null when not drawn.</summary>
        public RectTransform? DebugBoardRule
        {
            get
            {
                foreach (Transform child in _rows)
                    if (child.GetComponent<Image>() is Image image && image.name == "BoardDisplayRule") return (RectTransform)child;
                return null;
            }
        }

        /// <summary>For checks: a row's value button (null: none, or a row without one).</summary>
        public RectTransform? DebugRowButton(string name) => DebugPadRow(name) is RectTransform rt && _rowValue.TryGetValue(rt, out var b) ? b : null;

        /// <summary>For checks: the rows' value buttons' rects in the list's own units (their x column).</summary>
        public RectTransform Rows => _rows;

        private (int w, int h) _shownSize, _lastSeen;
        private bool _shownFull;
        private float _seenAt;

        /// <summary>
        /// The size the Resolution row shows moved under an open Settings (a mode switch lands a frame later; the asked-for size
        /// stops showing after 1.5 s; a drag): redraw once it has settled (0.3 s without a change), not on every frame of a drag.
        /// </summary>
        private void Update()
        {
            if (_root == null || !_root.gameObject.activeSelf || Picker.AnyOpen) return;
            var now = WindowSize.ShownSize();
            // (The mode too: a window as big as the display changes no size, and F11 comes from outside this screen, JAK-217.)
            if (now == _shownSize && Screen.fullScreen == _shownFull) { _lastSeen = now; return; }
            if (now != _lastSeen) { _lastSeen = now; _seenAt = Time.unscaledTime; return; }
            if (Time.unscaledTime - _seenAt >= 0.3f) Refresh();
        }

        /// <summary>The Resolution row: a Picker with "Display's own" first, then this display's landscape sizes (JAK-107).</summary>
        private void OpenResolutionPicker()
        {
            var kept = SelectedControl(); // (the list takes the selection: back to the row when it shuts)
            var current = WindowSize.RememberedChoice();
            var items = new List<PickerItem> { new PickerItem { Id = "own", Title = "Display's own", Second = "the screen's own size" } };
            foreach (var (w, h) in WindowSize.DisplayOptions())
                items.Add(new PickerItem { Id = $"{w}x{h}", Title = $"{w} x {h}", Second = Ratio(w, h) });
            var spec = new PickerSpec
            {
                Id = "settings.resolution", Title = "RESOLUTION", Items = items, Noun = "sizes", PreviewPane = false,
                CurrentId = current is { } c ? $"{c.w}x{c.h}" : "own",
            };
            Picker.Open(_root, spec, id =>
            {
                var parts = id.Split('x');
                WindowSize.Choose(parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h) ? (w, h) : ((int, int)?)null);
                Refresh();
                SelectControl(kept);
            }, () => SelectControl(kept));
        }

        /// <summary>
        /// A long path with its middle cut out at folder separators ("/Users/jake/…/mods/cards/images"): the start says where,
        /// the end which folder; whole folder names only (a last folder longer than the room is kept whole).
        /// </summary>
        internal static string Shorten(string path, int max)
        {
            if (path.Length <= max) return path;
            var seps = new[] { '/', '\\' };
            int room = max - 1; // (the "…")
            int cut = path.LastIndexOfAny(seps, Math.Max(0, Math.Min(path.Length - 1, room / 3 - 1)));
            string head = cut > 0 ? path.Substring(0, cut + 1) : "";
            int from = Math.Max(head.Length, path.Length - (room - head.Length));
            int start = path.IndexOfAny(seps, from);
            if (start < 0) start = path.LastIndexOfAny(seps);
            if (start < head.Length) return path; // (nothing to cut at a separator)
            return head + "…" + path.Substring(start);
        }

        /// <summary>The ratio column: exact when it is small (8:5 reads 16:10), else the nearest common one ("≈3:2"), else "1.55:1".</summary>
        internal static string Ratio(int w, int h)
        {
            static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
            if (w <= 0 || h <= 0) return "";
            int g = Gcd(w, h);
            int rw = w / g, rh = h / g;
            if (rw == 8 && rh == 5) return "16:10";
            if (rw <= 21 && rh <= 21) return $"{rw}:{rh}";
            float r = w / (float)h;
            var common = new[] { (16, 9), (16, 10), (4, 3), (5, 4), (3, 2), (5, 3), (21, 9), (32, 9) };
            var best = common.OrderBy(c => Math.Abs(r - c.Item1 / (float)c.Item2)).First();
            float off = Math.Abs(r - best.Item1 / (float)best.Item2) / r;
            return off <= 0.04f ? $"≈{best.Item1}:{best.Item2}" : $"{r.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}:1";
        }

        /// <summary>
        /// The sound block's rows (SettingsSound draws them from child <paramref name="first"/> on) as Highlight items: a volume
        /// steps with its &lt; &gt; buttons and A is its &gt;; an On / Off row's button is its click and both steps.
        /// </summary>
        private void PadSoundRows(int first)
        {
            for (int i = first; i < _rows.childCount; i++)
            {
                var rt = (RectTransform)_rows.GetChild(i);
                var texts = rt.GetComponentsInChildren<Text>();
                var buttons = rt.GetComponentsInChildren<Button>();
                if (texts.Length == 0 || buttons.Length == 0) continue;
                _padRows.Add((texts[0].text, rt));
                var last = buttons[buttons.Length - 1];
                _rowValue[rt] = (RectTransform)last.transform;
                var firstButton = buttons[0];
                bool volume = buttons.Length >= 2;
                _rowSteps[rt] = (() => firstButton.onClick.Invoke(), () => last.onClick.Invoke(), volume);
            }
        }

        /// <summary>A vertical ramp: <paramref name="color"/> at the bottom, clear at the top.</summary>
        private static Texture2D FadeTexture(Color color)
        {
            const int h = 16;
            var tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < h; i++) tex.SetPixel(0, i, new Color(color.r, color.g, color.b, 1 - i / (float)(h - 1)));
            tex.Apply();
            return tex;
        }
    }
}

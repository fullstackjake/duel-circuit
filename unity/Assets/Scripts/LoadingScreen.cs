using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace YgoCampaign.Game
{
    /// <summary>
    /// The launch's loading screen (JAK-197): logo, a progress bar, "Loading". Its own Canvas above all others.
    /// <para>DuelController.Start (a coroutine) shows it first, moves the bar after each step of launch and finishes it when the
    /// game is built. Needs no card data and no card pictures: the logo (GameLogo, as the title draws it) and the UI's fonts
    /// only. Unscaled time throughout: checks run the game at high speed. A full-window image under everything blocks the
    /// pointer while it is up, through the fade too. Keys: the screens under it are all closed during launch; BoardView, PadFocus
    /// and ControllerSupport (the components that read keys or the pad with nothing open) hold their Updates until
    /// DuelController.Launched, and the title and PadFocus act on nothing until <see cref="DuelController.InputReady"/> (this
    /// screen gone and every key and button let go once).</para>
    /// <para>On top every frame: Unity can draw a screen-space canvas made during a frame after this one for that frame (the
    /// board's canvas, made in "board built", was drawn over it: Canvas.renderOrder 1 against this one's 0). LateUpdate sets
    /// its sortingOrder again, which makes Unity sort the canvases before it draws.</para>
    /// <para>If a step of launch throws, <see cref="Fail"/> keeps it up with one line saying the game could not start and where
    /// the log is; Esc (or the window's close button) quits.</para>
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>Above every other Canvas (the highest elsewhere is the controller's cursor at 100; a short's maximum is 32767).</summary>
        public const int SortOrder = 32000;
        /// <summary>The splash's background (ProjectSettings m_SplashScreenBackgroundColor): the cut from the splash doesn't flash.</summary>
        private static readonly Color Background = new Color(0.12156863f, 0.12156863f, 0.1254902f, 1);

        private static LoadingScreen? _current;
        private Canvas _canvas = null!;
        private CanvasGroup _group = null!;
        private RectTransform _fillRect = null!;
        private float _fill, _fadeFrom = -1, _fadeSeconds;
        private bool _finishing, _failed, _failShot;
        private Text _word = null!;
        private GameObject _track = null!;
        private readonly List<string> _steps = new List<string>();

        // ---- For -startupcheck (static: the screen is gone by the time the check reads them) ----
        /// <summary>"noload" (-startupmutant): the screen is built but not drawn until the first step of launch is done (the
        /// "on screen before the first step" row must fail; the rows after it still see a screen).</summary>
        private static readonly bool NoLoadMutant = StartupLog.HasMutant("noload");
        /// <summary>"nofill" (-startupmutant): Finish doesn't draw the full bar (the "full at Finish" row must fail).</summary>
        private static readonly bool NoFillMutant = StartupLog.HasMutant("nofill");
        /// <summary>"peek" (-startupmutant): for the one frame "board built" is drawn in, the screen is sorted under the board,
        /// Visible staying true (the pixels row must fail).</summary>
        private static readonly bool PeekMutant = StartupLog.HasMutant("peek");
        /// <summary>"peekrepeat" (-startupmutant): launch draws one more frame after "board built" at the same fill, and that
        /// frame has the screen sorted under the board (the pixels row must fail on a frame that isn't a new fill).</summary>
        internal static readonly bool PeekRepeatMutant = StartupLog.HasMutant("peekrepeat");
        /// <summary>"earlyclicks" (-startupmutant): Finish lets the pointer through at once, as before (the fade row must fail).</summary>
        private static readonly bool EarlyClicksMutant = StartupLog.HasMutant("earlyclicks");
        /// <summary>-startupcheck: each drawn frame's pixels are read (<see cref="DebugPixels"/>); never in a player's launch.</summary>
        private static readonly bool ReadPixelsOn = ArgAfter("-startupcheck") != null;
        /// <summary>Per frame drawn while it shows at full strength (every frame up to Finish's, a repeated fill too): its fill
        /// and what was wrong ("" if it was the loading screen: the corners and a strip above the logo in the background
        /// colour). The fade's frames aren't read (the title shows through by design).</summary>
        internal static readonly List<(float fill, string wrong)> DebugPixels = new List<(float, string)>();
        /// <summary>The fill the bar was drawn at (its rect) on the first frame to end after Finish; -1 before.</summary>
        internal static float DebugFillDrawnAtFinish { get; private set; } = -1;
        /// <summary>A failed launch: the line shown in place of "Loading" (null while launch hasn't failed).</summary>
        internal static string? DebugFailedLine { get; private set; }
        /// <summary>The text under the bar as it stands now ("Loading", or a failed launch's line); null with no screen up.</summary>
        internal static string? DebugShownWord => _current != null && _current._word != null ? _current._word.text : null;
        /// <summary>How many startup marks were logged when the screen was first drawn (at a frame's end); -1 if never drawn.</summary>
        internal static int DebugFirstDrawnMarks { get; private set; } = -1;
        /// <summary>How many times Set moved the bar forward; how many Sets asked for less than the bar already showed.</summary>
        internal static int DebugMoves { get; private set; }
        internal static int DebugBackward { get; private set; }
        /// <summary>Every progress Set was asked for, in order.</summary>
        internal static readonly List<float> DebugRequested = new List<float>();
        /// <summary>The bar's fill when Finish was called (-1 before); the different fills drawn at a frame's end, in order.</summary>
        internal static float DebugFillAtFinish { get; private set; } = -1;
        internal static readonly List<float> DebugDrawnFills = new List<float>();
        /// <summary>Time.realtimeSinceStartup when the screen went (faded out, or taken away by Remove); -1 while it is up.</summary>
        internal static float DebugGoneRealtime { get; private set; } = -1;
        /// <summary>The steps of the last screen, kept after it is gone.</summary>
        internal static IReadOnlyList<string> DebugSteps => _lastSteps;
        private static IReadOnlyList<string> _lastSteps = new List<string>();

        /// <summary>For checks: is it on screen.</summary>
        public static bool Visible => _current != null && _current._canvas != null && _current._canvas.enabled && _current._group.alpha > 0;
        /// <summary>The bar's fill, 0..1.</summary>
        public float Fill => _fill;
        /// <summary>The steps Set was given, in order.</summary>
        public IReadOnlyList<string> Steps => _steps;

        /// <summary>Builds it and shows it at 0. Needs no card data, fonts loaded by GameFonts are optional.</summary>
        public static LoadingScreen Show()
        {
            if (_current != null) Destroy(_current.gameObject);
            var go = new GameObject("LoadingScreen");
            var screen = go.AddComponent<LoadingScreen>();
            screen.Build();
            _current = screen;
            _lastSteps = screen._steps;
            DebugFirstDrawnMarks = -1;
            DebugMoves = DebugBackward = 0;
            DebugRequested.Clear();
            DebugDrawnFills.Clear();
            DebugPixels.Clear();
            DebugFillAtFinish = DebugGoneRealtime = DebugFillDrawnAtFinish = -1;
            DebugFailedLine = null;
            screen.StartCoroutine(screen.WatchFrames());
            return screen;
        }

        /// <summary>Progress 0..1; never moves backward. <paramref name="step"/> is for the log and the check, not shown.</summary>
        public void Set(float progress, string step)
        {
            progress = Mathf.Clamp01(progress);
            _steps.Add(step);
            DebugRequested.Add(progress);
            if (progress < _fill) { DebugBackward++; return; }
            if (progress > _fill) DebugMoves++;
            _fill = progress;
            Draw();
            if (NoLoadMutant && !_failed) _canvas.enabled = true;
        }

        /// <summary>Fills the bar, fades out over <paramref name="seconds"/> (unscaled time) and destroys itself.</summary>
        public void Finish(float seconds = 0.2f)
        {
            if (_finishing) return;
            _finishing = true;
            _fill = 1;
            if (!NoFillMutant) Draw();
            DebugFillAtFinish = _fill;
            // The pointer stays blocked through the fade: a click made while it shows mustn't land on the title under it.
            if (EarlyClicksMutant)
            {
                foreach (var g in GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
                _group.blocksRaycasts = false;
            }
            _fadeSeconds = Mathf.Max(0, seconds);
            if (_fadeSeconds > 0) return; // (the fade starts with the next frame: this one may have been long, see Update)
            DebugGoneRealtime = Time.realtimeSinceStartup;
            Destroy(gameObject);
        }

        /// <summary>
        /// A step of launch threw: the screen stays (never a blank window over a dead game), the bar goes, and
        /// <paramref name="line"/> replaces "Loading". Esc quits from here (the window's close button quits as always).
        /// </summary>
        internal void Fail(string line)
        {
            _failed = true;
            _finishing = false;
            if (_track != null) _track.SetActive(false);
            if (_word != null)
            {
                _word.text = line;
                _word.color = new Color(1, 1, 1, 0.85f);
            }
            if (_canvas != null) _canvas.enabled = true;
            if (_group != null) _group.alpha = 1;
            DebugFailedLine = line;
        }

        /// <summary>The screen leaves at once (the overlay itself failed: launch goes on without it).</summary>
        internal void Remove()
        {
            if (_canvas != null) _canvas.enabled = false;
            if (DebugGoneRealtime < 0) DebugGoneRealtime = Time.realtimeSinceStartup;
            Destroy(gameObject);
        }

        /// <summary>Esc this frame, on any enabled keyboard (a check's test keyboard too).</summary>
        private static bool EscapePressed()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in InputSystem.devices)
                if (device is Keyboard k && k.enabled && k.escapeKey.wasPressedThisFrame) return true;
            return false;
#else
            return Input.GetKeyDown(KeyCode.Escape);
#endif
        }

        private void Update()
        {
            if (_failed)
            {
                if (!EscapePressed()) return;
                Debug.Log("loading: Esc after a failed launch, quitting");
                Application.Quit(1);
                return;
            }
            if (!_finishing) return;
            // Real time, unscaled (checks run fast): Time.unscaledTime is the frame's start, and the frame Finish ran in held the
            // last steps of launch, so the fade is timed from its first frame after Finish.
            float now = Time.realtimeSinceStartup;
            if (_fadeFrom < 0) _fadeFrom = now;
            float t = (now - _fadeFrom) / _fadeSeconds;
            _group.alpha = 1 - Mathf.Clamp01(t);
            if (t < 1) return;
            DebugGoneRealtime = Time.realtimeSinceStartup; // (no longer drawn from here)
            Destroy(gameObject);
        }

        private int _peekFrame = -1, _boardFrame = -1;

        /// <summary>Sorted on top again each frame it shows (see the class notes): after this frame's steps, before it is drawn.</summary>
        private void LateUpdate()
        {
            if (_canvas == null || !_canvas.enabled) return;
            if (PeekMutant && _peekFrame < 0 && _steps.Contains("board built")) _peekFrame = Time.frameCount;
            if (PeekRepeatMutant && _boardFrame < 0 && _steps.Contains("board built")) _boardFrame = Time.frameCount;
            if (PeekRepeatMutant && _peekFrame < 0 && _boardFrame >= 0 && Time.frameCount == _boardFrame + 1) _peekFrame = Time.frameCount;
            if (_peekFrame == Time.frameCount) { _canvas.sortingOrder = -1; return; }
            _canvas.sortingOrder = SortOrder - 1;
            _canvas.sortingOrder = SortOrder;
        }

        private void OnDestroy()
        {
            if (DebugGoneRealtime < 0) DebugGoneRealtime = Time.realtimeSinceStartup;
            if (_current == this) _current = null;
        }

        /// <summary>At each frame's end while it shows: the first frame drawn (and with how many marks), and the fills drawn.</summary>
        private IEnumerator WatchFrames()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                float drawn = _fillRect != null ? _fillRect.anchorMax.x : -1; // what the bar shows, not what was asked
                // (The bar's state after Finish, whether or not the screen is drawn: "full at Finish" is its own row, apart from
                // "on screen", which -startupmutant noload breaks.)
                if (_finishing && DebugFillDrawnAtFinish < 0) DebugFillDrawnAtFinish = drawn;
                if (!Visible || _current != this) continue;
                if (DebugFirstDrawnMarks < 0) DebugFirstDrawnMarks = StartupLog.Marks.Count;
                if (ReadPixelsOn && _group.alpha >= 1 && !_failed) DebugPixels.Add((drawn, WrongPixels()));
                if (!DebugDrawnFills.Contains(drawn))
                {
                    DebugDrawnFills.Add(drawn);
                    if (ShotFolder != null) SaveShot(drawn);
                }
                if (_failed && !_failShot && ShotFolder != null) { _failShot = true; SaveShot(-1); } // (the failed launch's line, once)
            }
        }

        /// <summary>
        /// `-loadingshots &lt;folder&gt;` (absolute; for looking at it): the frame as drawn, saved at each new fill (the first frame
        /// included; a failed launch's line once, as fill -1), as "loading-&lt;n&gt;-fill&lt;fill&gt;-at&lt;ms since the engine started&gt;ms.png".
        /// </summary>
        private static readonly string? ShotFolder = ArgAfter("-loadingshots");
        private static int _shots;

        private static string? ArgAfter(string flag)
        {
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, flag);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static Texture2D? _probe;

        /// <summary>
        /// The frame as drawn (at its end, before it is shown): "" if the four corners and a strip above the logo are the
        /// background colour (each channel within 6 of #1F1F20), else what wasn't. 16x16 at each corner (2% in) and 160x8 at
        /// 8% from the top.
        /// </summary>
        private static string WrongPixels()
        {
            int w = Screen.width, h = Screen.height;
            if (w < 64 || h < 64) return $"window too small to read ({w}x{h})";
            _probe ??= new Texture2D(160, 16, TextureFormat.RGB24, false);
            var wrong = new List<string>();
            int inX = w / 50, inY = h / 50;
            void Region(string name, int x, int y, int rw, int rh)
            {
                _probe.ReadPixels(new Rect(x, y, rw, rh), 0, 0, false); // (screen space: from the bottom left)
                var px = _probe.GetPixels32();
                Color32 bg = Background;
                for (int j = 0; j < rh; j++)
                    for (int i = 0; i < rw; i++)
                    {
                        var c = px[j * _probe.width + i];
                        if (Mathf.Abs(c.r - bg.r) > 6 || Mathf.Abs(c.g - bg.g) > 6 || Mathf.Abs(c.b - bg.b) > 6)
                        {
                            wrong.Add($"{name} ({c.r}, {c.g}, {c.b})");
                            return;
                        }
                    }
            }
            Region("bottom left", inX, inY, 16, 16);
            Region("bottom right", w - inX - 16, inY, 16, 16);
            Region("top left", inX, h - inY - 16, 16, 16);
            Region("top right", w - inX - 16, h - inY - 16, 16, 16);
            Region("above the logo", w / 2 - 80, h - h * 8 / 100 - 8, 160, 8);
            return string.Join(", ", wrong);
        }

        private static void SaveShot(float fill)
        {
            try
            {
                System.IO.Directory.CreateDirectory(ShotFolder!);
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                var name = $"loading-{++_shots:00}-fill{fill:0.00}-at{Time.realtimeSinceStartup * 1000:0}ms.png";
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotFolder!, name), shot.EncodeToPNG());
                Destroy(shot);
            }
            catch (System.Exception e) { Debug.LogWarning($"loading: shot not saved: {e.Message}"); }
        }

        private void Draw()
        {
            if (_fillRect != null) _fillRect.anchorMax = new Vector2(_fill, 1);
        }

        /// <summary>A screen-space canvas scaled from a 1920x1080 layout (as Ui.Overlay; the background covers the whole window).</summary>
        private void Build()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "loading"); // this screen stays navy in every palette for now (JAK-214)
            var canvasGo = new GameObject("LoadingCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = SortOrder;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // the 1920x1080 layout stays whole at any aspect ratio
            _group = canvasGo.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = true;

            // The ground: the whole window, and it takes every click.
            var ground = Ui.Image(Ui.Stretched("Ground", canvasGo.transform, Vector2.zero, Vector2.one), Background);
            ground.raycastTarget = true;
            var root = Ui.Stretched("Loading", canvasGo.transform, Vector2.zero, Vector2.one);

            // The logo, a little above the middle: 640 of the layout's 1920 (a third of the width; never past 40%).
            const float logoWidth = 640, logoY = 70;
            float logoHeight;
            if (GameLogo.Texture is Texture2D logo && logo.height > 0)
            {
                logoHeight = logoWidth * logo.height / logo.width;
                var art = Ui.Placed("Logo", root, new Vector2(0, logoY), new Vector2(logoWidth, logoHeight)).gameObject.AddComponent<RawImage>();
                art.texture = logo;
                art.raycastTarget = false;
            }
            else
            {
                logoHeight = 120;
                var title = Ui.Text(Ui.Placed("Title", root, new Vector2(0, logoY), new Vector2(1200, logoHeight)), GameInfo.Title, TextRole.Display, Color.white);
                title.horizontalOverflow = HorizontalWrapMode.Overflow;
            }

            // The bar: 320 x 6 under the logo, the track at 15% white, the fill in the UI's gold.
            float barY = logoY - logoHeight / 2 - 36;
            var track = Ui.Placed("Track", root, new Vector2(0, barY), new Vector2(320, 6));
            _track = track.gameObject;
            Ui.Image(track, new Color(1, 1, 1, 0.15f)).raycastTarget = false;
            _fillRect = Ui.Rect("Fill", track);
            _fillRect.anchorMin = Vector2.zero;
            _fillRect.anchorMax = new Vector2(0, 1);
            _fillRect.offsetMin = _fillRect.offsetMax = Vector2.zero;
            Ui.Image(_fillRect, UiTheme.Current.Gold).raycastTarget = false;

            // "Loading" under the bar, in the UI font at Body (18 at 1080: over the text rule's floor of 14), 60% white.
            // (A failed launch's line takes its place: two lines at most, so the box is wide and tall enough for a log path.)
            _word = Ui.Text(Ui.Placed("Word", root, new Vector2(0, barY - 54), new Vector2(1600, 60)), "Loading", TextRole.Body, new Color(1, 1, 1, 0.6f));
            _word.alignment = TextAnchor.UpperCenter;

            if (NoLoadMutant) _canvas.enabled = false; // (the check's mutant: drawn only from the first Set)
        }
    }
}

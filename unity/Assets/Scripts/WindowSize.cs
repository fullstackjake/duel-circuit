using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The game's window. ProjectSetup makes it resizable; every canvas scales with Expand (and Letterbox centres tall ones).
    /// <list type="bullet">
    /// <item>The smallest window is <see cref="MinPointsW"/> x <see cref="MinPointsH"/> screen points (the same look on Retina
    /// and 1x displays): set on the window itself (AppKit's contentMinSize, through the Objective-C runtime), so a drag
    /// can't go smaller; within a display too small for it, the display's visible size.</item>
    /// <item>A size the player made (a drag, a pick in Settings) is remembered here, in points, between launches; going windowed
    /// from full screen (Settings, "Window") opens at that size, or at 80% of the display's visible height in 16:9. A size this
    /// class asked for itself (the launch guard, Toggle) is never remembered as the player's.</item>
    /// <item>Going full screen uses the display's own resolution, so a tall window's backbuffer isn't stretched.</item>
    /// <item>JAK-107: the launch sequence (<see cref="LaunchStep"/>) waits for a still screen, then turns a taller-than-wide full
    /// screen, or a window nobody sized, landscape (<see cref="PlanLaunch"/>), checks it 1.5 s later and retries once; a
    /// remembered Resolution (Settings, "Resolution") and the command line win; on a Mac a full screen stays the display's own
    /// size. A window the player sized is left alone (brought inside a smaller display).</item>
    /// <item>JAK-217: F11, and Option+Return on a Mac, do what Settings' Window row does (<see cref="ReadKeys"/>).</item>
    /// </list>
    /// Check runs skip the minimum, the launch sequence and the size kept (they size the window on purpose), except -launchcheck,
    /// which takes the real path with its own keys.
    /// </summary>
    public sealed class WindowSize : MonoBehaviour
    {
        /// <summary>-launchcheck: a check run that takes the real launch path (the guard, its timer, the size kept), with its own keys.</summary>
        public static bool LaunchCheck => Array.IndexOf(Environment.GetCommandLineArgs(), "-launchcheck") >= 0;
        /// <summary>The prefix of every key this class keeps ("launchCheck." on a launch check, so the real ones are never touched).</summary>
        public static string KeyPrefix => LaunchCheck ? "launchCheck." : "";
        /// <summary>A launch that takes the real path: not a check run, or a launch check.</summary>
        private static bool RealLaunch => !DuelController.IsCheckRun || LaunchCheck;
        public static string WidthKey => KeyPrefix + "windowPointsW";
        public static string HeightKey => KeyPrefix + "windowPointsH";
        /// <summary>Every "window:" line this launch logged (for the launch check).</summary>
        public static readonly List<string> Lines = new List<string>();
        private static void Log(string line) { Lines.Add(line); Debug.Log(line); }
        /// <summary>The launch sequence is over (decided, checked, retried at most once): what the launch check waits for.</summary>
        public static bool LaunchSettled => _step == Step.Done;
        /// <summary>The smallest window, in screen points (smaller reads badly: the layout is 1920x1080 scaled).</summary>
        public const int MinPointsW = 1152, MinPointsH = 648;

        private static int _lastW, _lastH;
        private static float _changedAt = -1;
        private static bool _baseline;
        private bool _wasFull, _minSet;
        private static WindowSize? _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("WindowSize");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<WindowSize>();
        }

        // ---- Diagnostics: -windowtrace logs each change of the screen in the first 8 s, with the window AppKit has ---------------
        private static readonly bool Trace = Array.IndexOf(Environment.GetCommandLineArgs(), "-windowtrace") >= 0;
        private string _traceLast = "";
        private int _traceFrame;
        private void TraceFrame(string where)
        {
            if (!Trace || Time.realtimeSinceStartup - _startReal > 8f) return;
            _traceFrame++;
            string now = $"{Screen.width}x{Screen.height} {Screen.fullScreenMode} | {Mac.Describe()} | unity {WindowPlace()}";
            if (now == _traceLast && _traceFrame > 6) return;
            _traceLast = now;
            Debug.Log($"window trace: {where} frame {Time.frameCount}, {Time.realtimeSinceStartup - _startReal:0.000} s after Start: {now}");
        }

        // ---- The launch sequence (JAK-107 round 2) -----------------------------------------------------------------------------
        // Nothing is decided in Start. Measured on a Mac (Unity 6000.3): a SetResolution from Start does land, on the next
        // frame; what failed was the check of it, timed with Time.unscaledTime, which already reads about 2 s on the first
        // Update (the load counts), so the "2 s" second look ran one frame after the ask. Here every wait is real time
        // (realtimeSinceStartup from Start) and frames: the guard waits for the screen to stop changing (Unity may still apply
        // a stored size in the first frames on another platform) and, in a window, for a px-per-point reading; then it decides
        // once, checks 1.5 s later, retries at most once and always logs how the retry went.

        private enum Step { Waiting, Verify, Retry, Look, Done }
        private static Step _step = Step.Waiting;
        private static float _stepAt;
        private static int _stepFrame;
        private float _startReal = -1;
        private (int w, int h, FullScreenMode mode) _seen;
        private float _seenSince;
        private int _seenFrames;
        /// <summary>The screen must keep one size and mode this long (frames and seconds) before the guard decides.</summary>
        private const int SettleFrames = 10;
        private const float SettleSeconds = 0.3f, CheckAfter = 1.5f, GiveUpAfter = 5f;

        private void Start()
        {
            _startReal = Time.realtimeSinceStartup;
            TraceFrame("Start");
            _wasFull = Screen.fullScreen;
            // Once, for the record: what this Mac reports (Screen is in pixels with Retina support; AppKit in points).
            var content = Mac.ContentPoints();
            var visible = Mac.VisiblePoints();
            Log($"window: Screen {Screen.width}x{Screen.height} px {Screen.fullScreenMode}, currentResolution {Screen.currentResolution.width}x{Screen.currentResolution.height}, "
                + $"backing scale {Mac.BackingScale():0.##}, content {(content is { } c ? $"{c.x:0}x{c.y:0}" : "?")} pt, display visible {(visible is { } v ? $"{v.x:0}x{v.y:0}" : "?")} pt, "
                + $"{(TryPixelsPerPoint(out var ppp) ? $"{ppp:0.##}" : "?")} px per pt");
            _seen = (Screen.width, Screen.height, Screen.fullScreenMode);
            _seenSince = _startReal;
            if (!RealLaunch) _step = Step.Done; // (a check run sizes its window itself; -launchcheck takes the real path)
        }

        /// <summary>One frame of the launch sequence: wait for a still screen, decide, check, retry once, look once more.</summary>
        private void LaunchStep()
        {
            float now = Time.realtimeSinceStartup;
            switch (_step)
            {
                case Step.Waiting:
                {
                    var shown = (Screen.width, Screen.height, Screen.fullScreenMode);
                    if (shown != _seen) { _seen = shown; _seenSince = now; _seenFrames = 0; }
                    else _seenFrames++;
                    bool late = now - _startReal >= GiveUpAfter;
                    if (!late && (_seenFrames < SettleFrames || now - _seenSince < SettleSeconds)) return;
                    if (!Screen.fullScreen && !TryPixelsPerPoint(out _) && !late) return; // (never size a window on a guessed px per point)
                    Decide("launch guard", quiet: false);
                    return;
                }
                case Step.Look:
                    if (now - _stepAt < CheckAfter || Time.frameCount - _stepFrame < 5) return;
                    // The display may report late (a compositor): one more look, acting only if it's still wrong.
                    _step = Step.Done;
                    Decide("launch guard (second look)", quiet: true);
                    return;
                case Step.Verify:
                case Step.Retry:
                    if (now - _stepAt < CheckAfter || Time.frameCount - _stepFrame < 5) return;
                    CheckSwitch();
                    return;
            }
        }

        /// <summary>The guard's decision at launch (or the second look): a switch asked for is checked later, none: one more look (once).</summary>
        private static void Decide(string when, bool quiet)
        {
            bool second = _step == Step.Done;
            if (!Screen.fullScreen && !TryPixelsPerPoint(out _))
            {
                Log($"window: {when}: px per point still unknown after {GiveUpAfter:0} s ({Mac.Describe()}); the window is left as it is");
                _step = Step.Done;
                return;
            }
            bool asked = ApplyLaunchGuard(when, quiet); // (a switch asked for: the step is Verify)
            if (asked) return;
            _stepAt = Time.realtimeSinceStartup;
            _stepFrame = Time.frameCount;
            _step = second ? Step.Done : Step.Look;
        }

        // ---- JAK-107: the landscape guard and the Resolution setting ---------------------------------------------------------

        private static string ResolutionKey => KeyPrefix + "resolution";
        /// <summary>For checks: the PlayerPrefs key the setting is kept under (so a check never touches the real one).</summary>
        public static string? DebugPrefKey;
        /// <summary>For checks: the launch guard treats the (windowed) window as a full screen and applies its answer as a window.</summary>
        public static bool DebugTreatAsFull;
        /// <summary>For checks: whether a window size of the player's is kept (null: read our prefs).</summary>
        public static bool? DebugWindowKept;
        /// <summary>For checks: pixels per point to pretend (a Retina display), 0: the real one.</summary>
        public static float DebugPixelsPerPoint;
        /// <summary>For checks: keep the window's minimum in points (a check run skips it: its windows are small on purpose).</summary>
        public static bool DebugEnforceMin;
        /// <summary>For checks: the next n size changes are dropped (a switch that does not hold).</summary>
        public static int DebugIgnoreSets;
        /// <summary>For checks: the full-screen keys are read in this check run (they are not otherwise: a check sizes its own window).</summary>
        public static bool DebugReadKeys;
        /// <summary>For checks: whether this counts as a Mac, and whether the window counts as full screen for Toggle (null: the truth).</summary>
        public static bool? DebugMac, DebugFull;
        /// <summary>For checks: what macOS says of Option (a check run never asks: the person at the Mac may be holding it).</summary>
        public static bool? DebugOption;
        /// <summary>For checks: the last size and mode asked for (also when the change was dropped), and how many were asked for.</summary>
        public static (int w, int h, FullScreenMode mode) LastAsked;
        public static int Asks;
        /// <summary>For checks: `-resmutant &lt;name&gt;` on a check run, one behaviour broken on purpose: `altenter`, `altstuck`, `f11dead`, `mactwice`, `scrolltop`, `rowlost`, `bindpress`, `keypadbreak`, `keypadsubmit` ("" without one).</summary>
        public static readonly string DebugMutant = ReadMutant();
        private static string ReadMutant()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-resmutant");
            return at >= 0 && at + 1 < args.Length && DuelController.IsCheckRun ? args[at + 1] : "";
        }
        /// <summary>For checks: the last line the launch guard logged, and how many times the second look retried.</summary>
        public static string LastGuardLine = "";
        public static int Retries;
        private static string PrefKey => DebugPrefKey ?? ResolutionKey;
        private static (int w, int h)? _pending;
        private static (int w, int h) _pendingFrom;
        private static float _pendingAt;
        private static (int w, int h, FullScreenMode mode)? _asked;
        /// <summary>The last size this class asked for on its own (the guard, its retry, Toggle): a size that is never the player's.</summary>
        private static (int w, int h)? _ours;

        /// <summary>For checks: a fresh launch (no switch asked for, no check of it taken, no retry used).</summary>
        public static void DebugResetGuard() { _asked = null; _step = Step.Waiting; Retries = 0; DebugIgnoreSets = 0; _pending = null; }
        /// <summary>For checks: forget a size asked for (a check that sizes the window itself).</summary>
        public static void DebugClearPending() => _pending = null;

        /// <summary>What the launch guard decides: the size and mode to switch to, or to keep as they are, and why (for the log).</summary>
        public readonly struct LaunchPlan
        {
            public readonly bool Change;
            public readonly int W, H;
            public readonly FullScreenMode Mode;
            public readonly string Why;
            public LaunchPlan(bool change, int w, int h, FullScreenMode mode, string why) { Change = change; W = w; H = h; Mode = mode; Why = why; }
        }

        /// <summary>A landscape size fits a display (given in either orientation) when it fits its long side by its long side; 0: unknown, fits.</summary>
        public static bool Fits(int w, int h, int displayW, int displayH)
        {
            if (displayW <= 0 || displayH <= 0) return true;
            return w <= Math.Max(displayW, displayH) && h <= Math.Min(displayW, displayH);
        }

        /// <summary>
        /// The mode a full screen asks for (pure). A borderless full screen (FullScreenWindow) is a window the size of the
        /// desktop: on Windows (Proton) with a portrait desktop it only changes the backbuffer and draws a landscape picture
        /// inside a portrait window, so there a real mode change (ExclusiveFullScreen, which Wine and gamescope emulate) is asked for.
        /// </summary>
        public static FullScreenMode FullMode(bool mac, int desktopW, int desktopH) =>
            !mac && desktopW > 0 && desktopH > desktopW ? FullScreenMode.ExclusiveFullScreen : FullScreenMode.FullScreenWindow;

        /// <summary>The "-screen-width N -screen-height N" launch options (both needed, both positive), else null.</summary>
        public static (int w, int h)? ParseCommandLine(string[] args)
        {
            int Value(string name)
            {
                int at = Array.IndexOf(args, name);
                return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out var v) && v > 0 ? v : 0;
            }
            int w = Value("-screen-width"), h = Value("-screen-height");
            return w > 0 && h > 0 ? (w, h) : null;
        }

        /// <summary>A kept Resolution: "WxH", landscape, both positive; anything else (empty, "abc", "1280x", "720x1280"...) is no setting.</summary>
        public static (int w, int h)? ParseChoice(string? text)
        {
            var parts = (text ?? "").Split('x');
            return parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h) && w > 0 && h > 0 && w >= h ? (w, h) : null;
        }

        /// <summary>
        /// The launch guard's decision (pure). On a Mac a full screen is left at the display's own size: Unity there keeps the
        /// size a full screen was entered at and ignores a later SetResolution (owner decision, JAK-107 round 2). A window the player sized (<paramref name="windowKept"/>) is left alone, tall or
        /// not. Otherwise (a full screen, or a window nobody ever sized): the size asked for on the command line wins (a
        /// taller-than-wide one only when the options themselves ask for it), else a remembered Resolution (landscape, fitting
        /// the display), else a picture taller than wide, or a desktop taller than wide, becomes the same two numbers swapped.
        /// Nothing stored is trusted: only what the screen and the desktop report now. In a full screen the mode follows
        /// <see cref="FullMode"/>; on a portrait desktop outside a Mac a switch is asked for until the exclusive mode is in use.
        /// </summary>
        public static LaunchPlan PlanLaunch(int w, int h, bool fullScreen, (int w, int h)? remembered, int displayW, int displayH, bool windowKept = true,
            int desktopW = 0, int desktopH = 0, bool mac = false, FullScreenMode mode = FullScreenMode.FullScreenWindow, (int w, int h)? commandLine = null)
        {
            if (!fullScreen && windowKept) return new LaunchPlan(false, w, h, FullScreenMode.Windowed, "windowed and sized by the player, left alone");
            if (fullScreen && mac)
                return new LaunchPlan(false, w, h, FullScreenMode.FullScreenWindow, "full screen on a Mac is the display's own size"
                    + (commandLine != null || remembered != null ? " (a size asked for applies in a window)" : ""));
            string what = fullScreen ? "full screen" : "a window nobody sized";
            var want = fullScreen ? FullMode(mac, desktopW, desktopH) : FullScreenMode.Windowed;
            (int w, int h) size = (w, h);
            string why;
            if (commandLine is { } c)
            {
                size = c; why = "the command line's size wins";
                if (c.h > c.w) why += " (it asks for a tall one)";
            }
            else if (remembered is { } r && r.w >= r.h && Fits(r.w, r.h, displayW, displayH)) { size = r; why = "the remembered Resolution wins"; }
            else if (h > w) { size = (h, w); why = $"{what} came up taller than wide, so landscape"; }
            else why = "already landscape";
            bool sizeChange = size != (w, h);
            bool modeChange = fullScreen && want == FullScreenMode.ExclusiveFullScreen && mode != FullScreenMode.ExclusiveFullScreen;
            if (!sizeChange && modeChange) why = $"the desktop is {desktopW}x{desktopH} (taller than wide): a borderless full screen only draws inside it, so the exclusive mode";
            return new LaunchPlan(sizeChange || modeChange, size.w, size.h, want, why);
        }

        /// <summary>
        /// The size and mode a full screen takes when asked for by hand (Toggle, Choose), pure: the size picked (or, null, the
        /// display's own) turned landscape; on a Mac always the display's own, as it is.
        /// </summary>
        public static (int w, int h, FullScreenMode mode) FullScreenPlan((int w, int h)? size, int nativeW, int nativeH, bool mac, int desktopW, int desktopH, int currentW = 0, int currentH = 0)
        {
            var mode = FullMode(mac, desktopW, desktopH);
            if (mac) return nativeW > 0 && nativeH > 0 ? (nativeW, nativeH, mode) : (currentW, currentH, mode);
            if (size is { } s && s.w >= s.h && Fits(s.w, s.h, nativeW, nativeH)) return (s.w, s.h, mode);
            if (nativeW > 0 && nativeH > 0) return (Math.Max(nativeW, nativeH), Math.Min(nativeW, nativeH), mode);
            return (Math.Max(currentW, currentH), Math.Min(currentW, currentH), mode);
        }

        /// <summary>
        /// A window's size brought inside the display's visible area (pure): never under the minimum (in points, a display
        /// smaller than that: its own size) and never over the visible area. <paramref name="enforceMin"/> false: only the display.
        /// </summary>
        public static (int w, int h) FitWindow(int w, int h, int visibleW, int visibleH, float pixelsPerPoint, bool enforceMin = true)
        {
            if (enforceMin)
            {
                int minW = Mathf.RoundToInt(MinPointsW * pixelsPerPoint), minH = Mathf.RoundToInt(MinPointsH * pixelsPerPoint);
                if (visibleW > 0) minW = Math.Min(minW, visibleW);
                if (visibleH > 0) minH = Math.Min(minH, visibleH);
                w = Math.Max(w, minW);
                h = Math.Max(h, minH);
            }
            if (visibleW > 0) w = Math.Min(w, visibleW);
            if (visibleH > 0) h = Math.Min(h, visibleH);
            return (w, h);
        }

        /// <summary>
        /// The sizes the Resolution row offers (pure): the display's modes made landscape (a portrait mode, as the Deck's panel
        /// reports, is turned), deduplicated by width x height, largest first, with 1280x800 and 1280x720 added when they fit.
        /// </summary>
        public static List<(int w, int h)> Options(IEnumerable<(int w, int h)> modes, int displayW, int displayH)
        {
            var all = modes.Concat(new[] { (w: 1280, h: 800), (w: 1280, h: 720) })
                .Select(m => m.w >= m.h ? (w: m.w, h: m.h) : (w: m.h, h: m.w))
                .Where(m => m.w >= 1024 && m.h >= 576 && Fits(m.w, m.h, displayW, displayH))
                .Distinct().ToList();
            all.Sort((a, b) => a.w != b.w ? b.w.CompareTo(a.w) : b.h.CompareTo(a.h));
            return all;
        }

        /// <summary>A size brought inside a box, keeping its shape (unchanged when it already fits; box 0: unknown).</summary>
        public static (int w, int h) Fit(int w, int h, int maxW, int maxH)
        {
            if (maxW <= 0 || maxH <= 0 || (w <= maxW && h <= maxH)) return (w, h);
            float k = Math.Min(maxW / (float)w, maxH / (float)h);
            return (Math.Max(1, Mathf.FloorToInt(w * k)), Math.Max(1, Mathf.FloorToInt(h * k)));
        }

        /// <summary>The remembered Resolution (null: "Display's own", none kept, or a value that makes no sense).</summary>
        public static (int w, int h)? RememberedChoice() => ParseChoice(PlayerPrefs.GetString(PrefKey, ""));

        internal static bool IsMac => DebugMac ?? (Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor);

        /// <summary>The desktop's size as the system reports it (the truth about its shape); 0x0 when it can't say.</summary>
        private static (int w, int h) DesktopPixels()
        {
            try { return (Display.main.systemWidth, Display.main.systemHeight); }
            catch (Exception) { return (0, 0); }
        }

        private static (int w, int h) NativePixels()
        {
            var r = Screen.currentResolution;
            return (r.width, r.height);
        }

        /// <summary>The display's visible area in Screen pixels (what a window can fill).</summary>
        private static (int w, int h) VisiblePixels()
        {
            var d = DisplayPoints();
            float ppp = PixelsPerPoint();
            return (Mathf.RoundToInt(d.x * ppp), Mathf.RoundToInt(d.y * ppp));
        }

        private static (int w, int h) FitToDisplay(int w, int h)
        {
            var (vw, vh) = VisiblePixels();
            return FitWindow(w, h, vw, vh, PixelsPerPoint(), RealLaunch || DebugEnforceMin);
        }

        /// <summary>The settings' sizes: this display's landscape modes (see <see cref="Options"/>).</summary>
        public static List<(int w, int h)> DisplayOptions()
        {
            var (nw, nh) = NativePixels();
            return Options(Screen.resolutions.Select(r => (r.width, r.height)), nw, nh);
        }

        /// <summary>The size to show: what was just asked for while the window catches up (1.5 s at most), else the Screen's.</summary>
        public static (int w, int h) ShownSize()
        {
            // (Only while the window is still the size it was when asked: any other change of it is the truth.)
            if (_pending is { } p && Time.realtimeSinceStartup - _pendingAt < 1.5f && Screen.width == _pendingFrom.w && Screen.height == _pendingFrom.h
                && (Screen.width != p.w || Screen.height != p.h)) return p;
            return (Screen.width, Screen.height);
        }

        /// <summary>Asks for a size. <paramref name="ours"/>: asked by this class on its own (the guard, Toggle), so never kept as the player's.</summary>
        private static void SetSize(int w, int h, FullScreenMode mode, bool ours = true)
        {
            _pending = (w, h);
            _pendingAt = Time.realtimeSinceStartup;
            _pendingFrom = (Screen.width, Screen.height);
            _ours = ours ? (w, h) : ((int, int)?)null;
            LastAsked = (w, h, mode);
            Asks++;
            if (DebugIgnoreSets > 0) { DebugIgnoreSets--; return; }
            Screen.SetResolution(w, h, mode);
        }

        /// <summary>
        /// Whether a window size of the player's is kept: both numbers at least the minimum and, when the display is known, fitting
        /// it. Anything else (a size kept in the wrong unit, a guard's resize kept by an older build, a smaller display) is no size.
        /// </summary>
        public static bool IsKept(float w, float h, float displayW, float displayH) =>
            w >= MinPointsW - 1 && h >= MinPointsH - 1 && (displayW <= 1 || w <= displayW + 1) && (displayH <= 1 || h <= displayH + 1);

        private static bool KeptNow()
        {
            if (DebugWindowKept is { } k) return k;
            var d = DisplayPoints();
            return IsKept(PlayerPrefs.GetFloat(WidthKey, 0), PlayerPrefs.GetFloat(HeightKey, 0), d.x, d.y);
        }

        /// <summary>The thin caller: reads the screen and the desktop, asks <see cref="PlanLaunch"/>, applies it, logs one "window:" line.</summary>
        public static bool ApplyLaunchGuard(string when, bool quiet)
        {
            bool real = Screen.fullScreen, full = real || DebugTreatAsFull;
            var (nw, nh) = NativePixels();
            var (dw, dh) = DesktopPixels();
            var remembered = RememberedChoice();
            var cmd = ParseCommandLine(Environment.GetCommandLineArgs());
            bool kept = KeptNow();
            bool mac = IsMac;
            // (A window treated as a full screen by a check is still a window: the Mac's full-screen rule is not for it.)
            var plan = PlanLaunch(Screen.width, Screen.height, full, remembered, nw, nh, kept, dw, dh, mac && real, Screen.fullScreenMode, cmd);
            int tw = plan.W, th = plan.H;
            var mode = real ? plan.Mode : FullScreenMode.Windowed;
            bool change = plan.Change;
            string why = plan.Why;
            if (mode == FullScreenMode.Windowed && (plan.Change || !kept))
            {
                // A window the guard sizes, or one nobody sized: inside the visible display and over the minimum in points.
                (tw, th) = FitToDisplay(tw, th);
                change = (tw, th) != (Screen.width, Screen.height);
            }
            else if (!real && kept && Mac.ContentPoints() is { } c && DisplayPoints() is var d && (c.x > d.x + 1 || c.y > d.y + 1))
            {
                // A window the player sized, kept from a bigger display: brought down to the kept size (which fits this one).
                (tw, th) = Remembered();
                change = (tw, th) != (Screen.width, Screen.height);
                why = $"windowed and sized by the player, but larger than this display ({c.x:0}x{c.y:0} pt), so its kept size";
            }
            if (change || !quiet)
            {
                var all = Screen.resolutions;
                int landscape = all.Count(m => m.width >= m.height);
                LastGuardLine = $"window: {when}: saw {Screen.width}x{Screen.height} {Screen.fullScreenMode}{(DebugTreatAsFull && !real ? " (treated as full screen)" : "")}, "
                    + $"desktop {dw}x{dh} ({(mac ? "Mac" : "not a Mac")}), currentResolution {nw}x{nh}, {(TryPixelsPerPoint(out var ppp) ? $"{ppp:0.##}" : "?")} px per pt, "
                    + $"resolutions [{string.Join(" ", all.Take(4).Select(m => $"{m.width}x{m.height}"))}{(all.Length > 4 ? " ..." : "")}] ({all.Length} modes, {landscape} landscape), "
                    + $"window size kept {kept}, remembered Resolution {(remembered is { } r ? $"{r.w}x{r.h}" : "none")}, command line {(cmd is { } cl ? $"{cl.w}x{cl.h}" : "none")}; {why}"
                    + (change ? $": now {tw}x{th} {mode}" : ": unchanged");
                Log(LastGuardLine);
            }
            if (change)
            {
                _asked = (tw, th, mode);
                _step = Step.Verify;
                _stepAt = Time.realtimeSinceStartup;
                _stepFrame = Time.frameCount;
                SetSize(tw, th, mode);
            }
            return change;
        }

        private static bool Landed((int w, int h, FullScreenMode mode) a)
        {
            var (dw, dh) = DesktopPixels();
            return Screen.width == a.w && Screen.height == a.h && Screen.fullScreenMode == a.mode
                && !(a.mode != FullScreenMode.Windowed && FullMode(IsMac, dw, dh) == FullScreenMode.ExclusiveFullScreen && a.mode != FullScreenMode.ExclusiveFullScreen);
        }

        /// <summary>
        /// The check of a switch the guard asked for (1.5 s and 5 frames later, or by hand in a check): held, or one line and one
        /// retry (the exclusive mode outside a Mac); the retry's own check always logs "the retry held" or "the retry did not hold".
        /// Never more than that one retry: after it, nothing.
        /// </summary>
        public static void CheckSwitch()
        {
            if (_step != Step.Verify && _step != Step.Retry) return;
            if (_asked is not { } a) { _step = Step.Done; return; }
            var (dw, dh) = DesktopPixels();
            string now = $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}, desktop {dw}x{dh}";
            bool landed = Landed(a);
            if (_step == Step.Retry)
            {
                _step = Step.Done;
                LastGuardLine = landed ? $"window: the retry held ({now})" : $"window: the retry did not hold (asked {a.w}x{a.h} {a.mode}; now {now}); left as it is";
                Log(LastGuardLine);
                if (landed) Place(a);
                return;
            }
            if (landed) { _step = Step.Done; LastGuardLine = $"window: the switch held ({now})"; Log(LastGuardLine); Place(a); return; }
            var retry = a.mode != FullScreenMode.Windowed && !IsMac ? FullScreenMode.ExclusiveFullScreen : a.mode;
            LastGuardLine = $"window: the switch did not hold (asked {a.w}x{a.h} {a.mode}; now {now}); trying once more as {retry}";
            Log(LastGuardLine);
            Retries++;
            _asked = (a.w, a.h, retry);
            _step = Step.Retry;
            _stepAt = Time.realtimeSinceStartup;
            _stepFrame = Time.frameCount;
            SetSize(a.w, a.h, retry);
        }

        /// <summary>
        /// A window the guard resized is centred in its display's work area (Unity keeps a resized window's centre, so a tall
        /// window made wide can hang off the left edge). Once, after the switch held; never a window the player sized or placed.
        /// </summary>
        private static void Place((int w, int h, FullScreenMode mode) a)
        {
            if (a.mode != FullScreenMode.Windowed || DuelController.IsCheckRun && !LaunchCheck) return;
            try
            {
                var d = Screen.mainWindowDisplayInfo;
                var work = d.workArea.width > 0 ? d.workArea : new RectInt(0, 0, d.width, d.height);
                var at = new Vector2Int(work.x + Math.Max(0, (work.width - a.w) / 2), work.y + Math.Max(0, (work.height - a.h) / 2));
                Screen.MoveMainWindowTo(d, at);
                Log($"window: placed at {at.x},{at.y} in the work area {work.x},{work.y} {work.width}x{work.height} of {d.width}x{d.height}");
            }
            catch (Exception e) { Log($"window: could not place the window ({e.GetType().Name})"); }
        }

        /// <summary>
        /// The Resolution row's pick: <paramref name="size"/> null is "Display's own". Kept, then applied to the current mode
        /// (a full screen on a Mac stays the display's own: the pick applies in a window). A pick is the player's size.
        /// </summary>
        public static void Choose((int w, int h)? size)
        {
            PlayerPrefs.SetString(PrefKey, size is { } s ? $"{s.w}x{s.h}" : "");
            PlayerPrefs.Save();
            if (Screen.fullScreen)
            {
                if (IsMac) return;
                var t = FullScreenTarget(size);
                SetSize(t.w, t.h, t.mode, ours: false);
                return;
            }
            var (w, h) = size ?? Remembered();
            (w, h) = FitToDisplay(w, h);
            SetSize(w, h, FullScreenMode.Windowed, ours: false);
            if (RealLaunch && TryPixelsPerPoint(out var ppp) && IsKept(w / ppp, h / ppp, 0, 0))
            {
                // (Kept now, even when the window already has that size and nothing settles to notice.)
                PlayerPrefs.SetFloat(WidthKey, Mathf.Round(w / ppp));
                PlayerPrefs.SetFloat(HeightKey, Mathf.Round(h / ppp));
                PlayerPrefs.Save();
            }
        }

        /// <summary>A Mac in full screen: the Resolution row can only show the display's own size (see <see cref="PlanLaunch"/>).</summary>
        public static bool FullScreenIsDisplaysOwn => IsMac && Screen.fullScreen;

        /// <summary>The size and mode a full screen opens at (see <see cref="FullScreenPlan"/>); <paramref name="size"/> null: the remembered Resolution.</summary>
        private static (int w, int h, FullScreenMode mode) FullScreenTarget((int w, int h)? size = null)
        {
            var (nw, nh) = NativePixels();
            var (dw, dh) = DesktopPixels();
            return FullScreenPlan(size ?? RememberedChoice(), nw, nh, IsMac, dw, dh, Screen.width, Screen.height);
        }

        /// <summary>
        /// Screen pixels per window point: measured from the game's window (Screen size over its content size), else its backing
        /// scale; outside the macOS player always 1. False (and 1) on a Mac while the window can't be read yet.
        /// </summary>
        public static bool TryPixelsPerPoint(out float ppp)
        {
            ppp = 1;
            if (DebugPixelsPerPoint > 0) { ppp = DebugPixelsPerPoint; return true; }
            if (!Mac.Available) return true;
            if (!Screen.fullScreen && Mac.ContentPoints() is { } c && c.x > 1) { ppp = Screen.width / c.x; return true; }
            var scale = Mac.BackingScale();
            if (scale > 0) { ppp = (float)scale; return true; }
            return false;
        }

        /// <summary>Screen pixels per window point (see <see cref="TryPixelsPerPoint"/>; 1 while unknown).</summary>
        public static float PixelsPerPoint() => TryPixelsPerPoint(out var ppp) ? ppp : 1f;

        /// <summary>The display's visible size in points (the menu bar and Dock left out), else its resolution in points.</summary>
        private static Vector2 DisplayPoints()
        {
            if (Mac.VisiblePoints() is { } v && v.x > 1) return v;
            var r = Screen.currentResolution;
            float ppp = PixelsPerPoint();
            return new Vector2(r.width > 0 ? r.width / ppp : 1920, r.height > 0 ? r.height / ppp : 1080);
        }

        /// <summary>The Settings row's words for the keys: F11, and Alt+Enter where it switches (Unity's own on Windows, ours on a Mac).</summary>
        public static string KeysLine => IsMac ? "Keys: Option+Return or F11."
            : Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ? "Keys: F11 or Alt+Enter." : "Key: F11.";

        /// <summary>
        /// The full-screen keys (JAK-217), on every screen: F11, and Option+Return on a Mac. Elsewhere Alt+Enter is Unity's own
        /// switch: a second one here would undo it.
        /// </summary>
        private static void ReadKeys()
        {
            bool f11 = EnterKey.F11Down() && DebugMutant != "f11dead";
            bool altEnter = EnterKey.AltEnterDown() && (IsMac || DebugMutant == "mactwice");
            if (!f11 && !altEnter || DuelController.IsCheckRun && !DebugReadKeys) return;
            // The player chose during the launch sequence: its pending check would take the switch back.
            if (_step != Step.Done) { _step = Step.Done; Log("window: switched by key during the launch sequence, which ends here"); }
            Toggle();
        }

        /// <summary>Back from another window (or a mode switch's own blink): <see cref="EnterKey.FocusBack"/>.</summary>
        private void OnApplicationFocus(bool focus)
        {
            if (focus) EnterKey.FocusBack();
        }

        /// <summary>Whether Option is down right now, asked of macOS (null off the Mac, or when it can't say).</summary>
        internal static bool? OptionReallyDown() => !IsMac ? null : DuelController.IsCheckRun ? DebugOption : Mac.OptionDown();

        /// <summary>For checks: a key's own macOS event (down and up) put in the app's queue, as the system does; false when it can't be.</summary>
        internal static bool DebugPostKey(string chars, ushort keyCode, bool option) => Mac.PostKey(chars, keyCode, option);

        /// <summary>Full screen (at the display's resolution) to a window (at the remembered size), or back.</summary>
        public static void Toggle()
        {
            if (!(DebugFull ?? Screen.fullScreen))
            {
                KeepUnsettled();
                var (fw, fh, fm) = FullScreenTarget();
                if (fw > 0 && fh > 0) SetSize(fw, fh, fm);
                else Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                return;
            }
            var (w, h) = Remembered();
            SetSize(w, h, FullScreenMode.Windowed);
        }

        /// <summary>
        /// The window size to open at, in Screen pixels: the last one you had (points, kept between launches), else 80% of the
        /// display's visible height in 16:9 (at most 90% of its width); never under the minimum nor over the display.
        /// </summary>
        public static (int w, int h) Remembered()
        {
            var display = DisplayPoints();
            float w = PlayerPrefs.GetFloat(WidthKey, 0), h = PlayerPrefs.GetFloat(HeightKey, 0);
            if (!IsKept(w, h, display.x, display.y))
            {
                h = display.y * 0.8f;
                w = h * 16f / 9f;
                if (w > display.x * 0.9f) { w = display.x * 0.9f; h = w * 9f / 16f; }
            }
            w = Mathf.Clamp(w, Mathf.Min(MinPointsW, display.x), display.x);
            h = Mathf.Clamp(h, Mathf.Min(MinPointsH, display.y), display.y);
            float ppp = PixelsPerPoint();
            return (Mathf.RoundToInt(w * ppp), Mathf.RoundToInt(h * ppp));
        }

        private void Update()
        {
            TraceFrame("Update");
            ReadKeys();
            // JAK-197: DuelController.Start draws frames while it builds the game (the loading screen); the launch guard waits for
            // it to finish, as it did when Start ran in one call, and its timers start from there.
            if (_step != Step.Done && RealLaunch && !DuelController.Launched) { _startReal = _seenSince = Time.realtimeSinceStartup; _seenFrames = 0; }
            else if (_step != Step.Done && RealLaunch) LaunchStep();
            bool full = Screen.fullScreen;
            if (full != _wasFull) { _wasFull = full; _minSet = false; } // the window is rebuilt across a mode change
            if (full || !RealLaunch) return; // (a check run's window sizes are its own, never kept)
            if (!_minSet)
            {
                // The minimum on the window: AppKit refuses a smaller drag (a display smaller than that: its visible size).
                var display = DisplayPoints();
                _minSet = Mac.SetContentMinSize(Mathf.Min(MinPointsW, display.x), Mathf.Min(MinPointsH, display.y));
            }
            // A size the player made (a drag, or a pick in Settings) that settles (half a second) is kept, in points, for the next
            // launch and the next "Windowed". Not before the launch sequence is over (Unity's restored size, the guard's own
            // switch), and never a size this class asked for on its own.
            int w = Screen.width, h = Screen.height;
            if (!LaunchSettled) return;
            if (!_baseline) { _baseline = true; _lastW = w; _lastH = h; _changedAt = -1; return; }
            if (w != _lastW || h != _lastH) { _lastW = w; _lastH = h; _changedAt = Time.realtimeSinceStartup; return; }
            if (_changedAt < 0 || Time.realtimeSinceStartup - _changedAt < 0.5f) return;
            _changedAt = -1;
            KeepSize(w, h);
        }

        /// <summary>
        /// Going full screen within the half second in which Update waits for a dragged size to settle: that size is kept now, or
        /// the way back would be to the one before it. Not while a size asked for here is still on its way.
        /// </summary>
        private static void KeepUnsettled()
        {
            int w = Screen.width, h = Screen.height;
            if (Screen.fullScreen || !RealLaunch || !LaunchSettled || !_baseline || _changedAt < 0 && (w, h) == (_lastW, _lastH)) return;
            if (_ours != null && Time.realtimeSinceStartup - _pendingAt < 1.5f) return;
            _lastW = w; _lastH = h; _changedAt = -1;
            KeepSize(w, h);
        }

        /// <summary>Keeps a window size of the player's, in points; never one this class asked for on its own nor one under the minimum.</summary>
        private static void KeepSize(int w, int h)
        {
            if (_ours == (w, h)) return;
            if (!TryPixelsPerPoint(out var ppp)) return;
            float pw = w / ppp, ph = h / ppp;
            if (pw < MinPointsW - 1 || ph < MinPointsH - 1) return; // never remembered under the minimum
            if (Mathf.Abs(PlayerPrefs.GetFloat(WidthKey, 0) - pw) < 1 && Mathf.Abs(PlayerPrefs.GetFloat(HeightKey, 0) - ph) < 1) return;
            PlayerPrefs.SetFloat(WidthKey, Mathf.Round(pw));
            PlayerPrefs.SetFloat(HeightKey, Mathf.Round(ph));
            PlayerPrefs.Save();
        }

        /// <summary>Unity's own view of where the window is: its position and its display's size and work area (for the log).</summary>
        public static string WindowPlace()
        {
            try
            {
                var p = Screen.mainWindowPosition;
                var d = Screen.mainWindowDisplayInfo;
                return $"at {p.x},{p.y} on {d.width}x{d.height} work {d.workArea.x},{d.workArea.y} {d.workArea.width}x{d.workArea.height}";
            }
            catch (Exception e) { return "unknown (" + e.GetType().Name + ")"; }
        }

        /// <summary>
        /// For the launch check: what this launch ended with, as "key=value" lines: the screen, the window in points and on its
        /// display (read from the game's window whether or not it is in front), the kept keys, and every "window:" line.
        /// </summary>
        public static List<string> DebugLaunchReport()
        {
            var r = new List<string>
            {
                $"screen={Screen.width}x{Screen.height}", $"mode={Screen.fullScreenMode}", $"settled={LaunchSettled}",
                $"native={Screen.currentResolution.width}x{Screen.currentResolution.height}", $"mac={IsMac}",
                $"unityWindow={WindowPlace()}",
                $"keptW={PlayerPrefs.GetFloat(WidthKey, 0):0}", $"keptH={PlayerPrefs.GetFloat(HeightKey, 0):0}", $"resolution={PlayerPrefs.GetString(ResolutionKey, "")}",
            };
            if (Mac.Reading() is { } m)
            {
                r.Add($"ppp={m.ppp:0.###}");
                r.Add($"contentPt={m.content.x:0}x{m.content.y:0}");
                r.Add($"visiblePt={m.visible.x:0}x{m.visible.y:0}");
                bool on = m.frame.xMin >= m.screen.xMin - 1 && m.frame.xMax <= m.screen.xMax + 1 && m.frame.yMin >= m.screen.yMin - 1 && m.frame.yMax <= m.screen.yMax + 1;
                r.Add($"frame={m.frame.x:0},{m.frame.y:0} {m.frame.width:0}x{m.frame.height:0} on screen {m.screen.width:0}x{m.screen.height:0}");
                r.Add($"onDisplay={on}");
            }
            else
            {
                r.Add("ppp=1");
                r.Add($"contentPt={Screen.width}x{Screen.height}");
                r.Add($"visiblePt={Screen.currentResolution.width}x{Screen.currentResolution.height}");
                r.Add($"onDisplay={Screen.width <= Math.Max(Screen.currentResolution.width, 1) && Screen.height <= Math.Max(Screen.currentResolution.height, 1)}");
            }
            r.AddRange(Lines.Select(l => "line=" + l));
            return r;
        }

        /// <summary>The game's window through the Objective-C runtime (macOS player only; elsewhere every call is a no-op).</summary>
        private static class Mac
        {
            [StructLayout(LayoutKind.Sequential)] private struct NSSize { public double W, H; }
            [StructLayout(LayoutKind.Sequential)] private struct NSRect { public double X, Y, W, H; }

            private const string Objc = "/usr/lib/libobjc.A.dylib";
            [DllImport(Objc)] private static extern IntPtr objc_getClass(string name);
            [DllImport(Objc)] private static extern IntPtr sel_registerName(string name);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr receiver, IntPtr selector);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern void SendSize(IntPtr receiver, IntPtr selector, NSSize size);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern NSRect SendRect(IntPtr receiver, IntPtr selector);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern double SendDouble(IntPtr receiver, IntPtr selector);
            [DllImport(Objc)] private static extern IntPtr object_getClass(IntPtr obj);
            [DllImport(Objc)] private static extern IntPtr class_getName(IntPtr cls);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern IntPtr SendIndex(IntPtr receiver, IntPtr selector, ulong index);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern ulong SendCount(IntPtr receiver, IntPtr selector);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] [return: MarshalAs(UnmanagedType.I1)] private static extern bool SendBool(IntPtr receiver, IntPtr selector);

            /// <summary>
            /// The game's window as <c>ClickSupport.GameWindow</c> finds it: the first visible window whose content view is a class
            /// of its own (Unity's view; a panel's is a plain NSView), whether or not the app is in front. Zero when there's none.
            /// </summary>
            private static IntPtr GameWindow()
            {
                if (!On) return IntPtr.Zero;
                try
                {
                    var app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                    if (app == IntPtr.Zero) return IntPtr.Zero;
                    var windows = Send(app, sel_registerName("windows"));
                    if (windows == IntPtr.Zero) return IntPtr.Zero;
                    ulong count = SendCount(windows, sel_registerName("count"));
                    for (ulong i = 0; i < count && i < 32; i++)
                    {
                        var window = SendIndex(windows, sel_registerName("objectAtIndex:"), i);
                        if (window == IntPtr.Zero || !SendBool(window, sel_registerName("isVisible"))) continue;
                        var view = Send(window, sel_registerName("contentView"));
                        if (view == IntPtr.Zero) continue;
                        if ((Marshal.PtrToStringAnsi(class_getName(object_getClass(view))) ?? "NSView") == "NSView") continue;
                        return window;
                    }
                }
                catch { /* no window */ }
                return IntPtr.Zero;
            }

            /// <summary>The game window read directly (for the launch check): px per point, content and visible size, frames, in points.</summary>
            public static (float ppp, Vector2 content, Vector2 visible, Rect frame, Rect screen)? Reading()
            {
                var window = GameWindow();
                if (window == IntPtr.Zero) return null;
                try
                {
                    var view = Send(window, sel_registerName("contentView"));
                    var c = view != IntPtr.Zero ? SendRect(view, sel_registerName("frame")) : default;
                    double scale = SendDouble(window, sel_registerName("backingScaleFactor"));
                    float ppp = !Screen.fullScreen && c.W > 1 ? (float)(Screen.width / c.W) : (float)scale;
                    var f = SendRect(window, sel_registerName("frame"));
                    var screen = Send(window, sel_registerName("screen"));
                    var sf = screen != IntPtr.Zero ? SendRect(screen, sel_registerName("frame")) : default;
                    var vf = screen != IntPtr.Zero ? SendRect(screen, sel_registerName("visibleFrame")) : default;
                    return (ppp, new Vector2((float)c.W, (float)c.H), new Vector2((float)vf.W, (float)vf.H),
                        new Rect((float)f.X, (float)f.Y, (float)f.W, (float)f.H), new Rect((float)sf.X, (float)sf.Y, (float)sf.W, (float)sf.H));
                }
                catch { return null; }
            }

            /// <summary>For the trace: the key window, and the game window's content size, backing scale and frame.</summary>
            public static string Describe()
            {
                if (!On) return "not the macOS player";
                try
                {
                    var app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                    var key = app != IntPtr.Zero ? Send(app, sel_registerName("keyWindow")) : IntPtr.Zero;
                    var window = GameWindow();
                    if (window == IntPtr.Zero) return $"key window {(key != IntPtr.Zero ? "yes" : "none")}, no game window";
                    var view = Send(window, sel_registerName("contentView"));
                    var c = view != IntPtr.Zero ? SendRect(view, sel_registerName("frame")) : default;
                    var f = SendRect(window, sel_registerName("frame"));
                    double scale = SendDouble(window, sel_registerName("backingScaleFactor"));
                    return $"key window {(key == IntPtr.Zero ? "none" : key == window ? "the game's" : "another")}, game window content {c.W:0}x{c.H:0} pt, backing {scale:0.##}, frame {f.X:0},{f.Y:0} {f.W:0}x{f.H:0}";
                }
                catch (Exception e) { return "error " + e.GetType().Name; }
            }

            private static bool On => Application.platform == RuntimePlatform.OSXPlayer;
            /// <summary>The macOS player: px per point and the display come from the game's window.</summary>
            public static bool Available => On;

            /// <summary>The game's window, in front or not (not keyWindow: at launch, or after a click elsewhere, there is none).</summary>
            private static IntPtr Window() => GameWindow();

            public static bool SetContentMinSize(float w, float h)
            {
                var window = Window();
                if (window == IntPtr.Zero) return false;
                try { SendSize(window, sel_registerName("setContentMinSize:"), new NSSize { W = w, H = h }); return true; }
                catch { return false; }
            }

            /// <summary>The window's content size in points.</summary>
            public static Vector2? ContentPoints()
            {
                var window = Window();
                if (window == IntPtr.Zero) return null;
                try
                {
                    var view = Send(window, sel_registerName("contentView"));
                    if (view == IntPtr.Zero) return null;
                    var r = SendRect(view, sel_registerName("frame"));
                    return new Vector2((float)r.W, (float)r.H);
                }
                catch { return null; }
            }

            /// <summary>The window's display's visible frame (no menu bar, no Dock), in points.</summary>
            public static Vector2? VisiblePoints()
            {
                var window = Window();
                if (window == IntPtr.Zero) return null;
                try
                {
                    var screen = Send(window, sel_registerName("screen"));
                    if (screen == IntPtr.Zero) return null;
                    var r = SendRect(screen, sel_registerName("visibleFrame"));
                    return new Vector2((float)r.W, (float)r.H);
                }
                catch { return null; }
            }

            /// <summary>NSEvent.modifierFlags has Option (1 &lt;&lt; 19), whichever window has the keys.</summary>
            public static bool? OptionDown()
            {
                if (!On) return null;
                try { return (SendCount(objc_getClass("NSEvent"), sel_registerName("modifierFlags")) & (1UL << 19)) != 0; }
                catch { return null; }
            }

            [StructLayout(LayoutKind.Sequential)] private struct NSPoint { public double X, Y; }
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern IntPtr SendString(IntPtr receiver, IntPtr selector, [MarshalAs(UnmanagedType.LPUTF8Str)] string text);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern IntPtr SendKey(IntPtr receiver, IntPtr selector, ulong type, NSPoint at, ulong flags, double time,
                long window, IntPtr context, IntPtr chars, IntPtr plain, [MarshalAs(UnmanagedType.I1)] bool repeat, ushort keyCode);
            [DllImport(Objc, EntryPoint = "objc_msgSend")] private static extern void SendPost(IntPtr receiver, IntPtr selector, IntPtr e, [MarshalAs(UnmanagedType.I1)] bool atStart);

            /// <summary>For checks: NSEvent keyDown and keyUp, posted to this app's own queue.</summary>
            public static bool PostKey(string chars, ushort keyCode, bool option)
            {
                var window = GameWindow();
                if (window == IntPtr.Zero) return false;
                try
                {
                    var app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
                    long number = (long)SendCount(window, sel_registerName("windowNumber"));
                    var text = SendString(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), chars);
                    double time = Time.realtimeSinceStartupAsDouble;
                    foreach (ulong type in new ulong[] { 10, 11 })
                    {
                        var e = SendKey(objc_getClass("NSEvent"), sel_registerName("keyEventWithType:location:modifierFlags:timestamp:windowNumber:context:characters:charactersIgnoringModifiers:isARepeat:keyCode:"),
                            type, default, option ? 1UL << 19 : 0, time, number, IntPtr.Zero, text, text, false, keyCode);
                        if (e == IntPtr.Zero) return false;
                        SendPost(app, sel_registerName("postEvent:atStart:"), e, false);
                    }
                    return true;
                }
                catch { return false; }
            }

            public static double BackingScale()
            {
                var window = Window();
                if (window == IntPtr.Zero) return 0;
                try { return SendDouble(window, sel_registerName("backingScaleFactor")); }
                catch { return 0; }
            }
        }
    }
}

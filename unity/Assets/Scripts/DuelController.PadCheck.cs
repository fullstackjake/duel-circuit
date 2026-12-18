#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck &lt;absolute folder&gt;` (with -mods &lt;an empty scratch folder&gt;): JAK-74 stage C1, the controller's Highlight
    /// style (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E and F): the Cursor style unchanged, the setting, the frame on the
    /// main menu and Settings, the mouse and the keys taking over, the Switch style button, the hints' button names, and on a
    /// test panel of its own the zones, links, narrowing, wrap, hold repeat, auto-scroll, a rebuilt screen, a modal, the
    /// marker and the UI's selection. A test gamepad, mouse and keyboard; PadSettings and ControllerBindings never read or
    /// write the saved values (Persist false); the PlayerPrefs it changes and the window's size are put back.
    /// Since C2 (JAK-75) also the duel board: rows 49 to 73 (DuelController.PadCheck.Board), run after row 17. Since C3 (JAK-76) the
    /// deck editor: row 17 and rows 74 to 98 (DuelController.PadCheck.Editor), before row 99; `-padrows editor` runs only those.
    /// Since C4c (JAK-77, spec E.10.7): after the keyboard rows K1 to K8, the parts' rows X (Core, DuelController.PadCheck.Core),
    /// S, M and A (each part's own file, entered through a partial method), then 99; `-padrows core|scenes|campaign|album` runs
    /// only that part's rows (on a campaign made for them, PadEnsureCampaign) and 99.
    /// Logs "pad check: ok ..." / "pad check: FAIL ...", then "pad check: done (N ok, M failed)" and quits (a watchdog after 3600 s).
    /// A row that throws ends the run at once ("check: FAIL the check stopped on an exception", DuelController.Start's guard); the
    /// PlayerPrefs it touched (the window's size keys included), the test devices and the static state go back on the way out.
    /// </summary>
    public sealed partial class DuelController
    {
        private bool _padCheckDone, _padEnding;
        /// <summary>Row 41's tour lines, for row X8 (the lifted tour gives the same line).</summary>
        private List<string>? _padRow41Lines;
        private int _padGood, _padBad;
        private Coroutine? _padRows;
        /// <summary>Everything the rows changed but the window, put back (set by the rows once they've recorded it all).</summary>
        private Action? _padRestore;
        /// <summary>The window as the check found it, and its saved size keys (as they were stored: absent, an int or a float).</summary>
        private int _padWidth0, _padHeight0;
        private FullScreenMode _padMode0;
        private readonly Dictionary<string, (bool exists, bool isInt, int i, float f)> _padWindowKeys = new Dictionary<string, (bool, bool, int, float)>();
        private static readonly string[] PadWindowKeyNames = { "windowPointsW", "windowPointsH" };

        /// <summary>The watchdog's limit (`-padwatchdog &lt;seconds&gt;` shortens it, to see it act).</summary>
        private static float PadWatchdogSeconds
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-padwatchdog");
                return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0 ? s : 3600f;
            }
        }

        /// <summary>`-padrows &lt;part&gt;` (only with -padcheck): "editor", "core", "scenes", "campaign", "album", "board" (the duel board's
        /// rows, JAK-116), or "" (every row).</summary>
        private static string PadRowsArg
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-padrows");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
            }
        }

        /// <summary>`-padrows` given with no value or one that names no rows: what was given (null: fine, or not given).</summary>
        private static string? PadRowsBad
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-padrows");
                if (at < 0) return null;
                if (at + 1 >= args.Length || args[at + 1].StartsWith("-", StringComparison.Ordinal)) return "(no value)";
                return args[at + 1] is "editor" or "core" or "scenes" or "campaign" or "album" or "board" or "capsule" or "reveal" ? null : args[at + 1];
            }
        }

        /// <summary>JAK-116's mutants (`-padmutant fb:&lt;name&gt;`) and the row each must fail.</summary>
        private static string PadFbMutantRow(string mutant) => mutant switch
        {
            "fb:pointer" => "F1", "fb:ydetails" => "F2", "fb:bphases" => "F3", "fb:holdskip" => "F4", "fb:holdswitch" => "F5", "fb:headerdown" => "F6",
            _ => "(none: an unknown fb: name)",
        };

        /// <summary>A C4c part's rows alone (`-padrows core|scenes|campaign|album`): only those, then row 99.</summary>
        private static bool PadPartOnly => PadRowsArg is "core" or "scenes" or "campaign" or "album" or "capsule";

        // C4c's parts (spec E.10.7): Core declares and calls these; each part implements its own in its file (a part not built yet
        // leaves rows null: nothing runs). Core's own rows: PadRowsCore (DuelController.PadCheck.Core).
        partial void PadRowsScenes(PadEditorKit k, ref IEnumerator? rows);    // DuelController.PadCheck.Scenes.cs
        partial void PadRowsCampaign(PadEditorKit k, ref IEnumerator? rows);  // DuelController.PadCheck.Campaign.cs
        partial void PadRowsAlbum(PadEditorKit k, ref IEnumerator? rows);     // DuelController.PadCheck.Album.cs
        partial void PadRowsCapsule(PadEditorKit k, ref IEnumerator? rows);   // DuelController.PadCheck.Capsule.cs (JAK-54 U3: Gus's back room)
        partial void PadRowsReveal(PadEditorKit k, ref IEnumerator? rows);    // DuelController.PadCheck.Reveal.cs (JAK-119: the summon form)

        /// <summary>A part's rows (null: the part has none yet).</summary>
        private IEnumerator? PadPartRows(string part, PadEditorKit k)
        {
            IEnumerator? rows = null;
            switch (part)
            {
                case "core": rows = PadRowsCore(k); break;
                case "scenes": PadRowsScenes(k, ref rows); break;
                case "campaign": PadRowsCampaign(k, ref rows); break;
                case "album": PadRowsAlbum(k, ref rows); break;
                case "capsule": PadRowsCapsule(k, ref rows); break;
                case "reveal": PadRowsReveal(k, ref rows); break;
            }
            return rows;
        }

        /// <summary>
        /// A campaign on the run's scratch -mods if there is none (a part run alone: `-padrows core` and the like), as the editor
        /// rows' set-up makes one: the first starter, every story scene seen, saved.
        /// </summary>
        private IEnumerator PadEnsureCampaign()
        {
            if (_campaign.Profile == null)
            {
                _campaign.Start(CampaignState.Starters[0]);
                foreach (var sc in _story.Scenes) Story.MarkSeen(_campaign.Profile!, sc);
                _campaign.Save();
                Debug.Log("pad check: a campaign started on the scratch save for the part's rows");
            }
            yield return null;
        }

        private static float KeyValue(string k) => PlayerPrefs.GetFloat(k, 0) is float f && f != 0 ? f : PlayerPrefs.GetInt(k, 0);

        /// <summary>
        /// `-padcheck`: the rows run on a coroutine of their own; every way out (the end, a row that throws, the watchdog) goes
        /// through <see cref="PadCheckEnd"/>, which puts the window back and waits for it before the app quits (Unity saves the
        /// window's size as it quits). Named so DuelController.Start's catch-all ("Check>d__") leaves its exceptions to it.
        /// </summary>
        private IEnumerator PadCheckRun(string folder)
        {
            _padWidth0 = Screen.width;
            _padHeight0 = Screen.height;
            _padMode0 = Screen.fullScreenMode;
            foreach (var k in PadWindowKeyNames)
            {
                bool exists = PlayerPrefs.HasKey(k);
                float f = PlayerPrefs.GetFloat(k, 0);
                int i = PlayerPrefs.GetInt(k, 0);
                _padWindowKeys[k] = (exists, f == 0 && i != 0, i, f);
            }
            Application.logMessageReceived += PadThrown;
            _padRows = StartCoroutine(PadCheckRows(folder));
            yield return new WaitForSecondsRealtime(PadWatchdogSeconds);
            if (_padCheckDone || _padEnding) yield break;
            Debug.Log($"pad check: FAIL the check was still running after {PadWatchdogSeconds:0} s (watchdog; the window {Screen.width}x{Screen.height} then)");
            if (_padRows != null) StopCoroutine(_padRows);
            yield return PadCheckEnd(1);
        }

        private void PadThrown(string message, string stack, LogType type)
        {
            if (type != LogType.Exception || !(stack.Contains("PadCheckRows") || stack.Contains("PadBoardRows") || stack.Contains("PadEditorRows") || stack.Contains("PadRows") || stack.Contains("PadTour")) || _padEnding || _padCheckDone) return;
            Debug.Log($"pad check: FAIL the check stopped on an exception: {message} (the window {Screen.width}x{Screen.height} then)");
            StartCoroutine(PadCheckEnd(1));
        }

        /// <summary>An early way out: everything put back, the window first (and waited for), then quit.</summary>
        private IEnumerator PadCheckEnd(int extraFails)
        {
            if (_padEnding) yield break;
            _padEnding = true;
            try { _padRestore?.Invoke(); } catch (Exception e) { Debug.Log($"pad check: putting things back failed ({e.Message})"); }
            yield return PadWindowBack();
            Debug.Log($"pad check: stopped early; the window is {Screen.width}x{Screen.height} again (started {_padWidth0}x{_padHeight0}), its saved size {KeyValue("windowPointsW")}x{KeyValue("windowPointsH")}");
            _padCheckDone = true;
            Application.logMessageReceived -= PadThrown;
            Debug.Log($"pad check: done ({_padGood} ok, {_padBad + extraFails} failed)");
            Application.Quit(1);
        }

        /// <summary>
        /// The window back at the size the check found (waited for: the resize lands a few frames later), then its saved size
        /// keys as they were: a key that wasn't there is deleted, one that was is written back only if it changed, as the type
        /// it was stored as.
        /// </summary>
        private IEnumerator PadWindowBack()
        {
            if (Screen.width != _padWidth0 || Screen.height != _padHeight0 || Screen.fullScreenMode != _padMode0)
                Screen.SetResolution(_padWidth0, _padHeight0, _padMode0);
            float until = Time.realtimeSinceStartup + 4f;
            while ((Screen.width != _padWidth0 || Screen.height != _padHeight0) && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(0.6f); // (WindowSize writes its own keys after a resize)
            foreach (var (k, v) in _padWindowKeys)
            {
                if (!v.exists) { if (PlayerPrefs.HasKey(k)) PlayerPrefs.DeleteKey(k); continue; }
                float was = v.isInt ? v.i : v.f;
                if (Mathf.Abs(KeyValue(k) - was) < 0.5f) continue;
                if (v.isInt) PlayerPrefs.SetInt(k, v.i); else PlayerPrefs.SetFloat(k, v.f);
            }
            PlayerPrefs.Save();
        }

        /// <summary>A test ArrowNav list (row 44): reads its keys each frame and steps a row a move (nothing wraps).</summary>
        private sealed class PadTestListReader : MonoBehaviour
        {
            public RectTransform Root = null!, Probe = null!;
            public int Moves;
            private readonly ArrowNav _nav = new ArrowNav();
            private int _at;
            private void Update()
            {
                if (Root == null) return;
                var k = _nav.Read(Root, Probe);
                if (k.Move.y == 0) return;
                int to = ArrowNav.NextRow(60, _at, k.Move.y, _ => true);
                if (to >= 0) { _at = to; Moves++; }
            }
        }

        /// <summary>The check's test panel: zones, a list of each kind, bright and dark surfaces, a modal, the selection's buttons.</summary>
        private sealed class PadTestPanel
        {
            public RectTransform Root = null!, GridArea = null!, LongView = null!, DiscView = null!, DiscContent = null!;
            public readonly RectTransform[] Grid = new RectTransform[9];
            public readonly List<RectTransform> Short = new List<RectTransform>(), Ten = new List<RectTransform>(), Long = new List<RectTransform>(),
                Mid = new List<RectTransform>(), Disc = new List<RectTransform>();
            public RectTransform Decoy = null!, Gold = null!, White = null!, Armed = null!, Target = null!, Open = null!;
            public InputField Field = null!;
            public RectTransform? Modal;
            public bool Narrow;
            public int ArmedClicks, TargetClicks, GridRebuilds;
            public Action Rebuild = null!;
        }

        private PadTestPanel BuildPadTestPanel()
        {
            var p = new PadTestPanel();
            var root = Ui.Overlay(transform, "PadTestPanel", 50);
            p.Root = root;
            Ui.Image(root, Ui.Hex("#0B0E15"));
            RectTransform Btn(Transform parent, float x, float y, float w, float h, string label, Action click, Color? color = null)
            {
                var b = Ui.BoxButton(parent, x, y, w, h, label, click, TextRole.Label);
                if (color is Color c) b.targetGraphic.color = c;
                b.name = label;
                return (RectTransform)b.transform;
            }
            List<(string, RectTransform)> Keyed(List<RectTransform> list, string prefix) => list.Select((rt, i) => (prefix + i, rt)).ToList();
            (RectTransform view, RectTransform content) List(float x, float y, float w, float h, int rows, float pitch, string prefix, List<RectTransform> into)
            {
                var view = Ui.Box(root, x, y, w, h);
                Ui.Image(view, new Color(0, 0, 0, 0.001f));
                view.gameObject.AddComponent<RectMask2D>();
                var content = Ui.Rect("Content", view);
                content.anchorMin = new Vector2(0, 1);
                content.anchorMax = new Vector2(1, 1);
                content.pivot = new Vector2(0.5f, 1);
                content.sizeDelta = new Vector2(0, rows * pitch);
                var scroll = view.gameObject.AddComponent<ScrollRect>();
                scroll.viewport = view;
                scroll.content = content;
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                for (int i = 0; i < rows; i++) into.Add(Btn(content, 0, i * pitch, w, pitch - 4, prefix + i, () => { }));
                return (view, content);
            }

            // The grid (3 x 3, its centre refused while Narrow), with a link down to the long list; a decoy straight below it.
            p.GridArea = Ui.Box(root, 40, 40, 560, 280);
            // Each rebuild also moves every button one cell on (g5 to where g6 was), so only its key can find it again.
            void BuildGrid()
            {
                foreach (var old in p.Grid) if (old != null) Destroy(old.gameObject);
                for (int i = 0; i < 9; i++)
                {
                    int cell = (i + p.GridRebuilds) % 9;
                    p.Grid[i] = Btn(p.GridArea, (cell % 3) * 190, (cell / 3) * 95, 170, 75, "g" + i, () => { });
                }
                p.GridRebuilds++;
            }
            BuildGrid();
            p.Rebuild = BuildGrid;
            var decoyArea = Ui.Box(root, 40, 420, 560, 100);
            p.Decoy = Btn(decoyArea, 180, 10, 200, 75, "decoy", () => { });
            // A short list that wraps (5), one too long to (10) at the bottom right with nothing below it.
            var shortArea = Ui.Box(root, 650, 40, 220, 300);
            for (int i = 0; i < 5; i++) p.Short.Add(Btn(shortArea, 0, i * 58, 200, 50, "s" + i, () => { }));
            var tenArea = Ui.Box(root, 1580, 420, 300, 620);
            for (int i = 0; i < 10; i++) p.Ten.Add(Btn(tenArea, 0, i * 60, 300, 54, "t" + i, () => { }));
            // Lists: 60 rows (a long list: 20 a second after 1.2 s), 30 rows, and 20 found rows (no listed items).
            p.LongView = List(920, 40, 300, 420, 60, 70, "L", p.Long).view;
            List(1260, 40, 280, 420, 30, 70, "M", p.Mid);
            var disc = List(1580, 40, 300, 300, 20, 60, "D", p.Disc);
            p.DiscView = disc.view;
            p.DiscContent = disc.content;
            // A bright surface with a gold and a white button.
            var bright = Ui.Box(root, 650, 520, 560, 220);
            Ui.Image(bright, Ui.Hex("#F4EEDC"));
            p.Gold = Btn(bright, 40, 70, 220, 80, "gold", () => { }, Ui.Hex("#FFC940"));
            p.White = Btn(bright, 300, 70, 220, 80, "white", () => { }, Color.white);
            // The selection's buttons and a text field; the modal's opener.
            p.Armed = Btn(root, 40, 600, 220, 70, "armed", () => p.ArmedClicks++);
            p.Target = Btn(root, 280, 600, 220, 70, "target", () => p.TargetClicks++);
            var fieldBox = Ui.Box(root, 40, 700, 460, 60);
            p.Field = Ui.Input(fieldBox, "type here", 22);
            p.Open = Btn(root, 40, 800, 220, 70, "open", () =>
            {
                var modal = Ui.Stretched("Modal", root, Vector2.zero, Vector2.one);
                Ui.Image(modal, new Color(0, 0, 0, 0.6f));
                Btn(modal, 760, 480, 180, 70, "keep", () => { });
                Btn(modal, 980, 480, 180, 70, "close", () => { if (p.Modal != null) Destroy(p.Modal.gameObject); p.Modal = null; });
                p.Modal = modal;
            });

            PadFocus.Zones(root,
                new PadZone { Id = "grid", Area = p.GridArea, Items = () => p.Grid.Select((rt, i) => ("g" + i, rt)).ToList(), Down = "long", CanFocus = rt => !(p.Narrow && rt == p.Grid[4]) },
                new PadZone { Id = "decoy", Area = decoyArea, Items = () => new List<(string, RectTransform)> { ("decoy", p.Decoy) } },
                new PadZone { Id = "short", Area = shortArea, Items = () => Keyed(p.Short, "s"), Wrap = true },
                new PadZone { Id = "ten", Area = tenArea, Items = () => Keyed(p.Ten, "t"), Wrap = true },
                new PadZone { Id = "long", Area = p.LongView, Items = () => Keyed(p.Long, "L") },
                new PadZone { Id = "mid", Area = p.Mid[0].parent.parent as RectTransform ?? root, Items = () => Keyed(p.Mid, "M") },
                new PadZone { Id = "disc", Area = p.DiscView });
            return p;
        }

        private IEnumerator PadCheckRows(string folder)
        {
            Directory.CreateDirectory(folder);
            int good = 0, bad = 0;
            void Report(string what, bool ok) { if (ok) good++; else bad++; _padGood = good; _padBad = bad; Debug.Log($"pad check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            var shots = new List<string>();
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                var path = Path.Combine(folder, $"pad-{name}.png");
                ScreenCapture.CaptureScreenshot(path);
                shots.Add(path);
                yield return null;
                yield return null;
            }

            // The saved values this check must never write, and the ones it changes and puts back.
            var watched = new[] { "pad.style", "pad.names" }.Concat(Enum.GetValues(typeof(PadAction)).Cast<PadAction>().Select(a => "pad." + a)).ToArray();
            string? Pref(string k) => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetString(k, "") : null;
            var watchedBefore = watched.ToDictionary(k => k, Pref);
            var restoreInts = new[] { "foilIntensity" }.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? (int?)PlayerPrefs.GetInt(k) : null);
            var restoreFloats = new[] { "masterVolume" }.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? (float?)PlayerPrefs.GetFloat(k) : null);
            void RestorePrefs()
            {
                foreach (var (k, v) in restoreInts) { if (v is int n) PlayerPrefs.SetInt(k, n); else PlayerPrefs.DeleteKey(k); }
                foreach (var (k, v) in restoreFloats) { if (v is float f) PlayerPrefs.SetFloat(k, f); else PlayerPrefs.DeleteKey(k); }
                PlayerPrefs.Save();
                Sounds.SetVolume("masterVolume", restoreFloats["masterVolume"] ?? 1f, save: false);
            }
            int width0 = _padWidth0, height0 = _padHeight0;
            var mode0 = _padMode0;
            void RestoreWindow() { if (Screen.width != width0 || Screen.height != height0) Screen.SetResolution(width0, height0, mode0); }
            // Stopped early (an exception, the watchdog: PadCheckEnd), everything it changed but the window goes back here.
            void RestoreAtQuit()
            {
                if (_padCheckDone) return;
                try
                {
                    RestorePrefs();
                    foreach (var device in InputSystem.devices.ToList())
                        if (device.name.StartsWith("PadCheck", StringComparison.Ordinal)) InputSystem.RemoveDevice(device);
                    PadSettings.DebugSavedStyle = null; // (row 56's reader, were it stopped mid-row)
                    PadSettings.DebugFbMutant = "";
                    PadSettings.Persist = false;
                    PadSettings.Reload();
                    PadSettings.Style = PadStyle.Cursor;
                    FxSettings.ReducedMotionOverride = null;
                    CampaignScenes.DebugSkipCeremony = true;
                    _padTestRoot = null;
                    Debug.Log("pad check: PlayerPrefs, the test devices and the settings put back");
                }
                catch (Exception e) { Debug.Log($"pad check: putting things back failed ({e.Message})"); }
            }
            Application.quitting += RestoreAtQuit;
            _padRestore = RestoreAtQuit;
            yield return new WaitForSecondsRealtime(1.0f);

            var mods = ChampionsModsFolder();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\"): give a fresh scratch folder"
                : PadRowsBad is string badRows ? $"-padrows {badRows} names no rows (editor, core, scenes, campaign, album, capsule, board or reveal)"
                : null;
            if (refused != null)
            {
                Report($"refused: {refused}", false);
                _padCheckDone = true;
                Debug.Log($"pad check: done ({good} ok, {bad} failed)");
                Application.Quit(1);
                yield break;
            }

            // Never the saved style, names or buttons (DuelController.Pad already set Persist false for every check run).
            PadSettings.Persist = false;
            PadSettings.Reload();
            ControllerBindings.Persist = false;
            ControllerBindings.Reload();
            CampaignScreen.HoldRoadInvite = true;
            UiTheme.Current = UiTheme.MainStreet;
            if (_title.IsOpen) { _title.DebugPress(); yield return new WaitForSecondsRealtime(0.5f); }
            Debug.Log($"pad check: window {Screen.width}x{Screen.height}");
            // No card pictures in this run's screenshots, whatever -pics / -hdpics say or this machine has: an empty folder
            // of its own and no HD folders.
            var noPics = Path.Combine(folder, "no-pictures");
            Directory.CreateDirectory(noPics);
            CardView.Art = new CardArt(_cardPack!, _modsRoot, noPics, new[] { "off" });
            Debug.Log($"pad check: card pictures from {string.Join(", ", CardView.Art.Folders)} ({CardView.Art.Installed.Count} installed)");

            var mouse = InputSystem.AddDevice<Mouse>("PadCheckMouse");
            var keys = InputSystem.AddDevice<Keyboard>("PadCheckKeys");
            var pad = InputSystem.AddDevice<Gamepad>("PadCheckPad");
            pad.MakeCurrent();
            var park = new Vector2(3, 3);
            Vector2 mouseAt = park;
            void Put(Vector2 at) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = at - mouseAt }); mouseAt = at; }
            Put(park);
            void PadState(GamepadState state) => InputSystem.QueueStateEvent(pad, state);
            IEnumerator PadPress(GamepadButton button)
            {
                PadState(new GamepadState().WithButton(button));
                yield return Frames(3);
                PadState(new GamepadState());
                yield return Frames(3);
            }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            Rect ScreenRectOf(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(null, c[0]), b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            float CanvasScale() => ControllerSupport.Instance?.Overlay?.GetComponent<Canvas>()?.scaleFactor ?? 1f;
            // The frame's rect against the item's grown by the border (screen pixels): the largest gap of the four sides.
            float FrameError()
            {
                if (PadFocus.DebugFrameRect is not Rect f || PadFocus.DebugItemRect is not Rect i) return float.MaxValue;
                float b = 10f * CanvasScale(); // the frame's 10 px (dark 2 + white 2 + dark 2 + white 2 + dark 2, JAK-97), written out, not read from PadFocus
                return new[] { Mathf.Abs(f.xMin - (i.xMin - b)), Mathf.Abs(f.yMin - (i.yMin - b)), Mathf.Abs(f.xMax - (i.xMax + b)), Mathf.Abs(f.yMax - (i.yMax + b)) }.Max();
            }
            // The d-pad's Snap, worked out here from the things on screen (the same scoring: a 45 degree cone, along + 2.5 x across).
            Vector2 ExpectSnap(Vector2 from, Vector2 dir)
            {
                ClickTargets.Invalidate();
                var best = (score: float.MaxValue, point: from);
                foreach (var t in ClickTargets.Find())
                {
                    var o = t.Center - from;
                    float along = Vector2.Dot(o, dir);
                    if (along < 12f) continue;
                    float across = Mathf.Abs(o.x * dir.y - o.y * dir.x);
                    if (across > along) continue;
                    float score = along + 2.5f * across;
                    if (score < best.score) best = (score, t.Center);
                }
                return best.point;
            }
            IEnumerator Engage()
            {
                if (PadFocus.Driving && PadFocus.Current != null) yield break;
                yield return PadPress(GamepadButton.DpadUp); // the first press only brings the frame back
                yield return Frames(2);
            }
            IEnumerator Move(GamepadButton dir)
            {
                yield return PadPress(dir);
                yield return Frames(2);
            }
            yield return Frames(10);
            // The kit the editor rows, the keyboard rows, row 41's tour and C4c's parts share (its mouse as the editor rows had it).
            var mouseAt3 = park;
            var padKit = new PadEditorKit
            {
                Report = Report, Frames = Frames, State = PadState, FrameError = FrameError, ExpectSnap = ExpectSnap, RestoreWindow = RestoreWindow,
                Pad = pad, Keys = keys, Park = park, Folder = folder,
                Mouse = (at, left, right) =>
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = at - mouseAt3 }.WithButton(MouseButton.Left, left).WithButton(MouseButton.Right, right));
                    mouseAt3 = at;
                },
                Engage = Engage, Move = Move,
                Until = (done, frames) => PadUntil(done, frames),
            };
            padKit.Shot = name => PadKitShot(padKit, shots, name);
            padKit.Tour = (name, root, list, named) => PadTour(padKit, name, root, list, false, named);
            // `-padrows editor` (a mutant's quick run): only row 17, the editor rows (74 to 98) and the window row.
            DeckEditor.DebugMutant = PadMutantArg; // (a mutant run: from row 17 on; the editor rows set it again and clear it)
            PadMarkerMutants(PadMutantArg); // (the marker's mutants, JAK-97: rows 100 to 108)
            // JAK-116's mutants (`-padmutant fb:<name>`, rows F1 to F6): one of the owner's 2026-12-12 changes off for the whole run.
            PadSettings.DebugFbMutant = PadMutantArg.StartsWith("fb:", StringComparison.Ordinal) ? PadMutantArg : "";
            if (PadSettings.DebugFbMutant.Length > 0)
                Debug.Log($"pad check: MUTANT \"{PadSettings.DebugFbMutant}\" (one JAK-116 change off for this run: row {PadFbMutantRow(PadSettings.DebugFbMutant)} must fail)");
            if (PadEditorOnly) goto editorRow17;
            // `-padrows board` (a mutant's quicker run): only the duel board's rows (49 to 73, F1 to F4) and the window row.
            if (PadRowsArg == "board") goto boardRows;
            // `-padrows reveal` (JAK-119): only the summon form's rows P1 to P9, on staged free duels, and the window row.
            if (PadRowsArg == "reveal") goto partRows;
            // `-padrows core` (scenes, campaign, album): only that part's rows, on a campaign made for them, and the window row.
            if (PadPartOnly)
            {
                yield return PadEnsureCampaign();
                goto partRows;
            }

            // ---- 1. The setting's default ------------------------------------------------------------------------------
            {
                _menu.Close();
                _settings.Open();
                yield return Frames(3);
                var shown = _settings.DebugRowValue("Controller style");
                var names = _settings.DebugRowValue("Button names");
                Report($"1. the Controller style default is Highlight since C2 and a check run's is Cursor (Style {PadSettings.Style}, CheckStyle {PadSettings.CheckStyle}, parse of nothing / junk / \"Cursor\" / \"Highlight\": {PadSettings.ParseStyle(null)} / {PadSettings.ParseStyle("junk")} / {PadSettings.ParseStyle("Cursor")} / {PadSettings.ParseStyle("Highlight")}); Settings shows \"{shown}\", Button names \"{names}\"; Persist off (style {PadSettings.Persist}, buttons {ControllerBindings.Persist})",
                    PadSettings.DefaultStyle == PadStyle.Highlight && PadSettings.Style == PadStyle.Cursor && PadSettings.CheckStyle == PadStyle.Cursor && PadSettings.ParseStyle(null) == PadStyle.Highlight
                    && PadSettings.ParseStyle("junk") == PadStyle.Highlight && PadSettings.ParseStyle("Cursor") == PadStyle.Cursor && PadSettings.ParseStyle("Highlight") == PadStyle.Highlight
                    && shown == "Cursor" && names == "Auto" && !PadSettings.Persist && !ControllerBindings.Persist
                    && new[] { "Controller style", "Button names", "Switch style", "Read card" }.All(_settings.DebugPadRows().Contains));
                _settings.Close();
            }

            // ---- 2. Cursor style unchanged: the d-pad jumps by Snap, the stick moves the pointer, no frame -------------------
            {
                PadSettings.Style = PadStyle.Cursor;
                _menu.Open();
                yield return Frames(4);
                ClickTargets.Invalidate();
                var items = ClickTargets.Find().Where(t => t.Rect.IsChildOf(_menu.Root)).OrderByDescending(t => t.Center.y).Select(t => t.Center).ToList();
                // From a little right of and above the third option's centre, so the jump has a cone to look in.
                var from = items.ElementAtOrDefault(2) + new Vector2(30, 5);
                _controller.DebugMoveTo(from);
                yield return Frames(3);
                var expectDown = ExpectSnap(from, Vector2.down);
                yield return PadPress(GamepadButton.DpadDown);
                var gotDown = _controller.CursorPosition;
                var from2 = gotDown;
                var expectLeft = ExpectSnap(from2, Vector2.up);
                yield return PadPress(GamepadButton.DpadUp);
                var gotLeft = _controller.CursorPosition;
                bool frameNone = PadFocus.DebugFrameRect == null && !PadFocus.Driving && ControllerSupport.DebugCursorShown;
                // The stick: 12 frames at (0.6, 0): v x |v| x 1500 x (height / 1080) a second, summed over the frames it was read.
                var startStick = new Vector2(Screen.width / 2f, Screen.height / 2f);
                _controller.DebugMoveTo(startStick);
                yield return Frames(3);
                PadState(new GamepadState { leftStick = new Vector2(0.6f, 0) });
                var expectStick = startStick;
                for (int i = 0; i < 12; i++)
                {
                    yield return null;
                    var v = pad.leftStick.ReadValue();
                    if (v.magnitude > 0.15f) expectStick += v * v.magnitude * 1500f * (Screen.height / 1080f) * Time.unscaledDeltaTime;
                }
                PadState(new GamepadState());
                yield return Frames(3);
                var gotStick = _controller.CursorPosition;
                frameNone &= PadFocus.DebugFrameRect == null;
                Report($"2. Cursor style: the d-pad jumps by Snap (down {gotDown} vs {expectDown}, up {gotLeft} vs {expectLeft}; {items.Count} options), the stick moves {Vector2.Distance(startStick, gotStick):0.0} px (expected {Vector2.Distance(startStick, expectStick):0.0}, off by {Vector2.Distance(gotStick, expectStick):0.00}); no frame, the pointer shown ({frameNone})",
                    Vector2.Distance(gotDown, expectDown) < 0.5f && Vector2.Distance(gotLeft, expectLeft) < 0.5f && expectDown != from && expectLeft != from2
                    && items.Count >= 8 && Vector2.Distance(expectDown, items[3]) < 0.5f
                    && Vector2.Distance(gotStick, expectStick) < 1.0f && Vector2.Distance(startStick, gotStick) > 20f && frameNone);
            }

            // ---- 3. Menus: the frame moves item to item (d-pad and stick), A acts, B goes back ----------------------------
            {
                PadSettings.Style = PadStyle.Highlight;
                PadFocus.DebugReset();
                // The title: any button continues (a d-pad press too), and that press brings the frame onto the menu's first item.
                _menu.Close();
                _title.Open();
                yield return Frames(4);
                yield return PadPress(GamepadButton.DpadDown);
                yield return Frames(3);
                bool titleContinued = !_title.IsOpen && _menu.IsOpen;
                var start = PadFocus.DebugCurrentKey;
                bool startFrame = PadFocus.DebugFrameRect != null && !ControllerSupport.DebugCursorShown;
                yield return Move(GamepadButton.DpadDown);
                var second = PadFocus.DebugCurrentKey;
                float err = FrameError();
                var frame = PadFocus.DebugFrameRect;
                var item = PadFocus.DebugItemRect;
                // The stick past half tilt: one step.
                PadState(new GamepadState { leftStick = new Vector2(0, -0.9f) });
                yield return Frames(3);
                PadState(new GamepadState());
                yield return Frames(3);
                var third = PadFocus.DebugCurrentKey;
                for (int i = 0; i < 12 && PadFocus.DebugCurrentKey != "menu.Settings"; i++) yield return Move(GamepadButton.DpadDown);
                var onSettings = PadFocus.DebugCurrentKey;
                yield return PadPress(GamepadButton.South);
                yield return new WaitForSecondsRealtime(0.3f);
                bool opened = _settings.IsOpen && !_menu.IsOpen;
                yield return Engage();
                yield return PadPress(GamepadButton.East);
                yield return new WaitForSecondsRealtime(0.3f);
                bool back = _menu.IsOpen && !_settings.IsOpen;
                var remembered = PadFocus.DebugCurrentKey;
                Report($"3. menu: a d-pad press on the title continues ({titleContinued}) and brings the frame to \"{start}\" ({startFrame}, no pointer), the d-pad moves it to \"{second}\" (frame {frame} on item {item}: off by {err:0.00} px), the stick to \"{third}\"; A on \"{onSettings}\" opens Settings ({opened}); B goes back ({back}) to \"{remembered}\"",
                    titleContinued && start == "menu.Campaign" && startFrame && second == "menu.FreeDuel" && err <= 1f && third == "menu.TagDuel" && onSettings == "menu.Settings"
                    && opened && back && remembered == "menu.Settings");
            }

            // ---- 4. Settings: Left / Right step a value both ways; the focus stays on the row across Refresh ------------------
            {
                _menu.Close();
                PadFocus.DebugReset();
                _settings.Open();
                yield return Frames(3);
                yield return Engage();
                var first = PadFocus.DebugCurrentKey;
                yield return Move(GamepadButton.DpadDown);
                var row = PadFocus.DebugCurrentKey;
                var oldRow = PadFocus.Current;
                var v0 = _settings.DebugRowValue("Foil intensity");
                yield return Move(GamepadButton.DpadRight);
                var v1 = _settings.DebugRowValue("Foil intensity");
                bool rebuilt = oldRow == null && PadFocus.Current != null && PadFocus.Current == _settings.DebugPadRow("Foil intensity");
                var keyAfter = PadFocus.DebugCurrentKey;
                float err = FrameError();
                yield return Move(GamepadButton.DpadLeft);
                var v2 = _settings.DebugRowValue("Foil intensity");
                yield return Move(GamepadButton.DpadLeft);
                var v3 = _settings.DebugRowValue("Foil intensity");
                yield return Move(GamepadButton.DpadRight);
                var v4 = _settings.DebugRowValue("Foil intensity");
                // A steps forward as a click does (and Left puts it back).
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                var vA = _settings.DebugRowValue("Foil intensity");
                yield return Move(GamepadButton.DpadLeft);
                var vBack = _settings.DebugRowValue("Foil intensity");
                // A volume (a slider row, far down: the focus scrolls it into view): 5% one way, then back.
                var volumeRow = _settings.DebugPadRow("Master volume");
                if (volumeRow != null) PadFocus.FocusOn(volumeRow);
                yield return Frames(3);
                var m0 = _settings.DebugRowValue("Master volume");
                bool full = m0 == "100%";
                yield return Move(full ? GamepadButton.DpadLeft : GamepadButton.DpadRight);
                var m1 = _settings.DebugRowValue("Master volume");
                yield return Move(full ? GamepadButton.DpadRight : GamepadButton.DpadLeft);
                var m2 = _settings.DebugRowValue("Master volume");
                var vol = PadFocus.DebugItemRect;
                Report($"4. Settings: starts on \"{first}\"; on \"{row}\" Right {v0} -> {v1}, Left -> {v2}, Left -> {v3}, Right -> {v4}; A -> {vA}, Left -> {vBack}; the row rebuilt with the focus on it ({rebuilt}, \"{keyAfter}\", frame off by {err:0.00} px); Master volume {m0} -> {m1} -> {m2} (row on screen at {vol})",
                    first == "Foils" && row == "Foil intensity" && v1 != v0 && v2 == v0 && v3 != v0 && v3 != v1 && v4 == v0 && vA == v1 && vBack == v0
                    && rebuilt && keyAfter == "Foil intensity" && err <= 1f && PadFocus.Border == 10f && m1 != m0 && m2 == m0 && PadFocus.DebugCurrentKey == "Master volume");
                _settings.Close();
            }

            // ---- 5. The mouse: moving it hides the frame; a drifting stick doesn't wake it; the d-pad brings it back ---------
            {
                PadFocus.DebugReset();
                _menu.Open();
                yield return Frames(4);
                yield return Engage();
                yield return Move(GamepadButton.DpadDown);
                yield return Move(GamepadButton.DpadDown);
                var key = PadFocus.DebugCurrentKey;
                bool shownBefore = PadFocus.DebugFrameRect != null;
                // The mouse moves 6 px while the stick sits past half tilt (it never rests).
                PadState(new GamepadState { leftStick = new Vector2(0, -0.8f) });
                Put(park + new Vector2(6, 0));
                yield return Frames(3);
                bool hidden = PadFocus.DebugFrameRect == null && !PadFocus.Driving && InputMode.Pointer;
                yield return new WaitForSecondsRealtime(0.5f);
                bool stayedHidden = PadFocus.DebugFrameRect == null && !PadFocus.Driving;
                PadState(new GamepadState());
                yield return Frames(3);
                yield return PadPress(GamepadButton.DpadDown);
                yield return Frames(2);
                var restored = PadFocus.DebugCurrentKey;
                bool shownAfter = PadFocus.DebugFrameRect != null && !InputMode.Pointer;
                Report($"5. mouse: on \"{key}\" ({shownBefore}) a 6 px move hides the frame ({hidden}); a stick held past half tilt since doesn't bring it back ({stayedHidden}); the d-pad does, on \"{restored}\" ({shownAfter}), without moving",
                    shownBefore && hidden && stayedHidden && restored == key && shownAfter && key.Length > 0);
            }

            // ---- 6. The Switch style button (L3), held (JAK-116: a click does nothing), flips both ways; the hints follow -------
            {
                // Held until the style changes (at most 2 s; the switch needs 0.6 s), then let go.
                IEnumerator HoldSwitch()
                {
                    var was = PadSettings.Style;
                    PadState(new GamepadState().WithButton(GamepadButton.LeftStick));
                    float until = Time.realtimeSinceStartup + 2f;
                    while (PadSettings.Style == was && Time.realtimeSinceStartup < until) yield return null;
                    PadState(new GamepadState());
                    yield return Frames(3);
                }
                PadSettings.Style = PadStyle.Cursor;
                yield return Frames(3);
                ClickTargets.Invalidate();
                var replaysAt = ClickTargets.Find().Where(t => t.Rect.IsChildOf(_menu.Root) && t.Rect.GetComponentInChildren<Text>()?.text == "REPLAYS")
                    .Select(t => t.Center + new Vector2(25, -8)).FirstOrDefault();
                _controller.DebugMoveTo(replaysAt);
                yield return Frames(3);
                var cursorLegend = ControllerSupport.DebugLegend;
                yield return HoldSwitch();
                var style1 = PadSettings.Style;
                var key1 = PadFocus.DebugCurrentKey;
                var legend1 = ControllerSupport.DebugLegend;
                bool frame1 = PadFocus.DebugFrameRect != null && !ControllerSupport.DebugCursorShown;
                yield return Move(GamepadButton.DpadDown);
                var key2 = PadFocus.DebugCurrentKey;
                var at2 = PadFocus.DebugItemRect?.center ?? Vector2.zero;
                yield return HoldSwitch();
                var style2 = PadSettings.Style;
                var legend2 = ControllerSupport.DebugLegend;
                bool pointerBack = ControllerSupport.DebugCursorShown && PadFocus.DebugFrameRect == null && Vector2.Distance(_controller.CursorPosition, at2) < 1.5f;
                Report($"6. L3 held: Cursor -> {style1} with the frame on \"{key1}\" (nearest the pointer; {frame1}), hints \"{legend1}\"; -> {style2} with the pointer on \"{key2}\" ({pointerBack}), hints \"{legend2}\" (were \"{cursorLegend}\")",
                    style1 == PadStyle.Highlight && key1 == "menu.Replays" && frame1 && legend1 == ControllerBindings.HighlightLegend() && legend1 != cursorLegend
                    && style2 == PadStyle.Cursor && pointerBack && legend2 == cursorLegend && cursorLegend.Contains("D-pad  jump") && key2 != key1 && key2.Length > 0);
            }

            // ---- 7. The hints' button names per family ---------------------------------------------------------------------
            {
                PadSettings.Style = PadStyle.Highlight;
                yield return Engage();
                var seen = new List<string>();
                bool ok = true;
                foreach (var (names, south, east, l1) in new[] { (PadNames.Xbox, "A", "B", "LB"), (PadNames.PlayStation, "Cross", "Circle", "L1"), (PadNames.Nintendo, "B", "A", "L") })
                {
                    PadSettings.Names = names;
                    yield return Frames(3);
                    var line = ControllerSupport.DebugLegend;
                    seen.Add($"{names}: \"{line}\"");
                    ok &= line.StartsWith($"{south}  choose  ·  {east}  back") && line.Contains($"{l1} / ") && line.Contains("L3  cursor style")
                          && ControllerBindings.Label(PadAction.PagePrev) == l1;
                }
                PadSettings.Names = PadNames.Auto;
                yield return Frames(3);
                var auto = ControllerSupport.DebugLegend;
                bool autoOk = PadSettings.Family == PadFamily.Xbox && auto.StartsWith("A  choose")
                              && PadSettings.FamilyOf("DualSenseGamepadHID", "DualSense Wireless Controller") == PadFamily.PlayStation
                              && PadSettings.FamilyOf("DualShock4GamepadHID") == PadFamily.PlayStation
                              && PadSettings.FamilyOf("SwitchProControllerHID", "Pro Controller") == PadFamily.Nintendo
                              && PadSettings.FamilyOf("XInputControllerWindows", "Xbox Controller") == PadFamily.Xbox
                              && PadSettings.FamilyOf("Gamepad", null) == PadFamily.Xbox;
                Report($"7. hints per family: {string.Join("; ", seen)}; Auto on the test pad: \"{auto}\" ({autoOk})", ok && autoOk);
            }
            _menu.Close();

            // ---- The test panel -----------------------------------------------------------------------------------------
            var panel = BuildPadTestPanel();
            _padTestRoot = panel.Root;
            _padTestKind = PadKind.Frame;
            PadFocus.DebugReset();
            yield return Frames(4);
            yield return Engage();
            IEnumerator FocusOn(RectTransform rt)
            {
                PadFocus.FocusOn(rt);
                yield return Frames(2);
            }

            // ---- 8. Hold repeat: 0.40 s, then 10 a second; 20 a second after 1.2 s in a list of 40 or more -------------------
            {
                // Moves made by time e after the press: the press, then one at 0.40 s and every 0.10 s (0.05 s from 1.2 s in a long list).
                int Expected(float e, bool longList)
                {
                    if (e < 0) return 0;
                    int n = 1;
                    float t = 0.40f; // the spec's numbers, not PadFocus's own constants
                    while (t <= e + 1e-4f) { n++; t += longList && t >= 1.2f - 1e-4f ? 0.05f : 0.10f; }
                    return n;
                }
                var notes = new List<string>();
                bool ok = true;
                foreach (var (list, longList, samples) in new[] { (panel.Long, true, new[] { 0.30f, 1.00f, 2.00f }), (panel.Mid, false, new[] { 0.30f, 2.00f }) })
                {
                    yield return FocusOn(list[0]);
                    int m0 = PadFocus.DebugMoves;
                    PadState(new GamepadState().WithButton(GamepadButton.DpadDown));
                    for (int i = 0; i < 10 && PadFocus.DebugMoves == m0; i++) yield return null;
                    float t0 = PadFocus.DebugHoldStart;
                    foreach (var at in samples)
                    {
                        while (Time.unscaledTime - t0 < at) yield return null;
                        float e = Time.unscaledTime - t0;
                        int got = PadFocus.DebugMoves - m0;
                        int lo = Expected(e - 0.02f, longList), hi = Expected(e + 0.02f, longList);
                        notes.Add($"{(longList ? "60 rows" : "30 rows")} at {e:0.000} s: {got} (expected {lo}{(hi != lo ? "-" + hi : "")})");
                        ok &= got >= lo && got <= hi;
                    }
                    PadState(new GamepadState());
                    yield return Frames(3);
                }
                Report($"8. hold repeat: {string.Join("; ", notes)}", ok);
            }

            // ---- 9. Edges stop; only a small zone that wraps wraps, and only on a fresh press ---------------------------------
            {
                yield return FocusOn(panel.Short[4]);
                yield return Move(GamepadButton.DpadDown);
                var wrapped = PadFocus.DebugCurrentKey;
                yield return FocusOn(panel.Short[2]);
                PadState(new GamepadState().WithButton(GamepadButton.DpadDown));
                yield return new WaitForSecondsRealtime(1.2f);
                PadState(new GamepadState());
                yield return Frames(3);
                var held = PadFocus.DebugCurrentKey;
                yield return FocusOn(panel.Ten[9]);
                yield return Move(GamepadButton.DpadDown);
                var tenFresh = PadFocus.DebugCurrentKey;
                yield return FocusOn(panel.Ten[6]);
                PadState(new GamepadState().WithButton(GamepadButton.DpadDown));
                yield return new WaitForSecondsRealtime(1.0f);
                PadState(new GamepadState());
                yield return Frames(3);
                var tenHeld = PadFocus.DebugCurrentKey;
                Report($"9. edges: a fresh Down on the last of 5 wraps to \"{wrapped}\"; held from s2 it stops on \"{held}\"; 10 items never wrap (fresh: \"{tenFresh}\", held from t6: \"{tenHeld}\")",
                    wrapped == "s0" && held == "s4" && tenFresh == "t9" && tenHeld == "t9");
            }

            // ---- 10. Narrowing: a refused item is never focused --------------------------------------------------------------
            {
                panel.Narrow = true;
                yield return FocusOn(panel.Grid[3]);
                yield return Move(GamepadButton.DpadRight);
                var right = PadFocus.DebugCurrentKey;
                yield return FocusOn(panel.Grid[1]);
                yield return Move(GamepadButton.DpadDown);
                var down = PadFocus.DebugCurrentKey;
                yield return FocusOn(panel.Grid[4]);
                var direct = PadFocus.DebugCurrentKey;
                var listed = PadFocus.DebugKeys();
                panel.Narrow = false;
                yield return FocusOn(panel.Grid[3]);
                yield return Move(GamepadButton.DpadRight);
                var open = PadFocus.DebugCurrentKey;
                Report($"10. narrowing: with the centre refused, Right from g3 lands on \"{right}\", Down from g1 on \"{down}\", focusing it stays on \"{direct}\", the items exclude it ({!listed.Contains("g4")}); allowed again, Right from g3 is \"{open}\"",
                    right == "g5" && down == "g7" && direct == "g7" && !listed.Contains("g4") && open == "g4");
            }

            // ---- 11. Zone links: Down past the grid follows its link to the long list, not the decoy below ------------------
            {
                yield return FocusOn(panel.Grid[7]);
                yield return Move(GamepadButton.DpadDown);
                var linked = PadFocus.DebugCurrentKey;
                Report($"11. zone link: Down from g7 goes to \"{linked}\" (the grid's link, the long list), not the decoy straight below",
                    linked.StartsWith("L") && linked != "decoy");
            }

            // ---- 12. Auto-scroll: a listed row out of view comes fully into view; a found list scrolls on past its last row ----
            {
                panel.LongView.GetComponent<ScrollRect>().content.anchoredPosition = Vector2.zero; // the long list back at its top
                yield return Frames(2);
                var longView = ScreenRectOf(panel.LongView);
                var l20Before = ScreenRectOf(panel.Long[20]);
                yield return FocusOn(panel.Long[20]);
                var l20 = ScreenRectOf(panel.Long[20]);
                bool inView = l20.yMin >= longView.yMin - 0.5f && l20.yMax <= longView.yMax + 0.5f && PadFocus.DebugCurrentKey == "L20";
                // The found list: at its top, D4 is the last row shown and D5 is out of view; Down reaches D5 and shows it.
                yield return FocusOn(panel.Disc[4]);
                panel.DiscContent.anchoredPosition = Vector2.zero;
                yield return Frames(2);
                var discView = ScreenRectOf(panel.DiscView);
                bool d5Hidden = !discView.Contains(Centre(panel.Disc[5]));
                bool onD4 = PadFocus.Current == panel.Disc[4];
                yield return Move(GamepadButton.DpadDown);
                var d5 = ScreenRectOf(panel.Disc[5]);
                bool d5Shown = PadFocus.Current == panel.Disc[5] && d5.yMin >= discView.yMin - 0.5f && d5.yMax <= discView.yMax + 0.5f;
                Report($"12. auto-scroll: L20 ({l20Before.yMax:0} -> {l20.yMin:0}..{l20.yMax:0} in {longView.yMin:0}..{longView.yMax:0}) in view ({inView}); in the found list Down from D4 ({onD4}) reaches D5, out of view before ({d5Hidden}), fully in view now ({d5Shown}: {d5.yMin:0}..{d5.yMax:0})",
                    inView && !longView.Overlaps(l20Before) && onD4 && d5Hidden && d5Shown);
            }

            // ---- 13. A rebuilt screen keeps the focus on the same item (by key) -----------------------------------------------
            {
                yield return FocusOn(panel.Grid[5]);
                var before = panel.Grid[5];
                var beforeAt = Centre(before);
                panel.Rebuild();
                yield return Frames(3);
                var key = PadFocus.DebugCurrentKey;
                bool newObject = before == null && PadFocus.Current == panel.Grid[5] && panel.Grid[5] != null;
                bool movedOn = panel.Grid[5] != null && Vector2.Distance(Centre(panel.Grid[5]), beforeAt) > 20f;
                float err = FrameError();
                Report($"13. rebuild: the grid made again with every button one cell on (rebuild {panel.GridRebuilds}, g5 moved: {movedOn}), the focus stays on \"{key}\" on the new object ({newObject}), frame off by {err:0.00} px",
                    key == "g5" && newObject && movedOn && err <= 1f && PadFocus.Border == 10f);
            }

            // ---- 14. A modal keeps the focus inside; closed, the focus goes back to what opened it ----------------------------
            {
                yield return FocusOn(panel.Open);
                var openKey = PadFocus.DebugCurrentKey;
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                var inside = new List<string> { PadFocus.DebugCurrentKey };
                foreach (var dir in new[] { GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadUp, GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadDown })
                {
                    yield return Move(dir);
                    inside.Add(PadFocus.DebugCurrentKey);
                }
                bool trapped = panel.Modal != null && inside.All(k => k.StartsWith("keep@") || k.StartsWith("close@")) && inside.Any(k => k.StartsWith("close@"));
                for (int i = 0; i < 3 && !PadFocus.DebugCurrentKey.StartsWith("close@"); i++) yield return Move(GamepadButton.DpadRight);
                yield return PadPress(GamepadButton.South);
                yield return Frames(4);
                var after = PadFocus.DebugCurrentKey;
                Report($"14. modal: A on \"{openKey}\" opens it; moves stay inside ({string.Join(", ", inside)}); closed, the focus is back on \"{after}\"",
                    openKey.StartsWith("open@") && trapped && panel.Modal == null && after == openKey);
            }

            // ---- 15. The marker: the gold diamond at the item's lower right corner within 0.2 s; off, not shown ---------------
            {
                _padTestKind = PadKind.FrameMarker;
                yield return FocusOn(panel.Grid[0]);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return PadPress(GamepadButton.DpadRight); // 6 frames, then 0.2 s from the move at most
                float waited = 0;
                while (waited < 0.2f - 6f / 60f) { yield return null; waited += Time.unscaledDeltaTime; }
                var key = PadFocus.DebugCurrentKey;
                var marker = PadFocus.DebugMarkerCenter;
                var item = PadFocus.DebugItemRect;
                var corner = item is Rect r ? new Vector2(r.xMax, r.yMin) : Vector2.zero;
                float off = marker is Vector2 m ? Vector2.Distance(m, corner) : float.MaxValue;
                _padTestKind = PadKind.Frame;
                yield return Frames(3);
                bool hiddenOff = PadFocus.DebugMarkerCenter == null && PadFocus.DebugFrameRect != null;
                Report($"15. marker: after a move to \"{key}\" the diamond is {off:0.00} px from the item's lower right corner {corner}; with the marker off it isn't shown ({hiddenOff})",
                    key == "g1" && off <= 2f && hiddenOff);
            }

            // ---- 34. Reduced motion: the frame doesn't pulse and the marker jumps --------------------------------------------
            {
                FxSettings.ReducedMotionOverride = true;
                _padTestKind = PadKind.FrameMarker;
                yield return FocusOn(panel.Grid[0]);
                float lo = 1, hi = 0;
                for (float t = 0; t < 0.7f; t += Time.unscaledDeltaTime) { lo = Mathf.Min(lo, PadFocus.DebugFrameAlpha); hi = Mathf.Max(hi, PadFocus.DebugFrameAlpha); yield return null; }
                PadState(new GamepadState().WithButton(GamepadButton.DpadRight));
                yield return Frames(2); // the move's frame, then one drawn
                var marker = PadFocus.DebugMarkerCenter;
                var item = PadFocus.DebugItemRect;
                float off = marker is Vector2 m && item is Rect r ? Vector2.Distance(m, new Vector2(r.xMax, r.yMin)) : float.MaxValue;
                PadState(new GamepadState());
                yield return Frames(3);
                FxSettings.ReducedMotionOverride = null;
                float plo = 1, phi = 0;
                for (float t = 0; t < 1.3f; t += Time.unscaledDeltaTime) { plo = Mathf.Min(plo, PadFocus.DebugFrameAlpha); phi = Mathf.Max(phi, PadFocus.DebugFrameAlpha); yield return null; }
                _padTestKind = PadKind.Frame;
                Report($"34. reduced motion: the frame's alpha stays {lo:0.00}..{hi:0.00} (without it {plo:0.00}..{phi:0.00}); the marker is {off:0.00} px from its corner one drawn frame after the move",
                    lo >= 0.999f && hi <= 1.001f && plo < 0.8f && phi > 0.95f && off <= 2f);
            }

            // ---- 16. The UI's selection: A presses only the framed item; the d-pad never moves a hidden selection --------------
            {
                var events = EventSystem.current;
                yield return FocusOn(panel.Target);
                panel.ArmedClicks = panel.TargetClicks = 0;
                events.SetSelectedGameObject(panel.Armed.gameObject); // as CampaignScenes.FocusPrimary selects the primary button
                PadState(new GamepadState().WithButton(GamepadButton.South));
                yield return Frames(3);
                PadState(new GamepadState());
                yield return Frames(4);
                int armed = panel.ArmedClicks, target = panel.TargetClicks;
                events.SetSelectedGameObject(panel.Armed.gameObject);
                PadState(new GamepadState().WithButton(GamepadButton.DpadRight));
                yield return Frames(3);
                PadState(new GamepadState());
                yield return Frames(3);
                var afterMove = events.currentSelectedGameObject;
                bool notMoved = afterMove == null || afterMove == panel.Armed.gameObject;
                // A text field being typed in keeps the selection.
                events.SetSelectedGameObject(panel.Field.gameObject);
                panel.Field.ActivateInputField();
                yield return Frames(3);
                yield return Move(GamepadButton.DpadDown);
                bool fieldKept = events.currentSelectedGameObject == panel.Field.gameObject;
                panel.Field.DeactivateInputField();
                events.SetSelectedGameObject(null);
                yield return Frames(2);
                // The keyboard in use: Enter presses the selected button as before.
                yield return Press(Key.LeftShift);
                bool keysTook = !PadFocus.Driving;
                events.SetSelectedGameObject(panel.Armed.gameObject);
                yield return Frames(2);
                yield return Press(Key.Enter);
                yield return Frames(2);
                int armedByEnter = panel.ArmedClicks - armed;
                events.SetSelectedGameObject(null);
                yield return Engage();
                // Two guards hold it (the UI's navigation off on a pad frame; the selection cleared while the pad drives): each alone.
                var alone = new List<string>();
                bool eachHolds = true;
                foreach (var (name, off) in new (string, Action<bool>)[] { ("the navigation block alone", v => PadFocus.DebugNoClearSelection = v), ("the selection clearing alone", v => PadFocus.DebugNoBlockNav = v) })
                {
                    off(true);
                    yield return FocusOn(panel.Target);
                    panel.ArmedClicks = panel.TargetClicks = 0;
                    events.SetSelectedGameObject(panel.Armed.gameObject);
                    PadState(new GamepadState().WithButton(GamepadButton.South));
                    yield return Frames(3);
                    PadState(new GamepadState());
                    yield return Frames(4);
                    events.SetSelectedGameObject(panel.Armed.gameObject);
                    yield return Move(GamepadButton.DpadRight);
                    var sel = events.currentSelectedGameObject;
                    bool held = panel.TargetClicks == 1 && panel.ArmedClicks == 0 && (sel == null || sel == panel.Armed.gameObject);
                    alone.Add($"{name}: target {panel.TargetClicks}, armed {panel.ArmedClicks}, selection on {(sel != null ? sel.name : "nothing")} ({held})");
                    eachHolds &= held;
                    off(false);
                    events.SetSelectedGameObject(null);
                }
                Report($"16. selection (two guards hold it): with \"armed\" selected, A pressed the framed \"target\" {target} time(s) and \"armed\" {armed}; the d-pad left the selection on {(afterMove != null ? afterMove.name : "nothing")}; a text field kept it ({fieldKept}); with the keyboard in use ({keysTook}) Enter pressed the selected button {armedByEnter} time(s); {string.Join("; ", alone)}",
                    target == 1 && armed == 0 && notMoved && fieldKept && keysTook && armedByEnter == 1 && eachHolds);
            }

            // ---- 100 to 104. The marker (JAK-97): the white double frame, its contrast and pixels, lists, neutral zones -------
            yield return PadMarkerPanelRows(new PadMarkerKit
            {
                Report = Report, Frames = Frames, FocusOn = FocusOn, Shot = Shot, Kind = kind => _padTestKind = kind,
                Gold = panel.Gold, Dark = panel.Grid[1], Root = panel.Root, Row = panel.Short[1],
            });
            PadMarkerMatRow(Report);

            // ---- Screenshots of the panel: frame and marker on a bright surface and on a dark one -----------------------------
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1.2f);
            _padTestKind = PadKind.FrameMarker;
            yield return FocusOn(panel.Gold);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("panel-marker-bright-1920x1080");
            yield return FocusOn(panel.Grid[1]);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("panel-marker-dark-1920x1080");
            _padTestRoot = null;
            Destroy(panel.Root.parent.gameObject);
            PadFocus.Clear(panel.Root);
            yield return Frames(3);

        editorRow17:
            // ---- 17. The deck editor is covered by the Highlight style since C3: the frame and the marker, its own hints ----------
            // (Before C3 it was the fallback screen: the pointer, Snap and "Pointer used here". The Cursor style's Snap in the
            // editor is row 94 now.)
            {
                PadSettings.Style = PadStyle.Highlight;
                PadFocus.DebugReset();
                if (_menu.IsOpen) _menu.Close();
                var deck = _allDecks.FirstOrDefault() ?? "";
                _editor.Open(deck);
                yield return new WaitForSecondsRealtime(1.0f);
                yield return Engage();
                yield return Frames(2);
                var legend = ControllerSupport.DebugLegend;
                bool covered = PadFocus.Owns && PadFocus.Driving && PadFocus.DebugScreenKind == PadKind.FrameMarker && PadFocus.DebugFrameRect != null
                               && PadFocus.DebugMarkerCenter != null && !ControllerSupport.DebugCursorShown;
                Report($"17. the deck editor (\"{PadFocus.DebugScreenId}\") is covered by the Highlight style ({covered}: the frame and the marker on \"{PadFocus.DebugCurrentKey}\", no pointer), the hints are its own \"{(legend.Length > 60 ? legend.Substring(0, 60) + "..." : legend)}\"",
                    PadFocus.DebugScreenId == "editor" && covered && PadFocus.DebugCurrentKey.StartsWith("r:") && legend.StartsWith("A  add  ·  X  add to Side"));
                _editor.Close();
                yield return new WaitForSecondsRealtime(0.5f);
                if (_menu.IsOpen) _menu.Close();
            }
            if (PadEditorOnly) goto editorRows;

        boardRows:
            // =========================================== The duel board (C2): rows 49 to 73 ===========================================
            {
                var mouseAt2 = park;
                var kit = new PadBoardKit
                {
                    Report = Report, Frames = Frames, Press = PadPress, State = PadState, Engage = Engage, FrameError = FrameError, ExpectSnap = ExpectSnap,
                    CanvasScale = CanvasScale, RestoreWindow = RestoreWindow, Pad = pad, Park = park, Folder = folder,
                    Mouse = (at, left) => { InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = at - mouseAt2 }.WithButton(MouseButton.Left, left)); mouseAt2 = at; },
                };
                yield return PadBoardRows(kit);
                Put(park);
                yield return Frames(3);
                PadSettings.Style = PadStyle.Highlight;
            }
            if (PadRowsArg == "board") goto partRows;

            // =========================================== Milestone 2: the screens ===========================================
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            var starter = profile.Deck;
            foreach (var slug in new[] { "aster-burn", "bramble-gate" })
            {
                var d = _library.Load(starter);
                d.Name = slug;
                d.Campaign = true;
                _library.Save(d);
            }
            _library.Refresh();
            profile.Deck = starter;
            profile.LibraryOpen = true;
            _campaign.Save();
            PadSettings.Style = PadStyle.Highlight;
            if (_menu.IsOpen) _menu.Close();
            RectTransform? TargetIn(RectTransform root, Func<RectTransform, bool> which)
            {
                ClickTargets.Invalidate();
                foreach (var t in ClickTargets.Find()) if (t.Rect.IsChildOf(root) && which(t.Rect)) return t.Rect;
                return null;
            }
            string LabelOf(RectTransform rt) => rt.GetComponentInChildren<Text>()?.text ?? "";
            // A found item's key without its zone ("detail:>@17,-7" is ">@17,-7").
            string Bare(string key) => key.IndexOf(':') is int at && at >= 0 && at < key.IndexOf('@') ? key.Substring(at + 1) : key;
            IEnumerator Stick(Vector2 tilt, int frames)
            {
                PadState(new GamepadState { leftStick = tilt });
                yield return Frames(frames);
                PadState(new GamepadState());
                yield return Frames(3);
            }

            // ---- 21. Campaign: the focus starts on the next-up Duel ------------------------------------------------------------
            {
                PadFocus.DebugReset();
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                for (int i = 0; i < 60 && _storyScreen.IsOpen; i++) { _storyScreen.DebugFinish(); yield return null; }
                yield return Engage();
                var want = _campaignScreen.DebugNextUpDuel;
                bool on = want != null && PadFocus.Current == want;
                Report($"21. campaign: the first press puts the frame on \"{PadFocus.DebugCurrentKey}\" (screen \"{PadFocus.DebugScreenId}\"), the next-up Duel ({on}; it is red: {want != null && want.GetComponent<Button>().targetGraphic.color == UiTheme.Current.Primary})",
                    on && PadFocus.DebugScreenId == "campaign" && PadFocus.DebugFrameRect != null);
            }

            // ---- 22. Campaign: the focus survives the screen redrawing itself (YOUR DECK's > steps the deck) --------------------
            {
                var next = _campaignScreen.DebugDeckNext;
                if (next != null) PadFocus.FocusOn(next);
                yield return Frames(2);
                var key0 = PadFocus.DebugCurrentKey;
                var deck0 = profile.Deck;
                yield return PadPress(GamepadButton.South);
                yield return Frames(4);
                var next1 = _campaignScreen.DebugDeckNext;
                bool redrawn = next == null && next1 != null; // the old arrow went with the redraw
                Report($"22. campaign redraw: A on \"{key0}\" steps the deck ({deck0} -> {profile.Deck}); the detail redrawn ({redrawn}), the focus is still \"{PadFocus.DebugCurrentKey}\" on the new arrow ({PadFocus.Current == next1})",
                    Bare(key0).StartsWith(">@") && profile.Deck != deck0 && redrawn && PadFocus.Current == next1 && PadFocus.DebugCurrentKey == key0);
            }

            // ---- 23. Campaign: LB / RB switch the district tabs ------------------------------------------------------------------
            {
                var d0 = _campaignScreen.DebugDistrict;
                yield return PadPress(GamepadButton.RightShoulder);
                yield return Frames(3);
                var d1 = _campaignScreen.DebugDistrict;
                yield return PadPress(GamepadButton.LeftShoulder);
                yield return Frames(3);
                var d2 = _campaignScreen.DebugDistrict;
                Report($"23. campaign tabs: RB {d0} -> {d1}, LB -> {d2}", d0 == "circuits" && d1 == "library" && d2 == "circuits");
            }

            // ---- 25. A Picker: the stick steps it, the focus stays in it, closing goes back to its box --------------------------
            {
                var box = _campaignScreen.DebugDeckBox;
                if (box != null) PadFocus.FocusOn(box);
                yield return Frames(2);
                var boxKey = PadFocus.DebugCurrentKey;
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                bool opened = Picker.AnyOpen;
                var c0 = Picker.DebugCursor;
                yield return Stick(new Vector2(0, -0.9f), 3);
                var c1 = Picker.DebugCursor;
                yield return Stick(new Vector2(0, 0.9f), 3);
                var c2 = Picker.DebugCursor;
                // Trapped: the d-pad and the stick sideways move nothing under it, no pointer and no second frame show.
                yield return PadPress(GamepadButton.DpadRight);
                yield return Stick(new Vector2(0.9f, 0), 3);
                bool trapped = Picker.AnyOpen && PadFocus.DebugScreenId == "picker" && !ControllerSupport.DebugCursorShown && PadFocus.DebugFrameRect == null && profile.Deck != "";
                yield return PadPress(GamepadButton.East);
                yield return Frames(4);
                bool back = !Picker.AnyOpen && PadFocus.Current == _campaignScreen.DebugDeckBox && PadFocus.DebugCurrentKey == boxKey;
                Report($"25. Picker (kind Own): A on \"{boxKey}\" opens it ({opened}); the stick steps its cursor \"{c0}\" -> \"{c1}\" -> \"{c2}\"; trapped ({trapped}); B closes it and the focus is back on its box ({back}: \"{PadFocus.DebugCurrentKey}\")",
                    opened && c1 != c0 && c2 == c0 && trapped && back && Bare(boxKey).StartsWith("SelectBox@"));
            }

            // ---- 26. The Tag Cup partner's deck stepper: Left / Right on its arrows step it -------------------------------------
            {
                int cup = Enumerable.Range(0, _campaign.Circuits.TagCups.Count).DefaultIfEmpty(-1).First();
                RectTransform? arrow = null;
                if (cup >= 0)
                    foreach (var partner in _campaign.TagPartnerChoices())
                    {
                        profile.TagPartner = partner.Id;
                        _campaignScreen.DebugShowTagCup(cup);
                        yield return Frames(2);
                        if (_campaignScreen.DebugPartnerArrows.next is RectTransform n) { arrow = n; break; }
                    }
                bool found = arrow != null; // (the arrow object goes with the redraw a step makes)
                if (arrow != null) PadFocus.FocusOn(arrow);
                yield return Frames(2);
                var deck0 = _campaignScreen.DebugPartnerDeck;
                yield return Move(GamepadButton.DpadRight);
                var deck1 = _campaignScreen.DebugPartnerDeck;
                var key1 = PadFocus.DebugCurrentKey;
                yield return Move(GamepadButton.DpadLeft);
                var deck2 = _campaignScreen.DebugPartnerDeck;
                Report($"26. partner deck: with the focus on its arrow (cup {cup}, {profile.TagPartner}) Right steps {deck0} -> {deck1} (focus \"{key1}\"), Left back to {deck2}",
                    found && deck1 != deck0 && deck2 == deck0 && Bare(key1).StartsWith(">@"));
                _campaignScreen.Close();
            }

            // ---- 24. Versus: starts on Duel!, the deck arrows are reachable, the focus stays on > across the rebuild -------------
            {
                _versusDeck = null;
                ShowVersus(0, 0);
                yield return new WaitForSecondsRealtime(0.4f);
                if (_scenes.Buttons.TryGetValue("Close scouting", out var closeIt)) closeIt();
                yield return Frames(4);
                var start = PadFocus.DebugCurrentKey;
                var seen = new List<string> { start };
                foreach (var dir in new[] { GamepadButton.DpadUp, GamepadButton.DpadLeft, GamepadButton.DpadLeft, GamepadButton.DpadUp, GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadLeft, GamepadButton.DpadDown })
                {
                    yield return Move(dir);
                    seen.Add(PadFocus.DebugCurrentKey);
                }
                bool reached = seen.Any(k => Bare(k).StartsWith(">@")) && seen.Any(k => Bare(k).StartsWith("<@"));
                var scenesRoot = _scenes.ScreenRoot!;
                var arrow = TargetIn(scenesRoot, rt => LabelOf(rt) == ">");
                if (arrow != null) PadFocus.FocusOn(arrow);
                yield return Frames(2);
                var keyA = PadFocus.DebugCurrentKey;
                var deck0 = (_versusDeck ?? "");
                yield return PadPress(GamepadButton.South);
                yield return Frames(5);
                bool rebuilt = arrow == null && PadFocus.Current != null;
                Report($"24. versus: starts on \"{start}\"; moves reach {string.Join(", ", seen.Distinct())}; A on \"{keyA}\" steps the deck (\"{deck0}\" -> \"{(_versusDeck ?? "")}\"), the screen rebuilt ({rebuilt}), the focus still \"{PadFocus.DebugCurrentKey}\"",
                    Bare(start).StartsWith("Duel!@") && reached && Bare(keyA).StartsWith(">@") && rebuilt && PadFocus.DebugCurrentKey == keyA && (_versusDeck ?? "") != deck0);
                _scenes.Close();
            }

            // ---- 27. A story scene: A shows the next line, once a press ----------------------------------------------------------
            {
                var scene = _story.Scenes.First(sc => sc.Lines.Count >= 4);
                _storyScreen.Play(new[] { scene }, profile, null, () => { });
                yield return new WaitForSecondsRealtime(4.0f); // the first line typed out
                int n0 = _storyScreen.LinesShown;
                var storyId = PadFocus.DebugScreenId;
                bool own = storyId == "story";
                // A press: the next line (it starts typing). A second press at once: that line typed out, not a line further.
                // (A click under the press as well would do a second step each time: two lines.)
                yield return PadPress(GamepadButton.South);
                int n1 = _storyScreen.LinesShown;
                yield return PadPress(GamepadButton.South);
                int n2 = _storyScreen.LinesShown;
                bool noFrame = PadFocus.DebugFrameRect == null;
                // Its Skip button is B (nothing on the scene but the scene and Skip takes a click).
                yield return PadPress(GamepadButton.East);
                yield return Frames(3);
                bool skipped = !_storyScreen.IsOpen;
                Report($"27. story (kind Own): on \"{storyId}\" A took the scene from line {n0} to {n1}, a second press at once finished typing it ({n2}); no frame ({noFrame}); B is its Skip (closed: {skipped})",
                    own && n1 == n0 + 1 && n2 == n1 && noFrame && skipped);
                if (_storyScreen.IsOpen) _storyScreen.DebugFinish();
                yield return Frames(3);
            }

            // ---- 28. A results ceremony: A finishes it (and clicks nothing), then the primary button has the focus ----------------
            {
                CampaignScenes.DebugSkipCeremony = false;
                int clicks = 0;
                var r = new CampaignScenes.Results { Won = true, Headline = "YOU WIN", TotalDp = 120, Tier = RewardTier.Win, Cards = new List<UnlockCard>() };
                r.Earnings.Add(("Win", 120));
                _scenes.ShowResults(r, () => clicks++, () => clicks++, () => clicks++);
                yield return Frames(3);
                bool running = _scenes.CeremonyRunning;
                yield return PadPress(GamepadButton.South);
                yield return Frames(6);
                bool done = !_scenes.CeremonyRunning;
                var key = PadFocus.DebugCurrentKey;
                CampaignScenes.DebugSkipCeremony = true;
                Report($"28. results: the count-up running ({running}) A finishes it ({done}) and clicks nothing ({clicks}); the focus then is \"{key}\" (the primary \"{_scenes.DebugPrimary}\")",
                    running && done && clicks == 0 && Bare(key).StartsWith(_scenes.DebugPrimary + "@") && PadFocus.DebugFrameRect != null);
                _scenes.Close();
            }

            // ---- 29. The shop: its list's edge hands the frame out to the buttons around it and back; the stick steps the list ----
            {
                _shop.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Move(GamepadButton.DpadDown); // the list's highlight shows
                var h0 = _shop.DebugSelected?.Info.Name;
                yield return Stick(new Vector2(0, -0.9f), 3);
                var h1 = _shop.DebugSelected?.Info.Name;
                int presses = 0;
                for (; presses < 30 && !PadFocus.DebugListOut; presses++) yield return Move(GamepadButton.DpadUp);
                bool outOn = PadFocus.DebugListOut && PadFocus.Current != null && PadFocus.DebugFrameRect != null;
                var outKey = PadFocus.DebugCurrentKey;
                var hiddenList = _shop.DebugRoot.GetComponentsInChildren<KeyFrame>().All(f => !f.Shown);
                var path = new List<string>();
                for (int i = 0; i < 6 && PadFocus.DebugListOut; i++) { yield return Move(GamepadButton.DpadDown); path.Add(PadFocus.DebugListOut ? PadFocus.DebugCurrentKey : "(the list)"); }
                bool backIn = !PadFocus.DebugListOut && PadFocus.DebugFrameRect == null;
                Report($"29. shop (kind {PadFocus.DebugScreenKind}): the stick steps the list ({h0} -> {h1}); {presses} presses up reach its edge and the frame goes out to \"{outKey}\" ({outOn}; the list's own frame hidden: {hiddenList}); Down: {string.Join(" -> ", path)} ({backIn})",
                    h0 != null && h1 != null && h0 != h1 && outOn && hiddenList && backIn);
            }

            // ---- 30. KeyConfirm: A on the list asks; the d-pad stays in the question; B cancels; nothing bought -------------------
            {
                int dp0 = profile.Dp;
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                bool asked = KeyConfirm.AnyOpen;
                var kind = PadFocus.DebugScreenKind;
                var set0 = _shop.DebugSelected?.Info.Name;
                yield return Move(GamepadButton.DpadUp);
                yield return Move(GamepadButton.DpadLeft);
                yield return Stick(new Vector2(0, -0.9f), 3);
                bool stayed = KeyConfirm.AnyOpen && !PadFocus.DebugListOut && _shop.DebugSelected?.Info.Name == set0; // nothing under it moved
                yield return PadPress(GamepadButton.East);
                yield return Frames(4);
                Report($"30. KeyConfirm over the shop (kind {kind}): A on the highlighted set asks ({asked}); the d-pad and the stick leave nothing and move nothing under it ({stayed}); B cancels ({!KeyConfirm.AnyOpen}); DP {dp0} -> {profile.Dp}",
                    asked && stayed && !KeyConfirm.AnyOpen && profile.Dp == dp0 && _shop.IsOpen && kind == PadKind.List);
                _shop.Close();
                yield return Frames(3);
            }

            // ---- 31. The Recipe Book: out of its list's top edge and back in; the stick steps it ------------------------------------
            {
                _recipeBook.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Move(GamepadButton.DpadDown);
                var r0 = _recipeBook.DebugSelectedKey;
                yield return Stick(new Vector2(0, -0.9f), 3);
                var r1 = _recipeBook.DebugSelectedKey;
                int presses = 0;
                for (; presses < 80 && !PadFocus.DebugListOut; presses++) yield return Move(GamepadButton.DpadUp);
                bool outOn = PadFocus.DebugListOut && PadFocus.DebugFrameRect != null;
                var outKey = PadFocus.DebugCurrentKey;
                var top = _recipeBook.DebugSelectedKey;
                var path = new List<string>();
                for (int i = 0; i < 6 && PadFocus.DebugListOut; i++) { yield return Move(GamepadButton.DpadDown); path.Add(PadFocus.DebugListOut ? PadFocus.DebugCurrentKey : "(the list)"); }
                bool backIn = !PadFocus.DebugListOut && _recipeBook.DebugSelectedKey == top;
                yield return Move(GamepadButton.DpadDown);
                bool steps = _recipeBook.DebugSelectedKey != top;
                yield return Move(GamepadButton.DpadUp);
                // Left on the first page: nothing to page to, an edge (the book reports it itself).
                yield return Move(GamepadButton.DpadLeft);
                bool leftOut = PadFocus.DebugListOut;
                Report($"31. Recipe Book (kind List): the stick steps it ({r0} -> {r1}); {presses} presses up reach the top ({top}) and the frame goes out to \"{outKey}\" ({outOn}); Down: {string.Join(" -> ", path)}, back in on the same row ({backIn}), then steps it ({steps}); Left on the first page goes out too ({leftOut})",
                    r1 != r0 && outOn && backIn && steps && leftOut);
                _recipeBook.Close();
                yield return Frames(3);
            }

            // ---- 32. A screen the style doesn't cover: the pointer, Snap, the hints. (Since C2 not the duel board; since C4c not the
            //      Replays list, which names itself: a test panel the resolver names as a Pointer screen, which no part will cover.) --
            {
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                if (_scenes.IsOpen) _scenes.Close();
                var pointerPanel = Ui.Overlay(transform, "PadPointerTest", 50);
                Ui.Image(pointerPanel, Ui.Hex("#0B0E15"));
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 3; col++)
                        Ui.BoxButton(pointerPanel, 360 + col * 480, 240 + row * 260, 300, 80, $"p32 {row}{col}", () => { }, TextRole.Label);
                _padTestRoot = pointerPanel;
                _padTestKind = PadKind.Pointer;
                yield return new WaitForSecondsRealtime(0.5f);
                var from = new Vector2(Screen.width * 0.4f, Screen.height * 0.5f);
                _controller.DebugMoveTo(from);
                yield return Frames(3);
                var expect = ExpectSnap(from, Vector2.down);
                yield return PadPress(GamepadButton.DpadDown);
                var got = _controller.CursorPosition;
                var legend = ControllerSupport.DebugLegend;
                Report($"32. fallback: on a Pointer screen (\"{PadFocus.DebugScreenId}\", {PadFocus.DebugScreenKind}) the pointer is used ({ControllerSupport.DebugCursorShown}), the d-pad jumps by Snap ({got} vs {expect}), the hints say \"{(legend.Length > 40 ? legend.Substring(0, 40) + "..." : legend)}\"",
                    PadFocus.DebugScreenId == "test" && PadFocus.DebugScreenKind == PadKind.Pointer && !PadFocus.Owns && ControllerSupport.DebugCursorShown && Vector2.Distance(got, expect) < 0.5f && legend.StartsWith("Pointer used here"));
                _padTestRoot = null;
                _padTestKind = PadKind.Frame;
                PadFocus.Clear(pointerPanel);
                Destroy(pointerPanel.parent.gameObject);
                yield return Frames(3);
            }

            // ---- 33. The menu over a duel: B goes back to it ------------------------------------------------------------------------
            {
                var midBefore = _menu.MidDuel;
                _menu.MidDuel = () => "Your duel is waiting."; // staged: the menu as it shows over a live campaign duel
                _menu.Open();
                yield return Frames(4);
                yield return Engage();
                bool over = _menu.OverDuel && PadFocus.DebugScreenId == "pause";
                yield return PadPress(GamepadButton.East);
                yield return Frames(3);
                bool closed = !_menu.IsOpen;
                _menu.MidDuel = midBefore;
                if (_menu.IsOpen) _menu.Close();
                _paused = true;
                UpdateControls();
                Report($"33. pause menu: over a duel (staged: {over}) B goes back to the duel ({closed})", over && closed);
            }

            // ---- 35. The right stick scrolls the list the focus is in (Settings' rows) -------------------------------------------
            {
                PadFocus.DebugReset();
                _settings.Open();
                yield return Frames(3);
                yield return Engage();
                var row = _settings.DebugPadRow("Foils");
                float y0 = row != null ? Centre(row).y : 0;
                PadState(new GamepadState { rightStick = new Vector2(0, -1f) });
                yield return new WaitForSecondsRealtime(0.4f);
                PadState(new GamepadState());
                yield return Frames(3);
                float y1 = row != null ? Centre(row).y : 0;
                bool hadRow = row != null; // (the row object goes with the rebuild A makes)
                var key = PadFocus.DebugCurrentKey;
                var view = row != null ? ScreenRectOf((RectTransform)row.parent.parent) : default;
                var frame = PadFocus.DebugFrameRect;
                float b = 10f * CanvasScale() + 1;
                bool inView = frame is Rect f && f.yMin >= view.yMin - b && f.yMax <= view.yMax + b;
                // A acts on the framed row: its value steps (and Left puts it back).
                var v0 = _settings.DebugRowValue(key);
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                var v1 = _settings.DebugRowValue(key);
                yield return Move(GamepadButton.DpadLeft);
                var v2 = _settings.DebugRowValue(key);
                Report($"35. right stick: held down 0.4 s on Settings, the rows scrolled {y1 - y0:0} px up; the focus followed into view to \"{key}\" (frame {frame} in the window {view}: {inView}); A acted on it ({v0} -> {v1}, Left back to {v2})",
                    hadRow && y1 - y0 > 100 && key != "Foils" && inView && v1 != v0 && v2 == v0);
                _settings.Close();
            }

            // ---- 36. A held across a screen change clicks nothing: choosing in a Picker with A held 10 frames -------------------
            {
                PadFocus.DebugReset();
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Engage();
                var box = _campaignScreen.DebugDeckBox;
                if (box != null) PadFocus.FocusOn(box);
                yield return Frames(2);
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                bool opened = Picker.AnyOpen;
                yield return Move(GamepadButton.DpadDown);
                var deck0 = profile.Deck;
                int reopened = 0;
                bool wasClosed = false;
                PadState(new GamepadState().WithButton(GamepadButton.South));
                for (int i = 0; i < 10; i++) { yield return null; if (!Picker.AnyOpen) wasClosed = true; else if (wasClosed) reopened++; }
                PadState(new GamepadState());
                for (int i = 0; i < 10; i++) { yield return null; if (!Picker.AnyOpen) wasClosed = true; else if (wasClosed) reopened++; }
                // Two guards: the held-A flag (ControllerSupport) and the block on a screen's first frame (PadFocus). Each alone:
                var alone = new List<string>();
                bool flagAlone = false, blockAlone = false;
                foreach (var which in new[] { "the held-A flag alone", "the new-screen block alone" })
                {
                    if (which.StartsWith("the held")) PadFocus.DebugNoEnterBlock = true; else ControllerSupport.DebugNoHeldFlag = true;
                    var b2 = _campaignScreen.DebugDeckBox;
                    if (b2 != null) PadFocus.FocusOn(b2);
                    yield return Frames(2);
                    yield return PadPress(GamepadButton.South);
                    yield return Frames(3);
                    yield return Move(GamepadButton.DpadDown);
                    int again = 0;
                    bool shut = false;
                    PadState(new GamepadState().WithButton(GamepadButton.South));
                    for (int i = 0; i < 10; i++) { yield return null; if (!Picker.AnyOpen) shut = true; else if (shut) again++; }
                    PadState(new GamepadState());
                    for (int i = 0; i < 10; i++) { yield return null; if (!Picker.AnyOpen) shut = true; else if (shut) again++; }
                    bool held = !Picker.AnyOpen && again == 0;
                    if (which.StartsWith("the held")) flagAlone = held; else blockAlone = held;
                    alone.Add($"{which}: {(held ? "holds" : $"does not hold (reopened on {again} frames)")}");
                    PadFocus.DebugNoEnterBlock = ControllerSupport.DebugNoHeldFlag = false;
                    if (Picker.AnyOpen) Picker.Close();
                    yield return Frames(3);
                }
                Report($"36. A held across a screen change (two guards): the Picker opened ({opened}) chose on the press ({deck0} -> {profile.Deck}); held 10 frames and let go, it stays closed ({!Picker.AnyOpen}; reopened on {reopened} frames); {string.Join("; ", alone)}",
                    opened && profile.Deck != deck0 && !Picker.AnyOpen && reopened == 0 && flagAlone);
            }

            // ---- 40. The mouse used, then A on an open Picker chooses on the first press -------------------------------------------
            {
                var box = _campaignScreen.DebugDeckBox;
                if (box != null) PadFocus.FocusOn(box);
                yield return Frames(2);
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                bool opened = Picker.AnyOpen;
                yield return Move(GamepadButton.DpadDown);
                Put(mouseAt + new Vector2(8, 0)); // the mouse takes over
                yield return Frames(3);
                bool mouseMode = !PadFocus.Driving;
                var deck0 = profile.Deck;
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                Report($"40. the mouse used ({mouseMode}), then A on the open Picker (kind Own) chooses on the first press ({deck0} -> {profile.Deck}; closed {!Picker.AnyOpen})",
                    opened && mouseMode && profile.Deck != deck0 && !Picker.AnyOpen);
                if (Picker.AnyOpen) Picker.Close();
                yield return Frames(3);
            }

            // ---- 37. Never neither, never both: exactly one of frame, diamond, mouse pointer ---------------------------------------
            {
                IEnumerator Drawn() { yield return new WaitForEndOfFrame(); }
                int Shown() => (PadFocus.DebugFrameRect != null ? 1 : 0) + (ControllerSupport.DebugCursorShown ? 1 : 0) + (UnityEngine.Cursor.visible ? 1 : 0);
                string What() => $"frame {PadFocus.DebugFrameRect != null}, diamond {ControllerSupport.DebugCursorShown}, mouse pointer {UnityEngine.Cursor.visible}";
                _campaignScreen.Close();
                _menu.Open();
                yield return Frames(3);
                yield return PadPress(GamepadButton.DpadDown);
                yield return Frames(2);
                var driving = What();
                bool one0 = Shown() == 1 && PadFocus.DebugFrameRect != null;
                yield return Press(Key.LeftShift);
                yield return Frames(2);
                var afterKey = What();
                bool one1 = Shown() == 1 && UnityEngine.Cursor.visible;
                yield return PadPress(GamepadButton.DpadDown);
                yield return Frames(2);
                bool one2 = Shown() == 1 && PadFocus.DebugFrameRect != null;
                // A slow drag: 1 px a frame for 10 px; every frame exactly one shows.
                bool every = true;
                var during = new List<int>();
                for (int i = 0; i < 10; i++) { Put(mouseAt + new Vector2(1, 0)); yield return Drawn(); during.Add(Shown()); every &= Shown() == 1; yield return null; }
                yield return Frames(2);
                var afterDrag = What();
                bool one3 = Shown() == 1 && UnityEngine.Cursor.visible;
                Report($"37. one at a time: driving ({driving}); after a key ({afterKey}); the pad again ({one2}); a 1 px a frame drag shows {string.Join("", during)} (one each frame: {every}), after it ({afterDrag})",
                    one0 && one1 && one2 && every && one3);
                _menu.Close();
            }

            // ---- 38. Keyboard Enter after the pad: the results' primary, which the screen selected for the keyboard ---------------
            {
                int primary = 0, other = 0;
                var r = new CampaignScenes.Results { Won = true, Headline = "YOU WIN", TotalDp = 120, Tier = RewardTier.Win, Cards = new List<UnlockCard>() };
                r.Earnings.Add(("Win", 120));
                _scenes.ShowResults(r, () => primary++, () => other++, () => other++);
                yield return Frames(4);
                yield return PadPress(GamepadButton.DpadUp);
                yield return Move(GamepadButton.DpadRight);
                bool padUsed = PadFocus.Driving;
                yield return Press(Key.Enter);
                yield return Frames(3);
                Report($"38. keyboard after the pad: on the results (the pad drove: {padUsed}) Enter pressed the primary \"{_scenes.DebugPrimary}\" {primary} time(s), the others {other}",
                    padUsed && primary == 1 && other == 0);
                if (_scenes.IsOpen) _scenes.Close();
                yield return Frames(3);
            }

            // ---- 39. The cost of a held direction: 2 s on the campaign screen and on Settings -----------------------------------------
            {
                var notes = new List<string>();
                bool ok = true;
                foreach (var where in new[] { "campaign", "settings" })
                {
                    PadFocus.DebugReset();
                    if (where == "campaign") _campaignScreen.Open(); else _settings.Open();
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Engage();
                    PadFocus.DebugResetCost();
                    int m0 = PadFocus.DebugMoves;
                    float worst = 0;
                    PadState(new GamepadState().WithButton(GamepadButton.DpadDown));
                    for (float t = 0; t < 2f; t += Time.unscaledDeltaTime) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                    PadState(new GamepadState());
                    yield return Frames(3);
                    int moves = PadFocus.DebugMoves - m0;
                    double avg = PadFocus.DebugTotalCostMs / Math.Max(1, PadFocus.DebugCostFrames);
                    notes.Add($"{where}: {moves} moves, PadFocus at most {PadFocus.DebugMaxCostMs:0.00} ms a frame (average {avg:0.000}), the longest frame {worst * 1000:0} ms");
                    // Limits: a frame under 50 ms (20 fps, the slowest a held repeat still steps once a frame at 20 a second);
                    // PadFocus's own share at most 15 ms in any frame (four normal runs peaked at 6.2, 9.1, 7.7 and 5.3 ms: under two
                    // thirds of it) and 1 ms on average.
                    ok &= worst <= 0.050f && PadFocus.DebugMaxCostMs <= 15 && avg <= 1;
                    if (where == "campaign") _campaignScreen.Close(); else _settings.Close();
                    yield return Frames(3);
                }
                Report($"39. cost: {string.Join("; ", notes)}", ok);
            }

            // ---- 41. Reachability tour: on each screen the frame covers, every click target is reached ----------------------------
            {
                var lines = new List<string>();
                bool all = true;
                // (The tour itself: DuelController.PadCheck.Tour, lifted out of this row for C4c's parts; the line is the same.)
                IEnumerator Tour(string name, RectTransform root, bool list, bool vertical, Func<RectTransform, string?> named)
                {
                    yield return PadTour(padKit, name, root, list, vertical, named);
                    lines.Add(padKit.TourLine);
                    all &= padKit.TourOk;
                }
                string? None(RectTransform _) => null;

                PadFocus.DebugReset();
                _menu.Open();
                yield return Frames(3);
                yield return Tour("menu", _menu.Root, false, false, None);
                _menu.Close();
                _settings.Open();
                yield return Frames(3);
                yield return Tour("settings", _settings.Root, false, true, None);
                // Inside its rows: Right then Left on the first section's rows step the value and put it back (checked); the
                // rest (presentation toggles, sound, window, buttons, reset, the pictures line) are assumed: the same code.
                var stepped = new List<string>();
                bool stepsOk = true;
                foreach (var rowName in new[] { "Foils", "Foil intensity", "Card tilt", "Card grades", "Prized moments", "Duel speed", "Chain prompts" })
                {
                    var rowRt = _settings.DebugPadRow(rowName);
                    if (rowRt != null) PadFocus.FocusOn(rowRt);
                    yield return Frames(2);
                    var v0 = _settings.DebugRowValue(rowName);
                    yield return Move(GamepadButton.DpadRight);
                    var v1 = _settings.DebugRowValue(rowName);
                    yield return Move(GamepadButton.DpadLeft);
                    var v2 = _settings.DebugRowValue(rowName);
                    bool okRow = v1 != v0 && v2 == v0;
                    stepsOk &= okRow;
                    stepped.Add($"{rowName} {v0}->{v1}->{v2}");
                }
                lines.Add($"settings rows stepped: {string.Join(", ", stepped)} ({stepsOk}; the other rows assumed)");
                all &= stepsOk;
                _settings.Close();
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Tour("campaign", _campaignScreen.Root, false, false, None);
                _campaignScreen.Close();
                _versusDeck = null;
                ShowVersus(0, 0);
                yield return new WaitForSecondsRealtime(0.4f);
                if (_scenes.Buttons.TryGetValue("Close scouting", out var closeIt)) closeIt();
                yield return Frames(3);
                yield return Tour("versus", _scenes.ScreenRoot!, false, false, None);
                var rr = new CampaignScenes.Results { Won = true, Headline = "YOU WIN", TotalDp = 120, Tier = RewardTier.Win, Cards = new List<UnlockCard>() };
                rr.Earnings.Add(("Win", 120));
                _scenes.ShowResults(rr, () => { }, () => { }, () => { });
                yield return Frames(4);
                yield return Tour("results", _scenes.ScreenRoot!, false, false, None);
                _scenes.Close();
                _shop.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Tour("shop (List)", _shop.DebugRoot, true, false, None);
                _shop.Close();
                _recipeBook.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Engage();
                var book = ArrowNav.FrontOwner;
                if (book != null) yield return Tour("Recipe Book (List)", book, true, false, None);
                else { lines.Add("Recipe Book: not in front"); all = false; }
                _recipeBook.Close();
                yield return Frames(3);

                // The Own screens: their own highlight and named buttons (no frame). A Picker's things, by what reaches them.
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.4f);
                _campaignScreen.DebugOpenDeckPicker();
                yield return Frames(4);
                var proot = Picker.Root;
                var titles = Picker.DebugRows().Where(x => !x.StartsWith("# ") && !x.StartsWith("- "))
                    .Select(x => System.Text.RegularExpressions.Regex.Replace(x, "^(✓ )?(NEW )?", "").Split(new[] { " · " }, StringSplitOptions.None)[0]).ToHashSet();
                if (proot != null)
                {
                    ClickTargets.Invalidate();
                    var ptargets = ClickTargets.Find().Where(t => t.Rect.IsChildOf(proot)).Select(t => t.Rect).ToList();
                    var missed = new List<string>();
                    var how = new List<string>();
                    foreach (var t in ptargets)
                    {
                        var label = LabelOf(t);
                        string? by = titles.Contains(label) || t.GetComponentsInChildren<Text>().Any(x => titles.Contains(x.text)) ? "rows: its cursor (d-pad, stick)"
                            : label == "×" || t.name == "Dim" ? "B"
                            : label == "Choose" || t.name == "PickerChoose" ? "A"
                            : t.GetComponent<InputField>() != null ? "X: the on-screen keyboard (or typing)"
                            : null;
                        if (by == null) missed.Add(label.Length > 0 ? label : t.name); else how.Add(by);
                    }
                    lines.Add($"Picker (Own): {ptargets.Count} targets: {string.Join(", ", how.Distinct())}" + (missed.Count > 0 ? $"; MISSED {string.Join(", ", missed)}" : ""));
                    all &= missed.Count == 0 && ptargets.Count > 0;
                }
                else { lines.Add("Picker: not open"); all = false; }
                if (Picker.AnyOpen) Picker.Close();
                yield return Frames(3);
                _campaignScreen.Close();

                // The rest of the screens with a highlight of their own (List), and the results' neighbours and brackets (Frame).
                RectTransform? Front() => ArrowNav.FrontOwner;
                IEnumerator ListTour(string name, Action open, Action close)
                {
                    PadFocus.DebugReset();
                    open();
                    yield return new WaitForSecondsRealtime(0.6f);
                    for (int i = 0; i < 60 && _storyScreen.IsOpen; i++) { _storyScreen.DebugFinish(); yield return null; }
                    yield return Engage();
                    var owner = Front();
                    var top = owner != null ? OverlayOf(owner) : null;
                    if (top != null && PadFocus.DebugScreenKind == PadKind.List) yield return Tour($"{name} (List)", top, true, false, None);
                    else { lines.Add($"{name}: not in front as a List ({PadFocus.DebugScreenId}, {PadFocus.DebugScreenKind})"); all = false; }
                    close();
                    yield return Frames(3);
                }
                yield return ListTour("About", () => _about.Open(), () => _about.Close());
                yield return ListTour("Import", () => _import.Open(), () => _import.Close());
                yield return ListTour("Scorebook", () => _scorebook.Open(), () => _scorebook.Close());
                yield return ListTour("Trader, cards found", () => { _trader.Open(); _trader.DebugSearch("dragon"); }, () => _trader.Close());
                yield return ListTour("Trader, nothing found", () => { _trader.Open(); _trader.DebugSearch("zzzzqqqq"); }, () => _trader.Close());
                yield return ListTour("Moth's van", () => _van.Open(), () => _van.Close());
                yield return ListTour("Grading Desk", () => _gradingDesk.Open(), () => _gradingDesk.Close());

                IEnumerator FrameTour(string name, Func<RectTransform?> root, string id)
                {
                    yield return Engage();
                    var r = root();
                    if (r != null && PadFocus.DebugScreenId == id) yield return Tour($"{name} (Frame)", r, false, false, None);
                    else { lines.Add($"{name}: not in front ({PadFocus.DebugScreenId})"); all = false; }
                }
                PadFocus.DebugReset();
                ShowGuests();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return FrameTour("guests", () => _scenes.ScreenRoot, "scenes:guests");
                _scenes.Close();
                // An unlock card: any button finishes its moment; its action is Y, Skip all is B; the rest is the card.
                CampaignScenes.DebugSkipUnlockCards = false;
                PadFocus.DebugReset();
                _scenes.ShowUnlockCards(new List<UnlockCard> { new UnlockCard { Kind = UnlockKind.News, Chip = "NEWS", Title = "A test card", Lines = { "A line." } } }, () => { });
                yield return new WaitForSecondsRealtime(1.5f);
                bool unlockShown = _scenes.UnlockShowing;
                yield return FrameTour("unlock card", () => _scenes.ScreenRoot, "scenes:unlock");
                CampaignScenes.DebugSkipUnlockCards = true;
                for (int i = 0; i < 10 && _scenes.UnlockShowing; i++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                if (_scenes.IsOpen) _scenes.Close();
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                if (!unlockShown) { lines.Add("unlock card: not shown"); all = false; }
                // A bracket (a Library cup's Locals, made on the scratch save).
                PadFocus.DebugReset();
                var bracketBefore = profile.Bracket;
                profile.Bracket = Brackets.Create(_campaign.Library, 0, _campaign.Ratings, 0x5E0Bu, profile.Deck);
                ShowBracket();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return FrameTour("bracket", BracketRoot, "bracket");
                if (_bracketScreen.IsOpen) _bracketScreen.Close();
                profile.Bracket = bracketBefore;
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                yield return Frames(3);
                _padRow41Lines = new List<string>(lines);
                Report($"41. reachability tour: {string.Join(" | ", lines)}", all);
            }

            // ---- 42. An empty Picker: A is its own action (its button, "New deck"), the only thing on it to choose -----------------
            {
                int made = 0;
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Engage();
                Picker.Open(_campaignScreen.Root, new PickerSpec { Id = "check.empty", Title = "CHOOSE YOUR DECK", Empty = "No decks yet.", EmptyAction = ("New deck", () => made++) }, _ => { });
                yield return Frames(4);
                bool open = Picker.AnyOpen && PadFocus.DebugScreenId == "picker";
                yield return PadPress(GamepadButton.South);
                yield return Frames(3);
                Report($"42. an empty Picker (kind Own, open {open}): A ran its \"New deck\" {made} time(s) and closed it ({!Picker.AnyOpen})", open && made == 1 && !Picker.AnyOpen);
                if (Picker.AnyOpen) Picker.Close();
                _campaignScreen.Close();
                yield return Frames(3);
            }

            // ---- 43. A screen with a highlight of its own (the Album, C4c Part 3: album, Own): the hints are its own and the menu's -
            {
                PadFocus.DebugReset();
                // (`-padmutant a:source`: the Album names no screen, so this row must fail too.)
                AlbumScreen.DebugPadMutant = PadMutantArg == "a:source" ? "a:source" : "";
                _album.Open();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return PadPress(GamepadButton.DpadRight);
                yield return Frames(3);
                var legend = ControllerSupport.DebugLegend;
                AlbumScreen.DebugPadMutant = "";
                bool own = PadFocus.Owns && PadFocus.DebugScreenId == "album" && PadFocus.DebugScreenKind == PadKind.Own && ArrowNav.ScreenInFront;
                Report($"43. the Album (\"{PadFocus.DebugScreenId}\", kind {PadFocus.DebugScreenKind}, its highlight in front: {ArrowNav.ScreenInFront}): the hints say \"{(legend.Length > 90 ? legend.Substring(0, 90) + "..." : legend)}\"",
                    own && !legend.StartsWith("Pointer used here") && legend.Contains("menu"));
                _album.Close();
                yield return Frames(3);
            }

            // ---- 44. A marked ArrowNav list of 60 rows: the stick-free held d-pad repeats at 20 a second after 1.2 s ----------------
            {
                var listRoot = Ui.Overlay(transform, "PadTestList", 50);
                Ui.Image(listRoot, Ui.Hex("#0B0E15"));
                var probe = Ui.Box(listRoot, 600, 60, 500, 900);
                for (int i = 0; i < 60; i++)
                {
                    var row = Ui.Box(probe, 0, (i % 12) * 74, 500, 70);
                    Ui.Image(row, Ui.Hex("#1A2030"));
                    Ui.Clickable(row, () => { });
                    ArrowNav.MarkRow(row);
                    if (i >= 12) row.gameObject.SetActive(false); // twelve shown (the rest count as rows of the list)
                }
                var reader = listRoot.gameObject.AddComponent<PadTestListReader>();
                reader.Root = listRoot;
                reader.Probe = probe;
                _padTestRoot = listRoot;
                _padTestKind = PadKind.List;
                PadFocus.DebugReset();
                yield return Frames(4);
                yield return PadPress(GamepadButton.DpadDown); // the list's own first press (and the pad drives it from now)
                int m0 = reader.Moves;
                PadState(new GamepadState().WithButton(GamepadButton.DpadDown));
                for (int i = 0; i < 10 && reader.Moves == m0; i++) yield return null;
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 2f) yield return null;
                float e = Time.unscaledTime - t0;
                int got = reader.Moves - m0;
                PadState(new GamepadState());
                yield return Frames(3);
                int Expected(float at) { int n = 1; float t = 0.40f; while (t <= at + 1e-4f) { n++; t += t >= 1.2f - 1e-4f ? 0.05f : 0.10f; } return n; }
                int lo = Expected(e - 0.03f), hi = Expected(e + 0.03f);
                Report($"44. a 60-row ArrowNav list (kind {PadFocus.DebugScreenKind}, {listRoot.GetComponentsInChildren<ArrowNavRow>(true).Length} marked rows): held {e:0.000} s, {got} steps (expected {lo}-{hi}: 20 a second after 1.2 s)",
                    got >= lo && got <= hi);
                _padTestRoot = null;
                _padTestKind = PadKind.Frame;
                Destroy(listRoot.parent.gameObject);
                yield return Frames(3);
            }

            // ---- 45. B on Settings while a button is being bound doesn't close Settings --------------------------------------------
            {
                PadFocus.DebugReset();
                _settings.Open();
                yield return Frames(3);
                yield return Engage();
                bool bound = false;
                ControllerBindings.BeginCapture(PadAction.Extra, () => bound = true);
                yield return Frames(2);
                yield return PadPress(GamepadButton.East);
                yield return Frames(4);
                bool stillOpen = _settings.IsOpen;
                var extra = ControllerBindings.Get(PadAction.Extra);
                ControllerBindings.Reset();
                if (ControllerBindings.Capturing != null) ControllerBindings.EndCapture(null);
                // Two guards (PadFocus doesn't read the pad while binding; Settings' B is no back then): each alone.
                var alone = new List<string>();
                bool eachHolds = true;
                foreach (var (name, off) in new (string, Action<bool>)[] { ("Settings' own guard alone", v => PadFocus.DebugNoCaptureGuard = v), ("PadFocus's guard alone", v => PadFocus.DebugNoSettingsGate = v) })
                {
                    off(true);
                    ControllerBindings.BeginCapture(PadAction.Extra, () => { });
                    yield return Frames(2);
                    yield return PadPress(GamepadButton.East);
                    yield return Frames(4);
                    bool held = _settings.IsOpen;
                    alone.Add($"{name}: Settings {(held ? "still open" : "closed")}");
                    eachHolds &= held;
                    off(false);
                    ControllerBindings.Reset();
                    if (ControllerBindings.Capturing != null) ControllerBindings.EndCapture(null);
                    if (!_settings.IsOpen) { if (_menu.IsOpen) _menu.Close(); _settings.Open(); yield return Frames(3); yield return Engage(); }
                }
                Report($"45. binding a button (two guards; Extra, waiting: bound by B {bound}, now {extra}), B is the button bound, not Settings' back (still open: {stillOpen}); {string.Join("; ", alone)}",
                    bound && extra == "buttonEast" && stillOpen && eachHolds);
                _settings.Close();
                yield return Frames(3);
            }

            // ---- 47. The pad unplugged with the frame up: exactly one of frame, diamond, mouse pointer; back, the first press restores ----
            {
                int Shown() => (PadFocus.DebugFrameRect != null ? 1 : 0) + (ControllerSupport.DebugCursorShown ? 1 : 0) + (UnityEngine.Cursor.visible ? 1 : 0);
                PadFocus.DebugReset();
                _menu.Open();
                yield return Frames(3);
                yield return Engage();
                yield return Move(GamepadButton.DpadDown);
                var key = PadFocus.DebugCurrentKey;
                InputSystem.RemoveDevice(pad);
                yield return Frames(4);
                yield return new WaitForEndOfFrame();
                int gone = Shown();
                bool pointerShows = UnityEngine.Cursor.visible && PadFocus.DebugFrameRect == null;
                InputSystem.AddDevice(pad);
                pad.MakeCurrent();
                yield return Frames(3);
                yield return PadPress(GamepadButton.DpadDown);
                yield return Frames(2);
                var back = PadFocus.DebugCurrentKey;
                Report($"47. the pad unplugged with the frame on \"{key}\": {gone} of frame / diamond / mouse pointer show (the mouse pointer: {pointerShows}); plugged back, the first press brings the frame back on \"{back}\"",
                    gone == 1 && pointerShows && back == key && PadFocus.DebugFrameRect != null);
                _menu.Close();
                yield return Frames(3);
            }

            // ---- 48. The stick near a diagonal is no direction (one axis must lead by 1.5 times) --------------------------------------
            {
                PadFocus.DebugReset();
                _settings.Open();
                yield return Frames(3);
                yield return Engage();
                yield return Move(GamepadButton.DpadDown); // on Foil intensity
                var k0 = PadFocus.DebugCurrentKey;
                var v0 = _settings.DebugRowValue(k0);
                yield return Stick(new Vector2(-0.71f, 0.71f), 3);
                var kDiag = PadFocus.DebugCurrentKey;
                var vDiag = _settings.DebugRowValue(k0);
                yield return Stick(new Vector2(-0.3f, 0.95f), 3);
                var kUp = PadFocus.DebugCurrentKey;
                yield return Move(GamepadButton.DpadDown);
                var vBefore = _settings.DebugRowValue(k0);
                yield return Stick(new Vector2(-0.95f, 0.3f), 3);
                var vLeft = _settings.DebugRowValue(k0);
                yield return Move(GamepadButton.DpadRight); // the value back
                Report($"48. stick on Settings: (-0.71, 0.71) leaves the focus on \"{kDiag}\" and the value {vDiag} (was {v0}); (-0.3, 0.95) is Up (to \"{kUp}\"); (-0.95, 0.3) is Left ({vBefore} -> {vLeft})",
                    k0 == "Foil intensity" && kDiag == k0 && vDiag == v0 && kUp == "Foils" && vLeft != vBefore);
                _settings.Close();
                yield return Frames(3);
            }

            // ---- Screenshots: the campaign map, the versus page and an open Picker in Highlight style, at both sizes ----------------
            {
                try
                {
                    foreach (var (w, h) in new[] { (1920, 1080), (1280, 800) })
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                        PadFocus.DebugReset();
                        _campaignScreen.Open();
                        yield return new WaitForSecondsRealtime(0.6f);
                        yield return Engage();
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return Shot($"campaign-{w}x{h}");
                        var box = _campaignScreen.DebugDeckBox;
                        if (box != null) PadFocus.FocusOn(box);
                        yield return Frames(2);
                        yield return PadPress(GamepadButton.South);
                        yield return new WaitForSecondsRealtime(0.4f);
                        yield return Shot($"picker-{w}x{h}");
                        if (Picker.AnyOpen) Picker.Close();
                        yield return Frames(3);
                        _campaignScreen.Close();
                        _versusDeck = null;
                        ShowVersus(0, 0);
                        yield return new WaitForSecondsRealtime(0.4f);
                        if (_scenes.Buttons.TryGetValue("Close scouting", out var closeScouting)) closeScouting();
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return Shot($"versus-{w}x{h}");
                        _scenes.Close();
                    }
                }
                finally
                {
                    RestoreWindow();
                }
                yield return new WaitForSecondsRealtime(1.2f);
            }

            // ---- Screenshots: the frame on the main menu and on Settings at 1920x1080 and 1280x800 ----------------------------
            {
                var sizes = new List<string>();
                bool fits = true;
                try
                {
                    foreach (var (w, h) in new[] { (1920, 1080), (1280, 800) })
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                        PadSettings.Style = PadStyle.Highlight;
                        PadFocus.DebugReset();
                        _menu.Open();
                        yield return Frames(4);
                        yield return Engage();
                        yield return Move(GamepadButton.DpadDown);
                        yield return new WaitForSecondsRealtime(0.2f);
                        float menuErr = FrameError();
                        var menuKey = PadFocus.DebugCurrentKey;
                        yield return Shot($"menu-{w}x{h}");
                        _menu.Close();
                        _settings.Open();
                        yield return Frames(4);
                        yield return Engage();
                        yield return Move(GamepadButton.DpadDown);
                        yield return Move(GamepadButton.DpadDown);
                        yield return new WaitForSecondsRealtime(0.2f);
                        float settingsErr = FrameError();
                        var settingsKey = PadFocus.DebugCurrentKey;
                        yield return Shot($"settings-{w}x{h}");
                        _settings.Close();
                        sizes.Add($"{Screen.width}x{Screen.height}: menu frame on \"{menuKey}\" off by {menuErr:0.00} px, Settings on \"{settingsKey}\" {settingsErr:0.00} px");
                        fits &= menuErr <= 1f && settingsErr <= 1f && menuKey == "menu.FreeDuel" && settingsKey == "Card tilt";
                    }
                }
                finally
                {
                    RestoreWindow();
                }
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Frames(2);
                bool written = shots.All(File.Exists) && shots.Count == 16; // (12, and since JAK-97 four more of the panel: three at 1280x800 in row 102, one in row 103)
                Report($"18. screenshots ({shots.Count} written: {written}): at both sizes the frame is on the second option and the third row and fits it by 10 px a side (PadFocus.Border {PadFocus.Border}) ({string.Join("; ", sizes)})",
                    fits && written && sizes.Count == 2 && PadFocus.Border == 10f);
            }

            // ---- 19. Old saved buttons load: Switch style gets a free button, the others stay ------------------------------------
            {
                var old = ControllerBindings.Defaults.Where(p => p.Key != PadAction.SwitchStyle).ToDictionary(p => p.Key, p => p.Value);
                var plain = ControllerBindings.Load(a => old.TryGetValue(a, out var b) ? b : "");
                // A save that put card terms on L3 (and nothing on View).
                var moved = new Dictionary<PadAction, string>(old) { [PadAction.Terms] = "leftStickPress" };
                var onL3 = ControllerBindings.Load(a => moved.TryGetValue(a, out var b) ? b : "");
                // A damaged one (two actions on A): the defaults, as before.
                var damaged = new Dictionary<PadAction, string>(old) { [PadAction.Back] = "buttonSouth" };
                var fallback = ControllerBindings.Load(a => damaged.TryGetValue(a, out var b) ? b : "");
                bool plainOk = plain[PadAction.SwitchStyle] == "leftStickPress" && old.All(p => plain[p.Key] == p.Value);
                bool movedOk = onL3[PadAction.SwitchStyle] == "select" && moved.All(p => onL3[p.Key] == p.Value) && onL3.Values.Distinct().Count() == onL3.Count;
                bool damagedOk = ControllerBindings.Defaults.All(p => fallback[p.Key] == p.Value);
                Report($"19. old saved buttons: a save without Switch style gives it {plain[PadAction.SwitchStyle]} ({plainOk}); one with card terms on L3 keeps it there and gives Switch style {onL3[PadAction.SwitchStyle]} ({movedOk}); a damaged one falls back to the defaults ({damagedOk})",
                    plainOk && movedOk && damagedOk);
            }

            // ---- 46. A real run's saving: Persist on, the style and names saved and read back; junk reads as the defaults ----------
            {
                PadSettings.Persist = true;
                PadSettings.Reload();
                PadSettings.Style = PadStyle.Highlight;
                PadSettings.Names = PadNames.PlayStation;
                var savedStyle = PlayerPrefs.GetString("pad.style", "");
                var savedNames = PlayerPrefs.GetString("pad.names", "");
                PadSettings.Reload();
                var readStyle = PadSettings.Style;
                var readNames = PadSettings.Names;
                PlayerPrefs.SetString("pad.style", "Sideways");
                PlayerPrefs.SetString("pad.names", "Banana");
                PadSettings.Reload();
                var junkStyle = PadSettings.Style;
                var junkNames = PadSettings.Names;
                // Back as they were (absent, or the player's), and Persist off again.
                foreach (var k in new[] { "pad.style", "pad.names" })
                {
                    if (watchedBefore[k] is string was) PlayerPrefs.SetString(k, was); else PlayerPrefs.DeleteKey(k);
                }
                PlayerPrefs.Save();
                PadSettings.Persist = false;
                PadSettings.Reload();
                Report($"46. saving (Persist on): stored \"{savedStyle}\" / \"{savedNames}\", read back {readStyle} / {readNames}; junk reads as {junkStyle} / {junkNames}; then Persist off ({PadSettings.Persist}) and the keys as they were",
                    savedStyle == "Highlight" && savedNames == "PlayStation" && readStyle == PadStyle.Highlight && readNames == PadNames.PlayStation
                    && junkStyle == PadStyle.Highlight && junkNames == PadNames.Auto && !PadSettings.Persist);
            }

            // ---- 20. Nothing saved: pad.style, pad.names and the buttons as they were -----------------------------------------
            {
                if (_menu.IsOpen) _menu.Close();
                PadSettings.Style = PadStyle.Cursor;
                var changed = watched.Where(k => Pref(k) != watchedBefore[k]).ToList();
                Report($"20. nothing saved: {watched.Length} pad keys as they were ({(changed.Count == 0 ? "all" : "changed: " + string.Join(", ", changed))}; pad.style was {watchedBefore["pad.style"] ?? "(none)"}, pad.names {watchedBefore["pad.names"] ?? "(none)"})",
                    changed.Count == 0);
            }

        editorRows:
            // =========================================== The deck editor (C3): rows 74 to 98 ===========================================
            {
                mouseAt3 = park; // (the editor rows' mouse starts there, as it always did)
                yield return PadEditorRows(padKit);
                yield return PadKeyboardRows(padKit);
                Put(park);
                yield return Frames(3);
            }

        partRows:
            // =========================================== C4c's parts: X (Core), S, M, A ===========================================
            if (!PadEditorOnly)
                foreach (var part in new[] { "core", "scenes", "campaign", "album", "capsule", "reveal" })
                {
                    if (PadRowsArg.Length > 0 && PadRowsArg != part) continue;
                    if (part == "reveal" && PadRowsArg != "reveal") continue; // (staged free duels: only when asked for)
                    padKit.Part = part;
                    var rows = PadPartRows(part, padKit);
                    if (rows != null) yield return rows;
                    Put(park);
                    PadState(new GamepadState());
                    yield return Frames(3);
                }

            PadSettings.DebugFbMutant = "";
            RestorePrefs();
            Application.quitting -= RestoreAtQuit;
            if (pad.added) InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            ControllerBindings.Reload();

            // ---- 99. (Last) The window as the check found it, and its saved size --------------------------------------------------
            {
                yield return PadWindowBack();
                var keyNotes = string.Join(", ", _padWindowKeys.Select(p => $"{p.Key} {(p.Value.exists ? (p.Value.isInt ? p.Value.i : p.Value.f).ToString("0") : "(none)")} -> {(PlayerPrefs.HasKey(p.Key) ? KeyValue(p.Key).ToString("0") : "(none)")}"));
                bool keysBack = _padWindowKeys.All(p => p.Value.exists ? PlayerPrefs.HasKey(p.Key) && Mathf.Abs(KeyValue(p.Key) - (p.Value.isInt ? p.Value.i : p.Value.f)) < 0.5f : !PlayerPrefs.HasKey(p.Key));
                Report($"99. the window: started {_padWidth0}x{_padHeight0} ({_padMode0}), left {Screen.width}x{Screen.height} ({Screen.fullScreenMode}); its saved size keys {keyNotes}",
                    Screen.width == _padWidth0 && Screen.height == _padHeight0 && Screen.fullScreenMode == _padMode0 && keysBack);
            }
            _padCheckDone = true;
            Application.logMessageReceived -= PadThrown;
            foreach (var shot in shots) Debug.Log($"pad check: screenshot {shot}");
            Debug.Log($"pad check: done ({good} ok, {bad} failed)");
            Application.Quit(bad == 0 ? 0 : 1);
        }
    }
}
#endif

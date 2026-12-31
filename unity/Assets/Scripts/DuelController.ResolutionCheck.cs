#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-rescheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;): the menu check's Resolution rows (JAK-107).
    /// <list type="number">
    /// <item>The launch guard's decision (pure): 800x1280 full screen turns 1280x800; 1280x800 and a tall window stay; a remembered
    /// size wins (when landscape and it fits the display); the sizes the row lists.</item>
    /// <item>The applied path, on an emulated portrait window (a Mac can't show a portrait full screen): the caller turns it
    /// landscape and logs one "window:" line; a remembered size wins; a tall window left alone is left alone.</item>
    /// <item>Settings: the Resolution row is directly under Window and opens a Picker with "Display's own" first; a click picks
    /// 1280x720 (the window and the row read 1280 x 720, kept under a check-only key, through a Settings Refresh); keys and the
    /// controller open and pick too, and the controller's frame stays on the row after the rebuild.</item>
    /// <item>The text rule and the Picker's 44 pitch at 1280x720, 1280x800 and 1920x1080; shots at 1280x800.</item>
    /// <item>Real launches (round 2): this app started again with -launchcheck, staged through Unity's window keys and the
    /// launch check's own keys, takes the real launch path with its real timer: a tall window nobody sized (twice), one the
    /// player sized, a remembered Resolution, the command line, and on a Mac a full screen. `-reslaunchonly` runs only these.</item>
    /// <item>The full-screen keys, and Alt+Enter that is never Enter (JAK-217, DuelController.ResolutionCheck.Keys.cs); `-resmutant`.</item>
    /// </list>
    /// It runs on its own (the -menucheck's file is the owner's work in progress) and logs "res check: ok / FAIL ...".
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>Starts the check from the command line (a check run: IsCheckRun sees the "check" ending).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ResolutionCheckBoot()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-rescheck");
            if (at < 0 || at + 1 >= args.Length) return;
            var host = new GameObject("ResolutionCheckHost").AddComponent<ResolutionCheckHost>();
            host.Folder = args[at + 1];
        }

        private sealed class ResolutionCheckHost : MonoBehaviour
        {
            public string Folder = "";
            private IEnumerator Start()
            {
                DuelController? dc = null;
                // (JAK-197: and built; Start yields frames for the loading screen while it builds the game.)
                while (dc == null || !dc._started) { dc ??= FindFirstObjectByType<DuelController>(); yield return null; }
                yield return dc.ResolutionCheck(Folder);
            }
        }

        /// <summary>`-launchcheck &lt;folder&gt;`: one real launch for the check's group 5 (the guard on, its own keys); writes result.txt and quits.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LaunchCheckBoot()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-launchcheck");
            if (at < 0 || at + 1 >= args.Length) return;
            var host = new GameObject("LaunchCheckHost").AddComponent<LaunchCheckHost>();
            DontDestroyOnLoad(host.gameObject);
            host.Folder = args[at + 1];
        }

        private sealed class LaunchCheckHost : MonoBehaviour
        {
            public string Folder = "";
            private IEnumerator Start()
            {
                Directory.CreateDirectory(Folder);
                // (JAK-197: launch draws frames while it builds the game; the guard and this check wait for it to be done.)
                for (float until = Time.realtimeSinceStartup + 60f; !Launched && Time.realtimeSinceStartup < until;) yield return null;
                float t0 = Time.realtimeSinceStartup;
                while (!WindowSize.LaunchSettled && Time.realtimeSinceStartup - t0 < 15f) yield return null;
                yield return new WaitForSecondsRealtime(1.5f); // (a size that settles is kept after 0.5 s)
                // -launchpick WxH: then the player picks that size in Settings (a size of the player's, kept).
                var args = Environment.GetCommandLineArgs();
                int pick = Array.IndexOf(args, "-launchpick");
                if (pick >= 0 && pick + 1 < args.Length && WindowSize.ParseChoice(args[pick + 1]) is { } size)
                {
                    WindowSize.Choose(size);
                    yield return new WaitForSecondsRealtime(2f);
                }
                // -launchkeys: the full-screen keys, there and back (JAK-217).
                var stops = new List<string>();
                if (args.Contains("-launchkeys")) yield return LaunchKeys217(stops);
                File.WriteAllLines(Path.Combine(Folder, "result.txt"), WindowSize.DebugLaunchReport().Concat(stops));
                Application.Quit(0);
            }
        }

        private sealed class ResCtx { public int Good, Bad, Skipped; public int Width0, Height0; public FullScreenMode Mode0; public PadStyle Style0; public bool Persist0, StyleSet; public readonly List<InputDevice> Devices = new List<InputDevice>(); }

        /// <summary>The check: its body runs under a guard, so a thrown exception is a FAIL line and the window, the prefs and the quit always happen.</summary>
        private IEnumerator ResolutionCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSecondsRealtime(1.0f);
            var cx = new ResCtx { Width0 = Screen.width, Height0 = Screen.height, Mode0 = Screen.fullScreenMode, Style0 = PadSettings.Style, Persist0 = PadSettings.Persist };
            const string key = "resolutionCheck";
            WindowSize.DebugPrefKey = key;
            PlayerPrefs.DeleteKey(key);
            var inner = ResolutionBody(folder, cx, key);
            while (true)
            {
                try { if (!inner.MoveNext()) break; }
                catch (Exception e) { cx.Bad++; Debug.Log($"res check: FAIL the check threw {e.GetType().Name}: {e.Message} ({e.StackTrace?.Split('\n').FirstOrDefault()})"); break; }
                yield return inner.Current;
            }
            WindowSize.DebugTreatAsFull = false;
            WindowSize.DebugWindowKept = null;
            WindowSize.DebugPixelsPerPoint = 0;
            WindowSize.DebugEnforceMin = false;
            WindowSize.DebugIgnoreSets = 0;
            WindowSize.DebugReadKeys = false;
            WindowSize.DebugMac = WindowSize.DebugFull = WindowSize.DebugOption = null;
            WindowSize.DebugPrefKey = null;
            PlayerPrefs.DeleteKey(key);
            _launchRestore?.Invoke();
            if (cx.StyleSet) { PadSettings.Style = cx.Style0; PadSettings.Persist = cx.Persist0; }
            foreach (var d in cx.Devices) { try { InputSystem.RemoveDevice(d); } catch (Exception) { /* already gone */ } }
            Screen.SetResolution(cx.Width0, cx.Height0, cx.Mode0);
            for (int i = 0; i < 90 && (Screen.width != cx.Width0 || Screen.height != cx.Height0); i++) yield return null;
            Debug.Log($"res check: done ({cx.Good} ok, {cx.Bad} FAIL, {cx.Skipped} skipped)");
            Application.Quit(cx.Bad == 0 ? 0 : 1);
        }

        private IEnumerator ResolutionBody(string folder, ResCtx cx, string key)
        {
            void Report(string what, bool ok) { if (ok) cx.Good++; else cx.Bad++; Debug.Log($"res check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator SizeIs(int w, int h) // a window change lands a frame or more later
            {
                for (int i = 0; i < 90 && (Screen.width != w || Screen.height != h); i++) yield return null;
                yield return Frames(3);
            }
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"res-{name}.png"));
                yield return TextRule($"res-{name}", Report);
                yield return null;
                yield return null;
            }
            var mods = ChampionsModsFolder();
            if (mods.Length == 0 || IsGameModsFolder(mods)) { Report("-mods <an empty scratch folder> is required", false); yield break; }
            UiTheme.Place = Place.MainStreet;
            if (_title.IsOpen) { _title.DebugPress(); yield return new WaitForSecondsRealtime(0.5f); }
            if (_menu.IsOpen) _menu.Close();

            bool launchOnly = Environment.GetCommandLineArgs().Contains("-reslaunchonly");
            if (launchOnly) { yield return LaunchRows(folder, Report); yield break; }

            // ---- 1. The decision, pure ----------------------------------------------------------------------------------------
            var a = WindowSize.PlanLaunch(800, 1280, true, null, 800, 1280);
            Report($"1. 800x1280 full screen turns landscape ({a.Change} {a.W}x{a.H}: {a.Why})", a.Change && a.W == 1280 && a.H == 800);
            var b = WindowSize.PlanLaunch(1280, 800, true, null, 800, 1280);
            Report($"1. 1280x800 full screen is left as it is ({b.Change}: {b.Why})", !b.Change);
            var c = WindowSize.PlanLaunch(800, 1280, false, null, 800, 1280);
            Report($"1. a tall window is left alone ({c.Change}: {c.Why})", !c.Change);
            var d = WindowSize.PlanLaunch(800, 1280, true, (1280, 720), 800, 1280);
            Report($"1. a remembered 1280x720 wins over the guard ({d.Change} {d.W}x{d.H})", d.Change && d.W == 1280 && d.H == 720);
            var d2 = WindowSize.PlanLaunch(1280, 720, true, (1280, 720), 1280, 800);
            var d3 = WindowSize.PlanLaunch(800, 1280, true, (3840, 2160), 800, 1280);
            var d4 = WindowSize.PlanLaunch(800, 1280, true, (720, 1280), 800, 1280);
            Report($"1. a remembered size already in use stays ({!d2.Change}); one the display can't show ({d3.W}x{d3.H}) or a tall one ({d4.W}x{d4.H}) is ignored, the guard turns it",
                !d2.Change && d3.Change && d3.W == 1280 && d3.H == 800 && d4.Change && d4.W == 1280 && d4.H == 800);
            var e1 = WindowSize.PlanLaunch(800, 1280, false, null, 800, 1280, windowKept: false);
            var e2 = WindowSize.PlanLaunch(800, 1280, false, null, 800, 1280, windowKept: true);
            var e3 = WindowSize.PlanLaunch(1280, 800, false, null, 800, 1280, windowKept: false);
            var e4 = WindowSize.PlanLaunch(800, 1280, false, (1280, 720), 800, 1280, windowKept: false);
            Report($"1. a tall window nobody sized turns landscape ({e1.Change} {e1.W}x{e1.H}); one the player sized stays ({!e2.Change}); a landscape one stays ({!e3.Change}); a remembered size wins ({e4.W}x{e4.H})",
                e1.Change && e1.W == 1280 && e1.H == 800 && !e2.Change && !e3.Change && e4.Change && e4.W == 1280 && e4.H == 720);
            var e5 = WindowSize.PlanLaunch(800, 1280, true, null, 800, 1280, windowKept: true);
            var e6 = WindowSize.PlanLaunch(1280, 800, true, null, 800, 1280, windowKept: false);
            Report($"1. a full screen turns landscape whatever window size is kept ({e5.W}x{e5.H}), and one the display reports portrait for (currentResolution 800x1280) with a landscape Screen stays ({!e6.Change})",
                e5.Change && e5.W == 1280 && e5.H == 800 && !e6.Change);
            var opts = WindowSize.Options(new[] { (1920, 1080), (800, 1280), (1280, 800), (1920, 1080), (640, 480), (1280, 1024) }, 1920, 1200);
            string optText = string.Join(", ", opts.Select(o => $"{o.w}x{o.h}"));
            Report($"1. the sizes listed are landscape, deduplicated, largest first, with 1280x800 and 1280x720 ({optText})",
                optText == "1920x1080, 1280x1024, 1280x800, 1280x720");
            var small = WindowSize.Options(new[] { (1024, 600) }, 1024, 600);
            Report($"1. 1280x800 and 1280x720 are left out of a display too small for them ({string.Join(", ", small.Select(o => $"{o.w}x{o.h}"))})", small.All(o => o.w < 1280));
            var fit = WindowSize.Fit(2560, 1440, 1280, 800);
            Report($"1. a size is brought inside the display keeping its shape ({fit.w}x{fit.h})", fit == (1280, 720) && WindowSize.Fit(1280, 720, 1920, 1080) == (1280, 720));


            // Item JAK-107 fix round: the desktop's shape, the mode, the command line, malformed values, the fit.
            var FSW = FullScreenMode.FullScreenWindow; var EXC = FullScreenMode.ExclusiveFullScreen;
            var w1p = WindowSize.PlanLaunch(800, 1280, true, null, 800, 1280, true, 800, 1280, false, FSW);
            Report($"1. Windows, desktop 800x1280, picture 800x1280: landscape and the exclusive mode ({w1p.Change} {w1p.W}x{w1p.H} {w1p.Mode})", w1p.Change && w1p.W == 1280 && w1p.H == 800 && w1p.Mode == EXC);
            var w2p = WindowSize.PlanLaunch(1280, 800, true, null, 800, 1280, true, 800, 1280, false, FSW);
            var w3p = WindowSize.PlanLaunch(1280, 800, true, null, 800, 1280, true, 800, 1280, false, EXC);
            Report($"1. Windows, portrait desktop, a landscape picture drawn in a borderless window is not enough ({w2p.Change} {w2p.Mode}: {w2p.Why}); once exclusive it stays ({!w3p.Change})", w2p.Change && w2p.W == 1280 && w2p.H == 800 && w2p.Mode == EXC && !w3p.Change);
            var m1p = WindowSize.PlanLaunch(800, 1280, true, null, 800, 1280, true, 800, 1280, true, FSW);
            var m2p = WindowSize.PlanLaunch(1280, 800, true, null, 800, 1280, true, 800, 1280, true, FSW);
            var m3p = WindowSize.PlanLaunch(3456, 2234, true, (1280, 720), 3456, 2234, true, 3456, 2234, true, FSW, (1600, 900));
            Report($"1. Mac: a full screen is the display's own size, tall ({!m1p.Change}: {m1p.Why}), landscape ({!m2p.Change}) or with a remembered and a command-line size ({!m3p.Change}: {m3p.Why})",
                !m1p.Change && !m2p.Change && !m3p.Change && m1p.Why.StartsWith("full screen on a Mac is the display's own size") && m3p.Why.Contains("applies in a window"));
            var w4p = WindowSize.PlanLaunch(1280, 800, true, null, 1280, 800, true, 1280, 800, false, FSW);
            Report($"1. Windows, landscape desktop: nothing changes ({!w4p.Change} {w4p.Mode})", !w4p.Change && w4p.Mode == FSW);
            var cl1 = WindowSize.PlanLaunch(800, 1280, true, (1280, 720), 800, 1280, true, 800, 1280, false, FSW, (1280, 800));
            var cl2 = WindowSize.PlanLaunch(800, 1280, true, null, 800, 1280, true, 0, 0, false, FSW, (800, 1280));
            Report($"8. the command line's -screen-width/-screen-height win over a remembered size ({cl1.W}x{cl1.H}: {cl1.Why}); a tall one they ask for themselves is kept ({!cl2.Change}: {cl2.Why})",
                cl1.Change && cl1.W == 1280 && cl1.H == 800 && cl1.Why.Contains("command line") && !cl2.Change && cl2.Why.Contains("tall"));
            var args1 = WindowSize.ParseCommandLine(new[] { "game", "-screen-width", "1280", "-screen-height", "800", "-screen-fullscreen", "1" });
            var args2 = WindowSize.ParseCommandLine(new[] { "game", "-screen-width", "1280" });
            var args3 = WindowSize.ParseCommandLine(new[] { "game", "-screen-width", "x", "-screen-height", "800" });
            Report($"8. the launch options are read ({args1}); one alone or a bad number is no option ({args2}, {args3})", args1 == (1280, 800) && args2 == null && args3 == null);
            var bad = new[] { "", "abc", "1280x", "1x2x3", "-5x3", "720x1280", "0x0", "x800" }.Select(t => WindowSize.ParseChoice(t)).ToList();
            Report($"7. malformed stored values (\"\", abc, 1280x, 1x2x3, -5x3, 720x1280, 0x0, x800) all read as no setting ({bad.Count(b => b == null)} of {bad.Count}); 1280x720 reads ({WindowSize.ParseChoice("1280x720")})",
                bad.All(b => b == null) && WindowSize.ParseChoice("1280x720") == (1280, 720) && WindowSize.ParseChoice(null) == null);
            var f1 = WindowSize.FullScreenPlan(null, 800, 1280, false, 800, 1280);
            var f2 = WindowSize.FullScreenPlan((1280, 720), 800, 1280, false, 800, 1280);
            var f3 = WindowSize.FullScreenPlan(null, 800, 1280, true, 800, 1280);
            var f4 = WindowSize.FullScreenPlan((3840, 2160), 1920, 1080, false, 1920, 1080);
            Report($"7. Toggle/Choose into full screen (pure): Display's own on the Deck is {f1.w}x{f1.h} {f1.mode}; a pick {f2.w}x{f2.h} {f2.mode}; a Mac (the display's own, as it is) {f3.w}x{f3.h} {f3.mode}; one the display can't show {f4.w}x{f4.h} {f4.mode}",
                f1 == (1280, 800, EXC) && f2 == (1280, 720, EXC) && f3 == (800, 1280, FSW) && f4 == (1920, 1080, FSW));
            var ret = WindowSize.FitWindow(1280, 720, 3024, 1890, 2f);
            Report($"3. a Retina display (2 px per point): 1280 x 720 never goes under the minimum in points ({ret.w}x{ret.h} px = {ret.w / 2f}x{ret.h / 2f} pt; minimum {WindowSize.MinPointsW}x{WindowSize.MinPointsH})",
                ret.w >= WindowSize.MinPointsW * 2 && ret.h >= WindowSize.MinPointsH * 2 && ret == (2304, 1296));
            var g1 = WindowSize.FitWindow(1152, 720, 800, 1280, 1f);
            var g2 = WindowSize.FitWindow(1280, 800, 1280, 720, 1f);
            Report($"4. the guard's windowed result is fitted to the visible display (a swapped 1152x720 on an 800-wide desktop {g1.w}x{g1.h}; 1280x800 under a title bar on 1280x720 {g2.w}x{g2.h})", g1 == (800, 720) && g2 == (1280, 720));

            const string pics = "/Users/someone/Library/Application Support/YgoCampaign/YgoCampaign/mods/cards/images";
            var sh = new[] { SettingsScreen.Shorten(pics, 56), SettingsScreen.Shorten(@"C:\Users\someone\AppData\LocalLow\YgoCampaign\YgoCampaign\mods\cards\images", 56), SettingsScreen.Shorten("/short/path", 56) };
            bool AtSeparators(string t, string full) { int at = t.IndexOf('…'); return at < 0 ? t == full : full.StartsWith(t.Substring(0, at)) && full.EndsWith(t.Substring(at + 1)) && "/\\".Contains(t[at - 1]) && "/\\".Contains(t[at + 1]); }
            Report($"1. long paths are shortened at folder separators, at most 56 characters ({string.Join(" | ", sh)})",
                AtSeparators(sh[0], pics) && sh[0].Length <= 56 && sh[1].Contains('…') && sh[1].Length <= 56 && "/\\".Contains(sh[1][sh[1].IndexOf('…') + 1]) && sh[2] == "/short/path");
            var ratios = new[] { (1920, 1080), (2336, 1460), (1280, 1024), (1728, 1117), (3456, 2234), (2560, 1080), (1000, 300) }.Select(r => SettingsScreen.Ratio(r.Item1, r.Item2)).ToList();
            Report($"1. the ratio column: exact, else approximate, never blank ({string.Join(", ", ratios)})",
                string.Join(",", ratios) == "16:9,16:10,5:4,≈3:2,≈3:2,≈21:9,10:3");

            // ---- 2. The applied path on an emulated portrait window -----------------------------------------------------------
            Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            yield return SizeIs(540, 960);
            int w1 = Screen.width, h1 = Screen.height;
            WindowSize.DebugTreatAsFull = false;
            WindowSize.DebugWindowKept = true;
            WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return Frames(10);
            Report($"2. a tall window the player sized is left alone by the caller ({w1}x{h1} -> {Screen.width}x{Screen.height}); {WindowSize.LastGuardLine}", Screen.width == w1 && Screen.height == h1 && h1 > w1);
            WindowSize.DebugTreatAsFull = true;
            bool changed = WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return SizeIs(h1, w1);
            Report($"2. a portrait \"full screen\" ({w1}x{h1}) is turned landscape ({Screen.width}x{Screen.height}); logged \"{WindowSize.LastGuardLine}\"",
                changed && Screen.width == h1 && Screen.height == w1 && WindowSize.LastGuardLine.StartsWith("window: check: saw 540x960") && WindowSize.LastGuardLine.Contains("currentResolution") && WindowSize.LastGuardLine.Contains($"now {h1}x{w1}"));
            Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            yield return SizeIs(540, 960);
            WindowSize.DebugWindowKept = false;
            bool changedUnsized = WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return SizeIs(960, 540);
            Report($"2. a tall window nobody sized is turned landscape by the caller ({Screen.width}x{Screen.height}); {WindowSize.LastGuardLine}",
                changedUnsized && Screen.width == 960 && Screen.height == 540 && WindowSize.LastGuardLine.Contains("Windowed") && WindowSize.LastGuardLine.Contains("resolutions ["));
            Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            yield return SizeIs(540, 960);
            PlayerPrefs.SetString(key, "1280x720");
            WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return SizeIs(1280, 720);
            Report($"2. a remembered 1280x720 wins ({Screen.width}x{Screen.height}); {WindowSize.LastGuardLine}", Screen.width == 1280 && Screen.height == 720 && WindowSize.LastGuardLine.Contains("remembered Resolution"));
            WindowSize.DebugTreatAsFull = false;
            WindowSize.DebugWindowKept = null;
            PlayerPrefs.DeleteKey(key);


            // The check of a switch and its single retry, by hand (group 5 runs the real timer): one that holds, one that doesn't.
            WindowSize.DebugResetGuard();
            Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            yield return SizeIs(540, 960);
            WindowSize.DebugTreatAsFull = true; WindowSize.DebugWindowKept = false;
            WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return SizeIs(960, 540);
            WindowSize.CheckSwitch();
            string heldLine = WindowSize.LastGuardLine;
            yield return Frames(5);
            Report($"2. the check finds the switch held (\"{heldLine}\") and does nothing more ({Screen.width}x{Screen.height}, retries {WindowSize.Retries})",
                Screen.width == 960 && Screen.height == 540 && WindowSize.Retries == 0 && heldLine.StartsWith("window: the switch held"));
            WindowSize.DebugResetGuard();
            Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            yield return SizeIs(540, 960);
            WindowSize.DebugIgnoreSets = 1; // the switch that does not hold
            WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return Frames(8);
            bool stuck = Screen.width == 540 && Screen.height == 960;
            WindowSize.CheckSwitch();
            string retryLine = WindowSize.LastGuardLine;
            yield return SizeIs(960, 540);
            WindowSize.CheckSwitch();
            string outcome = WindowSize.LastGuardLine;
            WindowSize.CheckSwitch(); // (a third call does nothing: one retry at most)
            yield return Frames(5);
            Report($"2. a switch that did not hold (stuck {stuck}) is logged (\"{retryLine}\"), tried once more ({Screen.width}x{Screen.height}) and its outcome logged (\"{outcome}\"); never twice (retries {WindowSize.Retries})",
                stuck && retryLine.StartsWith("window: the switch did not hold") && outcome.StartsWith("window: the retry held") && Screen.width == 960 && Screen.height == 540
                && WindowSize.Retries == 1 && WindowSize.LastGuardLine == outcome);
            WindowSize.DebugResetGuard();
            Screen.SetResolution(540, 960, FullScreenMode.Windowed);
            yield return SizeIs(540, 960);
            WindowSize.DebugIgnoreSets = 2; // neither the switch nor its retry holds
            WindowSize.ApplyLaunchGuard("check", quiet: false);
            yield return Frames(8);
            WindowSize.CheckSwitch();
            yield return Frames(8);
            WindowSize.CheckSwitch();
            string failed = WindowSize.LastGuardLine;
            Report($"2. a retry that does not hold either is logged (\"{failed}\") and left there ({Screen.width}x{Screen.height}, retries {WindowSize.Retries})",
                failed.StartsWith("window: the retry did not hold") && Screen.width == 540 && Screen.height == 960 && WindowSize.Retries == 1);
            WindowSize.DebugResetGuard();
            WindowSize.DebugTreatAsFull = false; WindowSize.DebugWindowKept = null;
            var keptOk = WindowSize.IsKept(1200, 700, 1728, 1117);
            var keptBad = new[] { WindowSize.IsKept(800, 1280, 1728, 1117), WindowSize.IsKept(640, 400, 1728, 1117), WindowSize.IsKept(1920, 1080, 1728, 1117), WindowSize.IsKept(0, 0, 1728, 1117) };
            Report($"2. a kept window size counts only over the minimum and inside the display (1200x700 {keptOk}; 800x1280, 640x400, 1920x1080 on 1728x1117, none: {string.Join(" ", keptBad)})",
                keptOk && keptBad.All(k => !k));

            // ---- 3. Settings ----------------------------------------------------------------------------------------------------
            Screen.SetResolution(1280, 800, FullScreenMode.Windowed);
            yield return SizeIs(1280, 800);

            // The window's minimum in points after a pick, with a Retina display pretended (2 px per point) and the minimum kept.
            WindowSize.DebugPixelsPerPoint = 2f; WindowSize.DebugEnforceMin = true;
            WindowSize.Choose((1280, 720));
            yield return SizeIs(2304, 1296);
            _settings.Open();
            yield return Frames(3);
            var retinaShown = _settings.DebugShowRow("Resolution");
            Report($"3. on a Retina display picking 1280 x 720 in a window opens {Screen.width}x{Screen.height} px = {Screen.width / 2f}x{Screen.height / 2f} pt (minimum {WindowSize.MinPointsW}x{WindowSize.MinPointsH}); the row reads \"{retinaShown}\"",
                Screen.width >= WindowSize.MinPointsW * 2 && Screen.height >= WindowSize.MinPointsH * 2 && retinaShown == $"{Screen.width} x {Screen.height}");
            _settings.Close();
            WindowSize.DebugPixelsPerPoint = 0; WindowSize.DebugEnforceMin = false;
            PlayerPrefs.DeleteKey(key);
            Screen.SetResolution(1280, 800, FullScreenMode.Windowed);
            yield return SizeIs(1280, 800);
            WindowSize.DebugClearPending();

            var mouse = InputSystem.AddDevice<Mouse>("ResCheckMouse");
            var keys = InputSystem.AddDevice<Keyboard>("ResCheckKeys");
            var pad = InputSystem.AddDevice<Gamepad>("ResCheckPad");
            cx.Devices.Add(mouse); cx.Devices.Add(keys); cx.Devices.Add(pad);
            Vector2 mouseAt = new Vector2(3, 3);
            void Put(Vector2 at, bool left = false) { InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = at - mouseAt }.WithButton(MouseButton.Left, left)); mouseAt = at; }
            IEnumerator Click(Vector2 at) { Put(at); yield return Frames(3); Put(at, true); yield return Frames(2); Put(at); yield return Frames(3); }
            IEnumerator PressKey(Key k) { InputSystem.QueueStateEvent(keys, new KeyboardState(k)); yield return Frames(2); InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Frames(3); }
            IEnumerator PadPress(GamepadButton button)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button)); yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState()); yield return Frames(3);
            }
            Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            List<string> PickerItems() => Picker.DebugRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- ")).ToList();
            string Title(string row) => System.Text.RegularExpressions.Regex.Replace(row, "^(✓ )?", "").Split(new[] { " · " }, StringSplitOptions.None)[0];
            Vector2? Button()
            {
                var row = _settings.DebugPadRow("Resolution");
                var button = row != null ? row.GetComponentInChildren<Button>() : null;
                return button != null ? Centre((RectTransform)button.transform) : (Vector2?)null;
            }

            _settings.Open();
            yield return Frames(4);
            var rowsList = _settings.DebugPadRows();
            int win = rowsList.IndexOf("Window");
            Report($"3. the Resolution row is directly under Window (rows {win} and {rowsList.IndexOf("Resolution")})", win >= 0 && rowsList.IndexOf("Resolution") == win + 1);
            var shown = _settings.DebugShowRow("Resolution");
            yield return Frames(4);
            Report($"3. the row shows the current size ({shown} for {Screen.width}x{Screen.height})", shown == $"{Screen.width} x {Screen.height}");
            Put(new Vector2(3, 3));
            yield return Shot("settings-1280x800");
            if (Button() is Vector2 at) yield return Click(at);
            yield return Frames(4);
            var items = PickerItems();
            Report($"3. the row opens a Picker whose first row is \"Display's own\" (\"{items.FirstOrDefault()}\"; {items.Count} rows; {Picker.DebugSpecId})",
                Picker.AnyOpen && Picker.DebugSpecId == "settings.resolution" && items.Count > 1 && Title(items[0]) == "Display's own");
            Report($"3. its sizes are the display's landscape sizes, largest first, with 1280 x 800 and 1280 x 720 ({string.Join(", ", items.Skip(1).Take(8).Select(Title))})",
                items.Skip(1).Any(i => Title(i) == "1280 x 720") && items.Skip(1).Any(i => Title(i) == "1280 x 800"));
            yield return Shot("picker-1280x800");
            if (Picker.DebugRowOnScreen("1280 x 720") is Vector2 at720) yield return Click(at720);
            yield return SizeIs(1280, 720);
            yield return Frames(3);
            var after = _settings.DebugShowRow("Resolution");
            Report($"3. picking 1280 x 720 in a window gives Screen {Screen.width}x{Screen.height} and the row reads \"{after}\"; the Picker is shut ({!Picker.AnyOpen})",
                Screen.width == 1280 && Screen.height == 720 && after == "1280 x 720" && !Picker.AnyOpen);
            Report($"3. the choice is kept in PlayerPrefs (\"{PlayerPrefs.GetString(key, "")}\") and read back ({WindowSize.RememberedChoice()})", PlayerPrefs.GetString(key, "") == "1280x720" && WindowSize.RememberedChoice() == (1280, 720));
            _settings.Close();
            _settings.Open();
            yield return Frames(4);
            Report($"3. the choice survives a Settings Refresh (\"{_settings.DebugRowValue("Resolution")}\")", _settings.DebugRowValue("Resolution") == "1280 x 720");
            // The keyboard: Enter on the focused Picker's cursor (the ticked row) after one Down picks the next one.
            _settings.DebugShowRow("Resolution"); // (opened again, Settings is at its top)
            yield return Frames(4);
            if (Button() is Vector2 at2) yield return Click(at2);
            yield return Frames(4);
            string cursor0 = Picker.DebugCursor;
            yield return PressKey(Key.UpArrow);
            string cursor1 = Picker.DebugCursor;
            yield return PressKey(Key.Enter);
            yield return Frames(4);
            var opts2 = WindowSize.DisplayOptions();
            int idx720 = opts2.IndexOf((1280, 720));
            var expectKeys = idx720 > 0 ? opts2[idx720 - 1] : (0, 0); // (nothing larger listed: nothing to expect)
            Report($"3. the keyboard picks too (the cursor went \"{cursor0}\" -> \"{cursor1}\"; kept \"{PlayerPrefs.GetString(key, "")}\" for {expectKeys.Item1}x{expectKeys.Item2}); the Picker is shut ({!Picker.AnyOpen})",
                !Picker.AnyOpen && (idx720 <= 0 || PlayerPrefs.GetString(key, "") == $"{expectKeys.Item1}x{expectKeys.Item2}"));
            // The controller (Highlight style): A opens the Picker from the row; a pick leaves the frame on the row after the rebuild.
            PadSettings.Persist = false;
            cx.StyleSet = true;
            PadSettings.Style = PadStyle.Highlight;
            yield return Frames(3);
            _settings.Close();
            _settings.Open();
            yield return Frames(4);
            yield return PadPress(GamepadButton.DpadUp); // brings the frame back
            yield return Frames(2);
            var rowRt = _settings.DebugPadRow("Resolution");
            if (rowRt != null) PadFocus.FocusOn(rowRt);
            yield return Frames(3);
            string focus0 = PadFocus.DebugCurrentKey;
            yield return PadPress(GamepadButton.South);
            yield return Frames(4);
            bool opened = Picker.AnyOpen && Picker.DebugSpecId == "settings.resolution";
            yield return PadPress(GamepadButton.DpadDown);
            string padCursor = Picker.DebugCursor;
            yield return PadPress(GamepadButton.South);
            yield return Frames(5);
            string focus1 = PadFocus.DebugCurrentKey;
            Report($"3. with the controller, A on the row (frame on \"{focus0}\") opens the Picker ({opened}), a pick (\"{padCursor}\", kept \"{PlayerPrefs.GetString(key, "")}\") shuts it ({!Picker.AnyOpen}) and the frame is still on \"{focus1}\"",
                focus0 == "Resolution" && opened && !Picker.AnyOpen && focus1 == "Resolution" && PlayerPrefs.GetString(key, "").Contains('x'));
            PadSettings.Style = cx.Style0;
            cx.StyleSet = false;
            PadSettings.Persist = cx.Persist0;
            InputSystem.RemoveDevice(pad); cx.Devices.Remove(pad); // (a pad present makes the Cursor style own the pointer)
            yield return Frames(4);
            // "Display's own" in a window: the kept window size, and nothing remembered.
            WindowSize.Choose(null);
            yield return Frames(6);
            Report($"3. \"Display's own\" clears the kept size (\"{PlayerPrefs.GetString(key, "x")}\")", PlayerPrefs.GetString(key, "x") == "" && WindowSize.RememberedChoice() == null);
            _settings.Close();

            // ---- 4. The text rule and the Picker's 44 at three sizes -------------------------------------------------------------
            foreach (var (tw, th) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
            {
                Screen.SetResolution(tw, th, FullScreenMode.Windowed);
                yield return SizeIs(tw, th);
                WindowSize.DebugClearPending();
                yield return new WaitForSecondsRealtime(0.6f); // (the window settles)
                _settings.Open();
                yield return Frames(4);
                _settings.DebugShowRow("Resolution");
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot($"4-settings-{tw}x{th}");
                _settings.DebugShowRow("Resolution");
                yield return Frames(4);
                var at3 = Button();
                string diag = $"driving {PadFocus.Driving}, style {PadSettings.Style}, picker-any {Picker.AnyOpen}, settings {_settings.IsOpen}";
                if (at3 is Vector2 at3v) yield return Click(at3v);
                yield return Frames(4);
                yield return new WaitForSecondsRealtime(0.3f);
                Report($"4. at {tw}x{th} the Picker's row pitch is {Picker.DebugPitch:0.#} (44); button at {at3}, Screen {Screen.width}x{Screen.height}, open {Picker.AnyOpen}; before: {diag}", Picker.AnyOpen && Mathf.Abs(Picker.DebugPitch - 44) < 0.5f);
                yield return Shot($"4-picker-{tw}x{th}");
                Picker.Close();
                yield return Frames(3);
                _settings.Close();
            }

            // ---- 6. The full-screen keys (JAK-217, DuelController.ResolutionCheck.Keys.cs) ------------------------------------------
            yield return Guarded("6. the keys' rows", KeyRows(folder, cx, Report), Report);

            yield return LaunchRows(folder, Report);
        }

        // ---- 5. Real launches (JAK-107 round 2) -------------------------------------------------------------------------------
        // Each case starts this same app again with -launchcheck: the real Start path, the guard on, its real timer, the window's
        // real px per point. The case is staged through Unity's own window keys (the size it restores at launch) and the launch
        // check's keys ("launchCheck.windowPointsW/H", "launchCheck.resolution"); the child writes result.txt and quits.

        private static readonly string[] LaunchKeys = { "launchCheck.windowPointsW", "launchCheck.windowPointsH", "launchCheck.resolution" };

        private sealed class LaunchResult
        {
            public readonly Dictionary<string, string> V = new Dictionary<string, string>();
            public readonly List<string> Lines = new List<string>();
            public string Error = "";
            public string Get(string k) => V.TryGetValue(k, out var v) ? v : "";
            public (int w, int h) Size(string k) { var p = Get(k).Split('x'); return p.Length == 2 && int.TryParse(p[0], out var w) && int.TryParse(p[1], out var h) ? (w, h) : (0, 0); }
            public float Ppp => float.TryParse(Get("ppp"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : 0;
            public string? Decision => Lines.FirstOrDefault(l => l.StartsWith("window: launch guard: "));
            public string Brief => $"{Get("screen")} {Get("mode")}, {Get("contentPt")} pt, on display {Get("onDisplay")}, kept {Get("keptW")}x{Get("keptH")}";
        }

        /// <summary>Unity's own window keys (what it restores at launch) and the launch check's keys; null: the key deleted.</summary>
        private static void StageLaunch(int w, int h, FullScreenMode mode, float? keptW, float? keptH, string? resolution)
        {
            PlayerPrefs.SetInt("Screenmanager Resolution Width", w);
            PlayerPrefs.SetInt("Screenmanager Resolution Height", h);
            PlayerPrefs.SetInt("Screenmanager Fullscreen mode", (int)mode);
            PlayerPrefs.SetInt("Screenmanager Resolution Use Native", 0);
            if (keptW is { } kw && keptH is { } kh) { PlayerPrefs.SetFloat(LaunchKeys[0], kw); PlayerPrefs.SetFloat(LaunchKeys[1], kh); }
            else { PlayerPrefs.DeleteKey(LaunchKeys[0]); PlayerPrefs.DeleteKey(LaunchKeys[1]); }
            if (resolution != null) PlayerPrefs.SetString(LaunchKeys[2], resolution); else PlayerPrefs.DeleteKey(LaunchKeys[2]);
            PlayerPrefs.Save();
        }

        /// <summary>Starts this app with -launchcheck (and <paramref name="extra"/>), waits for it (<paramref name="seconds"/> at most) and reads its result.</summary>
        private static IEnumerator RunLaunch(string folder, string name, string[] extra, LaunchResult result, float seconds = 30f)
        {
            string dir = Path.Combine(folder, "launch-" + name);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(Path.Combine(dir, "mods"));
            var args = Environment.GetCommandLineArgs();
            string exe = args[0];
            if (!File.Exists(exe)) { try { exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName; } catch (Exception) { /* keep args[0] */ } }
            var info = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false };
            foreach (var a in new[] { "-launchcheck", dir, "-mute", "-mods", Path.Combine(dir, "mods"), "-logFile", Path.Combine(dir, "log.txt") }) info.ArgumentList.Add(a);
            int pics = Array.IndexOf(args, "-pics");
            if (pics >= 0 && pics + 1 < args.Length) { info.ArgumentList.Add("-pics"); info.ArgumentList.Add(args[pics + 1]); }
            foreach (var a in extra) info.ArgumentList.Add(a);
            System.Diagnostics.Process? child = null;
            try { child = System.Diagnostics.Process.Start(info); }
            catch (Exception e) { result.Error = $"could not start {exe}: {e.Message}"; }
            if (child == null) { if (result.Error == "") result.Error = "no process"; yield break; }
            float t0 = Time.realtimeSinceStartup;
            while (!child.HasExited && Time.realtimeSinceStartup - t0 < seconds) yield return new WaitForSecondsRealtime(0.25f);
            if (!child.HasExited) { try { child.Kill(); } catch (Exception) { /* gone */ } result.Error = $"the launch did not finish in {seconds:0} s"; }
            string file = Path.Combine(dir, "result.txt");
            if (!File.Exists(file)) { if (result.Error == "") result.Error = "no result.txt"; yield break; }
            foreach (var line in File.ReadAllLines(file))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "line") result.Lines.Add(v); else result.V[k] = v;
            }
        }

        /// <summary>Takes the keys a staged launch changes, for <see cref="_launchRestore"/> to put back.</summary>
        private static void SaveLaunchKeys()
        {
            // Unity's window keys are put back afterwards (the last launch leaves its own; a full screen one would start the next check full screen).
            var saved = LaunchKeys.Select(k => (k, has: PlayerPrefs.HasKey(k))).ToList();
            var unityKeys = new[] { "Screenmanager Resolution Width", "Screenmanager Resolution Height", "Screenmanager Fullscreen mode", "Screenmanager Resolution Use Native" };
            var unitySaved = unityKeys.Select(k => (k, has: PlayerPrefs.HasKey(k), v: PlayerPrefs.GetInt(k, 0))).ToList();
            _launchRestore = () =>
            {
                foreach (var (k, has) in saved) if (!has) PlayerPrefs.DeleteKey(k);
                foreach (var (k, has, v) in unitySaved) { if (has) PlayerPrefs.SetInt(k, v); else PlayerPrefs.DeleteKey(k); }
                PlayerPrefs.Save();
                _launchRestore = null;
            };
        }

        private IEnumerator LaunchRows(string folder, Action<string, bool> report)
        {
            SaveLaunchKeys();
            bool HasRetryOutcome(LaunchResult r) => !r.Lines.Any(l => l.StartsWith("window: the switch did not hold"))
                || r.Lines.Any(l => l.StartsWith("window: the retry held") || l.StartsWith("window: the retry did not hold"));
            bool Held(LaunchResult r) => r.Lines.Any(l => l.StartsWith("window: the switch held") || l.StartsWith("window: the retry held"));
            bool NoFailure(LaunchResult r) => !r.Lines.Any(l => l.Contains("did not hold"));
            bool OverMin(LaunchResult r) { var c = r.Size("contentPt"); return c.w >= WindowSize.MinPointsW - 1 && c.h >= WindowSize.MinPointsH - 1; }
            string Lines(LaunchResult r) => string.Join(" | ", r.Lines.Where(l => !l.StartsWith("window: Screen")));

            // 5a. A tall window nobody sized (Unity restores 800x1280; no window size kept).
            StageLaunch(800, 1280, FullScreenMode.Windowed, null, null, null);
            var a = new LaunchResult();
            yield return RunLaunch(folder, "a-tall-unsized", new string[0], a);
            if (a.Error != "") { report($"5. a tall window nobody sized: {a.Error}", false); yield break; }
            float ppp = a.Ppp > 0 ? a.Ppp : 1;
            var vis = a.Size("visiblePt");
            (int w, int h) Fit(int w, int h) => WindowSize.FitWindow(w, h, Mathf.RoundToInt(vis.w * ppp), Mathf.RoundToInt(vis.h * ppp), ppp);
            var e800 = Fit(1280, 800);
            string want = $"; a window nobody sized came up taller than wide, so landscape: now {e800.w}x{e800.h} Windowed";
            report($"5a. a tall window nobody sized: the decision is \"...{want}\" (got \"{a.Decision}\")",
                a.Decision != null && a.Decision.StartsWith("window: launch guard: saw 800x1280 Windowed") && a.Decision.EndsWith(want));
            report($"5a. the switch held, or its one retry's outcome is logged; it held ({Lines(a)})", HasRetryOutcome(a) && Held(a));
            report($"5a. it ends {e800.w}x{e800.h} Windowed, not under {WindowSize.MinPointsW}x{WindowSize.MinPointsH} pt, on the display ({a.Brief}; {ppp:0.##} px per pt)",
                a.Size("screen") == e800 && a.Get("mode") == "Windowed" && OverMin(a) && a.Get("onDisplay") == "True");
            report($"5a. the guard's own resize is not kept as the player's size (kept {a.Get("keptW")}x{a.Get("keptH")})", a.Get("keptW") == "0" && a.Get("keptH") == "0");

            // 5b. The same launch again (Unity restores 800x1280 again; whatever the first launch kept stays).
            PlayerPrefs.SetInt("Screenmanager Resolution Width", 800);
            PlayerPrefs.SetInt("Screenmanager Resolution Height", 1280);
            PlayerPrefs.SetInt("Screenmanager Fullscreen mode", (int)FullScreenMode.Windowed);
            PlayerPrefs.Save();
            var b = new LaunchResult();
            yield return RunLaunch(folder, "b-tall-again", new string[0], b);
            report($"5b. launched again, it is still a window nobody sized: \"{b.Decision}\"; {b.Brief}{(b.Error != "" ? "; " + b.Error : "")}",
                b.Error == "" && b.Decision != null && b.Decision.EndsWith(want) && HasRetryOutcome(b) && Held(b) && b.Size("screen") == e800 && OverMin(b) && b.Get("onDisplay") == "True");

            // 5c. A window the player sized (1200x700 pt kept, Unity restores that size): left alone.
            int pw = Mathf.RoundToInt(1200 * ppp), ph = Mathf.RoundToInt(700 * ppp);
            StageLaunch(pw, ph, FullScreenMode.Windowed, 1200, 700, null);
            var c = new LaunchResult();
            yield return RunLaunch(folder, "c-player-sized", new string[0], c);
            report($"5c. a window the player sized ({pw}x{ph}) is left alone: \"{c.Decision}\"; {c.Brief}{(c.Error != "" ? "; " + c.Error : "")}",
                c.Error == "" && c.Decision != null && c.Decision.EndsWith("; windowed and sized by the player, left alone: unchanged") && NoFailure(c)
                && c.Size("screen") == (pw, ph) && c.Get("keptW") == "1200" && c.Get("keptH") == "700");

            // 5d. A remembered Resolution, windowed (no window size kept; Unity restores 800x1280).
            StageLaunch(800, 1280, FullScreenMode.Windowed, null, null, "1280x720");
            var d = new LaunchResult();
            yield return RunLaunch(folder, "d-remembered-window", new string[0], d);
            var e720 = Fit(1280, 720);
            report($"5d. a remembered 1280x720 in a window wins: \"{d.Decision}\"; {Lines(d)}; {d.Brief}{(d.Error != "" ? "; " + d.Error : "")}",
                d.Error == "" && d.Decision != null && d.Decision.EndsWith($"; the remembered Resolution wins: now {e720.w}x{e720.h} Windowed") && HasRetryOutcome(d) && Held(d)
                && d.Size("screen") == e720 && OverMin(d) && d.Get("onDisplay") == "True" && d.Get("keptW") == "0");

            // 5e. The command line wins over the remembered Resolution.
            StageLaunch(800, 1280, FullScreenMode.Windowed, null, null, "1280x720");
            var e = new LaunchResult();
            yield return RunLaunch(folder, "e-command-line", new[] { "-screen-width", "1600", "-screen-height", "900" }, e);
            var e900 = Fit(1600, 900);
            report($"5e. -screen-width 1600 -screen-height 900 win: \"{e.Decision}\"; {Lines(e)}; {e.Brief}{(e.Error != "" ? "; " + e.Error : "")}",
                e.Error == "" && e.Decision != null && e.Decision.Contains("command line 1600x900") && e.Decision.EndsWith($"; the command line's size wins: now {e900.w}x{e900.h} Windowed")
                && HasRetryOutcome(e) && Held(e) && e.Size("screen") == e900 && OverMin(e) && e.Get("onDisplay") == "True");

            // 5g. After the guard's switch, the player picks 2800 x 1600 in Settings: that size is the player's and is kept.
            StageLaunch(800, 1280, FullScreenMode.Windowed, null, null, null);
            var g = new LaunchResult();
            yield return RunLaunch(folder, "g-pick-kept", new[] { "-launchpick", "2800x1600" }, g);
            var e1000 = Fit(2800, 1600);
            int kw = Mathf.RoundToInt(e1000.w / ppp), kh = Mathf.RoundToInt(e1000.h / ppp);
            report($"5g. a pick in Settings after the guard ({e1000.w}x{e1000.h} px) is kept as the player's size ({kw}x{kh} pt): {g.Brief}{(g.Error != "" ? "; " + g.Error : "")}",
                g.Error == "" && g.Size("screen") == e1000 && g.Get("keptW") == $"{kw}" && g.Get("keptH") == $"{kh}");

            // 5f. A Mac in full screen with a remembered Resolution: the display's own size, and nothing logged as a failure.
            if (Application.platform == RuntimePlatform.OSXPlayer)
            {
                int nw = Display.main.systemWidth, nh = Display.main.systemHeight;
                StageLaunch(nw, nh, FullScreenMode.FullScreenWindow, null, null, "1280x720");
                var f = new LaunchResult();
                yield return RunLaunch(folder, "f-mac-full-remembered", new string[0], f);
                report($"5f. a Mac full screen with a remembered 1280x720 stays the display's own ({nw}x{nh}): \"{f.Decision}\"; {Lines(f)}; {f.Brief}{(f.Error != "" ? "; " + f.Error : "")}",
                    f.Error == "" && f.Decision != null && f.Decision.EndsWith("; full screen on a Mac is the display's own size (a size asked for applies in a window): unchanged")
                    && NoFailure(f) && f.Size("screen") == (nw, nh) && f.Get("mode") == "FullScreenWindow");
            }

            _launchRestore?.Invoke();
        }

        /// <summary>Puts back the keys group 5 staged (also run by the check's end, should the group stop early).</summary>
        private static Action? _launchRestore;
    }
}
#endif

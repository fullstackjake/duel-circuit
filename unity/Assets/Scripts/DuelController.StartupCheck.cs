using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-startupcheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;, ideally -pics &lt;a picture folder&gt;): JAK-108.
    /// <list type="number">
    /// <item>Every startup mark was logged once, in order (mutant "dropmark").</item>
    /// <item>The marks keep real time: first mark to "first frame" by the marks matches Time.realtimeSinceStartup read at the
    /// same marks; no negative step (mutant "scaledclock": marks on Time.time).</item>
    /// <item>The summary line was written exactly once and names real steps with their times (mutant "nosummary").</item>
    /// <item>At launch each picture folder was listed at most once (<see cref="CardArt.DebugListings"/>; mutant "triplelist").</item>
    /// <item>Installed is in ascending order (mutant "unsorted").</item>
    /// <item>On a scratch folder of empty filler files it writes itself (never card pictures), the listing finds exactly the ids
    /// <see cref="CardArt.ListInstalled"/>'s rule says, in one listing and at most one case probe, and matches the old
    /// three-listing way except where it differs on purpose (each difference is named; mutant "triplelist").</item>
    /// <item>A missing folder, and on a Mac an unreadable one, lists as empty without throwing (mutant "nocatch"); the
    /// unreadable row is skipped, not failed, when chmod can't run.</item>
    /// <item>JAK-197's loading screen: drawn while only the first mark was logged (mutant "noload": not drawn until the first step is done); the bar at least 8
    /// new fills as drawn (its fill rect at each frame's end), each at least 1% on, and never backward (mutant "backward");
    /// every drawn loading frame is the loading screen by its pixels, read back at the frame's end (mutant "peek": sorted under
    /// the board for one frame, Visible still true); drawn full after Finish, read off its fill rect (mutant "nofill"); gone
    /// within 1 s of "Start done"; keys pressed on a test keyboard while loading, on its last frame and held across its end
    /// don't skip the title, and a fresh press once input is ready does (mutant "earlykeys"); the pointer is still blocked on
    /// the frame after launch (mutant "earlyclicks"); a key held from loading's last frame keeps input shut until the 2 s
    /// fallback, and Caps Lock on doesn't count as held (mutant "capsheld"); every drawn frame up to Finish's is read for its
    /// pixels, a repeated fill too (mutant "peekrepeat": one more frame at "board built"'s fill, sorted under the board); every guarded Unity message (DuelController.Update, BoardView's
    /// Update and LateUpdate, PadFocus's Update and LateUpdate, ControllerSupport.Update) held at least once and never run
    /// early (mutant "noguard": every guard lets its body run). The marks-keep-real-time row compares every mark (mutant
    /// "scaledclock").</item>
    /// <item>With mutant "throwstep" (a step throws) the check runs <see cref="StartupFailCheck"/> instead: the failed launch's
    /// line, the exception logged once, the game held, and Esc quitting.</item>
    /// </list>
    /// The check opens the title, as a player's launch does; it writes nothing outside its folder, but for filler pictures in a
    /// fresh -mods folder, deleted again when the app quits (<see cref="WriteStartupFillers"/>).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The marks of a launch that opens the title (as a player's does), in order.</summary>
        private static readonly string[] ExpectedStartupMarks =
        {
            "DuelController.Start", "cards loaded", "card art set up", "decks and characters loaded", "board built",
            "deck editor built", "sounds created", "campaign and save loaded", "album: up to the cover warm-up",
            "album: cover warm-up started", "album built", "road set up", "title screen built", "scorebook set up",
            "controller set up", "card art counted", "first duel set up", "title shown", "Start done", "first frame",
        };

        private IEnumerator StartupCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"startup check: {(ok ? "ok  " : "FAIL")} {what}"); }
            void Note(string what) => Debug.Log($"startup check: note {what}");
            for (int i = 0; i < 600 && !StartupLog.Done; i++) yield return null;
            int launchListings = CardArt.DebugListings; // (before this check lists anything itself)

            // ---- 1. The marks ----
            var marks = StartupLog.Marks.ToList();
            var steps = marks.Select(m => m.step).ToList();
            long running = 0;
            bool timesOk = true;
            foreach (var m in marks)
            {
                running += m.ms;
                if (m.ms < 0 || m.total < 0 || m.total != running) timesOk = false;
            }
            long total = marks.Count > 0 ? marks[marks.Count - 1].total : -1;
            var missing = ExpectedStartupMarks.Except(steps).ToList();
            var extra = steps.Except(ExpectedStartupMarks).ToList();
            var twice = steps.GroupBy(s => s).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Report($"every mark logged once, in order ({marks.Count} of {ExpectedStartupMarks.Length}"
                   + (missing.Count > 0 ? $"; missing: {string.Join(", ", missing)}" : "")
                   + (extra.Count > 0 ? $"; unexpected: {string.Join(", ", extra)}" : "")
                   + (twice.Count > 0 ? $"; twice: {string.Join(", ", twice)}" : "") + ")",
                steps.SequenceEqual(ExpectedStartupMarks));
            // The marks' clock against an independent real-time clock read at every mark. A clock on game time can't keep up, by
            // construction: Time.time stands still within a frame and moves at most Time.maximumDeltaTime (a third of a second)
            // from one frame to the next, while launch has steps of over a second inside one frame (board built) and several
            // marks in its last frame (title shown, Start done). JAK-197 made Start draw frames, so the first-to-last span alone
            // no longer tells the clocks apart: each mark is compared.
            var real = StartupLog.MarksRealtime;
            int ff = steps.IndexOf("first frame");
            long byMarks = ff > 0 ? marks[ff].total - marks[0].total : -1;
            double byReal = ff > 0 && real.Count == marks.Count ? (real[ff] - real[0]) * 1000.0 : -1;
            // Each mark's distance from real time past its tolerance (50 ms or 5%): all must be 0 or less.
            var offs = real.Count == marks.Count
                ? Enumerable.Range(1, Math.Max(0, marks.Count - 1)).Select(i =>
                {
                    double r = (real[i] - real[0]) * 1000.0, byMark = marks[i].total - marks[0].total;
                    return (off: Math.Abs(byMark - r) - Math.Max(50, r * 0.05), text: $"{marks[i].step} {byMark:0} ms by the marks, {r:0} ms real");
                }).ToList()
                : new List<(double off, string text)>();
            var worstMark = offs.Count > 0 ? offs.OrderByDescending(o => o.off).First() : (off: double.MaxValue, text: "no marks to compare");
            double worst = worstMark.off;
            string worstAt = worstMark.text;
            Report($"the marks keep real time at every mark (each within 50 ms or 5%; the worst: {worstAt}); first mark to first frame {byMarks} ms by the marks, {byReal:0} ms real"
                   + $"; no negative step, totals the running sum",
                byMarks >= 0 && byReal > 0 && worst <= 0 && timesOk && total == running);

            // ---- 2. The summary ----
            var summary = StartupLog.Summary ?? "";
            var times = marks.Select(m => (m.step, m.ms)).Concat(StartupLog.Parts.Select(p => (step: p.what, p.ms))).ToList();
            bool namesReal = false;
            int slowCount = 0;
            const string slowMark = "; slowest: ";
            int at = summary.IndexOf(slowMark, StringComparison.Ordinal);
            if (summary.StartsWith($"done in {total} ms", StringComparison.Ordinal) && at > 0)
            {
                namesReal = true;
                foreach (var item in summary.Substring(at + slowMark.Length).Split(new[] { ", " }, StringSplitOptions.None))
                {
                    slowCount++;
                    int cut = item.TrimEnd().LastIndexOf(' ', item.Length - 4); // "<step> <ms> ms"
                    var name = cut > 0 ? item.Substring(0, cut) : "";
                    var ms = cut > 0 && long.TryParse(item.Substring(cut + 1, item.Length - cut - 4), out var v) ? v : -1;
                    if (!times.Contains((name, ms))) namesReal = false;
                }
            }
            Report($"the summary was written once ({StartupLog.Summaries}) and names real steps: \"{summary}\"",
                StartupLog.Summaries == 1 && namesReal && slowCount == Math.Min(3, times.Count));

            // ---- 2b. The loading screen and the held Unity messages (JAK-197) ----
            // (The screen fades for 0.2 s after "Start done": wait for it to go, up to 2 s of real time.)
            for (float until = Time.realtimeSinceStartup + 2; (LoadingScreen.Visible || LoadingScreen.DebugGoneRealtime < 0) && Time.realtimeSinceStartup < until;) yield return null;
            int doneAt = steps.IndexOf("Start done");
            int drawnMarks = LoadingScreen.DebugFirstDrawnMarks;
            // (Counted in marks, not by a mark's name: the first heavy step's mark may be the one -startupmutant dropmark drops.)
            Report($"the loading screen was on screen before the first step of launch (first drawn with {drawnMarks} mark{(drawnMarks == 1 ? "" : "s")} logged: only \"{steps.FirstOrDefault()}\")",
                drawnMarks == 1 && steps.FirstOrDefault() == "DuelController.Start");
            // (The bar as drawn, its fill rect read at each frame's end, not only what was asked: the full bar of Finish aside.)
            var asked = LoadingScreen.DebugRequested;
            var drawnFills = LoadingScreen.DebugDrawnFills.Where(f => f < 1).ToList();
            int backward = 0, moves = 0, small = 0;
            float shown = 0;
            foreach (var d in drawnFills)
            {
                if (d < shown) { backward++; continue; }
                if (d > shown) { moves++; if (d - shown < 0.01f - 1e-5f) small++; }
                shown = d;
            }
            Report($"the bar was drawn at {moves} new fills (at least 8), each at least 1% on ({small} smaller), never backward ({backward} drawn, "
                   + $"{LoadingScreen.DebugBackward} backward Sets), never full before Finish; drawn: {string.Join(" ", drawnFills.Select(a => a.ToString("0.###")))}",
                moves >= 8 && small == 0 && backward == 0 && LoadingScreen.DebugBackward == 0 && asked.All(a => a < 1));
            // (Pixels, not flags: each drawn frame read back at its end. -startupmutant peek sorts it under the board for a frame.)
            var pixels = LoadingScreen.DebugPixels;
            var wrongFrames = pixels.Where(p => p.wrong != "").ToList();
            Report($"every drawn loading frame is the loading screen by its pixels ({pixels.Count} frames read, at least 9: corners and a strip above the logo "
                   + "#1F1F20 within 6" + (wrongFrames.Count == 0 ? ")" : $"; wrong: {string.Join("; ", wrongFrames.Select(p => $"fill {p.fill:0.##}: {p.wrong}"))})"),
                pixels.Count >= 9 && wrongFrames.Count == 0);
            // (Read off the bar as drawn, its fill rect at the first frame's end after Finish: -startupmutant nofill leaves it short.)
            Report($"the bar was drawn full after Finish ({LoadingScreen.DebugFillDrawnAtFinish:0.###})", Mathf.Approximately(LoadingScreen.DebugFillDrawnAtFinish, 1));
            double goneAfter = doneAt >= 0 && LoadingScreen.DebugGoneRealtime >= 0 && real.Count == marks.Count
                ? LoadingScreen.DebugGoneRealtime - real[doneAt] : -1;
            Report($"the loading screen was gone {goneAfter * 1000:0} ms after \"Start done\" (within 1 s), and isn't on screen now",
                goneAfter >= 0 && goneAfter <= 1 && !LoadingScreen.Visible);
#if ENABLE_INPUT_SYSTEM
            for (float until = Time.realtimeSinceStartup + 10; _keysProbe == null && Time.realtimeSinceStartup < until;) yield return null;
            var probe = _keysProbe ?? (-1, -1, false, "the probe didn't finish", -1f, false, false);
            // (-startupmutant earlykeys: input acts as soon as launch is done; earlyclicks: Finish lets the pointer through at once.)
            Report($"keys pressed while loading, on its last frame and held across its end don't act on the title ({probe.early} acted), "
                   + $"and a fresh press once input is ready does ({probe.after})", probe.early == 0 && probe.after >= 1);
            Report($"on the frame after launch the pointer still lands on the fading loading screen (under the window's middle: {probe.under})", probe.blocked);
            // (Mutant capsheld: the lock keys count as held.)
            Report($"a key held from the last frame of loading keeps input shut until the 2 s fallback (ready {probe.readyAfterGone:0.00} s after the screen went, "
                   + $"want 1.9-3.5); Caps Lock on doesn't count as held ({probe.capsNotHeld}), J does ({probe.jHeld})",
                probe.readyAfterGone >= 1.9f && probe.readyAfterGone <= 3.5f && probe.capsNotHeld && probe.jHeld);
#endif
            var guarded = new List<string> { "DuelController.Update", "BoardView.Update", "BoardView.LateUpdate", "PadFocus.Update", "PadFocus.LateUpdate" };
#if ENABLE_INPUT_SYSTEM
            guarded.Add("ControllerSupport.Update");
#endif
            int Held(string who) => LaunchHeld.TryGetValue(who, out var n) ? n : 0;
            int Early(string who) => LaunchEarly.TryGetValue(who, out var n) ? n : 0;
            Report($"no guarded Unity message ran its body before Start was done (each held at least once, none run early: "
                   + string.Join(", ", guarded.Select(g => $"{g} {Held(g)} held/{Early(g)} early")) + ")",
                guarded.All(g => Held(g) >= 1 && Early(g) == 0));
            var (yieldFrames, yieldMs) = StartupLog.Yields;
            Note($"loading screen: steps {string.Join(", ", LoadingScreen.DebugSteps)}; drawn at {LoadingScreen.DebugDrawnFills.Count} different fills; "
                 + $"yields: {yieldFrames} frames, {yieldMs:0} ms waiting for frames");

            // ---- 3. The picture folders at launch ----
            var art = CardView.Art!;
            var listingLine = StartupLog.Parts.FirstOrDefault(p => p.what.StartsWith("picture folders listed", StringComparison.Ordinal));
            Note($"picture folders: {string.Join(" + ", art.Folders)}; {art.Installed.Count} cards with pictures; \"{listingLine.what}\" {listingLine.ms} ms");
            bool havePics = Array.IndexOf(Environment.GetCommandLineArgs(), "-pics") >= 0;
            Report($"each picture folder listed at most once at launch ({launchListings} listings for {art.Folders.Count} folders)"
                   + (havePics ? $", with the -pics folder's {art.Installed.Count} pictures found" : " (no -pics: the real folder isn't tried)"),
                launchListings > 0 && launchListings <= art.Folders.Count && listingLine.what != null && (!havePics || art.Installed.Count > 0));

            // ---- 3b. Installed in ascending order (the same on every file system: the menu's showcase picks from it) ----
            var ids = art.Installed;
            bool ascending = true;
            for (int i = 1; i < ids.Count; i++) if (ids[i] <= ids[i - 1]) { ascending = false; break; }
            Report($"the installed ids are in ascending order ({ids.Count}: {(ids.Count > 0 ? $"{ids[0]} .. {ids[ids.Count - 1]}" : "none")})", ascending && (!havePics || ids.Count > 1));

            // ---- 4. A scratch folder of filler files (empty: only their names matter) ----
            var scratch = Path.Combine(folder, "pictures-scratch");
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
            Directory.CreateDirectory(Path.Combine(scratch, "sub"));
            foreach (var name in new[] { "123.jpg", "124.png", "125.jpeg", "129.JPG", "131.Png", "0128.jpg", "abc.jpg", "126.txt", "127.jpg.bak", "sub/130.jpg" })
                File.WriteAllBytes(Path.Combine(scratch, name), Array.Empty<byte>());
            // FindFile looks for "<id>.jpg" in lower case: on this volume does that find 129.JPG?
            bool foldsCase = File.Exists(Path.Combine(scratch, "129.jpg"));
            var expected = new HashSet<uint> { 123, 124, 125 };
            if (foldsCase) { expected.Add(129); expected.Add(131); }
            int before = CardArt.DebugListings, probesBefore = CardArt.DebugCaseProbes;
            var found = CardArt.ListInstalled(new[] { scratch }, out int files);
            int listings = CardArt.DebugListings - before, probes = CardArt.DebugCaseProbes - probesBefore;
            var old = OldThreeListings(scratch);
            string Ids(IEnumerable<uint> ids) => ids.Any() ? string.Join(", ", ids.OrderBy(c => c)) : "none";
            Note($"this volume {(foldsCase ? "folds" : "keeps")} case (FindFile {(foldsCase ? "finds" : "doesn't find")} 129.JPG as 129.jpg)");
            Note($"new listing: {Ids(found)} ({files} files, {listings} listing, {probes} case probe for 2 non-lower-case names); the old three listings: {Ids(old)}");
            var onlyOld = old.Except(found).ToList();
            var onlyNew = found.Except(old).ToList();
            foreach (var c in onlyOld) Note($"differs on purpose: {c} only the old way ({(c == 128 ? "\"0128.jpg\": FindFile looks for \"128.jpg\", so it can't show it" : "?")})");
            foreach (var c in onlyNew) Note($"differs on purpose: {c} only the new way ({(c == 129 || c == 131 ? "an upper-case extension: the old pattern was case-sensitive here, but FindFile finds it" : "?")})");
            Report($"the scratch folder lists as the rule says ({Ids(expected)}), in one listing and at most one case probe, the old way's ids but on purpose",
                found.SetEquals(expected) && listings == 1 && probes <= 1 && onlyOld.All(c => c == 128) && onlyNew.All(c => c == 129 || c == 131));

            // ---- 5. A missing folder, and an unreadable one ----
            bool threw = false;
            HashSet<uint>? none = null;
            try { none = CardArt.ListInstalled(new[] { Path.Combine(folder, "no-such-folder"), scratch }, out _); }
            catch (Exception e) { threw = true; Note($"a missing folder threw {e.GetType().Name}: {e.Message}"); }
            Report("a missing folder doesn't throw (and the next folder is still read)", !threw && none != null && none.SetEquals(expected));
            if (Application.platform == RuntimePlatform.OSXPlayer)
            {
                var locked = Path.Combine(folder, "locked");
                bool Chmod(string mode)
                {
                    try
                    {
                        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/bin/chmod", $"{mode} \"{locked}\"") { UseShellExecute = false, CreateNoWindow = true });
                        return p != null && p.WaitForExit(5000) && p.ExitCode == 0;
                    }
                    catch (Exception) { return false; }
                }
                // A run that died locked could have left it so: open it first.
                if (Directory.Exists(locked)) Chmod("755");
                Directory.CreateDirectory(locked);
                File.WriteAllBytes(Path.Combine(locked, "140.jpg"), Array.Empty<byte>());
                if (!Chmod("000")) Note("the unreadable-folder row skipped: chmod couldn't run");
                else
                {
                    threw = false;
                    none = null;
                    try { none = CardArt.ListInstalled(new[] { locked }, out _); }
                    catch (Exception e) { threw = true; Note($"an unreadable folder threw {e.GetType().Name}: {e.Message}"); }
                    finally { if (!Chmod("755")) Note($"couldn't unlock {locked}: run chmod 755 on it"); }
                    Report("an unreadable folder doesn't throw", !threw && none != null && none.Count == 0);
                }
            }

            // ---- 6. JAK-198: what launch makes on workers, and what it no longer does at launch ----
            yield return LaunchSpeedRows(folder, Report, Note);

            Debug.Log($"startup check: done ({bad} failed)");
            yield return null;
            Application.Quit(bad == 0 ? 0 : 1);
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>The keys probe's results (null until it is done): the title's presses acted on before input was ready, after
        /// it (a fresh press), whether the pointer was still blocked by the fading loading screen, and what was under it.</summary>
        private static (int early, int after, bool blocked, string under, float readyAfterGone, bool capsNotHeld, bool jHeld)? _keysProbe;

        private static bool StartupKeysProbeWanted() =>
            Array.IndexOf(Environment.GetCommandLineArgs(), "-startupcheck") >= 0 && !StartupLog.HasMutant("throwstep");

        /// <summary>
        /// -startupcheck (JAK-197): keys pressed on a test keyboard while the loading screen shows. Down goes down and up on
        /// alternate frames through launch; Space goes down at the end of the frame launch finished in (so the title, opened in
        /// that frame, sees a fresh press on the next; a frame later when Down was still held, any-key needing all keys up first)
        /// and stays held until input opens by the 2 s fallback, then is let go. None of it may skip the title; a fresh press
        /// once <see cref="InputReady"/>, and the launch wall's fill is recorded, must (the keyboard reaches the title). On the frame after launch the pointer at the
        /// window's middle must still land on the loading screen. Then <see cref="NothingHeld"/> with Caps Lock on (true) and
        /// with J down (false). (The main menu and PadFocus aren't on screen at launch, the title is: their gates are the
        /// same <see cref="InputOpen"/>, not driven here.)
        /// </summary>
        private IEnumerator StartupKeysProbe()
        {
            _keysProbe = null;
            TitleScreen.DebugPresses = 0;
            var kb = InputSystem.AddDevice<Keyboard>("StartupProbeKeyboard");
            var endOfFrame = new WaitForEndOfFrame();
            bool down = false;
            for (float until = Time.realtimeSinceStartup + 60; !Launched && Time.realtimeSinceStartup < until;)
            {
                yield return endOfFrame;
                if (Launched) break;
                down = !down;
                InputSystem.QueueStateEvent(kb, down ? new KeyboardState(Key.DownArrow) : new KeyboardState());
            }
            // (A fresh press needs every key up on the frame before it, for the title's any-key: if Down is held, let it go and
            // press a frame later, still while the screen fades.)
            if (down)
            {
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                yield return null;
                yield return endOfFrame;
            }
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Space)); // (lands in the next frame: a fresh press)
            yield return null;
            yield return endOfFrame;
            bool blocked = false;
            string under = "nothing";
            if (UnityEngine.EventSystems.EventSystem.current is UnityEngine.EventSystems.EventSystem es)
            {
                var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = new Vector2(Screen.width / 2f, Screen.height / 2f) }, hits);
                if (hits.Count > 0)
                {
                    under = hits[0].gameObject.name;
                    blocked = hits[0].gameObject.GetComponentInParent<LoadingScreen>() != null && LoadingScreen.Visible;
                }
            }
            // Held across the end: input opens only by the fallback, 2 s after the screen went (it is let go after).
            for (float until = Time.realtimeSinceStartup + 6; !InputReady && Time.realtimeSinceStartup < until;) yield return null;
            float readyAfterGone = InputReady && LoadingScreen.DebugGoneRealtime >= 0 ? Time.realtimeSinceStartup - LoadingScreen.DebugGoneRealtime : -1;
            for (int i = 0; i < 3; i++) yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            for (int i = 0; i < 3; i++) yield return null;
            int early = TitleScreen.DebugPresses;
            // (The fresh press closes the title and stops its wall's fill: that fill is read first, JAK-199.)
            yield return RecordLaunchFill();
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.Space));
            for (int i = 0; i < 3; i++) yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            yield return null;
            int after = TitleScreen.DebugPresses - early;
            // What counts as held: Caps Lock on (it may read as down while it is on) doesn't; J does (keys the menu, open by now, doesn't read).
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.CapsLock));
            yield return null;
            yield return null;
            bool capsNotHeld = NothingHeld();
            InputSystem.QueueStateEvent(kb, new KeyboardState(Key.J));
            yield return null;
            yield return null;
            bool jHeld = !NothingHeld();
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            for (int i = 0; i < 3; i++) yield return null;
            InputSystem.RemoveDevice(kb);
            _keysProbe = (early, after, blocked, under, readyAfterGone, capsNotHeld, jHeld);
        }
#endif

        /// <summary>
        /// `-startupcheck &lt;folder&gt; -startupmutant throwstep` (JAK-197): a step of launch threw. The loading screen stays up with
        /// a line saying the game couldn't start and where the log is; the exception is logged once, with its stack; the game
        /// stays held; then Esc, pressed on a test keyboard, quits (exit code 1, after "loading: Esc after a failed launch").
        /// Started from DuelController.LaunchFailed, before the exception reaches Unity's log.
        /// </summary>
        private IEnumerator StartupFailCheck(string folder, string message)
        {
            Directory.CreateDirectory(folder);
            int bad = 0, logged = 0, withStack = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"startup check: {(ok ? "ok  " : "FAIL")} {what}"); }
            void Count(string text, string stack, LogType type)
            {
                if (type != LogType.Exception || !text.Contains(message)) return;
                logged++;
                if (!string.IsNullOrWhiteSpace(stack)) withStack++;
            }
            Application.logMessageReceived += Count;
            for (float until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;) yield return null;
            Application.logMessageReceived -= Count;
            var log = Application.consoleLogPath;
            var shown = LoadingScreen.DebugShownWord ?? "";
            Report("after a failed step the loading screen is still on screen (not a blank window over a dead game)", LoadingScreen.Visible);
            Report($"it says the game couldn't start and where the log is: \"{shown}\" (the log: {log})",
                shown.Contains("couldn't start") && !string.IsNullOrEmpty(log) && shown.Contains(log));
            Report($"the exception was logged once, with its stack ({logged} logged, {withStack} with a stack)", logged == 1 && withStack == 1);
            Report($"the game stays held: launch isn't done (Launched {Launched}), DuelController.Update held {(LaunchHeld.TryGetValue("DuelController.Update", out var h) ? h : 0)} times",
                !Launched && h >= 1);
            Debug.Log($"startup check: done ({bad} failed); pressing Esc on a test keyboard: the app must quit now, exit code 1");
#if ENABLE_INPUT_SYSTEM
            var keys = InputSystem.AddDevice<Keyboard>("StartupFailKeys");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
#endif
            for (float until = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < until;) yield return null;
            Debug.Log("startup check: FAIL Esc after a failed launch didn't quit within 5 s");
            Application.Quit(2);
        }

        /// <summary>The listing before JAK-108, for comparison: one Directory.GetFiles per extension.</summary>
        private static HashSet<uint> OldThreeListings(string folder)
        {
            var set = new HashSet<uint>();
            foreach (var ext in new[] { ".jpg", ".png", ".jpeg" })
                foreach (var file in Directory.GetFiles(folder, "*" + ext))
                    if (uint.TryParse(Path.GetFileNameWithoutExtension(file), out var code)) set.Add(code);
            return set;
        }
    }
}

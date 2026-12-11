#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s reachability tour, lifted out of row 41 for C4c's parts (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md
    /// E.10.7): on a screen the frame covers, every click target is reached by the frame (a list's own rows by its highlight).
    /// Row 41 calls it as before (its line is the same); a part calls it through <see cref="PadEditorKit.Tour"/>.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// The tour of one screen: its line ("name: N targets, ...", with MISSED and NEVER HIGHLIGHTED when any) in
        /// <see cref="PadEditorKit.TourLine"/>, and whether nothing was missed in <see cref="PadEditorKit.TourOk"/>.
        /// </summary>
        private IEnumerator PadTour(PadEditorKit k, string name, RectTransform root, bool list, bool vertical, Func<RectTransform, string?> named)
        {
            k.TourLine = "";
            k.TourOk = false;
            string LabelOf(RectTransform rt) => rt.GetComponentInChildren<Text>()?.text ?? "";
            yield return k.Engage();
            var reached = new HashSet<RectTransform>();
            var queue = new Queue<RectTransform>();
            var dirs = vertical ? new[] { GamepadButton.DpadUp, GamepadButton.DpadDown } : new[] { GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadRight };
            if (list)
            {
                // A list's screen: the frame gets out only as a player's does, past the list's edges (each way, from the list).
                foreach (var dir in dirs)
                {
                    PadFocus.DebugGoIn();
                    yield return k.Frames(1);
                    for (int n = 0; n < 60 && !PadFocus.DebugListOut; n++) yield return k.Move(dir);
                    if (PadFocus.DebugListOut && PadFocus.Current is RectTransform seed && reached.Add(seed)) queue.Enqueue(seed);
                }
            }
            else if (PadFocus.Current is RectTransform first) { reached.Add(first); queue.Enqueue(first); }
            int guard = 0;
            while (queue.Count > 0 && guard++ < 150)
            {
                var from = queue.Dequeue();
                foreach (var dir in dirs)
                {
                    if (from == null) break;
                    if (list) PadFocus.DebugGoOut();
                    PadFocus.FocusOn(from);
                    yield return k.Frames(1);
                    if (PadFocus.Current != from) break;
                    yield return k.Move(dir);
                    var now = PadFocus.Current;
                    if (now != null && now.IsChildOf(root) && reached.Add(now)) queue.Enqueue(now);
                }
            }
            ClickTargets.Invalidate();
            var targets = ClickTargets.Find().Where(t => t.Rect.IsChildOf(root)).Select(t => t.Rect).Concat(PadFocus.DebugItems().Select(i => i.rt)).Distinct().ToList();
            var seenRows = new HashSet<string>();
            string RowKey(ArrowNavRow r) => r.Index >= 0 ? "#" + r.Index : LabelOf((RectTransform)r.transform) + "@" + r.GetInstanceID();
            int direct = 0, inside = 0, rows = 0, byName = 0;
            var missed = new List<string>();
            var names = new List<string>();
            foreach (var t in targets)
            {
                if (t == null) continue;
                if (reached.Contains(t)) direct++;
                else if (reached.Any(r => r != null && t.IsChildOf(r))) inside++;
                else if (list && t.TryGetComponent<ArrowNavRow>(out var mark)) { rows++; seenRows.Add(RowKey(mark)); }
                else if (named(t) is string n) { byName++; names.Add(n); }
                else if (t.GetComponent<ScrollRect>() != null) { byName++; names.Add("its scroll view: the right stick"); }
                else missed.Add(LabelOf(t).Length > 0 ? LabelOf(t) : t.name);
            }
            // A list's own rows (the ones on screen as the tour classed them): its highlight walked through them, each lit once
            // at least. Up and Left to its start; then a list goes down its rows, a grid (or a screen's own focus) snakes.
            var litRows = new HashSet<string>();
            void Note()
            {
                foreach (var r in root.GetComponentsInChildren<ArrowNavRow>())
                    if ((r.Index >= 0 && r.Index == ArrowNav.LastStep) || ArrowNav.LastMarked == r.transform) litRows.Add(RowKey(r));
            }
            IEnumerator Sweep(GamepadButton dir, int max, bool note)
            {
                int same = 0, last = int.MinValue;
                for (int n = 0; n < max && same < 2; n++)
                {
                    PadFocus.DebugGoIn();
                    k.State(new GamepadState().WithButton(dir));
                    yield return k.Frames(2);
                    k.State(new GamepadState());
                    yield return k.Frames(2);
                    if (note) Note();
                    if (PadFocus.DebugListOut) break;
                    int now = ArrowNav.LastStep ^ (ArrowNav.LastMarked != null ? ArrowNav.LastMarked.GetInstanceID() : 0);
                    same = now == last ? same + 1 : 0;
                    last = now;
                }
                PadFocus.DebugGoIn();
            }
            if (list && seenRows.Count > 0)
            {
                int n = seenRows.Count + 3;
                yield return Sweep(GamepadButton.DpadUp, n, false);
                yield return Sweep(GamepadButton.DpadLeft, n, false);
                Note();
                // (Rows the step helpers number, stepped as a list; a screen's own focus, or a grid, snakes.)
                if ((ArrowNav.LastHelper == "list" || ArrowNav.LastHelper == "rows") && seenRows.All(x => x.StartsWith("#")))
                {
                    // From where the highlight is, up to the first row seen, then down to the last (one row a press).
                    var nums = seenRows.Where(x => x.StartsWith("#")).Select(x => int.Parse(x.Substring(1))).ToList();
                    int lo = nums.Count > 0 ? nums.Min() : 0, hi = nums.Count > 0 ? nums.Max() : 0;
                    for (int s = 0; s < 400 && ArrowNav.LastStep > lo; s++)
                    {
                        int was = ArrowNav.LastStep;
                        yield return Sweep(GamepadButton.DpadUp, 1, true);
                        if (ArrowNav.LastStep == was) break;
                    }
                    for (int s = 0; s < 400 && ArrowNav.LastStep < hi; s++)
                    {
                        int was = ArrowNav.LastStep;
                        yield return Sweep(GamepadButton.DpadDown, 1, true);
                        if (ArrowNav.LastStep == was) break;
                    }
                }
                else
                    for (int r = 0; r < n && seenRows.Any(x => !litRows.Contains(x)); r++)
                    {
                        yield return Sweep(r % 2 == 0 ? GamepadButton.DpadRight : GamepadButton.DpadLeft, n, true);
                        yield return Sweep(GamepadButton.DpadDown, 1, true);
                    }
            }
            var unlit = seenRows.Where(x => !litRows.Contains(x)).ToList();
            k.TourLine = $"{name}: {targets.Count} targets, {direct} reached, {inside} inside a reached item, {rows} the list's own (its highlight lit {seenRows.Count - unlit.Count} of {seenRows.Count}), {byName} named ({string.Join(", ", names.Distinct())})"
                         + (missed.Count > 0 ? $"; MISSED {string.Join(", ", missed.Distinct())}" : "")
                         + (unlit.Count > 0 ? $"; NEVER HIGHLIGHTED {string.Join(", ", unlit)}" : "");
            k.TourOk = missed.Count == 0 && unlit.Count == 0 && targets.Count > 0;
        }

        /// <summary>Frames until <paramref name="done"/> holds, at most <paramref name="frames"/>.</summary>
        private static IEnumerator PadUntil(Func<bool> done, int frames)
        {
            for (int i = 0; i < frames && !done(); i++) yield return null;
        }

        /// <summary>A part's screenshot: pad-&lt;part&gt;-&lt;name&gt;-&lt;w&gt;x&lt;h&gt;.png in the run's folder (listed at the end of the run).</summary>
        private static IEnumerator PadKitShot(PadEditorKit k, List<string> shots, string name)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(k.Folder, $"pad-{(k.Part.Length > 0 ? k.Part : "part")}-{name}-{Screen.width}x{Screen.height}.png");
            ScreenCapture.CaptureScreenshot(path);
            shots.Add(path);
            yield return null;
            yield return null;
        }
    }
}
#endif

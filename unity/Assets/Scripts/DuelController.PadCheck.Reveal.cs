#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck -padrows reveal` (JAK-119, docs/dev/CYBER-JAR-TRAY-SPEC-2026-12-17.md, Part U's P rows): the summon form by the
    /// check's test gamepad, on staged free duels (Cyber Jar flipped, three monsters to summon). Every move is a real press
    /// (A, B, X, Y, Start, the D-pad); nothing is focused by hand.
    /// P1 the frame starts on the first row and the D-pad never leaves the form (nothing under it takes the frame), and the hint
    /// strip has the form's own words, A choose, X confirm, B back first (JAK-130; P3: B says "cancel move" while one is pending);
    /// P2 A flips a switch; P3 a move by A, D-pad, A, and B closes a pending move only; P4 X confirms; P5 Start on the form pauses and
    /// confirms nothing (owner, 2026-12-18: only X confirms), and Start again resumes;
    /// P6 Y reads a card and B closes the reader, back on the form; P7 during the tray's fan (the form not drawn yet) X does
    /// nothing to it and Start pauses as it does today; P8 the same staged duel by mouse and by pad gives byte-equal
    /// ResponseLogs; P9 the Cursor style reaches every target of the form.
    /// Mutants (`-padmutant`): p:noflip (P2, and P8: the pad's log lacks the flip), p:noconfirm (P4), p:blindconfirm (P7),
    /// p:startconfirm (P5: Start confirms the form, as before the owner's decision), p:oldlegend (P1, P3: any dialog's words, "X pin").
    /// Each mutant is on for the pad rounds only; the mouse round (P8's reference) runs with none.
    /// </summary>
    public sealed partial class DuelController
    {
        partial void PadRowsReveal(PadEditorKit k, ref IEnumerator? rows) { rows = PadRevealRows(k); }

        private static readonly Dictionary<string, string> PadRevealMutantRows = new Dictionary<string, string>
        {
            ["p:noflip"] = "P2, P8", ["p:noconfirm"] = "P4", ["p:blindconfirm"] = "P7", ["p:startconfirm"] = "P5", ["p:oldlegend"] = "P1, P3",
        };

        private IEnumerator PadRevealRows(PadEditorKit k)
        {
            var mutant = PadMutantArg;
            var was = BoardView.DebugRevealMutant;
            var oldSpeed = speedIndex;
            var oldStyle = PadSettings.Style;
            bool oldPaused = _paused;
            try
            {
                BoardView.DebugRevealMutant = mutant.StartsWith("p:", StringComparison.Ordinal) ? mutant : "";
                if (BoardView.DebugRevealMutant.Length > 0)
                    Debug.Log($"pad check: MUTANT \"{mutant}\" (rows {(PadRevealMutantRows.TryGetValue(mutant, out var rowsNamed) ? rowsNamed : "(none: an unknown p: name)")} must fail)");
                PadSettings.Style = PadStyle.Highlight; // (the rows are the Highlight style's: the frame, A on the framed thing)
                yield return k.Frames(3);
                yield return PadRevealBody(k);
            }
            finally
            {
                BoardView.DebugRevealMutant = was;
                PadSettings.Style = oldStyle;
                speedIndex = oldSpeed;
                _paused = oldPaused;
                _view.DebugHoldCheckField(false);
                UpdateControls();
            }
        }

        private IEnumerator PadRevealBody(PadEditorKit k)
        {
            var report = k.Report;
            IEnumerator Press(GamepadButton b)
            {
                k.State(new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(3);
            }
            RectTransform? Root() => _view.DebugFormRoot;
            bool InForm(RectTransform? rt) => rt != null && Root() != null && rt.IsChildOf(Root()!);
            string Name(RectTransform? rt) => rt == null ? "(none)" : rt.name + (rt.parent != null ? "<" + rt.parent.name : "");
            Vector2 Center(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            // The D-pad toward a target, one press at a time (never PadFocus.FocusOn): true when the frame is on it.
            IEnumerator NavTo(Func<RectTransform?> target, List<string> path, Action<bool> done)
            {
                for (int i = 0; i < 16; i++)
                {
                    var t = target();
                    var at = PadFocus.Current;
                    if (at == null) { yield return k.Engage(); at = PadFocus.Current; } // (a redraw took the framed thing away)
                    if (t == null || at == null) break;
                    if (at == t) { done(true); yield break; }
                    var d = Center(t) - Center(at);
                    bool horizontal = Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f || Mathf.Abs(d.y) < 12;
                    var b = horizontal ? (d.x > 0 ? GamepadButton.DpadRight : GamepadButton.DpadLeft) : (d.y > 0 ? GamepadButton.DpadUp : GamepadButton.DpadDown);
                    yield return Press(b);
                    if (PadFocus.Current == at) // blocked that way: the other axis
                    {
                        b = !horizontal ? (d.x >= 0 ? GamepadButton.DpadRight : GamepadButton.DpadLeft) : (d.y >= 0 ? GamepadButton.DpadUp : GamepadButton.DpadDown);
                        yield return Press(b);
                    }
                    path.Add(b.ToString().Replace("Dpad", ""));
                }
                done(PadFocus.Current != null && PadFocus.Current == target());
            }
            // The strip's first three entries (never dropped), in the bindings' own labels, and no word of another context.
            string Strip() => ControllerSupport.DebugLegend.Replace("\n", " ");
            bool StripIs(string back) => Strip().StartsWith($"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.RightClick)}  confirm  ·  "
                                                            + $"{ControllerBindings.Label(PadAction.Back)}  {back}  ·  ", StringComparison.Ordinal) && !Strip().Contains("  pin");
            FormColumnOf Col(int n) => new FormColumnOf(_view.DebugFormColumns.Where(x => x.Entry >= 0).ElementAtOrDefault(n));

            // ---- Round 0 (Normal speed): P7 during the fan, alone (a form confirmed by mistake there spoils no other row) --------
            List<byte[]>? padLog = null;
            yield return RStage("P fan", RYourTop, RTheirTop, RFieldA());
            var c = _rctx;
            if (c == null) { report("P7. the staged duel (Cyber Jar flipped) did not start", false); yield break; }
            speedIndex = NormalSpeed; // the fan takes a moment: P7's window
            UpdateControls();
            _view.Prompt.ClickChoice(c.Trigger);
            yield return k.Until(() => _view.FormShown, 900);
            {
                // P7: the form exists but is not drawn yet (its tray is fanning in).
                bool inFan = _view.FormShown && !_view.FormVisible;
                int plans0 = _human!.PlansCompleted;
                bool paused0 = _paused;
                yield return Press(GamepadButton.West);  // X
                bool afterX = _human.PlansCompleted == plans0 && _view.FormShown;
                yield return Press(GamepadButton.Start); // Start: pauses, as today
                bool pausedByStart = _paused != paused0;
                bool stillUp = _human.PlansCompleted == plans0 && _view.FormShown;
                bool frameOut = !InForm(PadFocus.Current);
                yield return Press(GamepadButton.Start); // and resumes
                bool resumed = _paused == paused0;
                bool fanStill = _view.FormShown && !_view.FormVisible;
                report($"P7. during the tray's fan (form not drawn yet: {inFan}, still {fanStill} after the presses) X confirms nothing ({afterX}); Start pauses ({pausedByStart}) "
                    + $"and confirms nothing ({stillUp}), Start again resumes ({resumed}); the frame is not on the hidden form ({frameOut}: {Name(PadFocus.Current)})",
                    inFan && afterX && pausedByStart && stillUp && resumed && frameOut);
                yield return k.Until(() => _view.FormVisible || !_view.FormShown, 600);
                if (_view.FormShown) _view.DebugFormConfirm();
                _paused = false;
                yield return k.Until(() => _view.Prompt.Current?.Prompt is IdlePrompt, 900);
            }

            // ---- Round 1 (fast): P1, P2, P3, P6, P4 (X) --------------------------------------------------------------------
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            yield return RStage("P pad", RYourTop, RTheirTop, RFieldA());
            c = _rctx;
            if (c == null) { report("P1. the staged duel (Cyber Jar flipped) did not start", false); yield break; }
            int answersFrom = _recording?.Responses.Count ?? 0;
            _view.Prompt.ClickChoice(c.Trigger);
            yield return k.Until(() => _view.FormVisible, 600);
            yield return k.Frames(4);
            yield return k.Engage();
            yield return k.Frames(2);
            if (!_view.FormVisible) { report("P1. no summon form after Cyber Jar's flip", false); yield break; }
            {
                // P1: the frame starts on the first row (its other switch segment) and 24 D-pad moves stay in the form.
                var start = PadFocus.Current;
                var first = Col(0);
                bool onFirstRow = start != null && first.Ok && (start == first.Segment("Set") || start == first.Chip || start == first.Card);
                var seen = new HashSet<RectTransform>();
                bool left = false;
                foreach (var dir in new[] { GamepadButton.DpadRight, GamepadButton.DpadDown, GamepadButton.DpadLeft, GamepadButton.DpadUp })
                    for (int i = 0; i < 6; i++)
                    {
                        yield return Press(dir);
                        var at = PadFocus.Current;
                        if (at != null) seen.Add(at);
                        if (!InForm(at)) left = true;
                    }
                bool phaseShut = !_view.PhasePickerOpen, words = StripIs("back");
                report($"P1. the form is the pad's modal: the frame starts on {Name(start)} (the first row {onFirstRow}); 24 D-pad moves visit {seen.Count} things, "
                    + $"{(left ? "and LEAVE the form" : "all in the form")}; nothing under it acted (phase bar shut {phaseShut}); the strip says the form's words ({words}): \"{Strip()}\"",
                    onFirstRow && !left && seen.Count >= 4 && phaseShut && words);
            }
            {
                // P2: D-pad to the first monster's Set, A flips it.
                var path = new List<string>();
                bool there = false;
                yield return NavTo(() => Col(0).Segment("Set"), path, ok => there = ok);
                string before = Col(0).Selected;
                yield return Press(GamepadButton.South);
                string after = Col(0).Selected;
                report($"P2. D-pad to {RevealName(Col(0).Code)}'s Set ({there}; {string.Join(" ", path)}), A: \"{before}\" -> \"{after}\"", there && before == "Attack" && after == "Set");
            }
            {
                // P3: a move by A on the third monster's chip, the D-pad to the free zone 4's "Move here", A. Then B with nothing pending
                // does nothing; A on the chip again and B closes that move only.
                var path = new List<string>();
                bool onChip = false, onSlot = false, onChip2 = false;
                int zone0 = Col(2).Zone(_view);
                yield return NavTo(() => Col(2).Chip, path, ok => onChip = ok);
                yield return Press(GamepadButton.South);
                bool moving = _view.FormMoving == Col(2).Entry;
                RectTransform? Slot() => Root()?.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "MoveHere4");
                bool slotShown = Slot() != null;
                yield return NavTo(Slot, path, ok => onSlot = ok);
                yield return Press(GamepadButton.South);
                int zone1 = Col(2).Zone(_view);
                yield return Press(GamepadButton.East); // B, nothing pending
                bool bNothing = _view.FormShown && !_view.PhasePickerOpen && _view.FormMoving < 0;
                yield return NavTo(() => Col(2).Chip, path, ok => onChip2 = ok);
                yield return Press(GamepadButton.South);
                bool moving2 = _view.FormMoving == Col(2).Entry, wordsMoving = StripIs("cancel move");
                string stripMoving = Strip();
                // The shot with a move pending (the "Move here" slots lit).
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(k.Folder, $"reveal-pad-{Screen.width}x{Screen.height}.png"));
                yield return k.Frames(3);
                yield return Press(GamepadButton.East);
                bool cancelled = _view.FormMoving < 0 && _view.FormShown && Col(2).Zone(_view) == 4, wordsAfter = StripIs("back");
                report($"P3. A on {RevealName(Col(2).Code)}'s chip ({onChip}): moving {moving}; D-pad to \"Move here\" zone 4 ({slotShown}, {onSlot}), A: zone {zone0} -> {zone1}; "
                    + $"B with nothing pending: form up, no phase bar ({bNothing}); A on the chip again ({onChip2}) then B: the move closes, the zone stays ({cancelled}); the strip while moving ({wordsMoving}): \"{stripMoving}\", then B \"back\" again ({wordsAfter}); path {string.Join(" ", path)}",
                    onChip && moving && slotShown && onSlot && zone1 == 4 && bNothing && onChip2 && moving2 && cancelled && wordsMoving && wordsAfter);
            }
            {
                // P6: Y on a form card reads it; B closes the reader and the frame is back on the form.
                var path = new List<string>();
                bool onCard = false;
                yield return NavTo(() => Col(1).Card, path, ok => onCard = ok);
                yield return Press(GamepadButton.North);
                yield return k.Frames(4);
                bool opened = _view.ReaderOpen;
                yield return Press(GamepadButton.East);
                yield return k.Frames(4);
                bool closed = !_view.ReaderOpen && _view.FormShown;
                yield return k.Engage();
                bool back = InForm(PadFocus.Current);
                report($"P6. D-pad to {RevealName(Col(1).Code)}'s card ({onCard}), Y: the reader opens ({opened}); B closes it, the form still up ({closed}); the frame back on the form ({back}: {Name(PadFocus.Current)})",
                    onCard && opened && closed && back);
            }
            {
                // P4: X confirms; the plan answers every prompt, none is drawn.
                int plans0 = _human!.PlansCompleted, drawn = 0;
                var confirmed = _human.Current;
                yield return Press(GamepadButton.West);
                var until = Time.realtimeSinceStartup + 20;
                while (Time.realtimeSinceStartup < until && _human.PlansCompleted == plans0)
                {
                    if (_human.Current != null && _human.Current != confirmed && !_human.PlanActive) drawn++;
                    yield return null;
                }
                bool done = _human.PlansCompleted == plans0 + 1;
                if (!done && _view.FormShown) _view.DebugFormConfirm(); // (a failed row: confirm by hand so the duel goes on)
                report($"P4. X on the form confirms: plans completed {_human.PlansCompleted - plans0}, prompts drawn meanwhile {drawn}", done && drawn == 0);
                yield return k.Until(() => _view.Prompt.Current?.Prompt is IdlePrompt, 900);
                padLog = _recording?.Responses.Skip(answersFrom).Select(r => r.ToArray()).ToList();
            }

            // ---- Round 2 (fast): P9 in the Cursor style, then P5 (Start pauses) ---------------------------------------------------
            yield return RStage("P Start", RYourTop, RTheirTop, RFieldA());
            c = _rctx;
            if (c == null) { report("P5. the staged duel (Cyber Jar flipped) did not start", false); yield break; }
            _view.Prompt.ClickChoice(c.Trigger);
            yield return k.Until(() => _view.FormVisible, 600);
            yield return k.Frames(4);
            {
                // P9: in the Cursor style every clickable of the form (switches, chips, Confirm, ghosts, cards) is a target.
                PadSettings.Style = PadStyle.Cursor;
                k.Mouse(k.Park, false, false);
                yield return k.Frames(4);
                ClickTargets.Invalidate();
                var targets = new HashSet<Component>(ClickTargets.Find().Select(t => t.Handler));
                var clickables = Root() != null ? Root()!.GetComponentsInChildren<Clickable>().Where(x => x.isActiveAndEnabled).ToList() : new List<Clickable>();
                var missed = clickables.Where(x => !targets.Contains(x)).Select(x => x.name).ToList();
                report($"P9. the Cursor style reaches every target of the form: {clickables.Count - missed.Count} of {clickables.Count}{(missed.Count > 0 ? $" (missed: {string.Join(", ", missed)})" : "")}",
                    clickables.Count >= 8 && missed.Count == 0);
                PadSettings.Style = PadStyle.Highlight;
                yield return k.Frames(3);
                yield return k.Engage();
            }
            {
                // P5 (owner, 2026-12-18: only X confirms): Start on the live form pauses and confirms nothing; Start again resumes.
                int plans0 = _human!.PlansCompleted;
                bool live = _view.FormVisible, paused0 = _paused;
                yield return Press(GamepadButton.Start);
                yield return k.Frames(20); // (a confirm would have completed its plan by now: P4's takes fewer frames at this speed)
                bool pausedByStart = _paused != paused0;
                bool nothing = _human.PlansCompleted == plans0 && _view.FormShown && _view.FormVisible;
                yield return Press(GamepadButton.Start);
                yield return k.Frames(4);
                bool resumed = _paused == paused0;
                bool stillUp = _human.PlansCompleted == plans0 && _view.FormShown;
                report($"P5. Start on the form (drawn: {live}) pauses ({pausedByStart}) and confirms nothing ({nothing}: plans completed {_human.PlansCompleted - plans0}); "
                    + $"Start again resumes ({resumed}) with the form still up ({stillUp})",
                    live && pausedByStart && nothing && resumed && stillUp);
                _paused = false;
                if (_view.FormShown) _view.DebugFormConfirm();
                yield return k.Until(() => _view.Prompt.Current?.Prompt is IdlePrompt, 600);
            }

            // ---- Round 3: the same changes by mouse (the form's own click handlers, no mutant): P8 ------------------------
            var padMutant = BoardView.DebugRevealMutant;
            BoardView.DebugRevealMutant = "";
            yield return RStage("P mouse", RYourTop, RTheirTop, RFieldA());
            c = _rctx;
            if (c == null) { report("P8. the staged duel (Cyber Jar flipped) did not start", false); yield break; }
            int mouseFrom = _recording?.Responses.Count ?? 0;
            _view.Prompt.ClickChoice(c.Trigger);
            yield return k.Until(() => _view.FormVisible, 600);
            yield return k.Frames(2);
            if (_view.FormVisible)
            {
                _view.DebugFormSetPosition(Col(0).Entry, 0x8);
                _view.DebugFormChip(Col(2).Entry);
                _view.DebugFormZone(4);
                _view.DebugFormConfirm();
            }
            yield return k.Until(() => _human?.PlansCompleted == 1 && _view.Prompt.Current?.Prompt is IdlePrompt, 600);
            var mouseLog = _recording?.Responses.Skip(mouseFrom).Select(r => r.ToArray()).ToList();
            BoardView.DebugRevealMutant = padMutant;
            bool equal = padLog != null && mouseLog != null && padLog.Count == mouseLog.Count && padLog.Zip(mouseLog, (a, b) => a.SequenceEqual(b)).All(x => x);
            string Hex(List<byte[]>? log) => log == null ? "(none)" : string.Join(" ", log.Select(r => BitConverter.ToString(r).Replace("-", "")));
            report($"P8. by pad and by mouse the same staged duel gives byte-equal ResponseLogs ({padLog?.Count ?? 0} and {mouseLog?.Count ?? 0} answers): {equal}; pad {Hex(padLog)}"
                + (equal ? "" : $"; mouse {Hex(mouseLog)}"), equal && (padLog?.Count ?? 0) >= 7);
        }

        /// <summary>A form column as the pad rows read it (fresh each time: the form redraws on every change).</summary>
        private readonly struct FormColumnOf
        {
            private readonly BoardView.FormColumnShown? _c;
            public FormColumnOf(BoardView.FormColumnShown? c) { _c = c; }
            public bool Ok => _c != null;
            public uint Code => _c?.Code ?? 0;
            public int Entry => _c?.Entry ?? -1;
            public string Selected => _c?.Selected ?? "";
            public RectTransform? Chip => _c?.Chip;
            public RectTransform? Card => _c?.Card;
            public RectTransform? Segment(string word) => _c?.Segments.Where(s => s.seg != null && s.seg.name == word).Select(s => s.seg).FirstOrDefault();
            public int Zone(BoardView view) => _c == null ? -1 : view.FormShownFor?.Entries.ElementAtOrDefault(_c.Entry)?.Zone ?? -1;
        }
    }
}
#endif

#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s duel board rows (JAK-75 stage C2, docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.7 (1), E.8, F): rows 49 to
    /// 73. One staged duel (fixed seed and decks, the opponent first, Chain prompts On) is played three times through the real
    /// input path: once by mouse clicks at 1280x720, then by the test gamepad at 1280x720 (with every board row's checks on the
    /// way, none of which answers anything) and again at 1920x1080 (screenshots); the three ResponseLogs must match byte for
    /// byte. Then a CPU-vs-CPU duel (roaming), a four-bot tag duel (every card and pile reached by the D-pad) and the Cursor
    /// style on the board. No card pictures (the check's empty art folder); the window goes back on every way out.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>What the board rows need from -padcheck's run (its test devices and helpers).</summary>
        private sealed class PadBoardKit
        {
            public Action<string, bool> Report = null!;
            public Func<int, IEnumerator> Frames = null!;
            public Func<GamepadButton, IEnumerator> Press = null!;
            public Action<GamepadState> State = null!;
            /// <summary>The test mouse to a point (screen pixels), its left button down or up.</summary>
            public Action<Vector2, bool> Mouse = null!;
            public Func<IEnumerator> Engage = null!;
            public Func<float> FrameError = null!;
            public Func<Vector2, Vector2, Vector2> ExpectSnap = null!;
            public Func<float> CanvasScale = null!;
            public Action RestoreWindow = null!;
            public Gamepad Pad = null!;
            public Vector2 Park;
            public string Folder = "";
        }

        private const uint PbCeltic = 91152256, PbBlueEyes = 89631139, PbMst = 5318639, PbMirror = 44095762, PbWaboku = 12607053, PbStratos = 40044918;
        private const string PbDeck = "padcheck-plain";
        /// <summary>Row 72's probe writes here (so the allocation isn't optimised away).</summary>
        private static byte[]? DebugSink;
        private static float DebugSinkF;

        private IEnumerator PadBoardRows(PadBoardKit k)
        {
            var report = k.Report;
            var boardShots = new List<string>();
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                var path = Path.Combine(k.Folder, $"pad-board-{name}-{Screen.width}x{Screen.height}.png");
                ScreenCapture.CaptureScreenshot(path);
                boardShots.Add(path);
                yield return null;
                yield return null;
            }
            IEnumerator Until(Func<bool> done, float seconds)
            {
                float until = Time.realtimeSinceStartup + seconds;
                while (!done() && Time.realtimeSinceStartup < until) yield return null;
            }
            Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            Rect ScreenRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var w in c)
                {
                    var p = RectTransformUtility.WorldToScreenPoint(null, w);
                    x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y);
                }
                return Rect.MinMaxRect(x0, y0, x1, y1);
            }
            string Short(string s) => s.Length > 70 ? s.Substring(0, 70) + "..." : s;

            // The decks: forty Celtic Guardians each (a vanilla: no effects of its own to ask about), in this run's scratch library.
            var plain = new Deck { Name = PbDeck };
            for (int i = 0; i < 40; i++) plain.Main.Add(PbCeltic);
            _library.Save(plain);
            _library.Refresh();
            int ryo = Math.Max(0, _roster.FindIndex(p => p.Id == "rookie-ryo"));

            // The staged duel: theirs first (your turn 2 has a Battle Phase), Chain prompts On (Waboku, set, can always respond).
            void Stage()
            {
                _checkSetup = new List<PlacedCard>
                {
                    new PlacedCard(0, PbBlueEyes, Location.MZone, 1, Position.FaceUpAttack),
                    new PlacedCard(0, PbBlueEyes, Location.MZone, 3, Position.FaceUpAttack),
                    new PlacedCard(0, PbWaboku, Location.SZone, 2, Position.FaceDownAttack | Position.FaceDownDefense),
                    new PlacedCard(0, PbStratos, Location.Hand),
                    new PlacedCard(0, PbMst, Location.Hand),
                    new PlacedCard(1, PbCeltic, Location.MZone, 2, Position.FaceUpAttack),
                    new PlacedCard(1, PbMirror, Location.SZone, 2, Position.FaceDownAttack | Position.FaceDownDefense),
                };
                _pickCharacter[0] = -1;
                _pickDeck[0] = PbDeck;
                _pickCharacter[1] = ryo;
                _pickDeck[1] = PbDeck;
                seed = 77;
                _paused = false;
                _nextFirstPlayer = 1;
                NewDuel();
                if (_human != null) _human.Presenter.Mode = ResponseMode.On;
                speedIndex = Speeds.Length - 1;
                UpdateControls();
            }

            // ---- Finding the things a decision is answered with ----------------------------------------------------------
            RectTransform? HandView(uint code)
            {
                var hand = _board.Players[0].Hand;
                for (int i = 0; i < hand.Count; i++) if (hand[i]?.Code == code) return _view.ViewAt(0, Location.Hand, i);
                return null;
            }
            RectTransform? MonsterView(int owner, uint code)
            {
                var mons = _board.Players[owner].Monsters;
                for (int i = 0; i < mons.Count; i++) if (mons[i]?.Code == code) return _view.ViewAt(owner, Location.MZone, i);
                return null;
            }
            RectTransform? Named(RectTransform? root, string name)
            {
                if (root == null) return null;
                foreach (var t in root.GetComponentsInChildren<RectTransform>()) if (t.name == name && t.gameObject.activeInHierarchy) return t;
                return null;
            }
            // A disc's hit area (what the focus frames and A clicks): its "Fill".
            RectTransform? Disc(RectTransform? root, string label) => Named(Named(root, "Disc " + label), "Fill");
            RectTransform? ChoiceView(ChoiceSet set, Func<CardRef, bool> which)
            {
                foreach (var c in set.Choices) if (c.Card is { } r && which(r) && _view.ViewAt(r.Controller, r.Location, (int)r.Sequence) is RectTransform v) return v;
                return null;
            }

            // ---- The pad's way to a thing: the D-pad toward it (the board's rows, the overlays' search), A on it ------------
            bool navOk = false;
            int navPresses = 0;
            var navTrace = new List<string>();
            IEnumerator NavigateTo(Func<RectTransform?> find, int max = 40)
            {
                navOk = false;
                navTrace.Clear();
                var visits = new Dictionary<string, int>();
                for (int i = 0; i < max; i++)
                {
                    var target = find();
                    if (target == null) { yield return k.Frames(2); continue; }
                    var cur = PadFocus.Current;
                    if (cur == null) { yield return k.Engage(); continue; }
                    if (cur == target) { navOk = true; yield break; }
                    var d = Centre(target) - Centre(cur);
                    var xs = d.x > 0 ? GamepadButton.DpadRight : GamepadButton.DpadLeft;
                    var ys = d.y > 0 ? GamepadButton.DpadUp : GamepadButton.DpadDown;
                    // Another row (more than half a card away up or down): the row first; then along it. A thing seen three
                    // times already: the other way first (no going round in a circle).
                    var curKey = PadFocus.DebugCurrentKey;
                    visits[curKey] = visits.TryGetValue(curKey, out var n) ? n + 1 : 1;
                    bool rowFirst = Mathf.Abs(d.y) > 30 * k.CanvasScale() || Mathf.Abs(d.y) > Mathf.Abs(d.x);
                    if (visits[curKey] >= 3) rowFirst = !rowFirst;
                    var order = rowFirst ? new[] { ys, xs } : new[] { xs, ys };
                    bool moved = false;
                    foreach (var b in order)
                    {
                        if ((b == xs && Mathf.Abs(d.x) < 4) || (b == ys && Mathf.Abs(d.y) < 4)) continue;
                        yield return k.Press(b);
                        navPresses++;
                        yield return k.Frames(1);
                        navTrace.Add($"{b.ToString().Replace("Dpad", "")}>{PadFocus.DebugCurrentKey}");
                        if (PadFocus.Current != cur) { moved = true; break; }
                    }
                    if (!moved) yield break;
                }
            }
            IEnumerator MouseClick(RectTransform rt)
            {
                var at = Centre(rt);
                k.Mouse(at, false);
                yield return k.Frames(3);
                k.Mouse(at, true);
                yield return k.Frames(3);
                k.Mouse(at, false);
                yield return k.Frames(4);
            }

            // ---- One turn played to a plan, by mouse or by pad --------------------------------------------------------------
            // The plan: chains declined, yes/no "No", a zone the first offered; Main 1: Normal Summon Stratos, then Mystical Space
            // Typhoon on their set card, then the Battle Phase: Blue-Eyes attacks Celtic Guardian; then End. Each step is the same
            // click for both: the mouse clicks it, the pad goes there with the D-pad and presses A (B declines a chain: the usual Back).
            bool summoned = false, mstUsed = false, attacked = false;
            string wantDisc = "", wantPhase = "";
            var stepLog = new List<string>();
            (string what, Func<RectTransform?> find, GamepadButton? pad) NextStep(ChoiceSet set)
            {
                var kind = _view.Dialogs.Kind;
                if ((set.IsChain || kind == "chain") && set.CanCancel) return ("decline", () => Named(_view.Dialogs.Root, "Don't chain"), GamepadButton.East);
                if (kind == "yesno") return ("no", () => Named(_view.Dialogs.Root, "No"), null);
                if (set.Title.StartsWith("Choose a zone")) return ("zone", () => ChoiceView(set, _ => true), null);
                if (kind == "field")
                {
                    int picked = Enumerable.Range(0, set.Choices.Count).Count(_view.Prompt.IsSelected);
                    if (set.Mode == ChoiceMode.Multi && picked > 0 && set.IsValidCount(picked)) return ("confirm", () => Disc(_view.Dialogs.Root, "Confirm"), null);
                    bool attack = set.Title.StartsWith("Select the attack target");
                    return (attack ? "attack target" : "target", () => ChoiceView(set, r => r.Controller == 1 && (r.Location & 0x7f) == (attack ? Location.MZone : Location.SZone)) ?? ChoiceView(set, _ => true), null);
                }
                if (set.Prompt is IdlePrompt || set.Prompt is BattlePrompt)
                {
                    if (_view.ActionMenuOpen) return ("disc " + wantDisc, () => Disc(_view.DebugActionMenu, wantDisc), null);
                    if (_view.PhasePickerOpen) return ("phase " + wantPhase, () => Disc(_view.DebugPhasePickerRoot, wantPhase), null);
                    if (set.Prompt is IdlePrompt && !summoned) { wantDisc = "Summon"; return ("Stratos", () => HandView(PbStratos), null); }
                    if (set.Prompt is IdlePrompt && !mstUsed) { wantDisc = "Activate"; return ("MST", () => HandView(PbMst), null); }
                    if (set.Prompt is BattlePrompt && !attacked) { wantDisc = "Attack"; return ("Blue-Eyes", () => MonsterView(0, PbBlueEyes), null); }
                    wantPhase = set.Prompt is IdlePrompt ? "Battle" : "End";
                    // (By pad: B with nothing open opens the phase bar, JAK-116; Y did before. By mouse: the turn disc.)
                    return ("phases", () => _view.DebugPhaseDisc, GamepadButton.East);
                }
                return ("first " + Short(set.Title), () => _view.Dialogs.PadStart ?? ChoiceView(set, _ => true) ?? _view.Prompt.PadFirst(), null);
            }
            void Done(string what)
            {
                if (what == "disc Summon") summoned = true;
                if (what == "disc Activate") mstUsed = true;
                if (what == "disc Attack") attacked = true;
            }

            // Pad-run extras (rows 49 to 54, 57, 58, 59, 60, 64): looked at on the way, answering nothing.
            var notes = new Dictionary<string, string>();
            var oks = new Dictionary<string, bool>();
            void Note(string row, string text, bool ok) { notes[row] = text; oks[row] = ok; }
            // F2's parts (JAK-116: Y reads the card), gathered from the rows that open each place; reported together.
            var fbY = new List<string>();
            bool fbYOk = true;
            // A shot by its own name (JAK-116's: pad116-b-phases.png, pad116-hold-skip.png) in the run's folder.
            IEnumerator FbShot(string name)
            {
                yield return new WaitForEndOfFrame();
                var path = Path.Combine(k.Folder, name + ".png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log($"pad check: screenshot {path}");
                yield return null;
                yield return null;
            }
            // Y on the framed card of a pile's viewer or picker (its root): the reader on that card; then Y (or B) closes it, the frame back inside.
            IEnumerator FbReadIn(string what, RectTransform? root, GamepadButton closeWith)
            {
                var view = PadFocus.Current != null ? PadFocus.Current.GetComponent<CardView>() : null;
                yield return Until(() => view != null && CardView.PointerCard == view && CardView.Hovered.code != 0, 1f);
                uint want = view != null && CardView.PointerCard == view ? CardView.Hovered.code : 0;
                var key = PadFocus.DebugCurrentKey;
                yield return k.Press(GamepadButton.North);
                yield return Until(() => _view.ReaderOpen, 1f);
                yield return k.Frames(2);
                uint shown = _view.ReaderDetail?.Shown?.Code ?? 0;
                bool open = want != 0 && _view.ReaderOpen && shown == want && !_view.PhasePickerOpen;
                yield return k.Press(closeWith);
                yield return Until(() => !_view.ReaderOpen && root != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(root), 1.5f);
                yield return k.Frames(2);
                bool back = !_view.ReaderOpen && root != null && root.gameObject.activeInHierarchy && PadFocus.Current != null && PadFocus.Current.IsChildOf(root);
                fbY.Add($"{what} \"{key}\": Y opened the reader on its card ({open}: {shown}, the card {want}); {(closeWith == GamepadButton.North ? "Y" : "B")} closed it, the frame back inside ({back})");
                fbYOk &= open && back;
            }
            bool zoneShot = false;
            bool extrasDone = false, menuChecked = false, zoneChecked = false, targetChecked = false, yesnoChecked = false;
            string roamKey = "";
            bool viewerChecked = false;
            float pickerClosedAt = -1;
            bool leftChecked = false;
            bool roamArmed = false, roamChecked = false, roamBackPending = false;

            IEnumerator PlayTurn(bool byPad, List<byte[]> into, bool extras, bool shots, Func<IEnumerator>? atMain = null)
            {
                bool mainDone = false;
                summoned = mstUsed = attacked = false;
                stepLog.Clear();
                float until = Time.realtimeSinceStartup + 150;
                ChoiceSet? last = null;
                int same = 0;
                while (Time.realtimeSinceStartup < until)
                {
                    if (_board.Winner >= 0) break;
                    var set = _view.Prompt.Current;
                    // Turn 3 (theirs) and a decision of yours: the log stands still here (the duel waits on you).
                    if (set != null && _board.Turn >= 3) break;
                    if (set == null)
                    {
                        // Their turn, nothing asked: roam onto their Celtic Guardian (the next chain prompt must take the focus).
                        if (byPad && extras && !roamChecked && !roamArmed && _board.Turn >= 1 && _board.TurnPlayer == 1 && MonsterView(1, PbCeltic) is RectTransform theirs)
                        {
                            // (Paused while it goes there: nothing arrives mid-way; the duel's answers don't change.)
                            _paused = true;
                            if (!leftChecked) { leftChecked = true; yield return LeftRow(); }
                            yield return NavigateTo(() => _view.DebugPadView("c1:4:2") ?? MonsterView(1, PbCeltic), 16);
                            roamKey = _view.DebugPadKey;
                            if (_view.Prompt.Current == null && roamKey.StartsWith("c1:")) roamArmed = true;
                            _paused = false;
                        }
                        if (byPad && extras && roamBackPending && _view.Prompt.Current == null)
                        {
                            yield return k.Frames(4);
                            var back = _view.DebugPadKey;
                            Note("60b", $"after declining it the focus went back to where it roamed (\"{back}\", was \"{roamKey}\")", back == roamKey);
                            roamBackPending = false;
                            roamChecked = true;
                        }
                        yield return null;
                        continue;
                    }
                    if (set == last && ++same > 600) { stepLog.Add($"STUCK on \"{Short(set.Title)}\""); break; }
                    if (set != last) same = 0;
                    last = set;
                    yield return k.Frames(2);
                    if (_view.Prompt.Current != set) continue;

                    if (byPad && extras)
                    {
                        // 60. A chain prompt arriving while the focus roams on their card: the focus goes into it.
                        if (roamArmed && (_view.Dialogs.Kind == "chain" || set.IsChain))
                        {
                            yield return k.Frames(3);
                            var cur = PadFocus.Current;
                            bool inDialog = cur != null && _view.Dialogs.Root != null && cur.IsChildOf(_view.Dialogs.Root) && cur == _view.Dialogs.PadStart;
                            Note("60a", $"a chain prompt arrived while the focus roamed on their card \"{roamKey}\": it went to the dialog's start ({inDialog})", inDialog);
                            roamArmed = false;
                            roamBackPending = true;
                        }
                        if (!extrasDone && set.Prompt is IdlePrompt && _board.TurnPlayer == 0)
                        {
                            extrasDone = true;
                            yield return BoardExtras(set);
                            if (_view.Prompt.Current != set) continue;
                        }
                        if (!zoneChecked && set.Title.StartsWith("Choose a zone")) { zoneChecked = true; yield return ZoneRow(set); }
                        if (!viewerChecked && set.Prompt is BattlePrompt && _view.DebugPadView("p0:16") != null && _board.Players[0].Graveyard.Count > 0) { viewerChecked = true; yield return ViewerRow(set); }
                        if (!targetChecked && _view.Dialogs.Kind == "field" && !set.Title.StartsWith("Select the attack target")) { targetChecked = true; yield return TargetRow(set, shots); }
                    }
                    else if (byPad && atMain != null && !mainDone && set.Prompt is IdlePrompt && _board.TurnPlayer == 0)
                    {
                        mainDone = true;
                        yield return atMain();
                        if (_view.Prompt.Current != set) continue;
                    }
                    if (byPad && !extras && shots && !zoneShot && set.Title.StartsWith("Choose a zone")) { zoneShot = true; yield return ZoneShots(); }
                    if (byPad && !extras && shots && _view.Dialogs.Kind == "field" && !set.Title.StartsWith("Select the attack target") && !targetChecked)
                    {
                        targetChecked = true;
                        yield return NavigateTo(() => ChoiceView(set, r => r.Controller == 1));
                        yield return new WaitForSecondsRealtime(0.25f);
                        yield return Shot("target");
                    }


                    var (what, find, padButton) = NextStep(set);
                    stepLog.Add(what);
                    if (byPad)
                    {
                        if (padButton is GamepadButton button)
                        {
                            yield return k.Press(button);
                        }
                        else
                        {
                            yield return NavigateTo(find);
                            if (!navOk) { stepLog.Add($"NOT REACHED: {what} (on \"{PadFocus.DebugCurrentKey}\"; {string.Join(" ", navTrace)}; why {(find() is RectTransform t && _view.DebugPadKeyOf(t) is string tk ? _view.DebugPadWhy(tk) : "-")}; events {string.Join(" | ", _view.DebugPadEvents.Skip(Math.Max(0, _view.DebugPadEvents.Count - 4)))})"); break; }
                            // 51. A on a card: its actions, the focus on the first; B back to the card (then A again).
                            if (extras && !menuChecked && (what == "Stratos"))
                            {
                                menuChecked = true;
                                var card = PadFocus.Current;
                                var cardKey = _view.DebugPadKey;
                                yield return k.Press(GamepadButton.South);
                                yield return k.Frames(4);
                                var menu = _view.DebugActionMenu;
                                var first = menu != null ? menu.GetComponentsInChildren<RectTransform>().Where(t => t.name.StartsWith("Disc ")).OrderBy(t => Centre(t).x).FirstOrDefault() : null;
                                bool onFirst = first != null && PadFocus.Current == Named(first, "Fill");
                                var firstName = first != null ? first.name : "(none)";
                                yield return k.Press(GamepadButton.East);
                                yield return k.Frames(4);
                                bool back = !_view.ActionMenuOpen && _view.DebugPadKey == cardKey;
                                Note("51", $"A on {cardKey} opened its actions with the focus on the first (\"{firstName}\": {onFirst}); B closed them and the focus is back on the card ({back}: \"{_view.DebugPadKey}\")",
                                    onFirst && back && _view.Prompt.Current == set);
                                yield return NavigateTo(find);
                            }
                            yield return k.Press(GamepadButton.South);
                        }
                    }
                    else
                    {
                        if (what == "phases")
                        {
                            yield return MouseClick(_view.DebugPhaseDisc);
                        }
                        else
                        {
                            float wait = Time.realtimeSinceStartup + 3;
                            RectTransform? rt = null;
                            while ((rt = find()) == null && Time.realtimeSinceStartup < wait) yield return null;
                            if (rt == null) { stepLog.Add($"NOT FOUND: {what}"); break; }
                            yield return MouseClick(rt);
                        }
                    }
                    Done(what);
                    yield return k.Frames(3);
                }
                into.Clear();
                if (_recording != null) foreach (var r in _recording.Responses) into.Add((byte[])r.Clone());
            }

            // ---- The board rows checked on the pad run's first Main Phase decision ----------------------------------------
            IEnumerator BoardExtras(ChoiceSet set)
            {
                // The duel held while these look (none of them answers): the board stops redrawing on its own.
                _paused = true;
                yield return k.Frames(4);
                // 49. The start: a playable hand card.
                {
                    var cur = PadFocus.Current;
                    var key = _view.DebugPadKey;
                    bool hand = cur != null && _view.DebugPadGroup("hand").Contains(cur) && _view.DebugPadIsLegal(cur);
                    Note("49", $"at your Main Phase decision the focus starts on a playable hand card (\"{key}\", playable {hand}; the board's start \"{(_view.DebugPadStart != null ? _view.DebugPadKeyOf(_view.DebugPadStart) : "-")}\"; events {string.Join(" | ", _view.DebugPadEvents.Skip(Math.Max(0, _view.DebugPadEvents.Count - 4)))})",
                        hand && cur == _view.DebugPadStart);
                }
                // 54. The marker at the focused item's lower right: a hand card, a monster zone, an opponent's card (screenshots).
                {
                    var spots = new List<string>();
                    bool all = true;
                    foreach (var (name, find) in new (string, Func<RectTransform?>)[]
                             { ("hand", () => HandView(PbStratos)), ("monster", () => MonsterView(0, PbBlueEyes)), ("opponent", () => MonsterView(1, PbCeltic)) })
                    {
                        yield return NavigateTo(find);
                        yield return new WaitForSecondsRealtime(0.3f);
                        var item = PadFocus.DebugItemRect;
                        var marker = PadFocus.DebugMarkerCenter;
                        float err = item is Rect r && marker is Vector2 m ? Vector2.Distance(m, new Vector2(r.xMax, r.yMin)) : float.MaxValue;
                        float frameErr = k.FrameError();
                        bool ok = navOk && err <= 2f && frameErr <= 1f && PadFocus.DebugScreenKind == PadKind.FrameMarker;
                        all &= ok;
                        spots.Add($"{name} \"{_view.DebugPadKey}\": marker off its corner by {err:0.0} px, frame by {frameErr:0.0}");
                        yield return Shot(name);
                    }
                    Note("54", "the marker rides at the focused item's lower right: " + string.Join("; ", spots), all);
                }
                // 52. A redraw that recreates every card keeps the focus (same key, the new view, the frame on it).
                {
                    yield return NavigateTo(() => MonsterView(0, PbBlueEyes));
                    var old = PadFocus.Current;
                    var key = _view.DebugPadKey;
                    _view.Render(_board);
                    yield return k.Frames(4);
                    var now = PadFocus.Current;
                    float err = k.FrameError();
                    var focusKey = PadFocus.DebugCurrentKey;
                    Note("52", $"a Render recreating every card: the focus stays on \"{_view.DebugPadKey}\" (was \"{key}\"; PadFocus keeps it by the key \"{focusKey}\"), on the new view ({now != null && now != old && old == null}), the frame on it ({err:0.00} px)",
                        key.Length > 0 && _view.DebugPadKey == key && focusKey == key && now != null && (old == null || now != old) && _view.DebugPadView(key) == now && err <= 1f);
                }
                // 57. R3 opens the reader for the framed card; again closes it, the focus back on the card.
                {
                    yield return NavigateTo(() => MonsterView(0, PbBlueEyes));
                    var key = _view.DebugPadKey;
                    yield return k.Press(GamepadButton.RightStick);
                    yield return k.Frames(4);
                    bool open = _view.ReaderOpen && _view.ReaderDetail?.Shown?.Code == PbBlueEyes;
                    bool trapped = PadFocus.Current != null && _view.ReaderOpen && PadFocus.DebugCurrentKey.StartsWith("r:");
                    if (open) yield return Shot("reader");
                    yield return k.Press(GamepadButton.RightStick);
                    yield return k.Frames(5);
                    bool closed = !_view.ReaderOpen && _view.DebugPadKey == key;
                    Note("57a", $"R3 on {key} opened the reader on Blue-Eyes ({open}, the focus in it: {trapped} \"{PadFocus.DebugCurrentKey}\"); R3 again closed it, the focus back ({closed})",
                        open && trapped && closed);
                }
                // F2 (JAK-116). Y on a hand card and on a field card opens the reader on that card (never the phase bar); Y again
                // closes it, and so does B. (The Graveyard's viewer and a pile picker: ViewerRow and PickerRow.)
                {
                    var parts = new List<string>();
                    bool ok = true;
                    foreach (var (name, find, code, closeWith) in new (string, Func<RectTransform?>, uint, GamepadButton)[]
                             { ("a hand card", () => HandView(PbStratos), PbStratos, GamepadButton.North), ("a field card", () => MonsterView(0, PbBlueEyes), PbBlueEyes, GamepadButton.East) })
                    {
                        yield return NavigateTo(find);
                        var key = _view.DebugPadKey;
                        yield return k.Press(GamepadButton.North);
                        yield return Until(() => _view.ReaderOpen || _view.PhasePickerOpen, 1f);
                        yield return k.Frames(2);
                        bool open = _view.ReaderOpen && _view.ReaderDetail?.Shown?.Code == code;
                        bool noPhases = !_view.PhasePickerOpen;
                        yield return k.Press(closeWith);
                        yield return Until(() => !_view.ReaderOpen, 1f);
                        yield return k.Frames(3);
                        bool closed = !_view.ReaderOpen && !_view.PhasePickerOpen && _view.Prompt.Current == set;
                        parts.Add($"{name} {key}: Y opened the reader on it ({open}), no phase bar ({noPhases}); {(closeWith == GamepadButton.North ? "Y" : "B")} closed it ({closed})");
                        ok &= navOk && open && noPhases && closed;
                        if (_view.PhasePickerOpen) { yield return k.Press(GamepadButton.East); yield return k.Frames(3); }
                    }
                    fbY.AddRange(parts);
                    fbYOk &= ok;
                }
                // 58a. The phase bar by B with nothing open (JAK-116: Y opened it before): the focus on the current phase, Left / Right
                // among the phases, B closes it, the focus back on the card it left.
                {
                    yield return NavigateTo(() => HandView(PbStratos));
                    var keyBefore = _view.DebugPadKey;
                    yield return k.Press(GamepadButton.East);
                    yield return Until(() => _view.PhasePickerOpen && PadFocus.Current != null && PadFocus.Current == _view.DebugPhaseHere, 1.5f);
                    yield return k.Frames(2);
                    var lit = _view.DebugPhasePicker();
                    string Label(RectTransform? rt) => rt == null ? "" : (rt.name == "Fill" && rt.parent != null ? rt.parent.name : rt.name).Replace("Disc ", "");
                    var a = Label(PadFocus.Current);
                    bool onHere = PadFocus.Current != null && PadFocus.Current == _view.DebugPhaseHere;
                    // F3: A on the current phase changes nothing (the bar stays, the decision stays, no answer).
                    int answers0 = Answers();
                    yield return k.Press(GamepadButton.South);
                    yield return k.Frames(5);
                    bool aNothing = _view.PhasePickerOpen && _view.Prompt.Current == set && Answers() == answers0 && Label(PadFocus.Current) == a;
                    yield return new WaitForSecondsRealtime(0.25f);
                    yield return FbShot("pad116-b-phases");
                    yield return k.Press(GamepadButton.DpadRight);
                    yield return k.Frames(2);
                    var b = Label(PadFocus.Current);
                    yield return k.Press(GamepadButton.DpadRight);
                    yield return k.Frames(2);
                    var c = Label(PadFocus.Current);
                    yield return k.Press(GamepadButton.DpadLeft);
                    yield return k.Frames(2);
                    var d = Label(PadFocus.Current);
                    yield return new WaitForSecondsRealtime(0.2f);
                    yield return Shot("phases");
                    bool inside = PadFocus.Current != null && _view.DebugPhasePickerRoot != null && PadFocus.Current.IsChildOf(_view.DebugPhasePickerRoot);
                    yield return k.Press(GamepadButton.East);
                    yield return Until(() => !_view.PhasePickerOpen && _view.DebugPadKey == keyBefore, 1.5f);
                    yield return k.Frames(2);
                    bool closed = !_view.PhasePickerOpen && _view.Prompt.Current == set && _view.DebugPadKey == keyBefore;
                    Note("58a", $"B with nothing open opened the phase bar ({string.Join(", ", lit)} lit) on \"{a}\", the current phase ({onHere}); Right \"{b}\", Right \"{c}\", Left \"{d}\" (inside {inside}); B closed it and the focus is back on \"{_view.DebugPadKey}\" ({closed})",
                        lit.Count >= 2 && onHere && !lit.Contains(a) && b == lit[0] && c == lit[1] && d == lit[0] && inside && closed);
                    // F3: with the card's options open, B closes them and does NOT open the phase bar on the same press.
                    yield return NavigateTo(() => HandView(PbStratos));
                    yield return k.Press(GamepadButton.South);
                    yield return Until(() => _view.ActionMenuOpen, 1f);
                    bool menu = _view.ActionMenuOpen;
                    yield return k.Press(GamepadButton.East);
                    yield return k.Frames(6);
                    bool menuOnly = !_view.ActionMenuOpen && !_view.PhasePickerOpen && _view.Prompt.Current == set && _view.DebugPadKey == keyBefore;
                    Note("F3", $"your turn, nothing open: B opened the phase bar with the frame on the current phase \"{a}\" ({onHere}, not one a click goes to: {!lit.Contains(a)}); A there changed nothing ({aNothing}: {Answers() - answers0} answers); "
                               + $"B closed it, the frame back on \"{keyBefore}\" ({closed}); with the card's options open ({menu}) B closed them and opened no phase bar ({menuOnly})",
                        onHere && !lit.Contains(a) && a.Length > 0 && aNothing && closed && menu && menuOnly);
                    if (_view.PhasePickerOpen) { yield return k.Press(GamepadButton.East); yield return k.Frames(3); }
                }
                // 58. Concede: your Deck asks, the focus starts on Keep playing (No), it's trapped there; B backs out, nothing conceded.
                {
                    var keyBefore = _view.DebugPadKey;
                    yield return NavigateTo(() => _view.DebugPadView("p0:1"));
                    yield return k.Press(GamepadButton.South);
                    yield return k.Frames(5);
                    bool open = _view.ConcedeOpen;
                    var start = PadFocus.Current != null ? PadFocus.Current.name : "";
                    bool trapped = true;
                    foreach (var dir in new[] { GamepadButton.DpadLeft, GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadRight, GamepadButton.DpadRight })
                    {
                        yield return k.Press(dir);
                        trapped &= PadFocus.Current != null && _view.DebugConcede != null && PadFocus.Current.IsChildOf(_view.DebugConcede);
                    }
                    yield return k.Press(GamepadButton.East);
                    yield return k.Frames(5);
                    Note("58b", $"A on your Deck asked \"Concede the duel?\" ({open}) with the focus on \"{start}\", trapped ({trapped}); B backed out ({!_view.ConcedeOpen}, the duel on: {_board.Winner < 0})",
                        open && start == "Keep playing" && trapped && !_view.ConcedeOpen && _board.Winner < 0 && _view.Prompt.Current == set);
                    yield return NavigateTo(() => _view.DebugPadView(keyBefore) ?? HandView(PbStratos));
                }
                // 64. The mouse moved mid-prompt: the frame goes; the D-pad brings it back on the same item. The pad unplugged mid-duel:
                // the frame goes and the mouse pointer shows; plugged back, the first press brings it back on the same item.
                {
                    yield return NavigateTo(() => MonsterView(0, PbBlueEyes));
                    var key = _view.DebugPadKey;
                    k.Mouse(k.Park + new Vector2(40, 30), false);
                    yield return k.Frames(4);
                    bool hidden = PadFocus.DebugFrameRect == null && !PadFocus.Driving;
                    yield return k.Press(GamepadButton.DpadUp);
                    yield return k.Frames(3);
                    bool back = PadFocus.Driving && _view.DebugPadKey == key && PadFocus.DebugFrameRect != null;
                    InputSystem.RemoveDevice(k.Pad);
                    yield return k.Frames(4);
                    yield return new WaitForEndOfFrame();
                    bool gone = PadFocus.DebugFrameRect == null && UnityEngine.Cursor.visible && !ControllerSupport.DebugCursorShown;
                    InputSystem.AddDevice(k.Pad);
                    k.Pad.MakeCurrent();
                    yield return k.Frames(3);
                    yield return k.Press(GamepadButton.DpadDown);
                    yield return k.Frames(3);
                    bool again = PadFocus.Driving && _view.DebugPadKey == key && PadFocus.DebugFrameRect != null;
                    Note("64", $"mid-decision on {key}: the mouse moved hides the frame ({hidden}), the D-pad brings it back there ({back}); the pad unplugged: frame gone, mouse pointer shown ({gone}); plugged back, the first press restores \"{_view.DebugPadKey}\" ({again})",
                        hidden && back && gone && again && _view.Prompt.Current == set);
                    k.Mouse(k.Park, false);
                    yield return k.Frames(3);
                    yield return k.Press(GamepadButton.DpadUp);
                }
                // F1 (JAK-116; after row 64: the check's DebugMoveTo keeps the pointer up 10 s, row 64 unplugs the pad). The Cursor style: A on a playable hand card opens its options with the pointer over the first; B
                // closes them and the pointer is back on the card.
                {
                    var card = HandView(PbStratos);
                    string diagF1 = "";
                    PadSettings.Style = PadStyle.Cursor;
                    yield return k.Frames(3);
                    string text = "no Stratos in hand";
                    bool ok = false;
                    if (card != null)
                    {
                        // High on the card (a hand card's top shows; its neighbours cover its middle).
                        var point = card.Find("PadPoint") as RectTransform;
                        var aim = point != null ? Centre(point) : RectTransformUtility.WorldToScreenPoint(null, card.TransformPoint(new Vector3(0, card.rect.height * 0.3f, 0) + (Vector3)card.rect.center));
                        _controller.DebugMoveTo(aim);
                        yield return k.Frames(6);
                        string top = _view.DebugPadKeyOf(card) is string ck ? _view.DebugPadWhy(ck) : "-";
                        int clicks0 = _view.DebugCardClicks;
                        yield return k.Press(GamepadButton.South);
                        yield return k.Frames(2);
                        diagF1 = $"; clicks {_view.DebugCardClicks - clicks0}, pointer shown {ControllerSupport.DebugCursorShown}, owns {PadFocus.Owns}, highlight mode {ControllerSupport.HighlightMode}, at {_controller.CursorPosition}; {top}";
                        yield return Until(() => _view.ActionMenuOpen, 1f);
                        yield return k.Frames(3);
                        var menu = _view.DebugActionMenu;
                        bool opened = menu != null;
                        var first = menu != null ? menu.GetComponentsInChildren<RectTransform>().Where(t => t.name.StartsWith("Disc ") && t.parent == menu).OrderBy(t => Centre(t).x).FirstOrDefault() : null;
                        var fill = first != null ? Named(first, "Fill") ?? first : null;
                        var at = _controller.CursorPosition;
                        bool onFirst = fill != null && ScreenRect(fill).Contains(at) && ControllerSupport.DebugCursorShown;
                        string firstName = first != null ? first.name.Replace("Disc ", "") : "(none)";
                        var stratos = HandView(PbStratos);
                        yield return k.Press(GamepadButton.East);
                        yield return Until(() => !_view.ActionMenuOpen, 1f);
                        // (The card lifts under the pointer as it comes back: waited for, at most 1 s.)
                        yield return Until(() => HandView(PbStratos) is RectTransform v && ScreenRect(v).Contains(_controller.CursorPosition), 1f);
                        yield return k.Frames(2);
                        var back = _controller.CursorPosition;
                        var cardNow = HandView(PbStratos);
                        bool onCard = cardNow != null && ScreenRect(cardNow).Contains(back);
                        bool closed = !_view.ActionMenuOpen && !_view.PhasePickerOpen && _view.Prompt.Current == set;
                        text = $"A on Stratos at {aim}{diagF1} opened its options ({opened}); the pointer {at} over the first, \"{firstName}\" ({onFirst}); B closed them ({closed}), the pointer back on the card ({onCard}: {back})";
                        ok = opened && onFirst && firstName.Length > 0 && closed && onCard;
                    }
                    Note("F1", "the Cursor style: " + text, ok);
                    if (_view.ActionMenuOpen) { _view.CloseActionMenu(); yield return k.Frames(2); }
                    if (_view.PhasePickerOpen) { _view.ClosePhasePicker(); yield return k.Frames(2); }
                    PadSettings.Style = PadStyle.Highlight;
                    yield return k.Frames(3);
                    yield return k.Engage();
                    yield return NavigateTo(() => HandView(PbStratos));
                }
                // F2c / F3c (JAK-116 follow-up: the owner plays in the Cursor style). F2c: the pointer on a card, Y opens the reader on
                // THAT card (each read follows a read of the other card, so a stale detail would show); Y or B closes it; no phase bar.
                // F3c: B with nothing open opens the phase bar with the pointer over the current phase; A there changes nothing; B
                // closes it and the pointer goes back; with a card's options open B closes only them.
                {
                    PadSettings.Style = PadStyle.Cursor;
                    yield return k.Frames(3);
                    Vector2? HandAim() => HandView(PbStratos) is RectTransform v ? (v.Find("PadPoint") is RectTransform p ? Centre(p) : RectTransformUtility.WorldToScreenPoint(null, v.TransformPoint(new Vector3(0, v.rect.height * 0.3f, 0) + (Vector3)v.rect.center))) : (Vector2?)null;
                    Vector2? FieldAim() => MonsterView(0, PbBlueEyes) is RectTransform v ? Centre(v) : (Vector2?)null;
                    // F2c.
                    var parts = new List<string>();
                    bool okY = true;
                    foreach (var (name, aimAt, code, closeWith) in new (string, Func<Vector2?>, uint, GamepadButton)[]
                             { ("a field card", FieldAim, PbBlueEyes, GamepadButton.North), ("a hand card", HandAim, PbStratos, GamepadButton.North),
                               ("a field card", FieldAim, PbBlueEyes, GamepadButton.East), ("a hand card", HandAim, PbStratos, GamepadButton.East) })
                    {
                        if (aimAt() is not Vector2 aim) { parts.Add($"{name}: not on the board"); okY = false; continue; }
                        _controller.DebugMoveTo(aim);
                        yield return k.Frames(6);
                        yield return new WaitForSecondsRealtime(0.15f);
                        yield return k.Press(GamepadButton.North);
                        yield return Until(() => _view.ReaderOpen || _view.PhasePickerOpen, 1f);
                        yield return k.Frames(2);
                        var shown = _view.ReaderDetail?.Shown;
                        bool open = _view.ReaderOpen && shown?.Code == code;
                        bool noPhases = !_view.PhasePickerOpen;
                        yield return k.Press(closeWith);
                        yield return Until(() => !_view.ReaderOpen, 1f);
                        yield return k.Frames(4);
                        bool closed = !_view.ReaderOpen && !_view.PhasePickerOpen && !_view.ActionMenuOpen && _view.Prompt.Current == set;
                        parts.Add($"{name} at {aim}: Y opened the reader on it ({open}: {shown?.Name ?? "nothing"}), no phase bar ({noPhases}); {(closeWith == GamepadButton.North ? "Y" : "B")} closed it, nothing else opened ({closed})");
                        okY &= open && noPhases && closed;
                        if (_view.ReaderOpen) { _view.CloseReader(); yield return k.Frames(2); }
                        if (_view.PhasePickerOpen) { _view.ClosePhasePicker(); yield return k.Frames(2); }
                    }
                    Note("F2c", "the Cursor style: " + string.Join("; ", parts), okY && parts.Count == 4);
                    // F3c.
                    string text = "no Stratos in hand";
                    bool ok = false;
                    if (HandAim() is Vector2 from)
                    {
                        _controller.DebugMoveTo(from);
                        yield return k.Frames(6);
                        var at0 = _controller.CursorPosition;
                        yield return k.Press(GamepadButton.East);
                        yield return Until(() => _view.PhasePickerOpen && _view.DebugPhaseHere is RectTransform h && ScreenRect(h).Contains(_controller.CursorPosition), 1.5f);
                        yield return k.Frames(2);
                        bool opened = _view.PhasePickerOpen;
                        var here = _view.DebugPhaseHere;
                        string hereName = here == null ? "(none)" : (here.name == "Fill" && here.parent != null ? here.parent.name : here.name).Replace("Disc ", "");
                        var onAt = _controller.CursorPosition;
                        bool onHere = here != null && ScreenRect(here).Contains(onAt) && ControllerSupport.DebugCursorShown;
                        int answers0 = Answers();
                        yield return k.Press(GamepadButton.South);
                        yield return k.Frames(6);
                        bool aNothing = _view.PhasePickerOpen && _view.Prompt.Current == set && Answers() == answers0;
                        yield return k.Press(GamepadButton.East);
                        yield return Until(() => !_view.PhasePickerOpen, 1f);
                        yield return k.Frames(3);
                        var back = _controller.CursorPosition;
                        bool closed = !_view.PhasePickerOpen && _view.Prompt.Current == set;
                        bool backThere = Vector2.Distance(back, at0) <= 4f;
                        // With a card's options open (A on the hand card), B closes them only.
                        _controller.DebugMoveTo(from);
                        yield return k.Frames(6);
                        yield return k.Press(GamepadButton.South);
                        yield return Until(() => _view.ActionMenuOpen, 1f);
                        yield return k.Frames(2);
                        bool menu = _view.ActionMenuOpen;
                        yield return k.Press(GamepadButton.East);
                        yield return k.Frames(6);
                        bool menuOnly = menu && !_view.ActionMenuOpen && !_view.PhasePickerOpen && _view.Prompt.Current == set;
                        text = $"B with nothing open opened the phase bar ({opened}) with the pointer {onAt} over the current phase \"{hereName}\" ({onHere}); A there changed nothing ({aNothing}: {Answers() - answers0} answers); "
                               + $"B closed it ({closed}), the pointer back at {back} from {at0} ({backThere}); with the card's options open ({menu}) B closed them and opened no phase bar ({menuOnly})";
                        ok = opened && onHere && aNothing && closed && backThere && menuOnly;
                    }
                    Note("F3c", "the Cursor style: " + text, ok);
                    if (_view.ActionMenuOpen) { _view.CloseActionMenu(); yield return k.Frames(2); }
                    if (_view.PhasePickerOpen) { _view.ClosePhasePicker(); yield return k.Frames(2); }
                    if (_view.ReaderOpen) { _view.CloseReader(); yield return k.Frames(2); }
                    PadSettings.Style = PadStyle.Highlight;
                    yield return k.Frames(3);
                    yield return k.Engage();
                    yield return NavigateTo(() => HandView(PbStratos));
                }
                // 58. A yes/no (staged over the decision, as -boardcheck stages its long one): the focus starts on Yes (the first as
                // drawn) and stays in it; then "Use which effect?" (staged): LB / RB switch its tabs, the focus on OK. Nothing answered.
                {
                    var yesNo = new ChoiceSet { Title = "Use the effect?", Detail = "A staged question: the check presses no button on it.",
                        Prompt = new EffectYesNoPrompt { Card = new CardRef(PbStratos, 0, Location.Hand, 0) } };
                    yesNo.Choices.Add(new Choice { Label = "Yes" });
                    yesNo.Choices.Add(new Choice { Label = "No" });
                    _view.ShowChoices(yesNo, false);
                    yield return YesNoRow(true);
                    var options = new ChoiceSet { Title = "Choose an effect", Prompt = new OptionPrompt() };
                    foreach (var label in new[] { "Destroy Spells and Traps.", "Add a monster from your Deck to your hand.", "Draw 1 card." }) options.Choices.Add(new Choice { Label = label });
                    _view.ShowChoices(options, false);
                    yield return k.Frames(5);
                    var startOn = PadFocus.Current != null ? PadFocus.Current.name : "";
                    int t0 = _view.Dialogs.Tab;
                    yield return k.Press(GamepadButton.RightShoulder);
                    int t1 = _view.Dialogs.Tab;
                    yield return k.Press(GamepadButton.RightShoulder);
                    int t2 = _view.Dialogs.Tab;
                    yield return k.Press(GamepadButton.RightShoulder);
                    int t3 = _view.Dialogs.Tab;
                    yield return k.Press(GamepadButton.LeftShoulder);
                    int t4 = _view.Dialogs.Tab;
                    yield return k.Frames(3);
                    var after = PadFocus.Current != null ? PadFocus.Current.name : "";
                    Note("58d", $"\"Use which effect?\": the focus on \"{startOn}\", RB / RB / RB / LB switched the tabs {t0} > {t1} > {t2} > {t3} > {t4}, the focus still on \"{after}\"",
                        startOn == "OK" && t0 == 0 && t1 == 1 && t2 == 2 && t3 == 2 && t4 == 1 && after == "OK");
                    _view.ShowChoices(set, false);
                    yield return k.Frames(5);
                }
                yield return NoDragRow(set);
                yield return BigHandRow(set);
                yield return PickerRow(set);
                yield return CostRow();
                // 62. The hint strip beside the hand: clear of every hand card and of the decision list (this size).
                yield return StripRow();
                // 107 to 109 (JAK-97), last: a staged pick over the decision, the decision put back after.
                yield return PickedRow(set, true);
                yield return NavigateTo(() => HandView(PbStratos));
                _paused = false;
            }

            // 53. The focused card leaves (the board drawn once without it, on their turn with nothing asked: no slot to place shows
            // where it was): the focus goes to the nearest card of its zone, your field, not the hand card nearer still.
            IEnumerator LeftRow()
            {
                yield return NavigateTo(() => _view.DebugPadView("c0:8:2"));
                var key = _view.DebugPadKey;
                var cur = PadFocus.Current;
                var at = cur != null ? cur.anchoredPosition : Vector2.zero;
                var saved = _board.Players[0].SpellTraps[2];
                _board.Players[0].SpellTraps[2] = null;
                _view.Render(_board);
                bool gone = _view.DebugPadView(key) == null;
                yield return k.Frames(5);
                var mine = _view.DebugPadGroup("mine");
                float bestMine = mine.Count > 0 ? mine.Min(v => (v.anchoredPosition - at).magnitude) : float.MaxValue;
                var expect = mine.FirstOrDefault(v => PadFocus.Current == v && (v.anchoredPosition - at).magnitude <= bestMine + 1) ?? mine.OrderBy(v => (v.anchoredPosition - at).sqrMagnitude).FirstOrDefault();
                var nearestAny = _view.DebugPadGroup("hand").Concat(mine).OrderBy(v => (v.anchoredPosition - at).sqrMagnitude).FirstOrDefault();
                var got = PadFocus.Current;
                string gotKey = _view.DebugPadKey;
                float err = k.FrameError();
                var options = string.Join(" ", mine.Concat(_view.DebugPadGroup("hand")).Select(v => $"{_view.DebugPadKeyOf(v)}@{(v.anchoredPosition - at).magnitude:0}"));
                bool onNearest = expect != null && got == expect;
                bool handNearer = nearestAny != null && !mine.Contains(nearestAny);
                _board.Players[0].SpellTraps[2] = saved;
                _view.Render(_board);
                yield return k.Frames(4);
                Note("53", $"the focused card {key} left the field (gone {gone}): the focus went to \"{gotKey}\", the nearest card of its zone ({onNearest}: {options}; a hand card was nearer still: {handNearer}), the frame on it ({err:0.00} px)",
                    key == "c0:8:2" && gone && onNearest && gotKey.StartsWith("c0:4:") && err <= 1f && handNearer);
            }

            int Answers() => _recording?.Responses.Count ?? -1;

            // 66, 67. Checking the field over a chain prompt: the ▼ (sticky) hides the dialog, the pad roams the board, A and X click
            // nothing, B brings the dialog back with the focus on the ▼; holding RT hides it too and A clicks nothing. None answers.
            IEnumerator CheckFieldRows(ChoiceSet chain)
            {
                int a0 = Answers(), c0 = _view.DebugCardClicks;
                yield return NavigateTo(() => Named(_view.Dialogs.Root, "▼"));
                bool onHide = navOk;
                yield return k.Press(GamepadButton.South);
                yield return k.Frames(5);
                bool sticky = _view.CheckingField && _view.OverlaysHidden;
                var roamed = _view.DebugPadKey;
                yield return k.Press(GamepadButton.DpadUp);
                yield return k.Frames(2);
                var moved = _view.DebugPadKey;
                yield return k.Press(GamepadButton.South);
                yield return k.Press(GamepadButton.West);
                yield return k.Frames(4);
                bool nothing = Answers() == a0 && _view.DebugCardClicks == c0 && _view.Prompt.Current == chain && !_view.ActionMenuOpen && _view.CheckingField;
                yield return k.Press(GamepadButton.East);
                yield return k.Frames(6);
                var backOn = PadFocus.Current != null ? PadFocus.Current.name : "";
                bool back = !_view.CheckingField && !_view.OverlaysHidden && backOn == "▼" && _view.Prompt.Current == chain;
                Note("66", $"A on the dialog's ▼ ({onHide}) checks the field ({sticky}); the focus roams the board (\"{roamed}\" > \"{moved}\"); A and X there clicked nothing ({nothing}: {Answers() - a0} answers, {_view.DebugCardClicks - c0} card clicks); B brought the dialog back with the focus on \"{backOn}\" ({back})",
                    onHide && sticky && roamed.StartsWith("c") && nothing && back);
                // 67. RT held: the dialog hides; A while it's held clicks nothing.
                k.State(new GamepadState { rightTrigger = 1f });
                yield return k.Frames(4);
                bool held = _view.CheckingField;
                k.State(new GamepadState { rightTrigger = 1f }.WithButton(GamepadButton.South));
                yield return k.Frames(4);
                k.State(new GamepadState { rightTrigger = 1f });
                yield return k.Frames(3);
                k.State(new GamepadState());
                yield return k.Frames(5);
                bool none = Answers() == a0 && _view.DebugCardClicks == c0 && _view.Prompt.Current == chain && !_view.CheckingField;
                Note("67", $"RT held hides the dialog ({held}); A pressed meanwhile clicked nothing ({none}: {Answers() - a0} answers, {_view.DebugCardClicks - c0} card clicks); let go, it's back", held && none);
                yield return NavigateTo(() => _view.Dialogs.PadStart);
            }

            // 68. A (or X) held while the D-pad moves never drags: nothing played, the decision still up.
            IEnumerator NoDragRow(ChoiceSet set)
            {
                var notes2 = new List<string>();
                bool ok = true;
                foreach (var b in new[] { GamepadButton.South, GamepadButton.West })
                {
                    yield return NavigateTo(() => HandView(PbStratos));
                    int hand = _board.Players[0].Hand.Count, a0 = Answers();
                    k.State(new GamepadState().WithButton(b));
                    yield return k.Frames(4);
                    var heldOn = _view.DebugPadKey;
                    k.State(new GamepadState().WithButton(b).WithButton(GamepadButton.DpadUp));
                    yield return k.Frames(8);
                    var whileHeld = _view.DebugPadKey; // (the frame doesn't move while a click is under way)
                    k.State(new GamepadState().WithButton(b));
                    yield return k.Frames(3);
                    k.State(new GamepadState());
                    yield return k.Frames(6);
                    bool still = _view.Prompt.Current == set && _board.Players[0].Hand.Count == hand && Answers() == a0 && HandView(PbStratos) != null && whileHeld == heldOn;
                    notes2.Add($"{(b == GamepadButton.South ? "A" : "X")}: the frame stayed on {heldOn} while held (\"{whileHeld}\"), the decision still up and Stratos in hand ({still})");
                    ok &= still;
                    if (_view.ActionMenuOpen) { yield return k.Press(GamepadButton.East); yield return k.Frames(4); }
                    if (_view.PinState.pinned != null) _view.TogglePin();
                    if (_view.Prompt.Current != set) break;
                }
                Note("68", "A or X held on a hand monster while the D-pad pressed Up: " + string.Join("; ", notes2), ok);
            }

            // 69. An 18-card hand (staged: the board drawn with it): walking every card, the detail shows the framed one and A acts on
            // it (or on nothing), never on a neighbour.
            IEnumerator BigHandRow(ChoiceSet set)
            {
                var saved = _board.Players[0].Hand;
                var codes = new uint[] { PbCeltic, PbBlueEyes, PbMst, PbWaboku, PbStratos, PbMirror, 11091375, 40640057 };
                var big = new List<FieldCard?>();
                for (int i = 0; i < 18; i++)
                {
                    var info = _cardPack!.Get(codes[i % codes.Length]);
                    big.Add(new FieldCard { Code = info?.Code ?? PbCeltic, Type = info?.Type ?? 0, Level = (info?.Level ?? 0) & 0xff, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0, Position = Position.FaceUpAttack });
                }
                _board.Players[0].Hand = big;
                _view.Render(_board);
                yield return k.Frames(4);
                yield return NavigateTo(() => _view.DebugPadView("c0:2:0"));
                var wrong = new List<string>();
                int shown = 0, acted = 0, refused = 0;
                var refusals = new List<string>();
                for (int i = 0; i < 18; i++)
                {
                    if (i > 0) { yield return k.Press(GamepadButton.DpadRight); }
                    yield return k.Frames(6);
                    var key = _view.DebugPadKey;
                    var want = big[i]!.Code;
                    var detail = _view.PinState.pinned == null ? _view.Detail.Shown?.Code : _view.HoverDetail.Shown?.Code;
                    if (key != $"c0:2:{i}") wrong.Add($"at {i} framed {key}");
                    else if (detail == want) shown++;
                    else wrong.Add($"at {i} the detail shows {detail}");
                    int c0 = _view.DebugCardClicks, r0 = BoardView.DebugRefusedClicks;
                    yield return k.Press(GamepadButton.South);
                    yield return k.Frames(3);
                    if (_view.DebugCardClicks > c0)
                    {
                        var hit = _view.DebugLastCardClicked;
                        if (hit.location == Location.Hand && hit.sequence == i) acted++; else wrong.Add($"A at {i} clicked {hit.sequence}");
                    }
                    else if (BoardView.DebugRefusedClicks > r0) { refused++; refusals.Add($"{i}: {BoardView.DebugLastRefusal}"); }
                    if (_view.ActionMenuOpen) { yield return k.Press(GamepadButton.East); yield return k.Frames(3); }
                }
                _board.Players[0].Hand = saved;
                _view.Render(_board);
                yield return k.Frames(4);
                Note("69", $"an 18-card hand: the detail showed the framed card {shown} of 18 times; A acted on the framed card {acted} times, was refused {refused}, on a neighbour {wrong.Count(w => w.StartsWith("A at"))}{(wrong.Count > 0 ? " (" + string.Join("; ", wrong.Take(5)) + ")" : "")}{(refusals.Count > 0 ? "; refused at " + string.Join("; ", refusals.Take(4)) : "")}",
                    shown == 18 && wrong.Count == 0 && acted + refused == 18 && acted >= 16 && _view.Prompt.Current == set);
                yield return NavigateTo(() => HandView(PbStratos));
            }

            // 71a. A pile picker (staged over the decision, as a pile's menu opens one): the focus inside; B closes it and goes on to
            // the decision's Back (nothing to cancel in a Main Phase: nothing answered).
            IEnumerator PickerRow(ChoiceSet set)
            {
                int a0 = Answers();
                bool opened = _view.DebugOpenPilePicker(c => (c.Location & 0x7f) == Location.Hand);
                yield return k.Frames(5);
                var root = _view.DebugPileViewerRoot;
                bool inside = root != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(root);
                // F2: Y on the picker's framed card reads it; B closes the reader only.
                yield return FbReadIn("a pile picker's card", root, GamepadButton.East);
                var first = PadFocus.DebugCurrentKey;
                yield return k.Press(GamepadButton.DpadRight);
                var second = PadFocus.DebugCurrentKey;
                yield return k.Press(GamepadButton.East);
                yield return k.Frames(5);
                pickerClosedAt = Time.realtimeSinceStartup;
                Note("71a", $"a pile picker: opened {opened}, the focus inside ({inside}: \"{first}\" > \"{second}\"); B closed it ({!_view.PilePickerOpen}), the decision still up ({_view.Prompt.Current == set}, {Answers() - a0} answers)",
                    opened && inside && first != second && !_view.PilePickerOpen && _view.Prompt.Current == set && Answers() == a0);
            }

            // 71b. Your Graveyard's viewer from its pile: the focus on its cards, B closes it, the focus back on the pile.
            IEnumerator ViewerRow(ChoiceSet set)
            {
                _paused = true;
                yield return NavigateTo(() => _view.DebugPadView("p0:16"));
                yield return k.Press(GamepadButton.South);
                yield return k.Frames(5);
                var root = _view.DebugPileViewerRoot;
                bool open = _view.PileViewerOpen;
                bool inside = root != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(root) && PadFocus.Current.GetComponent<CardView>() != null;
                // F2: Y on a Graveyard card inside its viewer reads it; Y again closes the reader only.
                if (inside) yield return FbReadIn("a Graveyard card in its viewer", root, GamepadButton.North);
                else { fbY.Add("a Graveyard card in its viewer: the viewer's frame was not on a card"); fbYOk = false; }
                yield return k.Press(GamepadButton.DpadRight);
                bool still = root != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(root);
                yield return k.Press(GamepadButton.East);
                yield return k.Frames(6);
                Note("71b", $"your Graveyard ({_board.Players[0].Graveyard.Count} cards) by A on its pile: the viewer ({open}) with the focus on a card ({inside}), kept in it ({still}); B closed it ({!_view.PileViewerOpen}) and the focus is back on \"{_view.DebugPadKey}\"",
                    open && inside && still && !_view.PileViewerOpen && _view.DebugPadKey == "p0:16" && _view.Prompt.Current == set);
                _paused = false;
            }

            // 72. The pad path's cost on the board: what the board does each frame while the focus rests allocates nothing (measured
            // around 200 calls, the measure itself proved on a known allocation); a held direction keeps row 39's limits.
            IEnumerator CostRow()
            {
                // Settled first: whatever the rows before asked the board for (a focus to land, within 1 s) has landed or lapsed,
                // and the focus has stayed on one thing for 10 frames, so only the resting path is measured.
                {
                    float settleFrom = Time.realtimeSinceStartup;
                    string lastKey = PadFocus.DebugCurrentKey;
                    int still = 0;
                    while (Time.realtimeSinceStartup - settleFrom < 1.2f || still < 10)
                    {
                        yield return null;
                        var keyNow = PadFocus.DebugCurrentKey;
                        still = keyNow == lastKey ? still + 1 : 0;
                        lastKey = keyNow;
                        if (Time.realtimeSinceStartup - settleFrom > 5f) break;
                    }
                }
                // Bytes a call over 5000 calls with the collector off (AllocPerCall); the measure proved on a 64-byte probe first.
                long probePer = -1, perFrame = -1;
                yield return AllocPerCall(() => { DebugSink = new byte[64]; }, v => probePer = v);
                yield return AllocPerCall(_view.DebugPadFrame, v => perFrame = v);
                yield return Diag72();
                // With a focus asked for and still pending (a decision's arrival asks it: the board's start, each frame until it lands).
                long pendingPer = -1;
                {
                    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                    var bv = typeof(BoardView);
                    var boardStart = (Func<RectTransform?>)Delegate.CreateDelegate(typeof(Func<RectTransform?>), _view, bv.GetMethod("BoardStart", F)!);
                    var wantField = bv.GetField("_padWant", F)!;
                    var wantMethod = bv.GetMethod("PadWant", F)!;
                    Func<RectTransform?> find = () => { boardStart(); return null; };
                    Action ask = () => { if (wantField.GetValue(_view) == null) wantMethod.Invoke(_view, new object[] { "row 72", find }); };
                    ask();
                    yield return AllocPerCall(() => { ask(); _view.DebugPadFrame(); }, v => pendingPer = v);
                    wantField.SetValue(_view, null);
                }
                yield return NavigateTo(() => _view.DebugPadView("c0:2:0"));
                PadFocus.DebugResetCost();
                float worst = 0, start = Time.realtimeSinceStartup;
                k.State(new GamepadState().WithButton(GamepadButton.DpadRight));
                while (Time.realtimeSinceStartup - start < 2f) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                k.State(new GamepadState());
                yield return k.Frames(3);
                Note("72", $"the board's per-frame pad path allocates {perFrame} bytes a frame, {pendingPer} with a focus asked for and pending (the measure saw {probePer} bytes a call for a 64-byte array); a held direction for 2 s: PadFocus at most {PadFocus.DebugMaxCostMs:0.0} ms in a frame, the longest frame {worst * 1000:0} ms (limits 15 and 50)",
                    probePer >= 64 && perFrame == 0 && pendingPer == 0 && PadFocus.DebugMaxCostMs <= 15 && worst < 0.05f);
                yield return NavigateTo(() => HandView(PbStratos));
            }

            // Bytes a call of an action: 5000 calls with the garbage collector switched off, by the managed heap's used size (it only
            // grows then; it moves in blocks of a few KB, and other threads add a little: over 5000 calls that is under a byte a
            // call). The median of five tries. (The profiler's "GC Allocated In Frame" isn't recorded in a release player, and
            // GetAllocatedBytesForCurrentThread reads 0 in this Mono.)
            IEnumerator AllocPerCall(Action act, Action<long> result)
            {
                for (int i = 0; i < 5; i++) act();
                yield return null;
                var trials = new List<long>();
                var mode = UnityEngine.Scripting.GarbageCollector.GCMode;
                try
                {
                    UnityEngine.Scripting.GarbageCollector.GCMode = UnityEngine.Scripting.GarbageCollector.Mode.Disabled;
                    for (int trial = 0; trial < 5; trial++)
                    {
                        long b0 = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                        for (int i = 0; i < 5000; i++) act();
                        trials.Add((UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - b0) / 5000);
                    }
                }
                finally { UnityEngine.Scripting.GarbageCollector.GCMode = mode; }
                // The median of five: a try a collection slice finished in (reading 0 or less) can't hide an allocation, nor one
                // other threads added to show one.
                trials.Sort();
                result(trials.Count == 5 ? Math.Max(0, trials[2]) : -1);
            }

            // Row 72's diagnostics (logged, never asserted): each part of the board's per-frame pad path measured on its own (private
            // methods through delegates made once), the state (a focus asked for and still pending? how long since the pile picker
            // closed?), then a pending want forced on purpose and measured, then none.
            IEnumerator Diag72()
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                var bv = typeof(BoardView);
                T Make<T>(string name) where T : Delegate => (T)Delegate.CreateDelegate(typeof(T), _view, bv.GetMethod(name, F)!);
                var slots = Make<Func<object>>("PadSlots");
                var modal = Make<Func<RectTransform?>>("PadModal");
                var legend = Make<Func<string>>("PadLegend");
                var span = Make<Func<(float left, float right)?>>("PadLegendSpan");
                var wantNow = Make<Action>("PadWantNow");
                var onTop = Make<Action>("PadHandOnTop");
                var start = Make<Func<RectTransform?>>("BoardStart");
                var wantField = bv.GetField("_padWant", F)!;
                var wantMethod = bv.GetMethod("PadWant", F)!;
                bool pending = wantField.GetValue(_view) != null;
                string since = pickerClosedAt > 0 ? $"{(Time.realtimeSinceStartup - pickerClosedAt) * 1000:0} ms" : "-";
                var parts = new List<string>();
                foreach (var (name, act) in new (string, Action)[]
                         { ("PadSlots", () => slots()), ("PadModal", () => modal()), ("PadLegend", () => legend()), ("PadLegendSpan", () => span()),
                           ("PadWantNow", wantNow), ("PadHandOnTop", onTop), ("BoardStart", () => start()), ("the whole frame (DebugPadFrame)", _view.DebugPadFrame),
                           // The span's old call, for the record: Mathf.Min / Max with three floats take a params array.
                           ("Mathf.Min(3 floats)", () => DebugSinkF = Mathf.Min(DebugSinkF, 1f, 2f)), ("Mathf.Min(2, nested)", () => DebugSinkF = Mathf.Min(DebugSinkF, Mathf.Min(1f, 2f))) })
                {
                    long v = -1;
                    yield return AllocPerCall(act, r => v = r);
                    parts.Add($"{name} {v}");
                }
                Debug.Log($"pad diag 72: want pending {pending}, since the picker closed {since}; bytes per call: {string.Join(", ", parts)}");
                // A want forced pending (asked as a decision's arrival asks it: BoardStart each frame, not landing yet), kept pending
                // through the measure (asked again before each try), then none.
                Func<RectTransform?> find = () => { start(); return null; };
                long withWant = -1, without = -1;
                Action pendingFrame = () => { if (wantField.GetValue(_view) == null) wantMethod.Invoke(_view, new object[] { "diag", find }); };
                pendingFrame();
                bool forced = wantField.GetValue(_view) != null;
                yield return AllocPerCall(() => { pendingFrame(); _view.DebugPadFrame(); }, r => withWant = r); // (re-asked only if it lapsed)
                bool stillPending = wantField.GetValue(_view) != null;
                wantField.SetValue(_view, null);
                yield return AllocPerCall(_view.DebugPadFrame, r => without = r);
                Debug.Log($"pad diag 72: a want forced pending ({forced}, still pending after the measure {stillPending}): the whole frame {withWant} bytes a call; none pending: {without} bytes a call");
            }

            // 62 (per size): the strip's rect against the hand cards' and the decision list's.
            var stripNotes = new List<string>();
            bool stripOk = true;
            IEnumerator StripRow()
            {
                yield return k.Frames(3);
                var legend = ControllerSupport.Instance?.Overlay?.Find("Legend") as RectTransform;
                bool shown = legend != null && legend.gameObject.activeInHierarchy;
                var strip = shown ? ScreenRect(legend!) : default;
                int hits = 0, hand = 0;
                foreach (var v in _view.DebugPadGroup("hand")) { hand++; if (ScreenRect(v).Overlaps(strip)) hits++; }
                var prompt = _view.DebugPromptRoot;
                bool promptHit = prompt.gameObject.activeInHierarchy && ScreenRect(prompt).Overlaps(strip);
                var text = ControllerSupport.DebugLegend;
                stripNotes.Add($"{Screen.width}x{Screen.height}: strip {strip} over {hits} of {hand} hand cards, over the decision list {promptHit}; \"{Short(text)}\"");
                stripOk &= shown && hand > 0 && hits == 0 && !promptHit && text.Contains("  ·  ") && text.Split(new[] { "  ·  " }, StringSplitOptions.None).Length >= 3;
            }

            // A zone choice's shots (JAK-97): the slots gold, the empty zones neutral, the frame on a slot, on the default mats, then
            // on vera (the brightest picture mat) and infernity (the darkest); the mats put back.
            IEnumerator ZoneShots()
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("zone-space");
                var was0 = _view.Mat.DebugSave(0);
                var was1 = _view.Mat.DebugSave(1);
                foreach (var name in new[] { "vera", "infernity" })
                {
                    var picture = Playmat.LoadCustom(name);
                    if (picture == null) { Debug.Log($"pad check: no mat picture \"{name}\" for the zone shots"); continue; }
                    _view.Mat.SetTheme(0, Playmat.SpaceYou, picture);
                    _view.Mat.SetTheme(1, Playmat.SpaceThem, picture);
                    yield return new WaitForSecondsRealtime(0.2f);
                    yield return Shot($"zone-{name}");
                    // (The mats as they were before this picture goes: nothing draws it when it's destroyed.)
                    _view.Mat.DebugRestore(0, was0);
                    _view.Mat.DebugRestore(1, was1);
                    Destroy(picture);
                }
                yield return k.Frames(2);
            }

            // 107 (N9), 108 (N10). A staged multi-pick over the decision (every card on the field, pick 1 or 2; nothing answered):
            // A on Blue-Eyes turns its tag into "✓ Picked", no 45 degree badge, its decision row reads "✓ ..."; in Reduced motion
            // the pick glows hold still. Screenshots at this size either way.
            IEnumerator PickedRow(ChoiceSet set, bool check)
            {
                var multi = new ChoiceSet { Title = "Select 1 or 2 cards", Detail = "A staged selection: the check answers nothing.", Mode = ChoiceMode.Multi, Min = 1, Max = 2,
                    Prompt = new SelectCardPrompt { Min = 1, Max = 2 } };
                for (int p = 0; p < 2; p++)
                {
                    var pb = _board.Players[p];
                    for (int i = 0; i < pb.Monsters.Count; i++)
                        if (pb.Monsters[i] is FieldCard m) multi.Choices.Add(new Choice { Label = _cardPack!.Get(m.Code)?.Name ?? "a monster", Card = new CardRef(m.Code, (byte)p, Location.MZone, (uint)i) });
                    for (int i = 0; i < pb.SpellTraps.Count && i < 6; i++)
                        if (pb.SpellTraps[i] is FieldCard t) multi.Choices.Add(new Choice { Label = t.IsFaceUp ? _cardPack!.Get(t.Code)?.Name ?? "a card" : "a Set card", Card = new CardRef(t.Code, (byte)p, Location.SZone, (uint)i) });
                }
                int a0 = Answers();
                _view.ShowChoices(multi, false);
                yield return k.Frames(5);
                yield return NavigateTo(() => MonsterView(0, PbBlueEyes));
                var key = _view.DebugPadKey;
                int index = multi.Choices.FindIndex(c => c.Card is { } r && BoardView.PadKey(r.Controller, r.Location, (int)r.Sequence) == key);
                yield return k.Press(GamepadButton.South);
                yield return k.Frames(5);
                var tags = _view.DebugPickTags;
                string tagText = tags.TryGetValue(key, out var t1) ? t1.text : "(none)";
                int others = tags.Count(p => p.Key != key && p.Value.text == "Pick");
                int diamonds = _view.DebugPickedDiamonds;
                bool picked = index >= 0 && _view.Prompt.IsSelected(index);
                int slot = index >= 0 ? _view.Prompt.DebugSlotOf(index) : -1;
                var rowLabel = slot >= 0 ? _view.Prompt.DebugRowLabel(slot) : "(not shown)";
                yield return new WaitForSecondsRealtime(0.2f);
                yield return Shot("picked");
                if (check)
                {
                    Note("107", $"(N9) a multi-pick: A on {key} picked it ({picked}); its tag reads \"{tagText}\", {others} other cards still \"Pick\" of {multi.Choices.Count - 1}; 45 degree badges {diamonds}; its decision row reads \"{Short(rowLabel)}\"",
                        picked && tagText == "✓ Picked" && others == multi.Choices.Count - 1 && diamonds == 0 && rowLabel.StartsWith("✓ "));
                    // 108 (N10). Reduced motion: the pick glows hold (then, without it, they breathe: the measure sees a pulse).
                    FxSettings.ReducedMotionOverride = true;
                    yield return k.Frames(2);
                    float lo = float.MaxValue, hi = float.MinValue, plo = float.MaxValue, phi = float.MinValue;
                    int glows = 0;
                    for (float t = 0; t < 0.7f; t += Time.unscaledDeltaTime)
                    {
                        var a = _view.DebugPickGlowAlphas();
                        glows = Math.Max(glows, a.Count);
                        if (a.Count > 0) { lo = Mathf.Min(lo, a[0]); hi = Mathf.Max(hi, a[0]); }
                        yield return null;
                    }
                    FxSettings.ReducedMotionOverride = false;
                    for (float t = 0; t < 0.9f; t += Time.unscaledDeltaTime)
                    {
                        var a = _view.DebugPickGlowAlphas();
                        if (a.Count > 0) { plo = Mathf.Min(plo, a[0]); phi = Mathf.Max(phi, a[0]); }
                        yield return null;
                    }
                    FxSettings.ReducedMotionOverride = null;
                    Note("108", $"(N10) Reduced motion: {glows} pick glows; the first's alpha stays {lo:0.000}..{hi:0.000} over 0.7 s (without it {plo:0.000}..{phi:0.000})",
                        glows > 0 && hi - lo < 0.01f && phi - plo > 0.05f);
                    // 109. A picked decision row loses no line: a label that just fits three lines alone but not with "✓ " before
                    // it (short words to the limit) is laid out with room for the tick (cut in the middle, its end kept), so
                    // picked, every line of it still shows.
                    {
                        var longLabel = _view.Prompt.DebugLabelAtLimit(new[] { new[] { "aa", "bbb", "c", "dddd", "ee", "f" }, new[] { "word" }, new[] { "mm", "n" }, new[] { "abcdefghij" }, new[] { "Special", "Summon", "from", "your", "Deck" }, new[] { "i", "ii", "iii" } }, out var why);
                        if (longLabel == null) Note("109", $"a picked decision row loses no line: no label at the limit was found ({why})", false);
                        else
                        {
                            var list = new ChoiceSet { Title = "Declare (staged)", Detail = "A staged list: the check answers nothing.", Mode = ChoiceMode.Multi, Min = 1, Max = 1,
                                Prompt = new AnnounceNumberPrompt() };
                            list.Choices.Add(new Choice { Label = longLabel });
                            list.Choices.Add(new Choice { Label = "Another" });
                            _view.ShowChoices(list, false);
                            yield return k.Frames(3);
                            int s0 = _view.Prompt.DebugSlotOf(0);
                            bool fitsBefore = _view.Prompt.DebugSlotFits(s0);
                            _view.Prompt.ClickChoice(0);
                            yield return k.Frames(3);
                            int s1 = _view.Prompt.DebugSlotOf(0);
                            var shown = _view.Prompt.DebugRowLabel(s1);
                            bool fits = _view.Prompt.DebugSlotFits(s1);
                            yield return Shot("picked-row");
                            string end = longLabel.Substring(longLabel.Length - 8);
                            Note("109", $"a picked decision row loses no line ({why}): a {longLabel.Length}-character label at the three-line limit fits its row unpicked ({fitsBefore}); picked it reads \"...{shown.Substring(Math.Max(0, shown.Length - 40))}\" ({shown.Length} characters, the tick first {shown.StartsWith("✓ ")}, its end \"{end}\" kept {shown.EndsWith(end)}) and every line fits its row ({fits})",
                                fitsBefore && fits && shown.StartsWith("✓ ") && shown.EndsWith(end));
                        }
                    }
                }
                _view.ShowChoices(set, false);
                yield return k.Frames(5);
                if (check && Answers() != a0) Note("107", "(N9) the staged multi-pick answered something", false);
            }

            // 59. A zone choice: exactly the legal empty zones may have the focus (walked with the D-pad).
            IEnumerator ZoneRow(ChoiceSet set)
            {
                yield return k.Frames(4);
                var legal = new HashSet<string>(set.Choices.Where(c => c.Card != null).Select(c => BoardView.PadKey(c.Card!.Value.Controller, c.Card!.Value.Location, (int)c.Card!.Value.Sequence)));
                var items = PadFocus.DebugItems().Where(i => i.key.StartsWith("c") || i.key.StartsWith("p")).Select(i => i.key).ToList();
                var seen = new HashSet<string>();
                bool legalOnly = true;
                foreach (var dir in new[] { GamepadButton.DpadLeft, GamepadButton.DpadLeft, GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadUp, GamepadButton.DpadDown, GamepadButton.DpadLeft })
                {
                    yield return k.Press(dir);
                    var key = PadFocus.DebugCurrentKey;
                    if (key.StartsWith("c") || key.StartsWith("p")) { seen.Add(key); legalOnly &= legal.Contains(key); }
                }
                bool empty = legal.All(key => _view.DebugPadView(key) is RectTransform v && v.name == "ZoneTarget");
                // 105 (N7). "Place here" keeps its gold (JAK-97: gold is "you can act"): every legal slot gold with its words.
                {
                    var looks = new List<string>();
                    bool gold = legal.Count > 0;
                    foreach (var key in legal)
                    {
                        var v = _view.DebugPadView(key);
                        var img = v != null ? v.GetComponent<Image>() : null;
                        var words = v != null ? v.GetComponentInChildren<Text>()?.text ?? "" : "";
                        var c = img != null ? img.color : Color.clear;
                        bool ok = v != null && v.name == "ZoneTarget" && Mathf.Abs(c.r - 1f) < 0.02f && Mathf.Abs(c.g - 0.79f) < 0.02f && Mathf.Abs(c.b - 0.25f) < 0.02f && Mathf.Abs(c.a - 0.75f) < 0.02f && words == "Place\nhere";
                        gold &= ok;
                        looks.Add($"{key} {ColorUtility.ToHtmlStringRGBA(c)} \"{words.Replace("\n", " ")}\" ({ok})");
                    }
                    Note("105", $"(N7) \"Place here\" keeps its gold in a zone choice: {string.Join("; ", looks)}", gold);
                }
                yield return ZoneShots();
                Note("59", $"a zone choice ({set.Choices.Count} zones): the focusable board items are {string.Join(" ", items)} (legal {string.Join(" ", legal)}); empty zone slots ({empty}); the D-pad went over {string.Join(" ", seen)} (legal only {legalOnly})",
                    items.Count > 0 && items.All(legal.Contains) && legal.All(items.Contains) && empty && legalOnly && seen.Count >= Math.Min(2, legal.Count));
            }

            // 50. A target selection: the D-pad walked many times never lands on an illegal card.
            IEnumerator TargetRow(ChoiceSet set, bool shots)
            {
                yield return k.Frames(4);
                var walk = new List<string>();
                bool legalOnly = true;
                var dirs = new[] { GamepadButton.DpadLeft, GamepadButton.DpadUp, GamepadButton.DpadRight, GamepadButton.DpadDown };
                for (int i = 0; i < 32; i++)
                {
                    yield return k.Press(dirs[(i * 7 + i / 4) % 4]);
                    var cur = PadFocus.Current;
                    var key = PadFocus.DebugCurrentKey;
                    bool board = _view.DebugPadKey.Length > 0;
                    bool ok = cur != null && (board ? _view.DebugPadIsLegal(cur) : (_view.Dialogs.Root != null && cur.IsChildOf(_view.Dialogs.Root)) || cur.IsChildOf(_view.DebugPromptRoot));
                    legalOnly &= ok;
                    if (walk.Count == 0 || walk[walk.Count - 1] != key) walk.Add(key);
                }
                var legalCount = set.Choices.Count(c => c.Card != null);
                // 106 (N8). Each legal card (and no other) wears a "Pick" tag: upright, inside the card, its top 5 px below the card's.
                {
                    var legalKeys = new HashSet<string>(set.Choices.Where(c => c.Card != null).Select(c => BoardView.PadKey(c.Card!.Value.Controller, c.Card!.Value.Location, (int)c.Card!.Value.Sequence)));
                    var tags = _view.DebugPickTags;
                    var looks = new List<string>();
                    bool ok = legalKeys.Count > 0;
                    foreach (var key in legalKeys)
                    {
                        if (!tags.TryGetValue(key, out var t)) { looks.Add($"{key} no tag"); ok = false; continue; }
                        float scale = t.screen.height / 22f;
                        float top = (t.card.yMax - t.screen.yMax) / scale;
                        bool inside = t.screen.xMin >= t.card.xMin - 0.5f && t.screen.xMax <= t.card.xMax + 0.5f && t.screen.yMin >= t.card.yMin - 0.5f && t.screen.yMax <= t.card.yMax + 0.5f;
                        bool tagOk = (t.text == "Pick" || t.text == "+") && t.fontSize >= 14 && Mathf.Abs(t.rotZ) < 0.5f && inside && Mathf.Abs(top - 5f) <= 1f;
                        ok &= tagOk;
                        looks.Add($"{key} \"{t.text}\" {t.fontSize}px turned {t.rotZ:0} top {top:0.0} inside {inside} ({tagOk})");
                    }
                    var stray = tags.Keys.Where(key => !legalKeys.Contains(key)).ToList();
                    bool theirs = legalKeys.Any(key => key.StartsWith("c1:") && tags.ContainsKey(key));
                    Note("106", $"(N8) a target selection: {legalKeys.Count} legal cards tagged: {string.Join("; ", looks)}; tags on other cards {stray.Count}; an opponent's card tagged upright ({theirs})",
                        ok && stray.Count == 0 && theirs);
                }
                Note("50", $"a target selection (\"{Short(set.Title)}\", {legalCount} legal): 32 D-pad presses went {string.Join(" > ", walk.Take(12))}{(walk.Count > 12 ? " ..." : "")}; never an illegal card ({legalOnly}; PadFocus at most {PadFocus.DebugMaxCostMs:0.0} ms a frame)",
                    legalOnly && walk.Count >= 2);
                yield return NavigateTo(() => ChoiceView(set, r => r.Controller == 1));
                yield return new WaitForSecondsRealtime(0.25f);
                if (shots) yield return Shot("target");
            }

            // 58. A yes/no: the focus starts on Yes (the first as drawn) and stays in the dialog.
            IEnumerator YesNoRow(bool shots)
            {
                yield return k.Frames(4);
                var root = _view.Dialogs.Root;
                var start = PadFocus.Current != null ? PadFocus.Current.name : "";
                yield return new WaitForSecondsRealtime(0.2f);
                if (shots) yield return Shot("yesno");
                bool trapped = true;
                foreach (var dir in new[] { GamepadButton.DpadUp, GamepadButton.DpadLeft, GamepadButton.DpadDown, GamepadButton.DpadRight, GamepadButton.DpadRight, GamepadButton.DpadUp })
                {
                    yield return k.Press(dir);
                    trapped &= PadFocus.Current != null && root != null && PadFocus.Current.IsChildOf(root);
                }
                Note("58c", $"a yes/no dialog: the focus starts on \"{start}\" and six D-pad presses stay inside it ({trapped})", start == "Yes" && trapped);
            }

            // =========================== Rows 63 (and the pad-run rows): the staged duel three times ===========================
            Ygo.Engine.Replays.Replay? replayOf = null;
            var byMouse = new List<byte[]>();
            var byPad = new List<byte[]>();
            var byPadBig = new List<byte[]>();
            string mouseSteps = "", padSteps = "", bigSteps = "";
            int w0 = Screen.width, h0 = Screen.height;
            var m0 = Screen.fullScreenMode;
            IEnumerator Size(int w, int h, FullScreenMode mode = FullScreenMode.Windowed)
            {
                if (Screen.width != w || Screen.height != h) Screen.SetResolution(w, h, mode);
                float until = Time.realtimeSinceStartup + 4;
                while ((Screen.width != w || Screen.height != h) && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            try
            {
                yield return Size(1280, 720);
                if (_menu.IsOpen) _menu.Close();
                if (_settings.IsOpen) _settings.Close();
                // By mouse, the Cursor style, the pad untouched.
                PadSettings.Style = PadStyle.Cursor;
                PadFocus.DebugReset();
                Stage();
                yield return Until(() => _board.Turn >= 1, 10);
                yield return PlayTurn(false, byMouse, extras: false, shots: false);
                mouseSteps = string.Join(", ", stepLog);
                k.Mouse(k.Park, false);
                yield return k.Frames(3);

                // By pad at 1280x720, with the board rows on the way.
                PadSettings.Style = PadStyle.Highlight;
                PadFocus.DebugReset();
                PadFocus.DebugResetCost();
                Stage();
                // Slowly through their turn's start (the speed changes no answer), so it can be held with nothing asked.
                speedIndex = 0;
                UpdateControls();
                yield return Until(() => _board.Turn >= 1, 20);
                yield return k.Engage();
                // Their turn, nothing asked (chains declined as the plan does, by B): held there for row 53 and to roam onto their
                // Celtic Guardian, so the next chain prompt arrives with the focus elsewhere (row 60).
                {
                    float until = Time.realtimeSinceStartup + 20;
                    while (Time.realtimeSinceStartup < until && _board.TurnPlayer == 1)
                    {
                        var pending = _view.Prompt.Current;
                        if (pending == null) { _paused = true; yield return k.Frames(3); if (_view.Prompt.Current == null) break; _paused = false; continue; }
                        if ((pending.IsChain || _view.Dialogs.Kind == "chain") && pending.CanCancel) { yield return k.Frames(3); yield return k.Press(GamepadButton.East); yield return k.Frames(3); }
                        else break;
                    }
                    if (_paused && _view.Prompt.Current == null && _board.TurnPlayer == 1)
                    {
                        leftChecked = true;
                        yield return LeftRow();
                        yield return NavigateTo(() => _view.DebugPadView("c1:4:2"), 16);
                        // 70. A card's menu with nothing asked (their card: Details / Cancel): B takes the focus back to that card,
                        // not to a card used in an earlier decision (the mouse run's last one is still remembered).
                        {
                            var key = _view.DebugPadKey;
                            yield return k.Press(GamepadButton.South);
                            yield return k.Frames(4);
                            bool menu = _view.ActionMenuOpen;
                            yield return k.Press(GamepadButton.East);
                            yield return k.Frames(5);
                            Note("70", $"A on {key} with nothing asked opened its menu ({menu}); B closed it ({!_view.ActionMenuOpen}) and the focus is back on \"{_view.DebugPadKey}\"",
                                key == "c1:4:2" && menu && !_view.ActionMenuOpen && _view.DebugPadKey == key);
                        }
                        roamKey = _view.DebugPadKey;
                        roamArmed = roamKey == "c1:4:2";
                    }
                    _paused = false;
                    // Slowly on to the next decision: a chain prompt takes the focus from the roaming card (60a); declined (B, as
                    // the plan does), the focus goes back to that card while nothing is asked (60b).
                    if (roamArmed)
                    {
                        yield return Until(() => _view.Prompt.Current != null, 40);
                        var chain = _view.Prompt.Current;
                        if (chain != null && (chain.IsChain || _view.Dialogs.Kind == "chain") && chain.CanCancel)
                        {
                            yield return k.Frames(4);
                            var cur = PadFocus.Current;
                            bool inDialog = cur != null && _view.Dialogs.Root != null && cur.IsChildOf(_view.Dialogs.Root) && cur == _view.Dialogs.PadStart;
                            Note("60a", $"a chain prompt arrived while the focus roamed on their card \"{roamKey}\": it went to the dialog's start ({inDialog})", inDialog);
                            yield return CheckFieldRows(chain);
                            yield return k.Press(GamepadButton.East);
                            yield return Until(() => _view.Prompt.Current != chain, 5);
                            yield return k.Frames(4);
                            var back = _view.DebugPadKey;
                            bool idle = _view.Prompt.Current == null;
                            Note("60b", $"declined, with nothing asked ({idle}) the focus went back to where it roamed (\"{back}\", was \"{roamKey}\")", idle && back == roamKey);
                            roamChecked = true;
                        }
                        roamArmed = false;
                    }
                    speedIndex = Speeds.Length - 1;
                    UpdateControls();
                }
                yield return PlayTurn(true, byPad, extras: true, shots: true);
                padSteps = string.Join(", ", stepLog);

                // By pad at 1920x1080 (screenshots of the hand, a monster, their card, the phase bar, the target and the yes/no).
                yield return Size(1920, 1080);
                targetChecked = yesnoChecked = false;
                PadFocus.DebugReset();
                Stage();
                yield return Until(() => _board.Turn >= 1, 10);
                yield return k.Engage();
                bool bigShots = false;
                IEnumerator BigShots()
                {
                    bigShots = true;
                    _paused = true;
                    yield return k.Frames(4);
                    foreach (var (name, find) in new (string, Func<RectTransform?>)[]
                             { ("hand", () => HandView(PbStratos)), ("monster", () => MonsterView(0, PbBlueEyes)), ("opponent", () => MonsterView(1, PbCeltic)) })
                    {
                        yield return NavigateTo(find);
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return Shot(name);
                    }
                    yield return StripRow();
                    yield return k.Press(GamepadButton.East); // (B with nothing open: the phase bar, JAK-116)
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Shot("phases");
                    yield return k.Press(GamepadButton.East);
                    yield return k.Frames(4);
                    // The yes/no, staged as in the first pad run (nothing answered), then the decision back.
                    var real = _view.Prompt.Current;
                    var yesNo = new ChoiceSet { Title = "Use the effect?", Detail = "A staged question: the check presses no button on it.",
                        Prompt = new EffectYesNoPrompt { Card = new CardRef(PbStratos, 0, Location.Hand, 0) } };
                    yesNo.Choices.Add(new Choice { Label = "Yes" });
                    yesNo.Choices.Add(new Choice { Label = "No" });
                    _view.ShowChoices(yesNo, false);
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot("yesno");
                    _view.ShowChoices(real, false);
                    yield return k.Frames(5);
                    // The staged pick's shots at this size (last, the decision put back after).
                    if (real != null) yield return PickedRow(real, false);
                    else Note("107", "(N9) no decision up for the 1920x1080 picked shot", false);
                    _paused = false;
                }
                yield return PlayTurn(true, byPadBig, extras: false, shots: true, atMain: BigShots);
                bigSteps = string.Join(", ", stepLog) + (bigShots ? "" : " (no Main decision for the shots)");
                replayOf = _recording;
            }
            finally
            {
                // The window as found (C1's rows from 16 on run at 1920x1080; the check's own end puts the first size back).
                if (Screen.width != w0 || Screen.height != h0) Screen.SetResolution(w0, h0, m0);
            }
            yield return Size(w0, h0, m0);

            // ---- F4 (JAK-116). Their turn, nothing asked: a tap of B does nothing; held, a panel "Hold B to skip turn" with a bar that
            //      rises; let go at about 1 s nothing is skipped; held 1.5 s the turn is skipped, exactly once --------------------------
            // F4c (JAK-116 follow-up): the same in the Cursor style.
            foreach (var (fRow, fStyle) in new[] { ("F4", PadStyle.Highlight), ("F4c", PadStyle.Cursor) })
            {
                PadSettings.Style = fStyle;
                PadFocus.DebugReset();
                Stage();
                speedIndex = 0;
                UpdateControls();
                yield return Until(() => _board.Turn >= 1, 20);
                yield return k.Engage();
                // (Their turn held with nothing asked, chains declined by B as the pad run does.)
                float until = Time.realtimeSinceStartup + 20;
                while (Time.realtimeSinceStartup < until && _board.TurnPlayer == 1)
                {
                    var pending = _view.Prompt.Current;
                    if (pending == null) { _paused = true; yield return k.Frames(3); if (_view.Prompt.Current == null) break; _paused = false; continue; }
                    if ((pending.IsChain || _view.Dialogs.Kind == "chain") && pending.CanCancel) { yield return k.Frames(3); yield return k.Press(GamepadButton.East); yield return k.Frames(3); }
                    else break;
                }
                bool ready = _paused && _view.Prompt.Current == null && _board.TurnPlayer == 1 && CanSkipTurn() && _view.NothingOverField;
                int skips0 = DebugHoldSkips;
                float Now() => Time.realtimeSinceStartup;
                // A tap.
                yield return k.Press(GamepadButton.East);
                yield return new WaitForSecondsRealtime(0.6f);
                bool tapNothing = !SkipState.running && DebugHoldSkips == skips0 && _view.DebugHoldSkip == null && _board.TurnPlayer == 1;
                // Held, let go at about 1 s.
                k.State(new GamepadState().WithButton(GamepadButton.East));
                float t0 = Now();
                yield return Until(() => _view.DebugHoldSkip != null, 1f);
                var early = _view.DebugHoldSkip;
                float earlyAt = Now() - t0;
                yield return Until(() => Now() - t0 >= 0.6f, 1f);
                var mid = _view.DebugHoldSkip;
                float midAt = Now() - t0;
                if (fStyle == PadStyle.Highlight) yield return FbShot("pad116-hold-skip");
                yield return Until(() => Now() - t0 >= 1.0f, 1f);
                var late = _view.DebugHoldSkip;
                k.State(new GamepadState());
                float shortHold = Now() - t0;
                yield return k.Frames(3);
                bool hidden = _view.DebugHoldSkip == null;
                yield return new WaitForSecondsRealtime(0.6f);
                bool shortNothing = !SkipState.running && DebugHoldSkips == skips0 && _view.DebugHoldSkip == null && _board.TurnPlayer == 1;
                // Held 1.5 s: skipped, once (held on half a second more: still once).
                k.State(new GamepadState().WithButton(GamepadButton.East));
                float t1 = Now();
                yield return Until(() => DebugHoldSkips > skips0 || SkipState.running, 3f);
                float took = Now() - t1;
                bool skipped = SkipState.running || _board.TurnPlayer == 0;
                yield return new WaitForSecondsRealtime(0.5f);
                k.State(new GamepadState());
                yield return k.Frames(3);
                int fired = DebugHoldSkips - skips0;
                // The panel: the pad's B label, 18 px or more at 1080, near the bottom centre, above the hint strip, over no prompt.
                string want = $"Hold {ControllerBindings.Label(PadAction.Back)} to skip turn";
                var legend = ControllerSupport.Instance?.Overlay?.Find("Legend") as RectTransform;
                Rect? strip = legend != null && legend.gameObject.activeInHierarchy ? ScreenRect(legend) : (Rect?)null;
                bool placed = mid is { } hp && Mathf.Abs(hp.rect.center.x - Screen.width / 2f) <= 2f && hp.rect.yMin < Screen.height * 0.25f
                              && (strip is not Rect hs || hp.rect.yMin >= hs.yMax - 1f || hp.rect.xMax <= hs.xMin || hp.rect.xMin >= hs.xMax)
                              && !(_view.DebugPromptRoot.gameObject.activeInHierarchy && ScreenRect(_view.DebugPromptRoot).Overlaps(hp.rect));
                bool panelOk = early is { } he && mid is { } hm && late is { } hl && he.text == want && he.size >= 18 && hm.fill > he.fill + 0.1f && hl.fill > hm.fill
                               && Mathf.Abs(hm.fill - midAt / 1.5f) < 0.12f && placed;
                Note(fRow, $"{(fStyle == PadStyle.Cursor ? "the Cursor style: " : "")}their turn, nothing asked (ready {ready}): a tap of B did nothing ({tapNothing}); held, the panel \"{early?.text}\" ({early?.size} px) showed at {earlyAt:0.00} s, its bar {early?.fill:0.00} -> {mid?.fill:0.00} at {midAt:0.00} s -> {late?.fill:0.00} "
                           + $"(at {mid?.rect}, the strip {strip}; placed {placed}); let go at {shortHold:0.00} s: hidden ({hidden}), nothing skipped ({shortNothing}); held again: skipped after {took:0.00} s ({skipped}), {fired} time(s)",
                    ready && tapNothing && panelOk && hidden && shortHold < 1.4f && shortNothing && skipped && fired == 1 && took >= 1.4f && took < 2.2f);
                _paused = true;
                PadSettings.Style = PadStyle.Highlight;
            }

            foreach (var row in new[] { "49", "50", "51", "52", "53", "54", "105", "106", "107", "108", "109" })
                report($"{row}. {(notes.TryGetValue(row, out var t) ? t : "(not reached in the pad run)")}", oks.TryGetValue(row, out var ok) && ok);
            bool Same(List<byte[]> a, List<byte[]> b) => a.Count == b.Count && a.Zip(b, (x, y) => x.SequenceEqual(y)).All(e => e);
            bool covered = mouseSteps.Contains("disc Summon") && mouseSteps.Contains("target") && mouseSteps.Contains("attack target") && mouseSteps.Contains("decline");
            report($"63. one turn by pad gives the mouse's ResponseLog byte for byte: mouse {byMouse.Count} responses, pad at 1280x720 {byPad.Count} ({Same(byMouse, byPad)}), pad at 1920x1080 {byPadBig.Count} ({Same(byMouse, byPadBig)}); "
                   + $"a summon, a target, an attack target and a chain prompt were all in it ({covered}); mouse steps: {mouseSteps}; pad: {padSteps}; big: {bigSteps}",
                byMouse.Count > 10 && Same(byMouse, byPad) && Same(byMouse, byPadBig) && covered && !padSteps.Contains("NOT ") && !mouseSteps.Contains("NOT ") && !bigSteps.Contains("NOT "));

            // ---- 60. Roaming: a CPU-vs-CPU duel redrawing as it plays keeps the focus on a card; and the chain prompt above ----
            {
                PadSettings.Style = PadStyle.Highlight;
                PadFocus.DebugReset();
                _pickCharacter[0] = ryo;
                _pickDeck[0] = PbDeck;
                _pickCharacter[1] = Math.Max(0, _roster.FindIndex((p) => p.Id != "rookie-ryo" && IsFreeCharacter(_roster.IndexOf(p))));
                _pickDeck[1] = PbDeck;
                seed = 78;
                _paused = false;
                NewDuel();
                speedIndex = 3;
                UpdateControls();
                yield return Until(() => _board.Turn >= 2, 30);
                yield return k.Engage();
                // A card (not a pile, whose key never changes): one on the field, preferring a set one (it stays put).
                RectTransform? Pick() => _view.DebugPadGroup("theirs").Concat(_view.DebugPadGroup("mine")).Where(v => (_view.DebugPadKeyOf(v) ?? "").StartsWith("c") && !(_view.DebugPadKeyOf(v) ?? "").Contains(":2:"))
                    .OrderBy(v => (_view.DebugPadKeyOf(v) ?? "").Contains(":8:") ? 0 : 1).FirstOrDefault();
                yield return NavigateTo(Pick);
                var key = _view.DebugPadKey;
                int renders = 0, renders0 = _view.DebugRenders;
                string badAt = "", lastKey = key;
                int offFrames = 0;
                float until = Time.realtimeSinceStartup + 3;
                bool kept = true;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return new WaitForEndOfFrame();
                    // As drawn this frame (after LateUpdate): the screen is the board and the frame is up; the key at the end.
                    var pk = PadFocus.DebugCurrentKey;
                    bool fine = PadFocus.DebugScreenId == "board" && PadFocus.DebugFrameRect != null;
                    if (!fine)
                    {
                        offFrames++;
                        if (badAt.Length == 0) badAt = $"screen \"{PadFocus.DebugScreenId}\", key \"{pk}\", driving {PadFocus.Driving}, last \"{lastKey}\" ({(lastKey.Length > 0 ? _view.DebugPadWhy(lastKey) : "-")})";
                    }
                    else lastKey = pk;
                    kept &= fine;
                    renders++;
                }
                bool watching = _human == null && _view.Prompt.Current == null;
                // The last read on a settled frame: a redraw in the very last frame recreates the card, and PadFocus finds it again by
                // its key on the next one (a frame or two); a focus that moved to another key, or stays lost, still fails.
                {
                    // (Up to 10 frames, at most 3 s: the diagnostics saw a gap of at most 2 frames, 401 ms on a locked screen.)
                    float settleUntil = Time.realtimeSinceStartup + 3f;
                    for (int f = 0; f < 10 && _view.DebugPadKey.Length == 0 && Time.realtimeSinceStartup < settleUntil; f++) yield return null;
                }
                int redrawn = _view.DebugRenders - renders0;
                bool stillThere = _view.DebugPadView(key) != null;
                report($"60. roaming: in a CPU-vs-CPU duel (watching {watching}) the focus on \"{key}\" stays on that card through {_view.DebugRenders - renders0} redraws, the card still there {_view.DebugPadView(key) != null} ({kept}{(badAt.Length > 0 ? $": {offFrames} frames off, first at " + badAt : "")}, now \"{_view.DebugPadKey}\", frame {PadFocus.DebugFrameRect != null}); "
                       + $"{(notes.TryGetValue("60a", out var a) ? a : "60a not reached")}; {(notes.TryGetValue("60b", out var b) ? b : "60b not reached")}",
                    watching && kept && key.StartsWith("c") && redrawn >= 1 && stillThere && key == PadFocus.DebugCurrentKey && key == _view.DebugPadKey && PadFocus.DebugFrameRect != null && oks.TryGetValue("60a", out var oa) && oa && oks.TryGetValue("60b", out var ob) && ob);
                // Row 60's diagnostics (logged, never asserted): 20 redraws, each followed for 30 frames with no pad input, sampled
                // where the coroutines run (after Update: the redraw this frame has already recreated the cards) and at the frame's end
                // (after the frame is drawn); a gap is a sample with no board key. Once, A is pressed in a gap frame.
                {
                    int gaps = 0, gapEnds = 0, longest = 0, run = 0, cycles = 0;
                    float gapStart = 0, longestMs = 0;
                    bool pressed = false;
                    string pressNote = "no gap to press A in";
                    for (int cycle = 0; cycle < 20 && _board.Winner < 0; cycle++)
                    {
                        int r0 = _view.DebugRenders;
                        float wait = Time.realtimeSinceStartup + 3;
                        while (_view.DebugRenders == r0 && Time.realtimeSinceStartup < wait) yield return null;
                        if (_view.DebugRenders == r0) break;
                        cycles++;
                        for (int f = 0; f < 30; f++)
                        {
                            var boardKey = _view.DebugPadKey;
                            var cur = PadFocus.Current;
                            bool gap = boardKey.Length == 0;
                            Debug.Log($"pad diag 60: cycle {cycle} frame +{f} after-update key \"{boardKey}\" focus key \"{PadFocus.DebugCurrentKey}\" current null {cur == null} (alive object {(object?)cur != null}) park null {PadFocus.ParkPoint == null} driving {PadFocus.Driving} frame-shown {PadFocus.DebugFrameRect != null}");
                            if (gap)
                            {
                                gaps++;
                                if (run == 0) gapStart = Time.realtimeSinceStartup;
                                run++;
                                if (!pressed)
                                {
                                    pressed = true;
                                    int c0 = _view.DebugCardClicks;
                                    var before = PadFocus.DebugCurrentKey;
                                    k.State(new GamepadState().WithButton(GamepadButton.South));
                                    yield return k.Frames(2);
                                    k.State(new GamepadState());
                                    yield return k.Frames(3);
                                    var hit = _view.DebugLastCardClicked;
                                    pressNote = $"A pressed in a gap frame (focus key then \"{before}\"): card clicks {_view.DebugCardClicks - c0}, the last on {BoardView.PadKey(hit.controller, hit.location, hit.sequence)}, menu open {_view.ActionMenuOpen}, focus now \"{_view.DebugPadKey}\"";
                                    Debug.Log("pad diag 60: " + pressNote);
                                    if (_view.ActionMenuOpen) { yield return k.Press(GamepadButton.East); yield return k.Frames(3); }
                                    run = 0;
                                    continue;
                                }
                            }
                            else if (run > 0)
                            {
                                gapEnds++;
                                float ms = (Time.realtimeSinceStartup - gapStart) * 1000;
                                if (run > longest) longest = run;
                                if (ms > longestMs) longestMs = ms;
                                run = 0;
                            }
                            yield return new WaitForEndOfFrame();
                            Debug.Log($"pad diag 60: cycle {cycle} frame +{f} end-of-frame focus key \"{PadFocus.DebugCurrentKey}\" board key \"{_view.DebugPadKey}\" frame-shown {PadFocus.DebugFrameRect != null}");
                            yield return null;
                        }
                    }
                    Debug.Log($"pad diag 60: {cycles} redraw cycles, {gaps} gap samples, {gapEnds} gaps that ended with no input (longest {longest} frames, {longestMs:0} ms), {(run > 0 ? $"one still open at the end ({run} frames)" : "none left open")}; {pressNote}");
                }
                _paused = true;
                replayOf = _recording; // (this CPU-vs-CPU duel: row 73 watches its replay)
            }

            // ---- 73. Watching a replay (the staged duel's): the focus roams its cards and reaches the watch bar and back ---------
            {
                if (replayOf != null)
                {
                    PadFocus.DebugReset();
                    WatchReplay(replayOf, 0);
                    _paused = false;
                    speedIndex = 3;
                    UpdateControls();
                    yield return Until(() => _board.Turn >= 2, 30);
                    _paused = true;
                    yield return k.Frames(5);
                    yield return k.Engage();
                    RectTransform? Bar(string label) => _view.PadRoot?.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled && b.GetComponentInChildren<Text>()?.text == label).Select(b => (RectTransform)b.transform).FirstOrDefault();
                    // (A replay has no staged cards: the first card of the bottom hand, else of the field.)
                    var keysNow = _view.DebugPadKeys();
                    var cardKey = keysNow.FirstOrDefault(x => x.StartsWith("c0:")) ?? keysNow.FirstOrDefault(x => x.StartsWith("c")) ?? "";
                    yield return NavigateTo(() => _view.DebugPadView(cardKey));
                    bool card = navOk;
                    yield return NavigateTo(() => Bar("Step"));
                    bool bar = navOk;
                    yield return NavigateTo(() => _view.DebugPadView(cardKey));
                    bool back = navOk;
                    var legend = ControllerSupport.DebugLegend;
                    report($"73. watching a replay (watch bar {_view.WatchBarShowing}): the D-pad reached a card {cardKey} ({card}; {keysNow.Count} board items, turn {_board.Turn}), the watch bar's Step ({bar}) and the card again ({back}); the hints \"{Short(legend)}\"",
                        _view.WatchBarShowing && card && bar && back && legend.Contains("pause"));
                    _paused = false;
                }
                else report("73. watching a replay: no recording of the staged duel", false);
            }

            // ---- 61. A tag duel's board: every card and pile reached by the D-pad (four bots; paused) ----------------------------
            {
                if (_menu.IsOpen) _menu.Close();
                _tagSetup.Open();
                var lineup = _tagSetup.DebugLineup;
                var free = Enumerable.Range(0, _roster.Count).Where(IsFreeCharacter).Take(4).ToList();
                for (int i = 0; i < 4 && i < free.Count; i++) { lineup.Characters[i] = free[i]; lineup.Decks[i] = DeckChoices(_roster[free[i]])[0]; }
                _tagSetup.DebugStart();
                speedIndex = Speeds.Length - 1;
                UpdateControls();
                _paused = false;
                yield return Until(() => _board.Turn >= 4 || (_runner?.IsFinished ?? true), 40);
                _paused = true;
                yield return new WaitForSecondsRealtime(0.8f);
                PadFocus.DebugReset();
                yield return k.Engage();
                var all = _view.DebugPadKeys();
                var reached = new HashSet<string>();
                string firstMiss = "";
                void Note2() { if (_view.DebugPadKey.Length > 0) reached.Add(_view.DebugPadKey); }
                foreach (var key in all)
                {
                    if (reached.Contains(key)) continue;
                    yield return NavigateTo(() => _view.DebugPadView(key));
                    if (!navOk && firstMiss.Length == 0) firstMiss = $"to {key}: {string.Join(" ", navTrace)}";
                    Note2();
                    // Then along its row both ways.
                    for (int i = 0; i < 10; i++) { var before = _view.DebugPadKey; yield return k.Press(GamepadButton.DpadLeft); Note2(); if (_view.DebugPadKey == before) break; }
                    for (int i = 0; i < 12; i++) { var before = _view.DebugPadKey; yield return k.Press(GamepadButton.DpadRight); Note2(); if (_view.DebugPadKey == before) break; }
                }
                var missed = all.Where(x => !reached.Contains(x)).ToList();
                var why = missed.Take(4).Select(x => _view.DebugPadWhy(x)).ToList();
                try
                {
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                    {
                        yield return Size(w, h);
                        yield return NavigateTo(() => _view.DebugPadGroup("theirs").OrderBy(v => v.anchoredPosition.y).FirstOrDefault());
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return Shot("tag");
                    }
                }
                finally { if (Screen.width != w0 || Screen.height != h0) Screen.SetResolution(w0, h0, m0); }
                yield return Size(w0, h0, m0);
                report($"61. a tag duel's board (_tag {_tag != null}, turn {_board.Turn}): the D-pad reached {reached.Count} of {all.Count} cards and piles{(missed.Count > 0 ? " (missed " + string.Join(" ", missed) + "; " + string.Join("; ", why) + "; reached " + string.Join(" ", reached) + "; first miss " + firstMiss + ")" : "")}",
                    _tag != null && all.Count >= 10 && missed.Count == 0);
            }

            // ---- 55. The Cursor style on the board: the d-pad still jumps by Snap, and no frame -----------------------------------
            {
                PadSettings.Style = PadStyle.Cursor;
                var from = new Vector2(Screen.width * 0.45f, Screen.height * 0.5f);
                _controller.DebugMoveTo(from);
                yield return k.Frames(3);
                var expect = k.ExpectSnap(from, Vector2.down);
                yield return k.Press(GamepadButton.DpadDown);
                var got = _controller.CursorPosition;
                bool noFrame = PadFocus.DebugFrameRect == null && !PadFocus.Owns && ControllerSupport.DebugCursorShown;
                report($"55. the Cursor style on the board: the d-pad jumps by Snap ({got} vs {expect}), no frame and the pointer shown ({noFrame}); the hint line \"{Short(ControllerSupport.DebugLegend)}\"",
                    Vector2.Distance(got, expect) < 0.5f && expect != from && noFrame && !ControllerSupport.DebugLegend.StartsWith("Pointer used"));
                PadSettings.Style = PadStyle.Highlight;
            }

            // ---- 56. The default style: nothing saved Highlight, a saved Cursor stays, a saved Highlight stays; checks Cursor -------
            {
                // The real read (Persist on, the getter's own rule) with the saved value given by the check, not PlayerPrefs: no
                // prefs are read or written on any platform; put back in a finally (and by the check's restore at quit).
                var had = PlayerPrefs.HasKey("pad.style") ? PlayerPrefs.GetString("pad.style") : null;
                PadStyle none, cursor, highlight, junk;
                string? given = null;
                try
                {
                    PadSettings.DebugSavedStyle = () => given;
                    PadSettings.Persist = true;
                    PadStyle Read(string? saved) { given = saved ?? ""; PadSettings.Reload(); return PadSettings.Style; }
                    none = Read(null);
                    cursor = Read("Cursor");
                    highlight = Read("Highlight");
                    junk = Read("Sideways");
                }
                finally
                {
                    PadSettings.DebugSavedStyle = null;
                    PadSettings.Persist = false;
                    PadSettings.Reload();
                }
                var checkRun = PadSettings.Style;
                report($"56. the default style (the getter's own read with the saved value given, no prefs touched): nothing saved {none}, saved \"Cursor\" {cursor}, saved \"Highlight\" {highlight}, junk {junk}; DefaultStyle {PadSettings.DefaultStyle}; a check run (Persist off, CheckStyle {PadSettings.CheckStyle}) {checkRun}; pad.style back to {(had ?? "(none)")}",
                    none == PadStyle.Highlight && cursor == PadStyle.Cursor && highlight == PadStyle.Highlight && junk == PadStyle.Highlight
                    && PadSettings.DefaultStyle == PadStyle.Highlight && checkRun == PadStyle.Cursor && IsCheckRun
                    && (PlayerPrefs.HasKey("pad.style") ? PlayerPrefs.GetString("pad.style") : null) == had);
                PadSettings.Style = PadStyle.Highlight;
            }

            // ---- 57. Read card's binding: R3 by default; an old save with another action on R3 keeps it, Read card a free button --
            {
                var fresh = ControllerBindings.Load(_ => "");
                var old = ControllerBindings.Defaults.Where(p => p.Key != PadAction.Reader).ToDictionary(p => p.Key, p => p.Value);
                var plainOld = ControllerBindings.Load(a => old.TryGetValue(a, out var v) ? v : "");
                var onR3 = new Dictionary<PadAction, string>(old) { [PadAction.Terms] = "rightStickPress" };
                var moved = ControllerBindings.Load(a => onR3.TryGetValue(a, out var v) ? v : "");
                bool ok = fresh[PadAction.Reader] == "rightStickPress" && plainOld[PadAction.Reader] == "rightStickPress"
                          && moved[PadAction.Terms] == "rightStickPress" && moved[PadAction.Reader] == "select" && moved.Values.Distinct().Count() == moved.Count
                          && onR3.All(p => moved[p.Key] == p.Value);
                report($"57. Read card ({ControllerBindings.Name(PadAction.Reader)}): fresh {fresh[PadAction.Reader]}, an old save without it {plainOld[PadAction.Reader]}, one with card terms on R3 keeps them there ({moved[PadAction.Terms]}) and Read card gets {moved[PadAction.Reader]}; {(notes.TryGetValue("57a", out var r) ? r : "57a not reached")}",
                    ok && oks.TryGetValue("57a", out var ra) && ra);
            }

            // ---- 58, 59, 62, 64 (from the pad run) and the screenshots -------------------------------------------------------
            report($"58. dialogs: {(notes.TryGetValue("58c", out var yn) ? yn : "58c (yes/no) not reached")}; {(notes.TryGetValue("58d", out var op) ? op : "58d (effect tabs) not reached")}; {(notes.TryGetValue("58b", out var cc) ? cc : "58b (Concede) not reached")}; {(notes.TryGetValue("58a", out var pp) ? pp : "58a (phase bar) not reached")}",
                new[] { "58a", "58b", "58c", "58d" }.All(x => oks.TryGetValue(x, out var o) && o));
            report($"59. {(notes.TryGetValue("59", out var z) ? z : "(no zone choice in the pad run)")}", oks.TryGetValue("59", out var zo) && zo);
            foreach (var row in new[] { "66", "67", "68", "69", "70", "72" })
                report($"{row}. {(notes.TryGetValue(row, out var t2) ? t2 : "(not reached in the pad run)")}", oks.TryGetValue(row, out var o2) && o2);
            report($"71. pile picker and viewer: {(notes.TryGetValue("71a", out var pa) ? pa : "71a not reached")}; {(notes.TryGetValue("71b", out var pb) ? pb : "71b not reached")}",
                oks.TryGetValue("71a", out var oa1) && oa1 && oks.TryGetValue("71b", out var ob1) && ob1);
            report($"62. the hint strip keeps clear of the hand and the decision list: {string.Join("; ", stripNotes)}", stripOk && stripNotes.Count >= 2
                && stripNotes.Any(n => n.StartsWith("1280x720")) && stripNotes.Any(n => n.StartsWith("1920x1080")));
            report($"64. {(notes.TryGetValue("64", out var m) ? m : "(not reached)")}", oks.TryGetValue("64", out var mo) && mo);
            // JAK-116 (owner 2026-12-12): F1 the Cursor style's pointer on a card's first option, F2 Y reads the card, F3 B opens the
            // phase bar on the current phase, F4 holding B skips their turn. (F5: the Core rows; F6: the Campaign rows.)
            report($"F1. {(notes.TryGetValue("F1", out var f1) ? f1 : "(not reached in the pad run)")}", oks.TryGetValue("F1", out var f1o) && f1o);
            report($"F2. Y reads the card in a duel: {(fbY.Count > 0 ? string.Join("; ", fbY) : "(not reached)")}", fbYOk && fbY.Count == 4);
            report($"F3. {(notes.TryGetValue("F3", out var f3) ? f3 : "(not reached in the pad run)")}", oks.TryGetValue("F3", out var f3o) && f3o);
            report($"F4. {(notes.TryGetValue("F4", out var f4) ? f4 : "(not reached)")}", oks.TryGetValue("F4", out var f4o) && f4o);
            // The same rows in the Cursor style, the one the owner plays in (JAK-116 follow-up).
            foreach (var row in new[] { "F2c", "F3c", "F4c" })
                report($"{row}. {(notes.TryGetValue(row, out var t) ? t : "(not reached)")}", oks.TryGetValue(row, out var ok) && ok);
            yield return k.Frames(2);
            var wanted = new[] { "hand", "monster", "opponent", "target", "yesno", "phases", "tag" };
            var missing = wanted.SelectMany(w => new[] { $"pad-board-{w}-1280x720.png", $"pad-board-{w}-1920x1080.png" }).Where(f => !boardShots.Any(s => s.EndsWith(f)) || !File.Exists(Path.Combine(k.Folder, f))).ToList();
            report($"65. board screenshots: {boardShots.Count} written (missing: {(missing.Count == 0 ? "none" : string.Join(", ", missing))})", missing.Count == 0);
            foreach (var shot in boardShots) Debug.Log($"pad check: screenshot {shot}");

            _paused = true;
            if (_menu.IsOpen) _menu.Close();
            _library.Delete(PbDeck);
            _library.Refresh();
        }
    }
}
#endif

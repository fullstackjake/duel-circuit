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
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s capsule rows G1 to G12 (JAK-54 U3; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.4): Gus's back room in the
    /// Highlight style with the check's test gamepad, every view of it in turn (the boxes, the shelf and its tape picker, the pay
    /// confirm, the pack replay, the build, the seat card, a round's result, the end card, the wall and a pin's list, the Log):
    /// the screen names itself "capsule", the frame starts on the view's red button and sits on it (row 4's rule), row 41's tour
    /// reaches every target of the view, A does what its button does, B steps back as Escape does (a result waits for its
    /// Continue), Y opens every pack on the replay and is taken elsewhere, the hints say so. Then the Cursor style's B through the
    /// same views (DuelController.ControllerBack), and shots at 1920x1080 and 1280x800. On the run's scratch save with a fixture
    /// vault swapped in (the capsule check's, CapsuleFixtureVault; no file written under campaign/); the save is copied first and
    /// put back at the end, the real capsule data swapped back. `-padrows capsule` runs only these (and row 99). Rounds are
    /// recorded through the engine (no duel is played here: -capsulecheck plays them).
    /// </summary>
    public sealed partial class DuelController
    {
        partial void PadRowsCapsule(PadEditorKit k, ref IEnumerator? rows) { rows = PadRowsOfCapsule(k); }

        private IEnumerator PadRowsOfCapsule(PadEditorKit k)
        {
            var report = k.Report;
            IEnumerator Frames(int n) => k.Frames(n);
            IEnumerator Press(GamepadButton b)
            {
                k.State(new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(3);
            }
            var screen = _campaignScreen;
            string Id() => PadFocus.DebugScreenId;
            PadKind Kind() => PadFocus.DebugScreenKind;
            string LabelOf(RectTransform? rt) => rt != null && rt.GetComponentInChildren<Text>() is Text t ? t.text : "(none)";
            string Short(string s) { s = s.Replace("\n", " "); return s.Length > 70 ? s.Substring(0, 70) + "..." : s; }
            string Legend() => ControllerSupport.DebugLegend;
            int Acts() => _padActs;
            RectTransform? Btn(string key) => screen.DebugCapsuleButton(key);
            RectTransform? ButtonIn(RectTransform? root, string label) =>
                root == null ? null : root.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled && b.GetComponentInChildren<Text>()?.text == label).Select(b => (RectTransform)b.transform).FirstOrDefault();
            IEnumerator FrameOn(RectTransform? rt)
            {
                yield return k.Engage();
                if (rt == null) yield break;
                PadFocus.FocusOn(rt);
                yield return k.Until(() => PadFocus.Current == rt, 20);
                yield return Frames(1);
            }
            IEnumerator ReadStory()
            {
                for (float t = Time.realtimeSinceStartup + 30; _storyScreen.IsOpen && Time.realtimeSinceStartup < t;)
                {
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.1f);
                }
            }
            // A view's start: the frame up and on the view's red button (or its Continue), its frame error and the hints.
            string startOn = "", startDiag = "";
            float startErr = float.MaxValue;
            string Where() => $"front {Id()}, capsule shown {screen.CapsuleShown} ({screen.CapsulePanel}), story {_storyScreen.IsOpen}, hub {screen.IsOpen}, on \"{Short(LabelOf(PadFocus.Current))}\"";
            // A row that finds the back room gone stops the rows (A pressed on whatever is in front would start a duel).
            bool Lost(string row)
            {
                if (screen.CapsuleShown && Id() == "capsule") return false;
                report($"{row}. the back room is still in front ({Where()})", false);
                return true;
            }
            IEnumerator Start(Func<RectTransform?> want)
            {
                yield return Frames(2);
                yield return k.Engage();
                yield return k.Until(() => PadFocus.Current != null && PadFocus.Current == want(), 40);
                yield return new WaitForSecondsRealtime(0.3f);
                startOn = LabelOf(PadFocus.Current);
                startErr = PadFocus.Current != null && PadFocus.Current == want() ? k.FrameError() : float.MaxValue;
                startDiag = Where();
            }
            // Row 41's tour over the capsule's overlay: every target reached by the d-pad.
            string tourLine = "";
            bool tourOk = false;
            IEnumerator Tour(string name)
            {
                var root = screen.DebugCapsuleRoot;
                if (root == null) { tourLine = name + ": no overlay"; tourOk = false; yield break; }
                yield return k.Tour(name, root, false, _ => null);
                tourLine = k.TourLine;
                tourOk = k.TourOk;
            }
            bool Ok(float err) => err <= 3f;
            IEnumerator Clean()
            {
                if (PadKeyboard.Current is PadKeyboard kb) kb.Cancel();
                if (Picker.AnyOpen) Picker.Close();
                yield return ReadStory();
                screen.HideCapsule();
                if (screen.IsOpen) screen.Close();
                k.State(new GamepadState());
                yield return Frames(3);
                PadFocus.DebugReset();
                yield return Frames(2);
            }

            var style0 = PadSettings.Style;
            PadSettings.Style = PadStyle.Highlight;
            yield return PadEnsureCampaign();
            var p = _campaign.Profile!;
            _campaign.Save();
            var backup = Path.Combine(k.Folder, "pad-capsule-save-before.txt");
            File.Copy(_campaign.SavePath, backup, true);
            var real = _campaign.Capsules;
            bool holdCapsule = CampaignScreen.HoldCapsuleInvite;
            CampaignScreen.HoldCapsuleInvite = true;
            try
            {
                yield return Clean();
                // ---- G0. The fixture vault swapped in (box c2002), the mode open on this save ----------------------------------------------
                var catalog = _campaign.Shop;
                if (catalog == null) { report("G0. the pack catalog is loaded (the fixture opens real packs)", false); yield break; }
                var capsulesText = File.ReadAllText(Path.Combine(_campaign.DataFolder, Capsules.FileName));
                const string box = "c2002";
                var mix = CapsuleVault.Boxes(capsulesText).First(b => b.id == box).mix;
                var vaultText = CapsuleFixtureVault(_cardPack!, catalog, box, mix, 48, 1);
                var shipped = string.Join("\n", capsulesText.Split('\n').Select(l => l.StartsWith("box: " + box + " ", StringComparison.Ordinal) ? l.Replace("| ships no", "| ships yes") : l));
                var fixture = Capsules.Parse(shipped, _roster, id => id == box ? vaultText : null, c => _cardPack!.Get(c) != null);
                _campaign.DebugSwapCapsules(fixture);
                p.LibraryOpen = true;
                p.Seen.Add(Capsules.UnlockScene);
                DebugSetDp(p, 40_000);
                _campaign.Save();
                report($"G0. the fixture vault swapped in: box {box} playable {fixture.Box(box)?.Vault.Playable}, the back room open ({_campaign.CapsuleOpen})", fixture.Box(box)?.Vault.Playable == true && _campaign.CapsuleOpen);

                // ---- G1. The boxes: "capsule" (Frame), the frame on "See the shelf", the tour, the hints; A opens the shelf --------------
                {
                    screen.DebugCapsuleView("boxes");
                    yield return Start(() => Btn("box:" + box));
                    string id = Id(), legend = Legend(), on = startOn;
                    var kind = Kind();
                    float err = startErr;
                    yield return Tour("boxes");
                    yield return FrameOn(Btn("box:" + box));
                    yield return Press(GamepadButton.South);
                    yield return Frames(2);
                    report($"G1. the boxes: \"{id}\" ({kind}), the frame on \"{on}\" ({err:0.0} px off); hints \"{Short(legend)}\"; {tourLine}; A opened the shelf ({screen.CapsulePanel})",
                        id == "capsule" && kind == PadKind.Frame && on == "See the shelf" && Ok(err) && legend.Contains("choose") && legend.Contains("back") && !legend.Contains("open all") && tourOk && screen.CapsulePanel == "shelf");
                }

                // ---- G2. The shelf: the frame on the first label, the tour; A on the tape box opens its Picker, B closes it with the frame
                //      back on the box; B on the shelf goes back to the boxes, never reaching DuelController -------------------------------
                {
                    yield return Start(() => Btn("label:0"));
                    string on = startOn;
                    float err = startErr;
                    yield return Tour("shelf");
                    yield return FrameOn(Btn("pick:tape"));
                    bool onTape = PadFocus.Current != null && PadFocus.Current == Btn("pick:tape");
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => Picker.AnyOpen, 20);
                    bool picker = Picker.AnyOpen;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !Picker.AnyOpen, 20);
                    yield return Frames(3);
                    bool closed = !Picker.AnyOpen && screen.CapsulePanel == "shelf";
                    bool backOnTape = PadFocus.Current != null && PadFocus.Current == Btn("pick:tape");
                    yield return Press(GamepadButton.East);
                    yield return Frames(2);
                    string afterB = screen.CapsulePanel;
                    bool reached = Acts() != acts0;
                    yield return Frames(3);
                    bool onBox = PadFocus.Current != null && PadFocus.Current == Btn("box:" + box);
                    report($"G2. the shelf: the frame on \"{Short(on)}\" ({err:0.0} px off); {tourLine}; A on the tape box (framed {onTape}) opened its Picker ({picker}); B closed it ({closed}), the frame back on the box ({backOnTape}); "
                           + $"B again: {afterB} ({Where()}), the frame on its box ({onBox}); DuelController reached {(reached ? "yes" : "no")}",
                        on.StartsWith("Take this one") && Ok(err) && tourOk && onTape && picker && closed && backOnTape && afterB == "boxes" && screen.CapsuleShown && onBox && !reached);
                }

                if (Lost("G3")) yield break;

                // ---- G3. The pay confirm: the frame on Pay; B cancels with the frame back on its label; A on Pay opens the capsule --------
                {
                    screen.DebugCapsuleView("shelf:" + box);
                    yield return Start(() => Btn("label:0"));
                    string labelDiag = startDiag;
                    if (Lost("G3")) yield break;
                    yield return Press(GamepadButton.South);
                    yield return Start(() => Btn("pay"));
                    string panel = screen.CapsulePanel, on = startOn;
                    float err = startErr;
                    yield return Tour("confirm");
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    bool back = screen.CapsulePanel == "shelf" && PadFocus.Current != null && PadFocus.Current == Btn("label:0");
                    int dp0 = p.Dp;
                    yield return Press(GamepadButton.South);
                    yield return Start(() => Btn("pay"));
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    report($"G3. the confirm ({panel}; on the label: {labelDiag}): the frame on \"{Short(on)}\" ({err:0.0} px off); {tourLine}; B back to the shelf, the frame on the label ({back}); A on Pay opened it ({screen.CapsulePanel}, DP {dp0} -> {p.Dp}: the seat and the deposit)",
                        panel == "confirm" && on.StartsWith("Pay ") && Ok(err) && tourOk && back && p.Capsule.Active != null && screen.CapsulePanel == "packs" && p.Dp == dp0 - CapsulePlay.Entry(fixture, p.Capsule.Active.Level) - CapsulePlay.Deposit(fixture, p.Capsule.Active.Level));
                }

                if (Lost("G4")) yield break;

                // ---- G4. The pack replay: A opens a pack, Y opens every pack left; the hints name both; the last pack's tour ------------
                {
                    yield return Start(() => Btn("openone"));
                    string on = startOn, legend = Legend();
                    float err = startErr;
                    yield return Press(GamepadButton.South);
                    yield return Frames(2);
                    int opened1 = p.Capsule.Active?.Opened ?? -1;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.North);
                    yield return Frames(3);
                    int openedAll = p.Capsule.Active?.Opened ?? -1;
                    yield return Start(() => Btn("tobuild"));
                    string last = startOn;
                    float errLast = startErr;
                    yield return Tour("last pack");
                    yield return FrameOn(Btn("tobuild"));
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    report($"G4. the packs: the frame on \"{on}\" ({err:0.0} px off), hints \"{Short(legend)}\"; A opened one ({opened1}); Y opened all ({openedAll}, DuelController reached {Acts() - acts0} times); the frame on \"{last}\" ({errLast:0.0}); {tourLine}; A: {screen.CapsulePanel}",
                        on == "Open the first pack" && Ok(err) && legend.Contains("open all") && opened1 == 1 && openedAll == p.Capsule.Active?.Packs.Count && Acts() == acts0
                        && last == "To the build" && Ok(errLast) && tourOk && screen.CapsulePanel == "build");
                }

                if (Lost("G5")) yield break;

                // ---- G5. The build: the frame on Auto-build; the tour; A builds and shows the seat card -----------------------------------
                {
                    yield return Start(() => Btn("autobuild"));
                    string on = startOn;
                    float err = startErr;
                    yield return Tour("build");
                    yield return FrameOn(Btn("autobuild"));
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    report($"G5. the build: the frame on \"{on}\" ({err:0.0} px off); {tourLine}; A: {screen.CapsulePanel} (a deck saved: {p.Capsule.Active?.Deck != null})",
                        on == "Auto-build my deck" && Ok(err) && tourOk && screen.CapsulePanel == "seat" && p.Capsule.Active?.Deck != null);
                }

                if (Lost("G6")) yield break;

                // ---- G6. The seat card: the frame on Duel!; the tour; A on Leave arms it and the frame stays there (a second A leaves, never
                //      the Duel!); B disarms with the frame still on Leave ---------------------------------------------------------------------
                {
                    yield return Start(() => Btn("duel"));
                    string on = startOn;
                    float err = startErr;
                    yield return Tour("seat card");
                    yield return FrameOn(Btn("leave"));
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    bool armed = screen.DebugCapsuleArmed;
                    bool stays = PadFocus.Current != null && PadFocus.Current == Btn("leave") && LabelOf(PadFocus.Current).StartsWith("Sure?");
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    bool disarmed = !screen.DebugCapsuleArmed && screen.CapsulePanel == "seat" && p.Capsule.Active != null;
                    bool stillOnLeave = PadFocus.Current != null && PadFocus.Current == Btn("leave");
                    report($"G6. the seat card: the frame on \"{on}\" ({err:0.0} px off); {tourLine}; A on Leave armed it ({armed}), the frame stayed on it ({stays}); B disarmed it ({disarmed}), the frame still on Leave ({stillOnLeave})",
                        on == "Duel!" && Ok(err) && tourOk && armed && stays && disarmed && stillOnLeave);
                }

                // ---- G7. A round's result (recorded through the engine): the frame on Continue; B and Y leave it up; A goes on -------------
                {
                    CapsulePlay.BeginDuel(p.Capsule, fixture);
                    var r = _campaign.RecordCapsule(0, Ygo.Engine.Campaign.DuelEnd.Natural);
                    _campaign.Save();
                    screen.OpenCapsuleResult(r!, "a test seat", () => screen.OpenCapsule());
                    yield return Start(() => Btn("continue"));
                    string on = startOn, panel = screen.CapsulePanel;
                    float err = startErr;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Press(GamepadButton.North);
                    yield return Frames(2);
                    string afterB = screen.CapsulePanel;
                    yield return FrameOn(Btn("continue"));
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => screen.CapsuleShown && screen.CapsulePanel != "result", 30);
                    report($"G7. a result ({panel}): the frame on \"{on}\" ({err:0.0} px off); B and Y left it up ({afterB}, DuelController {Acts() - acts0} times); A went on ({screen.CapsulePanel})",
                        panel == "result" && on == "Continue" && Ok(err) && afterB == "result" && Acts() == acts0 && screen.CapsulePanel == "seat");
                }

                // ---- G8. The end card of a 5-0 (rounds through the engine): the frame on Continue, the tour; Right reaches "See the wall",
                //      A on it shows the wall --------------------------------------------------------------------------------------------
                {
                    CapsuleDuelResult? last = null;
                    for (int i = 0; i < 8 && p.Capsule.Active != null; i++)
                    {
                        CapsulePlay.BeginDuel(p.Capsule, fixture);
                        last = _campaign.RecordCapsule(0, Ygo.Engine.Campaign.DuelEnd.Natural);
                    }
                    _campaign.Save();
                    screen.OpenCapsuleResult(last!, "a test seat", () => screen.OpenCapsule());
                    yield return Start(() => Btn("continue"));
                    string on = startOn, panel = screen.CapsulePanel;
                    float err = startErr;
                    yield return Tour("end card");
                    yield return FrameOn(Btn("continue"));
                    yield return k.Move(GamepadButton.DpadRight);
                    string right = LabelOf(PadFocus.Current);
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => screen.CapsuleShown && screen.CapsulePanel == "wall", 30);
                    report($"G8. the end card ({panel}, pinned {last?.Pinned}): the frame on \"{on}\" ({err:0.0} px off); {tourLine}; Right: \"{right}\"; A: {screen.CapsulePanel}",
                        last != null && last.Over && last.Pinned && panel == "end" && on == "Continue" && Ok(err) && tourOk && right == "See the wall" && screen.CapsulePanel == "wall");
                }

                if (Lost("G9")) yield break;

                // ---- G9. The wall: the frame on the frame button, the tour; A on a pin shows its list (the frame on its Frame, the tour over the
                //      cards), B back with the frame on that pin; A arms the frame and B disarms it (the frame stays), A A buys it ----------
                {
                    string pinKey = $"pin:{box}:0", frameKey = "frame:" + box;
                    yield return Start(() => Btn(frameKey));
                    string on = startOn, legend = Legend();
                    float err = startErr;
                    yield return Tour("wall");
                    string wallTour = tourLine;
                    bool wallTourOk = tourOk;
                    yield return FrameOn(Btn(pinKey));
                    yield return Press(GamepadButton.South);
                    yield return Start(() => Btn(frameKey)); // (the list's own red button: frame this list)
                    string pinPanel = screen.CapsulePanel, pinOn = startOn;
                    float pinErr = startErr;
                    yield return Tour("pin list");
                    string pinTour = tourLine;
                    bool pinTourOk = tourOk;
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    bool backOnPin = screen.CapsulePanel == "wall" && PadFocus.Current != null && PadFocus.Current == Btn(pinKey);
                    int dp0 = p.Dp, acts0 = Acts();
                    yield return FrameOn(Btn(frameKey));
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    bool armed = screen.DebugCapsuleArmed && LabelOf(PadFocus.Current).StartsWith("Sure?") && p.Dp == dp0;
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    bool disarmed = !screen.DebugCapsuleArmed && screen.CapsulePanel == "wall" && PadFocus.Current != null && PadFocus.Current == Btn(frameKey) && p.Dp == dp0;
                    yield return Press(GamepadButton.North);
                    yield return Frames(2);
                    bool yTaken = Acts() == acts0 && screen.CapsulePanel == "wall";
                    yield return FrameOn(Btn(frameKey));
                    yield return Press(GamepadButton.South);
                    yield return Frames(2);
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    bool bought = p.Capsule.Frames.TryGetValue(box, out var fl) && fl == 0 && p.Dp == dp0 - fixture.Rules.Frame;
                    bool onPlaque = PadFocus.Current != null && PadFocus.Current == Btn("framed:" + box);
                    report($"G9. the wall: the frame on \"{Short(on)}\" ({err:0.0} px off), hints \"{Short(legend)}\"; {wallTour}; A on the pin: the list ({pinPanel}), the frame on \"{pinOn}\" ({pinErr:0.0}); {pinTour}; "
                           + $"B back, the frame on the pin ({backOnPin}); A armed the frame ({armed}), B disarmed it, the frame stayed ({disarmed}); Y taken ({yTaken}); A A bought it ({bought}, DP {dp0} -> {p.Dp}), the frame on the plaque ({onPlaque})",
                        on.StartsWith("Frame Tape 0") && Ok(err) && legend.Contains("choose") && legend.Contains("back") && wallTourOk && pinPanel == "pin" && pinOn.StartsWith("Frame this list") && Ok(pinErr) && pinTourOk
                        && backOnPin && armed && disarmed && yTaken && bought && onPlaque);
                }

                if (Lost("G10")) yield break;

                // ---- G10. B on the wall goes back where it opened from (the end card's: the shelf); the header's "The Log", A, B ------------
                {
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    string afterWall = screen.CapsulePanel;
                    var logButton = ButtonIn(screen.DebugCapsuleRoot, "The Log");
                    yield return FrameOn(logButton);
                    bool framed = logButton != null && PadFocus.Current == logButton;
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    string log = screen.CapsulePanel;
                    yield return Tour("log");
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    report($"G10. B on the wall: {afterWall}; the header's The Log (framed {framed}) A: {log}; {tourLine}; B: {screen.CapsulePanel}",
                        afterWall == "shelf" && framed && log == "log" && tourOk && screen.CapsulePanel == "boxes");
                }

                // ---- G13. (U3 review) The frame where it makes sense on the wall: back from a list opened by the plaque, on the plaque; a
                //      pinned card read with A (its details read only), B back on the card; a frame bought from a list, on "Back to the
                //      wall", and back there on the plaque; Escape on the wall goes back where it opened from (a Tape 1 pin added for it) --
                if (Lost("G13")) yield break;
                {
                    var pin0 = p.Capsule.Pins.First(x => x.Box == box && x.Level == 0);
                    p.Capsule.Pins.Add(new CapsulePin { Box = box, Level = 1, Counter = pin0.Counter, List = pin0.List.Clone() });
                    screen.DebugCapsuleView("boxes");
                    yield return Frames(2);
                    screen.DebugCapsulePress("wall");
                    yield return Start(() => Btn("frame:" + box));
                    string wallOn = startOn;
                    yield return FrameOn(Btn("framed:" + box));
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    string fromPlaque = screen.CapsulePanel;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool onPlaque = PadFocus.Current != null && PadFocus.Current == Btn("framed:" + box);
                    // A pinned card read.
                    yield return FrameOn(Btn($"pin:{box}:1"));
                    yield return Press(GamepadButton.South);
                    yield return Start(() => Btn("frame:" + box));
                    string listOn = startOn;
                    var card = screen.DebugCapsuleRoot?.GetComponentsInChildren<CardView>().Select(v => (RectTransform)v.transform).FirstOrDefault();
                    yield return FrameOn(card);
                    bool onCard = card != null && PadFocus.Current == card;
                    yield return Press(GamepadButton.South);
                    yield return Frames(4);
                    bool readerOpen = screen.DebugCapsuleReader != null;
                    string readerOn = LabelOf(PadFocus.Current);
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool readerShut = screen.DebugCapsuleReader == null && screen.CapsulePanel == "pin";
                    bool backOnCard = card != null && PadFocus.Current == card;
                    // A frame bought from the list.
                    int dp13 = p.Dp;
                    yield return FrameOn(Btn("frame:" + box));
                    yield return Press(GamepadButton.South);
                    yield return Frames(2);
                    yield return Press(GamepadButton.South);
                    yield return Frames(4);
                    bool bought = p.Capsule.Frames.GetValueOrDefault(box, -1) == 1 && p.Dp == dp13 - fixture.Rules.Frame;
                    bool onBack = PadFocus.Current != null && PadFocus.Current == Btn("wall:back");
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool onPlaque2 = screen.CapsulePanel == "wall" && PadFocus.Current != null && PadFocus.Current == Btn("framed:" + box);
                    // Escape on the wall (opened from the boxes).
                    InputSystem.QueueStateEvent(k.Keys, new KeyboardState(Key.Escape));
                    yield return Frames(1);
                    InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                    yield return Frames(3);
                    string afterEsc = screen.CapsulePanel;
                    report($"G13. the wall (frame on \"{Short(wallOn)}\"): A on the plaque shows its list ({fromPlaque}), B back on the plaque ({onPlaque}); on Tape 1's list (frame on \"{Short(listOn)}\") A on a card (framed {onCard}) "
                           + $"opens its details ({readerOpen}, the frame on \"{readerOn}\"), B shuts them ({readerShut}) with the frame back on the card ({backOnCard}); A A on Frame bought it ({bought}), the frame on Back to the wall ({onBack}), "
                           + $"B on the wall's plaque ({onPlaque2}); Escape on the wall: {afterEsc}",
                        fromPlaque == "pin" && onPlaque && listOn.StartsWith("Frame this list") && onCard && readerOpen && readerOn == "Close" && readerShut && backOnCard
                        && bought && onBack && onPlaque2 && afterEsc == "boxes");
                }

                // ---- G11. The Cursor style: the pad's B is DuelController.ControllerBack, one step a press through the same views ----------
                {
                    PadSettings.Style = PadStyle.Cursor;
                    var steps = new List<string>();
                    bool allOnce = true;
                    try
                    {
                        IEnumerator B(string what)
                        {
                            string was = screen.CapsulePanel;
                            int a0 = Acts();
                            yield return Press(GamepadButton.East);
                            yield return Frames(3);
                            allOnce &= Acts() - a0 == 1;
                            steps.Add($"{what}: {was}->{(screen.CapsuleShown ? screen.CapsulePanel : "hub")}");
                        }
                        screen.DebugCapsuleView("shelf:" + box);
                        yield return Frames(3);
                        bool owns = PadFocus.Owns;
                        screen.DebugCapsulePress("label:0");
                        yield return Frames(2);
                        yield return B("confirm");
                        yield return B("shelf");
                        screen.DebugCapsulePress("wall");
                        yield return Frames(2);
                        screen.DebugCapsulePress($"pin:{box}:0");
                        yield return Frames(2);
                        yield return B("pin");
                        yield return B("wall");
                        screen.DebugCapsulePress("log");
                        yield return Frames(2);
                        yield return B("log");
                        // A result waits for its Continue in this style too.
                        screen.OpenCapsuleResult(new CapsuleDuelResult { Recorded = true, Won = true, Round = 2, Wins = 1 }, "a test seat", () => screen.OpenCapsule());
                        yield return Frames(3);
                        yield return B("result");
                        screen.DebugCapsulePress("continue");
                        yield return Frames(3);
                        yield return B("boxes");
                        bool hub = !screen.CapsuleShown && screen.IsOpen;
                        string want = "confirm: confirm->shelf, shelf: shelf->boxes, pin: pin->wall, wall: wall->boxes, log: log->boxes, result: result->result, boxes: boxes->hub";
                        report($"G11. the Cursor style (the frame not the pad's: {!owns}): B a step a press, each through ControllerBack once ({allOnce}): {string.Join(", ", steps)}; the hub at the end ({hub})",
                            !owns && allOnce && string.Join(", ", steps) == want && hub);
                    }
                    finally
                    {
                        PadSettings.Style = PadStyle.Highlight;
                    }
                    yield return Clean();
                }

                // ---- G12. Shots at 1920x1080 and 1280x800, the frame on each view's start (a new sitting: shelf, packs, seat; the wall) ------
                {
                    var errs = new List<string>();
                    bool all = true;
                    try
                    {
                        foreach (var (w, h) in new[] { (1920, 1080), (1280, 800) })
                        {
                            Screen.SetResolution(w, h, FullScreenMode.Windowed);
                            yield return new WaitForSecondsRealtime(1.2f);
                            IEnumerator ShotOn(string name, Func<RectTransform?> want)
                            {
                                yield return Start(want);
                                bool ok = startErr <= 3f;
                                var cut = screen.DebugCapsuleRoot != null
                                    ? screen.DebugCapsuleRoot.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && t.text.Contains("…") && t.GetComponentInParent<CardView>() == null).Select(t => t.text).ToList()
                                    : new List<string>();
                                ok &= cut.Count == 0;
                                all &= ok;
                                errs.Add($"{name} {w}x{h}: {(ok ? "" : "OFF ")}{(startErr == float.MaxValue ? "no frame" : startErr.ToString("0.0"))} px on \"{Short(startOn)}\"{(cut.Count > 0 ? " CUT " + Short(cut[0]) : "")}");
                                yield return k.Shot(name);
                            }
                            screen.DebugCapsuleView("shelf:" + box);
                            yield return ShotOn("shelf", () => Btn("label:0"));
                            screen.DebugCapsulePress("label:0");
                            yield return Frames(2);
                            screen.DebugCapsulePress("pay");
                            yield return Frames(2);
                            screen.DebugCapsulePress("openone");
                            yield return Frames(2);
                            yield return ShotOn("packs", () => Btn("openone"));
                            screen.DebugCapsulePress("openall");
                            yield return Frames(2);
                            screen.DebugCapsulePress("tobuild");
                            yield return Frames(2);
                            screen.DebugCapsulePress("autobuild");
                            yield return Frames(2);
                            yield return ShotOn("seat", () => Btn("duel"));
                            screen.DebugCapsulePress("leave");
                            screen.DebugCapsulePress("leave");
                            yield return Frames(2);
                            screen.DebugCapsuleView("wall");
                            yield return ShotOn("wall", () => Btn("frame:" + box) ?? Btn($"pin:{box}:0")); // (framed by G9: its first pin)
                            screen.DebugCapsulePress($"pin:{box}:0");
                            yield return ShotOn("pin", () => Btn("wall:back"));
                            yield return Clean();
                        }
                    }
                    finally
                    {
                        k.RestoreWindow();
                    }
                    yield return new WaitForSecondsRealtime(1.2f);
                    report($"G12. shots with the frame on its item and no label cut: {string.Join("; ", errs)}", all && errs.Count == 10);
                }
            }
            finally
            {
                if (Picker.AnyOpen) Picker.Close();
                screen.HideCapsule();
                PadSettings.Style = style0;
                CampaignScreen.HoldCapsuleInvite = holdCapsule;
                _campaign.DebugSwapCapsules(real);
                if (File.Exists(backup) && !_campaign.DebugLoadSave(backup)) Debug.Log("pad check: the capsule rows could not put the scratch save back");
            }
        }
    }
}
#endif

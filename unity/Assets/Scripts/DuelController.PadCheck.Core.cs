#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>-padcheck X1: a source that is a MonoBehaviour (destroyed without RemoveSource, the resolver drops it).</summary>
    internal sealed class PadCheckSourceBehaviour : MonoBehaviour, IPadSource
    {
        public RectTransform? Root;
        public string Id = "";
        public PadScreen? PadScreenNow() => Root != null && PadFocus.InFront(Root) ? new PadScreen(Id, PadKind.Frame, Root) : (PadScreen?)null;
    }

    /// <summary>
    /// `-padcheck`'s Core rows X1 to X9 (JAK-77, C4c Part 0; docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.10.3, E.10.7): the
    /// screens that name themselves (IPadSource), the editor no longer walling what covers it, a list screen's own panel, ArrowNav
    /// standing down on a Frame screen, the frame's stops (IPadStop), an Own screen's left stick, the List screen's text field,
    /// the lifted tour and the source loop's allocation. In the Highlight style with the check's test gamepad. `-padrows core`
    /// runs only these (and row 99); `-padmutant x:&lt;name&gt;` switches one Core behaviour off (PadFocus.DebugPadMutant).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>A test screen that names itself (X1, X9): its root while open and in front, else null.</summary>
        private sealed class PadTestSource : IPadSource
        {
            public RectTransform? Root;
            public string Id = "";
            public PadScreen? PadScreenNow() =>
                Root != null && Root.gameObject.activeInHierarchy && PadFocus.InFront(Root) ? new PadScreen(Id, PadKind.Frame, Root) : (PadScreen?)null;
        }

        /// <summary>A test source that throws (X1): one broken screen must not turn every screen into the pointer.</summary>
        private sealed class PadTestThrowing : IPadSource
        {
            public int Calls;
            public PadScreen? PadScreenNow() { Calls++; throw new InvalidOperationException("X1's throwing test source"); }
        }

        /// <summary>A test Own screen's model (X6): counts the moves it is given, fresh and repeated.</summary>
        private sealed class PadTestOwn : IPadScreen
        {
            public PadTestOwn(RectTransform owner) { Owner = owner; }
            public RectTransform Owner { get; }
            public int Fresh, Repeats;
            public Vector2Int Last;
            public bool PadMove(Vector2Int dir, bool repeat)
            {
                if (repeat) Repeats++; else Fresh++;
                Last = dir;
                return true;
            }
            public bool PadButton(PadAction action) => false;
            public string? PadLegend => null;
        }

        /// <summary>The Core mutants (`-padmutant`), and the row each must fail.</summary>
        private static readonly (string name, string row)[] PadCoreMutantNames =
        {
            ("x:nosources", "X1"), ("x:editorwall", "X2"), ("x:nopanel", "X3"), ("x:noframes", "X3"), ("x:arrowpad", "X4"),
            ("x:nostop", "X5"), ("x:ownstick", "X6"), ("nokeyboard", "X7"), ("x:alloc", "X9"), ("x:quietfrom", "X10"),
        };

        private IEnumerator PadRowsCore(PadEditorKit k)
        {
            var report = k.Report;
            var mutant = PadMutantArg;
            PadFocus.DebugPadMutant = mutant.StartsWith("x:", StringComparison.Ordinal) ? mutant : "";
            bool keyboardWas = PadKeyboard.DebugDisabled;
            PadKeyboard.DebugDisabled = mutant == "nokeyboard";
            if (PadCoreMutantNames.Any(m => m.name == mutant))
                Debug.Log($"pad check: MUTANT \"{mutant}\" (one Core behaviour off for this run: row {PadCoreMutantNames.First(m => m.name == mutant).row} must fail)");
            IEnumerator Frames(int n) => k.Frames(n);
            IEnumerator Press(GamepadButton b)
            {
                k.State(new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(2);
            }
            IEnumerator KeyPress(params Key[] held)
            {
                InputSystem.QueueStateEvent(k.Keys, new KeyboardState(held));
                yield return k.Frames(1);
                InputSystem.QueueStateEvent(k.Keys, new KeyboardState());
                yield return k.Frames(1);
            }
            string Id() => PadFocus.DebugScreenId;
            PadKind Kind() => PadFocus.DebugScreenKind;
            string Name(RectTransform? rt) => rt != null ? rt.name : "(none)";
            RectTransform Overlay(string name)
            {
                var root = Ui.Overlay(transform, name, 50);
                Ui.Image(root, Ui.Hex("#0B0E15"));
                return root;
            }
            RectTransform Btn(RectTransform parent, float x, float y, string label)
            {
                var b = Ui.BoxButton(parent, x, y, 300, 80, label, () => { }, TextRole.Label);
                b.name = label;
                return (RectTransform)b.transform;
            }
            // Everything a row may have left open, closed; the test panel gone; a fresh focus.
            IEnumerator Clean()
            {
                if (PadKeyboard.Current is PadKeyboard kb) kb.Cancel();
                if (Picker.AnyOpen) Picker.Close();
                if (_shop.DebugOverEditor) _shop.DebugFinishOver();
                if (_shop.IsOpen) _shop.Close();
                if (_gradingDesk.IsOpen) _gradingDesk.Close();
                if (_trader.IsOpen) _trader.Close();
                if (_van.IsOpen) _van.Close();
                if (_import.IsOpen) _import.Close();
                if (_editor.IsOpen) _editor.Close();
                if (_scenes.IsOpen) _scenes.Close();
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                if (_settings.IsOpen) _settings.Close();
                if (_menu.IsOpen) _menu.Close();
                _padTestRoot = null;
                _padTestKind = PadKind.Frame;
                k.State(new GamepadState());
                yield return Frames(3);
                PadFocus.DebugReset();
                yield return Frames(2);
            }
            void Drop(RectTransform root)
            {
                PadFocus.Clear(root);
                if (root != null && root.parent != null) Destroy(root.parent.gameObject);
            }

            PadSettings.Style = PadStyle.Highlight;
            yield return PadEnsureCampaign();
            var profile = _campaign.Profile!;
            var sources = new List<IPadSource>();
            // Warnings the resolver logs (X1: a throwing source is said once).
            int sourceWarnings = 0;
            void Watch(string message, string stack, LogType type) { if (type == LogType.Warning && message.Contains("PadScreenNow failed")) sourceWarnings++; }
            Application.logMessageReceived += Watch;
            // The real way B could fall through: DuelController.ControllerBack (counted by _padActs).
            int Acts() => _padActs;
            try
            {
                yield return Clean();

                // (X8 first: the shop's line depends on the campaign's state, which the other rows change.)
                // ---- X8. Row 41's tour through the lifted Tour: the same line ---------------------------------------------------------
                {
                    string? None(RectTransform _) => null;
                    _menu.Open();
                    yield return Frames(3);
                    yield return k.Tour("menu", _menu.Root, false, None);
                    string menuLine = k.TourLine;
                    bool menuOk = k.TourOk;
                    _menu.Close();
                    yield return Frames(3);
                    PadFocus.DebugReset();
                    _shop.Open();
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return k.Tour("shop (List)", _shop.DebugRoot, true, None);
                    string shopLine = k.TourLine;
                    bool shopOk = k.TourOk;
                    _shop.Close();
                    yield return Frames(3);
                    // The lines row 41 gave before the lift (HEAD 3b92d86's stage-A run, build/qa-marker-final/checks/pad/log.txt).
                    const string MenuHead = "menu: 11 targets, 11 reached, 0 inside a reached item, 0 the list's own (its highlight lit 0 of 0), 0 named ()";
                    const string ShopHead = "shop (List): 13 targets, 11 reached, 0 inside a reached item, 2 the list's own (its highlight lit 2 of 2), 0 named ()";
                    var row41 = _padRow41Lines?.FirstOrDefault(l => l.StartsWith("menu: "));
                    var row41Shop = _padRow41Lines?.FirstOrDefault(l => l.StartsWith("shop (List): "));
                    // The shop's rows change with the campaign's day and hour (its line at HEAD was ShopHead in that run): its line must
                    // have HEAD's shape, every target reached or its list's own and lit, and equal row 41's when row 41 ran.
                    var m = System.Text.RegularExpressions.Regex.Match(shopLine, @"^shop \(List\): (\d+) targets, (\d+) reached, 0 inside a reached item, (\d+) the list's own \(its highlight lit (\d+) of (\d+)\), 0 named \(\)$");
                    bool shopShape = m.Success && int.Parse(m.Groups[1].Value) == int.Parse(m.Groups[2].Value) + int.Parse(m.Groups[3].Value)
                                     && m.Groups[3].Value == m.Groups[4].Value && m.Groups[4].Value == m.Groups[5].Value;
                    bool same = menuLine == MenuHead && shopShape && (row41 == null || (row41 == MenuHead && row41Shop == shopLine));
                    report($"X8. the lifted tour: {menuLine} | {shopLine} (the menu's is HEAD's: {menuLine == MenuHead}; the shop's has HEAD's shape, \"{ShopHead}\" then: {shopShape}); row 41 in this run {(row41 == null ? "not run" : row41 == MenuHead && row41Shop == shopLine ? "the same" : "DIFFERS: " + row41 + " | " + row41Shop)}",
                        menuOk && shopOk && same);
                    yield return Clean();
                }

                // ---- F5 (JAK-116). The Switch style button is a hold: a click changes nothing; held 0.6 s it switches, and the style's
                //      message shows the new style's name (18 or more at 1080), then goes; Settings' toggle says it too -------------------
                {
                    PadSettings.Style = PadStyle.Cursor;
                    _menu.Open();
                    yield return Frames(4);
                    _controller.DebugMoveTo(new Vector2(Screen.width / 2f, Screen.height / 2f));
                    yield return Frames(3);
                    // A click (3 frames down), then a wait longer than the hold.
                    var s0 = PadSettings.Style;
                    k.State(new GamepadState().WithButton(GamepadButton.LeftStick));
                    yield return Frames(3);
                    k.State(new GamepadState());
                    yield return new WaitForSecondsRealtime(1.0f);
                    var afterClick = PadSettings.Style;
                    string clickMessage = ControllerSupport.DebugStyleMessage;
                    // Held until the style changes (at most 2.5 s), the time measured.
                    float pressAt = Time.realtimeSinceStartup;
                    k.State(new GamepadState().WithButton(GamepadButton.LeftStick));
                    float capAt = pressAt + 2.5f;
                    while (PadSettings.Style == afterClick && Time.realtimeSinceStartup < capAt) yield return null;
                    float heldFor = Time.realtimeSinceStartup - pressAt;
                    var afterHold = PadSettings.Style;
                    // Still held a while longer: one switch a hold, never two.
                    yield return new WaitForSecondsRealtime(0.8f);
                    var stillHeld = PadSettings.Style;
                    k.State(new GamepadState());
                    yield return Frames(2);
                    string message = ControllerSupport.DebugStyleMessage;
                    int size = ControllerSupport.DebugStyleMessageSize;
                    yield return k.Shot("fb-style-message");
                    // The message goes (about 2 s after it showed), waited for with a cap.
                    float goneCap = Time.realtimeSinceStartup + 4f;
                    while (ControllerSupport.DebugStyleMessage.Length > 0 && Time.realtimeSinceStartup < goneCap) yield return null;
                    float shownFor = Time.realtimeSinceStartup - (pressAt + heldFor);
                    bool gone = ControllerSupport.DebugStyleMessage.Length == 0;
                    // Settings' own toggle: the message says the style it switched to.
                    PadSettings.ToggleStyleAndSay();
                    yield return Frames(2);
                    var toggled = PadSettings.Style;
                    string toggleMessage = ControllerSupport.DebugStyleMessage;
                    string want = afterHold == PadStyle.Highlight ? "Controller style: Highlight" : "Controller style: Cursor";
                    report($"F5. the Switch style button: a click left the style {afterClick} (was {s0}; message \"{clickMessage}\"); held, it switched to {afterHold} after {heldFor:0.00} s (still {stillHeld} 0.8 s later); "
                           + $"the message \"{message}\" ({size} px at 1080) went after {shownFor:0.0} s ({gone}); Settings' toggle to {toggled} said \"{toggleMessage}\"",
                        s0 == PadStyle.Cursor && afterClick == PadStyle.Cursor && clickMessage.Length == 0 && afterHold == PadStyle.Highlight && heldFor >= 0.55f && heldFor < 1.2f
                        && stillHeld == PadStyle.Highlight && message == want && size >= 18 && gone && shownFor > 1.5f && shownFor < 3.2f
                        && toggled == PadStyle.Cursor && toggleMessage == "Controller style: Cursor");
                    PadSettings.Style = PadStyle.Highlight;
                    yield return Clean();
                }

                // ---- X1. A screen that names itself (IPadSource): its id and kind, asked before the editor; a throwing source said once
                //      and skipped; a destroyed MonoBehaviour source dropped; removed, the resolver goes on ----------------------------
                {
                    _editor.Open(_allDecks.FirstOrDefault() ?? "");
                    yield return new WaitForSecondsRealtime(0.6f);
                    var root = Overlay("PadSourceTest");
                    Btn(root, 760, 380, "x1a");
                    Btn(root, 760, 520, "x1b");
                    var thrower = new PadTestThrowing();
                    var behaviour = root.gameObject.AddComponent<PadCheckSourceBehaviour>();
                    behaviour.Root = root;
                    behaviour.Id = "x1.behaviour";
                    var source = new PadTestSource { Root = root, Id = "x1.source" };
                    sources.Add(thrower);
                    sources.Add(behaviour);
                    sources.Add(source);
                    int warned0 = sourceWarnings;
                    PadFocus.AddSource(thrower);
                    PadFocus.AddSource(behaviour);
                    PadFocus.AddSource(source);
                    yield return Frames(6);
                    string idBehaviour = Id();
                    Destroy(behaviour);
                    yield return Frames(3);
                    bool dropped = !PadFocus.Sources.Contains(behaviour);
                    yield return k.Engage();
                    yield return Frames(2);
                    string id1 = Id(), key1 = PadFocus.DebugCurrentKey;
                    var kind1 = Kind();
                    int warned = sourceWarnings - warned0, threw = thrower.Calls;
                    PadFocus.RemoveSource(thrower);
                    PadFocus.RemoveSource(source);
                    yield return Frames(3);
                    string id2 = Id();
                    var kind2 = Kind();
                    Drop(root);
                    yield return Frames(4);
                    string id3 = Id();
                    var kind3 = Kind();
                    report($"X1. sources over the deck editor (one throwing, asked {threw} times, said {warned} time(s)): a MonoBehaviour source names \"{idBehaviour}\"; destroyed, it is dropped ({dropped}) and the next names \"{id1}\" ({kind1}, the frame on \"{key1}\"); removed, the resolver goes on: \"{id2}\" ({kind2}: the editor covered, its pointer); the test panel gone, \"{id3}\" ({kind3})",
                        idBehaviour == "x1.behaviour" && dropped && threw > 3 && warned == 1 && id1 == "x1.source" && kind1 == PadKind.Frame && key1.StartsWith("x1a")
                        && id2 == "editor" && kind2 == PadKind.Pointer && id3 == "editor" && kind3 == PadKind.FrameMarker);
                    yield return Clean();
                }

                // ---- X2. The shop's buy question and its opening over the deck editor resolve list:Shop (not the editor's pointer); A buys ----
                {
                    DebugAddDp(profile, 5000);
                    OpenCampaignEditor(profile.Deck);
                    yield return new WaitForSecondsRealtime(0.6f);
                    var set = _campaign.Shelves()?.OnSale.FirstOrDefault();
                    bool done = false;
                    if (set != null) _shop.BuyAndOpenOver(set, () => done = true);
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(2);
                    string idAsk = Id();
                    var kindAsk = Kind();
                    bool asking = KeyConfirm.AnyOpen;
                    int dp0 = profile.Dp;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => _shop.DebugOpeningShown, 60);
                    yield return Frames(6);
                    bool opened = _shop.DebugOpeningShown && _shop.DebugOverEditor;
                    int dp1 = profile.Dp;
                    string idOpen = Id();
                    var kindOpen = Kind();
                    if (_shop.DebugOverEditor) _shop.DebugFinishOver();
                    yield return Frames(4);
                    string idBack = Id();
                    report($"X2. the shop over the deck editor ({(set != null ? set.Info.Name : "no set on sale")}): its question (up {asking}) is \"{idAsk}\" ({kindAsk}); A bought ({dp0} -> {dp1} DP, the opening shown {opened}); the opening is \"{idOpen}\" ({kindOpen}); Done, back to \"{idBack}\" (done {done})",
                        set != null && asking && idAsk == "list:Shop" && kindAsk == PadKind.List && dp1 < dp0 && opened && idOpen == "list:Shop" && kindOpen == PadKind.List
                        && idBack == "editor" && done);
                    yield return Clean();
                }

                // ---- X3. The Grading Desk's Sell spares: its own panel is list:GradingDesk:panel (Frame, on Sell), B closes it (never
                //      ControllerBack); a staged gap of 2 frames in the list's reads keeps List; the panel comes after 3 quiet frames ---------
                {
                    var c = profile.Collection;
                    var texts = _campaign.Texts;
                    var spareCard = _cardPack!.All.Where(info => info.Alias == 0 && (info.Type & CardType.Monster) != 0 && (info.Type & 0x10) != 0 && !info.IsExtraDeckMonster
                                                              && c.Owned(info.Code) == 0 && !texts.Timeline(info.Code).Any(r => r.Collectible)).Select(info => info.Code).First();
                    for (int i = 0; i < 6; i++)
                        c.Insert(new CardCopy
                        {
                            Code = spareCard, Rarity = Rarity.Common, Grade = 8, Slab = 0, Floor = 0, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++,
                            Source = CopySource.Pack, Paid = 10, Set = "TST-X3", Printed = "2002-03",
                        });
                    _campaign.Save();
                    _gradingDesk.DebugShow(1); // the Sell tab
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return k.Engage();
                    yield return Frames(3);
                    string idList = Id();
                    var kindList = Kind();
                    // A staged gap: no screen reads its keys for 2 frames (ArrowNav.DebugSkipReads), the desk still in front, no panel.
                    var gap = new List<string>();
                    ArrowNav.DebugSkipReads(2);
                    for (int i = 0; i < 6; i++) { yield return null; gap.Add($"{Id()}/{Kind()}"); }
                    bool gapHeld = gap.All(x => x == "list:GradingDesk/List");
                    // Sell spares opened: the list stops reading; 3 quiet frames still List, then the panel.
                    PadFocus.DebugReset();
                    var opening = new List<string>();
                    _gradingDesk.DebugOpenSpares();
                    for (int i = 0; i < 8; i++) { yield return null; opening.Add(Id()); }
                    int quietList = opening.TakeWhile(x => x == "list:GradingDesk").Count();
                    bool thenPanel = opening.Skip(quietList).All(x => x == "list:GradingDesk:panel") && opening.Last() == "list:GradingDesk:panel";
                    yield return k.Engage();
                    yield return Frames(3);
                    string question = _gradingDesk.DebugSparesQuestion;
                    string idPanel = Id(), onPanel = Name(PadFocus.Current), legend = ControllerSupport.DebugLegend;
                    var kindPanel = Kind();
                    var frameRect = PadFocus.DebugFrameRect;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(6);
                    string after = _gradingDesk.DebugSparesQuestion, idAfter = Id();
                    var kindAfter = Kind();
                    bool zoneGone = !DebugPadPanelHeld;
                    report($"X3. the Grading Desk \"{idList}\" ({kindList}); a staged 2-frame gap in its reads: {string.Join(", ", gap.Distinct())}; Sell spares opened: {quietList} quiet frame(s) still the list, then \"{opening.Last()}\" ({thenPanel}); its question \"{question}\" is \"{idPanel}\" ({kindPanel}), the frame on \"{onPanel}\" (drawn {frameRect != null}), hints \"{(legend.Length > 40 ? legend.Substring(0, 40) : legend)}\"; B closed it (\"{after}\", ControllerBack {Acts() - acts0} times), \"{idAfter}\" ({kindAfter}) again, its zone dropped ({zoneGone})",
                        idList == "list:GradingDesk" && kindList == PadKind.List && gapHeld && quietList >= 3 && thenPanel && question.Length > 0 && idPanel == "list:GradingDesk:panel"
                        && kindPanel == PadKind.Frame && onPanel == "SparesSell" && frameRect != null && legend.Contains("close") && after.Length == 0 && Acts() == acts0
                        && idAfter == "list:GradingDesk" && kindAfter == PadKind.List && zoneGone);
                    yield return Clean();
                }

                // ---- X4. A Frame screen holding an ArrowNav reader: one d-pad press moves the frame, the reader sees no move ------------
                {
                    var root = Overlay("PadArrowTest");
                    var probe = Ui.Box(root, 1200, 200, 500, 600);
                    Ui.Image(probe, Ui.Hex("#1A2030"));
                    var top = Btn(root, 400, 300, "x4a");
                    var below = Btn(root, 400, 460, "x4b");
                    var reader = root.gameObject.AddComponent<PadTestListReader>();
                    reader.Root = root;
                    reader.Probe = probe;
                    _padTestRoot = root;
                    _padTestKind = PadKind.Frame;
                    yield return Frames(3);
                    yield return k.Engage();
                    PadFocus.FocusOn(top);
                    yield return k.Until(() => PadFocus.Current == top, 15);
                    yield return Frames(2);
                    int m0 = reader.Moves;
                    var from = Name(PadFocus.Current);
                    yield return k.Move(GamepadButton.DpadDown);
                    var to = Name(PadFocus.Current);
                    int seen = reader.Moves - m0;
                    report($"X4. a Frame screen (\"{Id()}\", {Kind()}) with an ArrowNav reader: the d-pad's Down moved the frame \"{from}\" -> \"{to}\"; the reader saw {seen} move(s)",
                        Id() == "test" && Kind() == PadKind.Frame && from == "x4a" && to == "x4b" && seen == 0 && below != null);
                    _padTestRoot = null;
                    Drop(root);
                    yield return Clean();
                }

                // ---- X5. A PadHoverStop box is an item, the parked pointer shows its tooltip; without the stop it is no item -----------
                {
                    var root = Overlay("PadStopTest");
                    var button = Btn(root, 300, 400, "x5btn");
                    var box = Ui.Box(root, 900, 410, 260, 60);
                    box.name = "x5stop";
                    Ui.Image(box, Ui.Hex("#3A4050"));
                    Ui.Text(box, "a tip here", TextRole.Small, Color.white);
                    var tip = box.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "X5 tip";
                    tip.Body = "A tooltip on a box nothing clicks.";
                    var stop = box.gameObject.AddComponent<PadHoverStop>();
                    // A stop inside a scroll view (a ScrollRect is a drag handler over it): still its own item.
                    var view = Ui.Box(root, 300, 620, 500, 240);
                    Ui.Image(view, Ui.Hex("#141822"));
                    view.gameObject.AddComponent<RectMask2D>();
                    var content = Ui.Rect("Content", view);
                    content.anchorMin = new Vector2(0, 1);
                    content.anchorMax = new Vector2(1, 1);
                    content.pivot = new Vector2(0.5f, 1);
                    content.sizeDelta = new Vector2(0, 600);
                    var scroll = view.gameObject.AddComponent<ScrollRect>();
                    scroll.viewport = view;
                    scroll.content = content;
                    scroll.horizontal = false;
                    var inner = Ui.Box(content, 40, 40, 300, 60);
                    inner.name = "x5inner";
                    Ui.Image(inner, Ui.Hex("#3A4050"));
                    inner.gameObject.AddComponent<TipOnHover>().Title = "X5 inner tip";
                    inner.gameObject.AddComponent<PadHoverStop>();
                    _padTestRoot = root;
                    _padTestKind = PadKind.Frame;
                    yield return Frames(3);
                    yield return k.Engage();
                    bool item = PadFocus.DebugItems().Any(i => i.rt == box);
                    bool innerItem = PadFocus.DebugItems().Any(i => i.rt == inner);
                    PadFocus.FocusOn(box);
                    yield return k.Until(() => PadFocus.Current == box, 15);
                    yield return k.Until(() => TermTooltip.Shown == "X5 tip", 30);
                    string? shown = TermTooltip.Shown;
                    bool framed = PadFocus.Current == box && PadFocus.DebugFrameRect != null;
                    PadFocus.FocusOn(button);
                    yield return k.Until(() => PadFocus.Current == button, 15);
                    yield return Frames(3);
                    Destroy(stop);
                    yield return Frames(2);
                    PadFocus.DebugForgetItems();
                    bool itemWithout = PadFocus.DebugItems().Any(i => i.rt == box);
                    report($"X5. a PadHoverStop box: an item ({item}), framed ({framed}), the parked pointer shows its tooltip (\"{shown ?? "none"}\"); one inside a ScrollRect an item ({innerItem}); without the stop an item ({itemWithout})",
                        item && innerItem && framed && shown == "X5 tip" && !itemWithout);
                    _padTestRoot = null;
                    Drop(root);
                    TermTooltip.Hide();
                    yield return Clean();
                }

                // ---- X6. An Own screen: the left stick's direction to its PadMove (one call, held repeats); the d-pad gives none -----------
                {
                    var root = Overlay("PadOwnTest");
                    Btn(root, 760, 480, "x6");
                    var model = new PadTestOwn(root);
                    PadFocus.Register(model);
                    _padTestRoot = root;
                    _padTestKind = PadKind.Own;
                    yield return Frames(3);
                    yield return Press(GamepadButton.DpadUp); // (the pad drives the Own screen from now)
                    yield return Frames(3);
                    int f0 = model.Fresh, r0 = model.Repeats;
                    k.State(new GamepadState { leftStick = new Vector2(1f, 0f) });
                    yield return Frames(6);
                    k.State(new GamepadState());
                    yield return Frames(3);
                    int tapFresh = model.Fresh - f0, tapRepeats = model.Repeats - r0;
                    var tapDir = model.Last;
                    k.State(new GamepadState { leftStick = new Vector2(1f, 0f) });
                    yield return new WaitForSecondsRealtime(1.0f);
                    k.State(new GamepadState());
                    yield return Frames(3);
                    int heldFresh = model.Fresh - f0 - tapFresh, heldRepeats = model.Repeats - r0 - tapRepeats;
                    int f1 = model.Fresh, r1 = model.Repeats;
                    yield return Press(GamepadButton.DpadRight);
                    yield return Press(GamepadButton.DpadDown);
                    int dpad = model.Fresh - f1 + model.Repeats - r1;
                    report($"X6. an Own screen (\"{Id()}\", {Kind()}): the stick tapped right gave {tapFresh} move(s) ({tapDir}) and {tapRepeats} repeat(s); held 1 s, {heldFresh} and {heldRepeats} repeats; the d-pad gave {dpad}",
                        Id() == "test" && Kind() == PadKind.Own && tapFresh == 1 && tapRepeats == 0 && tapDir == Vector2Int.right && heldFresh == 1 && heldRepeats >= 3 && dpad == 0);
                    PadFocus.Unregister(model);
                    _padTestRoot = null;
                    Drop(root);
                    yield return Clean();
                }

                // ---- X7. The Card Trader's search field from the List's edge: A opens the keyboard, "dr" and Done set the query ---------
                {
                    _trader.Open();
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return k.Engage();
                    yield return Frames(2);
                    var root = PadFocus.FrontRoot;
                    string idList = Id();
                    var kindList = Kind();
                    var field = root != null ? root.GetComponentsInChildren<InputField>().FirstOrDefault() : null;
                    var fieldRt = field != null ? (RectTransform)field.transform : null;
                    // Out past the list's edge (up), then on to the field by the d-pad (as a player would).
                    for (int i = 0; i < 40 && !PadFocus.DebugListOut; i++) yield return k.Move(GamepadButton.DpadUp);
                    bool outAtEdge = PadFocus.DebugListOut;
                    var path = new List<string> { PadFocus.DebugCurrentKey };
                    // Toward the field by the d-pad alone: each press the way it lies (the leading axis), as a player would.
                    for (int i = 0; i < 12 && fieldRt != null && PadFocus.Current != fieldRt && PadFocus.Current != null; i++)
                    {
                        Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                        var d = Centre(fieldRt) - Centre(PadFocus.Current);
                        var dir = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x < 0 ? GamepadButton.DpadLeft : GamepadButton.DpadRight) : (d.y > 0 ? GamepadButton.DpadUp : GamepadButton.DpadDown);
                        yield return k.Move(dir);
                        path.Add(PadFocus.DebugCurrentKey);
                    }
                    bool byPad = fieldRt != null && PadFocus.Current == fieldRt;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => PadKeyboard.IsOpen, 10);
                    bool opened = PadKeyboard.IsOpen && Id() == "keyboard";
                    // "dr" on the keyboard by the d-pad (it starts on "a"), then Done (Start).
                    foreach (var ch in "dr")
                    {
                        for (int guard = 0; guard < 30 && PadKeyboard.IsOpen; guard++)
                        {
                            string cur = PadFocus.CurrentKey;
                            if (cur == "k:" + ch || !cur.StartsWith("k:")) break;
                            var (r, col) = PadKeyboard.CellOf(cur.Substring(2));
                            var (tr, tc) = PadKeyboard.CellOf(ch.ToString());
                            if (r == -1) { yield return Press(GamepadButton.DpadDown); continue; }
                            if (col < tc) yield return Press(GamepadButton.DpadRight);
                            else if (col > tc) yield return Press(GamepadButton.DpadLeft);
                            else if (r < tr) yield return Press(GamepadButton.DpadDown);
                            else yield return Press(GamepadButton.DpadUp);
                        }
                        if (PadKeyboard.IsOpen) yield return Press(GamepadButton.South);
                    }
                    yield return Press(GamepadButton.Start);
                    yield return Frames(4);
                    string text = field != null ? field.text : "(no field)";
                    report($"X7. the Card Trader (\"{idList}\", {kindList}): out at the list's edge ({outAtEdge}), on its search field by the d-pad ({byPad}: {string.Join(" > ", path)}); A opened the keyboard ({opened}); \"dr\" and Done set the field to \"{text}\" (keyboard closed {!PadKeyboard.IsOpen})",
                        idList == "list:Trader" && kindList == PadKind.List && outAtEdge && byPad && opened && text == "dr" && !PadKeyboard.IsOpen);
                    yield return Clean();
                }

                // ---- X9. The source loop allocates nothing: three sources registered, at rest and with a d-pad held (row 72's measure) ---
                {
                    var root = Overlay("PadAllocTest");
                    Btn(root, 760, 480, "x9");
                    var empty1 = new PadTestSource { Root = null, Id = "x9.empty1" };
                    var empty2 = new PadTestSource { Root = null, Id = "x9.empty2" };
                    var real = new PadTestSource { Root = root, Id = "x9.source" };
                    sources.AddRange(new[] { empty1, empty2, real });
                    PadFocus.AddSource(empty1);
                    PadFocus.AddSource(empty2);
                    PadFocus.AddSource(real);
                    yield return Frames(3);
                    yield return k.Engage();
                    yield return Frames(3);
                    string named = PadFocus.DebugResolveNow().Id;
                    long probe = -1, rest = -1, held = -1;
                    yield return PadAllocPerCall(() => { DebugSink = new byte[64]; }, v => probe = v);
                    yield return PadAllocPerCall(() => PadFocus.DebugResolveNow(), v => rest = v);
                    k.State(new GamepadState().WithButton(GamepadButton.DpadDown));
                    yield return Frames(30);
                    yield return PadAllocPerCall(() => PadFocus.DebugResolveNow(), v => held = v);
                    k.State(new GamepadState());
                    yield return Frames(3);
                    PadFocus.RemoveSource(empty1);
                    PadFocus.RemoveSource(empty2);
                    PadFocus.RemoveSource(real);
                    Drop(root);
                    yield return Clean();
                    // The fall-through: the shop's question over the deck editor (the editor not in front, the question rule).
                    DebugAddDp(profile, 2000);
                    OpenCampaignEditor(profile.Deck);
                    yield return new WaitForSecondsRealtime(0.6f);
                    var set = _campaign.Shelves()?.OnSale.FirstOrDefault();
                    if (set != null) _shop.BuyAndOpenOver(set, () => { });
                    yield return Frames(6);
                    string namedAsk = PadFocus.DebugResolveNow().Id;
                    long ask = -1;
                    yield return PadAllocPerCall(() => PadFocus.DebugResolveNow(), v => ask = v);
                    yield return Clean();
                    // A list screen's panel: Sell spares over the Grading Desk (the list rule's hold, PadPanelRoot).
                    _gradingDesk.DebugShow(1);
                    yield return new WaitForSecondsRealtime(0.6f);
                    _gradingDesk.DebugOpenSpares();
                    yield return Frames(8);
                    string namedPanel = PadFocus.DebugResolveNow().Id;
                    long panel = -1, topAt = -1, under = -1;
                    yield return PadAllocPerCall(() => PadFocus.DebugResolveNow(), v => panel = v);
                    // (Diagnostics, logged: the raycast at the screen's middle alone, and the question's marker test.)
                    var middle = new Vector2(Screen.width / 2f, Screen.height / 2f);
                    yield return PadAllocPerCall(() => PadFocus.TopAt(middle), v => topAt = v);
                    var topNow = PadFocus.TopAt(middle);
                    yield return PadAllocPerCall(() => KeyConfirm.IsUnder(topNow), v => under = v);
                    Debug.Log($"pad check: X9 diagnostics with Sell spares up: TopAt {topAt} bytes a call (on \"{(topNow != null ? topNow.name : "nothing")}\"), KeyConfirm.IsUnder {under}");
                    report($"X9. the resolver allocates nothing: with three sources registered (it names \"{named}\") {rest} bytes a call at rest, {held} with the d-pad held; the shop's question over the editor (\"{namedAsk}\") {ask}; Sell spares over the desk (\"{namedPanel}\") {panel} (the measure saw {probe} bytes a call for a 64-byte array)",
                        named == "x9.source" && probe >= 64 && rest == 0 && held == 0 && namedAsk == "list:Shop" && ask == 0 && namedPanel == "list:GradingDesk:panel" && panel == 0);
                    yield return Clean();
                }

                // ---- X10. A cover over a list screen (a Picker, the menu) opens and closes: never its panel, never another screen; a
                //      list screen with nothing to read (Import) never becomes a panel ------------------------------------------------
                {
                    var seen = new List<string>();
                    _shop.Open();
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return k.Engage();
                    yield return Frames(3);
                    IEnumerator Record(int n) { for (int i = 0; i < n; i++) { yield return null; seen.Add(Id()); } }
                    yield return Record(3);
                    Picker.Open(_shop.DebugRoot, new PickerSpec { Id = "check.x10", Title = "X10", Items = new List<PickerItem> { new PickerItem { Id = "a", Title = "A row", Group = "All" } }, PreviewPane = false }, _ => { });
                    yield return Record(6);
                    Picker.Close();
                    yield return Record(10);
                    _menu.Open();
                    yield return Record(6);
                    _menu.Close();
                    yield return Record(10);
                    var shopIds = seen.Distinct().ToList();
                    bool shopOk = seen.All(x => x == "list:Shop" || x == "picker" || x == "menu" || x == "pause") && seen.Contains("picker") && seen.Last() == "list:Shop";
                    yield return Clean();
                    var importSeen = new List<string>();
                    _import.Open();
                    for (int i = 0; i < 20; i++) { yield return null; importSeen.Add(Id()); }
                    bool importOk = importSeen.All(x => !x.EndsWith(":panel"));
                    report($"X10. a Picker and the menu over the shop, opened and closed: the screens were {string.Join(", ", shopIds)} ({shopOk}); Import with nothing to read: {string.Join(", ", importSeen.Distinct())} (no panel: {importOk})",
                        shopOk && importOk);
                    yield return Clean();
                }

                // ---- X11. The Grading Desk's special order: list:GradingDesk:panel, the frame on its search field, A opens the keyboard,
                //      B closes the keyboard then the order (one level each), never ControllerBack -----------------------------------
                {
                    _gradingDesk.DebugShow(2); // the Used tab
                    yield return new WaitForSecondsRealtime(0.6f);
                    var order = _gradingDesk.GetComponentsInChildren<Button>().FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == "Special order…");
                    order?.onClick.Invoke();
                    yield return Frames(8);
                    PadFocus.DebugReset();
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), on = Name(PadFocus.Current);
                    var kind = Kind();
                    bool onField = PadFocus.Current != null && PadFocus.Current.GetComponent<InputField>() != null;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => PadKeyboard.IsOpen, 10);
                    bool keyboard = PadKeyboard.IsOpen;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool keyboardClosed = !PadKeyboard.IsOpen, orderStill = _gradingDesk.DebugRevealing;
                    yield return Press(GamepadButton.East);
                    yield return Frames(6);
                    bool orderClosed = !_gradingDesk.DebugRevealing;
                    string idAfter = Id();
                    report($"X11. the special order (button found {order != null}): \"{id}\" ({kind}), the frame on \"{on}\" (its search field {onField}); A opened the keyboard ({keyboard}); B closed it ({keyboardClosed}, the order still up {orderStill}); B again closed the order ({orderClosed}), \"{idAfter}\"; ControllerBack {Acts() - acts0} times",
                        order != null && id == "list:GradingDesk:panel" && kind == PadKind.Frame && onField && keyboard && keyboardClosed && orderStill && orderClosed
                        && idAfter == "list:GradingDesk" && Acts() == acts0);
                    yield return Clean();
                }

                // ---- X12. The Grading Desk's slab reveal: list:GradingDesk:panel, the frame on its "To collection", B does nothing (the
                //      reveal stays, never ControllerBack), A finishes it -----------------------------------------------------------------
                {
                    DebugAddDp(profile, 20000);
                    _gradingDesk.DebugShow(0);
                    yield return new WaitForSecondsRealtime(0.4f);
                    int slab = _gradingDesk.DebugGradeBest();
                    RectTransform? Done() => _gradingDesk.GetComponentsInChildren<Button>().Where(b => b.isActiveAndEnabled)
                        .FirstOrDefault(b => (b.GetComponentInChildren<Text>()?.text ?? "") is string t && (t.StartsWith("To collection") || t.StartsWith("Next slab")))?.transform as RectTransform;
                    yield return k.Until(() => Done() != null, 900);
                    yield return Frames(4);
                    PadFocus.DebugReset();
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), on = PadFocus.Current != null ? (PadFocus.Current.GetComponentInChildren<Text>()?.text ?? Name(PadFocus.Current)) : "(none)";
                    var kind = Kind();
                    bool onDone = PadFocus.Current != null && PadFocus.Current == Done();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool stays = _gradingDesk.DebugRevealing;
                    int acts = Acts() - acts0;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => !_gradingDesk.DebugRevealing, 900); // (the slab's moment ends first, then the button's choice)
                    yield return Frames(6);
                    bool finished = !_gradingDesk.DebugRevealing;
                    string idAfter = Id();
                    report($"X12. a slab reveal (slab {slab}): \"{id}\" ({kind}), the frame on \"{on}\" ({onDone}); B left it up ({stays}, ControllerBack {acts} times); A finished it ({finished}), \"{idAfter}\"",
                        slab > 0 && id == "list:GradingDesk:panel" && kind == PadKind.Frame && onDone && stays && acts == 0 && finished && idAfter == "list:GradingDesk");
                    if (_gradingDesk.DebugRevealing) _gradingDesk.DebugFinishReveal();
                    yield return Clean();
                }

                // ---- X13. Moth's van: Sell spares is list:Van:panel, the frame on Sell; B closes it (never ControllerBack); A sells -----
                {
                    _van.DebugShow(2); // the Sell tab
                    yield return new WaitForSecondsRealtime(0.6f);
                    Button? SellSpares() => _van.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "SellSpares" && b.isActiveAndEnabled);
                    bool Up() => _van.GetComponentsInChildren<RectTransform>().Any(r => r.name == "SparesSell");
                    yield return k.Until(() => SellSpares() != null, 60);
                    bool found = SellSpares() != null;
                    SellSpares()?.onClick.Invoke(); // (the van redraws its detail: the button is a new one after)
                    yield return Frames(8);
                    PadFocus.DebugReset();
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), on = Name(PadFocus.Current);
                    var kind = Kind();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(6);
                    bool closed = !Up();
                    string idAfter = Id();
                    int acts = Acts() - acts0;
                    SellSpares()?.onClick.Invoke();
                    yield return Frames(8);
                    PadFocus.DebugReset();
                    yield return k.Engage();
                    yield return Frames(3);
                    int dp0 = profile.Dp;
                    yield return Press(GamepadButton.South);
                    yield return Frames(6);
                    int dp1 = profile.Dp;
                    report($"X13. Moth's van (Sell spares found {found}): \"{id}\" ({kind}), the frame on \"{on}\"; B closed it ({closed}, ControllerBack {acts} times), \"{idAfter}\"; again, A sold ({dp0} -> {dp1} DP, closed {!Up()})",
                        found && id == "list:Van:panel" && kind == PadKind.Frame && on == "SparesSell" && closed && acts == 0 && idAfter == "list:Van" && dp1 > dp0 && !Up());
                    yield return Clean();
                }
            }
            finally
            {
                Application.logMessageReceived -= Watch;
                foreach (var s in sources) PadFocus.RemoveSource(s);
                PadFocus.DebugPadMutant = "";
                PadKeyboard.DebugDisabled = keyboardWas;
                _padTestRoot = null;
                _padTestKind = PadKind.Frame;
            }
        }

        /// <summary>
        /// Bytes a call of an action (row 72's measure, DuelController.PadCheck.Board): 5000 calls with the garbage collector off,
        /// by the managed heap's used size; the median of five tries.
        /// </summary>
        private static IEnumerator PadAllocPerCall(Action act, Action<long> result)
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
            trials.Sort();
            result(trials.Count == 5 ? Math.Max(0, trials[2]) : -1);
        }
    }
}
#endif

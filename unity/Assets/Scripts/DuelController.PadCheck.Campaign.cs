#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s Campaign rows M1 to M11 (JAK-77, C4c Part 2; docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.10.4, E.10.7): the
    /// hub's panels framed (New game, the Locker, Gus's bounty board, a bond trade), the hub's B, Kit's bus, a road result, the
    /// Weekend Cup, the tooltips' stops, the hub's tour with no panel up (M11), the alley's old bell (M16) and, in the Cursor style, the pad's B on the Weekend Cup (M10); in the Highlight style with the check's test gamepad; shots of four of them at
    /// 1920x1080 and 1280x800. `-padrows campaign` runs only these (and row 99); `-padmutant m:&lt;name&gt;` switches one Campaign
    /// behaviour off (CampaignScreen.DebugPadMutant, WeekendScreen.DebugPadMutant). The rows change the run's scratch save (the
    /// Library and the Road open, the Weekend Cup entered, a poster hung, spare copies for a trade): it is copied first and put
    /// back at the end, so the Album's rows after these find the save as it was.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The Campaign mutants (`-padmutant`), and the row each must fail.</summary>
        private static readonly (string name, string row)[] PadCampaignMutantNames =
        {
            ("m:panels", "M1, M2, M3"), ("m:start", "M2"), ("m:hubback", "M4"), ("m:road", "M5, M6"), ("m:weekend", "M7"), ("m:weekendback", "M7"), ("m:stops", "M8, M11, M12"), ("m:cursorback", "M10"),
            ("m:unused", "M13"), ("m:keepscroll", "M14"), ("m:noteback", "M15"), ("m:notelayer", "M15"), ("m:bell", "M16"),
        };

        partial void PadRowsCampaign(PadEditorKit k, ref IEnumerator? rows)
        {
            rows = PadCampaignRows(k);
        }

        private IEnumerator PadCampaignRows(PadEditorKit k)
        {
            var report = k.Report;
            var mutant = PadMutantArg;
            string ours = mutant.StartsWith("m:", StringComparison.Ordinal) ? mutant : "";
            CampaignScreen.DebugPadMutant = ours;
            WeekendScreen.DebugPadMutant = ours;
            if (PadCampaignMutantNames.Any(m => m.name == mutant))
                Debug.Log($"pad check: MUTANT \"{mutant}\" (one Campaign behaviour off for this run: row {PadCampaignMutantNames.First(m => m.name == mutant).row} must fail)");
            IEnumerator Frames(int n) => k.Frames(n);
            IEnumerator Press(GamepadButton b)
            {
                k.State(new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(2);
            }
            string Id() => PadFocus.DebugScreenId;
            PadKind Kind() => PadFocus.DebugScreenKind;
            string Key() => PadFocus.DebugCurrentKey;
            string LabelOf(RectTransform? rt) => rt != null && rt.GetComponentInChildren<Text>() is Text t ? t.text : "(none)";
            string Short(string s) { s = s.Replace("\n", " "); return s.Length > 60 ? s.Substring(0, 60) + "..." : s; }
            int Acts() => _padActs; // (B, LB / RB reaching DuelController's handlers: the duel's prompt at the end of ControllerBack)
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
            IEnumerator OpenHub()
            {
                _scenes.Close();
                if (_shop.IsOpen) _shop.Close();
                _campaign.PendingUnlocks.Clear();
                _campaignScreen.Close();
                _campaignScreen.Open();
                yield return Frames(3);
                yield return ReadStory();
                if (!_campaignScreen.IsOpen) { _scenes.Close(); _campaignScreen.Open(); yield return Frames(3); yield return ReadStory(); }
                for (float t = Time.realtimeSinceStartup + 4; (_campaignScreen.DebugSlotFading || _campaignScreen.DebugDayChip?.Playing == true) && Time.realtimeSinceStartup < t;) yield return null;
                if (_campaignScreen.DebugDayNoteShown) _campaignScreen.DebugDismissDayNote();
                yield return Frames(3);
            }
            // Everything a row may have left open, closed; a fresh focus.
            IEnumerator Clean()
            {
                if (PadKeyboard.Current is PadKeyboard kb) kb.Cancel();
                if (Picker.AnyOpen) Picker.Close();
                TermTooltip.Hide();
                if (_weekendScreen.IsOpen) _weekendScreen.Close();
                if (_bracketScreen.IsOpen || _bracketScreen.EntryOpen) _bracketScreen.Close();
                if (_campaignScreen.DebugDayNoteShown) _campaignScreen.DebugDismissDayNote();
                _campaignScreen.HideRoad();
                _campaignScreen.DebugCancelNewGame();
                _campaignScreen.DebugCloseLocker();
                _campaignScreen.DebugCloseBounties();
                _campaignScreen.DebugCloseTrade();
                if (_menu.IsOpen) _menu.Close();
                if (_scenes.IsOpen) _scenes.Close();
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                k.State(new GamepadState());
                yield return Frames(3);
                PadFocus.DebugReset();
                yield return Frames(2);
            }
            void Won(Profile p, string circuit)
            {
                var circuits = _campaign.Circuits.All.ToList();
                int at = circuits.FindIndex(x => x.Name == circuit);
                for (int m = 0; at >= 0 && m < circuits[at].Matches.Count; m++) if (!p.HasWon(at, m)) _campaign.Circuits.Record(p, at, m, 0);
            }

            PadSettings.Style = PadStyle.Highlight;
            yield return PadEnsureCampaign();
            var profile = _campaign.Profile!;
            // The save as it was, put back at the end (the Album's rows run after these on the same scratch save).
            _campaign.Save();
            var backup = Path.Combine(k.Folder, "pad-campaign-save-before.txt");
            File.Copy(_campaign.SavePath, backup, true);
            bool holdInvite = CampaignScreen.HoldRoadInvite;
            var weekday0 = CampaignState.WeekdayOverride;
            CampaignScreen.HoldRoadInvite = true; // (the Road's invite scene: its own check's)
            try
            {
                yield return Clean();

                // ---- M4. The hub's B opens the menu (never ControllerBack, never the duel's prompt) ---------------------------------
                {
                    yield return OpenHub();
                    yield return k.Engage();
                    yield return Frames(2);
                    string id = Id(), legend = ControllerSupport.DebugLegend;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => _menu.IsOpen, 20);
                    bool menu = _menu.IsOpen;
                    string idAfter = Id();
                    report($"M4. the hub (\"{id}\", {Kind()}): B opened the menu ({menu}, now \"{idAfter}\"); ControllerBack {Acts() - acts0} times; hints \"{Short(legend)}\"",
                        id == "campaign" && menu && Acts() == acts0);
                    yield return Clean();
                }

                // ---- M1. New game: still "campaign", the frame on New Game+ with its help shown; B closes, the frame on the Menu --------
                {
                    yield return OpenHub();
                    yield return k.Engage();
                    _campaignScreen.OpenNewGame(); // (the Menu's New game: the hub's own confirm)
                    yield return k.Until(() => PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugNewGameFirst, 40);
                    yield return k.Until(() => _campaignScreen.DebugNewGameHelp.Contains("New Game+") || _campaignScreen.DebugNewGameHelp.Contains("Champion's Circuit"), 40);
                    string id = Id(), on = LabelOf(PadFocus.Current), help = _campaignScreen.DebugNewGameHelp, legend = ControllerSupport.DebugLegend;
                    var kind = Kind();
                    bool onFirst = PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugNewGameFirst;
                    bool helpShown = help.Contains("New Game+") || help.Contains("Champion's Circuit");
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => _campaignScreen.DebugPanel == null && PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugMenuButton, 40);
                    bool closed = !_campaignScreen.DebugNewGameOpen;
                    string back = LabelOf(PadFocus.Current);
                    bool onMenu = PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugMenuButton;
                    report($"M1. New game: \"{id}\" ({kind}), the frame on \"{on}\" ({onFirst}), its help \"{Short(System.Text.RegularExpressions.Regex.Replace(help, "<.*?>", ""))}\" ({helpShown}), hints \"{Short(legend)}\"; B closed it ({closed}, ControllerBack {Acts() - acts0} times), the frame back on \"{back}\" ({onMenu})",
                        id == "campaign" && kind == PadKind.Frame && onFirst && helpShown && legend.Contains("close") && closed && Acts() == acts0 && onMenu);
                    yield return Clean();
                }

                // ---- M2. The Locker (over ten posters): start on the one on your plate, Down scrolls the grid, a tab's redraw keeps the
                //      frame, B closes it, the frame back on the Locker button ------------------------------------------------------------
                {
                    profile.LibraryOpen = true; // (the Mats tab; the Road opens with it, for M5)
                    profile.Poster = "shop-bell"; // (yours from the start: the second tile, so the start isn't the first in reading order)
                    _campaign.Save();
                    yield return OpenHub();
                    var opener = _campaignScreen.DebugLockerButton;
                    yield return FrameOn(opener);
                    bool onOpener = PadFocus.Current != null && PadFocus.Current == opener;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => _campaignScreen.DebugPanel != null && PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugLockerChosen, 40);
                    string id = Id(), start = Key();
                    var kind = Kind();
                    bool onChosen = PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugLockerChosen;
                    float scroll0 = _campaignScreen.DebugLockerScroll;
                    for (int i = 0; i < 4 && _campaignScreen.DebugLockerScroll > scroll0 - 0.01f; i++) yield return k.Move(GamepadButton.DpadDown);
                    float scroll1 = _campaignScreen.DebugLockerScroll;
                    bool scrolled = scroll0 >= 0 && scroll1 < scroll0 - 0.01f && PadFocus.Current != null && _campaignScreen.DebugPanel is RectTransform p1 && PadFocus.Current.IsChildOf(p1);
                    // A tab: the Locker drawn again (a new panel); the frame stays on the tab.
                    var panel0 = _campaignScreen.DebugPanel;
                    var mats = ButtonIn(panel0, "Mats");
                    bool matsFound = mats != null; // (the old tab is destroyed by the redraw: Unity's null after)
                    yield return FrameOn(mats);
                    string tabKey = Key();
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => _campaignScreen.DebugPanel != null && _campaignScreen.DebugPanel != panel0 && PadFocus.Current != null && LabelOf(PadFocus.Current) == "Mats", 40);
                    bool redrawn = _campaignScreen.DebugPanel != null && _campaignScreen.DebugPanel != panel0;
                    string tabAfter = Key();
                    bool kept = redrawn && matsFound && tabAfter == tabKey && LabelOf(PadFocus.Current) == "Mats";
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => _campaignScreen.DebugPanel == null && PadFocus.Current != null && PadFocus.Current == opener, 40);
                    bool closed = _campaignScreen.DebugPanel == null;
                    bool back = PadFocus.Current != null && PadFocus.Current == opener;
                    report($"M2. the Locker from its button (framed {onOpener}): \"{id}\" ({kind}), the frame starts on \"{start}\" (on your plate: {onChosen}); Down scrolled the grid {scroll0:0.00} -> {scroll1:0.00} ({scrolled}); "
                           + $"the Mats tab (found {matsFound}) drew it again ({redrawn}), the frame \"{tabKey}\" -> \"{tabAfter}\" ({kept}); B closed it ({closed}, ControllerBack {Acts() - acts0} times), the frame back on the Locker button ({back})",
                        onOpener && id == "campaign" && kind == PadKind.Frame && onChosen && scrolled && kept && closed && Acts() == acts0 && back);
                    yield return Clean();
                }

                // ---- M3. Gus's bounty board and a bond trade: reached, B closes; Trade arms (A) and the frame stays on that button -----
                {
                    Won(profile, "Beginner Circuit"); // (Gus's board is up after its clear)
                    _campaign.Save();
                    yield return OpenHub();
                    var opener = _campaignScreen.DebugBountiesHeader;
                    bool shown = opener != null && opener.gameObject.activeInHierarchy;
                    yield return FrameOn(shown ? opener : null);
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => _campaignScreen.DebugPanel != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(_campaignScreen.DebugPanel), 40);
                    string bId = Id(), bOn = LabelOf(PadFocus.Current);
                    bool bReached = _campaignScreen.DebugBountiesOpen && PadFocus.Current != null && _campaignScreen.DebugPanel is RectTransform bp && PadFocus.Current.IsChildOf(bp);
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => _campaignScreen.DebugPanel == null && PadFocus.Current != null && PadFocus.Current == opener, 40);
                    bool bClosed = !_campaignScreen.DebugBountiesOpen, bBack = PadFocus.Current != null && PadFocus.Current == opener;
                    yield return Clean();

                    // A partner with a trade on offer, and a spare of yours worth the cheapest card they'd give (two copies added).
                    Ygo.Engine.AI.Personality? partner = null;
                    uint take = 0;
                    var tried = new HashSet<string>();
                    foreach (var who in _campaign.TagPartnerChoices().Concat(_roster))
                    {
                        if (who == null || TagPartners.IsShopRegular(who) || !tried.Add(who.Id) || tried.Count > 60) continue;
                        bool had = profile.Unlocks.Contains("bondtrade:" + who.Id);
                        profile.Unlocks.Add("bondtrade:" + who.Id);
                        var offers = _campaign.Unlocks.TradeOffers(profile, who.Id);
                        if (offers.Count >= 2)
                        {
                            var c = profile.Collection;
                            for (int i = 0; i < 2; i++)
                                c.Insert(new CardCopy
                                {
                                    Code = offers[0], Rarity = Rarity.Common, Grade = 8, Slab = 0, Floor = 0, Seed = (uint)(c.NextId * 7919 + 23), Id = c.NextId++,
                                    Source = CopySource.Pack, Paid = 10, Set = "TST-M3", Printed = "2002-03",
                                });
                            if (_campaign.Unlocks.TradeGives(profile, offers[offers.Count - 1], _campaign.NeededByDecks).Count > 0) { partner = who; take = offers[offers.Count - 1]; break; }
                        }
                        if (!had) profile.Unlocks.Remove("bondtrade:" + who.Id);
                    }
                    _campaign.Save();
                    yield return OpenHub();
                    yield return k.Engage();
                    if (partner != null) _campaignScreen.DebugShowTrade(partner, take);
                    yield return k.Until(() => _campaignScreen.DebugPanel != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(_campaignScreen.DebugPanel), 40);
                    string tId = Id(), tOn = LabelOf(PadFocus.Current);
                    bool tReached = partner != null && PadFocus.Current != null && _campaignScreen.DebugPanel is RectTransform tp && PadFocus.Current.IsChildOf(tp);
                    var trade = ButtonIn(_campaignScreen.DebugPanel, "Trade");
                    bool tradeFound = trade != null; // (destroyed by the arming redraw)
                    yield return FrameOn(trade);
                    var panel0 = _campaignScreen.DebugPanel;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => _campaignScreen.DebugPanel != null && _campaignScreen.DebugPanel != panel0 && LabelOf(PadFocus.Current) == "Confirm", 40);
                    bool armed = tradeFound && LabelOf(PadFocus.Current) == "Confirm" && _campaignScreen.DebugPanel != panel0;
                    string armedKey = Key();
                    int acts1 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => _campaignScreen.DebugPanel == null, 40);
                    bool tClosed = _campaignScreen.DebugPanel == null;
                    string tAfter = Id();
                    report($"M3. Gus's bounty board (its button shown {shown}): \"{bId}\", the frame in it on \"{bOn}\" ({bReached}); B closed it ({bClosed}), the frame back on Bounties ({bBack}); "
                           + $"a trade with {partner?.Name ?? "nobody (no partner with a trade on offer)"}: \"{tId}\", the frame in it on \"{tOn}\" ({tReached}); A on Trade (found {tradeFound}) armed it, the frame on \"{armedKey}\" after the redraw ({armed}); "
                           + $"B closed it ({tClosed}, \"{tAfter}\"); ControllerBack {Acts() - acts0 - (acts1 - acts0)} + {Acts() - acts1} times",
                        shown && bId == "campaign" && bReached && bClosed && bBack && tId == "campaign" && tReached && armed && tClosed && tAfter == "campaign" && Acts() == acts0);
                    yield return Clean();
                }

                // ---- M11. The hub with no panel up (the Library and Kit's bus tabs shown): row 41's tour reaches every target, the
                //      calendar chip's stop with them -----------------------------------------------------------------------------------
                {
                    string? None(RectTransform _) => null;
                    yield return OpenHub();
                    yield return k.Engage();
                    yield return k.Tour("campaign (no panel)", _campaignScreen.Root, false, None);
                    string line = k.TourLine;
                    bool ok = k.TourOk;
                    var chip = _campaignScreen.DebugDayChip;
                    bool chipIn = chip != null && PadFocus.DebugItems().Any(i => i.rt == chip.Box);
                    if (!ok)
                        foreach (var (key, rt) in PadFocus.DebugItems())
                            Debug.Log($"pad check: M11 item \"{key}\" at {RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center))}");
                    report($"M11. the hub's tour with no panel up: {line}; the calendar chip (shown {chip != null}) one of its items ({chipIn})", ok && chip != null && chipIn); // (a save with the calendar on: the chip must be there)
                    yield return Clean();
                }

                // ---- M5. Kit's bus: "road", LB / RB through the four tabs, A on the route code opens the keyboard, B back step by step --
                {
                    profile.LibraryOpen = true;
                    profile.Seen.Add(Road.InviteScene);
                    if (profile.Road.BusStage < 2) profile.Road.BusStage = 2; // (the route code's box: bus stage 2)
                    _campaign.Save();
                    bool open = _campaign.Road.IsOpen(profile);
                    _campaignScreen.OpenRoad();
                    yield return Frames(4);
                    yield return ReadStory();
                    yield return k.Engage();
                    yield return Frames(2);
                    string id = Id(), legend = ControllerSupport.DebugLegend, start = Key();
                    var kind = Kind();
                    int acts0 = Acts();
                    var tabs = new List<string> { _campaignScreen.DebugRoadTabShown };
                    for (int i = 0; i < 4; i++) { yield return Press(GamepadButton.RightShoulder); yield return Frames(2); tabs.Add(_campaignScreen.DebugRoadTabShown); }
                    for (int i = 0; i < 3; i++) { yield return Press(GamepadButton.LeftShoulder); yield return Frames(2); tabs.Add(_campaignScreen.DebugRoadTabShown); }
                    bool tabsOk = string.Join(",", tabs) == "run,bus,stand,log,log,stand,bus,run";
                    // The route code's box: A gives the on-screen keyboard.
                    var field = _campaignScreen.DebugRoadCodeField;
                    yield return FrameOn(field != null ? (RectTransform)field.transform : null);
                    bool onField = field != null && PadFocus.Current == (RectTransform)field.transform;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => PadKeyboard.IsOpen, 10);
                    bool keyboard = PadKeyboard.IsOpen;
                    if (PadKeyboard.Current is PadKeyboard kb) kb.Cancel();
                    yield return Frames(4);
                    // B, one step at a time: the offer back to the ranks (when it can be seen), a tab back to The run, then the hub.
                    var steps = new List<string>();
                    bool offer = _campaignScreen.DebugRoadPress("offer");
                    yield return Frames(3);
                    if (offer)
                    {
                        string was = _campaignScreen.RoadPanel;
                        yield return k.Engage();
                        yield return Press(GamepadButton.East);
                        yield return Frames(3);
                        steps.Add($"{was}->{_campaignScreen.RoadPanel}");
                    }
                    yield return Press(GamepadButton.RightShoulder);
                    yield return Frames(3);
                    string tabWas = _campaignScreen.DebugRoadTabShown;
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    steps.Add($"{tabWas}->{_campaignScreen.DebugRoadTabShown}");
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !_campaignScreen.RoadShown && _campaignScreen.IsOpen, 20);
                    bool home = !_campaignScreen.RoadShown && _campaignScreen.IsOpen;
                    steps.Add(home ? "run->hub" : $"still {_campaignScreen.RoadPanel}");
                    bool stepsOk = (!offer || steps[0] == "offer->ranks") && steps.Contains("bus->run") && home;
                    report($"M5. Kit's bus (open {open}): \"{id}\" ({kind}), the frame starts on \"{start}\", hints \"{Short(legend)}\"; LB / RB: {string.Join(" ", tabs)} ({tabsOk}); A on the route code (framed {onField}) opened the keyboard ({keyboard}); "
                           + $"B step by step: {string.Join(", ", steps)} (the offer {(offer ? "seen" : "not offered on this save")}); LB / RB / B reached DuelController {Acts() - acts0} times",
                        open && id == "road" && kind == PadKind.Frame && legend.Contains("tabs") && tabsOk && onField && keyboard && stepsOk && Acts() == acts0);
                    yield return Clean();
                }

                // ---- M6. A road result waits on its Continue, the frame on it: B leaves it up, A goes on ---------------------------
                {
                    _campaignScreen.OpenRoadResult(new RoadDuelResult { Won = true }, "a test duelist", () => _campaignScreen.OpenRoad());
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return k.Until(() => LabelOf(PadFocus.Current) == "Continue", 30);
                    string id = Id(), on = LabelOf(PadFocus.Current), panel = _campaignScreen.RoadPanel;
                    var kind = Kind();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    string afterB = _campaignScreen.RoadPanel;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => _campaignScreen.RoadShown && _campaignScreen.RoadPanel != "result", 30);
                    string afterA = _campaignScreen.RoadShown ? _campaignScreen.RoadPanel : "(hidden)";
                    report($"M6. a road result: \"{id}\" ({kind}) on the \"{panel}\" panel, the frame on \"{on}\"; B left it up (\"{afterB}\", ControllerBack {Acts() - acts0} times); A on Continue went on (\"{afterA}\")",
                        id == "road" && kind == PadKind.Frame && panel == "result" && on == "Continue" && afterB == "result" && Acts() == acts0 && afterA != "result" && afterA != "(hidden)");
                    yield return Clean();
                }

                // ---- M7. The Weekend Cup: "weekend", LB / RB its tabs, a room row then a deck row (each a redraw) keep the frame, B is Back
                {
                    Won(profile, "Beginner Circuit");
                    var cup = _campaign.Cup;
                    if (cup != null) Won(profile, cup.Block.Opens);
                    profile.Seen.Add(WeekendCup.OpenSeen);
                    DebugSetDp(profile, 400_000);
                    _campaign.Save();
                    WeekendFixture(5, 0); // (a Saturday: the cup's Enter tab)
                    yield return Clean();
                    _weekendScreen.Open();
                    yield return Frames(4);
                    yield return ReadStory();
                    yield return k.Engage();
                    yield return Frames(2);
                    string id = Id(), start = Key(), legend = ControllerSupport.DebugLegend;
                    var kind = Kind();
                    var root = _weekendScreen.DebugRoot;
                    var enter = root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "EnterButton");
                    bool startOk = enter != null && enter.interactable ? PadFocus.Current == (RectTransform)enter.transform : PadFocus.Current != null && PadFocus.Current.name.StartsWith("Tab");
                    int acts0 = Acts();
                    int tab0 = _weekendScreen.DebugTab;
                    yield return Press(GamepadButton.RightShoulder);
                    yield return Frames(3);
                    int tab1 = _weekendScreen.DebugTab;
                    yield return Press(GamepadButton.LeftShoulder);
                    yield return Frames(3);
                    int tab2 = _weekendScreen.DebugTab;
                    bool tabsOk = tab0 == 0 && tab1 == 2 && tab2 == 0; // (Rounds off until you've entered: skipped)
                    // A row clicked draws the whole view again: the frame stays on the same row (its key, a new object).
                    IEnumerator Row(string prefix, List<string> said)
                    {
                        var row = root.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name.StartsWith(prefix, StringComparison.Ordinal) && PadFocus.IsItem(r));
                        if (row == null) { said.Add($"no \"{prefix}\" row"); yield break; }
                        string name = row.name;
                        yield return FrameOn(row);
                        string key0 = Key();
                        string room0 = _weekendScreen.DebugRoom, deck0 = _weekendScreen.DebugDeck;
                        yield return Press(GamepadButton.South);
                        yield return Frames(3);
                        // (The row already picked: its click draws nothing. Drawn again here, as a pick would.)
                        bool byClick = _weekendScreen.DebugRoom != room0 || _weekendScreen.DebugDeck != deck0 || row == null;
                        if (!byClick) _weekendScreen.DebugRefresh();
                        yield return k.Until(() => row == null && PadFocus.Current != null && PadFocus.Current.name == name, 30);
                        bool kept = row == null && PadFocus.Current != null && PadFocus.Current.name == name && Key() == key0;
                        said.Add($"{name}: \"{key0}\" -> \"{Key()}\" (drawn again {(byClick ? "by its click" : "by the check")}, kept {kept})");
                        if (!kept) said.Add("FAILED");
                    }
                    var rows = new List<string>();
                    yield return Row("Room ", rows);
                    yield return Row("Deck ", rows);
                    bool rowsOk = rows.Count == 2 && !rows.Contains("FAILED") && rows.All(r => r.Contains("kept True"));
                    int acts1 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !_weekendScreen.IsOpen, 20);
                    bool closed = !_weekendScreen.IsOpen, hub = _campaignScreen.IsOpen;
                    report($"M7. the Weekend Cup (cup {cup?.Block.Id ?? "none"}): \"{id}\" ({kind}), the frame starts on \"{start}\" ({startOk}), hints \"{Short(legend)}\"; LB / RB tabs {tab0} -> {tab1} -> {tab2} ({tabsOk}); "
                           + $"{string.Join("; ", rows)}; B was Back ({closed}, the hub {hub}); LB / RB / B reached DuelController {Acts() - acts0} times",
                        cup != null && id == "weekend" && kind == PadKind.Frame && startOk && legend.Contains("tabs") && tabsOk && rowsOk && closed && hub && Acts() == acts0 && acts1 == acts0);
                    yield return Clean();
                }

                // ---- M12. The stops no other row frames, at 1280x800: the Weekend Cup's "new face" and a cut line's tip (OneLineTip), the
                //      Back Alley chalkboard's late gate and the Midnight Open entry's late gate: each an item, framed, its tip shown ----------
                {
                    var said = new List<string>();
                    bool stopsOk = true;
                    if (Screen.width != 1280 || Screen.height != 800) { Screen.SetResolution(1280, 800, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(1.2f); }
                    string size = $"{Screen.width}x{Screen.height}";
                    IEnumerator Tip(string what, RectTransform? rt, Func<string?, bool> shows)
                    {
                        if (rt == null) { said.Add($"{what}: NOT FOUND"); stopsOk = false; yield break; }
                        // (No Hide here: the frame may already rest on it as the screen opened, its tip shown then; a Hide would leave
                        // it hidden with the pointer never moving again. Each tip is hidden after its own test.)
                        yield return k.Engage();
                        bool item = PadFocus.IsItem(rt);
                        yield return FrameOn(rt);
                        bool framed = PadFocus.Current == rt && PadFocus.DebugFrameRect != null;
                        yield return k.Until(() => shows(TermTooltip.Shown), 40);
                        string? shown = TermTooltip.Shown;
                        bool ok = item && framed && shows(shown);
                        stopsOk &= ok;
                        said.Add($"{what}: an item {item}, framed {framed}, its tip \"{Short(shown ?? "none")}\" ({ok})");
                        TermTooltip.Hide();
                    }
                    // The Weekend Cup's Enter tab, with a deck of yours whose title can't fit its seat's box (a copy of your deck, saved
                    // under a long name for this row and deleted after it): its cut line carries the whole title in a tip.
                    var copy = _library.Load(profile.Deck);
                    copy.Name = "Pad Check Deck With A Name Far Too Long For Its Box";
                    copy.Campaign = true;
                    copy.Notes.Remove("title");
                    copy.Notes.Remove("loaner");
                    _library.Save(copy);
                    var longDeck = _library.Clash(copy.Name) ?? copy.Name;
                    _weekendScreen.Open();
                    yield return Frames(3);
                    _weekendScreen.DebugPickTab(0);
                    _weekendScreen.DebugPickDeck(longDeck);
                    yield return Frames(4);
                    var wroot = _weekendScreen.DebugRoot;
                    var face = wroot.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "NewFace" && PadFocus.IsItem(r));
                    yield return Tip("Weekend \"new face\"", face, x => x == "New face");
                    // A cut line's tip (OneLineTip: no title, the whole text in its body), a stop of its own.
                    var cut = wroot.GetComponentsInChildren<TipOnHover>().Where(x => x.Title.Length == 0 && x.GetComponent<PadHoverStop>() != null)
                        .Select(x => (RectTransform)x.transform).FirstOrDefault(r => PadFocus.IsItem(r));
                    string picked = _weekendScreen.DebugDeck == longDeck ? "the long one" : "not the long one, " + _weekendScreen.DebugDeck;
                    said.Add($"(the deck picked: {picked})");
                    yield return Tip("Weekend cut line", cut, x => x != null);
                    yield return Clean();
                    _library.Delete(longDeck);
                    // The Back Alley open, every table cleared (as -firstlightcheck stages it), on the fixture's Saturday Morning: a new
                    // Midnight Open waits for Late, so the chalkboard and the entry dialog show the gate's line.
                    profile.AlleyOpen = true;
                    foreach (var table in _campaign.AlleyData.Tables) profile.AlleyTables[table.Id] = new AlleyTableState { Cleared = true };
                    _campaign.Save();
                    var gate = BracketScreen.NewEntryGate(_campaign, Brackets.MidnightKind);
                    yield return OpenHub();
                    _campaignScreen.DebugShowAlley(_campaignScreen.DebugChalkboard);
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return ReadStory();
                    var chalk = _campaignScreen.Root.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "SlotGate");
                    yield return Tip("the chalkboard's late gate", chalk, x => gate != null && x == gate);
                    _bracketScreen.ShowAlleyEntry(Brackets.MidnightKind);
                    yield return new WaitForSecondsRealtime(0.5f);
                    var entryRoot = transform.Find("BracketCanvas/Bracket/Entry");
                    var entryGate = entryRoot != null ? entryRoot.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "SlotGate") : null;
                    string entryId = Id();
                    yield return Tip($"the entry dialog's late gate (\"{entryId}\")", entryGate, x => gate != null && x == gate);
                    yield return Clean();
                    profile.AlleyOpen = false; // (the hub's main street again for the rows after: Open leaves the Alley's view without it)
                    _campaign.Save();
                    report($"M12. stops at {size}: {string.Join("; ", said)}; the gate \"{gate ?? "none"}\"", stopsOk && size == "1280x800" && gate != null);
                }

                // ---- M8. Stops: the calendar chip and the Weekend Cup's OPP. WINS show their tips on the frame -------------------------
                {
                    yield return OpenHub();
                    var chip = _campaignScreen.DebugDayChip;
                    string chipTitle = chip != null ? chip.DebugTip.Split(new[] { " | " }, StringSplitOptions.None)[0] : "";
                    bool chipItem = false, chipFramed = false;
                    string? chipShown = null;
                    if (chip != null)
                    {
                        yield return k.Engage();
                        chipItem = PadFocus.IsItem(chip.Box);
                        yield return FrameOn(chip.Box);
                        chipFramed = PadFocus.Current == chip.Box && PadFocus.DebugFrameRect != null;
                        yield return k.Until(() => TermTooltip.Shown == chipTitle, 40);
                        chipShown = TermTooltip.Shown;
                    }
                    yield return Clean();
                    // An entry (the Rounds tab, its standings' OPP. WINS).
                    var room = _campaign.CupDivisions().FirstOrDefault();
                    var entry = _campaign.CupEntry ?? (room != null ? _campaign.EnterCup(room, profile.Deck) : null);
                    _weekendScreen.Open();
                    yield return Frames(4);
                    yield return k.Engage();
                    var opp = _weekendScreen.DebugRoot.GetComponentsInChildren<TipOnHover>().FirstOrDefault(t => t.Title == "Opp. wins");
                    var oppRt = opp != null ? (RectTransform)opp.transform : null;
                    bool oppItem = oppRt != null && PadFocus.IsItem(oppRt);
                    yield return FrameOn(oppRt);
                    bool oppFramed = oppRt != null && PadFocus.Current == oppRt && PadFocus.DebugFrameRect != null;
                    yield return k.Until(() => TermTooltip.Shown == "Opp. wins", 40);
                    string? oppShown = TermTooltip.Shown;
                    report($"M8. stops: the calendar chip (shown {chip != null}) an item ({chipItem}), framed ({chipFramed}), its tip \"{chipShown ?? "none"}\" (want \"{chipTitle}\"); "
                           + $"the Weekend Cup entered ({entry != null}): OPP. WINS (found {opp != null}) an item ({oppItem}), framed ({oppFramed}), its tip \"{oppShown ?? "none"}\"",
                        chip != null && chipItem && chipFramed && chipTitle.Length > 0 && chipShown == chipTitle && entry != null && oppItem && oppFramed && oppShown == "Opp. wins");
                    TermTooltip.Hide();
                    yield return Clean();
                }

                // ---- M10. The Cursor style: the pad's B on the Weekend Cup is its Back (DuelController.ControllerBack), never the duel's
                //      prompt under it --------------------------------------------------------------------------------------------------
                {
                    PadSettings.Style = PadStyle.Cursor;
                    try
                    {
                        _weekendScreen.Open();
                        yield return new WaitForSecondsRealtime(0.3f);
                        string id = Id();
                        var kind = Kind();
                        bool open0 = _weekendScreen.IsOpen;
                        int acts0 = Acts();
                        yield return Press(GamepadButton.East);
                        yield return k.Until(() => !_weekendScreen.IsOpen, 20);
                        bool closed = !_weekendScreen.IsOpen, hub = _campaignScreen.IsOpen;
                        int acts = Acts() - acts0;
                        report($"M10. the Cursor style (the screen \"{id}\", {kind}): the Weekend Cup open ({open0}); the pad's B went to ControllerBack ({acts} time(s)) and was its Back: closed ({closed}), the hub ({hub})",
                            open0 && !PadFocus.Owns && acts == 1 && closed && hub);
                    }
                    finally
                    {
                        PadSettings.Style = PadStyle.Highlight;
                    }
                    yield return Clean();
                }

                // ---- M13. Buttons a screen has no use for (Y, View; LB / RB under a panel) are taken: none reaches DuelController's
                //      handlers (the duel's Skip, phase picker, terms, PageBy) on the hub, the hub under a panel, Kit's bus, the Weekend Cup --
                {
                    var seen = new List<string>();
                    bool none = true;
                    IEnumerator Try(string where, params GamepadButton[] buttons)
                    {
                        yield return k.Engage();
                        yield return Frames(2);
                        int a0 = Acts();
                        string id = Id();
                        foreach (var b in buttons) { yield return Press(b); yield return Frames(2); }
                        int reached = Acts() - a0;
                        none &= reached == 0;
                        seen.Add($"{where} (\"{id}\", {string.Join("/", buttons)}): {reached}");
                    }
                    yield return OpenHub();
                    yield return Try("the hub", GamepadButton.North, GamepadButton.Select);
                    _campaignScreen.DebugOpenLocker();
                    yield return Frames(4);
                    yield return Try("the hub under the Locker", GamepadButton.North, GamepadButton.Select, GamepadButton.LeftShoulder, GamepadButton.RightShoulder);
                    yield return Clean();
                    _campaignScreen.OpenRoad();
                    yield return Frames(4);
                    yield return Try("Kit's bus", GamepadButton.North, GamepadButton.Select);
                    yield return Clean();
                    _weekendScreen.Open();
                    yield return Frames(4);
                    yield return Try("the Weekend Cup", GamepadButton.North, GamepadButton.Select);
                    yield return Clean();
                    report($"M13. unused buttons taken (times they reached DuelController): {string.Join("; ", seen)}", none && seen.Count == 4);
                }

                // ---- M14. The Locker scrolled down, then drawn again on the same tab (a poster hung): its grid keeps its scroll ---------
                {
                    _campaignScreen.DebugLockerMats(false);
                    _campaignScreen.DebugCloseLocker();
                    yield return Clean();
                    yield return OpenHub();
                    yield return k.Engage();
                    _campaignScreen.DebugOpenLocker();
                    yield return k.Until(() => PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugLockerChosen, 40);
                    float s0 = _campaignScreen.DebugLockerScroll;
                    for (int i = 0; i < 4 && _campaignScreen.DebugLockerScroll > s0 - 0.01f; i++) yield return k.Move(GamepadButton.DpadDown);
                    // The frame up on the Posters tab (outside the grid): the frame's own scrolling can't bring the grid back after the
                    // redraw, only the Locker's kept scroll can.
                    yield return FrameOn(ButtonIn(_campaignScreen.DebugPanel, "Posters"));
                    float s1 = _campaignScreen.DebugLockerScroll;
                    bool onTab = LabelOf(PadFocus.Current) == "Posters";
                    var panel0 = _campaignScreen.DebugPanel;
                    _campaignScreen.DebugPickPoster("shop-bell"); // (its tile's click: the Locker drawn again on the Posters tab)
                    yield return Frames(3);
                    float s2 = _campaignScreen.DebugLockerScroll;
                    bool redrawn = _campaignScreen.DebugPanel != null && _campaignScreen.DebugPanel != panel0;
                    report($"M14. the Locker's grid scrolled {s0:0.00} -> {s1:0.00}; the frame on the Posters tab ({onTab}); drawn again on the same tab ({redrawn}), its scroll {s2:0.00}",
                        s0 >= 0 && s1 < s0 - 0.01f && onTab && redrawn && Mathf.Abs(s2 - s1) < 0.01f);
                    yield return Clean();
                }

                // ---- M15. The day's note over a panel: on top, its OK an item, A dismisses it; with Back rebound (to X), B dismisses the
                //      note first, then closes the panel ------------------------------------------------------------------------------
                {
                    yield return OpenHub();
                    yield return k.Engage();
                    _campaignScreen.DebugOpenLocker();
                    yield return Frames(4);
                    _campaignScreen.DebugShowDayNote("A pad check note: the day turned.");
                    yield return Frames(4);
                    var noteOk = _campaignScreen.DebugDayNoteOk;
                    bool item = noteOk != null && PadFocus.IsItem(noteOk);
                    yield return FrameOn(noteOk);
                    bool framed = noteOk != null && PadFocus.Current == noteOk;
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    bool byA = !_campaignScreen.DebugDayNoteShown, lockerKept = _campaignScreen.DebugPanel != null;
                    bool byB = false, lockerAfterB = false, lockerClosed = false;
                    int a0 = Acts();
                    ControllerBindings.Bind(PadAction.Back, "buttonWest");
                    try
                    {
                        _campaignScreen.DebugShowDayNote("Another pad check note.");
                        yield return Frames(4);
                        yield return k.Engage();
                        yield return Press(GamepadButton.West);
                        yield return Frames(3);
                        byB = !_campaignScreen.DebugDayNoteShown;
                        lockerAfterB = _campaignScreen.DebugPanel != null;
                        yield return Press(GamepadButton.West);
                        yield return k.Until(() => _campaignScreen.DebugPanel == null, 20);
                        lockerClosed = _campaignScreen.DebugPanel == null;
                    }
                    finally
                    {
                        ControllerBindings.Reset();
                    }
                    report($"M15. the day's note over the Locker: its OK an item ({item}), framed ({framed}); A dismissed it ({byA}), the Locker kept ({lockerKept}); "
                           + $"Back rebound to X: B dismissed the note ({byB}), the Locker kept ({lockerAfterB}); B again closed the Locker ({lockerClosed}); ControllerBack {Acts() - a0} times",
                        item && framed && byA && lockerKept && byB && lockerAfterB && lockerClosed && Acts() == a0);
                    yield return Clean();
                }

                // ---- M16 (JAK-60). The alley's old bell: Left of the chalkboard's row, Right the row again, A rings it ---------------------
                {
                    var alley = _campaign.AlleyData.Tables;
                    bool finale = profile.Seen.Contains(Story.FinaleEvent), alleyOpen = profile.AlleyOpen;
                    var tables = profile.AlleyTables.ToDictionary(t => t.Key, t => t.Value);
                    profile.AlleyOpen = true;
                    foreach (var t in alley) profile.AlleyTables[t.Id] = new AlleyTableState { Cleared = true };
                    profile.Seen.Add(Story.FinaleEvent);
                    if (ours == "m:bell") CampaignState.DebugSecretsMutant = "bellpad"; // (-secretscheck's name for the same rule)
                    try
                    {
                        yield return OpenHub();
                        _campaignScreen.DebugShowAlley(alley.Count + 1);
                        yield return Frames(4);
                        _campaignScreen.DebugScrollToBoard();
                        yield return Frames(2);
                        yield return FrameOn(_campaignScreen.DebugBoardRow);
                        bool onRow = PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugBoardRow;
                        yield return k.Move(GamepadButton.DpadLeft);
                        bool onBell = PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugBell;
                        float err = k.FrameError();
                        yield return k.Shot("bell");
                        int rings = _campaignScreen.DebugBellRings;
                        yield return Press(GamepadButton.South);
                        yield return Frames(3);
                        int rang = _campaignScreen.DebugBellRings - rings;
                        yield return Clean();
                        _campaign.PendingUnlocks.Clear();
                        _campaign.TakeQueuedStory();
                        yield return OpenHub();
                        _campaignScreen.DebugShowAlley(alley.Count + 1);
                        yield return Frames(4);
                        _campaignScreen.DebugScrollToBoard();
                        yield return Frames(2);
                        yield return FrameOn(_campaignScreen.DebugBell);
                        yield return k.Move(GamepadButton.DpadRight);
                        bool back = PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugBoardRow;
                        report($"M16. the alley's bell: from the chalkboard's row ({onRow}) Left frames it ({onBell}, off by {(err == float.MaxValue ? "no frame" : err.ToString("0.0"))} px); A rings it {rang} time; Right is the row again ({back})",
                            onRow && onBell && err <= 3f && rang == 1 && back);
                    }
                    finally
                    {
                        CampaignState.DebugSecretsMutant = "";
                        profile.AlleyOpen = alleyOpen;
                        profile.AlleyTables.Clear();
                        foreach (var t in tables) profile.AlleyTables[t.Key] = t.Value;
                        if (!finale) profile.Seen.Remove(Story.FinaleEvent);
                    }
                    yield return Clean();
                }

                // ---- F6 (JAK-116). From each header button Down lands on the next-up Duel; Down again reaches YOUR DECK's row, then the
                //      day strip; Up walks back to the header in the same steps -----------------------------------------------------
                {
                    yield return OpenHub();
                    yield return k.Engage();
                    var duel = _campaignScreen.DebugNextUpDuel;
                    var detailArea = _campaignScreen.DebugDetail;
                    var strip = _campaignScreen.DebugDayStrip;
                    var deckBox = _campaignScreen.DebugDeckBox;
                    var headers = _campaignScreen.DebugHeaderButtons();
                    float Y(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)).y;
                    bool InDetail(RectTransform? rt) => rt != null && rt.IsChildOf(detailArea);
                    bool OnDeckRow(RectTransform? rt) => rt != null && deckBox != null && InDetail(rt) && Mathf.Abs(Y(rt) - Y(deckBox)) <= 30 * (Screen.height / 1080f);
                    var downs = new List<string>();
                    bool allDown = headers.Count >= 3 && duel != null;
                    foreach (var h in headers)
                    {
                        yield return FrameOn(h);
                        bool on = PadFocus.Current == h;
                        yield return k.Move(GamepadButton.DpadDown);
                        bool landed = duel != null && PadFocus.Current == duel;
                        allDown &= on && landed;
                        downs.Add($"{LabelOf(h).Replace("\n", " ")}{(on ? "" : " (not framed)")} > {(landed ? "Duel" : Short(Key()))}");
                    }
                    // From the next-up Duel: Down to YOUR DECK's row (at most 12 presses), then once more to the day strip.
                    yield return FrameOn(duel);
                    int downSteps = 0;
                    bool stayedInDetail = true;
                    for (int i = 0; i < 12 && !OnDeckRow(PadFocus.Current); i++)
                    {
                        yield return k.Move(GamepadButton.DpadDown);
                        downSteps++;
                        stayedInDetail &= InDetail(PadFocus.Current);
                    }
                    bool deckRow = OnDeckRow(PadFocus.Current);
                    string deckKey = Key();
                    yield return k.Move(GamepadButton.DpadDown);
                    bool onStrip = strip != null && PadFocus.Current != null && PadFocus.Current.IsChildOf(strip);
                    string stripKey = Key();
                    // Up: back to YOUR DECK's row, then up the detail panel to the header.
                    yield return k.Move(GamepadButton.DpadUp);
                    bool backOnDeck = OnDeckRow(PadFocus.Current);
                    int upSteps = 0;
                    bool upInDetail = true;
                    for (int i = 0; i < 14 && !headers.Contains(PadFocus.Current!); i++)
                    {
                        if (!InDetail(PadFocus.Current)) upInDetail = false;
                        yield return k.Move(GamepadButton.DpadUp);
                        upSteps++;
                    }
                    bool atHeader = PadFocus.Current != null && headers.Contains(PadFocus.Current);
                    string headerKey = Key();
                    // (Left / Right inside the header walk its buttons: toward the middle.)
                    yield return k.Move(PadFocus.Current != null && PadFocus.Current.position.x > Screen.width / 2f ? GamepadButton.DpadLeft : GamepadButton.DpadRight);
                    bool walked = PadFocus.Current != null && headers.Contains(PadFocus.Current) && Key() != headerKey;
                    report($"F6. the campaign page: Down from the header's {headers.Count} buttons: {string.Join(", ", downs)} ({allDown}); from the Duel {downSteps} Down to YOUR DECK's row \"{Short(deckKey)}\" ({deckRow}, inside the detail {stayedInDetail}), "
                           + $"Down again to the day strip \"{Short(stripKey)}\" ({onStrip}); Up back on YOUR DECK's row ({backOnDeck}), {upSteps} Up to the header \"{Short(headerKey)}\" ({atHeader}, through the detail {upInDetail}); Left / Right in the header ({walked}, now \"{Short(Key())}\")",
                        allDown && deckRow && stayedInDetail && onStrip && backOnDeck && atHeader && upInDetail && upSteps >= 1 && upSteps <= downSteps + 3 && walked);
                    yield return Clean();
                }

                // ---- M9. Shots of M1, M2, M5 and M7 at 1920x1080 and 1280x800, each with the frame's rect on its item (row 4's rule) ----
                {
                    var errs = new List<string>();
                    bool all = true;
                    // (The Locker back on its Posters tab, which M2 left on Mats: the shots show the posters' grid.)
                    _campaignScreen.DebugLockerMats(false);
                    _campaignScreen.DebugCloseLocker();
                    yield return Clean();
                    try
                    {
                        foreach (var (w, h) in new[] { (1920, 1080), (1280, 800) })
                        {
                            Screen.SetResolution(w, h, FullScreenMode.Windowed);
                            yield return new WaitForSecondsRealtime(1.2f);
                            IEnumerator ShotOn(string name, Func<bool> on)
                            {
                                yield return k.Until(on, 40);
                                yield return new WaitForSecondsRealtime(0.35f);
                                float err = k.FrameError();
                                bool ok = on() && err <= 3f;
                                all &= ok;
                                errs.Add($"{name} {w}x{h}: {(ok ? "" : "OFF ")}{(err == float.MaxValue ? "no frame" : err.ToString("0.0"))} px on \"{Short(LabelOf(PadFocus.Current))}\"");
                                yield return k.Shot(name);
                            }
                            // M1: New game.
                            yield return OpenHub();
                            yield return k.Engage();
                            _campaignScreen.OpenNewGame();
                            yield return ShotOn("newgame", () => PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugNewGameFirst);
                            yield return Clean();
                            // M2: the Locker, from its button.
                            // (Opened as its button would, with nothing framed by the check: where the Locker itself starts.)
                            yield return OpenHub();
                            yield return k.Engage();
                            _campaignScreen.DebugOpenLocker();
                            yield return ShotOn("locker", () => PadFocus.Current != null && PadFocus.Current == _campaignScreen.DebugLockerChosen);
                            yield return Clean();
                            // M5: Kit's bus.
                            _campaignScreen.OpenRoad();
                            yield return Frames(4);
                            yield return k.Engage();
                            yield return ShotOn("road", () => Id() == "road" && LabelOf(PadFocus.Current) == "See tonight's offer"); // (RoadStart: the run's red button)
                            yield return Clean();
                            // M7: the Weekend Cup (entered by M8: its Rounds tab).
                            _weekendScreen.Open();
                            yield return Frames(4);
                            yield return k.Engage();
                            yield return ShotOn("weekend", () => Id() == "weekend" && LabelOf(PadFocus.Current).StartsWith("Duel:")); // (its start: the big Duel button)
                            yield return Clean();
                        }
                    }
                    finally
                    {
                        k.RestoreWindow();
                    }
                    yield return new WaitForSecondsRealtime(1.2f);
                    report($"M9. shots with the frame on its item: {string.Join("; ", errs)}", all && errs.Count == 8);
                }
            }
            finally
            {
                CampaignScreen.DebugPadMutant = "";
                WeekendScreen.DebugPadMutant = "";
                CampaignScreen.HoldRoadInvite = holdInvite;
                CampaignState.WeekdayOverride = weekday0;
                if (_weekendScreen.IsOpen) _weekendScreen.Close();
                _campaignScreen.HideRoad();
                if (File.Exists(backup) && !_campaign.DebugLoadSave(backup)) Debug.Log("pad check: the Campaign rows could not put the scratch save back");
            }
        }
    }
}
#endif

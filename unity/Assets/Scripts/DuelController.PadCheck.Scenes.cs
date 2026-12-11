#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine.Campaign;
using Ygo.Engine.Replays;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s Scenes rows S1 to S11 (JAK-77, C4c Part 1; docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.10.4, E.10.7): the
    /// coin toss won and lost, Free Duel, Gus's lessons, the first-duel offer and a lesson's result, the scout report on its own
    /// (from the campaign page and the Weekend Cup), B on the versus page and the guests (the scouting panel first), Tag Duel setup,
    /// Replays (LB/RB paging, the keyboard on its code field) and "Preparing the lesson…", with shots at 1280x800 and 1920x1080.
    /// In the Highlight style with the check's test gamepad; no card pictures (the run's empty art folder). `-padrows scenes` runs
    /// only these (and row 99); `-padmutant s:&lt;name&gt;` switches one Part 1 behaviour off (CampaignScenes.DebugPadMutant).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The Scenes mutants (`-padmutant`), and the row each must fail.</summary>
        private static readonly (string name, string row)[] PadScenesMutantNames =
        {
            ("s:toss", "S1, S2"), ("s:free", "S3"), ("s:lessons", "S4"), ("s:offer", "S5"), ("s:scout", "S6"), ("s:back", "S7"),
            ("s:tag", "S8"), ("s:replays", "S9"), ("s:prep", "S10"), ("s:keys", "S12"),
        };

        partial void PadRowsScenes(PadEditorKit k, ref IEnumerator? rows) => rows = PadScenesRows(k);

        private IEnumerator PadScenesRows(PadEditorKit k)
        {
            var report = k.Report;
            var mutant = PadMutantArg;
            CampaignScenes.DebugPadMutant = mutant.StartsWith("s:", StringComparison.Ordinal) ? mutant : "";
            if (PadScenesMutantNames.Any(m => m.name == mutant))
                Debug.Log($"pad check: MUTANT \"{mutant}\" (one Scenes behaviour off for this run: row {PadScenesMutantNames.First(m => m.name == mutant).row} must fail)");
            IEnumerator Frames(int n) => k.Frames(n);
            IEnumerator Press(GamepadButton b)
            {
                k.State(new GamepadState().WithButton(b));
                yield return k.Frames(1);
                k.State(new GamepadState());
                yield return k.Frames(2);
            }
            IEnumerator FrameOn(RectTransform? rt)
            {
                yield return k.Engage();
                if (rt == null) yield break;
                PadFocus.FocusOn(rt);
                yield return k.Until(() => PadFocus.Current == rt, 15);
                yield return k.Frames(1);
            }
            string Id() => PadFocus.DebugScreenId;
            PadKind Kind() => PadFocus.DebugScreenKind;
            // The focused item's key without its zone's prefix ("scenes:Duel!@..." reads "Duel!@...", as row 24's Bare does).
            string Key()
            {
                var key = PadFocus.DebugCurrentKey;
                int at = key.IndexOf(':');
                return at >= 0 && at < key.IndexOf('@') ? key.Substring(at + 1) : key;
            }
            string Legend() => ControllerSupport.DebugLegend;
            string Short(string s) => s.Length > 70 ? s.Substring(0, 70) + "..." : s;
            // The real way B, LB/RB or Y could fall through: DuelController's pad handlers (each counts in _padActs).
            int Acts() => _padActs;
            IEnumerator Clean()
            {
                if (PadKeyboard.Current is PadKeyboard kb) kb.Cancel();
                if (Picker.AnyOpen) Picker.Close();
                if (_scenes.IsOpen) _scenes.Close();
                if (_tagSetup.IsOpen) _tagSetup.Close();
                _browserFromMenu = false;
                if (_browser.IsOpen) _browser.Close();
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
                if (_menu.IsOpen) _menu.Close();
                lock (_pendingLock) _lessonWanted = null;
                HideLessonPrep();
                k.State(new GamepadState());
                yield return Frames(3);
                PadFocus.DebugReset();
                yield return Frames(2);
            }
            // The won toss with a tip, its buttons drawn (after the coin's flight).
            IEnumerator WonToss(string hint, Action<bool> done)
            {
                _scenes.ShowCoinToss("You", "Rival", youWin: true, themFirst: false, hint: hint, done: done);
                yield return k.Until(() => _scenes.Buttons.ContainsKey("Go second"), 400);
                yield return Frames(4);
                yield return k.Engage();
                yield return Frames(3);
            }

            PadSettings.Style = PadStyle.Highlight;
            yield return PadEnsureCampaign();
            var profile = _campaign.Profile!;
            var deck = _allDecks.FirstOrDefault() ?? "";
            var cupScreenWas = ShowCupScreen;
            var replayFiles = new List<string>();
            try
            {
                yield return Clean();

                // ---- S1. A won toss: scenes:toss, the frame on the tipped side's button (else Go first), Right moves, B does nothing,
                //      A chooses once ------------------------------------------------------------------------------------------------
                {
                    int chosen = 0;
                    bool? first = null;
                    // The tip names going second: the frame starts there (the red button).
                    yield return WonToss("Gus: go second against this deck.", f => { chosen++; first = f; });
                    string idSecond = Id(), keySecond = Key();
                    yield return Clean();
                    // No tip: Go first.
                    yield return WonToss("", f => { chosen++; first = f; });
                    string keyNone = Key();
                    yield return Clean();
                    // The tip names going first: Go first, Right to Go second, B nothing, A chooses (once).
                    yield return WonToss("Gus: go first against this deck.", f => { chosen++; first = f; });
                    string id = Id(), start = Key(), legend = Legend();
                    var kind = Kind();
                    yield return k.Move(GamepadButton.DpadRight);
                    string moved = Key();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(3);
                    bool bNothing = _scenes.IsOpen && chosen == 0 && Acts() == acts0;
                    yield return Press(GamepadButton.South);
                    yield return Frames(6);
                    report($"S1. a won toss: \"{id}\" ({kind}), the frame on \"{start}\" (tip go first), \"{keySecond}\" (tip go second, \"{idSecond}\"), \"{keyNone}\" (no tip); Right: \"{moved}\"; B did nothing ({bNothing}); A chose {chosen} time(s) (go first {first}); hints \"{Short(legend)}\"",
                        id == "scenes:toss" && kind == PadKind.Frame && start.StartsWith("Go first") && idSecond == "scenes:toss" && keySecond.StartsWith("Go second")
                        && keyNone.StartsWith("Go first") && moved.StartsWith("Go second") && bNothing && chosen == 1 && first == false && legend.Contains("choose"));
                    yield return Clean();
                }

                // ---- S2. A lost toss: the frame on Continue, A continues before the 2.5 s auto-continue, the duel starts once --------------
                {
                    int chosen = 0;
                    float shownAt = -1, chosenAt = -1;
                    _scenes.ShowCoinToss("You", "Rival", youWin: false, themFirst: true, hint: "", done: _ => { chosen++; chosenAt = Time.realtimeSinceStartup; });
                    yield return k.Until(() => _scenes.Buttons.ContainsKey("Continue"), 400);
                    shownAt = Time.realtimeSinceStartup;
                    yield return Frames(2);
                    yield return k.Engage();
                    yield return Frames(2);
                    string id = Id(), key = Key(), legend = Legend();
                    var kind = Kind();
                    yield return Press(GamepadButton.South);
                    yield return Frames(4);
                    float took = chosenAt >= 0 ? chosenAt - shownAt : -1;
                    yield return new WaitForSecondsRealtime(3f); // past the auto-continue: it must not start the duel again
                    report($"S2. a lost toss: \"{id}\" ({kind}), the frame on \"{key}\"; A continued {took:0.00} s after Continue showed; the duel started {chosen} time(s) (after the auto-continue's moment); hints \"{Short(legend)}\"",
                        id == "scenes:toss" && kind == PadKind.Frame && key.StartsWith("Continue") && took >= 0 && took < 2.4f && chosen == 1 && legend.Contains("continue"));
                    yield return Clean();
                }

                // ---- S3. Free Duel: start on Duel! (or Watch), a duelist box opens its Picker and the frame comes back to it by key after
                //      the redraw, Y is Random opponent, B is Back (to the menu); none of them reaches DuelController's pad handlers ---------
                {
                    ShowFreeDuel();
                    yield return Frames(4);
                    PadFocus.DebugReset();
                    yield return Frames(2);
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), start = Key(), legend = Legend();
                    var kind = Kind();
                    var box = _scenes.DebugFreeBox("duelist1");
                    yield return FrameOn(box);
                    string before = Key();
                    bool onBox = box != null && PadFocus.Current == box;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => Picker.AnyOpen, 15);
                    bool picker = Picker.AnyOpen && Id() == "picker";
                    yield return Press(GamepadButton.South); // the Picker's row under its cursor: chosen, the screen redrawn
                    yield return k.Until(() => !Picker.AnyOpen, 15);
                    yield return Frames(6);
                    yield return k.Until(() => PadFocus.Current != null, 30);
                    string after = Key(), idAfter = Id();
                    int seed0 = seed, acts0 = Acts();
                    yield return Press(GamepadButton.North);
                    yield return Frames(4);
                    bool random = seed > seed0 && Id() == "scenes:free";
                    int actsY = Acts() - acts0;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool back = _menu.IsOpen && !_scenes.IsOpen;
                    int acts = Acts() - acts0;
                    report($"S3. Free Duel: \"{id}\" ({kind}), the frame on \"{start}\"; on the duelist box \"{before}\" ({onBox}) A opened its Picker ({picker}); chosen, \"{idAfter}\" with the frame on \"{after}\"; Y random ({random}); B back to the menu ({back}); the pad handlers ran {actsY} / {acts} time(s); hints \"{Short(legend)}\"",
                        id == "scenes:free" && kind == PadKind.Frame && (start.StartsWith("Duel!") || start.StartsWith("Watch")) && onBox && picker && idAfter == "scenes:free"
                        && after == before && random && actsY == 0 && back && acts == 0 && legend.Contains("random"));
                    yield return Clean();
                }

                // ---- S4. Gus's lessons: start on the next-up lesson (its red button); B is Back (to the campaign page) --------------------
                {
                    var list = new[] { ChainLessons.FirstDuel }.Concat(ChainLessons.All).ToList();
                    string expect = "";
                    int numbered = 0;
                    foreach (var lesson in list)
                    {
                        bool firstDuel = lesson == ChainLessons.FirstDuel;
                        if (!firstDuel) numbered++;
                        if (profile.Seen.Contains(lesson.SeenKey)) continue;
                        expect = firstDuel ? "First duel" : $"Lesson {numbered}";
                        break;
                    }
                    ShowLessons();
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), start = Key(), legend = Legend();
                    var kind = Kind();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool back = _campaignScreen.IsOpen && !_scenes.IsOpen;
                    int acts = Acts() - acts0;
                    report($"S4. the lessons: \"{id}\" ({kind}), the frame on \"{start}\" (next up \"{expect}\"); B back to the campaign page ({back}); the pad handlers ran {acts} time(s); hints \"{Short(legend)}\"",
                        id == "scenes:lessons" && kind == PadKind.Frame && expect.Length > 0 && start.StartsWith(expect) && back && acts == 0 && legend.Contains("back"));
                    yield return Clean();
                }

                // ---- S5. The first-duel offer (start on Practice duel, B does nothing) and a lesson's result (start on its red button:
                //      Next lesson when passed, Try again when not; B is "Lessons") ---------------------------------------------------------
                {
                    int practice = 0, skip = 0, again = 0, next = 0, lessons = 0;
                    _scenes.ShowFirstDuelOffer(() => practice++, () => skip++);
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(3);
                    string idOffer = Id(), keyOffer = Key(), legendOffer = Legend();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool offerStays = _scenes.IsOpen && practice == 0 && skip == 0 && Acts() == acts0;
                    var lesson = ChainLessons.All[0];
                    _scenes.ShowLessonResult(lesson, true, "S5: passed.", () => again++, () => next++, () => lessons++);
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(3);
                    string idPassed = Id(), keyPassed = Key();
                    _scenes.ShowLessonResult(lesson, false, "S5: not quite.", () => again++, null, () => lessons++);
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(3);
                    string idFailed = Id(), keyFailed = Key(), legendResult = Legend();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool back = lessons == 1 && again == 0 && next == 0 && !_scenes.IsOpen;
                    int acts = Acts() - acts0;
                    report($"S5. the first-duel offer: \"{idOffer}\", the frame on \"{keyOffer}\", B did nothing ({offerStays}); a lesson's result: \"{idPassed}\" on \"{keyPassed}\" (passed), \"{idFailed}\" on \"{keyFailed}\" (not passed), B ran Lessons ({back}); the pad handlers ran {acts} time(s); hints \"{Short(legendOffer)}\" / \"{Short(legendResult)}\"",
                        idOffer == "scenes:offer" && keyOffer.StartsWith("Practice duel") && offerStays && idPassed == "scenes:lessonresult" && keyPassed.StartsWith("Next lesson")
                        && idFailed == "scenes:lessonresult" && keyFailed.StartsWith("Try again") && back && acts == 0 && legendResult.Contains("lessons"));
                    yield return Clean();
                }

                // ---- S6. The scout report on its own, from the campaign page and from the Weekend Cup: scenes:scout, the frame on Close,
                //      B closes it (its back runs) ---------------------------------------------------------------------------------------
                {
                    // From the campaign page (as its Scout click does: DuelController's ScoutClicked).
                    _campaignScreen.Close();
                    _scenes.ShowScoutReport(Scouts(("S6 Rival", deck)), () => _campaignScreen.Open());
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(3);
                    string idPage = Id(), keyPage = Key(), legend = Legend();
                    var kindPage = Kind();
                    bool onClosePage = PadFocus.Current != null && PadFocus.Current == _scenes.DebugScoutClose;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool closedPage = !_scenes.IsOpen && _campaignScreen.IsOpen;
                    yield return Clean();
                    // From the Weekend Cup (DuelController.Weekend's ShowCupScout; its way back stood in for, counted).
                    int cup = 0;
                    ShowCupScreen = () => cup++;
                    ShowCupScout(new BracketEntrant { Character = "old-gus", Deck = deck });
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(3);
                    string idCup = Id(), keyCup = Key();
                    bool onCloseCup = PadFocus.Current != null && PadFocus.Current == _scenes.DebugScoutClose;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool closedCup = !_scenes.IsOpen && cup == 1;
                    ShowCupScreen = cupScreenWas;
                    int acts = Acts() - acts0;
                    report($"S6. the scout report from the campaign page: \"{idPage}\" ({kindPage}), the frame on \"{keyPage}\" (Close {onClosePage}), B closed it back to the page ({closedPage}); from the Weekend Cup: \"{idCup}\" on \"{keyCup}\" (Close {onCloseCup}), B closed it back to the cup ({closedCup}); the pad handlers ran {acts} time(s); hints \"{Short(legend)}\"",
                        idPage == "scenes:scout" && kindPage == PadKind.Frame && onClosePage && closedPage && idCup == "scenes:scout" && onCloseCup && closedCup && acts == 0 && legend.Contains("close"));
                    yield return Clean();
                }

                // ---- S7. The versus page: B closes the scouting panel, then B is Back; the guests the same; B never reaches the duel's
                //      prompt under the screen (DuelController.ControllerBack never runs) ----------------------------------------------
                {
                    int started = 0, backed = 0, guestsBack = 0;
                    var you = new CampaignScenes.Side { Name = "You", Deck = "S7 deck" };
                    var them = new CampaignScenes.Side { Name = "S7 Rival", Deck = "Their deck" };
                    _scenes.ShowVersus("S7 Circuit", "Match 1", you, them, () => started++, () => backed++, scouts: Scouts(("S7 Rival", deck)));
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(2);
                    if (_scenes.Buttons.TryGetValue("Scout", out var scout)) scout();
                    yield return Frames(4);
                    bool scoutingUp = _scenes.ScoutingOpen;
                    string idVersus = Id();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool scoutingClosed = !_scenes.ScoutingOpen && _scenes.IsOpen && backed == 0;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool versusBack = backed == 1 && started == 0 && !_scenes.IsOpen;
                    yield return Clean();
                    var guests = new List<CampaignScenes.GuestRow> { new CampaignScenes.GuestRow { Id = "s7", Name = "S7 Guest", Blurb = "A guest for row S7.", Unlocked = true, HasTag = false } };
                    _scenes.ShowGuests(guests, _ => { }, _ => { }, () => guestsBack++, scout: _ => _scenes.ShowScoutReport(Scouts(("S7 Guest", deck)), () => { }, over: true));
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(2);
                    if (_scenes.Buttons.TryGetValue("Scout:s7", out var look)) look();
                    yield return Frames(4);
                    bool guestScouting = _scenes.ScoutingOpen;
                    string idGuests = Id();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool guestScoutingClosed = !_scenes.ScoutingOpen && _scenes.IsOpen && guestsBack == 0;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool guestBack = guestsBack == 1 && !_scenes.IsOpen;
                    int acts = Acts() - acts0;
                    report($"S7. the versus page (\"{idVersus}\", scouting up {scoutingUp}): B closed the scouting ({scoutingClosed}), then B was Back ({versusBack}); the guests (\"{idGuests}\", scouting up {guestScouting}): B closed it ({guestScoutingClosed}), then Back ({guestBack}); ControllerBack (and with it the duel's prompt) ran {acts} time(s)",
                        idVersus == "scenes:versus" && scoutingUp && scoutingClosed && versusBack && idGuests == "scenes:guests" && guestScouting && guestScoutingClosed && guestBack && acts == 0);
                    yield return Clean();
                }

                // ---- S8. Tag Duel setup: tagsetup, start on Start Tag Duel, the eight boxes reached by the d-pad, a Picker gives the frame
                //      back to its box after the redraw, Y random, B back (to the menu) ------------------------------------------------
                {
                    _tagSetup.Open();
                    yield return Frames(4);
                    PadFocus.DebugReset();
                    yield return Frames(2);
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), start = Key(), legend = Legend();
                    var kind = Kind();
                    bool onStart = PadFocus.Current != null && PadFocus.Current == _tagSetup.DebugStartButton;
                    int boxesItems = Enumerable.Range(0, 8).Count(i => _tagSetup.DebugBox(i / 2, i % 2 == 1) is RectTransform b && PadFocus.IsItem(b));
                    string? None(RectTransform _) => null;
                    yield return k.Tour("tagsetup", _tagSetup.DebugRoot!, false, None);
                    string tourLine = k.TourLine;
                    bool tourOk = k.TourOk;
                    var deckBox = _tagSetup.DebugBox(1, true);
                    yield return FrameOn(deckBox);
                    string before = Key();
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => Picker.AnyOpen, 15);
                    bool picker = Picker.AnyOpen && Id() == "picker";
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => !Picker.AnyOpen, 15);
                    yield return Frames(6);
                    yield return k.Until(() => PadFocus.Current != null, 30);
                    string after = Key();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.North);
                    yield return Frames(4);
                    bool stillUp = _tagSetup.IsOpen && Id() == "tagsetup";
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool back = !_tagSetup.IsOpen && _menu.IsOpen;
                    int acts = Acts() - acts0;
                    report($"S8. Tag Duel setup: \"{id}\" ({kind}), the frame on \"{start}\" ({onStart}); {boxesItems} of 8 boxes are items; tour: {tourLine}; the deck box \"{before}\": A opened its Picker ({picker}), chosen, the frame on \"{after}\"; Y kept the screen ({stillUp}); B back to the menu ({back}); the pad handlers ran {acts} time(s); hints \"{Short(legend)}\"",
                        id == "tagsetup" && kind == PadKind.Frame && onStart && start.StartsWith("Start Tag Duel") && boxesItems == 8 && tourOk && picker && after == before && stillUp && back && acts == 0
                        && legend.Contains("random"));
                    yield return Clean();
                }

                // Replays for S9 and S11: twelve on the run's scratch save, dated ahead so the newest is "S9 Newest" (two pages at least).
                for (int i = 0; i < 12; i++)
                {
                    var r = new Replay
                    {
                        Names = new[] { i == 0 ? "S9 Newest" : $"S9 Player {i}", "S9 Rival" },
                        Characters = new[] { "you", "old-gus" },
                        DeckNames = new[] { "s9-deck", "s9-rival" },
                        Date = DateTime.Now.AddDays(1).AddMinutes(-i),
                    };
                    replayFiles.Add(_replays.Save(r));
                }

                // ---- S9. Replays: replays (Frame), start on the newest replay's Watch, RB pages (and the duel's prompt is not paged), A on
                //      the code field opens the keyboard, B closes it then the list --------------------------------------------------
                {
                    _browser.Open();
                    yield return new WaitForSecondsRealtime(0.5f);
                    PadFocus.DebugReset();
                    yield return Frames(2);
                    yield return k.Engage();
                    yield return Frames(3);
                    string id = Id(), start = Key(), legend = Legend();
                    var kind = Kind();
                    bool onNewest = PadFocus.Current != null && PadFocus.Current == _browser.DebugFirstWatch && _browser.DebugPage == 0;
                    int acts0 = Acts();
                    yield return Press(GamepadButton.RightShoulder);
                    yield return Frames(4);
                    int pageRb = _browser.DebugPage;
                    bool framed = PadFocus.Current != null;
                    yield return Press(GamepadButton.LeftShoulder);
                    yield return Frames(4);
                    int pageLb = _browser.DebugPage;
                    int actsPage = Acts() - acts0;
                    yield return FrameOn(_browser.DebugCodeField);
                    bool onCode = PadFocus.Current == _browser.DebugCodeField;
                    yield return Press(GamepadButton.South);
                    yield return k.Until(() => PadKeyboard.IsOpen, 10);
                    bool keyboard = PadKeyboard.IsOpen && Id() == "keyboard";
                    yield return Press(GamepadButton.East);
                    yield return k.Until(() => !PadKeyboard.IsOpen, 10);
                    yield return Frames(3);
                    string idBack = Id();
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool closed = !_browser.IsOpen;
                    int acts = Acts() - acts0;
                    report($"S9. Replays: \"{id}\" ({kind}), the frame on \"{start}\" (the newest's Watch {onNewest}); RB to page {pageRb + 1} (framed {framed}), LB to page {pageLb + 1}, the pad's page handler ran {actsPage} time(s); A on the code field ({onCode}) opened the keyboard ({keyboard}); B closed it (\"{idBack}\"), B again closed the list ({closed}); the pad handlers ran {acts} time(s); hints \"{Short(legend)}\"",
                        id == "replays" && kind == PadKind.Frame && onNewest && pageRb == 1 && framed && pageLb == 0 && actsPage == 0 && onCode && keyboard && idBack == "replays" && closed && acts == 0
                        && legend.Contains("page"));
                    yield return Clean();
                }

                // ---- S10. "Preparing the lesson…": lessonprep (Own), hint "B cancel", A does nothing, B cancels (as Esc does) ------------
                {
                    ShowLessonPrep("S10: preparing a lesson for the check.", -1);
                    lock (_pendingLock) _lessonWanted = "check:s10"; // (a lesson asked for: what LessonPreparing reads)
                    yield return Frames(4);
                    yield return Press(GamepadButton.DpadUp); // (the pad drives the Own screen from now)
                    yield return Frames(3);
                    string id = Id(), legend = Legend();
                    var kind = Kind();
                    int acts0 = Acts();
                    yield return Press(GamepadButton.South);
                    yield return Frames(3);
                    bool aNothing = DebugLessonPrep.shown && _lessonWanted != null;
                    yield return Press(GamepadButton.East);
                    yield return Frames(4);
                    bool cancelled = !DebugLessonPrep.shown && _lessonWanted == null;
                    int acts = Acts() - acts0;
                    report($"S10. Preparing the lesson: \"{id}\" ({kind}), hints \"{legend}\"; A did nothing ({aNothing}); B cancelled it ({cancelled}); the pad handlers ran {acts} time(s)",
                        id == "lessonprep" && kind == PadKind.Own && legend.Contains("cancel") && aNothing && cancelled && acts == 0);
                    if (_recipeBook.IsOpen) _recipeBook.Close();
                    yield return Clean();
                }

                // ---- S12. Buttons a scene has no use for are taken: LB, RB, Y, View and R3 on the toss (between a match's games they'd page
                //      the duel's prompt, open its phase bar or Skip to my turn), LB, RB, View and R3 on Tag setup, Y, View and R3 on Replays;
                //      DuelController's pad handlers never run and each screen stays as it was -------------------------------------------
                {
                    IEnumerator PressAll(params GamepadButton[] buttons)
                    {
                        foreach (var b in buttons) { yield return Press(b); yield return Frames(2); }
                    }
                    int chosen = 0;
                    yield return WonToss("", _ => chosen++);
                    string idToss = Id(), keyToss = Key();
                    int acts0 = Acts();
                    yield return PressAll(GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.North, GamepadButton.Select, GamepadButton.RightStick);
                    int actsToss = Acts() - acts0;
                    bool tossSame = _scenes.IsOpen && chosen == 0 && Id() == "scenes:toss" && Key() == keyToss;
                    yield return Clean();
                    _tagSetup.Open();
                    yield return Frames(4);
                    yield return k.Engage();
                    yield return Frames(2);
                    string idTag = Id();
                    int acts1 = Acts();
                    yield return PressAll(GamepadButton.LeftShoulder, GamepadButton.RightShoulder, GamepadButton.Select, GamepadButton.RightStick);
                    int actsTag = Acts() - acts1;
                    bool tagSame = _tagSetup.IsOpen && Id() == "tagsetup";
                    yield return Clean();
                    _browser.Open();
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return k.Engage();
                    yield return Frames(2);
                    string idReplays = Id();
                    int page = _browser.DebugPage, acts2 = Acts();
                    yield return PressAll(GamepadButton.North, GamepadButton.Select, GamepadButton.RightStick);
                    int actsReplays = Acts() - acts2;
                    bool replaysSame = _browser.IsOpen && _browser.DebugPage == page && Id() == "replays";
                    report($"S12. unused buttons taken: the toss (\"{idToss}\") after LB, RB, Y, View, R3 the same ({tossSame}), DuelController's handlers ran {actsToss} time(s); Tag setup (\"{idTag}\") after LB, RB, View, R3 the same ({tagSame}), {actsTag}; Replays (\"{idReplays}\") after Y, View, R3 the same ({replaysSame}), {actsReplays}",
                        idToss == "scenes:toss" && tossSame && actsToss == 0 && idTag == "tagsetup" && tagSame && actsTag == 0 && idReplays == "replays" && replaysSame && actsReplays == 0);
                    yield return Clean();
                }

                // ---- S11. Shots of the toss, Free Duel, the lessons, Tag setup and Replays at 1280x800 and 1920x1080, each with the frame
                //      on its start item (the frame's rect on the item's grown by its border, row 4's rule) ------------------------------
                {
                    var notes = new List<string>();
                    bool allOk = true;
                    // The frame where the screen itself starts it (no FocusOn here): a fresh focus (Clean), the pad taking over.
                    IEnumerator Shoot(string name, Func<RectTransform?> start)
                    {
                        yield return k.Engage();
                        var rt = start();
                        yield return k.Until(() => rt != null && PadFocus.Current == rt, 30);
                        yield return new WaitForSecondsRealtime(0.4f); // (the frame's slide over)
                        float err = k.FrameError();
                        bool ok = rt != null && PadFocus.Current == rt && err <= 1f;
                        allOk &= ok;
                        notes.Add($"{name} {Screen.width}x{Screen.height} {(ok ? "ok" : "OFF")} ({(err == float.MaxValue ? "no frame" : err.ToString("0.0") + " px")})");
                        yield return k.Shot(name);
                    }
                    foreach (var (w, h) in new[] { (1280, 800), (1920, 1080) })
                    {
                        if (Screen.width != w || Screen.height != h) { Screen.SetResolution(w, h, FullScreenMode.Windowed); yield return new WaitForSecondsRealtime(1.2f); }
                        yield return WonToss("Gus: go second against this deck.", _ => { });
                        yield return Shoot("toss", () => _scenes.DebugButton("Go second"));
                        yield return Clean();
                        ShowFreeDuel();
                        yield return Frames(4);
                        yield return Shoot("free", () => _scenes.DebugButton("Duel!") ?? _scenes.DebugButton("Watch"));
                        yield return Clean();
                        ShowLessons();
                        yield return Frames(4);
                        yield return Shoot("lessons", () => _scenes.DebugButton("First duel"));
                        yield return Clean();
                        _tagSetup.Open();
                        yield return Frames(4);
                        yield return Shoot("tagsetup", () => _tagSetup.DebugStartButton);
                        yield return Clean();
                        _browser.Open();
                        yield return new WaitForSecondsRealtime(0.5f);
                        yield return Shoot("replays", () => _browser.DebugFirstWatch);
                        yield return Clean();
                    }
                    k.RestoreWindow();
                    yield return new WaitForSecondsRealtime(1.2f);
                    report($"S11. shots with the frame on each screen's start: {string.Join("; ", notes)}", allOk && notes.Count == 10);
                    yield return Clean();
                }
            }
            finally
            {
                CampaignScenes.DebugPadMutant = "";
                ShowCupScreen = cupScreenWas;
                foreach (var file in replayFiles)
                    try { if (File.Exists(file)) File.Delete(file); } catch (IOException) { }
            }
        }
    }
}
#endif

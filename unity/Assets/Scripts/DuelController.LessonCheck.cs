using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Replays;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The campaign check's Replay Lesson rows (JAK-49, docs/dev/RECIPES-LESSON-SPEC-2026-11-29.md section 4): (a) no frame
    /// over 150 ms from Watch to the key turn on screen, cached; (b) a cached lesson starts in under 3 s; (c) the overlay is up
    /// while it's prepared; (d) no Rematch in a lesson or a Replays-browser replay, and its handler starts nothing; (e) Back
    /// to Recipe Book shows and takes a click at its centre with the card detail column out; (f) Esc closes what's open, then
    /// leaves to the same recipe, nothing watched; Esc while preparing cancels; (g) at the replay's end, Back to Recipe Book
    /// and Watch again; (h) the ☰ menu offers the way back first; (i) a book opened from the shop goes back to the shop.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>One Watch, timed: how long until the key turn was on screen, the longest frame, and whether the overlay showed.</summary>
        private sealed class LessonTiming
        {
            public float Seconds, WorstMs, Started;
            public int Frames;
            public bool OverlaySeen, Done;
            public readonly List<string> Lines = new List<string>();
            /// <summary>Frames over 100 ms: how long, and what was under way ("making", "jump", "shown").</summary>
            public readonly List<string> Spikes = new List<string>();
            public string SpikeText => Spikes.Count == 0 ? "none over 100 ms" : string.Join(", ", Spikes);
        }

        /// <summary>Watch (as <paramref name="watch"/> does), then every frame until the lesson is on screen at its key turn.</summary>
        private IEnumerator TimeLesson(Action watch, LessonTiming t, float timeout, Func<string, IEnumerator>? shotWhilePreparing = null)
        {
            float start = Time.realtimeSinceStartup, last = start;
            t.Started = start;
            watch();
            bool shot = shotWhilePreparing == null;
            void Look()
            {
                var (shown, line) = DebugLessonPrep;
                if (!shown) return;
                t.OverlaySeen = true;
                if (!t.Lines.Contains(line)) t.Lines.Add(line);
            }
            Look();
            while ((LessonPreparing || !LessonShowing) && Time.realtimeSinceStartup < start + timeout)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                t.WorstMs = Mathf.Max(t.WorstMs, (now - last) * 1000);
                if (now - last > 0.1f) t.Spikes.Add($"{(now - last) * 1000:0} ms at frame {t.Frames + 1} ({(_lessonWanted != null ? "making" : _jumpTurn > 0 ? "jump" : "shown")})");
                t.Frames++;
                Look();
                if (!shot && now - start > 1.5f && DebugLessonPrep.shown)
                {
                    shot = true;
                    yield return shotWhilePreparing!("lesson-preparing");
                    now = Time.realtimeSinceStartup; // (the shot's frame isn't the lesson's)
                }
                last = now;
            }
            t.Seconds = Time.realtimeSinceStartup - start;
            t.Done = !LessonPreparing && LessonShowing;
        }

        /// <summary>Check log lines in ASCII: the menus' marks and dots spelled out.</summary>
        private static string Ascii(string text)
        {
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (var ch in text)
                sb.Append(ch switch { '\u2713' => "*", '\u00B7' => "-", '\u2026' => "...", '\u2014' => "-", _ => ch < 128 ? ch.ToString() : "?" });
            return sb.ToString();
        }

        private static readonly List<RaycastResult> LessonHits = new List<RaycastResult>();

        /// <summary>Whether a raycast at a screen point lands first on <paramref name="target"/> (or its children).</summary>
        private static bool HitsFirst(Vector2 at, Transform? target)
        {
            var events = EventSystem.current;
            if (events == null || target == null) return false;
            LessonHits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = at }, LessonHits);
            return LessonHits.Count > 0 && LessonHits[0].gameObject.transform.IsChildOf(target);
        }

        private static Vector2 ScreenCentre(RectTransform rt) =>
            RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));

        private IEnumerator LessonCheckRows(Action<string, bool> Report, Func<string, IEnumerator> Shot, Recipe recipe, LessonTiming first)
        {
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
#if ENABLE_INPUT_SYSTEM
            var keys = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("LessonCheckKeys");
            keys.MakeCurrent();
            IEnumerator Esc()
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));
                yield return Frames(2);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return Frames(3);
            }
            IEnumerator Key(UnityEngine.InputSystem.Key key)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                yield return Frames(2);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return Frames(3);
            }
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("LessonCheckMouse");
            void Put(Vector2 at, bool down = false) => UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,
                new UnityEngine.InputSystem.LowLevel.MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down));
            IEnumerator Click(Vector2 at)
            {
                Put(at);
                yield return Frames(2);
                Put(at, true);
                yield return Frames(2);
                Put(at);
                yield return Frames(2);
            }
#else
            IEnumerator Esc() { LessonEscape(); yield return Frames(3); }
#endif
            // A free duel between two CPUs, played to its result at once: its banner offers Rematch, New matchup and Menu.
            IEnumerator FreeDuelResult()
            {
                _recipeBook.Hide();
                PickRandomBots();
                NewDuel();
                _paused = true;
                int guard = 0;
                while (_runner != null && !_runner.IsFinished && !_runner.IsWaiting && guard++ < 40000 && Advance()) { }
                if (_runner != null) ShowJumped(_ticks);
                yield return Frames(3);
            }
            string Lines(LessonTiming t) => string.Join(" | ", t.Lines);
            bool AtKeyTurn() => LessonShowing && (_board.Turn == _lessonTurn - 1 || _board.Turn == _lessonTurn);
            bool BookOnRecipe() => _recipeBook.IsOpen && _recipeBook.DebugSelectedKey == recipe.Key;
            IEnumerator RunToEnd()
            {
                // The rest of the replay at once, then the frames it needs to show its result.
                while (_runner != null && !_runner.IsFinished && !_runner.IsWaiting && Advance()) { }
                if (_runner != null) ShowJumped(_ticks);
                _paused = false;
                float until = Time.realtimeSinceStartup + 15;
                while (!_view.ResultButtons.Contains("Back to Recipe Book") && Time.realtimeSinceStartup < until) yield return null;
                _paused = true;
            }

            Report($"(c) the first time, the overlay is up from the click ({first.OverlaySeen}: \"{Ascii(Lines(first))}\"); the key turn on screen after {first.Seconds:0.0} s, longest frame {first.WorstMs:0} ms over {first.Frames} frames (spikes: {first.SpikeText})",
                first.OverlaySeen && first.Done && first.Lines.Any(l => l.Contains("playing it through")));

            // ---- (d) No Rematch in a lesson, and its handler starts nothing -------------------------------------------------
            Report($"(d) no Rematch in a lesson (shown {_view.DebugRematchShown})", LessonShowing && !_view.DebugRematchShown);
            int serial = _duelSerial;
            var watched = _watching;
            _view.DebugRematch();
            yield return Frames(3);
            Report($"(d) Rematch's handler in a lesson starts nothing (serial {serial} -> {_duelSerial}; the lesson still on {_watching == watched && LessonShowing})",
                _duelSerial == serial && _watching == watched && LessonShowing);

            // ---- (e) Back to Recipe Book with the card detail column out -----------------------------------------------------
            var info = _cardPack!.All.First(c => c.Alias == 0 && c.Name.Length > 0);
            bool ignoreBefore = BoardView.DebugIgnorePointer;
            BoardView.DebugIgnorePointer = true;
            _view.PinCard(info);
            yield return new WaitForSecondsRealtime(0.7f);
            var (backShown, backAt) = _view.DebugLessonBack;
            bool backHit = HitsFirst(backAt, _view.DebugLessonBackButton?.transform);
            var backTop = LessonHits.FirstOrDefault().gameObject?.name ?? "nothing";
            var leave = _view.DebugLeaveLesson;
            bool leaveHit = leave != null && HitsFirst(ScreenCentre(leave), leave);
            Report($"(e) with the card detail column out ({_view.DetailVisible}), Back to Recipe Book shows ({backShown}) and a raycast at its centre {backAt} lands on it ({backHit}: {backTop})",
                _view.DetailVisible && backShown && backHit);
            Report($"(e) and the banner's Leave lesson is clear of the column ({leaveHit})", leaveHit);
            yield return Shot("lesson-controls");
            _view.PinCard(info); // unpinned
            BoardView.DebugIgnorePointer = ignoreBefore;
            yield return new WaitForSecondsRealtime(0.4f);

            // ---- (h) The ☰ menu; (f) Esc closes it first, then leaves to the same recipe ------------------------------------
            OpenMenuFromDuel();
            yield return Frames(3);
            var menuRows = _view.DebugLessonMenuRows;
            Report($"(h) the Menu button in a lesson opens a menu that offers the way back first ({string.Join(", ", menuRows)}; the main menu shut {!_menu.IsOpen})",
                menuRows.FirstOrDefault() == "Back to the Recipe Book" && !_menu.IsOpen);
            yield return Shot("lesson-menu");
            yield return Esc();
            Report($"(f) Esc closes the lesson menu first (open {_view.LessonMenuOpen}), the lesson stays ({LessonShowing})", !_view.LessonMenuOpen && LessonShowing);
            yield return Esc();
            yield return Frames(3);
            Report($"(f) a second Esc leaves to the Recipe Book on the same recipe ({_recipeBook.IsOpen}, {_recipeBook.DebugSelectedKey}); nothing watched (watching {_watching != null}, runner {_runner != null})",
                BookOnRecipe() && _watching == null && _runner == null && !LessonShowing);

            // ---- (d) A free duel's result first: its Rematch mustn't follow into the lesson ---------------------------------
            yield return FreeDuelResult();
            var freeButtons = _view.ResultButtons;
            Report($"(d) a free duel between CPUs ends with its result's buttons ({string.Join(", ", freeButtons)}; winner {_board.Winner})", freeButtons.Contains("Rematch"));

            // ---- (a)(b)(c) A cached lesson, timed -----------------------------------------------------------------------------
            var cached = new LessonTiming();
            yield return TimeLesson(() => _recipeBook.DebugWatch(recipe.Deck), cached, 60);
            var startButtons = _view.ResultButtons;
            Report($"(d) at the lesson's start the last duel's result buttons are gone ({string.Join(", ", startButtons)})", cached.Done && !startButtons.Contains("Rematch"));
            double syncBlock = Math.Max(_jumpSliceMaxMs, _lastSyncJumpMs);
            double prepMs = (_lessonTakenAt - cached.Started) * 1000;
            var lessonReplay = _lessonReplay!;
            int keyTurn = _lessonTurn;
            Report($"(a) cached: no frame over 150 ms from Watch to the key turn on screen (longest {cached.WorstMs:0} ms over {cached.Frames} frames; spikes: {cached.SpikeText})", cached.Done && cached.WorstMs < 150);
            Report($"(b) cached: the key turn on screen in under 3 s ({cached.Seconds:0.00} s)", cached.Done && cached.Seconds < 3);
            Report($"(a) cached: the jump to the key turn ran a slice a frame ({_jumpSlices} slices, the longest {_jumpSliceMaxMs:0.0} ms against an 8 ms budget), and the moments search waited for the key turn ({_momentsAfterJump})",
                _jumpSlices >= 1 && _jumpSliceMaxMs < 20 && _momentsAfterJump);
            Report($"(c) cached: the overlay is up while it's prepared (\"{Ascii(Lines(cached))}\")", cached.OverlaySeen);
            Report($"the cached lesson opens at its key turn ({_board.Turn}, key {_lessonTurn}), the moments search started after ({_momentsFor == _watching})",
                AtKeyTurn() && _momentsFor == _watching);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("lesson-cached");
            // The same replay jumped in one go (as the old lesson did, in one frame) and its moments search, timed here.
            double oneGoMs, findMs;
            using (var duel = lessonReplay.Recipe(_cardPack!, _scripts).Create())
            {
                var feed = new ReplayFeed(lessonReplay.Responses);
                var runner = new DuelRunner(duel, new ReplayDuelist(feed), new ReplayDuelist(feed));
                int turns = 0;
                runner.MessageReceived += m => { if (m[0] == Msg.NewTurn) turns++; };
                var oneGo = System.Diagnostics.Stopwatch.StartNew();
                while (turns < keyTurn && !runner.IsFinished && !runner.IsWaiting && runner.Step()) { }
                oneGoMs = oneGo.Elapsed.TotalMilliseconds;
            }
            var find = System.Diagnostics.Stopwatch.StartNew();
            ReplayMoments.Find(lessonReplay, _cardPack!, _scripts);
            findMs = find.Elapsed.TotalMilliseconds;
            // (The bare engine runs the jump in a few ms; the board's listeners on every message are what made the old one-frame
            // jump long. So the bound is the 8 ms budget plus one step's overhead, as well as half the jump in one go.)
            Report($"(a) cached: the longest stretch of the jump in one frame is {syncBlock:0.0} ms (8 ms budget; limit 12 ms or half of {oneGoMs:0.0} ms, the bare engine's jump in one go)",
                cached.Done && syncBlock > 0 && syncBlock < Math.Max(12, oneGoMs / 2));
            // (A moments search of this replay takes only tens of ms here, too little to time apart from the thread hop and a
            // frame, so the row tests that none ran before the lesson was on screen, and logs the times.)
            Report($"(b) cached: no moments search before the key turn was on screen ({_momentsAfterJump}); ready {prepMs:0} ms after Watch, the key turn on screen after {cached.Seconds * 1000:0} ms; a moments search of it takes {findMs:0} ms",
                cached.Done && cached.Seconds < 3 && _momentsAfterJump);
            // During the lesson too: no Rematch from the last duel.
            _paused = false;
            yield return new WaitForSecondsRealtime(1f);
            _paused = true;
            var duringButtons = _view.ResultButtons;
            Report($"(d) during the lesson, still none of the last duel's buttons ({string.Join(", ", duringButtons)}), Rematch hidden ({!_view.DebugRematchShown})",
                LessonShowing && !duringButtons.Contains("Rematch") && !_view.DebugRematchShown);
#if ENABLE_INPUT_SYSTEM
            // ---- (h) The Menu button by click, then Down and Enter: the second row, once -----------------------------------
            int opensBefore = _lessonMenuOpens, picksBefore = _view.DebugLessonMenuPicks;
            Put(new Vector2(-50, -50));
            yield return Frames(2);
            yield return Click(_view.DebugMenuButtonOnScreen);
            bool menuByClick = _view.LessonMenuOpen;
            yield return Key(UnityEngine.InputSystem.Key.DownArrow);
            yield return Key(UnityEngine.InputSystem.Key.Enter);
            yield return Frames(3);
            Report($"(h) a click on the Menu button opens the lesson menu ({menuByClick}); Down and Enter pick its second row once (opened {_lessonMenuOpens - opensBefore}, picked {_view.DebugLessonMenuPicks - picksBefore}; the main menu {_menu.IsOpen}, the lesson over {!LessonShowing}, the lesson menu shut {!_view.LessonMenuOpen})",
                menuByClick && _lessonMenuOpens - opensBefore == 1 && _view.DebugLessonMenuPicks - picksBefore == 1 && _menu.IsOpen && !LessonShowing && !_view.LessonMenuOpen && _watching == null);
            _menu.Close();
            Put(new Vector2(-50, -50));
            MainStreetTheme();
            _recipeBook.Reopen(recipe.Key);
            yield return Frames(2);
            var backIn = new LessonTiming();
            yield return TimeLesson(() => _recipeBook.DebugWatch(recipe.Deck), backIn, 60);
#endif

            // ---- (h) The ☰ menu's way back ----------------------------------------------------------------------------------
            OpenMenuFromDuel();
            yield return Frames(2);
            bool picked = _view.DebugPickLessonMenu("Back to the Recipe Book");
            yield return Frames(3);
            Report($"(h) that menu's Back to the Recipe Book ({picked}) opens the book on the same recipe ({_recipeBook.DebugSelectedKey}), nothing watched ({_watching == null})",
                picked && BookOnRecipe() && _watching == null && _runner == null);

            // ---- (f) Esc while preparing cancels ----------------------------------------------------------------------------
            // The lesson made afresh (its cached file removed), so the Esc lands while it is still being prepared: a cached lesson
            // with an early key turn (JAK-186's Tink on stall-burn opens at turn 3) loads and jumps within the Esc's own frames,
            // and then the Esc is the book's, not the overlay's. "Nothing starts later" waits for the making to finish.
            var fFile = System.IO.Path.Combine(LessonFolder, $"{recipe.Owner.Id}-{recipe.Deck}.txt");
            if (System.IO.File.Exists(fFile)) System.IO.File.Delete(fFile);
            _recipeBook.DebugWatch(recipe.Deck);
            bool preparing = LessonPreparing && DebugLessonPrep.shown;
            yield return Esc();
            bool cancelled = !LessonPreparing && !DebugLessonPrep.shown && BookOnRecipe() && !LessonShowing;
            float fUntil = Time.realtimeSinceStartup + 60;
            bool Running() { lock (_pendingLock) return _lessonRunning.Contains(fFile); }
            while (Running() && Time.realtimeSinceStartup < fUntil) yield return null;
            bool made = !Running();
            yield return new WaitForSecondsRealtime(1f);
            Report($"(f) Esc while preparing (it was {preparing}) cancels: the overlay goes, the book stays on the recipe ({cancelled}), and nothing starts later, once the making ended ({made}) (watching {_watching != null})",
                preparing && cancelled && made && !LessonShowing && _watching == null && BookOnRecipe());

            // ---- (g) At the replay's end: Back to Recipe Book and Watch again ------------------------------------------------
            var again = new LessonTiming();
            yield return TimeLesson(() => _recipeBook.DebugWatch(recipe.Deck), again, 60);
            yield return RunToEnd();
            var ending = _view.ResultButtons;
            Report($"(g) at the replay's end the result offers {string.Join(", ", ending)} (winner {_board.Winner})",
                ending.Contains("Back to Recipe Book") && ending.Contains("Watch again") && !ending.Contains("Rematch"));
            yield return Shot("lesson-end");
            var replayAgain = new LessonTiming();
            yield return TimeLesson(() => _view.DebugClickResult("Watch again"), replayAgain, 60);
            Report($"(g) Watch again opens the lesson at its key turn again ({_board.Turn}; {replayAgain.Seconds:0.00} s, longest frame {replayAgain.WorstMs:0} ms), the result's buttons gone ({_view.ResultButtons.Count})",
                replayAgain.Done && AtKeyTurn() && _view.ResultButtons.Count == 0);
            yield return RunToEnd();
            bool clicked = _view.DebugClickResult("Back to Recipe Book");
            yield return Frames(3);
            Report($"(g) the end's Back to Recipe Book ({clicked}) opens the book on the same recipe, nothing watched ({_watching == null})",
                clicked && BookOnRecipe() && _watching == null && _runner == null);

            // ---- (d) A Replays-browser replay: no Rematch either --------------------------------------------------------------
            var plain = Replay.FromCode(LessonCode(recipe));
            if (plain != null)
            {
                yield return FreeDuelResult();
                bool hadRematch = _view.ResultButtons.Contains("Rematch");
                WatchReplay(plain, 0);
                yield return Frames(3);
                var browserStart = _view.ResultButtons;
                Report($"(d) a Replays-browser replay after a free duel ({hadRematch}) starts without its buttons ({string.Join(", ", browserStart)})", hadRematch && !browserStart.Contains("Rematch"));
                Report($"(d) no Rematch in a Replays-browser replay (shown {_view.DebugRematchShown}; watching it {_watching == plain}, not a lesson {!LessonShowing})",
                    _watching == plain && !LessonShowing && !_view.DebugRematchShown);
                serial = _duelSerial;
                _view.DebugRematch();
                yield return Frames(3);
                Report($"(d) and Rematch's handler there starts nothing (serial {serial} -> {_duelSerial}; still watching it {_watching == plain})", _duelSerial == serial && _watching == plain);
                while (_runner != null && !_runner.IsFinished && !_runner.IsWaiting && Advance()) { }
                if (_runner != null) ShowJumped(_ticks);
                _paused = false;
                yield return new WaitForSecondsRealtime(2f);
                _paused = true;
                var browserEnd = _view.ResultButtons;
                Report($"(d) at that replay's end no Rematch either ({string.Join(", ", browserEnd)}; winner {_board.Winner})", _board.Winner >= 0 && !browserEnd.Contains("Rematch"));
                QuitLesson();
            }
            else Report("(d) the lesson's replay reads back for a Replays-browser replay", false);

            // ---- (i) A book opened from the shop goes back to the shop ------------------------------------------------------
            _recipeBook.Hide();
            _shop.Open(visit: false);
            _bookFromShop = true;
            _recipeBook.Open();
            yield return Frames(2);
            var fromShop = new LessonTiming();
            yield return TimeLesson(() => _recipeBook.DebugWatch(recipe.Deck), fromShop, 60);
            bool shopHidden = !_shop.IsOpen && !_recipeBook.IsOpen && LessonShowing;
            yield return Esc();
            yield return Frames(3);
            bool bookBack = BookOnRecipe() && !_shop.IsOpen;
            _recipeBook.Close();
            yield return Frames(3);
            Report($"(i) from the shop: the lesson plays alone ({shopHidden}), leaves to the book ({bookBack}), and closing the book goes back to the shop ({_shop.IsOpen})",
                fromShop.Done && shopHidden && bookBack && _shop.IsOpen);
            _shop.Close();
            yield return Frames(2);
            _recipeBook.Reopen(recipe.Key); // as the rows before left it: the book open
            yield return Frames(2);
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.InputSystem.RemoveDevice(keys);
            UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
#endif
        }

        /// <summary>For the lesson rows: the lesson file's replay code ("" when there's none).</summary>
        private string LessonCode(Recipe recipe)
        {
            var path = System.IO.Path.Combine(LessonFolder, $"{recipe.Owner.Id}-{recipe.Deck}.txt");
            var lines = System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path) : Array.Empty<string>();
            return lines.Length >= 3 ? lines[2] : "";
        }
    }
}

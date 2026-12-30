using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Replays;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Replay Lessons (the Recipe Book's "Watch X play it"): the recipe's owner plays it, and the replay opens at their key
    /// turn. JAK-49 (docs/dev/RECIPES-LESSON-SPEC-2026-11-29.md sections 2-3):
    /// <list type="bullet">
    /// <item>From the Watch click until the key turn is on screen a "Preparing the lesson…" overlay is up (the first time the
    /// owner plays it through, about 10 s, on another thread; later it's loaded). Esc (or the pad's Back) cancels: back to the
    /// Recipe Book, nothing started.</item>
    /// <item>No moments search before the lesson: the replay's own search runs once the key turn is on screen.</item>
    /// <item>The jump to the key turn runs in slices of about 8 ms a frame (<see cref="ContinueLessonJump"/>), so no frame
    /// stalls; the board's input waits behind the overlay until it ends.</item>
    /// <item>The way out: Back to Recipe Book in the bottom-right controls, Leave lesson on the banner, Esc (after closing
    /// what's open), the ☰ menu's "Back to the Recipe Book", and at the replay's end the result's Back to Recipe Book and
    /// Watch again. <see cref="EndLesson"/> lets go of the replay and reopens the book on the same recipe.</item>
    /// </list>
    /// </summary>
    public sealed partial class DuelController
    {
        private int _lessonTurn;
        private Replay? _lessonReplay;
        private string _lessonTitle = "", _lessonSummary = "";
        /// <summary>The recipe of the lesson being prepared or watched (the book reopens on it).</summary>
        private Recipe? _lessonRecipe;
        /// <summary>The lesson file wanted now (the overlay is up for it); null when none is being prepared or it was cancelled.</summary>
        private string? _lessonWanted;
        /// <summary>Lesson files a thread is still loading or making (a second Watch of one waits for it).</summary>
        private readonly HashSet<string> _lessonRunning = new HashSet<string>();
        private (Recipe recipe, ReplayLesson.Result lesson, Duel duel, string file)? _pendingLessonValue;
        private string? _lessonError;

        /// <summary>The jump to the key turn under way: the turn to reach (0: none), and the new turns seen so far.</summary>
        private int _jumpTurn, _jumpTurnsSeen;
        /// <summary>For checks: the last jump's slices (frames it ran in) and its longest one; whether the moments search waited for the key turn.</summary>
        private int _jumpSlices;
        private double _jumpSliceMaxMs;
        private bool _momentsAfterJump;
        /// <summary>For checks: the last one-frame jump (WatchReplay's), when TakeLesson's result was taken, and the lesson's own summary line.</summary>
        private double _lastSyncJumpMs;
        private float _lessonTakenAt;
        private string _lessonKeyLine = "";
        /// <summary>A jump's time budget per frame, in milliseconds.</summary>
        private const double JumpBudgetMs = 8;

        private string LessonFolder => Path.Combine(_replays.SavedFolder, "lessons");

        /// <summary>A Replay Lesson is on the board (watching it, its jump done or not).</summary>
        private bool LessonShowing => _lessonReplay != null && _watching == _lessonReplay;

        /// <summary>The overlay is up: a lesson is being made, loaded or jumped to its key turn.</summary>
        private bool LessonPreparing => _lessonWanted != null || _jumpTurn > 0;

        /// <summary>
        /// A Replay Lesson for a recipe: loads it (lessons are kept in mods/replays/lessons) or makes one on another
        /// thread: the recipe's owner plays their deck against another duelist of that circuit, and the duel opens at
        /// the owner's key turn.
        /// </summary>
        private void PrepareLesson(Recipe recipe)
        {
            if (LessonPreparing) return;
            Directory.CreateDirectory(LessonFolder);
            var file = Path.Combine(LessonFolder, $"{recipe.Owner.Id}-{recipe.Deck}.txt");
            var cards = _cardPack!;
            var scripts = _scripts;
            // (A gift recipe is from no circuit: its owner plays Gus, the fallback below.)
            var circuit = recipe.Circuit < 0 ? null : _campaign.Circuits.All[recipe.Circuit];
            var rivalMatch = circuit?.Matches.FirstOrDefault(m => m.Character.Id != recipe.Owner.Id && _library.Contains(m.Deck));
            var rival = rivalMatch?.Character ?? _roster.First(p => p.Id == "old-gus");
            var rivalDeckName = rivalMatch?.Deck ?? "zombies";
            if (!_library.Contains(recipe.Deck)) return;
            var deck = _library.Load(recipe.Deck);
            var rivalDeck = _library.Load(rivalDeckName);
            bool cached = File.Exists(file);
            _lessonRecipe = recipe;
            var line = cached ? "Opening the lesson..." : $"{recipe.Owner.Name} is playing it through: about 10 seconds, only the first time.";
            ShowLessonPrep(line, -1);
            _recipeBook.SetStatus(cached ? "Opening the lesson..." : $"Preparing the lesson: {recipe.Owner.Name} is playing it through (about 10 seconds; only the first time).");
            StartLessonTask(recipe, file, () =>
            {
                var saved = File.Exists(file) ? File.ReadAllLines(file) : null;
                if (saved != null && saved.Length >= 3 && int.TryParse(saved[0], out var turn) && Replay.FromCode(saved[2]) is Replay stored)
                    return new ReplayLesson.Result { Replay = stored, Turn = turn, Summary = saved[1] };
                var made = ReplayLesson.Make(recipe.Owner, deck, recipe.Deck, rival, rivalDeck, rivalDeckName, cards, scripts);
                File.WriteAllLines(file, new[] { made.Turn.ToString(), made.Summary, made.Replay.ToCode() });
                return made;
            });
        }

        /// <summary>
        /// Loads or makes a lesson on another thread (<paramref name="load"/>), with its duel made there too (that loads the card
        /// scripts, a frame's worth of time); TakeLesson starts it. A second ask for the same <paramref name="key"/> while it
        /// runs waits for that one. (No key moments here: the replay finds its own once the key turn is on screen.)
        /// </summary>
        private void StartLessonTask(Recipe recipe, string key, Func<ReplayLesson.Result> load)
        {
            var cards = _cardPack!;
            var scripts = _scripts;
            lock (_pendingLock)
            {
                _lessonWanted = key;
                if (!_lessonRunning.Add(key)) return; // still running from an earlier ask: it's taken when it's ready
            }
            System.Threading.Tasks.Task.Run(() =>
            {
                var lesson = load();
                return (lesson, duel: lesson.Replay.Recipe(cards, scripts).Create());
            }).ContinueWith(t =>
            {
                lock (_pendingLock)
                {
                    _lessonRunning.Remove(key);
                    bool done = t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion;
                    if (_lessonWanted != key) { if (done) t.Result.duel.Dispose(); return; } // cancelled (or another lesson asked for since)
                    if (_pendingLessonValue is { } stale) stale.duel.Dispose();
                    if (done) _pendingLessonValue = (recipe, t.Result.lesson, t.Result.duel, key);
                    else _lessonError = t.Exception?.GetBaseException().Message ?? "it didn't start";
                }
            });
        }

        /// <summary>Starts a prepared lesson (called every frame).</summary>
        private void TakeLesson()
        {
            (Recipe recipe, ReplayLesson.Result lesson, Duel duel, string file)? ready;
            string? error;
            lock (_pendingLock)
            {
                ready = _pendingLessonValue;
                error = _lessonError;
                _pendingLessonValue = null;
                _lessonError = null;
                if (ready is { } wanted && wanted.file != _lessonWanted) { wanted.duel.Dispose(); ready = null; }
                if (ready != null || error != null) _lessonWanted = null;
            }
            if (error != null)
            {
                HideLessonPrep();
                _recipeBook.SetStatus($"<color=#FF8A8A>Couldn't make the lesson:</color> {error}");
            }
            if (ready is not { } r) return;
            _lessonTakenAt = Time.realtimeSinceStartup;
            _jumpSlices = 0;
            _jumpSliceMaxMs = 0;
            _lastSyncJumpMs = 0;
            _momentsAfterJump = false;
            // The lesson plays on the duel screen, with nothing over it: the book (and the shop, when the book came from
            // there) step aside without their Closed. The book comes back when the lesson ends (EndLesson), and closing it
            // goes back to the shop or the campaign it was opened from.
            _recipeBook.Hide();
            _shop.Hide();
            _campaignScreen.Close();
            // A book an unlock card opened: the results under it step aside too, and come back behind the book after.
            if (_scenes.StepAside()) _resultsUnderLesson = true;
            _lessonRecipe = r.recipe;
            _lessonReplay = r.lesson.Replay;
            _lessonTurn = Math.Max(1, r.lesson.Turn); // (a key turn of 0 opens at the first turn: the jump always ends, and with it the overlay)
            _lessonKeyLine = r.lesson.Summary;
            // (A gift's own title already says whose it is: "Kit's Swordsouls".)
            string owner = r.recipe.Owner.Name + "'s ", title = DeckTitle(r.recipe.Deck);
            _lessonTitle = title.StartsWith(owner, StringComparison.Ordinal) ? title : owner + title;
            _lessonSummary = $"Key {r.lesson.Summary}. Opened just before it; press Pause or Step to watch, Moments for the rest.";
            speedIndex = Mathf.Min(speedIndex, 3); // a lesson is for watching: 4 events/s at most
            var clock = System.Diagnostics.Stopwatch.StartNew();
            WatchReplay(r.lesson.Replay, 0, jumpToTurn: _lessonTurn, created: r.duel);
            if (_jumpTurn <= 0) HideLessonPrep(); // (no jump under way: nothing must stay over the board)
            if (IsCheckRun) Debug.Log($"lesson: the replay set up in {clock.Elapsed.TotalMilliseconds:0} ms");
        }

        /// <summary>
        /// The jump to a lesson's key turn, a slice a frame (called every frame): true while it runs (nothing else of the duel
        /// moves then). Once the key turn has begun the board is drawn, the overlay goes and the moments search starts.
        /// </summary>
        private bool ContinueLessonJump()
        {
            if (_jumpTurn <= 0) return false;
            if (_runner == null || _duel == null) { _jumpTurn = 0; HideLessonPrep(); return false; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (_jumpTurnsSeen < _jumpTurn && !_runner.IsWaiting && !_runner.IsFinished && clock.Elapsed.TotalMilliseconds < JumpBudgetMs)
            {
                _sawNewTurn = false;
                if (!Advance()) break;
                if (_sawNewTurn) _jumpTurnsSeen++;
            }
            _jumpSlices++;
            _jumpSliceMaxMs = Math.Max(_jumpSliceMaxMs, clock.Elapsed.TotalMilliseconds);
            bool done = _jumpTurnsSeen >= _jumpTurn || _runner.IsWaiting || _runner.IsFinished;
            if (!done)
            {
                ShowLessonPrep($"Getting to turn {_jumpTurn}...", _jumpTurn <= 1 ? 0 : (float)_jumpTurnsSeen / _jumpTurn);
                return true;
            }
            _jumpTurn = 0;
            ShowJumped(_ticks);
            HideLessonPrep();
            _momentsAfterJump = _watching != null && _momentsFor != _watching;
            if (_watching != null && _momentsFor != _watching) FindMoments(_watching);
            return true;
        }

        /// <summary>Leaves a lesson for the Recipe Book, on the same recipe (the shop's book still goes back to the shop when it closes).</summary>
        private void EndLesson()
        {
            var recipe = _lessonRecipe;
            QuitLesson();
            MainStreetTheme();
            if (_resultsUnderLesson) { _resultsUnderLesson = false; _scenes.StepBack(); }
            if (recipe != null) _recipeBook.Reopen(recipe.Key);
            else _recipeBook.Open();
            UpdateMusic(); // the menu's music again, from this frame
        }

        /// <summary>A lesson let go of: its jump, banner, result and menu go, and the replay with its duel (nothing is watched after).</summary>
        private void QuitLesson()
        {
            _jumpTurn = 0;
            lock (_pendingLock) { _lessonWanted = null; _pendingLessonValue?.duel.Dispose(); _pendingLessonValue = null; }
            HideLessonPrep();
            _lessonReplay = null;
            _lessonTurn = 0;
            _view.SetLesson(null, null, null);
            _view.SetResultButtons(null);
            _view.CloseLessonMenu();
            _view.CloseOverlays();
            _view.CloseLessonOverlays();
            _paused = true;
            _watching = null;
            _momentsFor = null;
            _moments = null;
            _narrator = null;
            DropDuel();
            _duel = null;
            _runner = null;
            UpdateControls();
        }

        /// <summary>The lesson again from its key turn (the result's Watch again).</summary>
        private void WatchLessonAgain()
        {
            if (_lessonReplay == null || _lessonRecipe == null || LessonPreparing) return;
            // As a Watch: the duel made on another thread, behind the overlay, then the jump.
            var again = new ReplayLesson.Result { Replay = _lessonReplay, Turn = _lessonTurn, Summary = _lessonKeyLine };
            ShowLessonPrep("Back to the key turn...", -1);
            StartLessonTask(_lessonRecipe, "again:" + _lessonRecipe.Key, () => again);
        }

        /// <summary>
        /// Esc with nothing of the board's own open (BoardView.EscapeUnused), or the pad's Back: cancels a lesson being
        /// prepared (back to the book, nothing started); during a lesson, closes what's open over the board, else leaves it.
        /// </summary>
        private void LessonEscape()
        {
            if (LessonPreparing) { CancelLessonPrep(); return; }
            if (!LessonShowing || Time.frameCount - _overBoardFrame <= 1) return;
            if (_view.CloseLessonOverlays()) return;
            EndLesson();
        }

        /// <summary>The results (with an unlock card away at the book) stepped aside for this lesson.</summary>
        private bool _resultsUnderLesson;

        /// <summary>The last frame a screen was over the board (its Esc was that screen's, not the lesson's).</summary>
        private int _overBoardFrame = -10;

        private bool ScreenOverBoard =>
            _menu.IsOpen || _settings.IsOpen || _storyScreen.IsOpen || _editor.IsOpen || _browser.IsOpen || _shop.IsOpen || _about.IsOpen
            || _import.IsOpen || _campaignScreen.IsOpen || _trader.IsOpen || (_album != null && _album.IsOpen) || _van.IsOpen
            || (_recipeBook.IsOpen && !LessonPreparing);

        /// <summary>Esc while preparing: nothing starts, and the Recipe Book is where it was (or comes back, after the jump began).</summary>
        private void CancelLessonPrep()
        {
            bool started = _jumpTurn > 0;
            var recipe = _lessonRecipe;
            if (started || LessonShowing) { EndLesson(); return; } // (Watch again's preparing: the lesson ends too)
            lock (_pendingLock) { _lessonWanted = null; _pendingLessonValue?.duel.Dispose(); _pendingLessonValue = null; }
            HideLessonPrep();
            if (!_recipeBook.IsOpen && recipe != null) _recipeBook.Reopen(recipe.Key);
            _recipeBook.SetStatus("Lesson cancelled.");
        }

        /// <summary>The ☰ button during a lesson: Back to the Recipe Book first, then the main menu and Settings.</summary>
        /// <summary>For checks: how many times the lesson menu was opened.</summary>
        private int _lessonMenuOpens;

        private void ShowLessonMenu()
        {
            _lessonMenuOpens++;
            _view.ShowLessonMenu(new List<(string, Action)>
            {
                ("Back to the Recipe Book", EndLesson),
                ("Main menu", () =>
                {
                    QuitLesson();
                    _pausedBeforeMenu = true;
                    _placeBeforeMenu = null;
                    MainStreetTheme();
                    _menu.Open();
                }),
                ("Settings", () => _view.DebugOpenSettings()),
            });
        }

        /// <summary>The result's buttons at a lesson's end (it ran to a result, or its answers ran out).</summary>
        private void OfferLessonExit()
        {
            if (!LessonShowing) return;
            _view.SetResultButtons(new List<(string, Action)>
            {
                ("Back to Recipe Book", EndLesson),
                ("Watch again", WatchLessonAgain),
            });
        }

        // ---- The overlay -----------------------------------------------------------------------------------------------

        private RectTransform? _prepRoot;
        private GameObject? _prepCanvas;
        private Text _prepLine = null!;
        private RectTransform _prepBar = null!, _prepFill = null!;
        private float _prepShownAt;

        /// <summary>For checks: the overlay is up, and its line.</summary>
        public (bool shown, string line) DebugLessonPrep => (_prepRoot != null && _prepRoot.gameObject.activeInHierarchy, _prepRoot != null ? _prepLine.text : "");

        /// <summary>The overlay over everything (the book, the board): a line and a bar (<paramref name="progress"/> 0-1, or -1 to sweep).</summary>
        private void ShowLessonPrep(string line, float progress)
        {
            var T = UiTheme.Current;
            if (_prepRoot != null && _prepIn != T.Of && !PaletteMutant.Is("prep")) DropLessonPrep();
            if (_prepRoot == null)
            {
                _prepIn = T.Of;
                _prepRoot = Ui.Overlay(transform, "LessonPrep", 45);
                _prepCanvas = _prepRoot.GetComponentInParent<Canvas>().gameObject;
                var dim = Ui.Image(_prepRoot, T.Pick(new Color(0.04f, 0.05f, 0.08f, 0.9f), T.Scrim.WithAlpha(0.9f)));
                dim.raycastTarget = true; // the book and the board under it take no clicks meanwhile
                var panel = Ui.Placed("Panel", _prepRoot, Vector2.zero, new Vector2(760, 230));
                Ui.Image(panel, T.Pick(Ui.Hex("#161B27"), T.Panel)).gameObject.AddComponent<Outline>().effectColor = new Color(1, 0.79f, 0.25f, 0.5f);
                Typography.Strong(Ui.Text(Ui.Placed("Title", panel, new Vector2(0, 70), new Vector2(700, 50)), "Preparing the lesson…", TextRole.Heading, T.Pick(Ui.Hex("#FFC940"), T.Gold)));
                _prepLine = Ui.Text(Ui.Placed("Line", panel, new Vector2(0, 18), new Vector2(700, 40)), "", TextRole.Label, T.Pick(new Color(0.86f, 0.9f, 0.96f), T.Text));
                _prepBar = Ui.Placed("Bar", panel, new Vector2(0, -32), new Vector2(620, 14));
                Ui.Image(_prepBar, new Color(1, 1, 1, 0.12f));
                _prepFill = Ui.Rect("Fill", _prepBar);
                _prepFill.anchorMin = new Vector2(0, 0);
                _prepFill.anchorMax = new Vector2(0, 1);
                _prepFill.pivot = new Vector2(0, 0.5f);
                Ui.Image(_prepFill, T.Pick(Ui.Hex("#FFC940"), T.Gold));
                Ui.Text(Ui.Placed("Esc", panel, new Vector2(0, -80), new Vector2(700, 30)), "Esc to cancel", TextRole.Small, T.Pick(new Color(1, 1, 1, 0.5f), T.TextDim));
#if ENABLE_INPUT_SYSTEM
                // The controller's Highlight style: the overlay names itself (an Own screen with nothing to frame); B cancels.
                _padPrep = new PadLessonPrep(this, _prepRoot);
                PadFocus.AddSource(_padPrep);
                PadFocus.Register(_padPrep);
#endif
            }
            if (!_prepCanvas!.activeSelf) _prepShownAt = Time.unscaledTime;
            _prepCanvas.SetActive(true);
            _prepLine.text = line;
            _prepSweep = progress < 0;
            if (!_prepSweep) SetPrepFill(0, Mathf.Clamp01(progress));
        }

        private bool _prepSweep;
        /// <summary>The palette the overlay was built in: it is kept, so another one builds it again.</summary>
        private Palette _prepIn;

        private void DropLessonPrep()
        {
#if ENABLE_INPUT_SYSTEM
            if (_padPrep != null) { PadFocus.RemoveSource(_padPrep); PadFocus.Unregister(_padPrep); }
            _padPrep = null;
#endif
            Destroy(_prepCanvas!);
            _prepRoot = null;
        }

        private void SetPrepFill(float from, float to)
        {
            float w = _prepBar.rect.width > 0 ? _prepBar.rect.width : 620;
            _prepFill.anchoredPosition = new Vector2(from * w, 0);
            _prepFill.sizeDelta = new Vector2(Mathf.Max(0, to - from) * w, 0);
        }

        /// <summary>The bar sweeps while the length is unknown (making or loading the lesson); called every frame.</summary>
        private void UpdateLessonPrep()
        {
            if (_prepRoot == null || !_prepRoot.gameObject.activeInHierarchy || !_prepSweep) return;
            float t = Mathf.Repeat((Time.unscaledTime - _prepShownAt) * 0.6f, 1.25f) - 0.25f;
            SetPrepFill(Mathf.Clamp01(t), Mathf.Clamp01(t + 0.25f));
        }

        private void HideLessonPrep()
        {
            if (_prepCanvas != null) _prepCanvas.SetActive(false);
        }

        private PadLessonPrep? _padPrep;

        /// <summary>
        /// "Preparing the lesson…" in the controller's Highlight style (C4c, JAK-77, spec E.10.4 Part 1): "lessonprep", an Own
        /// screen (nothing on it to frame) while the overlay is up and in front. B is Esc's cancel (LessonEscape); every other
        /// button and move does nothing (none reaches the book or the board under it). Nothing while a Picker is open.
        /// </summary>
        private sealed class PadLessonPrep : IPadSource, IPadScreen
        {
            private readonly DuelController _game;
            public PadLessonPrep(DuelController game, RectTransform root)
            {
                _game = game;
                Owner = root;
            }
            public RectTransform Owner { get; }
            public PadScreen? PadScreenNow()
            {
#if ENABLE_INPUT_SYSTEM
                if (Owner != null && Owner.gameObject.activeInHierarchy && CampaignScenes.DebugPadMutant != "s:prep" && PadFocus.InFront(Owner))
                    return new PadScreen("lessonprep", PadKind.Own, Owner);
#endif
                return null;
            }
            public bool PadMove(Vector2Int dir, bool repeat) => true;
            public bool PadButton(PadAction action)
            {
                if (Picker.AnyOpen) return false;
                if (action == PadAction.Back) _game.LessonEscape();
                return true;
            }
            public string? PadLegend => ControllerBindings.Cached("lessonprep", () => $"{ControllerBindings.Label(PadAction.Back)}  cancel");
        }
    }
}

#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-pickercheck &lt;absolute folder&gt;` (with -mods &lt;an empty scratch folder&gt;): JAK-72 stage P1
    /// (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md F): the Picker on the campaign page's YOUR DECK and the versus page's deck
    /// line, its keys, pad, wheel, search and layout, nothing under it acting while it's open, and the Recipe Book's orders.
    /// Its own saves in the -mods folder, a test mouse, keyboard and gamepad; the PlayerPrefs it touches are put back.
    /// Stage P2 (JAK-73) adds the rows "P2.*": the Free Duel, tag setup, bot test, Seen in duels, Tag Cup partner and Alley stake
    /// Pickers, and the editor's recipe Picker on the check's own campaign save, every circuit won (its functional rows are
    /// -editorcheck's), with the layout at three sizes.
    /// Logs "picker check: ok ..." / "picker check: FAIL ...", a summary line, and quits (a watchdog quits after 600 s, or -pickerwatchdog <seconds>).
    /// </summary>
    public sealed partial class DuelController
    {
        private bool _pickerCheckDone;

        private static string FileSha(string path)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var f = File.OpenRead(path);
            return BitConverter.ToString(sha.ComputeHash(f));
        }
        /// <summary>The watchdog's limit (`-pickerwatchdog &lt;seconds&gt;` shortens it, to see it act).</summary>
        private static float PickerWatchdogSeconds
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-pickerwatchdog");
                return at >= 0 && at + 1 < args.Length && float.TryParse(args[at + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0 ? s : 600f;
            }
        }

        /// <summary>
        /// `-pickermutant &lt;name&gt;` (JAK-195, check-side): `stuckwait` (the D row's wait for the Picker never comes: a FAIL
        /// within its limit, the check goes on), `stall` (the main thread blocked past `-checkstall`: the stall guard's FAIL and
        /// exit code 1), `throw` (the check's coroutine throws after the D row: the guard's progress FAIL and exit code 1),
        /// `slowopen` / `slowopen5` (a busy-wait inside the timed sections of rows 7 and P2.E: the opens 2 / 5 times as slow),
        /// `slowwait` (a Thread.Sleep as long as the open there: twice the wall time, no more CPU). "" without one.
        /// </summary>
        private static string PickerMutant
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(args, "-pickermutant");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : "";
            }
        }

        /// <summary>
        /// `slowopen` / `slowopen5`: after <paramref name="open"/>, a busy-wait so the timed section costs 2 / 5 times what it
        /// did (row 7's 150 rows open in about 25 ms quietly, a quarter of its limit: only the 5 times slower open fails it).
        /// </summary>
        private static void SlowOpen(Action open)
        {
            var w = System.Diagnostics.Stopwatch.StartNew();
            open();
            double took = w.Elapsed.TotalMilliseconds;
            int times = PickerMutant == "slowopen" ? 2 : PickerMutant == "slowopen5" ? 5 : 1;
            var spin = System.Diagnostics.Stopwatch.StartNew();
            while (spin.Elapsed.TotalMilliseconds < took * (times - 1)) { }
            if (PickerMutant == "slowwait") System.Threading.Thread.Sleep((int)Math.Ceiling(took));
        }

        private IEnumerator PickerCheckWatchdog(Func<(int good, int bad)> counts, Action restore)
        {
            yield return new WaitForSecondsRealtime(PickerWatchdogSeconds);
            if (_pickerCheckDone) yield break;
            StopCheckGuard();
            var (good, bad) = counts();
            Debug.Log($"picker check: FAIL the check was still running after {PickerWatchdogSeconds:0} s (watchdog); PlayerPrefs and the window's size put back");
            try { restore(); } catch (Exception) { /* best effort */ }
            yield return new WaitForSecondsRealtime(1.0f); // the window's size lands before the quit
            Debug.Log($"picker check: done ({good} ok, {bad + 1} FAIL)");
            Application.Quit(1);
        }

        /// <summary>
        /// Before the P2 rows: whatever the sections before left over every screen goes (a story the -pickersave copy had
        /// waiting plays when the Recipe Book closes; it would take the clicks), and the window is the size it started at.
        /// </summary>
        private IEnumerator ClearOverlaysForP2()
        {
            for (int i = 0; i < 60 && _storyScreen.IsOpen; i++)
            {
                Debug.Log("picker check: note a story was up as P2 began (the -pickersave copy's); finished");
                _storyScreen.DebugFinish();
                yield return null;
            }
            if (_recipeBook.IsOpen) _recipeBook.Close();
            if (_album.IsOpen) _album.Close();
            if (_scorebook != null && _scorebook.IsOpen) _scorebook.Close();
            if (Picker.AnyOpen) Picker.Close();
            // (A finished story's own next step opens the campaign screen: it would sit over the editor, which draws under it.)
            yield return new WaitForSecondsRealtime(0.3f);
            if (_campaignScreen.IsOpen) _campaignScreen.Close();
            _scenes.Close();
        }

        private IEnumerator PickerCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int good = 0, bad = 0;
            void Report(string what, bool ok)
            {
                if (ok) good++; else bad++;
                Debug.Log($"picker check: {(ok ? "ok  " : "FAIL")} {what}");
                CheckRow(what, ok);
            }
            var ruleNotes = new List<string>();
            bool rulesOk = true;
            void Rule(string what, bool ok) { rulesOk &= ok; if (!ok) ruleNotes.Add(what); }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"picker-{name}.png"));
                yield return null;
                yield return null;
            }

            // The player's preferences this check writes: put back as they were.
            var prefKeys = new[] { "picker.sort.versus", "picker.sort.campaign.deck", "picker.sort.check", "recipebook.order", "picker.sort." + DeckEditor.RecipePickerId };
            var prefsBefore = prefKeys.ToDictionary(k => k, k => PlayerPrefs.HasKey(k) ? (int?)PlayerPrefs.GetInt(k) : null);
            void RestorePrefs()
            {
                foreach (var (k, v) in prefsBefore) { if (v is int n) PlayerPrefs.SetInt(k, n); else PlayerPrefs.DeleteKey(k); }
                PlayerPrefs.Save();
            }
            // The window's size as it started: put back at the end, and by the watchdog.
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            void RestoreWindow() { if (Screen.width != width0 || Screen.height != height0) Screen.SetResolution(width0, height0, mode0); }
            StartCoroutine(PickerCheckWatchdog(() => (good, bad), () => { RestorePrefs(); RestoreWindow(); }));
            // No frame for -checkstall seconds (the JAK-195 hang), or no new row for -checkprogress seconds (120: a check that
            // threw or stopped): a FAIL and exit code 1 from the guard's own thread. The calibration the timings compare with.
            CheckStep = "starting";
            StartCheckGuard("picker check", 120f, 0f);
            CalibrateAtStart();
            if (PickerMutant.Length > 0) Debug.Log($"picker check: note -pickermutant {PickerMutant}");
            yield return new WaitForSecondsRealtime(1.0f);

            // Never a real save: -mods must be an empty scratch folder.
            var mods = ChampionsModsFolder();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\"): give a fresh scratch folder"
                : null;
            // `-pickersave <a copy of a save>`: read only (copied into this run's -mods); never inside -mods or a game's own folder.
            var argsG = Environment.GetCommandLineArgs();
            int saveAtG = Array.IndexOf(argsG, "-pickersave");
            var saveArgG = saveAtG >= 0 && saveAtG + 1 < argsG.Length ? argsG[saveAtG + 1] : "";
            string ownerSave = "";
            try { if (saveArgG.Length > 0) ownerSave = Path.GetFullPath(saveArgG); } catch (Exception) { ownerSave = ""; }
            string Above(string path, int n)
            {
                for (int i = 0; i < n && path.Length > 0; i++) path = Path.GetDirectoryName(path) ?? "";
                return path;
            }
            bool OwnFolder(string f) { try { return f.Length > 1 && IsGameModsFolder(f); } catch (Exception) { return true; } }
            if (refused == null && saveArgG.Length > 0)
                refused = ownerSave.Length == 0 || !File.Exists(ownerSave) ? $"-pickersave \"{saveArgG}\" is not a file (give the absolute path of a copy of a save)"
                    : OwnFolder(Above(ownerSave, 1)) || OwnFolder(Above(ownerSave, 2)) || ownerSave.StartsWith(mods + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                        ? $"-pickersave must be a copy outside -mods and the game's own folders (\"{ownerSave}\")" : null;
            if (refused != null)
            {
                Report($"refused: {refused}", false);
                _pickerCheckDone = true;
                StopCheckGuard();
                Debug.Log($"picker check: done ({good} ok, {bad} FAIL)");
                Application.Quit(1);
                yield break;
            }
            Debug.Log($"picker check: window {Screen.width}x{Screen.height}; Input System wheel: {InputSystem.settings.scrollDeltaBehavior}");
            speedIndex = Speeds.Length - 1;
            CampaignScreen.HoldRoadInvite = true;
            UiTheme.Place = Place.MainStreet;
            if (_title.IsOpen) { _title.DebugPress(); yield return new WaitForSecondsRealtime(0.5f); }
            if (_menu.IsOpen) _menu.Close();

            var mouse = InputSystem.AddDevice<Mouse>("PickerCheckMouse");
            var keys = InputSystem.AddDevice<Keyboard>("PickerCheckKeys");
            Gamepad? pad = null;
            void Put(Vector2 at, bool left = false) => InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, left));
            IEnumerator Click(Vector2 at)
            {
                Put(at);
                yield return Frames(3);
                Put(at, true);
                yield return Frames(2);
                Put(at);
                yield return Frames(3);
            }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            // A key as a real keyboard sends it: the key goes down (and its letter arrives as text), then up.
            IEnumerator TypeKey(Key key, char ch)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                InputSystem.QueueTextEvent(keys, ch);
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator Type(string text)
            {
                foreach (var ch in text)
                {
                    var key = char.IsLetter(ch) ? (Key)((int)Key.A + (char.ToLowerInvariant(ch) - 'a')) : Key.Space;
                    yield return TypeKey(key, ch);
                }
            }
            IEnumerator PadPress(GamepadButton button)
            {
                InputSystem.QueueStateEvent(pad!, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad!, new GamepadState());
                yield return Frames(3);
            }
            // A trigger pulled all the way (the triggers are axes: GamepadState.WithButton can't press them).
            IEnumerator PadTrigger(bool right)
            {
                InputSystem.QueueStateEvent(pad!, right ? new GamepadState { rightTrigger = 1f } : new GamepadState { leftTrigger = 1f });
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad!, new GamepadState());
                yield return Frames(3);
            }
            IEnumerator Wheel(Vector2 at, float notches)
            {
                Put(at);
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at, scroll = new Vector2(0, notches) });
                yield return Frames(1);
                Put(at);
                yield return Frames(3);
            }
            var park = new Vector2(3, 3); // the test mouse out of the way (over nothing a hover could move)
            List<string> Items() => Picker.DebugRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- "))
                .Select(r => Regex.Replace(r, "^(✓ )?(NEW )?", "").Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
            Vector2 Centre(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));

            // ---- A save of its own: fourteen decks of yours (the search shows), two used lately ----------------------------
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            var starter = profile.Deck;
            var slugs = new[] { "aster-burn", "bramble-gate", "cinder-burn", "dune-control", "ember-rush", "fable-stall", "glint-toolbox", "harbor-gate",
                "ivy-garden", "jade-burst", "kestrel-rush", "lumen-control", "moss-stall" };
            foreach (var slug in slugs)
            {
                var d = _library.Load(starter);
                d.Name = slug;
                d.Campaign = true;
                _library.Save(d);
            }
            _library.Refresh();
            profile.MarkDeckUsed("moss-stall");
            profile.MarkDeckUsed("ember-rush");
            profile.Deck = starter;
            _campaign.Save();

            // ---- 1. Campaign YOUR DECK -------------------------------------------------------------------------------------
            _campaignScreen.Open();
            yield return new WaitForSecondsRealtime(0.6f);
            Put(park);
            yield return Shot("campaign-closed");
            var box = _campaignScreen.DebugDeckBoxOnScreen;
            if (box is Vector2 boxAt) yield return Click(boxAt);
            yield return Frames(3);
            var want = RecipeBook.DeckOrder(_library.Names.Where(_library.IsCampaign).Where(d => _campaign.PartnerEditOf(d).Length == 0), starter, profile.DeckUsed, CampaignState.SlugTitle);
            var rows1 = Picker.DebugRows();
            var items1 = Items();
            bool opened1 = Picker.AnyOpen && Picker.DebugSpecId == "campaign.deck";
            Report($"1. the YOUR DECK box ({box}) opens CHOOSE YOUR DECK ({opened1}); rows begin \"{rows1.FirstOrDefault()}\", \"{rows1.ElementAtOrDefault(1)}\"; cursor on \"{Picker.DebugCursor}\"; search shown {Picker.DebugSearchShown}",
                box != null && opened1 && rows1.FirstOrDefault() == $"# YOUR DECKS {want.Count}" && rows1.ElementAtOrDefault(1)?.StartsWith("✓ " + CampaignState.SlugTitle(starter) + " · your deck · ") == true
                && Picker.DebugCursor == CampaignState.SlugTitle(starter) && Picker.DebugSearchShown);
            Report($"1. the order is the current deck, then recently used, then A-Z ({string.Join(", ", items1.Take(5))}...)",
                items1.SequenceEqual(want.Select(CampaignState.SlugTitle)) && items1.ElementAtOrDefault(1) == "Ember Rush" && items1.ElementAtOrDefault(2) == "Moss Stall"
                && rows1.Skip(1).All(r => r.EndsWith("Ready") || Regex.IsMatch(r, @"\d+ problems?$")));
            yield return Shot("campaign-picker");
            // Typing "b" and "t" goes to the search: the Album (B) and the Trader (T) don't open under it.
            yield return TypeKey(Key.B, 'b');
            yield return TypeKey(Key.T, 't');
            yield return Frames(3);
            bool albumOpened = _album.IsOpen, traderOpened = _trader.IsOpen;
            Report($"3. typing \"bt\" in the campaign Picker searches (\"{Picker.DebugQuery}\") and opens neither the Album ({albumOpened}) nor the Trader ({traderOpened})",
                Picker.DebugQuery == "bt" && !albumOpened && !traderOpened && Picker.AnyOpen);
            if (_album.IsOpen) _album.Close();
            if (_trader.IsOpen) _trader.Close();
            yield return Press(Key.Escape);
            bool clearedFirst = Picker.AnyOpen && Picker.DebugQuery == "";
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report($"1. Esc clears the search first ({clearedFirst}), then closes it ({!Picker.AnyOpen}); your deck unchanged ({profile.Deck})",
                clearedFirst && !Picker.AnyOpen && profile.Deck == starter);
            _campaignScreen.DebugOpenDeckPicker();
            yield return Frames(4);
            yield return Click(Picker.DebugOutsideOnScreen);
            yield return Frames(2);
            Report($"1. a click on the dim closes it ({!Picker.AnyOpen}); your deck unchanged ({profile.Deck})", !Picker.AnyOpen && profile.Deck == starter);
            _campaignScreen.DebugOpenDeckPicker();
            yield return Frames(4);
            var third = want[2];
            var thirdAt = Picker.DebugRowOnScreen(CampaignState.SlugTitle(third));
            if (thirdAt is Vector2 t3) yield return Click(t3);
            yield return Frames(3);
            var saved = Profile.Load(_campaign.SavePath);
            Report($"1. a click on the third row ({CampaignState.SlugTitle(third)} at {thirdAt}) picks it: your deck {profile.Deck}, saved {saved?.Deck}, the Picker shut {!Picker.AnyOpen}",
                thirdAt != null && profile.Deck == third && saved?.Deck == third && !Picker.AnyOpen);
            var steps = _campaignScreen.DebugDeckSteps;
            _campaignScreen.DebugStepDeck(+1);
            var step1 = profile.Deck;
            _campaignScreen.DebugStepDeck(+1);
            var step2 = profile.Deck;
            _campaignScreen.DebugStepDeck(-1);
            _campaignScreen.DebugStepDeck(-1);
            Report($"1. the > arrow steps in the Picker's order from the pick ({steps.FirstOrDefault()} > {step1} > {step2}; back to {profile.Deck}), saved each step",
                steps.FirstOrDefault() == third && steps.Count == want.Count && step1 == steps[1] && step2 == steps[2] && profile.Deck == third
                && Profile.Load(_campaign.SavePath)?.Deck == third);
            // The pad's buttons under the campaign Picker: B closes it, nothing under it acts.
            pad = InputSystem.AddDevice<Gamepad>("PickerCheckPad");
            pad.MakeCurrent();
            _campaignScreen.DebugOpenDeckPicker();
            yield return Frames(4);
            int acts0 = _padActs;
            yield return PadPress(GamepadButton.East);
            yield return Frames(3);
            Report($"3. the pad's B closes the campaign Picker ({!Picker.AnyOpen}) and isn't also the screen's back ({_padActs - acts0} handler(s) ran; the campaign screen open {_campaignScreen.IsOpen})",
                !Picker.AnyOpen && _padActs == acts0 && _campaignScreen.IsOpen);
            InputSystem.RemoveDevice(pad);
            pad = null;

            // ---- A. The campaign's > and its Picker agree: each click lands on the row after the ticked one in the Picker as it
            // opens at that moment (from the page's first deck, the page just opened). --------------------------------------------
            _campaignScreen.Close();
            _campaignScreen.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            var stepsA = new List<string>();
            bool agreeA = true;
            for (int k = 0; k < 2; k++)
            {
                Put(park);
                _campaignScreen.DebugOpenDeckPicker();
                yield return Frames(4);
                var rowsA = Picker.DebugRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- ")).ToList();
                int tick = rowsA.FindIndex(r => r.StartsWith("✓ "));
                var titlesA = Items();
                yield return Press(Key.Escape);
                yield return Frames(2);
                var next = _campaignScreen.DebugDeckNextOnScreen;
                if (next is Vector2 nAt) yield return Click(nAt);
                yield return Frames(3);
                var landed = CampaignState.SlugTitle(profile.Deck);
                var wantA = tick >= 0 && titlesA.Count > 0 ? titlesA[(tick + 1) % titlesA.Count] : "?";
                stepsA.Add($"tick on row {tick + 1} ({titlesA.ElementAtOrDefault(tick)}), > landed on {landed}, want {wantA}");
                agreeA &= next != null && (k > 0 || tick == 0) && landed == wantA;
            }
            Put(park);
            Report($"A. the > beside YOUR DECK lands on the next row of the Picker opened at that moment, twice ({string.Join("; ", stepsA)})", agreeA && stepsA.Count == 2);
            // F. What the real campaign Picker costs to open: your decks loaded and judged as it opens.
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                _campaignScreen.DebugOpenDeckPicker();
                Canvas.ForceUpdateCanvases();
                w.Stop();
                Debug.Log($"picker check: timing the campaign deck Picker opened in {w.Elapsed.TotalMilliseconds:0.#} ms with {Items().Count} decks (each loaded and judged as it opens)");
                Picker.Close();
                yield return Frames(2);
            }

            // ---- 3. The versus Picker ---------------------------------------------------------------------------------------
            // Three recipes unlocked one after another (A, B, C), so BORROW A RECIPE reads C, B, A.
            var circuits = _campaign.Circuits;
            (int c, int m)? MatchOf(Recipe r)
            {
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                        if (circuits.All[c].Matches[m].Character.Id == r.Owner.Id && circuits.All[c].Matches[m].Deck == r.Deck) return (c, m);
                return null;
            }
            var pool = RecipeBook.All(circuits).Where(r => !r.Former && MatchOf(r) != null && _library.Contains(r.Deck)).ToList();
            var a = pool.FirstOrDefault(r => r.Circuit == 0);
            var b = pool.FirstOrDefault(r => r.Circuit == 1 && r.Deck != a?.Deck);
            var cc = pool.Where(r => r.Circuit == 0 && r != a && r.Deck != a?.Deck && r.Deck != b?.Deck).Skip(1).FirstOrDefault();
            var lendOrder = new List<Recipe>();
            foreach (var r in new[] { a, b, cc })
            {
                if (r == null || !(MatchOf(r) is { } at)) continue;
                profile.MatchWins[Profile.MatchKey(at.c, at.m)] = 1;
                RecipeBook.Stamp(circuits, profile);
                lendOrder.Insert(0, r);
            }
            profile.LossStreaks[Profile.MatchKey(0, 0)] = 5; // stuck there: the Scout panel pops on the first show
            _campaign.Save();
            _campaignScreen.Close();
            _versusDeck = null;
            ShowVersus(0, 0);
            yield return new WaitForSecondsRealtime(0.5f);
            bool popped = _scenes.ScoutingOpen;
            if (_scenes.Buttons.TryGetValue("Close scouting", out var closeScout)) closeScout();
            yield return Frames(3);
            Put(park);
            yield return Shot("versus-closed");
            var vbox = _scenes.DebugDeckBoxOnScreen;
            if (vbox is Vector2 vAt) yield return Click(vAt);
            yield return Frames(4);
            var vrows = Picker.DebugRows();
            int borrowAt = vrows.FindIndex(r => r.StartsWith("# BORROW A RECIPE"));
            var lent = vrows.Skip(borrowAt + 1).TakeWhile(r => !r.StartsWith("# ")).Select(r => Regex.Replace(r, "^(✓ )?(NEW )?", "").Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
            var lentWant = lendOrder.Select(r => DeckTitle(r.Deck)).ToList();
            Report($"3. the versus deck line's box ({vbox}) opens DECK FOR THIS DUEL: \"{vrows.FirstOrDefault()}\" first, then \"{vrows.ElementAtOrDefault(borrowAt)}\": {string.Join(", ", lent)} (newest stamp first: {string.Join(", ", lentWant)})",
                vbox != null && Picker.DebugSpecId == "versus" && vrows.FirstOrDefault()?.StartsWith("# YOUR DECKS") == true && borrowAt > 0 && lentWant.Count == 3 && lent.SequenceEqual(lentWant)
                && vrows.Skip(borrowAt + 1).Take(3).All(r => r.EndsWith("Half DP")));
            var choiceTitles = CampaignDeckChoices().Select(PickerTitle).ToList();
            Report($"3. the < > arrows step in the versus Picker's order ({choiceTitles.Count} decks)", choiceTitles.SequenceEqual(Items()));
            {
                Picker.Close();
                yield return Frames(2);
                var w = System.Diagnostics.Stopwatch.StartNew();
                _scenes.DebugOpenDeck();
                Canvas.ForceUpdateCanvases();
                w.Stop();
                Debug.Log($"picker check: timing the versus deck Picker opened in {w.Elapsed.TotalMilliseconds:0.#} ms with {Items().Count} decks ({Items().Count - lentWant.Count} of yours loaded and judged as it opens, {lentWant.Count} loaners)");
                yield return Frames(3);
            }
            yield return Shot("versus-picker");
            // (The loaners in view for the shot: Tab to the BORROW group, Shift+Tab back.)
            yield return Press(Key.Tab);
            yield return Shot("versus-picker-loaners");
            yield return Press(Key.LeftShift, Key.Tab);
            // While it's open nothing under it acts: LB, RB, Y, Start and View on the pad, a click on Duel! under the dim.
            pad = InputSystem.AddDevice<Gamepad>("PickerCheckPadVersus");
            pad.MakeCurrent();
            int acts1 = _padActs;
            bool paused0 = _paused;
            var deck0 = _versusDeck;
            string sort0 = Picker.DebugSort;
            yield return PadPress(GamepadButton.LeftShoulder);
            yield return PadPress(GamepadButton.RightShoulder);
            yield return PadPress(GamepadButton.North);
            yield return PadPress(GamepadButton.Start);
            yield return PadPress(GamepadButton.Select); // View: the Picker's sort
            string sort1 = Picker.DebugSort;
            yield return PadPress(GamepadButton.Select);
            yield return PadPress(GamepadButton.Select);
            Report($"3. Page (LB/RB), North (Y), Pause (Start) and View do nothing under the open Picker ({_padActs - acts1} handler(s) ran, paused {paused0} -> {_paused}); View steps its sort ({sort0} -> {sort1} -> {Picker.DebugSort})",
                Picker.AnyOpen && _padActs == acts1 && _paused == paused0 && _versusDeck == deck0 && sort1 != sort0 && Picker.DebugSort == sort0);
            yield return PadPress(GamepadButton.East);
            yield return Frames(3);
            Report($"3. B closes it ({!Picker.AnyOpen}), not also the screen's back ({_padActs - acts1} handler(s) ran); the versus is still up ({_scenes.IsOpen})",
                !Picker.AnyOpen && _padActs == acts1 && _scenes.IsOpen && _versusDeck == deck0);
            InputSystem.RemoveDevice(pad);
            pad = null;
            if (_scenes.DebugButtonRect("Duel!") is RectTransform duelButton)
            {
                _scenes.DebugOpenDeck();
                yield return Frames(4);
                yield return Click(Centre(duelButton));
                yield return Frames(4);
                Report($"3. a click on Duel! under the dim only closes the Picker ({!Picker.AnyOpen}): no duel went live ({profile.LiveDuel?.Kind ?? "none"}), the versus is still up ({_scenes.IsOpen})",
                    !Picker.AnyOpen && profile.LiveDuel == null && _scenes.IsOpen && _campaignMatch == null);
                // Enter in the Picker with Duel! selected for the UI's navigation (FocusPrimary's trap): the Picker's, only.
                EventSystem.current?.SetSelectedGameObject(duelButton.gameObject);
                _scenes.DebugOpenDeck();
                yield return Frames(4);
                yield return Press(Key.Enter);
                yield return Frames(4);
                Report($"3. Enter in the Picker over a selected Duel! chooses in the Picker ({!Picker.AnyOpen}, deck {_versusDeck}) and doesn't press Duel! (live: {profile.LiveDuel?.Kind ?? "none"})",
                    !Picker.AnyOpen && profile.LiveDuel == null && _scenes.IsOpen && _campaignMatch == null && _versusDeck == deck0);
            }
            else Report("3. the versus has a Duel! button", false);
            // Picking a loaner: Ctrl+Down to BORROW A RECIPE, Enter.
            _scenes.DebugOpenDeck();
            yield return Frames(4);
            yield return Press(Key.LeftCtrl, Key.DownArrow);
            var lentPick = Picker.DebugCursor;
            yield return Press(Key.Enter);
            yield return Frames(4);
            var note = _scenes.LastVersus?.you.DeckNote ?? "";
            Report($"3. picking the loaner \"{lentPick}\" sets the deck line to it ({_versusDeck}, \"{note}\") with no Scout pop (it popped on the first show: {popped}; now {_scenes.ScoutingOpen})",
                Loaners.IsLoaner(_versusDeck ?? "") && lentPick == lentWant.FirstOrDefault() && note == "(loaner · half DP)" && popped && !_scenes.ScoutingOpen);
            if (_scenes.Buttons.TryGetValue("Back", out var versusBack)) versusBack();
            yield return Frames(3);
            _campaignScreen.Close();

            // ---- D. The Ladder page's Picker judges your decks under the ladder's list, as its panel does ---------------------
            // (The Library cleared, so the ladder's plaque shows; its list is the Gauntlet's, which the starter's copies break.)
            var lib = _campaign.Library;
            profile.LibraryOpen = true;
            for (int c = 0; c < lib.Cups.Count; c++)
                for (int m = 0; m < lib.Cups[c].Matches.Count; m++) profile.LibraryWins[lib.Key(c, m)] = 1;
            for (int r = 0; r < lib.Rounds.Count; r++) profile.LibraryWins[lib.FinalKey(r)] = 1;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            // A deck of yours the ladder's list refuses and the circuits' rules don't: the starter with a card that list forbids
            // (one copy given to the collection, so it's owned; no DP moves).
            string breaker = "";
            if (_campaign.LadderRules.List is Ygo.Engine.DeckBuilding.Banlist ladderList)
                foreach (var code in ladderList.Limits.Where(l => l.Value == 0).Select(l => l.Key).OrderBy(c => c).Take(60))
                {
                    var info = _cardPack!.Get(code);
                    if (info == null || info.IsExtraDeckMonster || (info.Type & 0x4000) != 0) continue;
                    var trial = _library.Load(starter);
                    trial.Main[0] = code;
                    bool owned = profile.Collection.Count(code) > 0;
                    if (!owned) profile.Collection.Add(code, Ygo.Engine.Data.Rarity.Common, 1, CopySource.Shop);
                    if (_campaign.Problems(trial, _campaign.CurrentCircuit).Count == 0 && _campaign.Problems(trial, _campaign.LadderRules).Count > 0)
                    {
                        trial.Name = "ladder-breaker";
                        trial.Campaign = true;
                        _library.Save(trial);
                        _library.Refresh();
                        breaker = $"{trial.Name} (with {info.Name})";
                        break;
                    }
                }
            Debug.Log($"picker check: note the deck the ladder refuses: {(breaker.Length > 0 ? breaker : "none found")}");
            _campaign.Save();
            bool ladderShown = _campaignScreen.DebugShowLadder();
            yield return new WaitForSecondsRealtime(0.4f);
            _campaignScreen.DebugOpenDeckPicker();
            yield return Frames(4);
            bool stuck = PickerMutant == "stuckwait";
            yield return CheckUntil("D. the Ladder page's Picker to open" + (stuck ? " (-pickermutant stuckwait: never)" : ""),
                () => !stuck && Picker.AnyOpen, 5f, Report);
            var rowsD = Picker.DebugRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- ")).ToList();
            var wrongD = new List<string>();
            int illegalD = 0, differD = 0;
            foreach (var d in _campaignScreen.DebugDeckSteps)
            {
                int n = _campaign.LadderProblems(d).Count;
                var verdict = n == 0 ? "Ready" : $"{n} problem{(n == 1 ? "" : "s")}";
                var row = rowsD.FirstOrDefault(r => Regex.Replace(r, "^(✓ )?", "").StartsWith(CampaignState.SlugTitle(d) + " · "));
                if (row == null || !row.EndsWith(verdict)) wrongD.Add($"{d}: \"{row}\" (want {verdict})");
                if (n > 0) illegalD++;
                if (n > 0 && _library.Contains(d) && _campaign.Problems(_library.Load(d), _campaign.CurrentCircuit).Count == 0) differD++;
            }
            var panelD = _campaignScreen.YourDeckLine;
            var currentRow = rowsD.FirstOrDefault(r => r.StartsWith("✓ ")) ?? "";
            bool panelAgrees = currentRow.EndsWith("Ready") == (panelD == "Ready to duel.");
            Report($"D. on the Ladder page ({ladderShown}) the Picker's rows read each deck's problems under the ladder's list ({rowsD.Count} rows, {illegalD} not legal there, {differD} of them legal under the circuit's rules; "
                   + $"the panel says \"{panelD}\", its row \"{currentRow}\"){(wrongD.Count > 0 ? ": " + string.Join("; ", wrongD.Take(3)) : "")}",
                ladderShown && rowsD.Count > 0 && wrongD.Count == 0 && differD > 0 && panelAgrees);
            if (PickerMutant == "stall")
            {
                // Where the JAK-195 hang stopped: the main thread blocked, so no frame comes (and no coroutine runs).
                Debug.Log($"picker check: note -pickermutant stall: the main thread blocked for {CheckStallSeconds * 2 + 5:0} s");
                CheckStep = "the -pickermutant stall block after the D row";
                System.Threading.Thread.Sleep((int)((CheckStallSeconds * 2 + 5) * 1000));
            }
            if (PickerMutant == "throw") throw new InvalidOperationException("-pickermutant throw: the check's coroutine stops here");
            yield return Shot("ladder-picker");
            Picker.Close();
            yield return Frames(2);
            _campaignScreen.Close();
            profile.LibraryOpen = false; // (the campaign page back on the circuits; the Library's decks stay borrowable)
            _campaign.Save();

            // ---- B. The versus page's > steps through the Picker's rows, clicked: across into the loaners, with the default sort
            // and with A-Z, and on a Tag Cup's versus too --------------------------------------------------------------------------
            IEnumerator ArrowSteps(string what, Action show, int count)
            {
                _versusDeck = null;
                show();
                yield return new WaitForSecondsRealtime(0.4f);
                if (_scenes.Buttons.TryGetValue("Close scouting", out var closeB)) { closeB(); yield return Frames(2); }
                Put(park);
                _scenes.DebugOpenDeck();
                yield return Frames(4);
                var order = Items();
                var tickRows = Picker.DebugRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- ")).ToList();
                int at = tickRows.FindIndex(r => r.StartsWith("✓ "));
                string sortB = Picker.DebugSort;
                Picker.Close();
                yield return Frames(2);
                bool ok = order.Count > 1 && at >= 0;
                var landed = new List<string>();
                bool intoLoaners = false, backToYours = false;
                for (int k = 1; k <= count && ok; k++)
                {
                    var arrow = _scenes.DebugButtonRect(">");
                    if (arrow == null) { ok = false; break; }
                    yield return Click(Centre(arrow));
                    yield return Frames(3);
                    var title = PickerTitle(_versusDeck ?? "");
                    var wantB = order[(at + k) % order.Count];
                    landed.Add(title == wantB ? title : $"{title} (want {wantB})");
                    if (title != wantB) ok = false;
                    if (Loaners.IsLoaner(_versusDeck ?? "")) intoLoaners = true;
                    else if (intoLoaners) backToYours = true;
                }
                _scenes.DebugOpenDeck();
                yield return Frames(4);
                var after = Items();
                var tickAfter = Picker.DebugRows().FirstOrDefault(r => r.StartsWith("✓ ")) ?? "";
                bool same = after.SequenceEqual(order) && Regex.Replace(tickAfter, "^✓ (NEW )?", "").StartsWith(PickerTitle(_versusDeck ?? "") + " · ");
                Picker.Close();
                yield return Frames(2);
                Report($"B. {what} (sort {sortB}): {landed.Count} clicks on > from row {at + 1} of {order.Count} land on the Picker's next rows ({string.Join(", ", landed.Take(4))} ... {string.Join(", ", landed.Skip(Math.Max(4, landed.Count - 3)))}); "
                       + $"into the loaners {intoLoaners}, round to yours {backToYours}; the Picker after: same rows, ticked on the last ({same})",
                    ok && intoLoaners && same && landed.Count == count);
            }
            // Enough clicks from your current deck to go through the loaners and back round to your decks.
            int stepsB = CampaignDeckChoices().Count + 2;
            yield return ArrowSteps("the circuit versus", () => ShowVersus(0, 0), stepsB);
            // A-Z, chosen in the Picker (F2 twice; closing after a sort change shows the page again with the arrows in it).
            _scenes.DebugOpenDeck();
            yield return Frames(4);
            yield return Press(Key.F2);
            yield return Press(Key.F2);
            var sortAz = Picker.DebugSort;
            yield return Press(Key.Escape);
            yield return Frames(3);
            Report($"B. F2 twice sorts the versus Picker {sortAz} (saved {PlayerPrefs.GetInt("picker.sort.versus", -1)})", sortAz == "A-Z" && PlayerPrefs.GetInt("picker.sort.versus", -1) == 2);
            yield return ArrowSteps("the circuit versus, A-Z", () => ShowVersus(0, 0), stepsB);
            var partnerB = _campaign.TagPartnerChoices().FirstOrDefault();
            int cupB = Enumerable.Range(0, circuits.TagCups.Count).Where(cp => _campaign.TagStartBlocked(cp, 0) == null).DefaultIfEmpty(-1).First();
            if (partnerB != null && cupB >= 0)
                yield return ArrowSteps($"the Tag Cup versus ({circuits.TagCups[cupB].Name}, with {partnerB.Name}), A-Z", () => ShowTagVersus(cupB, 0, partnerB.Id), stepsB);
            else Report($"B. a Tag Cup versus to step on (partner {partnerB?.Name ?? "none"}, an open cup {cupB})", false);
            PlayerPrefs.SetInt("picker.sort.versus", 0);
            PlayerPrefs.Save();
            if (_scenes.Buttons.TryGetValue("Back", out var backB)) backB();
            yield return Frames(3);
            _scenes.Close();
            _campaignScreen.Close();

            // ---- Synthetic lists: the wheel, search, keys, the pad, timing ------------------------------------------------
            var host = _scenes.ScreenRoot!;
            string picked = "";
            int closes = 0;
            PickerSpec Synthetic(int n, string current = "", bool preview = true)
            {
                var words = new[] { "Burn", "Gate", "Toolbox", "Control", "Rush", "Burst", "Garden", "Stall" };
                var groups = new[] { "FIRST", "SECOND", "THIRD" };
                var list = new List<PickerItem>();
                for (int i = 0; i < n; i++)
                {
                    int k = i;
                    list.Add(new PickerItem
                    {
                        Id = $"id{i}", Title = $"{words[i % words.Length]} Deck {i + 1:000}", Second = $"owner {i % 7}", Group = groups[i * 3 / n],
                        Right = i % 4 == 0 ? $"<color=#FFC940>★★★</color>  2 problems" : "Ready", Tone = i % 4 == 0 ? PickerTone.Warn : PickerTone.Good,
                        Preview = () => $"Preview of row {k + 1}", IsNew = i % 9 == 0,
                    });
                }
                return new PickerSpec { Id = "check", Title = "CHECK LIST", CurrentId = current, Items = list, PreviewPane = preview, Noun = "rows" };
            }
            void OpenSynthetic(PickerSpec spec) { picked = ""; Picker.Open(host, spec, id => picked = id, () => closes++); }

            // 2. One wheel notch moves the list one row.
            Put(park);
            var spec60 = Synthetic(60);
            OpenSynthetic(spec60);
            yield return Frames(4);
            float w0 = Picker.DebugScrollY;
            var over = Picker.DebugRowOnScreen(spec60.Items[2].Title) ?? Vector2.zero;
            yield return Wheel(over, -1);
            float w1 = Picker.DebugScrollY;
            yield return Wheel(over, 1);
            float w2 = Picker.DebugScrollY;
            Put(park);
            Report($"2. one wheel notch down moves the list {w1 - w0:0.#} px ({w0:0} -> {w1:0}), one up {w2 - w1:0.#} px; row pitch {Picker.DebugPitch}",
                Mathf.Abs(w1 - w0 - 44) <= 1 && Mathf.Abs(w2 - w0) <= 1 && Picker.DebugPitch >= 44);
            Picker.Close();
            yield return Frames(2);

            // 4. Typing filters; nothing matching says so; Backspace restores.
            OpenSynthetic(Synthetic(40));
            yield return Frames(4);
            var all4 = Items();
            yield return Type("bur");
            var hits = Items();
            var wantHits = Synthetic(40).Items.Where(i => i.Title.IndexOf("bur", StringComparison.OrdinalIgnoreCase) >= 0 || i.Second.IndexOf("bur", StringComparison.OrdinalIgnoreCase) >= 0).Select(i => i.Title).ToList();
            var groupRows = Picker.DebugRows().Where(r => r.StartsWith("# ")).ToList();
            Report($"4. typing \"bur\" leaves {hits.Count} of {all4.Count} rows, all matching ({string.Join(", ", hits.Take(4))}...); headers {string.Join(" / ", groupRows)}",
                Picker.DebugQuery == "bur" && hits.SequenceEqual(wantHits) && hits.Count > 0 && hits.Count < all4.Count
                && groupRows.All(g => int.TryParse(g.Split(' ').Last(), out var n) && n > 0) && Picker.DebugCursor == hits.FirstOrDefault());
            yield return Type("qqx");
            var none = Picker.DebugRows();
            Report($"4. \"burqqx\" matches nothing: \"{none.FirstOrDefault()}\"", none.Count == 1 && none[0] == "- Nothing matches \"burqqx\". Backspace or Esc clears it.");
            for (int i = 0; i < 3; i++) yield return Press(Key.Backspace);
            var back4 = Items();
            Report($"4. Backspace x3 restores \"{Picker.DebugQuery}\" and its {back4.Count} rows", Picker.DebugQuery == "bur" && back4.SequenceEqual(hits));
            yield return Shot("search");
            yield return Press(Key.Escape);
            bool all4Back = Items().SequenceEqual(all4) && Picker.AnyOpen;
            yield return Press(Key.Escape);
            Report($"4. Esc clears the search (every row back: {all4Back}), a second Esc closes ({!Picker.AnyOpen})", all4Back && !Picker.AnyOpen && picked == "");

            // 5. Keys: Down x3 Enter, Page Down, Ctrl+Down, Tab, the ends stop.
            var spec5 = Synthetic(60);
            string T5(int i) => spec5.Items[i].Title;
            OpenSynthetic(spec5);
            yield return Frames(4);
            var start5 = Picker.DebugCursor;
            for (int i = 0; i < 3; i++) yield return Press(Key.DownArrow);
            var at3 = Picker.DebugCursor;
            yield return Press(Key.Enter);
            Report($"5. Down x3 then Enter picks the 4th row ({start5} -> {at3}, picked {picked})", start5 == T5(0) && at3 == T5(3) && picked == "id3" && !Picker.AnyOpen);
            OpenSynthetic(spec5);
            yield return Frames(4);
            yield return Press(Key.PageDown);
            var pg = Picker.DebugCursor;
            yield return Press(Key.LeftCtrl, Key.DownArrow);
            var grp = Picker.DebugCursor;
            yield return Press(Key.Tab);
            var tab = Picker.DebugCursor;
            yield return Press(Key.LeftShift, Key.Tab);
            var shiftTab = Picker.DebugCursor;
            yield return Press(Key.End);
            var endAt = Picker.DebugCursor;
            yield return Press(Key.DownArrow);
            var pastEnd = Picker.DebugCursor;
            yield return Press(Key.Home);
            var homeAt = Picker.DebugCursor;
            yield return Press(Key.UpArrow);
            var pastHome = Picker.DebugCursor;
            Report($"5. Page Down {pg} (want {T5(15)}), Ctrl+Down {grp} (want {T5(20)}), Tab {tab} (want {T5(40)}), Shift+Tab {shiftTab} (want {T5(20)}); End {endAt}, Down stays {pastEnd}; Home {homeAt}, Up stays {pastHome}",
                pg == T5(15) && grp == T5(20) && tab == T5(40) && shiftTab == T5(20) && endAt == T5(59) && pastEnd == T5(59) && homeAt == T5(0) && pastHome == T5(0));
            // Held down: a step, then after 0.40 s ten a second.
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.DownArrow));
            yield return new WaitForSecondsRealtime(1.0f);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(2);
            int heldTo = spec5.Items.ToList().FindIndex(i => i.Title == Picker.DebugCursor);
            Report($"5. Down held 1 s repeats (row {heldTo + 1}: a step, then 10 a second after 0.40 s)", heldTo >= 5 && heldTo <= 12);
            Picker.Close();
            yield return Frames(2);
            // The second action (none in P1's Pickers; P2's "Build as a new deck"): Shift+Enter runs it on the row, after the close.
            string seconded = "";
            bool openAtSecond = true;
            var spec2 = Synthetic(20);
            spec2.Second = ("Second thing", id => { seconded = id; openAtSecond = Picker.View != null && Picker.View.IsOpen; });
            OpenSynthetic(spec2);
            yield return Frames(4);
            yield return Press(Key.DownArrow);
            yield return Press(Key.LeftShift, Key.Enter);
            Report($"5. Shift+Enter runs the second action on the row ({seconded}, the Picker shut first: {!openAtSecond}), not a pick (\"{picked}\")",
                seconded == "id1" && !openAtSecond && picked == "" && !Picker.AnyOpen);
            // The test gamepad: d-pad, RB, LB, RT, LT, A and B.
            pad = InputSystem.AddDevice<Gamepad>("PickerCheckPad2");
            pad.MakeCurrent();
            OpenSynthetic(spec5);
            yield return Frames(4);
            int acts5 = _padActs;
            for (int i = 0; i < 3; i++) yield return PadPress(GamepadButton.DpadDown);
            var p3 = Picker.DebugCursor;
            yield return PadPress(GamepadButton.RightShoulder);
            var rb = Picker.DebugCursor;
            yield return PadPress(GamepadButton.LeftShoulder);
            var lb = Picker.DebugCursor;
            yield return PadTrigger(right: true);
            var rt = Picker.DebugCursor;
            yield return PadTrigger(right: false);
            var lt = Picker.DebugCursor;
            yield return PadPress(GamepadButton.DpadUp);
            var stopUp = Picker.DebugCursor;
            for (int i = 0; i < 3; i++) yield return PadPress(GamepadButton.DpadDown);
            yield return PadPress(GamepadButton.South);
            yield return Frames(3);
            Report($"5. the pad: d-pad down x3 {p3} (want {T5(3)}), RB {rb} (want {T5(20)}), LB {lb} (want {T5(0)}), RT {rt} (want {T5(15)}), LT {lt} (want {T5(0)}), up at the top stays {stopUp}; A picks {picked} (want id3)",
                p3 == T5(3) && rb == T5(20) && lb == T5(0) && rt == T5(15) && lt == T5(0) && stopUp == T5(0) && picked == "id3" && !Picker.AnyOpen);
            int closes5 = closes;
            OpenSynthetic(spec5);
            yield return Frames(4);
            yield return PadPress(GamepadButton.East);
            yield return Frames(3);
            Report($"5. the pad's B closes it with no pick ({!Picker.AnyOpen}, picked \"{picked}\", {closes - closes5} close), and runs no handler under it ({_padActs - acts5})",
                !Picker.AnyOpen && picked == "" && closes - closes5 == 1 && _padActs == acts5);
            InputSystem.RemoveDevice(pad);
            pad = null;

            // 7. A 150-row Picker opens within one frame of 100 ms.
            // (Three opens, the best judged: a machine-load hiccup in one doesn't fail it; a slower build is slower in all three.)
            var spec150 = Synthetic(150);
            var runs7 = new List<CheckTime>();
            var cal7Before = Calibrate();
            float frame7 = 0;
            int rows7 = 0;
            for (int run = 0; run < 3; run++)
            {
                runs7.Add(TimeWork(() => SlowOpen(() => { Picker.Open(host, spec150, id => picked = id); Canvas.ForceUpdateCanvases(); })));
                yield return null;
                frame7 = Math.Max(frame7, Time.unscaledDeltaTime * 1000f);
                rows7 = Items().Count;
                Picker.Close();
                yield return Frames(2);
            }
            var (time7Ok, time7) = JudgeTime(runs7, 100, cal7Before, Calibrate());
            Report($"7. a 150-row Picker opens in {time7} (built and laid out; the slowest next frame took {frame7:0} ms), {rows7} rows",
                time7Ok && rows7 == 150);

            // ---- 6. Layout at 1280x720, 1280x800 and 1920x1080 -------------------------------------------------------------
            var sizes = new List<string>();
            bool fits = true;
            try
            {
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    Screen.SetResolution(w, h, FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    _campaignScreen.Open();
                    yield return new WaitForSecondsRealtime(0.4f);
                    _campaignScreen.DebugOpenDeckPicker();
                    yield return Frames(4);
                    var panel = Picker.DebugPanelOnScreen;
                    bool inside = panel is Rect p && p.xMin >= -0.5f && p.yMin >= -0.5f && p.xMax <= Screen.width + 0.5f && p.yMax <= Screen.height + 0.5f;
                    float pitch = Picker.DebugPitch;
                    sizes.Add($"{Screen.width}x{Screen.height} campaign: panel {panel}, pitch {pitch}");
                    fits &= inside && pitch >= 44;
                    yield return Shot($"campaign-{w}x{h}");
                    yield return TextRule($"picker-campaign-{w}x{h}", Rule);
                    Picker.Close();
                    _campaignScreen.Close();
                    _versusDeck = null;
                    ShowVersus(0, 0);
                    yield return new WaitForSecondsRealtime(0.4f);
                    if (_scenes.Buttons.TryGetValue("Close scouting", out var closeIt)) closeIt();
                    yield return Frames(2);
                    _scenes.DebugOpenDeck();
                    yield return Frames(4);
                    yield return Press(Key.Tab); // the BORROW group in view
                    panel = Picker.DebugPanelOnScreen;
                    inside = panel is Rect q && q.xMin >= -0.5f && q.yMin >= -0.5f && q.xMax <= Screen.width + 0.5f && q.yMax <= Screen.height + 0.5f;
                    pitch = Picker.DebugPitch;
                    sizes.Add($"versus: panel {panel}, pitch {pitch}");
                    fits &= inside && pitch >= 44 && Picker.DebugRows().Any(r => r.StartsWith("# BORROW A RECIPE"));
                    yield return Shot($"versus-{w}x{h}");
                    yield return TextRule($"picker-versus-{w}x{h}", Rule);
                    Picker.Close();
                    if (_scenes.Buttons.TryGetValue("Back", out var vb)) vb();
                    yield return Frames(2);
                    _campaignScreen.Close();
                }
            }
            finally
            {
                Screen.SetResolution(width0, height0, mode0);
            }
            yield return new WaitForSecondsRealtime(1.0f);
            Report($"6. the panel is on screen with rows 44 apart at three sizes ({string.Join("; ", sizes)}); the text rule: {(rulesOk ? "clean" : string.Join("; ", ruleNotes.Take(4)))}",
                fits && rulesOk && sizes.Count == 6);

            // ---- Recipe Book rows: a fresh save ----------------------------------------------------------------------------
            _campaignScreen.Close();
            _campaign.Start(CampaignState.Starters[0]);
            profile = _campaign.Profile!;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            circuits = _campaign.Circuits;
            pool = RecipeBook.All(circuits).Where(r => !r.Former && MatchOf(r) != null && _library.Contains(r.Deck)).ToList();
            var later = pool.Where(r => r.Circuit == 3).Take(2).ToList();
            var earlier = pool.FirstOrDefault(r => r.Circuit == 1);
            foreach (var r in later) { var at = MatchOf(r)!.Value; profile.MatchWins[Profile.MatchKey(at.c, at.m)] = 1; }
            RecipeBook.Stamp(circuits, profile);
            if (earlier != null) { var at = MatchOf(earlier)!.Value; profile.MatchWins[Profile.MatchKey(at.c, at.m)] = 1; }
            RecipeBook.Stamp(circuits, profile);
            _campaign.Save();
            PlayerPrefs.DeleteKey("recipebook.order"); // a player who never chose: Newest
            _recipeBook.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            var groups = _recipeBook.DebugGroups;
            var newKeys = groups.FirstOrDefault(g => g.StartsWith("NEW: "))?.Substring(5).Split(new[] { ", " }, StringSplitOptions.None).ToList() ?? new List<string>();
            Report($"RB1. two wins in a later circuit, then one in an earlier: Newest lists the earlier circuit's recipe first (NEW: {string.Join(", ", newKeys)}; want {earlier?.Key} first)",
                later.Count == 2 && earlier != null && _recipeBook.DebugOrder == RecipeOrder.Newest && newKeys.FirstOrDefault() == earlier.Key && newKeys.Count == 3
                && newKeys.Skip(1).SequenceEqual(later.AsEnumerable().Reverse().Select(r => r.Key)));
            // RB3: opens at the top on the first NEW row; locked after unlocked; MY RECIPES between; the Import button in the header.
            var names = groups.Select(g => g.Split(':')[0]).ToList();
            var lockedKeys = groups.FirstOrDefault(g => g.StartsWith("LOCKED: "))?.Substring(8).Split(new[] { ", " }, StringSplitOptions.None).ToList() ?? new List<string>();
            var importRt = _recipeBook.DebugImportButton;
            float importBottom = -importRt.anchoredPosition.y + importRt.sizeDelta.y;
            Report($"RB3. it opens at the top ({_recipeBook.DebugScrollTop:0.###}) on the first NEW row ({_recipeBook.DebugSelectedKey}); groups {string.Join(" / ", names)}; "
                   + $"{lockedKeys.Count} locked rows after the unlocked ones; MY RECIPES at {_recipeBook.DebugMineTop:0} px; Import .ydk in the header (to y {importBottom:0})",
                _recipeBook.DebugScrollTop >= 0.999f && _recipeBook.DebugSelectedKey == newKeys.FirstOrDefault() && names.SequenceEqual(new[] { "NEW", "LOCKED" })
                && lockedKeys.Count > 0 && lockedKeys.All(k => !RecipeBook.IsUnlocked(RecipeBook.All(circuits).First(r => r.Key == k), circuits, profile))
                && _recipeBook.DebugMineTop > 0 && importBottom <= 90);
            float rbW0 = Screen.width;
            yield return Shot("recipebook-newest");
            yield return TextRule("picker-recipebook-newest", Report);
            // A seen row stays in NEW until the book opens again.
            yield return Press(Key.DownArrow);
            yield return Frames(3);
            var seenKey = _recipeBook.DebugSelectedKey;
            var seenRecipe = RecipeBook.All(circuits).FirstOrDefault(r => r.Key == seenKey);
            bool seenNow = seenRecipe != null && profile.Seen.Contains(RecipeBook.SeenKey(seenRecipe));
            var groupWhile = _recipeBook.DebugGroupOf(seenKey);
            _recipeBook.Close();
            _recipeBook.Open();
            yield return Frames(3);
            var groupAfter = _recipeBook.DebugGroupOf(seenKey);
            Report($"RB3. a NEW row seen ({seenKey}: seen {seenNow}) stays in {groupWhile} while browsing, and is in {groupAfter} at the next open",
                seenKey == newKeys.ElementAtOrDefault(1) && seenNow && groupWhile == "NEW" && groupAfter == "UNLOCKED");
            // The order switch: O steps it, F2 too; it's kept (PlayerPrefs) for the next open.
            yield return Press(Key.O);
            var afterO = _recipeBook.DebugOrder;
            _recipeBook.Close();
            _recipeBook.Open();
            yield return Frames(3);
            var kept = _recipeBook.DebugOrder;
            int pref = PlayerPrefs.GetInt("recipebook.order", -1);
            yield return Press(Key.F2);
            var afterF2 = _recipeBook.DebugOrder;
            var circuitGroups = _recipeBook.DebugGroups;
            var circuitWant = RecipeBook.All(circuits).Where(r => !r.Former || RecipeBook.IsUnlocked(r, circuits, profile)).Select(r => r.Key).ToList();
            bool circuitLikeToday = circuitGroups.Count == 1 && circuitGroups[0] == ": " + string.Join(", ", circuitWant) && _recipeBook.DebugMineTop == 0;
            yield return Shot("recipebook-circuit");
            Report($"RB3. O steps Newest to {afterO}, kept at the next open ({kept}, saved {pref}); F2 to {afterF2}: today's order with MY RECIPES first ({circuitLikeToday})",
                afterO == RecipeOrder.Strongest && kept == RecipeOrder.Strongest && pref == 1 && afterF2 == RecipeOrder.Circuit && circuitLikeToday);
            void Unread() { foreach (var r in RecipeBook.Unlocked(circuits, profile)) profile.Seen.Remove(RecipeBook.SeenKey(r)); }
            // C. Strongest and Circuit: the book opens on the first unlocked recipe not opened yet (not row 0, here read already).
            foreach (var order in new[] { RecipeOrder.Strongest, RecipeOrder.Circuit })
            {
                _recipeBook.DebugSetOrder(order);
                _recipeBook.Close();
                Unread();
                var flat = RecipeBook.Ordered(circuits, profile, order, r => _campaign.Ratings.TryGetValue(r.Deck, out var elo) ? (int?)Mathf.RoundToInt((float)elo) : null).SelectMany(g => g.Rows).ToList();
                var firstOpen = flat.FirstOrDefault(r => RecipeBook.IsUnlocked(r, circuits, profile));
                if (firstOpen != null) profile.Seen.Add(RecipeBook.SeenKey(firstOpen));
                var wantC = flat.FirstOrDefault(r => RecipeBook.IsUnlocked(r, circuits, profile) && !profile.Seen.Contains(RecipeBook.SeenKey(r)));
                _recipeBook.Open();
                yield return Frames(3);
                Report($"C. in {order} order the book opens on the first unlocked recipe not opened yet ({_recipeBook.DebugSelectedKey}; want {wantC?.Key}; row 1 is {flat.FirstOrDefault()?.Key})",
                    wantC != null && _recipeBook.DebugSelectedKey == wantC.Key && flat.FirstOrDefault()?.Key != wantC.Key);
            }
            // C. With the book's buy question up, the pad's View and the O key leave the order alone.
            DebugSetDp(profile, 400_000);
            _recipeBook.DebugSetOrder(RecipeOrder.Newest);
            _recipeBook.Close();
            _recipeBook.Open();
            yield return Frames(3);
            bool asked = _recipeBook.DebugAskPack();
            var question = _recipeBook.DebugConfirm;
            pad = InputSystem.AddDevice<Gamepad>("PickerCheckPadBook");
            pad.MakeCurrent();
            yield return PadPress(GamepadButton.Select);
            yield return Press(Key.O);
            var orderUnder = _recipeBook.DebugOrder;
            bool stillAsked = _recipeBook.DebugConfirm.Length > 0;
            _recipeBook.DebugCloseConfirm();
            yield return Frames(3);
            yield return PadPress(GamepadButton.Select);
            var orderFree = _recipeBook.DebugOrder;
            InputSystem.RemoveDevice(pad);
            pad = null;
            Report($"C. under the buy question (\"{Regex.Replace(question, "<.*?>", "")}\") View and O leave the order {orderUnder}, the question still up ({stillAsked}); with it gone View steps it ({orderFree})",
                asked && orderUnder == RecipeOrder.Newest && stillAsked && orderFree == RecipeOrder.Strongest);
            _recipeBook.DebugSetOrder(RecipeOrder.Newest);
            // The Recipe Book in Newest order at 1280x800 and 1920x1080 (its NEW rows unread again for the shots).
            try
            {
                Screen.SetResolution(1280, 800, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
                _recipeBook.Close();
                Unread();
                _recipeBook.Open();
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("recipebook-newest-1280x800");
                yield return TextRule("picker-recipebook-1280x800", Report);
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
                _recipeBook.Close();
                Unread();
                _recipeBook.Open();
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("recipebook-newest-1920x1080");
            }
            finally
            {
                Screen.SetResolution(width0, height0, mode0);
            }
            yield return new WaitForSecondsRealtime(1.0f);
            _recipeBook.Close();
            Debug.Log($"picker check: note the first Recipe Book shot was at {rbW0} px wide");

            // RB2 (the app's side): a save with no stamps loads stamped in circuit order, written with the next save.
            profile.RecipeStamps.Clear();
            profile.RecipeSeq = 0;
            _campaign.Save();
            var copy = Path.Combine(folder, "nostamps.sav");
            File.Copy(_campaign.SavePath, copy, overwrite: true);
            bool hadLines = File.ReadAllText(copy).Contains("recipeat");
            _campaign.DebugLoadSave(copy);
            var loaded = _campaign.Profile!;
            var unlockedNow = RecipeBook.Unlocked(circuits, loaded);
            var stamps = unlockedNow.Select(r => RecipeBook.StampOf(r, loaded)).ToList();
            _campaign.Save();
            bool written = File.ReadAllText(_campaign.SavePath).Contains("recipeat");
            Report($"RB2. a save with no stamps ({!hadLines}) loads with every unlocked recipe stamped in circuit order ({string.Join(", ", stamps)}), written at the next save ({written})",
                !hadLines && stamps.Count == 3 && stamps.All(n => n > 0) && stamps.SequenceEqual(stamps.OrderBy(n => n)) && written);

            // ---- G. -pickersave: a copy of a real save in the Recipe Book's Newest order --------------------------------------
            if (ownerSave.Length == 0) Debug.Log("picker check: note no -pickersave given");
            else
            {
                var shaBefore = FileSha(ownerSave);
                var originalText = File.ReadAllText(ownerSave);
                var noticeBeforeG = _campaign.AlleyNotice;
                _campaign.AlleyNotice = ""; // so the notice read below is this load's own (put back right after it is read)
                bool loadedG = _campaign.DebugLoadSave(ownerSave); // copies it into this run's -mods save slot, then loads it as a launch does
                var saveP = _campaign.Profile;
                // JAK-190: a copy written mid-duel has a "liveduel" line; the load settles that duel as a loss by design (LiveDuels.Settle,
                // CampaignState.AfterLiveLoad) and clears the line, with its notice. Only then may that one line go.
                var loadNotice = _campaign.AlleyNotice;
                _campaign.AlleyNotice = noticeBeforeG; // the later rows see the notice as it was before row G
                if (loadNotice.Length > 0) Debug.Log($"picker check: pickersave: the load's notice: {loadNotice}");
                if (!loadedG || saveP == null) Report($"G. the -pickersave copy loads as a save ({ownerSave})", false);
                else
                {
                    // Saved at once: the load path's own text, compared with the copy's (the new lines aside) before the book is opened.
                    static bool New(string line) => line.StartsWith("recipeat ") || line.StartsWith("recipeseq ") || line.StartsWith("deckused ");
                    List<string> Lines(string text) => text.Replace("\r\n", "\n").Split('\n').Where(l => !New(l)).ToList();
                    _campaign.Save();
                    var before = Lines(originalText);
                    var atLoad = Lines(File.ReadAllText(_campaign.SavePath));
                    // Line by line as multisets: a line the copy has twice and the save once is one line gone (Except would drop it).
                    static List<string> Minus(List<string> a, List<string> b)
                    {
                        var left = b.GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
                        var rest = new List<string>();
                        foreach (var l in a)
                            if (left.TryGetValue(l, out int n) && n > 0) left[l] = n - 1;
                            else rest.Add(l);
                        return rest;
                    }
                    var gone = Minus(before, atLoad);
                    var added = Minus(atLoad, before);
                    foreach (var l in gone) Debug.Log($"picker check: pickersave line only in the copy: {l}");
                    foreach (var l in added) Debug.Log($"picker check: pickersave line only in the save written at load: {l}");
                    // A real old save also runs the load path's older migrations (the Scorebook backfill, the Champion's keys, the calendar's
                    // first day): those add lines and may replace a value ("dp"). What must hold here: no line of the copy is lost unless a
                    // line with the same key replaces it. (The exact "nothing but the new lines" rule is --campaign-test's recipe order row 2.)
                    static string KeyOf(string line) => line.Split(' ')[0];
                    var lost = gone.Where(l => !added.Any(a => KeyOf(a) == KeyOf(l))).ToList();
                    // The live duel's line, gone because the load settled it (one line at most: a save has one live duel). It goes only
                    // when the save has no live duel now and the load's notice carries LiveDuels.Settle's own words for that line's match:
                    // "You left your match against <opponent> mid-duel. That counts as a loss." (the alley's ante and bracket settles say
                    // "You left <table>" / "You left the <bracket>", so they can't stand in). Circuit and Tag Cup lines name their
                    // opponent from the data; for other kinds the words are required without the name (logged). Anything else lost fails.
                    string? OpponentOf(string line)
                    {
                        var f = line.Split(' ');
                        if (f.Length < 4 || !int.TryParse(f[2], out int e) || !int.TryParse(f[3], out int m)) return null;
                        if (f[1] == LiveDuels.Circuit && e >= 0 && e < circuits.All.Count && m >= 0 && m < circuits.All[e].Matches.Count)
                            return circuits.All[e].Matches[m].Character.Name;
                        if (f[1] == LiveDuels.TagCup && e >= 0 && e < circuits.TagCups.Count && m >= 0 && m < circuits.TagCups[e].Matches.Count)
                        {
                            var (lead, partner) = circuits.TagCups[e].Matches[m];
                            return $"{lead.Character.Name} & {partner.Character.Name}";
                        }
                        return null;
                    }
                    var settledLive = new List<string>();
                    if (saveP.LiveDuel == null && lost.FirstOrDefault(l => KeyOf(l) == "liveduel") is string liveLine)
                    {
                        var opponent = OpponentOf(liveLine);
                        if (opponent == null) Debug.Log($"picker check: pickersave: no opponent named from \"{liveLine}\" (kind not tied): the settle's words alone are required");
                        bool said = loadNotice.Contains(opponent == null ? "You left your match against " : $"You left your match against {opponent} mid-duel. That counts as a loss.");
                        if (said) { settledLive.Add(liveLine); lost.Remove(liveLine); }
                    }
                    string settledNote = settledLive.Count > 0 ? $"; the live duel's line ({settledLive[0]}) settled at load as a loss, by design, its notice naming the match" : "";
                    Report($"G. loaded and saved at once, no line of the copy is lost ({gone.Count - lost.Count - settledLive.Count} replaced by a line of the same key, {lost.Count} lost{(lost.Count > 0 ? ": " + string.Join(" / ", lost.Take(5)) : "")}{settledNote}; {added.Count} added by the load path's migrations, listed above)",
                        lost.Count == 0);
                    var unlockedG = RecipeBook.Unlocked(circuits, saveP);
                    Debug.Log($"picker check: pickersave: loaded, {unlockedG.Count} recipes unlocked, {unlockedG.Count(r => RecipeBook.StampOf(r, saveP) > 0)} stamped");
                    PlayerPrefs.SetInt("recipebook.order", 0);
                    _recipeBook.Open();
                    yield return new WaitForSecondsRealtime(0.4f);
                    var listed = _recipeBook.DebugRecipes.ToList();
                    for (int i = 0; i < listed.Count && i < 12; i++)
                    {
                        var r = listed[i];
                        Debug.Log($"picker check: pickersave row {i + 1}: {_recipeBook.DebugGroupOf(r.Key)} | {(RecipeBook.IsUnlocked(r, circuits, saveP) ? DeckTitle(r.Deck) : "???")} | {r.Owner.Name} | {(r.Gift ? r.Where : circuits.All[r.Circuit].Name)} | {RecipeBook.StampOf(r, saveP)}");
                    }
                    // (A gift of Kit's is from no circuit and stamped whenever its secret was found: these rows are about the decks won.)
                    var firstOpenG = listed.FirstOrDefault(r => !r.Gift && RecipeBook.IsUnlocked(r, circuits, saveP));
                    int latest = unlockedG.Where(r => !r.Gift).Select(r => r.Circuit).DefaultIfEmpty(-1).Max();
                    bool descending = true;
                    foreach (var groupName in new[] { "NEW", "UNLOCKED" })
                    {
                        var st = listed.Where(r => !r.Gift && _recipeBook.DebugGroupOf(r.Key) == groupName).Select(r => RecipeBook.StampOf(r, saveP)).ToList();
                        for (int i = 1; i < st.Count; i++) descending &= st[i] < st[i - 1];
                        Debug.Log($"picker check: pickersave {groupName}: stamps {string.Join(", ", st.Take(20))}{(st.Count > 20 ? " ..." : "")}");
                    }
                    Report($"G. Newest on the copy: the first unlocked row is from the latest circuit with an unlock ({(firstOpenG == null ? "none" : circuits.All[firstOpenG.Circuit].Name)}; latest {(latest >= 0 ? circuits.All[latest].Name : "none")}); stamps strictly descending down NEW, then UNLOCKED ({descending}); gifts left out: {unlockedG.Count(r => r.Gift)}",
                        firstOpenG != null && firstOpenG.Circuit == latest && descending);
                    try
                    {
                        Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                        _recipeBook.Close();
                        _recipeBook.Open();
                        yield return new WaitForSecondsRealtime(0.4f);
                        yield return Shot("ownersave-recipebook-1920x1080");
                        // (The book stays open for the second size: closing it here let the save's waiting story scene play over the shot.)
                        Screen.SetResolution(1280, 800, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.6f);
                        yield return Shot("ownersave-recipebook-1280x800");
                    }
                    finally { RestoreWindow(); }
                    yield return new WaitForSecondsRealtime(1.0f);
                    _recipeBook.Close();
                    // Saved again after browsing: what opening the book added (a NEW recipe shown is marked seen, as for a player).
                    _campaign.Save();
                    var afterBook = Lines(File.ReadAllText(_campaign.SavePath));
                    foreach (var l in afterBook.Except(atLoad).Take(10)) Debug.Log($"picker check: pickersave note the book's opening added: {l}");
                    foreach (var l in atLoad.Except(afterBook).Take(10)) Debug.Log($"picker check: pickersave note the book's opening removed: {l}");
                    bool shaSame = FileSha(ownerSave) == shaBefore;
                    Report($"G. the copy itself is unchanged (sha {(shaSame ? "same" : "CHANGED")}); only this run's -mods save was written", shaSame);
                }
            }

            // ==== P2 (JAK-73): the Free Duel, tag setup, bot test, Seen in duels, Tag Cup partner, Alley stake and editor recipe
            // Pickers. A fresh save: every circuit won (their duelists beaten, so MET and partners), the alley open. ================
            _scenes.Close();
            _campaignScreen.Close();
            _campaign.Start(CampaignState.Starters[0]);
            profile = _campaign.Profile!;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            circuits = _campaign.Circuits;
            // Nothing the section before left up stays over these screens (with -pickersave, the copy's waiting story).
            yield return ClearOverlaysForP2();
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                {
                    profile.MatchWins[Profile.MatchKey(c, m)] = 1;
                    var who = circuits.All[c].Matches[m].Character.Id;
                    profile.Wins[who] = (profile.Wins.TryGetValue(who, out var wins0) ? wins0 : 0) + 1;
                }
            RecipeBook.Stamp(circuits, profile);
            // One unlocked recipe you own all of (its cards given to the collection; no DP moves), so the recipe Picker has a row that builds.
            var ownedRecipe = RecipeBook.Unlocked(circuits, profile).Select(r => r.Deck).FirstOrDefault(_library.Contains);
            if (ownedRecipe != null)
                foreach (var code in _library.Load(ownedRecipe).Main.Concat(_library.Load(ownedRecipe).Extra))
                    profile.Collection.Add(code, Ygo.Engine.Data.Rarity.Common, 1, CopySource.Shop);
            _campaign.Save();
            List<string> Groups() => Picker.DebugRows().Where(r => r.StartsWith("# ")).Select(r => Regex.Replace(r.Substring(2), @" \d+$", "")).ToList();
            List<string> ItemsOf(string group)
            {
                var rows = Picker.DebugRows();
                int at = rows.FindIndex(r => Regex.Replace(r, @" \d+$", "") == "# " + group);
                return at < 0 ? new List<string>() : rows.Skip(at + 1).TakeWhile(r => !r.StartsWith("# ")).Where(r => !r.StartsWith("- "))
                    .Select(r => Regex.Replace(r, "^(✓ )?(NEW )?", "").Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
            }
            bool AZ(List<string> titles) => titles.SequenceEqual(titles.OrderBy(t => t, StringComparer.OrdinalIgnoreCase));
            string Ticked() => Regex.Replace(Picker.DebugRows().FirstOrDefault(r => r.StartsWith("✓ ")) ?? "", "^✓ (NEW )?", "").Split(new[] { " · " }, StringSplitOptions.None)[0];
            bool OnScreen(Rect? r) => r is Rect p && p.xMin >= -0.5f && p.yMin >= -0.5f && p.xMax <= Screen.width + 0.5f && p.yMax <= Screen.height + 0.5f;

            // ---- P2.A6 The Free Duel: CHOOSE A DUELIST and CHOOSE THEIR DECK ------------------------------------------------
            var free = FreeCharacters();
            int bot = free.First(i => _roster[i].Decks.Count(_allDecks.Contains) >= 2);
            _pickCharacter[0] = -1;
            _pickDeck[0] = _allDecks[0];
            _pickCharacter[1] = bot;
            _pickDeck[1] = DeckChoicesFor(1)[0];
            ShowFreeDuel();
            yield return new WaitForSecondsRealtime(0.5f);
            Put(park);
            var duelistBox = _scenes.DebugFreeBoxOnScreen("duelist1");
            if (duelistBox is Vector2 db1)
            {
                var under = new List<RaycastResult>();
                EventSystem.current?.RaycastAll(new PointerEventData(EventSystem.current) { position = db1 }, under);
                Debug.Log($"picker check: note P2 starts at {Screen.width}x{Screen.height}; under the duelist box: {string.Join(", ", under.Take(4).Select(h => h.gameObject.name + "@" + h.sortingOrder))}");
                yield return Click(db1);
            }
            yield return Frames(4);
            var metWant = free.Where(i => MetDuelist(_roster[i].Id)).Select(i => _roster[i].Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
            var met = ItemsOf("MET");
            var rest = ItemsOf("EVERYONE ELSE");
            Report($"P2.A6 the right seat's duelist box ({duelistBox}) opens CHOOSE A DUELIST ({Picker.DebugSpecId}): groups {string.Join(" / ", Groups())}, MET {met.Count} (want {metWant.Count}), EVERYONE ELSE {rest.Count}; "
                   + $"{met.Count + rest.Count} rows for {free.Count} duelists open in free play, no You; each group A-Z; {Ticked()} ticked",
                duelistBox != null && Picker.DebugSpecId == "free.duelist" && Picker.DebugTitle == "CHOOSE A DUELIST" && Groups().SequenceEqual(new[] { "MET", "EVERYONE ELSE" })
                && met.SequenceEqual(metWant) && met.Count + rest.Count == free.Count && AZ(met) && AZ(rest) && !Items().Contains("You") && Ticked() == _roster[bot].Name && Picker.DebugCursor == _roster[bot].Name);
            // A pick: the first of EVERYONE ELSE (Tab to its group, Enter): that duelist with their first deck; the left seat untouched.
            yield return Press(Key.End);
            var lastName = Picker.DebugCursor;
            yield return Press(Key.Enter);
            yield return Frames(4);
            var lastMatches = free.Where(i => _roster[i].Name == lastName).ToList();
            int lastIndex = lastMatches.Count > 0 ? lastMatches[0] : -2;
            Report($"P2.A6 End then Enter picks {lastName}: the right seat plays them ({(_pickCharacter[1] >= 0 ? _roster[_pickCharacter[1]].Name : "You")}) with their first deck ({_pickDeck[1]}); the left seat still You with {_pickDeck[0]}; the Free Duel still up ({_scenes.IsOpen})",
                lastName.Length > 0 && _pickCharacter[1] == lastIndex && _pickDeck[1] == DeckChoicesFor(1)[0] && _pickCharacter[0] == -1 && _pickDeck[0] == _allDecks[0] && !Picker.AnyOpen && _scenes.IsOpen);
            // Back to the bot with two decks of their own, by search; then the left seat's Picker has You first, ticked.
            _scenes.Buttons["duelist1"]();
            yield return Frames(4);
            yield return Type(_roster[bot].Name.ToLowerInvariant());
            var found = Picker.DebugCursor;
            yield return Press(Key.Enter);
            yield return Frames(4);
            _scenes.Buttons["duelist0"]();
            yield return Frames(4);
            var rows0 = Picker.DebugRows();
            Report($"P2.A6 typing finds {found} (now the right seat: {_pickCharacter[1] == bot}); the left seat's Picker starts \"{rows0.FirstOrDefault()}\" (You ticked, before MET)",
                found == _roster[bot].Name && _pickCharacter[1] == bot && rows0.FirstOrDefault()?.StartsWith("✓ You · ") == true && rows0.ElementAtOrDefault(1)?.StartsWith("# MET") == true);
            yield return Press(Key.Escape);
            yield return Frames(3);
            // Esc and a click on the dim change nothing.
            var before6 = (_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]);
            _scenes.Buttons["deck1"]();
            yield return Frames(4);
            yield return Press(Key.DownArrow);
            yield return Press(Key.Escape);
            yield return Frames(3);
            _scenes.Buttons["duelist1"]();
            yield return Frames(4);
            yield return Click(Picker.DebugOutsideOnScreen);
            yield return Frames(3);
            Report($"P2.A6 Esc (after a move) and a click on the dim close them with no change ({(_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]) == before6})",
                (_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]) == before6 && !Picker.AnyOpen && _scenes.IsOpen);
            // CHOOSE THEIR DECK: THEIR DECKS (the bot's own, in their order), then ALL DECKS (A-Z).
            var deckBox = _scenes.DebugFreeBoxOnScreen("deck1");
            Put(park);
            var openWatch = System.Diagnostics.Stopwatch.StartNew();
            if (deckBox is Vector2 dk1) yield return Click(dk1);
            openWatch.Stop();
            yield return Frames(4);
            var choices6 = DeckChoicesFor(1);
            var ownWant = _roster[bot].Decks.Where(_allDecks.Contains).Distinct().Select(CachedDeckTitle).ToList();
            var theirs = ItemsOf("THEIR DECKS");
            var allDecks = ItemsOf("ALL DECKS");
            Report($"P2.A6 the deck box ({deckBox}) opens CHOOSE THEIR DECK: THEIR DECKS {string.Join(", ", theirs)} (want {string.Join(", ", ownWant)}), ALL DECKS {allDecks.Count} A-Z ({AZ(allDecks)}); "
                   + $"{theirs.Count + allDecks.Count} rows for {choices6.Count} choices; {Ticked()} ticked; search shown {Picker.DebugSearchShown}",
                deckBox != null && Picker.DebugSpecId == "free.deck" && Picker.DebugTitle == "CHOOSE THEIR DECK" && theirs.SequenceEqual(ownWant) && AZ(allDecks)
                && theirs.Count + allDecks.Count == choices6.Distinct().Count() && Ticked() == CachedDeckTitle(_pickDeck[1]) && Picker.DebugSearchShown);
            Debug.Log($"picker check: timing the Free Duel deck Picker ({choices6.Count} decks) opened by its click in {openWatch.Elapsed.TotalMilliseconds:0} ms (click frames included)");
            // A pick in ALL DECKS: Ctrl+Down, Down, Enter.
            yield return Press(Key.LeftCtrl, Key.DownArrow);
            yield return Press(Key.DownArrow);
            var deckPick = Picker.DebugCursor;
            yield return Press(Key.Enter);
            yield return Frames(4);
            Report($"P2.A6 a deck picked in ALL DECKS ({deckPick}) is the right seat's ({CachedDeckTitle(_pickDeck[1])}); the duelist stays {_roster[_pickCharacter[1]].Name}; the side reads \"not one of their own\"",
                deckPick.Length > 0 && CachedDeckTitle(_pickDeck[1]) == deckPick && _pickCharacter[1] == bot && !_roster[bot].Decks.Contains(_pickDeck[1]) && !Picker.AnyOpen);
            // The dev panel's matchup arrows (A7) still step: the same handlers as before.
            var deckA7 = _pickDeck[1];
            CycleDeck(1, +1);
            var deckA7b = _pickDeck[1];
            CycleCharacter(1, +1);
            var charA7 = _pickCharacter[1];
            Report($"P2.A7 the dev panel's matchup arrows still step (deck {deckA7} -> {deckA7b}; duelist {_roster[bot].Name} -> {(charA7 >= 0 ? _roster[charA7].Name : "You")})",
                deckA7b != deckA7 && charA7 != bot && charA7 >= 0 && IsFreeCharacter(charA7));
            _pickCharacter[1] = bot;
            _pickDeck[1] = DeckChoicesFor(1)[0];
            _scenes.Close();

            // ---- P2.A8 The tag setup: the same two Pickers per seat, in front of its screen -------------------------------------
            _tagSetup.Open();
            yield return new WaitForSecondsRealtime(0.4f);
            Put(park);
            var lineup = _tagSetup.DebugLineup;
            var tagBox = _tagSetup.DebugBoxOnScreen(1, deck: false);
            if (tagBox is Vector2 tb) yield return Click(tb);
            yield return Frames(4);
            var tagRows = Picker.DebugRows();
            bool tagGroups = Groups().SequenceEqual(new[] { "MET", "EVERYONE ELSE" }) && !Items().Contains("You") && Items().Count == free.Count;
            int sortTag = Picker.View != null ? Picker.View.SortOrder : -1;
            // A click on a row (the Picker in front of the setup's canvas, order 34, takes it): the top of the list in view first.
            yield return Press(Key.Home);
            Put(park);
            var tagPickName = ItemsOf("MET").FirstOrDefault(n => n != (lineup.Characters[1] >= 0 ? _roster[lineup.Characters[1]].Name : "") && Picker.DebugRowOnScreen(n) != null) ?? "";
            var tagAt = Picker.DebugRowOnScreen(tagPickName);
            if (tagAt is Vector2 ta) yield return Click(ta);
            yield return Frames(4);
            int tagPicked = lineup.Characters[1];
            Report($"P2.A8 the partner seat's box ({tagBox}) opens CHOOSE A DUELIST over the setup (canvas {sortTag} > 34; MET / EVERYONE ELSE, no You: {tagGroups}); a click on {tagPickName} ({tagAt}) sets the seat ({(tagPicked >= 0 ? _roster[tagPicked].Name : "You")}) with their first deck ({lineup.Decks[1]})",
                tagBox != null && tagGroups && sortTag > 34 && tagAt != null && tagPicked >= 0 && _roster[tagPicked].Name == tagPickName && lineup.Decks[1] == DeckChoices(_roster[tagPicked])[0] && _tagSetup.IsOpen && !Picker.AnyOpen);
            _tagSetup.DebugOpenPicker(0, deck: false);
            yield return Frames(4);
            bool youFirst = Picker.DebugRows().FirstOrDefault()?.StartsWith("You · ") == true || Picker.DebugRows().FirstOrDefault()?.StartsWith("✓ You · ") == true;
            yield return Press(Key.Escape);
            yield return Frames(3);
            var tagDeckBox = _tagSetup.DebugBoxOnScreen(2, deck: true);
            if (tagDeckBox is Vector2 tdb) yield return Click(tdb);
            yield return Frames(4);
            bool tagDeckGroups = Groups().FirstOrDefault() == "THEIR DECKS" && Groups().LastOrDefault() == "ALL DECKS";
            yield return Press(Key.LeftCtrl, Key.DownArrow);
            var tagDeckPick = Picker.DebugCursor;
            var leadBefore = lineup.Characters[2];
            yield return Press(Key.Enter);
            yield return Frames(4);
            Report($"P2.A8 the first seat's Picker has You first ({youFirst}); the opponent's deck box ({tagDeckBox}) opens CHOOSE THEIR DECK ({tagDeckGroups}) and a pick in ALL DECKS ({tagDeckPick}) is that seat's deck ({CachedDeckTitle(lineup.Decks[2])}), its duelist kept",
                youFirst && tagDeckBox != null && tagDeckGroups && tagDeckPick.Length > 0 && CachedDeckTitle(lineup.Decks[2]) == tagDeckPick && lineup.Characters[2] == leadBefore && !Picker.AnyOpen);
            _tagSetup.Close();

            // ---- P2.A10 The editor's bot test, and A12 Seen in duels ------------------------------------------------------------
            {
                var seenLog = new Ygo.Engine.DeckBuilding.SeenLog(Path.Combine(_library.OwnFolder, "seen.txt"));
                var someCodes = _cardPack!.All.Where(c => c.Alias == 0).Select(c => c.Code).Take(9).ToList();
                var t0 = new DateTime(2026, 11, 20, 18, 30, 0);
                seenLog.AddDuel(t0, "Check Opponent A", "free duel", someCodes.Take(3).Select(c => (c, 1)));
                seenLog.AddDuel(t0.AddDays(1), "Check Opponent B", "campaign", someCodes.Skip(3).Take(3).Select(c => (c, 1)));
                seenLog.AddDuel(t0.AddDays(2), "Check Opponent C", "campaign", someCodes.Skip(6).Select(c => (c, 1)));
                seenLog.Write();
            }
            if (_campaignScreen.IsOpen) _campaignScreen.Close();
            _editor.Open(null);
            yield return new WaitForSecondsRealtime(0.6f);
            Put(park);
            var botBox = _editor.DebugOpponentBoxOnScreen(deck: false);
            if (botBox is Vector2 bbLog)
            {
                var under = new List<RaycastResult>();
                EventSystem.current?.RaycastAll(new PointerEventData(EventSystem.current) { position = bbLog }, under);
                Debug.Log($"picker check: note under the bot test's box: {string.Join(", ", under.Take(4).Select(h => h.gameObject.name + "@" + h.sortingOrder))}");
            }
            var bot0 = _editor.DebugOpponent;
            if (botBox is Vector2 bb) yield return Click(bb);
            yield return Frames(4);
            bool botGroups = Groups().SequenceEqual(new[] { "MET", "EVERYONE ELSE" }) && Items().Count == _roster.Count(p => _campaign.MayShow(p.Id)) && Ticked() == _roster[bot0.bot].Name;
            var botPickName = ItemsOf("EVERYONE ELSE").FirstOrDefault(n => n != _roster[bot0.bot].Name && _roster.Any(p => p.Name == n && p.Decks.Any(_library.Contains))) ?? "";
            var botAt = Picker.DebugRowOnScreen(botPickName);
            if (botAt == null && botPickName.Length > 0)
            {
                // (Out of view: found by typing.)
                yield return Type(botPickName.ToLowerInvariant());
                botAt = Picker.DebugRowOnScreen(botPickName);
            }
            if (botAt is Vector2 ba) yield return Click(ba);
            yield return Frames(4);
            var bot1 = _editor.DebugOpponent;
            var botP = bot1.bot >= 0 && bot1.bot < _roster.Count ? _roster[bot1.bot] : null;
            Report($"P2.A10 the bot test's box ({botBox}) opens CHOOSE A DUELIST with the whole roster, MET / EVERYONE ELSE, {_roster[bot0.bot].Name} ticked ({botGroups}); a click on {botPickName} makes it the bot ({botP?.Name}) with its own deck ({bot1.deck})",
                botBox != null && botGroups && botP?.Name == botPickName && botP.Decks.Contains(bot1.deck) && !Picker.AnyOpen && _editor.IsOpen);
            var botDeckBox = _editor.DebugOpponentBoxOnScreen(deck: true);
            if (botDeckBox is Vector2 bdb) yield return Click(bdb);
            yield return Frames(4);
            bool botDeckGroups = Groups().FirstOrDefault() == "THEIR DECKS" && Groups().LastOrDefault() == "ALL DECKS" && AZ(ItemsOf("ALL DECKS"));
            yield return Press(Key.End);
            var botDeckPick = Picker.DebugCursor;
            yield return Press(Key.Enter);
            yield return Frames(4);
            var bot2 = _editor.DebugOpponent;
            Report($"P2.A10 its deck box ({botDeckBox}) opens CHOOSE THEIR DECK ({botDeckGroups}); the last row ({botDeckPick}) picked is the bot's deck ({bot2.deck}), the bot kept",
                botDeckBox != null && botDeckGroups && botDeckPick.Length > 0 && !Picker.AnyOpen && bot2.bot == bot1.bot && bot2.deck != bot1.deck
                && DeckTitle(bot2.deck) == botDeckPick);
            // Under an open editor Picker the pad's B closes only it; LB / RB don't page the results.
            int page0 = _editor.ResultsPage;
            Put(park); // (the pointer off the box first: a click where the last Picker closed under it isn't seen as one)
            yield return Frames(3);
            if (botDeckBox is Vector2 bdb2) yield return Click(bdb2);
            yield return Frames(4);
            bool openForPad = Picker.DebugSpecId == "editor.bot.deck";
            pad = InputSystem.AddDevice<Gamepad>("PickerCheckPadEditor");
            pad.MakeCurrent();
            yield return Frames(2);
            yield return PadPress(GamepadButton.RightShoulder);
            yield return PadPress(GamepadButton.East);
            yield return Frames(3);
            Report($"P2.A10 under its deck Picker (open {openForPad}) the pad's RB moves the Picker, not the results (page {page0} -> {_editor.ResultsPage}); B closes the Picker only (shut {!Picker.AnyOpen}, the editor open {_editor.IsOpen})",
                openForPad && _editor.ResultsPage == page0 && !Picker.AnyOpen && _editor.IsOpen && _editor.DebugOpponent == bot2);
            InputSystem.RemoveDevice(pad);
            pad = null;
            // A12: Seen in duels' duel chip is a select box: "All 3 duels" first, then DUELS newest first.
            bool seenScope = _editor.DebugScope(3);
            yield return Frames(3);
            var seenBox = _editor.DebugSeenDuelBoxOnScreen;
            if (seenBox is Vector2 sb2) yield return Click(sb2);
            yield return Frames(4);
            var seenRows = Picker.DebugRows();
            var seenWant = new[] { "✓ All 3 duels · any opponent · ", "# DUELS 3", "Last duel · Check Opponent C · ", "The duel before · Check Opponent B · ", "3 duels back · Check Opponent A · " };
            bool seenOk = seenRows.Count == 5 && seenRows.Zip(seenWant, (r, wnt) => r.StartsWith(wnt)).All(x => x) && seenRows[2].EndsWith("22 Nov 18:30");
            var beforeAt = Picker.DebugRowOnScreen("The duel before");
            if (beforeAt is Vector2 bfa) yield return Click(bfa);
            yield return Frames(4);
            Report($"P2.A12 in Seen in duels ({seenScope}) the duel chip's box ({seenBox}) opens CARDS SEEN IN A DUEL: {string.Join(" | ", seenRows)}; a click on \"The duel before\" shows that duel ({_editor.DebugSeenDuelIndex}, {_editor.DebugScopeLabel})",
                seenScope && seenBox != null && Picker.DebugSpecId == "" && seenOk && beforeAt != null && _editor.DebugSeenDuelIndex == 1);
            _editor.DebugOpenSeenDuelPicker();
            yield return Frames(4);
            var seenTick = Ticked();
            yield return Press(Key.Escape);
            yield return Frames(3);
            Report($"P2.A12 it opens again on that duel ({seenTick}); Esc keeps it ({_editor.DebugSeenDuelIndex})", seenTick == "The duel before" && _editor.DebugSeenDuelIndex == 1 && !Picker.AnyOpen);
            _editor.DebugScope(0);
            // The editor closing takes its own Picker with it (the bot's here), never another screen's.
            if (_editor.DebugOpponentBoxOnScreen(deck: false) is Vector2 bb3) { Put(park); yield return Frames(2); yield return Click(bb3); }
            yield return Frames(3);
            bool botOpenBefore = Picker.DebugSpecId == "editor.bot";
            var botBeforeClose = _editor.DebugOpponent;
            _editor.Close();
            yield return Frames(3);
            bool botShut = !Picker.AnyOpen;
            _editor.Open(null);
            yield return new WaitForSecondsRealtime(0.4f);
            OpenSynthetic(Synthetic(5));
            yield return Frames(3);
            _editor.Close();
            yield return Frames(3);
            bool otherKept = Picker.DebugSpecId == "check";
            Picker.Close();
            yield return Frames(2);
            Report($"P2.A10 closing the editor shuts its open bot Picker ({botOpenBefore} -> shut {botShut}; the bot unchanged {_editor.DebugOpponent == botBeforeClose}) and leaves another screen's Picker open ({otherKept})",
                botOpenBefore && botShut && otherKept && _editor.DebugOpponent == botBeforeClose);

            // ---- P2.A4 The Tag Cup's partner ------------------------------------------------------------------------------------
            int cupP = Enumerable.Range(0, circuits.TagCups.Count).DefaultIfEmpty(-1).First();
            var partners = _campaign.TagPartnerChoices();
            if (cupP < 0 || partners.Count < 4) Report($"P2.A4 a Tag Cup with partners to choose ({cupP}, {partners.Count})", false);
            else
            {
                // A save that never chose a partner: the Picker ticks the partner the cup shows, and starts there.
                profile.TagPartner = "";
                _campaign.Save();
                _campaignScreen.DebugShowTagCup(cupP);
                yield return new WaitForSecondsRealtime(0.3f);
                var (shownId, _) = _campaignScreen.DebugPickPartner("");
                var shownName = partners.FirstOrDefault(p => p.Id == shownId)?.Name ?? "?";
                _campaignScreen.DebugOpenPartnerPicker();
                yield return Frames(4);
                var tickNone = Ticked();
                var cursorNone = Picker.DebugCursor;
                Picker.Close();
                yield return Frames(2);
                Report($"P2.A4 on a save with no partner chosen (\"{profile.TagPartner}\") the Picker ticks the partner the cup shows ({tickNone}; shown {shownName}) and its cursor starts there ({cursorNone})",
                    shownId.Length > 0 && tickNone == shownName && cursorNone == shownName && profile.TagPartner == "");
                profile.TagPartner = partners[0].Id;
                _campaign.Save();
                _campaignScreen.DebugShowTagCup(cupP);
                yield return new WaitForSecondsRealtime(0.4f);
                Put(park);
                var partnerBox = _campaignScreen.DebugPartnerBoxOnScreen;
                if (partnerBox is Vector2 pb) yield return Click(pb);
                yield return Frames(4);
                var avail = ItemsOf("AVAILABLE");
                var availWant = partners.Select(p => p.Name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
                var prow = Picker.DebugRows().FirstOrDefault(r => r.StartsWith("✓ ")) ?? "";
                Report($"P2.A4 the partner box ({partnerBox}) opens CHOOSE A PARTNER: one group AVAILABLE, {avail.Count} A-Z (want {availWant.Count}); {partners[0].Name} ticked (\"{prow}\": their deck, their bond)",
                    partnerBox != null && Picker.DebugSpecId == "tag.partner" && Groups().SequenceEqual(new[] { "AVAILABLE" }) && avail.SequenceEqual(availWant)
                    && prow.StartsWith($"✓ {partners[0].Name} · {_campaign.DeckTitle(_campaign.PartnerDeck(partners[0]))} · "));
                // Esc and the dim change nothing; a click on the third row picks it (saved), and the cup shows them with their deck.
                yield return Press(Key.Escape);
                yield return Frames(3);
                _campaignScreen.DebugOpenPartnerPicker();
                yield return Frames(4);
                yield return Click(Picker.DebugOutsideOnScreen);
                yield return Frames(3);
                bool keptP = profile.TagPartner == partners[0].Id && !Picker.AnyOpen;
                _campaignScreen.DebugOpenPartnerPicker();
                yield return Frames(4);
                yield return Press(Key.Home); // the top of the list in view
                Put(park);
                var thirdP = avail.ElementAtOrDefault(2) ?? "";
                var thirdPAt = Picker.DebugRowOnScreen(thirdP);
                if (thirdPAt is Vector2 tpa) yield return Click(tpa);
                yield return Frames(4);
                var chosen = partners.FirstOrDefault(p => p.Name == thirdP);
                var savedP = Profile.Load(_campaign.SavePath);
                Report($"P2.A4 Esc and the dim keep {partners[0].Name} ({keptP}); a click on the third row ({thirdP}) is your partner ({profile.TagPartner}, saved {savedP?.TagPartner}) and the cup shows their deck ({_campaignScreen.DebugPartnerDeck})",
                    keptP && chosen != null && profile.TagPartner == chosen.Id && savedP?.TagPartner == chosen.Id && _campaignScreen.DebugPartnerDeck == _campaign.PartnerDeck(chosen) && !Picker.AnyOpen);
                var (viaDebug, _) = _campaignScreen.DebugPickPartner(partners[1].Id);
                Report($"P2.A4 DebugPickPartner still picks ({viaDebug}; want {partners[1].Id})", viaDebug == partners[1].Id && profile.TagPartner == partners[1].Id);
            }
            _campaignScreen.Close();

            // ---- P2.A2 Orvel's stake ------------------------------------------------------------------------------------------
            {
                var data = _campaign.AlleyData;
                var ctx = _campaign.AlleyContext;
                int orvel = data != null ? data.IndexOf("orvels-table") : -1;
                if (!_campaign.AlleyReady || ctx == null || orvel < 0) Report("P2.A2 the alley's data is installed (Orvel's Table)", false);
                else
                {
                    profile.AlleyOpen = true;
                    profile.LibraryOpen = true;
                    foreach (var id in new[] { "dumpster-row", "basement", "black-market" })
                    {
                        if (!profile.AlleyTables.TryGetValue(id, out var st)) profile.AlleyTables[id] = st = new AlleyTableState();
                        st.Cleared = true;
                    }
                    var orvelOpp = BackAlley.IsUnlocked(profile, data, orvel) ? _campaign.AlleySeat(orvel, 1) : null;
                    if (orvelOpp != null)
                    {
                        // Fourteen spare slabs Orvel would match (copies of his binder's), so the search shows.
                        var binder = Ante.Binder(profile, orvelOpp.Binder, ctx).Cards.ToList();
                        for (int k = 0; k < 14 && binder.Count > 0; k++)
                        {
                            var st = binder[k % binder.Count];
                            profile.Collection.Insert(new CardCopy
                            {
                                Code = st.Code, Rarity = st.Rarity, Grade = st.Grade, Slab = st.Slab, Floor = st.Slab, Seed = st.Seed, Id = profile.Collection.NextId++,
                                Source = CopySource.Pack, Paid = Ante.Value(st, ctx),
                            });
                        }
                    }
                    foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
                    _campaign.Save();
                    _versusDeck = null;
                    ShowAlleyVersus(orvel, null);
                    yield return new WaitForSecondsRealtime(0.6f);
                    Put(park);
                    if (_scenes.Buttons.TryGetValue("Close scouting", out var closeScoutA)) { closeScoutA(); yield return Frames(3); }
                    yield return Shot("stake-versus");
                    var spares = _orvelChoices.ToList();
                    var stakeAt = _stakeBox != null && _stakeBox.gameObject.activeInHierarchy ? Centre(_stakeBox) : (Vector2?)null;
                    var pick0 = _orvelPick;
                    var deck0A = _versusDeck;
                    if (stakeAt is Vector2 sa)
                    {
                        // (What the pointer is over there, for the log.)
                        var under = new List<RaycastResult>();
                        EventSystem.current?.RaycastAll(new PointerEventData(EventSystem.current) { position = sa }, under);
                        Debug.Log($"picker check: note under the stake box's centre: {string.Join(", ", under.Take(4).Select(h => h.gameObject.name + "@" + h.sortingOrder))}");
                        yield return Click(sa);
                    }
                    yield return Frames(4);
                    var spareRows = Picker.DebugRows();
                    var spareTitles = Items();
                    var spareWant = spares.Select(c => _cardPack!.Get(c.Code)?.Name ?? c.Code.ToString()).ToList();
                    var values = spareRows.Where(r => !r.StartsWith("# ")).Select(r => int.TryParse(Regex.Match(r, @"([\d,]+) DP$").Groups[1].Value.Replace(",", ""), out var v) ? v : -1).ToList();
                    Report($"P2.A2 the stake's box ({stakeAt}) opens CHOOSE YOUR STAKE: \"{spareRows.FirstOrDefault()}\", {spareTitles.Count} spare cards in the picker's order (cheapest first: {values.SequenceEqual(values.OrderBy(v => v))}), the staked one ticked ({Ticked()}); no arrows on the chip; search {Picker.DebugSearchShown}",
                        stakeAt != null && Picker.DebugSpecId == "alley.stake" && spareRows.FirstOrDefault() == $"# SPARE CARDS {spares.Count}" && spareTitles.SequenceEqual(spareWant)
                        && values.All(v => v > 0) && values.SequenceEqual(values.OrderBy(v => v)) && pick0 != null && spareRows.Count(r => r.StartsWith("✓ ")) == 1
                        && Picker.DebugSearchShown && spares.Count >= 13);
                    yield return Shot("stake-picker");
                    yield return Press(Key.Escape);
                    yield return Frames(3);
                    bool stakeKept = _orvelPick == pick0 && _scenes.IsOpen;
                    _scenes.Buttons["stake"]();
                    yield return Frames(4);
                    yield return Press(Key.DownArrow);
                    yield return Press(Key.DownArrow);
                    var stakePick = Picker.DebugCursor;
                    int stakeIdx = spares.IndexOf(pick0!) + 2;
                    yield return Press(Key.Enter);
                    yield return new WaitForSecondsRealtime(0.4f);
                    Report($"P2.A2 Esc keeps your card ({stakeKept}); two rows down and Enter stakes {stakePick} ({(_orvelPick != null ? _cardPack!.Get(_orvelPick.Code)?.Name : "none")}, the {stakeIdx + 1}th spare), the versus redrawn with your deck kept ({_versusDeck}) and no Scout pop ({_scenes.ScoutingOpen})",
                        stakeKept && _orvelPick == spares.ElementAtOrDefault(stakeIdx) && _scenes.IsOpen && _versusDeck == deck0A && !_scenes.ScoutingOpen && !Picker.AnyOpen);
                    var beforeStep = _orvelPick;
                    if (_scenes.Buttons.TryGetValue("stake>", out var stepStake)) stepStake();
                    yield return Frames(3);
                    Report($"P2.A2 the stake> hook still steps ({_orvelPick != beforeStep})", _orvelPick != beforeStep && _orvelPick == spares.ElementAtOrDefault(stakeIdx + 1));
                    _scenes.Close();
                    UiTheme.Place = Place.MainStreet;
                }
            }

            // ---- P2 layout: each P2 Picker at 1280x720, 1280x800 and 1920x1080 (on screen, the text rule), and the shots ---------
            var sizes2 = new List<string>();
            bool fits2 = true;
            bool footerFits = true;
            var footerNotes = new List<string>();
            rulesOk = true;
            ruleNotes.Clear();
            IEnumerator Measure(string what, int w, int h, bool shot)
            {
                var panel = Picker.DebugPanelOnScreen;
                bool inside = Picker.AnyOpen && OnScreen(panel) && (Picker.DebugPitch >= 44 || Items().Count < 2);
                fits2 &= inside;
                if (!inside) sizes2.Add($"{what} at {w}x{h}: panel {panel}, pitch {Picker.DebugPitch}");
                if (shot && (w, h) != (1280, 720)) yield return Shot($"{what}-{w}x{h}");
                yield return TextRule($"picker-{what}-{w}x{h}", Rule);
            }
            try
            {
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    Screen.SetResolution(w, h, FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    Put(park);
                    // The Free Duel's two Pickers.
                    ShowFreeDuel();
                    yield return new WaitForSecondsRealtime(0.4f);
                    _scenes.Buttons["duelist1"]();
                    yield return Frames(4);
                    yield return Measure("free-duelist", w, h, shot: true);
                    Picker.Close();
                    _scenes.Buttons["deck1"]();
                    yield return Frames(4);
                    yield return Measure("free-deck", w, h, shot: true);
                    Picker.Close();
                    _scenes.Close();
                    // The tag setup's.
                    _tagSetup.Open();
                    yield return Frames(3);
                    _tagSetup.DebugOpenPicker(1, deck: false);
                    yield return Frames(4);
                    yield return Measure("tag-duelist", w, h, shot: false);
                    Picker.Close();
                    _tagSetup.Close();
                    // The Tag Cup's partner.
                    if (cupP >= 0)
                    {
                        _campaignScreen.DebugShowTagCup(cupP);
                        yield return new WaitForSecondsRealtime(0.3f);
                        _campaignScreen.DebugOpenPartnerPicker();
                        yield return Frames(4);
                        yield return Measure("tag-partner", w, h, shot: true);
                        Picker.Close();
                        _campaignScreen.Close();
                    }
                    // The editor's recipe Picker with real recipes (every circuit's unlocked), searched; and Build as a new deck.
                    _editor.Open(profile.Deck, EditorCollection(profile.Deck), _campaign.ListFor(0)?.Name, _campaign.CircuitTexts(0));
                    yield return new WaitForSecondsRealtime(0.5f);
                    _editor.DebugResetRecipes();
                    if (w == 1920)
                    {
                        // What opening it costs on this save (the recipes worked out, every row built), cold and warm.
                        // The FIRST cold open is judged (what the player feels; the later ones only logged: they are warmer, the
                        // JIT and the files cached); the warm opens the best of three. Over a limit, relaxed only when the
                        // calibration timed around the section shows the machine loaded (DuelController.CheckWaits.cs).
                        var colds = new List<CheckTime>();
                        var warms = new List<CheckTime>();
                        int rowsTimed = 0;
                        float frameMs = 0;
                        var calColdBefore = Calibrate();
                        var calColdAfter = calColdBefore;
                        for (int run = 0; run < 3; run++)
                        {
                            _editor.DebugResetRecipes();
                            colds.Add(TimeWork(() => SlowOpen(() => { _editor.DebugOpenRecipeMenu(); Canvas.ForceUpdateCanvases(); })));
                            if (run == 0) calColdAfter = Calibrate();
                            rowsTimed = Items().Count;
                            Picker.Close();
                            yield return Frames(2);
                        }
                        var calWarmBefore = Calibrate();
                        for (int run = 0; run < 3; run++)
                        {
                            warms.Add(TimeWork(() => SlowOpen(() => { _editor.DebugOpenRecipeMenu(); Canvas.ForceUpdateCanvases(); })));
                            yield return null;
                            frameMs = Math.Max(frameMs, Time.unscaledDeltaTime * 1000f);
                            Picker.Close();
                            yield return Frames(2);
                        }
                        var calWarmAfter = Calibrate();
                        var (coldOk, coldWords) = JudgeTime(colds.Take(1).ToList(), 150, calColdBefore, calColdAfter, "the first open; ");
                        var (warmOk, warmWords) = JudgeTime(warms, 100, calWarmBefore, calWarmAfter);
                        Debug.Log($"picker check: timing the recipe Picker opened on the check's save in {string.Join(" / ", colds.Select(c => c.WallMs.ToString("0.#")))} ms cold (its recipes worked out; the first judged), "
                                  + $"{string.Join(" / ", warms.Select(c => c.WallMs.ToString("0.#")))} ms warm, {rowsTimed} rows; the slowest frame after {frameMs:0} ms; "
                                  + $"calibration wall / CPU x{calColdBefore.Waited:0.00} x{calColdAfter.Waited:0.00} x{calWarmBefore.Waited:0.00} x{calWarmAfter.Waited:0.00}");
                        Report($"P2.E the recipe Picker opens on the check's save ({rowsTimed} recipes): cold {coldWords}; warm {warmWords}",
                            rowsTimed > 12 && coldOk && warmOk);
                    }
                    yield return Click(_editor.DebugRecipeButtonOnScreen);
                    yield return Frames(4);
                    var recipeRows = Picker.DebugRows();
                    var footer = Picker.DebugFooterWidths;
                    footerFits &= footer.room > 0 && footer.keys <= footer.room && footer.pad <= footer.room;
                    footerNotes.Add($"{w}x{h}: keys {footer.keys:0} / pad {footer.pad:0} of {footer.room:0}");
                    var firstUnlocked = ItemsOf("UNLOCKED RECIPES").FirstOrDefault() ?? ItemsOf("NEED MORE CARDS").FirstOrDefault() ?? "";
                    if (w == 1920)
                        Report($"P2.E the editor's Recipe button opens BUILD FROM A RECIPE on the check's save, every circuit won ({Picker.DebugSpecId}): {string.Join(" / ", recipeRows.Where(r => r.StartsWith("# ")))}; sort {Picker.DebugSort}; search shown {Picker.DebugSearchShown}",
                            Picker.DebugSpecId == DeckEditor.RecipePickerId && Groups().Contains("NEED MORE CARDS") && Picker.DebugSearchShown && Picker.DebugSort.Length > 0);
                    var typed = firstUnlocked.Length >= 3 ? firstUnlocked.Substring(0, 3).ToLowerInvariant() : "a";
                    yield return Type(Regex.Replace(typed, "[^a-z ]", "a"));
                    yield return Frames(2);
                    yield return Measure("editor-recipe-search", w, h, shot: true);
                    yield return Press(Key.Escape); // clears the search
                    // To a row that builds (the first of YOUR or UNLOCKED; Home), then the second button.
                    yield return Press(Key.Home);
                    bool buildable = Picker.DebugCursorEnabled;
                    var second = Picker.DebugSecondOnScreen;
                    var recipeName = Picker.DebugCursor;
                    if (buildable && second is Vector2 s2) yield return Click(s2);
                    yield return Frames(4);
                    var dialogInput = _editor.DebugNameDialogInput;
                    if (w == 1920)
                        Report($"P2.E \"Build as a new deck\" on {recipeName} (buildable {buildable}) lands on Save as ({_editor.DebugNameDialogTitle}) with \"{dialogInput}\" filled in",
                            buildable && second != null && _editor.DebugNameDialogOpen && _editor.DebugNameDialogTitle == "Save as a new deck"
                            && (dialogInput == recipeName || dialogInput == recipeName + " (2)") && _editor.DebugNameDialogState.primaryOn);
                    if (_editor.DebugNameDialogOpen && (w, h) != (1280, 720)) yield return Shot($"editor-build-as-new-{w}x{h}");
                    if (_editor.DebugNameDialogOpen) yield return TextRule($"picker-editor-build-as-new-{w}x{h}", Rule);
                    _editor.DebugNameDialogAnswer("cancel"); // (the build is undone with it)
                    yield return Frames(2);
                    _editor.Close();
                    yield return Frames(3);
                }
            }
            finally
            {
                Screen.SetResolution(width0, height0, mode0);
            }
            yield return new WaitForSecondsRealtime(1.0f);
            Report($"P2.6 the recipe Picker's footer (\"Shift+Enter build as a new deck\" in it) is one line at full size, the keyboard's words and the pad's ({string.Join("; ", footerNotes)})",
                footerFits && footerNotes.Count == 3);
            Report($"P2.6 every P2 Picker is on screen with rows 44 apart at three sizes{(sizes2.Count > 0 ? ": " + string.Join("; ", sizes2) : "")}; the text rule: {(rulesOk ? "clean" : string.Join("; ", ruleNotes.Take(4)))}",
                fits2 && rulesOk);

            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            RestorePrefs();
            RestoreWindow();
            _pickerCheckDone = true;
            StopCheckGuard();
            Debug.Log($"picker check: done ({good} ok, {bad} FAIL)");
            Application.Quit(bad > 0 ? 1 : 0);
        }
    }
}
#endif

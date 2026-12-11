using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-34 part R's rows (docs/dev/REWARDS-UI-2026-11-30.md 5.3: R1-R14, U1-U13, B1-B4): the results screen's count-up,
    /// its celebration tiers and crown moment, the unlock cards one at a time with their actions and keys, and the Card
    /// Trader on the campaign bar. Run at the end of <c>-campaigncheck</c> (its own fresh save; B1 at the end of
    /// <c>-layoutcheck</c>), through a test keyboard, mouse and pad. The count-up rows run at normal speed with the moments
    /// on (<see cref="CampaignScenes.DebugSkipCeremony"/> off); the rest draw end states. Sounds are read from
    /// <see cref="Sounds.Log"/> (the run is muted: nothing is heard).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>`-rewardscheck &lt;folder&gt;`: the rows alone, on their own fresh save (screenshots under <c>rewards-*</c>).</summary>
        private System.Collections.IEnumerator RewardsCheck(string folder)
        {
            System.IO.Directory.CreateDirectory(folder);
            int bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"rewards check: {(ok ? "ok  " : "FAIL")} {what}"); }
            System.Collections.IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, $"rewards-{name}.png"));
                yield return TextRule($"rewards-{name}", Report);
                yield return null;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log($"rewards check: window {Screen.width}x{Screen.height}");
            yield return RewardsCampaignCheck(Report, Shot);
            yield return RewardsLayoutCheck(Report, Shot);
            Debug.Log($"rewards check: done, {bad} failed");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit();
        }

        private System.Collections.IEnumerator RewardsCampaignCheck(Action<string, bool> report, Func<string, System.Collections.IEnumerator> shot)
        {
            void Report(string what, bool ok) => report("JAK-34 " + what, ok);
            var keys = InputSystem.AddDevice<Keyboard>("RewardsCheckKeys");
            var mouse = InputSystem.AddDevice<Mouse>("RewardsCheckMouse");
            var pad = InputSystem.AddDevice<Gamepad>("RewardsCheckPad");
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Release() { InputSystem.QueueStateEvent(keys, new KeyboardState()); yield return Frames(3); }
            IEnumerator Press(Key key) { InputSystem.QueueStateEvent(keys, new KeyboardState(key)); yield return Frames(2); yield return Release(); }
            Vector2 Center(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            IEnumerator PadPress(GamepadButton button)
            {
                pad.MakeCurrent();
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }
            IEnumerator WaitT(float from, float at) { while (Time.unscaledTime - from < at) yield return null; }
            IEnumerator Until(Func<bool> done, float max) { for (float end = Time.unscaledTime + max; !done() && Time.unscaledTime < end;) yield return null; }
            List<SoundLogEntry> LogSince(float t) => Sounds.Log.Where(e => e.Time >= t && e.Played).ToList();
            IEnumerator FinishStory() { for (int i = 0; i < 80 && _storyScreen.IsOpen; i++) { _storyScreen.DebugFinish(); yield return new WaitForSecondsRealtime(0.1f); } }
            void CloseAll()
            {
                if (_trader.IsOpen) _trader.Close();
                _campaignScreen.Close();
                _scenes.Close();
            }

            bool skipBefore = CampaignScenes.DebugSkipCeremony, cardsBefore = CampaignScenes.DebugSkipUnlockCards;
            var T = UiTheme.Current;
            CloseAll();
            // JAK-82: the duel left on the board (at launch, the title's CPU-vs-CPU duel) is held for these rows. The results
            // screen doesn't stop the board, so that duel played on behind it and, ending while R9 had set _campaignMatch for
            // BeginCampaignResults, went through AnnounceResult's circuit branch: a second, recorded result (Quiet, the calendar
            // counting "a Circuit duel (Natural)") over the clear's. Held, it can't end mid-row; a duel a row starts runs as usual.
            var heldRunner = _runner;
            bool heldPaused = _paused, heldStep = _stepRequested, heldAnswer = _answerReady;
            _paused = true;
            _stepRequested = false;
            _answerReady = false;
            UpdateControls();
            Debug.Log($"rewards check: the board's duel held ({(_runner == null ? "none" : _runner.IsFinished ? "finished" : "running")})");
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            var circuits = _campaign.Circuits;
            var c0 = circuits.All[0];
            int shopBefore = circuits.ShopYear(profile);
            uint finisher = CampaignState.Starters[1].Showcase[0];
            DuelTally Tally(int damage, int lowest, bool won = true) => new DuelTally(_cardPack)
            {
                Turns = won ? 7 : 9, BiggestHit = won ? 2400 : 1800, MostDamageInATurn = won ? 3300 : 2600, DamageTaken = damage, LowestLp = lowest,
                FinisherCode = won ? finisher : 0, Finisher = won ? DuelTally.Finish.Battle : DuelTally.Finish.None, Winner = won ? 0 : 1,
            };
            void Show(DuelReward reward, int circuit, int match, int winner, DuelTally? tally, bool ceremony, List<CampaignState.QueuedStory>? story = null)
            {
                CampaignScenes.DebugSkipCeremony = !ceremony;
                ShowCampaignResults(circuit, match, reward, shopBefore, winner, false, story ?? new List<CampaignState.QueuedStory>(), tally);
            }
            string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<.*?>", "");

            // ==== R1-R3, R6, R12: a plain win (its first win, a level gained) counting up at normal speed ======================
            profile.Exp = 100; // level 1 at 100 / 150: this win's 100 EXP wraps the bar once
            var plain = circuits.Record(profile, 0, 0, 0);
            _campaign.AfterDuel(plain, c0.Band, null, false, false);
            _campaign.Save();
            var plainTally = Tally(3100, 4900);
            float logFrom = Time.unscaledTime;
            Show(plain, 0, 0, 0, plainTally, ceremony: true);
            float t0 = Time.unscaledTime;
            var r = _scenes.LastResults!;
            int before = r.TotalDp - r.Earnings.Sum(e => e.dp), earnedSum = r.Earnings.Sum(e => e.dp);
            var (intoBefore, neededBefore) = Leveling.Progress(profile.Exp - plain.Exp);
            float fillBefore = (float)intoBefore / neededBefore;
            yield return WaitT(t0, 0.3f);
            Report($"R1. 0.3 s into a plain win's results \"You have\" reads {_scenes.DebugShownDp:N0} (before the duel: {before:N0}) and the EXP bar {_scenes.DebugBarFill:0.00} "
                   + $"(the EXP before: {fillBefore:0.00}); the count-up runs",
                _scenes.DebugCountUpRunning && _scenes.DebugShownDp == before && Mathf.Abs(_scenes.DebugBarFill - fillBefore) < 0.01f);
            yield return shot("results-count-0");
            yield return WaitT(t0, 1.2f);
            int midRows = _scenes.DebugShownRows;
            Report($"R2. 1.2 s in, the DP rows show {midRows:N0} of {earnedSum:N0} (strictly between nothing and all of it); still counting",
                _scenes.DebugCountUpRunning && midRows > 0 && midRows < earnedSum);
            yield return shot("results-count-mid");
            yield return Until(() => !_scenes.DebugCountUpRunning, 6);
            float playedOut = Time.unscaledTime - t0;
            yield return Frames(2);
            float fillAfter = r.Exp.needed > 0 ? (float)r.Exp.into / r.Exp.needed : 1;
            Report($"R3. played out in {playedOut:0.0} s: DP {_scenes.DebugShownDp:N0} (total {r.TotalDp:N0}), bar {_scenes.DebugBarFill:0.00} ({fillAfter:0.00}), \"{_scenes.ExpLine}\"; "
                   + $"{_scenes.DebugPrimary} highlighted ({_scenes.DebugPrimaryFocused})",
                !_scenes.DebugCountUpRunning && _scenes.DebugShownDp == r.TotalDp && Mathf.Abs(_scenes.DebugBarFill - fillAfter) < 0.01f
                && _scenes.ExpLine == CampaignScenes.ExpToNext(r.Exp.level, r.Exp.into, r.Exp.needed) && _scenes.DebugPrimary == "Continue" && _scenes.DebugPrimaryFocused
                && playedOut < 4.6f);
            yield return shot("results-count-end");
            var heard = LogSince(logFrom);
            int ticks = heard.Count(e => e.Name == "lp_tick"), dps = heard.Count(e => e.Name == "dp"), ups = heard.Count(e => e.Name == "level_up");
            Report($"R6. muted, the log has the count-up's sounds by name: {ticks} lp_tick, {dps} dp, {ups} level_up (a level was gained: {plain.LevelUps.Count})",
                ticks >= 3 && dps >= 1 && ups == 1 && plain.LevelUps.Count > 0);
            var facts = _scenes.DebugFacts;
            var finisherName = _cardPack!.Get(finisher)?.Name ?? "";
            int nextMatch = Enumerable.Range(0, c0.Matches.Count).Where(m => !profile.HasWon(0, m)).DefaultIfEmpty(-1).First();
            string nextLine = nextMatch >= 0 ? $"Next: Match {nextMatch + 1} against {c0.Matches[nextMatch].Character.Name}" : "";
            bool portraitDue = Portraits.Has(c0.Matches[0].Character.Id);
            Report($"R12. the facts strip: {string.Join(" | ", facts.Select(f => $"{f.label} {f.value}"))}; next line \"{_scenes.DebugNextLine}\"; portrait drawn {_scenes.DebugPortraitDrawn} (has one: {portraitDue})",
                facts.Count == 4 && facts[0] == ("TURNS", "7", false) && facts[1] == ("BIGGEST HIT", $"{2400:N0}", false) && facts[2] == ("FINISHER", finisherName, false)
                && facts[3] == ("DAMAGE TAKEN", $"{3100:N0}", false) && _scenes.DebugNextLine == nextLine && portraitDue && _scenes.DebugPortraitDrawn);
            yield return shot("results-plain");

            // ==== R4: a key 0.5 s in finishes the whole count-up and presses nothing =========================================
            Show(plain, 0, 0, 0, plainTally, ceremony: true);
            t0 = Time.unscaledTime;
            yield return WaitT(t0, 0.5f);
            int finished0 = _scenes.DebugCeremoniesFinished;
            bool runningAtKey = _scenes.DebugCountUpRunning;
            logFrom = Time.unscaledTime;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Enter));
            yield return null;
            yield return null;
            bool allFinal = !_scenes.DebugCountUpRunning && _scenes.DebugShownDp == r.TotalDp && Mathf.Abs(_scenes.DebugBarFill - fillAfter) < 0.01f;
            yield return Release();
            bool stillHere = _scenes.IsOpen && !_scenes.UnlockShowing && !_campaignScreen.IsOpen && _scenes.Buttons.ContainsKey("Continue");
            int afterKey = LogSince(logFrom).Count(e => e.Name == "level_up" || e.Name == "dp");
            Report($"R4. Enter at 0.5 s (running {runningAtKey}): every value final the next frame ({allFinal}); finished +{_scenes.DebugCeremoniesFinished - finished0}; "
                   + $"the screen still open, nothing pressed ({stillHere}); one reward sound heard ({afterKey}); then Continue has the highlight ({_scenes.DebugPrimaryFocused})",
                runningAtKey && allFinal && _scenes.DebugCeremoniesFinished == finished0 + 1 && stillHere && afterKey == 1 && _scenes.DebugPrimaryFocused);

            // ==== R5: a click on Continue 0.5 s in finishes it, then Continue acts (the first card) ============================
            CampaignScenes.DebugSkipUnlockCards = false;
            Show(plain, 0, 0, 0, plainTally, ceremony: true);
            t0 = Time.unscaledTime;
            yield return WaitT(t0, 0.5f);
            var cont = _scenes.DebugButtonRect("Continue");
            bool runningAtClick = _scenes.DebugCountUpRunning;
            if (cont != null)
            {
                var at = Center(cont);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                yield return Frames(3);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, true));
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                yield return Frames(3);
            }
            Report($"R5. a click on Continue at 0.5 s (running {runningAtClick}) finishes the count-up and shows the first card ({_scenes.DebugCard?.Kind}, {_scenes.DebugPager})",
                cont != null && runningAtClick && !_scenes.DebugCountUpRunning && _scenes.UnlockShowing && _scenes.DebugCardIndex == 0);
            _scenes.DebugSkipAll();
            yield return Frames(2);
            CloseAll();

            // ==== R7: Reduced motion: the end on the first frame, no ticks, one sound ==========================================
            FxSettings.ReducedMotionOverride = true;
            logFrom = Time.unscaledTime;
            Show(plain, 0, 0, 0, plainTally, ceremony: true);
            yield return null;
            var reduced = LogSince(logFrom);
            Report($"R7. under Reduced motion the results open at their end (DP {_scenes.DebugShownDp:N0} of {r.TotalDp:N0}, running {_scenes.DebugCountUpRunning}); "
                   + $"{reduced.Count(e => e.Name == "lp_tick")} lp_tick, {reduced.Count(e => e.Name == "level_up" || e.Name == "dp")} of level_up or dp",
                !_scenes.DebugCountUpRunning && _scenes.DebugShownDp == r.TotalDp && Mathf.Abs(_scenes.DebugBarFill - fillAfter) < 0.01f
                && reduced.Count(e => e.Name == "lp_tick") == 0 && reduced.Count(e => e.Name == "level_up" || e.Name == "dp") == 1 && reduced.Any(e => e.Name == "level_up"));
            yield return shot("results-reduced");
            FxSettings.ReducedMotionOverride = null;

            // ==== R8: Standout: Flawless, then Comeback ======================================================================
            Show(plain, 0, 0, 0, Tally(0, 8000), ceremony: false);
            yield return Frames(2);
            var flawless = _scenes.DebugFacts;
            Report($"R8a. a win taking no damage: {_scenes.DebugTier}, ribbon \"{_scenes.DebugRibbon}\", the chip that earned it in T.Good ({flawless.LastOrDefault()})",
                _scenes.DebugTier == RewardTier.Standout && _scenes.DebugRibbon == "FLAWLESS · You took no damage" && flawless.Count == 4 && flawless[3] == ("DAMAGE TAKEN", "0", true));
            yield return shot("results-flawless");
            Show(plain, 0, 0, 0, Tally(7300, 700), ceremony: false);
            yield return Frames(2);
            var comeback = _scenes.DebugFacts;
            Report($"R8b. a win from 700 LP: {_scenes.DebugTier}, ribbon \"{_scenes.DebugRibbon}\", the chip in T.Good ({comeback.LastOrDefault()})",
                _scenes.DebugTier == RewardTier.Standout && _scenes.DebugRibbon == "COMEBACK · Won from 700 LP" && comeback.Count == 4 && comeback[3] == ("LOWEST LP", "700", true));
            yield return shot("results-comeback");

            // ==== R13: a win with no tally: no facts box, the next line moves up, nothing overlaps ===========================
            Show(plain, 0, 0, 0, null, ceremony: false);
            yield return Frames(2);
            var layout = _scenes.DebugLayout;
            var nextBox = layout.Where(l => l.name == "next").Select(l => l.box).FirstOrDefault();
            var overlaps = new List<string>();
            for (int i = 0; i < layout.Count; i++)
                for (int j = i + 1; j < layout.Count; j++)
                    if (layout[i].box.Overlaps(layout[j].box)) overlaps.Add($"{layout[i].name} / {layout[j].name}");
            Report($"R13. with no tally: {_scenes.DebugFacts.Count} fact chips, the next line at y {nextBox.y:0}, {layout.Count} boxes, overlaps: {(overlaps.Count == 0 ? "none" : string.Join(", ", overlaps))}",
                _scenes.DebugFacts.Count == 0 && !layout.Any(l => l.name.StartsWith("fact")) && nextBox.y == 716 && overlaps.Count == 0);
            yield return shot("results-no-tally");

            // ==== R11: a loss: the Quiet tier ================================================================================
            var loss = circuits.Record(profile, 0, 1, 1);
            _campaign.AfterDuel(loss, c0.Band, null, false, false);
            _campaign.Save();
            Show(loss, 0, 1, 1, Tally(8000, 0, won: false), ceremony: true);
            t0 = Time.unscaledTime;
            yield return Until(() => !_scenes.DebugCountUpRunning, 6);
            float quietLength = Time.unscaledTime - t0;
            yield return Frames(2);
            var lossFacts = _scenes.DebugFacts;
            Report($"R11. a loss: {_scenes.DebugTier} in {quietLength:0.0} s, the headline in T.Text ({_scenes.DebugHeadlineColor == T.Text}), {_scenes.DebugPrimary} is the primary "
                   + $"({_scenes.DebugPrimaryFocused}); facts {string.Join(" | ", lossFacts.Select(f => $"{f.label} {f.value}"))}; next \"{_scenes.DebugNextLine}\"",
                _scenes.DebugTier == RewardTier.Quiet && _scenes.DebugHeadlineColor == T.Text && _scenes.DebugPrimary == "Rematch" && _scenes.DebugPrimaryFocused
                && lossFacts.Select(f => f.label).SequenceEqual(new[] { "TURNS", "YOUR BIGGEST HIT", "MOST IN ONE TURN", "LOWEST LP" }) && lossFacts[3].value == "0"
                && _scenes.DebugNextLine.StartsWith("Stuck?"));
            yield return shot("results-loss");

            // ==== R10: a circuit cleared mid-band: the Clear tier ===========================================================
            int lastOf0 = c0.Matches.Count - 1;
            for (int m = 0; m < lastOf0; m++) if (!profile.HasWon(0, m)) profile.MatchWins[Profile.MatchKey(0, m)] = 1;
            var clear0 = circuits.Record(profile, 0, lastOf0, 0);
            _campaign.AfterDuel(clear0, c0.Band, null, false, false);
            _campaign.Save();
            Show(clear0, 0, lastOf0, 0, Tally(1200, 6800), ceremony: true);
            t0 = Time.unscaledTime;
            yield return WaitT(t0, 0.55f);
            yield return shot("results-circuit-clear-mid");
            yield return Until(() => !_scenes.DebugCountUpRunning, 6);
            yield return Frames(2);
            Report($"R10. {c0.Name} cleared (the next circuit's band: {circuits.All[1].Band}): {_scenes.DebugTier}, ribbon \"{_scenes.DebugRibbon}\", {_scenes.DebugChipsLit} of {_scenes.DebugChipsDrawn} chips drawn lit ({c0.Matches.Count} matches)",
                clear0.ClearedCircuit == c0 && _scenes.DebugTier == RewardTier.Clear && _scenes.DebugRibbon == $"CIRCUIT CLEARED · {c0.Name}"
                && _scenes.DebugChipsDrawn == c0.Matches.Count && _scenes.DebugChipsLit == c0.Matches.Count);
            yield return shot("results-circuit-clear");
            CloseAll();

            // ==== R9, U1-U7, U13: the last Beginner circuit cleared: the crown, then the unlock cards one at a time ==========
            int lastBeginner = circuits.All.ToList().FindLastIndex(c => c.Band == "Beginner");
            var cb = circuits.All[lastBeginner];
            for (int ci = 0; ci < lastBeginner; ci++)
                for (int mi = 0; mi < circuits.All[ci].Matches.Count; mi++) profile.MatchWins[Profile.MatchKey(ci, mi)] = Math.Max(1, profile.MatchWins.TryGetValue(Profile.MatchKey(ci, mi), out var w) ? w : 0);
            int lastMatch = cb.Matches.Count - 1;
            for (int mi = 0; mi < lastMatch; mi++) profile.MatchWins[Profile.MatchKey(lastBeginner, mi)] = 1;
            // One EXP short of the next level, so this clear brings a level card too.
            int nextLevelAt = 0;
            for (int l = 1; l <= profile.Level; l++) nextLevelAt += Leveling.ExpToNext(l);
            profile.Exp = nextLevelAt - 1;
            shopBefore = circuits.ShopYear(profile);
            // A shop visited before the clear (as a player has): its New arrivals are the sets the clear opens.
            profile.ShopYearSeen = shopBefore;
            var bossId = cb.Matches[lastMatch].Character.Id;
            var clear = circuits.Record(profile, lastBeginner, lastMatch, 0);
            _campaign.AfterDuel(clear, cb.Band, null, false, false);
            _campaign.Save();
            CampaignScenes.DebugSkipCeremony = false;
            CampaignScenes.DebugSkipUnlockCards = false;
            _campaignMatch = (lastBeginner, lastMatch);
            BeginCampaignResults(lastBeginner, lastMatch, clear, shopBefore, 0, false);
            yield return Until(() => _scenes.IsOpen, 5);
            yield return Frames(4);
            bool crownUp = _scenes.DebugCrownShowing;
            var crownWords = _scenes.DebugCrownWords;
            yield return shot("crown-0");
            float crownFrom = Time.unscaledTime;
            yield return WaitT(crownFrom, 1.4f);
            yield return shot("crown-end");
            yield return Until(() => !_scenes.DebugCrownShowing && !_scenes.DebugCountUpRunning, 8);
            yield return Frames(2);
            Report($"R9. clearing {cb.Name} (the last Beginner circuit): the crown moment showed ({crownUp}) \"{crownWords.over}\" / \"{crownWords.big}\"; then {_scenes.DebugTier}, ribbon \"{_scenes.DebugRibbon}\"",
                crownUp && crownWords == ("BEGINNER BAND", "CLEARED") && _scenes.DebugTier == RewardTier.Crown && _scenes.DebugRibbon == "BAND CLEARED · Beginner");
            yield return shot("results-clear");
            var cr = _scenes.LastResults!;
            var lost = cr.Unlocks.Where(u => !cr.NewsOf.ContainsKey(u)).ToList();
            Report($"U13. its LastResults.Unlocks keep their words ({cr.Unlocks.Count} lines: {string.Join(" | ", cr.Unlocks)}), each one in a card, a fold, the tokens, a note or the next line "
                   + $"({string.Join(", ", cr.NewsOf.Values.Distinct())}){(lost.Count > 0 ? "; lost: " + string.Join(" | ", lost) : "")}",
                lost.Count == 0 && cr.Unlocks.Any(n => n.Contains("cleared")) && cr.Unlocks.Any(n => n.StartsWith("New circuit")) && cr.Unlocks.Any(n => n.Contains("Card Shop"))
                && cr.Unlocks.Any(n => n.StartsWith("Recipe unlocked")) && cr.Unlocks.Any(n => n.StartsWith("Level ")));
            var cards = cr.Cards!.ToList();
            var kinds = cards.Select(c => c.Kind).ToList();
            bool gift = clear.Grants.Any(g => g.Kind == GrantKind.RivalGift && g.Character == bossId);
            bool sorted = cards.Select(c => c.Order).Zip(cards.Select(c => c.Order).Skip(1), (a, b) => a <= b).All(x => x);
            var core = kinds.Where(k => k is UnlockKind.Level or UnlockKind.Tokens or UnlockKind.Recipe or UnlockKind.Circuit or UnlockKind.Shop).ToList();
            Report($"U1. Continue shows its cards in REWARDS-UI 2.3's order: {string.Join(", ", kinds)} (a gift first: {gift})",
                sorted && core.SequenceEqual(new[] { UnlockKind.Level, UnlockKind.Tokens, UnlockKind.Recipe, UnlockKind.Circuit, UnlockKind.Shop })
                && (gift ? kinds[0] == UnlockKind.Gift : kinds[0] == UnlockKind.Level));
            _scenes.Buttons["Continue"]();
            int shown = 0;
            bool oneAtATime = true, tokensOk = false, traderOk = false, recipeOk = false, shopOk = false, lastContinue = false;
            string tokensLine = "", traderLine = "", recipeLine = "", shopLine = "";
            var recipe = RecipeBook.All(circuits).FirstOrDefault(rc => rc.Owner.Id == bossId && rc.Deck == cb.Matches[lastMatch].Deck);
            for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++)
            {
                yield return new WaitForSecondsRealtime(0.6f); // the entrance at normal speed (a gift's turn too)
                int at = _scenes.DebugCardIndex;
                var card = _scenes.DebugCard!;
                oneAtATime &= _scenes.DebugCardsOnScreen == 1;
                yield return shot($"unlock-{at + 1}");
                shown++;
                if (at == cards.Count - 1) lastContinue = _scenes.DebugNextLabel == "Continue";
                switch (card.Kind)
                {
                    case UnlockKind.Tokens:
                    {
                        int want = clear.LevelUps.Sum(u => u.Tokens) + clear.Tokens;
                        var have = card.Lines.LastOrDefault() ?? "";
                        tokensOk = card.Title == (want == 1 ? "+1 Card Token" : $"+{want} Card Tokens") && have == $"You have {profile.Tokens} token{(profile.Tokens == 1 ? "" : "s")}.";
                        tokensLine = $"\"{card.Title}\" (levels' {clear.LevelUps.Sum(u => u.Tokens)} + the clear's {clear.Tokens}), \"{have}\" ({profile.Tokens} tokens)";
                        // U3: Spend token opens the Trader over the results; its Back shows the next card.
                        _scenes.DebugCardAction();
                        yield return Frames(3);
                        bool over = _trader.IsOpen && _scenes.IsOpen && !_campaignScreen.IsOpen;
                        yield return shot("unlock-trader");
                        _trader.Close();
                        yield return Frames(3);
                        traderOk = over && _scenes.UnlockShowing && _scenes.DebugPager == $"{at + 2} of {cards.Count}" && !_campaignScreen.IsOpen && !_trader.IsOpen;
                        traderLine = $"the Trader over the results ({over}), its Back shows card \"{_scenes.DebugPager}\"";
                        continue;
                    }
                    case UnlockKind.Recipe when card.Action == UnlockAction.RecipeBook:
                    {
                        // U4: Open Recipe Book opens it on that recipe; Close shows the next card.
                        _scenes.DebugCardAction();
                        yield return Frames(3);
                        string selected = _recipeBook.DebugSelectedDeck;
                        bool open = _recipeBook.IsOpen;
                        // Fix-round row (2): a Replay Lesson watched from this book plays with the results out of the way, and
                        // they're back behind the book after it.
                        if (recipe != null)
                        {
                            PrepareLesson(recipe);
                            yield return Until(() => LessonShowing && !LessonPreparing, 150);
                            bool lessonOn = LessonShowing;
                            bool aside = !_scenes.IsOpen;
                            yield return shot("unlock-lesson");
                            EndLesson();
                            yield return Frames(3);
                            bool behind = _scenes.IsOpen && _recipeBook.IsOpen && !_scenes.UnlockShowing;
                            Report($"FIX-2. a lesson from the Recipe Book a card opened ({lessonOn}) plays with the results stepped aside ({aside}); after it, the book is back over them ({behind})",
                                lessonOn && aside && behind);
                        }
                        _recipeBook.Close();
                        yield return Frames(3);
                        bool next = at + 1 < cards.Count ? _scenes.UnlockShowing && _scenes.DebugCardIndex == at + 1 : !_scenes.IsOpen;
                        recipeOk = open && recipe != null && selected == recipe.Deck && next && !_campaignScreen.IsOpen;
                        recipeLine = $"the Recipe Book open ({open}) on {selected} (the recipe: {recipe?.Deck}); Close shows card {_scenes.DebugCardIndex + 1}";
                        continue;
                    }
                    case UnlockKind.Shop:
                    {
                        // U5: Visit the shop; its Back shows the next card (or, after the last, the cards end).
                        _scenes.DebugCardAction();
                        yield return Frames(3);
                        bool open = _shop.IsOpen && !_campaignScreen.IsOpen;
                        bool onNew = _shop.DebugOnNewArrivals;
                        Report($"FIX-NA. Visit the shop opens it on the New arrivals shelf ({onNew}; {card.Lines.FirstOrDefault()})", open && onNew);
                        // Fix-round row (1): the shop's own Card Trader, opened over this shop: its Back goes back to the shop, not to a card.
                        OpenTraderFromShop();
                        yield return Frames(3);
                        bool traderUp = _trader.IsOpen;
                        _trader.Close();
                        yield return Frames(3);
                        Report($"FIX-1. the shop's Card Trader over a shop a card opened ({traderUp}): its Back leaves the shop up ({_shop.IsOpen}), no card shown ({!_scenes.UnlockShowing}), "
                               + $"no campaign screen ({!_campaignScreen.IsOpen})",
                            traderUp && _shop.IsOpen && !_scenes.UnlockShowing && !_campaignScreen.IsOpen && _scenes.UnlocksAway);
                        _shop.Close();
                        yield return Frames(3);
                        bool next = at + 1 < cards.Count ? _scenes.UnlockShowing && _scenes.DebugCardIndex == at + 1 : !_scenes.UnlockShowing;
                        shopOk = open && next;
                        shopLine = $"the shop open over the results ({open}); Back shows {(at + 1 < cards.Count ? $"card {_scenes.DebugCardIndex + 1}" : "the end of the cards")}";
                        continue;
                    }
                }
                _scenes.DebugNext();
                yield return Frames(2);
            }
            Report($"U1b. {shown} of {cards.Count} cards shown, exactly one at a time ({oneAtATime})", shown == cards.Count && oneAtATime);
            Report($"U2. the Card Tokens card: {tokensLine}", tokensOk);
            Report($"U3. Spend token: {traderLine}", traderOk);
            Report($"U4. Open Recipe Book: {recipeLine}", recipeOk);
            Report($"U5. Visit the shop: {shopLine}", shopOk);
            // U7: Next on the last card read Continue; then the story plays and the campaign screen opens with the result.
            bool storyPlayed = _storyScreen.IsOpen;
            yield return FinishStory();
            yield return Until(() => _campaignScreen.IsOpen, 4);
            Report($"U7. the last card's button read Continue ({lastContinue}); then the story ({storyPlayed}), then the campaign screen ({_campaignScreen.IsOpen}: \"{_campaignScreen.StatusText}\"); "
                   + $"{_campaign.StoryWaiting} story batches left",
                lastContinue && _campaignScreen.IsOpen && !_scenes.IsOpen && _campaign.StoryWaiting == 0 && _campaignScreen.StatusText.Contains(cb.Name));
            CloseAll();
            _campaignMatch = null;

            // ==== U6: Skip all: the story, then the campaign screen with the result's summary =================================
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            _scenes.Buttons["Continue"]();
            yield return Frames(2);
            bool cardUp = _scenes.UnlockShowing;
            _scenes.DebugSkipAll();
            yield return FinishStory();
            yield return Frames(3);
            Report($"U6. Skip all on card 1 ({cardUp}) ends the cards: the campaign screen ({_campaignScreen.IsOpen}) with \"{_campaignScreen.StatusText}\"; {_campaign.StoryWaiting} batches queued",
                cardUp && _campaignScreen.IsOpen && !_scenes.IsOpen && _campaign.StoryWaiting == 0 && _campaignScreen.StatusText.Contains(cb.Name));
            CloseAll();

            // ==== U8: Rematch with cards waiting: kept, and shown first by the next campaign screen ========================
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            int waiting = _scenes.LastResults!.Cards!.Count;
            _scenes.Buttons["Rematch"]();
            yield return Frames(3);
            bool versus = _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!");
            int held = _campaign.PendingUnlocks.Count;
            if (_scenes.Buttons.TryGetValue("Back", out var versusBack)) versusBack();
            yield return Frames(3);
            Report($"U8. Rematch with {waiting} cards waiting: the versus shows ({versus}), {held} held; its Back's campaign screen shows card 1 first "
                   + $"({_scenes.UnlockShowing}, {_scenes.DebugPager}, the campaign screen shut: {!_campaignScreen.IsOpen}); none held after ({_campaign.PendingUnlocks.Count})",
                versus && held == waiting && _scenes.UnlockShowing && _scenes.DebugCardIndex == 0 && _scenes.DebugPager == $"1 of {waiting}" && !_campaignScreen.IsOpen && _campaign.PendingUnlocks.Count == 0);
            _scenes.DebugSkipAll();
            yield return Frames(3);
            Report($"U8b. after those {held} held cards, the campaign screen opens", held > 0 && _campaignScreen.IsOpen && !_scenes.IsOpen);
            CloseAll();

            // ==== Fix-round rows: Card Shop with cards waiting; held cards merging with a new result's; the tokens line live ====
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            int shopWaiting = _scenes.LastResults!.Cards!.Count;
            _scenes.Buttons["Card Shop"]();
            yield return Frames(3);
            bool shopUp = _shop.IsOpen;
            int shopHeld = _campaign.PendingUnlocks.Count;
            _shop.Close();
            yield return Frames(3);
            Report($"FIX-CS. Card Shop with {shopWaiting} cards waiting: the shop ({shopUp}), {shopHeld} held; its Back's campaign screen shows card 1 first ({_scenes.UnlockShowing}, {_scenes.DebugPager})",
                shopUp && shopHeld == shopWaiting && _scenes.UnlockShowing && _scenes.DebugCardIndex == 0 && !_campaignScreen.IsOpen);
            _scenes.DebugSkipAll();
            yield return Frames(2);
            CloseAll();
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            var once = _scenes.LastResults!.Cards!.ToList();
            int onceTokens = once.Where(c => c.Kind == UnlockKind.Tokens).Sum(c => c.Count);
            _scenes.Buttons["Rematch"]();
            yield return Frames(2);
            CloseAll();
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            int tokensHad = profile.Tokens;
            profile.Tokens += 3; // spent or earned between: the card says what you have when it shows
            _scenes.Buttons["Continue"]();
            yield return Frames(2);
            var mergedKinds = _scenes.DebugUnlockKinds;
            while (_scenes.UnlockShowing && _scenes.DebugCard?.Kind != UnlockKind.Tokens) { _scenes.DebugNext(); yield return Frames(2); }
            var tc = _scenes.DebugCard;
            string liveLine = tc?.Lines.LastOrDefault() ?? "";
            Report($"FIX-MERGE. a held result's cards with a new one's: {string.Join(", ", mergedKinds)}; one Level card ({mergedKinds.Count(k => k == UnlockKind.Level)}) and one Card Tokens card "
                   + $"for {tc?.Count} tokens ({onceTokens} each); it reads \"{liveLine}\" ({profile.Tokens} now)",
                mergedKinds.Count(k => k == UnlockKind.Level) == 1 && mergedKinds.Count(k => k == UnlockKind.Tokens) == 1 && tc != null && tc.Count == 2 * onceTokens
                && liveLine == CampaignState.TokensHave(profile.Tokens));
            profile.Tokens = tokensHad;
            _scenes.DebugSkipAll();
            yield return FinishStory();
            CloseAll();

            // ==== Fix-round rows (3, R9): an input finishes the crown; a click during it presses nothing under it ==============
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: true);
            yield return Frames(3);
            bool crownKey = _scenes.DebugCrownShowing;
            int fin1 = _scenes.DebugCeremoniesFinished;
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return null;
            yield return null;
            bool keyEnds = !_scenes.DebugCrownShowing && _scenes.DebugCountUpRunning && _scenes.DebugCeremoniesFinished == fin1 + 1;
            yield return Release();
            Report($"R9b. a key during the crown ({crownKey}) finishes it; the count-up then plays its own frames ({keyEnds})", crownKey && keyEnds && _scenes.IsOpen && !_scenes.UnlockShowing);
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: true);
            yield return Frames(3);
            bool crownClick = _scenes.DebugCrownShowing;
            var under = _scenes.DebugButtonRect("Continue");
            if (under != null)
            {
                var at = Center(under);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, true));
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
                yield return Frames(3);
            }
            Report($"FIX-3. a click on Continue's place during the crown ({crownClick}) only finishes the crown: still on the results ({_scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue")}), "
                   + $"no card shown ({!_scenes.UnlockShowing}), the count-up running ({_scenes.DebugCountUpRunning})",
                under != null && crownClick && !_scenes.DebugCrownShowing && _scenes.IsOpen && !_scenes.UnlockShowing && _scenes.Buttons.ContainsKey("Continue") && _scenes.DebugCountUpRunning);
            _scenes.DebugFinishCountUp();
            CloseAll();

            // ==== U12: keys on a card: Enter = Next; Left (the action sits left of Next), Enter = the action; Esc = Skip all;
            // the pad's Y = the action and B = Skip all ==========================================================================
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            _scenes.Buttons["Continue"]();
            yield return Frames(3);
            int keyFrom = _scenes.DebugCardIndex;
            string focus0 = _scenes.DebugCardFocus;
            yield return Press(Key.Enter);
            bool enterNext = _scenes.DebugCardIndex == keyFrom + 1;
            while (_scenes.UnlockShowing && _scenes.DebugCard?.Kind != UnlockKind.Tokens) { _scenes.DebugNext(); yield return Frames(2); }
            yield return Press(Key.LeftArrow);
            string focusRight = _scenes.DebugCardFocus;
            yield return Press(Key.Enter);
            bool rightEnter = _trader.IsOpen;
            if (_trader.IsOpen) _trader.Close();
            yield return Frames(3);
            bool afterTrader = _scenes.UnlockShowing;
            yield return Press(Key.Escape);
            yield return FinishStory();
            bool escSkips = !_scenes.UnlockShowing && _campaignScreen.IsOpen;
            CloseAll();
            Show(clear, lastBeginner, lastMatch, 0, null, ceremony: false);
            _scenes.Buttons["Continue"]();
            yield return Frames(3);
            while (_scenes.UnlockShowing && _scenes.DebugCard?.Kind != UnlockKind.Tokens) { _scenes.DebugNext(); yield return Frames(2); }
            yield return PadPress(GamepadButton.North);
            bool padY = _trader.IsOpen;
            if (_trader.IsOpen) _trader.Close();
            yield return Frames(3);
            yield return PadPress(GamepadButton.East);
            bool padB = !_scenes.UnlockShowing;
            Report($"U12. keys: Next highlighted first (\"{focus0}\"); Enter = Next ({enterNext}); Left highlights \"{focusRight}\", Enter = the action (the Trader: {rightEnter}), "
                   + $"its Back the next card ({afterTrader}); Esc = Skip all ({escSkips}); the pad's Y = the action ({padY}), B = Skip all ({padB})",
                focus0 == "Next" && enterNext && focusRight.StartsWith("Spend token") && rightEnter && afterTrader && escSkips && padY && padB);
            yield return FinishStory();
            CloseAll();

            // ==== U11: a rival gift card: its face, its turn, its rarity line ===============================================
            var giftReward = plain.Grants.Any(g => g.Kind == GrantKind.RivalGift) ? plain : null;
            int giftCircuit = 0, giftMatch = 0;
            if (giftReward == null)
                for (int ci = 0; ci < circuits.All.Count && giftReward == null; ci++)
                    for (int mi = 0; mi < circuits.All[ci].Matches.Count && giftReward == null; mi++)
                    {
                        var who = circuits.All[ci].Matches[mi].Character.Id;
                        if (profile.WinsAgainst(who) > 0 || _campaign.Unlocks.SignatureOf(who) == 0) continue;
                        profile.MatchWins.Remove(Profile.MatchKey(ci, mi));
                        var won = circuits.Record(profile, ci, mi, 0);
                        _campaign.AfterDuel(won, circuits.All[ci].Band, null, false, false);
                        if (won.Grants.Any(g => g.Kind == GrantKind.RivalGift)) { giftReward = won; giftCircuit = ci; giftMatch = mi; }
                    }
            if (giftReward == null) Report("U11. a first win that pays a rival gift, for the gift card", false);
            else
            {
                var g = giftReward.Grants.First(x => x.Kind == GrantKind.RivalGift);
                Show(giftReward, giftCircuit, giftMatch, 0, null, ceremony: false);
                CampaignScenes.DebugSkipCeremony = false; // the card's entrance and turn at normal speed
                logFrom = Time.unscaledTime;
                _scenes.Buttons["Continue"]();
                yield return Frames(2);
                bool faceDown = _scenes.DebugCardEntering && !_scenes.DebugCardFaceUp;
                yield return new WaitForSecondsRealtime(0.7f);
                var gc = _scenes.DebugCard;
                var rarityLine = g.Copy != null ? $"{Rarities.Name(g.Copy.Rarity)} · {Grades.Describe(g.Copy)}" : "";
                bool flip = LogSince(logFrom).Any(e => e.Name == "flip");
                Report($"U11. {g.Text}: the card {gc?.Kind} \"{gc?.Title}\" arrives face down ({faceDown}) and turns over to face {_scenes.DebugCardFace} (up: {_scenes.DebugCardFaceUp}; the gift: {g.Code}); "
                       + $"flip heard {flip}; its lines: {string.Join(" / ", gc?.Lines ?? new List<string>())}",
                    gc != null && gc.Kind == UnlockKind.Gift && faceDown && _scenes.DebugCardFaceUp && _scenes.DebugCardFace == g.Code && flip && g.Copy != null && gc.Lines.Contains(rarityLine)
                    && gc.Lines.Any(l => l.Contains(Rarities.Name(g.Copy.Rarity))));
                yield return shot("unlock-gift");
                // "See it in the Album": the Album on that card's pocket, its own Back (not the editor's); Close shows the next card.
                int giftAt = _scenes.DebugCardIndex, giftTotal = _scenes.DebugUnlockKinds.Count;
                _scenes.DebugCardAction();
                yield return Frames(3);
                yield return FinishStory();
                yield return Until(() => _album.IsOpen, 4);
                yield return Frames(3);
                var pocket = _album.DebugCursorPocket;
                bool onCard = _album.IsOpen && !_album.FromEditor && _album.DebugBackLabel == "Back" && _album.DebugTab == AlbumScreen.Tab.Cards
                              && pocket.code == g.Code;
                yield return shot("unlock-gift-album");
                _album.Close();
                yield return Frames(3);
                bool giftNext = giftAt + 1 < giftTotal ? _scenes.UnlockShowing && _scenes.DebugCardIndex == giftAt + 1 : !_scenes.UnlockShowing;
                Report($"FIX-ALB. See it in the Album opens it on the gift's pocket ({pocket.kind} {pocket.code}, tab {_album.DebugTab}, Back \"{_album.DebugBackLabel}\", from the editor {_album.FromEditor}); "
                       + $"Close shows the next card ({giftNext})", onCard && giftNext);
                _scenes.DebugSkipAll();
                yield return FinishStory();
                CloseAll();
            }

            // ==== U9, U10: a set completed (its poster hung from the card), and the Album stamp card ==========================
            CampaignScenes.DebugSkipCeremony = true;
            var set = _campaign.Shop?.Sets.Where(s => !profile.SetsDone.ContainsKey(s.Info.Code))
                .OrderBy(s => s.Pool.Values.SelectMany(c => c).Distinct().Count(c => !profile.Collection.Owns(c))).FirstOrDefault();
            if (set == null) Report("U9. a shop set to complete for the set card", false);
            else
            {
                foreach (var pair in set.Pool)
                    foreach (var code in pair.Value.Distinct())
                        if (!profile.Collection.Owns(code)) profile.Collection.Take(profile.Collection.NewCopy(code, pair.Key, CopySource.Reward));
                var setGrants = _campaign.Unlocks.CheckSets(profile);
                _campaign.CheckStamps();
                var rr = circuits.Record(profile, 0, 0, 0); // a rematch win, to carry the set's grants
                rr.Grants.AddRange(setGrants);
                // (A stamp waiting to land: one the save met, else one it already landed, put back to wait.)
                if (_campaign.StampsWaiting == 0 && profile.Stamps.Values.FirstOrDefault() is { } landed) landed.Landed = false;
                int stamps = _campaign.StampsWaiting;
                if (stamps > 0) rr.Grants.Add(new Grant { Kind = GrantKind.BountyToken, Character = CampaignState.StampRowCharacter, Text = CampaignState.StampResultsRow(stamps) });
                _campaign.Save();
                Show(rr, 0, 0, 0, null, ceremony: false);
                _scenes.Buttons["Continue"]();
                yield return Frames(2);
                while (_scenes.UnlockShowing && _scenes.DebugCard?.Kind != UnlockKind.SetComplete) { _scenes.DebugNext(); yield return Frames(2); }
                var sc = _scenes.DebugCard;
                yield return shot("unlock-set");
                string label0 = _scenes.DebugActionLabel;
                _scenes.DebugCardAction();
                yield return Frames(2);
                Report($"U9. {set.Info.Name} completed: the card \"{sc?.Title}\" ({label0}) hangs its poster (saved: {Profile.Load(_campaign.SavePath)?.Poster}); the button reads \"{_scenes.DebugActionLabel}\", off ({!_scenes.DebugActionEnabled})",
                    sc != null && sc.Kind == UnlockKind.SetComplete && label0 == "Hang it on my plate" && Profile.Load(_campaign.SavePath)?.Poster == Posters.SetPrefix + set.Info.Code
                    && _scenes.DebugActionLabel == "On your plate" && !_scenes.DebugActionEnabled && _scenes.UnlockShowing);
                // U10: the Album stamp card: Open the Album, the stamp lands; Close shows the next card.
                while (_scenes.UnlockShowing && _scenes.DebugCard?.Kind != UnlockKind.Stamp) { _scenes.DebugNext(); yield return Frames(2); }
                if (stamps == 0 || !_scenes.UnlockShowing) Report($"U10. a stamp waiting for the stamp card ({stamps} waiting)", false);
                else
                {
                    int at = _scenes.DebugCardIndex, total = _scenes.DebugUnlockKinds.Count;
                    yield return shot("unlock-stamp");
                    _scenes.DebugCardAction();
                    yield return Frames(3);
                    yield return FinishStory();
                    yield return Until(() => _album.IsOpen, 4);
                    bool albumOpen = _album.IsOpen;
                    yield return new WaitForSecondsRealtime(2.5f);
                    _album.DebugFinishMoments();
                    yield return Frames(3);
                    int left = _campaign.StampsWaiting;
                    _album.Close();
                    yield return Frames(3);
                    bool next = at + 1 < total ? _scenes.UnlockShowing && _scenes.DebugCardIndex == at + 1 : !_scenes.UnlockShowing;
                    Report($"U10. Open the Album from the stamp card ({albumOpen}): {stamps - left} of {stamps} stamps landed; Close shows {(at + 1 < total ? "the next card" : "the end of the cards")} ({next})",
                        albumOpen && left == 0 && next);
                }
                _scenes.DebugSkipAll();
                yield return FinishStory();
                CloseAll();
            }

            // ==== R14: a ladder loss: its line is a note, not a card ========================================================
            if (_campaign.Ladder.Rungs.Count == 0) Report("R14. the ladder's rungs, for a ladder loss", false);
            else
            {
                var lr = new LadderResult { Seat = _campaign.Ladder.Rungs[0], Reward = new DuelReward { Dp = 50, Exp = 20, Summary = "+50 DP for the duel" } };
                ShowLadderResults(lr, 1, new List<CampaignState.QueuedStory>());
                yield return Frames(2);
                var lrr = _scenes.LastResults!;
                Report($"R14. a ladder loss: \"{string.Join(" | ", lrr.Unlocks)}\" is a note ({string.Join(" | ", _scenes.DebugNotes)}), {lrr.Cards?.Count} cards",
                    lrr.Cards != null && lrr.Cards.Count == 0 && _scenes.DebugNotes.Any(n => n.StartsWith("A loss keeps your rung")));
                yield return shot("results-ladder-loss");
                bool seatFace = Portraits.Has(lr.Seat.Character.Id);
                Report($"FIX-4. the ladder's results name their portrait ({lrr.Portrait}: drawn {_scenes.DebugPortraitDrawn}, has one {seatFace})",
                    lrr.Portrait == lr.Seat.Character.Id && _scenes.DebugPortraitDrawn == seatFace);
                // Fix-round row (6): a loss's primary is the builder's try-again button, whatever its label (the alley's "Try again").
                var retry = new CampaignScenes.Results { Headline = "Defeat", Speaker = "Moth", Circuit = "The alley · Seat 1", RetryButton = 1 };
                retry.Earnings.Add(("For the duel", 0));
                _scenes.ShowResults(retry, () => { }, () => { }, () => { }, new List<(string, Action)> { ("Continue", () => { }), ("Try again", () => { }), ("Card Shop", () => { }) });
                yield return Frames(2);
                Report($"FIX-6. a loss with custom buttons: the primary is the marked try-again button (\"{_scenes.DebugPrimary}\", highlighted {_scenes.DebugPrimaryFocused})",
                    _scenes.DebugPrimary == "Try again" && _scenes.DebugPrimaryFocused);
                CloseAll();

                // Fix-round row (9): the pad's Y with the shop in front over the deck editor (a pack bought from the editor's
                // Find in packs, or the Album's over it) is the shop's: the editor's favorite stays as it was.
                OpenCampaignEditor(profile.Deck);
                yield return Frames(3);
                uint pick = _library.Load(profile.Deck).Main.FirstOrDefault();
                _editor.DebugSelect(pick);
                yield return Frames(2);
                bool favBefore = _editor.DebugSelectedFavorite;
                DebugAddDp(profile, 5000);
                var onSale = _campaign.Shelves()?.OnSale.FirstOrDefault();
                if (onSale != null) _shop.BuyAndOpenOver(onSale, () => { });
                yield return Frames(3);
                bool shopOver = _shop.IsOpen && _editor.IsOpen;
                yield return PadPress(GamepadButton.North);
                bool favAfter = _editor.DebugSelectedFavorite;
                yield return Press(Key.Escape);
                if (_shop.IsOpen) _shop.Close();
                yield return Frames(2);
                Report($"FIX-9. the pad's Y with the shop in front over the editor ({shopOver}) leaves the editor's favorite alone ({favBefore} -> {favAfter})",
                    pick != 0 && shopOver && favAfter == favBefore);
                if (_editor.IsOpen) _editor.Close();
                yield return Frames(2);
                CloseAll();
            }

            // ==== B2-B4: the Trader button on the campaign bar ==============================================================
            CampaignScenes.DebugSkipCeremony = skipBefore;
            CampaignScenes.DebugSkipUnlockCards = cardsBefore;
            int tokensBefore = profile.Tokens;
            profile.Tokens = 5;
            _campaignScreen.Open();
            yield return Frames(2);
            var five = Plain(_campaignScreen.DebugTraderButton.label);
            profile.Tokens = 0;
            _campaignScreen.Open();
            yield return Frames(2);
            var none = Plain(_campaignScreen.DebugTraderButton.label);
            Report($"B2. the Trader button reads \"{five}\" with 5 tokens and \"{none}\" with none", five == "Trader (5)" && none == "Trader" && _campaignScreen.DebugTraderButton.shown);
            profile.Tokens = tokensBefore;
            _campaignScreen.Open();
            yield return Frames(3);
            yield return shot("campaign-bar");
            var wallet = _campaignScreen.DebugWalletFirstLine;
            Report($"B4. the wallet's first line has no tokens: \"{wallet}\"", !wallet.Contains("token") && wallet.Contains("DP"));
            yield return Press(Key.T);
            bool tOpens = _trader.IsOpen && !_campaignScreen.IsOpen;
            if (_trader.IsOpen) _trader.Close();
            yield return Frames(3);
            bool back = _campaignScreen.IsOpen && !_trader.IsOpen;
            // A text field with the keyboard: T is typing, not the Trader.
            var campaignCanvas = ScreenRoot("CampaignCanvas");
            InputField? field = null;
            if (campaignCanvas != null && campaignCanvas.childCount > 0)
            {
                field = Ui.Input(Ui.Box(campaignCanvas.GetChild(0), 760, 500, 400, 50), "test", 20);
                EventSystem.current?.SetSelectedGameObject(field.gameObject);
                field.ActivateInputField();
                yield return Frames(3);
            }
            bool typing = ArrowNav.TypingSomewhere();
            yield return Press(Key.T);
            bool tIgnored = !_trader.IsOpen && _campaignScreen.IsOpen;
            if (field != null) Destroy(field.gameObject);
            if (_trader.IsOpen) _trader.Close();
            Report($"B3. T opens the Card Trader ({tOpens}); its Back returns to the campaign screen ({back}); with a text field typing ({typing}) T opens nothing ({tIgnored})",
                tOpens && back && typing && tIgnored);
            yield return Frames(3);
            CloseAll();

            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(pad);
            FxSettings.ReducedMotionOverride = null;
            CampaignScenes.DebugSkipCeremony = skipBefore;
            CampaignScenes.DebugSkipUnlockCards = cardsBefore;
            if (ReferenceEquals(_runner, heldRunner)) { _paused = heldPaused; _stepRequested = heldStep; _answerReady = heldAnswer; UpdateControls(); } // the same duel: as it was
            yield return Frames(2);
        }

        /// <summary>
        /// B1 (-layoutcheck): the campaign bar with the Trader button: its labels end "Card Shop, Trader", every button is at least
        /// its widest label plus 2 x 16 px, and the long wallet fits at a size of 14 or more.
        /// </summary>
        private System.Collections.IEnumerator RewardsLayoutCheck(Action<string, bool> report, Func<string, System.Collections.IEnumerator> shot)
        {
            if (_campaign.Profile == null) _campaign.Start(CampaignState.Starters[1]);
            _campaignScreen.Open();
            yield return new WaitForSecondsRealtime(0.3f);
            var labels = _campaignScreen.DebugNavLabels.Select(l => System.Text.RegularExpressions.Regex.Replace(l, "<.*?>", "")).ToList();
            var fits = _campaignScreen.DebugNavFit();
            var narrow = fits.Where(f => f.width < f.text + 32).Select(f => $"{f.label} {f.width:0} < {f.text:0} + 32").ToList();
            yield return shot("campaign-bar");
            var (size, widest, room) = _campaignScreen.DebugLongWallet();
            yield return null;
            Canvas.ForceUpdateCanvases();
            (size, widest, room) = _campaignScreen.DebugLongWallet();
            yield return shot("campaign-bar-long");
            report($"JAK-34 B1. the campaign bar reads {string.Join(", ", labels)}; widest labels {string.Join(", ", fits.Select(f => $"{f.label} {f.text:0}/{f.width:0}"))}"
                   + $"{(narrow.Count > 0 ? "; too narrow: " + string.Join("; ", narrow) : "")}; the long wallet {widest:0} of {room:0} at {size}",
                labels.Count >= 2 && labels[labels.Count - 2].StartsWith("Card Shop") && labels[labels.Count - 1].StartsWith("Trader") && narrow.Count == 0
                && size >= 14 && widest <= room + 0.5f);
            _campaignScreen.Open();
            yield return null;
            _campaignScreen.Close();
        }
    }
}

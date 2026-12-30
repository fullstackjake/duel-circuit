using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-careercheck &lt;folder&gt;` (absolute; with -mods &lt;a fresh empty folder&gt;; docs/dev/CAREER-SPEC-2026-12-01.md 8.4, rows 1-13): Gus's
    /// Scorebook in the game, on its own scratch saves. A circuit win through the results path with hand-made stats (the
    /// Accomplishments row, its count-up time, badges, BEST tags, the merged unlock card and its Scorebook action), a rematch's
    /// repeat pay, a real conceded duel, a live duel settled at load, a road win, the duels that never count (a watched bracket
    /// duel, a replay, a free duel), the Locker's Titles tab and the plate, an old save's back-fill (a fixture made here), and the
    /// Scorebook's two doors. Rows that record a result by hand (not a played duel) say so. Lines: "career check: ok/FAIL".
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator CareerCheck(string folder)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
#if ENABLE_INPUT_SYSTEM
            var keys = InputSystem.AddDevice<Keyboard>("CareerCheckKeys");
#endif
            bool skipCards = CampaignScenes.DebugSkipUnlockCards;
            // Stage 2's daily is chosen from the save's random salt and can pay in a row's second counted duel (Quiet Day in row 6):
            // the rows keep their Stage 1 amounts with the calendar's challenges off (-calendarcheck and -scorebookcheck cover them).
            _campaign.DebugSchedule("nochallenges");
            try
            {
#if ENABLE_INPUT_SYSTEM
                yield return CareerCheckRows(folder, keys);
#else
                yield return CareerCheckRows(folder, null);
#endif
            }
            finally
            {
#if ENABLE_INPUT_SYSTEM
                InputSystem.RemoveDevice(keys);
#endif
                CampaignScenes.DebugSkipUnlockCards = skipCards;
                _campaign.DebugSchedule("on");
                Screen.SetResolution(width0, height0, mode0);
            }
            Debug.Log("career check: done");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private IEnumerator CareerCheckRows(string folder, object? keyboard)
        {
            Directory.CreateDirectory(folder);
            int shots = 0;
            void Report(string what, bool ok) => Debug.Log($"career check: {(ok ? "ok  " : "FAIL")} {what}");
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"career-{shots++:00}-{name}.png"));
                yield return Frames(2);
            }
            IEnumerator PressEscape()
            {
#if ENABLE_INPUT_SYSTEM
                if (keyboard is Keyboard k)
                {
                    InputSystem.QueueStateEvent(k, new KeyboardState(Key.Escape));
                    yield return Frames(2);
                    InputSystem.QueueStateEvent(k, new KeyboardState());
                    yield return Frames(2);
                }
#endif
                yield return null;
            }
            bool YourTurnWaits() => _runner != null && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
            // Your seat played by the QA stand-in (a skilled SmartDuelist, made by NewDuel when _qaPlaying is on), its answers given
            // as a click would, until stop() or the duel ends.
            IEnumerator PlayAdvised(Func<bool> stop, float seconds)
            {
                var tried = new Dictionary<object, int>();
                for (float until = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < until && !stop() && _runner != null && !_runner.IsFinished;)
                {
                    yield return null;
                    if (!YourTurnWaits() || _view.Fx.Busy) continue;
                    var set = _human!.Current!;
                    tried.TryGetValue(set.Prompt, out int attempt);
                    tried[set.Prompt] = attempt + 1;
                    byte[]? want = null;
                    try { want = _qaAdvisor?.Respond(set.Prompt, attempt); } catch (Exception) { want = null; }
                    if (want != null) { _human.Submit(want); _answerReady = true; _view.ShowChoices(null, false); }
                    else if (set.CanCancel) _view.Prompt.CancelSelection();
                    else _view.Prompt.ClickChoice(0);
                    yield return Frames(2);
                }
            }
            // Duel! on a circuit match's versus with the stand-in at your seat, to your first decision.
            IEnumerator AdvisedDuel(int c, int m)
            {
                _campaignScreen.Open();
                yield return Frames(2);
                _campaignScreen.DebugTryDuel(c, m);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                _qaPlaying = true;
                if (_scenes.Buttons.TryGetValue("Duel!", out var go)) go();
                yield return Until(YourTurnWaits, 90);
                _qaPlaying = false;
            }
            int Plays(DuelStats? s) => s == null ? -1 : s.Monsters + s.Spells + s.Traps;
            string CareerLines(Profile p) { var sb = new StringBuilder(); p.Career.Write(sb); return sb.ToString(); }
            int Earned(Profile p, string kind) => p.DpEarned.TryGetValue(kind, out var n) ? n : 0;
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");

            yield return new WaitForSecondsRealtime(0.5f);
            // Never a real save: -mods must be a fresh scratch folder, none of the game's own (the -championscheck rule).
            var mods = ChampionsModsFolder();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\")" : null;
            if (refused != null)
            {
                Report($"refused: {refused}; the check wrote nothing", false);
                yield break;
            }
            CampaignScreen.HoldRoadInvite = true;
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            var career = _campaign.Career;
            var circuits = _campaign.Circuits;
            Report($"accomplishments.txt loads: {career.All.Count} entries, {career.Titles.Count} titles, {career.Posters.Count} posters; problems: {career.Problems.Count} {string.Join("; ", career.Problems.Take(3))}",
                career.All.Count(a => a.Scope == AccScope.Duel && !a.Hidden) == 29 && career.All.Count(a => a.Scope == AccScope.Career && !a.Hidden) == 24 && career.Problems.Count == 0);

            // ---- A fresh save (Profile.New: back-filled already), every scene seen, no level-ups in the way -------------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 100_000);
            profile.Exp = 50_000_000;
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc);
            // Bests a first win would set without a fact chip of their own (the streak, the longest duel), set high: row 3's two badges.
            // (The streak's best under On a Roll's first tier, so no tier pays; Not a Scratch already at its first tier, as a save that
            // won flawless before: the first win's flawless count crosses nothing, and row 1 pays its two first-times alone.)
            profile.Career.Bests["streak"] = new CareerBest { Key = "streak", Value = 3, Date = "2026-01-01" };
            profile.Career.Bests["longest"] = new CareerBest { Key = "longest", Value = 99, Date = "2026-01-01" };
            profile.Career.Earned["spotless-run"] = new AccRecord { Id = "spotless-run", Tier = 1, First = "2026-01-01" };
            _campaign.Save();
            Report($"a new save is made back-filled (careerbf written): BackfillDone {profile.Career.BackfillDone}", profile.Career.BackfillDone);

            DuelStats Stats(int bighit, int taken, int traps = 0)
            {
                var t = new DuelTally(_cardPack) { FirstPlayer = 0, Turns = 7, Winner = 0, BiggestHit = bighit, MostDamageInATurn = bighit, DamageTaken = taken, LowestLp = 8000 - taken };
                return new DuelStats(t, _cardPack) { Monsters = 1, Summons = 1, Traps = traps, LowestLpDamage = 8000 - taken };
            }
            // The check's result hook: a win recorded at (circuit, match) as the duel's end records it (Record, the card unlocks, the
            // Career with the hand-made stats, the save), then the results screen through BeginCampaignResults. Not a played duel.
            IEnumerator HookWin(int c, int m, DuelStats stats)
            {
                var p = _campaign.Profile!;
                int shopBefore = circuits.ShopYear(p);
                var reward = circuits.Record(p, c, m, 0);
                var ctx = new CareerDuelContext
                {
                    Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = 0, Opponent = circuits.All[c].Matches[m].Character.Id, Reward = reward,
                    DeckName = p.Deck, MainDeck = _library.Contains(p.Deck) ? _library.Load(p.Deck).Main.ToList() : new List<uint>(),
                };
                _campaign.AfterDuel(reward, circuits.All[c].Band, stats.Tally, false, false, ctx, stats);
                _campaign.Save();
                _campaignScreen.Close();
                _campaignMatch = (c, m);
                _pickDeck[0] = p.Deck;
                BeginCampaignResults(c, m, reward, shopBefore, 0, false, stats.Tally);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 6);
                yield return Frames(3);
            }

            // ---- 1. A first win with Heavy Hitter and Spotless: "Accomplishments +200" ------------------------------------------
            int dp1 = profile.Dp, duel1 = Earned(profile, Ledger.AccomplishDuel);
            yield return HookWin(0, 0, Stats(3200, 0));
            yield return Shot("first-win-results");
            var r1 = _scenes.LastResults!;
            var row1 = r1.Earnings.FirstOrDefault(e => e.what == CampaignState.CareerRowLabel);
            Report($"1. a circuit win (result hook) with Heavy Hitter and Spotless: rows [{string.Join(", ", r1.Earnings.Select(e => $"{e.what} {e.dp}"))}]; total {r1.TotalDp:N0} = DP {profile.Dp:N0}, shown {_scenes.DebugShownDp:N0}, from {r1.TotalDp - r1.Earnings.Sum(e => e.dp):N0} (before {dp1:N0}); accomplish.duel +{Earned(profile, Ledger.AccomplishDuel) - duel1}",
                row1.dp == 200 && r1.TotalDp == profile.Dp && _scenes.DebugShownDp == profile.Dp && r1.TotalDp - r1.Earnings.Sum(e => e.dp) == dp1
                && Earned(profile, Ledger.AccomplishDuel) - duel1 == 200 && r1.Career?.FirstDp == 200 && r1.Earnings.Last().what == CampaignState.CareerRowLabel);

            // ---- 3. Badges: two first-times ---------------------------------------------------------------------------------------
            var badges1 = _scenes.DebugBadges.ToList();
            var tips = GetComponentsInChildren<TipOnHover>(true).Where(t => t.Title == "Heavy Hitter" || t.Title == "Spotless").Select(t => t.Title).Distinct().ToList();
            Report($"3. badges: {badges1.Count} shown [{string.Join(", ", badges1.Select(b => $"{b.mark} {b.name}"))}], more \"{_scenes.DebugBadgeMore}\"; hover names [{string.Join(", ", tips)}]",
                badges1.Count == 2 && badges1.All(b => b.mark == "1") && badges1.Select(b => b.name).SequenceEqual(new[] { "Heavy Hitter", "Spotless" })
                && _scenes.DebugBadgeMore == "" && tips.Count == 2);
            // ---- 4. BEST on the BIGGEST HIT chip ---------------------------------------------------------------------------------
            var tags1 = _scenes.DebugBestTags.ToList();
            Report($"4. a new biggest hit (3,200) puts BEST on the BIGGEST HIT chip: tags on [{string.Join(", ", tags1)}]; new bests [{string.Join(", ", r1.Career?.NewBests ?? new List<string>())}]",
                tags1.Contains("BIGGEST HIT") && r1.Career?.NewBests.Contains("bighit") == true);

            // ---- 5. The unlock card: two first-times merged; Scorebook on the first; Continue resumes ----------------------------
            CampaignScenes.DebugSkipUnlockCards = false;
            if (_scenes.Buttons.TryGetValue("Continue", out var cont1)) cont1();
            yield return Until(() => _scenes.UnlockShowing, 4);
            var kinds = _scenes.DebugUnlockKinds.ToList();
            int accAt = kinds.IndexOf(UnlockKind.Accomplishment);
            int cardCount = kinds.Count;
            for (int guard = 0; guard < 20 && _scenes.UnlockShowing && _scenes.DebugCardIndex < accAt; guard++) { _scenes.DebugNext(); yield return Frames(2); }
            yield return Shot("unlock-card");
            var card = _scenes.DebugCard;
            string actionLabel = _scenes.DebugActionLabel;
            string cardWords = card == null ? "(none)" : $"\"{card.Title}\" [{string.Join(" | ", card.Lines)}], action \"{actionLabel}\"";
            _scorebookOpenedOn = ("", null);
            _scenes.DebugCardAction();
            yield return Frames(4);
            bool opened = _scorebook.IsOpen && _scorebookOpenedOn.tab == "accomplishments" && _scorebookOpenedOn.focus == "heavy-hitter";
            yield return Shot("scorebook-from-card");
            _scorebook.Close();
            yield return Frames(4);
            bool resumed = accAt + 1 < cardCount ? _scenes.UnlockShowing && _scenes.DebugCardIndex == accAt + 1 : !_scenes.UnlockShowing;
            Report($"5. the unlock cards: {cardCount} ({string.Join(", ", kinds)}); the accomplishment card at {accAt + 1} reads {cardWords}; its action opened the Scorebook on {_scorebookOpenedOn.tab}/{_scorebookOpenedOn.focus} ({opened}); closing it {(accAt + 1 < cardCount ? $"shows card {accAt + 2}" : "ends the cards")} ({resumed})",
                accAt >= 0 && card != null && card.Kind == UnlockKind.Accomplishment && card.Title == "2 accomplishments" && card.Count == 2
                && card.Lines.Contains("Accomplished: Heavy Hitter · +100 DP") && card.Lines.Contains("Accomplished: Spotless · +100 DP")
                && actionLabel == "Scorebook" && opened && resumed);
            for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
            yield return Until(() => _campaignScreen.IsOpen || _storyScreen.IsOpen, 4);
            CampaignScenes.DebugSkipUnlockCards = true;

            // ---- 2. The count-up's end with the row is at most 0.25 s past the same result without it, and never past 4.5 s --------
            {
                _campaignScreen.Close();
                _scenes.ShowResults(r1, () => { }, () => { }, () => { });
                yield return Frames(2);
                float with = _scenes.DebugCountUpLength;
                var r2 = new CampaignScenes.Results
                {
                    Won = r1.Won, Headline = r1.Headline, Speaker = r1.Speaker, Quote = r1.Quote, Circuit = r1.Circuit, TotalDp = r1.TotalDp - row1.dp,
                    Progress = r1.Progress.ToList(), Record = r1.Record, Exp = r1.Exp, ExpTotal = r1.ExpTotal, Tally = r1.Tally, TallyKnown = true,
                    Portrait = r1.Portrait, ProgressAt = r1.ProgressAt, ProgressNew = r1.ProgressNew, Tier = r1.Tier, Ribbon = r1.Ribbon, Cards = r1.Cards!.ToList(),
                    Career = new CareerResult(),
                };
                r2.Earnings.AddRange(r1.Earnings.Where(e => e.what != CampaignState.CareerRowLabel));
                _scenes.ShowResults(r2, () => { }, () => { }, () => { });
                yield return Frames(2);
                float without = _scenes.DebugCountUpLength;
                Report($"2. the count-up ends at {with:0.000} s with the row, {without:0.000} s without (+{with - without:0.000} s; at most 0.25, never past 4.5)",
                    with > 0 && without > 0 && with - without <= 0.2501f && with - without > 0 && with <= 4.5001f);
                _scenes.Close();
            }

            // ---- 3 (cont.). Five earned: three badges and "+2 more" -------------------------------------------------------------
            {
                var five = new CareerResult();
                foreach (var id in new[] { "heavy-hitter", "spotless", "trapper", "swarm" })
                    if (career.Find(id) is AccDef d) five.Earned.Add(new AccEarned { Def = d, First = true });
                if (career.Find("trapsmith") is AccDef line) five.Earned.Add(new AccEarned { Def = line, Tier = 1 });
                var r5 = new CampaignScenes.Results { Won = true, Headline = "Victory!", Speaker = "Check", TotalDp = profile.Dp, Cards = new List<UnlockCard>(), Career = five };
                _scenes.ShowResults(r5, () => { }, () => { }, () => { });
                yield return Frames(2);
                yield return Shot("five-badges");
                var shown = _scenes.DebugBadges.ToList();
                Report($"3. five earned: {shown.Count} badges [{string.Join(", ", shown.Select(b => $"{b.mark} {b.name}"))}] and \"{_scenes.DebugBadgeMore}\"",
                    shown.Count == 3 && _scenes.DebugBadgeMore == "+2 more" && shown[0].name == "Heavy Hitter");
                _scenes.Close();
            }

            // ---- 6 and 4b. A rematch with Spotless again: "+25" under accomplish.repeat; the same hit is no new best ----------------
            {
                int rep0 = Earned(profile, Ledger.AccomplishRepeat), duel0 = Earned(profile, Ledger.AccomplishDuel);
                yield return HookWin(0, 0, Stats(3200, 0));
                yield return Shot("rematch-results");
                var r6 = _scenes.LastResults!;
                var row6 = r6.Earnings.FirstOrDefault(e => e.what == CampaignState.CareerRowLabel);
                Report($"6. a rematch (result hook) with Spotless again: rows [{string.Join(", ", r6.Earnings.Select(e => $"{e.what} {e.dp}"))}]; accomplish.repeat +{Earned(profile, Ledger.AccomplishRepeat) - rep0}, accomplish.duel +{Earned(profile, Ledger.AccomplishDuel) - duel0}",
                    row6.dp == 25 && Earned(profile, Ledger.AccomplishRepeat) - rep0 == 25 && Earned(profile, Ledger.AccomplishDuel) == duel0 && r6.TotalDp == profile.Dp);
                Report($"4. the same biggest hit again is no new best: BEST tags [{string.Join(", ", _scenes.DebugBestTags)}]", !_scenes.DebugBestTags.Contains("BIGGEST HIT"));
                if (_scenes.Buttons.TryGetValue("Continue", out var cont6)) cont6();
                yield return Until(() => _campaignScreen.IsOpen, 4);
            }

            // ---- 7. A real duel, conceded: no row, no badge; conceded + 1, played unchanged ---------------------------------------
            Ygo.Engine.Replays.Replay? conceded = null;
            {
                int conc0 = profile.Career.Total("conceded"), played0 = profile.Career.Total("played"), duels0 = profile.Career.Total("duels");
                yield return AdvisedDuel(0, 1);
                bool watched = _stats != null;
                // A card played first (the stand-in plays until the stats count one), so a concession that counted plays would show.
                yield return PlayAdvised(() => Plays(_stats) > 0, 120);
                int playedInDuel = Plays(_stats);
                yield return Until(YourTurnWaits, 30);
                yield return Shot("duel-before-concede");
                ConcedeDuel();
                yield return Until(() => _announcedResult, 20);
                conceded = _recording;
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 8);
                yield return Shot("conceded-results");
                var r7 = _scenes.LastResults;
                Report($"7. a real duel, {playedInDuel} card(s) played, then conceded (stats watched {watched}): rows [{string.Join(", ", r7?.Earnings.Select(e => $"{e.what} {e.dp}") ?? new string[0])}], badges {_scenes.DebugBadges.Count}; conceded {conc0} -> {profile.Career.Total("conceded")}, played {played0} -> {profile.Career.Total("played")}, duels {duels0} -> {profile.Career.Total("duels")}",
                    watched && playedInDuel > 0 && r7 != null && r7.Earnings.All(e => e.what != CampaignState.CareerRowLabel) && _scenes.DebugBadges.Count == 0
                    && profile.Career.Total("conceded") == conc0 + 1 && profile.Career.Total("played") == played0 && profile.Career.Total("duels") == duels0 + 1);
                if (_scenes.Buttons.TryGetValue("Continue", out var cont7)) cont7();
                yield return Until(() => _campaignScreen.IsOpen, 4);
            }

            // ---- 7b. A real duel played out and won through the circuit's own end, the stats live: its context and its plays ----------
            {
                int played0 = profile.Career.Total("played"), duels0 = profile.Career.Total("duels"), wins0 = profile.Career.Total("wins");
                yield return AdvisedDuel(0, 0);
                bool live = _stats != null;
                yield return PlayAdvised(() => false, 420);
                int winner = _board.Winner, inDuel = Plays(_stats);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 10);
                yield return Shot("played-win-results");
                var ctx = _campaign.DebugLastContext;
                var want = _library.Load(profile.Deck).Main.Select(c => Banlist.BaseCode(c, _cardPack!)).OrderBy(c => c).ToList();
                var match = circuits.All[0].Matches[0].Character;
                bool ctxOk = ctx != null && ctx.Mode == CareerMode.Circuit && ctx.End == DuelEnd.Natural && ctx.Winner == winner && ctx.Opponent == match.Id
                             && ctx.Partner == "" && !ctx.Tag && !ctx.Loaner && ctx.DeckName == profile.Deck && ctx.MainDeck.OrderBy(c => c).SequenceEqual(want)
                             && _campaign.LastAfterDuel is { } lad && ReferenceEquals(ctx.Reward, lad.reward);
                Report($"7b. a duel played out by the stand-in through the circuit's end (stats live {live}): winner {winner}, {inDuel} card(s) played; context {ctx?.Mode} {ctx?.End} vs {ctx?.Opponent}, deck \"{ctx?.DeckName}\" ({ctx?.MainDeck.Count} cards), loaner {ctx?.Loaner}, tag {ctx?.Tag}, the reward recorded ({ctxOk}); played {played0} -> {profile.Career.Total("played")}, duels {duels0} -> {profile.Career.Total("duels")}, wins {wins0} -> {profile.Career.Total("wins")}",
                    live && winner == 0 && inDuel > 0 && ctxOk && profile.Career.Total("played") == played0 + inDuel && profile.Career.Total("duels") == duels0 + 1 && profile.Career.Total("wins") == wins0 + 1);
                if (_scenes.Buttons.TryGetValue("Continue", out var cont)) cont();
                yield return Until(() => _campaignScreen.IsOpen || _storyScreen.IsOpen, 4);
                for (int guard = 0; guard < 40 && _storyScreen.IsOpen; guard++) { _storyScreen.DebugAdvance(); yield return new WaitForSecondsRealtime(0.2f); }
                yield return Until(() => _campaignScreen.IsOpen, 4);

                // The context for the other settle paths' inputs: a tag lineup with a loaner (CareerContext's own rules: the lead's deck,
                // the loaner's name, the partner, Tag), and a duel left mid-way (Left, a loss whoever was ahead).
                var tagWas = _tag;
                var recipe = circuits.All[0].Matches[0].Deck;
                _tag = new TagLineup { Characters = new[] { -1, 0, 1, 2 }, Decks = new[] { Loaners.NameFor(recipe), "", "", "" } };
                var tagCtx = CareerContext(CareerMode.Tag, null, "lead-id", true, "partner-id");
                _tag = tagWas;
                var leftCtx = CareerContext(CareerMode.Bracket, null, "them", false, end: DuelEnd.Left);
                Report($"7b. CareerContext: a tag duel with a loaner reads mode {tagCtx.Mode}, tag {tagCtx.Tag}, loaner {tagCtx.Loaner}, partner {tagCtx.Partner}, deck \"{tagCtx.DeckName}\"; a duel left reads {leftCtx.End}, winner {leftCtx.Winner}",
                    tagCtx.Mode == CareerMode.Tag && tagCtx.Tag && tagCtx.Loaner && tagCtx.Partner == "partner-id" && tagCtx.Opponent == "lead-id"
                    && tagCtx.DeckName == $"{DeckTitle(recipe)} (loaner)" && leftCtx.End == DuelEnd.Left && leftCtx.Winner == 1);
            }

            // ---- 8. A live circuit duel left, the save reloaded: the notice; losses + 1, left + 1 ----------------------------------
            {
                int losses0 = profile.Career.Total("losses"), left0 = profile.Career.Total("left");
                _campaign.BeginLiveDuel(new LiveDuel { Kind = LiveDuels.Circuit, Event = 0, Match = 1 }); // Duel!'s own record (saved)
                var copy = Path.Combine(folder, "live-save.txt");
                File.Copy(_campaign.SavePath, copy, overwrite: true);
                _campaignScreen.Close();
                _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                string notice = _campaign.AlleyNotice;
                _campaignScreen.Open();
                yield return Frames(3);
                yield return Shot("left-notice");
                Report($"8. a live circuit duel, reloaded: notice \"{Plain(_campaignScreen.StatusText)}\"; losses {losses0} -> {profile.Career.Total("losses")}, left {left0} -> {profile.Career.Total("left")}",
                    notice.Contains("mid-duel") && Plain(_campaignScreen.StatusText).Contains("mid-duel") && profile.LiveDuel == null
                    && profile.Career.Total("losses") == losses0 + 1 && profile.Career.Total("left") == left0 + 1);
            }

            // ---- 9. A road win (FinishRoadDuel with hand-made stats, not a played duel): duels + 1, a first-time, no repeat ----------
            {
                var p = profile;
                var road = _campaign.Road;
                p.LibraryOpen = true;
                foreach (var sc in _story.Scenes) Story.MarkSeen(p, sc);
                _campaign.Save();
                bool started = road.IsOpen(p) && RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]) != null;
                if (started && p.Road.Active is { Phase: RoadPhase.Fork }) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                if (started && p.Road.Active is { Phase: RoadPhase.Duel } a)
                {
                    var (_, opponent, _) = RoadPlay.Next(p.Road, road, _roster);
                    RoadPlay.BeginDuel(p.Road);
                    _campaign.Save();
                    int duels0 = p.Career.Total("duels"), first0 = Earned(p, Ledger.AccomplishDuel), rep0 = Earned(p, Ledger.AccomplishRepeat);
                    var runner = _runner;
                    _runner = null; // (the last duel's end reason is not this one's)
                    _roadDuel = new RoadDuel { Opponent = opponent, Rental = a.Deck, LiveKey = p.Road.LiveDuel ?? "", Title = "check" };
                    _board = new BoardState { Winner = 0 };
                    _watching = null;
                    _stats = Stats(0, 0, traps: 4); // Trapper (first) and Spotless again (no repeat on the Road)
                    _campaignScreen.Close();
                    FinishRoadDuel();
                    _runner = runner;
                    var last = _campaign.LastCareer;
                    yield return Until(() => _campaignScreen.RoadShown && _campaignScreen.RoadPanel == "result", 6);
                    yield return Shot("road-result");
                    var rows = _campaignScreen.RoadRows.Where(r => r.StartsWith("result |")).ToList();
                    Report($"9. a road win: duels {duels0} -> {p.Career.Total("duels")}; first-time +{Earned(p, Ledger.AccomplishDuel) - first0} ({string.Join(", ", last?.Earned.Where(e => e.First).Select(e => e.Def.Name) ?? new string[0])}), repeat +{Earned(p, Ledger.AccomplishRepeat) - rep0} (Spotless met again: {last?.Earned.Any(e => !e.First && e.Def.Id == "spotless")}); the panel: {string.Join(" / ", rows)}; its card waits ({_campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Accomplishment)})",
                        p.Career.Total("duels") == duels0 + 1 && Earned(p, Ledger.AccomplishDuel) - first0 == 100 && Earned(p, Ledger.AccomplishRepeat) == rep0
                        && last?.Earned.Any(e => e.First && e.Def.Id == "trapper") == true && last.Earned.Any(e => !e.First && e.Def.Id == "spotless")
                        && rows.Any(r => r.Contains("Accomplished: Trapper")) && _campaign.PendingUnlocks.Any(c => c.Kind == UnlockKind.Accomplishment));
                    _roadDuel = null;
                    _stats = null;
                    _campaignScreen.HideRoad();
                    // Its cards show as the next campaign screen opens.
                    _campaignScreen.Open();
                    yield return Until(() => _scenes.UnlockShowing, 3);
                    for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                    yield return Until(() => _campaignScreen.IsOpen, 3);
                }
                else Report($"9. a road win: no road run to play (open {road.IsOpen(p)}, started {started}, phase {p.Road.Active?.Phase})", false);
            }

            // ---- 10. A watched bracket duel, a replay and a free duel: the Career's lines unchanged byte for byte -------------------
            {
                var notes = new List<string>();
                bool noStats = true;
                // A real Locals bracket, you out in the quarter-finals, the rounds settled up to the final; the final watched (CPU
                // against CPU, the watched-final branch of FinishBracketDuel): no stats, and its end calls no Career.
                _campaignScreen.Close();
                var lib = _campaign.Library;
                for (int m = 0; m < lib.Cups[0].Matches.Count; m++) profile.LibraryWins[lib.Key(0, m)] = 1;
                profile.LibraryOpen = true;
                profile.Bracket = null;
                profile.Earn(Ledger.Debug, Brackets.LocalsEntry);
                var bracket = Brackets.EnterLocals(profile, lib, 0, _campaign.Ratings, profile.Deck);
                if (bracket != null)
                {
                    Brackets.RecordYours(profile, lib, bracket, 1, false, _campaign.Matchups);
                    for (int r = bracket.CurrentRound(); r < bracket.Rounds - 1; r++) Brackets.SimulateRound(bracket, r, _campaign.Matchups);
                }
                _campaign.Save();
                var before = CareerLines(profile);
                bool watchedFinal = false, seat0Portrait = false;
                if (bracket != null && bracket.Pending(bracket.Final) && !bracket.IsYours(bracket.Final))
                {
                    ShowBracket();
                    yield return new WaitForSecondsRealtime(0.6f);
                    _bracketScreen.DebugWatch();
                    yield return Until(() => _runner != null && !_runner.IsFinished && _bracketWatch, 10);
                    yield return new WaitForSecondsRealtime(0.8f);
                    watchedFinal = _bracketWatch;
                    noStats &= _stats == null;
                    // Seat 0 is a character here: its portrait is placed (the plate isn't yours, so no title and no blank plate).
                    seat0Portrait = !Portraits.Has(_players[0].Id) || _view.DebugPortraitPlaced(0);
                    yield return Shot("watched-final");
                    yield return Until(() => _announcedResult, 240);
                    notes.Add($"watched final {_players[0].Name} v {_players[1].Name} ended {_announcedResult} (seat 0 portrait placed {_view.DebugPortraitPlaced(0)})");
                    yield return Until(() => _bracketScreen.IsOpen, 8);
                    _bracketScreen.Close();
                }
                else notes.Add("no bracket final to watch");
                noStats &= CareerLines(profile) == before && watchedFinal && seat0Portrait;
                // A replay (the conceded duel's).
                if (conceded != null)
                {
                    WatchReplay(conceded, 0);
                    _paused = false;
                    yield return new WaitForSecondsRealtime(3f);
                    noStats &= _stats == null && _watching != null;
                    notes.Add($"replay watched {_watching != null}");
                }
                else notes.Add("no replay to watch");
                // A free duel you play, conceded.
                _pickCharacter[0] = -1;
                _pickDeck[0] = profile.Deck;
                NewDuel();
                _paused = false;
                yield return Until(YourTurnWaits, 90);
                noStats &= _stats == null;
                ConcedeDuel();
                yield return Until(() => _announcedResult, 20);
                notes.Add($"free duel ended {_announcedResult}");
                var after = CareerLines(profile);
                Report($"10. a watched bracket duel, a replay and a free duel ({string.Join(", ", notes)}): no stats ({noStats}); the Career's lines unchanged ({before.Length} chars, same {after == before})",
                    noStats && after == before && conceded != null && watchedFinal);
            }

            // ---- 11. The Locker's Titles tab: wear Trapsmith (a tier set by the check); the next duel's plate shows it --------------
            {
                profile.Career.Earned["trapsmith"] = new AccRecord { Id = "trapsmith", Tier = 3, First = "2026-12-01" };
                _campaign.Save();
                var plates = new List<string>();
                var lockerRows = new List<(string text, bool owned)>();
                string note = "";
                try
                {
                    foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                        _campaignScreen.Open();
                        yield return Frames(2);
                        _campaignScreen.DebugOpenLocker();
                        lockerRows = _campaignScreen.DebugLockerTitles(true);
                        note = _campaignScreen.DebugWearTitle("trapsmith");
                        yield return Shot($"locker-titles-{h}");
                        _campaignScreen.DebugCloseLocker();
                    }
                    // The next duel: your plate reads it (circuit 0, match 1; conceded after).
                    foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                        _campaignScreen.Open();
                        yield return Frames(2);
                        _campaignScreen.DebugTryDuel(0, 1);
                        yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                        if (_scenes.Buttons.TryGetValue("Duel!", out var duel)) duel();
                        yield return Until(YourTurnWaits, 90);
                        plates.Add($"{w}x{h} \"{_view.DebugPlateTitle}\"");
                        yield return Shot($"plate-title-{h}");
                        ConcedeDuel();
                        yield return Until(() => _announcedResult, 20);
                        yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 8);
                        if (_scenes.Buttons.TryGetValue("Continue", out var cont)) cont();
                        yield return Until(() => _campaignScreen.IsOpen, 4);
                    }
                }
                finally { Screen.SetResolution(1920, 1080, FullScreenMode.Windowed); }
                Report($"11. the Locker's Titles tab: {lockerRows.Count} cells ({lockerRows.Count(r => r.owned) - 1} owned; first \"{lockerRows.FirstOrDefault().text}\"), wearing Trapsmith says \"{note}\"; the next duel's plate: {string.Join(", ", plates)}",
                    lockerRows.Count == career.TitlesListed(profile).Count + 1 && lockerRows.Count <= career.Titles.Count && lockerRows[0].text == "None" && lockerRows.Any(r => r.owned && r.text == "Trapsmith")
                    && note == "Your plate reads Trapsmith from your next duel." && profile.Career.Title == "trapsmith"
                    && plates.Count == 2 && plates.All(pl => pl.EndsWith("\"Trapsmith\"")));
            }

            // ---- 12. Back-fill: an old-save fixture (38 wins, 32 beaten) loads: +600 under accomplish.backfill, once -----------------
            {
                var fixture = Path.Combine(folder, "old-save-fixture.txt");
                var fx = Profile.Load(_campaign.SavePath)!;
                fx.Career = new CareerStats(); // a save from before the Scorebook: no career lines at all
                fx.DpEarned.Remove(Ledger.AccomplishBackfill);
                fx.Wins.Clear();
                fx.Losses.Clear();
                var ids = _roster.Select(c => c.Id).Distinct().Take(32).ToList();
                for (int i = ids.Count; i < 32; i++) ids.Add($"fixture-duelist-{i}");
                for (int i = 0; i < 32; i++) fx.Wins[ids[i]] = i < 6 ? 2 : 1; // 6 x 2 + 26 x 1 = 38 wins, 32 beaten
                fx.Losses[ids[0]] = 5;
                fx.LiveDuel = null;
                fx.Seen.Remove("scorebook-memory");
                // A scene the old save still had queued (its story queue): it must survive the back-fill's own scene.
                fx.StoryQueue.Clear();
                fx.StoryQueue.Add(new StoryBatch { Events = { "check-pending-scene" } });
                fx.Save(fixture, backup: false);
                string Sha(string path) { using var sha = System.Security.Cryptography.SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))); }
                var sha0 = Sha(fixture);
                var copy = Path.Combine(folder, "old-save-copy.txt");
                File.Copy(fixture, copy, overwrite: true);
                _campaignScreen.Close();
                _campaign.PendingUnlocks.Clear();
                _campaign.DebugLoadSave(copy);
                profile = _campaign.Profile!;
                int bf = Earned(profile, Ledger.AccomplishBackfill), dpAfter = profile.Dp;
                string noticeLine = _campaign.CatchUpNote;
                var batches = _campaign.TakeQueuedStory();
                bool queued = batches.Any(b => b.Events.Contains("careerbackfill"));
                bool kept = batches.Any(b => b.Events.Contains("check-pending-scene"));
                foreach (var b in batches) _campaign.StoryPlayed(b);
                int cards = _campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Accomplishment);
                _campaignScreen.Open();
                yield return Until(() => _scenes.UnlockShowing, 3);
                yield return Shot("backfill-card");
                for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                yield return Until(() => _campaignScreen.IsOpen, 3);
                yield return Shot("backfill-notice");
                string status = Plain(_campaignScreen.StatusText);
                // Reloaded: nothing more.
                var again = Path.Combine(folder, "old-save-reload.txt");
                File.Copy(_campaign.SavePath, again, overwrite: true);
                _campaignScreen.Close();
                _campaign.DebugLoadSave(again);
                profile = _campaign.Profile!;
                Report($"12. back-fill: wins {profile.Wins.Values.Sum()}, beaten {career.Value(profile, "beaten")}: accomplish.backfill {bf} ({string.Join(", ", profile.Career.Earned.Values.Where(e => e.Tier > 0).Select(e => $"{e.Id} {e.Tier}"))}), "
                       + $"the scene queued {queued}, the save's own queued scene kept {kept}, {cards} card, the notice \"{status}\"; reloaded: backfill {Earned(profile, Ledger.AccomplishBackfill)}, DP {dpAfter:N0} -> {profile.Dp:N0}; the fixture unchanged {Sha(fixture) == sha0}; from memory [{string.Join(",", profile.Career.FromMemory)}]",
                    bf == 600 && queued && kept && cards == 1 && noticeLine.Contains("Gus found your old record: +600 DP") && status.Contains("Gus found your old record: +600 DP")
                    && Earned(profile, Ledger.AccomplishBackfill) == 600 && profile.Dp == dpAfter && Sha(fixture) == sha0 && profile.Career.BackfillDone
                    && profile.Career.Total("wins") >= 38);
            }

            // ---- 13. The wallet line and the Menu item open the Scorebook; Esc goes back to where it was opened ---------------------
            {
                _campaignScreen.Open();
                yield return Frames(3);
                bool button = _campaignScreen.DebugWalletButton;
                _campaignScreen.DebugClickWallet();
                yield return Frames(3);
                bool fromWallet = _scorebook.IsOpen && !_campaignScreen.IsOpen;
                yield return Shot("scorebook-from-wallet");
                yield return PressEscape();
                bool escaped = !_scorebook.IsOpen;
                if (_scorebook.IsOpen) _scorebook.Close();
                yield return Frames(3);
                bool backToCampaign = _campaignScreen.IsOpen;
                _campaignScreen.Close();
                _menu.Open();
                yield return Frames(3);
                var item = _menu.DebugItems.FirstOrDefault(i => i.choice == MainMenu.Choice.Scorebook);
                yield return Shot("menu-scorebook");
                _menu.DebugChoose(MainMenu.Choice.Scorebook);
                yield return Frames(3);
                bool fromMenu = _scorebook.IsOpen && !_menu.IsOpen;
                yield return PressEscape();
                bool escaped2 = !_scorebook.IsOpen;
                if (_scorebook.IsOpen) _scorebook.Close();
                yield return Frames(3);
                bool backToMenu = _menu.IsOpen;
                // The Accomplishments tab's "Gus's board" button: the Scorebook closes and the bounty board opens (Gus's intro seen).
                _menu.Close();
                profile.Seen.Add(BountyBoard.IntroScene);
                OpenScorebook(ScorebookFrom.Campaign, "accomplishments");
                yield return Frames(3);
                var board = GetComponentsInChildren<UnityEngine.UI.Button>(false)
                    .FirstOrDefault(b => b.GetComponentInChildren<UnityEngine.UI.Text>()?.text.Contains("Gus's board") == true);
                yield return Shot("scorebook-board-button");
                board?.onClick.Invoke();
                yield return Frames(3);
                bool boardOpen = board != null && !_scorebook.IsOpen && _campaignScreen.IsOpen && _campaignScreen.DebugBountiesOpen;
                yield return Shot("bounties-from-scorebook");
                Report($"13. the Scorebook's \"{board?.GetComponentInChildren<UnityEngine.UI.Text>()?.text}\" button closes it and opens the bounty board ({boardOpen})", boardOpen);
                _campaignScreen.DebugCloseBounties();
                _campaignScreen.Close();
                _menu.Open();
                Report($"13. the wallet line (a button: {button}) opens the Scorebook ({fromWallet}) and its close goes back to the campaign screen ({backToCampaign}); the Menu's \"{item.title}\" (shut {item.locked}) opens it ({fromMenu}) and its close goes back to the Menu ({backToMenu}); Esc closed it itself: {escaped}, {escaped2}",
                    button && fromWallet && backToCampaign && item.title == "SCOREBOOK" && !item.locked && fromMenu && backToMenu && escaped && escaped2);
                _menu.Close();
            }

            // ======================================================================================================================
            // Gap rows (JAK-57's evidence pass): the settle paths the circuit's played win doesn't cover, and the hand-over of a
            // count's unlock cards. Each path runs on its own fresh save, started through the path's own door (a versus screen and
            // its Duel!), a real duel to your first decision, then the CPU concedes (DuelRunner.Concede for seat 1: a concession by
            // them is a plain win in the record, paid as one), so the real settle code runs to the real results screen. No cards are
            // played, so no accomplishment is earned: the ledger lines say that, and the rows say "won by their concession".
            // ======================================================================================================================
            Profile GapSave()
            {
                _scenes.Close();
                _campaignScreen.Close();
                if (_menu.IsOpen) _menu.Close();
                _campaign.Start(CampaignState.Starters[1]);
                var np = _campaign.Profile!;
                DebugSetDp(np, 400_000);
                np.Exp = 50_000_000;
                foreach (var sc in _story.Scenes) Story.MarkSeen(np, sc);
                _campaign.PendingUnlocks.Clear(); // (a row's leftover cards are not the next row's)
                _campaign.Save();
                return np;
            }
            int AccTotal(Profile q) => Earned(q, Ledger.AccomplishDuel) + Earned(q, Ledger.AccomplishRepeat) + Earned(q, Ledger.AccomplishCareer) + Earned(q, Ledger.AccomplishBackfill);
            // Their concession, as ConcedeDuel gives yours: the duel ends now as your win.
            void TheyConcede()
            {
                _runner!.Concede(1, DuelRunner.ReasonConceded);
                _view.ShowChoices(null, false);
                _paused = false;
                _answerReady = true;
            }
            // One settle path: its door (begin), the versus's Duel!, a real duel to your first decision, their concession, the results.
            // Asserts the record (duels and wins up by exactly 1, losses and "conceded" unchanged), the context the path gave the
            // count, the count riding its own results screen, and the DP ledger (all of the wallet's move in the ledger, nothing
            // under accomplish.* but what the count itself paid, which here is nothing).
            IEnumerator PathWin(string row, string what, Func<IEnumerator> begin, CareerMode wantMode, Func<string> wantOpponent, bool wantTag, string wantPartner, Func<string>? extra = null)
            {
                var np = _campaign.Profile!;
                int duels0 = np.Career.Total("duels"), wins0 = np.Career.Total("wins"), losses0 = np.Career.Total("losses"), conc0 = np.Career.Total("conceded");
                int dp0 = np.Dp, acc0 = AccTotal(np);
                int tagd0 = np.Career.Total("tagduels"), tagw0 = np.Career.Total("tagwins");
                var partner0 = np.Career.Partners.TryGetValue(wantPartner, out var pr0) ? pr0 : (0, 0);
                long net0 = Ledger.Net(np);
                string wantOpp = wantOpponent();
                _scenes.LastResults = null;
                yield return begin();
                // (A scene before the versus is read through, as the sibling checks do.)
                for (int wait = 0; wait < 60 && !(_scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!")); wait++)
                {
                    if (_storyScreen.IsOpen) _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                bool versus = _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!");
                bool live = false;
                if (versus)
                {
                    if (_scenes.Buttons.TryGetValue("Duel!", out var go)) go();
                    yield return Until(YourTurnWaits, 90);
                    live = YourTurnWaits();
                }
                string runnerNote = $"runner {(_runner == null ? "none" : _runner.IsFinished ? "finished" : _runner.IsWaiting ? $"waiting for {_runner.WaitingFor}" : "running")}, human prompt {_human?.Current != null}, story {_storyScreen.IsOpen}, scenes {_scenes.IsOpen}";
                if (live) TheyConcede();
                yield return Until(() => _announcedResult, 20);
                yield return Until(() => _scenes.LastResults != null && _scenes.IsOpen, 10);
                yield return Frames(3);
                var ctx = _campaign.DebugLastContext;
                var shown = _scenes.LastResults;
                bool ctxOk = ctx != null && ctx.Mode == wantMode && ctx.Opponent == wantOpp && ctx.Winner == 0 && ctx.End == DuelEnd.Conceded
                             && ctx.Tag == wantTag && ctx.Partner == wantPartner && ctx.DeckName.Length > 0
                             && _campaign.LastAfterDuel is { } lad && ctx.Reward != null && ReferenceEquals(ctx.Reward, lad.reward);
                int accDelta = AccTotal(np) - acc0;
                bool ledgerOk = accDelta == (shown?.Career?.Dp ?? -1) && accDelta == 0 && np.Dp - dp0 == Ledger.Net(np) - net0;
                bool countOk = np.Career.Total("duels") == duels0 + 1 && np.Career.Total("wins") == wins0 + 1 && np.Career.Total("losses") == losses0
                               && np.Career.Total("conceded") == conc0;
                // A concession is a quit: the Tag section and the partner table don't move (Accomplishments.AfterDuel's own rule).
                var partner1 = np.Career.Partners.TryGetValue(wantPartner, out var pr1) ? pr1 : (0, 0);
                bool tablesOk = np.Career.Total("tagduels") == tagd0 && np.Career.Total("tagwins") == tagw0 && partner1 == partner0;
                yield return Shot($"path-{row}");
                Report($"{row}. {what}, won by their concession (versus {versus}, live {live}{(live ? "" : $" [{runnerNote}]")}): context {ctx?.Mode} {ctx?.End} vs \"{ctx?.Opponent}\" (want {wantMode} vs \"{wantOpp}\"), tag {ctx?.Tag}, partner \"{ctx?.Partner}\", deck \"{ctx?.DeckName}\", winner {ctx?.Winner} ({ctxOk}); "
                       + $"duels {duels0} -> {np.Career.Total("duels")}, wins {wins0} -> {np.Career.Total("wins")}, losses {losses0} -> {np.Career.Total("losses")}, conceded {conc0} -> {np.Career.Total("conceded")}; "
                       + $"tag tables unmoved {tablesOk} (partner {partner0} -> {partner1}); count rode its screen {shown?.Career != null}; accomplish.* +{accDelta}, wallet {dp0:N0} -> {np.Dp:N0}, ledger net {Ledger.Net(np) - net0:+0;-0;0}{(extra != null ? "; " + extra() : "")}",
                    versus && live && ctxOk && countOk && tablesOk && ledgerOk && shown?.Career != null);
                _scenes.Close();
            }

            // ---- 14. A guest duel (the Guests screen's own versus, StartGuestDuel, FinishGuestDuel) -----------------------------------
            // Fails when: FinishGuestDuel counts no duel or twice, gives the count another mode or opponent (or a partner on a one-on-one),
            // or the count misses its own results screen.
            {
                GapSave();
                var gGuest = _campaign.Guests.All.First();
                yield return PathWin("14", $"a guest duel against {gGuest.Character.Name}", () => { GuestVersus(gGuest, false); return Frames(1); }, CareerMode.Guest, () => gGuest.Character.Id, false, "");
            }

            // ---- 15. A Ladder duel (rung 1 from the board; StartLadderDuel, FinishLadderDuel) --------------------------------------
            // Fails when: FinishLadderDuel counts the duel wrongly (not once, wrong mode or opponent) or a Ladder win pays under an accomplish.* kind it shouldn't.
            {
                var np = GapSave();
                var lib = _campaign.Library;
                var ladder = _campaign.Ladder;
                np.LibraryOpen = true;
                for (int c = 0; c < lib.Cups.Count; c++)
                    for (int m = 0; m < lib.Cups[c].Matches.Count; m++) np.LibraryWins[lib.Key(c, m)] = 1;
                for (int r = 0; r < lib.Rounds.Count; r++) np.LibraryWins[lib.FinalKey(r)] = 1;
                np.Wins["ilse"] = 1;
                var climb = _campaign.LadderRules;
                var quote = _campaign.QuoteOwn(Loaners.NameFor(ladder.Rungs.Count > 0 ? ladder.Rungs[^1].Deck : "chaos-ritual"), climb);
                var owned = quote == null ? null : _campaign.Own(quote, climb);
                if (owned != null) np.Deck = owned;
                _campaign.Save();
                var rung = ladder.Rungs[0];
                IEnumerator LadderDoor()
                {
                    _campaignScreen.DebugShowLadder();
                    yield return new WaitForSecondsRealtime(0.3f);
                    _campaignScreen.DebugLadderDuel(rung.Key);
                }
                yield return PathWin("15", $"a Ladder duel at rung 1 (ladder open {ladder.IsOpen(np, lib)}, deck \"{owned}\")", LadderDoor, CareerMode.Ladder, () => rung.Character.Id, false, "");
            }

            // ---- 16. A Library cup duel (a cup match's Duel button; FinishCupDuel in DuelController's end) -----------------------------
            // Fails when: the cup settle counts nothing, twice, or as another mode (Circuit, Locals), or names the wrong opponent.
            {
                var np = GapSave();
                var lib = _campaign.Library;
                np.LibraryOpen = true;
                for (int c = 0; c < _campaign.Circuits.All.Count; c++)
                    for (int m = 0; m < _campaign.Circuits.All[c].Matches.Count; m++) np.MatchWins[Profile.MatchKey(c, m)] = 1;
                _campaign.Save();
                string? cupSaid = null;
                IEnumerator CupDoor()
                {
                    _campaignScreen.DebugShowLibrary(0);
                    yield return new WaitForSecondsRealtime(0.3f);
                    cupSaid = _campaignScreen.DebugTryCupDuel(0, 0);
                }
                yield return PathWin("16", "a Library cup duel (cup 1, match 1)", CupDoor, CareerMode.Cup, () => lib.Cups[0].Matches[0].Character.Id, false, "",
                    () => $"the screen said \"{Plain(cupSaid ?? "")}\"");
            }

            // ---- 17. A Locals bracket duel played by the player (the bracket's versus, StartBracketDuel, FinishBracketDuel) ------------
            // Fails when: the bracket settle counts the duel under the wrong mode (Bracket for Locals), the wrong opponent slot, or not exactly once.
            {
                var np = GapSave();
                var lib = _campaign.Library;
                np.LibraryOpen = true;
                for (int m = 0; m < lib.Cups[0].Matches.Count; m++) np.LibraryWins[lib.Key(0, m)] = 1;
                np.Earn(Ledger.Debug, Brackets.LocalsEntry);
                var bracket = Brackets.EnterLocals(np, lib, 0, _campaign.Ratings, np.Deck);
                _campaign.Save();
                string BracketOpponent() => bracket != null && bracket.YourMatch() >= 0 ? bracket.Slots[bracket.Opponent(bracket.YourMatch())].Character : "(no bracket match)";
                IEnumerator BracketDoor()
                {
                    ShowBracketVersus();
                    yield return Frames(1);
                }
                yield return PathWin("17", $"a Locals bracket duel (bracket entered {bracket != null})", BracketDoor, CareerMode.Locals, BracketOpponent, false, "");
            }

            // ---- 18. An Every Era round (the final's round 1 versus, StartRoundDuel, the round settle) --------------------------------
            // Fails when: the round settle counts under Cup or Circuit instead of Final, or the opponent is not the round's.
            {
                var np = GapSave();
                var lib = _campaign.Library;
                np.LibraryOpen = true;
                for (int c = 0; c < lib.Cups.Count; c++)
                    for (int m = 0; m < lib.Cups[c].Matches.Count; m++)
                        if (!lib.Cups[c].Matches[m].Champion) np.LibraryWins[lib.Key(c, m)] = 1;
                var rules = _campaign.RoundRules(0);
                var quote = _campaign.QuoteOwn("loaner:" + lib.Rounds[0].Match.Deck, rules);
                var owned = quote == null ? null : _campaign.Own(quote, rules);
                if (owned != null) np.Deck = owned;
                _campaign.Save();
                IEnumerator RoundDoor()
                {
                    _campaignScreen.DebugShowLibrary(lib.Cups.Count);
                    yield return new WaitForSecondsRealtime(0.3f);
                    _campaignScreen.DebugRoundDuel(0);
                }
                yield return PathWin("18", $"an Every Era round (round 1, can play {lib.CanPlayRound(np, 0)}, deck \"{owned}\")", RoundDoor, CareerMode.Final, () => lib.Rounds[0].Match.Character.Id, false, "");
            }

            // ---- 19. An alley duel (Dumpster Row's next seat; the stake held, StartAlleyDuel, FinishAlleyDuel) --------------------------
            // Fails when: FinishAlleyDuel counts the duel wrongly (mode Bracket or Circuit, or not once), or the alley's stake money leaves the ledger.
            {
                var np = GapSave();
                if (!_campaign.AlleyReady) Report("19. an alley duel: the alley's data is not installed here", false);
                else
                {
                    for (int c = 0; c < _campaign.Circuits.All.Count; c++)
                        for (int m = 0; m < _campaign.Circuits.All[c].Matches.Count; m++) np.MatchWins[Profile.MatchKey(c, m)] = 1;
                    np.LibraryOpen = true;
                    np.AlleyOpen = true;
                    var data = _campaign.AlleyData;
                    int dumpster = data.IndexOf("dumpster-row");
                    // A deck of yours legal in the alley (the starter runs three Reinforcement of the Army), every card owned: as -alleycheck's.
                    var legal = Loaners.Adjust(_library.Load(np.Deck), _campaign.AlleyRules.List!, _cardPack!).Deck;
                    legal.Side.Clear();
                    legal.Name = "Career Check Alley Legal";
                    legal.Campaign = true;
                    legal.Notes.Remove("loaner");
                    foreach (var grp in legal.Main.Concat(legal.Extra).GroupBy(c => Banlist.BaseCode(c, _cardPack!)))
                        for (int k = np.Collection.Count(grp.Key); k < grp.Count(); k++)
                            np.Collection.Insert(new CardCopy { Code = grp.Key, Rarity = Rarity.Common, Grade = 8, Id = np.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                    _library.Save(legal);
                    np.Deck = legal.Name;
                    _campaign.Save();
                    string SeatOpponent() => _campaign.AlleySeat(dumpster, BackAlley.NextSeat(np, data, dumpster))?.Character ?? "(no seat)";
                    IEnumerator AlleyDoor()
                    {
                        ShowAlleyVersus(dumpster, null);
                        yield return Frames(1);
                    }
                    yield return PathWin("19", $"an alley duel at Dumpster Row (deck legal there: {_campaign.AlleyProblems(_library.Load(legal.Name), dumpster).Count == 0})", AlleyDoor, CareerMode.Alley, SeatOpponent, false, "");
                }
            }

            // ---- 20. A count whose results screen never showed hands its unlock cards over, once (FlushCareerCards) ----------------------
            // Fails when: the cards are lost (a duel starting or the campaign screen opening doesn't hand them on), handed twice, or a
            // count a results screen already showed is handed again.
            {
                var np = GapSave();
                np.Career.Bests["streak"] = new CareerBest { Key = "streak", Value = 3, Date = "2026-01-01" };
                np.Career.Bests["longest"] = new CareerBest { Key = "longest", Value = 99, Date = "2026-01-01" };
                np.Career.Earned["spotless-run"] = new AccRecord { Id = "spotless-run", Tier = 1, First = "2026-01-01" };
                _campaign.PendingUnlocks.Clear();
                _campaign.Save();
                int AccCards() => _campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Accomplishment);
                (DuelReward reward, int shop) CountDuel(int c, int m, DuelStats stats)
                {
                    var q = _campaign.Profile!;
                    int shopBefore = circuits.ShopYear(q);
                    var reward = circuits.Record(q, c, m, 0);
                    var ctx = new CareerDuelContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = 0, Opponent = circuits.All[c].Matches[m].Character.Id, Reward = reward, DeckName = q.Deck };
                    _campaign.AfterDuel(reward, circuits.All[c].Band, stats.Tally, false, false, ctx, stats);
                    _campaign.Save();
                    return (reward, shopBefore);
                }
                // (a) A duel starts (WatchCareer's ForgetCareer) with the count still unshown: its one merged card is handed on, once.
                CountDuel(0, 0, Stats(3200, 0));
                var counted = _campaign.LastCareer;
                int firsts = counted?.Earned.Count(e => e.First) ?? -1;
                int held = AccCards();
                _campaign.ForgetCareer();
                int handed = AccCards();
                var handedCard = _campaign.PendingUnlocks.FirstOrDefault(c => c.Kind == UnlockKind.Accomplishment);
                _campaign.FlushCareerCards();
                _campaign.ForgetCareer();
                int handedAgain = AccCards();
                // (b) The campaign screen opens with a count unshown (Opened's flush): the card shows, then never again.
                _campaign.PendingUnlocks.Clear();
                CountDuel(0, 1, Stats(0, 0, traps: 4)); // Trapper, a first-time
                bool trapper = _campaign.LastCareer?.Earned.Any(e => e.First && e.Def.Id == "trapper") == true;
                int heldB = AccCards();
                bool skip20 = CampaignScenes.DebugSkipUnlockCards;
                CampaignScenes.DebugSkipUnlockCards = false;
                int shownOpen1 = 0, shownOpen2 = 0;
                _campaignScreen.Open();
                yield return Until(() => _scenes.UnlockShowing, 3);
                if (_scenes.UnlockShowing) shownOpen1 = _scenes.DebugUnlockKinds.Count(k => k == UnlockKind.Accomplishment);
                for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                yield return Until(() => _campaignScreen.IsOpen, 3);
                _campaignScreen.Close();
                _campaignScreen.Open();
                yield return Frames(6);
                if (_scenes.UnlockShowing) shownOpen2 = _scenes.DebugUnlockKinds.Count(k => k == UnlockKind.Accomplishment);
                for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                int leftB = AccCards();
                _campaignScreen.Close();
                CampaignScenes.DebugSkipUnlockCards = skip20;
                // (c) A count its own results screen showed is not handed on again.
                _campaign.PendingUnlocks.Clear();
                var (rewardC, shopC) = CountDuel(0, 2, Stats(3200, 0));
                var statsC = _campaign.LastAfterDuel?.tally;
                _campaignScreen.Close();
                _campaignMatch = (0, 2);
                _pickDeck[0] = np.Deck;
                BeginCampaignResults(0, 2, rewardC, shopC, 0, false, statsC);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 6);
                yield return Frames(3);
                bool tookIt = _scenes.LastResults?.Career != null;
                _campaign.FlushCareerCards();
                _campaign.ForgetCareer();
                int afterShown = AccCards();
                _scenes.Close();
                Report($"20. a count never shown: {firsts} first-time(s) held back while the duel waits ({held} card), handed on as the next duel starts ({handed}: \"{handedCard?.Title}\"), "
                       + $"flushed again ({handedAgain}); a count met by the campaign screen opening (Trapper {trapper}, {heldB} held) shows {shownOpen1} then {shownOpen2} card(s), {leftB} left waiting; "
                       + $"a count its own results screen took (taken {tookIt}) hands over {afterShown}",
                    firsts == 2 && held == 0 && handed == 1 && handedAgain == 1 && handedCard != null && handedCard.Title == "2 accomplishments" && handedCard.Lines.Any(l => l.Contains("Heavy Hitter"))
                    && trapper && heldB == 0 && shownOpen1 + shownOpen2 == 1 && leftB == 0 && tookIt && afterShown == 0);
            }

            // ---- 21. A result is attached only to its own results screen (AttachCareer's match) -----------------------------------------
            // Fails when: another results screen (other EXP, other wallet, or one shown after the duel's own) takes the count, its row or its cards.
            {
                var np = GapSave();
                np.Career.Bests["streak"] = new CareerBest { Key = "streak", Value = 3, Date = "2026-01-01" };
                np.Career.Bests["longest"] = new CareerBest { Key = "longest", Value = 99, Date = "2026-01-01" };
                np.Career.Earned["spotless-run"] = new AccRecord { Id = "spotless-run", Tier = 1, First = "2026-01-01" };
                _campaign.PendingUnlocks.Clear();
                _campaign.Save();
                int shopBefore = circuits.ShopYear(np);
                var reward = circuits.Record(np, 0, 0, 0);
                var statsD = Stats(3200, 0);
                var ctx = new CareerDuelContext { Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = 0, Opponent = circuits.All[0].Matches[0].Character.Id, Reward = reward, DeckName = np.Deck };
                _campaign.AfterDuel(reward, circuits.All[0].Band, statsD.Tally, false, false, ctx, statsD);
                _campaign.Save();
                var counted = _campaign.LastCareer;
                CampaignScenes.Results Other(int exp, int dp) => new CampaignScenes.Results
                {
                    Won = true, Headline = "Victory!", Speaker = "Check", TotalDp = dp, Cards = new List<UnlockCard>(), Exp = (exp, 1, 0, 1),
                };
                bool Took(CampaignScenes.Results r) => r.Career != null || r.Earnings.Any(e => e.what == CampaignState.CareerRowLabel) || (r.Cards?.Any(c => c.Kind == UnlockKind.Accomplishment) ?? false);
                // Unrelated screens while the count waits: another duel's EXP, then the same EXP at another wallet.
                var other1 = Other(reward.Exp + 7, np.Dp);
                _scenes.ShowResults(other1, () => { }, () => { }, () => { });
                yield return Frames(2);
                _scenes.Close();
                var other2 = Other(reward.Exp, np.Dp + 1);
                _scenes.ShowResults(other2, () => { }, () => { }, () => { });
                yield return Frames(2);
                _scenes.Close();
                bool heldStill = ReferenceEquals(_campaign.LastCareer, counted) && counted != null && counted.Dp == 200;
                // Its own screen takes it.
                _campaignScreen.Close();
                _campaignMatch = (0, 0);
                _pickDeck[0] = np.Deck;
                BeginCampaignResults(0, 0, reward, shopBefore, 0, false, statsD.Tally);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 6);
                yield return Frames(3);
                var own = _scenes.LastResults;
                bool ownTook = own != null && ReferenceEquals(own.Career, counted) && own.Earnings.Any(e => e.what == CampaignState.CareerRowLabel && e.dp == 200);
                _scenes.Close();
                // A second, unrelated screen after it, matching in EXP and wallet: nothing of the first duel's.
                var other3 = Other(reward.Exp, np.Dp);
                _scenes.ShowResults(other3, () => { }, () => { }, () => { });
                yield return Frames(2);
                _scenes.Close();
                Report($"21. a count waiting is kept from unrelated screens (other EXP took it {Took(other1)}, other wallet {Took(other2)}; kept {heldStill}), its own screen takes it (rows [{string.Join(", ", own?.Earnings.Select(e => $"{e.what} {e.dp}") ?? new string[0])}]; {ownTook}), "
                       + $"and a later matching screen shows none of it ({Took(other3)})",
                    !Took(other1) && !Took(other2) && heldStill && ownTook && !Took(other3));
            }

            // ---- 22. A guest TAG duel (the guest's tag versus with your partner; StartGuestDuel tag, FinishGuestDuel) ----------------
            // Fails when: the tag guest settle drops Tag or the partner id from the count's context, counts the duel as a one-on-one or
            // twice, or a concession moves the Tag section or the partner table (those move only for a duel played out).
            {
                var np = GapSave();
                foreach (var cc in _campaign.Circuits.All)
                    foreach (var mm in cc.Matches) np.Wins[mm.Character.Id] = 1;
                for (int c = 0; c < _campaign.Circuits.All.Count; c++)
                    for (int m = 0; m < _campaign.Circuits.All[c].Matches.Count; m++) np.MatchWins[Profile.MatchKey(c, m)] = 1;
                var lib = _campaign.Library;
                np.LibraryOpen = true;
                for (int c = 0; c < lib.Cups.Count; c++)
                    for (int m = 0; m < lib.Cups[c].Matches.Count; m++) np.LibraryWins[lib.Key(c, m)] = 1;
                for (int r = 0; r < lib.Rounds.Count; r++) np.LibraryWins[lib.FinalKey(r)] = 1;
                var gTag = _campaign.Guests.All.First(x => x.HasTag && GuestList.IsUnlocked(x, _campaign.Circuits, np));
                np.MatchWins[GuestList.Key(gTag, true)] = 1;
                _campaign.Save();
                var partners = _campaign.TagPartnerChoices().Where(x => x.Id != gTag.Character.Id && x.Id != gTag.Partner.Id).ToList();
                var tagPartner = partners.FirstOrDefault(x => x.Id == np.TagPartner) ?? partners.FirstOrDefault();
                yield return PathWin("22", $"a guest tag duel against {gTag.Character.Name} & {gTag.Partner.Name} (tag open {GuestList.IsTagUnlocked(gTag, _campaign.Circuits, np)}, {partners.Count} partner choices)",
                    () => { GuestVersus(gTag, true); return Frames(1); }, CareerMode.Guest, () => gTag.Character.Id, true, tagPartner?.Id ?? "(no partner)");
            }

            // ---- 23. A Tag Cup duel played by the player (the tag cup's Duel button; the tag settle in the duel's end) ----------------
            // Fails when: the Tag Cup settle counts as another mode, drops Tag or the partner, names the wrong opponent, or counts not once.
            {
                var np = GapSave();
                foreach (var cc in _campaign.Circuits.All)
                    foreach (var mm in cc.Matches) np.Wins[mm.Character.Id] = 1;
                for (int c = 0; c < _campaign.Circuits.All.Count; c++)
                    for (int m = 0; m < _campaign.Circuits.All[c].Matches.Count; m++) np.MatchWins[Profile.MatchKey(c, m)] = 1;
                _campaign.Save();
                var (tagLead, tagSecond) = _campaign.Circuits.TagCups[0].Matches[0];
                var tagPick = _campaign.TagPartnerChoices().First(x => x.Id != tagLead.Character.Id && x.Id != tagSecond.Character.Id);
                string tagSaid = "", tagShown = "";
                IEnumerator TagDoor()
                {
                    CampaignState.WeekdayOverride = 4; // Card Shop Tag Night's unwon matches start on Fridays only (the week at Gus's)
                    _campaignScreen.DebugShowTagCup(0);
                    yield return new WaitForSecondsRealtime(0.3f);
                    tagShown = _campaignScreen.DebugPickPartner(tagPick.Id).partner;
                    tagSaid = _campaignScreen.DebugTryTagDuel(0, 0) ?? "";
                }
                yield return PathWin("23", $"a Tag Cup duel (cup 1, match 1, tag cup open {_campaign.Circuits.IsTagCupOpen(0, np)})", TagDoor, CareerMode.Tag, () => tagLead.Character.Id, true, tagPick.Id,
                    () => $"partner shown \"{tagShown}\", the screen said \"{Plain(tagSaid)}\"");
                CampaignState.WeekdayOverride = null;
            }

            // ---- 24. An alley-bracket duel played by the player (the Brawl's versus; StartBracketDuel, FinishBracketDuel) ----------------
            // Fails when: the alley bracket settle counts as Locals (or another mode), names the wrong slot's character, or counts not once.
            {
                var np = GapSave();
                if (!_campaign.AlleyReady) Report("24. an alley-bracket duel: the alley's data is not installed here", false);
                else
                {
                    np.LibraryOpen = true;
                    np.AlleyOpen = true;
                    var data = _campaign.AlleyData;
                    var actx = _campaign.AlleyContext!;
                    foreach (var tid in new[] { "dumpster-row", "basement", "black-market" })
                    {
                        if (!np.AlleyTables.TryGetValue(tid, out var st)) np.AlleyTables[tid] = st = new AlleyTableState();
                        st.Cleared = true;
                    }
                    var legal = Loaners.Adjust(_library.Load(np.Deck), _campaign.AlleyRules.List!, _cardPack!).Deck;
                    legal.Side.Clear();
                    legal.Name = "Career Check Brawl Legal";
                    legal.Campaign = true;
                    legal.Notes.Remove("loaner");
                    foreach (var grp in legal.Main.Concat(legal.Extra).GroupBy(c => Banlist.BaseCode(c, _cardPack!)))
                        for (int k = np.Collection.Count(grp.Key); k < grp.Count(); k++)
                            np.Collection.Insert(new CardCopy { Code = grp.Key, Rarity = Rarity.Common, Grade = 8, Id = np.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                    _library.Save(legal);
                    np.Deck = legal.Name;
                    var brawl = Brackets.EnterAlley(np, data, Brackets.BrawlKind, actx, np.Deck);
                    _campaign.Save();
                    string BrawlOpponent() => brawl != null && brawl.YourMatch() >= 0 ? brawl.Slots[brawl.Opponent(brawl.YourMatch())].Character : "(no bracket match)";
                    IEnumerator BrawlDoor()
                    {
                        ShowBracketVersus();
                        yield return Frames(1);
                    }
                    yield return PathWin("24", $"an alley-bracket duel in the Alley Brawl (entered {brawl != null})", BrawlDoor, CareerMode.Bracket, BrawlOpponent, false, "");
                }
            }
        }
    }
}

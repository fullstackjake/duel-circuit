using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-championscheck &lt;folder&gt; [-championssave &lt;save file&gt;[,&lt;save file&gt;...]]` (absolute; with -mods &lt;empty folder&gt;;
    /// docs/dev/CHAMPIONS-CIRCUIT-SPEC-2026-11-30.md section 6.5, rows 1-9): the Champion's Circuit as a player meets it. Its own
    /// scratch saves: a first lap (the panel, a row and the versus as before), a champion lap (the chip, the caption, the champion
    /// decks, the champion's bonus, the scene), a real duel won through its result (188 DP, no prize) with the CPU at skill 1.0,
    /// era-limited play under the Gauntlet's list, the New game help, a Tag Cup with a champion partner, and the No Limits gate.
    /// Row 1b (JAK-186): an ordinary first-circuit duel seats Rookie Ryo at full strength (a copy at 1.00), on a check-made copy
    /// of his profile at skill 0.3 (so it holds when every profile says 1.0); `-championsmutant rawseat` seats the raw profile, so
    /// row 1b alone must fail.
    /// Each -championssave file (a copy of a real save) is loaded through the app's load path from a copy: it gains the keys, the
    /// Recipe Book stays open, and the file itself is read only (its SHA-256 before and after). Result lines: "champions check: ok/FAIL".
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The -mods folder given on the command line, full path ("" when none).</summary>
        private static string ChampionsModsFolder()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-mods");
            return at >= 0 && at + 1 < args.Length ? Path.GetFullPath(args[at + 1]) : "";
        }

        /// <summary>
        /// Whether <paramref name="mods"/> is one of the game's own mods folders (the -roadsaveclear rule): anything under
        /// ~/Library/Application Support, persistentDataPath's, or a repository's mods folder (beside CLAUDE.md).
        /// </summary>
        private static bool IsGameModsFolder(string mods)
        {
            string home = Environment.GetEnvironmentVariable("HOME") ?? "";
            string support = Path.GetFullPath(Path.Combine(home, "Library", "Application Support")) + Path.DirectorySeparatorChar;
            string Norm(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var own = new[]
            {
                Path.Combine(home, "Library", "Application Support", "YgoCampaign", "YgoCampaign", "mods"),
                Path.Combine(Application.persistentDataPath, "mods"),
                Path.Combine(Application.dataPath, "..", "..", "mods"),
                Path.Combine(Application.dataPath, "..", "..", "..", "mods"),
                Path.Combine(Application.dataPath, "..", "..", "..", "..", "mods"),
                Path.Combine(Application.dataPath, "..", "..", "..", "..", "..", "mods"),
            }.Select(Norm).ToList();
            return home.Length > 0 && (Norm(mods) + Path.DirectorySeparatorChar).StartsWith(support, StringComparison.OrdinalIgnoreCase)
                   || own.Any(o => string.Equals(Norm(mods), o, StringComparison.OrdinalIgnoreCase))
                   || Path.GetFileName(Norm(mods)) == "mods" && File.Exists(Path.Combine(Path.GetDirectoryName(Norm(mods)) ?? "", "CLAUDE.md"));
        }

        private System.Collections.IEnumerator ChampionsCheck(string folder, string? saves)
        {
            Directory.CreateDirectory(folder);
            int shots = 0, bad = 0;
            System.Collections.IEnumerator Shot(string name)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"champions-{shots++:00}-{name}.png"));
                yield return null;
                yield return null;
            }
            void Report(string what, bool ok)
            {
                if (!ok) bad++;
                Debug.Log($"champions check: {(ok ? "ok  " : "FAIL")} {what}");
            }
            System.Collections.IEnumerator Until(Func<bool> done, float seconds)
            {
                for (float until = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < until;) yield return null;
            }
            System.Collections.IEnumerator ReadStory(string when)
            {
                var deadline = Time.realtimeSinceStartup + 120;
                string last = "";
                while (_storyScreen.IsOpen && Time.realtimeSinceStartup < deadline)
                {
                    if (_storyScreen.DebugText != last)
                    {
                        last = _storyScreen.DebugText;
                        Debug.Log($"champions check: story ({when}) {last}");
                        yield return new WaitForSecondsRealtime(0.8f);
                        yield return Shot($"{when}-line");
                    }
                    _storyScreen.DebugAdvance();
                    yield return new WaitForSecondsRealtime(0.3f);
                }
            }
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            bool YourTurnWaits() => _runner != null && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
            // Duel! on the versus shown; the real duel to your first decision (skill-1.0 Beginner characters plan ahead: slow).
            System.Collections.IEnumerator DuelFromVersus()
            {
                if (_scenes.Buttons.TryGetValue("Duel!", out var go)) go();
                yield return Until(YourTurnWaits, 120);
                yield return new WaitForSecondsRealtime(0.6f);
            }
            // The other side gives the duel up: the result goes through the duel's own end (results, record, pay).
            System.Collections.IEnumerator WinByConcede()
            {
                if (_runner != null && !_runner.IsFinished)
                {
                    _runner.Concede(1, DuelRunner.ReasonConceded);
                    _paused = false;
                    _answerReady = true;
                }
                yield return Until(() => _announcedResult, 30);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 12);
                yield return new WaitForSecondsRealtime(0.6f);
            }
            // Continue on a results screen, through any scene it raises, back to the campaign screen.
            System.Collections.IEnumerator ContinueResults()
            {
                if (_scenes.Buttons.TryGetValue("Continue", out var next)) next();
                yield return Until(() => _storyScreen.IsOpen || _campaignScreen.IsOpen, 4);
                yield return ReadStory("after-results");
                yield return Until(() => _campaignScreen.IsOpen, 4);
            }
            yield return new WaitForSecondsRealtime(0.5f);
            // Never a real save: -mods must be given, be a fresh scratch folder (no save in it yet) and none of the game's own
            // mods folders (the -roadsaveclear rule); a -championssave file is only read, so it may not be in -mods or be its save.
            var mods = ChampionsModsFolder();
            var saveFiles = (saves ?? "").Split(',').Select(f => f.Trim()).Where(f => f.Length > 0).ToList();
            string NormPath(string path) => Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var inMods = mods.Length == 0 ? new List<string>() : saveFiles.Where(f => (NormPath(f) + Path.DirectorySeparatorChar).StartsWith(NormPath(mods) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || string.Equals(NormPath(f), NormPath(_campaign.SavePath), StringComparison.OrdinalIgnoreCase)).ToList();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\"): give a fresh scratch folder"
                : inMods.Count > 0 ? $"-championssave {string.Join(", ", inMods)} is inside -mods or is its save: give a copy elsewhere"
                : null;
            if (refused != null)
            {
                Report($"refused: {refused}; the check wrote nothing (only the launch's own load of -mods ran)", false);
                Debug.Log("champions check: done (refused)");
                Application.Quit(1);
                yield break;
            }
            // `-championsmutant rawseat`: the duel's seats get the raw profile (DuelController.Character), so row 1b must fail.
            var mutantArgs = Environment.GetCommandLineArgs();
            int mutantAt = Array.IndexOf(mutantArgs, "-championsmutant");
            string mutant = mutantAt >= 0 && mutantAt + 1 < mutantArgs.Length ? mutantArgs[mutantAt + 1] : "";
            DebugRawSeat = mutant == "rawseat";
            if (mutant.Length > 0) Debug.Log($"champions check: MUTANT {mutant}");
            CampaignScreen.HoldRoadInvite = true; // the Road's invite stays out of the screens under test
            speedIndex = Speeds.Length - 1; // 60 events/s: no animations to photograph, the duels only run to your first decision
            var circuits = _campaign.Circuits;
            const string championScene = "champions-circuit";

            // ---- A first lap (cycle 0): every scene but the Champion's Circuit's seen, nothing cleared ---------------------
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            DebugSetDp(profile, 400_000);
            profile.Exp = 50_000_000; // no level-ups in the way of the numbers or the scenes
            foreach (var sc in _story.Scenes.Where(sc => sc.Id != championScene)) Story.MarkSeen(profile, sc);
            _campaign.Save();

            // 1. The first lap looks as before: Opponent is the match itself, and the row and versus read today's words (a fixture
            // of today's strings and today's formula on the match's own fields).
            {
                var raw = circuits.All[0].Matches[0];
                _campaignScreen.DebugShowCircuit(0);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("lap1-panel");
                var row = _campaignScreen.DebugRows.FirstOrDefault();
                string wantTitle = $"Match 1: {raw.Character.DisplayName}";
                string wantDeck = $"Deck: {_campaign.DeckTitle(raw.Deck)} · {raw.Character.StyleSummary}";
                string wantPay = $"First win: +{circuits.WinDp(0) + Circuits.FirstWinBonus} DP";
                string wantQuote = raw.Character.IntroFor(false);
                const string wantPrize = "Clear all 3 matches: +600 DP prize and Rookie Cup opens.";
                string chip = _campaignScreen.DebugWalletLine(1);
                _campaignScreen.DebugTryDuel(0, 0);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("lap1-versus");
                var sub1 = LastVersusSubtitle;
                var them1 = _scenes.LastVersus?.them;
                _scenes.Close();
                _campaignScreen.DebugTryDuel(0, 2);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                var subFinal = LastVersusSubtitle;
                var quoteFinal = _scenes.LastVersus?.them.Quote;
                _scenes.Close();
                Report($"1. cycle 0: the row reads \"{row?.Title} | {row?.DeckLine} | {row?.Pay}\", the prize line \"{_campaignScreen.DebugPrizeLine}\", the chip \"{chip}\", "
                       + $"the versus \"{sub1}\" ({them1?.Deck}) and \"{subFinal}\"; Opponent is the match itself",
                    ReferenceEquals(circuits.Opponent(profile, 0, 0), raw) && row != null && row.Title == wantTitle && row.DeckLine == wantDeck && row.Pay == wantPay
                    && row.Quote == wantQuote && _campaignScreen.DebugCaption == "" && _campaignScreen.DebugPrizeLine == wantPrize
                    && chip.StartsWith($"Level {profile.Level}   ") && !chip.Contains("NG+") && !chip.Contains("Champion")
                    && sub1 == "Match 1 of 3" && subFinal == "Circuit final · Match 3 of 3" && them1?.Deck == DeckTitle(raw.Deck)
                    && quoteFinal == circuits.All[0].FinalLine && circuits.ChampionLine(profile, 0, 0) == "");
            }

            // 1b (JAK-186). An ordinary first-circuit duel: the live seat plays at full strength (a copy at 1.00 that plans ahead and
            // knows its deck) whatever the profile says. So that the row means something when every profile says 1.0, Ryo's slot in
            // the app's roster list holds, for this duel only, a check-made copy of him at skill 0.3 (the slot is put back after;
            // the profile object is never touched): the seat must be a copy at 1.00, and -championsmutant rawseat (the raw profile
            // seated) fails it. Won through its end (Ryo concedes), which changes nothing the later rows read: they mark the whole
            // lap won before New Game+.
            {
                var raw = circuits.All[0].Matches[0];
                int slot = _roster.FindIndex(p => p.Id == raw.Character.Id);
                var rosterRyo = _roster[slot];
                double rosterSkill0 = rosterRyo.Skill;
                var low = rosterRyo.Copy();
                low.Skill = 0.3;
                _roster[slot] = low;
                try
                {
                    _campaignScreen.Open();
                    yield return new WaitForSecondsRealtime(0.3f);
                    _campaignScreen.DebugTryDuel(0, 0);
                    yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                    yield return DuelFromVersus();
                    yield return Shot("lap1-duel");
                    var live = _seatedStyles[1];
                    var given = _players.ElementAtOrDefault(1);
                    bool dueling = YourTurnWaits() && _campaignMatch is { circuit: 0, match: 0 };
                    Report($"1b. an ordinary first-circuit duel: the match hands the seat {given?.Name} at {given?.Skill:0.00} (a check-made copy: {ReferenceEquals(given, low)}); "
                           + $"the live seat is {live?.Name} ({live?.Id}) at skill {live?.Skill:0.00}, planning ahead {live?.PlansAhead}, knowing its deck {live?.KnowsDeck}, "
                           + $"a copy {live != null && !ReferenceEquals(live, given)}; the roster's {rosterRyo.Name} still at {rosterRyo.Skill:0.00}",
                        dueling && ReferenceEquals(given, low) && live != null && live.Id == "rookie-ryo" && live.Skill == Personality.FullSkill
                        && live.PlansAhead && live.KnowsDeck && !ReferenceEquals(live, low) && low.Skill == 0.3 && rosterRyo.Skill == rosterSkill0);
                    yield return WinByConcede();
                    yield return ContinueResults();
                }
                finally { _roster[slot] = rosterRyo; }
            }

            // 6 (a cycle-0 save that never cleared the Gauntlet). The New game confirm: today's help and how to make it the Champion's Circuit.
            const string gateHelp = "<b>New Game+.</b> The circuits start over from the first one (and the shop's era with them), but you keep everything "
                                    + "you've earned: every card, your decks, DP, level and Card Tokens. Each cycle is counted (NG+1, NG+2...). "
                                    + "Clear the Tier 0 Gauntlet first to make it the Champion's Circuit.";
            const string championHelp = "<b>The Champion's Circuit.</b> The circuits start over, and every duelist brings one of the strongest decks in "
                                        + "the game. You keep every card, deck, DP, level and token. Prizes you've won don't pay again; "
                                        + "first wins pay a champion's bonus.";
            _campaignScreen.Open();
            _campaignScreen.OpenNewGame();
            yield return new WaitForSecondsRealtime(0.3f);
            var helpLap1 = _campaignScreen.DebugHighlightNewGame("New Game+") ?? "(no New Game+ choice)";
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("newgame-help-lap1");
            _campaignScreen.DebugCancelNewGame();

            // ---- A champion lap: a whole first lap won (every match and Tag Cup, so its recipes unlock), every prize paid and the
            // Gauntlet cleared once, then New Game+ (CampaignState.NewGamePlus keeps the recipes) -----------------------------
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++) profile.MatchWins[Profile.MatchKey(c, m)] = 1;
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++) profile.MatchWins[Circuits.TagKey(t, m)] = 1;
            int lapOneRecipes = RecipeBook.Unlocked(circuits, profile).Count;
            foreach (var c in circuits.All) profile.Unlocks.Add(Circuits.PrizeKey(c));
            foreach (var t in circuits.TagCups) profile.Unlocks.Add(Circuits.TagPrizeKey(t));
            profile.Unlocks.Add(Circuits.ChampionKey);
            _campaign.Save();
            _campaign.NewGamePlus();
            profile = _campaign.Profile!;
            _campaign.Save();
            _campaignScreen.OpenNewGame();
            yield return new WaitForSecondsRealtime(0.3f);
            var helpChampion = _campaignScreen.DebugHighlightNewGame("New Game+") ?? "(no New Game+ choice)";
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("newgame-help-champion");
            _campaignScreen.DebugCancelNewGame();
            int keptRecipes = RecipeBook.Unlocked(circuits, profile).Count;
            Report($"New Game+ on the champion save keeps the Recipe Book: {lapOneRecipes} recipes before, {keptRecipes} after (cycle {profile.Cycle}, no match won)",
                lapOneRecipes > 0 && keptRecipes == lapOneRecipes && profile.Cycle == 1 && profile.MatchWins.Count == 0);
            Report($"6. the New game confirm's New Game+ help: before the Gauntlet \"{Plain(helpLap1)}\"; with the champion mark \"{Plain(helpChampion)}\"",
                helpLap1 == gateHelp && helpChampion == championHelp);

            // 2. The champion lap's screen: the scene once, the chip, the caption, row 1's champion deck, stars, the champion's
            // bonus, the prize line; the versus subtitle and quote; the Scout report on the champion deck.
            _campaignScreen.Close();
            _campaignScreen.Open();
            yield return Until(() => _storyScreen.IsOpen, 4);
            bool scenePlayed = _storyScreen.IsOpen;
            yield return ReadStory("champions-scene");
            yield return Until(() => _campaignScreen.IsOpen, 4);
            _campaignScreen.Close();
            _campaignScreen.Open();
            yield return new WaitForSecondsRealtime(1.0f);
            bool sceneOnce = scenePlayed && profile.Seen.Contains(championScene) && !_storyScreen.IsOpen && _campaignScreen.IsOpen;
            {
                var raw = circuits.All[0].Matches[0];
                var ng = raw.NgPlusDeck;
                _campaignScreen.DebugShowCircuit(0);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("champion-panel");
                var row = _campaignScreen.DebugRows.FirstOrDefault();
                var finalRow = _campaignScreen.DebugRows.LastOrDefault();
                var chip = _campaignScreen.DebugWalletLine(1);
                var op = circuits.Opponent(profile, 0, 0);
                Report($"2. the champion-circuit scene plays on the first Open in a champion lap, and only once{(_story.Scenes.Any(s => s.Id == championScene) ? "" : " (no such scene in story.txt)")}",
                    sceneOnce && Circuits.IsChampionLap(profile) && profile.Cycle == 1);
                Report($"2. the panel: chip \"{chip}\", caption \"{_campaignScreen.DebugCaption}\", row 1 \"{row?.DeckLine}\" ({row?.Stars} stars), pay \"{row?.Pay}\", "
                       + $"quote \"{row?.Quote}\", prize \"{_campaignScreen.DebugPrizeLine}\"",
                    chip.StartsWith($"Level {profile.Level} · Champion's Circuit 1   ")
                    && _campaignScreen.DebugCaption == "Champion's Circuit: every duelist brings a stronger deck."
                    && ng.Length > 0 && ng != raw.Deck && row != null && row.Deck == ng && row.DeckLine.StartsWith($"Deck: {_campaign.DeckTitle(ng)} · ")
                    && row.DeckLine.EndsWith(op.Character.StyleSummary) && op.Character.Skill == Circuits.ChampionSkill
                    && row.Stars == DeckStrength.StarsFor(_campaign.Ratings, ng) && row.Stars != DeckStrength.StarsFor(_campaign.Ratings, raw.Deck)
                    && row.Pay == "First win: +188 DP (champion's bonus)" && circuits.ChampionWinDp(0) == 188
                    && circuits.NgLines.TryGetValue(circuits.All[0].Band, out var pool) && pool.Contains(row.Quote)
                    && finalRow?.Quote == circuits.All[0].NgFinalLine && circuits.All[0].NgFinalLine.Length > 0
                    && _campaignScreen.DebugPrizeLine == "Clear all 3 matches and Rookie Cup opens. Prize: 600 DP (paid on your first lap)");
                _campaignScreen.DebugTryDuel(0, 0);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("champion-versus");
                var them = _scenes.LastVersus?.them;
                var sub = LastVersusSubtitle;
                _scenes.Close();
                _campaignScreen.DebugTryDuel(0, 2);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("champion-versus-final");
                var subFinal = LastVersusSubtitle;
                var quoteFinal = _scenes.LastVersus?.them.Quote;
                _scenes.Close();
                _campaignScreen.DebugShowCircuit(0);
                yield return new WaitForSecondsRealtime(0.3f);
                LastScouts = new List<CampaignScenes.Scout>();
                _campaignScreen.DebugScout(0);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("champion-scout");
                var scout = LastScouts.FirstOrDefault();
                _scenes.Close();
                Report($"2. the versus: \"{sub}\", {them?.Name} on {them?.Deck} ({Plain(them?.Detail ?? "").Split('\n')[0]}), quote \"{them?.Quote}\"; the final \"{subFinal}\" "
                       + $"says \"{quoteFinal}\"; the Scout report names {scout?.Who}'s {scout?.Deck}",
                    sub == "Champion's Circuit · Match 1 of 3" && them?.Deck == DeckTitle(ng) && them?.Quote == circuits.ChampionLine(profile, 0, 0)
                    && them?.Detail.StartsWith(op.Character.StyleSummary + "\n") == true
                    && subFinal == "Champion's Circuit · Circuit final · Match 3 of 3" && quoteFinal == circuits.All[0].NgFinalLine
                    && scout != null && scout.Deck == DeckTitle(ng) && scout.Who == raw.Character.Name);
            }

            // 3 and 4. A real duel on row 1, won through its own end: "champion's first win", +188 DP, no prize; the CPU seat at
            // skill 1.0 with the champion deck while the roster's profile keeps its own skill.
            {
                var raw = circuits.All[0].Matches[0];
                _campaignScreen.Open();
                yield return new WaitForSecondsRealtime(0.3f);
                _campaignScreen.DebugTryDuel(0, 0);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                int circuitDp0 = profile.DpEarned.GetValueOrDefault(Ledger.Circuit), prizeDp0 = profile.DpEarned.GetValueOrDefault(Ledger.Prize(Ledger.Circuit));
                int dp0 = profile.Dp;
                yield return DuelFromVersus();
                yield return Shot("champion-duel");
                // The live seat (what the duel's CPU was given), at full strength as every seat is (JAK-186); the roster untouched.
                var seat = _seatedStyles[1];
                var rosterSkill = _roster.First(p => p.Id == raw.Character.Id).Skill;
                var seatDeck = _pickDeck[1];
                bool dueling = YourTurnWaits() && _campaignMatch is { circuit: 0, match: 0 };
                Report($"4. the CPU seat: {seat?.Name} at skill {seat?.Skill:0.00} with {seatDeck}, the roster's {raw.Character.Name} still at {rosterSkill:0.00}",
                    dueling && seat != null && seat.Id == raw.Character.Id && seat.Skill == Circuits.ChampionSkill && rosterSkill == raw.Character.Skill
                    && seatDeck == raw.NgPlusDeck && !ReferenceEquals(seat, _roster.First(p => p.Id == raw.Character.Id)));
                yield return WinByConcede();
                yield return Shot("champion-results");
                var results = _scenes.LastResults;
                var earned = string.Join(", ", results?.Earnings.Select(e => $"{e.what} {e.dp}") ?? new string[0]);
                bool paid = _board.Winner == 0 && results != null && results.Earnings.Count == 1 && results.Earnings[0] == ("Champion's first win", 188)
                    && profile.DpEarned.GetValueOrDefault(Ledger.Circuit) - circuitDp0 == 188 && profile.Dp - dp0 == 188
                    && profile.DpEarned.GetValueOrDefault(Ledger.Prize(Ledger.Circuit)) == prizeDp0 && results.PrizeRow < 0 && profile.HasWon(0, 0);
                var paidLine = $"earnings [{earned}]; +{profile.DpEarned.GetValueOrDefault(Ledger.Circuit) - circuitDp0} circuit DP, +{profile.Dp - dp0} DP in all";
                yield return ContinueResults();
                var said = Plain(_campaignScreen.StatusText);
                Report($"3. a duel won at row 1 through its end: the campaign screen says \"{said}\"; {paidLine}",
                    paid && said.StartsWith("+188 DP (champion's first win)"));
                // The clear: match 2 won, then the final through the results path a recorded win takes. No prize, the clear's token.
                circuits.Record(profile, 0, 1, 0);
                int tokens0 = profile.Tokens;
                var clear = circuits.Record(profile, 0, 2, 0);
                _campaign.Save();
                _campaignScreen.Close();
                BeginCampaignResults(0, 2, clear, circuits.ShopYear(profile), 0, false);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 10);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("champion-clear-results");
                results = _scenes.LastResults;
                Report($"3. the clear: \"{clear.Summary}\"; earnings [{string.Join(", ", results?.Earnings.Select(e => $"{e.what} {e.dp}") ?? new string[0])}]; "
                       + $"{string.Join(" · ", results?.Unlocks ?? new List<string>())}",
                    clear.Champion && clear.ClearedCircuit != null && clear.Summary.Contains("(champion's first win)")
                    && clear.Summary.Contains("Beginner Circuit cleared again! +1 Card Token (prize paid on your first lap)")
                    && results != null && results.Earnings.All(e => !e.what.EndsWith(" prize")) && results.PrizeRow < 0
                    && results.Unlocks.Contains("Beginner Circuit cleared again! +1 Card Token (prize paid on your first lap)")
                    && profile.DpEarned.GetValueOrDefault(Ledger.Prize(Ledger.Circuit)) == 0 && profile.Tokens - tokens0 == 1);
                yield return ContinueResults();
            }

            // 5. Era-limited play in a champion lap: every circuit answers to the Gauntlet's list (the panel's line, the deck
            // validator's rules, the versus); the same save as a first lap uses each circuit's own; open play uses none.
            {
                const int listed = 4; // the Underdog Open: TCG March 2011
                var gauntletList = _campaign.CircuitList(_campaign.LadderRulesCircuit)?.Name ?? "";
                var ownList = _campaign.CircuitList(listed)?.Name ?? "";
                profile.EraLimited = true;
                _campaignScreen.DebugShowCircuit(listed);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("champion-era-limited");
                var championBan = _campaignScreen.DebugBanLine;
                var championRules = _campaign.Rules(listed).List?.Name;
                var championFirst = _campaign.ListFor(0)?.Name; // the Beginner Circuit has no list of its own
                var championTexts = _campaign.Rules(listed).Texts;
                var championEditorTexts = _campaign.CircuitTexts(listed);
                _campaignScreen.Close();
                ShowVersus(listed, 0);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("champion-era-limited-versus");
                var versusBan = Plain(_scenes.LastVersus?.you.Detail ?? "").Split('\n').FirstOrDefault(l => l.StartsWith("Ban list:")) ?? "";
                _scenes.Close();
                profile.Cycle = 0; // the same save as a first lap, for the comparison
                _campaignScreen.DebugShowCircuit(listed);
                var firstLapBan = _campaignScreen.DebugBanLine;
                var firstLapRules = _campaign.Rules(listed).List?.Name;
                var firstLapFirst = _campaign.ListFor(0)?.Name;
                var ownTexts = _campaign.Rules(listed).Texts;
                var gauntletTexts = _campaign.CircuitTexts(_campaign.LadderRulesCircuit);
                profile.Cycle = 1;
                profile.EraLimited = false; // open play: no list anywhere, champion lap or not
                _campaignScreen.DebugShowCircuit(listed);
                var openBan = _campaignScreen.DebugBanLine;
                var openList = _campaign.ListFor(listed)?.Name;
                var openTexts = _campaign.Rules(listed).Texts;
                _campaign.Save();
                Report($"5. era-limited, champion lap: panel \"{championBan}\", rules {championRules}, Beginner {championFirst}, versus \"{versusBan}\" (the Gauntlet's {gauntletList}); "
                       + $"first lap: \"{firstLapBan}\", rules {firstLapRules}, Beginner {firstLapFirst ?? "none"}; open play: \"{openBan}\" {openList ?? "none"}; "
                       + $"texts as of: champion {championTexts.AsOf} (editor {championEditorTexts.AsOf}), the Gauntlet's {gauntletTexts.AsOf}, first lap {ownTexts.AsOf}, open play {openTexts.AsOf}",
                    gauntletList.Length > 0 && ownList.Length > 0 && gauntletList != ownList
                    && championBan == $"Ban list: {gauntletList}. Your deck must be legal under it." && championRules == gauntletList && championFirst == gauntletList
                    && versusBan == $"Ban list: {gauntletList}"
                    && firstLapBan == $"Ban list: {ownList}. Your deck must be legal under it." && firstLapRules == ownList && firstLapFirst == null
                    && openBan == "" && openList == null
                    && championTexts.AsOf == gauntletTexts.AsOf && championEditorTexts.AsOf == gauntletTexts.AsOf && ownTexts.AsOf != gauntletTexts.AsOf
                    && openTexts.AsOf == ownTexts.AsOf);
            }

            // 8. A Tag Cup in a champion lap: Brask (beaten once) brings his champion deck at full strength; Kit as on a first lap.
            {
                for (int c = 0; c <= circuits.TagCups[0].After; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++) profile.MatchWins[Profile.MatchKey(c, m)] = 1;
                profile.Wins["brask"] = 1;
                profile.TagPartner = "brask";
                _campaign.Save();
                var brask = _roster.First(p => p.Id == "brask");
                var kit = _campaign.ShopRegular!;
                var champDeck = circuits.ChampionDeckOf(profile, brask);
                var choices = _campaign.PartnerDeckChoices(brask);
                var kitChoices = _campaign.PartnerDeckChoices(kit);
                var kitSkill = TagPartners.Playing(kit, profile).Skill;
                var kitBond = TagPartners.Bond(kit, profile);
                profile.Cycle = 0;
                var kitChoices0 = _campaign.PartnerDeckChoices(kit);
                var kitSkill0 = TagPartners.Playing(kit, profile).Skill;
                var kitBond0 = TagPartners.Bond(kit, profile);
                var lapOneChoices = _campaign.PartnerDeckChoices(brask);
                profile.Cycle = 1;
                _campaignScreen.Open();
                _campaignScreen.DebugShowTagCup(0);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("champion-tagcup");
                var bond = _campaignScreen.DebugBondLine;
                var shownDeck = _campaignScreen.DebugPartnerDeck;
                var tagRow = _campaignScreen.DebugRows.ElementAtOrDefault(1);
                var (ngLead, ngPartner) = circuits.TagOpponents(profile, 0, 1);
                Report($"8. the Tag Cup panel: Brask \"{bond}\", their deck {shownDeck} (choices {string.Join(", ", choices)}; first lap {string.Join(", ", lapOneChoices)}); "
                       + $"Kit's {kitChoices.Count} choices (first {kitChoices.FirstOrDefault()}) at {kitSkill:0.00} as on a first lap; row 2 \"{tagRow?.DeckLine}\" \"{tagRow?.Pay}\"; prize \"{_campaignScreen.DebugPrizeLine}\"",
                    champDeck == circuits.All[0].Matches[1].NgPlusDeck && champDeck.Length > 0 && choices.FirstOrDefault() == champDeck && shownDeck == champDeck
                    && lapOneChoices.FirstOrDefault() == brask.Decks[0] && bond.Contains("champion's deck") && !bond.Contains("full strength")
                    && kitChoices.SequenceEqual(kitChoices0) && kitSkill == kitSkill0 && kitBond == kitBond0
                    && tagRow != null && tagRow.Deck == ngLead.Deck + "+" + ngPartner.Deck && ngLead.Deck == circuits.TagCups[0].Matches[1].lead.NgPlusDeck
                    && tagRow.Pay == $"First win: +{circuits.ChampionWinDp(circuits.TagCups[0].After)} DP (champion's bonus)"
                    && _campaignScreen.DebugPrizeLine == "You and a partner against two. Clear all 3. Prize: 900 DP (paid on your first lap)");
                // A tag duel started there: Brask seats with that deck at 1.0, the other team on its champion decks at 1.0.
                _campaignScreen.Close();
                // (Card Shop Tag Night's unwon matches start on Fridays only (the week at Gus's): this one is played on a Friday.)
                CampaignState.WeekdayOverride = 4;
                ShowTagVersus(0, 1, "brask");
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("champion-tag-versus");
                var tagSub = LastVersusSubtitle;
                yield return DuelFromVersus();
                yield return Shot("champion-tag-duel");
                // The live seats (what the duel's CPUs were given: 2 your partner, 1 and 3 their team).
                var partnerSeat = _seatedStyles[2];
                var theirLead = _seatedStyles[1];
                var theirPartner = _seatedStyles[3];
                var lineup = _tag;
                Report($"8. the tag duel (\"{tagSub}\"): Brask seats with {lineup?.Decks[1]} at skill {partnerSeat?.Skill:0.00} (roster {brask.Skill:0.00}); "
                       + $"their team {theirLead?.Name} {lineup?.Decks[2]} at {theirLead?.Skill:0.00}, {theirPartner?.Name} {lineup?.Decks[3]} at {theirPartner?.Skill:0.00}",
                    YourTurnWaits() && _campaignTag is { cup: 0, match: 1 } && tagSub == "Champion's Circuit · Tag match 2 of 3"
                    && lineup != null && lineup.Decks[1] == champDeck && partnerSeat?.Id == "brask" && partnerSeat.Skill == Circuits.ChampionSkill
                    && !ReferenceEquals(partnerSeat, brask) && lineup.Decks[2] == ngLead.Deck && lineup.Decks[3] == ngPartner.Deck
                    && theirLead?.Skill == Circuits.ChampionSkill && theirPartner?.Skill == Circuits.ChampionSkill);
                yield return WinByConcede();
                yield return Shot("champion-tag-results");
                var tagResults = _scenes.LastResults;
                Report($"8. the tag win pays the champion's bonus: [{string.Join(", ", tagResults?.Earnings.Select(e => $"{e.what} {e.dp}") ?? new string[0])}]",
                    tagResults != null && tagResults.Earnings.Count == 1 && tagResults.Earnings[0] == ("Champion's first win", circuits.ChampionWinDp(circuits.TagCups[0].After)));
                yield return ContinueResults();
                CampaignState.WeekdayOverride = null;
            }

            // 9. The No Limits gate: Corin's final plays nl-branded only once Imogen's build is beaten at No Limits; nothing new unlocks.
            {
                int gc = -1, gm = -1;
                for (int c = 0; c < circuits.All.Count && gc < 0; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                        if (circuits.All[c].Matches[m].NgPlusNoLimitsPilot == "imogen") { gc = c; gm = m; break; }
                var gated = gc >= 0 ? circuits.All[gc].Matches[gm] : null;
                profile.Headliners.Remove("imogen");
                // Corin as your partner (beaten once): his champion deck, and whether the Tag Cup panel lets you edit it.
                var corin = _roster.FirstOrDefault(p => p.Id == gated?.Character.Id) ?? _roster[0]; // Corin Vasse's id is the deck's
                profile.Wins[corin.Id] = 1;
                profile.TagPartner = corin.Id;
                _campaign.Save();
                _campaignScreen.Open();
                _campaignScreen.DebugShowTagCup(0);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("gate-closed-partner");
                var closedPartner = (deck: _campaignScreen.DebugPartnerDeck, edit: _campaignScreen.DebugPartnerEditable);
                string Row() => _campaignScreen.DebugRows.ElementAtOrDefault(gm)?.Deck ?? "";
                _campaignScreen.Open();
                if (gc >= 0) _campaignScreen.DebugShowCircuit(gc);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("gate-closed-panel");
                var closedRow = Row();
                var recipes0 = RecipeBook.Unlocked(circuits, profile).Select(r => r.Deck).ToList();
                var loaners0 = _campaign.LoanerDecks();
                profile.Headliners["imogen"] = new HeadlinerState { Met = 1, Beaten = 1 };
                _campaign.Save();
                if (gc >= 0) _campaignScreen.DebugShowCircuit(gc);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("gate-open-panel");
                var openRow = Row();
                _campaignScreen.DebugShowTagCup(0);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("gate-open-partner");
                var openPartner = (deck: _campaignScreen.DebugPartnerDeck, edit: _campaignScreen.DebugPartnerEditable);
                var openEdit = _campaign.EditPartnerDeck(corin);
                string? versusDeck = null, seatDeck = null;
                bool won = false;
                if (gc >= 0)
                {
                    _campaignScreen.DebugTryDuel(gc, gm);
                    yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return Shot("gate-open-versus");
                    versusDeck = _scenes.LastVersus?.them.Deck;
                    yield return DuelFromVersus();
                    yield return Shot("gate-open-duel");
                    seatDeck = _campaignMatch is { } cmatch && cmatch.circuit == gc && cmatch.match == gm ? _pickDeck[1] : null;
                    yield return WinByConcede();
                    won = _board.Winner == 0 && profile.HasWon(gc, gm);
                    yield return Shot("gate-open-results");
                    yield return ContinueResults();
                }
                var recipes1 = RecipeBook.Unlocked(circuits, profile).Select(r => r.Deck).ToList();
                var loaners1 = _campaign.LoanerDecks();
                Report($"9. the gate at {(gc >= 0 ? $"{circuits.All[gc].Name} {gm + 1}" : "no gated match")}: closed row {closedRow}, open row {openRow}, versus {versusDeck}, "
                       + $"the duel's deck {seatDeck} (title {DeckTitle("nl-branded")}); won {won}; recipes {recipes0.Count} -> {recipes1.Count}, loaners {loaners0.Count} -> {loaners1.Count}; "
                       + $"partner Corin: closed {closedPartner.deck} (Edit deck {closedPartner.edit}), open {openPartner.deck} (Edit deck {openPartner.edit}, EditPartnerDeck {openEdit ?? "refused"})",
                    gated != null && gated.NgPlusNoLimitsDeck == "nl-branded" && closedRow == gated.NgPlusDeck && openRow == "nl-branded"
                    && versusDeck == DeckTitle("nl-branded") && seatDeck == "nl-branded" && won
                    && recipes1.SequenceEqual(recipes0) && loaners1.SequenceEqual(loaners0) && !recipes1.Contains("nl-branded") && loaners1.All(l => !l.Contains("nl-branded"))
                    && closedPartner.deck == "branded-despia" && closedPartner.edit && openPartner.deck == "nl-branded" && !openPartner.edit && openEdit == null
                    && _library.CampaignNames.All(d => !_campaign.IsNoLimitsBuild(d) && _campaign.PartnerEditOf(d) != corin.Id));
            }

            // A New Game+ cycle before the Gauntlet's clear (no champion mark): a prize-paid circuit pays the same DP, in plain
            // words (owner, 2026-11-30): "(prize already paid)", never the champion's.
            {
                const int town = 2; // the Town Tournament: its prize paid, no match won this cycle
                profile.Unlocks.Remove(Circuits.ChampionKey);
                _campaign.Save();
                _campaignScreen.Open();
                _campaignScreen.DebugShowCircuit(town);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("ngplus-no-mark-panel");
                var pay = _campaignScreen.DebugRows.FirstOrDefault()?.Pay ?? "";
                var chip = _campaignScreen.DebugWalletLine(1);
                var caption = _campaignScreen.DebugCaption;
                int dp = circuits.ChampionWinDp(town);
                _campaignScreen.Close();
                var plainWin = circuits.Record(profile, town, 0, 0);
                _campaign.Save();
                BeginCampaignResults(town, 0, plainWin, circuits.ShopYear(profile), 0, false);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 10);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Shot("ngplus-no-mark-results");
                var earned = _scenes.LastResults?.Earnings ?? new List<(string what, int dp)>();
                Report($"B. cycle 1 without the champion mark: chip \"{chip}\", caption \"{caption}\", pay \"{pay}\"; the win \"{plainWin.Summary}\", earnings [{string.Join(", ", earned.Select(e => $"{e.what} {e.dp}"))}]",
                    !Circuits.IsChampionLap(profile) && profile.Cycle == 1 && chip.Contains("· NG+1") && !chip.Contains("Champion") && caption == ""
                    && pay == $"First win: +{dp} DP (prize already paid)" && plainWin.Champion && plainWin.Summary.StartsWith($"+{dp} DP (first win, prize already paid)")
                    && earned.Count == 1 && earned[0] == ("First win (prize already paid)", dp));
                yield return ContinueResults();
            }

            // 7. Copies of real saves: each loaded through the app's own load path (CampaignState.LoadSave) gains the keys, keeps
            // every recipe it had open (and, from a New Game+ cycle, every recipe of a duelist it has beaten or a recipe seen), and
            // the file the copy came from is unchanged byte for byte.
            {
                if (saveFiles.Count == 0) Report("7. no -championssave given: nothing to load", false);
                foreach (var file in saveFiles)
                {
                    var name = $"{Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(file)) ?? "")}/{Path.GetFileName(file)}";
                    if (!File.Exists(file)) { Report($"7. {name}: no such file", false); continue; }
                    string Hash() { using var sha = System.Security.Cryptography.SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file))).Replace("-", "").ToLowerInvariant(); }
                    var before = Hash();
                    var untouched = Profile.Load(file); // read only, not migrated: what the save held
                    if (untouched == null || !_campaign.DebugLoadSave(file) || _campaign.Profile is not Profile loaded)
                    {
                        Report($"7. {name}: not a save (it didn't load); the source file unchanged {before == Hash()}", false);
                        continue;
                    }
                    var openBefore = RecipeBook.Unlocked(circuits, untouched).Select(r => r.Key).ToList();
                    var openAfter = new HashSet<string>(RecipeBook.Unlocked(circuits, loaded).Select(r => r.Key));
                    // The migration's rule for a New Game+ save: a recipe of anyone it has beaten, or one it saw unlock, comes back.
                    var owed = untouched.Cycle >= 1
                        ? RecipeBook.All(circuits).Where(r => !r.Former && (untouched.WinsAgainst(r.Owner.Id) > 0 || untouched.Seen.Contains(RecipeBook.SeenKey(r)))).Select(r => r.Key).Distinct().ToList()
                        : new List<string>();
                    var lost = openBefore.Where(k => !openAfter.Contains(k)).ToList();
                    var notBack = owed.Where(k => !openAfter.Contains(k)).ToList();
                    int keptKeys = loaded.Unlocks.Count(u => u.StartsWith(RecipeBook.KeptPrefix));
                    // Every recipe open before carries a kept key, except a swapped match's new deck ("was:" line) the save won: that
                    // one opens by the match's win (THE-CLIMB-SPEC, "the new recipe") and arrived after the keys were written.
                    var swappedWon = new HashSet<string>(Enumerable.Range(0, circuits.All.Count).SelectMany(c => circuits.All[c].Former
                        .Where(f => loaded.MatchWins.ContainsKey(Profile.MatchKey(c, f.Match)))
                        .Select(f => circuits.Opponent(loaded, c, f.Match)).Select(o => RecipeBook.Key(o.Character.Id, o.Deck))));
                    var unkept = openBefore.Where(k => !loaded.Unlocks.Contains(RecipeBook.KeptPrefix + k)).ToList();
                    var unkeptBad = unkept.Where(k => !swappedWon.Contains(k)).ToList();
                    var clearedNoKey = Enumerable.Range(0, circuits.All.Count).Where(c => circuits.IsCleared(c, loaded) && !loaded.Unlocks.Contains(Circuits.PrizeKey(circuits.All[c]))).ToList();
                    bool gauntletSeen = loaded.Seen.Contains("gauntlet") || loaded.Seen.Contains("champion");
                    bool keys = loaded.Unlocks.Contains(Circuits.PrizesMigrated) && clearedNoKey.Count == 0
                                && (!gauntletSeen || (loaded.Unlocks.Contains(Circuits.ChampionKey) && circuits.All.All(c => loaded.Unlocks.Contains(Circuits.PrizeKey(c)))));
                    bool recipes = lost.Count == 0 && notBack.Count == 0 && unkeptBad.Count == 0
                                   && (untouched.Cycle == 0 || (owed.Count > 0 && keptKeys > 0 && openAfter.Count > openBefore.Count));
                    int unlockCount = loaded.Unlocks.Count;
                    _campaign.Save();
                    var again = Profile.Load(_campaign.SavePath);
                    if (again != null) circuits.Migrate(again);
                    bool stable = again != null && again.Unlocks.Count == unlockCount;
                    var after = Hash();
                    Report($"7. {name} (cycle {loaded.Cycle}): prizes migrated {loaded.Unlocks.Contains(Circuits.PrizesMigrated)}, {loaded.Unlocks.Count(u => u.StartsWith("prize:"))} prize keys, "
                           + $"champion {loaded.Unlocks.Contains(Circuits.ChampionKey)} (champion lap {Circuits.IsChampionLap(loaded)}); Recipe Book {openBefore.Count} -> {openAfter.Count}, "
                           + $"{keptKeys} kept ({unkept.Count - unkeptBad.Count} open by a swapped match's win, {unkeptBad.Count} unkept otherwise: {string.Join(", ", unkeptBad.Take(3))}), owed back {owed.Count} (missing {notBack.Count}: {string.Join(", ", notBack.Take(3))}), lost {lost.Count}; "
                           + $"a second load adds nothing {stable}; the source file unchanged {before == after} ({after.Substring(0, 12)})",
                        keys && recipes && stable && before == after);
                }
            }

            DebugRawSeat = false;
            Debug.Log($"champions check: done ({bad} failed)");
            Application.Quit();
        }
    }
}

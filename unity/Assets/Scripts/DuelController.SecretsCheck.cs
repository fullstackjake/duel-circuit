using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.DeckBuilding;
using Ygo.Engine.Data;
using CareerDuelContext = Ygo.Engine.Campaign.DuelContext;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-secretscheck &lt;folder&gt;` (absolute; with -mods &lt;a fresh empty folder&gt;; docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.6, rows 1-8, and 9-15; docs/dev/SECRETS-R2-SPEC-2026-12-30.md 3.6, rows 16-23): the
    /// duel secrets in the game, on scratch saves: the seal, the Found card, the scenes, the book, the Locker, the keepsake's words,
    /// the Album's hidden spread, the F12 page, three window sizes, two palettes, the Road's and the Capsule's result lines, the
    /// bindings the engine's rules read, a real duel's context, the finisher chip's words, the turn cap and the
    /// Scorebook's filter counts; then stage R2: what a real duel says of its boss, their deck and the toss, the decks sold ready to
    /// play, the hints in the Concede dialog, Save's tooltip and the Grading Desk, the Locker's Backs, Kit's list in the Recipe Book
    /// and the words for a back and a recipe. The duels of rows 1 to 3 are recorded with
    /// hand-made stats and shown through the real results path (BeginCampaignResults); rows 6, 11, 14, 16, 17, 18 and
    /// 21 play real duels to your first decision (all but 6 then end them there, through the real settle).
    /// `-secretsmutant &lt;name&gt;` (<see cref="SecretsMutants"/>) switches one rule off, so its own row must fail; an unknown name
    /// fails the run. Lines: "secrets check: ok/FAIL &lt;row&gt;. ...".
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The mutants (CampaignState.DebugSecretsMutant) and the row each must fail.</summary>
        private static readonly (string name, int row)[] SecretsMutants =
        {
            ("badge", 1), ("scene", 1), ("count", 1), ("merge", 2), ("title", 2), ("repeat", 3), ("gusword", 4), ("spread", 5), ("devlock", 6),
            ("long", 7), ("overlap", 7), ("smallcount", 7), ("closecount", 7), ("paint", 8), ("roadname", 9), ("unbindsig", 10), ("unbindbase", 10), ("unbindvoice", 10), ("unbindkeep", 4),
            ("context", 11), ("capsulename", 12), ("echo", 13), ("turncap", 14), ("filterlabel", 15), ("filterleak", 15),
            ("bossflag", 16), ("theirmain", 16), ("chosesecond", 16), ("unbindbox", 17), ("unbindstarter", 17), ("unbindalley", 17), ("concedenote", 18), ("savenote", 19),
            ("odileline", 20), ("backtab", 21), ("backleak", 21), ("giftprice", 22), ("giftgroup", 22), ("rewardword", 23),
        };

        /// <summary>The seal's tooltip, all that the results say of a find.</summary>
        private const string SealWords = "Something for the back pages";

        private IEnumerator SecretsCheck(string folder, string mutant)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            var palette0 = ColorSettings.Palette;
            var place0 = UiTheme.Place;
            bool skipCards = CampaignScenes.DebugSkipUnlockCards, dev0 = DeveloperMode, autoToss0 = _autoToss;
            _campaign.DebugSchedule("nochallenges"); // (a daily challenge met by chance would add cards and DP of its own)
            CampaignState.DebugSecretsMutant = mutant;
            var failed = new SortedSet<int>();
            try
            {
                yield return SecretsCheckRows(folder, mutant, failed);
            }
            finally
            {
                CampaignState.DebugSecretsMutant = "";
                CampaignScenes.DebugSkipUnlockCards = skipCards;
                DebugDeveloperMode(dev0);
                _autoToss = autoToss0;
                _campaign.DebugSchedule("on");
                TakeLook(palette0, place0);
                Screen.SetResolution(width0, height0, mode0);
            }
            Debug.Log($"secrets check: done{(mutant.Length > 0 ? $", mutant {mutant}" : "")}; rows failed: {(failed.Count == 0 ? "none" : string.Join(", ", failed))}");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(failed.Count == 0 ? 0 : 1);
        }

        private IEnumerator SecretsCheckRows(string folder, string mutant, ISet<int> failed)
        {
            Directory.CreateDirectory(folder);
            int shots = 0;
            void Report(int row, string what, bool ok)
            {
                if (!ok) failed.Add(row);
                Debug.Log($"secrets check: {(ok ? "ok  " : "FAIL")} {row}. {what}");
            }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Until(Func<bool> done, float seconds) { for (float t = Time.realtimeSinceStartup + seconds; !done() && Time.realtimeSinceStartup < t;) yield return null; }
            IEnumerator Shot(string name)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"secrets-{shots++:00}-{name}.png"));
                yield return Frames(2);
            }
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");

            yield return new WaitForSecondsRealtime(0.5f);
            if (mutant.Length > 0 && !SecretsMutants.Any(m => m.name == mutant))
            {
                Report(0, $"-secretsmutant {mutant} is no mutant ({string.Join(", ", SecretsMutants.Select(m => m.name))})", false);
                yield break;
            }
            // Never a real save: -mods must be a fresh scratch folder, none of the game's own (the -championscheck rule).
            var mods = ChampionsModsFolder();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\")" : null;
            if (refused != null)
            {
                Report(0, $"refused: {refused}; the check wrote nothing", false);
                yield break;
            }
            CampaignScreen.HoldRoadInvite = true;
            speedIndex = Speeds.Length - 1;
            _paused = true; // (the board's own duel waits: its end must not count for these saves)
            UpdateControls();
            if (_title.IsOpen) { _title.DebugPress(); yield return new WaitForSecondsRealtime(0.5f); }
            if (_menu.IsOpen) _menu.Close();
            TakeLook(Palette.Classic, Place.MainStreet);
            var acc = _campaign.Career;
            var circuits = _campaign.Circuits;
            var all = Secrets.All(acc);
            int listedDuel = acc.All.Count(d => d.Scope == AccScope.Duel && !d.Hidden);
            Report(0, $"accomplishments.txt loads with {all.Count} secrets among {acc.All.Count} entries, {acc.Problems.Count} problems", all.Count == 27 && acc.Problems.Count == 0);

            // ---- Saves, duels and what the screens show -------------------------------------------------------------------------

            // The scenes a secret asks for: unseen on every save here, all the others seen, so only theirs can play.
            var secretScenes = _story.Scenes.Where(s => s.Trigger == Secrets.FirstEvent || all.Any(d => s.Trigger == "accomplish:" + d.Id)).ToList();
            Profile NewSave()
            {
                _scenes.Close();
                _campaignScreen.Close();
                _campaign.Start(CampaignState.Starters[1]);
                var np = _campaign.Profile!;
                np.Exp = 50_000_000; // (no level-ups in the way)
                foreach (var s in _story.Scenes.Where(s => !secretScenes.Contains(s))) Story.MarkSeen(np, s);
                _campaign.PendingUnlocks.Clear();
                _campaign.Save();
                return np;
            }
            // A match against someone no secret names, so nothing but the stats decides.
            var named = new[] { "old-gus", "vera", "ines", "goat-control" };
            int matchAt = Enumerable.Range(0, circuits.All[0].Matches.Count).First(i => !named.Contains(circuits.All[0].Matches[i].Character.Id));
            DuelStats Stats(int bighit = 1500, int endLp = 5000, int winner = 0) => new DuelStats(
                new DuelTally(_cardPack) { FirstPlayer = 0, Turns = 9, Winner = winner, BiggestHit = bighit, MostDamageInATurn = bighit, DamageTaken = 8000 - endLp, LowestLp = endLp }, _cardPack)
                { Monsters = 3, EffectMonsters = 3, Summons = 3, Attacks = 4, Dealt = 8000, LowestLpDamage = endLp, EndLp = endLp, LastHit = bighit };
            // A duel's result recorded as its end records it (the match, the Career, the save); not a played duel.
            (DuelReward reward, int shop) Settle(DuelStats stats, int winner, string? against = null, bool tag = false)
            {
                var p = _campaign.Profile!;
                int shopBefore = circuits.ShopYear(p);
                var reward = circuits.Record(p, 0, matchAt, winner);
                var ctx = new CareerDuelContext
                {
                    Mode = CareerMode.Circuit, End = DuelEnd.Natural, Winner = winner, Opponent = against ?? circuits.All[0].Matches[matchAt].Character.Id, Tag = tag, Reward = reward,
                    DeckName = p.Deck, MainDeck = _library.Load(p.Deck).Main.ToList(),
                };
                _campaign.AfterDuel(reward, circuits.All[0].Band, stats.Tally, false, tag, ctx, stats);
                _campaign.Save();
                return (reward, shopBefore);
            }
            // A win, to its results screen with the count-up played out.
            IEnumerator Win(DuelStats stats, string? against = null, bool tag = false)
            {
                CampaignScenes.DebugSkipUnlockCards = false;
                var (reward, shop) = Settle(stats, 0, against, tag);
                _campaignScreen.Close();
                _campaignMatch = (0, matchAt);
                _pickDeck[0] = _campaign.Profile!.Deck;
                BeginCampaignResults(0, matchAt, reward, shop, 0, false, stats.Tally);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 6);
                _scenes.DebugFinishCountUp();
                _campaignMatch = null;
                yield return Frames(4);
            }
            // The seals on the results (a card's own seal is not one), and any words drawn on the screens now.
            List<RectTransform> Seals() => GetComponentsInChildren<RectTransform>(false).Where(t => t.name == "SecretSeal" && !Under(t, "UnlockCard") && !Under(t, "SecretRow")).ToList();
            bool Shows(string words) => GetComponentsInChildren<Text>(false).Any(t => Plain(t.text) == words);
            bool SealTip() => GetComponentsInChildren<TipOnHover>(false).Any(t => t.Title == SealWords);
            string Badges() => string.Join(", ", _scenes.DebugBadges.Select(b => $"{b.mark} {b.name}")) + (_scenes.DebugBadgeMore.Length > 0 ? $" {_scenes.DebugBadgeMore}" : "");
            // Continue: the unlock cards, stopped on the first Secret card (or none).
            var kinds = new List<UnlockKind>();
            IEnumerator ToSecretCard()
            {
                kinds.Clear();
                if (_scenes.Buttons.TryGetValue("Continue", out var go)) go();
                yield return Until(() => _scenes.UnlockShowing, 2);
                yield return SeekSecretCard();
            }
            IEnumerator SeekSecretCard()
            {
                kinds = _scenes.DebugUnlockKinds.ToList();
                int at = kinds.IndexOf(UnlockKind.Secret);
                for (int guard = 0; guard < 20 && at >= 0 && _scenes.UnlockShowing && _scenes.DebugCardIndex < at; guard++) { _scenes.DebugNext(); yield return Frames(2); }
                yield return Until(() => !_scenes.DebugCardEntering, 2);
            }
            UnlockCard? SecretShown() => _scenes.UnlockShowing && _scenes.DebugCard is { Kind: UnlockKind.Secret } card ? card : null;
            string CardWords(UnlockCard? card) => card == null ? "(none)" : $"[{card.Chip}] \"{card.Title}\" [{string.Join(" | ", card.Lines)}]";
            // The rest of the cards skipped and the scenes read to their end; the ids of the secret scenes played.
            var played = new List<string>();
            IEnumerator Onward()
            {
                var p = _campaign.Profile!;
                var before = secretScenes.Where(s => p.Seen.Contains(s.Id)).Select(s => s.Id).ToList();
                for (int guard = 0; guard < 20 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                yield return Until(() => _campaignScreen.IsOpen || _storyScreen.IsOpen, 4);
                yield return Frames(3);
                for (int guard = 0; guard < 80 && _storyScreen.IsOpen; guard++) { _storyScreen.DebugAdvance(); yield return Frames(3); }
                yield return Until(() => _campaignScreen.IsOpen, 4);
                played = secretScenes.Where(s => p.Seen.Contains(s.Id) && !before.Contains(s.Id)).Select(s => s.Id).ToList();
            }

            // ---- 6 (first part). With no save the F12 page stays shut ------------------------------------------------------------------
            _view.DebugSecretsTool();
            yield return Frames(2);
            Report(6, "F12's Secrets with no save opens nothing", _secretsPage == null || !_secretsPage.IsOpen);

            // ---- 1. Second Cup: a loss, then a win at the same match ------------------------------------------------------------------
            {
                var p = NewSave();
                _campaignScreen.Open();
                yield return Frames(2);
                string tip0 = WalletTip();
                _campaignScreen.Close();
                OpenScorebook(ScorebookFrom.Campaign, "accomplishments");
                yield return Frames(3);
                string empty = _scorebook.DebugText();
                _scorebook.Close();
                Report(1, $"nothing found, nothing said: the wallet's tooltip \"{tip0}\", the book has no back pages",
                    tip0 == "Your scorebook" && !empty.Contains("Back pages") && !empty.Contains("secret") && empty.Contains($"of {listedDuel} earned"));

                Settle(Stats(winner: 1, endLp: 0), 1);
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                yield return Win(Stats());
                yield return Shot("second-cup-results");
                var seals = Seals();
                bool sealTip = SealTip();
                Report(1, $"a loss, then a win at the same match (results hook): {seals.Count} seal(s), hover \"{SealWords}\" ({sealTip}); badges [{Badges()}] don't name it",
                    Secrets.Found(p, "second-cup") && seals.Count == 1 && sealTip && !_scenes.DebugBadges.Any(b => b.name.Contains("Second Cup")) && !Shows("×2"));
                yield return ToSecretCard();
                yield return Shot("second-cup-card");
                var card = SecretShown();
                Report(1, $"after Continue, the card {CardWords(card)}, action \"{_scenes.DebugActionLabel}\"",
                    card != null && card.Chip == "FOUND" && card.Title == "Found: Second Cup" && card.Lines.Any(l => l.Contains("Second cup's on me")) && _scenes.DebugActionLabel == "Scorebook");
                yield return Onward();
                Report(1, $"then its scene plays: [{string.Join(", ", played)}]", played.Contains("gus-second-cup") && !played.Contains("gus-second-cup-again"));
                string tip1 = WalletTip();
                Report(1, $"the wallet's tooltip reads \"{tip1}\"", tip1 == "Your scorebook · 1 found");
                _campaignScreen.Close();
                OpenScorebook(ScorebookFrom.Campaign, "accomplishments");
                yield return Frames(3);
                yield return Shot("second-cup-book");
                string book = _scorebook.DebugText();
                var lines = book.Split('\n');
                var header = lines.FirstOrDefault(l => l.StartsWith("IN A DUEL")) ?? "(no header)";
                Report(1, $"the book: \"{lines.FirstOrDefault(l => l.Contains("Back pages"))}\", \"{header}\"; the found row with \"{lines.FirstOrDefault(l => l.StartsWith("Found ") && l.Any(char.IsDigit) && !l.Contains("secret"))}\"",
                    lines.Contains("Back pages · 1 found") && header.EndsWith($"· 0 of {listedDuel} earned")
                    && _scorebook.DebugRowIds.Count(id => id == "second-cup") == 1 && lines.Contains($"Found {ScorebookScreen.Day(p.Career.Earned["second-cup"].First)}")
                    && !Regex.IsMatch(book, @"Back pages.*\bof\b") && !all.Any(d => d.Id != "second-cup" && book.Contains(d.Name)));
                _scorebook.DebugSetFilter(ScorebookScreen.Filter.NotYet);
                yield return Frames(2);
                bool notYet = _scorebook.DebugRowIds.Contains("second-cup");
                _scorebook.DebugSetFilter(ScorebookScreen.Filter.Earned);
                yield return Frames(2);
                bool earned = _scorebook.DebugRowIds.Contains("second-cup");
                _scorebook.DebugSetFilter(ScorebookScreen.Filter.All);
                Report(1, $"the filters: its row under Earned {earned}, under Not yet {notYet}", earned && !notYet);

                // Overkill's hint, on the biggest-hit record: from 8,000, until Overkill is found.
                var big = new List<bool>();
                foreach (var (hit, found) in new[] { (7999, false), (8000, false), (8000, true) })
                {
                    p.Career.Bests["bighit"] = new CareerBest { Key = "bighit", Value = hit, Date = "2026-12-01" };
                    if (found) p.Career.Earned["overkill"] = new AccRecord { Id = "overkill", Times = 1, First = "2026-12-02" };
                    _scorebook.Open(ScorebookScreen.TabCareer);
                    yield return Frames(2);
                    big.Add(_scorebook.DebugText().Contains(ScorebookScreen.SeenBigger));
                    if (hit == 8000 && !found) yield return Shot("seen-bigger");
                }
                Report(1, $"\"{ScorebookScreen.SeenBigger}\" on the biggest hit: at 7,999 {big[0]}, at 8,000 {big[1]}, with Overkill found {big[2]}", !big[0] && big[1] && !big[2]);
                _scorebook.Close();
            }

            // ---- 2. Exact Change with a listed accomplishment: two cards; its poster; One to Spare's title ------------------------------
            {
                var p = NewSave();
                int dp0 = p.Dp;
                bool posterBefore = LockerShowsPoster("exact-change");
                var stats = Stats(bighit: 3200);
                stats.LastHit = 900;
                stats.ExactFinish = true;
                yield return Win(stats);
                yield return Shot("exact-change-results");
                var r = _scenes.LastResults!;
                int paid = r.Earnings.Sum(e => e.dp);
                yield return ToSecretCard();
                yield return Shot("exact-change-card");
                var card = SecretShown();
                int secretAt = kinds.IndexOf(UnlockKind.Secret), accAt = kinds.IndexOf(UnlockKind.Accomplishment);
                Report(2, $"Exact Change with Heavy Hitter: cards [{string.Join(", ", kinds)}], the secret's {CardWords(card)}; DP {dp0:N0} + {paid:N0} = {p.Dp:N0}",
                    Secrets.Found(p, "exact-change") && Secrets.FoundCount(p, acc) == 1 && secretAt >= 0 && accAt > secretAt && kinds.Count(k => k == UnlockKind.Secret) == 1
                    && card != null && card.Title == "Found: Exact Change" && card.Lines.Any(l => l.Contains("poster")) && dp0 + paid == p.Dp);
                for (int guard = 0; guard < 20 && _scenes.UnlockShowing && _scenes.DebugCardIndex < accAt; guard++) { _scenes.DebugNext(); yield return Frames(2); }
                string accWords = CardWords(accAt >= 0 ? _scenes.DebugCard : null);
                Report(2, $"the accomplishment's card {accWords} doesn't name it", accWords.Contains("Heavy Hitter") && !accWords.Contains("Exact Change"));
                yield return Onward();
                bool posterAfter = LockerShowsPoster("exact-change");
                yield return LockerScrollTo("Exact Change");
                yield return Shot("locker-poster");
                _campaignScreen.DebugCloseLocker();
                Report(2, $"its poster in the Locker: before {posterBefore}, after {posterAfter}", !posterBefore && posterAfter);

                var before = LockerTitles();
                yield return Win(Stats(endLp: 1));
                _scenes.Close();
                var after = LockerTitles();
                yield return Shot("locker-titles");
                _campaignScreen.DebugCloseLocker();
                var secretTitles = acc.Titles.Where(t => acc.SecretOnly("title", t.Id)).ToList();
                var leaked = secretTitles.Where(t => t.Id != "one-to-spare" && after.Any(c => c.text.Contains(t.Text))).Select(t => t.Text).ToList();
                Report(2, $"One to Spare's title: before {before.Any(c => c.text.Contains("One to Spare"))}, after {after.Any(c => c.owned && c.text == "One to Spare")}; other secret titles named: [{string.Join(", ", leaked)}] of {secretTitles.Count - 1}",
                    !before.Any(c => secretTitles.Any(t => c.text.Contains(t.Text))) && after.Any(c => c.owned && c.text == "One to Spare") && leaked.Count == 0 && secretTitles.Count == 8);
            }

            // ---- 3. Two at once; then the same duel again ------------------------------------------------------------------------------
            {
                var p = NewSave();
                DuelStats Two()
                {
                    var s = Stats(bighit: 500);
                    s.Monsters = s.NormalMonsters = 5;
                    s.EffectMonsters = 0;
                    return s;
                }
                yield return Win(Two());
                yield return Shot("two-results");
                int seals = Seals().Count;
                bool times2 = Shows("×2");
                yield return ToSecretCard();
                yield return Shot("two-card");
                var card = SecretShown();
                Report(3, $"Plain Truth and Thousand Cuts in one duel: {seals} seal, \"×2\" {times2}, badges [{Badges()}]; {kinds.Count(k => k == UnlockKind.Secret)} card {CardWords(card)}",
                    Secrets.FoundCount(p, acc) == 2 && seals == 1 && times2 && kinds.Count(k => k == UnlockKind.Secret) == 1 && card != null && card.Title == "Found 2"
                    && card.Lines.Any(l => l.Contains("Plain Truth")) && card.Lines.Any(l => l.Contains("Thousand Cuts")));
                yield return Onward();

                yield return Win(Two());
                yield return Shot("two-again-results");
                int again = Seals().Count;
                string badges = Badges();
                var cards = _scenes.LastResults?.Cards ?? new List<UnlockCard>();
                Report(3, $"the same duel again: {again} seals, badges [{badges}], cards [{string.Join(", ", cards.Select(c => c.Kind))}]; met {p.Career.Earned["plain-truth"].Times} times",
                    p.Career.Earned["plain-truth"].Times == 2 && again == 0 && !SealTip() && !badges.Contains("Plain Truth") && !badges.Contains("Thousand Cuts") && cards.All(c => c.Kind != UnlockKind.Secret));
                _scenes.Close();
            }

            // ---- 4. The Last Line's keepsake: its card, and a friend's words on every desk -----------------------------------------------
            {
                var p = NewSave();
                var def = acc.Find("last-line")!;
                var reward = def.Pays[0].First(x => x.Kind == "keepsake");
                string name = _cardPack!.Get(reward.Code)?.Name ?? "(no name)";
                string id = Keepsakes.SecretPrefix + def.Id;
                bool found = _campaign.DebugFindSecret(def.Id) != null;
                _campaignScreen.Open();
                yield return Until(() => _scenes.UnlockShowing, 3);
                yield return SeekSecretCard();
                yield return Shot("last-line-card");
                var card = SecretShown();
                uint face = _scenes.DebugCardFace;
                yield return Onward();
                var copy = Keepsakes.Find(p, id);
                Report(4, $"The Last Line (F12's Find: {found}): the card {CardWords(card)} shows the keepsake's face ({face == reward.Code}); the copy {(copy == null ? "is missing" : $"{copy.Rarity}, paid {copy.Paid}")}",
                    found && card != null && face == reward.Code && card.Lines.Any(l => l == $"A keepsake: {name}") && copy != null && copy.Rarity == reward.Rarity && copy.Paid == 0);
                // (Row 1's rule, a find's scene, for a find off the results.)
                Report(1, $"a find by F12 plays its scene too: [{string.Join(", ", played)}]", played.Contains("ines-last-line"));
                if (copy == null)
                {
                    // (The words below don't wait on the find: the copy it should have given, made here.)
                    copy = new CardCopy { Code = reward.Code, Rarity = reward.Rarity, Grade = 9, Seed = 60, Id = p.Collection.NextId++, Source = CopySource.Reward, Paid = 0, Keepsake = id };
                    p.Collection.Insert(copy);
                }
                p.AlbumOpened = true;
                p.Seen.Add("album-gift");
                p.Seen.Add("album-tip:front");
                _campaign.Save();
                _campaignScreen.Close();

                _gradingDesk.DebugShow(0);
                yield return Frames(2);
                _gradingDesk.DebugSelect(copy);
                yield return Frames(2);
                string blocked = Plain(_gradingDesk.DebugBlockedLine);
                yield return Shot("last-line-desk");
                _gradingDesk.DebugSubmit(copy);
                yield return Frames(2);
                string said = Plain(_gradingDesk.DebugStatus);
                Report(4, $"the Grading Desk: \"{blocked}\"; asked anyway: \"{said}\"", blocked.Contains(Keepsakes.DeskSecretUi) && said.Contains(Keepsakes.DeskSecret) && !copy.AtDesk);
                _gradingDesk.DebugShow(1);
                yield return Frames(2);
                string sell = SellDesk.Blocked(p, copy, _campaign.NeededByDecks) ?? "(it would sell)";
                yield return Shot("last-line-sell");
                Report(4, $"the Sell desk: \"{sell}\"", sell == Keepsakes.SellSecret);
                _gradingDesk.Close();

                _van.DebugShow(2);
                yield return Frames(2);
                _van.DebugTogglePick(copy);
                yield return Frames(2);
                string van = _van.DebugStatusText;
                yield return Shot("last-line-van");
                Report(4, $"Moth's van: \"{van}\"", van == Keepsakes.SellSecret);
                _van.Close();
                TakeLook(Palette.Classic, Place.MainStreet);

                _campaignScreen.Close();
                _album.Open();
                yield return Frames(3);
                _album.DebugSwitchTab(AlbumScreen.Tab.Cards);
                yield return Frames(2);
                _album.DebugSelect(copy.Code);
                yield return Frames(2);
                string panel = _album.DebugPanelText.Split('\n').FirstOrDefault(l => l.StartsWith("A keepsake")) ?? "(no keepsake line)";
                yield return Until(() => !_album.DebugTurning, 5);
                yield return new WaitForSecondsRealtime(0.5f);
                _ = _album.DebugPanelText; // (draws the panel if the turn left it waiting)
                yield return Shot("last-line-album");
                Report(4, $"the Album's panel: \"{panel}\"", panel == Keepsakes.SecretPanel);
                _album.Close();
                yield return Frames(2);
            }

            // ---- 5. The Album's hidden spread --------------------------------------------------------------------------------------------
            {
                _campaignScreen.Close();
                _campaign.Start(CampaignState.Starters[0]); // (no scene seen: some spreads are still sealed)
                var p = _campaign.Profile!;
                p.AlbumOpened = true;
                foreach (var key in new[] { "album-gift", "album-tip:front", "album-tip:spreads" }) p.Seen.Add(key);
                _campaign.Save();
                var cat = _campaign.Spreads;
                var hidden = cat.Get("office-hours");
                string title = hidden?.Title ?? "(no spread)";
                var notes = new List<string>();
                bool right = hidden != null && hidden.Hidden;
                foreach (bool open in new[] { false, true })
                {
                    if (open) p.Seen.Add("hollis-patience");
                    _album.Open();
                    yield return Frames(3);
                    _album.DebugSpreadShelf();
                    yield return Frames(3);
                    var spines = _album.DebugSpreadSpines;
                    int shown = spines.Count(s => s.kind == "SpreadSpine" && s.words.Contains(title));
                    int listedOpen = spines.Count(s => s.kind == "SpreadSpine") - shown;
                    int later = cat.All.Count(s => !s.Hidden && s.Id != AlbumRoad.SpreadId) - listedOpen;
                    string summary = _album.DebugSummary, words = string.Join(" ", spines.Select(s => s.words)) + summary + _album.DebugPanelText;
                    yield return Shot(open ? "spreads-open" : "spreads-hidden");
                    notes.Add($"{(open ? "after" : "before")} its scene {shown} spine, \"{summary}\" ({later} sealed)");
                    right &= shown == (open ? 1 : 0) && later > 0 && summary.EndsWith($"+{later} more later") && (open || !words.Contains(title));
                    _album.Close();
                    yield return Frames(2);
                }
                Report(5, $"{title}: {string.Join("; ", notes)}", right);
            }

            // ---- 8. The palettes: the seal and the card after a switch --------------------------------------------------------------------
            {
                var p = NewSave();
                p.Career.Earned["exact-change"] = new AccRecord { Id = "exact-change", Times = 1, First = "2026-12-03" };
                var read = new List<string>();
                bool right = true;
                var shotOf = new HashSet<Palette> { Palette.Classic, Palette.InkBlack }; // (the switch back needs no shots)
                foreach (var palette in new[] { Palette.Classic, Palette.InkBlack, Palette.Classic })
                {
                    var T = TakeLook(palette, Place.MainStreet);
                    string look = ColorSettings.Label(palette);
                    _scenes.ShowResults(MadeResults(2, "exact-change"), () => { }, () => { }, () => { });
                    _scenes.DebugFinishCountUp();
                    yield return Frames(3);
                    if (shotOf.Contains(palette)) yield return Shot($"seal-{palette}");
                    Look("results seal", Seals().FirstOrDefault());
                    _scenes.Close();

                    var card = _campaign.SecretCard(MadeFinds("exact-change"));
                    if (card != null) _scenes.ShowUnlockCards(new List<UnlockCard> { card }, () => { });
                    yield return Frames(2);
                    yield return Until(() => !_scenes.DebugCardEntering, 2);
                    if (shotOf.Contains(palette)) yield return Shot($"card-{palette}");
                    var frame = GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "UnlockCard");
                    Look("card seal", frame == null ? null : frame.GetComponentsInChildren<RectTransform>().FirstOrDefault(t => t.name == "SecretSeal"));
                    bool paper = frame != null && Close(frame.GetComponent<Image>().color, T.Primary) && Close(frame.GetChild(0).GetComponent<Image>().color, T.Panel);
                    read.Add($"{look} card {(paper ? "right" : "WRONG")}");
                    right &= paper;
                    for (int guard = 0; guard < 5 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                    _scenes.Close();

                    _scorebook.Open(ScorebookScreen.TabList, "exact-change");
                    yield return Frames(3);
                    if (shotOf.Contains(palette)) yield return Shot($"row-{palette}");
                    Look("book seal", _scorebook.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "SecretSeal" && Under(t, "SecretRow")));
                    _scorebook.Close();
                    shotOf.Remove(palette);

                    void Look(string what, RectTransform? seal)
                    {
                        // The spec's three: the wax, its ring and the letter (section 6).
                        var want = new[] { T.Primary, Color.Lerp(T.Primary, T.Scrim, 0.35f), Color.Lerp(T.Primary, T.Text, 0.45f) };
                        var drawn = seal == null ? new List<Color>() : seal.GetComponentsInChildren<Graphic>().Select(g => g.color).ToList();
                        bool ok = want.All(w => drawn.Any(c => Close(c, w))) && drawn.All(c => want.Any(w => Close(c, w)) || c.a == 0);
                        read.Add($"{look} {what} {(ok ? "right" : $"WRONG ({string.Join(" ", drawn.Select(HexOf).Distinct())}; want {string.Join(" ", want.Select(HexOf))})")}");
                        right &= ok;
                    }
                }
                TakeLook(Palette.Classic, Place.MainStreet);
                Report(8, $"the wax, its ring and letter, and the card take the palette's colours: {string.Join(", ", read)}", right);
            }

            // ---- 7. Three window sizes ------------------------------------------------------------------------------------------------------
            {
                var p = NewSave();
                foreach (var d in all) p.Career.Earned[d.Id] = new AccRecord { Id = d.Id, Times = 1, First = "2026-12-23" };
                var longest = all.OrderByDescending(d => d.HiddenHint.Length).First();
                string wasNote = longest.HiddenHint;
                // Longer than any note in the data, so the row's cut is tested too; the whole note is the tooltip's.
                string longNote = wasNote + " " + string.Concat(Enumerable.Repeat("He'll tell it again if you let him. ", 5)).TrimEnd();
                var sizes = new List<string>();
                var over = new List<string>();
                var counts = new List<string>(); // ("×2" as drawn, in the interface's units, then in pixels)
                bool right = true;
                foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (3840, 2160) })
                {
                    Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    sizes.Add($"{w}x{h} (drawn at {Screen.width}x{Screen.height})");
                    // The seal beside three badges and "+n more".
                    _scenes.ShowResults(MadeResults(5, "exact-change", "one-to-spare"), () => { }, () => { }, () => { });
                    _scenes.DebugFinishCountUp();
                    yield return Frames(3);
                    yield return Shot($"seal-badges-{h}");
                    var seal = Seals().FirstOrDefault();
                    bool clear = seal != null && _scenes.DebugBadges.Count == 3 && _scenes.DebugBadgeMore.Length > 0 && SealClear(seal);
                    if (!clear) over.Add($"{h}: the seal is missing or touches the badges ({Badges()})");
                    right &= clear;
                    // "×2" on the seal's left, clear of it (and of the badges beyond).
                    var times = _scenes.DebugSealCountText;
                    if (times != null && seal != null && mutant == "overlap") times.position += (Vector3)(SecretsRect(seal).center - WordsRect(times).center);
                    bool apart = times != null && seal != null && _scenes.DebugSealCount == "×2" && !WordsRect(times).Overlaps(SecretsRect(seal)) && SealClear(times, words: true);
                    if (!apart) over.Add($"{h}: \"{_scenes.DebugSealCount}\" is missing or touches the seal or a badge");
                    right &= apart;
                    // Its size, and its room after "+n more", by the letters as drawn.
                    var more = GetComponentsInChildren<Text>(false).FirstOrDefault(t => _scenes.DebugBadgeMore.Length > 0 && Plain(t.text) == _scenes.DebugBadgeMore);
                    if (times != null && more != null)
                    {
                        var count = times.GetComponent<Text>();
                        if (mutant == "smallcount") { count.resizeTextForBestFit = false; count.fontSize = 10; }
                        Canvas.ForceUpdateCanvases();
                        if (mutant == "closecount") times.position += Vector3.left * (LettersRect(count).xMin - LettersRect(more).xMax - LettersRect(count).height / 2);
                        var (ink, moreInk) = (LettersRect(count), LettersRect(more));
                        float unit = times.lossyScale.y, tall = ink.height / unit, gap = (ink.xMin - moreInk.xMax) / unit;
                        counts.Add($"{h}: {tall:0.0} high, gap {gap:0.0}, {ink.height:0}/{ink.xMin - moreInk.xMax:0} px");
                        if (tall < UiTheme.Floor) over.Add($"{h}: \"{count.text}\" is {tall:0.0} high, under {UiTheme.Floor}");
                        if (gap < tall) over.Add($"{h}: \"{count.text}\" is {gap:0.0} from \"{more.text}\", under its own height {tall:0.0}");
                    }
                    else over.Add($"{h}: no \"×2\" beside a \"+n more\" to measure");
                    if (seal != null) Fits(over, $"{h} seal", seal.parent);
                    _scenes.Close();
                    // The Found card with one, three and four names.
                    foreach (var finds in new[] { new[] { longest.Id }, new[] { "patience-weapon", "fortress", "thousand-cuts" }, new[] { "patience-weapon", "fortress", "thousand-cuts", "last-line" } })
                    {
                        var card = _campaign.SecretCard(MadeFinds(finds));
                        right &= card != null;
                        if (card == null) { over.Add($"{h}: no card for {finds.Length}"); continue; }
                        _scenes.ShowUnlockCards(new List<UnlockCard> { card }, () => { });
                        yield return Frames(2);
                        yield return Until(() => !_scenes.DebugCardEntering, 2);
                        yield return Shot($"card-{finds.Length}-{h}");
                        Fits(over, $"{h} card of {finds.Length}", GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "UnlockCard"));
                        for (int guard = 0; guard < 5 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                        _scenes.Close();
                    }
                    // The book's found rows: as they are, then with a note too long for its line.
                    foreach (string note in new[] { wasNote, longNote })
                    {
                        longest.HiddenHint = note;
                        _scorebook.Open(ScorebookScreen.TabList, longest.Id);
                        yield return Frames(3);
                        yield return Shot($"rows-{(note == wasNote ? "real" : "long")}-{h}");
                        var row = _scorebook.GetComponentsInChildren<TipOnHover>(false).FirstOrDefault(t => t.name == "SecretRow" && t.Title == longest.Name);
                        bool whole = row != null && row.Body == note;
                        bool cut = _scorebook.DebugText().Split('\n').Any(l => l.EndsWith("…") && l.Length > 20 && longNote.StartsWith(l.TrimEnd('…')));
                        foreach (var o in _scorebook.DebugOverflow()) over.Add($"{h} book: \"{o.text.Substring(0, Math.Min(30, o.text.Length))}\" {o.preferred:0}>{o.width:0}");
                        right &= whole && cut == (note == longNote) && _scorebook.DebugOverflow().Count == 0 && _scorebook.DebugSmallestSize >= UiTheme.Floor;
                        _scorebook.Close();
                    }
                    longest.HiddenHint = wasNote;
                }
                Report(7, $"at {string.Join(", ", sizes)}: the seal by three badges (\"×2\" {string.Join(", ", counts)}), the Found card of 1, 3 and 4, the found rows with the longest note and one of {longNote.Length} letters; over: [{string.Join("; ", over.Distinct().Take(6))}]", right && over.Count == 0);
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
            }

            // ---- 6. The F12 page --------------------------------------------------------------------------------------------------------------
            {
                var p = NewSave();
                DebugDeveloperMode(false);
                _view.DebugSecretsTool();
                yield return Frames(2);
                bool normal = _secretsPage != null && _secretsPage.IsOpen;
                if (normal) _secretsPage!.Close();
                DebugDeveloperMode(true);
                _view.DevPanel = true;
                yield return Frames(3);
                yield return Shot("dev-panel");
                var button = GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == "Secrets");
                bool on = button != null && button.interactable;
                if (on) button!.onClick.Invoke();
                yield return Frames(2);
                var page = _secretsPage;
                bool open = page != null && page.IsOpen;
                yield return Shot("secrets-page");
                var rows = open ? page!.DebugRows.ToList() : new List<(string id, bool found)>();
                Report(6, $"the F12 page: in a normal launch open {normal}; with the developer panel its button is on {on} and opens it ({open}), {rows.Count} rows in the data's order, {rows.Count(x => x.found)} found",
                    !normal && on && open && rows.Select(x => x.id).SequenceEqual(all.Select(d => d.Id)) && rows.All(x => !x.found));
                if (open)
                {
                    int tokens0 = p.Tokens, dp0 = p.Dp;
                    bool pressed = page!.DebugPress("overkill", "Find");
                    yield return Frames(2);
                    bool found = page.DebugRows.Any(x => x.id == "overkill" && x.found) && Secrets.Found(p, "overkill");
                    int tokens1 = p.Tokens, waiting = _campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Secret);
                    bool twice = page.DebugPress("overkill", "Find");
                    yield return Shot("secrets-page-found");
                    bool forgot = page.DebugPress("overkill", "Forget");
                    yield return Frames(2);
                    bool gone = page.DebugRows.All(x => !x.found) && !Secrets.Found(p, "overkill");
                    Report(6, $"Find: found {pressed && found}, tokens {tokens0} -> {tokens1}, DP {dp0:N0} -> {p.Dp:N0}, {waiting} card waiting, a second Find {twice}; Forget: gone {forgot && gone}, tokens {p.Tokens}",
                        pressed && found && tokens1 == tokens0 + 1 && p.Dp == dp0 && waiting == 1 && !twice && forgot && gone && p.Tokens == tokens1);
                    page.Close();
                    yield return Frames(2);
                }
                _view.DevPanel = false;
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory(); // (the find's scenes: the page must be refused for the duel, not for a scene)

                // A real campaign duel, to your first decision: the page is refused, its button shut.
                bool YourTurnWaits() => _runner != null && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
                CampaignScenes.DebugSkipUnlockCards = true;
                _paused = false;
                UpdateControls();
                _campaignScreen.Open();
                yield return Frames(2);
                _campaignScreen.DebugTryDuel(0, matchAt);
                yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!"), 5);
                if (_scenes.Buttons.TryGetValue("Duel!", out var go)) go();
                yield return Until(YourTurnWaits, 90);
                bool playing = CampaignDuelLive && YourTurnWaits() && !_storyScreen.IsOpen && !_scenes.IsOpen;
                _view.DevPanel = true;
                yield return Frames(3);
                var tools = _view.DuelToolsState;
                _view.DebugSecretsTool();
                yield return Frames(2);
                bool opened = _secretsPage != null && _secretsPage.IsOpen;
                yield return Shot("secrets-refused");
                if (opened) _secretsPage!.Close();
                Report(6, $"in a campaign duel, at your decision with no scene up ({playing}), the panel's tools are shut ({tools.on} on) and Secrets, asked for anyway, opens {opened}", playing && tools.locked && tools.on == 0 && !opened);
                _view.DevPanel = false;
                if (playing)
                {
                    ConcedeDuel();
                    yield return Until(() => _announcedResult, 20);
                    yield return Until(() => _scenes.IsOpen && _scenes.Buttons.ContainsKey("Continue"), 8);
                }
                _scenes.Close();
            }

            // ---- 9. A secret found on the Road isn't named on its result line -----------------------------------------------------------------
            {
                var p = NewSave();
                p.LibraryOpen = true;
                Story.MarkSeen(p, _story.Scenes.First(s => s.Trigger == Secrets.FirstEvent));
                var road = _campaign.Road;
                _campaign.Save();
                bool started = road.IsOpen(p) && RoadPlay.Start(p, road, 0, RoadPlay.Preview(p, road, 0).StartOffer[0]) != null;
                if (started && p.Road.Active is { Phase: RoadPhase.Fork }) RoadPlay.PickSeat(p.Road, road, RoadPlay.Seats(p.Road, road)[0].Kind);
                if (started && p.Road.Active is { Phase: RoadPhase.Duel } run)
                {
                    // FinishRoadDuel with hand-made stats, not a played duel (as -careercheck's row 9).
                    var (_, opponent, _) = RoadPlay.Next(p.Road, road, _roster);
                    RoadPlay.BeginDuel(p.Road);
                    _campaign.Save();
                    var stats = Stats(bighit: 3200);
                    stats.LastHit = 900;
                    stats.ExactFinish = true;
                    var secret = acc.Find("exact-change")!;
                    var (runner, board, stats0) = (_runner, _board, _stats);
                    _runner = null; // (the last duel's end reason is not this one's)
                    _roadDuel = new RoadDuel { Opponent = opponent, Rental = run.Deck, LiveKey = p.Road.LiveDuel ?? "", Title = "check" };
                    _board = new BoardState { Winner = 0 };
                    _watching = null;
                    _stats = stats;
                    _campaignScreen.Close();
                    FinishRoadDuel();
                    (_runner, _board, _stats) = (runner, board, stats0);
                    yield return Until(() => _campaignScreen.RoadShown && _campaignScreen.RoadPanel == "result", 6);
                    yield return Shot("road-result");
                    string line = string.Join(" / ", _campaignScreen.RoadRows.Where(x => x.StartsWith("result |")));
                    Report(9, $"a road win that found Exact Change ({Secrets.Found(p, secret.Id)}): its panel [{line}] names Heavy Hitter and not the secret; {_campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Secret)} Found card waits",
                        Secrets.Found(p, secret.Id) && line.Contains("Accomplished: Heavy Hitter") && !line.Contains(secret.Name) && _campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Secret) == 1);
                    _roadDuel = null;
                    _campaignScreen.HideRoad();
                }
                else Report(9, $"no road run to play (open {road.IsOpen(p)}, started {started}, phase {p.Road.Active?.Phase})", false);
            }

            // ---- 12. A secret found in the Time Capsule isn't named on its result line --------------------------------------------------------
            {
                var p = NewSave();
                p.LibraryOpen = true;
                DebugSetDp(p, 100_000);
                Story.MarkSeen(p, _story.Scenes.First(s => s.Trigger == Secrets.FirstEvent));
                var data = _campaign.Capsules;
                var box = data.Open.FirstOrDefault();
                CapsuleRun? sitting = null;
                if (box != null && CapsulePlay.Shelf(p, data, box.Id, 0).FirstOrDefault() is CapsuleLabel label) sitting = CapsulePlay.Start(p, data, box.Id, label.Pool, 0);
                if (sitting != null)
                {
                    for (int guard = 0; guard < 60 && sitting.Phase == CapsulePhase.Open; guard++) CapsulePlay.RevealPack(p.Capsule);
                    CapsulePlay.SetDeck(p.Capsule, CapsulePlay.AutoBuild(p.Capsule, _cardPack!), _cardPack!);
                    CapsulePlay.ToSeat(p.Capsule);
                    CapsulePlay.BeginDuel(p.Capsule, data);
                }
                _campaign.Save();
                if (sitting != null && p.Capsule.Live is string token)
                {
                    // FinishCapsuleDuel with hand-made stats, as row 9.
                    var seat = _campaign.CapsuleNextSeat();
                    var stats = Stats(bighit: 3200);
                    stats.LastHit = 900;
                    stats.ExactFinish = true;
                    var secret = acc.Find("exact-change")!;
                    var (runner, board, stats0) = (_runner, _board, _stats);
                    _runner = null;
                    _capsuleDuel = new CapsuleDuel { Opponent = seat.Opponent, LiveKey = token, Box = box!.Id, Round = sitting.Round, Pool = seat.Pool, IsGus = seat.IsGus, Title = "check" };
                    _board = new BoardState { Winner = 0 };
                    _watching = null;
                    _stats = stats;
                    _campaignScreen.Close();
                    FinishCapsuleDuel();
                    (_runner, _board, _stats) = (runner, board, stats0);
                    yield return Until(() => _campaignScreen.CapsuleShown && _campaignScreen.CapsuleRows.Any(x => x.StartsWith("result |")), 6);
                    yield return Shot("capsule-result");
                    string line = string.Join(" / ", _campaignScreen.CapsuleRows.Where(x => x.StartsWith("result |")));
                    Report(12, $"a Time Capsule win that found Exact Change ({Secrets.Found(p, secret.Id)}): its panel [{line}] names Heavy Hitter and not the secret; {_campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Secret)} Found card waits",
                        Secrets.Found(p, secret.Id) && line.Contains("Accomplished: Heavy Hitter") && !line.Contains(secret.Name) && _campaign.PendingUnlocks.Count(c => c.Kind == UnlockKind.Secret) == 1);
                    _capsuleDuel = null;
                    _campaignScreen.HideCapsule(); // (Close leaves it up, over every later screen)
                    _campaignScreen.Close();
                }
                else Report(12, $"no capsule to sit at (box {box?.Id ?? "none"}, sitting {sitting != null}, live {p.Capsule.Live})", false);
            }

            // ---- 10. The bindings: the engine's rules read the game's signatures and base codes, the shop's voice the finds ------------------
            {
                NewSave();
                _campaign.DebugReload();
                var p = _campaign.Profile!;
                p.ShopVisits = 5; // (past the first visit's own line)
                uint vera = _campaign.Unlocks.SignatureOf("vera"), hollis = _campaign.Unlocks.SignatureOf("hollis");
                Report(10, $"the signatures the finisher rule reads: Vera's {_campaign.DebugSecretSignature("vera")} (the game's {vera}), Hollis's {_campaign.DebugSecretSignature("hollis")} ({hollis})",
                    vera != 0 && hollis != 0 && _campaign.DebugSecretSignature("vera") == vera && _campaign.DebugSecretSignature("hollis") == hollis);
                var other = _cardPack!.All.First(c => c.Alias != 0 && _cardPack!.Get(c.Alias) != null);
                Report(10, $"an alternate art's base code: {other.Code} reads as {_campaign.DebugSecretBaseCode(other.Code)}, want {other.Alias}", _campaign.DebugSecretBaseCode(other.Code) == other.Alias);

                // Vera's by another art of her card when it has one, so the find needs both bindings.
                uint Art(uint code) => _cardPack!.All.FirstOrDefault(c => c.Alias == code)?.Code ?? code;
                foreach (var (id, against, code) in new[] { ("keychain", "vera", Art(vera)), ("patience-weapon", (string?)null, hollis) })
                {
                    var def = acc.All.First(d => d.Hidden && d.Id == id);
                    var stats = Stats();
                    stats.Tally.FinisherCode = code;
                    stats.Tally.Finisher = DuelTally.Finish.Effect;
                    bool before = Secrets.Found(p, id);
                    yield return Win(stats, against);
                    int seals = Seals().Count;
                    yield return Shot($"signature-{id}");
                    _scenes.Close();
                    _campaign.PendingUnlocks.Clear();
                    _campaign.TakeQueuedStory();
                    Report(10, $"{def.Name}, a win finished by {_cardPack!.Get(code)?.Name} ({code}{(code == vera || code == hollis ? "" : ", another art")}): found before {before}, after {Secrets.Found(p, id)}, {seals} seal", !before && Secrets.Found(p, id) && seals == 1);
                }

                // Every footer line the shop would say, over more visits than there are lines.
                const string hint = "Fifth time's the charm";
                bool Heard() => Enumerable.Range(0, 400).Select(_ => _campaign.Voice.Footer(p, circuits, Array.Empty<int>())?.Text ?? "").ToList().Any(t => t.Contains(hint));
                bool? told0 = _campaign.DebugSecretVoice("stubborn");
                bool heard0 = Heard();
                _campaign.DebugFindSecret("stubborn");
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                bool? told1 = _campaign.DebugSecretVoice("stubborn");
                bool heard1 = Heard();
                Report(10, $"Gus's hint \"{hint}...\": before its secret is found the shop says it {heard0} (told {told0?.ToString() ?? "nothing"}), after {heard1} (told {told1?.ToString() ?? "nothing"})",
                    told0 == false && heard0 && told1 == true && !heard1);
            }

            // ---- 13. The finisher chip: "(they had N)", and "Their <card>" ---------------------------------------------------------------------
            {
                var p = NewSave();
                uint card = _campaign.Unlocks.SignatureOf("old-gus");
                string name = _cardPack!.Get(card)?.Name ?? "";
                var said = new List<string>();
                bool right = name.Length > 0;
                string near = $"(they had {2300:N0})";
                foreach (var (what, hit, tag, found, theirs, effect, chipWant, echoWant) in new[]
                {
                    ("exact", 2300, false, false, false, false, name, ""),
                    ("200 over", 2500, false, false, false, false, $"{name} {near}", near),
                    ("300 over", 2600, false, false, false, false, $"{name} {near}", near),
                    ("301 over", 2601, false, false, false, false, name, ""),
                    ("200 over in a tag duel", 2500, true, false, false, false, name, ""),
                    ("exact by an effect", 2300, false, false, false, true, $"Burn: {name}", ""),
                    ("exact by their card", 2300, false, false, true, false, $"Their {name}", ""),
                    ("exact by their card's effect", 2300, false, false, true, true, $"Their {name}", ""),
                    ("200 over, Exact Change found", 2500, false, true, false, false, name, ""),
                })
                {
                    if (found) p.Career.Earned["exact-change"] = new AccRecord { Id = "exact-change", Times = 1, First = "2026-12-03" };
                    var stats = Stats(bighit: hit);
                    stats.LpBeforeLastHit = 2300;
                    stats.ExactFinish = hit == 2300;
                    stats.Tally.FinisherCode = card;
                    stats.Tally.FinisherTheirs = theirs;
                    stats.Tally.Finisher = effect ? DuelTally.Finish.Effect : DuelTally.Finish.Battle;
                    yield return Win(stats, tag: tag);
                    if (!found && (hit == 2500 && !tag || theirs && !effect)) yield return Shot(theirs ? "finisher-theirs" : "finisher-near");
                    string chip = _scenes.DebugFacts.FirstOrDefault(f => f.label == "FINISHER").value ?? "(no chip)", echo = _scenes.LastResults?.FinisherEcho ?? "(no results)";
                    bool ok = chip == chipWant && echo == echoWant && Secrets.Found(p, "exact-change") == found;
                    said.Add($"{what} \"{chip}\"{(ok ? "" : $" WRONG (want \"{chipWant}\", echo \"{echo}\")")}");
                    right &= ok;
                    _scenes.Close();
                    _campaign.PendingUnlocks.Clear();
                    _campaign.TakeQueuedStory();
                }
                Report(13, $"the finisher chip on their last 2,300 LP: {string.Join("; ", said)}", right);
            }

            // What the last RealWin left: the context at your decision and as settled, whether it got there, and its results' seals and cards.
            CareerDuelContext? mid = null, last = null;
            bool live = false;
            int sealsNow = 0, cardsNow = 0;

            // ---- 11 and 14. Real duels, ended as your win: the context their settle gives the Career; the turn cap finds nothing --------------
            {
                var p = NewSave();
                CampaignScenes.DebugSkipUnlockCards = false;
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                // The deck you play, grown to 60 cards by more copies of its own (owned, and legal where the duels are).
                var deck = _library.Load(p.Deck);
                foreach (var code in deck.Main.Select(c => Banlist.BaseCode(c, _cardPack!)).Distinct().ToList())
                    for (int have = p.Collection.Count(code); have < 3; have++)
                        p.Collection.Insert(new CardCopy { Code = code, Rarity = Rarity.Common, Grade = 8, Id = p.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                foreach (var code in deck.Main.Distinct().ToList())
                    while (deck.Main.Count < 60)
                    {
                        deck.Main.Add(code);
                        if (_campaign.Problems(deck, 0).Count == 0) continue;
                        deck.Main.Remove(code);
                        break;
                    }
                _library.Save(deck);
                p.Career.Earned["first-page"] = new AccRecord { Id = "first-page", Times = 1, First = "2026-12-03" };
                p.Wins["goat-control"] = 1;
                p.TagPartner = "goat-control";
                _campaign.Save();
                var main = deck.Main.Select(c => Banlist.BaseCode(c, _cardPack!)).OrderBy(c => c).ToList();
                bool Mine(CareerDuelContext c) => c.MainDeck.OrderBy(x => x).SequenceEqual(main);
                string Told(CareerDuelContext? c) => c == null ? "none" : $"{c.Mode} {c.End} vs \"{c.Opponent}\"{(c.Tag ? $" tag with \"{c.Partner}\"" : "")}, {c.MainDeck.Count} cards";
                bool Is(CareerDuelContext? c, CareerMode mode, string opponent, bool tag, string partner) => c != null && c.Mode == mode && c.Opponent == opponent && c.Tag == tag && c.Partner == partner && Mine(c);

                string rival = circuits.All[0].Matches[matchAt].Character.Id;
                yield return RealWin(() => { _campaignScreen.Open(); _campaignScreen.DebugTryDuel(0, matchAt); }, 0, "real-circuit");
                Report(11, $"a real circuit duel (live {live}) with your {main.Count}-card deck: at your decision {Told(mid)}; settled {Told(last)}",
                    live && main.Count == 60 && Is(mid, CareerMode.Circuit, rival, false, "") && Is(last, CareerMode.Circuit, rival, false, "") && last!.Winner == 0 && last.End == DuelEnd.Natural);

                var ines = _campaign.Guests.All.First(g => g.Character.Id == "ines");
                // ("repeat" shows old finds after any duel that finds nothing, this one too: that rule is row 3's, so it rests here.)
                if (mutant == "repeat") CampaignState.DebugSecretsMutant = "";
                yield return RealWin(() => { _campaignScreen.Close(); GuestVersus(ines, false); }, mutant == "turncap" ? (byte)0 : DuelRunner.ReasonTurnCap, "real-turn-cap");
                Report(14, $"a real guest duel won at the turn cap (live {live}; {Told(last)}, winner {last?.Winner}), Sixty Cards met but for the end: found {Secrets.Found(p, "sixty-cards")}, {sealsNow} seals, {cardsNow} Found cards",
                    live && last != null && last.Winner == 0 && last.End == DuelEnd.TurnCap && last.Opponent == "ines" && last.MainDeck.Count == 60 && !Secrets.Found(p, "sixty-cards") && sealsNow == 0 && cardsNow == 0);
                CampaignState.DebugSecretsMutant = mutant;
                p.Career.Earned.Remove("sixty-cards"); // (the mutant's find is not the next row's)

                yield return RealWin(() => GuestVersus(ines, false), 0, "real-guest", () => { if (mutant == "context") _recording!.Decks[0].Main.RemoveAt(0); });
                Report(11, $"a real guest duel (live {live}): settled {Told(last)}; Sixty Cards found {Secrets.Found(p, "sixty-cards")}, {sealsNow} seal, {cardsNow} Found card",
                    live && Is(last, CareerMode.Guest, "ines", false, "") && last!.End == DuelEnd.Natural && Secrets.Found(p, "sixty-cards") && sealsNow == 1 && cardsNow == 1);
                if (!Secrets.Found(p, "sixty-cards")) p.Career.Earned["sixty-cards"] = new AccRecord { Id = "sixty-cards", Times = 1, First = "2026-12-03" };

                p.MatchWins[GuestList.Key(ines, true)] = 1; // (the tag duel's milestone)
                yield return RealWin(() => GuestVersus(ines, true), 0, "real-guest-tag");
                Report(11, $"a real guest tag duel (live {live}): settled {Told(last)}; The Last Line found {Secrets.Found(p, "last-line")}, {sealsNow} seal, {cardsNow} Found card",
                    live && Is(last, CareerMode.Guest, "ines", true, "goat-control") && last!.End == DuelEnd.Natural && Secrets.Found(p, "last-line") && sealsNow == 1 && cardsNow == 1);

                // The first Tag Cup's first match, everything before it won.
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++) p.MatchWins[Profile.MatchKey(c, m)] = 1;
                foreach (var m in circuits.All.SelectMany(c => c.Matches)) p.Wins[m.Character.Id] = 1;
                _campaign.Save();
                string partnerShown = "", screenSaid = "";
                var (lead, _) = circuits.TagCups[0].Matches[0];
                CampaignState.WeekdayOverride = 4; // (an unwon Tag Night match starts on Fridays only)
                try
                {
                    _scenes.Close();
                    _campaignScreen.Open();
                    _campaignScreen.DebugShowTagCup(0);
                    yield return new WaitForSecondsRealtime(0.3f);
                    partnerShown = _campaignScreen.DebugPickPartner("goat-control").partner;
                    yield return RealWin(() => screenSaid = Plain(_campaignScreen.DebugTryTagDuel(0, 0) ?? ""), 0, "real-tag");
                }
                finally { CampaignState.WeekdayOverride = null; }
                Report(11, $"a real tag cup duel (live {live}, partner shown \"{partnerShown}\"{(screenSaid.Length > 0 ? $", the screen said \"{screenSaid}\"" : "")}): at your decision {Told(mid)}; settled {Told(last)}",
                    live && Is(mid, CareerMode.Tag, lead.Character.Id, true, "goat-control") && Is(last, CareerMode.Tag, lead.Character.Id, true, "goat-control") && last!.Winner == 0 && last.End == DuelEnd.Natural);
                _scenes.Close();
                _paused = true;
                UpdateControls();
            }

            // ---- 15. The Scorebook's filter: each label counts the rows it lists; an unfound secret is in none -------------------------------
            {
                var p = NewSave();
                var open = acc.All.Where(d => !d.Hidden && (d.Scope == AccScope.Duel || d.Scope == AccScope.Career)).ToList();
                string first = open.First(d => d.Scope == AccScope.Duel).Id;
                var read = new List<string>();
                bool right = true;
                foreach (var finds in new[] { new string[0], new[] { "exact-change", "last-line" }, all.Select(d => d.Id).ToArray() })
                {
                    foreach (var id in finds.Append(first)) p.Career.Earned[id] = new AccRecord { Id = id, Times = 1, First = "2026-12-03" };
                    _scorebook.Open(ScorebookScreen.TabList);
                    yield return Frames(3);
                    var rows = new Dictionary<ScorebookScreen.Filter, int>();
                    foreach (var f in new[] { ScorebookScreen.Filter.Earned, ScorebookScreen.Filter.NotYet, ScorebookScreen.Filter.All })
                    {
                        _scorebook.DebugSetFilter(f);
                        yield return Frames(2);
                        rows[f] = _scorebook.DebugRowIds.Count;
                        if (f == ScorebookScreen.Filter.Earned && finds.Length == 2) yield return Shot("filter-earned");
                    }
                    var labels = _scorebook.GetComponentsInChildren<Text>(false).Select(t => Plain(t.text)).Where(t => Regex.IsMatch(t, @"^(All|Earned|Not yet) \(\d+\)$")).ToList();
                    var want = new[] { $"All ({rows[ScorebookScreen.Filter.All]})", $"Earned ({rows[ScorebookScreen.Filter.Earned]})", $"Not yet ({rows[ScorebookScreen.Filter.NotYet]})" };
                    // Apart from the rows themselves: the listed entries, and the finds; the unfound in no number.
                    bool ok = labels.SequenceEqual(want) && rows[ScorebookScreen.Filter.All] == open.Count + finds.Length && rows[ScorebookScreen.Filter.Earned] == 1 + finds.Length
                              && rows[ScorebookScreen.Filter.NotYet] == open.Count - 1;
                    read.Add($"{finds.Length} found of {all.Count}: [{string.Join(", ", labels)}]{(ok ? "" : $" WRONG (rows {string.Join(", ", want)})")}");
                    right &= ok;
                    _scorebook.Close();
                }
                Report(15, $"the filter's labels, one listed entry earned: {string.Join("; ", read)}", right);
            }

            // ---- 16. Real duels: a circuit's last match, their deck (a tag duel's lead), and the toss or a series' game answered "second" ------
            {
                var p = NewSave();
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                int final = circuits.All[0].Matches.Count - 1;
                for (int m = 0; m < final; m++) p.MatchWins[Profile.MatchKey(0, m)] = 1;
                _campaign.Save();
                List<uint> Theirs(int m) => _library.Load(circuits.Opponent(p, 0, m).Deck).Main.Select(c => Banlist.BaseCode(c, _cardPack!)).OrderBy(c => c).ToList();
                foreach (var (what, match, toss, kind, boss, chose) in new[]
                {
                    ("the last match, the toss won and answered second", final, "Go second", TossKind.Won, true, true),
                    ("the next duel, an earlier match with no toss", matchAt, "", TossKind.None, false, false),
                    ("an earlier match, the toss won and answered first", matchAt, "Go first", TossKind.Won, false, false),
                    ("an earlier match, the toss lost", matchAt, "Continue", TossKind.Lost, false, false),
                    ("the last match, First Light answered second", final, "Go second", TossKind.FirstLight, true, false),
                })
                {
                    if (kind == TossKind.FirstLight && _campaign.Calendar is GameCalendar cal)
                    {
                        // A morning past the save's first day, its First Light unused (as -firstlightcheck sets it).
                        var st = cal.State;
                        st.FirstDay = false;
                        st.Day = st.SeenDay = 3;
                        st.Spent = st.DuelsToday = 0;
                        st.Events.Clear();
                        st.FirstLightDay = -1;
                        _campaign.Save();
                    }
                    yield return RealWin(() => { _campaignScreen.Open(); _campaignScreen.DebugTryDuel(0, match); }, 0, $"r2-{kind}-{(toss.Length > 0 ? toss.Replace(' ', '-') : "none")}", toss: toss);
                    var theirs = Theirs(match);
                    bool deck = last != null && theirs.Count >= 40 && last.TheirMain.OrderBy(c => c).SequenceEqual(theirs);
                    Report(16, $"{what} (live {live}, toss {LastTossKind}): last match {last?.Boss}, their main deck {last?.TheirMain.Count} cards, the one in their list {deck}, chose second {last?.ChoseSecond}",
                        live && last != null && last.Mode == CareerMode.Circuit && LastTossKind == kind && last.Boss == boss && deck && last.ChoseSecond == chose);
                }

                // A tag duel: the lead's deck is theirs (never the partner's), and even a cup's last match is no boss.
                p = NewSave();
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                for (int c = 0; c < circuits.All.Count; c++)
                    for (int m = 0; m < circuits.All[c].Matches.Count; m++) p.MatchWins[Profile.MatchKey(c, m)] = 1;
                foreach (var m in circuits.All.SelectMany(c => c.Matches)) p.Wins[m.Character.Id] = 1;
                p.Wins["goat-control"] = 1;
                int lastTag = circuits.TagCups[0].Matches.Count - 1;
                for (int m = 0; m < lastTag; m++) p.MatchWins[Circuits.TagKey(0, m)] = 1;
                _campaign.Save();
                List<uint> Listed(string deck) => _library.Load(deck).Main.Select(c => Banlist.BaseCode(c, _cardPack!)).OrderBy(c => c).ToList();
                var (tagLead, tagSecond) = circuits.TagOpponents(p, 0, lastTag);
                string tagSaid = "";
                CampaignState.WeekdayOverride = 4; // (as row 11)
                try
                {
                    _scenes.Close();
                    _campaignScreen.Open();
                    _campaignScreen.DebugShowTagCup(0);
                    yield return new WaitForSecondsRealtime(0.3f);
                    _campaignScreen.DebugPickPartner("goat-control");
                    yield return RealWin(() => tagSaid = Plain(_campaignScreen.DebugTryTagDuel(0, lastTag) ?? ""), 0, "r2-tag");
                }
                finally { CampaignState.WeekdayOverride = null; }
                {
                    var theirs = last?.TheirMain.OrderBy(c => c).ToList() ?? new List<uint>();
                    bool leads = theirs.Count >= 40 && theirs.SequenceEqual(Listed(tagLead.Deck)), seconds = theirs.SequenceEqual(Listed(tagSecond.Deck));
                    Report(16, $"a tag cup's last match (live {live}{(tagSaid.Length > 0 ? $", the screen said \"{tagSaid}\"" : "")}): last match {last?.Boss}, their main deck {theirs.Count} cards, the lead's {leads}, the partner's {seconds}",
                        live && last != null && last.Mode == CareerMode.Tag && last.Tag && last.Opponent == tagLead.Character.Id && !last.Boss && leads && !seconds);
                }

                // A best of three's second game, the first one lost: no coin, you choose, and second is a choice too. The Midnight Open's
                // final: its rounds before are recorded as won (as -alleycheck does); games 1 and 2 are real, through the versus screen.
                p = NewSave();
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                p.AlleyOpen = true;
                foreach (var t in _campaign.AlleyData.Tables) p.AlleyTables[t.Id] = new AlleyTableState { Cleared = true };
                p.Earn(Ledger.Debug, 50_000);
                var alleyDeck = Loaners.Adjust(_library.Load(p.Deck), _campaign.AlleyRules.List!, _cardPack!).Deck;
                alleyDeck.Side.Clear();
                alleyDeck.Name = "Secrets Check Alley";
                alleyDeck.Campaign = true;
                alleyDeck.Notes.Remove("loaner");
                foreach (var g in alleyDeck.Main.Concat(alleyDeck.Extra).GroupBy(c => Banlist.BaseCode(c, _cardPack!)))
                    for (int k = p.Collection.Count(g.Key); k < g.Count(); k++)
                        p.Collection.Insert(new CardCopy { Code = g.Key, Rarity = Rarity.Common, Grade = 8, Id = p.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                _library.Save(alleyDeck);
                p.Deck = alleyDeck.Name;
                var open = _campaign.AlleyContext is AlleyContext actx ? Brackets.EnterAlley(p, _campaign.AlleyData, Brackets.MidnightKind, actx, p.Deck) : null;
                while (open != null && open.YourMatch() >= 0 && open.YourMatch() != open.Final) Brackets.RecordYours(p, _campaign.Library, open, 0, false, _campaign.Matchups);
                _campaign.Save();
                bool atFinal = open != null && open.YourMatch() == open.Final && open.FinalBestOf == 3;
                Action? next = null;
                bool lostFirst = false;
                // ("repeat" shows old finds after game 1's loss, between "Game 2" and its versus screen: row 3's rule, so it rests here too.)
                if (mutant == "repeat") CampaignState.DebugSecretsMutant = "";
                if (atFinal)
                {
                    yield return RealWin(() => ShowBracketVersus(), 0, "r2-final-game1", lose: true);
                    lostFirst = live && last != null && last.Mode == CareerMode.Bracket && last.Winner == 1 && !last.ChoseSecond && open!.FinalGamesA + open.FinalGamesB == 1;
                    if (_scenes.Buttons.TryGetValue("Game 2", out var game2)) next = game2;
                }
                if (next != null) yield return RealWin(next, 0, "r2-final-game2", toss: "Go second");
                Report(16, $"the Midnight Open's final (reached {atFinal}), game 1 lost {lostFirst}, game 2 from its results {next != null} (live {live}, toss {LastTossKind}): last match {last?.Boss}, chose second {last?.ChoseSecond}",
                    atFinal && lostFirst && next != null && live && last != null && last.Mode == CareerMode.Bracket && last.Winner == 0 && LastTossKind == TossKind.Series && !last.Boss
                    && last.TheirMain.Count >= 40 && last.ChoseSecond);
                CampaignState.DebugSecretsMutant = mutant;
                TakeLook(Palette.Classic, Place.MainStreet);
                _scenes.Close();
                _library.Delete(alleyDeck.Name);
                _paused = true;
                UpdateControls();
            }

            // ---- 17. The decks sold ready to play, on a loaded save; Out of the Box in a real Locals; Mika's hint -----------------------------
            {
                NewSave();
                _campaign.DebugReload();
                var p = _campaign.Profile!;
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                var facts = _campaign.Career.Facts;
                var mine = Secrets.StartersOf(p, facts).Select(x => x.Name).ToList();
                Report(17, $"the engine reads {facts.Starters().Count} starters and {facts.BoxMains().Count} box decks; this save's starter: [{string.Join(", ", mine)}]",
                    facts.Starters().Count == 7 && facts.BoxMains().Count == 15 && mine.Contains(CampaignState.Starters[1].Deck));

                // Mika's lines at the Brawl's quarter-final, more of them than there are.
                const string hint = "straight out of the box";
                bool Heard() => Enumerable.Range(0, 60).Select(_ => _campaign.AlleyLine("stream:brawl:quarter-final", "Check")?.text ?? "").ToList().Any(t => t.Contains(hint));
                bool? told0 = _campaign.DebugAlleySecretVoice("out-of-the-box");
                bool heard0 = Heard();

                // A structure deck as sold, owned, in the first Locals that lets it in.
                var lib = _campaign.Library;
                p.LibraryOpen = true;
                for (int c = 0; c < lib.Cups.Count; c++)
                    for (int m = 0; m < lib.Cups[c].Matches.Count; m++) p.LibraryWins[lib.Key(c, m)] = 1;
                string sold = "";
                int cup = -1;
                foreach (var name in _library.StructureNames)
                {
                    var box = _library.Load(name);
                    box.Name = "Secrets Check Box";
                    box.Campaign = true;
                    foreach (var g in box.Main.Concat(box.Extra).Concat(box.Side).GroupBy(c => Banlist.BaseCode(c, _cardPack!)))
                        for (int have = p.Collection.Count(g.Key); have < g.Count(); have++)
                            p.Collection.Insert(new CardCopy { Code = g.Key, Rarity = Rarity.Common, Grade = 8, Id = p.Collection.NextId++, Source = CopySource.Pack, Paid = 10 });
                    _library.Save(box);
                    cup = Enumerable.Range(0, lib.Cups.Count).Where(c => OwnDeckProblems(box.Name, _campaign.CupRules(c)).Count == 0).DefaultIfEmpty(-1).First();
                    if (cup < 0) continue;
                    (sold, p.Deck) = (name, box.Name);
                    break;
                }
                p.Earn(Ledger.Debug, Brackets.LocalsEntry);
                var bracket = cup < 0 ? null : Brackets.EnterLocals(p, lib, cup, _campaign.Ratings, p.Deck);
                _campaign.Save();
                bool before = Secrets.Found(p, "out-of-the-box");
                yield return RealWin(() => { _campaignScreen.Close(); ShowBracketVersus(); }, 0, "r2-locals");
                Report(17, $"a real Locals duel (cup {cup}, entered {bracket != null}, live {live}) with \"{sold}\" as sold: settled {last?.Mode} \"{last?.DeckName}\"; Out of the Box found before {before}, after {Secrets.Found(p, "out-of-the-box")}, {sealsNow} seal",
                    live && last?.Mode == CareerMode.Locals && last.Winner == 0 && !before && Secrets.Found(p, "out-of-the-box") && sealsNow == 1);
                if (!Secrets.Found(p, "out-of-the-box")) p.Career.Earned["out-of-the-box"] = new AccRecord { Id = "out-of-the-box", Times = 1, First = "2026-12-30" };
                bool? told1 = _campaign.DebugAlleySecretVoice("out-of-the-box");
                bool heard1 = Heard();
                Report(17, $"Mika's hint \"...{hint}\": before the find she says it {heard0} (told {told0?.ToString() ?? "nothing"}), after {heard1} (told {told1?.ToString() ?? "nothing"})",
                    told0 == false && heard0 && told1 == true && !heard1);
                _scenes.Close();
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                _paused = true;
                UpdateControls();
            }

            // ---- 18. The Concede dialog's line; the 15th loss played out, found on a losing screen --------------------------------------------
            {
                var p = NewSave();
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                _campaign.Save();
                CampaignScenes.DebugSkipUnlockCards = false;
                const string gus = "Gus: Nobody takes a card for losing. Some folks play every one out anyway.";
                var over = new List<string>();
                string note = "(not asked)";
                bool asked = false;
                IEnumerator Ask()
                {
                    _view.OpenConcede();
                    yield return Frames(3);
                    (asked, note) = (_view.ConcedeOpen, _view.DebugConcedeNote);
                }
                IEnumerator AskOnce(string name)
                {
                    yield return Ask();
                    yield return Shot(name);
                    _view.CloseConcede();
                    yield return Frames(2);
                }
                // Free Duel, you against a character: no Career, no line.
                _pickCharacter[0] = -1;
                if (_pickCharacter[1] < 0) _pickCharacter[1] = 0;
                _scenes.Close();
                _campaignScreen.Close();
                _paused = false;
                UpdateControls();
                ShowFreeDuel();
                yield return Frames(3);
                _autoToss = true;
                if (_scenes.Buttons.TryGetValue("Duel!", out var start)) start();
                yield return Until(() => _runner != null && !_runner.IsFinished && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null, 120);
                yield return AskOnce("concede-free");
                Report(18, $"in Free Duel the dialog opens ({asked}) with \"{note}\"", asked && note.Length == 0);
                if (_runner != null && !_runner.IsFinished) ConcedeDuel();
                yield return Until(() => _announcedResult, 20);

                p.Career.Totals["sinceconcede"] = 14;
                IEnumerator Sizes()
                {
                    var notes = new List<string>();
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080), (3840, 2160) })
                    {
                        Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                        yield return Ask();
                        notes.Add(asked ? note : "(no dialog)");
                        yield return Shot($"concede-{h}");
                        var dialog = GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "ConcedeDialog");
                        Fits(over, $"{h} dialog", dialog);
                        // The line between the words above and the buttons below, by their boxes.
                        var line = dialog == null ? null : dialog.GetComponentsInChildren<Text>(false).FirstOrDefault(t => t.text == gus);
                        if (line != null)
                            foreach (var other in dialog!.GetComponentsInChildren<RectTransform>(false).Where(t => t.name == "Body" || t.GetComponent<Button>() != null && t.GetComponentInChildren<Text>() != null))
                                if (SecretsRect(other).Overlaps(LettersRect(line))) over.Add($"{h}: the line touches {other.name}");
                        _view.CloseConcede();
                        yield return Frames(2);
                    }
                    Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    Report(18, $"in a campaign duel, at three window sizes: [{string.Join(" | ", notes.Distinct())}]; over: [{string.Join("; ", over.Take(6))}]", notes.Count == 3 && notes.All(n => n == gus) && over.Count == 0);
                }
                yield return RealWin(() => { _campaignScreen.Open(); _campaignScreen.DebugTryDuel(0, matchAt); }, 0, "r2-loss", during: Sizes, lose: true);
                string badges = Badges();
                Report(18, $"the 15th loss played out (live {live}, winner {last?.Winner}, {last?.End}): found {Secrets.Found(p, "plays-it-out")}, {sealsNow} seal on a losing screen (\"{_scenes.LastResults?.Headline}\"), badges [{badges}]",
                    live && last is { Winner: 1, End: DuelEnd.Natural } && _scenes.LastResults is { Won: false } && Secrets.Found(p, "plays-it-out") && sealsNow == 1 && SealTip() && !badges.Contains("Plays It Out"));
                yield return ToSecretCard();
                yield return Shot("r2-loss-card");
                var card = SecretShown();
                Report(18, $"after Continue, the card {CardWords(card)}", card != null && card.Title == "Found: Plays It Out");
                yield return Onward();

                if (!Secrets.Found(p, "plays-it-out")) p.Career.Earned["plays-it-out"] = new AccRecord { Id = "plays-it-out", Times = 1, First = "2026-12-30" };
                yield return RealWin(() => { _campaignScreen.Open(); _campaignScreen.DebugTryDuel(0, matchAt); }, 0, "r2-after-found", during: () => AskOnce("concede-found"));
                Report(18, $"once it's found, the dialog (open {asked}, live {live}) says \"{note}\"", live && asked && note.Length == 0);
                _scenes.Close();
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                _paused = true;
                UpdateControls();
            }

            // ---- 19. Save's tooltip: five wins in a row with one unchanged deck ---------------------------------------------------------------
            {
                var p = NewSave();
                const string gus = "Gus: Some decks don't need fixing.";
                string run = CareerStats.DeckRunKey(CareerStats.Hash(_library.Load(p.Deck).Main.Select(c => Banlist.BaseCode(c, _cardPack!))));
                string Tip() => Plain(_editor.DebugBarLook("save")?.tipBody ?? "(no tooltip)");
                var tips = new List<string>();
                IEnumerator OpenAt(int wins)
                {
                    p.Career.Totals[run] = wins;
                    _editor.Open(p.Deck, EditorCollection(p.Deck), (string?)null);
                    yield return Frames(4);
                    tips.Add(Tip());
                }
                yield return OpenAt(4);
                _editor.Close();
                yield return OpenAt(5);
                yield return Shot("editor-five-wins");
                _editor.DebugRemoveFirstMain();
                yield return Frames(4);
                tips.Add(Tip());
                _editor.Close();
                p.Career.Earned["whisperer"] = new AccRecord { Id = "whisperer", Times = 1, First = "2026-12-30" };
                yield return OpenAt(5);
                _editor.Close();
                yield return Frames(2);
                var said = tips.Select(t => t.Split('\n').Last() == gus).ToList();
                Report(19, $"\"{gus}\" last in Save's tooltip: at 4 wins {said[0]}, at 5 {said[1]}, after a card is taken out {said[2]}, once found {said[3]} (the four: [{string.Join(" | ", tips.Select(t => t.Replace("\n", " / ")))}])",
                    said.SequenceEqual(new[] { false, true, false, false }) && tips.All(t => t.StartsWith("Save this deck")) && tips.Count(t => t.Contains("Gus:")) == 1);
            }

            // ---- 20. The Grading Desk hands back a 10 ------------------------------------------------------------------------------------------
            {
                var p = NewSave();
                uint code = _library.Load(p.Deck).Main[0];
                CardCopy Slab(int grade)
                {
                    var made = new CardCopy { Code = code, Rarity = Rarity.Common, Grade = 8, Slab = grade, Floor = grade, Seed = (uint)(60 + grade), Id = p.Collection.NextId++, Source = CopySource.Shop, Paid = 100 };
                    p.Collection.Insert(made);
                    return made;
                }
                var (ten, nine) = (Slab(10), Slab(9));
                _campaign.CheckStamps(); // (the stamps these copies give, so none adds its clause below)
                _campaign.Save();
                var over = new List<string>();
                var words = new List<string>();
                IEnumerator Back(CardCopy copy, bool due, string shot)
                {
                    _gradingDesk.DebugShow(0);
                    yield return Frames(2);
                    if (due) _gradingDesk.DebugRevealDue(copy);
                    else _gradingDesk.DebugReveal(copy);
                    yield return Until(() => _gradingDesk.DebugRevealButton, 12);
                    yield return Frames(2);
                    words.Add(_gradingDesk.DebugStatusText);
                    Fits(over, shot, _gradingDesk.DebugStatusLine.transform);
                    yield return Shot(shot);
                    _gradingDesk.DebugFinishReveal();
                    yield return Until(() => !_gradingDesk.DebugRevealing, 3);
                    yield return Frames(2);
                }
                foreach (var (w, h) in new[] { (3840, 2160), (1280, 720) })
                {
                    Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Back(ten, false, $"desk-ten-{h}");
                    yield return Shot($"desk-ten-after-{h}");
                }
                yield return Back(nine, false, "desk-nine");
                yield return Back(ten, true, "desk-ten-due");
                p.Career.Earned["gem-finish"] = new AccRecord { Id = "gem-finish", Times = 1, First = "2026-12-30" };
                yield return Back(ten, false, "desk-ten-found");
                _gradingDesk.Close();
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
                Report(20, $"a 10 comes back: \"{words[0]}\"; a 9: \"{words[2]}\"; a 10 the notebook called: \"{words[3]}\"; a 10 with Gem Finish found: \"{words[4]}\"; over: [{string.Join("; ", over)}]",
                    words[0] == "Odile: A ten that only sits in the binder never sees a table." && words[1] == words[0] && words[2] == "Odile: Mint. A clean card."
                    && words[3] == "Odile: Gem Mint. My notebook said this one was due." && words[4] == "Odile: Gem Mint. I don't say that often." && over.Count == 0);
            }

            // ---- 21. The Locker's Backs ---------------------------------------------------------------------------------------------------------
            {
                var p = NewSave();
                foreach (var lesson in ChainLessons.All) p.Seen.Add(lesson.SeenKey);
                p.LibraryOpen = true; // (the Road's stand; the Locker's Mats)
                _campaign.Save();
                Screen.SetResolution(TourW(1280, 720), TourH(1280, 720), FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
                var over = new List<string>();
                _campaignScreen.Open();
                _campaignScreen.DebugOpenLocker();
                var backs = _campaignScreen.DebugLockerBacks();
                yield return Frames(2);
                yield return Shot("locker-no-backs");
                string tabs0 = string.Join(", ", _campaignScreen.DebugLockerTabs);
                Report(21, $"with no back owned the Locker's tabs are [{tabs0}], asked for its backs: [{string.Join(", ", backs.Select(b => b.text))}]", !_campaignScreen.DebugLockerTabs.Contains("Backs") && backs.Count == 0);
                _campaignScreen.DebugCloseLocker();

                bool found = _campaign.DebugFindSecret("still-starts") != null;
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                p.Career.Earned["one-to-spare"] = new AccRecord { Id = "one-to-spare", Times = 1, First = "2026-12-30" }; // (a title: all four tabs)
                _campaignScreen.Open();
                _campaignScreen.DebugOpenLocker();
                backs = _campaignScreen.DebugLockerBacks();
                yield return Frames(3);
                yield return Shot("locker-backs");
                string tabs1 = string.Join(", ", _campaignScreen.DebugLockerTabs);
                Report(21, $"Still Starts found ({found}): tabs [{tabs1}], the backs [{string.Join(", ", backs.Select(b => b.text + (b.worn ? " (worn)" : "")))}]",
                    found && _campaignScreen.DebugLockerTabs.Count(t => t == "Backs") == 1 && backs.SequenceEqual(new[] { ("None", true), ("Machine Oil", false) }) && !Shows("Dented Armor"));
                _campaignScreen.DebugWearBack("Machine Oil");
                backs = _campaignScreen.DebugLockerBacks();
                yield return Frames(3);
                yield return Shot("locker-back-worn");
                foreach (var t in GetComponentsInChildren<Text>(false).Where(t => Under(t.transform, "BackTile")).ToList()) Fits(over, "a back's tile", t.transform);
                var saved = Profile.Load(_campaign.SavePath);
                Report(21, $"a click wears it: [{string.Join(", ", backs.Select(b => b.text + (b.worn ? " (worn)" : "")))}], on the save \"{saved?.Road.Equipped.GetValueOrDefault("back")}\"; over: [{string.Join("; ", over)}]",
                    backs.Contains(("Machine Oil", true)) && backs.Count(b => b.worn) == 1 && saved?.Road.Equipped.GetValueOrDefault("back") == "machine-oil" && over.Count == 0);
                _campaignScreen.DebugCloseLocker();

                _campaignScreen.OpenRoad();
                yield return Frames(3);
                _campaignScreen.DebugStandKind("back");
                yield return Frames(3);
                yield return Shot("stand-nine-backs");
                string stand = GetComponentsInChildren<Text>(false).Select(t => Plain(t.text)).FirstOrDefault(t => t.StartsWith("Card backs (")) ?? "(no button)";
                Report(21, $"the Road's stand says \"{stand}\", Dented Armor there {Shows("Dented Armor")}", stand == "Card backs (1/9)" && Shows("Machine Oil") && !Shows("Dented Armor"));
                _campaignScreen.HideRoad();

                // In a duel your face-down cards are drawn with it, and theirs aren't.
                int yours = 0;
                IEnumerator Count()
                {
                    var look = Souvenirs.Catalogue(_campaign.Road, p.Road).First(x => x.Id == "machine-oil").Look;
                    var oil = RoadArt.BackTexture("machine-oil", look);
                    yield return Frames(3);
                    yours = _view.GetComponentsInChildren<RawImage>(false).Count(x => x.texture == oil);
                }
                yield return RealWin(() => { _campaignScreen.Open(); _campaignScreen.DebugTryDuel(0, matchAt); }, 0, "r2-back-worn", during: Count);
                Report(21, $"in a real duel (live {live}) {yours} cards on the board wear it", live && yours > 0);
                _scenes.Close();
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                _paused = true;
                UpdateControls();

                // Another save, the Backs tab the last one open: it opens on Posters.
                NewSave();
                _campaignScreen.Open();
                _campaignScreen.DebugOpenLocker();
                yield return Frames(2);
                Report(21, $"on a save without it the Locker opens on tab {_campaignScreen.DebugLockerTab}, Posters 0 (tabs [{string.Join(", ", _campaignScreen.DebugLockerTabs)}])",
                    !_campaignScreen.DebugLockerTabs.Contains("Backs") && _campaignScreen.DebugLockerTab == 0);
                _campaignScreen.DebugCloseLocker();
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
            }

            // ---- 22. Kit's list in the Recipe Book ------------------------------------------------------------------------------------------------
            {
                var p = NewSave();
                const string kit = "kit|kit-swordsoul";
                DebugSetDp(p, 100_000);
                _campaignScreen.Close();
                string loaner = Loaners.NameFor("kit-swordsoul");
                bool lent0 = _campaign.LoanerDecks().Contains(loaner);
                _recipeBook.Open();
                _recipeBook.DebugSetOrder(RecipeOrder.Newest); // (kept for the next opening; read there before a redraw, which counts it as seen)
                bool listed0 = _recipeBook.DebugRecipes.Any(x => x.Key == kit) || _recipeBook.DebugGroups.Any(g => g.StartsWith("GIFTS"));
                _recipeBook.Close();
                bool found = _campaign.DebugFindSecret("kits-binder") != null;
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                Screen.SetResolution(TourW(1280, 720), TourH(1280, 720), FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);
                var crashed = new List<string>();
                void Safely(string what, Action act)
                {
                    try { act(); }
                    catch (Exception ex) { crashed.Add($"{what}: {ex.GetType().Name} {ex.Message}"); }
                }
                Safely("open", () => _recipeBook.Open());
                string? group0 = _recipeBook.DebugGroupOf(kit);
                var groups = new List<string>();
                string pack = "", from = "";
                foreach (var order in new[] { RecipeOrder.Newest, RecipeOrder.Strongest, RecipeOrder.Circuit })
                {
                    Safely($"{order}", () => _recipeBook.DebugSetOrder(order));
                    Safely($"{order}, Kit's", () => _recipeBook.DebugSelectKey(kit));
                    yield return Frames(3);
                    groups.Add($"{order} \"{_recipeBook.DebugGroupOf(kit)}\"");
                    if (order != RecipeOrder.Circuit) continue;
                    yield return Shot("recipe-gift");
                    var words = GetComponentsInChildren<Text>(false).Where(t => Under(t.transform, "RecipeBookCanvas")).Select(t => Plain(t.text)).ToList();
                    pack = words.FirstOrDefault(t => t.Contains("ecipe pack") && t.Contains("DP")) ?? "(no pack button)";
                    from = words.FirstOrDefault(t => t.Contains("A gift from Kit")) ?? "(not said)";
                }
                int last22 = _recipeBook.DebugGroups.Count - 1;
                int cost = 0;
                Safely("a pack", () => cost = _recipeBook.DebugRecipePack());
                yield return Frames(2);
                Report(22, $"The Bottom of the Binder found ({found}; in the book before {listed0}): Kit's list under \"{group0}\", then {string.Join(", ", groups)}; \"{from}\"; crashes [{string.Join("; ", crashed)}]",
                    found && !listed0 && group0 == "NEW" && groups.Last() == "Circuit \"GIFTS\"" && _recipeBook.DebugGroups[last22] == $"GIFTS: {kit}" && from.Contains("A gift from Kit") && crashed.Count == 0);
                Report(22, $"its pack button \"{pack.Replace("\n", " / ")}\"; a pack bought cost {cost:N0}", pack.Contains("2,500") && cost == 2500);
                _recipeBook.Close();
                Report(22, $"among the loaners before {lent0}, after {_campaign.LoanerDecks().Contains(loaner)}", !lent0 && _campaign.LoanerDecks().Contains(loaner));
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.2f);

                // "Watch Kit play it": its circuit is none (-1), so the lesson's opponent is the fallback's.
                _recipeBook.Open();
                _recipeBook.DebugSelectKey(kit);
                yield return Frames(2);
                var timing = new LessonTiming();
                bool asked = false;
                _paused = false;
                yield return TimeLesson(() => Safely("watch", () => asked = _recipeBook.DebugWatch("kit-swordsoul")), timing, 180);
                yield return Frames(3);
                yield return Shot("recipe-gift-lesson");
                Report(22, $"its lesson: asked {asked}, on screen {timing.Done} at turn {_board.Turn} (\"{_lessonTitle}\"); crashes [{string.Join("; ", crashed)}]", timing.Done && _lessonReplay != null && _lessonTitle == "Kit's Swordsouls" && crashed.Count == 0);
                if (_lessonReplay != null) EndLesson();
                _recipeBook.Close();
                _campaignScreen.Close();
                _paused = true;
                UpdateControls();
            }

            // ---- 23. The words for a back and a recipe ----------------------------------------------------------------------------------------------
            {
                var p = NewSave();
                var read = new List<string>();
                bool right = true;
                foreach (var (id, gave, word) in new[] { ("still-starts", "A card back for your deck", "Card back"), ("no-retreat", "A card back for your deck", "Card back"), ("kits-binder", "Kit's deck list", "Recipe") })
                {
                    p.Career.Earned[id] = new AccRecord { Id = id, Times = 1, First = "2026-12-30" };
                    var card = _campaign.SecretCard(MadeFinds(id));
                    if (card != null) _scenes.ShowUnlockCards(new List<UnlockCard> { card }, () => { });
                    yield return Frames(2);
                    yield return Until(() => !_scenes.DebugCardEntering, 2);
                    bool onCard = GetComponentsInChildren<Text>(false).Any(t => Under(t.transform, "UnlockCard") && Plain(t.text).Contains(gave));
                    yield return Shot($"card-{id}");
                    for (int guard = 0; guard < 5 && _scenes.UnlockShowing; guard++) { _scenes.DebugSkipAll(); yield return Frames(2); }
                    _scenes.Close();
                    _scorebook.Open(ScorebookScreen.TabList, id);
                    yield return Frames(3);
                    var row = _scorebook.GetComponentsInChildren<TipOnHover>(false).FirstOrDefault(t => t.name == "SecretRow" && t.Title == acc.Find(id)!.Name);
                    bool inBook = row != null && row.GetComponentsInChildren<Text>(false).Any(t => Plain(t.text) == word);
                    yield return Shot($"row-{id}");
                    _scorebook.Close();
                    read.Add($"{acc.Find(id)!.Name}: \"{gave}\" on the card {onCard}, \"{word}\" in the book {inBook}");
                    right &= onCard && inBook;
                }
                Report(23, string.Join("; ", read), right);
            }

            // ---- What the rows read -------------------------------------------------------------------------------------------------------------

            // From a versus's door to your first decision (this button pressed at the toss, a toss you win or lose; "": no toss), then,
            // with `during` played there, the duel ends as your win, or your loss, for this reason (0: as LP would).
            IEnumerator RealWin(Action door, byte reason, string shot, Action? spoil = null, string toss = "", Func<IEnumerator>? during = null, bool lose = false)
            {
                bool AtYourTurn() => _runner != null && !_runner.IsFinished && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current != null;
                _scenes.Close();
                _campaign.PendingUnlocks.Clear();
                _campaign.TakeQueuedStory();
                _paused = false;
                UpdateControls();
                mid = last = null;
                live = false;
                sealsNow = cardsNow = -1;
                _scenes.LastResults = null;
                door();
                // (A scene before the versus is read through, as -careercheck does.)
                for (float until = Time.realtimeSinceStartup + 12; !(_scenes.IsOpen && _scenes.Buttons.ContainsKey("Duel!")) && Time.realtimeSinceStartup < until;)
                {
                    if (_storyScreen.IsOpen) _storyScreen.DebugAdvance();
                    yield return Frames(3);
                }
                if (!_scenes.Buttons.TryGetValue("Duel!", out var go))
                {
                    Debug.Log($"secrets check: ({shot}: no versus; scenes {_scenes.IsOpen} [{string.Join(", ", _scenes.Buttons.Keys)}], story {_storyScreen.IsOpen}, campaign {_campaignScreen.IsOpen})");
                    yield break;
                }
                _autoToss = toss.Length == 0;
                // (Duel! adds one to the seed.) First Light tosses no coin, whatever the seed says.
                if (!_autoToss) seed = Enumerable.Range(seed + 1, 200).First(sd => DebugLeftWinsToss(sd + 1) == (toss != "Continue"));
                go();
                if (!_autoToss)
                {
                    yield return Until(() => _scenes.Buttons.ContainsKey(toss), 8);
                    yield return Shot(shot + "-toss");
                    if (_scenes.Buttons.TryGetValue(toss, out var call)) call();
                }
                _autoToss = true;
                yield return Frames(3);
                yield return Until(AtYourTurn, 120);
                live = AtYourTurn();
                if (!live)
                {
                    Debug.Log($"secrets check: ({shot}: no decision of yours; runner {(_runner == null ? "none" : _runner.IsFinished ? "finished" : _runner.IsWaiting ? $"waiting for {_runner.WaitingFor}" : "running")}, story {_storyScreen.IsOpen}, scenes {_scenes.IsOpen})");
                    yield return Shot(shot + "-stuck");
                    yield break;
                }
                mid = TableContext();
                spoil?.Invoke();
                if (during != null) yield return during();
                _runner!.Concede(lose ? 0 : 1, reason);
                _view.ShowChoices(null, false);
                _paused = false;
                _answerReady = true;
                yield return Until(() => _announcedResult, 20);
                yield return Until(() => _scenes.LastResults != null && _scenes.IsOpen, 10);
                _scenes.DebugFinishCountUp();
                yield return Frames(4);
                last = _campaign.DebugLastContext;
                sealsNow = Seals().Count;
                cardsNow = _scenes.LastResults?.Cards.Count(c => c.Kind == UnlockKind.Secret) ?? -1;
                yield return Shot(shot);
            }

            void Fits(List<string> over, string what, Transform? root)
            {
                if (root == null) { over.Add($"{what}: not drawn"); return; }
                Canvas.ForceUpdateCanvases();
                foreach (var t in root.GetComponentsInChildren<Text>(false))
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    int size = t.resizeTextForBestFit ? t.resizeTextMinSize : t.fontSize;
                    var box = t.rectTransform.rect;
                    bool wraps = t.horizontalOverflow == HorizontalWrapMode.Wrap;
                    var settings = t.GetGenerationSettings(new Vector2(wraps ? box.width : 0, 0));
                    settings.resizeTextForBestFit = false;
                    settings.fontSize = size;
                    settings.verticalOverflow = VerticalWrapMode.Overflow;
                    float need = (wraps ? SecretsGen.GetPreferredHeight(t.text, settings) : SecretsGen.GetPreferredWidth(t.text, settings)) / Mathf.Max(0.01f, t.pixelsPerUnit);
                    float room = wraps ? box.height : box.width;
                    if (need > room + 1 || size < UiTheme.Floor) over.Add($"{what}: \"{t.text.Substring(0, Math.Min(30, t.text.Length))}\" at {size}: {need:0}>{room:0}");
                }
            }

            string WalletTip() => GetComponentsInChildren<TipOnHover>(true).FirstOrDefault(t => t.name == "WalletButton")?.Title ?? "(no tooltip)";
            bool LockerShowsPoster(string id)
            {
                _campaignScreen.Open();
                _campaignScreen.DebugLockerTitles(false);
                _campaignScreen.DebugOpenLocker();
                return _campaignScreen.DebugLockerShows(id);
            }
            // The open Locker's grid scrolled so the tile with this name is in its window.
            IEnumerator LockerScrollTo(string name)
            {
                yield return Frames(2);
                var words = _campaignScreen.GetComponentsInChildren<Text>(false).FirstOrDefault(t => Plain(t.text) == name && t.GetComponentInParent<ScrollRect>() != null);
                var scroll = words != null ? words.GetComponentInParent<ScrollRect>() : null;
                if (scroll == null) { Debug.Log($"secrets check: (no \"{name}\" tile in the Locker to scroll to)"); yield break; }
                Canvas.ForceUpdateCanvases();
                var window = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
                float spare = scroll.content.rect.height - window.rect.height;
                float down = scroll.content.rect.yMax - scroll.content.InverseTransformPoint(words!.transform.position).y;
                if (spare > 0) scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((down - window.rect.height / 2) / spare);
                yield return Frames(2);
            }
            List<(string text, bool owned)> LockerTitles()
            {
                _campaignScreen.Open();
                _campaignScreen.DebugOpenLocker();
                return _campaignScreen.DebugLockerTitles(true);
            }
            CareerResult MadeFinds(params string[] ids)
            {
                var made = new CareerResult();
                foreach (var id in ids)
                    if (acc.Find(id) is AccDef d) made.Earned.Add(new AccEarned { Def = d, First = true, Rewards = d.Pays.Count > 0 ? d.Pays[0].ToList() : new List<AccReward>() });
                return made;
            }
            // A results screen with so many listed firsts and these finds, for its looks (nothing is recorded).
            CampaignScenes.Results MadeResults(int listed, params string[] ids)
            {
                var made = MadeFinds(ids);
                foreach (var d in acc.All.Where(d => d.Scope == AccScope.Duel && !d.Hidden).Take(listed)) made.Earned.Insert(0, new AccEarned { Def = d, First = true });
                return new CampaignScenes.Results { Won = true, Headline = "Victory!", Speaker = "Check", TotalDp = _campaign.Profile!.Dp, Cards = new List<UnlockCard>(), Career = made };
            }
            // No badge's disc under the seal: the badges' hovers against its box.
            bool SealClear(RectTransform seal, bool words = false)
            {
                var box = words ? WordsRect(seal) : SecretsRect(seal);
                var names = _scenes.DebugBadges.Select(b => b.name).ToList();
                var discs = GetComponentsInChildren<TipOnHover>(false).Where(t => names.Contains(t.Title)).ToList();
                return discs.Count == names.Count && discs.All(d => !SecretsRect((RectTransform)d.transform).Overlaps(box));
            }
        }

        private static readonly TextGenerator SecretsGen = new TextGenerator();

        private static bool Under(Transform t, string name)
        {
            for (var at = t.parent; at != null; at = at.parent)
                if (at.name == name) return true;
            return false;
        }

        private static bool Close(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.004f && Mathf.Abs(a.g - b.g) < 0.004f && Mathf.Abs(a.b - b.b) < 0.004f && Mathf.Abs(a.a - b.a) < 0.004f;

        /// <summary>A right-aligned one-line text's letters on the screen, not the box it's given.</summary>
        private static Rect WordsRect(RectTransform rt)
        {
            var box = SecretsRect(rt);
            float wide = Mathf.Min(box.width, rt.GetComponent<Text>().preferredWidth * rt.lossyScale.x);
            return Rect.MinMaxRect(box.xMax - wide, box.yMin, box.xMax, box.yMax);
        }

        /// <summary>A text's letters as drawn, on the screen (after Canvas.ForceUpdateCanvases).</summary>
        private static Rect LettersRect(Text text)
        {
            float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, high = float.MinValue;
            var verts = text.cachedTextGenerator.verts;
            for (int i = 0; i + 3 < verts.Count; i += 4)
            {
                var (a, b) = (verts[i].position, verts[i + 2].position); // (a letter's opposite corners)
                if (Mathf.Abs(a.x - b.x) < 0.5f || Mathf.Abs(a.y - b.y) < 0.5f) continue; // (a space)
                left = Mathf.Min(left, a.x, b.x);
                right = Mathf.Max(right, a.x, b.x);
                low = Mathf.Min(low, a.y, b.y);
                high = Mathf.Max(high, a.y, b.y);
            }
            if (left > right) return new Rect(text.transform.position, Vector2.zero);
            // (A dynamic font's letters are drawn with one empty pixel around them.)
            (left, right, low, high) = (left + 1, right - 1, low + 1, high - 1);
            float unit = 1 / Mathf.Max(0.01f, text.pixelsPerUnit);
            Vector2 min = text.transform.TransformPoint(new Vector3(left, low) * unit), max = text.transform.TransformPoint(new Vector3(right, high) * unit);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static Rect SecretsRect(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }
    }
}

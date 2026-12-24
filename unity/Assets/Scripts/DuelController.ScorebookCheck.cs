using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Ygo.Engine.Campaign;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-scorebookcheck &lt;folder&gt;` (absolute; with -mods &lt;an empty folder&gt;, -mute): Gus's Scorebook
    /// (docs/dev/CAREER-SPEC-2026-12-01.md section 8.5, rows 1-9), on its own scratch saves. Result lines: "scorebook check: ok/FAIL".
    /// <list type="number">
    /// <item>A rich Career: both tabs render; every figure on the page equals the engine's value.</item>
    /// <item>The 14 bests show value and context; a best never set shows "-".</item>
    /// <item>A 60-character deck name and a 30-character character name are cut with "…" and fit.</item>
    /// <item>At 1280x720, 1600x900, 1920x1080 and 2560x1440 nothing overflows its box and nothing is under the floor.</item>
    /// <item>A fresh save: every empty state; no "Found" row; no day or week group.</item>
    /// <item>The filter's counts match the engine's.</item>
    /// <item>Opened on a focus id: that row is in view and highlighted.</item>
    /// <item>Tab switches tabs, arrows and the pad scroll, Esc and B close.</item>
    /// <item>An old save after the back-fill: "Scorebook opened &lt;date&gt;" and the memory marks on wins, losses, duels.</item>
    /// </list>
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator ScorebookCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int shots = 0, bad = 0;
            void Report(string what, bool ok)
            {
                if (!ok) bad++;
                Debug.Log($"scorebook check: {(ok ? "ok  " : "FAIL")} {what}");
            }
            var ruleNotes = new List<string>();
            bool rulesOk = true;
            void Rule(string what, bool ok) { rulesOk &= ok; if (!ok) ruleNotes.Add(what); }
            IEnumerator Shot(string name)
            {
                yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"scorebook-{shots++:00}-{name}.png"));
                yield return null;
                yield return null;
            }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Settle() { yield return new WaitForSecondsRealtime(0.35f); }
            // The economy page nets each capsule deposit that came back against the deposits paid (JAK-153): both totals drop by it.
            int DepositsBack(Profile pr) => Math.Min(pr.DpSpent.GetValueOrDefault(Ledger.CapsuleDeposit), pr.DpEarned.GetValueOrDefault(Ledger.CapsuleDepositBack));
            yield return new WaitForSecondsRealtime(1.0f);

            // Never a real save: -mods must be an empty scratch folder.
            var mods = ChampionsModsFolder();
            string? refused = mods.Length == 0 ? "-mods <an empty scratch folder> is required"
                : IsGameModsFolder(mods) ? $"-mods is one of the game's own mods folders (\"{mods}\")"
                : File.Exists(_campaign.SavePath) || _campaign.Profile != null ? $"-mods already holds a save (\"{_campaign.SavePath}\"): give a fresh scratch folder"
                : null;
            if (refused != null)
            {
                Report($"refused: {refused}", false);
                Debug.Log("scorebook check: done (refused)");
                Application.Quit(1);
                yield break;
            }
            speedIndex = Speeds.Length - 1;
            CampaignScreen.HoldRoadInvite = true;
            if (_title.IsOpen) { _title.DebugPress(); yield return new WaitForSecondsRealtime(0.5f); }
            if (_menu.IsOpen) _menu.Close();

            var book = GetComponent<ScorebookScreen>();
            if (book == null)
            {
                Debug.Log("scorebook check: note the game made no ScorebookScreen: the check makes its own");
                book = gameObject.AddComponent<ScorebookScreen>();
                book.Init(_campaign, _cardPack!);
            }
            Accomplishments Acc() => _campaign.Career;
            string N(int n) => ScorebookScreen.N(n);
            string Strip(string s) => s.Replace("*", "").Replace(" turns", "").Trim();
            Debug.Log($"scorebook check: note {Acc().All.Count} accomplishments loaded ({Acc().All.Count(d => d.Scope == AccScope.Duel)} duel, {Acc().All.Count(d => d.Scope == AccScope.Career)} career), problems {Acc().Problems.Count}");

            // ---- A rich Career on a new save -------------------------------------------------------------------------
            _campaign.Start(CampaignState.Starters[0]);
            var p = _campaign.Profile!;
            var acc = Acc();
            var ids = _campaign.Circuits.All.SelectMany(c => c.Matches).Select(m => m.Character.Id).Distinct().Take(14).ToList();
            const string longId = "Maximilian-Wolfgang-Worthingtn"; // 30 characters, no roster entry: its name is itself
            const string longDeck = "Wandering Warlords of the Western Wastes - Mega Winning Deck"; // 60 characters
            var today = DateTime.Today;
            var c0 = p.Career;
            c0.Since = today.AddDays(-30);
            var totals = new Dictionary<string, int>
            {
                ["monsters"] = 1500, ["effectmon"] = 900, ["normalmon"] = 210, ["spells"] = 820, ["traps"] = 1240,
                ["spellnormal"] = 400, ["spellquick"] = 120, ["spellcont"] = 90, ["spellequip"] = 80, ["spellfield"] = 70, ["spellritual"] = 60,
                ["trapnormal"] = 800, ["trapcont"] = 300, ["trapcounter"] = 140, ["summons"] = 2100, ["specialsum"] = 1300,
                ["fusion"] = 45, ["synchro"] = 112, ["xyz"] = 33, ["link"] = 210, ["tribute"] = 61, ["ritual"] = 7,
                ["dealt"] = 2_345_678, ["battledmg"] = 1_500_000, ["taken"] = 987_654, ["paid"] = 41_000, ["gained"] = 12_500,
                ["duels"] = 549, ["wins"] = 412, ["losses"] = 133, ["draws"] = 4, ["conceded"] = 9, ["left"] = 2, ["first"] = 300, ["second"] = 249,
                ["firstwins"] = 220, ["secondwins"] = 192, ["turns"] = 4321, ["links"] = 1900, ["drawn"] = 6100, ["extradraws"] = 870,
                ["direct"] = 333, ["attacks"] = 2900, ["battlekills"] = 1100, ["finnormal"] = 40, ["finextra"] = 150, ["finbattle"] = 300,
                ["fineffect"] = 60, ["flawless"] = 14, ["comeback"] = 11, ["streak"] = 3, ["loanerduels"] = 25, ["loanerwins"] = 12,
                ["tagduels"] = 18, ["tagwins"] = 9, ["tagdealt"] = 123_456,
            };
            foreach (var t in totals) c0.Totals[t.Key] = t.Value;
            var codes = p.Collection.Codes.Take(24).ToList();
            for (int i = 0; i < codes.Count; i++) c0.Cards[codes[i]] = (412 - i * 13, i == 0 ? 37 : i % 3);
            c0.Decks[longDeck] = new CareerDeck { Name = longDeck, Duels = 88, Wins = 61, Hash = 7 };
            c0.Decks[p.Deck] = new CareerDeck { Name = p.Deck, Duels = 40, Wins = 22, Hash = 9 };
            c0.Decks["Old name of the deck"] = new CareerDeck { Name = "Old name of the deck", Duels = 12, Wins = 5, Hash = 9 };
            c0.Decks["Borrowed Fire"] = new CareerDeck { Name = "Borrowed Fire", Duels = 25, Wins = 12, Hash = 11, Loaner = true };
            for (int i = 0; i < 4; i++) c0.Hands.Add(new CareerHand { Date = "2026-11-20", Name = $"Hand {i}" });
            if (ids.Count >= 2) { c0.Partners[ids[0]] = (10, 6); c0.Partners[ids[1]] = (8, 3); }
            for (int i = 0; i < ids.Count; i++) { p.Wins[ids[i]] = 3 + i * 2; if (i % 3 == 0) p.Losses[ids[i]] = 1 + i; }
            p.Wins[longId] = 3;
            p.Losses[longId] = 19;
            string opp = ids.Count > 0 ? ids[0] : longId;
            var bestValues = new Dictionary<string, int>
            {
                ["bighit"] = 5400, ["turndmg"] = 9100, ["dealt"] = 14_200, ["turnsummons"] = 9, ["effectmon"] = 14, ["traps"] = 7, ["spells"] = 9,
                ["chainlen"] = 6, ["fastest"] = 3, ["longest"] = 27, ["lowlp"] = 150, ["streak"] = 12,
            };
            int day = 1;
            foreach (var b in bestValues)
                c0.Bests[b.Key] = new CareerBest { Key = b.Key, Value = b.Value, Date = $"2026-11-{day++:00}", Cycle = b.Key == "streak" ? 1 : 0, Mode = "circuit",
                    Opponent = b.Key == "streak" ? "-" : opp, Deck = b.Key == "longest" ? longDeck : p.Deck };
            foreach (var d in acc.All.Where(d => d.Scope == AccScope.Duel).Take(9))
                c0.Earned[d.Id] = new AccRecord { Id = d.Id, Times = d.Id.Length % 4 + 1, First = "2026-11-28" };
            foreach (var d in acc.All.Where(d => d.Scope == AccScope.Career))
            {
                int tier = d.Tiers.Count(t => acc.Value(p, d.Count) >= t);
                if (tier > 0) c0.Earned[d.Id] = new AccRecord { Id = d.Id, Tier = tier, First = "2026-11-25" };
            }
            bool wore = acc.WearTitle(p, "trapsmith");
            _campaign.Save();

            book.DebugOpenGroups(true);
            book.Open("career");
            yield return Settle();
            yield return Shot("career-rich");
            var figures = book.DebugFigures;
            var wrong = new List<string>();
            int checkedFigures = 0;
            foreach (var (key, text) in figures)
            {
                string? want = null;
                if (key.StartsWith("career.")) want = N(acc.Value(p, key));
                else if (key.StartsWith("best."))
                {
                    var k = key.Substring(5);
                    want = c0.Bests.TryGetValue(k, out var b) ? N(b.Value) : "-";
                }
                else if (key == "read.packs") want = N(p.PacksOpened);
                else if (key == "read.cards") want = N(p.Collection.Total);
                else if (key == "read.distinct") want = N(p.Collection.Distinct);
                else if (key == "read.level") want = N(p.Level);
                else if (key == "read.dpearned") want = N(p.DpEarned.Values.Sum() - DepositsBack(p));
                else if (key == "read.dpspent") want = N(p.DpSpent.Values.Sum() - DepositsBack(p));
                else if (key == "read.tokens") want = N(p.Tokens + p.TokensSpent);
                if (want == null) continue;
                checkedFigures++;
                if (Strip(text) != want) wrong.Add($"{key} shows \"{text}\", the engine says {want}");
            }
            var careerText = book.DebugText();
            bool hasTitle = careerText.Contains("Trapsmith");
            book.DebugSwitchTab(ScorebookScreen.TabList);
            yield return Settle();
            yield return Shot("list-rich");
            var listed = acc.Listed(p);
            var rowIds = book.DebugRowIds;
            foreach (var (key, text) in book.DebugFigures.Where(f => f.key.StartsWith("progress.")))
            {
                var d = acc.Find(key.Substring(9));
                if (d == null) continue;
                var (tier, value, next) = acc.Progress(p, d);
                var want = next > 0 ? $"{N(value)} / {N(next)}" : $"Done · {N(value)}";
                checkedFigures++;
                if (text != want) wrong.Add($"{key} shows \"{text}\", the engine says {want}");
            }
            Report($"1. a rich Career: both tabs render (career {careerText.Length} characters, the title worn {wore}/{hasTitle}; list {rowIds.Count} rows of {listed.Count} listed); "
                   + $"{checkedFigures} figures checked against the engine, {wrong.Count} wrong{(wrong.Count > 0 ? ": " + string.Join("; ", wrong.Take(5)) : "")}",
                listed.Count > 0 && rowIds.Count == listed.Count && rowIds.SequenceEqual(listed.Where(d => d.Scope == AccScope.Duel).Concat(listed.Where(d => d.Scope != AccScope.Duel)).Select(d => d.Id))
                && checkedFigures >= 80 && wrong.Count == 0 && wore && hasTitle);

            // ---- 2. The bests --------------------------------------------------------------------------------------
            book.Open("career");
            yield return Settle();
            careerText = book.DebugText();
            figures = book.DebugFigures;
            var bestNotes = new List<string>();
            string[] lines0() => careerText.Split('\n');
            foreach (var key in CareerStats.BestKeys)
            {
                var shown = figures.Where(f => f.key == "best." + key).Select(f => f.text).FirstOrDefault() ?? "(none)";
                var label = ScorebookScreen.BestLabels[key];
                if (c0.Bests.TryGetValue(key, out var b))
                {
                    var dayText = ScorebookScreen.Day(b.Date);
                    // A context line with the long deck name is cut with "…" before its date (row 3's rule); the others show it whole.
                    bool cutContext = b.Deck == longDeck;
                    bool ok = Strip(shown) == N(b.Value) && careerText.Contains(label)
                              && (cutContext ? lines0().Any(l => l.StartsWith("vs ") && l.Contains("Wandering") && l.EndsWith("…")) : careerText.Contains(dayText))
                              && (b.Cycle == 0 || careerText.Contains($"{dayText} · NG+{b.Cycle}"));
                    if (!ok) bestNotes.Add($"{key}: \"{shown}\" (want {N(b.Value)}, {dayText})");
                }
                else if (shown != "-") bestNotes.Add($"{key}: \"{shown}\" (never set: want -)");
            }
            int unset = CareerStats.BestKeys.Count(k => !c0.Bests.ContainsKey(k));
            Report($"2. the 14 bests show value and context ({CareerStats.BestKeys.Count - unset} set, {unset} never set showing \"-\" and \"{ScorebookScreen.EmptyBestContext}\")"
                   + (bestNotes.Count > 0 ? ": " + string.Join("; ", bestNotes) : ""),
                bestNotes.Count == 0 && unset == 2 && careerText.Contains(ScorebookScreen.EmptyBestContext) && CareerStats.BestKeys.Count == 14);

            // ---- 3. Long names ---------------------------------------------------------------------------------------
            var lines = careerText.Split('\n');
            var deckCut = lines.FirstOrDefault(l => l.StartsWith("Wandering Warlords") && l.EndsWith("…"));
            var nameCut = lines.FirstOrDefault(l => l.StartsWith("Maximilian") && l.EndsWith("…"));
            var over = book.DebugOverflow();
            Report($"3. the 60-character deck name shows as \"{deckCut}\", the 30-character name as \"{nameCut}\"; {over.Count} texts overflow"
                   + (over.Count > 0 ? ": " + string.Join("; ", over.Take(4).Select(o => $"\"{o.text}\" {o.preferred:0}>{o.width:0}")) : ""),
                deckCut != null && nameCut != null && over.Count == 0 && longDeck.Length == 60 && longId.Length == 30);

            // ---- 4. Four window sizes -------------------------------------------------------------------------------
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            var sizes = new List<string>();
            bool fits = true;
            try
            {
                foreach (var (w, h) in new[] { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) })
                {
                    Screen.SetResolution(TourW(w, h), TourH(w, h), FullScreenMode.Windowed);
                    yield return new WaitForSecondsRealtime(1.2f);
                    foreach (var tab in new[] { ScorebookScreen.TabCareer, ScorebookScreen.TabList })
                    {
                        book.Open(tab);
                        yield return Settle();
                        var o = book.DebugOverflow();
                        int smallest = book.DebugSmallestSize;
                        sizes.Add($"{Screen.width}x{Screen.height} {tab}: {o.Count} overflow, smallest {smallest}"
                                  + (o.Count > 0 ? " (" + string.Join("; ", o.Take(3).Select(x => $"\"{x.text}\" {x.preferred:0}>{x.width:0}")) + ")" : ""));
                        fits &= o.Count == 0 && smallest >= UiTheme.Floor;
                        yield return Shot($"{tab}-{w}x{h}");
                        yield return TextRule($"scorebook-{tab}-{w}x{h}", Rule);
                    }
                }
            }
            finally
            {
                Screen.SetResolution(width0, height0, mode0);
            }
            yield return new WaitForSecondsRealtime(1.0f);
            Report($"4. at four window sizes nothing overflows and nothing is under {UiTheme.Floor} ({string.Join("; ", sizes)}); the text rule: {(rulesOk ? "clean" : string.Join("; ", ruleNotes.Take(4)))}",
                fits && rulesOk && sizes.Count == 8);

            // ---- 6. The filter's counts (on the rich save) ---------------------------------------------------------
            book.Open("accomplishments");
            yield return Settle();
            int engineEarned = listed.Count(d => c0.Earned.TryGetValue(d.Id, out var r) && (r.Times > 0 || r.Tier > 0));
            var counts = book.DebugFilterCounts;
            book.DebugSetFilter(ScorebookScreen.Filter.Earned);
            yield return Settle();
            int earnedRows = book.DebugRowIds.Count;
            yield return Shot("filter-earned");
            book.DebugSetFilter(ScorebookScreen.Filter.NotYet);
            yield return Settle();
            int notYetRows = book.DebugRowIds.Count;
            yield return Shot("filter-notyet");
            book.DebugSetFilter(ScorebookScreen.Filter.All);
            yield return Settle();
            int allRows = book.DebugRowIds.Count;
            Report($"6. the filter: buttons All {counts.all} / Earned {counts.earned} / Not yet {counts.notYet}, rows {allRows} / {earnedRows} / {notYetRows}; the engine: {listed.Count} listed, {engineEarned} earned",
                counts.all == listed.Count && counts.earned == engineEarned && counts.notYet == listed.Count - engineEarned
                && allRows == listed.Count && earnedRows == engineEarned && notYetRows == listed.Count - engineEarned && engineEarned > 0 && engineEarned < listed.Count);

            // ---- 7. Opened on a focus id -----------------------------------------------------------------------------
            var focusId = listed.LastOrDefault(d => d.Scope == AccScope.Career)?.Id ?? "";
            book.Open("career", focusId);
            yield return new WaitForSecondsRealtime(0.3f);
            var focus = book.DebugFocus;
            var scroll = book.DebugScroll;
            yield return Shot("focus");
            Report($"7. opened on \"{focusId}\": the {book.Tab} tab, \"{focus.id}\" highlighted, in view {focus.inView}, scrolled {scroll.at:0} of {scroll.room:0}",
                focusId.Length > 0 && book.Tab == ScorebookScreen.TabList && focus.id == focusId && focus.inView && scroll.at > 0);
            yield return new WaitForSecondsRealtime(1.6f);
            Report($"7. the highlight fades after 1.5 s (now \"{book.DebugFocus.id}\")", book.DebugFocus.id == "");

            // ---- 8. Keyboard and test pad -----------------------------------------------------------------------------
#if ENABLE_INPUT_SYSTEM
            var keyboard = InputSystem.AddDevice<Keyboard>("ScorebookCheckKeys");
            keyboard.MakeCurrent();
            IEnumerator Press(Key key)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return Frames(3);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return Frames(3);
            }
            var pad = InputSystem.AddDevice<Gamepad>("ScorebookCheckPad");
            IEnumerator Pad(GamepadButton button)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }
            book.DebugOpenGroups(true);
            book.Open("career");
            yield return Frames(4);
            yield return Press(Key.Tab);
            string afterTab = book.Tab;
            yield return Press(Key.Tab);
            string afterTab2 = book.Tab;
            float s0 = book.DebugScroll.at;
            for (int i = 0; i < 3; i++) yield return Press(Key.DownArrow);
            float s1 = book.DebugScroll.at;
            yield return Press(Key.PageDown);
            float s2 = book.DebugScroll.at;
            yield return Press(Key.UpArrow);
            float s3 = book.DebugScroll.at;
            yield return Shot("keys-scrolled");
            yield return Press(Key.Escape);
            bool escClosed = !book.IsOpen;
            bool menuAfterEsc = _menu.IsOpen;
            if (_menu.IsOpen) _menu.Close();
            yield return Frames(4);
            Report($"8. keys: Tab {afterTab} then {afterTab2}; Down x3 {s0:0} -> {s1:0}, Page Down -> {s2:0}, Up -> {s3:0}; Esc closes {escClosed} (the menu opened behind it: {menuAfterEsc})",
                afterTab == ScorebookScreen.TabList && afterTab2 == ScorebookScreen.TabCareer && s1 > s0 && s2 > s1 && s3 < s2 && escClosed);

            pad.MakeCurrent();
            book.Open("career");
            yield return Frames(4);
            yield return Pad(GamepadButton.RightShoulder);
            string afterRb = book.Tab;
            yield return Pad(GamepadButton.LeftShoulder);
            string afterLb = book.Tab;
            float p0 = book.DebugScroll.at;
            for (int i = 0; i < 3; i++) yield return Pad(GamepadButton.DpadDown);
            float p1 = book.DebugScroll.at;
            yield return Pad(GamepadButton.DpadUp);
            float p2 = book.DebugScroll.at;
            // B goes through the game's one path (ControllerSupport's Back -> ControllerBack), never the book's own Update.
            int closes = 0;
            void CountClose() => closes++;
            book.Closed += CountClose;
            yield return Pad(GamepadButton.East);
            yield return Frames(3);
            bool bClosed = !book.IsOpen;
            int bCloses = closes;
            bool menuAfterB = _menu.IsOpen;
            if (_menu.IsOpen) _menu.Close();
            Report($"8. the pad: RB {afterRb}, LB {afterLb}; d-pad down x3 {p0:0} -> {p1:0}, up -> {p2:0}; B closes it {bClosed}, {bCloses} close(s); the menu opened behind it: {menuAfterB}",
                afterRb == ScorebookScreen.TabList && afterLb == ScorebookScreen.TabCareer && p1 > p0 && p2 < p1 && bClosed && bCloses == 1 && !menuAfterB);

            // Over the unlock cards, through the real door (the card's Scorebook action): one B, then one Esc, closes the book once,
            // the next card shows (not "Skip all"), the cards' end hasn't run and the menu stays shut.
            int thenRan = 0;
            CampaignScenes.DebugSkipUnlockCards = false;
            foreach (var how in new[] { "B", "Esc" })
            {
                var cards = new List<UnlockCard>
                {
                    new UnlockCard { Kind = UnlockKind.Accomplishment, Chip = "ACCOMPLISHED", Title = "Check feat", Lines = { "A check's card" },
                        Action = UnlockAction.Scorebook, ActionLabel = "Scorebook", Key = focusId },
                    new UnlockCard { Kind = UnlockKind.News, Chip = "NEWS", Title = "Check card A", Lines = { "A check's card" } },
                    new UnlockCard { Kind = UnlockKind.News, Chip = "NEWS", Title = "Check card B", Lines = { "A check's card" } },
                };
                thenRan = 0;
                _scenes.ShowUnlockCards(cards, () => thenRan++);
                yield return Frames(4);
                var kinds = _scenes.DebugUnlockKinds.ToList();
                int accAt = kinds.IndexOf(UnlockKind.Accomplishment), count = kinds.Count;
                for (int guard = 0; guard < 10 && _scenes.UnlockShowing && _scenes.DebugCardIndex < accAt; guard++) { _scenes.DebugNext(); yield return Frames(2); }
                yield return Frames(3);
                closes = 0;
                _scenes.DebugCardAction();
                yield return Frames(4);
                bool openedFromCard = book.IsOpen;
                yield return Shot($"over-cards-{how}");
                if (how == "B") yield return Pad(GamepadButton.East);
                else yield return Press(Key.Escape);
                yield return Frames(4);
                bool nextShows = accAt + 1 < count ? _scenes.UnlockShowing && _scenes.DebugCardIndex == accAt + 1 && thenRan == 0 : !_scenes.UnlockShowing && thenRan == 1;
                bool menu = _menu.IsOpen;
                yield return Shot($"after-{how}");
                Report($"8. over the unlock cards ({count}: {string.Join(", ", kinds)}), the card's action opens the book {openedFromCard}; one {how} closes it {!book.IsOpen} with {closes} close(s); "
                       + $"then card {_scenes.DebugCardIndex + 1} shows (want {accAt + 2}), the cards' end ran {thenRan} time(s), the menu opened {menu}",
                    accAt >= 0 && openedFromCard && !book.IsOpen && closes == 1 && nextShows && !menu);
                if (menu) _menu.Close();
                if (_scenes.UnlockShowing) _scenes.SkipAll();
                yield return Frames(4);
                if (_campaignScreen.IsOpen) _campaignScreen.Close();
            }
            book.Closed -= CountClose;
            InputSystem.RemoveDevice(pad);
            InputSystem.RemoveDevice(keyboard);
#else
            Report("8. keys: the Input System is off in this build; not checked", false);
#endif

            // ---- 5. A fresh save ------------------------------------------------------------------------------------
            _campaign.Start(CampaignState.Starters[1]);
            p = _campaign.Profile!;
            book.DebugOpenGroups(true);
            book.Open("career");
            yield return Settle();
            yield return Shot("career-fresh");
            var fresh = book.DebugText();
            var empties = new[]
            {
                ScorebookScreen.EmptyPlayStyle, ScorebookScreen.EmptyFavCard, ScorebookScreen.EmptyFavDeck, ScorebookScreen.EmptyNemesis,
                ScorebookScreen.EmptyMostPlayed, ScorebookScreen.EmptyRecord, ScorebookScreen.EmptyBestContext, ScorebookScreen.EmptyOpponents,
                ScorebookScreen.EmptyDecks, ScorebookScreen.EmptyTag,
            };
            var missing = empties.Where(e => !fresh.Contains(e)).ToList();
            bool freshStrip = fresh.Contains("counting since") && !fresh.Contains("Scorebook opened");
            book.DebugSwitchTab(ScorebookScreen.TabList);
            yield return Settle();
            yield return Shot("list-fresh");
            var freshList = book.DebugText();
            bool noFound = !freshList.Contains("Found ");
            // (While the calendar's challenges run, TODAY and THIS WEEK are row 12's; without them no day or week group shows.)
            bool challengesOn = _campaign.Calendar?.ChallengesOn == true;
            bool noCalendar = challengesOn || !freshList.Contains("TODAY") && !freshList.Contains("THIS WEEK");
            bool groups = freshList.Contains("IN A DUEL · 0 of") && freshList.Contains("OVER A CAREER · 0 of");
            book.DebugSetFilter(ScorebookScreen.Filter.Earned);
            yield return Settle();
            bool emptyEarned = book.DebugText().Contains(ScorebookScreen.EmptyEarned);
            bool emptyBoard = book.DebugText().Contains(ScorebookScreen.EmptyBounties);
            yield return Shot("list-fresh-earned");
            book.DebugSetFilter(ScorebookScreen.Filter.All);
            Report($"5. a fresh save: every empty state shows (missing {missing.Count}{(missing.Count > 0 ? ": " + string.Join(" | ", missing) : "")}); the strip counts since today {freshStrip}; "
                   + $"the list: both groups at 0 {groups}, no \"Found\" row {noFound}, no day or week group {noCalendar}, Earned's empty line {emptyEarned}, the board's {emptyBoard}",
                missing.Count == 0 && freshStrip && noFound && noCalendar && groups && emptyEarned && emptyBoard);

            // ---- 9. An old save after the back-fill -----------------------------------------------------------------
            p.Career = new CareerStats(); // as an old save reads: no career lines, nothing back-filled
            if (ids.Count >= 3) { p.Wins[ids[0]] = 20; p.Wins[ids[1]] = 18; p.Losses[ids[2]] = 7; }
            var backfill = acc.Backfill(p);
            _campaign.Save();
            book.DebugOpenGroups(true);
            book.Open("career");
            yield return Settle();
            yield return Shot("career-backfilled");
            var old = book.DebugText();
            figures = book.DebugFigures;
            string Fig(string key) => figures.FirstOrDefault(f => f.key == key).text ?? "";
            string opened = $"Scorebook opened {ScorebookScreen.Day(DateTime.Today)}";
            bool marks = Fig("career.wins").EndsWith("*") && Fig("career.losses").EndsWith("*") && Fig("career.duels").EndsWith("*");
            Report($"9. an old save back-filled ({string.Join(",", p.Career.FromMemory)}; {backfill.Dp} DP): \"{opened}\" shows {old.Contains(opened)}, the memory note {old.Contains(ScorebookScreen.MemoryMark)}; "
                   + $"wins {Fig("career.wins")}, losses {Fig("career.losses")}, duels {Fig("career.duels")}, draws {Fig("career.draws")}",
                old.Contains(opened) && old.Contains(ScorebookScreen.MemoryMark) && marks && !Fig("career.draws").EndsWith("*") && p.Career.FromMemory.Count == 3);

            // ---- 10. The Opponents table's sort: each column sorts, the arrow shows on the sorted column, ties by name -------------
            // Fails when: a header sorts the wrong column or direction, the arrow is missing, wrong or on two columns, or ties fall in
            // any order but name A to Z (the table's own rule, in both directions).
            {
                _campaign.Start(CampaignState.Starters[0]);
                var sp = _campaign.Profile!;
                var oppIds = ids.Take(7).ToList();
                if (oppIds.Count < 7) Report($"10. the Opponents table's sort: only {oppIds.Count} roster ids to build a table from", false);
                else
                {
                    sp.Wins.Clear();
                    sp.Losses.Clear();
                    // Wins 5/5/3/9/3/0/5 and losses 2/2/6/0/1/4/5: ties in W (three and two), in L (two) and in the rate (two).
                    var record = new[] { (5, 2), (5, 2), (3, 6), (9, 0), (3, 1), (0, 4), (5, 5) };
                    for (int i = 0; i < 7; i++) { if (record[i].Item1 > 0) sp.Wins[oppIds[i]] = record[i].Item1; if (record[i].Item2 > 0) sp.Losses[oppIds[i]] = record[i].Item2; }
                    _campaign.Save();
                    var table = oppIds.Select(id => (id, name: _campaign.CharacterName(id), w: sp.WinsAgainst(id), l: sp.Losses.TryGetValue(id, out var lost) ? lost : 0)).ToList();
                    List<string> Expect(string col, bool desc)
                    {
                        if (col == "Name")
                            return (desc ? table.OrderByDescending(o => o.name, StringComparer.OrdinalIgnoreCase) : table.OrderBy(o => o.name, StringComparer.OrdinalIgnoreCase)).Select(o => o.id).ToList();
                        Func<(string id, string name, int w, int l), double> key = col == "W" ? o => o.w : col == "L" ? o => o.l : o => o.w + o.l == 0 ? 0 : (double)o.w / (o.w + o.l);
                        return (desc ? table.OrderByDescending(key) : table.OrderBy(key)).ThenBy(o => o.name, StringComparer.OrdinalIgnoreCase).Select(o => o.id).ToList();
                    }
                    UnityEngine.UI.Text? Head(string label) => GetComponentsInChildren<Clickable>(false)
                        .Select(c => c.GetComponentInChildren<UnityEngine.UI.Text>()).FirstOrDefault(t => t != null && (t.text == label || t.text == label + " ▴" || t.text == label + " ▾"));
                    book.DebugOpenGroups(true);
                    book.Open("career");
                    yield return Settle();
                    var sortNotes = new List<string>();
                    bool sortOk = oppIds.Select(id => _campaign.CharacterName(id)).Distinct().Count() == 7;
                    foreach (var (col, desc) in new[] { ("Name", false), ("Name", true), ("W", true), ("W", false), ("L", true), ("Win %", true), ("Win %", false) })
                    {
                        var head = Head(col);
                        var click = head == null ? null : head.GetComponentInParent<Clickable>();
                        if (click?.Left == null) { sortNotes.Add($"{col}: no header to click"); sortOk = false; continue; }
                        click.Left();
                        yield return Frames(3);
                        var order = book.DebugOpponentOrder.ToList();
                        var want = Expect(col, desc);
                        string arrow = desc ? " ▾" : " ▴";
                        bool arrowOk = Head(col)?.text == col + arrow
                                       && new[] { "Name", "W", "L", "Win %" }.Where(o => o != col).All(o => Head(o)?.text == o);
                        bool orderOk = order.SequenceEqual(want);
                        if (col == "W" && desc)
                        {
                            // The table scrolled to the top of the page, so the picture shows its header (with the arrow) and rows.
                            var headText = Head(col);
                            var sr = headText == null ? null : headText.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                            if (headText != null && sr != null && sr.content != null && sr.viewport != null)
                            {
                                Canvas.ForceUpdateCanvases();
                                float below = sr.viewport.rect.yMax - sr.viewport.InverseTransformPoint(headText.transform.position).y - 40;
                                var at = sr.content.anchoredPosition;
                                sr.content.anchoredPosition = new Vector2(at.x, Mathf.Clamp(at.y + below, 0, Mathf.Max(0, sr.content.rect.height - sr.viewport.rect.height)));
                                yield return Frames(3);
                            }
                            yield return Shot("opponents-sorted");
                        }
                        sortNotes.Add($"{col}{arrow}: {(orderOk ? "order ok" : $"order [{string.Join(",", order.Select(id => _campaign.CharacterName(id)))}] want [{string.Join(",", want.Select(id => _campaign.CharacterName(id)))}]")}{(arrowOk ? "" : $", arrows [{Head("Name")?.text}|{Head("W")?.text}|{Head("L")?.text}|{Head("Win %")?.text}]")}");
                        sortOk &= orderOk && arrowOk;
                    }
                    Report($"10. the Opponents table sorts by each column with the arrow on the sorted one and ties by name A to Z: {string.Join("; ", sortNotes)}", sortOk);
                }
            }

            // ---- 11. The Locker on a save with no title earned: no Titles tab, nothing to wear, no exception ------------------------
            // Fails when: a Titles tab or cells show with no title earned (or with a Library open), an unearned title can be worn, or opening it throws.
            {
                book.Close();
                _campaign.Start(CampaignState.Starters[1]);
                var tp = _campaign.Profile!;
                foreach (var sc in _story.Scenes) Story.MarkSeen(tp, sc);
                _campaign.Save();
                bool noTitles = _campaign.Career.TitlesOwned(tp).Count == 0 && string.IsNullOrEmpty(tp.Career.Title);
                var notes = new List<string>();
                bool lockerOk = noTitles;
                foreach (bool libraryOpen in new[] { false, true })
                {
                    tp.LibraryOpen = libraryOpen;
                    _campaignScreen.Open();
                    yield return Frames(3);
                    string? thrown = null;
                    int cells = -1;
                    bool tabShown = true, worn = true, titleSet = true;
                    string note = "";
                    try
                    {
                        _campaignScreen.DebugOpenLocker();
                        tabShown = GetComponentsInChildren<UnityEngine.UI.Button>(false).Any(b => b.GetComponentInChildren<UnityEngine.UI.Text>()?.text == "Titles");
                        cells = _campaignScreen.DebugLockerTitles(true).Count;
                        tabShown |= GetComponentsInChildren<UnityEngine.UI.Button>(false).Any(b => b.GetComponentInChildren<UnityEngine.UI.Text>()?.text == "Titles");
                        note = _campaignScreen.DebugWearTitle("trapsmith");
                        worn = _campaign.Career.WearTitle(tp, "trapsmith");
                        titleSet = !string.IsNullOrEmpty(tp.Career.Title) || _campaign.Career.TitleText(tp) != null;
                    }
                    catch (Exception ex) { thrown = $"{ex.GetType().Name}: {ex.Message}"; }
                    yield return Shot($"locker-no-title-{(libraryOpen ? "mats" : "posters")}");
                    notes.Add($"Library {(libraryOpen ? "open" : "shut")}: Titles tab {tabShown}, {cells} title cell(s), wearing an unearned one {worn}/{titleSet}, note \"{Regex.Replace(note, "<.*?>", "")}\"{(thrown != null ? ", threw " + thrown : "")}");
                    lockerOk &= thrown == null && !tabShown && cells == 0 && !worn && !titleSet && !note.Contains("Your plate reads");
                    _campaignScreen.DebugCloseLocker();
                    _campaignScreen.Close();
                }
                Report($"11. the Locker with no title earned (titles owned {_campaign.Career.TitlesOwned(tp).Count}): {string.Join("; ", notes)}", lockerOk);
            }

            // ---- 12. The calendar's challenges: TODAY and THIS WEEK above IN A DUEL (CALENDAR-SPEC 7, 10) ------------------------
            // Fails when: the groups are missing, out of place or shown under another filter, the header's duels or DP differ from the
            // engine's, a row's state differs from Accomplishments.StateOf, or "Weekly challenges start Monday" is missing before Monday.
            {
                book.Close();
                _campaign.Start(CampaignState.Starters[1]);
                var cp = _campaign.Profile!;
                var cal = _campaign.Calendar;
                if (cal == null || !cal.ChallengesOn) Report($"12. the challenge groups: the calendar's challenges are off (calendar {(cal == null ? "off" : "on")})", false);
                else
                {
                    var notes = new List<string>();
                    bool ok = true;
                    string State(AccDef d, int more) => acc.StateOf(cp, cal, d) switch
                    {
                        Accomplishments.ChallengeState.Paid => "Paid",
                        Accomplishments.ChallengeState.Held => $"Met, pays after {more} more duel{(more == 1 ? "" : "s")}",
                        _ => "Open",
                    };
                    List<string> Daily() => acc.DailyDef(cal) is AccDef d
                        ? new List<string> { $"{d.Name} | {d.Text} | {ScorebookScreen.RewardText(d, 0)} | {State(d, Math.Max(1, cal.DailyMin - cal.DuelsToday))}" }
                        : new List<string> { ScorebookScreen.NoDaily };
                    // Day 0 of a new save (a Wednesday): today's daily, and the weeklies wait for Monday.
                    book.Open(ScorebookScreen.TabList);
                    yield return Settle();
                    yield return Shot("challenges-before-monday");
                    var before = book.DebugChallengeLines.ToList();
                    var want = new List<string> { $"TODAY · {GameCalendar.DayName(cal.Weekday)}" };
                    want.AddRange(Daily());
                    want.Add("THIS WEEK");
                    want.Add(ScorebookScreen.WeekliesLater);
                    bool firstAbove = book.DebugText().IndexOf("TODAY · ", StringComparison.Ordinal) is int t0 && t0 >= 0 && t0 < book.DebugText().IndexOf("IN A DUEL", StringComparison.Ordinal);
                    ok &= before.SequenceEqual(want) && firstAbove;
                    notes.Add($"before Monday [{string.Join(" / ", before)}]{(firstAbove ? "" : " NOT above IN A DUEL")}");
                    // Week 1 (day 7, a Wednesday): 14 counted duels and 600 DP paid this week, as saved lines would have them.
                    var st = cp.Calendar;
                    st.FirstDay = false;
                    st.Day = 7;
                    st.Spent = 1;
                    st.DuelsToday = 1;
                    st.DuelsWeek = 14;
                    st.PaidWeek = cal.Week;
                    st.PaidDp = 600;
                    acc.EnsureDaily(cp, cal, m => _campaign.ModeOpen(cp, m));
                    _campaign.Save();
                    book.Close();
                    book.Open(ScorebookScreen.TabList);
                    yield return Settle();
                    yield return Shot("challenges-week");
                    var week = book.DebugChallengeLines.ToList();
                    want = new List<string> { $"TODAY · {GameCalendar.DayName(cal.Weekday)}" };
                    want.AddRange(Daily());
                    want.Add("THIS WEEK · 14 of 20 duels · 600 of 1,500 DP");
                    want.AddRange(acc.Weeklies.Where(w => !w.Hidden).Select(w => $"{w.Name} | {w.Text} | {ScorebookScreen.RewardText(w, 0)} | {State(w, Math.Max(1, cal.WeeklyMin - cal.DuelsThisWeek))}"));
                    ok &= week.SequenceEqual(want) && acc.Weeklies.Count == 5;
                    notes.Add($"week {cal.Week} [{string.Join(" / ", week)}]");
                    // Under the Earned filter the groups step aside.
                    book.DebugSetFilter(ScorebookScreen.Filter.Earned);
                    yield return Settle();
                    bool hidden = book.DebugChallengeLines.Count == 0;
                    book.DebugSetFilter(ScorebookScreen.Filter.All);
                    ok &= hidden;
                    notes.Add($"hidden under Earned {hidden}");
                    // An Accomplishment card's Scorebook button on a challenge (opened on its id, even from the Earned filter): its row glows in view.
                    var focusOn = acc.DailyDef(cal)?.Id ?? acc.Weeklies.FirstOrDefault()?.Id ?? "";
                    book.DebugSetFilter(ScorebookScreen.Filter.Earned);
                    book.Close();
                    book.Open(ScorebookScreen.TabList, focusOn);
                    yield return Settle();
                    var focused = book.DebugFocus;
                    bool focusOk = focusOn.Length > 0 && focused.id == focusOn && focused.inView;
                    ok &= focusOk;
                    notes.Add($"opened on \"{focusOn}\": \"{focused.id}\" glows, in view {focused.inView}");
                    book.DebugSetFilter(ScorebookScreen.Filter.All);
                    // Without the three Stage 2 rules (a Stage 1 calendar.txt), and with the calendar off: no day or week group at all.
                    foreach (var how in new[] { "nochallenges", "off" })
                    {
                        _campaign.DebugSchedule(how);
                        book.Close();
                        book.Open(ScorebookScreen.TabList);
                        yield return Settle();
                        if (how == "nochallenges") yield return Shot("challenges-off");
                        var text = book.DebugText();
                        bool absent = book.DebugChallengeLines.Count == 0 && !text.Contains("TODAY") && !text.Contains("THIS WEEK") && text.Contains("IN A DUEL");
                        bool calendarAsSaid = how == "off" ? _campaign.Calendar == null : _campaign.Calendar?.ChallengesOn == false;
                        ok &= absent && calendarAsSaid;
                        notes.Add($"{how}: groups absent {absent} (calendar {(_campaign.Calendar == null ? "off" : $"on, challenges {_campaign.Calendar.ChallengesOn}")})");
                    }
                    _campaign.DebugSchedule("on");
                    Report($"12. the challenge groups: {string.Join("; ", notes)}", ok);
                }
            }

            // ---- 13. The economy page nets capsule deposits (JAK-153) ------------------------------------------------------------------------
            // Fails when: a deposit that came back counts as DP earned and spent, "Biggest source" is a deposit, the capsule's kinds show
            // as raw ledger keys, or the held and the lost deposits are not told apart. Twelve Tape-4-sized sittings on a scratch save:
            // ten finished (deposit back), one left (deposit lost), one open (deposit held). Raw, the deposits back (35,000) are the
            // biggest source; netted, the check's own 30,000 is.
            {
                book.Close();
                _campaign.Start(CampaignState.Starters[1]);
                var ep = _campaign.Profile!;
                foreach (var sc in _story.Scenes) Story.MarkSeen(ep, sc);
                int baseEarned = ep.DpEarned.Values.Sum(), baseSpent = ep.DpSpent.Values.Sum();
                const int seat = 1500, deposit = 3500, round = 2000, finish = 900;
                ep.Earn(Ledger.Debug, 30_000);
                bool paidAll = true;
                for (int i = 0; i < 12; i++)
                {
                    paidAll &= ep.Spend(Ledger.CapsuleEntry, seat) && ep.Spend(Ledger.CapsuleDeposit, deposit);
                    if (i < 10) { ep.Earn(Ledger.CapsuleRound, round); ep.Earn(Ledger.CapsuleFinish, finish); ep.Earn(Ledger.CapsuleDepositBack, deposit); }
                }
                var heldRun = new CapsuleRun { Box = "check", Level = 4, Deposit = deposit };
                var wasActive = ep.Capsule.Active;
                ep.Capsule.Active = heldRun; // in memory only: never saved
                book.Open("career");
                book.DebugOpenOnly("Economy");
                yield return Settle();
                yield return Shot("economy-deposits");
                var eco = book.DebugFigures.ToDictionary(f => f.key, f => Strip(f.text));
                var ecoText = book.DebugText();
                string EcoFig(string key) => eco.TryGetValue("read." + key, out var t) ? t : "(none)";
                var want = new (string key, int dp, string label)[]
                {
                    ("dpearned", baseEarned + 30_000 + 10 * (round + finish), "DP earned"),
                    ("dpspent", baseSpent + 12 * seat + 2 * deposit, "DP spent"),
                    ("dpbiggest", 30_000, "Biggest source: testing"),
                    ("earned." + Ledger.CapsuleRound, 10 * round, "From capsule round pay"),
                    ("earned." + Ledger.CapsuleFinish, 10 * finish, "From capsule finishes and prizes"),
                    ("spent." + Ledger.CapsuleEntry, 12 * seat, "On capsule seats"),
                    ("spent." + Ledger.CapsuleDeposit, deposit, "On capsule deposits lost or cut"),
                    ("spent." + ScorebookScreen.CapsuleDepositHeld, deposit, "On the capsule deposit Gus holds"),
                };
                var notes = want.Where(w => EcoFig(w.key) != N(w.dp) || !ecoText.Contains(w.label)).Select(w => $"{w.key} shows {EcoFig(w.key)} (want {N(w.dp)}, \"{w.label}\" {ecoText.Contains(w.label)})").ToList();
                bool noBack = !eco.ContainsKey("read.earned." + Ledger.CapsuleDepositBack) && !ecoText.Contains("deposits back") && !ecoText.Contains("capsule.");
                var ecoOver = book.DebugOverflow();
                Report($"13. the economy page nets capsule deposits: 12 sittings paid {paidAll}; {want.Length - notes.Count} of {want.Length} rows right{(notes.Count > 0 ? ": " + string.Join("; ", notes) : "")}; "
                       + $"no deposits-back source and no raw kind {noBack}; earned less spent = the ledger's net ({Strip(EcoFig("dpearned"))} - {Strip(EcoFig("dpspent"))}); {ecoOver.Count} overflowing",
                    paidAll && notes.Count == 0 && noBack && ecoOver.Count == 0
                    && (baseEarned + 30_000 + 10 * (round + finish)) - (baseSpent + 12 * seat + 2 * deposit) == ep.DpEarned.Values.Sum() - ep.DpSpent.Values.Sum());
                ep.Capsule.Active = wasActive;
                book.DebugOpenGroups(true);
            }

            book.Close();
            Debug.Log($"scorebook check: done ({bad} failed)");
            Application.Quit();
        }
    }
}

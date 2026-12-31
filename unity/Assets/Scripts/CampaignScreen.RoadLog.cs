using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The run's after-the-win panels, each duel's result and the Pilot's Log (CampaignScreen.Road has the rest of the run):
    /// the swap (keep your deck, take the one you beat or one off the wall), the boon offer, the result panel whose Continue
    /// plays the duel's scenes (a first clear's points at the Album and names no card), and the Log (every rental: flown,
    /// logged and its best rank, with the four milestone marks).
    /// </summary>
    public sealed partial class CampaignScreen
    {
        // ---- The swap -----------------------------------------------------------------------------------------------------------

        private void DrawSwap(RoadProgress a)
        {
            RoadPanel = "swap";
            var T = UiTheme.Current;
            var s = RoadProfile.Road;
            var road = RoadData;
            var choices = RoadPlay.SwapChoices(s, road);
            RoadText(_roadBody, 40, PanelTop, 1840, 44, "AFTER THE WIN: KEEP YOUR DECK, OR SWAP", TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, PanelTop + 44, 1840, 28, "Take the deck you beat, one off this town's wall, or keep flying yours. What you leave on the wall is passed up.",
                TextRole.Caption, T.TextMuted);
            var all = new List<(string slug, string where, string key, Action act)> { (a.Deck, "Keep flying it", "keep", () => SwapClicked(null)) };
            var stop = a.Route.Stop(a.Stop);
            foreach (var c in choices)
            {
                var slug = c;
                string where = a.Beaten.Count > 0 && a.Beaten[^1] == c ? "The deck you beat" : stop.Wall.Contains(c) ? "On the wall" : "Second Look";
                all.Add((slug, where, "swap:" + slug, () => SwapClicked(slug)));
            }
            float w = all.Count >= 4 ? 445 : 600, gap = 20;
            for (int i = 0; i < all.Count; i++)
            {
                var (slug, where, key, act) = all[i];
                var d = road.Deck(slug);
                var card = Ui.Box(_roadBody, 40 + i * (w + gap), PanelTop + 84, w, 560);
                Ui.Image(card, i == 0 ? T.RowWon : T.Panel);
                RoadText(card, 20, 16, w - 40, 30, where, TextRole.Small, i == 0 ? T.Good : T.Caption, strong: true);
                RoadArt.Pin(card, 20, 56, 110, d, s.Log.ContainsKey(slug));
                RoadText(card, 146, 60, w - 166, 40, DeckName(slug), TextRole.Subhead, T.Text, strong: true);
                if (d != null)
                {
                    RoadText(card, 146, 104, w - 166, 28, DeckFacts(d), TextRole.Small, T.TextSoft);
                    RoadText(card, 146, 134, w - 166, 28, StarLine(d), TextRole.Body, T.Gold);
                    if (d.How.Length > 0) Ui.FitOrScroll(Ui.Box(card, 20, 184, w - 40, 280), d.How, UiTheme.Size(TextRole.Small), UiTheme.Floor, T.TextMuted, TextAnchor.UpperLeft);
                }
                RoadButton(card, 20, 484, w - 40, 60, i == 0 ? "Keep it" : "Swap to it", key, act, primary: i == 0, role: TextRole.Subhead);
                RoadRows.Add($"swap {slug} | {where}");
            }
            _roadStatus.text = $"Kit plays the strongest deck you passed up. So pass carefully.";
        }

        private void SwapClicked(string? deck)
        {
            RoadPlay.Swap(RoadProfile.Road, RoadData, deck);
            _state.Save();
            DrawRoad();
        }

        // ---- The boon offer -----------------------------------------------------------------------------------------------------

        private void DrawBoon(RoadProgress a)
        {
            RoadPanel = "boon";
            var T = UiTheme.Current;
            var s = RoadProfile.Road;
            var road = RoadData;
            var offer = RoadPlay.BoonOffer(s, road);
            RoadText(_roadBody, 40, PanelTop, 1840, 44, "A BOON FOR THE ROAD: PICK ONE", TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, PanelTop + 44, 1840, 28, "Each boon works once a run.", TextRole.Caption, T.TextMuted);
            float w = 600, gap = 20;
            for (int i = 0; i < offer.Count; i++)
            {
                var id = offer[i];
                var boon = road.Boons.FirstOrDefault(b => b.Id == id);
                var card = Ui.Box(_roadBody, 40 + i * (w + gap), PanelTop + 84, w, 420);
                Ui.Pane(card, T.Panel);
                RoadText(card, 24, 20, w - 48, 44, boon?.Name ?? id, TextRole.Heading, T.Gold, strong: true);
                RoadText(card, 24, 70, w - 48, 120, boon?.Text ?? "", TextRole.Body, T.TextBody, TextAnchor.UpperLeft);
                // Some boons ask which: the toss's side, the Detour's seat, Second Look's deck.
                var targets = new List<(string label, string? target)>();
                if (id == "toss") targets = new List<(string, string?)> { ("Take it: go first", "first"), ("Take it: go second", "second") };
                else if (id == "detour") targets = new List<(string, string?)> { ("Reroll the low seat", "low"), ("Reroll the high seat", "high") };
                else if (id == "second")
                {
                    foreach (var d in a.Beaten.Skip(Math.Max(0, a.Beaten.Count - 2)).Where(d => d != a.Deck && road.Deck(d)?.Rentable == true))
                        targets.Add(($"Swap to {DeckName(d)}", d));
                    if (targets.Count == 0) targets.Add(("Take it", null));
                }
                else targets.Add(("Take it", null));
                for (int k = 0; k < targets.Count; k++)
                {
                    var (label, target) = targets[k];
                    var key = "boon:" + id + (target != null ? ":" + target : "");
                    RoadButton(card, 24, 220 + k * 70, w - 48, 60, label, key, () => BoonClicked(id, target), primary: i == 0 && k == 0, role: TextRole.Subhead);
                }
                RoadRows.Add($"boon {id} | {boon?.Name} | {boon?.Text}");
            }
            RoadButton(_roadBody, 40, PanelTop + 530, 420, 60, "No boon, thanks", "skip", () => BoonClicked(null, null));
            _roadStatus.text = "Then on to the next town.";
        }

        private void BoonClicked(string? boon, string? target)
        {
            // (Asked before the boon is taken: a route code's run posts nothing, and an offer is taken once.)
            bool posted = boon == "postcard" && RoadProfile.Road.Active is { Phase: RoadPhase.Boon, RouteCode: false } run
                          && run.BoonOffer.Contains(boon) && !run.BoonsUsed.Contains(boon);
            RoadPlay.TakeBoon(RoadProfile.Road, RoadData, boon, target);
            _state.Save();
            if (posted && !CampaignState.SecretsMutant("postcard")) _state.RaiseSecret("postcard"); // (shown on the campaign screen)
            DrawRoad();
        }

        // ---- A duel's result ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// After a road duel (recorded and saved by the controller): the result panel over the Road's screen; Continue plays its
        /// scenes (<paramref name="then"/>), then the run's next panel.
        /// </summary>
        public void OpenRoadResult(RoadDuelResult result, string opponent, Action then)
        {
            _roadPending = null;
            _roadResult = result;
            _roadResultWho = opponent;
            _roadResultNext = then;
            _roadTab = RoadTab.Run;
            OpenRoad();
        }

        private void DrawRoadResult()
        {
            RoadPanel = "result";
            var T = UiTheme.Current;
            var r = _roadResult!;
            var p = RoadProfile;
            var road = RoadData;
            var a = p.Road.Active;
            string head = r.RunCleared ? "RUN CLEARED!" : r.RunOver ? "THE RUN IS OVER" : r.Won ? "VICTORY" : r.Draw ? "DRAW" : "DEFEAT";
            var panel = Ui.Box(_roadBody, 360, 40, 1200, 820);
            Ui.Pane(panel, T.Panel);
            Ui.Image(Ui.Box(panel, 0, 0, 1200, 8), r.RunCleared || r.Won ? T.Gold : r.Draw ? T.Info : T.Bad).raycastTarget = false;
            RoadText(panel, 40, 30, 1120, 70, head, TextRole.Display, r.RunCleared || r.Won ? T.Gold : T.Text, TextAnchor.MiddleCenter, strong: true);
            var lines = new List<string>();
            if (_roadResultWho.Length > 0) lines.Add(r.Won ? $"You beat {_roadResultWho}." : r.Draw ? $"A draw with {_roadResultWho}." : $"{_roadResultWho} won.");
            if (r.MilesEarned > 0) lines.Add($"+{r.MilesEarned:N0} Miles ({p.Road.Miles:N0} now)");
            if (r.Draw) lines.Add("A draw costs nothing: the same seat again.");
            else if (!r.Won && !r.RunOver) lines.Add($"A strike: {r.StrikesLeft} left. The same seat again, with a fresh shuffle.");
            if (r.RunOver) lines.Add("No strikes left. The bus heads home.");
            if (r.Won && !r.RunCleared && a != null && a.Phase == RoadPhase.Duel && a.KitIndex == 1 && a.Route.Stop(6).Seats.FirstOrDefault()?.Deck2 is string second)
                lines.Add($"One down. Kit's next deck: {DeckName(second)}.");
            if (r.RunCleared)
            {
                lines.Add("Kit beaten at the end of the line.");
                if (r.NewLogDecks.Count > 0) lines.Add($"New in your Pilot's Log: {string.Join(", ", r.NewLogDecks.Select(DeckName))}");
                if (r.RankOpened is int opened) lines.Add($"Road Rank {opened} is open.");
                // A first clear's keepsake: named nowhere here. The Album's reveal is the moment.
                if (r.Keepsake != null) lines.Add("A card is waiting on the Road page of your Album.");
            }
            float y = 130;
            foreach (var l in lines)
            {
                RoadText(panel, 60, y, 1080, 44, l, TextRole.Subhead, l.StartsWith("A card is waiting") ? T.GoldSoft : T.Text, TextAnchor.MiddleCenter);
                RoadRows.Add("result | " + l);
                y += 52;
            }
            var go = RoadButton(panel, 400, 700, 400, 70, "Continue", "continue", ResultContinue, primary: true, role: TextRole.Heading);
            PadFocusSoon((RectTransform)go.transform); // the result waits on its Continue, the Highlight frame on it (C4c)
            _roadStatus.text = r.RunCleared ? "Kit: Six towns, six decks you'd never shuffled, and you still beat me." : "";
        }

        /// <summary>A recorded road duel whose result panel hasn't shown yet (its 2 s wait cut short): the next OpenRoad shows it first.</summary>
        private (RoadDuelResult result, string who)? _roadPending;

        /// <summary>The controller, as soon as a road duel is recorded: its result waits here until a result panel shows it.</summary>
        public void RoadResultPending(RoadDuelResult result, string opponent) => _roadPending = (result, opponent);

        private void ResultContinue()
        {
            var next = _roadResultNext;
            _roadResult = null;
            _roadResultNext = null;
            _roadResultWho = "";
            _state.RoadSettled = null;
            if (next != null) { HideRoad(); next(); }
            else DrawRoad();
        }

        // ---- The Pilot's Log ----------------------------------------------------------------------------------------------------

        private void DrawLog()
        {
            RoadPanel = "log";
            var T = UiTheme.Current;
            var p = RoadProfile;
            var road = RoadData;
            var s = p.Road;
            var rentals = road.Pool.Where(d => d.Rentable).OrderBy(d => d.Era).ThenBy(d => DeckName(d.Slug), StringComparer.Ordinal).ToList();
            int logged = rentals.Count(d => s.Log.ContainsKey(d.Slug)), reachable = road.Pool.Count(d => d.Rentable && d.Reachable);
            int flown = rentals.Count(d => s.EverHeld.Contains(d.Slug));
            RoadText(_roadBody, 40, 10, 900, 44, "THE PILOT'S LOG", TextRole.Heading, T.LibraryGold, strong: true);
            RoadText(_roadBody, 40, 54, 900, 28, "A deck is logged when you beat Kit holding it. Its pin gets a gold rim at Mabel's.", TextRole.Caption, T.TextMuted);
            RoadText(_roadBody, 40, 86, 900, 30, $"Logged: <b>{logged}</b> of {rentals.Count} · flown: {flown}", TextRole.Body, T.Text);
            // The four milestone marks (10, 25, 50, every reachable deck): the Log's posters.
            float x = 980;
            foreach (var (n, label) in new[] { (10, "10"), (25, "25"), (50, "50"), (Math.Max(1, reachable), $"All {reachable}") })
            {
                bool got = logged >= n;
                var mark = Ui.Box(_roadBody, x, 20, 210, 84);
                Ui.Image(mark, got ? T.GoldWash : T.Inset);
                Ui.Image(Ui.Box(mark, 0, 0, 210, 4), got ? T.Gold : T.Divider).raycastTarget = false;
                RoadText(mark, 0, 6, 210, 42, label, TextRole.Heading, got ? T.Gold : T.TextDim, TextAnchor.MiddleCenter, strong: true);
                RoadText(mark, 0, 48, 210, 30, got ? "Reached: a poster" : $"{Math.Max(0, n - logged)} to go", TextRole.Caption, got ? T.GoldSoft : T.TextDim, TextAnchor.MiddleCenter);
                RoadRows.Add($"mark {label} | {(got ? "reached" : "not yet")}");
                x += 226;
            }
            var viewport = Ui.Box(_roadBody, 40, 124, 1840, 786);
            Ui.Image(viewport, T.Scrim.WithAlpha(0.001f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect("Decks", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            const float tw = 172, th = 196, gap = 12;
            int perRow = 10, rows = (rentals.Count + perRow - 1) / perRow;
            content.sizeDelta = new Vector2(0, Math.Max(786, rows * (th + gap)));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            for (int i = 0; i < rentals.Count; i++)
            {
                var d = rentals[i];
                bool isLogged = s.Log.TryGetValue(d.Slug, out var best), wasFlown = s.EverHeld.Contains(d.Slug), met = s.EverBeaten.Contains(d.Slug);
                var tile = Ui.Box(content, (i % perRow) * (tw + gap), (i / perRow) * (th + gap), tw, th);
                Ui.Image(tile, isLogged ? T.GoldWash : wasFlown ? T.RowWon : T.Inset);
                RoadArt.Pin(tile, (tw - 96) / 2, 8, 96, d, isLogged, dim: !isLogged && !wasFlown && !met);
                RoadText(tile, 8, 108, tw - 16, 44, DeckName(d.Slug), TextRole.Caption, isLogged || wasFlown ? T.Text : T.TextDim, TextAnchor.MiddleCenter);
                var state = isLogged ? $"Logged · RR{best}" : wasFlown ? "Flown" : met ? "Met" : "Not yet";
                RoadText(tile, 8, 156, tw - 16, 30, state, TextRole.Caption, isLogged ? T.Gold : wasFlown ? T.Good : T.TextDim, TextAnchor.MiddleCenter);
                RoadRows.Add($"log {d.Slug} | {state}");
            }
            _roadStatus.text = s.BusStage >= 4 ? "The Log wall is up in the back of the bus." : "Beat Kit holding a deck to log it.";
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Scorebook's Accomplishments tab (spec 9.2): Gus's board button, the filter, and the list by scope (in a duel, over
    /// a career). While the calendar's challenges run, "TODAY · &lt;weekday&gt;" (today's daily) and "THIS WEEK" (the weeklies, the
    /// week's duels and DP) come first, under the All filter only, outside the filter's counts (CALENDAR-SPEC 7, 10); without
    /// them there is no day or week group. A "Found N secrets here" row ends a group only when N &gt; 0. Found secrets (JAK-60)
    /// have a row of their own (<see cref="SecretRow"/>) and "Back pages · N found" on the top row. The filter counts the rows it
    /// lists, so found secrets too; no header or "of N" counts them, and an unfound one is listed and counted nowhere.
    /// </summary>
    public sealed partial class ScorebookScreen
    {
        public const string EmptyEarned = "Nothing earned yet. Win a duel in style and Gus will mark it.";
        public const string EmptyNotYet = "Every line is ticked. Gus is out of things to write.";
        public const string EmptyBounties = "Gus's board: no bounties claimed yet";
        public const string NotYet = "Not yet";

        public enum Filter { All, Earned, NotYet }
        private static Filter _filter = Filter.All;

        /// <summary>The list's rows as drawn: id, the row's rect and its background.</summary>
        private readonly List<(string id, RectTransform row, Image back)> _rows = new List<(string, RectTransform, Image)>();
        private string? _highlighted;
        private (int all, int earned, int notYet) _counts;

        private static bool IsEarned(Profile p, AccDef d) =>
            p.Career.Earned.TryGetValue(d.Id, out var rec) && (rec.Times > 0 || rec.Tier > 0);

        private void BuildList()
        {
            var T = UiTheme.Current;
            var p = Shown;
            var acc = Acc;
            var listed = acc.Listed(p);
            // The filter's labels count what it lists: a found secret with the rest, never an unfound one. (Mutants: filterlabel leaves
            // the found ones out; filterleak counts the unfound.)
            var labelled = listed.Where(d => !d.Hidden || !CampaignState.SecretsMutant("filterlabel")).ToList();
            if (CampaignState.SecretsMutant("filterleak")) labelled.AddRange(acc.All.Where(d => d.Hidden && !listed.Contains(d)));
            _counts = (labelled.Count, labelled.Count(d => IsEarned(p, d)), labelled.Count(d => !IsEarned(p, d)));
            // The headers' "of N" count no secret. (-secretsmutant count: they do, as before the secrets.)
            var counted = listed.Where(d => !d.Hidden || CampaignState.DebugSecretsMutant == "count").ToList();
            _highlighted = null;
            // (A focus on a challenge row needs the groups: they draw under All only.)
            if (_focusId != null && _filter != Filter.All && Acc.Find(_focusId) is AccDef fd && fd.Scope is AccScope.Day or AccScope.Week) _filter = Filter.All;

            // Gus's board: claimed of all, opens the Bounties board.
            int claimed = 0, total = 0;
            bool boardUp = false;
            if (_state?.Profile != null)
            {
                var all = _state.Unlocks.Bounties.All;
                total = all.Count;
                claimed = all.Count(b => p.Unlocks.Contains("bounty:" + b.Id));
                boardUp = _state.Unlocks.BountiesOpen(p);
            }
            var board = Ui.BoxButton(_root!, 40, 190, 600, 44, "", () => BountiesClicked?.Invoke(), TextRole.Label);
            board.GetComponentInChildren<Text>().gameObject.SetActive(false);
            Line((RectTransform)board.transform, 16, 0, 568, 44, (claimed > 0 ? $"Gus's board: {claimed} of {total} bounties claimed" : EmptyBounties) + " ›",
                TextRole.Label, boardUp ? T.Text : T.TextFaint);
            board.interactable = boardUp;
            if (!boardUp) board.targetGraphic.color = T.ButtonOff;

            int foundSecrets = Secrets.FoundCount(p, acc);
            if (foundSecrets > 0) Line(_root!, 680, 190, 720, 44, $"Back pages · {N(foundSecrets)} found", TextRole.Label, T.Gold, strong: true);

            // The filter, from x 1440: All, Earned, Not yet (with their counts).
            var filters = new[] { (Filter.All, $"All ({_counts.all})"), (Filter.Earned, $"Earned ({_counts.earned})"), (Filter.NotYet, $"Not yet ({_counts.notYet})") };
            for (int i = 0; i < filters.Length; i++)
            {
                var f = filters[i].Item1;
                var button = Ui.BoxButton(_root!, 1440 + i * 150, 190, 140, 44, filters[i].Item2, () => SetFilter(f), TextRole.Label);
                button.targetGraphic.color = _filter == f ? T.TabOn : T.Button;
            }

            var content = Scroller(_root!, 40, 250, 1840, 780);
            const float W = 1824;
            float y = 0;
            bool any = false;
            // Stage 2 (CALENDAR-SPEC 7, 10): TODAY and THIS WEEK above IN A DUEL while the calendar's challenges run, under All.
            _challengeLines.Clear();
            _challengeRows.Clear();
            if (_filter == Filter.All) y = ChallengeGroups(content, y, p);
            foreach (var scope in new[] { AccScope.Duel, AccScope.Career })
            {
                var group = listed.Where(d => d.Scope == scope).ToList();
                // Found by something you did on a screen (JAK-60): after the career ones, in no number of the header's.
                var events = scope == AccScope.Career && !CampaignState.SecretsMutant("eventgroup")
                    ? listed.Where(d => d.Scope == AccScope.Event).ToList() : new List<AccDef>();
                group.AddRange(events);
                if (group.Count == 0) continue; // a scope with nothing listed (the day and week ones until the calendar runs) is absent
                var open = counted.Where(d => d.Scope == scope).ToList();
                string header;
                if (scope == AccScope.Career)
                {
                    int tiers = open.Sum(d => d.Tiers.Count), reached = open.Sum(d => Math.Min(acc.Progress(p, d).tier, d.Tiers.Count));
                    header = $"OVER A CAREER · {reached} of {tiers} tiers";
                }
                else
                {
                    string name = scope == AccScope.Duel ? "IN A DUEL" : scope == AccScope.Day ? "TODAY" : "THIS WEEK";
                    header = $"{name} · {open.Count(d => IsEarned(p, d))} of {open.Count} earned";
                }
                Line(content, 8, y, W - 16, 44, header, TextRole.Caption, T.Gold, strong: true);
                y += 46;
                foreach (var d in group)
                {
                    bool earned = IsEarned(p, d);
                    if (_filter == Filter.Earned && !earned || _filter == Filter.NotYet && earned) continue;
                    y = d.Hidden ? SecretRow(content, y, p, d, _rows.Count) : AccRow(content, y, p, d, earned, _rows.Count);
                    any = true;
                }
                int secrets = acc.FoundSecrets(p, scope) + events.Count;
                if (secrets > 0)
                {
                    Line(content, 16, y, W - 32, 36, secrets == 1 ? "Found 1 secret here" : $"Found {secrets} secrets here", TextRole.Small, T.TextSoft);
                    y += 40;
                }
                y += 12;
            }
            if (!any && _filter != Filter.All)
            {
                Line(content, 16, y, W - 32, 40, _filter == Filter.Earned ? EmptyEarned : EmptyNotYet, TextRole.Body, T.TextDim);
                y += 48;
            }
            ContentHeight(y + 20);

            if (_focusId != null) Focus(_focusId);
        }

        /// <summary>One row, 64 high: name (and tier), condition, reward, state. Returns the y after it.</summary>
        private float AccRow(RectTransform content, float y, Profile p, AccDef d, bool earned, int index)
        {
            var T = UiTheme.Current;
            const float W = 1824;
            var row = Ui.Box(content, 0, y, W, 64);
            var back = Ui.Image(row, index % 2 == 0 ? T.RowA : T.RowB);
            back.raycastTarget = false;
            if (earned) Ui.Image(Ui.Box(row, 0, 0, 6, 64), T.GoodStripe).raycastTarget = false;
            bool career = d.Scope == AccScope.Career;
            var (tier, value, next) = career ? Acc.Progress(p, d) : (0, 0, 0);
            string name = career && tier > 0 ? $"{d.Name} {Accomplishments.Roman(tier)}" : d.Name;
            Line(row, 16, 0, 360, 64, name, TextRole.Subhead, earned ? T.Text : T.TextSoft, plain: true, strong: true);
            Line(row, 388, 0, 740, 64, d.Text, TextRole.Body, T.TextSoft, plain: true, min: TextRole.Small);
            Line(row, 1140, 0, 240, 64, RewardText(d, tier), TextRole.Label, T.GoldSoft);
            if (career)
            {
                // Pips: one a tier (four, or five for Victor), lit when reached.
                for (int i = 0; i < d.Tiers.Count; i++)
                    Ui.Image(Ui.Box(row, 1392 + i * 20, 25, 14, 14), i < tier ? T.Good : T.Well).raycastTarget = false;
                string state = next > 0 ? $"{N(value)} / {N(next)}" : $"Done · {N(value)}";
                Figure(row, 1500, 0, 312, 64, "progress." + d.Id, state, TextRole.Small, tier > 0 ? T.Text : T.TextFaint);
            }
            else if (earned && p.Career.Earned.TryGetValue(d.Id, out var rec))
            {
                string first = Day(rec.First, !rec.First.StartsWith(DateTime.Today.Year.ToString()));
                string state = rec.Times <= 1 ? (first.Length > 0 ? $"Earned {first}" : "Earned")
                    : first.Length > 0 ? $"Earned {N(rec.Times)} times · first {first}" : $"Earned {N(rec.Times)} times";
                Line(row, 1392, 0, 420, 64, state, TextRole.Small, T.Good, TextAnchor.MiddleRight);
            }
            else Line(row, 1392, 0, 420, 64, NotYet, TextRole.Small, T.TextFaint, TextAnchor.MiddleRight);
            _rows.Add((d.Id, row, back));
            return y + 66;
        }

        /// <summary>
        /// A found secret's row, 64 high (JAK-60): Gus's seal, the name, the condition with the note under it (one line; the whole
        /// note is in the row's tooltip), what it gave in a word, and the day it was found. Never times, pips or progress.
        /// </summary>
        private float SecretRow(RectTransform content, float y, Profile p, AccDef d, int index)
        {
            var T = UiTheme.Current;
            const float W = 1824;
            var row = Ui.Box(content, 0, y, W, 64);
            row.name = "SecretRow";
            var back = Ui.Image(row, index % 2 == 0 ? T.RowA : T.RowB); // (takes the pointer, for the tooltip; the wheel goes on to the list)
            var tip = row.gameObject.AddComponent<TipOnHover>();
            tip.Title = d.Name;
            tip.Body = d.HiddenHint;
            Ui.Image(Ui.Box(row, 0, 0, 6, 64), T.GoodStripe).raycastTarget = false;
            SecretSeal.Draw(row, 16, 18, 28);
            Line(row, 52, 0, 324, 64, d.Name, TextRole.Subhead, T.Text, plain: true, strong: true);
            Line(row, 388, 4, 740, 32, d.Text, TextRole.Body, T.TextSoft, plain: true, min: TextRole.Small);
            var note = Line(row, 388, 36, 740, 26, d.HiddenHint, TextRole.Caption, T.TextSoft, plain: true);
            if (CampaignState.DebugSecretsMutant == "long") Ui.Plain(note, d.HiddenHint); // (the mutant: never cut to its line)
            Line(row, 1140, 0, 240, 64, _state?.SecretRewardWord(d) ?? "", TextRole.Label, T.GoldSoft);
            string day = p.Career.Earned.TryGetValue(d.Id, out var rec) ? Day(rec.First) : "";
            Line(row, 1392, 0, 420, 64, day.Length > 0 ? $"Found {day}" : "Found", TextRole.Small, T.Good, TextAnchor.MiddleRight);
            _rows.Add((d.Id, row, back));
            return y + 66;
        }

        // ---- Today's and this week's challenges (read only: the engine chooses, holds and pays) ---------------------------------

        public const string WeekliesLater = "Weekly challenges start Monday";
        public const string NoDaily = "No challenge on Gus's board today.";

        /// <summary>The challenge groups' texts as drawn (headers and rows: "name | text | prize | state"), for checks.</summary>
        private readonly List<string> _challengeLines = new List<string>();
        public IReadOnlyList<string> DebugChallengeLines => _challengeLines;
        /// <summary>The challenge rows as drawn (an Accomplishment card's Scorebook button focuses them as it does the others).</summary>
        private readonly List<(string id, RectTransform row, Image back)> _challengeRows = new List<(string, RectTransform, Image)>();

        /// <summary>
        /// "TODAY · Tuesday" with today's daily, then "THIS WEEK · 14 of 20 duels · 600 of 1,500 DP" with the five weeklies
        /// ("Weekly challenges start Monday" before the save's first Monday). Nothing while no calendar runs with its challenges
        /// on, or for a save that isn't the calendar's. Returns the y after them.
        /// </summary>
        private float ChallengeGroups(RectTransform content, float y, Profile p)
        {
            if (_state == null || !ReferenceEquals(p, _state.Profile) || _state.Calendar is not GameCalendar c || !c.ChallengesOn) return y;
            var T = UiTheme.Current;
            const float W = 1824;
            var acc = Acc;
            float Header(string text)
            {
                Line(content, 8, y, W - 16, 44, text, TextRole.Caption, T.Gold, strong: true);
                _challengeLines.Add(text);
                return y + 46;
            }
            float Note(string text)
            {
                Line(content, 16, y, W - 32, 40, text, TextRole.Body, T.TextSoft);
                _challengeLines.Add(text);
                return y + 48;
            }
            int index = 0;
            y = Header($"TODAY · {GameCalendar.DayName(c.Weekday)}");
            if (acc.DailyDef(c) is AccDef daily)
                y = ChallengeRow(content, y, p, c, daily, index++);
            else y = Note(NoDaily);
            y += 12;
            if (c.WeekliesOpen)
            {
                y = Header($"THIS WEEK · {N(Math.Min(c.DuelsThisWeek, c.WeeklyMin))} of {N(c.WeeklyMin)} duels · {N(acc.PaidThisWeek(p, c))} of {N(c.WeekCap)} DP");
                foreach (var w in acc.Weeklies.Where(w => !w.Hidden)) y = ChallengeRow(content, y, p, c, w, index++);
            }
            else
            {
                y = Header("THIS WEEK");
                y = Note(WeekliesLater);
            }
            return y + 12;
        }

        /// <summary>One challenge row, 64 high: name, its text: line, the prize, and open / met, pays after N more duels / paid.</summary>
        private float ChallengeRow(RectTransform content, float y, Profile p, GameCalendar c, AccDef d, int index)
        {
            var T = UiTheme.Current;
            const float W = 1824;
            var row = Ui.Box(content, 0, y, W, 64);
            var back = Ui.Image(row, index % 2 == 0 ? T.RowA : T.RowB);
            back.raycastTarget = false;
            var stateOf = Acc.StateOf(p, c, d);
            if (stateOf == Accomplishments.ChallengeState.Paid) Ui.Image(Ui.Box(row, 0, 0, 6, 64), T.GoodStripe).raycastTarget = false;
            bool day = d.Scope == AccScope.Day;
            int more = Math.Max(1, day ? c.DailyMin - c.DuelsToday : c.WeeklyMin - c.DuelsThisWeek);
            var (state, color) = stateOf switch
            {
                Accomplishments.ChallengeState.Paid => ("Paid", T.Good),
                Accomplishments.ChallengeState.Held => ($"Met, pays after {CampaignState.MoreDuels(more)}", T.GoldSoft),
                _ => ("Open", T.TextFaint),
            };
            var prize = RewardText(d, 0);
            Line(row, 16, 0, 360, 64, d.Name, TextRole.Subhead, stateOf == Accomplishments.ChallengeState.Paid ? T.Text : T.TextSoft, plain: true, strong: true);
            Line(row, 388, 0, 740, 64, d.Text, TextRole.Body, T.TextSoft, plain: true, min: TextRole.Small);
            Line(row, 1140, 0, 240, 64, prize, TextRole.Label, T.GoldSoft);
            Line(row, 1392, 0, 420, 64, state, TextRole.Small, color, TextAnchor.MiddleRight);
            _challengeLines.Add($"{d.Name} | {d.Text} | {prize} | {state}");
            _challengeRows.Add((d.Id, row, back));
            return y + 66;
        }

        /// <summary>
        /// The reward column: a feat's first pay ("250 DP · then 25" when it repeats, "Title"), a career line's next tier
        /// ("100 DP", "1 token + title", "1,500 DP + poster"); "-" once every tier is paid. A scene is named when it's all there is.
        /// </summary>
        internal static string RewardText(AccDef d, int tier)
        {
            if (d.Scope == AccScope.Career)
                return tier < d.Pays.Count ? Rewards(d.Pays[tier]) : "-";
            var first = d.Pays.Count > 0 ? Rewards(d.Pays[0]) : "-";
            var repeat = d.Repeat.FirstOrDefault(r => r.Kind == "dp");
            return repeat != null ? $"{first} · then {N(repeat.Amount)}" : first;
        }

        private static string Rewards(IReadOnlyList<AccReward> rewards)
        {
            var parts = new List<string>();
            foreach (var r in rewards)
                switch (r.Kind)
                {
                    case "dp": parts.Add($"{N(r.Amount)} DP"); break;
                    case "tokens": parts.Add(r.Amount == 1 ? "1 token" : $"{N(r.Amount)} tokens"); break;
                    case "title": parts.Add(parts.Count == 0 ? "Title" : "title"); break;
                    case "poster": parts.Add(parts.Count == 0 ? "Poster" : "poster"); break;
                    case "album": parts.Add(parts.Count == 0 ? "Album page" : "album page"); break;
                    case "keepsake": parts.Add(parts.Count == 0 ? "Keepsake" : "keepsake"); break;
                    case "scene": break;
                }
            return parts.Count == 0 ? (rewards.Any(r => r.Kind == "scene") ? "Scene" : "-") : string.Join(" + ", parts);
        }

        private void SetFilter(Filter f)
        {
            _filter = f;
            _focusId = null;
            Build();
        }

        /// <summary>Scrolls a row into view (centred where it can be) and draws it in the Good colour for 1.5 s.</summary>
        private void Focus(string id)
        {
            var found = _rows.FirstOrDefault(r => r.id == id);
            if (found.row == null) found = _challengeRows.FirstOrDefault(r => r.id == id);
            if (found.row == null && _filter != Filter.All)
            {
                // The row is filtered out: show everything, then find it.
                _filter = Filter.All;
                Build();
                return;
            }
            if (found.row == null) return;
            Canvas.ForceUpdateCanvases();
            float top = -found.row.anchoredPosition.y, viewport = _viewport != null ? _viewport.rect.height : 780;
            ScrollTo(top - (viewport - found.row.rect.height) / 2);
            _highlighted = id;
            StartCoroutine(Glow(found.back, found.back.color));
        }

        private IEnumerator Glow(Image back, Color was)
        {
            var T = UiTheme.Current;
            back.color = Color.Lerp(was, T.Good, 0.25f); // (light enough that the row's own Good words, "Found 3 Dec 2026", still read on it)
            yield return new WaitForSecondsRealtime(1.5f);
            if (back != null) back.color = was;
            _highlighted = null;
        }

        // ---- For checks -------------------------------------------------------------------------------------------------

        public void DebugSetFilter(Filter f) => SetFilter(f);

        /// <summary>The filter's counts as the buttons show them (all, earned, not yet), and the rows the list shows now.</summary>
        public (int all, int earned, int notYet) DebugFilterCounts => _counts;
        public IReadOnlyList<string> DebugRowIds => _rows.Select(r => r.id).ToList();

        /// <summary>The row drawn in the Good colour now ("" for none), and whether it's wholly inside the list's viewport.</summary>
        public (string id, bool inView) DebugFocus
        {
            get
            {
                if (_highlighted == null || _viewport == null) return ("", false);
                var row = _rows.FirstOrDefault(r => r.id == _highlighted).row ?? _challengeRows.FirstOrDefault(r => r.id == _highlighted).row;
                if (row == null) return (_highlighted, false);
                Canvas.ForceUpdateCanvases();
                var corners = new Vector3[4];
                row.GetWorldCorners(corners);
                var view = new Vector3[4];
                _viewport.GetWorldCorners(view);
                bool inside = corners[0].y >= view[0].y - 1 && corners[1].y <= view[1].y + 1;
                return (_highlighted, inside);
            }
        }
    }
}

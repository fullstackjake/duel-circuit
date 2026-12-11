using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;
using Ygo.Engine.Interactive;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The editor's deck area (EDITOR-REDESIGN-SPEC 5.2, part 2-0): the Main / Extra / Side grids, their drop zones and
    /// headers, the problems block, the charts and the tiles' badges.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private static readonly Vector2 DeckCard = new Vector2(62, 90);

        private void BuildDeckArea()
        {
            var T = UiTheme.Current;
            // Drop zones sit behind the cards and never take clicks; they light up while something is dragged over them.
            AddZone(Zone.Main, 406, 148, 998, 390, ZoneIdle);
            AddZone(Zone.Extra, 406, 560, 998, 100, ZoneIdle);
            AddZone(Zone.Side, 406, 684, 998, 100, ZoneIdle);
            // (JAK-87 stage 1: 8 lower and 4 shorter, overflowing, so its letters start under the context row's bars at 100..136; the
            // grid still starts at 152. Stage 2 moves it to 140 with the grid, EDITOR-REDESIGN-SPEC 4.)
            _mainHeader = Label(410, 134, 980, 18, "", 15);
            _mainHeader.verticalOverflow = VerticalWrapMode.Overflow;
            _extraHeader = Label(410, 538, 980, 22, "", 15);
            _sideHeader = Label(410, 662, 980, 22, "", 15);
            _cardsLayer = Box(_root, 0, 0, 1920, 1080);
            _charts = Box(_root, 410, 792, 980, 112);
            Ui.Image(_charts, T.Panel);
            _problems = Label(410, 912, 980, 160, "", 14, TextAnchor.UpperLeft);
            _problems.supportRichText = true;
            // Over it, a target per problem line that names a card (DeckEditor.Feedback): the block itself never moves.
            _problemLinks = Box(_root, 410, 912, 980, 160);
            _problemLinks.name = "ProblemLinks";
        }

        private void RefreshDeck()
        {
            var T = UiTheme.Current;
            for (int i = _cardsLayer.childCount - 1; i >= 0; i--) Destroy(_cardsLayer.GetChild(i).gameObject);
            _deckViews.Clear();
            _offHome.Clear();

            var banlist = _banlists[_banIndex];
            _banLabel.text = Format != null && Format.Pool.Length > 0
                ? $"Ban list: {banlist.Name}  <size=14><color={T.TextDimHex}>(this cup: cards out by {Format.Pool})</color></size>"
                : banlist.Date.Length > 0 && DeckRules.FormatEnd(banlist, _banlists) is string end && end.Length > 0
                ? $"Ban list: {banlist.Name}  <size=14><color={T.TextDimHex}>(format until {end})</color></size>" : $"Ban list: {banlist.Name}";
            _banLabel.supportRichText = true;
            // One line between its arrows: shrinks to the floor, then ends in "…" (its tooltip has it whole).
            if (!_banLabel.TryGetComponent<TipOnHover>(out var banTip)) { banTip = _banLabel.gameObject.AddComponent<TipOnHover>(); banTip.Title = "Ban list"; _banLabel.raycastTarget = true; }
            var banFull = _banLabel.text;
            _banLabel.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_banLabel, UiTheme.Floor);
            ShowTip(banTip, banFull, _banLabel.text != banFull);
            // Always on: the full text when it's cut, then how to open the menu (EDITOR-BUNDLE-UI 1.1).
            banTip.Body = (banTip.Body.Length > 0 ? banTip.Body + "\n\n" : "") + "Click or press L to pick a list.";
            banTip.enabled = true;
            var problems = DeckRules.Validate(_deck, EffectiveList, _cards);
            if (OwnedCards != null) problems.AddRange(CollectionRules.Validate(_deck, OwnedCards, _cards));
            // Cards that weren't out yet in the list's format (in the campaign only when it's era-limited).
            var formatEnd = PoolEnd(banlist);
            if (OwnedCards == null || (EraLimited?.Invoke() ?? true) || Format != null)
                problems.AddRange(DeckRules.Releases(_deck, banlist, formatEnd, CardFoil.Printings, _cards));
            // The cards a problem names wear a red badge in the grids (spec part E).
            _problemKeys.Clear();
            foreach (var p in problems) if (p.Code != 0) _problemKeys.Add(Key(p.Code));

            // The copy each slot plays (the deck's picks honoured) and the tiles' pick chips, once a redraw (DeckEditor.Copies).
            AssignForPicks();
            ShowCopiesButton();
            Grid(_deck.Main, DeckSection.Main, 152, 4);
            Grid(_deck.Extra, DeckSection.Extra, 564, 1);
            Grid(_deck.Side, DeckSection.Side, 688, 1);
            ShowHeaders(); // "Main 40" and what's in it, with a change's "(+1)" (DeckEditor.Feedback)

            var analysis = Analysis();
            // Free play's "No limits" checks only the deck's size and 3 copies: with no problems it says so in amber (no list
            // is picked); a real list, and the campaign's No limits, read green.
            _problems.text = problems.Count == 0
                ? OwnedCards == null && banlist.Name == Banlist.None.Name
                    ? $"<color={T.WarnHex}>No ban list picked ({banlist.Name}): only deck size and 3 copies are checked. Click Ban list above or press L to pick one.</color>"
                    : $"<color={T.GoodHex}>This deck is legal under {banlist.Name}.</color>"
                : string.Join("\n", problems.Take(7).Select(p => $"<color={T.BadHex}>•</color> {p.Message}"))
                  + (problems.Count > 7 ? $"\n...and {problems.Count - 7} more." : "");
            var shownProblems = problems.Count == 0 ? new List<DeckProblem>() : problems.Take(7).ToList();
            // Original-text slots you don't own enough original copies of: they play current text (spec 4.4, D3: a note).
            if (OwnedCards != null && CollectionRules.TextShortfalls(_deck, OwnedCards, _versions.TextRows, _cards) is { Count: > 0 } shortfalls)
                _problems.text += "\n" + string.Join("\n", shortfalls.Take(3).Select(p => $"<color={T.WarnHex}>•</color> {p.Message}."))
                                  + (shortfalls.Count > 3 ? $"\n...and {shortfalls.Count - 3} more short of original copies." : "");
            var body = _problems.text; // the problems (and notes) after it; everything else goes before
            _problems.text = analysis + _problems.text;
            if (OwnedCards != null && PassAllowance != null && _deck.Note("loaner").Length == 0)
                _problems.text = $"<color={T.GoldHex}>Ban Passes: {BanPasses.Used(_deck, banlist, _cards, NoPass)} of {Passes} used</color>  <size=14><color={T.TextDimHex}>(select a limited card, then + Pass)</color></size>\n" + _problems.text;
            // Historic recipes carry their story: when it was played, how it worked, and why it mattered.
            // (A part a deck doesn't note, like a starter's tier, is left out.)
            if (_deck.Note("era").Length > 0)
            {
                var story = $"<b>{_deck.Note("era")}{(_deck.Note("tier").Length > 0 ? " · " + _deck.Note("tier") : "")}</b>\n";
                if (_deck.Note("about").Length > 0) story += $"<b>How it worked:</b> {_deck.Note("about")}\n";
                if (_deck.Note("why").Length > 0) story += $"<b>Why it mattered:</b> {_deck.Note("why")}\n";
                if (_deck.Note("source").Length > 0) story += $"<color={T.TextDimHex}>{_deck.Note("source")}</color>\n";
                _problems.text = story + "\n" + _problems.text;
            }
            // The problem lines that name a card become links; they start after what was put before them (story, passes, analysis).
            int ahead = _problems.text.Length - body.Length;
            ShowProblemLinks(shownProblems, ahead <= 0 ? 0 : _problems.text.Substring(0, ahead).Count(c => c == '\n'));

            DrawCharts();
            var names = OpenableDecks;
            _openIndex = Mathf.Clamp(_openIndex, 0, Math.Max(0, names.Count - 1));
            _openLabel.text = names.Count == 0 ? "(no decks)" : DeckLabel(names[_openIndex]);
            ShowOdds();
            ShowOpponent();
            ShowResults(); // copy counts on results change with the deck
            if (_selected != null) ShowDetail(_selected);
        }

        private void Grid(List<uint> codes, DeckSection section, float top, int rows)
        {
            int perRow = 15;
            var limits = _banlists[_banIndex];
            for (int i = 0; i < codes.Count && i < perRow * rows; i++)
            {
                int index = i;
                var info = _cards.Get(codes[i]);
                var x = 410 + (i % perRow) * 66 + DeckCard.x / 2;
                var y = top + (i / perRow) * 96 + DeckCard.y / 2;
                var card = info == null ? new FieldCard { Code = codes[i] } : new FieldCard
                {
                    Code = info.Code, Type = info.Type, Level = info.Level, Rank = info.Level, Attack = info.Attack,
                    Defense = info.Defense, LinkRating = info.Level, Position = Ygo.Engine.Position.FaceUpAttack, IsPublic = true,
                };
                // Click to focus (pointing only lifts it): DeckEditor.Focus.
                var view = CardView.Create(_cardsLayer, new Vector2(x - 960, 540 - y), DeckCard, card, info, 0, true,
                    null, offField: true, highlight: _deck.Starters.Contains(Banlist.BaseCode(codes[index], _cards)), fit: CardFit.Badged);
                view.EditorMode(button => ClickDeck(section, index, button));
                _deckViews.Add((section, index, view, ((RectTransform)view.transform).anchoredPosition));
                int allowed = limits.Allowed(codes[i], _cards);
                // A card a Ban Pass lets in shows a gold P instead of its limit.
                var baseCode = Banlist.BaseCode(codes[i], _cards);
                // A card a problem names (over its limit, Forbidden, not out yet, not owned, wrong section) wears a red badge:
                // its limit when it's over a limit of 1 or 2, X when Forbidden, ! for the rest (spec part E).
                if (_problemKeys.Contains(baseCode)) Badge(view.transform, ProblemBadge(baseCode), ProblemRed);
                else if (allowed < 3 && OwnedCards != null && BanPasses.Of(_deck).Contains(baseCode) && NoPass?.Contains(baseCode) != true) Badge(view.transform, "P", Ui.Hex("#C9A227"));
                else if (allowed < 3) Badge(view.transform, allowed == 0 ? "X" : allowed.ToString(), allowed == 0 ? ProblemRed : Ui.Hex("#E3A21A"));
                // A slot playing a picked copy: a blue ✓ top right; one whose pick is away or gone: an amber ! (DeckEditor.Copies).
                if (section != DeckSection.Side) PickChip(view.transform, section == DeckSection.Main ? index : _deck.Main.Count + index);
                var code = codes[i];
                var drag = view.gameObject.AddComponent<DragSource>();
                drag.Began = p => { FocusDeck(section, index, viewed: false); BeginDrag(code, p); }; // a drag focuses the dragged card (not "viewed")
                drag.Moved = p => MoveDrag(p, fromDeck: true);
                drag.Dropped = p => DropDeckCard(section, index, EndDrag(p));
            }
        }

        /// <summary>
        /// Two charts of the Main Deck: its monster / Spell / Trap split as one bar, and its monsters' Levels as columns
        /// (Extra Deck monsters are left out; they're counted in the Extra header).
        /// </summary>
        private void DrawCharts()
        {
            var T = UiTheme.Current;
            for (int i = _charts.childCount - 1; i >= 0; i--) Destroy(_charts.GetChild(i).gameObject);
            var infos = _deck.Main.Select(c => _cards.Get(c)).Where(c => c != null).ToList();
            int monsters = infos.Count(c => (c!.Type & CardType.Monster) != 0);
            int spells = infos.Count(c => (c!.Type & CardType.Spell) != 0);
            int traps = infos.Count(c => (c!.Type & CardType.Trap) != 0);
            int total = Math.Max(1, monsters + spells + traps);

            // The split bar.
            Label(14, 6, 400, 20, "MAIN DECK SPLIT", 12, parent: _charts).color = T.Caption;
            float x = 14, width = 440;
            foreach (var (count, color, name) in new[] { (monsters, "#D07A35", "Monsters"), (spells, "#1D9C73", "Spells"), (traps, "#B0457F", "Traps") })
            {
                if (count == 0) continue;
                float w = width * count / total;
                var seg = Box(_charts, x, 30, w - 2, 34);
                Ui.Image(seg, Ui.Hex(color)).raycastTarget = false;
                if (w > 44) Typography.Strong(Ui.Text(seg, count.ToString(), TextRole.Small, Color.white));
                x += w;
            }
            var legend = Label(14, 70, 440, 36, $"<color=#F0A060>■</color> {monsters} monsters  ({100 * monsters / total}%)    "
                + $"<color=#3FD0A0>■</color> {spells} Spells  ({100 * spells / total}%)    <color=#E070B0>■</color> {traps} Traps  ({100 * traps / total}%)", 13, parent: _charts);
            legend.supportRichText = true;

            // Levels of the Main Deck's monsters.
            Label(500, 6, 400, 20, "MONSTER LEVELS", 12, parent: _charts).color = T.Caption;
            var levels = new int[13];
            foreach (var c in infos.Where(c => (c!.Type & CardType.Monster) != 0)) levels[Mathf.Clamp((int)(c!.Level & 0xff), 0, 12)]++;
            int most = Math.Max(1, levels.Max());
            for (int lv = 1; lv <= 12; lv++)
            {
                float colX = 500 + (lv - 1) * 34, h = 44f * levels[lv] / most;
                var col = Box(_charts, colX, 84 - h, 28, Math.Max(h, levels[lv] > 0 ? 3 : 1));
                Ui.Image(col, levels[lv] > 0 ? (lv >= 7 ? Ui.Hex("#FFB347") : lv >= 5 ? Ui.Hex("#FFD86B") : Ui.Hex("#9FD8FF")) : new Color(1, 1, 1, 0.12f)).raycastTarget = false;
                if (levels[lv] > 0) Label(colX, 84 - h - 17, 28, 17, levels[lv].ToString(), 11, TextAnchor.MiddleCenter, _charts);
                Label(colX, 88, 28, 18, lv.ToString(), 11, TextAnchor.MiddleCenter, _charts).color = T.Caption.WithAlpha(0.55f);
            }
            var tributes = Label(500 + 12 * 34 + 8, 28, 64, 76, $"<size=14>Lv 5-6:</size> {levels[5] + levels[6]}\n<size=14>Lv 7+:</size> {levels.Skip(7).Sum()}", 12, TextAnchor.MiddleLeft, _charts);
            tributes.supportRichText = true;
        }

        private static void Badge(Transform card, string text, Color color)
        {
            var rt = Ui.Rect("Limit", card);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(2, -2);
            rt.sizeDelta = new Vector2(20, 20);
            Ui.Image(rt, color).raycastTarget = false;
            Typography.Strong(Ui.Text(rt, text, TextRole.Caption, Color.white));
        }

        // ---- Stage 2's deck geometry (EDITOR-REDESIGN-SPEC 5.2). Today's values, read from Grid and RefreshDeck; Grid and
        // DeckPerRow's users don't call these yet.

        /// <summary>Tiles per row in a section holding <paramref name="count"/> cards.</summary>
        // stage 2 stub (part 2A fills it): today 15 always (Grid's perRow)
        private static int PerRow(DeckSection section, int count) => 15;

        /// <summary>A deck tile's size in a section holding <paramref name="count"/> cards.</summary>
        // stage 2 stub (part 2A fills it): today DeckCard, 62 x 90
        private static Vector2 TileSize(DeckSection section, int count) => DeckCard;

        /// <summary>From one tile's top-left to the next one's, across and down.</summary>
        // stage 2 stub (part 2A fills it): today 66 across, 96 down (Grid)
        private static Vector2 TilePitch(DeckSection section, int count) => new Vector2(66, 96);

        /// <summary>The y of a section's first row of tiles, from the root's top.</summary>
        // stage 2 stub (part 2A fills it): today Main 152, Extra 564, Side 688 (RefreshDeck's Grid calls)
        private static float SectionTop(DeckSection section) =>
            section == DeckSection.Main ? 152 : section == DeckSection.Extra ? 564 : 688;

        /// <summary>The slot in <paramref name="row"/> of a section whose centre is nearest <paramref name="x"/>; -1 when that row is empty.</summary>
        // stage 2 stub (part 2A fills it): from PerRow, TileSize and TilePitch, with Grid's left edge 410
        private int NearestInRow(DeckSection section, int row, float x)
        {
            int count = Section(_deck, section).Count;
            int perRow = PerRow(section, count);
            var tile = TileSize(section, count);
            var pitch = TilePitch(section, count);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = row * perRow; i >= 0 && i < count && i < (row + 1) * perRow; i++)
            {
                float centre = 410 + (i % perRow) * pitch.x + tile.x / 2;
                float distance = Mathf.Abs(centre - x);
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return best;
        }

        /// <summary>For checks: a section's tiles per row, tile size, pitch and the rows its cards take now.</summary>
        // stage 2 stub (part 2A fills it): real, from the geometry above
        public (int perRow, Vector2 tile, Vector2 pitch, int rows) DebugGrid(DeckSection section)
        {
            int count = Section(_deck, section).Count;
            int perRow = PerRow(section, count);
            return (perRow, TileSize(section, count), TilePitch(section, count), (count + perRow - 1) / perRow);
        }

        /// <summary>For checks: each deck tile's marks (kind letter, badge and its shape, starter).</summary>
        // stage 2 stub (part 2A fills it)
        public List<(DeckSection section, int index, string kind, string badge, string badgeShape, bool starter)> DebugTileMarks() =>
            new List<(DeckSection section, int index, string kind, string badge, string badgeShape, bool starter)>();

        /// <summary>For checks: the header's legal chip (its text, state and rect), or null when there is none.</summary>
        // stage 2 stub (part 2A fills it)
        public (string text, string state, Rect rect)? DebugLegalChip => null;

        /// <summary>For checks: clicks the header's legal chip.</summary>
        // stage 2 stub (part 2A fills it)
        public void DebugClickLegalChip() { }

        /// <summary>For checks: the levels chart's key, as shown.</summary>
        // stage 2 stub (part 2A fills it)
        public string DebugLevelsKey => "";

        /// <summary>
        /// A tile's kind letter (EDITOR-REDESIGN-SPEC 4.7): M, S, T or E on a chip in the tile's top-right corner, sized from the
        /// tile (16x18 on a 62-wide tile, 18x20 from 70 wide). Deck tiles call it from <see cref="Grid"/>, result tiles from
        /// ShowResults (part 2C).
        /// </summary>
        // stage 2 stub (part 2A fills it)
        private void KindLetter(Transform card, uint code) { }

        /// <summary>
        /// A starter's mark (EDITOR-REDESIGN-SPEC 4.6): a star chip in the tile's bottom-left corner, in place of the gold frame
        /// (18x18 on a 62-wide tile, 20x20 from 70 wide). Deck tiles call it from <see cref="Grid"/>, the test hand's tiles from
        /// DeckEditor.cs (part 2D).
        /// </summary>
        // stage 2 stub (part 2A fills it)
        private void StarterStar(Transform card) { }
    }
}

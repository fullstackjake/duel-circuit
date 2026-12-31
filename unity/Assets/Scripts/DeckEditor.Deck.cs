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
    /// The editor's deck area (EDITOR-REDESIGN-SPEC 5.2, part 2A): the Main / Extra / Side grids, their drop zones and
    /// headers, the Legal chip, the problems block, the charts and the tiles' marks (kind letters, badges, starter stars).
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The small deck tile (Extra, Side, and a Main of 49 or more); a Main of up to 48 takes the large one (4.1).</summary>
        private static readonly Vector2 DeckCard = new Vector2(62, 90);
        private static readonly Vector2 DeckCardLarge = new Vector2(70, 102);
        /// <summary>The most Main cards the large tiles hold (12 to a row, 4 rows); one more and the grid goes to 15 small ones.</summary>
        private const int MainLargeMost = 48;

        // The Legal chip on the Main header (4.2).
        private RectTransform _legalChip = null!;
        private Image _legalFill = null!;
        private Text _legalText = null!;
        private Clickable _legalClick = null!;
        /// <summary>"legal", "nobanlist" or "problems" (DebugLegalChip).</summary>
        private string _legalState = "legal";

        // The problems block (4.2): a ScrollRect whose content holds the text and the problem links.
        private RectTransform _problemsView = null!, _problemsContent = null!;
        private ScrollRect _problemsScroll = null!;
        private const float ProblemsBar = 10, ProblemsGap = 6;
        /// <summary>
        /// The charts' and the problems block's places as built, and the Side Deck's band above them (its header, its zone and the
        /// gap): a capsule deck has no Side Deck, so both move up by it and the block grows by it (DeckEditor.Capsule, CapsuleSideBand).
        /// </summary>
        private const float ChartsTop = 872, ProblemsTop = 964, ProblemsBuilt = 76, SideBand = 132;
        /// <summary>The problems block's height now.</summary>
        private float ProblemsHeight => _problemsView.sizeDelta.y;

        /// <summary>The levels chart's key (4.13), or null when it isn't drawn.</summary>
        private Text? _levelsKey;

        private void BuildDeckArea()
        {
            var T = UiTheme.Current;
            // Drop zones sit behind the cards and never take clicks; they light up while something is dragged over them.
            AddZone(Zone.Main, 406, 176, 998, 428, ZoneIdle);
            AddZone(Zone.Extra, 406, 638, 998, 98, ZoneIdle);
            AddZone(Zone.Side, 406, 770, 998, 98, ZoneIdle);
            // The headers (EDITOR-REDESIGN-SPEC 4's vertical plan): Main 140 (its width ends 8 left of the Legal chip), Extra 604, Side 736.
            _mainHeader = Label(410, 140, 980, 36, "", 18);
            _extraHeader = Label(410, 604, 980, 34, "", 18);
            _sideHeader = Label(410, 736, 980, 34, "", 18);
            foreach (var h in new[] { _mainHeader, _extraHeader, _sideHeader }) h.resizeTextMinSize = EditorType.Floor;

            // The Legal chip: right-aligned to 1390 on the Main header row; named #legal (pad key x:legal) only while it acts.
            _legalChip = Box(_root, 1190, 140, 200, 36);
            _legalChip.name = "LegalChip";
            _legalFill = Ui.Image(_legalChip, Color.clear);
            _legalText = Ui.Text(_legalChip, "", TextRole.Label, Color.white);
            Typography.Strong(_legalText);
            _legalClick = Ui.Clickable(_legalChip, ClickLegalChip);

            _cardsLayer = Box(_root, 0, 0, 1920, 1080);
            _charts = Box(_root, 410, ChartsTop, 980, 88);
            Ui.Pane(_charts, T.Panel);

            // The problems and analysis block (410,964,980x76): it scrolls (wheel, the right stick, its scrollbar), the problem
            // links in its content so they scroll with their lines.
            _problemsView = Box(_root, 410, ProblemsTop, 980, ProblemsBuilt);
            _problemsView.name = "ProblemsBlock";
            Ui.Image(_problemsView, new Color(0, 0, 0, 0.001f)); // something to catch the wheel
            _problemsView.gameObject.AddComponent<RectMask2D>();
            _problemsContent = Ui.Rect("Content", _problemsView);
            _problemsContent.anchorMin = new Vector2(0, 1);
            _problemsContent.anchorMax = new Vector2(1, 1);
            _problemsContent.pivot = new Vector2(0.5f, 1);
            _problemsContent.offsetMin = new Vector2(0, -ProblemsHeight);
            _problemsContent.offsetMax = new Vector2(-(ProblemsBar + ProblemsGap), 0);
            _problems = Ui.Text(_problemsContent, "", TextRole.Body, T.TextBody, TextAnchor.UpperLeft);
            _problems.fontSize = EditorType.Reading(18);
            _problems.supportRichText = true;
            _problems.verticalOverflow = VerticalWrapMode.Overflow;
            // A target per problem line that names a card (DeckEditor.Feedback), over the text in the same content.
            _problemLinks = Ui.Stretched("ProblemLinks", _problemsContent, Vector2.zero, Vector2.one);
            _problemsScroll = _problemsView.gameObject.AddComponent<ScrollRect>();
            _problemsScroll.viewport = _problemsView;
            _problemsScroll.content = _problemsContent;
            _problemsScroll.horizontal = false;
            _problemsScroll.movementType = ScrollRect.MovementType.Clamped;
            _problemsScroll.scrollSensitivity = 30;
            var track = Ui.Rect("Scrollbar", _problemsView);
            track.anchorMin = new Vector2(1, 0);
            track.anchorMax = Vector2.one;
            track.pivot = new Vector2(1, 0.5f);
            track.sizeDelta = new Vector2(ProblemsBar, 0);
            Ui.Image(track, new Color(1, 1, 1, 0.12f));
            var handle = Ui.Stretched("Handle", track, Vector2.zero, Vector2.one);
            var handleImage = Ui.Image(handle, new Color(1, 1, 1, 0.5f));
            var scrollbar = track.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            _problemsScroll.verticalScrollbar = scrollbar;
            _problemsScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void RefreshDeck()
        {
            var T = UiTheme.Current;
            for (int i = _cardsLayer.childCount - 1; i >= 0; i--) Destroy(_cardsLayer.GetChild(i).gameObject);
            _deckViews.Clear();
            _offHome.Clear();

            var banlist = _banlists[_banIndex];
            _banLabel.text = Format != null && Format.Pool.Length > 0
                ? $"Ban list: {banlist.Name}  <size=18><color={T.TextDimHex}>(this cup: cards out by {Format.Pool})</color></size>"
                : banlist.Date.Length > 0 && DeckRules.FormatEnd(banlist, _banlists) is string end && end.Length > 0
                ? $"Ban list: {banlist.Name}  <size=18><color={T.TextDimHex}>(format until {end})</color></size>" : $"Ban list: {banlist.Name}";
            _banLabel.supportRichText = true;
            // One line between its arrows: shrinks to the floor, then ends in "…" (its tooltip has it whole).
            if (!_banLabel.TryGetComponent<TipOnHover>(out var banTip)) { banTip = _banLabel.gameObject.AddComponent<TipOnHover>(); banTip.Title = "Ban list"; _banLabel.raycastTarget = true; }
            var banFull = _banLabel.text;
            _banLabel.fontSize = EditorType.Size(TextRole.Small);
            Ui.OneLine(_banLabel, EditorType.Floor);
            ShowTip(banTip, banFull, _banLabel.text != banFull);
            // Always on: the full text when it's cut, then how to open the menu (EDITOR-BUNDLE-UI 1.1).
            banTip.Body = (banTip.Body.Length > 0 ? banTip.Body + "\n\n" : "") + "Click or press L to pick a list.";
            banTip.enabled = true;
            // A capsule deck: the capsule's own rules in the pile's words (DeckEditor.Capsule).
            var problems = InCapsule ? CapsuleProblemList() : DeckRules.Validate(_deck, EffectiveList, _cards);
            if (OwnedCards != null && !InCapsule) problems.AddRange(CollectionRules.Validate(_deck, OwnedCards, _cards));
            // Cards that weren't out yet in the list's format (in the campaign only when it's era-limited).
            var formatEnd = PoolEnd(banlist);
            if (!InCapsule && (OwnedCards == null || (EraLimited?.Invoke() ?? true) || Format != null))
                problems.AddRange(DeckRules.Releases(_deck, banlist, formatEnd, CardFoil.Printings, _cards));
            // The cards a problem names wear a red badge in the grids (spec part E).
            _problemKeys.Clear();
            foreach (var p in problems) if (p.Code != 0) _problemKeys.Add(Key(p.Code));

            // The copy each slot plays (the deck's picks honoured) and the tiles' pick chips, once a redraw (DeckEditor.Copies).
            AssignForPicks();
            ShowCopiesButton();
            Grid(_deck.Main, DeckSection.Main, 4);
            Grid(_deck.Extra, DeckSection.Extra, 1);
            Grid(_deck.Side, DeckSection.Side, 1);
            // Free play's "No limits" checks only the deck's size and 3 copies: with no problems it says so in amber (no list
            // is picked); a real list, and the campaign's No limits, read green.
            bool noList = problems.Count == 0 && OwnedCards == null && banlist.Name == Banlist.None.Name;
            ShowLegalChip(_deck.Main.Count, problems.Count, noList);
            ShowHeaders(); // "Main 40" and what's in it, with a change's "(+1)" (DeckEditor.Feedback)

            // The bottom block, problems first (4.2): the problems, the text-shortfall notes, the Ban Passes, the analysis, the
            // deck's story.
            var blocks = new List<string>
            {
                problems.Count == 0
                    ? noList
                        ? $"<color={T.WarnHex}>No ban list picked ({banlist.Name}): only deck size and 3 copies are checked. Click Ban list above or press L to pick one.</color>"
                        : InCapsule ? $"<color={T.GoodHex}>This deck is legal for the capsule. Save keeps it.</color>"
                        : $"<color={T.GoodHex}>This deck is legal under {banlist.Name}.</color>"
                    : string.Join("\n", problems.Take(7).Select(p => $"<color={T.BadHex}>•</color> {p.Message}"))
                      + (problems.Count > 7 ? $"\n...and {problems.Count - 7} more." : ""),
            };
            var shownProblems = problems.Count == 0 ? new List<DeckProblem>() : problems.Take(7).ToList();
            // Original-text slots you don't own enough original copies of: they play current text (spec 4.4, D3: a note).
            if (OwnedCards != null && !InCapsule && CollectionRules.TextShortfalls(_deck, OwnedCards, _versions.TextRows, _cards) is { Count: > 0 } shortfalls)
                blocks.Add(string.Join("\n", shortfalls.Take(3).Select(p => $"<color={T.WarnHex}>•</color> {p.Message}."))
                           + (shortfalls.Count > 3 ? $"\n...and {shortfalls.Count - 3} more short of original copies." : ""));
            if (OwnedCards != null && PassAllowance != null && !InCapsule && _deck.Note("loaner").Length == 0)
                blocks.Add($"<color={T.InfoSoftHex}>Ban Passes: {BanPasses.Used(_deck, banlist, _cards, NoPass)} of {Passes} used</color>  <size=18><color={T.TextDimHex}>(select a limited card, then + Pass)</color></size>");
            var analysis = Analysis().TrimEnd('\n');
            if (analysis.Length > 0) blocks.Add(analysis);
            // Historic recipes carry their story: when it was played, how it worked, and why it mattered.
            // (A part a deck doesn't note, like a starter's tier, is left out.)
            if (_deck.Note("era").Length > 0)
            {
                var story = $"<b>{_deck.Note("era")}{(_deck.Note("tier").Length > 0 ? " · " + _deck.Note("tier") : "")}</b>";
                if (_deck.Note("about").Length > 0) story += $"\n<b>How it worked:</b> {_deck.Note("about")}";
                if (_deck.Note("why").Length > 0) story += $"\n<b>Why it mattered:</b> {_deck.Note("why")}";
                if (_deck.Note("source").Length > 0) story += $"\n<color={T.TextDimHex}>{_deck.Note("source")}</color>";
                blocks.Add("");
                blocks.Add(story);
            }
            _problems.text = string.Join("\n", blocks);
            FitProblems();
            // The problem lines that name a card become links; the problems start the block (line 0).
            ShowProblemLinks(shownProblems, 0);

            DrawCharts();
            var names = OpenableDecks;
            _openIndex = Mathf.Clamp(_openIndex, 0, Math.Max(0, names.Count - 1));
            _openLabel.text = names.Count == 0 ? "(no decks)" : DeckLabel(names[_openIndex]);
            ShowOdds();
            ShowOpponent();
            ShowResults(); // copy counts on results change with the deck
            if (_selected != null) ShowDetail(_selected);
        }

        /// <summary>The problems block's text at the reading size, its content as tall as the text (at least the block).</summary>
        private void FitProblems()
        {
            _problems.fontSize = EditorType.Reading(18);
            _problems.resizeTextForBestFit = false;
            float height = Mathf.Max(ProblemsHeight, Mathf.Ceil(_problems.preferredHeight) + 4);
            _problemsContent.sizeDelta = new Vector2(_problemsContent.sizeDelta.x, height);
            // Keep where it was scrolled, within the new text.
            float most = Mathf.Max(0, height - ProblemsHeight);
            var at = _problemsContent.anchoredPosition;
            if (at.y > most) _problemsContent.anchoredPosition = new Vector2(at.x, most);
        }

        private void Grid(List<uint> codes, DeckSection section, int rows)
        {
            int count = codes.Count;
            int perRow = PerRow(section, count);
            var tile = TileSize(section, count);
            var pitch = TilePitch(section, count);
            float top = SectionTop(section);
            var limits = _banlists[_banIndex];
            for (int i = 0; i < count && i < perRow * rows; i++)
            {
                int index = i;
                var info = _cards.Get(codes[i]);
                var x = 410 + (i % perRow) * pitch.x + tile.x / 2;
                var y = top + (i / perRow) * pitch.y + tile.y / 2;
                var card = info == null ? new FieldCard { Code = codes[i] } : new FieldCard
                {
                    Code = info.Code, Type = info.Type, Level = info.Level, Rank = info.Level, Attack = info.Attack,
                    Defense = info.Defense, LinkRating = info.Level, Position = Ygo.Engine.Position.FaceUpAttack, IsPublic = true,
                };
                // A starter wears a star chip, not the gold frame (4.6).
                var baseCode = Banlist.BaseCode(codes[i], _cards);
                bool starter = _deck.Starters.Contains(baseCode);
                // Click to focus (pointing only lifts it): DeckEditor.Focus.
                var view = CardView.Create(_cardsLayer, new Vector2(x - 960, 540 - y), tile, card, info, 0, true,
                    null, offField: true, highlight: starter && Mutant("colour:goldstarter"), fit: CardFit.Badged);
                view.EditorMode(button => ClickDeck(section, index, button));
                _deckViews.Add((section, index, view, ((RectTransform)view.transform).anchoredPosition));
                int allowed = limits.Allowed(codes[i], _cards);
                // A card a problem names (over its limit, Forbidden, not out yet, not owned, wrong section) wears a red badge:
                // its limit when it's over a limit of 1 or 2, ✕ when Forbidden, ! for the rest (spec part E). A card a Ban Pass
                // lets in shows a blue P instead of its limit (4.6).
                if (_problemKeys.Contains(baseCode)) Badge(view.transform, ProblemBadge(baseCode), ProblemRed);
                else if (allowed < 3 && OwnedCards != null && BanPasses.Of(_deck).Contains(baseCode) && NoPass?.Contains(baseCode) != true) Badge(view.transform, "P", UiTheme.Current.Info);
                else if (allowed < 3) Badge(view.transform, allowed == 0 ? "X" : allowed.ToString(), allowed == 0 ? ProblemRed : LimitedAmber);
                KindLetter(view.transform, codes[i]);
                // A slot playing a picked copy: a blue ✓ left of the kind letter; one whose pick is away or gone: an amber ! (DeckEditor.Copies).
                if (section != DeckSection.Side) PickChip(view.transform, section == DeckSection.Main ? index : _deck.Main.Count + index);
                if (starter) StarterStar(view.transform);
                var code = codes[i];
                var drag = view.gameObject.AddComponent<DragSource>();
                drag.Began = p => { FocusDeck(section, index, viewed: false); BeginDrag(code, p); }; // a drag focuses the dragged card (not "viewed")
                drag.Moved = p => MoveDrag(p, fromDeck: true);
                drag.Dropped = p => DropDeckCard(section, index, EndDrag(p));
            }
        }

        // ---- The Legal chip (4.2) --------------------------------------------------------------------------------------------

        private static readonly Color LegalFill = Ui.Hex("#14533B"), LegalInk = Ui.Hex("#D6F5E6"), NoListInk = Ui.Hex("#FFE3A3"),
            ProblemsFill = Ui.Hex("#6B2B26"), ProblemsInk = Ui.Hex("#FFE0DD");

        /// <summary>
        /// The chip: "{n} of 40 to 60 · Legal" (green, does nothing), "· No ban list ▼" (amber: opens the ban list menu), or
        /// "· {k} problems ▼" (red: the problems block to its top, the first named card focused). Width = text + 24, at most 300.
        /// </summary>
        private void ShowLegalChip(int n, int k, bool noList)
        {
            var T = UiTheme.Current;
            string range = $"{n} of {DeckRules.MainMin} to {DeckRules.MainMax}";
            (string state, string words, Color fill, Color ink) = k > 0 ? ("problems", $"{range} · {(k == 1 ? "1 problem" : $"{k} problems")} ▼", ProblemsFill, ProblemsInk)
                : noList ? ("nobanlist", $"{range} · No ban list ▼", T.WarnBar, NoListInk)
                : ("legal", $"{range} · Legal", LegalFill, LegalInk);
            _legalState = state;
            _legalFill.color = fill;
            _legalText.color = ink;
            _legalText.text = words;
            _legalText.resizeTextForBestFit = false;
            _legalText.fontSize = UiTheme.Size(TextRole.Label);
            float width = Mathf.Min(300, Mathf.Ceil(_legalText.preferredWidth) + 24);
            _legalText.resizeTextForBestFit = true;
            _legalText.resizeTextMinSize = EditorType.Floor;
            _legalText.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            _legalChip.anchoredPosition = new Vector2(1390 - width, -140);
            _legalChip.sizeDelta = new Vector2(width, 36);
            bool acts = state != "legal";
            _legalChip.name = acts ? "#legal" : "LegalChip";
            _legalFill.raycastTarget = acts;
            _legalClick.enabled = acts;
            // The Main header's words stop 8 left of it; a Main change message showing moves with it.
            _mainHeader.rectTransform.sizeDelta = new Vector2(1390 - width - 8 - 410, 36);
            PlaceMainPill();
        }

        /// <summary>The chip's left edge (the Main change message ends 8 left of it, 4.9).</summary>
        private float LegalChipLeft => _legalChip != null ? _legalChip.anchoredPosition.x : 1390;

        /// <summary>A click (or the pad's A) on the chip: see <see cref="ShowLegalChip"/>.</summary>
        private void ClickLegalChip()
        {
            if (_legalState == "nobanlist") { OpenBanMenu(); return; }
            if (_legalState != "problems" || Mutant("legal:nojump")) return;
            _problemsScroll.StopMovement();
            _problemsContent.anchoredPosition = new Vector2(_problemsContent.anchoredPosition.x, 0);
            foreach (var p in _linksFrom.shown)
                if (p.Code != 0) { FocusProblem(Key(p.Code)); return; }
        }

        // ---- The charts (4.13) -----------------------------------------------------------------------------------------------

        /// <summary>
        /// Two charts of the Main Deck: its monster / Spell / Trap split as one bar, and its monsters' Levels as columns with
        /// their key (Extra Deck monsters are left out; they're counted in the Extra header). Box 410,872,980x88.
        /// </summary>
        private void DrawCharts()
        {
            var T = UiTheme.Current;
            for (int i = _charts.childCount - 1; i >= 0; i--) Destroy(_charts.GetChild(i).gameObject);
            _levelsKey = null;
            var infos = _deck.Main.Select(c => _cards.Get(c)).Where(c => c != null).ToList();
            int monsters = infos.Count(c => (c!.Type & CardType.Monster) != 0);
            int spells = infos.Count(c => (c!.Type & CardType.Spell) != 0);
            int traps = infos.Count(c => (c!.Type & CardType.Trap) != 0);
            int total = Math.Max(1, monsters + spells + traps);
            Text Line(float x, float y, float w, float h, string text, TextAnchor anchor = TextAnchor.MiddleLeft)
            {
                var t = Label(x, y, w, h, text, 18, anchor, _charts);
                t.fontSize = EditorType.Floor;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.supportRichText = true;
                return t;
            }

            // The split bar: caption 14,4; bar 14,28,440x28; legend 14,60,440x24.
            Line(14, 4, 400, 20, "MAIN DECK SPLIT").color = T.Caption;
            float x = 14, width = 440;
            foreach (var (count, color) in new[] { (monsters, "#D07A35"), (spells, "#1D9C73"), (traps, "#B0457F") })
            {
                if (count == 0) continue;
                float w = width * count / total;
                var seg = Box(_charts, x, 28, w - 2, 28);
                Ui.Image(seg, Ui.Hex(color)).raycastTarget = false;
                if (w > 44) Typography.Strong(Ui.Text(seg, count.ToString(), EditorType.Floor, Color.white));
                x += w;
            }
            Line(14, 60, 440, 24, $"<color=#F0A060>■</color> {monsters} Monsters {100 * monsters / total}%   "
                + $"<color=#3FD0A0>■</color> {spells} Spells {100 * spells / total}%   <color=#E070B0>■</color> {traps} Traps {100 * traps / total}%");

            // Levels of the Main Deck's monsters: caption 500,4,160x20, key 664,4,310x20, columns 28 wide every 34 from 500,
            // baseline 66, at most 24 tall, their counts above them, the level digits at 68..86.
            Line(500, 4, 160, 20, "MONSTER LEVELS").color = T.Caption;
            if (!Mutant("levels:nokey"))
            {
                _levelsKey = Line(664, 4, 310, 20, "<color=#9FD8FF>■</color> Lv 1-4   <color=#FFD86B>■</color> Lv 5-6   <color=#FFB347>■</color> Lv 7+");
                _levelsKey.raycastTarget = true;
                var tip = _levelsKey.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Monster Levels";
                tip.Body = "Level 5 and 6 monsters need one tribute, 7 and up two.";
            }
            var levels = new int[13];
            foreach (var c in infos.Where(c => (c!.Type & CardType.Monster) != 0)) levels[Mathf.Clamp((int)(c!.Level & 0xff), 0, 12)]++;
            int most = Math.Max(1, levels.Max());
            for (int lv = 1; lv <= 12; lv++)
            {
                float colX = 500 + (lv - 1) * 34, h = Math.Max(24f * levels[lv] / most, levels[lv] > 0 ? 3 : 1);
                var col = Box(_charts, colX, 66 - h, 28, h);
                Ui.Image(col, levels[lv] > 0 ? (lv >= 7 ? Ui.Hex("#FFB347") : lv >= 5 ? Ui.Hex("#FFD86B") : Ui.Hex("#9FD8FF")) : new Color(1, 1, 1, 0.12f)).raycastTarget = false;
                if (levels[lv] > 0) Line(colX - 3, 66 - h - 20, 34, 20, levels[lv].ToString(), TextAnchor.LowerCenter);
                Line(colX - 3, 68, 34, 18, lv.ToString(), TextAnchor.MiddleCenter).color = T.Caption;
            }
        }

        // ---- Tile marks (4.6, 4.7) -------------------------------------------------------------------------------------------

        private static readonly Color LimitedAmber = Ui.Hex("#E3A21A"), MarkInk = Ui.Hex("#161B27"), MarkChip = Ui.Hex("#0E121B");

        private static Sprite? _roundSprite;
        /// <summary>The round disc (Icons.Round) as a sprite, made once.</summary>
        private static Sprite RoundSprite => _roundSprite != null ? _roundSprite
            : _roundSprite = Sprite.Create(Icons.Round, new Rect(0, 0, Icons.Round.width, Icons.Round.height), new Vector2(0.5f, 0.5f));

        /// <summary>Whether a tile is the large size (70 wide and up: a Main of up to 48, the results) for its marks.</summary>
        private static bool LargeTile(Transform card) => ((RectTransform)card).rect.width >= 70 - 0.5f;

        /// <summary>
        /// A tile's limit or problem badge, top left (4.7): 24x24 under 70 wide, 26x26 from 70. A Forbidden one ("X" or "✕") is
        /// a circle showing "✕"; on a light fill (Limited amber, the Ban Pass blue) the text is dark #161B27, else white.
        /// </summary>
        private static void Badge(Transform card, string text, Color color)
        {
            bool forbidden = text == "X" || text == "✕";
            float side = LargeTile(card) ? 26 : 24;
            var rt = Ui.Rect("Limit", card);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(2, -2);
            rt.sizeDelta = new Vector2(side, side);
            var fill = Ui.Image(rt, color);
            fill.raycastTarget = false;
            if (forbidden) fill.sprite = RoundSprite; // a circle (Icons.Round as a sprite, so the badge stays an Image)
            // Light fills take dark text (Limited 7.74:1, P 7.96:1); the reds keep white.
            float luminance = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
            var t = Ui.Text(rt, forbidden ? "✕" : text, side >= 26 ? 17 : 16, luminance > 0.4f ? MarkInk : Color.white);
            Typography.Strong(t);
        }

        /// <summary>
        /// A tile's kind letter (EDITOR-REDESIGN-SPEC 4.7): M, S, T or E on a chip in the tile's top-right corner, sized from the
        /// tile (16x18 under 70 wide, 18x20 from 70). Deck tiles call it from <see cref="Grid"/>, result tiles from ShowResults
        /// (part 2C). It sits on a card: the card face's own floor, not the editor's.
        /// </summary>
        private void KindLetter(Transform card, uint code)
        {
            if (Mutant("marks:nokind") || _cards.Get(code) is not CardInfo info) return;
            (string letter, string ink) = (info.Type & CardType.Spell) != 0 ? ("S", "#A8F0D2")
                : (info.Type & CardType.Trap) != 0 ? ("T", "#F5B8DC")
                : info.IsExtraDeckMonster ? ("E", "#E3DBFF")
                : (info.Type & CardType.Monster) != 0 ? ("M", "#FFD9A8") : ("", "");
            if (letter.Length == 0) return;
            bool large = LargeTile(card);
            var rt = Ui.Rect("Kind", card);
            rt.anchorMin = rt.anchorMax = Vector2.one;
            rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-2, -2);
            rt.sizeDelta = large ? new Vector2(18, 20) : new Vector2(16, 18);
            Ui.Image(rt, MarkChip).raycastTarget = false;
            Typography.Strong(Ui.Text(rt, letter, large ? 13 : 12, Ui.Hex(ink)));
        }

        /// <summary>The kind letter's width on a tile (the copy-pick chip sits 2 left of it, DeckEditor.Copies).</summary>
        private static float KindWidth(Transform card) => LargeTile(card) ? 18 : 16;

        /// <summary>
        /// A starter's mark (EDITOR-REDESIGN-SPEC 4.6): a star chip in the tile's bottom-left corner, in place of the gold frame
        /// (18x18 under 70 wide, 20x20 from 70): #0E121B, a white star 14x14. Deck tiles call it from <see cref="Grid"/>, the
        /// test hand's tiles from DeckEditor.cs (part 2D).
        /// </summary>
        private void StarterStar(Transform card)
        {
            float side = LargeTile(card) ? 20 : 18;
            var rt = Ui.Rect("StarterStar", card);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(2, 2);
            rt.sizeDelta = new Vector2(side, side);
            Ui.Image(rt, MarkChip).raycastTarget = false;
            var star = Ui.Rect("Star", rt);
            star.anchorMin = star.anchorMax = star.pivot = new Vector2(0.5f, 0.5f);
            star.sizeDelta = new Vector2(14, 14);
            var icon = star.gameObject.AddComponent<RawImage>();
            icon.texture = Icons.For("star");
            icon.color = Color.white;
            icon.raycastTarget = false;
        }

        // ---- The deck geometry (EDITOR-REDESIGN-SPEC 4.1, 5.2) ---------------------------------------------------------------

        /// <summary>A Main of up to 48 cards takes the large tiles (the mutant grid:always15 never does).</summary>
        private static bool LargeGrid(DeckSection section, int count) => section == DeckSection.Main && count <= MainLargeMost && !Mutant("grid:always15");

        /// <summary>Tiles per row in a section holding <paramref name="count"/> cards: Main 12 up to 48, else 15.</summary>
        private static int PerRow(DeckSection section, int count) => LargeGrid(section, count) ? 12 : 15;

        /// <summary>A deck tile's size in a section holding <paramref name="count"/> cards: 70x102 or 62x90.</summary>
        private static Vector2 TileSize(DeckSection section, int count) => LargeGrid(section, count) ? DeckCardLarge : DeckCard;

        /// <summary>From one tile's top-left to the next one's, across and down: 78 / 106 or 66 / 96.</summary>
        private static Vector2 TilePitch(DeckSection section, int count) => LargeGrid(section, count) ? new Vector2(78, 106) : new Vector2(66, 96);

        /// <summary>The y of a section's first row of tiles, from the root's top: Main 180, Extra 642, Side 774.</summary>
        private static float SectionTop(DeckSection section) =>
            section == DeckSection.Main ? 180 : section == DeckSection.Extra ? 642 : 774;

        /// <summary>The slot in <paramref name="row"/> of a section whose centre is nearest <paramref name="x"/>; -1 when that row is empty.</summary>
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

        /// <summary>The centre x of a deck slot (layout units), from the geometry above.</summary>
        private float SlotCentreX(DeckSection section, int index)
        {
            int count = Section(_deck, section).Count;
            return 410 + (index % PerRow(section, count)) * TilePitch(section, count).x + TileSize(section, count).x / 2;
        }

        // ---- For checks ------------------------------------------------------------------------------------------------------

        /// <summary>For checks: a section's tiles per row, tile size, pitch and the rows its cards take now.</summary>
        public (int perRow, Vector2 tile, Vector2 pitch, int rows) DebugGrid(DeckSection section)
        {
            int count = Section(_deck, section).Count;
            int perRow = PerRow(section, count);
            return (perRow, TileSize(section, count), TilePitch(section, count), (count + perRow - 1) / perRow);
        }

        /// <summary>
        /// For checks: each deck tile's marks: its kind letter ("M", "S", "T", "E" or ""), its badge's text as shown ("1", "2",
        /// "✕", "!", "P" or "") and shape ("square", "circle" or ""), and whether it wears the starter star.
        /// </summary>
        public List<(DeckSection section, int index, string kind, string badge, string badgeShape, bool starter)> DebugTileMarks()
        {
            var list = new List<(DeckSection, int, string, string, string, bool)>();
            foreach (var d in _deckViews)
            {
                if (d.view == null) continue;
                var t = d.view.transform;
                string kind = t.Find("Kind")?.GetComponentInChildren<Text>()?.text ?? "";
                var badge = t.Find("Limit");
                string text = badge != null ? badge.GetComponentInChildren<Text>()?.text ?? "" : "";
                string shape = badge == null ? "" : badge.GetComponent<Image>() is Image fill && fill.sprite != null && fill.sprite == _roundSprite ? "circle" : "square";
                list.Add((d.section, d.index, kind, text, shape, t.Find("StarterStar") != null));
            }
            return list;
        }

        /// <summary>For checks: the badges' sizes and colours ((section, index, width, fill hex, text hex)).</summary>
        public List<(DeckSection section, int index, float size, string fill, string ink)> DebugBadgeLooks()
        {
            var list = new List<(DeckSection, int, float, string, string)>();
            foreach (var d in _deckViews)
                if (d.view != null && d.view.transform.Find("Limit") is RectTransform badge && badge.GetComponent<Graphic>() is Graphic g)
                    list.Add((d.section, d.index, badge.sizeDelta.x, ColorUtility.ToHtmlStringRGB(g.color),
                        badge.GetComponentInChildren<Text>() is Text t ? ColorUtility.ToHtmlStringRGB(t.color) : ""));
            return list;
        }

        /// <summary>For checks: the header's legal chip (its text, state "legal" / "nobanlist" / "problems", and its rect in layout units from the top left), or null.</summary>
        public (string text, string state, Rect rect)? DebugLegalChip =>
            _legalChip == null || !_legalChip.gameObject.activeInHierarchy ? null
                : (_legalText.text, _legalState, new Rect(_legalChip.anchoredPosition.x, -_legalChip.anchoredPosition.y, _legalChip.sizeDelta.x, _legalChip.sizeDelta.y));

        /// <summary>For checks: clicks the header's legal chip (as a click does: nothing while it reads Legal).</summary>
        public void DebugClickLegalChip()
        {
            if (_legalClick != null && _legalClick.enabled) _legalClick.Left?.Invoke();
        }

        /// <summary>For checks: the problems block's scroll (0 at its top) and the most it can scroll.</summary>
        public (float at, float most) DebugProblemsScroll =>
            (_problemsContent.anchoredPosition.y, Mathf.Max(0, _problemsContent.sizeDelta.y - ProblemsHeight));

        /// <summary>For checks: scrolls the problems block to <paramref name="y"/> (layout units from its top).</summary>
        public void DebugScrollProblems(float y) => ScrollProblemsTo(y);

        /// <summary>The problems block scrolled to <paramref name="y"/> (layout units from its top), within its text.</summary>
        private void ScrollProblemsTo(float y)
        {
            _problemsScroll.StopMovement();
            float most = Mathf.Max(0, _problemsContent.sizeDelta.y - ProblemsHeight);
            _problemsContent.anchoredPosition = new Vector2(_problemsContent.anchoredPosition.x, Mathf.Clamp(y, 0, most));
        }

        /// <summary>For checks: the levels chart's key, as shown ("" when it isn't drawn).</summary>
        public string DebugLevelsKey => _levelsKey != null ? System.Text.RegularExpressions.Regex.Replace(_levelsKey.text, "<.*?>", "") : "";
    }
}

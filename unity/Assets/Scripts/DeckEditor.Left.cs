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
    /// The editor's left column (EDITOR-REDESIGN-SPEC 5.2, part 2-0): the card detail and its version switches, the card
    /// buttons, the block under the card (FitDetail), the opening-hand odds and the bot test's result.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private Text _favoriteLabel = null!;
        private GameObject _passButtons = null!;
        private RectTransform _versionPanel = null!;
        private TipOnHover? _textTip, _detailTip;

        /// <summary>Mark starter and Favorite act on the picked card: dimmed until there is one.</summary>
        private void SetCardButtons(bool on)
        {
            var T = UiTheme.Current;
            foreach (var b in new[] { _starterButton, _favoriteButton, _findButton, _copiesButton })
            {
                if (b == null) continue;
                b.interactable = on;
                b.GetComponentInChildren<Text>().color = on ? T.Text : T.Text.WithAlpha(0.4f);
            }
        }

        private void BuildDetail()
        {
            var T = UiTheme.Current;
            // The card, Master Duel style (name bar, Attribute, picture, stats with icons, type bar, text).
            _cardDetail = new CardDetail(Box(_root, 20, 20, 360, 420)) { StylePicker = true };
            _cardDetail.Clicked += ShowReading;
            // Click to focus: the text says when it runs on, and the wheel scrolls it from anywhere (DeckEditor.Focus).
            _cardDetail.ScrollHints = true;
            _cardDetail.KeepScrollOnSameCard = true;
            _cardDetail.EmptyHint = "Click a card to read it.";
            // Its genre chips and archetype chips search for more cards like it (in a duel they stay hover-only).
            _cardDetail.GenreClicked = SearchGenre;
            _cardDetail.ArchetypesOf = info => _search.ArchetypesOf(info);
            _cardDetail.ArchetypeClicked = SearchArchetype;
            // A card's art style changed (its Artwork button): its copies in the results and the deck redraw in it.
            if (CardView.Art != null)
                CardView.Art.Changed += _ =>
                {
                    if (!_root.gameObject.activeInHierarchy) return;
                    ShowResults();
                    RefreshDeck();
                };

            // Under it: the card's artwork and text version (when it has several).
            _versionPanel = Box(_root, 20, 446, 360, 50);
            Label(0, 0, 50, 22, "ART", 12, parent: _versionPanel).color = T.Caption;
            Button(0, 20, 26, 28, "<", () => CycleArt(-1), _versionPanel);
            _artLabel = Label(28, 20, 74, 28, "", 13, TextAnchor.MiddleCenter, _versionPanel);
            Button(104, 20, 26, 28, ">", () => CycleArt(+1), _versionPanel);
            Label(140, 0, 220, 22, "CARD TEXT", 12, parent: _versionPanel).color = T.Caption;
            var text = Button(140, 20, 220, 28, "", CycleText, _versionPanel);
            _textLabel = text.GetComponentInChildren<Text>();
            // ("Original text (until Sep 2026, CPUs only)" is long for the button: it shrinks, to the floor; "click to switch"
            // is the button's tooltip, not a second line its 28 px can't hold at 14.)
            _textLabel.resizeTextForBestFit = true;
            _textLabel.resizeTextMinSize = UiTheme.Floor;
            _textLabel.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            _textTip = text.gameObject.AddComponent<TipOnHover>();
            _textTip.Title = "Card text";
            _versionPanel.gameObject.SetActive(false);
            // Copies in the deck, opening-hand odds, and the ban list's limit.
            _detail = Label(20, 500, 360, 52, "", 13, TextAnchor.UpperLeft);
            _detail.supportRichText = true;
            _detail.verticalOverflow = VerticalWrapMode.Truncate;
            // (A text note adds a line or two: the block shrinks to keep them all rather than cut the last.)
            _detail.resizeTextForBestFit = true;
            _detail.resizeTextMinSize = UiTheme.Floor;
            _detail.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            // The text block beside the art shows the name and stats; the box below shows card text.
            Button(20, 556, 110, 34, "Add", () => { if (_selected != null) Add(_selected, side: false); });
            Button(140, 556, 110, 34, "To Side", () => { if (_selected != null) Add(_selected, side: true); });
            Button(260, 556, 120, 34, "Remove one", () => { if (_selected != null) RemoveOne(_selected.Code); });
            // Labeled from the start (the help names them), dimmed until a card is picked.
            _starterButton = Button(20, 598, 140, 34, "Mark starter", ToggleStarter);
            Button(166, 598, 110, 34, "Related", ShowRelated);
            _favoriteButton = Button(282, 598, 98, 34, "☆ Favorite", ToggleFavorite);
            _favoriteLabel = _favoriteButton.GetComponentInChildren<Text>();
            _starterLabel = _starterButton.GetComponentInChildren<Text>();
            // A third card-action row (EDITOR-BUNDLE-UI section 5.1): Find in packs (campaign only) and the Ban Passes beside it;
            // the deck-wide blocks under it moved down 38 px.
            BuildFindButton(); // (DeckEditor.FindPacks)
            BuildCopiesButton(); // the copy picker's button (DeckEditor.Copies)
            SetCardButtons(false);

            // Ban Passes (campaign): shown for cards the ban list limits.
            var passButtons = Ui.Box(_root, 264, 640, 116, 34);
            Button(0, 0, 56, 34, "+ Pass", AddPass, passButtons);
            Button(60, 0, 56, 34, "− Pass", RemovePass, passButtons);
            _passButtons = passButtons.gameObject;
            _passButtons.SetActive(false);
            Label(20, 684, 360, 24, "OPENING HAND", 13).color = T.Caption;
            _odds = Label(20, 710, 360, 92, "", 14, TextAnchor.UpperLeft);
            _odds.supportRichText = true;

            Label(20, 814, 360, 24, "TEST AGAINST A BOT", 13).color = T.Caption;
            // The bot and its deck: select boxes that open their Pickers (PICKERS spec A10; the arrows went).
            _opponentBox = Picker.SelectBox(_root, 20, 842, 360, 30, "", OpenOpponentPicker, "Choose a duelist", 30);
            _opponentBox.name = "OpponentBox";
            _opponentLabel = _opponentBox.Find("Label").GetComponentInChildren<Text>();
            _opponentDeckBox = Picker.SelectBox(_root, 20, 878, 360, 30, "", OpenOpponentDeckPicker, "Choose their deck", 30);
            _opponentDeckBox.name = "OpponentDeckBox";
            _opponentDeckLabel = _opponentDeckBox.Find("Label").GetComponentInChildren<Text>();
            Button(20, 916, 220, 34, "Play 100 games", RunTest);
            Button(250, 916, 130, 34, "Cancel", () => { _tester.Cancel(); ShowTestProgress(); });
            _testResult = Label(20, 958, 360, 112, "Your deck plays quick games against the bot, alternating who goes first.", 14, TextAnchor.UpperLeft);
            _testResult.supportRichText = true;
        }

        private void ShowDetail(CardInfo info)
        {
            var T = UiTheme.Current;
            info = Resolve(info);
            _selected = info;
            // Free play has no collection: no ownership line (the detail would read the campaign's copies).
            _cardDetail.ShowOwnership = OwnedCards != null;
            _cardDetail.Show(info);
            var key = Banlist.BaseCode(info.Code, _cards);
            var limits = _banlists[_banIndex];
            int allowed = limits.Allowed(info.Code, _cards);
            var legality = allowed >= 3 ? "" : allowed == 0 ? $"\n<color={T.BadHex}>{(limits.Whitelist ? "Not legal" : "Forbidden")} in {limits.Name}</color>" : $"\n<color={T.WarnHex}>Limited to {allowed} in {limits.Name}</color>";
            int passed = BanPasses.Of(_deck).Count(c => c == key);
            if (allowed < 3 && OwnedCards != null && PassAllowance != null)
                legality += NoPass?.Contains(key) == true ? $"  <color={T.TextDimHex}>(can't be passed)</color>" : passed > 0 ? $"  <color={T.GoldHex}>+{passed} by Ban Pass</color>" : "";
            _passButtons.SetActive(CanPass(key) || passed > 0);
            int inMain = _deck.Main.Count(c => Banlist.BaseCode(c, _cards) == key);
            var draw = inMain > 0 && _deck.Main.Count > 0
                ? $"  ·  in your opening hand {OpeningOdds.AtLeastOne(_deck.Main.Count, inMain, 5):P0}" : "";
            int owned = OwnedCards?.Count(key) ?? -1;
            var ownCopies = owned > 0 ? OwnCopiesLine(key, owned) : "";
            // The copy picker (DeckEditor.Copies): " · 2 picked" after the deck count, and an amber line when a pick isn't playing.
            int picks = PickCount(key);
            var picked = picks > 0 ? $"<color={T.TextSoftHex}> · {picks} picked</color>" : "";
            var pickWarn = PickWarning(key) is { Length: > 0 } warn ? $"\n<color={T.WarnHex}>{warn}</color>" : "";
            // Per version (spec 5.4) on a line of its own when the card has an original text; else beside the deck count.
            bool ownApart = ownCopies.Contains(" · ");
            var ownLine = owned < 0 ? "" : owned == 0 ? $"\n<color={T.BadHex}>Not owned.</color> Get it {WhereToGet?.Invoke(key) ?? "in the Card Shop"}"
                : ownApart ? $"\n{ownCopies}" : $"  ·  {ownCopies}";
            // Which text this card plays under the picked list, and why (spec 5.4): right under the CARD TEXT switch.
            var note = TextNote(info);
            // (Not owned and where to get it goes last: the longest, and the first the block shrinks for.)
            bool notOwned = owned == 0;
            _starterLabel.text = _deck.Starters.Contains(key) ? "Starter ✓" : "Mark starter";
            _favoriteLabel.text = _favorites.Contains(key) ? "★ Favorite" : "☆ Favorite";
            SetCardButtons(true);
            ShowVersions(info);
            // (After the versions: without their panel the block has its room too.)
            // Lines: the deck count (picks, a short own part, the odds), the pick warning, the own line, the text note, legality,
            // Not owned (FitDetail cuts from the end).
            var shortOwn = notOwned || ownApart ? "" : ownLine;
            var apartOwn = !notOwned && ownApart ? ownLine : "";
            FitDetail($"In deck: <b>{CopiesInDeck(info.Code)}</b>{picked}{shortOwn}{draw}{pickWarn}{apartOwn}{(note.Length > 0 ? $"\n{note}" : "")}{legality}{(notOwned ? ownLine : "")}");
        }

        private void ShowVersions(CardInfo info)
        {
            var code = _versions.Canonical(info.Code);
            var arts = _versions.Arts(code);
            var texts = SwitchTexts(code);
            _versionPanel.gameObject.SetActive(arts.Count > 1 || texts.Count > 1);
            _artLabel.text = arts.Count > 1 ? $"{arts.IndexOf(code) + 1} of {arts.Count}" : "only one";
            var label = _versions.TextLabel(code);
            _textLabel.text = label;
            _textLabel.supportRichText = true;
            Ui.OneLine(_textLabel, UiTheme.Floor);
            if (_textTip != null) _textTip.Body = texts.Count > 1 ? $"{label}\n\nClick to switch to the card's other text." : label;
        }

        /// <summary>
        /// The text note under the CARD TEXT switch (docs/dev/CARD-VERSIONS-SPEC-2026-11-03.md 5.4), against the picked list:
        /// which text this entry plays here, and why. "" for a card with one text.
        /// </summary>
        private string TextNote(CardInfo info)
        {
            var T = UiTheme.Current;
            var code = _versions.Canonical(info.Code);
            if (_versions.PlayerTexts(code).Count < 2) return "";
            var key = Banlist.BaseCode(code, _cards);
            var kind = CardVersions.KindOf(info);
            if (kind == CardVersions.TextKind.Current)
            {
                // In the campaign the switch offers only texts you own (spec 5.4): without an original copy, where to find one.
                if (SwitchTexts(code).Count > 1 || OwnedCards == null)
                    return $"<color={T.TextDimHex}>This card had different text when it came out: CARD TEXT switches to it.</color>";
                return _versions.TextRows.Earliest(key) != null
                    ? $"<color={T.TextDimHex}>This card had different text when it came out. You don't own an original copy. Old sets in the back catalog print it.</color>"
                    : $"<color={T.TextDimHex}>This card has a 2005 Goat ruling: CARD TEXT offers it under a Goat list.</color>";
            }
            var rows = _versions.TextRows;
            var row = rows.Row(code);
            var rules = TableTexts;
            var played = PlayedHere(code);
            // "Under TCG October 2026" / "At this circuit" (its own texts, no list picked) / "Under No limits".
            var under = AtCircuit ? "At this circuit" : $"Under {_banlists[_banIndex].Name}";
            var here = AtCircuit ? "at this circuit" : "under this list";
            string Good(string s) => $"<color={T.InfoSoftHex}>{s}</color>";
            string Warn(string s) => $"<color={T.WarnHex}>{s}</color>";
            if (row != null && (row.Never || row.CpuOnly))
                return Warn(row.Never ? "Original text no TCG printing carries: your decks play its current text." : "Original text only CPUs play: your decks play its current text.");
            var until = row != null && row.Until.Length >= 7 ? DeckRules.MonthYear(row.Until) : "";
            if (played == key)
                return Warn(until.Length > 0 ? $"Original text. {under} it plays its current text (errata'd {until})."
                    : kind == CardVersions.TextKind.Goat ? $"The 2005 Goat ruling. {under} it plays its current text."
                    : $"Original text. {under} it plays its current text.");
            // Allowed here, but a slot with no copy of it plays its current text (Collection.Assign, PlayTexts.ForTable).
            if (OwnedCards != null && AskedText(code) != 0 && OwnedOfText(code) == 0)
                return Warn("You don't own an original copy. Old sets in the back catalog print it.");
            if (played != code && rows.Goat(key) == played)
                return Good(until.Length > 0 ? $"Original text, as printed until {until}. At this Goat table it plays its 2005 ruling." : "At this Goat table it plays its 2005 ruling.");
            if (kind == CardVersions.TextKind.Goat)
                return Good(played == code ? $"The 2005 Goat ruling. It plays as ruled then {here}." : "The 2005 Goat ruling. Here it plays its original printed text.");
            if (rules.Printed && Format != null) return Good("Plays as printed in the Back Alley.");
            return Good(until.Length > 0 ? $"Original text, as printed until {until}. It plays as printed {here}." : $"Original text. It plays as printed {here}.");
        }

        private void ShowOdds()
        {
            var starters = new HashSet<uint>(_deck.Starters);
            int hits = _deck.Main.Count(c => starters.Contains(Banlist.BaseCode(c, _cards)));
            if (starters.Count == 0 || _deck.Main.Count == 0)
            {
                _odds.text = "Select a card and press <b>Mark starter</b> for each card that can start your combo. Starters are outlined in gold.";
                return;
            }
            var names = starters.Select(c => _cards.Get(c)?.Name ?? c.ToString()).Take(4);
            _odds.text = $"{hits} starters in {_deck.Main.Count} cards ({string.Join(", ", names)}{(starters.Count > 4 ? "..." : "")})\n"
                         + $"At least one: <b>{OpeningOdds.AtLeastOne(_deck.Main.Count, hits, 5):P1}</b> going first (5 cards), "
                         + $"<b>{OpeningOdds.AtLeastOne(_deck.Main.Count, hits, 6):P1}</b> going second (6)";
        }

        private void ShowTestProgress()
        {
            var T = UiTheme.Current;
            int done = _tester.Completed;
            if (_tester.Error != null) { _testResult.text = $"<color={T.BadHex}>Test stopped: {_tester.Error}</color>"; return; }
            if (done == 0) { _testResult.text = _tester.Running ? "Starting..." : "Your deck plays quick games against the bot, alternating who goes first."; return; }
            double pct(int w, int n) => n == 0 ? 0 : 100.0 * w / n;
            _testResult.text = $"{(_tester.Running ? $"Playing... {done}/{_tester.Games}" : $"Finished {done} games")}\n"
                               + $"<b>You won {_tester.Wins} ({pct(_tester.Wins, done):F0}%)</b>\n"
                               + $"Going first {pct(_tester.WinsFirst, _tester.GamesFirst):F0}% · second {pct(_tester.WinsSecond, _tester.GamesSecond):F0}%\n"
                               + $"Average game: {_tester.TotalTurns / (double)done:F1} turns";
        }

        /// <summary>
        /// The block under the card (copies, odds, the text note, legality, where to get it): shrinks to the floor; it takes
        /// the versions panel's room too when that's hidden (446 to 552, not 500 to 552); what still doesn't fit ends in "…"
        /// and reads whole in the block's tooltip, which shows only then (the buttons under it don't move).
        /// </summary>
        private void FitDetail(string full)
        {
            _detail.text = full;
            if (_detailTip == null)
            {
                _detail.raycastTarget = true;
                _detailTip = _detail.gameObject.AddComponent<TipOnHover>();
                _detailTip.Title = "This card in your deck";
            }
            _detailTip.Body = "";
            _detailTip.enabled = false;
            var rt = _detail.rectTransform;
            bool room = !_versionPanel.gameObject.activeSelf;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, room ? -446 : -500);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, room ? 106 : 52);
            var settings = _detail.GetGenerationSettings(new Vector2(rt.rect.width, 0));
            settings.resizeTextForBestFit = false;
            settings.fontSize = UiTheme.Floor;
            float Height(string s) => new TextGenerator().GetPreferredHeight(s, settings) / _detail.pixelsPerUnit;
            if (rt.rect.height <= 0 || Height(full) <= rt.rect.height - 1) return;
            int n = full.Length;
            string cut = full;
            while (n > 4 && Height(cut = Ui.Cut(full, n, true)) > rt.rect.height - 1) n -= 4;
            _detail.text = cut;
            ShowTip(_detailTip, full, cut: true);
        }

        /// <summary>Lays out the left column as one stack (EDITOR-REDESIGN-SPEC 4.3).</summary>
        // stage 2 stub (part 2B fills it)
        private void LayoutLeft() { }

        /// <summary>For checks: each part of the left column ("card", "versions", "detail", "opening", "row1"...), its rect and whether it shows.</summary>
        // stage 2 stub (part 2B fills it)
        public List<(string part, Rect rect, bool shown)> DebugLeftLayout() => new List<(string part, Rect rect, bool shown)>();
    }
}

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
        private TipOnHover? _textTip, _detailTip, _oddsTip, _resultTip;
        // The left column's stack (EDITOR-REDESIGN-SPEC 4.3): the card's box, the opening hand, the fixed rows and the bot block.
        private RectTransform _leftCardBox = null!, _leftOpening = null!;
        private Button[] _leftRow1 = Array.Empty<Button>(), _leftRow2 = Array.Empty<Button>();
        private Button _leftPlay = null!, _leftCancel = null!;
        private Text _leftPlayLabel = null!, _leftBotCaption = null!;
        /// <summary>The detail block's words whole (FitDetail); LayoutLeft measures and cuts them.</summary>
        private string _detailFull = "";
        /// <summary>The test result last fitted, at its size (ShowTestProgress runs every frame while games run).</summary>
        private string _resultShown = "";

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

        private bool _artHeard;

        private void BuildDetail()
        {
            var T = UiTheme.Current;
            // The card, Master Duel style (name bar, Attribute, picture, stats with icons, type bar, text). Its height is the
            // column's room left over (LayoutLeft): 20 down to the first flexible part, never under 420.
            _leftCardBox = Box(_root, 20, 20, 360, 420);
            _cardDetail = new CardDetail(_leftCardBox) { StylePicker = true };
            _cardDetail.TextSizeOverride = EditorType.Reading(18);
            _cardDetail.TagSizeOverride = (36, EditorType.Floor); // its tag chips: 36 tall targets, text at the floor (4.11)
            _cardDetail.FloorOverride = EditorType.Floor; // its printing / your-copies line fits down to 18, not 14 (4.4)
            _cardDetail.Clicked += ShowReading;
            // Click to focus: the text says when it runs on, and the wheel scrolls it from anywhere (DeckEditor.Focus).
            _cardDetail.ScrollHints = true;
            // Its "▼ more" strip 24 tall, room for the text at the floor of 18 (the fade above it moves up with it).
            if (_leftCardBox.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "MoreStrip") is RectTransform strip)
            {
                float grow = 24 - strip.offsetMax.y;
                strip.offsetMax = new Vector2(strip.offsetMax.x, 24);
                if (strip.parent.Find("MoreFade") is RectTransform fade)
                {
                    fade.offsetMin += new Vector2(0, grow);
                    fade.offsetMax += new Vector2(0, grow);
                }
            }
            _cardDetail.KeepScrollOnSameCard = true;
            _cardDetail.EmptyHint = "Click a card to read it.";
            // Its genre chips and archetype chips search for more cards like it (in a duel they stay hover-only).
            _cardDetail.GenreClicked = SearchGenre;
            _cardDetail.ArchetypesOf = info => _search.ArchetypesOf(info);
            _cardDetail.ArchetypeClicked = SearchArchetype;
            // A card's art style changed (its Artwork button): its copies in the results and the deck redraw in it.
            if (CardView.Art != null && !_artHeard)
            {
                _artHeard = true; // once: the editor is built again when the palette changes
                CardView.Art.Changed += _ =>
                {
                    if (!_root.gameObject.activeInHierarchy) return;
                    ShowResults();
                    RefreshDeck();
                };
            }

            // Under it: the card's artwork and text version (when it has several), 62 tall (EDITOR-REDESIGN-SPEC 4.3 says 58; the
            // captions take 24, the height a caption at the floor of 18 needs, and the controls sit under them at 26).
            _versionPanel = Box(_root, 20, 446, 360, 62);
            Label(0, 0, 144, 24, "ART", 12, parent: _versionPanel).color = T.Caption;
            Named(Button(0, 26, 36, 36, "<", () => CycleArt(-1), _versionPanel), "artprev");
            _artLabel = Label(40, 26, 64, 36, "", 13, TextAnchor.MiddleCenter, _versionPanel);
            _artLabel.resizeTextForBestFit = true;
            _artLabel.resizeTextMinSize = EditorType.Floor;
            _artLabel.resizeTextMaxSize = EditorType.Size(TextRole.Label);
            Named(Button(108, 26, 36, 36, ">", () => CycleArt(+1), _versionPanel), "artnext");
            Label(150, 0, 210, 24, "CARD TEXT", 12, parent: _versionPanel).color = T.Caption;
            var text = Named(Button(150, 26, 210, 36, "", CycleText, _versionPanel), "text");
            _textLabel = text.GetComponentInChildren<Text>();
            // ("Original text (until Sep 2026, CPUs only)" is long for the button: it shrinks, to the floor; "click to switch"
            // is the button's tooltip.)
            _textLabel.resizeTextForBestFit = true;
            _textLabel.resizeTextMinSize = EditorType.Floor;
            _textLabel.resizeTextMaxSize = EditorType.Size(TextRole.Label);
            _textTip = text.gameObject.AddComponent<TipOnHover>();
            _textTip.Title = "Card text";
            _versionPanel.gameObject.SetActive(false);
            // Copies in the deck, the ban list's limit, the text note: 1 to 4 lines, measured (LayoutLeft).
            _detail = Label(20, 500, 360, 48, "", 13, TextAnchor.UpperLeft);
            _detail.supportRichText = true;
            _detail.verticalOverflow = VerticalWrapMode.Truncate;
            _detail.gameObject.SetActive(false);

            // The three button rows never move (the pointer and the pad keys stay put).
            _leftRow1 = new[]
            {
                Named(Button(20, 740, 110, 36, "Add", () => { if (_selected != null) Add(_selected, side: false); }), "add"),
                Named(Button(140, 740, 110, 36, "To Side", () => { if (_selected != null) Add(_selected, side: true); }), "side"),
                Named(Button(260, 740, 120, 36, "Remove one", () => { if (_selected != null) RemoveOne(_selected.Code); }), "removeone"),
            };
            // Labeled from the start (the help names them), dimmed until a card is picked.
            _starterButton = Named(Button(20, 782, 140, 36, "Mark starter", ToggleStarter), "starter");
            var starterTip = _starterButton.gameObject.AddComponent<TipOnHover>();
            starterTip.Title = "Mark starter";
            starterTip.Body = "Mark the picked card as one that can start your combo. The left panel then shows your odds of opening with one.";
            var related = Named(Button(166, 782, 110, 36, "Related", ShowRelated), "related");
            _favoriteButton = Named(Button(282, 782, 98, 36, "☆ Favorite", ToggleFavorite), "favorite");
            _leftRow2 = new[] { _starterButton, related, _favoriteButton };
            _favoriteLabel = _favoriteButton.GetComponentInChildren<Text>();
            _starterLabel = _starterButton.GetComponentInChildren<Text>();
            // Row 3 (campaign): Find in packs, Copies (DeckEditor.Copies), the Ban Passes.
            BuildFindButton(); // (DeckEditor.FindPacks)
            BuildCopiesButton(); // the copy picker's button (DeckEditor.Copies)
            SetCardButtons(false);

            // Ban Passes (campaign): shown for cards the ban list limits.
            var passButtons = Ui.Box(_root, 264, 824, 116, 36);
            Named(Button(0, 0, 56, 36, "+ Pass", AddPass, passButtons), "passplus");
            Named(Button(60, 0, 56, 36, "− Pass", RemovePass, passButtons), "passminus");
            _passButtons = passButtons.gameObject;
            _passButtons.SetActive(false);

            // The opening hand: only with a starter marked and cards in Main (LayoutLeft stacks it over the buttons).
            _leftOpening = Box(_root, 20, 636, 360, 96);
            Label(0, 0, 360, 24, "OPENING HAND", 13, parent: _leftOpening).color = T.Caption;
            _odds = Label(0, 24, 360, 72, "", 14, TextAnchor.UpperLeft, _leftOpening);
            _odds.supportRichText = true;
            _leftOpening.gameObject.SetActive(false);

            _leftBotCaption = Label(20, 862, 360, 24, "TEST AGAINST A BOT", 13); // (4.3 says 866, 20 tall: 24 for 18)
            _leftBotCaption.color = T.Caption;
            // The bot and its deck: select boxes that open their Pickers (PICKERS spec A10). Each sits in a holder named as
            // before ("OpponentBox"), the box itself named for its pad key (p:opponent, p:opponentdeck).
            var opponentHolder = Box(_root, 20, 888, 360, 36);
            opponentHolder.name = "OpponentBox";
            _opponentBox = Picker.SelectBox(opponentHolder, 0, 0, 360, 36, "", OpenOpponentPicker, "Choose a duelist", 36);
            _opponentBox.name = "#opponent";
            _opponentLabel = _opponentBox.Find("Label").GetComponentInChildren<Text>();
            var deckHolder = Box(_root, 20, 928, 360, 36);
            deckHolder.name = "OpponentDeckBox";
            _opponentDeckBox = Picker.SelectBox(deckHolder, 0, 0, 360, 36, "", OpenOpponentDeckPicker, "Choose their deck", 36);
            _opponentDeckBox.name = "#opponentdeck";
            _opponentDeckLabel = _opponentDeckBox.Find("Label").GetComponentInChildren<Text>();
            // Play 100 games, and Cancel beside it only while games run (EDITOR-REDESIGN-SPEC 4.10).
            _leftPlay = Named(Button(20, 968, 360, 36, "Play 100 games", RunTest), "play");
            _leftPlayLabel = _leftPlay.GetComponentInChildren<Text>();
            _leftCancel = Named(Button(266, 968, 114, 36, "Cancel", () => { _tester.Cancel(); ShowTestProgress(); }), "cancel");
            _testResult = Label(20, 1008, 360, 66, "", 14, TextAnchor.UpperLeft);
            _testResult.supportRichText = true;
            if (!PaletteMutant.Is("stale")) _resultShown = ""; // (a new, empty label: the editor built again after a change of palette)
            ShowTestProgress();
        }

        private Button Named(Button button, string id)
        {
            button.name = "#" + id; // its pad key, p:<id> (DeckEditor.Pad.PlaceKey; EDITOR-REDESIGN-SPEC 6.2)
            return button;
        }

        private void ShowDetail(CardInfo info)
        {
            var T = UiTheme.Current;
            info = Resolve(info);
            _selected = info;
            // Free play has no collection: no ownership line (the detail would read the campaign's copies).
            _cardDetail.ShowOwnership = OwnedCards != null && !InCapsule; // (a capsule's pile isn't your binder)
            // Card text at the reading size (18, times Settings > Card text size; EDITOR-REDESIGN-SPEC 4.4).
            _cardDetail.TextSizeOverride = EditorType.Reading(18);
            _cardDetail.TagSizeOverride = (36, EditorType.Floor);
            _cardDetail.FloorOverride = EditorType.Floor;
            _cardDetail.Show(info);
            if (InCapsule) { CapsuleShowDetail(info); return; } // in the deck, in the pile; no list, value or versions (DeckEditor.Capsule)
            var key = Banlist.BaseCode(info.Code, _cards);
            var limits = _banlists[_banIndex];
            int allowed = limits.Allowed(info.Code, _cards);
            var legality = allowed >= 3 ? "" : allowed == 0 ? $"\n<color={T.BadHex}>{(limits.Whitelist ? "Not legal" : "Forbidden")} in {limits.Name}</color>" : $"\n<color={T.WarnHex}>Limited to {allowed} in {limits.Name}</color>";
            int passed = BanPasses.Of(_deck).Count(c => c == key);
            if (allowed < 3 && OwnedCards != null && PassAllowance != null)
                legality += NoPass?.Contains(key) == true ? $"  <color={T.TextDimHex}>(can't be passed)</color>" : passed > 0 ? $"  <color={T.InfoSoftHex}>+{passed} by Ban Pass</color>" : "";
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
            // The grade of your best copy here (the results' captions no longer carry it: EDITOR-REDESIGN-SPEC 4.8).
            if (owned > 0 && OwnedCards?.CopiesOf(key).FirstOrDefault(c => !c.AtDesk) is CardCopy best)
                ownCopies += $" · <color={Grades.Color(best.Shown)}>{Grades.Glyph(best.Shown)} {(best.IsSlab ? Grades.Label(best.Slab) : Grades.Word(best.Shown))}</color>";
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
            _artLabel.text = arts.Count > 1 ? $"{arts.IndexOf(code) + 1} of {arts.Count}" : "1 of 1"; // ("only one" is wider than the 64 px label at 18)
            var label = _versions.TextLabel(code);
            _textLabel.text = label;
            _textLabel.supportRichText = true;
            Ui.OneLine(_textLabel, EditorType.Floor);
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
            // With no starter (or an empty Main) the block hides: how to use it is Mark starter's tooltip now (4.3).
            bool shown = starters.Count > 0 && _deck.Main.Count > 0;
            _leftOpening.gameObject.SetActive(shown);
            if (shown)
            {
                var names = starters.Select(c => _cards.Get(c)?.Name ?? c.ToString()).Take(4);
                FitReading(_odds, $"{hits} starters in {_deck.Main.Count} cards ({string.Join(", ", names)}{(starters.Count > 4 ? "…" : "")})\n"
                                  + $"At least one: <b>{OpeningOdds.AtLeastOne(_deck.Main.Count, hits, 5):P1}</b> going first (5 cards), "
                                  + $"<b>{OpeningOdds.AtLeastOne(_deck.Main.Count, hits, 6):P1}</b> going second (6)", ref _oddsTip, "Opening hand");
            }
            else _odds.text = "";
            LayoutLeft();
        }

        /// <summary>For checks: the bot test block's words as drawn.</summary>
        internal string DebugTestResult => _testResult.text;

        private const string IdleTestText = "Your deck plays quick games against the bot, alternating who goes first.";

        /// <summary>The bot test block's three states (EDITOR-REDESIGN-SPEC 4.10): idle, running, finished or cancelled.</summary>
        private void ShowTestProgress()
        {
            var T = UiTheme.Current;
            bool running = _tester.Running;
            int done = _tester.Completed;
            ShowTestButtons(running, done);
            static int Pct(int w, int n) => n == 0 ? 0 : Mathf.RoundToInt(100f * w / n);
            string text = _tester.Error != null ? $"<color={T.BadHex}>Test stopped: {_tester.Error}</color>"
                : done == 0 ? (running ? "Starting…" : IdleTestText)
                : running ? $"You've won {_tester.Wins} so far ({Pct(_tester.Wins, done)}%)"
                : $"<b>You won {_tester.Wins} of {done} ({Pct(_tester.Wins, done)}%)</b>\n"
                  + $"Going first {Pct(_tester.WinsFirst, _tester.GamesFirst)}% · second {Pct(_tester.WinsSecond, _tester.GamesSecond)}%\n"
                  + $"Average game: {_tester.TotalTurns / (double)done:F1} turns";
            // (Every frame while games run: fitted again only when the words or the size changed.)
            var key = $"{EditorType.Reading(18)}|{text}";
            if (key == _resultShown) return;
            _resultShown = key;
            FitReading(_testResult, text, ref _resultTip, "Bot test");
        }

        /// <summary>
        /// Play 100 games full width when idle; while games run it is 240 wide, off, and counts them, with Cancel beside it.
        /// Cancel going away takes nothing focused with it: the selection clears and the pad's frame goes to Play.
        /// </summary>
        private void ShowTestButtons(bool running, int done)
        {
            var T = UiTheme.Current;
            bool cancel = running || Mutant("bot:cancel");
            var play = (RectTransform)_leftPlay.transform;
            play.sizeDelta = new Vector2(cancel ? 240 : 360, play.sizeDelta.y);
            _leftPlay.interactable = !running;
            _leftPlayLabel.text = running ? $"Playing… {done} of {_tester.Games}" : "Play 100 games";
            _leftPlayLabel.color = running ? T.Text.WithAlpha(0.4f) : T.Text;
            var cancelRt = (RectTransform)_leftCancel.transform;
            if (cancel == _leftCancel.gameObject.activeSelf) return;
            if (!cancel)
            {
                bool framed = PadFocus.Current == cancelRt;
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _leftCancel.gameObject)
                    EventSystem.current.SetSelectedGameObject(null!);
                _leftCancel.gameObject.SetActive(false);
                if (framed) PadFocus.FocusOn(play);
            }
            else _leftCancel.gameObject.SetActive(true);
        }

        /// <summary>
        /// A reading block (the odds, the test result): at the reading size (18 times Card text size), best fit back to the
        /// floor in its box; what still doesn't fit ends in "…" and reads whole in the block's tooltip, shown only then.
        /// </summary>
        private void FitReading(Text t, string full, ref TipOnHover? tip, string title)
        {
            int size = EditorType.Reading(18);
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = EditorType.Floor;
            t.resizeTextMaxSize = size;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            if (tip == null)
            {
                t.raycastTarget = true;
                tip = t.gameObject.AddComponent<TipOnHover>();
                tip.Title = title;
            }
            ShowTip(tip, full, CutToFit(t, full));
        }

        /// <summary>Sets the words, cut with "…" when even the floor size can't hold them in the box (true then).</summary>
        private static bool CutToFit(Text t, string full)
        {
            t.text = full;
            float room = t.rectTransform.rect.height;
            if (room <= 0 || TextHeight(t, full, EditorType.Floor) <= room + 0.5f) return false;
            int n = full.Length;
            string cut = full;
            while (n > 4 && TextHeight(t, cut = Ui.Cut(full, n, true), EditorType.Floor) > room + 0.5f) n -= 4;
            t.text = cut;
            return true;
        }

        /// <summary>A text's height (canvas units) at a size, wrapped to its box's width.</summary>
        private static float TextHeight(Text t, string s, int size) =>
            new TextGenerator().GetPreferredHeight(s, Settings(t, size)) / Mathf.Max(0.01f, t.pixelsPerUnit);

        /// <summary>The lines a text takes at a size, wrapped to its box's width.</summary>
        private static int TextLines(Text t, string s, int size)
        {
            var gen = new TextGenerator();
            gen.Populate(s, Settings(t, size));
            return gen.lineCount;
        }

        private static TextGenerationSettings Settings(Text t, int size)
        {
            var settings = t.GetGenerationSettings(new Vector2(t.rectTransform.rect.width, 0));
            settings.resizeTextForBestFit = false;
            settings.fontSize = size;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            return settings;
        }

        /// <summary>
        /// The block under the card (copies, odds, the text note, legality, where to get it). LayoutLeft gives it 24 per line
        /// at 18 (1 to 4 lines, more per line at a larger Card text size, at most 96), best fit back to the floor; what still
        /// doesn't fit ends in "…" and reads whole in the block's tooltip, which shows only then.
        /// </summary>
        private void FitDetail(string full)
        {
            _detailFull = full;
            if (_detailTip == null)
            {
                _detail.raycastTarget = true;
                _detailTip = _detail.gameObject.AddComponent<TipOnHover>();
                _detailTip.Title = "This card in your deck";
            }
            LayoutLeft();
        }

        /// <summary>The detail block's height for its words now (24 to 96 at 18), its words set and cut to fit.</summary>
        private float FitDetailBox()
        {
            int size = EditorType.Reading(18);
            _detail.fontSize = size;
            _detail.resizeTextForBestFit = true;
            _detail.resizeTextMinSize = EditorType.Floor;
            _detail.resizeTextMaxSize = size;
            float perLine = 24f * size / 18f;
            int lines = Mathf.Max(1, TextLines(_detail, _detailFull, size));
            float h = Mathf.Clamp(Mathf.Max(lines * perLine, Mathf.Ceil(TextHeight(_detail, _detailFull, size))), 24, 96);
            var rt = _detail.rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
            bool cut = CutToFit(_detail, _detailFull);
            if (_detailTip != null) ShowTip(_detailTip, _detailFull, cut);
            return h;
        }

        /// <summary>
        /// Lays out the left column as one stack (EDITOR-REDESIGN-SPEC 4.3): the button rows and the bot block stay put; from
        /// y 732 up, 6 apart, the opening hand (with a starter and cards in Main), the detail block (a card picked) and the
        /// versions panel (several arts or texts); the card takes the rest from y 20, never under 420.
        /// </summary>
        private void LayoutLeft()
        {
            if (_leftCardBox == null) return;
            const float gap = 6;
            float y = 732;
            if (_leftOpening.gameObject.activeSelf) { PlaceTop(_leftOpening, y - 96, 96); y -= 96 + gap; }
            bool detail = _selected != null && _detailFull.Length > 0;
            _detail.gameObject.SetActive(detail);
            if (detail)
            {
                float h = FitDetailBox();
                PlaceTop(_detail.rectTransform, y - h, h);
                y -= h + gap;
            }
            if (_versionPanel.gameObject.activeSelf) { PlaceTop(_versionPanel, y - 62, 62); y -= 62 + gap; }
            float cardH = Mutant("left:fixed420") ? 420 : Mathf.Max(420, y - 20);
            if (Mathf.Abs(_leftCardBox.sizeDelta.y - cardH) > 0.01f)
            {
                _leftCardBox.sizeDelta = new Vector2(_leftCardBox.sizeDelta.x, cardH);
                _cardDetail.Layout();
            }
            LiftCardPanel();
        }

        /// <summary>
        /// The card panel's own small texts (its printing line, rarity, type bar, "?", "▼ more", a stat's smaller run) lifted to
        /// the editor's floor, here and not in CardDetail, which the duel shares at its own sizes (EDITOR-REDESIGN-SPEC 4.4).
        /// After every layout: CardDetail sets those sizes again when it shows a card or lays itself out.
        /// </summary>
        private void LiftCardPanel()
        {
            int floor = EditorType.Floor;
            foreach (var t in _leftCardBox.GetComponentsInChildren<Text>(true))
            {
                if (t.supportRichText && t.text.Contains("<size=1"))
                    t.text = System.Text.RegularExpressions.Regex.Replace(t.text, "<size=1[0-7]>", $"<size={floor}>");
                bool lifted = t.fontSize < floor || (t.resizeTextForBestFit && t.resizeTextMinSize < floor);
                if (lifted) EditorType.Lift(t);
                // At the floor a text may not fit its box (a long name, the type bar, the printing line): a one-line box is cut
                // by its width, as Ui.OneLine does (every time: CardDetail sets a new name's words without its best fit); a
                // taller one with "…" where the floor size runs out.
                float h = t.rectTransform.rect.height;
                if (h > 0 && h < 2 * floor && t.text.Length > 0)
                {
                    var whole = t.text;
                    Ui.OneLine(t, floor);
                    // (A row shorter than a line at 18, the version row's 20: the line draws whole, a few px past it.)
                    t.verticalOverflow = VerticalWrapMode.Overflow;
                    // A cut name reads whole in its tooltip (shown only while it is cut).
                    if (t.rectTransform.name == "Name")
                    {
                        var tip = t.GetComponent<TipOnHover>();
                        if (tip == null && t.text != whole) { t.raycastTarget = true; tip = t.gameObject.AddComponent<TipOnHover>(); tip.Title = "Card name"; }
                        if (tip != null && !whole.EndsWith("…")) ShowTip(tip, whole, t.text != whole);
                    }
                }
                else if (lifted && t.verticalOverflow == VerticalWrapMode.Truncate && t.horizontalOverflow == HorizontalWrapMode.Wrap) CutToFit(t, t.text);
            }
        }

        private static void PlaceTop(RectTransform rt, float top, float h)
        {
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -top);
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
        }

        /// <summary>A part's rect in the 1920x1080 layout's units, from the editor root's top-left (as Box places it).</summary>
        private Rect LeftRect(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var r = _root.rect;
            var a = _root.InverseTransformPoint(corners[1]);
            var b = _root.InverseTransformPoint(corners[3]);
            return new Rect(a.x - r.xMin, r.yMax - a.y, b.x - a.x, a.y - b.y);
        }

        /// <summary>Shown in the editor (it and every parent up to the root active), whether or not the editor is open.</summary>
        private bool LeftShown(Transform t)
        {
            for (; t != null && t != _root; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        /// <summary>For checks: each part of the left column ("card", "versions", "detail", "opening", "row1"...), its rect and whether it shows.</summary>
        public List<(string part, Rect rect, bool shown)> DebugLeftLayout()
        {
            var list = new List<(string part, Rect rect, bool shown)>();
            void Part(string part, Transform? t)
            {
                if (t is RectTransform rt) list.Add((part, LeftRect(rt), LeftShown(rt)));
            }
            // A row: the union of its buttons, shown or not (row 3 is empty in free play); shown when any is.
            void Row(string part, IEnumerable<Button?> buttons)
            {
                Rect? all = null;
                bool any = false;
                foreach (var b in buttons)
                {
                    if (b == null) continue;
                    var r = LeftRect((RectTransform)b.transform);
                    all = all is Rect u ? Rect.MinMaxRect(Mathf.Min(u.xMin, r.xMin), Mathf.Min(u.yMin, r.yMin), Mathf.Max(u.xMax, r.xMax), Mathf.Max(u.yMax, r.yMax)) : r;
                    any |= LeftShown(b.transform);
                }
                if (all is Rect a) list.Add((part, a, any));
            }
            Part("card", _leftCardBox);
            Part("versions", _versionPanel);
            Part("detail", _detail.transform);
            Part("opening", _leftOpening);
            Row("row1", _leftRow1);
            Row("row2", _leftRow2);
            Row("row3", new[] { _findButton, _copiesButton }.Concat(_passButtons.GetComponentsInChildren<Button>(true)));
            Part("botcaption", _leftBotCaption.transform);
            Part("opponent", _opponentBox);
            Part("opponentdeck", _opponentDeckBox);
            Part("play", _leftPlay.transform);
            Part("cancel", _leftCancel.transform);
            Part("result", _testResult.transform);
            return list;
        }
    }
}

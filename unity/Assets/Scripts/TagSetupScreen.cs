using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.AI;

namespace YgoCampaign.Game
{
    /// <summary>Who plays a tag duel: two teams of a lead and a partner, each a character (or you) with a deck.</summary>
    public sealed class TagLineup
    {
        /// <summary>By slot: 0 your team's lead (-1 = you), 1 your partner, 2 the other team's lead, 3 their partner. Roster indices.</summary>
        public int[] Characters = { -1, 0, 0, 0 };
        public string[] Decks = { "", "", "", "" };
        /// <summary>Your partner's play when it isn't the roster's (a Tag Cup bond's sharper play); null = the roster's.</summary>
        public Ygo.Engine.AI.Personality? PartnerStyle;
        public bool YouPlay => Characters[0] < 0;
    }

    /// <summary>
    /// Free play's Tag Duel setup: you (or a character) and a partner against two duelists, Tag Force style: one shared
    /// field and LP per team, and turns going your lead, theirs, your partner, theirs.
    /// </summary>
    /// <remarks>
    /// The controller's Highlight style (C4c, JAK-77, spec E.10.4 Part 1): the screen names itself "tagsetup" (IPadSource), a
    /// Frame screen over its found buttons, starting on Start Tag Duel; the eight select boxes open their Pickers (the frame
    /// comes back to the box by its key after the redraw); B is Back and Y Random opponents (IPadScreen).
    /// </remarks>
    public sealed class TagSetupScreen : MonoBehaviour, IPadSource, IPadScreen
    {
        private static readonly string[] SlotTitles = { "YOU", "YOUR PARTNER", "OPPONENT", "THEIR PARTNER" };

        private RectTransform _root = null!, _slots = null!;
        private Text _status = null!;
        private List<Personality> _roster = new List<Personality>();
        private Func<int, bool> _isFree = _ => true;
        private Func<int, List<string>> _decksFor = _ => new List<string>();
        private readonly TagLineup _lineup = new TagLineup();
        private readonly System.Random _rng = new System.Random();

        public event Action<TagLineup>? Start;
        /// <summary>What your partner says beside you with a deck (DuelController.PartnerQuote, the duel log's line too).</summary>
        public Func<Personality, string, string>? PartnerQuote;
        public event Action? Back;
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        /// <summary>
        /// What the seats' Pickers show (PICKERS spec A8): who you've met, deck titles, stars and ban lists. The roster and who's
        /// open in free play are this screen's own (Init); set by the game after Init.
        /// </summary>
        public DuelistPickerData PickerData = new DuelistPickerData();

        /// <param name="decksFor">Deck choices for a roster index (-1 = you: every deck).</param>
        public void Init(List<Personality> roster, Func<int, bool> isFree, Func<int, List<string>> decksFor)
        {
            using var navy = UiTheme.Hold(Palette.Classic, "tag-setup"); // this screen stays navy in every palette for now (JAK-214)
            _roster = roster;
            _isFree = isFree;
            _decksFor = decksFor;
            _root = Ui.Overlay(transform, "TagSetup", 34);
            Ui.Image(_root, Ui.Hex("#0B0E15"));
            Typography.Strong(Ui.Text(Ui.Box(_root, 110, 50, 1200, 90), "TAG DUEL", TextRole.Display, Ui.Hex("#FFC940"), TextAnchor.MiddleLeft));
            Ui.Text(Ui.Box(_root, 110, 138, 1700, 60),
                "Two against two. Each team shares one field, one Graveyard and 8,000 LP; each duelist has their own Deck and hand. "
                + "Turns go: your team's lead, theirs, your partner, theirs, and around again.", TextRole.Body, new Color(0.75f, 0.78f, 0.86f), TextAnchor.UpperLeft);
            _slots = Ui.Box(_root, 110, 220, 1700, 640);
            Typography.Strong(Ui.Text(Ui.Box(_root, 900, 470, 120, 80), "VS", TextRole.Display, Color.white));
            Ui.BoxButton(_root, 110, 920, 240, 64, "Back", () => { Close(); Back?.Invoke(); }, TextRole.Subhead);
            Ui.BoxButton(_root, 1010, 920, 340, 64, "Random opponents", () => { Randomize(2); Randomize(3); Show(); }, TextRole.Subhead);
            var start = Ui.BoxButton(_root, 1370, 920, 440, 64, "Start Tag Duel", StartTag, TextRole.Heading);
            start.targetGraphic.color = Ui.Hex("#B8432F");
            _start = (RectTransform)start.transform;
            _status = Ui.Text(Ui.Box(_root, 110, 1000, 1700, 40), "", TextRole.Small, new Color(0.8f, 0.83f, 0.9f), TextAnchor.MiddleLeft);
            _root.gameObject.SetActive(false);
#if ENABLE_INPUT_SYSTEM
            PadFocus.Zones(_root, new PadZone { Id = "tag", Area = _root, StartAt = () => _start });
            PadFocus.AddSource(this);
            PadFocus.Register(this);
#endif
        }

        // ---- The controller's Highlight style (PadFocus) ---------------------------------------------------------------

        /// <summary>Start Tag Duel (built once, with the screen): the Highlight style's start.</summary>
        private RectTransform? _start;

        public PadScreen? PadScreenNow()
        {
#if ENABLE_INPUT_SYSTEM
            if (_root != null && _root.gameObject.activeInHierarchy && CampaignScenes.DebugPadMutant != "s:tag" && PadFocus.InFront(_root))
                return new PadScreen("tagsetup", PadKind.Frame, _root);
#endif
            return null;
        }

        RectTransform IPadScreen.Owner => _root;
        bool IPadScreen.PadMove(Vector2Int dir, bool repeat) => false;

        /// <summary>B: Back (as its button). Y: Random opponents (as its button). LB/RB, View, LT/RT, R3 taken, unused. Nothing while a Picker or the keyboard is open.</summary>
        bool IPadScreen.PadButton(PadAction action)
        {
            if (Picker.AnyOpen || !IsOpen) return false;
            if (action == PadAction.Back)
            {
                Close();
                Back?.Invoke();
                return true;
            }
            if (action == PadAction.Extra)
            {
                Randomize(2);
                Randomize(3);
                Show();
                return true;
            }
            // LB/RB, View, LT/RT, R3: taken, unused (never the duel's prompt under the screen).
            return CampaignScenes.Unused(action);
        }

        string? IPadScreen.PadLegend => ControllerBindings.Cached("tagsetup", () =>
            $"{ControllerBindings.Label(PadAction.Select)}  choose  ·  {ControllerBindings.Label(PadAction.Back)}  back  ·  {ControllerBindings.Label(PadAction.Extra)}  random  ·  "
            + $"D-pad / stick  move  ·  {ControllerBindings.SwitchHint(PadStyle.Cursor)}");

        public void Open()
        {
            if (_lineup.Decks[0].Length == 0)
            {
                _lineup.Decks[0] = _decksFor(-1)[0];
                for (int s = 1; s < 4; s++) Randomize(s);
            }
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Show();
        }

        public void Close() => _root.gameObject.SetActive(false);

        /// <summary>Start Tag Duel: the lineup drawn (one who may not be named is replaced and drawn first, and nothing starts).</summary>
        private void StartTag()
        {
            if (SettleLineup("tagstart")) { Show(); return; }
            Close();
            Start?.Invoke(_lineup);
        }

        /// <summary>
        /// The remembered lineup, checked against this save: a seat left on a duelist it may not name (one picked before a Start
        /// over) goes to a duelist open in free play who isn't in another seat. True when a seat changed.
        /// </summary>
        /// <param name="at">For checks: the `-secretsmutant` that switches this one place off (freepick: all of them, Free Duel's too).</param>
        private bool SettleLineup(string at)
        {
            if (CampaignState.SecretsMutant("freepick") || CampaignState.SecretsMutant(at)) return false;
            bool changed = false;
            for (int slot = 0; slot < 4; slot++)
            {
                int c = _lineup.Characters[slot];
                if (c < 0 || PickerData.Named(_roster[c].Id)) continue;
                Randomize(slot);
                changed |= _lineup.Characters[slot] != c;
            }
            return changed;
        }

        private void Randomize(int slot)
        {
            var free = new List<int>();
            for (int i = 0; i < _roster.Count; i++)
                if (_isFree(i) && Array.IndexOf(_lineup.Characters, i) < 0) free.Add(i);
            if (free.Count == 0) return;
            _lineup.Characters[slot] = free[_rng.Next(free.Count)];
            _lineup.Decks[slot] = _decksFor(_lineup.Characters[slot])[0];
        }

        /// <summary>
        /// CHOOSE A DUELIST for a seat: the duelists open in free play (and You, in the first seat only), as the arrows stepped;
        /// a duelist already in another seat may be picked again, as before. A pick sets them and their first deck.
        /// </summary>
        private void OpenDuelistPicker(int slot)
        {
            var data = Data();
            var spec = DuelistPickers.Duelists("tag.duelist", data, offerYou: slot == 0, _lineup.Characters[slot], i => _decksFor(i));
            Picker.Open(_root, spec, id =>
            {
                if (DuelistPickers.IndexOf(id) is not int pick || (pick < 0 && slot != 0) || (pick >= 0 && (pick >= _roster.Count || !_isFree(pick)))) return;
                _lineup.Characters[slot] = pick;
                _lineup.Decks[slot] = _decksFor(pick)[0];
                Show();
            });
        }

        /// <summary>CHOOSE THEIR DECK for a seat: the seat's duelist's own decks first, then every deck A-Z.</summary>
        private void OpenDeckPicker(int slot)
        {
            var choices = _decksFor(_lineup.Characters[slot]);
            var spec = DuelistPickers.Decks("tag.deck", Data(), _lineup.Characters[slot], choices, _lineup.Decks[slot]);
            Picker.Open(_root, spec, id =>
            {
                if (!choices.Contains(id)) return;
                _lineup.Decks[slot] = id;
                Show();
            });
        }

        private DuelistPickerData Data() => new DuelistPickerData
        {
            Roster = _roster, Offered = _isFree, Met = PickerData.Met, DeckTitle = PickerData.DeckTitle, Stars = PickerData.Stars, BanlistOf = PickerData.BanlistOf,
            Named = id => CampaignState.SecretsMutant("ownertag") || PickerData.Named(id),
        };

        private void Show()
        {
            using var navy = UiTheme.Hold(Palette.Classic, "tag-setup-seats"); // this screen stays navy in every palette for now (JAK-214)
            SettleLineup("tagdraw");
            for (int i = _slots.childCount - 1; i >= 0; i--) Destroy(_slots.GetChild(i).gameObject);
            for (int slot = 0; slot < 4; slot++)
            {
                int s = slot;
                // Your team on the left, theirs on the right; lead above partner.
                float x = slot < 2 ? 0 : 920, y = slot % 2 == 0 ? 0 : 330;
                var panel = Ui.Box(_slots, x, y, 780, 300);
                Ui.Image(panel, Ui.Hex("#161B27"));
                Ui.Image(Ui.Box(panel, 0, 0, 780, 6), slot < 2 ? Ui.Hex("#4C8DFF") : Ui.Hex("#FF5A5A"));
                int c = _lineup.Characters[slot];
                // A portrait column on the left; the seat's controls to its right.
                if (c >= 0) Portraits.Place(Ui.Box(panel, 14, 14, 210, 280), _roster[c].Id, mirror: slot >= 2);
                else Typography.Strong(Ui.Text(Ui.Box(panel, 14, 14, 210, 280), "YOU", TextRole.Title, new Color(1, 1, 1, 0.18f)));
                var who = c < 0 ? "You" : _roster[c].DisplayName;
                var style = c < 0 ? "You play this seat; your partner plays theirs." : _roster[c].StyleSummary;
                const float L = 236, W = 530;
                Ui.Text(Ui.Box(panel, L, 20, W, 30), SlotTitles[slot], TextRole.Small, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft);
                // The seat's duelist and deck: select boxes that open their Pickers (PICKERS spec A8; the arrows went).
                var whoBox = Picker.SelectBox(panel, L, 58, W, 56, "", () => OpenDuelistPicker(s), "Choose a duelist");
                whoBox.name = $"DuelistBox{s}";
                _boxes[s * 2] = whoBox;
                if (whoBox.Find("Label")?.GetComponentInChildren<Text>() is Text whoText) Ui.OneLine(Ui.Plain(whoText, who), UiTheme.Floor);
                Ui.Text(Ui.Box(panel, L, 120, W, 28), style, TextRole.Small, new Color(0.75f, 0.78f, 0.86f));
                var deckBox = Picker.SelectBox(panel, L, 160, W, 52, "", () => OpenDeckPicker(s), "Choose a deck");
                deckBox.name = $"DeckBox{s}";
                _boxes[s * 2 + 1] = deckBox;
                if (deckBox.Find("Label")?.GetComponentInChildren<Text>() is Text deckText)
                    Ui.OneLine(Ui.Plain(deckText, $"Deck: {CampaignState.SlugTitle(_lineup.Decks[slot])}"), UiTheme.Floor);
                // Your partner says their partner line (the duel's own PartnerQuote: TagPartners.Greeting); everyone else, their intro.
                var said = c < 0 ? "" : slot == 1 && _lineup.YouPlay && PartnerQuote != null
                    ? PartnerQuote(_roster[c], _lineup.Decks[slot])
                    : _roster[c].Intro;
                _quotes[slot] = said;
                if (said.Length > 0)
                    Typography.Italic(Ui.Text(Ui.Box(panel, L, 226, W, 60), $"“{said}”", TextRole.Small, Ui.Hex("#F2E6B8")));
            }
            _status.text = _lineup.YouPlay ? "You lead your team. When it's your partner's turn, they play it." : "Watching four duelists.";
        }

        private readonly RectTransform?[] _boxes = new RectTransform?[8];

        /// <summary>For checks: the centre on screen of a seat's duelist box (<paramref name="deck"/> false) or deck box; null when not drawn.</summary>
        public Vector2? DebugBoxOnScreen(int slot, bool deck) => _boxes[slot * 2 + (deck ? 1 : 0)] is RectTransform rt && rt != null && rt.gameObject.activeInHierarchy
            ? RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)) : (Vector2?)null;

        /// <summary>For checks: opens a seat's duelist (or deck) Picker, as a click on its box does.</summary>
        public void DebugOpenPicker(int slot, bool deck) { if (deck) OpenDeckPicker(slot); else OpenDuelistPicker(slot); }

        /// <summary>For checks: the screen's root, a seat's duelist box (<paramref name="deck"/> false) or deck box, and Start Tag Duel.</summary>
        internal RectTransform? DebugRoot => _root;
        internal RectTransform? DebugBox(int slot, bool deck) => _boxes[slot * 2 + (deck ? 1 : 0)] is RectTransform rt && rt != null ? rt : null;
        internal RectTransform? DebugStartButton => _start;

        /// <summary>For automated checks: the lineup and starting it.</summary>
        public TagLineup DebugLineup => _lineup;
        public void DebugStart() => StartTag();
        /// <summary>For automated checks: each seat's quote as drawn ("" for none), after redrawing the lineup as it stands.</summary>
        public string[] DebugQuotes() { Show(); return (string[])_quotes.Clone(); }
        private readonly string[] _quotes = { "", "", "", "" };
    }
}

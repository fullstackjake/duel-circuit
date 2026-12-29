using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Changing phase (Master Duel's "Select Phase to Change to"): the turn disc opens a bar of the six phases, the ones
    /// you can go to lit up and the current one marked. One click goes there: Main Phase 2 from Main Phase 1 passes
    /// through the Battle Phase for you, and End from Main Phase 1 skips it. B and E work too; the controller's B with nothing
    /// open opens the bar on the current phase (JAK-116: Y reads the card now).
    /// </summary>
    public sealed partial class BoardView
    {
        private const string ToBattle = "Go to the Battle Phase", ToMain2 = "Go to Main Phase 2", ToEnd = "End your turn";
        private RectTransform? _phasePicker;
        /// <summary>Main Phase 2 asked for from Main Phase 1: taken as soon as the Battle Phase lets you.</summary>
        private bool _pendingMain2;
        private int _pendingTurn;

        /// <summary>The phases you can go to now, from the current decision.</summary>
        private (bool battle, bool main2, bool end) Reachable()
        {
            var set = Prompt.Current;
            if (set == null || !(set.Prompt is IdlePrompt || set.Prompt is BattlePrompt)) return (false, false, false);
            bool Has(string label) => set.Choices.Any(c => c.Card == null && c.Label == label);
            bool battle = Has(ToBattle), main2 = Has(ToMain2), end = Has(ToEnd);
            // From Main Phase 1, Main Phase 2 is through the Battle Phase.
            return (battle, main2 || battle, end);
        }

        /// <summary>The turn disc was clicked (or the controller's B with nothing open: OpenPhasesByBack): on your turn, the phase bar.</summary>
        public void OpenPhasePicker()
        {
            var (battle, main2, end) = Reachable();
            if (!battle && !main2 && !end) return;
            ClosePhasePicker();
            CloseActionMenu();
            var root = Ui.Stretched("PhasePicker", _field, Vector2.zero, Vector2.one);
            _phasePicker = root;
            var dim = Ui.Image(root, B.Scrim.WithAlpha(0.45f)).Paint(t => t.Scrim);
            Ui.Clickable((RectTransform)dim.transform, ClosePhasePicker);
            var panel = Ui.Placed("Panel", root, new Vector2(0, -60), new Vector2(1240, 330));
            Ui.Image(panel, B.PhasePanel.WithAlpha(0.96f)).Paint(t => t.PhasePanel);
            var edge = panel.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.45f, 0.7f, 1f, 0.5f);
            edge.effectDistance = new Vector2(2, -2);
            Typography.Strong(Ui.Text(Ui.Placed("Title", panel, new Vector2(0, 130), new Vector2(1000, 40)), "Change phase", TextRole.Heading, B.Text).Paint(t => t.Text));

            ushort now = _lastBoard?.Phase ?? 0;
            int current = now switch
            {
                Phase.Draw => 0, Phase.Standby => 1, Phase.Main1 => 2, Phase.Main2 => 4, Phase.End => 5,
                _ => (now & (Phase.BattleStart | Phase.BattleStep | Phase.Damage | Phase.DamageCal | Phase.Battle)) != 0 ? 3 : 2,
            };
            var phases = new (string label, bool reachable, Action go)[]
            {
                ("Draw", false, () => { }), ("Standby", false, () => { }), ("Main 1", false, () => { }),
                ("Battle", battle && current < 3, () => GoToPhase("battle")),
                ("Main 2", main2 && current < 4, () => GoToPhase("main2")),
                ("End", end, () => GoToPhase("end")),
            };
            _phaseLit.Clear();
            _phaseHere = null;
            for (int i = 0; i < phases.Length; i++)
            {
                var (label, reachable, go) = phases[i];
                float x = -500 + i * 200;
                if (i > 0) Ui.Image(Ui.Placed("Link", panel, new Vector2(x - 100, 10), new Vector2(84, 3)), new Color(1, 1, 1, 0.18f)).raycastTarget = false;
                var disc = Icons.Disc(panel, new Vector2(x, 10), label, () => { if (reachable) go(); }, size: 112, primary: reachable);
                var group = disc.gameObject.AddComponent<CanvasGroup>();
                group.alpha = reachable || i == current ? 1f : 0.32f;
                // The current phase can have the controller's focus too (B opens the bar on it, JAK-116): a click there changes nothing.
                group.interactable = group.blocksRaycasts = reachable || i == current;
                if (reachable) _phaseLit.Add(label);
                if (i == current) _phaseHere = disc.Find("Fill") as RectTransform ?? disc;
                if (i == current)
                    Ui.Text(Ui.Placed("Here", panel, new Vector2(x, 92), new Vector2(60, 30)), "▼", TextRole.Heading, B.Text).Paint(t => t.Text).raycastTarget = false;
            }
            SizedLabel(Ui.Text(Ui.Placed("Keys", panel, new Vector2(0, -98), new Vector2(1000, 24)), "B: Battle Phase  ·  M: Main Phase 2  ·  E: end your turn  ·  Esc: cancel", TextRole.Caption,
                new Color(1, 1, 1, 0.5f)), TextRole.Caption, "Keys").raycastTarget = false;
            Ui.Button(panel, "Cancel", new Vector2(0, -136), new Vector2(240, 44), ClosePhasePicker);
            root.SetAsLastSibling();
        }

        public void ClosePhasePicker()
        {
            if (_phasePicker != null) Destroy(_phasePicker.gameObject);
            _phasePicker = null;
            _phaseHere = null;
            _phaseCursorFrom = null;
        }

        /// <summary>Whether the phase bar is open (for checks).</summary>
        public bool PhasePickerOpen => _phasePicker != null;

        /// <summary>The lit phases in the open bar (you can go there), and the current phase's disc (its hit area).</summary>
        private readonly List<string> _phaseLit = new List<string>();
        private RectTransform? _phaseHere;
        /// <summary>Where the Cursor style's pointer was when B opened the bar (it goes back there when B closes it).</summary>
        private Vector2? _phaseCursorFrom;

        /// <summary>The lit phases in the open bar (for checks): the ones a click goes to, not the current one.</summary>
        public List<string> DebugPhasePicker() => _phasePicker == null ? new List<string>() : new List<string>(_phaseLit);

        /// <summary>For checks: the open bar's current-phase disc (its hit area), null when closed.</summary>
        public RectTransform? DebugPhaseHere => _phasePicker != null ? _phaseHere : null;

        /// <summary>
        /// Nothing is over the field: no reader, lesson menu, field check, card or pile menu, pile viewer or picker, phase bar,
        /// Concede, replay moments, dialog, gear menu or history (JAK-116: B opens the phase bar, a hold of B skips, only then).
        /// </summary>
        public bool NothingOverField =>
            _reader == null && _lessonMenu == null && !CheckingField && _actionMenu == null && _pileViewer == null && _phasePicker == null
            && _concedeDialog == null && _momentsPanel == null && !_gearMenu.gameObject.activeSelf && !_historyOpen
            && (Dialogs == null || Dialogs.Root == null || !Dialogs.Root.gameObject.activeInHierarchy || Dialogs.Kind.Length == 0);

        /// <summary>
        /// The controller's B with nothing over the field at your turn's own decision (an idle or battle prompt that can neither
        /// cancel nor finish), when no B closed something this press (JAK-116, owner 2026-12-12): the phase bar opens with the
        /// focus (Highlight) or the pointer (Cursor) on the CURRENT phase, never on one a click would go to, so B then A ends nothing.
        /// True if it opened.
        /// </summary>
        public bool OpenPhasesByBack()
        {
            if (PadSettings.DebugFbMutant == "fb:bphases") return false;
            if (!_humanMode || !NothingOverField || BackClosedThisFrame) return false;
            var set = Prompt.Current;
            if (set == null || !(set.Prompt is IdlePrompt || set.Prompt is BattlePrompt) || set.CanCancel || set.CanFinish) return false;
            var from = ControllerSupport.Instance != null ? ControllerSupport.Instance.CursorPosition : (Vector2?)null;
            OpenPhasePicker();
            if (_phasePicker == null || _phaseHere == null) return _phasePicker != null;
            var here = _phaseHere;
            PadFocusPhase(here);
            // The Cursor style: the pointer onto the current phase (it goes back where it was when B closes the bar).
            if (!PadFocus.Owns && ControllerSupport.Instance is ControllerSupport pad && pad.IsActive)
            {
                _phaseCursorFrom = from;
                pad.FocusAt(RectTransformUtility.WorldToScreenPoint(null, here.TransformPoint(here.rect.center)));
            }
            return true;
        }

        /// <summary>The controller's B on the open phase bar in the Cursor style: closed, the pointer back where B opened it from.</summary>
        public void ClosePhasePickerFromPad()
        {
            var back = _phaseCursorFrom;
            ClosePhasePicker();
            if (back is Vector2 at) ControllerSupport.Instance?.FocusAt(at);
        }

        /// <summary>The frame the board's B closed something over the field (BoardView.Pad's PadBack): that press opens nothing.</summary>
        private int _padBackClosedFrame = -10;
        public bool BackClosedThisFrame => _padBackClosedFrame == Time.frameCount;

        /// <summary>
        /// Goes to a phase ("battle", "main2", "end") if you can from here. "main2" from Main Phase 1 goes through the
        /// Battle Phase; "main2-direct" (the M key) only moves when Main Phase 2 is offered right now, so a stray key
        /// never starts a Battle Phase.
        /// </summary>
        public bool GoToPhase(string phase)
        {
            var set = Prompt.Current;
            if (set == null) return false;
            int Choice(string label) => set.Choices.FindIndex(c => c.Card == null && c.Label == label);
            int pick = -1;
            switch (phase)
            {
                case "battle": pick = Choice(ToBattle); break;
                case "end": pick = Choice(ToEnd); break;
                case "main2":
                    pick = Choice(ToMain2);
                    if (pick < 0 && (pick = Choice(ToBattle)) >= 0) { _pendingMain2 = true; _pendingTurn = _lastBoard?.Turn ?? 0; }
                    break;
                case "main2-direct": pick = Choice(ToMain2); break;
            }
            if (pick < 0) return false;
            ClosePhasePicker();
            CloseActionMenu();
            Prompt.ClickChoice(pick);
            return true;
        }

        /// <summary>Called each frame: a Main Phase 2 asked for from Main Phase 1 is taken once the Battle Phase asks.</summary>
        private void UpdatePendingPhase()
        {
            if (!_pendingMain2) return;
            if (_lastBoard != null && _lastBoard.Turn != _pendingTurn) { _pendingMain2 = false; return; }
            var set = Prompt.Current;
            if (set?.Prompt is BattlePrompt)
            {
                int pick = set.Choices.FindIndex(c => c.Card == null && c.Label == ToMain2);
                _pendingMain2 = false;
                if (pick >= 0) Prompt.ClickChoice(pick);
            }
            else if (set?.Prompt is IdlePrompt && _lastBoard?.Phase == Phase.Main2) _pendingMain2 = false;
        }

        // ---- The turn shown (JAK-94 item 4) -------------------------------------------------------------------------------
        // The ring (turn and phase words, its colour), the header line and the lit plate read the turn SHOWN, never the board:
        // the duel's step draws the board before its animations play, so the banners (BoardFx.Play) move the shown turn on
        // when they enter, and the batch ends on the board's turn. Every other redraw shows the board's turn at once.

        /// <summary>
        /// For checks (`-boardmutant &lt;name&gt;`, only on a `-boardcheck` run): one JAK-94 stage 1 behaviour switched off, so
        /// the check row that guards it must fail. "" in play. Names: DuelController.BoardCheck.Stage1 (U1) and .Stage1b (U2).
        /// </summary>
        public static string DebugStage1Mutant = "";

        private int _shownTurn, _shownTurnPlayer;
        private ushort _shownPhase;
        private string _ringTurnText = "", _ringPhaseText = "";

        /// <summary>Shows a turn on the ring, the header and the lit plate (BoardFx calls it as a banner enters).</summary>
        public void ShowTurnState(int turn, int turnPlayer, ushort phase)
        {
            // A new turn shows: the last turn's banner still sweeping out goes this frame (JAK-126; its own banner stays).
            if (turn > _shownTurn) Fx?.NewTurnShown();
            _shownTurn = Math.Max(0, turn);
            _shownTurnPlayer = turnPlayer;
            _shownPhase = phase;
            RefreshTurnDisplay();
        }

        /// <summary>A new turn's banner enters: the next turn, the player's, no phase yet (never past the board's turn).</summary>
        public void ShowNextTurn(int turnPlayer)
        {
            int next = _shownTurn + 1;
            if (_lastBoard != null && _lastBoard.Turn > 0) next = Math.Min(next, _lastBoard.Turn);
            ShowTurnState(next, turnPlayer, 0);
        }

        /// <summary>A phase begins (its banner enters, or its time in the batch comes): same turn, that phase.</summary>
        public void ShowPhase(ushort phase) => ShowTurnState(_shownTurn, _shownTurnPlayer, phase);

        /// <summary>
        /// A phase began in the turn (BoardFx.Play: the batch's last turn message is a phase): the board's phase is that turn's
        /// own from now on, so the new-turn latch ends (its End Phase is "End", not "no phase yet"). JAK-126 review.
        /// </summary>
        public void PhaseMoved()
        {
            if (DebugStage1Mutant != "latchend") _phaselessTurn = -1;
        }

        /// <summary>For checks: forget the new-turn latch (a probe of the duel's own board put it there).</summary>
        public void DebugEndTurnLatch() => _phaselessTurn = -1;

        // The board keeps the last turn's phase (End) into a new turn until the core says which phase begins: a turn
        // shown at its start has no phase, and stays so until the board's phase changes (or a phase banner shows one).
        private int _phaselessTurn = -1;
        private ushort _stalePhase;

        /// <summary>
        /// The shown turn becomes the board's (the last redraw's). <paramref name="newTurn"/>: the batch ended on a new turn
        /// (its banner): that turn shows with no phase, not the last turn's End Phase the board still holds.
        /// </summary>
        public void SyncTurnState(bool newTurn = false)
        {
            var b = _lastBoard;
            if (b == null) return;
            bool endphase = DebugStage1Mutant == "endphase"; // a check's mutant: the old turn's phase shows into the new turn
            if (newTurn && !endphase) { _phaselessTurn = b.Turn; _stalePhase = b.Phase; }
            // The phase has moved on in that turn: from now on the board's phase is the turn's own (its own End Phase shows).
            else if (b.Turn == _phaselessTurn && b.Phase != _stalePhase && DebugStage1Mutant != "latchend") _phaselessTurn = -1;
            bool phaseless = b.Turn == 0 || (!endphase && b.Turn == _phaselessTurn && b.Phase == _stalePhase);
            ShowTurnState(b.Turn, b.TurnPlayer, phaseless ? (ushort)0 : b.Phase);
        }

        /// <summary>
        /// A replay jump or a skip to the next turn has drawn the board (a plain Render, synced from the board): when the jump
        /// ended on a new turn (its last turn or phase message was NewTurn), the board still holds the last turn's phase (End),
        /// so the new turn shows with no phase, as the duel's step shows it (JAK-126). The engine's BoardState is not touched.
        /// </summary>
        public void ShowJumpedTurn(bool endedOnNewTurn)
        {
            if (endedOnNewTurn) { if (DebugStage1Mutant != "jumpend") SyncTurnState(newTurn: true); }
            else { PhaseMoved(); SyncTurnState(); } // it stopped on a phase: the board's phase is that turn's own
        }

        /// <summary>Writes the shown turn to the ring, the header and the lit plate.</summary>
        private void RefreshTurnDisplay()
        {
            if (_header == null || _phaseLabel == null) return; // not built yet
            _header.text = HeaderText(_shownTurn, _shownTurnPlayer >= 0 && _shownTurnPlayer < _names.Length ? _names[_shownTurnPlayer] : "", _shownPhase, _replayMode);
            UpdatePhaseButton();
            SetActivePanel(_shownTurn == 0 ? -1 : _shownTurnPlayer);
            UpdateHeaderPill(); // the turn header pill reads the same shown turn, on the same frame (JAK-96)
        }

        /// <summary>
        /// The header line: its parts joined by "  -  ", the empty ones left out (no trailing dash before the first phase).
        /// "REPLAY  -  Turn 5  -  Bunny Rex  -  Main Phase 1", "Turn 1  -  Bunny Rex", "Starting duel..." (design note E).
        /// </summary>
        private string HeaderText(int turn, string name, ushort phase, bool replay)
        {
            var phaseName = phase == 0 ? "" : Phase.Name(phase);
            if (DebugStage1Mutant == "dash") // the line as it was: a trailing dash before the first phase
                return (replay ? "REPLAY  -  " : "") + (turn == 0 ? "Starting duel..." : $"{TurnText(turn)}  -  {name}  -  {phaseName}");
            var parts = new List<string>(4);
            if (replay) parts.Add("REPLAY");
            if (turn == 0) parts.Add("Starting duel...");
            else
            {
                parts.Add(TurnText(turn));
                if (!string.IsNullOrWhiteSpace(name)) parts.Add(name.Trim());
                if (phaseName.Length > 0) parts.Add(phaseName);
            }
            return string.Join("  -  ", parts);
        }

        /// <summary>For checks: what the ring (its turn and phase words), the header and the lit plate show now.</summary>
        public (string ringTurn, string ringPhase, string header, int lit) DebugTurnDisplay => (_ringTurnText, _ringPhaseText, _header.text, _activePanel);

        /// <summary>For checks: the turn shown (turn, turn player, phase).</summary>
        public (int turn, int player, ushort phase) DebugShownTurn => (_shownTurn, _shownTurnPlayer, _shownPhase);

        /// <summary>For checks: writes the header for a state of the check's choosing (through the real line) and returns it.</summary>
        public string DebugHeader(int turn, string name, ushort phase, bool replay)
        {
            _header.text = HeaderText(turn, name, phase, replay);
            return _header.text;
        }

        /// <summary>For checks: the header back to the turn shown.</summary>
        public void DebugRefreshTurnDisplay() => RefreshTurnDisplay();

        // ---- The banners' words and colour, the ring's pulse (JAK-95) -----------------------------------------------------

        /// <summary>A banner for <paramref name="player"/>'s turn is blue: your seat, or the near seat when watching; else red.</summary>
        internal bool BannerBlue(int player) => player == (HumanSeat >= 0 ? HumanSeat : 0);

        /// <summary>
        /// The turn banner's words for <paramref name="player"/>'s turn as the turn shown says now (design note C), split into
        /// the name (the part a long one may lose) and the rest: ("", "YOUR TURN · TURN 7"), ("MIKA", "'S TURN · TURN 6"); in
        /// a tag duel your partner's turn names the partner as your plate does; an alley duel's turn reads "TURN 34 / 40".
        /// </summary>
        internal (string name, string suffix) TurnBannerWords(int player)
        {
            var turn = TurnText(_shownTurn).ToUpperInvariant();
            if (HumanSeat >= 0 && player == HumanSeat && YourSideTurn(player) == "Your turn") return ("", $"YOUR TURN · {turn}");
            var shown = PlayerName(player).Trim();
            // A replay of your own duel watches both seats (HiddenSeat -1), and your seat's recorded name is the game's own
            // "You" ("You & Ryo" in a tag duel): that is still your turn, never "YOU'S TURN". The mutant `youword` forgets it.
            if (shown == "You" && DebugStage1Mutant != "youword") return ("", $"YOUR TURN · {turn}");
            var name = shown.ToUpperInvariant();
            return name.Length == 0 ? ("", turn) : (name, $"'S TURN · {turn}");
        }

        /// <summary>For checks: canvas units to screen pixels (the field's scale on screen).</summary>
        internal float DebugCanvasScale => _field.lossyScale.x;

        /// <summary>For checks: a seat's waiting tag partner (its character id and name), to put back after a staged one.</summary>
        internal (string id, string name) DebugPartner(int p) => (_partnerId[p], _partnerName[p] != null ? _partnerName[p].text : "");

        /// <summary>
        /// For checks: what the banners keep clear of on the centre line, in screen pixels: each side's Main Monster Zones
        /// ("mz{p}:{i}"), Spell &amp; Trap Zones ("sz{p}:{i}") and Field Zone ("fz{p}") as 86x120 card places, the two Extra
        /// Monster Zones ("emz5", "emz6", which a banner may cross), both plates' panes and the turn ring.
        /// </summary>
        internal List<(string what, Rect rect)> DebugCentreLineObstacles()
        {
            var list = new List<(string, Rect)>();
            Rect Probe(Vector2 at)
            {
                var probe = Ui.Placed("ZoneProbe", _field, at, CardView.FieldSize);
                var r = ScreenRect(probe);
                DestroyImmediate(probe.gameObject);
                return r;
            }
            for (int p = 0; p < 2; p++)
            {
                for (int i = 0; i < 5; i++)
                {
                    list.Add(($"mz{p}:{i}", Probe(MonsterZone(p, i))));
                    list.Add(($"sz{p}:{i}", Probe(SpellZone(p, i))));
                }
                list.Add(($"fz{p}", Probe(SpellZone(p, 5))));
                list.Add(($"plate{p}", DebugFrameRect(p))); // the whole plate: its frame and the portrait over it (JAK-163)
            }
            list.Add(("emz5", Probe(MonsterZone(0, 5))));
            list.Add(("emz6", Probe(MonsterZone(0, 6))));
            list.Add(("ring", ScreenRect(_phaseRt)));
            return list;
        }

        private float _pulseStart = -1, _pulseLength;
        private bool _pulseCalm, _pulseOn;
        private float _pulseGlow;
        /// <summary>The halo's alpha as the colour rule (UpdatePhaseButton) set it: the pulse draws over it, never into it.</summary>
        private float _ruleHaloAlpha = 0.35f;
        private RawImage? _ripple;
        private Image? _headerPulse;

        /// <summary>
        /// The turn ring (and the header line where it is shown) pulses for <paramref name="seconds"/>: brighter, and a
        /// little bigger with a white ripple going out (design note E). <paramref name="calm"/>: Reduced motion, no growth.
        /// </summary>
        public void PulseTurnRing(float seconds, bool calm)
        {
            if (seconds <= 0 || _phaseRt == null) return;
            if (DebugStage1Mutant == "sweepcalm") calm = false; // the mutant: Reduced motion still grows it
            if (_ripple == null)
            {
                _ripple = Ui.Placed("Ripple", _phaseRt, Vector2.zero, new Vector2(136, 136)).gameObject.AddComponent<RawImage>();
                _ripple.texture = BoardFx.Textures.Ring;
                _ripple.raycastTarget = false;
                _ripple.rectTransform.SetSiblingIndex(_phaseDisc.rectTransform.GetSiblingIndex() + 1);
                _ripple.gameObject.SetActive(false);
            }
            if (_headerPulse == null && _headerRt != null)
            {
                var rt = Ui.Stretched("Pulse", _headerRt, Vector2.zero, Vector2.one);
                rt.SetAsFirstSibling(); // behind the words and the menu button
                _headerPulse = Ui.Image(rt, Color.clear);
                _headerPulse.raycastTarget = false;
            }
            _pulseStart = Time.unscaledTime;
            _pulseLength = seconds;
            _pulseCalm = calm;
            ApplyRingPulse();
        }

        /// <summary>A pulse playing stops now (a jump, a new duel: BoardFx.Clear).</summary>
        internal void StopRingPulse()
        {
            if (_pulseStart < 0) return;
            _pulseStart = -1;
            ApplyRingPulse();
        }

        /// <summary>For checks: whether a pulse is playing, the ring's scale and the pulse's strength 0..1 now.</summary>
        public (bool on, float scale, float glow) DebugRingPulse => (_pulseOn, _phaseRt != null ? _phaseRt.localScale.x : 1, _pulseGlow);

        /// <summary>For checks: the ring's colour now and the rule's halo alpha, the ripple and the header's pulse (alpha, -1 when none).</summary>
        public (Color disc, Color halo, float ruleHalo, bool ripple, float header) DebugRingLook =>
            (_phaseDisc.color, _phaseHalo.color, _ruleHaloAlpha, _ripple != null && _ripple.gameObject.activeSelf, _headerPulse != null && _headerPulse.enabled ? _headerPulse.color.a : -1);

        private static float EaseOutCubicRing(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3);
        private static float EaseInOutSine(float t) => -(Mathf.Cos(Mathf.PI * Mathf.Clamp01(t)) - 1) / 2;

        /// <summary>
        /// The pulse as of now, drawn over the ring's colour rule (each frame, and after UpdatePhaseButton): strength g goes
        /// up in the first quarter and settles (motion on), or steps up and back (Reduced motion); g = 0 leaves the ring exactly
        /// as the rule left it.
        /// </summary>
        private void ApplyRingPulse()
        {
            if (_phaseRt == null || _phaseHalo == null) return;
            float now = Time.unscaledTime;
            bool on = _pulseStart >= 0 && now < _pulseStart + _pulseLength;
            if (!on) _pulseStart = -1;
            // No pulse this frame nor the last: the ring is as the rule left it (UpdatePhaseButton writes the halo), nothing to
            // write. The frame a pulse ends still runs below once, to put scale 1, the rule's halo and no ripple back.
            if (!on && !_pulseOn) return;
            float u = on ? Mathf.Clamp01((now - _pulseStart) / Mathf.Max(0.0001f, _pulseLength)) : 0, g = 0;
            if (on)
                g = _pulseCalm ? (u < 0.1f ? u / 0.1f : u < 0.7f ? 1 : (1 - u) / 0.3f)
                    : u < 0.25f ? EaseOutCubicRing(u / 0.25f) : 1 - EaseInOutSine((u - 0.25f) / 0.75f);
            g = Mathf.Clamp01(g);
            _pulseOn = on;
            _pulseGlow = g;
            bool grow = on && !_pulseCalm;
            _phaseRt.localScale = Vector3.one * (grow ? 1 + 0.08f * g : 1);
            _phaseHalo.rectTransform.sizeDelta = Vector2.one * 190 * (grow ? 1 + 0.15f * g : 1);
            var h = _phaseHalo.color;
            _phaseHalo.color = new Color(h.r, h.g, h.b, Mathf.Min(0.85f, _ruleHaloAlpha + 0.30f * g));
            if (_ripple != null)
            {
                if (_ripple.gameObject.activeSelf != on) _ripple.gameObject.SetActive(on);
                if (on)
                {
                    _ripple.rectTransform.sizeDelta = Vector2.one * 136 * (_pulseCalm ? 1 : 1 + 0.30f * EaseOutCubicRing(u));
                    _ripple.color = new Color(1, 1, 1, _pulseCalm ? 0.6f * g : 0.8f * Mathf.Pow(1 - u, 1.5f));
                }
            }
            if (_headerPulse != null)
            {
                var ring = _phaseDisc.color;
                // Only where the header line shows (the developer layout); the play layout's top bar never changes. The
                // mutant `playglow` pulses it there too.
                _headerPulse.enabled = on && (!_playLayout || DebugStage1Mutant == "playglow");
                _headerPulse.color = new Color(ring.r, ring.g, ring.b, 0.28f * g);
            }
            PulseHeaderPill(on ? g : 0, grow); // the turn header pill pulses with the ring (JAK-96)
        }
    }
}

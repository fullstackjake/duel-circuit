using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.Protocol;
using Ygo.Engine.Presentation;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Duel animation, played over the board after each redraw: cards fly between places, activated cards are
    /// spotlighted in the middle of the mat, summons burst, attackers lunge, and damage numbers pop.
    /// Everything scales with <see cref="Tempo"/> (tied to the speed control) and is skipped at 0.
    /// </summary>
    public sealed class BoardFx
    {
        /// <summary>The board's colours now (<see cref="BoardTheme"/>).</summary>
        private static BoardTheme B => BoardTheme.Current;

        private readonly BoardView _board;
        private readonly RectTransform _layer;
        private readonly RectTransform _cards;
        private readonly ICardDataProvider _data;
        private readonly List<Tween> _tweens = new List<Tween>();
        private float _busyUntil;

        /// <summary>1 = normal pace, 0.5 = twice as fast, 0 = no animation.</summary>
        public float Tempo { get; set; } = 1f;

        /// <summary>True while an animation the duel should wait for is still playing.</summary>
        public bool Busy => Time.unscaledTime < _busyUntil || HoldWhile?.Invoke() == true
            || (_striking && Time.unscaledTime < _strikeDueAt + 0.25f); // a strike whose impact frame hasn't run yet (Tick's order)

        /// <summary>Holds the duel as an animation does while it says so (a press held on a card: BoardView).</summary>
        public Func<bool>? HoldWhile { get; set; }

        /// <summary>Raised when an effect starts ("spotlight", "summon", "damage"...), for automated screenshots.</summary>
        public event Action<string>? Started;

        // ---- JAK-98's hit effects: the timeline's public face (docs/dev/HIT-EFFECTS-SPEC-2026-12-25.md, part A) ----------

        /// <summary>An attack has struck and waits for its damage step (DuelController steps at once while true).</summary>
        public bool StrikePending => _strikePending;
        /// <summary>Every Damage at contact (sound hook).</summary>
        public event Action<HitMoment>? HitLanded;
        /// <summary>The lethal Damage at contact, with its times (sound hook).</summary>
        public event Action<FinalBlowPlan>? FinalBlowPlanned;
        /// <summary>The lethal batch's hold has ended (sound hook: the win or lose ending).</summary>
        public event Action<int>? FinalBlowHoldEnded;
        /// <summary>Unscaled time the latest final blow's hold ends; -1 none since the last Clear or new duel.</summary>
        public float FinalBlowHoldEndsAt { get; private set; } = -1;

        // Checks (the HE rows read these)
        public IReadOnlyList<(float at, float seconds, int amount)> DebugHitStops => _hitStops;
        public IReadOnlyList<(float at, float alpha, string what)> DebugFlashLog => _flashLog;
        public IReadOnlyList<(float at, float strength, float seconds)> DebugShakeLog => _shakeLog;
        /// <summary>For checks (HE-7, HE-12): true while a final blow's band runs its time (H x s from its start; it is drawn
        /// only to 0.6 of it, FINISHED from there).</summary>
        public bool DebugFinalBannerUp
        {
            get
            {
                _bannerStrips.RemoveAll(rt => rt == null);
                return _bannerStrips.Count > 0;
            }
        }

        /// <summary>
        /// For checks (JAK-192): the FINAL BLOW banner as drawn now, on screen: <c>drawn</c> is everything it draws (its bar, and
        /// its words' glyphs as its mask clips them; unclipped when nothing masks them), <c>words</c> the words' glyphs before the
        /// clip (they slide under Bold and Gentle, stand still under Reduced motion). Both empty when no banner is up.
        /// </summary>
        public (Rect drawn, Rect words) DebugFinalBanner()
        {
            _bannerStrips.RemoveAll(rt => rt == null);
            Rect drawn = default, words = default;
            static Rect Union(Rect a, Rect b) => a.width <= 0 && a.height <= 0 ? b
                : Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
            foreach (var band in _bannerStrips)
            {
                if (!band.gameObject.activeInHierarchy) continue;
                var box = BoardView.ScreenRect(band);
                // What shows: the bar once it has faded in (it is the band's own graphic), the words while not see-through.
                // One threshold for the whole band: its bar is 0.9 of the words' alpha, so on a fade's edge the words alone could
                // count and move the box (HE-9a's one-frame "move"). The band counts while its bar is seen; its words with it.
                if (band.GetComponent<Image>() is not Image bar || bar.color.a <= 0.01f) continue;
                drawn = Union(drawn, box);
                var mask = band.GetComponent<RectMask2D>();
                foreach (var t in band.GetComponentsInChildren<Text>())
                {
                    if (t.color.a <= 0.01f || t.cachedTextGenerator.verts.Count == 0) continue; // (not drawn yet: no glyphs to measure)
                    var g = BoardView.GlyphRect(t);
                    words = Union(words, g);
                    if (mask != null && mask.enabled)
                    {
                        if (!g.Overlaps(box)) continue;
                        g = Rect.MinMaxRect(Mathf.Max(g.xMin, box.xMin), Mathf.Max(g.yMin, box.yMin), Mathf.Min(g.xMax, box.xMax), Mathf.Min(g.yMax, box.yMax));
                    }
                    drawn = Union(drawn, g);
                }
            }
            return (drawn, words);
        }

        /// <summary>For checks: the FINAL BLOW banner's parts now (each band's box, mask, and its texts' glyphs), for a row's notes.</summary>
        public string DebugFinalBannerParts()
        {
            _bannerStrips.RemoveAll(rt => rt == null);
            static string F(Rect r) => $"({r.xMin:0},{r.yMin:0})-({r.xMax:0},{r.yMax:0})";
            return string.Join(" | ", _bannerStrips.Select(b => $"{b.name} {F(BoardView.ScreenRect(b))} mask {(b.GetComponent<RectMask2D>() is RectMask2D m ? (m.enabled ? "on" : "off") : "none")} drawn {F(DebugFinalBanner().drawn)} texts "
                + string.Join(" ", b.GetComponentsInChildren<Text>().Select(t => $"{t.name}:{F(BoardView.GlyphRect(t))}"))));
        }
        public (float windUpEnd, float impact) DebugLastStrike { get; private set; }
        public RectTransform? DebugStrikeAttacker => _strike != null && _strike.Posed && _strike.View != null ? _strike.View : null;
        private readonly List<(float, float, int)> _hitStops = new List<(float, float, int)>();
        private readonly List<(float, float, string)> _flashLog = new List<(float, float, string)>();
        private readonly List<(float, float, float)> _shakeLog = new List<(float, float, float)>();
        private readonly List<RectTransform> _bannerStrips = new List<RectTransform>();

        private static void Keep<T>(List<T> log, T entry)
        {
            log.Add(entry);
            if (log.Count > 64) log.RemoveAt(0);
        }

        /// <summary>A hook raised for the sound stage: a throwing listener can't stop the board's tweens. `henohooks`: never.</summary>
        private static void Raise<T>(Action<T>? hook, T arg)
        {
            if (hook == null || BoardView.DebugStage1Mutant == "henohooks") return;
            try { hook(arg); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>The strike that has reached its target: kept from impact until its attacker is home (3.2).</summary>
        private sealed class Strike
        {
            public int Controller, Sequence;
            public Vector2 Start, Target;
            public float Tilt, ImpactAt;
            public Quaternion BaseRotation;
            public RectTransform? View;
            public bool Posed, Impacted;
            /// <summary>Its Damage is in the same batch as its attack (Play): the contact, not the next batch, returns it.</summary>
            public bool DamageInBatch;
            public float ContactAt = -1, StopLength;
        }

        private Strike? _strike;
        private bool _strikePending, _strikeAwaitsDamage, _striking;
        private float _strikeDueAt;
        /// <summary>The strike Attack just scheduled (Play reads it), and the one the next Damage of this batch belongs to.</summary>
        private Strike? _scheduledStrike, _batchStrike;
        /// <summary>The last strike to land with no damage yet, and the strike the next batch's first Damage belongs to (flash identity).</summary>
        private object? _impactToken, _damageToken;

        public BoardFx(BoardView board, RectTransform layer, RectTransform cards, ICardDataProvider data)
        {
            _board = board;
            _layer = layer;
            _cards = cards;
            _data = data;
        }

        private sealed class Tween
        {
            public float Start, Duration;
            public Action<float> Step = _ => { };
            public Action? Done;
            public bool Begun;
            /// <summary>Held by a hit-stop until this unscaled time (JAK-98 3.1): not stepped before it.</summary>
            public float FrozenUntil = float.NegativeInfinity;
            /// <summary>Not held by a hit-stop: the strike still on its way to impact.</summary>
            public bool NoFreeze;
        }

        /// <summary>
        /// The hit-stop (JAK-98 3.1): every tween that started before <paramref name="contactAt"/> holds where it is for
        /// <paramref name="seconds"/> from <paramref name="now"/> (its start moves later; a second stop over a first adds only
        /// what goes past it). Tweens due at contact or later are not moved: the batch's timeline already counts the stop.
        /// </summary>
        private void Freeze(float contactAt, float now, float seconds)
        {
            if (seconds <= 0) return;
            float until = now + seconds;
            foreach (var tween in _tweens)
            {
                if (tween.NoFreeze || tween.Start >= contactAt - 0.001f) continue;
                float shift = Mathf.Max(until, tween.FrozenUntil) - Mathf.Max(now, tween.FrozenUntil);
                if (shift <= 0) continue;
                tween.Start += shift;
                tween.FrozenUntil = Mathf.Max(tween.FrozenUntil, until);
            }
        }

        /// <summary>Runs <paramref name="step"/> with 0..1 over <paramref name="duration"/> seconds, after <paramref name="delay"/>.</summary>
        private Tween Animate(float delay, float duration, Action<float> step, Action? done = null)
        {
            var tween = new Tween { Start = Time.unscaledTime + delay, Duration = Mathf.Max(0.01f, duration), Step = step, Done = done };
            _tweens.Add(tween);
            if (delay <= 0) Run(tween, Time.unscaledTime);
            return tween;
        }

        /// <summary>Plays a sound effect <paramref name="delay"/> seconds from now, in step with the animation.</summary>
        private void Sound(float delay, string name, float volume = 1f, float pitch = 1f)
        {
            if (delay <= 0) { Sounds.Play(name, volume, pitch); return; }
            Animate(delay, 0.001f, _ => { }, () => Sounds.Play(name, volume, pitch));
        }

        /// <summary>Does something <paramref name="delay"/> seconds from now, in step with the animations.</summary>
        private void AtTime(float delay, Action act)
        {
            if (delay <= 0) { act(); return; }
            Animate(delay, 0.001f, _ => { }, act);
        }

        /// <summary>Does something <paramref name="delay"/> s from now, in step with the batch (BoardView.Tray).</summary>
        internal void Schedule(float delay, Action act) => AtTime(delay, act);

        /// <summary>Raises <see cref="Started"/> (BoardView.Tray: "reveal").</summary>
        internal void Announce(string what) => Started?.Invoke(what);

        /// <summary>The duel waits until this many seconds from now.</summary>
        private void Hold(float seconds) => _busyUntil = Mathf.Max(_busyUntil, Time.unscaledTime + seconds);

        public void Tick()
        {
            var now = Time.unscaledTime;
            for (int i = _tweens.Count - 1; i >= 0; i--)
                if (i < _tweens.Count && Run(_tweens[i], now)) _tweens.Remove(_tweens[i]);
            _board.TickTrays(); // the reveal trays' fan, read time, traces and fade (BoardView.Tray)
            // A strike no batch took within 0.30 x T of impact (a prompt, a pause): its attacker returns on its own (3.2).
            if (_strikePending && _strike != null && now >= _strike.ImpactAt + HitTiming.StrikeWait * Tempo)
            {
                _strikePending = false;
                var own = _strike.View;
                if (own != null && own == _board.ViewAt(_strike.Controller, Location.MZone, _strike.Sequence)) StrikeReturn(_strike, 0);
                else _strike = null; // redrawn underneath it: the new view is home already
            }
            // No chain going, the board not busy, and a chain-link number up for longer than a chain's end takes: its
            // chain's end missed it (skipped at 60/s, or its clean-up cut short), so it goes now.
            if (_board.ChainLinksShown > 0) _noChainSince = now;
            if (now - _noChainSince > 0.5f && now >= _busyUntil && _badgeBorn.Count > 0 && OldestBadgeAge > 3f)
            {
                foreach (var (badge, born) in _badgeBorn.ToList())
                    if (badge != null && now - born > 3f && !_clearing.Contains(badge))
                    {
                        Debug.Log("Cleared a chain-link badge left after its chain");
                        UnityEngine.Object.Destroy(badge.gameObject);
                        _badgeBorn.Remove(badge);
                        _chainBadges.Remove(badge);
                    }
            }
        }

        private float _noChainSince;

        /// <summary>For checks: why a left-over badge is (or isn't) being cleared.</summary>
        public string BadgeDebug => $"chain shown {_board.ChainLinksShown}, no chain for {Time.unscaledTime - _noChainSince:0.0}s, busy {Busy}, tweens {_tweens.Count} [{string.Join(", ", _tweens.Select(t => $"{t.Start - Time.unscaledTime:0.0}s/{t.Duration:0.0}"))}], layer {_layer.gameObject.activeInHierarchy}";

        /// <returns>true when finished.</returns>
        private static bool Run(Tween tween, float now)
        {
            if (now < tween.Start || now < tween.FrozenUntil) return false;
            var t = Mathf.Clamp01((now - tween.Start) / tween.Duration);
            try
            {
                tween.Step(t);
                if (t >= 1) tween.Done?.Invoke();
            }
            catch (Exception ex) when (ex is MissingReferenceException || ex is NullReferenceException)
            {
                if (DebugBadges) Debug.Log($"tween dropped: {ex.GetType().Name}: {ex.Message.Split('\n')[0]}\n{ex.StackTrace?.Split('\n').FirstOrDefault()}");
                return true; // the board was redrawn underneath it
            }
            return t >= 1;
        }

        // Big moments already shown this duel (shorter or skipped when repeated; see FxSettings.ShorterRepeats).
        private readonly HashSet<string> _seen = new HashSet<string>();

        /// <summary>True the first time a moment happens in this duel (or always, when repeats play in full).</summary>
        private bool First(string key, bool count = true)
        {
            bool first = _seen.Add(key) || !FxSettings.ShorterRepeats;
            if (count) { if (first) FullMoments++; else ShortMoments++; }
            return first;
        }

        /// <summary>For checks: big moments played in full and shortened (this run).</summary>
        public int FullMoments { get; private set; }
        public int ShortMoments { get; private set; }

        public void Clear()
        {
            EndStrike(); // no strike waits across a jump: its attacker home on this frame (3.2)
            FinalBlowHoldEndsAt = -1;
            _bannerStrips.Clear();
            _seen.Clear();
            _openingDue = false;
            _tweens.Clear();
            _busyUntil = 0;
            _board.DropHitsInFlight(); // a jump (replay skip, a skip's end, a new duel): no old number lands on the new board
            _badgePlace.Clear();
            _board.ClearTrays(); // a jump or a new duel: no tray stays (the caller redraws them from the tracker)
            bool ffMutant = BoardView.DebugStage1Mutant == "ffbanner"; // the mutant: banners and the armed pulse outlive a jump
            if (BoardView.DebugStage1Mutant != "oldbanner" && !ffMutant) DropBanners(all: true); // gone this frame, not at the frame's end
            if (!ffMutant)
            {
                _armed = 0; // no pulse waits across a jump (JAK-95)
                _board.StopRingPulse();
            }
            BannerHeld = 0;
            _turnBanners = _battleBanners = _pulses = 0;
            _labels = null; // (destroyed with the rest below)
            _directWords.Clear();
            for (int i = _layer.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_layer.GetChild(i).gameObject);
            _cards.anchoredPosition = Vector2.zero;
        }

        // The turn shown moves only forward through a batch's turn and phase actions, whatever order the tweens due on one
        // frame run in (Tick walks them backwards): an action scheduled before the last one applied is dropped.
        private int _turnSeq, _turnApplied;

        private Action TurnStep(Action act)
        {
            int seq = ++_turnSeq;
            return () =>
            {
                if (seq < _turnApplied) return;
                _turnApplied = seq;
                act();
            };
        }

        private static bool LastTurnEventIsNewTurn(IReadOnlyList<DuelEvent> events)
        {
            for (int i = events.Count - 1; i >= 0; i--)
                if (events[i].Kind is DuelEventKind.NewTurn or DuelEventKind.Phase) return events[i].Kind == DuelEventKind.NewTurn;
            return false;
        }

        /// <summary>Animates what just happened (the events since the last redraw), in order.</summary>
        public void Play(IReadOnlyList<DuelEvent> events)
        {
            // A batch whose last turn message is a phase: the board's phase is the turn's own now (BoardView.PhaseMoved).
            for (int i = events.Count - 1; i >= 0; i--)
                if (events[i].Kind is DuelEventKind.NewTurn or DuelEventKind.Phase)
                {
                    if (events[i].Kind == DuelEventKind.Phase) _board.PhaseMoved();
                    break;
                }
            if (Tempo <= 0)
            {
                _armed = 0; // no banner, no pulse, nothing armed (JAK-95)
                if (BoardView.DebugStage1Mutant != "ffbanner") _board.StopRingPulse(); // nor one already on screen
                // Fast forward: finish anything in flight so cards end up in place.
                // Callbacks run here can start new tweens (a contact's flash, an impact's glow): those finish too, pass by
                // pass, so nothing they drew is left on screen (JAK-98).
                // `hezerotempo`: a check's mutant runs one pass, as before.
                for (int pass = 0, passes = BoardView.DebugStage1Mutant == "hezerotempo" ? 1 : 8; pass < passes && _tweens.Count > 0; pass++)
                {
                    var due = _tweens.ToArray();
                    _tweens.Clear();
                    foreach (var tween in due) { tween.Start = -100; tween.FrozenUntil = float.NegativeInfinity; Run(tween, Time.unscaledTime); }
                }
                if (_tweens.Count > 0) Debug.Log($"fast-forward: {_tweens.Count} tweens still starting tweens after 8 passes, dropped");
                _tweens.Clear();
                EndStrike(); // nothing pending, nothing posed (3.7)
                _cards.anchoredPosition = Vector2.zero;
                _board.HideAttackArrow();
                // A chain that ends while fast-forwarding still takes its link numbers with it (no fade).
                if (events.Any(e => e.Kind == DuelEventKind.ChainEnd)) RemoveChainMarks();
                // Nothing animates, so nothing waits: the LP chips, the turn shown and old callouts all catch up now (JAK-94).
                _board.FlushChips(null);
                _board.LandHitsNow(events); // the chip says the damage dealt, as at normal speed (not the LP change)
                if (BoardView.DebugStage1Mutant != "nosync")
                {
                    _turnApplied = ++_turnSeq; // nothing scheduled before this may move the turn shown back
                    _board.SyncTurnState(newTurn: LastTurnEventIsNewTurn(events));
                }
                if (BoardView.DebugStage1Mutant != "stalecallout" && events.Any(e => e.Kind is DuelEventKind.ChainEnd or DuelEventKind.NewTurn))
                    _board.ClearCallouts();
                // No moments while fast-forwarding (the cards still count as seen face-up).
                _openingDue = false; // a duel fast-forwarded from its start has no opening riffle to catch up on
                if (_board.Arrivals.Count > 0) PrizesFastForwarded++;
                _board.Arrivals.Clear();
                CardFoil.Prizes.Clear();
                _board.SyncTraysNow(); // the trays as the duel stands: appear and go at once (JAK-119)
                if (BoardView.DebugStage1Mutant == "ffbanner") FastForwardMutant(events); // the mutant draws and arms them anyway
                return;
            }
            _landed.Clear();
            _shuffledThisBatch.Clear();
            DebugBatchStarts.Clear();
            // A hit's chip waits for its number (LifePoints); any other LP change shows its chip now (JAK-94 A5).
            _board.FlushChips(events);
            // The turn shown (ring, header, lit plate) moves on as each turn and phase begins in the batch; the last of them
            // ends it on the board's turn (at once when the batch has none). JAK-94 item 4.
            int lastTurnEvent = -1;
            for (int i = 0; i < events.Count; i++)
                if (events[i].Kind is DuelEventKind.NewTurn or DuelEventKind.Phase) lastTurnEvent = i;
            bool sync = BoardView.DebugStage1Mutant != "nosync", freshNews = BoardView.DebugStage1Mutant != "stalecallout";
            if (lastTurnEvent < 0 && sync) { _turnApplied = ++_turnSeq; _board.SyncTurnState(); }
            bool inBattle = false; // between an attack and its end: damage now is battle damage (the chip's sword)
            // The final blow (JAK-23): each seat's last LP event of the batch, when it is a Damage (and the board ends at 0 LP).
            _lethal[0] = LethalIndex(events, 0);
            _lethal[1] = LethalIndex(events, 1);
            // `fbfirstseat`: a check's mutant handles only the first seat with a lethal hit in the batch.
            if (BoardView.DebugStage1Mutant == "fbfirstseat" && _lethal[0] >= 0 && _lethal[1] >= 0 && _board.LifePoints(0) <= 0 && _board.LifePoints(1) <= 0)
                _lethal[_lethal[0] < _lethal[1] ? 1 : 0] = -1;
            float at = TakeStrike(events);
            Strike? batchStrike = null;
            _batchStrike = null;
            for (int index = 0; index < events.Count; index++)
            {
                var e = events[index];
                // The opening hands: both Decks are riffled together first (the core shuffles them without a message).
                // Only the hands dealt before turn 1: a duel with no opening hand (a lesson, a check setup) has none.
                if (e.Kind == DuelEventKind.NewTurn) _openingDue = false;
                // A phase armed for its pulse (Standby, Main Phase 2, End): the next turn or phase message drops it (nothing
                // happened in it); something happening plays it first, and the batch waits for it (JAK-95 item 3).
                if (_armed != 0)
                {
                    if (e.Kind is DuelEventKind.Phase or DuelEventKind.NewTurn) _armed = 0;
                    else if (IsActivity(e.Kind)) at += Pulse(at, hold: true);
                }
                DebugBatchStarts.Add((e.Kind, at));
                if (e.Kind == DuelEventKind.Draw && _openingDue) { _openingDue = false; at += OpeningShuffle(at); }
                switch (e.Kind)
                {
                    case DuelEventKind.Move:
                    {
                        at += _board.TrayWait(e, at, Tempo); // a revealed card is read for a moment before it leaves its tray
                        var left = e.From;
                        AtTime(at, () => { _board.MonsterLeft(left); DropBadgesAt(left); });
                        at += MoveCard(e, at, MaterialTarget(events, index));
                        break;
                    }
                    case DuelEventKind.Draw: at += Draw(e, at); break;
                    case DuelEventKind.NormalSummon:
                    case DuelEventKind.SpecialSummon:
                    case DuelEventKind.FlipSummon: at += Summon(e, at); break;
                    case DuelEventKind.Activate:
                        if (e.ChainLink <= 1) _board.TraysChainStarts(at); // a new chain: last chain's closed trays go
                        at += Spotlight(e, at);
                        break;
                    case DuelEventKind.Reveal: at += _board.TrayOpen(e, at, Tempo); break;
                    case DuelEventKind.ShuffleSet: at += Riffle(e, at); break;
                    case DuelEventKind.Attack:
                        inBattle = true;
                        _scheduledStrike = null;
                        at += Attack(e, at);
                        batchStrike = _scheduledStrike;
                        break;
                    case DuelEventKind.Damage when e.Amount > 0 && batchStrike != null && BoardView.DebugStage1Mutant != "heonebatch": // (the mutant: as before)
                        // An attack and its damage in one batch: the damage is that strike's, contact at its impact (3.2).
                        batchStrike.DamageInBatch = true;
                        _batchStrike = batchStrike;
                        batchStrike = null;
                        at += LifePoints(e, at, inBattle, Lethal(e, index));
                        break;
                    case DuelEventKind.Damage:
                    case DuelEventKind.Cost:
                    case DuelEventKind.Recover: at += LifePoints(e, at, inBattle, Lethal(e, index)); break;
                    case DuelEventKind.Negate: at += Negated(at, effectOnly: e.Reason == 1); break;
                    case DuelEventKind.Phase:
                    {
                        inBattle = false;
                        AtTime(at, _board.HideAttackArrow);
                        var phase = (ushort)e.Amount;
                        bool last = index == lastTurnEvent && sync;
                        at += PhaseBanner(e, at, TurnStep(() => { if (last) _board.SyncTurnState(); else _board.ShowPhase(phase); }));
                        if (IsArmable(phase))
                        {
                            if (BoardView.DebugStage1Mutant == "alwayspulse") at += Pulse(at, hold: true); // the mutant: as the phase begins
                            else _armed = phase;
                        }
                        break;
                    }
                    case DuelEventKind.NewTurn:
                    {
                        inBattle = false;
                        AtTime(at, _board.HideAttackArrow);
                        int player = e.Player;
                        _board.TraysNewTurn(at);
                        bool last = index == lastTurnEvent && sync;
                        var show = TurnStep(() => { if (last) _board.SyncTurnState(newTurn: true); else _board.ShowNextTurn(player); });
                        at += TurnBanner(e, at, () =>
                        {
                            show();
                            if (freshNews) _board.CalloutsNewTurn(); // last turn's callouts start fading as the new turn shows
                        });
                        break;
                    }
                    case DuelEventKind.AttackOver: inBattle = false; batchStrike = null; AtTime(at, _board.HideAttackArrow); break;
                    case DuelEventKind.ChainEnd:
                        _board.TrayCloseCheck(at, Tempo); // a tray whose effect finished starts its linger as the chain ends
                        ClearChain(at);
                        if (freshNews) AtTime(at, _board.CalloutsChainEnded); // the chain's callouts fade 0.5 s after it ends
                        break;
                    case DuelEventKind.ShuffleDeck:
                        // Repeats in one batch (a search, then another) riffle once.
                        if (_shuffledThisBatch.Add(e.Player)) at += Shuffle(e.Player, at, full: First("shuffle", count: false));
                        break;
                }
            }
            if (_strikeAwaitsDamage && _strike != null) { _strikeAwaitsDamage = false; StrikeReturn(_strike, 0); } // (no Damage came after all)
            _board.TrayCloseCheck(at, Tempo); // a tray whose effect finished starts its linger where the batch ends
            Prize(at);
            Hold(at);
            if (at <= 0) return;
            Batches++;
            if (at > LongestBatch) LongestBatch = at;
            // A batch this long holds the duel a while: say what was in it, to find out why.
            if (at > LongBatch)
                Debug.Log($"Long animation: {at:0.0}s for {events.Count} events ({string.Join(", ", events.GroupBy(e => e.Kind).Select(g => $"{g.Count()} {g.Key}"))}), tempo {Tempo:0.00}");
        }

        /// <summary>The `ffbanner` mutant: a fast-forwarded batch still draws its banners (at Tempo 1) and arms its phases.</summary>
        private void FastForwardMutant(IReadOnlyList<DuelEvent> events)
        {
            float tempo = Tempo;
            Tempo = 1;
            foreach (var e in events)
            {
                if (e.Kind == DuelEventKind.NewTurn) TurnBanner(e, 0);
                else if (e.Kind == DuelEventKind.Phase)
                {
                    PhaseBanner(e, 0);
                    if (IsArmable((ushort)e.Amount)) _armed = (ushort)e.Amount;
                }
            }
            Tempo = tempo;
        }

        /// <summary>For checks: how many animated batches have played, and the longest one's length (seconds).</summary>
        public int Batches { get; private set; }
        public float LongestBatch { get; private set; }

        /// <summary>A batch longer than this is logged with what was in it.</summary>
        public const float LongBatch = 8f;

        // ---- Cards moving ----------------------------------------------------------------------------

        private static bool IsPile(uint location) => (location & (Location.Deck | Location.Extra | Location.Grave | Location.Removed)) != 0;

        // The core's reasons for a move (REASON_ in ygopro-core).
        private const uint ReasonDestroy = 0x1, ReasonMaterial = 0x8, ReasonFusion = 0x40000, ReasonSynchro = 0x80000,
            ReasonRitual = 0x100000, ReasonXyz = 0x200000, ReasonLink = 0x10000000;

        /// <summary>
        /// For a Fusion, Synchro, Xyz, Link or Ritual material: the point the materials gather at, in the middle of the
        /// field on their owner's side (the summon itself comes as a later event).
        /// </summary>
        private Vector2? MaterialTarget(IReadOnlyList<DuelEvent> events, int index)
        {
            var e = events[index];
            if ((e.Reason & ReasonMaterial) == 0 || (e.Reason & (ReasonFusion | ReasonSynchro | ReasonXyz | ReasonLink | ReasonRitual)) == 0) return null;
            return BoardView.PlayerSide(e.From.Controller) * 0.35f;
        }

        private static Color MaterialColor(uint reason) =>
            (reason & ReasonFusion) != 0 ? Ui.Hex("#C58CFF") : (reason & ReasonSynchro) != 0 ? Color.white : (reason & ReasonXyz) != 0 ? Ui.Hex("#FFE27A")
            : (reason & ReasonLink) != 0 ? Ui.Hex("#5AB4FF") : (reason & ReasonRitual) != 0 ? Ui.Hex("#8FE3FF") : Ui.Hex("#FFC94A");

        /// <summary>A point along a curved path: straight from a to b, bowed sideways by <paramref name="bow"/>.</summary>
        private static Vector2 Arc(Vector2 a, Vector2 b, float k, float bow)
        {
            var d = b - a;
            var side = new Vector2(-d.y, d.x).normalized;
            return Vector2.LerpUnclamped(a, b, k) + side * bow * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI);
        }

        /// <summary>
        /// A move's sound (docs/dev/AUDIO-PASS-1-SPEC-2026-11-20.md, section E): destroyed on the field, the shatter's; Set from
        /// the hand or Deck face-down, a tap; banished, an airy sweep; sent from the field to the GY, a lighter crash; onto the
        /// field, a place; anything else, a move.
        /// </summary>
        internal static (string name, float volume) MoveSoundFor(CardRef from, CardRef to, uint reason)
        {
            bool leavesField = (from.Location & (Location.MZone | Location.SZone)) != 0;
            bool toPile = (to.Location & (Location.Grave | Location.Removed)) != 0;
            if (leavesField && (reason & ReasonDestroy) != 0 && toPile) return ("destroy", 0.9f);
            if ((to.Location & (Location.MZone | Location.SZone)) != 0 && (to.Position & 0xA) != 0 && (from.Location & (Location.Hand | Location.Deck)) != 0)
                return ("set", 0.8f);
            if ((to.Location & Location.Removed) != 0) return ("banish", 0.8f);
            if (leavesField && (to.Location & Location.Grave) != 0) return ("destroy", 0.6f);
            return ((to.Location & (Location.MZone | Location.SZone)) != 0 ? "place" : "move", 0.8f);
        }

        private float MoveCard(DuelEvent e, float delay, Vector2? converge)
        {
            var from = e.From;
            var to = e.To;
            if (from.Location == 0 || to.Location == 0) return 0;
            bool xyzMaterial = (to.Location & Location.Overlay) != 0 && converge != null;
            if (((from.Location | to.Location) & Location.Overlay) != 0 && !xyzMaterial) return 0;
            if (from.Location == to.Location && from.Controller == to.Controller && from.Sequence == to.Sequence) return 0;
            var traySlot = _board.TraySource(e); // a revealed card leaves from its place in the tray (JAK-119)
            var src = traySlot ?? _board.PreviousPosition(from.Controller, from.Location, (int)from.Sequence);
            bool leavesField = (from.Location & (Location.MZone | Location.SZone)) != 0;
            bool faceUp = (to.Position & 0xA) == 0 && !(_board.IsHidden(to.Controller) && (to.Location & (Location.Deck | Location.Hand)) != 0);

            // Summoning materials: they fly together into the monster they make, glowing in its summon's color.
            if (converge is Vector2 meet)
            {
                Started?.Invoke("material");
                var color = MaterialColor(e.Reason);
                var flight = 0.5f * Tempo;
                var ghost = Ghost(e.Code, from.Controller, src, faceUp: true);
                var aura = Sprite("Aura", Textures.Glow, src, new Vector2(170, 170), color);
                Sound(delay, "move", 0.7f);
                Animate(delay, flight, t =>
                {
                    var k = EaseInCubic(t);
                    var p = Arc(src, meet, k, 90);
                    ghost.anchoredPosition = p;
                    ghost.localRotation = Quaternion.Euler(0, 0, 360 * k);
                    ghost.localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, k);
                    aura.rectTransform.anchoredPosition = p;
                    aura.color = WithAlpha(color, 0.9f * Mathf.Sin(t * Mathf.PI));
                }, () => { UnityEngine.Object.Destroy(ghost.gameObject); UnityEngine.Object.Destroy(aura.gameObject); });
                return flight * 0.45f;
            }

            var dest = _board.ViewAt(to.Controller, to.Location, (int)to.Sequence);
            if (dest == null) return 0;
            var duration = 0.36f * Tempo;
            Started?.Invoke("move");

            var (sound, loudness) = MoveSoundFor(from, to, e.Reason);
            // Destroyed on the field: the card shatters, then lands in its pile.
            if (leavesField && (e.Reason & ReasonDestroy) != 0 && (to.Location & (Location.Grave | Location.Removed)) != 0)
            {
                Sound(delay, sound, loudness);
                Shatter(e.Code, from.Controller, src, delay);
                PilePulse(dest.anchoredPosition, delay + 0.35f * Tempo, Ui.Hex("#B8C0D0"));
                return 0.4f * Tempo;
            }

            Sound(delay, sound, loudness);

            if (!IsPile(to.Location))
            {
                // The card is already drawn at its new place: it travels there from where it was, on a slight curve.
                var end = dest.anchoredPosition;
                dest.anchoredPosition = src;
                dest.SetAsLastSibling();
                if (traySlot != null && delay > 0) dest.localScale = Vector3.zero; // not over its tray slot before its flight
                Animate(delay, duration, t =>
                {
                    var k = EaseOutCubic(t);
                    dest.anchoredPosition = Arc(src, end, k, 40);
                    dest.localScale = Vector3.one * (1 + 0.14f * Mathf.Sin(k * Mathf.PI));
                });
                return duration * 0.85f;
            }

            var target = dest.anchoredPosition;
            // Banished: the card dissolves in pale light where it was, and the banished pile glows.
            if ((to.Location & Location.Removed) != 0)
            {
                Started?.Invoke("banish");
                var ghost = Ghost(e.Code, from.Controller, src, faceUp, cover: _board.PreviousCover(from));
                var group = ghost.gameObject.AddComponent<CanvasGroup>();
                var light = Sprite("Banish", Textures.Glow, src, new Vector2(220, 260), Ui.Hex("#BFE4FF"));
                var fade = 0.55f * Tempo;
                Animate(delay, fade, t =>
                {
                    ghost.localScale = new Vector3(Mathf.Lerp(1f, 0.2f, EaseInCubic(t)), Mathf.Lerp(1f, 1.4f, t), 1);
                    ghost.localRotation = Quaternion.Euler(0, 0, 25 * t);
                    group.alpha = 1 - EaseInCubic(t);
                    light.color = WithAlpha(Ui.Hex("#BFE4FF"), Mathf.Sin(t * Mathf.PI));
                    light.rectTransform.localScale = Vector3.one * (0.8f + 0.6f * t);
                }, () => { UnityEngine.Object.Destroy(ghost.gameObject); UnityEngine.Object.Destroy(light.gameObject); });
                PilePulse(target, delay + fade * 0.7f, Ui.Hex("#BFE4FF"));
                return fade * 0.8f;
            }

            // Into the GY, the Deck or the Extra Deck: a copy of the card arcs onto the pile, turning as it goes.
            var flier = Ghost(e.Code, to.Controller, src, faceUp, cover: _board.PreviousCover(from));
            float spin = (to.Location & Location.Deck) != 0 ? 0 : 180;
            Animate(delay, duration, t =>
            {
                var k = EaseOutCubic(t);
                flier.anchoredPosition = Arc(src, target, k, 70);
                flier.localRotation = Quaternion.Euler(0, 0, spin * k);
                flier.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.9f, k) * (1 + 0.15f * Mathf.Sin(k * Mathf.PI));
            }, () => UnityEngine.Object.Destroy(flier.gameObject));
            PilePulse(target, delay + duration * 0.8f, (to.Location & Location.Grave) != 0 ? Ui.Hex("#B8C0D0") : Ui.Hex("#FFC94A"));
            return duration * 0.85f;
        }

        /// <summary>A soft glow on a pile as a card lands on it.</summary>
        private void PilePulse(Vector2 at, float delay, Color color)
        {
            var glow = Sprite("PilePulse", Textures.Glow, at, new Vector2(150, 190), color);
            Animate(delay, 0.35f * Tempo, t =>
            {
                glow.color = WithAlpha(color, 0.7f * (1 - t));
                glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.3f, t);
            }, () => UnityEngine.Object.Destroy(glow.gameObject));
        }

        /// <summary>A destroyed card breaks into pieces that fly apart, spin, fall and fade.</summary>
        private void Shatter(uint code, int owner, Vector2 at, float delay)
        {
            Started?.Invoke("shatter");
            var info = _data.Get(code);
            var size = CardView.FieldSize;
            // The shards are cut from the card's face: its picture, else its plain card (the one the board showed).
            var art = info != null ? CardFace.Picture(code, info, size) : null;
            if (art != null) CardFace.Hold(art, delay + 0.7f * Tempo + 0.5f); // the shards show it after the card is gone
            var color = CardView.BackFill; // an unknown card breaks as its back
            const int cols = 3, rows = 4;
            var rng = new System.Random((int)code + (int)(at.x * 7));
            var flash = Sprite("ShatterFlash", Textures.Glow, at, new Vector2(200, 240), Color.white);
            Animate(delay, 0.25f * Tempo, t => flash.color = WithAlpha(Color.white, 0.9f * (1 - t)), () => UnityEngine.Object.Destroy(flash.gameObject));
            for (int cx = 0; cx < cols; cx++)
                for (int cy = 0; cy < rows; cy++)
                {
                    var piece = new Vector2(size.x / cols, size.y / rows);
                    var offset = new Vector2((cx + 0.5f) * piece.x - size.x / 2, (cy + 0.5f) * piece.y - size.y / 2);
                    var rt = Ui.Placed("Shard", _layer, at + offset, piece * 0.96f);
                    var image = rt.gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    if (art != null) { image.texture = art; image.uvRect = new Rect((float)cx / cols, (float)cy / rows, 1f / cols, 1f / rows); }
                    else image.color = color;
                    var velocity = (offset.normalized + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() * 0.6f)) * (220 + 160 * (float)rng.NextDouble());
                    float turn = ((float)rng.NextDouble() - 0.5f) * 720;
                    var startColor = image.color;
                    Animate(delay, 0.7f * Tempo, t =>
                    {
                        rt.anchoredPosition = at + offset + velocity * t + new Vector2(0, -420 * t * t);
                        rt.localRotation = Quaternion.Euler(0, 0, turn * t);
                        rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, t);
                        image.color = WithAlpha(startColor, 1 - EaseInCubic(t));
                    }, () => UnityEngine.Object.Destroy(rt.gameObject));
                }
        }

        private float Draw(DuelEvent e, float delay)
        {
            int hand = _board.HandCount(e.Player);
            var deck = _board.PreviousPosition(e.Player, Location.Deck, -1);
            var stagger = 0.08f * Tempo;
            var duration = 0.38f * Tempo;
            bool reveal = !_board.IsHidden(e.Player);
            for (int i = 0; i < e.Amount; i++)
            {
                var view = _board.ViewAt(e.Player, Location.Hand, hand - e.Amount + i);
                if (view == null) continue;
                var end = view.anchoredPosition;
                view.anchoredPosition = deck;
                view.localScale = Vector3.one * 0.8f;
                // Your own draws leave the Deck face-down and flip over on the way to your hand.
                var back = reveal ? Ghost(0, e.Player, deck, faceUp: false) : null;
                if (back != null) view.localScale = new Vector3(0, 0.8f, 1);
                Animate(delay + i * stagger, duration, t =>
                {
                    var k = EaseOutCubic(t);
                    var p = Arc(deck, end, k, e.Player == 0 ? -60 : 60);
                    var s = Mathf.Lerp(0.8f, 1f, k) * (1 + 0.1f * Mathf.Sin(k * Mathf.PI));
                    if (back != null)
                    {
                        // First half: the back, narrowing; second half: the face, widening.
                        float flip = Mathf.Clamp01((t - 0.25f) / 0.5f);
                        back.anchoredPosition = p;
                        back.localScale = new Vector3(s * Mathf.Max(0, 1 - flip * 2), s, 1);
                        view.anchoredPosition = p;
                        view.localScale = new Vector3(s * Mathf.Max(0, flip * 2 - 1), s, 1);
                    }
                    else
                    {
                        view.anchoredPosition = p;
                        view.localScale = Vector3.one * s;
                    }
                }, () =>
                {
                    if (back != null) UnityEngine.Object.Destroy(back.gameObject);
                    if (view != null) view.localScale = Vector3.one;
                });
            }
            if (e.Amount > 0) Started?.Invoke("draw");
            for (int i = 0; i < Math.Min(e.Amount, 6); i++) Sound(delay + i * stagger, "draw", 0.7f);
            return e.Amount > 0 ? duration + stagger * (e.Amount - 1) : 0;
        }

        // ---- Deck shuffles -----------------------------------------------------------------------------

        private readonly HashSet<int> _shuffledThisBatch = new HashSet<int>();
        private bool _openingDue;

        /// <summary>For checks: Deck riffles played (opening ones included), and the opening ones alone (this run).</summary>
        public int Shuffles { get; private set; }
        public int OpeningShuffles { get; private set; }

        /// <summary>The next opening draw riffles both Decks first (a new duel or a replay from its start; Clear cancels it).</summary>
        public void ArmOpeningShuffle() => _openingDue = true;

        /// <summary>For checks: riffle cards still in the effects layer.</summary>
        public int ShuffleGhosts
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _layer.childCount; i++) if (_layer.GetChild(i).name == ShuffleGhostName) n++;
                return n;
            }
        }

        /// <summary>For checks: where the riffle cards are (rounded), and where the Decks were.</summary>
        public string ShuffleSpots
        {
            get
            {
                var spots = new List<string>();
                for (int i = 0; i < _layer.childCount; i++)
                    if (_layer.GetChild(i).name == ShuffleGhostName && _layer.GetChild(i) is RectTransform rt)
                        spots.Add($"{rt.anchoredPosition.x:0},{rt.anchoredPosition.y:0}{(rt.gameObject.activeInHierarchy ? "" : " off")}");
                return $"{string.Join(" ", spots)}; decks {_board.PreviousPosition(0, Location.Deck, -1)} {_board.PreviousPosition(1, Location.Deck, -1)}";
            }
        }

        private const string ShuffleGhostName = "ShuffleCard";

        private float OpeningShuffle(float delay)
        {
            _seen.Add("shuffle"); // the opening counts as the duel's first: later ones are the shorter kind
            float hold = 0;
            for (int p = 0; p < 2; p++)
            {
                float h = Shuffle(p, delay, full: true);
                if (h > 0) OpeningShuffles++;
                hold = Mathf.Max(hold, h);
            }
            return hold;
        }

        /// <summary>
        /// A cut and riffle on a player's Deck: a few face-down cards split into two halves, interleave back with small
        /// hops, and settle with a squash. Returns how long the duel waits (about 60%: what follows overlaps the settle).
        /// </summary>
        private float Shuffle(int player, float delay, bool full)
        {
            if (_board.DeckCount(player) < 2) return 0;
            var duration = (full ? 0.45f : 0.28f) * Tempo;
            var deck = _board.PreviousPosition(player, Location.Deck, -1);
            const int count = 4;
            var cards = new RectTransform[count];
            var baseRotation = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                cards[i] = Ghost(0, player, deck + new Vector2(0, i * 1.5f), faceUp: false);
                cards[i].name = ShuffleGhostName;
                baseRotation[i] = cards[i].localRotation;
            }
            // The interleave: left, right, left, right (cards 0 and 1 are the left half, 2 and 3 the right).
            int[] order = { 0, 2, 1, 3 };
            var turn = new int[count];
            for (int j = 0; j < count; j++) turn[order[j]] = j;
            const float stagger = 0.14f;
            var raised = new bool[count];
            Started?.Invoke("shuffle");
            Shuffles++;
            Sound(delay, "shuffle", full ? 0.5f : 0.4f);
            Animate(delay, duration, t =>
            {
                for (int i = 0; i < count; i++)
                {
                    float side = i < 2 ? -1 : 1;
                    float spread, hop = 0, sx = 1, sy = 1;
                    if (t < 0.4f) spread = EaseOutCubic(t / 0.4f);
                    else if (t < 0.8f)
                    {
                        // Each card hops back onto the pile in turn.
                        float v = (t - 0.4f) / 0.4f;
                        float local = Mathf.Clamp01((v - turn[i] * stagger) / (1 - (count - 1) * stagger));
                        // Onto the top of the riffle once, as its hop starts (not every frame: the first draws stay above it).
                        if (local > 0 && !raised[i]) { raised[i] = true; RaiseAbove(cards[i], cards); }
                        spread = 1 - EaseOutCubic(local);
                        hop = 10 * Mathf.Sin(local * Mathf.PI);
                    }
                    else
                    {
                        spread = 0;
                        float w = Mathf.Sin((t - 0.8f) / 0.2f * Mathf.PI);
                        sx = 1 + 0.07f * w;
                        sy = 1 - 0.07f * w;
                    }
                    float lift = i * 1.5f * (1 - spread);
                    // Drawn upside down for the top player: their hops go "up" toward their side too.
                    var up = player == 0 ? 1 : -1;
                    cards[i].anchoredPosition = deck + new Vector2(side * 22 * spread, (lift + hop) * up);
                    cards[i].localRotation = baseRotation[i] * Quaternion.Euler(0, 0, -side * 6 * spread);
                    cards[i].localScale = new Vector3(sx, sy, 1);
                }
            }, () =>
            {
                foreach (var card in cards) if (card != null) UnityEngine.Object.Destroy(card.gameObject);
            });
            return duration * 0.6f;
        }

        /// <summary>Puts a riffle card just above the highest of its own riffle's cards, leaving anything newer above it.</summary>
        private static void RaiseAbove(RectTransform card, RectTransform[] riffle)
        {
            int top = -1;
            foreach (var other in riffle) if (other != null && other != card) top = Mathf.Max(top, other.GetSiblingIndex());
            if (top > card.GetSiblingIndex()) card.SetSiblingIndex(top);
        }

        /// <summary>A card drawn in the effects layer (for flights onto piles and the spotlight).</summary>
        private RectTransform Ghost(uint code, int owner, Vector2 at, bool faceUp, Vector2? size = null, uint cover = 0)
        {
            var info = code != 0 ? _data.Get(code) : null;
            var card = new FieldCard
            {
                Code = code,
                Cover = cover, // your copy's look (and a prized moment) follows it into the spotlight
                Position = faceUp && info != null ? 0x1u : 0x8u,
                Type = info?.Type ?? 0,
                Level = info?.Level ?? 0,
                Attack = info?.Attack ?? 0,
                Defense = info?.Defense ?? 0,
            };
            var view = CardView.Create(_layer, at, size ?? CardView.FieldSize, card, info, owner, faceUp && info != null, null, offField: true);
            foreach (var graphic in view.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
            return (RectTransform)view.transform;
        }

        // ---- Face-down monsters shuffled (MSG_SHUFFLE_SET_CARD, JAK-119) ------------------------------

        /// <summary>For checks: riffles played (objects named "Riffle"), and the last one's length in seconds.</summary>
        public int Riffles { get; private set; }

        /// <summary>
        /// The listed face-down cards gather, hop and are dealt back (0.50 s; the duel waits 0.30 s). None for one card, in
        /// Reduced motion or fast-forward; the board is redrawn from the core after it.
        /// </summary>
        private float Riffle(DuelEvent e, float delay)
        {
            var cards = e.Cards;
            if (cards == null || cards.Count < 2 || FxSettings.ReducedMotion || Tempo <= 0 || BoardView.DebugRevealMutant == "noshuffle") return 0;
            Started?.Invoke("riffle");
            Riffles++;
            var homes = cards.Select(c => _board.PreviousPosition(c.Controller, c.Location, (int)c.Sequence)).ToList();
            var stack = new Vector2(homes.Average(h => h.x), homes[0].y);
            float T = Tempo;
            int[] order = { 0, 2, 1, 3, 4 };
            for (int i = 0; i < cards.Count; i++)
            {
                int n = i;
                var home = homes[i];
                var ghost = Ghost(0, cards[i].Controller, home, faceUp: false, cover: _board.PreviousCover(cards[i]));
                ghost.name = "Riffle";
                ghost.localRotation = Quaternion.Euler(0, 0, 90);
                ghost.gameObject.SetActive(delay <= 0);
                float side = cards[i].Controller == 1 ? 1 : -1;
                int hop = Array.IndexOf(order, n % 5);
                Animate(delay, 0.50f * T, t =>
                {
                    ghost.gameObject.SetActive(true);
                    float s = t * 0.50f; // seconds at Tempo 1
                    Vector2 p;
                    if (s < 0.15f) p = Vector2.LerpUnclamped(home, stack, EaseInCubic(s / 0.15f));
                    else if (s < 0.35f)
                    {
                        float h = (s - 0.15f - Mathf.Max(0, hop) * 0.05f) / 0.10f;
                        p = stack + new Vector2(0, h is > 0 and < 1 ? side * 12 * Mathf.Sin(h * Mathf.PI) : 0);
                    }
                    else p = Vector2.LerpUnclamped(stack, home, EaseOutCubic((s - 0.35f) / 0.15f));
                    ghost.anchoredPosition = p;
                }, () => UnityEngine.Object.Destroy(ghost.gameObject));
            }
            Sound(delay, "shuffle", 0.4f);
            return 0.30f * T;
        }

        // ---- Summons ---------------------------------------------------------------------------------

        private float Summon(DuelEvent e, float delay)
        {
            var view = _board.ViewAt(e.To.Controller, e.To.Location, (int)e.To.Sequence);
            if (view == null) return 0;
            var info = _data.Get(e.Code);
            var type = info?.Type ?? 0;
            bool big = (info?.Level ?? 0) >= 7 || (type & CardType.ExtraDeckTypes) != 0;
            var color = SummonColor(type, e.Kind);
            var duration = (big ? 0.75f : 0.55f) * Tempo;
            var at = view.anchoredPosition;
            Started?.Invoke("summon");
            if (e.Kind == DuelEventKind.SpecialSummon && info != null) delay += SummonScene(info, view, at, delay);
            if (info != null && ((info.Level >= 8 && (type & CardType.Link) == 0) || info.Attack >= 3000)) delay += CutIn(info, delay);
            // A Flip Summon turns the card over first.
            if (e.Kind == DuelEventKind.FlipSummon) Sound(delay, "flip", 0.8f);
            Sound(delay + (e.Kind == DuelEventKind.FlipSummon ? 0.08f : 0), big ? "summon_big" : e.Kind == DuelEventKind.SpecialSummon ? "special" : "summon");
            _landed[(e.To.Controller, e.To.Location, (int)e.To.Sequence)] = (delay, big ? 0.35f : 0.25f, null);

            var glow = Sprite("Glow", Textures.Glow, at, new Vector2(180, 180), color);
            var ring = Sprite("Ring", Textures.Ring, at, new Vector2(160, 160), color);
            RawImage? rays = big ? Sprite("Rays", Textures.Rays, at, new Vector2(320, 320), color) : null;
            view.SetAsLastSibling();
            Animate(delay, duration, t =>
            {
                var k = EaseOutCubic(t);
                glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, big ? 2.4f : 1.8f, k);
                glow.color = WithAlpha(color, 0.9f * (1 - t));
                ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, big ? 3.2f : 2.4f, k);
                ring.color = WithAlpha(color, 1 - t);
                if (rays != null)
                {
                    rays.rectTransform.localRotation = Quaternion.Euler(0, 0, 40 * t);
                    rays.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.5f, k);
                    rays.color = WithAlpha(color, Mathf.Sin(t * Mathf.PI) * 0.8f);
                }
                if (view != null) view.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, EaseOutBack(t));
            }, () =>
            {
                UnityEngine.Object.Destroy(glow.gameObject);
                UnityEngine.Object.Destroy(ring.gameObject);
                if (rays != null) UnityEngine.Object.Destroy(rays.gameObject);
            });
            if (big) Shake(delay + 0.05f * Tempo, 0.3f * Tempo, 7);
            return duration * 0.8f;
        }

        /// <summary>
        /// The summon's own scene before the monster lands: a Fusion vortex, Synchro rings and stars, an Xyz galaxy,
        /// Link arrows lighting up, a Ritual circle; with its name ("SYNCHRO SUMMON"). Hidden until it lands.
        /// </summary>
        private float SummonScene(CardInfo info, RectTransform view, Vector2 at, float delay)
        {
            var type = info.Type;
            string? name = (type & CardType.Fusion) != 0 ? "FUSION SUMMON" : (type & CardType.Synchro) != 0 ? "SYNCHRO SUMMON"
                : (type & CardType.Xyz) != 0 ? "XYZ SUMMON" : (type & CardType.Link) != 0 ? "LINK SUMMON" : (type & CardType.Ritual) != 0 ? "RITUAL SUMMON" : null;
            if (name == null || !FxSettings.SummonScenes) return 0;
            // The first of each kind in a duel plays in full; repeats are a quick version without the title.
            bool first = First("scene:" + name);
            var duration = (first ? 1.15f : 0.5f) * Tempo;
            Started?.Invoke("scene-" + name.Split(' ')[0].ToLowerInvariant());
            var color = SummonColor(type, DuelEventKind.SpecialSummon);
            var made = new List<Graphic>();
            RawImage Add(string n, Texture2D tex, Vector2 pos, Vector2 size, Color c) { var g = Sprite(n, tex, pos, size, c); made.Add(g); return g; }
            // The monster appears at the end of the scene.
            var scale = view.localScale;
            view.localScale = Vector3.zero;
            Animate(delay + duration * 0.92f, 0.01f, _ => { }, () => { if (view != null) view.localScale = scale; });
            Sound(delay, "special");

            if ((type & CardType.Fusion) != 0)
            {
                var swirl = Add("Vortex", Textures.Spiral, at, new Vector2(460, 460), color);
                var core = Add("Core", Textures.Glow, at, new Vector2(240, 240), Ui.Hex("#3A1460"));
                Animate(delay, duration, t =>
                {
                    swirl.rectTransform.localRotation = Quaternion.Euler(0, 0, -720 * EaseInCubic(t));
                    swirl.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 0.3f, EaseInCubic(t));
                    swirl.color = WithAlpha(color, Mathf.Sin(t * Mathf.PI) * 0.95f);
                    core.color = WithAlpha(Ui.Hex("#3A1460"), Mathf.Sin(t * Mathf.PI) * 0.8f);
                });
            }
            else if ((type & CardType.Synchro) != 0)
            {
                // Rings sweep up through the spot one after another, with the Level's stars in a column; then a pillar.
                int stars = (int)Mathf.Clamp(info.Level & 0xff, 1, 12);
                for (int i = 0; i < 3; i++)
                {
                    var ring = Add("SynchroRing", Textures.Ring, at, new Vector2(300, 300), Ui.Hex("#9CFFB0"));
                    float start = i * 0.18f;
                    Animate(delay + start * duration, duration * 0.5f, t =>
                    {
                        ring.rectTransform.anchoredPosition = at + new Vector2(0, Mathf.Lerp(-200, 220, t));
                        ring.rectTransform.localScale = new Vector3(1, 0.32f, 1) * Mathf.Lerp(0.8f, 1.15f, t);
                        ring.color = WithAlpha(Ui.Hex("#9CFFB0"), Mathf.Sin(t * Mathf.PI));
                    });
                }
                for (int i = 0; i < stars; i++)
                {
                    var star = Add("Star", Icons.For("star"), at + new Vector2(0, (i - (stars - 1) / 2f) * 30), new Vector2(30, 30), Ui.Hex("#FFE27A"));
                    float start = 0.15f + 0.4f * i / Mathf.Max(1, stars);
                    Animate(delay + start * duration, duration * (0.75f - start * 0.5f), t =>
                    {
                        star.color = WithAlpha(Ui.Hex("#FFE27A"), t < 0.2f ? t * 5 : 1 - EaseInCubic((t - 0.2f) / 0.8f));
                        star.rectTransform.localScale = Vector3.one * (1 + 0.4f * Mathf.Sin(t * Mathf.PI));
                    });
                }
                var pillar = Add("Pillar", Textures.Glow, at, new Vector2(170, 900), Color.white);
                Animate(delay + 0.6f * duration, 0.4f * duration, t =>
                {
                    pillar.color = WithAlpha(Color.white, Mathf.Sin(t * Mathf.PI));
                    pillar.rectTransform.localScale = new Vector3(Mathf.Lerp(0.3f, 1.2f, t), 1, 1);
                });
            }
            else if ((type & CardType.Xyz) != 0)
            {
                // A dark galaxy opens with gold lights orbiting into it.
                var dark = Add("Galaxy", Textures.Glow, at, new Vector2(420, 420), new Color(0.02f, 0.02f, 0.06f));
                var arms = Add("Arms", Textures.Spiral, at, new Vector2(440, 440), Ui.Hex("#FFE27A"));
                var orbs = new List<RawImage>();
                for (int i = 0; i < 3; i++) orbs.Add(Add("Orb", Textures.Glow, at, new Vector2(60, 60), Ui.Hex("#FFE27A")));
                Animate(delay, duration, t =>
                {
                    float open = Mathf.Sin(t * Mathf.PI);
                    dark.color = new Color(0.02f, 0.02f, 0.06f, 0.95f * open);
                    dark.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.1f, EaseOutCubic(Mathf.Clamp01(t * 2)));
                    arms.rectTransform.localRotation = Quaternion.Euler(0, 0, 200 * t);
                    arms.rectTransform.localScale = dark.rectTransform.localScale;
                    arms.color = WithAlpha(Ui.Hex("#FFE27A"), 0.6f * open);
                    for (int i = 0; i < orbs.Count; i++)
                    {
                        float a = t * 8 + i * 2.094f, r = Mathf.Lerp(190, 0, EaseInCubic(t));
                        orbs[i].rectTransform.anchoredPosition = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * r;
                        orbs[i].color = WithAlpha(Ui.Hex("#FFE27A"), open);
                    }
                });
            }
            else if ((type & CardType.Link) != 0)
            {
                // Its Link Arrows light up around the spot, one by one.
                var markers = new (uint bit, Vector2 dir)[]
                {
                    (0x40, new Vector2(-1, 1)), (0x80, new Vector2(0, 1)), (0x100, new Vector2(1, 1)), (0x20, new Vector2(1, 0)),
                    (0x4, new Vector2(1, -1)), (0x2, new Vector2(0, -1)), (0x1, new Vector2(-1, -1)), (0x8, new Vector2(-1, 0)),
                };
                var lit = markers.Where(m => (info.LinkMarker & m.bit) != 0).ToList();
                var frame = Add("LinkFrame", Textures.Ring, at, new Vector2(320, 320), Ui.Hex("#5AB4FF"));
                Animate(delay, duration, t => frame.color = WithAlpha(Ui.Hex("#5AB4FF"), 0.7f * Mathf.Sin(t * Mathf.PI)));
                for (int i = 0; i < lit.Count; i++)
                {
                    var dir = lit[i].dir;
                    var arrow = Add("LinkArrow", Textures.Arrow, at + Vector2.Scale(dir, new Vector2(110, 140)), new Vector2(64, 64), Ui.Hex("#FF4B4B"));
                    arrow.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90);
                    float start = 0.1f + 0.5f * i / Mathf.Max(1, lit.Count);
                    Animate(delay + start * duration, duration * (0.9f - start), t =>
                    {
                        arrow.color = WithAlpha(Ui.Hex("#FF4B4B"), t < 0.15f ? t / 0.15f : 1 - EaseInCubic((t - 0.15f) / 0.85f));
                        arrow.rectTransform.localScale = Vector3.one * (1 + 0.5f * Mathf.Sin(Mathf.Clamp01(t * 3) * Mathf.PI));
                    });
                }
            }
            else
            {
                // Ritual: a magic circle turning on the ground, then a beam.
                var outer = Add("Circle", Textures.Ring, at, new Vector2(420, 420), color);
                var spokes = Add("Spokes", Textures.Rays, at, new Vector2(380, 380), color);
                var beam = Add("Beam", Textures.Glow, at, new Vector2(150, 900), Color.white);
                Animate(delay, duration, t =>
                {
                    float a = Mathf.Sin(t * Mathf.PI);
                    outer.rectTransform.localScale = new Vector3(1, 0.45f, 1) * Mathf.Lerp(0.5f, 1.1f, EaseOutCubic(t));
                    outer.color = WithAlpha(color, a);
                    spokes.rectTransform.localRotation = Quaternion.Euler(0, 0, 120 * t);
                    spokes.rectTransform.localScale = new Vector3(1, 0.45f, 1) * Mathf.Lerp(0.5f, 1.1f, EaseOutCubic(t));
                    spokes.color = WithAlpha(color, 0.8f * a);
                    beam.color = WithAlpha(Color.white, t > 0.6f ? Mathf.Sin((t - 0.6f) / 0.4f * Mathf.PI) : 0);
                });
            }
            if (first) Label(name, color, at, delay + 0.1f * duration, duration * 0.9f);
            Animate(delay, duration, _ => { }, () => { foreach (var g in made) if (g != null) UnityEngine.Object.Destroy(g.gameObject); });
            return duration * 0.85f;
        }

        /// <summary>A summon's name in big italic letters across the spot, fading.</summary>
        private void Label(string text, Color color, Vector2 at, float delay, float duration)
        {
            var y = Mathf.Clamp(at.y + (at.y < 0 ? 170 : -170), -380, 380);
            var rt = Ui.Placed("SummonName", _layer, new Vector2(0, y), new Vector2(1200, 90));
            var label = Ui.Text(rt, text, TextRole.Display, WithAlpha(color, 0));
            Typography.Strong(label);
            label.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            Animate(delay, duration, t =>
            {
                rt.anchoredPosition = new Vector2(Mathf.Lerp(-60, 60, t), y);
                label.color = WithAlpha(Color.Lerp(color, Color.white, 0.4f), t < 0.15f ? t / 0.15f : t > 0.75f ? (1 - t) / 0.25f : 1);
            }, () => UnityEngine.Object.Destroy(rt.gameObject));
        }

        private static Color SummonColor(uint type, DuelEventKind kind)
        {
            if ((type & CardType.Synchro) != 0) return Color.white;
            if ((type & CardType.Xyz) != 0) return Ui.Hex("#FFE27A");
            if ((type & CardType.Fusion) != 0) return Ui.Hex("#C58CFF");
            if ((type & CardType.Link) != 0) return Ui.Hex("#5AB4FF");
            if ((type & CardType.Ritual) != 0) return Ui.Hex("#8FE3FF");
            return kind == DuelEventKind.SpecialSummon ? Ui.Hex("#9FD8FF") : Ui.Hex("#FFC94A");
        }

        // ---- Activation spotlight --------------------------------------------------------------------

        // ---- Effect text and chain links -------------------------------------------------------------

        private RectTransform? _effectBanner;
        private readonly List<RectTransform> _chainBadges = new List<RectTransform>();

        /// <summary>
        /// The effect being activated, in words, at the top of the field (Master Duel style): the card's name and the
        /// effect line, staying until the chain is over.
        /// </summary>
        private void EffectBanner(DuelEvent e, CardInfo info, float delay)
        {
            var effect = Ygo.Engine.Interactive.DuelText.Describe(e.Description, _data);
            if (effect.Length == 0) effect = FirstSentence(info.Text);
            Animate(delay, 0.001f, _ => { }, () =>
            {
                if (_effectBanner != null) UnityEngine.Object.Destroy(_effectBanner.gameObject);
                var rt = Ui.Placed("EffectText", _layer, new Vector2(445, 445), new Vector2(380, 96));
                _effectBanner = rt;
                Ui.Image(rt, B.Callout.WithAlpha(0.88f)).Paint(t => t.Callout).Edge(t => t.PaneEdge);
                var edge = Ui.Rect("Edge", rt);
                edge.anchorMin = new Vector2(0, 0); edge.anchorMax = new Vector2(0, 1); edge.pivot = new Vector2(0, 0.5f);
                edge.sizeDelta = new Vector2(5, 0);
                Ui.Image(edge, e.Player == _board.HumanSeat ? Ui.Hex("#4FA3FF") : Ui.Hex("#FF5A5A"));
                var text = Ui.Text(Ui.Placed("Text", rt, new Vector2(6, 0), new Vector2(352, 90)),
                    $"<b>{(e.ChainLink > 0 ? $"Chain Link {e.ChainLink} · " : "")}{info.Name}</b>\n{effect}", TextRole.Caption, new Color(1f, 0.93f, 0.7f), TextAnchor.MiddleLeft);
                text.supportRichText = true;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = UiTheme.Floor;
                text.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            });
        }

        private static string FirstSentence(string text)
        {
            var line = text.Split('\n')[0];
            int dot = line.IndexOf(". ", StringComparison.Ordinal);
            line = dot > 0 ? line.Substring(0, dot + 1) : line;
            return line.Length > 150 ? line.Substring(0, 147) + "..." : line;
        }

        /// <summary>For checks: chain-link badges on the board (there should be none once a chain is over).</summary>
        public int ChainBadgesShown
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _layer.childCount; i++) if (_layer.GetChild(i).name == "ChainLink") n++;
                return n;
            }
        }

        /// <summary>A numbered badge on the activated card's place, kept until the chain resolves.</summary>
        private void ChainBadge(DuelEvent e, float delay)
        {
            if (e.ChainLink <= 0) return;
            var at = _board.PreviousPosition(e.From.Controller, e.From.Location, (int)e.From.Sequence) + new Vector2(26, 36);
            Animate(delay + 0.2f * Tempo, 0.25f * Tempo, t => { }, null);
            var badge = Ui.Placed("ChainLink", _layer, at, new Vector2(40, 40));
            var disc = Sprite("Disc", Textures.Glow, Vector2.zero, new Vector2(64, 64), Ui.Hex("#FFC940"));
            disc.rectTransform.SetParent(badge, false);
            var num = Ui.Text(Ui.Stretched("N", badge, Vector2.zero, Vector2.one), e.ChainLink.ToString(), TextRole.Heading, Color.white);
            Typography.Strong(num);
            num.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);
            badge.localScale = Vector3.zero;
            Animate(delay + 0.25f * Tempo, 0.25f * Tempo, t => badge.localScale = Vector3.one * EaseOutBack(t));
            _chainBadges.Add(badge);
            _badgeBorn[badge] = Time.unscaledTime;
            foreach (var gone in _badgePlace.Keys.Where(b => b == null).ToList()) _badgePlace.Remove(gone);
            _badgePlace[badge] = (e.From.Controller, e.From.Location & 0x7f, e.From.Sequence);
            if (DebugBadges) Debug.Log($"badge+ link {e.ChainLink} {e.Code} at {at} id {badge.GetInstanceID()} t={Time.unscaledTime:0.00} delay {delay:0.00}");
        }

        /// <summary>Where each chain-link badge stands (the activated card's zone).</summary>
        private readonly Dictionary<RectTransform, (int controller, uint location, uint sequence)> _badgePlace =
            new Dictionary<RectTransform, (int, uint, uint)>();

        /// <summary>
        /// A card left a zone: a chain-link number standing on that Monster or Spell &amp; Trap Zone goes with it, so no bare
        /// number is left on an empty zone (Tsukuyomi returning itself to the hand while its own link resolves).
        /// </summary>
        private void DropBadgesAt(Ygo.Engine.Protocol.CardRef from)
        {
            uint location = from.Location & 0x7f;
            if (location != Location.MZone && location != Location.SZone) return;
            foreach (var (badge, place) in _badgePlace.ToList())
            {
                if (place.controller != from.Controller || place.location != location || place.sequence != from.Sequence) continue;
                _badgePlace.Remove(badge);
                _badgeBorn.Remove(badge);
                _clearing.Remove(badge);
                _chainBadges.Remove(badge);
                if (badge != null) UnityEngine.Object.Destroy(badge.gameObject);
            }
        }

        /// <summary>For checks: log each chain badge's life.</summary>
        public static bool DebugBadges;

        private readonly Dictionary<RectTransform, float> _badgeBorn = new Dictionary<RectTransform, float>();

        /// <summary>For checks: how long the oldest chain badge no chain's end has claimed has been up (0 with none).</summary>
        public float OldestBadgeAge
        {
            get
            {
                float oldest = 0;
                foreach (var (badge, born) in _badgeBorn.ToList())
                {
                    if (badge == null) { _badgeBorn.Remove(badge!); _clearing.Remove(badge!); continue; }
                    if (_clearing.Contains(badge)) continue; // its chain's end is taking it away
                    oldest = Mathf.Max(oldest, Time.unscaledTime - born);
                }
                return oldest;
            }
        }

        /// <summary>The chain's link numbers and effect banner, gone at once.</summary>
        private void RemoveChainMarks()
        {
            foreach (var b in _chainBadges) if (b != null) UnityEngine.Object.Destroy(b.gameObject);
            _chainBadges.Clear();
            if (_effectBanner != null) UnityEngine.Object.Destroy(_effectBanner.gameObject);
            _effectBanner = null;
        }

        /// <summary>Badges a chain's end has taken in hand (they fade out on their own; the safety net leaves them).</summary>
        private readonly HashSet<RectTransform> _clearing = new HashSet<RectTransform>();

        /// <summary>A chain link's pitch, in semitones over the root (link 0, no chain: the root).</summary>
        internal static int ChainPitchStep(int link)
        {
            var steps = Ygo.Engine.Audio.Sfx.ChainSteps;
            return link <= 0 ? steps[0] : steps[Math.Min(link, steps.Count) - 1];
        }

        /// <summary>A chain of <paramref name="links"/> resolving: one tick per link, the top first (none for fewer than two).</summary>
        internal static IReadOnlyList<int> ResolveSteps(int links)
        {
            var steps = new List<int>();
            if (links < 2) return steps;
            for (int i = 0; i < links; i++) steps.Add(ChainPitchStep(links - i));
            return steps;
        }

        private static float Semitones(int steps) => Mathf.Pow(2, steps / 12f);

        /// <summary>The highest chain link activated since the last chain ended.</summary>
        private int _chainLinks;

        private void ClearChain(float delay)
        {
            var badges = new List<RectTransform>(_chainBadges);
            foreach (var b in badges) _clearing.Add(b);
            if (DebugBadges) Debug.Log($"clear {badges.Count} [{string.Join(",", badges.Select(b => b != null ? b.GetInstanceID() : 0))}] t={Time.unscaledTime:0.00} delay {delay:0.00}");
            var banner = _effectBanner;
            _chainBadges.Clear();
            _effectBanner = null;
            // The chain resolving ticks back down, top link first, as the badges shrink (two links or more). Counted from the
            // links activated, not the badges left: a resolved Spell leaving for the GY takes its badge with it.
            var steps = ResolveSteps(_chainLinks);
            _chainLinks = 0;
            for (int i = 0; i < steps.Count; i++) Sound(delay + 0.3f + i * 0.09f * Tempo, "chain_resolve", 0.5f, Semitones(steps[i]));
            Animate(delay + 0.3f, 0.3f, t =>
            {
                foreach (var b in badges) if (b != null) b.localScale = Vector3.one * (1 - t);
                if (banner != null) banner.localScale = new Vector3(1, 1 - t, 1);
            }, () =>
            {
                if (DebugBadges) Debug.Log($"clear done [{string.Join(",", badges.Select(b => b != null ? b.GetInstanceID() : 0))}] t={Time.unscaledTime:0.00}");
                foreach (var b in badges) if (b != null) UnityEngine.Object.Destroy(b.gameObject);
                if (banner != null) UnityEngine.Object.Destroy(banner.gameObject);
            });
        }

        // ---- Big moments: text, flashes, cut-ins, the final blow ------------------------------------

        /// <summary>Huge italic text that punches in and fades ("DIRECT ATTACK"). Returns its box (a final blow's banner cuts a
        /// DIRECT ATTACK still showing, <see cref="CutDirectAttack"/>).</summary>
        private RectTransform BigText(string text, Color color, float delay, float duration, float y, bool still = false)
        {
            var rt = Ui.Placed("BigText", _layer, new Vector2(0, y), new Vector2(1400, 140));
            var t = Ui.Text(rt, text, TextRole.Display, new Color(color.r, color.g, color.b, 0));
            Typography.Strong(t);
            t.gameObject.AddComponent<Outline>().effectDistance = new Vector2(4, -4);
            Animate(delay, duration, k =>
            {
                if (rt == null) return; // (cut)
                rt.localScale = Vector3.one * (still ? 1f : Mathf.Lerp(1.6f, 1f, EaseOutCubic(Mathf.Clamp01(k * 4)))); // still: Reduced motion
                t.color = WithAlpha(color, k < 0.7f ? Mathf.Clamp01(k * 6) : (1 - k) / 0.3f);
            }, () => { if (rt != null) UnityEngine.Object.Destroy(rt.gameObject); });
            return rt;
        }

        /// <summary>The DIRECT ATTACK words up or due (cut when a final blow's banner starts).</summary>
        private readonly List<RectTransform> _directWords = new List<RectTransform>();

        /// <summary>
        /// A final blow's banner starts (JAK-192): a DIRECT ATTACK still showing goes now, so the two never show together (in
        /// Gentle and Reduced its fade ran under the band; in Bold it is gone by then). `hedirectover`: a check's mutant leaves it.
        /// </summary>
        private void CutDirectAttack()
        {
            _directWords.RemoveAll(rt => rt == null);
            if (BoardView.DebugStage1Mutant == "hedirectover") return;
            foreach (var rt in _directWords)
            {
                rt.gameObject.SetActive(false); // not drawn from this frame (Destroy acts at the frame's end)
                UnityEngine.Object.Destroy(rt.gameObject);
            }
            _directWords.Clear();
        }

        /// <summary>
        /// A full-field color flash that fades out from <paramref name="alpha"/> (taking damage, the final blow). It asks
        /// <see cref="FlashLimiter.Shared"/> for a slot as it starts (3.4): a refused flash is not drawn at all.
        /// </summary>
        private void Flash(float delay, Color color, float duration, float alpha, string what)
        {
            if (!FxSettings.Flashes || alpha <= 0) return;
            AtTime(delay, () =>
            {
                float now = Time.unscaledTime;
                if (!FlashLimiter.Shared.TryStart(now, FinalBlowTiming.LookNow())) return;
                DebugFlashes++;
                Keep(_flashLog, (now, alpha, what));
                var img = Ui.Image(Ui.Stretched("Flash", _layer, Vector2.zero, Vector2.one), WithAlpha(color, 0));
                img.raycastTarget = false;
                Animate(0, Mathf.Max(0.05f, duration), k => img.color = WithAlpha(color, alpha * (1 - k)), () => UnityEngine.Object.Destroy(img.gameObject));
            });
        }

        /// <summary>An ace hits the field: the screen darkens, the card's art sweeps across a band with its name.</summary>
        private float CutIn(CardInfo info, float delay)
        {
            // An ace's cut-in plays once per duel (every time when repeats are full).
            if (!FxSettings.CutIns || !First("cutin:" + info.Code)) return 0;
            // The picture, else the plain card's window (its pattern and glyph) cropped from a Standard face.
            var art = CardFace.Picture(info.Code, info, new Vector2(260, 380));
            var duration = 1.1f * Tempo;
            if (duration <= 0) return 0;
            Started?.Invoke("cutin");
            Sound(delay, "summon_big");
            var dim = Ui.Image(Ui.Stretched("CutDim", _layer, Vector2.zero, Vector2.one), B.Scrim.WithAlpha(0));
            dim.raycastTarget = false;
            var band = Ui.Placed("CutBand", _layer, Vector2.zero, new Vector2(1500, 300));
            var bandImg = Ui.Image(band, B.Compare.WithAlpha(0)).Edge(t => t.PaneEdge);
            RawImage? picture = null;
            if (art != null && CardFace.IsPlain(art))
            {
                var window = CardFace.WindowUv(art);
                float aspect = window.width * art.width / Mathf.Max(1f, window.height * art.height);
                picture = Ui.Placed("Art", band, new Vector2(-260, 0), new Vector2(Mathf.Min(320, 260 * aspect), Mathf.Min(320, 260 * aspect) / aspect)).gameObject.AddComponent<RawImage>();
                picture.texture = art;
                picture.uvRect = window;
                picture.raycastTarget = false;
                CardFoil.Apply(picture, info, 1f);
                if (picture.transform.Find("RarityMark") is Transform mark) UnityEngine.Object.Destroy(mark.gameObject); // placed for the whole card, not the crop
                CardFace.Tag(picture, info.Code, new Vector2(260, 380), CardFit.Normal); // (not CardFace.Draw: it would reset the crop)
            }
            else if (art != null)
            {
                picture = Ui.Placed("Art", band, new Vector2(-260, 0), new Vector2(260, 380)).gameObject.AddComponent<RawImage>();
                picture.texture = art;
                CardFoil.Apply(picture, info, 1f);
                CardFoil.Tilting(picture);
            }
            var name = Ui.Text(Ui.Placed("Name", band, new Vector2(240, 20), new Vector2(760, 90)), info.Name.ToUpperInvariant(), TextRole.Title, new Color(1, 1, 1, 0));
            Typography.Strong(name);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 20;
            name.resizeTextMaxSize = UiTheme.Size(TextRole.Title);
            name.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            var stats = Ui.Text(Ui.Placed("Stats", band, new Vector2(240, -46), new Vector2(760, 40)), $"ATK {CardDetail.Stat(info.Attack)}", TextRole.Heading, new Color(1, 0.8f, 0.3f, 0));
            Animate(delay, duration, k =>
            {
                float a = k < 0.15f ? k / 0.15f : k > 0.85f ? (1 - k) / 0.15f : 1;
                dim.color = B.Scrim.WithAlpha(0.6f * a);
                bandImg.color = B.Compare.WithAlpha(0.92f * a);
                band.localScale = new Vector3(1, Mathf.Lerp(0.2f, 1f, EaseOutCubic(Mathf.Clamp01(k / 0.15f))), 1);
                if (picture != null)
                {
                    picture.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-900, -260, EaseOutCubic(Mathf.Clamp01(k / 0.25f))) + 40 * k, 0);
                    picture.color = new Color(1, 1, 1, a);
                }
                name.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(900, 240, EaseOutCubic(Mathf.Clamp01((k - 0.08f) / 0.25f))), 20);
                name.color = new Color(1, 1, 1, a);
                stats.color = new Color(1, 0.8f, 0.3f, a);
            }, () =>
            {
                UnityEngine.Object.Destroy(dim.gameObject);
                UnityEngine.Object.Destroy(band.gameObject);
            });
            return duration;
        }

        /// <summary>
        /// The winning hit's banner: one horizontal "FINAL BLOW!" band across the field's centre line for
        /// <paramref name="duration"/> (H x s, 3.6), then FINISHED. JAK-192: it replaces JAK-187's two side strips, in their colours
        /// and timing, and stands clear of both plates, both Banished piles, the turn ring and (developer layout) Deck, GY and
        /// Extra (HE-10). Its words slide 300 units along it, clipped to the band; under Reduced motion they fade where they stand
        /// and FINISHED doesn't pop. It fades in over 0.1 and out over 0.5 to 0.6 of its time, so it is gone as FINISHED shows
        /// (at 0.6). The white flash and the shake come at contact (LifePoints).
        /// </summary>
        private float FinalBlow(float delay, float duration)
        {
            Started?.Invoke("finalblow");
            Sound(delay, "damage_big");
            AtTime(delay, () => Started?.Invoke("finalblow-banner"));
            bool still = FinalBlowTiming.LookNow() == DefeatLook.Reduced;
            // `hebannerover`: a check's mutant puts back JAK-187's left strip (70 x 1100, 13 units right of the plates as they
            // stand), which lies over the top Banished pile.
            bool strip = BoardView.DebugStage1Mutant == "hebannerover";
            _bannerStrips.RemoveAll(rt => rt == null);
            var band = strip
                ? Ui.Placed("FinalBlow", _layer, new Vector2(OldStripX(), 0), new Vector2(FinalBannerSize.y, 1100))
                : Ui.Placed("FinalBlow", _layer, FinalBannerAt, FinalBannerSize);
            _bannerStrips.Add(band);
            var bar = Ui.Image(band, new Color(1f, 0.85f, 0.1f, 0));
            bar.raycastTarget = false;
            if (!strip) band.gameObject.AddComponent<RectMask2D>(); // the sliding words never draw past the band
            var label = Ui.Text(Ui.Placed("T", band, Vector2.zero, new Vector2(strip ? 1100 : 2000, FinalBannerSize.y)),
                strip ? "FINAL BLOW!  FINAL BLOW!  FINAL BLOW!" : string.Join("  ", Enumerable.Repeat("FINAL BLOW!", 10)),
                TextRole.Title, new Color(0.8f, 0.1f, 0.1f, 0));
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            if (strip) label.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
            Typography.Strong(label);
            bool cut = false;
            Animate(delay, duration, k =>
            {
                // On the band's first frame (its bar's first alpha): a DIRECT ATTACK still showing goes (JAK-192).
                if (!cut) { cut = true; CutDirectAttack(); }
                // Gone before FINISHED shows (at 0.6): out over 0.5 to 0.6 (JAK-192). `hefinishedover`: a check's mutant keeps the
                // strips' old fade (out over 0.8 to 1.0), under FINISHED.
                float a = k < 0.1f ? k / 0.1f
                    : BoardView.DebugStage1Mutant == "hefinishedover" ? (k > 0.8f ? (1 - k) / 0.2f : 1)
                    : k > 0.5f ? Mathf.Clamp01((0.6f - k) / 0.1f) : 1;
                bar.color = new Color(1f, 0.85f, 0.1f, 0.9f * a);
                label.color = new Color(0.8f, 0.1f, 0.1f, a);
                // The strips' 300-unit slide, along the band (centred on it, so the words always fill it).
                label.rectTransform.anchoredPosition = still ? Vector2.zero : strip ? new Vector2(0, -300 * k) : new Vector2(-150 + 300 * k, 0);
            }, () => UnityEngine.Object.Destroy(band.gameObject));
            // `heoldshake`: a check's mutant keeps the old 22 px shake at 0.2 of the banner (none in Gentle, JAK-96).
            if (BoardView.DebugStage1Mutant == "heoldshake" && !GentleShake) Shake(delay + 0.2f * duration, 0.5f * duration, 22);
            BigText("FINISHED", Color.white, delay + 0.6f * duration, 0.8f * duration, 0, still);
            return duration;
        }

        /// <summary>
        /// The FINAL BLOW band in the effects layer (JAK-192): centred on the field's centre line, 900 x 70. Measured from the
        /// board (field units): the Banished piles stand 80 above and below the line (45 clear), the turn ring's left edge is at
        /// x 502 (52 clear), the plates leave y -95 to 95 free in the play layout and -140 to 220 in the developer layout, and
        /// the developer layout's Deck, GY and Extra are 80 or more off the line. HE-10 measures it on screen.
        /// </summary>
        internal static readonly Vector2 FinalBannerAt = Vector2.zero, FinalBannerSize = new Vector2(900, 70);

        /// <summary>`hebannerover`'s strip x: 48 units (half a strip and 13) right of the plates' right edge as they stand.</summary>
        private float OldStripX()
        {
            float edge = _board.PlatesRightEdgeIn(_layer);
            return edge == 0 ? -(560 - 48) : edge + 48;
        }

        // ---- Turn and Battle banners, and the ring's pulse (JAK-95) ----------------------------------------------------------
        // Two banners a turn at most: the turn change and the Battle Phase, in the turn player's colour, on the centre line
        // between the two fields. Standby, Main Phase 2 and End get a short pulse on the turn ring instead, and only when
        // something happens in them. Drawing only: the duel's pace changes only through what a batch adds up (Hold).

        /// <summary>A banner's whole time on screen, which is also its whole hold, and a pulse's (each x <see cref="Tempo"/>).</summary>
        public const float TurnBannerSeconds = 1.1f, BattleBannerSeconds = 0.7f, PhasePulseSeconds = 0.3f;

        /// <summary>The banner at rest: 912 x 56 at the field's centre, on the seam between the two fields (design note A).</summary>
        private static readonly Vector2 BannerSize = new Vector2(912, 56);
        private const float BannerPad = 28;        // the words' box: 856 wide
        private const int BannerFontMin = 26;      // Title (34) down to Heading (26), then the name is cut
        private const float BarAlpha = 0.92f;

        private static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1);
        /// <summary>The bars and their edge rules: blue the near seat's (yours), red the far seat's (design note B).</summary>
        internal static Color BannerBar(bool blue) => blue ? Rgb(0x27, 0x50, 0x9A) : Rgb(0x8E, 0x3B, 0x3B);
        internal static Color BannerEdge(bool blue) => blue ? Rgb(0x4F, 0xA3, 0xFF) : Rgb(0xFF, 0x5A, 0x5A);

        /// <summary>A turn or Battle banner that has been made (entered once its first frame runs).</summary>
        private sealed class Banner
        {
            public RectTransform Rt = null!, Words = null!;
            public Text Label = null!;
            public Image Bar = null!, EdgeTop = null!, EdgeBottom = null!;
            public RectMask2D Mask = null!;
            public CanvasGroup Group = null!;
            public string Text = "";
            public int Entered;
            public float EndsAt, OffsetX;
            public bool Dead;
            public bool Up => !Dead && Rt != null && Rt.gameObject.activeInHierarchy && Time.unscaledTime < EndsAt;
            public float Alpha => Group != null && Label != null ? Group.alpha * Label.color.a : 0;
        }

        private readonly List<Banner> _banners = new List<Banner>();

        /// <summary>
        /// Seconds the banners and pulses have held the duel since the last <see cref="Clear"/> (what they added to the
        /// batches' lengths).
        /// </summary>
        public float BannerHeld { get; private set; }

        private int _turnBanners, _battleBanners, _pulses;
        /// <summary>How many turn banners, Battle banners and pulses have played since the last <see cref="Clear"/>.</summary>
        public (int turn, int battle, int pulse) BannerCounts => (_turnBanners, _battleBanners, _pulses);

        /// <summary>The phase whose pulse waits for something to happen in it (Standby, Main2 or End); 0 when none.</summary>
        private ushort _armed;
        public ushort DebugPulseArmed => _armed;

        /// <summary>For checks: each event's start in the last animated batch (seconds from the batch's start).</summary>
        public List<(DuelEventKind kind, float at)> DebugBatchStarts { get; } = new List<(DuelEventKind, float)>();

        /// <summary>
        /// A turn banner (<paramref name="text"/> null: its words are the turn shown as it enters) or a Battle banner, in place
        /// on the centre line: the bar wipes in and out under a mask and only the words slide. Returns the time it holds the
        /// batch: its whole length, so nothing starts under a banner that is still leaving.
        /// </summary>
        private float Sweep(string? text, bool battle, int player, float delay, Action? onEnter = null)
        {
            string mutant = BoardView.DebugStage1Mutant;
            bool longer = mutant == "longbanner";
            float length = (longer ? 0.9f : battle ? BattleBannerSeconds : TurnBannerSeconds) * Tempo;
            float hold = longer ? length * 0.85f : length; // the mutant: as it was, the batch waits 0.85 of it
            bool oldLane = mutant == "oldlane";
            var size = oldLane ? new Vector2(BannerSize.x, 86) : BannerSize;
            var rt = Ui.Placed("Banner", _layer, new Vector2(0, oldLane ? 60 : 0), size);
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var mask = rt.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(24, 0);
            mask.padding = new Vector4(0, 0, size.x, 0); // nothing drawn until it enters
            var bar = Ui.Image(Ui.Stretched("Bar", rt, Vector2.zero, Vector2.one), Color.clear);
            bar.raycastTarget = false;
            Image Edge(string name, bool top)
            {
                var e = Ui.Stretched(name, rt, new Vector2(0, top ? 1 : 0), new Vector2(1, top ? 1 : 0));
                e.offsetMin = new Vector2(0, top ? -2 : 0);
                e.offsetMax = new Vector2(0, top ? 0 : 2);
                var image = Ui.Image(e, Color.clear);
                image.raycastTarget = false;
                return image;
            }
            var edgeTop = Edge("EdgeTop", true);
            var edgeBottom = Edge("EdgeBottom", false);
            var words = Ui.Stretched("Words", rt, Vector2.zero, Vector2.one);
            words.offsetMin = new Vector2(BannerPad, 0);
            words.offsetMax = new Vector2(-BannerPad, 0);
            var label = Ui.Text(words, "", TextRole.Title, new Color(1, 1, 1, 0));
            Typography.Strong(label);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.45f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            var banner = new Banner
            {
                Rt = rt, Words = words, Label = label, Bar = bar, EdgeTop = edgeTop, EdgeBottom = edgeBottom, Mask = mask, Group = group,
                EndsAt = Time.unscaledTime + Mathf.Max(0, delay) + Mathf.Max(0.01f, length),
            };
            DrawBanner(banner, 0, size.x);
            BannerHeld += hold;
            bool begun = false;
            Animate(delay, length, t =>
            {
                if (banner.Dead) return; // a newer banner or a new turn took its place (DropBanners)
                // Its first animated frame is the frame it enters: the turn shown moves on with it (JAK-94 item 4), and an
                // older banner still up goes that frame (JAK-126).
                if (!begun)
                {
                    begun = true;
                    if (mutant != "oldbanner") DropBanners(all: true);
                    banner.Entered = Time.frameCount;
                    _banners.Add(banner);
                    onEnter?.Invoke();
                    // The words and the colour as the turn shown says now: the turn banner's number is the turn its entry shows.
                    bool blue = _board.BannerBlue(battle ? _board.DebugShownTurn.player : player);
                    if (text != null) { label.text = text; FitWords(label, "", text); }
                    else if (mutant == "oldwords")
                        FitWords(label, "", _board.HumanSeat < 0 ? $"{_board.PlayerName(player).ToUpperInvariant()}'S TURN" : player == _board.HumanSeat ? "YOUR TURN" : "OPPONENT'S TURN");
                    else
                    {
                        var (name, suffix) = _board.TurnBannerWords(player);
                        FitWords(label, name, suffix);
                    }
                    banner.Text = label.text;
                    if (mutant == "allred") // the colours as they were: a dark blue for theirs, the Battle Phase's red
                    {
                        bool mine = player == _board.HumanSeat || _board.HumanSeat < 0 && player == 0;
                        bar.color = WithAlpha(battle ? Ui.Hex("#B8322F") : mine ? Ui.Hex("#2F5FB8") : Ui.Hex("#2A3A66"), 0.85f);
                        edgeTop.color = edgeBottom.color = Color.clear;
                    }
                    else
                    {
                        bar.color = WithAlpha(BannerBar(blue), BarAlpha);
                        edgeTop.color = edgeBottom.color = BannerEdge(blue);
                    }
                    if (battle) _battleBanners++; else _turnBanners++;
                }
                DrawBanner(banner, t, size.x);
            }, () =>
            {
                _banners.Remove(banner);
                if (rt != null) UnityEngine.Object.Destroy(rt.gameObject);
            });
            return hold;
        }

        /// <summary>
        /// A banner at <paramref name="u"/> (0..1 of its length), design note D: the bar wipes in left to right (u 0..0.2) and
        /// out to the right (0.8..1) under its mask; the words slide 40 in and 40 out and fade. Reduced motion: in place,
        /// the whole banner fades in and out (it never slides).
        /// </summary>
        private static void DrawBanner(Banner b, float u, float width)
        {
            bool calm = FxSettings.ReducedMotion && BoardView.DebugStage1Mutant != "sweepcalm";
            float padLeft = 0, padRight = 0, offset = 0, wordsAlpha = 1, groupAlpha = 1;
            if (calm) groupAlpha = u < 0.1f ? u / 0.1f : u < 0.88f ? 1 : (1 - u) / 0.12f;
            else
            {
                if (u < 0.2f) padRight = width * (1 - EaseOutCubic(u / 0.2f));
                else if (u >= 0.8f) padLeft = width * EaseInCubic((u - 0.8f) / 0.2f);
                if (u < 0.05f) { offset = -40; wordsAlpha = 0; }
                else if (u < 0.2f) { float k = (u - 0.05f) / 0.15f; offset = -40 * (1 - EaseOutCubic(k)); wordsAlpha = k; }
                else if (u < 0.8f) { offset = 0; wordsAlpha = 1; }
                else if (u < 0.95f) { float k = (u - 0.8f) / 0.15f; offset = 40 * EaseInCubic(k); wordsAlpha = 1 - k; }
                else { offset = 40; wordsAlpha = 0; }
            }
            if (b.Mask != null) b.Mask.padding = new Vector4(padLeft, 0, padRight, 0);
            if (b.Group != null) b.Group.alpha = Mathf.Clamp01(groupAlpha);
            if (b.Words != null)
            {
                b.Words.offsetMin = new Vector2(BannerPad + offset, 0);
                b.Words.offsetMax = new Vector2(-BannerPad + offset, 0);
            }
            if (b.Label != null) b.Label.color = new Color(1, 1, 1, Mathf.Clamp01(wordsAlpha));
            b.OffsetX = offset;
        }

        private static readonly TextGenerator FitGen = new TextGenerator();

        /// <summary>
        /// The words on one line in the 856 box (design note C): Title (34) down to 26 until they fit; still too wide, the
        /// name is cut from its end (trailing spaces and punctuation trimmed) and "…" put before the suffix, which is never cut.
        /// </summary>
        private static void FitWords(Text t, string name, string suffix)
        {
            float room = BannerSize.x - 2 * BannerPad;
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            float ppu = Mathf.Max(0.0001f, t.pixelsPerUnit);
            float Width(string s, int size) { settings.fontSize = size; return FitGen.GetPreferredWidth(s, settings) / ppu; }
            int max = UiTheme.Size(TextRole.Title);
            string full = name + suffix;
            for (int size = max; size >= BannerFontMin; size--)
                if (Width(full, size) <= room) { t.fontSize = size; t.text = full; return; }
            t.fontSize = BannerFontMin;
            var cut = name;
            do
            {
                cut = cut.Substring(0, Math.Max(0, cut.Length - 1));
                if (cut.Length > 0 && char.IsHighSurrogate(cut[cut.Length - 1])) cut = cut.Substring(0, cut.Length - 1);
                cut = cut.TrimEnd(' ', '.', ',', '-', '\'', '"', '&', ':', ';', '!', '?', '·');
            } while (cut.Length > 0 && Width(cut + "…" + suffix, BannerFontMin) > room);
            t.text = cut + "…" + suffix;
        }

        /// <summary>
        /// The banners up go at once (hidden this frame, destroyed at its end): every one (<paramref name="all"/>: a newer banner
        /// enters, Clear), or those that entered before this frame (the turn shown moves to a new turn: BoardView.ShowTurnState;
        /// the new turn's own banner, entering this frame, stays).
        /// </summary>
        internal void DropBanners(bool all)
        {
            for (int i = _banners.Count - 1; i >= 0; i--)
            {
                var b = _banners[i];
                if (!all && b.Entered >= Time.frameCount) continue;
                b.Dead = true;
                _banners.RemoveAt(i);
                if (b.Rt != null)
                {
                    b.Rt.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(b.Rt.gameObject);
                }
            }
        }

        /// <summary>The turn shown moves on to a new turn: an older banner still up goes (JAK-126).</summary>
        internal void NewTurnShown()
        {
            if (BoardView.DebugStage1Mutant != "oldbanner") DropBanners(all: false);
        }

        private Banner? NewestUp()
        {
            for (int i = _banners.Count - 1; i >= 0; i--)
                if (_banners[i].Up) return _banners[i];
            return null;
        }

        /// <summary>For checks: the newest banner that has entered (its text and alpha), "" when none is up.</summary>
        public (string text, float alpha) DebugBanner => NewestUp() is Banner b ? (b.Text, b.Alpha) : ("", 0f);

        /// <summary>For checks: every banner drawn now (entered, not gone), oldest first, with its alpha.</summary>
        public List<(string text, float alpha)> DebugBanners
        {
            get
            {
                var list = new List<(string, float)>();
                foreach (var b in _banners)
                    if (b.Up) list.Add((b.Text, b.Alpha));
                return list;
            }
        }

        /// <summary>
        /// The newest turn or Battle banner as drawn: its words, bar colour, rect in screen pixels (what its mask lets show),
        /// the words' x offset from their resting place, alpha. Null when none is up.
        /// </summary>
        public (string text, Color bar, Rect screen, float offsetX, float alpha)? DebugBannerDrawn
        {
            get
            {
                if (NewestUp() is not Banner b) return null;
                var r = BoardView.ScreenRect(b.Rt);
                float scale = r.width / Mathf.Max(1, b.Rt.rect.width);
                var pad = b.Mask.padding;
                float x0 = r.xMin + pad.x * scale, x1 = Mathf.Max(x0, r.xMax - pad.z * scale);
                float y0 = r.yMin + pad.y * scale, y1 = Mathf.Max(y0, r.yMax - pad.w * scale);
                return (b.Text, b.Bar.color, Rect.MinMaxRect(x0, y0, x1, y1), b.OffsetX, b.Alpha);
            }
        }

        /// <summary>For checks: the newest banner's edge rule colour and its words' font size and line count (null: none up).</summary>
        public (Color edge, int fontSize, int lines, float preferred)? DebugBannerWords =>
            NewestUp() is Banner b ? (b.EdgeTop.color, b.Label.fontSize, b.Label.cachedTextGenerator.lineCount, b.Label.preferredWidth) : null;

        /// <summary>Only the Battle Phase draws a banner; Standby, Main Phase 2 and End pulse the ring instead (see Play).</summary>
        private float PhaseBanner(DuelEvent e, float delay, Action? onEnter = null)
        {
            var phase = (ushort)e.Amount;
            bool five = BoardView.DebugStage1Mutant == "fivebanners" && IsArmable(phase); // the mutant: their banners as they were
            if (phase != Ygo.Engine.Phase.BattleStart && !five)
            {
                if (onEnter != null) AtTime(delay, onEnter); // no banner (Draw, Main Phase 1, the battle steps...): at its own time
                return 0;
            }
            Started?.Invoke("phase");
            Sound(delay, "phase", five ? 0.5f : 0.8f);
            if (five)
                return Sweep(phase == Ygo.Engine.Phase.Standby ? "STANDBY PHASE" : phase == Ygo.Engine.Phase.Main2 ? "MAIN PHASE 2" : "END PHASE",
                    true, e.Player, delay, onEnter);
            Started?.Invoke(_board.BannerBlue(_board.DebugShownTurn.player) ? "battle-blue" : "battle-red");
            return Sweep(BoardView.DebugStage1Mutant == "oldwords" ? "BATTLE PHASE" : "BATTLE", true, e.Player, delay, onEnter);
        }

        private float TurnBanner(DuelEvent e, float delay, Action? onEnter = null)
        {
            Started?.Invoke("turn");
            Started?.Invoke(_board.BannerBlue(e.Player) ? "turn-blue" : "turn-red");
            return Sweep(null, false, e.Player, delay, onEnter);
        }

        /// <summary>The phases that pulse the ring when something happens in them.</summary>
        private static bool IsArmable(ushort phase) =>
            phase == Ygo.Engine.Phase.Standby || phase == Ygo.Engine.Phase.Main2 || phase == Ygo.Engine.Phase.End;

        /// <summary>Events that are "something happening" in an armed phase: the pulse plays before them.</summary>
        private static bool IsActivity(DuelEventKind kind) => kind is DuelEventKind.Move or DuelEventKind.Draw or DuelEventKind.NormalSummon
            or DuelEventKind.SpecialSummon or DuelEventKind.FlipSummon or DuelEventKind.Activate or DuelEventKind.Reveal or DuelEventKind.Attack
            or DuelEventKind.Damage or DuelEventKind.Cost or DuelEventKind.Recover or DuelEventKind.Negate or DuelEventKind.ShuffleSet
            or DuelEventKind.ShuffleDeck;

        /// <summary>
        /// The armed phase's pulse plays at <paramref name="delay"/>: the ring and its halo brighten (and grow, motion on) for
        /// PhasePulseSeconds x Tempo, with the phase sound, quietly. <paramref name="hold"/>: the batch waits for it (what
        /// happens in the phase starts after it). Returns the time it adds to the batch.
        /// </summary>
        private float Pulse(float delay, bool hold)
        {
            _armed = 0;
            if (BoardView.DebugStage1Mutant == "nopulse") return 0; // the mutant: dropped, never played
            float length = PhasePulseSeconds * Tempo;
            AtTime(delay, () =>
            {
                _pulses++;
                _board.PulseTurnRing(length, FxSettings.ReducedMotion);
            });
            Sound(delay, "phase", 0.5f);
            if (!hold) return 0;
            BannerHeld += length;
            return length;
        }

        /// <summary>A decision of the viewer's is on screen in the armed phase: its pulse plays now and holds nothing.</summary>
        internal void PhaseActivity()
        {
            if (_armed == 0) return;
            if (Tempo <= 0) { _armed = 0; return; }
            Pulse(0, hold: false);
        }

        private float Spotlight(DuelEvent e, float delay)
        {
            var info = _data.Get(e.Code);
            if (info == null) return 0;
            var src = _board.PreviousPosition(e.From.Controller, e.From.Location, (int)e.From.Sequence);
            var duration = (First("spot:" + e.Code) ? 1.05f : 0.6f) * Tempo;
            Started?.Invoke("spotlight");
            // Each chain link a step higher: root, 2nd, 5th, octave.
            Sound(delay, "activate", 1f, Semitones(ChainPitchStep(e.ChainLink)));
            _chainLinks = e.ChainLink <= 1 ? e.ChainLink : Math.Max(_chainLinks, e.ChainLink); // link 1 starts a chain afresh
            // The effect's words live in its callout (BoardView.ShowCallout) and the chain panel (BoardView.ShowChain).
            ChainBadge(e, delay);
            // And its text at the top right, stacked with the rest of the chain.
            AtTime(delay, () => _board.ShowCallout(e.Code, e.Player, e.ChainLink, e.Description));

            var dim = Ui.Image(Ui.Stretched("Dim", _layer, Vector2.zero, Vector2.one), B.Scrim.WithAlpha(0));
            dim.raycastTarget = false;
            var tint = (info.Type & CardType.Spell) != 0 ? Ui.Hex("#3FE0A6") : (info.Type & CardType.Trap) != 0 ? Ui.Hex("#FF6FB8") : Ui.Hex("#FFB347");
            var center = new Vector2(0, 0);
            var glow = Sprite("Glow", Textures.Glow, center, new Vector2(520, 620), tint);
            var live = _board.LiveCard(new CardRef(e.Code, e.From.Controller, e.From.Location, e.From.Sequence, 0));
            var card = Ghost(e.Code, e.Player, src, faceUp: true, size: new Vector2(232, 338), cover: live?.Cover ?? 0);
            var group = card.gameObject.AddComponent<CanvasGroup>();
            var foil = card.GetComponentInChildren<CardFoil>();
            var caption = Ui.Text(Ui.Placed("Caption", _layer, center + new Vector2(0, -200), new Vector2(700, 40)), info.Name, TextRole.Heading, B.Text);
            Typography.Strong(caption);
            caption.gameObject.AddComponent<Outline>().effectDistance = new Vector2(2, -2);

            float inEnd = 0.22f, outStart = 0.82f;
            _landed[(e.From.Controller, e.From.Location, (int)e.From.Sequence)] = (delay + inEnd * duration, 0.3f, card);
            Animate(delay, duration, t =>
            {
                float travel = EaseOutCubic(Mathf.Clamp01(t / inEnd));
                float leave = Mathf.Clamp01((t - outStart) / (1 - outStart));
                card.anchoredPosition = Vector2.LerpUnclamped(src, center, travel);
                card.localScale = Vector3.one * (Mathf.Lerp(0.35f, 1f, travel) + 0.08f * leave);
                group.alpha = 1 - leave;
                dim.color = B.Scrim.WithAlpha(0.45f * Mathf.Min(travel, 1 - leave));
                glow.color = WithAlpha(tint, 0.75f * Mathf.Min(travel, 1 - leave));
                glow.rectTransform.localScale = Vector3.one * (0.9f + 0.1f * Mathf.Sin(t * 9));
                caption.color = WithAlpha(B.Text, Mathf.Min(travel, 1 - leave));
                if (foil != null && t > inEnd && t < inEnd + 0.05f) foil.Glint();
            }, () =>
            {
                UnityEngine.Object.Destroy(card.gameObject);
                UnityEngine.Object.Destroy(dim.gameObject);
                UnityEngine.Object.Destroy(glow.gameObject);
                UnityEngine.Object.Destroy(caption.gameObject);
            });
            return duration;
        }

        private float Negated(float delay, bool effectOnly)
        {
            var duration = 0.7f * Tempo;
            Started?.Invoke("negate");
            Sound(delay, effectOnly ? "negate_effect" : "negate");
            var text = Ui.Text(Ui.Placed("Negated", _layer, new Vector2(0, 0), new Vector2(760, 90)), effectOnly ? "EFFECT NEGATED" : "NEGATED", TextRole.Display,
                effectOnly ? Ui.Hex("#C78CFF") : Ui.Hex("#FF4D4D"));
            Typography.Strong(text);
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            var rt = text.rectTransform;
            Animate(delay, duration, t =>
            {
                text.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, EaseOutCubic(Mathf.Clamp01(t * 4)));
                text.color = WithAlpha(effectOnly ? Ui.Hex("#C78CFF") : Ui.Hex("#FF4D4D"), t < 0.75f ? 1 : (1 - t) * 4);
            }, () => UnityEngine.Object.Destroy(rt.gameObject));
            return duration * 0.8f;
        }

        // ---- Battle ----------------------------------------------------------------------------------

        /// <summary>
        /// The strike (JAK-98 3.2): the arrow, the wind-up and the lunge; the tween ends at impact and the attacker waits there
        /// for its damage step (<see cref="StrikePending"/>), which finds it again after the redraw and returns it after the
        /// hit-stop. Bold's predicted final blow slows the lunge by 0.40 x s (3.6).
        /// </summary>
        private float Attack(DuelEvent e, float delay)
        {
            if (BoardView.DebugStage1Mutant == "helatenumber") return AttackAsBefore(e, delay);
            if (BoardView.DebugStage1Mutant == "hedamagefirst") EndStrike(); // the mutant: the older strike ends as Play schedules this one
            var attacker = _board.ViewAt(e.From.Controller, Location.MZone, (int)e.From.Sequence);
            if (attacker == null) return 0;
            var start = attacker.anchoredPosition;
            bool direct = e.To.Location == 0;
            var target = direct
                ? BoardView.PlayerSide(1 - e.From.Controller)
                : _board.PreviousPosition(e.To.Controller, e.To.Location, (int)e.To.Sequence);
            // Heavier hitters hit harder: a bigger impact.
            int atk = _board.LiveCard(e.From)?.Attack ?? 1500;
            float power = Mathf.Clamp01(atk / 3000f);
            bool slow = FinalBlowTiming.LookNow() == DefeatLook.Bold && BoardView.DebugStage1Mutant != "henoslowmo" && PredictsKill(e, atk, direct);
            float windUp = 0.15f * Tempo, lunge = 0.15f * Tempo + (slow ? HitTiming.LungeSlow * FinalBlowTiming.Scale(Tempo) : 0);
            float total = windUp + lunge, wound = windUp / total;
            // The arrow first (where it's going, and the ATK comparison), then the strike. It stays until the attack is over.
            var from = e.From;
            var to = e.To;
            AtTime(delay, () =>
            {
                EndOlderStrike(); // an older strike still waiting: its attacker goes home as this attack starts
                _board.ShowAttackArrow(from, to);
            });
            float lead = 0.35f * Tempo;
            delay += lead;
            Started?.Invoke("attack");
            Sound(delay, "attack");
            // (`hecalmbanner`: a check's mutant lets it pop under Reduced motion, as before.)
            if (direct) _directWords.Add(BigText("DIRECT ATTACK", Color.white, delay + 0.18f * Tempo, 0.7f * Tempo, 0, FinalBlowTiming.LookNow() == DefeatLook.Reduced && BoardView.DebugStage1Mutant != "hecalmbanner"));
            if (slow) AtTime(delay + windUp, () => Started?.Invoke("lunge-final"));
            attacker.SetAsLastSibling();
            var baseRotation = attacker.localRotation;
            var dir = (target - start).normalized;
            float tilt = Mathf.Clamp(-dir.x * 25, -25, 25);
            var streak = Sprite("Streak", Textures.Glow, start, new Vector2(70, 10), Color.white);
            var strike = new Strike { Controller = e.From.Controller, Sequence = (int)e.From.Sequence, Start = start, Target = target, Tilt = tilt, BaseRotation = baseRotation, View = attacker };
            float windUpEnd = -1;
            _striking = true;
            _strikeDueAt = Time.unscaledTime + delay + total;
            _scheduledStrike = strike;
            var lungeTween = Animate(delay, total, t =>
            {
                // Wind up (pull back and lean), then strike most of the way to the target.
                float k = t < wound ? -0.12f * EaseOutCubic(t / wound) : Mathf.Lerp(-0.12f, 0.8f, EaseInCubic((t - wound) / (1 - wound)));
                if (t >= wound && windUpEnd < 0) windUpEnd = Time.unscaledTime;
                attacker.anchoredPosition = Vector2.LerpUnclamped(start, target, k);
                attacker.localScale = Vector3.one * (1 + 0.2f * Mathf.Max(0, k));
                attacker.localRotation = baseRotation * Quaternion.Euler(0, 0, tilt * Mathf.Clamp01(t / wound));
                // A streak of light behind the strike.
                var mid = Vector2.Lerp(start, attacker.anchoredPosition, 0.5f);
                streak.rectTransform.anchoredPosition = mid;
                streak.rectTransform.sizeDelta = new Vector2(Vector2.Distance(start, attacker.anchoredPosition) + 60, 26);
                streak.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                streak.color = WithAlpha(Color.white, t >= wound ? 0.7f : 0);
            }, () =>
            {
                // Impact: the attacker holds here until its damage step takes it (or 0.30 x T passes, Tick).
                _striking = false;
                float now = Time.unscaledTime;
                strike.ImpactAt = now;
                strike.Posed = true;
                strike.Impacted = true;
                _strike = strike;
                if (!strike.DamageInBatch)
                {
                    _strikePending = true;
                    _impactToken = strike;
                }
                else if (strike.ContactAt >= 0) StrikeReturn(strike, Mathf.Max(0, strike.ContactAt + strike.StopLength - now)); // its contact ran first this frame
                DebugLastStrike = (windUpEnd < 0 ? now : windUpEnd, now);
                Impact(Vector2.Lerp(start, target, 0.9f), power, strike);
                Started?.Invoke("impact");
                Animate(0, 0.15f * Tempo, k => streak.color = WithAlpha(Color.white, 0.7f * (1 - k)), () => UnityEngine.Object.Destroy(streak.gameObject));
            });
            lungeTween.NoFreeze = BoardView.DebugStage1Mutant != "heonebatch"; // a hit landing on its impact frame doesn't hold the strike short of its target
            return lead + total;
        }

        /// <summary>The attack arrow's sums (BoardView.ShowAttackArrow): this attack takes the defender to 0 (3.6).</summary>
        private bool PredictsKill(DuelEvent e, int atk, bool direct)
        {
            int lp = _board.LifePoints(1 - e.From.Controller);
            if (direct) return HitTiming.PredictLethal(atk, true, false, 0, lp);
            var defender = _board.LiveCard(new CardRef(e.To.Code, e.To.Controller, Location.MZone, e.To.Sequence, 0));
            bool faceUpAttack = defender != null && defender.IsFaceUp && !defender.IsDefense;
            return HitTiming.PredictLethal(atk, false, faceUpAttack, defender?.Attack ?? 0, lp);
        }

        /// <summary>
        /// A batch after a strike (3.2): the attacker is found again (the redraw rebuilt it) and put in its impact pose. When
        /// a Damage comes before any new attack, the return waits for its hit-stop (LifePoints); else it plays now and the
        /// batch's events start after it.
        /// </summary>
        private float TakeStrike(IReadOnlyList<DuelEvent> events)
        {
            _strikeAwaitsDamage = false;
            bool damage = false;
            foreach (var e in events)
            {
                if (e.Kind == DuelEventKind.Attack) break;
                if (e.Kind == DuelEventKind.Damage && e.Amount > 0) { damage = true; break; }
            }
            // The strike's damage step shares its impact glow's flash answer (a strike that landed within its wait, or still
            // pending): an old one from earlier batches is no hit of this one's.
            bool fresh = _impactToken is Strike landed && (_strikePending || Time.unscaledTime - landed.ImpactAt <= HitTiming.StrikeWait * Tempo + 0.1f);
            _damageToken = damage && fresh ? _impactToken : null;
            _impactToken = null;
            if (!_strikePending || _strike == null) return 0;
            _strikePending = false;
            var strike = _strike;
            var view = _board.ViewAt(strike.Controller, Location.MZone, strike.Sequence);
            if (view == null) { _strike = null; return 0; } // gone (destroyed in this step): the damage keeps its stop, no pose
            if (view != strike.View)
            {
                strike.View = view;
                strike.Start = view.anchoredPosition;
                strike.BaseRotation = view.localRotation;
            }
            view.SetAsLastSibling();
            Pose(strike, 0.8f, 1);
            if (damage) { _strikeAwaitsDamage = true; return 0; }
            StrikeReturn(strike, 0);
            return HitTiming.StrikeReturn * Tempo;
        }

        /// <summary>The attacker at <paramref name="k"/> of the way to its target, its lean at <paramref name="lean"/> (1 at impact).</summary>
        private static void Pose(Strike strike, float k, float lean)
        {
            var view = strike.View;
            if (view == null) return;
            view.anchoredPosition = Vector2.LerpUnclamped(strike.Start, strike.Target, k);
            view.localScale = Vector3.one * (1 + 0.2f * Mathf.Max(0, k));
            view.localRotation = strike.BaseRotation * Quaternion.Euler(0, 0, strike.Tilt * lean);
        }

        /// <summary>The attacker goes home from its impact pose over 0.252 x T, starting <paramref name="delay"/> from now.</summary>
        private void StrikeReturn(Strike strike, float delay)
        {
            // `hesnaphome`: a check's mutant puts the attacker home at once when the stop ends.
            Animate(delay, BoardView.DebugStage1Mutant == "hesnaphome" ? 0.001f : HitTiming.StrikeReturn * Tempo, t =>
            {
                strike.Posed = false;
                Pose(strike, Mathf.Lerp(0.8f, 0f, EaseOutCubic(t)), 1 - t);
            }, () =>
            {
                Pose(strike, 0, 0);
                if (_strike == strike) _strike = null;
            });
        }

        /// <summary>Any strike ends now: its attacker (if still there) at home, nothing pending (Clear, Tempo 0).</summary>
        private void EndStrike()
        {
            _striking = false;
            _scheduledStrike = _batchStrike = null;
            _impactToken = _damageToken = null;
            EndOlderStrike();
        }

        /// <summary>The strike that has landed (if any) ends now, its attacker home; a strike still on its way is left alone.</summary>
        private void EndOlderStrike()
        {
            _strikePending = false;
            _strikeAwaitsDamage = false;
            if (_strike != null)
            {
                _strike.Posed = false;
                if (_strike.View != null) Pose(_strike, 0, 0);
                _strike.View = null; // its return, if still in flight, moves nothing now
            }
            _strike = null;
        }

        /// <summary>The strike's impact glow and ray burst (one flash slot, 3.4) and its sparks. No shake: the damage decides (3.5).</summary>
        private void Impact(Vector2 at, float power, object? hit = null)
        {
            Sounds.Play("impact");
            var look = FinalBlowTiming.LookNow();
            var mutant = BoardView.DebugStage1Mutant;
            bool calmMutant = look == DefeatLook.Reduced && mutant == "hecalmflash"; // the mutant: Reduced keeps the 0.35 glow and the burst
            float core = look switch
            {
                DefeatLook.Reduced => calmMutant ? 0.35f : 0,
                DefeatLook.Gentle => 0.25f,
                _ => FxSettings.Flashes ? 1 : 0.35f,
            };
            float burstAlpha = look == DefeatLook.Gentle ? 0.5f : look == DefeatLook.Reduced && !calmMutant ? 0 : 1;
            float now = Time.unscaledTime;
            bool granted = false;
            if (core > 0 && !calmMutant) AsHit(hit ?? new object(), () => granted = FlashLimiter.Shared.TryStart(now, look));
            if (core > 0 && (calmMutant || granted))
            {
                Keep(_flashLog, (now, core, "impact"));
                var flash = Sprite("Impact", Textures.Glow, at, new Vector2(200, 200), Color.white);
                var burst = Sprite("Burst", Textures.Rays, at, new Vector2(300, 300), Ui.Hex("#FFE27A"));
                float size = Mathf.Lerp(1.4f, 2.4f, power);
                Animate(0, 0.3f * Tempo, t =>
                {
                    flash.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, size, t);
                    flash.color = WithAlpha(Color.white, (1 - t) * core);
                    burst.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, size, EaseOutCubic(t));
                    burst.rectTransform.localRotation = Quaternion.Euler(0, 0, 30 * t);
                    burst.color = WithAlpha(Ui.Hex("#FFE27A"), (1 - t) * burstAlpha);
                }, () => { UnityEngine.Object.Destroy(flash.gameObject); UnityEngine.Object.Destroy(burst.gameObject); });
            }
            // Sparks fly out of the hit.
            var rng = new System.Random((int)(at.x * 13 + at.y));
            for (int i = 0; i < (FxSettings.Particles ? 10 : 0); i++)
            {
                var spark = Sprite("Spark", Textures.Glow, at, new Vector2(26, 26), Ui.Hex("#FFD27A"));
                var v = new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1).normalized * (200 + 260 * (float)rng.NextDouble());
                Animate(0, 0.4f * Tempo, t =>
                {
                    spark.rectTransform.anchoredPosition = at + v * EaseOutCubic(t);
                    spark.color = WithAlpha(Ui.Hex("#FFD27A"), 1 - t);
                }, () => UnityEngine.Object.Destroy(spark.gameObject));
            }
            if (mutant == "heoldshake") Shake(0, 0.28f * Tempo, Mathf.Lerp(5, 14, power)); // the mutant: the strike's own shake, as before
        }

        /// <summary>The strike as it was before JAK-98: it returns inside its own batch (0.95 x T). Only for `helatenumber`.</summary>
        private float AttackAsBefore(DuelEvent e, float delay)
        {
            var attacker = _board.ViewAt(e.From.Controller, Location.MZone, (int)e.From.Sequence);
            if (attacker == null) return 0;
            var start = attacker.anchoredPosition;
            bool direct = e.To.Location == 0;
            var target = direct
                ? BoardView.PlayerSide(1 - e.From.Controller)
                : _board.PreviousPosition(e.To.Controller, e.To.Location, (int)e.To.Sequence);
            // Heavier hitters hit harder: a bigger flash and shake.
            int atk = _board.LiveCard(e.From)?.Attack ?? 1500;
            float power = Mathf.Clamp01(atk / 3000f);
            var duration = 0.6f * Tempo;
            // The arrow first (where it's going, and the ATK comparison), then the strike. It stays until the attack is over.
            var from = e.From;
            var to = e.To;
            AtTime(delay, () => _board.ShowAttackArrow(from, to));
            float lead = 0.35f * Tempo;
            delay += lead;
            Started?.Invoke("attack");
            Sound(delay, "attack");
            if (direct) _directWords.Add(BigText("DIRECT ATTACK", Color.white, delay + duration * 0.3f, 0.7f * Tempo, 0, FinalBlowTiming.LookNow() == DefeatLook.Reduced && BoardView.DebugStage1Mutant != "hecalmbanner"));
            attacker.SetAsLastSibling();
            var baseRotation = attacker.localRotation;
            var dir = (target - start).normalized;
            float tilt = Mathf.Clamp(-dir.x * 25, -25, 25);
            var streak = Sprite("Streak", Textures.Glow, start, new Vector2(70, 10), Color.white);
            bool hit = false;
            Animate(delay, duration, t =>
            {
                // Wind up (pull back and lean), strike most of the way to the target, a beat on impact, then return.
                float k = t < 0.25f ? -0.12f * EaseOutCubic(t / 0.25f)
                        : t < 0.5f ? Mathf.Lerp(-0.12f, 0.8f, EaseInCubic((t - 0.25f) / 0.25f))
                        : t < 0.58f ? 0.8f
                        : Mathf.Lerp(0.8f, 0f, EaseOutCubic((t - 0.58f) / 0.42f));
                attacker.anchoredPosition = Vector2.LerpUnclamped(start, target, k);
                attacker.localScale = Vector3.one * (1 + 0.2f * Mathf.Max(0, k));
                attacker.localRotation = baseRotation * Quaternion.Euler(0, 0, tilt * (t < 0.5f ? Mathf.Clamp01(t / 0.25f) : 1 - Mathf.Clamp01((t - 0.58f) / 0.42f)));
                // A streak of light behind the strike.
                bool striking = t >= 0.25f && t < 0.58f;
                var mid = Vector2.Lerp(start, attacker.anchoredPosition, 0.5f);
                streak.rectTransform.anchoredPosition = mid;
                streak.rectTransform.sizeDelta = new Vector2(Vector2.Distance(start, attacker.anchoredPosition) + 60, 26);
                streak.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                streak.color = WithAlpha(Color.white, striking ? 0.7f : Mathf.Max(0, streak.color.a - 0.08f));
                if (!hit && t >= 0.5f)
                {
                    hit = true;
                    Impact(Vector2.Lerp(start, target, 0.9f), power);
                    Started?.Invoke("impact");
                }
            }, () =>
            {
                UnityEngine.Object.Destroy(streak.gameObject);
                if (attacker != null) attacker.localRotation = baseRotation;
            });
            return duration + lead;
        }

        // ---- Life points -----------------------------------------------------------------------------

        /// <summary>
        /// A hit: its number is born big on the player's plate and settles into the plate's change chip
        /// (<see cref="BoardView.StartHit"/>, JAK-94 item 2). At contact (JAK-98) a Damage stops the board for its hit-stop, the
        /// waiting strike returns after it, and the hit's flash and shake start; a lethal one plays the final blow (3.6).
        /// </summary>
        private float LifePoints(DuelEvent e, float delay, bool inBattle = false, bool lethal = false)
        {
            if (e.Amount <= 0) return 0;
            var duration = 1.0f * Tempo;
            Started?.Invoke("damage");
            Sound(delay, e.Kind == DuelEventKind.Recover ? "recover" : e.Kind == DuelEventKind.Cost ? "cost" : e.Amount >= 2000 ? "damage_big" : "damage");
            // The final blow (JAK-23): the plate holds its still state off until the hit lands, then breaks at contact.
            int seat = e.Player;
            if (lethal) _board.ArmFinalBlow(seat);

            int player = e.Player, amount = e.Amount;
            var kind = e.Kind;
            bool damage = kind == DuelEventKind.Damage;
            var look = FinalBlowTiming.LookNow();
            float scale = FinalBlowTiming.Scale(Tempo);
            float stop = damage ? StopSeconds(amount, lethal) : 0;
            int turn = _board.Turn;
            // H x s (`hefixedblow`: a check's mutant keeps the old max(1.4 x T, 0.6)).
            float hold = !lethal ? 0
                : BoardView.DebugStage1Mutant == "hefixedblow" ? Mathf.Max(1.4f * Tempo, 0.6f)
                : HitTiming.FinalHold(amount, turn, look) * scale;
            float tail = HitTiming.BannerTail * Tempo;
            float contactAt = Time.unscaledTime + delay;
            bool returnStrike = damage && _strikeAwaitsDamage;
            if (returnStrike) _strikeAwaitsDamage = false;
            // The strike this Damage belongs to when its attack is in this same batch (Play), and the hit's identity for the
            // flash limiter: the strike whose impact glow it follows, else the event itself (3.4).
            var batchStrike = damage ? _batchStrike : null;
            if (damage) _batchStrike = null;
            object hitToken = batchStrike ?? (damage ? _damageToken : null) ?? (object)e;
            if (damage) _damageToken = null;
            // In this batch after an attack: battle damage. Otherwise StartHit takes the reason the board gives (an attack's
            // damage comes in the batch after its attack, the board still in the battle).
            var why = damage && inBattle ? LpChange.Battle : LpChange.None;
            if (lethal) FinalBlowHoldEndsAt = contactAt + stop + hold + tail;

            // Contact: the stop, the strike's return after it, the hit's own flash and shake (none of them frozen).
            void Contact()
            {
                if (!damage) return;
                float now = Time.unscaledTime;
                if (stop > 0)
                {
                    Freeze(contactAt, now, stop);
                    Keep(_hitStops, (now, stop, amount));
                }
                if (batchStrike != null)
                {
                    // Its impact may run later on this same frame (Tick's order): then the impact starts the return.
                    batchStrike.ContactAt = now;
                    batchStrike.StopLength = stop;
                    if (batchStrike.Impacted) StrikeReturn(batchStrike, stop);
                }
                else if (returnStrike && _strike != null) StrikeReturn(_strike, stop);
                if (lethal) Flash(0, Color.white, 0.4f * hold, look == DefeatLook.Gentle ? Mathf.Min(HitTiming.FlashGentleMax, HitTiming.FinalFlash) : HitTiming.FinalFlash, "final");
                else if (player == _board.HumanSeat || amount >= 2000)
                    Flash(0, B.DamageFlash, 0.5f * Tempo, BoardView.DebugStage1Mutant == "heflashfixed" ? 0.45f : HitTiming.FlashAlpha(amount, look), "board");
                HitShake(amount, lethal, look, hold, scale);
            }
            // The stop, flash and shake never keep the number or the final blow's contact from running (FB-11e).
            void SafeContact()
            {
                try { Contact(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
            // The sound stage's hooks, after the hit has landed.
            void Hooks()
            {
                if (!damage) return;
                float now = Time.unscaledTime;
                // (After HitLanded: -fxshots reads this hit's stop from it. `hefxstale`: a check's mutant raises them first, as before.)
                bool stale = BoardView.DebugStage1Mutant == "hefxstale";
                if (!stale) Raise(HitLanded, new HitMoment(player, amount, lethal, why == LpChange.Battle, look, now, stop));
                if (amount < 1000 && !lethal) Started?.Invoke("hit-small");
                if (amount >= 2000 && !lethal) Started?.Invoke("hit-large");
                if (stale) Raise(HitLanded, new HitMoment(player, amount, lethal, why == LpChange.Battle, look, now, stop));
                if (!lethal) return;
                float holdEnd = now + stop + hold + tail;
                FinalBlowHoldEndsAt = holdEnd;
                Raise(FinalBlowPlanned, new FinalBlowPlan(player, amount, turn, look, now, now + stop, now + stop, now + stop + hold, holdEnd));
                AtTime(stop + hold + tail, () => Raise(FinalBlowHoldEnded, player));
            }

            // The final blow's contact: "finalblow-stop" (its moment, 0.12 x s on) before "defeat" (0.45 x s on), so a listener
            // that queues its moments in the order heard (-fxshots) takes them in time order (JAK-192).
            void DefeatStarted()
            {
                // `hestoplate`: a check's mutant raises them in the old order, "defeat" first.
                bool late = BoardView.DebugStage1Mutant == "hestoplate";
                if (late) Started?.Invoke("defeat");
                Started?.Invoke("finalblow-stop");
                if (!late) Started?.Invoke("defeat");
            }

            if (BoardView.DebugStage1Mutant == "twonumbers")
            {
                OldFloater(e, delay, duration);
                AtTime(delay, () => AsHit(hitToken, () =>
                {
                    SafeContact();
                    if (lethal) { _board.FinalBlowContact(seat, Tempo); DefeatStarted(); }
                    Hooks();
                }));
            }
            else
            {
                AtTime(delay, () => AsHit(hitToken, () =>
                {
                    SafeContact();
                    // The final blow's contact runs even if StartHit throws: else the plate would stay Pending, in colour at
                    // 0 LP. A NullReference/MissingReference (the board redrawn underneath it) is dropped here as Run drops a
                    // tween's, also at delay 0, where AtTime runs this inside Play, outside Run's catch; any other exception
                    // goes on after contact. `fbnofinally`: a check's mutant keeps the old order (contact only after StartHit
                    // returns, no catch).
                    if (!lethal || BoardView.DebugStage1Mutant == "fbnofinally")
                    {
                        _board.StartHit(player, kind, amount, why, Tempo);
                        if (lethal)
                        {
                            _board.FinalBlowContact(player, Tempo);
                            DefeatStarted();
                        }
                        Hooks();
                        return;
                    }
                    try { _board.StartHit(player, kind, amount, why, Tempo); }
                    catch (Exception ex) when (ex is MissingReferenceException || ex is NullReferenceException)
                    {
                        if (DebugBadges) Debug.Log($"lethal hit's number dropped: {ex.GetType().Name}: {ex.Message.Split('\n')[0]}\n{ex.StackTrace?.Split('\n').FirstOrDefault()}");
                    }
                    finally
                    {
                        _board.FinalBlowContact(player, Tempo);
                        DefeatStarted();
                    }
                    Hooks();
                }));
            }
            // "FINAL BLOW!" once per defeat: for the lethal hit only (owner decision 4), not every Damage of a batch ending at 0.
            // Its banner starts as the stop ends; the batch holds the stop, the banner and a 0.30 x T tail (3.6).
            // `fbhold`: a check's mutant holds the batch for the whole shatter.
            if (lethal)
                return stop + FinalBlow(delay + stop, hold) + tail
                       + (BoardView.DebugStage1Mutant == "fbhold" ? FinalBlowTiming.End * scale : 0);
            return duration * 0.55f + stop;
        }

        /// <summary>Runs a hit's contact with <paramref name="token"/> as the flash limiter's hit: its flashes share one answer.</summary>
        private static void AsHit(object token, Action act)
        {
            var limiter = FlashLimiter.Shared;
            limiter.Hit = token;
            try { act(); }
            finally { limiter.Hit = null; }
        }

        /// <summary>The hit-stop in seconds (3.1): x T, the lethal one x s. `henostop`: none; `hestoptempo`: not scaled.</summary>
        private float StopSeconds(int amount, bool lethal)
        {
            var mutant = BoardView.DebugStage1Mutant;
            if (mutant == "henostop") return 0;
            float design = HitTiming.Stop(amount, lethal);
            if (mutant == "hestoptempo") return design;
            return design * (lethal ? FinalBlowTiming.Scale(Tempo) : Tempo);
        }

        /// <summary>
        /// The hit's board shake at contact (3.5): Bold 6 px from 2000; the final blow 12 to 22 px (Gentle 10). `heoldshake`: the
        /// old rules (min(18, a / 250) from 1000, none in Gentle). `gentleshake`: Gentle shakes as Bold does.
        /// </summary>
        private void HitShake(int amount, bool lethal, DefeatLook look, float hold, float scale)
        {
            if (BoardView.DebugStage1Mutant == "heoldshake")
            {
                if (amount >= 1000 && !GentleShake) Shake(0, 0.35f * Tempo, Mathf.Min(18, amount / 250f));
                return;
            }
            var shakeLook = look == DefeatLook.Gentle && BoardView.DebugStage1Mutant == "gentleshake" ? DefeatLook.Bold : look;
            float px = HitTiming.Shake(amount, lethal, shakeLook);
            if (px <= 0) return;
            float seconds = !lethal ? 0.35f * Tempo : shakeLook == DefeatLook.Bold ? 0.35f * hold : 0.35f * scale;
            Shake(0, seconds, px);
        }

        /// <summary>Each seat's lethal event index in the batch being played (-1 none).</summary>
        private readonly int[] _lethal = { -1, -1 };

        /// <summary>
        /// The lethal-hit rule (JAK-23): the seat's last LP event of the batch is this Damage and the board ends at 0 LP or less.
        /// `fbanyhit`, `fbcost` and `fbdouble`: a check's mutants (every Damage; a Cost too; every Damage at batch-end LP 0).
        /// </summary>
        private bool Lethal(DuelEvent e, int index)
        {
            if (e.Player is not (0 or 1) || e.Amount <= 0) return false;
            var mutant = BoardView.DebugStage1Mutant;
            if (mutant == "fbanyhit") return e.Kind == DuelEventKind.Damage;
            if (mutant == "fbdouble") return e.Kind == DuelEventKind.Damage && _board.LifePoints(e.Player) <= 0;
            if (e.Kind != DuelEventKind.Damage && !(mutant == "fbcost" && e.Kind == DuelEventKind.Cost)) return false;
            return index == _lethal[e.Player] && _board.LifePoints(e.Player) <= 0;
        }

        /// <summary>FinalBlowTiming.LethalIndex, with `fbcost` (a Cost counts as a lethal hit too).</summary>
        private static int LethalIndex(IReadOnlyList<DuelEvent> events, int seat)
        {
            if (BoardView.DebugStage1Mutant != "fbcost") return FinalBlowTiming.LethalIndex(events, seat);
            for (int i = events.Count - 1; i >= 0; i--)
            {
                var e = events[i];
                if (e.Player != seat || e.Amount <= 0) continue;
                if (e.Kind is DuelEventKind.Damage or DuelEventKind.Cost) return i;
                if (e.Kind == DuelEventKind.Recover) return -1;
            }
            return -1;
        }

        /// <summary>The mid-field floater as it was before JAK-94 (only for the check's `twonumbers` mutant).</summary>
        private void OldFloater(DuelEvent e, float delay, float duration)
        {
            var color = e.Kind == DuelEventKind.Recover ? Ui.Hex("#7CE38B") : e.Kind == DuelEventKind.Cost ? Ui.Hex("#FFB347") : Ui.Hex("#FF4D4D");
            var label = e.Kind == DuelEventKind.Recover ? $"+{e.Amount}" : $"-{e.Amount}";
            var size = e.Kind == DuelEventKind.Damage ? Mathf.RoundToInt(Mathf.Lerp(54, 92, Mathf.Clamp01(e.Amount / 4000f))) : 46;
            var start = BoardView.PlayerSide(e.Player) + new Vector2(0, e.Player == 0 ? 40 : -40);
            var holder = Ui.Placed($"LpChange{e.Player}", _layer, start, new Vector2(500, 120));
            var text = Ui.Text(holder, label, size, color);
            Typography.Strong(text);
            text.gameObject.AddComponent<Outline>().effectDistance = new Vector2(3, -3);
            text.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);
            Animate(delay, duration, t =>
            {
                holder.anchoredPosition = start + new Vector2(0, 60 * EaseOutCubic(t));
                holder.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, EaseOutBack(Mathf.Clamp01(t * 5)));
                text.color = WithAlpha(color, t < 0.6f ? 1 : (1 - t) / 0.4f);
            }, () => UnityEngine.Object.Destroy(holder.gameObject));
        }

        /// <summary>
        /// A stat change's label ("-800 ATK"). With a monster's place (<paramref name="owner"/>, Monster Zone
        /// <paramref name="zone"/>), it sits on that card's picture as drawn on each frame (JAK-192): between the card's name and
        /// its stat line, row <paramref name="stack"/> of <paramref name="rows"/> (counted up from the bottom: ATK over DEF), never
        /// over either, also while the card lunges, holds its hit-stop and comes home; shrunk only where the picture is too
        /// small for it (a sideways card's). It is drawn on the effects' own top layer, so DIRECT ATTACK, the final blow's banner
        /// and FINISHED never cover it. If the card's view goes away while it shows, it stays where it was last drawn and
        /// finishes there. Without a place (a lesson's pointer moved it), it rises from <paramref name="at"/> as before. Every
        /// label drawn is listed for checks (<see cref="DebugFloaters"/>).
        /// </summary>
        public void Floater(Vector2 at, string text, Color color, int owner = -1, int zone = -1, int stack = 0, int rows = 1)
        {
            if (Tempo <= 0) return;
            Started?.Invoke("floater");
            // `heatkname`: a check's mutant puts the label back where it was, over the card's top (its name), left behind at the
            // card's home while the card moves, and under the effects drawn after it.
            bool ride = owner >= 0 && BoardView.DebugStage1Mutant != "heatkname";
            var rt = Ui.Placed("Floater", ride ? Labels() : _layer, at, new Vector2(200, 34));
            var label = Ui.Text(rt, text, TextRole.Subhead, color);
            Typography.Strong(label);
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(2, -2);
            if (ride)
            {
                // On a card's picture (JAK-192): the narrow face, and a near-opaque dark edge so it reads over the impact's
                // white glow and the final blow's flash.
                label.font = Typography.Font(Face.CondensedBold);
                outline.effectColor = new Color(0.02f, 0.03f, 0.06f, 0.95f);
            }
            _floaters.RemoveAll(f => f.label == null);
            if (ride) owner = owner == 1 ? 1 : 0;
            rows = Mathf.Max(1, rows);
            stack = Mathf.Clamp(stack, 0, rows - 1);
            _floaters.Add((label, ride ? owner : -1, zone));
            var corners = new Vector3[4];
            Vector2 last = at;
            float lastScale = 1, lastAngle = 0;
            uint bornOn = 0; // the card it was born on (its code): another card summoned there is not its card
            bool placed = false;
            string mutant = BoardView.DebugStage1Mutant;
            // On the card's picture as drawn now, in the labels layer's units, along the card's face (an attacker leans toward
            // its target; a sideways card's reads along its long side) and never upside down; sized to fit inside the picture (never wider, never taller than its row); where it was last
            // drawn when its card's view is gone or another card stands there.
            void Place()
            {
                if (mutant != "helabelunder" && _labels != null && _labels.GetSiblingIndex() != _layer.childCount - 1) _labels.SetAsLastSibling();
                if (mutant == "helabelhome" && placed) return; // `helabelhome`: a check's mutant leaves it where it was born
                var space = rt.parent as RectTransform ?? _layer;
                var view = _board.ViewAt(owner, Location.MZone, zone);
                var card = view != null ? view.GetComponent<CardView>() : null;
                if (card != null && bornOn == 0 && !placed) bornOn = card.CardCode;
                if (card != null && bornOn != 0 && card.CardCode != bornOn) { view = null; card = null; } // not its card
                if (view != null && card != null && card.PictureFrame() is { } pic)
                {
                    // Along the face (its own up, from screen up), turned half a turn when that reads upside down: upright on
                    // the opponent's cards, along the card's long side on a sideways one (as its name reads), leaning with an
                    // attacker.
                    float angle = Mathf.Atan2(-pic.up.x, pic.up.y) * Mathf.Rad2Deg;
                    float tilt = angle - 180f * Mathf.Round(angle / 180f);
                    // The picture's room along the label's own up and across it (layer units).
                    var halfUp = space.InverseTransformVector(pic.up);
                    var halfAcross = space.InverseTransformVector(pic.right);
                    float roomUp = 2 * halfUp.magnitude, roomAcross = 2 * halfAcross.magnitude, rowH = roomUp / rows;
                    var labelUp = (Vector2)(Quaternion.Euler(0, 0, tilt) * Vector3.up);
                    var centre = (Vector2)space.InverseTransformPoint(pic.centre);
                    last = centre + labelUp * (rowH * (stack + 0.5f) - roomUp / 2);
                    // What the words draw (glyphs and edge, 1 unit spare each side) against the room: the row's height and the
                    // picture's width; never under LabelFloorPx on screen (a long value then spills, HE-18 reports it).
                    var g = GlyphSize(label);
                    float w = g.x + 2 * (2 + 1), h = g.y + 2 * (2 + 1);
                    float fit = Mathf.Min(1, rowH / h, roomAcross / w);
                    float px = label.fontSize * Mathf.Abs(space.lossyScale.y); // the label's size on screen at scale 1
                    float floor = px > 0 ? Mathf.Min(1, LabelFloorPx / px) : 0;
                    lastScale = Mathf.Max(fit, floor);
                    lastAngle = tilt;
                    DebugLabelHow = "on the picture";
                }
                else if (view != null)
                {
                    // A card without a face (face-down): its centre.
                    view.GetWorldCorners(corners);
                    var c = (space.InverseTransformPoint(corners[0]) + space.InverseTransformPoint(corners[2])) / 2;
                    last = new Vector2(c.x, c.y);
                    DebugLabelHow = "on a card without a face";
                }
                else DebugLabelHow = "kept where it was (no view, or not its card)";
                placed = true;
                rt.anchoredPosition = last;
                rt.localScale = Vector3.one * lastScale;
                rt.localRotation = Quaternion.Euler(0, 0, lastAngle);
            }
            if (ride)
            {
                Place();
                Ride(rt, Place);
            }
            Animate(0, 1.3f * Tempo, t =>
            {
                if (ride) Place();
                else rt.anchoredPosition = at + new Vector2(0, 30 + 40 * EaseOutCubic(t));
                label.color = WithAlpha(color, t < 0.7f ? 1 : (1 - t) / 0.3f);
            }, () => UnityEngine.Object.Destroy(rt.gameObject));
        }

        /// <summary>
        /// Riding labels are placed again just before the canvases draw (<see cref="Canvas.willRenderCanvases"/>), after every
        /// tween, the board's redraw and the check's own moves this frame: the card's pose as drawn, not as it stood when the
        /// label's tween ran (an attacker's return moved it after that, and the label lagged it by a frame's step).
        /// </summary>
        /// <summary>A stat label's smallest size on screen, in pixels (JAK-192): it shrinks to fit its card's picture, not below.</summary>
        internal const float LabelFloorPx = 9f;

        /// <summary>A text's glyphs' size in its own units (from the drawn glyphs; its preferred width and 0.8 of its font size
        /// before they are made).</summary>
        private static Vector2 GlyphSize(Text t)
        {
            var verts = t.cachedTextGenerator.verts;
            if (verts.Count == 0) return new Vector2(t.preferredWidth, 0.8f * t.fontSize);
            float unit = 1f / Mathf.Max(0.0001f, t.pixelsPerUnit);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (var v in verts)
            {
                Vector2 p = v.position * unit;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            return max - min;
        }

        /// <summary>For checks: how the latest riding label was placed (diagnostic).</summary>
        public string DebugLabelHow = "";
        private readonly List<(RectTransform rt, Action place)> _riders = new List<(RectTransform, Action)>();
        private bool _ridersHooked;
        private void Ride(RectTransform rt, Action place)
        {
            _riders.Add((rt, place));
            if (_ridersHooked) return;
            _ridersHooked = true;
            Canvas.willRenderCanvases += PlaceRiders;
        }
        private void PlaceRiders()
        {
            _riders.RemoveAll(r => r.rt == null);
            if (_riders.Count == 0 || _layer == null)
            {
                _riders.Clear();
                Canvas.willRenderCanvases -= PlaceRiders;
                _ridersHooked = false;
                return;
            }
            foreach (var r in _riders.ToArray()) r.place();
        }

        /// <summary>The stat labels' layer: the effects layer's last child, kept last while a label shows (drawn over every effect).</summary>
        private RectTransform? _labels;
        private RectTransform Labels()
        {
            if (_labels == null) _labels = Ui.Stretched("Labels", _layer, Vector2.zero, Vector2.one);
            _labels.SetAsLastSibling();
            return _labels;
        }

        private readonly List<(Text label, int owner, int zone)> _floaters = new List<(Text, int, int)>();

        /// <summary>
        /// For checks (HE-18): the stat labels drawn now: their words, glyphs on screen (outline included), alpha, the monster
        /// place they ride (-1 when none), their centre in the effects layer's units, and which of DIRECT ATTACK, the final
        /// blow's banner and FINISHED is drawn over them now (overlapping their glyphs, seen, and later in draw order; "" none),
        /// and what they draw as the quad it is on screen (they turn with a leaning card).
        /// </summary>
        public List<(string text, Rect drawn, float alpha, int owner, int zone, Vector2 at, string under, Vector2[] quad, float px)> DebugFloaters()
        {
            _floaters.RemoveAll(f => f.label == null);
            var centre = DebugCentreWords();
            return _floaters.Select(f =>
            {
                var drawn = BoardView.DrawnRect(f.label);
                var at = (Vector2)_layer.InverseTransformPoint(f.label.rectTransform.TransformPoint(f.label.rectTransform.rect.center));
                var under = string.Join(", ", centre.Where(c => c.drawn.Overlaps(drawn) && DrawnAfter(c.item, f.label.transform)).Select(c => c.what).Distinct());
                float px = f.label.fontSize * Mathf.Abs(f.label.rectTransform.lossyScale.y); // its size on screen
                return (f.label.text, drawn, f.label.color.a, f.owner, f.zone, at, under, BoardView.DrawnQuad(f.label), px);
            }).ToList();
        }

        /// <summary>For checks: the centre's big words and bands drawn now (seen: alpha over 0.05): DIRECT ATTACK, FINISHED and the
        /// final blow's bar and words, with what each draws on screen.</summary>
        public List<(string what, Transform item, Rect drawn)> DebugCentreWords()
        {
            var list = new List<(string, Transform, Rect)>();
            foreach (var t in _layer.GetComponentsInChildren<Text>(false))
            {
                if (t.color.a <= 0.05f || t.cachedTextGenerator.verts.Count == 0) continue;
                if (t.text == "DIRECT ATTACK" || t.text == "FINISHED") list.Add((t.text, t.transform, BoardView.DrawnRect(t)));
            }
            _bannerStrips.RemoveAll(rt => rt == null);
            foreach (var band in _bannerStrips)
            {
                if (!band.gameObject.activeInHierarchy || band.GetComponent<Image>() is not Image bar || bar.color.a <= 0.05f) continue;
                list.Add(("the banner", band, BoardView.ScreenRect(band)));
            }
            return list;
        }

        /// <summary>For checks (HE-10): the final blow's bar alpha (the highest of its bands drawn now; 0 none), FINISHED's alpha
        /// and drawn glyphs (0 and empty when not drawn), and DIRECT ATTACK's alpha (0 when not drawn).</summary>
        public (float bar, float finished, Rect finishedDrawn, float direct) DebugBannerHandOver()
        {
            _bannerStrips.RemoveAll(rt => rt == null);
            float bar = 0;
            foreach (var band in _bannerStrips)
                if (band.gameObject.activeInHierarchy && band.GetComponent<Image>() is Image img) bar = Mathf.Max(bar, img.color.a);
            float finished = 0, direct = 0;
            Rect drawn = default;
            foreach (var t in _layer.GetComponentsInChildren<Text>(false))
            {
                if (t.cachedTextGenerator.verts.Count == 0) continue;
                if (t.text == "DIRECT ATTACK") direct = Mathf.Max(direct, t.color.a);
                if (t.text != "FINISHED" || t.color.a <= finished) continue;
                finished = t.color.a;
                drawn = BoardView.DrawnRect(t);
            }
            return (bar, finished, drawn, direct);
        }

        /// <summary>True when <paramref name="a"/> is drawn after (over) <paramref name="b"/> on their canvas: hierarchy order.</summary>
        private static bool DrawnAfter(Transform a, Transform b)
        {
            static List<int> Path(Transform t)
            {
                var path = new List<int>();
                for (; t != null; t = t.parent) path.Insert(0, t.GetSiblingIndex());
                return path;
            }
            var pa = Path(a);
            var pb = Path(b);
            for (int i = 0; i < Mathf.Min(pa.Count, pb.Count); i++) if (pa[i] != pb[i]) return pa[i] > pb[i];
            return pa.Count > pb.Count;
        }

        // ---- Helpers ---------------------------------------------------------------------------------

        /// <summary>Board display's Hit effects is Gentle (or Reduced motion), for `heoldshake`'s old rules (JAK-96: no hit shake).
        /// The check's mutant `gentleshake` keeps the shake.</summary>
        private static bool GentleShake => BoardDisplay.GentleHits && BoardView.DebugStage1Mutant != "gentleshake";

        /// <summary>For checks: board shakes and screen flashes started since the app began (each counted as it is set going).</summary>
        public int DebugShakes { get; private set; }
        public int DebugFlashes { get; private set; }

        private void Shake(float delay, float duration, float strength)
        {
            if (!FxSettings.Shake) return;
            DebugShakes++;
            Keep(_shakeLog, (Time.unscaledTime + delay, strength, duration));
            Animate(delay, duration, t =>
            {
                var falloff = 1 - t;
                _cards.anchoredPosition = new Vector2(
                    Mathf.PerlinNoise(t * 40, 0.3f) - 0.5f,
                    Mathf.PerlinNoise(0.7f, t * 40) - 0.5f) * 2 * strength * falloff;
            }, () => _cards.anchoredPosition = Vector2.zero);
        }

        // ---- The prized moment ------------------------------------------------------------------------

        /// <summary>
        /// Where cards landed in this batch (by place): when, how long after their own sound the chime waits, and the
        /// spotlight's big card when it was activated.
        /// </summary>
        private readonly Dictionary<(int, uint, int), (float at, float chimeAfter, RectTransform? spotlight)> _landed =
            new Dictionary<(int, uint, int), (float, float, RectTransform?)>();

        /// <summary>For checks: prized moments played this run, and arrivals dropped (fast-forward, the setting off).</summary>
        public int PrizedPlayed { get; private set; }
        public int PrizesFastForwarded { get; private set; }
        public int PrizesOff { get; private set; }

        /// <summary>
        /// At most one prized copy per batch gets its moment, a full one before a glint: a sweep of light across the
        /// card, stars in its rarity's color (seeded by the copy, so it always sparkles the same way), and its chime in
        /// the music's key. It runs alongside the summon and never holds the duel. Reduced motion: a still luster, no
        /// stars; the chime stays.
        /// </summary>
        private void Prize(float batchEnd)
        {
            var arrivals = _board.Arrivals;
            if (arrivals.Count == 0) return;
            if (!FxSettings.PrizedMoments) { PrizesOff++; arrivals.Clear(); return; }
            var pick = arrivals.OrderByDescending(a => CardFoil.PrizeOf(a.look)).First();
            arrivals.Clear();
            _board.Prized.Add(pick.cover);
            PrizedPlayed++;
            var kind = CardFoil.PrizeOf(pick.look);
            bool calm = FxSettings.ReducedMotion;
            var (delay, chimeAfter, spotlight) = _landed.TryGetValue((pick.controller, pick.location, pick.sequence), out var landed)
                ? landed : (0f, 0.25f, null);
            var color = CardFoil.PrizeColor(pick.look.Rarity);
            CardFoil.Prizes[pick.cover] = new CardFoil.PrizeRun
            {
                Start = Time.unscaledTime + delay, Duration = calm ? 0.6f : kind == CardFoil.PrizeKind.Full ? 1.1f : 0.6f,
                Kind = kind, Calm = calm, Color = color,
            };
            Started?.Invoke("prize");

            var rarity = pick.look.Rarity;
            if (kind == CardFoil.PrizeKind.Glint) Sound(delay + chimeAfter, "prize_glint", 0.6f);
            else
            {
                var chime = rarity is Rarity.GhostRare or Rarity.GhostGoldRare ? "prize_ghost"
                    : rarity is Rarity.QuarterCenturySecretRare or Rarity.StarlightRare ? "prize_starlight" : "prize_secret";
                Sound(delay + chimeAfter, chime, 0.85f);
                if (pick.look.Grade >= 10)
                    Sound(delay + chimeAfter + (chime == "prize_ghost" ? 0.31f : chime == "prize_starlight" ? 0.34f : 0.23f), "prize_ping", 0.85f);
            }
            if (kind != CardFoil.PrizeKind.Full || calm) return;

            // The stars: from the card's outline, drifting out, one after another.
            var view = spotlight ?? _board.ViewAt(pick.controller, pick.location, pick.sequence);
            if (view == null) return;
            float scale = spotlight != null ? 2.2f : 1;
            var center = view.anchoredPosition;
            var size = view.sizeDelta * scale;
            bool top = rarity is Rarity.GhostRare or Rarity.QuarterCenturySecretRare or Rarity.StarlightRare;
            int n = top ? (pick.look.Grade >= 10 ? 12 : 8) : 10;
            for (int i = 0; i < n; i++)
            {
                float R(uint salt) => Hash.Mix(pick.look.Seed, 10u + (uint)i, salt) / (float)uint.MaxValue;
                // A point on the card's outline (inset 10%), and the way out from the middle.
                float edge = R(1) * 4;
                var local = edge < 1 ? new Vector2(Mathf.Lerp(-0.4f, 0.4f, edge), 0.4f)
                    : edge < 2 ? new Vector2(0.4f, Mathf.Lerp(0.4f, -0.4f, edge - 1))
                    : edge < 3 ? new Vector2(Mathf.Lerp(0.4f, -0.4f, edge - 2), -0.4f)
                    : new Vector2(-0.4f, Mathf.Lerp(-0.4f, 0.4f, edge - 3));
                var from = center + Vector2.Scale(local, size);
                var outward = local.normalized * Mathf.Lerp(10, 22, R(2)) * scale;
                float peak = view.sizeDelta.y * scale * Mathf.Lerp(0.18f, 0.30f, R(3));
                float spin = Mathf.Lerp(-30, 30, R(4));
                var tint = rarity == Rarity.StarlightRare ? Color.Lerp(Color.HSVToRGB((float)i / n, 0.8f, 1), Color.white, 0.3f)
                    : (rarity is Rarity.GoldSecretRare or Rarity.GhostGoldRare or Rarity.QuarterCenturySecretRare) && i % 3 == 2 ? Color.white : color;
                var star = Sprite("PrizeStar", CardView.Sparkle, from, new Vector2(peak, peak), tint);
                Animate(delay + (float)i / n * 0.45f, 0.55f, t =>
                {
                    star.rectTransform.anchoredPosition = from + outward * EaseOutCubic(t);
                    float grow = t < 0.25f ? EaseOutBack(t / 0.25f) : t > 0.7f ? 1 - (t - 0.7f) / 0.3f : 1;
                    star.rectTransform.localScale = Vector3.one * Mathf.Max(0, grow);
                    star.rectTransform.localRotation = Quaternion.Euler(0, 0, spin * t);
                    star.color = WithAlpha(tint, Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.7f));
                }, () => UnityEngine.Object.Destroy(star.gameObject));
            }
        }

        private RawImage Sprite(string name, Texture2D texture, Vector2 at, Vector2 size, Color color)
        {
            var rt = Ui.Placed(name, _layer, at, size);
            var image = rt.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = WithAlpha(color, 0);
            image.raycastTarget = false;
            return image;
        }

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
        private static float EaseOutCubic(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3);
        private static float EaseInCubic(float t) => Mathf.Pow(Mathf.Clamp01(t), 3);
        private static float EaseOutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c = 1.70158f;
            return 1 + (c + 1) * Mathf.Pow(t - 1, 3) + c * Mathf.Pow(t - 1, 2);
        }

        /// <summary>Soft shapes for effects, drawn once in code (the game ships no image assets).</summary>
        public static class Textures
        {
            private static Texture2D? _glow, _ring, _rays, _spiral, _arrow;
            /// <summary>Three soft spiral arms (Fusion vortex, Xyz galaxy).</summary>
            public static Texture2D Spiral => _spiral ??= Make((x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                var a = Mathf.Atan2(y, x);
                var arms = Mathf.Pow(Mathf.Max(0, Mathf.Cos(a * 3 + r * 9)), 4);
                return arms * Mathf.Clamp01(1 - r) * Mathf.Clamp01(r * 3) * 1.2f;
            });
            /// <summary>A triangle pointing up (Link Arrows).</summary>
            public static Texture2D Arrow => _arrow ??= Make((x, y) =>
                Mathf.Clamp01((Mathf.Min(0.55f - Mathf.Abs(x) - (y + 0.1f) * 0.9f, y + 0.5f)) * 30));
            public static Texture2D Glow => _glow ??= Make((x, y) => Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y)), 2.2f));
            public static Texture2D Ring => _ring ??= Make((x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                return Mathf.Clamp01(1 - Mathf.Abs(r - 0.8f) / 0.08f) * (r < 1 ? 1 : 0);
            });
            public static Texture2D Rays => _rays ??= Make((x, y) =>
            {
                var r = Mathf.Sqrt(x * x + y * y);
                var a = Mathf.Atan2(y, x);
                var spokes = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 6)), 18);
                return spokes * Mathf.Clamp01(1 - r) * Mathf.Clamp01(r * 4);
            });

            private static Texture2D Make(Func<float, float, float> alpha)
            {
                const int size = 128;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var a = alpha((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                return texture;
            }
        }
    }
    /// <summary>A Damage at contact (BoardFx.HitLanded).</summary>
    public readonly struct HitMoment
    {
        public readonly int Seat, Amount;
        public readonly bool Lethal, Battle;
        public readonly DefeatLook Look;
        public readonly float At, Stop;          // unscaled time of contact; the stop in seconds (scaled)
        public HitMoment(int seat, int amount, bool lethal, bool battle, DefeatLook look, float at, float stop)
        {
            Seat = seat; Amount = amount; Lethal = lethal; Battle = battle; Look = look; At = at; Stop = stop;
        }
    }

    /// <summary>The lethal Damage's times at contact (BoardFx.FinalBlowPlanned), all unscaled.</summary>
    public readonly struct FinalBlowPlan
    {
        public readonly int Seat, Damage, Turn;
        public readonly DefeatLook Look;
        public readonly float Contact, StopEnd, BannerStart, BannerEnd, HoldEnd;   // unscaled times
        public FinalBlowPlan(int seat, int damage, int turn, DefeatLook look, float contact, float stopEnd, float bannerStart, float bannerEnd, float holdEnd)
        {
            Seat = seat; Damage = damage; Turn = turn; Look = look;
            Contact = contact; StopEnd = stopEnd; BannerStart = bannerStart; BannerEnd = bannerEnd; HoldEnd = holdEnd;
        }
    }
}

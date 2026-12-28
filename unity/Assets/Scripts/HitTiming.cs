using System.Collections.Generic;
using UnityEngine;
using Ygo.Engine.Presentation;

namespace YgoCampaign.Game
{
    /// <summary>JAK-98's numbers (docs/dev/HIT-EFFECTS-SPEC-2026-12-25.md): seconds at Tempo 1, sizes in plate units.</summary>
    public static class HitTiming
    {
        public const float StopSmall = 0.06f, StopLarge = 0.14f, StopFinal = 0.25f;
        public const int StopSmallAt = 500, StopLargeAt = 3000;
        public const int NumberMin = 44, NumberMax = 84; // JAK-192: capped at 84 (was 110), so the face stays readable
        public const float NumberWidthMax = 330f;
        public const float FlashMin = 0.15f, FlashMax = 0.45f, FlashGentleMax = 0.25f, FinalFlash = 0.45f;
        public const float FlashWindow = 1.0f, FlashGentleGap = 0.4f, FlashSlot = 0.05f;
        public const int FlashesPerWindow = 3;
        public const float ShakeHit = 6f, ShakeFinalMin = 12f, ShakeFinalMax = 22f, ShakeGentleFinal = 10f;
        public const int ShakeHitAt = 2000;
        public const float HoldMin = 1.0f, HoldBoldMax = 1.8f, HoldGentleMax = 1.6f;
        public const float LungeSlow = 0.40f, BannerTail = 0.30f, StrikeWait = 0.30f, StrikeReturn = 0.252f;
        public const float ResultsAfterHold = 0.3f, ResultsLongest = 4.6f;

        /// <summary>sqrt(clamp01((damage - 100) / 3900)).</summary>
        public static float Weight(int damage) => Mathf.Sqrt(Mathf.Clamp01((damage - 100) / 3900f));

        /// <summary>clamp01((turn - 2) / 18).</summary>
        public static float LengthWeight(int turn) => Mathf.Clamp01((turn - 2) / 18f);

        /// <summary>Section 3.1, design seconds: x Tempo when not lethal, x FinalBlowTiming.Scale when lethal.</summary>
        public static float Stop(int damage, bool lethal) =>
            lethal ? StopFinal : StopSmall + (StopLarge - StopSmall) * Mathf.Clamp01((damage - StopSmallAt) / (float)(StopLargeAt - StopSmallAt));

        /// <summary>Section 3.3 (JAK-192): round(44 + 40 x Weight) for Damage; 44 for Cost and Recover.</summary>
        public static int NumberSize(DuelEventKind kind, int amount) =>
            kind == DuelEventKind.Damage ? Mathf.RoundToInt(NumberMin + (NumberMax - NumberMin) * Weight(amount)) : NumberMin;

        /// <summary>Section 3.4: the red board flash's alpha (Gentle capped at 0.25; Reduced 0).</summary>
        public static float FlashAlpha(int damage, DefeatLook look)
        {
            if (look == DefeatLook.Reduced) return 0;
            float a = FlashMin + (FlashMax - FlashMin) * Mathf.Clamp01((damage - 500) / 3500f);
            return look == DefeatLook.Gentle ? Mathf.Min(FlashGentleMax, a) : a;
        }

        /// <summary>Section 3.5: the board shake in px for this Damage (0: none).</summary>
        public static float Shake(int damage, bool lethal, DefeatLook look)
        {
            if (look == DefeatLook.Reduced) return 0;
            if (lethal) return look == DefeatLook.Gentle ? ShakeGentleFinal : ShakeFinalMin + (ShakeFinalMax - ShakeFinalMin) * Weight(damage);
            return look == DefeatLook.Bold && damage >= ShakeHitAt ? ShakeHit : 0;
        }

        /// <summary>Section 3.6: the final blow's hold H in design seconds (x Scale).</summary>
        public static float FinalHold(int damage, int turn, DefeatLook look)
        {
            float k = 0.6f * Weight(damage) + 0.4f * LengthWeight(turn);
            float max = look == DefeatLook.Bold ? HoldBoldMax : HoldGentleMax;
            return HoldMin + (max - HoldMin) * k;
        }

        /// <summary>Section 3.6: the arrow's sums say this attack takes the defender to 0.</summary>
        public static bool PredictLethal(int attack, bool direct, bool defenderFaceUpAttack, int defenderAttack, int defenderLp)
        {
            if (defenderLp <= 0) return false;
            if (direct) return attack >= defenderLp;
            return defenderFaceUpAttack && attack - defenderAttack >= defenderLp;
        }
    }

    /// <summary>One for the board: at most 3 flash slots a second (real time), Gentle never two within 0.4 s.</summary>
    public sealed class FlashLimiter
    {
        public static FlashLimiter Shared { get; } = new FlashLimiter();

        private readonly List<float> _slots = new List<float>();
        private float _last = float.NegativeInfinity;

        /// <summary>
        /// The hit whose flashes are being asked for now (BoardFx sets it around a hit's contact and impact): every flash of one
        /// hit gets the first one's answer, whatever the frame rate (its impact glow, board flash and plate HitGlow are one flash).
        /// </summary>
        public object? Hit { get; set; }

        private object? _hitAsked;
        private bool _hitAnswer;

        /// <summary>True: draw it. A flash within FlashSlot of the last granted slot rides on it (true, no new slot); so
        /// does any later flash of the same <see cref="Hit"/>, which also shares a refusal.</summary>
        public bool TryStart(float now, DefeatLook look)
        {
            if (look == DefeatLook.Reduced) return false; // Reduced motion: no flash at all
            var hit = BoardView.DebugStage1Mutant == "heslowgentle" ? null : Hit; // the mutant: no hit identity, the 0.05 s window only
            if (hit != null && ReferenceEquals(hit, _hitAsked)) return _hitAnswer;
            bool answer = Ask(now, look);
            if (hit != null) { _hitAsked = hit; _hitAnswer = answer; }
            return answer;
        }

        private bool Ask(float now, DefeatLook look)
        {
            if (now - _last <= HitTiming.FlashSlot && now >= _last) return true;
            // `henolimit`: a check's mutant grants every slot.
            if (BoardView.DebugStage1Mutant != "henolimit")
            {
                int recent = 0;
                for (int i = _slots.Count - 1; i >= 0 && now - _slots[i] <= HitTiming.FlashWindow; i--) recent++;
                if (recent >= HitTiming.FlashesPerWindow
                    || (look == DefeatLook.Gentle && now - _last < HitTiming.FlashGentleGap))
                {
                    DebugRefused++;
                    return false;
                }
            }
            _last = now;
            _slots.Add(now);
            if (_slots.Count > 64) _slots.RemoveAt(0);
            return true;
        }

        public void Reset() // checks only
        {
            _slots.Clear();
            _last = float.NegativeInfinity;
            Hit = _hitAsked = null;
            DebugRefused = 0;
        }

        /// <summary>The last 64 granted slots' times.</summary>
        public IReadOnlyList<float> DebugSlots => _slots;
        public int DebugRefused { get; private set; }
    }
}

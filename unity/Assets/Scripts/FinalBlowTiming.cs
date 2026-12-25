using System.Collections.Generic;
using UnityEngine;
using Ygo.Engine.Presentation;

namespace YgoCampaign.Game
{
    /// <summary>Which version of the final blow plays (JAK-23, docs/dev/FINAL-BLOW-SPEC-2026-12-25.md), chosen at contact.</summary>
    public enum DefeatLook { Bold, Gentle, Reduced }

    /// <summary>A plate's defeat state: none, a lethal hit scheduled, the transient running, or the still state.</summary>
    public enum DefeatPhase { None, Pending, Shattering, Still }

    /// <summary>JAK-23's timeline in design seconds from contact (multiply by Scale), and the lethal-hit rule.</summary>
    public static class FinalBlowTiming
    {
        public const float CrackStart = 0.045f, CrackPerUnit = 0.00125f, CrackGlow = 4.3f;
        public const float ShockEnd = 0.57f, FlareEnd = 0.50f, LightEnd = 0.51f, HeatEnd = 1.28f;
        public const float SeamFlareStart = 0.05f, SeamFlareEnd = 0.66f;   // (345, 228) to (19, 199)
        public const float HotAlpha = 0.89f, GentleHotAlpha = 0.22f, LightRadius = 161f, LightAlpha = 0.24f;
        public const float GreyStart = 0.32f, GreyEnd = 1.04f;
        public const float TagStart = 0.72f, TagEnd = 0.98f;
        public const float End = 2.05f;
        public const float MinScale = 0.43f;
        /// <summary>The plate unit the hit lands at (fracture.js X, Y).</summary>
        public static readonly Vector2 Impact = new Vector2(288, 176);
        public const float PortraitBrightness = 0.55f, FrameBrightness = 0.73f;
        /// <summary>The big damage number of the lethal hit fades out over these design seconds instead of settling into the chip.</summary>
        public const float NumberFadeStart = 0.70f, NumberFadeEnd = 0.90f;

        public static float Scale(float tempo) => Mathf.Max(tempo, MinScale);

        /// <summary>Reduced when Reduced motion; Gentle when Hit effects is Gentle; else Bold.</summary>
        public static DefeatLook LookNow()
        {
            if (FxSettings.ReducedMotion) return DefeatLook.Reduced;
            return BoardDisplay.GentleHits ? DefeatLook.Gentle : DefeatLook.Bold;
        }

        /// <summary>fracture.js ramp(): smooth step of t from a to b, clamped.</summary>
        public static float Ramp(float a, float b, float t)
        {
            float u = Mathf.Clamp01((t - a) / (b - a));
            return u * u * (3 - 2 * u);
        }

        /// <summary>The index of the last Damage, Cost or Recover event for <paramref name="seat"/> if it is a Damage, else -1.
        /// Events with an Amount of 0 or less are skipped, as the board's LP effects skip them.</summary>
        public static int LethalIndex(IReadOnlyList<DuelEvent> events, int seat)
        {
            for (int i = events.Count - 1; i >= 0; i--)
            {
                var e = events[i];
                if (e.Player != seat || e.Amount <= 0) continue;
                if (e.Kind == DuelEventKind.Damage) return i;
                if (e.Kind == DuelEventKind.Cost || e.Kind == DuelEventKind.Recover) return -1;
            }
            return -1;
        }
    }
}

using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>WCAG 2 contrast (relative luminance), shared by the checks. The project's color space is Gamma, so alpha blends in sRGB first.</summary>
    public static class Contrast
    {
        /// <summary>One sRGB channel in linear light.</summary>
        public static float Linear(float c) => c <= 0.03928f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        /// <summary>Relative luminance, 0 (black) to 1 (white); alpha is ignored.</summary>
        public static float Luminance(Color c) => 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        /// <summary>The contrast ratio of two opaque colors, 1 to 21, in either order.</summary>
        public static float Ratio(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary><paramref name="top"/> laid over an opaque ground by its alpha: what the screen shows.</summary>
        public static Color Over(Color top, Color ground) => new Color(
            top.r * top.a + ground.r * (1 - top.a), top.g * top.a + ground.g * (1 - top.a), top.b * top.a + ground.b * (1 - top.a), 1);
    }
}

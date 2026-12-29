using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>Gus's wax seal, on the results screen and the Found card (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.5, 6).</summary>
    public static class SecretSeal
    {
        /// <summary>Gus's wax seal: a disc, a ring and a "G". Every colour comes from UiTheme.Current. (Stub: an empty box.)</summary>
        public static RectTransform Draw(RectTransform parent, float x, float y, float size)
        {
            var box = Ui.Box(parent, x, y, size, size);
            box.name = "SecretSeal";
            return box;
        }
    }
}

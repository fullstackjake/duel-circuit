using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>Gus's wax seal, on the results screen and the Found card (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.5, 6).</summary>
    public static class SecretSeal
    {
        /// <summary>Gus's wax seal: a disc, a ring and a "G". Every colour comes from UiTheme.Current.</summary>
        public static RectTransform Draw(RectTransform parent, float x, float y, float size)
        {
            var T = CampaignState.SecretColors;
            var box = Ui.Box(parent, x, y, size, size);
            box.name = "SecretSeal";
            // The ring is a disc with a disc of wax on it: 3 px of a 40 px seal, 4 px in from its rim.
            Disc(box, "Wax", size, 0, T.Primary);
            Disc(box, "Ring", size, size * 0.1f, Color.Lerp(T.Primary, T.Scrim, 0.35f));
            Disc(box, "Face", size, size * 0.175f, T.Primary);
            // (Hero: a drawing's letter, sized by the seal, not a text of the type scale.)
            var letter = Ui.Text(Ui.Box(box, 0, 0, size, size), "G", Mathf.RoundToInt(size * 0.5f), Color.Lerp(T.Primary, T.Text, 0.45f));
            letter.name = "Letter";
            letter.verticalOverflow = VerticalWrapMode.Overflow;
            Typography.Hero(Typography.Strong(letter));
            return box;
        }

        private static void Disc(RectTransform box, string name, float size, float inset, Color color)
        {
            var rt = Ui.Box(box, inset, inset, size - 2 * inset, size - 2 * inset);
            rt.name = name;
            var image = Ui.Image(rt, color);
            image.sprite = AlbumMaterials.Disc;
            image.raycastTarget = false;
        }
    }

    /// <summary>The seal's press on the results: 1.4 to 1.0 in 0.18 s from <see cref="Press"/>, on its own clock, so the count-up is no longer for it.</summary>
    public sealed class SealPress : MonoBehaviour
    {
        private const float Length = 0.18f, From = 1.4f;
        private float _start = -1;

        /// <summary>Starts it, once.</summary>
        public void Press()
        {
            if (_start >= 0) return;
            _start = Time.unscaledTime;
            Update();
        }

        private void Update()
        {
            if (_start < 0) return;
            float left = 1 - Mathf.Clamp01((Time.unscaledTime - _start) / Length);
            transform.localScale = Vector3.one * Mathf.Lerp(1, From, left * left); // ease out
            if (left <= 0) enabled = false;
        }
    }
}

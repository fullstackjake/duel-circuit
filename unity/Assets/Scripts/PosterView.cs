using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// A poster as it hangs on your plate or in the Locker: a paper bill, tilted and taped, with a title band over its
    /// card's artwork (cropped from the card picture; without one, the plain card's window: its pattern and glyph). The
    /// lower third stays quiet (a tagline only, left off on the plate, where the name and LP sit).
    /// </summary>
    public static class PosterView
    {
        public static readonly Vector2 Size = new Vector2(240, 320);

        /// <summary>The posters' titles as their bands draw them (upper case), for <see cref="Create"/>'s siblings.</summary>
        public static List<string> BandTitles(IEnumerable<Poster> posters) => posters.Select(p => p.Title.ToUpperInvariant()).ToList();

        /// <summary>Card data for the plain cards' windows (set once at start; posters are built without it).</summary>
        public static ICardDataProvider? Cards { get; set; }

        /// <summary>
        /// Builds the poster at full size, centered at <paramref name="center"/>; scale the result to shrink it.
        /// <paramref name="scale"/>: the scale the caller draws it at (1: full size). Under 1 the title's least size grows to
        /// keep it at the floor at 1080 as drawn (JAK-191), and a title too long for its band at that size is cut in the middle
        /// (JAK-194: <see cref="MiddleCut"/>, "LEGENDARY DUELISTS: … VOLCANO"). <paramref name="siblings"/>: the other titles shown
        /// beside it (the Locker's) as the band draws them (<see cref="BandTitles"/>: one list for the whole Locker), so a cut
        /// never reads like another poster's.
        /// </summary>
        public static RectTransform Create(Transform parent, Poster poster, Vector2 center, float tilt = -3f, bool tagline = true, float scale = 1f,
            IReadOnlyCollection<string>? siblings = null)
        {
            // The least size, in the poster's own units, that draws at the floor once scaled.
            int least = scale < 1f ? Mathf.CeilToInt(UiTheme.Floor / scale - 0.001f) : UiTheme.Floor;
            var root = Ui.Placed("Poster", parent, center, Size);
            root.localRotation = Quaternion.Euler(0, 0, tilt);
            var ink = Ui.Hex(poster.Ink);

            Image(root, "Shadow", new Vector2(5, -7), Size + new Vector2(8, 8), new Color(0, 0, 0, 0.45f));
            // Your posters hang in the Road poster frame you equipped (RoadArt), when you have one on.
            if (Frame?.Invoke() is Texture2D frame)
            {
                var framed = Ui.Placed("RoadFrame", root, Vector2.zero, Size + new Vector2(36, 36)).gameObject.AddComponent<RawImage>();
                framed.texture = frame;
                framed.raycastTarget = false;
            }
            // A faint edge, a little darker than the sheet.
            Image(root, "Edge", Vector2.zero, Size + new Vector2(2, 2), new Color(0.55f, 0.48f, 0.36f, 0.9f));
            Image(root, "Paper", Vector2.zero, Size, Ui.Hex("#EFE6D2"));

            // The title band.
            Image(root, "Band", new Vector2(0, 128), new Vector2(222, 46), ink);
            var title = Ui.Text(Ui.Placed("Title", root, new Vector2(0, 128), new Vector2(210, 42)), poster.Title.ToUpperInvariant(), TextRole.Heading, Ui.Hex("#FBF6EA"));
            Typography.Strong(title);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = least;
            title.resizeTextMaxSize = Mathf.Max(least, UiTheme.Size(TextRole.Heading));
            title.raycastTarget = false;
            if (scale < 1f) MiddleCut.OneLine(title, null, siblings);

            // An ink-only poster (Card 0: the Road's Pilot's Log milestones) has no artwork: its ink band and title only, and
            // a quiet wash of its ink where a picture would be. No card face is asked for.
            if (poster.Card == 0)
            {
                Image(root, "Ink", new Vector2(0, -12), new Vector2(222, 222), new Color(ink.r, ink.g, ink.b, 0.16f));
                Image(root, "InkRule", new Vector2(0, -12), new Vector2(150, 4), new Color(ink.r, ink.g, ink.b, 0.55f));
            }
            else
            {
                // The artwork: the picture's art square, or the middle of a plain card's window (its glyph), square.
                var window = Ui.Placed("Art", root, new Vector2(0, -12), new Vector2(222, 222));
                var raw = window.gameObject.AddComponent<RawImage>();
                raw.raycastTarget = false;
                var art = CardView.Art?.Get(poster.Card);
                // A Standard face (its window has the glyph in the middle) wide enough that the square crop is sharp.
                var texture = art ?? CardFace.PlainOnly(poster.Card, Cards?.Get(poster.Card), CardLayout.Standard,
                    CardFace.PixelWidth(CardLayout.Standard, 222 / (0.29f / CardFace.Aspect)));
                raw.texture = texture;
                CardFace.Tag(raw, poster.Card, new Vector2(200, 292), CardFit.Normal);
                var uv = CardFace.WindowUv(texture);
                if (CardFace.IsPlain(texture))
                {
                    float side = uv.height * texture.height / texture.width; // the window's height, as a width in UV
                    uv = new Rect(uv.center.x - side / 2, uv.y, side, uv.height);
                }
                raw.uvRect = uv;
            }

            if (tagline)
            {
                var line = Ui.Text(Ui.Placed("Tagline", root, new Vector2(0, -142), new Vector2(222, 36)), poster.Tagline, TextRole.Caption, Ui.Hex("#4A4034"));
                Typography.Italic(line);
                line.resizeTextForBestFit = true;
                line.resizeTextMinSize = least;
                line.resizeTextMaxSize = Mathf.Max(least, UiTheme.Size(TextRole.Caption));
                line.raycastTarget = false;
            }

            // Tape over the top corners.
            foreach (var side in new[] { -1, 1 })
            {
                var tape = Image(root, "Tape", new Vector2(side * 104, 154), new Vector2(64, 20), new Color(0.93f, 0.89f, 0.74f, 0.75f)).rectTransform;
                tape.localRotation = Quaternion.Euler(0, 0, side * -32);
            }
            return root;
        }

        /// <summary>The Road's equipped poster frame for your posters (null: none). Set once at start.</summary>
        public static System.Func<Texture2D?>? Frame { get; set; }

        private static Image Image(RectTransform parent, string name, Vector2 center, Vector2 size, Color color)
        {
            var image = Ui.Image(Ui.Placed(name, parent, center, size), color);
            image.raycastTarget = false;
            return image;
        }
    }
}

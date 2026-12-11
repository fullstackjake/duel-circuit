using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Action icons drawn in code (no image files): Summon, Special Summon, Set, Activate, Attack and the card positions.
    /// <see cref="Disc"/> puts one on a round button with its label underneath, Master Duel style.
    /// </summary>
    public static class Icons
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>The icon for a verb or position label ("Summon", "Set", "Face-up Defense Position"...).</summary>
        public static Texture2D For(string verb)
        {
            var key = KeyOf(verb);
            if (Cache.TryGetValue(key, out var cached)) return cached;
            return Cache[key] = Make(ShapeOf(key) ?? ((x, y) => Ring(x, y, 0.3f, 0.12f)));
        }

        /// <summary>
        /// False when <paramref name="verb"/> has no shape of its own and would draw the default ring (a misspelt key, a word
        /// no icon knows): the deck editor's bar check (EDITOR-REDESIGN-SPEC 7.1, S1-3) fails on that.
        /// </summary>
        public static bool Known(string verb) => ShapeOf(KeyOf(verb)) != null;

        /// <summary>A key's shape, or null for one with none (the default ring).</summary>
        private static Func<float, float, float>? ShapeOf(string key)
        {
            return key switch
            {
                "summon" => (x, y) => Max(Arrow(x, y + 0.1f, 1), Platform(x, y)),
                "special" => (x, y) => Max(Chevron(x, y - 0.25f), Chevron(x, y + 0.15f), Platform(x, y)),
                "set" => (x, y) => Max(CardOutline(x, y + 0.05f, 0.62f, 0.42f), Ring(x, y + 0.05f, 0.2f, 0.06f)),
                "activate" => (x, y) => Max(Burst(x, y - 0.12f), Platform(x, y)),
                "attack" => Sword,
                "up-attack" => (x, y) => Box(x, y, 0.4f, 0.62f),
                "up-defense" => (x, y) => Box(x, y, 0.62f, 0.4f),
                "down-defense" => (x, y) => Max(CardOutline(x, y, 0.62f, 0.4f), Ring(x, y, 0.18f, 0.06f)),
                "down-attack" => (x, y) => Max(CardOutline(x, y, 0.4f, 0.62f), Ring(x, y, 0.18f, 0.06f)),
                "flip" => (x, y) => Max(CardOutline(x, y, 0.4f, 0.62f), Box(x - 0.2f, y, 0.2f, 0.62f) * 0.8f),
                "star" or "rank" => Star,
                "crown" => Crown,
                "hand" => (x, y) => Max(CardOutline(x - 0.3f, y, 0.3f, 0.45f), CardOutline(x, y + 0.08f, 0.3f, 0.45f), CardOutline(x + 0.3f, y, 0.3f, 0.45f)),
                "search" => (x, y) => Max(Ring(x + 0.15f, y - 0.15f, 0.38f, 0.09f), Edge(Mathf.Abs((x - y) * 0.7071f) - 0.09f) * (x + y < -0.55f && x + y > -1.5f ? 1 : 0)),
                "removal" => (x, y) => Max(Edge(Mathf.Abs((x - y) * 0.7071f) - 0.12f), Edge(Mathf.Abs((x + y) * 0.7071f) - 0.12f)) * (Mathf.Abs(x) < 0.7f && Mathf.Abs(y) < 0.7f ? 1 : 0),
                "negate" => (x, y) => Max(Ring(x, y, 0.62f, 0.1f), Edge(Mathf.Abs((x + y) * 0.7071f) - 0.1f) * (x * x + y * y < 0.4f ? 1 : 0)),
                "lock" => Lock,
                // Cancel: a thin X. View: an eye (an almond outline and a pupil).
                "cancel" => (x, y) => Max(Edge(Mathf.Abs((x - y) * 0.7071f) - 0.07f), Edge(Mathf.Abs((x + y) * 0.7071f) - 0.07f)) * (Mathf.Abs(x) < 0.5f && Mathf.Abs(y) < 0.5f ? 1 : 0),
                // A bold chevron (the attack arrow's links), pointing up.
                "chevron" => (x, y) => Edge(Mathf.Abs(y - (0.3f - Mathf.Abs(x) * 0.85f)) - 0.17f) * (Mathf.Abs(x) < 0.7f ? 1 : 0),
                // The phases: Draw (a card with an arrow down), Standby (an hourglass), Main (two cards), End (an exit).
                "draw" => (x, y) => Max(CardOutline(x - 0.18f, y + 0.12f, 0.36f, 0.5f), Arrow(-x + 0.42f, -(y + 0.1f), 0.6f) * (x > 0.1f ? 1 : 0)),
                "standby" => (x, y) => Max(Edge(Mathf.Abs(x) - 0.55f * Mathf.Abs(y) - 0.06f) * (Mathf.Abs(y) < 0.62f ? 1 : 0), Box(x, y - 0.66f, 0.5f, 0.06f), Box(x, y + 0.66f, 0.5f, 0.06f)),
                "main" => (x, y) => Max(CardOutline(x - 0.2f, y - 0.05f, 0.34f, 0.5f), CardOutline(x + 0.2f, y + 0.05f, 0.34f, 0.5f)),
                "end" => (x, y) => Max(CardOutline(x - 0.2f, y, 0.36f, 0.56f) * (x < 0.05f ? 1 : 0), Box(x + 0.2f, y, 0.38f, 0.08f), Edge(Mathf.Max(Mathf.Abs(y) - (0.62f - x) * 0.9f, 0.3f - x)) * (x < 0.68f ? 1 : 0)),
                "view" => (x, y) => Max(Ring(x, y * 1.9f, 0.62f, 0.09f), Edge(Mathf.Sqrt(x * x + y * y) - 0.2f)),
                // Details: an "i" in a ring.
                "details" => (x, y) => Max(Ring(x, y, 0.62f, 0.09f), Edge(Mathf.Sqrt(x * x + (y - 0.3f) * (y - 0.3f)) - 0.1f), Box(x, y + 0.14f, 0.08f, 0.24f)),
                // A gear: a ring with eight teeth.
                "gear" => (x, y) => Max(Ring(x, y, 0.42f, 0.13f),
                    Mathf.Cos(Mathf.Atan2(y, x) * 8) > 0.35f ? Edge(Mathf.Abs(Mathf.Sqrt(x * x + y * y) - 0.62f) - 0.14f) : 0),
                // A play triangle pointing right: the "you can act on this" mark.
                "play" => (x, y) => Edge(Mathf.Max(-0.5f - x, Mathf.Abs(y) * 1.3f + x - 0.5f)),
                "shield" => Shield,
                // LP changes: a coin (a cost paid) and a heart (LP gained).
                "coin" => (x, y) => Max(Ring(x, y, 0.58f, 0.1f), Box(x, y, 0.08f, 0.3f), Box(x, y, 0.22f, 0.07f)),
                "heart" => (x, y) => Edge(Mathf.Min(Mathf.Min(Mathf.Sqrt((x + 0.28f) * (x + 0.28f) + (y + 0.2f) * (y + 0.2f)) - 0.33f,
                    Mathf.Sqrt((x - 0.28f) * (x - 0.28f) + (y + 0.2f) * (y + 0.2f)) - 0.33f), Mathf.Abs(x) + (y + 0.05f) * 0.95f - 0.62f + Mathf.Max(0, -y - 0.05f) * 2)),
                // Menu: three bars. History: a clock.
                "menu" => (x, y) => Max(Box(x, y - 0.42f, 0.62f, 0.08f), Box(x, y, 0.62f, 0.08f), Box(x, y + 0.42f, 0.62f, 0.08f)),
                "history" => (x, y) => Max(Ring(x, y, 0.62f, 0.09f), Box(x, y + 0.2f, 0.07f, 0.28f), Box(x + 0.17f, y, 0.24f, 0.07f)),
                "link" => (x, y) => Max(CardOutline(x, y, 0.62f, 0.62f), Edge(Mathf.Abs(x - y) * 0.7071f - 0.08f) * Box(x, y, 0.5f, 0.5f)),
                // Empty zones and piles (Link Evolution's marks). Field Zone: two peaks and a sun. Extra Monster Zone /
                // Extra Deck: a hexagon around a dot. GY: a grave cross. Banished: a card with an X through it.
                "zone-field" => (x, y) => Max(Edge(Mathf.Max(y - (0.36f - Mathf.Abs(x + 0.22f) * 1.2f), -0.42f - y)),
                    Edge(Mathf.Max(y - (0.1f - Mathf.Abs(x - 0.36f) * 1.2f), -0.42f - y)), Ring(x - 0.42f, y - 0.42f, 0.12f, 0.05f)),
                "zone-extra" => (x, y) => Max(Edge(Mathf.Abs(Mathf.Max(Mathf.Abs(x) * 0.866f + Mathf.Abs(y) * 0.5f, Mathf.Abs(y)) - 0.55f) - 0.06f),
                    Edge(Mathf.Sqrt(x * x + y * y) - 0.14f)),
                "zone-gy" => (x, y) => Max(Box(x, y - 0.08f, 0.09f, 0.62f), Box(x, y + 0.2f, 0.36f, 0.09f)),
                "zone-banish" => (x, y) => Max(CardOutline(x, y, 0.42f, 0.58f),
                    Max(Edge(Mathf.Abs((x - y * 0.72f) * 0.8f) - 0.06f), Edge(Mathf.Abs((x + y * 0.72f) * 0.8f) - 0.06f)) * Box(x, y, 0.3f, 0.45f)),
                "zone-deck" => (x, y) => Max(CardOutline(x - 0.1f, y - 0.08f, 0.36f, 0.5f), CardOutline(x + 0.1f, y + 0.08f, 0.36f, 0.5f)),
                // The plain card's glyphs (docs/dev/PLAIN-CARDS-SPEC-2026-11-20.md): the attributes and the Spell and Trap marks,
                // our own shapes (no symbol or letter in a ring).
                "attr-light" => AttrLight,
                "attr-dark" => (x, y) => Mathf.Clamp01(Edge(Mathf.Sqrt(x * x + y * y) - 0.66f) - Edge(Mathf.Sqrt((x - 0.34f) * (x - 0.34f) + (y - 0.1f) * (y - 0.1f)) - 0.54f)),
                "attr-fire" => (x, y) => Max(Tongue(x, y, 0, -0.42f, 0.36f, 1.2f, 0.08f), Tongue(x, y, -0.4f, -0.5f, 0.24f, 0.72f, -0.18f), Tongue(x, y, 0.4f, -0.5f, 0.24f, 0.8f, 0.18f)),
                "attr-water" => (x, y) => Max(Wave(x, y - 0.24f), Wave(x, y + 0.26f)),
                "attr-earth" => (x, y) => Max(Edge(Mathf.Max(-0.55f - y, y - (0.62f - Mathf.Abs(x + 0.22f) * 1.55f))),
                    Edge(Mathf.Max(-0.55f - y, y - (0.12f - Mathf.Abs(x - 0.36f) * 1.4f)))),
                "attr-wind" => (x, y) => Max(Swoosh(x, y - 0.4f, -0.55f, 0.45f), Swoosh(x, y, -0.7f, 0.68f), Swoosh(x, y + 0.4f, -0.4f, 0.2f)),
                "attr-divine" => (x, y) => Max(Ring(x, y, 0.74f, 0.05f), Edge((Mathf.Abs(x) / 0.36f + Mathf.Abs(y) / 0.54f - 1) * 0.3f)),
                "kind-spell" => KindSpell,
                "kind-trap" => (x, y) => Max(CardOutline(x, y, 0.6f, 0.6f),
                    Max(Edge(Mathf.Abs((x - y) * 0.7071f - 0.2f) - 0.075f), Edge(Mathf.Abs((x - y) * 0.7071f + 0.2f) - 0.075f)) * Box(x, y, 0.52f, 0.52f)),
                // The deck editor's bar (EDITOR-REDESIGN-SPEC 3.7): our own shapes, no glyph from another product.
                // Bold: strokes 0.26 wide (about 2.5 px at 15 px on screen), filled heads, few parts, so each reads at 1280x720.
                "bar-save" => Check,
                "bar-new" => (x, y) => Max(Box(x, y, 0.72f, 0.14f), Box(x, y, 0.14f, 0.72f)),
                // Two cards: the back one an outline (only where the front one isn't), the front one solid.
                "bar-decks" => (x, y) => Max(Outline(x - 0.2f, y - 0.18f, 0.42f, 0.58f, 0.14f) * (1 - Box(x + 0.16f, y + 0.14f, 0.54f, 0.7f)),
                    Box(x + 0.16f, y + 0.14f, 0.42f, 0.58f)),
                // Two squares, the back one up-left behind the front one.
                "bar-copy" => (x, y) => Max(Outline(x + 0.2f, y - 0.2f, 0.48f, 0.48f, 0.14f) * (1 - Box(x - 0.18f, y + 0.18f, 0.6f, 0.6f)),
                    Outline(x - 0.18f, y + 0.18f, 0.48f, 0.48f, 0.14f)),
                "bar-undo" => Undo,
                "bar-redo" => (x, y) => Undo(-x, y),
                // Three bars, left-aligned, longest on top.
                "bar-sort" => (x, y) => Max(Box(x + 0.72f - 0.72f, y - 0.52f, 0.72f, 0.13f), Box(x + 0.72f - 0.5f, y, 0.5f, 0.13f), Box(x + 0.72f - 0.28f, y + 0.52f, 0.28f, 0.13f)),
                // A book: an outline with a solid spine on the left and a title bar near the top.
                "bar-recipe" => (x, y) => Max(Outline(x, y, 0.58f, 0.74f, 0.13f), Box(x + 0.4f, y, 0.16f, 0.74f), Box(x - 0.1f, y - 0.3f, 0.26f, 0.1f)),
                // A wand with a four-point sparkle at its tip.
                "bar-build" => (x, y) => Max(Seg(x, y, -0.72f, -0.72f, 0.12f, 0.12f, 0.14f),
                    Tri(x, y, 0.48f, 0.9f, 0.38f, 0.48f, 0.58f, 0.48f), Tri(x, y, 0.48f, 0.06f, 0.38f, 0.48f, 0.58f, 0.48f),
                    Tri(x, y, 0.06f, 0.48f, 0.48f, 0.38f, 0.48f, 0.58f), Tri(x, y, 0.9f, 0.48f, 0.48f, 0.38f, 0.48f, 0.58f)),
                // A check in a ring.
                "bar-autofix" => (x, y) => Max(Ring(x, y, 0.72f, 0.12f), Seg(x, y, -0.34f, 0.0f, -0.08f, -0.28f, 0.12f), Seg(x, y, -0.08f, -0.28f, 0.36f, 0.26f, 0.12f)),
                // Import / Export: an arrow up (left) and an arrow down (right), each a shaft and a solid head.
                "bar-files" => (x, y) => Max(Seg(x, y, -0.4f, -0.72f, -0.4f, 0.1f, 0.13f), Tri(x, y, -0.4f, 0.8f, -0.78f, 0.12f, -0.02f, 0.12f),
                    Seg(x, y, 0.4f, 0.72f, 0.4f, -0.1f, 0.13f), Tri(x, y, 0.4f, -0.8f, 0.02f, -0.12f, 0.78f, -0.12f)),
                // Back: an arrow pointing left.
                "bar-back" => (x, y) => Max(Seg(x, y, 0.75f, 0, -0.3f, 0, 0.14f), Tri(x, y, -0.8f, 0, -0.22f, 0.52f, -0.22f, -0.52f)),
                _ => null,
            };
        }

        private static string KeyOf(string verb)
        {
            var v = verb.ToLowerInvariant();
            if (v is "star" or "rank" or "shield" or "link" or "crown" or "lock" or "hand" or "search" or "removal" or "negate" or "play" or "gear" or "menu" or "history" or "coin" or "heart"
                or "cancel" or "view" or "details" or "chevron" or "draw" or "standby" or "end") return v;
            if (v.StartsWith("zone-")) return v; // the empty-zone and pile marks
            if (v.StartsWith("bar-")) return v; // the deck editor's bar
            if (v.StartsWith("attr-") || v.StartsWith("kind-")) return v; // the plain card's glyphs
            if (v.StartsWith("main")) return "main";
            if (v == "battle") return "attack";
            if (v.Contains("face-up attack") || v == "to attack") return "up-attack";
            if (v.Contains("face-up defense") || v == "to defense") return "up-defense";
            if (v.Contains("face-down defense")) return "down-defense";
            if (v.Contains("face-down attack")) return "down-attack";
            if (v.Contains("flip")) return "flip";
            if (v.Contains("special")) return "special";
            if (v.Contains("summon")) return "summon";
            if (v == "set" || v.StartsWith("set ")) return "set";
            if (v.Contains("attack")) return "attack";
            if (v.Contains("activate") || v.StartsWith("effect")) return "activate";
            return "other";
        }

        /// <summary>
        /// A round icon button with its label underneath (e.g. "Summon" over a hand card). The disc glows gold for the
        /// main choice. Returns the disc.
        /// </summary>
        public static RectTransform Disc(Transform parent, Vector2 center, string label, Action onClick, float size = 92, bool primary = false)
        {
            var disc = Ui.Placed($"Disc {label}", parent, center, new Vector2(size, size));
            // What's drawn grows on hover (a child of its own); what's clicked doesn't: the hit area never moves or grows.
            var visual = Ui.Stretched("Visual", disc, Vector2.zero, Vector2.one);
            var glow = Ui.Placed("Glow", visual, Vector2.zero, new Vector2(size * 1.5f, size * 1.5f)).gameObject.AddComponent<RawImage>();
            glow.texture = BoardFx.Textures.Glow;
            glow.color = primary ? new Color(1f, 0.85f, 0.3f, 0.45f) : new Color(0.3f, 0.6f, 1f, 0.35f);
            glow.raycastTarget = false;
            var face = Ui.Placed("Face", visual, Vector2.zero, new Vector2(size * 0.86f, size * 0.86f)).gameObject.AddComponent<RawImage>();
            face.texture = Round;
            face.color = primary ? Ui.Hex("#2C5FB0") : Ui.Hex("#1A2E57");
            face.raycastTarget = false;
            var ring = Ui.Placed("Ring", visual, Vector2.zero, new Vector2(size * 1.08f, size * 1.08f)).gameObject.AddComponent<RawImage>();
            ring.texture = BoardFx.Textures.Ring;
            ring.color = primary ? Ui.Hex("#FFD24A") : Ui.Hex("#6FB6FF");
            ring.raycastTarget = false;
            var icon = Ui.Placed("Icon", visual, Vector2.zero, new Vector2(size * 0.62f, size * 0.62f)).gameObject.AddComponent<RawImage>();
            icon.texture = For(label);
            icon.raycastTarget = false;
            var text = Ui.Text(Ui.Placed("Label", disc, new Vector2(0, -size / 2 - 16), new Vector2(size + 90, 30)), label, TextRole.Body, Color.white);
            Typography.Strong(text);
            text.raycastTarget = false;
            var shadow = text.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0, 0, 0, 0.9f);
            shadow.effectDistance = new Vector2(2, -2);
            // The hit area: the disc's face at rest, clear (the face above draws it).
            var fill = Ui.Placed("Fill", disc, Vector2.zero, new Vector2(size * 0.86f, size * 0.86f)).gameObject.AddComponent<RawImage>();
            fill.color = new Color(0, 0, 0, 0);
            fill.canvasRenderer.cullTransparentMesh = true;
            Ui.Clickable(fill.rectTransform, () => { Sounds.Play("click"); onClick(); },
                hover: () => visual.localScale = Vector3.one * 1.08f);
            fill.gameObject.AddComponent<HoverShrink>().Target = visual; // the hit area hears the pointer; the visual shrinks
            return disc;
        }

        /// <summary>
        /// Puts a hovered disc back to its size once the pointer leaves it, over about 100 ms (UiTheme.HoverOut, as every
        /// hover fades out; it used to ease back over half a second, even while still hovered).
        /// </summary>
        private sealed class HoverShrink : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            private bool _inside;
            /// <summary>What grows and shrinks (the disc's visual), not the hit area this sits on.</summary>
            public Transform? Target;

            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => _inside = true;
            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => _inside = false;

            private void Update()
            {
                var t = Target != null ? Target : transform;
                float x = t.localScale.x;
                if (_inside || x <= 1.0001f) return;
                // From 1.08 back to 1 in HoverOut, at a steady rate.
                t.localScale = Vector3.one * Mathf.MoveTowards(x, 1, 0.08f * Time.unscaledDeltaTime / UiTheme.HoverOut);
            }
        }

        private static Texture2D? _round;
        /// <summary>A solid round disc.</summary>
        public static Texture2D Round => _round ??= Make((x, y) => Mathf.Clamp01((1 - Mathf.Sqrt(x * x + y * y)) * 40));

        // ------------------------------------------------------------------ Shapes (x, y in -1..1, y up; 1 = filled)

        private static float Max(params float[] v) { float m = 0; foreach (var f in v) m = Mathf.Max(m, f); return m; }
        private static float Edge(float d) => Mathf.Clamp01(0.5f - d * 48); // anti-aliased inside test for a signed distance

        private static float Box(float x, float y, float hw, float hh) => Edge(Mathf.Max(Mathf.Abs(x) - hw, Mathf.Abs(y) - hh));
        private static float CardOutline(float x, float y, float hw, float hh) =>
            Mathf.Clamp01(Box(x, y, hw, hh) - Box(x, y, hw - 0.1f, hh - 0.1f));
        private static float Ring(float x, float y, float r, float w) => Edge(Mathf.Abs(Mathf.Sqrt(x * x + y * y) - r) - w);
        private static float Platform(float x, float y) => Box(x, y + 0.72f, 0.7f, 0.08f);

        private static float Arrow(float x, float y, float scale)
        {
            // A triangle head (apex at the top) on a stem.
            float head = Edge(Mathf.Max(0.12f - y, Mathf.Abs(x) - (0.78f - y) * 0.8f));
            float stem = Box(x, y + 0.12f, 0.15f, 0.26f);
            return Max(head, stem);
        }

        /// <summary>Inside a stroke of half-width <paramref name="w"/> along the segment a-b (round ends).</summary>
        private static float Seg(float x, float y, float ax, float ay, float bx, float by, float w)
        {
            float dx = bx - ax, dy = by - ay, px = x - ax, py = y - ay;
            float len = dx * dx + dy * dy;
            float t = len > 0 ? Mathf.Clamp01((px * dx + py * dy) / len) : 0;
            float ex = px - dx * t, ey = py - dy * t;
            return Edge(Mathf.Sqrt(ex * ex + ey * ey) - w);
        }

        /// <summary>A bold check mark (Save).</summary>
        private static float Check(float x, float y) =>
            Max(Seg(x, y, -0.66f, 0.02f, -0.2f, -0.46f, 0.15f), Seg(x, y, -0.2f, -0.46f, 0.7f, 0.5f, 0.15f));

        /// <summary>Undo: a hook, a shaft along the top turning down and back along the bottom on the right, a solid head pointing left at the top.</summary>
        private static float Undo(float x, float y)
        {
            float turn = Ring(x - 0.28f, y + 0.08f, 0.38f, 0.13f) * (x >= 0.28f ? 1 : 0);
            return Max(Seg(x, y, -0.3f, 0.3f, 0.28f, 0.3f, 0.13f), turn, Seg(x, y, 0.28f, -0.46f, -0.5f, -0.46f, 0.13f),
                Tri(x, y, -0.8f, 0.3f, -0.26f, 0.72f, -0.26f, -0.12f));
        }

        /// <summary>A card or square outline <paramref name="t"/> thick.</summary>
        private static float Outline(float x, float y, float hw, float hh, float t) => Mathf.Clamp01(Box(x, y, hw, hh) - Box(x, y, hw - t, hh - t));

        /// <summary>Inside the triangle a-b-c (either winding), anti-aliased on its edges.</summary>
        private static float Tri(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
            float s = area >= 0 ? 1 : -1;
            float E(float px, float py, float qx, float qy)
            {
                float ex = qx - px, ey = qy - py, len = Mathf.Sqrt(ex * ex + ey * ey);
                return len <= 0 ? 0 : -s * (ex * (y - py) - ey * (x - px)) / len; // signed distance: inside negative
            }
            return Edge(Mathf.Max(E(ax, ay, bx, by), Mathf.Max(E(bx, by, cx, cy), E(cx, cy, ax, ay))));
        }

        /// <summary>
        /// The deck editor bar's icons (EDITOR-REDESIGN-SPEC 3.7): the bold shapes above, and bold stand-ins for the shared "hand" and
        /// "cancel" (whose thin lines blur at 15 px), mipmapped so they shrink to the bar's size without dropping strokes.
        /// </summary>
        public static Texture2D ForBar(string verb)
        {
            var key = KeyOf(verb);
            if (BarCache.TryGetValue(key, out var cached)) return cached;
            Func<float, float, float>? shape = key switch
            {
                // Three cards fanned, the middle one in front, a gap cut round it.
                "hand" => (x, y) => Max(Box(x + 0.5f, y + 0.08f, 0.26f, 0.5f) * (1 - Box(x, y - 0.08f, 0.38f, 0.64f)),
                    Box(x - 0.5f, y + 0.08f, 0.26f, 0.5f) * (1 - Box(x, y - 0.08f, 0.38f, 0.64f)), Box(x, y - 0.08f, 0.26f, 0.5f)),
                "cancel" => (x, y) => Max(Seg(x, y, -0.56f, -0.56f, 0.56f, 0.56f, 0.14f), Seg(x, y, -0.56f, 0.56f, 0.56f, -0.56f, 0.14f)),
                _ => ShapeOf(key),
            };
            return BarCache[key] = Make(shape ?? ((x, y) => Ring(x, y, 0.3f, 0.12f)), mips: true);
        }

        private static readonly Dictionary<string, Texture2D> BarCache = new Dictionary<string, Texture2D>();

        private static float Chevron(float x, float y)
        {
            float v = y - (0.35f - Mathf.Abs(x) * 0.9f);
            return Edge(Mathf.Abs(v) - 0.09f) * (Mathf.Abs(x) < 0.55f ? 1 : 0);
        }

        private static float Burst(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
            float spikes = 0.38f + 0.2f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 4)), 3);
            return Edge(r - spikes);
        }

        private static float Star(float x, float y)
        {
            // A five-pointed star (Level, and dark for Rank): the radius runs from a tip to a valley and back.
            float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x) - Mathf.PI / 2;
            float t = Mathf.Repeat(a, 2 * Mathf.PI / 5) / (2 * Mathf.PI / 5);
            float radius = Mathf.Lerp(0.95f, 0.4f, 1 - Mathf.Abs(2 * t - 1));
            return Edge(r - radius);
        }

        private static float Crown(float x, float y)
        {
            // A band with three points, a jewel dot on each.
            float band = Box(x, y + 0.45f, 0.72f, 0.16f);
            float points = 0;
            foreach (var px in new[] { -0.6f, 0f, 0.6f })
                points = Mathf.Max(points, Edge(Mathf.Max(-0.32f - y, Mathf.Abs(x - px) - (0.5f - y) * 0.42f)) * (y < 0.55f ? 1 : 0));
            float jewels = Mathf.Max(Edge(Mathf.Sqrt((x + 0.6f) * (x + 0.6f) + (y - 0.62f) * (y - 0.62f)) - 0.1f),
                Edge(Mathf.Sqrt(x * x + (y - 0.62f) * (y - 0.62f)) - 0.1f), Edge(Mathf.Sqrt((x - 0.6f) * (x - 0.6f) + (y - 0.62f) * (y - 0.62f)) - 0.1f));
            return Max(band, points, jewels);
        }

        private static float Lock(float x, float y)
        {
            // A padlock: body and shackle.
            float body = Box(x, y + 0.25f, 0.5f, 0.4f);
            float r = Mathf.Sqrt(x * x + (y - 0.15f) * (y - 0.15f));
            float shackle = Edge(Mathf.Abs(r - 0.32f) - 0.08f) * (y > 0.15f ? 1 : 0) + Box(Mathf.Abs(x) - 0.32f, y - 0.05f, 0.08f, 0.12f);
            float hole = Edge(Mathf.Sqrt(x * x + (y + 0.2f) * (y + 0.2f)) - 0.09f);
            return Mathf.Clamp01(Max(body, Mathf.Clamp01(shackle)) - hole);
        }

        private static float Shield(float x, float y)
        {
            // A heater shield: straight top, sides curving to a point.
            float width = y > 0.2f ? 0.66f : 0.66f * Mathf.Sqrt(Mathf.Clamp01((y + 0.8f) / 1.0f));
            return Edge(Mathf.Max(Mathf.Abs(x) - width, Mathf.Max(y - 0.7f, -0.8f - y)));
        }

        private static float Sword(float x, float y)
        {
            // Pointing up and to the right: a long blade with a point, a cross-guard, a grip and a pommel.
            float u = (x + y) * 0.7071f, v = (y - x) * 0.7071f;
            float blade = Edge(Mathf.Max(Mathf.Abs(v) - 0.11f, Mathf.Abs(u - 0.18f) - 0.5f));
            float tip = Edge(Mathf.Max(Mathf.Abs(v) - (0.9f - u) * 0.55f, Mathf.Max(0.68f - u, u - 0.9f)));
            float guard = Box(u + 0.38f, v, 0.07f, 0.34f);
            float grip = Box(u + 0.6f, v, 0.16f, 0.07f);
            float pommel = Edge(Mathf.Sqrt((u + 0.82f) * (u + 0.82f) + v * v) - 0.11f);
            return Max(blade, tip, guard, grip, pommel);
        }

        // ---- The plain card's glyphs ----

        private static float AttrLight(float x, float y)
        {
            // A disc with eight short rays.
            float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
            float step = Mathf.PI / 4, near = Mathf.Round(a / step) * step;
            float across = r * Mathf.Abs(Mathf.Sin(a - near));
            float ray = Edge(Mathf.Max(across - 0.075f, Mathf.Max(0.5f - r, r - 0.84f)));
            return Max(Edge(r - 0.34f), ray);
        }

        /// <summary>A flame's tongue: a round foot at (cx, foot) of radius r narrowing to a tip h above it, leaning by lean.</summary>
        private static float Tongue(float x, float y, float cx, float foot, float r, float h, float lean)
        {
            float t = (y - foot) / h;
            float body = t < 0 || t > 1 ? 0 : Edge(Mathf.Abs(x - (cx + lean * t * t)) - r * Mathf.Pow(1 - t, 0.85f));
            return Max(body, Edge(Mathf.Sqrt((x - cx) * (x - cx) + (y - foot) * (y - foot)) - r));
        }

        /// <summary>A wave crest: a stroke along a curve that rises to a crest and falls, across the glyph.</summary>
        private static float Wave(float x, float y)
        {
            if (Mathf.Abs(x) > 0.74f) return 0;
            float curve = 0.16f * Mathf.Sin(x * Mathf.PI * 1.35f + 0.5f);
            return Edge(Mathf.Abs(y - curve) - 0.085f);
        }

        /// <summary>A horizontal stroke from x0 to x1 with round ends and a slight lift toward its right end.</summary>
        private static float Swoosh(float x, float y, float x0, float x1)
        {
            float t = Mathf.Clamp01((x - x0) / (x1 - x0));
            float lift = 0.12f * t * t;
            float cx = Mathf.Clamp(x, x0, x1);
            float dy = y - lift, dx = x - cx;
            return Edge(Mathf.Sqrt(dx * dx + dy * dy) - 0.08f);
        }

        private static float KindSpell(float x, float y)
        {
            // A circle with three arcs fanning out from its upper right.
            float cx = -0.22f, cy = -0.22f;
            float dx = x - cx, dy = y - cy, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
            float fan = a > 0.12f && a < 1.45f ? 1 : 0;
            return Max(Edge(r - 0.34f), fan * Max(Edge(Mathf.Abs(r - 0.56f) - 0.055f), Edge(Mathf.Abs(r - 0.76f) - 0.055f), Edge(Mathf.Abs(r - 0.96f) - 0.055f)));
        }

        private static Texture2D Make(Func<float, float, float> alpha, bool mips = false)
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mips) { wrapMode = TextureWrapMode.Clamp };
            if (mips) texture.filterMode = FilterMode.Trilinear;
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

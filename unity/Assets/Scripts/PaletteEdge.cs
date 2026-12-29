using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>Where a <see cref="PaletteEdge"/> goes, and in which role.</summary>
    public enum EdgeKind
    {
        /// <summary>Round a panel, inside it: <see cref="UiTheme.PanelEdge"/>.</summary>
        Pane,
        /// <summary>Round a button, a well or a track, inside it: <see cref="UiTheme.ControlEdge"/>. Not while its fill is an accent, gold or the picked tab's.</summary>
        Control,
        /// <summary>Along a top bar's bottom: <see cref="UiTheme.PanelEdge"/>.</summary>
        Bar,
    }

    /// <summary>
    /// The 1 px edge a palette needs where its surfaces are nearly the same black (Ink black; docs/dev/PALETTES-DESIGN-2026-12-29.md,
    /// section 1). It adds its quads to the Image's own mesh, so it is no object of its own: clearing a pane's children leaves
    /// it, and it moves no sibling. A palette without edges (Classic: the roles are clear) never makes one; one made in another
    /// palette is switched off, not destroyed: Destroy waits for the frame's end, and would take an edge set again before it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PaletteEdge : BaseMeshEffect
    {
        private UiTheme _theme = UiTheme.MainStreet;
        private EdgeKind _kind;

        /// <summary>For checks: the edge's color as drawn now (clear: not drawn).</summary>
        public Color DebugColor => enabled && Shown() ? Role(_theme, _kind) : Color.clear;
        public EdgeKind Kind => _kind;

        private static Color Role(UiTheme theme, EdgeKind kind) => kind == EdgeKind.Control ? theme.ControlEdge : theme.PanelEdge;

        /// <summary>The edge of <paramref name="theme"/> on a graphic: made, moved to that theme, or (a theme with none) switched off.</summary>
        public static void Set(Graphic graphic, EdgeKind kind, UiTheme theme)
        {
            bool has = graphic.TryGetComponent<PaletteEdge>(out var edge);
            if (Role(theme, kind).a <= 0 || PaletteMutant.Is("edge"))
            {
                if (has) edge.enabled = false; // (it redraws its graphic without it)
                if (has && PaletteMutant.Is("doomed")) Destroy(edge);
                return;
            }
            if (!has) edge = graphic.gameObject.AddComponent<PaletteEdge>();
            edge._theme = theme;
            edge._kind = kind;
            edge.enabled = true;
            graphic.SetVerticesDirty();
        }

        /// <summary>A control says itself by a strong fill (red, a chip, gold, the picked tab): no gray line round that. Read as the fill is now, since screens recolor their buttons.</summary>
        private bool Shown()
        {
            if (_kind != EdgeKind.Control || graphic == null) return true;
            var fill = graphic.color;
            return fill != _theme.TabOn && !UiHover.IsAccent(fill);
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            // (A shaped sprite's outline isn't its rect: no square edge round it.)
            if (!IsActive() || graphic is Image { sprite: not null } || !Shown()) return;
            int n = vh.currentVertCount;
            if (n == 0) return;
            // From the mesh as it stands, not the rect: a pressed button is drawn smaller (HoverMesh).
            var v = new UIVertex();
            vh.PopulateUIVertex(ref v, 0);
            float x0 = v.position.x, x1 = x0, y0 = v.position.y, y1 = y0;
            for (int i = 1; i < n; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                x0 = Mathf.Min(x0, v.position.x); x1 = Mathf.Max(x1, v.position.x);
                y0 = Mathf.Min(y0, v.position.y); y1 = Mathf.Max(y1, v.position.y);
            }
            // Never thinner than a screen pixel (as FrameGraphic): in a 1280x720 window a layout pixel is 2/3 of one.
            var canvas = graphic!.canvas;
            float w = Mathf.Max(1, canvas != null && canvas.scaleFactor > 0 ? 1 / canvas.scaleFactor : 1);
            if (x1 - x0 < 2 * w || y1 - y0 < 2 * w) return;
            var c = Role(_theme, _kind);
            c.a *= graphic.color.a;
            if (_kind == EdgeKind.Bar) { Quad(vh, x0, y0, x1, y0 + w, c); return; }
            Quad(vh, x0, y1 - w, x1, y1, c);
            Quad(vh, x0, y0, x1, y0 + w, c);
            Quad(vh, x0, y0 + w, x0 + w, y1 - w, c);
            Quad(vh, x1 - w, y0 + w, x1, y1 - w, c);
        }

        private static void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color32 c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }
}

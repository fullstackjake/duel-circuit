using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The duel board's colour roles, for each <see cref="Palette"/> (docs/dev/PALETTES-DESIGN-2026-12-29.md, section 3). The
    /// board is the same in both places. Classic holds the literals the board always had, one role per value even where two
    /// are almost equal, so it draws no pixel differently; Ink black folds them into a few.
    ///
    /// A role has no alpha: the call site keeps its own (<c>B.Pane.WithAlpha(0.9f)</c>). Not here: the gameplay colours (blue
    /// you, red them, gold can act), meanings (won, lost, negated), cards, mats, seat frames and effects.
    ///
    /// A graphic that stays up while the palette can change is registered with <see cref="BoardPaint.Paint{T}"/>.
    /// </summary>
    public sealed class BoardTheme
    {
        /// <summary>The board canvas behind the mat (also the camera clear).</summary>
        public Color Ground { get; private set; }
        /// <summary>The side column of the developer / watch layout.</summary>
        public Color Side { get; private set; }
        /// <summary>The top bar of the developer layout.</summary>
        public Color Header { get; private set; }
        /// <summary>Campaign title strip, matchup panel, developer prompt panel.</summary>
        public Color TitleStrip { get; private set; }
        /// <summary>The duel log box.</summary>
        public Color Log { get; private set; }
        /// <summary>The log's lines.</summary>
        public Color LogText { get; private set; }
        /// <summary>Glass panes: chain-prompt chip, hands chip, gear and lesson menus, decision list.</summary>
        public Color Pane { get; private set; }
        /// <summary>Chain panel, effect callouts, recent-strip tip, effect text, attack readout.</summary>
        public Color Callout { get; private set; }
        /// <summary>Card detail backing, history kind badge, toast.</summary>
        public Color Details { get; private set; }
        /// <summary>Second (pinned compare) detail pane, ace cut-in band.</summary>
        public Color Compare { get; private set; }
        /// <summary>Duel history drawer, watch-bar backing.</summary>
        public Color Drawer { get; private set; }
        /// <summary>Skipped-turn recap, hold-to-skip panel.</summary>
        public Color Recap { get; private set; }
        /// <summary>The Change phase panel.</summary>
        public Color PhasePanel { get; private set; }
        /// <summary>Reveal tray, summon form and its wing.</summary>
        public Color Tray { get; private set; }
        /// <summary>A predicted fate's hollow tag.</summary>
        public Color TrayTag { get; private set; }
        /// <summary>KEY MOMENTS panel.</summary>
        public Color Modal { get; private set; }
        /// <summary>Chain rows not resolving.</summary>
        public Color Raised { get; private set; }
        /// <summary>KEY MOMENTS heading row.</summary>
        public Color Heading { get; private set; }
        /// <summary>KEY MOMENTS current row.</summary>
        public Color RowHere { get; private set; }
        /// <summary>History drawer: tile with no card.</summary>
        public Color Thumb { get; private set; }
        /// <summary>Recent strip: tile with no card.</summary>
        public Color StripTile { get; private set; }
        /// <summary>Column count badge, not ready.</summary>
        public Color Badge { get; private set; }
        /// <summary>Number discs: summon form badge, pile badge.</summary>
        public Color Disc { get; private set; }
        /// <summary>The plate behind a disc label.</summary>
        public Color LabelPlate { get; private set; }
        /// <summary>Pin and Details buttons.</summary>
        public Color ChipFill { get; private set; }
        /// <summary>Skip to my turn button.</summary>
        public Color SkipFill { get; private set; }
        /// <summary>Summon form: the picked segment.</summary>
        public Color ControlOn { get; private set; }
        /// <summary>Summon form: segment not picked, chip, disabled Confirm.</summary>
        public Color ControlOff { get; private set; }
        /// <summary>Summon form: chip of a monster left out.</summary>
        public Color ControlFaint { get; private set; }
        /// <summary>Edge of the disabled Confirm.</summary>
        public Color OffEdge { get; private set; }
        /// <summary>The Concede button's fill.</summary>
        public Color Danger { get; private set; }
        /// <summary>The dark disc under the phase words.</summary>
        public Color PhaseCore { get; private set; }
        /// <summary>White words on panes, and the banner headline while undecided.</summary>
        public Color Text { get; private set; }
        /// <summary>The play layout's duel title over the mat.</summary>
        public Color TextTitle { get; private set; }
        /// <summary>Waiting line, gear menu labels.</summary>
        public Color TextWaiting { get; private set; }
        /// <summary>A callout's card text.</summary>
        public Color TextBody { get; private set; }
        /// <summary>Skip recap lines.</summary>
        public Color TextRecap { get; private set; }
        /// <summary>Chip help lines, chain row second line.</summary>
        public Color TextSoft { get; private set; }
        /// <summary>Whose link: chain rows, callouts.</summary>
        public Color TextOwner { get; private set; }
        /// <summary>Full-field dims, result banner and its button row (alpha at the site).</summary>
        public Color Scrim { get; private set; }
        /// <summary>Full-field flash on a hit you take or of 2000+.</summary>
        public Color DamageFlash { get; private set; }
        /// <summary>Red glow on a duelist's plate on a hit.</summary>
        public Color PlateHitFlash { get; private set; }
        /// <summary>Red light behind a portrait just hurt.</summary>
        public Color PlateHurtGlow { get; private set; }
        /// <summary>Red pulse behind a portrait at 1000 LP or less.</summary>
        public Color PlateDangerPulse { get; private set; }
        /// <summary>Teal glow on a duelist's plate on a heal.</summary>
        public Color HealFlash { get; private set; }
        /// <summary>The 1 px edge round a pane that has no coloured edge of its own (<see cref="BoardPaint.Edge{T}"/>). Classic: clear, and no edge is made.</summary>
        public Color PaneEdge { get; private set; }
        /// <summary>The 1 px edge round a control's fill (chips, form segments, the decision list's rows). Classic: clear, no edge.</summary>
        public Color ControlEdge { get; private set; }
        /// <summary>KEY MOMENTS: the 4 px gold bar at the left of the current row. Classic: clear, no bar.</summary>
        public Color RowHereBar { get; private set; }
        /// <summary>What <c>Ui.Button</c> paints (UiTheme.ButtonPlain): read only to put the top bar's buttons right after an alley duel's bar.</summary>
        public Color Button { get; private set; }
        /// <summary>A decision dialog's plain button and the decision list's rows.</summary>
        public Color DialogButton { get; private set; }
        /// <summary>The decision list's small buttons (Prev, Next, Confirm...).</summary>
        public Color DialogSmall { get; private set; }
        /// <summary>"Use which effect?": a tab not picked.</summary>
        public Color DialogTab { get; private set; }
        /// <summary>"Use which effect?": the effect text's ground.</summary>
        public Color DialogBody { get; private set; }
        /// <summary>How opaque a decision dialog's pane is (the one alpha held here: the palettes differ in it).</summary>
        public float DialogAlpha { get; private set; }

        // The turn header pill (Clear, JAK-96): blue your turn, red theirs, the same in every palette (whose turn is a gameplay
        // colour). Two lines round it, a light edge and a dark rim: on any mat one of the two is at least 3:1 (JAK-142: a red
        // edge alone sank into a dark red mat). White words are 4.5:1 or more on both fills, also at the pulse's glint.
        /// <summary>The pill's fill on your turn and the light edge inside it.</summary>
        public static readonly Color PillBlue = Ui.Hex("#1D4F86"), PillBlueEdge = Ui.Hex("#9CCBFF");
        /// <summary>The pill's fill on their turn and the light edge inside it.</summary>
        public static readonly Color PillRed = Ui.Hex("#8E3B3B"), PillRedEdge = Ui.Hex("#FFA8A8");
        /// <summary>The dark rim outside the pill's edge.</summary>
        public static readonly Color PillRim = Ui.Hex("#0E121B");

        /// <summary><see cref="Text"/> as a rich-text colour ("#RRGGBB").</summary>
        public string TextTag => "#" + ColorUtility.ToHtmlStringRGB(Text);

        public static readonly BoardTheme Classic = new BoardTheme
        {
            Ground = Ui.Hex("#14171F"),
            Side = Ui.Hex("#1B1F2A"),
            Header = Ui.Hex("#0F1117"),
            TitleStrip = Ui.Hex("#161A23"),
            Log = Ui.Hex("#11141B"),
            LogText = new Color(0.78f, 0.8f, 0.84f),
            Pane = new Color(0.06f, 0.08f, 0.13f),
            Callout = new Color(0.04f, 0.06f, 0.1f),
            Details = new Color(0.05f, 0.06f, 0.1f),
            Compare = new Color(0.05f, 0.07f, 0.12f),
            Drawer = new Color(0.05f, 0.07f, 0.11f),
            Recap = new Color(0.04f, 0.07f, 0.12f),
            PhasePanel = new Color(0.05f, 0.09f, 0.16f),
            Tray = new Color(10 / 255f, 14 / 255f, 22 / 255f),
            TrayTag = new Color(0x12 / 255f, 0x16 / 255f, 0x20 / 255f),
            Modal = Ui.Hex("#161B27"),
            Raised = new Color(0.1f, 0.13f, 0.2f),
            Heading = Ui.Hex("#1E2535"),
            RowHere = Ui.Hex("#2E3A55"),
            Thumb = new Color(0.12f, 0.14f, 0.2f),
            StripTile = new Color(0.1f, 0.12f, 0.18f),
            Badge = new Color(0.06f, 0.08f, 0.12f),
            Disc = Ui.Hex("#13203A"),
            LabelPlate = new Color(0.03f, 0.04f, 0.08f),
            ChipFill = new Color(0.16f, 0.22f, 0.34f),
            SkipFill = new Color(0.12f, 0.2f, 0.34f),
            ControlOn = Ui.Hex("#3A4A66"),
            ControlOff = Ui.Hex("#1C2333"),
            ControlFaint = new Color(0.11f, 0.14f, 0.2f),
            OffEdge = Ui.Hex("#3A4050"),
            Danger = Ui.Hex("#B23A32"),
            PhaseCore = new Color(0.03f, 0.06f, 0.14f, 1),
            Text = Color.white,
            TextTitle = Ui.Hex("#E8ECF4"),
            TextWaiting = new Color(0.85f, 0.88f, 0.95f),
            TextBody = new Color(0.86f, 0.89f, 0.95f),
            TextRecap = new Color(0.9f, 0.92f, 0.96f),
            TextSoft = new Color(0.78f, 0.82f, 0.9f),
            TextOwner = new Color(0.8f, 0.84f, 0.92f),
            Scrim = new Color(0, 0, 0),
            DamageFlash = new Color(0.9f, 0.1f, 0.1f),
            PlateHitFlash = new Color(1f, 0.22f, 0.22f),
            PlateHurtGlow = new Color(1f, 0.15f, 0.15f),
            PlateDangerPulse = new Color(1f, 0.1f, 0.1f),
            HealFlash = new Color(0.3f, 1f, 0.85f),
            PaneEdge = Color.clear,
            ControlEdge = Color.clear,
            RowHereBar = Color.clear,
            Button = new Color(0.22f, 0.25f, 0.32f),
            DialogButton = Ui.Hex("#2A3140"),
            DialogSmall = Ui.Hex("#22324A"),
            DialogTab = Ui.Hex("#13304F"),
            DialogBody = Ui.Hex("#0F2236"),
            DialogAlpha = 0.96f,
        };

        public static readonly BoardTheme InkBlack = new BoardTheme
        {
            Ground = Ui.Hex("#000000"),
            Side = Ui.Hex("#08090B"),
            Header = Ui.Hex("#000000"),
            TitleStrip = Ui.Hex("#0C0D10"),
            Log = Ui.Hex("#08090B"),
            LogText = Ui.Hex("#B8BCC4"),
            Pane = Ui.Hex("#0C0D10"),
            Callout = Ui.Hex("#0C0D10"),
            Details = Ui.Hex("#0C0D10"),
            Compare = Ui.Hex("#0C0D10"),
            Drawer = Ui.Hex("#08090B"),
            Recap = Ui.Hex("#0C0D10"),
            PhasePanel = Ui.Hex("#0C0D10"),
            Tray = Ui.Hex("#08090B"),
            TrayTag = Ui.Hex("#0C0D10"),
            Modal = Ui.Hex("#0C0D10"),
            Raised = Ui.Hex("#15171C"),
            Heading = Ui.Hex("#15171C"),
            RowHere = Ui.Hex("#1E2633"),
            Thumb = Ui.Hex("#15171C"),
            StripTile = Ui.Hex("#15171C"),
            Badge = Ui.Hex("#0C0D10"),
            Disc = Ui.Hex("#15171C"),
            LabelPlate = Ui.Hex("#000000"),
            ChipFill = Ui.Hex("#15171C"),
            SkipFill = Ui.Hex("#15171C"),
            ControlOn = Ui.Hex("#2C3648"),
            ControlOff = Ui.Hex("#121419"),
            ControlFaint = Ui.Hex("#121419"),
            OffEdge = Ui.Hex("#2A2E37"),
            Danger = Ui.Hex("#A23A2A"),
            PhaseCore = Ui.Hex("#0C0D10"),
            Text = Ui.Hex("#E0E0E0"),
            TextTitle = Ui.Hex("#E0E0E0"),
            TextWaiting = Ui.Hex("#CFCFD4"),
            TextBody = Ui.Hex("#CFCFD4"),
            TextRecap = Ui.Hex("#CFCFD4"),
            TextSoft = Ui.Hex("#BFC1C8"),
            TextOwner = Ui.Hex("#BFC1C8"),
            Scrim = Ui.Hex("#000000"),
            DamageFlash = Ui.Hex("#ED5E5E"),
            PlateHitFlash = Ui.Hex("#FF6A6A"),
            PlateHurtGlow = Ui.Hex("#FF6A6A"),
            PlateDangerPulse = Ui.Hex("#FF6A6A"),
            HealFlash = Ui.Hex("#4DFFD9"),
            PaneEdge = Ui.Hex("#2A2E37"),
            ControlEdge = Ui.Hex("#5A606B"),
            RowHereBar = Ui.Hex("#FFC940"),
            Button = Ui.Hex("#1C1F26"),
            DialogButton = Ui.Hex("#1C1F26"),
            DialogSmall = Ui.Hex("#1C1F26"),
            DialogTab = Ui.Hex("#15171C"),
            DialogBody = Ui.Hex("#08090B"),
            DialogAlpha = 1,
        };

        /// <summary>The board's colours now: by <see cref="UiTheme.Palette"/>.</summary>
        public static BoardTheme Current => For(UiTheme.Palette);

        public static BoardTheme For(Palette palette) => palette == Palette.InkBlack ? _brokenInk ?? InkBlack : Classic;

        // ---- For checks ----------------------------------------------------------------------------------------------------

        private static BoardTheme? _brokenInk;

        /// <summary>
        /// Checks only (`-boardmutant ink...`): Ink black with one thing wrong, so the row that must catch it does. Any other
        /// name puts the real palette back.
        /// </summary>
        public static void DebugBreakInk(string mutant)
        {
            var t = (BoardTheme)InkBlack.MemberwiseClone();
            switch (mutant)
            {
                case "inkground": t.Ground = Classic.Ground; t.Header = Classic.Header; break;
                case "inklog": t.LogText = Hex("#4A4E57"); break;
                case "inkwaiting": t.TextWaiting = Hex("#4A4E57"); break;
                case "inkflash": t.DamageFlash = Classic.DamageFlash; break;
                case "inkdialog": t.Compare = Classic.Compare; t.Disc = Classic.Disc; t.DialogBody = Classic.DialogBody; break;
                case "inkglass": t.DialogAlpha = Classic.DialogAlpha; break;
                case "inkedge": t.PaneEdge = Color.clear; break;
                default: _brokenInk = null; return;
            }
            _brokenInk = t;
        }

        private static Color Hex(string hex) => Ui.Hex(hex);

        private BoardTheme() { }
    }

    /// <summary>Which sides of a rect a <see cref="PaneEdgeMesh"/> draws.</summary>
    [Flags]
    public enum EdgeSides { Left = 1, Right = 2, Top = 4, Bottom = 8, All = 15 }

    /// <summary>
    /// The board's graphics that follow a palette change while they are up (Settings opens over a duel): each is registered
    /// with its role, and on <see cref="UiTheme.Changed"/> it takes the new palette's value. Only its colour changes: its
    /// alpha is kept (a fade goes on), and a graphic showing something else at the moment (a pinned chip's gold, a win's
    /// headline) is left alone. Nothing is rebuilt, so no decision, order or timing of the duel is touched.
    /// </summary>
    public static class BoardPaint
    {
        private struct Entry
        {
            public UnityEngine.Object Target; // a Graphic, or an Outline (Shadow)
            public Func<BoardTheme, Color> Role;
            /// <summary>Its alpha, when the palettes differ in it too (null: the alpha is the site's and stays).</summary>
            public Func<BoardTheme, float>? Alpha;
            /// <summary>Not a fill: the edge drawn on it.</summary>
            public bool Edge;
            public EdgeSides Sides;
            public float Width;
        }

        private static readonly List<Entry> Entries = new List<Entry>();
        private static int _tidyAt = 512;
        private static BoardTheme _drawn = BoardTheme.Current;

        static BoardPaint() => UiTheme.Changed += Repaint;

        /// <summary>Follows <paramref name="role"/> from now on. The graphic already has its colour; this sets nothing.</summary>
        public static T Paint<T>(this T graphic, Func<BoardTheme, Color> role, Func<BoardTheme, float>? alpha = null) where T : Graphic
        {
            if (BoardView.DebugStage1Mutant == "inkunpainted" && graphic.name == "Box") return graphic; // (a check's mutant: a dialog's pane not registered)
            Add(new Entry { Target = graphic, Role = role, Alpha = alpha });
            return graphic;
        }

        /// <summary>The same for an outline's colour.</summary>
        public static Outline PaintEdge(this Outline outline, Func<BoardTheme, Color> role)
        {
            Add(new Entry { Target = outline, Role = role });
            return outline;
        }

        /// <summary>
        /// A thin edge inside the graphic's rect, in <paramref name="role"/> (<see cref="BoardTheme.PaneEdge"/>). Where the role
        /// is clear (Classic) nothing is added at all.
        /// </summary>
        public static T Edge<T>(this T graphic, Func<BoardTheme, Color> role, EdgeSides sides = EdgeSides.All, float width = 1) where T : Graphic
        {
            var e = new Entry { Target = graphic, Role = role, Edge = true, Sides = sides, Width = width };
            Add(e);
            DrawEdge(e, BoardTheme.Current);
            return graphic;
        }

        /// <summary>The sides an edge is drawn on, changed after <see cref="Edge{T}"/>.</summary>
        public static void EdgeOn(this Graphic graphic, EdgeSides sides)
        {
            int i = Entries.FindIndex(x => x.Edge && ReferenceEquals(x.Target, graphic));
            if (i < 0 || Entries[i].Sides == sides) return;
            var e = Entries[i];
            e.Sides = sides;
            Entries[i] = e;
            DrawEdge(e, BoardTheme.Current);
        }

        private static void Add(Entry e)
        {
            if (Entries.Count >= _tidyAt)
            {
                Entries.RemoveAll(x => x.Target == null);
                _tidyAt = Mathf.Max(512, Entries.Count * 2);
            }
            Entries.Add(e);
        }

        private static void DrawEdge(Entry e, BoardTheme theme)
        {
            var graphic = (Graphic)e.Target;
            var color = e.Role(theme);
            graphic.TryGetComponent<PaneEdgeMesh>(out var mesh);
            if (color.a <= 0)
            {
                if (mesh != null) mesh.enabled = false;
                return;
            }
            if (mesh == null) mesh = graphic.gameObject.AddComponent<PaneEdgeMesh>();
            mesh.Color = color;
            mesh.Sides = e.Sides;
            mesh.Width = e.Width;
            mesh.enabled = true;
            graphic.SetVerticesDirty();
        }

        private static void Repaint()
        {
            var from = _drawn;
            var to = BoardTheme.Current;
            if (ReferenceEquals(from, to)) return; // (the place changed: the board is the same in both)
            _drawn = to;
            // (`inklive`: a check's mutant. Going back to Classic leaves the board black.)
            if (BoardView.DebugStage1Mutant == "inklive" && ReferenceEquals(to, BoardTheme.Classic)) return;
            Entries.RemoveAll(x => x.Target == null);
            foreach (var e in Entries)
            {
                if (e.Edge) { DrawEdge(e, to); continue; }
                Color was = e.Role(from), now = e.Role(to);
                if (e.Target is Graphic g)
                {
                    // Hovered or pressed: its fill is a mix, and the hover would put the old palette's colour back. To rest first.
                    if (!Same(g.color, was) && g.TryGetComponent<UiHover>(out var hover) && hover.enabled && BoardView.DebugStage1Mutant != "inkheld")
                    {
                        hover.enabled = false;
                        hover.enabled = true;
                    }
                    if (BoardView.DebugStage1Mutant == "inkwrong" && g.name == "Box" && ReferenceEquals(to, BoardTheme.Classic)) now = to.Pane; // (a check's mutant)
                    if (!Same(g.color, was)) continue;
                    float a = g.color.a;
                    if (e.Alpha != null && Mathf.Abs(a - e.Alpha(from)) < 0.0005f) a = e.Alpha(to);
                    g.color = Keep(now, a);
                }
                else if (e.Target is Shadow s && Same(s.effectColor, was)) s.effectColor = Keep(now, s.effectColor.a);
            }
        }

        /// <summary>The same colour, whatever the alpha.</summary>
        internal static bool Same(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.0005f && Mathf.Abs(a.g - b.g) < 0.0005f && Mathf.Abs(a.b - b.b) < 0.0005f;

        internal static Color Keep(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>For checks: the registered graphics still drawn in <paramref name="other"/>'s value of a role that differs in the palette drawn now.</summary>
        internal static List<string> DebugStale(BoardTheme other)
        {
            var stale = new List<string>();
            var now = BoardTheme.Current;
            foreach (var e in Entries)
                if (!e.Edge && e.Target is Graphic g && g != null && g.color.a > 0 && !Same(e.Role(now), e.Role(other)) && Same(g.color, e.Role(other)))
                    stale.Add(g.transform.parent != null ? $"{g.transform.parent.name}/{g.name}" : g.name);
            return stale;
        }
    }

    /// <summary>
    /// A thin edge drawn over a graphic's own fill, just inside it as drawn: a pressed button is drawn smaller (HoverMesh), and
    /// the edge may be added after that effect (a palette change), so it goes by the mesh and not the rect (no object of its own, so nothing that walks a pane's
    /// children sees it). As see-through as the fill: a pane whose backing is off shows no edge.
    /// </summary>
    public sealed class PaneEdgeMesh : BaseMeshEffect
    {
        public Color Color;
        public EdgeSides Sides = EdgeSides.All;
        public float Width = 1;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || graphic == null || graphic.color.a <= 0) return;
            if (vh.currentVertCount == 0) return;
            var r = graphic.rectTransform.rect;
            if (BoardView.DebugStage1Mutant != "inkpress") // (a check's mutant: by the rect)
            {
                var v = new UIVertex();
                vh.PopulateUIVertex(ref v, 0);
                Vector2 min = v.position, max = v.position;
                for (int i = 1; i < vh.currentVertCount; i++)
                {
                    vh.PopulateUIVertex(ref v, i);
                    min = Vector2.Min(min, v.position);
                    max = Vector2.Max(max, v.position);
                }
                r = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
            // Never thinner than a screen pixel (a 1 px line is 2/3 of one in a 1280x720 window, and a side can drop out).
            float scale = graphic.canvas != null && graphic.canvas.scaleFactor > 0 ? graphic.canvas.scaleFactor : 1;
            float w = Mathf.Min(Mathf.Max(Width, 1 / scale), r.width / 2, r.height / 2);
            if (w <= 0) return;
            Color32 c = BoardPaint.Keep(Color, Color.a * graphic.color.a);
            bool top = (Sides & EdgeSides.Top) != 0, bottom = (Sides & EdgeSides.Bottom) != 0;
            float y0 = bottom ? r.yMin + w : r.yMin, y1 = top ? r.yMax - w : r.yMax; // the corners are drawn once
            if (top) Quad(vh, c, r.xMin, r.yMax - w, r.xMax, r.yMax);
            if (bottom) Quad(vh, c, r.xMin, r.yMin, r.xMax, r.yMin + w);
            if ((Sides & EdgeSides.Left) != 0) Quad(vh, c, r.xMin, y0, r.xMin + w, y1);
            if ((Sides & EdgeSides.Right) != 0) Quad(vh, c, r.xMax - w, y0, r.xMax, y1);
        }

        private static void Quad(VertexHelper vh, Color32 c, float x0, float y0, float x1, float y1)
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

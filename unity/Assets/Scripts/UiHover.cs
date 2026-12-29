using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>What a hover looks like (docs/dev/HOVER-DESIGN-2026-11-07.md, sections 1 and 2).</summary>
    public enum HoverStyle
    {
        /// <summary>No hover (Ui.Clickable's default: scrims, card backgrounds).</summary>
        None,
        /// <summary>Buttons: fill toward the text colour (gentler on accents), a 1 px inner edge; pressed darker and drawn at 0.97. A picked tab doesn't change.</summary>
        Button,
        /// <summary>List rows: a faint lightening and a 2 px left bar, weaker than the selected row's fill.</summary>
        Row,
        /// <summary>Slabs, tiles, posters, mats: drawn 4 px higher with a hairline edge (and the row's faint lightening).</summary>
        Tile,
        /// <summary>Map nodes: the ring brightens, the name strip lightens, drawn at 1.06 (a locked node: the ring only).</summary>
        Node,
    }

    /// <summary>The role a button's fill was built with (<see cref="UiHover.Attach"/>).</summary>
    public enum ButtonFill
    {
        /// <summary>The caller's own color: a palette change leaves it alone.</summary>
        Own,
        /// <summary><see cref="UiTheme.Button"/>, label in <see cref="UiTheme.Text"/> (Ui.BoxButton).</summary>
        Button,
        /// <summary><see cref="UiTheme.ButtonPlain"/> (Ui.Button).</summary>
        Plain,
    }

    /// <summary>
    /// The shared hover, press and disabled look: one per button (Ui.Button, Ui.BoxButton, PromptPanel's, DeckEditor's) and
    /// on the rows, tiles and map nodes that opt in through <see cref="Ui.Clickable"/>. It works on the fill's colour as it
    /// stands when the pointer comes in, so a screen that recolours a button (Primary red, the picked tab, a done lesson)
    /// keeps working, and a recolour while hovered becomes the new rest. A disabled Selectable doesn't react; in highlight
    /// mode (<see cref="InputMode"/>) nothing lights up. Scale and lift are drawn only (<see cref="HoverMesh"/> moves the
    /// vertices): the RectTransform, the layout and the hit area never change. Reduced motion keeps the colour, with no
    /// fade, scale or lift. Only hovered or fading ones are ticked (by the InputMode driver), so a screen of idle buttons
    /// costs nothing a frame, and nothing allocates once a hover has started once.
    /// </summary>
    public sealed class UiHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public HoverStyle Style = HoverStyle.Button;
        /// <summary>The colour that changes (the button's fill, the row's, the node's ring).</summary>
        public Graphic? Fill;
        /// <summary>A second colour that lightens with it (the map node's name strip); optional.</summary>
        public Graphic? Strip;
        /// <summary>A Selectable whose <c>interactable</c> gates the hover (a button); none: always.</summary>
        public Selectable? Gate;
        /// <summary>What is drawn scaled or lifted, and where the edge goes; this object when null.</summary>
        public RectTransform? Visual;
        /// <summary>False: colour only, never scale or lift (a locked map node).</summary>
        public bool Moves = true;

        private bool _inside, _down, _focused, _tracking, _live, _meshed;
        private float _hover, _press, _drawnScale = 1, _drawnLift;
        private Color _rest, _applied, _stripRest, _stripApplied;
        private HoverEdge? _edge;
        private readonly List<HoverMesh> _meshes = new List<HoverMesh>();

        private static readonly List<UiHover> Live = new List<UiHover>();
        private static readonly List<Graphic> Buffer = new List<Graphic>();

        /// <summary>The scale and lift (reference pixels, up) drawn now, read by <see cref="HoverMesh"/>.</summary>
        internal float DrawnScale => _drawnScale;
        internal float DrawnLift => _drawnLift;
        internal RectTransform VisualRect => Visual != null ? Visual : (RectTransform)transform;

        /// <summary>Puts a hover on <paramref name="rt"/> (its own Graphic as the fill unless one is given).</summary>
        public static UiHover Add(RectTransform rt, HoverStyle style, Graphic? fill = null, RectTransform? visual = null, Selectable? gate = null)
        {
            // TryGetComponent, not ?? (Unity's fake null in the Editor defeats it).
            if (!rt.TryGetComponent<UiHover>(out var h)) h = rt.gameObject.AddComponent<UiHover>();
            h._theme = UiTheme.Current; // the theme the screen draws with (screens set it as they open, and rebuild on a change)
            h._held = UiTheme.Held; // built in a Hold scope (a screen that stays navy): that palette, whatever the player picks
            h.Style = style;
            h.Fill = fill != null ? fill : rt.GetComponent<Graphic>();
            h.Visual = visual;
            h.Gate = gate;
            return h;
        }

        /// <summary>
        /// A built button: Unity's own tint does only the disabled look (the theme's <see cref="UiTheme.Disabled"/>), and
        /// this component draws hover and press. <paramref name="fill"/>: the role its fill was built with, so a button kept
        /// through a palette change takes the new palette's (a screen's own recolour is left alone).
        /// </summary>
        public static UiHover Attach(Button button, ButtonFill fill = ButtonFill.Own)
        {
            button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = colors.highlightedColor = colors.pressedColor = colors.selectedColor = Color.white;
            colors.disabledColor = UiTheme.Current.Disabled;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            var h = Add((RectTransform)button.transform, HoverStyle.Button, button.targetGraphic, gate: button);
            h._role = fill;
            h._rolePlace = UiTheme.Place;
            if (h.Fill != null && (fill != ButtonFill.Own || h.Fill.color == h._theme.Button)) PaletteEdge.Set(h.Fill, EdgeKind.Control, h._theme);
            // A button built once and kept (the duel board's header) follows a theme switch: its disabled tint and tokens.
            if (!h._followsTheme)
            {
                h._followsTheme = true;
                UiTheme.Changed += h.OnThemeChanged;
            }
            return h;
        }

        private UiTheme _theme = UiTheme.MainStreet;
        private bool _followsTheme;
        private Palette? _held;
        private ButtonFill _role;
        private Place _rolePlace;

        private void OnThemeChanged()
        {
            if (this == null) { UiTheme.Changed -= OnThemeChanged; return; } // destroyed without ever waking
            var was = _theme;
            _theme = UiTheme.Resolve(_held ?? UiTheme.Palette, UiTheme.Place);
            if (_theme.Of != was.Of && !PaletteMutant.Is("repaint")) Repaint(was.Of);
            if (Gate is Button b)
            {
                var colors = b.colors;
                colors.disabledColor = _theme.Disabled;
                b.colors = colors;
            }
        }

        /// <summary>
        /// The palette changed under a button that is kept (the duel board's): its fill, label and edge go to the same roles in
        /// the new palette. A fill or label someone recoloured since is theirs. (A change of place never repaints: screens do.)
        /// </summary>
        private void Repaint(Palette from)
        {
            if (Fill == null) return;
            var old = UiTheme.Resolve(from, _rolePlace);
            var now = UiTheme.Resolve(_theme.Of, _rolePlace);
            if (_role != ButtonFill.Own)
            {
                if (_tracking) Rest(); // mid-hover: back to its own fill first (the pointer's next move lights it again)
                bool plain = _role == ButtonFill.Plain;
                if (Fill.color == (plain ? old.ButtonPlain : old.Button)) Fill.color = plain ? now.ButtonPlain : now.Button;
                Color label = plain ? old.Pick(Color.white, old.Text) : old.Text, newLabel = plain ? now.Pick(Color.white, now.Text) : now.Text;
                foreach (Transform child in Fill.transform)
                    if (child.TryGetComponent<Text>(out var text) && text.color == label) text.color = newLabel;
                PaletteEdge.Set(Fill, EdgeKind.Control, now);
            }
            else if (Fill.TryGetComponent<PaletteEdge>(out _)) PaletteEdge.Set(Fill, EdgeKind.Control, now);
        }

        /// <summary>For checks: whether the hover is drawn fully in (1), fading, or out (0).</summary>
        public float DebugAmount => _hover;

        public void OnPointerEnter(PointerEventData e)
        {
            _inside = true;
            // Only when the pointer moved onto it: not a button rebuilt, or a screen opened, under a resting pointer.
            if (e.delta.sqrMagnitude > 0) HoverSound();
            Wake();
        }

        /// <summary>A button coming under the pointer or the keys' focus: the soft hover tick (Interface sounds, at half).</summary>
        private void HoverSound()
        {
            if (Sounds.HoverSounds && Style == HoverStyle.Button && Interactable) Sounds.Play("hover", 0.5f);
        }

        public void OnPointerExit(PointerEventData e)
        {
            _inside = false;
            _down = false;
            Wake();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !Interactable) return;
            _down = true;
            Wake();
            _press = 1; // pressed is instant
            Apply();
        }

        public void OnPointerUp(PointerEventData e)
        {
            _down = false;
            Wake();
        }

        /// <summary>The UI's selection (arrow navigation, or the last click): drawn as the hover while the keys drive.</summary>
        public void OnSelect(BaseEventData e)
        {
            // Focus only from the keys (arrow navigation, or a selection made while they drive): a button a click selected
            // doesn't light up when an arrow is pressed next.
            if (InputMode.Pointer && !InputMode.NavigatedThisFrame()) return;
            _focused = true;
            // Only when the keys or the d-pad moved the focus here, not a screen setting its first selection.
            if (InputMode.NavigatedThisFrame()) HoverSound();
            Wake();
        }

        public void OnDeselect(BaseEventData e)
        {
            _focused = false;
            Wake();
        }

        private bool Interactable => Gate == null || Gate.IsInteractable();

        /// <summary>Starts ticking; takes the fill's rest colour if nothing is drawn yet.</summary>
        private void Wake()
        {
            if (!_tracking && Fill != null)
            {
                _rest = _applied = Fill.color;
                if (Strip != null) _stripRest = _stripApplied = Strip.color;
                _tracking = true;
            }
            if (_live) return;
            _live = true;
            Live.Add(this);
        }

        /// <summary>The hover's target: inside in pointer mode (or the keyboard's focus in highlight mode), enabled, and not the picked tab.</summary>
        private bool Wanted()
        {
            bool on = InputMode.Pointer ? _inside : _focused;
            if (!on || !Interactable) return false;
            if (Style == HoverStyle.Button && _rest == _theme.TabOn) return false;
            return true;
        }

        internal static void TickAll(float dt)
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                if (i >= Live.Count) continue;
                var h = Live[i];
                if (h == null) { Live.RemoveAt(i); continue; }
                h.Tick(dt);
            }
        }

        private void Tick(float dt)
        {
            bool reduced = FxSettings.ReducedMotion;
            float hoverTo = Wanted() ? 1 : 0, pressTo = _down && Interactable ? 1 : 0;
            if (reduced) { _hover = hoverTo; _press = pressTo; }
            else
            {
                _hover = Mathf.MoveTowards(_hover, hoverTo, dt / (hoverTo > _hover ? UiTheme.HoverIn : UiTheme.HoverOut));
                _press = pressTo > _press ? pressTo : Mathf.MoveTowards(_press, pressTo, dt / UiTheme.PressOut);
            }
            Apply();
            if (_hover > 0 || _press > 0 || _inside || _down || _focused) return;
            Rest();
        }

        /// <summary>Back to rest: the fill as it was (unless someone recoloured it meanwhile), nothing drawn, not ticked.</summary>
        private void Rest()
        {
            if (_tracking && Fill != null && Fill.color == _applied) Fill.color = _rest;
            if (_tracking && Strip != null && Strip.color == _stripApplied) Strip.color = _stripRest;
            _tracking = false;
            _hover = _press = 0;
            if (_edge != null) _edge.color = Color.clear;
            SetDrawn(1, 0);
            if (_live) { _live = false; Live.Remove(this); }
        }

        private void Apply()
        {
            var T = _theme;
            if (Fill != null && _tracking)
            {
                if (Fill.color != _applied) _rest = Fill.color; // recoloured while hovered: that's the rest now
                var c = Mix(_rest, Style == HoverStyle.Node ? Color.white : T.Text, HoverAmount(T, _rest) * _hover);
                if (_press > 0) c = Color.Lerp(c, Mix(_rest, T.Base, T.PressMix), _press); // pressed: from the rest, not the hover
                Fill.color = _applied = c;
            }
            if (Strip != null && _tracking)
            {
                if (Strip.color != _stripApplied) _stripRest = Strip.color;
                Strip.color = _stripApplied = Mix(_stripRest, T.Text, T.HoverMix * _hover);
            }
            if (Style != HoverStyle.Node && _hover > 0 && _edge == null) MakeEdge();
            if (_edge != null) _edge.color = T.HoverEdge.WithAlpha(T.HoverEdge.a * _hover);
            float scale = 1, lift = 0;
            if (Moves && !FxSettings.ReducedMotion)
            {
                if (Style == HoverStyle.Button) scale = Mathf.Lerp(1, T.PressScale, _press);
                else if (Style == HoverStyle.Node) scale = Mathf.Lerp(1, UiTheme.NodeHoverScale, _hover);
                else if (Style == HoverStyle.Tile) lift = UiTheme.TileLift * _hover;
            }
            SetDrawn(scale, lift);
        }

        private float HoverAmount(UiTheme T, Color rest) => Style switch
        {
            HoverStyle.Row or HoverStyle.Tile => T.RowHoverMix,
            HoverStyle.Node => UiTheme.RingHoverMix,
            _ => IsAccent(rest) ? T.AccentHoverMix : T.HoverMix,
        };

        /// <summary>A saturated, bright fill (Primary red, a chip): its white label needs a gentler hover.</summary>
        internal static bool IsAccent(Color c)
        {
            Color.RGBToHSV(c, out _, out float s, out float v);
            return s > 0.5f && v > 0.45f;
        }

        /// <summary>Toward <paramref name="to"/> by <paramref name="t"/>; a see-through fill gains a little opacity (a faint wash).</summary>
        private static Color Mix(Color from, Color to, float t) =>
            new Color(Mathf.Lerp(from.r, to.r, t), Mathf.Lerp(from.g, to.g, t), Mathf.Lerp(from.b, to.b, t), Mathf.Lerp(from.a, 1, t));

        private void MakeEdge()
        {
            var rt = Ui.Stretched("HoverEdge", VisualRect, Vector2.zero, Vector2.one);
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            _edge = rt.gameObject.AddComponent<HoverEdge>();
            _edge.raycastTarget = false;
            _edge.Bar = Style == HoverStyle.Row;
            _edge.color = Color.clear;
            if (_meshed) _meshes.Add(_edge.gameObject.AddComponent<HoverMesh>().For(this));
        }

        /// <summary>Re-meshes what's drawn (scale and lift) only when they change.</summary>
        private void SetDrawn(float scale, float lift)
        {
            if (Mathf.Approximately(scale, _drawnScale) && Mathf.Approximately(lift, _drawnLift)) return;
            bool starting = Mathf.Approximately(_drawnScale, 1) && Mathf.Approximately(_drawnLift, 0);
            _drawnScale = scale;
            _drawnLift = lift;
            if (starting)
            {
                // Each time something starts to move (not every frame): every graphic under the visual draws through a
                // HoverMesh, graphics added since the last hover included.
                _meshed = true;
                VisualRect.GetComponentsInChildren(true, Buffer);
                foreach (var g in Buffer)
                {
                    if (!g.TryGetComponent<HoverMesh>(out var m)) m = g.gameObject.AddComponent<HoverMesh>();
                    if (!_meshes.Contains(m)) _meshes.Add(m.For(this));
                }
                Buffer.Clear();
            }
            for (int i = 0; i < _meshes.Count; i++)
                if (_meshes[i] != null) _meshes[i].Dirty();
        }

        /// <summary>
        /// Graphics added under the visual after it started moving (the deck editor's focus ring, a changed card's edge): drawn
        /// lifted or scaled with it at once, not from its next hover.
        /// </summary>
        public void Adopt(GameObject part)
        {
            part.GetComponentsInChildren(true, Buffer);
            foreach (var g in Buffer)
            {
                if (!g.TryGetComponent<HoverMesh>(out var m)) m = g.gameObject.AddComponent<HoverMesh>();
                if (!_meshes.Contains(m)) _meshes.Add(m.For(this));
                m.Dirty();
            }
            Buffer.Clear();
            _meshed = true;
        }

        private void OnDisable()
        {
            _inside = _down = _focused = false;
            if (_tracking || _live) Rest();
        }

        private void OnDestroy()
        {
            if (_live) Live.Remove(this);
            _live = false;
            if (_followsTheme) UiTheme.Changed -= OnThemeChanged;
        }

        /// <summary>For checks: the theme this hover draws its tokens from.</summary>
        public UiTheme DebugTheme => _theme;
    }

    /// <summary>
    /// Draws a graphic scaled about its <see cref="UiHover"/>'s visual centre and lifted, by moving the mesh's vertices:
    /// the transform, the layout and the raycast rect stay where they are.
    /// </summary>
    public sealed class HoverMesh : BaseMeshEffect
    {
        private UiHover? _owner;
        private Graphic? _graphic;

        internal HoverMesh For(UiHover owner)
        {
            _owner = owner;
            _graphic = GetComponent<Graphic>();
            return this;
        }

        internal void Dirty()
        {
            if (_graphic != null) _graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || _owner == null) return;
            float s = _owner.DrawnScale, lift = _owner.DrawnLift;
            if (Mathf.Approximately(s, 1) && Mathf.Approximately(lift, 0)) return;
            var visual = _owner.VisualRect;
            var self = transform;
            Vector3 c = self.InverseTransformPoint(visual.TransformPoint(visual.rect.center));
            Vector3 up = self.InverseTransformVector(visual.TransformVector(new Vector3(0, lift, 0)));
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                var p = v.position;
                v.position = new Vector3(c.x + (p.x - c.x) * s + up.x, c.y + (p.y - c.y) * s + up.y, p.z);
                vh.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>The hover's hairline: a 1 px inner frame, or (rows) a 2 px bar down the left side. One graphic, no sprite.</summary>
    public sealed class HoverEdge : MaskableGraphic
    {
        public bool Bar;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (Bar) { Quad(vh, r.xMin, r.yMin, r.xMin + 2, r.yMax); return; }
            const float w = 1;
            Quad(vh, r.xMin, r.yMax - w, r.xMax, r.yMax);
            Quad(vh, r.xMin, r.yMin, r.xMax, r.yMin + w);
            Quad(vh, r.xMin, r.yMin + w, r.xMin + w, r.yMax - w);
            Quad(vh, r.xMax - w, r.yMin + w, r.xMax, r.yMax - w);
        }

        private void Quad(VertexHelper vh, float x0, float y0, float x1, float y1)
        {
            int i = vh.currentVertCount;
            var c = (Color32)color;
            vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }
    }

    /// <summary>
    /// A frame of <see cref="Thickness"/> reference pixels inside its rect (one graphic, no sprite): the deck editor's focus
    /// ring and its gap, a changed card's edge, the change message's edge, the card text's glow.
    /// </summary>
    public sealed class FrameGraphic : MaskableGraphic
    {
        private float _thickness = 1;

        public float Thickness
        {
            get => _thickness;
            set { _thickness = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            // Never thinner than a screen pixel: a 1 px line in the 1920x1080 layout is 2/3 of one in a 1280x720 window,
            // and a side of it can drop out between pixels.
            float scale = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1;
            float w = Mathf.Min(_thickness > 0 ? Mathf.Max(_thickness, 1 / scale) : 0, r.width / 2, r.height / 2);
            if (w <= 0) return;
            if (Snapper != null && SnappedQuads(vh)) return;
            Quad(vh, r.xMin, r.yMax - w, r.xMax, r.yMax);
            Quad(vh, r.xMin, r.yMin, r.xMax, r.yMin + w);
            Quad(vh, r.xMin, r.yMin + w, r.xMin + w, r.yMax - w);
            Quad(vh, r.xMax - w, r.yMin + w, r.xMax, r.yMax - w);
        }

        private void Quad(VertexHelper vh, float x0, float y0, float x1, float y1)
        {
            int i = vh.currentVertCount;
            var c = (Color32)color;
            vh.AddVert(new Vector3(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector3(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector3(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i + 2, i + 3, i);
        }

        /// <summary>
        /// A FocusMark band (JAK-97): when set, the band is drawn where its holder's <see cref="FocusMarkSnap"/> puts band
        /// <see cref="SnapBand"/> (edges on whole screen pixels, worked out once for all five) instead of from its own rect.
        /// </summary>
        internal FocusMarkSnap? Snapper;
        internal int SnapBand;

        private bool SnappedQuads(VertexHelper vh)
        {
            if (Snapper == null || !Snapper.TryBand(SnapBand, out var outer, out var inner)) return false;
            var t = rectTransform;
            Vector2 L(float x, float y) => t.InverseTransformPoint(new Vector3(x, y, 0));
            Vector2 o0 = L(outer.xMin, outer.yMin), o1 = L(outer.xMax, outer.yMax), n0 = L(inner.xMin, inner.yMin), n1 = L(inner.xMax, inner.yMax);
            Quad(vh, o0.x, n1.y, o1.x, o1.y);
            Quad(vh, o0.x, o0.y, o1.x, n0.y);
            Quad(vh, o0.x, n0.y, n0.x, n1.y);
            Quad(vh, n1.x, n0.y, o1.x, n1.y);
            return true;
        }

        /// <summary>A frame stretched over <paramref name="parent"/>, grown by <paramref name="outset"/> on every side (negative: inset).</summary>
        public static FrameGraphic Make(string name, Transform parent, float outset, float thickness, Color color)
        {
            var rt = Ui.Stretched(name, parent, Vector2.zero, Vector2.one);
            rt.offsetMin = new Vector2(-outset, -outset);
            rt.offsetMax = new Vector2(outset, outset);
            var f = rt.gameObject.AddComponent<FrameGraphic>();
            f.raycastTarget = false;
            f.Thickness = thickness;
            f.color = color;
            return f;
        }
    }

    /// <summary>
    /// The FocusMark bands' edges on whole screen pixels (JAK-97), worked out once from the holder: at a 0.667 canvas scale a
    /// 2 px band is 1.33 pixels, and unsnapped the antialiasing greys a white line into the dark beside it. The holder's rect is
    /// rounded to pixels, then each of the six band boundaries (outside in, k x 2 reference px) is rounded and kept at least a
    /// pixel in from the one before, so the five bands always tile the frame with no gap or overlap, whatever the scale (0.75 and
    /// 1.25 put boundaries on half pixels). Below a 0.5 scale a band would be under a pixel: each still gets one, so the frame
    /// grows past its 10 reference px there (windows under 960x540). Only on an unrotated holder of a screen-space overlay
    /// canvas (whose world units are screen pixels); otherwise the bands draw from their own rects. Snapped again when the
    /// holder is placed (<see cref="FocusMark.Resnap"/>) and when it has moved or rescaled by the time the canvases draw
    /// (Canvas.preWillRenderCanvases, before the graphics rebuild): no frame of lag.
    /// </summary>
    public sealed class FocusMarkSnap : MonoBehaviour
    {
        internal FrameGraphic[] Bands = Array.Empty<FrameGraphic>();
        /// <summary>For checks (`-padmutant nosnap`): the bands drawn from their own rects, unsnapped.</summary>
        internal static bool DebugNoSnap;
        private readonly float[] _l = new float[6], _r = new float[6], _b = new float[6], _t = new float[6];
        private readonly Vector3[] _corners = new Vector3[4];
        private bool _valid;
        private Vector3 _at, _scale;
        private Vector2 _size;

        private void OnEnable() { Canvas.preWillRenderCanvases += Check; Resnap(); }
        private void OnDisable() => Canvas.preWillRenderCanvases -= Check;

        /// <summary>Snapped again if the holder moved, resized or rescaled since the last time (nothing redrawn otherwise).</summary>
        internal void Check()
        {
            var t = (RectTransform)transform;
            if (t.position != _at || t.lossyScale != _scale || t.rect.size != _size) Resnap();
        }

        /// <summary>The boundaries worked out from the holder as it is now, and every band redrawn.</summary>
        public void Resnap()
        {
            var t = (RectTransform)transform;
            _at = t.position;
            _scale = t.lossyScale;
            _size = t.rect.size;
            _valid = Compute(t);
            foreach (var band in Bands) if (band != null) band.SetVerticesDirty();
        }

        private bool Compute(RectTransform t)
        {
            if (DebugNoSnap) return false;
            var canvas = GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas : null;
            if (root == null || root.renderMode != RenderMode.ScreenSpaceOverlay) return false;
            if (Quaternion.Angle(t.rotation, Quaternion.identity) > 0.01f) return false;
            t.GetWorldCorners(_corners);
            float sx = t.lossyScale.x * FocusMark.Band, sy = t.lossyScale.y * FocusMark.Band;
            if (sx <= 0 || sy <= 0) return false;
            float x0 = _corners[0].x, y0 = _corners[0].y, x1 = _corners[2].x, y1 = _corners[2].y;
            _l[0] = Mathf.Round(x0); _r[0] = Mathf.Round(x1); _b[0] = Mathf.Round(y0); _t[0] = Mathf.Round(y1);
            for (int k = 1; k < 6; k++)
            {
                _l[k] = Mathf.Max(Mathf.Round(x0 + k * sx), _l[k - 1] + 1);
                _r[k] = Mathf.Min(Mathf.Round(x1 - k * sx), _r[k - 1] - 1);
                _b[k] = Mathf.Max(Mathf.Round(y0 + k * sy), _b[k - 1] + 1);
                _t[k] = Mathf.Min(Mathf.Round(y1 - k * sy), _t[k - 1] - 1);
            }
            return _r[5] > _l[5] && _t[5] > _b[5];
        }

        /// <summary>Band <paramref name="k"/>'s outer and inner rects (screen pixels), when snapped.</summary>
        internal bool TryBand(int k, out Rect outer, out Rect inner)
        {
            outer = inner = default;
            if (!_valid || k < 0 || k > 4) return false;
            outer = Rect.MinMaxRect(_l[k], _b[k], _r[k], _t[k]);
            inner = Rect.MinMaxRect(_l[k + 1], _b[k + 1], _r[k + 1], _t[k + 1]);
            return true;
        }
    }

    /// <summary>
    /// The controller's (and the keys') marker, one look everywhere (JAK-97): a white double frame of five 2 px bands inside
    /// its holder, outside in: a dark edge, a white line, a dark gap, a white line, a dark edge. The dark bands make it read on
    /// bright surfaces and on gold items, the white lines on dark ones. Gold stays the colour of "you can act". Used by the pad
    /// frame (PadFocus, whose lines pulse) and every <see cref="KeyFrame"/> list highlight (ArrowNav.Mark, the Album's cursor,
    /// the grading desk's row frame).
    /// </summary>
    public static class FocusMark
    {
        public const float Band = 2f;
        public const int Bands = 5;
        public const float Total = Band * Bands;
        public static readonly Color Dark = new Color(0x12 / 255f, 0x16 / 255f, 0x20 / 255f, 0.9f);
        public static readonly Color Line = Color.white;
        /// <summary>For checks (`-padmutant oldmark`): the list highlights drawn the old way (a gold fill or gold bars).</summary>
        internal static bool DebugOldLook;

        /// <summary>
        /// The five bands inside <paramref name="holder"/> (made once). With <paramref name="pulseLines"/> the two white lines
        /// sit under a "Lines" child with a CanvasGroup of their own (the pad frame pulses that group, never the dark bands).
        /// </summary>
        public static void Build(RectTransform holder, bool pulseLines = false)
        {
            Transform lines = holder;
            if (pulseLines)
            {
                var rt = Ui.Stretched("Lines", holder, Vector2.zero, Vector2.one);
                var group = rt.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
                lines = rt;
            }
            // The band edges snapped once, from the holder, onto whole screen pixels (FocusMarkSnap): crisp lines at 1280x800
            // too, and neighbouring bands never gap or overlap.
            var snap = holder.gameObject.AddComponent<FocusMarkSnap>();
            var bands = new[]
            {
                FrameGraphic.Make("Edge", holder, 0, Band, Dark),
                FrameGraphic.Make("OuterLine", lines, -Band, Band, Line),
                FrameGraphic.Make("Gap", holder, -2 * Band, Band, Dark),
                FrameGraphic.Make("InnerLine", lines, -3 * Band, Band, Line),
                FrameGraphic.Make("InnerEdge", holder, -4 * Band, Band, Dark),
            };
            for (int i = 0; i < bands.Length; i++)
            {
                bands[i].Snapper = snap;
                bands[i].SnapBand = i;
            }
            snap.Bands = bands;
        }

        /// <summary>
        /// The holder was just placed (PadFocus.Draw, ArrowNav.Mark): its bands are snapped again now, in this frame's draw.
        /// (A move nobody reports, a scrolled list, is caught before the canvases draw: FocusMarkSnap.)
        /// </summary>
        public static void Resnap(RectTransform? holder)
        {
            if (holder != null && holder.TryGetComponent<FocusMarkSnap>(out var snap)) snap.Check();
        }

        private static readonly string[] Order = { "Edge", "OuterLine", "Gap", "InnerLine", "InnerEdge" };

        /// <summary>
        /// For checks: the bands under <paramref name="holder"/>, outside in (name, outset as set, width, colour). Any
        /// FrameGraphic found under it counts, so an old or broken look shows as what it is.
        /// </summary>
        public static IReadOnlyList<(string name, float outset, float width, Color color)> Read(RectTransform? holder)
        {
            var list = new List<(string, float, float, Color)>();
            if (holder == null) return list;
            foreach (var f in holder.GetComponentsInChildren<FrameGraphic>(true))
                list.Add((f.name, f.rectTransform.offsetMax.x, f.Thickness, f.color));
            // Outside in: the largest outset first; the known names in their order break ties.
            list.Sort((a, b) => a.Item2 != b.Item2 ? b.Item2.CompareTo(a.Item2) : System.Array.IndexOf(Order, a.Item1).CompareTo(System.Array.IndexOf(Order, b.Item1)));
            return list;
        }

        /// <summary>For checks: whether <paramref name="holder"/> carries the five bands as built here.</summary>
        public static bool IsMark(RectTransform? holder)
        {
            var bands = Read(holder);
            if (bands.Count != Bands) return false;
            for (int i = 0; i < Bands; i++)
            {
                var (name, outset, width, color) = bands[i];
                var want = i % 2 == 0 ? Dark : Line;
                if (name != Order[i] || Mathf.Abs(outset + i * Band) > 0.01f || Mathf.Abs(width - Band) > 0.01f
                    || Mathf.Abs(color.r - want.r) > 0.01f || Mathf.Abs(color.g - want.g) > 0.01f || Mathf.Abs(color.b - want.b) > 0.01f || Mathf.Abs(color.a - want.a) > 0.01f)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// On a keyboard highlight's white double frame (<see cref="FocusMark"/>: ArrowNav.Mark's, the Album's cursor, the grading
    /// desk's row frame): drawn in highlight mode only,
    /// hidden while the mouse is in use (<see cref="InputMode"/>). The object stays active, so where the highlight is
    /// (and the checks that read it) doesn't change.
    /// </summary>
    public sealed class KeyFrame : MonoBehaviour
    {
        private CanvasGroup? _group;

        /// <summary>Whether the frame is drawn now (highlight mode), for checks.</summary>
        public bool Shown => _group != null && _group.alpha > 0.5f;

        /// <summary>
        /// The Highlight controller style's frame is out on the buttons around a list (PadFocus): the list's own frame hides
        /// meanwhile, so one frame shows.
        /// </summary>
        public static void SetSuppressed(bool on)
        {
            if (_suppressed == on) return;
            _suppressed = on;
            SuppressedChanged?.Invoke();
        }
        private static bool _suppressed;
        private static event Action? SuppressedChanged;

        private void OnEnable()
        {
            // A CanvasGroup on the frame itself: it covers graphics added under it later (the grading desk draws its four
            // bars after adding this) and leaves each Graphic's enabled alone.
            if (_group == null && !TryGetComponent(out _group)) _group = gameObject.AddComponent<CanvasGroup>();
            _group!.blocksRaycasts = false;
            _group.interactable = false;
            InputMode.Changed += Apply;
            SuppressedChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            InputMode.Changed -= Apply;
            SuppressedChanged -= Apply;
        }

        private void Apply()
        {
            if (_group != null) _group.alpha = InputMode.Pointer || _suppressed ? 0 : 1;
        }
    }
}

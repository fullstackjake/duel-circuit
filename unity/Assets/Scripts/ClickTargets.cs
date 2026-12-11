using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>One thing the pointer could click: its handler (click, drag or Selectable), its rect and its centre on screen.</summary>
    public readonly struct ClickTarget
    {
        public readonly Component Handler;
        public readonly RectTransform Rect;
        public readonly Vector2 Center;

        public ClickTarget(Component handler, RectTransform rect, Vector2 center)
        {
            Handler = handler;
            Rect = rect;
            Center = center;
        }
    }

    /// <summary>A thing the frame may rest on though nothing clicks it (a tooltip's box): A clicks nothing there.</summary>
    public interface IPadStop { }

    /// <summary>Add beside a TipOnHover on an unclickable box (it needs a raycast target): the Highlight frame may rest there (C4c).</summary>
    public sealed class PadHoverStop : MonoBehaviour, IPadStop { }

    /// <summary>
    /// The clickable things on screen, as the controller's d-pad finds them (<see cref="ControllerSupport"/>'s jump, the
    /// Highlight style's <see cref="PadFocus"/>): anything with a click, drag or button handler that is actually visible at
    /// its centre (the topmost thing there is under it: not covered by another screen, not scrolled out of a mask).
    /// Found once a frame at most (<c>FindObjectsByType</c> plus a raycast each), and again after <see cref="Invalidate"/> (a press).
    /// </summary>
    public static class ClickTargets
    {
        private static readonly List<ClickTarget> Cache = new List<ClickTarget>();
        private static int _frame = -1;
        private static readonly HashSet<Component> Seen = new HashSet<Component>();
        private static readonly List<RaycastResult> Hits = new List<RaycastResult>();

        /// <summary>Forget this frame's list (something was pressed: the screen may change before the next look).</summary>
        public static void Invalidate() { _frame = -1; _underFrame = -1; Version++; }

        /// <summary>How many times the list was forgotten (a screen's own cache of its clickables goes with it: DeckEditor.Pad).</summary>
        public static int Version { get; private set; }

        public static IReadOnlyList<ClickTarget> Find()
        {
            if (_frame == Time.frameCount) return Cache;
            _frame = Time.frameCount;
            Fill(Cache, null);
            return Cache;
        }

        private static readonly List<ClickTarget> Under = new List<ClickTarget>();
        private static int _underFrame = -1;
        private static Transform? _underRoot;

        /// <summary>
        /// The same, only the things under <paramref name="root"/> (the screen in front): the raycasts are done for those alone,
        /// not for every card of the board behind it.
        /// </summary>
        public static IReadOnlyList<ClickTarget> FindUnder(Transform root)
        {
            if (_underFrame == Time.frameCount && _underRoot == root) return Under;
            _underFrame = Time.frameCount;
            _underRoot = root;
            Fill(Under, root);
            return Under;
        }

        private static void Fill(List<ClickTarget> into, Transform? root)
        {
            into.Clear();
            Seen.Clear();
            var events = EventSystem.current;
            if (events == null) return;
            foreach (var graphic in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                if (!graphic.raycastTarget || !graphic.isActiveAndEnabled) continue;
                if (root != null && !graphic.transform.IsChildOf(root)) continue;
                // Unity objects need explicit null checks (a destroyed object isn't C# null).
                Component? handler = graphic.GetComponentInParent<IPointerClickHandler>() as Component;
                if (handler == null) handler = graphic.GetComponentInParent<IBeginDragHandler>() as Component;
                if (handler == null) handler = graphic.GetComponentInParent<Selectable>();
                // A stop (C4c): a tooltip's box nothing clicks, which the frame may rest on (the parked pointer shows its tip). The
                // nearer of the stop and the handler wins: a stop inside a scroll view or a clickable row is still its own target.
#if ENABLE_INPUT_SYSTEM
                if (PadFocus.DebugPadMutant != "x:nostop")
#endif
                {
                    var stop = graphic.GetComponentInParent<IPadStop>() as Component;
                    if (stop != null && (handler == null || stop.transform.IsChildOf(handler.transform))) handler = stop;
                }
                if (handler == null || !Seen.Add(handler)) continue;
                var rt = (RectTransform)handler.transform;
                var center = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                if (center.x < 0 || center.y < 0 || center.x > Screen.width || center.y > Screen.height) continue;
                // Only things the cursor could actually click there (not covered by another screen).
                Hits.Clear();
                if (_probe == null || _probe.currentInputModule != events.currentInputModule) _probe = new PointerEventData(events);
                _probe.position = center;
                events.RaycastAll(_probe, Hits);
                if (Hits.Count > 0 && Hits[0].gameObject.transform.IsChildOf(handler.transform)) into.Add(new ClickTarget(handler, rt, center));
            }
        }
        private static PointerEventData? _probe;
    }
}

using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Highlight style on an ArrowNav screen (the shop, the Recipe Book, the Trader...): the list's own highlight takes
    /// the d-pad as before, the stick and a held d-pad step it too (<see cref="ArrowNav.Inject"/>); a fresh move that stays
    /// put at the list's edge (<see cref="ArrowNav.EdgeFrame"/>) sends the frame out to the buttons around the list (Back,
    /// Buy, Build...), and a move from there that leads into the list goes back in. The right stick scrolls a list.
    /// </summary>
    public sealed partial class PadFocus
    {
        /// <summary>For checks: the frame is out on the buttons around an ArrowNav list.</summary>
        public static bool DebugListOut => Driving && _instance!._listOut;

        /// <summary>ArrowNav's arrows run y down; PadFocus's directions y up.</summary>
        private static Vector2Int ToArrow(Vector2Int dir) => new Vector2Int(dir.x, -dir.y);

        /// <summary>The list has the pad: its edge, then the stick's tilt and every held repeat handed to it.</summary>
        private void ListUpdate(Gamepad pad, Vector2Int dir, bool freshDpad)
        {
            int frame = Time.frameCount;
            _current = null;
            // Last frame's fresh pad move stayed put at the list's edge: out to the buttons around it.
            if (ArrowNav.EdgeFrame == frame - 1 && _repeatFrame != frame - 1)
            {
                HandOff(ArrowNav.EdgeMove);
                if (_listOut) { ArrowNav.SuspendPad(frame); return; }
            }
            float now = Time.unscaledTime;
            if (dir != _holdDir && dir != Vector2Int.zero) _listCount = ListRows();
            bool dpadHeld = pad.dpad.up.isPressed || pad.dpad.down.isPressed || pad.dpad.left.isPressed || pad.dpad.right.isPressed;
            if (dir != _holdDir || (freshDpad && dir != Vector2Int.zero))
            {
                _holdDir = dir;
                if (dir == Vector2Int.zero) return;
                _holdStart = now;
                _nextRepeat = now + RepeatDelay;
                // The d-pad's press is the list's own (ArrowNav reads it); the stick's tilt is handed over.
                if (!dpadHeld) ArrowNav.Inject(ToArrow(dir));
            }
            else if (dir != Vector2Int.zero && now >= _nextRepeat)
            {
                ArrowNav.Inject(ToArrow(dir));
                _repeatFrame = frame;
                // 10 a second; 20 a second after 1.2 s in a list of 40 or more (as everywhere else).
                bool fast = _listCount >= LongList && _nextRepeat - _holdStart >= FastAfter - 0.0001f;
                _nextRepeat += fast ? FastStep : RepeatStep;
                if (_nextRepeat < now) _nextRepeat = now + RepeatStep;
            }
        }

        private int _listCount;

        /// <summary>How many things the list has (the step helpers count them, across its pages).</summary>
        private int ListRows() => ArrowNav.ListCount; // (as the list's own step helpers last counted it, every page included)

        /// <summary>From the list's edge that way to the nearest button around it (none that way: the list keeps the pad).</summary>
        private void HandOff(Vector2Int arrowMove)
        {
            var d = new Vector2(arrowMove.x, -arrowMove.y);
            ClickTargets.Invalidate();
            _itemsFrame = -1;
            BuildItems();
            var origin = ListOrigin(d);
            int best = Search(origin, d, i => !IsListItem(_items[i].Rt) && _items[i].Shown);
            if (best < 0) return;
            _listOut = true;
            FocusItem(best, animate: false);
            _moves++;
        }

        /// <summary>
        /// A thing of the list (a row or a tile: something clicked, not a button), which the list's own highlight reaches.
        /// </summary>
        private static bool IsListItem(RectTransform rt) => rt != null && rt.TryGetComponent<ArrowNavRow>(out _);

        /// <summary>Where the list's highlight is (its gold frame), else its row farthest that way, else the screen's middle.</summary>
        private Vector2 ListOrigin(Vector2 d)
        {
            var root = FrontScreen.Root;
            if (root != null)
                foreach (var frame in root.GetComponentsInChildren<KeyFrame>())
                    if (frame.isActiveAndEnabled && frame.transform is RectTransform rt) return CenterOf(rt);
            int far = -1;
            float best = float.MinValue;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!IsListItem(_items[i].Rt)) continue;
                float along = Vector2.Dot(_items[i].Center, d);
                if (along > best) { best = along; far = i; }
            }
            return far >= 0 ? _items[far].Center : new Vector2(UnityEngine.Screen.width / 2f, UnityEngine.Screen.height / 2f);
        }

        /// <summary>The right stick scrolls the list or text the focus is in (an ArrowNav list: the one its highlight is in).</summary>
        private void ScrollByStick(Gamepad pad)
        {
            float y = pad.rightStick.ReadValue().y;
            if (Mathf.Abs(y) < 0.2f) return;
            // A screen whose right stick scrolls a text of its own from anywhere (the deck editor's card text): not twice (C3).
            if (FrontScreen.Root is RectTransform own && OwnStickScrollers.Contains(own) && !DebugStickBoth) return;
            RectTransform? at = FrontScreen.Kind == PadKind.List && !_listOut ? ArrowNav.FrontProbe : _current;
            if (at == null) return;
            var scroll = at.GetComponentInParent<ScrollRect>();
            if (scroll == null) scroll = at.GetComponentInChildren<ScrollRect>();
            if (scroll == null || scroll.content == null || !scroll.vertical) return;
            var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            // Up shows what's above: the content goes down. Full tilt: 1400 reference px a second.
            MoveContent(scroll, view, new Vector2(0, -y * 1400f * Time.unscaledDeltaTime));
            DebugScrolled++;
            // The focus never stays on a row scrolled out of the window: it moves to the nearest one fully in view (A acts on
            // what the frame shows).
            if (_current == null || !_current.IsChildOf(scroll.content) || FullyIn(_current, view)) return;
            ClickTargets.Invalidate();
            _itemsFrame = -1;
            BuildItems();
            var from = CenterOf(_current);
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < _items.Count; i++)
            {
                var rt = _items[i].Rt;
                if (!rt.IsChildOf(scroll.content) || !FullyIn(rt, view)) continue;
                float d = (_items[i].Center - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best >= 0) FocusItem(best, animate: true, scroll: false);
        }

        /// <summary>Whether a thing lies wholly inside a scroll view's window.</summary>
        private static bool FullyIn(RectTransform rt, RectTransform view)
        {
            var b = RectTransformUtility.CalculateRelativeRectTransformBounds(view, rt);
            var r = view.rect;
            return b.min.y >= r.yMin - 0.5f && b.max.y <= r.yMax + 0.5f;
        }

        /// <summary>For checks: frames the right stick scrolled something.</summary>
        public static int DebugScrolled { get; private set; }

        private static readonly HashSet<RectTransform> OwnStickScrollers = new HashSet<RectTransform>();
        /// <summary>For checks: the opt-out ignored (the stick scrolls the framed item's list as well as the screen's own text).</summary>
        internal static bool DebugStickBoth;

        /// <summary>A screen whose right stick scrolls something of its own from anywhere (the deck editor's card text): the frame's list isn't also scrolled.</summary>
        public static void StickScrollsOwn(RectTransform owner)
        {
            if (owner != null) OwnStickScrollers.Add(owner);
        }
    }
}
#endif

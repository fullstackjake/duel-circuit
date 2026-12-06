using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The in-game on-screen keyboard of the Highlight controller style (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md E.5, C4a):
    /// a 1000 x 430 overlay at the bottom centre, the text's preview and 4 rows of 10 keys (a-z, 0-9, space, - ' .), Shift beside
    /// the preview. A on a text field (<see cref="PadFocus"/>) or X on a Picker's search opens it. It is a <see cref="PadKind.Frame"/>
    /// screen of its own, so the focus frame, the repeat and the mouse hiding it are PadFocus's. A types the focused key (a click
    /// through the virtual mouse, so a mouse click does the same), X backspace, Y a space, LB / RB move the caret, Start is Done,
    /// B Cancel (the text the target had when it opened comes back). A physical keyboard keeps typing into the overlay.
    /// While it is open <see cref="Picker.AnyOpen"/> is true: nothing under it acts.
    /// </summary>
    public sealed class PadKeyboard : MonoBehaviour, IPadScreen
    {
        public const float Width = 1000, Height = 430, KeyW = 88, KeyH = 72, Gap = 6, Bottom = 38;
        public const int SortOrder = 90, Columns = 10, Rows = 4;
        /// <summary>The keys, row by row; a space is the Space key.</summary>
        private static readonly string[] Layout = { "abcdefghij", "klmnopqrst", "uvwxyz-'. ", "1234567890" };

        public static PadKeyboard? Current { get; private set; }
        public static bool IsOpen => Current != null;
        /// <summary>Open, or closed this frame (the key that closed it is its own: nothing else reads it).</summary>
        public static bool Busy => Current != null || ClosedFrame == Time.frameCount;
        /// <summary>The frame the keyboard last closed on (<see cref="Picker.AnyOpen"/> waits a frame, as for a Picker).</summary>
        /// <summary>For checks (`-padcheck -padmutant nokeyboard`): the keyboard never opens, to show the rows that need it fail.</summary>
        internal static bool DebugDisabled;
        /// <summary>For checks (`-padmutant nomodal`): <see cref="Picker.AnyOpen"/> ignores the keyboard.</summary>
        internal static bool DebugNoModal;
        /// <summary>For checks: where a key is, as (row, column); (-1, 0) for Shift.</summary>
        public static (int r, int c) CellOf(string name)
        {
            if (name == "shift") return (-1, 0);
            char ch = name == "space" ? ' ' : name[0];
            for (int r = 0; r < Rows; r++) { int c = Layout[r].IndexOf(ch); if (c >= 0) return (r, c); }
            return (-2, 0);
        }
        public static int ClosedFrame { get; private set; } = -10;
        public RectTransform? Root => _root;
        public RectTransform Owner => _root!;

        // ---- Opening ----------------------------------------------------------------------------------------------------

        /// <summary>Opens the keyboard on a text field (its text, its events); false when it can't (Cursor style, already open).</summary>
        public static bool OpenField(InputField field)
        {
            if (DebugDisabled || field == null || IsOpen || PadSettings.Style != PadStyle.Highlight) return false;
            string label = field.placeholder is Text hint ? hint.text : "";
            // A field that has the physical keyboard lets go of it (the overlay types now); its end-edit event is the physical one's.
            if (field.isFocused) field.DeactivateInputField();
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == field.gameObject) EventSystem.current.SetSelectedGameObject(null!);
            return Begin(label, () => field.text, v => field.text = v, text => { field.onSubmit.Invoke(text); field.onEndEdit.Invoke(text); }, 0, field.gameObject);
        }

        /// <summary>Opens it on a text that is not an InputField (a Picker's search): <paramref name="set"/> gets every edit.</summary>
        public static bool OpenText(string placeholder, Func<string> get, Action<string> set, int maxLength)
        {
            if (DebugDisabled || IsOpen || PadSettings.Style != PadStyle.Highlight) return false;
            return Begin(placeholder, get, set, null, maxLength, null);
        }

        private static bool Begin(string placeholder, Func<string> get, Action<string> set, Action<string>? done, int max, GameObject? target)
        {
            var go = new GameObject("PadKeyboard");
            var owner = PadFocus.FrontRoot;
            var kb = go.AddComponent<PadKeyboard>();
            kb._ownerRoot = owner;
            kb._ownerKey = PadFocus.CurrentKey;
            kb._get = get;
            kb._set = set;
            kb._done = done;
            kb._max = max;
            kb._target = target;
            kb._placeholder = placeholder;
            kb._original = get() ?? "";
            kb._text = kb._original;
            kb._caret = kb._text.Length;
            Current = kb;
            kb.Build();
            PadFocus.Register(kb);
            kb._legendBefore = ControllerSupport.Legend;
            ControllerSupport.Legend = kb.PadLegend;
            kb.ShowText();
            return true;
        }

        // ---- State ------------------------------------------------------------------------------------------------------

        private RectTransform? _root, _ownerRoot, _shiftKey;
        private string _ownerKey = "", _original = "", _text = "", _placeholder = "";
        private int _caret, _max, _col = Columns - 1;
        private bool _shift, _closed;
        private Func<string> _get = null!;
        private Action<string> _set = null!;
        private Action<string>? _done;
        private GameObject? _target;
        private string? _legendBefore;
        private Text? _preview;
        private readonly RectTransform?[,] _cells = new RectTransform?[Rows, Columns];
        private readonly Text?[,] _labels = new Text?[Rows, Columns];
        private readonly List<(string key, RectTransform rt)> _items = new List<(string key, RectTransform rt)>();
        private Image? _shiftFill;
        private float _bsHeld, _bsNext;

        /// <summary>For checks: the preview's text (the caret as a bar), the real text and the caret, whether Shift is on.</summary>
        public string DebugText => _text;
        public int DebugCaret => _caret;
        public bool DebugShift => _shift;
        public string DebugPreview => _preview != null ? _preview.text : "";
        public RectTransform? DebugPanel => _root != null && _root.childCount > 1 ? (RectTransform)_root.GetChild(1) : null;
        public IReadOnlyList<(string key, RectTransform rt)> DebugKeys => _items;
        public string DebugOriginal => _original;
        /// <summary>For checks: a key by its label ("a", "space", "shift").</summary>
        public RectTransform? DebugKey(string name) => _items.Find(i => i.key == "k:" + name).rt;
        /// <summary>For checks: the key's drawn label.</summary>
        public static string DebugLabelOf(RectTransform key) => key.GetComponentInChildren<Text>().text;

        // ---- The overlay ------------------------------------------------------------------------------------------------

        private void Build()
        {
            var T = UiTheme.Current;
            _root = Ui.Overlay(transform, "PadKeyboard", SortOrder);
            // A dim over the whole screen: a click on it does nothing, and nothing under it is reached.
            var dim = Ui.Stretched("Dim", _root, Vector2.zero, Vector2.one);
            Ui.Image(dim, T.Scrim.WithAlpha(0.35f));
            Ui.Clickable(dim, null);
            var panel = Ui.Rect("Panel", _root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0);
            panel.pivot = new Vector2(0.5f, 0);
            panel.anchoredPosition = new Vector2(0, Bottom); // (the hint strip sits under it)
            panel.sizeDelta = new Vector2(Width, Height);
            Ui.Image(panel, T.PanelDeep);
            Ui.Clickable(panel, null); // (a click between the keys is nothing)

            float gridW = Columns * KeyW + (Columns - 1) * Gap, x0 = (Width - gridW) / 2f;
            // The preview, and Shift at its right end.
            var box = Ui.Box(panel, x0, 14, gridW - KeyW - Gap, KeyH);
            Ui.Image(box, T.Well);
            var textRt = Ui.Box(box, 14, 0, box.sizeDelta.x - 28, KeyH);
            _preview = Ui.Text(textRt, "", 32, T.Text, TextAnchor.MiddleLeft);
            _preview.supportRichText = false;
            _preview.horizontalOverflow = HorizontalWrapMode.Overflow;
            _preview.verticalOverflow = VerticalWrapMode.Truncate;
            _shiftKey = MakeKey(panel, x0 + gridW - KeyW, 14, "Shift", "shift", ToggleShift, out _shiftFill, out _);
            _items.Add(("k:shift", _shiftKey));

            float y0 = 14 + KeyH + 8;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    char ch = Layout[r][c];
                    string name = ch == ' ' ? "space" : ch.ToString();
                    int rr = r, cc = c;
                    var rt = MakeKey(panel, x0 + c * (KeyW + Gap), y0 + r * (KeyH + Gap), ch == ' ' ? "Space" : ch.ToString(), name, () => Press(Layout[rr][cc]), out _, out var label);
                    _cells[r, c] = rt;
                    _labels[r, c] = label;
                    _items.Add(("k:" + name, rt));
                }
            PadFocus.Zones(_root, new PadZone { Id = "keys", Area = _root, Items = () => _items, Start = () => "k:a" });
        }

        private RectTransform MakeKey(Transform parent, float x, float y, string label, string name, Action click, out Image fill, out Text text)
        {
            var T = UiTheme.Current;
            var rt = Ui.Box(parent, x, y, KeyW, KeyH);
            rt.name = "Key " + name;
            fill = Ui.Image(rt, T.Button);
            Ui.Clickable(rt, () => { Sounds.Play("click", 0.6f); click(); }, style: HoverStyle.Button);
            text = Ui.Text(rt, label, 34, T.Text);
            text.font = Typography.Font(Face.Condensed);
            text.raycastTarget = false;
            // A long word (Space, Shift) shrinks until it fits inside the key with a margin each side.
            int size = label.Length > 1 ? 26 : 34;
            while (size > 12 && Ui.LineWidth(label, text.font, size) > KeyW - 16) size--;
            text.fontSize = size;
            return rt;
        }

        // ---- Editing ----------------------------------------------------------------------------------------------------

        private void Press(char ch)
        {
            if (_closed) return;
            string s = ch.ToString();
            if (_shift && char.IsLetter(ch)) s = s.ToUpperInvariant();
            if (_shift) SetShift(false);
            Insert(s);
        }

        private void Insert(string s)
        {
            if (_max > 0 && _text.Length + s.Length > _max) return;
            Apply(_text.Insert(_caret, s), _caret + s.Length);
        }

        private void Backspace()
        {
            if (_caret <= 0) return;
            Apply(_text.Remove(_caret - 1, 1), _caret - 1);
        }

        private void Delete()
        {
            if (_caret >= _text.Length) return;
            Apply(_text.Remove(_caret, 1), _caret);
        }

        private void MoveCaret(int by)
        {
            _caret = Mathf.Clamp(_caret + by, 0, _text.Length);
            ShowText();
        }

        /// <summary>The text changes: the target gets it (its own value-changed events run, as for physical typing).</summary>
        private void Apply(string text, int caret)
        {
            _set(text);
            string now = _get() ?? "";
            _text = now;
            _caret = Mathf.Clamp(caret, 0, now.Length);
            ShowText();
        }

        private void ToggleShift() => SetShift(!_shift);

        private void SetShift(bool on)
        {
            _shift = on;
            var T = UiTheme.Current;
            if (_shiftFill != null) _shiftFill.color = on ? T.TabOn : T.Button;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                    if (_labels[r, c] is Text t && char.IsLetter(Layout[r][c])) t.text = on ? char.ToUpperInvariant(Layout[r][c]).ToString() : Layout[r][c].ToString();
        }

        /// <summary>The preview: the text with a bar at the caret, cut to what fits (the part nearest the caret stays).</summary>
        private void ShowText()
        {
            if (_preview == null) return;
            var T = UiTheme.Current;
            string shown = _text.Insert(Mathf.Clamp(_caret, 0, _text.Length), "|");
            float room = ((RectTransform)_preview.transform).rect.width;
            int bar = Mathf.Clamp(_caret, 0, _text.Length);
            while (shown.Length > 2 && Ui.LineWidth(shown, _preview.font, _preview.fontSize) > room)
            {
                if (bar > shown.Length / 2) { shown = shown.Substring(1); bar--; }
                else shown = shown.Substring(0, shown.Length - 1);
            }
            if (_text.Length == 0 && _placeholder.Length > 0)
            {
                _preview.text = "|  " + _placeholder;
                _preview.color = T.TextFaint;
            }
            else
            {
                _preview.text = shown;
                _preview.color = T.Text;
            }
        }

        // ---- Closing ----------------------------------------------------------------------------------------------------

        /// <summary>Start: the text stays and the target's end-of-edit events run.</summary>
        public void Done()
        {
            if (_closed) return;
            var done = _done;
            var text = _text;
            Close();
            done?.Invoke(text);
        }

        /// <summary>B: the text the target had when the keyboard opened comes back.</summary>
        public void Cancel()
        {
            if (_closed) return;
            if (_text != _original) _set(_original);
            Close();
        }

        private void Close()
        {
            _closed = true;
            if (_root != null)
            {
                PadFocus.Unregister(this);
                PadFocus.Clear(_root);
            }
            if (ReferenceEquals(ControllerSupport.Legend, PadLegend)) ControllerSupport.Legend = _legendBefore;
            if (Current == this) Current = null;
            ClosedFrame = Time.frameCount;
            // The frame goes back to what it was on (the field, the Picker), by its stable key.
            if (_ownerRoot != null && _ownerKey.Length > 0) PadFocus.FocusKey(_ownerRoot, _ownerKey);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        // ---- The pad ----------------------------------------------------------------------------------------------------

        public bool PadMove(Vector2Int dir, bool repeat)
        {
            var cur = PadFocus.Current;
            if (cur == null) return true;
            int r = -1, c = -1;
            for (int i = 0; i < Rows && r < 0; i++)
                for (int j = 0; j < Columns; j++)
                    if (_cells[i, j] == cur) { r = i; c = j; break; }
            RectTransform? to = null;
            if (r < 0)
            {
                // Shift sits above the last column: Down goes back to the column the frame left.
                if (dir.y < 0) to = _cells[0, _col];
            }
            else
            {
                _col = c;
                if (dir.x < 0 && c > 0) to = _cells[r, c - 1];
                else if (dir.x > 0 && c < Columns - 1) to = _cells[r, c + 1];
                else if (dir.y < 0 && r < Rows - 1) to = _cells[r + 1, c];
                else if (dir.y > 0) to = r > 0 ? _cells[r - 1, c] : _shiftKey;
            }
            if (to != null) PadFocus.FocusIfItem(to);
            return true; // (the edges stop; nothing under the overlay is reached)
        }

        public bool PadButton(PadAction action)
        {
            switch (action)
            {
                case PadAction.Select: return false; // A: a click on the focused key (the virtual mouse), as the mouse does
                case PadAction.RightClick: Backspace(); break;
                case PadAction.Extra: Insert(" "); break;
                case PadAction.PagePrev: MoveCaret(-1); break;
                case PadAction.PageNext: MoveCaret(+1); break;
                case PadAction.Pause: Done(); break;
                case PadAction.Back: Cancel(); break;
            }
            return true; // every other button acts on nothing under the overlay
        }

        public string? PadLegend => ControllerBindings.Cached("keyboard", () =>
            $"{ControllerBindings.Label(PadAction.Select)}  type  ·  {ControllerBindings.Label(PadAction.RightClick)}  backspace  ·  {ControllerBindings.Label(PadAction.Extra)}  space  ·  "
            + $"{ControllerBindings.Label(PadAction.PagePrev)} / {ControllerBindings.Label(PadAction.PageNext)}  caret  ·  {ControllerBindings.Label(PadAction.Pause)}  done  ·  {ControllerBindings.Label(PadAction.Back)}  cancel");

        // ---- Each frame: a physical keyboard, and the target going away --------------------------------------------------

        private void Update()
        {
            if (_closed) return;
            // The style switched (L3), or the field is gone (its screen closed): done, the text stays.
            if (PadSettings.Style != PadStyle.Highlight || (_target != null && !_target.activeInHierarchy) || (_ownerRoot != null && !_ownerRoot.gameObject.activeInHierarchy)) { Done(); return; }
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null || !k.enabled) return;
            if (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) { Done(); return; }
            if (k.escapeKey.wasPressedThisFrame) { Cancel(); return; }
            if (k.leftArrowKey.wasPressedThisFrame) MoveCaret(-1);
            if (k.rightArrowKey.wasPressedThisFrame) MoveCaret(+1);
            if (k.homeKey.wasPressedThisFrame) MoveCaret(-_text.Length);
            if (k.endKey.wasPressedThisFrame) MoveCaret(_text.Length);
            if (k.deleteKey.wasPressedThisFrame) Delete();
            // Backspace, with the repeat a real field has.
            if (k.backspaceKey.wasPressedThisFrame) { Backspace(); _bsHeld = Time.unscaledTime; _bsNext = _bsHeld + 0.4f; }
            else if (k.backspaceKey.isPressed && Time.unscaledTime >= _bsNext) { Backspace(); _bsNext += 0.05f; }
#endif
        }

        private void OnEnable()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in InputSystem.devices) if (device is Keyboard k) k.onTextInput += OnText;
#endif
        }

        private void OnDisable()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in InputSystem.devices) if (device is Keyboard k) k.onTextInput -= OnText;
#endif
        }

        private void OnText(char ch)
        {
            if (_closed || char.IsControl(ch)) return;
            Insert(ch.ToString());
        }
    }
}

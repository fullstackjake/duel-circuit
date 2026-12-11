using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The day chip of the week at Gus's (docs/dev/CALENDAR-SPEC-2026-12-01.md 3.7 and section 10): the weekday ("FRI", Label,
    /// bold, T.Gold), the day's name (Small, cut to fit), four 10 px pips (lit T.Gold = time left, hollow T.TextFaint = spent),
    /// an "ON" mark (Caption, T.Good) while an event holds a spent day, and its tooltip. A new day shown plays the turn on it:
    /// the text fades to CLOSED (Label, T.Sign) for 0.4 s then the new day, the pips refill one by one over 0.4 s, a 3 px gold
    /// ring pulses twice over 2 s, then a NEW DAY tag (Caption, T.Gold on T.Deep) stays on its top-right corner until the
    /// player's next input. Any input skips the animation. Pure presentation: it reads nothing and writes nothing.
    /// The parts of the day (docs/dev/DAYTIME-SPEC-2026-12-02.md 13.1): the slot's name under the day's name (Caption,
    /// T.TextMuted; hidden while slots are off), as many pips as the day's time (right-aligned), and the next pip to go in the
    /// slot's pip colour.
    /// </summary>
    public sealed class CalendarChip : MonoBehaviour
    {
        public const float Width = 260, Height = 46;

        private RectTransform _box = null!, _ring = null!, _tag = null!;
        private Text _weekday = null!, _name = null!, _on = null!, _slot = null!;
        private RectTransform _text = null!;
        private readonly List<RectTransform> _pipBoxes = new List<RectTransform>();
        private readonly List<Image> _pips = new List<Image>();
        private readonly List<Image> _hollows = new List<Image>();
        private TipOnHover _tip = null!;
        private CanvasGroup _textGroup = null!, _ringGroup = null!;
        private Coroutine? _turn;
        private (string weekday, string name, int lit, bool on) _shown;
        private string _slotLine = "";
        private Color? _pipColour;

        /// <summary>For checks: what the chip shows ("WED · Trade Night"), lit pips, the ON mark, the tag, the ring, a turn playing.</summary>
        public string DebugText => $"{_shown.weekday} · {_shown.name}";
        public int DebugLit => _shown.lit;
        public bool DebugOn => _on != null && _on.gameObject.activeSelf;
        public bool DebugNewDayTag => _tag != null && _tag.gameObject.activeSelf;
        public bool DebugRingSeen { get; private set; }
        public bool DebugFlipSeen { get; private set; }
        /// <summary>For checks: the last turn's CLOSED had the chip's full height (no slot line under it, the name box 46 tall).</summary>
        public bool DebugClosedClean { get; private set; }
        public bool Playing => _turn != null;
        public string DebugTip => _tip == null ? "" : $"{_tip.Title} | {_tip.Body}";
        public RectTransform Box => _box;
        /// <summary>For checks: the slot line shown ("" while hidden), the pips drawn, the colour of the next pip to go (null: gold).</summary>
        public string DebugSlot => _slot != null && _slot.gameObject.activeSelf ? _slot.text : "";
        public int DebugPips => _pips.Count;
        public Color? DebugNextPipColour => _shown.lit > 0 && _shown.lit <= _pips.Count ? _pips[_shown.lit - 1].color : (Color?)null;
        /// <summary>For checks: the slot line's and the name's boxes (canvas layout checks).</summary>
        public Text SlotText => _slot;
        public Text NameText => _name;

        /// <summary>For checks: the boxes inside the chip (chip space, y down): the name, the slot line, ON, and each pip.</summary>
        public List<(string what, Rect box)> DebugBoxes()
        {
            Rect R(RectTransform rt) => new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y, rt.sizeDelta.x, rt.sizeDelta.y);
            var boxes = new List<(string, Rect)> { ("name", R(_name.rectTransform)), ("on", R(_on.rectTransform)) };
            if (_slot.gameObject.activeSelf) boxes.Add(("slot", R(_slot.rectTransform)));
            for (int i = 0; i < _pipBoxes.Count; i++) boxes.Add(($"pip{i + 1}", R(_pipBoxes[i])));
            return boxes;
        }

        /// <summary>For checks: the day drawn again with <paramref name="pips"/> pips and <paramref name="slotLine"/> (the widest case), the rest as shown.</summary>
        public void DebugRedraw(int pips, string slotLine, bool on) =>
            Set(_shown.weekday, _shown.name, Mathf.Min(_shown.lit, pips), on, _tip.Title, _tip.Body, slotLine, pips, _pipColour);

        /// <summary>Builds the chip at (x, y) in <paramref name="parent"/>'s 1920x1080 space, in the current theme.</summary>
        public static CalendarChip Create(RectTransform parent, float x, float y)
        {
            var T = UiTheme.Current;
            var box = Ui.Box(parent, x, y, Width, Height);
            box.name = "DayChip";
            var chip = box.gameObject.AddComponent<CalendarChip>();
            chip._box = box;
            Ui.Image(box, T.Panel);
            // The ring: four 3 px gold edges just outside the chip, faded in and out by the turn.
            chip._ring = Ui.Box(box, -5, -5, Width + 10, Height + 10);
            chip._ring.name = "Ring";
            chip._ringGroup = chip._ring.gameObject.AddComponent<CanvasGroup>();
            chip._ringGroup.blocksRaycasts = false;
            foreach (var (rx, ry, rw, rh) in new[] { (0f, 0f, Width + 10, 3f), (0f, Height + 7, Width + 10, 3f), (0f, 0f, 3f, Height + 10), (Width + 7, 0f, 3f, Height + 10) })
                Ui.Image(Ui.Box(chip._ring, rx, ry, rw, rh), T.Gold).raycastTarget = false;
            chip._ring.gameObject.SetActive(false);
            var text = Ui.Box(box, 0, 0, Width, Height);
            chip._text = text;
            chip._textGroup = text.gameObject.AddComponent<CanvasGroup>();
            chip._textGroup.blocksRaycasts = false;
            chip._weekday = Ui.Text(Ui.Box(text, 10, 0, 52, Height), "", TextRole.Label, T.Gold, TextAnchor.MiddleLeft);
            Typography.Strong(chip._weekday);
            chip._name = Ui.Text(Ui.Box(text, 62, 0, 130, Height), "", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            chip._slot = Ui.Text(Ui.Box(text, 62, 24, 128, 18), "", TextRole.Caption, T.TextMuted, TextAnchor.MiddleLeft);
            chip._slot.raycastTarget = false;
            // One line each (Ui.OneLine fits them): never wrapped, never clipped by their short boxes.
            chip._name.verticalOverflow = chip._slot.verticalOverflow = VerticalWrapMode.Overflow;
            chip._slot.horizontalOverflow = HorizontalWrapMode.Overflow;
            chip._slot.gameObject.SetActive(false);
            chip._on = Ui.Text(Ui.Box(box, 194, 28, 58, 16), "ON", TextRole.Caption, T.Good, TextAnchor.MiddleCenter);
            Typography.Strong(chip._on);
            chip._on.gameObject.SetActive(false);
            // (Its 16 px box is shorter than the face's line at 14: truncated, it drew nothing. One line, never clipped.)
            chip._on.verticalOverflow = VerticalWrapMode.Overflow;
            chip.BuildPips(4);
            // NEW DAY, on the top-right corner (over the chip's edge).
            chip._tag = Ui.Box(box, Width - 84, -14, 84, 22);
            chip._tag.name = "NewDay";
            Ui.Image(chip._tag, T.Deep).raycastTarget = false;
            var tagText = Ui.Text(chip._tag, "NEW DAY", TextRole.Caption, T.Gold);
            Typography.Strong(tagText);
            tagText.raycastTarget = false;
            chip._tag.gameObject.SetActive(false);
            chip._tip = box.gameObject.AddComponent<TipOnHover>();
            // The controller's Highlight frame may rest on the chip (nothing clicks it): the parked pointer shows its tooltip (C4c).
            CampaignScreen.PadStop(box);
            return chip;
        }

        /// <summary>
        /// The pips, right-aligned (x = 260 - 10 - n x 14), one per unit of the day's time (1-8). The day's name is cut to end
        /// 4 px before the first pip.
        /// </summary>
        private void BuildPips(int n)
        {
            n = Mathf.Clamp(n, 1, 8);
            if (n == _pips.Count) return;
            foreach (var b in _pipBoxes) if (b != null) Destroy(b.gameObject);
            _pipBoxes.Clear();
            _pips.Clear();
            _hollows.Clear();
            var T = UiTheme.Current;
            float x0 = Width - 10 - n * 14;
            for (int i = 0; i < n; i++)
            {
                var pipBox = Ui.Box(_box, x0 + i * 14, 14, 10, 10);
                pipBox.name = "Pip";
                var hollow = Ui.Image(pipBox, T.TextFaint);
                hollow.sprite = AlbumMaterials.Disc;
                var inner = Ui.Image(Ui.Box(pipBox, 2, 2, 6, 6), T.Panel);
                inner.sprite = AlbumMaterials.Disc;
                var lit = Ui.Image(Ui.Box(pipBox, 0, 0, 10, 10), T.Gold);
                lit.sprite = AlbumMaterials.Disc;
                hollow.raycastTarget = inner.raycastTarget = lit.raycastTarget = false;
                _hollows.Add(hollow);
                _pips.Add(lit);
                _pipBoxes.Add(pipBox);
            }
            // The day's name and the slot line end 4 px before the first pip (130 / 120 wide at four pips).
            float room = Mathf.Max(40, x0 - 4 - 62);
            ((RectTransform)_name.transform).sizeDelta = new Vector2(Mathf.Min(130, room), ((RectTransform)_name.transform).sizeDelta.y);
            // (The slot line runs under the pips, y 24-42, to the ON mark's left edge: 128 wide whatever the pips.)
            if (_tag != null) _tag.SetAsLastSibling();
        }

        /// <summary>The day as it stands now: weekday, name, lit pips (time left, 0-4), the ON mark, the tooltip.</summary>
        public void Set(string weekday, string name, int lit, bool on, string tipTitle, string tipBody) =>
            Set(weekday, name, lit, on, tipTitle, tipBody, "", _pips.Count, null);

        /// <summary>
        /// The day as it stands now, with the parts of the day: <paramref name="slotLine"/> under the name ("" hides it),
        /// <paramref name="pips"/> pips (the day's time), and the next pip to go in <paramref name="pipColour"/> (null: gold).
        /// </summary>
        public void Set(string weekday, string name, int lit, bool on, string tipTitle, string tipBody, string slotLine, int pips, Color? pipColour)
        {
            BuildPips(pips);
            _slotLine = slotLine ?? "";
            _pipColour = pipColour;
            _shown = (weekday, name, Mathf.Clamp(lit, 0, _pips.Count), on);
            _tip.Title = tipTitle;
            _tip.Body = tipBody;
            if (_turn != null) return; // the turn draws it at its end
            Draw(_shown.lit);
        }

        private void Draw(int lit)
        {
            var T = UiTheme.Current;
            _weekday.text = _shown.weekday;
            _weekday.color = T.Gold;
            Typography.Strong(_weekday);
            _name.text = _shown.name;
            _name.fontSize = UiTheme.Size(TextRole.Small);
            // With a slot line the name sits in the top half (y 4-24) and the slot under it (y 24-42); without, centred.
            bool slot = _slotLine.Length > 0;
            var nameBox = (RectTransform)_name.transform;
            nameBox.anchoredPosition = new Vector2(nameBox.anchoredPosition.x, slot ? -4 : 0);
            nameBox.sizeDelta = new Vector2(nameBox.sizeDelta.x, slot ? 20 : Height);
            Ui.OneLine(_name, UiTheme.Floor);
            _slot.gameObject.SetActive(slot);
            if (slot)
            {
                _slot.text = _slotLine;
                _slot.color = T.TextMuted;
                _slot.fontSize = UiTheme.Size(TextRole.Caption);
                Ui.OneLine(_slot, UiTheme.Floor);
            }
            for (int i = 0; i < _pips.Count; i++)
            {
                _pips[i].enabled = i < lit;
                // The next pip to go (the last lit one) takes the slot's colour.
                _pips[i].color = i == lit - 1 && _pipColour is Color c ? c : T.Gold;
            }
            _on.gameObject.SetActive(_shown.on);
        }

        /// <summary>The turn's animation (3.7 steps 1 and 2); reduced motion shows the end at once (the tag still waits).</summary>
        public void PlayTurn()
        {
            if (_turn != null) StopCoroutine(_turn);
            _turn = null;
            DebugFlipSeen = DebugRingSeen = false;
            if (FxSettings.ReducedMotion || !isActiveAndEnabled) { Finish(); return; }
            _turn = StartCoroutine(Turn());
        }

        private IEnumerator Turn()
        {
            var T = UiTheme.Current;
            // Let the opening click or key that brought the screen up go by before input can skip.
            yield return null;
            float start = Time.unscaledTime;
            // 1. CLOSED for 0.4 s (faded in), then the new day; the pips refill one by one over 0.4 s.
            _weekday.text = "";
            // CLOSED takes the whole chip's height: the slot line goes and the name box is full size until Draw.
            _slot.gameObject.SetActive(false);
            var nameBox = (RectTransform)_name.transform;
            nameBox.anchoredPosition = new Vector2(nameBox.anchoredPosition.x, 0);
            nameBox.sizeDelta = new Vector2(nameBox.sizeDelta.x, Height);
            _name.text = "CLOSED";
            DebugClosedClean = !_slot.gameObject.activeSelf && Mathf.Approximately(nameBox.sizeDelta.y, Height) && Mathf.Approximately(nameBox.anchoredPosition.y, 0);
            _name.color = T.Sign;
            _name.fontSize = UiTheme.Size(TextRole.Label);
            Typography.Strong(_name);
            foreach (var p in _pips) p.enabled = false;
            _on.gameObject.SetActive(false);
            DebugFlipSeen = true;
            for (float t = 0; t < 0.4f; t = Time.unscaledTime - start)
            {
                _textGroup.alpha = Mathf.Clamp01(t / 0.15f);
                if (SkipPressed()) { Finish(); yield break; }
                yield return null;
            }
            _textGroup.alpha = 1;
            _name.color = T.Text;
            Typography.Weight(_name, false);
            Draw(0);
            // 2. The ring pulses twice over 2 s while the pips refill.
            _ring.gameObject.SetActive(true);
            DebugRingSeen = true;
            float ringStart = Time.unscaledTime;
            for (float t = 0; t < 2f; t = Time.unscaledTime - ringStart)
            {
                int lit = t >= 0.4f ? _shown.lit : Mathf.Min(_shown.lit, Mathf.FloorToInt(t / 0.4f * Mathf.Max(1, _shown.lit)) + 1);
                for (int i = 0; i < _pips.Count; i++) _pips[i].enabled = i < lit;
                _ringGroup.alpha = Mathf.Abs(Mathf.Sin(t / 2f * Mathf.PI * 2f));
                if (SkipPressed()) { Finish(); yield break; }
                yield return null;
            }
            Finish();
        }

        /// <summary>The turn's end state: the new day drawn, the ring gone, NEW DAY on until the next input.</summary>
        private void Finish()
        {
            if (_turn != null) StopCoroutine(_turn);
            _turn = null;
            _textGroup.alpha = 1;
            _ring.gameObject.SetActive(false);
            _name.color = UiTheme.Current.Text;
            Typography.Weight(_name, false);
            Draw(_shown.lit);
            _tag.gameObject.SetActive(true);
            _tagShownAt = Time.frameCount;
        }

        private int _tagShownAt = -1;

        /// <summary>Hides NEW DAY (the player's next input on the campaign screen, or the screen closing).</summary>
        public void HideTag()
        {
            if (_turn != null) Finish();
            if (_tag != null) _tag.gameObject.SetActive(false);
        }

        private void Update()
        {
            // NEW DAY stays until the player clicks or presses anything (not the frame it appeared on).
            if (_turn == null && _tag != null && _tag.gameObject.activeSelf && Time.frameCount > _tagShownAt + 1 && AnyInput()) _tag.gameObject.SetActive(false);
        }

        private bool SkipPressed() => AnyInput();

        /// <summary>Any click, key or pad button this frame.</summary>
        public static bool AnyInput()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!device.enabled) continue;
                if (device is UnityEngine.InputSystem.Keyboard k && k.anyKey.wasPressedThisFrame) return true;
                if (device is UnityEngine.InputSystem.Mouse m && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
                if (device is UnityEngine.InputSystem.Gamepad g && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) return true;
            }
            return false;
#else
            return Input.anyKeyDown;
#endif
        }
    }
}

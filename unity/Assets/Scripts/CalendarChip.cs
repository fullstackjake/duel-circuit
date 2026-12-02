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
    /// </summary>
    public sealed class CalendarChip : MonoBehaviour
    {
        public const float Width = 260, Height = 46;

        private RectTransform _box = null!, _ring = null!, _tag = null!;
        private Text _weekday = null!, _name = null!, _on = null!;
        private readonly List<Image> _pips = new List<Image>();
        private readonly List<Image> _hollows = new List<Image>();
        private TipOnHover _tip = null!;
        private CanvasGroup _textGroup = null!, _ringGroup = null!;
        private Coroutine? _turn;
        private (string weekday, string name, int lit, bool on) _shown;

        /// <summary>For checks: what the chip shows ("WED · Trade Night"), lit pips, the ON mark, the tag, the ring, a turn playing.</summary>
        public string DebugText => $"{_shown.weekday} · {_shown.name}";
        public int DebugLit => _shown.lit;
        public bool DebugOn => _on != null && _on.gameObject.activeSelf;
        public bool DebugNewDayTag => _tag != null && _tag.gameObject.activeSelf;
        public bool DebugRingSeen { get; private set; }
        public bool DebugFlipSeen { get; private set; }
        public bool Playing => _turn != null;
        public string DebugTip => _tip == null ? "" : $"{_tip.Title} | {_tip.Body}";
        public RectTransform Box => _box;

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
            chip._textGroup = text.gameObject.AddComponent<CanvasGroup>();
            chip._textGroup.blocksRaycasts = false;
            chip._weekday = Ui.Text(Ui.Box(text, 10, 0, 52, Height), "", TextRole.Label, T.Gold, TextAnchor.MiddleLeft);
            Typography.Strong(chip._weekday);
            chip._name = Ui.Text(Ui.Box(text, 62, 0, 130, Height), "", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            chip._on = Ui.Text(Ui.Box(box, 194, 28, 58, 16), "ON", TextRole.Caption, T.Good, TextAnchor.MiddleCenter);
            Typography.Strong(chip._on);
            chip._on.gameObject.SetActive(false);
            for (int i = 0; i < 4; i++)
            {
                var pipBox = Ui.Box(box, 196 + i * 14, 14, 10, 10);
                var hollow = Ui.Image(pipBox, T.TextFaint);
                hollow.sprite = AlbumMaterials.Disc;
                var inner = Ui.Image(Ui.Box(pipBox, 2, 2, 6, 6), T.Panel);
                inner.sprite = AlbumMaterials.Disc;
                var lit = Ui.Image(Ui.Box(pipBox, 0, 0, 10, 10), T.Gold);
                lit.sprite = AlbumMaterials.Disc;
                hollow.raycastTarget = inner.raycastTarget = lit.raycastTarget = false;
                chip._hollows.Add(hollow);
                chip._pips.Add(lit);
            }
            // NEW DAY, on the top-right corner (over the chip's edge).
            chip._tag = Ui.Box(box, Width - 84, -14, 84, 22);
            chip._tag.name = "NewDay";
            Ui.Image(chip._tag, T.Deep).raycastTarget = false;
            var tagText = Ui.Text(chip._tag, "NEW DAY", TextRole.Caption, T.Gold);
            Typography.Strong(tagText);
            tagText.raycastTarget = false;
            chip._tag.gameObject.SetActive(false);
            chip._tip = box.gameObject.AddComponent<TipOnHover>();
            return chip;
        }

        /// <summary>The day as it stands now: weekday, name, lit pips (time left, 0-4), the ON mark, the tooltip.</summary>
        public void Set(string weekday, string name, int lit, bool on, string tipTitle, string tipBody)
        {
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
            Ui.OneLine(_name, UiTheme.Floor);
            for (int i = 0; i < _pips.Count; i++) _pips[i].enabled = i < lit;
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
            _name.text = "CLOSED";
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

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Sell spares (docs/dev/KEEP-COPIES-SPEC-2026-11-28.md section 3; KEEP-COPIES-UI-2026-11-28.md section 3), shared by the
    /// Grading Desk's Sell tab and Moth's van: the "Sell N spares · +DP" button with its caption and sub line, and the confirm
    /// that lists every copy it sells, grouped by card (the cards by the DP they pay, most first), with the total and the DP
    /// after. Enter sells, Esc (or the controller's back) cancels, the arrows, Page keys, Home / End and the wheel scroll the
    /// list. The list builds only the rows in view, so a thousand spares cost what a screenful does.
    /// </summary>
    public sealed class SparesConfirm
    {
        private RectTransform? _root, _viewport, _content;
        private Text? _question;
        private Action? _yes;
        private bool _isOpen;
        private int _openedFrame;
        private readonly List<(float y, float h, Action<RectTransform> build)> _rows = new List<(float, float, Action<RectTransform>)>();
        private readonly Dictionary<int, RectTransform> _built = new Dictionary<int, RectTransform>();

        public bool IsOpen => _isOpen && _root != null;
        /// <summary>For checks: the question as shown ("" when closed).</summary>
        public string Question => IsOpen && _question != null ? _question.text : "";
        /// <summary>For checks: every text in the panel (built rows only), without markup.</summary>
        public string Text => !IsOpen ? "" : string.Join("\n", _root!.GetComponentsInChildren<Text>().Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")));
        /// <summary>For checks: the list's rows (all, built or not) and how many are built now.</summary>
        public (int rows, int built) Rows => (_rows.Count, _built.Count);

        /// <summary>
        /// The button and its two lines in a Sell tab's detail at (<paramref name="x"/>, <paramref name="y"/>): the caption 26 above,
        /// the button 450 x 70, the sub line under it. Disabled with "No spares to sell" when there are none.
        /// </summary>
        public static Button Button(RectTransform detail, float x, float y, IReadOnlyList<CardCopy> spares, Collection collection, Action open)
        {
            var T = UiTheme.Current;
            int n = spares.Count, dp = spares.Sum(collection.SellPrice);
            Ui.Text(Ui.Box(detail, x, y - 26, 450, 20), "OR SELL EVERY SPARE AT ONCE", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft).raycastTarget = false;
            var button = Ui.BoxButton(detail, x, y, 450, 70, n > 0 ? $"Sell {n} spare{(n == 1 ? "" : "s")} · +{dp:N0} DP" : "No spares to sell", open, TextRole.Subhead);
            button.name = "SellSpares";
            button.targetGraphic.color = T.Button;
            var label = button.GetComponentInChildren<Text>();
            label.color = n > 0 ? T.Text : T.TextDim;
            if (n == 0)
            {
                button.interactable = false;
                var tip = button.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Sell spares";
                tip.Body = "Every copy you own is in a playset, a deck, a pick, or is the best of its version.";
            }
            Ui.Text(Ui.Box(detail, x, y + 76, 450, 20), n > 0 ? "See the whole list before anything sells." : "You hold only playsets and best versions.",
                TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft).raycastTarget = false;
            return button;
        }

        /// <summary>Opens the confirm over <paramref name="parent"/> (the screen's root); <paramref name="yes"/> sells.</summary>
        public void Open(RectTransform parent, IReadOnlyList<CardCopy> spares, Collection collection, ICardDataProvider cards, int dp, Action yes)
        {
            Close();
            var T = UiTheme.Current;
            int n = spares.Count, total = spares.Sum(collection.SellPrice);
            _root = Ui.Stretched("SellSpares", parent, Vector2.zero, Vector2.one);
            _root.SetAsLastSibling();
            Ui.Clickable((RectTransform)Ui.Image(_root, T.Scrim.WithAlpha(0.7f)).transform, Close);
            var panel = Ui.Box(_root, 360, 120, 1200, 840);
            Ui.Image(panel, T.Panel);
            Ui.Image(Ui.Box(panel, 0, 0, 1200, 4), T.Gold).raycastTarget = false;
            Ui.Text(Ui.Box(panel, 40, 24, 600, 20), "SELL SPARES", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            _question = Ui.Text(Ui.Box(panel, 40, 46, 1120, 40), n == 1 ? $"Sell 1 spare copy for {total:N0} DP?" : $"Sell {n} spare copies for {total:N0} DP?",
                TextRole.Heading, T.Text, TextAnchor.MiddleLeft);
            Typography.Strong(_question);
            Ui.Text(Ui.Box(panel, 40, 92, 1120, 48), "You keep your best 3 of each card text, the best copy of every other version, every slab and gift, every copy your decks need "
                + "or you picked, and copies at the Grading Desk.", TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            Ui.Image(Ui.Box(panel, 40, 150, 1120, 1), T.Divider).raycastTarget = false;
            var byCard = spares.GroupBy(c => c.Code).Select(g => (code: g.Key, copies: g.ToList(), dp: g.Sum(collection.SellPrice)))
                .OrderByDescending(g => g.dp).ThenBy(g => cards.Get(g.code)?.Name ?? "").ToList();
            Ui.Text(Ui.Box(panel, 40, 160, 700, 22), $"WHAT SELLS · {byCard.Count} CARD{(byCard.Count == 1 ? "" : "S")}", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            Ui.Text(Ui.Box(panel, 740, 160, 380, 22), "SELLS · KEEPS · PAYS", TextRole.Caption, T.Caption, TextAnchor.MiddleRight);
            _viewport = Ui.Box(panel, 40, 188, 1120, 520);
            Ui.Image(_viewport, new Color(0, 0, 0, 0.001f)); // theme: kept, an invisible raycast catcher for scrolling
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = Ui.Rect("List", _viewport);
            _content.anchorMin = _content.anchorMax = _content.pivot = new Vector2(0, 1);
            _content.anchoredPosition = Vector2.zero;
            var scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = _viewport;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;
            scroll.onValueChanged.AddListener(_ => BuildVisible());

            // The rows, as places and builders: a card row, then its versions; 8 px after each card.
            _rows.Clear();
            _built.Clear();
            float y = 0;
            foreach (var card in byCard)
            {
                var name = cards.Get(card.code)?.Name ?? card.code.ToString();
                int sells = card.copies.Count, keeps = collection.CopiesOf(card.code).Count - sells, pays = card.dp;
                bool texts = collection.CopiesOf(card.code).Any(c => CardDetail.CarriesOriginal(c)) || card.copies.Any(c => CardDetail.CarriesOriginal(c));
                _rows.Add((y, 36, row =>
                {
                    Ui.Image(row, T.RowB).raycastTarget = false;
                    var t = Ui.Text(Ui.Box(row, 16, 0, 680, 36), name, TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                    Typography.Strong(t);
                    Ui.OneLine(t, 16);
                    Ui.Text(Ui.Box(row, 700, 0, 110, 36), sells.ToString(), TextRole.Small, T.Text, TextAnchor.MiddleRight);
                    Ui.Text(Ui.Box(row, 820, 0, 110, 36), keeps.ToString(), TextRole.Small, T.TextMuted, TextAnchor.MiddleRight);
                    Typography.Counter(Ui.Text(Ui.Box(row, 940, 0, 164, 36), $"{pays:N0} DP", TextRole.Small, T.Gold, TextAnchor.MiddleRight));
                }));
                y += 38;
                foreach (var version in card.copies.GroupBy(c => c.IsSlab ? $"slab {c.Id}" : collection.KeyOf(c).ToString()))
                {
                    var list = version.ToList();
                    var words = CardDetail.VersionWords(list[0]) + (texts ? CardDetail.CarriesOriginal(list[0]) ? " · original text" : " · current text" : "");
                    int vdp = list.Sum(collection.SellPrice), count = list.Count;
                    _rows.Add((y, 30, row =>
                    {
                        var t = Ui.Text(Ui.Box(row, 40, 0, 650, 30), words, TextRole.Small, T.TextBody, TextAnchor.MiddleLeft);
                        t.supportRichText = true;
                        Ui.OneLine(t, 14);
                        Ui.Text(Ui.Box(row, 700, 0, 110, 30), $"×{count}", TextRole.Small, T.Text, TextAnchor.MiddleRight);
                        Typography.Counter(Ui.Text(Ui.Box(row, 940, 0, 164, 30), $"{vdp:N0} DP", TextRole.Small, T.Gold, TextAnchor.MiddleRight));
                    }));
                    y += 30;
                }
                y += 8;
            }
            _content.sizeDelta = new Vector2(1120, y);
            BuildVisible();

            Typography.Counter(Ui.Text(Ui.Box(panel, 40, 724, 620, 40), $"You get {total:N0} DP", TextRole.Heading, T.Gold, TextAnchor.MiddleLeft));
            Ui.Text(Ui.Box(panel, 40, 766, 620, 24), $"DP after: {dp + total:N0}", TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            var sell = Ui.BoxButton(panel, 680, 728, 240, 60, $"Sell {n}  (Enter)", Confirm, TextRole.Label);
            sell.targetGraphic.color = T.Primary;
            sell.GetComponentInChildren<Text>().color = T.OnAccent;
            sell.name = "SparesSell";
            var cancel = Ui.BoxButton(panel, 930, 728, 230, 60, "Cancel  (Esc)", Close, TextRole.Label);
            cancel.targetGraphic.color = T.Button;
            Ui.Text(Ui.Box(panel, 40, 806, 1120, 22), "Up/Down scroll · Enter sell · Esc cancel", TextRole.Caption, T.TextDim, TextAnchor.MiddleLeft);
            _yes = yes;
            _openedFrame = Time.frameCount;
            _isOpen = true;
            KeyConfirm.OtherOpened(); // as a KeyConfirm: the pad's back cancels it, not the screen; its select (A) confirms
        }

        /// <summary>Builds the rows in view (and a screen's worth around them), and drops the others.</summary>
        private void BuildVisible()
        {
            if (_content == null || _viewport == null) return;
            float top = _content.anchoredPosition.y - 300, bottom = _content.anchoredPosition.y + _viewport.rect.height + 300;
            for (int i = 0; i < _rows.Count; i++)
            {
                var (y, h, build) = _rows[i];
                bool want = y + h >= top && y <= bottom;
                if (want && !_built.ContainsKey(i))
                {
                    var row = Ui.Box(_content, 0, y, 1120, h);
                    build(row);
                    foreach (var g in row.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
                    _built[i] = row;
                }
                else if (!want && _built.TryGetValue(i, out var old))
                {
                    UnityEngine.Object.Destroy(old.gameObject);
                    _built.Remove(i);
                }
            }
        }

        private void ScrollBy(float dy)
        {
            if (_content == null || _viewport == null) return;
            float max = Mathf.Max(0, _content.sizeDelta.y - _viewport.rect.height);
            _content.anchoredPosition = new Vector2(0, Mathf.Clamp(_content.anchoredPosition.y + dy, 0, max));
            BuildVisible();
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            KeyConfirm.OtherClosed();
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
            _root = null;
            _viewport = _content = null;
            _yes = null;
            _rows.Clear();
            _built.Clear();
        }

        private void Confirm()
        {
            var yes = _yes;
            Close();
            yes?.Invoke();
        }

        /// <summary>For checks: the Sell button, as a click (or Enter) does.</summary>
        public void DebugConfirm() { if (IsOpen) Confirm(); }

        /// <summary>
        /// Call every frame from the screen's Update before its own keys: true while the confirm is up (the screen reads nothing
        /// else then). Enter sells, Esc or the controller's back cancels (never on the frame it opened).
        /// </summary>
        public bool Update()
        {
            if (!_isOpen) return false;
            if (_root == null || !_root.gameObject.activeInHierarchy) { Close(); return false; }
            if (Time.frameCount == _openedFrame) return true;
            float view = _viewport != null ? _viewport.rect.height : 520;
            if (ScreenKeys.Down(ScreenKey.Escape) || ScreenKeys.PadBack()) { Close(); return true; }
            if (ScreenKeys.Down(ScreenKey.Enter) || ScreenKeys.PadSelect()) { Confirm(); return true; }
            if (ScreenKeys.Down(ScreenKey.Down)) ScrollBy(30);
            if (ScreenKeys.Down(ScreenKey.Up)) ScrollBy(-30);
            if (ScreenKeys.Down(ScreenKey.PageDown)) ScrollBy(view);
            if (ScreenKeys.Down(ScreenKey.PageUp)) ScrollBy(-view);
            if (ScreenKeys.Down(ScreenKey.Home)) ScrollBy(-1e6f);
            if (ScreenKeys.Down(ScreenKey.End)) ScrollBy(1e6f);
            return true;
        }
    }

    /// <summary>The keys the Sell tabs read beside ArrowNav's arrows and Enter (Page keys, Home / End, S, F, Esc), on any enabled keyboard.</summary>
    public enum ScreenKey { Enter, Escape, Up, Down, PageUp, PageDown, Home, End, S, F }

    public static class ScreenKeys
    {
        public static bool Down(ScreenKey key)
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            {
                if (!(device is UnityEngine.InputSystem.Keyboard k) || !k.enabled) continue;
                bool down = key switch
                {
                    ScreenKey.Enter => k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame,
                    ScreenKey.Escape => k.escapeKey.wasPressedThisFrame,
                    ScreenKey.Up => k.upArrowKey.wasPressedThisFrame,
                    ScreenKey.Down => k.downArrowKey.wasPressedThisFrame,
                    ScreenKey.PageUp => k.pageUpKey.wasPressedThisFrame,
                    ScreenKey.PageDown => k.pageDownKey.wasPressedThisFrame,
                    ScreenKey.Home => k.homeKey.wasPressedThisFrame,
                    ScreenKey.End => k.endKey.wasPressedThisFrame,
                    ScreenKey.S => k.sKey.wasPressedThisFrame,
                    ScreenKey.F => k.fKey.wasPressedThisFrame,
                    _ => false,
                };
                if (down) return true;
            }
            return false;
#else
            return Input.GetKeyDown(key switch
            {
                ScreenKey.Enter => KeyCode.Return, ScreenKey.Escape => KeyCode.Escape, ScreenKey.Up => KeyCode.UpArrow, ScreenKey.Down => KeyCode.DownArrow,
                ScreenKey.PageUp => KeyCode.PageUp, ScreenKey.PageDown => KeyCode.PageDown, ScreenKey.Home => KeyCode.Home, ScreenKey.End => KeyCode.End,
                ScreenKey.S => KeyCode.S, _ => KeyCode.F,
            });
#endif
        }

        /// <summary>The controller's select (A) this frame, while the d-pad drives the highlight (as KeyConfirm reads it).</summary>
        public static bool PadSelect()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Gamepad.current != null && ControllerSupport.HighlightMode && ControllerSupport.WasPressed(PadAction.Select);
#else
            return false;
#endif
        }

        /// <summary>The controller's back button this frame.</summary>
        public static bool PadBack()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Gamepad.current != null && ControllerSupport.WasPressed(PadAction.Back);
#else
            return false;
#endif
        }
    }
}

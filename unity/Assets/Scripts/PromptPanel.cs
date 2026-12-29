using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Interactive;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Shows the decision the human player owes the engine: a title, up to six choices per page,
    /// and Confirm / Finish / Cancel when the prompt allows them. Produces the core's response bytes.
    /// </summary>
    public sealed class PromptPanel
    {
        private const int PerPage = 6;
        private const float ButtonHeight = 30f;

        /// <summary>The board's colours now (<see cref="BoardTheme"/>).</summary>
        private static BoardTheme B => BoardTheme.Current;

        private static Color Idle => B.DialogButton;
        private static readonly Color Toggled = Ui.Hex("#3D6FB5");
        private static readonly Color Picked = Ui.Hex("#3B4A33");

        private readonly RectTransform _root;
        private readonly Text _title;
        private readonly Text _detail;
        private readonly Text _status;
        private readonly Text _pageLabel;
        private readonly List<(Button button, Image image, Text label)> _slots = new List<(Button, Image, Text)>();
        private readonly Button _prev, _next, _confirm, _finish, _cancel, _showAll;
        // Turn actions ("Go to the Battle Phase", "End your turn") are pinned to the bottom row so they never page away.
        private readonly List<(Button button, Text label)> _pinned = new List<(Button, Text)>();
        private List<int> _pinnedChoices = new List<int>();

        private ChoiceSet? _set;
        /// <summary>The status line's whole sentence (Large labels may cut what shows with "…"; Standard shows it as today).</summary>
        private string _statusFull = "";
        private readonly HashSet<int> _toggled = new HashSet<int>();
        /// <summary>Order mode: the choices clicked so far, first to last.</summary>
        private readonly List<int> _ordered = new List<int>();

        /// <summary>Order mode: where a choice is in the order so far (0 first), or -1.</summary>
        public int OrderOf(int index) => _ordered.IndexOf(index);

        /// <summary>Order mode: start the order over.</summary>
        public void ResetOrder()
        {
            _ordered.Clear();
            _toggled.Clear();
            Refresh();
        }
        private List<int> _visible = new List<int>();
        private bool _filtered;
        private int _page;

        /// <summary>Raised with the response bytes once the player has decided.</summary>
        public event Action<byte[]>? Answered;

        public ChoiceSet? Current => _set;

        /// <summary>Raised after the panel redraws (a new decision, a toggled pick, a page change).</summary>
        public event Action? Refreshed;

        public PromptPanel(RectTransform root)
        {
            _root = root;
            Ui.Image(root, B.TitleStrip).Paint(t => t.TitleStrip).Edge(t => t.PaneEdge);

            _title = Ui.Text(Row("Title", 6, 40), "", TextRole.Small, B.Text, TextAnchor.UpperLeft).Paint(t => t.Text);
            Typography.Strong(_title);
            _title.supportRichText = true;
            _detail = Ui.Text(Row("Detail", 46, 18), "", TextRole.Caption, new Color(0.78f, 0.8f, 0.86f), TextAnchor.UpperLeft);
            _status = Ui.Text(Row("Status", 64, 18), "", TextRole.Caption, Ui.Hex("#FF7A7A"), TextAnchor.UpperLeft);

            for (int i = 0; i < PerPage; i++)
            {
                var rt = Row($"Choice{i}", 84 + i * (ButtonHeight + 4), ButtonHeight);
                var image = Ui.Image(rt, Idle).Paint(t => t.DialogButton).Edge(t => t.ControlEdge);
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                int slot = i;
                button.onClick.AddListener(() => ClickSlot(slot));
                UiHover.Attach(button);
                var label = Ui.Text(rt, "", TextRole.Caption, B.Text, TextAnchor.MiddleLeft).Paint(t => t.Text);
                label.rectTransform.offsetMin = new Vector2(10, 0);
                label.rectTransform.offsetMax = new Vector2(-6, 0);
                label.horizontalOverflow = HorizontalWrapMode.Wrap; // a long label wraps and its row grows (Refresh)
                _slots.Add((button, image, label));
            }

            float pagerY = 84 + PerPage * (ButtonHeight + 4) + 2;
            _prev = SmallButton("< Prev", new Vector2(0.02f, 0), new Vector2(0.24f, 0), pagerY, () => { _page--; Refresh(); });
            _pageLabel = Ui.Text(Row("Page", pagerY, 26, 0.26f, 0.5f), "", TextRole.Caption, new Color(1, 1, 1, 0.6f));
            _next = SmallButton("Next >", new Vector2(0.5f, 0), new Vector2(0.72f, 0), pagerY, () => { _page++; Refresh(); });
            _showAll = SmallButton("Show all", new Vector2(0.74f, 0), new Vector2(0.98f, 0), pagerY, () => Filter(null));

            float actionY = pagerY + 32;
            _confirm = SmallButton("Confirm", new Vector2(0.02f, 0), new Vector2(0.34f, 0), actionY, Confirm);
            _finish = SmallButton("Finish", new Vector2(0.36f, 0), new Vector2(0.66f, 0), actionY, () => Answer(_set?.Finish()));
            _cancel = SmallButton("Cancel", new Vector2(0.68f, 0), new Vector2(0.98f, 0), actionY, () => Answer(_set?.Cancel()));
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                var b = SmallButton("", new Vector2(0.02f + i * 0.33f, 0), new Vector2(0.33f + i * 0.33f, 0), actionY, () =>
                {
                    if (slot < _pinnedChoices.Count) ClickChoice(_pinnedChoices[slot]);
                });
                _pinned.Add((b, b.GetComponentInChildren<Text>()));
            }

            Show(null, false);
        }

        public void Show(ChoiceSet? set, bool previousRejected)
        {
            _set = set;
            _toggled.Clear();
            _ordered.Clear();
            _filtered = false;
            _page = 0;
            // In single-choice prompts that mix card actions with card-less turn actions, pin the turn actions.
            bool pin = set != null && set.Mode == ChoiceMode.Single && set.Choices.Any(c => c.Card != null) && !set.CanCancel;
            _pinnedChoices = pin ? Enumerable.Range(0, set!.Choices.Count).Where(i => set.Choices[i].Card == null).Take(3).ToList() : new List<int>();
            _visible = set == null ? new List<int>() : Enumerable.Range(0, set.Choices.Count).Where(i => !_pinnedChoices.Contains(i)).ToList();
            _statusFull = set != null && previousRejected ? "That choice isn't allowed. Try again." : "";
            Refresh();
        }

        /// <summary>Limits the list to some choices (e.g. the actions for a clicked card); null shows everything.</summary>
        public void Filter(IReadOnlyList<int>? indices)
        {
            if (_set == null) return;
            _filtered = indices != null;
            _visible = indices?.ToList() ?? Enumerable.Range(0, _set.Choices.Count).Where(i => !_pinnedChoices.Contains(i)).ToList();
            _page = 0;
            Refresh();
        }

        /// <summary>Same as clicking the choice's button.</summary>
        public void ClickChoice(int index)
        {
            if (_set == null || index < 0 || index >= _set.Choices.Count) return;
            switch (_set.Mode)
            {
                case ChoiceMode.Multi:
                    if (!_toggled.Remove(index))
                    {
                        // A single-pick-at-a-time feel: when only one may be chosen, swap instead of refusing.
                        if (_set.Max == 1) _toggled.Clear();
                        if (_toggled.Count < _set.Max) _toggled.Add(index);
                    }
                    Refresh();
                    break;
                case ChoiceMode.Order:
                    // A click adds it next; clicking one already placed takes it (and those after it) back out.
                    int at = _ordered.IndexOf(index);
                    if (at >= 0)
                    {
                        foreach (var later in _ordered.Skip(at)) _toggled.Remove(later);
                        _ordered.RemoveRange(at, _ordered.Count - at);
                    }
                    else
                    {
                        _ordered.Add(index);
                        _toggled.Add(index);
                    }
                    Refresh();
                    break;
                default:
                    ChoiceTaken?.Invoke(_set, index);
                    Answer(_set.Choose(index));
                    break;
            }
        }

        /// <summary>A single choice was taken (before it's answered): which one, from which decision.</summary>
        public event Action<ChoiceSet, int>? ChoiceTaken;

        private void ClickSlot(int slot)
        {
            int i = PageStart(_page) + slot;
            if (slot >= RowsOn(_page) || i >= _visible.Count) return;
            // A toggle clicked again within a moment (a long frame, a bounce) is the same click: it would untick the pick.
            if (_set != null && _set.Mode != ChoiceMode.Single && ClickGuard.Repeat(_set, _visible[i])) return;
            ClickChoice(_visible[i]);
        }

        /// <summary>Controller LB / RB: previous / next page of choices.</summary>
        public void PageBy(int delta)
        {
            if (_set == null) return;
            _page += delta;
            Refresh();
        }

        /// <summary>Controller B: decline (cancel) if the prompt allows it, otherwise finish a selection.</summary>
        public void Back()
        {
            if (_set?.CanCancel == true) CancelSelection();
            else if (_set?.CanFinish == true) FinishSelection();
        }

        public void FinishSelection() => Answer(_set?.CanFinish == true ? _set.Finish() : null);
        public void CancelSelection()
        {
            if (_set?.CanCancel != true) return;
            Cancelled?.Invoke();
            Answer(_set.Cancel());
        }

        /// <summary>Raised when the prompt is cancelled (before the answer goes out).</summary>
        public event Action? Cancelled;
        public bool IsSelected(int index) => _toggled.Contains(index);

        /// <summary>A picked row's prefix (JAK-97): a cue in words beside the fill colour.</summary>
        private const string Tick = "✓ ";
        /// <summary>For checks (`-padmutant oldpicked`): picked rows without their "✓ "; (`-padmutant notickroom`): rows measured
        /// without room for it.</summary>
        internal static bool DebugNoTick, DebugNoTickRoom;

        /// <summary>
        /// For checks: a label of whole words from <paramref name="words"/> that just fits three lines on its own but not with the
        /// "✓ " before it (null if none is found); and whether a shown slot's label fits its row (its text's height at most the
        /// row's label rect).
        /// </summary>
        public string? DebugLabelAtLimit(string[][] patterns, out string why)
        {
            var label = _slots[0].label;
            float line = LabelHeight(label, "Ag"), limit = 3 * line + 1;
            var notes = new List<string>();
            foreach (var words in patterns)
            {
                // Grown a character at a time (from the words, spaced), so the step past the limit is never a whole word.
                var pattern = string.Join(" ", words) + " ";
                string text = "";
                for (int i = 0; i < 2000; i++)
                {
                    var next = text + pattern[i % pattern.Length];
                    if (next.EndsWith(" ")) { text = next; continue; }
                    if (LabelHeight(label, Tick + next) > limit)
                    {
                        if (LabelHeight(label, next) <= limit) { why = $"\"{words[0]}...\" at {next.Length} characters"; return next; }
                        notes.Add($"\"{words[0]}...\" both at {next.Length}");
                        break;
                    }
                    text = next;
                }
            }
            why = $"none: {string.Join(", ", notes)} (width {label.rectTransform.rect.width:0}, line {line:0.0}, tick alone {LabelHeight(label, Tick):0.0})";
            return null;
        }
        public bool DebugSlotFits(int slot)
        {
            if (slot < 0 || slot >= _slots.Count) return false;
            var label = _slots[slot].label;
            return LabelHeight(label, label.text) <= label.rectTransform.rect.height + 0.5f;
        }

        /// <summary>For checks: the label a shown row slot reads now ("" when the slot is hidden), and the slot showing a choice.</summary>
        public string DebugRowLabel(int slot) => slot >= 0 && slot < _slots.Count && _slots[slot].Item1.gameObject.activeSelf ? _slots[slot].Item3.text : "";
        public int DebugSlotOf(int choice)
        {
            if (_set == null) return -1;
            for (int slot = 0; slot < PerPage; slot++)
            {
                int i = PageStart(_page) + slot;
                if (slot < RowsOn(_page) && i < _visible.Count && _visible[i] == choice) return slot;
            }
            return -1;
        }

        public void Confirm()
        {
            if (_set?.Mode == ChoiceMode.Order)
            {
                if (_ordered.Count == _set.Max) Answer(_set.Choose(_ordered.ToList()));
                return;
            }
            if (_set != null && _set.IsValidCount(_toggled.Count))
                Answer(_set.Choose(_toggled.OrderBy(i => i).ToList()));
        }

        private void Answer(byte[]? response)
        {
            if (response == null) return;
            _set = null;
            Refresh();
            Answered?.Invoke(response);
        }

        private void Refresh()
        {
            var set = _set;
            _root.gameObject.SetActive(true);
            ApplyLabelSize();
            if (set == null)
            {
                _title.text = "Waiting for your opponent...";
                _detail.text = "";
                foreach (var (button, _, _) in _slots) button.gameObject.SetActive(false);
                foreach (var b in new[] { _prev, _next, _confirm, _finish, _cancel, _showAll }) b.gameObject.SetActive(false);
                foreach (var (b, _) in _pinned) b.gameObject.SetActive(false);
                _pageLabel.text = "";
                Refreshed?.Invoke();
                return;
            }

            _title.text = PromptDialogs.Highlight(set.Title);
            var detail = set.Detail;
            if (set.Mode == ChoiceMode.Multi) detail = $"{detail} Selected {_toggled.Count}.".Trim();
            if (_filtered) detail = $"Actions for that card. {detail}".Trim();
            _detail.text = detail;

            Paginate(set);
            int pages = _pageStarts.Count;
            _page = Mathf.Clamp(_page, 0, pages - 1);
            float y = ChoicesTop;
            for (int slot = 0; slot < PerPage; slot++)
            {
                int i = PageStart(_page) + slot;
                var (button, image, label) = _slots[slot];
                bool on = slot < RowsOn(_page);
                button.gameObject.SetActive(on);
                if (!on) continue;
                var choice = set.Choices[_visible[i]];
                var (text, h) = _rows[i];
                bool picked = _toggled.Contains(_visible[i]) || choice.AlreadySelected;
                // A pick says so in words too, not only by its fill (JAK-97).
                label.text = picked && !DebugNoTick ? Tick + text : text;
                SetTop((RectTransform)button.transform, y, h);
                y += h + 4;
                image.color = _toggled.Contains(_visible[i]) ? Toggled : choice.AlreadySelected ? Picked : Idle;
            }
            // The pager and the action buttons sit under the rows, wherever the rows end.
            float pagerY = Mathf.Max(y + 2, ChoicesTop + PerPage * (ButtonHeight + 4) + 2);
            if (pagerY + 62 > Room) pagerY = y + 2;
            foreach (var b in new[] { _prev, _next, _showAll }) SetTop((RectTransform)b.transform, pagerY, 28);
            SetTop((RectTransform)_pageLabel.transform, pagerY, 26);
            foreach (var b in new[] { _confirm, _finish, _cancel }) SetTop((RectTransform)b.transform, pagerY + 32, 28);
            foreach (var (b, _) in _pinned) SetTop((RectTransform)b.transform, pagerY + 32, 28);

            _prev.gameObject.SetActive(pages > 1);
            _next.gameObject.SetActive(pages > 1);
            _prev.interactable = _page > 0;
            _next.interactable = _page < pages - 1;
            _pageLabel.text = pages > 1 ? $"{_page + 1} / {pages}" : "";
            _showAll.gameObject.SetActive(_filtered);
            _confirm.gameObject.SetActive(set.Mode == ChoiceMode.Multi);
            _confirm.interactable = set.IsValidCount(_toggled.Count);
            _finish.gameObject.SetActive(set.CanFinish);
            _cancel.gameObject.SetActive(set.CanCancel);
            // The same word as the dialog on the board for the same action: "Don't chain" on a chain, "Select" in the card
            // picker ("Confirm" when the picks are made on the field, as its button says).
            var cancelLabel = _cancel.GetComponentInChildren<Text>();
            cancelLabel.text = set.IsChain ? "Don't chain" : "Cancel";
            cancelLabel.resizeTextForBestFit = true; // the longer word fits the narrow column
            cancelLabel.resizeTextMinSize = UiTheme.Floor;
            cancelLabel.resizeTextMaxSize = UiTheme.Size(TextRole.Caption);
            _confirm.GetComponentInChildren<Text>().text = PromptDialogs.KindOf(set) == "field" ? "Confirm" : "Select";
            for (int i = 0; i < _pinned.Count; i++)
            {
                var (b, label) = _pinned[i];
                b.gameObject.SetActive(i < _pinnedChoices.Count);
                if (i < _pinnedChoices.Count) label.text = set.Choices[_pinnedChoices[i]].Label;
            }
            Refreshed?.Invoke();
        }

        /// <summary>Each visible choice's label as shown (cut only past three lines) and its row's height.</summary>
        private readonly List<(string text, float height)> _rows = new List<(string, float)>();
        /// <summary>Where each page starts in the visible choices: as many rows as fit the panel, at most six.</summary>
        private readonly List<int> _pageStarts = new List<int>();
        private readonly TextGenerator _measure = new TextGenerator();

        private int PageStart(int page) => page >= 0 && page < _pageStarts.Count ? _pageStarts[page] : _visible.Count;
        private int RowsOn(int page) => Math.Min(PageStart(page + 1), _visible.Count) - PageStart(page);

        /// <summary>The panel's height for the rows, the pager and the action buttons (from the top).</summary>
        private float Room => _root.rect.height > 0 ? _root.rect.height : ChoicesTop + PerPage * (ButtonHeight + 4) + 64;

        private float LabelHeight(Text label, string s)
        {
            var settings = label.GetGenerationSettings(new Vector2(label.rectTransform.rect.width, 0));
            settings.resizeTextForBestFit = false;
            return _measure.GetPreferredHeight(s, settings) / label.pixelsPerUnit;
        }

        /// <summary>
        /// Lays the choices out in pages: each label wraps (its row grows to fit, up to three lines); a longer one keeps its
        /// start and its end around a "…", so two labels that differ only at the end still read apart.
        /// </summary>
        private void Paginate(ChoiceSet set)
        {
            _rows.Clear();
            _pageStarts.Clear();
            var label = _slots[0].label;
            float line = LabelHeight(label, "Ag");
            // Every row is measured with the "✓ " a pick puts before it (JAK-97), so a pick never pushes its last line out.
            string tick = DebugNoTickRoom ? "" : Tick;
            foreach (int v in _visible)
            {
                string text = set.Choices[v].Label;
                if (LabelHeight(label, tick + text) > 3 * line + 1) text = MiddleCut(label, text, 3 * line + 1, tick);
                _rows.Add((text, Mathf.Max(ButtonHeight, Mathf.Ceil(LabelHeight(label, tick + text)) + 8)));
            }
            float room = Room - ChoicesTop - 64;
            float used = 0;
            int onPage = 0;
            _pageStarts.Add(0);
            for (int i = 0; i < _rows.Count; i++)
            {
                float h = _rows[i].height + 4;
                if (onPage > 0 && (onPage == PerPage || used + h > room)) { _pageStarts.Add(i); used = 0; onPage = 0; }
                used += h;
                onPage++;
            }
        }

        /// <summary>The text cut in the middle ("start … end") to fit <paramref name="height"/>.</summary>
        private string MiddleCut(Text label, string text, float height, string prefix = "")
        {
            int tail = Math.Min(24, text.Length / 3);
            string end = text.Substring(text.Length - tail);
            string start = text.Substring(0, text.Length - tail);
            while (start.Length > 1 && LabelHeight(label, prefix + start.TrimEnd() + " … " + end) > height)
                start = start.Substring(0, char.IsLowSurrogate(start[start.Length - 1]) ? start.Length - 2 : start.Length - 1);
            return start.TrimEnd() + " … " + end;
        }

        private static void SetTop(RectTransform rt, float top, float height)
        {
            rt.offsetMin = new Vector2(rt.offsetMin.x, -top - height);
            rt.offsetMax = new Vector2(rt.offsetMax.x, -top);
        }

        /// <summary>
        /// The Highlight style's items (BoardView.Pad): the rows on this page keyed by their choice ("q" and its index), the pinned
        /// turn actions likewise, then the pager and the action buttons by name ("t:" and the label). Only what's shown and usable.
        /// </summary>
        public List<(string key, RectTransform rt)> PadItems()
        {
            var items = new List<(string, RectTransform)>();
            if (_set == null || !_root.gameObject.activeInHierarchy) return items;
            for (int slot = 0; slot < PerPage; slot++)
            {
                var (button, _, _) = _slots[slot];
                int i = PageStart(_page) + slot;
                if (!button.gameObject.activeSelf || i >= _visible.Count) continue;
                items.Add(("q" + _visible[i], (RectTransform)button.transform));
            }
            for (int k = 0; k < _pinned.Count && k < _pinnedChoices.Count; k++)
                if (_pinned[k].button.gameObject.activeSelf) items.Add(("q" + _pinnedChoices[k], (RectTransform)_pinned[k].button.transform));
            foreach (var (name, b) in new[] { ("prev", _prev), ("next", _next), ("showall", _showAll), ("confirm", _confirm), ("finish", _finish), ("cancel", _cancel) })
                if (b.gameObject.activeSelf && b.interactable) items.Add(("t:" + name, (RectTransform)b.transform));
            return items;
        }

        /// <summary>The list has more than one page (LB / RB page it while the focus is in it).</summary>
        public bool Paged => _set != null && _pageStarts.Count > 1;

        /// <summary>The first row shown (the Highlight style's start in the list), else its first pinned action, else null.</summary>
        public RectTransform? PadFirst()
        {
            var items = PadItems();
            return items.Count > 0 ? items[0].rt : null;
        }

        /// <summary>The pinned turn actions' buttons as shown (the start when no card can be played).</summary>
        public RectTransform? PadFirstPinned()
        {
            for (int k = 0; k < _pinned.Count && k < _pinnedChoices.Count; k++)
                if (_pinned[k].button.gameObject.activeInHierarchy) return (RectTransform)_pinned[k].button.transform;
            return null;
        }

        /// <summary>For checks: the decision list's rows on this page as shown (label, row height).</summary>
        public List<(string label, float height)> DebugRows =>
            _slots.Where(s => s.button.gameObject.activeSelf).Select(s => (s.label.text, ((RectTransform)s.button.transform).rect.height)).ToList();

        // ---- Label size (JAK-96, design note F) -----------------------------------------------------------------------------
        // Standard: the detail and status rows as they always were (Caption 14, rows 46..64 and 64..82, choices from 84).
        // Large: the detail 18 in two lines (46..90), the status 18 in one line (90..112, down to 16, then cut with "…"),
        // the choices from 114. Every value is set on each redraw, so a switch back to Standard puts back exactly today's.

        /// <summary>Where the choices start, from the panel's top: 84 (Standard), 114 (Large labels).</summary>
        private static float ChoicesTop => BoardView.LargeLabelsShown ? 114 : 84;

        /// <summary>The detail and status rows at the board's Label size (called on every redraw).</summary>
        public void ApplyLabelSize()
        {
            bool large = BoardView.LargeLabelsShown;
            SetTop(_detail.rectTransform, 46, large ? 44 : 18);
            SetTop(_status.rectTransform, large ? 90 : 64, large ? 22 : 18);
            _detail.fontSize = BoardView.LabelSize(TextRole.Caption);
            _status.resizeTextForBestFit = false;
            _status.fontSize = BoardView.LabelSize(TextRole.Caption);
            _status.horizontalOverflow = large ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            _status.text = _statusFull;
            if (large && _statusFull.Length > 0) Ui.OneLine(_status, 16);
        }

        /// <summary>The panel laid out again (after the board's Label size changed).</summary>
        public void Relayout() => Refresh();

        /// <summary>For checks: the detail and status texts (Label size follows them).</summary>
        internal (Text detail, Text status) DebugLabelTexts => (_detail, _status);

        /// <summary>A full-width (or partial) row positioned from the top of the panel.</summary>
        private RectTransform Row(string name, float top, float height, float xMin = 0.02f, float xMax = 0.98f)
        {
            var rt = Ui.Rect(name, _root);
            rt.anchorMin = new Vector2(xMin, 1);
            rt.anchorMax = new Vector2(xMax, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(0, -top - height);
            rt.offsetMax = new Vector2(0, -top);
            return rt;
        }

        private Button SmallButton(string label, Vector2 xMin, Vector2 xMax, float top, Action onClick)
        {
            var rt = Row(label, top, 28, xMin.x, xMax.x);
            var image = Ui.Image(rt, B.DialogSmall).Paint(t => t.DialogSmall).Edge(t => t.ControlEdge);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => { Sounds.Play("click"); onClick(); });
            Ui.Text(rt, label, TextRole.Caption, B.Text).Paint(t => t.Text);
            UiHover.Attach(button);
            return button;
        }
    }
}

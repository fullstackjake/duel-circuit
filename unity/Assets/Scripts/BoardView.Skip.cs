using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The board's side of "Skip to my turn": the button under the status line during the opponent's turn (S, or the
    /// controller's B held, JAK-116), the status while it runs, and the recap of what they did once your turn comes.
    /// </summary>
    public sealed partial class BoardView
    {
        /// <summary>Skip to my turn was asked for (the button, S, or B held on the opponent's turn).</summary>
        public event Action? SkipTurnClicked;
        /// <summary>Whether the opponent's turn can be skipped right now.</summary>
        public Func<bool>? CanSkipTurn;
        /// <summary>A skip is running: the status line says so and the button is gone.</summary>
        public bool Skipping { get; set; }

        private RectTransform? _skipButton, _skipRecap;
        private float _recapShownAt;

        /// <summary>For checks: whether the Skip to my turn button is up.</summary>
        public bool SkipOffered => _skipButton != null;

        /// <summary>For checks: the recap's lines while it's up (null when it isn't).</summary>
        public List<string>? SkipRecap { get; private set; }

        /// <summary>Asks to skip, as the button does (S and the controller's held B come here too).</summary>
        public void RequestSkip()
        {
            if (CanSkipTurn?.Invoke() == true) SkipTurnClicked?.Invoke();
        }

        /// <summary>Each frame: the button shows only while a skip is possible.</summary>
        private void UpdateSkip()
        {
            bool show = _humanMode && !Skipping && CanSkipTurn?.Invoke() == true;
            if (show && _skipButton == null)
            {
                _skipButton = Ui.Placed("SkipTurn", _field, new Vector2(Column * 4 + 6, -2 * Row - 84), new Vector2(150, 36));
                var image = Ui.Image(_skipButton, B.SkipFill.WithAlpha(0.95f)).Paint(t => t.SkipFill);
                var edge = _skipButton.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0.5f, 0.75f, 1f, 0.7f);
                edge.effectDistance = new Vector2(1, -1);
                Ui.Text(_skipButton, "Skip to my turn  »", TextRole.Caption, B.Text).Paint(t => t.Text).raycastTarget = false;
                image.raycastTarget = true;
                Ui.Clickable(_skipButton, () => { Sounds.Play("click"); RequestSkip(); });
                var tip = _skipButton.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Skip to my turn (S)";
                tip.Body = "Plays the rest of the opponent's turn at once, without animations. It stops for any decision of yours (a chance to chain), and when your turn comes it lists what they did.";
            }
            else if (!show && _skipButton != null)
            {
                Destroy(_skipButton.gameObject);
                _skipButton = null;
            }
            // The recap goes once you've had a look and play on (a click, or the next turn after it).
            if (_skipRecap != null && Time.unscaledTime - _recapShownAt > 25) CloseSkipRecap();
        }

        /// <summary>The recap of a skipped turn: a panel at the top of the board, closed with a click.</summary>
        public void ShowSkipRecap(string title, List<string> lines)
        {
            CloseSkipRecap();
            SkipRecap = lines;
            _recapShownAt = Time.unscaledTime;
            const int MaxLines = 8;
            var shown = lines.Count > MaxLines ? lines.Skip(lines.Count - MaxLines).ToList() : lines;
            float height = 66 + 24 * Math.Max(1, shown.Count) + (lines.Count > MaxLines ? 22 : 0);
            var panel = Ui.Placed("SkipRecap", _field, new Vector2(-150, 470 - height / 2), new Vector2(780, height));
            _skipRecap = panel;
            Ui.Image(panel, B.Recap.WithAlpha(0.95f)).Paint(t => t.Recap);
            var edge = panel.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.5f, 0.75f, 1f, 0.6f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);
            var head = Ui.Text(Ui.Placed("Title", panel, new Vector2(-20, height / 2 - 22), new Vector2(700, 28)), title, TextRole.Body, Ui.Hex("#8CC8FF"), TextAnchor.MiddleLeft);
            Typography.Strong(head);
            float y = height / 2 - 50;
            if (lines.Count > MaxLines)
            {
                Ui.Text(Ui.Placed("More", panel, new Vector2(-20, y), new Vector2(700, 20)), $"({lines.Count - MaxLines} earlier: see History)", TextRole.Caption,
                    new Color(1, 1, 1, 0.5f), TextAnchor.MiddleLeft);
                y -= 22;
            }
            foreach (var line in shown)
            {
                Ui.Text(Ui.Placed("Line", panel, new Vector2(-10, y), new Vector2(720, 22)), "•  " + line, TextRole.Small, B.TextRecap, TextAnchor.MiddleLeft).Paint(t => t.TextRecap)
                    .raycastTarget = false;
                y -= 24;
            }
            Ui.Text(Ui.Placed("Close", panel, new Vector2(350, height / 2 - 22), new Vector2(60, 24)), "✕", TextRole.Body, new Color(1, 1, 1, 0.7f)).raycastTarget = false;
            Ui.Clickable(panel, CloseSkipRecap);
            panel.SetAsLastSibling();
        }

        public void CloseSkipRecap()
        {
            if (_skipRecap != null) Destroy(_skipRecap.gameObject);
            _skipRecap = null;
            SkipRecap = null;
        }

        // ---- Hold B to skip (JAK-116) -------------------------------------------------------------------------------------------

        private RectTransform? _holdSkip, _holdSkipFill;
        private Text? _holdSkipText;

        /// <summary>
        /// The controller's B held on the opponent's turn: a small panel near the bottom centre of the board, above the hint strip,
        /// reading "Hold B to skip turn" (<paramref name="text"/>) with a bar filled to <paramref name="fraction"/> (0 to 1). Nothing
        /// in it takes the pointer.
        /// </summary>
        public void ShowHoldSkip(float fraction, string text)
        {
            if (_holdSkip == null)
            {
                var panel = Ui.Rect("HoldSkip", _canvas);
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0);
                panel.pivot = new Vector2(0.5f, 0);
                panel.anchoredPosition = new Vector2(0, 40);
                panel.sizeDelta = new Vector2(420, 72);
                Ui.Image(panel, B.Recap.WithAlpha(0.94f)).Paint(t => t.Recap).raycastTarget = false;
                var edge = panel.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0.5f, 0.75f, 1f, 0.7f);
                edge.effectDistance = new Vector2(1.5f, -1.5f);
                _holdSkipText = Ui.Text(Ui.Placed("Text", panel, new Vector2(0, 12), new Vector2(400, 32)), "", TextRole.Label, B.Text).Paint(t => t.Text);
                _holdSkipText.raycastTarget = false;
                var track = Ui.Placed("Track", panel, new Vector2(0, -20), new Vector2(360, 10));
                Ui.Image(track, new Color(1, 1, 1, 0.16f)).raycastTarget = false;
                var fill = Ui.Rect("Fill", track);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0, 1);
                fill.offsetMin = fill.offsetMax = Vector2.zero;
                Ui.Image(fill, Ui.Hex("#7CC4FF")).raycastTarget = false;
                _holdSkip = panel;
                _holdSkipFill = fill;
            }
            if (!_holdSkip.gameObject.activeSelf) _holdSkip.gameObject.SetActive(true);
            _holdSkip.SetAsLastSibling();
            if (_holdSkipText != null && !ReferenceEquals(_holdSkipText.text, text)) _holdSkipText.text = text;
            float f = Mathf.Clamp01(fraction);
            if (_holdSkipFill != null && Mathf.Abs(_holdSkipFill.anchorMax.x - f) > 0.0001f) _holdSkipFill.anchorMax = new Vector2(f, 1);
        }

        public void HideHoldSkip()
        {
            if (_holdSkip != null && _holdSkip.gameObject.activeSelf) _holdSkip.gameObject.SetActive(false);
        }

        /// <summary>For checks: the hold panel as shown (null when hidden): its words, its bar's fill (0 to 1), its rect (screen pixels), its text's size.</summary>
        public (string text, float fill, Rect rect, int size)? DebugHoldSkip
        {
            get
            {
                if (_holdSkip == null || !_holdSkip.gameObject.activeInHierarchy || _holdSkipText == null || _holdSkipFill == null) return null;
                var c = new Vector3[4];
                _holdSkip.GetWorldCorners(c);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(null, c[0]), b = RectTransformUtility.WorldToScreenPoint(null, c[2]);
                return (_holdSkipText.text, _holdSkipFill.anchorMax.x, Rect.MinMaxRect(a.x, a.y, b.x, b.y), _holdSkipText.fontSize);
            }
        }
    }
}

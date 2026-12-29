using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The board's colours (<see cref="BoardTheme"/>, JAK-214) and what a palette change does to a board that is up: Settings
    /// opens over a duel, so the board repaints at once. <see cref="BoardPaint"/> repaints what is registered; here is the rest:
    /// the top bar's buttons, the colours a layout picks, and a name inside rich text. No decision is asked again,
    /// nothing is rebuilt and no effect is restarted, so the duel goes on as it was.
    /// </summary>
    public sealed partial class BoardView
    {
        /// <summary>The board's colours now.</summary>
        private static BoardTheme B => BoardTheme.Current;

        private BoardTheme _painted = BoardTheme.Classic;
        private bool _paletteHooked;

        private void HookPalette()
        {
            _painted = B;
            if (_paletteHooked) return;
            _paletteHooked = true;
            UiTheme.Changed += OnPaletteChanged;
        }

        private void UnhookPalette()
        {
            if (_paletteHooked) UiTheme.Changed -= OnPaletteChanged;
            _paletteHooked = false;
        }

        private void OnPaletteChanged()
        {
            if (this == null || _field == null) return; // (a board already gone)
            var from = _painted;
            var to = B;
            if (ReferenceEquals(from, to)) return; // the place changed, not the palette
            _painted = to;
            if (DebugStage1Mutant == "inklive" && ReferenceEquals(to, BoardTheme.Classic)) return; // (a check's mutant, as in BoardPaint)
            // The shared buttons and hint plates follow by themselves (UiHover, HintPlateFollower). The alley's bar paints over its
            // buttons' own fill: that comes back in the new palette, and the layout below reads it again.
            foreach (var kept in _barButtons)
                if (kept.Key != null) kept.Key.color = BoardPaint.Same(kept.Value, from.Button) ? BoardPaint.Keep(to.Button, kept.Value.a) : kept.Value;
            _barButtons.Clear();
            foreach (var tray in _shownTrays)
                if (tray.Header != null) tray.Header.text = tray.Header.text.Replace(from.TextTag, to.TextTag);
            ApplyLayout(); // the side panel, the card detail's backing, the decision list and the top bar, as the layout paints them
        }

        // ---- For checks ----------------------------------------------------------------------------------------------------

        /// <summary>For checks: every graphic of the board with its colour, in the tree's order (inactive ones too).</summary>
        internal System.Collections.Generic.List<(Graphic graphic, Color color)> DebugColors()
        {
            var list = new System.Collections.Generic.List<(Graphic, Color)>();
            foreach (var g in _canvas.GetComponentsInChildren<Graphic>(true)) list.Add((g, g.color));
            return list;
        }

        /// <summary>For checks: the log's words, the waiting line, the top bar's band and the decision box of the dialog up (null: none).</summary>
        internal Text DebugLogText => _log;
        internal Image DebugLogPane => _logBg.GetComponent<Image>();
        internal Text DebugWaitingText => _waiting;
        internal Image DebugHeaderBand => _headerRt.GetComponent<Image>();
        internal Image DebugSidePane => _sideBg;
        /// <summary>For checks: a plate's hit light and its mood light (the hurt glow, or the low LP pulse), as drawn now.</summary>
        internal (Color hit, Color mood) DebugPlateLights(int player) => (_hitLight[player].color, _mood[player] != null ? _mood[player]!.color : Color.clear);
        /// <summary>For checks: the winner's band, and the buttons' row under it (null: none).</summary>
        internal RectTransform DebugBand => _bannerRoot;
        internal RectTransform? DebugBandRow => _resultButtons;
        internal Image DebugGround => _canvas.Find("Background").GetComponent<Image>();
    }
}

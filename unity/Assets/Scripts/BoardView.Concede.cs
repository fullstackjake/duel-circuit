using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Conceding: click your own Deck (when nothing asks you to pick from it) and the board asks "Concede the duel?".
    /// Conceding ends the duel at once as a loss, as if your Life Points had run out.
    /// </summary>
    public sealed partial class BoardView
    {
        private RectTransform? _concedeDialog;
        private Text? _concedeNote;

        /// <summary>You conceded (the controller ends the duel as your loss).</summary>
        public Action? Concede;
        /// <summary>Whether you may concede now (a duel you're playing, not a lesson).</summary>
        public Func<bool>? CanConcede;
        /// <summary>A small line under the dialog's text; null or "" for none.</summary>
        public Func<string?>? ConcedeNote;

        private void DeckClicked(int owner)
        {
            var set = Prompt.Current;
            bool picksDeck = _actionablePiles.Contains((owner, Location.Deck))
                || set?.Choices.Any(c => c.Card is { } r && r.Controller == owner && (r.Location & 0x7f) == Location.Deck) == true;
            if (picksDeck) { CardClicked(owner, Location.Deck, -1); return; }
            if (owner == HumanSeat) OpenConcede();
        }

        /// <summary>The "Concede the duel?" dialog, when you're playing a duel that isn't over.</summary>
        public void OpenConcede()
        {
            if (!_humanMode || Concede == null || CanConcede?.Invoke() != true || _lastBoard == null || _lastBoard.Winner >= 0) return;
            CloseOverlays();
            var root = Ui.Stretched("ConcedeDialog", _field, Vector2.zero, Vector2.one);
            _concedeDialog = root;
            var dim = Ui.Image(root, B.Scrim.WithAlpha(0.55f)).Paint(t => t.Scrim);
            Ui.Clickable((RectTransform)dim.transform, CloseConcede);
            var panel = Ui.Placed("Panel", root, new Vector2(0, 0), new Vector2(660, 260));
            Ui.Image(panel, new Color(0.08f, 0.06f, 0.08f, 0.97f));
            var edge = panel.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(1f, 0.45f, 0.4f, 0.6f);
            edge.effectDistance = new Vector2(2, -2);
            Typography.Strong(Ui.Text(Ui.Placed("Title", panel, new Vector2(0, 78), new Vector2(600, 44)), "Concede the duel?", TextRole.Title, B.Text).Paint(t => t.Text));
            var body = Ui.Text(Ui.Placed("Body", panel, new Vector2(0, 26), new Vector2(600, 30)), "It ends now and counts as a loss.", TextRole.Body,
                new Color(1, 1, 1, 0.75f));
            body.raycastTarget = false;
            if (ConcedeNote?.Invoke() is { Length: > 0 } note)
            {
                _concedeNote = Ui.Text(Ui.Placed("Note", panel, new Vector2(0, -14), new Vector2(600, 28)), note, TextRole.Small, body.color.WithAlpha(0.6f));
                Ui.OneLine(_concedeNote, UiTheme.Floor);
            }
            var concede = Ui.Button(panel, "Concede", new Vector2(-130, -66), new Vector2(220, 54), ConfirmConcede);
            concede.GetComponent<Image>().Paint(t => t.Danger).color = B.Danger;
            Ui.Button(panel, "Keep playing", new Vector2(130, -66), new Vector2(220, 54), CloseConcede);
            root.SetAsLastSibling();
        }

        public void CloseConcede()
        {
            if (_concedeDialog != null) Destroy(_concedeDialog.gameObject);
            _concedeDialog = null;
            _concedeNote = null;
        }

        private void ConfirmConcede()
        {
            CloseConcede();
            Concede?.Invoke();
        }

        /// <summary>For checks: whether the dialog is open; clicking your deck; and its Concede button.</summary>
        public bool ConcedeOpen => _concedeDialog != null;
        /// <summary>For checks: the <see cref="ConcedeNote"/> drawn now ("" for none, or with the dialog closed).</summary>
        public string DebugConcedeNote => _concedeDialog != null && _concedeNote != null ? _concedeNote.text : "";
        public void DebugDeckClick() => DeckClicked(HumanSeat);
        public void DebugConfirmConcede() { if (_concedeDialog != null) ConfirmConcede(); }
    }
}

using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// One question panel for the editor's lasting actions (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md 3.5 and 3.6, JAK-87):
    /// Delete deck and Clear deck. A scrim (a click on it is Cancel) and a 560 x 220 panel, centred, as the leave question. The
    /// highlight starts on Cancel; Left / Right move it, Enter runs it, Esc and the pad's B cancel. The act button of a removal
    /// has no fill, a red edge and red text. Refusals (a built-in deck, the cup's lock) are said before it would ask: a refused
    /// action never asks.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private RectTransform? _question, _questionMark;
        private string _questionId = "", _questionTitle = "", _questionBody = "";
        private Button? _questionAct, _questionCancel;
        private Action? _questionOnAct;
        /// <summary>The highlighted button: 0 the act button, 1 Cancel.</summary>
        private int _questionAt = 1;
        private int _questionFrame = -10;

        /// <summary>Clear deck asks first from this many cards in all (owner decision 5: fewer clear at once; Undo brings them back anyway).</summary>
        private const int ClearAsksFrom = 10;

        /// <summary>
        /// Opens the question: <paramref name="title"/> (bold), <paramref name="body"/>, the act button <paramref name="act"/> and
        /// Cancel, right-aligned. <paramref name="removes"/>: the act button wears the red edge. The highlight starts on Cancel.
        /// </summary>
        private void Ask(string id, string title, string body, string act, bool removes, Action onAct)
        {
            var T = UiTheme.Current;
            CloseQuestion();
            _questionId = id;
            _questionTitle = title;
            _questionBody = body;
            _questionOnAct = onAct;
            _questionFrame = Time.frameCount;
            var root = Ui.Stretched("Question", _root, Vector2.zero, Vector2.one);
            _question = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.7f)).transform, () => AnswerQuestion("Cancel"));
            var panel = Box(root, (1920 - 560) / 2f, (1080 - 220) / 2f, 560, 220);
            Ui.Pane(panel, T.PanelDeep);
            PanelTakesClicks(panel); // a click on the panel is no Cancel (only the scrim around it is)
            var titleText = Ui.Text(Box(panel, 28, 26, 504, 34), title, TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
            titleText.supportRichText = false; // a deck name shows as typed
            Typography.Strong(titleText);
            Ui.OneLine(titleText, EditorType.Floor); // a long deck name shrinks to the floor (18), then ends in "…"
            if (titleText.text != title)
            {
                titleText.raycastTarget = true;
                var tip = titleText.gameObject.AddComponent<TipOnHover>();
                tip.Title = act;
                tip.Body = title;
            }
            var bodyText = Ui.Text(Box(panel, 28, 70, 504, 60), body, TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            bodyText.raycastTarget = false;
            EditorType.Lift(bodyText);
            _questionAct = Button(290, 152, 132, 40, act, () => AnswerQuestion(act), panel);
            var actText = _questionAct.GetComponentInChildren<Text>();
            if (removes)
            {
                _questionAct.targetGraphic.color = new Color(0, 0, 0, 0);
                FrameGraphic.Make("Edge", _questionAct.transform, 0, 2, EditorPalette.RemoveEdge);
                actText.color = EditorPalette.RemoveText;
            }
            else
            {
                _questionAct.targetGraphic.color = EditorPalette.Action;
                actText.color = Color.white;
            }
            _questionCancel = Button(432, 152, 100, 40, "Cancel", () => AnswerQuestion("Cancel"), panel);
            _questionMark = null;
            MoveQuestionHighlight(Mutant("question:start") ? 0 : 1);
            root.SetAsLastSibling();
        }

        /// <summary>
        /// A dialog's panel keeps its own clicks: the scrim's "click outside cancels" handler sits on the dialog's root, the
        /// panel's parent, so a click on the panel's title, words or gaps bubbled up to it and cancelled (losing what was typed).
        /// A Button that can't be used takes the click and does nothing; PadFind skips it, so the panel is no pad item. The
        /// panel's buttons and fields take their own clicks first. (The leave question, the name and label dialogs, the questions.)
        /// </summary>
        private static void PanelTakesClicks(RectTransform panel)
        {
            if (Mutant("dialog:panelclick")) return;
            var stop = panel.gameObject.AddComponent<Button>();
            stop.transition = Selectable.Transition.None;
            stop.interactable = false;
        }

        private void CloseQuestion()
        {
            if (_question != null) { _question.gameObject.SetActive(false); Destroy(_question.gameObject); } // (off at once: the pad's panel stack, as CloseFilesMenu)
            _question = null;
            _questionMark = null;
            _questionAct = _questionCancel = null;
            _questionOnAct = null;
            _questionId = _questionTitle = _questionBody = "";
        }

        private void MoveQuestionHighlight(int at)
        {
            if (_question == null) return;
            _questionAt = Mathf.Clamp(at, 0, 1);
            var target = _questionAt == 0 ? _questionAct : _questionCancel;
            if (target != null) ArrowNav.Mark(ref _questionMark, (RectTransform)target.transform.parent, (RectTransform)target.transform, 2);
        }

        /// <summary>The answer: the act button runs the action once the panel is gone; Cancel just shuts it.</summary>
        private void AnswerQuestion(string button)
        {
            if (_question == null) return;
            var act = _questionAct != null ? _questionAct.GetComponentInChildren<Text>().text : "";
            var onAct = _questionOnAct;
            CloseQuestion();
            if (button == act) onAct?.Invoke();
        }

        /// <summary>The question's keys (it takes them all): Left / Right move the highlight, Enter runs it, Esc is Cancel; never on the frame it opened.</summary>
        private void QuestionKeys(NavKeys k)
        {
            if (Time.frameCount == _questionFrame) return;
            if (k.Esc) { AnswerQuestion("Cancel"); return; }
            if (k.Left) MoveQuestionHighlight(0);
            if (k.Right) MoveQuestionHighlight(1);
            if (k.Enter)
            {
                var target = _questionAt == 0 ? _questionAct : _questionCancel;
                if (target != null) AnswerQuestion(target.GetComponentInChildren<Text>().text);
            }
        }

        /// <summary>The question's Cancel (where the pad's frame starts, as the leave question's), or null.</summary>
        private RectTransform? QuestionStart() =>
            _question == null ? null : (RectTransform?)(Mutant("question:start") ? _questionAct : _questionCancel)?.transform;

        /// <summary>
        /// Clear deck from the bar and the Deck menu (3.6): asks first with <see cref="ClearAsksFrom"/> or more cards in all, else
        /// clears at once. <see cref="ClearDeck"/> itself never asks (the checks call it straight).
        /// </summary>
        private void AskClearDeck()
        {
            int n = _deck.Main.Count + _deck.Extra.Count + _deck.Side.Count;
            if (n < ClearAsksFrom || Mutant("clear:noask")) { ClearDeck(); return; }
            bool capsule = InCapsule && !CapsuleMutant("ed:clear"); // (no Side Deck there, and "capsule:you" is no name to show: JAK-123)
            Ask("clear", $"Clear all {n} cards from {(capsule ? "your capsule deck" : ShownName)}?",
                $"{(capsule ? "Main and Extra" : "Main, Extra and Side")} empty out. Undo brings them back.", "Clear deck", removes: true, ClearDeck);
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: the open question (its id "delete" or "clear", title, body, buttons and the highlighted one), or null.</summary>
        public (string id, string title, string body, string[] buttons, string highlighted)? DebugQuestion => _question == null ? null
            : ((string, string, string, string[], string)?)(_questionId, _questionTitle, _questionBody,
                new[] { _questionAct, _questionCancel }.Where(b => b != null).Select(b => b!.GetComponentInChildren<Text>().text).ToArray(),
                (_questionAt == 0 ? _questionAct : _questionCancel) is Button h ? h.GetComponentInChildren<Text>().text : "");
        /// <summary>For checks: answers the question as a click on that button does ("Delete deck", "Clear deck" or "Cancel").</summary>
        public void DebugAnswerQuestion(string button) => AnswerQuestion(button);
        /// <summary>For checks: the bar's Clear deck (asks with 10 or more cards).</summary>
        public void DebugAskClearDeck() => AskClearDeck();
        /// <summary>For checks: the centre on screen of the question's button, or null.</summary>
        public Vector2? DebugQuestionButtonOnScreen(string button) =>
            new[] { _questionAct, _questionCancel }.FirstOrDefault(b => b != null && b.GetComponentInChildren<Text>().text == button) is Button b2 ? OnScreen(b2.transform) : (Vector2?)null;
    }
}

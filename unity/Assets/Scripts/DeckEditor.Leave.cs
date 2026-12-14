using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Leaving with unsaved changes (docs/dev/EDITOR-QUICK-FIXES-SPEC-2026-11-20.md part A): Back, New, a deck picked in
    /// Decks..., the controller's B and Esc ask "Save changes to X?" (Save, Don't save, Cancel) while the deck has unsaved
    /// changes, and act at once otherwise. "● Unsaved" beside the Save button shows those changes (EDITOR-REDESIGN-SPEC 3.3). <see cref="Close"/> stays immediate:
    /// the campaign, the checks and the duel call it.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private RectTransform? _leaveDialog;
        private Text? _leaveTitle;
        /// <summary>What waits for the answer: leave, a new deck, another deck.</summary>
        private Action? _leaveAction;
        /// <summary>What the question is for when it isn't leaving ("build": the recipe Picker's "Build as a new deck"), for its words.</summary>
        private string? _leaveFor;
        private TipOnHover? _saveTip;
        /// <summary>What Save's tooltip and the words were last set for (dirty, the saved name, built-in), so a frame with no change does nothing.</summary>
        private (bool dirty, string? saved, bool builtIn)? _unsavedShown;

        /// <summary>
        /// "● Unsaved" in the Warn colour (8.1:1 on Base) at 740,10,90x40 (it measures 89 at 18), right of Save: its own Text, not a child of the
        /// button (checks read Save's first Text as its label). It never takes the pointer.
        /// </summary>
        private void BuildUnsavedMark(Button save)
        {
            var T = UiTheme.Current;
            _saveTip = save.GetComponent<TipOnHover>();
            var x = ((RectTransform)save.transform).anchoredPosition.x + ((RectTransform)save.transform).sizeDelta.x + 4;
            _unsavedWords = Ui.Text(Box(_root, x, 10, 90, 40), "● Unsaved", UiTheme.Size(TextRole.Body), T.Warn, TextAnchor.MiddleLeft);
            _unsavedWords.font = Typography.Font(Typography.FaceOf(TextRole.Small));
            _unsavedWords.horizontalOverflow = HorizontalWrapMode.Overflow;
            _unsavedWords.gameObject.name = "UnsavedWords";
            _unsavedWords.gameObject.SetActive(false);
            _unsavedShown = null;
        }

        /// <summary>Each frame: the words show exactly while the deck has unsaved changes; Save's tooltip says so (and when the deck is built-in).</summary>
        private void ShowUnsavedMark()
        {
            if (_unsavedWords == null) return;
            bool show = _dirty && !Mutant("unsaved:dotonly");
            if (_unsavedShown is { } was && was.dirty == _dirty && ReferenceEquals(was.saved, _savedName)) return;
            bool builtIn = _savedName != null && _library.Contains(_savedName) && !_library.IsOwn(_savedName);
            _unsavedShown = (_dirty, _savedName, builtIn);
            if (_unsavedWords.gameObject.activeSelf != show) _unsavedWords.gameObject.SetActive(show);
            if (_saveTip != null) _saveTip.Body = SaveTipBody(show, builtIn);
        }

        /// <summary>Runs <paramref name="action"/> now, or, with unsaved changes, once the leave question is answered.</summary>
        private void AskFirst(Action action)
        {
            if (!_dirty) { action(); return; }
            OpenLeaveDialog(action);
        }

        /// <summary>A deck picked in Decks...: it opens (asking first with unsaved changes; Cancel leaves the list open).</summary>
        private void PickFromList(string name) { if (!InCapsule) AskFirst(() => { CloseBrowser(); LoadDeck(name); }); } // (closed in a capsule: DeckEditor.Capsule)

        /// <summary>
        /// The question, over everything in the editor: a scrim (a click on it is Cancel) and a 560 x 220 panel, centred.
        /// Enter is Save, Esc and B are Cancel (DeckEditor.Keys); the focus keys, the shortcuts, the wheel and the change
        /// message are off under it.
        /// </summary>
        private void OpenLeaveDialog(Action action)
        {
            var T = UiTheme.Current;
            CloseLeaveDialog();
            _leaveAction = action;
            var root = Ui.Stretched("LeaveDialog", _root, Vector2.zero, Vector2.one);
            _leaveDialog = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.7f)).transform, () => LeaveAnswer("cancel"));
            var panel = Box(root, (1920 - 560) / 2f, (1080 - 220) / 2f, 560, 220);
            Ui.Image(panel, T.PanelDeep);
            PanelTakesClicks(panel); // a click on the panel is no Cancel (only the scrim around it is; DeckEditor.Question)
            var name = string.IsNullOrWhiteSpace(_deck.Name) ? "new deck" : _deck.Name.Trim();
            _leaveTitle = Label(28, 26, 504, 34, InCapsule ? "Save your capsule deck?" : $"Save changes to {name}?", 22, TextAnchor.MiddleLeft, panel);
            Typography.Strong(_leaveTitle);
            _leaveTitle.color = T.Text;
            _leaveTitle.resizeTextForBestFit = true; // a long deck name shrinks rather than runs off
            _leaveTitle.resizeTextMinSize = EditorType.Floor;
            _leaveTitle.resizeTextMaxSize = UiTheme.Size(TextRole.Subhead);
            Label(28, 70, 504, 50, "You changed this deck and haven't saved it.", 15, TextAnchor.UpperLeft, panel).color = T.TextSoft;
            // Right-aligned: Save (the editor's Action blue, 4.6), Don't save, Cancel.
            const float y = 220 - 28 - 40;
            Button(560 - 28 - 110, y, 110, 40, "Cancel", () => LeaveAnswer("cancel"), panel);
            Button(560 - 28 - 110 - 10 - 130, y, 130, 40, "Don't save", () => LeaveAnswer("discard"), panel);
            var save = Button(560 - 28 - 110 - 10 - 130 - 10 - 110, y, 110, 40, "Save", () => LeaveAnswer("save"), panel);
            save.targetGraphic.color = EditorPalette.Action;
            save.GetComponentInChildren<Text>().color = Color.white;
            root.SetAsLastSibling();
        }

        private void CloseLeaveDialog()
        {
            if (_leaveDialog != null) Destroy(_leaveDialog.gameObject);
            _leaveDialog = null;
            _leaveTitle = null;
            _leaveAction = null;
        }

        /// <summary>
        /// The answer. Save: <see cref="Save"/>; saved (or nothing to save), the waiting action runs; when Save opens its own
        /// "how to save" bar, the action is dropped and the status says to choose first. Don't save: the recovery copy goes,
        /// then the action runs. Cancel: nothing changes.
        /// </summary>
        private void LeaveAnswer(string answer)
        {
            if (_leaveDialog == null) return;
            var action = _leaveAction;
            var leaveFor = _leaveFor;
            _leaveFor = null;
            CloseLeaveDialog();
            switch (answer)
            {
                case "save":
                    Save();
                    if (!_dirty) action?.Invoke();
                    else if (_savePrompt != null) SetStatus(leaveFor == "build" ? "Choose how to save, then build the recipe as a new deck again." : "Choose how to save, then leave.");
                    break;
                case "discard":
                    ClearRecovery();
                    action?.Invoke();
                    break;
                default:
                    break; // Cancel: the deck, its mark and the status stay as they were
            }
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------

        /// <summary>For checks: "● Unsaved" is showing beside Save (the name kept from the dot it replaced).</summary>
        public bool DebugUnsavedMark => _unsavedWords != null && _unsavedWords.gameObject.activeSelf;
        /// <summary>For checks: the unsaved words as written, and Save's tooltip body now.</summary>
        public (string words, string saveTip) DebugUnsavedWords => (_unsavedWords != null ? _unsavedWords.text : "", _saveTip != null ? _saveTip.Body : "");
        public bool DebugLeaveDialogOpen => _leaveDialog != null;
        /// <summary>For checks: the question's title ("" when shut).</summary>
        public string DebugLeaveDialogTitle => _leaveTitle != null ? _leaveTitle.text : "";
        /// <summary>For checks: answers the question: "save", "discard" or "cancel".</summary>
        public void DebugLeaveAnswer(string answer) => LeaveAnswer(answer);
        /// <summary>For checks: the Back button.</summary>
        public void DebugBack() => AskFirst(Close);
        /// <summary>For checks: a deck picked in Decks... (the list opens first, as the player sees it).</summary>
        public void DebugOpenFromList(string name)
        {
            ShowBrowser();
            PickFromList(name);
        }
        /// <summary>For checks: the deck list's Close.</summary>
        public void DebugCloseBrowser() => CloseBrowser();
        /// <summary>For checks: the deck list (Decks...) is open.</summary>
        public bool DebugBrowserOpen => _browser != null;
        /// <summary>For checks: whether the deck has unsaved changes.</summary>
        public bool DebugDirty => _dirty;

        /// <summary>For checks: the centre on screen of an active button with this label (the leave question's first), or null.</summary>
        public Vector2? DebugButtonOnScreen(string label)
        {
            var within = _leaveDialog != null ? (Transform)_leaveDialog : _root;
            var button = within.GetComponentsInChildren<Button>().FirstOrDefault(b => b.isActiveAndEnabled && b.GetComponentInChildren<Text>()?.text == label);
            return button == null ? (Vector2?)null : OnScreen(button.transform);
        }
    }
}

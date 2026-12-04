using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// A deck's name (docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md, JAK-35; EDITOR-BUNDLE-UI-2026-11-28.md sections 2-4): a "▼"
    /// menu on the end of the name field with Save as… ({cmd}+Shift+S) and Rename… (F2), both through one small name dialog;
    /// and, when the name field was edited on a saved deck, Save asks "Rename old to new, or save it as a new deck?" on Save's
    /// bar. Rename moves the file (DeckLibrary.Rename): no copy is left behind, and <see cref="Renamed"/> lets the campaign
    /// follow the new name. A name that belongs to another deck is refused (Save, the dialog).
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>Fired after a successful rename (old name, new name), so the campaign can update profile.Deck and any other stored reference to the deck's name.</summary>
        public event Action<string, string>? Renamed;

        /// <summary>The campaign: whether a deck is the one you take into campaign duels (the rename status says it still is). Null outside it.</summary>
        public Func<string, bool>? PlaysDeck;

        /// <summary>The name the deck in the editor is saved under on disk (built-in decks too), or null for a deck never saved.</summary>
        private string? _savedName;

        private Button _nameMenuButton = null!;
        private Text _nameMenuGlyph = null!;
        private RectTransform? _nameMenu, _nameMenuMark;
        private readonly RectTransform?[] _nameMenuItems = new RectTransform?[2];
        private int _nameMenuCursor;

        private RectTransform? _nameDialog;
        private InputField? _nameInput;
        private Text? _nameMessage;
        private Button? _namePrimary, _namePlay;
        private bool _nameRenaming;
        private int _nameDialogFrame;

        /// <summary>Save's bar asking rename or save as new: the names it asks about (null for any other bar).</summary>
        private (string old, string now)? _renameAsk;
        private int _savePromptFrame;

        private static string Cmd => Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "Cmd" : "Ctrl";

        /// <summary>Why Rename is off for this deck ("" never), or null when it's offered.</summary>
        private string? RenameBlocked()
        {
            if (_savedName == null || !_library.Contains(_savedName)) return null; // never saved: Rename sets the name only
            if (!_library.IsOwn(_savedName)) return "Built-in decks can't be renamed. Save as… makes your own copy.";
            if (CupLocked != null && CupLocked(_savedName)) return $"{_savedName} is in the Weekend Cup until you're out: it can't be renamed. Save as… makes a copy.";
            if (OwnedCards == null && _library.IsCampaign(_savedName)) return "Rename campaign decks from the campaign.";
            return null;
        }

        // ---- The ▼ menu -----------------------------------------------------------------------------------------------------

        private void BuildNameMenuButton()
        {
            _nameMenuButton = Button(628, 10, 32, 40, "▼", () => { if (_nameMenu == null) OpenNameMenu(); else CloseNameMenu(); });
            _nameMenuGlyph = _nameMenuButton.GetComponentInChildren<Text>();
            _nameMenuGlyph.resizeTextForBestFit = false;
            _nameMenuGlyph.fontSize = UiTheme.Size(TextRole.Small);
            var tip = _nameMenuButton.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Deck name";
            tip.Body = $"Save as… ({Cmd}+Shift+S) or Rename… (F2)";
        }

        private void OpenNameMenu()
        {
            var T = UiTheme.Current;
            CloseNameMenu();
            var root = Ui.Stretched("NameMenu", _root, Vector2.zero, Vector2.one);
            _nameMenu = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.001f)).transform, CloseNameMenu);
            var panel = Box(root, 410, 54, 300, 88);
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            var blocked = RenameBlocked();
            for (int i = 0; i < 2; i++)
            {
                int item = i;
                bool off = i == 1 && blocked != null;
                var row = Box(panel, 4, 4 + 40 * i, 292, 40);
                row.name = i == 0 ? "SaveAsItem" : "RenameItem";
                Ui.Image(row, T.RowB);
                var label = Ui.Text(Box(row, 14, 0, 170, 40), i == 0 ? "Save as…" : "Rename…", TextRole.Body, off ? T.Text.WithAlpha(0.4f) : T.Text, TextAnchor.MiddleLeft);
                label.raycastTarget = false;
                if (!off)
                {
                    Ui.Text(Box(row, 184, 0, 98, 40), i == 0 ? $"{Cmd}+Shift+S" : "F2", TextRole.Caption, T.TextMuted, TextAnchor.MiddleRight).raycastTarget = false;
                    Ui.Clickable(row, () => RunNameMenu(item), hover: () => MoveNameMenuCursor(item), style: HoverStyle.Row);
                }
                else
                {
                    // Disabled: no hover, a click does nothing, the tooltip says why.
                    Ui.Clickable(row, null);
                    var tip = row.gameObject.AddComponent<TipOnHover>();
                    tip.Title = "Rename";
                    tip.Body = blocked!;
                }
                _nameMenuItems[i] = row;
            }
            _nameMenuGlyph.text = "▲";
            _nameMenuMark = null;
            MoveNameMenuCursor(0);
            root.SetAsLastSibling();
        }

        private void CloseNameMenu()
        {
            if (_nameMenu != null) Destroy(_nameMenu.gameObject);
            _nameMenu = null;
            _nameMenuMark = null;
            _nameMenuItems[0] = _nameMenuItems[1] = null;
            if (_nameMenuGlyph != null) _nameMenuGlyph.text = "▼";
        }

        private void MoveNameMenuCursor(int item)
        {
            if (_nameMenu == null || _nameMenuItems[item] is not RectTransform rt) return;
            _nameMenuCursor = item;
            ArrowNav.Mark(ref _nameMenuMark, rt.parent as RectTransform ?? _nameMenu, rt, 2);
        }

        private void RunNameMenu(int item)
        {
            CloseNameMenu();
            if (item == 0) OpenNameDialog(rename: false);
            else AskRename();
        }

        private void NameMenuKeys(NavKeys k)
        {
            if (k.Esc) { CloseNameMenu(); return; }
            if (k.Up || k.Down)
            {
                int to = Mathf.Clamp(_nameMenuCursor + (k.Down ? 1 : -1), 0, 1);
                if (to == 1 && RenameBlocked() != null) to = 0;
                MoveNameMenuCursor(to);
            }
            if (k.Enter) RunNameMenu(_nameMenuCursor);
        }

        /// <summary>Rename… (F2, the menu): the dialog, or, when it's off for this deck, the status says why.</summary>
        private void AskRename()
        {
            if (RenameBlocked() is string why) { SetStatus(why); return; }
            OpenNameDialog(rename: true);
        }

        // ---- The name dialog ------------------------------------------------------------------------------------------------

        /// <summary>The name the deck shows ("new deck" for a blank one).</summary>
        private string ShownName => string.IsNullOrWhiteSpace(_deck.Name) ? "new deck" : _deck.Name.Trim();

        /// <summary>Save as's first suggestion: AskHowToSave's ("name (new)", then "(2)", "(3)"...).</summary>
        private string SaveAsSuggestion()
        {
            var name = _savedName ?? DeckLibrary.SafeName(ShownName);
            // Within the input's 64 characters (an older deck's longer name is cut to make room for the ending).
            string Fit(string ending) => (name.Length + ending.Length > DeckLibrary.MaxNameLength ? name.Substring(0, Math.Max(1, DeckLibrary.MaxNameLength - ending.Length)).TrimEnd() : name) + ending;
            var suggestion = Fit(" (new)");
            for (int n = 2; n < MaxNameTries && _library.Clash(suggestion) != null; n++) suggestion = Fit($" ({n})");
            return suggestion;
        }

        /// <summary>
        /// The name dialog (the leave question's look): Save as a new deck (its name <paramref name="suggestion"/> when given), or Rename. The input has the keyboard; Enter is the
        /// primary button when it's on, Esc is Cancel; each keystroke checks the name (empty, another deck's, the same).
        /// </summary>
        private void OpenNameDialog(bool rename, string? suggestion = null)
        {
            var T = UiTheme.Current;
            CloseNameDialog();
            CloseNameMenu();
            _nameRenaming = rename;
            _nameDialogFrame = Time.frameCount;
            var root = Ui.Stretched("NameDialog", _root, Vector2.zero, Vector2.one);
            _nameDialog = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.7f)).transform, CancelNameDialog);
            var panel = Box(root, (1920 - 560) / 2f, (1080 - 260) / 2f, 560, 260);
            Ui.Image(panel, T.PanelDeep);
            bool saved = _savedName != null && _library.Contains(_savedName);
            var name = _savedName ?? ShownName;
            var title = Ui.Text(Box(panel, 28, 24, 504, 34), rename ? $"Rename {name}" : "Save as a new deck", TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
            Typography.Strong(title);
            // One line: a long name shrinks to 16, then ends in "…" (the input below has it whole).
            Ui.OneLine(title, 16);
            var body = Ui.Text(Box(panel, 28, 62, 504, 24), rename ? "Its cards stay the same. New name:" : saved ? $"{name} stays as it was saved. Name the new deck:" : "Name this deck:",
                TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            Ui.OneLine(body, 16);
            _nameInput = Ui.Input(Box(panel, 28, 96, 504, 44), rename ? "deck name" : "new deck name", UiTheme.Size(TextRole.Body), _ => CheckDialogName());
            _nameInput.characterLimit = DeckLibrary.MaxNameLength;
            _nameMessage = Ui.Text(Box(panel, 28, 146, 504, 24), "", TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            _nameMessage.supportRichText = true;
            Ui.OneLine(_nameMessage, 16);
            Button(422, 192, 110, 40, "Cancel", CancelNameDialog, panel);
            _namePrimary = rename ? Button(292, 192, 120, 40, "Rename", () => NameDialogOk(play: false), panel)
                : Button(302, 192, 110, 40, "Save", () => NameDialogOk(play: false), panel);
            _namePlay = !rename && OwnedCards != null ? Button(142, 192, 150, 40, "Save & play it", () => NameDialogOk(play: true), panel) : null;
            // (The recipe Picker's "Build as a new deck" suggests the recipe's title: a name another deck has is refused as typed.)
            _nameInput.text = rename ? name : suggestion ?? SaveAsSuggestion();
            CheckDialogName();
            root.SetAsLastSibling();
            // The input has the keyboard, its text all selected (typing replaces it).
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_nameInput.gameObject);
            _nameInput.ActivateInputField();
        }

        /// <summary>The dialog's Cancel (its button, Esc, B, a click outside): shut; after "Build as a new deck", the build undone too.</summary>
        private void CancelNameDialog()
        {
            CloseNameDialog();
            UndoBuildAsNew();
        }

        private void CloseNameDialog()
        {
            if (_nameDialog == null) return;
            if (_nameInput != null && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _nameInput.gameObject)
                EventSystem.current.SetSelectedGameObject(null!);
            Destroy(_nameDialog.gameObject);
            _nameDialog = null;
            _nameInput = null;
            _nameMessage = null;
            _namePrimary = _namePlay = null;
        }

        /// <summary>The typed name's problem ("" none) and, when it's fine, how it will be saved ("" when as typed).</summary>
        private (string error, string note) DialogNameProblem(string typed)
        {
            if (typed.Trim().Length == 0 || !typed.Any(char.IsLetterOrDigit)) return ("Type a name with letters or numbers.", "");
            var safe = DeckLibrary.SafeName(typed);
            var current = _savedName ?? ShownName;
            if (_nameRenaming && safe == current) return ("That's already its name.", "");
            // A rename that changes only capitals isn't a clash (Clash finds the deck itself).
            if (_library.Clash(typed) is string other && !(_nameRenaming && other == _savedName)) return ($"There's already a deck called {other}.", "");
            return ("", safe != typed.Trim() ? $"It will be saved as {safe}." : "");
        }

        private void CheckDialogName()
        {
            if (_nameInput == null || _nameMessage == null) return;
            var T = UiTheme.Current;
            var (error, note) = DialogNameProblem(_nameInput.text);
            _nameMessage.text = error.Length > 0 ? error : note;
            _nameMessage.color = error.Length > 0 ? T.Bad : T.TextMuted;
            _nameMessage.fontSize = UiTheme.Size(TextRole.Small);
            Ui.OneLine(_nameMessage, 16);
            foreach (var b in new[] { _namePrimary, _namePlay })
            {
                if (b == null) continue;
                b.interactable = error.Length == 0;
                var label = b.GetComponentInChildren<Text>();
                bool primary = b == _namePrimary;
                b.targetGraphic.color = primary ? T.Primary : T.Button;
                label.color = error.Length > 0 ? T.Text.WithAlpha(0.4f) : primary ? T.OnAccent : T.Text;
            }
        }

        /// <summary>The dialog's Save / Rename (or Save &amp; play it): nothing while the name has a problem.</summary>
        private void NameDialogOk(bool play)
        {
            if (_nameInput == null) return;
            var typed = _nameInput.text;
            if (DialogNameProblem(typed).error.Length > 0) return;
            bool rename = _nameRenaming;
            CloseNameDialog();
            if (rename) RenameTo(typed);
            else SaveAsNew(typed, play, named: true);
            // After "Build as a new deck": saved, the new deck is the open one; refused, the editor goes back as it was.
            if (_beforeBuild != null) { if (!_dirty) _beforeBuild = null; else UndoBuildAsNew(); }
        }

        /// <summary>The dialog's keys (it takes them all): Enter the primary button, Esc Cancel; never on the frame it opened.</summary>
        private void NameDialogKeys(bool esc, bool enter)
        {
            if (Time.frameCount == _nameDialogFrame) return;
            if (esc) CancelNameDialog();
            else if (enter) NameDialogOk(play: false);
        }

        // ---- Renaming -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Renames the deck: a saved deck's file moves (DeckLibrary.Rename) and <see cref="Renamed"/> fires; a deck never saved
        /// just takes the name. Unsaved changes stay unsaved. False with the status saying why when it's refused.
        /// </summary>
        private bool RenameTo(string typed)
        {
            var T = UiTheme.Current;
            var old = _savedName;
            // The Weekend Cup's entered deck keeps its name until you're out (the entry is saved by name): every rename path ends here.
            if (old != null && CupLocked != null && CupLocked(old))
            {
                SetStatus($"{old} is in the Weekend Cup until you're out: it can't be renamed. Save as… makes a copy.");
                return false;
            }
            if (old == null || !_library.Contains(old))
            {
                _deck.Name = typed.Trim();
                ShowName(_deck.Name);
                MarkDirty();
                SetStatus($"This deck is now called {_deck.Name}. Save to keep it.");
                return true;
            }
            bool plays = PlaysDeck?.Invoke(old) == true;
            if (!_library.Rename(old, typed, out var final, out var error))
            {
                SetStatus($"<color={T.BadHex}>{error}</color>");
                return false;
            }
            _deck.Name = final;
            _savedName = final;
            // A titled deck is shown by its title (the campaign, the duels): the title follows the new name, in the file too.
            if (_deck.Note("title").Length > 0) _deck.Notes["title"] = final;
            var moved = _library.Load(final);
            if (moved.Note("title").Length > 0)
            {
                moved.Name = final;
                moved.Notes["title"] = final;
                _library.Save(moved);
            }
            ShowName(final);
            _openIndex = Math.Max(0, OpenableDecks.IndexOf(final));
            if (_dirty) Autosave(); // the recovery copy names the deck as it's called now
            Renamed?.Invoke(old, final);
            SetStatus(plays ? $"Renamed {old} to {final}. It's still your campaign deck." : $"Renamed {old} to {final}.");
            return true;
        }

        // ---- Save after editing the name ------------------------------------------------------------------------------------

        /// <summary>
        /// Save after the name field was edited on a saved deck: "Rename old to new, or save it as a new deck?" on Save's bar
        /// (its slot, so Esc, B, the leave question and the key gates treat it as that bar). Enter is Rename.
        /// </summary>
        private void AskRenameOrSaveAs(string old, string now)
        {
            var T = UiTheme.Current;
            CloseSavePrompt();
            var bar = Box(_root, 406, 92, 998, 40);
            bar.name = "RenameBar";
            _savePrompt = bar;
            _renameAsk = (old, now);
            _savePromptFrame = Time.frameCount;
            Ui.Image(bar, T.NoticeBar);
            var question = Ui.Text(Box(bar, 10, 0, 628, 40), "", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            question.supportRichText = true;
            var full = $"Rename <b>{old}</b> to <b>{now}</b>, or save it as a new deck?";
            // Each name cut to fit with "…" first, so the sentence stays whole.
            string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, Math.Max(1, n - 1)).TrimEnd() + "…";
            float room = 628 - 4;
            int size = UiTheme.Size(TextRole.Small);
            string shown = full;
            for (int n = Math.Max(old.Length, now.Length); n > 4 && Ui.LineWidth(System.Text.RegularExpressions.Regex.Replace(shown, "<.*?>", ""), question.font, size) * 1.04f > room; n--)
                shown = $"Rename <b>{Cut(old, n)}</b> to <b>{Cut(now, n)}</b>, or save it as a new deck?";
            question.text = shown;
            Ui.OneLine(question, 16);
            if (question.text != full)
            {
                question.raycastTarget = true;
                var tip = question.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Save";
                tip.Body = $"Rename {old} to {now}, or save it as a new deck?";
            }
            var rename = Button(648, 5, 100, 30, "Rename", () => RenameAnswer("rename"), bar);
            rename.targetGraphic.color = T.Primary;
            rename.GetComponentInChildren<Text>().color = T.OnAccent;
            Button(758, 5, 130, 30, "Save as new", () => RenameAnswer("new"), bar);
            Button(898, 5, 90, 30, "Cancel", () => RenameAnswer("cancel"), bar);
            SetStatus($"Rename keeps one deck under the new name. Save as new keeps {old} as it was and saves these cards as {now}.");
        }

        /// <summary>
        /// The bar's answer. Rename: the file moves, then the cards are saved under the new name (no second "replaces most"
        /// question). Save as new: the old deck stays as it was. Cancel: nothing saved, the name field keeps what was typed.
        /// </summary>
        private void RenameAnswer(string answer)
        {
            if (_renameAsk is not { } ask) return;
            CloseSavePrompt();
            switch (answer)
            {
                case "rename":
                    if (!RenameTo(ask.now)) return;
                    var status = StatusText;
                    SaveNow();
                    SetStatus(status);
                    break;
                case "new":
                    SaveAsNew(ask.now, play: false, named: true);
                    break;
                default:
                    SetStatus("");
                    break;
            }
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        public bool DebugNameDialogOpen => _nameDialog != null;
        /// <summary>For checks: the name typed in the dialog ("" when shut).</summary>
        public string DebugNameDialogInput => _nameInput != null ? _nameInput.text : "";
        /// <summary>For checks: the dialog's title ("" when shut).</summary>
        public string DebugNameDialogTitle => _nameDialog != null ? _nameDialog.GetComponentsInChildren<Text>().FirstOrDefault()?.text ?? "" : "";
        /// <summary>For checks: the dialog's message line, and whether its primary button is on.</summary>
        public (string message, bool primaryOn) DebugNameDialogState => (_nameMessage?.text ?? "", _namePrimary != null && _namePrimary.interactable);
        /// <summary>For checks: opens Save as… or Rename… (as the ▼ menu's items do; Rename does nothing but say why when it's off).</summary>
        public void DebugOpenNameDialog(bool rename) { if (rename) AskRename(); else OpenNameDialog(rename: false); }
        /// <summary>For checks: the dialog's buttons: "ok" (Save / Rename), "play" (Save &amp; play it), "cancel".</summary>
        public void DebugNameDialogAnswer(string answer)
        {
            if (answer == "cancel") CancelNameDialog();
            else NameDialogOk(play: answer == "play");
        }
        public bool DebugNameMenuOpen => _nameMenu != null;
        /// <summary>For checks: the centre on screen of the name field's ▼ button.</summary>
        public Vector2 DebugNameMenuButtonOnScreen => OnScreen(_nameMenuButton.transform);
        /// <summary>For checks: the centre on screen of the open ▼ menu's item (0 Save as…, 1 Rename…), or null.</summary>
        public Vector2? DebugNameMenuItemOnScreen(int item) => _nameMenu != null && _nameMenuItems[item] is RectTransform rt ? OnScreen(rt) : (Vector2?)null;
        /// <summary>For checks: Save's bar is the rename question.</summary>
        public bool DebugRenameBarOpen => _savePrompt != null && _renameAsk != null;
        /// <summary>For checks: the rename question's words without markup ("" when shut).</summary>
        public string DebugRenameBarText => _savePrompt != null && _renameAsk != null
            ? System.Text.RegularExpressions.Regex.Replace(_savePrompt.GetComponentsInChildren<Text>().First().text, "<.*?>", "") : "";
        /// <summary>For checks: answers the rename question: "rename", "new" or "cancel".</summary>
        public void DebugRenameAnswer(string answer) => RenameAnswer(answer);
        /// <summary>For checks: the name the deck is saved under on disk (null: never saved).</summary>
        public string? DebugSavedName => _savedName;
    }
}

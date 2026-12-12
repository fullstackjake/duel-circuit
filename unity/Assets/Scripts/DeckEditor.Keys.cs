using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The editor's shortcuts (docs/dev/EDITOR-QUICK-FIXES-SPEC-2026-11-20.md part D). Ctrl and Cmd both work on both systems.
    /// <list type="table">
    /// <item>Ctrl/Cmd+S: Save, also while a text field has the keyboard. Ctrl/Cmd+Shift+S: Save as…; F2: Rename… (DeckEditor.Names).</item>
    /// <item>R: the recipe menu, campaign only (DeckEditor.RecipeMenu).</item>
    /// <item>L: the ban list menu (DeckEditor.BanMenu); P: Find in packs, campaign only (DeckEditor.FindPacks); C: the copy picker,
    /// campaign on your own collection (DeckEditor.Copies; in the reading view it switches the tab). Not while typing.</item>
    /// <item>Ctrl/Cmd+Z: Undo; Ctrl/Cmd+Y or Ctrl/Cmd+Shift+Z: Redo. Not while typing (the field keeps the key).</item>
    /// <item>Ctrl/Cmd+F (also while typing) or "/" (a slash while typing): the search box takes the keyboard, its text selected.</item>
    /// <item>Esc: closes the top thing (the leave question, the Delete / Clear question, the name and label dialogs, the name and
    /// Import / Export menus, the ban list menu, Save's bar, the reading view, the deck list, the test hand, the More
    /// panel), and with none open is Back (asking first with unsaved changes). While typing, Esc only leaves the field (Unity's
    /// own Esc): with the one-frame grace after typing, it never also closes or leaves in the same press.</item>
    /// </list>
    /// All are off mid-drag and while the leave question is open, where Enter is Save and Esc is Cancel. Every enabled keyboard
    /// counts, as for the focus keys (the checks plug in their own).
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The search box takes the keyboard next frame ("/" isn't typed into it); its text before, to undo a slash that got in.</summary>
        private bool _searchNextFrame;
        private (string before, int frames)? _slashGuard;

        private void Shortcuts()
        {
#if ENABLE_INPUT_SYSTEM
            bool esc = Down(UnityEngine.InputSystem.Key.Escape);
            bool enter = Down(UnityEngine.InputSystem.Key.Enter) || Down(UnityEngine.InputSystem.Key.NumpadEnter);
            bool s = Down(UnityEngine.InputSystem.Key.S), z = Down(UnityEngine.InputSystem.Key.Z), y = Down(UnityEngine.InputSystem.Key.Y);
            bool f = Down(UnityEngine.InputSystem.Key.F), slash = Down(UnityEngine.InputSystem.Key.Slash);
#else
            bool esc = Input.GetKeyDown(KeyCode.Escape);
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            bool s = Input.GetKeyDown(KeyCode.S), z = Input.GetKeyDown(KeyCode.Z), y = Input.GetKeyDown(KeyCode.Y);
            bool f = Input.GetKeyDown(KeyCode.F), slash = Input.GetKeyDown(KeyCode.Slash);
#endif
            bool typing = Typing();
            // Esc or Enter that ends a text field this frame (or ended it last frame) is the field's alone.
            bool grace = typing || _typingLastFrame;
            GuardSlash();
            if (_searchNextFrame)
            {
                _searchNextFrame = false;
                TakeSearchKeyboard();
            }

            // An open Picker (the recipe Picker, the bot test's, Seen in duels') takes every key: nothing here acts under it. R
            // closes the recipe Picker while it has no search row (with one, R is typed into the search).
            if (Picker.AnyOpen)
            {
                if (RecipePickerOpen && !Picker.DebugSearchShown && Time.frameCount != _recipeOpenedFrame && RPressed()) CloseRecipeMenu();
                Take();
                return;
            }
            if (_leaveDialog != null)
            {
                // The question has the keys this frame, answered or not: nothing under it (the focus keys) sees them, even once
                // the answer has shut it (Enter that saves and opens the next deck must not also add a card to it).
                _keysTakenFrame = Time.frameCount;
                if (grace) return;
                if (esc) LeaveAnswer("cancel");
                else if (enter) LeaveAnswer("save");
                return;
            }
            // The Delete / Clear question (DeckEditor.Question): Left / Right, Enter, Esc; nothing under it sees a key.
            if (_question != null) { Take(); QuestionKeys(ReadNav()); return; }
            // A pack bought from Find in packs: the shop's confirm and opening have the keys (Esc and B are theirs).
            if (BuyingLately) { Take(); return; }
            // The Card Trader's question over Find in packs (DeckEditor.FindTrader): Enter trades, Esc cancels, nothing else.
            if (_tradeConfirm.Update()) { Take(); return; }
            // The name dialog takes Enter (its primary button) and Esc (Cancel), typing or not; nothing under it sees a key.
            if (_nameDialog != null) { Take(); NameDialogKeys(esc, enter); return; }
            // The label / folder dialog (DeckEditor.Names) likewise: Enter is Set label, Esc is Cancel.
            if (_labelDialog != null) { Take(); LabelDialogKeys(esc, enter); return; }
            if (_dragging) return;
            var nav = ReadNav();
            // The menus and the Find in packs panel take every key while open (their own arrows, Enter and Esc).
            if (_banMenu != null) { Take(); BanMenuKeys(nav); return; }
            if (_nameMenu != null) { Take(); NameMenuKeys(nav); return; }
            if (_filesMenu != null) { Take(); FilesMenuKeys(nav); return; }
            if (_findPanel != null) { Take(); FindPanelKeys(FindNav(nav)); return; }
            bool command = CommandHeld();
            // Overlays over the deck: the reading view, the deck list and Save's bar take Ctrl+S and Ctrl+F too (Save would re-ask
            // and wipe a typed name; the search box is out of sight); Undo / Redo also wait while the test hand covers the deck.
            // (Under the More panel all four work.)
            bool overlay = _reading != null || _browser != null || _savePrompt != null;
            bool covered = overlay || _handOverlay.gameObject.activeSelf;
            // Ctrl/Cmd+Shift+S: Save as… (before Ctrl/Cmd+S, which would match first); F2: Rename…. Off under an overlay, as Save is.
            if (command && s && ShiftHeld()) { if (!overlay) OpenNameDialog(rename: false); Take(); return; }
            if (command && s) { if (!overlay) Save(); Take(); return; }
            if (nav.F2) { if (!overlay) AskRename(); Take(); return; }
            // The rename question on Save's bar: Enter is Rename (never the focus keys' add).
            if (_renameAsk != null && enter && !grace && Time.frameCount != _savePromptFrame) { RenameAnswer("rename"); Take(); return; }
            // L: the ban list menu; P: Find in packs (campaign; also over the reading view, for its card). Not while typing.
            if (nav.L && !command && !grace && !overlay && !_handOverlay.gameObject.activeSelf) { OpenBanMenu(); Take(); return; }
            // R: the recipe menu (campaign; DeckEditor.RecipeMenu). Not while typing or under an overlay.
            if (nav.R && !command && !grace && !overlay && !_handOverlay.gameObject.activeSelf && OwnedCards != null) { OpenRecipeMenu(); _recipeOpenedFrame = Time.frameCount; Take(); return; }
            if (nav.P && !command && !grace && FindOffered && _browser == null && _savePrompt == null) { KeyFindPacks(); Take(); return; }
            // A: Open in Album (campaign, your own collection), on the reading view's card, else the selected one (DeckEditor.Album).
            if (nav.A && !command && !grace && AlbumOffered && _browser == null && _savePrompt == null && !_handOverlay.gameObject.activeSelf && !MoreOpen) { KeyOpenInAlbum(); Take(); return; }
            // The reading view's copy picker (C switches its tab; arrows, Enter, Backspace on Your copies), and C over the editor:
            // the reading view on Your copies for the selected card (DeckEditor.Copies). Campaign, your own collection; not while typing.
            if (_reading != null && !command && !grace && _savePrompt == null && ReadingKeys(nav)) { Take(); return; }
            if (nav.C && !command && !grace && !overlay && !_handOverlay.gameObject.activeSelf && PicksOffered) { KeyCopies(); Take(); return; }
            if (command && f) { if (!overlay) AskSearchKeyboard(); Take(); return; }
            if (command && !typing && (y || (z && ShiftHeld()))) { if (!covered) Redo(); Take(); return; }
            if (command && !typing && z) { if (!covered) Undo(); Take(); return; }
            if (slash && !command && !grace && !overlay) { AskSearchKeyboard(); Take(); return; }
            if (esc && !grace) { BackOne(); Take(); }
        }

        /// <summary>The frame R opened the recipe Picker (that press never also closes it).</summary>
        private int _recipeOpenedFrame = -10;

        /// <summary>R pressed this frame on any enabled keyboard.</summary>
        private static bool RPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Down(UnityEngine.InputSystem.Key.R);
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        /// <summary>The frame a shortcut (or the leave question) used the keys: the focus keys skip it (DeckEditor.Focus).</summary>
        private int _keysTakenFrame = -1;
        private void Take() => _keysTakenFrame = Time.frameCount;

        /// <summary>Ctrl (either side) or Cmd held on any enabled keyboard.</summary>
        private static bool CommandHeld()
        {
#if ENABLE_INPUT_SYSTEM
            foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
                if (device is UnityEngine.InputSystem.Keyboard k && k.enabled
                    && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed || k.leftMetaKey.isPressed || k.rightMetaKey.isPressed)) return true;
            return false;
#else
            return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
#endif
        }

        /// <summary>
        /// Esc and the controller's B: the top thing closes (the leave question, Save's bar, the reading view, the deck list,
        /// the test hand, the More panel); with none open, Back (asking first with unsaved changes).
        /// </summary>
        private void BackOne()
        {
            if (BuyingLately) return; // the shop's confirm or opening over the editor has Esc and B
            if (Picker.AnyOpen) return; // an open Picker has Esc and B (it closes itself)
            if (_leaveDialog != null) LeaveAnswer("cancel");
            else if (_question != null) AnswerQuestion("Cancel");
            else if (_nameDialog != null) CancelNameDialog();
            else if (_labelDialog != null) CloseLabelDialog();
            else if (_nameMenu != null) CloseNameMenu();
            else if (_filesMenu != null) CloseFilesMenu();
            else if (_banMenu != null) CloseBanMenu();
            else if (_findPanel != null) CloseFindPanel();
            else if (_renameAsk != null) RenameAnswer("cancel");
            else if (_savePrompt != null) CloseSavePrompt();
            else if (_reading != null) CloseReading();
            else if (_browser != null) CloseBrowser();
            else if (_handOverlay.gameObject.activeSelf) CloseTestHand();
            else if (MoreOpen) CloseMore();
            else AskFirst(Close);
        }

        /// <summary>The search box takes the keyboard next frame, so the key that asked ("/") isn't typed into it.</summary>
        private void AskSearchKeyboard() => _searchNextFrame = true;

        /// <summary>The search box takes the keyboard with its text selected (typing replaces it).</summary>
        private void TakeSearchKeyboard()
        {
            if (!IsOpen || _searchField == null) return;
            _slashGuard = (_searchField.text, 3);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_searchField.gameObject);
            _searchField.ActivateInputField(); // selects all on focus (the field's default)
        }

        /// <summary>
        /// A "/" that still reached the search box as it took the keyboard (a real keyboard's text event can come a frame
        /// late) is taken out again, its text selected as asked.
        /// </summary>
        private void GuardSlash()
        {
            if (_slashGuard is not { } guard) return;
            if (guard.frames <= 0) { _slashGuard = null; return; }
            _slashGuard = (guard.before, guard.frames - 1);
            var text = _searchField.text;
            if (text == guard.before || guard.before == "/") return;
            if (text == "/" || text == guard.before + "/")
            {
                _searchField.text = guard.before; // (runs the search again, as typing does)
                _searchField.selectionAnchorPosition = 0;
                _searchField.selectionFocusPosition = guard.before.Length;
                _slashGuard = null;
            }
        }

        // ---- For checks ---------------------------------------------------------------------------------------------------

        /// <summary>For checks: the search box has the keyboard.</summary>
        public bool DebugSearchHasKeyboard => _searchField != null && _searchField.isFocused;

        /// <summary>For checks: the detail shows an ownership line for the selected card.</summary>
        public bool DebugOwnershipLine => _cardDetail.OwnershipShown;

        /// <summary>For checks: the editor's ban lists, in their order (No limits first).</summary>
        public IReadOnlyList<Banlist> DebugBanlists => _banlists;

        /// <summary>For checks: the card on the left is a favorite.</summary>
        public bool DebugSelectedFavorite => _selected != null && _favorites.Contains(Key(_selected.Code));

        /// <summary>For checks: the help lines under the results.</summary>
        public string DebugHelp => HelpWithKeys; // the three help lines, a newline, then the keys line (4.5; DeckEditor.Search)
    }
}

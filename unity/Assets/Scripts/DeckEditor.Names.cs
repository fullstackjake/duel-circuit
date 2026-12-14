using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// A deck's name (docs/dev/EDITOR-BUNDLE-SPEC-2026-11-28.md, JAK-35; EDITOR-BUNDLE-UI-2026-11-28.md sections 2-4): a "▼"
    /// menu on the end of the name field with Save as… ({cmd}+Shift+S) and Rename… (F2), both through one small name dialog,
    /// Label / folder… (its own small dialog) and Delete deck… (the Delete question; EDITOR-REDESIGN-SPEC-2026-12-11.md 3.5);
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
        /// <summary>The menu's rows (0 Save as…, 1 Rename…, 2 Label / folder…, 3 Delete deck…; EDITOR-REDESIGN-SPEC 3.5).</summary>
        private readonly RectTransform?[] _nameMenuItems = new RectTransform?[4];
        private const int NameMenuRows = 4;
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
            _nameMenuButton = Button(612, 10, 36, 40, "▼", () => { if (_nameMenu == null) OpenNameMenu(); else CloseNameMenu(); });
            _nameMenuOpener = (RectTransform)_nameMenuButton.transform;
            _nameMenuOpener.name = Mutant("bar:placekeys") ? "Box" : "#namemenu"; // its pad key, t:namemenu (DeckEditor.Pad)
            _nameMenuGlyph = _nameMenuButton.GetComponentInChildren<Text>();
            _nameMenuGlyph.resizeTextForBestFit = false;
            _nameMenuGlyph.fontSize = EditorType.Size(TextRole.Small); // (4.4: 18; the button is 36 wide, 4.11)
            var tip = _nameMenuButton.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Deck";
            tip.Body = $"Save as… ({Cmd}+Shift+S), Rename… (F2), Label / folder…, Delete deck…";
        }

        /// <summary>Why Delete deck… is off for this deck (Delete's own refusals, the same words), or null when it's offered.</summary>
        private string? DeleteBlocked()
        {
            var file = DeleteTarget;
            if (file == null || !_library.Contains(file)) return "This deck has no file yet, so there is nothing to delete.";
            if (CupLockNotice(file) is string locked) return locked;
            if (!_library.IsOwn(file)) return "Built-in decks can't be deleted (only your own decks in mods/decks).";
            if (_library.IsCampaign(file) && OwnedCards == null) return "Campaign decks are deleted from the campaign (Campaign > Edit deck).";
            // The deck the campaign plays (owner, 2026-12-12, JAK-115 item 2): never deleted from under it. (delete:current, a check's
            // mutant: offered, as before.)
            if (OwnedCards != null && PlaysDeck?.Invoke(file) == true && !Mutant("delete:current"))
                return $"{file} is the deck you play in the campaign. Choose another deck on the campaign page first, then delete this one.";
            return null;
        }

        /// <summary>
        /// The file Delete acts on: the one this deck was loaded from or last saved to (<see cref="_savedName"/>; null for a deck
        /// never saved), never the name typed in the field (another deck's name there would delete that deck, and dodge the cup lock).
        /// </summary>
        private string? DeleteTarget => Mutant("delete:byname") ? _deck.Name : _savedName;

        /// <summary>For checks: the file Delete deck… would delete now (null: none), and why it's off (null: on).</summary>
        public (string? file, string? blocked) DebugDeleteTarget => (DeleteTarget, DeleteBlocked());

        /// <summary>The menu's rows as they would show now: the row's name, label, right text and why it's off (null: on).</summary>
        private List<(string name, string label, string right, string? off)> NameMenuContent()
        {
            var label = _deck.Note("label");
            var rows = new List<(string, string, string, string?)>
            {
                ("SaveAsItem", "Save as…", $"{Cmd}+Shift+S", null),
                ("RenameItem", "Rename…", "F2", RenameBlocked()),
                ("LabelItem", "Label / folder…", label.Length > 0 ? label : "none", null),
                ("DeleteItem", "Delete deck…", "", DeleteBlocked()),
            };
            if (Mutant("names:nolabel")) rows.RemoveAt(2);
            return rows;
        }

        /// <summary>A row's index in <see cref="NameMenuContent"/> for its spec number (the label row may be missing under a mutant).</summary>
        private int NameMenuIndex(int item) => Mutant("names:nolabel") && item >= 2 ? (item == 2 ? -1 : item - 1) : item;

        private void OpenNameMenu()
        {
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
            var T = UiTheme.Current;
            CloseNameMenu();
            var root = Ui.Stretched("NameMenu", _root, Vector2.zero, Vector2.one);
            _nameMenu = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.001f)).transform, CloseNameMenu);
            var content = NameMenuContent();
            var panel = Box(root, 410, 52, 330, 8 + 40 * content.Count);
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            for (int i = 0; i < content.Count; i++)
            {
                int item = i;
                var (name, text, right, blocked) = content[i];
                bool off = blocked != null;
                var row = Box(panel, 4, 4 + 40 * i, 322, 40);
                row.name = name;
                Ui.Image(row, T.RowB);
                var color = name == "DeleteItem" ? EditorPalette.RemoveText : T.Text;
                var label = Ui.Text(Box(row, 14, 0, 160, 40), text, TextRole.Body, off ? color.WithAlpha(0.4f) : color, TextAnchor.MiddleLeft);
                label.raycastTarget = false;
                if (!off)
                {
                    if (right.Length > 0)
                    {
                        var r = Ui.Text(Box(row, 178, 0, 134, 40), right, TextRole.Caption, T.TextMuted, TextAnchor.MiddleRight);
                        r.raycastTarget = false;
                        EditorType.Lift(r);
                        Ui.OneLine(r);
                    }
                    Ui.Clickable(row, () => RunNameMenu(item), hover: () => MoveNameMenuCursor(item), style: HoverStyle.Row);
                }
                else
                {
                    // Disabled: no hover, a click does nothing (and doesn't shut the menu), the tooltip says why. As the Import / Export
                    // menu's off rows: a Button that can't be used takes the click, and PadFind skips it, so it's no pad item.
                    if (Mutant("names:offpad")) Ui.Clickable(row, null);
                    else
                    {
                        var stop = row.gameObject.AddComponent<Button>();
                        stop.transition = Selectable.Transition.None;
                        stop.interactable = false;
                    }
                    var tip = row.gameObject.AddComponent<TipOnHover>();
                    tip.Title = name == "RenameItem" ? "Rename" : "Delete deck";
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
            for (int i = 0; i < _nameMenuItems.Length; i++) _nameMenuItems[i] = null;
            if (_nameMenuGlyph != null) _nameMenuGlyph.text = "▼";
        }

        private void MoveNameMenuCursor(int item)
        {
            if (_nameMenu == null || item < 0 || item >= _nameMenuItems.Length || _nameMenuItems[item] is not RectTransform rt) return;
            _nameMenuCursor = item;
            ArrowNav.Mark(ref _nameMenuMark, rt.parent as RectTransform ?? _nameMenu, rt, 2);
        }

        /// <summary>A row run (a click, Enter, the pad's A): by its place in the menu as shown.</summary>
        private void RunNameMenu(int item)
        {
            var content = NameMenuContent();
            if (item < 0 || item >= content.Count) return;
            var name = content[item].name;
            CloseNameMenu();
            switch (name)
            {
                case "SaveAsItem": OpenNameDialog(rename: false); break;
                case "RenameItem": AskRename(); break;
                case "LabelItem": OpenLabelDialog(); break;
                case "DeleteItem": Delete(); break; // its refusals say why on the status line; else the Delete question
            }
        }

        private void NameMenuKeys(NavKeys k)
        {
            if (k.Esc) { CloseNameMenu(); return; }
            if (k.Up || k.Down)
            {
                var content = NameMenuContent();
                int step = k.Down ? 1 : -1, to = _nameMenuCursor;
                // The next row that is on (disabled rows are skipped; at the ends the cursor stays).
                for (int i = _nameMenuCursor + step; i >= 0 && i < content.Count; i += step)
                    if (content[i].off == null) { to = i; break; }
                MoveNameMenuCursor(to);
            }
            if (k.Enter) RunNameMenu(_nameMenuCursor);
        }

        /// <summary>Rename… (F2, the menu): the dialog, or, when it's off for this deck, the status says why.</summary>
        private void AskRename()
        {
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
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
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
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
            PanelTakesClicks(panel); // a click on the panel is no Cancel (only the scrim around it is; DeckEditor.Question)
            bool saved = _savedName != null && _library.Contains(_savedName);
            var name = _savedName ?? ShownName;
            var title = Ui.Text(Box(panel, 28, 24, 504, 34), rename ? $"Rename {name}" : "Save as a new deck", TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
            Typography.Strong(title);
            // One line: a long name shrinks to the floor (18), then ends in "…" (the input below has it whole).
            Ui.OneLine(title, EditorType.Floor);
            var body = Ui.Text(Box(panel, 28, 62, 504, 24), rename ? "Its cards stay the same. New name:" : saved ? $"{name} stays as it was saved. Name the new deck:" : "Name this deck:",
                TextRole.Small, T.TextSoft, TextAnchor.MiddleLeft);
            EditorType.Lift(body);
            Ui.OneLine(body, EditorType.Floor);
            _nameInput = Ui.Input(Box(panel, 28, 96, 504, 44), rename ? "deck name" : "new deck name", UiTheme.Size(TextRole.Body), _ => CheckDialogName());
            _nameInput.characterLimit = DeckLibrary.MaxNameLength;
            _nameMessage = Ui.Text(Box(panel, 28, 146, 504, 24), "", TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
            _nameMessage.supportRichText = true;
            EditorType.Lift(_nameMessage);
            Ui.OneLine(_nameMessage, EditorType.Floor);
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
            _nameMessage.fontSize = EditorType.Size(TextRole.Small);
            Ui.OneLine(_nameMessage, EditorType.Floor);
            foreach (var b in new[] { _namePrimary, _namePlay })
            {
                if (b == null) continue;
                b.interactable = error.Length == 0;
                var label = b.GetComponentInChildren<Text>();
                bool primary = b == _namePrimary;
                // The main button in the editor's Action blue (4.6), white on it (5.17:1), as Save on the bar.
                b.targetGraphic.color = primary ? EditorPalette.Action : T.Button;
                label.color = error.Length > 0 ? T.Text.WithAlpha(0.4f) : primary ? Color.white : T.Text;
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
            if (InCapsule) return false; // a capsule deck: closed (DeckEditor.Capsule)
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
            // Over the context row (DeckEditor.Bar ContextBar, 406,98,998x40; EDITOR-REDESIGN-SPEC 4.13): clear of the Main header.
            var bar = ContextBar("RenameBar", T.NoticeBar);
            _savePrompt = bar;
            _renameAsk = (old, now);
            _savePromptFrame = Time.frameCount;
            // From the right edge (8 in): Cancel 92, Save as new 120, Rename 96 (36 tall at y 2, 6 apart); the words get the rest
            // (654 on the 998 bar, where stage 1's slot gave them 348 and cut ordinary names).
            float w = ContextBarW, by = ContextBarButtonY, bh = ContextBarButtonH;
            float cancelX = w - 8 - 92, saveNewX = cancelX - 6 - 120, renameX = saveNewX - 6 - 96;
            float room = renameX - 8 - 8;
            var question = Ui.Text(Box(bar, 8, 0, room, ContextBarH), "", TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            EditorType.Lift(question);
            question.supportRichText = true;
            // The short form in the slot (the buttons say the choice); the tooltip and DebugRenameBarText have the whole question.
            var full = $"Rename <b>{old}</b> to <b>{now}</b>?";
            // Each name cut to fit with "…" first, so the sentence stays whole.
            string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, Math.Max(1, n - 1)).TrimEnd() + "…";
            int size = question.fontSize;
            string shown = full;
            for (int n = Math.Max(old.Length, now.Length); n > 4 && Ui.LineWidth(System.Text.RegularExpressions.Regex.Replace(shown, "<.*?>", ""), question.font, size) * 1.04f > room - 4; n--)
                shown = $"Rename <b>{Cut(old, n)}</b> to <b>{Cut(now, n)}</b>?";
            question.text = shown;
            Ui.OneLine(question, EditorType.Floor);
            {
                question.raycastTarget = true;
                var tip = question.gameObject.AddComponent<TipOnHover>();
                tip.Title = "Save";
                tip.Body = $"Rename {old} to {now}, or save it as a new deck?";
            }
            var rename = Button(renameX, by, 96, bh, "Rename", () => RenameAnswer("rename"), bar);
            rename.targetGraphic.color = EditorPalette.Action; // the editor's Action blue (4.6)
            rename.GetComponentInChildren<Text>().color = Color.white;
            Button(saveNewX, by, 120, bh, "Save as new", () => RenameAnswer("new"), bar);
            Button(cancelX, by, 92, bh, "Cancel", () => RenameAnswer("cancel"), bar);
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

        // ---- The label / folder dialog ---------------------------------------------------------------------------------------

        private RectTransform? _labelDialog;
        private int _labelDialogFrame;

        /// <summary>
        /// Label / folder… (the name menu's row 2; EDITOR-REDESIGN-SPEC 3.5): a small dialog like the name dialog, its field holding
        /// the deck's label. Set label (Enter) sets it as typing in the old field did; Cancel (Esc, B, a click outside) changes nothing.
        /// </summary>
        private void OpenLabelDialog()
        {
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
            var T = UiTheme.Current;
            CloseLabelDialog();
            CloseNameMenu();
            _labelDialogFrame = Time.frameCount;
            var root = Ui.Stretched("LabelDialog", _root, Vector2.zero, Vector2.one);
            _labelDialog = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.7f)).transform, CloseLabelDialog);
            var panel = Box(root, (1920 - 560) / 2f, (1080 - 220) / 2f, 560, 220);
            Ui.Image(panel, T.PanelDeep);
            PanelTakesClicks(panel); // a click on the panel is no Cancel (only the scrim around it is; DeckEditor.Question)
            var title = Ui.Text(Box(panel, 28, 18, 504, 34), $"Label / folder for {ShownName}", TextRole.Subhead, T.Text, TextAnchor.MiddleLeft);
            title.supportRichText = false; // a deck name shows as typed
            Typography.Strong(title);
            Ui.OneLine(title, EditorType.Floor);
            // (JAK-115: no "…." where Decks… ends the sentence; the next one starts on its own line.)
            var body = Ui.Text(Box(panel, 28, 52, 504, 46), "Decks with the same label sit together in Decks…\nLeave it empty for none.", TextRole.Small, T.TextSoft, TextAnchor.UpperLeft);
            EditorType.Lift(body);
            body.raycastTarget = false;
            _labelField = Ui.Input(Box(panel, 28, 100, 504, 40), "label / folder", UiTheme.Size(TextRole.Body));
            _labelField.text = _deck.Note("label");
            var set = Button(302, 152, 110, 40, "Set label", () => LabelDialogOk(), panel);
            set.targetGraphic.color = EditorPalette.Action;
            set.GetComponentInChildren<Text>().color = Color.white;
            Button(422, 152, 110, 40, "Cancel", CloseLabelDialog, panel);
            root.SetAsLastSibling();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_labelField.gameObject);
            _labelField.ActivateInputField();
        }

        private void CloseLabelDialog()
        {
            if (_labelDialog == null) return;
            if (_labelField != null && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == _labelField.gameObject)
                EventSystem.current.SetSelectedGameObject(null!);
            _labelDialog.gameObject.SetActive(false); // (off at once: the pad's panel stack, as CloseFilesMenu)
            Destroy(_labelDialog.gameObject);
            _labelDialog = null;
            _labelField = null;
        }

        /// <summary>Set label: the deck's #label note (a change to save) and the status says so; the dialog shuts.</summary>
        private void LabelDialogOk()
        {
            var text = _labelField != null ? _labelField.text : "";
            CloseLabelDialog();
            ApplyLabel(text);
        }

        private void ApplyLabel(string text)
        {
            if (!SetLabel(text)) return; // the label as it was: no change, no status
            var label = _deck.Note("label");
            SetStatus(label.Length > 0 ? $"Label set to {label}. Save to keep it." : "Label cleared. Save to keep it.");
        }

        /// <summary>The dialog's keys (it takes them all): Enter is Set label, Esc is Cancel; never on the frame it opened.</summary>
        private void LabelDialogKeys(bool esc, bool enter)
        {
            if (Time.frameCount == _labelDialogFrame) return;
            if (esc) CloseLabelDialog();
            else if (enter) LabelDialogOk();
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: the name menu's rows as they show now ("label · right · on|off").</summary>
        public List<string> DebugNameMenuRows() => NameMenuContent().Select(r => $"{r.label} · {r.right} · {(r.off == null ? "on" : "off")}").ToList();
        /// <summary>For checks: a name menu row (0 Save as…, 1 Rename…, 2 Label / folder…, 3 Delete deck…) as a click does: an off row does nothing.</summary>
        public void DebugPickNameMenu(int row)
        {
            int at = NameMenuIndex(row);
            var content = NameMenuContent();
            if (at < 0 || at >= content.Count || content[at].off != null) return;
            RunNameMenu(at);
        }
        /// <summary>For checks: sets the label as the dialog's Set label does (the status says so).</summary>
        public void DebugSetLabel(string label) => ApplyLabel(label);
        public bool DebugLabelDialogOpen => _labelDialog != null;
        /// <summary>For checks: the label dialog's title, body, field text and buttons ("" when shut).</summary>
        public (string title, string body, string field, string[] buttons) DebugLabelDialog => _labelDialog == null ? ("", "", "", Array.Empty<string>())
            : (_labelDialog.GetComponentsInChildren<Text>()[0].text, _labelDialog.GetComponentsInChildren<Text>()[1].text, _labelField != null ? _labelField.text : "",
                _labelDialog.GetComponentsInChildren<Button>().Where(b => b.interactable).Select(b => b.GetComponentInChildren<Text>().text).ToArray()); // (not the panel's click stop)
        /// <summary>For checks: the label dialog's buttons: "Set label" or "Cancel".</summary>
        public void DebugLabelDialogAnswer(string button) { if (button == "Set label") LabelDialogOk(); else CloseLabelDialog(); }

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
        /// <summary>For checks: the centre on screen of the open ▼ menu's item (0 Save as…, 1 Rename…, 2 Label / folder…, 3 Delete deck…), or null.</summary>
        public Vector2? DebugNameMenuItemOnScreen(int item) => _nameMenu != null && NameMenuIndex(item) is int at && at >= 0 && at < _nameMenuItems.Length && _nameMenuItems[at] is RectTransform rt ? OnScreen(rt) : (Vector2?)null;
        /// <summary>For checks: Save's bar is the rename question.</summary>
        public bool DebugRenameBarOpen => _savePrompt != null && _renameAsk != null;
        /// <summary>For checks: the rename question's words in full, without markup ("" when shut).</summary>
        public string DebugRenameBarText => _savePrompt != null && _renameAsk is { } ask ? $"Rename {ask.old} to {ask.now}, or save it as a new deck?" : "";
        /// <summary>For checks: the rename question as it shows in its slot (654 wide on the 998 bar) (names cut with "…" when long; the tooltip has it whole).</summary>
        public string DebugRenameBarShown => _savePrompt != null && _renameAsk != null
            ? System.Text.RegularExpressions.Regex.Replace(_savePrompt.GetComponentsInChildren<Text>().First().text, "<.*?>", "") : "";
        /// <summary>For checks: answers the rename question: "rename", "new" or "cancel".</summary>
        public void DebugRenameAnswer(string answer) => RenameAnswer(answer);
        /// <summary>For checks: the name the deck is saved under on disk (null: never saved).</summary>
        public string? DebugSavedName => _savedName;
    }
}

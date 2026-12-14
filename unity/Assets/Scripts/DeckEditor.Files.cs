using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The bar's Import / Export ▼ menu (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md 3.4, JAK-87): Import from clipboard, Import a
    /// .ydk file…, Export to clipboard in one dropdown, as the name menu is built (an invisible click-catcher, a deep panel with
    /// the focus outline). Free play runs all three; the campaign only the file (it becomes one of your recipes), the other two
    /// shown off with a tooltip saying why. Up / Down move (skipping off rows), Enter runs, Esc and B close.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private RectTransform? _filesMenu, _filesMenuMark;
        private readonly List<(string id, RectTransform rt, bool on)> _filesMenuRows = new List<(string, RectTransform, bool)>();
        private int _filesCursor;

        /// <summary>The menu's rows now: id, label, right-hand words, whether it runs, the tooltip of an off row.</summary>
        private List<(string id, string label, string right, bool on, string offTip)> FilesMenuContent()
        {
            bool free = OwnedCards == null; // where Import and Export showed before (free play's tools)
            return new List<(string, string, string, bool, string)>
            {
                ("clipboard", "Import from clipboard", free ? "YDKE link or .ydk text" : "Free play only", free,
                    "In the campaign, bring decks in as .ydk files: each becomes one of your recipes."),
                ("file", "Import a .ydk file…", free ? "pick a file" : "becomes a recipe", true, ""),
                ("export", "Export to clipboard", free ? "copies a YDKE link" : "Free play only", free, "Free play only."),
            };
        }

        private void OpenFilesMenu()
        {
            if (InCapsule) return; // a capsule deck: closed (DeckEditor.Capsule)
            var T = UiTheme.Current;
            CloseFilesMenu();
            var root = Ui.Stretched("FilesMenu", _root, Vector2.zero, Vector2.one);
            _filesMenu = root;
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.001f)).transform, CloseFilesMenu);
            var content = FilesMenuContent();
            // Under the button, its right edge under the button's (1296).
            var panel = Box(root, 856, 52, 440, 8 + 44 * content.Count);
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            _filesMenuRows.Clear();
            for (int i = 0; i < content.Count; i++)
            {
                var (id, text, right, on, offTip) = content[i];
                int at = i;
                var row = Box(panel, 4, 4 + 44 * i, 432, 44);
                row.name = "FilesRow";
                Ui.Image(row, T.RowB);
                var label = Ui.Text(Box(row, 14, 0, 210, 44), text, TextRole.Body, on ? T.Text : T.Text.WithAlpha(0.4f), TextAnchor.MiddleLeft);
                label.raycastTarget = false;
                var second = Ui.Text(Box(row, 226, 0, 200, 44), right, TextRole.Small, on ? T.TextMuted : T.TextMuted.WithAlpha(0.7f), TextAnchor.MiddleRight);
                second.raycastTarget = false;
                EditorType.Lift(second);
                Ui.OneLine(second);
                if (on) Ui.Clickable(row, () => RunFilesMenu(id), hover: () => MoveFilesCursor(at), style: HoverStyle.Row);
                else
                {
                    // Off: no hover, a click does nothing (the row's fill takes it, no handler), the tooltip says why. Not a click
                    // target, so no pad item either: the frame starts on the first row that runs (spec 3.2: off buttons aren't items).
                    // A click on it stops here (a Button that can't be used: it takes the click and does nothing, and PadFind skips
                    // it, so it's no pad item), so it doesn't bubble up to the click-catcher (the menu's root) and shut the menu.
                    var stop = row.gameObject.AddComponent<Button>();
                    stop.transition = Selectable.Transition.None;
                    stop.interactable = false;
                    var tip = row.gameObject.AddComponent<TipOnHover>();
                    tip.Title = text;
                    tip.Body = offTip;
                }
                _filesMenuRows.Add((id, row, on));
            }
            if (_filesGlyph != null) _filesGlyph.text = "▲";
            _filesMenuMark = null;
            MoveFilesCursor(Math.Max(0, _filesMenuRows.FindIndex(r => r.on)));
            root.SetAsLastSibling();
        }

        private void CloseFilesMenu()
        {
            // (Off at once, not only at the frame's end: the pad's panel stack sees it gone this frame, so a menu shut by its own row
            // gives its opener back, not to the next panel opened. The S1-13 row.)
            if (_filesMenu != null) { _filesMenu.gameObject.SetActive(false); Destroy(_filesMenu.gameObject); }
            _filesMenu = null;
            _filesMenuMark = null;
            _filesMenuRows.Clear();
            if (_filesGlyph != null) _filesGlyph.text = "▼";
        }

        private void MoveFilesCursor(int at)
        {
            if (_filesMenu == null || at < 0 || at >= _filesMenuRows.Count || !_filesMenuRows[at].on) return;
            _filesCursor = at;
            var rt = _filesMenuRows[at].rt;
            ArrowNav.Mark(ref _filesMenuMark, rt.parent as RectTransform ?? _filesMenu, rt, 2);
        }

        /// <summary>A row run: the menu shuts, then today's Import, the .ydk picker or Export (their status words as before).</summary>
        private void RunFilesMenu(string id)
        {
            var row = FilesMenuContent().FirstOrDefault(r => r.id == id);
            if (row.id == null || !row.on) return;
            CloseFilesMenu();
            switch (id)
            {
                case "clipboard": Import(); break;
                case "file": PickYdkFile(); break;
                case "export": if (!Mutant("files:noexport")) Export(); break;
            }
        }

        /// <summary>The menu's keys (it takes them all while open): Up / Down (off rows skipped), Enter, Esc.</summary>
        private void FilesMenuKeys(NavKeys k)
        {
            if (k.Esc) { CloseFilesMenu(); return; }
            if (k.Up || k.Down)
            {
                int step = k.Down ? 1 : -1;
                for (int i = _filesCursor + step; i >= 0 && i < _filesMenuRows.Count; i += step)
                    if (_filesMenuRows[i].on) { MoveFilesCursor(i); break; }
            }
            if (k.Enter && _filesCursor >= 0 && _filesCursor < _filesMenuRows.Count) RunFilesMenu(_filesMenuRows[_filesCursor].id);
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        public bool DebugFilesMenuOpen => _filesMenu != null;
        /// <summary>For checks: the menu's rows as they would show now ("id · label · right · on|off").</summary>
        public List<string> DebugFilesMenuRows() => FilesMenuContent().Select(r => $"{r.id} · {r.label} · {r.right} · {(r.on ? "on" : "off")}").ToList();
        /// <summary>For checks: a row as a click does (an off row does nothing; "file" opens the system's file panel).</summary>
        public void DebugPickFilesMenu(string id) => RunFilesMenu(id);
        /// <summary>For checks: the centre on screen of the open menu's row, or null.</summary>
        public Vector2? DebugFilesRowOnScreen(string id) => _filesMenuRows.FirstOrDefault(r => r.id == id).rt is RectTransform rt ? OnScreen(rt) : (Vector2?)null;
        /// <summary>For checks: the id of the row under the menu's keyboard cursor ("" when shut).</summary>
        public string DebugFilesCursor => _filesMenu != null && _filesCursor >= 0 && _filesCursor < _filesMenuRows.Count ? _filesMenuRows[_filesCursor].id : "";
    }
}

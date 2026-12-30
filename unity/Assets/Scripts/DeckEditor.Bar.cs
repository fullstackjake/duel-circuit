using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The editor's top bar (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md section 3, JAK-87): two rows of buttons in coloured
    /// groups, each with an icon drawn in code (Icons, "bar-" keys). Row 1: the deck name, its ▼ menu, Save (the one blue
    /// button, "● Unsaved" beside it), Your decks (New, Decks…, Copy), Import / Export ▼, Back. Row 2: Undo, Redo, Check this
    /// deck (Sort, Test hand), Build for me (Recipe, Build around card, Auto-fix) and Clear deck in a red outline. Under them
    /// the context row: the status line and the ban list box. Every button sits in the same slot in free play and the campaign;
    /// the campaign-only ones show dimmed in free play with a tooltip saying why. Each button's RectTransform is named
    /// "#&lt;id&gt;", which is its pad focus key ("t:&lt;id&gt;", DeckEditor.Pad PlaceKey). A button's first Text child is its label
    /// (the icon is a RawImage; the unsaved words sit outside Save), so checks that find buttons by label keep working.
    /// </summary>
    public sealed partial class DeckEditor
    {
        private enum BarGroup { Save, Decks, Check, Build, Other, Remove }

        /// <summary>A built bar button and what DebugBar reports of it.</summary>
        private sealed class BarItem
        {
            public string Id = "", Label = "", Icon = "";
            public BarGroup Group;
            public Button Button = null!;
            public Text Text = null!;
            public RawImage? IconImage;
            public TipOnHover Tip = null!;
            public string TipBody = "";
        }

        private readonly List<BarItem> _bar = new List<BarItem>();
        /// <summary>"● Unsaved" beside Save (its own Text, never a child of the button; DeckEditor.Leave shows it).</summary>
        private Text _unsavedWords = null!;
        /// <summary>The menus' anchors (DeckEditor.Files, DeckEditor.Names).</summary>
        private RectTransform _filesButton = null!, _nameMenuOpener = null!;
        private Text _filesGlyph = null!;

        private const float BarRow1 = 10, BarRow2 = 56, BarHeight = 40, BarIconSize = 22;

        private static string BarGroupName(BarGroup g) => g switch
        {
            BarGroup.Save => "Save",
            BarGroup.Decks => "Your decks",
            BarGroup.Check => "Check this deck",
            BarGroup.Build => "Build for me",
            BarGroup.Remove => "Removes cards",
            _ => "Everything else",
        };

        private static Color BarFill(BarGroup g, UiTheme T) => g switch
        {
            BarGroup.Save => Mutant("bar:savegrey") ? T.Button : EditorPalette.Action,
            BarGroup.Decks => EditorPalette.DecksFill,
            BarGroup.Check => EditorPalette.CheckFill,
            BarGroup.Build => EditorPalette.BuildFill,
            BarGroup.Remove => new Color(0, 0, 0, 0), // no fill: Base shows (the edge draws it)
            _ => T.Button,
        };

        private static Color BarText(BarGroup g, UiTheme T) => g switch
        {
            BarGroup.Save or BarGroup.Check or BarGroup.Build => Color.white,
            BarGroup.Decks => EditorPalette.DecksText,
            BarGroup.Remove => EditorPalette.RemoveText,
            _ => T.Text,
        };

        private static Color BarIcon(BarGroup g, UiTheme T) => g switch
        {
            BarGroup.Save => Color.white,
            BarGroup.Decks => EditorPalette.DecksIcon,
            BarGroup.Check => EditorPalette.CheckIcon,
            BarGroup.Build => EditorPalette.BuildIcon,
            BarGroup.Remove => EditorPalette.RemoveText,
            _ => T.TextSoft,
        };

        /// <summary>
        /// One bar button, 40 tall: its group's fill, a 22 x 22 icon at x 8 (Icons.ForBar), the label from x 34 to w − 10 (Label 20, best fit
        /// down to 18, left-aligned), a tooltip. Named "#<paramref name="id"/>" (its pad key).
        /// </summary>
        private Button BarButton(string id, float x, float y, float w, string label, string icon, BarGroup group, Action onClick, string tipTitle, string tipBody)
        {
            var T = UiTheme.Current;
            var rt = Box(_root, x, y, w, BarHeight);
            rt.name = Mutant("bar:placekeys") ? "Box" : "#" + id;
            var image = Ui.Image(rt, BarFill(group, T));
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => { Sounds.Play("click"); onClick(); });
            if (group == BarGroup.Remove) FrameGraphic.Make("Edge", rt, 0, 2, EditorPalette.RemoveEdge);
            RawImage? iconImage = null;
            if (!Mutant("bar:noicon"))
            {
                // 22 x 22 at x 8 (the spec's 18 at x 10 grown so the shapes read at 1280x720: 14.7 px on screen), clear of the label at 34.
                var iconRt = Box(rt, 8, (BarHeight - BarIconSize) / 2, BarIconSize, BarIconSize);
                iconRt.name = "Icon";
                iconImage = iconRt.gameObject.AddComponent<RawImage>();
                iconImage.texture = Icons.ForBar(icon);
                iconImage.color = BarIcon(group, T);
                iconImage.raycastTarget = false;
            }
            var text = Ui.Text(Box(rt, 34, 0, w - 44, BarHeight), label, TextRole.Label, BarText(group, T), TextAnchor.MiddleLeft);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 18;
            text.resizeTextMaxSize = UiTheme.Size(TextRole.Label);
            UiHover.Attach(button);
            var tip = rt.gameObject.AddComponent<TipOnHover>();
            tip.Title = tipTitle;
            tip.Body = tipBody;
            _bar.Add(new BarItem { Id = id, Label = label, Icon = icon, Group = group, Button = button, Text = text, IconImage = iconImage, Tip = tip, TipBody = tipBody });
            return button;
        }

        private BarItem? BarItemOf(string id) => _bar.Find(b => b.Id == id);

        /// <summary>The bar (built once; moved here from DeckEditor.cs). Positions and words: EDITOR-REDESIGN-SPEC 3.2.</summary>
        private void BuildToolbar()
        {
            _bar.Clear();
            _nameField = Ui.Input(Box(_root, 410, BarRow1, 200, 40), "deck name", UiTheme.Size(TextRole.Body), v => { _deck.Name = v; MarkDirty(); FitName(false); });
            _nameField.characterLimit = DeckLibrary.MaxNameLength; // what you type (an older deck's longer name still shows its first 64)
            BuildNameMenuButton(); // "▼" on the field's end: Save as…, Rename…, Label / folder…, Delete deck… (DeckEditor.Names)
            var save = BarButton("save", 656, BarRow1, Mutant("bar:narrow") ? 30 : 80, "Save", "bar-save", BarGroup.Save, Save, "Save", SaveTipBody(false, false));
            BuildUnsavedMark(save); // "● Unsaved" beside it while the deck has unsaved changes (DeckEditor.Leave)
            BarButton("new", 842, BarRow1, 74, "New", "bar-new", BarGroup.Decks, () => AskFirst(NewDeck),
                "New", "Start an empty deck. Asks first if this one has unsaved changes.");
            BarButton("decks", 920, BarRow1, 102, "Decks…", "bar-decks", BarGroup.Decks, ShowBrowser, "Decks", "Open one of your decks, grouped by label.");
            BarButton("copy", 1026, BarRow1, 78, "Copy", "bar-copy", BarGroup.Decks, Duplicate,
                "Copy", "Save a copy of this deck and keep working on the copy. The original stays as it was.");
            var files = BarButton("files", 1116, BarRow1, 180, "Import / Export", "bar-files", BarGroup.Other, () => { if (_filesMenu == null) OpenFilesMenu(); else CloseFilesMenu(); },
                "Import / Export", "Bring a deck in from the clipboard or a .ydk file, or copy this one as a YDKE link.");
            _filesButton = (RectTransform)files.transform;
            // ▼ at the button's end (▲ while the menu is open), the name menu's glyph: Noto Sans Symbols 2 has it, Barlow doesn't.
            _filesGlyph = Ui.Text(Box(_filesButton, 180 - 30, 0, 22, BarHeight), "▼", TextRole.Small, UiTheme.Current.Text);
            _filesGlyph.raycastTarget = false;
            EditorType.Lift(_filesGlyph); // (4.4: nothing under 18)
            ((RectTransform)BarItemOf("files")!.Text.transform).sizeDelta -= new Vector2(22, 0); // the label stops before the glyph
            _openLabel = Label(0, 0, 0, 0, "", 1);
            _openLabel.gameObject.SetActive(false);
            BarButton("back", 1310, BarRow1, 80, "Back", "bar-back", BarGroup.Other, () => AskFirst(Close), // to the duel, the campaign or the menu
                "Back", $"Leave the editor (Esc). Asks first if there are unsaved changes.");

            BarButton("undo", 410, BarRow2, 82, "Undo", "bar-undo", BarGroup.Other, Undo, "Undo", $"Undo the last change ({Cmd}+Z).");
            BarButton("redo", 496, BarRow2, 82, "Redo", "bar-redo", BarGroup.Other, Redo, "Redo", $"Redo what Undo took back ({Cmd}+Y).");
            BarButton("sort", 590, BarRow2, 76, "Sort", "bar-sort", BarGroup.Check, SortDeck, "Sort", "Sort Main, Extra and Side: monsters, then Spells, then Traps.");
            BarButton("hand", 670, BarRow2, 118, "Test hand", "hand", BarGroup.Check, () => ShowTestHand(true), "Test hand", "Draw a random opening hand from this deck.");
            // Build for me (campaign; dimmed in free play, ShowBarForMode). Recipe (or R) opens the recipe menu (DeckEditor.RecipeMenu).
            _recipeButton = BarButton("recipe", 800, BarRow2, 94, "Recipe", "bar-recipe", BarGroup.Build, ToggleRecipeMenu,
                "Recipe", "Build the deck from one of your recipes, from the cards you own (Undo reverts).\nClick or press R to pick a recipe.");
            BarButton("build", 898, BarRow2, 180, "Build around card", "bar-build", BarGroup.Build, BuildFromCollection, "Build around card",
                Mutant("bar:notips") ? "" : "Build a whole deck from the cards you own, around the card on the left (Undo reverts). A full, legal deck asks first.");
            BarButton("autofix", 1082, BarRow2, 106, "Auto-fix", "bar-autofix", BarGroup.Build, AutoFix, "Auto-fix",
                Mutant("bar:notips") ? "" : "Make this deck legal under the picked ban list with cards you own: what breaks the list goes, owned cards fill the gaps (Undo reverts).");
            BarButton("clear", 1268, BarRow2, 122, "Clear deck", "cancel", BarGroup.Remove, AskClearDeck,
                "Clear deck", "Take every card out of Main, Extra and Side. Undo brings them back.");

            // The context row: the status line and the ban list box (DeckEditor.BanMenu) beside it.
            if (Mutant("ban:arrows"))
            {
                Button(1042, 100, 30, 36, "<", () => CycleBanlist(-1));
                Button(1076, 100, 30, 36, ">", () => CycleBanlist(+1));
            }
            _banLabel = BuildBanSelect(); // a click (or L) opens the ban list menu
            _status = Label(410, 100, 690, 36, "", 16);
            // One line (Small); a longer message (Build's comparison, Save as new's how-to) ends in "…" and its tooltip has it whole.
            _status.supportRichText = true;
            // Never wraps: SetStatus cuts it to one line with "…" (Ui.OneLine). In the 690 box a cut long word (Save's file path)
            // could measure a few units over at a small window's pixel rounding and wrap to nothing; overflowing, it stays one line.
            _status.horizontalOverflow = HorizontalWrapMode.Overflow;
            _status.raycastTarget = true;
            _statusTip = _status.gameObject.AddComponent<TipOnHover>();
            _statusTip.Title = "Status";
        }

        // ---- Save's, the rename and the recovery bars: over the context row --------------------------------------------------

        /// <summary>
        /// Save's question bars (how to save, rename or save as new) and the recovery bar sit over the context row (the status line
        /// and the ban list box), 406,98,998x40 (EDITOR-REDESIGN-SPEC 4.13): clear of the bar's two rows above and of the Main header
        /// at 140 below. Their buttons are 36 tall at y 2 (4.11). (savebar:old, a check's mutant: back in the status line's slot of
        /// stage 1, 410,100,690x36, buttons at y 0.)
        /// </summary>
        private static float ContextBarX => Mutant("savebar:old") ? 410 : 406;
        private static float ContextBarY => Mutant("savebar:old") ? 100 : 98;
        private static float ContextBarW => Mutant("savebar:old") ? 690 : 998;
        private static float ContextBarH => Mutant("savebar:old") ? 36 : 40;
        /// <summary>The y and height of a context bar's buttons (and its name field) inside it.</summary>
        private static float ContextBarButtonY => Mutant("savebar:old") ? 0 : 2;
        private const float ContextBarButtonH = 36;

        private RectTransform ContextBar(string name, Color fill)
        {
            var bar = Box(_root, ContextBarX, ContextBarY, ContextBarW, ContextBarH);
            bar.name = name;
            Ui.Image(bar, fill);
            return bar;
        }

        /// <summary>A bar's words in <paramref name="w"/>: one line (shrinking to the floor, then "…"); cut, its tooltip has them whole.</summary>
        private Text ContextBarWords(RectTransform bar, float x, float w, string rich, string tipTitle)
        {
            var T = UiTheme.Current;
            var text = Ui.Text(Box(bar, x, 0, w, ContextBarH), rich, TextRole.Small, T.Text, TextAnchor.MiddleLeft);
            text.supportRichText = true;
            text.fontSize = EditorType.Size(TextRole.Small);
            Ui.OneLine(text, EditorType.Floor);
            if (text.text != rich)
            {
                text.raycastTarget = true;
                var tip = text.gameObject.AddComponent<TipOnHover>();
                tip.Title = tipTitle;
                tip.Body = System.Text.RegularExpressions.Regex.Replace(rich, "<.*?>", "");
            }
            return text;
        }

        /// <summary>Old place of the campaign tools in free play, for the bar:modeslots mutant only.</summary>
        private static readonly Dictionary<string, float> OldFreeX = new Dictionary<string, float> { { "autofix", 752 }, { "build", 818 }, { "recipe", 876 } };
        private static readonly Dictionary<string, float> BarX = new Dictionary<string, float> { { "autofix", 1082 }, { "build", 898 }, { "recipe", 800 } };

        /// <summary>
        /// Free play or the campaign: the same slots. In free play Recipe, Build around card and Auto-fix are not interactable,
        /// their label and icon at 40%, and their tooltips say why (so they're no pad items either: PadFind skips them).
        /// </summary>
        private void ShowBarForMode(bool campaign)
        {
            _unsavedShown = null; // each opening writes Save's tooltip again: SaveNote's answer changes with the duels between two openings
            var T = UiTheme.Current;
            foreach (var id in new[] { "recipe", "build", "autofix" })
            {
                var b = BarItemOf(id);
                if (b == null) continue;
                b.Button.interactable = campaign;
                b.Text.color = BarText(b.Group, T).WithAlpha(campaign ? 1 : 0.4f);
                if (b.IconImage != null) b.IconImage.color = BarIcon(b.Group, T).WithAlpha(campaign ? 1 : 0.4f);
                b.Tip.Body = campaign || Mutant("bar:notips") ? b.TipBody : id switch
                {
                    "recipe" => "Campaign only: Recipe builds a deck from one of your recipes, from the cards you own.",
                    "build" => "Campaign only: it builds from the cards you own.",
                    _ => "Campaign only: it fixes the deck with cards you own.",
                };
                var rt = (RectTransform)b.Button.transform;
                float x = !campaign && Mutant("bar:modeslots") ? OldFreeX[id] : BarX[id];
                rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
            }
        }

        /// <summary>Given the main deck as shown (its codes): a last line for Save's tooltip; null for none.</summary>
        public Func<IReadOnlyList<uint>, string?>? SaveNote;

        /// <summary>Save's tooltip: what it does, then whether there are unsaved changes and whether the deck is built-in; with nothing unsaved,
        /// <see cref="SaveNote"/>'s line last (a changed deck isn't the one it speaks of, and the tooltip isn't written again at each change).</summary>
        private string SaveTipBody(bool dirty, bool builtIn) =>
            $"Save this deck ({Cmd}+S)." + (dirty ? "\nIt has changes you haven't saved." : "") + (builtIn ? "\nBuilt-in decks are read-only: Save makes your own copy." : "")
            + (!dirty && SaveNote?.Invoke(_deck.Main) is { Length: > 0 } note ? "\n" + note : "");

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>A rect in the 1920x1080 layout's units, y down from its top (the root's rect, so the letterbox doesn't count).</summary>
        private Rect LayoutRect(RectTransform rt)
        {
            var r = _root.rect;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 a = _root.InverseTransformPoint(corners[0]), b = _root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(a.x - r.xMin, r.yMax - b.y, b.x - r.xMin, r.yMax - a.y);
        }

        /// <summary>
        /// For checks: every bar target (the ▼ name menu first, then the buttons in reading order) with its group, rect (canvas
        /// units, y down from the top), whether it shows, whether it can be used and its icon key ("" for ▼).
        /// </summary>
        public List<(string id, string label, string group, Rect rect, bool shown, bool interactable, string icon)> DebugBar()
        {
            var list = new List<(string, string, string, Rect, bool, bool, string)>
            {
                ("namemenu", _nameMenuGlyph != null ? _nameMenuGlyph.text : "▼", BarGroupName(BarGroup.Other), LayoutRect(_nameMenuOpener), _nameMenuOpener.gameObject.activeInHierarchy, _nameMenuButton.interactable, ""),
            };
            foreach (var b in _bar)
            {
                var rt = (RectTransform)b.Button.transform;
                list.Add((b.Id, b.Text.text, BarGroupName(b.Group), LayoutRect(rt), rt.gameObject.activeInHierarchy, b.Button.interactable, b.Icon));
            }
            return list;
        }

        /// <summary>For checks: the centre on screen of a bar target by id ("namemenu", "save", "files"…), or null.</summary>
        public Vector2? DebugBarButtonOnScreen(string id)
        {
            if (id == "namemenu") return OnScreen(_nameMenuOpener);
            var b = BarItemOf(id);
            return b == null || !b.Button.gameObject.activeInHierarchy ? (Vector2?)null : OnScreen(b.Button.transform);
        }

        /// <summary>For checks: a bar button's fill, label and icon colours, its tooltip, its edge colour (null with none) and its label's size.</summary>
        public (Color fill, Color text, Color icon, string tipTitle, string tipBody, Color? edge, int fontSize, float labelWidth)? DebugBarLook(string id)
        {
            var b = BarItemOf(id);
            if (b == null) return null;
            var edge = b.Button.transform.Find("Edge")?.GetComponent<FrameGraphic>();
            return (b.Button.targetGraphic.color, b.Text.color, b.IconImage != null ? b.IconImage.color : Color.clear, b.Tip.Title, b.Tip.Body,
                edge != null ? edge.color : (Color?)null, b.Text.cachedTextGenerator.fontSizeUsedForBestFit, ((RectTransform)b.Text.transform).rect.width);
        }
    }
}

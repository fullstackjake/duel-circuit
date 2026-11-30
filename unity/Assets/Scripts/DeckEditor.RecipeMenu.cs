using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The recipe menu (docs/dev/RECIPES-LESSON-SPEC-2026-11-29.md section 1, JAK-49): the campaign's Recipe button (or R)
    /// opens a dropdown of the recipes it can build, built like the ban list menu (DeckEditor.BanMenu): "Your recipes"
    /// (imported .ydk files), then "Unlocked recipes" (the ones you own a quarter of), each with its title, its owner or
    /// source and how much of it you own; the current deck's recipe (its title note) is marked. Up / Down, Enter, Esc and a
    /// click outside work as there. A pick builds it through <see cref="ApplyRecipe"/> (Undo reverts). With none ready the
    /// menu shows the line Recipe used to say, as its only (disabled) row. <see cref="NextRecipe"/> still cycles for the checks.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The campaign: who plays a recipe deck (its owner's name), for the recipe menu's second column; "" when unknown.</summary>
        public Func<string, string>? RecipeSource;

        /// <summary>A row of the recipe menu: a group header (<see cref="Index"/> -1), a recipe (its index in <see cref="_recipes"/>), or the no-recipe line (-2).</summary>
        private readonly struct RecipeRow
        {
            public readonly string Header;
            public readonly int Index;
            public RecipeRow(string header, int index) { Header = header; Index = index; }
            public bool IsRecipe => Index >= 0;
        }

        private RectTransform? _recipeMenu, _recipeMenuContent, _recipeMenuViewport, _recipeMenuMark;
        private readonly List<(RecipeRow row, RectTransform rt)> _recipeMenuRows = new List<(RecipeRow, RectTransform)>();
        private int _recipeCursor = -1, _recipeMenuFrame = -10;
        private string _recipeEmptyLine = "";

        /// <summary>The Recipe button and R: the menu opens, or closes when it's open.</summary>
        private void ToggleRecipeMenu()
        {
            if (_recipeMenu != null) CloseRecipeMenu();
            else OpenRecipeMenu();
        }

        /// <summary>The deck's own recipe: the recipe whose title is the deck's title note.</summary>
        private bool IsCurrentRecipe(Deck recipe) =>
            _deck.Notes.TryGetValue("title", out var title) && title.Length > 0 && title == DeckTitle(recipe.Name);

        /// <summary>The line the menu shows with no recipe ready (what Recipe said the first time).</summary>
        private string NoRecipeLine()
        {
            bool noneUnlocked = RecipeDecks != null && RecipeDecks().Count == 0;
            return noneUnlocked
                ? "No recipes yet: beat a duelist in the circuits to unlock their deck in the Recipe Book."
                : "You don't own enough of any unlocked recipe yet (a quarter of its cards). The Recipe Book sells recipe packs of the decks you've unlocked, the cards you're missing first.";
        }

        private void OpenRecipeMenu()
        {
            if (OwnedCards == null) return;
            var T = UiTheme.Current;
            CloseRecipeMenu();
            EnsureRecipes(_banlists[_banIndex]);
            var recipes = _recipes!;
            var rows = new List<RecipeRow>();
            var mine = Enumerable.Range(0, recipes.Count).Where(i => MyRecipes.IsMine(recipes[i].recipe.Name)).ToList();
            var unlocked = Enumerable.Range(0, recipes.Count).Where(i => !MyRecipes.IsMine(recipes[i].recipe.Name)).ToList();
            if (mine.Count > 0) { rows.Add(new RecipeRow("YOUR RECIPES", -1)); rows.AddRange(mine.Select(i => new RecipeRow("", i))); }
            if (unlocked.Count > 0) { rows.Add(new RecipeRow("UNLOCKED RECIPES", -1)); rows.AddRange(unlocked.Select(i => new RecipeRow("", i))); }
            _recipeEmptyLine = recipes.Count == 0 ? NoRecipeLine() : "";
            if (recipes.Count == 0) rows.Add(new RecipeRow("", -2));

            var root = Ui.Stretched("RecipeMenu", _root, Vector2.zero, Vector2.one);
            _recipeMenu = root;
            _recipeMenuFrame = Time.frameCount;
            // An invisible click catcher: a click outside closes the menu, no change (a dropdown, no dim).
            Ui.Clickable((RectTransform)Ui.Image(root, T.Scrim.WithAlpha(0.001f)).transform, CloseRecipeMenu);
            float listHeight = 0;
            bool firstHeader = true;
            foreach (var r in rows)
            {
                if (r.IsRecipe) listHeight += 40;
                else if (r.Index == -2) listHeight += 86;
                else { listHeight += 34 + (firstHeader ? 8 : 0); firstHeader = false; }
            }
            const float width = 600;
            float height = Mathf.Min(44 + listHeight + 8, 900);
            var panel = Box(root, 700, 96, width, height);
            panel.name = "RecipePanel";
            Ui.Image(panel, T.PanelDeep);
            panel.gameObject.AddComponent<Outline>().effectColor = T.Focus;
            var caption = Ui.Text(Box(panel, 16, 10, 300, 22), $"RECIPES  <color={T.TextDimHex}>{recipes.Count}</color>", TextRole.Caption, T.Caption, TextAnchor.MiddleLeft);
            caption.supportRichText = true;
            Ui.Text(Box(panel, 316, 10, width - 332, 22), recipes.Count > 0 ? "Enter build · Esc close" : "Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            var viewport = Box(panel, 8, 40, width - 16, height - 48);
            Ui.Image(viewport, new Color(0, 0, 0, 0.001f)); // theme: kept, an invisible raycast catcher for scrolling
            viewport.gameObject.AddComponent<RectMask2D>();
            _recipeMenuViewport = viewport;
            var content = Ui.Rect("List", viewport);
            content.anchorMin = content.anchorMax = new Vector2(0, 1);
            content.pivot = new Vector2(0, 1);
            content.anchoredPosition = Vector2.zero;
            float inner = width - 16;
            content.sizeDelta = new Vector2(inner, listHeight);
            _recipeMenuContent = content;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            scroll.inertia = false;
            _recipeMenuRows.Clear();
            float y = 0;
            firstHeader = true;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r.Index == -2)
                {
                    // No recipe ready: the line Recipe used to say, as a row that can't be picked.
                    var empty = Box(content, 0, y, inner, 84);
                    empty.name = "NoRecipe";
                    Ui.Image(empty, T.RowB);
                    var line = Ui.Text(Box(empty, 14, 6, inner - 28, 72), _recipeEmptyLine, TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
                    line.raycastTarget = false;
                    _recipeMenuRows.Add((r, empty));
                    y += 86;
                    continue;
                }
                if (!r.IsRecipe)
                {
                    if (firstHeader) { y += 8; firstHeader = false; }
                    int n = rows.Skip(i + 1).TakeWhile(x => x.IsRecipe).Count();
                    var header = Box(content, 0, y, inner, 32);
                    var text = Ui.Text(Box(header, 12, 8, inner - 24, 22), $"{r.Header}  <size=14><color={T.TextDimHex}>{n}</color></size>", TextRole.Small, T.Gold, TextAnchor.LowerLeft);
                    Typography.Strong(text);
                    text.supportRichText = true;
                    text.raycastTarget = false;
                    _recipeMenuRows.Add((r, header));
                    y += 34;
                    continue;
                }
                var (recipe, owned) = recipes[r.Index];
                bool current = IsCurrentRecipe(recipe);
                var row = Box(content, 0, y, inner, 38);
                row.name = "RecipeRow";
                Ui.Image(row, current ? T.RowSelected : T.RowB);
                var mark = Ui.Text(Box(row, 10, 0, 20, 38), current ? "✓" : "", TextRole.Small, T.Good);
                mark.raycastTarget = false;
                var title = Ui.Text(Box(row, 34, 0, 270, 38), RecipeTitle(recipe), TextRole.Body, T.Text, TextAnchor.MiddleLeft);
                Ui.OneLine(title, 16);
                title.raycastTarget = false;
                var source = Ui.Text(Box(row, 310, 0, 160, 38), RecipeSourceOf(recipe), TextRole.Small, T.TextMuted, TextAnchor.MiddleLeft);
                Ui.OneLine(source, 14);
                source.raycastTarget = false;
                var percent = Ui.Text(Box(row, 474, 0, inner - 484, 38), $"{Math.Round(owned * 100)}% owned", TextRole.Small, T.TextMuted, TextAnchor.MiddleRight);
                Ui.OneLine(percent, 14);
                percent.raycastTarget = false;
                int at = _recipeMenuRows.Count, index = r.Index;
                // (A pointer resting where the menu opened isn't a hover: the cursor starts on the current recipe.)
                Ui.Clickable(row, () => PickFromRecipeMenu(index), hover: () => { if (Time.frameCount - _recipeMenuFrame > 2) MoveRecipeCursor(at, scroll: false); }, style: HoverStyle.Row);
                _recipeMenuRows.Add((r, row));
                y += 40;
            }
            // The cursor on the current recipe (else the first), in view.
            int start = _recipeMenuRows.FindIndex(x => x.row.IsRecipe && IsCurrentRecipe(recipes[x.row.Index].recipe));
            if (start < 0) start = _recipeMenuRows.FindIndex(x => x.row.IsRecipe);
            _recipeMenuMark = null;
            _recipeCursor = -1;
            Canvas.ForceUpdateCanvases();
            if (start >= 0)
            {
                var rt = _recipeMenuRows[start].rt;
                float top = -rt.anchoredPosition.y, view = viewport.rect.height;
                content.anchoredPosition = new Vector2(0, Mathf.Clamp(top + rt.sizeDelta.y / 2 - view / 2, 0, Mathf.Max(0, listHeight - view)));
                MoveRecipeCursor(start, scroll: false);
            }
            root.SetAsLastSibling();
        }

        /// <summary>A recipe's title as the menu shows it (your own without the file prefix).</summary>
        private string RecipeTitle(Deck recipe) => DeckTitle(recipe.Name);

        /// <summary>A recipe's owner or source for the second column: "your .ydk" for your own, else who plays it.</summary>
        private string RecipeSourceOf(Deck recipe) =>
            MyRecipes.IsMine(recipe.Name) ? "your .ydk" : RecipeSource?.Invoke(recipe.Name) ?? "";

        private void CloseRecipeMenu()
        {
            if (_recipeMenu != null) Destroy(_recipeMenu.gameObject);
            _recipeMenu = null;
            _recipeMenuContent = null;
            _recipeMenuViewport = null;
            _recipeMenuMark = null;
            _recipeMenuRows.Clear();
            _recipeCursor = -1;
        }

        /// <summary>The cursor on a recipe row (headers and the no-recipe line never are); <paramref name="scroll"/>: the list follows it.</summary>
        private void MoveRecipeCursor(int at, bool scroll)
        {
            if (_recipeMenuContent == null || at < 0 || at >= _recipeMenuRows.Count || !_recipeMenuRows[at].row.IsRecipe) return;
            _recipeCursor = at;
            var rt = _recipeMenuRows[at].rt;
            ArrowNav.Mark(ref _recipeMenuMark, _recipeMenuContent, rt, 2);
            if (!scroll || _recipeMenuViewport == null) return;
            float top = -rt.anchoredPosition.y, bottom = top + rt.sizeDelta.y, view = _recipeMenuViewport.rect.height;
            float y = _recipeMenuContent.anchoredPosition.y;
            if (at > 0 && !_recipeMenuRows[at - 1].row.IsRecipe) top = -_recipeMenuRows[at - 1].rt.anchoredPosition.y;
            if (top < y) y = top;
            else if (bottom > y + view) y = bottom - view;
            _recipeMenuContent.anchoredPosition = new Vector2(0, Mathf.Clamp(y, 0, Mathf.Max(0, _recipeMenuContent.sizeDelta.y - view)));
        }

        /// <summary>The cursor <paramref name="steps"/> recipe rows on (headers skipped), stopping at the ends.</summary>
        private void StepRecipeCursor(int steps)
        {
            var list = Enumerable.Range(0, _recipeMenuRows.Count).Where(i => _recipeMenuRows[i].row.IsRecipe).ToList();
            if (list.Count == 0) return;
            int at = list.IndexOf(_recipeCursor);
            if (at < 0) at = 0;
            MoveRecipeCursor(list[Mathf.Clamp(at + steps, 0, list.Count - 1)], scroll: true);
        }

        /// <summary>A recipe picked in the menu: it closes and the recipe is built (Undo reverts); the cycling goes on after it.</summary>
        private void PickFromRecipeMenu(int index)
        {
            CloseRecipeMenu();
            if (OwnedCards == null || _recipes == null || index < 0 || index >= _recipes.Count) return;
            var (recipe, owned) = _recipes[index];
            _recipeIndex = index + 1;
            ApplyRecipe(recipe, owned, _banlists[_banIndex]);
        }

        /// <summary>The menu's keys (it takes them all while open): Up / Down, Page Up / Down (10), Home / End, Enter, Esc and R.</summary>
        private void RecipeMenuKeys(NavKeys k)
        {
            if (k.Esc || k.R) { CloseRecipeMenu(); return; }
            if (k.Enter)
            {
                if (_recipeCursor >= 0 && _recipeCursor < _recipeMenuRows.Count && _recipeMenuRows[_recipeCursor].row.IsRecipe) PickFromRecipeMenu(_recipeMenuRows[_recipeCursor].row.Index);
                return;
            }
            if (k.Up) StepRecipeCursor(-1);
            if (k.Down) StepRecipeCursor(+1);
            if (k.PageUp) StepRecipeCursor(-10);
            if (k.PageDown) StepRecipeCursor(+10);
            if (k.Home) StepRecipeCursor(-100000);
            if (k.End) StepRecipeCursor(+100000);
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: the recipe menu is open.</summary>
        public bool DebugRecipeMenuOpen => _recipeMenu != null;

        /// <summary>For checks: the menu's rows, top to bottom ("# HEADER", "✓ title · source · n% owned" for the current one, "- line" for none ready).</summary>
        public List<string> DebugRecipeMenuRows() => _recipeMenuRows.Select(r =>
            r.row.Index == -2 ? $"- {_recipeEmptyLine}"
            : !r.row.IsRecipe ? $"# {r.row.Header}"
            : $"{(IsCurrentRecipe(_recipes![r.row.Index].recipe) ? "✓ " : "")}{RecipeTitle(_recipes![r.row.Index].recipe)} · {RecipeSourceOf(_recipes[r.row.Index].recipe)} · {Math.Round(_recipes[r.row.Index].owned * 100)}% owned").ToList();

        /// <summary>For checks: the recipe under the menu's keyboard cursor (its title; "" when shut or on none).</summary>
        public string DebugRecipeCursor => _recipeMenu != null && _recipeCursor >= 0 && _recipeCursor < _recipeMenuRows.Count && _recipeMenuRows[_recipeCursor].row.IsRecipe
            ? RecipeTitle(_recipes![_recipeMenuRows[_recipeCursor].row.Index].recipe) : "";

        /// <summary>For checks: the centre on screen of the Recipe button.</summary>
        public Vector2 DebugRecipeButtonOnScreen => _recipeButton != null ? OnScreen(_recipeButton.transform) : Vector2.zero;

        /// <summary>For checks: the centre on screen of the open menu's row for a recipe (by title; null when not in view or shut).</summary>
        public Vector2? DebugRecipeRowOnScreen(string title)
        {
            var row = _recipeMenuRows.FirstOrDefault(r => r.row.IsRecipe && RecipeTitle(_recipes![r.row.Index].recipe) == title);
            return row.rt == null ? (Vector2?)null : OnScreen(row.rt);
        }

        /// <summary>For checks: a point on screen outside the open menu (the editor's search area, left of it).</summary>
        public Vector2 DebugOutsideRecipeMenu => OnScreen(_root) + new Vector2(-Screen.width * 0.35f, -Screen.height * 0.2f);

        /// <summary>For checks: the recipe list is made again on next use (the campaign's recipes changed).</summary>
        public void DebugResetRecipes() { _recipes = null; _noRecipeSaid = null; }

        /// <summary>For checks: the Recipe button's tooltip.</summary>
        public string DebugRecipeTip => _recipeButton != null ? _recipeButton.GetComponent<TipOnHover>()?.Body ?? "" : "";

        /// <summary>For checks: the deck's title note ("" when none).</summary>
        public string DebugDeckTitle => _deck.Notes.TryGetValue("title", out var t) ? t : "";
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The recipe Picker (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md B.4, stage P2; it replaced JAK-49's dropdown): the
    /// campaign's Recipe button (or R) opens BUILD FROM A RECIPE, grouped YOUR RECIPES (imported .ydk files), UNLOCKED RECIPES
    /// (the ones you own a quarter of) and NEED MORE CARDS (unlocked, under a quarter owned: shown, not buildable), each with
    /// its owner and how much of it you own, the current deck's recipe ticked. Sorts (kept per Picker): Newest first (the
    /// Recipe Book's unlock stamps), Strongest first, A-Z, Most owned, each within its group. A pick builds it through
    /// <see cref="ApplyRecipe"/> (Undo reverts); "Build as a new deck" (Shift+Enter, the pad's Y) builds it, then opens Save
    /// as with its title filled in. With no recipe at all the Picker shows the line Recipe used to say.
    /// <see cref="NextRecipe"/> still cycles for the checks.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The recipe Picker's id (its sort is kept as PlayerPrefs "picker.sort.editor.recipe").</summary>
        public const string RecipePickerId = "editor.recipe";

        /// <summary>The campaign: who plays a recipe deck (its owner's name), for the recipe Picker's second column; "" when unknown.</summary>
        public Func<string, string>? RecipeSource;

        /// <summary>The campaign: a recipe deck's unlock stamp (the Recipe Book's; higher is newer, 0 for none), for "Newest first".</summary>
        public Func<string, int>? RecipeStamp;

        /// <summary>The decks' strength ratings (Elo by deck name), for stars and "Strongest first"; null: none rated.</summary>
        public IReadOnlyDictionary<string, double>? DeckRatings;

        /// <summary>Unlocked recipes you own under a quarter of (most owned first), made with <see cref="_recipes"/>; never built.</summary>
        private List<(Deck recipe, double owned)> _shortRecipes = new List<(Deck, double)>();

        private const string NeedMoreWhy = "Own a quarter of its cards to build it. The Recipe Book sells its pack.";

        /// <summary>The Recipe button and R: the Picker opens (R closes it again while it has no search row).</summary>
        private void ToggleRecipeMenu()
        {
            if (RecipePickerOpen) CloseRecipeMenu();
            else OpenRecipeMenu();
        }

        /// <summary>The recipe Picker is the open Picker.</summary>
        private static bool RecipePickerOpen => Picker.DebugSpecId == RecipePickerId;

        /// <summary>The deck's own recipe: the recipe whose title is the deck's title note.</summary>
        private bool IsCurrentRecipe(Deck recipe) =>
            _deck.Notes.TryGetValue("title", out var title) && title.Length > 0 && title == DeckTitle(recipe.Name);

        /// <summary>The line the Picker shows with no recipe at all (what Recipe said the first time).</summary>
        private string NoRecipeLine()
        {
            bool noneUnlocked = RecipeDecks != null && RecipeDecks().Count == 0;
            return noneUnlocked
                ? "No recipes yet: beat a duelist in the circuits to unlock their deck in the Recipe Book."
                : "You don't own enough of any unlocked recipe yet (a quarter of its cards). The Recipe Book sells recipe packs of the decks you've unlocked, the cards you're missing first.";
        }

        private void OpenRecipeMenu()
        {
            if (OwnedCards == null || InCapsule) return; // (no recipes in a capsule: DeckEditor.Capsule)
            var T = UiTheme.Current;
            var list = _banlists[_banIndex];
            EnsureRecipes(list);
            var recipes = _recipes!;
            var rows = new List<(Deck recipe, double owned, string group, bool enabled)>();
            rows.AddRange(recipes.Where(r => MyRecipes.IsMine(r.recipe.Name)).Select(r => (r.recipe, r.owned, "YOUR RECIPES", true)));
            rows.AddRange(recipes.Where(r => !MyRecipes.IsMine(r.recipe.Name)).Select(r => (r.recipe, r.owned, "UNLOCKED RECIPES", true)));
            rows.AddRange(_shortRecipes.Select(r => (r.recipe, r.owned, "NEED MORE CARDS", false)));
            var stamps = new Dictionary<string, int>();
            var elo = new Dictionary<string, double>();
            var items = new List<PickerItem>();
            string current = "";
            foreach (var (recipe, owned, group, enabled) in rows)
            {
                var name = recipe.Name;
                if (items.Any(i => i.Id == name)) continue;
                stamps[name] = MyRecipes.IsMine(name) ? 0 : RecipeStamp?.Invoke(name) ?? 0;
                elo[name] = DeckRatings != null && DeckRatings.TryGetValue(name, out var e) ? e : double.NaN;
                if (current.Length == 0 && IsCurrentRecipe(recipe)) current = name;
                var source = RecipeSourceOf(recipe);
                var r = recipe;
                double o = owned;
                items.Add(new PickerItem
                {
                    Id = name, Title = RecipeTitle(recipe), Second = source, Group = group, SearchWords = name,
                    Right = $"{Math.Round(owned * 100)}% owned", Tone = enabled ? PickerTone.Normal : PickerTone.Muted,
                    Enabled = enabled, DisabledWhy = enabled ? "" : NeedMoreWhy,
                    Preview = () => RecipePreview(r, o, list, source),
                });
            }
            var order = items.Select((item, i) => (item.Id, i)).ToDictionary(x => x.Id, x => x.i);
            var owns = rows.GroupBy(r => r.recipe.Name).ToDictionary(g => g.Key, g => g.First().owned);
            // Each sort orders the rows within their group; the groups keep their places.
            IReadOnlyList<PickerItem> Within(IReadOnlyList<PickerItem> all, Func<IEnumerable<PickerItem>, IOrderedEnumerable<PickerItem>> sort) =>
                all.GroupBy(i => i.Group).SelectMany(g => sort(g).ThenBy(i => order[i.Id])).ToList();
            var sorts = new List<(string, Func<IReadOnlyList<PickerItem>, IReadOnlyList<PickerItem>>)>
            {
                ("Newest first", all => Within(all, g => g.OrderByDescending(i => stamps[i.Id]))),
                ("Strongest first", all => Within(all, g => g.OrderBy(i => double.IsNaN(elo[i.Id]) ? 1 : 0).ThenByDescending(i => double.IsNaN(elo[i.Id]) ? 0 : elo[i.Id]))),
                ("A-Z", all => Within(all, g => g.OrderBy(i => i.Title, StringComparer.OrdinalIgnoreCase))),
                ("Most owned", all => Within(all, g => g.OrderByDescending(i => owns[i.Id]))),
            };
            var spec = new PickerSpec
            {
                Id = RecipePickerId, Title = "BUILD FROM A RECIPE", CurrentId = current, Items = items, Noun = "recipes",
                // With nothing to choose: no preview, no sort chip (it would sit past the narrow panel's edge), no second action.
                Empty = NoRecipeLine(), PreviewPane = items.Count > 0, Sorts = items.Count > 0 ? sorts : null,
                Second = items.Count > 0 ? ("Build as a new deck", BuildAsNewDeck) : null,
            };
            Picker.Open(_root, spec, id => { if (IsOpen) PickRecipe(id); });
        }

        /// <summary>The recipe Picker's preview: who plays it, its strength, how much of it you own and how it fits the ban list.</summary>
        private string RecipePreview(Deck recipe, double owned, Banlist list, string source)
        {
            var T = UiTheme.Current;
            var lines = new List<string>();
            lines.Add(MyRecipes.IsMine(recipe.Name) ? "Your own recipe (an imported .ydk)." : source.Length > 0 ? $"{source}'s deck." : "An unlocked recipe.");
            if (DeckRatings != null && StrengthText.Stars(DeckStrength.StarsFor(DeckRatings, recipe.Name), T) is { Length: > 0 } stars) lines.Add("Strength " + stars);
            lines.Add($"You own {Math.Round(owned * 100)}% of it.");
            int over = DeckRules.Validate(recipe, list, _cards).Count;
            lines.Add(over == 0 ? $"<color={T.GoodHex}>Fits {list.Name}.</color>"
                : $"<color={T.WarnHex}>{over} problem{(over == 1 ? "" : "s")} under {list.Name}:</color> building it trims what the list doesn't allow.");
            return string.Join("\n", lines);
        }

        /// <summary>A recipe's title as the Picker shows it (your own without the file prefix).</summary>
        private string RecipeTitle(Deck recipe) => DeckTitle(recipe.Name);

        /// <summary>A recipe's owner or source for the second column: "your .ydk" for your own, else who plays it.</summary>
        private string RecipeSourceOf(Deck recipe) =>
            MyRecipes.IsMine(recipe.Name) ? "your .ydk" : RecipeSource?.Invoke(recipe.Name) ?? "";

        /// <summary>Closes the recipe Picker when it's the open one (no change).</summary>
        private void CloseRecipeMenu()
        {
            if (RecipePickerOpen) Picker.Close();
        }

        /// <summary>Any Picker the editor opened (recipe, bot, bot deck, Seen in duels) is the open one: their ids start "editor.".</summary>
        private static bool EditorPickerOpen => Picker.DebugSpecId.StartsWith("editor.", StringComparison.Ordinal);

        /// <summary>The editor closing (or opening a deck): its own Picker goes with no change; another screen's stays.</summary>
        private void CloseEditorPickers()
        {
            if (EditorPickerOpen) Picker.Close();
        }

        /// <summary>A recipe picked: it's built (Undo reverts); the cycling goes on after it. False when it isn't one that builds.</summary>
        private bool PickRecipe(string id)
        {
            if (OwnedCards == null || _recipes == null) return false;
            int index = _recipes.FindIndex(r => r.recipe.Name == id);
            if (index < 0) return false;
            var (recipe, owned) = _recipes[index];
            _recipeIndex = index + 1;
            ApplyRecipe(recipe, owned, _banlists[_banIndex]);
            return true;
        }

        /// <summary>
        /// "Build as a new deck" (fix round): it never costs the open deck. With unsaved changes the editor's "Save changes?"
        /// question comes first (Cancel there builds nothing). Then the recipe is built and Save as opens with its title as the
        /// name; Cancel in Save as (its button, Esc, B, a click outside) puts the editor back as it was before the build (cards,
        /// name, undo, unsaved state), and Save makes the new deck the open one, the old deck's file untouched. A title another
        /// deck already has (a built-in recipe's file is named like its title) gets the dialog's numbering, "Title (2)", fitted
        /// to the name length as Save as's own suggestion is.
        /// </summary>
        private void BuildAsNewDeck(string id)
        {
            if (!IsOpen || _recipes == null || _recipes.FindIndex(r => r.recipe.Name == id) < 0) return;
            _leaveFor = "build";
            AskFirst(() => BuildThenName(id));
        }

        /// <summary>The editor before "Build as a new deck" built over it: put back when its Save as is cancelled.</summary>
        private sealed class BeforeBuild
        {
            public Deck Deck = null!;
            public string? SavedName;
            public bool Dirty, Rebuilt;
            public (Deck, string)[] Undo = Array.Empty<(Deck, string)>(), Redo = Array.Empty<(Deck, string)>();
            public int RecipeIndex;
        }
        private BeforeBuild? _beforeBuild;

        private void BuildThenName(string id)
        {
            _leaveFor = null;
            if (!IsOpen) return;
            var before = new BeforeBuild
            {
                Deck = _deck.Clone(), SavedName = _savedName, Dirty = _dirty, Rebuilt = _rebuilt,
                Undo = _undo.ToArray(), Redo = _redo.ToArray(), RecipeIndex = _recipeIndex,
            };
            if (!PickRecipe(id)) return;
            _beforeBuild = before;
            OpenNameDialog(rename: false, suggestion: NewDeckName(DeckTitle(id)));
        }

        /// <summary>The recipe's title as a new deck's name: as it is, else "Title (2)", "(3)"... cut to fit the name length.</summary>
        private string NewDeckName(string title)
        {
            string Fit(string ending) => (title.Length + ending.Length > DeckLibrary.MaxNameLength
                ? title.Substring(0, Math.Max(1, DeckLibrary.MaxNameLength - ending.Length)).TrimEnd() : title) + ending;
            var name = Fit("");
            for (int n = 2; n < MaxNameTries && _library.Clash(name) != null; n++) name = Fit($" ({n})");
            return name;
        }

        /// <summary>Save as after "Build as a new deck" was cancelled: the editor exactly as before the build.</summary>
        private void UndoBuildAsNew()
        {
            if (_beforeBuild is not BeforeBuild b) return;
            _beforeBuild = null;
            _deck = b.Deck;
            _savedName = b.SavedName;
            _rebuilt = b.Rebuilt;
            _recipeIndex = b.RecipeIndex;
            _undo.Clear();
            foreach (var u in b.Undo.Reverse()) _undo.Push(u);
            _redo.Clear();
            foreach (var r in b.Redo.Reverse()) _redo.Push(r);
            _dirty = b.Dirty;
            // The recovery copy is the deck as it is again: its unsaved edits, or none.
            if (_dirty) Autosave(); else ClearRecovery();
            ShowName(_deck.Name);
            RefreshDeck();
            SetStatus($"Cancelled: nothing was built, and {ShownName} is as it was{(_dirty ? " (its changes still unsaved)" : "")}.");
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        /// <summary>For checks: the recipe Picker is open.</summary>
        public bool DebugRecipeMenuOpen => RecipePickerOpen;

        /// <summary>For checks: the recipe Picker's rows (<see cref="Picker.DebugRows"/>: "# GROUP n", "✓ title · source · n% owned", "- line"); empty when shut.</summary>
        public List<string> DebugRecipeMenuRows() => RecipePickerOpen ? Picker.DebugRows() : new List<string>();

        /// <summary>For checks: the recipe under the Picker's cursor (its title; "" when shut or on none).</summary>
        public string DebugRecipeCursor => RecipePickerOpen ? Picker.DebugCursor : "";

        /// <summary>For checks: the centre on screen of the Recipe button.</summary>
        public Vector2 DebugRecipeButtonOnScreen => _recipeButton != null ? OnScreen(_recipeButton.transform) : Vector2.zero;

        /// <summary>For checks: the centre on screen of the open Picker's row for a recipe (by title; null when not in view or shut).</summary>
        public Vector2? DebugRecipeRowOnScreen(string title) => RecipePickerOpen ? Picker.DebugRowOnScreen(title) : null;

        /// <summary>For checks: a point on screen outside the open Picker (on its dim).</summary>
        public Vector2 DebugOutsideRecipeMenu => RecipePickerOpen ? Picker.DebugOutsideOnScreen : OnScreen(_root) + new Vector2(-Screen.width * 0.35f, -Screen.height * 0.2f);

        /// <summary>For checks: the recipe list is made again on next use (the campaign's recipes changed).</summary>
        public void DebugResetRecipes() { _recipes = null; _shortRecipes = new List<(Deck, double)>(); _noRecipeSaid = null; }

        /// <summary>For checks: opens the recipe Picker, as the Recipe button does.</summary>
        public void DebugOpenRecipeMenu() => OpenRecipeMenu();

        /// <summary>For checks: the Recipe button's tooltip.</summary>
        public string DebugRecipeTip => _recipeButton != null ? _recipeButton.GetComponent<TipOnHover>()?.Body ?? "" : "";

        /// <summary>For checks: the deck's title note ("" when none).</summary>
        public string DebugDeckTitle => _deck.Notes.TryGetValue("title", out var t) ? t : "";
    }
}

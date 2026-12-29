using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ygo.Engine.Data;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The screens that stay navy in every palette (JAK-214): each is made anew in Classic and in Ink black, walked through
    /// its states, and must have every color the same and no edge. Each <see cref="UiTheme.Hold"/> is named, and its screen's
    /// row fails unless it was met: one taken out, or a new one not listed here, shows. `-palettemutant hold:&lt;site&gt;` takes one
    /// out, `hold-each` every one in turn.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>One build of a held screen: its own object (the game's own screens are left alone) and what was read.</summary>
        private sealed class HeldPass
        {
            public GameObject Home = null!;
            public readonly List<string> Colors = new List<string>();
            public int Edges, States;

            /// <summary>Reads everything under <paramref name="root"/> as it stands, shown or not.</summary>
            public void Take(Transform root)
            {
                States++;
                Colors.AddRange(ColorsUnder(root, hidden: true).Select(c => $"{States}: {c}"));
                Edges += EdgesUnder(root);
            }
        }

        private (string name, string[] sites, bool shot, Func<HeldPass, IEnumerator> draw)[] HeldScreens() => new (string, string[], bool, Func<HeldPass, IEnumerator>)[]
        {
            ("the title", new[] { "title" }, false, HeldTitle),
            ("the main menu", new[] { "menu" }, false, HeldMenu),
            ("the story screen", new[] { "story" }, false, HeldStory),
            ("the loading screen", new[] { "loading" }, false, HeldLoading),
            ("Tag Duel setup", new[] { "tag-setup", "tag-setup-seats" }, true, HeldTagSetup),
            ("the board chooser", new[] { "board-chooser" }, false, HeldChooser),
            ("the Recipe Book", new[] { "recipes", "recipe-order", "recipe-list", "recipe-detail", "my-recipe" }, true, HeldRecipes),
            ("the Grading Desk", new[] { "grading", "grading-tab", "grading-reveal", "special-order", "special-order-search" }, true, HeldGrading),
            ("structure decks", new[] { "structures", "structure-list" }, true, HeldStructures),
            ("Replays", new[] { "replays", "replay-list" }, true, HeldReplays),
        };

        private IEnumerable<string> HeldSites => HeldScreens().SelectMany(h => h.sites);

        private IEnumerator HeldRows(Func<string, IEnumerator> shot, Action<string, bool> report)
        {
            var reduced = FxSettings.ReducedMotionOverride;
            FxSettings.ReducedMotionOverride = true; // (nothing part way through a fade)
            _heldLineup = null;
            foreach (var screen in HeldScreens())
            {
                if (!PaletteMutant.Is("hold-each")) { yield return HeldRow(screen, shot, report); continue; }
                // (Each hold taken out in turn: every one of these rows must fail.)
                foreach (var site in screen.sites)
                {
                    PaletteMutant.Without = site;
                    yield return HeldRow(screen, shot, report);
                }
                PaletteMutant.Without = "";
            }
            FxSettings.ReducedMotionOverride = reduced;
        }

        private IEnumerator HeldRow((string name, string[] sites, bool shot, Func<HeldPass, IEnumerator> draw) screen, Func<string, IEnumerator> shot, Action<string, bool> report)
        {
            var (name, sites, shoot, draw) = screen;
            var profile = _campaign.Profile!;
            var passes = new List<HeldPass>();
            var met = new HashSet<string>();
            foreach (var palette in new[] { Palette.Classic, Palette.InkBlack })
            {
                TakeLook(palette, Place.MainStreet);
                var seen = new HashSet<string>(profile.Seen); // (opening the Recipe Book takes a NEW badge away)
                var pass = new HeldPass { Home = new GameObject("Held") };
                pass.Home.transform.SetParent(transform, false);
                UiTheme.DebugHeld = new HashSet<string>();
                yield return draw(pass);
                met = UiTheme.DebugHeld;
                UiTheme.DebugHeld = null;
                if (shoot && palette == Palette.InkBlack && PaletteMutant.Without.Length == 0)
                {
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return shot($"ink-stays-{name.Replace("the ", "").Replace(' ', '-').ToLowerInvariant()}");
                }
                Destroy(pass.Home);
                profile.Seen.IntersectWith(seen);
                passes.Add(pass);
                yield return null;
            }
            var (classic, ink) = (passes[0], passes[1]);
            var odd = ink.Colors.Except(classic.Colors).ToList();
            var missed = sites.Except(met).ToList();
            var unknown = met.Except(sites).ToList();
            report($"{name} keeps Classic in Ink black ({classic.Colors.Count} graphics in {classic.States} state{(classic.States == 1 ? "" : "s")}, {ink.Edges} edges; held: {string.Join(", ", met.OrderBy(m => m))}"
                   + (odd.Count > 0 ? $"; {odd.Count} differ: {string.Join("; ", odd.Take(4))}" : "")
                   + (missed.Count > 0 ? $"; not held: {string.Join(", ", missed)}" : "") + (unknown.Count > 0 ? $"; not listed: {string.Join(", ", unknown)}" : "") + ")",
                classic.Colors.Count > 3 && classic.Colors.SequenceEqual(ink.Colors) && classic.Edges + ink.Edges == 0 && missed.Count == 0 && unknown.Count == 0);
        }

        private IEnumerator HeldTitle(HeldPass pass)
        {
            pass.Home.AddComponent<TitleScreen>().Init(_cardPack);
            pass.Take(pass.Home.transform); // (at once: its own light and prompt move with time)
            yield break;
        }

        private IEnumerator HeldMenu(HeldPass pass)
        {
            var menu = pass.Home.AddComponent<MainMenu>();
            menu.Init();
            menu.HasCampaign = menu.HasScorebook = () => true;
            menu.Open();
            pass.Take(pass.Home.transform);
#if ENABLE_INPUT_SYSTEM
            PadFocus.Unregister(menu);
            PadFocus.Clear(menu.Root);
#endif
            yield break;
        }

        private IEnumerator HeldStory(HeldPass pass)
        {
            pass.Home.AddComponent<StoryScreen>().Init(_cardPack, _library, _roster);
            pass.Take(pass.Home.transform);
            yield break;
        }

        private IEnumerator HeldLoading(HeldPass pass)
        {
            var screen = LoadingScreen.Show();
            pass.Take(screen.transform);
            screen.Remove();
            yield break;
        }

        /// <summary>The seats the first build drew at random, for the second.</summary>
        private (int[] characters, string[] decks)? _heldLineup;

        private IEnumerator HeldTagSetup(HeldPass pass)
        {
            var setup = pass.Home.AddComponent<TagSetupScreen>();
            setup.Init(_roster, IsFreeCharacter, c => c < 0 ? _allDecks : DeckChoices(_roster[c]));
            if (_heldLineup is var (characters, decks))
            {
                characters.CopyTo(setup.DebugLineup.Characters, 0);
                decks.CopyTo(setup.DebugLineup.Decks, 0);
            }
            setup.Open();
            _heldLineup = (setup.DebugLineup.Characters.ToArray(), setup.DebugLineup.Decks.ToArray());
            pass.Take(pass.Home.transform);
#if ENABLE_INPUT_SYSTEM
            PadFocus.RemoveSource(setup);
            PadFocus.Unregister(setup);
#endif
            yield break;
        }

        private IEnumerator HeldChooser(HeldPass pass)
        {
            var chooser = BoardChooser.Open(_view.PadRoot!, _ => { });
            pass.Take(chooser.transform);
            chooser.Close();
            yield break;
        }

        private IEnumerator HeldRecipes(HeldPass pass)
        {
            var book = pass.Home.AddComponent<RecipeBookScreen>();
            book.Init(_campaign, _library, _cardPack);
            book.Open();
            pass.Take(pass.Home.transform);
            yield return null;
            var mine = _campaign.MyRecipes.Add(_library.Load(_campaign.Profile!.Deck), "palette check");
            bool shown = book.DebugSelectMine(mine);
            yield return null; // (the rows it replaced are gone)
            if (shown) pass.Take(pass.Home.transform);
            _campaign.MyRecipes.Delete(mine);
        }

        private IEnumerator HeldGrading(HeldPass pass)
        {
            var desk = pass.Home.AddComponent<GradingDeskScreen>();
            desk.Init(_campaign, _cardPack);
            for (int tab = 0; tab < 3; tab++) // (Grade, Sell, Used)
            {
                desk.DebugShow(tab);
                yield return null;
                pass.Take(pass.Home.transform);
            }
            // A slab's reveal, to its button.
            desk.DebugReveal(new CardCopy { Code = _cardPack.All.First(c => c.Alias == 0).Code, Rarity = Rarity.UltraRare, Grade = 8, Slab = 8, Floor = 8, Seed = 7919, Printed = "2002-03" });
            for (float until = Time.realtimeSinceStartup + 10; !desk.DebugRevealButton && Time.realtimeSinceStartup < until;) yield return null;
            yield return new WaitForSecondsRealtime(0.8f); // (the number's echo has faded)
            pass.Take(pass.Home.transform);
            desk.DebugFinishReveal();
            for (float until = Time.realtimeSinceStartup + 5; desk.DebugRevealing && Time.realtimeSinceStartup < until;) yield return null;
            yield return null;
            desk.DebugSpecialOrder("dragon");
            yield return null;
            pass.Take(pass.Home.transform);
        }

        private IEnumerator HeldStructures(HeldPass pass)
        {
            var screen = pass.Home.AddComponent<StructureScreen>();
            screen.Init(_campaign, _library, _cardPack);
            screen.Open();
            pass.Take(pass.Home.transform);
            yield break;
        }

        private IEnumerator HeldReplays(HeldPass pass)
        {
            var browser = pass.Home.AddComponent<ReplayBrowser>();
            browser.Init(_replays);
            browser.Open();
            pass.Take(pass.Home.transform);
#if ENABLE_INPUT_SYSTEM
            PadFocus.RemoveSource(browser);
            PadFocus.Unregister(browser);
#endif
            yield break;
        }
    }
}

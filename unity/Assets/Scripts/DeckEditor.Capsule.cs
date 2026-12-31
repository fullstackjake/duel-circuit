using System;
using System.Collections.Generic;
using System.IO;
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
    /// Gus's Time Capsule's deck editor (JAK-54 stage U2; docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.3): the deck editor over the
    /// sealed pile only, the pile as <see cref="OwnedCards"/> (the loaner pattern). No ban list (No limits), no release filter, no Ban
    /// Passes, no recipes, no wishlist, no Find in packs or Trader, no versions, no rename, Save as, Delete, New, Decks or Import.
    /// Save writes through the session's own save callback only, never the deck library, a recovery file, favorites or seen.txt:
    /// every one of those writers returns at once while <see cref="InCapsule"/> (the guards sit at each writer, in the files that
    /// own them). Leaving puts the editor back exactly as it was (its list indexes, scope, look and collection), then calls the
    /// session's closed callback instead of <see cref="Closed"/>.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>The name a capsule deck carries (CapsulePlay.Canonical's).</summary>
        private const string CapsuleDeckName = "capsule:you";

        private sealed class CapsuleSession
        {
            public Func<Deck> AutoBuild = null!;
            public bool AutoBuildAllowed;
            /// <summary>The session's save: false when it refused the deck (then nothing was saved, and the editor says so).</summary>
            public Func<Deck, bool> Save = null!;
            public Action Closed = null!;
            public Func<Deck, IReadOnlyList<string>>? Problems;
            // The editor as it was before the session (put back when it ends).
            public string BanName = "", FreeName = "", CampaignName = "";
            public int BanIndex, FreeIndex, CampaignIndex, Scope, Look;
            public FormatRules? Format;
            public TextRules? CircuitTexts;
            public string BuildLabel = "", BuildTipTitle = "", BuildTipBody = "";
            // The card looks the app draws from your binder: the pile's while the session lasts, yours again after.
            public Func<uint, CopyLook?>? OwnedLook;
            public Func<uint, Rarity?>? OwnedRarity;
            public Func<uint, IReadOnlyList<CardCopy>>? CopiesOf;
            public bool StylePicker;
        }

        private CapsuleSession? _capsule;
        /// <summary>Inside OpenCapsule's own call of Open: its NewDeck is the opening's, not a player's New.</summary>
        private bool _capsuleOpening;

        /// <summary>A capsule deck is being built: the writers and the off list stay shut.</summary>
        private bool InCapsule => _capsule != null;

        /// <summary>A check's mutant (-capsulemutant ed:...): one capsule rule switched off, so its row must fail.</summary>
        private static bool CapsuleMutant(string name) => CampaignState.DebugCapsuleMutant == name;

        /// <summary>
        /// Opens the editor over <paramref name="pile"/> with <paramref name="deck"/> in it. <paramref name="save"/> gets a legal deck
        /// (Main 40-60, Extra up to 15, no Side, each card at most min(3, the pile's copies), and whatever <paramref name="problems"/>
        /// says); <paramref name="closed"/> runs when the editor closes. <paramref name="problems"/> (optional, beyond spec 4.3's
        /// signature) is the engine's own check (CapsulePlay.DeckProblems), so the editor never calls save with a deck it refuses.
        /// </summary>
        public void OpenCapsule(Deck deck, Collection pile, Func<Deck> autoBuild, bool autoBuildAllowed, Func<Deck, bool> save, Action closed,
            Func<Deck, IReadOnlyList<string>>? problems = null)
        {
            // A session left open (closed from outside): its state back first. Its closed callback is dropped on purpose: the new
            // session's own takes its place, and both lead back to the same capsule screen (running it would show that screen now).
            if (InCapsule) EndCapsule();
            int Clamp(int i) => Mathf.Clamp(i, 0, _banlists.Count - 1);
            var s = new CapsuleSession
            {
                AutoBuild = autoBuild, AutoBuildAllowed = autoBuildAllowed, Save = save, Closed = closed, Problems = problems,
                BanIndex = _banIndex, FreeIndex = _freeBanIndex, CampaignIndex = _campaignBanIndex,
                BanName = _banlists[Clamp(_banIndex)].Name, FreeName = _banlists[Clamp(_freeBanIndex)].Name, CampaignName = _banlists[Clamp(_campaignBanIndex)].Name,
                Scope = _scope, Look = _look, Format = _format, CircuitTexts = _circuitTexts,
                OwnedLook = CardFoil.OwnedLook, OwnedRarity = CardFoil.OwnedRarity, CopiesOf = CardDetail.CopiesOf, StylePicker = _cardDetail.StylePicker,
            };
            void OpenNow()
            {
                _capsuleOpening = true;
                try { Open(null, pile, Banlist.None.Name, (FormatRules?)null); }
                finally { _capsuleOpening = false; }
                CapsuleFaultAt("open");
                // The cards wear the pile's rarity and look, never your binder's copy (and no art style is chosen here: that writes a preference).
                CardFoil.OwnedLook = code => OwnedCards?.CopiesOf(code) is { Count: > 0 } copies ? copies[0].Look : (CopyLook?)null;
                CardFoil.OwnedRarity = code => OwnedCards?.Best(code);
                CardDetail.CopiesOf = null;
                _cardDetail.StylePicker = false;
                // The pile only, every card as itself; No limits.
                _scope = ScopeOwned;
                _look = LookAny;
                int none = _banlists.FindIndex(b => b.Name == Banlist.None.Name);
                _banIndex = none >= 0 ? none : 0;
                _deck = deck.Clone();
                _deck.Name = CapsuleDeckName;
                _deck.Campaign = true;
                _deck.Starters.Clear();
                _preferred.Clear();
                _preferredArt.Clear();
                _undo.Clear();
                _redo.Clear();
                _dirty = false;
                _rebuilt = false;
                _savedName = null;
                _confirm = null;
                _capsuleSaves = 0;
                ApplyCapsuleLook(s);
                RefreshDeck();
                RunSearch();
                if (_results.Count > 0) FocusResult(_results[0], viewed: false);
                SetStatus($"Your capsule pile: {pile.Total} cards. A deck is 40 to 60 of them, at most 3 of a card, no Side Deck.");
            }
            KeepOwnedForCapsule();
            _capsule = s;
            try { OpenNow(); }
            catch
            {
                // A throw while opening: the session ends here (the collection, looks and mode put back), the editor hides, and the
                // closed callback runs, so the player is never left on a half-open capsule editor.
                Action? back = null;
                try { back = EndCapsule(); }
                finally
                {
                    _capsuleOpening = false;
                    _root.gameObject.SetActive(false);
                    DropPadLegend(); // (Open had set it)
                    (back ?? s.Closed)();
                }
                throw;
            }
        }

        /// <summary>
        /// The capsule screen's "Build by hand" (DuelController.Capsule's one line): the open sitting's pile and deck, Auto-build as
        /// the tape allows, Save through CapsulePlay.SetDeck (then the seat, then the save file), back to the capsule screen on leaving.
        /// </summary>
        public void OpenCapsuleSitting(CapsuleState state, Capsules data, ICardDataProvider cards, Action saveGame, Action back)
        {
            if (state.Active is not CapsuleRun a) { back(); return; }
            OpenCapsule(a.Deck ?? new Deck { Name = CapsuleDeckName, Campaign = true }, a.Pile,
                () => CapsulePlay.AutoBuild(state, cards),
                CapsulePlay.AutoBuildAllowed(state, data),
                deck =>
                {
                    if (!CapsulePlay.SetDeck(state, deck, cards)) return false; // the engine refused: nothing saved, the editor says so
                    CapsulePlay.ToSeat(state);
                    saveGame();
                    return true;
                },
                back,
                deck => CapsulePlay.DeckProblems(state, deck, cards));
        }

        /// <summary>
        /// The session ends (Close, or an Open from elsewhere): the editor's bar, left column, collection, lists, scope and look as
        /// they were. Returns the session's closed callback (null with no session).
        /// </summary>
        private Action? EndCapsule()
        {
            var s = _capsule;
            if (s == null) return null;
            if (CapsuleMutant("ed:leak")) return s.Closed; // (the check's mutant: the mode stays on)
            bool putBack = false;
            try
            {
                PutBackAfterCapsule(s);
                putBack = true;
                _format = s.Format;
                _circuitTexts = s.CircuitTexts;
                int At(string name, int index) { int i = _banlists.FindIndex(b => b.Name == name); return i >= 0 ? i : Mathf.Clamp(index, 0, _banlists.Count - 1); }
                _banIndex = At(s.BanName, s.BanIndex);
                _freeBanIndex = At(s.FreeName, s.FreeIndex);
                _campaignBanIndex = At(s.CampaignName, s.CampaignIndex);
                _scope = s.Scope;
                _look = s.Look;
                _recipes = null;
                _capsule = null;
                RestoreCapsuleLook(s);
                ShowFindButton();
                ShowCopiesButton();
            }
            finally
            {
                // Whatever threw above: the collection and the looks go back and the mode ends, so nothing of the session stays.
                if (!putBack) PutBackAfterCapsule(s);
                _capsule = null;
                _capsuleOpening = false;
                _dirty = false; // the capsule deck isn't the next opening's
                _confirm = null;
            }
            return s.Closed;
        }

        /// <summary>The player's collection and the app's card looks, as they were before the session.</summary>
        private void PutBackAfterCapsule(CapsuleSession s)
        {
            PutBackOwnedAfterCapsule();
            CardFoil.OwnedLook = s.OwnedLook;
            CardFoil.OwnedRarity = s.OwnedRarity;
            CardDetail.CopiesOf = s.CopiesOf;
            _cardDetail.StylePicker = s.StylePicker;
        }

        /// <summary>For checks: the next pass through <paramref name="where"/> ("open", "close") throws once (the stranding rows).</summary>
        private string? _capsuleFault;
        public void DebugCapsuleFault(string where) => _capsuleFault = where;
        private void CapsuleFaultAt(string where)
        {
            if (_capsuleFault != where) return;
            _capsuleFault = null;
            throw new InvalidOperationException("capsule check: a fault on " + where);
        }

        // ---- The look: the off list hidden ------------------------------------------------------------------------------------

        /// <summary>The bar's buttons with no place in a capsule: hidden, so neither the pointer nor the pad reaches them.</summary>
        private static readonly string[] CapsuleHiddenBar = { "new", "decks", "copy", "files", "recipe", "autofix" };

        private IEnumerable<GameObject> CapsuleHiddenObjects()
        {
            foreach (var id in CapsuleHiddenBar)
                if (BarItemOf(id) is BarItem b) yield return b.Button.gameObject;
            yield return _nameMenuButton.gameObject;
            if (_root.Find("#banlist") is Transform banSelect) yield return banSelect.gameObject; // the ban list's select box (DeckEditor.BanMenu)
            yield return _favoriteButton.gameObject;
            yield return _starterButton.gameObject;
        }

        private void ApplyCapsuleLook(CapsuleSession s)
        {
            bool offlist = CapsuleMutant("ed:offlist"); // (the check's mutant: Decks, Import / Export and the name menu stay)
            foreach (var go in CapsuleHiddenObjects())
            {
                if (offlist && (go.name == "#decks" || go.name == "#files" || go.name == "#namemenu")) continue;
                go.SetActive(false);
            }
            _passButtons.SetActive(false);
            _versionPanel.gameObject.SetActive(false);
            CapsuleLeftRow(true);
            FitHints();
            if (_findButton != null) _findButton.gameObject.SetActive(false);
            if (_copiesButton != null) _copiesButton.gameObject.SetActive(false);
            if (_recoveryBar != null) { Destroy(_recoveryBar.gameObject); _recoveryBar = null; }
            // The name is the capsule's: shown, not typed.
            _nameField.interactable = false;
            ShowName("Capsule deck");
            CapsuleTips(true);
            // Build around card becomes Gus's Auto-build (the tape may not allow it).
            if (BarItemOf("build") is BarItem build)
            {
                s.BuildLabel = build.Text.text;
                s.BuildTipTitle = build.Tip.Title;
                s.BuildTipBody = build.Tip.Body;
                build.Button.gameObject.SetActive(s.AutoBuildAllowed);
                build.Button.interactable = true;
                build.Text.text = "Auto-build";
                build.Text.color = BarText(build.Group, UiTheme.Current);
                if (build.IconImage != null) build.IconImage.color = BarIcon(build.Group, UiTheme.Current);
                build.Tip.Title = "Auto-build";
                build.Tip.Body = "Gus's way: the strongest 40 the pile allows, the Extra Deck only what it can summon (Undo reverts).";
            }
        }

        private void RestoreCapsuleLook(CapsuleSession s)
        {
            foreach (var go in CapsuleHiddenObjects()) go.SetActive(true);
            CapsuleLeftRow(false);
            FitHints();
            _passButtons.SetActive(false);
            _versionPanel.gameObject.SetActive(false);
            _nameField.interactable = true;
            CapsuleTips(false);
            if (BarItemOf("build") is BarItem build)
            {
                build.Button.gameObject.SetActive(true);
                if (s.BuildLabel.Length > 0) // (empty: the look was never applied, a throw while opening)
                {
                    build.Text.text = s.BuildLabel;
                    build.Tip.Title = s.BuildTipTitle;
                    build.Tip.Body = s.BuildTipBody;
                }
            }
            // (The next Open sets each tool's interactable state and colour for its mode: ShowBarForMode.)
        }

        /// <summary>Sort's and Clear deck's tooltips without the Side Deck; off: as built (JAK-123).</summary>
        private void CapsuleTips(bool capsule)
        {
            if (CapsuleMutant("ed:tips")) return;
            if (BarItemOf("sort") is BarItem sort) sort.Tip.Body = capsule ? "Sort Main and Extra: monsters, then Spells, then Traps." : sort.TipBody;
            if (BarItemOf("clear") is BarItem clear) clear.Tip.Body = capsule ? "Take every card out of Main and Extra. Undo brings them back." : clear.TipBody;
        }

        /// <summary>The help under the search without the Side Deck's right-click (Search.cs's HelpLines otherwise).</summary>
        private const string CapsuleHelpLines = "Click a card to see it. Click it again to add it.\n"
                                                + "In your deck, click it again to take it out. Drag works too.\n"
                                                + "Shift+click: at once.";

        /// <summary>
        /// The left column's first row in a capsule: no To Side, Add and Remove one widened to fill the row (20-190, 200-380);
        /// off: the row as built (Add 20-130, To Side 140-250, Remove one 260-380).
        /// </summary>
        private void CapsuleLeftRow(bool capsule)
        {
            CapsuleSideBand(capsule);
            if (_leftRow1.Length < 3) return;
            var add = (RectTransform)_leftRow1[0].transform;
            var side = _leftRow1[1].gameObject;
            var remove = (RectTransform)_leftRow1[2].transform;
            if (side.activeSelf != capsule) return; // already as wanted
            side.SetActive(!capsule);
            float d = capsule ? 60 : -60;
            add.sizeDelta += new Vector2(d, 0);
            remove.anchoredPosition -= new Vector2(d, 0);
            remove.sizeDelta += new Vector2(d, 0);
        }

        /// <summary>
        /// The Side Deck's band in a capsule: its zone off (its header is hidden in Feedback), the charts up in its place under the
        /// Extra Deck, the problems block after them and taller by the band; off: all as built (JAK-123).
        /// </summary>
        private void CapsuleSideBand(bool capsule)
        {
            foreach (var (zone, rect, _) in _zones) if (zone == Zone.Side) rect.gameObject.SetActive(!capsule);
            float up = capsule && !CapsuleMutant("ed:band") ? SideBand : 0;
            _charts.anchoredPosition = new Vector2(_charts.anchoredPosition.x, -(ChartsTop - up));
            _problemsView.anchoredPosition = new Vector2(_problemsView.anchoredPosition.x, -(ProblemsTop - up));
            _problemsView.sizeDelta = new Vector2(_problemsView.sizeDelta.x, ProblemsBuilt + up);
            FitProblems();
        }

        /// <summary>Where "No Side Deck in a capsule." shows: beside the card's own section (the Side header is hidden, the charts are there).</summary>
        private static DeckSection CapsuleRefusalAt(DeckSection own) => CapsuleMutant("ed:sidepill") ? DeckSection.Side : own;

        // ---- The rules --------------------------------------------------------------------------------------------------------

        private string CapsuleCardName(uint code) => _cards.Get(code)?.Name ?? code.ToString();

        /// <summary>
        /// The capsule's deck rules in plain words, card problems naming their card (the red badges and links): CapsulePlay.DeckProblems'
        /// rules, said for the player; the engine's own list (the session's problems) adds what the editor's doesn't say.
        /// </summary>
        private List<DeckProblem> CapsuleProblemList()
        {
            var list = new List<DeckProblem>();
            int main = _deck.Main.Count, extra = _deck.Extra.Count, side = _deck.Side.Count;
            if (main < DeckRules.MainMin || main > DeckRules.MainMax)
                list.Add(new DeckProblem { Message = $"The Main Deck has {main} card{(main == 1 ? "" : "s")}: a capsule deck needs {DeckRules.MainMin} to {DeckRules.MainMax}." });
            if (extra > DeckRules.ExtraMax) list.Add(new DeckProblem { Message = $"The Extra Deck has {extra} cards: at most {DeckRules.ExtraMax}." });
            if (side > 0) list.Add(new DeckProblem { Message = $"No Side Deck in a capsule: take its {side} card{(side == 1 ? "" : "s")} out." });
            foreach (var g in _deck.Main.Concat(_deck.Extra).GroupBy(c => c))
            {
                int have = Math.Min(Collection.DeckCopies, OwnedCards?.Count(g.Key) ?? 0);
                if (g.Count() > have)
                    list.Add(new DeckProblem { Code = g.Key, Message = have == 0 ? $"{CapsuleCardName(g.Key)} isn't in your pile." : $"{CapsuleCardName(g.Key)}: the deck uses {g.Count()}, the pile allows {have}." });
            }
            foreach (var c in _deck.Main.Distinct())
                if (_cards.Get(c) is CardInfo i && (i.IsExtraDeckMonster || (i.Type & CardType.Token) != 0)) list.Add(new DeckProblem { Code = c, Message = $"{i.Name} can't go in the Main Deck." });
            foreach (var c in _deck.Extra.Distinct())
                if (_cards.Get(c) is CardInfo i && !i.IsExtraDeckMonster) list.Add(new DeckProblem { Code = c, Message = $"{i.Name} can't go in the Extra Deck." });
            if (list.Count == 0 && _capsule?.Problems?.Invoke(_deck) is { Count: > 0 } engine)
                foreach (var m in engine) list.Add(new DeckProblem { Message = m });
            return list;
        }

        /// <summary>How many times this session called its save callback (for the check's illegal-save row).</summary>
        private int _capsuleSaves;

        /// <summary>Save (the bar's, Ctrl/Cmd+S, the Deck menu's, the leave question's): a legal deck goes to the session's save; else why not.</summary>
        private void CapsuleSave()
        {
            var T = UiTheme.Current;
            var problems = CapsuleProblemList();
            if (problems.Count > 0 && !CapsuleMutant("ed:illegal"))
            {
                SetCardStatus($"<color={T.BadHex}>Not saved: {problems[0].Message}</color>" + (problems.Count > 1 ? $" ({problems.Count - 1} more under the deck.)" : ""));
                return;
            }
            var deck = _deck.Clone();
            deck.Name = CapsuleDeckName;
            deck.Campaign = true;
            _capsuleSaves++;
            if (!_capsule!.Save(deck))
            {
                // The capsule (the engine) refused it: nothing was saved, the changes stay unsaved, and the editor stays open.
                RefreshDeck();
                SetCardStatus($"<color={T.BadHex}>Not saved: the capsule didn't take this deck.</color> Your changes are still here.");
                return;
            }
            if (CapsuleMutant("ed:libwrite")) SaveNow(); // (the check's mutant: the old library write)
            _dirty = false;
            _rebuilt = false;
            RefreshDeck();
            SetStatus($"Saved your capsule deck: {_deck.Main.Count} in the Main Deck, {_deck.Extra.Count} in the Extra Deck.");
        }

        /// <summary>The bar's Auto-build: Gus's deck from the pile (Undo reverts). A legal deck asks first, as Build around card does.</summary>
        private void CapsuleAutoBuild()
        {
            var s = _capsule!;
            if (!s.AutoBuildAllowed) { SetCardStatus("This tape has no Auto-build: build the deck by hand."); return; }
            bool ready = _deck.Main.Count >= DeckRules.MainMin && CapsuleProblemList().Count == 0;
            if (ready && _confirm != "autobuild")
            {
                _confirm = "autobuild";
                SetStatus("This deck is legal. Auto-build replaces it with Gus's deck from the pile: click Auto-build again to build (Undo brings it back).");
                return;
            }
            _confirm = null;
            var built = s.AutoBuild();
            Change(d =>
            {
                d.Main = built.Main.ToList();
                d.Extra = built.Extra.ToList();
                d.Side.Clear();
                d.Starters.Clear();
            }, "Auto-build", "Auto-built from the pile");
            SetStatus($"Auto-built from the pile: {_deck.Main.Count} in the Main Deck, {_deck.Extra.Count} in the Extra Deck (Undo to revert). Save to keep it.");
        }

        /// <summary>The left column's words for a card in a capsule: in the deck, in the pile, the opening odds (no value, grade or shop).</summary>
        private void CapsuleShowDetail(CardInfo info)
        {
            var T = UiTheme.Current;
            var key = Banlist.BaseCode(info.Code, _cards);
            _passButtons.SetActive(false);
            _versionPanel.gameObject.SetActive(false);
            SetCardButtons(true);
            int inPile = OwnedCards?.Count(key) ?? 0;
            int inMain = _deck.Main.Count(c => Banlist.BaseCode(c, _cards) == key);
            var draw = inMain > 0 && _deck.Main.Count > 0 ? $"  ·  in your opening hand {OpeningOdds.AtLeastOne(_deck.Main.Count, inMain, 5):P0}" : "";
            var pile = inPile == 0 ? $"\n<color={T.BadHex}>Not in your pile.</color>" : $"  ·  in your pile {inPile}";
            FitDetail($"In deck: <b>{CopiesInDeck(info.Code)}</b>{pile}{draw}");
        }

        /// <summary>The reading view's facts line for a card in a capsule.</summary>
        private string CapsuleReadingLine(uint key)
        {
            int inPile = OwnedCards?.Count(key) ?? 0;
            return inPile == 0 ? "It isn't in your pile." : $"Your pile has <b>{inPile}</b>. A capsule deck can use up to {Math.Min(Collection.DeckCopies, inPile)}.";
        }

        // ---- For checks -------------------------------------------------------------------------------------------------------

        /// <summary>For checks: a capsule session is open.</summary>
        public bool DebugInCapsule => InCapsule;
        /// <summary>For checks: how many times the session called its save callback.</summary>
        public int DebugCapsuleSaves => _capsuleSaves;
        /// <summary>For checks: the editor's list indexes, scope and look (the leak row compares them before and after a session).</summary>
        public (int ban, int free, int campaign, int scope, int look, bool owned) DebugModeState =>
            (_banIndex, _freeBanIndex, _campaignBanIndex, _scope, _look, OwnedCards != null);
        /// <summary>For checks: the deck's problems as the capsule's Save reads them.</summary>
        public List<string> DebugCapsuleProblems() => CapsuleProblemList().Select(p => p.Message).ToList();
        /// <summary>For checks: the cards the search shows now (base codes).</summary>
        public List<uint> DebugResultCodes() => _results.Select(c => Banlist.BaseCode(c.Code, _cards)).ToList();
        /// <summary>For checks: the results on the page that wear the favorites' star.</summary>
        public List<uint> DebugResultStars() => _resultViews.Where(r => r.view != null && r.view.transform.Find("Favorite") != null).Select(r => r.key).ToList();
        /// <summary>For checks: Add (or To Side) on a card, as the left column's button; the status line after.</summary>
        public string DebugAddCard(uint code, bool side)
        {
            if (_cards.Get(code) is CardInfo info) Add(info, side);
            return StatusText;
        }
        /// <summary>For checks: a deck card moved to the Side Deck (right-click), as the pointer does it; the status line after.</summary>
        public string DebugMoveToSide(int mainIndex) { MoveSection(DeckSection.Main, mainIndex); return StatusText; }
        /// <summary>For checks: the Remove one of the deck's first Main card (a change: the deck is dirty after).</summary>
        public void DebugRemoveFirstMain() { if (_deck.Main.Count > 0) RemoveAt(DeckSection.Main, 0); }
        /// <summary>For checks: the bar's Build button (Auto-build in a capsule), pressed again when it asks first; the status line after.</summary>
        public string DebugBuildButton()
        {
            BuildFromCollection();
            if (_confirm == "autobuild" || _confirm == "build") BuildFromCollection();
            return StatusText;
        }
        /// <summary>For checks: the open overlay's name ("" with none): a menu, a dialog, the deck list, a Picker, Find in packs.</summary>
        public string DebugOverlayOpen =>
            _leaveDialog != null ? "leave question" : _nameDialog != null ? "name dialog" : _nameMenu != null ? "name menu" : _banMenu != null ? "ban menu" : _filesMenu != null ? "files menu"
            : _labelDialog != null ? "label dialog" : _browser != null ? "deck list" : _findPanel != null ? "find in packs" : _savePrompt != null ? "save bar"
            : _recoveryBar != null ? "recovery bar" : _question != null ? "question" : Picker.AnyOpen ? "picker " + Picker.DebugSpecId : "";

        /// <summary>For checks: the off list's items shown now by name (all of them in the normal editor, none in a capsule), and whether the name field takes typing.</summary>
        public (List<string> shown, bool nameField) DebugToolsShown =>
            (CapsuleHiddenObjects().Where(g => g.activeInHierarchy).Select(g => g.name).ToList(), _nameField.interactable);
        /// <summary>For checks: the Side header and zone switched on, the Extra zone, the charts and the problems block (layout units from the top left), and how tall the block's content is.</summary>
        public (bool sideHeader, bool sideZone, Rect extra, Rect charts, Rect problems, float text) DebugDeckBands
        {
            get
            {
                static Rect Of(RectTransform rt) => new Rect(rt.anchoredPosition.x, -rt.anchoredPosition.y, rt.sizeDelta.x, rt.sizeDelta.y);
                return (_sideHeader.gameObject.activeSelf, _zones.First(z => z.zone == Zone.Side).rect.gameObject.activeSelf,
                    Of(_zones.First(z => z.zone == Zone.Extra).rect), Of(_charts), Of(_problemsView), _problemsContent.sizeDelta.y);
            }
        }
        /// <summary>For checks: what a card dropped on a point (screen pixels) lands on: "Main", "Extra", "Side", "Search" or "None".</summary>
        public string DebugZoneAt(Vector2 screen) => ZoneAt(screen).ToString();

        /// <summary>For checks: the names of the off list's items (the pad's parts must hold none of them in a capsule).</summary>
        public List<string> DebugOffNames() => CapsuleHiddenObjects().Select(g => g.name)
            .Concat(new[] { "#passplus", "#passminus", "#artprev", "#artnext", "#text", "#find", "#copies" }).ToList();

        /// <summary>For checks: a bar button clicked by id ("back", "save"...), as the pointer would.</summary>
        public void DebugClickBar(string id) { if (BarItemOf(id) is BarItem b && b.Button.gameObject.activeInHierarchy && b.Button.interactable) b.Button.onClick.Invoke(); }
        /// <summary>For checks: Redo, as Ctrl+Y.</summary>
        public void DebugRedo() => Redo();
        /// <summary>For checks: the collection the editor reads now (the same object or not), and whether the left column offers the art style switch.</summary>
        public object? DebugOwnedNow => OwnedCards;
        public bool DebugStylePicker => _cardDetail.StylePicker;
        /// <summary>For checks: the scope set directly (a campaign editor's state before a session).</summary>
        public void DebugSetScope(int scope) => _scope = scope;
        /// <summary>For checks: a dated list's name (not No limits).</summary>
        public string DebugDatedList => _banlists[Math.Min(2, _banlists.Count - 1)].Name;

        /// <summary>For checks: the help under the search, the pad's hint line for a result and a deck card, and the left column's first row (shown labels).</summary>
        public (string help, string legendResult, string legendDeck, List<string> row1) DebugCapsuleHints()
        {
            string Legend(PadContext c) { _legendText = ""; return PadLegendNow(c); }
            var r = Legend(PadContext.Result);
            var d = Legend(PadContext.Deck);
            _legendText = ""; // (made again for the frame's own context next time)
            return (_help != null ? _help.text : "", r, d, _leftRow1.Where(b => b.gameObject.activeInHierarchy).Select(b => b.GetComponentInChildren<Text>().text).ToList());
        }

        /// <summary>For checks: the Deck menu's rows (Start) as it would open now.</summary>
        public List<string> DebugDeckMenuIds() => DeckMenuItems().Select(i => i.Id).ToList();

        /// <summary>
        /// For checks: the off list's items that are still reachable (shown and clickable), then every closed route called as its
        /// button, key or menu row would: each one that opened something, changed the deck, the list or the favorites, is named.
        /// The editor is put back after each (overlays closed). Empty: every way is shut.
        /// </summary>
        public List<string> DebugCapsuleOffReachable()
        {
            var open = new List<string>();
            foreach (var go in CapsuleHiddenObjects()) if (go.activeInHierarchy) open.Add("shown " + go.name);
            if (_passButtons.activeInHierarchy) open.Add("shown pass buttons");
            if (_versionPanel.gameObject.activeInHierarchy) open.Add("shown version panel");
            if (_findButton != null && _findButton.gameObject.activeInHierarchy) open.Add("shown find in packs");
            if (_copiesButton != null && _copiesButton.gameObject.activeInHierarchy) open.Add("shown copies");
            if (_nameField.interactable) open.Add("the name field takes typing");
            if (FindOffered || PicksOffered || AlbumOffered || TraderOffered && FindOffered) open.Add("an offered flag (find, copies, album)");
            if (EffectiveList.Name != Banlist.None.Name || Released != null) open.Add("a ban list or release filter");
            var card = _selected ?? (_results.Count > 0 ? _results[0] : null);
            string Contents() => DeckCodes.ToYdk(_deck) + "|" + _deck.Name + "|" + string.Join(",", _deck.Notes.Select(kv => kv.Key + "=" + kv.Value));
            void Route(string name, Action act)
            {
                string before = Contents();
                int ban = _banIndex, favorites = _favorites.Count;
                bool dirty = _dirty;
                try { act(); }
                catch (Exception ex) { open.Add($"{name} threw {ex.GetType().Name}"); }
                var overlay = DebugOverlayOpen;
                if (overlay.Length > 0) open.Add($"{name} opened {overlay}");
                if (Contents() != before) open.Add($"{name} changed the deck");
                if (_banIndex != ban) open.Add($"{name} changed the ban list");
                if (_favorites.Count != favorites) open.Add($"{name} changed the favorites");
                if (_dirty != dirty && Contents() == before) open.Add($"{name} marked the deck changed");
                CloseNameDialog();
                CloseNameMenu();
                CloseBanMenu();
                CloseFilesMenu();
                CloseLabelDialog();
                if (_browser != null) CloseBrowser();
                if (_findPanel != null) CloseFindPanel();
                CloseSavePrompt();
                CloseLeaveDialog();
                CloseReading();
                if (RecipePickerOpen) CloseRecipeMenu();
            }
            Route("Save as", () => OpenNameDialog(rename: false));
            Route("Rename", AskRename);
            Route("the name menu", OpenNameMenu);
            Route("Label", OpenLabelDialog);
            Route("a label", () => SetLabel("capsule label"));
            Route("the ban list menu", OpenBanMenu);
            Route("a ban list", () => SetBanlist(Math.Min(1, _banlists.Count - 1)));
            Route("Recipe", ToggleRecipeMenu);
            Route("the next recipe", NextRecipe);
            Route("Auto-fix", AutoFix);
            Route("Decks", ShowBrowser);
            Route("a deck from the list", () => PickFromList(_library.Names.FirstOrDefault() ?? "x"));
            Route("New", NewDeck);
            Route("Copy", Duplicate);
            Route("Delete", Delete);
            Route("Import / Export", OpenFilesMenu);
            Route("Import", Import);
            Route("Import .ydk", () => ImportYdkFile(Path.Combine(_library.OwnFolder, "no-such-file.ydk")));
            Route("Save as new", () => SaveAsNew("capsule copy", play: false, named: true));
            Route("a rename", () => RenameTo("capsule renamed"));
            Route("Favorite", ToggleFavorite);
            Route("Mark starter", ToggleStarter);
            Route("+ Pass", AddPass);
            if (card != null)
            {
                _selected = card;
                Route("the art switch", () => CycleArt(+1));
                Route("the text switch", CycleText);
                Route("Find in packs", () => OpenFindPacks(card));
                Route("Open in Album", () => OpenAlbumOn(card));
                Route("Copies", KeyCopies);
            }
            return open;
        }
    }
}

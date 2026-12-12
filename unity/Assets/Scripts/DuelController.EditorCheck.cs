#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-editorcheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;): the deck editor's quick fixes
    /// (docs/dev/EDITOR-QUICK-FIXES-SPEC-2026-11-20.md, Part U): the leave question and the unsaved mark (A), which list a
    /// deck is checked against (B), the keys (D), the red badges and clickable problem lines (E), free play's ownership line
    /// (F). Through a test mouse, keyboard and gamepad the UI treats as real ones, as -focuscheck does. Each step fails on the
    /// editor before this build. Screenshots of the mark, the question, the badges and links, the amber "No limits" line.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator EditorCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"editor check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"editor-{name}.png"));
                yield return TextRule($"editor-{name}", Report, EditorShotFloor, folder); // (S2-5: the editor's own texts at 18)
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.5f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mods") < 0)
            {
                Report("needs -mods <empty folder> (it saves decks and the editor writes its recovery copies there)", false);
                Application.Quit();
                yield break;
            }
            Debug.Log($"editor check: window {Screen.width}x{Screen.height}");

            var mouse = InputSystem.AddDevice<Mouse>("EditorCheckMouse");
            var keys = InputSystem.AddDevice<Keyboard>("EditorCheckKeys");
            var pad = InputSystem.AddDevice<Gamepad>("EditorCheckPad");
            void Put(Vector2 at, bool left = false) => InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, left));
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Click(Vector2 at)
            {
                Put(at);
                yield return Frames(2);
                Put(at, true);
                yield return Frames(2);
                Put(at);
                yield return Frames(2);
            }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            IEnumerator PadPress(GamepadButton button)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }
            IEnumerator Wheel(Vector2 at, float notches)
            {
                Put(at);
                yield return Frames(2);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = at, scroll = new Vector2(0, notches) });
                yield return Frames(1);
                Put(at);
                yield return Frames(2);
            }
            var off = new Vector2(-50, -50);
            Vector2 R(int slot) => _editor.DebugResultOnScreen(slot) ?? off;
            IEnumerator ClickButton(string label)
            {
                var at = _editor.DebugButtonOnScreen(label);
                if (at == null) Report($"(the {label} button is there)", false);
                else yield return Click(at.Value);
            }
            string Deck() { var d = _editor.DebugDeck.deck; return $"{string.Join(",", d.Main)}|{string.Join(",", d.Extra)}|{string.Join(",", d.Side)}"; }
            string Focus() { var f = _editor.DebugFocus; return $"{f.zone} {f.card} (ring {f.ring}; left: {f.panel})"; }
            string Plain(string s) => Regex.Replace(s, "<.*?>", "");
            uint Code(string name) => _cardPack!.All.First(c => c.Name == name && c.Alias == 0).Code;
            var own = _library.OwnFolder;
            string DeckFile(string name) => Path.Combine(own, DeckLibrary.SafeName(name) + ".ydk");
            string Recovery() => Path.Combine(own, "recovery.txt");
            var T = UiTheme.Current;
            string red = "D9433F", amber = "E3A21A";
            const string pot = "Pot of Greed", sangan = "Sangan", mst = "Mystical Space Typhoon", raigeki = "Raigeki", reborn = "Monster Reborn";
            // Forty cards no list forbids or limits (Normal monsters): a deck that's legal under every TCG list that has them out.
            var forty = _cardPack!.All.Where(c => c.Alias == 0 && (c.Type & CardType.Monster) != 0 && (c.Type & 0x10) != 0 && (c.Type & 0x20) == 0
                                                  && (c.Type & 0x4000) == 0 && !c.IsExtraDeckMonster && c.Code < 100000000)
                .Take(14).SelectMany(c => Enumerable.Repeat(c.Code, 3)).Take(40).ToList();
            void Name(string name) => _editor.DebugTextFields().First(f => f.name == "deck name").field.text = name; // as typing does (a change)

            // `-editorrows bar`: only the new top bar's rows (JAK-87 stage 1, DuelController.EditorCheck.Bar), a mutant's quick run.
            // `-editorrows layout`: only stage 2's rows (JAK-88, DuelController.EditorCheck.Layout), likewise.
            {
                var argv = Environment.GetCommandLineArgs();
                int ra = Array.IndexOf(argv, "-editorrows");
                if (ra >= 0 && ra + 1 < argv.Length && (argv[ra + 1] == "bar" || argv[ra + 1] == "layout"))
                {
                    if (_campaign.Profile == null) _campaign.Start(CampaignState.Starters[0]);
                    if (argv[ra + 1] == "bar") yield return EditorBarRows(folder, Report, Press, Frames, mouse);
                    else yield return EditorLayoutRows(folder, Report, Press, Frames, mouse, pad);
                    InputSystem.RemoveDevice(mouse);
                    InputSystem.RemoveDevice(keys);
                    InputSystem.RemoveDevice(pad);
                    Debug.Log($"editor check: done, {bad} failed");
                    yield return new WaitForSecondsRealtime(0.5f);
                    Application.Quit();
                    yield break;
                }
            }

            // ==== Free play: the first opening (no list picked by hand) =====================================================
            _editor.Open(null);
            yield return new WaitForSecondsRealtime(0.6f);
            var lists = _editor.DebugBanlists;
            int newest = Banlist.NewestTcg(lists);
            var newestName = newest >= 0 ? lists[newest].Name : "(none)";

            // ---- D: on open the first result has the focus, not the search box --------------------------------------------
            Report($"on open the search box doesn't have the keyboard and the first result is focused ({Focus()})",
                !_editor.DebugSearchHasKeyboard && _editor.DebugFocus.ring == "result 0");
            // (Stage 2, 4.5: the three help lines exactly, then the keys line, which moved to the hint strip; DebugHelp joins them.)
            Report($"the help lines and the keys line (\"{_editor.DebugHelp.Replace("\n", " | ")}\")",
                Regex.IsMatch(_editor.DebugHelp, @"^Click a card to see it\. Click it again to add it\.\nIn your deck, click it again to take it out\. Drag works too\.\nRight-click: Side Deck\. Shift\+click: at once\.\n"
                                                + @"Enter add · Del remove · (Ctrl|Cmd)\+S save · (Ctrl|Cmd)\+Z undo · (Ctrl|Cmd)\+F or / search · Esc back$"));

            // ---- B: the newest TCG list ---------------------------------------------------------------------------------
            Report($"free play opens a new deck on the newest TCG list ({_editor.BanlistName}; the newest is {newestName})",
                newest >= 0 && _editor.BanlistName == newestName && newestName.Contains("TCG"));
            // ---- F: no ownership line in free play ------------------------------------------------------------------------
            Report($"free play's card detail has no ownership line ({_editor.DebugFocus.panel}: {_editor.DebugOwnershipLine})", _editor.DebugFocus.panel.Length > 0 && !_editor.DebugOwnershipLine);
            _editor.DebugSetDeck(new[] { Code(pot), Code(pot), Code(pot) }, Array.Empty<uint>());
            yield return Frames(2);
            var problems = Plain(_editor.DebugProblemsText);
            Report($"3 {pot} read as a problem under it, not \"legal\" (\"{problems.Replace("\n", " / ")}\")",
                problems.Contains($"{pot}: 3 copies") && !problems.Contains("legal under") && !problems.Contains("No ban list picked"));

            // ---- E: red badges and clickable problem lines ------------------------------------------------------------------
            var list = lists[Math.Max(0, newest)];
            var limited = _cardPack.All.Where(c => c.Alias == 0 && !c.IsExtraDeckMonster && list.Allowed(c.Code, _cardPack) == 1).Take(2).ToList();
            if (limited.Count < 2) Report($"two cards limited to 1 under {list.Name}", false);
            else
            {
                uint l1 = limited[0].Code, l2 = limited[1].Code, potCode = Code(pot);
                // Main: Pot, L1, L2, L1, Pot, L1, Pot: L1's first copy is Main 1.
                _editor.DebugSetDeck(new[] { potCode, l1, l2, l1, potCode, l1, potCode }, Array.Empty<uint>());
                yield return Frames(2);
                var badges = _editor.DebugProblemBadges();
                string Badge(int i) { var b = badges.FirstOrDefault(x => x.section == DeckSection.Main && x.index == i); return b.text == null ? "none" : $"{b.text} {b.color}"; }
                Report($"3 copies of {limited[0].Name} (limited to 1) wear a red 1 ({Badge(1)}, {Badge(3)}, {Badge(5)})",
                    new[] { 1, 3, 5 }.All(i => Badge(i) == $"1 {red}"));
                // (Stage 2, 4.7: Forbidden is a red circle with ✕, U+2715.)
                Report($"Forbidden {pot} wears a red ✕ ({Badge(0)}, {Badge(4)}, {Badge(6)})", new[] { 0, 4, 6 }.All(i => Badge(i) == $"✕ {red}"));
                Report($"{limited[1].Name} within its limit keeps the amber number ({Badge(2)})", Badge(2) == $"1 {amber}");
                Report($"no badge counts as a change edge ({_editor.DebugEdges().Count} edges)", _editor.DebugEdges().Count == 0);
                // The size line isn't a link; the two card lines are.
                var links = _editor.DebugProblemLinks();
                var textLines = Plain(_editor.DebugProblemsText).Split('\n');
                int sizeLine = Array.FindIndex(textLines, l => l.Contains("Main Deck needs at least 40"));
                var linkLines = _editor.DebugProblemLinkLines();
                // (Stage 2, 4.2: the block lists the problems first, so the three problems are its first three lines; each link's pad
                // key is x:problem-<its line among the problems>.)
                var problemKeys = _editor.DebugPadPart("middle").Select(i => i.key).Where(k => k.StartsWith("x:problem-")).OrderBy(k => k).ToList();
                var wantKeys = linkLines.Select(i => $"x:problem-{i}").OrderBy(k => k).ToList();
                Report($"the problem lines that name a card are links ({string.Join(", ", links.Select(l => l.card))} on lines {string.Join(", ", linkLines)}: "
                       + $"{string.Join(" / ", linkLines.Select(i => i < textLines.Length ? textLines[i] : "?"))}); the size line ({sizeLine}) has no target; the problems are the block's first lines; pad keys {string.Join(", ", problemKeys)}",
                    links.Count == 2 && links.Any(l => l.card == limited[0].Name) && links.Any(l => l.card == pot) && sizeLine >= 0 && !linkLines.Contains(sizeLine)
                    && linkLines.All(i => i < textLines.Length && (textLines[i].Contains(limited[0].Name) || textLines[i].Contains(pot)))
                    && sizeLine < 3 && linkLines.All(i => i < 3) && problemKeys.SequenceEqual(wantKeys));
                // Pointing underlines it; a click focuses the first copy (ring, left panel), not armed, and changes nothing.
                _editor.DebugSearch("");
                yield return Frames(3);
                yield return Click(R(2)); // the focus elsewhere first
                var deck0 = Deck();
                var at = _editor.DebugProblemLinkOnScreen(l1);
                if (at != null) Put(at.Value);
                yield return Frames(3);
                var underlined = _editor.DebugProblemLinks().FirstOrDefault(l => l.card == limited[0].Name).underlined;
                yield return Shot("problem-links");
                if (at != null) yield return Click(at.Value);
                var f = _editor.DebugFocus;
                yield return Shot("problem-links-focused"); // the ring on the card's first copy in the deck
                Report($"pointing at {limited[0].Name}'s line underlines it ({underlined}); a click focuses its first copy ({Focus()}; {_editor.DebugArmed}) and changes nothing",
                    at != null && underlined && f.zone == "Deck" && f.ring == "Main 1" && f.panel == limited[0].Name && _editor.DebugArmed == "not armed" && Deck() == deck0);
                Put(off);
                yield return Frames(2);
                Report($"pointed away, no line is underlined", !_editor.DebugProblemLinks().Any(l => l.underlined));
            }

            // ---- A: the mark, Save clears it, Back with no changes leaves at once ------------------------------------------
            _editor.DebugSetDeck(forty, Array.Empty<uint>());
            yield return Frames(2);
            bool markBefore = _editor.DebugUnsavedMark;
            Name("editor check plain");
            yield return Frames(2);
            bool markAfter = _editor.DebugUnsavedMark;
            yield return Shot("mark");
            yield return ClickButton("Save");
            var plainFile = DeckFile("editor check plain");
            Report($"a change shows \"● Unsaved\" beside Save (before {markBefore}, after {markAfter}); Save saves ({File.Exists(plainFile)}) and the words go ({_editor.DebugUnsavedMark})",
                !markBefore && markAfter && File.Exists(plainFile) && !_editor.DebugUnsavedMark);
            Report("saved without a list picked by hand, the deck has no banlist note", File.Exists(plainFile) && !File.ReadAllText(plainFile).Contains("#banlist"));
            Name("editor check c"); // a second deck without a note (for the B / C steps)
            yield return ClickButton("Save");
            // (Bundle: the name was edited on a saved deck, so Save asks rename or save as new; Save as new keeps both.)
            bool askedC = _editor.DebugRenameBarOpen;
            _editor.DebugRenameAnswer("new");
            var cFile = DeckFile("editor check c");
            Report($"the name edited on a saved deck, Save asks rename or save as new ({askedC}: \"{_editor.DebugDeck.status}\"); Save as new keeps both ({File.Exists(plainFile)}, {File.Exists(cFile)})",
                askedC && File.Exists(plainFile) && File.Exists(cFile) && !_editor.DebugDirty);
            yield return ClickButton("Back");
            Report($"Back with nothing unsaved leaves at once (open {_editor.IsOpen}, asked {_editor.DebugLeaveDialogOpen})", !_editor.IsOpen && !_editor.DebugLeaveDialogOpen);
            yield return Frames(3);

            // ==== B: note-less decks, a list picked by hand, a list remembered ===========================================
            _editor.Open(null);
            yield return Frames(3);
            _editor.DebugBanlist(b => b.Name == Banlist.None.Name); // picked by hand in this opening
            _editor.Close();
            yield return Frames(2);
            _editor.Open("editor check plain");
            yield return Frames(3);
            Report($"a saved deck without a note opens on the newest TCG list, whatever the last opening showed ({_editor.BanlistName})", _editor.BanlistName == newestName);
            var goat = _editor.DebugBanlist(b => b.Whitelist);
            // (Bundle: in free play a hand-picked list is a change, so the deck list asks first; Don't save opens it.)
            _editor.DebugOpenFromList("editor check plain");
            yield return Frames(3);
            bool pickAsked = _editor.DebugLeaveDialogOpen;
            if (pickAsked) _editor.DebugLeaveAnswer("discard");
            yield return Frames(2);
            Report($"a list picked by hand ({goat}) survives opening a note-less deck from the list ({_editor.BanlistName}; it asked first: {pickAsked})",
                goat != null && _editor.BanlistName == goat && pickAsked && !_editor.DebugLeaveDialogOpen && _editor.CurrentDeckName == "editor check plain");
            var april = _editor.DebugBanlist(b => b.Name == "TCG April 2004");
            yield return Press(Key.LeftCtrl, Key.S);
            var noted = File.Exists(plainFile) ? File.ReadAllLines(plainFile).FirstOrDefault(l => l.StartsWith("#banlist")) ?? "" : "";
            Report($"Ctrl+S saves the deck with the list picked by hand (\"{noted}\"; status \"{_editor.DebugDeck.status}\")",
                april != null && noted == $"#banlist {april}" && _editor.DebugDeck.status == "Saved editor check plain."); // (stage 2, 4.9: "Saved {name}.")
            _editor.Close();
            _editor.Open(null);
            yield return Frames(2);
            _editor.DebugBanlist(b => b.Name == Banlist.None.Name);
            _editor.Close();
            _editor.Open("editor check plain");
            yield return Frames(3);
            Report($"in a new opening the deck reopens under that list ({_editor.BanlistName})", _editor.BanlistName == april);
            // E: a card not out yet under that list wears a red "!".
            var ash = _cardPack.All.FirstOrDefault(c => c.Alias == 0 && c.Name.StartsWith("Ash Blossom"));
            if (ash != null)
            {
                _editor.DebugSetDeck(forty.Take(39).Append(ash.Code), Array.Empty<uint>());
                yield return Frames(2);
                var b = _editor.DebugProblemBadges().FirstOrDefault(x => x.section == DeckSection.Main && x.index == 39);
                // (Stage 2, 4.2: problems come first in the block. Under April 2004 more than one card is not out yet: its line is found
                // among the problem lines (the linked ones, each naming a card), and those are the block's first lines, before any other.)
                var blockLines = Plain(_editor.DebugProblemsText).Split('\n');
                var probLines = _editor.DebugProblemLinkLines().OrderBy(i => i).ToList();
                int ashLine = Array.FindIndex(blockLines, l => l.Contains(ash.Name));
                bool first = probLines.Count > 0 && probLines.SequenceEqual(Enumerable.Range(0, probLines.Count));
                Report($"{ash.Name}, not out yet under {april}, wears a red \"!\" ({b.text} {b.color}); its line ({ashLine}: \"{(ashLine >= 0 ? blockLines[ashLine] : "")}\") is among the problem lines, which come first ({string.Join(",", probLines)} of {blockLines.Length})",
                    b.text == "!" && b.color == red && ashLine >= 0 && probLines.Contains(ashLine) && first);
            }
            else Report("Ash Blossom is in the card data", false);
            // A historic deck opens under its era.
            var historic = _library.Names.Select(n => (name: n, deck: _library.Load(n))).FirstOrDefault(d => !_library.IsOwn(d.name) && d.deck.Note("era").Length > 0
                && lists.Any(l => l.Name == d.deck.Note("banlist")) && d.deck.Note("banlist") != newestName);
            if (historic.name != null)
            {
                _editor.DebugOpenFromList(historic.name);
                yield return Frames(3);
                Report($"the built-in historic deck {historic.name} opens under its era ({_editor.BanlistName}; its note {historic.deck.Note("banlist")})", _editor.BanlistName == historic.deck.Note("banlist"));
            }
            else Report("a built-in historic deck with a list", false);
            // Review fix 9: list X picked by hand, deck B (a note of its own) opened, then note-less deck C: C opens under X, and
            // saving C writes a note only when a list was picked while C was open.
            if (historic.name != null)
            {
                var x = _editor.DebugBanlist(b => b.Whitelist);
                _editor.DebugOpenFromList(historic.name);
                yield return Frames(2);
                if (_editor.DebugLeaveDialogOpen) _editor.DebugLeaveAnswer("discard"); // (the hand pick is a change: Don't save)
                yield return Frames(2);
                var underB = _editor.BanlistName;
                _editor.DebugOpenFromList("editor check c");
                yield return Frames(2);
                Report($"picked {x} by hand, then {historic.name} (under {underB}), then a note-less deck: it opens under {x} ({_editor.BanlistName})",
                    x != null && underB == historic.deck.Note("banlist") && _editor.BanlistName == x);
                yield return Press(Key.LeftCtrl, Key.S);
                bool cNoted = File.ReadAllText(cFile).Contains("#banlist");
                Report($"saving it without touching the arrows writes no note (noted {cNoted}; \"{_editor.DebugDeck.status}\")", File.Exists(cFile) && !cNoted);
                var y = _editor.DebugBanlist(b => b.Name == Banlist.None.Name);
                yield return Press(Key.LeftCtrl, Key.S);
                var cNote = File.ReadAllLines(cFile).FirstOrDefault(l => l.StartsWith("#banlist")) ?? "";
                Report($"a list picked while it's open is written when it's saved (\"{cNote}\")", cNote == $"#banlist {y}");
            }
            // "No limits" with no problems: amber, and the new words.
            _editor.DebugBanlist(b => b.Name == Banlist.None.Name);
            _editor.DebugSetDeck(forty, Array.Empty<uint>());
            yield return Frames(2);
            var noLimits = _editor.DebugProblemsText;
            yield return Shot("no-limits");
            Report($"\"No limits\" with no problems is amber with the new words (\"{Plain(noLimits).Split('\n').LastOrDefault()}\")",
                noLimits.Contains($"<color={T.WarnHex}>No ban list picked (No limits): only deck size and 3 copies are checked. Click Ban list above or press L to pick one.</color>"));
            // A pictured result tile keeps its name under it (a picture doesn't carry the name); a plain face doesn't repeat it.
            {
                var tiles = _editor.ResultUnders.ToList();
                var pictured = tiles.Where(r => !r.plain).ToList();
                // (Free play under No limits: the line under a pictured card is its name, nothing else.)
                var badPic = pictured.Where(r => r.under == null || Plain(r.under) != r.name).Select(r => $"{r.name}: \"{r.under}\"").ToList();
                var badPlain = tiles.Where(r => r.plain && r.under != null && Plain(r.under) == r.name).Select(r => r.name).ToList();
                Report($"result tiles: {pictured.Count} pictured all have their name under them (wrong: {string.Join(", ", badPic.Take(4))}), "
                    + $"{tiles.Count - pictured.Count} plain don't repeat their name ({string.Join(", ", badPlain.Take(4))})",
                    tiles.Count > 0 && badPic.Count == 0 && badPlain.Count == 0);
                if (pictured.Count > 0) Debug.Log($"editor check: (pictured tiles on the page: {pictured.Count} of {tiles.Count})");
            }
            _editor.Close();
            yield return Frames(2);

            // ==== A: the leave question ====================================================================================
            _editor.Open(null);
            yield return Frames(3);
            _editor.DebugSetDeck(new[] { Code(sangan), Code(mst), Code(raigeki), Code(reborn) }, Array.Empty<uint>());
            Name("editor check a");
            yield return Frames(2);
            var aFile = DeckFile("editor check a");
            yield return Press(Key.LeftCtrl, Key.S);
            Report($"Ctrl+S saves (the file {File.Exists(aFile)}, the dot {_editor.DebugUnsavedMark})", File.Exists(aFile) && !_editor.DebugUnsavedMark && !_editor.DebugDirty);
            // Back with changes asks and leaves the editor open.
            _editor.DebugSearch("destroy");
            yield return Frames(3);
            var longText = _editor.DebugFocusLongText(3 * _editor.DebugCardDetail.NotchPixels + 10);
            yield return Frames(2);
            _editor.DebugSelect(Code(pot));
            yield return Frames(2);
            var deckA = Deck();
            var focusA = Focus();
            yield return ClickButton("Back");
            yield return Frames(2);
            Report($"Back with changes asks (\"{_editor.DebugLeaveDialogTitle}\") and the editor stays open ({_editor.IsOpen})",
                _editor.DebugLeaveDialogOpen && _editor.DebugLeaveDialogTitle == "Save changes to editor check a?" && _editor.IsOpen);
            yield return Shot("dialog");
            // Under it the focus keys, the wheel and the change message do nothing.
            float scroll0 = _editor.DebugCardDetail.DebugScroll.offset;
            int page0 = _editor.ResultsPage;
            foreach (var k in new[] { Key.RightArrow, Key.DownArrow, Key.Delete, Key.Backspace, Key.PageDown }) yield return Press(k);
            yield return Wheel(R(1), -1);
            yield return Wheel(_editor.DebugPartOnScreen("text"), -1);
            var pill = _editor.DebugPillBox;
            Report($"under the question the arrows, Delete, Backspace, Page Down and the wheel do nothing ({Focus()}; page {_editor.ResultsPage}; text {scroll0:0} -> {_editor.DebugCardDetail.DebugScroll.offset:0} px; {longText}) and the change message hides ({pill?.shown})",
                _editor.DebugLeaveDialogOpen && Deck() == deckA && Focus() == focusA && _editor.ResultsPage == page0 && Mathf.Abs(_editor.DebugCardDetail.DebugScroll.offset - scroll0) < 0.5f
                && longText != null && (pill == null || !pill.Value.shown));
            // A click on the scrim is Cancel.
            yield return Click(new Vector2(Screen.width * 0.1f, Screen.height * 0.5f));
            Report($"a click beside the panel cancels (asked {_editor.DebugLeaveDialogOpen}; deck kept {Deck() == deckA}; dot {_editor.DebugUnsavedMark})", !_editor.DebugLeaveDialogOpen && Deck() == deckA && _editor.DebugUnsavedMark && _editor.IsOpen);
            yield return Wheel(R(1), -1);
            Report($"with the question gone the wheel scrolls the text again ({scroll0:0} -> {_editor.DebugCardDetail.DebugScroll.offset:0} px)", _editor.DebugCardDetail.DebugScroll.offset > scroll0 + 5);
            // Cancel keeps the deck and the mark.
            yield return ClickButton("Back");
            yield return ClickButton("Cancel");
            Report($"Cancel keeps the deck and the dot (asked {_editor.DebugLeaveDialogOpen}; deck kept {Deck() == deckA}; dot {_editor.DebugUnsavedMark}; open {_editor.IsOpen})",
                !_editor.DebugLeaveDialogOpen && Deck() == deckA && _editor.DebugUnsavedMark && _editor.IsOpen);
            // The controller's B asks, and B again cancels.
            yield return PadPress(GamepadButton.East);
            bool padAsked = _editor.DebugLeaveDialogOpen;
            yield return PadPress(GamepadButton.East);
            Report($"the controller's B asks ({padAsked}), and B again cancels (asked {_editor.DebugLeaveDialogOpen}, open {_editor.IsOpen})", padAsked && !_editor.DebugLeaveDialogOpen && _editor.IsOpen);
            // Review fix 2: under the question LB / RB, Y and View do nothing.
            {
                _editor.DebugSearch("");
                yield return Frames(2);
                yield return ClickButton("Back");
                int pageQ = _editor.ResultsPage;
                bool favQ = _editor.DebugSelectedFavorite;
                yield return PadPress(GamepadButton.RightShoulder);
                int pageAfter = _editor.ResultsPage;
                yield return PadPress(GamepadButton.North);
                bool favAfter = _editor.DebugSelectedFavorite;
                yield return PadPress(GamepadButton.Select);
                bool moreAfter = _editor.DebugMoreOpen;
                Report($"under the question RB ({pageQ} -> {pageAfter}), Y (favorite {favQ} -> {favAfter}) and View (More open {moreAfter}) do nothing; the question stays ({_editor.DebugLeaveDialogOpen})",
                    _editor.DebugLeaveDialogOpen && pageAfter == pageQ && favAfter == favQ && !moreAfter);
                yield return ClickButton("Cancel");
                yield return PadPress(GamepadButton.RightShoulder);
                Report($"with the question gone RB turns the page again ({pageQ} -> {_editor.ResultsPage})", _editor.ResultsPage == pageQ + 1);
            }
            // Don't save leaves; no recovery copy is offered at the next opening.
            var aBefore = File.ReadAllText(aFile);
            yield return ClickButton("Back");
            yield return ClickButton("Don't save");
            Report($"Don't save leaves (open {_editor.IsOpen}), the saved deck as it was, no recovery file ({File.Exists(Recovery())})",
                !_editor.IsOpen && File.ReadAllText(aFile) == aBefore && !File.Exists(Recovery()));
            _editor.Open(null);
            yield return Frames(3);
            Report($"and the next opening offers nothing back ({_editor.DebugRecoveryOffered})", !_editor.DebugRecoveryOffered);
            _editor.Close();
            // Save saves the file and leaves.
            _editor.Open("editor check a");
            yield return Frames(3);
            _editor.DebugSelect(Code(pot));
            yield return ClickButton("Back");
            yield return ClickButton("Save");
            var potLine = Code(pot).ToString();
            Report($"Save saves the file (with {pot}: {File.ReadAllLines(aFile).Contains(potLine)}) and leaves (open {_editor.IsOpen})", File.ReadAllLines(aFile).Contains(potLine) && !_editor.IsOpen);
            // Enter is Save.
            _editor.Open("editor check a");
            yield return Frames(3);
            _editor.DebugSelect(Code(sangan));
            int sangans = File.ReadAllLines(aFile).Count(l => l == Code(sangan).ToString());
            yield return ClickButton("Back");
            yield return Press(Key.Enter);
            Report($"Enter in the question is Save ({sangans} -> {File.ReadAllLines(aFile).Count(l => l == Code(sangan).ToString())} {sangan} in the file; open {_editor.IsOpen})",
                File.ReadAllLines(aFile).Count(l => l == Code(sangan).ToString()) == sangans + 1 && !_editor.IsOpen);
            // New asks too; Don't save on New leaves no recovery file.
            _editor.Open("editor check a");
            yield return Frames(3);
            _editor.DebugSelect(Code(pot));
            bool recoveryBefore = File.Exists(Recovery());
            yield return ClickButton("New");
            bool newAsked = _editor.DebugLeaveDialogOpen;
            yield return ClickButton("Don't save");
            Report($"New with changes asks ({newAsked}); Don't save makes the new deck ({_editor.CurrentDeckName}) and leaves no recovery file (before {recoveryBefore}, after {File.Exists(Recovery())})",
                newAsked && recoveryBefore && _editor.CurrentDeckName == "new deck" && !File.Exists(Recovery()) && !_editor.DebugUnsavedMark);
            // A deck from the list asks too; Cancel keeps this deck and the list.
            _editor.DebugSelect(Code(raigeki));
            var deckNew = Deck();
            _editor.DebugOpenFromList("editor check a");
            yield return Frames(2);
            bool listAsked = _editor.DebugLeaveDialogOpen;
            yield return ClickButton("Cancel");
            Report($"a deck picked in Decks... asks ({listAsked}); Cancel keeps this deck ({_editor.CurrentDeckName}, unchanged {Deck() == deckNew})",
                listAsked && _editor.CurrentDeckName == "new deck" && Deck() == deckNew && !_editor.DebugLeaveDialogOpen);
            yield return Press(Key.Escape); // the list closes
            _editor.DebugOpenFromList("editor check a");
            yield return Frames(2);
            yield return ClickButton("Don't save");
            Report($"Don't save opens it ({_editor.CurrentDeckName}) with nothing unsaved ({_editor.DebugUnsavedMark})", _editor.CurrentDeckName == "editor check a" && !_editor.DebugUnsavedMark);
            _editor.Close();
            _editor.Open("editor check a");
            yield return Frames(3);
            Report($"after Don't save on a deck picked from the list, no recovery copy is offered ({_editor.DebugRecoveryOffered}; file {File.Exists(Recovery())})", !_editor.DebugRecoveryOffered && !File.Exists(Recovery()));
            // Save on a rebuilt deck opens Save's bar, drops the action and says so.
            _editor.DebugSetDeck(new[] { Code(pot), Code("Dark Hole"), Code("Heavy Storm"), Code("Swords of Revealing Light"), Code("Change of Heart") }, Array.Empty<uint>());
            _editor.DebugSelect(Code("Graceful Charity"));
            var aSaved = File.ReadAllText(aFile);
            yield return ClickButton("Back");
            yield return ClickButton("Save");
            bool bar = _editor.DebugTextFields().Any(t => t.name == "save-as name");
            Report($"Save on a rebuilt deck opens Save's bar ({bar}), drops the leaving (open {_editor.IsOpen}) and says so (\"{_editor.DebugDeck.status}\"); the file is as it was",
                bar && _editor.IsOpen && !_editor.DebugLeaveDialogOpen && _editor.DebugDeck.status == "Choose how to save, then leave." && File.ReadAllText(aFile) == aSaved);
            yield return Shot("save-bar");
            yield return Press(Key.Escape);
            Report($"Esc closes Save's bar ({!_editor.DebugTextFields().Any(t => t.name == "save-as name")}), the editor open", !_editor.DebugTextFields().Any(t => t.name == "save-as name") && _editor.IsOpen);
            _editor.DebugLeaveAnswer("cancel");
            _editor.DebugClearSignals();

            // Review fix 1: the Enter that answers the question reaches nothing else (it added the focused card to the next deck).
            {
                _editor.Close();
                _editor.Open("editor check a");
                yield return Frames(3);
                _editor.DebugSearch("dark magician");
                yield return Frames(3);
                yield return Click(R(1)); // a result focused: Enter alone would add it
                _editor.DebugSelect(Code(pot));
                yield return ClickButton("New");
                bool askedNew = _editor.DebugLeaveDialogOpen;
                yield return Press(Key.Enter);
                Report($"New, then Enter (Save) in the question: the new deck opens empty and not dirty (asked {askedNew}; {_editor.CurrentDeckName}, {_editor.CardCount(DeckSection.Main)} + {_editor.CardCount(DeckSection.Extra)} cards, dirty {_editor.DebugDirty})",
                    askedNew && _editor.CurrentDeckName == "new deck" && _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side) == 0 && !_editor.DebugDirty);
                _editor.DebugSelect(Code(raigeki));
                _editor.DebugOpenFromList("editor check a");
                yield return Frames(2);
                bool askedList = _editor.DebugLeaveDialogOpen;
                yield return Press(Key.Enter);
                var aNow = File.ReadAllLines(aFile).Count(l => l.Length > 0 && char.IsDigit(l[0]));
                int inEditor = _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
                Report($"a deck picked from the list, then Enter (Save): it opens as saved ({inEditor} cards, the file {aNow}) and not dirty ({_editor.DebugDirty}; asked {askedList}; {_editor.CurrentDeckName})",
                    askedList && _editor.CurrentDeckName == "editor check a" && inEditor == aNow && !_editor.DebugDirty);
                _editor.DebugSetDeck(new[] { Code("Dark Hole"), Code("Heavy Storm"), Code("Swords of Revealing Light"), Code("Change of Heart"), Code("Graceful Charity"), Code(sangan), Code(mst) }, Array.Empty<uint>());
                _editor.DebugSelect(Code(raigeki));
                yield return Frames(2);
                var rebuilt = Deck();
                yield return ClickButton("Back");
                yield return Press(Key.Enter);
                bool barNow = _editor.DebugTextFields().Any(t => t.name == "save-as name");
                Report($"Enter (Save) on a rebuilt deck opens Save's bar ({barNow}) and adds nothing (deck unchanged: {Deck() == rebuilt})", barNow && Deck() == rebuilt && _editor.IsOpen);
                yield return Press(Key.Escape);
                _editor.DebugClearSignals();
            }

            // ==== D: the keys ===============================================================================================
            _editor.Close();
            _editor.Open("editor check a");
            yield return Frames(3);
            int main = _editor.CardCount(DeckSection.Main);
            _editor.DebugSelect(Code(sangan));
            yield return Press(Key.LeftCtrl, Key.Z);
            int undone = _editor.CardCount(DeckSection.Main);
            yield return Press(Key.LeftCtrl, Key.Y);
            int redone = _editor.CardCount(DeckSection.Main);
            yield return Press(Key.LeftMeta, Key.Z);
            int undone2 = _editor.CardCount(DeckSection.Main);
            yield return Press(Key.LeftMeta, Key.LeftShift, Key.Z);
            Report($"Ctrl+Z undoes and Ctrl+Y redoes ({main + 1} -> {undone} -> {redone}); Cmd+Z and Cmd+Shift+Z too (-> {undone2} -> {_editor.CardCount(DeckSection.Main)})",
                undone == main && redone == main + 1 && undone2 == main && _editor.CardCount(DeckSection.Main) == main + 1);
            // Typed in the search box Ctrl+Z is the field's.
            var fields = _editor.DebugTextFields();
            var search = fields.First(t => t.name == "search").field;
            var nameBox = fields.First(t => t.name == "deck name").field;
            EventSystem.current.SetSelectedGameObject(search.gameObject);
            search.ActivateInputField();
            yield return Frames(3);
            var deckD = Deck();
            yield return Press(Key.LeftCtrl, Key.Z);
            Report($"Ctrl+Z while the search box has the keyboard changes nothing in the deck (typing {search.isFocused}; {Deck() == deckD})", search.isFocused && Deck() == deckD);
            search.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null!);
            yield return Frames(3);
            // Ctrl+F and "/" give the search box the keyboard.
            yield return Press(Key.LeftCtrl, Key.F);
            yield return Frames(3);
            bool byF = _editor.DebugSearchHasKeyboard;
            search.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null!);
            yield return Frames(3);
            yield return Press(Key.Slash);
            yield return Frames(3);
            bool bySlash = _editor.DebugSearchHasKeyboard;
            Report($"Ctrl+F ({byF}) and / ({bySlash}) give the search box the keyboard; / isn't typed into it (\"{search.text}\")", byF && bySlash && !search.text.Contains("/"));
            search.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null!);
            yield return Frames(3);
            // "/" typed in the deck name stays a slash there.
            EventSystem.current.SetSelectedGameObject(nameBox.gameObject);
            nameBox.ActivateInputField();
            yield return Frames(3);
            nameBox.MoveTextEnd(false);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Slash));
            nameBox.ProcessEvent(Event.KeyboardEvent("/"));
            nameBox.ForceLabelUpdate();
            yield return Frames(2);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(3);
            Report($"/ typed in the deck name is a slash there (\"{nameBox.text}\"), the search box left alone ({_editor.DebugSearchHasKeyboard}; name typing {nameBox.isFocused})",
                nameBox.text.EndsWith("/") && !_editor.DebugSearchHasKeyboard && nameBox.isFocused);
            nameBox.DeactivateInputField();
            EventSystem.current.SetSelectedGameObject(null!);
            yield return Frames(3);
            // Review fix 3: shortcuts wait under overlays (Undo / Redo under the deck list and the test hand; Save in Save's bar;
            // Ctrl+F under the reading view).
            {
                var deckU = Deck();
                _editor.DebugBrowser();
                yield return Frames(2);
                yield return Press(Key.LeftCtrl, Key.Z);
                bool listKept = Deck() == deckU;
                _editor.DebugCloseBrowser();
                _editor.DebugShowTestHand();
                yield return Frames(2);
                yield return Press(Key.LeftCtrl, Key.Z);
                yield return Press(Key.LeftCtrl, Key.Y);
                bool handKept = Deck() == deckU;
                _editor.ControllerBack(); // closes the test hand
                Report($"Ctrl+Z under the deck list ({listKept}) and Ctrl+Z / Ctrl+Y under the test hand ({handKept}) change nothing", listKept && handKept);
                _editor.DebugAskHowToSave(true);
                yield return Frames(2);
                var saveAs = _editor.DebugTextFields().First(t => t.name == "save-as name").field;
                EventSystem.current.SetSelectedGameObject(saveAs.gameObject);
                saveAs.ActivateInputField();
                yield return Frames(3);
                saveAs.text = "my typed name";
                yield return Press(Key.LeftCtrl, Key.S);
                var stillBar = _editor.DebugTextFields().FirstOrDefault(t => t.name == "save-as name").field;
                Report($"Ctrl+S typed in Save's bar keeps the typed name (\"{stillBar?.text}\") and the bar", stillBar != null && stillBar.text == "my typed name");
                saveAs.DeactivateInputField();
                EventSystem.current.SetSelectedGameObject(null!);
                _editor.DebugAskHowToSave(false);
                yield return Frames(3);
                _editor.DebugReading();
                yield return Frames(2);
                yield return Press(Key.LeftCtrl, Key.F);
                yield return Frames(3);
                Report($"Ctrl+F under the reading view leaves the search box without the keyboard ({_editor.DebugSearchHasKeyboard}); the view stays ({_editor.DebugReadingOpen})", !_editor.DebugSearchHasKeyboard && _editor.DebugReadingOpen);
                _editor.DebugCloseReading();
                yield return Frames(3);
            }
            // Esc in a text field only leaves the field (Unity's own Esc puts its text back): the More panel stays.
            _editor.DebugToggleMore();
            yield return Frames(2);
            EventSystem.current.SetSelectedGameObject(search.gameObject);
            search.ActivateInputField();
            yield return Frames(3);
            search.text = "zzq";
            yield return Frames(2);
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Escape));
            search.ProcessEvent(Event.KeyboardEvent("escape"));
            search.DeactivateInputField();
            yield return Frames(1);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Frames(3);
            Report($"Esc in the search box only leaves the field (typing {search.isFocused}, text \"{search.text}\"): the More panel stays open ({_editor.DebugMoreOpen}), the editor too ({_editor.IsOpen})",
                !search.isFocused && _editor.DebugMoreOpen && _editor.IsOpen);
            EventSystem.current.SetSelectedGameObject(null!);
            yield return Frames(3);
            // Esc closes the top thing, one at a time, then leaves (asking first with unsaved changes).
            _editor.DebugSearch("");
            _editor.DebugSelect(Code(pot)); // a change
            _editor.DebugShowTestHand();
            _editor.DebugReading();
            _editor.DebugBrowser();
            _editor.DebugAskHowToSave(true);
            _editor.DebugBack();
            yield return Frames(3);
            yield return Shot("esc-all-open");
            string Open() => $"{(_editor.DebugLeaveDialogOpen ? "question " : "")}{(_editor.DebugTextFields().Any(t => t.name == "save-as name") ? "save-bar " : "")}"
                             + $"{(_editor.DebugReadingOpen ? "reading " : "")}{(_editor.DebugBrowserOpen ? "list " : "")}{(_editor.TestHandOpen ? "hand " : "")}{(_editor.DebugMoreOpen ? "more " : "")}{(_editor.IsOpen ? "editor" : "closed")}";
            var seen = new List<string> { Open() };
            for (int i = 0; i < 7; i++)
            {
                yield return Press(Key.Escape);
                seen.Add(Open());
            }
            Report($"Esc closes one thing at a time, then asks before leaving: {string.Join(" | ", seen)}",
                seen.SequenceEqual(new[]
                {
                    "question save-bar reading list hand more editor", "save-bar reading list hand more editor", "reading list hand more editor",
                    "list hand more editor", "hand more editor", "more editor", "editor", "question editor",
                }));
            yield return ClickButton("Don't save");
            Report($"and Don't save leaves ({Open()})", !_editor.IsOpen);
            _editor.Open("editor check a");
            yield return Frames(3);
            yield return Press(Key.Escape);
            Report($"Esc with nothing open or unsaved leaves at once ({Open()})", !_editor.IsOpen);

            // ==== Review fix 8: the editor's Esc doesn't reach the duel board under it =====================================
            {
                var reader = _cardPack.All.First(c => c.Alias == 0 && c.Name == sangan);
                _view.OpenReader(reader); // a board overlay, as a Free Duel can have open when Decks... opens the editor
                yield return Frames(2);
                bool readerOpen = _view.ReaderOpen;
                _editor.Open(null);
                yield return Frames(3);
                yield return Press(Key.Escape); // nothing unsaved: the editor leaves
                yield return Frames(2);
                Report($"Esc that leaves the editor leaves the board's card reader open (open before {readerOpen}; editor {_editor.IsOpen}; reader {_view.ReaderOpen})",
                    readerOpen && !_editor.IsOpen && _view.ReaderOpen);
                yield return Frames(3);
                yield return Press(Key.Escape);
                Report($"with the editor shut, Esc closes the board's reader as before ({_view.ReaderOpen})", !_view.ReaderOpen);
            }

            // ==== Bundle (EDITOR-BUNDLE-SPEC-2026-11-28 part U): the ban list menu, Save as / Rename, the rename question ========
            {
                string[] Files() => Directory.GetFiles(own, "*.ydk").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToArray()!;
                _editor.Open(null);
                yield return Frames(3);
                _editor.DebugSetDeck(forty, Array.Empty<uint>());
                Name("bundle deck");
                yield return Press(Key.LeftCtrl, Key.S);
                var bundleFile = DeckFile("bundle deck");
                var opened = _editor.BanlistName;
                Report($"a free deck saved for the bundle steps ({File.Exists(bundleFile)}, under {opened}, dirty {_editor.DebugDirty})", File.Exists(bundleFile) && !_editor.DebugDirty);

                // ---- The ban list menu: by click, its order, the cursor ---------------------------------------------------
                var labelBefore = _editor.DebugBanLabel;
                var tipText = _editor.DebugBanSelect.tip;
                yield return Click(_editor.DebugBanSelectOnScreen);
                var rows = _editor.DebugBanMenuRows();
                int Row(string start) => rows.FindIndex(r => r.StartsWith(start));
                var history = rows.Where(r => r.StartsWith("TCG ") || r.StartsWith("✓ TCG ")).Select(r => r.TrimStart('✓', ' ').Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
                var historyDates = history.Select(n => lists.First(l => l.Name == n).Date).ToList();
                bool newestFirst = historyDates.Count > 2 && historyDates.Zip(historyDates.Skip(1), (a, b) => string.CompareOrdinal(a, b) >= 0).All(x => x);
                Report($"a click on the ban list label opens the menu ({_editor.DebugBanMenuOpen}; glyph {_editor.DebugBanSelect.glyph}); the tooltip says how (\"{tipText.Split('\n').Last()}\")",
                    _editor.DebugBanMenuOpen && _editor.DebugBanSelect.glyph == "▲" && tipText.EndsWith("Click or press L to pick a list."));
                // (Stage 2, 4.13 and risk 10: a TCG HISTORY list that is the twin of a LATEST LISTS one (the same Date, the same
                // content) is hidden from the menu; every other list shows once. The hidden twin stays loadable: below, a deck noting it.)
                var shownNames = rows.Where(r => !r.StartsWith("# ")).Select(r => r.TrimStart('✓', ' ').Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
                string Content(Banlist b) => (b.Whitelist ? "W|" : "B|") + string.Join(",", b.Limits.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}"));
                var hidden = lists.Where(l => !shownNames.Contains(l.Name)).ToList();
                // The twins the rule defines (4.13), worked out here from the lists loaded: two TCG lists of the same Date and the same
                // content. Of each pair exactly one is hidden; the one shown is the LATEST LISTS row, unless the other is the
                // current list. No list outside such a pair is hidden.
                int latestAt = Row("# LATEST"), nextHeader = rows.FindIndex(latestAt + 1, r => r.StartsWith("# "));
                var latestNames = rows.Skip(latestAt + 1).Take((nextHeader < 0 ? rows.Count : nextHeader) - latestAt - 1)
                    .Select(r => r.TrimStart('✓', ' ').Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
                var pairs = lists.SelectMany((a, i) => lists.Skip(i + 1).Where(b => a.Name.Contains("TCG") && b.Name.Contains("TCG") && a.Date.Length > 0 && a.Date == b.Date && Content(a) == Content(b)).Select(b => (a, b))).ToList();
                var expectedHidden = new HashSet<string>();
                bool pairsOk = true;
                foreach (var (a, b) in pairs)
                {
                    bool aShown = shownNames.Contains(a.Name), bShown = shownNames.Contains(b.Name);
                    if (aShown == bShown) { pairsOk = false; continue; }
                    var (keptOne, hid) = aShown ? (a, b) : (b, a);
                    expectedHidden.Add(hid.Name);
                    pairsOk &= latestNames.Contains(keptOne.Name) || hid.Name == opened || keptOne.Name == opened;
                }
                bool hiddenAreTwins = pairsOk && hidden.Select(h => h.Name).ToHashSet().SetEquals(expectedHidden);
                Report($"its rows: No limits first ({rows.FirstOrDefault()}), then LATEST LISTS ({Row("# LATEST")}), CLASSIC FORMATS ({Row("# CLASSIC")}), TCG HISTORY ({Row("# TCG HISTORY")}) newest first ({history.FirstOrDefault()} .. {history.LastOrDefault()}); "
                       + $"every list once ({shownNames.Count} rows of {lists.Count} lists) but the hidden twins ({string.Join(", ", hidden.Select(h => h.Name))}; the rule's twins {string.Join(", ", pairs.Select(pr => $"{pr.a.Name} = {pr.b.Name}"))}: hidden exactly those {hiddenAreTwins})",
                    rows.Count > 0 && rows[0].Contains("No limits") && Row("# LATEST") > 0 && Row("# CLASSIC") > Row("# LATEST") && Row("# TCG HISTORY") > Row("# CLASSIC")
                    && newestFirst && shownNames.Distinct().Count() == shownNames.Count && shownNames.Count + hidden.Count == lists.Count && hiddenAreTwins
                    && rows.Count(r => r.StartsWith("✓ ")) == 1 && rows.Any(r => r.StartsWith($"✓ {opened} · ")));
                // (The hidden twin still loads for a deck that names it: S2-16, DuelController.EditorCheck.Layout.)
                Report($"the cursor starts on the current list ({_editor.DebugBanCursor})", _editor.DebugBanCursor == opened);
                yield return Shot("ban-menu");
                var deckM = Deck();
                yield return Press(Key.DownArrow);
                var order = _editor.DebugMenuOrder();
                int at0 = order.IndexOf(opened);
                Report($"Down moves the menu's cursor ({_editor.DebugBanCursor}, the next in order {(at0 + 1 < order.Count ? order[at0 + 1] : "-")}), not the editor's focus (deck kept {Deck() == deckM})",
                    at0 >= 0 && at0 + 1 < order.Count && _editor.DebugBanCursor == order[at0 + 1] && Deck() == deckM);
                yield return Press(Key.Escape);
                Report($"Esc closes it with no change ({_editor.DebugBanMenuOpen}; {_editor.BanlistName}; dirty {_editor.DebugDirty}; the editor open {_editor.IsOpen})",
                    !_editor.DebugBanMenuOpen && _editor.BanlistName == opened && !_editor.DebugDirty && _editor.IsOpen);
                // ---- By L, a pick by click ------------------------------------------------------------------------------------
                yield return Press(Key.L);
                bool byL = _editor.DebugBanMenuOpen;
                var target = at0 + 1 < order.Count ? order[at0 + 1] : order[0];
                var rowAt = _editor.DebugBanRowOnScreen(target);
                if (rowAt != null) yield return Click(rowAt.Value);
                yield return Frames(2);
                Report($"L opens the menu ({byL}); a click on {target} picks it and closes the menu (now {_editor.BanlistName}, open {_editor.DebugBanMenuOpen}); the label says it (\"{_editor.DebugBanLabel}\", was \"{labelBefore}\"); the status too (\"{_editor.DebugDeck.status}\")",
                    byL && rowAt != null && _editor.BanlistName == target && !_editor.DebugBanMenuOpen && _editor.DebugBanLabel.Contains(target) && _editor.DebugBanLabel != labelBefore
                    && _editor.DebugDeck.status == $"Ban list: {target}.");
                Report($"free play: the pick is a change (dot {_editor.DebugUnsavedMark}, dirty {_editor.DebugDirty})", _editor.DebugUnsavedMark && _editor.DebugDirty);
                yield return ClickButton("Back");
                bool backAsked = _editor.DebugLeaveDialogOpen;
                yield return ClickButton("Cancel");
                Report($"and Back asks first ({backAsked}); Cancel keeps it ({_editor.IsOpen}, {_editor.BanlistName})", backAsked && _editor.IsOpen && _editor.BanlistName == target);
                // Picking the opened list back isn't a false clean; Enter in the menu picks. (The pointer away first: a row it
                // rests on takes the cursor.)
                Put(off);
                yield return Frames(2);
                yield return Press(Key.L);
                for (int g = 0; g < 3 && _editor.DebugBanCursor != opened; g++) yield return Press(Key.UpArrow);
                yield return Press(Key.Enter);
                Report($"Up and Enter in the menu pick {opened} back ({_editor.BanlistName}); it's still a change to save (dirty {_editor.DebugDirty})", _editor.BanlistName == opened && _editor.DebugDirty);
                // The arrows step through the menu's order.
                _editor.DebugBanlist(b => b.Name == opened);
                _editor.DebugCycleBanlist(+1);
                var right = _editor.BanlistName;
                _editor.DebugCycleBanlist(-1);
                _editor.DebugCycleBanlist(-1);
                var left = _editor.BanlistName;
                Report($"the menu's order steps both ways (DebugCycleBanlist; the < > arrows are gone, S1-11) ({opened} -> {right} / {left}; the menu has {(at0 + 1 < order.Count ? order[at0 + 1] : "-")} / {(at0 > 0 ? order[at0 - 1] : order[order.Count - 1])})",
                    right == order[(at0 + 1) % order.Count] && left == order[(at0 - 1 + order.Count) % order.Count]);
                _editor.DebugBanlist(b => b.Name == opened);
                yield return Press(Key.LeftCtrl, Key.S);
                Report($"Ctrl+S saves it (dirty {_editor.DebugDirty})", !_editor.DebugDirty);

                // ---- Save as… --------------------------------------------------------------------------------------------------
                _editor.DebugSelect(Code(sangan));
                var bundleBefore = File.ReadAllText(bundleFile);
                yield return Press(Key.LeftCtrl, Key.LeftShift, Key.S);
                var dialogTitle = _editor.DebugNameDialogTitle;
                var input = _editor.DebugTextFields().FirstOrDefault(t => t.name == "name dialog").field;
                var nameField = _editor.DebugTextFields().First(t => t.name == "deck name").field;
                Report($"the name field and the dialog's input take at most {DeckLibrary.MaxNameLength} characters ({nameField.characterLimit}, {input?.characterLimit})",
                    nameField.characterLimit == DeckLibrary.MaxNameLength && input != null && input.characterLimit == DeckLibrary.MaxNameLength);
                Report($"Ctrl+Shift+S opens Save as ({_editor.DebugNameDialogOpen}: \"{dialogTitle}\"), the input with the keyboard ({input?.isFocused}), starting with \"{input?.text}\"",
                    _editor.DebugNameDialogOpen && dialogTitle == "Save as a new deck" && input != null && input.text == "bundle deck (new)");
                yield return Shot("name-dialog");
                if (input != null) input.text = "Bundle Deck";
                yield return Frames(2);
                var clashState = _editor.DebugNameDialogState;
                yield return Press(Key.Enter);
                Report($"a name another deck has (ignoring case) is refused there (\"{clashState.message}\", Save on {clashState.primaryOn}); Enter does nothing ({_editor.DebugNameDialogOpen})",
                    clashState.message == "There's already a deck called bundle deck." && !clashState.primaryOn && _editor.DebugNameDialogOpen);
                if (input != null) input.text = "bundle copy";
                yield return Frames(2);
                yield return Press(Key.Enter);
                var copyFile = DeckFile("bundle copy");
                Report($"Save as: Enter saves the new deck ({File.Exists(copyFile)}, with the change: {File.Exists(copyFile) && File.ReadAllLines(copyFile).Contains(Code(sangan).ToString())}); {_editor.CurrentDeckName} open; the original as it was ({File.ReadAllText(bundleFile) == bundleBefore})",
                    !_editor.DebugNameDialogOpen && File.Exists(copyFile) && File.ReadAllLines(copyFile).Contains(Code(sangan).ToString()) && File.ReadAllText(bundleFile) == bundleBefore
                    && _editor.CurrentDeckName == "bundle copy" && !_editor.DebugDirty);
                // Esc cancels the dialog.
                yield return Press(Key.LeftMeta, Key.LeftShift, Key.S);
                bool cmdOpened = _editor.DebugNameDialogOpen;
                yield return Press(Key.Escape);
                Report($"Cmd+Shift+S opens it too ({cmdOpened}); Esc cancels ({_editor.DebugNameDialogOpen}, the editor open {_editor.IsOpen})", cmdOpened && !_editor.DebugNameDialogOpen && _editor.IsOpen);

                // ---- Rename… through the ▼ menu ------------------------------------------------------------------------------
                string? renamedFrom = null, renamedTo = null;
                void OnRenamed(string a, string b) { renamedFrom = a; renamedTo = b; }
                _editor.Renamed += OnRenamed;
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                bool nameMenu = _editor.DebugNameMenuOpen;
                yield return Shot("name-menu");
                var renameItem = _editor.DebugNameMenuItemOnScreen(1);
                if (renameItem != null) yield return Click(renameItem.Value);
                var renameTitle = _editor.DebugNameDialogTitle;
                input = _editor.DebugTextFields().FirstOrDefault(t => t.name == "name dialog").field;
                Report($"the name field's ▼ opens its menu ({nameMenu}); Rename… opens the dialog (\"{renameTitle}\", starting with \"{input?.text}\")",
                    nameMenu && renameTitle == "Rename bundle copy" && input?.text == "bundle copy");
                if (input != null) input.text = "bundle copy";
                yield return Frames(2);
                var sameState = _editor.DebugNameDialogState;
                if (input != null) input.text = "bundle renamed";
                yield return Frames(2);
                yield return ClickButton("Rename");
                var renamedFile = DeckFile("bundle renamed");
                Report($"the same name is refused (\"{sameState.message}\", on {sameState.primaryOn}); Rename moves the file: the old gone ({!Files().Contains("bundle copy")}), the new there ({File.Exists(renamedFile)}); the event ({renamedFrom} -> {renamedTo}); the status \"{_editor.DebugDeck.status}\"",
                    sameState.message == "That's already its name." && !sameState.primaryOn && !Files().Contains("bundle copy") && File.Exists(renamedFile)
                    && renamedFrom == "bundle copy" && renamedTo == "bundle renamed" && _editor.CurrentDeckName == "bundle renamed" && _editor.DebugDeck.status == "Renamed bundle copy to bundle renamed.");

                // ---- The name field edited, then Save: the question; Enter under it adds no card --------------------------------
                _editor.DebugSearch("");
                yield return Frames(3);
                yield return Click(R(1)); // a result focused: Enter alone would add it
                Name("bundle renamed 2");
                yield return Frames(2);
                int cards = _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
                var renamedBefore = File.ReadAllText(renamedFile);
                yield return ClickButton("Save");
                var question = _editor.DebugRenameBarText;
                var questionShown = _editor.DebugRenameBarShown; // (the short form in the status line's slot since JAK-87; the tooltip has it whole)
                Report($"the name edited, Save asks (\"{question}\", shown \"{questionShown}\") and writes nothing yet ({File.ReadAllText(renamedFile) == renamedBefore}, {File.Exists(DeckFile("bundle renamed 2"))})",
                    question == "Rename bundle renamed to bundle renamed 2, or save it as a new deck?" && Regex.IsMatch(questionShown, @"^Rename bundle renamed to bundle renam.*\?$") // (names cut with "…" to fit the 348 slot)
                    && File.ReadAllText(renamedFile) == renamedBefore && !File.Exists(DeckFile("bundle renamed 2")));
                yield return Shot("rename-bar");
                yield return Press(Key.Enter);
                int cardsAfter = _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
                Report($"Enter under it is Rename (old gone {!Files().Contains("bundle renamed")}, new there {File.Exists(DeckFile("bundle renamed 2"))}) and adds no card ({cards} -> {cardsAfter}); \"{_editor.DebugDeck.status}\"",
                    !Files().Contains("bundle renamed") && File.Exists(DeckFile("bundle renamed 2")) && cardsAfter == cards && !_editor.DebugRenameBarOpen && !_editor.DebugDirty);
                // Enter under Save's other bar (it replaces most of the deck) reaches nothing either (the result still focused).
                _editor.DebugAskHowToSave(true);
                yield return Frames(2);
                cards = _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
                yield return Press(Key.Enter);
                cardsAfter = _editor.CardCount(DeckSection.Main) + _editor.CardCount(DeckSection.Extra) + _editor.CardCount(DeckSection.Side);
                Report($"Enter under Save's \"how to save\" bar adds no card ({cards} -> {cardsAfter}; the bar {_editor.DebugTextFields().Any(t => t.name == "save-as name")})", cardsAfter == cards);
                _editor.DebugAskHowToSave(false);
                // ---- A clashing name is refused on Save ----------------------------------------------------------------------
                Name("Bundle Deck");
                yield return Frames(2);
                var filesBefore = string.Join(",", Files());
                bundleBefore = File.ReadAllText(bundleFile);
                yield return ClickButton("Save");
                Report($"Save under another deck's name (ignoring case) refuses (\"{_editor.DebugDeck.status}\"): nothing written ({string.Join(",", Files()) == filesBefore}, bundle deck as it was {File.ReadAllText(bundleFile) == bundleBefore}), no question ({_editor.DebugRenameBarOpen})",
                    Plain(_editor.DebugDeck.status) == "There's already a deck called bundle deck: pick another name." && string.Join(",", Files()) == filesBefore
                    && File.ReadAllText(bundleFile) == bundleBefore && !_editor.DebugRenameBarOpen);
                // ---- Fix round: capitals only, a long old name, imports, recovery copies ------------------------------------
                {
                    string Ydk(IEnumerable<uint> main) => "#created by check\n#main\n" + string.Join("\n", main) + "\n#extra\n!side\n";
                    // Only the capitals changed on your free deck: Save renames it (no question, no second file).
                    _editor.Close();
                    _editor.Open("bundle deck");
                    yield return Frames(3);
                    Name("BUNDLE DECK");
                    yield return Frames(2);
                    yield return ClickButton("Save");
                    Report($"capitals only on a free deck: Save renames it (\"{_editor.DebugDeck.status}\"; files: {string.Join(", ", Files().Where(f => f.ToLowerInvariant() == "bundle deck"))}; question {_editor.DebugRenameBarOpen})",
                        Files().Contains("BUNDLE DECK") && !Files().Contains("bundle deck") && !_editor.DebugRenameBarOpen && _editor.DebugDeck.status == "Renamed bundle deck to BUNDLE DECK." && !_editor.DebugDirty);
                    // An old deck with a 70-character name: Save saves it in place; Copy and Save as end.
                    var longName = "bundle long " + new string('x', 58);
                    var longFile = Path.Combine(own, longName + ".ydk");
                    File.WriteAllText(longFile, Ydk(forty));
                    _editor.Close();
                    _editor.Open(longName);
                    yield return Frames(3);
                    _editor.DebugSelect(Code(sangan));
                    int filesLong = Files().Length;
                    yield return ClickButton("Save");
                    Report($"a 70-character deck opens ({_editor.CurrentDeckName.Length} characters) and Save saves it in place (with the change {File.ReadAllLines(longFile).Contains(Code(sangan).ToString())}; files {filesLong} -> {Files().Length}; question {_editor.DebugRenameBarOpen}; \"{_editor.DebugDeck.status}\")",
                        _editor.CurrentDeckName == longName && File.ReadAllLines(longFile).Contains(Code(sangan).ToString()) && Files().Length == filesLong && !_editor.DebugRenameBarOpen && !_editor.DebugDirty);
                    yield return ClickButton("Copy");
                    Report($"Copy on it ends with a copy ({_editor.CurrentDeckName})", _editor.CurrentDeckName == longName + " (copy)" && File.Exists(Path.Combine(own, longName + " (copy).ydk")));
                    _editor.Close();
                    _editor.Open(longName);
                    yield return Frames(3);
                    yield return Press(Key.LeftCtrl, Key.LeftShift, Key.S);
                    var longInput = _editor.DebugTextFields().FirstOrDefault(t => t.name == "name dialog").field;
                    Report($"Save as on it opens with a name to start from (\"{longInput?.text}\", {longInput?.text.Length} characters)", _editor.DebugNameDialogOpen && longInput != null && longInput.text.EndsWith(" (new)") && longInput.text.Length <= DeckLibrary.MaxNameLength);
                    yield return Press(Key.Escape);
                    // Polish: L waits while the test hand covers the deck (the menu is one of the overlays it lists).
                    _editor.DebugShowTestHand();
                    yield return Frames(2);
                    yield return Press(Key.L);
                    Report($"L under the test hand opens no ban list menu ({_editor.DebugBanMenuOpen}; hand {_editor.TestHandOpen})", !_editor.DebugBanMenuOpen && _editor.TestHandOpen);
                    if (_editor.DebugBanMenuOpen) yield return Press(Key.Escape);
                    _editor.ControllerBack(); // the test hand closes
                    yield return Frames(2);
                    // Polish: Rename on a 64-character name: the dialog's title fits its box (shrinks, then ends in "…").
                    var name64 = "bundle 64 " + new string('y', 54);
                    File.WriteAllText(Path.Combine(own, name64 + ".ydk"), Ydk(forty));
                    _editor.Close();
                    _editor.Open(name64);
                    yield return Frames(3);
                    yield return Press(Key.F2);
                    var title64 = _editor.DebugNameDialogTitle;
                    Report($"F2 on a 64-character deck opens Rename with its title cut to fit (\"{title64}\")", _editor.DebugNameDialogOpen && title64.StartsWith("Rename bundle 64") && title64.EndsWith("…"));
                    yield return Shot("rename-long");
                    yield return Press(Key.Escape);
                    // Polish: Save as on a deck never saved says only where it went (no file was kept).
                    _editor.Close();
                    _editor.Open(null);
                    yield return Frames(3);
                    _editor.DebugSelect(Code(sangan));
                    yield return Press(Key.LeftCtrl, Key.LeftShift, Key.S);
                    var freshInput = _editor.DebugTextFields().FirstOrDefault(t => t.name == "name dialog").field;
                    if (freshInput != null) freshInput.text = "bundle fresh";
                    yield return Frames(2);
                    yield return Press(Key.Enter);
                    Report($"Save as on a new deck says only where it went (\"{_editor.DebugDeck.status}\")", _editor.DebugDeck.status == "Saved as bundle fresh." && File.Exists(DeckFile("bundle fresh")));
                    _editor.Close();
                    _editor.Open(longName);
                    yield return Frames(3);
                    // Import .ydk on an open saved deck: a new deck (no rename question); named like one of your decks, Save offers Overwrite.
                    var importFile = Path.Combine(folder, "bundle import.ydk");
                    File.WriteAllText(importFile, Ydk(forty.Take(20)));
                    var longBefore = File.ReadAllText(longFile);
                    bool importedOk = _editor.ImportYdkFile(importFile);
                    var importStatus = _editor.DebugDeck.status;
                    yield return ClickButton("Save");
                    var importedName = YdkImport.NameFromFile(importFile);
                    Report($"Import .ydk on a saved deck is a new deck: \"{importStatus.Split('.').Last(x => x.Trim().Length > 0).Trim()}\"; Save asks nothing ({_editor.DebugRenameBarOpen}) and saves {importedName} ({File.Exists(DeckFile(importedName))}); the open deck's file as it was ({File.ReadAllText(longFile) == longBefore})",
                        importedOk && importStatus.EndsWith($"Save keeps it as a new deck, {importedName}.") && !_editor.DebugRenameBarOpen && File.Exists(DeckFile(importedName)) && File.ReadAllText(longFile) == longBefore);
                    var clashImport = Path.Combine(folder, "editor check a.ydk");
                    File.WriteAllText(clashImport, Ydk(forty.Take(30)));
                    var aBeforeImport = File.ReadAllText(aFile);
                    _editor.ImportYdkFile(clashImport);
                    var clashStatus = _editor.DebugDeck.status;
                    yield return ClickButton("Save");
                    bool overwriteBar = _editor.DebugTextFields().Any(t => t.name == "save-as name") && _editor.DebugButtonOnScreen("Overwrite it") != null;
                    Report($"an import named like your deck editor check a: \"{clashStatus.Split(new[] { ". " }, StringSplitOptions.None).Last()}\"; Save offers Overwrite / Save as new ({overwriteBar}), nothing written yet ({File.ReadAllText(aFile) == aBeforeImport})",
                        clashStatus.EndsWith("Save asks whether to overwrite editor check a or save it as a new deck.") && overwriteBar && File.ReadAllText(aFile) == aBeforeImport);
                    yield return Press(Key.Escape);
                    _editor.Close();
                    // A recovery copy keeps the name its deck is saved under: a name typed over another deck's is refused after Restore.
                    _editor.Open(importedName);
                    yield return Frames(3);
                    Name("editor check a");
                    yield return Frames(2);
                    var recoveryText = File.Exists(Recovery()) ? File.ReadAllText(Recovery()) : "";
                    _editor.DebugOfferRecovery();
                    yield return ClickButton("Restore them");
                    yield return ClickButton("Save");
                    Report($"the recovery copy names the saved file ({recoveryText.Contains($"#recovery-saved {importedName}")}); restored, Save under another deck's name refuses (\"{Plain(_editor.DebugDeck.status)}\") and editor check a is as it was ({File.ReadAllText(aFile) == aBeforeImport})",
                        recoveryText.Contains($"#recovery-saved {importedName}") && Plain(_editor.DebugDeck.status) == "There's already a deck called editor check a: pick another name." && File.ReadAllText(aFile) == aBeforeImport);
                    // An old recovery copy (no saved name) still loads; Save then asks before writing over editor check a.
                    File.WriteAllText(Recovery(), "#recovery editor check a\n#recovery-time 2026-11-01 10:00\n" + Ydk(forty.Take(10)));
                    _editor.DebugOfferRecovery();
                    bool oldOffered = _editor.DebugRecoveryOffered;
                    yield return ClickButton("Restore them");
                    var restoredName = _editor.CurrentDeckName;
                    yield return ClickButton("Save");
                    bool askedOld = _editor.DebugTextFields().Any(t => t.name == "save-as name");
                    Report($"an old recovery copy loads ({oldOffered}, {restoredName}); Save asks first ({askedOld}) and writes nothing ({File.ReadAllText(aFile) == aBeforeImport})",
                        oldOffered && restoredName == "editor check a" && askedOld && File.ReadAllText(aFile) == aBeforeImport);
                    yield return Press(Key.Escape);
                    _editor.Close();
                    yield return Frames(2);
                }
                // Rename is off for a built-in deck (F2 says why).
                var builtIn = _library.Names.FirstOrDefault(n => !_library.IsOwn(n));
                if (builtIn != null)
                {
                    _editor.DebugLeaveAnswer("cancel");
                    _editor.Close();
                    _editor.Open(builtIn);
                    yield return Frames(3);
                    yield return Press(Key.F2);
                    Report($"F2 on the built-in {builtIn} opens nothing ({_editor.DebugNameDialogOpen}) and says why (\"{_editor.DebugDeck.status}\")",
                        !_editor.DebugNameDialogOpen && _editor.DebugDeck.status == "Built-in decks can't be renamed. Save as… makes your own copy.");
                }
                _editor.Renamed -= OnRenamed;
                _editor.Close();
                yield return Frames(2);
            }

            // ==== The campaign editor: unchanged lists, its ownership line ==================================================
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            int dp = profile.Dp, total = profile.Collection.Total;
            int listed = Enumerable.Range(0, _campaign.Circuits.All.Count).FirstOrDefault(i => _campaign.CircuitList(i) != null);
            var circuitList = _campaign.CircuitList(listed)?.Name;
            _editor.Open(profile.Deck, EditorCollection(profile.Deck), circuitList, _campaign.CircuitTexts(listed));
            yield return new WaitForSecondsRealtime(0.5f);
            var campaignText = _editor.DebugProblemsText;
            Report($"the campaign editor opens on the circuit's list ({_editor.BanlistName}, the circuit's {circuitList}); legal reads green (\"{Plain(campaignText).Split('\n').LastOrDefault()}\")",
                circuitList != null && _editor.BanlistName == circuitList && !campaignText.Contains("No ban list picked")
                && campaignText.Contains($"<color={T.GoodHex}>This deck is legal under {circuitList}.</color>") && !campaignText.Contains("•"));
            yield return Click(R(0));
            Report($"the campaign editor still has an ownership line ({_editor.DebugFocus.panel}: {_editor.DebugOwnershipLine})", _editor.DebugOwnershipLine);
            _editor.Close();
            // Free play in between opens on the newest TCG list; the campaign opened with no list keeps its own last one.
            _editor.Open(null);
            yield return Frames(2);
            var freeBetween = _editor.BanlistName;
            _editor.Close();
            _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
            yield return Frames(3);
            Report($"opened with no list after free play ({freeBetween}), the campaign editor keeps its own last list ({_editor.BanlistName})",
                freeBetween == newestName && _editor.BanlistName == circuitList && circuitList != newestName);
            _editor.DebugBanlist(b => b.Name == Banlist.None.Name);
            yield return Frames(2);
            campaignText = _editor.DebugProblemsText;
            Report($"its \"No limits\" stays green (\"{Plain(campaignText).Split('\n').LastOrDefault()}\")", !campaignText.Contains("No ban list picked")
                && campaignText.Contains($"<color={T.GoodHex}>This deck is legal under No limits.</color>") && !campaignText.Contains("•"));
            // Bundle: in the campaign a hand-picked list isn't a change (campaign decks keep no list).
            Report($"campaign: a list picked by hand isn't a change (dot {_editor.DebugUnsavedMark}, dirty {_editor.DebugDirty})", !_editor.DebugUnsavedMark && !_editor.DebugDirty);
            {
                yield return Click(_editor.DebugBanSelectOnScreen);
                var pickTo = _editor.DebugMenuOrder().FirstOrDefault(n => n != _editor.BanlistName && n != Banlist.None.Name);
                bool picked = pickTo != null && _editor.DebugPickBanMenu(pickTo);
                Report($"campaign: a pick in the menu ({pickTo}: {picked}, now {_editor.BanlistName}) leaves no dot ({_editor.DebugUnsavedMark})", picked && _editor.BanlistName == pickTo && !_editor.DebugUnsavedMark && !_editor.DebugDirty);
            }
            // Bundle: Rename of your campaign deck in the campaign: the file moves and the campaign plays it under its new name.
            // (Fix round: it has a title, a partner's pick and a cup's winners name it: all follow, through a reload.)
            var campaignDeck = profile.Deck;
            var campaignRenamed = "bundle campaign deck";
            _editor.Close();
            {
                var titled = _library.Load(campaignDeck);
                titled.Name = campaignDeck;
                titled.Notes["title"] = "Bundle Old Title";
                _library.Save(titled);
            }
            profile.PartnerDecks["bundle-check"] = campaignDeck;
            profile.LibraryDecks["bundle-check"] = new HashSet<string> { campaignDeck };
            _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
            yield return Frames(3);
            _editor.DebugOpenNameDialog(rename: true);
            var campaignInput = _editor.DebugTextFields().FirstOrDefault(t => t.name == "name dialog").field;
            if (campaignInput != null) campaignInput.text = campaignRenamed;
            yield return Frames(2);
            _editor.DebugNameDialogAnswer("ok");
            Report($"campaign: Rename moves {campaignDeck} to {campaignRenamed} (old file {File.Exists(DeckFile(campaignDeck))}, new {File.Exists(DeckFile(campaignRenamed))}, still a campaign deck {_library.IsCampaign(campaignRenamed)}) and profile.Deck follows ({profile.Deck}): \"{_editor.DebugDeck.status}\"",
                campaignInput != null && !File.Exists(DeckFile(campaignDeck)) && File.Exists(DeckFile(campaignRenamed)) && _library.IsCampaign(campaignRenamed) && profile.Deck == campaignRenamed
                && _editor.DebugDeck.status == $"Renamed {campaignDeck} to {campaignRenamed}. It's still your campaign deck.");
            _editor.Close();
            // Rename is off for a campaign deck opened outside the campaign (it would leave the campaign's deck behind).
            _editor.Open(campaignRenamed);
            yield return Frames(3);
            _editor.DebugOpenNameDialog(rename: true);
            Report($"free play: Rename of the campaign deck opens nothing ({_editor.DebugNameDialogOpen}) and says why (\"{_editor.DebugDeck.status}\")",
                !_editor.DebugNameDialogOpen && _editor.DebugDeck.status == "Rename campaign decks from the campaign.");
            // Capitals only on it in free play: refused (it would write over the campaign deck as a free one).
            {
                var upper = campaignRenamed.ToUpperInvariant();
                var campaignBefore = File.ReadAllText(DeckFile(campaignRenamed));
                Name(upper);
                yield return Frames(2);
                yield return ClickButton("Save");
                var names = Directory.GetFiles(own, "*.ydk").Select(Path.GetFileNameWithoutExtension).Where(n => string.Equals(n, campaignRenamed, StringComparison.OrdinalIgnoreCase)).ToList();
                Report($"free play: capitals only on the campaign deck refuse (\"{Plain(_editor.DebugDeck.status)}\"): the file as it was ({File.ReadAllText(DeckFile(campaignRenamed)) == campaignBefore}, still #campaign, named {string.Join(", ", names)}; question {_editor.DebugRenameBarOpen})",
                    Plain(_editor.DebugDeck.status) == "Rename campaign decks from the campaign." && File.ReadAllText(DeckFile(campaignRenamed)) == campaignBefore
                    && campaignBefore.Contains("#campaign") && names.SequenceEqual(new[] { campaignRenamed }) && !_editor.DebugRenameBarOpen);
            }
            // ==== JAK-49, as a Picker since JAK-73 (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md B.4, P2): the recipe Picker ====
            {
                var keepDecks = _editor.RecipeDecks;
                var keepMine = _editor.MyRecipeDecks;
                var keepSource = _editor.RecipeSource;
                var keepStamp = _editor.RecipeStamp;
                var keepRatings = _editor.DeckRatings;
                const string sortPref = "picker.sort." + DeckEditor.RecipePickerId;
                int? sortBefore = PlayerPrefs.HasKey(sortPref) ? PlayerPrefs.GetInt(sortPref) : (int?)null;
                PlayerPrefs.DeleteKey(sortPref); // a player who never chose: Newest first
                // Recipes for the rows: the starter you began with (all yours) and your campaign deck, unlocked; one of your own
                // (the zombies list as an imported .ydk, little of it owned, so a pick changes the deck); and built-in decks you own
                // under a quarter of (NEED MORE CARDS).
                var starter = CampaignState.Starters[0].Deck;
                var mine = _library.Load("zombies");
                mine.Name = Ygo.Engine.Campaign.MyRecipes.Prefix + "check zombies";
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), circuitList, _campaign.CircuitTexts(listed));
                yield return Frames(3);
                var listNow = _editor.DebugBanlists.First(b => b.Name == _editor.BanlistName);
                // A deck's title as the editor shows it (its title note, else its file name in words).
                string TitleOf(string n)
                {
                    var t = _library.Contains(n) ? _library.Load(n).Note("title") : "";
                    return t.Length > 0 ? t : n.All(c => char.IsLower(c) || char.IsDigit(c) || c == '-')
                        ? string.Join(" ", n.Split('-').Select(x => x.Length == 0 ? x : char.ToUpperInvariant(x[0]) + x.Substring(1))) : n;
                }
                var shorts = _library.Names.Where(n => !_library.IsOwn(n) && !_library.IsCampaign(n) && n != starter && n != profile.Deck && n != "zombies")
                    .Select(n => { var d = _library.Load(n); d.Name = n; return d; })
                    .Where(d => d.Main.Count >= 40 && AutoDeck.Owned(d, _editor.OwnedCards!, listNow, _cardPack!) < 0.2)
                    .Select(d => d.Name).GroupBy(TitleOf).Select(g => g.First()).Take(12).ToList();
                var stampOf = new Dictionary<string, int>();
                for (int i = 0; i < shorts.Count; i++) stampOf[shorts[i]] = 100 - i * 7 % 13; // an order of their own, neither A-Z nor by owned
                stampOf[starter] = 1;
                stampOf[profile.Deck] = 2;
                var elo = new Dictionary<string, double>();
                for (int i = 0; i < shorts.Count; i++) elo[shorts[i]] = 1000 + (i * 5 % 12) * 40; // a strength order of their own
                elo[starter] = 1500;
                _editor.RecipeStamp = d => stampOf.TryGetValue(d, out var st) ? st : 0;
                _editor.DeckRatings = elo;
                _editor.RecipeSource = d => d == starter ? "Check Owner" : "";
                _editor.MyRecipeDecks = () => new List<Deck> { mine };
                _editor.RecipeDecks = () => new List<string> { starter, profile.Deck, shorts.FirstOrDefault() ?? starter };
                _editor.DebugResetRecipes();
                var titleNote = _editor.DebugDeckTitle;
                var deckR = Deck();
                Put(off);
                yield return Click(_editor.DebugRecipeButtonOnScreen);
                yield return Frames(2);
                var rrows = _editor.DebugRecipeMenuRows();
                int RRow(string start) => rrows.FindIndex(r => r.StartsWith(start));
                string shortTitle = shorts.Count > 0 ? TitleOf(shorts[0]) : "";
                Report($"Recipe opens BUILD FROM A RECIPE ({_editor.DebugRecipeMenuOpen}, {Picker.DebugTitle}): {Ascii(string.Join(" | ", rrows))}",
                    _editor.DebugRecipeMenuOpen && Picker.DebugTitle == "BUILD FROM A RECIPE" && RRow("# YOUR RECIPES 1") == 0 && RRow("# UNLOCKED RECIPES 2") > 0
                    && RRow("# NEED MORE CARDS 1") > RRow("# UNLOCKED RECIPES") && rrows.Count(r => !r.StartsWith("# ")) == 4 && rrows.Where(r => !r.StartsWith("# ")).All(r => r.EndsWith("% owned")));
                Report($"yours first (\"{Ascii(rrows.ElementAtOrDefault(1) ?? "")}\"), then unlocked with who plays them; the current deck's recipe (title \"{titleNote}\") ticked once",
                    rrows.ElementAtOrDefault(1)?.StartsWith("check zombies · your .ydk · ") == true && rrows.Any(r => r.Contains(" · Check Owner · 100% owned"))
                    && rrows.Count(r => r.StartsWith("✓ ")) == 1 && rrows.Any(r => r.StartsWith($"✓ {titleNote} · ")));
                Report($"the cursor starts on the current recipe ({_editor.DebugRecipeCursor}); no search row with 4 recipes ({!Picker.DebugSearchShown}); the sort is Newest first ({Picker.DebugSort})",
                    _editor.DebugRecipeCursor == titleNote && !Picker.DebugSearchShown && Picker.DebugSort == "Newest first");
                yield return Shot("recipe-menu");
                // NEED MORE CARDS: its row can't be built (Enter, a click and the second button do nothing); its preview says why.
                yield return Press(Key.End);
                var shortAt = _editor.DebugRecipeCursor;
                bool shortOff = !Picker.DebugCursorEnabled;
                var shortWhy = Plain(Picker.DebugPreview);
                yield return Press(Key.Enter);
                yield return Press(Key.LeftShift, Key.Enter);
                bool stillOpen = _editor.DebugRecipeMenuOpen;
                var shortRow = _editor.DebugRecipeRowOnScreen(shortAt);
                if (shortRow is Vector2 sr) yield return Click(sr);
                yield return Frames(2);
                Report($"a NEED MORE CARDS row ({shortAt}) can't be built: off ({shortOff}), Enter, Shift+Enter and a click leave the deck ({Deck() == deckR}) and the Picker open ({stillOpen}, {_editor.DebugRecipeMenuOpen}); its preview says \"{shortWhy.Split('\n').LastOrDefault()}\"",
                    shortAt == shortTitle && shortOff && stillOpen && _editor.DebugRecipeMenuOpen && Deck() == deckR && !_editor.DebugNameDialogOpen
                    && shortWhy.EndsWith("Own a quarter of its cards to build it. The Recipe Book sells its pack."));
                yield return Press(Key.Home);
                yield return Press(Key.UpArrow);
                var upTo = _editor.DebugRecipeCursor;
                yield return Press(Key.DownArrow);
                var downTo = _editor.DebugRecipeCursor;
                Report($"Up and Down move the Picker's cursor ({upTo}, {downTo}), headers skipped, the deck untouched ({Deck() == deckR})", upTo == "check zombies" && downTo != upTo && downTo.Length > 0 && Deck() == deckR);
                // Nothing under it acts: the editor's keys (Ctrl+Z, L, "/", Delete, the arrows' focus) and the pad's LB, RB and Y.
                var focus0 = Focus();
                int pageR = _editor.ResultsPage;
                bool fav0 = _editor.DebugSelectedFavorite;
                yield return Press(Key.LeftCtrl, Key.Z);
                yield return Press(Key.L);
                yield return Press(Key.Slash);
                yield return Press(Key.Delete);
                yield return Press(Key.RightArrow);
                pad.MakeCurrent();
                yield return PadPress(GamepadButton.RightShoulder);
                yield return PadPress(GamepadButton.North);
                yield return PadPress(GamepadButton.Select);
                var sortByView = Picker.DebugSort;
                Report($"nothing under the open Picker acts: Ctrl+Z, L, /, Delete, Right and the pad's RB, Y, View (deck kept {Deck() == deckR}; ban menu {_editor.DebugBanMenuOpen}; search keyboard {_editor.DebugSearchHasKeyboard}; focus {Focus() == focus0}; page {pageR} -> {_editor.ResultsPage}; favorite {fav0} -> {_editor.DebugSelectedFavorite}; More {_editor.DebugMoreOpen}); View steps the Picker's sort ({sortByView})",
                    _editor.DebugRecipeMenuOpen && Deck() == deckR && !_editor.DebugBanMenuOpen && !_editor.DebugSearchHasKeyboard && Focus() == focus0 && _editor.ResultsPage == pageR
                    && _editor.DebugSelectedFavorite == fav0 && !_editor.DebugMoreOpen && sortByView == "Strongest first");
                yield return PadPress(GamepadButton.East);
                yield return Frames(2);
                PlayerPrefs.DeleteKey(sortPref); // (View's step undone: Newest first again)
                Report($"the pad's B closes the Picker only (shut {!_editor.DebugRecipeMenuOpen}; the editor open {_editor.IsOpen}; no leave question {!_editor.DebugLeaveDialogOpen})",
                    !_editor.DebugRecipeMenuOpen && _editor.IsOpen && !_editor.DebugLeaveDialogOpen && Deck() == deckR);
                yield return Press(Key.R);
                bool byR = _editor.DebugRecipeMenuOpen;
                yield return Press(Key.Escape);
                bool escClosed = !_editor.DebugRecipeMenuOpen && _editor.IsOpen && Deck() == deckR;
                yield return Press(Key.R);
                yield return Press(Key.R);
                bool rClosed = !_editor.DebugRecipeMenuOpen;
                yield return Press(Key.R);
                yield return Click(_editor.DebugOutsideRecipeMenu);
                Report($"R opens it ({byR}); Esc closes it with no change ({escClosed}); R again closes it (no search row: {rClosed}); a click outside closes it with no change ({!_editor.DebugRecipeMenuOpen}, deck kept {Deck() == deckR})",
                    byR && escClosed && rClosed && !_editor.DebugRecipeMenuOpen && Deck() == deckR && _editor.IsOpen);
                var tip = _editor.DebugRecipeTip;
                Report($"the Recipe button's tooltip names the key (\"{Ascii(tip)}\")", tip.Contains("press R"));
                // A pick by click: your zombies recipe is built (Undo reverts).
                Put(off);
                yield return Frames(2);
                yield return Press(Key.R);
                var rowAt = _editor.DebugRecipeRowOnScreen("check zombies");
                if (rowAt != null) yield return Click(rowAt.Value);
                yield return Frames(2);
                var pickStatus = _editor.DebugDeck.status;
                Report($"a click on a row builds it and closes the Picker (open {_editor.DebugRecipeMenuOpen}; changed {Deck() != deckR}): \"{pickStatus}\"",
                    rowAt != null && !_editor.DebugRecipeMenuOpen && Deck() != deckR && pickStatus.StartsWith("check zombies (your recipe): you own ") && !pickStatus.Contains("Click Recipe again"));
                yield return Press(Key.LeftCtrl, Key.Z);
                Report($"Undo reverts the pick ({Deck() == deckR})", Deck() == deckR);
                // Enter picks the cursor's row.
                yield return Press(Key.R);
                for (int g = 0; g < 4 && _editor.DebugRecipeCursor != "check zombies"; g++) yield return Press(Key.UpArrow);
                yield return Press(Key.Enter);
                Report($"Enter picks the cursor's row (open {_editor.DebugRecipeMenuOpen}; changed {Deck() != deckR}; \"{_editor.DebugDeck.status}\")",
                    !_editor.DebugRecipeMenuOpen && Deck() != deckR && _editor.DebugDeck.status.StartsWith("check zombies (your recipe)"));
                yield return Press(Key.LeftCtrl, Key.Z);
                // Two picks in a row: the title (it came from a recipe) follows the second, and the Picker ticks that one.
                Put(off);
                yield return Frames(2);
                yield return Press(Key.R);
                var firstAt = _editor.DebugRecipeRowOnScreen("check zombies");
                if (firstAt != null) yield return Click(firstAt.Value);
                yield return Frames(2);
                var titleA = _editor.DebugDeckTitle;
                yield return Press(Key.R);
                var secondAt = _editor.DebugRecipeRowOnScreen("Classic");
                if (secondAt != null) yield return Click(secondAt.Value);
                yield return Frames(2);
                var titleB = _editor.DebugDeckTitle;
                Put(off);
                yield return Frames(2);
                yield return Press(Key.R);
                var twoRows = _editor.DebugRecipeMenuRows();
                var twoCursor = _editor.DebugRecipeCursor;
                yield return Press(Key.Escape);
                Report($"two picks (check zombies, then Classic): the title follows (\"{titleA}\" then \"{titleB}\"), the Picker ticks Classic ({Ascii(string.Join(" | ", twoRows.Where(r => r.StartsWith("✓"))))}) and its cursor starts there ({twoCursor})",
                    firstAt != null && secondAt != null && titleA == "check zombies" && titleB == "Classic" && twoRows.Count(r => r.StartsWith("✓ ")) == 1
                    && twoRows.Any(r => r.StartsWith("✓ Classic · ")) && twoCursor == "Classic");
                yield return Press(Key.LeftCtrl, Key.Z);
                yield return Press(Key.LeftCtrl, Key.Z);
                Report($"and Undo twice puts the deck and its title back ({Deck() == deckR}, \"{_editor.DebugDeckTitle}\")", Deck() == deckR && _editor.DebugDeckTitle == titleNote);
                // "Build as a new deck" never costs the open deck (fix round). The deck has unsaved changes here (the undos): the
                // editor's "Save changes?" question comes first, and its Cancel builds nothing.
                var oldName = _editor.CurrentDeckName;
                var oldSaved = _editor.DebugSavedName ?? "";
                bool dirtyR = _editor.DebugDirty;
                yield return Press(Key.R);
                for (int g = 0; g < 4 && _editor.DebugRecipeCursor != "check zombies"; g++) yield return Press(Key.UpArrow);
                var secondButton = Picker.DebugSecondOnScreen;
                yield return Press(Key.LeftShift, Key.Enter);
                yield return Frames(2);
                bool asks = _editor.DebugLeaveDialogOpen && _editor.DebugLeaveDialogTitle.StartsWith("Save changes to ");
                bool builtEarly = Deck() != deckR || _editor.DebugNameDialogOpen;
                yield return Press(Key.Escape); // the question's Cancel
                yield return Frames(2);
                Report($"\"Build as a new deck\" on a deck with unsaved changes ({dirtyR}) asks first (\"{_editor.DebugLeaveDialogTitle}\" was up: {asks}; nothing built before the answer: {!builtEarly}); Cancel builds nothing (deck kept {Deck() == deckR}, still unsaved {_editor.DebugDirty}, no Save as {!_editor.DebugNameDialogOpen}; \"{Plain(_editor.DebugDeck.status)}\")",
                    dirtyR && secondButton != null && asks && !builtEarly && !_editor.DebugLeaveDialogOpen && Deck() == deckR && _editor.DebugDirty && !_editor.DebugNameDialogOpen
                    && _editor.CurrentDeckName == oldName);
                // Don't save: it builds and lands on Save as with the title; Save as's Cancel (Esc) puts the deck back as it was,
                // its unsaved changes too; saving it then writes those cards, never the recipe.
                yield return Press(Key.R);
                for (int g = 0; g < 4 && _editor.DebugRecipeCursor != "check zombies"; g++) yield return Press(Key.UpArrow);
                yield return Press(Key.LeftShift, Key.Enter);
                yield return Frames(2);
                _editor.DebugLeaveAnswer("discard");
                yield return Frames(2);
                var asked = (_editor.DebugNameDialogOpen, _editor.DebugNameDialogTitle, _editor.DebugNameDialogInput, _editor.DebugNameDialogState.primaryOn);
                bool builtNew = Deck() != deckR && _editor.DebugDeck.status.StartsWith("check zombies (your recipe)");
                var recipeMain = _editor.DebugDeck.deck.Main.ToList();
                yield return Shot("recipe-build-as-new");
                yield return Press(Key.Escape);
                yield return Frames(2);
                var restored = (Deck() == deckR, _editor.CurrentDeckName == oldName, (_editor.DebugSavedName ?? "") == oldSaved, _editor.DebugDirty, _editor.DebugUnsavedMark);
                var cancelStatus = Plain(_editor.DebugDeck.status);
                yield return Press(Key.LeftCtrl, Key.S);
                yield return Frames(3);
                var oldFile = DeckFile(oldSaved);
                var oldOnDisk = File.Exists(oldFile) ? _library.Load(oldSaved) : null;
                bool savedOld = oldOnDisk != null && oldOnDisk.Main.SequenceEqual(_editor.DebugDeck.deck.Main) && !oldOnDisk.Main.SequenceEqual(recipeMain) && !_editor.DebugDirty;
                Report($"after Don't save it builds ({builtNew}) and lands on Save as ({asked.Item1}, \"{asked.Item2}\", \"{asked.Item3}\"); Save as's Esc puts the deck back (cards {restored.Item1}, name {restored.Item2}, file {restored.Item3}, unsaved {restored.Item4}, its dot {restored.Item5}; \"{cancelStatus}\"); Save then writes those cards to {oldSaved}, not the recipe ({savedOld})",
                    builtNew && asked.Item1 && asked.Item2 == "Save as a new deck" && asked.Item3 == "check zombies" && asked.Item4 && !_editor.DebugNameDialogOpen
                    && restored.Item1 && restored.Item2 && restored.Item3 && restored.Item4 && restored.Item5 && cancelStatus.StartsWith("Cancelled: nothing was built") && savedOld);
                // A saved deck (no question): Shift+Enter, then Save makes the new deck the open one; the old file is byte for byte as it was.
                var oldBytes = File.ReadAllBytes(oldFile);
                yield return Press(Key.R);
                for (int g = 0; g < 4 && _editor.DebugRecipeCursor != "check zombies"; g++) yield return Press(Key.UpArrow);
                yield return Press(Key.LeftShift, Key.Enter);
                yield return Frames(2);
                bool noQuestion = !_editor.DebugLeaveDialogOpen && _editor.DebugNameDialogOpen;
                _editor.DebugNameDialogAnswer("ok");
                yield return Frames(3);
                var newFile = DeckFile("check zombies");
                bool saved = File.Exists(newFile);
                var savedDeck = saved ? _library.Load("check zombies") : null;
                bool oldSame = File.ReadAllBytes(oldFile).SequenceEqual(oldBytes);
                Report($"on a saved deck it asks nothing ({noQuestion}); Save makes {newFile} ({saved}) with the recipe's cards ({savedDeck != null && savedDeck.Main.SequenceEqual(recipeMain)}), now the open deck ({_editor.DebugSavedName}, unsaved {_editor.DebugDirty}); {oldSaved}'s file is byte for byte as before ({oldSame})",
                    noQuestion && saved && savedDeck != null && savedDeck.Main.SequenceEqual(recipeMain) && savedDeck.Main.SequenceEqual(_editor.DebugDeck.deck.Main)
                    && _editor.DebugSavedName == "check zombies" && !_editor.DebugDirty && oldSame && !_editor.DebugRecipeMenuOpen);
                // Its button, then Save as's Cancel by the pad's B: the editor exactly as before (cards, name, saved state, nothing to redo the build).
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), circuitList, _campaign.CircuitTexts(listed));
                yield return Frames(3);
                var deckC = Deck();
                var nameC = _editor.CurrentDeckName;
                yield return Press(Key.R);
                for (int g = 0; g < 4 && _editor.DebugRecipeCursor != "check zombies"; g++) yield return Press(Key.UpArrow);
                var secondAt2 = Picker.DebugSecondOnScreen;
                if (secondAt2 is Vector2 s2a) yield return Click(s2a);
                yield return Frames(2);
                var clash = _editor.DebugNameDialogState;
                var input2 = _editor.DebugNameDialogInput;
                bool dialog2 = _editor.DebugNameDialogOpen && input2 == "check zombies (2)" && Deck() != deckC;
                pad.MakeCurrent();
                yield return PadPress(GamepadButton.East);
                yield return Frames(2);
                bool back = !_editor.DebugNameDialogOpen && Deck() == deckC && _editor.CurrentDeckName == nameC && !_editor.DebugDirty && _editor.IsOpen;
                yield return Press(Key.LeftCtrl, Key.Z);
                bool undoNoBuild = Deck() == deckC || !_editor.DebugDeck.status.Contains("check zombies");
                Report($"the \"Build as a new deck\" button ({secondAt2}) does the same; the title is a deck's now, so it suggests \"{input2}\" (Save on {clash.primaryOn}); the pad's B on Save as puts the editor back as it was (cards, name, saved: {back}), and Undo has no build to undo ({undoNoBuild})",
                    secondAt2 != null && dialog2 && clash.primaryOn && back && undoNoBuild);
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), circuitList, _campaign.CircuitTexts(listed));
                yield return Frames(3);
                deckC = Deck();
                // Search and the four sorts, on a list past 12 recipes (the twelve NEED MORE CARDS decks).
                _editor.RecipeDecks = () => new List<string> { starter, profile.Deck }.Concat(shorts).ToList();
                _editor.DebugResetRecipes();
                yield return Click(_editor.DebugRecipeButtonOnScreen);
                yield return Frames(2);
                List<(string title, int pct)> ShortRows()
                {
                    var rows = _editor.DebugRecipeMenuRows();
                    int at = rows.FindIndex(r => r.StartsWith("# NEED MORE CARDS"));
                    return at < 0 ? new List<(string, int)>() : rows.Skip(at + 1).TakeWhile(r => !r.StartsWith("# ")).Select(r =>
                    {
                        var parts = Regex.Replace(r, "^✓ ", "").Split(new[] { " · " }, StringSplitOptions.None);
                        return (parts[0], int.TryParse(Regex.Match(parts.Last(), @"^(\d+)% owned").Groups[1].Value, out var pc) ? pc : -1);
                    }).ToList();
                }
                List<string> Shorts() => ShortRows().Select(x => x.title).ToList();
                var unlockedFirst = _editor.DebugRecipeMenuRows().SkipWhile(r => !r.StartsWith("# UNLOCKED")).Skip(1).TakeWhile(r => !r.StartsWith("# ")).ToList();
                var orders = new List<(string sort, List<string> rows)> { (Picker.DebugSort, Shorts()) };
                var pcts = new List<int>();
                for (int k = 0; k < 3; k++) { yield return Press(Key.F2); orders.Add((Picker.DebugSort, Shorts())); if (k == 2) pcts = ShortRows().Select(x => x.pct).ToList(); }
                var titles = shorts.ToDictionary(n => n, TitleOf);
                var newestR = shorts.OrderByDescending(n => stampOf[n]).ThenBy(n => shorts.IndexOf(n)).Select(n => titles[n]).ToList();
                var wantOrders = new[]
                {
                    ("Newest first", newestR),
                    ("Strongest first", shorts.OrderByDescending(n => elo[n]).ThenBy(n => newestR.IndexOf(titles[n])).Select(n => titles[n]).ToList()),
                    ("A-Z", shorts.Select(n => titles[n]).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList()),
                };
                bool sortsOk = shorts.Count >= 10 && orders.Count == 4;
                for (int k = 0; k < 3 && sortsOk; k++) sortsOk &= orders[k].sort == wantOrders[k].Item1 && orders[k].rows.SequenceEqual(wantOrders[k].Item2);
                // Most owned: within the group, owned high to low (ties keep the order before).
                sortsOk &= orders[3].sort == "Most owned" && orders[3].rows.Count == shorts.Count && pcts.All(p => p >= 0) && pcts.SequenceEqual(pcts.OrderByDescending(o => o));
                Report($"the four sorts (F2) order each group, NEED MORE CARDS here: {string.Join("; ", orders.Select(o => $"{o.sort}: {string.Join(", ", o.rows.Take(3))}..."))} (owned {string.Join(", ", pcts)}); the groups keep their places",
                    sortsOk && Groups3().SequenceEqual(new[] { "YOUR RECIPES", "UNLOCKED RECIPES", "NEED MORE CARDS" }));
                List<string> Groups3() => _editor.DebugRecipeMenuRows().Where(r => r.StartsWith("# ")).Select(r => Regex.Replace(r.Substring(2), @" \d+$", "")).ToList();
                yield return Press(Key.F2); // back to Newest first
                yield return Press(Key.F2);
                int keptSort = PlayerPrefs.GetInt(sortPref, -1);
                yield return Press(Key.Escape);
                yield return Press(Key.R);
                var reopenedSort = Picker.DebugSort;
                // Search: letters go to the box (R too), never the editor; Esc clears, then closes.
                var target = titles[shorts[Math.Min(3, shorts.Count - 1)]];
                var query = Regex.Replace(target.ToLowerInvariant(), "[^a-z ]", "").Trim();
                query = query.Length > 6 ? query.Substring(0, 6) : query;
                // R with the search row showing is a letter for the search, not the Recipe key.
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.R));
                InputSystem.QueueTextEvent(keys, 'r');
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
                bool rIsTyped = Picker.DebugQuery == "r" && _editor.DebugRecipeMenuOpen;
                yield return Press(Key.Backspace);
                foreach (var ch in query)
                {
                    var key = char.IsLetter(ch) ? (Key)((int)Key.A + (ch - 'a')) : Key.Space;
                    InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                    InputSystem.QueueTextEvent(keys, ch);
                    yield return Frames(2);
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return Frames(2);
                }
                var hits = _editor.DebugRecipeMenuRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- ")).Select(r => Regex.Replace(r, "^✓ ", "").Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
                bool rTyped = Picker.DebugQuery == query && _editor.DebugRecipeMenuOpen;
                yield return Shot("recipe-search");
                yield return Press(Key.Escape);
                bool cleared = Picker.DebugQuery == "" && _editor.DebugRecipeMenuOpen;
                yield return Press(Key.Escape);
                Report($"past 12 recipes the search row shows: R is typed into it (\"r\": {rIsTyped}); typing \"{query}\" goes to it ({rTyped}) and leaves {hits.Count} rows ({string.Join(", ", hits.Take(3))}), {target} among them; Esc clears ({cleared}), then closes ({!_editor.DebugRecipeMenuOpen}); the deck untouched ({Deck() == deckC}); the sort was kept ({keptSort}, reopened on {reopenedSort})",
                    rIsTyped && rTyped && hits.Contains(target) && hits.Count < shorts.Count + 3 && cleared && !_editor.DebugRecipeMenuOpen
                    && Deck() == deckC && keptSort == 1 && reopenedSort == "Strongest first" && unlockedFirst.Count == 2);
                PlayerPrefs.DeleteKey(sortPref);
                // The search reads the second column too (spec B.3): an owner's name, in no title, leaves that owner's recipes.
                yield return Press(Key.R);
                const string ownerWords = "check owner";
                bool inTitles = _editor.DebugRecipeMenuRows().Any(row => row.Split(new[] { " · " }, StringSplitOptions.None)[0].IndexOf(ownerWords, StringComparison.OrdinalIgnoreCase) >= 0);
                foreach (var ch in ownerWords)
                {
                    var key = char.IsLetter(ch) ? (Key)((int)Key.A + (ch - 'a')) : Key.Space;
                    InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                    InputSystem.QueueTextEvent(keys, ch);
                    yield return Frames(2);
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return Frames(2);
                }
                var ownerHits = _editor.DebugRecipeMenuRows().Where(r => !r.StartsWith("# ") && !r.StartsWith("- ")).Select(r => Regex.Replace(r, "^✓ ", "")).ToList();
                yield return Press(Key.Escape);
                yield return Press(Key.Escape);
                Report($"typing an owner's name (\"{ownerWords}\", in no title: {!inTitles}) leaves that owner's recipes: {Ascii(string.Join(" | ", ownerHits))}",
                    !inTitles && ownerHits.Count == 1 && ownerHits[0].StartsWith($"{TitleOf(starter)} · Check Owner · ") && !_editor.DebugRecipeMenuOpen);
                // No recipe at all: the Picker says so in one line that can't be picked.
                _editor.RecipeDecks = () => new List<string>();
                _editor.MyRecipeDecks = () => new List<Deck>();
                _editor.DebugResetRecipes();
                var deckN = Deck();
                yield return Click(_editor.DebugRecipeButtonOnScreen);
                var none = _editor.DebugRecipeMenuRows();
                var emptySort = Picker.DebugSort;
                var emptyFooter = Picker.DebugFooter;
                var emptyPanel = Picker.DebugPanelOnScreen;
                bool emptyInside = emptyPanel is Rect ep && ep.xMin >= -0.5f && ep.yMin >= -0.5f && ep.xMax <= Screen.width + 0.5f && ep.yMax <= Screen.height + 0.5f;
                yield return Shot("recipe-menu-empty");
                yield return Press(Key.Enter);
                Report($"with none ready the Picker shows one line that can't be picked ({Ascii(string.Join(" | ", none))}); Enter changes nothing ({Deck() == deckN}, open {_editor.DebugRecipeMenuOpen}); no sort chip (\"{emptySort}\"), no second action in its footer (\"{emptyFooter}\"), its panel on screen ({emptyPanel})",
                    none.Count == 1 && none[0].StartsWith("- No recipes yet: beat a duelist") && Deck() == deckN && _editor.DebugRecipeMenuOpen
                    && emptySort == "" && !emptyFooter.Contains("build as a new deck") && !emptyFooter.Contains("sort") && emptyInside);
                yield return Press(Key.Escape);
                // DebugRecipe (the old cycling, for the checks) still builds, and never a NEED MORE CARDS recipe.
                _editor.RecipeDecks = () => new List<string> { starter, profile.Deck };
                _editor.MyRecipeDecks = () => new List<Deck>();
                _editor.DebugResetRecipes();
                int recipeLeft = _editor.DebugRecipe(out var cycled);
                Report($"DebugRecipe still builds a recipe ({recipeLeft} problems; \"{cycled}\"), no Picker ({_editor.DebugRecipeMenuOpen})",
                    recipeLeft == 0 && cycled.Contains("you own 100% of it") && !cycled.Contains("Click Recipe again") && !_editor.DebugRecipeMenuOpen);
                _editor.RecipeDecks = () => shorts.Take(3).ToList();
                _editor.DebugResetRecipes();
                var (noneFirst, _) = _editor.DebugNoRecipeTwice();
                _editor.DebugResetRecipes();
                _editor.DebugRecipe(out var shortCycled);
                Report($"with only NEED MORE CARDS recipes the Recipe cycling builds none (\"{Plain(shortCycled)}\")",
                    shortCycled.StartsWith("You don't own enough of any unlocked recipe yet") || shortCycled.StartsWith("Still none ready"));
                _editor.RecipeDecks = keepDecks;
                _editor.MyRecipeDecks = keepMine;
                _editor.RecipeSource = keepSource;
                _editor.RecipeStamp = keepStamp;
                _editor.DeckRatings = keepRatings;
                _editor.DebugResetRecipes();
                if (sortBefore is int sb) PlayerPrefs.SetInt(sortPref, sb); else PlayerPrefs.DeleteKey(sortPref);
                PlayerPrefs.Save();
                // The deck the check saved goes, so the rows after see the campaign's decks as before.
                if (File.Exists(DeckFile("check zombies"))) { File.Delete(DeckFile("check zombies")); _library.Refresh(); }
            }
            _editor.Close();
            _campaign.Save();
            _campaign.DebugReload();
            profile = _campaign.Profile!;
            Report($"no DP changed ({dp} -> {profile.Dp}) and no cards ({total} -> {profile.Collection.Total}); the save reloads", profile.Dp == dp && profile.Collection.Total == total);
            Report($"the renamed campaign deck is still the one you play after the reload ({profile.Deck})", profile.Deck == campaignRenamed);
            var titleLine = File.ReadAllLines(DeckFile(campaignRenamed)).FirstOrDefault(l => l.StartsWith("#title")) ?? "";
            Report($"after the reload its title follows (\"{titleLine}\"; the campaign shows \"{_campaign.DeckTitle(campaignRenamed)}\"), and so do a partner's pick ({profile.PartnerDecks.GetValueOrDefault("bundle-check")}) and a cup's winners ({string.Join(", ", profile.LibraryDecks.GetValueOrDefault("bundle-check") ?? new HashSet<string>())})",
                _campaign.DeckTitle(campaignRenamed) == campaignRenamed && titleLine.Contains(campaignRenamed) && profile.PartnerDecks.GetValueOrDefault("bundle-check") == campaignRenamed
                && profile.LibraryDecks.GetValueOrDefault("bundle-check")?.Contains(campaignRenamed) == true);

            // ==== EDITOR-TOKENS (docs/dev/EDITOR-TOKENS-SPEC-2026-11-29.md section 3) ========================================
            yield return EditorTokensRows(folder, Report, Shot, Press, Frames, PadPress, mouse);
            // ==== JAK-43: Open in Album from the editor and back; the shared Find in packs panel ===========================
            yield return EditorAlbumRows(Report, Shot, Press, Frames, PadPress);
            // ==== JAK-87 stage 1: the new top bar (DuelController.EditorCheck.Bar, EDITOR-REDESIGN-SPEC 7.1 S1-1 to S1-11) ======
            yield return EditorBarRows(folder, Report, Press, Frames, mouse);
            // ==== JAK-88 stage 2: layout and legibility (DuelController.EditorCheck.Layout, EDITOR-REDESIGN-SPEC 7.2, the S2 rows) ===
            yield return EditorLayoutRows(folder, Report, Press, Frames, mouse, pad);

            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(pad);
            Debug.Log($"editor check: done, {bad} failed");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        /// <summary>The duel board's own canvas (BoardView builds it as "Canvas" on this object).</summary>
        private Canvas? BoardCanvas => transform.Find("Canvas")?.GetComponent<Canvas>();

        /// <summary>
        /// For checks: whether the duel board can show this frame. "hidden" (its canvas off), "covered (order N)" (a screen
        /// with an opaque fill over the whole window draws above it: CoveredBelow, the text rule's test), or "SHOWS ...".
        /// </summary>
        private string BoardSeen()
        {
            var board = BoardCanvas;
            if (board == null || !board.isActiveAndEnabled) return "hidden";
            int covered = CoveredBelow(new Rect(0, 0, Screen.width, Screen.height), new Vector3[4]);
            return covered > board.sortingOrder ? $"covered (order {covered})" : $"SHOWS (the highest full cover is {(covered == int.MinValue ? "none" : covered.ToString())})";
        }

        /// <summary>
        /// The deck editor's Card Trader row and the duel board behind its buy path (docs/dev/EDITOR-TOKENS-SPEC-2026-11-29.md
        /// section 3, rows a-f), at the end of -editorcheck.
        /// </summary>
        private IEnumerator EditorTokensRows(string folder, Action<string, bool> Report, Func<string, IEnumerator> Shot, Func<Key[], IEnumerator> Press,
            Func<int, IEnumerator> Frames, Func<GamepadButton, IEnumerator> PadPress, Mouse mouse)
        {
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            var profile = _campaign.Profile!;
            if (_editor.IsOpen) _editor.Close();
            DebugAtLeastDp(profile, 50_000);
            _campaign.Save();
            // A card you don't own in the pack on sale most likely to give it (as -shopcheck's Find in packs rows pick one).
            PackSet? findSet = null;
            uint findCode = 0;
            double best = 0;
            foreach (var set in _campaign.Shelves()?.OnSale ?? new List<PackSet>())
            {
                if (set.Info.Name.Length > 40) continue;
                foreach (var code in set.Pool.Values.SelectMany(c => c).Distinct())
                {
                    if (profile.Collection.Count(code) > 0 || _cardPack!.Get(code) == null) continue;
                    double perPack = PackOdds.ForCard(set, code).Sum(o => o.PerPack);
                    if (perPack > best) { best = perPack; findSet = set; findCode = code; }
                }
            }
            var findInfo = findCode != 0 ? _cardPack!.Get(findCode) : null;
            if (findSet == null || findInfo == null) { Report("(tokens) a booster on sale with a card you don't own", false); yield break; }
            Debug.Log($"editor check: (tokens: {findInfo.Name} from {findSet.Info.Name}, {best:0.00} a pack; window {Screen.width}x{Screen.height})");

            // ---- (a) the duel board never shows behind the editor's buy path ---------------------------------------------
            // Every frame of the walk is sampled (a frame or two of the board would be missed by the screenshots alone), and
            // each step has its screenshot and its state logged.
            string step = "start";
            var seen = new List<string>();
            bool watching = true;
            IEnumerator Watch()
            {
                while (watching)
                {
                    yield return new WaitForEndOfFrame();
                    var state = BoardSeen();
                    if (state.StartsWith("SHOWS") && (seen.Count == 0 || !seen[seen.Count - 1].StartsWith(step + ":"))) seen.Add($"{step}: {state}");
                }
            }
            var watcher = StartCoroutine(Watch());
            IEnumerator At(string name, string shot)
            {
                step = name;
                yield return Frames(2);
                Debug.Log($"editor check: (board at \"{name}\": {BoardSeen()})");
                yield return Shot(shot);
            }
            foreach (bool reading in new[] { true, false })
            {
                string via = reading ? "reading" : "selected";
                // From the campaign screen, as the player opens the editor (Edit deck), so the screens behind are the real ones.
                _campaignScreen.Open();
                yield return Frames(3);
                _campaignScreen.DebugEditDeck();
                yield return new WaitForSecondsRealtime(0.5f);
                _editor.DebugShow(findInfo);
                yield return Frames(2);
                if (reading)
                {
                    _editor.DebugReading();
                    yield return At("the reading view", "tokens-a-1-reading");
                }
                else yield return At("the selected card", "tokens-a-1-selected");
                yield return Press(new[] { Key.P }); // Find in packs on the reading view's card, else the selected one
                yield return At("Find in packs", $"tokens-a-2-find-{via}");
                int at = _editor.DebugFindPacksOffers.FindIndex(o => o.Set == findSet);
                _editor.DebugFindPacksBuy(Math.Max(0, at));
                yield return At("the buy question", $"tokens-a-3-confirm-{via}");
                yield return Press(new[] { Key.Enter });
                yield return Frames(3);
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(1.0f);
                yield return At("the opening", $"tokens-a-4-opening-{via}");
                _shop.DebugAnother();
                yield return Frames(3);
                yield return At("Another", $"tokens-a-5-another-{via}");
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Press(new[] { Key.Escape }); // Done
                yield return At("Done", $"tokens-a-6-done-{via}");
                yield return Press(new[] { Key.Escape }); // the panel
                if (reading) yield return Press(new[] { Key.Escape }); // the reading view
                yield return At("back in the editor", $"tokens-a-7-editor-{via}");
                Report($"(a) from the {(reading ? "reading view" : "selected card")}, the buy path ran (the panel {at >= 0}, the editor still open {_editor.IsOpen}, the shop off the editor {!_shop.DebugOverEditor})",
                    at >= 0 && _editor.IsOpen && !_shop.DebugOverEditor && !_shop.IsOpen);
                _editor.Close();
                yield return Frames(3);
            }
            // The same shop path from the Album's Find in packs (the Album, drawn above the shop, steps aside while the shop
            // asks and opens): the owner's "purchase part" seen from a card, where the board showed behind the question.
            {
                step = "album";
                _campaignScreen.Close(); // as the campaign header's Album button does
                _album.Open(findSet);
                yield return Frames(3);
                int ghostAt = -1;
                SetChecklist? sx = null;
                foreach (var cand in (_album.DebugIndex?.Sets ?? new List<SetChecklist>()).Where(x => !x.Sealed && x.Owned < x.Total).Take(12))
                {
                    _album.DebugOpenChecklist(cand);
                    yield return Frames(2);
                    ghostAt = _album.DebugPockets.FindIndex(p => p.kind == "Ghost" && _album.DebugOffers(p.code).Any(o => o.onSale));
                    if (ghostAt >= 0) { sx = cand; break; }
                    _album.DebugCloseSet();
                }
                bool albumRan = false;
                if (sx != null)
                {
                    _album.DebugSelectIndex(ghostAt);
                    yield return Press(new[] { Key.P });
                    yield return At("the Album's Find in packs", "tokens-a-8-album-find");
                    bool asked = _album.DebugFindBuy();
                    yield return At("the Album's buy question", "tokens-a-9-album-confirm");
                    yield return Press(new[] { Key.Enter });
                    yield return Frames(3);
                    yield return _shop.DebugRevealAll();
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return At("the Album's opening", "tokens-a-10-album-opening");
                    yield return Press(new[] { Key.Escape });
                    yield return At("back in the Album", "tokens-a-11-album-done");
                    albumRan = asked && _album.IsOpen && !_shop.DebugOverEditor;
                }
                Report($"(a) from a card in the Album ({sx?.Set.Info.Name}), the same buy path ran (back in the Album {albumRan})", albumRan);
                _album.Close();
                yield return Frames(3);
            }
            watching = false;
            yield return Frames(2);
            StopCoroutine(watcher);
            Report($"(a) the duel board shows at no frame of the buy path, from the editor's reading view, its selected card or the Album ({(seen.Count == 0 ? "never" : string.Join("; ", seen))})", seen.Count == 0);
            if (_campaignScreen.IsOpen) _campaignScreen.Close();

            // ---- (b)-(f): the Card Trader row in the editor's Find in packs -----------------------------------------------
            var printings = CardFoil.Printings;
            if (printings == null) { Report("(tokens) the printings are loaded", false); yield break; }
            int shopYear = _campaign.ShopYear;
            string? Blocked(uint code, string pool = "") => CardTrader.Blocked(code, profile, shopYear, printings, _cardPack!, pool);
            int Cost(uint code) => CardTrader.Cost(code, printings, _cardPack!);
            // Base cards of the main game, in a fixed order (the same picks every run).
            var bases = _cardPack!.All.Where(c => c.Alias == 0 && c.Code < 100000000).OrderBy(c => c.Code).ToList();
            profile.Tokens = 5;
            // A: a card in a pack on sale that the Trader takes (Fighting Spirit if it does: its panel has pack rows under the
            // Trader's row), B: another, dearer than a token, C: one you have 3 of.
            var onSaleCodes = new[] { findCode }.Concat((_campaign.Shelves()?.OnSale ?? new List<PackSet>()).SelectMany(st => st.Pool.Values.SelectMany(c => c))).Distinct();
            var cardA = onSaleCodes.Where(c => Blocked(c) == null && Cost(c) <= 2).Select(c => _cardPack!.Get(c)).FirstOrDefault(c => c != null && c.Alias == 0);
            var cardB = bases.FirstOrDefault(c => c.Code != cardA?.Code && profile.Collection.Owned(c.Code) == 0 && Blocked(c.Code) == null && Cost(c.Code) >= 2);
            var cardC = bases.FirstOrDefault(c => profile.Collection.Owned(c.Code) >= Collection.DeckCopies);
            if (cardA == null || cardB == null || cardC == null) { Report($"(tokens) cards to trade for (A {cardA?.Name}, B {cardB?.Name}, C {cardC?.Name})", false); yield break; }
            Debug.Log($"editor check: (tokens: A {cardA.Name} costs {Cost(cardA.Code)}, B {cardB.Name} costs {Cost(cardB.Code)}, C {cardC.Name} owned {profile.Collection.Owned(cardC.Code)}; shop year {shopYear}, era-limited {profile.EraLimited})");
            IEnumerator OpenOn(CardInfo info)
            {
                _editor.DebugShow(info);
                yield return Frames(2);
                _editor.DebugOpenFindPacks();
                yield return Frames(3);
            }
            string Tokens(int n) => $"{n} Card Token{(n == 1 ? "" : "s")}";
            _campaignScreen.Open();
            yield return Frames(3);
            _campaignScreen.DebugEditDeck(); // the campaign's own opening (the circuit's list; no cup)
            yield return new WaitForSecondsRealtime(0.5f);

            // ---- (b) no Card Token: no row ---------------------------------------------------------------------------------
            profile.Tokens = 0;
            yield return OpenOn(cardA);
            var none = _editor.DebugTraderRow;
            bool hintNoT = !_editor.DebugFindPacksText.Contains("T trade");
            yield return Shot("tokens-b-none");
            Report($"(b) with 0 Card Tokens the panel has no Card Trader row (shown {none.shown}) and its hint no T ({hintNoT})", _editor.DebugFindPacksOpen && !none.shown && hintNoT);
            yield return Press(new[] { Key.Escape });

            // ---- (c) enough tokens: the row, the Trader's question, the trade ---------------------------------------------
            profile.Tokens = 5;
            int dpC = profile.Dp, spentC = profile.TokensSpent, costA = Cost(cardA.Code), ownA = profile.Collection.Owned(cardA.Code);
            var idsBefore = new HashSet<int>(profile.Collection.CopiesOf(cardA.Code).Select(x => x.Id));
            var detailBefore = _editor.DebugDetailText;
            yield return OpenOn(cardA);
            var rowA = _editor.DebugTraderRow;
            Report($"(c) with 5 tokens the row is on: \"{rowA.label}\" beside \"{rowA.side}\"; the hint names T",
                rowA.shown && rowA.on && rowA.label == $"Trade {Tokens(costA)} for it" && rowA.side.Contains("You have 5.") && rowA.side.Contains("CARD TRADER")
                && _editor.DebugFindPacksText.Contains("T trade"));
            yield return Shot("tokens-c-row");
            // The controller: from the first pack row one d-pad Up is the Trader's row (the panel's own cursor: the pad's pointer
            // doesn't jump, so nothing else, the dim around the panel included, is a stop), and A asks.
            if (_editor.DebugFindPacksOffers.Count > 0)
            {
                // The pad's pointer on the first pack row (where a jump up used to land on the dim at the window's centre first).
                if (_editor.DebugFindRowOnScreen(0) is Vector2 rowAt) _controller.DebugMoveTo(rowAt);
                yield return Frames(3);
                int padFrom = _editor.DebugFindCursor;
                var pointerBefore = _controller.CursorPosition;
                yield return PadPress(GamepadButton.DpadUp);
                bool padOnRow = _editor.DebugFindOnTrader, stillOpen = _editor.DebugFindPacksOpen, highlight = ControllerSupport.HighlightMode;
                var pointerAfter = _controller.CursorPosition;
                yield return PadPress(GamepadButton.South);
                yield return Frames(2);
                var padAsked = _editor.DebugTradeQuestion;
                Report($"(c) pad: from the first pack row (cursor {padFrom}) one d-pad Up is the Trader's row ({padOnRow}; the panel open {stillOpen}), the panel's own cursor (highlight {highlight}; the pointer stays put {pointerBefore} -> {pointerAfter}, no jump to the dim); A asks (\"{Plain(padAsked)}\")",
                    padFrom == 0 && padOnRow && stillOpen && highlight && Vector2.Distance(pointerBefore, pointerAfter) < 1 && padAsked.Length > 0);
                if (padAsked.Length > 0) yield return Press(new[] { Key.Escape });
                yield return Frames(2);
                yield return Press(new[] { Key.DownArrow }); // back on the first pack row for the keys' rows
            }
            else Report($"(c) pad: a pack row under the Trader's row ({_editor.DebugFindPacksOffers.Count} rows)", false);
            // Enter on the row: Up from the first pack row, then Enter asks; (e) Esc trades nothing.
            if (_editor.DebugFindPacksOffers.Count > 0)
            {
                yield return Press(new[] { Key.DownArrow });
                yield return Press(new[] { Key.UpArrow });
                for (int i = 0; i < 6 && !_editor.DebugFindOnTrader; i++) yield return Press(new[] { Key.UpArrow });
            }
            bool onRow = _editor.DebugFindOnTrader;
            yield return Press(new[] { Key.Enter });
            yield return Frames(2);
            var enterAsked = _editor.DebugTradeQuestion;
            yield return Shot("tokens-e-question");
            yield return Press(new[] { Key.Escape });
            yield return Frames(3);
            Report($"(e) Enter on the row (cursor on it {onRow}) asks \"{Plain(enterAsked)}\"; Esc trades nothing (tokens {profile.Tokens}, owned {profile.Collection.Owned(cardA.Code)}, DP {dpC} -> {profile.Dp}); the panel stays ({_editor.DebugFindPacksOpen})",
                onRow && Plain(enterAsked) == $"Trade {(costA == 1 ? "a Card Token" : $"{costA} Card Tokens")} for {cardA.Name}?" && profile.Tokens == 5
                && profile.Collection.Owned(cardA.Code) == ownA && profile.Dp == dpC && _editor.DebugFindPacksOpen && _editor.DebugTradeQuestion.Length == 0);
            // The button's click asks too; Cancel there trades nothing either.
            _editor.DebugTraderClick();
            yield return Frames(2);
            bool clickAsked = _editor.DebugTradeQuestion.Length > 0;
            yield return Press(new[] { Key.Escape });
            yield return Frames(2);
            Report($"(e) the trade button asks the same ({clickAsked}); cancelled, nothing traded (tokens {profile.Tokens}, owned {profile.Collection.Owned(cardA.Code)})",
                clickAsked && profile.Tokens == 5 && profile.Collection.Owned(cardA.Code) == ownA);
            // T asks, Enter trades.
            yield return Press(new[] { Key.T });
            yield return Frames(2);
            var tAsked = _editor.DebugTradeQuestion;
            yield return Press(new[] { Key.Enter });
            yield return Frames(4);
            var copies = profile.Collection.CopiesOf(cardA.Code).Where(x => !idsBefore.Contains(x.Id)).ToList();
            var commonest = printings.Commonest(cardA.Code, cardA.Alias);
            var rowAfter = _editor.DebugTraderRow;
            var detailAfter = _editor.DebugDetailText;
            var status = Plain(_editor.DebugDeck.status);
            Report($"(c) T asks (\"{Plain(tAsked)}\") and Enter trades: tokens 5 -> {profile.Tokens} (cost {costA}; spent {spentC} -> {profile.TokensSpent}), one copy more ({ownA} -> {profile.Collection.Owned(cardA.Code)}; new {copies.Count}) at {(copies.Count > 0 ? copies[0].Rarity.ToString() : "-")} (commonest {commonest}), from the shop, paid {(copies.Count > 0 ? copies[0].Paid : -1)}; DP unchanged ({dpC} -> {profile.Dp})",
                Plain(tAsked).StartsWith("Trade ") && profile.Tokens == 5 - costA && profile.TokensSpent == spentC + costA && copies.Count == 1 && profile.Collection.Owned(cardA.Code) == ownA + 1 && copies[0].Rarity == commonest
                && copies[0].Source == CopySource.Shop && copies[0].Paid == 0 && profile.Dp == dpC);
            Report($"(c) the panel rebuilt in place: its own line (\"{_editor.DebugFindPacksText.Split('\n').FirstOrDefault(l => l.StartsWith("You "))}\"), the row \"{rowAfter.side}\", the cursor still on the row ({_editor.DebugFindOnTrader}), the message \"{_editor.DebugFindPacksMessage}\"",
                _editor.DebugFindPacksOpen && _editor.DebugFindPacksText.Contains(TraderScreen.OwnLine(ownA + 1) + ".") && rowAfter.shown && rowAfter.side.Contains($"You have {5 - costA}.")
                && _editor.DebugFindOnTrader && _editor.DebugFindPacksMessage.StartsWith($"Traded {(costA == 1 ? "a Card Token" : $"{costA} Card Tokens")} for {cardA.Name}."));
            Report($"(c) the editor refreshed: the card's detail (\"{detailBefore.Replace("\n", " / ")}\" -> \"{detailAfter.Replace("\n", " / ")}\") and the status line (\"{status}\"); the save holds the copy",
                detailAfter != detailBefore && !detailAfter.Contains("Not owned") && status.StartsWith("Traded ") && status.Contains($"You now own {ownA + 1}"));
            yield return Shot("tokens-c-traded");
            yield return Press(new[] { Key.Escape });
            {
                _campaign.DebugReload();
                profile = _campaign.Profile!;
                Report($"(c) after a reload the copy and the tokens stay (owned {profile.Collection.Owned(cardA.Code)}, tokens {profile.Tokens})",
                    profile.Collection.Owned(cardA.Code) == ownA + 1 && profile.Tokens == 5 - costA);
                _editor.Close();
                yield return Frames(2);
                _campaignScreen.Open();
                yield return Frames(2);
                _campaignScreen.DebugEditDeck();
                yield return new WaitForSecondsRealtime(0.5f);
            }

            // ---- (d) disabled: too few tokens, and at 3 copies, in the Trader's words --------------------------------------
            profile.Tokens = 1;
            int costB = Cost(cardB.Code);
            yield return OpenOn(cardB);
            var rowB = _editor.DebugTraderRow;
            yield return Shot("tokens-d-too-few");
            yield return Press(new[] { Key.T });
            yield return Frames(2);
            bool askedB = _editor.DebugTradeQuestion.Length > 0;
            Report($"(d) 1 token for {cardB.Name} (costs {costB}): the row is off, \"{rowB.label}\"; T asks nothing ({askedB}) and says why (\"{_editor.DebugFindPacksMessage}\")",
                rowB.shown && !rowB.on && rowB.label == $"Can't trade: it costs {costB} Card Tokens and you have 1" && !askedB
                && _editor.DebugFindPacksMessage == $"Can't trade: it costs {costB} Card Tokens and you have 1." && profile.Tokens == 1);
            yield return Press(new[] { Key.Escape });
            profile.Tokens = 5;
            yield return OpenOn(cardC);
            var rowC = _editor.DebugTraderRow;
            yield return Shot("tokens-d-enough");
            Report($"(d) {cardC.Name} at {profile.Collection.Owned(cardC.Code)} copies: the row is off, \"{rowC.label}\" (\"{rowC.side}\")",
                rowC.shown && !rowC.on && rowC.label == "Can't trade: enough for a deck" && rowC.side.Contains("You have 5."));
            yield return Press(new[] { Key.Escape });
            // ---- (g) a copy at the Grading Desk counts as the Trader counts it: the own line, the row and a trade agree ------
            {
                var deskCard = bases.FirstOrDefault(c => profile.Collection.Owned(c.Code) == 0 && Blocked(c.Code) == null && c.Code != cardB.Code && (c.Type & CardType.Monster) != 0);
                if (deskCard == null) Report("(g) a card for the desk row", false);
                else
                {
                    profile.Collection.Add(deskCard.Code, Rarity.Common, 2, CopySource.Shop, 0, "", "");
                    profile.Collection.CopiesOf(deskCard.Code)[0].ReadyAt = profile.DuelsPlayed + 3; // 1 at the desk, 1 in hand
                    yield return OpenOn(deskCard);
                    var own2 = _editor.DebugFindPacksText.Split('\n').FirstOrDefault(l => l.StartsWith("You own")) ?? "";
                    var row2 = _editor.DebugTraderRow;
                    yield return Press(new[] { Key.T });
                    yield return Frames(2);
                    yield return Press(new[] { Key.Enter });
                    yield return Frames(4);
                    var own3 = _editor.DebugFindPacksText.Split('\n').FirstOrDefault(l => l.StartsWith("You own")) ?? "";
                    var row3 = _editor.DebugTraderRow;
                    var said3 = _editor.DebugFindPacksMessage;
                    yield return Shot("tokens-g-desk");
                    Report($"(g) 2 owned, 1 at the desk: \"{own2}\" (row on {row2.on}); traded: \"{said3}\", \"{own3}\", the row \"{row3.label}\"",
                        own2 == "You own 2 (1 at the Grading Desk) of the 3 a deck can play." && row2.on
                        && said3.Contains("You now own 3;") && own3 == "You own 3 (1 at the Grading Desk): enough for a deck, so the Trader won't trade more."
                        && !row3.on && row3.label == "Can't trade: enough for a deck");
                    yield return Press(new[] { Key.Escape });
                }
            }
            _editor.Close();
            yield return Frames(2);

            // ---- (f) a Library cup's deck: the cup's pool, as at the Library's Trader --------------------------------------
            {
                int cupAt = -1;
                CardInfo? outOfPool = null, inPool = null;
                string pool = "";
                for (int i = 0; i < _campaign.Library.Cups.Count && cupAt < 0; i++)
                {
                    var rules = _campaign.CupRules(i);
                    if (rules.Pool.Length == 0) continue;
                    var outCard = bases.FirstOrDefault(c => profile.Collection.Owned(c.Code) == 0 && Blocked(c.Code) == null && Blocked(c.Code, rules.Pool) is string w && w.StartsWith("first printed"));
                    var inCard = bases.FirstOrDefault(c => profile.Collection.Owned(c.Code) == 0 && Blocked(c.Code, rules.Pool) == null && Cost(c.Code) <= 2);
                    if (outCard == null || inCard == null) continue;
                    cupAt = i; outOfPool = outCard; inPool = inCard; pool = rules.Pool;
                }
                if (cupAt < 0 || outOfPool == null || inPool == null) Report("(f) a cup with a card out of its pool the shop's Trader would take", false);
                else
                {
                    // Opened as Edit deck does with the cup's panel shown (the campaign screen steps aside; OpenCampaignEditor).
                    _editorFromCampaign = true;
                    _campaignScreen.Close();
                    _editor.Open(profile.Deck, EditorCollection(profile.Deck), _campaign.CupRules(cupAt));
                    yield return new WaitForSecondsRealtime(0.4f);
                    yield return OpenOn(outOfPool);
                    var rowOut = _editor.DebugTraderRow;
                    var reason = TraderScreen.Reworded(Blocked(outOfPool.Code, pool)!);
                    yield return Shot("tokens-f-cup");
                    Report($"(f) editing under {_campaign.Library.Cups[cupAt].Name} (pool {pool}; the editor's {_editor.DebugTraderPool}): {outOfPool.Name} is off, \"{rowOut.label}\" (the shop's Trader would take it)",
                        _editor.DebugTraderPool == pool && rowOut.shown && !rowOut.on && rowOut.label == $"Can't trade: {reason}" && reason.StartsWith("first printed"));
                    yield return Press(new[] { Key.Escape });
                    int tokensF = profile.Tokens, costIn = Cost(inPool.Code);
                    yield return OpenOn(inPool);
                    bool onIn = _editor.DebugTraderRow.on;
                    yield return Press(new[] { Key.T });
                    yield return Frames(2);
                    yield return Press(new[] { Key.Enter });
                    yield return Frames(4);
                    Report($"(f) {inPool.Name}, out by the cup's month: on ({onIn}) and traded (tokens {tokensF} -> {profile.Tokens}, owned {profile.Collection.Owned(inPool.Code)})",
                        onIn && profile.Tokens == tokensF - costIn && profile.Collection.Owned(inPool.Code) == 1);
                    yield return Press(new[] { Key.Escape });
                    _editor.Close();
                    yield return Frames(2);
                }
            }
            Report($"(tokens) no DP moved in the Card Trader rows ({dpC} -> {profile.Dp})", profile.Dp == dpC);
            if (_campaignScreen.IsOpen) _campaignScreen.Close();
        }

        /// <summary>
        /// JAK-43's rows in -editorcheck (ALBUM-NEXT-UI 11; the shared Find in packs panel): Open in Album on the reading view's
        /// tab bar (off for a card you don't own) and key A; the Album over the editor on that card's pocket, Back reading
        /// "Back to deck"; Esc, B and Back to deck coming back to the editor exactly as it was; the panel's hint on the Trader's
        /// row, no tooltip on a disabled Trader button, and a trade that completes a set said in the panel.
        /// </summary>
        private IEnumerator EditorAlbumRows(Action<string, bool> report, Func<string, IEnumerator> Shot, Func<Key[], IEnumerator> Press,
            Func<int, IEnumerator> Frames, Func<GamepadButton, IEnumerator> PadPress)
        {
            void Report(string what, bool ok) => report("JAK-43: " + what, ok);
            var profile = _campaign.Profile!;
            var album = _album;
            if (_editor.IsOpen) _editor.Close();
            var owned = profile.Collection.Codes.Select(code => _cardPack!.Get(code)).FirstOrDefault(k => k != null && k.Alias == 0 && (k.Type & CardType.Monster) != 0);
            var notOwned = _cardPack!.All.FirstOrDefault(k => k.Alias == 0 && k.Code < 100000000 && profile.Collection.Owned(k.Code) == 0);
            if (owned == null || notOwned == null) { Report("an owned and an unowned card", false); yield break; }

            // ---- The Album's first-open scene over the editor: its Enters advance the story, never the editor -------------------
            AlbumScreen.DebugSkipCoverMoment = false;
            AlbumScreen.DebugNewSession();
            profile.AlbumOpened = false;
            profile.Seen.Remove("album-gift");
            _campaign.Save();
            _campaignScreen.Open();
            yield return Frames(3);
            _campaignScreen.DebugEditDeck();
            yield return new WaitForSecondsRealtime(0.5f);
            _editor.DebugShow(owned);
            yield return Frames(2);
            // No reading view: the focus is on the results, where an Enter that reached the editor would add a card.
            var beforeScene = _editor.DebugEditorState;
            yield return Press(new[] { Key.A });
            yield return Frames(3);
            bool sceneOpen = _storyScreen.IsOpen;
            int enters = 0;
            for (int i = 0; i < 30 && _storyScreen.IsOpen; i++) { yield return Press(new[] { Key.Enter }); enters++; yield return Frames(2); }
            for (int i = 0; i < 20 && _storyScreen.IsOpen; i++) { _storyScreen.DebugAdvance(); yield return Frames(2); }
            if (_storyScreen.IsOpen) _storyScreen.DebugFinish();
            yield return Frames(4);
            var duringScene = _editor.DebugEditorState;
            Report($"A on a save that never opened the Album: Gus's scene plays over the editor ({sceneOpen}); its {enters} Enters add no card and touch nothing (deck {duringScene.deck == beforeScene.deck}, unsaved {duringScene.dirty}, focus {duringScene.focus}); then the Album opens on the card ({album.IsOpen && album.FromEditor}, tab {album.DebugTab})",
                sceneOpen && enters > 0 && duringScene.Equals(beforeScene) && album.IsOpen && album.FromEditor && album.DebugTab == AlbumScreen.Tab.Cards);
            yield return Shot("album-first-open-over-editor");
            yield return Press(new[] { Key.Escape });
            yield return Frames(3);
            Report($"...and Esc puts the editor back as it was ({_editor.DebugEditorState.Equals(beforeScene)}, focus {_editor.DebugEditorState.focus})", !album.IsOpen && _editor.IsOpen && _editor.DebugEditorState.Equals(beforeScene));
            _editor.Close();
            yield return Frames(2);
            if (_campaignScreen.IsOpen) _campaignScreen.Close();
            AlbumScreen.DebugSkipCoverMoment = true;
            profile.AlbumOpened = true;
            profile.AlbumLastSeen = profile.Collection.All.Select(x => x.Id).DefaultIfEmpty(0).Max();
            _campaign.Save();
            _campaignScreen.Open();
            yield return Frames(3);
            _campaignScreen.DebugEditDeck();
            yield return new WaitForSecondsRealtime(0.5f);

            // The reading view's tab bar: Open in Album, and its tooltip; off for a card you don't own.
            _editor.DebugShow(notOwned);
            yield return Frames(2);
            _editor.DebugReading();
            yield return Frames(2);
            var off = _editor.DebugAlbumButton;
            Report($"the reading view of a card you don't own: Open in Album shown ({off.shown}) and off ({!off.on}), its tooltip \"{off.tip}\"", off.shown && !off.on && off.tip == "You don't own a copy yet.");
            yield return Press(new[] { Key.A });
            yield return Frames(2);
            Report($"A on it opens no Album ({album.IsOpen})", !album.IsOpen && _editor.IsOpen);
            yield return Press(new[] { Key.Escape });
            _editor.DebugShow(owned);
            yield return Frames(2);
            _editor.DebugReading();
            yield return Frames(2);
            var on = _editor.DebugAlbumButton;
            var buttons = _editor.DebugReadingButtons;
            Report($"the reading view of a card you own: Open in Album on ({on.on}), its tooltip \"{on.tip}\"; the buttons {string.Join(", ", buttons)}",
                on.shown && on.on && on.tip == "This card's pocket in your Album. (A)" && buttons.Contains("Open in Album"));
            yield return Shot("album-link-button");
            var before = _editor.DebugEditorState;
            yield return Press(new[] { Key.A });
            yield return Frames(4);
            var pocket = album.DebugCursorPocket;
            Report($"A: the Album over the editor ({album.IsOpen}, the editor open {_editor.IsOpen}) on Cards ({album.DebugTab}) at {owned.Name}'s pocket ({pocket.code}); Back reads \"{album.DebugBackLabel}\"; search empty (\"{album.DebugSearchText}\"); no closed cover",
                album.IsOpen && _editor.IsOpen && album.FromEditor && album.DebugTab == AlbumScreen.Tab.Cards && pocket.code == Banlist.BaseCode(owned.Code, _cardPack)
                && album.DebugBackLabel == "Back to deck" && album.DebugSearchText == "" && !album.DebugCoverShown);
            yield return Shot("album-from-editor");
            yield return Press(new[] { Key.Escape });
            yield return Frames(3);
            var afterEsc = _editor.DebugEditorState;
            Report($"Esc closes the Album and the editor is as it was (reading {afterEsc.reading == before.reading}, tab {afterEsc.copiesTab == before.copiesTab}, selected {afterEsc.selected == before.selected}, search {afterEsc.search == before.search}; reading view open {_editor.DebugReadingOpen})",
                !album.IsOpen && _editor.IsOpen && afterEsc.Equals(before) && _editor.DebugReadingOpen);
            yield return Shot("album-back-in-editor");
            // The tab bar's button itself, then the pad's B.
            _editor.DebugAlbumClick();
            yield return Frames(4);
            bool clicked = album.IsOpen && album.FromEditor;
            yield return PadPress(GamepadButton.East);
            yield return Frames(3);
            Report($"the Open in Album button opens it too ({clicked}); the pad's B closes it back to the editor ({!album.IsOpen && _editor.IsOpen && _editor.DebugReadingOpen})",
                clicked && !album.IsOpen && _editor.IsOpen && _editor.DebugReadingOpen);
            // A on the selected card (no reading view), and the header's Back to deck.
            yield return Press(new[] { Key.Escape });
            yield return Frames(2);
            var sel = _editor.DebugEditorState;
            yield return Press(new[] { Key.A });
            yield return Frames(4);
            bool openSel = album.IsOpen && album.DebugCursorPocket.code == Banlist.BaseCode(owned.Code, _cardPack);
            album.DebugBack();
            yield return Frames(3);
            Report($"A with no reading view: the Album on the selected card ({openSel}); Back to deck returns to the editor as it was ({_editor.DebugEditorState.Equals(sel)})",
                openSel && !album.IsOpen && _editor.IsOpen && !_editor.DebugReadingOpen && _editor.DebugEditorState.Equals(sel));
            // ---- A pack bought in the Album over the editor: the shop's question and opening own the keys -----------------------
            {
                var sale = (_campaign.Shelves()?.OnSale ?? new List<PackSet>()).Where(st => st.Pool.Count > 0).SelectMany(st => st.Pool.Values.SelectMany(x => x)).Distinct()
                    .Select(k => _cardPack.Get(k)).FirstOrDefault(k => k != null && k.Alias == 0 && profile.Collection.Owned(k.Code) == 0);
                if (sale == null) Report("a card in a pack on sale", false);
                else
                {
                    DebugAtLeastDp(profile, 50_000);
                    _editor.DebugShow(owned);
                    yield return Frames(2);
                    _editor.DebugReading();
                    yield return Frames(2);
                    var beforeBuy = _editor.DebugEditorState;
                    int dpBuy = profile.Dp;
                    yield return Press(new[] { Key.A });
                    yield return Frames(4);
                    album.DebugOpenFind(sale.Code);
                    yield return Frames(3);
                    bool asked = album.DebugFindBuy();
                    yield return Frames(3);
                    yield return Press(new[] { Key.Escape }); // "Not now" on the shop's question
                    yield return Frames(3);
                    var declined = _editor.DebugEditorState;
                    bool backInAlbum = album.IsOpen;
                    yield return Press(new[] { Key.Escape }); // the panel
                    yield return Press(new[] { Key.Escape }); // the Album
                    yield return Frames(3);
                    Report($"a declined buy in the Album over the editor: Esc on the shop's question stays with it (the Album back {backInAlbum}); the editor untouched (deck {declined.deck == beforeBuy.deck}, reading view {declined.reading == beforeBuy.reading}), no DP ({dpBuy} -> {profile.Dp}), no refresh asked ({!album.BoughtHere})",
                        asked && backInAlbum && declined.Equals(beforeBuy) && profile.Dp == dpBuy && !album.BoughtHere && _editor.IsOpen && _editor.DebugEditorState.Equals(beforeBuy));
                    yield return Press(new[] { Key.A });
                    yield return Frames(4);
                    album.DebugOpenFind(sale.Code);
                    yield return Frames(3);
                    album.DebugFindBuy();
                    yield return Frames(3);
                    yield return Press(new[] { Key.Enter }); // Buy on the question
                    yield return Frames(3);
                    yield return _shop.DebugRevealAll();
                    yield return new WaitForSecondsRealtime(0.6f);
                    for (int i = 0; i < 3; i++) yield return Press(new[] { Key.Enter });
                    var duringBuy = _editor.DebugEditorState;
                    yield return Press(new[] { Key.Escape }); // Done
                    yield return Frames(3);
                    bool afterDone = album.IsOpen;
                    yield return Press(new[] { Key.Escape }); // the panel
                    yield return Press(new[] { Key.Escape }); // the Album
                    yield return Frames(3);
                    var afterBuy = _editor.DebugEditorState;
                    Report($"a pack bought in the Album over the editor ({beforeBuy.deck.Split(':')[0]} deck): Enters on the question and the opening add no card (deck {duringBuy.deck == beforeBuy.deck}), Done goes back to the Album ({afterDone}), and closing it the editor is as left (deck {afterBuy.deck == beforeBuy.deck}, unsaved {afterBuy.dirty}, reading view {afterBuy.reading == beforeBuy.reading}, focus {afterBuy.focus}); DP {dpBuy} -> {profile.Dp}",
                        duringBuy.deck == beforeBuy.deck && afterDone && afterBuy.deck == beforeBuy.deck && afterBuy.dirty == beforeBuy.dirty && afterBuy.reading == beforeBuy.reading
                        && afterBuy.copiesTab == beforeBuy.copiesTab && afterBuy.focus == beforeBuy.focus && profile.Dp < dpBuy && _editor.IsOpen && !album.IsOpen);
                    yield return Shot("album-bought-over-editor");
                    yield return Press(new[] { Key.Escape }); // the reading view
                }
            }
            // A with no card picked, and on a card you don't own; A with the More panel open; the pad's legend after a trip.
            {
                _editor.DebugNoSelection();
                yield return Frames(2);
                yield return Press(new[] { Key.A });
                var none = _editor.DebugStatusLine;
                _editor.DebugShow(notOwned);
                yield return Frames(2);
                yield return Press(new[] { Key.A });
                var notMine = _editor.DebugStatusLine;
                Report($"A with no card: \"{none}\"; on a card you don't own: \"{notMine}\"; no Album ({album.IsOpen})",
                    none == "Pick a card first, then press A." && notMine == "You don't own a copy yet." && !album.IsOpen);
                _editor.DebugShow(owned);
                yield return Frames(2);
                _editor.ControllerMore();
                yield return Frames(2);
                bool more = _editor.DebugMoreOpen;
                yield return Press(new[] { Key.A });
                bool openedOverMore = album.IsOpen;
                if (album.IsOpen) album.Close();
                _editor.ControllerMore();
                yield return Frames(2);
                Report($"A with the More panel open opens no Album (More {more}, Album {openedOverMore})", more && !openedOverMore);
                var legend = ControllerSupport.Legend;
                yield return Press(new[] { Key.A });
                yield return Frames(3);
                yield return Press(new[] { Key.Escape });
                yield return Frames(3);
                Report($"the pad's legend is the editor's again after the Album (\"{(ControllerSupport.Legend ?? "none").Substring(0, Math.Min(30, (ControllerSupport.Legend ?? "none").Length))}...\")",
                    !string.IsNullOrEmpty(legend) && ControllerSupport.Legend == legend && !album.IsOpen);
            }
            // A trade in the Album's Find in packs over the editor: closing the Album refreshes the editor's counts.
            {
                var printingsT = CardFoil.Printings!;
                var two = profile.Collection.Codes.Select(code => _cardPack.Get(code)).FirstOrDefault(k => k != null && k.Alias == 0 && profile.Collection.Owned(k.Code) == 1
                    && CardTrader.Blocked(k.Code, profile, _campaign.ShopYear, printingsT, _cardPack) == null && CardTrader.Cost(k.Code, printingsT, _cardPack) <= 3);
                if (two == null) Report("a card owned once the Trader takes", false);
                else
                {
                    profile.Tokens = 5;
                    _editor.DebugShow(two);
                    yield return Frames(2);
                    var detail0 = _editor.DebugDetailText;
                    yield return Press(new[] { Key.A });
                    yield return Frames(4);
                    album.DebugOpenFind(two.Code);
                    yield return Frames(3);
                    yield return Press(new[] { Key.T });
                    yield return Frames(2);
                    yield return Press(new[] { Key.Enter });
                    yield return Frames(4);
                    yield return Press(new[] { Key.Escape }); // the panel
                    yield return Press(new[] { Key.Escape }); // the Album
                    yield return Frames(3);
                    var detail1 = _editor.DebugDetailText;
                    Report($"a trade in the Album over the editor ({profile.Collection.Owned(two.Code)} owned now): back in the editor its card reads the new count (\"{detail0.Split('\n').FirstOrDefault(l => l.Contains("own"))}\" -> \"{detail1.Split('\n').FirstOrDefault(l => l.Contains("own"))}\")",
                        !album.IsOpen && _editor.IsOpen && profile.Collection.Owned(two.Code) == 2 && detail1 != detail0 && detail1.Contains("2"));
                }
            }
            // The Album opened from the campaign afterwards: plain Back again.
            _editor.Close();
            yield return Frames(2);
            _campaignScreen.Close();
            _album.Open();
            yield return Frames(3);
            Report($"opened the usual way, its Back reads \"{album.DebugBackLabel}\"", album.DebugBackLabel == "Back" && !album.FromEditor);
            album.Close();
            yield return Frames(2);
            if (_campaignScreen.IsOpen) _campaignScreen.Close();

            // ---- The shared Find in packs panel: the hint on the Trader's row, a disabled button's tooltip, a set completed ----
            var printings = CardFoil.Printings!;
            int year = _campaign.ShopYear;
            profile.Tokens = 5;
            PackSet? target = null;
            uint last = 0;
            foreach (var set in (_campaign.Shelves()?.OnSale ?? new List<PackSet>()).Where(st => st.Pool.Count > 0 && _campaign.SetProgress(st).total > 0).OrderBy(st => st.Pool.Values.SelectMany(x => x).Distinct().Count()))
            {
                if (profile.SetsDone.ContainsKey(set.Info.Code)) continue;
                var lastCode = set.Pool.Values.SelectMany(x => x).Distinct().FirstOrDefault(k => profile.Collection.Owned(k) == 0 && CardTrader.Blocked(k, profile, year, printings, _cardPack) == null && CardTrader.Cost(k, printings, _cardPack) <= 5);
                if (lastCode == 0) continue;
                target = set;
                last = lastCode;
                foreach (var pair in set.Pool) foreach (var k in pair.Value.Distinct()) if (k != lastCode && profile.Collection.Owned(k) == 0) profile.Collection.Add(k, pair.Key, 7, CopySource.Pack, 10, "", "");
                break;
            }
            _campaign.Save();
            _campaignScreen.Open();
            yield return Frames(3);
            _campaignScreen.DebugEditDeck();
            yield return new WaitForSecondsRealtime(0.5f);
            if (target == null || _cardPack.Get(last) is not CardInfo lastInfo) Report("a set on sale to finish with one trade", false);
            else
            {
                _editor.DebugShow(lastInfo);
                yield return Frames(2);
                _editor.DebugOpenFindPacks();
                yield return Frames(3);
                var hintPack = _editor.DebugFindPacksHint;
                yield return Press(new[] { Key.UpArrow });
                var hintTrader = _editor.DebugFindPacksHint;
                Report($"the editor's panel hint follows the cursor: \"{hintPack}\", then on the Trader's row \"{hintTrader}\"",
                    hintPack.Contains("Enter buy") && _editor.DebugFindOnTrader && hintTrader.Contains("Enter or T trade") && !hintTrader.Contains("Enter buy"));
                yield return Press(new[] { Key.T });
                yield return Frames(2);
                yield return Press(new[] { Key.Enter });
                yield return Frames(5);
                var msg = _editor.DebugFindPacksMessage;
                var lines = msg.Split('\n');
                Report($"a trade that completes {target.Info.Name} says so in the editor's panel, its second line (\"{Regex.Replace(msg, "<.*?>", "").Replace("\n", " / ")}\")",
                    lines.Length == 2 && lines[0].StartsWith("Traded ") && lines[1].Length > 0 && profile.SetsDone.ContainsKey(target.Info.Code) && _editor.DebugFindPacksOpen);
                yield return Shot("tokens-set-complete");
                yield return Press(new[] { Key.Escape });
            }
            profile.Tokens = 1;
            var dear = _cardPack.All.Where(k => k.Alias == 0 && k.Code < 100000000 && profile.Collection.Owned(k.Code) == 0).FirstOrDefault(k => CardTrader.Cost(k.Code, printings, _cardPack) >= 2);
            if (dear != null)
            {
                _editor.DebugShow(dear);
                yield return Frames(2);
                _editor.DebugOpenFindPacks();
                yield return Frames(3);
                var row = _editor.DebugTraderRow;
                Report($"a disabled Trader button shows its reason (\"{row.label}\") with no tooltip over it ({_editor.DebugTraderTip})", row.shown && !row.on && !_editor.DebugTraderTip);
                yield return Press(new[] { Key.Escape });
            }
            _editor.Close();
            yield return Frames(2);
            if (_campaignScreen.IsOpen) _campaignScreen.Close();
        }
    }
}
#endif

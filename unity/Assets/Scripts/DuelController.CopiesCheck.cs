#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-copiescheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;): keep every version and choose which copy plays
    /// (docs/dev/KEEP-COPIES-SPEC-2026-11-28.md, JAK-38, Part U; KEEP-COPIES-UI-2026-11-28.md). Through a test keyboard: the
    /// editor's Copies button and C, the Your copies tab's rows and − / +, a pick as a deck edit (the Save dot, Undo / Redo,
    /// saved in the deck's #pins, through a reopen and a sort), picks trimmed when the deck has fewer slots, the tile chips,
    /// the amber line and note rows when a picked copy is at the desk or gone (and Clear), the own line and the card detail's
    /// versions, hidden on a loaner and in free play; Sell spares at the Grading Desk and Moth's van (the confirm's total is
    /// the DP the "sell" ledger gained; slabs, gifts, desk, picked and deck-needed copies stay), the Spares only chip; a
    /// single-copy shop's refusal; the Trader's words; a structure deck bought twice; a Prize Pack's NEW VERSION and 4TH COPY
    /// badges; and last, a campaign duel playing the picked copy. Each step fails on the build before JAK-38's Part U.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator CopiesCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int bad = 0;
            void Report(string what, bool ok) { if (!ok) bad++; Debug.Log($"copies check: {(ok ? "ok  " : "FAIL")} {what}"); }
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"copies-{name}.png"));
                yield return TextRule($"copies-{name}", Report, EditorShotFloor, folder); // (S2-5)
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1.5f);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mods") < 0)
            {
                Report("needs -mods <empty folder> (it saves a campaign and decks there)", false);
                Application.Quit();
                yield break;
            }
            Debug.Log($"copies check: window {Screen.width}x{Screen.height}");
            var keys = InputSystem.AddDevice<Keyboard>("CopiesCheckKeys");
            var pad = InputSystem.AddDevice<Gamepad>("CopiesCheckPad");
            IEnumerator Pad(GamepadButton button)
            {
                pad.MakeCurrent();
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                for (int i = 0; i < 3; i++) yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                for (int i = 0; i < 3; i++) yield return null;
            }
            IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
            IEnumerator Press(params Key[] held)
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState(held));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return Frames(2);
            }
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            uint Base(uint code) => Banlist.BaseCode(code, _cardPack!);

            // ==== A campaign, and a card of the starter deck with many versions =============================================
            _campaign.Start(CampaignState.Starters[0]);
            var profile = _campaign.Profile!;
            var c = profile.Collection;
            var deckName = profile.Deck;
            var deck = _library.Load(deckName);
            var texts = _campaign.Texts;
            uint x = deck.Main.GroupBy(Base).Where(g => g.Count() == 3 && !texts.Timeline(g.Key).Any(r => r.Collectible)).Select(g => g.Key).FirstOrDefault();
            var xInfo = _cardPack!.Get(x);
            if (x == 0 || xInfo == null)
            {
                Report($"the starter deck {deckName} has a card at 3 with one text", false);
                Application.Quit();
                yield break;
            }
            CardCopy Add(uint code, Rarity rarity, int grade, int paid, int slab = 0, string set = "TST-001", CopySource source = CopySource.Pack)
            {
                var copy = new CardCopy
                {
                    Code = code, Rarity = rarity, Grade = grade, Slab = slab, Floor = slab, Seed = (uint)(c.NextId * 7919 + 17), Id = c.NextId++,
                    Source = source, Paid = paid, Set = set, Printed = "2002-03",
                };
                c.Insert(copy);
                return copy;
            }
            var sr = Add(x, Rarity.SecretRare, 9, 400, set: "TST-002");
            var ur = Add(x, Rarity.UltraRare, 8, 300, set: "TST-003");
            var slab = Add(x, Rarity.Rare, 9, 250, slab: 9, set: "TST-004");
            var low = Add(x, Rarity.Common, 5, 20, set: "TST-005");
            _campaign.Save();
            var bestFirst = c.Assign(deck, _cardPack, usePins: false);
            Report($"the setup: {xInfo.Name} ×3 in {deckName}; you own {c.Owned(x)} copies in {c.Versions(x).Count} versions; best-first never plays the worn Common (#{low.Id})",
                c.Versions(x).Count >= 5 && bestFirst.All(p => p == null || p.Id != low.Id));

            // ==== The editor: the button, C, the tab ==========================================================================
            _editor.Open(deckName, EditorCollection(deckName), (string?)null);
            yield return new WaitForSecondsRealtime(0.5f);
            _editor.DebugDetail(xInfo);
            yield return Frames(2);
            var button = _editor.DebugCopiesButton;
            Report($"the campaign editor's left column has the Copies button, on with a card picked ({button.shown}, {button.on})", button.shown && button.on);
            var detailBefore = _editor.DebugDetailText;
            Report($"the detail's own line names the versions (\"{detailBefore.Replace("\n", " / ")}\")", detailBefore.Contains($"own {c.Count(x)} · {c.CopiesOf(x).Select(c.KeyOf).Distinct().Count()} versions"));
            var listed = _editor.DebugCardDetail.DebugCopiesShown.Split('\n');
            int versions = c.CopiesOf(x).Select(k => k.IsSlab ? $"s{k.Id}" : c.KeyOf(k).ToString()).Distinct().Count();
            // (Stage 2: the editor's printing box ends "+{n} version{s} · {copies} copies"; the duel keeps "and {n} more versions".)
            string moreLine = $"+{versions - 2} version{(versions - 2 == 1 ? "" : "s")} · {c.Owned(x)} copies";
            Report($"the card detail lists 2 versions and \"{moreLine}\" (\"{string.Join(" / ", listed)}\")",
                listed.Length == 3 && listed[2] == moreLine);
            yield return Press(Key.C);
            yield return Frames(3);
            var rows = _editor.DebugCopiesRows();
            var words = _editor.DebugCopiesWords;
            var facts = _editor.DebugReadingFacts;
            Report($"C opens the reading view on Your copies ({_editor.DebugCopiesTab}): {rows.Count} version rows, \"{words.count}\", \"{words.bottom}\"; hint \"{facts.hint}\"",
                _editor.DebugCopiesTab && rows.Count == versions && words.count == "0 of 3 picked" && words.bottom == "Unpicked slots play your best copies."
                && facts.hint == "Up/Down choose · Left/Right fewer/more · C card text · Esc close");
            Report($"the facts line reads the totals (\"{facts.facts.Split('\n')[0]}\")",
                facts.facts.StartsWith($"You own {c.Owned(x)} in {c.Versions(x).Count} versions.") && facts.facts.Contains("This deck plays 3."));
            Report($"the slab's row comes first and each row has its count (\"{rows.FirstOrDefault()}\")", rows.Count > 0 && rows[0].Contains("Grade 9") && rows[0].Contains("slab") && rows.All(r => r.Contains("×")));
            yield return Shot("tab");
            // C again: the card text; and back.
            yield return Press(Key.C);
            bool textTab = !_editor.DebugCopiesTab && _editor.DebugReadingOpen;
            yield return Press(Key.C);
            Report($"C switches the tab (card text {textTab}, then copies again {_editor.DebugCopiesTab})", textTab && _editor.DebugCopiesTab);

            // ---- A pick by keys: Down to the worn Common's row, Right --------------------------------------------------------
            int lowRow = rows.FindIndex(r => r.Contains("TST-005"));
            for (int i = _editor.DebugCopiesCursor; i < lowRow; i++) yield return Press(Key.DownArrow);
            int cursorAt = _editor.DebugCopiesCursor;
            yield return Press(Key.RightArrow);
            yield return Frames(2);
            var picks = _editor.DebugPicks(x);
            var assigned = _editor.DebugAssigned;
            int lowSlot = assigned.FindIndex(p => p != null && p.Id == low.Id);
            var chips = _editor.DebugPickChips();
            rows = _editor.DebugCopiesRows();
            Report($"Down to the worn Common's row ({cursorAt} of {lowRow}), Right picks it: picks [{string.Join(",", picks)}], it plays slot {lowSlot}, its tile ✓ ({(chips.TryGetValue(lowSlot, out var ch) ? ch : "none")}), "
                   + $"the row \"{(lowRow >= 0 && lowRow < rows.Count ? rows[lowRow] : "")}\", \"{_editor.DebugCopiesWords.count}\"",
                cursorAt == lowRow && picks.SequenceEqual(new[] { low.Id }) && lowSlot >= 0 && chips.GetValueOrDefault(lowSlot) == "✓" && chips.Count == 1
                && rows[lowRow].Contains("plays 1") && _editor.DebugCopiesWords.count == "1 of 3 picked");
            Report($"a pick is a deck edit: the Save dot ({_editor.DebugUnsavedMark}), the deck's #pins ({_editor.DebugDeck.deck.Note(CopyPins.NoteKey)})",
                _editor.DebugUnsavedMark && _editor.DebugDeck.deck.Note(CopyPins.NoteKey) == $"{x}:0:{low.Id}");
            yield return Shot("picked");
            // Right again on a ×1 row: + is off (all its copies picked); Enter there takes it back to 0, and Enter again picks it.
            yield return Press(Key.Enter);
            bool toggledOff = _editor.DebugPicks(x).Count == 0;
            yield return Press(Key.Enter);
            Report($"Enter on a ×1 row toggles its pick (off {toggledOff}, on again {_editor.DebugPicks(x).SequenceEqual(new[] { low.Id })})", toggledOff && _editor.DebugPicks(x).SequenceEqual(new[] { low.Id }));
            yield return Press(Key.Escape);
            Report("Esc closes the reading view", !_editor.DebugReadingOpen);
            var detail = _editor.DebugDetailText;
            Report($"the detail says the pick (\"{detail.Split('\n')[0]}\")", detail.StartsWith("In deck: 3 · 1 picked"));
            yield return Shot("tile-chip");

            // ---- Undo / Redo, Save, reopen, Sort -----------------------------------------------------------------------------
            yield return Press(Key.LeftCtrl, Key.Z);
            bool undone = _editor.DebugPicks(x).Count == 0 && _editor.DebugPickChips().Count == 0;
            yield return Press(Key.LeftCtrl, Key.Y);
            Report($"Ctrl+Z undoes the pick ({undone}), Ctrl+Y redoes it ({string.Join(",", _editor.DebugPicks(x))})", undone && _editor.DebugPicks(x).SequenceEqual(new[] { low.Id }));
            yield return Press(Key.LeftCtrl, Key.S);
            yield return Frames(2);
            var file = File.ReadAllText(Path.Combine(_library.OwnFolder, deckName + ".ydk"));
            Report($"Save writes the pick into the deck file (#pins {x}:0:{low.Id}: {file.Contains($"#pins {x}:0:{low.Id}")}) and the dot goes ({_editor.DebugUnsavedMark})",
                file.Contains($"#pins {x}:0:{low.Id}") && !_editor.DebugUnsavedMark);
            _editor.Close();
            yield return Frames(2);
            _editor.Open(deckName, EditorCollection(deckName), (string?)null);
            yield return new WaitForSecondsRealtime(0.4f);
            bool reopened = _editor.DebugPicks(x).SequenceEqual(new[] { low.Id }) && _editor.DebugAssigned.Any(p => p != null && p.Id == low.Id);
            var sortAt = _editor.DebugButtonOnScreen("Sort");
            _editor.DebugSort();
            yield return Frames(2);
            var sortedSlot = _editor.DebugAssigned.FindIndex(p => p != null && p.Id == low.Id);
            Report($"the pick survives the reopen ({reopened}) and a Sort (it plays slot {sortedSlot}, chip {_editor.DebugPickChips().GetValueOrDefault(sortedSlot)})",
                reopened && sortedSlot >= 0 && _editor.DebugPickChips().GetValueOrDefault(sortedSlot) == "✓" && _editor.DebugPicks(x).SequenceEqual(new[] { low.Id }));

            // ---- Fewer slots than picks: the latest picks drop, and Undo brings them back ------------------------------------
            _editor.DebugDetail(xInfo);
            _editor.DebugOpenCopies();
            yield return Frames(2);
            rows = _editor.DebugCopiesRows();
            int urRow = rows.FindIndex(r => r.Contains("TST-003"));
            bool second = _editor.DebugCopiesPress(urRow, plus: true);
            var two = _editor.DebugPicks(x).ToList();
            _editor.DebugCloseReading();
            _editor.DebugRemoveCard(x);
            _editor.DebugRemoveCard(x);
            yield return Frames(2);
            var trimmed = _editor.DebugPicks(x).ToList();
            var status = Plain(_editor.DebugDeck.status);
            Report($"with 2 picks ({string.Join(",", two)}; + pressed {second}) and the deck down to 1 {xInfo.Name}, the latest pick drops: [{string.Join(",", trimmed)}], \"{status}\"",
                second && two.SequenceEqual(new[] { low.Id, ur.Id }) && trimmed.SequenceEqual(new[] { low.Id }) && status.EndsWith($"{xInfo.Name}: 1 pick dropped: the deck has 1 now."));
            yield return Shot("trimmed");
            _editor.DebugRemoveCard(x); // the last one: the card is out of the deck
            yield return Frames(2);
            var outStatus = Plain(_editor.DebugDeck.status);
            Report($"removing the last {xInfo.Name} clears its picks ([{string.Join(",", _editor.DebugPicks(x))}]): \"{outStatus}\"",
                _editor.DebugPicks(x).Count == 0 && outStatus.EndsWith($"{xInfo.Name}: picks cleared (it's out of the deck).") && !outStatus.Contains("the deck has 0"));
            for (int i = 0; i < 4; i++) yield return Press(Key.LeftCtrl, Key.Z);
            Report($"Undo puts the cards and the pick back ({string.Join(",", _editor.DebugPicks(x))}; {_editor.DebugDeck.deck.Main.Count(k => Base(k) == x)} {xInfo.Name})",
                _editor.DebugPicks(x).SequenceEqual(new[] { low.Id }) && _editor.DebugDeck.deck.Main.Count(k => Base(k) == x) == 3);
            _editor.Close(); // (unsaved: the file keeps the one pick)
            yield return Frames(2);

            // ==== A picked copy at the desk, then gone =======================================================================
            low.ReadyAt = profile.DuelsPlayed + 3;
            _editor.Open(deckName, EditorCollection(deckName), (string?)null);
            yield return new WaitForSecondsRealtime(0.4f);
            _editor.DebugDetail(xInfo);
            yield return Frames(2);
            detail = _editor.DebugDetailText;
            var awayChips = _editor.DebugPickChips();
            bool fellBack = _editor.DebugAssigned.Count(p => p != null && Base(p.Code) == x) == 3 && _editor.DebugAssigned.All(p => p == null || p.Id != low.Id);
            Report($"a picked copy at the desk: \"{detail.Split('\n').FirstOrDefault(l => l.Contains("Picked"))}\", an amber ! on its tile ({string.Join(",", awayChips.Select(k => $"{k.Key}{k.Value}"))}), its slot plays your next best ({fellBack})",
                detail.Contains("Picked copy away: playing your next best.") && awayChips.Values.Count(v => v == "!") == 1 && fellBack);
            _editor.DebugOpenCopies();
            yield return Frames(2);
            var lines = _editor.DebugCopiesLines();
            Report($"the tab's note row says it's at the desk (\"{lines.FirstOrDefault()}\") and its group is AT THE GRADING DESK", lines.FirstOrDefault() == "! 1 picked copy is at the Grading Desk. Its slot plays your next best until it's back."
                && lines.Any(l => l.StartsWith("# AT THE GRADING DESK")));
            Report($"the facts box under the tab never overlaps its list, bottom line or Clear picks (overlap {_editor.DebugFactsOverlap()}; facts \"{_editor.DebugReadingFacts.facts.Split('\n')[0]}\")",
                _editor.DebugCopiesTab && !_editor.DebugFactsOverlap());
            yield return Shot("away");
            _editor.Close();
            low.ReadyAt = 0;
            int sellLow = SellDesk.Sell(profile, low, _campaign.NeededByDecksNow());
            _campaign.Save();
            _editor.Open(deckName, EditorCollection(deckName), (string?)null);
            yield return new WaitForSecondsRealtime(0.4f);
            _editor.DebugDetail(xInfo);
            yield return Frames(2);
            detail = _editor.DebugDetailText;
            Report($"sold at the desk ({sellLow} DP), the pick reads gone (\"{detail.Split('\n').FirstOrDefault(l => l.Contains("Picked"))}\") and an amber ! stays",
                sellLow > 0 && detail.Contains("Picked copy gone: playing your next best.") && _editor.DebugPickChips().Values.Count(v => v == "!") == 1);
            yield return Press(Key.C);
            yield return Frames(2);
            rows = _editor.DebugCopiesRows();
            Report($"the gone note row is the cursor's first stop with Clear (\"{rows.FirstOrDefault()}\", cursor {_editor.DebugCopiesCursor})",
                rows.FirstOrDefault()?.StartsWith("! 1 picked copy is gone (sold or staked). Its slot plays your next best.") == true && rows[0].EndsWith("Clear"));
            yield return Shot("gone");
            // Up to the note, Enter: Clear.
            for (int i = 0; i < 12; i++) yield return Press(Key.UpArrow);
            yield return Press(Key.Enter);
            Report($"Enter on the note clears the gone pick ({string.Join(",", _editor.DebugPicks(x))}): \"{_editor.DebugCopiesWords.bottom}\"",
                _editor.DebugPicks(x).Count == 0 && _editor.DebugCopiesWords.bottom == "Cleared 1 gone pick.");
            yield return Press(Key.Escape);
            yield return Press(Key.LeftCtrl, Key.S); // (the Clear is a deck edit: saved, or the file keeps the gone pick)
            // A new worn copy, picked for the duel at the end, and saved.
            var worn = Add(x, Rarity.Common, 4, 15, set: "TST-006");
            _editor.Close();
            _editor.Open(deckName, EditorCollection(deckName), (string?)null);
            yield return new WaitForSecondsRealtime(0.4f);
            _editor.DebugDetail(xInfo);
            _editor.DebugOpenCopies();
            yield return Frames(2);
            rows = _editor.DebugCopiesRows();
            _editor.DebugCopiesPress(rows.FindIndex(r => r.Contains("TST-006")), plus: true);
            // (Every slot picked: + is off on every other row; a keyboard + there says why.)
            _editor.DebugCopiesPress(rows.FindIndex(r => r.Contains("TST-003")), plus: true);
            _editor.DebugCopiesPress(rows.FindIndex(r => r.Contains("TST-002")), plus: true);
            int full = _editor.DebugPicks(x).Count;
            yield return Press(Key.Home);
            yield return Press(Key.RightArrow);
            var fullSaid = _editor.DebugCopiesWords;
            Report($"three picks fill the card's 3 slots (\"{fullSaid.count}\"); + on another row: \"{fullSaid.bottom}\"",
                full == 3 && fullSaid.count == "3 of 3 picked" && fullSaid.bottom == "All 3 slots are picked: take one off first." && _editor.DebugPicks(x).Count == 3);
            yield return Shot("full");
            // Clear picks, then the worn copy alone.
            var clear = _editor.DebugReadingButtons;
            _editor.DebugClearPicks();
            Report($"Clear picks empties them (\"{_editor.DebugCopiesWords.bottom}\")", _editor.DebugPicks(x).Count == 0 && _editor.DebugCopiesWords.bottom == "Picks cleared. Every slot plays your best copies." && clear.Contains("Clear picks"));
            rows = _editor.DebugCopiesRows();
            _editor.DebugCopiesPress(rows.FindIndex(r => r.Contains("TST-006")), plus: true);
            _editor.DebugCloseReading();
            yield return Press(Key.LeftCtrl, Key.S);
            _editor.Close();
            yield return Frames(2);

            // ==== Hidden on a loaner and in free play ========================================================================
            {
                var loaner = _library.Load(deckName);
                loaner.Name = "copies check loaner";
                loaner.Campaign = true;
                loaner.Notes["loaner"] = deckName;
                _library.Save(loaner);
                _editor.Open(loaner.Name, EditorCollection(loaner.Name), (string?)null);
                yield return new WaitForSecondsRealtime(0.3f);
                _editor.DebugDetail(xInfo);
                bool loanerHidden = !_editor.DebugCopiesButton.shown;
                yield return Press(Key.C);
                bool loanerC = _editor.DebugCopiesTab;
                _editor.Close();
                _library.Delete(loaner.Name);
                _editor.Open(null);
                yield return new WaitForSecondsRealtime(0.3f);
                _editor.DebugDetail(xInfo);
                bool freeHidden = !_editor.DebugCopiesButton.shown;
                _editor.DebugReading();
                bool freeTabs = _editor.DebugCopiesTab;
                _editor.Close();
                Report($"no picker on a loaner (button hidden {loanerHidden}, C {loanerC}) nor in free play (hidden {freeHidden}, tab {freeTabs})", loanerHidden && !loanerC && freeHidden && !freeTabs);
            }

            // ==== A card with an original text: a removal drops the pick that lost its slot; a pick that fits no slot =========
            {
                var deckFile = Path.Combine(_library.OwnFolder, deckName + ".ydk");
                var deckText = File.ReadAllText(deckFile);
                CardInfo? zInfo = null;
                TextRow? zRow = null;
                foreach (var k in _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && c.Owned(k.Code) == 0))
                {
                    var r = texts.Timeline(k.Code).FirstOrDefault(t => t.Collectible);
                    if (r != null && _cardPack.Get(r.Code) != null) { zInfo = k; zRow = r; break; }
                }
                if (zInfo == null || zRow == null) Report("a card with a collectible original text", false);
                else
                {
                    uint z = zInfo.Code;
                    var d = _library.Load(deckName);
                    d.Name = deckName;
                    d.Main.Add(z);           // a current-text slot
                    d.Main.Add(zRow.Code);   // its original-text slot, last
                    _library.Save(d);
                    var orig = Add(z, Rarity.Common, 8, 10, set: "TST-300");
                    orig.Text = zRow.Code;
                    var cur = Add(z, Rarity.Common, 8, 10, set: "TST-301");
                    _campaign.Save();
                    _editor.Open(deckName, EditorCollection(deckName), (string?)null);
                    yield return new WaitForSecondsRealtime(0.4f);
                    _editor.DebugDetail(zInfo);
                    _editor.DebugOpenCopies();
                    yield return Frames(2);
                    var zRows = _editor.DebugCopiesRows();
                    _editor.DebugCopiesPress(zRows.FindIndex(r => r.Contains("TST-300")), plus: true);
                    zRows = _editor.DebugCopiesRows();
                    _editor.DebugCopiesPress(zRows.FindIndex(r => r.Contains("TST-301")), plus: true);
                    var both = _editor.DebugPicks(z).ToList();
                    bool bothPlay = _editor.DebugAssigned.Any(p => p != null && p.Id == orig.Id) && _editor.DebugAssigned.Any(p => p != null && p.Id == cur.Id);
                    _editor.DebugCloseReading();
                    _editor.DebugRemoveCard(z); // the original-text slot (the last)
                    yield return Frames(2);
                    var left = _editor.DebugPicks(z).ToList();
                    var zStatus = Plain(_editor.DebugDeck.status);
                    Report($"{zInfo.Name}: picks [original #{orig.Id}, current #{cur.Id}] both play ({string.Join(",", both)}, {bothPlay}); removing the original-text slot keeps the current pick and drops the original ([{string.Join(",", left)}], \"{zStatus}\")",
                        both.SequenceEqual(new[] { orig.Id, cur.Id }) && bothPlay && left.SequenceEqual(new[] { cur.Id }) && zStatus.EndsWith($"{zInfo.Name}: 1 pick dropped: the deck has 1 now."));
                    yield return Press(Key.LeftCtrl, Key.Z);
                    yield return Press(Key.LeftCtrl, Key.S);
                    _editor.Close();
                    yield return Frames(2);
                    // Both slots asking for the original (as a list or text rule can make them): the current pick fits none.
                    var both2 = _library.Load(deckName);
                    both2.Name = deckName;
                    both2.Main[both2.Main.IndexOf(z)] = zRow.Code;
                    _library.Save(both2);
                    Add(z, Rarity.UltraRare, 9, 10, set: "TST-302"); // a better current copy: the free slot's fallback, not the pick
                    _campaign.Save();
                    _editor.Open(deckName, EditorCollection(deckName), (string?)null);
                    yield return new WaitForSecondsRealtime(0.4f);
                    _editor.DebugDetail(zInfo);
                    yield return Frames(2);
                    var zDetail = _editor.DebugDetailText;
                    var zDeck = _editor.DebugDeck.deck.Main.Concat(_editor.DebugDeck.deck.Extra).ToList();
                    var zChips = _editor.DebugPickChips().Where(kv => kv.Key < zDeck.Count && Base(zDeck[kv.Key]) == z).ToDictionary(kv => kv.Key, kv => kv.Value);
                    bool curOut = _editor.DebugPicks(z).SequenceEqual(new[] { orig.Id, cur.Id }) && !_editor.DebugAssigned.Any(p => p != null && p.Id == cur.Id);
                    Report($"a pick that fits no slot's text: \"{zDetail.Split('\n').FirstOrDefault(l => l.Contains("Picked"))}\", ✓ and ! chips ({string.Join(",", zChips.Values)}), it doesn't play ({curOut})",
                        zDetail.Contains("Picked copy doesn't fit: playing your best.") && zChips.Values.Count(v => v == "!") == 1 && zChips.Values.Count(v => v == "✓") == 1 && curOut);
                    // JAK-219: the whole warning at every common window size, whatever size the check runs at (`-editormutant left:longpick`).
                    int ownW = Screen.width, ownH = Screen.height;
                    var cutAt = new List<string>();
                    var sizes = new[] { (1280, 720), (1280, 800), (1366, 768), (1440, 900), (1600, 900) };
                    foreach (var (w, h) in sizes.Append((ownW, ownH)))
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        float until = Time.realtimeSinceStartup + 3;
                        while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                        yield return new WaitForSecondsRealtime(0.3f);
                        _editor.DebugDetail(zInfo);
                        yield return Frames(2);
                        var line = _editor.DebugDetailText.Split('\n').FirstOrDefault(l => l.Contains("Picked")) ?? "no line";
                        if (Screen.width != w || Screen.height != h) cutAt.Add($"{w}x{h}: the window is {Screen.width}x{Screen.height}");
                        else if (!line.EndsWith("playing your best.")) cutAt.Add($"{w}x{h}: \"{line}\"");
                        if ((w, h) != (1440, 900)) continue;
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(folder, "copies-unfit-detail-1440x900.png"));
                        yield return Frames(2);
                    }
                    Report($"JAK-219: that line shows whole at {string.Join(", ", sizes.Select(s => $"{s.Item1}x{s.Item2}"))} and back at {ownW}x{ownH} ({(cutAt.Count == 0 ? "all" : string.Join("; ", cutAt))})", cutAt.Count == 0);
                    _editor.Close(); // (laid out for the window it opened in: opened again for the rows below)
                    yield return Frames(2);
                    _editor.Open(deckName, EditorCollection(deckName), (string?)null);
                    yield return new WaitForSecondsRealtime(0.4f);
                    _editor.DebugDetail(zInfo);
                    yield return Frames(2);
                    _editor.DebugOpenCopies();
                    yield return Frames(2);
                    var unfitRows = _editor.DebugCopiesRows();
                    var unfitFacts = _editor.DebugReadingFacts.facts;
                    Report($"its facts count only the picks that play (\"{unfitFacts.Split('\n')[0]}\") and don't overlap the tab ({_editor.DebugFactsOverlap()})",
                        unfitFacts.Contains("This deck plays 2, 1 of them picked.") && !_editor.DebugFactsOverlap());
                    yield return Shot("unfit");
                    yield return Press(Key.Home);
                    yield return Press(Key.Enter);
                    Report($"its note row (\"{unfitRows.FirstOrDefault()}\") clears it with Enter ([{string.Join(",", _editor.DebugPicks(z))}], \"{_editor.DebugCopiesWords.bottom}\")",
                        unfitRows.FirstOrDefault() == "! 1 picked copy doesn't fit this deck's text. Its slot plays your best. | Clear"
                        && _editor.DebugPicks(z).SequenceEqual(new[] { orig.Id }) && _editor.DebugCopiesWords.bottom == "Cleared 1 pick that didn't fit.");
                    _editor.Close();
                    File.WriteAllText(deckFile, deckText); // the deck as it was before this part
                    yield return Frames(2);
                }
            }

            // ==== The card detail's copy box: a slab best copy and 29 versions keep the "more" line, as rendered ==============
            {
                uint v = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && c.Owned(k.Code) == 0
                                                  && !texts.Timeline(k.Code).Any(r => r.Collectible)).Select(k => k.Code).Skip(9).First();
                var vInfo = _cardPack.Get(v)!;
                Add(v, Rarity.SecretRare, 10, 500, slab: 10, set: "TST-500");
                for (int i = 1; i <= 28; i++) Add(v, Rarity.Common, 8, 10, set: $"TST-5{i:00}");
                _editor.Open(deckName, EditorCollection(deckName), (string?)null);
                yield return new WaitForSecondsRealtime(0.4f);
                _editor.DebugDetail(vInfo);
                yield return Frames(3);
                Canvas.ForceUpdateCanvases();
                var (shownText, fits) = _editor.DebugCardDetail.DebugCopiesRendered;
                var shownLines = shownText.Split('\n');
                // (Stage 2: the editor's printing box at 18 shows the first printing, then the short more-line "+28 versions · 29 copies",
                // decided 2026-12-11 so the first printing still fits at the editor's floor.)
                Report($"29 versions, a slab best: the copy box shows \"{shownText.Replace("\n", " / ")}\" and it fits ({fits})",
                    fits && shownLines.Length == 2 && shownLines[0].Contains("Grade 10") && shownLines[1] == "+28 versions · 29 copies");
                yield return Shot("detail-29-versions");
                _editor.Close();
                yield return Frames(2);
            }

            // ==== Sell spares at the Grading Desk =============================================================================
            uint y = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && (k.Type & 0x10) != 0 && !k.IsExtraDeckMonster && c.Owned(k.Code) == 0
                                               && !texts.Timeline(k.Code).Any(r => r.Collectible)).Select(k => k.Code).First();
            var yName = _cardPack.Get(y)!.Name;
            var ySet = new List<CardCopy>();
            for (int i = 0; i < 6; i++) ySet.Add(Add(y, Rarity.Common, 8, 10, set: "TST-100"));
            var yGift = Add(y, Rarity.Common, 6, 0, set: "TST-101", source: CopySource.Starter);
            var ySlab = Add(y, Rarity.Common, 8, 60, slab: 8, set: "TST-100");
            var yDesk = Add(y, Rarity.Rare, 8, 40, set: "TST-102");
            yDesk.ReadyAt = profile.DuelsPlayed + 3;
            for (int i = 0; i < 3; i++) Add(x, Rarity.Common, 8, 10, set: "TST-200"); // spares of the deck's card: some must stay for the deck
            // A second worn copy, identical to the picked one (so not its version's best) and picked too: only the pick keeps it.
            var worn2 = Add(x, Rarity.Common, 4, 15, set: "TST-006");
            worn2.Seed = worn.Seed;
            {
                var withTwo = _library.Load(deckName);
                withTwo.Name = deckName;
                CopyPins.Write(withTwo, new Dictionary<(uint code, int k), int> { [(x, 0)] = worn.Id, [(x, 1)] = worn2.Id });
                _library.Save(withTwo);
            }
            _campaign.Save();
            var before = c.All.ToList();
            var keep = before.Where(k => k.IsSlab || k.Paid <= 0 || k.AtDesk || k.Id == worn.Id || k.Id == worn2.Id).ToList();
            _gradingDesk.DebugShow(1);
            yield return new WaitForSecondsRealtime(0.4f);
            {
                // SparesNow (every saved deck read again) runs when the tab opens, not on every key or keystroke.
                int calls = _campaign.SparesNowCalls;
                for (int i = 0; i < 5; i++) yield return Press(Key.DownArrow);
                yield return Press(Key.PageDown);
                _gradingDesk.DebugSearch("Blue");
                _gradingDesk.DebugSearch("");
                int afterKeys = _campaign.SparesNowCalls - calls;
                var tickable = _gradingDesk.DebugSpares.spares.First();
                _gradingDesk.DebugTick(tickable); // a tick: taken again
                int afterTick = _campaign.SparesNowCalls - calls;
                _gradingDesk.DebugTick(tickable); // (untick)
                Report($"the Sell tab takes the spares once: 0 more over 5 Downs, a Page Down and a typed search ({afterKeys}), one more after a tick ({afterTick})",
                    afterKeys == 0 && afterTick == 1);
            }
            var (spares, _, label) = _gradingDesk.DebugSpares;
            int dp = spares.Sum(c.SellPrice);
            var needed = _campaign.NeededByDecksNow();
            bool spareRule = spares.All(k => !k.IsSlab && k.Paid > 0 && !k.AtDesk && k.Id != worn.Id && k.Id != worn2.Id)
                             && spares.GroupBy(k => k.Code).All(g => c.Count(g.Key) - g.Count() >= needed(g.Key))
                             && spares.Count(k => k.Code == y) == 4 && spares.Any(k => k.Code == x); // (of 6 identical Y: the best 3 of its text are the slab and 2 of them)
            Report($"the Sell tab's button: \"{label}\" ({spares.Count} spares, {dp} DP: none a slab, gift, desk copy or pick (#{worn2.Id} is picked only), every deck keeps its {needed(x)} {xInfo.Name})",
                label == $"Sell {spares.Count} spares · +{dp:N0} DP" && spareRule);
            yield return Press(Key.F);
            var listedSpares = _gradingDesk.DebugCopies;
            var page = _gradingDesk.DebugList.page;
            Report($"F: Spares only lists exactly what Sell spares sells ({listedSpares.Count}: {page}), tagged spare",
                _gradingDesk.DebugSpares.sparesOnly && listedSpares.Count == spares.Count && listedSpares.All(spares.Contains)
                && page.StartsWith($"{spares.Count} spares of {spares.Select(k => k.Code).Distinct().Count()} cards") && _gradingDesk.DebugList.rows.All(r => r.Contains("spare")));
            yield return Shot("desk-spares-only");
            yield return Press(Key.F);
            var allRows = _gradingDesk.DebugList.rows;
            Report($"F again: All copies, grouped by card (\"{_gradingDesk.DebugList.page}\"; the first row \"{allRows.FirstOrDefault()}\")",
                !_gradingDesk.DebugSpares.sparesOnly && _gradingDesk.DebugList.page.Contains(" copies of ") && _gradingDesk.DebugCopies.Select(k => k.Code).Distinct().Count()
                    == _gradingDesk.DebugCopies.Select((k, i) => (k, i)).Count(t => t.i == 0 || _gradingDesk.DebugCopies[t.i - 1].Code != t.k.Code));
            int sell0 = profile.DpEarned.GetValueOrDefault(Ledger.Sell), dp0 = profile.Dp;
            yield return Press(Key.S);
            yield return Frames(2);
            var question = _gradingDesk.DebugSparesQuestion;
            var confirmText = _gradingDesk.DebugSparesText;
            Report($"the confirm counts as a confirm for the controller (KeyConfirm.AnyOpen {KeyConfirm.AnyOpen})", KeyConfirm.AnyOpen);
            Report($"S opens the confirm: \"{question}\", it lists {yName} and {xInfo.Name}",
                question == $"Sell {spares.Count} spare copies for {dp:N0} DP?" && confirmText.Contains(yName) && confirmText.Contains(xInfo.Name)
                && confirmText.Contains($"WHAT SELLS · {spares.Select(k => k.Code).Distinct().Count()} CARDS") && confirmText.Contains($"You get {dp:N0} DP"));
            yield return Shot("desk-confirm");
            yield return Press(Key.Enter);
            yield return Frames(3);
            int gained = profile.Dp - dp0, ledger = profile.DpEarned.GetValueOrDefault(Ledger.Sell) - sell0;
            var after = c.All.ToList();
            bool kept = keep.All(after.Contains) && spares.All(k => !after.Contains(k)) && after.Count == before.Count - spares.Count
                        && c.Count(x) >= needed(x) && after.Any(k => k.Id == worn.Id) && after.Any(k => k.Id == worn2.Id);
            Report($"Enter sells them: +{gained} DP, the \"sell\" ledger +{ledger}, the confirm said {dp}; slabs, gifts, the desk copy and the pick stay ({kept}); Odile: \"{Plain(_gradingDesk.DebugStatus)}\"",
                gained == dp && ledger == dp && _gradingDesk.LastSpares.got == dp && kept
                && Plain(_gradingDesk.DebugStatus).Contains($"{spares.Count} spares, {dp:N0} DP. Every deck still has its cards."));
            var (none, _, noneLabel) = _gradingDesk.DebugSpares;
            Report($"with none left the button reads \"{noneLabel}\"", none.Count == 0 && noneLabel == "No spares to sell");
            yield return Shot("desk-sold");
            _gradingDesk.Close();
            yield return Frames(2);

            // ==== Sell spares at Moth's van ===================================================================================
            for (int i = 0; i < 5; i++) Add(y, Rarity.Common, 8, 10, set: "TST-100");
            _campaign.Save();
            _van.DebugShow(2);
            yield return new WaitForSecondsRealtime(0.4f);
            var (vanSpares, _, vanLabel) = _van.DebugSpares;
            int vanDp = vanSpares.Sum(c.SellPrice), vdp0 = profile.Dp, vsell0 = profile.DpEarned.GetValueOrDefault(Ledger.Sell);
            yield return Press(Key.S);
            yield return Frames(2);
            var vanQuestion = _van.DebugSparesQuestion;
            yield return Shot("van-confirm");
            yield return Press(Key.Escape);
            yield return Frames(2);
            Report($"the van's Sell tab has it too (\"{vanLabel}\"): S asks \"{vanQuestion}\", Esc cancels ({profile.Dp - vdp0} DP)",
                vanLabel == $"Sell {vanSpares.Count} spare{(vanSpares.Count == 1 ? "" : "s")} · +{vanDp:N0} DP" && vanSpares.Count > 0 && vanQuestion.StartsWith($"Sell {vanSpares.Count} spare cop")
                && _van.DebugSparesQuestion.Length == 0 && profile.Dp == vdp0);
            // The controller: the d-pad drives the list (highlight mode), S opens the confirm, B leaves the van open, A sells.
            yield return Pad(GamepadButton.DpadDown);
            bool highlight = ControllerSupport.HighlightMode;
            yield return Press(Key.S);
            yield return Pad(GamepadButton.East);
            bool bCancels = _van.DebugSparesQuestion.Length == 0 && _van.IsOpen && profile.Dp == vdp0;
            yield return Pad(GamepadButton.DpadDown);
            yield return Press(Key.S);
            bool keptHighlight = ControllerSupport.HighlightMode && KeyConfirm.AnyOpen;
            yield return Pad(GamepadButton.South);
            yield return Frames(3);
            Report($"with a controller: highlight mode ({highlight}), B cancels the confirm and the van stays ({bCancels}), the highlight holds under it ({keptHighlight}), A sells ({profile.Dp - vdp0} DP); after it AnyOpen {KeyConfirm.AnyOpen}",
                highlight && bCancels && keptHighlight && profile.Dp - vdp0 == vanDp && !KeyConfirm.AnyOpen);
            Report($"its Sell pays the van's way: +{profile.Dp - vdp0} DP to \"sell\" ({profile.DpEarned.GetValueOrDefault(Ledger.Sell) - vsell0}), as shown ({vanDp}); Moth: \"{_van.DebugStatus}\"",
                profile.Dp - vdp0 == vanDp && profile.DpEarned.GetValueOrDefault(Ledger.Sell) - vsell0 == vanDp && _van.DebugStatus.Contains($"+{vanDp:N0} DP · {vanSpares.Count} spare"));
            _van.Close();
            yield return Frames(2);

            // ==== A single-copy shop refuses a 4th identical copy ===========================================================
            {
                var listing = _campaign.MarketListings().FirstOrDefault(l => !l.Copy.IsSlab && !l.Sold);
                if (listing == null) Report("the used market has a Raw listing", false);
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var same = Add(listing.Copy.Code, listing.Copy.Rarity, listing.Copy.Grade, 10, set: listing.Copy.Set);
                        same.Printed = listing.Copy.Printed;
                        same.Text = listing.Copy.Text;
                    }
                    DebugAtLeastDp(profile, listing.Price + 100);
                    _gradingDesk.DebugShow(2);
                    _gradingDesk.DebugPickListing(listing.Slot);
                    yield return Frames(2);
                    var market = _gradingDesk.DebugDetailText();
                    Report($"the used market refuses it: \"{market.Split('\n').FirstOrDefault(l => l.StartsWith("▲"))}\"", market.Contains("▲ You have 3 of this exact copy."));
                    yield return Shot("market-refused");
                    _gradingDesk.Close();
                }
            }

            // ==== The Trader's words =========================================================================================
            {
                profile.Tokens = Math.Max(profile.Tokens, 5); // (with no token the Trader's first refusal is that)
                _trader.Open();
                yield return Frames(3);
                var (traderDetail, _) = _trader.DebugShowCard(xInfo);
                _trader.DebugSearch(xInfo.Name);
                var (_, traderList) = _trader.DebugShowCard(xInfo);
                Report($"the Trader: \"{traderDetail.Split('\n').FirstOrDefault(l => l.StartsWith("You own"))}\", its row \"{traderList.Split('\n').FirstOrDefault(l => l.Contains("you own"))}\"",
                    traderDetail.Contains($"You own {c.Owned(x)}: enough for a deck, so the Trader won't trade more") && traderList.Contains("enough for a deck")
                    && !traderList.Contains("you already have") && traderDetail.Contains("Can't trade: enough for a deck"));
                yield return Shot("trader");
                // A card owned 3 times, one at the Grading Desk: the row and the detail count all 3 and say so.
                uint w = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && c.Owned(k.Code) == 0).Select(k => k.Code).Skip(5).First();
                var wInfo = _cardPack.Get(w)!;
                for (int i = 0; i < 3; i++) Add(w, Rarity.Common, 8, 10, set: "TST-400").ReadyAt = i == 0 ? profile.DuelsPlayed + 3 : 0;
                _trader.DebugSearch(wInfo.Name);
                _trader.DebugShowCard(wInfo);
                yield return Frames(2);
                var (wDetail, wList) = _trader.DebugTexts;
                var wRow = wList.Split('\n').FirstOrDefault(l => l.StartsWith("you own")) ?? "";
                Report($"with one at the desk, the Trader counts the same 3 in the row (\"{wRow}\") and the detail (\"{wDetail.Split('\n').FirstOrDefault(l => l.StartsWith("You own"))}\")",
                    wRow.StartsWith("you own 3 (1 at the desk)") && wRow.Contains("enough for a deck")
                    && wDetail.Contains("You own 3 (1 at the Grading Desk): enough for a deck, so the Trader won't trade more"));
                _trader.Close();
            }

            // ==== A structure deck bought twice: its 4th identical copies sell ==============================================
            if (_structures.DebugOnSale() > 0)
            {
                DebugAtLeastDp(profile, 100_000);
                _structures.Open();
                _structures.DebugBuyFirst();
                var once = _structures.DebugStatus;
                _structures.DebugBuyFirst();
                var twice = _structures.DebugStatus;
                Report($"a structure deck bought again: \"{twice}\" (first: \"{once}\")",
                    !once.Contains("identical") && Regex.IsMatch(twice, @"; \d+ identical extra cop(y|ies) sold for \d+ DP\. It's in your campaign decks now\.$"));
                _structures.Close();
            }

            // ==== A Prize Pack: NEW, NEW VERSION, 4TH COPY ==================================================================
            {
                uint fresh = _cardPack.All.Where(k => k.Alias == 0 && (k.Type & CardType.Monster) != 0 && !k.IsExtraDeckMonster && c.Owned(k.Code) == 0).Select(k => k.Code).First();
                var pulls = new List<PrizePull>();
                PrizePull Pull(CardCopy copy, int slot)
                {
                    bool isNew = c.Owned(copy.Code) == 0;
                    var added = c.Take(copy);
                    return new PrizePull { Slot = slot, Code = copy.Code, Rarity = copy.Rarity, SetCode = copy.Set, Copy = added.Copy, Kept = added.Kept, IsNew = isNew, Replaced = added.Replaced, NewVersion = added.NewVersion };
                }
                CardCopy Prize(uint code, Rarity r, int grade, string set) => new CardCopy { Code = code, Rarity = r, Grade = grade, Seed = 5, Id = c.NextId++, Source = CopySource.Prize, Paid = 0, Set = set, Printed = "2002-03" };
                for (int i = 0; i < 3; i++) Add(y, Rarity.Common, 8, 10, set: "TST-110");
                pulls.Add(Pull(Prize(y, Rarity.Common, 8, "TST-110"), 1));      // a 4th identical copy: not kept
                pulls.Add(Pull(Prize(y, Rarity.SuperRare, 8, "TST-103"), 2));   // a version you held none of: kept
                pulls.Add(Pull(Prize(fresh, Rarity.Rare, 8, "TST-104"), 3));    // a card you had none of
                bool done = false;
                _shop.OpenPrizes("Copies Check · Prize Pack", new[] { PrizePacks.RevealOrder(pulls) }, () => done = true, 0x5Eu);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return _shop.DebugRevealAll();
                yield return new WaitForSecondsRealtime(0.8f);
                var shown = _shop.DebugPack;
                var badges = _shop.DebugBadges;
                string BadgeOf(Func<(uint code, bool kept, bool newVersion), bool> which) { int i = shown.ToList().FindIndex(p => which(p)); return i >= 0 && i < badges.Count ? badges[i] : "-"; }
                var fourth = BadgeOf(p => p.code == y && !p.kept);
                var version = BadgeOf(p => p.code == y && p.kept && p.newVersion);
                var brandNew = BadgeOf(p => p.code == fresh);
                Report($"a Prize Pack: an identical 4th copy is badged \"{fourth}\", a new version \"{version}\", a new card \"{brandNew}\"; no UPGRADE",
                    fourth == "4TH COPY" && version == "NEW VERSION" && brandNew == "NEW" && !badges.Contains("UPGRADE")
                    && !pulls[0].Kept && pulls[1].Kept && pulls[1].NewVersion && pulls[2].IsNew);
                yield return Shot("prize-badges");
                _shop.DebugFinishPrizes();
                if (!done) Report("Done finishes the Prize Pack", false);
                if (_shop.IsOpen) _shop.Close();
            }

            // ==== Your deck lent to a tag partner plays without your picks (pins are your seat's only) ======================
            {
                var kit = _campaign.ShopRegular;
                if (kit == null || _campaign.Circuits.TagCups.Count == 0 || _campaign.Circuits.TagCups[0].Matches.Count == 0) Report("Kit and a Tag Cup are installed", false);
                else
                {
                    // (Kit borrows a deck of yours other than the one you play: you play another of yours.)
                    var other = _library.CampaignNames.FirstOrDefault(n => n != deckName && !_campaign.IsLoanerDeck(n)) ?? deckName;
                    profile.Deck = other;
                    profile.TagPartner = kit.Id;
                    profile.PartnerDecks[kit.Id] = deckName;
                    _campaign.Save();
                    _versusDeck = other;
                    if (_shop.IsOpen) _shop.Close();
                    _campaignScreen.Close();
                    CampaignState.WeekdayOverride = 4; // Card Shop Tag Night's unwon matches start on Fridays only (the week at Gus's)
                    StartCampaignTag(0, 0, kit.Id);
                    CampaignState.WeekdayOverride = null;
                    float until = Time.realtimeSinceStartup + 10;
                    while (Time.realtimeSinceStartup < until && _recording?.Partners == null) yield return null;
                    var lentCopies = _lastPartnerCopies ?? new List<CardCopy?>();
                    var lentDeck = _library.Load(deckName);
                    var bestFirst2 = c.Assign(lentDeck, _cardPack, usePins: false);
                    bool pinsWould = c.Assign(lentDeck, _cardPack).Any(p => p != null && p.Id == worn.Id);
                    Report($"lent to {kit.Name} ({_campaign.PartnerDeck(kit)}; you play {other}), your deck plays best-first in the partner's seat (the pick #{worn.Id} there: {lentCopies.Any(p => p != null && p.Id == worn.Id)}; "
                           + $"with its pins it would: {pinsWould})",
                        _campaign.PartnerDeck(kit) == deckName && other != deckName && lentCopies.Count > 0 && !lentCopies.Any(p => p != null && p.Id == worn.Id)
                        && lentCopies.Select(p => p?.Id ?? 0).SequenceEqual(bestFirst2.Select(p => p?.Id ?? 0)) && pinsWould);
                    yield return ConcedeToResults();
                    profile = _campaign.Profile!;
                    c = profile.Collection;
                    profile.PartnerDecks.Remove(kit.Id);
                    profile.Deck = deckName;
                    _campaign.Save();
                }
            }

            // ==== Last: a campaign duel plays the picked copy ===============================================================
            {
                var saved = _library.Load(deckName);
                var pins = CopyPins.Read(saved);
                var withPins = c.Assign(saved, _cardPack, usePins: true);
                var without = c.Assign(saved, _cardPack, usePins: false);
                _campaign.Save();
                _versusDeck = deckName;
                _campaignScreen.Close(); // (the board in the shot)
                StartCampaignDuel(0, 0);
                yield return new WaitForSecondsRealtime(1.0f);
                var played = _lastYourCopies ?? new List<CardCopy?>();
                int slot = played.FindIndex(p => p != null && p.Id == worn.Id);
                var looks = _recording?.Looks[0];
                Report($"the duel plays the picked copy: #{worn.Id} in slot {slot} (pins {string.Join(" ", pins.Select(p => $"{p.Key.code}:{p.Key.k}:{p.Value}"))}); best-first wouldn't ({without.Any(p => p != null && p.Id == worn.Id)}); "
                       + $"the replay keeps its look ({(looks != null && slot >= 0 && slot < looks.Length ? looks[slot].Grade : -1)})",
                    slot >= 0 && pins.Values.Contains(worn.Id) && withPins.Any(p => p != null && p.Id == worn.Id) && !without.Any(p => p != null && p.Id == worn.Id)
                    && looks != null && slot < looks.Length && looks[slot].Equals(worn.Look));
                yield return Shot("duel");
            }

            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(pad);
            Debug.Log($"copies check: done, {bad} failed");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
#endif

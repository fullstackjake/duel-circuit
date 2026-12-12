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
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-editorcheck`'s rows for stage 2 of the deck editor redesign (docs/dev/EDITOR-REDESIGN-SPEC-2026-12-11.md 4 and 7.2,
    /// JAK-88): S2-1 (the tile rule), S2-3 (the Legal chip), S2-4 (the left column), S2-6 (Card text size), S2-8 (colour roles),
    /// S2-9 (kind letters and badges), S2-12 (the bot test's Cancel), S2-13 (targets, at 1280x720 and 1280x800), S2-15 (Save's
    /// bars), S2-16 (one row per ban list), S2-17 (the levels key), and stage 1's leftovers (JAK-115): Delete leaves no recovery
    /// copy, the menus' keyboard highlight. Screenshots `redesign-&lt;name&gt;-&lt;w&gt;x&lt;h&gt;.png` (spec 7.3) at 1280x720, 1280x800 and
    /// 1920x1080, each under the text rule at the editor's floor 18 (S2-5) and without the check's cursor diamond (JAK-115 10).
    /// `-editorrows layout` runs only these. `-editormutant &lt;name&gt;` switches one behaviour off: each row names its mutant.
    /// S2-2 and S2-11 are -focuscheck's (DuelController.FocusCheck), S2-7 and S2-10 -searchcheck's, S2-14 -padcheck's.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// For -layoutcheck's editor names row (stage 2, 4.7; EDITOR-REDESIGN-SPEC 7.2 "editor names clear of badges"): on every
        /// plain card in the editor's deck and results, the name's box clear of the limit badge ("Limit", top-left) and of the kind
        /// letter's chip (top-right: the M, S, T or E drawn in its colour), and each limit badge 24 on a tile under 70 wide, 26
        /// from 70. Returns the problems, the names looked at, the badges and the kind chips seen.
        /// </summary>
        private (List<string> problems, int names, int badges, int kinds) EditorNamesClearOfMarks()
        {
            var problems = new List<string>();
            int names = 0, badges = 0, kinds = 0;
            var root = _editor.PadRoot;
            if (root == null) return (problems, 0, 0, 0);
            var kindColours = new[] { ("M", Ui.Hex("#FFD9A8")), ("S", Ui.Hex("#A8F0D2")), ("T", Ui.Hex("#F5B8DC")), ("E", Ui.Hex("#E3DBFF")) };
            bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
            var corners = new Vector3[4];
            float unit = root.lossyScale.x;
            foreach (var view in root.GetComponentsInChildren<CardView>())
            {
                var viewRt = (RectTransform)view.transform;
                float tileW = viewRt.rect.width;
                if (view.transform.Find("Limit") is RectTransform badge)
                {
                    badges++;
                    float want = tileW < 69.5f ? 24 : 26, got = badge.rect.width * badge.lossyScale.x / unit;
                    if (Mathf.Abs(got - want) > 0.6f) problems.Add($"a {tileW:0}-wide tile's badge is {got:0.#} (want {want:0})");
                }
                var chip = view.GetComponentsInChildren<Text>().Where(t => kindColours.Any(k => k.Item1 == t.text && Same(k.Item2, t.color))).Select(t => t.transform.parent as RectTransform).FirstOrDefault();
                if (chip != null) kinds++;
                if (view.GetComponentInChildren<FaceTag>() is not FaceTag tag || !tag.Plain || tag.GetComponent<RawImage>() is not RawImage face) continue;
                var name = CardFace.DebugName(face.texture);
                if (name == null) continue;
                names++;
                face.rectTransform.GetWorldCorners(corners);
                Vector3 origin = corners[0], right = corners[3] - corners[0], up = corners[1] - corners[0];
                var nameLow = origin + right * name.Rect.xMin + up * name.Rect.yMin;
                var nameHigh = origin + right * name.Rect.xMax + up * name.Rect.yMax;
                string shown = name.Text.Replace("\n", "/");
                if (view.transform.Find("Limit") is RectTransform b2)
                {
                    b2.GetWorldCorners(corners);
                    if (nameHigh.y > corners[0].y + 0.5f && nameLow.x < corners[3].x - 0.5f) problems.Add($"\"{shown}\" starts behind its limit badge");
                }
                if (chip != null)
                {
                    chip.GetWorldCorners(corners);
                    if (nameHigh.y > corners[0].y + 0.5f && nameHigh.x > corners[0].x + 0.5f) problems.Add($"\"{shown}\" runs under its kind letter");
                }
            }
            return (problems, names, badges, kinds);
        }

#if ENABLE_INPUT_SYSTEM
        /// <summary>What a layout row changed outside the editor (the text size, the pad style), put back by EditorLayoutRows' finally.</summary>
        private Action? EditorLayoutRestore;

        private IEnumerator EditorLayoutRows(string folder, Action<string, bool> Report, Func<Key[], IEnumerator> Press, Func<int, IEnumerator> Frames, Mouse mouse, Gamepad pad)
        {
            // The clipboard, the window size, the text size and the pad style go back however the rows end (a throw included: the
            // rows run flattened, so an exception unwinds through this finally). A run killed by its alarm restores nothing.
            var clipboard0 = GUIUtility.systemCopyBuffer;
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            var rows = FlatCoroutine(EditorLayoutRowsBody(folder, Report, Press, Frames, mouse, pad));
            try { while (rows.MoveNext()) yield return rows.Current; }
            finally
            {
                GUIUtility.systemCopyBuffer = clipboard0;
                if (Screen.width != width0 || Screen.height != height0) Screen.SetResolution(width0, height0, mode0);
                var restore = EditorLayoutRestore;
                EditorLayoutRestore = null;
                restore?.Invoke();
            }
        }

        /// <summary>
        /// The check's virtual-cursor diamond off the shot (JAK-115 10): the test gamepad, used in the Cursor style, leaves
        /// ControllerSupport's pointer up; a real mouse move (a delta, not only a new position) hands control back to the
        /// mouse and hides it. Waits for it to go, at most 30 frames; true when it's gone.
        /// </summary>
        internal static IEnumerator HideCheckCursor(Mouse mouse, Vector2 park, Func<int, IEnumerator> Frames, Action<bool> gone)
        {
            for (int i = 0; i < 30 && ControllerSupport.DebugCursorShown; i++)
            {
                if (i % 5 == 0)
                {
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = park + new Vector2(8, 8), delta = new Vector2(8, 8) });
                    yield return Frames(1);
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = park, delta = new Vector2(-8, -8) });
                }
                yield return Frames(1);
            }
            gone(!ControllerSupport.DebugCursorShown);
        }

        private IEnumerator EditorLayoutRowsBody(string folder, Action<string, bool> Report, Func<Key[], IEnumerator> Press, Func<int, IEnumerator> Frames, Mouse mouse, Gamepad pad)
        {
            string Plain(string s) => Regex.Replace(s ?? "", "<.*?>", "");
            var off = new Vector2(-50, -50);
            void Put(Vector2 at, bool left = false) => InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, left));
            IEnumerator Click(Vector2? at)
            {
                if (at == null) yield break;
                Put(at.Value);
                yield return Frames(2);
                Put(at.Value, true);
                yield return Frames(2);
                Put(at.Value);
                yield return Frames(2);
                Put(off);
                yield return Frames(2);
            }
            // A step made when it runs (a tile's place after the step before).
            IEnumerator Then(Func<IEnumerator> step) { yield return step(); }
            IEnumerator PadTap(GamepadButton b)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(b));
                yield return Frames(3);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Frames(3);
            }
            var cursorLeft = new List<string>();
            // A shot: the pointer away, the check's cursor diamond hidden (unless the pad is the point of the shot), the text
            // rule at the editor's floor 18 (S2-5).
            IEnumerator Shot(string name, bool padShot = false)
            {
                if (!padShot)
                {
                    Put(off);
                    yield return Frames(2);
                    bool gone = true;
                    yield return HideCheckCursor(mouse, off, Frames, g => gone = g);
                    if (!gone) cursorLeft.Add(name);
                }
                yield return Frames(3);
                yield return new WaitForEndOfFrame();
                var file = $"redesign-{name}-{Screen.width}x{Screen.height}";
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, file + ".png"));
                yield return TextRule(file, Report, EditorShotFloor, folder);
                yield return null;
            }
            var T = UiTheme.Current;
            var root = _editor.PadRoot!;
            Rect Lay(RectTransform rt)
            {
                var r = root.rect;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector3 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(a.x - r.xMin, r.yMax - b.y, b.x - r.xMin, r.yMax - a.y);
            }
            Vector2 OnScreen(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
            RectTransform? Named(string name) => root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == name && r.gameObject.activeInHierarchy);
            string Shown(Rect r) => $"{r.x:0},{r.y:0},{r.width:0}x{r.height:0}";
            bool Near(Rect a, Rect b, float tol = 0.6f) => Mathf.Abs(a.x - b.x) < tol && Mathf.Abs(a.y - b.y) < tol && Mathf.Abs(a.width - b.width) < tol && Mathf.Abs(a.height - b.height) < tol;
            bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
            string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
            // The Image drawn exactly over a layout rect (its fill), or null.
            Image? ImageAt(Rect lay) => root.GetComponentsInChildren<Image>().FirstOrDefault(i => i.gameObject.activeInHierarchy && Near(Lay(i.rectTransform), lay, 1.01f));
            // A button of the left column by its label's start.
            Button? LeftButton(string startsWith) => root.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(b => b.gameObject.activeInHierarchy && Lay((RectTransform)b.transform).xMax <= 400 && (b.GetComponentInChildren<Text>()?.text ?? "").StartsWith(startsWith, StringComparison.Ordinal));
            bool PadKeyAnywhere(string key) => new[] { "top", "search", "panel", "middle", "modal" }.Any(p => _editor.DebugPadPart(p).Any(i => i.key == key));
            var own = _library.OwnFolder;
            string DeckFile(string name) => Path.Combine(own, DeckLibrary.SafeName(name) + ".ydk");
            var profile = _campaign.Profile!;

            // Cards: Normal monsters no list limits, three of each (up to 90); Extra Deck monsters; a Spell and a Trap.
            var normals = _cardPack!.All.Where(c => c.Alias == 0 && (c.Type & CardType.Monster) != 0 && (c.Type & 0x10) != 0 && (c.Type & 0x20) == 0
                                                    && (c.Type & 0x4000) == 0 && !c.IsExtraDeckMonster && c.Code < 100000000).Take(30).Select(c => c.Code).ToList();
            List<uint> Main(int n) => normals.SelectMany(c => Enumerable.Repeat(c, 3)).Take(n).ToList();
            var forty = Main(40);
            var extras = _cardPack.All.Where(c => c.Alias == 0 && c.IsExtraDeckMonster && c.Code < 100000000).GroupBy(c => c.Name).Select(g => g.First().Code).Take(15).ToList();
            var side15 = normals.Skip(20).SelectMany(c => Enumerable.Repeat(c, 3)).Take(15).ToList();
            var spell = _cardPack.All.First(c => c.Alias == 0 && (c.Type & CardType.Spell) != 0 && c.Code < 100000000);
            var trap = _cardPack.All.First(c => c.Alias == 0 && (c.Type & CardType.Trap) != 0 && c.Code < 100000000);
            const string layoutDeck = "redesign layout deck";
            string Kind(uint code)
            {
                var info = _cardPack.Get(code);
                if (info == null) return "?";
                if (info.IsExtraDeckMonster) return "E";
                if ((info.Type & CardType.Spell) != 0) return "S";
                if ((info.Type & CardType.Trap) != 0) return "T";
                return "M";
            }

            IEnumerator OpenFree(string name, IEnumerable<uint>? main = null, IEnumerable<uint>? side = null)
            {
                if (_editor.IsOpen) _editor.Close();
                yield return Frames(2);
                if (File.Exists(DeckFile(name))) { File.Delete(DeckFile(name)); _library.Refresh(); }
                _editor.Open(null);
                yield return Frames(3);
                _editor.DebugSetDeck(main ?? forty, side ?? Array.Empty<uint>());
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = name;
                yield return Frames(2);
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                if (_editor.DebugRenameBarOpen) _editor.DebugRenameAnswer("new");
                if (_editor.DebugTextFields().Any(t => t.name == "save-as name")) { _editor.DebugAskHowToSave(false); _editor.DebugSaveUnchanged(); }
                yield return Frames(3);
                Put(off);
            }
            IEnumerator OpenCampaign()
            {
                if (_editor.IsOpen) _editor.Close();
                yield return Frames(2);
                _editor.Open(profile.Deck, EditorCollection(profile.Deck), (string?)null);
                yield return Frames(4);
                Put(off);
            }
            // The campaign's worst case for the left column (4.3): a starter marked on a deck card (Main 0), then a card with several
            // arts or texts picked (the versions panel shows): first one of the deck's, else one from the pool with alternate arts.
            string? campaignWorst = null;
            IEnumerator CampaignWorst()
            {
                campaignWorst = null;
                yield return Click(_editor.DebugDeckOnScreen(DeckSection.Main, 0));
                var mark = LeftButton("Mark starter");
                if (mark != null) yield return Click(OnScreen((RectTransform)mark.transform));
                yield return Frames(2);
                var tries = _editor.DebugDeck.deck.Main.Distinct()
                    .Concat(_cardPack!.All.Where(c => c.Alias != 0).Select(c => c.Alias).Distinct().Take(80)).ToList();
                foreach (var code in tries)
                {
                    _editor.DebugSelect(code);
                    yield return Frames(2);
                    if (_editor.DebugLeftLayout().Any(p => p.part == "versions" && p.shown)) { campaignWorst = _cardPack.Get(code)?.Name; break; }
                }
                _editor.DebugClearSignals(); // (no change message left over the shot)
                yield return Frames(2);
            }
            // A deck tile's rect in layout units (its pad view), or null.
            Rect? TileRect(DeckSection s, int i) => _editor.DebugPadView(_editor.DebugPadDeckKey(s, i)) is RectTransform rt ? Lay(rt) : (Rect?)null;
            // The Main header's own rect (the Text, not its ink).
            Rect? MainHeader()
            {
                var words = Plain(_editor.DebugHeader(DeckSection.Main));
                var t = root.GetComponentsInChildren<Text>().FirstOrDefault(x => words.Length > 0 && Plain(x.text) == words);
                return t != null ? Lay(t.rectTransform) : (Rect?)null;
            }

            // ==== S2-1 the tile rule: 12 large tiles a row up to 48 Main cards, 15 small ones from 49 (grid:always15) ==============
            yield return OpenFree(layoutDeck);
            {
                var lines = new List<string>();
                bool ok = true;
                var mainZone = new Rect(406, 176, 998, 428);
                foreach (int n in new[] { 3, 40, 48, 49, 60 })
                {
                    _editor.DebugSetDeck(Main(n), Array.Empty<uint>());
                    yield return Frames(3);
                    var g = _editor.DebugGrid(DeckSection.Main);
                    bool large = n <= 48;
                    int per = large ? 12 : 15;
                    var tile = large ? new Vector2(70, 102) : new Vector2(62, 90);
                    var pitch = large ? new Vector2(78, 106) : new Vector2(66, 96);
                    int rowsWant = (n + per - 1) / per;
                    bool gridOk = g.perRow == per && g.tile == tile && g.pitch == pitch && g.rows == rowsWant;
                    var wrong = new List<string>();
                    for (int i = 0; i < n; i++)
                    {
                        var want = new Rect(410 + (i % per) * pitch.x, 180 + (i / per) * pitch.y, tile.x, tile.y);
                        var got = TileRect(DeckSection.Main, i);
                        if (got == null || !Near(got.Value, want) || got.Value.xMin < mainZone.xMin || got.Value.xMax > mainZone.xMax || got.Value.yMin < mainZone.yMin || got.Value.yMax > mainZone.yMax)
                            wrong.Add($"#{i} {(got is Rect r ? Shown(r) : "no tile")} (want {Shown(want)})");
                    }
                    lines.Add($"Main {n}: {g.perRow} a row, tile {g.tile.x:0}x{g.tile.y:0}, pitch {g.pitch.x:0}/{g.pitch.y:0}, {g.rows} rows" + (wrong.Count > 0 ? $" WRONG {string.Join("; ", wrong.Take(3))}{(wrong.Count > 3 ? $" and {wrong.Count - 3} more" : "")}" : ""));
                    ok &= gridOk && wrong.Count == 0;
                }
                // Extra 15 and Side 15: one row each, small tiles, inside their zones.
                _editor.DebugSetDeck(forty.Concat(extras), side15);
                yield return Frames(3);
                foreach (var (s, top, zone) in new[] { (DeckSection.Extra, 642f, new Rect(406, 638, 998, 98)), (DeckSection.Side, 774f, new Rect(406, 770, 998, 98)) })
                {
                    var g = _editor.DebugGrid(s);
                    int n = _editor.CardCount(s);
                    var wrong = new List<string>();
                    for (int i = 0; i < n; i++)
                    {
                        var want = new Rect(410 + i * 66, top, 62, 90);
                        var got = TileRect(s, i);
                        if (got == null || !Near(got.Value, want) || !zone.Contains(got.Value.min) || !zone.Contains(got.Value.max)) wrong.Add($"#{i} {(got is Rect r ? Shown(r) : "no tile")}");
                    }
                    lines.Add($"{s} {n}: {g.perRow} a row, tile {g.tile.x:0}x{g.tile.y:0}, {g.rows} row" + (wrong.Count > 0 ? $" WRONG {string.Join("; ", wrong.Take(3))}" : ""));
                    ok &= n == 15 && g.perRow == 15 && g.tile == new Vector2(62, 90) && g.rows == 1 && wrong.Count == 0;
                }
                Report($"S2-1. the deck tiles follow the rule (12 of 70x102 a row up to 48 Main cards, 15 of 62x90 from 49; Extra and Side 15 small on one row), each where the spec puts it and inside its zone: {string.Join("; ", lines)}", ok);
            }

            // ==== S2-17 the Monster Levels key (levels:nokey) ===========================================================
            {
                _editor.DebugSetDeck(forty, Array.Empty<uint>());
                yield return Frames(2);
                var key = _editor.DebugLevelsKey;
                // Its place (4.13: 664,4,310x20 inside the charts box at 410,872), each swatch's colour, its tooltip.
                var keyText = root.GetComponentsInChildren<Text>().FirstOrDefault(t => t.gameObject.activeInHierarchy && key.Length > 0 && Plain(t.text) == key);
                var keyRect = keyText != null ? Lay(keyText.rectTransform) : Rect.zero;
                var swatches = keyText != null ? Regex.Matches(keyText.text, @"<color=#?([0-9A-Fa-f]{6})[0-9A-Fa-f]{0,2}>■").Cast<Match>().Select(m => m.Groups[1].Value.ToUpperInvariant()).ToList() : new List<string>();
                var keyTip = keyText != null ? keyText.GetComponentInParent<TipOnHover>() : null;
                Report($"S2-17. the Monster Levels chart's key reads \"{key}\" at {Shown(keyRect)} (want 1074,876,310x20), swatches {string.Join(" ", swatches)}, tooltip \"{keyTip?.Body}\"",
                    key == "■ Lv 1-4   ■ Lv 5-6   ■ Lv 7+" && Near(keyRect, new Rect(410 + 664, 872 + 4, 310, 20))
                    && swatches.SequenceEqual(new[] { "9FD8FF", "FFD86B", "FFB347" }) && keyTip?.Body == "Level 5 and 6 monsters need one tribute, 7 and up two.");
            }

            // ==== S2-3 the Legal chip: three states, words and colours; "k problems ▼" jumps; "No ban list ▼" opens the menu (legal:nojump)
            {
                var lines = new List<string>();
                bool ok = true;
                string range = $"of {DeckRules.MainMin} to {DeckRules.MainMax}";
                // The chip's look: its fill and its words' colour, read from what is drawn over its rect.
                (Color fill, Color text, RectTransform? rt) Look(Rect r)
                {
                    var img = ImageAt(r);
                    var t = img != null ? img.GetComponentInChildren<Text>() : null;
                    return (img != null ? img.color : Color.clear, t != null ? t.color : Color.clear, img != null ? img.rectTransform : null);
                }
                bool Placed(Rect r) => Mathf.Abs(r.xMax - 1390) < 0.6f && Mathf.Abs(r.y - 140) < 0.6f && Mathf.Abs(r.height - 36) < 0.6f && r.width <= 300.5f;
                // (a) Legal under the newest TCG list: forty Normal monsters.
                var tcg = _editor.DebugBanlist(b => b.Name == _editor.DebugBanlists[Math.Max(0, Banlist.NewestTcg(_editor.DebugBanlists))].Name);
                _editor.DebugSetDeck(forty, Array.Empty<uint>());
                yield return Frames(3);
                var legal = _editor.DebugLegalChip;
                if (legal is { } lc)
                {
                    var look = Look(lc.rect);
                    var focus0 = _editor.DebugFocus;
                    if (look.rt != null) yield return Click(OnScreen(look.rt));
                    bool inert = !_editor.DebugBanMenuOpen && _editor.DebugFocus.ring == focus0.ring && !PadKeyAnywhere("x:legal");
                    bool good = lc.text == $"40 {range} · Legal" && Placed(lc.rect) && Same(look.fill, Ui.Hex("#14533B")) && Same(look.text, Ui.Hex("#D6F5E6")) && inert;
                    lines.Add($"legal under {tcg}: \"{lc.text}\" at {Shown(lc.rect)}, {Hex(look.fill)}/{Hex(look.text)}, a click does nothing and it's no pad item ({inert})");
                    ok &= good;
                }
                else { lines.Add("legal: NO CHIP"); ok = false; }
                // (b) Under 40 counts as one problem.
                _editor.DebugSetDeck(forty.Take(39), Array.Empty<uint>());
                yield return Frames(3);
                var short39 = _editor.DebugLegalChip;
                lines.Add($"39 cards: \"{short39?.text}\"");
                ok &= short39?.text == $"39 {range} · 1 problem ▼";
                // (c) Three problems: a card four times, Pot of Greed (forbidden), a card limited to 1 twice.
                var list = _editor.DebugList;
                var pot = _cardPack.All.FirstOrDefault(c => c.Alias == 0 && c.Name == "Pot of Greed");
                var limited = _cardPack.All.FirstOrDefault(c => c.Alias == 0 && !c.IsExtraDeckMonster && list.Allowed(c.Code, _cardPack) == 1 && c.Code < 100000000);
                if (pot != null && limited != null && list.Allowed(pot.Code, _cardPack) == 0)
                {
                    var three = Main(33).Concat(Enumerable.Repeat(normals[11], 4)).Append(pot.Code).Concat(Enumerable.Repeat(limited.Code, 2)).ToList();
                    _editor.DebugSetDeck(three, Array.Empty<uint>());
                    yield return Frames(3);
                    var chip = _editor.DebugLegalChip;
                    string[] named = { _cardPack.Get(normals[11])!.Name, pot.Name, limited.Name };
                    var first3 = Plain(_editor.DebugProblemsText).Split('\n').Take(3).ToList();
                    bool problemsFirst = first3.Count == 3 && named.All(nm => first3.Any(l => l.Contains(nm)));
                    var scroll = root.GetComponentsInChildren<ScrollRect>().FirstOrDefault(s => s.gameObject.activeInHierarchy && Near(Lay((RectTransform)s.transform), new Rect(410, 964, 980, 76), 2.01f));
                    // (The block's scroll by the product's accessor: 0 at its top. It must have somewhere to scroll for the jump to show.)
                    if (chip is { } pc)
                    {
                        var look = Look(pc.rect);
                        bool padItem3 = PadKeyAnywhere("x:legal");
                        // The jump needs a block that scrolls: ten cards four times each (ten problems).
                        _editor.DebugSetDeck(normals.Take(10).SelectMany(c => Enumerable.Repeat(c, 4)), Array.Empty<uint>());
                        yield return Frames(3);
                        var chip10 = _editor.DebugLegalChip;
                        var look10 = chip10 is { } c10 ? Look(c10.rect) : default;
                        named = normals.Take(10).Select(c => _cardPack.Get(c)!.Name).ToArray();
                        yield return Click(_editor.DebugResultOnScreen(0)); // the focus elsewhere first
                        var most = _editor.DebugProblemsScroll.most;
                        _editor.DebugScrollProblems(most);
                        yield return Frames(2);
                        float scrolledTo = _editor.DebugProblemsScroll.at;
                        bool padItem = PadKeyAnywhere("x:legal");
                        if (look10.rt != null) yield return Click(OnScreen(look10.rt));
                        for (int f = 0; f < 60 && _editor.DebugProblemsScroll.at > 0.5f; f++) yield return null;
                        var firstNamed = _editor.DebugProblemLinks().FirstOrDefault().card;
                        var focus = _editor.DebugFocus;
                        bool jumped = scroll != null && most > 1 && scrolledTo > 1 && _editor.DebugProblemsScroll.at <= 0.5f && focus.zone == "Deck" && firstNamed != null && focus.card == firstNamed && named.Contains(firstNamed);
                        bool good = pc.text == $"40 {range} · 3 problems ▼" && Placed(pc.rect) && Same(look.fill, Ui.Hex("#6B2B26")) && Same(look.text, Ui.Hex("#FFE0DD")) && padItem3 && padItem && jumped && problemsFirst && chip10?.text == $"40 {range} · 10 problems ▼";
                        lines.Add($"3 problems: \"{pc.text}\" at {Shown(pc.rect)}, {Hex(look.fill)}/{Hex(look.text)}, pad item x:legal {padItem3}; the block's first lines are the problems ({problemsFirst}: {string.Join(" / ", first3)}); "
                                  + $"ten problems: \"{chip10?.text}\"; a click on it scrolls the block ({(scroll != null ? "" : "NO ScrollRect at 410,964,980x76; ")}scrolled to {scrolledTo:0} of {most:0}, then {_editor.DebugProblemsScroll.at:0}) to its top and focuses the first named card ({focus.zone} {focus.card}, first link {firstNamed})");
                        ok &= good;
                    }
                    else { lines.Add("3 problems: NO CHIP"); ok = false; }
                }
                else { lines.Add($"(cards for the problems under {list.Name}: Pot of Greed forbidden {pot != null}, a card limited to 1 {limited != null})"); ok = false; }
                // (d) No limits: "No ban list ▼" opens the ban list menu.
                _editor.DebugBanlist(b => b.Name == Banlist.None.Name);
                _editor.DebugSetDeck(forty, Array.Empty<uint>());
                yield return Frames(3);
                var none = _editor.DebugLegalChip;
                if (none is { } nc)
                {
                    var look = Look(nc.rect);
                    if (look.rt != null) yield return Click(OnScreen(look.rt));
                    bool opened = _editor.DebugBanMenuOpen;
                    if (opened) yield return Press(new[] { Key.Escape });
                    lines.Add($"No limits: \"{nc.text}\" {Hex(look.fill)}/{Hex(look.text)}, a click opens the ban list menu ({opened})");
                    ok &= nc.text == $"40 {range} · No ban list ▼" && Placed(nc.rect) && Same(look.fill, T.WarnBar) && Same(look.text, Ui.Hex("#FFE3A3")) && opened;
                }
                else { lines.Add("No limits: NO CHIP"); ok = false; }
                Report($"S2-3. the Main header's Legal chip: {string.Join("; ", lines)}", ok);
                if (tcg != null) _editor.DebugBanlist(b => b.Name == tcg);
            }

            // ==== Review G (4.9, 2A's fix): the merged message keeps 8 left of the Legal chip as the chip's words change =============
            // A 41-card Main with two copies of one card: both taken out within the merge window ("− X ×2"); the chip goes from
            // "· Legal" to "· 1 problem ▼" (39 cards). And the mirror: a 39-card Main, one card added twice (merged, 40 then 41 cards):
            // the chip narrows from "· 1 problem ▼" to "· Legal" while the message is up.
            {
                var lines = new List<string>();
                bool ok = true;
                var tcgName = _editor.DebugBanlists[Math.Max(0, Banlist.NewestTcg(_editor.DebugBanlists))].Name;
                IEnumerator Case(string what, IEnumerable<uint> deck, Func<IEnumerator> act, string wantChipEnd)
                {
                    _editor.DebugBanlist(b => b.Name == tcgName);
                    _editor.DebugSetDeck(deck, Array.Empty<uint>());
                    _editor.DebugClearSignals();
                    yield return Frames(3);
                    var chip0 = _editor.DebugLegalChip?.text ?? "";
                    yield return act();
                    for (int f = 0; f < 60 && !(_editor.DebugPill is { } pf && pf.alpha > 0.5f); f++) yield return null;
                    var pill = Named("ChangePill");
                    var chip = _editor.DebugLegalChip;
                    var pr = pill != null ? Lay(pill) : Rect.zero;
                    bool good = pill != null && chip is { } c && c.text.EndsWith(wantChipEnd) && Mathf.Abs(pr.xMax - (c.rect.xMin - 8)) < 0.6f && !pr.Overlaps(c.rect)
                                && (_editor.DebugPill?.text ?? "").Contains("×2");
                    lines.Add($"{what}: chip \"{chip0}\" -> \"{chip?.text}\" at {(chip is { } cc ? Shown(cc.rect) : "none")}; message \"{_editor.DebugPill?.text}\" at {Shown(pr)}{(good ? "" : " WRONG")}");
                    ok &= good;
                }
                uint twice = normals[20];
                yield return Case("41 cards, both copies of one out", Main(39).Concat(new[] { twice, twice }), () => Click(_editor.DebugDeckOnScreen(DeckSection.Main, 40))
                    .Concat(Then(() => Click(_editor.DebugDeckOnScreen(DeckSection.Main, 40)))).Concat(Then(() => Click(_editor.DebugDeckOnScreen(DeckSection.Main, 39))))
                    .Concat(Then(() => Click(_editor.DebugDeckOnScreen(DeckSection.Main, 39)))), "· 1 problem ▼");
                var extraCard = _cardPack.Get(normals[25])!;
                IEnumerator AddTwice()
                {
                    _editor.DebugSearch(extraCard.Name, CardSearch.SearchMode.NameOnly);
                    yield return Frames(3);
                    int slot = Math.Max(0, _editor.DebugPageNames().IndexOf(extraCard.Name));
                    yield return Click(_editor.DebugResultOnScreen(slot));
                    yield return Click(_editor.DebugResultOnScreen(slot));
                    yield return Click(_editor.DebugResultOnScreen(slot));
                }
                yield return Case("39 cards, one card added twice (40, 41)", Main(39), AddTwice, "· Legal");
                Report($"Review G. the merged message stays 8 left of the Legal chip as its words change: {string.Join("; ", lines)}", ok);
                _editor.DebugSearch("");
            }

            // ==== S2-4 the left column: the card grows; the rows stay put; the opening hand only with starters (left:fixed420) ===
            {
                var lines = new List<string>();
                bool ok = true;
                (string part, Rect rect, bool shown)? Part(List<(string part, Rect rect, bool shown)> l, string name) => l.Any(p => p.part == name) ? l.First(p => p.part == name) : ((string, Rect, bool)?)null;
                bool Check(string what, float cardAtLeast, bool campaign, bool wantOpening, bool? wantVersions)
                {
                    var l = _editor.DebugLeftLayout();
                    var notes = new List<string>();
                    if (l.Count == 0) { lines.Add($"{what}: DebugLeftLayout is empty"); return false; }
                    var card = Part(l, "card");
                    bool good = card is { } c && c.shown && c.rect.height >= cardAtLeast - 0.5f && Mathf.Abs(c.rect.y - 20) < 0.6f;
                    if (!good) notes.Add($"card {(card is { } cc ? Shown(cc.rect) : "missing")} (at least {cardAtLeast:0} tall from y 20)");
                    foreach (var (name, y) in new[] { ("row1", 740f), ("row2", 782f), ("row3", 824f) })
                    {
                        var p = Part(l, name);
                        bool needed = name != "row3" || campaign;
                        if (p is { } pp && pp.shown) { if (Mathf.Abs(pp.rect.y - y) > 0.6f || Mathf.Abs(pp.rect.height - 36) > 0.6f) { notes.Add($"{name} {Shown(pp.rect)} (want y {y:0}, 36 tall)"); good = false; } }
                        else if (needed) { notes.Add($"{name} missing"); good = false; }
                    }
                    var opening = Part(l, "opening");
                    if ((opening?.shown ?? false) != wantOpening) { notes.Add($"opening {(opening?.shown ?? false ? "shown" : "hidden")}"); good = false; }
                    var versions = Part(l, "versions");
                    if (wantVersions is bool wv && (versions?.shown ?? false) != wv) { notes.Add($"versions {(versions?.shown ?? false ? "shown" : "hidden")}"); good = false; }
                    var shown = l.Where(p => p.shown && p.rect.width > 0).ToList();
                    for (int i = 0; i < shown.Count; i++)
                        for (int j = i + 1; j < shown.Count; j++)
                            if (shown[i].rect.Overlaps(shown[j].rect)) { notes.Add($"{shown[i].part} overlaps {shown[j].part}"); good = false; }
                    lines.Add($"{what}: {string.Join(", ", l.Select(p => $"{p.part} {(p.shown ? Shown(p.rect) : "hidden")}"))}" + (notes.Count > 0 ? $" WRONG {string.Join("; ", notes)}" : ""));
                    return good;
                }
                // Free play, no versions, no starters: a long text card.
                yield return OpenFree(layoutDeck);
                _editor.DebugSearch("destroy");
                yield return Frames(3);
                var longName = _editor.DebugFocusLongText(1);
                yield return Frames(3);
                ok &= Check($"free play, {longName}", 640, false, wantOpening: false, wantVersions: false);
                var tip = LeftButton("Mark starter")?.GetComponent<TipOnHover>();
                bool tipOk = tip != null && tip.Title == "Mark starter" && tip.Body == "Mark the picked card as one that can start your combo. The left panel then shows your odds of opening with one.";
                lines.Add($"Mark starter's tooltip \"{tip?.Title}\" / \"{tip?.Body}\"");
                ok &= tipOk && longName != null;
                // The campaign's worst case: a card with versions, a starter marked.
                yield return OpenCampaign();
                yield return CampaignWorst();
                ok &= Check($"campaign, {campaignWorst ?? "NO card with versions found"}, a starter", 420, true, wantOpening: true, wantVersions: true);
                ok &= campaignWorst != null;
                Report($"S2-4. the left column (spec 4.3): {string.Join("; ", lines)}", ok);
                _editor.Close(); // (the starter isn't saved)
                yield return Frames(2);
            }

            // ==== S2-6 Card text size Larger: card text 25, the detail block 25 (best fit no lower than 18), bar labels as at Normal (type:noscale)
            {
                var size0 = FxSettings.TextSizeOverride;
                EditorLayoutRestore = () => FxSettings.TextSizeOverride = size0;
                (int card, int detail, float detailUsed, Dictionary<string, float> bar) Read()
                {
                    var cardText = _editor.DebugCardDetail.DebugTextView.GetComponentInChildren<Text>();
                    var detailWords = _editor.DebugDetailText;
                    var detail = root.GetComponentsInChildren<Text>().FirstOrDefault(t => Lay(t.rectTransform).xMax <= 400 && detailWords.Length > 0 && Plain(t.text) == detailWords);
                    float used = detail != null && detail.resizeTextForBestFit && detail.cachedTextGenerator.fontSizeUsedForBestFit > 0
                        ? detail.cachedTextGenerator.fontSizeUsedForBestFit / detail.pixelsPerUnit / (detail.rectTransform.lossyScale.y / root.lossyScale.y) : detail?.fontSize ?? 0;
                    var bar = _editor.DebugBar().Where(b => b.id != "namemenu").ToDictionary(b => b.id, b => _editor.DebugBarLook(b.id)?.fontSize ?? 0f);
                    return (cardText?.fontSize ?? 0, detail?.fontSize ?? 0, used, bar);
                }
                FxSettings.TextSizeOverride = 0;
                yield return OpenFree(layoutDeck);
                _editor.DebugSearch("destroy");
                yield return Frames(3);
                var name = _editor.DebugFocusLongText(1);
                yield return Frames(3);
                Canvas.ForceUpdateCanvases();
                var normal = Read();
                FxSettings.TextSizeOverride = 2;
                _editor.Close();
                yield return Frames(2);
                _editor.Open(layoutDeck);
                yield return Frames(3);
                _editor.DebugSearch("destroy");
                yield return Frames(3);
                _editor.DebugFocusLongText(1);
                yield return Frames(3);
                Canvas.ForceUpdateCanvases();
                var larger = Read();
                var barChanged = normal.bar.Where(kv => !larger.bar.TryGetValue(kv.Key, out var v) || Mathf.Abs(v - kv.Value) > 0.01f).Select(kv => kv.Key).ToList();
                Report($"S2-6. Card text size Larger ({name}): card text {normal.card} -> {larger.card}, the detail block {normal.detail} -> {larger.detail} (drawn at {larger.detailUsed:0.#}); bar labels unchanged ({(barChanged.Count == 0 ? "all" : "CHANGED " + string.Join(", ", barChanged))})",
                    normal.card == 18 && larger.card == 25 && larger.detail == 25 && larger.detailUsed >= 17.5f && barChanged.Count == 0 && normal.bar.Count == 14);
                FxSettings.TextSizeOverride = size0;
                EditorLayoutRestore = null;
                _editor.Close();
                yield return Frames(2);
            }

            // ==== S2-8 colour roles: no gold on the editor, starters wear the star, dialogs' main buttons blue (colour:goldstarter) =====
            {
                var golds = new[] { Ui.Hex("#FFC940"), Ui.Hex("#FFD86B"), Ui.Hex("#C9A227"), T.Gold, T.Highlight };
                var goldTags = new[] { "FFC940", "FFD86B", "C9A227", Hex(T.Gold), Hex(T.Highlight) };
                var charts = new Rect(410, 872, 980, 88);
                // Every Graphic under the editor that is gold, card faces (and the words drawn on cards) and DP amounts excepted. Two
                // more exemptions, each named in the row: the levels key's "■ Lv 5-6" swatch and its column (#FFD86B by 4.13, a colour
                // 7.2's S2-8 lists as gold: the spec's own conflict; inside the charts box only), and CardDetail's Level star icon
                // (the card's own mark, like a card face: a RawImage showing Icons.For("star") in the card's Stats rows).
                var starIcon = Icons.For("star");
                List<string> Golds(string where)
                {
                    var found = new List<string>();
                    foreach (var g in root.GetComponentsInChildren<Graphic>())
                    {
                        if (!g.gameObject.activeInHierarchy || g.color.a < 0.05f) continue;
                        if (g.GetComponentInParent<FaceTag>() != null || g.GetComponent<CardText>() != null) continue;
                        var r = Lay(g.rectTransform);
                        if (g is Text t)
                        {
                            if (t.text.Contains("DP")) continue;
                            foreach (Match m in Regex.Matches(t.text, @"<color=#?([0-9A-Fa-f]{6})", RegexOptions.IgnoreCase))
                                if (goldTags.Any(h => string.Equals(h, m.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                                    && !(string.Equals(m.Groups[1].Value, "FFD86B", StringComparison.OrdinalIgnoreCase) && charts.Contains(r.center)))
                                    found.Add($"{where}: \"{Plain(t.text)}\" has a gold run");
                        }
                        if (!golds.Any(c => Same(c, g.color))) continue;
                        if (Same(g.color, Ui.Hex("#FFD86B")) && charts.Contains(r.center)) continue;
                        if (g is RawImage raw && raw.texture == starIcon && g.transform.parent != null && g.transform.parent.name.StartsWith("Row") && g.transform.parent.parent?.name == "Stats") continue;
                        found.Add($"{where}: {g.transform.parent?.name}/{g.name} {Hex(g.color)} at {Shown(r)}");
                    }
                    return found;
                }
                var bad = new List<string>();
                yield return OpenFree(layoutDeck, forty.Take(12));
                // A starter marked on Main 0; the results show the deck's cards ("x3" in the deck).
                yield return Click(_editor.DebugDeckOnScreen(DeckSection.Main, 0));
                var mark = LeftButton("Mark starter");
                if (mark != null) yield return Click(OnScreen((RectTransform)mark.transform));
                _editor.DebugSearch(_cardPack.Get(forty[0])!.Name, CardSearch.SearchMode.NameOnly);
                yield return Frames(4);
                var marks = _editor.DebugTileMarks();
                var starters = marks.Where(m => m.starter).ToList();
                bool starOk = mark != null && starters.Count == 3 && starters.All(m => m.section == DeckSection.Main && _editor.DebugDeck.deck.Main[m.index] == forty[0]);
                bad.AddRange(Golds("the deck and results"));
                // The test hand (colour:goldstarter's other half, DeckEditor.cs, part 2D): a deck of the starter only, so every card in
                // the hand is a starter: each wears the star chip (#0E121B with a white icon), none a gold frame.
                _editor.DebugSetDeck(Enumerable.Repeat(forty[0], 12), Array.Empty<uint>());
                yield return Frames(2);
                _editor.DebugShowTestHand();
                yield return Frames(4);
                var handViews = root.GetComponentsInChildren<CardView>().Where(v => v.gameObject.activeInHierarchy && Mathf.Abs(Lay((RectTransform)v.transform).width - 136) < 1f).ToList();
                int handStars = handViews.Count(v => v.GetComponentsInChildren<Image>().Any(i => Same(i.color, Ui.Hex("#0E121B")) && i.GetComponentsInChildren<RawImage>().Any(r => Same(r.color, Color.white) && r.texture != null)));
                var handGold = Golds("the test hand");
                bool handOk = handViews.Count >= 5 && handStars == handViews.Count && handGold.Count == 0;
                bad.AddRange(handGold);
                _editor.ControllerBack();
                yield return Frames(2);
                // The decks list's folder headings: named, soft, bold, 18 or more; not gold.
                _editor.DebugLabelAndCopy("Redesign Folder");
                yield return Frames(2);
                var browserNames = _editor.DebugBrowser();
                yield return Frames(2);
                var headings = root.GetComponentsInChildren<Text>().Where(t => t.name == "FolderHeading" && t.gameObject.activeInHierarchy).ToList();
                bool headingsOk = headings.Count > 0 && headings.Count == browserNames.Count && headings.All(h => Same(h.color, T.TextSoft) && h.fontSize >= 18 && (h.fontStyle == FontStyle.Bold || h.font == Typography.Font(Face.Strong) || h.font == Typography.Font(Face.CondensedBold) || h.text.Contains("<b>")));
                bad.AddRange(Golds("the decks list"));
                _editor.DebugCloseBrowser();
                // The dialogs' main buttons: the leave question's Save, the name dialog's main button, the rename bar's Rename.
                Color? MainButton(string label, Rect notAt) => root.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy && b.GetComponentInChildren<Text>()?.text == label && !Near(Lay((RectTransform)b.transform), notAt, 1))
                    .Select(b => b.GetComponent<Image>()?.color).LastOrDefault();
                var barSave = _editor.DebugBar().FirstOrDefault(b => b.id == "save").rect;
                _editor.DebugAddAny();
                _editor.DebugBack();
                yield return Frames(3);
                var leaveSave = MainButton("Save", barSave);
                _editor.DebugLeaveAnswer("cancel");
                yield return Press(new[] { Key.LeftCtrl, Key.LeftShift, Key.S });
                var dialogMain = root.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy && _editor.DebugNameDialogOpen && b.GetComponentInChildren<Text>()?.text is string l && l != "Cancel" && Lay((RectTransform)b.transform).y > 140)
                    .Select(b => b.GetComponent<Image>()?.color).LastOrDefault();
                yield return Press(new[] { Key.Escape });
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = layoutDeck + " (copy) renamed";
                yield return Click(_editor.DebugBarButtonOnScreen("save"));
                var renameMain = MainButton("Rename", barSave);
                if (_editor.DebugRenameBarOpen) _editor.DebugRenameAnswer("cancel");
                bool blue = leaveSave is Color a && Same(a, EditorPalette.Action) && dialogMain is Color b2 && Same(b2, EditorPalette.Action) && renameMain is Color c2 && Same(c2, EditorPalette.Action);
                Report($"S2-8. colour roles: no gold under the editor ({(bad.Count == 0 ? "none" : string.Join("; ", bad.Take(5)))}; exempt: the levels key's '■ Lv 5-6' swatch and column, #FFD86B by 4.13, and the card panel's Level star icon, the card's own mark); "
                       + $"the starter's 3 copies wear the star ({starOk}: {string.Join(",", starters.Select(m => $"{m.section} {m.index}"))}); the test hand's {handViews.Count} starters wear the star chip ({handStars}) and no gold ({handOk}); the decks list's {headings.Count} headings named FolderHeading, soft, bold, 18+ ({headingsOk}); "
                       + $"main buttons blue: leave question's Save {(leaveSave is Color l1 ? Hex(l1) : "none")}, name dialog {(dialogMain is Color l2 ? Hex(l2) : "none")}, rename bar's Rename {(renameMain is Color l3 ? Hex(l3) : "none")}",
                    bad.Count == 0 && starOk && headingsOk && blue && handOk);
                _editor.DebugSetLabel("");
                _editor.Close();
                if (File.Exists(DeckFile(layoutDeck + " (copy)"))) File.Delete(DeckFile(layoutDeck + " (copy)"));
                _library.Refresh();
                yield return Frames(2);
            }

            // ==== S2-9 tile marks: kind letters, badge sizes, the limited badge dark on amber, Forbidden round (marks:nokind) ===
            {
                yield return OpenFree(layoutDeck);
                var list = _editor.DebugList;
                var pot = _cardPack.All.FirstOrDefault(c => c.Alias == 0 && c.Name == "Pot of Greed");
                // Three cards the list limits to 1: one in Main once and one in the Side once (both within their limit: amber), one in
                // Main twice (over its limit: the red problem square).
                var limitedOnes = _cardPack.All.Where(c => c.Alias == 0 && !c.IsExtraDeckMonster && list.Allowed(c.Code, _cardPack) == 1 && c.Code < 100000000).Take(3).ToList();
                var limited = limitedOnes.ElementAtOrDefault(0);
                var notes = new List<string>();
                bool ok = pot != null && limitedOnes.Count == 3 && list.Allowed(pot.Code, _cardPack) == 0;
                if (ok)
                {
                    // Main (large tiles): monsters, a Spell, a Trap, Pot of Greed, the limited card once; Extra: two; Side (small): the limited card once.
                    var over = limitedOnes[2];
                    var main = forty.Take(4).Concat(new[] { spell.Code, trap.Code, pot!.Code, limited!.Code, over.Code, over.Code }).Concat(extras.Take(2)).ToList();
                    _editor.DebugSetDeck(main, new[] { limitedOnes[1].Code });
                    yield return Frames(4);
                    var marks = _editor.DebugTileMarks();
                    var deck = _editor.DebugDeck.deck;
                    foreach (var (s, cards) in new[] { (DeckSection.Main, deck.Main), (DeckSection.Extra, deck.Extra), (DeckSection.Side, deck.Side) })
                        for (int i = 0; i < cards.Count; i++)
                        {
                            var m = marks.FirstOrDefault(x => x.section == s && x.index == i);
                            if (m.kind != Kind(cards[i])) notes.Add($"{s} {i} kind \"{m.kind}\" (want {Kind(cards[i])})");
                        }
                    var kindColours = new Dictionary<string, Color> { { "M", Ui.Hex("#FFD9A8") }, { "S", Ui.Hex("#A8F0D2") }, { "T", Ui.Hex("#F5B8DC") }, { "E", Ui.Hex("#E3DBFF") } };
                    // Each tile draws its letter in its colour on a #0E121B chip of the spec's size (16x18 small, 18x20 large).
                    void Letter(DeckSection s, int i, bool large)
                    {
                        var view = _editor.DebugPadView(_editor.DebugPadDeckKey(s, i));
                        string k = Kind((s == DeckSection.Main ? deck.Main : s == DeckSection.Extra ? deck.Extra : deck.Side)[i]);
                        var t = view?.GetComponentsInChildren<Text>().FirstOrDefault(x => x.text == k && Same(x.color, kindColours[k]));
                        var chip = t != null ? t.transform.parent?.GetComponent<Image>() : null;
                        var want = large ? new Vector2(18, 20) : new Vector2(16, 18);
                        var got = chip != null ? Lay(chip.rectTransform).size : Vector2.zero;
                        if (t == null || chip == null || !Same(chip.color, Ui.Hex("#0E121B")) || Vector2.Distance(got, want) > 0.6f) notes.Add($"{s} {i}: letter {k} {(t == null ? "not drawn" : $"on {(chip != null ? Hex(chip.color) : "no chip")} {got.x:0}x{got.y:0}")}");
                    }
                    Letter(DeckSection.Main, 0, true);
                    Letter(DeckSection.Main, 4, true);
                    Letter(DeckSection.Main, 5, true);
                    Letter(DeckSection.Extra, 0, false);
                    // Badges: Pot of Greed's Forbidden round with ✕ (26 on a large tile); the limited card dark on amber (26 large, 24 small).
                    int potAt = deck.Main.IndexOf(pot.Code), limAt = deck.Main.IndexOf(limited.Code);
                    var potMark = marks.FirstOrDefault(x => x.section == DeckSection.Main && x.index == potAt);
                    var limMark = marks.FirstOrDefault(x => x.section == DeckSection.Main && x.index == limAt);
                    if (potMark.badgeShape != "circle") notes.Add($"Forbidden badge \"{potMark.badge}\" is {potMark.badgeShape}");
                    if (potMark.badge != "✕") notes.Add($"Forbidden badge reads \"{potMark.badge}\" (want ✕)");
                    void Badge(DeckSection s, int i, float size, Color? fill, Color? text)
                    {
                        var view = _editor.DebugPadView(_editor.DebugPadDeckKey(s, i));
                        var badge = view != null ? view.transform.Find("Limit") as RectTransform : null;
                        var r = badge != null ? Lay(badge) : Rect.zero;
                        var img = badge != null ? badge.GetComponent<Image>() ?? badge.GetComponentInChildren<Image>() : null;
                        var t = badge != null ? badge.GetComponentInChildren<Text>() : null;
                        bool good = badge != null && Mathf.Abs(r.width - size) < 0.6f && Mathf.Abs(r.height - size) < 0.6f
                                    && (fill == null || img != null && Same(img.color, fill.Value)) && (text == null || t != null && Same(t.color, text.Value));
                        if (!good) notes.Add($"{s} {i} badge {(badge == null ? "missing" : $"{r.width:0}x{r.height:0} {(img != null ? Hex(img.color) : "-")}/{(t != null ? Hex(t.color) : "-")}")} (want {size:0}{(fill is Color f ? $" {Hex(f)}" : "")}{(text is Color tc ? $"/{Hex(tc)}" : "")})");
                    }
                    Badge(DeckSection.Main, potAt, 26, Ui.Hex("#D9433F"), Color.white);
                    Badge(DeckSection.Main, limAt, 26, Ui.Hex("#E3A21A"), Ui.Hex("#161B27"));
                    Badge(DeckSection.Side, 0, 24, Ui.Hex("#E3A21A"), Ui.Hex("#161B27"));
                    Badge(DeckSection.Main, deck.Main.IndexOf(over.Code), 26, Ui.Hex("#D9433F"), Color.white);
                    var overMark = marks.FirstOrDefault(x => x.section == DeckSection.Main && x.index == deck.Main.IndexOf(over.Code));
                    if (overMark.badgeShape != "square") notes.Add($"the over-limit badge is {overMark.badgeShape}");
                    if (limMark.badge != "1" || limMark.badgeShape != "square") notes.Add($"the limited badge reads \"{limMark.badge}\" ({limMark.badgeShape})");
                    // Result tiles carry the letter too.
                    _editor.DebugSearch(spell.Name, CardSearch.SearchMode.NameOnly);
                    yield return Frames(3);
                    int slot = _editor.DebugPageNames().IndexOf(spell.Name);
                    var rv = slot >= 0 ? _editor.DebugPadView(_editor.DebugPadResultKey(slot)) : null;
                    if (rv == null || !rv.GetComponentsInChildren<Text>().Any(x => x.text == "S" && Same(x.color, kindColours["S"]))) notes.Add($"the result {spell.Name} has no S");
                }
                Report($"S2-9. tile marks: kind letters M/S/T/E right on every tile of a mixed deck and on a result; badges 26 on large tiles and 24 on small, Limited dark on amber, Forbidden a round ✕"
                       + (notes.Count > 0 ? $": WRONG {string.Join("; ", notes.Take(8))}" : ""), ok && notes.Count == 0);
            }

            // ==== S2-12 the bot test: Cancel only while games run (bot:cancel) ==========================================
            {
                yield return OpenFree(layoutDeck);
                Button? Cancel() => root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.gameObject.activeInHierarchy && Lay((RectTransform)b.transform).xMax <= 400 && b.GetComponentInChildren<Text>()?.text == "Cancel");
                Button? Play() => LeftButton("Play");
                var play0 = Play();
                var idleRect = play0 != null ? Lay((RectTransform)play0.transform) : Rect.zero;
                bool idle = Cancel() == null && play0 != null && play0.interactable && Near(idleRect, new Rect(20, 968, 360, 36)) && play0.GetComponentInChildren<Text>()?.text == "Play 100 games";
                if (play0 != null) yield return Click(OnScreen((RectTransform)play0.transform));
                for (int f = 0; f < 120 && Cancel() == null; f++) yield return null;
                var cancel = Cancel();
                var play1 = Play();
                var label1 = play1?.GetComponentInChildren<Text>()?.text ?? "";
                bool running = cancel != null && Near(Lay((RectTransform)cancel.transform), new Rect(266, 968, 114, 36)) && play1 != null && !play1.interactable
                               && Near(Lay((RectTransform)play1.transform), new Rect(20, 968, 240, 36)) && Regex.IsMatch(label1, @"^Playing… \d+ of \d+$") && PadKeyAnywhere("p:cancel");
                if (cancel != null) yield return Click(OnScreen((RectTransform)cancel.transform));
                for (int f = 0; f < 120 && Cancel() != null; f++) yield return null;
                var play2 = Play();
                bool after = Cancel() == null && play2 != null && play2.interactable && Near(Lay((RectTransform)play2.transform), new Rect(20, 968, 360, 36)) && !PadKeyAnywhere("p:cancel");
                Report($"S2-12. the bot test: idle, no Cancel and Play 100 games full width ({idle}: {Shown(idleRect)}); running, Cancel at 266,968 and Play off, 240 wide, \"{label1}\" ({running}); after Cancel, Cancel gone and Play back ({after})",
                    idle && running && after);
                _editor.Close();
                yield return Frames(2);
            }

            // ==== S2-16 one row per ban list; the current list once (ban:twins) ==============================================
            {
                yield return OpenFree(layoutDeck);
                _editor.DebugOpenBanMenu();
                yield return Frames(2);
                var names = _editor.DebugBanMenuRows().Where(r => !r.StartsWith("# ")).Select(r => r.TrimStart('✓', ' ').Split(new[] { " · " }, StringSplitOptions.None)[0]).ToList();
                yield return Press(new[] { Key.Escape });
                string Content(Banlist b) => (b.Whitelist ? "W|" : "B|") + string.Join(",", b.Limits.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value}"));
                var lists = _editor.DebugBanlists;
                var byContent = names.Select(n => (name: n, list: lists.FirstOrDefault(l => l.Name == n))).Where(x => x.list != null).GroupBy(x => Content(x.list!)).Where(g => g.Count() > 1)
                    .Select(g => string.Join(" = ", g.Select(x => x.name))).ToList();
                int newest = Banlist.NewestTcg(lists);
                var current = newest >= 0 ? lists[newest] : null;
                int currentRows = current == null ? 0 : names.Count(n => lists.FirstOrDefault(l => l.Name == n) is Banlist b && Content(b) == Content(current));
                // The list hidden as a twin (risk 10) still loads for a deck that names it in its #banlist note.
                var hidden = lists.Where(l => !names.Contains(l.Name)).ToList();
                string twinLoads = "no list hidden";
                bool twinOk = true;
                if (hidden.Count > 0)
                {
                    const string twinDeck = "redesign twin deck";
                    File.WriteAllText(DeckFile(twinDeck), $"#created by check\n#banlist {hidden[0].Name}\n#main\n{string.Join("\n", forty)}\n#extra\n!side\n");
                    _library.Refresh();
                    _editor.Close();
                    _editor.Open(twinDeck);
                    yield return Frames(3);
                    twinLoads = $"a deck noting the hidden {hidden[0].Name} opens under {_editor.BanlistName}";
                    twinOk = _editor.BanlistName == hidden[0].Name;
                    _editor.Close();
                    File.Delete(DeckFile(twinDeck));
                    _library.Refresh();
                }
                Report($"S2-16. the ban list menu lists {names.Count} lists, no two with the same content ({(byContent.Count == 0 ? "none" : "TWINS " + string.Join("; ", byContent.Take(4)))}); the current list ({current?.Name}) shows once ({currentRows}); {twinLoads}",
                    names.Count > 3 && byContent.Count == 0 && currentRows == 1 && twinOk);
            }

            // ==== S2-15 Save's bars: 406,98,998x40, clear of the Main header; their buttons 36 tall at y 2 (savebar:old) =========
            {
                var lines = new List<string>();
                bool ok = true;
                void Look(string what, RectTransform? bar)
                {
                    var header = MainHeader();
                    if (bar == null || header == null) { lines.Add($"{what} {(bar == null ? "MISSING" : "")} {(header == null ? "(no Main header)" : "")}"); ok = false; return; }
                    var r = Lay(bar);
                    var buttons = bar.GetComponentsInChildren<Button>().Select(b => Lay((RectTransform)b.transform)).ToList();
                    bool buttonsOk = buttons.Count > 0 && buttons.All(b => Mathf.Abs(b.height - 36) < 0.6f && Mathf.Abs(b.y - (r.y + 2)) < 0.6f);
                    bool good = Near(r, new Rect(406, 98, 998, 40)) && !r.Overlaps(header.Value) && buttonsOk;
                    lines.Add($"{what} {Shown(r)}, buttons {string.Join(" ", buttons.Select(b => $"{b.y - r.y:0}+{b.height:0}"))}, the Main header {Shown(header.Value)}{(good ? "" : " WRONG")}");
                    ok &= good;
                }
                yield return OpenFree(layoutDeck);
                _editor.DebugAskHowToSave(true);
                yield return Frames(2);
                Look("Save's bar", Named("SaveBar"));
                _editor.DebugAskHowToSave(false);
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = layoutDeck + " renamed";
                yield return Click(_editor.DebugBarButtonOnScreen("save"));
                Look("the rename bar", Named("RenameBar"));
                if (_editor.DebugRenameBarOpen) _editor.DebugRenameAnswer("cancel");
                _editor.DebugTextFields().First(f => f.name == "deck name").field.text = layoutDeck;
                yield return Press(new[] { Key.LeftCtrl, Key.S });
                _editor.Close();
                var recovery = Path.Combine(own, "recovery.txt");
                File.WriteAllText(recovery, "#recovery " + layoutDeck + "\n#recovery-time 2026-12-11 10:00\n#created by check\n#main\n" + string.Join("\n", forty.Take(10)) + "\n#extra\n!side\n");
                _editor.Open(layoutDeck);
                yield return Frames(4);
                Look("the recovery bar", Named("RecoveryBar"));
                Report($"S2-15. Save's bars sit at 406,98,998x40 over the context row, clear of the Main header (4.13): {string.Join("; ", lines)}", ok);
                _editor.Close();
                if (File.Exists(recovery)) File.Delete(recovery);
                yield return Frames(2);
            }

            // ==== JAK-115 1: Delete of a deck with unsaved changes leaves no recovery copy (delete:keepsrecovery) ===============
            {
                const string doomed = "redesign delete changed";
                yield return OpenFree(doomed);
                bool kept = _editor.DebugAddAny(); // a change: the recovery copy is written
                var recovery = Path.Combine(own, "recovery.txt");
                bool written = File.Exists(recovery) && File.ReadAllText(recovery).Contains(doomed);
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck"));
                bool deleted = !File.Exists(DeckFile(doomed));
                bool noCopy = !File.Exists(recovery) || !File.ReadAllText(recovery).Contains(doomed);
                _editor.Close();
                yield return Frames(2);
                _editor.Open(null);
                yield return Frames(4);
                bool offered = _editor.DebugRecoveryOffered;
                Report($"Delete of a deck with unsaved changes (the recovery copy written: {kept && written}) deletes it ({deleted}) and leaves no recovery copy of it ({noCopy}); reopened, nothing is offered to restore ({!offered})",
                    kept && written && deleted && noCopy && !offered);
                _editor.Close();
                if (File.Exists(recovery)) File.Delete(recovery);
                yield return Frames(2);
            }

            // ==== Review I (2D's fix): the recovery bar offering deck B stays through deleting another deck, and Restore brings B back ===
            {
                const string deckA = "redesign recovery a", deckB = "redesign recovery b";
                var recovery = Path.Combine(own, "recovery.txt");
                yield return OpenFree(deckA);
                yield return OpenFree(deckB);
                _editor.Close();
                var bCards = forty.Take(10).ToList();
                File.WriteAllText(recovery, "#recovery " + deckB + "\n#recovery-time 2026-12-11 10:00\n#created by check\n#main\n" + string.Join("\n", bCards) + "\n#extra\n!side\n");
                _editor.Open(deckB);
                yield return Frames(4);
                bool offered = _editor.DebugRecoveryOffered;
                _editor.DebugOpenFromList(deckA);
                yield return Frames(3);
                if (_editor.DebugLeaveDialogOpen) { _editor.DebugLeaveAnswer("discard"); yield return Frames(3); }
                bool openedA = _editor.CurrentDeckName == deckA;
                _editor.DebugAddAny();
                yield return Click(_editor.DebugNameMenuButtonOnScreen);
                yield return Click(_editor.DebugNameMenuItemOnScreen(3));
                yield return Click(_editor.DebugQuestionButtonOnScreen("Delete deck"));
                bool deletedA = !File.Exists(DeckFile(deckA));
                var bar = Named("RecoveryBar");
                string barWords = bar != null ? string.Join(" ", bar.GetComponentsInChildren<Text>().Select(t => Plain(t.text))) : "";
                bool stillB = _editor.DebugRecoveryOffered && barWords.Contains(deckB);
                var restore = bar != null ? bar.GetComponentsInChildren<Button>().FirstOrDefault(b => b.GetComponentInChildren<Text>()?.text == "Restore them") : null;
                if (restore != null) yield return Click(OnScreen((RectTransform)restore.transform));
                yield return Frames(3);
                bool restored = _editor.CurrentDeckName == deckB && _editor.DebugDeck.deck.Main.SequenceEqual(bCards);
                Report($"Review I. the recovery bar offers {deckB} ({offered}); {deckA} opened ({openedA}), changed and deleted ({deletedA}); the bar still offers {deckB} ({stillB}: \"{barWords}\"); Restore brings it back ({restored}: {_editor.CurrentDeckName}, {_editor.DebugDeck.deck.Main.Count} cards)",
                    offered && openedA && deletedA && stillB && restored);
                _editor.Close();
                foreach (var n in new[] { deckA, deckB }) if (File.Exists(DeckFile(n))) File.Delete(DeckFile(n));
                if (File.Exists(recovery)) File.Delete(recovery);
                _library.Refresh();
                yield return Frames(2);
            }

            // ==== JAK-115 11: the name menu and the Import / Export menu show the keyboard highlight on their first row ===========
            {
                var lines = new List<string>();
                bool ok = true;
                yield return OpenFree(layoutDeck);
                foreach (var (what, open, firstRow, isOpen) in new (string, Func<IEnumerator>, Func<RectTransform?>, Func<bool>)[]
                         {
                             ("the name menu", () => Click(_editor.DebugNameMenuButtonOnScreen), () => Named("SaveAsItem"), () => _editor.DebugNameMenuOpen),
                             ("Import / Export", () => Click(_editor.DebugBarButtonOnScreen("files")), () => root.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "FilesRow" && r.gameObject.activeInHierarchy), () => _editor.DebugFilesMenuOpen),
                         })
                {
                    yield return open();
                    // Opened, then the keys used (Down, Up: back on the first row; the keyboard is now the last input).
                    yield return Press(new[] { Key.DownArrow });
                    yield return Press(new[] { Key.UpArrow });
                    yield return Frames(2);
                    var row = firstRow();
                    var mark = root.GetComponentsInChildren<RectTransform>().LastOrDefault(r => r.name == "KeyHighlight" && r.gameObject.activeInHierarchy);
                    float alpha = mark != null ? mark.GetComponentsInChildren<Graphic>().Select(g => g.color.a * (g.GetComponentInParent<CanvasGroup>()?.alpha ?? 1)).DefaultIfEmpty(0).Max() : 0;
                    bool onFirst = mark != null && row != null && Lay(mark).Contains(Lay(row).center) && alpha > 0.5f;
                    lines.Add($"{what}: open {isOpen()}, the highlight {(mark == null ? "MISSING" : $"at {Shown(Lay(mark))} (alpha {alpha:0.00})")} on the first row {(row != null ? Shown(Lay(row)) : "-")}: {onFirst}");
                    ok &= isOpen() && onFirst;
                    yield return Shot(what == "the name menu" ? "name-menu-keys" : "files-menu-keys");
                    yield return Press(new[] { Key.Escape });
                }
                Report($"the menus' keyboard highlight on their first row (JAK-115 11): {string.Join("; ", lines)}", ok);
            }

            // ==== The shots (spec 7.3), S2-13 targets at 1280x720 and 1280x800, the recovery bar's shot (JAK-115 7) =============
            {
                var targetLines = new List<string>();
                bool targetsOk = true;
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    if (Screen.width != w || Screen.height != h)
                    {
                        Screen.SetResolution(w, h, FullScreenMode.Windowed);
                        yield return new WaitForSecondsRealtime(1.2f);
                    }
                    yield return OpenFree(layoutDeck, Main(60));
                    yield return Shot("main60");
                    _editor.DebugSetDeck(Main(3), Array.Empty<uint>());
                    yield return Shot("main3");
                    _editor.DebugSetDeck(Main(48), Array.Empty<uint>());
                    yield return Shot("main48");
                    _editor.DebugSetDeck(forty.Concat(extras), side15);
                    yield return Shot("extra15-side15");
                    var pot = _cardPack.All.FirstOrDefault(c => c.Alias == 0 && c.Name == "Pot of Greed");
                    var limited = _cardPack.All.FirstOrDefault(c => c.Alias == 0 && !c.IsExtraDeckMonster && _editor.DebugList.Allowed(c.Code, _cardPack) == 1 && c.Code < 100000000);
                    if (pot != null && limited != null)
                    {
                        _editor.DebugSetDeck(Main(33).Concat(Enumerable.Repeat(normals[11], 4)).Append(pot.Code).Concat(Enumerable.Repeat(limited.Code, 2)), Array.Empty<uint>());
                        yield return Shot("problems");
                    }
                    _editor.DebugSetDeck(forty, Array.Empty<uint>());
                    _editor.DebugSearch("destroy");
                    yield return Frames(3);
                    _editor.DebugFocusLongText(1);
                    yield return Shot("left-full-text");
                    // S2-13: every target 24 px or more both ways; the pickers end in ▼; the role chips off are neutral.
                    if (h != 1080)
                    {
                        _editor.DebugClearFilters();
                        _editor.DebugSearch("");
                        yield return Frames(3);
                        float scale = root.lossyScale.x;
                        var targets = _editor.DebugTargets();
                        var small = targets.Where(t => t.rect.width * scale < 24 - 0.05f || t.rect.height * scale < 24 - 0.05f).Select(t => $"{t.what} {t.rect.width * scale:0.0}x{t.rect.height * scale:0.0}").ToList();
                        var rts = root.GetComponentsInChildren<RectTransform>().Where(r => r.gameObject.activeInHierarchy).ToList();
                        // (The pickers and chips are Ui.Clickable, not Selectables: found by their pad names, #pick-<id> and #chip-<token>.)
                        var pickers = rts.Where(r => r.name.StartsWith("#pick-", StringComparison.Ordinal)).ToList();
                        var pickersPlaced = pickers.Count(r => { var l = Lay(r); return l.x >= 1409 && Mathf.Abs(l.y - 136) < 0.6f && Mathf.Abs(l.height - 36) < 0.6f && Mathf.Abs(l.width - 85) < 0.6f; });
                        int arrows = pickers.Count(p => p.GetComponentsInChildren<Text>().Any(t => t.text == "▼" && Same(t.color, T.TextSoft)));
                        var chips = rts.Where(r => r.name.StartsWith("#chip-", StringComparison.Ordinal)).ToList();
                        var chipsPlaced = chips.Count(r => { var l = Lay(r); return l.x >= 1409 && (Mathf.Abs(l.y - 56) < 0.6f || Mathf.Abs(l.y - 96) < 0.6f) && Mathf.Abs(l.height - 36) < 0.6f && Mathf.Abs(l.width - 97) < 0.6f; });
                        int neutral = chips.Count(c => c.GetComponent<Image>() is Image ci && Same(ci.color, T.Inset));
                        // Every chip has its icon but the three 4.11's label-fit rule lets drop it: Sp. Summon, S/T removal, Board wipe.
                        var iconless = chips.Where(c => !c.GetComponentsInChildren<RawImage>().Any(r => r.texture != null && r.gameObject.activeInHierarchy))
                            .Select(c => Regex.Replace(c.GetComponentInChildren<Text>()?.text ?? c.name, "<.*?>", "")).OrderBy(x => x).ToList();
                        bool iconsOk = iconless.SequenceEqual(new[] { "Board wipe", "S/T removal", "Sp. Summon" }.OrderBy(x => x));
                        targetLines.Add($"{w}x{h}: {targets.Count} targets, smallest {(targets.Count > 0 ? targets.Min(t => Mathf.Min(t.rect.width, t.rect.height) * scale) : 0):0.0} px{(small.Count > 0 ? $" UNDER 24: {string.Join(", ", small.Take(5))}" : "")}; pickers with ▼ {arrows} of {pickers.Count} ({pickersPlaced} at y 136, 85x36); role chips off neutral {neutral} of {chips.Count} ({chipsPlaced} 97x36 at y 56 / 96), without an icon: {string.Join(", ", iconless)}");
                        targetsOk &= targets.Count > 30 && small.Count == 0 && pickers.Count == 5 && pickersPlaced == 5 && arrows == 5 && chips.Count == 10 && chipsPlaced == 10 && neutral == 10 && iconsOk;
                    }
                    // Hints: the mouse's, then the pad's (the Highlight style, so the shot shows the frame, not the Cursor style's diamond).
                    Put(new Vector2(Screen.width / 2f, Screen.height / 2f));
                    yield return Frames(2);
                    yield return Shot("hints-mouse");
                    var style0 = PadSettings.Style;
                    EditorLayoutRestore = () => PadSettings.Style = style0;
                    PadSettings.Style = PadStyle.Highlight;
                    yield return PadTap(GamepadButton.DpadRight);
                    yield return PadTap(GamepadButton.DpadRight);
                    yield return Shot("hints-pad", padShot: true);
                    PadSettings.Style = style0;
                    EditorLayoutRestore = null;
                    Put(off + new Vector2(4, 4));
                    yield return Frames(3);
                    // The recovery bar up.
                    yield return Press(new[] { Key.LeftCtrl, Key.S });
                    _editor.Close();
                    var recovery = Path.Combine(own, "recovery.txt");
                    File.WriteAllText(recovery, "#recovery " + layoutDeck + "\n#recovery-time 2026-12-11 10:00\n#created by check\n#main\n" + string.Join("\n", forty.Take(10)) + "\n#extra\n!side\n");
                    _editor.Open(layoutDeck);
                    yield return Frames(4);
                    yield return Shot("recovery-bar");
                    _editor.Close();
                    if (File.Exists(recovery)) File.Delete(recovery);
                    // The campaign's worst left column.
                    yield return OpenCampaign();
                    yield return CampaignWorst();
                    yield return Shot("left-worst");
                    // (The versions panel shown in the campaign, so S2-4's campaign case is seen, not only computed.)
                    if (campaignWorst != null) yield return Shot("left-versions");
                    else Report($"(a campaign card with versions for the redesign-left-versions shot at {Screen.width}x{Screen.height})", false);
                    _editor.Close();
                    // Card text size Larger, at 1920x1080 only.
                    if (h == 1080)
                    {
                        var size0 = FxSettings.TextSizeOverride;
                        EditorLayoutRestore = () => FxSettings.TextSizeOverride = size0;
                        FxSettings.TextSizeOverride = 2;
                        _editor.Open(layoutDeck);
                        yield return Frames(3);
                        _editor.DebugSearch("destroy");
                        yield return Frames(3);
                        _editor.DebugFocusLongText(1);
                        yield return Shot("larger-text");
                        _editor.Close();
                        // Review J (2C's fix): in the campaign at Larger, every result's caption ("own N" / "not owned") is drawn whole: one
                        // generated line, and its box holds the line.
                        yield return OpenCampaign();
                        _editor.DebugSearch("");
                        yield return Frames(4);
                        Canvas.ForceUpdateCanvases();
                        var unders = root.GetComponentsInChildren<Text>().Where(t => t.gameObject.activeInHierarchy && (t.name == "Under" || t.transform.parent?.name == "Under")).ToList();
                        var cut = unders.Where(t =>
                        {
                            var gen = t.cachedTextGenerator;
                            float need = t.preferredHeight;
                            return gen.lineCount != 1 || need > t.rectTransform.rect.height + 0.5f || t.text.Contains("…");
                        }).Select(t => $"\"{Plain(t.text)}\" ({t.cachedTextGenerator.lineCount} lines, needs {t.preferredHeight:0.#} of {t.rectTransform.rect.height:0.#})").ToList();
                        var words = unders.Select(t => Plain(t.text)).Distinct().ToList();
                        Report($"Review J. at Larger in the campaign, the {unders.Count} result captions are drawn whole ({string.Join(", ", words.Take(4))}){(cut.Count > 0 ? $": CUT {string.Join("; ", cut.Take(4))}" : "")}",
                            unders.Count > 0 && cut.Count == 0 && words.All(w => Regex.IsMatch(w, @"^own \d+$") || w == "not owned" || w == "Forbidden" || w == "not legal"));
                        yield return Shot("larger-text-campaign");
                        FxSettings.TextSizeOverride = size0;
                        EditorLayoutRestore = null;
                        _editor.Close();
                    }
                    yield return Frames(2);
                }
                Report($"S2-13. every target of the base screen 24 px or more both ways at 1280x720 and 1280x800, the five pickers end in ▼, the ten role chips off are neutral (T.Inset): {string.Join("; ", targetLines)}", targetsOk);
                Report($"the check's cursor diamond is off every redesign shot (JAK-115 10){(cursorLeft.Count > 0 ? $": STILL ON {string.Join(", ", cursorLeft)}" : "")}", cursorLeft.Count == 0);
            }

            // Tidy.
            foreach (var n in new[] { layoutDeck, layoutDeck + " (copy)", layoutDeck + " renamed", layoutDeck + " (copy) renamed", "redesign delete changed" })
                if (File.Exists(DeckFile(n))) File.Delete(DeckFile(n));
            _library.Refresh();
            if (_editor.IsOpen) _editor.Close();
            yield return Frames(3);
        }
#endif
    }
}

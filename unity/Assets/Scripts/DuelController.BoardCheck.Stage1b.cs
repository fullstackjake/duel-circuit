using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-94 stage 1 rows, U2's part (docs/dev/BOARD-STAGE1-SPEC-2026-12-17.md): S1-3 (no zone read by its
    /// number in the log or a choice), S1-6 (owner tags up to 8 letters), S1-7b (speech bubbles between the plates), S1-7c
    /// (the Field Spell backdrop) and S1-8a/b (the dark plate under hints). They run after U1's rows on staged boards of
    /// their own (the check's duel is paused) and put back the window, the layout, the mats, the seats' names, the history,
    /// the decision, Reduced motion and the tempo on every exit path. Their mutants: `oldlog`, `zonenumbers` (S1-3),
    /// `sixletters` (S1-6), `oldbubble` (S1-7b), `brightfield` (S1-7c), `noplate` (S1-8a, S1-8b).
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator BoardStage1bRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden, ignore0 = BoardView.DebugIgnorePointer, log0 = _view.LogOpen;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            int hiddenSeat0 = _view.HiddenSeat;
            var (names0, decks0) = _view.DebugNames;
            names0 = (string[])names0.Clone();
            decks0 = (string[])decks0.Clone();
            var mats0 = new[] { _view.Mat.DebugSave(0), _view.Mat.DebugSave(1) };
            var pending = _view.Prompt.Current;
            _paused = true; // the check's duel holds still under the staged boards
            BoardView.DebugIgnorePointer = true; // the real mouse holds nothing open
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: S1b rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            var rows = Stage1Flat(BoardStage1bBody(folder, report));
            while (true)
            {
                object? current;
                try
                {
                    if (!rows.MoveNext()) break;
                    current = rows.Current;
                }
                catch (Exception ex)
                {
                    report($"S1b rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows catch their own exceptions above).
            Playmat.DebugFieldArt = null;
            _view.DebugClearBubbles();
            if (_view.DrawerState.open) _view.ToggleHistory();
            _view.SetHistory(_history);
            _view.HiddenSeat = hiddenSeat0;
            for (int p = 0; p < 2; p++) _view.SetPlayerName(p, names0[p], decks0[p]);
            for (int p = 0; p < 2; p++) _view.Mat.DebugRestore(p, mats0[p]);
            _view.Fx.Tempo = tempo0;
            FxSettings.ReducedMotionOverride = reduced0;
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            if (_view.LogOpen != log0) _view.ToggleLog();
            _view.Dialogs.SetHidden(hidden0);
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.Render(_board);
            _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            _view.ShowChoices(pending, false);
            BoardView.DebugIgnorePointer = ignore0;
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"S1b rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0})", Screen.width == width0 && Screen.height == height0);

            // Last (it replaces the check's duel, and the app quits after these rows): S1-6 through the real path.
            var watched = Stage1Flat(BoardStage1bWatched(folder, report));
            while (true)
            {
                object? current;
                try
                {
                    if (!watched.MoveNext()) break;
                    current = watched.Current;
                }
                catch (Exception ex)
                {
                    report($"S1-6 real watched duel stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            BoardView.DebugIgnorePointer = ignore0;
        }

        /// <summary>
        /// S1-6 through the real code path: a watched CPU-vs-CPU duel started by <c>NewDuel</c> with roster characters
        /// (Shepherd Wren, Puppetmistress Nadia), so the names come from the roster, the history from the duel's own
        /// messages and the tags from <c>OwnerTag</c>. Measured in the RECENT strip and the drawer once both seats have played.
        /// </summary>
        private IEnumerator BoardStage1bWatched(string folder, Action<string, bool> Report)
        {
            int Find(string name) => _roster.FindIndex(p => p.Name == name);
            int bottom = Find("Shepherd Wren"), top = Find("Puppetmistress Nadia");
            if (bottom < 0 || top < 0) { Report($"S1-6 real watched duel: the roster has Shepherd Wren ({bottom}) and Puppetmistress Nadia ({top})", false); yield break; }
            _pickCharacter[0] = bottom; _pickDeck[0] = _roster[bottom].Decks[0];
            _pickCharacter[1] = top; _pickDeck[1] = _roster[top].Decks[0];
            BoardView.DebugIgnorePointer = true;
            if (_view.DevPanel) _view.DevPanel = false; // the RECENT strip is the play layout's
            if (_view.LogOpen) _view.ToggleLog();
            seed = 5;
            NewDuel();
            _paused = false;
            speedIndex = 5;
            UpdateControls();
            // Run until both seats have something in the history (beyond the turn markers), or a minute and a half.
            var deadline = Time.realtimeSinceStartup + 90;
            bool Played(int seat) => _history != null && _history.Entries.Any(e => e.Player == seat && e.Kind != HistoryKind.Turn);
            while (Time.realtimeSinceStartup < deadline && !(Played(0) && Played(1)) && !_announcedResult) yield return null;
            _paused = true;
            UpdateControls();
            bool watching = _view.HiddenSeat == -1 && _human == null;
            var names = _view.DebugNames.names;
            string want0 = OwnerTags.Short(_roster[bottom].Name), want1 = OwnerTags.Short(_roster[top].Name);
            _view.Dialogs.SetHidden(true);
            _view.DebugClearBubbles();
            _view.DebugHideDetail();
            var until = Time.unscaledTime + 0.5f;
            while (Time.unscaledTime < until) { _view.DebugHideDetail(); yield return null; }
            var problems = new List<string>();
            if (!watching) problems.Add($"not a watched duel (hidden seat {_view.HiddenSeat}, human {_human != null})");
            if (!(Played(0) && Played(1))) problems.Add($"the duel did not give both seats a history entry ({_history?.Entries.Count ?? 0} entries)");
            if (names[0] != _roster[bottom].Name) problems.Add($"seat 0 is named \"{names[0]}\"");
            var recent = _view.DebugRecentTags();
            Debug.Log($"board check: note S1-6 real {Screen.width}x{Screen.height}: RECENT tags {string.Join(", ", recent.Select(t => $"\"{t.text}\" {t.size}px {t.lines} line(s) {Fmt(t.glyphs)} in {Fmt(t.band)}"))}");
            const float Tol = 0.5f;
            int measured = 0;
            foreach (var t in recent)
            {
                measured++;
                bool inside = t.glyphs.xMin >= t.band.xMin - Tol && t.glyphs.xMax <= t.band.xMax + Tol && t.glyphs.yMin >= t.band.yMin - Tol && t.glyphs.yMax <= t.band.yMax + Tol;
                if ((t.text != want0 && t.text != want1) || t.lines != 1 || t.size < UiTheme.Floor || !inside)
                    problems.Add($"RECENT: \"{t.text}\" {t.lines} lines at {t.size}, glyphs {Fmt(t.glyphs)} in band {Fmt(t.band)}");
            }
            if (!recent.Any(t => t.text == want0)) problems.Add($"no RECENT tile tagged \"{want0}\" ({string.Join(", ", recent.Select(t => t.text))})");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "board-s1-recent-real.png"));
            yield return null;
            _view.ToggleHistory();
            yield return null;
            yield return null;
            var drawer = _view.DebugDrawerTags();
            foreach (var t in drawer)
            {
                measured++;
                if ((t.text != want0 && t.text != want1) || t.lines != 1 || t.size < UiTheme.Floor || t.glyphs.xMax > t.box.xMax + Tol || t.glyphs.xMin < t.box.xMin - 1.5f)
                    problems.Add($"drawer: \"{t.text}\" {t.lines} lines at {t.size}, glyphs {Fmt(t.glyphs)} in {Fmt(t.box)}");
            }
            if (!drawer.Any(t => t.text == want0)) problems.Add($"no drawer row tagged \"{want0}\"");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "board-s1-drawer-real.png"));
            yield return null;
            _view.ToggleHistory();
            Report($"S1-6 real watched duel (Shepherd Wren vs Puppetmistress Nadia, {_history?.Entries.Count ?? 0} history entries, "
                   + $"{Screen.width}x{Screen.height}): every RECENT and drawer tag is \"{want0}\" or \"{want1}\", one line, at the floor or above, "
                   + $"inside its box ({measured} tags measured){(problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : "")}",
                problems.Count == 0 && measured >= 2);
        }

        // ---- Colour maths: Contrast and Over(colour, surface) are the pad check's (DuelController.PadCheck.Marker) ----------

        /// <summary>A colour laid over an opaque surface at an alpha of its own (sRGB values blended).</summary>
        private static Color Over(Color top, float alpha, Color under) => new Color(
            top.r * alpha + under.r * (1 - alpha), top.g * alpha + under.g * (1 - alpha), top.b * alpha + under.b * (1 - alpha), 1);

        // ---- Core messages for the staged narrator and history --------------------------------------------------------------

        private static void Loc(List<byte> b, int controller, uint location, uint sequence, uint position)
        {
            b.Add((byte)controller);
            b.Add((byte)location);
            b.AddRange(BitConverter.GetBytes(sequence));
            b.AddRange(BitConverter.GetBytes(position));
        }

        private static byte[] AttackMessage(int attacker, uint fromZone, int defender, uint toZone, bool direct)
        {
            var b = new List<byte> { Ygo.Engine.Msg.Attack };
            Loc(b, attacker, Location.MZone, fromZone, 0x1);
            if (direct) Loc(b, 0, 0, 0, 0);
            else Loc(b, defender, Location.MZone, toZone, 0x1);
            return b.ToArray();
        }

        private static byte[] SummonMessage(uint code, int controller, uint zone)
        {
            var b = new List<byte> { Ygo.Engine.Msg.Summoning };
            b.AddRange(BitConverter.GetBytes(code));
            Loc(b, controller, Location.MZone, zone, 0x1);
            return b.ToArray();
        }

        private IEnumerator BoardStage1bBody(string folder, Action<string, bool> Report)
        {
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-{name}.png"));
                yield return null;
            }
            IEnumerator Wait(float seconds)
            {
                var until = Time.unscaledTime + seconds;
                while (Time.unscaledTime < until) yield return null;
            }
            IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            IEnumerator UseLayout(bool dev)
            {
                if (_view.DevPanel == dev) yield break;
                _view.DevPanel = dev;
                yield return null;
            }
            var fx = _view.Fx;
            _view.Dialogs.SetHidden(true); // the duel's pending decision stays out of the shots
            if (_view.LogOpen) _view.ToggleLog();
            fx.Tempo = 1;
            FxSettings.ReducedMotionOverride = false;

            // Cards for the staged boards (a picture may show: shots stay under build/).
            var monsters = _cardPack!.All.Where(i => (i.Type & CardType.Monster) != 0 && !i.IsExtraDeckMonster && i.Alias == 0)
                .Select(i => i.Code).OrderBy(c => c).Take(6).ToList();
            var extras = _cardPack.All.Where(i => i.IsExtraDeckMonster && i.Alias == 0).Select(i => i.Code).OrderBy(c => c).Take(3).ToList();
            uint fieldSpell = _cardPack.All.Where(i => (i.Type & CardType.Spell) != 0 && (i.Type & CardType.Field) != 0 && i.Alias == 0)
                .Select(i => i.Code).OrderBy(c => c).FirstOrDefault();
            FieldCard Plain(uint code) => new FieldCard { Code = code, Position = 0x1, Type = _cardPack.Get(code)?.Type ?? 0x21, IsPublic = true };

            // A full board: five cards in each hand, cards in every pile, a monster each side; a Field Spell on each side if asked.
            BoardState Full(int turnPlayer, bool withFieldSpells)
            {
                var b = StageBoard(8, turnPlayer, Ygo.Engine.Phase.Main1, 8000, 8000,
                    monsters: new[] { (0, 2, StageMonster(monsters[0], 1800)), (1, 2, StageMonster(monsters[1], 1500)) });
                for (int p = 0; p < 2; p++)
                {
                    var pb = b.Players[p];
                    for (int i = 0; i < 5; i++) pb.Hand.Add(Plain(monsters[i % monsters.Count]));
                    for (int i = 0; i < 3; i++) pb.Graveyard.Add(Plain(monsters[(i + 2) % monsters.Count]));
                    for (int i = 0; i < 2; i++) pb.Banished.Add(Plain(monsters[(i + 3) % monsters.Count]));
                    foreach (var x in extras) pb.ExtraDeck.Add(Plain(x));
                    if (withFieldSpells && fieldSpell != 0) pb.SpellTraps[5] = Plain(fieldSpell);
                }
                return b;
            }
            IEnumerator Begin(BoardState b)
            {
                fx.Clear();
                _view.ClearCallouts();
                _view.HideAttackArrow();
                _view.DebugClearBubbles();
                _view.Render(b);
                _view.DebugResetLp(b.Players[0].LifePoints, b.Players[1].LifePoints);
                yield return null;
                yield return null;
            }
            // Both seats' mats as a picture mat (vera: the brightest, infernity: a dark one).
            bool UseMat(string id)
            {
                var picture = Playmat.LoadCustom(id);
                if (picture == null) return false;
                for (int p = 0; p < 2; p++) _view.Mat.SetTheme(p, _view.Mat.ThemeOf(p), picture);
                return true;
            }
            const float Tol = 0.5f;
            static Rect Shrunk(Rect r, float by) => Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by);
            static bool Inside(Rect inner, Rect outer, float tol) =>
                inner.xMin >= outer.xMin - tol && inner.yMin >= outer.yMin - tol && inner.xMax <= outer.xMax + tol && inner.yMax <= outer.yMax + tol;
            static bool Hits(Rect a, Rect b) => a.width > 0 && b.width > 0 && Shrunk(a, Tol).Overlaps(Shrunk(b, Tol));

            // ==== S1-3: no log line and no choice label reads a zone by its number ==============================================
            {
                // Over the check's whole duel (every line and decision the board was given since the app started)...
                var seen = _view.DebugZoneNumbered.ToList();
                int lines = _view.DebugLogLinesSeen, labels = _view.DebugLabelsSeen;
                // ...and a staged narrator's attack lines and every zone's words (so the row never passes on a duel with no attack).
                var probe = new List<string>();
                var narrator = new DuelNarrator(_cardPack, "Mika", "Shepherd Wren") { Viewer = 0 };
                narrator.Line += l => probe.Add(l);
                narrator.Handle(AttackMessage(0, 2, 1, 2, false));
                narrator.Handle(AttackMessage(1, 0, 0, 4, false));
                narrator.Handle(AttackMessage(1, 3, 0, 0, true));
                int attackLines = probe.Count;
                var zoneWords = new List<string>();
                foreach (int viewer in new[] { 0, -1 })
                    for (byte c = 0; c < 2; c++)
                    {
                        for (uint seq = 0; seq < 7; seq++)
                        {
                            zoneWords.Add(DuelText.Zone(new CardRef(0, c, Location.MZone, seq), viewer));
                            zoneWords.Add(DuelText.CardPlace(new CardRef(0, c, Location.MZone, seq), viewer, false));
                        }
                        for (uint seq = 0; seq < 6; seq++) zoneWords.Add(DuelText.Zone(new CardRef(0, c, Location.SZone, seq), viewer));
                    }
                var bad = seen.Concat(probe.Where(l => BoardView.ZoneByNumber.IsMatch(l)).Select(l => $"probe log: {l}"))
                    .Concat(zoneWords.Where(w => BoardView.ZoneByNumber.IsMatch(w)).Select(w => $"probe label: {w}")).ToList();
                Report($"S1-3 no log line or choice label reads a zone by number (the duel: {lines} log lines, {labels} labels and titles; "
                       + $"a staged narrator: {attackLines} attack lines, e.g. \"{probe.FirstOrDefault()?.Trim()}\"; {zoneWords.Count} zone words, e.g. \"{zoneWords[0]}\")"
                       + (bad.Count > 0 ? $"; NUMBERED ({bad.Count}): {string.Join(" | ", bad.Take(5))}" : ""),
                    bad.Count == 0 && lines > 0 && labels > 0 && attackLines == 3);
            }

            if (!UseMat("vera")) Report("S1b the bright mat picture vera was found", false);
            _view.ShowChoices(null, false); // no decision up: the RECENT strip and the waiting line show

            // ==== S1-6: watching, the owner tags show a first name up to 8 letters ==============================================
            {
                int hiddenBefore = _view.HiddenSeat;
                var (namesBefore, decksBefore) = _view.DebugNames;
                namesBefore = (string[])namesBefore.Clone();
                decksBefore = (string[])decksBefore.Clone();
                var history = new DuelHistory(_cardPack, "Shepherd Wren", "Coralie Fenn");
                history.Handle(SummonMessage(monsters[0], 0, 2));
                history.Handle(SummonMessage(monsters[1], 1, 2));
                history.Handle(SummonMessage(monsters[2], 0, 1));
                _view.HiddenSeat = -1; // watching a CPU-vs-CPU duel
                _view.SetPlayerName(0, "Shepherd Wren", "Staged");
                _view.SetPlayerName(1, "Coralie Fenn", "Staged");
                _view.SetHistory(history);
                var problems = new List<string>();
                int measured = 0;
                foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    yield return UseLayout(false);
                    yield return Begin(Full(0, false));
                    _view.ShowChoices(null, false); // (the decision list's place follows the layout)
                    _view.DebugHideDetail();
                    yield return Wait(0.4f);
                    var recent = _view.DebugRecentTags();
                    var mine = recent.Where(t => t.text.StartsWith("SHEPH")).ToList();
                    if (mine.Count == 0) problems.Add($"{w}x{h}: no RECENT tile of Shepherd's ({recent.Count} tiles: {string.Join(", ", recent.Select(t => t.text))})");
                    foreach (var t in mine)
                    {
                        measured++;
                        if (t.text != "SHEPHERD" || t.lines != 1 || t.size < UiTheme.Floor || !Inside(t.glyphs, t.band, Tol))
                            problems.Add($"{w}x{h} RECENT: \"{t.text}\" {t.lines} lines at {t.size}, glyphs {Fmt(t.glyphs)} in band {Fmt(t.band)}");
                    }
                    var other = recent.FirstOrDefault(t => !t.text.StartsWith("SHEPH")).text ?? "";
                    Debug.Log($"board check: note S1-6 {w}x{h}: RECENT tags {string.Join(", ", recent.Select(t => $"\"{t.text}\" {t.size}px {t.lines} line(s) {Fmt(t.glyphs)} in {Fmt(t.band)}"))}");
                    yield return Shot($"s1-recent-{w}x{h}");
                    _view.ToggleHistory();
                    yield return null;
                    yield return null;
                    var drawer = _view.DebugDrawerTags();
                    var tags = drawer.Where(t => t.text.StartsWith("SHEPH")).ToList();
                    if (tags.Count == 0) problems.Add($"{w}x{h}: no drawer row of Shepherd's ({drawer.Count} rows)");
                    foreach (var t in tags)
                    {
                        measured++;
                        // (A glyph's quad carries the font atlas's padding: the "S" quad starts a pixel left of the column's edge.)
                        if (t.text != "SHEPHERD" || t.lines != 1 || t.size < UiTheme.Floor || t.glyphs.xMax > t.box.xMax + Tol || t.glyphs.xMin < t.box.xMin - 1.5f)
                            problems.Add($"{w}x{h} drawer: \"{t.text}\" {t.lines} lines at {t.size}, glyphs {Fmt(t.glyphs)} in {Fmt(t.box)}");
                    }
                    if (w == 1920) yield return Shot($"s1-drawer-{w}x{h}");
                    _view.ToggleHistory();
                    if (other != "CORALIE") problems.Add($"{w}x{h}: Coralie Fenn's tag \"{other}\"");
                }
                Report($"S1-6 watching, Shepherd Wren's tag is \"SHEPHERD\" on one line, at the floor or above, inside its box in the RECENT band and the drawer "
                       + $"at 1280x720 and 1920x1080 ({measured} tags measured){(problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : "")}",
                    problems.Count == 0 && measured >= 4);
                _view.SetHistory(_history);
                _view.HiddenSeat = hiddenBefore;
                for (int p = 0; p < 2; p++) _view.SetPlayerName(p, namesBefore[p], decksBefore[p]);
                _view.Render(Full(0, false));
            }

            // ==== S1-6c: every character's tag shows whole in a callout's Who box and a chain row's (JAK-127) =====================
            {
                int hiddenBefore = _view.HiddenSeat;
                var (namesBefore, decksBefore) = _view.DebugNames;
                namesBefore = (string[])namesBefore.Clone();
                decksBefore = (string[])decksBefore.Clone();
                var cast = Ygo.Engine.AI.Personality.LoadFolder(FindDataFolder("personalities", "personalities"))
                    .Select(c => c.Name).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList();
                _view.HiddenSeat = -1; // watching: the tags are first names
                var cut = new List<string>();
                int drawn = 0, eights = 0;
                float calloutBox = 0, rowBox = 0;
                var link = new TrackedLink { Number = 1, Code = monsters[0], Controller = 0, Location = Location.MZone, Sequence = 2, State = LinkState.Resolving };
                var noLinks = new List<TrackedLink>();
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    yield return UseLayout(false);
                    yield return Begin(Full(0, false));
                    int n = 0;
                    foreach (var name in cast)
                    {
                        string want = OwnerTags.Short(name);
                        if (w == 1280 && h == 720 && want.Length == 8 && !want.EndsWith("…")) eights++;
                        _view.SetPlayerName(0, name, "Staged");
                        _view.DebugCallout(monsters[0], 0, 1);
                        var callout = _view.DebugCalloutWho();
                        _view.ClearCallouts();
                        _view.ShowChain(noLinks);
                        _view.ShowChain(new List<TrackedLink> { link });
                        var rows = _view.DebugChainWho();
                        drawn++;
                        calloutBox = callout.width;
                        if (callout.text != want) cut.Add($"{w}x{h} callout \"{callout.text}\" for {name} (want \"{want}\")");
                        if (rows.Count != 1) cut.Add($"{w}x{h} {rows.Count} chain rows for {name}");
                        else
                        {
                            rowBox = rows[0].width;
                            if (rows[0].text != want) cut.Add($"{w}x{h} chain row \"{rows[0].text}\" for {name} (want \"{want}\")");
                            else if (n == 0 && _view.DebugChainWhoOverStripe() > 0) cut.Add($"{w}x{h} chain row's Who box is over its owner stripe");
                        }
                        if (++n % 20 == 0) yield return null;
                    }
                    if (w == 1920)
                    {
                        // A shot: the widest 8-letter tag in both boxes.
                        _view.SetPlayerName(0, "Shepherd Wren", "Staged");
                        _view.DebugCallout(monsters[0], 0, 1);
                        _view.ShowChain(noLinks);
                        _view.ShowChain(new List<TrackedLink> { link });
                        yield return Wait(0.4f);
                        yield return Shot($"s1-whoboxes-{w}x{h}");
                        _view.ClearCallouts();
                    }
                }
                _view.ShowChain(noLinks);
                _view.HiddenSeat = hiddenBefore;
                for (int p = 0; p < 2; p++) _view.SetPlayerName(p, namesBefore[p], decksBefore[p]);
                Report($"S1-6c all {cast.Count} character tags (OwnerTags.Short of personalities/*.profile names; {eights} of 8 letters) drawn whole in a callout's Who box "
                       + $"({calloutBox:0} wide) and a chain row's ({rowBox:0} wide) at 1280x720, 1280x800 and 1920x1080 ({drawn} drawn, {cut.Count} cut)"
                       + (cut.Count > 0 ? ": " + string.Join("; ", cut.Take(6)) : ""),
                    cut.Count == 0 && cast.Count >= 113 && drawn == cast.Count * 3);
            }

            // ==== S1-6d: a 52-letter player name shrinks, then is cut, inside its plate and clear of the Turn tag (JAK-127) =========
            {
                const string LongName = "Wilhelmina Bartholomew Featherstonehaughs-Montgomery";
                var (namesBefore, decksBefore) = _view.DebugNames;
                namesBefore = (string[])namesBefore.Clone();
                decksBefore = (string[])decksBefore.Clone();
                var problems = new List<string>();
                string seen = "";
                int measured = 0;
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        _view.SetPlayerName(0, LongName, "Staged");
                        yield return Begin(Full(0, false)); // seat 0's turn: its Turn tag is up
                        yield return null;
                        var (text, size, glyphs) = _view.DebugPlateName(0);
                        var (pane, _, tab, turnTag) = _view.DebugPlateRects(0);
                        var where = $"{w}x{h} {(dev ? "developer" : "play")} layout";
                        measured++;
                        seen = $"\"{text}\" at {size}";
                        var wrong = new List<string>();
                        if (!Inside(glyphs, pane, Tol)) wrong.Add($"glyphs {Fmt(glyphs)} outside the plate {Fmt(pane)}");
                        if (!Inside(tab, pane, Tol)) wrong.Add($"name tab {Fmt(tab)} outside the plate {Fmt(pane)}");
                        if (_view.ActivePanel != 0) wrong.Add("the Turn tag is not up");
                        if (Hits(glyphs, turnTag)) wrong.Add($"glyphs {Fmt(glyphs)} under the Turn tag {Fmt(turnTag)}");
                        if (Hits(tab, turnTag)) wrong.Add($"name tab {Fmt(tab)} under the Turn tag {Fmt(turnTag)}");
                        if (size < UiTheme.Floor) wrong.Add($"font {size}");
                        if (!text.EndsWith("…") || !LongName.StartsWith(text.TrimEnd('…'))) wrong.Add($"drawn \"{text}\" (want the name's start and \"…\")");
                        if (wrong.Count > 0) problems.Add($"{where}: {string.Join(", ", wrong)}");
                        if (!dev && w == 1920) yield return Shot($"s1-longname-{w}x{h}");
                    }
                }
                for (int p = 0; p < 2; p++) _view.SetPlayerName(p, namesBefore[p], decksBefore[p]);
                _view.Render(Full(0, false));
                Report($"S1-6d a {LongName.Length}-letter name ({seen}) stays inside its plate, its tab too, clear of the Turn tag, at the floor or above, "
                       + $"cut with \"…\" at 1280x720, 1280x800 and 1920x1080, both layouts ({measured} of 6 measured)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : ""),
                    problems.Count == 0 && measured == 6 && LongName.Length == 52);
            }

            // ==== S1-7b: speech bubbles between the plates ======================================================================
            const string Said = "Down to pocket change, friend. Still enough to pay you back!"; // 60 characters
            {
                var problems = new List<string>();
                int measured = 0;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        yield return Begin(Full(0, false));
                        _view.DebugBubble(0, Said);
                        _view.DebugBubble(1, Said);
                        yield return Wait(0.35f); // the pop is over: full size
                        var bubbles = _view.DebugBubbles();
                        var (field, header) = _view.DebugFieldAndHeader;
                        var piles = _view.DebugPiles();
                        var hands = _view.DebugHandRects();
                        var where = $"{w}x{h} {(dev ? "developer" : "play")} layout";
                        if (bubbles.Count != 2) { problems.Add($"{where}: {bubbles.Count} bubbles"); continue; }
                        if (piles.Count != 8 || hands.Count == 0) problems.Add($"{where}: {piles.Count} piles, {hands.Count} hand cards drawn");
                        foreach (var b in bubbles)
                        {
                            measured++;
                            var pane = _view.DebugPlateRects(b.seat).pane;
                            var wrong = new List<string>();
                            if (!Inside(b.rect, field, Tol)) wrong.Add($"outside the field {Fmt(field)}");
                            if (b.rect.width > pane.width + Tol) wrong.Add($"wider ({b.rect.width:0}) than the pane ({pane.width:0})");
                            for (int p = 0; p < 2; p++)
                                if (Hits(b.rect, _view.DebugPlateRects(p).pane)) wrong.Add($"over plate {p}'s pane {Fmt(_view.DebugPlateRects(p).pane)}");
                            foreach (var pile in piles)
                            {
                                if (Hits(b.rect, pile.pile)) wrong.Add($"over pile {pile.name} {Fmt(pile.pile)}");
                                if (Hits(b.rect, pile.labelRect)) wrong.Add($"over pile label {pile.name} {Fmt(pile.labelRect)}");
                            }
                            foreach (var card in hands) if (Hits(b.rect, card)) { wrong.Add($"over a hand card {Fmt(card)}"); break; }
                            if (Hits(b.rect, header)) wrong.Add($"over the header {Fmt(header)}");
                            foreach (var o in bubbles) if (o.seat != b.seat && Hits(b.rect, o.rect)) wrong.Add("over the other bubble");
                            if (b.lines > 3 || b.lines < 1) wrong.Add($"{b.lines} lines");
                            if (b.size < UiTheme.Floor) wrong.Add($"font {b.size}");
                            if (wrong.Count > 0) problems.Add($"{where} seat {b.seat} {Fmt(b.rect)}: {string.Join(", ", wrong)}");
                            else Debug.Log($"board check: note S1-7b {where} seat {b.seat}: {Fmt(b.rect)}, pane {Fmt(pane)}, {b.lines} lines at {b.size}, \"{b.text}\"");
                        }
                        if (!dev) yield return Shot($"s1-bubbles-vera-{w}x{h}");
                    }
                }
                // Reduced motion: no pop (scale 1 on every frame from the first).
                FxSettings.ReducedMotionOverride = true;
                yield return UseLayout(false);
                yield return Begin(Full(0, false));
                _view.DebugBubble(1, Said);
                int frames = 0;
                var scales = new List<float>();
                for (var until = Time.unscaledTime + 0.4f; Time.unscaledTime < until; frames++)
                {
                    var b = _view.DebugBubbles();
                    if (b.Count > 0 && Mathf.Abs(b[0].scale - 1) > 0.001f) scales.Add(b[0].scale);
                    yield return null;
                }
                FxSettings.ReducedMotionOverride = false;
                // The dark mat too, at the two sizes the other shots use.
                if (UseMat("infernity"))
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                    {
                        yield return Resize(w, h);
                        yield return Begin(Full(0, false));
                        _view.DebugBubble(0, Said);
                        _view.DebugBubble(1, Said);
                        yield return Wait(0.35f);
                        yield return Shot($"s1-bubbles-infernity-{w}x{h}");
                    }
                else problems.Add("the dark mat picture infernity was not found");
                UseMat("vera");
                _view.DebugClearBubbles();
                Report($"S1-7b both bubbles with a 60-character line sit in the field between the plates, no wider than a pane, over no pane, pile, "
                       + $"pile label, hand card, the header or each other, in at most 3 lines at the floor or above, at 1920x1080, 1280x720 and 1280x800 "
                       + $"in both layouts ({measured} of 12 measured); Reduced motion: scale 1 on {frames - scales.Count} of {frames} frames"
                       + (problems.Count > 0 ? "; " + string.Join("; ", problems.Take(6)) : "") + (scales.Count > 0 ? $"; POPPED {string.Join(", ", scales.Take(4).Select(s => s.ToString("0.00")))}" : ""),
                    problems.Count == 0 && measured == 12 && frames >= 5 && scales.Count == 0 && Said.Length == 60);
            }

            // ==== S1-7c: the Field Spell backdrop is dimmed and shaded ==========================================================
            {
                var white = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                white.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
                white.Apply();
                Playmat.DebugFieldArt = white; // a flat white test picture, never a card's
                var problems = new List<string>();
                var notes = new List<string>();
                yield return UseLayout(false);
                if (fieldSpell == 0) problems.Add("no Field Spell in the card data");
                foreach (var mat in new[] { "vera", "infernity" })
                {
                    if (!UseMat(mat)) { problems.Add($"no mat picture {mat}"); continue; }
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                    {
                        yield return Resize(w, h);
                        yield return Begin(Full(0, false)); // no Field Spell first, so the art fades in
                        yield return Wait(1f);
                        _view.Render(Full(0, true));
                        yield return Wait(0.6f); // 0.30 at 1.2/s: 0.25 s
                        for (int p = 0; p < 2; p++)
                        {
                            var (a, grey, shade) = _view.Mat.DebugFieldSpell(p);
                            if (Mathf.Abs(a - Playmat.FieldArtAlpha) > 0.01f || Mathf.Abs(grey - Playmat.FieldArtGrey) > 0.01f || Mathf.Abs(shade - Playmat.FieldShadeAlpha) > 0.01f)
                                problems.Add($"{mat} {w}x{h} seat {p}: art {a:0.00} at grey {grey:0.00}, shade {shade:0.00}");
                        }
                        yield return Shot($"s1-fieldspell-{mat}-{w}x{h}");
                    }
                }
                // The contrast rule (design note E): with each flat test picture the zone frame and both borders keep at least
                // min(their contrast on the bare mat, 3.0), on the bright and dark mat blocks and on black. Read back from the mat.
                var (artA, artGrey, shadeA) = _view.Mat.DebugFieldSpell(0);
                var surfaces = new[] { ("vera", Ui.Hex("#BDB190")), ("infernity", Ui.Hex("#61130E")), ("black", Color.black) };
                var pictures = new[] { ("white", Color.white), ("yellow", Ui.Hex("#FFE600")), ("red", Ui.Hex("#FF5A5A")), ("black", Color.black) };
                var marks = new[] { ("zone frame", new Color(Playmat.ZoneNeutral.r, Playmat.ZoneNeutral.g, Playmat.ZoneNeutral.b, 0.8f)), ("blue border", Ui.Hex("#4FA3FF")), ("red border", Ui.Hex("#FF5A5A")) };
                int cases = 0;
                foreach (var (sn, surface) in surfaces)
                    foreach (var (pn, picture) in pictures)
                    {
                        var under = Over(Color.black, shadeA, Over(new Color(picture.r * artGrey, picture.g * artGrey, picture.b * artGrey), artA, surface));
                        foreach (var (mn, mark) in marks)
                        {
                            cases++;
                            float bare = Contrast(Over(mark, surface), surface), now = Contrast(Over(mark, under), under);
                            if (now < Mathf.Min(bare, 3f) - 0.005f) problems.Add($"{mn} on {sn} under {pn} art {now:0.00}:1 (bare {bare:0.00}:1)");
                            if (pn == "white" && sn != "black") notes.Add($"{mn} on {sn} {now:0.00}");
                        }
                    }
                // Gone with the Field Spell.
                _view.Render(Full(0, false));
                yield return Wait(0.6f);
                var gone = _view.Mat.DebugFieldSpell(0);
                var gone1 = _view.Mat.DebugFieldSpell(1);
                if (gone.artAlpha > 0.001f || gone.shadeAlpha > 0.001f || gone1.artAlpha > 0.001f || gone1.shadeAlpha > 0.001f)
                    problems.Add($"after the Field Spell left: art {gone.artAlpha:0.00}/{gone1.artAlpha:0.00}, shade {gone.shadeAlpha:0.00}/{gone1.shadeAlpha:0.00}");
                // Reduced motion: the target on the first frame, both ways.
                FxSettings.ReducedMotionOverride = true;
                _view.Render(Full(0, true));
                var calmIn = _view.Mat.DebugFieldSpell(0);
                _view.Render(Full(0, false));
                var calmOut = _view.Mat.DebugFieldSpell(0);
                FxSettings.ReducedMotionOverride = false;
                if (Mathf.Abs(calmIn.artAlpha - Playmat.FieldArtAlpha) > 0.01f || Mathf.Abs(calmIn.shadeAlpha - Playmat.FieldShadeAlpha) > 0.01f || calmOut.artAlpha > 0.001f || calmOut.shadeAlpha > 0.001f)
                    problems.Add($"Reduced motion: in {calmIn.artAlpha:0.00}/{calmIn.shadeAlpha:0.00}, out {calmOut.artAlpha:0.00}/{calmOut.shadeAlpha:0.00} on the same frame");
                Playmat.DebugFieldArt = null;
                UnityEngine.Object.Destroy(white);
                Report($"S1-7c a Field Spell's flat white test art settles at alpha {artA:0.00}, grey {artGrey:0.00}, shade {shadeA:0.00} (want 0.30, 0.70, 0.40) on vera and infernity at 1280x720 and 1920x1080, "
                       + $"goes with the card, jumps in Reduced motion; the contrast rule holds in {cases - problems.Count(p => p.Contains(":1"))} of {cases} cases ({string.Join(", ", notes)})"
                       + (problems.Count > 0 ? "; " + string.Join("; ", problems.Take(6)) : ""), problems.Count == 0 && cases == 36);
                UseMat("vera");
            }

            // ==== S1-8a, S1-8b: the dark plate under the waiting line and the pile labels =========================================
            {
                var problems = new List<string>();
                var contrasts = new List<string>();
                int checkedPlates = 0;
                var waiting = _view.DebugWaiting;
                Color? plateColor = null;
                bool Recipe(Text t, string what)
                {
                    checkedPlates++;
                    var plate = Ui.HintPlateOf(t);
                    if (plate == null || !plate.gameObject.activeInHierarchy) { problems.Add($"{what} \"{t.text}\": no plate"); return false; }
                    var c = plate.color;
                    plateColor = c;
                    // Classic: the literal, to the value. Ink black: its role.
                    var want = UiTheme.Palette == Palette.Classic ? Ui.Hex("#0A0E16") : Ui.HintPlateColor;
                    if (Mathf.Abs(c.r - want.r) > 0.01f || Mathf.Abs(c.g - want.g) > 0.01f || Mathf.Abs(c.b - want.b) > 0.01f || Mathf.Abs(c.a - 0.85f) > 0.01f)
                        problems.Add($"{what}: plate colour {c}");
                    // In the parent's space: the words' rect grown by (8, 3) inside the plate's; on screen: the drawn glyphs inside the plate.
                    var words = Ui.HintTextRect(t);
                    var prt = plate.rectTransform;
                    var plateLocal = new Rect((Vector2)prt.localPosition - prt.sizeDelta / 2, prt.sizeDelta);
                    // JAK-96: a Large pile label's plate has no room above and below (the pile over it is 1 unit away), so it grows by (8, 0).
                    float growY = BoardDisplay.LargeLabels && what.Contains(" pile ") ? 0 : 3;
                    var grown = Rect.MinMaxRect(words.xMin - 8, words.yMin - growY, words.xMax + 8, words.yMax + growY);
                    if (!Inside(grown, plateLocal, 0.01f)) problems.Add($"{what}: plate {Fmt(plateLocal)} does not hold the words grown by (8, {growY}) {Fmt(grown)}");
                    var glyphs = BoardView.GlyphRect(t);
                    var onScreen = BoardView.ScreenRect(prt);
                    if (!Inside(glyphs, onScreen, 2f)) problems.Add($"{what}: drawn words {Fmt(glyphs)} outside the plate {Fmt(onScreen)}");
                    if (plate.raycastTarget) problems.Add($"{what}: the plate takes clicks");
                    if (prt.GetSiblingIndex() > t.transform.GetSiblingIndex() && prt.parent == t.transform.parent) problems.Add($"{what}: the plate is over the words");
                    return true;
                }
                foreach (var mat in new[] { "vera", "infernity" })
                {
                    if (!UseMat(mat)) { problems.Add($"no mat picture {mat}"); continue; }
                    foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                    {
                        yield return Resize(w, h);
                        yield return UseLayout(false);
                        yield return Begin(Full(1, false)); // their turn, no decision: the waiting line shows
                        _view.ShowChoices(null, false);
                        yield return null;
                        yield return null;
                        if (waiting.text.Length == 0) problems.Add($"{mat} {w}x{h}: no waiting line");
                        else Recipe(waiting, $"{mat} {w}x{h} waiting line");
                        foreach (var pile in _view.DebugPiles())
                            if (pile.label == null) problems.Add($"{mat} {w}x{h} pile {pile.name}: no label");
                            else Recipe(pile.label, $"{mat} {w}x{h} pile {pile.name} label");
                        yield return Shot($"s1-hints-{mat}-{w}x{h}");
                    }
                }
                // A still board: the plates re-measure only when their words change (the waiting line's dots, twice a second).
                {
                    int measures0 = HintPlateFollower.DebugMeasures, frames = 0;
                    var still = Time.unscaledTime + 1f;
                    while (Time.unscaledTime < still) { frames++; yield return null; }
                    int measures = HintPlateFollower.DebugMeasures - measures0;
                    Debug.Log($"board check: note S1-8a a still board for 1 s: {measures} plate measures over {frames} frames");
                    if (frames < 10 || measures > 4) problems.Add($"a still board re-measured its plates {measures} times over {frames} frames (at most 4: the waiting line's dots)");
                }
                // Empty text: no plate. The waiting line while a decision is up, and a scratch hint set to "" and to spaces.
                _view.ShowChoices(new ChoiceSet { Title = "", Prompt = new IdlePrompt() }, false);
                yield return null;
                yield return null;
                var waitPlate = Ui.HintPlateOf(waiting);
                bool waitingHidden = waiting.text.Length == 0 && (waitPlate == null || !waitPlate.gameObject.activeSelf);
                _view.ShowChoices(null, false);
                var scratchRt = Ui.Placed("ScratchHint", _view.DebugWaiting.transform.parent, Vector2.zero, new Vector2(120, 20));
                var scratch = Ui.Text(scratchRt, "", TextRole.Caption, Color.white);
                var scratchPlate = Ui.HintPlate(scratch);
                yield return null;
                bool emptyHidden = scratchPlate == null || !scratchPlate.gameObject.activeSelf;
                scratch.text = "   ";
                yield return null;
                bool spacesHidden = scratchPlate == null || !scratchPlate.gameObject.activeSelf;
                scratch.text = "GY";
                yield return null;
                bool shownAgain = scratchPlate != null && scratchPlate.gameObject.activeSelf;
                UnityEngine.Object.Destroy(scratchRt.gameObject);
                if (!waitingHidden) problems.Add($"with a decision up the waiting line \"{waiting.text}\" keeps a plate");
                if (!emptyHidden || !spacesHidden || !shownAgain) problems.Add($"a hint set to \"\" {(emptyHidden ? "hides" : "KEEPS")} its plate, to spaces {(spacesHidden ? "hides" : "KEEPS")} it, to \"GY\" {(shownAgain ? "shows" : "DOES NOT show")} it");
                Report($"S1-8a the waiting line and every pile label sit on the hint plate ({(UiTheme.Palette == Palette.Classic ? "#0A0E16" : InkHex(Ui.HintPlateColor))} at 0.85, holding the words grown by 8 and 3, behind them, no clicks) "
                       + $"on vera and infernity at 1280x720 and 1920x1080 ({checkedPlates} plates checked); no plate for empty words"
                       + (problems.Count > 0 ? "; " + string.Join("; ", problems.Distinct().Take(6)) : ""), problems.Count == 0 && checkedPlates == 36);

                // S1-8b: each hint colour over the plate over the brightest mat block and the dark one.
                var plateC = plateColor ?? new Color(0, 0, 0, 0); // no plate (the mutant): the words straight on the mat
                var texts = new List<(string, Color)>
                {
                    ("waiting", waiting.color), ("Paused", Ui.Hex("#FFC940")), ("Skipping", Ui.Hex("#8CC8FF")),
                };
                var label = _view.DebugPiles().FirstOrDefault(p => p.label != null).label;
                if (label != null) texts.Add(("pile label", label.color));
                bool allOk = label != null;
                foreach (var (sn, surface) in new[] { ("vera", Ui.Hex("#BDB190")), ("infernity", Ui.Hex("#61130E")) })
                {
                    var under = Over(plateC, surface);
                    foreach (var (tn, colour) in texts)
                    {
                        float ratio = Contrast(Over(colour, under), under);
                        allOk &= ratio >= 4.5f;
                        contrasts.Add($"{tn} on {sn} {ratio:0.00}{(ratio >= 4.5f ? "" : " LOW")}");
                    }
                }
                Report($"S1-8b each hint's colour over the plate ({(plateColor == null ? "NONE" : $"alpha {plateC.a:0.00}")}) over the bright and dark mat blocks reads at 4.5:1 or more ({string.Join(", ", contrasts)})", allOk && plateColor != null);
            }
            yield return null;
        }
    }
}

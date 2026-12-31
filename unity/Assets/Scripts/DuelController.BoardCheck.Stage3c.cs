using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-96 stage 3 rows, part C (docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md, "Check rows"; design note F and G):
    /// S3-0 (Classic is the board as it was, and a trip through Clear comes back to it), S3-3a/b (Label size), S3-5a/b (the
    /// turn header pill), S3-6b (the action word), S3-10 (Gentle hits). Each row sets Board display's override itself, so it
    /// runs the same on a `-boarddisplay classic` and a `-boarddisplay clear` run. They run on staged boards of their own (the
    /// check's duel is paused), draw every face plain (CardView.PlainFaces: no card picture in a shot) and put back the
    /// window, the layout, the mats, names, partners, the hidden seat, Reduced motion, Card text size, the tempo, the override
    /// and the decision on every exit path. They write no settings.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>Part C's `-boardmutant` names and every row each one fails (as the runs show them).</summary>
        private static readonly (string name, string rows)[] BoardStage3cMutantNames =
        {
            ("leakclassic", "S3-0, S3-0b, S3-3a, S3-5a"), ("smalllabels", "S3-0b, S3-3a, S3-3b"), ("doublescale", "S3-3b"),
            ("nopill", "S3-0b, S3-5a, S3-5b, S3-5c"), ("pillearly", "S3-5a, S3-5b"), ("alwaysplay", "S3-6b, S3-4b"), ("gentleshake", "S3-10"),
            ("noredraw", "S3-0b"), ("ghostplate", "S3-2d"),
            // The leftovers (JAK-142, JAK-143): Classic against its stored board, and the pill's edge.
            ("classicdrift", "S3-0"), ("dimpill", "S3-5c"),
        };

        // ---- S3-0's stored board (JAK-143): what Classic draws, kept in the repo, so a change to it can't pass unseen ----------

        /// <summary>The stored dump, under the repository above the app (tools/). Rewritten by `-boardcheck ... -boardbaseline write`.</summary>
        private const string ClassicBaselineName = "tools/classic_board_baseline.txt";

        /// <summary>The repository above this app (a check build under build/), or null.</summary>
        private static string? RepoAboveApp()
        {
            for (var dir = new DirectoryInfo(Application.dataPath); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "tools", "check_color_literals.py"))) return dir.FullName;
            return null;
        }

        /// <summary>`-boardbaseline write`: S3-0 rewrites the stored dump instead of comparing with it.</summary>
        private static bool WritesClassicBaseline
        {
            get
            {
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-boardbaseline");
                return i >= 0 && i + 1 < args.Length && args[i + 1] == "write";
            }
        }

        private static readonly Regex DumpEntry = new Regex(@"^/.* \[-?\d+,-?\d+,-?\d+,-?\d+\] #[0-9A-F]{8}");
        private static readonly Regex DumpWords = new Regex("\"(.*)\"");
        // Not the board, or not the same from run to run: the developer panels' match-up, controls, log and card (what the check
        // did before), and a duelist's portrait (its crop is the character's).
        private static readonly Regex DumpLeftOut = new Regex(@"^/(Side/(Picker|Controls)/|Side/LogBg/Log |Detail/Info/|.*/PortraitClip/Portrait/)");
        // Fully see-through: it draws nothing, and may keep the colour of what it last showed (the mat's Field Spell picture).
        private static readonly Regex DumpUnseen = new Regex(@"^/.* \[-?\d+,-?\d+,-?\d+,-?\d+\] #[0-9A-F]{6}00");
        private static readonly Regex DumpOwnPicture = new Regex(@" tex card back .*$");

        /// <summary>
        /// A board dump as the stored file keeps it: one entry a line (a text's own line breaks as \n), sorted. Left out:
        /// <see cref="DumpLeftOut"/> and <see cref="DumpUnseen"/>; whose card back it is isn't named. Words over 40 letters (a card's effect text, were one
        /// drawn) are kept as their length and a hash: the file holds no card text.
        /// </summary>
        private static List<string> BaselineLines(string dump)
        {
            var entries = new List<string>();
            foreach (var line in dump.Split('\n'))
                if (entries.Count == 0 || DumpEntry.IsMatch(line)) entries.Add(line);
                else entries[entries.Count - 1] += "\\n" + line;
            return entries.Where(e => !DumpLeftOut.IsMatch(e) && !DumpUnseen.IsMatch(e)).Select(e => DumpOwnPicture.Replace(e, " tex card back")).Select(e => DumpWords.Replace(e, m => m.Groups[1].Length <= 40 ? m.Value : $"({m.Groups[1].Length} letters, {Fnv(m.Groups[1].Value):x8})"))
                .OrderBy(e => e, StringComparer.Ordinal).ToList();
            static uint Fnv(string s)
            {
                uint h = 2166136261;
                foreach (char c in s) h = unchecked((h ^ c) * 16777619);
                return h;
            }
        }

        /// <summary>The stored file's entries by section ("play", "developer").</summary>
        private static Dictionary<string, List<string>> ReadClassicBaseline(string file)
        {
            var sections = new Dictionary<string, List<string>>();
            List<string>? into = null;
            foreach (var raw in File.ReadAllText(file).Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.StartsWith("== ", StringComparison.Ordinal)) sections[line.Substring(3)] = into = new List<string>();
                else if (line.StartsWith("/", StringComparison.Ordinal)) into?.Add(line);
            }
            return sections;
        }

        /// <summary>What differs between two lists of entries, counting repeats: "" the same, else the first few gone (-) and new (+).</summary>
        private static string BaselineDiff(List<string> stored, List<string> now)
        {
            var left = now.GroupBy(e => e).ToDictionary(g => g.Key, g => g.Count());
            var gone = new List<string>();
            foreach (var e in stored)
                if (left.TryGetValue(e, out int n) && n > 0) left[e] = n - 1;
                else gone.Add(e);
            var added = left.SelectMany(kv => Enumerable.Repeat(kv.Key, kv.Value)).ToList();
            if (gone.Count + added.Count == 0) return "";
            static string Short(string s) => s.Length <= 170 ? s : s.Substring(0, 170) + "...";
            return $"{gone.Count} gone, {added.Count} new: " + string.Join(" | ", gone.Take(4).Select(e => "-" + Short(e)).Concat(added.Take(4).Select(e => "+" + Short(e))));
        }

        private IEnumerator BoardStage3cRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden, ignore0 = BoardView.DebugIgnorePointer, alley0 = _view.AlleyBar;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            int? textSize0 = FxSettings.TextSizeOverride;
            var override0 = BoardDisplay.Override;
            var store0 = BoardDisplay.Store;
            bool plain0 = CardView.PlainFaces, logOpen0 = _view.LogOpen;
            int hiddenSeat0 = _view.HiddenSeat, cap0 = _view.TurnCapLast;
            var (names0, decks0) = _view.DebugNames;
            names0 = (string[])names0.Clone();
            decks0 = (string[])decks0.Clone();
            var partners0 = new[] { _view.DebugPartner(0), _view.DebugPartner(1) };
            var mats0 = new[] { _view.Mat.DebugSave(0), _view.Mat.DebugSave(1) };
            var pending = _view.Prompt.Current;
            _paused = true; // the check's duel holds still under the staged boards
            BoardView.DebugIgnorePointer = true;
            CardView.PlainFaces = true; // no card picture in the staged boards or their shots
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: S3c rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            var rows = Stage1Flat(BoardStage3cBody(folder, report));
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
                    report($"S3c rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows catch their own exceptions above).
            _view.Fx.Clear();
            _view.Fx.Tempo = tempo0;
            FxSettings.ReducedMotionOverride = reduced0;
            FxSettings.TextSizeOverride = textSize0;
            BoardDisplay.Store = store0; // (S3-0b's in-memory store, put back on every exit path)
            BoardDisplay.Override = override0;
            CardView.PlainFaces = plain0;
            _view.ClosePileViewer();
            _view.HiddenSeat = hiddenSeat0;
            _view.TurnCapLast = cap0;
            for (int p = 0; p < 2; p++) _view.SetPlayerName(p, names0[p], decks0[p]);
            for (int p = 0; p < 2; p++) _view.SetPartner(p, partners0[p].id.Length > 0 ? partners0[p].id : null, partners0[p].name);
            for (int p = 0; p < 2; p++) _view.Mat.DebugRestore(p, mats0[p]);
            _view.AlleyBar = alley0;
            _view.SetResponseMode(_human != null, _chainLesson != null ? _lessonMode : ResponseSetting); // (as the duel set it; S3-0 shows Auto)
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            else { _view.DevPanel = !dev0; _view.DevPanel = dev0; } // the layout as it was
            if (_view.LogOpen != logOpen0) _view.ToggleLog();
            _view.Dialogs.SetHidden(hidden0);
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.ShowChoices(pending, false);
            _view.ApplyBoardDisplay(); // labels, the panel, the pill and the cards as the run's own setting says
            _view.Render(_board);
            _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            BoardView.DebugIgnorePointer = ignore0;
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"S3c rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0}) and the board display ({(BoardDisplay.Override is { } o ? (o.Equals(BoardDisplay.Switches.Clear) ? "clear" : o.Equals(BoardDisplay.Switches.Classic) ? "classic" : "custom") : "saved")})",
                Screen.width == width0 && Screen.height == height0 && Nullable.Equals(BoardDisplay.Override, override0));
        }

        private IEnumerator BoardStage3cBody(string folder, Action<string, bool> Report)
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
            IEnumerator Frames(int n)
            {
                for (int i = 0; i < n; i++) yield return null;
            }
            IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            IEnumerator Layout(bool dev)
            {
                if (_view.DevPanel != dev) _view.DevPanel = dev;
                yield return null;
            }
            var fx = _view.Fx;
            _view.Dialogs.SetHidden(true); // the duel's pending decision stays out of the shots
            if (_view.LogOpen) _view.ToggleLog();
            fx.Tempo = 1;
            FxSettings.ReducedMotionOverride = false;
            FxSettings.TextSizeOverride = 0;
            var classic = BoardDisplay.Switches.Classic;
            var clear = BoardDisplay.Switches.Clear;
            // Board display as `s`, drawn again (as its Changed event does), then two frames for the layout.
            IEnumerator Display(BoardDisplay.Switches s)
            {
                BoardDisplay.Override = s;
                _view.ApplyBoardDisplay();
                yield return null;
                yield return null;
            }
            const ushort Draw = Ygo.Engine.Phase.Draw, Standby = Ygo.Engine.Phase.Standby, Main1 = Ygo.Engine.Phase.Main1,
                Battle = Ygo.Engine.Phase.BattleStart, Main2 = Ygo.Engine.Phase.Main2, End = Ygo.Engine.Phase.End;
            const string You = "You", Mika = "Mika", Wren = "Shepherd Wren";
            var deck0 = _view.DebugNames.decks;
            void Names(string n0, string n1)
            {
                _view.SetPlayerName(0, n0, deck0.ElementAtOrDefault(0) ?? "");
                _view.SetPlayerName(1, n1, deck0.ElementAtOrDefault(1) ?? "");
            }
            Color bright = Ui.Hex("#BDB190"), dark = Ui.Hex("#61130E");
            static bool Near(Color a, Color b, float tol = 0.01f) =>
                Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol;
            static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
            var brightMat = FlatMat("#BDB190");
            var darkMat = FlatMat("#61130E");
            void Mats(Texture2D tex) { for (int p = 0; p < 2; p++) _view.Mat.SetTheme(p, _view.Mat.ThemeOf(p), tex); }

            // Cards for the staged boards (drawn as plain faces: CardView.PlainFaces).
            var monsters = _cardPack!.All.Where(i => (i.Type & CardType.Monster) != 0 && !i.IsExtraDeckMonster && i.Alias == 0)
                .Select(i => i.Code).OrderBy(c => c).Take(6).ToList();
            var extras = _cardPack.All.Where(i => i.IsExtraDeckMonster && i.Alias == 0).Select(i => i.Code).OrderBy(c => c).Take(3).ToList();
            uint trap = _cardPack.All.Where(i => (i.Type & CardType.Trap) != 0 && i.Alias == 0).Select(i => i.Code).OrderBy(c => c).FirstOrDefault();
            uint spell = _cardPack.All.Where(i => (i.Type & CardType.Spell) != 0 && (i.Type & CardType.Field) == 0 && i.Alias == 0).Select(i => i.Code).OrderBy(c => c).FirstOrDefault();
            FieldCard Up(uint code, uint position = 0x1)
            {
                var info = _cardPack.Get(code);
                return new FieldCard { Code = code, Position = position, Type = info?.Type ?? 0x21, Level = info?.Level ?? 4, Attack = info?.Attack ?? 1500, Defense = info?.Defense ?? 1200, IsPublic = true };
            }
            FieldCard SetCard(uint code, bool thisTurn = false) =>
                new FieldCard { Code = code, Position = 0x8, Type = _cardPack.Get(code)?.Type ?? 0x4, Status = thisTurn ? 0x10u : 0, IsPublic = false };
            FieldCard Back() => new FieldCard { Code = 0, Position = 0x8, Type = 0x21, Level = 4, IsPublic = false };
            // The staged board of S3-0 and the shots: monsters in both positions on both sides, your set Spell and a Trap set
            // this turn, their set card, five cards in each hand, cards in every pile.
            BoardState Full(int turn, int turnPlayer, ushort phase, int hand1 = 5)
            {
                var b = StageBoard(turn, turnPlayer, phase, 8000, 8000);
                for (int p = 0; p < 2; p++)
                {
                    var pb = b.Players[p];
                    pb.Monsters[1] = Up(monsters[(2 * p) % monsters.Count]);
                    pb.Monsters[3] = Up(monsters[(2 * p + 1) % monsters.Count], 0x4);
                    for (int i = 0; i < (p == 0 ? 5 : hand1); i++) pb.Hand.Add(p == 0 ? Up(monsters[i % monsters.Count]) : Back());
                    for (int i = 0; i < 3; i++) pb.Graveyard.Add(Up(monsters[(i + 2) % monsters.Count]));
                    for (int i = 0; i < 2; i++) pb.Banished.Add(Up(monsters[(i + 3) % monsters.Count]));
                    foreach (var x in extras) pb.ExtraDeck.Add(Up(x));
                }
                if (spell != 0) b.Players[0].SpellTraps[0] = SetCard(spell);
                if (trap != 0) b.Players[0].SpellTraps[2] = SetCard(trap, thisTurn: true);
                if (trap != 0) b.Players[1].SpellTraps[1] = SetCard(trap);
                return b;
            }
            // A decision with a playable card: your first hand card can be summoned.
            ChoiceSet Idle() => new ChoiceSet
            {
                Title = "Your move", Prompt = new IdlePrompt(),
                Choices = { new Choice { Label = "Normal Summon", Verb = "Summon", Card = new CardRef(monsters[0], 0, Location.Hand, 0) } },
            };
            // A card selection: their face-up monster and your Defense Position monster.
            ChoiceSet Targets() => new ChoiceSet
            {
                Title = "Select a target", Prompt = new SelectCardPrompt { Min = 1, Max = 1 },
                Choices =
                {
                    new Choice { Label = "Their monster", Card = new CardRef(monsters[2 % monsters.Count], 1, Location.MZone, 1) },
                    new Choice { Label = "Your monster", Card = new CardRef(monsters[1], 0, Location.MZone, 3) },
                },
            };
            // A decision the board can't show, so the decision panel shows (its detail and status rows).
            ChoiceSet Panel() => new ChoiceSet
            {
                Title = "Rock, paper, scissors",
                Detail = "Pick one: the winner chooses who goes first, and the loser draws the opening hand of the duel.",
                Prompt = new RockPaperScissorsPrompt(),
                Choices = { new Choice { Label = "Rock" }, new Choice { Label = "Paper" }, new Choice { Label = "Scissors" } },
            };
            IEnumerator Begin(BoardState b, ChoiceSet? set = null)
            {
                fx.Clear();
                _view.ClearCallouts();
                _view.HideAttackArrow();
                _view.ClosePileViewer();
                _view.ShowChoices(null, false);
                _view.Render(b);
                _view.DebugResetLp(b.Players[0].LifePoints, b.Players[1].LifePoints);
                if (set != null) _view.ShowChoices(set, false);
                yield return null;
                yield return null;
            }
            // Every card on the board now (the card layer's views).
            List<CardView> Cards() => _view.GetComponentsInChildren<CardView>().ToList();
            var sizes = new[] { (1920, 1080), (1280, 800), (1280, 720) };

            _view.HiddenSeat = 1; // you play seat 0
            Names(You, Mika);
            _view.SetPartner(0, null);
            _view.SetPartner(1, null);
            _view.TurnCapLast = 0;
            _view.AlleyBar = false;
            yield return Resize(1920, 1080);

            // ==== S3-0: Classic is the board as it was; a trip through Clear and back draws it the same ==========================
            // What it compares is the dump: each drawn thing's place, colour, words, size and picture name. It can't see a change
            // inside a baked sprite, texture or mesh (same name, same rect): the shots are for those.
            {
                var problems = new List<string>();
                var notes = new List<string>();
                var baseline = new List<(string section, List<string> lines)>();
                _view.SetPlayerName(0, You, "Your deck"); // (the check's duel picked the decks: named here, so the stored board has them)
                _view.SetPlayerName(1, Mika, "Their deck");
                // The Chain chip on Auto, whatever "Chain prompts" this machine has saved (the view only: nothing is written, and
                // the wrapper puts the view back). The dump reads no other saved setting: Card text size, Reduced motion and Board
                // display are overridden here, and foils, grades, speed and the pad's style draw nothing the stored board keeps.
                _view.SetResponseMode(true, ResponseMode.Auto);
                foreach (bool dev in new[] { false, true })
                {
                    string where = dev ? "developer" : "play";
                    yield return Layout(dev);
                    yield return Display(classic);
                    yield return Begin(Full(6, 0, Main1), Idle());
                    _view.DebugLogLine("S3-0 staged board.");
                    yield return Wait(0.8f); // the plates' fade and the ring settle

                    // None of this stage's objects.
                    int plates = 0, tags = 0, labels = 0;
                    foreach (var v in Cards())
                    {
                        if (v.DebugStatPlate != null) plates++;
                        if (v.DebugActionTag.Length > 0) tags++;
                        if (v.DebugSetLabel != null) labels++;
                    }
                    if (plates + tags + labels > 0) problems.Add($"{where}: Classic drew {plates} stat plates, {tags} word tags, {labels} set labels");
                    if (_view.DebugHeaderPill is { } pill) problems.Add($"{where}: Classic drew the pill \"{pill.text}\"");
                    // Every label at its role's size.
                    foreach (var l in _view.DebugLabels)
                    {
                        int want = l.name == "Log" ? UiTheme.Size(TextRole.Small, reading: true) : UiTheme.Size(BoardView.DebugLabelRole(l.name));
                        if (l.fontSize != want) problems.Add($"{where}: {l.name} at {l.fontSize} (want its role's {want})");
                    }
                    int listed = _view.DebugLabels.Count;
                    // The dump: still, then Clear, then Classic again.
                    var dump0 = _view.DebugDump();
                    yield return Frames(4);
                    var dumpStill = _view.DebugDump();
                    yield return Display(clear);
                    yield return Frames(2);
                    var dumpClear = _view.DebugDump();
                    yield return Display(classic);
                    yield return Frames(2);
                    var dump1 = _view.DebugDump();
                    baseline.Add((where, BaselineLines(dump0)));
                    string Diff(string a, string b)
                    {
                        var la = a.Split('\n');
                        var lb = b.Split('\n');
                        var gone = la.Except(lb).Take(3).Select(x => "-" + x);
                        var added = lb.Except(la).Take(3).Select(x => "+" + x);
                        return string.Join(" | ", gone.Concat(added));
                    }
                    int lines = dump0.Split('\n').Length;
                    if (dump0.Length == 0) problems.Add($"{where}: an empty dump");
                    if (dump0 != dumpStill) problems.Add($"{where}: a still board dumps differently 4 frames later: {Diff(dump0, dumpStill)}");
                    if (dump0 != dump1) problems.Add($"{where}: Classic, Clear, Classic dumps differently: {Diff(dump0, dump1)}");
                    bool clearDiffers = dumpClear != dump0;
                    if (!clearDiffers) problems.Add($"{where}: Clear dumps the same as Classic");
                    notes.Add($"{where}: {lines} lines, {listed} labels, Clear {(clearDiffers ? "differs" : "SAME")}, back to Classic {(dump0 == dump1 ? "the same" : "DIFFERENT")}");
                }
                yield return Layout(false);
                Names(You, Mika);
                // Against the stored board. A mutant of another stage may change what Classic draws: its own rows judge it.
                string stored;
                var mutant = BoardView.DebugStage1Mutant;
                var repo = RepoAboveApp();
                bool ours = mutant.Length == 0 || BoardStage3aMutantNames.Concat(BoardStage3bMutantNames).Concat(BoardStage3cMutantNames).Any(m => m.name == mutant);
                string text = string.Concat(baseline.Select(s => $"== {s.section}\n" + string.Concat(s.lines.Select(l => l + "\n"))));
                File.WriteAllText(Path.Combine(folder, "board-s3-0.txt"), text);
                if (repo == null) stored = "no baseline here (no repository above this app): compared only with itself";
                else if (!ours) stored = $"not compared with the stored board (`{mutant}` is another stage's mutant)";
                else if (UiTheme.Palette != Palette.Classic) stored = $"not compared with the stored board: it is in the Classic palette, this run is in {UiTheme.Palette}";
                else if (Screen.width != 1920 || Screen.height != 1080)
                {
                    // (macOS now and then holds the window under 1080: a failure, so a wrong size never passes as compared. The cases
                    // above do pass without comparing, and say so: no repository, another stage's mutant, another palette.)
                    stored = "NOT compared with the stored board";
                    problems.Add($"the window is {Screen.width}x{Screen.height}, the stored board 1920x1080: run it again");
                }
                else
                {
                    var file = Path.Combine(repo, ClassicBaselineName);
                    if (WritesClassicBaseline && mutant.Length == 0)
                    {
                        File.WriteAllText(file, "# What the duel board draws with Board display on Classic: `-boardcheck` row S3-0's staged board at 1920x1080, one line a\n"
                            + "# drawn thing (path, rect in canvas units, colour, words and size or picture name). S3-0 fails when one of these differs; it\n"
                            + "# can't see a change inside a baked picture or mesh (a plain face, a rounded shape's look): look at the screenshots for those.\n"
                            + "# Classic should not change by accident. After a change you mean, rewrite it and read the diff:\n"
                            + "#   -boardcheck <folder> -boardrows S3-0 -boardbaseline write\n"
                            + "# Left out: moving parts, things fully see-through, portraits, and the developer panels' match-up, controls, log and card.\n"
                            + "# The cards are the lowest ids in the card data, so a card data update may change them too.\n" + text);
                        stored = $"stored board WRITTEN ({baseline.Sum(s => s.lines.Count)} entries)";
                    }
                    else if (!File.Exists(file))
                    {
                        stored = $"NO {ClassicBaselineName}";
                        problems.Add($"{ClassicBaselineName} is missing (write it with -boardbaseline write)");
                    }
                    else
                    {
                        var known = ReadClassicBaseline(file);
                        int before = problems.Count;
                        foreach (var (section, lines) in baseline)
                            if (!known.TryGetValue(section, out var was)) problems.Add($"{section}: not in {ClassicBaselineName}");
                            else if (BaselineDiff(was, lines) is { Length: > 0 } diff) problems.Add($"{section}: not the stored board, {diff}");
                        stored = problems.Count == before ? $"the same as the stored board ({baseline.Sum(s => s.lines.Count)} entries)" : "NOT the stored board";
                    }
                }
                notes.Add(stored);
                Report($"S3-0 Classic: a staged board (both positions on both sides, your set Spell and a Trap set this turn, piles, a playable card) holds no plate, "
                       + $"word tag, set label or pill, every label at its role's size, and dumps the same before and after Clear and back ({string.Join("; ", notes)})"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0);
            }

            // ==== S3-0b: a change of the saved setting (Settings, the chooser) redraws the running board by itself ============
            {
                var problems = new List<string>();
                var notes = new List<string>();
                var store = new BoardDisplay.MemoryStore();
                var storeBefore = BoardDisplay.Store; // (put back in the finally; the wrapper puts back the run's own as well)
                BoardDisplay.Store = store; // (the saved setting in memory: the rows write no settings; put back by the wrapper)
                BoardDisplay.Override = null; // what the store says draws
                int changes = 0;
                void Count() => changes++;
                BoardDisplay.Changed += Count;
                try
                {
                    yield return Layout(false);
                    BoardDisplay.Mode = BoardMode.Classic;
                    _view.ApplyBoardDisplay(); // (the staged board's start; from here on only Changed redraws it)
                    yield return Begin(Full(6, 0, Main1), Idle());
                    yield return Frames(2);
                    (int plates, bool pill, int waiting, int detail) Look()
                    {
                        int plates = Cards().Count(v => v.DebugStatPlate != null);
                        var waiting = _view.DebugLabels.FirstOrDefault(l => l.name == "Waiting");
                        var pile = _view.DebugLabels.FirstOrDefault(l => l.name.StartsWith("pile "));
                        return (plates, _view.DebugHeaderPill != null, waiting.name == null ? -1 : waiting.fontSize, pile.name == null ? -1 : pile.fontSize);
                    }
                    var steps = new (string what, Action set, bool plates, bool pill, bool large)[]
                    {
                        ("Mode = Clear", () => BoardDisplay.Mode = BoardMode.Clear, true, true, true),
                        ("Mode = Classic", () => BoardDisplay.Mode = BoardMode.Classic, false, false, false),
                        ("Custom (Turn header only), Mode = Custom", () => { BoardDisplay.Custom = new BoardDisplay.Switches { TurnHeader = true }; BoardDisplay.Mode = BoardMode.Custom; }, false, true, false),
                        ("Custom = Large labels and stats", () => BoardDisplay.Custom = new BoardDisplay.Switches { LargeLabels = true, LargeStats = true }, true, false, true),
                        ("Choose(Classic)", () => BoardDisplay.Choose(BoardMode.Classic), false, false, false),
                    };
                    var start = Look();
                    if (start.plates != 0 || start.pill || start.waiting != UiTheme.Size(TextRole.Small)) problems.Add($"Classic at the start: {start.plates} plates, pill {start.pill}, waiting at {start.waiting}");
                    foreach (var (what, set, plates, pill, large) in steps)
                    {
                        int before = changes;
                        set();
                        yield return Frames(2); // (Render's Destroy lands at the frame's end)
                        var now = Look();
                        notes.Add($"{what}: {now.plates} plates, pill {(now.pill ? "yes" : "no")}, waiting {now.waiting}, pile label {now.detail}");
                        if (changes == before) problems.Add($"{what}: Changed not raised");
                        if ((now.plates > 0) != plates) problems.Add($"{what}: {now.plates} stat plates (want {(plates ? "some" : "none")})");
                        if (now.pill != pill) problems.Add($"{what}: pill {(now.pill ? "drawn" : "NOT drawn")}");
                        int want = large ? BoardView.LargeLabel : UiTheme.Size(TextRole.Small);
                        if (now.waiting != want) problems.Add($"{what}: the waiting line at {now.waiting} (want {want})");
                        int wantPile = large ? BoardView.LargeLabel : UiTheme.Size(TextRole.Caption);
                        if (now.detail != wantPile) problems.Add($"{what}: a pile label at {now.detail} (want {wantPile})");
                    }
                }
                finally
                {
                    BoardDisplay.Changed -= Count;
                    BoardDisplay.Store = storeBefore;
                    BoardDisplay.Override = classic;
                }
                yield return Display(classic);
                Report($"S3-0b a change of the saved setting redraws the running board through Changed alone (an in-memory store, no direct redraw): "
                       + $"{string.Join("; ", notes)}; the store wrote {store.Writes} values, none to PlayerPrefs"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0 && notes.Count == 5);
            }

            // ==== S3-3a: Label size at the three sizes: the note's sizes, inside their plates and the screen, over nothing =======
            {
                var problems = new List<string>();
                var notes = new List<string>();
                int measured = 0;
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    foreach (bool large in new[] { true, false })
                    {
                        var s = classic;
                        s.LargeLabels = large;
                        yield return Display(s);
                        string where = $"{w}x{h} {(large ? "Large" : "Standard")}";
                        float scale = _view.DebugCanvasScale;
                        var screen = new Rect(0, 0, Screen.width, Screen.height);
                        // (a) the play layout, their turn, no decision: the pile labels and the waiting line; the pile viewer's hint.
                        yield return Layout(false);
                        yield return Begin(Full(6, 1, Main1));
                        yield return Frames(2);
                        var piles = _view.DebugPiles();
                        var hand = _view.DebugTrayObstacles().Where(o => o.what.StartsWith("hand")).ToList();
                        // The cards on the field (a pile's own cards are the piles', checked below with their tolerance).
                        var field = Cards().Select(v => (what: $"card {v.name}", r: BoardView.ScreenRect((RectTransform)v.transform)))
                            .Where(c => c.r.width > 1 && !piles.Any(pl => pl.pile.Overlaps(c.r)) && !hand.Any(hd => hd.rect.Overlaps(c.r))).ToList();
                        // The Chain chip (it sits right above the waiting line).
                        foreach (var chip in _view.GetComponentsInChildren<RectTransform>(false).Where(r => r.name == "Responses"))
                            field.Add(("the Chain chip", BoardView.ScreenRect(chip)));
                        var labels = _view.DebugLabels.ToList();
                        float pileTol = (large ? 1.0f : 3.5f) * scale + 0.5f;
                        foreach (var l in labels)
                        {
                            measured++;
                            int want = large ? BoardView.LargeLabel : UiTheme.Size(BoardView.DebugLabelRole(l.name));
                            if (l.name == "Status" && large ? l.fontSize < 16 || l.fontSize > 18 : l.fontSize != want) problems.Add($"{where}: {l.name} at {l.fontSize} (want {want})");
                            if (l.text.Length == 0) continue;
                            if (!(l.screen.xMin >= screen.xMin - 1 && l.screen.xMax <= screen.xMax + 1 && l.screen.yMin >= screen.yMin - 1 && l.screen.yMax <= screen.yMax + 1))
                                problems.Add($"{where}: {l.name} {Fmt(l.screen)} off the screen");
                            foreach (var other in labels)
                                if (other.name != l.name && other.text.Length > 0 && other.screen.Overlaps(l.screen) && Overlap(other.screen, l.screen) > 0.5f)
                                    problems.Add($"{where}: {l.name} {Fmt(l.screen)} over {other.name} {Fmt(other.screen)}");
                            foreach (var (what, r) in hand.Concat(field))
                                if (Overlap(r, l.screen) > (what == "the Chain chip" ? 0f : 0.5f)) problems.Add($"{where}: {l.name} {Fmt(l.screen)} over {what} {Fmt(r)}");
                            foreach (var pile in piles)
                            {
                                if (l.name == $"pile {pile.name}") continue;
                                float depth = OverlapDepthY(pile.pile, l.screen);
                                if (depth > pileTol) problems.Add($"{where}: {l.name} {Fmt(l.screen)} {depth / scale:0.0} units into pile {pile.name} (at most {(large ? 1.0f : 3.5f)})");
                            }
                        }
                        // The waiting line's words: one line in its box at this size, for every line it can say.
                        var waiting = _view.DebugWaiting;
                        foreach (var line in new[] { "Opponent is playing...", "Resolving...", "<color=#8CC8FF>Skipping to your turn...</color>", "<color=#FFC940><b>Paused</b></color> · click to resume" })
                        {
                            float wide = Ui.LineWidth(line, waiting.font, waiting.fontSize);
                            if (wide > waiting.rectTransform.rect.width + 0.5f) problems.Add($"{where}: the waiting line \"{line}\" {wide:0} wide in its {waiting.rectTransform.rect.width:0} box");
                        }
                        // The pile viewer's hint, while it is up.
                        _view.DebugBrowse(0, Location.Grave);
                        yield return null;
                        var hint = _view.DebugLabels.FirstOrDefault(l => l.name == "Hint viewer");
                        if (hint.name == null) problems.Add($"{where}: the pile viewer's hint not listed");
                        else if (hint.fontSize != (large ? 18 : 16)) problems.Add($"{where}: the viewer's hint at {hint.fontSize}");
                        _view.ClosePileViewer();
                        if (large) yield return Shot($"s3-labels-{w}x{h}");
                        // (b) the decision panel (the developer layout's column, where every decision shows in it): its detail in two
                        // lines, its status in one, both whole or cut with "…".
                        yield return Layout(true);
                        yield return Begin(Full(6, 0, Main1));
                        _view.ShowChoices(Panel(), previousRejected: true);
                        yield return Frames(2);
                        var root = BoardView.ScreenRect(_view.DebugPromptRoot);
                        var (detail, status) = _view.Prompt.DebugLabelTexts;
                        if (!_view.DebugPromptRoot.gameObject.activeInHierarchy) problems.Add($"{where}: the decision panel not shown");
                        else
                        {
                            foreach (var t in new[] { detail, status })
                            {
                                var r = BoardView.ScreenRect(t.rectTransform);
                                if (!(r.xMin >= root.xMin - 1 && r.xMax <= root.xMax + 1 && r.yMin >= root.yMin - 1 && r.yMax <= root.yMax + 1))
                                    problems.Add($"{where}: {t.name} {Fmt(r)} outside the panel {Fmt(root)}");
                            }
                            int detailLines = detail.cachedTextGenerator.lineCount, statusLines = status.cachedTextGenerator.lineCount;
                            var statusGlyphs = BoardView.GlyphRect(status);
                            if (large && detailLines != 2) problems.Add($"{where}: the detail in {detailLines} lines (want 2)");
                            if (statusLines != 1) problems.Add($"{where}: the status in {statusLines} lines");
                            bool whole = status.text == "That choice isn't allowed. Try again.", cut = status.text.EndsWith("…");
                            if (!whole && !cut) problems.Add($"{where}: the status reads \"{status.text}\"");
                            if (large && (status.fontSize < 16 || status.fontSize > 18)) problems.Add($"{where}: the status at {status.fontSize} (want 16 to 18)");
                            if (!large && (status.fontSize != 14 || detail.fontSize != 14)) problems.Add($"{where}: Standard detail {detail.fontSize}, status {status.fontSize} (want 14)");
                            if (large && detail.fontSize != 18) problems.Add($"{where}: the detail at {detail.fontSize} (want 18)");
                            if (statusGlyphs.xMax > root.xMax + 1) problems.Add($"{where}: the status's words run past the panel");
                            var rows = _view.Prompt.DebugRows;
                            if (rows.Count != 3) problems.Add($"{where}: {rows.Count} choice rows shown (want 3)");
                            var firstRow = _view.DebugPromptRoot.GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.name == "Choice0");
                            if (firstRow != null)
                            {
                                var fr = BoardView.ScreenRect((RectTransform)firstRow.transform);
                                if (fr.yMax > BoardView.ScreenRect(status.rectTransform).yMin + 0.5f) problems.Add($"{where}: the first choice {Fmt(fr)} over the status");
                            }
                            notes.Add($"{where}: detail {detail.fontSize} in {detailLines} lines, status {status.fontSize} \"{status.text}\"");
                        }
                        if (large && w == 1280 && h == 720) yield return Shot($"s3-labels-panel-{w}x{h}");
                        yield return Layout(false);
                    }
                }
                yield return Resize(1920, 1080);
                yield return Display(classic);
                Report($"S3-3a Label size at 1920x1080, 1280x800 and 1280x720, Large and Standard: {measured} labels at the note's sizes (Large 18, the status 16 to 18), "
                       + $"inside the screen, over no card, zone or other label, pile labels at most 1.0 (Large) / 3.5 (Standard) into a neighbouring pile; "
                       + $"the waiting line's words one line; the decision panel's detail in two lines and the status in one ({string.Join("; ", notes.Where(n => n.StartsWith("1280x720")))})"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Distinct().Take(8)) : ""), problems.Count == 0 && measured > 0);
            }

            // ==== S3-3b: Card text size with Large labels: the log the larger of 18 and its own size, nothing multiplied twice ======
            {
                var problems = new List<string>();
                var seen = new List<string>();
                yield return Layout(true); // the developer layout: the log is always open
                yield return Begin(Full(6, 0, Main1), Panel());
                _view.DebugLogLine("S3-3b a line of the log.");
                foreach (var (textSize, wantLog) in new[] { (0, 18), (1, 19), (2, 22) })
                {
                    FxSettings.TextSizeOverride = textSize;
                    var s = classic;
                    s.LargeLabels = true;
                    yield return Display(s);
                    var labels = _view.DebugLabels;
                    var log = labels.FirstOrDefault(l => l.name == "Log");
                    if (log.name == null) { problems.Add($"text size {textSize}: no log listed"); continue; }
                    seen.Add($"{FxSettings.TextSizeLabel}: log {log.fontSize}");
                    if (log.fontSize != wantLog) problems.Add($"{FxSettings.TextSizeLabel}: the log at {log.fontSize} (want {wantLog})");
                    foreach (var l in labels.Where(l => l.name != "Log" && l.name != "Status"))
                        if (l.fontSize != 18) problems.Add($"{FxSettings.TextSizeLabel}: {l.name} at {l.fontSize} (want 18)");
                }
                FxSettings.TextSizeOverride = 0;
                yield return Display(classic);
                yield return Layout(false);
                Report($"S3-3b Card text size with Large labels: {string.Join(", ", seen)} (want 18, 19, 22: the larger, never the product), every other label 18"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Distinct().Take(8)) : ""), problems.Count == 0 && seen.Count == 3);
            }

            // ==== S3-5a: the pill: words case by case, blue and red, white at 4.5:1, over nothing, off and developer: none =========
            {
                var problems = new List<string>();
                var cases = new List<string>();
                var withHeader = classic;
                withHeader.TurnHeader = true;
                yield return Layout(false);
                yield return Display(withHeader);
                IEnumerator Case(string what, int hidden, string n0, string n1, int turn, int seat, ushort phase, string want, bool blue, bool partner = false, int cap = 0)
                {
                    _view.HiddenSeat = hidden;
                    Names(n0, n1);
                    _view.SetPartner(0, partner ? "jak95-staged" : null, partner ? You : "");
                    _view.TurnCapLast = cap;
                    yield return Begin(Full(turn, seat, phase));
                    var p = _view.DebugHeaderPill;
                    if (p is not { } pill) { problems.Add($"{what}: NO pill"); yield break; }
                    cases.Add($"{what}: \"{pill.text}\"");
                    if (pill.text != want) problems.Add($"{what}: \"{pill.text}\" (want \"{want}\")");
                    var wantFill = Ui.Hex(blue ? "#1D4F86" : "#8E3B3B");
                    if (!Near(pill.fill, wantFill)) problems.Add($"{what}: fill {Hex(pill.fill)} (want {Hex(wantFill)})");
                    if (pill.alpha < 0.99f) problems.Add($"{what}: alpha {pill.alpha:0.00}");
                }
                yield return Case("you, your turn", 1, You, Mika, 6, 0, Main1, "Turn 6 · Your turn · Main Phase 1", true);
                yield return Case("you, their turn", 1, You, Mika, 6, 1, Main1, "Turn 6 · Mika's turn · Main Phase 1", false);
                yield return Case("tag, your partner up", 1, "Ryo", Mika, 9, 0, Battle, "Turn 9 · Ryo's turn · Battle Phase", true, partner: true);
                yield return Case("tag, their team", 1, "Ryo", "Mika & Sol", 9, 1, Battle, "Turn 9 · Mika's turn · Battle Phase", false, partner: true);
                _view.SetPartner(0, null);
                yield return Case("watching, near seat", -1, Wren, Mika, 6, 0, Draw, "Turn 6 · Shepherd Wren's turn · Draw Phase", true);
                yield return Case("watching, far seat", -1, Wren, Mika, 7, 1, Standby, "Turn 7 · Mika's turn · Standby Phase", false);
                yield return Case("a replay of your duel", -1, You, Mika, 6, 0, Main2, "Turn 6 · Your turn · Main Phase 2", true);
                yield return Case("a replay, their turn", -1, You, Mika, 7, 1, End, "Turn 7 · Mika's turn · End Phase", false);
                yield return Case("alley cap", 1, You, Mika, 34, 0, Standby, "Turn 34 / 40 · Your turn · Standby Phase", true, cap: 40);
                _view.TurnCapLast = 0;
                yield return Case("an empty name", -1, "", Mika, 6, 0, Main1, "Turn 6 · Main Phase 1", true);
                // Before the first phase, and no turn yet.
                _view.HiddenSeat = 1;
                Names(You, Mika);
                yield return Begin(Full(1, 0, Main1));
                _view.ShowTurnState(1, 0, 0);
                var first = _view.DebugHeaderPill;
                cases.Add($"no phase yet: \"{first?.text}\"");
                if (first?.text != "Turn 1 · Your turn") problems.Add($"no phase yet: \"{first?.text}\" (want \"Turn 1 · Your turn\")");
                _view.ShowTurnState(0, 0, 0);
                var none = _view.DebugHeaderPill;
                if (none is not { } n0 || n0.alpha > 0.001f) problems.Add($"no turn yet: {(none == null ? "NOT built" : $"alpha {none.Value.alpha:0.00}")} (want built, alpha 0)");
                // Fit: 24 and 60 letters at 16, the name cut, one line, at most 372 wide.
                foreach (var (what, name) in new[] { ("24 letters", "ABCDEFGHIJKLMNOPQRSTUVWX"), ("24 W", new string('W', 24)), ("60 letters", string.Concat(Enumerable.Repeat("MWMWMWMWMW", 6))) })
                {
                    Names(You, name);
                    yield return Begin(Full(12, 1, Main2));
                    var p = _view.DebugHeaderPill;
                    var look = _view.DebugHeaderPillLook;
                    float scale = _view.DebugCanvasScale;
                    if (p is not { } pill || look is not { } lk) { problems.Add($"{what}: NO pill"); continue; }
                    float wide = pill.screen.width / scale;
                    cases.Add($"{what}: \"{pill.text}\" at {lk.fontSize}, {wide:0} wide");
                    if (lk.fontSize != 16 || lk.lines != 1 || wide > 372.5f || !pill.text.EndsWith("…'s turn · Main Phase 2") || !pill.text.StartsWith("Turn 12 · "))
                        problems.Add($"{what}: \"{pill.text}\" at {lk.fontSize} in {lk.lines} line(s), {wide:0} wide (want 16, one line, at most 372, the name cut)");
                }
                // Geometry at the three sizes, a 20-card opponent hand: the note's place; over no zone, hand, plate, pile, the ring,
                // the title or a corner button; inside the screen. White words at 4.5:1 on both fills, also at the glint's peak.
                var tableY = new Dictionary<int, (float yMin, float yMax)> { [1080] = (1038.7f, 1072.7f), [800] = (770.7f, 793.3f), [720] = (692.5f, 715.1f) };
                var geometry = new List<string>();
                Names(You, Mika);
                _view.HiddenSeat = 1;
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    foreach (int seat in new[] { 0, 1 })
                    {
                        yield return Begin(Full(6, seat, Main1, hand1: 20));
                        yield return Frames(2);
                        string where = $"{w}x{h} seat {seat}";
                        if (_view.DebugHeaderPill is not { } pill) { problems.Add($"{where}: NO pill"); continue; }
                        float scale = _view.DebugCanvasScale;
                        var r = pill.screen;
                        if (Mathf.Abs(r.xMax - 1780 * scale) > 1) problems.Add($"{where}: right edge {r.xMax:0.0} (want {1780 * scale:0.0})");
                        if (Mathf.Abs(r.height - 34 * scale) > 0.5f) problems.Add($"{where}: {r.height:0.0} high (want {34 * scale:0.0})");
                        var ty = tableY[h];
                        if (Mathf.Abs(r.yMin - ty.yMin) > 1 || Mathf.Abs(r.yMax - ty.yMax) > 1) problems.Add($"{where}: y {r.yMin:0.0}..{r.yMax:0.0} (want {ty.yMin}..{ty.yMax})");
                        if (r.width / scale > 372.5f) problems.Add($"{where}: {r.width / scale:0} wide");
                        if (!(r.xMin >= 0 && r.xMax <= Screen.width && r.yMin >= 0 && r.yMax <= Screen.height)) problems.Add($"{where}: {Fmt(r)} off the screen");
                        var hits = new List<string>();
                        foreach (var (what, o) in _view.DebugCentreLineObstacles().Concat(_view.DebugTrayObstacles()).Concat(_view.DebugHeaderObstacles()))
                            if (o.Overlaps(r)) hits.Add($"{what} {Fmt(o)}");
                        if (hits.Count > 0) problems.Add($"{where}: {Fmt(r)} OVER {string.Join(", ", hits.Take(5))}");
                        float plain = Contrast(Color.white, pill.fill), glint = Contrast(Color.white, Over(Color.white, 0.18f, pill.fill));
                        if (plain < 4.5f || glint < 4.5f) problems.Add($"{where}: white on {Hex(pill.fill)} {plain:0.00}, at the glint's peak {glint:0.00}");
                        geometry.Add($"{where} {Fmt(r)} {plain:0.00}/{glint:0.00}");
                    }
                    // The shots: blue on the bright mat, red on the dark one.
                    foreach (var (shot, seat, tex) in new[] { ("blue", 0, brightMat), ("red", 1, darkMat) })
                    {
                        Mats(tex);
                        _view.SetPartner(0, null);
                        Names(You, seat == 0 ? Mika : "Captain Maris Deepwell");
                        yield return Begin(Full(seat == 0 ? 6 : 12, seat, seat == 0 ? Main1 : End, hand1: seat == 0 ? 5 : 20));
                        yield return Shot($"s3-pill-{shot}-{w}x{h}");
                    }
                    Names(You, Mika);
                }
                yield return Resize(1920, 1080);
                // Off, and the developer layout: none.
                yield return Display(classic);
                yield return Begin(Full(6, 0, Main1));
                bool offNone = _view.DebugHeaderPill == null;
                yield return Display(withHeader);
                yield return Layout(true);
                yield return Begin(Full(6, 0, Main1));
                bool devNone = _view.DebugHeaderPill == null;
                yield return Layout(false);
                if (!offNone) problems.Add("Turn header off: a pill");
                if (!devNone) problems.Add("the developer layout: a pill");
                Debug.Log($"board check: note S3-5a {string.Join("; ", geometry)}");
                yield return Display(classic);
                Report($"S3-5a the pill: {string.Join(" | ", cases)}; at 1920x1080, 1280x800, 1280x720 in the note's place (right edge 1780, 34 high), over nothing "
                       + $"(zones, hands of 20, plates, piles, the ring, the title, the corner buttons), white at 4.5:1 or more; off: {(offNone ? "none" : "DRAWN")}, developer: {(devNone ? "none" : "DRAWN")}"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Distinct().Take(8)) : ""), problems.Count == 0);
            }

            // ==== S3-5c: the pill stands apart from any mat: as drawn, a line round it at 3:1 or more against the mat beside it ======
            {
                var problems = new List<string>();
                var withHeader = classic;
                withHeader.TurnHeader = true;
                FxSettings.ReducedMotionOverride = true; // (no pulse while the screen is read)
                Names(You, Mika);
                yield return Layout(false);
                yield return Display(withHeader);
                var mats = new[] { ("dark red", FlatMat("#61130E")), ("bright", FlatMat("#BDB190")), ("mid red", FlatMat("#B5544E")), ("mid blue", FlatMat("#4F7FB5")) };
                float least = 21;
                string leastAt = "";
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    foreach (var (mat, tex) in mats)
                        foreach (int seat in new[] { 0, 1 })
                        {
                            Mats(tex);
                            yield return Begin(Full(6, seat, Main1));
                            yield return Wait(0.5f);
                            string where = $"{w}x{h} {(seat == 0 ? "blue" : "red")} on {mat}";
                            if (_view.DebugHeaderPill is not { } pill) { problems.Add($"{where}: NO pill"); continue; }
                            yield return new WaitForEndOfFrame();
                            var shot = ScreenCapture.CaptureScreenshotAsTexture();
                            float scale = _view.DebugCanvasScale;
                            var ratios = new List<float>();
                            // Up through the top edge at nine places (the median: a drifting mote may cross one).
                            for (int k = 1; k <= 9; k++)
                            {
                                int x = Mathf.RoundToInt(Mathf.Lerp(pill.screen.xMin + 20 * scale, pill.screen.xMax - 20 * scale, k / 10f));
                                var beside = shot.GetPixel(x, Mathf.RoundToInt(pill.screen.yMax + 7 * scale));
                                float best = 1;
                                // (The light edge inside the top and the dark rim outside: the fill itself is not counted.)
                                for (int y = Mathf.CeilToInt(pill.screen.yMax - BoardView.PillEdge * scale); y <= Mathf.CeilToInt(pill.screen.yMax + BoardView.PillRimWidth * scale); y++)
                                    best = Mathf.Max(best, Contrast(shot.GetPixel(x, y), beside));
                                ratios.Add(best);
                            }
                            Destroy(shot);
                            float median = ratios.OrderBy(r => r).ElementAt(4);
                            if (median < least) { least = median; leastAt = where; }
                            if (median < 3) problems.Add($"{where}: {median:0.00}:1");
                            if (mat == "mid red" && seat == 1) yield return Shot($"s3-pill-midred-{w}x{h}");
                        }
                }
                // Any mat at all: of the light edge and the dark rim, the better one on the worst grey.
                float any = 21;
                foreach (var edge in new[] { BoardTheme.PillBlueEdge, BoardTheme.PillRedEdge })
                    for (int g = 0; g <= 255; g++)
                    {
                        var grey = Color.Lerp(Color.black, Color.white, g / 255f);
                        any = Mathf.Min(any, Mathf.Max(Contrast(edge, grey), Contrast(BoardTheme.PillRim, grey)));
                    }
                if (any < 3) problems.Add($"the worst mat for both lines: {any:0.00}:1");
                FxSettings.ReducedMotionOverride = false;
                Mats(brightMat);
                yield return Resize(1920, 1080);
                yield return Display(classic);
                Report($"S3-5c the pill's edge as drawn, blue and red on 4 mats at 3 sizes: {least:0.00}:1 or more against the mat beside it ({leastAt}); its two lines on the worst mat there is {any:0.00}:1"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0);
            }

            // ==== S3-5b: the pill moves with the ring on every frame of a batch, and pulses with it (calm: no growth) ==============
            {
                var problems = new List<string>();
                var withHeader = classic;
                withHeader.TurnHeader = true;
                _view.HiddenSeat = 1;
                Names(You, Mika);
                yield return Layout(false);
                yield return Display(withHeader);
                DuelEvent NewTurn(int p) => new DuelEvent { Kind = DuelEventKind.NewTurn, Player = p };
                DuelEvent PhaseOf(int p, ushort ph) => new DuelEvent { Kind = DuelEventKind.Phase, Player = p, Amount = ph };
                int frames = 0, wrong = 0, missing = 0;
                string firstWrong = "";
                void Look()
                {
                    var shown = _view.DebugShownTurn;
                    var pill = _view.DebugHeaderPill;
                    if (shown.turn == 0) return;
                    frames++;
                    if (pill is not { } pl) { missing++; return; }
                    var want = _view.HeaderPillWords(shown.turn, shown.player, shown.phase).text;
                    var ring = _view.DebugTurnDisplay;
                    var m = Regex.Match(pl.text, @"^Turn (\d+)");
                    var rm = Regex.Match(ring.ringTurn, @"^Turn (\d+)");
                    bool blue = shown.player == 0;
                    bool same = pl.text == want && m.Success && rm.Success && m.Groups[1].Value == rm.Groups[1].Value && Near(pl.fill, Ui.Hex(blue ? "#1D4F86" : "#8E3B3B"));
                    if (!same && wrong++ == 0) firstWrong = $"frame {Time.frameCount}: pill \"{pl.text}\" {Hex(pl.fill)}, ring \"{ring.ringTurn} {ring.ringPhase}\", shown ({shown.turn}, {shown.player}, {shown.phase})";
                }
                IEnumerator Batch(BoardState b, params DuelEvent[] events)
                {
                    _view.Render(b, deferTurnDisplay: true);
                    Look();
                    fx.Play(events);
                    Look();
                    var until = Time.unscaledTime + 5f;
                    while (Time.unscaledTime < until && fx.Busy) { yield return null; Look(); }
                    yield return null;
                    Look();
                }
                yield return Begin(Full(5, 0, End));
                yield return Batch(Full(6, 1, End), NewTurn(1));
                yield return Batch(Full(6, 1, Draw), PhaseOf(1, Draw));
                yield return Batch(Full(6, 1, Standby), PhaseOf(1, Standby));
                yield return Batch(Full(6, 1, Main1), PhaseOf(1, Main1));
                yield return Batch(Full(6, 1, Battle), PhaseOf(1, Battle));
                yield return Batch(Full(7, 0, End), NewTurn(0));
                if (frames == 0 || missing > 0 || wrong > 0) problems.Add($"the pill and the ring agree on {frames - wrong - missing} of {frames} frames ({missing} without a pill){(firstWrong.Length > 0 ? $": {firstWrong}" : "")}");
                // The pulse, with motion and calm.
                string pulseNotes = "";
                foreach (bool calm in new[] { false, true })
                {
                    FxSettings.ReducedMotionOverride = calm;
                    yield return Begin(Full(6, 0, Draw));
                    _view.Render(Full(6, 0, Standby), deferTurnDisplay: true);
                    fx.Play(new[] { PhaseOf(0, Standby) });
                    yield return null;
                    var before = _view.DebugHeaderPillLook;
                    float start = Time.unscaledTime, peak = 1, peakAt = -1, topGlint = 0, maxDt = 0;
                    int grew = 0, pulseFrames = 0, ringFramesOn = 0;
                    float lastScale = 1;
                    fx.PhaseActivity();
                    void LookPulse()
                    {
                        if (_view.DebugHeaderPillLook is not { } lk) return;
                        if (_view.DebugRingPulse.on) ringFramesOn++;
                        if (lk.glint > 0.001f) pulseFrames++;
                        if (lk.scale > peak) { peak = lk.scale; peakAt = Time.unscaledTime - start; }
                        if (Mathf.Abs(lk.scale - 1) > 0.0001f) grew++;
                        topGlint = Mathf.Max(topGlint, lk.glint);
                        lastScale = lk.scale;
                    }
                    LookPulse();
                    var until = Time.unscaledTime + 1f;
                    while (Time.unscaledTime < until) { yield return null; maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime); LookPulse(); }
                    string mode = calm ? "calm" : "motion";
                    if (before is { } b0 && Mathf.Abs(b0.scale - 1) > 0.0001f) problems.Add($"{mode}: scale {b0.scale:0.000} before the pulse");
                    if (Mathf.Abs(lastScale - 1) > 0.0001f) problems.Add($"{mode}: scale {lastScale:0.000} after the pulse");
                    if (ringFramesOn == 0) problems.Add($"{mode}: the ring did not pulse");
                    if (pulseFrames == 0) problems.Add($"{mode}: the pill did not pulse");
                    if (!calm && (Mathf.Abs(peak - 1.05f) > 0.01f || peakAt > 0.1f + maxDt)) problems.Add($"motion: peak scale {peak:0.000} at {peakAt:0.000} s (want 1.05 within 0.1 s)");
                    if (calm && grew > 0) problems.Add($"calm: scale off 1 on {grew} frames");
                    if (Mathf.Abs(topGlint - 0.18f) > 0.01f) problems.Add($"{mode}: the glint up to {topGlint:0.000} (want 0.18)");
                    pulseNotes += $"{mode}: peak {peak:0.000} at {peakAt:0.000} s, glint {topGlint:0.00}, {pulseFrames} frames; ";
                }
                FxSettings.ReducedMotionOverride = false;
                yield return Display(classic);
                Report($"S3-5b the pill reads the shown turn: it agrees with the ring on {frames - wrong - missing} of {frames} frames of a staged turn (a new turn, Draw, Standby, Main 1, "
                       + $"Battle, a new turn); {pulseNotes}" + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0 && frames > 0);
            }

            // ==== S3-2d: Large stats on the field only: the Special Summon form's ghost cards wear no stat plate =================
            {
                var problems = new List<string>();
                string note = "";
                var stats = classic;
                stats.LargeStats = true;
                ChoiceSet? formSet = null;
                ChoiceSet? Staged(out string err)
                {
                    err = "";
                    try
                    {
                        // A two-monster form (as a Special Summon of two would ask), built the engine's way: its constructor is the
                        // engine's own (internal), so the row reaches it by reflection.
                        var ctor = typeof(SummonForm).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).First();
                        var entries = new List<SummonEntry>
                        {
                            new SummonEntry { Code = monsters[4 % monsters.Count], Positions = 0x5 },
                            new SummonEntry { Code = monsters[5 % monsters.Count], Positions = 0x5 },
                        };
                        var place = new PlacePrompt { Count = 1 };
                        var form = (SummonForm)ctor.Invoke(new object[] { place, 0, monsters[0], entries, new List<int> { 0, 2, 4 }, 2 });
                        return new ChoiceSet { Title = "Choose a zone for your monsters", Prompt = place, Form = form, Choices = { new Choice { Label = "leftmost" } } };
                    }
                    catch (Exception ex) { err = $"{ex.GetType().Name}: {ex.Message}"; return null; }
                }
                foreach (var (mode, s) in new[] { ("Large stats", stats), ("Classic", classic) })
                {
                    yield return Display(s);
                    formSet = Staged(out var err);
                    if (formSet == null) { problems.Add($"no form staged ({err})"); break; }
                    yield return Begin(Full(6, 0, Main1), formSet); // your monsters in zones 1 and 3: the ghosts go to 0 and 2
                    yield return Wait(0.6f);
                    var ghosts = _view.DebugFormGhosts.Select(g => g.GetComponent<CardView>()).Where(v => v != null).ToList();
                    int ghostPlates = ghosts.Count(v => v.DebugStatPlate != null);
                    int fieldPlates = Cards().Count(v => v.DebugStatPlate != null && !ghosts.Contains(v));
                    note += $"{mode}: {ghosts.Count} ghosts, {ghostPlates} with a plate, {fieldPlates} field cards with one; ";
                    if (ghosts.Count != 2) problems.Add($"{mode}: {ghosts.Count} ghosts (want 2)");
                    if (ghostPlates > 0) problems.Add($"{mode}: {ghostPlates} ghosts wear the stat plate");
                    if (mode == "Large stats" && fieldPlates == 0) problems.Add("Large stats: no field card wears the plate");
                    if (mode == "Classic" && fieldPlates > 0) problems.Add($"Classic: {fieldPlates} plates");
                    if (mode == "Large stats") yield return Shot("s3-form-ghosts");
                    _view.ShowChoices(null, false);
                    yield return null;
                }
                yield return Display(classic);
                Report($"S3-2d Large stats on the field only: {note.TrimEnd(' ', ';')}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== S3-6b: the action word: "TARGET" for a card selection, "CAN PLAY" for an idle command, put back after =========
            {
                var problems = new List<string>();
                var notes = new List<string>();
                var tags = classic;
                tags.ActionTags = true;
                _view.HiddenSeat = 1;
                Names(You, Mika);
                yield return Display(tags);
                foreach (var (what, set, want) in new[] { ("a card selection", Targets(), "TARGET"), ("an idle command", Idle(), "CAN PLAY") })
                {
                    yield return Begin(Full(6, 0, Main1), set);
                    yield return Frames(2);
                    var words = Cards().Select(v => v.DebugActionTag).Where(t => t.Length > 0).ToList();
                    notes.Add($"{what}: {words.Count} tags \"{string.Join("\", \"", words.Distinct())}\"");
                    if (words.Count == 0) problems.Add($"{what}: no tag");
                    if (words.Any(t => t != want)) problems.Add($"{what}: tags read {string.Join(", ", words.Distinct())} (want {want})");
                    if (CardView.ActionWord != "CAN PLAY") problems.Add($"{what}: ActionWord left at \"{CardView.ActionWord}\"");
                }
                yield return Display(classic);
                yield return Begin(Full(6, 0, Main1));
                Report($"S3-6b the action word: {string.Join("; ", notes)}; after the render \"{CardView.ActionWord}\""
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== S3-10: Gentle hits (JAK-98's table): shakes, flashes and holds by look; the number and the chip the same ===========
            // Bold 3000: 1 shake, 1 flash; Bold final blow: 1 shake, 1 flash (the white one). Gentle 3000: no shake, 1 flash of 0.25
            // or less; Gentle final blow: 1 shake of 10 px, 1 flash of 0.25 or less. Reduced motion: neither. The 3000 hit holds the
            // same in all three; the final blow holds the same in Gentle and Reduced, and Bold longer by (0.8 - 0.6) x K(2500, 4) x s.
            // Counted from BoardFx's logs of drawn flashes and shakes (HIT-EFFECTS-SPEC 6.4).
            {
                var problems = new List<string>();
                var notes = new List<string>();
                var results = new Dictionary<string, (int shakes, float shake, int flashes, float flash, string number, string chip, float hold, float maxDt)>();
                bool canBold = FxSettings.ShakeOn && FxSettings.FlashesOn;
                _view.HiddenSeat = 1;
                Names(You, Mika);
                foreach (var mode in new[] { "Bold", "Gentle", "Reduced motion" })
                {
                    var s = classic;
                    s.GentleHits = mode == "Gentle";
                    FxSettings.ReducedMotionOverride = mode == "Reduced motion";
                    yield return Display(s);
                    foreach (var (hit, lpBefore, amount) in new[] { ("a 3000 direct hit", 8000, 3000), ("a final blow", 2500, 2500) })
                    {
                        FlashLimiter.Shared.Reset();
                        yield return Begin(StageBoard(4, 1, Battle, lpBefore, 8000));
                        _view.Render(StageBoard(4, 1, Battle, lpBefore - amount, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                        string number = "";
                        float start = Time.unscaledTime, held = -1, maxDt = 0;
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 0, amount) });
                        var until = Time.unscaledTime + 5f;
                        while (Time.unscaledTime < until)
                        {
                            yield return null;
                            maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
                            if (number.Length == 0) foreach (var n in _view.DebugLpNumbers(0)) if (n.kind == "big") { number = n.text; break; }
                            if (held < 0 && !fx.Busy) held = Time.unscaledTime - start;
                            if (held >= 0 && Time.unscaledTime - start > held + 1.2f) break;
                        }
                        string chip = _view.ChangeChip(0);
                        var shakes = fx.DebugShakeLog.Where(x => x.at >= start - 0.001f).ToList();
                        var flashes = fx.DebugFlashLog.Where(x => x.at >= start - 0.001f).ToList();
                        float shake = shakes.Count > 0 ? shakes.Max(x => x.strength) : 0, flash = flashes.Count > 0 ? flashes.Max(x => x.alpha) : 0;
                        results[$"{mode}|{hit}"] = (shakes.Count, shake, flashes.Count, flash, number, chip, held, maxDt);
                        notes.Add($"{mode}, {hit}: shakes {shakes.Count} ({shake:0.0} px), flashes {flashes.Count} ({string.Join(" ", flashes.Select(f => $"{f.what} {f.alpha:0.00}"))}), \"{number}\", chip \"{chip}\", held {held:0.000} s");
                    }
                }
                FxSettings.ReducedMotionOverride = false;
                FlashLimiter.Shared.Reset();
                yield return Display(classic);
                // (shakes, flashes, the most a flash may be, the shake's strength: 0 any) by mode and hit.
                var want = new Dictionary<string, (int shakes, int flashes, float flashMax, float shake)>
                {
                    ["Bold|a 3000 direct hit"] = (1, 1, 1, 6), ["Bold|a final blow"] = (1, 1, 1, 0),
                    ["Gentle|a 3000 direct hit"] = (0, 1, 0.25f, 0), ["Gentle|a final blow"] = (1, 1, 0.25f, 10),
                    ["Reduced motion|a 3000 direct hit"] = (0, 0, 0, 0), ["Reduced motion|a final blow"] = (0, 0, 0, 0),
                };
                foreach (var kv in want)
                {
                    var r = results[kv.Key];
                    var w = kv.Value;
                    if (kv.Key.StartsWith("Bold") && !canBold) continue;
                    if (r.shakes != w.shakes || r.flashes != w.flashes) problems.Add($"{kv.Key.Replace("|", ", ")}: {r.shakes} shakes, {r.flashes} flashes (want {w.shakes}, {w.flashes})");
                    if (r.flashes > 0 && r.flash > w.flashMax + 0.005f) problems.Add($"{kv.Key.Replace("|", ", ")}: a flash of {r.flash:0.000} (want {w.flashMax:0.00} or less)");
                    if (w.shake > 0 && r.shakes > 0 && Mathf.Abs(r.shake - w.shake) > 0.05f) problems.Add($"{kv.Key.Replace("|", ", ")}: a shake of {r.shake:0.00} px (want {w.shake:0} px)");
                }
                foreach (var hit in new[] { "a 3000 direct hit", "a final blow" })
                {
                    var bold = results[$"Bold|{hit}"];
                    if (bold.number.Length == 0) problems.Add($"Bold, {hit}: no damage number");
                    foreach (var mode in new[] { "Gentle", "Reduced motion" })
                    {
                        var r = results[$"{mode}|{hit}"];
                        if (r.number != bold.number || r.chip != bold.chip) problems.Add($"{mode}, {hit}: \"{r.number}\" / \"{r.chip}\" (Bold \"{bold.number}\" / \"{bold.chip}\")");
                    }
                }
                {
                    float Tol(params string[] keys) => 2 * keys.Max(k => results[k].maxDt) + 0.02f;
                    var b3 = results["Bold|a 3000 direct hit"];
                    foreach (var mode in new[] { "Gentle", "Reduced motion" })
                    {
                        var r = results[$"{mode}|a 3000 direct hit"];
                        if (r.hold < 0 || Mathf.Abs(r.hold - b3.hold) > Tol("Bold|a 3000 direct hit", $"{mode}|a 3000 direct hit")) problems.Add($"{mode}, a 3000 direct hit: held {r.hold:0.000} s (Bold {b3.hold:0.000} s)");
                    }
                    var bf = results["Bold|a final blow"];
                    var gf = results["Gentle|a final blow"];
                    var rf = results["Reduced motion|a final blow"];
                    // (0.8 - 0.6) x K(2500, turn 4) x s, from this row's own copy of the table: K = 0.6 x W(2500) + 0.4 x (4 - 2) / 18.
                    float k = 0.6f * Mathf.Sqrt(Mathf.Clamp01((2500 - 100) / 3900f)) + 0.4f * Mathf.Clamp01((4 - 2) / 18f);
                    float longer = (0.8f - 0.6f) * k * Mathf.Max(fx.Tempo, 0.43f);
                    if (gf.hold < 0 || rf.hold < 0 || Mathf.Abs(gf.hold - rf.hold) > Tol("Gentle|a final blow", "Reduced motion|a final blow")) problems.Add($"a final blow: Gentle held {gf.hold:0.000} s, Reduced motion {rf.hold:0.000} s (want the same)");
                    if (bf.hold < 0 || gf.hold < 0 || Mathf.Abs(bf.hold - gf.hold - longer) > Tol("Bold|a final blow", "Gentle|a final blow")) problems.Add($"a final blow: Bold held {bf.hold:0.000} s, Gentle {gf.hold:0.000} s (want Bold longer by {longer:0.000} s)");
                    notes.Add($"the final blow: Bold longer than Gentle by {bf.hold - gf.hold:0.000} s (want {longer:0.000})");
                }
                if (!canBold) problems.Add("the saved settings have Shake or Flashes off: Bold cannot show them");
                Report($"S3-10 Gentle hits: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== Shots: the same staged board in Classic and in Clear, on a bright mat and a dark one, at the three sizes ========
            {
                _view.HiddenSeat = 1;
                Names(You, Mika);
                yield return Layout(false);
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    foreach (var (matName, tex) in new[] { ("bright", brightMat), ("dark", darkMat) })
                    {
                        Mats(tex);
                        foreach (var (modeName, s) in new[] { ("classic", classic), ("clear", clear) })
                        {
                            yield return Display(s);
                            yield return Begin(Full(6, 0, Main1), Idle());
                            yield return Frames(2);
                            yield return Shot($"s3-{modeName}-{matName}-{w}x{h}");
                        }
                    }
                }
                yield return Display(classic);
                yield return Resize(1920, 1080);
            }
            yield return null;
        }

        /// <summary>How far <paramref name="b"/> reaches into <paramref name="a"/> up or down (0 when apart, or side by side).</summary>
        private static float OverlapDepthY(Rect a, Rect b)
        {
            float x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return x > 0.5f && y > 0 ? y : 0;
        }
    }
}

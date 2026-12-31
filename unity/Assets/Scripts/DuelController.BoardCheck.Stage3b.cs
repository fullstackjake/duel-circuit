using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Data;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-96 stage 3 rows, part B (docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md, "Check rows"): on the cards. The
    /// Large stat plate (S3-2a geometry, S3-2b words, S3-2c Small untouched and the field's only), the action tags as words
    /// (S3-4) and your own set cards' labels (S3-6). Staged boards of their own (the check's duel is paused); each row sets
    /// BoardDisplay.Override for itself, so they run the same on a `-boarddisplay classic` and a `-boarddisplay clear` run.
    /// Pictured faces are flat-colour test pictures the rows write into the run's own -mods folder and delete after; plain
    /// faces come from CardView.PlainFaces. Everything is put back on every exit path; no setting is written.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>Part B's `-boardmutant` names and every row each one fails, its own row first (as the runs show them).</summary>
        private static readonly (string name, string rows)[] BoardStage3bMutantNames =
        {
            ("plateonart", "S3-2a"), ("platenolevel", "S3-2b"), ("largeeverywhere", "S3-2c"), ("glyphtag", "S3-4, S3-4b, S3-6b, S3-7a, S3-8"), ("labelleak", "S3-6"),
            // The leftovers (JAK-142, JAK-143): set labels' size and contrast, the pile's tag, a big hand's tags, and the halves
            // no mutant covered: Small's own strip and today's Peek tag (both Classic's, so the stored board fails too).
            ("tinylabel", "S3-6"), ("thinplate", "S3-6"), ("looselabel", "S3-6"), ("hyphencut", "S3-6"), ("piletop", "S3-4"), ("longtag", "S3-4b"),
            ("bigsmall", "S3-2c, S3-0"), ("nopeek", "S3-6, S3-0"),
        };

        private IEnumerator BoardStage3bRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden, ignore0 = BoardView.DebugIgnorePointer;
            int hiddenSeat0 = _view.HiddenSeat;
            var override0 = BoardDisplay.Override;
            var tabs0 = FxSettings.PlayableTabsOverride;
            var word0 = CardView.ActionWord;
            bool plain0 = CardView.PlainFaces;
            var cache0 = ArtLoader.CacheFolder;
            var mats0 = new[] { _view.Mat.DebugSave(0), _view.Mat.DebugSave(1) };
            var pending = _view.Prompt.Current;
            var pictures = new List<string>();
            _paused = true; // the check's duel holds still under the staged boards
            BoardView.DebugIgnorePointer = true;
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: S3b rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            var rows = Stage1Flat(BoardStage3bBody(folder, report, pictures));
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
                    report($"S3b rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows catch their own exceptions above).
            foreach (var file in pictures) { try { File.Delete(file); } catch (Exception) { } }
            if (pictures.Count > 0) CardView.Art?.Refresh();
            ArtLoader.CacheFolder = cache0;
            BoardDisplay.Override = override0;
            FxSettings.PlayableTabsOverride = tabs0;
            CardView.ActionWord = word0;
            CardView.PlainFaces = plain0;
            _view.HiddenSeat = hiddenSeat0;
            for (int p = 0; p < 2; p++) _view.Mat.DebugRestore(p, mats0[p]);
            if (_view.PileViewerOpen || _view.PilePickerOpen) _view.ClosePileViewer();
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            else { _view.DevPanel = !dev0; _view.DevPanel = dev0; }
            _view.Dialogs.SetHidden(hidden0);
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.Render(_board);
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
            report($"S3b rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0}) and the switches "
                   + $"(override {(BoardDisplay.Override.HasValue ? "set" : "none")}, tabs {FxSettings.PlayableTabsOverride?.ToString() ?? "none"}, word \"{CardView.ActionWord}\", plain {CardView.PlainFaces})",
                Screen.width == width0 && Screen.height == height0 && Nullable.Equals(BoardDisplay.Override, override0) && FxSettings.PlayableTabsOverride == tabs0
                && CardView.ActionWord == word0 && CardView.PlainFaces == plain0);
        }

        private IEnumerator BoardStage3bBody(string folder, Action<string, bool> Report, List<string> pictures)
        {
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-{name}.png"));
                yield return null;
            }
            IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            var sizes = new[] { (1920, 1080), (1280, 800), (1280, 720) };
            _view.Dialogs.SetHidden(true); // the duel's pending decision stays out of the shots
            _view.HiddenSeat = 1; // you play seat 0
            var brightMat = FlatMat("#BDB190");
            var darkMat = FlatMat("#61130E");
            void Mats(Texture2D tex) { for (int p = 0; p < 2; p++) _view.Mat.SetTheme(p, _view.Mat.ThemeOf(p), tex); }
            Mats(brightMat);
            BoardDisplay.Switches On(bool stats = false, bool tags = false, bool labels = false) =>
                new BoardDisplay.Switches { LargeStats = stats, ActionTags = tags, SetLabels = labels };

            // ---- Cards: none with a picture the player has (the pictured ones get the check's own flat-colour pictures) ----
            var pack = _cardPack!;
            var art = CardView.Art;
            var installed = new HashSet<uint>(art?.Installed ?? (IReadOnlyList<uint>)Array.Empty<uint>());
            // Free: no picture of the player's (the six get the check's own); Any: drawn as plain faces (PlainFaces) or as backs.
            bool Any(CardInfo c) => c.Alias == 0 && c.Code < 100000000;
            bool Free(CardInfo c) => Any(c) && !installed.Contains(c.Code);
            const uint Pendulum = CardType.Pendulum;
            var mains = pack.All.Where(c => Free(c) && (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster && (c.Type & Pendulum) == 0
                    && (c.Level & 0xff) is >= 3 and <= 8 && c.Attack is >= 1000 and < 10000 && c.Defense is >= 600 and < 10000)
                .OrderBy(c => c.Code).Take(6).ToList();
            var xyz = pack.All.Where(c => Any(c) && (c.Type & CardType.Xyz) != 0 && (c.Type & Pendulum) == 0 && c.Attack > 0 && c.Defense >= 0).OrderBy(c => c.Code).FirstOrDefault();
            var link = pack.All.Where(c => Any(c) && (c.Type & CardType.Link) != 0 && c.Attack > 0).OrderBy(c => c.Code).FirstOrDefault();
            var unknown = pack.All.Where(c => Any(c) && (c.Type & CardType.Monster) != 0 && (c.Type & (CardType.Link | Pendulum)) == 0 && !c.IsExtraDeckMonster
                && c.Attack < 0 && (c.Level & 0xff) > 0).OrderBy(c => c.Code).FirstOrDefault();
            var spell = pack.All.Where(c => Any(c) && (c.Type & CardType.Spell) != 0 && c.Name.Length >= 5).OrderBy(c => c.Name.Length).ThenBy(c => c.Code).FirstOrDefault();
            var trap = pack.All.Where(c => Any(c) && (c.Type & CardType.Trap) != 0 && c.Name.Length >= 5).OrderBy(c => c.Name.Length).ThenBy(c => c.Code).FirstOrDefault();
            var longTrap = pack.All.Where(c => Any(c) && (c.Type & CardType.Trap) != 0).OrderByDescending(c => c.Name.Length).ThenBy(c => c.Code).FirstOrDefault();
            if (mains.Count < 6 || xyz == null || link == null || unknown == null || spell == null || trap == null || longTrap == null || art == null)
            {
                Report($"S3-2a/2b/2c/4/6 need cards: 6 Main Deck monsters without a picture installed ({mains.Count}), an Xyz ({xyz != null}), a Link ({link != null}), "
                       + $"a \"?\" monster ({unknown != null}), a Spell ({spell != null}), a Trap ({trap != null}), card art ({art != null})", false);
                yield break;
            }
            FieldCard Up(CardInfo c, bool defense = false, int atk = int.MinValue, int def = int.MinValue) => new FieldCard
            {
                Code = c.Code, Position = defense ? Position.FaceUpDefense : Position.FaceUpAttack, Type = c.Type, Level = c.Level & 0xff,
                Rank = (c.Type & CardType.Xyz) != 0 ? c.Level & 0xff : 0, LinkRating = (c.Type & CardType.Link) != 0 ? c.Level & 0xff : 0,
                Attack = atk == int.MinValue ? c.Attack : atk, Defense = def == int.MinValue ? c.Defense : def, IsPublic = true,
            };
            FieldCard Down(CardInfo c, bool setThisTurn = false) => new FieldCard
            {
                Code = c.Code, Position = Position.FaceDownDefense, Type = c.Type, Level = c.Level & 0xff,
                Attack = c.Attack, Defense = c.Defense, Status = setThisTurn ? 0x10u : 0,
            };
            BoardState Staged() => StageBoard(6, 0, Ygo.Engine.Phase.Main1, 8000, 8000);
            CardView? At(int p, uint location, int seq) => _view.ViewAt(p, location, seq)?.GetComponent<CardView>();
            IEnumerator Show(BoardState b, ChoiceSet? set = null)
            {
                _view.Fx.Clear();
                _view.ClearCallouts();
                _view.HideAttackArrow();
                _view.Render(b);
                _view.ShowChoices(set ?? new ChoiceSet { Title = "", Prompt = new IdlePrompt() }, false);
                yield return null;
                yield return null;
                yield return null;
            }
            ChoiceSet Acting(params CardRef[] cards)
            {
                var set = new ChoiceSet { Title = "", Prompt = new IdlePrompt() };
                foreach (var c in cards) set.Choices.Add(new Choice { Label = "Activate", Verb = "Activate", Card = c });
                return set;
            }
            static string Plain(string s) => Regex.Replace(s ?? "", "<[^>]+>", "");
            static Rect Shrunk(Rect r, float by) => Rect.MinMaxRect(r.xMin + by, r.yMin + by, r.xMax - by, r.yMax - by);
            static bool Hits(Rect a, Rect b) => a.width > 0 && b.width > 0 && Shrunk(a, 0.5f).Overlaps(Shrunk(b, 0.5f));
            static bool Inside(Rect inner, Rect outer, float tol) =>
                inner.xMin >= outer.xMin - tol && inner.yMin >= outer.yMin - tol && inner.xMax <= outer.xMax + tol && inner.yMax <= outer.yMax + tol;
            static float Tilt(Transform t) => Mathf.Abs(Mathf.DeltaAngle(t.eulerAngles.z, 0));
            static Rect Box(Transform t) => BoardView.ScreenRect((RectTransform)t);

            // ---- The check's own flat-colour pictures, for pictured faces (written in this run's -mods, deleted after) ----
            ArtLoader.CacheFolder = Path.Combine(folder, "art-cache");
            var colours = new[] { new Color(0.2f, 0.5f, 0.8f), new Color(0.7f, 0.3f, 0.2f), new Color(0.25f, 0.6f, 0.35f), new Color(0.55f, 0.35f, 0.7f), new Color(0.8f, 0.7f, 0.2f), new Color(0.3f, 0.3f, 0.35f) };
            Directory.CreateDirectory(art.ImagesFolder);
            for (int i = 0; i < mains.Count; i++)
            {
                const int w = 276, h = 400;
                var t = new Texture2D(w, h, TextureFormat.RGB24, false);
                var px = new Color32[w * h];
                Color32 ca = colours[i], cb = new Color(0.92f, 0.92f, 0.95f);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        px[y * w + x] = Mathf.Abs(x - y * 0.69f) < 30 ? cb : ca; // a flat colour with one diagonal stripe
                t.SetPixels32(px);
                t.Apply();
                var file = Path.Combine(art.ImagesFolder, $"{mains[i].Code}.png");
                File.WriteAllBytes(file, t.EncodeToPNG());
                Destroy(t);
                pictures.Add(file);
            }
            art.Refresh();
            bool picturesShow = mains.All(c => art.Get(c.Code) != null);

            // ==== S3-2a: the Large plate's place, at three sizes, both layouts, pictured and plain, both positions, both seats =====
            {
                BoardDisplay.Override = On(stats: true);
                FxSettings.PlayableTabsOverride = false;
                // Mixed positions in all five columns of both seats; your column 0 highlighted (a 5-unit border).
                BoardState PlateBoard()
                {
                    var b = Staged();
                    bool[] defense0 = { false, true, false, true, false }, defense1 = { true, false, true, false, false };
                    for (int i = 0; i < 5; i++)
                    {
                        b.Players[0].Monsters[i] = Up(mains[i], defense0[i]);
                        b.Players[1].Monsters[i] = Up(mains[(i + 1) % mains.Count], defense1[i]);
                    }
                    return b;
                }
                var problems = new List<string>();
                int checkedPlates = 0;
                bool sawTopPicture = false, sawBottomPlain = false;
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        _view.DevPanel = dev;
                        foreach (bool plainFaces in new[] { false, true })
                        {
                            CardView.PlainFaces = plainFaces;
                            Mats(plainFaces ? darkMat : brightMat);
                            yield return Show(PlateBoard(), Acting(new CardRef(mains[0].Code, 0, Location.MZone, 0)));
                            string where = $"{w}x{h} {(dev ? "dev" : "play")} {(plainFaces ? "plain" : "pictured")}";
                            var plates = new List<(int p, int z, Rect plate)>();
                            var cardBoxes = new List<(int p, int z, Rect box)>();
                            for (int p = 0; p < 2; p++)
                                for (int z = 0; z < 5; z++)
                                    if (At(p, Location.MZone, z) is CardView v) cardBoxes.Add((p, z, Box(v.transform)));
                            for (int p = 0; p < 2; p++)
                                for (int z = 0; z < 5; z++)
                                {
                                    var v = At(p, Location.MZone, z);
                                    string who = $"{where} seat {p} zone {z}";
                                    if (v == null) { problems.Add($"{who}: no card"); continue; }
                                    bool defense = Mathf.Abs(Mathf.DeltaAngle(v.transform.localEulerAngles.z, 0)) is > 45 and < 135;
                                    bool pictured = !v.PlainFace;
                                    if (pictured == plainFaces) problems.Add($"{who}: face is {(pictured ? "a picture" : "plain")}, want {(plainFaces ? "plain" : "a picture")}");
                                    var d = v.DebugStatPlate;
                                    if (d is not { } plate) { problems.Add($"{who}: no plate"); continue; }
                                    checkedPlates++;
                                    float unit = v.transform.lossyScale.x;
                                    var card = Box(v.transform);
                                    int count = v.GetComponentsInChildren<RectTransform>(true).Count(t => t.name == "StatPlate");
                                    if (count != 1) problems.Add($"{who}: {count} plates");
                                    if (v.transform.Find("Face/Stats") != null) problems.Add($"{who}: the Small strip is drawn too");
                                    float pw = plate.screen.width / unit, ph = plate.screen.height / unit;
                                    if (Mathf.Abs(pw - 102) > 0.5f + 1 / unit || Mathf.Abs(ph - 23) > 0.5f + 1 / unit) problems.Add($"{who}: plate {pw:0.0} x {ph:0.0} units (want 102 x 23)");
                                    if (Hits(plate.screen, plate.nameBar)) problems.Add($"{who}: plate {Fmt(plate.screen)} covers the name bar {Fmt(plate.nameBar)}");
                                    if (Hits(plate.screen, plate.art)) problems.Add($"{who}: plate {Fmt(plate.screen)} covers the art {Fmt(plate.art)}");
                                    if (!defense)
                                    {
                                        if (plate.screen.yMin < plate.textBox.yMin - 1 || plate.screen.yMax > plate.textBox.yMax + 1)
                                            problems.Add($"{who}: plate {Fmt(plate.screen)} not inside the text box {Fmt(plate.textBox)} in y");
                                        if (plate.screen.width > card.width + 16 * unit + 1) problems.Add($"{who}: plate {plate.screen.width:0.0} px wide, card {card.width:0.0} + 2 x 8 units");
                                    }
                                    else
                                    {
                                        float overlap = Mathf.Min(plate.screen.yMax, card.yMax) - Mathf.Max(plate.screen.yMin, card.yMin);
                                        if (overlap > 6.5f * unit + 1) problems.Add($"{who}: sideways plate overlaps the card by {overlap / unit:0.0} units (at most 6.5)");
                                        if (plate.screen.center.y > card.center.y) problems.Add($"{who}: sideways plate above the card");
                                    }
                                    if (plate.fontSize * unit < 9 - 0.05f) problems.Add($"{who}: words at {plate.fontSize} = {plate.fontSize * unit:0.0} px (floor 9)");
                                    var words = v.transform.Find("StatPlate")?.GetComponentInChildren<Text>();
                                    if (words == null || !words.enabled) problems.Add($"{who}: the plate has no words");
                                    else
                                    {
                                        if (words.cachedTextGenerator.lineCount != 1) problems.Add($"{who}: {words.cachedTextGenerator.lineCount} lines");
                                        if (Tilt(words.transform) > 0.5f) problems.Add($"{who}: words turned {words.transform.eulerAngles.z:0}°");
                                    }
                                    bool top = p == 1 && pictured && !defense;
                                    if (top != plate.screen.center.y > card.center.y) problems.Add($"{who}: plate at the screen {(top ? "bottom" : "top")} (want {(top ? "top" : "bottom")})");
                                    if (top) sawTopPicture = true;
                                    if (p == 1 && !pictured && !defense) sawBottomPlain = true;
                                    plates.Add((p, z, plate.screen));
                                    // Neighbours: never another card or plate; 26 units between plates of a row (any positions).
                                    foreach (var other in cardBoxes)
                                        if ((other.p, other.z) != (p, z) && Hits(plate.screen, other.box)) problems.Add($"{who}: plate touches the card at seat {other.p} zone {other.z}");
                                }
                            for (int i = 0; i < plates.Count; i++)
                                for (int j = 0; j < plates.Count; j++)
                                {
                                    if (i == j) continue;
                                    var (a, b) = (plates[i], plates[j]);
                                    if (a.p == b.p && b.z == a.z + 1)
                                    {
                                        float gap = Mathf.Max(b.plate.xMin - a.plate.xMax, a.plate.xMin - b.plate.xMax), unit = At(a.p, Location.MZone, a.z)!.transform.lossyScale.x;
                                        if (gap < 26 * unit - 1) problems.Add($"{where} seat {a.p}: plates of zones {a.z} and {b.z} {gap / unit:0.0} units apart (want 26)");
                                    }
                                    else if (j > i && Hits(a.plate, b.plate)) problems.Add($"{where}: plates of seat {a.p} zone {a.z} and seat {b.p} zone {b.z} touch");
                                }
                            if (!dev)
                                yield return Shot($"s3-plate-{w}x{h}{(plainFaces ? "-dark" : "")}");
                            if (dev && h == 720 && !plainFaces) yield return Shot($"s3-plate-{w}x{h}-dev");
                        }
                    }
                }
                CardView.PlainFaces = false;
                _view.DevPanel = false;
                Mats(brightMat);
                Report($"S3-2a the Large plate: {checkedPlates} plates checked (3 sizes x 2 layouts x pictured/plain x 10 cards, mixed positions, both seats; "
                       + $"test pictures show {picturesShow}, the opponent's picture at the top {sawTopPicture}, their plain face at the bottom {sawBottomPlain})"
                       + (problems.Count > 0 ? $": {problems.Count} problems: {string.Join("; ", problems.Take(8))}" : ": each one plate, 102 x 23, inside the text box (sideways: under the card, 6.5 or less into it), clear of the name and art, upright, 9 px or more, one line"),
                    problems.Count == 0 && checkedPlates == 120 && picturesShow && sawTopPicture && sawBottomPlain);
            }

            // ==== S3-2b: the plate's words: Level, Rank, Link rating; ATK and DEF; no DEF on a Link; arrows and colours; "?" =====
            {
                yield return Resize(1920, 1080);
                BoardDisplay.Override = On(stats: true);
                FxSettings.PlayableTabsOverride = false;
                CardView.PlainFaces = true;
                var normal = mains[0];
                var xyzCard = Up(xyz);
                xyzCard.OverlayCount = 2;
                var b = Staged();
                b.Players[0].Monsters[0] = Up(normal);
                b.Players[0].Monsters[1] = xyzCard;
                b.Players[0].Monsters[2] = Up(link);
                b.Players[0].Monsters[3] = Up(unknown);
                b.Players[0].Monsters[4] = Up(normal, atk: normal.Attack + 500, def: normal.Defense - 500);
                yield return Show(b);
                string Words(int z) => At(0, Location.MZone, z)?.DebugStatPlate is { } d ? d.text : "(no plate)";
                var want = new[]
                {
                    $"L{normal.Level & 0xff} {normal.Attack}/{normal.Defense}",
                    $"R{xyz.Level & 0xff} {CardDetail.Stat(xyz.Attack)}/{CardDetail.Stat(xyz.Defense)} [2]",
                    $"LINK-{link.Level & 0xff} {link.Attack}",
                    $"L{unknown.Level & 0xff} {CardDetail.Stat(unknown.Attack)}/{CardDetail.Stat(unknown.Defense)}",
                };
                var got = Enumerable.Range(0, 5).Select(Words).ToList();
                var wrong = Enumerable.Range(0, 4).Where(i => Plain(got[i]) != want[i]).Select(i => $"\"{Plain(got[i])}\" (want \"{want[i]}\")").ToList();
                string boosted = got[4];
                bool up = boosted.Contains($"<color=#6FC3FF>▲{normal.Attack + 500}</color>"), down = boosted.Contains($"<color=#FF7070>▼{normal.Defense - 500}</color>");
                bool levelKept = Plain(boosted).StartsWith($"L{normal.Level & 0xff} ");
                bool dim = got[0].StartsWith($"<color=#B9C4D6>L{normal.Level & 0xff}</color>") && got[0].Contains("<color=#8C97AB>/</color>");
                bool noDef = !Plain(got[2]).Contains("/");
                CardView.PlainFaces = false;
                Report($"S3-2b the plate's words: {string.Join(" | ", got.Select(g => $"\"{Plain(g)}\""))}; the boost and the cut in StatLine's colours and arrows ({up}, {down}), Level kept on the boosted card {levelKept}; "
                       + $"the Level dimmed and the slash grey {dim}; no DEF on the Link {noDef}" + (wrong.Count > 0 ? $"; WRONG: {string.Join("; ", wrong)}" : ""),
                    wrong.Count == 0 && up && down && levelKept && dim && noDef);
            }

            // ==== S3-2b note: the design note's fit table as Unity fits it (what shows, at what size), at 1920x1080 and 1280x720 ====
            {
                BoardDisplay.Override = On(stats: true);
                CardView.PlainFaces = true;
                var normal = mains[0];
                CardInfo Printed(CardInfo like, uint type, uint level, int atk, int def) => new CardInfo
                {
                    Code = like.Code, Type = type, Level = level, Attack = atk, Defense = def, Name = like.Name, Text = like.Text, Attribute = like.Attribute, Race = like.Race,
                };
                const uint Mon = CardType.Monster | 0x10;
                uint xyzType = xyz.Type, linkType = link.Type;
                var table = new (string want, CardInfo info, FieldCard card)[]
                {
                    ("L4 1800/1200", Printed(normal, Mon, 4, 1800, 1200), new FieldCard { Level = 4, Attack = 1800, Defense = 1200 }),
                    ("L12 3000/2500", Printed(normal, Mon, 12, 3000, 2500), new FieldCard { Level = 12, Attack = 3000, Defense = 2500 }),
                    ("L10 10000/10000", Printed(normal, Mon, 10, 10000, 10000), new FieldCard { Level = 10, Attack = 10000, Defense = 10000 }),
                    ("L4 ▲1800/▼1200", Printed(normal, Mon, 4, 1300, 1700), new FieldCard { Level = 4, Attack = 1800, Defense = 1200 }),
                    ("L12 ▲3000/▼2500", Printed(normal, Mon, 12, 2000, 3000), new FieldCard { Level = 12, Attack = 3000, Defense = 2500 }),
                    ("R4 2500/2000 [2]", Printed(xyz, xyzType, 4, 2500, 2000), new FieldCard { Rank = 4, Attack = 2500, Defense = 2000, OverlayCount = 2 }),
                    ("R12 ▲5000/▼4000 [5]", Printed(xyz, xyzType, 12, 4000, 4500), new FieldCard { Rank = 12, Attack = 5000, Defense = 4000, OverlayCount = 5 }),
                    ("LINK-2 1800", Printed(link, linkType, 2, 1800, 0), new FieldCard { LinkRating = 2, Attack = 1800 }),
                    ("LINK-5 ▲10000", Printed(link, linkType, 5, 5000, 0), new FieldCard { LinkRating = 5, Attack = 10000 }),
                    ("L4 ?/?", Printed(normal, Mon, 4, -2, -2), new FieldCard { Level = 4, Attack = -2, Defense = -2 }),
                    ("L12 ▲10000/▼10000", Printed(normal, Mon, 12, 5000, 12000), new FieldCard { Level = 12, Attack = 10000, Defense = 10000 }),
                };
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    var page = Ui.Overlay(transform, "S3bFit", 31000);
                    var views = new List<CardView>();
                    for (int i = 0; i < table.Length; i++)
                    {
                        var (_, info, card) = table[i];
                        card.Code = info.Code;
                        card.Type = info.Type;
                        card.Position = Position.FaceUpAttack;
                        card.IsPublic = true;
                        views.Add(CardView.Create(page, new Vector2(-750 + i * 140, 0), CardView.FieldSize, card, info, 0, true, null));
                    }
                    yield return null;
                    yield return null;
                    var lines = new List<string>();
                    for (int i = 0; i < table.Length; i++)
                        lines.Add(views[i].DebugStatPlate is { } d ? $"{table[i].want} -> \"{Plain(d.text)}\" {d.fontSize}" : $"{table[i].want} -> no plate");
                    Debug.Log($"board check: note S3-2b fit at {w}x{h} (the note's case -> shown, size in units): {string.Join(" | ", lines)}");
                    Destroy(page.parent.gameObject);
                }
                CardView.PlainFaces = false;
                yield return Resize(1920, 1080);
            }

            // ==== S3-2c: Small is today's strip, and Large is the field's only (hand, piles, pile viewer keep Small) ==============
            {
                yield return Resize(1920, 1080);
                var problems = new List<string>();
                var normal = mains[0];
                string[] smallChoices = { $"L{normal.Level & 0xff} {normal.Attack}/{normal.Defense}", $"{normal.Attack}/{normal.Defense}", $"{normal.Attack}" };
                // A board with the card on the field, in your hand, on top of your GY and in it.
                BoardState SmallBoard()
                {
                    var b = Staged();
                    b.Players[0].Monsters[2] = Up(normal);
                    b.Players[0].Monsters[3] = Up(normal, defense: true);
                    b.Players[1].Monsters[2] = Up(normal);
                    for (int i = 0; i < 4; i++) b.Players[0].Hand.Add(new FieldCard { Code = mains[i].Code, Position = Position.FaceUpAttack, Type = mains[i].Type, Level = mains[i].Level & 0xff, Attack = mains[i].Attack, Defense = mains[i].Defense, IsPublic = true });
                    for (int i = 0; i < 3; i++) b.Players[0].Graveyard.Add(Up(mains[i]));
                    return b;
                }
                string? StripProblem(CardView? v, string who, bool field)
                {
                    if (v == null) return $"{who}: no card";
                    if (v.DebugStatPlate != null || v.transform.Find("StatPlate") != null) return $"{who}: has the Large plate";
                    var strip = v.transform.Find("Face/Stats") as RectTransform;
                    if (strip == null) return $"{who}: no Small strip";
                    var t = strip.GetComponentInChildren<Text>();
                    var fit = t != null ? t.GetComponent<CardText>() : null;
                    if (t == null || fit == null) return $"{who}: the strip has no fitted words";
                    if (!field) return null; // a hand card's strip is HandStats' (ATK/DEF on its visible side): only there
                    var problems2 = new List<string>();
                    bool turned = strip.anchorMin.y > 0.5f;
                    if (!turned && (strip.anchorMin != Vector2.zero || Mathf.Abs(strip.anchorMax.y - 0.18f) > 0.001f || strip.anchorMax.x != 1)) problems2.Add($"anchors {strip.anchorMin}-{strip.anchorMax} (want 0..0.18)");
                    if (turned && (Mathf.Abs(strip.anchorMin.y - 0.82f) > 0.001f || strip.anchorMax != Vector2.one)) problems2.Add($"turned anchors {strip.anchorMin}-{strip.anchorMax} (want 0.82..1)");
                    if (fit.Max != 11 || t.fontSize != 11 || Mathf.Abs(fit.FloorPx - CardText.NameFloor) > 0.001f) problems2.Add($"size {t.fontSize}, max {fit.Max}, floor {fit.FloorPx} (want 11, 11, 7)");
                    if (fit.Choices == null || !fit.Choices.Select(Plain).SequenceEqual(smallChoices)) problems2.Add($"choices {string.Join(" | ", fit.Choices ?? Array.Empty<string>())}");
                    if (Plain(t.text) != smallChoices[0]) problems2.Add($"text \"{t.text}\"");
                    if (fit.Adjust == null || fit.Cut) problems2.Add("no growth (Adjust) or cut");
                    return problems2.Count > 0 ? $"{who}: {string.Join(", ", problems2)}" : null;
                }
                // Large off: the field's strip as today, no plate.
                BoardDisplay.Override = BoardDisplay.Switches.Classic;
                CardView.PlainFaces = true;
                yield return Show(SmallBoard());
                foreach (var (p, z, who) in new[] { (0, 2, "Small, your Attack card"), (0, 3, "Small, your Defense card"), (1, 2, "Small, their card") })
                    if (StripProblem(At(p, Location.MZone, z), who, field: true) is string s) problems.Add(s);
                // Large on: the field has plates; the hand, the GY's top card and the pile viewer keep Small.
                BoardDisplay.Override = On(stats: true);
                yield return Show(SmallBoard());
                if (At(0, Location.MZone, 2)?.DebugStatPlate == null) problems.Add("Large: the field card has no plate");
                for (int i = 0; i < 4; i++)
                    if (StripProblem(At(0, Location.Hand, i), $"Large, hand card {i}", field: false) is string s) problems.Add(s);
                var gyTop = _view.ViewAt(0, Location.Grave, 0)?.GetComponentsInChildren<CardView>().FirstOrDefault(c => c.ShowsFace);
                if (StripProblem(gyTop, "Large, the GY's top card", field: false) is string g) problems.Add(g);
                var opened = _view.DebugPileClick(0, Location.Grave);
                yield return null;
                yield return null;
                var viewer = _view.DebugPileViewerRoot;
                var viewerCards = viewer != null ? viewer.GetComponentsInChildren<CardView>().Where(c => c.ShowsFace).ToList() : new List<CardView>();
                if (viewerCards.Count == 0) problems.Add($"Large: the pile viewer shows no card ({string.Join(", ", opened)})");
                foreach (var c in viewerCards)
                    if (StripProblem(c, "Large, a pile viewer card", field: false) is string s) problems.Add(s);
                if (_view.PileViewerOpen || _view.PilePickerOpen) _view.ClosePileViewer();
                CardView.PlainFaces = false;
                Report($"S3-2c Small is today's strip (0 to 0.18 of the face, 11, floor 7, three choices, the growth) with Large off; with Large on the hand (4), the GY's top card and the pile viewer ({viewerCards.Count}) keep Small"
                       + (problems.Count > 0 ? $": {string.Join("; ", problems.Take(8))}" : ""), problems.Count == 0);
            }

            // ==== S3-4: action tags as words ("CAN PLAY", "TARGET") on hand, field and pile; off, none; -noplaytabs ===============
            {
                var problems = new List<string>();
                var ink = Ui.Hex("#0E121B");
                var gold = Ui.Hex("#FFC940");
                static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) <= 0.01f && Mathf.Abs(a.g - b.g) <= 0.01f && Mathf.Abs(a.b - b.b) <= 0.01f;
                float captionGap = 99; // the least room between a pile's tag and its caption's plate, in units
                string? TagProblem(CardView? v, string who, string word, string place, Vector2 size)
                {
                    if (v == null) return $"{who}: no card";
                    if (v.DebugActionTag != word) return $"{who}: tag \"{v.DebugActionTag}\" (want \"{word}\")";
                    var tag = (RectTransform)v.transform.Find("Act");
                    var fill = tag.GetComponent<Image>();
                    var t = tag.GetComponentInChildren<Text>();
                    var list = new List<string>();
                    var wantFill = word == "TARGET" ? Color.white : gold;
                    if (fill == null || !Near(fill.color, wantFill)) list.Add($"fill {(fill != null ? "#" + ColorUtility.ToHtmlStringRGB(fill.color) : "none")}");
                    if (!Near(t.color, ink)) list.Add($"words #{ColorUtility.ToHtmlStringRGB(t.color)}");
                    float contrast = fill != null ? Contrast(t.color, fill.color) : 0;
                    if (contrast < 4.5f) list.Add($"contrast {contrast:0.0}");
                    if (t.cachedTextGenerator.lineCount != 1) list.Add($"{t.cachedTextGenerator.lineCount} lines");
                    var box = Box(tag);
                    if (!Inside(box, new Rect(0, 0, Screen.width, Screen.height), 0.5f)) list.Add($"off screen {Fmt(box)}");
                    if (Tilt(tag) > 0.5f + (place == "hand" ? 5 : 0)) list.Add($"turned {tag.eulerAngles.z:0}°");
                    // Its place, relative to the card's centre on screen, in units (the design note's table, +-1 px).
                    float unit = v.transform.lossyScale.x;
                    var centre = BoardView.ScreenRect((RectTransform)v.transform).center;
                    Vector2 off = (box.center - centre) / unit;
                    float want = place switch { "pile" => -size.y / 2 + 13, "sideways" => size.x / 2 + 10, "hand" => size.y / 2, _ => size.y / 2 + 10 };
                    if (place != "hand" && (Mathf.Abs(off.y - want) > 1 / unit + 0.5f || Mathf.Abs(off.x) > 1 / unit + 0.5f)) list.Add($"at ({off.x:0.0}, {off.y:0.0}) (want (0, {want}))");
                    if (Mathf.Abs(box.height / unit - 18) > 1 / unit + 0.5f) list.Add($"{box.height / unit:0.0} high (want 18)");
                    if (place == "pile")
                    {
                        // Clear of the pile's count, its caption's plate, and the top card's name (a plain face's two name lines
                        // reach down to 0.56 of the card, a picture's name bar to 0.885).
                        var whole = Box(v.transform);
                        var name = Rect.MinMaxRect(whole.xMin, whole.yMin + 0.56f * whole.height, whole.xMax, whole.yMax);
                        var count = v.transform.Find("Number")?.GetComponent<Text>();
                        var caption = v.GetComponentInChildren<HintPlateFollower>();
                        if (count == null || caption == null || caption.Plate == null) list.Add("no count or caption to compare with");
                        else
                        {
                            // (The caption is taller with Large labels: 2 units clear, 1.3 px at 1280x720, in both.)
                            float gap = (box.yMin - Box(caption.Plate.transform).yMax) / unit;
                            captionGap = Mathf.Min(captionGap, gap);
                            if (gap < 2) list.Add($"{gap:0.0} units above the caption's plate (want 2)");
                            foreach (var (what, part) in new[] { ("the top card's name", name), ("the count", BoardView.GlyphRect(count)), ("the caption", Box(caption.Plate.transform)) })
                                if (Hits(box, part)) list.Add($"{Fmt(box)} covers {what} {Fmt(part)}");
                        }
                    }
                    return list.Count > 0 ? $"{who}: {string.Join(", ", list)}" : null;
                }
                var normal = mains[0];
                FieldCard InHand(CardInfo c) => new FieldCard { Code = c.Code, Position = Position.FaceUpAttack, Type = c.Type, Level = c.Level & 0xff, Attack = c.Attack, Defense = c.Defense, IsPublic = true };
                foreach (var (w, h) in sizes)
                {
                    yield return Resize(w, h);
                    // The board's own cards (the play layout): a playable hand card, field cards in both positions and the GY.
                    BoardDisplay.Override = On(tags: true);
                    FxSettings.PlayableTabsOverride = true; // (part A makes Action tags the switch; until then the saved key would decide)
                    CardView.PlainFaces = true;
                    var b = Staged();
                    for (int i = 0; i < 5; i++) b.Players[0].Hand.Add(InHand(mains[i]));
                    b.Players[0].Monsters[1] = Up(normal);
                    b.Players[0].Monsters[3] = Up(mains[1], defense: true);
                    for (int i = 0; i < 3; i++) b.Players[0].Graveyard.Add(Up(mains[i]));
                    for (int i = 0; i < 5; i++) b.Players[1].Hand.Add(new FieldCard { Code = 0, Position = 0x8, Type = 0x21 });
                    var set = Acting(new CardRef(mains[2].Code, 0, Location.Hand, 2), new CardRef(normal.Code, 0, Location.MZone, 1),
                        new CardRef(mains[1].Code, 0, Location.MZone, 3), new CardRef(mains[2].Code, 0, Location.Grave, 2));
                    Mats(h == 800 ? darkMat : brightMat);
                    // With Action tags alone, then with everything Clear turns on (Large labels change a pile's caption).
                    foreach (bool whole in new[] { false, true })
                    {
                        if (whole) { BoardDisplay.Override = BoardDisplay.Switches.Clear; _view.ApplyBoardDisplay(); }
                        yield return Show(b, set);
                        string board = CardView.ActionWord; // (BoardView sets it around its card building: "CAN PLAY" for this decision)
                        string which = $"{w}x{h} {(whole ? "Clear's " : "")}board";
                        foreach (var (v, who, place, size) in new[]
                                 {
                                     (At(0, Location.Hand, 2), $"{which} hand card", "hand", new Vector2(90, 126)),
                                     (At(0, Location.MZone, 1), $"{which} field card", "field", CardView.FieldSize),
                                     (At(0, Location.MZone, 3), $"{which} sideways card", "sideways", CardView.FieldSize),
                                     (_view.ViewAt(0, Location.Grave, 0)?.GetComponent<CardView>(), $"{which} GY", "pile", CardView.FieldSize),
                                 })
                            if (TagProblem(v, who, "CAN PLAY", place, size) is string s) problems.Add(s);
                        if (board != "CAN PLAY") problems.Add($"{which}: ActionWord \"{board}\" after an idle decision's render");
                        yield return Shot($"s3-tags-{(whole ? "clear-" : "")}{w}x{h}{(h == 800 ? "-dark" : "")}");
                    }
                    BoardDisplay.Override = On(tags: true);
                    _view.ApplyBoardDisplay();

                    // Every place and both words, built as the board builds them (both seats, both positions, hand, pile).
                    var page = Ui.Overlay(transform, "S3bTags", 31000);
                    Ui.Image(Ui.Stretched("Mat", page, Vector2.zero, Vector2.one), Ui.Hex("#61130E"));
                    foreach (var word in new[] { "CAN PLAY", "TARGET" })
                    {
                        CardView.ActionWord = word;
                        float row = word == "TARGET" ? -200 : 160;
                        var built = new List<(CardView v, string who, string place, Vector2 size)>
                        {
                            (CardView.Create(page, new Vector2(-600, row), CardView.FieldSize, Up(normal), normal, 0, true, null, highlight: true), "your field card", "field", CardView.FieldSize),
                            (CardView.Create(page, new Vector2(-440, row), CardView.FieldSize, Up(normal, defense: true), normal, 0, true, null, highlight: true), "your sideways card", "sideways", CardView.FieldSize),
                            (CardView.Create(page, new Vector2(-280, row), CardView.FieldSize, Up(normal), normal, 1, true, null, highlight: true, flip: true), "their field card", "field", CardView.FieldSize),
                            (CardView.Create(page, new Vector2(-120, row), CardView.FieldSize, Up(normal, defense: true), normal, 1, true, null, highlight: true, flip: true), "their sideways card", "sideways", CardView.FieldSize),
                            (CardView.Create(page, new Vector2(40, row), new Vector2(90, 126), InHand(normal), normal, 0, true, null, offField: true, highlight: true, hand: true), "your hand card", "hand", new Vector2(90, 126)),
                            (CardView.Create(page, new Vector2(200, row), new Vector2(90, 126), InHand(normal), normal, 1, true, null, offField: true, highlight: true, flip: true, hand: true), "their hand card", "hand", new Vector2(90, 126)),
                            (CardView.Pile(page, "GY", new Vector2(360, row), 3, Up(normal), normal, 0, null, highlight: true).GetComponent<CardView>(), "a pile", "pile", CardView.FieldSize),
                        };
                        yield return null;
                        yield return null;
                        foreach (var (v, who, place, size) in built)
                            if (TagProblem(v, $"{w}x{h} {who} \"{word}\"", word, place, size) is string s) problems.Add(s);
                        // The hand tag: on the card's visible side, straddling its top edge.
                        foreach (var (v, flip) in new[] { (built[4].v, false), (built[5].v, true) })
                        {
                            var tag = Box(v.transform.Find("Act"));
                            var card = Box(v.transform);
                            float unit = v.transform.lossyScale.x;
                            bool side = flip ? Mathf.Abs(tag.xMax - (card.center.x + 41 * unit)) <= 1.5f : Mathf.Abs(tag.xMin - (card.center.x - 41 * unit)) <= 1.5f;
                            if (!side || Mathf.Abs(tag.center.y - card.yMax) > 1.5f) problems.Add($"{w}x{h} {(flip ? "their" : "your")} hand tag {Fmt(tag)} on card {Fmt(card)}: not on the visible side of the top edge");
                        }
                    }
                    if (w == 1920) yield return Shot("s3-tags-words-1920x1080");
                    Destroy(page.parent.gameObject);
                    CardView.ActionWord = "CAN PLAY";
                }
                // Off: no tag. -noplaytabs (PlayableTabsOverride false) wins over the switch.
                yield return Resize(1920, 1080);
                var offBoard = Staged();
                for (int i = 0; i < 3; i++) offBoard.Players[0].Hand.Add(InHand(mains[i]));
                offBoard.Players[0].Monsters[1] = Up(normal);
                var offSet = Acting(new CardRef(mains[0].Code, 0, Location.Hand, 0), new CardRef(normal.Code, 0, Location.MZone, 1));
                int Tags() => FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Count(t => t.name == "Act" && t.gameObject.activeInHierarchy);
                BoardDisplay.Override = On(tags: false);
                FxSettings.PlayableTabsOverride = null;
                bool rewired = !FxSettings.PlayableTabs; // part A's PlayableTabs => PlayableTabsOverride ?? BoardDisplay.ActionTags
                if (!rewired) FxSettings.PlayableTabsOverride = false;
                yield return Show(offBoard, offSet);
                int off = Tags();
                BoardDisplay.Override = On(tags: true);
                FxSettings.PlayableTabsOverride = false; // what -noplaytabs sets
                yield return Show(offBoard, offSet);
                int noPlayTabs = Tags();
                FxSettings.PlayableTabsOverride = true;
                yield return Show(offBoard, offSet);
                int on = Tags();
                CardView.PlainFaces = false;
                Report($"S3-4 action tags: \"CAN PLAY\" and \"TARGET\" on hand, field (both seats, both positions) and pile cards at 3 sizes, gold / white with #0E121B words, one line, upright, in place, a pile's {captionGap:0.0} units or more above its caption (Clear's too); "
                       + $"off {off} tags{(rewired ? "" : " (the saved key still decides PlayableTabs: part A's rewiring not in this build)")}, -noplaytabs {noPlayTabs}, on {on}"
                       + (problems.Count > 0 ? $": {problems.Count} problems: {string.Join("; ", problems.Take(8))}" : ""),
                    problems.Count == 0 && off == 0 && noPlayTabs == 0 && on >= 2);
            }

            // ==== S3-4b: a big hand: no playable card's tag covers the next one's; the full word wherever it fits ===============
            {
                var problems = new List<string>();
                var notes = new List<string>();
                FxSettings.PlayableTabsOverride = true;
                CardView.PlainFaces = true;
                BoardDisplay.Override = BoardDisplay.Switches.Clear;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (var word in new[] { "CAN PLAY", "TARGET" })
                    {
                        float full = 0; // the full word's tag, measured on a hand of 5
                        foreach (int n in new[] { 5, 10, 12, 13, 16, 18 })
                        {
                            var b = Staged();
                            for (int i = 0; i < n; i++)
                            {
                                var c = mains[i % mains.Count];
                                b.Players[0].Hand.Add(new FieldCard { Code = c.Code, Position = Position.FaceUpAttack, Type = c.Type, Level = c.Level & 0xff, Attack = c.Attack, Defense = c.Defense, IsPublic = true });
                            }
                            var set = word == "TARGET" ? new ChoiceSet { Title = "", Prompt = new SelectCardPrompt { Min = 1, Max = 1 } } : new ChoiceSet { Title = "", Prompt = new IdlePrompt() };
                            for (int i = 0; i < n; i++) set.Choices.Add(new Choice { Label = $"Card {i}", Verb = "Activate", Card = new CardRef(mains[i % mains.Count].Code, 0, Location.Hand, (uint)i) });
                            yield return Show(b, set);
                            string who = $"{w}x{h} {n} cards \"{word}\"";
                            var views = Enumerable.Range(0, n).Select(i => At(0, Location.Hand, i)).ToList();
                            if (views.Any(v => v == null || v.DebugActionTag.Length == 0)) { problems.Add($"{who}: a playable card without a tag"); continue; }
                            float unit = ((RectTransform)_view.PadRoot!).lossyScale.x;
                            var tags = views.Select(v => Box(v!.transform.Find("Act"))).ToList();
                            if (n == 5) full = ((RectTransform)views[0]!.transform.Find("Act")).rect.width;
                            float spacing = Mathf.Min(90 * 0.86f, 760f / n); // (BoardView's hand)
                            string want = full <= spacing ? word : word == "TARGET" ? "PICK" : "PLAY";
                            var words = views.Select(v => v!.DebugActionTag).Distinct().ToList();
                            if (words.Count != 1 || words[0] != want) problems.Add($"{who}: \"{string.Join("\", \"", words)}\" (want \"{want}\": the full tag is {full:0} wide, the cards {spacing:0.0} apart)");
                            int over = 0;
                            float most = 0;
                            for (int i = 0; i + 1 < n; i++)
                                if (Hits(tags[i], tags[i + 1])) { over++; most = Mathf.Max(most, (tags[i].xMax - tags[i + 1].xMin) / unit); }
                            if (over > 0) problems.Add($"{who}: {over} tags under the next one's (up to {most:0} units)");
                            notes.Add($"{who}: {words[0]}, tags {((RectTransform)views[0]!.transform.Find("Act")).rect.width:0} wide, cards {spacing:0.0} apart, {over} covered");
                            if (n >= 13) yield return Shot($"s3-hand{n}-{(word == "TARGET" ? "target" : "play")}-{w}x{h}");
                        }
                    }
                }
                CardView.PlainFaces = false;
                Debug.Log($"board check: note S3-4b {string.Join("; ", notes)}");
                Report($"S3-4b a hand of 5 to 18 playable cards at 2 sizes: every tag clear of the next card's, the full word where it fits, PLAY or PICK where it doesn't"
                       + (problems.Count > 0 ? $": {problems.Count} problems: {string.Join("; ", problems.Take(8))}" : ""), problems.Count == 0);
            }

            // ==== S3-6: set card labels: yours only, inside the card, clear of "set this turn"; off: today's Peek ================
            {
                var problems = new List<string>();
                FxSettings.PlayableTabsOverride = false;
                var setMonster = mains[3];
                // A Spell whose name has a word too wide for the plate at 14: it breaks, it doesn't shrink.
                var wideSpell = pack.All.Where(c => Any(c) && (c.Type & CardType.Spell) != 0).OrderByDescending(c => c.Name.Split(' ').Max(x => x.Length)).ThenBy(c => c.Code).First();
                // A name cut right after a hyphen the label added: "Someword" / "Recom-" / "bination", drawn "Someword" / "Recom…".
                // Found with the label's own word breaker: its first word fills a line, and its second breaks early enough that
                // "Recom-…" would fit (at the plate's width and a little under, for canvas rounding).
                CardInfo? cutName = null;
                string cutPiece = "?";
                {
                    var scratch = Ui.Text(Ui.Rect("S3CutProbe", _view.PadRoot!), "", 14, Color.white);
                    scratch.font = Typography.Font(Face.Condensed);
                    float Wide(string x) => CardView.TextWidth(scratch, x, 14);
                    string Piece(string name, float width)
                    {
                        scratch.text = name;
                        CardView.FitWords(scratch, width, 14, 14);
                        var first = scratch.text.Split('\n')[0].Split(' ');
                        return first.Length == 2 && scratch.text.Contains('\n') && first[1].EndsWith("-") ? first[1] : "";
                    }
                    foreach (var c in pack.All.Where(c => Any(c) && (c.Type & (CardType.Spell | CardType.Trap)) != 0 && !c.Name.Contains('-') && c.Name.Contains(' ')).OrderBy(c => c.Code))
                    {
                        string piece = Piece(c.Name, 72), one = c.Name.Split(' ')[0];
                        if (piece.Length == 0 || piece != Piece(c.Name, 66) || Wide(one) > 64 || Wide(one + " " + piece) < 80 || Wide(piece + "…") > 62) continue;
                        (cutName, cutPiece) = (c, piece.TrimEnd('-'));
                        break;
                    }
                    Destroy(scratch.gameObject);
                }
                cutName ??= wideSpell; // (none found: the row says so below)
                BoardState SetBoard()
                {
                    var b = Staged();
                    for (int p = 0; p < 2; p++)
                    {
                        b.Players[p].SpellTraps[0] = Down(spell);
                        b.Players[p].SpellTraps[1] = Down(trap, setThisTurn: true);
                        b.Players[p].SpellTraps[2] = Down(longTrap);
                        b.Players[p].SpellTraps[3] = Down(wideSpell);
                        b.Players[p].SpellTraps[4] = Down(cutName);
                        b.Players[p].Monsters[1] = Down(setMonster);
                    }
                    return b;
                }
                var cases = new[] { (Location.SZone, 0, "Spell", spell), (Location.SZone, 1, "Trap", trap), (Location.SZone, 2, "Trap", longTrap), (Location.SZone, 3, "Spell", wideSpell),
                    (Location.SZone, 4, (cutName.Type & CardType.Trap) != 0 ? "Trap" : "Spell", cutName), (Location.MZone, 1, "Monster", setMonster) };
                float worst = 21; // the worst contrast of a kind's colour on its plate
                string? LabelProblem(CardView? v, string who, string kind, CardInfo info, bool sideways)
                {
                    if (v == null) return $"{who}: no card";
                    if (v.DebugSetLabel is not { } label) return $"{who}: no label";
                    var list = new List<string>();
                    var parts = label.text.Split('\n');
                    if (parts[0] != kind) list.Add($"kind \"{parts[0]}\" (want {kind})");
                    string name = string.Join("", parts.Skip(1)).Replace("-", "").Replace(" ", "");
                    string full = info.Name.Replace("-", "").Replace(" ", "");
                    if (!(name == full || name.EndsWith("…") && full.StartsWith(name.TrimEnd('…')))) list.Add($"name \"{string.Join("/", parts.Skip(1))}\" (want \"{info.Name}\")");
                    float unit = v.transform.lossyScale.x;
                    var card = Box(v.transform);
                    if (!Inside(label.screen, card, 1)) list.Add($"rect {Fmt(label.screen)} outside the card {Fmt(card)}");
                    if (v.transform.Find("SetThisTurn") is Transform stt && Hits(label.screen, Box(stt))) list.Add($"covers \"set this turn\" {Fmt(Box(stt))}");
                    // Kind and name at 14 exactly, at every size (JAK-142), the name on one or two lines.
                    if (v.DebugSetLabelLook is not { } look) list.Add("no label look");
                    else
                    {
                        if (label.fontSize != 14 || look.kindSize != 14 || 14 * unit < 9.3f) list.Add($"kind at {look.kindSize}, name at {label.fontSize} ({label.fontSize * unit:0.0} px; want 14, 9.3 px or more)");
                        if (look.nameLines > (sideways ? 1 : 2)) list.Add($"the name on {look.nameLines} lines");
                        if (look.widest <= 0 || look.widest > look.plateWidth) list.Add($"a line {look.widest:0.0} wide on a plate of {look.plateWidth:0.0}");
                        if (label.text.EndsWith("-…") || label.text.EndsWith(" …")) list.Add($"cut to \"{string.Join("/", parts.Skip(1))}\"");
                        if (info == cutName && !(parts.Length == 3 && parts[2] == cutPiece + "…")) list.Add($"\"{string.Join("/", parts.Skip(1))}\" isn't cut at its hyphen (want \"{cutPiece}…\")");
                        // Over a white card back, the worst any back can be.
                        float ratio = Contrast(look.kind, YgoCampaign.Game.Contrast.Over(look.plate, Color.white));
                        worst = Mathf.Min(worst, ratio);
                        if (ratio < 4.5f) list.Add($"the kind's colour {ratio:0.0}:1 on its plate over a white back");
                    }
                    var plate = v.transform.Find("SetLabel");
                    if (plate == null || Tilt(plate) > 0.5f) list.Add("not upright");
                    if (sideways)
                    {
                        Vector2 lo = (label.screen.min - card.center) / unit, hi = (label.screen.max - card.center) / unit;
                        if (Mathf.Abs(lo.x + 57) > 1.5f || Mathf.Abs(hi.x - 57) > 1.5f || Mathf.Abs(lo.y + 40) > 1.5f || Mathf.Abs(hi.y + 0.4f) > 1.5f)
                            list.Add($"at ({lo.x:0.0},{lo.y:0.0})-({hi.x:0.0},{hi.y:0.0}) (want (-57,-40)-(57,-0.4))");
                    }
                    else if (label.screen.yMin > card.center.y) list.Add("not at the card's screen bottom");
                    if (v.transform.Find("Face/Peek") != null) list.Add("today's Peek tag drawn too");
                    return list.Count > 0 ? $"{who}: {string.Join(", ", list)}" : null;
                }
                int labelled = 0, hiddenChecked = 0;
                // (1920x1022: a 1080p screen with a menu bar. Letters are drawn a little wide there, and a name took a third line.)
                foreach (var (w, h) in sizes.Append((1920, 1022)))
                {
                    yield return Resize(w, h);
                    BoardDisplay.Override = On(labels: true);
                    // Playing seat 0: yours labelled, theirs never (DebugSetLabel null).
                    _view.HiddenSeat = 1;
                    Mats(h == 800 ? darkMat : brightMat);
                    yield return Show(SetBoard());
                    foreach (var (loc, seq, kind, info) in cases)
                    {
                        if (LabelProblem(At(0, loc, seq), $"{w}x{h} your {kind} {seq}", kind, info, loc == Location.MZone) is string s) problems.Add(s); else labelled++;
                        var theirs = At(1, loc, seq);
                        hiddenChecked++;
                        if (theirs == null) problems.Add($"{w}x{h} their {kind} {seq}: no card");
                        else if (theirs.DebugSetLabel != null || theirs.transform.Find("SetLabel") != null) problems.Add($"{w}x{h} their {kind} {seq}: LABELLED \"{theirs.DebugSetLabel?.text}\" (a card you may not see)");
                    }
                    yield return Shot($"s3-setlabels-{w}x{h}{(h == 800 ? "-dark" : "")}");
                    // Watching with seat 0 hidden: seat 0's carry none; seat 1's (turned) carry theirs, upright at the screen bottom.
                    _view.HiddenSeat = 0;
                    yield return Show(SetBoard());
                    foreach (var (loc, seq, kind, info) in cases)
                    {
                        var hidden = At(0, loc, seq);
                        hiddenChecked++;
                        if (hidden == null) problems.Add($"{w}x{h} hidden seat's {kind} {seq}: no card");
                        else if (hidden.DebugSetLabel != null || hidden.transform.Find("SetLabel") != null) problems.Add($"{w}x{h} hidden seat's {kind} {seq}: LABELLED");
                        if (LabelProblem(At(1, loc, seq), $"{w}x{h} watched seat 1's {kind} {seq}", kind, info, loc == Location.MZone) is string s) problems.Add(s); else labelled++;
                    }
                    _view.HiddenSeat = 1;
                    // Off: today's Peek tag, with its rect and size; no label.
                    BoardDisplay.Override = BoardDisplay.Switches.Classic;
                    yield return Show(SetBoard());
                    foreach (var (loc, seq, kind, info) in cases)
                    {
                        var v = At(0, loc, seq);
                        string who = $"{w}x{h} off, your {kind} {seq}";
                        if (v == null) { problems.Add($"{who}: no card"); continue; }
                        if (v.DebugSetLabel != null || v.transform.Find("SetLabel") != null) problems.Add($"{who}: a label with the switch off");
                        var peek = v.transform.Find("Face/Peek") as RectTransform;
                        var words = peek != null ? peek.GetComponentInChildren<Text>() : null;
                        bool stt = seq == 1 && loc == Location.SZone;
                        if (peek == null || words == null) { problems.Add($"{who}: no Peek tag"); continue; }
                        float y0 = stt ? 0.2f : 0, y1 = stt ? 0.44f : 0.24f;
                        if (peek.anchorMin != new Vector2(0, y0) || peek.anchorMax != new Vector2(1, y1)) problems.Add($"{who}: Peek at {peek.anchorMin}-{peek.anchorMax} (want 0..{y1})");
                        var fit = words.GetComponent<CardText>();
                        if (fit == null || fit.Max != 10 || !fit.Cut || words.text.Length == 0) problems.Add($"{who}: Peek words size {fit?.Max}, cut {fit?.Cut}");
                        if (!Near3(words.color, new Color(1f, 0.9f, 0.6f))) problems.Add($"{who}: Peek colour #{ColorUtility.ToHtmlStringRGB(words.color)}");
                    }
                }
                _view.HiddenSeat = 1;
                Report($"S3-6 set card labels: {labelled} labelled (your Spell, Trap set this turn, a long-named Trap, a Spell with a word too wide, a name cut in a hyphened word, a sideways monster; a watched seat's turned ones) at 4 sizes, "
                       + $"kind and name at 14, no line wider than its plate, the kind's colour {worst:0.0}:1 or more on the plate over a white back, "
                       + $"{hiddenChecked} cards you may not see carry none; off, today's Peek (0..0.24, 10)"
                       + (problems.Count > 0 ? $": {problems.Count} problems: {string.Join("; ", problems.Take(8))}" : ""),
                    problems.Count == 0 && labelled == 48);
                static bool Near3(Color a, Color b) => Mathf.Abs(a.r - b.r) <= 0.01f && Mathf.Abs(a.g - b.g) <= 0.01f && Mathf.Abs(a.b - b.b) <= 0.01f;
            }
            BoardDisplay.Override = null;
            yield return Resize(1920, 1080);
            yield return null;
        }
    }
}

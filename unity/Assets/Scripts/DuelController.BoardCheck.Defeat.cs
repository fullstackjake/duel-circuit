using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Presentation;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s rows for the final blow (JAK-23, docs/dev/FINAL-BLOW-SPEC-2026-12-25.md, section 6), after the F rows, on
    /// staged boards of their own (the check's duel paused, no cards): FB-1 the layers, FB-2 the glass texture and its fallback,
    /// FB-3 a Bold lethal hit (the transient, then the still state), FB-4 hits that are not lethal and a defeat without a hit,
    /// FB-5 Reduced motion, FB-6 the resets, FB-7 both seats, FB-8 a tag partner, FB-9 no hurt art, the emblem and a poster,
    /// FB-10 the batch's hold, FB-11 no double fire, FB-12 the words over the glass, FB-13 the developer layout, FB-14 the
    /// allocations, FB-15 the seeded debris, FB-16 Gentle, and the shots for the design comparison. A row whose name ends in a
    /// letter is one part of the spec's row (the parts that need stage 2's transient are reported apart from the still state's).
    /// They put back the window, the layout, Reduced motion, Board display's override, the tempo, the LP roll time, the names,
    /// portraits, partners, title and poster on every exit path. Each `-boardmutant` below breaks the rows named with it.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>FB-14's coarse bound in a player (heap growth over one Bold transient from the frame after contact).</summary>
        private const long FB14Bound = 1536L * 1024; // clean 752-768 KB, fballoc 2764-4832 KB (with collections): NOTES, 05:2x

        /// <summary>The final blow's `-boardmutant` names and the rows each must fail.</summary>
        private static readonly (string name, string rows)[] BoardDefeatMutantNames =
        {
            ("fbabove", "FB-1"), ("fbinportrait", "FB-1"), ("fbraycast", "FB-2"), ("fbnotag", "FB-3b"), ("fbanyhit", "FB-4"), ("fbcost", "FB-4"),
            ("fbcalm", "FB-5"), ("fbkeep", "FB-6, FB-11c"), ("fbfirstseat", "FB-7b"), ("fbpartner", "FB-8"), ("fbposter", "FB-9"), ("fbtitlescale", "FB-9b"), ("fbhold", "FB-10a"),
            ("fbdouble", "FB-11b"), ("fbnopending", "FB-11d"), ("fbnofinally", "FB-11e"), ("fbtagout", "FB-12"), ("fbfloor", "FB-13a"), ("fballoc", "FB-14"),
            ("fbrandom", "FB-15"), ("fbgentlebold", "FB-16b"),
            ("fbnoclip", "FB-13b"), ("fbgentlefar", "FB-16b"), ("fbnosettle", "FB-6"), ("fbnolpreset", "FB-6"),
        };

        /// <summary>What the FB rows hear while they run (the hook and BoardFx's Started), and what they must free on exit.</summary>
        private sealed class DefeatCheckState
        {
            public readonly List<(int seat, float at, int frame)> Contacts = new List<(int, float, int)>();
            public readonly List<(string kind, float at)> Started = new List<(string, float)>();
            public readonly List<string> Errors = new List<string>();
            public bool WatchErrors;
            public readonly List<UnityEngine.Object> Owned = new List<UnityEngine.Object>();
            public ProfilerRecorder Recorder;
            public bool RecorderOn;
        }

        /// <summary>Graphic.OnPopulateMesh, for reading what a chip layer draws (the check's own vertex helper, nothing changed).</summary>
        private static readonly MethodInfo? PopulateMeshMethod =
            typeof(Graphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);

        /// <summary>JAK-98's lethal batch (HIT-EFFECTS-SPEC 3.6), this file's own copy: 0.25 x s + H x s + 0.30 x T, with
        /// H = 1.0 + (Max - 1.0) x K, K = 0.6 x W(a) + 0.4 x clamp01((turn - 2) / 18), W(a) = sqrt(clamp01((a - 100) / 3900)), Max 1.8
        /// Bold, 1.6 Gentle and Reduced, s = max(T, 0.43).</summary>
        private static float FbLethalBatch(int damage, int turn, bool bold, float tempo)
        {
            float w = Mathf.Sqrt(Mathf.Clamp01((damage - 100) / 3900f));
            float k = 0.6f * w + 0.4f * Mathf.Clamp01((turn - 2) / 18f);
            float h = 1 + ((bold ? 1.8f : 1.6f) - 1) * k, s = Mathf.Max(tempo, 0.43f);
            return 0.25f * s + h * s + 0.30f * tempo;
        }

        private IEnumerator BoardDefeatRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo, roll0 = _view.LifePointRollTime;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            var override0 = BoardDisplay.Override;
            var (names0, decks0) = _view.DebugNames;
            var namesBefore = (string[])names0.Clone();
            var decksBefore = (string[])decks0.Clone();
            var portraits0 = new[] { _view.PortraitId(0), _view.PortraitId(1) };
            var partners0 = new[] { _view.DebugPartner(0), _view.DebugPartner(1) };
            var title0 = _view.YourTitle;
            var poster0 = _view.YourPoster;
            var state = new DefeatCheckState();
            Action<int> landed = seat => state.Contacts.Add((seat, Time.unscaledTime, Time.frameCount));
            Action<string> started = kind => { if (kind == "finalblow" || kind == "defeat") state.Started.Add((kind, Time.unscaledTime)); };
            Application.LogCallback logged = (message, stack, type) =>
            {
                if (state.WatchErrors && type is LogType.Error or LogType.Exception or LogType.Assert) state.Errors.Add(message);
            };
            _view.FinalBlowLanded += landed;
            _view.Fx.Started += started;
            Application.logMessageReceived += logged;
            _paused = true;
            var rows = Stage1Flat(BoardDefeatBody(folder, report, state));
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
                    report($"FB rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows' exceptions are caught above).
            _view.FinalBlowLanded -= landed;
            _view.Fx.Started -= started;
            Application.logMessageReceived -= logged;
            if (state.RecorderOn) state.Recorder.Dispose();
            foreach (var o in state.Owned) if (o != null) Destroy(o);
            BoardView.DebugRollAtRender = false;
            _view.Fx.Clear();
            _view.Fx.Tempo = tempo0;
            _view.LifePointRollTime = roll0;
            FxSettings.ReducedMotionOverride = reduced0;
            BoardDisplay.Override = override0;
            _view.ApplyBoardDisplay();
            _view.DebugFramesMissing(false);
            _view.YourTitle = title0;
            _view.YourPoster = poster0;
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            _view.Dialogs.SetHidden(hidden0);
            for (int p = 0; p < 2; p++)
            {
                _view.SetPlayerName(p, namesBefore[p], decksBefore[p]);
                _view.SetPartner(p, partners0[p].id.Length > 0 ? partners0[p].id : null, partners0[p].name);
                _view.SetPortrait(p, portraits0[p]);
            }
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.Render(_board);
            _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"FB rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0})", Screen.width == width0 && Screen.height == height0);
        }

        private IEnumerator BoardDefeatBody(string folder, Action<string, bool> Report, DefeatCheckState st)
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
            IEnumerator Until(Func<bool> done, float timeout)
            {
                var until = Time.unscaledTime + timeout;
                while (!done() && Time.unscaledTime < until) yield return null;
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
            // The screen as drawn this frame, handed to `use` and freed after.
            IEnumerator Grab(Action<Texture2D> use)
            {
                yield return new WaitForEndOfFrame();
                var cap = ScreenCapture.CaptureScreenshotAsTexture();
                try { use(cap); }
                finally { Destroy(cap); }
            }

            var fx = _view.Fx;
            const ushort Main1 = Ygo.Engine.Phase.Main1, Battle = Ygo.Engine.Phase.BattleStart;
            var bold = BoardDisplay.Switches.Classic;
            var gentle = BoardDisplay.Switches.Classic;
            gentle.GentleHits = true;
            void Display(BoardDisplay.Switches s)
            {
                BoardDisplay.Override = s;
                _view.ApplyBoardDisplay();
            }
            // The game's roll time at a tempo (DuelController.UpdateControls): the check's own 0.151 s would not be the game's.
            void SetTempo(float t)
            {
                fx.Tempo = t;
                _view.LifePointRollTime = 0.7f * t;
            }
            IEnumerator Begin(int turnPlayer, int lp0, int lp1)
            {
                fx.Clear();
                _view.ClearCallouts();
                _view.HideAttackArrow();
                _view.Render(StageBoard(4, turnPlayer, Main1, lp0, lp1));
                _view.DebugResetLp(lp0, lp1);
                yield return null;
                yield return null;
            }
            // A lethal hit on `seat` (the other seat's turn, in battle): the redraw at 0, then its batch (contact is at once:
            // the first event's delay is 0).
            void Strike(int seat, int amount)
            {
                _view.Render(StageBoard(4, 1 - seat, Battle, seat == 0 ? 0 : 8000, seat == 1 ? 0 : 8000,
                    why0: seat == 0 ? LpChange.Battle : LpChange.None, why1: seat == 1 ? LpChange.Battle : LpChange.None), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, seat, amount) });
            }
            IEnumerator StageLethal(int seat, int lpBefore = 2400)
            {
                yield return Begin(1 - seat, seat == 0 ? lpBefore : 8000, seat == 1 ? lpBefore : 8000);
                Strike(seat, lpBefore);
            }
            void LineUp()
            {
                _view.SetPartner(0, null);
                _view.SetPartner(1, null);
                _view.YourTitle = null;
                _view.SetPlayerName(0, "Ryo", "Classic");
                _view.SetPortrait(0, "rookie-ryo");
                _view.SetPlayerName(1, "Vera", "Warriors");
                _view.SetPortrait(1, "vera");
            }
            DefeatDebug D(int p) => _view.DebugDefeat(p);
            RectTransform? Plate(int p) => _view.DebugPanelWords(p).FirstOrDefault(t => t.name == "LP")?.transform.parent as RectTransform;
            Transform? Part(int p, string path) => Plate(p)?.Find(path);
            RawImage? GlassImage(int p) => Part(p, "Glass")?.GetComponent<RawImage>();
            int ShownLp(int p)
            {
                var t = Part(p, "LP")?.GetComponent<Text>();
                return t != null && int.TryParse(Regex.Replace(t.text, "<[^>]+>", "").Trim(), out var v) ? v : -1;
            }
            int ContactsSince(int from, int seat) => st.Contacts.Skip(from).Count(c => c.seat == seat);
            float ContactAt(int from, int seat) => st.Contacts.Skip(from).Where(c => c.seat == seat).Select(c => c.at).DefaultIfEmpty(-1).First();
            int StartedSince(int from, string kind) => st.Started.Skip(from).Count(s => s.kind == kind);
            bool Shown(Transform? t) => t != null && t.gameObject.activeInHierarchy;
            // Every graphic under `root` drawn with its levels at `sat` (within a step); the ones that aren't, named.
            List<string> LevelsOff(Transform? root, float sat, string where, bool activeOnly = true)
            {
                var off = new List<string>();
                if (root == null) { off.Add($"{where}: not found"); return off; }
                foreach (var g in root.GetComponentsInChildren<Graphic>(!activeOnly))
                {
                    if (activeOnly && !g.isActiveAndEnabled) continue;
                    var level = g.GetComponent<UiSaturationLevel>();
                    if (level == null) { off.Add($"{where} {g.name}: no levels"); continue; }
                    var (s, _) = level.Levels;
                    if (Mathf.Abs(s - sat) > 0.02f) off.Add($"{where} {g.name}: saturation {s:0.00}");
                }
                return off;
            }
            List<string> AllLevelsNotOne(Transform? root, string where)
            {
                var off = new List<string>();
                if (root == null) return off;
                foreach (var level in root.GetComponentsInChildren<UiSaturationLevel>(true))
                {
                    var (s, b) = level.Levels;
                    if (Mathf.Abs(s - 1) > 0.02f || Mathf.Abs(b - 1) > 0.02f) off.Add($"{where} {level.name} ({s:0.00}, {b:0.00})");
                }
                return off;
            }
            // The design's PNGs from disk (the same folders DuelFrames reads), readable, for the sample masks.
            Texture2D? FromDisk(string name)
            {
                foreach (var dir in new[] { Path.Combine(Application.streamingAssetsPath, "duel-frames"), Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "art", "duel-frames")) })
                {
                    var path = Path.Combine(dir, name + ".png");
                    if (!File.Exists(path)) continue;
                    var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(t, File.ReadAllBytes(path))) { st.Owned.Add(t); return t; }
                    Destroy(t);
                }
                return null;
            }
            var rearArt = new[] { FromDisk("blue-rear"), FromDisk("red-rear") };
            var glassArt = FromDisk(DuelFrames.GlassName);
            // A PNG's alpha at a plate point (plate units, top-left; the PNG is the plate's 400 x 400 at twice the size).
            float Alpha(Texture2D? t, float x, float y) => t == null ? 0
                : t.GetPixel(Mathf.Clamp((int)(x / 400f * t.width), 0, t.width - 1), Mathf.Clamp((int)((1 - y / 400f) * t.height), 0, t.height - 1)).a;
            // The face (F-9's box; the opponent's portrait is mirrored about the plate), off the glass's cracks.
            List<Vector2> FacePoints(int seat)
            {
                var list = new List<Vector2>();
                for (float x = 135; x <= 210; x += 2.5f)
                    for (float y = 40; y <= 140; y += 2.5f)
                    {
                        float px = seat == 1 ? 400 - x : x;
                        if (Alpha(glassArt, px, y) <= 0.1f) list.Add(new Vector2(px, y));
                    }
                return list;
            }
            // The rear frame's rim: where the frame is opaque and the glass clear.
            List<Vector2> RimPoints(int seat)
            {
                var list = new List<Vector2>();
                for (float x = 2; x <= 398; x += 3)
                    for (float y = 2; y <= 398; y += 3)
                        if (Alpha(rearArt[seat], x, y) >= 0.8f && Alpha(glassArt, x, y) <= 0.1f) list.Add(new Vector2(x, y));
                return list;
            }
            List<Vector2> BoxPoints(float x0, float x1, float y0, float y1, bool mask = true)
            {
                var list = new List<Vector2>();
                for (float x = x0; x <= x1; x += 2.5f)
                    for (float y = y0; y <= y1; y += 2.5f)
                        if (!mask || Alpha(glassArt, x, y) <= 0.1f) list.Add(new Vector2(x, y));
                return list;
            }
            // The partner badge at (328, 178): its face (radius 32) and its accent ring (32 to 35).
            List<Vector2> BadgeFace(bool mask)
            {
                var list = new List<Vector2>();
                for (float x = -26; x <= 26; x += 2)
                    for (float y = -26; y <= 26; y += 2)
                        if (x * x + y * y <= 26 * 26 && (!mask || Alpha(glassArt, 328 + x, 178 + y) <= 0.1f)) list.Add(new Vector2(328 + x, 178 + y));
                return list;
            }
            List<Vector2> BadgeRing(bool mask)
            {
                var list = new List<Vector2>();
                for (int i = 0; i < 120; i++)
                {
                    float a = i * Mathf.PI * 2 / 120;
                    var v = new Vector2(328 + 33.5f * Mathf.Cos(a), 178 + 33.5f * Mathf.Sin(a));
                    if (!mask || Alpha(glassArt, v.x, v.y) <= 0.1f) list.Add(v);
                }
                return list;
            }
            List<UIVertex> Vertices(Graphic g)
            {
                var list = new List<UIVertex>();
                if (PopulateMeshMethod == null) return list;
                using (var vh = new VertexHelper())
                {
                    PopulateMeshMethod.Invoke(g, new object[] { vh });
                    vh.GetUIVertexStream(list);
                }
                return list;
            }
            List<GlassChips> ChipLayers(int p)
            {
                var list = new List<GlassChips>();
                foreach (var root in new[] { "GlassChipsBack", "ShatterClip" })
                    if (Part(p, root) is Transform t) list.AddRange(t.GetComponentsInChildren<GlassChips>(true));
                return list;
            }
            // FNV-1a over the chip layers' vertex positions (plate units, 0.01) as drawn at `t` design seconds.
            (uint hash, int vertices) ChipHash(int p, float t)
            {
                uint h = 2166136261;
                int n = 0;
                foreach (var layer in ChipLayers(p))
                {
                    if (layer.Which == GlassChips.Layer.Sparks) continue;
                    float t0 = layer.T;
                    layer.T = t;
                    var verts = Vertices(layer);
                    layer.T = t0;
                    foreach (var v in verts)
                    {
                        foreach (var c in new[] { Mathf.RoundToInt(v.position.x * 100), Mathf.RoundToInt(v.position.y * 100) })
                            for (int b = 0; b < 4; b++) { h ^= (uint)((c >> (8 * b)) & 0xff); h *= 16777619; }
                        n++;
                    }
                }
                return (h, n);
            }
            float FontSizeDrawn(Text t)
            {
                float rel = t.canvas != null && t.canvas.rootCanvas.transform.lossyScale.y > 0 ? t.rectTransform.lossyScale.y / t.canvas.rootCanvas.transform.lossyScale.y : 1;
                var gen = t.cachedTextGenerator;
                return (t.resizeTextForBestFit && gen.fontSizeUsedForBestFit > 0 ? gen.fontSizeUsedForBestFit / Mathf.Max(0.0001f, t.pixelsPerUnit) : t.fontSize) * rel;
            }
            Text? DefeatWord(int p) => _view.DebugPanelWords(p).FirstOrDefault(t => t.name == "Defeated" || t.text == "DEFEATED");
            string Sat((float median, float mean, int n) s) => $"median {s.median:0.000}, mean {s.mean:0.000} of {s.n}";

            _view.Dialogs.SetHidden(true);
            SetTempo(1);
            FxSettings.ReducedMotionOverride = false;
            Display(bold);
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: FB rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            if (glassArt == null || rearArt[0] == null || rearArt[1] == null) Debug.Log("board check: note FB rows could not load the frame PNGs from disk (no sample masks)");
            yield return UseLayout(false);
            yield return Resize(1920, 1080);
            LineUp();
            yield return Begin(1, 8000, 8000);

            // ==== FB-1: the new layers, once each, in their places; the glass survives SetPortrait =====================================
            {
                var problems = new List<string>();
                string seen = "";
                for (int p = 0; p < 2; p++)
                {
                    var layers = _view.DebugPlateLayers(p);
                    foreach (var n in new[] { "Glass", "ShatterClip", "ShatterLight", "GlassChipsBack", "DefeatTag", "DefeatSeam" })
                    {
                        int c = layers.Count(l => l == n);
                        if (c != 1) problems.Add($"plate {p}: {c} {n}");
                    }
                    var chains = new[]
                    {
                        new[] { "GlassChipsBack", "FrameRear" }, new[] { "FrameFront", "LowGlow", "ShatterLight", "Glass", "ShatterClip", "Name" },
                        new[] { "Change", "DefeatTag" }, new[] { "Segment7", "DefeatSeam", "Deck" },
                    };
                    foreach (var chain in chains)
                        for (int i = 1; i < chain.Length; i++)
                        {
                            int a = layers.IndexOf(chain[i - 1]), b = layers.IndexOf(chain[i]);
                            if (a < 0 || b < 0 || a >= b) problems.Add($"plate {p}: {chain[i - 1]} ({a}) not before {chain[i]} ({b})");
                        }
                    if (layers.Contains("Crack")) problems.Add($"plate {p}: a Crack child");
                    // The 161 light and the seam flare under the cracks (fracture.js draws them before paneCracks): in ShatterLight,
                    // none of them in ShatterClip (over the glass).
                    foreach (var n in new[] { "Light", "SeamHalo", "SeamStar" })
                    {
                        if (Part(p, "ShatterLight") is not Transform under || !under.GetComponentsInChildren<Transform>(true).Any(t => t.name == n)) problems.Add($"plate {p}: no {n} in ShatterLight");
                        if (Part(p, "ShatterClip") is Transform clipT && clipT.GetComponentsInChildren<Transform>(true).Any(t => t.name == n)) problems.Add($"plate {p}: {n} in ShatterClip (over the cracks)");
                    }
                    var glassT = Part(p, "Glass");
                    if (Plate(p) is RectTransform plate)
                        foreach (var t in plate.GetComponentsInChildren<Transform>(true))
                            if (t.name == "Crack" && (glassT == null || !t.IsChildOf(glassT))) problems.Add($"plate {p}: a Crack at {t.parent?.name}/Crack (outside Glass)");
                    if (p == 0) seen = string.Join(" < ", layers.Where(l => !l.StartsWith("PortraitClip/") && !l.StartsWith("Segment") || l == "Segment7"));
                }
                // SetPortrait (a character, then "you") clears the portrait's container; the glass is the plate's and stays.
                var glass = GlassImage(0);
                int id = glass != null ? glass.GetInstanceID() : 0;
                _view.SetPortrait(0, "rookie-ryo");
                yield return null;
                _view.SetPortrait(0, "you");
                yield return null;
                yield return null;
                var after = GlassImage(0);
                if (glass == null) problems.Add("plate 0: no Glass to follow");
                else if (after == null || after.GetInstanceID() != id) problems.Add($"plate 0: the Glass after SetPortrait is {(after == null ? "gone" : $"another ({after.GetInstanceID()}, was {id})")}");
                if (Part(0, "PortraitClip/Portrait") is Transform container)
                    foreach (var t in container.GetComponentsInChildren<Transform>(true))
                        if (t.name is "Glass" or "ShatterClip" or "GlassChipsBack" or "GlassChips" or "GlassDust" or "Shock" or "Fallback")
                            problems.Add($"plate 0: {t.name} inside the portrait's container");
                _view.SetPortrait(0, "rookie-ryo");
                Report($"FB-1 the glass layers once each, in order ({seen})" + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0);
            }

            // ==== FB-2: the broken glass's texture at its full size, drawn on the whole plate; its fallback when the PNG is missing ====
            {
                var problems = new List<string>();
                var seen = new List<string>();
                yield return Begin(1, 0, 0); // both plates at 0: the still state at once
                yield return null;
                for (int p = 0; p < 2; p++)
                {
                    var d = D(p);
                    var g = GlassImage(p);
                    if (g == null) { problems.Add($"plate {p}: no Glass"); continue; }
                    var fallback = g.transform.Find("Fallback");
                    if (g.texture is not Texture2D t) { problems.Add($"plate {p}: Glass has no texture"); continue; }
                    seen.Add($"plate {p} {t.name} {t.width}x{t.height} {t.format} {t.filterMode}/{t.wrapMode} mips {t.mipmapCount}");
                    if (t.name != "duel frame " + DuelFrames.GlassName) problems.Add($"plate {p}: {t.name}");
                    if (t.width != DuelFrames.Size || t.height != DuelFrames.Size) problems.Add($"plate {p}: {t.width}x{t.height}");
                    if (t.filterMode != FilterMode.Bilinear || t.wrapMode != TextureWrapMode.Clamp) problems.Add($"plate {p}: {t.filterMode}/{t.wrapMode}");
                    if (t.mipmapCount < 2) problems.Add($"plate {p}: no mipmaps");
                    if (t.format != TextureFormat.ARGB32 && t.format != TextureFormat.RGBA32) problems.Add($"plate {p}: format {t.format} (no alpha?)");
                    var rt = g.rectTransform;
                    if (rt.sizeDelta != new Vector2(400, 400) || rt.anchoredPosition != Vector2.zero) problems.Add($"plate {p}: drawn {rt.sizeDelta} at {rt.anchoredPosition}");
                    if (Mathf.Abs(rt.localScale.x - 1) > 0.001f || Mathf.Abs(rt.localScale.y - 1) > 0.001f) problems.Add($"plate {p}: scale {rt.localScale}");
                    if (g.raycastTarget) problems.Add($"plate {p}: the glass takes the pointer");
                    if (Shown(fallback)) problems.Add($"plate {p}: Fallback on with the texture there");
                    if (!g.isActiveAndEnabled) problems.Add($"plate {p}: Glass not drawn at 0 LP");
                    if (!d.GlassShown || d.GlassFallback || !d.GlassPlain || d.GlassTexture != t)
                        problems.Add($"plate {p}: debug shown {d.GlassShown}, fallback {d.GlassFallback}, plain {d.GlassPlain}, texture {(d.GlassTexture == t ? "same" : d.GlassTexture?.name ?? "none")}");
                }
                _view.DebugFramesMissing(true);
                yield return null;
                yield return null;
                for (int p = 0; p < 2; p++)
                {
                    var g = GlassImage(p);
                    if (g == null) continue;
                    var fallback = g.transform.Find("Fallback");
                    if (!Shown(fallback) || !D(p).GlassFallback) problems.Add($"plate {p} without the PNG: Fallback {(Shown(fallback) ? "on" : "off")}, debug {D(p).GlassFallback}");
                    if (g.isActiveAndEnabled && g.texture == null && g.color.a > 0.01f) problems.Add($"plate {p} without the PNG: a white quad");
                }
                _view.DebugFramesMissing(false);
                yield return null;
                for (int p = 0; p < 2; p++)
                {
                    var g = GlassImage(p);
                    if (g != null && (g.texture == null || Shown(g.transform.Find("Fallback")))) problems.Add($"plate {p}: the PNG not back after DebugFramesMissing(false)");
                }
                Report($"FB-2 the broken glass at full size on the whole plate, its fallback when missing ({string.Join("; ", seen)})" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""),
                    problems.Count == 0 && seen.Count == 2);
            }

            // ==== FB-3: a Bold lethal hit on seat 0: the transient at 0.30 s, the still state at 2.5 s ====================================
            {
                yield return Begin(1, 8000, 8000);
                int c0 = _view.DebugDefeatContacts(0), n0 = st.Contacts.Count;
                yield return StageLethal(0);
                float contact = ContactAt(n0, 0);
                if (contact < 0) contact = Time.unscaledTime;
                yield return Until(() => Time.unscaledTime >= contact + 0.30f, 2);
                var a = D(0);
                var g = GlassImage(0);
                string shader = g != null && g.material != null && g.material.shader != null ? g.material.shader.name : "";
                Report($"FB-3a Bold, 0.30 s after contact: transient {a.Transient}, phase {a.Phase}, glass plain {a.GlassPlain}, its shader \"{shader}\", {a.DesignSeconds:0.00} design s",
                    a.Transient && a.Phase == DefeatPhase.Shattering && !a.GlassPlain && shader.Contains("UiGlassReveal"));
                yield return Until(() => Time.unscaledTime >= contact + 2.5f, 3);
                var b = D(0);
                (float median, float mean, int n) face = (1, 1, 0), rim = (1, 1, 0);
                var rimPoints = RimPoints(0);
                yield return Grab(cap => { face = ScreenSaturation(cap, 0, FacePoints(0)); rim = ScreenSaturation(cap, 0, rimPoints); });
                string chip = _view.ChangeChip(0);
                int contacts = _view.DebugDefeatContacts(0) - c0;
                Report($"FB-3b Bold, 2.5 s after contact: phase {b.Phase}, glass plain {b.GlassPlain}, transient {b.Transient}, tag alpha {b.TagAlpha:0.00}, chip \"{chip}\", face \"{b.FaceTexture}\", "
                       + $"face saturation on screen {Sat(face)}, rear rim {Sat(rim)}, contacts +{contacts} (hook +{ContactsSince(n0, 0)})" + (rimPoints.Count < 40 ? ": no sample points" : ""),
                    b.Phase == DefeatPhase.Still && b.GlassPlain && b.GlassShown && !b.Transient && b.TagAlpha > 0.99f && chip == "" && b.FaceTexture == "rookie-ryo_hurt"
                    && face.n >= 60 && face.median < 0.05f && rimPoints.Count >= 40 && rim.n >= 40 && rim.median < 0.08f && contacts == 1 && ContactsSince(n0, 0) == 1);
            }

            // ==== FB-4: a hit that leaves LP above 0, a cost to 0 and an LP set to 0: no contact, no transient; the still state at 0 ====
            {
                var problems = new List<string>();
                var notes = new List<string>();
                int n0 = st.Contacts.Count, c0 = _view.DebugDefeatContacts(0);
                // A hit to 5500.
                yield return Begin(1, 8000, 8000);
                _view.Render(StageBoard(4, 1, Battle, 5500, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2500) });
                int badFrames = 0;
                var badNote = "";
                for (var until = Time.unscaledTime + 2.0f; Time.unscaledTime < until;)
                {
                    var d = D(0);
                    if (d.Phase != DefeatPhase.None || d.GlassShown) { if (badFrames++ == 0) badNote = $"phase {d.Phase}, glass {d.GlassShown}"; }
                    yield return null;
                }
                string chip = _view.ChangeChip(0);
                notes.Add($"a hit to 5500: chip \"{chip}\", {badFrames} frames not None ({badNote})");
                if (badFrames > 0) problems.Add($"a hit to 5500: {badFrames} frames {badNote}");
                if (chip != "−2500") problems.Add($"a hit to 5500: chip \"{chip}\"");
                if (st.Contacts.Count != n0) problems.Add("a hit to 5500: a contact");
                // A cost to 0, then an LP set to 0 (no event at all).
                foreach (bool cost in new[] { true, false })
                {
                    string what = cost ? "a cost to 0" : "an LP set to 0";
                    int n1 = st.Contacts.Count;
                    yield return Begin(1, 1000, 8000);
                    _view.Render(StageBoard(4, 1, Main1, 0, 8000, why0: cost ? LpChange.Cost : LpChange.Effect), deferTurnDisplay: true);
                    if (cost) fx.Play(new[] { Hit(DuelEventKind.Cost, 0, 1000) });
                    bool transient = false;
                    int early = 0, firstStill = -1;
                    for (var until = Time.unscaledTime + 2.5f; Time.unscaledTime < until;)
                    {
                        var d = D(0);
                        transient |= d.Transient || d.Phase == DefeatPhase.Shattering || d.Phase == DefeatPhase.Pending;
                        if (d.Phase == DefeatPhase.Still)
                        {
                            if (firstStill < 0) firstStill = Time.frameCount;
                            if (ShownLp(0) != 0) early++;
                        }
                        yield return null;
                    }
                    var e = D(0);
                    notes.Add($"{what}: phase {e.Phase}, tag {e.TagAlpha:0.00}, glass {e.GlassShown}, transient seen {transient}, still before LP shown 0 on {early} frames");
                    if (st.Contacts.Count != n1) problems.Add($"{what}: a contact");
                    if (transient) problems.Add($"{what}: a transient (or Pending)");
                    if (e.Phase != DefeatPhase.Still || e.TagAlpha < 0.99f || !e.GlassShown) problems.Add($"{what}: phase {e.Phase}, tag {e.TagAlpha:0.00}, glass {e.GlassShown}");
                    if (early > 0) problems.Add($"{what}: Still while LP shown above 0 ({early} frames)");
                }
                if (_view.DebugDefeatContacts(0) != c0) problems.Add($"the hook's count moved by {_view.DebugDefeatContacts(0) - c0}");
                Report($"FB-4 no contact without a lethal hit: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== FB-5: Reduced motion: the still state at contact, nothing moves, the tag at the number's end at once ===================
            {
                FxSettings.ReducedMotionOverride = true;
                var problems = new List<string>();
                yield return Begin(1, 2400, 8000);
                yield return null;
                var home = _view.DebugPanelMotion(0);
                int n0 = st.Contacts.Count;
                Strike(0, 2400);
                float contact = ContactAt(n0, 0);
                int frames = 0, bigSeen = 0, goneFrame = -1, tagFrame = -1;
                float tagAt = -1;
                var counts = new Dictionary<string, int>();
                void Bad(string what) => counts[what] = counts.TryGetValue(what, out var c) ? c + 1 : 1;
                for (var until = Time.unscaledTime + 2.5f; Time.unscaledTime < until; frames++)
                {
                    var d = D(0);
                    var m = _view.DebugPanelMotion(0);
                    var big = _view.DebugLpNumbers(0).Where(x => x.kind == "big").ToList();
                    if (d.Transient) Bad("transient");
                    if (!d.GlassPlain || !d.GlassShown) Bad("glass not plain");
                    if (d.Phase != DefeatPhase.Still) Bad($"phase {d.Phase}");
                    if (ShownLp(0) != 0) Bad("LP shown not 0");
                    if (d.PlateOffset.magnitude > 0.01f || (m.plateAt - home.plateAt).magnitude > 0.01f) Bad("plate off home");
                    if ((m.faceAt - home.faceAt).magnitude > 0.01f || (m.faceScale - home.faceScale).magnitude > 0.001f) Bad("face off home");
                    foreach (var x in big) if (Mathf.Abs(x.scale - 1) > 0.001f) Bad("number scaled");
                    if (d.TagAlpha > 0.01f && d.TagAlpha < 0.99f) Bad("tag between 0 and 1");
                    if (big.Count > 0) { bigSeen++; if (d.TagAlpha > 0.01f) Bad("tag with the number"); }
                    else if (bigSeen > 0 && goneFrame < 0) goneFrame = frames;
                    if (d.TagAlpha > 0.99f && tagFrame < 0) { tagFrame = frames; tagAt = Time.unscaledTime - contact; }
                    yield return null;
                }
                foreach (var kv in counts) problems.Add($"{kv.Key} on {kv.Value} frames");
                if (contact < 0) problems.Add("no contact");
                if (bigSeen == 0) problems.Add("no damage number");
                if (tagFrame < 0) problems.Add("the tag never showed");
                else if (goneFrame < 0 || tagFrame > goneFrame + 1) problems.Add($"the tag at frame {tagFrame}, the number gone at frame {goneFrame}");
                FxSettings.ReducedMotionOverride = false;
                Report($"FB-5 Reduced motion: still at contact, nothing moves ({frames} frames; the number on {bigSeen}, gone at frame {goneFrame}; the tag at frame {tagFrame}, {tagAt:0.000} s after contact)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0 && frames > 20);
            }

            // ==== FB-6: resets: SetPlayers, a jump with the transient running (to 8000, to 0), DebugResetLp ===========================
            {
                var problems = new List<string>();
                var (namesNow, decksNow) = _view.DebugNames;
                var names = (string[])namesNow.Clone();
                var decks = (string[])decksNow.Clone();
                List<string> Off(string when, int p)
                {
                    var off = new List<string>();
                    var d = D(p);
                    if (d.Phase != DefeatPhase.None) off.Add($"{when}: phase {d.Phase}");
                    if (d.GlassShown || Shown(Part(p, "Glass"))) off.Add($"{when}: glass shown");
                    if (d.Transient) off.Add($"{when}: transient");
                    if (d.TagAlpha > 0.01f || Shown(Part(p, "DefeatTag"))) off.Add($"{when}: tag {d.TagAlpha:0.00}");
                    if (Shown(Part(p, "DefeatSeam"))) off.Add($"{when}: seam shown");
                    return off;
                }
                // (a) The still state, then SetPlayers (a new duel) and a render at 8000.
                yield return Begin(0, 0, 8000);
                yield return null;
                var pre = D(0);
                string badgeDefeated = _view.DebugTurnWords(0);
                if (pre.Phase != DefeatPhase.Still || pre.FaceTexture != "rookie-ryo_hurt") problems.Add($"(a) before: phase {pre.Phase}, face \"{pre.FaceTexture}\"");
                if (badgeDefeated.Length > 0) problems.Add($"(a) the defeated plate shows the turn badge \"{badgeDefeated}\"");
                _view.SetPlayers(names, decks);
                var atReset = _view.DefeatPhaseOf(0);
                if (atReset != DefeatPhase.None) problems.Add($"(a) phase {atReset} right after SetPlayers");
                _view.Render(StageBoard(4, 0, Main1, 8000, 8000));
                yield return null;
                yield return null;
                problems.AddRange(Off("(a)", 0));
                problems.AddRange(AllLevelsNotOne(Plate(0), "(a)"));
                if (D(0).FaceTexture != "rookie-ryo") problems.Add($"(a) face \"{D(0).FaceTexture}\"");
                if (_view.DebugTurnWords(0).Length == 0) problems.Add("(a) no turn badge after the reset");
                // (b) 0.4 s into the transient, a jump (Fx.Clear): everything off on that frame before any render (the LP target
                // is still 0, so only Fx.Clear's settle can stop it), then a render at 8000: still off.
                yield return StageLethal(0);
                yield return Wait(0.4f);
                fx.Clear();
                problems.AddRange(Off("(b) at the jump", 0));
                _view.Render(StageBoard(4, 1, Main1, 8000, 8000));
                problems.AddRange(Off("(b)", 0));
                // (c) Mid-transient (0.8 s: LP shown is 0 by then at the game's 0.7 s roll), a jump and a render at 0: the still state.
                yield return StageLethal(0);
                yield return Wait(0.8f);
                int shownBefore = ShownLp(0);
                fx.Clear();
                _view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                var c = D(0);
                if (shownBefore != 0) problems.Add($"(c) LP shown {shownBefore} before the jump");
                if (c.Phase != DefeatPhase.Still || c.Transient || !c.GlassShown || !c.GlassPlain) problems.Add($"(c) phase {c.Phase}, transient {c.Transient}, glass {c.GlassShown}, plain {c.GlassPlain}");
                // (d) The still state, then DebugResetLp(8000, 8000).
                yield return Begin(1, 0, 8000);
                yield return null;
                _view.DebugResetLp(8000, 8000);
                problems.AddRange(Off("(d)", 0));
                // (e) The still state, then SetPlayers (a new duel) and a layout change (ApplyLayout: the panel floor redraws the
                // LP) before the new duel's first Render: the new plate stays off (the old LP target 0 must not bring it back).
                yield return Begin(1, 0, 8000);
                yield return null;
                if (D(0).Phase != DefeatPhase.Still) problems.Add($"(e) before: phase {D(0).Phase}");
                bool devWas = _view.DevPanel;
                _view.SetPlayers(names, decks);
                _view.DevPanel = !devWas; // ApplyLayout: ApplyPanelFloor redraws the LP (no Render; ApplyBoardDisplay would re-render the old board)
                _view.DevPanel = devWas;
                problems.AddRange(Off("(e) after SetPlayers and a refit", 0));
                yield return null;
                problems.AddRange(Off("(e) a frame later", 0));
                Report("FB-6 resets: (a) SetPlayers and a render at 8000, (b) a jump at 0.4 s, then a render at 8000, (c) a jump at 0.8 s to 0, (d) DebugResetLp, (e) SetPlayers then a refit before any render"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0);
                yield return Begin(1, 8000, 8000);
            }

            // ==== FB-7: seat 1 alone, then both seats in one batch =======================================================================
            {
                var timesProblems = new List<string>();
                // (a) Seat 1 alone: FB-3's checks on seat 1.
                int c1 = _view.DebugDefeatContacts(1), n0 = st.Contacts.Count;
                yield return StageLethal(1);
                float contact = ContactAt(n0, 1);
                if (contact < 0) contact = Time.unscaledTime;
                yield return Until(() => Time.unscaledTime >= contact + 0.30f, 2);
                var a = D(1);
                var g = GlassImage(1);
                string shader = g != null && g.material != null && g.material.shader != null ? g.material.shader.name : "";
                if (!a.Transient || a.Phase != DefeatPhase.Shattering || a.GlassPlain || !shader.Contains("UiGlassReveal"))
                    timesProblems.Add($"seat 1 at 0.30 s: transient {a.Transient}, phase {a.Phase}, plain {a.GlassPlain}, shader \"{shader}\"");
                yield return Until(() => Time.unscaledTime >= contact + 2.5f, 3);
                var b = D(1);
                (float median, float mean, int n) face = (1, 1, 0), rim = (1, 1, 0);
                var rimPoints = RimPoints(1);
                yield return Grab(cap => { face = ScreenSaturation(cap, 1, FacePoints(1)); rim = ScreenSaturation(cap, 1, rimPoints); });
                string chip = _view.ChangeChip(1);
                int contacts = _view.DebugDefeatContacts(1) - c1;
                Report($"FB-7a seat 1 alone, 2.5 s after contact: phase {b.Phase}, glass plain {b.GlassPlain}, transient {b.Transient}, tag {b.TagAlpha:0.00}, chip \"{chip}\", face \"{b.FaceTexture}\", "
                       + $"face saturation {Sat(face)}, rear rim {Sat(rim)}, contacts +{contacts}" + (rimPoints.Count < 40 ? ": no sample points" : ""),
                    b.Phase == DefeatPhase.Still && b.GlassPlain && b.GlassShown && !b.Transient && b.TagAlpha > 0.99f && chip == "" && b.FaceTexture == "vera_hurt"
                    && face.n >= 60 && face.median < 0.05f && rimPoints.Count >= 40 && rim.n >= 40 && rim.median < 0.08f && contacts == 1 && ContactsSince(n0, 1) == 1);

                // (b) Both seats to 0 in one batch: seat 0's hit, then seat 1's.
                yield return Begin(1, 2400, 2400);
                int n1 = st.Contacts.Count, s1 = st.Started.Count;
                _view.Render(StageBoard(4, 1, Battle, 0, 0, why0: LpChange.Battle, why1: LpChange.Battle), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400), Hit(DuelEventKind.Damage, 1, 2400) });
                float maxDt = 0;
                var phases = new List<(float t, DefeatPhase p0, DefeatPhase p1)>();
                for (var until = Time.unscaledTime + 4.8f; Time.unscaledTime < until;)
                {
                    phases.Add((Time.unscaledTime, D(0).Phase, D(1).Phase));
                    yield return null;
                    maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
                }
                int k0 = ContactsSince(n1, 0), k1 = ContactsSince(n1, 1), banners = StartedSince(s1, "finalblow");
                float t0 = ContactAt(n1, 0), t1 = ContactAt(n1, 1);
                // JAK-98: seat 0's lethal batch time, 0.25 x s + H(2400, turn 4, Bold) x s + 0.30 x T (1.954 s at Tempo 1).
                float want = FbLethalBatch(2400, 4, true, 1), gap = t1 - t0, tol = 2 * maxDt + 0.02f;
                Report($"FB-7b both seats to 0 in one batch: contacts {k0} on seat 0, {k1} on seat 1, seat 1's {gap:0.000} s after seat 0's (want {want:0.000} ± {tol:0.000}), "
                       + $"{banners} FINAL BLOW banners (want 2)",
                    k0 == 1 && k1 == 1 && Mathf.Abs(gap - want) <= tol && banners == 2);
                // (c) The times: each seat Shattering from its contact until End (2.05 s), Still after.
                float end = FinalBlowTiming.End * FinalBlowTiming.Scale(1);
                foreach (var (seat, at) in new[] { (0, t0), (1, t1) })
                {
                    if (at < 0) { timesProblems.Add($"seat {seat}: no contact"); continue; }
                    int early = 0, late = 0;
                    foreach (var (t, p0, p1) in phases)
                    {
                        var ph = seat == 0 ? p0 : p1;
                        float since = t - at;
                        if (since >= 0 && since < end - 0.05f && ph != DefeatPhase.Shattering) early++;
                        if (since > end + tol && ph != DefeatPhase.Still) late++;
                    }
                    if (early > 0) timesProblems.Add($"seat {seat}: not Shattering on {early} frames before {end:0.00} s");
                    if (late > 0) timesProblems.Add($"seat {seat}: not Still on {late} frames after {end:0.00} s");
                }
                Report("FB-7c the times: seat 1 alone in its transient at 0.30 s with the reveal; in the batch each seat Shattering from its own contact to 2.05 s, Still after"
                       + (timesProblems.Count > 0 ? ": " + string.Join("; ", timesProblems) : ""), timesProblems.Count == 0);
            }

            // ==== FB-8: a tag partner's badge greys with the plate; its name above the glass; a swap redraw while Still ==================
            {
                var problems = new List<string>();
                LineUp();
                _view.SetPartner(0, "vera", "Vera");
                yield return StageLethal(0);
                yield return Wait(2.5f);
                bool mask = BadgeFace(true).Count >= 12 && BadgeRing(true).Count >= 12;
                (float median, float mean, int n) face = (1, 1, 0), ring = (1, 1, 0);
                yield return Grab(cap => { face = ScreenSaturation(cap, 0, BadgeFace(mask)); ring = ScreenSaturation(cap, 0, BadgeRing(mask)); });
                if (face.n < 10 || face.median >= 0.08f) problems.Add($"the partner's face: {Sat(face)}");
                if (ring.n < 10 || ring.median >= 0.08f) problems.Add($"the accent ring: {Sat(ring)}");
                problems.AddRange(LevelsOff(Part(0, "Partner"), 0, "partner"));
                var layers = _view.DebugPlateLayers(0);
                int nameAt = layers.IndexOf("PartnerName"), clipAt = layers.IndexOf("ShatterClip");
                if (nameAt < 0 || clipAt < 0 || nameAt < clipAt) problems.Add($"PartnerName at {nameAt}, ShatterClip at {clipAt}");
                if (Part(0, "Partner/Name") != null) problems.Add("a Name still under Partner");
                var pn = Part(0, "PartnerName")?.GetComponent<Text>();
                string pnNote = "none";
                if (pn == null || !pn.isActiveAndEnabled) problems.Add("PartnerName not drawn");
                else
                {
                    var r = BoardView.GlyphRect(pn);
                    var plateRect = _view.DebugFrameRect(0);
                    pnNote = $"\"{pn.text}\" {Fmt(r)}";
                    if (pn.text != "Vera" || pn.cachedTextGenerator.vertexCount == 0 || pn.cachedTextGenerator.lineCount != 1) problems.Add($"PartnerName {pnNote} on {pn.cachedTextGenerator.lineCount} lines");
                    if (r.xMin < plateRect.xMin - 1 || r.xMax > plateRect.xMax + 1 || r.yMin < plateRect.yMin - 1 || r.yMax > plateRect.yMax + 1) problems.Add($"PartnerName {pnNote} leaves the plate {Fmt(plateRect)}");
                }
                // A swap redraw (the partner steps in) while Still: grey at once, no transient.
                _view.SetPortrait(0, "tink");
                var swapped = D(0);
                if (swapped.FaceTexture != "tink_hurt") problems.Add($"after the swap the face is \"{swapped.FaceTexture}\"");
                var swapLevels = LevelsOff(Part(0, "PortraitClip/Portrait"), 0, "swap");
                problems.AddRange(swapLevels.Take(3));
                yield return null;
                (float median, float mean, int n) tink = (1, 1, 0);
                yield return Grab(cap => tink = ScreenSaturation(cap, 0, FacePoints(0)));
                if (tink.n < 60 || tink.median >= 0.05f) problems.Add($"the swapped face on screen: {Sat(tink)}");
                int moving = 0;
                for (var until = Time.unscaledTime + 0.5f; Time.unscaledTime < until;)
                {
                    if (D(0).Transient || D(0).Phase != DefeatPhase.Still) moving++;
                    yield return null;
                }
                if (moving > 0) problems.Add($"a transient or not Still on {moving} frames after the swap");
                Report($"FB-8 the partner badge greys (face {Sat(face)}, ring {Sat(ring)}{(mask ? "" : ", glass mask off: too few clear points")}), its name {pnNote} above the glass, "
                       + $"a swap while Still is grey at once (tink {Sat(tink)})" + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0);
                _view.SetPartner(0, null);
                _view.SetPortrait(0, "rookie-ryo");
            }

            // ==== FB-9: no hurt art (adamancipator), the emblem and a poster: all grey at 0 ============================================
            {
                var problems = new List<string>();
                var notes = new List<string>();
                // (a) No _hurt file: the base texture, no error.
                _view.SetPortrait(0, "adamancipator");
                st.Errors.Clear();
                st.WatchErrors = true;
                yield return StageLethal(0);
                yield return Wait(2.5f);
                st.WatchErrors = false;
                var a = D(0);
                notes.Add($"adamancipator: phase {a.Phase}, face \"{a.FaceTexture}\", {st.Errors.Count} errors");
                if (a.Phase != DefeatPhase.Still || a.FaceTexture != "adamancipator" || _view.DebugPortrait(0) == null) problems.Add($"adamancipator: phase {a.Phase}, face \"{a.FaceTexture}\"");
                foreach (var e in st.Errors.Take(3)) problems.Add($"logged: {e}");
                // (b) The emblem, (c) a poster the check makes (ink only: a flat colour, no card).
                var testPoster = new Poster { Id = "check-flat", Title = "Check", Card = 0, Ink = "#2F7FD8" };
                foreach (bool poster in new[] { false, true })
                {
                    string what = poster ? "poster" : "emblem";
                    _view.YourPoster = () => poster ? testPoster : null;
                    _view.SetPortrait(0, "you");
                    var points = poster ? BoxPoints(115, 270, 40, 60) : BoxPoints(150, 240, 95, 205);
                    (float median, float mean, int n) lit = (1, 1, 0), grey = (1, 1, 0);
                    yield return Begin(1, 8000, 8000);
                    yield return Wait(0.3f);
                    yield return Grab(cap => lit = ScreenSaturation(cap, 0, points));
                    yield return Begin(1, 0, 8000);
                    yield return Wait(0.3f);
                    var levels = LevelsOff(Part(0, "PortraitClip/Portrait"), 0, what);
                    yield return Grab(cap => grey = ScreenSaturation(cap, 0, points));
                    notes.Add($"{what}: at 8000 {Sat(lit)}; at 0 {Sat(grey)}, {levels.Count} graphics not at saturation 0");
                    problems.AddRange(levels.Take(4));
                    if (lit.n < 30 || lit.median < 0.15f) problems.Add($"{what} at 8000 not in colour ({Sat(lit)}): the sample misses it");
                    if (grey.n < 30 || grey.median >= 0.08f) problems.Add($"{what} at 0: {Sat(grey)}");
                }
                _view.YourPoster = null;
                Report($"FB-9 no hurt art, the emblem and a poster grey at 0: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : ""), problems.Count == 0);

                // FB-9b (JAK-194): the widest-titled real set poster on your plate: its title obeys the text rule (the floor as
                // drawn, nothing clipped), is cut in the middle (its last word kept), and its glyphs stay inside the ink band and
                // the plate's width.
                {
                    var bProblems = new List<string>();
                    var scratch = new Profile();
                    foreach (var set in _campaign.Shop?.Sets ?? (IReadOnlyList<PackSet>)Array.Empty<PackSet>())
                        scratch.SetsDone[set.Info.Code] = set.Pool.Values.SelectMany(c => c).FirstOrDefault();
                    var bandFace = Typography.Font(Typography.FaceOf(TextRole.Heading));
                    var widest = Posters.ForSets(scratch).OrderByDescending(pp => Ui.LineWidth($"<b>{pp.Title.ToUpperInvariant()}</b>", bandFace, UiTheme.Size(TextRole.Heading)))
                        .ThenBy(pp => pp.Id, StringComparer.Ordinal).FirstOrDefault();
                    string seen = "no set poster (no shop sets)";
                    if (widest != null)
                    {
                        _view.YourPoster = () => widest;
                        _view.SetPortrait(0, "you");
                        yield return Begin(1, 8000, 8000);
                        yield return Wait(0.3f);
                        Canvas.ForceUpdateCanvases();
                        var plate = Plate(0);
                        var title = plate == null ? null : plate.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "Title" && t.transform.parent != null && t.transform.parent.name == "Poster");
                        var band = title == null ? null : title.transform.parent.Find("Band") as RectTransform;
                        if (title == null || band == null || plate == null) bProblems.Add("no poster title on the plate");
                        else
                        {
                            string whole = widest.Title.ToUpperInvariant();
                            string last = whole.Split(' ').Last();
                            var rule = TextProblems().problems.Where(pr => pr.Text == title).Select(pr => pr.Note).ToList();
                            bProblems.AddRange(rule.Select(r => "text rule: " + r));
                            if (title.text != whole && !(title.text.Contains(MiddleCut.Mark) && title.text.EndsWith(last, StringComparison.Ordinal)))
                                bProblems.Add($"cut: \"{title.text}\" lost its last word \"{last}\"");
                            // The glyph quads as drawn, in the band's and the plate's own space (2 units of quad padding allowed).
                            var gen = title.cachedTextGenerator;
                            float ppu = title.pixelsPerUnit;
                            float bandLo = float.MaxValue, bandHi = float.MinValue, plateLo = float.MaxValue, plateHi = float.MinValue;
                            foreach (var v in gen.verts)
                            {
                                var world = title.transform.TransformPoint(v.position / ppu);
                                float bx = band.InverseTransformPoint(world).x, px = plate.InverseTransformPoint(world).x;
                                bandLo = Mathf.Min(bandLo, bx); bandHi = Mathf.Max(bandHi, bx);
                                plateLo = Mathf.Min(plateLo, px); plateHi = Mathf.Max(plateHi, px);
                            }
                            const float bandSlack = 2f, plateSlack = 2f; // (units of each; a quad's texture padding)
                            var br = band.rect; var pr2 = plate.rect;
                            bool inBand = gen.vertexCount > 0 && bandLo >= br.xMin - bandSlack && bandHi <= br.xMax + bandSlack;
                            bool inPlate = gen.vertexCount > 0 && plateLo >= pr2.xMin - plateSlack && plateHi <= pr2.xMax + plateSlack;
                            if (!inBand) bProblems.Add($"band: glyphs {bandLo:0.#}..{bandHi:0.#} outside the band {br.xMin:0.#}..{br.xMax:0.#}");
                            if (!inPlate) bProblems.Add($"plate: glyphs {plateLo:0.#}..{plateHi:0.#} outside the plate {pr2.xMin:0.#}..{pr2.xMax:0.#}");
                            if (gen.lineCount != 1) bProblems.Add($"one line: {gen.lineCount} lines");
                            // JAK-191's promise: the title is drawn at the least size worked out for the plate's scale (the poster's
                            // 0.85 times the plate's against its canvas), a long title at exactly that size, and at the floor at 1080.
                            var posterParent = title.transform.parent.parent;
                            var rootT = title.canvas != null ? title.canvas.rootCanvas.transform : null;
                            float plateRel = rootT != null && rootT.lossyScale.y > 0 && posterParent != null ? posterParent.lossyScale.y / rootT.lossyScale.y : 1f;
                            int leastRule = Mathf.CeilToInt(UiTheme.Floor / (0.85f * plateRel) - 0.001f);
                            int drawnSize = title.resizeTextForBestFit ? Mathf.RoundToInt(gen.fontSizeUsedForBestFit / ppu) : title.fontSize;
                            float at1080 = rootT != null && rootT.lossyScale.y > 0 ? drawnSize * title.transform.lossyScale.y / rootT.lossyScale.y : drawnSize;
                            if (drawnSize != leastRule) bProblems.Add($"size: drawn at {drawnSize}, the least-size rule for the plate's scale {0.85f * plateRel:0.###} says {leastRule}");
                            // (A title left to best fit may land on the rule's size by wrapping: its least size must be the rule's too.)
                            if (title.resizeTextForBestFit && title.resizeTextMinSize != leastRule)
                                bProblems.Add($"size: best fit left on with a least size of {title.resizeTextMinSize}, the rule for the plate's scale {0.85f * plateRel:0.###} says {leastRule}");
                            if (at1080 < UiTheme.Floor - 0.05f) bProblems.Add($"floor: {at1080:0.#} at 1080, under {UiTheme.Floor}");
                            seen = $"{widest.Title} drawn \"{title.text}\" at {drawnSize} (the plate's least-size rule: {leastRule}; {at1080:0.#} at 1080), "
                                   + $"{gen.lineCount} line(s), glyphs {bandLo:0.#}..{bandHi:0.#} in the band {br.xMin:0.#}..{br.xMax:0.#}, {plateLo:0.#}..{plateHi:0.#} in the plate {pr2.xMin:0.#}..{pr2.xMax:0.#}, {rule.Count} text rule problems";
                        }
                        yield return Shot("fb9b-plate-widest-poster");
                        _view.YourPoster = null;
                    }
                    else bProblems.Add(seen);
                    Report($"FB-9b the widest-titled set poster on your plate: {seen}" + (bProblems.Count > 0 ? ": " + string.Join("; ", bProblems.Take(6)) : ""), bProblems.Count == 0);
                }
                LineUp();
                yield return Begin(1, 8000, 8000);
            }

            // ==== FB-10: the lethal batch's hold is the final blow's, as before; the effect never holds the duel ======================
            {
                yield return Begin(1, 2400, 8000);
                float start = Time.unscaledTime, held = -1, maxDt = 0;
                Strike(0, 2400);
                DefeatDebug at = default;
                for (var until = Time.unscaledTime + 5; Time.unscaledTime < until;)
                {
                    yield return null;
                    maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
                    if (!fx.Busy) { held = Time.unscaledTime - start; at = D(0); break; }
                }
                // JAK-98: 0.25 x s + H(2400, turn 4, Bold) x s + 0.30 x T (1.954 s at Tempo 1; the staged board is turn 4).
                float want = FbLethalBatch(2400, 4, true, 1), tol = 2 * maxDt + 0.02f;
                Report($"FB-10a the lethal batch holds {held:0.000} s (want {want:0.000} ± {tol:0.000}, JAK-98's hold)", held >= 0 && Mathf.Abs(held - want) <= tol);
                // The effect never holds the duel: at the hold's end the plate is still Shattering when the hold is under the
                // transient's 2.05 x s, else already Still (a long hold outlasts the shatter).
                bool shattering = want < FinalBlowTiming.End * FinalBlowTiming.Scale(1);
                Report($"FB-10b at the hold's end the plate is {(shattering ? "still shattering" : "still (the hold outlasts the shatter)")}: phase {at.Phase}, {at.DesignSeconds:0.000} design s (want {want:0.000} ± 0.05{(shattering ? $", below {FinalBlowTiming.End}" : "")})",
                    shattering ? at.Phase == DefeatPhase.Shattering && Mathf.Abs(at.DesignSeconds - want) <= 0.05f && at.DesignSeconds < FinalBlowTiming.End
                               : at.Phase == DefeatPhase.Still);
                yield return Wait(0.4f);
            }

            // ==== FB-11: no double fire ======================================================================================================
            {
                var (namesNow, decksNow) = _view.DebugNames;
                var names = (string[])namesNow.Clone();
                var decks = (string[])decksNow.Clone();
                // (a) Fast-forward (Tempo 0, roll time 0): the still state at the redraw, before Play; no contact; the chip never "−2400".
                {
                    var problems = new List<string>();
                    SetTempo(0);
                    yield return Begin(1, 2400, 8000);
                    int n0 = st.Contacts.Count;
                    _view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                    var atRender = _view.DefeatPhaseOf(0);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400) });
                    int chips = _view.ChangeChip(0) == "−2400" ? 1 : 0;
                    for (var until = Time.unscaledTime + 1f; Time.unscaledTime < until;)
                    {
                        yield return null;
                        if (_view.ChangeChip(0) == "−2400") chips++;
                    }
                    SetTempo(1);
                    fx.Play(Array.Empty<DuelEvent>());
                    _view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                    yield return Wait(1f);
                    int k = st.Contacts.Count - n0;
                    if (atRender != DefeatPhase.Still) problems.Add($"phase {atRender} at the redraw");
                    if (chips > 0) problems.Add($"the chip read \"−2400\" on {chips} frames");
                    if (k != 0) problems.Add($"{k} contacts");
                    Report($"FB-11a fast-forward: phase {atRender} at the redraw, the chip \"−2400\" on {chips} frames, {k} contacts (then Tempo 1, an empty batch and a redraw at 0)"
                           + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                }
                // (b) One batch, 500 then 1900 to 0: one contact, at the second hit; one banner.
                {
                    SetTempo(1);
                    yield return Begin(1, 2400, 8000);
                    int n0 = st.Contacts.Count, s0 = st.Started.Count;
                    float start = Time.unscaledTime, maxDt = 0;
                    _view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 500), Hit(DuelEventKind.Damage, 0, 1900) });
                    for (var until = Time.unscaledTime + 3f; Time.unscaledTime < until;)
                    {
                        yield return null;
                        maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
                    }
                    int k = ContactsSince(n0, 0), banners = StartedSince(s0, "finalblow");
                    // JAK-98: the second hit comes after the first's 0.55 x T and its stop, Stop(500) = 0.06 x T: 0.61 s.
                    float wantAt = 0.55f + 0.06f + 0.08f * Mathf.Clamp01((500 - 500) / 2500f);
                    float at = ContactAt(n0, 0) - start, tol = 2 * maxDt + 0.02f;
                    Report($"FB-11b 500 then 1900 to 0 in one batch: {k} contacts, at {at:0.000} s (want {wantAt:0.00} ± {tol:0.000}, the second hit's), {banners} FINAL BLOW banners",
                        k == 1 && Mathf.Abs(at - wantAt) <= tol && banners == 1);
                }
                // (c) SetPlayers (a rematch) and a lethal hit at once, with no render above 0 in between: the plate is Still from
                // (b), so only SetPlayers' reset lets the new hit make contact (a still plate ignores a lethal hit).
                {
                    var before = D(0).Phase;
                    int n0 = st.Contacts.Count, c0 = _view.DebugDefeatContacts(0);
                    _view.SetPlayers(names, decks);
                    fx.Clear();
                    _view.ClearCallouts();
                    _view.HideAttackArrow();
                    Strike(0, 2400);
                    yield return Wait(0.5f);
                    int k = ContactsSince(n0, 0), hook = _view.DebugDefeatContacts(0) - c0;
                    Report($"FB-11c a rematch's lethal hit, the plate Still before it ({before}), no render above 0 in between: {k} contact (DebugDefeatContacts +{hook})",
                        before == DefeatPhase.Still && k == 1 && hook == 1);
                    yield return Wait(1.8f);
                }
                // (d) (b)'s batch with a 0.1 s roll: LP shown 0 long before contact; Pending on every frame between, colour kept.
                {
                    var problems = new List<string>();
                    SetTempo(1);
                    _view.LifePointRollTime = 0.1f;
                    // JAK-98 starts the roll at the seat's first hit; JAK-23's Pending case needs it at the redraw, as before.
                    BoardView.DebugRollAtRender = true;
                    yield return Begin(1, 2400, 8000);
                    int n0 = st.Contacts.Count;
                    float start = Time.unscaledTime, zeroAt = -1, maxDt = 0;
                    _view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 500), Hit(DuelEventKind.Damage, 0, 1900) });
                    int between = 0;
                    var counts = new Dictionary<string, int>();
                    void Bad(string what) => counts[what] = counts.TryGetValue(what, out var c) ? c + 1 : 1;
                    for (var until = Time.unscaledTime + 1.5f; Time.unscaledTime < until && ContactsSince(n0, 0) == 0;)
                    {
                        var d = D(0);
                        if (d.Phase != DefeatPhase.Pending) Bad($"phase {d.Phase}");
                        if (ShownLp(0) == 0)
                        {
                            if (zeroAt < 0) zeroAt = Time.unscaledTime - start;
                            between++;
                            if (_view.DebugPlateSaturation(0) < 0.999f) Bad("saturation below 1");
                            if (d.TagAlpha > 0.01f) Bad("tag shown");
                            if (d.GlassShown) Bad("glass shown");
                        }
                        yield return null;
                        maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
                    }
                    BoardView.DebugRollAtRender = false;
                    float contact = ContactAt(n0, 0) - start, wantContact = 0.61f, tol = 2 * maxDt + 0.02f;
                    foreach (var kv in counts) problems.Add($"{kv.Key} on {kv.Value} frames");
                    if (between < 5) problems.Add($"only {between} frames between LP shown 0 and contact");
                    if (ContactAt(n0, 0) < 0 || Mathf.Abs(contact - wantContact) > tol) problems.Add($"contact at {contact:0.000} s (want {wantContact:0.00} ± {tol:0.000})");
                    _view.LifePointRollTime = 0.7f;
                    Report($"FB-11d a 0.1 s roll (the roll at the redraw, DebugRollAtRender): LP shown 0 at {zeroAt:0.000} s, contact at {contact:0.000} s (want {wantContact:0.00}), {between} frames between"
                           + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                    yield return Wait(2.2f);
                }
                // (e) A lethal hit whose StartHit throws (BoardView.DebugHitThrows: the next StartHit throws a NullReferenceException
                // once, then clears itself): contact still runs (it is in a finally), so the plate shatters and comes to rest, DEFEATED
                // and LP 0, not left Pending for good. Twice: the lethal hit alone (its batch's first event: delay 0, so its callback
                // runs inside BoardFx.Play) and as a batch's second hit (500 then 1900: delayed, so it runs in BoardFx.Run). The throw
                // must not leave BoardFx.Play. The switch is cleared on every exit path.
                {
                    var problems = new List<string>();
                    var did = new List<string>();
                    SetTempo(1);
                    foreach (bool delayed in new[] { false, true })
                    {
                        string which = delayed ? "the second hit of 500 then 1900" : "a lone hit of 2400";
                        int n0 = st.Contacts.Count, c0 = _view.DebugDefeatContacts(0);
                        bool fired = false, shattered = false;
                        string? escaped = null;
                        DefeatPhase atEnd = DefeatPhase.None, seen = DefeatPhase.None;
                        var phases = new List<string>();
                        try
                        {
                            yield return Begin(1, 2400, 8000);
                            float start = Time.unscaledTime;
                            try
                            {
                                if (delayed)
                                {
                                    _view.Render(StageBoard(4, 1, Battle, 0, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                                    // the first hit's StartHit runs at once, in Play: the switch goes on just after it
                                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 500), Hit(DuelEventKind.Damage, 0, 1900) });
                                    BoardView.DebugHitThrows = true;
                                }
                                else
                                {
                                    BoardView.DebugHitThrows = true;
                                    Strike(0, 2400);
                                }
                            }
                            catch (Exception ex) { escaped = $"{ex.GetType().Name} ({ex.Message})"; }
                            for (var until = start + (delayed ? 0.55f : 0) + FinalBlowTiming.End + 0.6f; Time.unscaledTime < until;)
                            {
                                if (!BoardView.DebugHitThrows) fired = true;
                                var ph = D(0).Phase;
                                if (ph != seen) { phases.Add($"{ph} at {Time.unscaledTime - start:0.00} s"); seen = ph; }
                                if (ph == DefeatPhase.Shattering && ContactsSince(n0, 0) > 0) shattered = true;
                                yield return null;
                            }
                            if (!BoardView.DebugHitThrows) fired = true;
                            atEnd = D(0).Phase;
                        }
                        finally
                        {
                            BoardView.DebugHitThrows = false;
                        }
                        int k = ContactsSince(n0, 0), hook = _view.DebugDefeatContacts(0) - c0;
                        var e = D(0);
                        var word = DefeatWord(0);
                        bool defeated = e.TagAlpha > 0.99f && word != null && word.isActiveAndEnabled;
                        int lp = ShownLp(0);
                        string bad0 = $"{which}: ";
                        if (escaped != null) problems.Add(bad0 + $"the throw left BoardFx.Play to its caller: {escaped}");
                        if (!fired) problems.Add(bad0 + "the switch never fired (no StartHit ran)");
                        if (k != 1 || hook != 1) problems.Add(bad0 + $"{k} contacts (DebugDefeatContacts +{hook}; want 1)");
                        if (!shattered) problems.Add(bad0 + "never Shattering after contact");
                        if (atEnd != DefeatPhase.Still) problems.Add(bad0 + $"phase {atEnd} at the transient's end (want Still)");
                        if (!defeated) problems.Add(bad0 + $"DEFEATED not shown (tag {e.TagAlpha:0.00})");
                        if (lp != 0) problems.Add(bad0 + $"LP shown {lp}");
                        did.Add($"{which}: " + (atEnd == DefeatPhase.Pending ? "the plate stayed Pending (colour, no DEFEATED)" : $"the plate went {string.Join(", ", phases)}")
                                + $", {k} contact (DebugDefeatContacts +{hook}), DEFEATED {(defeated ? "shown" : "not shown")}, LP {lp}, the switch {(fired ? "fired" : "never fired")}"
                                + (escaped != null ? ", the throw left Play" : ""));
                        yield return Wait(0.5f);
                    }
                    Report($"FB-11e a lethal hit whose StartHit throws once (DebugHitThrows; cleared after): {string.Join("; ", did)}"
                           + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                }
            }

            // ==== FB-12: every word readable over the glass (still state): 3 window sizes, both layouts, long names, partners ============
            {
                var problems = new List<string>();
                int measured = 0, tags = 0;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        _view.SetPlayerName(0, "Commander Alma Sotelo", "Infernity Burn Turbo Control Deluxe");
                        _view.SetPlayerName(1, "Commander Alma Sotelo", "Classic");
                        _view.YourTitle = () => "Champion of the Long Road";
                        _view.SetPortrait(0, "you");
                        _view.SetPartner(1, "vera", "Hangar Chief Bea");
                        _view.SetPartner(0, "vera", "Vera");
                        yield return Begin(0, 0, 0);
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        string where = $"{w}x{h} {(dev ? "dev" : "play")}";
                        for (int p = 0; p < 2; p++)
                        {
                            var face = _view.DebugForeground(p);
                            var plateRect = _view.DebugFrameRect(p);
                            var words = _view.DebugPanelWords(p);
                            if (!words.Any(t => t.name == "PartnerName")) problems.Add($"{where} plate {p}: no partner name among the words");
                            foreach (var t in words)
                            {
                                measured++;
                                var r = BoardView.GlyphRect(t);
                                if (t.name == "Words" || t.name == "PartnerName" || t.transform.parent?.name == "Partner")
                                {
                                    if (t.cachedTextGenerator.lineCount != 1) problems.Add($"{where} plate {p}: \"{t.text}\" ({t.name}) on {t.cachedTextGenerator.lineCount} lines");
                                    if (r.xMin < plateRect.xMin - 1 || r.xMax > plateRect.xMax + 1 || r.yMin < plateRect.yMin - 1 || r.yMax > plateRect.yMax + 1)
                                        problems.Add($"{where} plate {p}: \"{t.text}\" ({t.name}) {Fmt(r)} leaves the plate");
                                    continue;
                                }
                                if (t.cachedTextGenerator.vertexCount == 0) problems.Add($"{where} plate {p}: \"{t.text}\" ({t.name}) draws nothing");
                                var corners = new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax) };
                                if (corners.Any(c => !InsideConvex(face, c, 1f))) problems.Add($"{where} plate {p}: \"{t.text}\" ({t.name}) {Fmt(r)} leaves the foreground");
                            }
                            // DEFEATED inside its back polygon, clear of the LP number.
                            var word = DefeatWord(p);
                            if (word == null) { problems.Add($"{where} plate {p}: no DEFEATED"); continue; }
                            tags++;
                            var tag = D(p).TagRect;
                            var glyphs = BoardView.GlyphRect(word);
                            var back = new[] { (188f, 284f), (354f, 284f), (340f, 316f), (174f, 316f) }.Select(v => _view.DebugPlatePoint(p, v.Item1, v.Item2)).ToArray();
                            foreach (var c in new[] { new Vector2(tag.xMin, tag.yMin), new Vector2(tag.xMax, tag.yMin), new Vector2(tag.xMin, tag.yMax), new Vector2(tag.xMax, tag.yMax) })
                                if (!InsideConvex(back, c, 0.5f)) { problems.Add($"{where} plate {p}: DEFEATED {Fmt(tag)} leaves its back"); break; }
                            if (Mathf.Abs(tag.xMin - glyphs.xMin) > 1 || Mathf.Abs(tag.yMax - glyphs.yMax) > 1) problems.Add($"{where} plate {p}: TagRect {Fmt(tag)} is not the word's glyphs {Fmt(glyphs)}");
                            var lp = _view.DebugPlateRects(p).lp;
                            if (tag.Overlaps(lp)) problems.Add($"{where} plate {p}: DEFEATED {Fmt(tag)} over the LP {Fmt(lp)}");
                        }
                    }
                }
                LineUp();
                yield return UseLayout(false);
                yield return Resize(1920, 1080);
                Report($"FB-12 every word over the glass on the foreground's face, DEFEATED inside its back and clear of the LP: 3 sizes, both layouts, long names, partners ({measured} words, {tags} tags)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) + (problems.Count > 6 ? $"; and {problems.Count - 6} more" : "") : ""),
                    problems.Count == 0 && tags == 12);
            }

            // ==== FB-13: the developer layout (0.6 plates): DEFEATED at 14 or more; the chips clipped to the plate =====================
            {
                yield return Resize(1920, 1080);
                yield return UseLayout(true);
                yield return Begin(1, 0, 8000);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var word = DefeatWord(0);
                float size = word != null ? FontSizeDrawn(word) : 0;
                Report($"FB-13a the developer layout's DEFEATED is drawn at {size:0.0} (want 14 or more)", word != null && word.cachedTextGenerator.vertexCount > 0 && size >= 14 - 0.01f);
                var problems = new List<string>();
                yield return StageLethal(0);
                float contact = Time.unscaledTime;
                yield return Until(() => Time.unscaledTime >= contact + 0.4f, 1);
                // The chips' clip, by pixels: the band just outside the plate with the chips drawn must equal it with the chips
                // hidden (GlassChips.DebugHidden). Frozen at 0.95 design s (DebugDefeatAt each frame; by then an unclipped chip is
                // 150 units or more out): hidden, hidden, shown, hidden on consecutive frames; a pixel counts only where the three
                // hidden frames agree (the stars, the banner and the flash move on their own) and the shown one differs from them.
                var plateRect = _view.DebugFrameRect(0);
                const float At13 = 0.95f;
                // Held at 0.95 s on every frame until 2.6 s after contact: the board's own flash and the FINAL BLOW banner run on
                // real time and are over by then, so the band's background is still but for the stars.
                for (var until = contact + 2.6f; Time.unscaledTime < until;)
                {
                    _view.DebugDefeatAt(0, At13);
                    yield return null;
                }
                _view.DebugDefeatAt(0, At13);
                var layers = ChipLayers(0).Where(l => l.isActiveAndEnabled).ToList();
                if (layers.Count == 0) problems.Add($"no chip layer drawn at {At13} s");
                int vertices = layers.Sum(l => Vertices(l).Count);
                if (vertices == 0) problems.Add($"no chip vertices at {At13} s");
                const int BandPx = 64, Bound13 = 60;
                int W = Screen.width, H = Screen.height;
                var band = Rect.MinMaxRect(Mathf.Max(0, plateRect.xMin - BandPx), Mathf.Max(0, plateRect.yMin - BandPx), Mathf.Min(W, plateRect.xMax + BandPx), Mathf.Min(H, plateRect.yMax + BandPx));
                var frames13 = new List<Color32[]>();
                var order13 = new[] { false, false, true, false };
                for (int f = 0; f < order13.Length; f++)
                {
                    bool on = order13[f];
                    yield return null;
                    _view.DebugDefeatAt(0, At13);
                    foreach (var l in layers) l.DebugHidden = !on;
                    bool save = f == 1 || f == 2;
                    yield return Grab(cap =>
                    {
                        frames13.Add(cap.GetPixels32());
                        if (save) File.WriteAllBytes(Path.Combine(folder, $"board-fb13b-{(on ? "shown" : "hidden")}.png"), cap.EncodeToPNG());
                    });
                }
                foreach (var l in layers) l.DebugHidden = false;
                int differ = 0, moving = 0, inBand = 0, dx0 = W, dx1 = -1, dy0 = H, dy1 = -1;
                static int Gap(Color32 x, Color32 y) => Mathf.Max(Mathf.Abs(x.r - y.r), Mathf.Max(Mathf.Abs(x.g - y.g), Mathf.Abs(x.b - y.b)));
                for (int y = (int)band.yMin; y < (int)band.yMax; y++)
                    for (int x = (int)band.xMin; x < (int)band.xMax; x++)
                    {
                        // Outside the plate by more than 3 px (its own edge's antialiasing and the clip's rounding belong to it).
                        if (x >= plateRect.xMin - 3 && x <= plateRect.xMax + 3 && y >= plateRect.yMin - 3 && y <= plateRect.yMax + 3) continue;
                        inBand++;
                        int i = y * W + x;
                        var h0 = frames13[0][i]; var h1 = frames13[1][i]; var on2 = frames13[2][i]; var h3 = frames13[3][i];
                        if (Gap(h0, h1) > 12 || Gap(h1, h3) > 12 || Gap(h0, h3) > 12) { moving++; continue; }
                        if (Gap(on2, h1) > 30 && Gap(on2, h3) > 30) { differ++; dx0 = Mathf.Min(dx0, x); dx1 = Mathf.Max(dx1, x); dy0 = Mathf.Min(dy0, y); dy1 = Mathf.Max(dy1, y); }
                    }
                if (inBand == 0 || moving * 10 > inBand) problems.Add($"nothing to compare: {moving} of {inBand} pixels moving on their own");
                else if (differ > Bound13) problems.Add($"{differ} pixels outside the plate change when the chips are drawn");
                Report($"FB-13b the developer layout, {At13} s into a Bold transient (frozen): {vertices} chip and spark vertices; the {BandPx} px band outside the plate {Fmt(plateRect)}: {differ} of {inBand} pixels change with the chips drawn"
                       + $"{(differ > 0 ? $" (in ({dx0},{dy0})-({dx1},{dy1}))" : "")} ({moving} moving on their own, skipped; want {Bound13} or fewer)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                yield return Wait(2.2f);
                yield return UseLayout(false);
            }

            // ==== FB-14: no allocations per frame from the transient (after a warm-up run) ===========================================
            {
                // Where the profiler's "GC Allocated In Frame" is valid (the editor, a development build): the spec's row, the
                // transient's frames from 1.0 s after contact (before it the LP roll redraws the number's words each frame, the
                // board's own strings) against as many idle frames + 256 B. In a player it is not valid: a coarse row on the managed
                // heap's used size over the whole transient (architect's ruling, 2026-12-25), which only catches buffer churn.
                var rec = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
                st.Recorder = rec;
                st.RecorderOn = true;
                yield return null;
                yield return null;
                yield return StageLethal(0); // the warm-up
                yield return Wait(2.6f);
                if (rec.Valid)
                {
                    yield return StageLethal(0);
                    float contact = Time.unscaledTime;
                    long late = 0, idle = 0;
                    int lateFrames = 0;
                    while (_view.DefeatPhaseOf(0) == DefeatPhase.Shattering && Time.unscaledTime < contact + 3)
                    {
                        yield return null;
                        if (Time.unscaledTime - contact >= 1.0f) { late += rec.LastValue; lateFrames++; }
                    }
                    yield return Wait(0.6f);
                    for (int i = 0; i < lateFrames; i++) { yield return null; idle += rec.LastValue; }
                    Report($"FB-14 allocations (the profiler's GC Allocated In Frame): {late} B over the transient's {lateFrames} frames from 1.0 s (idle {idle} B over as many; want at most idle + 256 B)",
                        lateFrames > 20 && late <= idle + 256);
                }
                else
                {
                    // The window: from the frame after contact to the end of the transient (the staging, the hit's new objects
                    // and the banner's start are before it). A collection inside it (GC.CollectionCount) spoils the reading: a
                    // fresh collection and another try, three at most. The bound comes from three clean runs and fballoc (NOTES).
                    const long Bound = FB14Bound;
                    long Heap() => UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
                    long growth = 0;
                    int frames = 0, spoiled = 0;
                    bool measured = false;
                    var tries = new List<string>();
                    for (int attempt = 0; attempt < 3 && !measured; attempt++)
                    {
                        GC.Collect();
                        yield return null;
                        yield return StageLethal(0); // contact inside (the first event's delay is 0)
                        float contact = Time.unscaledTime;
                        yield return null;
                        int gcs = GC.CollectionCount(0);
                        long before = Heap();
                        frames = 0;
                        while (_view.DefeatPhaseOf(0) == DefeatPhase.Shattering && Time.unscaledTime < contact + 3) { yield return null; frames++; }
                        growth = Heap() - before;
                        bool collected = GC.CollectionCount(0) != gcs;
                        tries.Add(collected ? $"{growth / 1024} KB with a collection" : $"{growth / 1024} KB");
                        yield return Wait(0.6f);
                        if (collected) spoiled++;
                        else measured = true;
                    }
                    // For information only: as many idle frames from a fresh collection.
                    GC.Collect();
                    yield return null;
                    long idleBefore = Heap();
                    for (int i = 0; i < frames; i++) yield return null;
                    long idleGrowth = Heap() - idleBefore;
                    long perFrame = frames > 0 ? Bound / frames : Bound;
                    Report($"FB-14 allocations, coarse (the managed heap's used size; the profiler's counter is not valid in this build): from the frame after contact, the transient's {frames} frames grew the heap {growth / 1024} KB "
                           + $"(want at most {Bound / 1024} KB; tries {string.Join(", ", tries)}; idle {idleGrowth / 1024} KB over as many frames, for information). "
                           + $"coarse: catches buffer churn of about {(perFrame + 512) / 1024} KB a frame or more; finer allocation needs the recorder (editor)"
                           + (!measured ? ": a collection ran inside the window on three tries in a row" : ""),
                        frames > 20 && measured && growth <= Bound);
                }
                rec.Dispose();
                st.RecorderOn = false;
            }

            // ==== FB-15: the debris tables from seed 9193; the chips the same on both seats and after a reset ==========================
            {
                var problems = new List<string>();
                bool Near(float a, float b) => Mathf.Abs(a - b) <= 0.001f;
                bool NearV(Vector2 a, Vector2 b) => Near(a.x, b.x) && Near(a.y, b.y);
                // fracture.js's LCG as the port runs it (its first three outputs from the seed).
                var lcg = ShatterDebris.DebugFirstOutputs(3).Select(x => (float)x).ToArray();
                if (!Near(lcg[0], 0.798837f) || !Near(lcg[1], 0.118280f) || !Near(lcg[2], 0.342681f)) problems.Add($"LCG {lcg[0]:0.000000}, {lcg[1]:0.000000}, {lcg[2]:0.000000}");
                var chips = ShatterDebris.Chips;
                var sparks = ShatterDebris.Sparks;
                string seen = $"{chips.Count} chips, {sparks.Count} sparks";
                if (chips.Count != 102 || sparks.Count != 156) problems.Add(seen);
                if (chips.Count > 44)
                {
                    var c = chips[0];
                    seen += $"; Chips[0] At {c.At} Velocity ({c.Velocity.x:0.000}, {c.Velocity.y:0.000}) Z {c.Z:0.000} Spin {c.Spin:0.000} Delay {c.Delay:0.000} Life {c.Life:0.000} Size {c.Size:0.000} Ratio {c.Ratio:0.000} Bright {c.Bright:0.000}";
                    if (!NearV(c.At, new Vector2(288, 176)) || !NearV(c.Velocity, new Vector2(93.240f, -134.266f)) || !Near(c.Z, 120.371f) || !Near(c.Spin, -4.250f)
                        || !Near(c.Delay, 0.075f) || !Near(c.Life, 1.133f) || !Near(c.Size, 9.340f) || !Near(c.Ratio, 0.436f) || !Near(c.Bright, 0.023f))
                        problems.Add("Chips[0] differs from the spec's values");
                    var r = chips[44];
                    seen += $"; Chips[44] At {r.At} Delay {r.Delay:0.000} Rim {r.Rim}";
                    int firstRim = -1;
                    for (int i = 0; i < chips.Count; i++) if (chips[i].Rim) { firstRim = i; break; }
                    if (!NearV(r.At, new Vector2(302, 225)) || !Near(r.Delay, 0.414f) || firstRim != 44) problems.Add($"Chips[44] differs (first rim chip {firstRim})");
                }
                if (sparks.Count > 0)
                {
                    var s = sparks[0];
                    seen += $"; Sparks[0] At {s.At} Velocity ({s.Velocity.x:0.000}, {s.Velocity.y:0.000}) Delay {s.Delay:0.000}";
                    if (!NearV(s.At, new Vector2(13, 104)) || !NearV(s.Velocity, new Vector2(-256.221f, -484.597f)) || !Near(s.Delay, 0.665f)) problems.Add("Sparks[0] differs from the spec's values");
                }
                // The chips as drawn at 0.5 s: both seats in one batch, then a rematch and seat 0 again.
                yield return Begin(1, 2400, 2400);
                _view.Render(StageBoard(4, 1, Battle, 0, 0, why0: LpChange.Battle, why1: LpChange.Battle), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400), Hit(DuelEventKind.Damage, 1, 2400) });
                yield return Wait(0.3f);
                var h0 = ChipHash(0, 0.5f);
                yield return Wait(1.95f);
                var h1 = ChipHash(1, 0.5f);
                yield return Wait(2.2f);
                var (namesNow, decksNow) = _view.DebugNames;
                _view.SetPlayers((string[])namesNow.Clone(), (string[])decksNow.Clone());
                yield return StageLethal(0);
                yield return Wait(0.3f);
                var h2 = ChipHash(0, 0.5f);
                seen += $"; chip hash at 0.5 s {h0.hash:x8} ({h0.vertices} vertices) seat 0, {h1.hash:x8} ({h1.vertices}) seat 1, {h2.hash:x8} ({h2.vertices}) after a reset";
                if (h0.vertices == 0 || h0.hash != h1.hash || h0.hash != h2.hash || h0.vertices != h1.vertices) problems.Add("the chips differ (or none drawn)");
                Report($"FB-15 the debris from seed 9193 ({seen})" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                yield return Wait(2.2f);
            }

            // ==== FB-16: Gentle: no jolt, no shake; every fourth chip, no sparks; the still state at 2.05 s ============================
            {
                Display(gentle);
                var problems16a = new List<string>();
                var problems16b = new List<string>();
                yield return Begin(1, 2400, 8000);
                yield return null;
                var home = _view.DebugPanelMotion(0).plateAt;
                int shakes0 = fx.DebugShakes;
                Strike(0, 2400);
                float contact = Time.unscaledTime;
                int maxChips = 0, maxSparks = 0, chipsAt45 = -1, jolted = 0, frames = 0;
                DefeatPhase endPhase = DefeatPhase.None;
                // The chips Gentle draws (every fourth: 0, 4, ..., 100), their travel and size against Bold's at the same T (a
                // third), and the shock's ring and star (Gentle's own, smaller).
                var chipLayers16 = ChipLayers(0).Where(l => l.Which != GlassChips.Layer.Sparks).ToList();
                var shock = Part(0, "ShatterClip")?.GetComponentInChildren<ShockRing>(true);
                var drawn = new SortedSet<int>();
                var liveNow = new List<int>();
                float minRatio = float.MaxValue, maxRatio = 0, maxRing = 0, star = -1;
                int ratioSamples = 0;
                for (var until = contact + 2.5f; Time.unscaledTime < until; frames++)
                {
                    var d = D(0);
                    foreach (var layer in chipLayers16)
                    {
                        if (!layer.isActiveAndEnabled) continue;
                        liveNow.Clear();
                        layer.DebugLiveIndexes(liveNow);
                        foreach (int i in liveNow)
                        {
                            drawn.Add(i);
                            if (!layer.DebugChipAt(i, layer.T, out float travel, out float size)) continue;
                            GlassChips.DebugBoldChipAt(i, layer.T, out float boldTravel, out float boldSize);
                            if (boldTravel < 0.02f || boldSize <= 0) continue;
                            foreach (float r in new[] { travel / boldTravel, size / boldSize })
                            {
                                minRatio = Mathf.Min(minRatio, r);
                                maxRatio = Mathf.Max(maxRatio, r);
                                ratioSamples++;
                            }
                        }
                    }
                    if (shock != null && shock.isActiveAndEnabled) { maxRing = Mathf.Max(maxRing, shock.Radius); star = shock.DebugStarRadius; }
                    maxChips = Mathf.Max(maxChips, d.LiveChips);
                    maxSparks = Mathf.Max(maxSparks, d.LiveSparks);
                    if (chipsAt45 < 0 && Time.unscaledTime - contact >= 0.45f) chipsAt45 = d.LiveChips;
                    if (d.PlateOffset.magnitude > 0.01f || (_view.DebugPanelMotion(0).plateAt - home).magnitude > 0.01f) jolted++;
                    if (Time.unscaledTime - contact > FinalBlowTiming.End + 0.1f) endPhase = d.Phase;
                    yield return null;
                }
                int shakes = fx.DebugShakes - shakes0;
                // JAK-98: Gentle's final blow shakes the board once, 10 px, at contact (the plate's jolt stays off).
                var shakeLog = fx.DebugShakeLog.Where(x => x.at >= contact - 0.001f).ToList();
                if (jolted > 0) problems16a.Add($"the plate off home on {jolted} frames");
                if (shakeLog.Count != 1) problems16a.Add($"{shakeLog.Count} board shakes logged (want 1)");
                else
                {
                    if (Mathf.Abs(shakeLog[0].strength - 10) > 0.05f) problems16a.Add($"a shake of {shakeLog[0].strength:0.00} px (want 10)");
                    if (shakeLog[0].at - contact > 1 / 30f + 0.001f) problems16a.Add($"the shake {shakeLog[0].at - contact:0.000} s after contact");
                }
                if (endPhase != DefeatPhase.Still) problems16a.Add($"phase {endPhase} after 2.05 s");
                if (D(0).Look != DefeatLook.Gentle) problems16a.Add($"look {D(0).Look}");
                Report($"FB-16a Gentle: no jolt ({jolted} of {frames} frames off home), {shakes} shakes started ({string.Join(" ", shakeLog.Select(x => $"{x.strength:0.0} px at {x.at - contact:0.000} s"))}; want one of 10 px at contact), phase {endPhase} after 2.05 s, look {D(0).Look}"
                       + (problems16a.Count > 0 ? ": " + string.Join("; ", problems16a) : ""), problems16a.Count == 0);
                if (maxChips > 26) problems16b.Add($"{maxChips} chips live at once");
                if (chipsAt45 <= 0) problems16b.Add($"{chipsAt45} chips at 0.45 s");
                if (maxSparks > 0) problems16b.Add($"{maxSparks} sparks");
                var everyFourth = Enumerable.Range(0, 26).Select(k => 4 * k).ToList();
                var extra = drawn.Where(i => !everyFourth.Contains(i)).ToList();
                var missing = everyFourth.Where(i => !drawn.Contains(i)).ToList();
                if (extra.Count > 0) problems16b.Add($"chips drawn outside 0, 4, ..., 100: {string.Join(" ", extra.Take(10))}");
                if (missing.Count > 0) problems16b.Add($"chips of 0, 4, ..., 100 never drawn: {string.Join(" ", missing)}");
                if (ratioSamples == 0) problems16b.Add("no travel or size to compare with Bold's");
                else if (minRatio < 0.31f || maxRatio > 0.35f) problems16b.Add($"travel and size {minRatio:0.000}-{maxRatio:0.000} of Bold's (want 0.33)");
                if (shock == null) problems16b.Add("no shock ring");
                else
                {
                    if (maxRing > 133 || maxRing < 100) problems16b.Add($"the ring reaches {maxRing:0} (want Gentle's 132; Bold's is 257)");
                    if (Mathf.Abs(star - 48) > 0.5f) problems16b.Add($"the star's radius {star:0} (want Gentle's 48; Bold's is 166)");
                }
                Report($"FB-16b Gentle's debris: at most {maxChips} chips live (want 26 or fewer), {chipsAt45} at 0.45 s, {maxSparks} sparks; {drawn.Count} chips drawn (want 0, 4, ..., 100); "
                       + $"travel and size {(ratioSamples > 0 ? $"{minRatio:0.000}-{maxRatio:0.000}" : "-")} of Bold's over {ratioSamples} samples (want 0.33); ring {maxRing:0} (want 132), star {star:0} (want 48)"
                       + (problems16b.Count > 0 ? ": " + string.Join("; ", problems16b) : ""), problems16b.Count == 0);
                Display(bold);
            }

            // ==== The shots for the design comparison (Shatter.png, Comparison.png, Reduced.png) ======================================
            {
                var taken = new List<string>();
                IEnumerator At(int seat, float contact, float design)
                {
                    while (Time.unscaledTime < contact + design) yield return null;
                    _view.DebugDefeatAt(seat, design);
                }
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    yield return UseLayout(false);
                    LineUp();
                    // Bold: contact, mid, still.
                    Display(bold);
                    yield return StageLethal(0);
                    float contact = Time.unscaledTime;
                    yield return At(0, contact, 0.10f);
                    yield return Shot($"defeat-bold-contact-{w}x{h}"); taken.Add($"defeat-bold-contact-{w}x{h}");
                    yield return At(0, contact, 0.45f);
                    yield return Shot($"defeat-bold-mid-{w}x{h}"); taken.Add($"defeat-bold-mid-{w}x{h}");
                    yield return Until(() => Time.unscaledTime >= contact + 2.5f, 3);
                    yield return Shot($"defeat-bold-still-{w}x{h}"); taken.Add($"defeat-bold-still-{w}x{h}");
                    // Gentle: mid, still.
                    Display(gentle);
                    yield return StageLethal(0);
                    contact = Time.unscaledTime;
                    yield return At(0, contact, 0.45f);
                    yield return Shot($"defeat-gentle-mid-{w}x{h}"); taken.Add($"defeat-gentle-mid-{w}x{h}");
                    yield return Until(() => Time.unscaledTime >= contact + 2.5f, 3);
                    yield return Shot($"defeat-gentle-still-{w}x{h}"); taken.Add($"defeat-gentle-still-{w}x{h}");
                    Display(bold);
                    // Reduced motion: at the number's end + 0.1 s.
                    FxSettings.ReducedMotionOverride = true;
                    yield return StageLethal(0);
                    contact = Time.unscaledTime;
                    yield return Until(() => Time.unscaledTime > contact + 0.05f && _view.DebugLpNumbers(0).All(n => n.kind != "big"), 3);
                    yield return Wait(0.1f);
                    yield return Shot($"defeat-reduced-still-{w}x{h}"); taken.Add($"defeat-reduced-still-{w}x{h}");
                    FxSettings.ReducedMotionOverride = false;
                    yield return Wait(1.6f);
                }
                yield return Resize(1920, 1080);
                // The still state on the developer layout, with a partner, without hurt art, and the emblem.
                foreach (var kind in new[] { "dev", "tag", "nohurt", "emblem" })
                {
                    LineUp();
                    yield return UseLayout(kind == "dev");
                    if (kind == "tag") _view.SetPartner(0, "vera", "Vera");
                    if (kind == "nohurt") _view.SetPortrait(0, "adamancipator");
                    if (kind == "emblem") { _view.YourPoster = () => null; _view.SetPortrait(0, "you"); }
                    yield return StageLethal(0);
                    yield return Wait(2.5f);
                    yield return Shot($"defeat-still-{kind}-1920x1080"); taken.Add($"defeat-still-{kind}-1920x1080");
                }
                _view.YourPoster = null;
                yield return UseLayout(false);
                LineUp();
                yield return null;
                yield return Wait(0.5f);
                // Each shot on disk and not blank (F-6's test).
                var problems = new List<string>();
                foreach (var name in taken)
                {
                    var path = Path.Combine(folder, $"board-{name}.png");
                    if (!File.Exists(path)) { problems.Add($"{name}: no file"); continue; }
                    var tex = new Texture2D(2, 2);
                    try
                    {
                        if (!tex.LoadImage(File.ReadAllBytes(path))) { problems.Add($"{name}: not a PNG"); continue; }
                        var px = tex.GetPixels32();
                        double sum = 0, sum2 = 0;
                        int n = 0;
                        for (int i = 0; i < px.Length; i += 97)
                        {
                            double l = (0.299 * px[i].r + 0.587 * px[i].g + 0.114 * px[i].b) / 255.0;
                            sum += l; sum2 += l * l; n++;
                        }
                        double sd = Math.Sqrt(Math.Max(0, sum2 / n - (sum / n) * (sum / n)));
                        if (sd < 0.03) problems.Add($"{name}: blank (brightness sd {sd:0.000})");
                    }
                    finally { Destroy(tex); }
                }
                Report($"FB shots on disk and not blank ({taken.Count}: board-defeat-bold-contact/mid/still, gentle-mid/still, reduced-still at 3 sizes; still-dev/tag/nohurt/emblem at 1920x1080)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), taken.Count == 22 && problems.Count == 0);
            }
        }
    }
}

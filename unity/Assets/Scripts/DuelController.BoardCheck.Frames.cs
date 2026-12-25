using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Presentation;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s rows for the neon duelist frames (JAK-163, docs/dev/DUEL-FRAMES-SPEC-2026-12-24.md), after stage 3's,
    /// on staged boards of their own (the check's duel paused): F-1 the layer order, F-2 the four frame textures at their full
    /// 800 x 800, F-3 the glint on the active panel only and still in Reduced motion, F-4 every word inside the foreground, F-5
    /// the type floor in the developer layout, F-6 the shots for the design comparison, F-7 the plain frame drawn when the PNGs
    /// are missing, F-8 the LP digits' gradient, the plates' canvases and their scale, F-9 the grey portrait at 0 LP. They put back the window, the layout,
    /// Reduced motion, the tempo, the names and the portraits on every exit path. Each `-boardmutant` below breaks one row.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The frames' `-boardmutant` names and the rows each must fail.</summary>
        private static readonly (string name, string rows)[] BoardFrameMutantNames =
        {
            ("frameorder", "F-1"), ("nomask", "F-1"), ("nomirror", "F-1"), ("squash", "F-1"), ("facecentre", "F-1"),
            ("smallframes", "F-2"), ("glintboth", "F-3a"), ("glintreverse", "F-3a"), ("glintcalm", "F-3b"), ("calmmoves", "F-3c"),
            ("textout", "F-4"), ("nameslope", "F-4"), ("partnerwrap", "F-4"), ("badgecut", "F-4"), ("devfloor", "F-5"), ("whiteframes", "F-7"),
            ("nogradient", "F-8a"), ("oversort", "F-8b"), ("devscale", "F-8c"), ("colourdefeat", "F-9"),
        };

        private IEnumerator BoardFrameRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            var (names0, decks0) = _view.DebugNames;
            var namesBefore = (string[])names0.Clone();
            var decksBefore = (string[])decks0.Clone();
            var portraits0 = new[] { _view.PortraitId(0), _view.PortraitId(1) };
            var title0 = _view.YourTitle;
            _paused = true;
            var rows = Stage1Flat(BoardFrameBody(folder, report));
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
                    report($"F rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            _view.Fx.Tempo = tempo0;
            FxSettings.ReducedMotionOverride = reduced0;
            _view.DebugFramesMissing(false);
            _view.YourTitle = title0;
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            _view.Dialogs.SetHidden(hidden0);
            for (int p = 0; p < 2; p++)
            {
                _view.SetPlayerName(p, namesBefore[p], decksBefore[p]);
                _view.SetPartner(p, null);
                _view.SetPortrait(p, portraits0[p]);
            }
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
            report($"F rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0})", Screen.width == width0 && Screen.height == height0);
        }

        private IEnumerator BoardFrameBody(string folder, Action<string, bool> Report)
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
            const ushort Main1 = Ygo.Engine.Phase.Main1;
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
            _view.Dialogs.SetHidden(true);
            fx.Tempo = 1;
            FxSettings.ReducedMotionOverride = false;
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: F rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            // The design's line-up: Ryo against Ash (the opponent, seat 1, red, at the top; you blue at the bottom).
            _view.SetPlayerName(0, "Ash Hollow", "Infernity");
            _view.SetPlayerName(1, "Ryo", "Classic");
            _view.SetPortrait(0, "infernity");
            _view.SetPortrait(1, "rookie-ryo");
            yield return UseLayout(false);
            yield return Resize(1920, 1080);
            yield return Begin(0, 8000, 8000);

            // ==== F-1: back to front: rear frame, active light, the portrait's clip, hit light, partner, front frame, glint, words ====
            {
                var problems = new List<string>();
                string seen = "";
                string[] order = { "FrameRear", "ActiveGlow", "PortraitClip", "HitGlow", "Partner", "FrameFront", "Glint", "LowGlow", "Name", "TurnTag", "LPTag", "LP", "Change", "Segment0", "Segment7", "Deck", "TitleRoot" };
                for (int p = 0; p < 2; p++)
                {
                    var layers = _view.DebugPlateLayers(p);
                    var at = order.Select(n => layers.IndexOf(n)).ToList();
                    for (int i = 0; i < order.Length; i++)
                    {
                        if (at[i] < 0) problems.Add($"plate {p}: no {order[i]}");
                        else if (i > 0 && at[i - 1] >= 0 && at[i] < at[i - 1]) problems.Add($"plate {p}: {order[i]} ({at[i]}) before {order[i - 1]} ({at[i - 1]})");
                    }
                    // The portrait's container lives in the clip, and the mood light behind the face in it.
                    if (!layers.Contains("PortraitClip/Portrait")) problems.Add($"plate {p}: the portrait is not inside the clip");
                    if (p == 0) seen = string.Join(" < ", layers.Where(l => order.Contains(l) || l.StartsWith("PortraitClip/")));
                    // The face: masked by the clip, the opponent's (seat 1) mirrored and yours not, its texture's shape kept, and
                    // centred at x 195 on yours, 205 (mirrored about the plate, as plate.js draws it) on theirs.
                    if (_view.DebugPortrait(p) is not { } face) { problems.Add($"plate {p}: no portrait"); continue; }
                    if (!face.masked) problems.Add($"plate {p}: the portrait's clip has no mask");
                    if (p == 1 ? face.scaleX >= 0 : face.scaleX <= 0) problems.Add($"plate {p}: the portrait's x scale is {face.scaleX:0.##} (want it {(p == 1 ? "mirrored" : "not mirrored")})");
                    if (Mathf.Abs(face.drawnAspect / face.textureAspect - 1) > 0.01f) problems.Add($"plate {p}: the portrait drawn {face.drawnAspect:0.000} high a unit wide, its art {face.textureAspect:0.000}");
                    float wantX = p == 1 ? 205 : 195;
                    if (Mathf.Abs(face.centreX - wantX) > 0.5f) problems.Add($"plate {p}: the portrait centred at x {face.centreX:0.0} (want {wantX})");
                    seen += $"; plate {p} face x {face.centreX:0} scale {face.scaleX:0} aspect {face.drawnAspect:0.000}";
                }
                Report($"F-1 the layers back to front, both plates ({seen})" + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : ""), problems.Count == 0);
            }

            // ==== F-2: the four frames, each at its full 800 x 800, bilinear, clamped, its seat's colour, drawn at 400 x 400 ====
            {
                var problems = new List<string>();
                var seen = new List<string>();
                for (int p = 0; p < 2; p++)
                    foreach (bool front in new[] { false, true })
                    {
                        var (tex, size, at, raycast) = _view.DebugFrameLayer(p, front);
                        string want = $"duel frame {(p == 1 ? "red" : "blue")}-{(front ? "front" : "rear")}";
                        var drawn = _view.DebugFrameDrawn(p, front);
                        if (!drawn.picture || drawn.fallback) problems.Add($"plate {p} {(front ? "front" : "rear")}: picture drawn {drawn.picture}, fallback {drawn.fallback}");
                        if (tex is not Texture2D t) { problems.Add($"plate {p} {(front ? "front" : "rear")}: no texture"); continue; }
                        seen.Add($"{t.name.Replace("duel frame ", "")} {t.width}x{t.height} {t.format} {t.filterMode}");
                        if (t.name != want) problems.Add($"plate {p}: {t.name} (want {want})");
                        if (t.width != DuelFrames.Size || t.height != DuelFrames.Size) problems.Add($"{t.name} {t.width}x{t.height}");
                        if (t.filterMode != FilterMode.Bilinear || t.wrapMode != TextureWrapMode.Clamp) problems.Add($"{t.name} {t.filterMode}/{t.wrapMode}");
                        // (LoadImage gives a PNG ARGB32: 8 bits a channel, its alpha kept.)
                        if (t.format != TextureFormat.ARGB32 && t.format != TextureFormat.RGBA32) problems.Add($"{t.name} format {t.format} (no alpha?)");
                        if (t.mipmapCount < 2) problems.Add($"{t.name} has no mipmaps");
                        if (size != new Vector2(400, 400) || at != Vector2.zero) problems.Add($"{t.name} drawn {size} at {at}");
                        if (raycast) problems.Add($"{t.name} takes the pointer");
                    }
                Report($"F-2 the four frames at full size, each its seat's ({string.Join(", ", seen)})" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""),
                    problems.Count == 0 && seen.Count == 4);
            }

            // ==== F-3a: the glint runs along the active panel's seam (once in ~3.45 s, fading at the ends); none on the other ====
            {
                var problems = new List<string>();
                string note = "";
                foreach (int active in new[] { 0, 1 })
                {
                    yield return Begin(active, 8000, 8000);
                    yield return null;
                    int other = 1 - active, otherShown = 0, frames = 0;
                    var xs = new List<float>();
                    var ts = new List<float>();
                    float offSeam = 0, aMin = 1, aMax = 0;
                    bool shot = false;
                    for (var until = Time.unscaledTime + 1.6f; Time.unscaledTime < until; frames++)
                    {
                        yield return null;
                        var g = _view.DebugGlint(active);
                        if (_view.DebugGlint(other).shown) otherShown++;
                        if (!g.shown) continue;
                        xs.Add(g.at.x);
                        ts.Add(Time.unscaledTime);
                        aMin = Mathf.Min(aMin, g.alpha);
                        aMax = Mathf.Max(aMax, g.alpha);
                        // On the seam from (15, 198) to (346, 227) (plate units, top-left): y follows x.
                        float u = (g.at.x - (15 - 200)) / 331f, y = 200 - (198 + 29 * u);
                        offSeam = Mathf.Max(offSeam, Mathf.Abs(g.at.y - y));
                        // The shot: the first frame the glint is near its brightest (mid-seam).
                        if (active == 0 && !shot && g.alpha > 0.78f) { shot = true; yield return Shot("frames-glint-1920x1080"); }
                    }
                    // Signed: left to right, from the seam's start (15, 198) toward its end (346, 227); the wrap back to the start
                    // (a jump of ~330) is left out.
                    // Against the time that passed between those samples: 331 units in 3.45 s (plate.js 0.29 a second).
                    float travel = 0, expected = 0;
                    for (int i = 1; i < xs.Count; i++)
                    {
                        float d = xs[i] - xs[i - 1];
                        if (Mathf.Abs(d) >= 200) continue;
                        travel += d;
                        expected += (ts[i] - ts[i - 1]) * 331f * 0.29f;
                    }
                    note += $"plate {active} active: glint on {xs.Count} of {frames} frames, travelled {travel:0} of {expected:0} expected left to right, alpha {aMin:0.00}-{aMax:0.00}, off the seam {offSeam:0.0}; plate {other} glint on {otherShown} frames; ";
                    if (xs.Count < frames / 2) problems.Add($"plate {active}: glint on {xs.Count} of {frames} frames");
                    // Left to right at the design's speed (within 15%), over at least 60 units of seam.
                    if (expected < 60 || travel < 0.85f * expected || travel > 1.15f * expected)
                        problems.Add($"plate {active}: glint travelled {travel:0} (want {expected:0}, left to right)");
                    if (offSeam > 2) problems.Add($"plate {active}: glint {offSeam:0.0} off the seam");
                    if (otherShown > 0) problems.Add($"plate {other} (not active): glint on {otherShown} frames");
                    if (active == 0 && !shot) yield return Shot("frames-glint-1920x1080");
                }
                Report($"F-3a the glint runs along the active panel's seam only ({note.TrimEnd(' ', ';')})" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== F-3b: Reduced motion: the glint holds still on the active panel (a steady mark), nothing on the other ====
            {
                FxSettings.ReducedMotionOverride = true;
                yield return Begin(0, 8000, 8000);
                yield return null;
                var first = _view.DebugGlint(0);
                float moved = 0;
                int otherShown = 0, frames = 0;
                for (var until = Time.unscaledTime + 1.0f; Time.unscaledTime < until; frames++)
                {
                    yield return null;
                    var g = _view.DebugGlint(0);
                    moved = Mathf.Max(moved, Vector2.Distance(g.at, first.at));
                    if (_view.DebugGlint(1).shown) otherShown++;
                }
                Report($"F-3b Reduced motion: the glint stays still on the active panel (shown {first.shown}, alpha {first.alpha:0.00}, moved {moved:0.0} over {frames} frames), none on the other ({otherShown} frames)",
                    first.shown && moved < 0.5f && otherShown == 0);
                yield return Shot("frames-calm-1920x1080");
                FxSettings.ReducedMotionOverride = false;
            }

            // ==== F-3c: Reduced motion holds every other panel motion still: a hit to 800 (jolt, beat, low glow), a heal, two moods ====
            {
                FxSettings.ReducedMotionOverride = true;
                yield return Begin(0, 8000, 8000);
                _view.DebugLifePointChange(0, 800, LpChange.Battle);
                _view.DebugLifePointChange(1, 9500, LpChange.Gain);
                _view.React(0, "hit", "");
                _view.React(1, "summon", "");
                yield return null;
                yield return null;
                var first = new[] { _view.DebugPanelMotion(0), _view.DebugPanelMotion(1) };
                var moved = new Dictionary<string, float>();
                void Track(string what, float d) => moved[what] = Mathf.Max(moved.TryGetValue(what, out var m) ? m : 0, d);
                int frames = 0;
                for (var until = Time.unscaledTime + 1.2f; Time.unscaledTime < until; frames++)
                {
                    yield return null;
                    for (int p = 0; p < 2; p++)
                    {
                        var a = first[p];
                        var b = _view.DebugPanelMotion(p);
                        Track($"plate {p} active light", Mathf.Abs(b.active - a.active));
                        Track($"plate {p} low glow", Mathf.Abs(b.low - a.low));
                        Track($"plate {p} hit/heal flash", Mathf.Abs(b.hit - a.hit) + b.hit);
                        Track($"plate {p} mood flash", Mathf.Abs(b.mood - a.mood));
                        Track($"plate {p} LP beat", Mathf.Abs(b.lpScale - 1));
                        Track($"plate {p} shake", (b.plateAt - a.plateAt).magnitude);
                        Track($"plate {p} face shake", (b.faceAt - a.faceAt).magnitude);
                        Track($"plate {p} face lean", Mathf.Abs(Mathf.Abs(b.faceScale.x) - 1) + Mathf.Abs(b.faceScale.y - 1));
                    }
                }
                var bad = moved.Where(kv => kv.Value > 0.002f).Select(kv => $"{kv.Key} {kv.Value:0.###}").ToList();
                bool low0 = first[0].low >= 0;
                Report($"F-3c Reduced motion holds the active light, low glow, hit and heal flashes, LP beat, shake, mood flash and lean still ({frames} frames, low glow up {low0})"
                       + (bad.Count > 0 ? ": " + string.Join("; ", bad) : ""), bad.Count == 0 && low0 && frames > 10);
                FxSettings.ReducedMotionOverride = false;
            }

            // ==== F-4: every word on the foreground's dark face: 3 window sizes, both layouts, a chip and a low tag up ==============
            {
                var problems = new List<string>();
                int measured = 0;
                var baselines = "";
                var badges = new HashSet<string>();
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        foreach (int lp in new[] { 8000, 800 })
                        {
                            // Long names (yours on the active plate, theirs on the idle one, up to the slanted edge), your equipped
                            // title, and a partner with a long name on theirs.
                            _view.SetPlayerName(0, "Commander Alma Sotelo", lp == 800 ? "Infernity Burn Turbo Control Deluxe" : "Infernity");
                            _view.SetPlayerName(1, lp == 800 ? "Commander Alma Sotelo" : "Ryo", "Classic");
                            _view.YourTitle = () => "Champion of the Long Road";
                            _view.SetPortrait(0, "you");
                            _view.SetPartner(1, "vera", "Hangar Chief Bea");
                            // Your partner on duty on your plate (you wait in the round badge): the badge names them.
                            _view.SetPartner(0, "vera", "Vera");
                            // (A staged low LP comes as a change from 8,000: a snap would make it the bar's full length.)
                            yield return Begin(0, 8000, 8000);
                            if (lp != 8000) { _view.DebugLifePointChange(0, lp, LpChange.Cost); yield return Wait(1.4f); }
                            _view.LandHit(0, DuelEventKind.Damage, 2500, LpChange.Battle);
                            _view.LandHit(1, DuelEventKind.Recover, 1500, LpChange.Gain);
                            yield return null;
                            Canvas.ForceUpdateCanvases();
                            // The badge keeps "'S TURN" whole: the name is shortened ("COMMAND…'S TURN"), never the word TURN. (The
                            // developer layout's 0.6 plates hold the floor size in fewer letters: one at least.)
                            var badgeWords = _view.DebugTurnWords(0);
                            badges.Add(badgeWords);
                            if (!badgeWords.EndsWith("'S TURN", StringComparison.Ordinal) || !badgeWords.StartsWith(dev ? "C" : "COMM", StringComparison.Ordinal))
                                problems.Add($"{w}x{h} {(dev ? "dev" : "play")} LP {lp}: the badge reads \"{badgeWords}\" (want the partner's name, shortened if need be, then 'S TURN)");
                            for (int p = 0; p < 2; p++)
                            {
                                var face = _view.DebugForeground(p);
                                foreach (var t in _view.DebugPanelWords(p))
                                {
                                    // The partner's name and your title sit over the portrait by design (not on the foreground): one line
                                    // each, inside the plate.
                                    if (t.name == "Words" || t.name == "PartnerName" || t.transform.parent?.name == "Partner")
                                    {
                                        measured++;
                                        var g = BoardView.GlyphRect(t);
                                        var plateRect = _view.DebugFrameRect(p);
                                        if (t.cachedTextGenerator.lineCount != 1)
                                            problems.Add($"{w}x{h} {(dev ? "dev" : "play")} plate {p}: \"{t.text}\" ({t.transform.parent?.name}/{t.name}) on {t.cachedTextGenerator.lineCount} lines");
                                        if (g.xMin < plateRect.xMin - 1 || g.xMax > plateRect.xMax + 1 || g.yMin < plateRect.yMin - 1 || g.yMax > plateRect.yMax + 1)
                                            problems.Add($"{w}x{h} {(dev ? "dev" : "play")} plate {p}: \"{t.text}\" ({t.transform.parent?.name}/{t.name}) {Fmt(g)} leaves the plate {Fmt(plateRect)}");
                                        continue;
                                    }
                                    measured++;
                                    if (t.cachedTextGenerator.vertexCount == 0)
                                        problems.Add($"{w}x{h} {(dev ? "dev" : "play")} plate {p} LP {lp}: \"{t.text}\" ({t.name}) draws nothing (no room for its line?)");
                                    var r = BoardView.GlyphRect(t);
                                    var outside = new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax) }
                                        .Where(c => !InsideConvex(face, c, 1f)).ToList();
                                    if (outside.Count > 0)
                                        problems.Add($"{w}x{h} {(dev ? "dev" : "play")} plate {p} LP {lp}: \"{t.text}\" ({t.name}) {Fmt(r)} leaves the foreground");
                                }
                            }
                            if (lp == 800 && (w, h) is (1920, 1080) or (1280, 720)) yield return Shot($"frames-longname-{(dev ? "dev" : "play")}-{w}x{h}");
                            if (w == 1920 && !dev && lp == 8000)
                            {
                                // The words against the design's points (top-left plate units): baselines from the glyphs' bottoms.
                                var plate = _view.DebugPanelWords(0).Where(t => t.transform.parent?.name != "Partner" && t.name != "PartnerName").GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                                float Bottom(string n) => plate.TryGetValue(n, out var t) ? 200 - (BoardView.GlyphRect(t).yMin - _view.DebugFrameRect(0).center.y) / (_view.DebugFrameRect(0).height / 400f) : float.NaN;
                                float Left(string n) => plate.TryGetValue(n, out var t) ? 200 + (BoardView.GlyphRect(t).xMin - _view.DebugFrameRect(0).center.x) / (_view.DebugFrameRect(0).width / 400f) : float.NaN;
                                baselines = $"name ({Left("Name"):0}, {Bottom("Name"):0}) want (36, 263); LP ({Left("LP"):0}, {Bottom("LP"):0}) want (81, 318); LP tag ({Left("LPTag"):0}, {Bottom("LPTag"):0}) want (38, 309); deck ({Left("Deck"):0}, {Bottom("Deck"):0}) want (72, 364 less its descender)";
                                Debug.Log($"board check: note F-4 baselines at 1920x1080 (glyph left and bottom, plate units): {baselines}");
                            }
                        }
                    }
                }
                _view.SetPlayerName(0, "Ash Hollow", "Infernity");
                _view.SetPlayerName(1, "Ryo", "Classic");
                _view.YourTitle = null;
                _view.SetPortrait(0, "infernity");
                _view.SetPartner(1, null);
                _view.SetPartner(0, null);
                Report($"F-4 every word of both panels on the foreground's dark face, the title and partner on one line inside the plate, the turn badge's \"'S TURN\" whole ({string.Join(" / ", badges)}): 3 window sizes, both layouts, with a chip, \"! LOW\", long names and a long deck name ({measured} words measured)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) + (problems.Count > 6 ? $"; and {problems.Count - 6} more" : "") : ""),
                    problems.Count == 0 && measured >= 3 * 2 * 2 * 2 * 5);
            }

            // ==== F-5: the developer layout's 0.6 plates draw every word at the type floor or more (title, partner and chip up) ===========
            {
                var problems = new List<string>();
                int measured = 0;
                foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    yield return UseLayout(true);
                    _view.YourTitle = () => "Champion of the Long Road and Every Night Market";
                    _view.SetPortrait(0, "you");
                    _view.SetPartner(1, "vera", "Vera");
                    _view.SetPlayerName(0, "Wilhelmina Bartholomew Featherstonehaughs-Montgomery", "Infernity Burn Turbo Control Deluxe");
                    yield return Begin(0, 800, 8000);
                    _view.LandHit(0, DuelEventKind.Damage, 2500, LpChange.Battle);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    for (int p = 0; p < 2; p++)
                        foreach (var t in _view.DebugPanelWords(p))
                        {
                            if (Typography.IsHero(t)) continue; // the LP number keeps its own size
                            measured++;
                            if (t.cachedTextGenerator.vertexCount == 0) problems.Add($"{w}x{h} plate {p} \"{t.text}\" ({t.name}) draws nothing");
                            float rel = t.canvas != null && t.canvas.rootCanvas.transform.lossyScale.y > 0 ? t.rectTransform.lossyScale.y / t.canvas.rootCanvas.transform.lossyScale.y : 1;
                            var gen = t.cachedTextGenerator;
                            float size = (t.resizeTextForBestFit && gen.fontSizeUsedForBestFit > 0 ? gen.fontSizeUsedForBestFit / Mathf.Max(0.0001f, t.pixelsPerUnit) : t.fontSize) * rel;
                            if (size < UiTheme.Floor - 0.01f) problems.Add($"{w}x{h} plate {p} \"{t.text}\" ({t.name}) at {size:0.0}");
                        }
                    if (w == 1280) yield return Shot("frames-dev-1280x720");
                }
                _view.SetPartner(1, null);
                Report($"F-5 the developer layout's plates (0.6) draw every word at {UiTheme.Floor} or more at 1080, title, partner and chip up ({measured} words)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : ""), problems.Count == 0 && measured >= 2 * 8);
            }

            // ==== F-6: the shots for the design comparison (Preview.png, Duel.png, Damage.png, Critical.png) ==========================
            {
                yield return UseLayout(false);
                _view.YourTitle = null;
                _view.SetPlayerName(0, "Ash Hollow", "Infernity");
                _view.SetPlayerName(1, "Ryo", "Classic");
                _view.SetPortrait(0, "infernity");
                _view.SetPortrait(1, "rookie-ryo");
                var taken = new List<string>();
                string damageBadge = "";
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    yield return Begin(0, 8000, 8000);
                    yield return Wait(0.6f);
                    yield return Shot($"frames-duel-{w}x{h}"); taken.Add($"frames-duel-{w}x{h}");
                    // A hit on you (5500 after 2500), Vera waiting as your partner, "YOUR TURN" (Damage.png: you're on duty).
                    _view.SetPlayerName(0, "You", "Infernity");
                    _view.SetPartner(0, "vera", "Vera");
                    yield return Begin(0, 8000, 8000);
                    _view.Render(StageBoard(4, 0, Main1, 5500, 8000, why0: LpChange.Battle), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2500) });
                    yield return Wait(1.6f);
                    if (w == 1920) damageBadge = _view.DebugTurnWords(0);
                    yield return Shot($"frames-damage-{w}x{h}"); taken.Add($"frames-damage-{w}x{h}");
                    _view.SetPartner(0, null);
                    // Their turn: Vera at the top, you (Ryo) at 800, in danger.
                    _view.SetPlayerName(1, "Vera", "Warriors");
                    _view.SetPortrait(1, "vera");
                    _view.SetPlayerName(0, "Ryo", "Classic");
                    _view.SetPortrait(0, "rookie-ryo");
                    yield return Begin(1, 8000, 8000);
                    _view.DebugLifePointChange(0, 800, LpChange.Battle);
                    yield return Wait(2.2f);
                    yield return Shot($"frames-critical-{w}x{h}"); taken.Add($"frames-critical-{w}x{h}");
                    // At 0: grey and cracked.
                    yield return Begin(1, 0, 8000);
                    yield return Wait(0.3f);
                    yield return Shot($"frames-defeat-{w}x{h}"); taken.Add($"frames-defeat-{w}x{h}");
                    _view.SetPlayerName(0, "Ash Hollow", "Infernity");
                    _view.SetPortrait(0, "infernity");
                    _view.SetPlayerName(1, "Ryo", "Classic");
                    _view.SetPortrait(1, "rookie-ryo");
                }
                // Each shot on disk and not blank: its pixels' brightness varies (a flat or empty capture doesn't).
                yield return null;
                yield return Wait(0.5f);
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
                if (damageBadge != "YOUR TURN") problems.Add($"the damage shot's badge reads \"{damageBadge}\" (want YOUR TURN, as Damage.png)");
                Report($"F-6 the comparison shots on disk and not blank (board-frames-duel/damage/critical/defeat at 1920x1080, 1280x720, 1280x800: {taken.Count}; damage badge \"{damageBadge}\")"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), taken.Count == 12 && problems.Count == 0);
            }

            // ==== F-7: no frame PNGs (a missing or unreadable file): each layer draws its plain dark frame, never a white quad =========
            {
                yield return Resize(1920, 1080);
                _view.DebugFramesMissing(true);
                yield return Begin(0, 8000, 8000);
                yield return Wait(0.3f);
                yield return new WaitForEndOfFrame();
                var cap = ScreenCapture.CaptureScreenshotAsTexture();
                var problems = new List<string>();
                string note = "";
                try
                {
                    float sx = cap.width / (float)Screen.width, sy = cap.height / (float)Screen.height;
                    for (int p = 0; p < 2; p++)
                    {
                        foreach (bool front in new[] { false, true })
                        {
                            var (picture, fallback) = _view.DebugFrameDrawn(p, front);
                            if (picture || !fallback) problems.Add($"plate {p} {(front ? "front" : "rear")}: picture drawn {picture}, fallback {fallback}");
                        }
                        // The foreground's face, sampled on a grid (between the words): dark, as the design's own fallback is.
                        var face = _view.DebugForeground(p);
                        var lum = new List<float>();
                        var min = face.Aggregate(Vector2.positiveInfinity, Vector2.Min);
                        var max = face.Aggregate(Vector2.negativeInfinity, Vector2.Max);
                        for (float x = min.x; x <= max.x; x += (max.x - min.x) / 24)
                            for (float y = min.y; y <= max.y; y += (max.y - min.y) / 12)
                            {
                                if (!InsideConvex(face, new Vector2(x, y), -4)) continue;
                                var c = cap.GetPixel(Mathf.Clamp((int)(x * sx), 0, cap.width - 1), Mathf.Clamp((int)(y * sy), 0, cap.height - 1));
                                lum.Add(0.299f * c.r + 0.587f * c.g + 0.114f * c.b);
                            }
                        lum.Sort();
                        float median = lum.Count > 0 ? lum[lum.Count / 2] : 1;
                        note += $"plate {p} face median brightness {median:0.00} ({lum.Count} points); ";
                        if (lum.Count < 40 || median > 0.3f) problems.Add($"plate {p}: the foreground is not dark (median {median:0.00} of {lum.Count} points)");
                        foreach (var t in _view.DebugPanelWords(p))
                            if (t.cachedTextGenerator.vertexCount == 0) problems.Add($"plate {p}: \"{t.text}\" draws nothing");
                    }
                }
                finally { Destroy(cap); }
                yield return Shot("frames-fallback-1920x1080");
                _view.DebugFramesMissing(false);
                yield return null;
                Report($"F-7 with no frame PNGs both plates draw their plain dark frame, the words readable on it ({note.TrimEnd(' ', ';')})"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== F-8a: the LP digits' gradient is drawn: the side's lens to its light, peach to red when low, grey at 0 =========
            {
                var problems = new List<string>();
                string seen = "";
                bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;
                void Expect(int p, string when, string top, string bottom)
                {
                    var (on, t, b) = _view.DebugLpGradient(p);
                    seen += $"plate {p} {when} {(on ? "on" : "OFF")} #{ColorUtility.ToHtmlStringRGB(t)}-#{ColorUtility.ToHtmlStringRGB(b)}; ";
                    if (!on) problems.Add($"plate {p} {when}: the gradient is off");
                    if (!Near(t, Ui.Hex(top)) || !Near(b, Ui.Hex(bottom))) problems.Add($"plate {p} {when}: #{ColorUtility.ToHtmlStringRGB(t)} to #{ColorUtility.ToHtmlStringRGB(b)} (want {top} to {bottom})");
                }
                yield return Resize(1920, 1080);
                yield return Begin(0, 8000, 8000);
                Expect(0, "8000", "#D9FFFF", "#75EFFF"); // blue: lens to light
                Expect(1, "8000", "#FFE0BB", "#FF9294"); // red
                _view.DebugLifePointChange(0, 800, LpChange.Cost);
                yield return Wait(1.4f);
                Expect(0, "800", "#FFE6CD", "#FF5F73");
                yield return Begin(0, 0, 8000);
                Expect(0, "0", "#D9E0EC", "#8E9AB2");
                Report($"F-8a the LP digits' gradient is on, in each state's colours ({seen.TrimEnd(' ', ';')})" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== F-8b: each plate has its own canvas, and nothing in a plate sorts on its own (it draws in its place) ==========
            {
                var problems = new List<string>();
                for (int p = 0; p < 2; p++)
                {
                    var (canvas, sorting) = _view.DebugPlateCanvases(p);
                    if (canvas == null) problems.Add($"plate {p}: no canvas of its own");
                    else if (canvas.overrideSorting) problems.Add($"plate {p}: its canvas overrides sorting (order {canvas.sortingOrder})");
                    foreach (var c in sorting) problems.Add($"plate {p}: {c} overrides sorting");
                }
                Report("F-8b both plates have their own canvas and none of their canvases overrides sorting" + (problems.Count > 0 ? ": " + string.Join("; ", problems.Distinct()) : ""), problems.Count == 0);
            }

            // ==== F-8c: the plates' scale: 1 in the play layout, 0.6 in the developer layout ===================================
            {
                var scales = new List<string>();
                bool ok = true;
                foreach (bool dev in new[] { false, true, false })
                {
                    yield return UseLayout(dev);
                    yield return null;
                    for (int p = 0; p < 2; p++)
                    {
                        float scale = _view.DebugPlateScale(p), want = dev ? 0.6f : 1f;
                        scales.Add($"{(dev ? "dev" : "play")} plate {p} {scale:0.###}");
                        if (Mathf.Abs(scale - want) > 0.001f) ok = false;
                    }
                }
                Report($"F-8c the plates are drawn at 1 in the play layout and 0.6 in the developer layout ({string.Join(", ", scales)})", ok);
            }

            // ==== F-9: at 0 LP the portrait is drawn grey: its colour's saturation, read back from the screen, near 0 ==============
            {
                FxSettings.ReducedMotionOverride = true; // (no hit flash over the face)
                yield return UseLayout(false);
                yield return Resize(1920, 1080);
                _view.SetPlayerName(0, "Ash Hollow", "Infernity");
                _view.SetPortrait(0, "infernity");
                // The face and hair on your plate (plate.js units, top-left), left of the defeat crack (x 214 and right).
                var stats = new Dictionary<int, (float median, float mean, int n)>();
                var facePoints = new List<Vector2>();
                for (float x = 135; x <= 210; x += 2.5f)
                    for (float y = 40; y <= 140; y += 2.5f)
                        facePoints.Add(new Vector2(x, y));
                foreach (int lp in new[] { 8000, 0 })
                {
                    yield return Begin(0, lp, 8000); // your plate lit (the idle one is drawn at 0.8 over the mat)
                    yield return Wait(0.4f);
                    if (lp == 0) yield return Shot("frames-defeat-grey-1920x1080");
                    yield return new WaitForEndOfFrame();
                    var cap = ScreenCapture.CaptureScreenshotAsTexture();
                    try { stats[lp] = ScreenSaturation(cap, 0, facePoints); }
                    finally { Destroy(cap); }
                }
                var healthy = stats[8000];
                var defeat = stats[0];
                bool ok = defeat.n >= 200 && healthy.n >= 200 && defeat.median < 0.05f && healthy.median > 0.15f && defeat.median < 0.25f * healthy.median;
                Report($"F-9 at 0 LP the portrait is drawn grey (saturation on screen: median {defeat.median:0.000}, mean {defeat.mean:0.000} of {defeat.n} points; at 8,000 median {healthy.median:0.000}, mean {healthy.mean:0.000} of {healthy.n})", ok);
                FxSettings.ReducedMotionOverride = false;
            }
        }

        /// <summary>
        /// The HSV saturation read back from a screen capture at plate points of <paramref name="seat"/>'s plate (plate.js units,
        /// top-left): the median, the mean and how many points were bright enough to have a hue (max channel above 0.12). With
        /// none, 1 and 1 (F-9; JAK-23's FB-3, FB-8 and FB-9 reuse it).
        /// </summary>
        private (float median, float mean, int n) ScreenSaturation(Texture2D cap, int seat, IReadOnlyList<Vector2> platePoints)
        {
            var sat = new List<float>();
            float sx = cap.width / (float)Screen.width, sy = cap.height / (float)Screen.height;
            for (int i = 0; i < platePoints.Count; i++)
            {
                var at = _view.DebugPlatePoint(seat, platePoints[i].x, platePoints[i].y);
                var c = cap.GetPixel(Mathf.Clamp((int)(at.x * sx), 0, cap.width - 1), Mathf.Clamp((int)(at.y * sy), 0, cap.height - 1));
                float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                if (max > 0.12f) sat.Add((max - min) / max); // HSV saturation (too dark a pixel has no reliable hue)
            }
            sat.Sort();
            return (sat.Count > 0 ? sat[sat.Count / 2] : 1, sat.Count > 0 ? sat.Average() : 1, sat.Count);
        }

        /// <summary>Whether <paramref name="point"/> lies inside the convex polygon <paramref name="poly"/> (either winding), within <paramref name="tol"/>.</summary>
        private static bool InsideConvex(Vector2[] poly, Vector2 point, float tol)
        {
            float sign = 0;
            for (int i = 0; i < poly.Length; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Length];
                var edge = b - a;
                float cross = edge.x * (point.y - a.y) - edge.y * (point.x - a.x);
                float dist = cross / Mathf.Max(0.0001f, edge.magnitude); // signed distance from the edge's line
                if (sign == 0)
                {
                    // The polygon's winding, from its centroid.
                    var c = poly.Aggregate(Vector2.zero, (s, v) => s + v) / poly.Length;
                    sign = Mathf.Sign(edge.x * (c.y - a.y) - edge.y * (c.x - a.x));
                }
                if (dist * sign < -tol) return false;
            }
            return true;
        }
    }
}

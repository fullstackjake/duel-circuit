#if ENABLE_INPUT_SYSTEM
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-padcheck`'s marker rows (JAK-97, gold means "you can act"): rows 100 to 109 (the design note's N1 to N10, N1 and N2 sharing row 100; 109 a picked decision row losing no line). The pad frame
    /// is a white double frame (five 2 px bands) with the gold diamond; list highlights wear the same frame; empty zone frames
    /// are neutral; legal targets wear a "Pick" tag and picked ones "✓ Picked". Rows 100 to 103 run on the check's test panel,
    /// 104 on the duel board's mat; 105 to 108 in the board rows (DuelController.PadCheck.Board). `-padmutant &lt;name&gt;`
    /// switches one of these features off (<see cref="PadMarkerMutants"/>), to show the row that must fail does.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>What the panel's marker rows need from -padcheck's run.</summary>
        private sealed class PadMarkerKit
        {
            public Action<string, bool> Report = null!;
            public Func<int, IEnumerator> Frames = null!;
            public Func<RectTransform, IEnumerator> FocusOn = null!;
            public Func<string, IEnumerator> Shot = null!;
            public Action<PadKind> Kind = null!;
            public RectTransform Gold = null!, Dark = null!, Root = null!, Row = null!;
        }

        /// <summary>The marker's mutants (`-padmutant`), each switching one feature off; and the row that must fail without it.</summary>
        private static readonly (string name, string row)[] PadMarkerMutantNames =
        {
            ("goldframe", "100"), ("whitediamond", "100"), ("noedge", "101"), ("nolines", "102"), ("oldmark", "103"), ("goldzones", "104"),
            ("neutralplace", "105"), ("notags", "106"), ("oldpicked", "107"), ("pulsemotion", "108"), ("nosnap", "102"), ("notickroom", "109"),
        };

        private static void PadMarkerMutants(string mutant)
        {
            PadFocus.DebugGoldFrame = mutant == "goldframe";
            PadFocus.DebugWhiteDiamond = mutant == "whitediamond";
            PadFocus.DebugNoEdge = mutant == "noedge";
            PadFocus.DebugNoLines = mutant == "nolines";
            FocusMark.DebugOldLook = mutant == "oldmark";
            Playmat.DebugGoldZones = mutant == "goldzones";
            BoardView.DebugNeutralPlace = mutant == "neutralplace";
            BoardView.DebugNoPickTags = mutant == "notags";
            BoardView.DebugOldPicked = mutant == "oldpicked";
            PromptPanel.DebugNoTick = mutant == "oldpicked";
            BoardView.DebugPulseMotion = mutant == "pulsemotion";
            FocusMarkSnap.DebugNoSnap = mutant == "nosnap";
            PromptPanel.DebugNoTickRoom = mutant == "notickroom";
            if (PadMarkerMutantNames.Any(m => m.name == mutant)) Debug.Log($"pad check: MUTANT \"{mutant}\" (one marker feature off for this run: row {PadMarkerMutantNames.First(m => m.name == mutant).row} must fail)");
        }

        // ---- Colour maths (WCAG 2) ----------------------------------------------------------------------------------------
        private static float Lin(float c) => c <= 0.03928f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        private static float Lum(Color c) => 0.2126f * Lin(c.r) + 0.7152f * Lin(c.g) + 0.0722f * Lin(c.b);
        private static float Contrast(Color a, Color b) { float la = Lum(a), lb = Lum(b); return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f); }
        /// <summary>A colour with its alpha laid over an opaque surface (sRGB values blended, as the game's Gamma colour space does).</summary>
        private static Color Over(Color c, Color surface) => new Color(c.r * c.a + surface.r * (1 - c.a), c.g * c.a + surface.g * (1 - c.a), c.b * c.a + surface.b * (1 - c.a), 1);
        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>
        /// One scan line of rendered pixels (a screenshot of the frame drawn, read back), from <paramref name="x0"/> to
        /// <paramref name="x1"/> at <paramref name="y"/> (screen pixels): each pixel as D (dark: every channel at most 0x40),
        /// W (white: every channel at least 0xF0) or . (anything else), and the runs.
        /// </summary>
        private static (string pixels, string runs, List<Color32> colours) ScanLine(Texture2D shot, float x0, float x1, float y)
        {
            float sx = shot.width / (float)Screen.width, sy = shot.height / (float)Screen.height;
            int py = Mathf.Clamp(Mathf.FloorToInt(y * sy), 0, shot.height - 1);
            int a = Mathf.Clamp(Mathf.FloorToInt(x0 * sx), 0, shot.width - 1), b = Mathf.Clamp(Mathf.CeilToInt(x1 * sx), 0, shot.width - 1);
            var chars = new System.Text.StringBuilder();
            var colours = new List<Color32>();
            for (int x = a; x <= b; x++)
            {
                Color32 c = shot.GetPixel(x, py);
                colours.Add(c);
                byte lo = Math.Min(c.r, Math.Min(c.g, c.b)), hi = Math.Max(c.r, Math.Max(c.g, c.b));
                chars.Append(hi <= 0x40 ? 'D' : lo >= 0xF0 ? 'W' : '.');
            }
            var s = chars.ToString();
            var runs = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++) if (i == 0 || s[i] != s[i - 1]) runs.Append(s[i]);
            return (s, runs.ToString(), colours);
        }

        /// <summary>Rows 100 to 103, on the test panel (Reduced motion on, so the lines hold still for the pixels).</summary>
        private IEnumerator PadMarkerPanelRows(PadMarkerKit k)
        {
            var report = k.Report;
            FxSettings.ReducedMotionOverride = true;
            try
            {
                // ---- 100 (N1, N2). The frame's bands; the diamond still gold, on the marker kind only --------------------------
                {
                    k.Kind(PadKind.FrameMarker);
                    yield return k.FocusOn(k.Gold);
                    yield return k.Frames(3);
                    var bands = PadFocus.DebugFrameBands;
                    var colours = PadFocus.DebugMarkerColors;
                    bool markerShown = PadFocus.DebugMarkerCenter != null;
                    k.Kind(PadKind.Frame);
                    yield return k.Frames(3);
                    bool markerHidden = PadFocus.DebugMarkerCenter == null && PadFocus.DebugFrameRect != null;
                    var want = new[] { ("Edge", "121620", 0.9f), ("OuterLine", "FFFFFF", 1f), ("Gap", "121620", 0.9f), ("InnerLine", "FFFFFF", 1f), ("InnerEdge", "121620", 0.9f) };
                    bool bandsOk = bands.Count == 5 && PadFocus.Border == 10f;
                    for (int i = 0; bandsOk && i < 5; i++)
                    {
                        var (name, outset, width, color) = bands[i];
                        bandsOk &= name == want[i].Item1 && Mathf.Abs(width - 2f) < 0.01f && Mathf.Abs(outset + 2f * i) < 0.01f
                                   && Hex(color) == want[i].Item2 && Mathf.Abs(color.a - want[i].Item3) <= 0.01f;
                    }
                    var inner = colours?.inner ?? Color.clear;
                    var edge = colours?.edge ?? Color.clear;
                    bool diamondOk = colours.HasValue && Hex(inner) == "FFC940" && edge.r <= 0.15f && edge.g <= 0.15f && edge.b <= 0.15f && edge.a >= 0.85f
                                     && markerShown && markerHidden;
                    string bandText = string.Join(", ", bands.Select(b => $"{b.name} {Hex(b.color)}@{b.color.a:0.00} w{b.width:0} at {b.outset:0}"));
                    report($"100. (N1, N2) the pad frame is the white double frame: {bands.Count} bands outside in ({bandText}), PadFocus.Border {PadFocus.Border} ({bandsOk}); the diamond's inner {(colours.HasValue ? Hex(inner) : "-")}, edge {(colours.HasValue ? Hex(edge) + "@" + edge.a.ToString("0.00") : "-")}, shown on the marker kind ({markerShown}) and not on the frame kind ({markerHidden}) ({diamondOk})",
                        bandsOk && diamondOk);
                }

                // ---- 101 (N3). Contrast, worked out from the colours set on the frame -------------------------------------------
                {
                    var bands = PadFocus.DebugFrameBands;
                    if (bands.Count < 3) report($"101. (N3) contrast: the frame has {bands.Count} bands", false);
                    else
                    {
                        Color edge = bands[0].color, line = bands[1].color, gap = bands[2].color;
                        var bright = new[] { "#BDB190", "#F4EEDC", "#FFFFFF", "#FFC940", "#121620" }.Select(Ui.Hex).ToArray();
                        var all = bright.Concat(new[] { "#61130E", "#000000" }.Select(Ui.Hex)).ToArray();
                        float inside = bright.Min(s => Contrast(Over(line, s), Over(gap, s))); // the white line beside the dark gap, both over the surface
                        float Outer(Color s, float lineAlpha) => Mathf.Max(Contrast(Over(edge, s), s), Contrast(Over(new Color(line.r, line.g, line.b, line.a * lineAlpha), s), s));
                        float rest = all.Min(s => Outer(s, 1f)), trough = all.Min(s => Outer(s, 0.75f));
                        var vera = Ui.Hex("#BDB190");
                        float veraEdge = Contrast(Over(edge, vera), vera), veraWhite = Contrast(Over(line, vera), vera);
                        report($"101. (N3) contrast (from the frame's own colours): white line against the dark gap at least {inside:0.00}:1 (13.0 wanted); the outer pair's better band at least {rest:0.00}:1 at rest (4.5), {trough:0.00}:1 at the pulse's trough (3.0); on vera's brightest block the dark edge {veraEdge:0.00}:1 (7.12) and white alone {veraWhite:0.00}:1 (2.13), why the dark edge is there",
                            inside >= 13f && rest >= 4.5f && trough >= 3f && Mathf.Abs(veraEdge - 7.12f) <= 0.05f && Mathf.Abs(veraWhite - 2.13f) <= 0.05f);
                    }
                }

                // ---- 102 (N4). Rendered pixels: a scan line across the frame's left side on the bright surface, both sizes -----
                var scans = new List<string>();
                bool scanOk = true;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 800), (1440, 810) })
                {
                    if (Screen.width != w || Screen.height != h) Screen.SetResolution(w, h, FullScreenMode.Windowed);
                    float until = Time.realtimeSinceStartup + 4;
                    while ((Screen.width != w || Screen.height != h) && Time.realtimeSinceStartup < until) yield return null;
                    yield return new WaitForSecondsRealtime(1.0f);
                    k.Kind(PadKind.FrameMarker);
                    yield return k.FocusOn(k.Gold);
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        if (PadFocus.DebugItemRect is Rect item && PadFocus.DebugFrameRect is Rect frame)
                        {
                            float y = item.center.y;
                            var (pixels, runs, colours) = ScanLine(shot, frame.xMin - 3, item.xMin + 3, y);
                            // Both white lines hold a pure white pixel, with a dark pixel between them (unsnapped at 0.667 the
                            // lines go grey, 949599, into the dark beside them).
                            int w1 = pixels.IndexOf('W'), w1End = w1;
                            while (w1End >= 0 && w1End < pixels.Length && pixels[w1End] == 'W') w1End++;
                            if (w1End >= pixels.Length) w1End = -1;
                            int w2 = w1End >= 0 ? pixels.IndexOf('W', w1End) : -1;
                            bool apart = w1 >= 0 && w2 > w1End && pixels.Substring(w1End, w2 - w1End).Contains('D');
                            bool ok = runs.Contains("DWDWD") && apart;
                            string centres = "";
                            if (w == 1920)
                            {
                                // Band centres: 1 px in from each 2 px band's outer side (the scale is 1 at 1920x1080).
                                float sx = shot.width / (float)Screen.width;
                                var got = new List<string>();
                                for (int b = 0; b < 5; b++)
                                {
                                    Color32 c = shot.GetPixel(Mathf.FloorToInt((item.xMin - 9 + 2 * b) * sx), Mathf.FloorToInt(y * shot.height / (float)Screen.height));
                                    byte lo = Math.Min(c.r, Math.Min(c.g, c.b)), hi = Math.Max(c.r, Math.Max(c.g, c.b));
                                    bool bandOk = b % 2 == 0 ? hi <= 0x40 : lo >= 0xF0;
                                    ok &= bandOk;
                                    got.Add($"{c.r:X2}{c.g:X2}{c.b:X2}{(bandOk ? "" : "!")}");
                                }
                                centres = $", band centres {string.Join(" ", got)}";
                            }
                            scans.Add($"{w}x{h} (shot {shot.width}x{shot.height}): \"{pixels}\" runs {runs}{centres}");
                            scanOk &= ok;
                        }
                        else { scans.Add($"{w}x{h}: no frame"); scanOk = false; }
                    }
                    finally { Destroy(shot); }
                    // The panel's marker on the bright surface and the dark one at this size (1920x1080's are taken after).
                    if (w == 1280)
                    {
                        yield return k.Shot("panel-marker-bright-1280x800");
                        yield return k.FocusOn(k.Dark);
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return k.Shot("panel-marker-dark-1280x800");
                        k.Kind(PadKind.Frame);
                        yield return k.FocusOn(k.Gold);
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return k.Shot("panel-frame-bright-1280x800");
                    }
                }
                report($"102. (N4) rendered pixels, at 1920x1080, 1280x800 (scale 0.667) and 1440x810 (0.75) (Reduced motion on, the frame on the gold button over the bright surface): dark, white, dark, white, dark across its left side: {string.Join("; ", scans)}", scanOk && scans.Count == 3);

                // ---- 103 (N5). One marker in lists: ArrowNav.Mark, the Album's cursor and a grading desk row wear the same frame --
                {
                    RectTransform? marker = null;
                    var target = k.Row;
                    ArrowNav.Mark(ref marker, k.Root, target, 2);
                    yield return k.Frames(2);
                    bool markOk = marker != null && FocusMark.IsMark(marker) && marker.parent == target.parent && marker.GetSiblingIndex() == target.GetSiblingIndex() + 1;
                    string markText = marker != null ? $"{FocusMark.Read(marker).Count} bands, index {marker.GetSiblingIndex()} (the row's {target.GetSiblingIndex()})" : "none";
                    yield return k.Shot($"panel-listmark-{Screen.width}x{Screen.height}");
                    var album = AlbumScreen.CursorFrame(k.Root);
                    bool albumOk = FocusMark.IsMark(album);
                    var row = Ui.Box(k.Root, 650, 880, 820, 64);
                    var desk = GradingDeskScreen.DebugFrame(row);
                    bool deskOk = FocusMark.IsMark(desk);
                    report($"103. (N5) one marker in lists: ArrowNav.Mark on a row is the white double frame above it ({markOk}: {markText}); the Album's cursor ({albumOk}: {FocusMark.Read(album).Count} bands) and a grading desk row's frame ({deskOk}: {FocusMark.Read(desk).Count} bands) too",
                        markOk && albumOk && deskOk);
                    if (marker != null) Destroy(marker.gameObject);
                    ArrowNav.DebugForgetMarked(); // (it framed the panel's row, gone with the panel)
                    Destroy(album.gameObject);
                    Destroy(row.gameObject);
                }
            }
            finally
            {
                FxSettings.ReducedMotionOverride = null;
            }
            // Back to the size the panel's 1920x1080 shots are taken at.
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSecondsRealtime(1.2f);
        }

        /// <summary>Row 104 (N6): the empty zone frames neutral on both sides, whatever the theme; the mats put back.</summary>
        private void PadMarkerMatRow(Action<string, bool> report)
        {
            var mat = _view.Mat;
            var was0 = mat.DebugSave(0);
            var was1 = mat.DebugSave(1);
            var notes = new List<string>();
            bool ok = true;
            foreach (var (name, side, theme) in new[] { ("your space mat", 0, Playmat.SpaceYou), ("a LIGHT mat on theirs", 1, Playmat.ForAttribute(0x10)), ("a LIGHT mat on yours", 0, Playmat.ForAttribute(0x10)) })
            {
                mat.SetTheme(side, theme, null);
                var colours = mat.DebugFrameColors(side);
                var hexes = colours.Select(Hex).Distinct().ToList();
                var alphas = colours.Select(c => Mathf.Round(c.a * 100) / 100).Distinct().OrderBy(a => a).ToList();
                bool sideOk = colours.Count > 0 && hexes.Count == 1 && hexes[0] == "8C96A8" && alphas.All(a => new[] { 0.09f, 0.18f, 0.8f }.Any(x => Mathf.Abs(x - a) < 0.011f));
                notes.Add($"{name} (accent {Hex(theme.Accent)}): {colours.Count} layers {string.Join("/", hexes)} at {string.Join(", ", alphas.Select(a => a.ToString("0.00")))} ({sideOk})");
                ok &= sideOk;
            }
            var seam = mat.DebugSeamColor;
            bool seamOk = Hex(seam) == "8C96A8";
            mat.DebugRestore(0, was0);
            mat.DebugRestore(1, was1);
            report($"104. (N6) empty zone frames are neutral whatever the mat: {string.Join("; ", notes)}; the seam {Hex(seam)}@{seam.a:0.00} ({seamOk})", ok && seamOk);
        }
    }
}
#endif

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-texelcheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;; JAK-212 "Sharp at 4K"): every texture the game draws,
    /// measured against the display it is drawn for. Run in an ordinary window with `-displaypx 3840x2160`: each screen is
    /// measured as a 4K screen would draw it (a rect's size in the root canvas's layout units x <see cref="DisplayScale.Current"/>,
    /// against its source texels; over 1.5x with 0.2% slack fails). Without -displaypx the window must draw at the painters' scale
    /// (the largest display's, capped at 2x, within 1%: full screen on the largest display); else one FAIL row and the run ends.
    /// The required pair: `-displaypx 3840x2160` (any window) and `-displaypx 1920x1080` in a 1920x1080 window (the 1080p row);
    /// the done line says when the 1080p row was skipped.
    /// <list type="bullet">
    /// <item>It visits the title, Settings, the campaign map, the Recipe Book, the shop, the deck editor, a story scene on a painted
    /// backdrop, on a big backdrop file (the check's own 3840 x 2160 gradient filler) and on an owner backdrop file, a duel on a
    /// painted mat, on the space mat and on a picture mat, a card detail, the Grading Desk and a slab. One row per screen: "no
    /// texture above 1.5x", with the worst five (name, drawn size, source size, ratio). A screen that must show a particular
    /// texture (a painted backdrop, a mat) fails when it isn't among those measured.</item>
    /// <item>Skipped: 1 x 1 and solid-colour textures, Texture2D.whiteTexture, the stretched axis of a texture that is constant
    /// or a straight linear ramp along it (decided by reading back textures up to 1024 on a side: every row, or every column, the
    /// same within 2/255, or every texel within 2.5/255 of the line between its row's or column's ends: bilinear filtering
    /// magnifies such a ramp exactly), the
    /// stretched centre and edges of a 9-slice (only its corners are measured), and render textures the size of the screen.</item>
    /// <item>Allowed soft, by where they come from (art, new art deferred): mat pictures (<see cref="Playmat.LoadCustom"/>), owner
    /// backdrop files as loaded at their own size (<see cref="StoryBackdrops"/>' art; one shrunk at load is not allowed), and
    /// player card pictures (<see cref="CardView.Art"/>'s own textures, or a texture with the card loader's name "art &lt;code&gt;").
    /// Also allowed: a painted mat or backdrop at least its 1080p width x the display's scale (capped at 2x; worked out here, not
    /// with DisplayScale.Pixels) and drawn no softer than main's at 1080p (that rect's 1080p ratio x 1.05: mats 3.75x, the space
    /// mat 1.88x, backdrops 2x, by design); at main's size it is not allowed, so the mutants fail. The slab glass is measured over
    /// its sticker rect (`_StickerRect`).</item>
    /// <item>Soft but painted outside JAK-212's files (<see cref="BoardFx.Textures"/>, <see cref="Icons.Round"/>): a note per
    /// screen, a FAIL only with `-texelstrict`.</item>
    /// <item>Reported only: the memory of what each screen showed, and its full-screen-equivalent layers (the drawn area of enabled
    /// graphics with alpha above 0 or blocking raycasts, over the screen's) and its hidden ones (alpha 0 but still drawn).</item>
    /// <item>At 1080p (`-displaypx 1920x1080`, or a display at most that size): every painted texture is the size and the pixels
    /// main makes (hashes recorded from main's painters). And the 2x paintings are the 1x pictures, sharper: a 2x painting shrunk
    /// 2 x 2 to 1x against the 1x one, mean difference per channel.</item>
    /// <item>Mutants (`-texelmutant &lt;name&gt;`): oldbackdrop (painted backdrops 960 x 540 again), oldmat (painted mats 512 x 192 and
    /// the space mat 1024 x 384 again), artcap (owner art capped at 1920 x 1080 again), oldshapes (HudShapes at 1x again), pixels1x
    /// (<see cref="DisplayScale.Pixels"/> itself gives the 1x size).</item>
    /// <item>Last row: a bigger display joining (-displaypx switched from 1920x1080 to 3840x2160): a painted backdrop asked for
    /// again comes back at once as the old one while a worker repaints it, the new one swaps in, the old one is kept while a
    /// RawImage draws it and destroyed after; a painted mat grows in its own texture.</item>
    /// </list>
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The most a texture may be magnified before the check fails (Owner decision 2).</summary>
        private const float TexelLimit = 1.5f;
        /// <summary>The limit's slack: a texture drawn at exactly 1.5x passes on every window shape (float error in the transforms).</summary>
        private const float TexelSlack = 1.002f;
        private static bool Over(float ratio) => ratio > TexelLimit * TexelSlack;

        /// <summary>
        /// The painted textures at 1080p (FNV-1a of their Color32s), recorded on a Mac (Apple silicon): what main paints (see each
        /// group's note for where the record comes from). Keys: what was painted.
        /// </summary>
        private static readonly Dictionary<string, ulong> MainPaintHashes = new Dictionary<string, ulong>
        {
            // (The space mats: SpaceMatHashes' Mac record, DuelController.StartupCheck.Launch, from main 8d67339.)
            ["space 0"] = 0xe90d17135e0cc7f6UL, ["space 1"] = 0xd383ce7645ffd31bUL,
            // (The rest: recorded from this branch's painters at k = 1, then checked against main aab742d: the backdrops and
            // HudShapes against main's own painter code compiled beside them for one run (equal), the signature mats against
            // main's own build (-matcheck's mats-sheet.png, byte for byte).)
            ["mat DARK 0"] = 0x94b260de53addd41UL,
            ["mat alley-basement 1"] = 0xb2cc5c1ed2bfc572UL,
            ["mat alley-black-market 1"] = 0x0985fb8a9dbd9b92UL,
            ["mat alley-dumpster-row 1"] = 0x7229b10d1107aff4UL,
            ["mat altergeist 1"] = 0x607e24d28968b1baUL,
            ["backdrop shop-floor"] = 0x9ee4674b35295fddUL,
            ["backdrop alley"] = 0x941bceb728d10991UL,
            ["backdrop library"] = 0xa8bc98f6f36ad771UL,
            ["backdrop depot"] = 0x6ef48d9eacfb1be3UL,
            ["hud fill"] = 0x5a07562d8aaa4235UL,
            ["hud edge"] = 0x32975d28aac273b5UL,
            ["hud glow"] = 0xfdec2bb649c428a5UL,
            ["hud circle"] = 0xe2d5f7a3ee307655UL,
        };

        private sealed class TexelSeen
        {
            public string Name = "";
            public Texture Texture = null!;
            public Vector2 Drawn, Source;
            public float Ratio;
            public string? Allowed;
            /// <summary>Soft, but painted by a file outside JAK-212 (named here); a FAIL only with `-texelstrict`.</summary>
            public string? Elsewhere;
        }

        /// <summary>`-texelstrict`: textures painted outside this ticket's files fail their rows too.</summary>
        private static bool TexelStrict => Environment.GetCommandLineArgs().Contains("-texelstrict");

        /// <summary>
        /// Painted textures that are soft at 4K but belong to files JAK-212 may not edit (BoardFx.cs, Icons.cs): which file, by
        /// reference. Listed in each row's notes and counted separately; they fail with -texelstrict.
        /// </summary>
        private static string? ElsewhereOf(Texture texture)
        {
            if (texture == BoardFx.Textures.Glow) return "BoardFx.Textures.Glow";
            if (texture == BoardFx.Textures.Ring) return "BoardFx.Textures.Ring";
            if (texture == BoardFx.Textures.Rays) return "BoardFx.Textures.Rays";
            if (texture == BoardFx.Textures.Spiral) return "BoardFx.Textures.Spiral";
            if (texture == BoardFx.Textures.Arrow) return "BoardFx.Textures.Arrow";
            if (texture == Icons.Round) return "Icons.Round";
            return null;
        }

        private IEnumerator TexelCheck(string folder)
        {
            Directory.CreateDirectory(folder);
            int ok = 0, bad = 0;
            void Report(string what, bool pass)
            {
                if (pass) ok++; else bad++;
                Debug.Log($"texel check: {(pass ? "ok  " : "FAIL")} {what}");
            }
            void Note(string what) => Debug.Log($"texel check: note {what}");
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"texel-{name}.png"));
                yield return null;
            }
            var mutants = new[] { "oldbackdrop", "oldmat", "artcap", "oldshapes", "pixels1x" }.Where(StoryBackdrops.TexelMutant).ToList();
            float scale = DisplayScale.Current;
            Debug.Log($"texel check: window {Screen.width}x{Screen.height}; -displaypx {(DisplayScale.Debug is (int w, int h) ? $"{w}x{h}" : "unset")}; "
                      + $"scale {scale:0.###} (largest display {DisplayScale.Largest:0.###}); mutants [{string.Join(", ", mutants)}]");
            Note($"painted sizes now: backdrops {Mathf.RoundToInt(StoryBackdrops.Width * StoryBackdrops.PaintScale)}x{Mathf.RoundToInt(StoryBackdrops.Height * StoryBackdrops.PaintScale)}, "
                 + $"mats {Playmat.MatSize.w}x{Playmat.MatSize.h}, space {Playmat.SpaceSize.w}x{Playmat.SpaceSize.h}, HudShapes {HudShapes.RoundedFill.texture.width}/{HudShapes.RoundedGlow.texture.width} px, "
                 + $"art cap {StoryBackdrops.ArtMax.w}x{StoryBackdrops.ArtMax.h}");
            Note($"Texture2D memory at the start: {MemoryOfAll():0.0} MB");
            // What the run can measure: a pretend display (-displaypx: the window draws at its scale), or a window that draws at
            // the scale the painters size for (the largest display's, capped at 2x, within 1%: full screen on the largest
            // display). Anything else (a small window on a big display) would measure textures made for one scale drawn at
            // another, and pass whatever the painters do.
            float paintersScale = Mathf.Min(Mathf.Max(DisplayScale.Largest, 1f), 2f);
            if (DisplayScale.Debug == null && scale < paintersScale * 0.99f)
            {
                Report($"this run can measure the display: NO. The window draws at {scale:0.###}x but the painters size for the largest display's "
                       + $"{paintersScale:0.###}x, so nothing would be measured. Run with -displaypx WxH (e.g. 3840x2160) or full screen on the largest display", false);
                Debug.Log($"texel check: done, ok {ok}, FAIL {bad}");
                yield return new WaitForSecondsRealtime(0.5f);
                Application.Quit(1);
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);

            var analysed = new Dictionary<int, (bool solid, bool constX, bool constY)>();
            var memoryOfScreens = new Dictionary<int, long>();
            long screensBytes = 0;

            // ---- One screen's measure ----------------------------------------------------------------------------------------
            IEnumerator Measure(string screen, Func<List<TexelSeen>, (bool ok, string why)>? expect = null)
            {
                // (JAK-212: a mat is painted at main's size first and grown on a worker: measured once grown, as a player sees it a moment later.)
                for (float until = Time.realtimeSinceStartup + 10; Playmat.DebugGrowing > 0 && Time.realtimeSinceStartup < until;) yield return null;
                yield return new WaitForEndOfFrame();
                var seen = new List<TexelSeen>();
                var seenTextures = new HashSet<Texture>();
                float screenArea = Screen.width * (float)Screen.height, layers = 0, hidden = 0;
                var hiddenNames = new List<(string name, float share)>();
                foreach (var g in FindObjectsByType<Graphic>(FindObjectsSortMode.None))
                {
                    if (g == null || !g.isActiveAndEnabled || g.canvas == null || !g.canvas.isActiveAndEnabled || g.canvasRenderer.cull) continue;
                    var root = g.canvas.rootCanvas;
                    var cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
                    var corners = new Vector3[4];
                    g.rectTransform.GetWorldCorners(corners);
                    var p = corners.Select(c => RectTransformUtility.WorldToScreenPoint(cam, c)).ToArray();
                    float xMin = Mathf.Max(0, p.Min(q => q.x)), xMax = Mathf.Min(Screen.width, p.Max(q => q.x));
                    float yMin = Mathf.Max(0, p.Min(q => q.y)), yMax = Mathf.Min(Screen.height, p.Max(q => q.y));
                    if (xMax <= xMin || yMax <= yMin) continue; // off screen
                    float area = (xMax - xMin) * (yMax - yMin) / screenArea;
                    float alpha = g.color.a * g.canvasRenderer.GetInheritedAlpha();
                    if (alpha > 0 || g.raycastTarget) layers += area;
                    if (alpha <= 0 && !g.canvasRenderer.cullTransparentMesh)
                    {
                        hidden += area;
                        if (area >= 0.25f) hiddenNames.Add((PathOf(g.transform), area));
                    }
                    if (alpha <= 0) continue; // (invisible: measured as a layer only)
                    if (g is not RawImage && g is not Image) continue;
                    // Drawn size at the pretend display: the rect's edges in the root canvas's own units (the layout's, whatever the
                    // window's shape; no trip through screen pixels) x the display's scale.
                    var rootTf = root.transform;
                    var l = corners.Select(c => (Vector2)rootTf.InverseTransformPoint(c)).ToArray();
                    var drawn = new Vector2((l[3] - l[0]).magnitude, (l[1] - l[0]).magnitude) * scale;
                    var m = MeasureOne(g, drawn, analysed);
                    if (m == null) continue;
                    seen.Add(m);
                    seenTextures.Add(m.Texture);
                }
                long bytes = seenTextures.Sum(t => TextureBytes(t));
                foreach (var t in seenTextures) if (!memoryOfScreens.ContainsKey(t.GetInstanceID())) { memoryOfScreens[t.GetInstanceID()] = TextureBytes(t); screensBytes += TextureBytes(t); }
                bool strict = TexelStrict;
                var elsewhere = seen.Where(s => s.Allowed == null && s.Elsewhere != null && Over(s.Ratio)).ToList();
                var over = seen.Where(s => s.Allowed == null && (strict || s.Elsewhere == null) && Over(s.Ratio)).ToList();
                var worst = seen.Where(s => s.Allowed == null && (strict || s.Elsewhere == null)).GroupBy(s => s.Texture).Select(x => x.OrderByDescending(s => s.Ratio).First())
                    .OrderByDescending(s => s.Ratio).Take(5).ToList();
                var allowed = seen.Where(s => s.Allowed != null).GroupBy(s => s.Texture).Select(x => x.OrderByDescending(s => s.Ratio).First())
                    .OrderByDescending(s => s.Ratio).ToList();
                string Line(TexelSeen s) => $"{s.Name} {s.Drawn.x:0}x{s.Drawn.y:0} from {s.Source.x:0}x{s.Source.y:0} = {s.Ratio:0.00}x";
                var (expectOk, why) = expect?.Invoke(seen) ?? (true, "");
                Report($"{screen}: no texture above {TexelLimit}x ({seen.Count} drawn, {seenTextures.Count} textures; worst: {(worst.Count == 0 ? "none" : string.Join("; ", worst.Select(Line)))})"
                       + (over.Count > 0 ? $"; {over.Select(s => s.Texture).Distinct().Count()} over" : "")
                       + (why.Length > 0 ? $"; {why}" : ""),
                    over.Count == 0 && expectOk);
                var rampNow = seen.Where(x => OldRampOnly.Contains(x.Texture.GetInstanceID())).GroupBy(x => x.Texture).Select(x => x.OrderByDescending(q => q.Ratio).First()).ToList();
                if (rampNow.Count > 0)
                    Note($"{screen}: measured now, dropped by the old ramp rule: {string.Join("; ", rampNow.OrderByDescending(x => x.Ratio).Select(x => $"{Line(x)}{(x.Allowed != null ? $" (allowed: {x.Allowed})" : x.Elsewhere != null ? $" ({x.Elsewhere})" : "")}"))}");
                if (elsewhere.Count > 0)
                    Note($"{screen}: soft, painted outside JAK-212's files{(strict ? " (failing: -texelstrict)" : "")}: "
                         + string.Join("; ", elsewhere.GroupBy(s => s.Texture).Select(x => x.OrderByDescending(s => s.Ratio).First()).OrderByDescending(s => s.Ratio)
                             .Take(5).Select(s => $"{Line(s)} ({s.Elsewhere})"))
                         + $" ({elsewhere.Count} drawn)");
                Note($"{screen}: allowed soft: {(allowed.Count == 0 ? "none" : string.Join("; ", allowed.Take(4).Select(s => $"{Line(s)} ({s.Allowed})")) + (allowed.Count > 4 ? $"; +{allowed.Count - 4} more" : ""))}");
                Note($"{screen}: {bytes / 1048576.0:0.0} MB of textures shown; {layers:0.00} full-screen layers, {hidden:0.00} hidden (alpha 0, still drawn)"
                     + (hiddenNames.Count > 0 ? $": {string.Join(", ", hiddenNames.OrderByDescending(h => h.share).Take(6).Select(h => $"{h.name} {h.share:0.00}"))}" : ""));
                yield return Shot(screen.Replace(' ', '-').Replace(",", ""));
            }

            // ---- The screens ----------------------------------------------------------------------------------------------------
            _title.Open();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Measure("title");
            _title.Close();
            _settings.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Measure("settings");
            _settings.Close();

            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            CampaignScreen.HoldRoadInvite = true;
            profile.LibraryOpen = true;
            DebugSetDp(profile, 50_000);
            foreach (var sc in _story.Scenes) Story.MarkSeen(profile, sc); // (no scene may cover a screen under test)
            _campaign.Save();
            _campaignScreen.Open();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Measure("campaign map");
            _campaignScreen.Close();
            _recipeBook.Open();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Measure("recipe book");
            _recipeBook.Close();
            _campaignScreen.Close();
            _shop.Open();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Measure("shop");
            _shop.Close();
            _campaignScreen.Close();
            _editor.Open(profile.Deck, profile.Collection);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Measure("deck editor");
            _editor.Close();
            _campaignScreen.Close();

            // ---- Story scenes: a painted backdrop, a big backdrop file (the check's filler), an owner backdrop file ---------------
            string PlaceOf(StoryScene s) => StoryPlaces.Of(s, _campaign.AlleyData, _campaign.Library);
            var reader = new Profile();
            IEnumerator PlayStory(string place)
            {
                var scene = _story.Scenes.FirstOrDefault(s => PlaceOf(s) == place);
                if (scene == null) { Report($"a story scene plays in {place}", false); yield break; }
                _storyScreen.Play(new[] { scene }, reader, null, () => { });
                yield return null;
                for (int i = 0; i < 12 && _storyScreen.IsOpen && _storyScreen.DebugSpeaker.Length == 0; i++) { _storyScreen.DebugAdvance(); yield return null; }
                _storyScreen.DebugAdvance();
                yield return new WaitForSecondsRealtime(0.6f);
            }
            const string paintedPlace = StoryPlaces.ShopFloor, fillerPlace = StoryPlaces.Hall, artPlace = StoryPlaces.BackRoom;
            StoryBackdrops.DebugPaintedOnly.Add(paintedPlace);
            {
                // (The check's own paint, timed here on the main thread: what a scene asked for before the worker is done costs.)
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var own = StoryBackdrops.DebugPaint(paintedPlace, StoryBackdrops.PaintScale);
                Note($"painted backdrop {paintedPlace}: {own.w}x{own.h} painted in {watch.Elapsed.TotalMilliseconds:0} ms on the main thread (the check's own paint)");
            }
            StoryBackdrops.DebugForget(paintedPlace);
            yield return PlayStory(paintedPlace);
            var paintedBackdrop = _storyScreen.DebugBackdrop;
            yield return Measure("story on a painted backdrop", s => (paintedBackdrop != null && StoryBackdrops.DebugIsPainted(paintedBackdrop) && s.Any(x => x.Texture == paintedBackdrop),
                $"the painted backdrop {(paintedBackdrop != null ? $"{paintedBackdrop.width}x{paintedBackdrop.height}" : "missing")} measured: {s.Any(x => x.Texture == paintedBackdrop)}"));
            _storyScreen.DebugFinish();
            StoryBackdrops.DebugPaintedOnly.Remove(paintedPlace);
            StoryBackdrops.DebugForget(paintedPlace);
            yield return null;

            // The filler: a 3840 x 2160 gradient (never anyone's art), found before the game's own files for one place.
            var fillerFolder = Path.Combine(folder, "filler-art");
            Directory.CreateDirectory(fillerFolder);
            {
                const int fw = 3840, fh = 2160;
                var filler = new Texture2D(fw, fh, TextureFormat.RGB24, false);
                var px = new Color32[fw * fh];
                for (int y = 0; y < fh; y++)
                    for (int x = 0; x < fw; x++)
                        px[y * fw + x] = new Color32((byte)(20 + 60 * x / fw), (byte)(20 + 40 * y / fh), (byte)(50 + ((x / 64 + y / 64) % 2) * 20), 255);
                filler.SetPixels32(px);
                filler.Apply(false);
                File.WriteAllBytes(Path.Combine(fillerFolder, fillerPlace + ".png"), filler.EncodeToPNG());
                Destroy(filler);
            }
            StoryBackdrops.DebugArtFolder = fillerFolder;
            StoryBackdrops.DebugForget(fillerPlace);
            yield return PlayStory(fillerPlace);
            var fillerShown = _storyScreen.DebugBackdrop;
            yield return Measure("story on a big backdrop file", s => (fillerShown != null && StoryBackdrops.DebugIsArt(fillerShown) && s.Any(x => x.Texture == fillerShown),
                $"the 3840x2160 filler shown as {(fillerShown != null ? $"{fillerShown.width}x{fillerShown.height}" : "nothing")}{(fillerShown != null && StoryBackdrops.DebugArtShrunk(fillerShown) ? " (shrunk at load)" : "")}"));
            _storyScreen.DebugFinish();
            StoryBackdrops.DebugArtFolder = null;
            StoryBackdrops.DebugForget(fillerPlace);
            yield return null;
            yield return PlayStory(artPlace);
            var artShown = _storyScreen.DebugBackdrop;
            yield return Measure("story on an owner backdrop file", s => (artShown != null && s.Any(x => x.Texture == artShown),
                $"{artPlace}'s file {(artShown != null ? $"{artShown.width}x{artShown.height}" : "missing")} (allowed: {s.FirstOrDefault(x => x.Texture == artShown)?.Allowed ?? "no"})"));
            _storyScreen.DebugFinish();
            yield return null;

            // ---- A duel: a painted mat, the space mat, a picture mat; a card detail ------------------------------------------------
            _title.Close();
            _menu.Close();
            _pickCharacter[0] = -1;
            _pickDeck[0] = "classic";
            seed = 7;
            NewDuel();
            _paused = true;
            UpdateControls();
            yield return new WaitForSecondsRealtime(2f);
            var mat = _view.Mat;
            var signature = Playmat.Signatures.Values.FirstOrDefault(sig => sig.Motif.Length > 0);
            IEnumerator Mats(string screen, Func<int, (Playmat.Theme theme, Texture2D? picture, string motif)> look, bool painted)
            {
                for (int side = 0; side < 2; side++) { var (theme, picture, motif) = look(side); mat.SetTheme(side, theme, picture, motif); }
                yield return new WaitForSecondsRealtime(0.4f);
                var bases = new[] { mat.DebugBase(0), mat.DebugBase(1) };
                yield return Measure(screen, s =>
                {
                    bool both = bases.All(b => b != null && s.Any(x => x.Texture == b));
                    bool kind = bases.All(b => b != null && (painted ? Playmat.DebugIsPainted(b) : Playmat.DebugIsPicture(b)));
                    return (both && kind, $"its two mats {string.Join(" and ", bases.Select(b => b != null ? $"{b.width}x{b.height}" : "none"))} measured: {both}, {(painted ? "painted" : "pictures")}: {kind}");
                });
            }
            yield return Mats("duel on a painted mat", side => (side == 0 ? signature.Theme : Playmat.ForAttribute(0x20), null, side == 0 ? signature.Motif : ""), painted: true);
            yield return Mats("duel on the space mat", side => (Playmat.Space(side), null, "space"), painted: true);
            var picture = Playmat.LoadCustom("vera", "rookie-ryo");
            yield return Mats("duel on a picture mat", side => (Playmat.Space(side), picture, ""), painted: false);
            yield return Mats("duel on the space mat again", side => (Playmat.Space(side), null, "space"), painted: true);
            var monster = _library.Load("classic").Main.Select(c => _cardPack!.Get(c)).FirstOrDefault(i => i != null && (i.Type & CardType.Monster) != 0);
            if (monster != null) _view.ShowInfo(monster);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Measure("card detail", s => (monster != null, $"showing {monster?.Name ?? "no card"}"));
            EndDuelForCheck();
            yield return new WaitForSecondsRealtime(0.5f);

            // ---- The Grading Desk, and a slab ----------------------------------------------------------------------------------
            _gradingDesk.DebugShow(0);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Measure("grading desk");
            _gradingDesk.Close();
            _campaignScreen.Close();
            {
                var canvasRoot = Ui.Overlay(transform, "TexelCheck", 32000);
                Ui.Image(canvasRoot, Ui.Hex("#0B0E14"));
                var copy = new CardCopy { Code = monster?.Code ?? 0, Rarity = Rarity.UltraRare, Grade = 9, Slab = 9, Seed = 7 };
                if (monster != null) SlabView.Create(canvasRoot, Vector2.zero, SlabView.Size.Full, copy, monster, "", scale: 1.5f);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Measure("a slab", s => (monster != null, "Full, at 1.5x (the reveal's size)"));
                Destroy(canvasRoot.parent.gameObject);
                yield return null;
            }

            // ---- 1080p: main's sizes and pixels --------------------------------------------------------------------------------
            bool skipped1080 = false;
            if (DisplayScale.Largest <= 1)
            {
                var got = PaintHashes();
                var sizes = new List<string>();
                bool sized = StoryBackdrops.PaintScale == 1 && Playmat.MatSize == (512, 192) && Playmat.SpaceSize == (1024, 384) && StoryBackdrops.ArtMax == (1920, 1080)
                             && HudShapes.RoundedFill.texture.width == 48 && HudShapes.RoundedGlow.texture.width == 64;
                sizes.Add($"backdrops x{StoryBackdrops.PaintScale}, mats {Playmat.MatSize.w}x{Playmat.MatSize.h}, space {Playmat.SpaceSize.w}x{Playmat.SpaceSize.h}, "
                          + $"art cap {StoryBackdrops.ArtMax.w}x{StoryBackdrops.ArtMax.h}, HudShapes {HudShapes.RoundedFill.texture.width}/{HudShapes.RoundedGlow.texture.width}");
                var differ = got.Where(g => MainPaintHashes.TryGetValue(g.Key, out var want) && want != g.Value).Select(g => g.Key).ToList();
                var unrecorded = got.Keys.Where(k => !MainPaintHashes.ContainsKey(k)).ToList();
                foreach (var g in got) Note($"1080p hash {g.Key} {g.Value:x16}");
                Report($"at 1080p every painted texture has main's size and pixels ({sizes[0]}; {got.Count - differ.Count - unrecorded.Count} of {got.Count} hashes as main's"
                       + (differ.Count > 0 ? $"; different: {string.Join(", ", differ)}" : "") + (unrecorded.Count > 0 ? $"; not recorded: {string.Join(", ", unrecorded)}" : "") + ")",
                    sized && differ.Count == 0 && unrecorded.Count == 0);
            }
            else
            {
                skipped1080 = true;
                Note($"the 1080p row needs a display of at most 1920x1080 (-displaypx 1920x1080 on a Retina Mac): scale {DisplayScale.Largest:0.###} here, skipped");
            }

            // ---- 2x is 1x, sharper ---------------------------------------------------------------------------------------------
            // (The shop floor's and the signature mat's 1x and 2x paintings are saved as paint-*.png: painted in code, no pictures.)
            void SavePixels(string name, Color32[] px, int w, int h)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.SetPixels32(px);
                t.Apply(false);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
                Destroy(t);
            }
            {
                var lines = new List<string>();
                bool same = true;
                foreach (var place in new[] { StoryPlaces.ShopFloor, StoryPlaces.Alley, StoryPlaces.Library })
                {
                    var one = StoryBackdrops.DebugPaint(place, 1);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var two = StoryBackdrops.DebugPaint(place, 2);
                    double ms2 = watch.Elapsed.TotalMilliseconds;
                    float diff = MeanDiff(one.pixels.Select(c => (Color)c).ToArray(), one.w, one.h, two.pixels.Select(c => (Color)c).ToArray(), two.w, two.h, out float big);
                    lines.Add($"{place} {diff:0.00} (largest cell {big:0}, 2x painted in {ms2:0} ms)");
                    if (place == StoryPlaces.ShopFloor) { SavePixels("paint-backdrop-1x", one.pixels, one.w, one.h); SavePixels("paint-backdrop-2x", two.pixels, two.w, two.h); }
                    same &= two.w == 2 * one.w && diff <= 3;
                }
                foreach (var (label, theme, side, motif) in new[] { ("space", Playmat.SpaceYou, 0, "space"), ("signature " + signature.Motif, signature.Theme, 1, signature.Motif), ("DARK", Playmat.ForAttribute(0x20), 0, "") })
                {
                    int w1 = motif == "space" ? 1024 : 512;
                    var one = Playmat.DebugPixels(theme, side, motif, w1);
                    var two = Playmat.DebugPixels(theme, side, motif, 2 * w1);
                    float diff = MeanDiff(one, w1, w1 * 3 / 8, two, 2 * w1, w1 * 3 / 4, out float big);
                    lines.Add($"mat {label} {diff:0.00} (largest cell {big:0})");
                    if (motif != "space" && motif != "") { SavePixels("paint-mat-1x", one.Select(c => (Color32)c).ToArray(), w1, w1 * 3 / 8); SavePixels("paint-mat-2x", two.Select(c => (Color32)c).ToArray(), 2 * w1, w1 * 3 / 4); }
                    same &= diff <= 3;
                }
                Report($"a 2x painting shrunk to 1x is the 1x picture (mean difference per channel, 0-255, at most 3: {string.Join(", ", lines)})", same);
            }

            // ---- A bigger display joins: backdrops repainted on a worker (the old one shown meanwhile, then freed), mats in place ----
            {
                var saved = DisplayScale.Debug;
                const string place = StoryPlaces.Library;
                DisplayScale.Debug = (1920, 1080);
                StoryBackdrops.DebugPaintedOnly.Add(place);
                StoryBackdrops.DebugForget(place);
                var small = StoryBackdrops.Get(place);
                int smallW = small.width;
                var holder = Ui.Overlay(transform, "TexelRegrow", 31999);
                var raw = Ui.Stretched("Held", holder, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
                raw.texture = small;
                var matTheme = new Playmat.Theme("#101418", "#283038", "#8090A0"); // (the check's own colours: a mat no screen has painted)
                var mat1 = Playmat.Painted(matTheme, 1);
                int mat1W = mat1.width;
                yield return null;
                DisplayScale.Debug = (3840, 2160);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var during = StoryBackdrops.Get(place);
                double askMs = watch.Elapsed.TotalMilliseconds;
                bool keptOld = during == small, onWorker = StoryBackdrops.DebugRegrowing(place);
                // (Timed with a stopwatch from the ask: Time.unscaledDeltaTime comes a frame late here, so the previous row's
                // long frame (its 2x paints, several seconds) was counted as waiting: 8 to 10 s reported for a 0.95 s regrow.)
                var waitClock = System.Diagnostics.Stopwatch.StartNew();
                float waited = 0;
                int frames = 0;
                Texture2D big = small;
                while (waited < 15f)
                {
                    yield return null; // (StoryScreen's Update pumps the finished paint in)
                    waited = (float)waitClock.Elapsed.TotalSeconds;
                    frames++;
                    big = StoryBackdrops.Get(place);
                    if (big != small) break;
                }
                yield return new WaitForSecondsRealtime(1.5f);
                bool heldAlive = small != null; // (the holder still draws it)
                raw.texture = big;
                yield return new WaitForSecondsRealtime(2.2f);
                bool freed = small == null;
                watch.Restart();
                var mat2 = Playmat.Painted(matTheme, 1);
                double matMs = watch.Elapsed.TotalMilliseconds;
                bool matAskedSmall = mat2 == mat1 && mat2.width == 512; // (asking gives the 512 one at once; a worker grows it)
                var matWatch = System.Diagnostics.Stopwatch.StartNew();
                while (mat2.width < 1024 && matWatch.Elapsed.TotalSeconds < 10) yield return null;
                double matGrowS = matWatch.Elapsed.TotalSeconds;
                bool matInPlace = matAskedSmall && Playmat.Painted(matTheme, 1) == mat1 && mat1W == 512 && mat2.width == 1024;
                Report($"a bigger display joins: the backdrop is repainted on a worker, the old one shown meanwhile, then freed; mats grow in place "
                       + $"(backdrop {smallW} -> {(big != null ? big.width : 0)} wide; asking took {askMs:0.0} ms and gave the old one: {keptOld}, on a worker: {onWorker}, "
                       + $"new one in {waited:0.00} s, at most 4 over {frames} frames (its worker started {StoryBackdrops.DebugRegrowStartedMs:0} ms after the ask and finished at {StoryBackdrops.DebugRegrowDoneMs:0} ms); old kept while drawn: {heldAlive}, destroyed after: {freed}; mat {mat1W} -> {mat2.width} in the same texture: {mat2 == mat1}, "
                       + $"asking took {matMs:0.0} ms and gave the 512 one: {matAskedSmall}, grown on a worker in {matGrowS:0.00} s)",
                    keptOld && onWorker && waited <= 4f && big != null && big != small && big.width == 2 * smallW && heldAlive && freed && matInPlace);
                Destroy(holder.parent.gameObject);
                StoryBackdrops.DebugPaintedOnly.Remove(place);
                StoryBackdrops.DebugForget(place);
                DisplayScale.Debug = saved;
            }

            Note($"Texture2D memory at the end: {MemoryOfAll():0.0} MB; the textures the screens showed: {screensBytes / 1048576.0:0.0} MB in all");
            Debug.Log($"texel check: done, ok {ok}, FAIL {bad}" + (skipped1080 ? "; the 1080p row was skipped: run again with -displaypx 1920x1080 in a 1920x1080 window (the required pair)" : "; the 1080p row ran"));
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(bad > 0 ? 1 : 0);
        }

        /// <summary>Ends the check's duel quietly (the board stays built; the controls as before a duel).</summary>
        private void EndDuelForCheck()
        {
            _paused = true;
            UpdateControls();
        }

        /// <summary>One drawn image: its texture, size at the pretend display, source texels and ratio (null: skipped).</summary>
        private static TexelSeen? MeasureOne(Graphic g, Vector2 drawn, Dictionary<int, (bool solid, bool constX, bool constY)> analysed)
        {
            Texture? texture;
            Vector2 source;
            float? fixedRatio = null;
            if (g is RawImage raw)
            {
                texture = raw.texture;
                if (texture == null) return null;
                source = new Vector2(texture.width * Mathf.Abs(raw.uvRect.width), texture.height * Mathf.Abs(raw.uvRect.height));
                // The slab glass samples its texture (the sticker's masks) only inside _StickerRect (its own local units).
                var mat = raw.material;
                if (mat != null && mat.HasProperty("_StickerRect"))
                {
                    var sr = mat.GetVector("_StickerRect");
                    var rect = raw.rectTransform.rect;
                    if (sr.z - sr.x <= 0 || sr.w - sr.y <= 0 || rect.width <= 0 || rect.height <= 0) return null; // (no sticker shown)
                    drawn = new Vector2(drawn.x * (sr.z - sr.x) / rect.width, drawn.y * (sr.w - sr.y) / rect.height);
                }
            }
            else
            {
                var image = (Image)g;
                var sprite = image.sprite;
                if (sprite == null) return null; // (Texture2D.whiteTexture)
                texture = sprite.texture;
                if (texture == null) return null;
                source = sprite.rect.size;
                bool nine = (image.type == Image.Type.Sliced || image.type == Image.Type.Tiled) && sprite.border.sqrMagnitude > 0;
                if (nine)
                {
                    // A 9-slice's corners: border texels over (pixels per unit x the multiplier) local units, at the element's scale.
                    float ppu = image.pixelsPerUnit * image.pixelsPerUnitMultiplier;
                    var rect = image.rectTransform.rect;
                    float localToDrawn = rect.width > 0 ? drawn.x / rect.width : 0;
                    float ratio = ppu > 0 ? localToDrawn / ppu : 0;
                    // (A rect smaller than its two borders draws them shrunk.)
                    float bw = (sprite.border.x + sprite.border.z) / Mathf.Max(ppu, 1e-4f), bh = (sprite.border.y + sprite.border.w) / Mathf.Max(ppu, 1e-4f);
                    float shrink = Mathf.Min(1, bw > 0 ? rect.width / bw : 1, bh > 0 ? rect.height / bh : 1);
                    fixedRatio = ratio * shrink;
                }
                else if (image.preserveAspect && source.x > 0 && source.y > 0)
                {
                    float fit = Mathf.Min(drawn.x / source.x, drawn.y / source.y);
                    drawn = source * fit;
                }
            }
            if (texture == Texture2D.whiteTexture || texture.width <= 1 && texture.height <= 1) return null;
            if (texture is RenderTexture rt && Mathf.Abs(rt.width - Screen.width) <= 2 && Mathf.Abs(rt.height - Screen.height) <= 2) return null;
            if (source.x <= 0 || source.y <= 0) return null;
            var (solid, constX, constY) = Analyse(texture, analysed);
            if (solid) return null;
            float rx = constX ? 0 : drawn.x / source.x, ry = constY ? 0 : drawn.y / source.y;
            float r = fixedRatio ?? Mathf.Max(rx, ry);
            if (fixedRatio == null && constX && constY) return null;
            return new TexelSeen
            {
                Name = $"{(texture.name.Length > 0 ? texture.name : "(unnamed)")} [{PathOf(g.transform)}]",
                Texture = texture, Drawn = drawn, Source = source, Ratio = r, Allowed = AllowedSoft(texture, r, drawn), Elsewhere = ElsewhereOf(texture),
            };
        }

        /// <summary>Why a texture may be drawn soft (art: new art is deferred), by where it comes from; null: it may not.</summary>
        private static string? AllowedSoft(Texture texture, float ratio, Vector2 drawn)
        {
            if (Playmat.DebugIsPicture(texture)) return "a mat picture";
            // Painted for this display: drawn as soft as main's painting at 1080p, by design (painted mats 3.75x, the space mat 1.88x,
            // backdrops 2x there), and no softer. Worked out here, not with DisplayScale.Pixels (the function under test): the
            // display's scale s (capped at the painters' 2x), the 1080p width w1, so the texture must be at least w1 x s wide, and
            // its ratio at most this rect's 1080p ratio (drawn layout units over w1) x 1.05, times s / 2 above the cap.
            int units = Playmat.DebugPaintedMotif(texture) is string motif ? (motif == "space" ? 1024 : 512) : StoryBackdrops.DebugIsPainted(texture) ? StoryBackdrops.Width : 0;
            if (units > 0)
            {
                float s = DisplayScale.Current, sCapped = Mathf.Clamp(s, 1f, 2f);
                float wantW = units * sCapped, ratio1080 = drawn.x / s / units, bound = ratio1080 * 1.05f * Mathf.Max(1f, s / 2f);
                string kind = units == StoryBackdrops.Width && StoryBackdrops.DebugIsPainted(texture) ? "a painted backdrop" : "a painted mat";
                if (texture.width >= wantW - 0.5f && ratio <= bound)
                    return $"{kind} at this display's size (at least {wantW:0} wide; {ratio:0.00}x within main's 1080p {ratio1080:0.00}x x 1.05)";
                return null;
            }
            if (StoryBackdrops.DebugIsArt(texture) && !StoryBackdrops.DebugArtShrunk(texture)) return "a backdrop file at its own size";
            if (CardView.Art != null && texture.name.StartsWith("art ", StringComparison.Ordinal))
            {
                var parts = ArtLoader.PlainName(texture).Split(' ');
                if (parts.Length >= 2 && uint.TryParse(parts[1], out var code)
                    && (CardView.Art.Get(code) == texture || (parts[parts.Length - 1] == "full" && CardView.Art.GetFull(code) == texture)))
                    return "a card picture";
                // The duel wall's pictures and the title's drift (CardArt.Wall) carry the same loader name: "art <code>[ <style>]",
                // given only to card picture files (CardArt.Files).
                if (parts.Length >= 2 && parts.Length <= 3 && parts[0] == "art" && uint.TryParse(parts[1], out _)) return "a card picture (its loader's name)";
            }
            return null;
        }

        /// <summary>Textures the old ramp rule (small second differences) dropped along an axis and the straight-line rule doesn't.</summary>
        private static readonly HashSet<int> OldRampOnly = new HashSet<int>();

        /// <summary>Whether a texture is one colour, or constant along x (every row the same) or y, within 2/255 (read back when at most 1024 a side).</summary>
        private static (bool solid, bool constX, bool constY) Analyse(Texture t, Dictionary<int, (bool, bool, bool)> cache)
        {
            if (cache.TryGetValue(t.GetInstanceID(), out var known)) return known;
            (bool, bool, bool) result = (false, false, false);
            if (t.width <= 1024 && t.height <= 1024 && !(t is RenderTexture))
            {
                int w = t.width, h = t.height;
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(t, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                read.Apply(false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = read.GetPixels32();
                Destroy(read);
                bool Near(Color32 a, Color32 b) => Math.Abs(a.r - b.r) <= 2 && Math.Abs(a.g - b.g) <= 2 && Math.Abs(a.b - b.b) <= 2 && Math.Abs(a.a - b.a) <= 2;
                bool constX = true, constY = true;
                for (int y = 0; y < h && constX; y++)
                    for (int x = 1; x < w; x++) if (!Near(px[y * w + x], px[y * w])) { constX = false; break; }
                for (int x = 0; x < w && constY; x++)
                    for (int y = 1; y < h; y++) if (!Near(px[y * w + x], px[x])) { constY = false; break; }
                // A linear ramp along an axis magnifies exactly under bilinear filtering (a bigger texture would draw the same
                // pixels), so that axis counts as constant. Linear means a true straight line over the whole axis: every texel within
                // 2/255 of the line between that row's (or column's) two end texels, per channel. (Small second differences alone
                // would also pass slow curves: wide glows, soft shadows.)
                bool Near3(Color32 p, Color32 a, Color32 b, float t) => Math.Abs(p.r - (a.r + (b.r - a.r) * t)) <= 2.5f && Math.Abs(p.g - (a.g + (b.g - a.g) * t)) <= 2.5f
                                                                     && Math.Abs(p.b - (a.b + (b.b - a.b) * t)) <= 2.5f && Math.Abs(p.a - (a.a + (b.a - a.a) * t)) <= 2.5f;
                bool linX = !constX && w >= 3, linY = !constY && h >= 3;
                for (int y = 0; y < h && linX; y++)
                    for (int x = 1; x + 1 < w; x++) if (!Near3(px[y * w + x], px[y * w], px[y * w + w - 1], x / (float)(w - 1))) { linX = false; break; }
                for (int x = 0; x < w && linY; x++)
                    for (int y = 1; y + 1 < h; y++) if (!Near3(px[y * w + x], px[x], px[(h - 1) * w + x], y / (float)(h - 1))) { linY = false; break; }
                // (The rule before this round, kept only to list what it dropped and this one doesn't: second differences within 2/255.)
                bool Flat(Color32 a, Color32 b, Color32 c) => Math.Abs(a.r - 2 * b.r + c.r) <= 2 && Math.Abs(a.g - 2 * b.g + c.g) <= 2
                                                             && Math.Abs(a.b - 2 * b.b + c.b) <= 2 && Math.Abs(a.a - 2 * b.a + c.a) <= 2;
                bool oldX = !constX && w >= 3, oldY = !constY && h >= 3;
                for (int y = 0; y < h && oldX; y++)
                    for (int x = 1; x + 1 < w; x++) if (!Flat(px[y * w + x - 1], px[y * w + x], px[y * w + x + 1])) { oldX = false; break; }
                for (int x = 0; x < w && oldY; x++)
                    for (int y = 1; y + 1 < h; y++) if (!Flat(px[(y - 1) * w + x], px[y * w + x], px[(y + 1) * w + x])) { oldY = false; break; }
                if ((oldX && !linX) || (oldY && !linY)) OldRampOnly.Add(t.GetInstanceID());
                bool solid = constX && constY;
                result = (solid, constX || linX, constY || linY);
            }
            cache[t.GetInstanceID()] = result;
            return result;
        }

        /// <summary>A texture's GPU memory estimate: every mip level in its format.</summary>
        private static long TextureBytes(Texture t)
        {
            long sum = 0;
            int mips = Mathf.Max(1, t.mipmapCount);
            for (int m = 0; m < mips; m++)
                sum += GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1, t.width >> m), Mathf.Max(1, t.height >> m), t.graphicsFormat);
            return sum;
        }

        /// <summary>Every Texture2D in memory, in MB (the estimate above).</summary>
        private static double MemoryOfAll() => Resources.FindObjectsOfTypeAll<Texture2D>().Sum(t => TextureBytes(t)) / 1048576.0;

        private static string PathOf(Transform t)
        {
            var names = new List<string>();
            for (var p = t; p != null && names.Count < 3; p = p.parent) names.Add(p.name);
            names.Reverse();
            return string.Join("/", names);
        }

        /// <summary>
        /// The mean difference per channel (0-255) between a 1x picture and a 2x one shrunk 2 x 2 to it; <paramref name="worst"/> the
        /// largest mean over a 16 x 16 cell (a moved or resized feature shows there, where the mean would hide it).
        /// </summary>
        private static float MeanDiff(Color[] one, int w, int h, Color[] two, int w2, int h2, out float worst)
        {
            worst = 0;
            if (w2 != 2 * w || h2 != 2 * h) return 999;
            double sum = 0;
            var cells = new double[(w / 16 + 1) * (h / 16 + 1)];
            int cw = w / 16 + 1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var a = two[2 * y * w2 + 2 * x] + two[2 * y * w2 + 2 * x + 1] + two[(2 * y + 1) * w2 + 2 * x] + two[(2 * y + 1) * w2 + 2 * x + 1];
                    a /= 4;
                    var b = one[y * w + x];
                    double d = (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b)) / 3.0 * 255;
                    sum += d;
                    cells[(y / 16) * cw + x / 16] += d;
                }
            for (int i = 0; i < cells.Length; i++) worst = Mathf.Max(worst, (float)(cells[i] / 256));
            return (float)(sum / (w * h));
        }

        /// <summary>The painted textures' hashes as made now (for the 1080p row).</summary>
        private static Dictionary<string, ulong> PaintHashes()
        {
            var hashes = new Dictionary<string, ulong>();
            ulong Of(IEnumerable<Color32> pixels)
            {
                ulong h = 14695981039346656037;
                foreach (var c in pixels) { h = (h ^ c.r) * 1099511628211; h = (h ^ c.g) * 1099511628211; h = (h ^ c.b) * 1099511628211; h = (h ^ c.a) * 1099511628211; }
                return h;
            }
            hashes["space 0"] = LaunchHashes.OfTexture(Playmat.Painted(Playmat.SpaceYou, 0, "space"));
            hashes["space 1"] = LaunchHashes.OfTexture(Playmat.Painted(Playmat.SpaceThem, 1, "space"));
            hashes["mat DARK 0"] = LaunchHashes.OfTexture(Playmat.Painted(Playmat.ForAttribute(0x20), 0));
            foreach (var id in Playmat.Signatures.Keys.OrderBy(k => k, StringComparer.Ordinal).Take(4))
                hashes[$"mat {id} 1"] = LaunchHashes.OfTexture(Playmat.Painted(Playmat.Signatures[id].Theme, 1, Playmat.Signatures[id].Motif));
            foreach (var place in new[] { StoryPlaces.ShopFloor, StoryPlaces.Alley, StoryPlaces.Library, StoryPlaces.Depot })
                hashes["backdrop " + place] = Of(StoryBackdrops.DebugPaint(place, StoryBackdrops.PaintScale).pixels);
            hashes["hud fill"] = LaunchHashes.OfTexture(HudShapes.RoundedFill.texture);
            hashes["hud edge"] = LaunchHashes.OfTexture(HudShapes.RoundedEdge.texture);
            hashes["hud glow"] = LaunchHashes.OfTexture(HudShapes.RoundedGlow.texture);
            hashes["hud circle"] = LaunchHashes.OfTexture(HudShapes.Circle.texture);
            return hashes;
        }
    }
}

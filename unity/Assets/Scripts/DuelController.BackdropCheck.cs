using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The theme check's story backdrops (<see cref="StoryBackdrops"/>): a scene from every place, shot on its first spoken
    /// line ("theme-story-&lt;place&gt;.png"), each backdrop its own and dim where the box, the name plate and the portraits
    /// stand (before the first story: every place without art painted ahead, no art loaded yet, and every art file loading with its brightness map when asked, JAK-198); the Every Era epilogue's two scenes
    /// crossfading from the back room to a cold corkboard (its backdrop forgotten first, so it loads on the click) in
    /// about the fade's time, no jump (shot before, during and after); and the same two under Reduced motion, swapped at once. Played on a throwaway profile (nothing is marked
    /// seen in the save).
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The brightest a backdrop may be (mean luma) overall, behind the portraits, and in the strip over the box and plate.</summary>
        private const float BackdropMeanMax = 0.2f, BackdropFigureMax = 0.14f, BackdropPlateMax = 0.2f;

        private IEnumerator StoryBackdropShots(Func<string, IEnumerator> shot, Action<string, bool> report)
        {
            string PlaceOf(StoryScene s) => StoryPlaces.Of(s, _campaign.AlleyData, _campaign.Library);
            var reader = new Profile();
            var partner = _roster.First(p => p.Id == "kit"); // The hall opens with a partner line.
            var reducedBefore = FxSettings.ReducedMotionOverride;
            FxSettings.ReducedMotionOverride = false;
            // JAK-198: a place with an art file loads it the first time a scene needs it, not at launch; a place without one is
            // painted ahead on a worker. Read before any story: nothing with an art file loaded yet; every place without one has
            // its painted backdrop ready (waited for, never painted here, so a missing warm-up shows); then every art file loads
            // when asked, with its brightness map. A place whose art won't load must have its painting ready instead.
            var withArt = StoryPlaces.Known.Where(StoryBackdrops.DebugHasArt).ToList();
            // (A story the check's own screens played before this, the Road's result story, may load its places: those count.)
            var early = StoryBackdrops.DebugLoadedBeforeStory.Distinct().ToList();
            var noArt = StoryPlaces.Known.Except(withArt).ToList();
            for (float until = Time.realtimeSinceStartup + 10; !noArt.All(StoryBackdrops.DebugPaintedReady) && Time.realtimeSinceStartup < until;) yield return null;
            var missing = noArt.Where(k => !StoryBackdrops.DebugPaintedReady(k)).ToList();
            foreach (var place in withArt)
                if (!StoryBackdrops.DebugLoadArt(place) && !StoryBackdrops.DebugPaintedReady(place)) missing.Add(place + " (its art didn't load)");
            report($"every place has something to show before any story played ({withArt.Count} with art, loaded when asked, art and brightness map; "
                   + $"{noArt.Count} painted ahead; nothing to show: [{string.Join(", ", missing)}]), and no art loaded before the first story "
                   + $"(loaded early: [{string.Join(", ", early)}])",
                missing.Count == 0 && early.Count == 0);

            // A scene from every place, on its first spoken line.
            var shown = new List<string>();
            var textures = new HashSet<Texture>();
            var readings = new List<string>();
            bool dim = true, themed = true;
            foreach (var place in StoryPlaces.Known)
            {
                var scene = _story.Scenes.FirstOrDefault(s => PlaceOf(s) == place);
                if (scene == null) { shown.Add(place + " (no scene)"); continue; }
                _storyScreen.Play(new[] { scene }, reader, partner, () => { });
                yield return null;
                for (int i = 0; i < 12 && _storyScreen.IsOpen && _storyScreen.DebugSpeaker.Length == 0; i++)
                {
                    _storyScreen.DebugAdvance();
                    yield return null;
                }
                _storyScreen.DebugAdvance(); // the line typed in whole
                yield return new WaitForSecondsRealtime(0.3f);
                yield return shot($"story-{place}");
                if (_storyScreen.IsOpen && _storyScreen.DebugPlace == place && _storyScreen.DebugBackdrop is Texture t && !_storyScreen.DebugFading)
                {
                    shown.Add(place);
                    textures.Add(t);
                }
                else shown.Add($"{place} (showed {_storyScreen.DebugPlace})");
                themed &= (_storyScreen.DebugBoxColor == UiTheme.BackAlley.PanelDeep) == StoryPlaces.IsAlley(place);
                float all = StoryBackdrops.Brightness(place, 0, 0, 1920, 1080) ?? 1;
                float figure = StoryBackdrops.Brightness(place, 140, 250, 460, 390) ?? 1;
                float plate = StoryBackdrops.Brightness(place, 160, 540, 1600, 100) ?? 1;
                readings.Add($"{place} {all:F2}/{figure:F2}/{plate:F2}");
                dim &= all <= BackdropMeanMax && figure <= BackdropFigureMax && plate <= BackdropPlateMax;
                _storyScreen.DebugFinish();
                yield return null;
            }
            report($"story backdrops: a scene in each of the {StoryPlaces.Known.Count} places shows that place's own backdrop ({string.Join(", ", shown)}; {textures.Count} distinct), "
                   + "the box in its theme (the alley's dark iron in the alley's places)", shown.All(StoryPlaces.IsKnown) && textures.Count == StoryPlaces.Known.Count && themed);
            report($"story backdrops stay dim behind the box, the name plate and the portraits (mean / portraits' corner / over the box, at most "
                   + $"{BackdropMeanMax} / {BackdropFigureMax} / {BackdropPlateMax}: {string.Join(", ", readings)})", dim);

            // Exercise every restoration stage in the story frame without spending DP or changing the save.
            var busScene = _story.Scenes.FirstOrDefault(s => PlaceOf(s) == StoryPlaces.Bus);
            var busTextures = new HashSet<Texture>();
            var savedStage = _storyScreen.BusStage;
            try
            {
                if (busScene != null)
                    for (int stage = 0; stage <= Road.MaxBusStage; stage++)
                    {
                        _storyScreen.BusStage = () => stage;
                        _storyScreen.Play(new[] { busScene }, reader, null, () => { });
                        yield return null;
                        for (int i = 0; i < 12 && _storyScreen.IsOpen && _storyScreen.DebugSpeaker.Length == 0; i++)
                        {
                            _storyScreen.DebugAdvance();
                            yield return null;
                        }
                        _storyScreen.DebugAdvance();
                        yield return new WaitForSecondsRealtime(0.3f);
                        yield return shot($"story-bus-{stage}");
                        if (_storyScreen.DebugBackdrop is Texture t && t == StoryBackdrops.Get(StoryPlaces.Bus, stage))
                            busTextures.Add(t);
                        _storyScreen.DebugFinish();
                        yield return null;
                    }
            }
            finally { _storyScreen.BusStage = savedStage; }
            report($"Kit's bus uses a distinct backdrop at each stage ({busTextures.Count} textures)",
                busTextures.Count == Road.MaxBusStage + 1);

            // The Every Era epilogue: two scenes in two rooms, a crossfade between them.
            var epilogue = _story.Scenes.Where(s => s.Trigger == "cupclear:" + _campaign.Library.Final.Name).ToList();
            IEnumerator ToNextPlace(string from)
            {
                for (int i = 0; i < 60 && _storyScreen.IsOpen && _storyScreen.DebugPlace == from; i++)
                {
                    _storyScreen.DebugAdvance();
                    yield return null;
                }
            }
            int fadesBefore = _storyScreen.Crossfades;
            // Load the corkboard cold on the click, whether from disk or painted in code.
            StoryBackdrops.DebugForget(StoryPlaces.Corkboard);
            bool wasCold = !StoryBackdrops.IsReady(StoryPlaces.Corkboard);
            _storyScreen.Play(epilogue, reader, null, () => { });
            yield return new WaitForSecondsRealtime(0.3f);
            var firstPlace = _storyScreen.DebugPlace;
            var firstTexture = _storyScreen.DebugBackdrop;
            yield return shot("story-epilogue-1");
            yield return ToNextPlace(firstPlace);
            float fadeStart = Time.realtimeSinceStartup;
            var secondPlace = _storyScreen.DebugPlace;
            // One frame in: the long frame is clamped, so the corkboard has barely begun to show.
            float firstStep = _storyScreen.DebugFadeAlpha;
            bool fading = _storyScreen.DebugFading && _storyScreen.DebugSettledBackdrop == firstTexture;
            // The fade advances by each frame's unscaled time clamped to StoryScreen.MaxStep (1/30 s): sum the same clamped steps
            // frame by frame, so the check measures in the fade's own clock (wall time and Unity's frame times can disagree by
            // tens of ms on this Mac, which put the wall-clock reading at 0.54 s against a 0.54 s floor).
            const float maxStep = 1f / 30;
            var clock = new float[2]; // the fade's clock so far, frames counted: summed every frame, the shot's frames included
            IEnumerator Count()
            {
                while (_storyScreen.DebugFading)
                {
                    yield return null;
                    clock[0] += Mathf.Min(Time.unscaledDeltaTime, maxStep);
                    clock[1]++;
                }
            }
            var counting = StartCoroutine(Count());
            yield return new WaitForSecondsRealtime(StoryScreen.FadeSeconds * 0.45f);
            yield return shot("story-epilogue-crossfade");
            bool midway = _storyScreen.DebugFading;
            while (_storyScreen.DebugFading && Time.realtimeSinceStartup < fadeStart + 5) yield return null;
            yield return null; // the counter's last frame
            StopCoroutine(counting);
            float fadeClock = clock[0];
            int frames = (int)clock[1];
            float took = Time.realtimeSinceStartup - fadeStart;
            bool loadedOnClick = wasCold && StoryBackdrops.IsReady(StoryPlaces.Corkboard);
            yield return new WaitForSecondsRealtime(0.2f);
            _storyScreen.DebugAdvance();
            yield return null;
            yield return shot("story-epilogue-2");
            bool settled = !_storyScreen.DebugFading && _storyScreen.DebugSettledBackdrop == _storyScreen.DebugBackdrop && _storyScreen.DebugBackdrop != firstTexture;
            int fades = _storyScreen.Crossfades - fadesBefore;
            _storyScreen.DebugFinish();
            yield return null;
            report($"the Every Era epilogue's {epilogue.Count} scenes play in two places ({string.Join(" then ", epilogue.Select(PlaceOf))}): the backdrop crossfades "
                   + $"from {firstPlace} to {secondPlace} ({fades} crossfade; fading over the old one {fading}, midway {midway}, settled {settled})",
                epilogue.Count == 2 && firstPlace == StoryPlaces.BackRoom && secondPlace == StoryPlaces.Corkboard && fades == 1 && fading && midway && settled);
            // The floor: before fadeStart one step (the cold frame, clamped to exactly maxStep) is already taken, so the rest of the
            // fade needs FadeSeconds - maxStep of its own clock (the last step can only overshoot, never fall short); 1 ms for the
            // float sum. In frames, at most maxStep a frame, that is at least 17 frames whatever the frame rate, so a fade that
            // jumps (done in a frame or two) fails on both counts. The shots (the capture frame wasn't counted before) and wall
            // time stay bounded above by 1.5 s.
            float floor = StoryScreen.FadeSeconds - maxStep - 0.001f;
            int fewestFrames = Mathf.CeilToInt(floor / maxStep);
            report($"a cold place's crossfade doesn't jump: the corkboard loaded on the click ({loadedOnClick}), {firstStep:F3} shown after that frame, "
                   + $"then {fadeClock:F3} s of the fade's own clock over {frames} frames (at least {floor:F3} s and {fewestFrames} frames; its time {StoryScreen.FadeSeconds} s, "
                   + $"one {maxStep:F3} s step taken on the cold frame), {took:F2} s on the wall clock (at most 1.5 s with the shots)",
                loadedOnClick && firstStep <= 0.1f && fadeClock >= floor && frames >= fewestFrames && took <= 1.5f);

            // Reduced motion: the same two, the backdrop swapped at once.
            FxSettings.ReducedMotionOverride = true;
            fadesBefore = _storyScreen.Crossfades;
            _storyScreen.Play(epilogue, reader, null, () => { });
            yield return null;
            var before = _storyScreen.DebugBackdrop;
            yield return ToNextPlace(_storyScreen.DebugPlace);
            bool swapped = !_storyScreen.DebugFading && _storyScreen.DebugSettledBackdrop == _storyScreen.DebugBackdrop && _storyScreen.DebugBackdrop != before
                && _storyScreen.DebugPlace == StoryPlaces.Corkboard && _storyScreen.Crossfades == fadesBefore;
            _storyScreen.DebugFinish();
            yield return null;
            report($"under Reduced motion the epilogue's backdrop swaps at once, no crossfade ({_storyScreen.Crossfades - fadesBefore})", swapped);
            FxSettings.ReducedMotionOverride = reducedBefore;
        }
    }
}

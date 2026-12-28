using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Ygo.Engine.Audio;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// -startupcheck's JAK-198 rows (each with the mutant that must fail it, and only it):
    /// <list type="number">
    /// <item>The launch's space mats have the pixels the main thread painted before JAK-198, both sides (hashes recorded per platform, else a main-thread paint; mutant "matconst").</item>
    /// <item>They were painted on workers, none on the main thread while launch ran (mutant "syncmats").</item>
    /// <item>The launch didn't wait for them: at most 20 ms, main's 0 (JAK-212: they are made at main's 1024 x 384 and grown on a worker afterwards; mutant "bigmats").</item>
    /// <item>A duel set up before the mat workers finish still gets the finished mats (held workers; mutant "skipmatwait").</item>
    /// <item>Every effect and music clip exists after PrepareNow, with the sample count and hash the main thread synthesises (mutant "dropclip").</item>
    /// <item>A Sounds.Play before the samples worker finishes finds its clip, whatever the volumes (held worker; mutant "skipsoundwait").</item>
    /// <item>A sound whose samples can't be made fails once: logged once, left out, not tried again (mutant "rethrowclip").</item>
    /// <item>The title wall decodes no HD file for a card with an ordinary picture and shows an HD-only card's HD one (the check's
    /// own flat-colour pictures, for cards no launch folder has; mutant "wallhd").</item>
    /// <item>Every wall face is filled within 3 s, at launch and on the HD test wall (mutant "nowallfill"). The launch's wall is
    /// read before a key closes the title. With this run's fillers (<see cref="WriteStartupFillers"/>) it must have had pictures
    /// to fill in; without them (-pics, a used -mods) it may have none, and the row says the launch half tested nothing.</item>
    /// <item>On a wall of 54 cards with only an HD picture, no frame's main-thread wall work is over 20 ms and no picture is made
    /// wholly on the main thread (JAK-199; mutants "wallsync", "wallworkerthrow").</item>
    /// <item>No story backdrop is loaded at launch, and a scene queue has every place's backdrop and brightness map before its
    /// first frame (mutants "warmbackdrops", "skipbackdrops").</item>
    /// </list>
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// The space mats' pixels as the main thread painted them before JAK-198 (FNV-1a of their Color32s), yours and theirs, by
        /// platform: recorded on a Mac (Apple silicon) from main 8d67339's painter. Another platform's floating point may differ in
        /// the last bit: with no record there, the row compares with a fresh main-thread paint and logs the hashes to record.
        /// </summary>
        private static readonly Dictionary<string, ulong[]> SpaceMatHashes = new Dictionary<string, ulong[]>
        {
            ["mac"] = new[] { 0xe90d17135e0cc7f6UL, 0xd383ce7645ffd31bUL },
        };

        private static string HashPlatform =>
            Application.platform is RuntimePlatform.OSXPlayer or RuntimePlatform.OSXEditor ? "mac"
            : Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor ? "windows"
            : Application.platform.ToString().ToLowerInvariant();

        private IEnumerator LaunchSpeedRows(string folder, Action<string, bool> Report, Action<string> Note)
        {
            // ---- The wall at launch: filled within 3 s of the title opening ----
            // (Recorded by the keys probe before its fresh press; here where there is no probe.)
            yield return RecordLaunchFill();
            var (launchWaiting, launchFill, launchLeft, launchStopped) = _launchFill!.Value;
            // (Nothing waiting is right when every picture was in memory or the disk cache, or there was none; never with fillers.)
            bool launchUntested = launchWaiting == 0 && StartupFillers.Count == 0;

            // ---- The wall with an HD folder: the check's own flat-colour pictures (never -pics or the player's), for cards it picks
            // that no launch folder has a picture of. Ordinary ones 177 x 254 (under ArtLoader.CompressFrom: never in the disk
            // cache, so each is really decoded); HD ones 600 x 875, for the same cards and for six more that have only an HD one
            // (those must show it, as before JAK-198). ----
            var saved = CardView.Art!;
            var testRoot = Path.Combine(folder, "wall-test");
            if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true);
            var ordinaryFolder = Path.Combine(testRoot, "pics");
            var hdFolder = Path.Combine(testRoot, "hd");
            Directory.CreateDirectory(ordinaryFolder);
            Directory.CreateDirectory(hdFolder);
            var installed = new HashSet<uint>(saved.Installed);
            var pool = _cardPack!.All.Where(i => i.Alias == 0 && !installed.Contains(i.Code)).Select(i => i.Code).OrderBy(c => c).ToList();
            if (pool.Count < 54) pool = _cardPack.All.Where(i => i.Alias == 0).Select(i => i.Code).OrderBy(c => c).ToList();
            var both = pool.Take(48).ToList();
            var hdOnly = pool.Skip(48).Take(6).ToList();
            var codes = both.Concat(hdOnly).ToList();
            int writtenOrdinary = 0, writtenHd = 0;
            var hdFiles = new List<string>();
            foreach (var code in both) { WriteFlatPicture(Path.Combine(ordinaryFolder, code + ".jpg"), 177, 254, code, 0); writtenOrdinary++; }
            foreach (var code in codes)
            {
                var path = Path.Combine(hdFolder, code + ".jpg");
                ArtLoader.Uncache(path);
                WriteFlatPicture(path, 600, 875, code, 40);
                hdFiles.Add(path);
                writtenHd++;
            }
            var test = new CardArt(_cardPack, _modsRoot, ordinaryFolder, new List<string> { hdFolder });
            CardView.Art = test;
            _title.DebugRedrawWall(codes);
            for (float until = Time.realtimeSinceStartup + 3.5f; _title.DebugWallFilledAfter < 0 && Time.realtimeSinceStartup < until;) yield return null;
            for (int f = 0; f < 2; f++) yield return null; // (the fill's last frame measured)
            float hdFill = _title.DebugWallFilledAfter;
            var mixedFrames = WallFrames($"{both.Count} ordinary + {hdOnly.Count} HD-only");
            int hdLeft = _title.DebugWallPending;
            var (faces, pictures) = _title.DebugWallPictures;
            // Every test card's wall picture, decoded here if the fill left it (so this row reads which file the wall takes, and
            // the fill row whether faces fill in).
            int found = codes.Count(code => test.WallPicture(code, decode: true, out _) != null);
            Report($"the title wall decodes no HD file for a card with an ordinary picture, and shows an HD-only card's HD one ({writtenOrdinary} ordinary "
                   + $"and {writtenHd} HD flat-colour files written for {codes.Count} cards, {hdOnly.Count} of them HD-only: {test.WallDecodes} decoded, "
                   + $"{test.WallHdDecodes} HD for cards with an ordinary picture, {test.WallHdOnlyDecodes} HD-only; a picture for {found} of {codes.Count}; "
                   + $"{pictures} of {faces} faces showing one)",
                writtenOrdinary == both.Count && test.WallDecodes >= both.Count && test.WallHdDecodes == 0
                && test.WallHdOnlyDecodes == hdOnly.Count && found == codes.Count);
            Report($"every wall face is filled within 3 s of the title opening ({(launchUntested ? "nothing to fill at launch: not tested" : $"at launch: {launchWaiting} waiting when it opened, {(launchStopped ? "a key closed the title first, its fill stopped (the keys row's failure)" : launchFill < 0 ? "not yet" : $"{launchFill:0.00} s")}, {launchLeft} left")}; "
                   + $"with the HD folder: {(hdFill < 0 ? "not yet" : $"{hdFill:0.00} s")}, {hdLeft} left)",
                (launchUntested || (launchWaiting > 0 && (launchStopped || (launchFill >= 0 && launchFill <= 3 && launchLeft == 0)))) && hdFill >= 0 && hdFill <= 3 && hdLeft == 0);

            // ---- A wall of HD-only cards (JAK-199): real HD pictures' size, and noisy, so each costs what a real one does ----
            var onlyFolder = Path.Combine(testRoot, "hd-only");
            var emptyFolder = Path.Combine(testRoot, "no-pics");
            Directory.CreateDirectory(onlyFolder);
            Directory.CreateDirectory(emptyFolder);
            var noisy = WriteNoisyPictures(onlyFolder, codes);
            var allHd = new CardArt(_cardPack, _modsRoot, emptyFolder, new List<string> { onlyFolder });
            _title.Close(); // (lets go of the last wall's pictures)
            CardView.Art = allHd;
            for (int f = 0; f < 5; f++) yield return null; // (writing the files took a while: not in the fill's frames)
            _title.DebugRedrawWall(codes);
            for (float until = Time.realtimeSinceStartup + 5; _title.DebugWallFilledAfter < 0 && Time.realtimeSinceStartup < until;) yield return null;
            for (int f = 0; f < 2; f++) yield return null;
            var worst = _title.DebugWallFrames;
            // (A fill that never began though every face waited for one, nowallfill, is the row above's failure. Any other must have
            // shown every card's picture here: a wall with nothing waiting would test nothing.)
            int waitingHd = _title.DebugWallPendingAtOpen, shownHd = _title.DebugWallPictures.pictures;
            bool neverBegan = worst.frames == 0 && waitingHd == codes.Count;
            var wrongHd = new List<string>();
            if (worst.work > 20) wrongHd.Add($"over the limit ({worst.work:0.0} ms)");
            if (allHd.WallHdOnlyOnMain > 0) wrongHd.Add($"{allHd.WallHdOnlyOnMain} made on the main thread");
            if (!neverBegan)
            {
                if (waitingHd != codes.Count) wrongHd.Add($"only {waitingHd} of {codes.Count} faces waiting when it opened");
                if (_title.DebugWallFilledAfter < 0 || shownHd != codes.Count || allHd.WallHdOnlyDecodes != codes.Count)
                    wrongHd.Add($"not all shown ({shownHd} of {codes.Count}, {allHd.WallHdOnlyDecodes} decoded)");
            }
            Report($"no frame spends over 20 ms on the title wall's pictures, and no HD-only one is made wholly on the main thread ({(wrongHd.Count == 0 ? "" : $"FAILED: {string.Join("; ", wrongHd)}; ")}{allHd.WallHdOnlyOnMain} of "
                   + $"{allHd.WallHdOnlyDecodes} were; {shownHd} of {codes.Count} shown{(neverBegan ? $", {waitingHd} waiting but the fill never began: the row above" : "")}). "
                   + $"{WallFrames($"{codes.Count} HD-only")}. {mixedFrames}",
                wrongHd.Count == 0);
            _title.Close();
            CardView.Art = saved;
            foreach (var path in noisy) ArtLoader.Uncache(path);
            Directory.Delete(onlyFolder, true);
            foreach (var path in hdFiles) ArtLoader.Uncache(path); // (the disk cache keeps none of the check's files)
            _title.Open();

            // ---- The mats ----
            // (JAK-212: the launch's workers paint main's 1024 x 384 mats; on a bigger display each is grown on a worker after
            // launch. Three comparisons: the launch's mats, as made, with a main-thread paint of their size; a 1024 x 384 paint
            // with the record (main's pixels, on every display); the grown mat with a main-thread paint of the display's size.)
            double launchWaited = Playmat.DebugSpaceWaitedMs;
            for (float until = Time.realtimeSinceStartup + 10; Playmat.DebugGrowing > 0 && Time.realtimeSinceStartup < until;) yield return null;
            var hashes = Playmat.DebugLaunchHashes.ToArray();
            int launchW = Playmat.DebugLaunchWidth;
            var launchMain = new[] { Playmat.DebugMainThreadHashAt(0, launchW), Playmat.DebugMainThreadHashAt(1, launchW) };
            var atRecord = new[] { Playmat.DebugRecordSizeHash(0), Playmat.DebugRecordSizeHash(1) };
            var grown = new[] { (Playmat.SpaceYou, 0), (Playmat.SpaceThem, 1) }.Select(m => Playmat.Painted(m.Item1, m.Item2, "space")).ToArray();
            var grownHashes = grown.Select(t => LaunchHashes.OfTexture(t)).ToArray();
            var grownMain = new[] { Playmat.DebugMainThreadHash(0), Playmat.DebugMainThreadHash(1) };
            bool recorded = SpaceMatHashes.TryGetValue(HashPlatform, out var wantMats);
            if (!recorded) Note($"space mat hashes for {HashPlatform} (none recorded; add to SpaceMatHashes): yours {atRecord[0]:x16}, theirs {atRecord[1]:x16}");
            bool sameAsMain = hashes.SequenceEqual(launchMain), sameAsRecord = !recorded || atRecord.SequenceEqual(wantMats!), grownSame = grownHashes.SequenceEqual(grownMain);
            Report($"the launch's space mats have the main thread's pixels (made at {launchW} wide: yours {hashes[0]:x16}, main thread {launchMain[0]:x16}; theirs {hashes[1]:x16}, main thread {launchMain[1]:x16}; "
                   + "at 1024x384 " + (recorded ? $"recorded for {HashPlatform}: yours {atRecord[0]:x16}, want {wantMats![0]:x16}; theirs {atRecord[1]:x16}, want {wantMats[1]:x16}" : $"no record for {HashPlatform}: not compared")
                   + $"; grown to {grown[0].width}x{grown[0].height}: yours {grownHashes[0]:x16}, main thread {grownMain[0]:x16}; theirs {grownHashes[1]:x16}, main thread {grownMain[1]:x16})",
                sameAsMain && sameAsRecord && grownSame);
            // (JAK-212: main's launch never waits for its mat workers; this branch's first build did, 900 ms, on a big display.)
            Report($"the launch didn't wait for the mat workers (waited {launchWaited:0} ms, at most 20; main 0 ms; workers finished at {Playmat.DebugSpaceFinishedAt[0]:0}/{Playmat.DebugSpaceFinishedAt[1]:0} ms "
                   + $"from the top of launch; mats made at {launchW} wide, grown afterwards to {Playmat.SpaceSize.w} on a worker; mutant \"bigmats\")",
                launchWaited <= 20);
            Report($"the space mats were painted on workers (yours {(Playmat.SpaceOnWorker[0] ? "on a worker" : "on the main thread")}, "
                   + $"theirs {(Playmat.SpaceOnWorker[1] ? "on a worker" : "on the main thread")}; {Playmat.SpacePaintedOnMainAtLaunch} painted on the main thread during launch)",
                Playmat.SpaceOnWorker[0] && Playmat.SpaceOnWorker[1] && Playmat.SpacePaintedOnMainAtLaunch == 0);

            // ---- The sounds: every clip, as the main thread synthesises it ----
            Sounds.PrepareNow();
            var wrong = new List<string>();
            int clips = 0;
            foreach (var (key, build) in Sounds.SampleJobs())
            {
                clips++;
                var samples = build();
                var want = $"{samples.Length} {LaunchHashes.OfSamples(samples):x16}";
                var got = Sounds.DebugClipHash(key);
                if (got != want) wrong.Add($"{key} {got} (want {want})");
            }
            Report($"every effect and music clip exists with the main thread's samples ({clips} clips: {Sfx.Effects.Count} effects, {Sfx.Music.Count} music, "
                   + $"{ShowSounds.Count} show sounds" + (wrong.Count > 0 ? $"; wrong: {string.Join(", ", wrong)})" : ")"), wrong.Count == 0);

            // ---- A Play before the samples worker is done: its clip is there when Play looks it up (read at the lookup, so the
            // player's volumes, 0 or not, can't change the row) ----
            Sounds.DebugResynthHeld();
            bool soundPending = Sounds.DebugSamplesPending;
            Sounds.DebugLastLookup = ("", false);
            Sounds.OverrideVolumes((0, 0, 0, 0)); // (every volume off, in memory only: the row holds whatever the settings say)
            Sounds.Play("click", ui: true);
            Sounds.OverrideVolumes(null);
            var lookup = Sounds.DebugLastLookup;
            Report($"a Sounds.Play before the samples worker is done finds its clip with every volume at 0 (worker {(soundPending ? "still running" : "already done")} at the Play; "
                   + $"click's clip {(lookup.name == "click" ? lookup.found ? "found" : "missing" : "not looked up")})",
                soundPending && lookup.name == "click" && lookup.found);
            Sounds.PrepareNow();

            // ---- A sound whose samples can't be made: logged once, left out, never tried again; the rest made ----
            var tries = new int[1];
            var logged = new int[1];
            Application.LogCallback count = (line, _, __) => { if (line.Contains("check-throws couldn't be made")) logged[0]++; };
            Application.logMessageReceived += count;
            Sounds.DebugExtraJob = ("check-throws", () => { System.Threading.Interlocked.Increment(ref tries[0]); throw new InvalidOperationException("the check's broken sound"); });
            Sounds.DebugResynthHeld(hold: false);
            // (Waited for here, so the row reads the failure handling, not whether readers wait: skipsoundwait's row.)
            for (float until = Time.realtimeSinceStartup + 10; Sounds.DebugSamplesPending && Time.realtimeSinceStartup < until;) yield return null;
            Sounds.PrepareNow();
            int afterMake = tries[0];
            for (int f = 0; f < 5; f++) yield return null;
            int afterFrames = tries[0];
            Sounds.DebugLastLookup = ("", true);
            Sounds.Play("check-throws", ui: true);
            bool brokenFound = Sounds.DebugLastLookup.found;
            bool rest = Sounds.DebugClipsMade && Sounds.DebugHasClip("click") && Sounds.DebugHasClip("music:menu");
            Application.logMessageReceived -= count;
            Sounds.DebugExtraJob = null;
            Report($"a sound whose samples can't be made fails once (tried {afterMake}x making the clips, {afterFrames - afterMake}x more over 5 frames; "
                   + $"logged {logged[0]}x; its Play finds {(brokenFound ? "a clip" : "nothing")}; the other clips made: {rest})",
                afterMake >= 1 && afterMake <= 2 && afterFrames == afterMake && logged[0] == 1 && !brokenFound && rest);

            // ---- Story backdrops: none at launch; a queue's places loaded before its first frame ----
            var withArt = _story.Scenes.Select(sc => (scene: sc, place: _storyScreen.PlaceOf?.Invoke(sc) ?? StoryPlaces.Of(sc)))
                .Where(x => x.place != StoryPlaces.Bus && StoryBackdrops.DebugHasArt(x.place) && !StoryBackdrops.DebugLoaded(x.place))
                .GroupBy(x => x.place).Select(g => g.First()).Take(2).ToList();
            bool queued = false, bothLoaded = false, shownFirst = false;
            if (withArt.Count == 2 && !_storyScreen.IsOpen)
            {
                var profile = new Profile();
                _storyScreen.Play(withArt.Select(x => x.scene).ToList(), profile, null, () => { });
                queued = _storyScreen.IsOpen;
                bothLoaded = withArt.All(x => StoryBackdrops.DebugLoaded(x.place));
                yield return null;
                shownFirst = _storyScreen.DebugBackdrop != null && _storyScreen.DebugBackdrop == StoryBackdrops.Get(withArt[0].place);
                if (_storyScreen.IsOpen) _storyScreen.DebugFinish();
            }
            Report($"no story backdrop was loaded at launch ({StoryBackdrops.DebugLoadsAtLaunch} loaded), and a two-place scene queue "
                   + $"({string.Join(", ", withArt.Select(x => x.place))}) had both backdrops and brightness maps before its first frame "
                   + $"({(queued ? bothLoaded ? "both" : "not both" : "the queue didn't play")}; the first shown on its first frame: {shownFirst})",
                StoryBackdrops.DebugLoadsAtLaunch == 0 && withArt.Count == 2 && queued && bothLoaded && shownFirst);

            // ---- A duel set up before the mat workers are done ----
            Playmat.DebugRepaintHeld(_view.Mat);
            bool matPending = Playmat.DebugSpacePending(0) && Playmat.DebugSpacePending(1);
            // (Two bots without a signature mat or a mat picture: the duel's set-up takes the space look, the default.)
            int Plain(int not) => _roster.FindIndex(p => _roster.IndexOf(p) != not && !Playmat.Signatures.ContainsKey(p.Id)
                                                       && p.Decks.Count > 0 && Playmat.LoadCustom(p.Id, p.Decks[0]) == null);
            int a = Plain(-1), b = a >= 0 ? Plain(a) : -1;
            var duelHashes = new ulong[2];
            bool spaceBoth = false;
            if (a >= 0 && b >= 0)
            {
                _pickCharacter[0] = a; _pickDeck[0] = _roster[a].Decks[0];
                _pickCharacter[1] = b; _pickDeck[1] = _roster[b].Decks[0];
                NewDuel();
                spaceBoth = _view.Mat.ThemeOf(0).Equals(Playmat.Space(0)) && _view.Mat.ThemeOf(1).Equals(Playmat.Space(1));
                for (int side = 0; side < 2; side++)
                    duelHashes[side] = _view.Mat.DebugBase(side) is Texture2D t && t.isReadable ? LaunchHashes.OfTexture(t) : 0;
            }
            Report($"a duel set up before the mat workers are done gets the finished mats (workers {(matPending ? "still running" : "already done")} at the set-up; "
                   + $"{(a >= 0 && b >= 0 ? $"{_roster[a].Name} v {_roster[b].Name}, space mats {spaceBoth}" : "no two plain bots")}; yours {duelHashes[0]:x16}, theirs {duelHashes[1]:x16}, "
                   + "as the launch's)",
                matPending && spaceBoth && duelHashes.SequenceEqual(hashes));
            Note($"JAK-198 mutants: matconst, syncmats, bigmats (JAK-212), skipmatwait, dropclip, skipsoundwait, rethrowclip, wallhd, nowallfill, wallsync, wallworkerthrow (JAK-199), warmbackdrops, skipbackdrops");
        }
    }
}

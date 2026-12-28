using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-198: the title wall's pictures. A wall face is small and dimmed, so a card with an ordinary picture never uses an HD
    /// folder's file for it: the ordinary picture at the everyday size (<see cref="ArtLoader.Load"/>). A card whose only picture is
    /// in an HD folder still shows that one: from the disk cache at the everyday size, else made at the everyday picture's smallest
    /// mipmap level that covers the face as drawn. Kept apart from <see cref="Get"/>'s cache, so a card's other views still get their HD picture; let go when the title closes (<see cref="ReleaseWall"/>).
    /// <para>JAK-199: an HD file takes 20-40 ms to turn into a texture, more than a frame, so the wall's fill does it in steps
    /// (<see cref="TryWallPicture"/>): read on a worker, decoded on the main thread (Unity's LoadImage runs nowhere else; one a
    /// frame, <see cref="DecodeNextWall"/>), shrunk, mipmapped and sharpened on a worker, uploaded on the main thread. Workers
    /// hold plain data only, so work dropped part-way leaves no texture behind. These pictures aren't kept in the disk cache
    /// (compressing for it is main-thread work).</para>
    /// </summary>
    public sealed partial class CardArt
    {
        private readonly Dictionary<uint, Texture2D?> _wall = new Dictionary<uint, Texture2D?>();

        /// <summary>
        /// For checks: wall pictures decoded from files; how many were HD files of cards that have an ordinary picture (0 unless
        /// broken); how many were HD files of cards that have only an HD picture.
        /// </summary>
        internal int WallDecodes, WallHdDecodes, WallHdOnlyDecodes;
        /// <summary>For checks: HD-only pictures made wholly on the main thread (0 in a fill, unless a worker failed).</summary>
        internal int WallHdOnlyOnMain;

        /// <summary>"wallhd" (-startupmutant): the wall takes the biggest file, HD or not, as before JAK-198 (the wall's HD row must fail).</summary>
        private static readonly bool WallHdMutant = StartupLog.HasMutant("wallhd");
        /// <summary>"wallsync" (-startupmutant): the fill makes HD pictures whole on the main thread, as before JAK-199 (the wall-work row must fail).</summary>
        private static readonly bool WallSyncMutant = StartupLog.HasMutant("wallsync");
        /// <summary>"wallworkerthrow" (-startupmutant): every wall worker throws, so each HD picture is redone on the main thread (the wall-work row must fail, and no other).</summary>
        private static readonly bool WallWorkerThrowMutant = StartupLog.HasMutant("wallworkerthrow");

        /// <summary>
        /// A wall face's picture: one in memory (this lookup's, or the wall's), or the disk cache's, at once; else, with
        /// <paramref name="decode"/>, decoded now. <paramref name="pending"/>: there is a picture to decode later (decode false).
        /// Null with pending false: the card has no picture (the plain face stays, as for any card without one).
        /// </summary>
        public Texture2D? WallPicture(uint code, bool decode, out bool pending)
        {
            pending = false;
            if (code == 0) return null;
            if (_cache.TryGetValue(code, out var inMemory) && inMemory != null) { Touch(code); return inMemory; }
            if (_wall.TryGetValue(code, out var wall)) return wall;
            DropWallJob(code); // (this answer replaces any step-by-step work on it)
            var files = WallFiles(code, out bool ordinary);
            foreach (var (path, name, hd) in files)
            {
                if (ArtLoader.LoadIfCached(path, name) is Texture2D cached) return _wall[code] = cached;
                if (!decode) { pending = true; return null; }
                var texture = LoadWallHere(path, name, hd, ordinary);
                if (texture != null) return _wall[code] = texture;
            }
            return _wall[code] = null;
        }

        /// <summary>
        /// A card's picture files in the wall's order: the ordinary pictures first (biggest first, as Files gives them); an HD
        /// file only when the card has no ordinary one that loads. The mutant keeps Files' order, which puts a bigger HD file first.
        /// </summary>
        private List<(string path, string name, bool hd)> WallFiles(uint code, out bool ordinary)
        {
            var files = Files(code).Select(f => (f.path, f.name, hd: IsHdFile(f.path))).ToList();
            ordinary = files.Any(f => !f.hd);
            return WallHdMutant ? files : files.Where(f => !f.hd).Concat(files.Where(f => f.hd)).ToList();
        }

        private void CountWallDecode(bool hd, bool ordinary)
        {
            WallDecodes++;
            if (hd && ordinary) WallHdDecodes++;
            else if (hd) WallHdOnlyDecodes++;
        }

        /// <summary>A wall picture made whole here, on the main thread.</summary>
        private Texture2D? LoadWallHere(string path, string name, bool hd, bool ordinary)
        {
            CountWallDecode(hd, ordinary);
            if (hd && !ordinary) WallHdOnlyOnMain++;
            return ArtLoader.Load(path, name);
        }

        // ---- The fill's pictures, HD ones in steps (JAK-199) ----

        /// <summary>One card's picture on its way: its files, the one being tried, and that file's step.</summary>
        private sealed class WallJob
        {
            public List<(string path, string name, bool hd)> Files = null!;
            public bool Ordinary;
            public int At;
            /// <summary>The disk cache was asked for the current file.</summary>
            public bool CacheTried;
            /// <summary>The current file, being read; then being made into mipmap levels. At most one is set.</summary>
            public Task<ArtLoader.FileBytes?>? Reading;
            public Task<ArtLoader.PictureLevels?>? Making;
            public bool Boxed;
            /// <summary>The buffers its worker has while it makes the levels.</summary>
            public ArtLoader.WorkerScratch? Scratch;
            /// <summary>Nobody wants it any more: its worker stops at its next step.</summary>
            public volatile bool Dropped;

            public bool Working => Reading != null || Making != null;
            public void NextFile()
            {
                At++;
                CacheTried = false;
                Reading = null;
                Making = null;
            }
        }

        private readonly Dictionary<uint, WallJob> _wallJobs = new Dictionary<uint, WallJob>();
        /// <summary>HD pictures being read or made at once (about 15 MB each while they are).</summary>
        private const int MaxWallWork = 4;
        private static bool _wallFailureLogged;
        /// <summary>The workers' buffers between pictures (never those of work dropped part-way: its worker may still be in them).</summary>
        private readonly Stack<ArtLoader.WorkerScratch> _wallScratch = new Stack<ArtLoader.WorkerScratch>();

        /// <summary>
        /// A step of a wall face's picture, for the fill (call it each frame until it says true): true with the picture, or with
        /// null when the card has none that loads. An ordinary picture is decoded here, at once; an HD one is read and made on
        /// workers, at least <paramref name="shown"/> pixels tall, and <see cref="DecodeNextWall"/> does its decode between.
        /// </summary>
        public bool TryWallPicture(uint code, int shown, out Texture2D? picture)
        {
            picture = null;
            if (code == 0) return true;
            if (_cache.TryGetValue(code, out var inMemory) && inMemory != null)
            {
                DropWallJob(code);
                Touch(code);
                picture = inMemory;
                return true;
            }
            if (_wall.TryGetValue(code, out picture)) return true;
            if (!_wallJobs.TryGetValue(code, out var job))
            {
                job = new WallJob();
                job.Files = WallFiles(code, out job.Ordinary);
                _wallJobs[code] = job;
            }
            while (job.At < job.Files.Count)
            {
                var (path, name, hd) = job.Files[job.At];
                if (!job.Working)
                {
                    if (!job.CacheTried && ArtLoader.LoadIfCached(path, name) is Texture2D cached) return Settle(cached, out picture);
                    job.CacheTried = true;
                    if (!hd || WallSyncMutant)
                    {
                        if (LoadWallHere(path, name, hd, job.Ordinary) is Texture2D here) return Settle(here, out picture);
                        job.NextFile();
                        continue;
                    }
                    if (_wallJobs.Values.Count(j => j.Working) >= MaxWallWork) return false;
                    job.Reading = LaunchWorker.Start("wall picture read", () => WallWorkerThrowMutant
                        ? throw new System.InvalidOperationException("the wallworkerthrow mutant") : ArtLoader.Read(path));
                    return false;
                }
                if (job.Making == null || !job.Making.IsCompleted) return false; // (read, it waits for DecodeNextWall)
                if (job.Making.IsFaulted) return false; // (DecodeNextWall redoes it)
                var made = job.Making.Result;
                if (job.Scratch != null) _wallScratch.Push(job.Scratch);
                job.Scratch = null;
                CountWallDecode(hd, job.Ordinary);
                if (made != null) return Settle(ArtLoader.Upload(made, name, job.Boxed), out picture);
                job.NextFile();
            }
            return Settle(null, out picture);

            bool Settle(Texture2D? texture, out Texture2D? settled)
            {
                _wallJobs.Remove(code);
                if (_wallJobs.Count == 0) _wallScratch.Clear(); // (the fill's end: about 10 MB each)
                settled = _wall[code] = texture;
                return true;
            }
        }

        /// <summary>
        /// The fill's main-thread decode: at most one HD picture that has been read, then on to a worker (about 4 ms for an
        /// 813x1185 JPEG on an M4; call it once a frame). LoadImage runs whole: a file far bigger than that can still take over
        /// 20 ms of its frame. One whose worker failed is made whole here instead.
        /// </summary>
        public void DecodeNextWall(int shown)
        {
            foreach (var pair in _wallJobs)
            {
                var job = pair.Value;
                var (path, name, hd) = job.At < job.Files.Count ? job.Files[job.At] : ("", "", false);
                if (((Task?)job.Reading ?? job.Making) is { IsFaulted: true } failed)
                {
                    if (!_wallFailureLogged) Debug.LogWarning($"Title wall: a worker failed on {path}, made on the main thread instead: {failed.Exception?.GetBaseException()}");
                    _wallFailureLogged = true;
                    var texture = LoadWallHere(path, name, hd, job.Ordinary);
                    if (texture == null) { job.NextFile(); return; }
                    _wall[pair.Key] = texture;
                    _wallJobs.Remove(pair.Key);
                    return;
                }
                if (job.Reading == null || !job.Reading.IsCompleted) continue;
                var file = job.Reading.Result;
                var scratch = _wallScratch.Count > 0 ? _wallScratch.Pop() : new ArtLoader.WorkerScratch();
                var raw = file != null ? ArtLoader.DecodeRaw(file.Bytes, scratch) : null;
                if (raw == null)
                {
                    _wallScratch.Push(scratch);
                    // Unreadable, or not a picture: the card's next file, else its plain face.
                    CountWallDecode(hd, job.Ordinary);
                    job.NextFile();
                    return;
                }
                job.Boxed = file!.Boxed;
                job.Reading = null;
                job.Scratch = scratch;
                job.Making = LaunchWorker.Start("wall picture", () => ArtLoader.MakeLevels(raw, shown, scratch, () => job.Dropped));
                return;
            }
        }

        private void DropWallJob(uint code)
        {
            if (!_wallJobs.TryGetValue(code, out var job)) return;
            job.Dropped = true;
            _wallJobs.Remove(code);
        }

        /// <summary>Drops the fill's work in flight (workers hold plain data only: nothing to destroy, and nothing arrives late).</summary>
        public void DropWallWork()
        {
            foreach (var job in _wallJobs.Values) job.Dropped = true;
            _wallJobs.Clear();
            _wallScratch.Clear();
        }

        /// <summary>Lets go of the wall's own pictures (not those <see cref="Get"/> holds for other views).</summary>
        public void ReleaseWall()
        {
            DropWallWork();
            var shared = new HashSet<Texture2D>(_cache.Values.OfType<Texture2D>());
            foreach (var texture in _wall.Values)
                if (texture != null && !shared.Contains(texture)) Object.Destroy(texture);
            _wall.Clear();
        }

        private bool IsHdFile(string path)
        {
            var folder = Path.GetDirectoryName(path);
            return folder != null && _hd.Any(f => string.Equals(Normal(f), Normal(folder), PathCase));
        }
    }
}

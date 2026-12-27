using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-198: the title wall's pictures. A wall face is small and dimmed, so a card with an ordinary picture never uses an HD
    /// folder's file for it: the ordinary picture at the everyday size (<see cref="ArtLoader.Load"/>). A card whose only picture is
    /// in an HD folder still shows that one, at the everyday size, as before. Kept apart from <see cref="Get"/>'s cache, so a
    /// card's other views still get their HD picture; let go when the title closes (<see cref="ReleaseWall"/>).
    /// </summary>
    public sealed partial class CardArt
    {
        private readonly Dictionary<uint, Texture2D?> _wall = new Dictionary<uint, Texture2D?>();

        /// <summary>
        /// For checks: wall pictures decoded from files; how many were HD files of cards that have an ordinary picture (0 unless
        /// broken); how many were HD files of cards that have only an HD picture.
        /// </summary>
        internal int WallDecodes, WallHdDecodes, WallHdOnlyDecodes;

        /// <summary>"wallhd" (-startupmutant): the wall takes the biggest file, HD or not, as before JAK-198 (the wall's HD row must fail).</summary>
        private static readonly bool WallHdMutant = StartupLog.HasMutant("wallhd");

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
            var files = Files(code).Select(f => (f.path, f.name, hd: IsHdFile(f.path))).ToList();
            bool ordinary = files.Any(f => !f.hd);
            // The ordinary pictures first (biggest first, as Files gives them); an HD file only when the card has no ordinary one
            // that loads. The mutant keeps Files' order, which puts a bigger HD file first.
            if (!WallHdMutant) files = files.Where(f => !f.hd).Concat(files.Where(f => f.hd)).ToList();
            foreach (var (path, name, hd) in files)
            {
                if (ArtLoader.LoadIfCached(path, name) is Texture2D cached) return _wall[code] = cached;
                if (!decode) { pending = true; return null; }
                var texture = ArtLoader.Load(path, name);
                WallDecodes++;
                if (hd && ordinary) WallHdDecodes++;
                else if (hd) WallHdOnlyDecodes++;
                if (texture != null) return _wall[code] = texture;
            }
            return _wall[code] = null;
        }

        /// <summary>Lets go of the wall's own pictures (not those <see cref="Get"/> holds for other views).</summary>
        public void ReleaseWall()
        {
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

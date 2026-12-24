using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>Original card backs for duelists. A missing picture leaves the usual back in place.</summary>
    public static class CharacterBacks
    {
        // Two full tag tables. Repeated draws touch only the most recent few entries, including misses.
        private const int Capacity = 8;
        // The largest back is PromptDialogs' 118 × 172 picker tile, doubled at 4K.
        private const int MaxWidth = 236, MaxHeight = 344;
        private static readonly LinkedList<(string id, Texture2D? picture)> Recent = new LinkedList<(string, Texture2D?)>();
        private static readonly List<string> Folders = new List<string>();

        public static void Init(string modsRoot)
        {
            foreach (var entry in Recent)
                if (entry.picture != null) UnityEngine.Object.Destroy(entry.picture);
            Recent.Clear();
            Folders.Clear();
            Folders.Add(Path.Combine(modsRoot, "card-backs"));
            Folders.Add(Path.Combine(Application.streamingAssetsPath, "card-backs"));
            if (Application.isEditor)
                Folders.Add(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "art", "card-backs")));
        }

        public static Texture2D? Get(string? id)
        {
            // A replay can supply an arbitrary string. Only a profile name may be part of the path.
            if (id == null || id.Length == 0 || id.Length > 128) return null;
            if (id == BackAlley.RegularId) id = "alley-grunt";
            for (var node = Recent.First; node != null; node = node.Next)
            {
                if (node.Value.id != id) continue;
                if (node != Recent.First)
                {
                    Recent.Remove(node);
                    Recent.AddFirst(node);
                }
                return node.Value.picture;
            }

            foreach (var c in id)
                if (!char.IsLetterOrDigit(c) && c != '-' && c != '_') return null;
            var picture = Load(id);
            Recent.AddFirst((id, picture));
            if (Recent.Count > Capacity)
            {
                var old = Recent.Last!.Value.picture;
                Recent.RemoveLast();
                if (old != null) UnityEngine.Object.Destroy(old);
            }
            return picture;
        }

        private static Texture2D? Load(string id)
        {
            foreach (var folder in Folders)
            {
                var path = Path.Combine(folder, id + ".png");
                if (!File.Exists(path)) continue;
                Texture2D? picture = null;
                try
                {
                    var (width, height) = ArtLoader.ImageSize(path);
                    if (width <= 0 || height <= 0 || width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize) continue;
                    var bytes = File.ReadAllBytes(path);
                    picture = new Texture2D(2, 2, TextureFormat.RGBA32, true)
                    {
                        name = "card back " + id, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
                    };
                    if (picture.LoadImage(bytes) && Fit(picture)) return picture;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is UnityException || e is ArgumentException)
                {
                    Debug.LogWarning($"Cannot load character back {path}: {e.Message}");
                }
                if (picture != null) UnityEngine.Object.Destroy(picture);
            }
            return null;
        }

        private static bool Fit(Texture2D picture)
        {
            float scale = Mathf.Min((float)MaxWidth / picture.width, (float)MaxHeight / picture.height);
            if (scale < 1)
            {
                int w = Mathf.Max(1, Mathf.RoundToInt(picture.width * scale));
                int h = Mathf.Max(1, Mathf.RoundToInt(picture.height * scale));
                // Sample the closest mip still large enough, so fine lines survive even on large overrides.
                int mip = 0;
                while (mip + 1 < picture.mipmapCount && (picture.width >> (mip + 1)) >= w && (picture.height >> (mip + 1)) >= h)
                    mip++;
                var pixels = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        pixels[y * w + x] = picture.GetPixelBilinear((x + 0.5f) / w, (y + 0.5f) / h, mip);
                if (!picture.Reinitialize(w, h, TextureFormat.RGBA32, true)) return false;
                picture.SetPixels32(pixels);
            }
            picture.Apply(updateMipmaps: scale < 1, makeNoLongerReadable: true);
            return true;
        }
    }
}

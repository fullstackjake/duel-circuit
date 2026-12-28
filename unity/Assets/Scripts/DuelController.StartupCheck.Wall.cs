using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// -startupcheck's title wall (JAK-199): the filler pictures that give a launch without pictures a wall to fill, the
    /// record of that fill (read before the keys probe's fresh press closes the title), and the check's own picture files:
    /// flat colours or noise, never card pictures.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// Before the scene (so before CardArt lists the folders): with -startupcheck, and no picture folder given (-pics, or
        /// -hdpics naming one), a fresh -mods folder (missing, or no file anywhere in it) gets small flat-colour ones for 60 of the
        /// built-in decks' cards, in its cards/images. 177 x 254: under <see cref="ArtLoader.CompressFrom"/>, so never in the disk
        /// cache; the launch wall always has them to fill in. Any file at all means a folder in use, whose pictures may be named
        /// by its settings.txt: nothing is written there. The fillers go when the app quits, however the check ended.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void WriteStartupFillers()
        {
            var args = Environment.GetCommandLineArgs();
            string? Value(string name)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            }
            if (Value("-startupcheck") == null || Value("-mods") is not string mods || Value("-pics") != null) return;
            if (Value("-hdpics") is string hd && !hd.Trim().Equals("off", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                if (Directory.Exists(mods) && Directory.EnumerateFiles(mods, "*", SearchOption.AllDirectories).Any(f => Path.GetFileName(f) != ".DS_Store")) return;
                var images = Path.Combine(mods, "cards", "images");
                Directory.CreateDirectory(images);
                Application.quitting += DeleteStartupFillers;
                foreach (var code in BuiltInDeckCodes(60))
                {
                    var path = Path.Combine(images, code + ".jpg");
                    StartupFillers.Add(path); // (before it is written: one cut short goes too)
                    WriteFlatPicture(path, 177, 254, code, 80);
                }
                Debug.Log($"startup check: note a fresh -mods: {StartupFillers.Count} flat-colour fillers written to {images}");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"startup check: couldn't write every filler picture: {e.Message}");
            }
        }

        /// <summary>The filler pictures this run wrote (empty: none).</summary>
        private static readonly List<string> StartupFillers = new List<string>();

        /// <summary>Deletes exactly the files <see cref="WriteStartupFillers"/> wrote (the app is quitting: at the check's end, or after throwstep's Esc).</summary>
        private static void DeleteStartupFillers()
        {
            Application.quitting -= DeleteStartupFillers;
            int gone = 0;
            foreach (var path in StartupFillers)
                try { File.Delete(path); gone++; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning($"startup check: couldn't delete the filler {path}: {e.Message}"); }
            Debug.Log($"startup check: note {gone} of {StartupFillers.Count} fillers deleted");
            StartupFillers.Clear();
        }

        /// <summary>The first cards named in the built-in decks (StreamingAssets in a build, the repo's decks/ in the editor), as the title finds them.</summary>
        private static List<uint> BuiltInDeckCodes(int count)
        {
            var folder = Path.Combine(Application.streamingAssetsPath, "decks");
            if (!Directory.Exists(folder)) folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "decks"));
            var codes = new List<uint>();
            if (!Directory.Exists(folder)) return codes;
            foreach (var file in Directory.GetFiles(folder, "*.ydk").OrderBy(f => f, StringComparer.Ordinal))
                foreach (var line in File.ReadLines(file))
                {
                    if (!uint.TryParse(line.Trim(), out var code) || code == 0 || codes.Contains(code)) continue;
                    codes.Add(code);
                    if (codes.Count == count) return codes;
                }
            return codes;
        }

        /// <summary>A flat-colour JPEG, its colour from the id and <paramref name="shade"/>.</summary>
        private static void WriteFlatPicture(string path, int w, int h, uint code, int shade)
        {
            var c = new Color32((byte)(40 + (code + shade) % 160), (byte)(60 + code / 7 % 150), (byte)(90 + code / 13 % 120), 255);
            WritePicture(path, w, h, 80, _ => c);
        }

        /// <summary>A JPEG of the check's own making: each pixel's colour from its index.</summary>
        private static void WritePicture(string path, int w, int h, int quality, Func<int, Color32> pixel)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGB24, false);
            var fill = new Color32[w * h];
            for (int i = 0; i < fill.Length; i++) fill[i] = pixel(i);
            texture.SetPixels32(fill);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToJPG(quality));
            DestroyImmediate(texture);
        }

        /// <summary>
        /// JPEGs the size of real HD pictures (813 x 1185), one per card: coloured bands under noise, so they take as long to
        /// decode as a detailed picture does (a flat colour decodes much faster). Six different ones, shared round the cards.
        /// </summary>
        private static List<string> WriteNoisyPictures(string folder, IReadOnlyList<uint> codes)
        {
            const int w = 813, h = 1185;
            var paths = new List<string>();
            for (int n = 0; n < codes.Count; n++)
            {
                var path = Path.Combine(folder, codes[n] + ".jpg");
                ArtLoader.Uncache(path);
                if (n >= 6) File.Copy(paths[n % 6], path, true);
                else
                {
                    uint noise = (uint)(n + 1) * 2654435761;
                    WritePicture(path, w, h, 80, i =>
                    {
                        noise ^= noise << 13; noise ^= noise >> 17; noise ^= noise << 5; // (xorshift)
                        int x = i % w, y = i / w, grain = (int)(noise & 31);
                        return new Color32((byte)(40 + (x / 40 * 23 + n * 30) % 160 + grain), (byte)(40 + (y / 50 * 31) % 160 + grain), (byte)(40 + (x + y) / 12 % 160 + grain), 255);
                    });
                }
                paths.Add(path);
            }
            return paths;
        }

        /// <summary>The launch's own fill (null until it is recorded): faces waiting when the title opened, seconds to the last one
        /// filled (-1: not by then), faces left, and whether a press the title acted on had closed it first (earlykeys).</summary>
        private (int waiting, float filledAfter, int left, bool closedByKey)? _launchFill;

        /// <summary>
        /// Waits until the launch's wall is filled, the title has closed, or its 3 s are up, and records it once. The keys probe
        /// calls it before its fresh press, which closes the title and stops the fill.
        /// </summary>
        private IEnumerator RecordLaunchFill()
        {
            if (_launchFill != null) yield break;
            while (_title.IsOpen && _title.DebugWallFilledAfter < 0 && Time.realtimeSinceStartup < _title.DebugWallOpenedAt + 3.1f) yield return null;
            // (Closed early counts only when a key did it: then the keys row fails, so the run can't pass on an unread fill.)
            bool closedByKey = _title.DebugWallFilledAfter < 0 && _title.DebugWallStopped && TitleScreen.DebugPresses > 0;
            _launchFill = (_title.DebugWallPendingAtOpen, _title.DebugWallFilledAfter, _title.DebugWallPending, closedByKey);
        }

        /// <summary>A fill's numbers, for the wall-work row.</summary>
        private string WallFrames(string wall)
        {
            var (work, frame, frames, decoded) = _title.DebugWallFrames;
            var after = _title.DebugWallFilledAfter;
            return $"{wall}: longest main-thread wall work in a frame {work:0.0} ms, longest whole frame {frame:0.0} ms, "
                   + $"{(after < 0 ? "not filled" : $"full after {after:0.00} s")}, {decoded} decodes, {frames} frames";
        }
    }
}

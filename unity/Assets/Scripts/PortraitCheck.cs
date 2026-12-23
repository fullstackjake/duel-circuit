using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-portraitcheck <folder>` (JAK-150): loads every portrait the game's way and checks each against its file: no side
    /// over <see cref="Portraits.MaxPixels"/>, the shape kept, GPU only (not readable), mipmapped. Reports the memory the old
    /// way (full size, mips, plus the readable CPU copy) and now. Then shows Old Gus in the largest box the game uses (560 x
    /// 760, the story scenes) and a list-row face (110 x 108) and screenshots them. Writes portraits.txt and
    /// portraits.png in the folder and the log ("portrait check: N problems"), then quits.
    /// </summary>
    public sealed class PortraitCheck : MonoBehaviour
    {
        public static void Run(GameObject host, string folder)
        {
            var check = host.AddComponent<PortraitCheck>();
            check.StartCoroutine(check.Measure(folder));
        }

        private IEnumerator Measure(string folder)
        {
            yield return new WaitForSecondsRealtime(1);
            Directory.CreateDirectory(folder);
            var lines = new List<string>();
            int problems = 0;
            void Line(string text) { lines.Add(text); Debug.Log("portrait check: " + text); }
            void Problem(string text) { problems++; Line("PROBLEM " + text); }

            int cap = Portraits.MaxPixels();
            var displays = string.Join(", ", Display.displays.Select(d => $"{d.systemWidth}x{d.systemHeight}"));
            Line($"cap {cap} px: layout side {Portraits.MaxLayoutSide} at display {Screen.currentResolution.width}x{Screen.currentResolution.height} (displays {displays}), window {Screen.width}x{Screen.height}");
            var files = Portraits.Files();
            if (files.Count == 0) Problem("no portrait files found");
            long oldBytes = 0, newBytes = 0;
            int loaded0 = Portraits.DebugLoaded, shrunk0 = Portraits.DebugShrunk;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var (id, path) in files)
            {
                if (!PngSize(path, out int w, out int h)) { Problem($"{id}: not a PNG"); continue; }
                // The old way: full size with mips on the GPU, and the same again as the readable CPU copy.
                oldBytes += 2 * MipBytes(w, h);
                var t = Portraits.Get(id);
                if (t == null) { Problem($"{id}: did not load"); continue; }
                newBytes += MipBytes(t.width, t.height);
                int longest = Mathf.Max(w, h);
                float k = Mathf.Min(1f, (float)cap / longest);
                int ew = Mathf.Max(1, Mathf.RoundToInt(w * k)), eh = Mathf.Max(1, Mathf.RoundToInt(h * k));
                if (Mathf.Max(t.width, t.height) > cap) Problem($"{id}: {t.width}x{t.height} is over the cap {cap}");
                if (Mathf.Abs(t.width - ew) > 1 || Mathf.Abs(t.height - eh) > 1) Problem($"{id}: {t.width}x{t.height}, expected {ew}x{eh} from {w}x{h}");
                if (t.isReadable) Problem($"{id}: still readable (a CPU copy is kept)");
                if (t.mipmapCount < 2 && longest > 1) Problem($"{id}: no mipmaps");
            }
            Line($"{files.Count} files ({Portraits.DebugLoaded - loaded0} loaded by this check, {Portraits.DebugShrunk - shrunk0} of them shrunk) in {watch.ElapsedMilliseconds} ms");
            Line($"memory if all are loaded: old way {oldBytes / 1048576} MiB, now {newBytes / 1048576} MiB");

            // The pixels survive the shrink: Old Gus, shrunk, against the full-size picture drawn at the same size.
            if (files.FirstOrDefault(f => f.id == "old-gus") is var gus && gus.path != null && Portraits.Get("old-gus") is Texture2D small)
            {
                var full = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear };
                full.LoadImage(File.ReadAllBytes(gus.path));
                var a = Readback(small, small.width, small.height);
                var b = Readback(full, small.width, small.height);
                double diff = 0, alphaA = 0, alphaB = 0;
                var pa = a.GetPixels32();
                var pb = b.GetPixels32();
                for (int i = 0; i < pa.Length; i++)
                {
                    diff += Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b) + Mathf.Abs(pa[i].a - pb[i].a);
                    alphaA += pa[i].a;
                    alphaB += pb[i].a;
                }
                diff /= pa.Length * 4.0;
                Line($"old-gus {full.width}x{full.height} -> {small.width}x{small.height}: mean difference {diff:F2} of 255 from the full picture drawn at that size; coverage {alphaA / pa.Length / 255:P1} vs {alphaB / pb.Length / 255:P1}");
                if (diff > 6) Problem($"old-gus differs from the full picture by {diff:F2} of 255 on average");
                if (Mathf.Abs((float)(alphaA - alphaB)) / pa.Length / 255 > 0.02) Problem("old-gus lost or gained transparent area in the shrink");
                Destroy(full); Destroy(a); Destroy(b);
            }
            else Problem("no old-gus portrait to compare");

            // Old Gus as the story scenes show him, and a list-row face, for the eye.
            var root = Ui.Overlay(transform, "PortraitCheck", 900);
            Ui.Image(Ui.Box(root, 0, 0, 1920, 1080), new Color(0.12f, 0.13f, 0.16f));
            var big = Ui.Box(root, 120, 180, 560, 760);
            Ui.Image(big, new Color(0.2f, 0.22f, 0.27f));
            Portraits.Place(big, "old-gus");
            var row = Ui.Box(root, 760, 180, 110, 108);
            Ui.Image(row, new Color(0.2f, 0.22f, 0.27f));
            Portraits.Place(row, "old-gus");
            var head = Ui.Box(root, 760, 320, 140, 140);
            Ui.Image(head, new Color(0.2f, 0.22f, 0.27f));
            head.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            Portraits.PlaceHead(head, "old-gus");
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, "portraits.png"), shot.EncodeToPNG());
            Destroy(shot);

            Line($"{problems} problems");
            File.WriteAllLines(Path.Combine(folder, "portraits.txt"), lines);
            Application.Quit();
        }

        private static long MipBytes(int w, int h)
        {
            long bytes = 0;
            while (true)
            {
                bytes += (long)w * h * 4;
                if (w == 1 && h == 1) return bytes;
                w = Mathf.Max(1, w / 2);
                h = Mathf.Max(1, h / 2);
            }
        }

        /// <summary>The width and height in a PNG's IHDR (bytes 16-23, big-endian).</summary>
        private static bool PngSize(string path, out int w, out int h)
        {
            w = h = 0;
            var head = new byte[24];
            using (var f = File.OpenRead(path))
                if (f.Read(head, 0, 24) < 24) return false;
            if (head[1] != 'P' || head[2] != 'N' || head[3] != 'G') return false;
            w = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
            h = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
            return w > 0 && h > 0;
        }

        /// <summary>A texture drawn at w x h into a readable copy (the same blit the shrink uses).</summary>
        private static Texture2D Readback(Texture source, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            return copy;
        }
    }
}

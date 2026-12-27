using System;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-198: FNV-1a hashes of what launch makes on workers (the mats' pixels, the sounds' samples), so the startup check can
    /// tell they are the same, bit for bit, as the main thread made them before.
    /// </summary>
    internal static class LaunchHashes
    {
        private const ulong Offset = 14695981039346656037, Prime = 1099511628211;

        /// <summary>A texture's pixels as Color32 (it must be readable).</summary>
        public static ulong OfTexture(Texture2D texture)
        {
            ulong h = Offset;
            foreach (var c in texture.GetPixels32())
            {
                h = (h ^ c.r) * Prime;
                h = (h ^ c.g) * Prime;
                h = (h ^ c.b) * Prime;
                h = (h ^ c.a) * Prime;
            }
            return h;
        }

        /// <summary>Samples by their bits (so -0 and NaN payloads count too).</summary>
        public static ulong OfSamples(float[] samples)
        {
            ulong h = Offset;
            foreach (var s in samples)
            {
                uint bits = (uint)BitConverter.SingleToInt32Bits(s);
                for (int i = 0; i < 4; i++) { h = (h ^ (bits & 0xFF)) * Prime; bits >>= 8; }
            }
            return h;
        }
    }
}

using System;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-106 (stage C4b): the 1280x800 tour. A check run with <c>-tour800</c> takes its 1280x720 steps at 1280x800 instead
    /// (the Steam Deck's screen), so one run of an existing check gives its screens at 16:10. Without the flag nothing changes.
    /// </summary>
    public sealed partial class DuelController
    {
        private static readonly bool Tour800 = Array.IndexOf(Environment.GetCommandLineArgs(), "-tour800") >= 0;

        /// <summary>The width a check step at w x h really runs at.</summary>
        private static int TourW(int w, int h) => w;

        /// <summary>The height a check step at w x h really runs at (800 for a 1280x720 step under <c>-tour800</c>).</summary>
        private static int TourH(int w, int h) => Tour800 && w == 1280 && h == 720 ? 800 : h;
    }
}

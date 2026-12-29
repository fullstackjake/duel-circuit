using System;

namespace YgoCampaign.Game
{
    /// <summary>
    /// For checks: <c>-palettemutant &lt;name&gt;</c> on a check run, one palette behaviour broken on purpose, so its row must
    /// fail: <c>-themecheck</c>'s <c>contrast</c>, <c>ground</c>, <c>panel</c>, <c>edge</c>, <c>hold</c>, <c>rebuild</c>,
    /// <c>settings</c>, <c>pref</c>; <c>-hovercheck</c>'s <c>repaint</c>. Read once; nothing without the flag. (A class of its
    /// own: the themes are made from it, so it has to be ready before them.)
    /// </summary>
    internal static class PaletteMutant
    {
        public static readonly string Name = Read();
        public static readonly string[] All = { "contrast", "ground", "panel", "edge", "hold", "rebuild", "settings", "pref", "repaint" };

        /// <summary>
        /// For checks: <c>-palettefresh</c> on a check run: the screens built once are built again at their first opening, so
        /// the shop's, Album's and editor's own checks run on rebuilt screens (nothing new may fail).
        /// </summary>
        public static readonly bool Fresh = DuelController.IsCheckRun && Array.IndexOf(Environment.GetCommandLineArgs(), "-palettefresh") >= 0;

        public static bool Is(string name) => Name == name;

        private static string Read()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-palettemutant");
            return at >= 0 && at + 1 < args.Length && DuelController.IsCheckRun ? args[at + 1] : "";
        }
    }
}

using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Colors setting (Settings > SOUND AND SCREEN; docs/dev/PALETTES-SPEC-2026-12-29.md): the player's <see cref="Palette"/>,
    /// saved like <see cref="FxSettings"/>. Setting it re-themes the game at once (<see cref="UiTheme.Changed"/>).
    /// </summary>
    public static class ColorSettings
    {
        private const string ClassicValue = "classic", InkValue = "ink";
        /// <summary>The preference the player's choice is kept under.</summary>
        internal const string SavedKey = "colors.palette";
        /// <summary>For checks: a scratch key in its place, so saving and loading run for real and the player's choice is never touched.</summary>
        internal static string? DebugKey;
        private static string Key => DebugKey ?? SavedKey;

        /// <summary>The saved palette (a missing or unknown value is Classic). Setting it saves it and applies it.</summary>
        public static Palette Palette
        {
            get => DebugOverride ?? Parse(PlayerPrefs.GetString(Key, ""));
            set
            {
                // A check run keeps its own: the player's saved choice is never written by one.
                if (DebugOverride != null) DebugOverride = value;
                else if (!PaletteMutant.Is("unsaved"))
                {
                    PlayerPrefs.SetString(Key, value == Palette.InkBlack ? InkValue : ClassicValue);
                    PlayerPrefs.Save();
                }
                UiTheme.Palette = value;
            }
        }

        /// <summary>Check runs: wins over the saved palette and is never written (they start on Classic, or on <c>-palette ink</c>).</summary>
        public static Palette? DebugOverride;

        /// <summary>A saved word as a palette; anything unknown is Classic.</summary>
        public static Palette Parse(string? saved) => saved == InkValue || (PaletteMutant.Is("pref") && saved != ClassicValue) ? Palette.InkBlack : Palette.Classic;

        /// <summary>At start-up, before the first screen is built: the saved palette, and the camera's clear color following it.</summary>
        public static void Apply()
        {
            UiTheme.Changed -= ClearColor;
            UiTheme.Changed += ClearColor;
            UiTheme.Palette = Palette;
            ClearColor();
        }

        /// <summary>The camera shows only where no screen draws (between two screens): the palette's own dark, never a navy flash.</summary>
        private static void ClearColor()
        {
            if (Camera.main is Camera camera && camera != null) camera.backgroundColor = UiTheme.Resolve(UiTheme.Palette, UiTheme.Place).CameraClear;
        }

        public static string Label(Palette p) => p == Palette.InkBlack ? "Ink black" : "Classic";

        /// <summary>The Settings row's help. Ink black's last sentence goes when every screen has it.</summary>
        public static string Help(Palette p) => p == Palette.InkBlack
            ? "Black background for OLED screens; uses less light. Some screens keep classic colors for now."
            : "The game's own colors.";
    }
}

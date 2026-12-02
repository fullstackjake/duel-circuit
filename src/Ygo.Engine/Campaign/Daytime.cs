using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// The parts of the day's rules read by the app (docs/dev/DAYTIME-SPEC-2026-12-02.md 4.2, 4.3, 5.2): which duels get First
    /// Light, who is in at Gus's now, and the band Overtime is priced by. No randomness: everything is read from saved state.
    /// </summary>
    public static class Daytime
    {
        /// <summary>The Seen key of Gus's one-time intro line (4.6).</summary>
        public const string IntroSeen = "daytime:intro";

        /// <summary>
        /// Whether a duel about to start gets First Light: a single duel (eventId null) of mode circuit, guest, ladder, tag (a won
        /// Tag Cup match), cup (a won Library match) or final (a won round), and FirstLightOpen.
        /// </summary>
        public static bool FirstLightFor(GameCalendar? calendar, string? eventId, CareerMode mode)
        {
            if (calendar == null || !string.IsNullOrEmpty(eventId)) return false;
            switch (mode)
            {
                case CareerMode.Circuit:
                case CareerMode.Guest:
                case CareerMode.Ladder:
                case CareerMode.Tag:
                case CareerMode.Cup:
                case CareerMode.Final:
                    return calendar.FirstLightOpen;
                default:
                    return false;
            }
        }

        /// <summary>The character ids in now (hours: lines naming the current slot and, if they name days, today), ordinal order; empty while slots are off.</summary>
        public static IReadOnlyList<string> InNow(GameCalendar? calendar)
        {
            if (calendar == null || calendar.Slot is not DaySlot slot) return Array.Empty<string>();
            int weekday = calendar.Weekday;
            return calendar.Daytime.Hours
                .Where(h => h.Slots.Contains(slot.Id) && (h.Days.Count == 0 || h.Days.Contains(weekday)))
                .Select(h => h.Character)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// Whether <paramref name="characterId"/> may speak now as far as hours go: true for a character with no hours: line, or
        /// one in now; false for one out of hours, and for any character with hours while slots are off. (ShopVoice.SpeakerIn.)
        /// </summary>
        public static bool IsIn(GameCalendar? calendar, string characterId)
        {
            if (calendar == null) return true;
            if (!calendar.Daytime.KeepsHours(characterId)) return true;
            return InNow(calendar).Contains(characterId);
        }

        /// <summary>
        /// The band whose price Overtime charges: the band of the latest circuit with any recipe unlocked (any lap); the last band
        /// when the Library is open. "" with no circuits; the first circuit's band with nothing unlocked yet.
        /// </summary>
        public static string ReachedBand(Profile profile, Circuits circuits)
        {
            var bands = circuits.All.Where(c => c.Band.Length > 0).ToList();
            if (bands.Count == 0) return "";
            if (profile.LibraryOpen) return bands[bands.Count - 1].Band;
            int latest = -1;
            foreach (var recipe in RecipeBook.All(circuits))
                if (recipe.Circuit > latest && recipe.Circuit < circuits.All.Count && RecipeBook.IsUnlocked(recipe, circuits, profile))
                    latest = recipe.Circuit;
            for (int c = latest; c >= 0; c--)
                if (circuits.All[c].Band.Length > 0) return circuits.All[c].Band;
            return bands[0].Band;
        }
    }
}

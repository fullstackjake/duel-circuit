using System;
using System.Globalization;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Overtime (docs/dev/DAYTIME-SPEC-2026-12-02.md 5.2): one more time today, sold once a day in overtime's slot (Late) when
    /// nothing holds the day, at a flat price by the highest band reached (daytime.txt's overtime: lines). A pure sink: it buys
    /// timing, not DP. Bought: <see cref="CalendarState.OvertimeDay"/> = Day, so <see cref="GameCalendar.DayTime"/> is one more
    /// today. Nothing ever refunds it (Close up, a concession, a quit, a reload). No randomness.
    /// </summary>
    public static class Overtime
    {
        /// <summary>The shop-hours hook of the line beside the button (<see cref="ShopVoice.OvertimeHook"/>).</summary>
        public const string Hook = ShopVoice.OvertimeHook;

        /// <summary>The overtime: line of <see cref="Daytime.ReachedBand"/> (the last band's after the Library opens); 0 when there is none.</summary>
        public static int Price(GameCalendar calendar, Profile profile, Circuits circuits)
        {
            if (calendar == null || profile == null || circuits == null) return 0;
            var band = Daytime.ReachedBand(profile, circuits);
            return band.Length > 0 && calendar.Daytime.OvertimePrices.TryGetValue(band, out var dp) && dp > 0 ? dp : 0;
        }

        /// <summary>
        /// Null when Overtime can be bought now (5.2), else a short reason for the button's tooltip: the calendar or the parts of
        /// the day off, the first day, Overtime off, already bought today, not its slot yet, "Overtime waits until &lt;event&gt; lets
        /// go" while an event holds the day, no time left, no price for the band, "Overtime is &lt;price&gt; DP" without the DP.
        /// </summary>
        public static string? Blocked(GameCalendar calendar, Profile profile, Circuits circuits)
        {
            if (calendar == null || profile == null) return "The calendar is off";
            if (calendar.Schedule.IsEmpty) return "The calendar is off";
            if (calendar.FirstDay || calendar.Day < 1) return "No overtime on the first day";
            if (!calendar.SlotsOn) return "The parts of the day are off";
            var slotId = calendar.Daytime.OvertimeSlot;
            var otSlot = slotId.Length > 0 ? calendar.Daytime.Slot(slotId) : null;
            if (otSlot == null) return "Gus isn't selling overtime";
            if (calendar.OvertimeToday) return "Overtime's bought for today";
            if (calendar.Slot is not DaySlot now || now.Id != otSlot.Id)
                return $"Overtime is a {otSlot.Name} thing";
            if (calendar.Holding) return $"Overtime waits until {calendar.HoldingName ?? "the event"} lets go";
            if (calendar.TimeLeft < 1) return "Today's time is spent";
            int price = Price(calendar, profile, circuits);
            if (price <= 0) return "Gus has no overtime price for your band";
            if (profile.Dp < price) return $"Overtime is {price.ToString("N0", CultureInfo.InvariantCulture)} DP";
            return null;
        }

        /// <summary>
        /// Buys today's Overtime: <see cref="Profile.Spend"/>(<see cref="Ledger.Overtime"/>, <see cref="Price"/>), then OvertimeDay =
        /// Day. False (nothing paid) when <see cref="Blocked"/>. The caller saves.
        /// </summary>
        public static bool Buy(GameCalendar calendar, Profile profile, Circuits circuits)
        {
            if (Blocked(calendar, profile, circuits) != null) return false;
            int price = Price(calendar, profile, circuits);
            if (!profile.Spend(Ledger.Overtime, price)) return false;
            calendar.State.OvertimeDay = calendar.Day;
            return true;
        }

        /// <summary>Close up's clause (5.3): "Your overtime goes with it." when bought today with time left; else null.</summary>
        public static string? CloseUpLine(GameCalendar? calendar) =>
            calendar != null && !calendar.Schedule.IsEmpty && calendar.OvertimeToday && calendar.TimeLeft >= 1 ? "Your overtime goes with it." : null;
    }
}

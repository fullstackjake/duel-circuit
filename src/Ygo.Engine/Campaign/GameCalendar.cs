using System;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// The in-game week calendar the Career's day and week accomplishments wait for (docs/dev/CAREER-SPEC-2026-12-01.md 5.4).
    /// Nothing implements it yet but <see cref="NullCalendar"/>: day and week entries parse and validate, and never pay or list.
    /// The calendar owns its rules: a duel belongs to the day it started on; a day never changes mid-duel; days pass only through
    /// play; which daily is offered is a pure function of (<see cref="Collection.Salt"/>, <see cref="Day"/>); a week takes at
    /// least 30 counted duels.
    /// </summary>
    public interface IGameCalendar
    {
        /// <summary>False today (<see cref="NullCalendar.Instance"/>): day and week entries are absent everywhere.</summary>
        bool Running { get; }
        /// <summary>The in-game day since the save began, 0-based; never goes back.</summary>
        int Day { get; }
        /// <summary>The week id (Day / 7 unless the calendar says otherwise).</summary>
        int Week { get; }
        /// <summary>0 Monday .. 6 Sunday, for "days:".</summary>
        int Weekday { get; }
        /// <summary>(old Day, new Day), raised only between duels, after a result is saved.</summary>
        event Action<int, int>? DayStarted;
    }

    /// <summary>No calendar: not running, day 0, nothing ever starts.</summary>
    public sealed class NullCalendar : IGameCalendar
    {
        public static readonly NullCalendar Instance = new NullCalendar();

        private NullCalendar() { }

        public bool Running => false;
        public int Day => 0;
        public int Week => 0;
        public int Weekday => 0;

        public event Action<int, int>? DayStarted
        {
            add { }
            remove { }
        }
    }
}

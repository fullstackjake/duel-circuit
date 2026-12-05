using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>One event: line of campaign/calendar.txt: its duels spend <see cref="Cost"/> (or the whole day) once a day.</summary>
    public sealed class CalendarEvent
    {
        public string Id = "", Target = "", Name = "";
        /// <summary>1-4; 0 with <see cref="WholeDay"/>.</summary>
        public int Cost;
        public bool WholeDay;
        /// <summary>The weekdays its unwon matches may start (0 Monday); empty: any day.</summary>
        public IReadOnlyList<int> Days = Array.Empty<int>();
        /// <summary>The slots its new entries start in (daytime.txt's slot-event:, merged by <see cref="CalendarSchedule.WithOverlays"/>); empty: any.</summary>
        public IReadOnlyList<string> Slots = Array.Empty<string>();
        /// <summary>calendar.txt's cost before an overlay changed <see cref="Cost"/> (0: no overlay, the same).</summary>
        public int BaseCost;
        /// <summary>Holds the day while in progress on its <see cref="Days"/>, spent or not (weekend phases; DAYTIME-SPEC 6.7).</summary>
        public bool HoldsFromEntry;
        /// <summary>False: it never picks up on a later day (Close up's prompt says so, in <see cref="CloseUpLine"/>'s words).</summary>
        public bool Resumes = true;
        /// <summary>Close up's question while it holds the day and doesn't resume ("" : a plain one).</summary>
        public string CloseUpLine = "";

        /// <summary>A member-wise copy (WithOverlays never changes the schedule it copies).</summary>
        public CalendarEvent Copy() => (CalendarEvent)MemberwiseClone();
    }

    /// <summary>
    /// The event ids a result passes to <see cref="GameCalendar.Count"/> (docs/dev/CALENDAR-SPEC-2026-12-01.md 3.1) and when an
    /// event is still in progress (3.3), read from saved state only.
    /// </summary>
    public static class CalendarEvents
    {
        public const string EveryEra = "everyera", Locals = "locals", Road = "road";
        /// <summary>Gus's Time Capsule's event id (CAPSULE-BUILD-SPEC 3.7): a sitting takes the day as a Road run does.</summary>
        public const string Capsule = "capsule";
        /// <summary>The weekend events' kind ("weekend:&lt;block&gt;.rounds", ".cut"; DAYTIME-SPEC 6.10): their in-progress answer is the <see cref="WeekendSlot"/>'s.</summary>
        public const string Weekend = "weekend";

        public static string TagCup(TagCup cup) => CalendarSchedule.TagCupKind + ":" + cup.Name;
        public static string LibraryCup(Circuit cup) => CalendarSchedule.LibraryKind + ":" + cup.Name;
        public static string Bracket(string kind) => CalendarSchedule.BracketKind + ":" + kind;

        /// <summary>
        /// 3.3's InProgress for an event id; false for an unknown target. tagcup:&lt;n&gt;: the cup isn't cleared this cycle (a
        /// match not in <see cref="Profile.MatchWins"/>); library:&lt;n&gt;: the cup isn't cleared (<see cref="Library.IsCleared"/>:
        /// a required match not in <see cref="Profile.LibraryWins"/>; the optional Champion's table never holds a day);
        /// everyera: a round isn't won (<see cref="Library.FinalKey"/> not in LibraryWins);
        /// locals / bracket:&lt;kind&gt;: the running bracket is that kind and you're still in; road: a run is active;
        /// capsule: a capsule is active (<see cref="CapsuleState.Active"/> set; CAPSULE-BUILD-SPEC 3.7, the Road's rule);
        /// weekend:&lt;block&gt;.rounds / .cut: <paramref name="weekends"/>' answer (<see cref="WeekendSlot.InProgress"/>; false without one).
        /// </summary>
        public static bool InProgress(Profile profile, Circuits circuits, Library? library, string target, WeekendSlot? weekends = null, GameCalendar? calendar = null)
        {
            if (string.IsNullOrEmpty(target)) return false;
            var colon = target.IndexOf(':');
            var kind = (colon < 0 ? target : target.Substring(0, colon)).ToLowerInvariant();
            var arg = colon < 0 ? "" : target.Substring(colon + 1).Trim();
            switch (kind)
            {
                case CalendarSchedule.TagCupKind:
                {
                    int cup = -1;
                    for (int i = 0; i < circuits.TagCups.Count; i++)
                        if (circuits.TagCups[i].Name.Equals(arg, StringComparison.OrdinalIgnoreCase)) { cup = i; break; }
                    // (Open too: New Game+ clears the cup's wins, and a cup not open in the new lap is not in progress, 3.8.)
                    return cup >= 0 && circuits.IsTagCupOpen(cup, profile) && !circuits.IsTagCupCleared(cup, profile);
                }
                case CalendarSchedule.LibraryKind:
                {
                    if (library == null) return false;
                    int cup = library.IndexOf(arg);
                    return cup >= 0 && !library.IsCleared(cup, profile);
                }
                case EveryEra when colon < 0:
                    return library != null && !library.FinalCleared(profile);
                case Locals when colon < 0:
                    return profile.Bracket is Campaign.Bracket local && local.Kind == Brackets.LocalsKind && local.YourMatch() >= 0;
                case CalendarSchedule.BracketKind:
                    return arg.Length > 0 && profile.Bracket is Campaign.Bracket b && b.Kind == arg && b.YourMatch() >= 0;
                case Road when colon < 0:
                    return profile.Road.Active != null;
                case Capsule when colon < 0:
                    return profile.Capsule.Active != null;
                case Weekend when colon >= 0:
                    return weekends != null && weekends.InProgress(profile, calendar, target);
                default:
                    return false;
            }
        }

        /// <summary>
        /// A Tag Cup match not won this cycle (<see cref="Circuits.TagKey"/> not in <see cref="Profile.MatchWins"/>; New Game+ clears
        /// them). Read before the record; its result is ForTag's wasUnwon.
        /// </summary>
        public static bool TagUnwon(Profile profile, Circuits circuits, int cup, int match) =>
            cup >= 0 && cup < circuits.TagCups.Count && match >= 0 && match < circuits.TagCups[cup].Matches.Count
            && !profile.MatchWins.ContainsKey(Circuits.TagKey(cup, match));

        /// <summary>
        /// A Library cup match not won and its cup not cleared (LibraryWins, never cleared by New Game+: "not won this cycle" is
        /// "never won"), so the optional Champion's table of a cleared cup is a single duel. Read before the record (ForCup's wasUnwon).
        /// </summary>
        public static bool CupUnwon(Profile profile, Library library, int cup, int match) =>
            cup >= 0 && cup < library.Cups.Count && match >= 0 && match < library.Cups[cup].Matches.Count
            && !library.HasWon(profile, cup, match) && !library.IsCleared(cup, profile);

        /// <summary>An Every Era round never won (<see cref="Library.FinalWon"/>). Read before the record (ForRound's wasUnwon).</summary>
        public static bool RoundUnwon(Profile profile, Library library, int round) =>
            round >= 0 && round < library.Rounds.Count && !library.FinalWon(profile, round);

        /// <summary>The event id a tag result belongs to: TagCup(cup) when <paramref name="wasUnwon"/>, else null (a single duel).</summary>
        public static string? ForTag(Circuits circuits, int cup, bool wasUnwon) =>
            wasUnwon && cup >= 0 && cup < circuits.TagCups.Count ? TagCup(circuits.TagCups[cup]) : null;

        /// <summary>The event id a Library cup result belongs to: LibraryCup(cup) when <paramref name="wasUnwon"/>, else null.</summary>
        public static string? ForCup(Library library, int cup, bool wasUnwon) =>
            wasUnwon && cup >= 0 && cup < library.Cups.Count ? LibraryCup(library.Cups[cup]) : null;

        /// <summary>An Every Era round: <see cref="EveryEra"/> when <paramref name="wasUnwon"/> (its <see cref="Library.FinalKey"/> not in LibraryWins), else null.</summary>
        public static string? ForRound(bool wasUnwon) => wasUnwon ? EveryEra : null;

        /// <summary>Your bracket match: <see cref="Locals"/> or Bracket(b.Kind).</summary>
        public static string ForBracket(Bracket b) => b.Kind == Brackets.LocalsKind ? Locals : Bracket(b.Kind);
    }
}

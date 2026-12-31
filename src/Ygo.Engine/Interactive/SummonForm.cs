using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Protocol;

namespace Ygo.Engine.Interactive
{
    /// <summary>One monster of a run of Special Summons (JAK-119): what the core will offer and what the player chose.</summary>
    public sealed class SummonEntry
    {
        public uint Code;
        /// <summary>The position mask offered; 0 = the core asks no position for this card.</summary>
        public uint Positions;
        /// <summary>Chosen; default face-up Attack when offered, else the first offered (0 when no position is asked).</summary>
        public uint Position;
        /// <summary>Chosen own Main Monster Zone sequence, -1 = not summoned (N of M).</summary>
        public int Zone = -1;
        /// <summary>Its RevealedCard.Index in the player's open tray, -1 = not from a tray.</summary>
        public int RevealIndex = -1;
        /// <summary>Token entries the core asks no position for: the position it lands in (from the scratch copy); 0 = unknown.</summary>
        public uint LandsIn;
        /// <summary>N of M: its index in the selection prompt's card list (-1 when there is no selection).</summary>
        internal int Candidate = -1;

        internal SummonEntry Copy() => new SummonEntry { Code = Code, Positions = Positions, Position = Position, Zone = Zone, RevealIndex = RevealIndex, LandsIn = LandsIn, Candidate = Candidate };
    }

    /// <summary>
    /// The one-screen form for a run of Special Summons (JAK-119): a position switch per monster, zones filled left to right
    /// with an optional move, and in N of M which monsters are summoned. <see cref="BuildPlan"/> turns it into the answers
    /// <see cref="HumanDuelist.SubmitPlan"/> gives the core one prompt at a time.
    /// </summary>
    public sealed class SummonForm
    {
        private readonly List<SummonEntry> _entries;
        private readonly List<int> _free;

        public int Player;
        /// <summary>The resolving card's code (banner), 0 unknown.</summary>
        public uint Source;
        public IReadOnlyList<SummonEntry> Entries => _entries;
        /// <summary>Own Main Monster Zone sequences free at the first prompt, left to right as the player sees them (0 first).</summary>
        public IReadOnlyList<int> FreeZones => _free;
        /// <summary>How many must be summoned (== Entries.Count unless N of M).</summary>
        public int Summon;
        public bool IsSelection => Summon < _entries.Count;

        /// <summary>The prompt the form was made for: a plan answers it first.</summary>
        internal Prompt Prompt;

        internal SummonForm(Prompt prompt, int player, uint source, List<SummonEntry> entries, List<int> freeZones, int summon)
        {
            Prompt = prompt;
            Player = player;
            Source = source;
            _entries = entries;
            _free = freeZones.OrderBy(z => z).ToList();
            Summon = Math.Min(summon, Math.Min(entries.Count, _free.Count));
            foreach (var e in _entries)
            {
                e.Position = DefaultPosition(e.Positions);
                e.Zone = -1;
            }
            // Decision 2: zones fill left to right, in the entries' order; N of M includes the first N.
            for (int i = 0; i < Summon; i++) _entries[i].Zone = _free[i];
        }

        /// <summary>Decision 1: face-up Attack when offered, else the first offered in the presenter's order.</summary>
        public static uint DefaultPosition(uint mask)
        {
            if (mask == 0) return 0;
            foreach (var p in new[] { Ygo.Engine.Position.FaceUpAttack, Ygo.Engine.Position.FaceUpDefense, Ygo.Engine.Position.FaceDownDefense, Ygo.Engine.Position.FaceDownAttack })
                if ((mask & p) != 0) return p;
            return 0;
        }

        /// <summary>Sets an offered position (one bit of the entry's mask); anything else throws.</summary>
        public void SetPosition(int entry, uint position)
        {
            var e = _entries[entry];
            if (e.Positions == 0 || (e.Positions & position) != position || position == 0 || (position & (position - 1)) != 0)
                throw new ArgumentException($"position 0x{position:x} is not offered for this monster (mask 0x{e.Positions:x})");
            e.Position = position;
        }

        /// <summary>
        /// N of M only: includes a monster (it takes the leftmost free zone no other included monster holds; when all N are
        /// already in, nothing changes) or leaves it out (its zone is freed).
        /// </summary>
        public void SetIncluded(int entry, bool included)
        {
            if (!IsSelection) throw new InvalidOperationException("every monster is summoned: there is nothing to leave out");
            var e = _entries[entry];
            if (!included) { e.Zone = -1; return; }
            if (e.Zone >= 0) return;
            foreach (var z in _free)
                if (_entries.All(o => o.Zone != z)) { e.Zone = z; return; }
        }

        /// <summary>
        /// Moves a monster to a free zone; if another monster holds it, the two swap (a monster left out in N of M swaps
        /// places with the one it displaces, which is then left out).
        /// </summary>
        public void MoveTo(int entry, int zone)
        {
            if (!_free.Contains(zone)) throw new ArgumentException($"zone {zone} is not free");
            var e = _entries[entry];
            var holder = _entries.FirstOrDefault(o => o != e && o.Zone == zone);
            if (holder != null) holder.Zone = e.Zone;
            e.Zone = zone;
        }

        public int Included => _entries.Count(e => e.Zone >= 0);

        /// <summary>Null when Confirm is allowed; otherwise why not ("Choose 2 more monsters").</summary>
        public string? Problem
        {
            get
            {
                int missing = Summon - Included;
                if (missing > 0) return $"Choose {missing} more monster{(missing == 1 ? "" : "s")}";
                if (missing < 0) return $"Leave out {-missing} more monster{(missing == -1 ? "" : "s")}";
                return null;
            }
        }

        public SummonPlan BuildPlan()
        {
            var problem = Problem;
            if (problem != null) throw new InvalidOperationException(problem);
            var steps = _entries.Where(e => e.Zone >= 0).Select(e => e.Copy()).ToList();
            if (HumanDuelist.DebugRevealMutant == "wrongcode" && steps.Count > 0) steps[0].Code ^= 1; // a plan naming a wrong card (checks only)
            int[]? selection = IsSelection ? _entries.Where(e => e.Zone >= 0).Select(e => e.Candidate).OrderBy(i => i).ToArray() : null;
            if (selection != null && HumanDuelist.DebugRevealMutant == "selectfirst") selection = Enumerable.Range(0, Summon).ToArray();
            if (selection != null && HumanDuelist.DebugRevealMutant == "selbytes") selection = selection.Reverse().ToArray(); // the same cards, other bytes
            return new SummonPlan(Prompt, Player, steps, selection);
        }
    }

    /// <summary>The answers of a <see cref="SummonForm"/>; opaque to the UI.</summary>
    public sealed class SummonPlan
    {
        internal readonly Prompt Prompt;
        internal readonly int Player;
        internal readonly List<SummonEntry> Steps;
        /// <summary>N of M: the selection prompt's answer (candidate indices, ascending), null otherwise.</summary>
        internal readonly int[]? Selection;
        internal bool SelectionDone;
        internal readonly bool[] Placed, Positioned;
        /// <summary>The step whose zone was answered last (its position prompt comes next).</summary>
        internal int Current = -1;

        internal SummonPlan(Prompt prompt, int player, List<SummonEntry> steps, int[]? selection)
        {
            Prompt = prompt;
            Player = player;
            Steps = steps;
            Selection = selection;
            Placed = new bool[steps.Count];
            Positioned = new bool[steps.Count];
        }

        internal bool Complete => (Selection == null || SelectionDone) && Placed.All(x => x)
                                  && Steps.Select((s, i) => s.Positions == 0 || Positioned[i]).All(x => x);
    }
}

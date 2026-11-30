using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Ygo.Engine.Campaign
{
    /// <summary>What a stamp counts (ALBUM-NEXT-DESIGN 2.2: each a number the player already sees somewhere).</summary>
    public enum StampMeasure { Cards, Sets, MasterSets, Slabs, GemSlabs, Spreads, GusTen }

    /// <summary>
    /// One Album stamp (ALBUM-NEXT-DESIGN 2.2 with spec change 10; words from ALBUM-NEXT-LINES 2.1-2.2): its id, who stamps
    /// it (a character id), the ink (<see cref="Face"/>), the faint outline's line before it's earned (<see cref="Requirement"/>,
    /// "{n}" for the count so far: "" for Gus's page, which shows as his back page instead), the dated line once it's earned
    /// (<see cref="Done"/>, "{date}"), the landing line (<see cref="Line"/>), the cover it pays ("" for none), and its measure
    /// and step.
    /// </summary>
    public sealed class StampDef
    {
        public string Id = "", Voice = "", Face = "", Requirement = "", CoverId = "";
        public StampMeasure Measure;
        public int Step;
        public string Done = "", Line = "";
    }

    /// <summary>A stamp recorded on this save: the day it was first met ("yyyy-mm-dd") and whether it has landed on the bookplate.</summary>
    public sealed class StampRecord
    {
        public string Id = "";
        public string Date = "";
        public bool Landed;
    }

    /// <summary>
    /// The Album's milestone stamps (JAK-41): 15, recorded once with the date the first <see cref="Check"/> found their step
    /// met and never tested again (selling below a step changes nothing; an old save's met stamps are recorded, and dated,
    /// on its first check), then landed on the bookplate on the next Album open (<see cref="Waiting"/>, <see cref="Land"/>).
    /// Nothing here moves DP or writes a ledger line. Saved as optional "albumstamp &lt;id&gt; &lt;yyyy-mm-dd&gt; &lt;0|1 landed&gt;"
    /// lines; New Game+ keeps them. <c>spread-1</c> and <c>spreads-6</c> count the finished themed spreads (JAK-44,
    /// <see cref="AlbumSpreads.FinishedCount"/>) when a check is given the spreads catalog.
    /// The stamp <c>gus-last-page</c> is met when <see cref="Keepsakes.GusTen"/> is all complete; its keepsake is paid by
    /// <see cref="CardUnlocks.GiveGusKeepsake"/> (from <see cref="CardUnlocks.CheckSets"/>, and from <see cref="Check(Profile, AlbumIndex?,
    /// PackCatalog, DateTime, CardUnlocks?)"/> when it's given the unlocks). Slabs and Gem Mint slabs count no keepsake.
    /// </summary>
    public static class AlbumStamps
    {
        public const string GusLastPage = "gus-last-page";

        private static StampDef S(string id, StampMeasure m, int step, string voice, string face, string requirement, string done, string line, string cover = "") =>
            new StampDef { Id = id, Measure = m, Step = step, Voice = voice, Face = face, Requirement = requirement, Done = done, Line = line, CoverId = cover };

        private static readonly IReadOnlyList<StampDef> _all = new[]
        {
            S("cards-100", StampMeasure.Cards, 100, "old-gus", "100 CARDS", "100 cards · {n} of 100", "100 cards · {date}",
                "A hundred cards. That's not a deck anymore, kid. That's a collection."),
            S("cards-250", StampMeasure.Cards, 250, "old-gus", "250 CARDS", "250 cards · {n} of 250", "250 cards · {date}",
                "Two hundred fifty. That's where a shoebox stops closing. Good thing you've got the album."),
            S("cards-500", StampMeasure.Cards, 500, "old-gus", "500 CARDS", "500 cards · {n} of 500", "500 cards · {date}",
                "Five hundred cards. Most folks never get past a binder. You're past it.", "green-baize"),
            S("cards-1000", StampMeasure.Cards, 1000, "old-gus", "1,000 CARDS", "1,000 cards · {n} of 1,000", "1,000 cards · {date}",
                "A thousand cards. I had a thousand once. Took me till '07."),
            S("cards-2000", StampMeasure.Cards, 2000, "old-gus", "2,000 CARDS", "2,000 cards · {n} of 2,000", "2,000 cards · {date}",
                "Two thousand. You could open a shop. Please don't. I can't take the competition.", "waxed-canvas"),
            S("cards-4000", StampMeasure.Cards, 4000, "old-gus", "4,000 CARDS", "4,000 cards · {n} of 4,000", "4,000 cards · {date}",
                "Four thousand cards. That's what a life of Fridays looks like. Mine looked like this, once."),
            S("sets-1", StampMeasure.Sets, 1, "old-gus", "FIRST SET", "Complete a set", "First set complete · {date}",
                "First set, stamped. The frame's for the wall. The stamp's for the book."),
            S("sets-3", StampMeasure.Sets, 3, "old-gus", "THREE SETS", "3 sets complete · {n} of 3", "3 sets complete · {date}",
                "Three sets, every common. You and me, kid. The only two who keep the commons."),
            S("sets-10", StampMeasure.Sets, 10, "old-gus", "TEN SETS", "10 sets complete · {n} of 10", "10 sets complete · {date}",
                "Ten sets. I'm out of wall for the frames. Worth it.", "gilt-edge"),
            S("master-1", StampMeasure.MasterSets, 1, "odile", "EVERY RARITY", "Every rarity of one set", "Every rarity of a set · {date}",
                "Every rarity the set printed. That's not a collection anymore. It's a catalog. I mean that kindly.", "archive-board"),
            S("slab-1", StampMeasure.Slabs, 1, "odile", "FIRST SLAB", "Own a slab", "First slab · {date}",
                "Your first slab. Whatever grade it is, the glass keeps it honest now."),
            S("gem-1", StampMeasure.GemSlabs, 1, "odile", "GEM MINT", "A Gem Mint slab", "First Gem Mint slab · {date}",
                "Gem Mint, in your book. I said I don't say that often. I meant it.", "frosted-acrylic"),
            S("spread-1", StampMeasure.Spreads, 1, "old-gus", "FIRST SPREAD", "Finish a spread", "First spread finished · {date}",
                "First spread, stamped. The spine's got its date on it too."),
            S("spreads-6", StampMeasure.Spreads, 6, "old-gus", "SIX SPREADS", "6 spreads finished · {n} of 6", "6 spreads finished · {date}",
                "Six spreads. Half this shop has a page in your album now.", "patchwork"),
            S(GusLastPage, StampMeasure.GusTen, Keepsakes.GusSets, "old-gus", "GUS'S TEN", "", "Gus's first ten · {date}",
                "My first ten, in somebody else's book. Best place for them."),
        };

        /// <summary>The 15, in bookplate order.</summary>
        public static IReadOnlyList<StampDef> All => _all;

        public static StampDef? Get(string id) => _all.FirstOrDefault(s => s.Id == id);

        private static int Order(string id)
        {
            for (int i = 0; i < _all.Count; i++) if (_all[i].Id == id) return i;
            return _all.Count;
        }

        /// <summary>
        /// Records every stamp whose measure now meets its step (once: a recorded stamp is never tested again), dated
        /// <paramref name="today"/>, not landed. <paramref name="index"/> null: the cheap measures only (cards, sets, slabs, Gem
        /// Mint slabs, Gus's ten), as the shop, the trader, the van, the desk and the duel results check them; with the Album's
        /// index also master sets (spreads: the overload with the spreads catalog). Returns the ids recorded by this call, in bookplate order. Writes no
        /// ledger line and moves no DP.
        /// </summary>
        public static IReadOnlyList<string> Check(Profile p, AlbumIndex? index, PackCatalog catalog, DateTime today) => Check(p, index, catalog, today, null);

        /// <summary>
        /// <see cref="Check(Profile, AlbumIndex?, PackCatalog, DateTime)"/>, then, with <paramref name="unlocks"/>, Gus's keepsake
        /// (<see cref="CardUnlocks.GiveGusKeepsake"/>) whenever <c>gus-last-page</c> is recorded (by this call or before) and the
        /// keepsake isn't given yet: an old save whose ten were complete before JAK-42 gets the stamp and the card together on its
        /// first Album open, so the scene never waits for a later shop or duel. Once per save, like every keepsake.
        /// </summary>
        public static IReadOnlyList<string> Check(Profile p, AlbumIndex? index, PackCatalog catalog, DateTime today, CardUnlocks? unlocks) =>
            Check(p, index, catalog, today, unlocks, null, null);

        /// <summary>
        /// <see cref="Check(Profile, AlbumIndex?, PackCatalog, DateTime, CardUnlocks?)"/> with the themed spreads (JAK-44): with
        /// <paramref name="spreads"/>, <paramref name="ctx"/> and <paramref name="index"/> all given, <see cref="AlbumSpreads.Check"/>
        /// runs first (spreads open, finished spreads record their "spread:&lt;id&gt;" stamps); then, with <paramref name="spreads"/>,
        /// the Spreads measure (<c>spread-1</c>, <c>spreads-6</c>) counts <see cref="AlbumSpreads.FinishedCount"/>. With spreads and
        /// ctx but no index (the cheap path: shop, trader, van, desk, duel results) spreads whose opens: now hold are only marked
        /// open (<see cref="AlbumSpreads.MarkOpen"/>), so they stay open through New Game+. Returns the bookplate stamps
        /// (<see cref="All"/>) recorded by this call only; the spreads' own stamps are <see cref="AlbumSpreads.Waiting"/>, and the
        /// spreads finished by this call come from the overload with <c>out finishedSpreads</c>.
        /// </summary>
        public static IReadOnlyList<string> Check(Profile p, AlbumIndex? index, PackCatalog catalog, DateTime today, CardUnlocks? unlocks,
                                                  SpreadCatalog? spreads, SpreadContext? ctx) =>
            Check(p, index, catalog, today, unlocks, spreads, ctx, out _);

        /// <summary>
        /// <see cref="Check(Profile, AlbumIndex?, PackCatalog, DateTime, CardUnlocks?, SpreadCatalog?, SpreadContext?)"/>, also giving the
        /// spread ids it finished (<see cref="AlbumSpreads.Check"/>'s list, file order; empty without an index), for a "spread finished" line.
        /// </summary>
        public static IReadOnlyList<string> Check(Profile p, AlbumIndex? index, PackCatalog catalog, DateTime today, CardUnlocks? unlocks,
                                                  SpreadCatalog? spreads, SpreadContext? ctx, out IReadOnlyList<string> finishedSpreads)
        {
            finishedSpreads = Array.Empty<string>();
            if (spreads != null && ctx != null)
            {
                if (index != null) finishedSpreads = AlbumSpreads.Check(p, spreads, index, ctx, today);
                else AlbumSpreads.MarkOpen(p, spreads, ctx);
            }
            var recorded = Record(p, index, catalog, today, spreads);
            if (unlocks != null && p.Stamps.ContainsKey(GusLastPage) && !Keepsakes.Given(p, Keepsakes.GusAlbum)) unlocks.GiveGusKeepsake(p);
            return recorded;
        }

        private static IReadOnlyList<string> Record(Profile p, AlbumIndex? index, PackCatalog catalog, DateTime today, SpreadCatalog? spreads)
        {
            var recorded = new List<string>();
            string date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            IReadOnlyList<PackSet>? ten = null;
            foreach (var def in _all)
            {
                if (p.Stamps.ContainsKey(def.Id)) continue;
                int? have = Measure(p, index, catalog, def, ref ten, spreads);
                if (have == null || have.Value < def.Step) continue;
                p.Stamps[def.Id] = new StampRecord { Id = def.Id, Date = date };
                recorded.Add(def.Id);
            }
            return recorded;
        }

        /// <summary>A measure now, or null when it can't be measured here (master sets without an index; spreads without the spreads catalog).</summary>
        private static int? Measure(Profile p, AlbumIndex? index, PackCatalog catalog, StampDef def, ref IReadOnlyList<PackSet>? ten, SpreadCatalog? spreads)
        {
            switch (def.Measure)
            {
                case StampMeasure.Cards: return p.Collection.Distinct;
                case StampMeasure.Sets: return p.SetsDone.Count;
                // Slabs you made or bought: a keepsake's slab (Gus's) doesn't count.
                case StampMeasure.Slabs: return p.Collection.All.Count(c => c.IsSlab && !c.IsKeepsake);
                case StampMeasure.GemSlabs: return p.Collection.All.Count(c => c.Slab >= 10 && !c.IsKeepsake);
                case StampMeasure.MasterSets:
                    return index == null ? (int?)null : MasterSets(index);
                case StampMeasure.GusTen:
                    ten ??= Keepsakes.GusTen(catalog);
                    // Only a full list of ten counts (a shop with fewer sets can't earn it).
                    return ten.Count == Keepsakes.GusSets ? Keepsakes.GusProgress(p, ten).done : 0;
                case StampMeasure.Spreads:
                    // Recorded spread stamps that count (JAK-44): First Pages and the Road don't.
                    return spreads == null ? (int?)null : AlbumSpreads.FinishedCount(p, spreads);
                default: return null;
            }
        }

        /// <summary>Sets whose "Every rarity" is full (owner decision 5's count, the Sets shelf's): shop sets only, not themes.</summary>
        public static int MasterSets(AlbumIndex index) =>
            index.Sets.Count(s => s.Archetype == 0 && s.EveryRarityTotal > 0 && s.EveryRarityOwned >= s.EveryRarityTotal);

        /// <summary>
        /// Stamps recorded and not landed yet, oldest first (by date, then bookplate order): only this build's 15 (<see cref="All"/>).
        /// A line with another id (an old design id, a hand edit, a newer build's stamp after a downgrade) is kept in the save as
        /// read, so a newer build still has it, but never waits here, so the Album button's mark always clears.
        /// </summary>
        public static IReadOnlyList<StampRecord> Waiting(Profile p) =>
            p.Stamps.Values.Where(s => !s.Landed && Get(s.Id) != null).OrderBy(s => s.Date, StringComparer.Ordinal).ThenBy(s => Order(s.Id)).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();

        /// <summary>Marks a recorded stamp landed (shown on the bookplate). Nothing for a stamp that isn't recorded.</summary>
        public static void Land(Profile p, string id)
        {
            if (p.Stamps.TryGetValue(id, out var s)) s.Landed = true;
        }

        /// <summary>
        /// A stamp's progress: (the measure now, its step). A recorded stamp reads at least its step (it stays earned). Master
        /// sets without an index and spreads without the spreads catalog read 0.
        /// </summary>
        public static (int have, int need) Progress(Profile p, AlbumIndex? index, PackCatalog catalog, string id) => Progress(p, index, catalog, id, null);

        /// <summary><see cref="Progress(Profile, AlbumIndex?, PackCatalog, string)"/>, with the spreads catalog for <c>spread-1</c> and <c>spreads-6</c> ("6 spreads finished · 2 of 6").</summary>
        public static (int have, int need) Progress(Profile p, AlbumIndex? index, PackCatalog catalog, string id, SpreadCatalog? spreads)
        {
            var def = Get(id);
            if (def == null) return (0, 0);
            IReadOnlyList<PackSet>? ten = null;
            int have = Measure(p, index, catalog, def, ref ten, spreads) ?? 0;
            if (p.Stamps.ContainsKey(id)) have = Math.Max(have, def.Step);
            return (have, def.Step);
        }

        /// <summary>A stamp's outline line with its count filled ("500 cards · 431 of 500").</summary>
        public static string RequirementText(StampDef def, int have) =>
            def.Requirement.Replace("{n}", have.ToString("N0", CultureInfo.InvariantCulture));

        /// <summary>A recorded stamp's dated line ("500 cards · 2026-11-29").</summary>
        public static string DoneText(StampDef def, StampRecord record) => def.Done.Replace("{date}", record.Date);
    }
}

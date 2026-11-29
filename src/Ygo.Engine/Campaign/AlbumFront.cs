using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Ygo.Engine.Campaign
{
    /// <summary>The fixed plate texts (docs/dev/ALBUM-NEXT-UI-2026-11-29.md 3.3): the name, its grade, its printing, the date placed.</summary>
    public enum PlateKind { Name, Grade, Printing, Date }

    /// <summary>
    /// A front-page slot or a stand you filled: the copy (by id, the truth) and its card code, kept only to name the copy
    /// if it vanishes ("Dark Magician left your front page.").
    /// </summary>
    public sealed class ShownSlot
    {
        public int CopyId;
        public uint Code;
    }

    /// <summary>A brass plate, engraved for a copy (it travels with the copy, not the stand): its text kind and the day it was chosen ("yyyy-mm-dd").</summary>
    public sealed class Plate
    {
        public PlateKind Kind;
        public string Date = "";
    }

    /// <summary>
    /// One drawn slot of the front page or the shelf: the copy on it (null: an empty sleeve or a dust stand), whether it is
    /// Odile's pick (display only: not placed, not protected) and whether the copy is at the Grading Desk.
    /// </summary>
    public sealed class ShownCopy
    {
        public int Slot;
        public CardCopy? Copy;
        public bool Pick;
        public bool AtDesk;
    }

    /// <summary>
    /// The Album's front page and the Champion's shelf (JAK-40, docs/dev/ALBUM-NEXT-SPEC-2026-11-29.md "JAK-40 build
    /// interfaces"; rules in ALBUM-NEXT-DESIGN 1.4-1.7): 10 showcase slots (0 = the hero), 10 stands, plates from a fixed
    /// list, and the slab case. All free: nothing here moves DP or writes a ledger line. The profile holds what you placed
    /// (<see cref="Profile.Front"/>, <see cref="Profile.Shelf"/>, <see cref="Profile.Plates"/>); Odile's picks fill the rest
    /// for display only. Load keeps the lines as read; <see cref="Prune"/> clears what no longer holds when the Album opens.
    /// </summary>
    public static class AlbumFront
    {
        public const int Slots = 10, Stands = 10;
        /// <summary>Stands always drawn (shelf A), even with fewer slabs (dust outlines).</summary>
        public const int MinStandsDrawn = 5;

        public const string RefuseNotSlab = "Only slabs go on a stand.";
        public const string RefuseNoCopy = "That copy isn't in your collection.";
        public const string RefuseNoSlot = "There's no such place.";

        /// <summary>Orvel's refusals (ALBUM-NEXT-LINES 1.4 `orvel.on-front`, `orvel.on-shelf`: quoted, no speaker tag, as <see cref="Ante.Blocked"/>).</summary>
        public const string OrvelOnFront = "\"That one's on your front page. Take it down first, if you mean it.\"";
        public const string OrvelOnShelf = "\"That one's on your shelf. Take it down first, if you mean it.\"";
        /// <summary>The bond trade's refusal (LINES `trade.on-front`), worded for the trade screen's "No trade: {reason}." line.</summary>
        public const string TradeRefusal = "that copy is on your front page or shelf; take it down first";

        // ---- Pruning --------------------------------------------------------------------------------------------------

        /// <summary>
        /// Clears dead slots and plates (design 1.5): a front-page slot whose copy is gone or whose card is missing from the
        /// card data; a stand whose copy is gone, missing from the card data, or no longer a slab and not at the desk (cracked
        /// back to Raw); a plate whose copy is gone (a crack keeps it). A copy placed twice on the front page (or on two
        /// stands) keeps its first place. Returns one note per clear, in the LINES words ("{card} left your front page.",
        /// "{card} left the shelf.", "The plate for {card} went with it."), naming the card from the code saved with the
        /// slot; nothing is said for a card the card data doesn't have. Called by the Album on open; the caller saves when
        /// anything changed (a note, or a silent clear: <see cref="Prune(Profile, ICardDataProvider, out bool)"/>).
        /// </summary>
        public static IReadOnlyList<string> Prune(Profile profile, ICardDataProvider cards) => Prune(profile, cards, out _);

        /// <summary><see cref="Prune(Profile, ICardDataProvider)"/>, saying whether anything was cleared (silent clears included).</summary>
        public static IReadOnlyList<string> Prune(Profile profile, ICardDataProvider cards, out bool changed)
        {
            changed = false;
            var notes = new List<string>();
            var byId = ById(profile);
            string? NameOf(uint code) => code == 0 ? null : cards.Get(code)?.Name is string n && n.Length > 0 ? n : null;

            // The codes saved with each placed copy, read before any slot clears (a gone plate is named by them).
            var savedCodes = new Dictionary<int, uint>();
            foreach (var s in profile.Front.Concat(profile.Shelf))
                if (s != null && s.Code != 0) savedCodes[s.CopyId] = s.Code;

            var seen = new HashSet<int>();
            var front = profile.Front;
            for (int i = 0; i < front.Length; i++)
            {
                var slot = front[i];
                if (slot == null) continue;
                bool gone = !byId.TryGetValue(slot.CopyId, out var copy);
                bool missing = !gone && cards.Get(copy!.Code) == null;
                bool twice = !gone && !missing && !seen.Add(slot.CopyId);
                if (!gone && !missing && !twice && i < Slots) continue;
                front[i] = null;
                changed = true;
                if (gone && NameOf(slot.Code) is string name) notes.Add($"{name} left your front page.");
            }

            seen.Clear();
            var plateNamed = new HashSet<int>();
            var shelf = profile.Shelf;
            for (int i = 0; i < shelf.Length; i++)
            {
                var slot = shelf[i];
                if (slot == null) continue;
                bool gone = !byId.TryGetValue(slot.CopyId, out var copy);
                bool missing = !gone && cards.Get(copy!.Code) == null;
                bool raw = !gone && !missing && !copy!.IsSlab && !copy.AtDesk;
                bool twice = !gone && !missing && !raw && !seen.Add(slot.CopyId);
                if (!gone && !missing && !raw && !twice && i < Stands) continue;
                shelf[i] = null;
                changed = true;
                var name = NameOf(slot.Code);
                if ((gone || raw) && name != null) notes.Add($"{name} left the shelf.");
                if (gone && profile.Plates.Remove(slot.CopyId))
                {
                    plateNamed.Add(slot.CopyId);
                    if (name != null) notes.Add($"The plate for {name} went with it.");
                }
            }

            // Plates whose copy is gone and wasn't on a stand: named by a front-page slot's code if one held it, else silently.
            foreach (var id in profile.Plates.Keys.Where(id => !byId.ContainsKey(id)).ToList())
            {
                profile.Plates.Remove(id);
                changed = true;
                if (plateNamed.Contains(id)) continue;
                if (savedCodes.TryGetValue(id, out var code) && NameOf(code) is string name) notes.Add($"The plate for {name} went with it.");
            }
            return notes;
        }

        // ---- What's drawn ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The front page's 10 slots (0 = the hero). A slot you filled shows its copy (Raw, slab or at the desk); every other
        /// slot takes Odile's next pick: the most valuable copies in <see cref="AlbumIndex.Top"/> order, one per card, never
        /// a copy or a card already placed on the page, never a keepsake (Gus's has its own page; placing one by hand is fine). With too few cards the rest are empty sleeves (Copy null).
        /// </summary>
        public static IReadOnlyList<ShownCopy> Showcase(Profile profile, AlbumIndex index)
        {
            var byId = ById(profile);
            var result = new ShownCopy[Slots];
            var usedIds = new HashSet<int>();
            var usedCards = new HashSet<uint>();
            for (int i = 0; i < Slots; i++)
            {
                var slot = i < profile.Front.Length ? profile.Front[i] : null;
                if (slot != null && byId.TryGetValue(slot.CopyId, out var copy) && usedIds.Add(copy.Id))
                {
                    usedCards.Add(copy.Code);
                    result[i] = new ShownCopy { Slot = i, Copy = copy, AtDesk = copy.AtDesk };
                }
            }
            // Odile never picks a keepsake (it has its own page: Gus's); you may still place one by hand.
            using var picks = index.Top(int.MaxValue).Select(e => e.Face)
                .Where(c => !c.IsKeepsake && byId.TryGetValue(c.Id, out var live) && ReferenceEquals(live, c)).GetEnumerator();
            for (int i = 0; i < Slots; i++)
            {
                if (result[i] != null) continue;
                CardCopy? pick = null;
                while (picks.MoveNext())
                {
                    var c = picks.Current;
                    if (usedIds.Contains(c.Id) || usedCards.Contains(c.Code)) continue;
                    pick = c;
                    break;
                }
                if (pick != null)
                {
                    usedIds.Add(pick.Id);
                    usedCards.Add(pick.Code);
                }
                result[i] = new ShownCopy { Slot = i, Copy = pick, Pick = pick != null, AtDesk = pick?.AtDesk ?? false };
            }
            return result;
        }

        /// <summary>
        /// The 10 stands. A stand you filled shows its copy while it is a slab or at the desk; every other stand takes the
        /// best slab not on a stand (grade high to low, then value, then set number), never a keepsake (placed by hand, one shows).
        /// Copy null: no slab left (dust).
        /// </summary>
        public static IReadOnlyList<ShownCopy> StandsView(Profile profile, AlbumIndex index)
        {
            var byId = ById(profile);
            var result = new ShownCopy[Stands];
            var placed = new HashSet<int>();
            for (int i = 0; i < Stands; i++)
            {
                var copy = PlacedStand(profile, byId, i);
                if (copy != null && placed.Add(copy.Id)) result[i] = new ShownCopy { Slot = i, Copy = copy, AtDesk = copy.AtDesk };
            }
            using var picks = SlabsInOrder(profile, index).Where(c => !placed.Contains(c.Id)).GetEnumerator();
            for (int i = 0; i < Stands; i++)
            {
                if (result[i] != null) continue;
                var pick = picks.MoveNext() ? picks.Current : null;
                result[i] = new ShownCopy { Slot = i, Copy = pick, Pick = pick != null, AtDesk = pick?.AtDesk ?? false };
            }
            return result;
        }

        /// <summary>
        /// Stands drawn: max(5, min(10, slabs)) (UI doc 3.1). Slabs counts every slab you own but keepsakes, plus a copy you placed
        /// on a stand that is at the desk or a keepsake; a stand you placed past that count is still drawn (so a placed copy never hides).
        /// </summary>
        public static int StandsDrawn(Profile profile)
        {
            var byId = ById(profile);
            int slabs = profile.Collection.All.Count(c => c.IsSlab && !c.IsKeepsake), furthest = 0;
            var seen = new HashSet<int>();
            for (int i = 0; i < Stands; i++)
            {
                var copy = PlacedStand(profile, byId, i);
                if (copy == null || !seen.Add(copy.Id)) continue;
                if (!copy.IsSlab || copy.IsKeepsake) slabs++;
                furthest = i + 1;
            }
            return Math.Max(MinStandsDrawn, Math.Min(Stands, Math.Max(slabs, furthest)));
        }

        /// <summary>The slab case: every slab not on a stand (placed or picked) and not a keepsake, grade high to low, then value, then set number.</summary>
        public static IReadOnlyList<CardCopy> Case(Profile profile, AlbumIndex index)
        {
            var onStands = new HashSet<int>(StandsView(profile, index).Where(s => s.Copy != null).Select(s => s.Copy!.Id));
            return SlabsInOrder(profile, index).Where(c => !onStands.Contains(c.Id)).ToList();
        }

        // ---- Placing ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Puts a copy (Raw, slab or at the desk) in a front-page slot, replacing what was there. A copy already in another
        /// slot swaps with this slot's. Null on success, else the refusal.
        /// </summary>
        public static string? PlaceFront(Profile profile, int slot, CardCopy copy) => Place(profile.Front, Slots, profile, slot, copy);

        /// <summary>
        /// Puts a slab (or a copy at the Grading Desk) on a stand, replacing what was there; a copy already on another stand
        /// swaps with this stand's. Its plate, if it has one, goes with it. Null on success, else the refusal
        /// ("Only slabs go on a stand.").
        /// </summary>
        public static string? PlaceStand(Profile profile, int stand, CardCopy copy)
        {
            if (copy != null && !copy.IsSlab && !copy.AtDesk && stand >= 0 && stand < Stands) return RefuseNotSlab;
            return Place(profile.Shelf, Stands, profile, stand, copy!);
        }

        public static void TakeOffFront(Profile profile, int slot)
        {
            if (slot >= 0 && slot < profile.Front.Length) profile.Front[slot] = null;
        }

        public static void TakeOffStand(Profile profile, int stand)
        {
            if (stand >= 0 && stand < profile.Shelf.Length) profile.Shelf[stand] = null;
        }

        /// <summary>Swaps two front-page slots (an unfilled one included: Odile's pick fills where the copy left). Make hero = SwapFront(p, slot, 0).</summary>
        public static void SwapFront(Profile profile, int a, int b) => Swap(profile.Front, Slots, a, b);

        public static void SwapStand(Profile profile, int a, int b) => Swap(profile.Shelf, Stands, a, b);

        private static string? Place(ShownSlot?[] slots, int count, Profile profile, int at, CardCopy copy)
        {
            if (at < 0 || at >= Math.Min(count, slots.Length)) return RefuseNoSlot;
            if (copy == null || !profile.Collection.CopiesOf(copy.Code).Contains(copy)) return RefuseNoCopy;
            for (int i = 0; i < slots.Length; i++)
            {
                if (i == at || slots[i] == null || slots[i]!.CopyId != copy.Id) continue;
                slots[i] = slots[at];   // the copy moves here; what was here goes where it was
                slots[at] = null;
            }
            if (slots[at] != null && slots[at]!.CopyId == copy.Id && slots[at]!.Code == copy.Code) return null;
            slots[at] = new ShownSlot { CopyId = copy.Id, Code = copy.Code };
            return null;
        }

        private static void Swap(ShownSlot?[] slots, int count, int a, int b)
        {
            int n = Math.Min(count, slots.Length);
            if (a < 0 || b < 0 || a >= n || b >= n || a == b) return;
            (slots[a], slots[b]) = (slots[b], slots[a]);
        }

        // ---- Plates ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// Sets a copy's plate (free, instant; dated today), or removes it (<paramref name="kind"/> null: "No plate"). A copy
        /// you don't own gets none. Choosing again replaces the text and the date.
        /// </summary>
        public static void SetPlate(Profile profile, int copyId, PlateKind? kind, DateTime today)
        {
            if (kind == null)
            {
                profile.Plates.Remove(copyId);
                return;
            }
            if (!ById(profile).ContainsKey(copyId)) return;
            profile.Plates[copyId] = new Plate { Kind = kind.Value, Date = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        }

        /// <summary>
        /// A copy's plate in the panel's words, after "Plate: ": "{card}", "{card} · Grade 9 · Mint", "{card} · MRD-EN069 ·
        /// 2002" or "{card} · Placed November 2026" (the panel keeps the full month). "" when the copy has no plate.
        /// </summary>
        public static string PlateText(Profile profile, CardCopy copy, string cardName)
        {
            if (copy == null || !profile.Plates.TryGetValue(copy.Id, out var plate)) return "";
            var line = LineFor(plate.Kind, copy, plate.Date, shortMonth: false);
            return line.Length == 0 ? cardName : cardName + " · " + line;
        }

        /// <summary>
        /// The second line on the brass plate itself (UI doc 3.3; the first is the card's name): "Grade 9 · Mint",
        /// "MRD-EN069 · 2002", "Placed Nov 2026" (the month cut to three letters to fit). "" for a Name plate, no plate, a
        /// Grade plate on a copy that isn't graded, or a Printing plate on a copy with no printing.
        /// </summary>
        public static string PlateLine(Profile profile, CardCopy copy) =>
            copy != null && profile.Plates.TryGetValue(copy.Id, out var plate) ? LineFor(plate.Kind, copy, plate.Date, shortMonth: true) : "";

        /// <summary>The plate kinds the Choose plate menu offers a copy (UI doc 3.3): Printing only when the copy has one.</summary>
        public static IReadOnlyList<PlateKind> PlateKinds(CardCopy copy)
        {
            var kinds = new List<PlateKind> { PlateKind.Name, PlateKind.Grade };
            if (copy != null && !string.IsNullOrEmpty(copy.Set)) kinds.Add(PlateKind.Printing);
            kinds.Add(PlateKind.Date);
            return kinds;
        }

        /// <summary>
        /// A Choose plate menu row (UI doc 3.3): "{card}", "{card} · Grade 9 · Mint", "{card} · MRD-EN069 · 2002",
        /// "{card} · Placed November 2026" (dated <paramref name="today"/>), or "No plate" for null.
        /// </summary>
        public static string PlateMenuText(PlateKind? kind, CardCopy copy, string cardName, DateTime today)
        {
            if (kind == null) return "No plate";
            var line = LineFor(kind.Value, copy, today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), shortMonth: false);
            return line.Length == 0 ? cardName : cardName + " · " + line;
        }

        private static string LineFor(PlateKind kind, CardCopy copy, string date, bool shortMonth)
        {
            switch (kind)
            {
                case PlateKind.Grade:
                    int g = copy.IsSlab ? copy.Slab : copy.Floor;
                    return g > 0 ? $"Grade {g} · {Grades.Word(g)}" : "";
                case PlateKind.Printing:
                    if (string.IsNullOrEmpty(copy.Set)) return "";
                    var year = copy.Printed != null && copy.Printed.Length >= 4 ? copy.Printed.Substring(0, 4) : "";
                    return year.Length > 0 ? $"{copy.Set} · {year}" : copy.Set;
                case PlateKind.Date:
                    if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return "";
                    return "Placed " + d.ToString(shortMonth ? "MMM yyyy" : "MMMM yyyy", CultureInfo.InvariantCulture);
                default:
                    return "";
            }
        }

        // ---- Protection ------------------------------------------------------------------------------------------------

        /// <summary>Placed on the front page or a stand (Odile's picks don't count). Sell spares, Orvel's table and the bond trade skip these.</summary>
        public static bool IsShown(Profile profile, int copyId) => OnFront(profile, copyId) || OnShelf(profile, copyId);

        /// <summary>Every copy id placed on the front page or a stand.</summary>
        public static HashSet<int> ShownIds(Profile profile)
        {
            var ids = new HashSet<int>();
            foreach (var s in profile.Front) if (s != null) ids.Add(s.CopyId);
            foreach (var s in profile.Shelf) if (s != null) ids.Add(s.CopyId);
            return ids;
        }

        /// <summary>
        /// The sale confirm's extra line for one copy (LINES `sell.on-front`, `sell.on-shelf`, `sell.on-shelf-plate`; UI's
        /// "front page and the shelf" for both), or null when it isn't shown. The sale still goes ahead.
        /// </summary>
        public static string? ShownWarning(Profile profile, int copyId)
        {
            bool front = OnFront(profile, copyId), shelf = OnShelf(profile, copyId);
            if (!front && !shelf) return null;
            bool plate = shelf && profile.Plates.ContainsKey(copyId);
            var where = front && shelf ? "on your front page and the shelf" : front ? "on your front page" : "on the shelf";
            return plate ? $"It's {where}, with a plate. The plate goes with it." : $"It's {where}.";
        }

        /// <summary>Orvel's refusal for a shown copy (null: not shown).</summary>
        public static string? OrvelRefusal(Profile profile, int copyId) =>
            OnFront(profile, copyId) ? OrvelOnFront : OnShelf(profile, copyId) ? OrvelOnShelf : null;

        public static bool OnFront(Profile profile, int copyId) => profile.Front.Any(s => s != null && s.CopyId == copyId);

        public static bool OnShelf(Profile profile, int copyId) => profile.Shelf.Any(s => s != null && s.CopyId == copyId);

        // ---- Helpers ---------------------------------------------------------------------------------------------------

        private static Dictionary<int, CardCopy> ById(Profile profile)
        {
            var byId = new Dictionary<int, CardCopy>();
            foreach (var c in profile.Collection.All) byId[c.Id] = c;
            return byId;
        }

        /// <summary>The copy you placed on a stand, while it can stand there (a slab, or at the desk); else null.</summary>
        private static CardCopy? PlacedStand(Profile profile, Dictionary<int, CardCopy> byId, int i)
        {
            var slot = i < profile.Shelf.Length ? profile.Shelf[i] : null;
            if (slot == null || !byId.TryGetValue(slot.CopyId, out var copy)) return null;
            return copy.IsSlab || copy.AtDesk ? copy : null;
        }

        /// <summary>Each copy's value and set-number place, from the index (worked out once per index).</summary>
        private sealed class Ranks
        {
            public readonly Dictionary<int, int> Value = new Dictionary<int, int>();
            public readonly Dictionary<int, int> SetOrder = new Dictionary<int, int>();
        }

        private static readonly ConditionalWeakTable<AlbumIndex, Ranks> RanksByIndex = new ConditionalWeakTable<AlbumIndex, Ranks>();

        private static Ranks RanksOf(AlbumIndex index) => RanksByIndex.GetValue(index, i =>
        {
            var r = new Ranks();
            foreach (var e in i.Top(int.MaxValue)) r.Value[e.Face.Id] = e.Value;
            int n = 0;
            foreach (var e in i.Pockets(new AlbumQuery { EveryCopy = true, Sort = AlbumSort.SetNumber })) r.SetOrder[e.Face.Id] = n++;
            return r;
        });

        /// <summary>Your slabs but keepsakes (Odile's picks and the case leave them out), grade high to low, then value (high first), then set number, then copy id.</summary>
        private static IEnumerable<CardCopy> SlabsInOrder(Profile profile, AlbumIndex index)
        {
            var ranks = RanksOf(index);
            int Value(CardCopy c) => ranks.Value.TryGetValue(c.Id, out var v) ? v : profile.Collection.Value(c);
            int SetPlace(CardCopy c) => ranks.SetOrder.TryGetValue(c.Id, out var s) ? s : int.MaxValue;
            return profile.Collection.All.Where(c => c.IsSlab && !c.IsKeepsake)
                .OrderByDescending(c => c.Slab).ThenByDescending(Value).ThenBy(SetPlace).ThenBy(c => c.Id).ToList();
        }
    }
}

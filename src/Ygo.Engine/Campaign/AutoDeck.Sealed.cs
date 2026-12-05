using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ygo.Engine.AI;
using Ygo.Engine.DeckBuilding;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// The sealed builder (Gus's Time Capsule, JAK-54 T1: docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 3.1, CAPSULE-LEVEL section 7)
    /// and the buildable gate (CAPSULE-LEVEL section 2). <see cref="Build"/> is not changed by this file.
    /// </summary>
    public static partial class AutoDeck
    {
        /// <summary>Written into a vault's "made:" line; bump it when the builder's output can change.</summary>
        public const string SealedVersion = "sealed-1";

        public sealed class SealedOptions
        {
            public int? MonsterTarget;      // null: TargetMonsters (18). The best-of-K study passes 14 / 16 / 20 / 22.
            public bool SoftCeiling;        // the 24-monster ceiling: tested, not shipped (capsule spec section 3)
        }

        private const int SealedNoTributeFloor = 12, SealedCeiling = 24, SealedCeilingSpells = 16;
        private const int SealedTuners = 2, SealedXyzMaterials = 5, SealedLinkMonsters = 16;
        private const int GateMonsters = 16, GateLowMonsters = 13, GatePlayable = 40, GatePlayableValue = 10;

        private static readonly Regex QuotedName = new Regex("\"([^\"]+)\"");
        // "Fusion Summon 1 Fusion Monster" (any) or "Fusion Summon 1 "<archetype>" Fusion Monster" (names containing it).
        private static readonly Regex FusionSpellText = new Regex("Fusion Summon (?:1|one) (?:\"([^\"]+)\" )?Fusion Monster");

        /// <summary>
        /// A deck from a sealed pile (Banlist.None, no release filter): Main exactly MainSize when the pile allows; the Extra
        /// Deck only what the Main can summon; Fusion spells only with a legal target; Rituals only in summonable pairs; no
        /// tribute monster below 12 no-tribute monsters. No randomness: the same pile gives the same deck, ties by card id.
        /// Rules 3 and 4 (and the 5 / 2 tribute caps) can leave the Main under 40 even when the pile has 40 cards (a pile of
        /// mostly tribute monsters, or a lone Ritual Spell); the rules win, and the gate then rejects the pile ("main N").
        /// Copies are counted per card id as given: packs never hold alternate art (Camp/Packs.cs:121) and vault ids are base passcodes.
        /// </summary>
        /// <remarks>
        /// How the rules are ordered (kept simple so the result is deterministic):
        /// 1. From the pile alone: a Fusion spell is eligible when the pile holds a Fusion it can summon whose named materials
        ///    the pile also holds (enough copies); a Ritual monster is a pair candidate when the pile holds a Ritual Spell that
        ///    names it or that it names. A Ritual Spell never enters on its own: only as the second half of a pair.
        /// 2. The Main is filled greedily, as <c>Fill</c> does (Value + Synergy, +4 for a monster under the monster target,
        ///    only monsters once the target needs every slot left), over the pile's cards in card-id order with a strict
        ///    "better than" so ties go to the lower id. A pair takes two slots at once, valued at the monster's stats − 12 +
        ///    both cards' roles. A tribute monster waits for 12 no-tribute monsters, with the 5 / 2 caps. Ritual monsters are
        ///    not tribute monsters here (their spell summons them).
        /// 3. The Extra Deck is chosen from the final Main (rule 1 of section 7), best first, up to 15.
        /// 4. A Fusion spell in the Main that can summon nothing in that Extra is barred and the whole build is redone (step
        ///    2 and 3) without it; the barred set only grows, so this ends. Copies: min(pile count, 3).
        /// "Named" means a quoted card name in the card's text: a Fusion's material line (its first line), a Ritual Spell's
        /// text for its monster or the monster's text for its spell (spec 3.1, "Fixed at T1").
        /// </remarks>
        public static Result BuildSealed(Collection pile, ICardDataProvider cards, string name = "capsule deck", SealedOptions? options = null)
        {
            options ??= new SealedOptions();
            int target = options.MonsterTarget ?? TargetMonsters;

            // The pile: card id -> copies the deck may play (at most 3), in id order (never the order the cards were added).
            var have = new SortedDictionary<uint, int>();
            var info = new Dictionary<uint, CardInfo>();
            foreach (var code in pile.Codes)
            {
                var c = cards.Get(code);
                if (c == null || (c.Type & CardType.Token) != 0) continue;
                int n = Math.Min(pile.Count(code), Collection.DeckCopies);
                if (n <= 0) continue;
                have[code] = n;
                info[code] = c;
            }
            var all = have.Keys.Select(k => info[k]).ToList();
            var mainCards = all.Where(c => !c.IsExtraDeckMonster).ToList();
            var extraCards = all.Where(c => c.IsExtraDeckMonster).ToList();
            var pileCounts = mainCards.ToDictionary(c => c.Code, c => have[c.Code]);
            var byName = NameIndex(mainCards);

            // Step 1: what may enter at all, from the pile.
            var fusionSpells = mainCards.Where(IsFusionSpell).ToList();
            var eligibleFusionSpells = new HashSet<uint>(fusionSpells
                .Where(s => extraCards.Any(f => (f.Type & CardType.Fusion) != 0 && CanFusionSummon(s, f) && MaterialsIn(f, byName, pileCounts)))
                .Select(s => s.Code));
            var ritualSpells = mainCards.Where(IsRitualSpell).ToList();
            var pairs = new Dictionary<uint, List<CardInfo>>();
            foreach (var m in mainCards.Where(IsRitualMonster))
            {
                var partners = ritualSpells.Where(s => RitualPair(s, m)).OrderByDescending(Value).ThenBy(s => s.Code).ToList();
                if (partners.Count > 0) pairs[m.Code] = partners;
            }
            int spellsWithRole = mainCards.Where(c => (c.Type & CardType.Monster) == 0 && Value(c) > 8).Sum(c => have[c.Code]);
            int ceiling = options.SoftCeiling && spellsWithRole >= SealedCeilingSpells ? SealedCeiling : int.MaxValue;

            var barred = new HashSet<uint>();
            Deck deck;
            while (true)
            {
                deck = new Deck { Name = name, Campaign = true };
                FillSealed(deck, mainCards, have, cards, target, ceiling, eligibleFusionSpells, barred, pairs);
                ExtraSealed(deck, extraCards, have, cards);
                var dead = deck.Main.Distinct().Select(c => info[c])
                    .Where(c => IsFusionSpell(c) && !deck.Extra.Any(e => CanFusionSummon(c, info[e]))).Select(c => c.Code).ToList();
                if (dead.Count == 0) break;
                barred.UnionWith(dead);
            }

            var result = new Result { Deck = deck };
            int monsters = deck.Main.Count(c => (cards.Get(c)?.Type & CardType.Monster) != 0);
            result.Changes.Add($"Built {deck.Main.Count} cards ({monsters} monsters, {deck.Main.Count - monsters} spells and traps) and an Extra Deck of {deck.Extra.Count}");
            return result;
        }

        /// <summary>Step 2 of <see cref="BuildSealed"/>: the greedy Main Deck fill with pairs, the tribute floor and the ceiling.</summary>
        private static void FillSealed(Deck deck, List<CardInfo> mainCards, SortedDictionary<uint, int> have, ICardDataProvider cards, int target, int ceiling,
            HashSet<uint> eligibleFusionSpells, HashSet<uint> barred, Dictionary<uint, List<CardInfo>> pairs)
        {
            var used = new Dictionary<uint, int>();
            int Used(uint code) => used.TryGetValue(code, out var u) ? u : 0;
            // Candidates in id order: singles (no Ritual card, no barred or target-less Fusion spell) and pairs (keyed by their monster).
            var candidates = mainCards.Where(c => !barred.Contains(c.Code) && !IsRitualSpell(c)
                                                  && (!IsRitualMonster(c) || pairs.ContainsKey(c.Code))
                                                  && (!IsFusionSpell(c) || eligibleFusionSpells.Contains(c.Code))).ToList();
            int monsters = 0, noTribute = 0, tributes = 0, big = 0;
            void Count(CardInfo c)
            {
                if ((c.Type & CardType.Monster) == 0) return;
                monsters++;
                if (SealedTribute(c)) { tributes++; if (c.Level >= 7) big++; }
                else if (!IsRitualMonster(c)) noTribute++;
            }
            while (deck.Main.Count < MainSize)
            {
                int slotsLeft = MainSize - deck.Main.Count;
                CardInfo? best = null, bestSpell = null;
                double bestScore = double.MinValue;
                // Monsters only while the target needs every slot left; when no monster may enter (none left, or the tribute
                // floor holds them), the best of anything instead, so a monster shortage alone never cuts the Main short.
                // Rules 3 and 4 and the tribute caps still can: then the Main stays under 40 and the gate rejects the pile.
                for (int relax = 0; relax < 2 && best == null; relax++)
                foreach (var c in candidates)
                {
                    bool needMonsters = relax == 0 && target - monsters >= slotsLeft;
                    if (Used(c.Code) >= have[c.Code]) continue;
                    bool monster = (c.Type & CardType.Monster) != 0;
                    if (needMonsters && !monster) continue;
                    if (monster && monsters >= ceiling) continue;
                    double score;
                    CardInfo? spell = null;
                    if (IsRitualMonster(c))
                    {
                        if (needMonsters || slotsLeft < 2) continue;
                        spell = pairs[c.Code].FirstOrDefault(s => Used(s.Code) < have[s.Code]);
                        if (spell == null) continue;
                        // The pair: the monster's stats - 12 + both cards' roles (Value gives a Ritual monster role / 2, a spell 8 + role).
                        score = Math.Max(c.Attack, c.Defense * 0.7) / 100.0 - 12 + 2 * Value(c) + (Value(spell) - 8);
                    }
                    else
                    {
                        if (SealedTribute(c) && (noTribute < SealedNoTributeFloor || tributes >= MaxTributeMonsters || (c.Level >= 7 && big >= MaxBigMonsters))) continue;
                        score = Value(c);
                        // A Fusion spell with a legal target scores as a Search card.
                        if (IsFusionSpell(c) && !CardTraits.Of(c).Has(Trait.Search)) score += 9;
                    }
                    score += Synergy(c, deck, cards);
                    if (monster && monsters < target) score += 4;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                        bestSpell = spell;
                    }
                } // foreach candidate, inside the relax loop
                if (best == null) break; // the pile runs out
                deck.Main.Add(best.Code);
                used[best.Code] = Used(best.Code) + 1;
                Count(best);
                if (bestSpell != null)
                {
                    deck.Main.Add(bestSpell.Code);
                    used[bestSpell.Code] = Used(bestSpell.Code) + 1;
                }
            }
        }

        /// <summary>Step 3 of <see cref="BuildSealed"/>: the Extra Deck, only what the Main can summon, best first, at most 15.</summary>
        private static void ExtraSealed(Deck deck, List<CardInfo> extraCards, SortedDictionary<uint, int> have, ICardDataProvider cards)
        {
            var main = deck.Main.Select(cards.Get).Where(c => c != null).Select(c => c!).ToList();
            var counts = main.GroupBy(c => c.Code).ToDictionary(g => g.Key, g => g.Count());
            var byName = NameIndex(main.GroupBy(c => c.Code).Select(g => g.First()));
            var spells = main.Where(IsFusionSpell).ToList();
            int monsters = main.Count(c => (c.Type & CardType.Monster) != 0);
            int tuners = main.Count(c => (c.Type & CardType.Monster) != 0 && (c.Type & TypeTuner) != 0);
            bool Summonable(CardInfo e)
            {
                if ((e.Type & CardType.Link) != 0) return monsters >= SealedLinkMonsters;
                if ((e.Type & CardType.Xyz) != 0) return main.Count(c => NoTributeMonster(c) && c.Level == e.Level) >= SealedXyzMaterials;
                if ((e.Type & CardType.Synchro) != 0) return tuners >= SealedTuners;
                if ((e.Type & CardType.Fusion) != 0) return spells.Any(s => CanFusionSummon(s, e)) && MaterialsIn(e, byName, counts);
                return false;
            }
            var order = extraCards.Where(Summonable).Select(e => (e, score: Value(e) + Synergy(e, deck, cards)))
                .OrderByDescending(x => x.score).ThenBy(x => x.e.Code).Select(x => x.e).ToList();
            foreach (var e in order)
                for (int i = 0; i < have[e.Code] && deck.Extra.Count < DeckRules.ExtraMax; i++)
                    deck.Extra.Add(e.Code);
        }

        /// <summary>The buildable gate (Level pass section 2) for a pile and its sealed build.</summary>
        public static SealedGate Gate(IReadOnlyCollection<uint> pileCards, Deck sealedBuild, ICardDataProvider cards)
        {
            var gate = new SealedGate();
            var main = sealedBuild.Main.Select(cards.Get).Where(c => c != null).Select(c => c!).ToList();
            gate.Main = sealedBuild.Main.Count;
            gate.Monsters = main.Count(c => (c.Type & CardType.Monster) != 0);
            gate.LowMonsters = main.Count(c => MainMonster(c) && !IsRitualMonster(c) && c.Level >= 1 && c.Level <= 4);
            foreach (var group in pileCards.GroupBy(c => c))
            {
                var c = cards.Get(group.Key);
                if (c == null || c.IsExtraDeckMonster || IsRitualMonster(c) || (c.Type & CardType.Token) != 0 || Value(c) < GatePlayableValue) continue;
                gate.Playable += Math.Min(Collection.DeckCopies, group.Count());
            }
            gate.DeadRituals = DeadRituals(main);
            // Rule 1's "from the pool": every Main and Extra copy must be a pile copy (counted per card id as given).
            var held = pileCards.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
            gate.Outside = sealedBuild.Main.Concat(sealedBuild.Extra).GroupBy(c => c)
                .Sum(g => Math.Max(0, g.Count() - (held.TryGetValue(g.Key, out var h) ? h : 0)));
            if (gate.Main != MainSize) gate.Fails.Add($"main {gate.Main}");
            if (gate.Outside > 0) gate.Fails.Add($"outside {gate.Outside}");
            if (gate.Monsters < GateMonsters) gate.Fails.Add($"monsters {gate.Monsters}");
            if (gate.LowMonsters < GateLowMonsters) gate.Fails.Add($"low monsters {gate.LowMonsters}");
            if (gate.Playable < GatePlayable) gate.Fails.Add($"playable {gate.Playable}");
            if (gate.DeadRituals > 0) gate.Fails.Add($"dead ritual {gate.DeadRituals}");
            gate.Ok = gate.Fails.Count == 0;
            return gate;
        }

        /// <summary>Ritual cards in a Main Deck with no partner in it (a Ritual Spell naming no Ritual monster there, or the reverse), copies counted.</summary>
        private static int DeadRituals(List<CardInfo> main)
        {
            var spells = main.Where(IsRitualSpell).ToList();
            var monsters = main.Where(IsRitualMonster).ToList();
            return spells.Count(s => !monsters.Any(m => RitualPair(s, m))) + monsters.Count(m => !spells.Any(s => RitualPair(s, m)));
        }

        private static bool MainMonster(CardInfo c) => (c.Type & CardType.Monster) != 0 && !c.IsExtraDeckMonster && (c.Type & CardType.Token) == 0;
        private static bool IsRitualMonster(CardInfo c) => (c.Type & CardType.Monster) != 0 && (c.Type & CardType.Ritual) != 0;
        private static bool IsRitualSpell(CardInfo c) => (c.Type & CardType.Spell) != 0 && (c.Type & CardType.Ritual) != 0;
        /// <summary>A tribute monster for the sealed curve: <see cref="IsTribute"/>, but not a Ritual monster (its spell summons it).</summary>
        private static bool SealedTribute(CardInfo c) => IsTribute(c) && !IsRitualMonster(c);
        private static bool NoTributeMonster(CardInfo c) => MainMonster(c) && !IsRitualMonster(c) && !IsTribute(c);

        /// <summary>A Spell that Fusion Summons ("Fusion Summon 1 [archetype] Fusion Monster"), not a Ritual Spell.</summary>
        private static bool IsFusionSpell(CardInfo c) =>
            (c.Type & CardType.Spell) != 0 && (c.Type & CardType.Ritual) == 0 && FusionSpellText.IsMatch(c.Text ?? "");

        /// <summary>Whether a Fusion spell's text allows this Fusion: any Fusion, or one whose name contains the quoted archetype.</summary>
        private static bool CanFusionSummon(CardInfo spell, CardInfo fusion)
        {
            if ((fusion.Type & CardType.Fusion) == 0 || !IsFusionSpell(spell)) return false;
            var m = FusionSpellText.Match(spell.Text ?? "");
            return !m.Groups[1].Success || fusion.Name.IndexOf(m.Groups[1].Value, StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// A Fusion's named materials: the quoted names on its material line (the first line of its text, or of its monster
        /// text for a Pendulum), one entry a mention ("X" + "X" is two). Empty: generic materials, never summonable here.
        /// </summary>
        private static List<string> FusionMaterials(CardInfo fusion)
        {
            var text = fusion.Text ?? "";
            const string MonsterEffect = "[ Monster Effect ]";
            int at = text.IndexOf(MonsterEffect, StringComparison.Ordinal);
            if (at >= 0) text = text.Substring(at + MonsterEffect.Length);
            var line = text.TrimStart().Split('\n')[0].TrimEnd('\r');
            return QuotedName.Matches(line).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
        }

        /// <summary>Whether every named material of a Fusion is among <paramref name="byName"/> with enough copies in <paramref name="counts"/>.</summary>
        private static bool MaterialsIn(CardInfo fusion, Dictionary<string, uint> byName, Dictionary<uint, int> counts)
        {
            var names = FusionMaterials(fusion);
            if (names.Count == 0) return false;
            foreach (var g in names.GroupBy(n => n))
                if (!byName.TryGetValue(g.Key, out var code) || !counts.TryGetValue(code, out var n) || n < g.Count()) return false;
            return true;
        }

        /// <summary>A Ritual Spell and a Ritual monster that go together: either names the other in quotes.</summary>
        private static bool RitualPair(CardInfo spell, CardInfo monster) =>
            IsRitualSpell(spell) && IsRitualMonster(monster) && monster.Name.Length > 0 && spell.Name.Length > 0
            && ((spell.Text ?? "").IndexOf("\"" + monster.Name + "\"", StringComparison.Ordinal) >= 0
                || (monster.Text ?? "").IndexOf("\"" + spell.Name + "\"", StringComparison.Ordinal) >= 0);

        /// <summary>Card name -> its lowest id, over Main Deck cards.</summary>
        private static Dictionary<string, uint> NameIndex(IEnumerable<CardInfo> list)
        {
            var map = new Dictionary<string, uint>(StringComparer.Ordinal);
            foreach (var c in list.OrderBy(c => c.Code))
                if (c.Name.Length > 0 && !map.ContainsKey(c.Name)) map[c.Name] = c.Code;
            return map;
        }
    }

    /// <summary>The buildable gate's verdict on one pile (CAPSULE-LEVEL section 2; CAPSULE-BUILD-SPEC 3.1).</summary>
    public sealed class SealedGate
    {
        public bool Ok;                          // all four rules hold
        public int Main, Monsters, LowMonsters, Playable, DeadRituals, Outside;  // Outside: deck copies the pile does not hold
        public List<string> Fails = new List<string>();   // "main 38", "outside 1", "monsters 15", "low monsters 11", "playable 37", "dead ritual 2"
    }
}

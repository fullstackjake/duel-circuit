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
        public const string SealedVersion = "sealed-2";

        public sealed class SealedOptions
        {
            public int? MonsterTarget;      // null: TargetMonsters (18). The best-of-K study passes 14 / 16 / 20 / 22.
            public bool SoftCeiling;        // the 24-monster ceiling: tested, not shipped (capsule spec section 3)
        }

        private const int SealedNoTributeFloor = 12, SealedCeiling = 24, SealedCeilingSpells = 16;
        // A Link also needs 16+ Main monsters; a Synchro is made from its one Tuner and at most 3 non-Tuners here.
        private const int SealedLinkMonsters = 16, SealedSynchroNonTuners = 3;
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
        /// 3. The Extra Deck is chosen from the final Main (rule 1 of section 7), best first, up to 15. A Fusion needs a Fusion
        ///    spell and its named materials; a Link 16+ Main monsters and its material line's monsters; an Xyz its line's
        ///    no-tribute monsters of the Level; a Synchro a no-tribute Tuner and non-Tuners whose Levels sum to its own
        ///    (sealed-2: the material-line reader below; a line it can't read keeps the card out).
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
            var mainMonsters = main.Where(MainMonster).ToList();   // copies, in deck order
            bool Summonable(CardInfo e)
            {
                // Link, Xyz, Synchro: read from the material line; a line the reader doesn't understand stays out.
                if ((e.Type & CardType.Link) != 0) return monsters >= SealedLinkMonsters && LinkMaterialsIn(e, mainMonsters);
                if ((e.Type & CardType.Xyz) != 0) return XyzMaterialsIn(e, mainMonsters);
                if ((e.Type & CardType.Synchro) != 0) return SynchroMaterialsIn(e, mainMonsters);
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
        private static List<string> FusionMaterials(CardInfo fusion) =>
            QuotedName.Matches(MaterialLine(fusion)).Cast<Match>().Select(m => m.Groups[1].Value).ToList();

        /// <summary>An Extra Deck monster's material line: the first line of its text, or of its monster text for a Pendulum.</summary>
        private static string MaterialLine(CardInfo card)
        {
            var text = card.Text ?? "";
            const string MonsterEffect = "[ Monster Effect ]";
            int at = text.IndexOf(MonsterEffect, StringComparison.Ordinal);
            if (at >= 0) text = text.Substring(at + MonsterEffect.Length);
            return text.TrimStart().Split('\n')[0].TrimEnd('\r');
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

        // ---- The material-line reader (sealed-2): Link, Xyz and Synchro materials --------------------------------------------
        // The card data has no material lists, so a Link's, Xyz's or Synchro's materials are read from its material line, as a
        // Fusion's named materials are (spec 3.1, "Fixed at T1"). The reader is small and conservative: any word or phrasing it
        // does not know makes the line unprovable (null) and the card stays out of the Extra Deck.
        //
        // A line is groups joined by " + " (a Synchro's Tuner and non-Tuners; Link and Xyz have one), each "<count> <words>
        // <noun>": count "N", "N+" or "N or more"; words: a quoted archetype or card name (a Main monster's name contains it as
        // whole words), an Attribute (EARTH...), monster Types ("Warrior", "Winged Beast-Type", "Beast, Beast-Warrior, and/or
        // Winged Beast"), "Level N" / "Level N or lower" / "Level N or higher", Effect, Normal, non-Effect, Tuner, non-Tuner,
        // non-Link (true of every Main monster); noun: monster(s), Monster(s), Tuner(s), non-Tuner(s). After the group:
        // ", including a/an <group>", " with different names / Types / Attributes", " with the same Type / Attribute / Type and
        // Attribute", ", except Tokens" (Main monsters never are). Everything else is refused: materials Special Summoned from
        // the Extra Deck, Link / Synchro / Xyz Monsters as material, a Synchro's named Tuner with no count, other "except" clauses.
        // A summoning condition written after the line ("Cannot be Link Summoned unless ...", "all materials must be ...") also
        // makes the card unprovable (<see cref="HasSummonCondition"/>).
        // Archetypes are matched by name only (whole words), never by set code (the archetype names live in the scripts'
        // Lua file, which BuildSealed doesn't get): that only loses cards, never lets a wrong one in. It misses, for example,
        // "lswarm" (Evilswarm / Steelswarm monsters) and "tellarknight" (Satellarknight monsters), whose quoted name sits
        // inside a longer word.

        /// <summary>One group of a material line ("2+ Level 4 WATER monsters", "1 Tuner", "1+ non-Tuner monsters").</summary>
        private sealed class MaterialGroup
        {
            public int Min, Max = int.MaxValue;   // Max: int.MaxValue for "N+" / "N or more"
            public string? Named;                 // a quoted archetype or card name
            public uint Attribute;                // 0: any
            public ulong Races;                   // 0: any; else any of these
            public uint Level;                    // 0: any
            public int LevelCompare;              // -1 "or lower", 0 exactly, +1 "or higher"
            public bool? Effect, Normal, Tuner;   // null: either
        }

        /// <summary>A material line read: its groups and what the line adds after them.</summary>
        private sealed class MaterialNeeds
        {
            public List<MaterialGroup> Groups = new List<MaterialGroup>();
            public MaterialGroup? Including;      // ", including a ...": one of the fitting monsters is also this
            public string? Different, Same;       // "names", "Types", "Attributes" / "Type", "Attribute", "Type and Attribute"
        }

        private static readonly Regex GroupCount = new Regex("^([0-9]{1,2})(\\+| or more)? ");
        private static readonly Regex LevelWords = new Regex("^Level ([0-9]{1,2})(?: or (lower|higher))?");
        private static readonly Regex WithWords = new Regex(" with (different|the same) (names|Types|Attributes|Type and Attribute|Type|Attribute)$");
        private static readonly string[] RaceSeparators = { ", and/or ", " and/or ", ", or ", " or ", ", " };
        private static readonly (ulong bit, string name)[] RaceNames =
            Ygo.Engine.Interactive.DuelText.Races.OrderByDescending(r => r.name.Length).ThenBy(r => r.name, StringComparer.Ordinal).ToArray();

        /// <summary>Reads a material line; null when any part of it is not understood (the card is then unprovable).</summary>
        private static MaterialNeeds? ReadMaterialLine(string line)
        {
            line = line.Trim();
            var needs = new MaterialNeeds();
            const string ExceptTokens = ", except Tokens", Including = ", including ";
            if (line.EndsWith(ExceptTokens, StringComparison.Ordinal)) line = line.Substring(0, line.Length - ExceptTokens.Length);
            int at = line.IndexOf(Including, StringComparison.Ordinal);
            if (at >= 0)
            {
                var part = line.Substring(at + Including.Length);
                line = line.Substring(0, at);
                if (part.StartsWith("a ", StringComparison.Ordinal)) part = part.Substring(2);
                else if (part.StartsWith("an ", StringComparison.Ordinal)) part = part.Substring(3);
                else return null;
                needs.Including = ReadGroup("1 " + part);
                if (needs.Including == null) return null;
            }
            var with = WithWords.Match(line);
            if (with.Success)
            {
                string what = with.Groups[2].Value;
                if (with.Groups[1].Value == "different")
                {
                    if (what != "names" && what != "Types" && what != "Attributes") return null;
                    needs.Different = what;
                }
                else
                {
                    if (what != "Type" && what != "Attribute" && what != "Type and Attribute") return null;
                    needs.Same = what;
                }
                line = line.Substring(0, with.Index);
            }
            foreach (var part in line.Split(new[] { " + " }, StringSplitOptions.None))
            {
                var g = ReadGroup(part);
                if (g == null) return null;
                needs.Groups.Add(g);
            }
            return needs;
        }

        /// <summary>A card's material line read, or null when it can't be read or the rest of its text adds a summoning condition.</summary>
        private static MaterialNeeds? ReadNeeds(CardInfo card) => HasSummonCondition(card) ? null : ReadMaterialLine(MaterialLine(card));

        // Summoning conditions after the material line (ordinal, as printed). "Must [first] be Link / Synchro / Xyz Summoned" alone
        // adds none (the builder summons it that way), nor do the endings in MustBeSummonedEndings; any other ending is a
        // condition, and so is "Must first be" anything else.
        private static readonly string[] SummonConditions =
        {
            "Cannot be Link Summoned unless", "Cannot be Synchro Summoned unless", "Cannot be Xyz Summoned unless",
            "Cannot be Special Summoned unless", "Cannot be Special Summoned from the Extra Deck unless", "Must be Special Summoned",
            "materials must", "material must",
        };
        private static readonly Regex MustBeSummoned = new Regex("Must (?:first )?be (?:Link|Synchro|Xyz) Summoned([^.\n]*)");
        private static readonly Regex MustFirstBeOther = new Regex("Must first be (?!(?:Link|Synchro|Xyz) Summoned)");
        private static readonly string[] MustBeSummonedEndings =
            { "", ", and cannot be Special Summoned by other ways", " and cannot be Special Summoned by other ways", " with the above materials" };

        /// <summary>Whether the text after a card's material line (its monster text for a Pendulum) adds a summoning condition.</summary>
        private static bool HasSummonCondition(CardInfo card)
        {
            var text = card.Text ?? "";
            const string MonsterEffect = "[ Monster Effect ]";
            int at = text.IndexOf(MonsterEffect, StringComparison.Ordinal);
            if (at >= 0) text = text.Substring(at + MonsterEffect.Length);
            text = text.TrimStart();
            int nl = text.IndexOf('\n');
            var rest = nl < 0 ? "" : text.Substring(nl + 1);
            if (SummonConditions.Any(c => rest.IndexOf(c, StringComparison.Ordinal) >= 0) || MustFirstBeOther.IsMatch(rest)) return true;
            return MustBeSummoned.Matches(rest).Cast<Match>().Any(m => !MustBeSummonedEndings.Contains(m.Groups[1].Value));
        }

        /// <summary>Reads one group ("2+ Level 4 WATER monsters"); null when a word is not understood.</summary>
        private static MaterialGroup? ReadGroup(string text)
        {
            var m = GroupCount.Match(text);
            if (!m.Success) return null;
            int n = int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (n < 1) return null;
            var g = new MaterialGroup { Min = n, Max = m.Groups[2].Success ? int.MaxValue : n };
            string rest = text.Substring(m.Length);
            int at = 0;
            bool noun = false, last = false;   // last: the word just read can end the group (a noun)
            // Whether s starts with the whole word w (followed by the end or a space).
            bool Word(string s, string w) => s.StartsWith(w, StringComparison.Ordinal) && (s.Length == w.Length || s[w.Length] == ' ');
            while (at < rest.Length)
            {
                if (noun) return null;   // words after the noun
                string s = rest.Substring(at);
                int used;
                last = false;
                if (s[0] == '"')
                {
                    int end = s.IndexOf('"', 1);
                    if (end < 2 || g.Named != null) return null;
                    g.Named = s.Substring(1, end - 1);
                    used = end + 1;
                }
                else if (LevelWords.Match(s) is var lm && lm.Success)
                {
                    if (g.Level != 0) return null;
                    g.Level = uint.Parse(lm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    g.LevelCompare = !lm.Groups[2].Success ? 0 : lm.Groups[2].Value == "lower" ? -1 : 1;
                    if (g.Level == 0) return null;
                    used = lm.Length;
                }
                else if (Word(s, "monsters") || Word(s, "monster") || Word(s, "Monsters") || Word(s, "Monster"))
                {
                    noun = true;
                    used = s.StartsWith("monsters", StringComparison.Ordinal) || s.StartsWith("Monsters", StringComparison.Ordinal) ? 8 : 7;
                }
                else if (Word(s, "non-Tuners") || Word(s, "non-Tuner"))
                {
                    if (g.Tuner == true) return null;
                    g.Tuner = false;
                    last = true;
                    used = Word(s, "non-Tuners") ? 10 : 9;
                }
                else if (Word(s, "Tuners") || Word(s, "Tuner"))
                {
                    if (g.Tuner == false) return null;
                    g.Tuner = true;
                    last = true;
                    used = Word(s, "Tuners") ? 6 : 5;
                }
                else if (Word(s, "non-Effect"))
                {
                    if (g.Effect == true) return null;
                    g.Effect = false;
                    used = 10;
                }
                else if (Word(s, "Effect"))
                {
                    if (g.Effect == false) return null;
                    g.Effect = true;
                    used = 6;
                }
                else if (Word(s, "Normal")) { g.Normal = true; used = 6; }
                else if (Word(s, "non-Link")) used = 8;   // every Main monster is a non-Link monster
                else if (Ygo.Engine.Interactive.DuelText.Attributes.FirstOrDefault(a => Word(s, a.name)) is var attr && attr.name != null)
                {
                    if (g.Attribute != 0) return null;
                    g.Attribute = attr.bit;
                    used = attr.name.Length;
                }
                else
                {
                    // Monster Types: one, or a list ("Beast, Beast-Warrior, and/or Winged Beast"); "-Type" after a name is allowed.
                    int took = ReadRace(s, out var bit);
                    if (took == 0 || g.Races != 0) return null;
                    g.Races = bit;
                    used = took;
                    while (true)
                    {
                        string? sep = RaceSeparators.FirstOrDefault(x => s.Substring(used).StartsWith(x, StringComparison.Ordinal) && ReadRace(s.Substring(used + x.Length), out _) > 0);
                        if (sep == null) break;
                        used += sep.Length;
                        used += ReadRace(s.Substring(used), out bit);
                        g.Races |= bit;
                    }
                }
                at += used;
                if (at < rest.Length)
                {
                    if (rest[at] != ' ') return null;
                    at++;
                    if (at == rest.Length) return null;   // a trailing space
                }
            }
            return noun || last ? g : null;
        }

        /// <summary>A monster Type at the start of <paramref name="s"/> (a whole word, "-Type" allowed after it): the characters it takes, 0 if none.</summary>
        private static int ReadRace(string s, out ulong bit)
        {
            foreach (var (b, name) in RaceNames)
            {
                if (!s.StartsWith(name, StringComparison.Ordinal)) continue;
                int n = name.Length;
                if (s.Length >= n + 5 && string.CompareOrdinal(s, n, "-Type", 0, 5) == 0) n += 5;
                if (s.Length > n && s[n] != ' ' && s[n] != ',') continue;
                bit = b;
                return n;
            }
            bit = 0;
            return 0;
        }

        /// <summary>Whether a Main Deck monster fits a group's words.</summary>
        private static bool Fits(MaterialGroup g, CardInfo c)
        {
            if (g.Named != null && !NameHolds(c.Name, g.Named)) return false;
            if (g.Attribute != 0 && (c.Attribute & g.Attribute) == 0) return false;
            if (g.Races != 0 && (c.Race & g.Races) == 0) return false;
            if (g.Level != 0 && (g.LevelCompare == 0 ? c.Level != g.Level : g.LevelCompare < 0 ? c.Level > g.Level : c.Level < g.Level)) return false;
            if (g.Effect.HasValue && ((c.Type & CardType.Effect) != 0) != g.Effect.Value) return false;
            if (g.Normal == true && (c.Type & TypeNormal) == 0) return false;
            if (g.Tuner.HasValue && ((c.Type & TypeTuner) != 0) != g.Tuner.Value) return false;
            return true;
        }

        /// <summary>Whether a card name holds a quoted archetype or card name as whole words ("Codebreaker" in "Codebreaker Virus Swordsman").</summary>
        private static bool NameHolds(string name, string quoted)
        {
            for (int at = name.IndexOf(quoted, StringComparison.Ordinal); at >= 0; at = name.IndexOf(quoted, at + 1, StringComparison.Ordinal))
            {
                int end = at + quoted.Length;
                if ((at == 0 || !char.IsLetterOrDigit(name[at - 1])) && (end == name.Length || !char.IsLetterOrDigit(name[end]))) return true;
            }
            return false;
        }

        /// <summary>
        /// Whether <paramref name="list"/> (Main monsters, copies counted) holds a group's materials: at least its minimum of
        /// fitting monsters, one of them fitting the "including" part, and enough different / alike ones when the line says so.
        /// </summary>
        private static bool GroupHolds(MaterialNeeds needs, MaterialGroup g, List<CardInfo> list)
        {
            var fit = list.Where(c => Fits(g, c)).ToList();
            if (fit.Count < g.Min) return false;
            bool Included(CardInfo c) => needs.Including == null || Fits(needs.Including, c);
            string Key(string what, CardInfo c) =>
                what == "names" ? c.Name : what == "Types" || what == "Type" ? c.Race.ToString() : what == "Attributes" || what == "Attribute" ? c.Attribute.ToString()
                : c.Race + "/" + c.Attribute;
            // The "including" monster is one of the materials counted: one of the different ones, or one of the alike group.
            if (needs.Different != null)
                return fit.Where(Included).Any(x => 1 + fit.Select(c => Key(needs.Different, c)).Where(k => k != Key(needs.Different, x)).Distinct().Count() >= g.Min);
            if (needs.Same != null)
                return fit.GroupBy(c => Key(needs.Same, c)).Any(x => x.Count() >= g.Min && x.Any(Included));
            return fit.Any(Included);
        }

        /// <summary>A Link's materials: its one group held by the Main's monsters (any monster: a Link needs no Level).</summary>
        private static bool LinkMaterialsIn(CardInfo link, List<CardInfo> mainMonsters)
        {
            var needs = ReadNeeds(link);
            return needs != null && needs.Groups.Count == 1 && GroupHolds(needs, needs.Groups[0], mainMonsters);
        }

        /// <summary>An Xyz's materials: "N Level L ..." held by the Main's no-tribute monsters of that exact Level.</summary>
        private static bool XyzMaterialsIn(CardInfo xyz, List<CardInfo> mainMonsters)
        {
            var needs = ReadNeeds(xyz);
            if (needs == null || needs.Groups.Count != 1) return false;
            var g = needs.Groups[0];
            if (g.Level == 0 || g.LevelCompare != 0) return false;
            return GroupHolds(needs, g, mainMonsters.Where(NoTributeMonster).ToList());
        }

        /// <summary>
        /// A Synchro's materials: "1 [words] Tuner + N[+] [words] non-Tuner(s)": a fitting no-tribute Tuner in the Main and one
        /// to three fitting no-tribute non-Tuners (distinct copies, at least N) whose Levels add up with the Tuner's to the
        /// Synchro's Level.
        /// </summary>
        private static bool SynchroMaterialsIn(CardInfo synchro, List<CardInfo> mainMonsters)
        {
            var needs = ReadNeeds(synchro);
            if (needs == null || needs.Groups.Count != 2 || needs.Including != null || needs.Different != null || needs.Same != null) return false;
            var tuner = needs.Groups[0];
            var rest = needs.Groups[1];
            if (tuner.Tuner != true || tuner.Min != 1 || tuner.Max != 1 || rest.Tuner != false) return false;
            int lo = rest.Min, hi = Math.Min(rest.Max, SealedSynchroNonTuners);
            if (lo > hi) return false;
            var pool = mainMonsters.Where(NoTributeMonster).ToList();
            var left = new int[13];   // fitting non-Tuner copies by Level 1-12
            foreach (var c in pool)
                if (Fits(rest, c) && c.Level >= 1 && c.Level <= 12) left[c.Level]++;
            foreach (var t in pool.Where(c => Fits(tuner, c)).Select(c => (int)c.Level).Distinct().OrderBy(x => x))
                if (SumOf((int)synchro.Level - t, lo, hi, left, 1)) return true;
            return false;
        }

        /// <summary>Whether lo..hi copies from <paramref name="left"/> (copies by Level, Levels from <paramref name="from"/> up) sum to <paramref name="target"/>.</summary>
        private static bool SumOf(int target, int lo, int hi, int[] left, int from)
        {
            if (target == 0) return lo <= 0;
            if (target < 0 || hi <= 0) return false;
            for (int lv = from; lv < left.Length && lv <= target; lv++)
            {
                if (left[lv] == 0) continue;
                left[lv]--;
                bool ok = SumOf(target - lv, lo - 1, hi - 1, left, lv);
                left[lv]++;
                if (ok) return true;
            }
            return false;
        }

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

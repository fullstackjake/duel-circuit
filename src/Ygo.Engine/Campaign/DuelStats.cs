using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.DeckBuilding;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// What you played in one duel, for Gus's Scorebook (docs/dev/CAREER-SPEC-2026-12-01.md 3.2): the observer beside
    /// <see cref="DuelTally"/>. It only reads the core's messages (subscribe <see cref="Observe"/> to the runner after the tally and,
    /// in a tag duel, after the <see cref="TagSeat"/>s), so the duel stays deterministic. Every count is a public field, so a test
    /// can build one by hand.
    /// </summary>
    public sealed class DuelStats
    {
        private readonly ICardDataProvider? _cards;
        private readonly Func<bool>? _youActive;

        /// <summary>This duel's tally: bighit, turndmg, turnsummons, turns, first, taken and the finisher are read from it.</summary>
        public readonly DuelTally Tally;
        /// <summary>A tag duel (a <c>youActive</c> was given).</summary>
        public bool IsTag => _youActive != null;
        /// <summary>The profile <see cref="Accomplishments.AfterDuel"/> counted this duel on (a second count of it there is refused). Not saved.</summary>
        internal Profile? CountedOn;

        // Your plays (tag: while you are your team's active member).
        public int Monsters, EffectMonsters, NormalMonsters, Spells, Traps, MonsterEffects, Summons, SpecialSummons,
                   Tribute, Ritual, Fusion, Synchro, Xyz, Link, Links, Drawn, ExtraDraws, MostExtraDrawsInATurn,
                   Direct, Attacks, BattleKills, MostBattleKillsInATurn;
        /// <summary>Spells by kind: normal, quick, continuous, equip, field, ritual.</summary>
        public int[] SpellKinds = new int[6];
        /// <summary>Traps by kind: normal, continuous, counter.</summary>
        public int[] TrapKinds = new int[3];
        /// <summary>Plays this duel by base code (monsters, spells and traps played).</summary>
        public Dictionary<uint, int> Plays = new Dictionary<uint, int>();
        /// <summary>Your activations this duel by base code, from any place. Not in <see cref="Keys"/>, not saved.</summary>
        public Dictionary<uint, int> Used = new Dictionary<uint, int>();

        // The duel's (tag: the team's).
        public int Dealt, BattleDamage, EffectDamage, Paid, Gained, LowestLpDamage = 8000, BiggestGap, LongestChain;
        /// <summary>Tag duels: the opponent's last LP fell to damage while you were the active member.</summary>
        public bool YouFinished;
        /// <summary>Your real LP now; costs and "set your LP" included.</summary>
        public int EndLp = 8000;
        /// <summary>The Damage amount that took their LP to 0; 0 when none did.</summary>
        public int LastHit;
        /// <summary>Their LP just before that hit (<see cref="LastHit"/> less this is the overshoot); 0 when none did. Not a key, not saved.</summary>
        public int LpBeforeLastHit;
        /// <summary>That amount equalled their LP just before it.</summary>
        public bool ExactFinish;

        /// <summary>How many of Fusion, Synchro, Xyz and Link you summoned from the Extra Deck this duel.</summary>
        public int ExtraKinds => (Fusion > 0 ? 1 : 0) + (Synchro > 0 ? 1 : 0) + (Xyz > 0 ? 1 : 0) + (Link > 0 ? 1 : 0);

        /// <param name="tally">This duel's tally (hand-built in tests): bighit, turndmg, turnsummons, turns, first, taken and the
        /// finisher are read from it, so the results' chips and the Career agree.</param>
        /// <param name="cards">Card data, for card types and base codes (null: types unknown, codes as they come).</param>
        /// <param name="youActive">Tag duels: true while you are your team's active member; null in a one-on-one duel.</param>
        public DuelStats(DuelTally tally, ICardDataProvider? cards = null, Func<bool>? youActive = null)
        {
            Tally = tally;
            _cards = cards;
            _youActive = youActive;
        }

        /// <summary>Your seat (your team's in a tag duel).</summary>
        private int Seat => Tally.Seat;

        /// <summary>A card's base code (<see cref="Banlist.BaseCode"/>; as it is without card data).</summary>
        public uint Base(uint code) => code == 0 || _cards == null ? code : Banlist.BaseCode(code, _cards);

        /// <summary>Every per-duel key of 3.2 (scope P), the ones <c>need:</c> checks read.</summary>
        public static IReadOnlyList<string> Keys { get; } = new[]
        {
            "played", "monsters", "effectmon", "normalmon", "spells", "traps", "moneffects", "summons",
            "fusion", "synchro", "xyz", "link", "extra", "turnsummons", "extrakinds", "dealt", "battledmg", "burndmg", "bighit", "turndmg",
            "taken", "paid", "lowlp", "gap", "first", "second", "turns", "links", "chainlen", "drawn", "extradraws", "turnextradraws",
            "direct", "attacks", "battlekills", "turnkills", "finnormal", "finextra", "finbattle", "fineffect", "youfinished",
        };

        /// <summary>The per-duel keys only secrets read ("endlp", "lasthit", "exact"), kept out of <see cref="Keys"/>. (the calendar adds
        /// every one of those to the day's totals).</summary>
        public static readonly IReadOnlyList<string> SecretKeys = new[] { "endlp", "lasthit", "exact" };

        /// <summary>A per-duel key's value (the tally's included). An unknown key throws.</summary>
        public int Value(string key)
        {
            switch (key)
            {
                case "played": return Monsters + Spells + Traps;
                case "monsters": return Monsters;
                case "effectmon": return EffectMonsters;
                case "normalmon": return NormalMonsters;
                case "spells": return Spells;
                case "traps": return Traps;
                case "moneffects": return MonsterEffects;
                case "summons": return Summons;
                case "fusion": return Fusion;
                case "synchro": return Synchro;
                case "xyz": return Xyz;
                case "link": return Link;
                // Extra Deck summons of every kind (CALENDAR-SPEC 7.2): fusion + synchro + xyz + link.
                case "extra": return Fusion + Synchro + Xyz + Link;
                case "turnsummons": return Tally.MostSummonsInATurn;
                case "extrakinds": return ExtraKinds;
                case "dealt": return Dealt;
                case "battledmg": return BattleDamage;
                case "burndmg": return EffectDamage;
                case "bighit": return Tally.BiggestHit;
                case "turndmg": return Tally.MostDamageInATurn;
                case "taken": return Tally.DamageTaken;
                case "paid": return Paid;
                case "lowlp": return LowestLpDamage;
                case "gap": return BiggestGap;
                case "first": return Tally.FirstPlayer >= 0 && Tally.FirstPlayer == Tally.Seat ? 1 : 0;
                case "second": return Tally.WentSecond ? 1 : 0;
                case "turns": return Tally.Turns;
                case "links": return Links;
                case "chainlen": return LongestChain;
                case "drawn": return Drawn;
                case "extradraws": return ExtraDraws;
                case "turnextradraws": return MostExtraDrawsInATurn;
                case "direct": return Direct;
                case "attacks": return Attacks;
                case "battlekills": return BattleKills;
                case "turnkills": return MostBattleKillsInATurn;
                case "finnormal": return Tally.Finisher == DuelTally.Finish.Normal ? 1 : 0;
                case "finextra": return Tally.Finisher == DuelTally.Finish.Extra ? 1 : 0;
                case "finbattle": return Tally.Finisher == DuelTally.Finish.Battle ? 1 : 0;
                case "fineffect": return Tally.Finisher == DuelTally.Finish.Effect ? 1 : 0;
                case "youfinished": return YouFinished ? 1 : 0;
                case "endlp": return EndLp;
                case "lasthit": return LastHit;
                case "exact": return ExactFinish ? 1 : 0;
                default: throw new ArgumentException($"Unknown duel stat key: {key}", nameof(key));
            }
        }

        // ---- The observer -------------------------------------------------------------------------------
        //
        // Message order, as --career-probe measured it (build/career/probe-report.md, spec 15.1), and the rule each settles:
        // 1. Tag: a team's TagSwap comes before its Draw for the new turn, so the Draw-Phase draw is credited by youActive read at
        //    the Draw (TagSeat.Observe runs first).
        // 2. A set Spell/Trap is flipped face up by a PosChange before its Chaining: the flip (face-down -> face-up) marks the
        //    place "just activated", and the Chaining there is the play.
        // 3. A face-down Special Summon sends code 0: the code is the last Move's into that Monster Zone.
        // 4. "Set your LP" arrives as LpUpdate alone (absolute): it moves real LP (lowlp, gap), never damage.
        // 5. A negated summon: the summon message comes first, so monsters and summons count at the summon message.
        // 6. A Spell (or Trap) from the hand is moved hand -> zone before its Chaining: that Move marks the place "just activated".
        // A Chaining at a place with no such mark (a face-up card's later effect, a Continuous Trap activated again) is no play.

        /// <summary>What the observer knows of one field place: the card there, where it came from, and its face.</summary>
        private sealed class Place
        {
            public uint Code;
            /// <summary>The location it came from (its last Move into the place), masked.</summary>
            public uint From;
            public bool FaceDown;
            /// <summary>Moved face up from the hand, or flipped face up, and not yet chained: its next Chaining is an activation as a card.</summary>
            public bool Fresh;
            /// <summary>A monster already counted as played here (a Set, or a face-down Special Summon): its flip isn't a new play.</summary>
            public bool Counted;
        }

        private readonly Dictionary<(int controller, uint location, uint sequence), Place> _places = new Dictionary<(int, uint, uint), Place>();
        private readonly int[] _lp = { 8000, 8000 };
        private bool _started, _inBattle, _tributePending, _ritualPending, _drewThisTurn;
        private int _turnPlayer = -1;
        private ushort _phase;
        private int _extraDrawsThisTurn, _killsThisTurn;

        /// <summary>Your card (your team's seat; in a tag duel, only while you are the active member).</summary>
        private bool Yours(int controller) => controller == Seat && (_youActive == null || _youActive());

        private CardInfo? Info(uint code) => code == 0 ? null : _cards?.Get(code);

        private static (int, uint, uint) Key(int controller, uint location, uint sequence) => (controller, location & 0x7f, sequence);

        private Place? At(int controller, uint location, uint sequence) =>
            (location & Location.Overlay) == 0 && _places.TryGetValue(Key(controller, location, sequence), out var p) ? p : null;

        private static bool IsFaceDown(uint position) => (position & (Position.FaceDownAttack | Position.FaceDownDefense)) != 0;

        /// <summary>Reads one core message (subscribe it to <c>DuelRunner.MessageReceived</c> after the tally and the tag seats).</summary>
        public void Observe(byte[] message)
        {
            if (message.Length == 0) return;
            switch (message[0])
            {
                case Msg.LpUpdate:
                {
                    // An absolute LP (a "set your LP" effect): real LP moves, no damage.
                    if (message.Length < 6) return;
                    var r = new MessageReader(message, 1);
                    int p = r.U8();
                    if (p > 1) return;
                    _lp[p] = (int)r.U32();
                    AfterLp();
                    return;
                }
                case Msg.Set:
                {
                    if (message.Length < 15) return;
                    var r = new MessageReader(message, 1);
                    uint code = r.U32();
                    var at = r.LocInfo(code);
                    if ((at.Location & Location.Overlay) != 0) return;
                    var place = Ensure(at.Controller, at.Location, at.Sequence);
                    if (code != 0) place.Code = code;
                    place.FaceDown = true;
                    place.Fresh = false;
                    // A monster Set (a Normal Set): a play, not a summon; after tributes, a Tribute Set.
                    if ((at.Location & 0x7f) == Location.MZone)
                    {
                        if (Yours(at.Controller))
                        {
                            CountMonster(place.Code);
                            if (_tributePending) Tribute++;
                        }
                        // Set (by anyone: your partner, the opponent before a control change): its Flip Summon is no new play.
                        place.Counted = true;
                    }
                    if ((at.Location & 0x7f) == Location.MZone) _tributePending = false;
                    return;
                }
                case Msg.PosChange:
                {
                    if (message.Length < 10) return;
                    var r = new MessageReader(message, 1);
                    uint code = r.U32();
                    int controller = r.U8();
                    uint location = r.U8(), sequence = r.U8(), previous = r.U8(), position = r.U8();
                    var place = Ensure(controller, location, sequence);
                    if (code != 0) place.Code = code;
                    // A set Spell/Trap flipped face up: its Chaining (next) is its activation.
                    if ((location & 0x7f) == Location.SZone && IsFaceDown(previous) && !IsFaceDown(position)) place.Fresh = true;
                    place.FaceDown = IsFaceDown(position);
                    return;
                }
            }
            var e = DuelEvent.Parse(message);
            if (e == null) return;
            switch (e.Kind)
            {
                case DuelEventKind.NewTurn:
                    _started = true;
                    _turnPlayer = e.Player;
                    _phase = 0;
                    _drewThisTurn = false;
                    _extraDrawsThisTurn = _killsThisTurn = 0;
                    _inBattle = _tributePending = _ritualPending = false;
                    ClearFresh();
                    break;
                case DuelEventKind.Phase:
                    _phase = (ushort)e.Amount;
                    _inBattle = false;
                    ClearFresh();
                    break;
                case DuelEventKind.ChainEnd:
                    _ritualPending = false;
                    ClearFresh();
                    break;
                case DuelEventKind.Move:
                    OnMove(e);
                    break;
                case DuelEventKind.NormalSummon:
                case DuelEventKind.SpecialSummon:
                case DuelEventKind.FlipSummon:
                    OnSummon(e);
                    break;
                case DuelEventKind.Activate:
                    OnChaining(e);
                    break;
                case DuelEventKind.Draw:
                    // Every Draw counts in drawn, the opening hand included. Extra draws are the rest outside your Draw Phase's normal
                    // draw (the turn player's first Draw in it), never the opening hand (before turn 1: else Deep Pockets met every duel).
                    if (e.Player != Seat || !Yours(e.Player)) break;
                    Drawn += e.Amount;
                    if (!_started) break;
                    bool normal = e.Player == _turnPlayer && _phase == Phase.Draw && !_drewThisTurn;
                    if (e.Player == _turnPlayer && _phase == Phase.Draw) _drewThisTurn = true;
                    if (!normal)
                    {
                        ExtraDraws += e.Amount;
                        _extraDrawsThisTurn += e.Amount;
                        MostExtraDrawsInATurn = Math.Max(MostExtraDrawsInATurn, _extraDrawsThisTurn);
                    }
                    break;
                case DuelEventKind.Attack:
                    _inBattle = true;
                    if (Yours(e.From.Controller))
                    {
                        Attacks++;
                        if ((e.To.Location & 0x7f) == 0) Direct++;
                    }
                    break;
                case DuelEventKind.AttackOver:
                    _inBattle = false;
                    break;
                case DuelEventKind.Damage:
                    if (e.Player > 1) break;
                    int before = _lp[e.Player];
                    _lp[e.Player] = Math.Max(0, before - e.Amount);
                    if (e.Player != Seat)
                    {
                        if (before > 0 && _lp[e.Player] == 0) { LastHit = e.Amount; LpBeforeLastHit = before; ExactFinish = e.Amount == before; }
                        Dealt += e.Amount;
                        if (_inBattle) BattleDamage += e.Amount;
                        EffectDamage = Dealt - BattleDamage;
                        if (_lp[e.Player] == 0 && IsTag && _youActive!()) YouFinished = true;
                    }
                    AfterLp();
                    break;
                case DuelEventKind.Cost:
                    if (e.Player > 1) break;
                    _lp[e.Player] = Math.Max(0, _lp[e.Player] - e.Amount);
                    if (e.Player == Seat) Paid += e.Amount;
                    AfterLp();
                    break;
                case DuelEventKind.Recover:
                    if (e.Player > 1) break;
                    _lp[e.Player] += e.Amount;
                    if (e.Player == Seat) Gained += e.Amount;
                    AfterLp();
                    break;
            }
        }

        private Place Ensure(int controller, uint location, uint sequence)
        {
            var key = Key(controller, location, sequence);
            if (!_places.TryGetValue(key, out var place)) _places[key] = place = new Place();
            return place;
        }

        private void ClearFresh()
        {
            foreach (var p in _places.Values) p.Fresh = false;
        }

        /// <summary>Your LP now, the lowest LP from damage (real LP plus the costs paid so far) and the biggest deficit, after any LP change.</summary>
        private void AfterLp()
        {
            int me = Seat & 1;
            EndLp = _lp[me];
            // Their LP came back (a gain or a "set your LP" in the same chain): that hit didn't finish them.
            if (_lp[1 - me] > 0) { LastHit = LpBeforeLastHit = 0; ExactFinish = false; }
            LowestLpDamage = Math.Min(LowestLpDamage, _lp[me] + Paid);
            BiggestGap = Math.Max(BiggestGap, _lp[1 - me] - _lp[me]);
        }

        private void OnMove(DuelEvent e)
        {
            uint fromLoc = e.From.Location & 0x7f, toLoc = e.To.Location & 0x7f;
            bool fromField = (fromLoc == Location.MZone || fromLoc == Location.SZone) && (e.From.Location & Location.Overlay) == 0;
            bool toField = (toLoc == Location.MZone || toLoc == Location.SZone) && (e.To.Location & Location.Overlay) == 0;
            Place? left = null;
            if (fromField)
            {
                var fromKey = Key(e.From.Controller, e.From.Location, e.From.Sequence);
                _places.TryGetValue(fromKey, out left);
                _places.Remove(fromKey);
                if (fromLoc == Location.MZone)
                {
                    // Tributes for a Normal Summon or Set (RELEASE and SUMMON); an opponent's monster broken in battle.
                    if ((e.Reason & Reason.Release) != 0 && (e.Reason & Reason.Summon) != 0) _tributePending = true;
                    if (e.From.Controller != Seat && (e.Reason & Reason.Destroy) != 0 && (e.Reason & Reason.Battle) != 0 && Yours(Seat))
                    {
                        BattleKills++;
                        MostBattleKillsInATurn = Math.Max(MostBattleKillsInATurn, ++_killsThisTurn);
                    }
                }
            }
            if ((e.Reason & Reason.Ritual) != 0) _ritualPending = true;
            if (toField)
                _places[Key(e.To.Controller, e.To.Location, e.To.Sequence)] = new Place
                {
                    Code = e.Code, From = fromLoc, FaceDown = IsFaceDown(e.To.Position),
                    // A card moved face up from the hand into the Spell/Trap Zone: its Chaining (next) is its activation.
                    Fresh = toLoc == Location.SZone && fromLoc == Location.Hand && !IsFaceDown(e.To.Position),
                    // A monster moving between Monster Zones (a control change included) stays counted: its later flip is no new play.
                    Counted = left?.Counted == true && fromLoc == Location.MZone && toLoc == Location.MZone,
                };
        }

        private void OnSummon(DuelEvent e)
        {
            var place = At(e.To.Controller, e.To.Location, e.To.Sequence);
            uint code = e.Code != 0 ? e.Code : place?.Code ?? 0;   // a face-down Special Summon sends code 0 (probe item 3)
            bool tribute = _tributePending && e.Kind == DuelEventKind.NormalSummon;
            _tributePending = false;
            if (!Yours(e.To.Controller))
            {
                // Played by someone else (the opponent, your tag partner): a later flip of it is no play of yours.
                if (place != null) place.Counted = true;
                return;
            }
            var info = Info(code);
            bool token = info != null && (info.Type & CardType.Token) != 0;
            Summons++;
            if (e.Kind == DuelEventKind.SpecialSummon)
            {
                SpecialSummons++;
                if (info != null && place?.From == Location.Extra)
                {
                    if ((info.Type & CardType.Link) != 0) Link++;
                    else if ((info.Type & CardType.Xyz) != 0) Xyz++;
                    else if ((info.Type & CardType.Synchro) != 0) Synchro++;
                    else if ((info.Type & CardType.Fusion) != 0) Fusion++;
                }
                if (info != null && _ritualPending && (info.Type & CardType.Ritual) != 0 && (info.Type & CardType.Monster) != 0)
                {
                    Ritual++;   // every Ritual Monster summoned in a chain where cards left for a ritual (spec row 15)
                }
            }
            if (tribute) Tribute++;
            // A flip of a card already counted (a Set, a face-down Special Summon) is a summon, not a new play.
            if (token || place?.Counted == true) return;
            CountMonster(code);
            if (place != null) place.Counted = true;
        }

        private void CountMonster(uint code)
        {
            var info = Info(code);
            if (info != null && (info.Type & CardType.Token) != 0) return;
            Monsters++;
            if (info != null && (info.Type & CardType.Effect) != 0) EffectMonsters++;
            if (info != null && (info.Type & CardType.Normal) != 0) NormalMonsters++;
            AddPlay(code);
        }

        private void AddPlay(uint code)
        {
            var b = Base(code);
            Plays[b] = Plays.TryGetValue(b, out var n) ? n + 1 : 1;
        }

        private void OnChaining(DuelEvent e)
        {
            LongestChain = Math.Max(LongestChain, e.ChainLink);
            var place = At(e.From.Controller, e.From.Location, e.From.Sequence);
            bool fresh = place?.Fresh == true;
            if (place != null) place.Fresh = false;
            if (!Yours(e.From.Controller)) return;
            Links++;
            uint code = e.Code != 0 ? e.Code : place?.Code ?? 0;
            var info = Info(code);
            if (info == null) return;
            var b = Base(code);
            Used[b] = Used.TryGetValue(b, out var n) ? n + 1 : 1;
            if ((info.Type & CardType.Monster) != 0) { MonsterEffects++; return; }
            // A Spell or Trap activated as a card: from the hand, or the place's first Chaining since it arrived from the hand
            // face up or was flipped face up (probe items 2 and 6).
            uint loc = e.From.Location & 0x7f;
            if (!(loc == Location.Hand || (loc == Location.SZone && fresh))) return;
            if ((info.Type & CardType.Spell) != 0)
            {
                Spells++;
                SpellKinds[(info.Type & CardType.Ritual) != 0 ? 5 : (info.Type & CardType.Field) != 0 ? 4 : (info.Type & CardType.Equip) != 0 ? 3
                    : (info.Type & CardType.Continuous) != 0 ? 2 : (info.Type & CardType.QuickPlay) != 0 ? 1 : 0]++;
                AddPlay(code);
            }
            else if ((info.Type & CardType.Trap) != 0)
            {
                Traps++;
                TrapKinds[(info.Type & CardType.Counter) != 0 ? 2 : (info.Type & CardType.Continuous) != 0 ? 1 : 0]++;
                AddPlay(code);
            }
        }
    }
}

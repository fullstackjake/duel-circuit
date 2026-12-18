using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.Protocol;

namespace Ygo.Engine.Presentation
{
    /// <summary>What became of a card revealed from the top of a Deck (JAK-119).</summary>
    public enum RevealFate { Pending, Summoned, Set, ToHand, ToGraveyard, Banished, Deck, Elsewhere }

    public sealed class RevealedCard
    {
        public uint Code;
        /// <summary>Place in the reveal, 0 = top of the Deck.</summary>
        public int Index;
        /// <summary>Pending until the core moves it, or until a prediction is set.</summary>
        public RevealFate Fate;
        /// <summary>Fate came from <c>SummonRun.Fates</c>: the core has not moved the card yet.</summary>
        public bool Predicted;
        /// <summary>Where the card is once it has moved (null while it is still in the Deck).</summary>
        public CardRef? Now;
        /// <summary>Its Deck sequence while it is still in the Deck (kept right as cards above or below it leave).</summary>
        internal uint Sequence;
    }

    public sealed class RevealTray
    {
        public int Player;
        /// <summary>The card whose effect is resolving, 0 unknown.</summary>
        public uint Source;
        /// <summary>A new number per reveal.</summary>
        public int Serial;
        public List<RevealedCard> Cards = new List<RevealedCard>();
        /// <summary>The effect finished: the view lets it go (after its minimum time).</summary>
        public bool Closed;
        /// <summary>The chain link resolving at the reveal (0: none): the tray closes at its CHAIN_SOLVED.</summary>
        internal int Link;
    }

    /// <summary>
    /// The reveal trays (JAK-119): fed every core message in order, as the narrator is. MSG_CONFIRM_DECKTOP (30) opens a tray
    /// for the revealing player (replacing that player's previous one); a MOVE of a tray card sets its fate; the CHAIN_SOLVED
    /// of the link that was resolving at the reveal closes it (with no link resolving: the next CHAIN_END), as do CHAIN_END,
    /// a new turn and a win. A closed tray stays in <see cref="Trays"/> (for the view's minimum time) until that player
    /// reveals again, the next chain starts, a new turn starts or <see cref="Reset"/>.
    /// Only message 30 opens a tray: a player's tray never exists before their own reveal (the information rule).
    /// </summary>
    public sealed class RevealTracker
    {
        private readonly List<RevealTray> _trays = new List<RevealTray>();
        private readonly List<uint> _chain = new List<uint>();
        private int _resolving;
        private int _serial;

        /// <summary>Open trays (and closed ones the view may still be letting go), at most one per player.</summary>
        public IReadOnlyList<RevealTray> Trays => _trays;

        public event Action? Changed;

        /// <summary>
        /// For the `earlytray` mutant only: reads a player's Deck top (top first). The tracker itself never reads a Deck.
        /// </summary>
        internal static Func<int, int, List<uint>>? DebugPeek;

        public void Reset()
        {
            _trays.Clear();
            _chain.Clear();
            _resolving = 0;
            Changed?.Invoke();
        }

        /// <summary>The open (not closed) tray of a player, or null.</summary>
        public RevealTray? OpenTray(int player) => _trays.FirstOrDefault(t => t.Player == player && !t.Closed);

        /// <summary>
        /// Whether a card with this code is in the player's open tray, by code only (two copies are not told apart). Kept
        /// for callers; the narrator uses <see cref="WasRevealed"/>, which goes by the card's place.
        /// </summary>
        public bool IsRevealed(int player, uint code) => code != 0 && OpenTray(player)?.Cards.Any(c => c.Code == code) == true;

        /// <summary>
        /// Whether the card a MOVE carries (code, from, to) is a card of an open tray: either one still in its Deck at the
        /// exact sequence the tracker follows (the move not yet observed), or one the tracker already moved to `to`. A copy
        /// that was not revealed never matches (JAK-119 fix 3). Works whichever of the tracker and the caller sees the move first.
        /// </summary>
        public bool WasRevealed(uint code, CardRef from, CardRef to)
        {
            if (code == 0) return false;
            foreach (var tray in _trays.Where(t => !t.Closed))
                foreach (var c in tray.Cards)
                {
                    if (c.Code != code) continue;
                    if (c.Now == null && (from.Location & 0xff) == Location.Deck && from.Controller == tray.Player && c.Sequence == from.Sequence) return true;
                    if (c.Now is CardRef now && now.Controller == to.Controller && now.Location == to.Location && now.Sequence == to.Sequence) return true;
                }
            return false;
        }

        /// <summary>
        /// A number that changes whenever a chain link starts or finishes resolving, a chain ends or a turn starts: two
        /// prompts with the same number are in the same chain link (HumanDuelist's once-per-link probe and plan end).
        /// </summary>
        public int LinkSerial { get; private set; }

        public void Observe(byte[] message)
        {
            if (message.Length == 0) return;
            var r = new MessageReader(message, 1);
            switch (message[0])
            {
                case Msg.ConfirmDecktop:
                {
                    var e = DuelEvent.Parse(message);
                    if (e?.Cards == null) break;
                    Open(e.Player, e.Cards.Select(c => (c.Code, c.Sequence)).ToList());
                    if (Interactive.HumanDuelist.DebugRevealMutant == "earlytray" && DebugPeek != null && OpenTray(1 - e.Player) == null)
                    {
                        var other = DebugPeek(1 - e.Player, e.Cards.Count);
                        if (other.Count > 0) Open(1 - e.Player, other.Select((code, i) => (code, (uint)(1000 - i))).ToList());
                    }
                    Changed?.Invoke();
                    break;
                }
                case Msg.Move:
                {
                    var code = r.U32();
                    var from = r.LocInfo(code);
                    var to = r.LocInfo(code);
                    if (OnMove(code, from, to)) Changed?.Invoke();
                    break;
                }
                case Msg.Chaining:
                {
                    var card = r.LocInfo(r.U32());
                    if (_chain.Count == 0 && _trays.RemoveAll(t => t.Closed) > 0) Changed?.Invoke(); // a new chain: closed trays go
                    _chain.Add(card.Code);
                    break;
                }
                case Msg.ChainSolving:
                    _resolving = r.U8();
                    LinkSerial++;
                    break;
                case Msg.ChainSolved:
                {
                    var link = r.U8();
                    LinkSerial++;
                    bool any = false;
                    foreach (var t in _trays.Where(t => !t.Closed && t.Link != 0 && t.Link == link)) { Close(t); any = true; }
                    _resolving = 0;
                    if (any) Changed?.Invoke();
                    break;
                }
                case Msg.ChainEnd:
                {
                    bool any = false;
                    foreach (var t in _trays.Where(t => !t.Closed)) { Close(t); any = true; }
                    _chain.Clear();
                    _resolving = 0;
                    LinkSerial++;
                    if (any) Changed?.Invoke();
                    break;
                }
                case Msg.NewTurn:
                {
                    bool any = _trays.Count > 0;
                    LinkSerial++;
                    _trays.Clear();
                    _chain.Clear();
                    _resolving = 0;
                    if (any) Changed?.Invoke();
                    break;
                }
                case Msg.Win:
                {
                    bool any = false;
                    foreach (var t in _trays.Where(t => !t.Closed)) { Close(t); any = true; }
                    if (any) Changed?.Invoke();
                    break;
                }
                case Msg.Draw:
                {
                    // Drawn cards leave the top of the Deck with no MOVE: the top tray card still in the Deck is the one
                    // drawn when its code is the drawn code (top first); otherwise the draw is not a tray card.
                    var player = r.U8();
                    var count = r.U32();
                    bool any = false;
                    for (int i = 0; i < count; i++)
                    {
                        var code = r.U32();
                        r.U32();
                        var tray = OpenTray(player);
                        var top = tray?.Cards.Where(c => c.Now == null && c.Sequence != uint.MaxValue).OrderByDescending(c => c.Sequence).FirstOrDefault();
                        if (top == null || top.Code != code) continue;
                        top.Now = new CardRef(code, player, Location.Hand, 0);
                        top.Fate = RevealFate.ToHand;
                        top.Predicted = false;
                        any = true;
                    }
                    if (any) Changed?.Invoke();
                    break;
                }
                case Msg.ShuffleDeck:
                {
                    // The Deck's order changed: the sequences of the cards still in it no longer say which is which.
                    var player = r.U8();
                    foreach (var c in _trays.Where(t => t.Player == player && !t.Closed).SelectMany(t => t.Cards).Where(c => c.Now == null))
                        c.Sequence = uint.MaxValue;
                    break;
                }
            }
        }

        /// <summary>
        /// Predicted fates for the player's open tray (from <c>SummonRun.Fates</c>). A prediction never overrides a fate the
        /// core has already given; a later real move replaces it.
        /// </summary>
        public void Predict(int player, IReadOnlyList<(uint code, int index, RevealFate fate)> fates)
        {
            var tray = OpenTray(player);
            if (tray == null || fates == null || Interactive.HumanDuelist.DebugRevealMutant == "nofates") return;
            bool any = false;
            foreach (var (code, index, fate) in fates)
            {
                var card = tray.Cards.FirstOrDefault(c => c.Index == index && c.Code == code);
                if (card == null || card.Now != null || (card.Fate != RevealFate.Pending && !card.Predicted)) continue;
                card.Fate = fate;
                card.Predicted = true;
                any = true;
            }
            if (any) Changed?.Invoke();
        }

        private void Open(int player, List<(uint code, uint sequence)> cards)
        {
            _trays.RemoveAll(t => t.Player == player);
            var tray = new RevealTray
            {
                Player = player,
                Serial = ++_serial,
                Link = _resolving,
                Source = _resolving >= 1 && _resolving <= _chain.Count ? _chain[_resolving - 1] : 0,
            };
            for (int i = 0; i < cards.Count; i++)
                tray.Cards.Add(new RevealedCard { Code = cards[i].code, Index = i, Fate = RevealFate.Pending, Sequence = cards[i].sequence });
            _trays.Add(tray);
        }

        private static void Close(RevealTray tray)
        {
            tray.Closed = true;
            foreach (var c in tray.Cards)
                if (c.Now == null)
                {
                    c.Fate = RevealFate.Deck;
                    c.Predicted = false;
                }
        }

        private bool OnMove(uint code, CardRef from, CardRef to)
        {
            bool changed = false;
            uint fromLoc = from.Location & 0x7f, toLoc = to.Location & 0x7f;
            bool fromOverlay = (from.Location & 0x80) != 0, toOverlay = (to.Location & 0x80) != 0;
            foreach (var tray in _trays.Where(t => !t.Closed))
            {
                RevealedCard? card = null;
                if (fromLoc == Location.Deck && !fromOverlay && from.Controller == tray.Player)
                {
                    var inDeck = tray.Cards.Where(c => c.Now == null).ToList();
                    // By place only (JAK-119 fix 3): the sequence recorded at the reveal and kept right as cards leave or
                    // join this Deck. After a SHUFFLE_DECK the core does not say where the tray cards went (the message
                    // carries no order), so they are no longer matched at all: they stay "Deck" unless they move by place.
                    card = inDeck.FirstOrDefault(c => c.Code == code && c.Sequence == from.Sequence);
                    if (card == null && Interactive.HumanDuelist.DebugRevealMutant == "codematch") card = inDeck.FirstOrDefault(c => c.Code == code);
                    // The cards above it in the Deck move down one place.
                    foreach (var c in inDeck)
                        if (c != card && c.Sequence != uint.MaxValue && c.Sequence > from.Sequence) c.Sequence--;
                }
                else if (code != 0)
                {
                    // A tray card that moved before moves again (summoned, then destroyed in the same effect).
                    card = tray.Cards.FirstOrDefault(c => c.Now is CardRef now && c.Code == code && now.Controller == from.Controller
                                                          && (now.Location & 0x7f) == fromLoc && now.Sequence == from.Sequence);
                }
                // A card put into this player's Deck below the tray cards pushes them up.
                if (toLoc == Location.Deck && !toOverlay && to.Controller == tray.Player)
                    foreach (var c in tray.Cards.Where(c => c.Now == null && c != card && c.Sequence != uint.MaxValue && c.Sequence >= to.Sequence))
                        c.Sequence++;
                if (card == null) continue;
                card.Now = to;
                card.Predicted = false;
                if (Interactive.HumanDuelist.DebugRevealMutant != "nofates") card.Fate = FateOf(to); // mutant: cards followed, fates never set
                if (card.Fate == RevealFate.Deck) { card.Sequence = to.Sequence; }
                changed = true;
            }
            return changed;
        }

        private static RevealFate FateOf(CardRef to)
        {
            if ((to.Location & 0x80) != 0) return RevealFate.Elsewhere;
            switch (to.Location & 0x7f)
            {
                case Location.MZone:
                    return (to.Position & (Position.FaceDownAttack | Position.FaceDownDefense)) != 0 ? RevealFate.Set : RevealFate.Summoned;
                case Location.Hand: return RevealFate.ToHand;
                case Location.Grave: return RevealFate.ToGraveyard;
                case Location.Removed: return RevealFate.Banished;
                case Location.Deck: return RevealFate.Deck;
                default: return RevealFate.Elsewhere;
            }
        }
    }
}

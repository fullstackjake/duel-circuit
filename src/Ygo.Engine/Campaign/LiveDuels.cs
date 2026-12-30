using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// A campaign duel of yours being played (<see cref="Profile.LiveDuel"/>): which one, and whether a loaner deck plays it.
    /// Saved when Duel! is pressed at its versus screen (before the coin toss, as the alley holds its stakes), cleared when
    /// its result is recorded. A save loaded with one was closed mid-duel (Quit, Cmd-Q, a crash): it settles as a loss
    /// (<see cref="LiveDuels.Settle"/>). The alley's tables and brackets keep their own (<see cref="Profile.AnteLive"/>,
    /// <see cref="Bracket.LiveMatch"/>); Free Duel, lessons, exhibitions and replays never have one.
    /// </summary>
    public sealed class LiveDuel
    {
        /// <summary>One of <see cref="LiveDuels"/>' kinds: circuit, tag, cup, round, guest, locals, ladder.</summary>
        public string Kind = "";
        /// <summary>The circuit, Tag Cup, Library cup or final round (-1 for a guest or a Locals game).</summary>
        public int Event = -1;
        /// <summary>The match in it (a Locals game: the bracket's match; -1 for a guest or a final round).</summary>
        public int Match = -1;
        /// <summary>A guest's character id, a ladder seat's key ("rung.ilse", "visitor.rue": <see cref="LadderSeat.Key"/>), "" otherwise; and whether it's a guest's tag duel.</summary>
        public string Guest = "";
        public bool Tag;
        /// <summary>A loaner deck plays it (a Locals loss then pays half its placement).</summary>
        public bool Loaner;
        /// <summary>
        /// The played main deck's <see cref="CareerStats.Hash"/> (base codes), whatever the deck is called: a duel left mid-way ends
        /// that deck's run (<see cref="Secrets.DeckRun"/>). 0: not known (an older save); then the run of the list last played under
        /// the deck's name ends. Set it only for a deck of yours (a loaner's is 0): <see cref="Loaner"/> is also true for a partner's
        /// loaner beside your own deck, and your deck's run ends all the same, as when that tag duel is played out and lost.
        /// </summary>
        public uint MainHash;
    }

    /// <summary>A live duel settled as a loss: the result as its kind recorded it, the notice, and the scenes it raised.</summary>
    public sealed class LiveSettlement
    {
        public LiveDuel Duel = new LiveDuel();
        /// <summary>The loss's reward as recorded (a Locals game's: <see cref="BracketResult.Reward"/>), its grants included.</summary>
        public DuelReward Reward = new DuelReward();
        /// <summary>A Locals game's result (null for any other kind).</summary>
        public BracketResult? Bracket;
        /// <summary>Who you left: "Vera", "Rook & Vera" in a tag duel.</summary>
        public string Opponent = "";
        /// <summary>"You left your match against &lt;name&gt; mid-duel. That counts as a loss." and the result's summary.</summary>
        public string Summary = "";
        /// <summary>The story events the result raised (levels reached, card unlocks), as its results screen would play them.</summary>
        public List<string> Events = new List<string>();
        /// <summary>What the Career counted for it (a loss, <see cref="DuelEnd.Left"/>; no plays, nothing paid); null without a Career passed.</summary>
        public CareerResult? Career;
    }

    /// <summary>
    /// Campaign duels left mid-way (the app closed or crashed): <see cref="Settle"/> records the live duel as its kind's loss
    /// through the same call a real loss makes (<see cref="Circuits.Record"/>, <see cref="Circuits.RecordTag"/>,
    /// <see cref="Library.Record"/>, <see cref="Library.RecordFinal"/>, <see cref="GuestList.Record"/>,
    /// <see cref="Brackets.RecordYours"/>, <see cref="Campaign.Ladder.SettleLoss"/>), then the card unlocks' <see cref="CardUnlocks.AfterDuel"/> as after any result:
    /// the loss counted, the run of losses, duels played. A duel left mid-way is a concession (JAK-56: <see cref="Circuits.Forfeits"/>):
    /// no DP, no EXP, no level-ups, as a conceded loss records it. A Locals game is lost in the bracket (the placement paid, half with
    /// a loaner, its EXP as a played loss: the entry fee bounds it), never replayed. A crash can't be told from a quit: it settles the same.
    /// </summary>
    public static class LiveDuels
    {
        public const string Circuit = "circuit", TagCup = "tag", Cup = "cup", Round = "round", Guest = "guest", Locals = "locals", Ladder = "ladder";
        /// <summary>
        /// A Weekend Cup duel (DAYTIME-SPEC 6.7, section 9): "liveduel weekend &lt;round, or 10 + cut match&gt; -1 0 0 -". Settled as a
        /// loss through <see cref="WeekendCup.RecordYours"/> (<see cref="DuelEnd.Left"/>: not played, no EXP); it spends no time.
        /// </summary>
        public const string Weekend = "weekend";

        /// <summary>
        /// The Borrowed Road's mirror guard (ROAD-BUILD-SPEC section 2): no other campaign duel, alley stake or bracket starts while a
        /// road duel is live (<see cref="RoadState.LiveDuel"/>); null when none is. Callers that start a duel check it first.
        /// </summary>
        public static string? RoadBlocked(Profile profile) => profile.Road.LiveDuel != null ? "A road duel is still live." : null;

        /// <summary>
        /// Gus's Time Capsule's mirror guard (CAPSULE-BUILD-SPEC 3.4, "No retried round"): no other campaign duel, alley stake or
        /// bracket starts while a capsule duel is live (<see cref="CapsuleState.Live"/>); null when none is. Called beside every
        /// <see cref="RoadBlocked"/>.
        /// </summary>
        public static string? CapsuleBlocked(Profile profile) => profile.Capsule.Live != null ? "A capsule duel is still live." : null;

        /// <summary>
        /// The live duel, settled as a loss and cleared (once: the record goes either way). <paramref name="unlocks"/> runs
        /// <see cref="CardUnlocks.AfterDuel"/> as a result screen's caller does (null skips it); <paramref name="nameOf"/>
        /// names a Locals entrant by character id; <paramref name="ladder"/> is the Champion's Ladder a ladder duel is settled on
        /// (<see cref="Campaign.Ladder.SettleLoss"/>: rung kept, a sitting ended; without it, or for a seat it no longer has, a plain
        /// loss: <see cref="Campaign.Ladder.PlainLoss"/>). Null when nothing was live, or the duel it names isn't there any more
        /// (a Locals game already recorded, a match the data no longer has). <paramref name="career"/> counts it in the Scorebook after
        /// the unlocks (<see cref="Accomplishments.AfterDuel"/>: a loss, ended <see cref="DuelEnd.Left"/>, no stats), kept on
        /// <see cref="LiveSettlement.Career"/>. A Weekend Cup duel settles on <paramref name="weekend"/> (the cup the entry belongs to);
        /// without one (the calendar or weekend.txt off) the live line is kept untouched for a later load. Save after.
        /// </summary>
        public static LiveSettlement? Settle(Profile profile, Circuits circuits, Library library, GuestList guests, CardUnlocks? unlocks = null,
            Matchups? matchups = null, Func<string, string>? nameOf = null, Campaign.Ladder? ladder = null, Accomplishments? career = null,
            WeekendCup? weekend = null)
        {
            var live = profile.LiveDuel;
            if (live == null) return null;
            // A cup duel with no cup to settle it on: kept as it is (the entry waits too, 6.7's calendar off).
            if (live.Kind == Weekend && weekend == null) return null;
            profile.LiveDuel = null;
            static bool In(int i, int count) => i >= 0 && i < count;
            int e = live.Event, m = live.Match;
            var s = new LiveSettlement { Duel = live };
            string band = "", opponentId = "", deck = profile.Deck;
            switch (live.Kind)
            {
                case Circuit when In(e, circuits.All.Count) && In(m, circuits.All[e].Matches.Count):
                    s.Opponent = circuits.All[e].Matches[m].Character.Name;
                    opponentId = circuits.All[e].Matches[m].Character.Id;
                    s.Reward = circuits.Record(profile, e, m, 1, live.Loaner, conceded: true);
                    band = circuits.All[e].Band;
                    s.Events = Story.Events(circuits, e, s.Reward);
                    // As after a real result: a save that should have the Library gets it (its scene with the rest).
                    if (library.Open(profile, circuits)) s.Events.Add("library");
                    break;
                case TagCup when In(e, circuits.TagCups.Count) && In(m, circuits.TagCups[e].Matches.Count):
                    var (lead, partner) = circuits.TagCups[e].Matches[m];
                    s.Opponent = $"{lead.Character.Name} & {partner.Character.Name}";
                    opponentId = lead.Character.Id;
                    s.Reward = circuits.RecordTag(profile, e, m, 1, live.Loaner, conceded: true);
                    s.Events = s.Reward.LevelUps.Select(u => "level:" + u.Level).ToList();
                    break;
                case Cup when In(e, library.Cups.Count) && In(m, library.Cups[e].Matches.Count):
                    s.Opponent = library.Cups[e].Matches[m].Character.Name;
                    opponentId = library.Cups[e].Matches[m].Character.Id;
                    s.Reward = library.Record(profile, e, m, 1, live.Loaner, built: false, conceded: true);
                    s.Events = Library.Events(s.Reward);
                    break;
                case Round when In(e, library.Rounds.Count):
                    s.Opponent = library.Rounds[e].Match.Character.Name;
                    opponentId = library.Rounds[e].Match.Character.Id;
                    s.Reward = library.RecordFinal(profile, e, 1, "", conceded: true);
                    s.Events = Library.Events(s.Reward);
                    break;
                case Guest when guests.All.FirstOrDefault(g => g.Character.Id == live.Guest) is Campaign.Guest guest:
                    s.Opponent = live.Tag ? $"{guest.Character.Name} & {guest.Partner.Name}" : guest.Character.Name;
                    opponentId = guest.Character.Id;
                    s.Reward = GuestList.Record(profile, circuits, guest, live.Tag, 1, live.Loaner, conceded: true);
                    break;
                case Ladder:
                    // On the ladder passed, as its loss (rung kept, a sitting ended); with no ladder, or a seat it no longer has,
                    // a plain loss (Campaign.Ladder.PlainLoss): never dropped unpaid once the record is cleared.
                    var settled = ladder?.SettleLoss(profile, profile.Ladder, library, live.Guest)
                                  ?? Campaign.Ladder.PlainLoss(profile, profile.Ladder, library, live.Guest);
                    s.Opponent = ladder?.SeatByKey(live.Guest)?.Character.Name ?? nameOf?.Invoke(settled.Seat.Character.Id) ?? settled.Seat.Character.Name;
                    s.Reward = settled.Reward;
                    opponentId = settled.Seat.Character.Id;
                    s.Events = settled.Events.ToList();
                    break;
                case Locals:
                    // Your game in a Locals bracket (an alley bracket's is Brackets.SettleAbandoned's): lost, as a duel left mid-way (no EXP; JAK-156).
                    var b = profile.Bracket;
                    if (b == null || Brackets.IsAlley(b) || b.LiveMatch < 0 || b.LiveMatch != m || b.LiveMatch != b.YourMatch()) return null;
                    var them = b.Slots[b.Opponent(b.LiveMatch)].Character;
                    s.Opponent = nameOf?.Invoke(them) ?? them;
                    opponentId = them;
                    s.Bracket = Brackets.RecordYours(profile, library, b, 1, live.Loaner, matchups, DuelEnd.Left);
                    if (s.Bracket == null) return null;
                    s.Reward = s.Bracket.Reward;
                    s.Events = s.Bracket.Events.ToList();
                    break;
                case Weekend:
                {
                    // Your cup duel (a round, or 10 + a cut match): lost as a duel left mid-way, not played, no time spent. Already
                    // recorded (the match moved on): nothing.
                    if (weekend!.CurrentMatch(profile) != e || weekend.EntryOf(profile) is not WeekendEntry entry) return null;
                    int m2 = e;
                    var opp = m2 < WeekendCup.CutMatchBase
                        ? (entry.Rounds.TableOf(m2, entry.YouSeatIndex) is SwissTable t ? entry.Seats[t.Other(entry.YouSeatIndex)] : null)
                        : entry.Cut is Campaign.Bracket cb && cb.Opponent(m2 - WeekendCup.CutMatchBase) is int o && o >= 0 ? cb.Slots[o] : null;
                    if (opp == null) return null;
                    s.Opponent = nameOf?.Invoke(opp.Character) ?? opp.Character;
                    opponentId = opp.Character;
                    deck = entry.Deck; // the cup plays the entered deck, whatever yours is now
                    var cupResult = weekend.RecordYours(profile, library, 1, DuelEnd.Left, matchups);
                    if (cupResult == null) return null;
                    s.Reward = cupResult.Reward;
                    s.Events = cupResult.Events.ToList();
                    break;
                }
                default:
                    return null;
            }
            unlocks?.AfterDuel(profile, s.Reward, band, null, live.Loaner, tag: live.Kind == TagCup || live.Tag);
            if (career != null)
            {
                bool tag = live.Kind == TagCup || live.Tag;
                string partner = tag ? profile.TagPartner : "";
                s.Career = career.AfterDuel(profile, null, new DuelContext
                {
                    Mode = ModeOf(live.Kind), End = DuelEnd.Left, Winner = 1, Reward = s.Reward, Opponent = opponentId, Partner = partner,
                    Loaner = live.Loaner, Tag = tag, DeckName = deck, MainHash = live.MainHash, OwnMain = live.MainHash != 0,
                });
                foreach (var ev in s.Career.Events)
                    if (!s.Events.Contains(ev)) s.Events.Add(ev);
            }
            foreach (var ev in CardUnlocks.Events(s.Reward.Grants))
                if (!s.Events.Contains(ev)) s.Events.Add(ev);
            var said = s.Reward.Summary;
            s.Summary = $"You left your match against {s.Opponent} mid-duel. That counts as a loss." + (said.Length > 0 ? " " + said : "");
            return s;
        }

        /// <summary>The Career's mode for a live duel's kind.</summary>
        public static CareerMode ModeOf(string kind) => kind switch
        {
            TagCup => CareerMode.Tag,
            Cup => CareerMode.Cup,
            Round => CareerMode.Final,
            Guest => CareerMode.Guest,
            Locals => CareerMode.Locals,
            Ladder => CareerMode.Ladder,
            Weekend => CareerMode.Weekend,
            _ => CareerMode.Circuit,
        };

        // ---- The save line --------------------------------------------------------------------------

        /// <summary>"liveduel &lt;kind&gt; &lt;event&gt; &lt;match&gt; &lt;loaner&gt; &lt;tag&gt; &lt;guest|-&gt; [main hash]" while a duel is live; none between duels (an older save
        /// has none). The hash (<see cref="LiveDuel.MainHash"/>, not a card id) is left out when it isn't known, as older saves have it.</summary>
        internal static void Write(Profile profile, StringBuilder sb)
        {
            if (profile.LiveDuel is not LiveDuel d) return;
            sb.AppendLine($"liveduel {d.Kind} {d.Event} {d.Match} {(d.Loaner ? 1 : 0)} {(d.Tag ? 1 : 0)} {(d.Guest.Length > 0 ? d.Guest : "-")}{(d.MainHash != 0 ? " " + d.MainHash.ToString(CultureInfo.InvariantCulture) : "")}");
        }

        internal static LiveDuel? Read(string[] p)
        {
            if (p.Length < 6 || !int.TryParse(p[1], out var e) || !int.TryParse(p[2], out var m)) return null;
            uint hash = p.Length > 6 && uint.TryParse(p[6], NumberStyles.None, CultureInfo.InvariantCulture, out var h) ? h : 0;
            return new LiveDuel { Kind = p[0], Event = e, Match = m, Loaner = p[3] != "0", Tag = p[4] != "0", Guest = p[5] == "-" ? "" : p[5], MainHash = hash };
        }
    }
}

using System.Text.RegularExpressions;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace Ygo.Harness;

/// <summary>
/// `--seat-decks-test [--break kind,...]` (JAK-208): wherever the campaign data seats a character with a named deck, that deck is
/// on their profile's `decks:` line. Every mismatch is printed (the Champion's Circuit's as one count); only a real fault fails.
/// Allowed by design:
/// <list type="bullet">
/// <item>the Ladder's visitors bring the list deck their No Limits build was cut from (its `base:`; CHAMPIONS-LADDER-SPEC);</item>
/// <item>an alley seat or bracket field may play a house deck (decks/alley), but only its owner (<see cref="HouseOwners"/>);</item>
/// <item>a hidden Tag Cup (`hidden:`; Old Timers' Night) hands its seats decks that aren't their own (SECRETS-R4-SPEC 2.4);</item>
/// <item>the Champion's Circuit (`ngplus:`) and a swap's past (`was:`) name decks that aren't the character's own;</item>
/// <item>the Road's wall-only decks and Kit's stop: Kit plays whatever is lent.</item>
/// </list>
/// Nothing to check: an alley regular (no profile, a base deck with contraband), Penny's stand-in seat (her deck is read from her
/// profile) and a Time Capsule seat (a sealed pool). campaign/wall-advice.txt also pairs partners with decks, but it holds measured
/// advice, not seats, so it isn't read here.
/// `--break` swaps the kind's first seat onto a deck that isn't its character's: that row, and only that row, must FAIL.
/// </summary>
public static class SeatDecksTest
{
    /// <summary>Who each deck in decks/alley was written for (campaign/alley-events.txt's comments on Orvel's and Nyx's tables).</summary>
    private static readonly Dictionary<string, string> HouseOwners = new()
    {
        ["orvels-house"] = "power-patron", ["gravekeepers-contraband"] = "nyx",
    };

    private sealed record Seat(string Where, Personality Who, string Deck);

    public static int Run(string root, string[] args)
    {
        int failures = 0, rows = 0;
        void Check(string what, bool ok)
        {
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}");
            rows++;
            if (!ok) failures++;
        }

        int at = Array.IndexOf(args, "--break");
        var broken = new HashSet<string>(at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : Array.Empty<string>());
        var kinds = new List<string>();
        if (at >= 0 && (at + 1 >= args.Length || args[at + 1].StartsWith("--"))) Check("--break needs a kind", false);

        string campaign = Path.Combine(root, "campaign");
        var cards = SqliteCardDatabase.LoadFolder(Path.Combine(root, "vendor", "BabelCDB"));
        var roster = Personality.LoadFolder(Path.Combine(root, "personalities")).ToList();
        var byId = roster.ToDictionary(p => p.Id);
        var circuits = Circuits.Load(Path.Combine(campaign, "circuits.txt"), roster);
        var library = Library.Load(Path.Combine(campaign, Library.CupsFile), roster, circuits);
        var guests = GuestList.Load(Path.Combine(campaign, "guests.txt"), roster, library);
        var ladder = Ladder.Load(Path.Combine(campaign, Ladder.FileName), roster);
        var road = Road.Load(campaign, roster);
        var weekend = WeekendSchedule.Load(campaign);
        var ratings = DeckRatings.Load(Path.Combine(campaign, DeckRatings.FileName));
        var alley = AlleyData.Parse(File.ReadAllText(Path.Combine(campaign, AlleyData.FileName)), cards);
        var houseDecks = Directory.GetFiles(Path.Combine(root, "decks", "alley"), "*.ydk").Select(f => Path.GetFileNameWithoutExtension(f)!).OrderBy(d => d, StringComparer.Ordinal).ToList();

        // The parsers skip a line whose character they don't know, so the seats read are counted against the file's lines.
        int Lines(string file, string keys) =>
            File.ReadLines(Path.Combine(campaign, file)).Count(l => Regex.IsMatch(l.Trim(), $"^({keys}):", RegexOptions.IgnoreCase));

        // A kind's row. design: why a deck off the profile is allowed there (null: a real fault). want: the seats the file writes.
        void Kind(string id, string name, IEnumerable<Seat> found, int want, Func<Seat, string?>? design = null)
        {
            kinds.Add(id);
            var seats = found.ToList();
            if (broken.Contains(id) && seats.Count > 0)
            {
                var wrong = new[] { "warriors", "gadgets", "modern" }.First(d => !seats[0].Who.Decks.Contains(d));
                seats[0] = seats[0] with { Deck = wrong };
            }
            var off = seats.Where(s => !s.Who.Decks.Contains(s.Deck)).Select(s => (seat: s, why: design?.Invoke(s))).ToList();
            var faults = off.Where(x => x.why == null).ToList();
            Check($"{name}: {seats.Count} seats, {off.Count} off the character's decks: line, {faults.Count} of them faults"
                  + (seats.Count == want ? "" : $"; the data writes {want}"), faults.Count == 0 && seats.Count == want && want > 0);
            foreach (var (s, why) in off)
                Console.WriteLine($"         {(why == null ? "FAULT    " : "by design")} {s.Where}: {s.Who.Id} plays {s.Deck}, profile lists {string.Join(", ", s.Who.Decks)}{(why == null ? "" : $" ({why})")}");
        }
        IEnumerable<Seat> Cup(Circuit c) =>
            c.Matches.Select((m, i) => new Seat($"{c.Name} {i + 1}", m.Character, m.Deck)).Concat(c.Locals.Select((m, i) => new Seat($"{c.Name} Locals {i + 1}", m.Character, m.Deck)));

        Console.WriteLine("Every seat's deck is its character's (JAK-208)");

        // ---- Circuits, Tag Cups, the Champion's Circuit ----
        Kind("circuits", "Circuits", circuits.All.SelectMany(Cup), Lines("circuits.txt", "match|champion|local"));
        // A hidden Tag Cup (Old Timers' Night) is a night out: its seats bring decks that aren't their own, and no recipe or scouting counts them.
        var hiddenCups = circuits.TagCups.Where(t => t.Hidden).Select(t => t.Name).ToList();
        string? HiddenCup(Seat s) => hiddenCups.Any(n => s.Where.StartsWith(n + " ", StringComparison.Ordinal)) ? "a hidden Tag Cup hands out its own decks (hidden:)" : null;
        Kind("tagcups", "Tag Cups", circuits.TagCups.SelectMany(t => t.Matches.SelectMany((m, i) => new[]
        {
            new Seat($"{t.Name} {i + 1} lead", m.lead.Character, m.lead.Deck), new Seat($"{t.Name} {i + 1} partner", m.partner.Character, m.partner.Deck),
        })), 2 * Lines("circuits.txt", "tag"), HiddenCup);
        // The lap hands out its own decks, so only the pilot a No Limits upgrade names is held to their profile.
        var lap = circuits.All.SelectMany(c => c.Matches).Concat(circuits.TagCups.SelectMany(t => t.Matches).SelectMany(m => new[] { m.lead, m.partner })).ToList();
        Kind("pilots", "The Champion's Circuit's No Limits pilots", lap.Where(m => byId.ContainsKey(m.NgPlusNoLimitsPilot))
            .Select(m => new Seat($"ngplus of {m.Character.Id} {m.Deck}", byId[m.NgPlusNoLimitsPilot], m.NgPlusNoLimitsDeck)),
            File.ReadLines(Path.Combine(campaign, "circuits.txt")).Where(l => l.StartsWith("ngplus:")).Sum(l => Regex.Matches(l.Split('#')[0], @"\|\s*nolimits\s").Count));

        var lent = lap.Where(m => m.NgPlusDeck.Length > 0).ToList();
        Console.WriteLine($"         by design: the lap hands {lent.Count(m => !m.Character.Decks.Contains(m.NgPlusDeck))} of its {lent.Count} seats a deck off the character's line (ngplus:)");
        foreach (var c in circuits.All)
            foreach (var (match, was) in c.Former.Where(f => !f.Was.Character.Decks.Contains(f.Was.Deck)))
                Console.WriteLine($"         by design {c.Name} {match + 1}: {was.Character.Id} played {was.Deck} before a swap (was:)");

        // ---- The Library, guests, the Ladder ----
        Kind("library", "Library cups, champion's tables and Locals", library.Cups.SelectMany(Cup), Lines(Library.CupsFile, "match|champion|local"));
        Kind("final", "The Every Era final", library.Rounds.Select((r, i) => new Seat($"round {i + 1}", r.Match.Character, r.Match.Deck)), Lines(Library.CupsFile, "round"));
        Kind("guests", "Guests", guests.All.SelectMany(g => g.Decks.Select(d => new Seat("guest", g.Character, d))),
            File.ReadLines(Path.Combine(campaign, "guests.txt")).Where(l => l.StartsWith("guest:")).Sum(l => l.Split('#')[0].Split('+')[0].Split(',').Length));
        Kind("guestpartners", "Guests' tag partners", guests.All.Where(g => g.HasTag).Select(g => new Seat($"{g.Character.Id}'s partner", g.Partner, g.PartnerDeck)),
            File.ReadLines(Path.Combine(campaign, "guests.txt")).Count(l => l.StartsWith("guest:") && l.Split('#')[0].Contains('+')));
        int LadderDecks(string key) => File.ReadLines(Path.Combine(campaign, Ladder.FileName)).Where(l => l.StartsWith(key + ":")).Sum(l => l.Split('#')[0].Split(',').Length);
        Kind("rungs", "The Ladder's rungs", ladder.Rungs.SelectMany(s => s.Decks.Select(d => new Seat($"rung {s.Rung}", s.Character, d))), LadderDecks("rung"));
        Kind("visitors", "The Ladder's visitors", ladder.Visitors.SelectMany(s => s.Decks.Select(d => new Seat("visitor", s.Character, d))), LadderDecks("visitor"),
            s => alley.FindBuild(s.Who.Id) is { Base.Length: > 0 } b && b.Base == s.Deck ? $"the base of their {b.Deck}" : null);

        // ---- The Back Alley ----
        var authored = alley.Tables.SelectMany(t => t.Seats.Where(s => s.Kind == "authored").Select(s => (table: t, seat: s))).ToList();
        // As built: the character's own rated deck, so no house deck either (AlleyData.Problems' rule).
        var asBuilt = authored.Where(x => x.seat.AsBuilt).Select(x => $"{x.table.Name} seat {x.seat.Seat}").ToHashSet();
        string? House(Seat s) => HouseOwners.TryGetValue(s.Deck, out var owner) && owner == s.Who.Id && !asBuilt.Contains(s.Where) ? "their house deck, decks/alley" : null;
        var tableSeats = authored.Where(x => byId.ContainsKey(x.seat.Character)).Select(x => new Seat($"{x.table.Name} seat {x.seat.Seat}", byId[x.seat.Character], x.seat.Deck)).ToList();
        Kind("alleyseats", "The alley's authored seats", tableSeats, File.ReadLines(Path.Combine(campaign, AlleyData.FileName)).Count(l => Regex.IsMatch(l, @"^seat:\s*\d+\s+authored\b")), House);
        Kind("headliners", "The alley's headliners and No Limits builds", alley.Headliners.Where(h => byId.ContainsKey(h.Id))
            .Select(h => new Seat($"{(h.IsBuild ? "build" : "headliner")}, {h.Table}", byId[h.Id], h.Deck)), Lines(AlleyData.FileName, "headliner|build"));
        var field = alley.Brackets.SelectMany(b => b.Field.Select(f => (b.Name, words: AlleyBracketSpec.ParseField(f).words)))
            .Where(x => x.words.Length > 0 && x.words[0] != "you" && x.words[0] != "splash").ToList();
        var fieldSeats = field.Where(x => byId.ContainsKey(x.words[0]))
            .Select(x => new Seat(x.Name, byId[x.words[0]], x.words.Length > 1 ? x.words[1] : byId[x.words[0]].Decks.FirstOrDefault() ?? "")).ToList();
        Kind("brackets", "The alley brackets' fields", fieldSeats, field.Count, House);
        if (broken.Contains("house")) houseDecks.Add("nobodys-deck");
        kinds.Add("house");
        Check($"Every deck in decks/alley has its owner here: {string.Join(", ", houseDecks.Select(d => $"{d} {HouseOwners.GetValueOrDefault(d, "(nobody)")}"))}",
            houseDecks.Count > 0 && houseDecks.All(HouseOwners.ContainsKey));

        // ---- The Road and the Weekend Cup ----
        Kind("road", "The Road's seats (a deck sits the character of its name)", road.Pool.Where(d => !d.WallOnly).Select(d => new Seat("deck", byId[d.Character], d.Slug)),
            Lines("road.txt", "deck") - road.Pool.Count(d => d.WallOnly));
        Kind("roadchampions", "The Road's house champions", road.Champions.Where(c => byId.ContainsKey(c.Id)).Select(c => new Seat(c.Town, byId[c.Id], c.Deck)), Lines("road.txt", "champion"));
        Console.WriteLine($"         by design: {road.Pool.Count(d => d.WallOnly)} wall-only decks have no character, and {road.Host} plays them");
        // A room as big as its sources hold: every entrant it could ever draw, from the circuits' and the Library's seats.
        var entrants = new List<Seat>();
        foreach (var block in weekend.Blocks)
        {
            int size = block.Seats;
            block.Seats = 10000;
            var cup = new WeekendCup(block, circuits, library, ratings);
            foreach (var d in block.Divisions)
                entrants.AddRange(cup.Room(new Profile(), d, 0).Select(e => new Seat($"{block.Name}, {d.Name}", byId[e.Character], e.Deck)));
            block.Seats = size;
        }
        Kind("weekend", "The Weekend Cup's possible entrants", entrants, entrants.Count);
        // Entrants are drawn, not written, so nothing counts them: the schedule must name only sources that exist.
        var sources = weekend.Problems.Concat(weekend.Check(circuits, library, null)).ToList();
        Check($"The Weekend Cup's rooms draw from known bands and the Library{(sources.Count == 0 ? "" : ": " + string.Join("; ", sources))}", sources.Count == 0);

        foreach (var name in broken.Where(b => !kinds.Contains(b))) Check($"--break {name}: no such kind ({string.Join(", ", kinds)})", false);
        Console.WriteLine($"\n{(failures == 0 ? $"All {rows} seat deck checks passed." : $"{failures} of {rows} seat deck checks failed.")}");
        return failures == 0 ? 0 : 1;
    }
}

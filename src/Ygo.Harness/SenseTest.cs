using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Presentation;

namespace Ygo.Harness;

/// <summary>
/// `--sense-test`: the CPU's rules sense on set boards, one turn each (CPU going first, a passive opponent).
/// Allure of Darkness isn't cast without a DARK monster in hand to spare, and is when there is one; an Acid Golem with no material left (a 2,000 LP upkeep) goes as the tribute for a Tribute Summon.
/// Aleister the Invoker fetches Invocation when Normal Summoned, and the duel log says so (a search is shown, so it is named).
/// </summary>
public static class SenseTest
{
    private const uint Allure = 1475311, Shura = 58820853, Kalut = 85215458, AcidGolem = 81330115, SummonedSkull = 70781052,
        Mst = 5318639, Stone = 13039848, Aleister = 86120751, Invocation = 74063034,
        Transcendent = 18969888, Mechaba = 75286621, BlueEyes = 89631139,
        Upstart = 70368879, MysticalElf = 15025844, Doron = 756652, Resavenger = 54563536, IronClaw = 71555408,
        MachinaSoldier = 60999392, Ash = 14558127, Veiler = 97268402,
        MirrorForce = 44095762, Dragonmatrix = 20318029, Envoy = 38695361, LusterSoldier = 5405694, Honest = 37742478,
        Warwolf = 69247929;

    /// <summary>
    /// <paramref name="Planner"/>: the CPU looks ahead with a TurnPlanner, as Skill 1.0 CPUs do in play. <paramref name="Filler"/>:
    /// the card both Decks are made of (0: Giant Soldier of Stone).
    /// </summary>
    private sealed record Case(string Name, PlacedCard[] Setup, Func<List<string>, Duel, bool> Expect, double Skill = 1.0, int FirstPlayer = 0, uint StartingLP = 8000,
        bool Planner = false, uint Filler = 0);

    private static bool HasMonster(Duel duel, int player) => duel.QueryLocation((byte)player, Location.MZone).Any(c => c != null);
    private static bool InHand(Duel duel, int player, uint code) => duel.QueryLocation((byte)player, Location.Hand).Any(c => c?.Code == code);
    private static PlacedCard Hand(uint code) => new PlacedCard(0, code, Location.Hand);

    public static int Run(ICardDataProvider cards, IScriptProvider scripts)
    {
        var cases = new[]
        {
            new Case("doesn't cast Allure of Darkness without a DARK monster to spare (Shura is its only monster)",
                new[] { new PlacedCard(0, Allure, Location.Hand), new PlacedCard(0, Shura, Location.Hand), new PlacedCard(0, Mst, Location.Hand), new PlacedCard(0, Mst, Location.Hand) },
                (log, _) => !log.Any(l => l.Contains("Allure of Darkness"))),
            new Case("casts Allure of Darkness with a spare DARK monster (Kalut beside Shura)",
                new[] { new PlacedCard(0, Allure, Location.Hand), new PlacedCard(0, Shura, Location.Hand), new PlacedCard(0, Kalut, Location.Hand), new PlacedCard(0, Mst, Location.Hand) },
                (log, _) => log.Any(l => l.Contains("activates Allure of Darkness"))),
            new Case("doesn't make Acid Golem (it stops our Special Summons) when it can't win this turn",
                new[] { new PlacedCard(0, Stone, Location.MZone, 1), new PlacedCard(0, Stone, Location.MZone, 3), new PlacedCard(0, AcidGolem, Location.Extra) },
                (log, _) => !log.Any(l => l.Contains("Special Summons Number 30"))),
            new Case("tributes an Acid Golem with no material for Summoned Skull",
                new[] { new PlacedCard(0, AcidGolem, Location.MZone, 2), new PlacedCard(0, SummonedSkull, Location.Hand) },
                (log, duel) => duel.QueryLocation(0, Location.MZone).All(c => c?.Code != AcidGolem) && log.Any(l => l.Contains("Summoned Skull"))),
            new Case("summons Aleister the Invoker and adds Invocation from the Deck (planning)",
                new[] { new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(0, Invocation, Location.Deck) },
                (log, duel) => duel.QueryLocation(0, Location.Hand).Any(c => c?.Code == Invocation)
                    && log.Any(l => l.Contains("CPU adds Invocation from the Deck to the hand"))),
            new Case("summons Aleister the Invoker and adds Invocation from the Deck (card by card, skill 0.7)",
                new[] { new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(0, Invocation, Location.Deck) },
                (log, duel) => duel.QueryLocation(0, Location.Hand).Any(c => c?.Code == Invocation), Skill: 0.7),
            // Going second, into Sangenpai Transcendent Dragion: its monsters must attack, so it can't just end the
            // Battle Phase (it used to try forever and the duel was abandoned).
            new Case("attacks when it must (Sangenpai Transcendent Dragion), going second",
                new[] { new PlacedCard(0, SummonedSkull, Location.MZone, 2), new PlacedCard(1, Transcendent, Location.MZone, 2) },
                (log, _) => log.Any(l => l.Contains("must attack")), FirstPlayer: 1),
            // Aleister the Invoker's hand effect (+1000 ATK/DEF to a Fusion Monster, this turn only) is for a battle it turns
            // or for lethal; otherwise both copies stay in hand.
            // (It Normal Summons one Aleister for Invocation; the others stay in hand for the boost.)
            new Case("keeps two Aleisters in hand when +1000 changes nothing (direct attacks that aren't lethal)",
                new[] { new PlacedCard(0, Mechaba, Location.MZone, 2), new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(0, Aleister, Location.Hand) },
                (log, duel) => !log.Any(l => l.Contains("activates Aleister the Invoker (from Hand)")) && log.Any(l => l.Contains("takes 2500"))
                               && duel.QueryLocation(0, Location.Hand).Count(c => c?.Code == Aleister) == 2, FirstPlayer: 1),
            new Case("attacks a bigger monster and uses Aleister to get over it (Mechaba 2500 + 1000 into Blue-Eyes 3000)",
                new[] { new PlacedCard(0, Mechaba, Location.MZone, 2), new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(1, BlueEyes, Location.MZone, 2) },
                (log, duel) => log.Any(l => l.Contains("activates Aleister the Invoker (from Hand)"))
                               && duel.QueryLocation(1, Location.MZone).All(c => c?.Code != BlueEyes), FirstPlayer: 1),
            new Case("uses Aleister when +1000 makes the turn's attacks lethal (Mechaba 2500 and Aleister 1000 into 4000 LP)",
                new[] { new PlacedCard(0, Mechaba, Location.MZone, 2), new PlacedCard(0, Aleister, Location.Hand), new PlacedCard(0, Aleister, Location.Hand) },
                (log, _) => log.Any(l => l.Contains("activates Aleister the Invoker (from Hand)")) && log.Any(l => l.Contains("CPU wins")), FirstPlayer: 1, StartingLP: 4000),
            // JAK-104 cause 1: every line the bot finishes plays Upstart Goblin (1000 LP to the opponent), so ending the turn at
            // once outscored them all, and the Normal Summon was thrown away with Goblin. (A Deck of Spells: a monster drawn by
            // Goblin would pay for its 1000 LP.)
            new Case("Normal Summons or Sets a monster on turn 1 with Upstart Goblin in hand (planning)",
                new[] { Hand(Upstart), Hand(MysticalElf), Hand(Doron), Hand(Mst) },
                (_, duel) => HasMonster(duel, 0), Planner: true, Filler: Mst),
            // The "alone" line that stands in for ending the turn must be one the CPU really makes: Setting Ash Blossom scores well
            // in a rollout, but the CPU refuses it and then played Goblin after all.
            new Case("neither Sets Ash Blossom nor plays Upstart Goblin when ending the turn beats Goblin (planning)",
                new[] { Hand(Ash), Hand(Upstart), Hand(Mst) },
                (log, duel) => InHand(duel, 0, Ash) && !HasMonster(duel, 0) && !log.Any(l => l.Contains("activates Upstart Goblin")),
                Planner: true, Filler: Mst),
            // Ending the turn on the planner's word still Sets the Traps the usual bot would Set.
            new Case("Sets Mirror Force and a monster on turn 1 with Upstart Goblin in hand (planning)",
                new[] { Hand(Upstart), Hand(MysticalElf), Hand(MirrorForce) },
                (_, duel) => HasMonster(duel, 0) && duel.QueryLocation(0, Location.SZone).Any(c => c?.Code == MirrorForce),
                Planner: true, Filler: Mst),
            // JAK-104 cause 2: a hand effect that boosts a monster of ours is no reason to keep the card with none out.
            new Case("Normal Summons or Sets Machina Resavenger with no \"Machina\" monster out",
                new[] { Hand(Resavenger), Hand(Mst) },
                (_, duel) => HasMonster(duel, 0)),
            new Case("Normal Summons or Sets Machina Resavenger with no \"Machina\" monster out (planning)",
                new[] { Hand(Resavenger), Hand(Mst) },
                (_, duel) => HasMonster(duel, 0), Planner: true),
            new Case("Normal Summons or Sets Gouki Iron Claw with no \"Gouki\" monster out",
                new[] { Hand(IronClaw), Hand(Mst) },
                (_, duel) => HasMonster(duel, 0)),
            // Mystical Elf (800 ATK) scores under Resavenger (1200) as a plain body: the penalty puts it first.
            new Case("plays an ordinary monster before Machina Resavenger (Mystical Elf)",
                new[] { Hand(Resavenger), Hand(MysticalElf) },
                (_, duel) => InHand(duel, 0, Resavenger) && duel.QueryLocation(0, Location.MZone).Any(c => c?.Code == MysticalElf)),
            new Case("plays an ordinary monster before Machina Resavenger (Mystical Elf; planning)",
                new[] { Hand(Resavenger), Hand(MysticalElf) },
                (_, duel) => InHand(duel, 0, Resavenger) && duel.QueryLocation(0, Location.MZone).Any(c => c?.Code == MysticalElf), Planner: true),
            // The planner counts face-up ATK in full and never sees the next attack: a spare hand support card only goes out as
            // the usual bot's own play, which Sets it against a bigger monster.
            new Case("Sets Machina Resavenger rather than Summon it face-up into Gene-Warped Warwolf (planning)",
                new[] { new PlacedCard(1, Warwolf, Location.MZone, 2), Hand(Resavenger) },
                (log, duel) => HasMonster(duel, 0) && log.Any(l => l.Contains("> CPU sets Machina Resavenger"))
                               && !log.Any(l => l.Contains("Normal Summons Machina Resavenger")), Planner: true),
            // Honest returns itself to the hand in the Main Phase: Summoned, the Normal Summon is wasted.
            new Case("keeps Honest in hand on an empty field",
                new[] { Hand(Honest) },
                (log, duel) => InHand(duel, 0, Honest) && !log.Any(l => l.Contains("Normal Summons Honest"))),
            new Case("keeps Honest in hand on an empty field (planning)",
                new[] { Hand(Honest) },
                (log, duel) => InHand(duel, 0, Honest) && !log.Any(l => l.Contains("Normal Summons Honest")), Planner: true),
            new Case("keeps Machina Resavenger in hand beside a face-up \"Machina\" monster",
                new[] { new PlacedCard(0, MachinaSoldier, Location.MZone, 2), Hand(Resavenger) },
                (_, duel) => InHand(duel, 0, Resavenger)),
            new Case("keeps Machina Resavenger in hand beside a face-up \"Machina\" monster (planning)",
                new[] { new PlacedCard(0, MachinaSoldier, Location.MZone, 2), Hand(Resavenger) },
                (_, duel) => InHand(duel, 0, Resavenger), Planner: true),
            new Case("Sets Thunder Dragonmatrix (0 ATK) rather than Summon it face-up into an empty field",
                new[] { Hand(Dragonmatrix) },
                (log, duel) => HasMonster(duel, 0) && log.Any(l => l.Contains("> CPU sets Thunder Dragonmatrix"))
                               && !log.Any(l => l.Contains("Normal Summons Thunder Dragonmatrix"))),
            // Envoy of Chaos helps a "Black Luster Soldier" monster or a "Gaia The Fierce Knight" monster: either one is enough.
            new Case("keeps Envoy of Chaos in hand beside a face-up Black Luster Soldier",
                new[] { new PlacedCard(0, LusterSoldier, Location.MZone, 2), Hand(Envoy) },
                (_, duel) => InHand(duel, 0, Envoy)),
            new Case("keeps Ash Blossom in hand on an empty field",
                new[] { Hand(Ash) },
                (_, duel) => InHand(duel, 0, Ash) && !HasMonster(duel, 0)),
            new Case("keeps Effect Veiler in hand on an empty field (planning)",
                new[] { Hand(Veiler) },
                (_, duel) => InHand(duel, 0, Veiler) && !HasMonster(duel, 0), Planner: true),
        };
        int bad = 0;
        foreach (var c in cases)
        {
            var filler = new Deck { Name = "filler" };
            while (filler.Main.Count < 40) filler.Main.Add(c.Filler == 0 ? Stone : c.Filler);
            var recipe = new DuelRecipe
            {
                Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = 7, StartingHand = 0, FirstPlayer = c.FirstPlayer, StartingLP = c.StartingLP },
                Deck0 = filler, Deck1 = filler.Clone(),
            };
            recipe.Setup.AddRange(c.Setup);
            using var duel = recipe.Create();
            var context = new DuelContext(duel, cards);
            var log = new List<string>();
            var style = new Personality { Name = "CPU", Skill = c.Skill };
            var answers = new ResponseLog();
            var cpu = new SmartDuelist("CPU", 3, context, s => log.Add("> " + s), style, null,
                c.Planner ? new TurnPlanner(recipe, answers, style, () => null) : null);
            var passive = new SmartDuelist("Passive", 4, context, null, new Personality { Name = "Passive", Skill = 0.0 });
            var runner = c.Planner ? new DuelRunner(duel, cpu, passive, answers) : new DuelRunner(duel, cpu, passive);
            runner.MessageReceived += context.Observe;
            runner.MessageReceived += m => { if (m[0] == Msg.NewTurn || m[0] == Msg.NewPhase) cpu.OnPhaseChanged(); };
            var narrator = new DuelNarrator(cards, "CPU", "Passive") { HiddenPlayer = 0 }; // the CPU's hand is hidden, as in the game
            narrator.Line += l => log.Add(l.Trim());
            runner.MessageReceived += narrator.Handle;
            // The CPU's first turn (turn 2 when it goes second).
            bool ok;
            try
            {
                for (int i = 0; i < 5000 && runner.Result.Turns <= 1 + c.FirstPlayer && runner.Step(); i++) { }
                ok = c.Expect(log, duel);
            }
            catch (InvalidOperationException ex) { log.Add(ex.Message); ok = false; }
            if (!ok) bad++;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} the CPU {c.Name}");
            if (!ok || Environment.GetEnvironmentVariable("SENSE_LOG") == "1") foreach (var line in log.Where(l => l.Length > 0).Take(20)) Console.WriteLine("       " + line);
        }
        bad += HandSupportCheck(cards);
        Console.WriteLine(bad == 0 ? "sense test: all passed" : $"sense test: {bad} failed");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>
    /// SmartDuelist.IsHandSupport on real card texts: hand effects that help a monster of ours (true) against real hand traps
    /// and other hand cards (false). One row; failures name the cards.
    /// </summary>
    private static int HandSupportCheck(ICardDataProvider cards)
    {
        var expected = new (uint code, bool support)[]
        {
            (Resavenger, true), (IronClaw, true), (Honest, true) /* support, but never spare: it returns itself to the hand */, (Kalut, true),
            (Ash, false), (Veiler, false), (23434538, false) /* Maxx "C" */, (59438930, false) /* Ghost Ogre & Snow Rabbit */,
            (94145021, false) /* Droll & Lock Bird */, (24508238, false) /* D.D. Crow */, (40640057, false) /* Kuriboh */,
            (33245030, false) /* Sphere Kuriboh */, (52038441, false) /* Ghost Mourner & Moonlit Chill */, (27204311, false) /* Nibiru */,
        };
        var wrong = new List<string>();
        foreach (var (code, support) in expected)
        {
            var info = cards.Get(code);
            if (info == null) { wrong.Add($"{code} (missing)"); continue; }
            if (SmartDuelist.IsHandSupport(info) != support) wrong.Add($"{info.Name} (expected {(support ? "support" : "not support")})");
        }
        Console.WriteLine($"{(wrong.Count == 0 ? "ok  " : "FAIL")} hand support classifies {expected.Length} cards" + (wrong.Count == 0 ? "" : ": " + string.Join(", ", wrong)));
        return wrong.Count == 0 ? 0 : 1;
    }
}

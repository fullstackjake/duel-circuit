using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Protocol;

namespace Ygo.Harness;

/// <summary>
/// `--cpu-loop-test [--break name[,name]]` (JAK-118): CPU answers that made no progress, so a duel ran to its prompt cap (Gus's
/// Time Capsule, box c2008: 25 of 6,768 rating duels), and the rules that end them. Each case runs on step or prompt counts
/// only (no clock). `--break` turns one rule back (<see cref="CpuLoopBreaks"/>): the cases that guard it must then FAIL.
/// <list type="bullet">
/// <item>Hydra Viper ("each time this card declares an attack, you must Tribute 1 Aqua monster"): the CPU finished the cost
/// selection empty, which takes the attack back, and declared it again forever. Now it pays (Dupe Frog) and attacks. The bot and
/// the planner (which must really plan: rollouts, several at once). Breaks: pay.</item>
/// <item>The same after an attack called off in the battle step (Summoned Skull destroyed by Sakuretsu Armor): the menu comes
/// back with no end-of-battle message, and Hydra Viper must still pay and attack. Break: battle.</item>
/// <item>Two Ghost Gardnas ("when another monster you control is targeted for an attack: you can change the attack target to
/// this card"): the defending CPU handed the attack back and forth. The bot and the planner as the attacker. Break: repeat.</item>
/// <item>A replay (Metal Reflect Slime joins the defender's field after Ghost Gardna took the attack): the attack is offered
/// again, the attacker picks Gemini Elf again, and Ghost Gardna's redirect must be used a second time. Breaks: replay, battle
/// (the replay clears the battle).</item>
/// <item>Not an attack: the Battle Phase menu answered by activating a card whose activation asks a select-unselect first (a
/// test card), or by going to Main Phase 2 with a select-unselect at the end of the Battle Phase (a test card). Neither is an
/// attack's cost. Break: answer.</item>
/// <item>The bounce guard alone: an attack whose cost can't be paid (a test card's attack cost that never pays) is taken back
/// each time; the CPU must stop declaring it. Break: bounce.</item>
/// <item>JAK-124, a character without the planner (skill 0.7) weighs an attack's cost: Hydra Viper or Panther Warrior
/// doesn't Tribute Mobius the Frost Monarch (2,400 ATK) for damage that doesn't win, but does when it wins (4,000 LP), still pays
/// with Dupe Frog, and never pays with the attacker itself (a test card whose cost may Tribute it). At skill 1.0 with no planner
/// the attacker still pays with itself, and the bounce guard names it (it said "with 0" before). These have no `--break`:
/// they fail on the build before JAK-124.</item>
/// <item>JAK-185, an attack cost of several cards (Super Express Bullet Train's two) with no planner, at skill 1.0 and 0.7: the
/// others attack first, then the cards that are cheapest to lose pay, and only when the trade is worth it. Two Trains don't wait
/// for each other, and the Train still attacks when the attack it waited for never goes ahead. Break: atonce.</item>
/// <item>A real c2008 rating duel (pools 36 and 45, game 2, seed 43635830; it hit 6,000 prompts with the Gardnas): it ends with
/// a winner, and the planner's rollouts one at a time and eight at a time give byte-identical answer logs.</item>
/// </list>
/// The test cards are normal monsters given a script here (no card data changes); nothing is drawn.
/// </summary>
public static class CpuLoopTest
{
    private const uint Stone = 13039848, HydraViper = 37869028, DupeFrog = 46239604, GhostGardna = 59965151, SummonedSkull = 70781052,
        Sakuretsu = 56120475, GeminiElf = 69140098, MetalReflectSlime = 26905245, Mobius = 4929256, PantherWarrior = 42035044,
        Colosseum = 32391631, AssaultCarrier = 56790702, Gearfried = 423705, Falcon = 82199284, Alba = 93053159, ThoughtRuler = 70780151,
        InsectQueen = 91512835, Sangan = 26202165, BulletTrain = 52481437, MightyStriker = 32480825, NashKnight = 34876719 /* Aqua Xyz, 1,700 ATK */,
        SelfTribute = 11091375 /* Luster Dragon, given an attack cost that may Tribute any monster, itself included */,
        Bouncer = 91152256 /* Celtic Guardian, given an attack cost that never pays */,
        Activator = 15025844 /* Mystical Elf, given a Battle Phase quick effect whose activation asks a select-unselect first */,
        BattleEnder = 32452818 /* Beaver Warrior, given a select-unselect at the end of its controller's Battle Phase, no chain */;

    /// <summary>DUEL_ATTACK_FIRST_TURN (ocgapi_constants.h): the first player may attack on turn 1.</summary>
    private const ulong AttackFirstTurn = 0x02;

    /// <summary>A set-board case's step limit: a normal turn here takes under 100 steps; a loop runs out.</summary>
    private const int CaseSteps = 400;

    // Pools 36 and 45 of c2008's vault (seed 2008, builder sealed-2): Main | Extra.
    private const string Deck36 = "3431737x1 11232355x1 13821299x1 14730606x1 15175429x1 22754505x1 23323812x1 24025620x1 32441317x2 35480699x1 39703254x1 40225398x1 41234315x1 42079445x1 49003716x2 52286175x1 58453942x1 59965151x2 60410769x2 64160836x1 70050374x1 71645242x1 75937826x1 77229910x1 80769747x1 80885324x1 82116191x1 83903521x2 84824601x1 84847656x3 88341502x1 89493368x1 97904474x1 |";
    private const string Deck45 = "3431737x1 5973663x1 11232355x2 14613029x1 14730606x2 18960169x1 24025620x2 28124263x2 28284902x1 32441317x1 42079445x1 43642620x1 48381268x1 53291093x1 57731460x3 58453942x1 59575539x3 66331855x2 70423794x1 71645242x1 76384284x2 77229910x1 80723580x1 80769747x2 83239739x1 89493368x2 91607976x1 93912845x1 | 43385557x1 70780151x2 73580471x1";

    private static readonly Dictionary<uint, string> TestScripts = new()
    {
        [SelfTribute] = @"local s,id=GetID()
function s.initial_effect(c)
	local e1=Effect.CreateEffect(c)
	e1:SetType(EFFECT_TYPE_SINGLE)
	e1:SetCode(EFFECT_ATTACK_COST)
	e1:SetCost(function(e,c,tp) return Duel.CheckReleaseGroup(tp,nil,1,nil) end)
	e1:SetOperation(function(e,tp,eg,ep,ev,re,r,rp)
		if Duel.IsAttackCostPaid()~=2 then
			Duel.Hint(HINT_SELECTMSG,tp,HINTMSG_RELEASE)
			local tc=Duel.GetReleaseGroup(tp):SelectUnselect(Group.CreateGroup(),tp,Duel.IsAttackCostPaid()==0,Duel.IsAttackCostPaid()==0)
			if tc then Duel.Release(tc,REASON_COST) Duel.AttackCostPaid() else Duel.AttackCostPaid(2) end
		end
	end)
	c:RegisterEffect(e1)
end
",
        [Bouncer] = @"local s,id=GetID()
function s.initial_effect(c)
	local e1=Effect.CreateEffect(c)
	e1:SetType(EFFECT_TYPE_SINGLE)
	e1:SetCode(EFFECT_ATTACK_COST)
	e1:SetCost(function(e,c,tp) return true end)
	e1:SetOperation(function(e,tp,eg,ep,ev,re,r,rp) end)
	c:RegisterEffect(e1)
end
",
        [Activator] = @"local s,id=GetID()
function s.initial_effect(c)
	local e1=Effect.CreateEffect(c)
	e1:SetType(EFFECT_TYPE_QUICK_O)
	e1:SetCode(EVENT_FREE_CHAIN)
	e1:SetRange(LOCATION_MZONE)
	e1:SetCountLimit(1)
	e1:SetCondition(function(e,tp) return Duel.IsBattlePhase() and Duel.GetTurnPlayer()==tp end)
	e1:SetOperation(function(e,tp,eg,ep,ev,re,r,rp) end)
	c:RegisterEffect(e1)
	local e2=Effect.CreateEffect(c)
	e2:SetType(EFFECT_TYPE_FIELD)
	e2:SetCode(EFFECT_ACTIVATE_COST)
	e2:SetRange(LOCATION_MZONE)
	e2:SetProperty(EFFECT_FLAG_PLAYER_TARGET)
	e2:SetTargetRange(1,0)
	e2:SetCost(function(e,te,tp) return true end)
	e2:SetTarget(function(e,te,tp) return te:GetHandler()==e:GetHandler() end)
	e2:SetOperation(function(e,tp,eg,ep,ev,re,r,rp)
		Duel.Hint(HINT_SELECTMSG,tp,HINTMSG_RELEASE)
		Duel.GetFieldGroup(tp,LOCATION_MZONE,0):SelectUnselect(Group.CreateGroup(),tp,true,true,1,1)
	end)
	c:RegisterEffect(e2)
end
",
        [BattleEnder] = @"local s,id=GetID()
function s.initial_effect(c)
	local e1=Effect.CreateEffect(c)
	e1:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS)
	e1:SetCode(EVENT_PHASE+PHASE_BATTLE)
	e1:SetRange(LOCATION_MZONE)
	e1:SetCountLimit(1)
	e1:SetCondition(function(e,tp) return Duel.GetTurnPlayer()==tp end)
	e1:SetOperation(function(e,tp,eg,ep,ev,re,r,rp)
		Duel.Hint(HINT_SELECTMSG,tp,HINTMSG_RELEASE)
		Duel.GetFieldGroup(tp,LOCATION_MZONE,0):SelectUnselect(Group.CreateGroup(),tp,true,true,1,1)
	end)
	c:RegisterEffect(e1)
end
",
    };

    /// <summary>The real scripts, with the test cards' scripts in front.</summary>
    private sealed class TestScriptProvider : IScriptProvider
    {
        private readonly IScriptProvider _inner;
        public TestScriptProvider(IScriptProvider inner) { _inner = inner; }
        public byte[]? Load(string name)
        {
            foreach (var (code, text) in TestScripts)
                if (name.EndsWith($"c{code}.lua", StringComparison.Ordinal)) return Encoding.UTF8.GetBytes(text);
            return _inner.Load(name);
        }
    }

    /// <summary>A CPU with a few answers of the test's own (noted on the context, as SmartDuelist notes its own).</summary>
    private sealed class Scripted : IDuelist
    {
        private readonly IDuelist _inner;
        private readonly DuelContext _ctx;
        private readonly Func<Prompt, byte[]?> _own;
        public Scripted(IDuelist inner, DuelContext ctx, Func<Prompt, byte[]?> own) { _inner = inner; _ctx = ctx; _own = own; }
        public void OnPhaseChanged() => _inner.OnPhaseChanged();
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (attempt == 0 && _own(prompt) is byte[] mine)
            {
                _ctx.NoteAnswer(prompt, mine);
                return mine;
            }
            return _inner.Respond(prompt, attempt);
        }
    }

    /// <summary>What a set-board case saw: the log (bot decisions and the narrator), the attack messages, the planner.</summary>
    private sealed class Seen
    {
        public readonly List<string> Log = new();
        public readonly List<(uint attacker, uint target)> Attacks = new();
        public TurnPlanner? Planner;
        public Duel? Duel;
        public DuelContext? Context;
        /// <summary>The defender's (seat 0's) LP.</summary>
        public int DefenderLp => Context!.Board.Players[0].LifePoints;
        public bool OnField(uint code) => Duel!.QueryLocation(1, Location.MZone).Any(c => c?.Code == code);
        public bool Said(string text) => Log.Any(l => l.Contains(text));
    }

    private sealed record Case(string Name, string[] Guards, PlacedCard[] Setup, bool Planner, Func<Seen, string?> Expect,
        Func<DuelContext, Func<Prompt, byte[]?>>? Cpu = null, Func<DuelContext, Func<Prompt, byte[]?>>? Defender = null,
        double Skill = 1.0, uint Lp = 8000, double Aggression = 0.5);

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string[]? args = null)
    {
        var broken = new HashSet<string>();
        for (int i = 0; args != null && i < args.Length; i++)
            if (args[i] == "--break" && i + 1 < args.Length) foreach (var b in args[++i].Split(',')) broken.Add(b.Trim());
        var unknown = broken.Where(b => !CpuLoopBreaks.Names.Contains(b)).ToList();
        if (unknown.Count > 0) { Console.WriteLine($"--break: unknown rule(s) {string.Join(", ", unknown)} (known: {string.Join(", ", CpuLoopBreaks.Names)})"); return 2; }
        foreach (var b in CpuLoopBreaks.Names) CpuLoopBreaks.Set(b, broken.Contains(b));
        if (broken.Count > 0) Console.WriteLine($"--cpu-loop-test with these rules broken: {string.Join(", ", broken)} (the cases that guard them must FAIL)");
        scripts = new TestScriptProvider(scripts);
        try { return RunCases(cards, scripts); }
        finally { foreach (var b in CpuLoopBreaks.Names) CpuLoopBreaks.Set(b, false); }
    }

    private static int RunCases(ICardDataProvider cards, IScriptProvider scripts)
    {
        int bad = 0;
        // The CPU is seat 1 and goes first (may attack on turn 1); seat 0 defends.
        var hydra = new[] { new PlacedCard(1, HydraViper, Location.MZone, 2), new PlacedCard(1, DupeFrog, Location.MZone, 1) };
        string? HydraPaid(Seen s) =>
            !s.Attacks.Any(a => a.attacker == HydraViper) ? "Hydra Viper never attacked"
            : s.Duel!.QueryLocation(1, Location.MZone).Any(c => c?.Code == DupeFrog) ? "Dupe Frog is still on the field"
            : !s.Said("pays the attack's cost with Dupe Frog") ? "no \"pays the attack's cost with Dupe Frog\"" : null;
        string? Planned(Seen s, string? first)
        {
            if (first != null) return first;
            var p = s.Planner!;
            if (p.Decisions == 0 || p.Rollouts == 0) return $"the planner didn't plan ({p.Decisions} decisions, {p.Rollouts} rollouts)";
            if (TurnPlanner.PeakConcurrentRollouts < 2) return $"the rollouts never ran side by side (at most {TurnPlanner.PeakConcurrentRollouts} at once)";
            return null;
        }
        var gardnas = new[]
        {
            new PlacedCard(1, SummonedSkull, Location.MZone, 2),
            new PlacedCard(0, GhostGardna, Location.MZone, 1), new PlacedCard(0, GhostGardna, Location.MZone, 3),
        };
        string? SkullAttacked(Seen s) => s.Attacks.Any(a => a.attacker == SummonedSkull) ? null : "Summoned Skull never attacked";

        // The replay: Skull attacks Gemini Elf; Ghost Gardna takes the attack; Metal Reflect Slime joins the field, so the attack is
        // offered again; Skull picks Gemini Elf again, and Ghost Gardna may take it again.
        var replay = new[]
        {
            new PlacedCard(1, SummonedSkull, Location.MZone, 2),
            new PlacedCard(0, GhostGardna, Location.MZone, 1), new PlacedCard(0, GeminiElf, Location.MZone, 3),
            new PlacedCard(0, MetalReflectSlime, Location.SZone, 0, Position.FaceDownDefense),
        };
        Func<Prompt, byte[]?> PickElf(DuelContext ctx) => prompt =>
            prompt is SelectCardPrompt sc && sc.Player == 1 && ctx.PromptHint[1] == DuelContext.HintAttackTarget
            && sc.Cards.FindIndex(c => c.Code == GeminiElf) is var elf && elf >= 0 ? Responses.Cards(new[] { elf }) : null;
        Func<Prompt, byte[]?> SlimeAfterRedirect(DuelContext ctx)
        {
            bool used = false;
            return prompt =>
            {
                if (used || prompt is not ChainPrompt cp || cp.Player != 0 || ctx.Chain.Count != 0) return null;
                if (!(ctx.Battle is var (_, target)) || target is not CardRef t || t.Controller != 0 || t.Sequence != 1) return null; // Gardna has the attack
                int slime = cp.Chains.FindIndex(c => c.Card.Code == MetalReflectSlime);
                if (slime < 0) return null;
                used = true;
                return Responses.Int32(slime);
            };
        }
        string? GardnaTwice(Seen s)
        {
            int redirects = s.Attacks.Count(a => a.target == GhostGardna);
            if (!s.Said("Metal Reflect Slime")) return "Metal Reflect Slime never joined the field";
            return redirects >= 2 ? null : $"Ghost Gardna took the attack {redirects} time(s), not again after the replay";
        }

        // Not an attack: the menu answered another way.
        Func<Prompt, byte[]?> ActivateFromMenu(DuelContext ctx)
        {
            bool done = false;
            return prompt =>
            {
                // Its chance at the start of the Battle Phase is passed: the card is activated from the menu.
                if (!done && prompt is ChainPrompt cp && cp.Player == 1 && !cp.Forced && cp.Chains.Any(o => o.Card.Code == Activator))
                    return Responses.NoChain();
                if (done || prompt is not BattlePrompt bp || bp.Player != 1) return null;
                int at = bp.Activatable.FindIndex(o => o.Card.Code == Activator);
                if (at < 0) return null;
                done = true;
                return Responses.Battle(BattleAction.Activate, at);
            };
        }
        Func<Prompt, byte[]?> Main2FromMenu(DuelContext ctx) => prompt =>
            prompt is BattlePrompt bp && bp.Player == 1 && bp.CanMain2 ? Responses.Battle(BattleAction.ToMain2) : null;
        string? NoCostPaid(Seen s) =>
            !s.Said("[sel]") ? "the test card's select-unselect never came"
            : s.Said("pays the attack's cost") ? "the CPU paid \"the attack's cost\" for a selection that wasn't one" : null;

        var cases = new[]
        {
            new Case("pays Hydra Viper's attack cost (Dupe Frog) and attacks (the bot)", new[] { "pay" }, hydra, false, HydraPaid),
            new Case("pays Hydra Viper's attack cost (Dupe Frog) and attacks (the planner)", new[] { "pay" }, hydra, true, s => Planned(s, HydraPaid(s))),
            new Case("pays Hydra Viper's cost after Summoned Skull's attack was called off (Sakuretsu Armor)", new[] { "battle" },
                new[]
                {
                    new PlacedCard(1, SummonedSkull, Location.MZone, 0), hydra[0], hydra[1],
                    new PlacedCard(0, Sakuretsu, Location.SZone, 0, Position.FaceDownDefense),
                }, false,
                s => !s.Said("Sakuretsu Armor") ? "Sakuretsu Armor was never activated" : HydraPaid(s)),
            new Case("attacks into two Ghost Gardnas and the battle ends (the bot)", new[] { "repeat" }, gardnas, false, SkullAttacked),
            new Case("attacks into two Ghost Gardnas and the battle ends (the planner)", new[] { "repeat" }, gardnas, true, s => Planned(s, SkullAttacked(s))),
            new Case("lets Ghost Gardna take the attack again after a replay", new[] { "replay", "battle" }, replay, false, GardnaTwice,
                Cpu: PickElf, Defender: SlimeAfterRedirect),
            new Case("activates a card from the Battle Phase menu and doesn't treat its selection as an attack's cost", new[] { "answer" },
                new[] { new PlacedCard(1, Activator, Location.MZone, 2), new PlacedCard(1, Stone, Location.MZone, 1) }, false,
                NoCostPaid, Cpu: ActivateFromMenu),
            new Case("goes to Main Phase 2 and doesn't treat the end-of-Battle-Phase selection as an attack's cost", new[] { "answer" },
                new[] { new PlacedCard(1, BattleEnder, Location.MZone, 2), new PlacedCard(1, Stone, Location.MZone, 1) }, false,
                NoCostPaid, Cpu: Main2FromMenu),
            new Case("stops declaring an attack that is taken back each time (the bounce guard)", new[] { "bounce" },
                new[] { new PlacedCard(1, Bouncer, Location.MZone, 2) }, false,
                s => s.Said("doesn't declare the attack with Celtic Guardian again") ? null : "the bounce guard never spoke"),
        };
        // JAK-124: the plain bot (skill 0.7, no planner) weighs what an attack's cost takes.
        const double Plain = 0.7;
        // The weigh rows: --break weigh (always pay) makes the Mobius rows fail; they also fail on the build before JAK-124.
        var weigh = new[] { "weigh", "pay" };
        var payOnly = new[] { "pay" };
        var hydraMobius = new[] { new PlacedCard(1, HydraViper, Location.MZone, 2), new PlacedCard(1, Mobius, Location.MZone, 1) };
        var pantherMobius = new[] { new PlacedCard(1, PantherWarrior, Location.MZone, 2), new PlacedCard(1, Mobius, Location.MZone, 1) };
        string? KeepsMobius(Seen s, uint attacker, string name) =>
            !s.Attacks.Any(a => a.attacker == Mobius) ? "Mobius never attacked"
            : s.Attacks.Any(a => a.attacker == attacker) ? $"{name} attacked (it paid with Mobius)"
            : !s.OnField(Mobius) ? "Mobius is gone"
            : s.DefenderLp != 8000 - 2400 ? $"the defender has {s.DefenderLp} LP, not 5600"
            : !s.Said($"calls off the attack with {name}: doesn't pay its cost") ? $"no \"calls off the attack with {name}: doesn't pay its cost\"" : null;
        string? Lethal(Seen s) =>
            !s.Attacks.Any(a => a.attacker == HydraViper) ? "Hydra Viper never attacked"
            : s.OnField(Mobius) ? "Mobius is still on the field"
            : !s.Said("pays the attack's cost with Mobius") ? "no \"pays the attack's cost with Mobius\""
            : s.DefenderLp > 0 ? $"the defender still has {s.DefenderLp} LP" : null;
        var costCases = new[]
        {
            new Case("(skill 0.7) doesn't Tribute Mobius for Hydra Viper's 1,800 damage (8,000 LP)", weigh, hydraMobius, false,
                s => KeepsMobius(s, HydraViper, "Hydra Viper"), Skill: Plain),
            new Case("(skill 0.7) doesn't Tribute Mobius for Panther Warrior's 2,000 damage (8,000 LP)", weigh, pantherMobius, false,
                s => KeepsMobius(s, PantherWarrior, "Panther Warrior"), Skill: Plain),
            new Case("(skill 0.7) Tributes Mobius for Hydra Viper's lethal attack (4,000 LP)", payOnly, hydraMobius, false, Lethal,
                Skill: Plain, Lp: 4000),
            new Case("(skill 0.7) pays Hydra Viper's attack cost (Dupe Frog) and attacks", payOnly, hydra, false, HydraPaid, Skill: Plain),
            new Case("(skill 0.7) doesn't Tribute its attacker to its own attack cost", new[] { "JAK-124", "pay" },
                new[] { new PlacedCard(1, SelfTribute, Location.MZone, 2) }, false,
                s => !s.OnField(SelfTribute) ? "Luster Dragon Tributed itself"
                    : s.Said("pays the attack's cost") ? "it paid the attack's cost"
                    : !s.Said("calls off the attack with Luster Dragon: doesn't pay its cost (only Luster Dragon itself") ? "no \"calls off the attack with Luster Dragon ... only Luster Dragon itself\"" : null,
                Skill: Plain),
            new Case("(skill 1.0, no planner) names an attacker that paid with itself in the bounce guard's line", new[] { "JAK-124", "pay", "bounce" },
                new[] { new PlacedCard(1, SelfTribute, Location.MZone, 2) }, false,
                s => s.Said("doesn't declare the attack with 0 again") ? "the line says \"with 0\""
                    : !s.Said("doesn't declare the attack with Luster Dragon (it has left the field) again") ? "no \"doesn't declare the attack with Luster Dragon (it has left the field) again\"" : null),
        };
        // JAK-124's review: the CPU declines a cost only when it is sure the trade is bad; otherwise it pays as before.
        string? Attacked(Seen s, uint attacker, string name, int lp) =>
            !s.Attacks.Any(a => a.attacker == attacker) ? $"{name} never attacked"
            : s.DefenderLp != lp ? $"the defender has {s.DefenderLp} LP, not {lp}"
            : s.Said("calls off the attack") ? "it called an attack off" : null;
        var sure = new[] { "JAK-124 review" };
        var reviewCases = new[]
        {
            new Case("(skill 0.7) pays Hydra Viper's cost under Savage Colosseum (a forced attack) and the turn ends", new[] { "forced" },
                new[] { hydraMobius[0], hydraMobius[1], new PlacedCard(1, Colosseum, Location.SZone, 5) }, false,
                s => !s.Attacks.Any(a => a.attacker == HydraViper) ? "Hydra Viper never attacked" : s.OnField(Mobius) ? "Mobius is still on the field" : null,
                Skill: Plain),
            new Case("(skill 0.7) Gearfried attacks, then Panther Warrior Tributes it for lethal (3,500 LP)", new[] { "turnlong", "weigh" },
                new[] { new PlacedCard(1, PantherWarrior, Location.MZone, 2), new PlacedCard(1, Gearfried, Location.MZone, 1) }, false,
                s => s.DefenderLp > 0 ? $"the defender still has {s.DefenderLp} LP" : !s.Attacks.Any(a => a.attacker == PantherWarrior) ? "Panther Warrior never attacked" : null,
                Skill: Plain, Lp: 3500),
            new Case("(skill 0.7) pays Hydra Viper's cost (Dupe Frog) against a face-down Gemini Elf and destroys it", sure,
                new[] { hydra[0], hydra[1], new PlacedCard(0, GeminiElf, Location.MZone, 2, Position.FaceDownDefense) }, false,
                s => !s.Attacks.Any(a => a.attacker == HydraViper) ? "Hydra Viper never attacked"
                    : s.Duel!.QueryLocation(0, Location.MZone).Any(c => c?.Code == GeminiElf) ? "Gemini Elf is still there" : null,
                Skill: Plain),
            new Case("(skill 0.7) banishes Summoned Skull from the GY for D.D. Assault Carrier's 2,500", sure,
                new[] { new PlacedCard(1, AssaultCarrier, Location.MZone, 2), new PlacedCard(1, SummonedSkull, Location.Grave, 0) }, false,
                s => Attacked(s, AssaultCarrier, "D.D. Assault Carrier", 8000 - 2500), Skill: Plain),
            new Case("(skill 0.7) returns Mobius to the hand for Mist Valley Falcon's 2,000 (the card isn't lost)", sure,
                new[] { new PlacedCard(1, Falcon, Location.MZone, 2), new PlacedCard(1, Mobius, Location.MZone, 1) }, false,
                s => Attacked(s, Falcon, "Mist Valley Falcon", 8000 - 2400 - 2000), Skill: Plain),
            new Case("(skill 0.7) sends an Extra Deck monster for Alba System Dogmatikalamity's 4,500", sure,
                new[] { new PlacedCard(1, Alba, Location.MZone, 2), new PlacedCard(1, ThoughtRuler, Location.Extra, 0) }, false,
                s => Attacked(s, Alba, "Alba System Dogmatikalamity", 8000 - 4500), Skill: Plain),
            new Case("(skill 0.7) Tributes a Giant Soldier of Stone for Insect Queen's attack", sure,
                new[] { new PlacedCard(1, InsectQueen, Location.MZone, 2), new PlacedCard(1, Stone, Location.MZone, 1, Position.FaceUpDefense) }, false,
                s => !s.Attacks.Any(a => a.attacker == InsectQueen) ? "Insect Queen never attacked" : s.OnField(Stone) ? "the Stone is still there" : null, Skill: Plain),
            new Case("(skill 0.7) pays both cards of Super Express Bullet Train's cost and attacks", sure,
                new[] { new PlacedCard(1, BulletTrain, Location.MZone, 2), new PlacedCard(1, Stone, Location.MZone, 1, Position.FaceUpDefense),
                        new PlacedCard(1, Stone, Location.MZone, 3, Position.FaceUpDefense) }, false,
                s => !s.Attacks.Any(a => a.attacker == BulletTrain) ? "Super Express Bullet Train never attacked"
                    : s.OnField(Stone) ? "a Stone is still there" : s.DefenderLp != 8000 - 1300 - 1300 - 3000 ? $"the defender has {s.DefenderLp} LP" : null, Skill: Plain),
        };
        // JAK-124's test pass: wordings, the lethal sum, a Spell/Trap as the cost, the two-card cost at skill 1.0.
        var hydraNash = new[]
        {
            new PlacedCard(1, HydraViper, Location.MZone, 2), new PlacedCard(1, NashKnight, Location.MZone, 1),
            new PlacedCard(1, Stone, Location.MZone, 3),
        };
        var passCases = new[]
        {
            new Case("(skill 0.7) Tributes T.G. Mighty Striker for Panther Warrior (it gains from going: \"sent from your Monster Zone to the GY\")", sure,
                new[] { new PlacedCard(1, PantherWarrior, Location.MZone, 2), new PlacedCard(1, MightyStriker, Location.MZone, 1) }, false,
                s => !s.Attacks.Any(a => a.attacker == PantherWarrior) ? "Panther Warrior never attacked" : s.OnField(MightyStriker) ? "Mighty Striker is still there"
                    : s.Said("calls off the attack") ? "it called an attack off" : null, Skill: Plain),
            new Case("(skill 0.7) Hydra Viper, first to attack, Tributes N.As.H. Knight: lethal with the Stone's 1,300 (3,100 LP)", new[] { "sum" }, hydraNash, false,
                s => s.Attacks.FirstOrDefault().attacker != HydraViper ? "Hydra Viper wasn't the first to attack"
                    : s.DefenderLp > 0 ? $"the defender still has {s.DefenderLp} LP" : null, Skill: Plain, Lp: 3100),
            // 1 short at its first declaration: it keeps the Knight then; once the Knight and the Stone have attacked, Hydra
            // Viper is weighed again and Tributes the Knight for the last 101 (the call-off lasts only until another attack).
            new Case("(skill 0.7) Hydra Viper keeps N.As.H. Knight at first when it falls 1 short with the Stone (3,101 LP)", new[] { "JAK-124" }, hydraNash, false,
                s => s.Log.FirstOrDefault(l => l.Contains("Hydra Viper") && (l.Contains("pays the attack's cost") || l.Contains("calls off the attack"))) is not string first
                        ? "Hydra Viper's cost was never weighed"
                    : !first.Contains("calls off the attack with Hydra Viper") ? "its first declaration paid: " + first
                    : s.Attacks.FirstOrDefault().attacker == HydraViper ? "Hydra Viper attacked first"
                    : s.DefenderLp > 0 ? $"the defender still has {s.DefenderLp} LP (no lethal after the others attacked)" : null, Skill: Plain, Lp: 3101),
            new Case("(skill 0.7) doesn't send Mobius and a set Sakuretsu Armor for Super Express Bullet Train's 3,000", new[] { "weigh" },
                new[] { new PlacedCard(1, BulletTrain, Location.MZone, 2), new PlacedCard(1, Mobius, Location.MZone, 1),
                        new PlacedCard(1, Sakuretsu, Location.SZone, 0, Position.FaceDownDefense) }, false,
                s => s.Attacks.Any(a => a.attacker == BulletTrain) ? "Super Express Bullet Train attacked"
                    : !s.OnField(Mobius) ? "Mobius is gone"
                    : !s.Duel!.QueryLocation(1, Location.SZone).Any(c => c?.Code == Sakuretsu) ? "Sakuretsu Armor is gone"
                    : !s.Log.Any(l => l.Contains("calls off the attack with Super Express Bullet Train") && l.Contains("Mobius the Frost Monarch") && l.Contains("Sakuretsu Armor"))
                        ? "the call-off didn't price both cards" : null, Skill: Plain),
            new Case("(skill 0.7) sends a Stone and a set Sakuretsu Armor for Super Express Bullet Train's 3,000", sure,
                new[] { new PlacedCard(1, BulletTrain, Location.MZone, 2), new PlacedCard(1, Stone, Location.MZone, 1, Position.FaceUpDefense),
                        new PlacedCard(1, Sakuretsu, Location.SZone, 0, Position.FaceDownDefense) }, false,
                s => !s.Attacks.Any(a => a.attacker == BulletTrain) ? "Super Express Bullet Train never attacked"
                    : s.OnField(Stone) ? "the Stone is still there"
                    : s.Duel!.QueryLocation(1, Location.SZone).Any(c => c?.Code == Sakuretsu) ? "Sakuretsu Armor is still there" : null, Skill: Plain),
        };
        // JAK-185: with no planner, a cost of several cards waits for the other attacks, takes the cards that are cheapest to
        // lose now, and is weighed at any skill.
        var atOnce = new[] { "atonce" };
        PlacedCard Mine(uint code, uint zone, uint position = Position.FaceUpAttack) => new PlacedCard(1, code, Location.MZone, zone, position);
        PlacedCard Trap(uint code, uint zone) => new PlacedCard(1, code, Location.SZone, zone, Position.FaceDownDefense);
        bool HasTrap(Seen s, uint code) => s.Duel!.QueryLocation(1, Location.SZone).Any(c => c?.Code == code);
        string Order(Seen s) => string.Join(", ", s.Attacks.Select(a => cards.Get(a.attacker)?.Name ?? a.attacker.ToString()));
        string? Attacks(Seen s, int lp, params uint[] order) =>
            !s.Attacks.Select(a => a.attacker).SequenceEqual(order) ? $"the attacks were: {Order(s)}"
            : s.DefenderLp != lp ? $"the defender has {s.DefenderLp} LP, not {lp}" : null;
        var severalCases = new List<Case>();
        foreach (var skill in new[] { 1.0, Plain })
        {
            string who = skill == Plain ? "(skill 0.7)" : "(skill 1.0, no planner)";
            severalCases.Add(new Case($"{who} attacks with both Stones, then sends them for Super Express Bullet Train's 3,000 (2,400 LP left)", atOnce,
                new[] { Mine(BulletTrain, 2), Mine(Stone, 1), Mine(Stone, 3) }, false,
                s => Attacks(s, 8000 - 1300 - 1300 - 3000, Stone, Stone, BulletTrain) ?? (s.OnField(Stone) ? "a Stone is still there" : null), Skill: skill));
            severalCases.Add(new Case($"{who} sends two monsters that have attacked, not its set Traps, for Super Express Bullet Train", atOnce,
                new[] { Mine(BulletTrain, 2), Mine(GeminiElf, 1), Mine(Stone, 3), Trap(Sakuretsu, 0), Trap(MetalReflectSlime, 1) }, false,
                s => Attacks(s, 8000 - 1900 - 1300 - 3000, GeminiElf, Stone, BulletTrain), Skill: skill));
            severalCases.Add(new Case($"{who} two Super Express Bullet Trains don't wait for each other", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(BulletTrain, 4), Mine(Stone, 1), Mine(Stone, 3) }, false,
                s => Attacks(s, 8000 - 1300 - 1300 - 3000, Stone, Stone, BulletTrain), Skill: skill));
        }
        severalCases.AddRange(new[]
        {
            new Case("(skill 1.0, no planner) doesn't send Mobius and a set Sakuretsu Armor for Super Express Bullet Train's 3,000", new[] { "atonce", "weigh" },
                new[] { Mine(BulletTrain, 2), Mine(Mobius, 1), Trap(Sakuretsu, 0) }, false,
                s => Attacks(s, 8000 - 2400, Mobius) ?? (!s.OnField(Mobius) ? "Mobius is gone" : !HasTrap(s, Sakuretsu) ? "Sakuretsu Armor is gone" : null)),
            new Case("(skill 1.0, no planner) sends both Stones at once when Super Express Bullet Train wins by itself (3,000 LP)", new[] { "pay" },
                new[] { Mine(BulletTrain, 2), Mine(Stone, 1), Mine(Stone, 3) }, false,
                s => s.Attacks.FirstOrDefault().attacker != BulletTrain ? $"the attacks were: {Order(s)}"
                    : s.DefenderLp > 0 ? $"the defender still has {s.DefenderLp} LP" : null, Lp: 3000),
            new Case("(skill 1.0, no planner) sends its set Traps for Super Express Bullet Train to clear the way, so the Stone can attack too", atOnce,
                new[] { Mine(BulletTrain, 2), Mine(Stone, 1), Trap(Sakuretsu, 0), Trap(MetalReflectSlime, 1), new PlacedCard(0, SummonedSkull, Location.MZone, 2) }, false,
                s => Attacks(s, 8000 - 500 - 1300, BulletTrain, Stone)),
            new Case("(skill 1.0, no planner) Panther Warrior doesn't Tribute Super Express Bullet Train before it has attacked", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(PantherWarrior, 1), Trap(Sakuretsu, 0), Trap(Sakuretsu, 1) }, false,
                s => Attacks(s, 8000 - 3000 - 2000, BulletTrain, PantherWarrior)),
            new Case("(skill 1.0, no planner, aggression 0.7) lets Super Express Bullet Train clear a Gemini Elf its own Elf would trade with", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(GeminiElf, 1), Trap(Sakuretsu, 0), Trap(MetalReflectSlime, 1), new PlacedCard(0, GeminiElf, Location.MZone, 2) }, false,
                s => Attacks(s, 8000 - 1100 - 1900, BulletTrain, GeminiElf) ?? (s.OnField(GeminiElf) ? null : "our Gemini Elf is gone"), Aggression: 0.7),
            new Case("(skill 1.0, no planner) counts the attack Super Express Bullet Train opens for Gemini Elf in its price", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(GeminiElf, 1), Trap(Sakuretsu, 0), Trap(MetalReflectSlime, 1), new PlacedCard(0, GeminiElf, Location.MZone, 2) }, false,
                s => Attacks(s, 8000 - 1100 - 1900, BulletTrain, GeminiElf)),
            new Case("(skill 1.0, no planner) sends Sangan, which gains from going, before a second Stone", atOnce,
                new[] { Mine(BulletTrain, 2), Mine(Sangan, 0), Mine(Stone, 1), Mine(Stone, 3) }, false,
                s => !s.Attacks.Any(a => a.attacker == BulletTrain) ? "Super Express Bullet Train never attacked"
                    : s.OnField(Sangan) ? "Sangan is still there" : !s.OnField(Stone) ? "both Stones went" : null),
            // The planner chose the attack with its cost paid at once, so its rollouts must pay the same way.
            new Case("keeps both Stones beside Super Express Bullet Train (the planner, as before JAK-185)", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(Stone, 1), Mine(Stone, 3) }, true,
                s => Planned(s, Attacks(s, 8000 - 1300 - 1300, Stone, Stone))),
            new Case("(skill 1.0, no planner) attacks with the Stone, then Super Express Bullet Train, before Panther Warrior can use up what pays for it", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(PantherWarrior, 1), Mine(Stone, 3), Trap(Sakuretsu, 0) }, false,
                s => s.Attacks.Select(a => a.attacker).Take(2).SequenceEqual(new[] { Stone, BulletTrain }) ? null : $"the attacks were: {Order(s)}"),
            new Case("(skill 1.0, no planner) doesn't count a second Super Express Bullet Train's attack in the first one's price", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(BulletTrain, 4), Mine(Mobius, 1), Mine(Mobius, 3), new PlacedCard(0, SummonedSkull, Location.MZone, 2) }, false,
                s => s.Attacks.Count > 0 ? $"the attacks were: {Order(s)}" : null),
            // Its attack is taken back each time (the bounce guard then drops it), so no attack message ever ends the wait.
            new Case("(skill 1.0, no planner) still attacks with Super Express Bullet Train when the attack it waited for never goes ahead", new[] { "JAK-185" },
                new[] { Mine(BulletTrain, 2), Mine(Bouncer, 1), Trap(Sakuretsu, 0), Trap(MetalReflectSlime, 1) }, false,
                s => !s.Said("holds the attack with Super Express Bullet Train: Celtic Guardian attacks") ? "the Train didn't wait for Celtic Guardian"
                    : Attacks(s, 8000 - 3000, BulletTrain)),
        });
        foreach (var c in cases.Concat(costCases).Concat(reviewCases).Concat(passCases).Concat(severalCases)) bad += SetBoard(cards, scripts, c) ? 0 : 1;
        bad += RealDuel(cards, scripts) ? 0 : 1;
        Console.WriteLine(bad == 0 ? "cpu loop test: all passed" : $"cpu loop test: {bad} failed");
        return bad == 0 ? 0 : 1;
    }

    private static bool SetBoard(ICardDataProvider cards, IScriptProvider scripts, Case c)
    {
        var filler = new Deck { Name = "filler" };
        while (filler.Main.Count < 40) filler.Main.Add(Stone);
        var recipe = new DuelRecipe
        {
            Cards = cards, Scripts = scripts, Settings = new DuelSettings { Flags = DuelFlags.ModeMR5 | AttackFirstTurn, Seed = 23, StartingHand = 0, FirstPlayer = 1, StartingLP = c.Lp },
            Deck0 = filler, Deck1 = filler.Clone(),
        };
        recipe.Setup.AddRange(c.Setup);
        using var duel = recipe.Create();
        var context = new DuelContext(duel, cards);
        var answers = new ResponseLog();
        var seen = new Seen { Duel = duel, Context = context };
        var style = new Personality { Name = "CPU", Skill = c.Skill, Aggression = c.Aggression };
        TurnPlanner.PeakConcurrentRollouts = 0;
        if (c.Planner) seen.Planner = new TurnPlanner(recipe, answers, style, () => null);
        IDuelist cpu = new SmartDuelist("CPU", 3, context, s => seen.Log.Add("> " + s), style, null, seen.Planner);
        if (c.Cpu != null) cpu = new Scripted(cpu, context, c.Cpu(context));
        // The defender answers its own optional effects as a CPU does (Ghost Gardna's redirect); it never attacks (turn 1 is the CPU's).
        IDuelist defender = new SmartDuelist("Defender", 4, context, s => seen.Log.Add("> " + s), new Personality { Name = "Defender", Skill = 1.0 });
        if (c.Defender != null) defender = new Scripted(defender, context, c.Defender(context));
        var runner = new DuelRunner(duel, defender, cpu, answers);
        runner.MessageReceived += context.Observe;
        runner.MessageReceived += m =>
        {
            if (m[0] == Msg.SelectUnselectCard && m.Length > 1 && (m[1] & 1) == 1) seen.Log.Add("[sel] the CPU is asked a select-unselect");
            if (m[0] != Msg.Attack) return;
            var r = new MessageReader(m, 1);
            var attacker = r.LocInfo(0);
            var target = r.LocInfo(0);
            uint Code(CardRef at) => (at.Location & Location.MZone) != 0
                ? duel.QueryLocation((byte)(at.Controller & 1), Location.MZone).ElementAtOrDefault((int)at.Sequence)?.Code ?? 0 : 0;
            seen.Attacks.Add((Code(attacker), Code(target)));
        };
        var narrator = new Ygo.Engine.Presentation.DuelNarrator(cards, "Defender", "CPU");
        narrator.Line += l => seen.Log.Add(l.Trim());
        runner.MessageReceived += narrator.Handle;
        string? why;
        bool turnEnded = false;
        int steps = 0;
        try
        {
            // The CPU's turn 1, through its End Phase (turn 2 starting); a loop runs out of steps.
            for (; steps < CaseSteps && runner.Result.Turns <= 1 && runner.Step(); steps++) { }
            turnEnded = runner.Result.Turns > 1 || runner.IsFinished;
            why = turnEnded ? c.Expect(seen) : $"its turn never ended in {CaseSteps} steps";
        }
        catch (InvalidOperationException ex) { seen.Log.Add(ex.Message); why = ex.Message; }
        bool ok = why == null;
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} the CPU {c.Name} [guards: {string.Join(", ", c.Guards)}] ({steps} steps, {runner.Result.Prompts} prompts, "
                          + $"{seen.Attacks.Count} attack messages{(seen.Planner is { } pl ? $", planner {pl.Decisions} decisions, {pl.Rollouts} rollouts, at most {TurnPlanner.PeakConcurrentRollouts} at once" : "")})");
        if (!ok)
        {
            Console.WriteLine("       why: " + why);
            foreach (var line in seen.Log.Where(l => l.Length > 0).TakeLast(10)) Console.WriteLine("       " + line);
        }
        else if (Environment.GetEnvironmentVariable("CPU_LOOP_LOG") == "1")
            foreach (var line in seen.Log.Where(l => l.Length > 0)) Console.WriteLine("       " + line);
        return ok;
    }

    /// <summary>
    /// The c2008 rating duel, as CapsuleRate.Play plays it (two skill 1.0 CPUs with the planner, 6,000 prompts at most), twice:
    /// rollouts eight at a time, then one at a time. Both must end with a winner, with the same answers byte for byte.
    /// </summary>
    private static bool RealDuel(ICardDataProvider cards, IScriptProvider scripts)
    {
        const long seed = 43635830;
        (ResponseLog log, DuelResult result, long rollouts, int peak) Play(int threads)
        {
            int before = TurnPlanner.RolloutThreads;
            TurnPlanner.RolloutThreads = threads;
            TurnPlanner.PeakConcurrentRollouts = 0;
            try
            {
                var recipe = new DuelRecipe
                {
                    Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)seed },
                    Deck0 = ParseDeck(Deck45), Deck1 = ParseDeck(Deck36),
                };
                using var duel = recipe.Create();
                var context = new DuelContext(duel, cards);
                var answers = new ResponseLog();
                var planners = new List<TurnPlanner>();
                IDuelist Bot(int seat)
                {
                    var style = new Personality { Name = $"p{seat}", Skill = 1.0 };
                    var planner = new TurnPlanner(recipe, answers, style, () => null);
                    planners.Add(planner);
                    return new SmartDuelist(style.Name, (int)(seed * 2 + seat), context, null, style, null, planner);
                }
                var runner = new DuelRunner(duel, Bot(0), Bot(1), answers);
                runner.MessageReceived += context.Observe;
                runner.Run(6000);
                return (answers, runner.Result, planners.Sum(p => (long)p.Rollouts), TurnPlanner.PeakConcurrentRollouts);
            }
            finally { TurnPlanner.RolloutThreads = before; }
        }
        string? why = null;
        try
        {
            var wide = Play(8);
            var narrow = Play(1);
            string Show((ResponseLog log, DuelResult result, long rollouts, int peak) p) =>
                $"winner {p.result.Winner}, {p.result.Turns} turns, {p.result.Prompts} prompts, {p.log.Responses.Count} answers, {p.rollouts} rollouts, at most {p.peak} at once";
            Console.WriteLine($"     rollouts 8 at a time: {Show(wide)}");
            Console.WriteLine($"     rollouts 1 at a time: {Show(narrow)}");
            bool same = wide.log.Responses.Count == narrow.log.Responses.Count
                        && wide.log.Responses.Zip(narrow.log.Responses).All(x => x.First.AsSpan().SequenceEqual(x.Second));
            if (wide.result.Winner is not (0 or 1)) why = "no winner (the prompt cap)";
            else if (!same) why = "the answer logs differ between 8 rollouts at a time and 1";
            else if (wide.peak < 2) why = "the rollouts never ran side by side";
            else if (narrow.peak != 1) why = "RolloutThreads 1 still ran rollouts side by side";
        }
        catch (InvalidOperationException ex) { why = ex.Message; }
        Console.WriteLine($"{(why == null ? "ok  " : "FAIL")} the c2008 rating duel (pools 45 v 36, seed {seed}) ends, and its answers are the same "
                          + $"with rollouts 8 at a time and 1 at a time [guards: repeat, the rollout order]{(why == null ? "" : ": " + why)}");
        return why == null;
    }

    /// <summary>A vault deck line's cards: "&lt;id&gt;x&lt;copies&gt; ... | &lt;id&gt;x&lt;copies&gt; ..." (Main | Extra).</summary>
    private static Deck ParseDeck(string text)
    {
        var deck = new Deck { Name = "c2008" };
        var parts = text.Split('|');
        void Add(List<uint> into, string part)
        {
            foreach (var token in part.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var bits = token.Split('x');
                for (int k = 0; k < int.Parse(bits[1]); k++) into.Add(uint.Parse(bits[0]));
            }
        }
        Add(deck.Main, parts[0]);
        if (parts.Length > 1) Add(deck.Extra, parts[1]);
        return deck;
    }
}

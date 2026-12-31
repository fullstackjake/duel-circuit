using System.Diagnostics;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Protocol;

namespace Ygo.Harness;

/// <summary>
/// `--repeat-test`'s staged duels: effects that take others with them when they end. A grant effect gives other cards a clone of an
/// effect and removes the clones when it goes, so a core that walks its effects with an iterator across that removal reads freed
/// memory (the first patches/ygopro-core/0005 did). Each duel plays in a process of its own, with freed memory overwritten where the
/// system's allocator can do that, so a crash is a failed row. `--staged name` plays one here.
/// </summary>
public static partial class RepeatTest
{
    private const uint Moissa = 66736715, ExtraPendulum = 58308221;

    private static readonly (string name, string what, Func<ICardDataProvider, IScriptProvider, (bool ok, string saw)> play)[] Staged =
    {
        ("moissa", "Moissa Knight's extra Pendulum Summon ends with the turn (effects of the cards in each player's Pendulum Zone, at each Main Phase prompt)", MoissaKnight),
        ("extra", "Extra Pendulum's ends with the turn, for the cards in both players' Pendulum Zones (as above)", BothZones),
        ("chain", "an effect granted until a chain ends goes with it (ATK and DEF gained: before, in between, after)", ChainGrant),
        ("oath", "an effect granted by an activation's cost goes when the activation is negated (as above)", CostGrant),
        ("replace", "a card that grants itself an effect loses it, and what came after it, when its effects are replaced (as above)", (c, s) => SelfGrant(c, s, true)),
        ("reset", "and when its effects are reset (as above)", (c, s) => SelfGrant(c, s, false)),
        ("address", "a grant whose effect ended before it takes no newer effect with it (as above)", StaleGrant),
        ("lead", "a lock made by an effect that has ended isn't taken for a newer effect's, which is negated (the lock: before, after)", StaleLock),
        ("related", "a card related to an effect that has ended isn't related to any of 200 newer ones (to the first while it lasts, to the newer ones)", StaleRelation),
        ("again", "a replaced card whose own effects come back while its ATK is being set ends with that ATK (ATK: before, set)", OwnEffectsBack),
        ("reason", "a card still knows the effect that sent it to the Graveyard on the turn before, a clone that has ended", GoneReason),
        ("event", "an event raised as the turn ends still names its effect in the Draw Phase, though that has ended (seen, value, the effect's event)", GoneEventReason),
        ("order", "a quick effect that waits for six events answers them as they happened (each on a chain, which resolves from the last)", WaitingOrder),
        ("majestic", "a copied effect leaves the original its label when the copy ends (the original's label: before, copied, after)", CopiedLabel),
        ("opening", "a quick effect left waiting by the opening draw, which has ended, is dropped before the first turn's own events (what they said)", OpeningLeftover),
        ("tribute", "a Tribute chosen and never made doesn't use the effect that allowed it a turn later, when it has ended (what was said, the cards shown as used)", TributeNotMade),
    };

    private static int StagedRows()
    {
        int failed = 0;
        foreach (var (name, what, _) in Staged)
        {
            var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var arg in new[] { typeof(RepeatTest).Assembly.Location, "--repeat-test", "--staged", name }) start.ArgumentList.Add(arg);
            (start.Environment["MallocScribble"], start.Environment["MallocPreScribble"], start.Environment["MALLOC_PERTURB_"]) = ("1", "1", "85"); // macOS, Linux
            using var child = Process.Start(start)!;
            var errors = child.StandardError.ReadToEndAsync();
            var saw = child.StandardOutput.ReadToEnd().Split('\n').FirstOrDefault(l => l.StartsWith("saw ", StringComparison.Ordinal))?[4..].Trim();
            child.WaitForExit();
            errors.Wait();
            bool ok = child.ExitCode == 0 && saw != null;
            if (!ok) failed++;
            Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} {what}: {saw ?? $"it CRASHED (exit {child.ExitCode})"}");
        }
        return failed;
    }

    /// <summary>`--repeat-test --staged name`: one staged duel in this process.</summary>
    public static int PlayStaged(ICardDataProvider cards, IScriptProvider scripts, string? name)
    {
        var play = Staged.FirstOrDefault(s => s.name == name).play;
        if (play == null)
        {
            Console.WriteLine($"--staged takes one of: {string.Join(", ", Staged.Select(s => s.name))}");
            return 2;
        }
        var (ok, saw) = play(cards, scripts);
        Console.WriteLine($"saw {saw}");
        return ok ? 0 : 1;
    }

    /// <summary>A duel of Normal Monsters and the cards given; `plays` says what to activate in a Main Phase (0: end the turn).</summary>
    private sealed class Stage : IDisposable, IDuelist
    {
        public readonly Duel Duel;
        public readonly List<string> Said = new();
        private readonly DuelRunner _runner;
        private readonly SmartDuelist _bot;
        private readonly Func<int, uint> _plays;
        private readonly Func<int, string> _look;
        private int _turn, _ended;

        /// <summary>The card whose optional effects are used.</summary>
        public uint Uses = Moissa;

        /// <summary>How many cards the core has shown as the one whose effect is used.</summary>
        public int Shown;

        /// <summary>Runs before the duel starts.</summary>
        public string Before { init => Duel.RunLua("before", value); }

        public Stage(ICardDataProvider cards, IScriptProvider scripts, Func<int, string> look, Func<int, uint> plays, bool arena, params PlacedCard[] placed)
        {
            var filler = new Deck { Name = "filler" };
            while (filler.Main.Count < 40) filler.Main.Add(Monster);
            var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = 11, StartingHand = 0, FirstPlayer = 0 }, Deck0 = filler, Deck1 = filler.Clone() };
            foreach (var card in placed) recipe.Setup.Add(card);
            Duel = recipe.Create(arena);
            Duel.Log += (text, _) => Said.Add(text);
            var context = new DuelContext(Duel, cards);
            _bot = new SmartDuelist("staged", 1, context);
            (_look, _plays) = (look, plays);
            _runner = new DuelRunner(Duel, this, this, new ResponseLog());
            _runner.MessageReceived += context.Observe;
            _runner.MessageReceived += m =>
            {
                if (m[0] == Msg.NewTurn) _turn++;
                if (m[0] == Msg.Hint && m[1] == 10) Shown++; // HINT_CARD
            };
        }

        /// <summary>Plays until the Main Phase of the turn given is over. `look` runs (and says something) at each Main Phase prompt.</summary>
        public void To(int turn)
        {
            for (int i = 0; i < 3000 && _ended < turn && _runner.Step(); i++) { }
        }

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            // Every optional effect of Moissa Knight's (or the card set) is used; the bot answers what else is asked.
            if (prompt is ChainPrompt chain) return BitConverter.GetBytes(Math.Max(chain.Forced ? 0 : -1, chain.Chains.FindIndex(c => c.Card.Code == Uses)));
            if (prompt is not IdlePrompt idle) return _bot.Respond(prompt, attempt);
            Duel.RunLua("look", _look(_turn));
            int at = idle.Activatable.FindIndex(c => c.Card.Code == _plays(_turn));
            if (at < 0) _ended = _turn;
            return BitConverter.GetBytes(at < 0 ? 7 : 5 | at << 16);
        }

        public void OnPhaseChanged() => _bot.OnPhaseChanged();
        public void Dispose() => Duel.Dispose();
    }

    private const string ScaleEffects = @"
local function n(p) local c=Duel.GetFieldCard(p,LOCATION_PZONE,0) return c and #{c:GetOwnEffects()} or 0 end
Debug.Message(n(0)..' '..n(1))";

    /// <summary>What `look` said at each Main Phase prompt up to the turn given, and whether it is right.</summary>
    private static (bool, string) Saw(Stage stage, int turn, Func<string[], bool> right)
    {
        stage.To(turn);
        bool ok = false;
        try { ok = right(stage.Said.ToArray()); } catch (IndexOutOfRangeException) { }
        return (ok, string.Join(", ", stage.Said));
    }

    private static (int, int) Gain(string was, string now)
    {
        var (a, b) = (was.Split(' '), now.Split(' '));
        return (int.Parse(b[0]) - int.Parse(a[0]), int.Parse(b[1]) - int.Parse(a[1]));
    }

    private static (bool, string) MoissaKnight(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The second Moissa Knight is the card drawn on turn 3, and is used then.
        using var stage = new Stage(cards, scripts, _ => ScaleEffects, turn => turn == 1 ? Moissa : 0, false,
            new PlacedCard(0, Moissa, Location.Hand), new PlacedCard(0, Moissa, Location.Deck));
        return Saw(stage, 5, x => Gain(x[2], x[3]) == (1, 0) && x[4] == x[2]);
    }

    private static (bool, string) BothZones(ICardDataProvider cards, IScriptProvider scripts)
    {
        using var stage = new Stage(cards, scripts, _ => ScaleEffects, turn => turn < 3 ? Moissa : turn == 3 ? ExtraPendulum : 0, false,
            new PlacedCard(0, Moissa, Location.Hand), new PlacedCard(1, Moissa, Location.Hand), new PlacedCard(0, ExtraPendulum, Location.Hand));
        return Saw(stage, 5, x => Gain(x[4], x[5]) == (1, 1) && x[6] == x[4]);
    }

    private const string Gained = @"
Debug.Message(staged_a:GetAttack()-staged_a:GetBaseAttack()..' '..staged_a:GetDefense()-staged_a:GetBaseDefense())";

    /// <summary>Makes `staged_g`, which grants what `label` makes (+100 ATK) to the monster `staged_a`.</summary>
    private static string Grant(string label, string grant) => $@"
staged_a=Duel.GetFieldCard(0,LOCATION_MZONE,0)
local a=staged_a
local l=Effect.CreateEffect(a) l:SetType(EFFECT_TYPE_SINGLE) l:SetCode(EFFECT_UPDATE_ATTACK) l:SetValue(100) {label}
local g=Effect.CreateEffect(a) g:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_GRANT) g:SetTargetRange(LOCATION_MZONE,0) g:SetTarget(function(e,c) return c==a end) g:SetLabelObject(l)
staged_g=g {grant}";

    private static (bool, string) ChainGrant(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The chain: Lava Golem's damage in its player's Standby Phase.
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? Grant("l:SetReset(RESET_CHAIN)", @"g:SetReset(RESET_CHAIN) Duel.RegisterEffect(g,0)
local w=Effect.CreateEffect(a) w:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) w:SetCode(EVENT_PHASE_START+PHASE_DRAW)
w:SetOperation(function() Debug.Message('granted '..a:GetAttack()-a:GetBaseAttack()) end) Duel.RegisterEffect(w,0)") + Gained : Gained, _ => 0, false,
            new PlacedCard(0, Monster, Location.MZone), new PlacedCard(1, LavaGolem, Location.MZone));
        return Saw(stage, 2, x => string.Join(",", x) == "0 0,granted 100,0 0");
    }

    private static (bool, string) CostGrant(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The activation: an effect of the monster's own in turn 2's Standby Phase.
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local a=Duel.GetFieldCard(0,LOCATION_MZONE,0)
local t=Effect.CreateEffect(a) t:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_TRIGGER_F) t:SetCode(EVENT_PHASE+PHASE_STANDBY) t:SetRange(LOCATION_MZONE) t:SetCountLimit(1)
t:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,chk) if chk==0 then return true end end)
t:SetOperation(function() Debug.Message('resolved') end)
t:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)
if chk==0 then return true end" + Grant("l:SetProperty(EFFECT_FLAG_OATH)", "g:SetProperty(EFFECT_FLAG_OATH) Duel.RegisterEffect(g,0)") + @"
end) a:RegisterEffect(t)
local w=Effect.CreateEffect(a) w:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) w:SetCode(EVENT_CHAIN_ACTIVATING)
w:SetOperation(function(e,tp,eg,ep,ev) Debug.Message('granted '..a:GetAttack()-a:GetBaseAttack()) Duel.NegateActivation(ev) end) Duel.RegisterEffect(w,0)
staged_a=a" + Gained : Gained, _ => 0, false,
            new PlacedCard(0, Monster, Location.MZone));
        return Saw(stage, 2, x => string.Join(",", x) == "0 0,granted 100,0 0");
    }

    private static (bool, string) SelfGrant(ICardDataProvider cards, IScriptProvider scripts, bool replace)
    {
        using var stage = new Stage(cards, scripts, turn => turn == 1
                ? Grant("", "g:SetRange(LOCATION_MZONE) g:SetProperty(EFFECT_FLAG_COPY_INHERIT) g:SetReset(RESET_EVENT+RESETS_STANDARD) a:RegisterEffect(g)") + Gained
                : @"local e=Effect.CreateEffect(staged_a) e:SetType(EFFECT_TYPE_SINGLE) e:SetCode(EFFECT_UPDATE_DEFENSE) e:SetValue(50)
e:SetProperty(EFFECT_FLAG_COPY_INHERIT) e:SetReset(RESET_EVENT+RESETS_STANDARD) staged_a:RegisterEffect(e)" + Gained
                  + (replace ? $"\nstaged_a:ReplaceEffect({LavaGolem},0)" : "\nstaged_a:ResetEffect(RESET_TOGRAVE,RESET_EVENT)") + Gained, _ => 0, false,
            new PlacedCard(0, Monster, Location.MZone));
        return Saw(stage, 2, x => string.Join(",", x) == "0 0,100 50,0 0");
    }

    private static (bool, string) StaleGrant(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The clone ends with turn 1 and is deleted. The effects made on turn 2 get its address, among others.
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? Grant("l:SetReset(RESET_PHASE+PHASE_END)", "Duel.RegisterEffect(g,0)") + Gained
                : @"for i=1,200 do local e=Effect.CreateEffect(staged_a) e:SetType(EFFECT_TYPE_SINGLE) e:SetCode(EFFECT_UPDATE_ATTACK) e:SetValue(1) staged_a:RegisterEffect(e) end" + Gained
                  + "\nstaged_g:Reset()" + Gained, _ => 0, true,
            new PlacedCard(0, Monster, Location.MZone));
        return Saw(stage, 2, x => string.Join(",", x) == "0 0,200 0,200 0");
    }

    private static (bool, string) StaleLock(ICardDataProvider cards, IScriptProvider scripts)
    {
        // A continuous effect makes the lock at the end of turn 1 and ends. Effects made on turn 2 get its address; turn 3 negates them.
        const string locked = "\nDebug.Message(tostring(Duel.IsPlayerAffectedByEffect(0,EFFECT_CANNOT_SUMMON)~=nil))";
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local b=Duel.GetFieldCard(0,LOCATION_MZONE,0) staged_a=b
local g=Effect.CreateEffect(b) g:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) g:SetCode(EVENT_PHASE_START+PHASE_END) g:SetReset(RESET_PHASE+PHASE_END)
g:SetOperation(function() local o=Effect.CreateEffect(b) o:SetType(EFFECT_TYPE_FIELD) o:SetCode(EFFECT_CANNOT_SUMMON) o:SetProperty(EFFECT_FLAG_PLAYER_TARGET+EFFECT_FLAG_OATH)
o:SetTargetRange(1,0) Duel.RegisterEffect(o,0) end) Duel.RegisterEffect(g,0)"
            : turn == 2 ? @"for i=1,60 do local t=Effect.CreateEffect(staged_a) t:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_TRIGGER_F) t:SetCode(EVENT_PHASE+PHASE_STANDBY)
t:SetRange(LOCATION_MZONE) t:SetCountLimit(1) t:SetOperation(function() end) staged_a:RegisterEffect(t,true) end
local n=Effect.CreateEffect(staged_a) n:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) n:SetCode(EVENT_CHAIN_ACTIVATING)
n:SetOperation(function(e,tp,eg,ep,ev) Duel.NegateActivation(ev) end) Duel.RegisterEffect(n,0)" + locked : locked, _ => 0, true,
            new PlacedCard(0, Monster, Location.MZone));
        return Saw(stage, 3, x => string.Join(",", x) == "true,true");
    }

    private static (bool, string) StaleRelation(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The effect is a clone that ends with turn 1. The effects made on turn 2 get its address, among others.
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local a=Duel.GetFieldCard(0,LOCATION_MZONE,0) staged_a=a
local g=Effect.CreateEffect(a) g:SetType(EFFECT_TYPE_FIELD) g:SetCode(EFFECT_CANNOT_SUMMON) g:SetReset(RESET_PHASE+PHASE_END)
local h=g:Clone() Duel.RegisterEffect(h,0) a:CreateEffectRelation(h) Debug.Message(a:IsRelateToEffect(h) and 1 or 0)"
            : @"local n,made=0,{} for i=1,200 do local e=Effect.CreateEffect(staged_a) made[i]=e if staged_a:IsRelateToEffect(e) then n=n+1 end end Debug.Message(n)", _ => 0, true,
            new PlacedCard(0, Monster, Location.MZone));
        return Saw(stage, 2, x => string.Join(",", x) == "1,0");
    }

    private static (bool, string) OwnEffectsBack(ICardDataProvider cards, IScriptProvider scripts)
    {
        // Setting the ATK removes the replacing card's effects, and with the first of them the card's own script runs again.
        const string attack = "\nDebug.Message(a:GetAttack())";
        using var stage = new Stage(cards, scripts, _ => $@"local a=Duel.GetFieldCard(0,LOCATION_MZONE,0)
local function sets(c,code,value) local e=Effect.CreateEffect(c) e:SetType(EFFECT_TYPE_SINGLE) e:SetCode(code) e:SetValue(value) c:RegisterEffect(e) end
c{LavaGolem}.initial_effect=function(c) sets(c,EFFECT_SET_ATTACK,500) end
c{Moissa}.initial_effect=function(c) sets(c,EFFECT_SET_ATTACK,700) sets(c,EFFECT_UPDATE_ATTACK,50) end
a:ReplaceEffect({Moissa},RESET_EVENT+RESETS_STANDARD)" + attack + "\nsets(a,EFFECT_SET_ATTACK_FINAL,5)" + attack, _ => 0, false,
            new PlacedCard(0, LavaGolem, Location.MZone), new PlacedCard(0, Moissa, Location.Grave));
        return Saw(stage, 1, x => string.Join(",", x) == "750,5");
    }

    private static (bool, string) GoneReason(ICardDataProvider cards, IScriptProvider scripts)
    {
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local a=Duel.GetFieldCard(0,LOCATION_MZONE,0) staged_a=a
local g=Effect.CreateEffect(Duel.GetFieldCard(1,LOCATION_MZONE,0)) g:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) g:SetCode(EVENT_PHASE_START+PHASE_END)
g:SetReset(RESET_PHASE+PHASE_END) g:SetOperation(function(e) if e:GetLabel()==1 then Duel.SendtoGrave(a,REASON_EFFECT) end end)
local h=g:Clone() h:SetLabel(1) Duel.RegisterEffect(g,0) Duel.RegisterEffect(h,0)"
            : @"local r=staged_a:GetReasonEffect() Debug.Message(staged_a:IsLocation(LOCATION_GRAVE) and r and r:GetHandler():GetCode() or 'nothing')", _ => 0, false,
            new PlacedCard(0, Monster, Location.MZone), new PlacedCard(1, LavaGolem, Location.MZone));
        return Saw(stage, 2, x => x.Single() == $"{LavaGolem}");
    }

    private static (bool, string) GoneEventReason(ICardDataProvider cards, IScriptProvider scripts)
    {
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local b=Duel.GetFieldCard(0,LOCATION_MZONE,0)
local g=Effect.CreateEffect(b) g:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) g:SetCode(EVENT_TURN_END)
g:SetOperation(function(e) if e:GetLabel()==1 then Duel.RaiseEvent(b,EVENT_CUSTOM+7,e,0,0,0,5) e:Reset() end end)
local h=g:Clone() h:SetLabel(1) Duel.RegisterEffect(g,0) Duel.RegisterEffect(h,0)
local w=Effect.CreateEffect(b) w:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) w:SetCode(EVENT_PHASE_START+PHASE_DRAW)
w:SetOperation(function() local made={} for i=1,60 do made[i]=Effect.CreateEffect(b) end local seen,_,_,value,by=Duel.CheckEvent(EVENT_CUSTOM+7,true)
Debug.Message(tostring(seen)..' '..tostring(value)..' '..(type(by)=='Effect' and by:GetCode()==EVENT_TURN_END and 'turn end' or 'another')) end) Duel.RegisterEffect(w,0)" : "", _ => 0, true,
            new PlacedCard(0, Monster, Location.MZone));
        return Saw(stage, 2, x => string.Join(",", x) == "true 5 turn end");
    }

    private static (bool, string) WaitingOrder(ICardDataProvider cards, IScriptProvider scripts)
    {
        // Groups are freed from the last to the first in between, so the events' own aren't in memory in the order they were made.
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local b=Duel.GetFieldCard(0,LOCATION_MZONE,0) local keep={}
for i=1,300 do keep[i]=Group.CreateGroup() end
local q=Effect.CreateEffect(b) q:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_QUICK_O) q:SetCode(EVENT_CUSTOM+9) q:SetProperty(EFFECT_FLAG_DELAY) q:SetRange(LOCATION_MZONE)
q:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,chk) if chk==0 then return true end end)
q:SetOperation(function(e,tp,eg,ep,ev) Debug.Message(ev) end) b:RegisterEffect(q,true)
local t=Effect.CreateEffect(b) t:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_TRIGGER_F) t:SetCode(EVENT_PHASE+PHASE_STANDBY) t:SetRange(LOCATION_MZONE) t:SetCountLimit(1)
t:SetOperation(function(e,tp) for i=1,6 do for k=(6-i)*50+1,(6-i)*50+50 do keep[k]=nil end for j=1,40000 do local junk={{}} end Duel.RaiseEvent(b,EVENT_CUSTOM+9,e,0,0,0,i) end end) b:RegisterEffect(t,true)" : "", _ => 0, true,
            new PlacedCard(0, LavaGolem, Location.MZone)) { Uses = LavaGolem };
        return Saw(stage, 2, x => string.Join(",", x) == "6,5,4,3,2,1");
    }

    private static (bool, string) CopiedLabel(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The copy ends with the turn. What is made on turn 2 gets its label's place.
        const string label = "\nDebug.Message(staged_m:GetLabelObject()==staged_l and 'its own' or 'another')";
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? $@"local a,b=Duel.GetFieldCard(0,LOCATION_MZONE,0),Duel.GetFieldCard(1,LOCATION_MZONE,0) staged_a=a
c{LavaGolem}.initial_effect=function(c) staged_l=Effect.CreateEffect(c)
staged_m=Effect.CreateEffect(c) staged_m:SetType(EFFECT_TYPE_SINGLE) staged_m:SetProperty(EFFECT_FLAG_CANNOT_DISABLE,EFFECT_FLAG2_MAJESTIC_MUST_COPY) staged_m:SetCode(12345)
staged_m:SetLabelObject(staged_l) c:RegisterEffect(staged_m) end
b:ReplaceEffect({LavaGolem},0)" + label + "\nDuel.MajesticCopy(a,b)" + label
            : "staged_made={} for i=1,60 do staged_made[i]=Effect.CreateEffect(staged_a) end" + label, _ => 0, false,
            new PlacedCard(0, Monster, Location.MZone), new PlacedCard(1, Monster, Location.MZone), new PlacedCard(1, LavaGolem, Location.Grave));
        return Saw(stage, 2, x => string.Join(",", x) == "its own,its own,its own");
    }

    private static (bool, string) OpeningLeftover(ICardDataProvider cards, IScriptProvider scripts)
    {
        // The first turn's event adds an effect made later beside the one that is gone, and the two are put in order. A core that
        // still has the first one there reads freed memory, which only AddressSanitizer shows.
        using var stage = new Stage(cards, scripts, _ => "", _ => 0, false) { Before = @"
local function waits() local q=Effect.GlobalEffect() q:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_QUICK_O) q:SetCode(EVENT_CUSTOM+9) q:SetProperty(EFFECT_FLAG_DELAY) Duel.RegisterEffect(q,0) return q end
local q=waits() waits()
local function on(code,f) local s=Effect.GlobalEffect() s:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) s:SetCode(code) s:SetOperation(f) Duel.RegisterEffect(s,0) end
on(EVENT_STARTUP,function(e) Debug.Message('start') Duel.RaiseEvent(Group.CreateGroup(),EVENT_CUSTOM+9,e,0,0,0,1) q:Reset() end)
on(EVENT_PHASE_START+PHASE_DRAW,function(e) Debug.Message('turn') Duel.RaiseEvent(Group.CreateGroup(),EVENT_CUSTOM+9,e,0,0,0,2) end)" };
        return Saw(stage, 1, x => string.Join(",", x) == "start,turn");
    }

    private static (bool, string) TributeNotMade(ICardDataProvider cards, IScriptProvider scripts)
    {
        using var stage = new Stage(cards, scripts, turn => turn == 1 ? @"local b,c=Duel.GetFieldCard(0,LOCATION_MZONE,0),Duel.GetFieldCard(1,LOCATION_MZONE,0)
local e=Effect.CreateEffect(b) e:SetType(EFFECT_TYPE_FIELD) e:SetCode(EFFECT_EXTRA_RELEASE_NONSUM) e:SetProperty(EFFECT_FLAG_SET_AVAILABLE+EFFECT_FLAG_IGNORE_IMMUNE)
e:SetTargetRange(0,LOCATION_MZONE) e:SetValue(1) e:SetReset(RESET_PHASE+PHASE_END) Duel.RegisterEffect(e,0)
local x=Effect.CreateEffect(b) x:SetType(EFFECT_TYPE_FIELD+EFFECT_TYPE_CONTINUOUS) x:SetCode(EVENT_PHASE+PHASE_END) x:SetCountLimit(1)
x:SetOperation(function() if Duel.GetTurnCount()==1 then Debug.Message('chosen '..#Duel.SelectReleaseGroup(0,function(k) return k==c end,1,1,nil))
elseif Duel.GetTurnCount()==2 then Debug.Message('another made '..Duel.Release(b,REASON_EFFECT)) end end) Duel.RegisterEffect(x,0)" : "", _ => 0, false,
            new PlacedCard(0, Monster, Location.MZone), new PlacedCard(1, Monster, Location.MZone));
        var (ok, saw) = Saw(stage, 3, x => string.Join(",", x) == "chosen 1,another made 1");
        return (ok && stage.Shown == 0, $"{saw}; {stage.Shown} shown");
    }
}

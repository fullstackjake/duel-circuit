using System.Diagnostics;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.AI.Playbooks;
using Ygo.Engine.Protocol;
using Ygo.Engine.Replays;

namespace Ygo.Harness;

/// <summary>
/// `--repeat-test [--duels N] [--planner N] [--seed N] [--file path]`: a duel is exactly repeatable. Each duel is played once, then,
/// after all the others and with other duels left open (so memory is laid out differently), played again by the same bots and
/// replayed from its answers. Every message must be the same, byte for byte. `--planner N`: every Nth duel plans ahead.
/// <para>`--file`: the first process writes the duels there; later ones play and replay the same duels and compare with it.</para>
/// <para>
/// Card hints that come together, which show text and decide nothing, get a row of their own: without
/// <see cref="DuelFlags.ClonesOwnSerial"/> the core walks a card's effects in an order that depends on memory addresses, and swaps
/// some. `--old-rules` plays the duels without it, to compare with a file from a core before patches/ygopro-core/0005. `--record`:
/// see <c>OldCode</c>. `--staged`: see <c>Staged</c>.
/// </para>
/// </summary>
public static partial class RepeatTest
{
    /// <summary>A duel as it went: a hash for each message (its first byte is the message's type) and the answers.</summary>
    private sealed record Went(string Result, List<ulong> Messages, List<byte[]> Answers);

    private static int _swaps;
    private static bool _oldRules;

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string root, int duels, int planner, int firstSeed, string? file, bool oldRules)
    {
        _oldRules = oldRules;
        var decks = Directory.GetFiles(Path.Combine(root, "decks"), "*.ydk", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Select(Deck.LoadYdk).Where(d => d.Main.Count >= 40 && d.Main.Concat(d.Extra).All(c => cards.Get(c) != null)).ToList();
        var clock = Stopwatch.StartNew();
        int clones = Clones(cards, scripts) + StagedRows();
        var games = Enumerable.Range(0, duels).Select(g =>
        {
            var rng = new Random(firstSeed + g);
            return (a: decks[rng.Next(decks.Count)], b: decks[rng.Next(decks.Count)], seed: firstSeed + g, plan: planner > 0 && g % planner == 0);
        }).ToList();
        int failed = 0, compared = 0;
        long messages = 0;
        void Compare(int g, string how, Went was, Went now)
        {
            compared++;
            messages += now.Messages.Count;
            if (Differs(was, now) is not string what) return;
            failed++;
            if (failed <= 40) Console.WriteLine($"  FAIL seed {games[g].seed}, {games[g].a.Name} vs {games[g].b.Name}, {how}: {what}");
        }

        var saved = file != null && File.Exists(file) ? Read(file) : null;
        if (saved != null && saved.Count != duels) throw new InvalidOperationException($"{file} holds {saved.Count} duels, not {duels}");
        Went Live((Deck a, Deck b, int seed, bool plan) g) => Play(cards, scripts, g.a, g.b, g.seed, g.plan, null);
        var first = games.Select(Live).ToList();
        if (saved != null)
            for (int g = 0; g < duels; g++)
            {
                Compare(g, "played in another process", saved[g], first[g]);
                Compare(g, "replayed from another process's answers", saved[g], Play(cards, scripts, games[g].a, games[g].b, games[g].seed, false, saved[g].Answers));
            }
        var open = new List<Duel>();
        try
        {
            for (int g = duels - 1; g >= 0; g--)
            {
                if (g % 7 == 0 && open.Count < 12) open.Add(Recipe(cards, scripts, games[g].b, games[g].a, g).Create());
                Compare(g, "played again", first[g], Live(games[g]));
                Compare(g, "replayed", first[g], Play(cards, scripts, games[g].a, games[g].b, games[g].seed, false, first[g].Answers));
            }
        }
        finally { foreach (var d in open) d.Dispose(); }
        if (file != null && saved == null) Write(file, first);

        Console.WriteLine($"  {(failed == 0 ? "ok  " : "FAIL")} {compared - failed} of {compared} repeats of {duels} duels the same ({games.Count(g => g.plan)} planned ahead, {messages} messages compared"
                          + $"{(saved != null ? ", with another process's too" : "")}; {clock.Elapsed.TotalSeconds:F0}s)");
        bool hints = _swaps == 0 || oldRules;
        Console.WriteLine($"  {(hints ? "ok  " : "FAIL")} card hints that come together came in the same order (another order in {_swaps} repeats)");
        failed += clones + (hints ? 0 : 1);
        Console.WriteLine(failed == 0 ? "repeat test: all ok" : $"repeat test: {failed} FAILED");
        return failed == 0 ? 0 : 1;
    }

    private const uint Monster = 43096270, LavaGolem = 102380; // Monster: a Normal Monster of Level 4

    /// <summary>
    /// An effect and its clone (Effect.Clone) are two effects: both end with the turn, and both may be used again next turn. The core
    /// keeps them in sets ordered by the effects' serial numbers, where two with one number would count as one.
    /// </summary>
    private static int Clones(ICardDataProvider cards, IScriptProvider scripts)
    {
        var filler = new Deck { Name = "filler" };
        while (filler.Main.Count < 40) filler.Main.Add(Monster);
        var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = 11, StartingHand = 0, FirstPlayer = 0 }, Deck0 = filler, Deck1 = filler.Clone() };
        recipe.Setup.Add(new PlacedCard(0, Monster, Location.MZone, 0));
        recipe.Setup.Add(new PlacedCard(1, LavaGolem, Location.MZone, 0)); // its damage in its player's Standby Phase is a chain
        using var duel = recipe.Create();
        string said = "";
        duel.Log += (text, _) => said = text;
        duel.Start();
        void ToMainPhase()
        {
            for (int i = 0; i < 300; i++)
            {
                var status = duel.Process();
                if (duel.GetMessages().Any(x => x[0] == Msg.SelectIdleCmd) || status == DuelStatus.End) return;
                if (status == DuelStatus.Awaiting) duel.SetResponse(BitConverter.GetBytes(-1));
            }
        }
        string Ask(string source) { said = ""; duel.RunLua("clones", source); return said; }
        ToMainPhase();
        const string look = @"
local function state()
	local a=clones_a
	return table.concat({a:GetAttack()-a:GetBaseAttack(),a:GetDefense()-a:GetBaseDefense(),
		Duel.IsPlayerAffectedByEffect(1,EFFECT_CANNOT_SUMMON) and 1 or 0,Duel.IsPlayerAffectedByEffect(1,EFFECT_CANNOT_MSET) and 1 or 0,
		Duel.IsPlayerAffectedByEffect(1,EFFECT_CANNOT_REMOVE) and 1 or 0,Duel.IsPlayerAffectedByEffect(1,EFFECT_CANNOT_DISCARD_DECK) and 1 or 0,
		clones_once:CheckCountLimit(0) and 1 or 0,clones_twin:CheckCountLimit(0) and 1 or 0},' ')
end
Debug.Message(state())";
        var during = Ask(@"
clones_a=Duel.GetFieldCard(0,LOCATION_MZONE,0)
local a=clones_a
local e1=Effect.CreateEffect(a) e1:SetType(EFFECT_TYPE_SINGLE) e1:SetCode(EFFECT_UPDATE_ATTACK) e1:SetValue(500) e1:SetReset(RESETS_STANDARD_PHASE_END) a:RegisterEffect(e1)
local e2=e1:Clone() e2:SetCode(EFFECT_UPDATE_DEFENSE) a:RegisterEffect(e2)
local e3=Effect.CreateEffect(a) e3:SetType(EFFECT_TYPE_FIELD) e3:SetProperty(EFFECT_FLAG_PLAYER_TARGET) e3:SetCode(EFFECT_CANNOT_SUMMON) e3:SetTargetRange(0,1) e3:SetReset(RESET_PHASE|PHASE_END) Duel.RegisterEffect(e3,0)
local e4=e3:Clone() e4:SetCode(EFFECT_CANNOT_MSET) Duel.RegisterEffect(e4,0)
local e5=e3:Clone() e5:SetCode(EFFECT_CANNOT_REMOVE) e5:SetReset(RESET_CHAIN) Duel.RegisterEffect(e5,0)
local e6=e5:Clone() e6:SetCode(EFFECT_CANNOT_DISCARD_DECK) Duel.RegisterEffect(e6,0)
clones_once=Effect.CreateEffect(a) clones_once:SetType(EFFECT_TYPE_IGNITION) clones_once:SetRange(LOCATION_MZONE) clones_once:SetCountLimit(1) a:RegisterEffect(clones_once)
clones_twin=clones_once:Clone() a:RegisterEffect(clones_twin)
clones_once:UseCountLimit(0) clones_twin:UseCountLimit(0)" + look);
        duel.SetResponse(BitConverter.GetBytes(7)); // to the End Phase
        ToMainPhase();
        var after = Ask(look);
        bool ok = during == "500 500 1 1 1 1 0 0" && after == "0 0 0 0 0 0 1 1";
        Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} an effect and its clone both end with the turn or the chain, and both can be used again (own, clone: ATK, DEF; then a lock, its clone; then two locks for a chain; then once per turn, its clone): \"{during}\", next turn \"{after}\"");
        return (ok ? 0 : 1) + Golem(cards, scripts);
    }

    /// <summary>A real card that does it: Lava Golem's Summon stops its player's Normal Summons and (a clone) Sets, for that turn only.</summary>
    private static int Golem(ICardDataProvider cards, IScriptProvider scripts)
    {
        var filler = new Deck { Name = "filler" };
        while (filler.Main.Count < 40) filler.Main.Add(Monster);
        var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = 11, StartingHand = 1, FirstPlayer = 0 }, Deck0 = filler, Deck1 = filler.Clone() };
        recipe.Setup.Add(new PlacedCard(0, LavaGolem, Location.Hand));
        for (uint i = 0; i < 2; i++) recipe.Setup.Add(new PlacedCard(1, Monster, Location.MZone, i));
        using var duel = recipe.Create();
        var context = new DuelContext(duel, cards);
        var player = new GolemPlayer(new SmartDuelist("p0", 1, context));
        var runner = new DuelRunner(duel, player, new GolemPlayer(new SmartDuelist("p1", 2, context)), new ResponseLog());
        int turn = 0;
        runner.MessageReceived += context.Observe;
        runner.MessageReceived += m => { if (m[0] == Msg.NewTurn) turn++; };
        for (int i = 0; i < 2000 && turn < 4 && runner.Step(); i++) { }
        bool ok = player.Settable.Count == 3 && player.Settable[0] > 0 && player.Settable[1] == 0 && player.Settable[2] > 0;
        Console.WriteLine($"  {(ok ? "ok  " : "FAIL")} Lava Golem's player may Set a monster again on their next turn (monsters they may Set: before it, after it, next turn): {string.Join(", ", player.Settable)}");
        return (ok ? 0 : 1) + OldReplay(cards, scripts);
    }

    // A duel recorded on the core before patches/ygopro-core/0005, whose players' Lava Golems stopped them Setting monsters for good,
    // and what its messages came to there. If a card data or script update changes these two cards, `--repeat-test --record`
    // prints a new one.
    private const string OldCode = "YGOR1:igwK8GFjAIIXTCDSwUGegYEVyGAEYmYGCGAqMGBgS8_PSc0t1mB408_IcG7GRCYYHmx8kHMNh5JzGf4zcIKD_vUN9rT7HCDmMSBmYQDHAAsTy38gQCfYQSrQxMAaGHFoYINrYIKzcBrCwMJIkSGgxMPBCE09cAbYM4xYlOM0mwlVMS73YjWPSI8wAlM6DwM0weM0jHQCpz9JJ6gf1rQKyKEWduSEAzNNwgFkOAAAAP__AwA";
    private const ulong OldMessages = 895877803498806326;

    /// <summary>A replay from before cloned effects were mended says so in its flags, and plays out as it was recorded.</summary>
    private static int OldReplay(ICardDataProvider cards, IScriptProvider scripts)
    {
        var old = Replay.FromCode(OldCode)!;
        var again = PlayReplay(cards, scripts, old);
        // The other half: the same answers under today's rules go another way, so the first half says something.
        var fresh = Replay.FromCode(OldCode)!;
        fresh.Settings.Flags |= DuelFlags.ClonesOwnSerial;
        var saved = Replay.FromCode(fresh.ToCode())!;
        var mended = PlayReplay(cards, scripts, saved);
        string recorded = $"{old.Winner}/{old.Turns}";
        bool flags = (old.Settings.Flags & DuelFlags.ClonesOwnSerial) == 0 && saved.Settings.Flags == fresh.Settings.Flags
                     && (new DuelSettings().Flags & DuelFlags.ClonesOwnSerial) != 0;
        int before = Format(old.ToCode()), now = Format(saved.ToCode());
        bool same = again.Result == recorded && Sum(again) == OldMessages, other = Sum(mended) != OldMessages;
        Console.WriteLine($"  {(flags ? "ok  " : "FAIL")} an old replay is without the flag for cloned effects, a new duel has it, and a replay code keeps it");
        Console.WriteLine($"  {(same ? "ok  " : "FAIL")} an old replay plays out as it was recorded (winner/turns {recorded} then {again.Result}; {again.Messages.Count} messages{(Sum(again) == OldMessages ? "" : ", not the same")})");
        Console.WriteLine($"  {(other ? "ok  " : "FAIL")} with the flag its answers give another duel (winner/turns {mended.Result}; {mended.Messages.Count} messages)");
        Console.WriteLine($"  {(before == 6 && now == 7 ? "ok  " : "FAIL")} a new replay is written in a format an older game refuses (the old one {before}, a new one {now})");
        return (before == 6 && now == 7 ? 0 : 1) + (flags ? 0 : 1) + (same ? 0 : 1) + (other ? 0 : 1);
    }

    /// <summary>The format number a replay code is written in: the four bytes after the four that say it is a replay.</summary>
    private static int Format(string code)
    {
        var text = code.Substring(code.IndexOf(':') + 1).Replace('-', '+').Replace('_', '/');
        using var bytes = new BinaryReader(new System.IO.Compression.DeflateStream(new MemoryStream(Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='))),
            System.IO.Compression.CompressionMode.Decompress));
        bytes.ReadUInt32();
        return bytes.ReadInt32();
    }

    private static ulong Sum(Went went) => went.Messages.Aggregate(14695981039346656037, (sum, m) => (sum ^ m) * 1099511628211);

    private static Went PlayReplay(ICardDataProvider cards, IScriptProvider scripts, Replay replay)
    {
        using var duel = replay.Recipe(cards, scripts).Create();
        var feed = new ReplayFeed(replay.Responses);
        return Watch(new DuelRunner(duel, new ReplayDuelist(feed), new ReplayDuelist(feed)), true, replay.Responses);
    }

    /// <summary>`--record`: plays the old replay's duel by the old rule and prints its code and what its messages come to.</summary>
    public static int Record(ICardDataProvider cards, IScriptProvider scripts)
    {
        var deck = new Deck { Name = "golems" };
        while (deck.Main.Count < 40) deck.Main.Add(deck.Main.Count % 4 == 0 ? LavaGolem : Monster);
        var replay = new Replay
        {
            Settings = new DuelSettings { Seed = 3, Flags = DuelFlags.ModeMR5 & ~DuelFlags.ClonesOwnSerial }, Decks = new[] { deck, deck.Clone() },
            Names = new[] { "p0", "p1" }, DeckNames = new[] { "golems", "golems" }, Date = new DateTime(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc),
        };
        using var duel = replay.Recipe(cards, scripts).Create();
        var context = new DuelContext(duel, cards);
        var answers = new ResponseLog();
        var runner = new DuelRunner(duel, new GolemPlayer(new SmartDuelist("p0", 1, context), true), new GolemPlayer(new SmartDuelist("p1", 2, context), true), answers);
        runner.MessageReceived += context.Observe;
        var went = Watch(runner, false, answers.Responses);
        (replay.Winner, replay.Turns, replay.Responses) = (runner.Result.Winner, runner.Result.Turns, answers.Responses.ToList());
        Console.WriteLine($"{replay.ToCode()}\n{Sum(went)}\n{went.Result}, {went.Messages.Count} messages");
        return 0;
    }

    /// <summary>Summons Lava Golem when it can, otherwise ends the turn (or, with <c>plays</c>, does as the bot does); the bot answers the rest.</summary>
    private sealed class GolemPlayer : IDuelist
    {
        private readonly SmartDuelist _bot;
        public readonly List<int> Settable = new();
        private readonly bool _plays;
        public GolemPlayer(SmartDuelist bot, bool plays = false) => (_bot, _plays) = (bot, plays);

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (prompt is not IdlePrompt idle) return _bot.Respond(prompt, attempt);
            Settable.Add(idle.MonsterSettable.Count);
            int golem = idle.SpSummonable.FindIndex(c => c.Code == LavaGolem);
            return golem < 0 && _plays ? _bot.Respond(prompt, attempt) : BitConverter.GetBytes(golem >= 0 ? 1 | golem << 16 : 7);
        }

        public void OnPhaseChanged() => _bot.OnPhaseChanged();
    }

    private static DuelRecipe Recipe(ICardDataProvider cards, IScriptProvider scripts, Deck a, Deck b, int seed) =>
        new() { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)seed, Flags = _oldRules ? DuelFlags.ModeMR5 & ~DuelFlags.ClonesOwnSerial : DuelFlags.ModeMR5 }, Deck0 = a.Clone(), Deck1 = b.Clone() };

    private static Went Play(ICardDataProvider cards, IScriptProvider scripts, Deck a, Deck b, int seed, bool plan, List<byte[]>? saved)
    {
        var recipe = Recipe(cards, scripts, a, b, seed);
        using var duel = recipe.Create();
        var answers = new ResponseLog();
        var context = new DuelContext(duel, cards);
        var feed = saved == null ? null : new ReplayFeed(saved);
        IDuelist Seat(int seat, Deck deck)
        {
            if (feed != null) return new ReplayDuelist(feed);
            var style = new Personality { Name = $"p{seat}", Skill = 1.0 };
            Playbook? Book() => Playbooks.ForDeck(deck);
            return new SmartDuelist(style.Name, seed * 2 + seat, context, null, style, Book(), plan ? new TurnPlanner(recipe, answers, style, Book) : null);
        }
        var runner = new DuelRunner(duel, Seat(0, a), Seat(1, b), answers);
        if (feed == null) runner.MessageReceived += context.Observe;
        return Watch(runner, feed != null, answers.Responses);
    }

    /// <summary>Runs a duel to its end and says how it went.</summary>
    private static Went Watch(DuelRunner runner, bool replayed, IReadOnlyList<byte[]> answers)
    {
        var messages = new List<ulong>();
        runner.MessageReceived += message =>
        {
            ulong hash = 14695981039346656037;
            foreach (var x in message) hash = (hash ^ x) * 1099511628211;
            messages.Add((hash & ~0xffUL) | message[0]);
        };
        string stuck = "";
        if (!replayed) runner.Run(6000);
        else
        {
            // A duel that goes another way than its recording runs out of answers (and would wait for ever) or gets one that doesn't fit.
            try { while (runner.Result.Prompts < 6000 && runner.Step()) if (runner.IsWaiting) { stuck = " (out of answers)"; break; } }
            catch (InvalidOperationException) { stuck = " (an answer didn't fit)"; }
        }
        return new Went($"{runner.Result.Winner}/{runner.Result.Turns}{stuck}", messages, answers.ToList());
    }

    /// <summary>What differs between two runs of a duel, or null. Card hints in a row may come in any order.</summary>
    private static string? Differs(Went x, Went y)
    {
        if (x.Messages.SequenceEqual(y.Messages) && x.Result == y.Result) return null;
        static List<ulong> Sorted(List<ulong> list)
        {
            var sorted = list.ToList();
            for (int i = 0; i < sorted.Count;)
            {
                int n = 0;
                while (i + n < sorted.Count && (byte)sorted[i + n] == Msg.CardHint) n++;
                if (n > 1) sorted.Sort(i, n, null);
                i += Math.Max(1, n);
            }
            return sorted;
        }
        var (a, b) = (Sorted(x.Messages), Sorted(y.Messages));
        int at = a.Zip(b).TakeWhile(p => p.First == p.Second).Count();
        if (at == a.Count && at == b.Count && x.Result == y.Result) { _swaps++; return null; }
        string Type(List<ulong> list) => at < list.Count ? $"type {(byte)list[at]}" : "the end";
        return $"winner/turns {x.Result} then {y.Result}; message {at} of {a.Count}/{b.Count} is {Type(a)} then {Type(b)}; {x.Answers.Count}/{y.Answers.Count} answers";
    }

    private static void Write(string file, List<Went> duels)
    {
        using var to = new BinaryWriter(File.Create(file));
        to.Write(duels.Count);
        foreach (var d in duels)
        {
            to.Write(d.Result);
            to.Write(d.Messages.Count);
            foreach (var m in d.Messages) to.Write(m);
            to.Write(d.Answers.Count);
            foreach (var a in d.Answers) { to.Write(a.Length); to.Write(a); }
        }
    }

    private static List<Went> Read(string file)
    {
        using var from = new BinaryReader(File.OpenRead(file));
        return Enumerable.Range(0, from.ReadInt32()).Select(_ => new Went(from.ReadString(),
            Enumerable.Range(0, from.ReadInt32()).Select(_ => from.ReadUInt64()).ToList(),
            Enumerable.Range(0, from.ReadInt32()).Select(_ => from.ReadBytes(from.ReadInt32())).ToList())).ToList();
    }
}

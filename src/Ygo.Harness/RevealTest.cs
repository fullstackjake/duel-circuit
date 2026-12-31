using System.Security.Cryptography;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Data;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;
using Ygo.Engine.Replays;
using static Ygo.Harness.RevealProbe;

namespace Ygo.Harness;

/// <summary>
/// `--reveal-test [--mutant name] [--replays folder] [--verbose]` (JAK-119, docs/dev/CYBER-JAR-TRAY-SPEC-2026-12-17.md part
/// E): the reveal tray, the summon form and its plan, the lookahead, the narrator lines and the zone title, staged on the real
/// core with `--reveal-probe`'s staging. Rows R1 to R17 (R16 and R17: tokens, JAK-129); a mutant turns one rule off to show
/// that the rows which hold it fail: planbytes R1 R16, selbytes R1, nodrop R2 R12, shortrun R3 R16, selectfirst R4,
/// earlytray R5, nofates R6, quiet R7, sharedlog R9 R16, plainzone R10, anyselection R11, probeagain R12, codematch R13,
/// noendquiet R14, leakorigin R15, anycreated R15, notokens R15 R16 R17, tokentoss R17, tokenstop R17, tokenmill R17, gravetoss R17. Exits
/// non-zero when a row fails (so a mutant run exits non-zero; its last line says whether exactly the named rows failed).
/// </summary>
public static class RevealTest
{
    /// <summary>
    /// R8(b) baselines: ResponseLog hashes (<see cref="RevealProbe.LogHash"/>) of the duels in
    /// <see cref="RevealProbe.BaselineHashes"/>, taken on 2026-12-17 BEFORE any JAK-119 engine change: the harness was built
    /// from the working tree with src/Ygo.Engine untouched (git diff HEAD -- src/Ygo.Engine empty, HEAD 0dff91e) into
    /// build/bin/jak119-base and run as `--reveal-probe --hashes`.
    /// </summary>
    private static readonly (string name, string hash)[] Baseline =
    {
        ("staged Cyber Jar CPU vs CPU", "2DAE98CD9E56FEFB"),
        ("scientist-turtle seed 1", "92E2D67C1C239496"),
        ("scientist-turtle seed 2", "B7365B9E298A29F3"),
        ("scientist-turtle seed 3", "F37E444888417902"),
    };

    /// <summary>Each mutant and every row it must fail, in row order.</summary>
    private static readonly Dictionary<string, string[]> MutantRows = new()
    {
        ["planbytes"] = new[] { "R1", "R16" }, ["selbytes"] = new[] { "R1" }, ["nodrop"] = new[] { "R2", "R12" }, ["shortrun"] = new[] { "R3", "R16" },
        ["selectfirst"] = new[] { "R4" }, ["earlytray"] = new[] { "R5" }, ["nofates"] = new[] { "R6" }, ["quiet"] = new[] { "R7" },
        ["sharedlog"] = new[] { "R9", "R16" }, ["plainzone"] = new[] { "R10" }, ["anyselection"] = new[] { "R11" }, ["probeagain"] = new[] { "R12" },
        ["codematch"] = new[] { "R13" }, ["noendquiet"] = new[] { "R14" }, ["leakorigin"] = new[] { "R15" }, ["anycreated"] = new[] { "R15" },
        ["notokens"] = new[] { "R15", "R16", "R17" }, ["tokentoss"] = new[] { "R17" }, ["tokenstop"] = new[] { "R17" }, ["tokenmill"] = new[] { "R17" },
        ["gravetoss"] = new[] { "R17" },
    };

    private static bool _verbose;
    private static ICardDataProvider _data = null!;
    private static IScriptProvider _scripts = null!;

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string root, string[] args)
    {
        string mutant = ArgAfter(args, "--mutant") ?? "";
        _verbose = args.Contains("--verbose");
        if (mutant.Length > 0 && !MutantRows.ContainsKey(mutant))
        {
            Console.Error.WriteLine($"unknown mutant '{mutant}' ({string.Join(", ", MutantRows.Keys)})");
            return 2;
        }
        _data = cards;
        _scripts = scripts;
        RevealProbe._cards = cards;
        if (mutant.Length > 0) Console.WriteLine($"reveal test: mutant {mutant}: {Rows(MutantRows[mutant])} must fail");
        HumanDuelist.DebugRevealMutant = mutant;
        var failed = new List<string>();
        try
        {
            void Row(string id, string what, Func<(bool ok, string detail)> body)
            {
                (bool ok, string detail) result;
                try { result = body(); }
                catch (Exception e) { result = (false, $"threw {e.GetType().Name}: {e.Message}"); }
                Console.WriteLine($"reveal test: {(result.ok ? "ok  " : "FAIL")} {id} {what}{(result.detail.Length > 0 ? ": " + result.detail : "")}");
                if (!result.ok) failed.Add(id);
            }
            Row("R1", "form + plan and click by click give byte-identical ResponseLogs and the same end", R1);
            Row("R2", "each drop rule drops the plan at that prompt, shows it as today, the duel goes on", R2);
            Row("R3", "Probe's run equals the real prompts; null for one ordinary summon, a tag duel, mid-run", R3);
            Row("R4", "N of M: exactly N included, the plan answers the selection then each monster; 0 zones: no form", R4);
            Row("R5", "information: no tray for the other seat before its own 30; the run and predictions name own cards only", R5);
            Row("R6", "tracker fates (cases 1-8, Pot of Duality, two copies); predictions equal real fates; closes at CHAIN_SOLVED", R6);
            Row("R7", "narrator: reveal and shuffle lines, named add line for tray cards only, 30/36 do not flush it", R7);
            Row("R8", "nothing changes a duel: replays end as recorded; CPU-vs-CPU ResponseLog hashes equal the pre-change ones", () => R8(root, ArgAfter(args, "--replays")));
            Row("R9", "Probe leaves the live duel alone (probing at every prompt changes nothing); LastProbeMs", () => R9(ArgAfter(args, "--replays")));
            Row("R10", "zone title names the card for a card hint, not for a system string; --board-words-test passes", () => R10(root));
            Row("R11", "a plain \"Special Summon 1 from your Deck\" (Unexpected Dai, 7 targets) gets no form; the log is as today", R11);
            Row("R12", "probe counts: Monster Reborn 1, Cyber Jar happy path 1, a run dropped at monster 1 still 1", R12);
            Row("R13", "tracker and narrator go by place: a copy that was not revealed is never claimed or named; DRAW; after a shuffle", R13);
            Row("R14", "a plan whose link ends with steps never asked closes quietly (PlansEndedEarly), no drop line", R14);
            Row("R15", "a form only names monsters the player can already see (PublicOrigin)", R15);
            Row("R16", "tokens get the form: as many entries as tokens, LandsIn, the plan's bytes equal the clicks', both probe paths agree", R16);
            Row("R17", "a run with anything rolled, drawn or revealed after its first prompt gives no form, whatever the result (cards the player already sees tell nothing)", R17);
        }
        finally
        {
            HumanDuelist.DebugRevealMutant = "";
            RevealTracker.DebugPeek = null;
        }
        if (mutant.Length > 0)
        {
            var named = MutantRows[mutant];
            string what = named.Length == 1 ? "row" : "rows";
            Console.WriteLine($"reveal test: mutant {mutant}: failed [{string.Join(", ", failed)}], {(failed.SequenceEqual(named) ? $"exactly the {what} named" : $"NOT exactly the {what} named ({string.Join(", ", named)})")}");
            return failed.Count > 0 ? 1 : 0;
        }
        Console.WriteLine(failed.Count == 0 ? "reveal test: all passed" : $"reveal test: {failed.Count} row(s) failed: {string.Join(", ", failed)}");
        return failed.Count == 0 ? 0 : 1;
    }

    private static string Rows(string[] ids) => (ids.Length == 1 ? "row " : "rows ") + string.Join(" and ", ids);

    private static string? ArgAfter(string[] args, string flag)
    {
        int i = Array.IndexOf(args, flag);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static string Name(uint code) => _data.Get(code)?.Name ?? $"#{code}";
    private static ResponseLog Copy(ResponseLog log) { var c = new ResponseLog(); c.Responses.AddRange(log.Responses); return c; }
    private static string Hex(byte[] b) => Convert.ToHexString(b);
    private static string LogHash(IEnumerable<byte[]> log)
    {
        using var ms = new MemoryStream();
        foreach (var r in log) { ms.Write(BitConverter.GetBytes(r.Length)); ms.Write(r); }
        return Convert.ToHexString(SHA256.HashData(ms.ToArray()))[..16];
    }

    // ---------------------------------------------------------------- the staged duel

    /// <summary>The player's wishes per monster: zone and position by card code (a queue per code: two copies).</summary>
    private sealed class Choices
    {
        public readonly Dictionary<uint, Queue<(int zone, uint pos)>> ByCode = new();
        public int[]? Selection;
        public void Add(uint code, int zone, uint pos)
        {
            if (!ByCode.TryGetValue(code, out var q)) ByCode[code] = q = new Queue<(int, uint)>();
            q.Enqueue((zone, pos));
        }
        public Choices Clone()
        {
            var c = new Choices { Selection = Selection?.ToArray() };
            foreach (var kv in ByCode) c.ByCode[kv.Key] = new Queue<(int, uint)>(kv.Value);
            return c;
        }
        public override string ToString() => string.Join(", ", ByCode.SelectMany(kv => kv.Value.Select(v => $"{Name(kv.Key)}->zone {v.zone} pos 0x{v.pos:x}")))
                                             + (Selection != null ? $"; selection [{string.Join(",", Selection)}]" : "");
    }

    private sealed class Options
    {
        public bool UseForm;
        public Choices? Clicks;
        /// <summary>Shapes the form before Confirm and records the same wishes for a click run.</summary>
        public Action<SummonForm, Choices>? Shape;
        public Action<SummonPlan>? Tamper;
        /// <summary>The plan's first answer (the one SubmitPlan gives) is replaced by bytes the core rejects.</summary>
        public bool CorruptFirst;
        public Func<SelectCardPrompt, StagedRun, int[]>? PickSelection;
        /// <summary>Called when seat 0 is shown a prompt (attempt 0), before it is answered.</summary>
        public Action<Prompt, ChoiceSet, StagedRun>? OnPresented;
        /// <summary>Called for every message after the tracker and the narrator saw it.</summary>
        public Action<byte[], StagedRun>? OnMessage;
        /// <summary>Lookahead gets the live ResponseLog itself (as the app wires it) instead of a copy.</summary>
        public bool LiveLog;
        /// <summary>After CHAIN_END the next prompt of seat 0 goes through the HumanDuelist too, then the duel is conceded.</summary>
        public bool OneMorePrompt;
        public bool Peek;
        public bool Lookahead = true;
        public int Steps = 4000;
    }

    private sealed class StagedRun
    {
        public Case Case = null!;
        public DuelRecipe Recipe = null!;
        public Duel Duel = null!;
        public DuelContext Ctx = null!;
        public ResponseLog Log = new();
        public HumanDuelist Human = null!;
        public RevealTracker Tracker = new();
        public List<SummonRun?> Runs = new();
        public int FormsSeen, PresentedAfterForm;
        public SummonForm? Form;
        public List<string> Presented = new();
        public string AfterDrop = "";
        public bool Acted, Done, AfterEnd;
        public string State = "", Hash = "";
        public List<(byte seat, List<CardRef> cards)> Reveals = new();
        public List<string> Lines = new();
        public int Shuffles36;
        public Dictionary<int, RevealTray> TrayAtSolved = new();
        public string ClosedEarly = "";
        public List<string> Problems = new();
        public List<(uint code, uint pos)> Field0 = new();
        /// <summary>The same monsters with their zone, for the rows that check where a card went.</summary>
        public List<(int zone, uint code, uint pos)> Zones0 = new();
        public List<uint> Grave0 = new(), Hand0 = new();
        /// <summary>Every card of each seat at the end, with the fate its place means (for R6's truth).</summary>
        public Dictionary<int, List<(uint code, RevealFate fate)>> FinalBySeat = new();
    }

    /// <summary>Seat 0: a HumanDuelist answered by clicks (Choices) or through the form, as the app's player would.</summary>
    private sealed class Driver : IDuelist
    {
        private readonly StagedRun _run;
        private readonly Options _o;
        private readonly Choices _clicks;
        private (int zone, uint pos)? _placed;
        private int _drops;
        private int _positionsAsked;

        public Driver(StagedRun run, Options o)
        {
            _run = run;
            _o = o;
            _clicks = o.Clicks?.Clone() ?? new Choices();
        }

        public void OnPhaseChanged() => _run.Human.OnPhaseChanged();

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            var c = _run.Case;
            if (c.TurnPlayer == 0 && !_run.Acted && prompt is IdlePrompt idle && Action(idle, c) is { } act)
            {
                _run.Acted = true;
                return act;
            }
            if (_run.Done && _o.OneMorePrompt && !_run.AfterEnd) { _run.AfterEnd = true; return AnswerAsToday(prompt, attempt); }
            if (_run.Done || !_run.Acted)
                return prompt switch
                {
                    IdlePrompt ip => Responses.Idle(ip.CanEndPhase ? IdleAction.ToEndPhase : IdleAction.ToBattlePhase),
                    BattlePrompt bp => Responses.LeaveBattle(bp),
                    ChainPrompt => Responses.NoChain(),
                    _ => AnswerAsToday(prompt, attempt),
                };
            return AnswerAsToday(prompt, attempt);
        }

        private byte[] AnswerAsToday(Prompt prompt, int attempt)
        {
            var human = _run.Human;
            var answer = human.Respond(prompt, attempt);
            if (answer != null) return answer;
            var set = human.Current!;
            if (human.PlansDropped != _drops) { _drops = human.PlansDropped; _run.AfterDrop = set.Title; }
            if (attempt == 0) _o.OnPresented?.Invoke(prompt, set, _run);
            if (set.Form != null && _o.UseForm && _run.FormsSeen == 0)
            {
                _run.FormsSeen++;
                _run.Form = set.Form;
                var wishes = new Choices();
                _o.Shape?.Invoke(set.Form, wishes);
                if (_o.Shape == null) foreach (var e in set.Form.Entries.Where(e => e.Zone >= 0)) wishes.Add(e.Code, e.Zone, e.Position);
                foreach (var kv in wishes.ByCode) foreach (var w in kv.Value) _clicks.Add(kv.Key, w.zone, w.pos);
                _clicks.Selection = wishes.Selection ?? _clicks.Selection;
                var plan = set.Form.BuildPlan();
                _o.Tamper?.Invoke(plan);
                human.SubmitPlan(plan);
                answer = human.Respond(prompt, attempt);
                if (answer != null && _o.CorruptFirst) return new byte[] { 1, (byte)Location.SZone, 9 }; // a zone the core never offers
                if (answer != null) return answer;
                set = human.Current!;
                if (human.PlansDropped != _drops) { _drops = human.PlansDropped; _run.AfterDrop = set.Title; }
            }
            else if (set.Form != null && _o.UseForm) _run.FormsSeen++;
            if (_run.FormsSeen > 0 && !human.PlanActive && human.PlansCompleted > 0 && attempt == 0) _run.PresentedAfterForm++;
            _run.Presented.Add(set.Title);
            human.Submit(Click(prompt, set));
            return human.Respond(prompt, attempt)!;
        }

        private byte[] Click(Prompt prompt, ChoiceSet set)
        {
            var ctx = _run.Ctx;
            switch (prompt)
            {
                case ChainPrompt cp:
                {
                    int with = _run.Case.ChainWith != 0 ? set.Choices.FindIndex(ch => ch.Card is CardRef r && r.Code == _run.Case.ChainWith) : -1;
                    return with >= 0 ? set.Choose(with) : cp.Forced ? set.Choose(0) : Responses.NoChain();
                }
                case IdlePrompt ip: return Responses.Idle(ip.CanEndPhase ? IdleAction.ToEndPhase : IdleAction.ToBattlePhase);
                case BattlePrompt bp: return Responses.LeaveBattle(bp);
                case PlacePrompt pp when !pp.DisableField:
                {
                    var code = SummonLookahead.HintCard(ctx.PromptHint[0], _data);
                    _placed = null;
                    if (code != 0 && _clicks.ByCode.TryGetValue(code, out var q) && q.Count > 0)
                    {
                        var want = q.Dequeue();
                        _placed = want;
                        int at = set.Choices.FindIndex(ch => ch.Card is CardRef r && r.Controller == 0 && r.Location == Location.MZone && r.Sequence == want.zone);
                        if (at >= 0) return set.Choose(at);
                    }
                    return set.Choose(0);
                }
                case PositionPrompt pos:
                {
                    var order = new[] { Position.FaceUpAttack, Position.FaceUpDefense, Position.FaceDownDefense, Position.FaceDownAttack }.Where(p => (pos.Positions & p) != 0).ToList();
                    int i;
                    if (_placed is { } w && w.pos != 0) i = order.IndexOf(w.pos);
                    else i = _o.Clicks == null && !_o.UseForm ? _run.Case.Position0?.Invoke(_positionsAsked) ?? 0 : 0;
                    _positionsAsked++;
                    _placed = null;
                    return set.Choose(Math.Clamp(i, 0, set.Choices.Count - 1));
                }
                case SelectCardPrompt sc when ctx.ChainResolving && ctx.PromptHint[0] == DuelContext.HintSpSummon:
                {
                    var pick = _o.PickSelection?.Invoke(sc, _run) ?? _clicks.Selection ?? Enumerable.Range(0, sc.Min).ToArray();
                    return set.Choose(pick.OrderBy(x => x).ToArray());
                }
            }
            if (set.Mode == ChoiceMode.Single) return set.Choose(0);
            if (set.Mode == ChoiceMode.Incremental)
            {
                int next = set.Choices.FindIndex(ch => !ch.AlreadySelected);
                return next < 0 && set.CanFinish ? set.Finish() : set.Choose(Math.Max(0, next));
            }
            if (set.Mode == ChoiceMode.Order) return set.CanFinish ? set.Finish() : set.Choose(Enumerable.Range(0, set.Choices.Count).ToArray());
            return set.Choose(Enumerable.Range(0, Math.Max(1, Math.Min(set.Max, set.Choices.Count))).ToArray());
        }

        private static byte[]? Action(IdlePrompt p, Case c)
        {
            if (c.How == How.Flip)
            {
                int at = p.Repositionable.FindIndex(x => x.Code == c.Actor);
                return at >= 0 ? Responses.Idle(IdleAction.ChangePosition, at) : null;
            }
            int a = p.Activatable.FindIndex(x => x.Card.Code == c.Actor);
            return a >= 0 ? Responses.Idle(IdleAction.Activate, a) : null;
        }
    }

    /// <summary>Seat 1: the harness's "smart" CPU; as the turn player it first does the staged Flip Summon.</summary>
    private sealed class Cpu : IDuelist
    {
        private readonly SmartDuelist _cpu;
        private readonly StagedRun _run;
        public Cpu(StagedRun run) { _run = run; _cpu = new SmartDuelist("CPU", 1001, run.Ctx); }
        public void OnPhaseChanged() => _cpu.OnPhaseChanged();
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            var c = _run.Case;
            if (c.TurnPlayer == 1 && !_run.Acted && prompt is IdlePrompt idle)
            {
                int at = idle.Repositionable.FindIndex(x => x.Code == c.Actor);
                if (at >= 0) { _run.Acted = true; return Responses.Idle(IdleAction.ChangePosition, at); }
            }
            if (c.Position1 != 0 && prompt is PositionPrompt pp && (pp.Positions & c.Position1) != 0) return Responses.Int32((int)c.Position1);
            return _cpu.Respond(prompt, attempt);
        }
    }

    private static StagedRun Play(Case c, Options o)
    {
        var run = new StagedRun { Case = c };
        run.Recipe = Recipe(_data, _scripts, c);
        using var duel = run.Recipe.Create();
        run.Duel = duel;
        run.Ctx = new DuelContext(duel, _data);
        run.Human = new HumanDuelist(run.Ctx, 1) { Reveals = run.Tracker };
        run.Human.Presenter.AskForZones = true;
        if (o.Lookahead)
            run.Human.Lookahead = seat =>
            {
                var r = SummonLookahead.Probe(run.Recipe, o.LiveLog ? run.Log : Copy(run.Log), seat);
                run.Runs.Add(r);
                return r;
            };
        if (o.Peek) RevealTracker.DebugPeek = (player, n) => duel.QueryLocation((byte)player, Location.Deck).AsEnumerable().Reverse().Take(n).Select(f => f?.Code ?? 0).ToList();
        var runner = new DuelRunner(duel, new Driver(run, o), new Cpu(run), run.Log);
        var narrator = new DuelNarrator(_data, "You", "Ryo") { Viewer = 0, HiddenPlayer = 1, Reveals = run.Tracker };
        narrator.CodeAt = place => BoardState.PublicCodeAt(duel, place);
        narrator.Line += l => { if (run.Acted && !run.Done) run.Lines.Add(l); };
        runner.MessageReceived += run.Ctx.Observe;
        runner.MessageReceived += run.Tracker.Observe;
        runner.MessageReceived += narrator.Handle;
        RevealTray? lastOpen = null;
        runner.MessageReceived += m =>
        {
            if (m[0] == Msg.ConfirmDecktop && DuelEvent.Parse(m) is { Cards: { } cards } e) run.Reveals.Add(((byte)e.Player, cards));
            if (m[0] == Msg.ShuffleSetCard && run.Acted && !run.Done) run.Shuffles36++;
            if (m[0] == Msg.ChainSolved)
            {
                foreach (var t in run.Tracker.Trays) run.TrayAtSolved[t.Player] = t;
                if (lastOpen != null && !lastOpen.Closed) run.ClosedEarly += $"tray {lastOpen.Serial} still open after its CHAIN_SOLVED; ";
            }
            else
            {
                if (lastOpen != null && lastOpen.Closed && run.TrayAtSolved.Count == 0) run.ClosedEarly += $"tray {lastOpen.Serial} closed before CHAIN_SOLVED (message {m[0]}); ";
                lastOpen = run.Tracker.Trays.FirstOrDefault(t => !t.Closed) ?? lastOpen;
            }
            o.OnMessage?.Invoke(m, run);
            if (m[0] == Msg.ChainEnd && run.Acted && !run.Done) { run.Done = true; if (!o.OneMorePrompt) runner.Concede(1, DuelRunner.ReasonConceded); }
            else if (o.OneMorePrompt && run.AfterEnd && !runner.IsFinished) runner.Concede(1, DuelRunner.ReasonConceded);
        };
        try
        {
            for (int steps = 0; steps < o.Steps && runner.Step(); steps++) { if (runner.Result.Turns > 1 && !run.Acted) break; }
        }
        catch (InvalidOperationException e) { run.Problems.Add(e.Message); }
        finally { RevealTracker.DebugPeek = null; }
        run.State = State(duel);
        run.Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(run.State)))[..16];
        foreach (var f in duel.QueryLocation(0, Location.MZone)) if (f != null) run.Field0.Add((f.Code, f.Position));
        run.Zones0.AddRange(duel.QueryLocation(0, Location.MZone).Select((f, i) => (i, f)).Where(x => x.f != null).Select(x => (x.i, x.f!.Code, x.f!.Position)));
        run.Grave0.AddRange(duel.QueryLocation(0, Location.Grave).Where(f => f != null).Select(f => f!.Code));
        run.Hand0.AddRange(duel.QueryLocation(0, Location.Hand).Where(f => f != null).Select(f => f!.Code));
        for (byte seat = 0; seat < 2; seat++)
        {
            var list = new List<(uint, RevealFate)>();
            foreach (var f in duel.QueryLocation(seat, Location.MZone))
                if (f != null) list.Add((f.Code, (f.Position & (Position.FaceDownAttack | Position.FaceDownDefense)) != 0 ? RevealFate.Set : RevealFate.Summoned));
            foreach (var (loc, fate) in new[] { (Location.Hand, RevealFate.ToHand), (Location.Grave, RevealFate.ToGraveyard), (Location.Deck, RevealFate.Deck), (Location.Removed, RevealFate.Banished) })
                foreach (var f in duel.QueryLocation(seat, loc)) if (f != null) list.Add((f.Code, fate));
            run.FinalBySeat[seat] = list;
        }
        if (!run.Done) run.Problems.Add("the staged effect never reached CHAIN_END");
        return run;
    }

    private static Case JarCase(string id) => JarCases().First(c => c.Id == id);
    private static Case Survey(uint code) => SurveyCase(_data, code) ?? throw new InvalidOperationException($"no staging for {code}");

    /// <summary>Not the defaults: zones right to left, every other monster in its other position, N of M the last N.</summary>
    private static void Reshape(SummonForm f, Choices wishes) => Reshape(f, wishes, true);

    private static void Reshape(SummonForm f, Choices wishes, bool lastN)
    {
        if (f.IsSelection && lastN)
        {
            for (int i = 0; i < f.Entries.Count; i++) f.SetIncluded(i, false);
            for (int i = f.Entries.Count - 1; i >= 0 && f.Included < f.Summon; i--) f.SetIncluded(i, true);
        }
        var included = Enumerable.Range(0, f.Entries.Count).Where(i => f.Entries[i].Zone >= 0).ToList();
        for (int k = 0; k < included.Count; k++) f.MoveTo(included[k], f.FreeZones[f.FreeZones.Count - 1 - k]);
        for (int k = 0; k < included.Count; k += 2)
        {
            var e = f.Entries[included[k]];
            uint other = e.Positions == 0x09 ? Position.FaceDownDefense : e.Positions == 0x05 ? Position.FaceUpDefense : 0;
            if (other != 0) f.SetPosition(included[k], other);
        }
        foreach (var i in included) wishes.Add(f.Entries[i].Code, f.Entries[i].Zone, f.Entries[i].Position);
        if (f.IsSelection) wishes.Selection = included.Select(i => f.Entries[i].Candidate).OrderBy(x => x).ToArray();
    }

    // ---------------------------------------------------------------- R1

    private static (bool, string) R1()
    {
        var cases = new List<(string name, Case c)>
        {
            ("case 1 (3 monsters, you go first)", JarCase("1")), ("case 2 (the CPU goes first)", JarCase("2")), ("case 4 (1 monster)", JarCase("4")),
            ("case 5 (5 monsters)", JarCase("5")), ("Morphing Jar #2", Survey(MorphingJar2)), ("Soul Charge", Survey(SoulCharge)),
            ("case 6c (N of M)", JarCase("6c")), ("case 6a (N of M)", JarCase("6a")),
        };
        // N of M cases keep the form's own selection (R4 checks other selections): this row compares the bytes.
        var keepSelection = new HashSet<string> { "case 6c (N of M)", "case 6a (N of M)" };
        var bad = new List<string>();
        var notes = new List<string>();
        foreach (var (name, c) in cases)
        {
            var form = Play(c, new Options { UseForm = true, Shape = keepSelection.Contains(name) ? (f, w) => Reshape(f, w, false) : (f, w) => Reshape(f, w, true) });
            var wishes = new Choices();
            if (form.Form != null) { var probe = new Choices(); foreach (var e in form.Form.Entries.Where(e => e.Zone >= 0)) probe.Add(e.Code, e.Zone, e.Position); probe.Selection = form.Form.IsSelection ? form.Form.Entries.Where(e => e.Zone >= 0).Select(e => e.Candidate).OrderBy(x => x).ToArray() : null; wishes = probe; }
            var clicks = Play(c, new Options { Clicks = wishes, Lookahead = false });
            bool same = form.Log.Responses.Count == clicks.Log.Responses.Count && form.Log.Responses.Zip(clicks.Log.Responses).All(p => p.First.SequenceEqual(p.Second));
            if (form.FormsSeen != 1) bad.Add($"{name}: {form.FormsSeen} forms");
            if (form.Human.PlansDropped != 0) bad.Add($"{name}: plan dropped ({form.Human.LastPlanDrop})");
            if (!same) bad.Add($"{name}: ResponseLogs differ (form {LogHash(form.Log.Responses)}, clicks {LogHash(clicks.Log.Responses)}){FirstDiff(form.Log, clicks.Log)}");
            if (form.Hash != clicks.Hash) bad.Add($"{name}: final states differ");
            bad.AddRange(form.Problems.Concat(clicks.Problems).Select(p => $"{name}: {p}"));
            notes.Add($"{name}: {form.Form?.Entries.Count ?? 0} rows, {form.Log.Responses.Count} answers, log {LogHash(form.Log.Responses)}");
            if (_verbose) Console.WriteLine($"       {name}: wishes {wishes}");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    private static string FirstDiff(ResponseLog a, ResponseLog b)
    {
        for (int i = 0; i < Math.Min(a.Responses.Count, b.Responses.Count); i++)
            if (!a.Responses[i].SequenceEqual(b.Responses[i])) return $" at answer {i}: {Hex(a.Responses[i])} vs {Hex(b.Responses[i])}";
        return a.Responses.Count != b.Responses.Count ? $" (lengths {a.Responses.Count} and {b.Responses.Count})" : "";
    }

    // ---------------------------------------------------------------- R2

    private static (bool, string) R2()
    {
        // Case 1 with a Wall (cannot be destroyed by card effects) in seat 0's zone 4: zones 0 to 3 are free after the Jar.
        var c = JarCase("1");
        c.Placed.Add(FaceUp(0, Wall, 4));
        var subs = new List<(string name, Options o)>
        {
            ("a wrong code", new Options { UseForm = true, Tamper = p => { foreach (var s in p.Steps) s.Code ^= 1; } }),
            ("a zone no longer free", new Options { UseForm = true, Tamper = p => { foreach (var s in p.Steps) s.Zone = 4; } }),
            ("a position not offered", new Options { UseForm = true, Tamper = p => { foreach (var s in p.Steps) s.Position = Position.FaceDownAttack; } }),
            ("a rejected answer", new Options { UseForm = true, CorruptFirst = true }),
        };
        var bad = new List<string>();
        var notes = new List<string>();
        foreach (var (name, o) in subs)
        {
            var run = Play(c, o);
            if (run.FormsSeen != 1) bad.Add($"{name}: {run.FormsSeen} forms");
            if (run.Human.PlansDropped != 1) bad.Add($"{name}: PlansDropped {run.Human.PlansDropped}");
            if (!run.AfterDrop.StartsWith("Choose a zone") && !run.AfterDrop.StartsWith("Choose a position")) bad.Add($"{name}: after the drop the prompt shown was '{run.AfterDrop}'");
            if (run.Human.PlanActive) bad.Add($"{name}: plan still active");
            bad.AddRange(run.Problems.Select(p => $"{name}: {p}"));
            notes.Add($"{name}: dropped ({run.Human.LastPlanDrop}), then '{run.AfterDrop}'");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    // ---------------------------------------------------------------- R3

    private static (bool, string) R3()
    {
        var bad = new List<string>();
        var notes = new List<string>();
        foreach (var id in new[] { "1", "2", "3", "4", "5", "6a", "6b", "6c" })
        {
            var c = JarCase(id);
            SummonRun? found = null;
            bool probed = false, midNull = true, midAsked = false;
            int qualifying = 0;
            var codes = new List<uint>();
            var masks = new Dictionary<uint, uint>();
            List<int>? free = null;
            List<uint>? candidates = null;
            int picks = 0;
            uint lastCode = 0;
            var run = Play(c, new Options
            {
                Lookahead = false,
                OnPresented = (p, set, r) =>
                {
                    if (!r.Ctx.ChainResolving) return;
                    var hint = r.Ctx.PromptHint[0];
                    var code = SummonLookahead.HintCard(hint, _data);
                    bool place = p is PlacePrompt pp && !pp.DisableField && code != 0;
                    bool select = p is SelectCardPrompt && hint == DuelContext.HintSpSummon;
                    if (place || select)
                    {
                        qualifying++;
                        if (!probed) { probed = true; found = SummonLookahead.Probe(r.Recipe, Copy(r.Log), 0); }
                        else if (place && codes.Count == 1)
                        {
                            midAsked = true;
                            if (SummonLookahead.Probe(r.Recipe, Copy(r.Log), 0) != null) midNull = false;
                        }
                    }
                    if (select) { var sc = (SelectCardPrompt)p; candidates = sc.Cards.Select(x => x.Code).ToList(); picks = sc.Min; }
                    if (place)
                    {
                        free ??= Enumerable.Range(0, 5).Where(z => (((PlacePrompt)p).BlockedZones & (1u << z)) == 0).ToList();
                        codes.Add(code);
                        lastCode = code;
                        masks[code] = 0;
                    }
                    if (p is PositionPrompt pos) masks[pos.Code] = pos.Positions;
                },
            });
            bad.AddRange(run.Problems.Select(p => $"case {id}: {p}"));
            if (codes.Count == 0 && candidates == null)
            {
                if (found != null) bad.Add($"case {id}: a run with no summon prompt");
                notes.Add($"case {id}: no prompt, no run");
                continue;
            }
            if (found == null) { bad.Add($"case {id}: Probe found no run"); continue; }
            if (!found.PromptCodes.OrderBy(x => x).SequenceEqual(codes.OrderBy(x => x))) bad.Add($"case {id}: codes [{string.Join(",", found.PromptCodes.Select(Name))}] vs real [{string.Join(",", codes.Select(Name))}]");
            foreach (var e in found.Entries.Where(e => masks.ContainsKey(e.Code)))
                if (e.Positions != masks[e.Code]) bad.Add($"case {id}: {Name(e.Code)} mask 0x{e.Positions:x} vs real 0x{masks[e.Code]:x}");
            if (free != null && !found.FreeZones.SequenceEqual(free)) bad.Add($"case {id}: free zones [{string.Join(",", found.FreeZones)}] vs real [{string.Join(",", free)}]");
            if (candidates != null && (!found.IsSelection || found.Summon != picks || !found.Entries.Select(e => e.Code).SequenceEqual(candidates)))
                bad.Add($"case {id}: selection {found.IsSelection}/{found.Summon} vs real {picks} of {candidates.Count}");
            if (candidates == null && found.Entries.Count != codes.Count) bad.Add($"case {id}: {found.Entries.Count} entries vs {codes.Count} real");
            if (midAsked && !midNull) bad.Add($"case {id}: Probe at the run's 2nd zone prompt was not null");
            notes.Add($"case {id}: {(found.IsSelection ? $"{found.Summon} of {found.Entries.Count}" : $"{found.Entries.Count}")} monsters, zones [{string.Join(",", found.FreeZones)}], {found.Prompts} prompts{(midAsked ? ", null mid-run" : "")}");
        }
        // One ordinary Special Summon (Monster Reborn from the hand on a monster in the GY): no run.
        {
            var c = new Case { Id = "reborn", Actor = Reborn, How = How.Hand, TurnPlayer = 0, Top = new[] { new[] { PotOfGreed }, new[] { PotOfGreed } } };
            c.Placed.Add(new PlacedCard(0, Reborn, Location.Hand, 0, Position.FaceDownDefense));
            c.Placed.Add(new PlacedCard(0, Elf, Location.Grave));
            SummonRun? at = null;
            bool asked = false;
            var run = Play(c, new Options
            {
                Lookahead = false,
                OnPresented = (p, set, r) => { if (p is PlacePrompt && r.Ctx.ChainResolving && !asked) { asked = true; at = SummonLookahead.Probe(r.Recipe, Copy(r.Log), 0); } },
            });
            bad.AddRange(run.Problems.Select(p => $"Monster Reborn: {p}"));
            if (!asked) bad.Add("Monster Reborn: no zone prompt");
            else if (at != null) bad.Add("Monster Reborn: Probe found a run");
            else notes.Add("Monster Reborn: null");
        }
        // A tag duel: null.
        {
            var c = JarCase("1");
            var recipe = Recipe(_data, _scripts, c);
            recipe.Partner0 = new Deck { Name = "p0" };
            recipe.Partner1 = new Deck { Name = "p1" };
            if (SummonLookahead.Probe(recipe, new ResponseLog(), 0) != null) bad.Add("tag duel: Probe found a run");
            else notes.Add("tag duel: null");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    // ---------------------------------------------------------------- R4

    private static (bool, string) R4()
    {
        var bad = new List<string>();
        var notes = new List<string>();
        foreach (var id in new[] { "6c", "6a" })
        {
            var c = JarCase(id);
            List<uint> chosen = new(), left = new();
            string formChecks = "";
            var run = Play(c, new Options
            {
                UseForm = true,
                Shape = (f, w) =>
                {
                    if (!f.IsSelection) { formChecks += "not a selection; "; return; }
                    int first = Enumerable.Range(0, f.Entries.Count).First(i => f.Entries[i].Zone >= 0);
                    f.SetIncluded(first, false);
                    if (f.Problem != "Choose 1 more monster") formChecks += $"one short: Problem '{f.Problem}'; ";
                    bool threw = false;
                    try { f.BuildPlan(); } catch (InvalidOperationException) { threw = true; }
                    if (!threw) formChecks += "BuildPlan with a Problem did not throw; ";
                    f.SetIncluded(first, true);
                    int other = Enumerable.Range(0, f.Entries.Count).First(i => f.Entries[i].Zone < 0);
                    f.SetIncluded(other, true);
                    if (f.Included != f.Summon || f.Problem != null) formChecks += $"over N: {f.Included} included, Problem '{f.Problem}'; ";
                    // The last N (not the defaults), positions left as they are.
                    for (int i = 0; i < f.Entries.Count; i++) f.SetIncluded(i, false);
                    for (int i = f.Entries.Count - 1; i >= 0 && f.Included < f.Summon; i--) f.SetIncluded(i, true);
                    foreach (var e in f.Entries) (e.Zone >= 0 ? chosen : left).Add(e.Code);
                },
            });
            bad.AddRange(run.Problems.Select(p => $"case {id}: {p}"));
            if (formChecks.Length > 0) bad.Add($"case {id}: {formChecks}");
            if (run.FormsSeen != 1 || run.Form == null) { bad.Add($"case {id}: {run.FormsSeen} forms"); continue; }
            if (run.Human.PlansCompleted != 1 || run.Human.PlansDropped != 0) bad.Add($"case {id}: plans completed {run.Human.PlansCompleted}, dropped {run.Human.PlansDropped} ({run.Human.LastPlanDrop})");
            if (run.PresentedAfterForm != 0) bad.Add($"case {id}: {run.PresentedAfterForm} prompt(s) shown after Confirm");
            var field = run.Field0.Select(f => f.code).ToList();
            foreach (var code in chosen) if (!field.Remove(code)) bad.Add($"case {id}: chosen {Name(code)} is not on the field");
            var grave = run.Grave0.ToList();
            foreach (var code in left) if (!grave.Remove(code)) bad.Add($"case {id}: left-out {Name(code)} is not in the GY");
            notes.Add($"case {id}: {run.Form.Summon} of {run.Form.Entries.Count}, summoned {string.Join(", ", chosen.Select(Name))}; GY {string.Join(", ", left.Select(Name))}");
        }
        {
            var run = Play(JarCase("6b"), new Options { UseForm = true });
            bad.AddRange(run.Problems.Select(p => $"case 6b: {p}"));
            var asked = run.Presented.Where(t => t.StartsWith("Choose a zone") || t.StartsWith("Choose a position") || t.StartsWith("Select")).ToList();
            if (run.FormsSeen != 0 || asked.Count > 0) bad.Add($"case 6b: {run.FormsSeen} forms, prompts [{string.Join(" | ", asked)}]");
            var grave = run.Grave0.ToList();
            foreach (var code in new[] { Elf, Celtic, Beaver }) if (!grave.Remove(code)) bad.Add($"case 6b: {Name(code)} is not in the GY");
            notes.Add("case 6b (0 zones): no form, no prompt, the three in the GY");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    // ---------------------------------------------------------------- R5

    private static (bool, string) R5()
    {
        var bad = new List<string>();
        var seen30 = new bool[2];
        string atForm = "";
        int tray1After30 = -1;
        var run = Play(JarCase("1"), new Options
        {
            UseForm = true,
            Peek = true,
            OnPresented = (p, set, r) =>
            {
                if (set.Form == null || atForm.Length > 0) return;
                var own = r.Tracker.OpenTray(0);
                atForm = $"trays [{string.Join(",", r.Tracker.Trays.Select(t => t.Player))}]";
                if (r.Tracker.Trays.Any(t => t.Player == 1)) bad.Add("at the form's first prompt the tracker holds a tray for the other seat");
                if (own == null) { bad.Add("no tray of your own at the form"); return; }
                var mine = own.Cards.Select(x => x.Code).ToList();
                var runFound = r.Runs.LastOrDefault();
                if (runFound == null) { bad.Add("no SummonRun"); return; }
                foreach (var e in runFound.Entries) if (!mine.Contains(e.Code)) bad.Add($"the run names {Name(e.Code)}, not one of your five");
                foreach (var f in runFound.Fates) if (f.index >= own.Cards.Count || own.Cards[f.index].Code != f.code) bad.Add($"a prediction names {Name(f.code)} #{f.index}, not one of your five");
            },
            OnMessage = (m, r) =>
            {
                if (m[0] == Msg.ConfirmDecktop) { seen30[m[1] & 1] = true; if ((m[1] & 1) == 1) tray1After30 = r.Tracker.OpenTray(1)?.Cards.Count ?? 0; }
                for (int s = 0; s < 2; s++)
                    if (!seen30[s] && r.Tracker.Trays.Any(t => t.Player == s)) { bad.Add($"seat {s}'s tray exists before its own message 30 (message {m[0]})"); seen30[s] = true; }
            },
        });
        bad.AddRange(run.Problems);
        if (atForm.Length == 0) bad.Add("no form");
        if (tray1After30 != 5) bad.Add($"the other seat's tray after its 30 holds {tray1After30} cards");
        return (bad.Count == 0, bad.Count == 0 ? $"at the form: {atForm}; run and predictions name only your five; the other tray opened at its own 30 with 5 cards" : string.Join("; ", bad.Distinct()));
    }

    // ---------------------------------------------------------------- R6

    private static (bool, string) R6()
    {
        var bad = new List<string>();
        var notes = new List<string>();
        var cases = new List<(string name, Case c, bool form)>();
        foreach (var id in new[] { "1", "2", "3", "4", "5", "6a", "6b", "6c", "8", "7" }) cases.Add(($"case {id}", JarCase(id), true));
        cases.Add(("Pot of Duality", Survey(PotOfDuality), false));
        foreach (var (name, c, form) in cases)
        {
            var run = Play(c, new Options { UseForm = form });
            bad.AddRange(run.Problems.Select(p => $"{name}: {p}"));
            if (run.ClosedEarly.Length > 0) bad.Add($"{name}: {run.ClosedEarly}");
            var fates = new List<string>();
            foreach (var (seat, cards) in run.Reveals)
            {
                if (!run.TrayAtSolved.TryGetValue(seat, out var tray) || !tray.Closed) { bad.Add($"{name}: seat {seat}'s tray not closed at CHAIN_SOLVED"); continue; }
                var truth = Truth(run, seat, tray);
                for (int i = 0; i < tray.Cards.Count; i++)
                    if (tray.Cards[i].Fate != truth[i] || tray.Cards[i].Predicted) bad.Add($"{name}: seat {seat} #{i} {Name(tray.Cards[i].Code)} tracker {tray.Cards[i].Fate}{(tray.Cards[i].Predicted ? " (predicted)" : "")}, really {truth[i]}");
                fates.Add($"seat {seat} {string.Join("/", tray.Cards.Select(x => Short(x.Fate)))}");
            }
            foreach (var found in run.Runs.Where(r => r != null))
            {
                if (!run.TrayAtSolved.TryGetValue(found!.Player, out var tray)) continue;
                foreach (var (code, index, fate) in found.Fates)
                    if (tray.Cards[index].Code != code || tray.Cards[index].Fate != fate) bad.Add($"{name}: predicted {Name(code)} #{index} {fate}, really {tray.Cards[index].Fate}");
                if (found.Fates.Count > 0) fates.Add($"{found.Fates.Count} predicted");
            }
            if (run.Reveals.Count == 0) bad.Add($"{name}: no reveal");
            notes.Add($"{name}: {string.Join(", ", fates)}");
        }
        // Two copies of one card: Elf, Elf, Pot of Greed, Pot of Greed, Beaver; 2 free zones; the second Elf and Beaver chosen.
        {
            var c = JarCase("6c");
            c.Id = "copies";
            c.Top = new[] { new[] { Elf, Elf, PotOfGreed, PotOfGreed, Beaver }, c.Top[1] };
            var run = Play(c, new Options
            {
                Lookahead = false,
                PickSelection = (sc, r) =>
                {
                    var revealed = r.Reveals.First(x => x.seat == 0).cards;
                    int elf2 = sc.Cards.FindIndex(x => x.Code == Elf && x.Sequence == revealed[1].Sequence);
                    int beaver = sc.Cards.FindIndex(x => x.Code == Beaver);
                    return new[] { elf2, beaver };
                },
            });
            bad.AddRange(run.Problems.Select(p => $"two copies: {p}"));
            if (!run.TrayAtSolved.TryGetValue(0, out var tray)) bad.Add("two copies: no tray");
            else
            {
                // Case 6c's clicks set every monster face-down Defense.
                var want = new[] { RevealFate.ToGraveyard, RevealFate.Set, RevealFate.ToHand, RevealFate.ToHand, RevealFate.Set };
                var got = tray.Cards.Select(x => x.Fate).ToArray();
                if (!got.SequenceEqual(want)) bad.Add($"two copies: fates {string.Join("/", got)}, want {string.Join("/", want)}");
                else notes.Add($"two copies: {string.Join("/", got.Select(Short))}");
            }
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad.Take(12)));
    }

    private static string Short(RevealFate f) => f switch
    {
        RevealFate.Summoned => "S", RevealFate.Set => "set", RevealFate.ToHand => "H", RevealFate.ToGraveyard => "GY", RevealFate.Deck => "D",
        RevealFate.Banished => "B", RevealFate.Pending => "?", _ => "E",
    };

    /// <summary>Where each revealed card really is at the end, from the core (a code found once is used once).</summary>
    private static RevealFate[] Truth(StagedRun run, int seat, RevealTray tray)
    {
        var places = FinalPlaces(run, seat);
        var result = new RevealFate[tray.Cards.Count];
        for (int i = 0; i < tray.Cards.Count; i++)
        {
            var code = tray.Cards[i].Code;
            int at = places.FindIndex(p => p.code == code);
            result[i] = at < 0 ? RevealFate.Elsewhere : places[at].fate;
            if (at >= 0) places.RemoveAt(at);
        }
        return result;
    }

    private static List<(uint code, RevealFate fate)> FinalPlaces(StagedRun run, int seat) =>
        run.FinalBySeat.TryGetValue(seat, out var list) ? list.ToList() : new List<(uint, RevealFate)>();

    // ---------------------------------------------------------------- R7

    private static (bool, string) R7()
    {
        var bad = new List<string>();
        var notes = new List<string>();
        var c = JarCase("1");
        var viewers = new (string name, int viewer, int hidden, string n0, string n1, bool tracker)[]
        {
            ("you (seat 0)", 0, 1, "You", "Ryo", true), ("seat 1", 1, 0, "Ann", "You", true), ("a watcher", -1, -1, "Ann", "Ryo", true), ("you, no tracker", 0, 1, "You", "Ryo", false),
        };
        var lines = viewers.Select(_ => new List<string>()).ToArray();
        var run = Play(c, new Options { Lookahead = false }); // case 1's clicks: two of the three face-down, so message 36 comes
        // Replay the same answers with four narrators listening.
        {
            var recipe = Recipe(_data, _scripts, c);
            using var duel = recipe.Create();
            var feed = new ReplayFeed(run.Log.Responses);
            var runner = new DuelRunner(duel, new ReplayDuelist(feed), new ReplayDuelist(feed));
            var tracker = new RevealTracker();
            runner.MessageReceived += tracker.Observe;
            for (int v = 0; v < viewers.Length; v++)
            {
                var vw = viewers[v];
                var n = new DuelNarrator(_data, vw.n0, vw.n1) { Viewer = vw.viewer, HiddenPlayer = vw.hidden, Reveals = vw.tracker ? tracker : null };
                n.CodeAt = place => BoardState.PublicCodeAt(duel, place);
                var mine = lines[v];
                n.Line += l => mine.Add(l);
                runner.MessageReceived += n.Handle;
            }
            for (int s = 0; s < 4000 && runner.Step(); s++) if (runner.IsWaiting && feed.Finished) break;
        }
        string Names(uint[] codes) => string.Join(", ", codes.Select(Name));
        uint[] top0 = c.Top[0], top1 = c.Top[1];
        for (int v = 0; v < viewers.Length; v++)
        {
            var vw = viewers[v];
            var l = lines[v];
            string r0 = $"  {(vw.n0 == "You" ? "You reveal" : vw.n0 + " reveals")} {Names(top0)}", r1 = $"  {(vw.n1 == "You" ? "You reveal" : vw.n1 + " reveals")} {Names(top1)}";
            if (!l.Contains(r0)) bad.Add($"{vw.name}: no line '{r0.Trim()}'");
            if (!l.Contains(r1)) bad.Add($"{vw.name}: no line '{r1.Trim()}'");
            int shuffles = l.Count(x => x == "  Face-down monsters are shuffled");
            if (shuffles != 1) bad.Add($"{vw.name}: {shuffles} shuffle lines");
            // The hidden seat's add line: named with the tracker, "a card" without.
            if (vw.hidden >= 0)
            {
                var who = vw.hidden == 0 ? vw.n0 : vw.n1;
                var add = l.FirstOrDefault(x => x.StartsWith($"  {who} adds "));
                if (add == null) bad.Add($"{vw.name}: no add line for {who}");
                else if (vw.tracker && add.Contains("a card")) bad.Add($"{vw.name}: '{add.Trim()}' does not name the revealed cards");
                else if (!vw.tracker && !add.Contains("a card, a card")) bad.Add($"{vw.name}: with no tracker '{add.Trim()}' should say 'a card' as before");
                if (v == 0 && add != null) notes.Add($"'{add.Trim()}'");
            }
        }
        // Case 8 (face-down on both sides): no 36, no shuffle line.
        {
            var r8 = Play(JarCase("8"), new Options { Lookahead = false });
            int lines8 = r8.Lines.Count(x => x.Contains("are shuffled"));
            if (r8.Shuffles36 != 0 || lines8 != 0) bad.Add($"case 8: {r8.Shuffles36} message(s) 36, {lines8} shuffle line(s)");
        }
        if (run.Shuffles36 != 1) bad.Add($"case 1: {run.Shuffles36} message(s) 36");
        // Synthetic: a card the hidden seat adds that was not revealed stays "a card"; 30 and 36 do not flush the add line.
        {
            var tracker = new RevealTracker();
            var n = new DuelNarrator(_data, "You", "Ryo") { Viewer = 0, HiddenPlayer = 1, Reveals = tracker };
            var got = new List<string>();
            n.Line += got.Add;
            void Feed(byte[] m) { tracker.Observe(m); n.Handle(m); }
            Feed(Reveal(1, (Skull, 10), (DarkHole, 9)));
            Feed(MoveMsg(Skull, 1, Location.Deck, 10, 1, Location.Hand, 0));
            Feed(MoveMsg(BlueEyes, 1, Location.Deck, 3, 1, Location.Hand, 1));
            Feed(Reveal(0, (Elf, 7)));
            Feed(new byte[] { Msg.ShuffleSetCard, (byte)Location.MZone, 1, 0, (byte)Location.MZone, 0, 0, 0, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
            Feed(new byte[] { Msg.ChainEnd });
            int reveal = got.FindIndex(x => x.StartsWith("  You reveal")), shuffle = got.FindIndex(x => x.Contains("are shuffled")), add = got.FindIndex(x => x.StartsWith("  Ryo adds"));
            if (reveal < 0 || shuffle < 0 || add < 0 || add < reveal || add < shuffle) bad.Add($"synthetic: lines [{string.Join(" | ", got.Select(x => x.Trim()))}] (the add line must follow the reveal and shuffle lines)");
            else if (got[add].Trim() != $"Ryo adds {Name(Skull)}, a card from the Deck to the hand") bad.Add($"synthetic: '{got[add].Trim()}'");
            else notes.Add($"synthetic: '{got[add].Trim()}' after the reveal and shuffle lines");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    private static byte[] Reveal(byte player, params (uint code, uint seq)[] cards)
    {
        var b = new List<byte> { Msg.ConfirmDecktop, player };
        b.AddRange(BitConverter.GetBytes((uint)cards.Length));
        foreach (var (code, seq) in cards) { b.AddRange(BitConverter.GetBytes(code)); b.Add(player); b.Add((byte)Location.Deck); b.AddRange(BitConverter.GetBytes(seq)); }
        return b.ToArray();
    }

    private static byte[] MoveMsg(uint code, byte c1, uint l1, uint s1, byte c2, uint l2, uint s2)
    {
        var b = new List<byte> { Msg.Move };
        b.AddRange(BitConverter.GetBytes(code));
        b.Add(c1); b.Add((byte)l1); b.AddRange(BitConverter.GetBytes(s1)); b.AddRange(BitConverter.GetBytes(0u));
        b.Add(c2); b.Add((byte)l2); b.AddRange(BitConverter.GetBytes(s2)); b.AddRange(BitConverter.GetBytes(0u));
        b.AddRange(BitConverter.GetBytes(0u));
        return b.ToArray();
    }

    // ---------------------------------------------------------------- R11 to R15 (the fix round), R16 and R17 (tokens)

    internal const uint UnexpectedDai = 911883;

    /// <summary>Unexpected Dai from the hand with no monsters: "Special Summon 1 Level 4 or lower Normal Monster from the Deck", 7 targets.</summary>
    private static Case DaiCase() => new Case
    {
        Id = "dai", Actor = UnexpectedDai, How = How.Hand, TurnPlayer = 0,
        Top = new[] { new[] { PotOfGreed, Celtic, Beaver, BattleOx }, new[] { PotOfGreed, PotOfGreed } },
        Below = new[] { new[] { Gemini, Alexandrite, Vorse, Elf, DarkHole }, new[] { PotOfGreed, DarkHole, Reborn } },
        Placed = { new PlacedCard(0, UnexpectedDai, Location.Hand, 0, Position.FaceDownDefense) },
    };

    private static (bool, string) R11()
    {
        var bad = new List<string>();
        var c = DaiCase();
        string selection = "";
        int probedAtSelection = -1;
        var form = Play(c, new Options
        {
            UseForm = true,
            OnPresented = (p, set, r) =>
            {
                if (p is SelectCardPrompt sc && r.Ctx.PromptHint[0] == DuelContext.HintSpSummon)
                {
                    selection = $"{sc.Min} of {sc.Cards.Count}{(set.Form != null ? " with a form" : "")}";
                    probedAtSelection = r.Human.ProbesRun; // the selection is the link's first prompt: any probe so far was for it
                }
            },
        });
        var clicks = Play(c, new Options { Lookahead = false });
        bad.AddRange(form.Problems.Concat(clicks.Problems));
        if (selection == "") bad.Add("no 509 selection was shown");
        if (form.FormsSeen != 0) bad.Add($"{form.FormsSeen} form(s) ({selection})");
        if (probedAtSelection != 0) bad.Add($"the selection (not every candidate in an open tray) was probed ({probedAtSelection})");
        if (!form.Log.Responses.Zip(clicks.Log.Responses).All(x => x.First.SequenceEqual(x.Second)) || form.Log.Responses.Count != clicks.Log.Responses.Count)
            bad.Add($"ResponseLogs differ{FirstDiff(form.Log, clicks.Log)}");
        if (form.Field0.Count != 1) bad.Add($"{form.Field0.Count} monster(s) summoned");
        return (bad.Count == 0, bad.Count == 0 ? $"selection {selection}, no form; {form.Human.ProbesRun} probe(s); log {LogHash(form.Log.Responses)} = clicks" : string.Join("; ", bad));
    }

    private static (bool, string) R12()
    {
        var bad = new List<string>();
        var notes = new List<string>();
        // Monster Reborn: one zone prompt with a card hint; no cheap test tells it from a Soul Charge-style multi-summon with no tray, so it probes once.
        {
            var c = new Case { Id = "reborn", Actor = Reborn, How = How.Hand, TurnPlayer = 0, Top = new[] { new[] { PotOfGreed }, new[] { PotOfGreed } } };
            c.Placed.Add(new PlacedCard(0, Reborn, Location.Hand, 0, Position.FaceDownDefense));
            c.Placed.Add(new PlacedCard(0, Elf, Location.Grave));
            var run = Play(c, new Options { UseForm = true });
            bad.AddRange(run.Problems.Select(p => $"Monster Reborn: {p}"));
            if (run.Human.ProbesRun != 1 || run.FormsSeen != 0) bad.Add($"Monster Reborn: {run.Human.ProbesRun} probes, {run.FormsSeen} forms (want 1, 0)");
            notes.Add($"Monster Reborn {run.Human.ProbesRun}");
        }
        // Cyber Jar, the happy path: one probe for the one form.
        {
            var run = Play(JarCase("1"), new Options { UseForm = true });
            bad.AddRange(run.Problems.Select(p => $"case 1: {p}"));
            if (run.Human.ProbesRun != 1 || run.FormsSeen != 1 || run.Human.PlansCompleted != 1) bad.Add($"case 1: {run.Human.ProbesRun} probes, {run.FormsSeen} forms, {run.Human.PlansCompleted} plans completed (want 1, 1, 1)");
            notes.Add($"Cyber Jar {run.Human.ProbesRun}");
        }
        // A run dropped at monster 1 (a wrong code): its later zone and position prompts are shown as today, with no new probe.
        {
            int shown = 0;
            var run = Play(JarCase("1"), new Options
            {
                UseForm = true,
                Tamper = p => { foreach (var s in p.Steps) s.Code ^= 1; },
                OnPresented = (p, set, r) => { if (r.Human.PlansDropped > 0 && p is PlacePrompt) shown++; },
            });
            bad.AddRange(run.Problems.Select(p => $"dropped: {p}"));
            if (run.Human.PlansDropped != 1) bad.Add($"dropped: PlansDropped {run.Human.PlansDropped}");
            if (shown < 2) bad.Add($"dropped: only {shown} zone prompt(s) shown after the drop");
            if (run.Human.ProbesRun != 1) bad.Add($"dropped: {run.Human.ProbesRun} probes (want 1; {shown} zone prompts after the drop)");
            notes.Add($"dropped run {run.Human.ProbesRun} ({shown} zone prompts after the drop)");
        }
        // A form shown and not used (the player clicks every prompt): one probe for the whole run.
        {
            int zones = 0;
            var run = Play(JarCase("1"), new Options { OnPresented = (p, set, r) => { if (p is PlacePrompt) zones++; } });
            bad.AddRange(run.Problems.Select(p => $"form not used: {p}"));
            if (run.Human.ProbesRun != 1 || zones != 3) bad.Add($"form not used: {run.Human.ProbesRun} probes over {zones} zone prompts (want 1 over 3)");
            notes.Add($"form not used {run.Human.ProbesRun} over {zones} zone prompts");
        }
        // Soul Charge (3 from the GY, no tray): counted, not asserted beyond "once per link".
        {
            var run = Play(Survey(SoulCharge), new Options { UseForm = true });
            if (run.Human.ProbesRun != 1) bad.Add($"Soul Charge: {run.Human.ProbesRun} probes");
            notes.Add($"Soul Charge {run.Human.ProbesRun}");
        }
        return (bad.Count == 0, bad.Count == 0 ? "probes: " + string.Join(", ", notes) : string.Join("; ", bad));
    }

    private static (bool, string) R13()
    {
        var bad = new List<string>();
        var notes = new List<string>();
        // Ryo (hidden) reveals the top two (Skull at 10, Dark Hole at 9). A second Skull at 3 that was not revealed leaves
        // the Deck first: not claimed, not named. Then the revealed Skull (now at 9: the card below it left) is named.
        {
            var tracker = new RevealTracker();
            var n = new DuelNarrator(_data, "You", "Ryo") { Viewer = 0, HiddenPlayer = 1, Reveals = tracker };
            var got = new List<string>();
            n.Line += got.Add;
            void Feed(byte[] m) { tracker.Observe(m); n.Handle(m); }
            Feed(Reveal(1, (Skull, 10), (DarkHole, 9)));
            var hidden = MoveMsg(Skull, 1, Location.Deck, 3, 1, Location.Hand, 0);
            bool claimedBefore = tracker.WasRevealed(Skull, new CardRef(Skull, 1, Location.Deck, 3), new CardRef(Skull, 1, Location.Hand, 0));
            Feed(hidden);
            var skull = tracker.OpenTray(1)!.Cards.First(x => x.Code == Skull);
            if (claimedBefore) bad.Add("WasRevealed named the copy from #3");
            if (skull.Now != null) bad.Add($"the tray's Skull was claimed by the copy from #3 (now {skull.Now})");
            Feed(MoveMsg(Skull, 1, Location.Deck, 9, 1, Location.Hand, 1));
            if (skull.Now == null) bad.Add("the revealed Skull (followed to #9) was not claimed");
            // Asked after the tracker saw both moves (the app may wire the narrator either side of the tracker).
            if (!tracker.WasRevealed(Skull, new CardRef(Skull, 1, Location.Deck, 9), new CardRef(Skull, 1, Location.Hand, 1))) bad.Add("WasRevealed does not name the revealed Skull");
            if (tracker.WasRevealed(Skull, new CardRef(Skull, 1, Location.Deck, 3), new CardRef(Skull, 1, Location.Hand, 0))) bad.Add("WasRevealed names the copy from #3");
            Feed(new byte[] { Msg.ChainEnd });
            var adds = got.Where(x => x.StartsWith("  Ryo adds")).Select(x => x.Trim()).ToList();
            // In the order they left the Deck: the copy from #3 first, never named (R7 checks that tray cards are named).
            if (adds.Count != 1 || !adds[0].StartsWith("Ryo adds a card, ")) bad.Add($"lines [{string.Join(" | ", adds)}], want 'Ryo adds a card, ...'");
            else notes.Add($"'{adds[0]}'");
        }
        // DRAW: the top tray card still in the Deck, when the drawn code is its code.
        {
            var tracker = new RevealTracker();
            tracker.Observe(Reveal(0, (Elf, 7), (Celtic, 6)));
            tracker.Observe(DrawMsg(0, Celtic)); // not the top card: not claimed
            var tray = tracker.OpenTray(0)!;
            if (tray.Cards.Any(x => x.Now != null)) bad.Add("a draw of another code claimed a tray card");
            tracker.Observe(DrawMsg(0, Elf));
            var elf = tray.Cards.First(x => x.Code == Elf);
            if (elf.Now == null || elf.Fate != RevealFate.ToHand) bad.Add($"the drawn top card: fate {elf.Fate}");
        }
        // After SHUFFLE_DECK the core does not say where the tray cards went: no move claims one.
        {
            var tracker = new RevealTracker();
            tracker.Observe(Reveal(0, (Elf, 7), (Celtic, 6)));
            tracker.Observe(new byte[] { Msg.ShuffleDeck, 0 });
            tracker.Observe(MoveMsg(Elf, 0, Location.Deck, 2, 0, Location.Hand, 0));
            if (tracker.OpenTray(0)!.Cards.Any(x => x.Now != null)) bad.Add("after a shuffle a move claimed a tray card");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) + "; draw and shuffle ok" : string.Join("; ", bad));
    }

    private static byte[] DrawMsg(byte player, uint code)
    {
        var b = new List<byte> { Msg.Draw, player };
        b.AddRange(BitConverter.GetBytes(1u));
        b.AddRange(BitConverter.GetBytes(code));
        b.AddRange(BitConverter.GetBytes(Position.FaceDownDefense));
        return b.ToArray();
    }

    private static (bool, string) R14()
    {
        // Case 4's plan (one monster) gets one more step the core will never ask for (a Blue-Eyes): the link ends with it open.
        var run = Play(JarCase("4"), new Options
        {
            UseForm = true,
            OneMorePrompt = true,
            Tamper = p =>
            {
                p.Steps.Add(new SummonEntry { Code = BlueEyes, Positions = 0x05, Position = Position.FaceUpAttack, Zone = 4 });
                typeof(SummonPlan).GetField("Placed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(p, new bool[p.Steps.Count]);
                typeof(SummonPlan).GetField("Positioned", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(p, new bool[p.Steps.Count]);
            },
        });
        var h = run.Human;
        var bad = new List<string>(run.Problems);
        if (!run.AfterEnd) bad.Add("no prompt after CHAIN_END");
        if (h.PlansEndedEarly != 1 || h.PlansDropped != 0 || h.LastPlanDrop != "" || h.PlanActive)
            bad.Add($"ended early {h.PlansEndedEarly}, dropped {h.PlansDropped} ('{h.LastPlanDrop}'), active {h.PlanActive} (want 1, 0, '', false)");
        if (run.Field0.Count != 1) bad.Add($"{run.Field0.Count} monsters on the field");
        return (bad.Count == 0, bad.Count == 0 ? $"PlansEndedEarly 1, PlansDropped 0, no drop line" : string.Join("; ", bad));
    }

    private static (bool, string) R15()
    {
        var bad = new List<string>();
        CardRef At(byte con, uint loc, uint pos) => new CardRef(1, con, loc, 0, pos);
        const uint nowhere = 0;
        var cases = new (string name, CardRef from, bool tray, bool want)[]
        {
            ("own Deck, revealed in the open tray", At(0, Location.Deck, Position.FaceDownDefense), true, true),
            ("own Deck, not revealed", At(0, Location.Deck, Position.FaceDownDefense), false, false),
            ("the opponent's Deck", At(1, Location.Deck, Position.FaceDownDefense), true, false),
            ("own hand", At(0, Location.Hand, 0), false, true),
            ("the opponent's hand", At(1, Location.Hand, 0), false, false),
            ("a GY", At(1, Location.Grave, Position.FaceUpAttack), false, true),
            ("the opponent's face-down banished", At(1, Location.Removed, Position.FaceDownAttack), false, false),
            ("the opponent's face-up banished", At(1, Location.Removed, Position.FaceUpAttack), false, true),
            ("the opponent's face-down monster", At(1, Location.MZone, Position.FaceDownDefense), false, false),
            ("the opponent's face-up monster", At(1, Location.MZone, Position.FaceUpAttack), false, true),
            ("own face-down monster", At(0, Location.MZone, Position.FaceDownDefense), false, true),
            ("the opponent's face-down Extra Deck", At(1, Location.Extra, Position.FaceDownDefense), false, false),
            ("an Xyz material", At(1, Location.MZone | 0x80, 0), false, true),
        };
        foreach (var (name, from, tray, want) in cases)
            if (SummonLookahead.PublicOrigin(from, 0, tray, isToken: false) != want) bad.Add($"{name}: {!want}");
        // JAK-129: from nowhere, only a token is known; being a token opens no hidden place.
        var created = new (string name, CardRef from, bool token, bool want)[]
        {
            ("a token made by an effect", At(0, nowhere, 0), true, true), ("another card made by an effect", At(0, nowhere, 0), false, false),
            ("a token in the opponent's hand", At(1, Location.Hand, 0), true, false),
        };
        foreach (var (name, from, token, want) in created)
            if (SummonLookahead.PublicOrigin(from, 0, false, token) != want) bad.Add($"{name}: {!want}");
        // On the core: an effect that makes two real cards out of nothing gives no form.
        var real = Play(TokenMaker($"put({Elf},POS_FACEUP) put({Celtic},POS_FACEUP)"), new Options { UseForm = true });
        bad.AddRange(real.Problems.Select(p => $"two real cards made by an effect: {p}"));
        if (real.FormsSeen != 0 || real.Human.ProbesRun == 0 || !real.Field0.Any(f => f.code == Elf) || !real.Field0.Any(f => f.code == Celtic))
            bad.Add($"two real cards made by an effect: {real.FormsSeen} form(s), {real.Human.ProbesRun} probe(s), field [{string.Join(", ", real.Field0.Select(f => Name(f.code)))}]");
        return (bad.Count == 0, bad.Count == 0 ? $"{cases.Length + created.Length} origins as expected; two real cards made by an effect: no form; every form in R1/R4 passed the guard" : string.Join("; ", bad));
    }

    /// <summary>Scapegoat's staging with a test script that runs <paramref name="body"/> when it resolves: put(code, positions) makes a
    /// card and Special Summons it to its player's field.</summary>
    private static Case TokenMaker(string body)
    {
        var c = Survey(Scapegoat);
        c.Scripts[Scapegoat] = "local s,id=GetID()\nfunction s.initial_effect(c)\n\tlocal e1=Effect.CreateEffect(c)\n\te1:SetType(EFFECT_TYPE_ACTIVATE)\n"
            + "\te1:SetCode(EVENT_FREE_CHAIN)\n\te1:SetOperation(s.activate)\n\tc:RegisterEffect(e1)\nend\n"
            + "function s.activate(e,tp)\n\tlocal function put(code,pos) Duel.SpecialSummonStep(Duel.CreateToken(tp,code),0,tp,tp,false,false,pos) end\n"
            + "\tlocal function revive(code) Duel.SpecialSummonStep(Duel.GetFirstMatchingCard(Card.IsCode,tp,LOCATION_GRAVE,0,nil,code),0,tp,tp,false,false,POS_FACEUP) end\n"
            // show(n): the top n cards of the player's Deck are revealed (their tray); pull(code): one of them is summoned; rest(): the others go to the hand.
            + "\tlocal tray\n\tlocal function show(n) Duel.DisableShuffleCheck() tray=Duel.GetDecktopGroup(tp,n) Duel.ConfirmDecktop(tp,n) end\n"
            + "\tlocal function pull(code) local c=tray:Filter(Card.IsCode,nil,code):GetFirst() tray:RemoveCard(c) Duel.DisableShuffleCheck() Duel.SpecialSummonStep(c,0,tp,tp,false,false,POS_FACEUP) end\n"
            + "\tlocal function rest() Duel.DisableShuffleCheck() Duel.SendtoHand(tray,nil,REASON_EFFECT) end\n"
            + $"\t{body}\n\tDuel.SpecialSummonComplete()\nend\n";
        return c;
    }

    private const uint StrayLambs = 60764581, HippoCarnival = 18027138, JarOfGreed = 83968380;

    /// <summary>The generic staging with <paramref name="link1"/> activated from the hand and <paramref name="link2"/> chained to it (a Trap: Set beforehand).</summary>
    private static Case Chained(uint link1, uint link2)
    {
        var c = Survey(link1);
        c.ChainWith = link2;
        bool trap = (_data.Get(link2)!.Type & CardType.Trap) != 0;
        c.Placed.Add(new PlacedCard(0, link2, trap ? Location.SZone : Location.Hand, trap ? 0u : 1u, Position.FaceDownDefense));
        return c;
    }

    private const uint Sheep = Scapegoat + 1; // the first of the four Sheep Tokens (73915052 to 73915055)

    private static (bool, string) R16()
    {
        const uint attack = Position.FaceUpAttack, defense = Position.FaceUpDefense, faceUp = attack | defense;
        static (uint, uint, uint)[] Sheeps() => Enumerable.Range(0, 4).Select(i => (Sheep + (uint)i, 0u, defense)).ToArray();
        var bad = new List<string>();
        var notes = new List<string>();
        var cases = new (string name, Case c, (uint code, uint positions, uint landsIn)[] want, int[] free)[]
        {
            ("Scapegoat", Survey(Scapegoat), Sheeps(), new[] { 1, 2, 3, 4 }),
            ("Phantasmal Martyrs", Survey(PhantasmalMartyrs), Enumerable.Repeat((PhantasmalMartyrs + 1, 0u, attack), 3).ToArray(), new[] { 1, 2, 3, 4 }),
            ("Stray Lambs", Survey(StrayLambs), new[] { (StrayLambs + 1, 0u, defense), (StrayLambs + 2, 0u, defense) }, new[] { 1, 2, 3, 4 }),
            ("Hippo Carnival", Survey(HippoCarnival), Enumerable.Range(1, 3).Select(i => (HippoCarnival + (uint)i, faceUp, 0u)).ToArray(), new[] { 1, 2, 3, 4 }),
            // What another link of the chain draws, before or after the tokens' own link, is no matter.
            ("Scapegoat chained to Pot of Greed (draws after it)", Chained(PotOfGreed, Scapegoat), Sheeps(), new[] { 1, 2, 3, 4 }),
            ("Jar of Greed chained to Scapegoat (draws before it)", Chained(Scapegoat, JarOfGreed), Sheeps(), new[] { 1, 2, 3, 4 }),
            // A token that is asked its position, and a card that is no token, name no LandsIn.
            ("a mix (test script)", TokenMaker($"put({Sheep},POS_FACEUP_ATTACK) put({Sheep + 1},POS_FACEUP_DEFENSE) revive({Elf}) put({Sheep + 2},POS_FACEUP)"),
                new[] { (Sheep, 0u, attack), (Sheep + 1, 0u, defense), (Elf, faceUp, 0u), (Sheep + 2, faceUp, 0u) }, new[] { 1, 2, 3, 4 }),
        };
        foreach (var (name, c, want, free) in cases)
        {
            // The form with other zones and positions than the defaults, and the same wishes clicked prompt by prompt.
            var wishes = new Choices();
            string got = "", zones = "";
            long fast = SummonLookahead.FastProbes, slow = SummonLookahead.ReplayProbes, fell = SummonLookahead.ProbeFallbacks, differ = SummonLookahead.ProbeDisagreements;
            var (useScratch, verify) = (TurnPlanner.UseScratch, TurnPlanner.VerifyScratch);
            TurnPlanner.UseScratch = TurnPlanner.VerifyScratch = true;
            StagedRun form;
            try
            {
                form = Play(c, new Options
                {
                    UseForm = true,
                    Shape = (f, w) =>
                    {
                        got = Listed(f.Entries.Select(e => (e.Code, e.Positions, e.LandsIn)));
                        zones = string.Join(",", f.FreeZones);
                        Reshape(f, w);
                        foreach (var e in f.Entries) wishes.Add(e.Code, e.Zone, e.Position);
                    },
                });
            }
            finally { (TurnPlanner.UseScratch, TurnPlanner.VerifyScratch) = (useScratch, verify); }
            if (form.FormsSeen != 1) { bad.Add($"{name}: {form.FormsSeen} forms"); continue; }
            if (got != Listed(want)) bad.Add($"{name}: entries [{got}], want [{Listed(want)}]");
            if (zones != string.Join(",", free)) bad.Add($"{name}: free zones [{zones}], want [{string.Join(",", free)}]");
            (fast, slow, fell, differ) = (SummonLookahead.FastProbes - fast, SummonLookahead.ReplayProbes - slow, SummonLookahead.ProbeFallbacks - fell, SummonLookahead.ProbeDisagreements - differ);
            if (fast != 1 || slow != 1 || fell != 0 || differ != 0) bad.Add($"{name}: {fast} probe(s) on a scratch lane, {slow} on the replay path, {fell} fallback(s), {differ} disagreement(s) (want 1, 1, 0, 0)");
            if (form.Human.PlansCompleted != 1 || form.Human.PlansDropped != 0) bad.Add($"{name}: plans completed {form.Human.PlansCompleted}, dropped {form.Human.PlansDropped} ({form.Human.LastPlanDrop})");
            if (form.PresentedAfterForm != 0) bad.Add($"{name}: {form.PresentedAfterForm} prompt(s) shown after Confirm");
            if (c.ChainWith != 0 && (!form.Grave0.Contains(c.Actor) || !form.Grave0.Contains(c.ChainWith) || form.Hand0.Count != (c.Actor == PotOfGreed ? 2 : 1)))
                bad.Add($"{name}: the chain did not resolve as staged ({form.Hand0.Count} card(s) drawn)");
            foreach (var (entry, wish) in want.Zip(wishes.ByCode.Where(kv => kv.Value.Count > 0).SelectMany(kv => kv.Value.Select(v => (kv.Key, v.zone, v.pos)))))
                if (!form.Zones0.Contains((wish.zone, wish.Key, entry.positions != 0 ? wish.pos : entry.landsIn))) bad.Add($"{name}: {Name(wish.Key)} is not in zone {wish.zone} in the position expected");
            var clicks = Play(c, new Options { Clicks = wishes, Lookahead = false });
            bad.AddRange(form.Problems.Concat(clicks.Problems).Select(p => $"{name}: {p}"));
            if (form.Log.Responses.Count != clicks.Log.Responses.Count || !form.Log.Responses.Zip(clicks.Log.Responses).All(p => p.First.SequenceEqual(p.Second)))
                bad.Add($"{name}: ResponseLogs differ{FirstDiff(form.Log, clicks.Log)}");
            if (form.Hash != clicks.Hash) bad.Add($"{name}: final states differ");
            notes.Add($"{name}: [{got}], zones [{zones}], log {LogHash(form.Log.Responses)} = clicks");
        }
        // Tokens for the opponent's field are not in the form's zones: prompt by prompt, as before.
        {
            var run = Play(Survey(Chewbone), new Options { UseForm = true });
            bad.AddRange(run.Problems.Select(p => $"Chewbone: {p}"));
            int asked = run.Presented.Count(t => t.StartsWith("Choose a zone"));
            if (run.FormsSeen != 0 || asked == 0) bad.Add($"Chewbone (tokens for the opponent's field): {run.FormsSeen} form(s), {asked} zone prompt(s)");
            else notes.Add($"Chewbone (tokens for the opponent's field): no form, {asked} zone prompts");
        }
        // Copy() and the fingerprint hold every field of an entry (a new one is easily forgotten).
        foreach (var field in typeof(SummonEntry).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
        {
            var e = new SummonEntry();
            field.SetValue(e, Convert.ChangeType(77, field.FieldType));
            if (!Equals(field.GetValue(e.Copy()), field.GetValue(e))) bad.Add($"SummonEntry.Copy() loses {field.Name}");
            if (SummonLookahead.Fingerprint(new SummonRun { Entries = new[] { e } }) == SummonLookahead.Fingerprint(new SummonRun { Entries = new[] { new SummonEntry() } }))
                bad.Add($"the fingerprint does not hold {field.Name}");
        }
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    private static string Listed(IEnumerable<(uint code, uint positions, uint landsIn)> entries) =>
        string.Join(", ", entries.Select(e => $"{e.code}{(e.positions != 0 ? $" positions 0x{e.positions:x}" : "")}{(e.landsIn != 0 ? $" lands in 0x{e.landsIn:x}" : "")}"));

    private static (bool, string) R17()
    {
        var bad = new List<string>();
        string first = $"put({Sheep},POS_FACEUP_DEFENSE)", second = $"put({Sheep + 1},POS_FACEUP_DEFENSE)", third = $"put({Sheep + 2},POS_FACEUP_DEFENSE)";
        string elf = $"revive({Elf})", gemini = $"revive({Gemini})", skull = $"revive({Skull})", shown = $"show(3) pull({Elf}) pull({Celtic})";
        const string pick = "show(3) Duel.Hint(HINT_SELECTMSG,tp,HINTMSG_SPSUMMON) local g=tray:Select(tp,2,2,nil) Duel.DisableShuffleCheck() for tc in g:Iter() do Duel.SpecialSummonStep(tc,0,tp,tp,false,false,POS_FACEUP) end";
        const string coin = "Duel.TossCoin(tp,1)", monster = "Duel.GetOperatedGroup():GetFirst():IsMonster()";
        StagedRun Stage(string name, string body, int forms, Action<Case>? more = null)
        {
            var c = TokenMaker(body);
            more?.Invoke(c);
            var run = Play(c, new Options { UseForm = true });
            bad.AddRange(run.Problems.Select(p => $"{name}: {p}"));
            if (run.Human.ProbesRun == 0 || run.FormsSeen != forms) bad.Add($"{name}: {run.FormsSeen} form(s) (want {forms}), {run.Human.ProbesRun} probe(s)");
            if (run.Human.PlansCompleted != forms || run.Human.PlansDropped != 0) bad.Add($"{name}: plans completed {run.Human.PlansCompleted}, dropped {run.Human.PlansDropped}");
            return run;
        }
        var cases = new (string name, string body, int forms)[]
        {
            ("a coin between two tokens", $"{first} {coin} {second}", 0),
            ("a die between two tokens", $"{first} Duel.TossDice(tp,1) {second}", 0),
            ("a card picked at random between two tokens", $"{first} Duel.GetFieldGroup(tp,LOCATION_DECK,0):RandomSelect(tp,1) {second}", 0),
            ("the Deck shuffled between two tokens (it shows nothing by itself)", $"{first} Duel.ShuffleDeck(tp) {second}", 1),
            ("a coin between a token and a monster from the GY", $"{first} {coin} revive({Elf})", 0),
            ("a coin after the last token", $"{first} {second} {coin}", 0),
            ("a coin before the first token", $"{coin} {first} {second}", 1),
            // The same without a token.
            ("a coin between two monsters from the GY", $"{elf} {coin} {gemini}", 0),
            ("a coin after two monsters from the GY", $"{elf} {gemini} {coin}", 0),
            ("a coin before two monsters from the GY", $"{coin} {elf} {gemini}", 1),
            ("two monsters from the GY, nothing rolled", $"{elf} {gemini}", 1),
            ("the opponent's Deck top shown after two monsters from the GY", $"{elf} {gemini} Duel.ConfirmDecktop(1-tp,1)", 0),
            // From the player's own open tray: its other cards, the opponent's Deck and a shuffle tell nothing; chance and the player's Deck do.
            ("two monsters from the tray, the rest to the hand", $"{shown} rest()", 1),
            ("two monsters from the tray, then the opponent's Deck top shown", $"{shown} rest() Duel.ConfirmDecktop(1-tp,3)", 1),
            ("two monsters from the tray, then a coin", $"{shown} rest() {coin}", 0),
            ("two monsters from the tray, then a draw", $"{shown} rest() Duel.Draw(tp,1,REASON_EFFECT)", 0),
            ("one monster from the tray and one from the GY, the rest to the hand", $"show(3) pull({Elf}) {gemini} rest()", 1),
            ("one monster from the tray and one from the GY, then the opponent's Deck top shown", $"show(3) pull({Elf}) {gemini} rest() Duel.ConfirmDecktop(1-tp,1)", 0),
            // Cards shown one by one: only those the player could not see tell anything (the X-Krawlers show what they summoned to the opponent).
            ("two monsters from the GY, then shown to the opponent", $"{elf} {gemini} Duel.ConfirmCards(1-tp,Duel.GetFieldGroup(tp,LOCATION_MZONE,0))", 1),
            ("two monsters from the tray, then the Deck's bottom card shown", $"{shown} rest() Duel.ConfirmCards(tp,Duel.GetFieldGroup(tp,LOCATION_DECK,0):GetMinGroup(Card.GetSequence))", 0),
            // N of M: the player picks two of the tray's three monsters.
            ("two of three from the tray", pick, 1),
            ("two of three from the tray, then a coin", $"{pick} {coin}", 0),
        };
        foreach (var (name, body, forms) in cases)
        {
            var run = Stage(name, body, forms);
            if (run.Field0.Count != 3) bad.Add($"{name}: {run.Field0.Count} monsters on the field, want the Battle Ox and two more");
        }
        // One more monster on one result only, staged with the same seed for each result: the answer must be the same, or it tells the result.
        var hinges = new (string name, string before, string more)[]
        {
            ("a third token on a coin", $"{first} {second} local hit={coin}==COIN_HEADS", third),
            ("a second token on the card milled", $"{first} Duel.DiscardDeck(tp,1,REASON_EFFECT) local hit={monster}", second),
            ("a third token on the card drawn", $"{first} {second} Duel.Draw(tp,1,REASON_EFFECT) local hit={monster}", third),
            ("a third token on the Deck's top card, revealed", $"{first} {second} Duel.ConfirmDecktop(tp,1) local hit=Duel.GetDecktopGroup(tp,1):GetFirst():IsMonster()", third),
            ("a third token on a coin tossed after a question", $"{first} {second} Duel.SelectYesNo(tp,aux.Stringid(id,1)) local hit={coin}==COIN_HEADS", third),
            ("a second monster from the GY on a coin", $"{elf} local hit={coin}==COIN_HEADS", gemini),
            ("a third monster from the GY on a coin", $"{elf} {gemini} local hit={coin}==COIN_HEADS", skull),
            ("a third monster from the GY on the card milled", $"{elf} {gemini} Duel.DiscardDeck(tp,1,REASON_EFFECT) local hit={monster}", skull),
            ("a third monster from the GY on the card drawn", $"{elf} {gemini} Duel.Draw(tp,1,REASON_EFFECT) local hit={monster}", skull),
            ("a monster from the GY after two from the tray, on a coin", $"{shown} local hit={coin}==COIN_HEADS", gemini),
        };
        foreach (var (name, before, more) in hinges)
        {
            int yes = Stage($"{name} (if)", $"{before} if hit then {more} end", 0).Field0.Count, no = Stage($"{name} (if not)", $"{before} if not hit then {more} end", 0).Field0.Count;
            if (Math.Abs(yes - no) != 1) bad.Add($"{name}: {yes} and {no} monsters on the field: the two results were not both staged");
        }
        // The same with one of the opponent's hidden cards, staged as a monster and as a Spell (or a low and a high Level): no form for either.
        const string was = "Duel.GetOperatedGroup():GetFirst()", theirHand = "Duel.GetFieldGroup(tp,0,LOCATION_HAND)", theirSet = "Duel.GetMatchingGroup(Card.IsFacedown,tp,0,LOCATION_ONFIELD,nil)";
        var hidden = new (string name, string before, uint yes, uint no, uint at)[]
        {
            ("the opponent's hand card sent to the GY", $"Duel.SendtoGrave({theirHand},REASON_EFFECT) local hit={was}:IsMonster()", Vorse, DarkHole, Location.Hand),
            ("the opponent's hand card shown", $"Duel.ConfirmCards(tp,{theirHand}) local hit={theirHand}:GetFirst():IsMonster()", Vorse, DarkHole, Location.Hand),
            ("the opponent's face-down monster destroyed", $"Duel.Destroy({theirSet},REASON_EFFECT) local hit={was}:GetOriginalLevel()<=4", Vorse, DarkMagician, Location.MZone),
            ("the opponent's face-down monster turned face-up", $"local t={theirSet}:GetFirst() Duel.ChangePosition(t,POS_FACEUP_DEFENSE) local hit=t:GetLevel()<=4", Vorse, DarkMagician, Location.MZone),
            ("the opponent's Set card returned to the hand", $"Duel.SendtoHand({theirSet},nil,REASON_EFFECT) local hit={was}:IsCode({DarkHole})", DarkHole, Reborn, Location.SZone),
        };
        foreach (var (name, before, yesCard, noCard, at) in hidden)
        {
            int[] counts = new[] { yesCard, noCard }.Select(card => Stage($"{name} ({Name(card)})", $"{elf} {gemini} {before} if hit then {skull} end", 0,
                c => c.Placed.Add(new PlacedCard(1, card, at, at == Location.Hand ? 0u : 3u, Position.FaceDownDefense))).Field0.Count).ToArray();
            if (counts[0] - counts[1] != 1) bad.Add($"{name}: {counts[0]} and {counts[1]} monsters on the field: the two results were not both staged");
        }
        // A copy that was never revealed, milled to the GY place a revealed copy had: it is no card of the tray.
        foreach (var not in new[] { "", "not " })
            Stage($"an unrevealed copy of a tray card milled ({(not == "" ? "if" : "if not")} a monster)", $"show(2) pull({Celtic}) Duel.DisableShuffleCheck() Duel.SendtoGrave(tray,REASON_EFFECT) {gemini} Duel.DiscardDeck(tp,1,REASON_EFFECT) "
                + $"if {not}{monster} then {skull} end", 0, c => c.Top[0] = new[] { Elf, Celtic, Elf, Beaver });
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", cases.Select(c => $"{c.name}: {(c.forms == 0 ? "no form" : "a form")}").Concat(hinges.Select(h => h.name).Concat(hidden.Select(h => h.name)).Select(n => $"{n}: no form on either result")).Append("an unrevealed copy of a tray card milled: no form on either result")) : string.Join("; ", bad));
    }

    // ---------------------------------------------------------------- R8

    private static (bool, string) R8(string root, string? folder)
    {
        var bad = new List<string>();
        var notes = new List<string>();
        var replays = Replays(folder);
        int matched = 0;
        foreach (var replay in replays)
        {
            var r = PlayReplay(replay, probe: false, probeLast: false);
            if (r.result.Winner == replay.Winner && r.result.Turns == replay.Turns) matched++;
            else bad.Add($"{replay.Title}: recorded {replay.Winner}/{replay.Turns}, now {r.result.Winner}/{r.result.Turns}");
        }
        notes.Add(folder == null ? "(a) no --replays folder given: 0 replays" : $"(a) {matched} of {replays.Count} replays end as recorded (with the tracker and narrator listening)");
        var now = BaselineHashes(_data, _scripts, root);
        for (int i = 0; i < Baseline.Length; i++)
        {
            var got = i < now.Count ? now[i].hash : "missing";
            if (got != Baseline[i].hash) bad.Add($"(b) {Baseline[i].name}: {got}, before the change {Baseline[i].hash}");
        }
        if (bad.Count == 0) notes.Add($"(b) {Baseline.Length} CPU-vs-CPU duels: ResponseLog hashes equal the pre-change ones ({string.Join(", ", now.Select(n => n.hash))})");
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    private static List<Recorded> Replays(string? folder)
    {
        var all = new List<Recorded>();
        if (folder == null || !Directory.Exists(folder)) return all;
        foreach (var file in Directory.GetFiles(folder, "*.replay", SearchOption.AllDirectories).OrderBy(f => f))
            if (Replay.Load(file) is { } r) all.Add(Recorded.Of(Path.GetFileNameWithoutExtension(file), r));
        return all;
    }

    /// <summary>A recorded duel: a .replay file, or a staged recipe played to its end.</summary>
    private sealed class Recorded
    {
        public string Title = "";
        public DuelRecipe Recipe = null!;
        public List<byte[]> Responses = new();
        public int Winner = -1, Turns, HumanSeat = -1;
        public string[] Names = { "", "" };
        public static Recorded Of(string title, Replay r) => new()
        {
            Title = title, Recipe = r.Recipe(_data, _scripts), Responses = r.Responses, Winner = r.Winner, Turns = r.Turns, HumanSeat = r.HumanSeat, Names = r.Names,
        };
    }

    /// <summary>A recorded duel played as the app plays a replay (W5 of --board-words-test), with the tracker and narrator listening.</summary>
    private static (DuelResult result, string logHash, ulong messages, int probes, double lastMs) PlayReplay(Recorded replay, bool probe, bool probeLast)
    {
        var recipe = replay.Recipe;
        using var duel = recipe.Create();
        var context = new DuelContext(duel, _data);
        var feed = new ReplayFeed(replay.Responses);
        var log = new ResponseLog();
        int probes = 0;
        double lastMs = -1;
        var seat = new ProbingSeat(feed, () => probe || (probeLast && feed.Next == replay.Responses.Count - 1), p =>
        {
            SummonLookahead.Probe(recipe, log, p.Player);
            probes++;
            lastMs = SummonLookahead.LastProbeMs;
        });
        var runner = new DuelRunner(duel, seat, seat, log);
        runner.MessageReceived += context.Observe;
        YataLock.Attach(runner, duel);
        if (replay.Turns == TurnCap.AlleyTurns && replay.Winner >= 0) TurnCap.Attach(runner, duel);
        ulong hash = 14695981039346656037UL;
        runner.MessageReceived += m => { foreach (var b in m) { hash ^= b; hash *= 1099511628211UL; } };
        var tracker = new RevealTracker();
        runner.MessageReceived += tracker.Observe;
        var narrator = new DuelNarrator(_data, replay.Names[0], replay.Names[1]) { Viewer = replay.HumanSeat is 0 or 1 ? replay.HumanSeat : -1, HiddenPlayer = replay.HumanSeat is 0 or 1 ? 1 - replay.HumanSeat : -1, Reveals = tracker };
        narrator.CodeAt = place => BoardState.PublicCodeAt(duel, place);
        runner.MessageReceived += narrator.Handle;
        runner.MessageReceived += m => DuelEvent.Parse(m);
        bool conceded = false;
        for (int steps = 0; steps < 200000 && runner.Step(); steps++)
        {
            if (!runner.IsWaiting || !feed.Finished) continue;
            if (conceded || replay.Winner is not (0 or 1)) break;
            runner.Concede(1 - replay.Winner, DuelRunner.ReasonConceded);
            conceded = true;
        }
        return (runner.Result, LogHash(log.Responses), hash, probes, lastMs);
    }

    private sealed class ProbingSeat : IDuelist
    {
        private readonly ReplayFeed _feed;
        private readonly Func<bool> _when;
        private readonly Action<Prompt> _probe;
        public ProbingSeat(ReplayFeed feed, Func<bool> when, Action<Prompt> probe) { _feed = feed; _when = when; _probe = probe; }
        public void OnPhaseChanged() { }
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (attempt == 0 && !_feed.Finished && _when()) _probe(prompt);
            return _feed.Take();
        }
    }

    // ---------------------------------------------------------------- R9

    private static (bool, string) R9(string? folder)
    {
        var bad = new List<string>();
        var notes = new List<string>();
        // A staged duel played to its end by two CPUs, then fed back with and without probing at every prompt.
        var list = new List<Recorded> { StagedCpuReplay() };
        var found = Replays(folder);
        var shortest = found.Where(r => r.Responses.Count >= 50 && r.Responses.Count <= 400).OrderBy(r => r.Responses.Count).FirstOrDefault();
        if (shortest != null) list.Add(shortest);
        foreach (var replay in list)
        {
            var plain = PlayReplay(replay, probe: false, probeLast: false);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var probed = PlayReplay(replay, probe: true, probeLast: false);
            if (plain.logHash != probed.logHash || plain.messages != probed.messages || plain.result.Winner != probed.result.Winner || plain.result.Turns != probed.result.Turns)
                bad.Add($"{replay.Title}: with probing log {probed.logHash} messages {probed.messages:X}, without {plain.logHash} {plain.messages:X}");
            notes.Add($"{replay.Title}: {probed.probes} probes over {replay.Responses.Count} answers, same log and messages ({watch.ElapsedMilliseconds} ms, last probe {probed.lastMs:F0} ms)");
        }
        var longest = found.OrderByDescending(r => r.Responses.Count).FirstOrDefault();
        if (longest != null)
        {
            var last = PlayReplay(longest, probe: false, probeLast: true);
            notes.Add($"LastProbeMs at the last prompt of the longest replay ({longest.Title}, {longest.Responses.Count} answers): {last.lastMs:F0} ms{(last.lastMs > 200 ? " (over the 200 ms target: a note, not a failure)" : "")}");
        }
        else notes.Add("no replay folder: LastProbeMs not measured on a replay");
        return (bad.Count == 0, bad.Count == 0 ? string.Join("; ", notes) : string.Join("; ", bad));
    }

    /// <summary>Case 1's staging played to the end by two CPUs (seat 0 Flip Summons the Jar), as a replay.</summary>
    private static Recorded StagedCpuReplay()
    {
        var c = JarCase("1");
        var recipe = Recipe(_data, _scripts, c);
        using var duel = recipe.Create();
        var ctx = new DuelContext(duel, _data);
        var log = new ResponseLog();
        var runner = new DuelRunner(duel, new StagedFlipper(ctx, c), new SmartDuelist("CPU", 12, ctx), log);
        runner.MessageReceived += ctx.Observe;
        var result = runner.Run(5000);
        return new Recorded { Title = "staged Cyber Jar CPU vs CPU", Recipe = recipe, Responses = log.Responses.ToList(), Winner = result.Winner, Turns = result.Turns, Names = new[] { "CPU", "CPU" } };
    }

    private sealed class StagedFlipper : IDuelist
    {
        private readonly SmartDuelist _cpu;
        private readonly Case _c;
        private bool _acted;
        public StagedFlipper(DuelContext ctx, Case c) { _cpu = new SmartDuelist("CPU", 11, ctx); _c = c; }
        public void OnPhaseChanged() => _cpu.OnPhaseChanged();
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (!_acted && prompt is IdlePrompt idle && idle.Repositionable.FindIndex(x => x.Code == _c.Actor) is var at && at >= 0) { _acted = true; return Responses.Idle(IdleAction.ChangePosition, at); }
            return _cpu.Respond(prompt, attempt);
        }
    }

    // ---------------------------------------------------------------- R10

    private static (bool, string) R10(string root)
    {
        var bad = new List<string>();
        var recipe = Recipe(_data, _scripts, JarCase("1"));
        using var duel = recipe.Create();
        var ctx = new DuelContext(duel, _data);
        var presenter = new PromptPresenter(ctx) { AskForZones = true };
        string Title(ulong hint)
        {
            var h = new List<byte> { Msg.Hint, 3, 0 };
            h.AddRange(BitConverter.GetBytes(hint));
            ctx.Observe(h.ToArray());
            var place = new List<byte> { Msg.SelectPlace, 0, 1 };
            place.AddRange(BitConverter.GetBytes(0xffffffe0u));
            ctx.Observe(place.ToArray());
            return presenter.Present(new PlacePrompt { Player = 0, Count = 1, BlockedZones = 0xffffffe0 }).Title;
        }
        var cases = new (ulong hint, string want)[]
        {
            (Elf, $"Choose a zone for {Name(Elf)}"), (DuelContext.HintSpSummon, "Choose a zone"), (0, "Choose a zone"), (569, "Choose a zone"),
            (((ulong)CyberJar << 20) | 0, "Choose a zone"), // a card string (aux.Stringid), not a card
        };
        foreach (var (hint, want) in cases)
        {
            var got = Title(hint);
            if (got != want) bad.Add($"hint {hint}: '{got}', want '{want}'");
        }
        // The rule itself: below the system-string limit nothing is a card, even a real low code.
        if (SummonLookahead.HintCard(483, _data) != 0) bad.Add("HintCard(483) names a card inside the system-string range");
        // The real duel: the first zone prompt of case 1's run.
        string first = "";
        var run = Play(JarCase("1"), new Options { Lookahead = false, OnPresented = (p, set, r) => { if (p is PlacePrompt && first.Length == 0 && r.Ctx.ChainResolving) first = set.Title; } });
        bad.AddRange(run.Problems);
        if (!first.StartsWith("Choose a zone for ")) bad.Add($"case 1's first zone prompt: '{first}'");
        var saved = HumanDuelist.DebugRevealMutant;
        int words;
        HumanDuelist.DebugRevealMutant = "";
        try { words = BoardWordsTest.Run(root, Array.Empty<string>()); }
        finally { HumanDuelist.DebugRevealMutant = saved; }
        if (words != 0) bad.Add("--board-words-test failed");
        return (bad.Count == 0, bad.Count == 0 ? $"'{first}'; 509, 569, 0 and a card string give 'Choose a zone'; rule: {SummonLookahead.SystemStringLimit} <= data < 2^32, a card, not a card string; --board-words-test passed" : string.Join("; ", bad));
    }
}

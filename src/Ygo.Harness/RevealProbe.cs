using System.Security.Cryptography;
using System.Text;
using Ygo.Engine;
using Ygo.Engine.AI;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace Ygo.Harness;

/// <summary>
/// `--reveal-probe [code]` (JAK-119, facts before design): stages real resolutions of Cyber Jar (and, with a code, another
/// "reveal the Deck's top, then several summon prompts in one effect" card) on the real core and prints, in order, every
/// core message and every prompt from the action that starts it until MSG_CHAIN_END: each message parsed (message 30
/// MSG_CONFIRM_DECKTOP, 36 MSG_SHUFFLE_SET_CARD, 38 MSG_DECK_TOP and 42 MSG_CONFIRM_EXTRATOP are parsed here from raw bytes:
/// the engine has no constants or parsers for them), each prompt with its fields, the ChoiceSet the game's PromptPresenter
/// builds for it (AskForZones = true), whether PromptPresenter.AutoAnswer would answer it, and the response bytes sent.
/// Seat 0 is a HumanDuelist driven by a tiny scripted answerer; seat 1 is the normal CPU (SmartDuelist, as the harness's
/// "smart" bot). Read only: nothing in the engine changes. Decks are placed card by card through DuelRecipe.Setup (the
/// core puts each Deck card added on top and does not shuffle at the start), so each Deck's top is known.
/// </summary>
public static class RevealProbe
{
    // ---------------------------------------------------------------- cards
    internal const uint CyberJar = 34124316, MorphingJar2 = 79106360, PotOfDuality = 98645731, SoulCharge = 54447022;
    internal const uint Scapegoat = 73915051, PhantasmalMartyrs = 93224848, Hamon = 32491822, Chewbone = 7392745;
    internal const uint Elf = 15025844, Celtic = 91152256, Beaver = 32452818, Gemini = 69140098, Alexandrite = 43096270, Vorse = 14898066;
    internal const uint BattleOx = 5053103, DarkMagician = 46986414, Skull = 70781052, BlueEyes = 89631139;
    internal const uint PotOfGreed = 55144522, DarkHole = 53129443, Reborn = 83764718;
    /// <summary>Giant Soldier of Stone, given a test script here: it cannot be destroyed by card effects (the zone blocker).</summary>
    internal const uint Wall = 13039848;

    private const string WallScript =
        "local s,id=GetID()\nfunction s.initial_effect(c)\n\tlocal e1=Effect.CreateEffect(c)\n\te1:SetType(EFFECT_TYPE_SINGLE)\n"
        + "\te1:SetProperty(EFFECT_FLAG_SINGLE_RANGE)\n\te1:SetRange(LOCATION_MZONE)\n\te1:SetCode(EFFECT_INDESTRUCTABLE_EFFECT)\n"
        + "\te1:SetValue(1)\n\tc:RegisterEffect(e1)\nend\n";

    // ---------------------------------------------------------------- message ids the engine has no constant for
    private const byte MsgConfirmDecktop = 30, MsgShuffleSetCard = 36, MsgDeckTop = 38, MsgConfirmExtratop = 42;

    private static readonly Dictionary<byte, string> Names = new()
    {
        [1] = "RETRY", [2] = "HINT", [3] = "WAITING", [4] = "START", [5] = "WIN", [6] = "UPDATE_DATA", [7] = "UPDATE_CARD",
        [10] = "SELECT_BATTLECMD", [11] = "SELECT_IDLECMD", [12] = "SELECT_EFFECTYN", [13] = "SELECT_YESNO", [14] = "SELECT_OPTION",
        [15] = "SELECT_CARD", [16] = "SELECT_CHAIN", [18] = "SELECT_PLACE", [19] = "SELECT_POSITION", [20] = "SELECT_TRIBUTE",
        [21] = "SORT_CHAIN", [22] = "SELECT_COUNTER", [23] = "SELECT_SUM", [24] = "SELECT_DISFIELD", [25] = "SORT_CARD",
        [26] = "SELECT_UNSELECT_CARD", [30] = "CONFIRM_DECKTOP", [31] = "CONFIRM_CARDS", [32] = "SHUFFLE_DECK", [33] = "SHUFFLE_HAND",
        [34] = "REFRESH_DECK", [35] = "SWAP_GRAVE_DECK", [36] = "SHUFFLE_SET_CARD", [37] = "REVERSE_DECK", [38] = "DECK_TOP",
        [39] = "SHUFFLE_EXTRA", [40] = "NEW_TURN", [41] = "NEW_PHASE", [42] = "CONFIRM_EXTRATOP", [50] = "MOVE", [53] = "POS_CHANGE",
        [54] = "SET", [55] = "SWAP", [56] = "FIELD_DISABLED", [60] = "SUMMONING", [61] = "SUMMONED", [62] = "SPSUMMONING",
        [63] = "SPSUMMONED", [64] = "FLIPSUMMONING", [65] = "FLIPSUMMONED", [70] = "CHAINING", [71] = "CHAINED", [72] = "CHAIN_SOLVING",
        [73] = "CHAIN_SOLVED", [74] = "CHAIN_END", [75] = "CHAIN_NEGATED", [76] = "CHAIN_DISABLED", [80] = "CARD_SELECTED",
        [81] = "RANDOM_SELECTED", [83] = "BECOME_TARGET", [90] = "DRAW", [91] = "DAMAGE", [92] = "RECOVER", [93] = "EQUIP",
        [94] = "LPUPDATE", [96] = "CARD_TARGET", [97] = "CANCEL_TARGET", [100] = "PAY_LPCOST", [101] = "ADD_COUNTER",
        [102] = "REMOVE_COUNTER", [110] = "ATTACK", [111] = "BATTLE", [112] = "ATTACK_DISABLED", [113] = "DAMAGE_STEP_START",
        [114] = "DAMAGE_STEP_END", [120] = "MISSED_EFFECT", [130] = "TOSS_COIN", [131] = "TOSS_DICE", [140] = "ANNOUNCE_RACE",
        [141] = "ANNOUNCE_ATTRIB", [142] = "ANNOUNCE_CARD", [143] = "ANNOUNCE_NUMBER", [160] = "CARD_HINT", [161] = "TAG_SWAP",
        [162] = "RELOAD_FIELD", [163] = "AI_NAME", [164] = "SHOW_HINT", [165] = "PLAYER_HINT", [170] = "MATCH_KILL",
        [180] = "CUSTOM_MSG", [190] = "REMOVE_CARDS",
    };

    private static readonly Dictionary<byte, string> HintTypes = new()
    {
        [1] = "HINT_EVENT", [2] = "HINT_MESSAGE", [3] = "HINT_SELECTMSG", [4] = "HINT_OPSELECTED", [5] = "HINT_EFFECT", [6] = "HINT_RACE",
        [7] = "HINT_ATTRIB", [8] = "HINT_CODE", [9] = "HINT_NUMBER", [10] = "HINT_CARD", [11] = "HINT_ZONE",
    };

    internal enum How { Flip, Hand }

    internal sealed class Case
    {
        public string Id = "", Title = "";
        public int TurnPlayer;
        public uint Actor = CyberJar;
        public How How = How.Flip;
        /// <summary>Each seat's Deck, top first (the rest of the Deck goes below, in <see cref="Below"/>).</summary>
        public uint[][] Top = { Array.Empty<uint>(), Array.Empty<uint>() };
        public uint[][] Below = { new[] { PotOfGreed, DarkHole, Reborn }, new[] { PotOfGreed, DarkHole, Reborn } };
        public List<PlacedCard> Placed = new();
        /// <summary>Seat 0's pick for its n-th position prompt (index into the ChoiceSet); null: the first.</summary>
        public Func<int, int>? Position0;
        /// <summary>When set, seat 1 answers its position prompts with this position itself (everything else stays the CPU's).</summary>
        public uint Position1;
        /// <summary>Test scripts by card code, in place of the card's own (checks only).</summary>
        public Dictionary<uint, string> Scripts = new();
        /// <summary>--reveal-test: a card seat 0 chains as soon as it can (0: none).</summary>
        public uint ChainWith;
        public string Policy = "first choice for every prompt (card selections: as many as allowed, in order)";
    }

    internal sealed class Overrides : IScriptProvider
    {
        private readonly IScriptProvider _inner;
        private readonly Dictionary<string, byte[]> _own;
        public Overrides(IScriptProvider inner, Dictionary<uint, string> scripts)
        {
            _inner = inner;
            _own = scripts.ToDictionary(kv => $"c{kv.Key}.lua", kv => Encoding.UTF8.GetBytes(kv.Value));
            _own[$"c{Wall}.lua"] = Encoding.UTF8.GetBytes(WallScript);
        }
        public byte[]? Load(string name) => _own.TryGetValue(Path.GetFileName(name), out var own) ? own : _inner.Load(name);
    }

    // ---------------------------------------------------------------- the trace

    private sealed class Trace
    {
        public readonly List<string> Lines = new();
        public bool On, Done;
        int _n;
        public void Add(string kind, string text) => Lines.Add($"{++_n,4} {kind} {text}");
        public void Note(string text) => Lines.Add($"          {text}");
    }

    internal static ICardDataProvider _cards = null!;
    private static string N(uint code) => code == 0 ? "(hidden/0)" : $"{_cards.Get(code)?.Name ?? "?"} [{code}]";
    private static string Loc(uint location) => (location & 0x7f) switch
    {
        Location.Deck => "Deck", Location.Hand => "Hand", Location.MZone => "MZone", Location.SZone => "SZone",
        Location.Grave => "GY", Location.Removed => "Banished", Location.Extra => "Extra", 0 => "none", _ => $"0x{location:x}",
    } + ((location & 0x80) != 0 ? "+overlay" : "");
    private static string Pos(uint p) => p switch
    {
        0x1 => "FU-ATK", 0x2 => "FD-ATK", 0x4 => "FU-DEF", 0x8 => "FD-DEF", 0x5 => "FU", 0xa => "FD", _ => $"pos0x{p:x}",
    };
    private static string Ref(CardRef c, bool withPos = true) =>
        $"p{c.Controller} {Loc(c.Location)} #{c.Sequence}" + (withPos && c.Position != 0 ? $" {Pos(c.Position)}" : "");

    /// <summary>One message, parsed. Messages the engine has no parser for are read here from the raw bytes.</summary>
    private static string Describe(byte[] m)
    {
        var r = new MessageReader(m, 1);
        string name = Names.TryGetValue(m[0], out var nm) ? nm : "?";
        string head = $"msg {m[0],3} {name,-17}";
        try
        {
            switch (m[0])
            {
                case Msg.Hint:
                {
                    var type = r.U8(); var player = r.U8(); var data = r.U64();
                    string t = HintTypes.TryGetValue(type, out var tn) ? tn : $"type {type}";
                    string d = type == 3 && data == 509 ? "509 (HINTMSG_SPSUMMON)" : type == 3 && data > 10000 ? $"{data} (card code: {N((uint)data)})" : data.ToString();
                    return $"{head} {t} player={player} data={d}";
                }
                case MsgConfirmDecktop:
                case Msg.ConfirmCards:
                {
                    var player = r.U8(); var count = r.U32();
                    var cards = new List<string>();
                    for (int i = 0; i < count; i++)
                    {
                        var code = r.U32(); var con = r.U8(); var loc = r.U8(); var seq = r.U32();
                        var info = _cards.Get(code);
                        string lv = info != null && (info.Type & CardType.Monster) != 0 ? $" L{info.Level & 0xff}" : info != null ? " S/T" : "";
                        cards.Add($"{N(code)}{lv} @p{con} {Loc(loc)} #{seq}");
                    }
                    return $"{head} player={player} count={count}: " + string.Join("; ", cards);
                }
                case MsgDeckTop:
                    return $"{head} player={r.U8()} n={r.U32()} code={N(r.U32())} pos=0x{r.U32():x}";
                case MsgShuffleSetCard:
                {
                    var loc = r.U8(); var ct = r.U8();
                    var olds = new List<string>(); var news = new List<string>();
                    for (int i = 0; i < ct; i++) olds.Add(Ref(r.LocInfo(0)));
                    for (int i = 0; i < ct && !r.AtEnd; i++) { var l = r.LocInfo(0); news.Add(l.Location == 0 ? "(blank)" : Ref(l)); }
                    return $"{head} location={Loc(loc)} count={ct} cards(before): [{string.Join(", ", olds)}] second list (xyz info): [{string.Join(", ", news)}]";
                }
                case Msg.ShuffleDeck:
                    return $"{head} player={r.U8()}";
                case Msg.ShuffleHand:
                case 39:
                {
                    var player = r.U8(); var count = r.U32();
                    var codes = new List<string>();
                    for (int i = 0; i < count; i++) codes.Add(N(r.U32()));
                    return $"{head} player={player} count={count} codes after: [{string.Join(", ", codes)}]";
                }
                case Msg.Move:
                {
                    var code = r.U32(); var from = r.LocInfo(code); var to = r.LocInfo(code); var reason = r.AtEnd ? 0 : r.U32();
                    return $"{head} {N(code)} from {Ref(from)} -> to {Ref(to)} reason=0x{reason:x}";
                }
                case Msg.Summoning:
                case Msg.SpSummoning:
                case Msg.FlipSummoning:
                case Msg.Set:
                {
                    var code = r.U32(); var at = r.LocInfo(code);
                    return $"{head} {N(code)} at {Ref(at)}";
                }
                case 61: case 63: case 65: case Msg.ChainEnd:
                    return head;
                case Msg.PosChange:
                {
                    var code = r.U32(); var con = r.U8(); var loc = r.U8(); var seq = r.U8(); var prev = r.U8(); var cur = r.U8();
                    return $"{head} {N(code)} p{con} {Loc(loc)} #{seq} {Pos(prev)} -> {Pos(cur)}";
                }
                case Msg.Chaining:
                {
                    var code = r.U32(); var at = r.LocInfo(code); var tc = r.U8(); var tl = r.U8(); var ts = r.U32(); var desc = r.U64(); var link = r.U32();
                    return $"{head} {N(code)} at {Ref(at)} trig p{tc} {Loc(tl)} #{ts} desc={desc} link={link}";
                }
                case 71: case Msg.ChainSolving: case Msg.ChainSolved: case Msg.ChainNegated: case Msg.ChainDisabled:
                    return $"{head} link={r.U8()}";
                case Msg.NewTurn: return $"{head} player={r.U8()}";
                case Msg.NewPhase: return $"{head} {Phase.Name(r.U16())}";
                case Msg.Draw:
                {
                    var player = r.U8(); var count = r.U32(); var codes = new List<string>();
                    for (int i = 0; i < count; i++) { codes.Add(N(r.U32())); r.U32(); }
                    return $"{head} player={player} [{string.Join(", ", codes)}]";
                }
                case Msg.Damage: case Msg.Recover: case Msg.LpUpdate: case Msg.PayLpCost:
                    return $"{head} player={r.U8()} amount={r.U32()}";
                case Msg.CardHint:
                {
                    var at = r.LocInfo(0); var type = r.U8(); var value = r.U64();
                    return $"{head} at {Ref(at)} type={type} value={value}";
                }
                case 83: case 96:
                {
                    var count = r.U32(); var list = new List<string>();
                    for (int i = 0; i < count; i++) list.Add(Ref(r.LocInfo(0)));
                    return $"{head} [{string.Join(", ", list)}]";
                }
                case 56: return $"{head} disabled=0x{r.U32():x8}";
                case Msg.Win: return $"{head} winner={r.U8()} reason=0x{r.U8():x}";
            }
        }
        catch (Exception e) { return $"{head} (parse error {e.GetType().Name}) raw {Convert.ToHexString(m)}"; }
        if (PromptParser.IsPrompt(m[0])) return $"{head} (prompt message; parsed below) raw {Convert.ToHexString(m)}";
        return $"{head} raw {Convert.ToHexString(m)}";
    }

    private static string DescribePrompt(Prompt p) => p switch
    {
        PlacePrompt x => $"PlacePrompt player={x.Player} Count={x.Count} BlockedZones=0x{x.BlockedZones:x8} DisableField={x.DisableField} (free own MZones: {FreeOwn(x)})",
        PositionPrompt x => $"PositionPrompt player={x.Player} Code={N(x.Code)} Positions=0x{x.Positions:x2} ({string.Join("|", new uint[] { 1, 2, 4, 8 }.Where(b => (x.Positions & b) != 0).Select(Pos))})",
        SelectCardPrompt x => $"SelectCardPrompt player={x.Player} Min={x.Min} Max={x.Max} Cancelable={x.Cancelable} cards: [{string.Join("; ", x.Cards.Select(c => $"{N(c.Code)} @{Ref(c)}"))}]",
        SelectUnselectPrompt x => $"SelectUnselectPrompt player={x.Player} Min={x.Min} Max={x.Max} Finishable={x.Finishable} Cancelable={x.Cancelable} selectable: [{string.Join("; ", x.Selectable.Select(c => $"{N(c.Code)} @{Ref(c)}"))}] unselectable: [{string.Join("; ", x.Unselectable.Select(c => $"{N(c.Code)} @{Ref(c)}"))}]",
        ChainPrompt x => $"ChainPrompt player={x.Player} SpeCount={x.SpeCount} Forced={x.Forced} chains: [{string.Join("; ", x.Chains.Select(c => $"{N(c.Card.Code)} desc={c.Description}"))}]",
        IdlePrompt x => $"IdlePrompt player={x.Player} (flip/repos: {x.Repositionable.Count}, activatable: {x.Activatable.Count})",
        BattlePrompt x => $"BattlePrompt player={x.Player}",
        SortPrompt x => $"SortPrompt player={x.Player} chain={x.IsChain} cards: [{string.Join("; ", x.Cards.Select(c => N(c.Code)))}]",
        EffectYesNoPrompt x => $"EffectYesNoPrompt player={x.Player} card={N(x.Card.Code)} desc={x.Description}",
        YesNoPrompt x => $"YesNoPrompt player={x.Player} desc={x.Description}",
        OptionPrompt x => $"OptionPrompt player={x.Player} options=[{string.Join(",", x.Options)}]",
        _ => $"{p.GetType().Name} player={p.Player}",
    };

    private static string FreeOwn(PlacePrompt p) =>
        string.Join(",", Enumerable.Range(0, 7).Where(s => (p.BlockedZones & (1u << s)) == 0)) is var s && s.Length > 0 ? s : "none";

    private static string DescribeSet(ChoiceSet s) =>
        $"ChoiceSet Title=\"{s.Title}\" Detail=\"{s.Detail}\" Mode={s.Mode} Min={s.Min} Max={s.Max} CanCancel={s.CanCancel} CanFinish={s.CanFinish} choices: "
        + string.Join(" | ", s.Choices.Select((c, i) => $"[{i}] {c.Label}"));

    internal static string DescribeForm(SummonForm f) =>
        $"{f.Summon} of {f.Entries.Count}, free zones [{string.Join(",", f.FreeZones)}]: "
        + string.Join("; ", f.Entries.Select(e => $"{N(e.Code)} {(e.Positions != 0 ? $"positions 0x{e.Positions:x}" : e.LandsIn != 0 ? $"lands in {Pos(e.LandsIn)}" : "card decides")}"));

    // ---------------------------------------------------------------- the seats

    /// <summary>Seat 0: the game's HumanDuelist (AskForZones = true), answered by a script.</summary>
    private sealed class Seat0 : IDuelist
    {
        public readonly HumanDuelist Human;
        private readonly PromptPresenter _look;
        private readonly Case _case;
        private readonly Trace _t;
        public bool Acted;
        public int Positions;
        public readonly List<byte[]> Answers = new();

        public Seat0(DuelContext ctx, Case c, Trace t)
        {
            Human = new HumanDuelist(ctx, 1);
            Human.Presenter.AskForZones = true;
            _look = new PromptPresenter(ctx) { AskForZones = true };
            _case = c;
            _t = t;
        }

        public void OnPhaseChanged() => Human.OnPhaseChanged();

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            byte[]? answer;
            if (_case.TurnPlayer == 0 && !Acted && prompt is IdlePrompt idle && Action(idle) is { } act)
            {
                Acted = true;
                _t.On = true;
                _t.Add("ACT", $"seat 0 {DescribePrompt(prompt)} -> scripted: {(_case.How == How.Flip ? "Flip Summon" : "activate")} {N(_case.Actor)} (response {Convert.ToHexString(act)})");
                Answers.Add(act);
                return act;
            }
            if (_t.Done) { answer = Fallback(prompt); Answers.Add(answer); return answer; }
            answer = Human.Respond(prompt, attempt);
            bool auto = answer != null;
            ChoiceSet? set = null;
            if (!auto)
            {
                set = Human.Current!;
                var pick = Pick(prompt, set);
                Human.Submit(pick);
                answer = Human.Respond(prompt, attempt)!;
            }
            if (_t.On)
            {
                _t.Add("ASK", $"seat 0 (human) {DescribePrompt(prompt)}{(attempt > 0 ? $" attempt={attempt}" : "")}");
                try { _t.Note("presenter: " + DescribeSet(set ?? _look.Present(prompt))); } catch (Exception e) { _t.Note($"presenter: cannot present ({e.Message})"); }
                _t.Note($"AutoAnswer: {(auto ? "yes (answered without asking)" : "no (the player is asked)")}; response {Convert.ToHexString(answer)}");
                if (set?.Form is { } form) _t.Note("form (offered here; this probe clicks prompt by prompt): " + DescribeForm(form));
            }
            Answers.Add(answer);
            return answer;
        }

        private byte[]? Action(IdlePrompt p)
        {
            if (_case.How == How.Flip)
            {
                int at = p.Repositionable.FindIndex(c => c.Code == _case.Actor);
                return at >= 0 ? Responses.Idle(IdleAction.ChangePosition, at) : null;
            }
            int a = p.Activatable.FindIndex(c => c.Card.Code == _case.Actor);
            return a >= 0 ? Responses.Idle(IdleAction.Activate, a) : null;
        }

        private byte[] Pick(Prompt prompt, ChoiceSet set)
        {
            switch (prompt)
            {
                case ChainPrompt cp: return cp.Forced ? set.Choose(0) : Responses.NoChain();
                case PositionPrompt:
                {
                    int i = _case.Position0?.Invoke(Positions) ?? 0;
                    Positions++;
                    return set.Choose(Math.Min(i, set.Choices.Count - 1));
                }
                case IdlePrompt ip: return Responses.Idle(ip.CanEndPhase ? IdleAction.ToEndPhase : IdleAction.ToBattlePhase);
                case BattlePrompt bp: return Responses.LeaveBattle(bp);
            }
            if (set.Mode == ChoiceMode.Single) return set.Choose(0);
            if (set.Mode == ChoiceMode.Incremental)
            {
                int next = set.Choices.FindIndex(ch => !ch.AlreadySelected);
                return next < 0 && set.CanFinish ? set.Finish() : set.Choose(Math.Max(0, next));
            }
            if (set.Mode == ChoiceMode.Order) return set.CanFinish ? set.Finish() : set.Choose(Enumerable.Range(0, set.Choices.Count).ToArray());
            // Card selections: as many as allowed, in the order offered.
            return set.Choose(Enumerable.Range(0, Math.Max(1, Math.Min(set.Max, set.Choices.Count))).ToArray());
        }

        private static byte[] Fallback(Prompt p) => p switch
        {
            IdlePrompt ip => Responses.Idle(ip.CanEndPhase ? IdleAction.ToEndPhase : IdleAction.ToBattlePhase),
            ChainPrompt => Responses.NoChain(),
            _ => Responses.Int32(0),
        };
    }

    /// <summary>Seat 1: the harness's "smart" CPU; when it is the turn player it first does the staged action.</summary>
    private sealed class Seat1 : IDuelist
    {
        private readonly SmartDuelist _cpu;
        private readonly PromptPresenter _look;
        private readonly Case _case;
        private readonly Trace _t;
        public bool Acted;
        public readonly List<byte[]> Answers = new();

        public Seat1(DuelContext ctx, Case c, Trace t, int seed)
        {
            _cpu = new SmartDuelist("CPU", seed, ctx, s => { if (t.On && !t.Done) t.Note($"cpu> {s}"); });
            _look = new PromptPresenter(ctx) { AskForZones = true };
            _case = c;
            _t = t;
        }

        public void OnPhaseChanged() => _cpu.OnPhaseChanged();

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (_case.TurnPlayer == 1 && !Acted && prompt is IdlePrompt idle)
            {
                int at = _case.How == How.Flip ? idle.Repositionable.FindIndex(c => c.Code == _case.Actor) : -1;
                if (at >= 0)
                {
                    Acted = true;
                    _t.On = true;
                    var act = Responses.Idle(IdleAction.ChangePosition, at);
                    _t.Add("ACT", $"seat 1 {DescribePrompt(prompt)} -> scripted: Flip Summon {N(_case.Actor)} (response {Convert.ToHexString(act)})");
                    Answers.Add(act);
                    return act;
                }
            }
            bool tracing = _t.On && !_t.Done;
            if (_case.Position1 != 0 && prompt is PositionPrompt pp && (pp.Positions & _case.Position1) != 0)
            {
                var forced = Responses.Int32((int)_case.Position1);
                if (tracing) _t.Add("ASK", $"seat 1 (CPU, position scripted for this case) {DescribePrompt(prompt)} -> {Pos(_case.Position1)}, response {Convert.ToHexString(forced)}");
                Answers.Add(forced);
                return forced;
            }
            if (tracing)
            {
                _t.Add("ASK", $"seat 1 (CPU) {DescribePrompt(prompt)}{(attempt > 0 ? $" attempt={attempt}" : "")}");
                byte[]? auto = null;
                try { auto = _look.AutoAnswer(prompt); _t.Note("presenter (if a human sat here): " + DescribeSet(_look.Present(prompt))); }
                catch (Exception e) { _t.Note($"presenter: cannot present ({e.Message})"); }
                _t.Note($"AutoAnswer would: {(auto != null ? "answer it" : "ask")}");
            }
            var answer = _cpu.Respond(prompt, attempt);
            if (tracing) _t.Note($"CPU response {(answer == null ? "null" : Convert.ToHexString(answer))}");
            if (answer != null) Answers.Add(answer);
            return answer;
        }
    }

    /// <summary>Replays one seat's answers in order (the ResponseLog check).</summary>
    private sealed class Feeder : IDuelist
    {
        private readonly Queue<byte[]> _q;
        public Feeder(IEnumerable<byte[]> answers) { _q = new Queue<byte[]>(answers); }
        public void OnPhaseChanged() { }
        public byte[]? Respond(Prompt prompt, int attempt) => _q.Count > 0 ? _q.Dequeue() : throw new InvalidOperationException("feeder ran out of answers");
    }

    // ---------------------------------------------------------------- running a case

    private sealed class Outcome
    {
        public string State = "", Hash = "";
        public List<byte[]> Answers0 = new(), Answers1 = new();
        public int Prompts;
    }

    internal static DuelRecipe Recipe(ICardDataProvider cards, IScriptProvider scripts, Case c)
    {
        var settings = new DuelSettings { Flags = DuelFlags.ModeMR5, Seed = 119, StartingHand = 0 };
        settings.FirstPlayer = c.TurnPlayer;
        var recipe = new DuelRecipe { Cards = cards, Scripts = new Overrides(scripts, c.Scripts), Settings = settings, Deck0 = new Deck { Name = "probe0" }, Deck1 = new Deck { Name = "probe1" } };
        for (byte seat = 0; seat < 2; seat++)
        {
            foreach (var code in c.Below[seat]) recipe.Setup.Add(new PlacedCard(seat, code, Location.Deck, 0, Position.FaceDownDefense));
            foreach (var code in c.Top[seat].Reverse()) recipe.Setup.Add(new PlacedCard(seat, code, Location.Deck, 0, Position.FaceDownDefense)); // the last added is the top
        }
        recipe.Setup.AddRange(c.Placed);
        return recipe;
    }

    private static Outcome Play(ICardDataProvider cards, IScriptProvider scripts, Case c, bool print, List<byte[]>? feed0 = null)
    {
        var recipe = Recipe(cards, scripts, c);
        using var duel = recipe.Create();
        var errors = new List<string>();
        duel.Log += (text, type) => { if (type == 0) errors.Add(text); };
        var ctx = new DuelContext(duel, cards);
        var t = new Trace();
        var seat0 = new Seat0(ctx, c, t);
        var seat1 = new Seat1(ctx, c, t, 1001);
        IDuelist p0 = feed0 != null ? new Feeder(feed0) : seat0;
        var log = new ResponseLog();
        var runner = new DuelRunner(duel, p0, seat1, log);
        // The summon form the game would offer: only printed, the answers stay the script's.
        var tracker = new RevealTracker();
        seat0.Human.Reveals = tracker;
        seat0.Human.Lookahead = seat =>
        {
            var answers = new ResponseLog();
            answers.Responses.AddRange(log.Responses);
            return SummonLookahead.Probe(recipe, answers, seat);
        };
        // The replay run prints nothing; tracing is on from the start so its end (MSG_CHAIN_END) is found the same way.
        if (feed0 != null) t.On = true;

        if (print)
        {
            Console.WriteLine($"Deck tops before the duel (top first, as the core holds them):");
            for (byte s = 0; s < 2; s++)
            {
                var deck = duel.QueryLocation(s, Location.Deck);
                Console.WriteLine($"  seat {s}: {deck.Count} cards; top 5: {string.Join(", ", Enumerable.Reverse(deck).Take(5).Select(f => f == null ? "?" : N(f.Code) + Lvl(f.Code)))}");
            }
        }

        // What the probe knows (full information) about each Monster Zone's card, from the messages: to check ShuffleSetCard.
        var zoneCard = new Dictionary<(int, uint), uint>();
        var narrator = new DuelNarrator(cards, "You", "CPU") { Viewer = 0 };
        narrator.CodeAt = place => BoardState.PublicCodeAt(duel, place);
        var shuffleNotes = new List<string>();

        runner.MessageReceived += ctx.Observe;
        runner.MessageReceived += tracker.Observe;
        runner.MessageReceived += m =>
        {
            if (m[0] == Msg.Move)
            {
                var r = new MessageReader(m, 1);
                var code = r.U32(); var from = r.LocInfo(code); var to = r.LocInfo(code);
                if (from.Location == Location.MZone) zoneCard.Remove((from.Controller, from.Sequence));
                if (to.Location == Location.MZone) zoneCard[(to.Controller, to.Sequence)] = code;
            }
            if (m[0] == MsgShuffleSetCard && t.On && !t.Done)
            {
                // Before the core's shuffle (as the messages and the CPU's context last saw it) and after it (a live query).
                var r = new MessageReader(m, 1);
                r.U8();
                var ct = r.U8();
                var live = new Dictionary<(int, uint), uint>();
                for (int i = 0; i < ct; i++)
                {
                    var l = r.LocInfo(0);
                    var key = ((int)l.Controller, l.Sequence);
                    zoneCard.TryGetValue(key, out var before);
                    var now = duel.QueryLocation(l.Controller, Location.MZone);
                    uint after = l.Sequence < now.Count && now[(int)l.Sequence] is FieldCard fc ? fc.Code : 0;
                    live[key] = after;
                    shuffleNotes.Add($"p{l.Controller} MZone #{l.Sequence}: before {N(before)} -> after {N(after)}{(before == after ? " (same)" : " (CHANGED)")}; DuelContext.MonsterIdentity {ctx.MonsterIdentity(l.Controller, l.Sequence)} (unchanged: the context ignores message 36)");
                }
                foreach (var kv in live) zoneCard[kv.Key] = kv.Value;
            }
            if (!t.On || t.Done) return;
            t.Add("MSG", Describe(m));
            var ev = DuelEvent.Parse(m);
            if (m[0] == MsgConfirmDecktop || m[0] == MsgShuffleSetCard || m[0] == MsgDeckTop || m[0] == Msg.ConfirmCards)
                t.Note($"DuelEvent.Parse: {(ev == null ? "null (nothing for the board to animate)" : ev.ToString())}");
            if (m[0] == Msg.ChainEnd) { t.Done = true; runner.Concede(1, DuelRunner.ReasonConceded); }
        };
        narrator.Line += l => { if (t.On && !t.Done && l.Trim().Length > 0) t.Note($"duel log: {l.Trim()}"); };
        runner.MessageReceived += narrator.Handle;

        for (int steps = 0; steps < 3000 && runner.Step(); steps++) { if (runner.Result.Turns > 1 && !t.On) break; }

        var o = new Outcome { State = State(duel), Answers0 = feed0 ?? seat0.Answers, Answers1 = seat1.Answers, Prompts = runner.Result.Prompts };
        o.Hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(o.State)))[..16];
        if (print)
        {
            foreach (var line in t.Lines) Console.WriteLine(line);
            if (!t.Done) Console.WriteLine("  !! the trace never reached MSG_CHAIN_END (the action was not offered or the duel ended)");
            Console.WriteLine();
            Console.WriteLine("Final state (after MSG_CHAIN_END):");
            Console.WriteLine(o.State);
            Console.WriteLine("Face-down Monster Zones and MSG_SHUFFLE_SET_CARD (36):");
            if (shuffleNotes.Count == 0) Console.WriteLine("  no message 36 in the trace");
            foreach (var n in shuffleNotes) Console.WriteLine("  " + n);
            if (errors.Count > 0) Console.WriteLine("Core script errors: " + string.Join(" | ", errors));
            Console.WriteLine($"Responses: seat 0 gave {seat0.Answers.Count}, seat 1 gave {seat1.Answers.Count}; ResponseLog {log.Responses.Count}; final-state hash {o.Hash}");
        }
        return o;
    }

    private static string Lvl(uint code)
    {
        var i = _cards.Get(code);
        return i == null ? "" : (i.Type & CardType.Monster) != 0 ? $" L{i.Level & 0xff}" : " S/T";
    }

    internal static string State(Duel duel)
    {
        var sb = new StringBuilder();
        for (byte s = 0; s < 2; s++)
        {
            var mz = duel.QueryLocation(s, Location.MZone);
            var sz = duel.QueryLocation(s, Location.SZone);
            sb.Append($"  seat {s} MZones: ");
            sb.Append(string.Join("  ", mz.Select((f, i) => f == null ? $"{i}:-" : $"{i}:{N(f.Code)} {Pos(f.Position)}")));
            sb.AppendLine();
            var st = sz.Select((f, i) => f == null ? null : $"{i}:{N(f.Code)} {Pos(f.Position)}").Where(x => x != null).ToList();
            if (st.Count > 0) sb.AppendLine($"  seat {s} S/T: {string.Join("  ", st)}");
            sb.AppendLine($"  seat {s} hand: [{string.Join(", ", duel.QueryLocation(s, Location.Hand).Select(f => f == null ? "?" : N(f.Code)))}]");
            sb.AppendLine($"  seat {s} GY: [{string.Join(", ", duel.QueryLocation(s, Location.Grave).Select(f => f == null ? "?" : N(f.Code)))}]");
            var deck = duel.QueryLocation(s, Location.Deck);
            sb.AppendLine($"  seat {s} Deck: {deck.Count} cards, top first: [{string.Join(", ", Enumerable.Reverse(deck).Select(f => f == null ? "?" : N(f.Code)))}]");
        }
        return sb.ToString().TrimEnd('\n');
    }

    // ---------------------------------------------------------------- the cases

    internal static PlacedCard FaceDown(byte seat, uint code, uint zone) => new(seat, code, Location.MZone, zone, Position.FaceDownDefense);
    internal static PlacedCard FaceUp(byte seat, uint code, uint zone) => new(seat, code, Location.MZone, zone, Position.FaceUpAttack);

    internal static List<Case> JarCases()
    {
        uint[] mixed0 = { Elf, DarkMagician, Celtic, PotOfGreed, Beaver };
        uint[] mixed1 = { Gemini, Skull, Alexandrite, DarkHole, Vorse };
        var list = new List<Case>();
        list.Add(new Case
        {
            Id = "1", Title = "seat 0 (human) is the turn player and Flip Summons its Cyber Jar; each top 5 = 3 Level<=4, 1 Level 5+, 1 Spell",
            TurnPlayer = 0, Top = new[] { mixed0, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
            Position0 = n => n == 2 ? 0 : 1, Policy = "positions: face-down Defense, face-down Defense, face-up Attack (so two face-down cards for ShuffleSetCard); zones: first choice",
        });
        list.Add(new Case
        {
            Id = "2", Title = "seat 1 (CPU) is the turn player and Flip Summons its Cyber Jar; same top 5s",
            TurnPlayer = 1, Top = new[] { mixed0, mixed1 },
            Placed = { FaceDown(1, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
            Position0 = n => n == 2 ? 0 : 1, Policy = "seat 0: face-down Defense, face-down Defense, face-up Attack; zones first choice",
        });
        list.Add(new Case
        {
            Id = "3", Title = "seat 0's top 5 holds no summonable monster (seat 0 turn player)",
            TurnPlayer = 0, Top = new[] { new[] { DarkMagician, PotOfGreed, Skull, DarkHole, BlueEyes }, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
        });
        list.Add(new Case
        {
            Id = "4", Title = "seat 0's top 5 holds exactly 1 summonable monster (set face-down: ShuffleSetCard of a single card)",
            TurnPlayer = 0, Top = new[] { new[] { DarkMagician, PotOfGreed, Celtic, DarkHole, BlueEyes }, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
            Position0 = _ => 1, Policy = "position face-down Defense; zone first choice",
        });
        list.Add(new Case
        {
            Id = "5", Title = "seat 0's top 5 are all summonable (5 free zones after the destruction)",
            TurnPlayer = 0, Top = new[] { new[] { Elf, Celtic, Beaver, Gemini, Vorse }, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
            Position0 = _ => 1, Policy = "every position face-down Defense (five face-down cards for ShuffleSetCard); zones first choice",
        });
        list.Add(new Case
        {
            Id = "6a", Title = "more summonable than free zones: seat 0 has 4 Walls (cannot be destroyed by card effects) in zones 0,1,3,4 and its Jar in 2: 1 free zone, 3 summonable",
            TurnPlayer = 0, Top = new[] { mixed0, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, Wall, 0), FaceUp(0, Wall, 1), FaceUp(0, Wall, 3), FaceUp(0, Wall, 4), FaceUp(1, BattleOx, 1) },
        });
        list.Add(new Case
        {
            Id = "6b", Title = "free zones == 0 for seat 0: seat 0 has 5 Walls; seat 1 (turn player) Flip Summons its Jar",
            TurnPlayer = 1, Top = new[] { mixed0, mixed1 },
            Placed = { FaceDown(1, CyberJar, 2), FaceUp(0, Wall, 0), FaceUp(0, Wall, 1), FaceUp(0, Wall, 2), FaceUp(0, Wall, 3), FaceUp(0, Wall, 4), FaceUp(1, BattleOx, 1) },
        });
        list.Add(new Case
        {
            Id = "6c", Title = "2 free zones, 3 summonable: seat 0 has 3 Walls (zones 0,1,4), Jar in 2",
            TurnPlayer = 0, Top = new[] { mixed0, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, Wall, 0), FaceUp(0, Wall, 1), FaceUp(0, Wall, 4), FaceUp(1, BattleOx, 1) },
            Position0 = _ => 1, Policy = "positions face-down Defense; selection and zones first choice",
        });
        list.Add(new Case
        {
            Id = "8", Title = "face-down monsters on BOTH sides (seat 1's positions scripted face-down Defense): what ShuffleSetCard does with a two-controller group",
            TurnPlayer = 0, Top = new[] { mixed0, mixed1 },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
            Position0 = _ => 1, Position1 = Position.FaceDownDefense,
            Policy = "every position face-down Defense; zones first choice (seat 1: zones by the CPU, positions forced face-down Defense: a deviation from the plain CPU)",
        });
        list.Add(new Case
        {
            Id = "7", Title = "seat 0's Deck has only 3 cards (2 summonable + 1 Spell), seat 0 turn player",
            TurnPlayer = 0, Top = new[] { new[] { Elf, PotOfGreed, Celtic }, mixed1 },
            Below = new[] { Array.Empty<uint>(), new[] { PotOfGreed, DarkHole, Reborn } },
            Placed = { FaceDown(0, CyberJar, 2), FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1) },
        });
        return list;
    }

    internal static Case? SurveyCase(ICardDataProvider cards, uint code)
    {
        var info = cards.Get(code);
        if (info == null) return null;
        uint[] mixed0 = { Elf, DarkMagician, Celtic, PotOfGreed, Beaver }, mixed1 = { Gemini, Skull, Alexandrite, DarkHole, Vorse };
        var c = new Case { Id = code.ToString(), Actor = code, TurnPlayer = 0, Top = new[] { mixed0, mixed1 } };
        switch (code)
        {
            case MorphingJar2:
                c.Title = "Morphing Jar #2: seat 0 Flip Summons it; 2 other monsters on seat 0's field, 2 on seat 1's";
                c.Placed.AddRange(new[] { FaceDown(0, code, 2), FaceUp(0, BattleOx, 0), FaceUp(0, Wall, 1), FaceUp(1, BattleOx, 1), FaceUp(1, Celtic, 3) });
                c.Below = new[] { new[] { PotOfGreed, Gemini, DarkHole, Vorse }, new[] { PotOfGreed, Elf, DarkHole, Beaver } };
                c.Policy = "first choice (one Wall here is Giant Soldier of Stone with the test script; Morphing Jar #2 returns it to the Deck anyway)";
                return c;
            case PotOfDuality:
                c.Title = "Pot of Duality (excavate 3, add 1, shuffle): activated from seat 0's hand";
                c.How = How.Hand;
                c.Placed.Add(new PlacedCard(0, code, Location.Hand, 0, Position.FaceDownDefense));
                return c;
            case SoulCharge:
                c.Title = "Soul Charge (Special Summon any number from the GY, POS_FACEUP group summon): 3 monsters in seat 0's GY";
                c.How = How.Hand;
                c.Placed.Add(new PlacedCard(0, code, Location.Hand, 0, Position.FaceDownDefense));
                c.Placed.AddRange(new[] { new PlacedCard(0, Elf, Location.Grave), new PlacedCard(0, DarkMagician, Location.Grave), new PlacedCard(0, Celtic, Location.Grave) });
                c.Position0 = n => n == 1 ? 1 : 0;
                c.Policy = "card selections: as many as allowed, in order; positions: Attack, Defense, Attack; zones first choice";
                return c;
            case PhantasmalMartyrs:
                c.Title = "Phantasmal Martyrs (3 tokens in face-up Attack): needs Uria or Hamon on the field and 2 other cards in the hand";
                c.How = How.Hand;
                c.Placed.Add(new PlacedCard(0, code, Location.Hand, 0, Position.FaceDownDefense));
                c.Placed.AddRange(new[] { new PlacedCard(0, PotOfGreed, Location.Hand, 1, Position.FaceDownDefense), new PlacedCard(0, DarkHole, Location.Hand, 2, Position.FaceDownDefense), FaceUp(0, Hamon, 0) });
                return c;
        }
        bool flip = (info.Type & 0x200000) != 0, spell = (info.Type & CardType.Spell) != 0;
        if (!flip && !spell) return null;
        c.Title = $"{info.Name}: generic staging ({(flip ? "seat 0 Flip Summons it" : "seat 0 activates it from the hand")}; a Battle Ox each side, 3 monsters in seat 0's GY)";
        c.How = flip ? How.Flip : How.Hand;
        c.Placed.Add(flip ? FaceDown(0, code, 2) : new PlacedCard(0, code, Location.Hand, 0, Position.FaceDownDefense));
        c.Placed.AddRange(new[] { FaceUp(0, BattleOx, 0), FaceUp(1, BattleOx, 1), new PlacedCard(0, Elf, Location.Grave), new PlacedCard(0, Gemini, Location.Grave), new PlacedCard(0, Skull, Location.Grave) });
        return c;
    }

    private static bool RunCase(ICardDataProvider cards, IScriptProvider scripts, Case c)
    {
        Console.WriteLine();
        Console.WriteLine(new string('=', 100));
        Console.WriteLine($"CASE {c.Id}: {c.Title}");
        Console.WriteLine($"Turn player: seat {c.TurnPlayer}. Seat 0 policy: {c.Policy}. Seat 1: SmartDuelist (the harness's \"smart\" bot).");
        Console.WriteLine(new string('=', 100));
        var first = Play(cards, scripts, c, true);
        // g. Replays: seat 0's answers fed back prompt by prompt (seat 1 a fresh CPU on the same seed) must give the same end.
        var again = Play(cards, scripts, c, false, first.Answers0);
        bool same = again.Hash == first.Hash;
        Console.WriteLine($"Replay check: seat 0's {first.Answers0.Count} recorded answers fed back in a second run (fresh CPU, same seed): final-state hash {again.Hash} -> {(same ? "SAME" : "DIFFERENT")}");
        if (!same) Console.WriteLine(again.State);
        return same;
    }

    // ---------------------------------------------------------------- R8(b) baselines

    /// <summary>A CPU seat that first does the staged Flip Summon, then plays as the harness's "smart" bot.</summary>
    private sealed class CpuFlipper : IDuelist
    {
        private readonly SmartDuelist _cpu;
        private readonly uint _actor;
        private bool _acted;
        public CpuFlipper(DuelContext ctx, int seed, uint actor) { _cpu = new SmartDuelist("CPU", seed, ctx); _actor = actor; }
        public void OnPhaseChanged() => _cpu.OnPhaseChanged();
        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (!_acted && attempt == 0 && prompt is IdlePrompt idle)
            {
                int at = idle.Repositionable.FindIndex(c => c.Code == _actor);
                if (at >= 0) { _acted = true; return Responses.Idle(IdleAction.ChangePosition, at); }
            }
            return _cpu.Respond(prompt, attempt);
        }
    }

    /// <summary>SHA-256 (16 hex) of a ResponseLog: each answer's length then its bytes, then the winner and turn count.</summary>
    public static string LogHash(ResponseLog log, DuelResult result)
    {
        using var ms = new MemoryStream();
        foreach (var r in log.Responses) { ms.Write(BitConverter.GetBytes(r.Length)); ms.Write(r); }
        ms.Write(BitConverter.GetBytes(result.Winner));
        ms.Write(BitConverter.GetBytes(result.Turns));
        return Convert.ToHexString(SHA256.HashData(ms.ToArray()))[..16];
    }

    /// <summary>
    /// The R8(b) duels (JAK-119 spec, part E): a staged CPU-vs-CPU Cyber Jar duel (probe case 1's recipe, both seats the
    /// "smart" CPU, seat 0 Flip Summons the Jar, played to the end) and three seeded CPU-vs-CPU duels of
    /// decks/headliners/scientist-turtle.ydk against itself (seeds 1, 2, 3). Uses only engine APIs that existed before
    /// JAK-119's engine change, so the same code runs against the old and the new engine. The scientist-turtle duels play by
    /// the rules their hashes were taken with (without <see cref="DuelFlags.ClonesOwnSerial"/>).
    /// </summary>
    public static List<(string name, string hash)> BaselineHashes(ICardDataProvider cards, IScriptProvider scripts, string root)
    {
        _cards = cards;
        var list = new List<(string, string)>();
        {
            var c = JarCases()[0];
            var recipe = Recipe(cards, scripts, c);
            using var duel = recipe.Create();
            var ctx = new DuelContext(duel, cards);
            var log = new ResponseLog();
            var runner = new DuelRunner(duel, new CpuFlipper(ctx, 11, CyberJar), new SmartDuelist("CPU", 12, ctx), log);
            runner.MessageReceived += ctx.Observe;
            var result = runner.Run(5000);
            list.Add(($"staged Cyber Jar CPU vs CPU ({log.Responses.Count} answers, winner {result.Winner}, turn {result.Turns})", LogHash(log, result)));
        }
        var deck = Deck.LoadYdk(Path.Combine(root, "decks", "headliners", "scientist-turtle.ydk"));
        for (int seed = 1; seed <= 3; seed++)
        {
            var recipe = new DuelRecipe { Cards = cards, Scripts = scripts, Settings = new DuelSettings { Seed = (ulong)seed, Flags = DuelFlags.ModeMR5 & ~DuelFlags.ClonesOwnSerial }, Deck0 = deck, Deck1 = deck.Clone() };
            using var duel = recipe.Create();
            var ctx = new DuelContext(duel, cards);
            var log = new ResponseLog();
            var runner = new DuelRunner(duel, new SmartDuelist(deck.Name, seed * 2, ctx), new SmartDuelist(deck.Name, seed * 2 + 1, ctx), log);
            runner.MessageReceived += ctx.Observe;
            var result = runner.Run(20000);
            list.Add(($"scientist-turtle seed {seed} ({log.Responses.Count} answers, winner {result.Winner}, turn {result.Turns})", LogHash(log, result)));
        }
        return list;
    }

    public static int Run(ICardDataProvider cards, IScriptProvider scripts, string[] args)
    {
        _cards = cards;
        if (args.Contains("--hashes"))
        {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory));
            while (!Directory.Exists(Path.Combine(root, "decks")) && Path.GetDirectoryName(root) is { } up) root = up;
            foreach (var (name, hash) in BaselineHashes(cards, scripts, root)) Console.WriteLine($"baseline {hash}  {name}");
            return 0;
        }
        int at = Array.IndexOf(args, "--reveal-probe");
        uint code = 0;
        if (at >= 0 && at + 1 < args.Length && uint.TryParse(args[at + 1], out var parsed)) code = parsed;

        Console.WriteLine("Reveal probe (JAK-119). Message ids: 30 CONFIRM_DECKTOP, 31 CONFIRM_CARDS, 36 SHUFFLE_SET_CARD, 38 DECK_TOP, 42 CONFIRM_EXTRATOP");
        Console.WriteLine("(no Msg constants in Ygo.Engine for 30/36/38/42: parsed here from raw bytes). Legend: ACT = the staged action, MSG = core message,");
        Console.WriteLine("ASK = a prompt (with the presenter's ChoiceSet, AutoAnswer, and the response sent). Position bits: 1 FU-ATK, 2 FD-ATK, 4 FU-DEF, 8 FD-DEF.");
        Console.WriteLine("BlockedZones: bit n = own Monster Zone n blocked (5,6 = Extra Monster Zones), bits 8-15 own S/T, 16+ opponent's.");

        var cases = new List<Case>();
        if (code != 0)
        {
            var c = SurveyCase(cards, code);
            if (c == null) { Console.Error.WriteLine($"--reveal-probe {code}: unknown card, or not a Flip monster or Spell this probe can stage"); return 2; }
            cases.Add(c);
        }
        else cases.AddRange(JarCases());

        int bad = 0;
        foreach (var c in cases)
        {
            try { if (!RunCase(cards, scripts, c)) bad++; }
            catch (Exception e) { Console.WriteLine($"CASE {c.Id} FAILED: {e}"); bad++; }
        }
        Console.WriteLine();
        Console.WriteLine(bad == 0 ? $"reveal probe: {cases.Count} case(s) run, every replay reproduced its end" : $"reveal probe: {bad} case(s) failed or did not replay");
        return bad == 0 ? 0 : 1;
    }
}

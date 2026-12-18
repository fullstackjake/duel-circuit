using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace Ygo.Engine.Interactive
{
    /// <summary>
    /// A player whose decisions come from a UI. When a prompt arrives it publishes a
    /// <see cref="ChoiceSet"/> and returns null (the runner waits); the UI calls <see cref="Submit"/>
    /// and the next runner step delivers the answer.
    /// </summary>
    public sealed class HumanDuelist : IDuelist
    {
        private readonly PromptPresenter _presenter;
        private readonly RandomDuelist _fallback;
        private readonly DuelContext _ctx;
        private Prompt? _shownPrompt;
        private int _shownAttempt = -1;
        private byte[]? _answer;
        private SummonPlan? _plan;
        private Prompt? _lookedAt;
        private long _probedLink = long.MinValue, _planLink;

        /// <summary>The decision currently waiting on the player, or null.</summary>
        public ChoiceSet? Current { get; private set; }

        /// <summary>True when the engine rejected the previous answer to this same prompt.</summary>
        public bool PreviousAnswerRejected { get; private set; }

        /// <summary>Raised whenever <see cref="Current"/> changes (new prompt, retry, or answered).</summary>
        public event Action? Changed;

        public PromptPresenter Presenter => _presenter;

        /// <summary>
        /// Finds a run of Special Summons at a prompt (JAK-119); the host sets it: seat => SummonLookahead.Probe(recipe,
        /// answers, seat). Null: no form, every prompt as before.
        /// </summary>
        public Func<int, SummonRun?>? Lookahead { get; set; }

        /// <summary>The host's reveal tracker: the form's predictions go to it and its entries get their RevealIndex from it.</summary>
        public RevealTracker? Reveals { get; set; }

        /// <summary>A plan is answering this player's prompts (no prompt is shown meanwhile).</summary>
        public bool PlanActive => _plan != null;
        public int PlansCompleted { get; private set; }
        public int PlansDropped { get; private set; }
        /// <summary>Why the last plan was dropped, for the log and the checks ("" if none was).</summary>
        public string LastPlanDrop { get; private set; } = "";
        /// <summary>
        /// Plans closed quietly because their chain link ended with steps the core never asked for (the lookahead expected
        /// a prompt that did not come). Not a drop: nothing went wrong, so no "the plan no longer fits" line.
        /// </summary>
        public int PlansEndedEarly { get; private set; }
        /// <summary>How many times <see cref="Lookahead"/> was called (each is a replay of the duel so far).</summary>
        public int ProbesRun { get; private set; }

        /// <summary>For mutant runs (never set outside checks): JAK-119's names are in `--reveal-test` and `-revealcheck`.</summary>
        public static string DebugRevealMutant = "";

        public HumanDuelist(DuelContext context, int seed = 0)
        {
            _ctx = context;
            _presenter = new PromptPresenter(context);
            _fallback = new RandomDuelist("You", seed, context.Cards);
        }

        public void OnPhaseChanged() { }

        public byte[]? Respond(Prompt prompt, int attempt)
        {
            if (_answer != null && ReferenceEquals(prompt, _shownPrompt) && attempt == _shownAttempt)
            {
                var answer = _answer;
                _answer = null;
                Current = null;
                Changed?.Invoke();
                return answer;
            }

            if (_plan != null && DebugRevealMutant != "noendquiet" && LinkKey() != _planLink)
            {
                _plan = null; // its chain link is over: the core never asked the rest
                PlansEndedEarly++;
            }
            if (_plan != null)
            {
                string why;
                var planned = attempt == 0 ? PlanAnswer(prompt, out why) : NoDrop(prompt, out why, "the core rejected the planned answer");
                if (planned != null) return planned;
                Drop(why);
            }

            // Routine prompts answer themselves; if the engine rejects that answer, find any legal one.
            var auto = _presenter.AutoAnswer(prompt);
            if (auto != null) return attempt == 0 ? auto : _fallback.Respond(prompt, attempt);

            if (!ReferenceEquals(prompt, _shownPrompt) || attempt != _shownAttempt)
            {
                _shownPrompt = prompt;
                _shownAttempt = attempt;
                PreviousAnswerRejected = attempt > 0;
                Current = _presenter.Present(prompt);
                if (attempt == 0) AttachForm(prompt, Current);
                Changed?.Invoke();
            }
            return null;
        }

        /// <summary>Answers the current prompt. Takes effect on the runner's next step.</summary>
        public void Submit(byte[] answer)
        {
            if (Current == null) return;
            _answer = answer;
        }

        /// <summary>
        /// Answers the current prompt from the plan and keeps the rest for the prompts that follow (each answered as it
        /// arrives). Ignored with no current prompt or for a plan made for another prompt.
        /// </summary>
        public void SubmitPlan(SummonPlan plan)
        {
            if (Current == null || plan == null || _shownPrompt == null || !ReferenceEquals(plan.Prompt, _shownPrompt) || _answer != null) return;
            _plan = plan;
            _planLink = LinkKey();
            var first = PlanAnswer(_shownPrompt, out var why);
            if (first == null)
            {
                Drop(why); // the prompt stays shown, as today
                Changed?.Invoke();
                return;
            }
            _answer = first;
        }

        // ---------------------------------------------------------------- the form (JAK-119)

        /// <summary>
        /// The chain link being resolved, as a number: the tracker's <see cref="RevealTracker.LinkSerial"/> when the host
        /// gave one, else the chain's length and the resolving card (two links of one card in one chain look alike then).
        /// </summary>
        private long LinkKey() => Reveals != null ? Reveals.LinkSerial
            : _ctx.ChainResolving ? ((long)_ctx.Chain.Count << 32) | _ctx.ResolvingCode : -1;

        /// <summary>
        /// A cheap test before any replay (JAK-119 fix 1 and 2): the chain is resolving; a 509 selection only when every
        /// candidate is a card of the player's own open tray, still in the Deck at the place the tray follows (a plain
        /// "Special Summon 1 from your Deck" never qualifies); a zone prompt only when its hint names a card.
        /// </summary>
        private bool Qualifies(Prompt prompt)
        {
            if (!_ctx.ChainResolving) return false;
            var hint = _ctx.PromptHint[prompt.Player & 1];
            if (prompt is PlacePrompt p) return !p.DisableField && p.Count == 1 && SummonLookahead.HintCard(hint, _ctx.Cards) != 0;
            if (prompt is SelectCardPrompt s && hint == DuelContext.HintSpSummon)
                return DebugRevealMutant == "anyselection" || AllInTray(prompt.Player, s.Cards);
            return false;
        }

        private bool AllInTray(int player, List<CardRef> cards)
        {
            var tray = Reveals?.OpenTray(player);
            if (tray == null || cards.Count == 0) return false;
            var left = tray.Cards.Where(c => c.Now == null).ToList();
            foreach (var card in cards)
            {
                var match = left.FirstOrDefault(c => c.Code == card.Code && card.Controller == player && card.Location == Location.Deck && c.Sequence == card.Sequence);
                if (match == null) return false;
                left.Remove(match);
            }
            return true;
        }

        private void AttachForm(Prompt prompt, ChoiceSet set)
        {
            if (Lookahead == null || !Qualifies(prompt) || ReferenceEquals(prompt, _lookedAt)) return;
            // At most one probe per chain link (fix 2): a link whose first qualifying prompt gave no run, or whose run was
            // dropped, gets no other probe. The `probeagain` mutant probes at every qualifying prompt.
            var link = LinkKey();
            if (link == _probedLink && DebugRevealMutant != "probeagain") return;
            _probedLink = link;
            _lookedAt = prompt;
            ProbesRun++;
            var run = Lookahead(prompt.Player);
            if (run == null || run.Player != prompt.Player || !run.Matches(prompt, _ctx.PromptHint[prompt.Player & 1])) return;

            var entries = run.Entries.Select(e => e.Copy()).ToList();
            var tray = Reveals?.OpenTray(prompt.Player);
            if (tray != null)
            {
                var left = tray.Cards.Where(c => c.Now == null).ToList();
                foreach (var e in entries)
                {
                    var match = left.FirstOrDefault(c => c.Index == e.RevealIndex && c.Code == e.Code);
                    e.RevealIndex = match?.Index ?? -1;
                    if (match != null) left.Remove(match);
                }
            }
            else if (Reveals != null) foreach (var e in entries) e.RevealIndex = -1;
            // Tray order when every monster is from the tray, else prompt order.
            if (entries.Count > 0 && entries.All(e => e.RevealIndex >= 0)) entries = entries.OrderBy(e => e.RevealIndex).ToList();
            set.Form = new SummonForm(prompt, prompt.Player, run.Source, entries, run.FreeZones.ToList(), run.Summon);
            if (run.Fates.Count > 0) Reveals?.Predict(prompt.Player, run.Fates);
        }

        private void Drop(string why)
        {
            _plan = null;
            PlansDropped++;
            LastPlanDrop = why;
        }

        /// <summary>`nodrop` mutant: the plan answers anyway (with its next step) instead of dropping.</summary>
        private byte[]? NoDrop(Prompt prompt, out string why, string reason)
        {
            why = reason;
            if (DebugRevealMutant != "nodrop" || _plan == null) return null;
            int next = Array.FindIndex(_plan.Placed, x => !x);
            if (prompt is PositionPrompt && _plan.Current >= 0) return Responses.Int32((int)_plan.Steps[_plan.Current].Position);
            if (next >= 0) return Responses.Places(new[] { ((byte)_plan.Player, Location.MZone, (byte)Math.Max(0, _plan.Steps[next].Zone)) });
            return Responses.Int32(0);
        }

        /// <summary>The plan's answer to a prompt, or null (with why) when the plan has none: the plan is then dropped.</summary>
        private byte[]? PlanAnswer(Prompt prompt, out string why)
        {
            var plan = _plan!;
            why = "";
            if (prompt.Player != plan.Player) return NoDrop(prompt, out why, "a prompt for another player");
            var hint = _ctx.PromptHint[prompt.Player & 1];
            byte[]? answer = null;
            switch (prompt)
            {
                case SelectCardPrompt s when plan.Selection != null && !plan.SelectionDone:
                    if (hint != DuelContext.HintSpSummon || s.Min != plan.Selection.Length || s.Max != plan.Selection.Length
                        || plan.Selection.Any(i => i < 0 || i >= s.Cards.Count))
                        return NoDrop(prompt, out why, "the selection is not the one planned");
                    plan.SelectionDone = true;
                    answer = Responses.Cards(plan.Selection);
                    break;
                case PlacePrompt p:
                {
                    var code = SummonLookahead.HintCard(hint, _ctx.Cards);
                    if (p.DisableField || p.Count != 1 || code == 0) return NoDrop(prompt, out why, "a zone prompt the plan has no answer for");
                    int step = -1;
                    for (int i = 0; i < plan.Steps.Count; i++)
                        if (!plan.Placed[i] && plan.Steps[i].Code == code) { step = i; break; }
                    if (step < 0) return NoDrop(prompt, out why, $"the core asks a zone for a card the plan does not name ({code})");
                    int zone = plan.Steps[step].Zone;
                    if (zone < 0 || zone > 4 || (p.BlockedZones & (1u << zone)) != 0) return NoDrop(prompt, out why, $"the planned zone {zone} is no longer free");
                    plan.Placed[step] = true;
                    plan.Current = step;
                    answer = Responses.Places(new[] { ((byte)plan.Player, Location.MZone, (byte)zone) });
                    break;
                }
                case PositionPrompt q:
                {
                    int step = plan.Current;
                    if (step < 0 || plan.Positioned[step] || plan.Steps[step].Code != q.Code)
                        return NoDrop(prompt, out why, "a position prompt the plan has no answer for");
                    var position = plan.Steps[step].Position;
                    if (DebugRevealMutant == "planbytes" && (q.Positions & position) != 0) position = FirstOffered(q.Positions);
                    if (position == 0 || (q.Positions & position) == 0) return NoDrop(prompt, out why, $"the planned position 0x{position:x} is not offered (0x{q.Positions:x})");
                    plan.Positioned[step] = true;
                    answer = Responses.Int32((int)position);
                    break;
                }
                default:
                    return NoDrop(prompt, out why, $"a {prompt.GetType().Name} the plan has no answer for");
            }
            if (plan.Complete)
            {
                _plan = null;
                PlansCompleted++;
            }
            return answer;
        }

        private static uint FirstOffered(uint mask)
        {
            for (int bit = 0; bit < 4; bit++) if ((mask & (1u << bit)) != 0) return 1u << bit;
            return 0;
        }
    }
}

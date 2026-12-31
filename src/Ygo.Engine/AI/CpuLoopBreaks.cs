namespace Ygo.Engine.AI
{
    /// <summary>
    /// Test switches for `--cpu-loop-test --break &lt;name&gt;` (JAK-118): each one turns one of the Battle Phase rules back to
    /// what it was before, so the test can show that its case fails without that rule. All false in play; nothing else sets
    /// them. Read on every thread (the planner's rollouts), so set them only before a duel starts.
    /// </summary>
    public static class CpuLoopBreaks
    {
        /// <summary>"battle": <see cref="DuelContext.Battle"/> is not cleared when the Battle Phase menu comes back (an attack
        /// called off in the battle step, Sakuretsu Armor) or when the attack is offered again (a replay).</summary>
        public static bool StaleBattle;
        /// <summary>"replay": an optional effect counts as used for the whole attack, whatever the attack target, and a replay
        /// is not a new attack.</summary>
        public static bool OncePerAttack;
        /// <summary>"answer": the Battle Phase menu itself marks an attack being declared, whatever it was answered with.</summary>
        public static bool AnswerBlind;
        /// <summary>"pay": the CPU doesn't pay an attack's cost (it finishes the selection empty, as before JAK-118).</summary>
        public static bool NoAttackCost;
        /// <summary>"bounce": a declared attack that never happened may be declared again at once.</summary>
        public static bool NoBounceGuard;
        /// <summary>"repeat": the CPU says yes to the same optional effect in the same situation every time it is asked.</summary>
        public static bool NoRepeatGuard;

        /// <summary>"weigh" (JAK-124): the CPU without the planner pays every attack cost it can, as before JAK-124.</summary>
        public static bool AlwaysPay;
        /// <summary>"forced" (JAK-124): a forced attack's cost may be called off too.</summary>
        public static bool CallOffForced;
        /// <summary>"turnlong" (JAK-124): a cost call-off holds for the whole turn, even after another attack.</summary>
        public static bool CostCallOffForTurn;

        /// <summary>"sum" (JAK-124): a direct cost attack's lethal counts only its own ATK, not the other attackers'.</summary>
        public static bool NoLethalSum;

        /// <summary>"atonce" (JAK-185): the CPU without the planner pays an attack cost of several cards as before JAK-185: at once,
        /// with the cheapest cards whether they could still attack or not, and at skill 0.9 and up without weighing it.</summary>
        public static bool PaySeveralAtOnce;

        public static readonly string[] Names = { "battle", "replay", "answer", "pay", "bounce", "repeat", "weigh", "forced", "turnlong", "sum", "atonce" };

        public static void Set(string name, bool on)
        {
            switch (name)
            {
                case "battle": StaleBattle = on; break;
                case "replay": OncePerAttack = on; break;
                case "answer": AnswerBlind = on; break;
                case "pay": NoAttackCost = on; break;
                case "bounce": NoBounceGuard = on; break;
                case "repeat": NoRepeatGuard = on; break;
                case "weigh": AlwaysPay = on; break;
                case "forced": CallOffForced = on; break;
                case "turnlong": CostCallOffForTurn = on; break;
                case "sum": NoLethalSum = on; break;
                case "atonce": PaySeveralAtOnce = on; break;
            }
        }
    }
}

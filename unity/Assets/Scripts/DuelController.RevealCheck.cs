using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-revealcheck &lt;folder&gt;` (JAK-119, dev only): Cyber Jar resolving as the app shows it today, at Normal speed, filmed
    /// and logged. Observation only: it changes no game behaviour. Case A: your turn 1, you Flip Summon your set Cyber Jar.
    /// Case B: their turn 2, their Summoned Skull attacks your set Cyber Jar (your Labyrinth Wall is no target for it). Each
    /// Deck's top 5 is staged (3 Level 4 or lower monsters, 1 Level 5+, 1 Spell) under 5 vanilla fillers the opening hand
    /// draws (and one more for their turn-2 draw in case B). For each of your prompts from the flip to rest: one line
    /// (type, title, detail, mode, choices), a still 1.2 s after it shows (reveal-NN-what.png), then the answer (monster 1:
    /// first zone, face-up Attack; monster 2: another zone, face-down Defense; monster 3: the first choices). Also every core
    /// message and narrator line with its time since the flip, a still every 0.4 s between prompts and for 6 s after
    /// (reveal-t&lt;ms&gt;.png), and the final board. Case B's files start reveal-b-.
    /// </summary>
    public sealed partial class DuelController
    {
        private const uint RevealJar = 34124316;

        /// <summary>One staged case: its file prefix, its clock (real seconds; -1 until the flip) and what it saw.</summary>
        private sealed class RevealRun
        {
            public string Folder = "", Prefix = "";
            public float T0 = -1, ChainEndAt = -1, RestAt = -1, LastPromptAt = -1;
            public bool Solving, CpuBattle, Missed, StageFailed, Closed;
            public int Confirms, SpSummons, Prompts, Unanswered, TurnPlayer;
            public string Tag => Prefix.Length == 0 ? "" : "case B: ";
            public float Now => Time.realtimeSinceStartup - T0;
        }

        private static Dictionary<byte, string>? _msgNames;

        /// <summary>`-revealrows watch`: the observation run (JAK-119 task 1), filmed at Normal speed.</summary>
        private IEnumerator RevealWatch(string folder)
        {
            Directory.CreateDirectory(folder);
            int speed0 = speedIndex;
            bool finished = false;
            StartCoroutine(RevealWatchdog(() => finished));
            yield return new WaitForSecondsRealtime(0.5f);
            var a = new RevealRun { Folder = folder };
            yield return RevealCase(a, cpuTurn: false);
            if (a.Missed) { RevealQuit(speed0, 1); yield break; }
            var b = new RevealRun { Folder = folder, Prefix = "b-" };
            yield return RevealCase(b, cpuTurn: true);
            if (b.StageFailed) { RevealQuit(speed0, 1); yield break; }
            finished = true;
            Debug.Log("reveal check: done");
            yield return new WaitForSecondsRealtime(0.5f);
            RevealQuit(speed0, 0);
        }

        private void RevealQuit(int speed0, int code)
        {
            speedIndex = speed0; // this run's speed only: never saved
            UpdateControls();
            Application.Quit(code);
        }

        private IEnumerator RevealWatchdog(Func<bool> finished)
        {
            yield return new WaitForSecondsRealtime(300);
            if (finished()) yield break;
            Debug.Log("reveal check: FAIL the watchdog's 5 minutes ran out");
            Application.Quit(1);
        }

        // ---- Staging ---------------------------------------------------------------------------------------------------

        /// <summary>A Deck's top cards (top first), with <paramref name="above"/> fillers on them for the draws before the flip.</summary>
        private static IEnumerable<PlacedCard> RevealDeckTop(byte team, uint[] top, int above)
        {
            uint[] fillers = { 75356564, 4931562, 38142739, 18710707, 40374923, 32452818 }; // vanilla, 1500 ATK or less
            var down = Ygo.Engine.Position.FaceDownDefense;
            // Each card added goes on top: the 5th from the top first, the fillers last.
            for (int i = top.Length - 1; i >= 0; i--) yield return new PlacedCard(team, top[i], Location.Deck, 0, down);
            for (int k = 0; k < above; k++) yield return new PlacedCard(team, fillers[k % fillers.Length], Location.Deck, 0, down);
        }

        private IEnumerator RevealCase(RevealRun run, bool cpuTurn)
        {
            // Gemini Elf, Summoned Skull, Vorse Raider, Monster Reborn, La Jinn / Battle Ox, Black Luster Ritual, Alexandrite
            // Dragon, Dark Magician, Luster Dragon (a Ritual Spell they can't use, so nothing after the resolution clears the board).
            uint[] yourTop = { 69140098, 70781052, 14898066, 83764718, 97590747 };
            uint[] theirTop = { 5053103, 55761792, 43096270, 46986414, 11091375 };
            uint yourOther = cpuTurn ? 67284908u : 15025844u;  // Labyrinth Wall (DEF 3000) / Mystical Elf
            uint theirOther = cpuTurn ? 70781052u : 91152256u; // Summoned Skull (2500 beats any CPU's face-down bar) / Celtic Guardian
            var setup = new List<PlacedCard>
            {
                new PlacedCard(0, RevealJar, Location.MZone, 2, Ygo.Engine.Position.FaceDownDefense),
                new PlacedCard(0, yourOther, Location.MZone, 1, cpuTurn ? Ygo.Engine.Position.FaceUpDefense : Ygo.Engine.Position.FaceUpAttack),
                new PlacedCard(1, theirOther, Location.MZone, 2, Ygo.Engine.Position.FaceUpAttack),
            };
            setup.AddRange(RevealDeckTop(0, yourTop, 5));
            setup.AddRange(RevealDeckTop(1, theirTop, cpuTurn ? 6 : 5));
            _checkSetup = setup;
            _pickCharacter[0] = -1;
            _pickDeck[0] = "classic";
            _pickCharacter[1] = Math.Max(0, _roster.FindIndex(p => p.Id == "rookie-ryo"));
            _pickDeck[1] = "classic";
            seed = 31;
            _paused = false;
            _nextFirstPlayer = 0; // you take turn 1 in both cases
            var stale = _view.Prompt.Current; // the last case's idle list, until the new duel asks
            NewDuel();
            speedIndex = Speeds.Length - 1; // fast up to the flip
            UpdateControls();
            var until = Time.realtimeSinceStartup + 30;
            while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current is { Prompt: IdlePrompt } fresh && fresh != stale && _human?.Current == fresh && _board.TurnPlayer == 0))
                yield return null;

            // Staged as asked: both top 5s under the hands just drawn, Cyber Jar set, one other monster a side.
            string Top(byte p, int above) => string.Join(", ", _duel!.QueryLocation(p, Location.Deck).AsEnumerable().Reverse().Skip(above).Take(5).Select(c => RevealName(c?.Code ?? 0)));
            bool TopIs(byte p, uint[] want, int above)
            {
                var deck = _duel!.QueryLocation(p, Location.Deck);
                return deck.Count >= want.Length + above && want.Select((c, i) => deck[deck.Count - 1 - above - i]?.Code == c).All(x => x);
            }
            var mz = _duel!.QueryLocation(0, Location.MZone);
            bool staged = _view.Prompt.Current?.Prompt is IdlePrompt && mz.Count > 2 && mz[2]?.Code == RevealJar && TopIs(0, yourTop, 0)
                          && TopIs(1, theirTop, cpuTurn ? 1 : 0);
            Debug.Log($"reveal check: {(staged ? "ok  " : "FAIL")} {run.Tag}the duel was staged (your top 5: {Top(0, 0)}; theirs: {Top(1, cpuTurn ? 1 : 0)}{(cpuTurn ? ", under their turn-2 draw" : "")})");
            if (!staged) { run.Missed = run.StageFailed = true; yield break; }

            Action<byte[]> onMessage = m => RevealMessage(run, m, cpuTurn);
            Action<string> onLine = line => { if (run.T0 >= 0 && !run.Closed) Debug.Log($"reveal check: {run.Tag}log t={run.Now:0.00}s \"{line}\""); };
            var runner = _runner!;
            var narrator = _narrator!;
            runner.MessageReceived += onMessage;
            narrator.Line += onLine;
            if (!cpuTurn)
            {
                // Case A: your Main Phase 1, Cyber Jar flipped from the idle list.
                var idle = _view.Prompt.Current!;
                int flip = idle.Choices.FindIndex(c => c.Card?.Code == RevealJar && c.Label.StartsWith("Flip Summon"));
                Debug.Log($"reveal check: {(flip >= 0 ? "ok  " : "FAIL")} Flip Summon offered for Cyber Jar ({(flip >= 0 ? idle.Choices[flip].Label : "missing")})");
                if (flip < 0) { run.Missed = run.StageFailed = true; runner.MessageReceived -= onMessage; narrator.Line -= onLine; yield break; }
                speedIndex = NormalSpeed;
                UpdateControls();
                run.T0 = Time.realtimeSinceStartup;
                _view.Prompt.ClickChoice(flip);
            }
            else
            {
                // Case B: your turn 1 straight to the End Phase; their turn runs fast up to its Battle Phase (Normal speed from there,
                // RevealMessage), the clock starting at their first attack.
                _view.GoToPhase("end");
                until = Time.realtimeSinceStartup + 90;
                while (Time.realtimeSinceStartup < until && run.T0 < 0 && !run.Missed)
                {
                    var set = _view.Prompt.Current;
                    if (set != null && _runner!.IsWaiting && _runner.WaitingFor == 0 && _human?.Current == set && !(set.Prompt is IdlePrompt))
                        RevealAnswerPlainly(set);
                    yield return null;
                }
                if (run.T0 < 0)
                {
                    Debug.Log($"reveal check: skip case B: their turn passed without an attack on Cyber Jar (turn {_board.Turn}, phase 0x{_board.Phase:x})");
                    runner.MessageReceived -= onMessage;
                    narrator.Line -= onLine;
                    yield break;
                }
            }
            yield return RevealFilm(run);
            run.Closed = true;
            runner.MessageReceived -= onMessage;
            narrator.Line -= onLine;
            RevealReport(run);
        }

        // ---- The resolution, filmed ------------------------------------------------------------------------------------

        private IEnumerator RevealFilm(RevealRun run)
        {
            ChoiceSet? seen = null;
            int places = 0, positions = 0;
            float nextShot = Time.realtimeSinceStartup + 0.4f, quietSince = -1;
            var until = Time.realtimeSinceStartup + 150;
            while (Time.realtimeSinceStartup < until)
            {
                float now = Time.realtimeSinceStartup;
                var set = _view.Prompt.Current;
                if (set != null && set != seen && _runner!.IsWaiting && _runner.WaitingFor == 0 && _human?.Current == set)
                {
                    seen = set;
                    if (set.Prompt is IdlePrompt or BattlePrompt) { yield return null; continue; } // the board waits on you: at rest
                    if (run.RestAt >= 0) { RevealAnswerPlainly(set); yield return null; continue; } // after rest: not the reveal's
                    int n = ++run.Prompts;
                    string what = set.Prompt is PlacePrompt ? $"zone-m{places + 1}" : set.Prompt is PositionPrompt ? $"position-m{positions + 1}"
                        : set.IsChain ? "chain" : set.Prompt.GetType().Name.Replace("Prompt", "").ToLowerInvariant();
                    Debug.Log($"reveal check: {run.Tag}prompt #{n} {set.Prompt.GetType().Name} title=\"{set.Title}\" detail=\"{set.Detail.Replace("\n", " / ")}\" mode={set.Mode} "
                              + $"{set.Min}/{set.Max} choices=[{string.Join(" | ", set.Choices.Select(c => c.Label))}] t={run.Now:0.00}s");
                    Debug.Log($"reveal check: {run.Tag}prompt #{n} shown as: dialog \"{_view.Dialogs.Kind}\", list {(_view.PromptListShown ? "shown" : "hidden")}");
                    yield return new WaitForSecondsRealtime(1.2f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(run.Folder, $"reveal-{run.Prefix}{n:00}-{what}.png"));
                    yield return null;
                    string answer;
                    if (set.Prompt is PlacePrompt) answer = RevealPlace(set, ++places);
                    else if (set.Prompt is PositionPrompt) answer = RevealPosition(set, ++positions);
                    else answer = RevealAnswerPlainly(set);
                    yield return null;
                    bool took = _view.Prompt.Current != set || _human?.Current != set;
                    if (!took) run.Unanswered++;
                    Debug.Log($"reveal check: {run.Tag}prompt #{n} answered: {answer}{(took ? "" : " (still showing!)")}");
                    run.LastPromptAt = Time.realtimeSinceStartup;
                    nextShot = run.LastPromptAt + 0.4f;
                    continue;
                }
                // At rest: the chain is over and nothing has moved for half a second.
                if (run.ChainEndAt >= 0 && run.RestAt < 0)
                {
                    if (_view.Fx.Busy) quietSince = -1;
                    else if (quietSince < 0) quietSince = now;
                    else if (now - quietSince >= 0.5f) { run.RestAt = now; Debug.Log($"reveal check: {run.Tag}at rest t={run.Now:0.00}s"); }
                }
                if (now >= nextShot)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(run.Folder, $"reveal-{run.Prefix}t{(int)(run.Now * 1000):00000}.png"));
                    nextShot = now + 0.4f;
                }
                if (run.RestAt >= 0 && now >= Math.Max(run.RestAt, run.LastPromptAt) + 6f) break;
                yield return null;
            }
        }

        /// <summary>Monster 1: the first zone offered; monster 2: the last (another zone); then the first. Clicked on the board.</summary>
        private string RevealPlace(ChoiceSet set, int monster)
        {
            int pick = monster == 2 ? set.Choices.Count - 1 : 0;
            var zone = set.Choices[pick].Card;
            if (zone is { } z) _view.DebugClickCard(z.Controller, z.Location, (int)z.Sequence); // the click on the glowing zone
            if (_view.Prompt.Current == set) _view.Prompt.ClickChoice(pick);
            return $"zone \"{set.Choices[pick].Label}\" (choice {pick + 1} of {set.Choices.Count}, clicked on the board)";
        }

        /// <summary>Monster 1: face-up Attack; monster 2: face-down Defense; then the first offered.</summary>
        private string RevealPosition(ChoiceSet set, int monster)
        {
            string want = monster == 1 ? "Face-up Attack" : monster == 2 ? "Face-down Defense" : "";
            int pick = want.Length == 0 ? 0 : Math.Max(0, set.Choices.FindIndex(c => c.Label.StartsWith(want)));
            _view.Prompt.ClickChoice(pick);
            return $"\"{set.Choices[pick].Label}\"";
        }

        /// <summary>Anything else: Cyber Jar's own trigger taken, other chances passed, the first choices.</summary>
        private string RevealAnswerPlainly(ChoiceSet set)
        {
            if (set.IsChain)
            {
                int jar = set.Choices.FindIndex(c => c.Card?.Code == RevealJar);
                if (set.CanCancel) { _view.Prompt.CancelSelection(); return "passed"; }
                _view.Prompt.ClickChoice(Math.Max(0, jar));
                return $"\"{set.Choices[Math.Max(0, jar)].Label}\"";
            }
            if (set.Prompt is EffectYesNoPrompt or YesNoPrompt)
            {
                bool jar = set.Prompt is EffectYesNoPrompt { Card: var c } && c.Code == RevealJar;
                int pick = Math.Max(0, set.Choices.FindIndex(ch => ch.Label == (jar ? "Yes" : "No")));
                _view.Prompt.ClickChoice(pick);
                return $"\"{set.Choices[pick].Label}\"";
            }
            if (set.Mode == ChoiceMode.Single) { _view.Prompt.ClickChoice(0); return $"\"{set.Choices.FirstOrDefault()?.Label}\""; }
            for (int i = 0; i < Math.Max(1, set.Min); i++) _view.Prompt.ClickChoice(i);
            _view.Prompt.Confirm();
            return $"the first {Math.Max(1, set.Min)}, confirmed";
        }

        // ---- Messages and the end ----------------------------------------------------------------------------------------

        private void RevealMessage(RevealRun run, byte[] m, bool cpuTurn)
        {
            if (run.Closed) return;
            if (cpuTurn && run.T0 < 0)
            {
                // Their Battle Phase at Normal speed; the clock starts at their first attack. Back on your turn: no attack came.
                if (m[0] == Msg.NewTurn) { run.TurnPlayer = m[1] & 1; if (run.TurnPlayer == 0) run.Missed = true; }
                if (m[0] == Msg.NewPhase && m.Length >= 3 && (m[1] | m[2] << 8) == Ygo.Engine.Phase.BattleStart && run.TurnPlayer == 1)
                {
                    run.CpuBattle = true;
                    speedIndex = NormalSpeed;
                    UpdateControls();
                }
                if (m[0] != Msg.Attack || !run.CpuBattle) return;
                run.T0 = Time.realtimeSinceStartup;
            }
            if (run.T0 < 0) return;
            if (m[0] == Msg.ChainSolving) run.Solving = true;
            if (m[0] == 30) run.Confirms++;
            if (m[0] == Msg.SpSummoning) run.SpSummons++;
            if (m[0] == Msg.ChainEnd && run.Solving && run.ChainEndAt < 0) run.ChainEndAt = Time.realtimeSinceStartup;
            Debug.Log($"reveal check: {run.Tag}msg {m[0]} {RevealMsgName(m[0])} t={run.Now:0.00}s{RevealMsgDetail(m)}{(run.RestAt >= 0 ? " (after rest)" : "")}");
        }

        /// <summary>The engine's name for a core message (Ygo.Engine.Msg), else the core's own, marked as having no constant.</summary>
        private static string RevealMsgName(byte id)
        {
            _msgNames ??= typeof(Msg).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(byte))
                .ToDictionary(f => (byte)f.GetRawConstantValue(), f => f.Name);
            if (_msgNames.TryGetValue(id, out var name)) return name;
            string core = id switch
            {
                3 => "WAITING", 30 => "CONFIRM_DECKTOP", 34 => "REFRESH_DECK", 36 => "SHUFFLE_SET_CARD", 38 => "DECK_TOP", 55 => "SWAP",
                61 => "SUMMONED", 63 => "SPSUMMONED", 65 => "FLIPSUMMONED", 71 => "CHAINED", 80 => "CARD_SELECTED", 81 => "RANDOM_SELECTED",
                83 => "BECOME_TARGET", 111 => "BATTLE", 113 => "DAMAGE_STEP_START", 120 => "MISSED_EFFECT", 162 => "RELOAD_FIELD", 165 => "PLAYER_HINT",
                _ => "?",
            };
            return $"(no engine constant; core MSG_{core})";
        }

        /// <summary>For the messages about cards: which card, and for a move where from and to. Read-only parsing.</summary>
        private string RevealMsgDetail(byte[] m)
        {
            string Loc(byte l) => l switch { 0x01 => "Deck", 0x02 => "hand", 0x04 => "Monster Zone", 0x08 => "S/T Zone", 0x10 => "GY", 0x20 => "banished", 0x40 => "Extra Deck", _ => $"0x{l:x}" };
            uint U32(int at) => m.Length >= at + 4 ? BitConverter.ToUInt32(m, at) : 0;
            switch (m[0])
            {
                case Msg.Move when m.Length >= 25:
                    return $" {RevealName(U32(1))}: P{m[5]} {Loc(m[6])} -> P{m[15]} {Loc(m[16])}";
                case Msg.PosChange or Msg.Set or Msg.Summoning or Msg.SpSummoning or Msg.FlipSummoning or Msg.Chaining:
                    return $" {RevealName(U32(1))}";
                case 30 when m.Length >= 6: // player, count, then per card: code, controller, location, sequence
                    int count = (int)U32(2);
                    var codes = Enumerable.Range(0, count).Select(i => 6 + i * 10).Where(at => at + 4 <= m.Length).Select(at => RevealName(U32(at)));
                    return $" player {m[1]}: {string.Join(", ", codes)}";
                case Msg.ShuffleHand or Msg.ShuffleDeck:
                    return $" player {m[1]}";
                case 36 when m.Length >= 3: // location, count, then the cards' places before and after
                    return $" {Loc(m[1])}, {m[2]} card(s)";
                default:
                    return "";
            }
        }

        private string RevealName(uint code) => code == 0 ? "(hidden)" : _cardPack!.Get(code)?.Name ?? code.ToString();

        private void RevealReport(RevealRun run)
        {
            bool resolved = run.Confirms >= 2 && run.ChainEndAt >= 0;
            Debug.Log($"reveal check: {(resolved ? "ok  " : "FAIL")} {run.Tag}Cyber Jar resolved ({run.Confirms} deck-top reveals, {run.SpSummons} Special Summons, chain end at {(run.ChainEndAt < 0 ? -1 : run.ChainEndAt - run.T0):0.00}s)");
            Debug.Log($"reveal check: {(run.Unanswered == 0 && run.RestAt >= 0 ? "ok  " : "FAIL")} {run.Tag}the prompts were answered ({run.Prompts} prompts, {run.Unanswered} left showing)");
            for (byte p = 0; p < 2; p++)
            {
                var zones = _duel!.QueryLocation(p, Location.MZone);
                for (int s = 0; s < Math.Min(5, zones.Count); s++)
                {
                    var c = zones[s];
                    if (c == null) { Debug.Log($"reveal check: {run.Tag}board {(p == 0 ? "you" : "them")} zone {s + 1}: empty"); continue; }
                    string shown = c.IsFaceUp ? RevealName(c.Code) : $"face-down (it is {RevealName(c.Code)})";
                    Debug.Log($"reveal check: {run.Tag}board {(p == 0 ? "you" : "them")} zone {s + 1}: {shown}, {DuelText.Position(c.Position)}");
                }
            }
            int hand0 = _duel!.QueryLocation(0, Location.Hand).Count, hand1 = _duel.QueryLocation(1, Location.Hand).Count;
            Debug.Log($"reveal check: {run.Tag}hands: you {hand0}, them {hand1}");
            Debug.Log($"reveal check: {run.Tag}from the {(run.Prefix.Length == 0 ? "flip" : "attack")} to rest: {(run.RestAt < 0 ? -1 : run.RestAt - run.T0):0.00}s");
        }
    }
}

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-revealcheck &lt;folder&gt; [-revealmutant &lt;name&gt;] [-revealrows tray|form|look|use|pace|watch]` (JAK-119 Part U rows T1-T4,
    /// F1-F9, C1-C2; docs/dev/CYBER-JAR-TRAY-SPEC-2026-12-17.md "Verify"; JAK-129 and JAK-130 rows T5, T6, F10-F19;
    /// docs/dev/DUEL-BOARD-LEFTOVERS-SPEC-2026-12-30.md part B). Staged duels through `_checkSetup`; the window, Reduced motion
    /// and the speed are put back on every exit path; nothing is saved. Parts: tray (T1-T5, Normal speed), form (F1-F9, fast),
    /// look (F10-F14, fast: tokens, names, Swap, tooltips, the zone banner), use (F15-F19 and T6: a resize, two Confirms, clicks
    /// during the fan, the menu, Settings, a 20-card tray), pace (C1-C2, Normal speed and Reduced motion). None named: all five.
    /// </summary>
    public sealed partial class DuelController
    {
        private static readonly Dictionary<string, string[]> RevealMutantRows = new Dictionary<string, string[]>
        {
            // Every row each mutant fails, as run with its own part (-revealrows): the run says "exactly the rows named" or not.
            // notray hides your tray, so its tags (T3) and its going (T4) can't be seen either; earlytray's fake tray is a second
            // tray of theirs that never empties (T3); with no form there is nothing to confirm, drop, count or leave (F1-F8, and
            // F10-F13, F15-F19 when the parts look and use run too: as listed, its own part is form);
            // ignoreform's defaults also differ from the clicked board (F7); quiet silences the shuffle line too (C1).
            ["notray"] = new[] { "T1", "T3", "T4", "T5" }, ["earlytray"] = new[] { "T2", "T3" }, ["notags"] = new[] { "T3", "T5" }, ["staytray"] = new[] { "T4" },
            ["noform"] = new[] { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8" }, ["ignoreform"] = new[] { "F2", "F7" }, ["nocount"] = new[] { "F4" },
            ["gytag"] = new[] { "F4" }, ["nodrop"] = new[] { "F5" }, ["bannerstays"] = new[] { "F5" }, ["keepform"] = new[] { "F8" }, ["nocap"] = new[] { "F9" },
            ["noshuffle"] = new[] { "C1" }, ["quiet"] = new[] { "C1", "C2" },
            // JAK-129, JAK-130 (parts tray and look).
            ["earlytags"] = new[] { "T5" }, ["notokens"] = new[] { "F10" }, ["uprighttokens"] = new[] { "F10" }, ["cutnames"] = new[] { "F11" },
            ["lowswap"] = new[] { "F12" }, ["tipover"] = new[] { "F13" }, ["widebanner"] = new[] { "F14" },
            ["movetip"] = new[] { "F13" }, ["deadtip"] = new[] { "F10", "F13" },
            ["menustays"] = new[] { "F17" }, ["twoconfirms"] = new[] { "F16" }, // (part use)
        };

        private const uint RMysticalElf = 15025844, RDarkMagician = 46986414, RCeltic = 91152256, RPotOfGreed = 55144522, RBeaver = 32452818,
            RGemini = 69140098, RSkull = 70781052, RAlexandrite = 43096270, RDarkHole = 53129443, RVorse = 14898066, RBlueEyes = 89631139,
            RBattleOx = 5053103, RLaJinn = 97590747, RReborn = 83764718, RRitual = 55761792, RLuster = 11091375, RVapor = 10920352,
            RGiantSoldier = 13039848, RMorphing2 = 79106360, RSoulCharge = 54447022, RLabWall = 67284908, RScapegoat = 73915051;
        private static readonly uint[] RYourTop = { RGemini, RSkull, RVorse, RReborn, RLaJinn }, RTheirTop = { RBattleOx, RRitual, RAlexandrite, RDarkMagician, RLuster };
        private static readonly (int w, int h)[] RSizes = { (1280, 720), (1280, 800), (1920, 1080) };

        private int _rOk, _rFail;
        private readonly HashSet<string> _rFailed = new HashSet<string>();
        private string _rFolder = "";
        private RCtx? _rctx;

        private sealed class RCtx
        {
            public int Trigger;
            public bool Revealed, ChainEnded, Sample, TimedOut;
            public int Msg36;
            public float RestAt = -1;
            public readonly List<string> Lines = new List<string>();
            public readonly List<(float t, BoardView.TrayShown? you, BoardView.TrayShown? them, bool riffle, bool prompt)> Frames = new List<(float, BoardView.TrayShown?, BoardView.TrayShown?, bool, bool)>();
        }

        private void RRow(string id, bool ok, string what)
        {
            if (ok) _rOk++; else { _rFail++; _rFailed.Add(id); }
            Debug.Log($"reveal check: {(ok ? "ok  " : "FAIL")} {id} {what}");
        }

        private IEnumerator RevealCheck(string folder, string rows, string mutant)
        {
            if (rows == "watch") { yield return RevealWatch(folder); yield break; }
            Directory.CreateDirectory(folder);
            _rFolder = folder;
            if (mutant.Length > 0 && !RevealMutantRows.ContainsKey(mutant))
            {
                Debug.Log($"reveal check: FAIL unknown mutant \"{mutant}\"; the valid names: {string.Join(", ", RevealMutantRows.Keys)}");
                Debug.Log("reveal check: done (0 ok, 1 FAIL)");
                Application.Quit(1);
                yield break;
            }
            int speed0 = speedIndex, width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            bool over = false;
            void Restore()
            {
                BoardView.DebugRevealMutant = "";
                HumanDuelist.DebugRevealMutant = "";
                FxSettings.ReducedMotionOverride = reduced0;
                speedIndex = speed0; // never saved
                UpdateControls();
                if (Screen.width != width0 || Screen.height != height0) Screen.SetResolution(width0, height0, mode0);
            }
            StartCoroutine(RWatchdog(() => over, Restore));
            BoardView.DebugRevealMutant = mutant is "nodrop" or "quiet" or "notokens" ? "" : mutant; // (the engine's)
            HumanDuelist.DebugRevealMutant = REngineMutant(mutant);
            if (mutant.Length > 0) foreach (var id in RevealMutantRows[mutant]) Debug.Log($"reveal check: mutant {mutant}: row {id} must fail");
            FxSettings.ReducedMotionOverride = false;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return RSize(1280, 720);
            var parts = rows.Length == 0 ? new[] { "tray", "form", "look", "use", "pace" } : rows.Split(',');
            foreach (var part in parts)
            {
                Debug.Log($"reveal check: part {part}");
                var body = part switch { "tray" => RTray(mutant), "form" => RForm(mutant), "look" => RLook(), "use" => RUse(), "pace" => RPace(), _ => null };
                if (body == null) { RRow("rows", false, $"unknown part \"{part}\" (tray, form, look, use, pace, watch)"); continue; }
                yield return RSafe(body, e => RRow("rows", false, $"part {part} threw {e.GetType().Name}: {e.Message}"));
                yield return RSize(1280, 720);
            }
            over = true;
            Restore();
            yield return null;
            Debug.Log($"reveal check: put back the window ({Screen.width}x{Screen.height}), Reduced motion and the speed");
            if (mutant.Length > 0)
            {
                var want = RevealMutantRows[mutant];
                var failed = _rFailed.OrderBy(x => x).ToList();
                Debug.Log($"reveal check: mutant {mutant}: failed [{string.Join(", ", failed)}], {(failed.SequenceEqual(want.OrderBy(x => x)) ? "exactly the rows named" : $"rows named [{string.Join(", ", want)}]")}");
            }
            Debug.Log($"reveal check: done ({_rOk} ok, {_rFail} FAIL)");
            yield return new WaitForSecondsRealtime(0.3f);
            Application.Quit(_rFail > 0 ? 1 : 0);
        }

        /// <summary>The mutants that are the engine's for a whole run (`nodrop` is on in its own row only).</summary>
        private static string REngineMutant(string mutant) => mutant is "quiet" or "notokens" ? mutant : "";

        /// <summary>Runs a part; an exception is a FAIL line, and the run goes on (the window is put back by the caller).</summary>
        private IEnumerator RSafe(IEnumerator inner, Action<Exception> failed)
        {
            while (true)
            {
                object? current;
                try
                {
                    if (!inner.MoveNext()) yield break;
                    current = inner.Current;
                }
                catch (Exception e) { failed(e); yield break; }
                if (current is IEnumerator nested) yield return RSafe(nested, failed);
                else yield return current;
            }
        }

        private IEnumerator RWatchdog(Func<bool> over, Action restore)
        {
            yield return new WaitForSecondsRealtime(530);
            if (over()) yield break;
            restore();
            Debug.Log("reveal check: FAIL the watchdog's 9 minutes ran out");
            Debug.Log($"reveal check: done ({_rOk} ok, {_rFail + 1} FAIL)");
            yield return null;
            Application.Quit(1);
        }

        private (int w, int h) _rAsked = (1280, 720);

        /// <summary>The window as it really is ("1920x1022": macOS can give less than was asked for).</summary>
        private static string RNow => $"{Screen.width}x{Screen.height}";

        /// <summary>For a row: the real size, and plainly so when the one asked for wasn't reached.</summary>
        private string RAt => (Screen.width, Screen.height) == _rAsked ? RNow : $"{RNow} ({_rAsked.w}x{_rAsked.h} was asked for and NOT reached)";

        private IEnumerator RSize(int w, int h)
        {
            _rAsked = (w, h);
            if (Screen.width != w || Screen.height != h)
            {
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 5;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
            }
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        private void RShot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(_rFolder, name));

        // ---- Staging and driving -----------------------------------------------------------------------------------------

        private static IEnumerable<PlacedCard> RDeck(byte team, uint[] top, uint[]? below, int above)
        {
            var down = Ygo.Engine.Position.FaceDownDefense;
            if (below != null) for (int i = below.Length - 1; i >= 0; i--) yield return new PlacedCard(team, below[i], Location.Deck, 0, down);
            foreach (var c in RevealDeckTop(team, top, above)) yield return c;
        }

        private static PlacedCard RUp(byte team, uint code, int seq) => new PlacedCard(team, code, Location.MZone, (uint)seq, Ygo.Engine.Position.FaceUpAttack);
        private static PlacedCard RDown(byte team, uint code, int seq) => new PlacedCard(team, code, Location.MZone, (uint)seq, Ygo.Engine.Position.FaceDownDefense);

        /// <summary>Case A's field: your set Cyber Jar and Mystical Elf, their Celtic Guardian.</summary>
        private static List<PlacedCard> RFieldA() => new List<PlacedCard> { RDown(0, RevealJar, 2), RUp(0, RMysticalElf, 1), RUp(1, RCeltic, 2) };

        /// <summary>A staged duel at your turn 1's Main Phase (fast), the trigger found; <see cref="_rctx"/> null if it failed.</summary>
        private IEnumerator RStage(string what, uint[] you, uint[] them, List<PlacedCard> placed, uint actor = RevealJar, bool fromHand = false,
            uint[]? youBelow = null, uint[]? themBelow = null, int themAbove = 5, Action? afterNew = null)
        {
            _rctx = null;
            var setup = new List<PlacedCard>(placed);
            setup.AddRange(RDeck(0, you, youBelow, 5));
            setup.AddRange(RDeck(1, them, themBelow, themAbove));
            _checkSetup = setup;
            _pickCharacter[0] = -1;
            _pickDeck[0] = "classic";
            _pickCharacter[1] = Math.Max(0, _roster.FindIndex(p => p.Id == "rookie-ryo"));
            _pickDeck[1] = "classic";
            seed = 31;
            _paused = false;
            _nextFirstPlayer = 0;
            var stale = _view.Prompt.Current;
            NewDuel();
            afterNew?.Invoke(); // (F8: looks at the board the moment the new duel exists, before any prompt redraws it)
            speedIndex = Speeds.Length - 1;
            UpdateControls();
            var until = Time.realtimeSinceStartup + 30;
            while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current is { Prompt: IdlePrompt } fresh && fresh != stale && _human?.Current == fresh && _board.TurnPlayer == 0))
                yield return null;
            var idle = _view.Prompt.Current;
            int pick = idle?.Prompt is IdlePrompt
                ? idle.Choices.FindIndex(c => c.Card?.Code == actor && (fromHand ? c.Label.StartsWith("Activate") : c.Label.StartsWith("Flip Summon"))) : -1;
            if (pick < 0)
            {
                RRow("stage", false, $"{what}: the duel was not staged (no {(fromHand ? "Activate" : "Flip Summon")} for {RevealName(actor)})");
                yield break;
            }
            var ctx = new RCtx { Trigger = pick };
            _runner!.MessageReceived += m =>
            {
                if (m[0] == 30) ctx.Revealed = true;
                if (m[0] == 36) ctx.Msg36++;
                if (m[0] == Msg.ChainEnd && (ctx.Revealed || actor != RevealJar)) ctx.ChainEnded = true;
            };
            _narrator!.Line += line => ctx.Lines.Add(line);
            _rctx = ctx;
        }

        private IEnumerator RSampler(RCtx c)
        {
            while (c.Sample)
            {
                bool riffle = false;
                var fx = _view.transform.GetComponentsInChildren<RectTransform>(false);
                foreach (var rt in fx) if (rt.name == "Riffle") { riffle = true; break; }
                c.Frames.Add((Time.unscaledTime, _view.DebugTray(0), _view.DebugTray(1), riffle, _view.Prompt.Current != null));
                yield return null;
            }
        }

        /// <summary>
        /// Clicks the trigger, then answers your prompts until the effect's chain is over and the board is still for 0.5 s:
        /// <paramref name="handler"/> first (null: not handled), else the form's Confirm, else the plain answer.
        /// </summary>
        private IEnumerator RDrive(RCtx c, Func<ChoiceSet, IEnumerator?>? handler, float timeout = 90)
        {
            ChoiceSet? seen = null;
            float quiet = -1, until = Time.realtimeSinceStartup + timeout;
            _view.Prompt.ClickChoice(c.Trigger);
            while (Time.realtimeSinceStartup < until)
            {
                var set = _view.Prompt.Current;
                if (set != null && set != seen && _runner!.IsWaiting && _runner.WaitingFor == 0 && _human?.Current == set)
                {
                    seen = set;
                    if (set.Prompt is IdlePrompt or BattlePrompt) { if (c.ChainEnded) { c.RestAt = Time.realtimeSinceStartup; yield break; } yield return null; continue; }
                    var h = handler?.Invoke(set);
                    if (h != null) yield return h;
                    else if (_view.FormShown) _view.DebugFormConfirm();
                    else RevealAnswerPlainly(set);
                    yield return null;
                    continue;
                }
                if (c.ChainEnded)
                {
                    float now = Time.realtimeSinceStartup;
                    if (_view.Fx.Busy) quiet = -1;
                    else if (quiet < 0) quiet = now;
                    else if (now - quiet >= 0.5f) { c.RestAt = now; yield break; }
                }
                yield return null;
            }
            c.TimedOut = true;
        }

        private string RBoard(byte p)
        {
            var mz = _duel!.QueryLocation(p, Location.MZone);
            return string.Join(" ", mz.Take(5).Select((c, i) => c == null ? $"{i}:-" : $"{i}:{RevealName(c.Code)}/0x{c.Position:x}"));
        }

        private static bool Inside(Rect inner, Rect outer, float slack = 1) =>
            inner.xMin >= outer.xMin - slack && inner.xMax <= outer.xMax + slack && inner.yMin >= outer.yMin - slack && inner.yMax <= outer.yMax + slack;

        private static bool Hits(Rect a, Rect b) => a.xMin < b.xMax - 0.5f && b.xMin < a.xMax - 0.5f && a.yMin < b.yMax - 0.5f && b.yMin < a.yMax - 0.5f;

        private static bool Near(Color a, Color b, float tol = 0.02f) =>
            Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol && Mathf.Abs(a.a - b.a) <= tol + 0.01f;

        // ---- Part tray: T1-T4 --------------------------------------------------------------------------------------------

        private IEnumerator RTray(string mutant)
        {
            yield return RStage("T case A", RYourTop, RTheirTop, RFieldA());
            var c = _rctx;
            if (c == null) yield break;
            speedIndex = NormalSpeed;
            UpdateControls();
            c.Sample = true;
            StartCoroutine(RSampler(c));
            int reveals0 = _view.DebugRevealsPlayed.Count;
            BoardView.TrayShown? atForm = null;
            bool measured = false;
            yield return RDrive(c, set =>
            {
                if (!_view.FormShown || measured) return null;
                measured = true;
                return RTrayAtForm(c, t => atForm = t);
            });
            // Linger and fade: sample until both trays are gone (at most 4 s), then the next idle prompt.
            var until = Time.realtimeSinceStartup + 4;
            while (Time.realtimeSinceStartup < until && (_view.DebugTray(0) != null || _view.DebugTray(1) != null)) yield return null;
            c.Sample = false;
            if (c.TimedOut) RRow("T", false, "case A did not reach rest in 90 s");
            var plays = _view.DebugRevealsPlayed.Skip(reveals0).ToList();
            RTrayTimes(c, plays, "you go first", atForm);
            RTagsWait(c);
            yield return null;
            RRow("T4", _view.DebugTray(0) == null && _view.DebugTray(1) == null,
                $"no tray at the next prompt after the chain (prompt {(_view.Prompt.Current?.Prompt.GetType().Name ?? "none")}, trays {(_view.DebugTray(0) != null ? "yours " : "")}{(_view.DebugTray(1) != null ? "theirs" : "")})");

            // Human second: their Summoned Skull attacks your set Jar on their turn; their tray first, then yours.
            var placedB = new List<PlacedCard> { RDown(0, RevealJar, 2), new PlacedCard(0, RLabWall, Location.MZone, 1, Ygo.Engine.Position.FaceUpDefense), RUp(1, RSkull, 2) };
            yield return RStage("T case B", RYourTop, RTheirTop, placedB, themAbove: 6);
            var b = _rctx;
            if (b == null) yield break;
            // No trigger: you end your turn; their battle at Normal speed (from their Battle Phase).
            int turnPlayer = 0;
            _runner!.MessageReceived += m =>
            {
                if (m[0] == Msg.NewTurn) turnPlayer = m[1] & 1;
                if (m[0] == Msg.NewPhase && m.Length >= 3 && (m[1] | m[2] << 8) == Ygo.Engine.Phase.BattleStart && turnPlayer == 1) { speedIndex = NormalSpeed; UpdateControls(); }
            };
            b.Sample = true;
            StartCoroutine(RSampler(b));
            reveals0 = _view.DebugRevealsPlayed.Count;
            _view.GoToPhase("end");
            var bUntil = Time.realtimeSinceStartup + 120;
            ChoiceSet? seen = null;
            float quiet = -1;
            while (Time.realtimeSinceStartup < bUntil && turnPlayer != 0 || Time.realtimeSinceStartup < bUntil && !b.ChainEnded)
            {
                var set = _view.Prompt.Current;
                if (set != null && set != seen && _runner.IsWaiting && _runner.WaitingFor == 0 && _human?.Current == set && !(set.Prompt is IdlePrompt or BattlePrompt))
                {
                    seen = set;
                    if (_view.FormShown) _view.DebugFormConfirm(); else RevealAnswerPlainly(set);
                }
                if (b.ChainEnded) { if (_view.Fx.Busy) quiet = -1; else if (quiet < 0) quiet = Time.realtimeSinceStartup; else if (Time.realtimeSinceStartup - quiet > 0.5f) break; }
                if (turnPlayer == 0 && _board.Turn >= 3) break;
                yield return null;
            }
            until = Time.realtimeSinceStartup + 4;
            while (Time.realtimeSinceStartup < until && (_view.DebugTray(0) != null || _view.DebugTray(1) != null)) yield return null;
            b.Sample = false;
            if (!b.Revealed) { RRow("T2", false, "case B: no reveal came (their attack on your Jar did not happen)"); yield break; }
            RTrayTimes(b, _view.DebugRevealsPlayed.Skip(reveals0).ToList(), "they go first (you are second)", null);
        }

        /// <summary>At the form's first prompt in case A: T1 at the three sizes (and, for T4, the trays redrawn from the tracker).</summary>
        private IEnumerator RTrayAtForm(RCtx c, Action<BoardView.TrayShown?> keep)
        {
            var wait = Time.realtimeSinceStartup + 3;
            while (Time.realtimeSinceStartup < wait && !_view.FormVisible) yield return null; // the fan first, then the form
            yield return null;
            keep(_view.DebugTray(0));
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                var t = _view.DebugTray(0);
                var field = _view.DebugFieldRect;
                var problems = new List<string>();
                if (t == null) problems.Add("no tray");
                else
                {
                    var codes = t.Cards.Select(x => x.Code).ToList();
                    if (!codes.SequenceEqual(RYourTop)) problems.Add($"cards {string.Join(",", codes.Select(RevealName))}");
                    for (int i = 1; i < t.Cards.Count; i++) if (t.Cards[i].Screen.center.x <= t.Cards[i - 1].Screen.center.x) problems.Add("not left to right");
                    if (!Inside(t.Panel, field)) problems.Add($"panel {t.Panel} outside the field {field}");
                    foreach (var card in t.Cards) if (!Inside(card.Screen, t.Panel)) problems.Add($"card {RevealName(card.Code)} outside the panel");
                    foreach (var (what, rect) in _view.DebugTrayObstacles()) if (Hits(t.Panel, rect)) problems.Add($"covers {what}");
                    for (int z = 0; z < 5; z++) if (Hits(t.Panel, _view.DebugMonsterZone(0, z))) problems.Add($"covers your Monster Zone {z}");
                    if (t.HeaderSize < UiTheme.Floor) problems.Add($"header {t.HeaderSize}");
                    foreach (var card in t.Cards) if (card.Tag.Length > 0 && card.TagSize < UiTheme.Floor) problems.Add($"tag {card.TagSize}");
                }
                string line = c.Lines.FirstOrDefault(l => l.Contains("You reveal")) ?? "";
                bool logged = RYourTop.All(code => line.Contains(RevealName(code)));
                if (!logged) problems.Add("no log line naming the five");
                RRow("T1", problems.Count == 0, $"your tray at {RAt}: {(t == null ? "none" : $"{t.Cards.Count} faces, header \"{t.Header}\" {t.HeaderSize}, panel {t.Panel}")}; log \"{line.Trim()}\""
                    + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems.Distinct())}" : ""));
                RShot($"reveal-form-3-{RNow}.png");
                yield return null;
            }
            yield return RSize(1280, 720);
            // The effects queue cleared and the trays redrawn from the tracker (the last two steps of a replay jump, ShowJumped; not
            // a jump itself: this duel is live): one tray, yours, and no stale one.
            _view.Fx.Clear();
            _view.SyncTraysNow();
            yield return null;
            int objects = _view.transform.GetComponentsInChildren<RectTransform>(true).Count(r => r.name.StartsWith("RevealTray"));
            var mine = _view.DebugTray(0);
            RRow("T4", mine != null && mine.Cards.Count == 5 && _view.DebugTray(1) == null && objects == 1,
                $"the queue cleared and the trays redrawn: your tray {(mine == null ? "missing" : $"{mine.Cards.Count} cards")}, theirs {(_view.DebugTray(1) == null ? "none" : "shown")}, {objects} tray object(s)");
            yield return new WaitForSecondsRealtime(0.3f);
            _view.DebugFormConfirm();
        }

        /// <summary>T2-T4 from one run's frames: when each tray existed, its tags and traces, when it went.</summary>
        private void RTrayTimes(RCtx c, List<(int player, float at)> plays, string label, BoardView.TrayShown? atForm)
        {
            var frames = c.Frames;
            // T2: their tray never before their Reveal plays; five faces at full alpha soon after.
            var theirs = plays.Where(p => p.player == 1).Select(p => p.at).DefaultIfEmpty(-1).First();
            int early = theirs < 0 ? -1 : frames.Count(f => f.t < theirs - 0.001f && f.them != null);
            var after = frames.FirstOrDefault(f => theirs >= 0 && f.t >= theirs && f.t <= theirs + 1.2f && f.them != null && f.them.Cards.Count == 5 && f.them.Alpha >= 0.99f && f.them.Cards.All(x => x.Alpha >= 0.99f));
            RRow("T2", theirs >= 0 && early == 0 && after.them != null,
                $"{label}: their reveal played at {(theirs < 0 ? "never" : $"{theirs - frames[0].t:0.00} s")}; {early} frame(s) of {frames.Count(f => f.t < theirs)} before it showed their tray; "
                + $"five faces at full alpha {(after.them != null ? $"{after.t - theirs:0.00} s after" : "never within 1.2 s")}");
            // T3: settled tags per fate, traces at 0.35, a card leaves one at a time.
            var expect = new[] { "Summoned", "To hand", "Summoned", "To hand", "Summoned" };
            foreach (int p in new[] { 0, 1 })
            {
                var last = frames.Select(f => p == 0 ? f.you : f.them).LastOrDefault(t => t != null && t.Alpha >= 0.99f && t.Cards.All(x => x.Left));
                var problems = new List<string>();
                if (last == null) problems.Add("never saw the tray with every card gone");
                else
                {
                    var tags = last.Cards.Select(x => x.Tag).ToList();
                    if (!tags.SequenceEqual(expect)) problems.Add($"tags [{string.Join(", ", tags)}]");
                    foreach (var x in last.Cards)
                    {
                        var fill = x.Tag == "Summoned" ? Ui.Hex("#7BD88F") : Ui.Hex("#7FB2FF");
                        if (x.Tag.Length > 0 && (x.Predicted || !Near(x.TagFill, fill) || !Near(x.TagInk, Ui.Hex("#161A23")))) problems.Add($"{RevealName(x.Code)} tag colours {x.TagFill}/{x.TagInk}");
                        if (Mathf.Abs(x.Alpha - 0.35f) > 0.02f) problems.Add($"{RevealName(x.Code)} trace alpha {x.Alpha:0.00}");
                    }
                }
                int prev = 0, jumps = 0;
                foreach (var f in frames)
                {
                    var t = p == 0 ? f.you : f.them;
                    if (t == null) continue;
                    int left = t.Cards.Count(x => x.Left);
                    if (left - prev > 1) jumps++;
                    prev = Math.Max(prev, left);
                }
                if (jumps > 0) problems.Add($"{jumps} frame(s) where two cards left at once");
                if (p == 0 && atForm != null)
                {
                    // Classic: the literal, to the value. Ink black: its role.
                    var hollow = UiTheme.Palette == Palette.Classic ? new Color(0x12 / 255f, 0x16 / 255f, 0x20 / 255f, 0.95f) : BoardTheme.InkBlack.TrayTag.WithAlpha(0.95f);
                    foreach (int i in new[] { 1, 3 })
                    {
                        var x = atForm.Cards.ElementAtOrDefault(i);
                        if (x == null || x.Tag != "To hand" || !x.Predicted || !Near(x.TagFill, hollow) || !Near(x.TagInk, Ui.Hex("#7FB2FF")))
                            problems.Add($"at the form card {i + 1}'s tag \"{x?.Tag}\" predicted {x?.Predicted}");
                    }
                }
                RRow("T3", problems.Count == 0, $"{label}, {(p == 0 ? "your" : "their")} tray: {(last == null ? "" : $"[{string.Join(", ", last.Cards.Select(x => x.Tag))}]")}"
                    + (p == 0 && atForm != null ? "; at the form: Summoned Skull and Monster Reborn \"To hand\" (expected, hollow)" : "")
                    + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems)}" : ""));
            }
            // T4: gone within 1.45 s of the close at Tempo 1.
            foreach (int p in new[] { 0, 1 })
            {
                float close = frames.Where(f => (p == 0 ? f.you : f.them)?.Closing == true).Select(f => f.t).DefaultIfEmpty(-1).First();
                float gone = close < 0 ? -1 : frames.Where(f => f.t > close && (p == 0 ? f.you : f.them) == null).Select(f => f.t).DefaultIfEmpty(-1).First();
                float settle = frames.Select(f => p == 0 ? f.you : f.them).Where(x => x != null).Select(x => x!.LastSettle).DefaultIfEmpty(0).Max();
                // Gone 1.2 s after the close plus the 0.25 s fade, unless its last card landed less than 1.0 s before (the read time).
                float allowed = Mathf.Max(1.45f, settle + 1.25f - close);
                const float Slack = 0.05f; // (a frame or two late)
                RRow("T4", close >= 0 && gone >= 0 && gone - close <= allowed + Slack,
                    $"{label}, {(p == 0 ? "your" : "their")} tray: closed at {(close < 0 ? "never" : $"{close - frames[0].t:0.00} s")}, gone {(gone < 0 ? "never" : $"{gone - close:0.00} s later")} "
                    + $"(at most {allowed + Slack:0.00}: 1.45, or 1.25 after its last card landed at {settle - frames[0].t:0.00} s; {Slack:0.00} allowed on top)");
            }
        }

        /// <summary>T5: a predicted tag shows only on a card that has landed in its slot, and does show then.</summary>
        private void RTagsWait(RCtx c)
        {
            int early = 0, settled = 0, fan = 0;
            string first = "";
            foreach (var f in c.Frames)
            {
                if (f.you == null) continue;
                foreach (var x in f.you.Cards)
                {
                    bool landed = f.t >= x.SettleAt - 0.001f;
                    if (!landed) fan++;
                    if (x.Tag.Length == 0 || !x.Predicted) continue;
                    if (landed) { settled++; continue; }
                    early++;
                    if (first.Length == 0) first = $"{RevealName(x.Code)} \"{x.Tag}\" {x.SettleAt - f.t:0.00} s before it landed";
                }
            }
            RRow("T5", early == 0 && settled > 0 && fan > 0,
                $"your expected tags wait for their cards: {early} seen on a card still in the air ({fan} looks at one){(first.Length > 0 ? $", first {first}" : "")}; {settled} on landed cards");
        }

        // ---- Part form: F1-F9 (fast) -------------------------------------------------------------------------------------

        private static readonly Dictionary<uint, (int zone, uint pos)> RWishes = new Dictionary<uint, (int, uint)>
        {
            [RGemini] = (0, 0x1), [RVorse] = (1, 0x8), [RLaJinn] = (4, 0x1),
        };

        private IEnumerator RForm(string mutant)
        {
            // F1, F2: case A by the form (one switch flipped, one monster moved).
            yield return RStage("F case A", RYourTop, RTheirTop, RFieldA());
            var c = _rctx;
            string formBoard = "";
            if (c != null)
            {
                bool seen = false;
                int answers0 = 0, plans0 = 0, shownAfter = 0, delta = -1;
                yield return RDrive(c, set =>
                {
                    if (seen || set.Form == null) return null;
                    seen = true;
                    return RFormF1F2(set, a => answers0 = a, p0 => plans0 = p0);
                });
                if (!seen) { RRow("F1", false, "no decision carried a form in case A"); RRow("F2", false, "no form to confirm"); }
                else
                {
                    var until = Time.realtimeSinceStartup + 1;
                    while (Time.realtimeSinceStartup < until) yield return null;
                    delta = _rFormAnswers;
                    shownAfter = _rFormPromptsAfter;
                    formBoard = RBoard(0);
                    string want = "0:Gemini Elf/0x1 1:Vorse Raider/0x8 2:- 3:- 4:La Jinn the Mystical Genie of the Lamp/0x1";
                    RRow("F2", formBoard == want && delta == 6 && shownAfter == 0 && _human!.PlansCompleted == 1,
                        $"board {formBoard} (want {want}); answers by the plan {delta} (want 6); prompts drawn after Confirm {shownAfter}; PlansCompleted {_human?.PlansCompleted}");
                }
            }

            // F7: the same staged duel by set.Choose clicks ends on the same board.
            yield return RStage("F7 clicks", RYourTop, RTheirTop, RFieldA());
            c = _rctx;
            if (c != null)
            {
                yield return RDrive(c, set =>
                {
                    if (set.Prompt is PlacePrompt && set.Title.StartsWith("Choose a zone for "))
                    {
                        var code = RWishes.Keys.FirstOrDefault(k => set.Title.EndsWith(RevealName(k)));
                        if (code != 0)
                        {
                            int i = set.Choices.FindIndex(ch => ch.Card is { } z && (z.Location & 0x7f) == Location.MZone && z.Sequence == RWishes[code].zone);
                            if (i >= 0) { _view.Prompt.ClickChoice(i); return REmpty(); }
                        }
                    }
                    if (set.Prompt is PositionPrompt pp && RWishes.TryGetValue(pp.Code, out var wish))
                    {
                        string label = wish.pos == 0x8 ? "Face-down Defense" : "Face-up Attack";
                        int i = set.Choices.FindIndex(ch => ch.Label.StartsWith(label));
                        if (i >= 0) { _view.Prompt.ClickChoice(i); return REmpty(); }
                    }
                    return null;
                });
                var clickBoard = RBoard(0);
                RRow("F7", formBoard.Length > 0 && clickBoard == formBoard, $"by the form {formBoard}; by clicks {clickBoard}; plans used by clicks {_human?.PlansCompleted ?? -1}");
            }

            // F5: a forced drop (the form's codes made wrong before Confirm, in this row only): the log line, today's prompts with
            // the zone banner (hidden with Check Field), the duel goes on. The `nodrop` mutant (the engine's) keeps the same tamper
            // and only turns the drop handling off.
            yield return RStage("F5 drop", RYourTop, RTheirTop, RFieldA());
            c = _rctx;
            if (c != null)
            {
                HumanDuelist.DebugRevealMutant = mutant == "nodrop" ? "nodrop" : "";
                int lines0 = DebugDropLines;
                bool banner = false, form = false;
                float shownAlpha = -1, checkAlpha = -1, backAlpha = -1;
                string zoneTitle = "";
                IEnumerator ZonePrompt(ChoiceSet zs)
                {
                    zoneTitle = zs.Title;
                    banner = _view.Dialogs.ZoneBanner != null && !_view.FormShown;
                    yield return RBannerHides(zs, a => shownAlpha = a, a => checkAlpha = a, a => backAlpha = a);
                }
                // After the drop the same prompt can stay current (now plain): it is taken here, as RDrive has already seen it.
                IEnumerator TamperThenZone()
                {
                    yield return RWhenVisible(() => { _view.DebugFormTamper(); _view.DebugFormConfirm(); });
                    for (int i = 0; i < 60 && zoneTitle.Length == 0; i++)
                    {
                        yield return null;
                        var zs = _view.Prompt.Current;
                        if (zs != null && _human?.Current == zs && zs.Prompt is PlacePrompt && zs.Form == null && !_view.FormShown) { yield return ZonePrompt(zs); yield break; }
                    }
                }
                yield return RDrive(c, set =>
                {
                    if (set.Form != null && !form)
                    {
                        form = true;
                        return TamperThenZone();
                    }
                    if (set.Prompt is PlacePrompt && zoneTitle.Length == 0 && form) return ZonePrompt(set);
                    return null;
                });
                HumanDuelist.DebugRevealMutant = REngineMutant(mutant);
                var until = Time.realtimeSinceStartup + 20;
                while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current?.Prompt is IdlePrompt)) yield return null;
                RRow("F5", DebugDropLines == lines0 + 1 && _human!.PlansDropped == 1 && banner && zoneTitle.StartsWith("Choose a zone for ") && _view.Prompt.Current?.Prompt is IdlePrompt
                        && shownAlpha > 0.99f && checkAlpha < 0.01f && backAlpha > 0.99f,
                    $"drop lines {DebugDropLines - lines0} (\"  The plan no longer fits: choosing one at a time\"), why \"{_human?.LastPlanDrop}\"; then \"{zoneTitle}\" with its banner {banner} "
                    + $"(alpha {shownAlpha:0.##}, checking the field {checkAlpha:0.##}, back {backAlpha:0.##}); the duel went on to {(_view.Prompt.Current?.Prompt.GetType().Name ?? "nothing")}");
            }

            // F8: leaving mid-form (a concession; a new duel started over it): nothing of the old form stays, and its Confirm can't
            // reach the new duel.
            yield return RLeaveMidForm(true);
            yield return RLeaveMidForm(false);

            // F9: the column cap: 1 to 5 columns fit (128 px pitch, the 120 px switches and chips never touch); 6 or more: no form.
            {
                var fits = Enumerable.Range(1, 8).Select(k => BoardView.FormFits(k)).ToList();
                bool capOk = fits.Take(5).All(x => x) && fits.Skip(5).All(x => !x);
                RRow("F9", capOk && BoardView.FormMaxColumns * 128 - 8 <= 2 * 330,
                    $"fits by columns 1..8: [{string.Join(",", fits.Select(x => x ? "y" : "n"))}] (want y,y,y,y,y,n,n,n); above {BoardView.FormMaxColumns} the decision is asked one prompt at a time");
            }

            // F3: 0, 1 and 5 summonable monsters.
            yield return RFormCount(0, new[] { RDarkMagician, RPotOfGreed, RSkull, RDarkHole, RBlueEyes });
            yield return RFormCount(1, new[] { RDarkMagician, RPotOfGreed, RCeltic, RDarkHole, RBlueEyes });
            yield return RFormCount(5, new[] { RMysticalElf, RCeltic, RBeaver, RGemini, RVorse });

            // F4: more monsters than zones (Masked HERO Vapor, which card effects cannot destroy, holds zones 0, 1 and 4).
            var placed4 = new List<PlacedCard> { RDown(0, RevealJar, 2), RUp(0, RVapor, 0), RUp(0, RVapor, 1), RUp(0, RVapor, 4), RUp(1, RBattleOx, 1) };
            yield return RStage("F4 two of three", new[] { RMysticalElf, RDarkMagician, RCeltic, RPotOfGreed, RBeaver }, RTheirTop, placed4);
            c = _rctx;
            if (c != null)
            {
                var notes = new List<string>();
                bool ok = false;
                uint leftOut = 0;
                yield return RDrive(c, set =>
                {
                    if (set.Form == null || !_view.FormShown || ok || notes.Count > 0) return null;
                    return RThen(RSomeThenTips(), () =>
                    {
                    var form = set.Form!;
                    string c0 = _view.DebugFormCounter;
                    bool e0 = _view.DebugFormConfirmEnabled;
                    int first = Enumerable.Range(0, form.Entries.Count).First(j => form.Entries[j].Zone >= 0);
                    _view.DebugFormInclude(first);
                    string c1 = _view.DebugFormCounter, r1 = _view.DebugFormReason;
                    bool e1 = _view.DebugFormConfirmEnabled;
                    _view.DebugFormInclude(first);
                    bool e2 = _view.DebugFormConfirmEnabled;
                    var outCol = _view.DebugFormColumns.FirstOrDefault(col => col.Entry >= 0 && !col.Included);
                    leftOut = outCol?.Code ?? 0;
                    // No fate is predicted for a selection's candidates, so the left-out monster gets no "To GY" tag (none invented).
                    var tray = _view.Reveals?.OpenTray(0);
                    bool predicted = tray != null && outCol != null && tray.Cards.Any(rc => rc.Code == outCol.Code && rc.Predicted);
                    bool gyTag = outCol != null && _view.DebugFormPanel!.GetComponentsInChildren<Text>().Any(t => t.text == "To GY");
                    ok = form.IsSelection && form.Summon == 2 && c0 == "2 of 2 chosen" && e0 && c1 == "1 of 2 chosen" && !e1 && r1 == "Choose 1 more monster" && e2 && gyTag == predicted;
                    notes.Add($"{form.Summon} of {form.Entries.Count}; counter \"{c0}\" Confirm {(e0 ? "on" : "off")}; one left out: \"{c1}\" Confirm {(e1 ? "on" : "off")} reason \"{r1}\"; back in: Confirm {(e2 ? "on" : "off")}; "
                              + $"left out {RevealName(leftOut)} tagged To GY {gyTag} (predicted {predicted}); banner \"{_view.FormWords().title}\"");
                    _view.DebugFormConfirm(); // (a handler that runs takes the place of RDrive's own Confirm)
                    });
                });
                bool inGy = leftOut != 0 && _duel!.QueryLocation(0, Location.Grave).Any(x => x?.Code == leftOut);
                RRow("F4", ok && inGy, $"{string.Join("; ", notes)}; {RevealName(leftOut)} ended in the GY {inGy}");
            }

            // F6: Soul Charge (no reveal: the form is its own tray); Morphing Jar #2 (the card decides the position).
            var soul = new List<PlacedCard>
            {
                new PlacedCard(0, RSoulCharge, Location.Hand, 0, Ygo.Engine.Position.FaceDownDefense),
                new PlacedCard(0, RMysticalElf, Location.Grave, 0, Ygo.Engine.Position.FaceUpAttack), new PlacedCard(0, RDarkMagician, Location.Grave, 0, Ygo.Engine.Position.FaceUpAttack),
                new PlacedCard(0, RCeltic, Location.Grave, 0, Ygo.Engine.Position.FaceUpAttack), RUp(1, RBattleOx, 1),
            };
            yield return RStage("F6 Soul Charge", RYourTop, RTheirTop, soul, RSoulCharge, fromHand: true);
            c = _rctx;
            string soulNote = "no form";
            bool soulOk = false;
            if (c != null)
                yield return RDrive(c, set =>
                {
                    if (set.Prompt is SelectCardPrompt && set.Form == null && set.Mode == ChoiceMode.Multi)
                    {
                        for (int i = 0; i < set.Max && i < set.Choices.Count; i++) _view.Prompt.ClickChoice(i);
                        _view.Prompt.Confirm();
                        return REmpty();
                    }
                    if (set.Form != null && _view.FormShown && !soulOk && soulNote == "no form")
                    {
                        var header = _view.DebugFormPanel!.Find("Header")?.GetComponent<Text>()?.text ?? "";
                        var words = _view.DebugFormColumns.Where(col => col.Entry >= 0).Select(col => string.Join("|", col.Segments.Select(sg => sg.seg.name))).ToList();
                        soulOk = header == $"{set.Form.Entries.Count} monsters to Special Summon" && set.Form.Entries.Count >= 2 && words.All(w => w == "Attack|Defense");
                        soulNote = $"header \"{header}\", switches [{string.Join(", ", words)}]";
                        return RThen(RFormShots("reveal-form-soulcharge"), () => _view.DebugFormConfirm());
                    }
                    return null;
                });
            RRow("F6", soulOk, $"Soul Charge: {soulNote}");
            var morph = new List<PlacedCard> { RDown(0, RMorphing2, 2), RUp(0, RBattleOx, 0), RUp(0, RGiantSoldier, 1), RUp(1, RBattleOx, 1), RUp(1, RCeltic, 3) };
            yield return RStage("F6 Morphing Jar #2", new[] { RMysticalElf, RDarkMagician, RCeltic, RPotOfGreed, RBeaver }, new[] { RGemini, RSkull, RAlexandrite, RDarkHole, RVorse }, morph, RMorphing2,
                youBelow: new[] { RPotOfGreed, RGemini, RDarkHole, RVorse }, themBelow: new[] { RPotOfGreed, RMysticalElf, RDarkHole, RBeaver });
            c = _rctx;
            string morphNote = "no form";
            bool morphOk = false;
            if (c != null)
                yield return RDrive(c, set =>
                {
                    if (set.Form != null && _view.FormShown && morphNote == "no form")
                    {
                        var cols = _view.DebugFormColumns.Where(col => col.Entry >= 0).ToList();
                        morphOk = cols.Count >= 2 && cols.All(col => col.Selected == "Card decides" && col.Segments.Count == 0);
                        morphNote = $"{cols.Count} rows: [{string.Join(", ", cols.Select(col => col.Selected))}]";
                        return RThen(RFormShots("reveal-form-morphingjar2"), () => _view.DebugFormConfirm());
                    }
                    return null;
                });
            RRow("F6", morphOk, $"Morphing Jar #2: {morphNote}");
        }

        /// <summary>F5: the zone banner's alpha shown, while checking the field, and back; then answers the zone plainly.</summary>
        private IEnumerator RBannerHides(ChoiceSet set, Action<float> shown, Action<float> checking, Action<float> back)
        {
            yield return null;
            float Alpha() => _view.Dialogs.ZoneBannerGroup != null ? _view.Dialogs.ZoneBannerGroup.alpha : -1;
            shown(Alpha());
            _view.DebugHoldCheckField(true);
            yield return null;
            yield return null;
            checking(Alpha());
            _view.DebugHoldCheckField(false);
            yield return null;
            yield return null;
            back(Alpha());
            if (_human?.Current == set) RevealAnswerPlainly(set);
        }

        /// <summary>The form's ghosts are Ghost0..4, GhostFrame and GhostBadge0..4 (the effects' flying cards are plain "Ghost").</summary>
        private static bool IsFormGhost(string name) =>
            name == "GhostFrame" || name.StartsWith("GhostBadge") || name.Length == 6 && name.StartsWith("Ghost") && char.IsDigit(name[5]);

        /// <summary>What is left of a summon form anywhere on the board (empty: nothing; destroyed objects go at the frame's end).</summary>
        private List<string> RFormLeftovers()
        {
            var left = new List<string>();
            foreach (var rt in _view.GetComponentsInChildren<RectTransform>(false)) // what is active: a torn-down form is off at once
                if (rt.name == "SummonForm" || IsFormGhost(rt.name) || rt.name.StartsWith("MoveHere") || rt.name.StartsWith("SwapTag") || rt.name.StartsWith("FormCard")) left.Add(rt.name);
            if (_view.FormShown) left.Add("FormShown");
            if (_view.Dialogs.Kind == "form") left.Add("the form's banner");
            return left.Distinct().ToList();
        }

        /// <summary>
        /// F8: the form up (case A), then the duel is left (conceded, or a new duel started over it): nothing of the form stays at
        /// that moment or after the new duel starts, and a Confirm pressed then reaches nothing (no plan, no answer).
        /// </summary>
        private IEnumerator RLeaveMidForm(bool concede)
        {
            string how = concede ? "conceded mid-form" : "a new duel started mid-form";
            yield return RStage($"F8 {how}", RYourTop, RTheirTop, RFieldA());
            var c = _rctx;
            if (c == null) yield break;
            _view.Prompt.ClickChoice(c.Trigger);
            var until = Time.realtimeSinceStartup + 15;
            while (Time.realtimeSinceStartup < until && !_view.FormVisible) yield return null;
            bool wasUp = _view.FormVisible;
            var atLeave = new List<string>();
            if (concede)
            {
                ConcedeDuel();
                atLeave = RFormLeftovers(); // at that very moment
                yield return null;
            }
            List<string>? atNew = null;
            int stalePlans = -1, staleAnswers = -1;
            yield return RStage($"F8 after: {how}", RYourTop, RTheirTop, RFieldA(), afterNew: () =>
            {
                atNew = RFormLeftovers();
                int answers0 = _recording?.Responses.Count ?? 0;
                _view.DebugFormConfirm(); // a stale Confirm (the old form's, if anything of it were left)
                stalePlans = _human?.PlansCompleted ?? 0;
                staleAnswers = (_recording?.Responses.Count ?? 0) - answers0;
            });
            var later = RFormLeftovers();
            bool ok = wasUp && atLeave.Count == 0 && atNew != null && atNew.Count == 0 && later.Count == 0 && stalePlans == 0 && staleAnswers == 0;
            RRow("F8", ok, $"{how}: form up before {wasUp}; left of it {(concede ? $"at the concession [{string.Join(", ", atLeave)}], " : "")}"
                + $"as the new duel starts [{string.Join(", ", atNew ?? new List<string> { "(not reached)" })}], at its first prompt [{string.Join(", ", later)}]; "
                + $"a Confirm then: {stalePlans} plan(s), {staleAnswers} answer(s)");
        }

        private int _rFormAnswers, _rFormPromptsAfter;

        /// <summary>Runs <paramref name="act"/> once the form is drawn (after its tray's fan).</summary>
        private IEnumerator RWhenVisible(Action act)
        {
            var wait = Time.realtimeSinceStartup + 3;
            while (Time.realtimeSinceStartup < wait && !_view.FormVisible) yield return null;
            yield return null;
            act();
        }

        /// <summary>F4's form: its shots, then F13's look at it with a move pending (its cards carry "Summon or not").</summary>
        private IEnumerator RSomeThenTips()
        {
            yield return RFormShots("reveal-form-some");
            _view.DebugFormChip(_view.DebugFormColumns.First(x => x.Included).Entry);
            yield return null;
            yield return RMoveTips("Cyber Jar, two of three", 1);
            _view.FormCancelMove();
            yield return null;
        }

        /// <summary>The form as it stands at the three sizes (`name`-WxH.png), then 1280x720 again.</summary>
        private IEnumerator RFormShots(string name)
        {
            yield return RWhenVisible(() => { });
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                RShot($"{name}-{RNow}.png");
                yield return null;
            }
            yield return RSize(1280, 720);
        }

        private static IEnumerator RThen(IEnumerator first, Action then)
        {
            yield return first;
            then();
        }

        /// <summary>A shot of each seat's tray once it is fully fanned in and not under the form.</summary>
        private IEnumerator RTrayShots(RCtx c)
        {
            var taken = new bool[2];
            while (c.Sample && !(taken[0] && taken[1]))
            {
                for (int p = 0; p < 2; p++)
                {
                    var t = _view.DebugTray(p);
                    if (taken[p] || t == null || _view.FormVisible || t.Alpha < 0.99f) continue;
                    var still = t.Cards.Where(x => !x.Left).ToList();
                    if (still.Count < 3 || still.Any(x => x.Alpha < 0.99f)) continue;
                    taken[p] = true;
                    RShot($"reveal-tray-{(p == 0 ? "you" : "them")}-{Screen.width}x{Screen.height}.png");
                }
                yield return null;
            }
        }

        private static IEnumerator REmpty() { yield break; }

        /// <summary>F1 at the form's first prompt, then F2's changes and Confirm; counts the plan's answers and drawn prompts.</summary>
        private IEnumerator RFormF1F2(ChoiceSet set, Action<int> answersAt, Action<int> plansAt)
        {
            yield return null;
            var form = set.Form!;
            bool zoneTargets = _view.transform.GetComponentsInChildren<RectTransform>(false).Any(r => r.name == "ZoneTarget");
            var sw = _view.DebugFormColumns.Where(col => col.Entry >= 0).Select(col => col.Selected).ToList();
            var ghosts = _view.DebugFormGhosts.Where(g => g.name.StartsWith("Ghost") && !g.name.StartsWith("GhostBadge")).Select(g => int.Parse(g.name.Substring(5))).ToList();
            var badgeOrder = _view.DebugFormColumns.Where(col => col.Entry >= 0 && col.BadgeText.Length > 0).Select(col => form.Entries[col.Entry].Zone).ToList();
            var free = form.FreeZones.Take(form.Summon).ToList();
            bool ok = _view.FormShown && !zoneTargets && _view.Dialogs.Kind == "form" && sw.Count == 3 && sw.All(x => x == "Attack") && badgeOrder.SequenceEqual(free);
            RRow("F1", ok, $"form {(_view.FormShown ? "shown" : "missing")} at \"{set.Title}\"; dialog \"{_view.Dialogs.Kind}\"; zone highlights {(zoneTargets ? "drawn" : "none")}; switches [{string.Join(", ", sw)}]; "
                + $"zones by number [{string.Join(",", badgeOrder)}] (free [{string.Join(",", free)}]); ghosts on [{string.Join(",", ghosts.OrderBy(z => z))}]");
            if (!_view.FormShown) yield break;
            _view.DebugFormSetPosition(1, 0x8);   // Vorse Raider: Set
            _view.DebugFormChip(2);               // La Jinn: move...
            _view.DebugFormZone(4);               // ...to the rightmost zone
            yield return null;
            int answers0 = _recording?.Responses.Count ?? 0, plans0 = _human!.PlansCompleted;
            answersAt(answers0);
            plansAt(plans0);
            _rFormAnswers = -1;
            _rFormPromptsAfter = 0;
            _view.DebugFormConfirm();
            StartCoroutine(RCountPlan(answers0, plans0, set));
        }

        private IEnumerator RCountPlan(int answers0, int plans0, ChoiceSet confirmed)
        {
            var until = Time.realtimeSinceStartup + 20;
            while (Time.realtimeSinceStartup < until && _human != null && _human.PlansCompleted == plans0 && _human.PlansDropped == 0)
            {
                if (_human.Current != null && _human.Current != confirmed) _rFormPromptsAfter++; // a prompt drawn while the plan answers
                yield return null;
            }
            _rFormAnswers = (_recording?.Responses.Count ?? 0) - answers0;
        }

        /// <summary>F3: Cyber Jar with <paramref name="n"/> summonable monsters in your top 5.</summary>
        private IEnumerator RFormCount(int n, uint[] top)
        {
            yield return RStage($"F3 {n}", top, RTheirTop, RFieldA());
            var c = _rctx;
            if (c == null) yield break;
            c.Sample = true;
            StartCoroutine(RSampler(c));
            int forms = 0, yourPlace = 0, columns = -1, entries = -1;
            var notes = new List<string>();
            yield return RDrive(c, set =>
            {
                if (set.Prompt is PlacePrompt or PositionPrompt && c.Revealed && set.Form == null && !_human!.PlanActive) yourPlace++;
                if (set.Form == null || !_view.FormShown) return null;
                forms++;
                entries = set.Form.Entries.Count;
                columns = _view.DebugFormColumns.Count;
                return n == 5 ? RFormLayout(notes) : null;
            });
            c.Sample = false;
            bool trayShown = c.Frames.Any(f => f.you != null && f.you.Cards.Count == 5);
            bool ok = n == 0 ? trayShown && forms == 0 && yourPlace == 0
                : n == 1 ? forms == 1 && entries == 1 && columns == 5
                : forms == 1 && entries == 5 && notes.All(x => !x.Contains("problem"));
            RRow("F3", ok, $"{n} summonable: your tray {(trayShown ? "shown" : "never shown")}, forms {forms}, rows {entries}, columns {columns}, plain zone/position prompts {yourPlace}"
                + (notes.Count > 0 ? $"; {string.Join("; ", notes)}" : ""));
        }

        /// <summary>F3's five rows at the three sizes: every part inside the panel, the panel and wing inside the field and clear.</summary>
        private IEnumerator RFormLayout(List<string> notes)
        {
            var wait = Time.realtimeSinceStartup + 3;
            while (Time.realtimeSinceStartup < wait && !_view.FormVisible) yield return null;
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                var problems = new List<string>();
                var panel = BoardView.ScreenRect(_view.DebugFormPanel!);
                var wing = BoardView.ScreenRect(_view.DebugFormWing!);
                var field = _view.DebugFieldRect;
                if (!Inside(panel, field) || !Inside(wing, field)) problems.Add("panel or wing outside the field");
                // The skirt carries the panel to the field's bottom edge (nothing of the hand shows under the form), never past it.
                yield return null;
                var skirt = _view.DebugFormSkirt != null ? BoardView.ScreenRect(_view.DebugFormSkirt) : default;
                if (_view.DebugFormSkirt == null || !Inside(skirt, field) || Mathf.Abs(skirt.yMin - field.yMin) > 1.5f || Mathf.Abs(skirt.yMax - panel.yMin) > 1.5f)
                    problems.Add($"skirt {skirt} not from the panel to the field's edge");
                foreach (var col in _view.DebugFormColumns)
                    foreach (var part in new[] { col.Card, col.Badge, col.Switch, col.Chip, col.Name })
                        if (part != null && !Inside(BoardView.ScreenRect(part), panel)) problems.Add($"{part.name} of {RevealName(col.Code)} outside");
                foreach (var (what, rect) in _view.DebugTrayObstacles())
                    if (!what.StartsWith("hand0") && (Hits(panel, rect) || Hits(wing, rect))) problems.Add($"covers {what}");
                for (int z = 0; z < 5; z++) if (Hits(panel, _view.DebugMonsterZone(0, z))) problems.Add($"covers Monster Zone {z}");
                // Columns never touch: no two columns' cards, switches, chips or names overlap.
                var cols = _view.DebugFormColumns.ToList();
                for (int a = 0; a < cols.Count; a++)
                    for (int b = a + 1; b < cols.Count; b++)
                        foreach (var (pa, pb) in new[] { (cols[a].Card, cols[b].Card), (cols[a].Switch, cols[b].Switch), (cols[a].Chip, cols[b].Chip), (cols[a].Name, cols[b].Name) })
                            if (pa != null && pb != null && BoardView.ScreenRect(pa).Overlaps(BoardView.ScreenRect(pb))) problems.Add($"columns {a + 1} and {b + 1} overlap ({pa.name})");
                foreach (var col in _view.DebugFormColumns)
                {
                    var name = col.Name?.GetComponent<Text>();
                    if (name != null && name.fontSize < UiTheme.Floor) problems.Add($"name size {name.fontSize}");
                    foreach (var (seg, _) in col.Segments) if (seg.rect.width < 44 || seg.rect.height < 40) problems.Add($"segment {seg.rect.size}");
                }
                notes.Add($"{RAt}: panel {panel}, wing {wing}{(problems.Count > 0 ? $", problems: {string.Join("; ", problems.Distinct())}" : "")}");
                RShot($"reveal-form-5-{RNow}.png");
                yield return null; // (the shot is of this frame's end: the move starts after it)
                _view.DebugFormChip(0);
                yield return null;
                RShot($"reveal-form-select-{RNow}.png");
                yield return null;
                _view.FormCancelMove();
                yield return null;
            }
            yield return RSize(1280, 720);
            if (_view.FormShown) _view.DebugFormConfirm();
        }

        // ---- Part look: F10-F14 (fast; JAK-129, JAK-130) ----------------------------------------------------------------

        private const string RConfirmName = "Confirm";

        /// <summary>The top thing a pointer at <paramref name="at"/> (screen pixels) hits, or null.</summary>
        private static GameObject? RHit(Vector2 at)
        {
            var events = EventSystem.current;
            if (events == null) return null;
            LessonHits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = at }, LessonHits);
            return LessonHits.Count > 0 ? LessonHits[0].gameObject : null;
        }

        /// <summary>A left click at a screen point, on whatever a real one would land on: its name ("nothing": empty board).</summary>
        private static string RClick(Vector2 at)
        {
            var hit = RHit(at);
            if (hit == null) return "nothing";
            var data = new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left };
            var took = ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerClickHandler);
            return took != null ? took.name : $"{hit.name} (no click)";
        }

        private IEnumerator RLook()
        {
            // F10 and F14: Scapegoat from the hand. Its own zone (Spell & Trap) is a plain zone prompt; its four tokens are one form.
            var goats = new List<PlacedCard> { new PlacedCard(0, RScapegoat, Location.Hand, 0, Ygo.Engine.Position.FaceDownDefense), RUp(1, RBattleOx, 1) };
            yield return RStage("F10 Scapegoat", RYourTop, RTheirTop, goats, RScapegoat, fromHand: true);
            var c = _rctx;
            if (c != null)
            {
                bool banner = false, formSeen = false;
                int plain = 0, forms = 0, plans0 = _human!.PlansCompleted;
                var problems = new List<string>();
                yield return RDrive(c, set =>
                {
                    if (set.Form != null && _view.FormShown)
                    {
                        forms++;
                        formSeen = true;
                        return RTokenForm(set.Form, problems);
                    }
                    if (set.Prompt is not PlacePrompt || set.Form != null) return null;
                    if (!banner && !formSeen && set.Choices.All(ch => (ch.Card?.Location & 0x7f) == Location.SZone))
                    {
                        banner = true;
                        return RThen(RZoneBanner(set), () => { if (_human?.Current == set) RevealAnswerPlainly(set); });
                    }
                    plain++;
                    return null;
                });
                if (!banner) RRow("F14", false, "no plain zone prompt came for Scapegoat's own zone");
                string board = RBoard(0);
                var tokens = _duel!.QueryLocation(0, Location.MZone).Take(5).Select((x, i) => (x, i)).Where(t => t.x != null).ToList();
                bool placed = tokens.Select(t => t.i).SequenceEqual(new[] { 0, 1, 2, 4 }) && tokens.Select(t => t.x!.Code).OrderBy(x => x).SequenceEqual(new uint[] { 73915052, 73915053, 73915054, 73915055 })
                              && tokens.All(t => (t.x!.Position & 0xf) == Ygo.Engine.Position.FaceUpDefense);
                RRow("F10", forms == 1 && plain == 0 && problems.Count == 0 && placed && _human!.PlansCompleted == plans0 + 1,
                    $"Scapegoat: forms {forms}, plain zone prompts for the tokens {plain}, plans completed {_human!.PlansCompleted - plans0}; board {board} (want tokens on 0, 1, 2 and 4, in Defense)"
                    + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems.Distinct())}" : ""));
            }

            // F14 again with a long title: La Jinn's Normal Summon ("Choose a zone for La Jinn the Mystical Genie of the Lamp").
            var jinn = new List<PlacedCard> { new PlacedCard(0, RScapegoat, Location.Hand, 0, Ygo.Engine.Position.FaceDownDefense), new PlacedCard(0, RLaJinn, Location.Hand, 1, Ygo.Engine.Position.FaceDownDefense), RUp(1, RBattleOx, 1) };
            yield return RStage("F14 a long title", RYourTop, RTheirTop, jinn, RScapegoat, fromHand: true);
            if (_rctx != null)
            {
                int summon = _view.Prompt.Current!.Choices.FindIndex(ch => ch.Card?.Code == RLaJinn && ch.Label.StartsWith("Normal Summon"));
                if (summon >= 0) _view.Prompt.ClickChoice(summon);
                var until = Time.realtimeSinceStartup + 20;
                while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current is { Prompt: PlacePrompt } p && _human?.Current == p)) yield return null;
                if (_view.Prompt.Current is { Prompt: PlacePrompt } zones && zones.Title.EndsWith(RevealName(RLaJinn)))
                {
                    yield return RZoneBanner(zones, "reveal-zone-long");
                    if (_human?.Current == zones) RevealAnswerPlainly(zones);
                }
                else RRow("F14", false, $"no zone prompt for La Jinn's Normal Summon (choice {summon}, now \"{_view.Prompt.Current?.Title}\")");
            }

            // F11 to F13 on case A's form: a long name (La Jinn), a set ghost, every tooltip.
            yield return RStage("F11 case A", RYourTop, RTheirTop, RFieldA());
            c = _rctx;
            if (c != null)
            {
                bool seen = false;
                yield return RDrive(c, set =>
                {
                    if (seen || set.Form == null || !_view.FormShown) return null;
                    seen = true;
                    return RFormLooks("Cyber Jar", flip: 0x8, names: true);
                });
                if (!seen) foreach (var id in new[] { "F11", "F12", "F13" }) RRow(id, false, "no form in case A");
            }

            // F12 again on Soul Charge's: a face-up Defense ghost lies on its side, with a name and stats.
            var soul = new List<PlacedCard>
            {
                new PlacedCard(0, RSoulCharge, Location.Hand, 0, Ygo.Engine.Position.FaceDownDefense),
                new PlacedCard(0, RMysticalElf, Location.Grave, 0, Ygo.Engine.Position.FaceUpAttack), new PlacedCard(0, RDarkMagician, Location.Grave, 0, Ygo.Engine.Position.FaceUpAttack),
                new PlacedCard(0, RLaJinn, Location.Grave, 0, Ygo.Engine.Position.FaceUpAttack), RUp(1, RBattleOx, 1),
            };
            yield return RStage("F12 Soul Charge", RYourTop, RTheirTop, soul, RSoulCharge, fromHand: true);
            c = _rctx;
            if (c != null)
            {
                bool seen = false;
                yield return RDrive(c, set =>
                {
                    if (set.Prompt is SelectCardPrompt && set.Form == null && set.Mode == ChoiceMode.Multi)
                    {
                        for (int i = 0; i < set.Max && i < set.Choices.Count; i++) _view.Prompt.ClickChoice(i);
                        _view.Prompt.Confirm();
                        return REmpty();
                    }
                    if (seen || set.Form == null || !_view.FormShown) return null;
                    seen = true;
                    return RFormLooks("Soul Charge", flip: 0x4, names: false);
                });
                if (!seen) RRow("F12", false, "no form for Soul Charge");
            }
        }

        /// <summary>F14: the plain zone banner at the three sizes: as wide as its words need, whole, clear of the opponent's plate.</summary>
        private IEnumerator RZoneBanner(ChoiceSet set, string shot = "reveal-zone")
        {
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                var problems = new List<string>();
                string line = "no banner";
                if (_view.Dialogs.ZoneBanner is not RectTransform banner) problems.Add("no banner");
                else
                {
                    var rect = BoardView.ScreenRect(banner);
                    var plate = _view.DebugFrameRect(1);
                    var title = banner.GetComponentInChildren<Text>();
                    float scale = rect.width / banner.rect.width, words = title.cachedTextGenerator.GetPreferredWidth(title.text, title.GetGenerationSettings(Vector2.zero)) / title.pixelsPerUnit;
                    // The same words in layout units (scale 1), as the banner is laid out: hinting makes them a few units wider or narrower on screen.
                    var plain = title.GetGenerationSettings(Vector2.zero);
                    plain.scaleFactor = 1;
                    float laid = new TextGenerator().GetPreferredWidth(title.text, plain);
                    // The widest it ever gets (800, centred where it is now) stays clear too.
                    float widest = rect.center.x - 400 * scale;
                    if (Hits(rect, plate) || widest < plate.xMax) problems.Add($"over the opponent's plate {plate} (at its widest its left end is at {widest:0})");
                    if (banner.rect.width > Mathf.Max(240, laid + BoardWordsRoom)) problems.Add($"{banner.rect.width:0} wide for {laid:0} of words");
                    if (words > title.rectTransform.rect.width + 0.5f) problems.Add($"the words ({words:0}) don't fit on one line of {title.rectTransform.rect.width:0}");
                    if (title.cachedTextGenerator.lineCount != 1) problems.Add($"{title.cachedTextGenerator.lineCount} lines");
                    if (!Inside(rect, _view.DebugFieldRect)) problems.Add("outside the field");
                    line = $"\"{set.Title}\", {banner.rect.width:0} wide for {laid:0} of words ({words:0} on screen, at size {title.cachedTextGenerator.fontSizeUsedForBestFit / title.pixelsPerUnit:0.0}), {rect.xMin - plate.xMax:0} px right of the plate";
                }
                RRow("F14", problems.Count == 0, $"the zone banner at {RAt}: {line}{(problems.Count > 0 ? $"; problems: {string.Join("; ", problems)}" : "")}");
                RShot($"{shot}-{RNow}.png");
                yield return null;
            }
            yield return RSize(1280, 720);
        }

        /// <summary>The most a zone banner is wider than its words (its own padding and a rounding).</summary>
        private const float BoardWordsRoom = PromptDialogs.ZoneBannerPad + 4;

        /// <summary>F10's form: four columns that say Defense, sideways ghosts, the shots, one token moved, Confirm by a click.</summary>
        private IEnumerator RTokenForm(SummonForm form, List<string> problems)
        {
            yield return RWhenVisible(() => { });
            var cols = _view.DebugFormColumns.Where(x => x.Entry >= 0).ToList();
            if (cols.Count != 4 || _view.DebugFormColumns.Count != 4) problems.Add($"{cols.Count} columns of {_view.DebugFormColumns.Count} (want 4)");
            if (cols.Any(x => x.Selected != "Defense" || x.Segments.Count != 0)) problems.Add($"columns say [{string.Join(", ", cols.Select(x => x.Selected))}]");
            foreach (var col in cols)
            {
                var tip = col.Switch != null ? col.Switch.GetComponent<TipOnHover>() : null;
                if (tip == null || tip.Body != "This card's effect decides the position.") problems.Add($"column {col.Entry + 1}'s tooltip \"{tip?.Body}\"");
                else if (RHit(ScreenCentre(col.Switch!)) is not { } met || !met.transform.IsChildOf(col.Switch)) problems.Add($"column {col.Entry + 1}'s position word doesn't take the pointer: its tooltip never opens");
            }
            var ghosts = _view.DebugFormGhosts.Where(g => IsFormGhost(g.name) && g.GetComponent<CardView>() != null).ToList();
            if (ghosts.Count != 4) problems.Add($"{ghosts.Count} ghosts");
            foreach (var g in ghosts)
            {
                var r = BoardView.ScreenRect(g);
                if (r.width <= r.height) problems.Add($"{g.name} stands upright");
            }
            yield return RFormShots("reveal-form-tokens");
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                yield return RTips("reveal-tip-token", "Switch");
            }
            yield return RSize(1280, 720);
            _view.DebugFormChip(3);
            yield return null;
            yield return RMoveTips("Scapegoat", 4);
            _view.DebugFormZone(4);
            yield return null;
            if (!form.Entries.Select(e => e.Zone).SequenceEqual(new[] { 0, 1, 2, 4 })) problems.Add($"zones after the move [{string.Join(",", form.Entries.Select(e => e.Zone))}]");
            var took = RClick(ScreenCentre(_view.DebugFormConfirmButton!));
            if (took != RConfirmName) problems.Add($"the click on Confirm landed on {took}");
            if (_view.FormShown) _view.DebugFormConfirm();
        }

        /// <summary>F11 (names), F13 (tooltips) and F12 (Swap) on the form that shows, at the three sizes; then confirms it.</summary>
        private IEnumerator RFormLooks(string what, uint flip, bool names)
        {
            yield return RWhenVisible(() => { });
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                if (names) RNames();
                if (names) yield return RTips("reveal-tip", "Chip");
                // One ghost on its side, one upright; the first is being moved, so the others say Swap.
                _view.DebugFormSetPosition(1, flip);
                _view.DebugFormChip(0);
                yield return null;
                RSwaps(what);
                if (names) yield return RMoveTips(what, 4);
                RShot($"reveal-swap-{(flip == 0x8 ? "set" : "defense")}-{RNow}.png");
                yield return null;
                _view.FormCancelMove();
                _view.DebugFormSetPosition(1, 0x1);
                yield return null;
            }
            yield return RSize(1280, 720);
            if (_view.FormShown) _view.DebugFormConfirm();
        }

        private void RNames()
        {
            var problems = new List<string>();
            var said = new List<string>();
            int cut = 0;
            var texts = _view.DebugFormColumns.Where(x => x.Name != null).Select(x => (x.Name!.GetComponent<Text>(), RevealName(x.Code))).ToList();
            foreach (var (t, full) in texts)
            {
                var gen = t.cachedTextGenerator; // (as drawn)
                string whole = t.text.Replace("-\n", "").Replace("\n", " ");
                bool dots = t.text.EndsWith("…");
                if (dots) cut++;
                said.Add($"\"{t.text.Replace("\n", "/")}\"");
                if (gen.characterCountVisible < t.text.Length) problems.Add($"\"{full}\": only {gen.characterCountVisible} of {t.text.Length} letters drawn, no \"…\"");
                if (gen.lineCount > 2) problems.Add($"\"{full}\": {gen.lineCount} lines");
                if (!dots && whole != full || dots && !full.StartsWith(whole.TrimEnd('…'))) problems.Add($"\"{full}\" reads \"{whole}\"");
                if (t.fontSize < UiTheme.Floor) problems.Add($"\"{full}\" at {t.fontSize}");
                if (gen.rectExtents.width <= 0) problems.Add($"\"{full}\" not drawn");
            }
            if (cut == 0) problems.Add("no name here is long enough to be cut: the row proves nothing");
            RRow("F11", problems.Count == 0, $"names at {RAt}: {string.Join(", ", said)} (two lines at most, {cut} cut with \"…\", {UiTheme.Floor} or larger)"
                + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems)}" : ""));
        }

        /// <summary>F13: each of the form's tooltips, opened by the pointer: on screen, off the panel's switches and chips and off Confirm.</summary>
        private IEnumerator RTips(string shot, string shotOn)
        {
            var problems = new List<string>();
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            int shown = 0;
            bool taken = false;
            var tips = _view.DebugFormRoot!.GetComponentsInChildren<TipOnHover>().ToList();
            foreach (var tip in tips)
            {
                var own = (RectTransform)tip.transform;
                var data = new PointerEventData(EventSystem.current) { position = ScreenCentre(own) };
                // Only what a real pointer there would meet can open it.
                var met = RHit(data.position);
                if (met == null || !met.transform.IsChildOf(own)) { problems.Add($"{own.name}: a pointer on it meets {(met != null ? met.name : "nothing")}, so its tooltip never opens"); continue; }
                ExecuteEvents.Execute(tip.gameObject, data, ExecuteEvents.pointerEnterHandler);
                yield return null;
                var r = TermTooltip.DebugRect;
                if (r.width <= 0) { problems.Add($"{own.name}: no tooltip"); continue; }
                shown++;
                if (!Inside(r, screen)) problems.Add($"{own.name}'s tooltip {r} leaves the screen");
                foreach (var col in _view.DebugFormColumns)
                    foreach (var part in new[] { col.Switch, col.Chip })
                        if (part != null && part != own && !own.IsChildOf(part) && Hits(r, BoardView.ScreenRect(part))) problems.Add($"{own.name}'s covers {RevealName(col.Code)}'s {part.name}");
                if (own != _view.DebugFormConfirmButton && Hits(r, BoardView.ScreenRect(_view.DebugFormConfirmButton!))) problems.Add($"{own.name}'s covers Confirm");
                if (!taken && own.name == shotOn)
                {
                    taken = true;
                    RShot($"{shot}-{RNow}.png");
                    yield return null;
                }
                ExecuteEvents.Execute(tip.gameObject, data, ExecuteEvents.pointerExitHandler);
            }
            RRow("F13", problems.Count == 0 && shown >= 8 && taken, $"tooltips at {RAt}: {shown} of {tips.Count} met by the pointer and opened ({string.Join(", ", tips.GroupBy(t => t.Title).Select(g => $"{g.Count()} {g.Key}"))}), none over a switch, a chip or Confirm"
                + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems.Distinct().Take(6))}" : ""));
        }

        /// <summary>
        /// F13, a move pending: a real pointer on any part of the form that has a tip at rest (switches, a token's position word,
        /// chips, expected tags, a selection's cards, Confirm) opens none, so nothing lies over the zones to choose from.
        /// </summary>
        private IEnumerator RMoveTips(string what, int least)
        {
            var problems = new List<string>();
            var targets = _view.DebugFormGhosts.Where(g => g.name.StartsWith("MoveHere") || g.name.StartsWith("SwapTag")).ToList();
            var parts = new List<(string kind, RectTransform rt)>();
            foreach (var col in _view.DebugFormColumns.Where(x => x.Entry >= 0))
            {
                if (_view.FormShownFor!.IsSelection) parts.Add(("card", col.Card));
                if (col.Segments.Count > 0) parts.AddRange(col.Segments.Select(sg => ("switch", sg.seg)));
                else if (col.Switch != null) parts.Add(("position word", col.Switch));
                if (col.Chip != null) parts.Add(("chip", col.Chip));
            }
            parts.AddRange(_view.DebugFormRoot!.GetComponentsInChildren<RectTransform>().Where(r => r.name == "TagExpected").Select(r => ("expected tag", r)));
            parts.Add(("Confirm", _view.DebugFormConfirmButton!));
            foreach (var (kind, rt) in parts)
            {
                // As a pointer enters: what it meets, and everything that is part of, up to the form.
                var data = new PointerEventData(EventSystem.current) { position = ScreenCentre(rt) };
                var met = RHit(data.position);
                if (met == null || !met.transform.IsChildOf(rt)) { problems.Add($"a pointer on a {kind} meets {(met != null ? met.name : "nothing")}"); continue; }
                var chain = new List<GameObject>();
                for (var t = met.transform; t != null && t != _view.DebugFormRoot; t = t.parent) chain.Add(t.gameObject);
                foreach (var go in chain) ExecuteEvents.Execute(go, data, ExecuteEvents.pointerEnterHandler);
                yield return null;
                var r = TermTooltip.DebugRect;
                if (r.width > 0)
                {
                    var over = targets.Where(t => Hits(r, BoardView.ScreenRect(t))).Select(t => t.name).ToList();
                    problems.Add($"a {kind}'s tooltip opens{(over.Count > 0 ? $" over {string.Join(", ", over)}" : "")}");
                }
                foreach (var go in chain) if (go != null) ExecuteEvents.Execute(go, data, ExecuteEvents.pointerExitHandler);
            }
            RRow("F13", problems.Count == 0 && targets.Count >= least, $"{what} at {RAt}, a move pending: a pointer on {string.Join(", ", parts.GroupBy(p => p.kind).Select(g => $"{g.Count()} {g.Key}"))} opens no tooltip; {targets.Count} zones to choose from in the clear"
                + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems.Distinct())}" : ""));
        }

        /// <summary>F12: "Swap" on each ghost that isn't being moved: on the card, off its name and off its ATK/DEF line.</summary>
        private void RSwaps(string what)
        {
            var problems = new List<string>();
            var said = new List<string>();
            var ghosts = _view.DebugFormGhosts.ToList();
            var corners = new Vector3[4];
            foreach (var tag in ghosts.Where(g => g.name.StartsWith("SwapTag")))
            {
                var ghost = ghosts.FirstOrDefault(g => g.name == "Ghost" + tag.name.Substring(7));
                if (ghost == null) { problems.Add($"{tag.name} without its ghost"); continue; }
                var r = BoardView.ScreenRect(tag);
                var card = BoardView.ScreenRect(ghost);
                if (!Inside(r, card)) problems.Add($"{tag.name} {r} leaves its card {card}");
                var parts = new List<(string, Rect)>();
                // The name's place on the plain face (its texture has no object of its own), as a rect on screen.
                if (ghost.Find("Face/Art") is RectTransform art)
                {
                    var n = PlainCards.DebugNameRect(CardLayout.Compact, CardFit.Normal, FaceVariant.Compact);
                    Vector2 At(float x, float y) => RectTransformUtility.WorldToScreenPoint(null, art.TransformPoint(new Vector3(Mathf.Lerp(art.rect.xMin, art.rect.xMax, x), Mathf.Lerp(art.rect.yMin, art.rect.yMax, y))));
                    Vector2 a = At(n.x, n.y), b = At(n.z, n.w);
                    parts.Add(("name", Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y))));
                }
                foreach (var (path, word) in new[] { ("Face/Stats", "ATK/DEF line"), ("Face/Peek", "name"), ("SetLabel", "label"), ("StatPlate", "stat plate") })
                    if (ghost.Find(path) is RectTransform part) parts.Add((word, BoardView.ScreenRect(part)));
                foreach (var (word, rect) in parts) if (Hits(r, rect)) problems.Add($"{tag.name} covers its ghost's {word}");
                var text = tag.GetComponentInChildren<Text>();
                if (text.text != "Swap" || text.fontSize < UiTheme.Floor) problems.Add($"{tag.name} reads \"{text.text}\" at {text.fontSize}");
                said.Add($"{(card.width > card.height ? "sideways" : "upright")} (clear of {string.Join(", ", parts.Select(p => p.Item1))})");
            }
            RRow("F12", problems.Count == 0 && said.Count >= 2, $"{what} at {RAt}, a move pending: Swap on {said.Count} ghosts: {string.Join("; ", said)}"
                + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems)}" : ""));
        }

        // ---- Part use: F15-F19, T6 (what nobody had tried; JAK-130) -------------------------------------------------------

        private int RAnswers => _recording?.Responses.Count ?? 0;

        private IEnumerator RUse()
        {
            yield return RFormStage("F15 resize", RResizeMidMove);
            yield return RFormStage("F16 two Confirms", RConfirmTwice);
            yield return RFormStage("F17 the fan", RClicksInFan, NormalSpeed, whenDrawn: false);
            yield return RFormStage("F18 the menu", RMenuMidForm);
            yield return RFormStage("F19 Settings", RSettingsOverForm);
            yield return RBigTray();
        }

        /// <summary>Case A up to its form (drawn, or with <paramref name="whenDrawn"/> off the moment it exists), then <paramref name="body"/>.</summary>
        private IEnumerator RFormStage(string what, Func<ChoiceSet, IEnumerator> body, int? speed = null, bool whenDrawn = true)
        {
            string id = what.Substring(0, 3);
            yield return RStage(what, RYourTop, RTheirTop, RFieldA());
            var c = _rctx;
            if (c == null) yield break;
            if (speed is int s) { speedIndex = s; UpdateControls(); }
            _view.Prompt.ClickChoice(c.Trigger);
            var until = Time.realtimeSinceStartup + 20;
            while (Time.realtimeSinceStartup < until && !(whenDrawn ? _view.FormVisible : _view.FormShown)) yield return null;
            var set = _view.Prompt.Current;
            if (!_view.FormShown || set?.Form == null) { RRow(id, false, $"{what}: no form came"); yield break; }
            yield return null;
            yield return body(set);
            speedIndex = Speeds.Length - 1;
            UpdateControls();
        }

        private IEnumerator RToIdle(float seconds = 30)
        {
            var until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current?.Prompt is IdlePrompt)) yield return null;
        }

        /// <summary>F15: the window resized with a monster's move pending: still pending, everything on its zone; then the move ends as clicked.</summary>
        private IEnumerator RResizeMidMove(ChoiceSet set)
        {
            var form = set.Form!;
            var problems = new List<string>();
            RClick(ScreenCentre(_view.DebugFormColumns.First(x => x.Entry == 2).Chip!));
            yield return null;
            if (_view.FormMoving != 2) problems.Add("the click on the third chip started no move");
            var sizes = new List<string>();
            foreach (var (w, h) in new[] { (1920, 1080), (1280, 800), (1280, 720) })
            {
                yield return RSize(w, h);
                sizes.Add(RAt);
                yield return null;
                if (_view.FormMoving != 2 || !_view.FormLive) problems.Add($"{RAt}: the move is gone (moving {_view.FormMoving}, form live {_view.FormLive})");
                var field = _view.DebugFieldRect;
                foreach (var part in new[] { _view.DebugFormPanel, _view.DebugFormWing, _view.DebugFormSkirt })
                    if (part == null || !Inside(BoardView.ScreenRect(part), field)) problems.Add($"{RAt}: {part?.name ?? "a part"} outside the field");
                if (_view.DebugFormSkirt != null && Mathf.Abs(BoardView.ScreenRect(_view.DebugFormSkirt).yMin - field.yMin) > 1.5f) problems.Add($"{RAt}: the skirt stops short of the field's edge");
                foreach (var g in _view.DebugFormGhosts)
                {
                    int zone = g.name.StartsWith("MoveHere") ? g.name[8] - '0' : g.GetComponent<CardView>() != null ? g.name[5] - '0' : -1;
                    if (zone < 0) continue;
                    if (Vector2.Distance(BoardView.ScreenRect(g).center, _view.DebugMonsterZone(0, zone).center) > 1) problems.Add($"{RAt}: {g.name} is off its zone");
                }
            }
            var slot = _view.DebugFormGhosts.FirstOrDefault(g => g.name == "MoveHere4");
            string took = slot != null ? RClick(ScreenCentre(slot)) : "no slot";
            yield return null;
            if (form.Entries[2].Zone != 4 || _view.FormMoving >= 0) problems.Add($"a click on zone 5's \"Move here\" ({took}) left the monster on zone {form.Entries[2].Zone + 1}");
            int plans0 = _human!.PlansCompleted;
            RClick(ScreenCentre(_view.DebugFormConfirmButton!));
            yield return RToIdle();
            string board = RBoard(0);
            if (_human.PlansCompleted != plans0 + 1 || !board.Contains("4:La Jinn")) problems.Add($"after Confirm: plans {_human.PlansCompleted - plans0}, board {board}");
            RRow("F15", problems.Count == 0, $"the window resized with a move pending ({string.Join(", ", sizes)}): the move, the ghosts and the \"Move here\" slots stay right, and the monster goes to the zone clicked"
                + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems)}" : ""));
        }

        /// <summary>F16: Confirm clicked twice in one frame, and again the next: one plan, its six answers and no more.</summary>
        private IEnumerator RConfirmTwice(ChoiceSet set)
        {
            int raised = 0, plans0 = _human!.PlansCompleted, dropped0 = _human.PlansDropped, answers0 = RAnswers;
            Action<ChoiceSet, SummonPlan> count = (_, __) => raised++;
            _view.FormConfirmed += count;
            var button = _view.DebugFormConfirmButton!;
            var at = ScreenCentre(button);
            string first = RClick(at);
            // The second click of a double-click: on the button itself (going, but still there this frame) and on what is under it now.
            if (button != null) ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { position = at }, ExecuteEvents.pointerClickHandler);
            string second = RClick(at);
            _view.DebugFormConfirm();
            yield return null;
            string third = RClick(at);
            var until = Time.realtimeSinceStartup + 20;
            while (Time.realtimeSinceStartup < until && _human.PlansCompleted == plans0 && _human.PlansDropped == dropped0) yield return null;
            int answers = RAnswers - answers0;
            yield return RToIdle();
            _view.FormConfirmed -= count;
            RRow("F16", first == RConfirmName && raised == 1 && _human.PlansCompleted == plans0 + 1 && _human.PlansDropped == dropped0 && answers == 6 && RFormLeftovers().Count == 0,
                $"Confirm clicked twice at once and again a frame later (landed on {first}, {second}, {third}): {raised} plan handed over, {_human.PlansCompleted - plans0} completed, "
                + $"{_human.PlansDropped - dropped0} dropped, {answers} answers (want 6)");
        }

        /// <summary>F17: during the fan (the form not drawn yet) clicks where its buttons and zones will be do nothing; then it opens as ever.</summary>
        private IEnumerator RClicksInFan(ChoiceSet set)
        {
            bool inFan = !_view.FormVisible;
            int answers0 = RAnswers, plans0 = _human!.PlansCompleted;
            var form = set.Form!;
            string before = string.Join(" ", form.Entries.Select(e => $"{e.Zone}/{e.Position}"));
            var points = new List<Vector2> { ScreenCentre(_view.DebugFormConfirmButton!) };
            foreach (var col in _view.DebugFormColumns.Where(x => x.Entry >= 0))
            {
                points.Add(ScreenCentre(col.Chip!));
                points.Add(ScreenCentre(col.Card));
                points.AddRange(col.Segments.Select(sg => ScreenCentre(sg.seg)));
            }
            for (int z = 0; z < 5; z++) points.Add(_view.DebugMonsterZone(0, z).center);
            var landed = new List<string>();
            bool stillFan = true;
            foreach (var p in points)
            {
                stillFan &= !_view.FormVisible;
                landed.Add(RClick(p));
            }
            yield return null;
            stillFan &= !_view.FormVisible;
            string after = string.Join(" ", form.Entries.Select(e => $"{e.Zone}/{e.Position}"));
            bool nothing = RAnswers == answers0 && _human.PlansCompleted == plans0 && before == after && _view.FormMoving < 0 && _human.Current == set && _view.FormShown;
            bool menuInFan = _view.ActionMenuOpen; // (a hand card's Details and Cancel: a card is still there to read)
            RShot("reveal-fan-1280x720.png");
            yield return RWhenVisible(() => { });
            yield return null;
            bool opened = _view.FormLive, menuGone = !_view.ActionMenuOpen;
            RShot("reveal-fan-after-1280x720.png");
            yield return null;
            string confirmed = RClick(ScreenCentre(_view.DebugFormConfirmButton!));
            yield return RToIdle(10);
            RRow("F17", inFan && stillFan && nothing && menuInFan && opened && menuGone && confirmed == RConfirmName && _human.PlansCompleted == plans0 + 1,
                $"{points.Count} clicks during the fan (form not drawn: {inFan}, still {stillFan}) on Confirm, the chips, cards, switches and zones landed on [{string.Join(", ", landed.Distinct())}]: "
                + $"nothing answered or changed {nothing}, a hand card's menu opened {menuInFan}; then the form opens {opened}, the menu gone {menuGone}, and one click on Confirm (landed on {confirmed}) completes {_human.PlansCompleted - plans0} plan");
        }

        /// <summary>F18: the menu over the form: Back to duel finds it as it was; Free Duel and a new duel find nothing of it.</summary>
        private IEnumerator RMenuMidForm(ChoiceSet set)
        {
            _view.DebugFormSetPosition(1, 0x8);
            yield return null;
            RClick(_view.DebugMenuButtonOnScreen);
            yield return null;
            yield return null;
            bool open = _menu.IsOpen;
            // A click where Confirm is: the menu's, not the form's.
            int answers0 = RAnswers;
            var over = RHit(ScreenCentre(_view.DebugFormConfirmButton!));
            bool covered = over != null && !over.transform.IsChildOf(_view.DebugFormRoot!);
            ResumeFromMenu();
            yield return null;
            yield return null;
            bool back = !_menu.IsOpen && _view.FormLive && _view.DebugFormColumns.First(x => x.Entry == 1).Selected == "Set" && _human!.Current == set && RAnswers == answers0;
            RClick(_view.DebugMenuButtonOnScreen);
            yield return null;
            var free = _menu.IsOpen ? _menu.DebugGeometry().items.Where(i => i.choice == MainMenu.Choice.FreeDuel).Select(i => i.titleText).FirstOrDefault() : null;
            string clicked = free != null ? RClick(ScreenCentre(free.rectTransform)) : "no Free Duel";
            yield return null;
            yield return null;
            bool left = !_menu.IsOpen && _scenes.IsOpen;
            _scenes.Close(); // (its Duel! closes it with the coin toss, then starts the new duel, as RStage does here)
            List<string>? atNew = null;
            int stalePlans = -1, staleAnswers = -1;
            yield return RStage("F18 after", RYourTop, RTheirTop, RFieldA(), afterNew: () =>
            {
                atNew = RFormLeftovers();
                int a0 = RAnswers;
                _view.DebugFormConfirm();
                stalePlans = _human?.PlansCompleted ?? 0;
                staleAnswers = RAnswers - a0;
            });
            var later = RFormLeftovers();
            bool trays = _view.DebugTray(0) != null || _view.DebugTray(1) != null || _human!.PlanActive;
            RRow("F18", open && covered && back && left && atNew != null && atNew.Count == 0 && later.Count == 0 && !trays && stalePlans == 0 && staleAnswers == 0,
                $"the menu over the form (open {open}, the form out of reach {covered}); back to the duel (as a campaign duel's menu goes back): the form as it was {back}; Free Duel clicked ({clicked}, its screen in the menu's place {left}), then a new duel: "
                + $"left of the form as it starts [{string.Join(", ", atNew ?? new List<string> { "(not reached)" })}], at its first prompt [{string.Join(", ", later)}], a tray or a plan left over {trays}; a Confirm then: {stalePlans} plan(s), {staleAnswers} answer(s)");
        }

        /// <summary>F19: Settings opened over the form (the gear's own path) and closed: the form as it was, usable, nothing answered.</summary>
        private IEnumerator RSettingsOverForm(ChoiceSet set)
        {
            _view.DebugFormSetPosition(1, 0x8);
            _view.DebugFormChip(2);
            yield return null;
            int answers0 = RAnswers, plans0 = _human!.PlansCompleted;
            var confirm = ScreenCentre(_view.DebugFormConfirmButton!);
            _view.DebugOpenSettings();
            yield return null;
            yield return null;
            bool open = _settings.IsOpen, paused = _paused;
            var hit = RHit(confirm);
            bool covered = hit != null && !hit.transform.IsChildOf(_view.DebugFormRoot!);
            RShot("reveal-settings-over-form-1280x720.png");
            yield return null;
            _settings.Back();
            yield return null;
            yield return null;
            bool kept = _view.FormLive && _view.FormMoving == 2 && _view.DebugFormColumns.First(x => x.Entry == 1).Selected == "Set" && _view.Dialogs.Kind == "form" && RAnswers == answers0 && _human.Current == set;
            _view.FormCancelMove();
            yield return null;
            string confirmed = RClick(ScreenCentre(_view.DebugFormConfirmButton!));
            yield return RToIdle();
            RRow("F19", open && paused && covered && kept && _human.PlansCompleted == plans0 + 1 && RBoard(0).Contains("1:Vorse Raider/0x8"),
                $"Settings over the form (open {open}, the duel paused {paused}, Confirm out of reach {covered}, under {(hit != null ? hit.name : "nothing")}); closed: the form, its switch and the pending move as they were {kept}; a click on Confirm (landed on {confirmed}) then completes {_human.PlansCompleted - plans0} plan, board {RBoard(0)}");
        }

        /// <summary>
        /// T6: a 20-card tray (no card reveals that many through message 30 in this duel: the message is made here, from your real
        /// Deck's top 20, and given to the tracker and the board as a real one is): every card a pointer can reach, on its own strip.
        /// As in a real reveal nothing is being asked: Cyber Jar's flip is clicked and the duel held right there (at your own
        /// decision the hand cards you can play stand higher, and no reveal comes then).
        /// </summary>
        private IEnumerator RBigTray()
        {
            yield return RStage("T6 twenty", RYourTop, RTheirTop, RFieldA());
            if (_rctx == null) yield break;
            _view.Prompt.ClickChoice(_rctx.Trigger);
            _paused = true;
            UpdateControls();
            for (int i = 0; i < 5; i++) yield return null;
            bool asked = _view.Prompt.Current != null;
            var deck = _duel!.QueryLocation(0, Location.Deck);
            const int N = 20;
            var bytes = new List<byte> { Msg.ConfirmDecktop, 0 };
            bytes.AddRange(BitConverter.GetBytes((uint)N));
            for (int i = 0; i < N; i++)
            {
                int seq = deck.Count - 1 - i;
                bytes.AddRange(BitConverter.GetBytes(deck[seq]?.Code ?? 0));
                bytes.Add(0);
                bytes.Add((byte)Location.Deck);
                bytes.AddRange(BitConverter.GetBytes((uint)seq));
            }
            var message = bytes.ToArray();
            _view.Reveals!.Observe(message);
            _view.TrayOpen(Ygo.Engine.Presentation.DuelEvent.Parse(message)!, 0, 1);
            var until = Time.realtimeSinceStartup + 6;
            while (Time.realtimeSinceStartup < until && !(_view.DebugTray(0) is { } t0 && t0.Cards.Count == N && Time.unscaledTime > t0.LastSettle)) yield return null;
            foreach (var (w, h) in RSizes)
            {
                yield return RSize(w, h);
                var t = _view.DebugTray(0);
                var problems = new List<string>();
                float least = float.MaxValue;
                int reached = 0;
                if (t == null || t.Cards.Count != N) problems.Add($"the tray shows {t?.Cards.Count ?? 0} cards");
                else
                {
                    if (!Inside(t.Panel, _view.DebugFieldRect)) problems.Add("outside the field");
                    foreach (var (what, rect) in _view.DebugTrayObstacles()) if (Hits(t.Panel, rect)) problems.Add($"covers {what}");
                    for (int i = 0; i < N; i++)
                    {
                        // Each card lies over the one before: what shows of it is the strip up to the next card's left edge.
                        var r = t.Cards[i].Screen;
                        float right = i + 1 < N ? Mathf.Min(r.xMax, t.Cards[i + 1].Screen.xMin) : r.xMax;
                        least = Mathf.Min(least, right - r.xMin);
                        var hit = RHit(new Vector2((r.xMin + right) / 2, r.center.y));
                        var view = hit != null ? hit.GetComponentInParent<CardView>() : null;
                        if (view != null && view.name == $"TrayCard{i}") reached++; else problems.Add($"card {i + 1} is under {(hit != null ? hit.name : "nothing")}");
                    }
                }
                if (asked) problems.Add("a decision was open");
                RRow("T6", problems.Count == 0 && reached == N, $"a tray of {N} at {RAt}: {reached} of {N} cards reached by the pointer, the narrowest strip {least:0.0} px"
                    + (problems.Count > 0 ? $"; problems: {string.Join("; ", problems.Take(5))}" : ""));
                RShot($"reveal-tray-20-{RNow}.png");
                yield return null;
            }
            _view.Reveals!.Reset();
            _view.ClearTrays();
            _paused = false;
            UpdateControls();
            yield return RSize(1280, 720);
        }

        // ---- Part pace: C1-C2 (Normal speed, then Reduced motion) ---------------------------------------------------------

        private IEnumerator RPace()
        {
            string normalBoard = "", calmBoard = "";
            for (int run = 0; run < 2; run++)
            {
                bool calm = run == 1;
                FxSettings.ReducedMotionOverride = calm;
                yield return RStage(calm ? "C Reduced motion" : "C Normal", RYourTop, RTheirTop, RFieldA());
                var c = _rctx;
                if (c == null) { FxSettings.ReducedMotionOverride = false; yield break; }
                speedIndex = NormalSpeed;
                UpdateControls();
                c.Sample = true;
                StartCoroutine(RSampler(c));
                if (!calm) StartCoroutine(RTrayShots(c));
                int riffles0 = _view.Fx.Riffles;
                yield return RDrive(c, set =>
                {
                    if (set.Form == null || !_view.FormShown) return null;
                    _view.DebugFormSetPosition(0, 0x8); // two set: their shuffle (message 36)
                    _view.DebugFormSetPosition(1, 0x8);
                    return null; // RDrive confirms
                });
                var until = Time.realtimeSinceStartup + 4;
                while (Time.realtimeSinceStartup < until && (_view.DebugTray(0) != null || _view.DebugTray(1) != null)) yield return null;
                c.Sample = false;
                var frames = c.Frames;
                if (!calm)
                {
                    normalBoard = RBoard(0);
                    var last = frames.Select(f => f.you).LastOrDefault(t => t != null && t.Cards.All(x => x.Left));
                    var landings = last?.Cards.Where(x => x.Tag is "Summoned" or "Set").Select(x => x.LeaveAt).OrderBy(x => x).ToList() ?? new List<float>();
                    var gaps = landings.Zip(landings.Skip(1), (a, b) => b - a).ToList();
                    bool hand = last != null && last.Cards.Count(x => x.Tag == "To hand") == 2;
                    bool riffleSeen = frames.Any(f => f.riffle);
                    float riffleFor = riffleSeen ? frames.Where(f => f.riffle).Max(f => f.t) - frames.Where(f => f.riffle).Min(f => f.t) : 0;
                    bool line = c.Lines.Any(l => l.Contains("Face-down monsters are shuffled"));
                    RRow("C1", landings.Count == 3 && gaps.All(g => g >= 0.40f) && hand && c.Msg36 > 0 && riffleSeen && _view.Fx.Riffles > riffles0 && line,
                        $"your summons leave {string.Join(", ", gaps.Select(g => $"{g:0.00} s"))} apart (at least 0.40, designed 0.75); hand cards traced {hand}; message 36 x{c.Msg36}; "
                        + $"riffle {(riffleSeen ? $"shown {riffleFor:0.00} s" : "not shown")}; log line {line}");
                    // C2: their summons leave their tray one at a time; the add line names their two cards.
                    int prev = -1, jumps = 0;
                    foreach (var f in frames)
                    {
                        if (f.them == null) continue;
                        int there = f.them.Cards.Count(x => !x.Left);
                        if (prev >= 0 && prev - there > 1) jumps++;
                        prev = there;
                    }
                    var add = c.Lines.FirstOrDefault(l => l.Contains(" adds ") && l.Contains(RevealName(RRitual)) && l.Contains(RevealName(RDarkMagician))) ?? "";
                    RRow("C2", jumps == 0 && prev == 0 && add.Length > 0, $"their tray emptied one card at a time ({jumps} double step(s), {prev} left); add line \"{add.Trim()}\"");
                }
                else
                {
                    calmBoard = RBoard(0);
                    float worst = 0;
                    var firstRect = new Dictionary<int, Rect>();
                    foreach (var f in frames)
                    {
                        if (f.you == null) continue;
                        foreach (var x in f.you.Cards)
                        {
                            if (x.Left) continue;
                            if (!firstRect.TryGetValue(x.Index, out var r0)) { firstRect[x.Index] = x.Screen; continue; }
                            worst = Mathf.Max(worst, Vector2.Distance(r0.center, x.Screen.center), Mathf.Abs(r0.width - x.Screen.width));
                        }
                    }
                    bool riffle = frames.Any(f => f.riffle);
                    RRow("C1", worst <= 0.5f && !riffle && calmBoard == normalBoard,
                        $"Reduced motion: tray cards moved at most {worst:0.0} px before leaving; riffle {(riffle ? "shown" : "none")}; end board {calmBoard} {(calmBoard == normalBoard ? "same as" : "differs from")} Normal's");
                }
            }
            FxSettings.ReducedMotionOverride = false;
        }
    }
}

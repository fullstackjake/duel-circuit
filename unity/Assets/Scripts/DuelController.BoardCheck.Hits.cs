using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s rows for the hit effects (JAK-98, docs/dev/HIT-EFFECTS-SPEC-2026-12-25.md, section 6), after the FB
    /// rows, on staged boards of their own (the check's duel paused; HE-2b alone plays a duel of two bots and puts the check's
    /// duel back after): HE-1 the hit-stop, HE-2 the number lands with the strike, HE-3 the number's size and place, HE-4 the
    /// flash alphas, HE-5 the flash limiter, HE-6 the shakes, HE-7 the final blow's hold, HE-8 the slowed last lunge, HE-9
    /// Reduced motion, HE-10 the FINAL BLOW banner clear of the plates (JAK-187), the Banished piles, the turn ring and the
    /// developer layout's piles (JAK-192), HE-11 Tempo, HE-12 the sound hooks and the
    /// results' wait, HE-13 the LP roll at contact, HE-14 the shots. Every expected value comes from this file's own copy of
    /// the spec's tables (section 3), never from HitTiming. They put back the window, the layout, Reduced motion, Board
    /// display's override, the tempo, the LP roll time, the hidden seat, plain faces, the flash limiter and
    /// `BoardView.DebugRollAtRender` on every exit path. Each `-boardmutant` below breaks the rows named with it.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>The hit effects' `-boardmutant` names and the rows each must fail (section 6.2).</summary>
        private static readonly (string name, string rows)[] BoardHitMutantNames =
        {
            ("henostop", "HE-1"), ("helatenumber", "HE-2a, HE-2b"), ("hestrikewait", "HE-2b"), ("helane", "HE-3, S1-2f"), ("hesmallnumber", "HE-3"),
            ("heflashfixed", "HE-4"), ("henolimit", "HE-5"), ("heoldshake", "HE-6"), ("hefixedblow", "HE-7"), ("henoslowmo", "HE-8"),
            ("hecalmflash", "HE-9a"), ("henocolour", "HE-9b"), ("hebannerover", "HE-10"), ("hestoptempo", "HE-11"), ("henohooks", "HE-12"),
            ("heresults", "HE-12"), ("herollrender", "HE-13"),
            // The JAK-98 fix round's (each puts one fix's old behaviour back):
            ("hesnaphome", "HE-1, HE-11"), ("hefxstale", "HE-15"), ("heonebatch", "HE-16"), ("hezerotempo", "HE-17"), ("hecalmbanner", "HE-9a"),
            ("hedamagefirst", "HE-19"), ("heslowgentle", "HE-20"), ("hehealglow", "HE-21"), ("heburnnet", "HE-22"),
            // JAK-192's (docs/dev/HIT-LOOKS-SPEC-2026-12-27.md): each puts one look back as it was.
            ("heface", "HE-3"), ("heatkname", "HE-18"),
            // Its fix round's: the face zone's own line, the banner under FINISHED, the stop's hook after "defeat".
            ("hepeak", "HE-3, S1-2f"), ("hefinishedover", "HE-10"), ("hestoplate", "HE-15"),
            // Its second fix round's: DIRECT ATTACK under the banner, the label left at its card's home, the label under the centre.
            ("hedirectover", "HE-10"), ("helabelhome", "HE-18"), ("helabelunder", "HE-18"),
        };

        // ---- The spec's tables, this file's own copy (section 3) ------------------------------------------------------------

        /// <summary>W(a) = sqrt(clamp01((a - 100) / 3900)).</summary>
        private static float HeWeight(int a) => Mathf.Sqrt(Mathf.Clamp01((a - 100) / 3900f));
        /// <summary>Stop(a) = 0.06 + 0.08 x clamp01((a - 500) / 2500), design seconds (x T).</summary>
        private static float HeStop(int a) => 0.06f + 0.08f * Mathf.Clamp01((a - 500) / 2500f);
        /// <summary>s = max(T, 0.43).</summary>
        private static float HeScale(float tempo) => Mathf.Max(tempo, 0.43f);
        /// <summary>N(a) = round(44 + 40 x W(a)): 44 to 84 (JAK-192; JAK-98's was 44 + 66 x W, to 110).</summary>
        private static int HeSize(int a) => Mathf.RoundToInt(44 + 40 * HeWeight(a));
        /// <summary>The number's birth, plate units from the top left (JAK-192: y 180, was 150).</summary>
        private static readonly Vector2 HeBirth = new Vector2(196, 180);
        /// <summary>
        /// The face zone (JAK-192), plate units from the top left: the portrait's upper part, x 20 to 380, y 4 (where the portrait
        /// hangs) to 135. Over the 216 portraits the face (brow to chin) sits in it; the number's drawn box (glyphs, outline,
        /// shadow) never enters it, at the pop's peak or at rest.
        /// </summary>
        private const float HeFaceLeft = 20, HeFaceRight = 380, HeFaceTop = 4, HeFaceBottom = 135;
        /// <summary>The red board flash: 0.15 + 0.30 x clamp01((a - 500) / 3500); Gentle capped at 0.25.</summary>
        private static float HeFlash(int a, bool gentle)
        {
            float x = 0.15f + 0.30f * Mathf.Clamp01((a - 500) / 3500f);
            return gentle ? Mathf.Min(0.25f, x) : x;
        }
        /// <summary>K = 0.6 x W(a) + 0.4 x clamp01((turn - 2) / 18).</summary>
        private static float HeK(int a, int turn) => 0.6f * HeWeight(a) + 0.4f * Mathf.Clamp01((turn - 2) / 18f);
        /// <summary>H = 1.0 + (Max - 1.0) x K, Max 1.8 Bold, 1.6 Gentle and Reduced (design seconds, x s).</summary>
        private static float HeHold(int a, int turn, bool bold) => 1 + ((bold ? 1.8f : 1.6f) - 1) * HeK(a, turn);
        /// <summary>The lethal batch: 0.25 x s + H x s + 0.30 x T.</summary>
        private static float HeLethalBatch(int a, int turn, bool bold, float tempo) => 0.25f * HeScale(tempo) + HeHold(a, turn, bold) * HeScale(tempo) + 0.30f * tempo;

        /// <summary>What the HE rows hear while they run, and what one staged strike saw.</summary>
        private sealed class HitCheckState
        {
            public readonly List<(string kind, float at)> Started = new List<(string, float)>();
            /// <summary>Started kinds and HitLanded moments in the order heard ("S:kind", "L:amount").</summary>
            public readonly List<string> Seq = new List<string>();
            public readonly List<(HitMoment hit, float heard)> Landed = new List<(HitMoment, float)>();
            public readonly List<(FinalBlowPlan plan, float heard)> Plans = new List<(FinalBlowPlan, float)>();
            public readonly List<(int seat, float heard)> HoldEnded = new List<(int, float)>();
            public bool DuelReplaced;
        }

        private sealed class HitStrike
        {
            public int Attacker, Defender, Damage;
            public float PlayAt = -1, ImpactAt = -1, BusyOffAt = -1, ContactAt = -1, FirstNumberAt = -1;
            public Vector2 Home, Pose;
            public RectTransform? View;
            public int PendingFrames, PendingFalse, StartedFrom;
            public string Problem = "";
            public readonly List<(float t, Vector2 at)> Path = new List<(float, Vector2)>();
        }

        /// <summary>
        /// The attacker's path around one hit-stop (section 3.1): held in its impact pose (within 0.5 units) through the stop, then
        /// a return that takes its time: home no sooner than half the return (0.126 x T) less a frame after the stop, no later than
        /// the return (0.252 x T) plus tol, and seen between the pose and home on at least one frame when the return spans two
        /// frames or more. A snap home fails it. Pure (no Unity state), so HE-1 checks it on made-up paths too.
        /// </summary>
        private static string HeJudgeReturn(List<(float t, Vector2 at)> path, float contactAt, Vector2 pose, Vector2 home, float want, float tempo,
            float frame, float tol, List<string> problems, string label)
        {
            int offPose = 0, between = 0;
            float worst = 0, ret = 0.252f * tempo;
            foreach (var (t, at) in path)
            {
                float u = t - contactAt;
                if (u < 0) continue; // the lunge before contact is not the stop's
                if (u <= want - frame)
                {
                    float d = (at - pose).magnitude;
                    if (d > 0.5f) { offPose++; worst = Mathf.Max(worst, d); }
                }
                else if (u >= want && (at - pose).magnitude > 0.5f && (at - home).magnitude > 0.5f && (path.Any(q => q.t > t && (q.at - home).magnitude <= 0.5f))) between++;
            }
            float left = path.Where(p => p.t >= contactAt && (p.at - pose).magnitude > 0.5f).Select(p => p.t - contactAt).DefaultIfEmpty(-1).First();
            float homeAt = path.Where(p => p.t - contactAt >= want - frame && (p.at - home).magnitude <= 0.5f).Select(p => p.t - contactAt).DefaultIfEmpty(-1).First();
            if (offPose > 0) problems.Add($"{label}: the attacker off its impact pose on {offPose} frames of the stop (up to {worst:0.0} units)");
            if (homeAt < 0) problems.Add($"{label}: the attacker never home");
            else
            {
                if (homeAt - want > ret + tol) problems.Add($"{label}: home {homeAt - want:0.000} s after the stop (want {ret:0.000} + {tol:0.000})");
                if (homeAt - want < 0.5f * ret - frame) problems.Add($"{label}: home {homeAt - want:0.000} s after the stop (a snap: want at least {0.5f * ret:0.000} - {frame:0.000})");
                if (ret >= 2 * frame && between == 0) problems.Add($"{label}: no frame between the impact pose and home (a snap)");
            }
            return $"pose left at {left:0.000} s, home at {homeAt:0.000} s, {between} frames on the way";
        }

        /// <summary>HE-1's check of its own judge: a made-up return at 60 frames a second passes, a made-up snap home fails.</summary>
        private static string HeJudgeSelfTest(out bool ok)
        {
            const float frame = 1 / 60f, want = 0.108f;
            Vector2 pose = new Vector2(0, 200), home = Vector2.zero;
            var good = new List<(float, Vector2)>();
            var snap = new List<(float, Vector2)>();
            for (float t = 0; t < 0.6f; t += frame)
            {
                float k = Mathf.Clamp01((t - want) / 0.252f);
                good.Add((t, Vector2.Lerp(pose, home, k * k * (3 - 2 * k))));
                snap.Add((t, t < want ? pose : home));
            }
            var pg = new List<string>();
            var ps = new List<string>();
            HeJudgeReturn(good, 0, pose, home, want, 1, frame, 2 * frame + 0.02f, pg, "made-up return");
            HeJudgeReturn(snap, 0, pose, home, want, 1, frame, 2 * frame + 0.02f, ps, "made-up snap");
            ok = pg.Count == 0 && ps.Count > 0;
            return $"judge self-test: a made-up 0.252 s return {(pg.Count == 0 ? "passes" : "FAILS (" + string.Join("; ", pg) + ")")}, a made-up snap home {(ps.Count > 0 ? "fails (" + string.Join("; ", ps) + ")" : "PASSES")}";
        }

        /// <summary>
        /// For the board check's duels of two bots whose turns must be repeatable (HE-2b, S3-9): TurnPlanner times itself, so
        /// both seats must not plan ahead. Since JAK-186 every profile says skill 1.0 and every CPU seat is seated at full
        /// strength, so no character is found below it any more. The check makes its own: the first two roster characters with
        /// a deck in the library get, for the row only, a check-made copy at <see cref="CheckNonPlannerSkill"/> in their roster
        /// slot (the profile objects are never touched), and <see cref="DebugRawSeat"/> (the check-only hook -championscheck's
        /// row 1b uses) seats them as they are. <c>restore</c> puts both slots and the hook back; call it in a finally.
        /// Nothing in the game itself changes: no profile, campaign data or seat outside these rows.
        /// </summary>
        private (int a, int b, Action restore) CheckNonPlanners()
        {
            var slots = Enumerable.Range(0, _roster.Count).Where(i => _roster[i].Decks.Any(_library.Contains)).Take(2).ToArray();
            if (slots.Length < 2) return (-1, -1, () => { });
            var kept = slots.Select(i => _roster[i]).ToArray();
            bool raw0 = DebugRawSeat;
            for (int k = 0; k < 2; k++)
            {
                var low = kept[k].Copy();
                low.Skill = CheckNonPlannerSkill;
                _roster[slots[k]] = low;
            }
            DebugRawSeat = true;
            return (slots[0], slots[1], () =>
            {
                for (int k = 0; k < 2; k++) if (slots[k] < _roster.Count) _roster[slots[k]] = kept[k];
                DebugRawSeat = raw0;
            });
        }

        /// <summary>The check-made non-planners' skill (below <see cref="Personality.PlansAhead"/>'s 0.9, past a rookie's 0.5, so
        /// they know their deck: the old Intermediate characters' 0.82).</summary>
        private const double CheckNonPlannerSkill = 0.82;

        /// <summary>Whether this duel's two CPU seats are seated without planning ahead (read after NewDuel).</summary>
        private string SeatsPlanning() => string.Join(", ", Enumerable.Range(0, 2).Select(i =>
            _seatedStyles[i] is { } p ? $"{p.Name} at {p.Skill:0.00}{(p.PlansAhead ? " PLANS AHEAD" : ", no planner")}" : $"seat {i} not a CPU"));

        /// <summary>The hit effects' rows, then the palette's (DuelController.BoardCheck.Ink): whichever the `-boardrows` filter asks for.</summary>
        private IEnumerator BoardHitRows(string folder, Action<string, bool> report)
        {
            var filter = BoardRowFilter();
            if (filter == null || filter.Any(p => p.StartsWith("HE", StringComparison.Ordinal) || "HE-".StartsWith(p, StringComparison.Ordinal))) yield return BoardHitStageRows(folder, report);
            if (BoardStageOn(filter, "INK")) yield return BoardInkRows(folder, report);
        }

        private IEnumerator BoardHitStageRows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo, roll0 = _view.LifePointRollTime;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden, plain0 = CardView.PlainFaces;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            var override0 = BoardDisplay.Override;
            int hiddenSeat0 = _view.HiddenSeat, speed0 = speedIndex, seed0 = seed;
            var picks0 = (_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]);
            var st = new HitCheckState();
            Action<string> started = kind => { st.Started.Add((kind, Time.unscaledTime)); st.Seq.Add("S:" + kind); };
            Action<HitMoment> landed = h => { st.Landed.Add((h, Time.unscaledTime)); st.Seq.Add("L:" + h.Amount); };
            Action<FinalBlowPlan> planned = p => st.Plans.Add((p, Time.unscaledTime));
            Action<int> ended = seat => st.HoldEnded.Add((seat, Time.unscaledTime));
            _view.Fx.Started += started;
            _view.Fx.HitLanded += landed;
            _view.Fx.FinalBlowPlanned += planned;
            _view.Fx.FinalBlowHoldEnded += ended;
            _paused = true;
            var rows = Stage1Flat(BoardHitBody(folder, report, st));
            while (true)
            {
                object? current;
                try
                {
                    if (!rows.MoveNext()) break;
                    current = rows.Current;
                }
                catch (Exception ex)
                {
                    report($"HE rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows' exceptions are caught above).
            _view.Fx.Started -= started;
            _view.Fx.HitLanded -= landed;
            _view.Fx.FinalBlowPlanned -= planned;
            _view.Fx.FinalBlowHoldEnded -= ended;
            BoardView.DebugRollAtRender = false;
            _view.Fx.Clear();
            FlashLimiter.Shared.Reset();
            _view.Fx.Tempo = tempo0;
            _view.LifePointRollTime = roll0;
            FxSettings.ReducedMotionOverride = reduced0;
            BoardDisplay.Override = override0;
            _view.ApplyBoardDisplay();
            _view.HiddenSeat = hiddenSeat0;
            CardView.PlainFaces = plain0;
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            _view.ClearCallouts();
            _view.HideAttackArrow();
            if (st.DuelReplaced)
            {
                // The check's duel as it was set up (BoardCheck, as S3a puts it back): you at seat 0 with its deck, seed 7, run to
                // your first decision.
                (_pickCharacter[0], _pickCharacter[1], _pickDeck[0], _pickDeck[1]) = picks0;
                _pickCharacter[0] = -1;
                _pickDeck[0] = "classic";
                var cliArgs = Environment.GetCommandLineArgs();
                int deckArg = Array.IndexOf(cliArgs, "-deck");
                if (deckArg >= 0 && deckArg + 1 < cliArgs.Length) _pickDeck[0] = cliArgs[deckArg + 1];
                seed = 7;
                NewDuel();
                _paused = false;
                speedIndex = 5;
                UpdateControls();
                var until = Time.realtimeSinceStartup + 40;
                while (Time.realtimeSinceStartup < until && !(_view.Prompt.Current != null && _runner != null && _runner.IsWaiting) && !_announcedResult) yield return null;
                report($"HE rows put back a duel of yours paused at a decision ({_view.Prompt.Current?.Prompt.GetType().Name ?? "none"}, turn {_board.Turn})",
                    _view.Prompt.Current != null);
                _paused = true;
                speedIndex = speed0;
                seed = seed0;
                UpdateControls();
                _view.Fx.Tempo = tempo0;
                _view.LifePointRollTime = roll0;
            }
            else
            {
                _view.Render(_board);
                _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            }
            _view.Dialogs.SetHidden(hidden0);
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"HE rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0})", Screen.width == width0 && Screen.height == height0);
        }

        private IEnumerator BoardHitBody(string folder, Action<string, bool> Report, HitCheckState st)
        {
            var fx = _view.Fx;
            const ushort Main1 = Ygo.Engine.Phase.Main1, Battle = Ygo.Engine.Phase.BattleStart;
            float maxDt = 0;
            void Note() => maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
            // "Frame": the largest unscaledDeltaTime seen in the row; "tol": 2 frames + 0.02 s (section 6.1).
            float Frame() => Mathf.Max(maxDt, 1 / 240f);
            float Tol() => 2 * Frame() + 0.02f;
            float Now() => Time.unscaledTime;
            IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-{name}.png"));
                yield return null;
                Note();
            }
            IEnumerator Wait(float seconds)
            {
                var until = Time.unscaledTime + seconds;
                while (Time.unscaledTime < until) { yield return null; Note(); }
            }
            IEnumerator Until(Func<bool> done, float timeout)
            {
                var until = Time.unscaledTime + timeout;
                while (!done() && Time.unscaledTime < until) { yield return null; Note(); }
            }
            IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            IEnumerator UseLayout(bool dev)
            {
                if (_view.DevPanel == dev) yield break;
                _view.DevPanel = dev;
                yield return null;
            }
            void SetTempo(float t)
            {
                fx.Tempo = t;
                _view.LifePointRollTime = 0.7f * t;
            }
            void Look(DefeatLook look)
            {
                FxSettings.ReducedMotionOverride = look == DefeatLook.Reduced;
                var s = BoardDisplay.Switches.Classic;
                s.GentleHits = look == DefeatLook.Gentle;
                BoardDisplay.Override = s;
                _view.ApplyBoardDisplay();
            }
            // A row starts: no frame seen yet, a fresh limiter, the defaults (Tempo 1, Bold, the roll as the game has it).
            void Row(DefeatLook look = DefeatLook.Bold, float tempo = 1)
            {
                maxDt = 0;
                BoardView.DebugRollAtRender = false;
                FlashLimiter.Shared.Reset();
                SetTempo(tempo);
                Look(look);
            }
            const float T16 = 4f / (16 + 2.5f); // the tempo at 16 events a second

            // Cards for the staged boards (plain faces only: no picture is drawn or shot).
            var monsterCodes = _cardPack!.All.Where(i => (i.Type & CardType.Monster) != 0 && !i.IsExtraDeckMonster && i.Alias == 0)
                .Select(i => i.Code).OrderBy(c => c).Take(2).ToList();
            uint atkCode = monsterCodes[0], defCode = monsterCodes[1];
            FieldCard Mon(uint code, int atk, uint position = 0x1)
            {
                var m = StageMonster(code, atk);
                m.Position = position;
                return m;
            }
            IEnumerator Begin(int turn, int turnPlayer, ushort phase, int lp0, int lp1, params (int seat, int zone, FieldCard card)[] monsters)
            {
                fx.Clear();
                _view.ClearCallouts();
                _view.HideAttackArrow();
                _view.Render(StageBoard(turn, turnPlayer, phase, lp0, lp1, monsters: monsters));
                _view.DebugResetLp(lp0, lp1);
                yield return null;
                yield return null;
                Note();
                // The staging's own redraw may start a roll whose glow asks for a slot (no hit of the row's): start clean.
                FlashLimiter.Shared.Reset();
            }
            float StartedAt(int from, string kind)
            {
                for (int i = from; i < st.Started.Count; i++) if (st.Started[i].kind == kind) return st.Started[i].at;
                return -1;
            }
            int StartedCount(int from, string kind) => st.Started.Skip(from).Count(s => s.kind == kind);
            bool BigUp(int p) => _view.DebugLpNumbers(p).Any(n => n.kind == "big");
            int ShownLp(int p)
            {
                var t = _view.DebugPanelWords(p).FirstOrDefault(x => x.name == "LP");
                return t != null && int.TryParse(Regex.Replace(t.text, "<[^>]+>", "").Trim(), out var v) ? v : -1;
            }
            // One plate unit on screen (the plate's own scale and the canvas's).
            float Unit(int p) => (_view.DebugPlatePoint(p, 1, 0) - _view.DebugPlatePoint(p, 0, 0)).magnitude;
            static float Gap(Rect a, Rect b) => Mathf.Max(Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax), Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax));
            static bool Inside(Rect outer, Rect r, float tol) => r.xMin >= outer.xMin - tol && r.xMax <= outer.xMax + tol && r.yMin >= outer.yMin - tol && r.yMax <= outer.yMax + tol;
            List<(float at, float alpha, string what)> FlashesSince(float t) => fx.DebugFlashLog.Where(f => f.at >= t - 0.001f).ToList();
            List<(float at, float strength, float seconds)> ShakesSince(float t) => fx.DebugShakeLog.Where(s => s.at >= t - 0.001f).ToList();
            List<(float at, float seconds, int amount)> StopsSince(float t) => fx.DebugHitStops.Where(s => s.at >= t - 0.001f).ToList();
            string Flashes(IEnumerable<(float at, float alpha, string what)> list) => string.Join(" ", list.Select(f => $"{f.what} {f.alpha:0.000}"));
            // Objects of the strike's impact (the glow, its ray burst and the sparks) alive and drawn now.
            Transform root = _view.transform.root;
            int ImpactObjects() => root.GetComponentsInChildren<RawImage>(false).Count(g => g.name is "Impact" or "Burst" or "Spark" && g.color.a > 0.001f);

            // ---- A battle as play has it: Play([Attack]), wait until !fx.Busy, redraw and Play([Damage]) on that frame -------
            // The attacker at seat `atk`'s zone `atkZone` (2 unless said), the defender at `lpBefore`; `damage` 0 plays the attack's
            // end instead.
            DuelEvent AttackOf(int seat, CardRef to, int zone = 2) =>
                new DuelEvent { Kind = DuelEventKind.Attack, Code = atkCode, Player = seat, From = new CardRef(atkCode, (byte)seat, Location.MZone, (uint)zone), To = to };
            IEnumerator Strike(HitStrike r, int atkSeat, int atk, int lpBefore, int damage, int turn = 4, bool direct = true, int defAtk = 0,
                uint defPosition = 0x1, bool stopAtImpact = false, int otherLp = 8000, int atkZone = 2)
            {
                int def = 1 - atkSeat;
                r.Attacker = atkSeat;
                r.Defender = def;
                r.Damage = damage;
                var mons = direct ? new[] { (atkSeat, atkZone, Mon(atkCode, atk)) } : new[] { (atkSeat, atkZone, Mon(atkCode, atk)), (def, 2, Mon(defCode, defAtk, defPosition)) };
                int after = Mathf.Max(0, lpBefore - damage);
                _view.Render(StageBoard(turn, atkSeat, Battle, def == 0 ? lpBefore : otherLp, def == 1 ? lpBefore : otherLp, monsters: mons), deferTurnDisplay: true);
                var view = _view.ViewAt(atkSeat, Location.MZone, atkZone);
                if (view == null) { r.Problem = "no attacker on the board"; yield break; }
                r.Home = view.anchoredPosition;
                var target = direct ? BoardView.PlayerSide(def) : _view.PreviousPosition(def, Location.MZone, 2);
                r.Pose = Vector2.LerpUnclamped(r.Home, target, 0.8f);
                r.StartedFrom = st.Started.Count;
                r.PlayAt = Now();
                fx.Play(new[] { AttackOf(atkSeat, direct ? Direct((byte)def) : new CardRef(defCode, (byte)def, Location.MZone, 2), atkZone) });
                var until = Now() + 5;
                while (Now() < until)
                {
                    yield return null;
                    Note();
                    if (r.ImpactAt < 0) r.ImpactAt = StartedAt(r.StartedFrom, "impact");
                    if (r.ImpactAt >= 0)
                    {
                        r.PendingFrames++;
                        if (!fx.StrikePending) r.PendingFalse++;
                        if (stopAtImpact) yield break;
                    }
                    if (!fx.Busy) break;
                }
                r.BusyOffAt = Now();
                if (r.ImpactAt < 0) r.ImpactAt = StartedAt(r.StartedFrom, "impact");
                _view.Render(StageBoard(turn, atkSeat, Battle, def == 0 ? after : otherLp, def == 1 ? after : otherLp,
                    why0: def == 0 && damage > 0 ? LpChange.Battle : LpChange.None, why1: def == 1 && damage > 0 ? LpChange.Battle : LpChange.None, monsters: mons), deferTurnDisplay: true);
                r.ContactAt = Now();
                fx.Play(damage > 0 ? new[] { Hit(DuelEventKind.Damage, def, damage) } : new[] { new DuelEvent { Kind = DuelEventKind.AttackOver } });
                r.View = fx.DebugStrikeAttacker ?? _view.ViewAt(atkSeat, Location.MZone, atkZone);
                if (r.View != null) r.Path.Add((Now(), r.View.anchoredPosition));
                if (damage > 0 && BigUp(def)) r.FirstNumberAt = Now();
            }
            // After a strike's damage: the attacker's place on every frame for `seconds`.
            IEnumerator Follow(HitStrike r, float seconds, Action? each = null)
            {
                var until = Now() + seconds;
                while (Now() < until)
                {
                    yield return null;
                    Note();
                    if (r.View != null) r.Path.Add((Now(), r.View.anchoredPosition));
                    each?.Invoke();
                }
            }
            // The stop of one strike: its logged length, the attacker held in its impact pose through it, home 0.252 x T after.
            string JudgeStop(HitStrike r, float want, float tempo, List<string> problems, string label)
            {
                if (r.Problem.Length > 0) { problems.Add($"{label}: {r.Problem}"); return r.Problem; }
                float frame = Frame(), tol = Tol();
                var logged = StopsSince(r.ContactAt - 0.05f).Where(s => s.amount == r.Damage).ToList();
                string seen = logged.Count == 1 ? $"{logged[0].seconds:0.000}" : $"{logged.Count} logged";
                if (logged.Count != 1) problems.Add($"{label}: {logged.Count} stops logged (want 1)");
                else if (Mathf.Abs(logged[0].seconds - want) > frame + 0.001f) problems.Add($"{label}: stop {logged[0].seconds:0.000} s (want {want:0.000} ± {frame:0.000})");
                if (r.View == null) { problems.Add($"{label}: no attacker view to follow"); return seen; }
                return $"{seen} logged, {HeJudgeReturn(r.Path, r.ContactAt, r.Pose, r.Home, want, tempo, frame, tol, problems, label)}";
            }

            // `-boardrows HE-` runs every row; a narrower prefix (`HE-1`, `HE-9`) runs only the rows it names (a mutant's own row
            // in minutes instead of the whole stage). The other stages run all their rows whatever the filter.
            var filter = BoardRowFilter();
            bool On(params string[] ids) => filter == null || ids.Any(id => BoardRowSelected(filter, id + " "));
            bool bannerShots = On("HE-10");
            _view.Dialogs.SetHidden(true);
            _view.HiddenSeat = 1; // you at seat 0: "a Damage that hits you" is seat 0's
            CardView.PlainFaces = true;
            Row();
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: HE rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            yield return UseLayout(false);
            yield return Resize(1920, 1080);
            yield return Begin(4, 0, Main1, 8000, 8000);
            bool canFlash = FxSettings.FlashesOn, canShake = FxSettings.ShakeOn;
            if (!canFlash || !canShake) Debug.Log("board check: note HE rows: the saved settings have Flashes or Shake off: Bold's flashes and shakes cannot show");

            // ==== HE-1: the hit-stop by damage; the attacker held in its impact pose, then home ====================================
            if (On("HE-1"))
            {
                Row();
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (var (amount, lethal) in new[] { (300, false), (1000, false), (2000, false), (3000, false), (5000, false), (2400, true) })
                {
                    var r = new HitStrike();
                    yield return Begin(4, 0, Battle, 8000, lethal ? amount : 8000, (0, 2, Mon(atkCode, amount)));
                    yield return Strike(r, 0, amount, lethal ? amount : 8000, amount);
                    float want = lethal ? 0.25f * HeScale(1) : HeStop(amount);
                    yield return Follow(r, want + 0.252f + 0.4f);
                    notes.Add($"{amount}{(lethal ? " lethal" : "")}: want {want:0.000}, {JudgeStop(r, want, 1, problems, $"{amount}{(lethal ? " lethal" : "")}")}");
                    yield return Wait(lethal ? 2.4f : 0.6f);
                }
                string self = HeJudgeSelfTest(out bool selfOk);
                if (!selfOk) problems.Add(self);
                Report($"HE-1 the hit-stop by damage (frame {Frame():0.000} s): {string.Join("; ", notes)}; {self}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-2a: the number lands with the strike (staged): impact to the number's first frame; StrikePending; the hold ======
            if (On("HE-2a"))
            {
                Row();
                var problems = new List<string>();
                var r = new HitStrike();
                yield return Begin(4, 0, Battle, 8000, 8000, (0, 2, Mon(atkCode, 2000)));
                yield return Strike(r, 0, 2000, 8000, 2000);
                bool pendingAfter = fx.StrikePending;
                if (r.FirstNumberAt < 0)
                {
                    var until = Now() + 1;
                    while (Now() < until && r.FirstNumberAt < 0) { yield return null; Note(); if (BigUp(1)) r.FirstNumberAt = Now(); }
                }
                yield return null;
                Note();
                bool pendingNext = fx.StrikePending;
                float frame = Frame(), tol = Tol();
                float delay = r.ImpactAt >= 0 && r.FirstNumberAt >= 0 ? r.FirstNumberAt - r.ImpactAt : -1;
                float hold = r.BusyOffAt - r.PlayAt;
                if (r.Problem.Length > 0) problems.Add(r.Problem);
                if (r.ImpactAt < 0) problems.Add("no Started(\"impact\")");
                if (r.FirstNumberAt < 0) problems.Add("no damage number");
                else if (delay < 0 || delay > frame + 0.02f) problems.Add($"impact to the number {delay:0.000} s (want <= {frame + 0.02f:0.000})");
                if (r.PendingFrames == 0 || r.PendingFalse > 0) problems.Add($"StrikePending false on {r.PendingFalse} of {r.PendingFrames} frames from impact to the damage batch");
                if (pendingNext) problems.Add("StrikePending still true a frame after the damage batch");
                if (Mathf.Abs(hold - 0.65f) > tol) problems.Add($"the attack batch held {hold:0.000} s (want 0.65 ± {tol:0.000})");
                Report($"HE-2a the number lands with the strike (staged): impact to the number {delay:0.000} s, the attack batch held {hold:0.000} s, StrikePending on {r.PendingFrames - r.PendingFalse} of {r.PendingFrames} frames to the damage (then {pendingAfter}, a frame later {pendingNext})"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                yield return Wait(1.2f);
            }

            // ==== HE-3: the number's size and place (three sizes, both layouts); a 2400 hit on 4457 LP with the roll, every frame ====
            if (On("HE-3"))
            {
                Row();
                var problems = new List<string>();
                var notes = new List<string>();
                int measured = 0, framesWatched = 0, faceIn = 0, dividerIn = 0;
                var amounts = new[] { 100, 500, 1000, 2000, 3000, 4000, 10000 };
                // Plate units between a drawn box's foot and the portrait's slanted divider (PortraitClip: (16, 207) to (345, 231)),
                // where the line is highest over the box's span (negative: the box crosses it).
                float DividerClear(int p, Rect r)
                {
                    Vector2 a = _view.DebugPlatePoint(p, 16, 207), b = _view.DebugPlatePoint(p, 345, 231);
                    float LineY(float x) => Mathf.Lerp(a.y, b.y, Mathf.Clamp01((x - a.x) / (b.x - a.x)));
                    float lo = Mathf.Max(r.xMin, Mathf.Min(a.x, b.x)), hi = Mathf.Min(r.xMax, Mathf.Max(a.x, b.x));
                    float top = Mathf.Max(LineY(lo), LineY(hi));
                    return (r.yMin - top) / Unit(p);
                }
                var dividerWorst = new Dictionary<string, float>();
                void Divider(string key, string tag, int p, Rect r)
                {
                    float c = DividerClear(p, r);
                    if (!dividerWorst.TryGetValue(key, out var least) || c < least) dividerWorst[key] = c;
                    if (c < 0) dividerIn++; // measured and reported, not enforced: no place and size fits (see the spec, 3.3)
                }
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        string where = $"{w}x{h} {(dev ? "dev" : "play")}";
                        yield return Begin(4, 0, Main1, 8000, 8000);
                        var sizes = new List<string>();
                        foreach (int a in amounts)
                        {
                            for (int p = 0; p < 2; p++)
                            {
                                // The board stays at 8000 (no redraw): not lethal, the number alone.
                                fx.Play(new[] { Hit(DuelEventKind.Damage, p, a) });
                                yield return null;
                                Note();
                                Canvas.ForceUpdateCanvases();
                                var (size, glyphs, at) = _view.DebugHitBirth(p);
                                var plate = _view.DebugFrameRect(p);
                                float unit = Unit(p);
                                string tag = $"{where} plate {p} {a}";
                                measured++;
                                if (p == 1) sizes.Add($"{a}:{size}");
                                if (a <= 4000 && size != HeSize(a)) problems.Add($"{tag}: size {size} (want {HeSize(a)})");
                                if (a > 4000 && (size < 44 || size > 84)) problems.Add($"{tag}: size {size} (want 44 to 84)");
                                if ((at - HeBirth).magnitude > 2) problems.Add($"{tag}: born at ({at.x:0.0}, {at.y:0.0}) (want ({HeBirth.x:0}, {HeBirth.y:0}) ± 2)");
                                if (glyphs.width <= 0 || !Inside(plate, glyphs, 0.5f)) problems.Add($"{tag}: glyphs {Fmt(glyphs)} not inside the plate {Fmt(plate)}");
                                if (glyphs.yMin < _view.DebugPlatePoint(p, 0, 231).y - 0.5f) problems.Add($"{tag}: glyphs {Fmt(glyphs)} reach below plate y 231");
                                Divider($"{w}x{h} birth", tag + " at birth", p, glyphs);
                                // At rest (mid-hold): the fit's width.
                                yield return Wait(0.3f);
                                var big = _view.DebugLpNumbers(p).FirstOrDefault(n => n.kind == "big");
                                if (big.text == null) { problems.Add($"{tag}: no number at 0.3 s"); continue; }
                                float width = big.rect.width / Mathf.Max(0.0001f, unit * big.scale);
                                if (width > 330 + 1) problems.Add($"{tag}: \"{big.text}\" {width:0} plate units wide (want <= 330)");
                                if (a == 10000) notes.Add($"{where} plate {p}: −10000 at {size}, {width:0} units wide");
                                // The face (JAK-192): what the number draws (glyphs, outline, shadow), at the pop's peak (1.2) and at
                                // rest, stays out of the face zone, measured on screen from the plate's own points.
                                Vector2 f0 = _view.DebugPlatePoint(p, HeFaceLeft, HeFaceTop), f1 = _view.DebugPlatePoint(p, HeFaceRight, HeFaceBottom);
                                var face = Rect.MinMaxRect(Mathf.Min(f0.x, f1.x), Mathf.Min(f0.y, f1.y), Mathf.Max(f0.x, f1.x), Mathf.Max(f0.y, f1.y));
                                foreach (var (u, moment) in new[] { (0f, "peak"), (0.4f, "rest") })
                                {
                                    var drawn = _view.DebugHitsAt(p, u);
                                    if (drawn.Count == 0) { problems.Add($"{tag}: no number to measure at its {moment}"); continue; }
                                    var r = drawn[drawn.Count - 1].rect;
                                    float clear = (face.yMin - r.yMax) / unit; // plate units between the face zone's foot and the number's top
                                    if (a == 3000) notes.Add($"{where} plate {p}: −3000 at its {moment} {clear:0.0} units under the face zone");
                                    if (r.Overlaps(face) && faceIn++ < 3) problems.Add($"{tag}: at its {moment} {Fmt(r)} over the face zone {Fmt(face)} ({-clear:0.0} units in)");
                                    Divider($"{w}x{h} {moment}", $"{tag} at its {moment}", p, r);
                                }
                            }
                        }
                        notes.Add($"{where} sizes {string.Join(" ", sizes)}");
                        // A 2400 hit on 4457 LP with the game's 0.7 s roll: on every frame from contact to landing the number never
                        // overlaps the LP number's glyphs, nor the name or the turn badge while big (before its flight, 0.70 x T).
                        for (int p = 0; p < 2; p++)
                        {
                            yield return Begin(4, p, Main1, p == 0 ? 4457 : 8000, p == 1 ? 4457 : 8000);
                            _view.Render(StageBoard(4, p, Main1, p == 0 ? 2057 : 8000, p == 1 ? 2057 : 8000, why0: p == 0 ? LpChange.Effect : LpChange.None, why1: p == 1 ? LpChange.Effect : LpChange.None), deferTurnDisplay: true);
                            float contact = Now();
                            fx.Play(new[] { Hit(DuelEventKind.Damage, p, 2400) });
                            int bad = 0;
                            string first = "";
                            for (var until = contact + 1.6f; Now() < until;)
                            {
                                Canvas.ForceUpdateCanvases();
                                var big = _view.DebugLpNumbers(p).Where(n => n.kind == "big").ToList();
                                if (big.Count == 0 && Now() - contact > 0.1f) break;
                                var (pane, lp, tab, turnTag) = _view.DebugPlateRects(p);
                                bool badgeUp = _view.DebugTurnWords(p).Length > 0;
                                foreach (var n in big)
                                {
                                    framesWatched++;
                                    bool early = Now() - contact < 0.70f;
                                    string? over = n.rect.Overlaps(lp) ? $"the LP {Fmt(lp)}" : early && n.rect.Overlaps(tab) ? $"the name {Fmt(tab)}" : early && badgeUp && n.rect.Overlaps(turnTag) ? $"the turn badge {Fmt(turnTag)}" : null;
                                    if (over != null && bad++ == 0) first = $"\"{n.text}\" {Fmt(n.rect)} over {over} at {Now() - contact:0.000} s";
                                }
                                yield return null;
                                Note();
                            }
                            if (bad > 0) problems.Add($"{where} plate {p}, 2400 on 4457: {bad} frames over ({first})");
                        }
                    }
                }
                notes.Add("least clearance over the slanted divider, units: " + string.Join(" ", dividerWorst.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value:0.0}")));
                // A worn title (your plate): the number is born on its strip (plate x 30 to 250, y about 166 to 194) and covers it while
                // big, by design. Measured, at 3000 and above, at its peak and at rest: the overlap with the strip, in plate units.
                var title0 = _view.YourTitle;
                string portrait0 = _view.PortraitId(0);
                int titled = 0;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        string where = $"{w}x{h} {(dev ? "dev" : "play")} titled";
                        _view.YourTitle = () => "Champion of the Long Road";
                        _view.SetPortrait(0, "you");
                        yield return Begin(4, 0, Main1, 8000, 8000);
                        foreach (int a in new[] { 3000, 4000, 10000 })
                        {
                            fx.Play(new[] { Hit(DuelEventKind.Damage, 0, a) });
                            yield return null;
                            Note();
                            Canvas.ForceUpdateCanvases();
                            var strip = _view.DebugPlateTitleRect;
                            float unit = Unit(0);
                            string tag = $"{where} {a}";
                            if (strip.width <= 0) { problems.Add($"{tag}: no title strip on the plate"); yield return Wait(1.2f); continue; }
                            titled++;
                            var parts = new List<string>();
                            foreach (var (u, moment) in new[] { (0f, "peak"), (0.4f, "rest") })
                            {
                                var drawn = _view.DebugHitsAt(0, u);
                                if (drawn.Count == 0) { problems.Add($"{tag}: no number to measure at its {moment}"); continue; }
                                var r = drawn[drawn.Count - 1].rect;
                                float ow = Mathf.Max(0, Mathf.Min(r.xMax, strip.xMax) - Mathf.Max(r.xMin, strip.xMin)) / unit;
                                float oh = Mathf.Max(0, Mathf.Min(r.yMax, strip.yMax) - Mathf.Max(r.yMin, strip.yMin)) / unit;
                                float div = DividerClear(0, r);
                                parts.Add($"{moment} over the title {ow:0} x {oh:0} (strip {strip.width / unit:0} x {strip.height / unit:0}), divider {div:0.0}");
                            }
                            notes.Add($"{tag}: {string.Join(", ", parts)}");
                            // At rest, after the pop: a 3000 hit on the titled plate (play layout).
                            if (a == 3000 && !dev)
                            {
                                yield return Wait(0.1f);
                                yield return Shot($"hit-title-3000-{w}x{h}");
                            }
                            yield return Wait(1.2f);
                        }
                    }
                }
                _view.YourTitle = title0;
                _view.SetPortrait(0, portrait0);
                yield return UseLayout(false);
                yield return Resize(1920, 1080);
                yield return Begin(4, 0, Main1, 8000, 8000);
                if (faceIn > 0) notes.Insert(0, $"the face zone entered by {faceIn} numbers");
                if (dividerIn > 0) notes.Insert(0, $"the slanted divider crossed {dividerIn} times (measured, not enforced)");
                Report($"HE-3 the number's size and place ({measured} numbers, {framesWatched} frames of the 2400 on 4457, {titled} on a titled plate): {string.Join("; ", notes)}"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems.Take(12)) + (problems.Count > 12 ? $"; and {problems.Count - 12} more" : "") : ""),
                    problems.Count == 0 && measured == 84 && titled == 12);
            }

            // ==== HE-4: flash alphas: Damage on you in Bold and Gentle; the impact glow; the lethal white flash ======================
            if (On("HE-4"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle })
                {
                    Row(look);
                    bool gentle = look == DefeatLook.Gentle;
                    var seen = new List<string>();
                    foreach (int a in new[] { 500, 1000, 2000, 3000, 4000 })
                    {
                        FlashLimiter.Shared.Reset();
                        yield return Begin(4, 1, Main1, 8000, 8000);
                        _view.Render(StageBoard(4, 1, Main1, 8000 - a, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                        float t0 = Now();
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 0, a) });
                        yield return Wait(0.7f);
                        var log = FlashesSince(t0);
                        var board = log.Where(f => f.what == "board").ToList();
                        float want = HeFlash(a, gentle);
                        seen.Add($"{a}: {Flashes(log)}");
                        if (board.Count != 1) problems.Add($"{look} {a}: {board.Count} board flashes (want 1)");
                        else if (Mathf.Abs(board[0].alpha - want) > 0.005f) problems.Add($"{look} {a}: board flash {board[0].alpha:0.000} (want {want:0.000})");
                        if (gentle && log.Any(f => f.alpha > 0.25f + 0.005f)) problems.Add($"Gentle {a}: a flash over 0.25 ({Flashes(log)})");
                    }
                    // The strike's impact glow (a 1000 battle hit by seat 1 on you).
                    {
                        FlashLimiter.Shared.Reset();
                        var r = new HitStrike();
                        yield return Begin(4, 1, Battle, 8000, 8000, (1, 2, Mon(atkCode, 1000)));
                        yield return Strike(r, 1, 1000, 8000, 1000);
                        yield return Wait(0.7f);
                        var log = FlashesSince(r.PlayAt);
                        var impact = log.Where(f => f.what == "impact").ToList();
                        float want = gentle ? 0.25f : 1f;
                        seen.Add($"impact: {Flashes(log)}");
                        if (impact.Count != 1) problems.Add($"{look} impact: {impact.Count} impact glows logged (want 1)");
                        else if (Mathf.Abs(impact[0].alpha - want) > 0.005f) problems.Add($"{look} impact glow {impact[0].alpha:0.000} (want {want:0.00})");
                        if (gentle && log.Any(f => f.alpha > 0.25f + 0.005f)) problems.Add($"Gentle impact: a flash over 0.25 ({Flashes(log)})");
                    }
                    // The lethal hit: one white flash ("final") and no red board flash.
                    {
                        FlashLimiter.Shared.Reset();
                        yield return Begin(4, 1, Main1, 2400, 8000);
                        _view.Render(StageBoard(4, 1, Main1, 0, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                        float t0 = Now();
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400) });
                        yield return Wait(2.4f);
                        var log = FlashesSince(t0);
                        var final = log.Where(f => f.what == "final").ToList();
                        float want = gentle ? 0.25f : 0.45f;
                        seen.Add($"lethal: {Flashes(log)}");
                        if (final.Count != 1) problems.Add($"{look} lethal: {final.Count} final flashes (want 1)");
                        else if (Mathf.Abs(final[0].alpha - want) > 0.005f) problems.Add($"{look} lethal white flash {final[0].alpha:0.000} (want {want:0.00})");
                        if (log.Any(f => f.what == "board")) problems.Add($"{look} lethal: a red board flash too");
                    }
                    notes.Add($"{look}: {string.Join(", ", seen)}");
                }
                if (!canFlash) problems.Add("the saved settings have Flashes off");
                Report($"HE-4 flash alphas: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-5: the limiter at 16 events a second: a batch of 8 hits; 8 battles back to back; Bold, then Gentle ================
            if (On("HE-5"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                // Slots in any 1.0 s window, drawn flashes on a slot, Gentle's gap.
                void Judge(string what, bool gentle, float t0)
                {
                    var slots = FlashLimiter.Shared.DebugSlots.Where(s => s >= t0 - 0.001f).OrderBy(s => s).ToList();
                    var drawn = FlashesSince(t0);
                    int most = 0;
                    for (int i = 0; i < slots.Count; i++) most = Mathf.Max(most, slots.Count(s => s >= slots[i] && s < slots[i] + 1.0f - 0.0005f));
                    int loose = drawn.Count(f => !slots.Any(s => f.at >= s - 0.001f && f.at <= s + 0.05f + 0.001f));
                    float gap = 99;
                    for (int i = 1; i < slots.Count; i++) gap = Mathf.Min(gap, slots[i] - slots[i - 1]);
                    notes.Add($"{what}: {slots.Count} slots, at most {most} in a second, {drawn.Count} drawn ({loose} off a slot), smallest gap {(slots.Count > 1 ? $"{gap:0.000}" : "-")} s, {FlashLimiter.Shared.DebugRefused} refused");
                    if (slots.Count == 0) problems.Add($"{what}: no slot granted");
                    if (most > 3) problems.Add($"{what}: {most} slots in one second");
                    if (loose > 0) problems.Add($"{what}: {loose} flashes drawn off a slot (slots at {string.Join(" ", slots.Select(x => $"{x - t0:0.000}"))}; drawn {string.Join(" ", drawn.Select(f => $"{f.what}@{f.at - t0:0.000}"))})");
                    if (gentle && slots.Count > 1 && gap < 0.4f - 0.001f) problems.Add($"{what}: two slots {gap:0.000} s apart");
                }
                foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle })
                {
                    // (a) One batch of 8 Damage events of 2500 on you.
                    Row(look, T16);
                    yield return Begin(4, 1, Main1, 30000, 8000);
                    _view.Render(StageBoard(4, 1, Main1, 10000, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                    float t0 = Now();
                    fx.Play(Enumerable.Range(0, 8).Select(_ => Hit(DuelEventKind.Damage, 0, 2500)).ToArray());
                    yield return Until(() => !fx.Busy, 4);
                    yield return Wait(0.3f);
                    Judge($"{look} (a)", look == DefeatLook.Gentle, t0);
                    int refused = FlashLimiter.Shared.DebugRefused;
                    if (refused < 3) problems.Add($"{look} (a): {refused} refused (want 3 or more)");
                    // (b) 8 battle hits, each its own attack and damage batch, back to back (seat 1 strikes you).
                    Row(look, T16);
                    yield return Begin(4, 1, Battle, 30000, 8000, (1, 2, Mon(atkCode, 2500)));
                    t0 = Now();
                    int lp = 30000;
                    for (int i = 0; i < 8; i++)
                    {
                        var r = new HitStrike();
                        yield return Strike(r, 1, 2500, lp, 2500);
                        if (r.Problem.Length > 0) { problems.Add($"{look} (b): {r.Problem}"); break; }
                        lp -= 2500;
                        yield return Until(() => !fx.Busy, 2);
                    }
                    yield return Wait(0.3f);
                    Judge($"{look} (b)", look == DefeatLook.Gentle, t0);
                }
                if (!canFlash) problems.Add("the saved settings have Flashes off");
                Report($"HE-5 the flash limiter at 16 events a second: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-6: shakes by damage and look; the strike's own shake gone; one shake for a lethal hit ===========================
            if (On("HE-6"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                var cases = new[]
                {
                    (DefeatLook.Bold, 1999, false, 0f), (DefeatLook.Bold, 2000, false, 6f), (DefeatLook.Bold, 200, true, 12 + 10 * HeWeight(200)),
                    (DefeatLook.Bold, 4000, true, 22f), (DefeatLook.Bold, 0, false, 0f),
                    (DefeatLook.Gentle, 2000, false, 0f), (DefeatLook.Gentle, 2400, true, 10f), (DefeatLook.Reduced, 2400, true, 0f),
                };
                foreach (var (look, amount, lethal, want) in cases)
                {
                    Row(look);
                    var r = new HitStrike();
                    string what = $"{look} {(amount == 0 ? "an attack into defence" : $"{amount}{(lethal ? " lethal" : "")}")}";
                    if (amount == 0)
                    {
                        yield return Begin(4, 0, Battle, 8000, 8000, (0, 2, Mon(atkCode, 1800)), (1, 2, Mon(defCode, 1000, 0x4)));
                        yield return Strike(r, 0, 1800, 8000, 0, direct: false, defAtk: 1000, defPosition: 0x4);
                    }
                    else
                    {
                        int lp = lethal ? amount : 8000;
                        yield return Begin(4, 0, Battle, 8000, lp, (0, 2, Mon(atkCode, amount)));
                        yield return Strike(r, 0, amount, lp, amount);
                    }
                    yield return Wait(lethal ? 2.4f : 0.8f);
                    var shakes = ShakesSince(r.PlayAt);
                    notes.Add($"{what}: {(shakes.Count == 0 ? "none" : string.Join(" ", shakes.Select(s => $"{s.strength:0.0} px")))}");
                    if (r.Problem.Length > 0) problems.Add($"{what}: {r.Problem}");
                    if (want == 0 && shakes.Count > 0) problems.Add($"{what}: {shakes.Count} shakes (want none)");
                    if (want > 0 && (shakes.Count != 1 || Mathf.Abs(shakes[0].strength - want) > 0.05f))
                        problems.Add($"{what}: {(shakes.Count == 0 ? "none" : string.Join(", ", shakes.Select(s => $"{s.strength:0.00}")))} (want one of {want:0.00} px)");
                }
                if (!canShake) problems.Add("the saved settings have Shake off");
                Report($"HE-6 shakes: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-7: the final blow's hold by damage and turn, Bold and Gentle, at Tempo 1 and 0.5 =================================
            if (On("HE-7"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (float tempo in new[] { 1f, 0.5f })
                    foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle })
                        foreach (var (amount, turn) in new[] { (200, 2), (3200, 2), (3200, 27) })
                        {
                            Row(look, tempo);
                            bool bold = look == DefeatLook.Bold;
                            float s = HeScale(tempo), wantBanner = HeHold(amount, turn, bold) * s, wantHold = HeLethalBatch(amount, turn, bold, tempo);
                            yield return Begin(turn, 0, Main1, 8000, amount);
                            _view.Render(StageBoard(turn, 0, Main1, 8000, 0, why1: LpChange.Effect), deferTurnDisplay: true);
                            int s0 = st.Started.Count;
                            float t0 = Now(), held = -1, bannerEnd = -1;
                            fx.Play(new[] { Hit(DuelEventKind.Damage, 1, amount) });
                            for (var until = t0 + 4; Now() < until && (held < 0 || bannerEnd < 0);)
                            {
                                yield return null;
                                Note();
                                if (held < 0 && !fx.Busy) held = Now() - t0;
                                float bs = StartedAt(s0, "finalblow-banner");
                                if (bs >= 0 && bannerEnd < 0 && Now() > bs + 0.05f)
                                {
                                    if (!fx.DebugFinalBannerUp) bannerEnd = Now(); // (its time: drawn to 0.6 of it, JAK-192)
                                }
                            }
                            float start = StartedAt(s0, "finalblow-banner"), banner = start >= 0 && bannerEnd >= 0 ? bannerEnd - start : -1;
                            float tol = Tol();
                            string what = $"T {tempo} {look} ({amount}, turn {turn})";
                            notes.Add($"{what}: banner {banner:0.000} s (want {wantBanner:0.000}), hold {held:0.000} s (want {wantHold:0.000})");
                            if (start < 0) problems.Add($"{what}: no Started(\"finalblow-banner\")");
                            else if (banner < 0) problems.Add($"{what}: the banner never went");
                            else if (Mathf.Abs(banner - wantBanner) > tol) problems.Add($"{what}: banner {banner:0.000} s (want {wantBanner:0.000} ± {tol:0.000})");
                            if (held < 0 || Mathf.Abs(held - wantHold) > tol) problems.Add($"{what}: hold {held:0.000} s (want {wantHold:0.000} ± {tol:0.000})");
                            yield return Wait(Mathf.Max(0.3f, 2.3f * s - (Now() - t0)));
                        }
                Report($"HE-7 the final blow's hold: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-8: the slowed last lunge (Bold, predicted); none in Gentle or for a hit that is not lethal ====================
            if (On("HE-8"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (var (look, lp, slow) in new[] { (DefeatLook.Bold, 2400, true), (DefeatLook.Gentle, 2400, false), (DefeatLook.Bold, 8000, false) })
                {
                    Row(look);
                    var r = new HitStrike();
                    yield return Begin(4, 0, Battle, 8000, lp, (0, 2, Mon(atkCode, 2500)));
                    yield return Strike(r, 0, 2500, lp, 2500);
                    var (windUpEnd, impact) = fx.DebugLastStrike;
                    float segment = impact - windUpEnd, toImpact = r.ImpactAt >= 0 ? r.ImpactAt - r.PlayAt : -1;
                    float wantSeg = 0.15f + (slow ? 0.40f : 0), wantTo = 0.65f + (slow ? 0.40f : 0), tol = Tol();
                    int lunges = StartedCount(r.StartedFrom, "lunge-final");
                    string what = $"{look} 2500 into {lp} LP";
                    notes.Add($"{what}: wind-up end to impact {segment:0.000} s (want {wantSeg:0.00}), the attack to impact observed {toImpact:0.000} s (want {wantTo:0.00}), lunge-final {lunges}");
                    if (r.Problem.Length > 0) problems.Add($"{what}: {r.Problem}");
                    if (Mathf.Abs(segment - wantSeg) > tol) problems.Add($"{what}: the strike {segment:0.000} s (want {wantSeg:0.00} ± {tol:0.000})");
                    if (toImpact < 0 || Mathf.Abs(toImpact - wantTo) > tol) problems.Add($"{what}: impact {toImpact:0.000} s after the attack (want {wantTo:0.00} ± {tol:0.000})");
                    if (r.ImpactAt >= 0 && Mathf.Abs(impact - r.ImpactAt) > Frame() + 0.02f) problems.Add($"{what}: DebugLastStrike's impact {impact - r.PlayAt:0.000} s, Started(\"impact\") {toImpact:0.000} s");
                    yield return Wait(lp <= 2500 ? 2.4f : 0.8f);
                }
                Report($"HE-8 the slowed last lunge: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-9: Reduced motion: a 3000 battle hit and a lethal 2400 one, every frame; the LP colour change on the 3000 =========
            if (On("HE-9a", "HE-9b"))
            {
                var problems = new List<string>();
                var problems9b = new List<string>();
                var notes = new List<string>();
                string note9b = "";
                foreach (var (amount, lethal) in new[] { (3000, false), (2400, true) })
                {
                    Row(DefeatLook.Reduced);
                    var r = new HitStrike();
                    int lp = lethal ? amount : 8000;
                    yield return Begin(4, 0, Battle, 8000, lp, (0, 2, Mon(atkCode, amount)));
                    string movedParts = "";
                    int glowFrames = 0, hitGlow = 0, scaled = 0, moved = 0, stripsMoved = 0, finishedScaled = 0, frames = 0, directSeen = 0, directScaled = 0;
                    float directMost = 1;
                    Vector2? numberAt = null;
                    float movedMost = 0;
                    Vector2? leftX = null, rightX = null;
                    // The colour change (9b): on from contact to the number's end, off before and after.
                    float colourOn = -1, colourOff = -1, goneAt = -1;
                    int colourBefore = 0, colourAfter = 0, topBad = 0;
                    void Frame9()
                    {
                        frames++;
                        Canvas.ForceUpdateCanvases(); // read as drawn (the frame of a Play is read before the canvas lays out)
                        if (ImpactObjects() > 0) glowFrames++;
                        if (_view.DebugPanelMotion(1).hit > 0.001f) hitGlow++;
                        var big = _view.DebugLpNumbers(1).Where(n => n.kind == "big").ToList();
                        foreach (var n in big)
                        {
                            if (Mathf.Abs(n.scale - 1) > 0.001f) scaled++;
                            if (numberAt is Vector2 a0 && (n.rect.position - a0).magnitude > 0.5f) { moved++; movedMost = Mathf.Max(movedMost, (n.rect.position - a0).magnitude); }
                            numberAt ??= n.rect.position;
                        }
                        var (band, words) = fx.DebugFinalBanner();
                        // Where it stands: no slide (the band's and its words' centres, x and y, constant on every frame it is up; JAK-192).
                        bool bandMoved = band.width > 0 && leftX is Vector2 x0 && (band.center - x0).magnitude > 0.5f;
                        bool wordsMoved = words.width > 0 && rightX is Vector2 x1 && (words.center - x1).magnitude > 0.5f;
                        if (band.width > 0) leftX ??= band.center;
                        if (words.width > 0) rightX ??= words.center;
                        if (bandMoved || wordsMoved)
                        {
                            stripsMoved++;
                            if (movedParts.Length == 0) movedParts = $" (band {Fmt(band)} from centre {leftX}, words {Fmt(words)} from {rightX}: {fx.DebugFinalBannerParts()})";
                        }
                        // "DIRECT ATTACK" (JAK-98 fix round): drawn at scale 1, no punch-in, under Reduced motion.
                        foreach (var t in root.GetComponentsInChildren<Text>(false))
                            if (t.text == "DIRECT ATTACK" && t.color.a > 0.01f)
                            {
                                directSeen++;
                                float k = 1;
                                for (var tr = t.transform; tr != null; tr = tr.parent) { k *= tr.localScale.x; if (tr.name == "BigText") break; }
                                if (Mathf.Abs(k - 1) > 0.001f) { directScaled++; directMost = Mathf.Abs(k - 1) > Mathf.Abs(directMost - 1) ? k : directMost; }
                            }
                        foreach (var t in root.GetComponentsInChildren<Text>(false))
                            if (t.text == "FINISHED" && t.color.a > 0.01f)
                            {
                                var holder = t.transform;
                                while (holder != null && holder.name != "BigText") holder = holder.parent;
                                if (holder != null && Mathf.Abs(holder.localScale.x - 1) > 0.001f) finishedScaled++;
                            }
                        if (lethal) return;
                        bool on = _view.DebugLpHitColour(1);
                        if (r.ContactAt < 0) { if (on) colourBefore++; return; }
                        if (big.Count == 0 && goneAt < 0 && Now() > r.ContactAt) goneAt = Now();
                        if (on && colourOn < 0) colourOn = Now();
                        if (!on && colourOn >= 0 && colourOff < 0) colourOff = Now();
                        if (on && colourOff >= 0) colourAfter++;
                        if (on)
                        {
                            var top = _view.DebugLpGradient(1).top;
                            var want = Ui.Hex("#FFE6CD");
                            if (Mathf.Abs(top.r - want.r) > 0.01f || Mathf.Abs(top.g - want.g) > 0.01f || Mathf.Abs(top.b - want.b) > 0.01f) topBad++;
                        }
                    }
                    // The strike, sampled every frame from the attack on.
                    {
                        int def = 1;
                        var mons = new[] { (0, 2, Mon(atkCode, amount)) };
                        _view.Render(StageBoard(4, 0, Battle, 8000, lp, monsters: mons), deferTurnDisplay: true);
                        var view = _view.ViewAt(0, Location.MZone, 2);
                        r.Home = view != null ? view.anchoredPosition : Vector2.zero;
                        r.Pose = Vector2.LerpUnclamped(r.Home, BoardView.PlayerSide(def), 0.8f);
                        r.Damage = amount;
                        r.StartedFrom = st.Started.Count;
                        r.PlayAt = Now();
                        fx.Play(new[] { AttackOf(0, Direct(1)) });
                        Frame9();
                        for (var until = Now() + 5; Now() < until;)
                        {
                            yield return null;
                            Note();
                            Frame9();
                            if (!fx.Busy) break;
                        }
                        _view.Render(StageBoard(4, 0, Battle, 8000, lp - amount, why1: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                        r.ContactAt = Now();
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 1, amount) });
                        r.View = fx.DebugStrikeAttacker ?? _view.ViewAt(0, Location.MZone, 2);
                        if (r.View != null) r.Path.Add((Now(), r.View.anchoredPosition));
                        Frame9();
                        yield return Follow(r, lethal ? 2.6f : 1.3f, Frame9);
                    }
                    var flashes = FlashesSince(r.PlayAt);
                    var shakes = ShakesSince(r.PlayAt);
                    string stop = JudgeStop(r, lethal ? 0.25f : HeStop(amount), 1, problems, $"{amount}{(lethal ? " lethal" : "")} stop");
                    string what = $"{amount}{(lethal ? " lethal" : "")}";
                    notes.Add($"{what}: {frames} frames, {flashes.Count} flashes, {shakes.Count} shakes, impact objects on {glowFrames}, HitGlow on {hitGlow}, number scaled on {scaled} and moved on {moved} (up to {movedMost:0.0} px), "
                              + $"banner moved on {stripsMoved}, FINISHED scaled on {finishedScaled}, DIRECT ATTACK seen on {directSeen} and scaled on {directScaled} (most {directMost:0.000}); stop {stop}");
                    if (directSeen == 0) problems.Add($"{what}: no DIRECT ATTACK seen (nothing to compare)");
                    if (directScaled > 0) problems.Add($"{what}: DIRECT ATTACK scaled on {directScaled} frames (up to {directMost:0.000})");
                    if (flashes.Count > 0) problems.Add($"{what}: flashes {Flashes(flashes)}");
                    if (shakes.Count > 0) problems.Add($"{what}: {shakes.Count} shakes");
                    if (glowFrames > 0) problems.Add($"{what}: the impact glow, burst or sparks on {glowFrames} frames");
                    if (hitGlow > 0) problems.Add($"{what}: HitGlow on {hitGlow} frames");
                    if (scaled > 0 || moved > 0) problems.Add($"{what}: the number scaled on {scaled}, moved on {moved} frames");
                    if (numberAt == null) problems.Add($"{what}: no number");
                    if (stripsMoved > 0) problems.Add($"{what}: the banner moved on {stripsMoved} frames{movedParts}");
                    if (lethal && leftX == null && rightX == null) problems.Add($"{what}: no banner seen");
                    if (finishedScaled > 0) problems.Add($"{what}: FINISHED scaled on {finishedScaled} frames");
                    if (!lethal)
                    {
                        float frame = Frame(), tol = Tol();
                        note9b = $"on at {colourOn - r.ContactAt:0.000} s, off at {colourOff - r.ContactAt:0.000} s, the number gone at {goneAt - r.ContactAt:0.000} s; on before contact {colourBefore}, after {colourAfter} frames, top off #FFE6CD on {topBad}";
                        if (colourOn < 0) problems9b.Add("never on");
                        else if (colourOn - r.ContactAt > frame + 0.001f) problems9b.Add($"on {colourOn - r.ContactAt:0.000} s after contact (want within a frame)");
                        if (colourOn >= 0 && colourOff < 0) problems9b.Add("never off");
                        if (colourOff >= 0 && goneAt >= 0 && Mathf.Abs(colourOff - goneAt) > frame + 0.001f) problems9b.Add($"off {colourOff - goneAt:0.000} s from the number's end");
                        if (colourOff >= 0 && Mathf.Abs(colourOff - r.ContactAt - 0.9f) > tol) problems9b.Add($"off at {colourOff - r.ContactAt:0.000} s (want 0.90 ± {tol:0.000})");
                        if (colourBefore > 0 || colourAfter > 0) problems9b.Add($"on {colourBefore} frames before contact, {colourAfter} after");
                        if (topBad > 0) problems9b.Add($"the digits' top not #FFE6CD on {topBad} frames");
                    }
                }
                Report($"HE-9a Reduced motion: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                Report($"HE-9b Reduced motion's LP colour on the 3000 hit: {note9b}" + (problems9b.Count > 0 ? ": " + string.Join("; ", problems9b) : ""), problems9b.Count == 0);
            }

            // ==== HE-10: the FINAL BLOW banner clear of the plates, the Banished piles, the turn ring and (developer layout) ======
            // Deck, GY and Extra (JAK-192; JAK-187's plates kept): 3 sizes, both layouts, a defeated plate and the other plate jolted
            // by a 3000 hit just before. Every frame the banner is up, what it draws (its bar and its clipped words, on screen)
            // against each of those as drawn that frame: at least 8 px clear, and inside the field.
            if (On("HE-10"))
            {
                Row();
                var problems = new List<string>();
                var notes = new List<string>();
                int measured = 0;
                float half = 0.5f * HeHold(2400, 4, true);
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720), (1280, 800) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        yield return UseLayout(dev);
                        string where = $"{w}x{h} {(dev ? "dev" : "play")}";
                        yield return Begin(4, 1, Main1, 2400, 8000);
                        // The other plate jolting as the lethal batch plays.
                        _view.Render(StageBoard(4, 1, Main1, 2400, 5000, why1: LpChange.Effect), deferTurnDisplay: true);
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 3000) });
                        for (int k = 0; k < 3; k++) { yield return null; Note(); }
                        _view.Render(StageBoard(4, 1, Main1, 0, 5000, why0: LpChange.Effect), deferTurnDisplay: true);
                        int s0 = st.Started.Count;
                        float t0 = Now();
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400) });
                        yield return Until(() => StartedAt(s0, "finalblow-banner") >= 0, 2);
                        float bs = StartedAt(s0, "finalblow-banner");
                        if (bs < 0) { problems.Add($"{where}: no Started(\"finalblow-banner\")"); yield return Wait(2.2f); continue; }
                        measured++;
                        int up = 0;
                        bool shot = w != 1920;
                        var worst = new Dictionary<string, float>();
                        Rect seen = default;
                        string parts = "";
                        for (var until = bs + 3f; Now() < until;)
                        {
                            Canvas.ForceUpdateCanvases();
                            var (drawn, _) = fx.DebugFinalBanner();
                            if (drawn.width <= 0) { if (up > 0) break; yield return null; Note(); continue; }
                            up++;
                            if (seen.width < drawn.width) parts = fx.DebugFinalBannerParts();
                            seen = drawn;
                            foreach (var (what, rect) in _view.DebugTrayObstacles())
                            {
                                string kind = what.TrimEnd('0', '1');
                                bool counts = kind is "plate" or "Banished" or "phase ring" || dev && kind is "Deck" or "GY" or "Extra";
                                if (!counts) continue;
                                float g = Gap(drawn, rect);
                                if (!worst.TryGetValue(what, out var least) || g < least) worst[what] = g;
                            }
                            var field = _view.DebugFieldRect;
                            if (drawn.xMin < field.xMin - 1 || drawn.xMax > field.xMax + 1 || drawn.yMin < field.yMin - 1 || drawn.yMax > field.yMax + 1)
                            {
                                if (!worst.ContainsKey("outside the field")) problems.Add($"{where}: the banner {Fmt(drawn)} outside the field {Fmt(field)}");
                                worst["outside the field"] = 0;
                            }
                            if (!shot && Now() >= bs + half)
                            {
                                shot = true;
                                yield return Shot($"hit-banner-{(dev ? "dev" : "play")}-1920x1080");
                                continue;
                            }
                            yield return null;
                            Note();
                        }
                        if (up == 0) { problems.Add($"{where}: no banner drawn"); continue; }
                        foreach (var name in new[] { "plate0", "plate1", "Banished0", "Banished1", "phase ring" })
                            if (!worst.ContainsKey(name)) problems.Add($"{where}: no {name} on the board to measure against");
                        if (dev) foreach (var name in new[] { "Deck0", "Deck1", "GY0", "GY1", "Extra0", "Extra1" })
                            if (!worst.ContainsKey(name)) problems.Add($"{where}: no {name} on the board to measure against");
                        foreach (var kv in worst.Where(kv => kv.Key != "outside the field" && kv.Value < 8 - 0.05f))
                            problems.Add($"{where}: the banner {Fmt(seen)} {kv.Value:0.0} px from {kv.Key} (want >= 8)");
                        Debug.Log($"board check: note HE-10 {where}: the banner's parts at its widest: {parts}");
                        notes.Add($"{where} banner {Fmt(seen)} up {up} frames, clear by: " + string.Join(" ", worst.Where(kv => kv.Key != "outside the field").OrderBy(kv => kv.Key).Select(kv => $"{kv.Key} {kv.Value:0}")));
                        yield return Wait(Mathf.Max(0.3f, 2.4f - (Now() - t0)));
                    }
                }
                yield return UseLayout(false);
                // The hand-over (JAK-192): the banner is gone before FINISHED shows. Every frame from the banner's start to FINISHED's
                // end, Bold, Gentle and Reduced at 1920x1080 and 1280x720: never the bar (its drawn alpha) and FINISHED's glyphs
                // both above 0.05. Shots (Bold): the first frame FINISHED is drawn, and FINISHED fully up (alpha 1, its pop done).
                int handed = 0;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle, DefeatLook.Reduced })
                    {
                        Row(look);
                        string where = $"{w}x{h} {look}";
                        yield return Begin(4, 1, Main1, 2400, 8000);
                        _view.Render(StageBoard(4, 1, Main1, 0, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                        int s0 = st.Started.Count;
                        float t0 = Now();
                        fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400) });
                        yield return Until(() => StartedAt(s0, "finalblow-banner") >= 0, 2);
                        float bs = StartedAt(s0, "finalblow-banner");
                        if (bs < 0) { problems.Add($"{where}: no Started(\"finalblow-banner\")"); yield return Wait(2.2f); continue; }
                        int both = 0, barFrames = 0, finFrames = 0;
                        float lastBar = -1, firstFin = -1, fullAt = -1;
                        string firstBoth = "";
                        bool shotHand = look != DefeatLook.Bold, shotFull = look != DefeatLook.Bold;
                        for (var until = bs + 4f; Now() < until;)
                        {
                            Canvas.ForceUpdateCanvases();
                            var (bar, fin, finDrawn, _) = fx.DebugBannerHandOver();
                            if (bar > 0.05f) { barFrames++; lastBar = Now(); }
                            if (fin > 0.05f) { finFrames++; if (firstFin < 0) firstFin = Now(); }
                            if (bar > 0.05f && fin > 0.05f && both++ == 0) firstBoth = $"bar {bar:0.00} and FINISHED {fin:0.00} {Fmt(finDrawn)} at {Now() - bs:0.000} s";
                            if (firstFin >= 0 && fin <= 0.05f && finFrames > 0 && Now() > firstFin + 0.3f) break; // FINISHED is over
                            if (!shotHand && fin > 0.05f)
                            {
                                shotHand = true;
                                yield return Shot($"hit-handover-{w}x{h}");
                                continue;
                            }
                            if (fin >= 0.99f && fullAt < 0) fullAt = Now();
                            // Its pop (1.6 to 1) ends at a quarter of its time: 0.2 of the banner's, about a third of the banner's start to here.
                            if (!shotFull && fullAt >= 0 && Now() >= firstFin + 0.35f * (firstFin - bs))
                            {
                                shotFull = true;
                                yield return Shot($"hit-finished-{w}x{h}");
                                continue;
                            }
                            yield return null;
                            Note();
                        }
                        handed++;
                        notes.Add($"hand-over {where}: bar seen to {lastBar - bs:0.000} s, FINISHED from {firstFin - bs:0.000} s ({(firstFin - lastBar) * 1000:0} ms between), both on {both} frames");
                        if (barFrames == 0 || finFrames == 0) problems.Add($"hand-over {where}: bar on {barFrames} frames, FINISHED on {finFrames}: nothing to measure");
                        if (both > 0) problems.Add($"hand-over {where}: the banner and FINISHED both drawn on {both} frames ({firstBoth})");
                        if (!shotFull && look == DefeatLook.Bold) problems.Add($"hand-over {where}: FINISHED never fully up");
                        yield return Wait(Mathf.Max(0.3f, 2.4f - (Now() - t0)));
                    }
                }
                // DIRECT ATTACK and the banner (JAK-192's second fix round): a lethal 2400 direct attack, Bold, Gentle and Reduced at
                // 1920x1080 and 1280x720, every frame from the attack to the banner's end: never DIRECT ATTACK's alpha and the bar's
                // both above 0.05 (the banner's start cuts a DIRECT ATTACK still showing).
                int directCases = 0;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle, DefeatLook.Reduced })
                    {
                        Row(look);
                        string where = $"{w}x{h} {look}";
                        yield return Begin(4, 0, Battle, 8000, 2400, (0, 2, Mon(atkCode, 2400)));
                        int both = 0, directFrames = 0, barFrames = 0;
                        float lastDirect = -1, firstBar = -1, mostBoth = 0;
                        string firstBoth = "";
                        void Watch()
                        {
                            Canvas.ForceUpdateCanvases();
                            var (bar, _, _, direct) = fx.DebugBannerHandOver();
                            if (direct > 0.05f) { directFrames++; lastDirect = Now(); }
                            if (bar > 0.05f) { barFrames++; if (firstBar < 0) firstBar = Now(); }
                            if (direct > 0.05f && bar > 0.05f)
                            {
                                mostBoth = Mathf.Max(mostBoth, Mathf.Min(direct, bar));
                                if (both++ == 0) firstBoth = $"DIRECT ATTACK {direct:0.00} and the bar {bar:0.00} on the bar's frame {barFrames}";
                            }
                        }
                        var r = new HitStrike();
                        var strike = Strike(r, 0, 2400, 2400, 2400);
                        while (strike.MoveNext()) { yield return strike.Current; Watch(); }
                        for (var until = Now() + 2.6f; Now() < until;) { yield return null; Note(); Watch(); }
                        directCases++;
                        notes.Add($"DIRECT ATTACK {where}: seen on {directFrames} frames, last {(firstBar >= 0 && lastDirect >= 0 ? $"{(firstBar - lastDirect) * 1000:0} ms before the bar" : "-")}, the bar on {barFrames}, both on {both}");
                        if (r.Problem.Length > 0) problems.Add($"DIRECT ATTACK {where}: {r.Problem}");
                        if (directFrames == 0 || barFrames == 0) problems.Add($"DIRECT ATTACK {where}: DIRECT ATTACK on {directFrames} frames, the bar on {barFrames}: nothing to measure");
                        if (both > 0) problems.Add($"DIRECT ATTACK {where}: DIRECT ATTACK and the banner both drawn on {both} frames, both up to {mostBoth:0.00} ({firstBoth})");
                        yield return Wait(0.5f);
                    }
                }
                Row();
                yield return Resize(1920, 1080);
                Report($"HE-10 the FINAL BLOW banner clear of the plates, Banished piles, turn ring (and dev Deck, GY, Extra), every frame it is up, in px, gone before FINISHED, never with DIRECT ATTACK: {string.Join("; ", notes)}"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0 && measured == 6 && handed == 6 && directCases == 6);
            }

            // ==== HE-11: Tempo: the stops at 0.5 and 16 events a second; Tempo 0; Fx.Clear while a strike is pending ==================
            if (On("HE-11"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (float tempo in new[] { 0.5f, T16 })
                    foreach (var (amount, lethal) in new[] { (3000, false), (2400, true) })
                    {
                        Row(DefeatLook.Bold, tempo);
                        var r = new HitStrike();
                        int lp = lethal ? amount : 8000;
                        yield return Begin(4, 0, Battle, 8000, lp, (0, 2, Mon(atkCode, amount)));
                        yield return Strike(r, 0, amount, lp, amount);
                        float want = lethal ? 0.25f * HeScale(tempo) : HeStop(amount) * tempo;
                        yield return Follow(r, want + 0.252f * tempo + 0.4f);
                        string what = $"T {tempo:0.000} {amount}{(lethal ? " lethal" : "")}";
                        notes.Add($"{what}: want {want:0.000}, {JudgeStop(r, want, tempo, problems, what)}");
                        yield return Wait(lethal ? 2.2f * HeScale(tempo) : 0.5f);
                    }
                // Tempo 0: an attack and its damage: no stop, no strike pending, no flash.
                {
                    Row(DefeatLook.Bold, 0);
                    yield return Begin(4, 0, Battle, 8000, 8000, (0, 2, Mon(atkCode, 3000)));
                    float t0 = Now();
                    var mons = new[] { (0, 2, Mon(atkCode, 3000)) };
                    _view.Render(StageBoard(4, 0, Battle, 8000, 8000, monsters: mons), deferTurnDisplay: true);
                    fx.Play(new[] { AttackOf(0, Direct(1)) });
                    bool pending = fx.StrikePending;
                    yield return null;
                    Note();
                    pending |= fx.StrikePending;
                    _view.Render(StageBoard(4, 0, Battle, 8000, 5000, why1: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 3000) });
                    pending |= fx.StrikePending;
                    for (int i = 0; i < 20; i++) { yield return null; Note(); pending |= fx.StrikePending; }
                    int stops = StopsSince(t0).Count, flashes = FlashesSince(t0).Count;
                    notes.Add($"T 0: {stops} stops, StrikePending {(pending ? "seen" : "never")}, {flashes} flashes");
                    if (stops > 0 || pending || flashes > 0) problems.Add($"T 0: {stops} stops, StrikePending {(pending ? "seen" : "never")}, {flashes} flashes (want none)");
                }
                // Fx.Clear while the strike waits for its damage: StrikePending false and the attacker home on that frame.
                {
                    Row();
                    var r = new HitStrike();
                    yield return Begin(4, 0, Battle, 8000, 8000, (0, 2, Mon(atkCode, 3000)));
                    yield return Strike(r, 0, 3000, 8000, 3000, stopAtImpact: true);
                    bool before = fx.StrikePending;
                    var held = fx.DebugStrikeAttacker ?? _view.ViewAt(0, Location.MZone, 2);
                    fx.Clear();
                    bool after = fx.StrikePending;
                    var view = held != null ? held : _view.ViewAt(0, Location.MZone, 2);
                    float off = view != null ? (view.anchoredPosition - r.Home).magnitude : -1;
                    notes.Add($"Clear: StrikePending {before} before, {after} after, the attacker {off:0.0} units from home");
                    if (r.ImpactAt < 0) problems.Add("Clear: no impact seen");
                    if (!before) problems.Add("Clear: StrikePending false before the Clear (nothing to test)");
                    if (after) problems.Add("Clear: StrikePending still true");
                    if (off < 0 || off > 0.5f) problems.Add($"Clear: the attacker {off:0.0} units from home");
                    yield return Wait(0.4f);
                }
                Report($"HE-11 Tempo: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-12: the hooks at contact and the hold's end; the results wait for the hold ======================================
            if (On("HE-12"))
            {
                Row();
                var problems = new List<string>();
                var notes = new List<string>();
                // A 1000 battle hit.
                {
                    int n0 = st.Landed.Count;
                    var r = new HitStrike();
                    yield return Begin(4, 0, Battle, 8000, 8000, (0, 2, Mon(atkCode, 1000)));
                    yield return Strike(r, 0, 1000, 8000, 1000);
                    yield return Wait(0.8f);
                    var hits = st.Landed.Skip(n0).ToList();
                    float frame = Frame();
                    notes.Add($"1000: {hits.Count} HitLanded" + (hits.Count > 0 ? $" at {hits[0].hit.At - r.ContactAt:0.000} s (heard {hits[0].heard - r.ContactAt:0.000}), stop {hits[0].hit.Stop:0.000}" : ""));
                    if (hits.Count != 1) problems.Add($"1000: {hits.Count} HitLanded (want 1)");
                    else
                    {
                        var h = hits[0].hit;
                        if (Mathf.Abs(h.At - r.ContactAt) > frame + 0.001f || Mathf.Abs(hits[0].heard - r.ContactAt) > frame + 0.001f) problems.Add($"1000: HitLanded at {h.At - r.ContactAt:0.000} s, heard {hits[0].heard - r.ContactAt:0.000} s from contact");
                        if (Mathf.Abs(h.Stop - HeStop(1000)) > 0.002f) problems.Add($"1000: Stop {h.Stop:0.000} (want {HeStop(1000):0.000})");
                        if (h.Lethal || h.Amount != 1000 || h.Seat != 1) problems.Add($"1000: seat {h.Seat}, amount {h.Amount}, lethal {h.Lethal}");
                    }
                }
                // A lethal 2400 battle hit.
                {
                    int n0 = st.Landed.Count, p0 = st.Plans.Count, e0 = st.HoldEnded.Count;
                    var r = new HitStrike();
                    yield return Begin(4, 0, Battle, 8000, 2400, (0, 2, Mon(atkCode, 2400)));
                    yield return Strike(r, 0, 2400, 2400, 2400);
                    float dueIn = ResultsDueIn(Now()), askedAt = Now();
                    float busyOff = -1, bannerEnd = -1;
                    for (var until = Now() + 4; Now() < until;)
                    {
                        yield return null;
                        Note();
                        if (busyOff < 0 && !fx.Busy) busyOff = Now();
                        float bs = StartedAt(r.StartedFrom, "finalblow-banner");
                        if (bs >= 0 && bannerEnd < 0 && Now() > bs + 0.05f)
                        {
                            if (!fx.DebugFinalBannerUp) bannerEnd = Now(); // (its time: drawn to 0.6 of it, JAK-192)
                        }
                        if (busyOff >= 0 && bannerEnd >= 0 && st.HoldEnded.Count > e0) break;
                    }
                    float bannerStart = StartedAt(r.StartedFrom, "finalblow-banner");
                    var hits = st.Landed.Skip(n0).ToList();
                    var plans = st.Plans.Skip(p0).ToList();
                    var ends = st.HoldEnded.Skip(e0).ToList();
                    float frame = Frame(), tol = Tol();
                    notes.Add($"lethal 2400: {hits.Count} HitLanded, {plans.Count} FinalBlowPlanned, {ends.Count} FinalBlowHoldEnded; observed banner {bannerStart - r.ContactAt:0.000}-{bannerEnd - r.ContactAt:0.000} s, hold end {busyOff - r.ContactAt:0.000} s"
                              + (plans.Count > 0 ? $"; planned banner {plans[0].plan.BannerStart - r.ContactAt:0.000}-{plans[0].plan.BannerEnd - r.ContactAt:0.000} s, hold end {plans[0].plan.HoldEnd - r.ContactAt:0.000} s" : "")
                              + (ends.Count > 0 ? $"; hold end heard at {ends[0].heard - r.ContactAt:0.000} s" : "") + $"; ResultsDueIn {dueIn:0.000} s");
                    if (hits.Count != 1) problems.Add($"lethal: {hits.Count} HitLanded (want 1)");
                    else
                    {
                        var h = hits[0].hit;
                        if (Mathf.Abs(h.At - r.ContactAt) > frame + 0.001f) problems.Add($"lethal: HitLanded at {h.At - r.ContactAt:0.000} s from contact");
                        if (!h.Lethal || Mathf.Abs(h.Stop - 0.25f) > 0.002f) problems.Add($"lethal: HitLanded lethal {h.Lethal}, Stop {h.Stop:0.000} (want true, 0.250)");
                    }
                    if (plans.Count != 1) problems.Add($"lethal: {plans.Count} FinalBlowPlanned (want 1)");
                    else
                    {
                        var pl = plans[0].plan;
                        if (bannerStart < 0 || Mathf.Abs(pl.BannerStart - bannerStart) > tol) problems.Add($"lethal: planned banner start {pl.BannerStart - r.ContactAt:0.000} s, observed {bannerStart - r.ContactAt:0.000} s");
                        if (bannerEnd < 0 || Mathf.Abs(pl.BannerEnd - bannerEnd) > tol) problems.Add($"lethal: planned banner end {pl.BannerEnd - r.ContactAt:0.000} s, observed {bannerEnd - r.ContactAt:0.000} s");
                        if (busyOff < 0 || Mathf.Abs(pl.HoldEnd - busyOff) > tol) problems.Add($"lethal: planned hold end {pl.HoldEnd - r.ContactAt:0.000} s, observed {busyOff - r.ContactAt:0.000} s");
                        if (ends.Count != 1 || Mathf.Abs(ends[0].heard - pl.HoldEnd) > tol) problems.Add($"lethal: {ends.Count} FinalBlowHoldEnded" + (ends.Count > 0 ? $" at {ends[0].heard - pl.HoldEnd:0.000} s from the planned hold end" : ""));
                        float wantDue = Mathf.Min(4.6f, Mathf.Max(2.0f, pl.HoldEnd - askedAt + 0.3f));
                        if (Mathf.Abs(dueIn - wantDue) > 0.02f) problems.Add($"lethal: ResultsDueIn {dueIn:0.000} s (want {wantDue:0.000} ± 0.02)");
                    }
                    if (plans.Count == 0 && ends.Count == 0 && Mathf.Abs(dueIn - 2.0f) <= 0.02f && busyOff >= 0)
                    {
                        // No plan to read: the rule against the observed hold.
                        float wantDue = Mathf.Min(4.6f, Mathf.Max(2.0f, busyOff - askedAt + 0.3f));
                        if (Mathf.Abs(dueIn - wantDue) > 0.02f + tol) problems.Add($"lethal: ResultsDueIn {dueIn:0.000} s (want {wantDue:0.000} from the observed hold)");
                    }
                    yield return Wait(0.6f);
                }
                Report($"HE-12 the hooks and the results: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-13: the LP roll and the jolt start at contact (a 0.6 s spotlight, then a 2000 Damage on seat 1) ===================
            if (On("HE-13"))
            {
                Row();
                var problems = new List<string>();
                var activate = new DuelEvent { Kind = DuelEventKind.Activate, Code = defCode, Player = 1, From = new CardRef(defCode, 1, Location.MZone, 3), ChainLink = 1 };
                // The spotlight's first showing of a card is longer (1.05 s): show it once first, so the row's is 0.6 s.
                yield return Begin(4, 1, Main1, 8000, 8000, (1, 3, Mon(defCode, 1000)));
                fx.Play(new[] { activate });
                yield return Until(() => !fx.Busy, 3);
                yield return Begin(4, 1, Main1, 8000, 8000, (1, 3, Mon(defCode, 1000)));
                yield return null;
                var home = _view.DebugPanelMotion(1);
                _view.Render(StageBoard(4, 1, Main1, 8000, 6000, why1: LpChange.Effect, monsters: new[] { (1, 3, Mon(defCode, 1000)) }), deferTurnDisplay: true);
                float t0 = Now(), contact = -1;
                int changed = 0, jolted = 0, frames = 0;
                string firstBad = "";
                fx.Play(new[] { activate, Hit(DuelEventKind.Damage, 1, 2000) });
                for (var until = t0 + 3; Now() < until && contact < 0;)
                {
                    if (BigUp(1)) { contact = Now(); break; }
                    frames++;
                    int shown = ShownLp(1);
                    var m = _view.DebugPanelMotion(1);
                    if (shown != 8000 && changed++ == 0) firstBad = $"LP shown {shown} at {Now() - t0:0.000} s";
                    if ((m.hit > 0.001f || (m.plateAt - home.plateAt).magnitude > 0.01f || Mathf.Abs(m.lpScale - home.lpScale) > 0.001f) && jolted++ == 0)
                        firstBad += $" jolt (glow {m.hit:0.00}, plate {(m.plateAt - home.plateAt).magnitude:0.0}, scale {m.lpScale:0.000}) at {Now() - t0:0.000} s";
                    yield return null;
                    Note();
                }
                float rollAt = _view.DebugRollStartedAt(1), frame = Frame();
                yield return Wait(1.2f);
                int end = ShownLp(1);
                if (contact < 0) problems.Add("no damage number");
                if (changed > 0 || jolted > 0) problems.Add($"before contact: LP shown changed on {changed} frames, the jolt on {jolted} ({firstBad})");
                if (contact >= 0 && (rollAt < 0 || Mathf.Abs(rollAt - contact) > frame + 0.001f)) problems.Add($"the roll started {(rollAt < 0 ? "never" : $"{rollAt - contact:0.000} s from contact")}");
                if (end != 6000) problems.Add($"LP shown {end} at the end (want 6000)");
                Report($"HE-13 the roll at contact: contact {contact - t0:0.000} s after the batch began, {frames} frames before it, the roll started at {rollAt - contact:0.000} s from contact, LP shown {end} at the end"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0 && frames >= 10);
            }

            // ==== HE-15: what -fxshots reads: HitLanded heard before Started("hit-small"/"hit-large"), carrying that hit's own stop ====
            // (FxShots times its hit shots at Started + 0.5 x the last HitLanded's Stop: a HitLanded after the Started, or another
            // hit's, puts the shot off the stop.) A 500 battle hit, then a 3000 one, at Tempo 1 and at 16 events a second.
            if (On("HE-15"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (float tempo in new[] { 1f, T16 })
                    foreach (var (amount, kind) in new[] { (500, "hit-small"), (3000, "hit-large") })
                    {
                        Row(DefeatLook.Bold, tempo);
                        var r = new HitStrike();
                        yield return Begin(4, 0, Battle, 8000, 8000, (0, 2, Mon(atkCode, amount)));
                        int q0 = st.Seq.Count, l0 = st.Landed.Count;
                        yield return Strike(r, 0, amount, 8000, amount);
                        yield return Wait(0.6f);
                        var seq = st.Seq.Skip(q0).ToList();
                        int si = seq.IndexOf("S:" + kind), li = seq.IndexOf("L:" + amount);
                        var hit = st.Landed.Skip(l0).Select(x => x.hit).FirstOrDefault(h => h.Amount == amount);
                        float want = HeStop(amount) * tempo;
                        string what = $"T {tempo:0.000} {amount}";
                        notes.Add($"{what}: {string.Join(" ", seq.Where(x => x == "S:" + kind || x.StartsWith("L:") || x == "S:impact" || x == "S:damage"))}, stop {hit.Stop:0.000} (want {want:0.000})");
                        if (si < 0) problems.Add($"{what}: no Started(\"{kind}\")");
                        if (li < 0) problems.Add($"{what}: no HitLanded");
                        if (si >= 0 && li >= 0 && li > si) problems.Add($"{what}: HitLanded heard after Started(\"{kind}\") (-fxshots would read the last hit's stop)");
                        if (li >= 0 && Mathf.Abs(hit.Stop - want) > 0.002f) problems.Add($"{what}: HitLanded's stop {hit.Stop:0.000} s (want {want:0.000})");
                    }
                // JAK-192: the final blow's moments in time order, as -fxshots queues them: "finalblow-stop" (0.12 x s on) before
                // "defeat" (0.45 x s on).
                {
                    Row();
                    yield return Begin(4, 1, Main1, 2400, 8000);
                    _view.Render(StageBoard(4, 1, Main1, 0, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                    int q0 = st.Seq.Count;
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2400) });
                    yield return Wait(0.3f);
                    var seq = st.Seq.Skip(q0).ToList();
                    int stop = seq.IndexOf("S:finalblow-stop"), defeat = seq.IndexOf("S:defeat");
                    notes.Add($"lethal 2400: finalblow-stop heard {(stop >= 0 ? "#" + stop : "never")}, defeat {(defeat >= 0 ? "#" + defeat : "never")}");
                    if (stop < 0 || defeat < 0) problems.Add("lethal 2400: finalblow-stop or defeat never heard");
                    else if (stop > defeat) problems.Add("lethal 2400: finalblow-stop heard after defeat (-fxshots would take it late)");
                    yield return Wait(2.2f);
                }
                Report($"HE-15 what -fxshots reads: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-16: an attack and its damage in ONE batch ([Attack, Damage]; A's fix 2): the impact never after the number, ====
            // one stop, the attacker held then home as after any stop, no strike left pending, and the next batch leaves it home.
            if (On("HE-16"))
            {
                Row();
                var problems = new List<string>();
                var r = new HitStrike { Attacker = 0, Defender = 1, Damage = 2000 };
                var mons = new[] { (0, 2, Mon(atkCode, 2000)) };
                yield return Begin(4, 0, Battle, 8000, 8000, mons);
                RectTransform? V16() { var a = fx.DebugStrikeAttacker; if (a != null) return a; var b = _view.ViewAt(0, Location.MZone, 2); return b != null ? b : null; }
                var view = V16();
                bool viewFound = view != null; // (taken now: a redraw below destroys this view, and Unity's == then says null)
                if (view == null) problems.Add("no attacker on the board");
                else
                {
                    r.Home = view.anchoredPosition;
                    r.Pose = Vector2.LerpUnclamped(r.Home, BoardView.PlayerSide(1), 0.8f);
                    _view.Render(StageBoard(4, 0, Battle, 8000, 6000, why1: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                    r.StartedFrom = st.Started.Count;
                    r.PlayAt = Now();
                    fx.Play(new[] { AttackOf(0, Direct(1)), Hit(DuelEventKind.Damage, 1, 2000) });
                    bool pendingAfter = false;
                    for (var until = Now() + 4; Now() < until;)
                    {
                        yield return null;
                        Note();
                        var v = V16();
                        if (v != null) r.Path.Add((Now(), v.anchoredPosition));
                        if (r.ImpactAt < 0) r.ImpactAt = StartedAt(r.StartedFrom, "impact");
                        if (r.FirstNumberAt < 0 && BigUp(1)) r.FirstNumberAt = Now();
                        if (!fx.Busy && r.FirstNumberAt >= 0) break;
                    }
                    pendingAfter = fx.StrikePending;
                    yield return Wait(0.4f);
                    // The next batch (an effect's 300 on seat 1): the attacker stays home on every frame.
                    _view.Render(StageBoard(4, 0, Battle, 8000, 5700, why1: LpChange.Effect, monsters: mons), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 300) });
                    int offHome = 0;
                    float worst = 0;
                    for (var until = Now() + 0.7f; Now() < until;)
                    {
                        yield return null;
                        Note();
                        var v = V16();
                        float d = v != null ? (v.anchoredPosition - r.Home).magnitude : 0;
                        if (d > 0.5f) { offHome++; worst = Mathf.Max(worst, d); }
                    }
                    float frame = Frame();
                    r.ContactAt = r.FirstNumberAt;
                    int stops = StopsSince(r.PlayAt).Count(x => x.amount == 2000);
                    var judge = new List<string>();
                    string path = r.ContactAt >= 0 ? HeJudgeReturn(r.Path, r.ContactAt, r.Pose, r.Home, HeStop(2000), 1, frame, Tol(), judge, "the strike") : "";
                    problems.AddRange(judge);
                    if (r.ImpactAt < 0) problems.Add("no impact");
                    if (r.FirstNumberAt < 0) problems.Add("no number");
                    if (r.ImpactAt >= 0 && r.FirstNumberAt >= 0 && r.ImpactAt > r.FirstNumberAt + 0.001f) problems.Add($"the impact {r.ImpactAt - r.FirstNumberAt:0.000} s after the number");
                    // HE-2a's bound (spec 6.1): the number within a frame + 0.02 s of the impact, never before it.
                    if (r.ImpactAt >= 0 && r.FirstNumberAt >= 0 && r.FirstNumberAt - r.ImpactAt > frame + 0.02f) problems.Add($"the number {r.FirstNumberAt - r.ImpactAt:0.000} s after the impact (want within {frame + 0.02f:0.000})");
                    if (stops != 1) problems.Add($"{stops} stops logged (want 1)");
                    if (pendingAfter) problems.Add("StrikePending after the batch");
                    if (offHome > 0) problems.Add($"the next batch moved the attacker off home on {offHome} frames (up to {worst:0.0} units)");
                    Report($"HE-16 [Attack, Damage] in one batch: impact {r.ImpactAt - r.PlayAt:0.000} s, number {r.FirstNumberAt - r.PlayAt:0.000} s after the batch, {stops} stops, {path}, StrikePending after {pendingAfter}, next batch off home on {offHome} frames"
                           + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                }
                if (!viewFound) Report("HE-16 [Attack, Damage] in one batch: " + string.Join("; ", problems), false);
                yield return Wait(0.3f);
            }

            // ==== HE-17: Play at Tempo 0 while an impact or a contact is due (A's fix 3): nothing of theirs left drawn ===============
            // (a) the strike's impact glow, burst and sparks alive, then the damage batch at Tempo 0; (b) a batch of two hits, the
            // second's contact (and its flash) still due, then a batch at Tempo 0. Two frames later: no Flash, Impact, Burst or Spark.
            if (On("HE-17"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                int Leftover() => root.GetComponentsInChildren<Graphic>(false).Count(g => g.name is "Flash" or "Impact" or "Burst" or "Spark");
                {
                    Row();
                    var r = new HitStrike();
                    yield return Begin(4, 1, Battle, 8000, 8000, (1, 2, Mon(atkCode, 3000)));
                    yield return Strike(r, 1, 3000, 8000, 3000, stopAtImpact: true);
                    int alive = Leftover();
                    SetTempo(0);
                    _view.Render(StageBoard(4, 1, Battle, 5000, 8000, why0: LpChange.Battle, monsters: new[] { (1, 2, Mon(atkCode, 3000)) }), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 3000) });
                    yield return null; yield return null; Note();
                    int left = Leftover();
                    notes.Add($"(a) at the impact: {alive} drawn; two frames after the Tempo 0 batch: {left}");
                    if (alive == 0) problems.Add("(a) nothing drawn at the impact (nothing to compare)");
                    if (left > 0) problems.Add($"(a) {left} left drawn");
                }
                {
                    Row();
                    yield return Begin(4, 1, Main1, 8000, 8000);
                    _view.Render(StageBoard(4, 1, Main1, 4500, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 500), Hit(DuelEventKind.Damage, 0, 3000) });
                    yield return Wait(0.2f);
                    int flashes0 = FlashesSince(0).Count;
                    SetTempo(0);
                    fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.AttackOver } });
                    yield return null; yield return null; Note();
                    int left = Leftover();
                    notes.Add($"(b) two frames after the Tempo 0 batch: {left} drawn");
                    if (left > 0) problems.Add($"(b) {left} left drawn");
                }
                SetTempo(1);
                Report($"HE-17 Play at Tempo 0 with an impact or a contact due: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                yield return Wait(0.5f);
            }

            // ==== HE-18: a stat change's label on its card's picture (JAK-192), Bold, Gentle and Reduced =============================
            // An attacker drawn at 3000 ATK, then at 2400 (its label "-600 ATK" shows), then its attack. Four cards: your Main Monster
            // Zone 2 attacking directly (lethal: DIRECT ATTACK, the banner, FINISHED), your Extra Monster Zone card into a monster
            // (it leans), the opponent's zone 2 directly (lethal), the opponent's Extra Monster Zone card into a monster; then a
            // Defense Position (sideways) card and a card whose ATK and DEF both change (two rows, into a monster), Bold. Every frame
            // from the label's birth (the "floater" hook, as the redraw makes it) to its end, as the quads drawn on screen: inside
            // the card's picture (all four sides), clear of its name bar and its stat line (the Large plate and the face's text
            // box), never under DIRECT ATTACK, the banner or FINISHED where they meet (draw order); riding the card (its centre in
            // the picture's own coordinates stays put, under 1.5 px); turned with the card (its angle the card's, reduced to within
            // 45 degrees, ± 1); never under LabelFloorPx on screen. Measured, not enforced: frames a white flash or the impact's
            // glow is up behind it (Bold). 1920x1080 and 1280x720. Then the card's view goes away mid-label, and another card is
            // summoned into its zone: the label's centre moves under 2 units. Last, the developer layout at 1280x720 (its smallest
            // cards): the label's size and any spill, reported.
            if (On("HE-18"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                int cases = 0, gone = 0;
                FieldCard MonD(uint code, int atk, int def, uint position = 0x1)
                {
                    var m = Mon(code, atk, position);
                    m.Defense = def;
                    return m;
                }
                // What a case is: the card (seat, zone), its attack (none, direct, into a monster), its look, and the labels
                // it must show.
                var kinds = new List<(int seat, int zone, int attack, DefeatLook look, string kind)>();
                foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle, DefeatLook.Reduced })
                    foreach (var (seat, zone, attack) in new[] { (0, 2, 1), (0, 5, 2), (1, 2, 1), (1, 5, 2) })
                        kinds.Add((seat, zone, attack, look, "plain"));
                kinds.Add((0, 1, 0, DefeatLook.Bold, "sideways"));
                kinds.Add((0, 2, 2, DefeatLook.Bold, "two rows"));
                string Q(Vector2[] q) => string.Join(" ", q.Select(pt => $"({pt.x:0},{pt.y:0})"));
                static bool QuadInside(Vector2[] outer, Vector2[] inner, float tol, out float spill)
                {
                    // Each corner of `inner` against each edge of the convex quad `outer` (either winding).
                    spill = 0;
                    float sign = 0;
                    for (int i = 0; i < 4; i++) { var e = outer[(i + 1) % 4] - outer[i]; var f = outer[(i + 2) % 4] - outer[(i + 1) % 4]; sign += e.x * f.y - e.y * f.x; }
                    sign = Mathf.Sign(sign);
                    for (int i = 0; i < 4; i++)
                    {
                        var a = outer[i];
                        var e = outer[(i + 1) % 4] - a;
                        float len = e.magnitude;
                        foreach (var p in inner)
                        {
                            float d = sign * (e.x * (p.y - a.y) - e.y * (p.x - a.x)) / Mathf.Max(0.0001f, len); // > 0 inside
                            spill = Mathf.Max(spill, -d);
                        }
                    }
                    return spill <= tol;
                }
                static float AngleOf(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                static float ReduceAngle(float a) => a - 180f * Mathf.Round(a / 180f);
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (var (seat, zone, attack, look, kind) in kinds)
                    {
                        Row(look);
                        string what = $"{w}x{h} {look} seat {seat} {(zone >= 5 ? "EMZ" : $"zone {zone}")} {(kind != "plain" ? kind + " " : "")}{(attack == 0 ? "standing" : attack == 1 ? "direct" : "into a monster")}";
                        int def = 1 - seat, lpDef = attack == 1 ? 2400 : 8000;
                        int lp0 = def == 0 ? lpDef : 8000, lp1 = def == 1 ? lpDef : 8000;
                        bool two = kind == "two rows";
                        uint pos = kind == "sideways" ? 0x4u : 0x1u;
                        var wanted = two ? new[] { "-600 ATK", "+500 DEF" } : new[] { "-600 ATK" };
                        yield return Begin(4, seat, Battle, lp0, lp1, (seat, zone, MonD(atkCode, 3000, two ? 1000 : 0, pos))); // (DEF 0 but on two rows: a strike stages its card at DEF 0)
                        int s0 = st.Started.Count;
                        yield return Begin(4, seat, Battle, lp0, lp1, (seat, zone, MonD(atkCode, 2400, two ? 1500 : 0, pos)));
                        float bornAt = StartedAt(s0, "floater"), lastSeen = -1, minPx = float.MaxValue, mostSpill = 0, mostTurn = 0, mostLean = 0, washMs = 0;
                        int seen = 0, overName = 0, overStat = 0, under = 0, withCentre = 0, outside = 0, badTurn = 0, washFrames = 0;
                        float prevNow = Now();
                        string first = "";
                        int washShot = look == DefeatLook.Bold && kind == "plain" && seat == 0 && attack == 1 ? 0 : 2; // 0 to take, 1 due, 2 done
                        var centreSeen = new HashSet<string>();
                        var seenTexts = new HashSet<string>();
                        var uv = new Dictionary<string, (float u0, float u1, float v0, float v1, float eu, float ev)>();
                        void Sample()
                        {
                            Canvas.ForceUpdateCanvases();
                            float dt = Now() - prevNow;
                            prevNow = Now();
                            var card = _view.ViewAt(seat, Location.MZone, zone) is RectTransform v ? v.GetComponent<CardView>() : null;
                            var bands = card != null ? card.DebugFaceQuads : null;
                            var centre = fx.DebugCentreWords();
                            // White behind the label (measured): the final flash, the impact's glow.
                            float white = 0;
                            foreach (var img in root.GetComponentsInChildren<Image>(false)) if (img.name == "Flash" && img.color.r > 0.9f && img.color.g > 0.9f) white = Mathf.Max(white, img.color.a);
                            var glows = root.GetComponentsInChildren<RawImage>(false).Where(g => g.name == "Impact" && g.color.a > 0.3f).Select(g => BoardView.ScreenRect(g.rectTransform)).ToList();
                            bool washed = false;
                            foreach (var f in fx.DebugFloaters())
                            {
                                if (f.alpha <= 0.05f || !wanted.Contains(f.text)) continue; // (a label of an earlier case's change is no measure of this one)
                                seen++;
                                seenTexts.Add(f.text);
                                lastSeen = Now();
                                minPx = Mathf.Min(minPx, f.px);
                                if (white > 0.15f || glows.Any(g => g.Overlaps(f.drawn))) washed = true;
                                foreach (var c in centre) if (c.drawn.Overlaps(f.drawn)) { centreSeen.Add(c.what); withCentre++; }
                                if (bands is not { } b) continue;
                                float t = Now() - bornAt;
                                if (BoardView.QuadsOverlap(f.quad, b.nameBar) && overName++ == 0 && first.Length == 0) first = $"{Q(f.quad)} over the name bar {Q(b.nameBar)} at {t:0.000} s";
                                bool stat = BoardView.QuadsOverlap(f.quad, b.plate) || BoardView.QuadsOverlap(f.quad, b.textBox);
                                if (stat && overStat++ == 0 && first.Length == 0) first = $"{Q(f.quad)} over the stat line {Q(b.plate)} / {Q(b.textBox)} at {t:0.000} s ({fx.DebugLabelHow})";
                                if (f.under.Length > 0 && under++ == 0 && first.Length == 0) first = $"\"{f.text}\" {Fmt(f.drawn)} under {f.under} at {t:0.000} s";
                                if (!QuadInside(b.picture, f.quad, 0.75f, out float spill))
                                {
                                    mostSpill = Mathf.Max(mostSpill, spill);
                                    if (outside++ == 0 && first.Length == 0) first = $"\"{f.text}\" {Q(f.quad)} {spill:0.0} px out of the picture {Q(b.picture)} at {t:0.000} s";
                                }
                                // Riding: the label's centre in the picture's own coordinates (u across, v up, 0 to 1).
                                var p0 = b.picture[0];
                                Vector2 eu = b.picture[1] - p0, ev = b.picture[3] - p0;
                                var mid = (f.quad[0] + f.quad[2]) / 2;
                                float u = Vector2.Dot(mid - p0, eu) / Mathf.Max(0.0001f, eu.sqrMagnitude), vv = Vector2.Dot(mid - p0, ev) / Mathf.Max(0.0001f, ev.sqrMagnitude);
                                uv[f.text] = uv.TryGetValue(f.text, out var o)
                                    ? (Mathf.Min(o.u0, u), Mathf.Max(o.u1, u), Mathf.Min(o.v0, vv), Mathf.Max(o.v1, vv), eu.magnitude, ev.magnitude)
                                    : (u, u, vv, vv, eu.magnitude, ev.magnitude);
                                // Turning: its baseline's angle against the picture's, both reduced to within 90 degrees (never upside down).
                                float cardA = ReduceAngle(AngleOf(eu)), labelA = ReduceAngle(AngleOf(f.quad[1] - f.quad[0]));
                                float aa = Mathf.Abs(cardA);
                                mostLean = Mathf.Max(mostLean, Mathf.Min(aa, Mathf.Abs(90 - aa))); // off its nearest axis
                                float turn = Mathf.Abs(Mathf.DeltaAngle(cardA, labelA));
                                mostTurn = Mathf.Max(mostTurn, turn);
                                if (turn > 1 && badTurn++ == 0 && first.Length == 0) first = $"\"{f.text}\" at {labelA:0.0} degrees on a card at {cardA:0.0} at {t:0.000} s";
                            }
                            if (washed) { washFrames++; washMs += dt * 1000; if (washShot == 0) washShot = 1; }
                        }
                        Sample();
                        if (kind != "plain" && look == DefeatLook.Bold)
                        {
                            yield return Wait(0.2f);
                            Sample();
                            yield return Shot($"hit-label-{kind.Replace(' ', '-')}-{w}x{h}");
                            Sample();
                        }
                        var r = new HitStrike();
                        if (attack > 0)
                        {
                            var strike = attack == 1 ? Strike(r, seat, 2400, 2400, 2400, atkZone: zone)
                                : Strike(r, seat, 2400, 8000, 1400, direct: false, defAtk: 1000, atkZone: zone);
                            while (strike.MoveNext())
                            {
                                yield return strike.Current;
                                Sample();
                                if (washShot == 1) { washShot = 2; yield return Shot($"hit-label-white-{w}x{h}"); }
                            }
                        }
                        for (var until = Now() + (attack > 0 ? 2.2f : 1.6f); Now() < until;)
                        {
                            yield return null;
                            Note();
                            Sample();
                            if (washShot == 1) { washShot = 2; yield return Shot($"hit-label-white-{w}x{h}"); }
                        }
                        cases++;
                        float ride = uv.Count == 0 ? 0 : uv.Values.Max(x => Mathf.Max((x.u1 - x.u0) * x.eu, (x.v1 - x.v0) * x.ev));
                        notes.Add($"{what}: {string.Join("/", wanted)} on {seen} frames to {lastSeen - bornAt:0.00} s, at least {minPx:0.0} px, rode within {ride:0.0} px, turned within {mostTurn:0.0} of the card (it leaned up to {mostLean:0.0}), "
                                  + $"{string.Join("/", centreSeen.DefaultIfEmpty("nothing"))} over its place on {withCentre}, white behind it on {washFrames} frames ({washMs:0} ms); over the name {overName}, the stat line {overStat}, under {under}, out of the picture {outside} (up to {mostSpill:0.0} px)");
                        if (r.Problem.Length > 0) problems.Add($"{what}: {r.Problem}");
                        if (bornAt < 0) problems.Add($"{what}: no Started(\"floater\") for the change");
                        if (seen < 3 || seenTexts.Count != wanted.Length) problems.Add($"{what}: {string.Join(", ", seenTexts)} seen on {seen} frames (want {string.Join(", ", wanted)}): nothing to measure");
                        if (overName + overStat + under + outside + badTurn > 0)
                            problems.Add($"{what}: over the name on {overName} frames, the stat line on {overStat}, under the centre's words on {under}, out of the picture on {outside}, turned wrong on {badTurn} ({first})");
                        if (seen > 0 && minPx < BoardFx.LabelFloorPx - 0.05f) problems.Add($"{what}: {minPx:0.0} px on screen (want >= {BoardFx.LabelFloorPx:0})");
                        if (ride >= 1.5f) problems.Add($"{what}: the label's place on its card moved {ride:0.0} px (want < 1.5: it rides the card)");
                        if (zone >= 5 && attack == 2 && mostLean < 3) problems.Add($"{what}: the card leaned {mostLean:0.0} degrees: the turning is not measured");
                        if (attack == 1 && look == DefeatLook.Bold && withCentre == 0) problems.Add($"{what}: DIRECT ATTACK, the banner and FINISHED never met the label: the draw order is not measured");
                    }
                    // The card's view goes away while its label shows, then another card is summoned into its zone: the label
                    // stays where it was last drawn.
                    foreach (var other in new[] { false, true })
                    {
                        Row();
                        string what = $"{w}x{h} {(other ? "another card summoned there" : "the card gone")}";
                        yield return Begin(4, 0, Main1, 8000, 8000, (0, 2, Mon(atkCode, 3000)));
                        yield return Begin(4, 0, Main1, 8000, 8000, (0, 2, Mon(atkCode, 2400)));
                        yield return Wait(0.2f);
                        Canvas.ForceUpdateCanvases();
                        Vector2? before = fx.DebugFloaters().Where(f => f.text == "-600 ATK").Select(f => (Vector2?)f.at).FirstOrDefault();
                        _view.Render(other ? StageBoard(4, 0, Main1, 8000, 8000, monsters: (0, 2, Mon(defCode, 1800))) : StageBoard(4, 0, Main1, 8000, 8000));
                        float moved = 0;
                        int frames = 0;
                        for (int k = 0; k < 6; k++)
                        {
                            yield return null;
                            Note();
                            Canvas.ForceUpdateCanvases();
                            var now = fx.DebugFloaters().Where(f => f.text == "-600 ATK").Select(f => (Vector2?)f.at).FirstOrDefault();
                            if (before == null || now == null) continue;
                            frames++;
                            moved = Mathf.Max(moved, (now.Value - before.Value).magnitude);
                        }
                        gone++;
                        var there = _view.ViewAt(0, Location.MZone, 2);
                        bool changed = other ? there != null && there.GetComponent<CardView>() is CardView cv && cv.CardCode == defCode : there == null;
                        notes.Add($"{what}: the label's centre moved {moved:0.00} units over {frames} frames after");
                        if (before == null || frames < 3) problems.Add($"{what}: the label seen on {frames} frames after: nothing to measure");
                        else if (moved >= 2) problems.Add($"{what}: the label's centre moved {moved:0.00} units (want < 2)");
                        if (!changed) problems.Add($"{what}: the zone is not as staged");
                        yield return Wait(1.3f);
                    }
                }
                // The developer layout at 1280x720 (measured, not enforced): the label's size on screen and any spill.
                {
                    yield return Resize(1280, 720);
                    yield return UseLayout(true);
                    Row();
                    foreach (var (atk0, atk1, text) in new[] { (3000, 2400, "-600 ATK"), (500, 3000, "+2500 ATK") })
                    {
                        yield return Begin(4, 0, Main1, 8000, 8000, (0, 2, Mon(atkCode, atk0)));
                        yield return Begin(4, 0, Main1, 8000, 8000, (0, 2, Mon(atkCode, atk1)));
                        yield return Wait(0.2f);
                        Canvas.ForceUpdateCanvases();
                        var bands = _view.ViewAt(0, Location.MZone, 2) is RectTransform v ? v.GetComponent<CardView>()?.DebugFaceQuads : null;
                        var f = fx.DebugFloaters().FirstOrDefault(x => x.text == text);
                        if (f.text == null || bands is not { } b) { notes.Add($"1280x720 dev \"{text}\": not measured"); continue; }
                        QuadInside(b.picture, f.quad, 0.75f, out float spill);
                        notes.Add($"1280x720 dev \"{text}\": {f.px:0.0} px on screen, {(spill > 0.75f ? $"{spill:0.0} px past the picture's edge" : "inside the picture")}");
                        yield return Wait(1.3f);
                    }
                    yield return UseLayout(false);
                }
                yield return Resize(1920, 1080);
                Row();
                Report($"HE-18 the stat label on its card's picture (inside it, riding and turning with it), clear of its name and stat line, never under the centre's words: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""),
                    problems.Count == 0 && cases == 2 * kinds.Count && gone == 4);
            }

            // ==== HE-19: [Damage, ..., Attack] (A's fix 7): the first strike's damage and the next attack in one batch; the first ====
            // attacker stays in its impact pose until its contact and stop are over, then goes home as after any stop.
            if (On("HE-19"))
            {
                Row();
                var problems = new List<string>();
                var mons = new[] { (0, 1, Mon(atkCode, 2000)), (0, 2, Mon(defCode, 1500)) };
                yield return Begin(4, 0, Battle, 8000, 8000, mons);
                var first = _view.ViewAt(0, Location.MZone, 1);
                if (first == null) { Report("HE-19 [Damage, ..., Attack]: no first attacker on the board", false); }
                else
                {
                    var r = new HitStrike { Attacker = 0, Defender = 1, Damage = 2000 };
                    r.Home = first.anchoredPosition;
                    r.Pose = Vector2.LerpUnclamped(r.Home, BoardView.PlayerSide(1), 0.8f);
                    fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.Attack, Code = atkCode, Player = 0, From = new CardRef(atkCode, 0, Location.MZone, 1), To = Direct(1) } });
                    yield return Until(() => !fx.Busy, 4);
                    RectTransform? Posed() { var a = fx.DebugStrikeAttacker; if (a != null && (a.anchoredPosition - r.Home).magnitude > 0.5f) return a; var b = _view.ViewAt(0, Location.MZone, 1); return b != null ? b : null; }
                    var posed0 = Posed();
                    bool atPose = posed0 != null && (posed0.anchoredPosition - r.Pose).magnitude <= 0.5f;
                    _view.Render(StageBoard(4, 0, Battle, 8000, 6000, why1: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                    RectTransform? heldBefore = fx.DebugStrikeAttacker;
                    r.ContactAt = Now();
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 2000), new DuelEvent { Kind = DuelEventKind.Attack, Code = defCode, Player = 0, From = new CardRef(defCode, 0, Location.MZone, 2), To = Direct(1) } });
                    // The first attacker as the strike holds it (taken after the redraw and before the batch, as Strike does).
                    RectTransform? held = heldBefore;
                    RectTransform? First() { if (held != null) return held; var b = _view.ViewAt(0, Location.MZone, 1); return b != null ? b : null; }
                    var p0 = First();
                    if (p0 != null) r.Path.Add((Now(), p0.anchoredPosition));
                    for (var until = Now() + 1; Now() < until;) { yield return null; Note(); var pv = First(); if (pv != null) r.Path.Add((Now(), pv.anchoredPosition)); }
                    var judge = new List<string>();
                    string path = HeJudgeReturn(r.Path, r.ContactAt, r.Pose, r.Home, HeStop(2000), 1, Frame(), Tol(), judge, "the first attacker");
                    problems.AddRange(judge);
                    if (!atPose) problems.Add($"the first attacker not in its impact pose before the batch ({(posed0 != null ? (posed0.anchoredPosition - r.Pose).magnitude : -1):0.0} units off)");
                    Report($"HE-19 [Damage, ..., Attack]: the first attacker {(atPose ? "posed" : "NOT posed")} before the batch; {path}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                    yield return Until(() => !fx.Busy, 4);
                    fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.AttackOver } });
                    yield return Wait(0.6f);
                }
            }

            // ==== HE-20: Gentle at a low frame rate (frames of about 0.08 s, by holding the main thread): a 1000 battle hit on you ====
            // The impact glow takes a slot at impact; the hit's contact flash and the plate's glow, a frame or more later, ride it,
            // not refused because the glow's slot is under 0.4 s old. Bold the same way as a control (its slots need no gap).
            if (On("HE-20"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (var look in new[] { DefeatLook.Gentle, DefeatLook.Bold })
                {
                    Row(look);
                    var r = new HitStrike();
                    yield return Begin(4, 1, Battle, 8000, 8000, (1, 2, Mon(atkCode, 1000)));
                    var mons = new[] { (1, 2, Mon(atkCode, 1000)) };
                    _view.Render(StageBoard(4, 1, Battle, 8000, 8000, monsters: mons), deferTurnDisplay: true);
                    FlashLimiter.Shared.Reset();
                    float t0 = Now(), impactAt = -1, contactAt = -1, glow = 0, biggest = 0;
                    int s0 = st.Started.Count;
                    fx.Play(new[] { AttackOf(1, Direct(0)) });
                    for (var until = t0 + 4; Now() < until;)
                    {
                        System.Threading.Thread.Sleep(80);
                        yield return null;
                        biggest = Mathf.Max(biggest, Time.unscaledDeltaTime);
                        if (impactAt < 0) impactAt = StartedAt(s0, "impact");
                        if (!fx.Busy) break;
                    }
                    // A big frame more before the damage batch (the strike waits for it), so its contact comes 0.1 s or more
                    // after the impact's slot. By the game's clock: Unity's frame time (Time.unscaledTime, on vsync) can stamp
                    // the frame after a long one only a refresh later (seen with the Unity splash off, JAK-197: 0.008 s on the
                    // clock for 0.11 s of real time), and the limiter and this row read that clock; so more low-rate frames
                    // until it has moved on 0.1 s (at most 1 s).
                    System.Threading.Thread.Sleep(100);
                    yield return null;
                    if (impactAt < 0) impactAt = StartedAt(s0, "impact");
                    for (var until = Time.realtimeSinceStartup + 1; impactAt >= 0 && Now() - impactAt < 0.1f && Time.realtimeSinceStartup < until;)
                    {
                        System.Threading.Thread.Sleep(80);
                        yield return null;
                        biggest = Mathf.Max(biggest, Time.unscaledDeltaTime);
                    }
                    _view.Render(StageBoard(4, 1, Battle, 7000, 8000, why0: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                    contactAt = Now();
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 1000) });
                    for (var until = contactAt + 1.2f; Now() < until;)
                    {
                        System.Threading.Thread.Sleep(80);
                        yield return null;
                        biggest = Mathf.Max(biggest, Time.unscaledDeltaTime);
                        glow = Mathf.Max(glow, _view.DebugPanelMotion(0).hit);
                    }
                    var log = FlashesSince(t0);
                    int refused = FlashLimiter.Shared.DebugRefused, slots = FlashLimiter.Shared.DebugSlots.Count(x => x >= t0 - 0.001f);
                    string what = look.ToString();
                    notes.Add($"{what}: frames up to {biggest:0.000} s, impact to contact {contactAt - impactAt:0.000} s, flashes {Flashes(log)}, plate glow up to {glow:0.000}, {slots} slots, {refused} refused");
                    if (slots != 1) problems.Add($"{what}: {slots} slots for one hit (want 1)");
                    if (biggest < 0.06f) problems.Add($"{what}: frames only {biggest:0.000} s (nothing to compare)");
                    if (impactAt < 0 || contactAt - impactAt < 0.06f) problems.Add($"{what}: impact to contact {contactAt - impactAt:0.000} s (want a frame of 0.06 s or more between)");
                    if (!log.Any(f => f.what == "impact")) problems.Add($"{what}: no impact glow");
                    if (!log.Any(f => f.what == "board")) problems.Add($"{what}: the contact flash refused or missing");
                    if (glow <= 0.001f) problems.Add($"{what}: no plate glow");
                    if (look == DefeatLook.Gentle && glow > 0.25f + 0.005f) problems.Add($"{what}: plate glow {glow:0.000} (want 0.25 or less)");
                    if (refused > 0) problems.Add($"{what}: {refused} refused");
                    yield return Wait(0.3f);
                }
                if (!canFlash) problems.Add("the saved settings have Flashes off");
                Report($"HE-20 Gentle at a low frame rate: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-21: a heal's glow: Bold over 0.25; Gentle 0.25 or less and it takes a limiter slot; none under Reduced motion ====
            if (On("HE-21"))
            {
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle, DefeatLook.Reduced })
                {
                    Row(look);
                    yield return Begin(4, 1, Main1, 4000, 8000);
                    _view.Render(StageBoard(4, 1, Main1, 6000, 8000, why0: LpChange.Gain), deferTurnDisplay: true);
                    FlashLimiter.Shared.Reset();
                    int slots0 = FlashLimiter.Shared.DebugSlots.Count;
                    fx.Play(new[] { Hit(DuelEventKind.Recover, 0, 2000) });
                    float glow = 0;
                    for (var until = Now() + 1.2f; Now() < until;) { yield return null; Note(); glow = Mathf.Max(glow, _view.DebugPanelMotion(0).hit); }
                    int slots = FlashLimiter.Shared.DebugSlots.Count - slots0;
                    notes.Add($"{look}: glow up to {glow:0.000}, {slots} slots");
                    if (look == DefeatLook.Bold && glow <= 0.25f + 0.005f) problems.Add($"Bold: glow {glow:0.000} (want over 0.25: else nothing to compare)");
                    if (look == DefeatLook.Gentle && (glow <= 0.001f || glow > 0.25f + 0.005f)) problems.Add($"Gentle: glow {glow:0.000} (want over 0, at most 0.25)");
                    if (look == DefeatLook.Gentle && slots != 1) problems.Add($"Gentle: {slots} slots taken (want 1)");
                    if (look == DefeatLook.Reduced && glow > 0.001f) problems.Add($"Reduced: glow {glow:0.000} (want 0)");
                    yield return Wait(0.3f);
                }
                if (!canFlash) problems.Add("the saved settings have Flashes off");
                Report($"HE-21 a heal's glow: {string.Join("; ", notes)}" + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-22: a burn whose number comes more than 2 s into a live batch: no roll and no jolt before its contact ===========
            // Three first showings of three cards' spotlights (1.05 s each at Tempo 1), then a 2000 Damage on seat 1, in one batch.
            if (On("HE-22"))
            {
                Row();
                var problems = new List<string>();
                var codes = _cardPack!.All.Where(i => (i.Type & CardType.Monster) != 0 && !i.IsExtraDeckMonster && i.Alias == 0)
                    .Select(i => i.Code).OrderByDescending(c => c).Take(3).ToList();
                var mons = codes.Select((c, i) => (1, i, Mon(c, 1000))).ToArray();
                yield return Begin(4, 1, Main1, 8000, 8000, mons);
                yield return null;
                var home = _view.DebugPanelMotion(1);
                _view.Render(StageBoard(4, 1, Main1, 8000, 6000, why1: LpChange.Effect, monsters: mons), deferTurnDisplay: true);
                var batch = codes.Select((c, i) => new DuelEvent { Kind = DuelEventKind.Activate, Code = c, Player = 1, From = new CardRef(c, 1, Location.MZone, (byte)i), ChainLink = i + 1 }).ToList();
                batch.Add(Hit(DuelEventKind.Damage, 1, 2000));
                float t0 = Now(), contact = -1;
                int changed = 0, jolted = 0, frames = 0;
                string firstBad = "";
                fx.Play(batch.ToArray());
                for (var until = t0 + 6; Now() < until;)
                {
                    if (BigUp(1)) { contact = Now(); break; }
                    frames++;
                    int shown = ShownLp(1);
                    var m = _view.DebugPanelMotion(1);
                    if (shown != 8000 && changed++ == 0) firstBad = $"LP shown {shown} at {Now() - t0:0.000} s";
                    if ((m.hit > 0.001f || (m.plateAt - home.plateAt).magnitude > 0.01f || Mathf.Abs(m.lpScale - home.lpScale) > 0.001f) && jolted++ == 0)
                        firstBad += $" jolt (glow {m.hit:0.00}, plate {(m.plateAt - home.plateAt).magnitude:0.0}, scale {m.lpScale:0.000}) at {Now() - t0:0.000} s";
                    yield return null;
                    Note();
                }
                float rollAt = _view.DebugRollStartedAt(1), frame = Frame();
                yield return Wait(1.2f);
                int end = ShownLp(1);
                if (contact < 0) problems.Add("no damage number");
                else if (contact - t0 < 2.1f) problems.Add($"contact {contact - t0:0.000} s into the batch (want over 2.1: nothing to compare)");
                if (changed > 0 || jolted > 0) problems.Add($"before contact: LP shown changed on {changed} frames, the jolt on {jolted} ({firstBad})");
                if (contact >= 0 && (rollAt < 0 || Mathf.Abs(rollAt - contact) > frame + 0.001f)) problems.Add($"the roll started {(rollAt < 0 ? "never" : $"{rollAt - contact:0.000} s from contact")}");
                if (end != 6000) problems.Add($"LP shown {end} at the end (want 6000)");
                Report($"HE-22 a burn more than 2 s into a batch: contact {contact - t0:0.000} s after the batch began, {frames} frames before it, the roll started at {rollAt - contact:0.000} s from contact, LP shown {end} at the end"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
            }

            // ==== HE-14: the shots (section 6.3), each on disk and not blank =========================================================
            if (On("HE-14"))
            {
                var taken = bannerShots ? new List<string> { "hit-banner-play-1920x1080", "hit-banner-dev-1920x1080" } : new List<string>();
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    yield return UseLayout(false);
                    foreach (var look in new[] { DefeatLook.Bold, DefeatLook.Gentle, DefeatLook.Reduced })
                        foreach (var (name, amount, lethal) in new[] { ("small", 500, false), ("large", 3000, false), ("final", 2400, true) })
                        {
                            if (w != 1920 && !lethal) continue;
                            Row(look);
                            var r = new HitStrike();
                            int lp = lethal ? amount : 8000;
                            yield return Begin(4, 0, Battle, 8000, lp, (0, 2, Mon(atkCode, amount)));
                            yield return Strike(r, 0, amount, lp, amount);
                            float stop = lethal ? 0.25f : HeStop(amount);
                            string stem = $"hit-{look.ToString().ToLowerInvariant()}-{name}";
                            yield return Until(() => Now() >= r.ContactAt + 0.5f * stop, 1);
                            yield return Shot($"{stem}-stop-{w}x{h}");
                            taken.Add($"{stem}-stop-{w}x{h}");
                            yield return Until(() => Now() >= r.ContactAt + 0.4f, 1);
                            yield return Shot($"{stem}-hold-{w}x{h}");
                            taken.Add($"{stem}-hold-{w}x{h}");
                            yield return Wait(lethal ? 2.2f : 0.7f);
                        }
                }
                yield return Resize(1920, 1080);
                Row();
                yield return Begin(4, 0, Main1, 8000, 8000);
                yield return Wait(0.5f);
                var problems = new List<string>();
                foreach (var name in taken)
                {
                    var path = Path.Combine(folder, $"board-{name}.png");
                    if (!File.Exists(path)) { problems.Add($"{name}: no file"); continue; }
                    if (new FileInfo(path).Length <= 10 * 1024) { problems.Add($"{name}: {new FileInfo(path).Length} bytes"); continue; }
                    var tex = new Texture2D(2, 2);
                    try
                    {
                        if (!tex.LoadImage(File.ReadAllBytes(path))) { problems.Add($"{name}: not a PNG"); continue; }
                        var px = tex.GetPixels32();
                        double sum = 0, sum2 = 0;
                        int n = 0;
                        for (int i = 0; i < px.Length; i += 97)
                        {
                            double l = (0.299 * px[i].r + 0.587 * px[i].g + 0.114 * px[i].b) / 255.0;
                            sum += l; sum2 += l * l; n++;
                        }
                        double sd = Math.Sqrt(Math.Max(0, sum2 / n - (sum / n) * (sum / n)));
                        if (sd < 0.03) problems.Add($"{name}: one colour (brightness sd {sd:0.000})");
                    }
                    finally { Destroy(tex); }
                }
                Report($"HE-14 shots on disk and not blank ({taken.Count}: board-hit-<look>-<case>-<moment> for bold, gentle, reduced × small, large, final × stop, hold at 1920x1080, the final ones at 1280x720 too, and board-hit-banner-play/dev)"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), taken.Count == (bannerShots ? 26 : 24) && problems.Count == 0);
            }

            // ==== HE-2b: the number lands with the strike in the real duel loop: two bots, seed 21, at 1 and 4 events a second =========
            // (Last: it replaces the check's duel, which the stage puts back on its way out.)
            if (On("HE-2b"))
            {
                var (a, b, restore) = CheckNonPlanners(); // two seats without TurnPlanner, made by the check (JAK-186)
                try
                {
                if (a < 0 || b < 0) { Report($"HE-2b needs two characters with a deck in the library (found {a}, {b})", false); yield break; }
                string DeckOf(int i) => _roster[i].Decks.FirstOrDefault(_library.Contains) ?? _roster[i].Decks[0];
                var problems = new List<string>();
                var notes = new List<string>();
                foreach (int speed in new[] { 1, 3 }) // Speeds[1] = 1, Speeds[3] = 4 events a second
                {
                    Row();
                    var store0 = BoardDisplay.Store;
                    BoardDisplay.Store = new BoardDisplay.MemoryStore(); // the duel writes no setting
                    _pickCharacter[0] = a; _pickDeck[0] = DeckOf(a);
                    _pickCharacter[1] = b; _pickDeck[1] = DeckOf(b);
                    seed = 21;
                    _nextFirstPlayer = 0;
                    NewDuel();
                    st.DuelReplaced = true;
                    fx.Clear();
                    if (_seatedStyles.Take(2).Any(p => p == null || p.PlansAhead)) problems.Add($"{Speeds[speed]:0} a second: the seats are {SeatsPlanning()} (want two CPUs, no planner)");
                    if (speed == 1) notes.Add($"seats {SeatsPlanning()}");
                    // Fast-forward turn 1 (no attack can come in it), then the speed measured.
                    _paused = false;
                    speedIndex = Speeds.Length - 1;
                    UpdateControls();
                    var ffUntil = Time.realtimeSinceStartup + 30;
                    while (Time.realtimeSinceStartup < ffUntil && _board.Turn < 2 && _board.Winner < 0 && !_announcedResult) yield return null;
                    speedIndex = speed;
                    UpdateControls();
                    BoardView.DebugRollAtRender = false;
                    FlashLimiter.Shared.Reset();
                    maxDt = 0;
                    int s0 = st.Started.Count, used = 0;
                    var delays = new List<float>();
                    var lastScale = new float[2];
                    var lastText = new string[2] { "", "" };
                    var lastUp = new bool[2];
                    float pendingImpact = -1;
                    var deadline = Time.realtimeSinceStartup + 120;
                    while (Time.realtimeSinceStartup < deadline && delays.Count < 3 && _board.Winner < 0 && !_announcedResult)
                    {
                        yield return null;
                        Note();
                        // The next impact not yet matched (an attack whose damage never came within 1.5 s is dropped: into defence).
                        for (int i = s0 + used; i < st.Started.Count; i++)
                        {
                            used++;
                            if (st.Started[i].kind == "impact") { pendingImpact = st.Started[i].at; break; }
                        }
                        if (pendingImpact >= 0 && Now() - pendingImpact > 1.5f) pendingImpact = -1;
                        for (int p = 0; p < 2; p++)
                        {
                            var big = _view.DebugLpNumbers(p).FirstOrDefault(n => n.kind == "big");
                            bool up = big.text != null;
                            bool born = up && (!lastUp[p] || big.text != lastText[p] || big.scale > lastScale[p] + 0.01f);
                            lastUp[p] = up;
                            lastText[p] = up ? big.text! : "";
                            lastScale[p] = up ? big.scale : 0;
                            if (born && pendingImpact >= 0)
                            {
                                delays.Add(Now() - pendingImpact);
                                pendingImpact = -1;
                            }
                        }
                    }
                    _paused = true;
                    UpdateControls();
                    BoardDisplay.Store = store0;
                    float bound = 2 * Frame() + 0.02f;
                    string what = $"{Speeds[speed]:0} a second";
                    notes.Add($"{what}: impact to number {(delays.Count == 0 ? "none" : string.Join(", ", delays.Select(d => $"{d:0.000}")))} s (want <= {bound:0.000}), turn {_board.Turn}");
                    if (delays.Count < 3) problems.Add($"{what}: no attacks (only {delays.Count} measured in 120 s)");
                    foreach (var d in delays) if (d > bound) { problems.Add($"{what}: {d:0.000} s from impact to the number"); break; }
                    fx.Clear();
                    yield return Wait(0.3f);
                }
                Report($"HE-2b the number lands with the strike in the duel loop ({_roster[a].Name} vs {_roster[b].Name}, seed 21): {string.Join("; ", notes)}"
                       + (problems.Count > 0 ? ": " + string.Join("; ", problems) : ""), problems.Count == 0);
                }
                finally { restore(); }
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-boardcheck`'s JAK-94 stage 1 rows (docs/dev/BOARD-STAGE1-SPEC-2026-12-17.md), U1's part: S1-2a to S1-2d (one damage
    /// number per hit, on the LP plate), S1-4a to S1-4c (the ring, the header, the lit plate and the banners change on the
    /// same frame), S1-5a to S1-5c (old callouts clear, and never draw over each other) and S1-7a (the header's trailing
    /// dash). They run at the end of BoardCheck on staged boards of their own (the check's duel is paused), at normal speed
    /// (Fx.Tempo 1) where a row measures time, and put back the tempo, the layout, Reduced motion and the window on every
    /// exit path. `-boardmutant &lt;name&gt;` (<see cref="BoardStage1Mutants"/>) switches one behaviour off: its row must fail.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// `-boardmutant` names and the rows each must fail (its own first; for endphase, nosync, dash, oldbanner, jumpend,
        /// latchend and earlyring every row their runs fail, stage 2's included). U1's first; then U2's (DuelController.BoardCheck.Stage1b), and
        /// the engine's two (`oldlog`, `zonenumbers`), whose switches are set here.
        /// </summary>
        private static readonly (string name, string rows)[] BoardStage1MutantNames =
        {
            ("twonumbers", "S1-2a, S1-2b, S1-2c, S1-2d, S1-2f"), ("nosword", "S1-2a, S1-2e"), ("keephits", "S1-2c"), ("endphase", "S1-4a, S1-4e, S1-4f, S2-4b"), ("midfield", "S1-2b"), ("keepold", "S1-2c"), ("motion", "S1-2d"),
            ("earlyring", "S1-4a"), ("nosync", "S1-4b, S1-4f, S2-6"), ("stalecallout", "S1-5a, S1-5b"), ("overdraw", "S1-5c"), ("dash", "S1-7a, S1-4a"),
            ("oldlog", "S1-3"), ("zonenumbers", "S1-3"), ("sixletters", "S1-6, S1-6c"), ("oldbubble", "S1-7b"), ("brightfield", "S1-7c"),
            ("noplate", "S1-8a, S1-8b, S3-3a"),
            // The leftovers (JAK-126, JAK-127).
            ("oldbanner", "S1-4d, S2-6"), ("jumpend", "S1-4e"), ("lpdelta", "S1-2e"), ("narrowwho", "S1-6c"), ("longname", "S1-6d"),
            ("latchend", "S1-4f, S1-4e, S2-4b"),
            ("wrongback", "JAK-152"),
        };

        /// <summary>`-boardmutant &lt;name&gt;` (read only on a `-boardcheck` run): one stage 1 behaviour off for this run.</summary>
        private static void BoardStage1Mutants(string name)
        {
            BoardView.DebugStage1Mutant = name;
            DuelNarrator.DebugOldAttackLines = name == "oldlog";
            Ygo.Engine.Interactive.DuelText.DebugZoneNumbers = name == "zonenumbers";
            if (name.Length == 0) return;
            // One switch for both stages: stage 2's names (JAK-95) are DuelController.BoardCheck.Stage2's.
            var all = BoardStage1MutantNames.Concat(BoardStage2MutantNames).Concat(BoardStage3aMutantNames).Concat(BoardStage3bMutantNames).Concat(BoardStage3cMutantNames).Concat(BoardFrameMutantNames).Concat(BoardDefeatMutantNames).Concat(BoardHitMutantNames).Concat(BoardInkMutantNames).ToList();
            var known = all.FirstOrDefault(m => m.name == name);
            Debug.Log(known.name != null
                ? $"board check: mutant {name}: row {known.rows} must fail"
                : $"board check: FAIL -boardmutant \"{name}\" names no switch ({string.Join(", ", all.Select(m => m.name))})");
        }

        // ---- Staging -------------------------------------------------------------------------------------------------------

        /// <summary>A face-up attack position monster for a staged board.</summary>
        private FieldCard StageMonster(uint code, int attack)
        {
            var info = _cardPack!.Get(code);
            return new FieldCard
            {
                Code = code, Position = 0x1, Type = info?.Type ?? 0x21, Level = info?.Level ?? 4, Attack = attack,
                Defense = info?.Defense ?? 1000, IsPublic = true,
            };
        }

        /// <summary>A board of the check's own: a turn, both LPs (and why they last changed), and monsters by (seat, zone).</summary>
        private static BoardState StageBoard(int turn, int turnPlayer, ushort phase, int lp0, int lp1, LpChange why0 = LpChange.None,
            LpChange why1 = LpChange.None, params (int seat, int zone, FieldCard card)[] monsters)
        {
            var b = new BoardState { Turn = turn, TurnPlayer = turnPlayer, Phase = phase };
            for (int p = 0; p < 2; p++)
            {
                var pb = b.Players[p];
                for (int i = 0; i < 7; i++) pb.Monsters.Add(null);
                for (int i = 0; i < 8; i++) pb.SpellTraps.Add(null);
                pb.DeckCount = 30;
                pb.LifePoints = p == 0 ? lp0 : lp1;
                pb.LastLpChange = p == 0 ? why0 : why1;
            }
            foreach (var (seat, zone, card) in monsters) b.Players[seat].Monsters[zone] = card;
            return b;
        }

        private static DuelEvent Hit(DuelEventKind kind, int player, int amount) => new DuelEvent { Kind = kind, Player = player, Amount = amount };
        private static DuelEvent AttackEvent(uint code, int fromZone, CardRef to) =>
            new DuelEvent { Kind = DuelEventKind.Attack, Code = code, Player = 0, From = new CardRef(code, 0, Location.MZone, (uint)fromZone), To = to };
        private static CardRef Direct(byte defender) => new CardRef(0, defender, 0, 0);

        // ---- The rows ------------------------------------------------------------------------------------------------------

        /// <summary>U1's stage 1 rows: everything they change goes back however they end (an exception is reported, not thrown).</summary>
        private IEnumerator BoardStage1Rows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            int cap0 = _view.TurnCapLast;
            _paused = true; // the check's duel holds still under the staged boards
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: S1 rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            var rows = Stage1Flat(BoardStage1Body(folder, report));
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
                    report($"S1 rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows catch their own exceptions above).
            _view.Fx.Tempo = tempo0;
            FxSettings.ReducedMotionOverride = reduced0;
            _view.TurnCapLast = cap0;
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            _view.Dialogs.SetHidden(hidden0);
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.Render(_board);
            _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"S1 rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0})", Screen.width == width0 && Screen.height == height0);
        }

        private IEnumerator BoardStage1Body(string folder, Action<string, bool> Report)
        {
            System.Collections.IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-{name}.png"));
                yield return null;
            }
            System.Collections.IEnumerator Wait(float seconds)
            {
                var until = Time.unscaledTime + seconds;
                while (Time.unscaledTime < until) yield return null;
            }
            System.Collections.IEnumerator Resize(int w, int h)
            {
                if (Screen.width == w && Screen.height == h) yield break;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            var fx = _view.Fx;
            int cap0 = _view.TurnCapLast;
            _view.Dialogs.SetHidden(true); // the duel's pending decision stays out of the shots

            // Cards for the staged boards: three Main Deck monsters from the card data (a picture may show: shots stay under build/).
            var monsters = _cardPack!.All.Where(i => (i.Type & CardType.Monster) != 0 && !i.IsExtraDeckMonster && i.Alias == 0)
                .Select(i => i.Code).OrderBy(c => c).Take(3).ToList();
            uint attacker = monsters[0], defender = monsters[1], spare = monsters[2];
            const ushort Draw = Ygo.Engine.Phase.Draw, Standby = Ygo.Engine.Phase.Standby, Main1 = Ygo.Engine.Phase.Main1,
                Battle = Ygo.Engine.Phase.BattleStart, Main2 = Ygo.Engine.Phase.Main2, End = Ygo.Engine.Phase.End;

            // A fresh start: a staged board drawn as a duel's first (LP snapped, nothing in flight, the board's turn shown).
            System.Collections.IEnumerator Begin(BoardState b)
            {
                fx.Clear();
                _view.ClearCallouts();
                _view.HideAttackArrow();
                _view.Render(b);
                _view.DebugResetLp(b.Players[0].LifePoints, b.Players[1].LifePoints);
                yield return null;
                yield return null;
            }
            // Samples a frame: plates with two numbers, a number beside the arrow's readout, and the first big number's text.
            int twoOnPlate = 0, besideReadout = 0;
            string firstBig = "", sampleNote = "";
            void Sample()
            {
                bool any = false;
                for (int p = 0; p < 2; p++)
                {
                    var nums = _view.DebugLpNumbers(p);
                    if (nums.Count > 1 && twoOnPlate++ == 0) sampleNote += $" two on plate {p} at frame {Time.frameCount} ({string.Join(", ", nums.Select(n => $"{n.kind} {n.text}"))});";
                    any |= nums.Count > 0;
                    if (firstBig.Length == 0)
                        foreach (var n in nums) if (n.kind == "big") { firstBig = n.text; break; }
                }
                if (any && _view.AttackReadoutShown && besideReadout++ == 0) sampleNote += $" a number beside the readout at frame {Time.frameCount};";
            }
            System.Collections.IEnumerator SampleWhile(Func<bool> keepGoing, float seconds)
            {
                var until = Time.unscaledTime + seconds;
                while (Time.unscaledTime < until && keepGoing()) { yield return null; Sample(); }
            }
            bool Landed(int p, string chip) => _view.ChangeChip(p) == chip && _view.DebugLpNumbers(p).All(n => n.kind != "big");

            fx.Tempo = 1;
            FxSettings.ReducedMotionOverride = false;

            // ==== S1-2a: one number per plate on every frame, never beside the arrow's readout; a battle's chip has the sword =====
            // As play has them: each step's batch is one core message, so an attack, its damage and its end come one batch each
            // (the board after the damage says why: Battle).
            {
                FieldCard Atk(int a) => StageMonster(attacker, a);
                var def = StageMonster(defender, 2400);
                var why = new List<string>();
                System.Collections.IEnumerator Strike(CardRef target, int lpBefore, int damage)
                {
                    var mons = new[] { (0, 2, Atk(2700)), (1, 2, def) };
                    _view.Render(StageBoard(3, 0, Battle, 8000, lpBefore, monsters: mons), deferTurnDisplay: true);
                    Sample();
                    fx.Play(new[] { AttackEvent(attacker, 2, target) });
                    Sample();
                    yield return SampleWhile(() => fx.Busy, 3f);
                    yield return SampleWhile(() => true, 0.3f); // the arrow and its readout up a moment, as when a player waits
                    _view.Render(StageBoard(3, 0, Battle, 8000, lpBefore - damage, why1: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                    Sample();
                    fx.Play(new[] { Hit(DuelEventKind.Damage, 1, damage) });
                    Sample();
                    yield return SampleWhile(() => !Landed(1, $"−{damage}"), 4f);
                    why.Add($"{_view.ChangeChip(1)} {_view.ChangeChipReason(1)}");
                    _view.Render(StageBoard(3, 0, Battle, 8000, lpBefore - damage, why1: LpChange.Battle, monsters: mons), deferTurnDisplay: true);
                    fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.AttackOver } });
                    Sample();
                }
                yield return Begin(StageBoard(3, 0, Battle, 8000, 8000, monsters: new[] { (0, 2, Atk(2700)), (1, 2, def) }));
                yield return Strike(Direct(1), 8000, 2700);                                      // a direct attack for 2700
                yield return SampleWhile(() => true, 0.4f);
                yield return Strike(new CardRef(defender, 1, Location.MZone, 2), 5300, 300);     // 2700 into 2400: 300 to them
                yield return SampleWhile(() => true, 0.3f);                                     // 0.3 s after that number landed
                yield return Strike(Direct(1), 5000, 2700);                                      // a second direct attack
                yield return SampleWhile(() => true, 0.5f);
                var wantWhy = new List<string> { "−2700 Battle", "−300 Battle", "−2700 Battle" };
                Report($"S1-2a one LP number per plate on every frame of a direct attack (2700), a battle (300) and a second direct attack, "
                       + $"each attack, damage and end a batch of its own: {twoOnPlate} frames with two, {besideReadout} with a number beside the "
                       + $"arrow's readout; first big \"{firstBig}\"; the chips after each hit: {string.Join(", ", why)} (want the sword, Battle);{sampleNote}",
                    twoOnPlate == 0 && besideReadout == 0 && firstBig == "−2700" && why.SequenceEqual(wantWhy));
            }

            // ==== S1-2b: geometry, "−10000" on the plate at 1920x1080 and 1280x720, both layouts; the shots ==========================
            {
                var problems = new List<string>();
                int measured = 0;
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { true, false })
                    {
                        if (_view.DevPanel != dev) _view.DevPanel = dev;
                        yield return Begin(StageBoard(4, 0, Main1, 8000, 8000));
                        for (int p = 0; p < 2; p++)
                        {
                            float start = Time.unscaledTime;
                            fx.Play(new[] { Hit(DuelEventKind.Damage, p, 10000) });
                            // Mid-hold, after the red flash (0.5 s) is gone.
                            yield return Wait(0.56f);
                            var big = _view.DebugLpNumbers(p).Where(n => n.kind == "big").ToList();
                            var (pane, lp, tab, turnTag) = _view.DebugPlateRects(p);
                            var where = $"{w}x{h} {(dev ? "developer" : "play")} layout, plate {p}";
                            if (big.Count != 1) problems.Add($"{where}: {big.Count} big numbers");
                            else
                            {
                                measured++;
                                // JAK-98, JAK-192: low on the portrait (born at plate (196, 180)): inside the plate and above the divider
                                // (plate y 231), clear of the LP number, the name tab and the turn tag; "−10000" at its fitted size (at most
                                // 84, its glyphs at most 330 plate units wide at rest).
                                var r = big[0].rect;
                                var screen = new Rect(0, 0, Screen.width, Screen.height);
                                var plate = _view.DebugFrameRect(p);
                                float y231 = _view.DebugPlatePoint(p, 0, 231).y;
                                float unit = (_view.DebugPlatePoint(p, 1, 0) - _view.DebugPlatePoint(p, 0, 0)).magnitude;
                                float width = r.width / Mathf.Max(0.0001f, unit * big[0].scale);
                                int fitted = _view.DebugHitBirth(p).size;
                                bool inPlate = r.xMin >= plate.xMin - 0.5f && r.xMax <= plate.xMax + 0.5f && r.yMin >= plate.yMin - 0.5f && r.yMax <= plate.yMax + 0.5f && r.yMin >= y231 - 0.5f;
                                bool onScreen = screen.Contains(r.min) && screen.Contains(r.max);
                                bool fits = fitted >= 44 && fitted <= 84 && width <= 331;
                                if (!inPlate || r.Overlaps(lp) || r.Overlaps(tab) || r.Overlaps(turnTag) || !onScreen || !fits || big[0].text != "−10000")
                                    problems.Add($"{where}: \"{big[0].text}\" at {Fmt(r)} (size {fitted}, {width:0} units wide): plate {Fmt(plate)} above y {y231:0} {(inPlate ? "in" : "OUT")}, LP {Fmt(lp)}{(r.Overlaps(lp) ? " OVER" : "")}, "
                                                 + $"name tab {Fmt(tab)}{(r.Overlaps(tab) ? " OVER" : "")}, turn tag {Fmt(turnTag)}{(r.Overlaps(turnTag) ? " OVER" : "")}{(onScreen ? "" : ", OFF SCREEN")}{(fits ? "" : ", NOT FITTED")}");
                                else Debug.Log($"board check: note S1-2b {where}: \"{big[0].text}\" at {Fmt(r)} (size {fitted}, {width:0} units wide) in plate {Fmt(plate)}, pane {Fmt(pane)}, LP {Fmt(lp)}, tab {Fmt(tab)}, turn tag {Fmt(turnTag)}");
                            }
                            if (!dev && p == 0) yield return Shot($"s1-hit-{w}x{h}");
                            var until = start + 1.6f;
                            while (Time.unscaledTime < until && !Landed(p, "−10000")) yield return null;
                            if (!dev && p == 0)
                            {
                                yield return Wait(0.2f);
                                yield return Shot($"s1-chip-{w}x{h}");
                                Report($"S1-2b the chip shows the hit after it lands ({w}x{h}: \"{_view.ChangeChip(0)}\")", _view.ChangeChip(0) == "−10000");
                            }
                        }
                    }
                }
                Report($"S1-2b the big number sits inside its plate above the divider (y 231) at its fitted size, clear of the LP number, the name tab and the turn tag, on screen "
                       + $"({measured} of 8 measured){(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}", problems.Count == 0 && measured == 8);
            }
            _view.DevPanel = true;
            yield return Resize(1920, 1080);

            // ==== S1-2c: a new hit clears the old number; a new arrow clears the chip ==============================================
            {
                yield return Begin(StageBoard(4, 0, Main1, 8000, 8000, monsters: new[] { (0, 2, StageMonster(attacker, 1800)) }));
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 1000) });
                yield return Wait(0.2f);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 500) });
                var bad = new List<string>();
                void Look()
                {
                    var nums = _view.DebugLpNumbers(0);
                    if (nums.Count != 1 || nums[0].text != "−500")
                        bad.Add($"frame {Time.frameCount}: {(nums.Count == 0 ? "none" : string.Join(", ", nums.Select(n => $"{n.kind} {n.text}")))}");
                }
                Look(); // its first frame
                var until = Time.unscaledTime + 1.2f;
                while (Time.unscaledTime < until) { yield return null; Look(); }
                bool chipUp = _view.ChangeChip(0) == "−500";
                _view.ShowAttackArrow(new CardRef(attacker, 0, Location.MZone, 2), Direct(1));
                int left = _view.DebugLpNumbers(0).Count + _view.DebugLpNumbers(1).Count; // the same frame
                _view.HideAttackArrow();
                // A jump (a replay's skip to the next turn clears the effects) with a number in flight: nothing lands after it.
                fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 800) });
                yield return Wait(0.2f);
                fx.Clear();
                yield return Wait(1.2f);
                var afterJump = _view.DebugLpNumbers(1);
                Report($"S1-2c a second hit 0.2 s after the first: exactly one number from its first frame, the second's{(bad.Count > 0 ? $" ({bad.Count} bad frames: {string.Join("; ", bad.Take(4))})" : "")}; "
                       + $"a new arrow with the chip up ({(chipUp ? "up" : "NOT up")}) leaves {left} numbers that frame; a jump 0.2 s into a hit leaves "
                       + $"{(afterJump.Count == 0 ? "nothing" : string.Join(", ", afterJump.Select(n => $"{n.kind} {n.text}")))} 1.2 s later",
                    bad.Count == 0 && chipUp && left == 0 && afterJump.Count == 0);
            }

            // ==== S1-2d: Reduced motion (no pop, shrink or slide); fast-forward (no big number, the chip at render) ==================
            {
                FxSettings.ReducedMotionOverride = true;
                yield return Begin(StageBoard(4, 0, Main1, 8000, 8000));
                _view.Render(StageBoard(4, 0, Main1, 6800, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 1200) });
                var problems = new List<string>();
                Vector2? at = null;
                int frames = 0;
                var until = Time.unscaledTime + 1.2f;
                while (Time.unscaledTime < until)
                {
                    yield return null;
                    var big = _view.DebugLpNumbers(0).Where(n => n.kind == "big").ToList();
                    if (big.Count == 0) break;
                    frames++;
                    if (Mathf.Abs(big[0].scale - 1) > 0.001f) problems.Add($"scale {big[0].scale:0.000} at frame {Time.frameCount}");
                    if (at is Vector2 first && Vector2.Distance(first, big[0].rect.position) > 0.5f) problems.Add($"moved to {big[0].rect.position} from {first}");
                    at ??= big[0].rect.position;
                }
                FxSettings.ReducedMotionOverride = false;
                // Fast-forward: the chip at render, the one number.
                fx.Tempo = 0;
                yield return Begin(StageBoard(4, 0, Main1, 8000, 8000));
                _view.Render(StageBoard(4, 0, Main1, 6000, 8000, why0: LpChange.Effect), deferTurnDisplay: true);
                string chipAtRender = _view.ChangeChip(0);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 0, 2000) });
                yield return null;
                var ff = _view.DebugLpNumbers(0);
                fx.Tempo = 1;
                Report($"S1-2d Reduced motion: scale 1 and still on {frames} frames{(problems.Count > 0 ? " (" + string.Join("; ", problems.Distinct().Take(4)) + ")" : "")}; "
                       + $"fast-forward: the chip at render \"{chipAtRender}\", then {string.Join(", ", ff.Select(n => $"{n.kind} {n.text}"))}",
                    frames >= 10 && problems.Count == 0 && chipAtRender == "−2000" && ff.Count == 1 && ff[0].kind == "chip" && ff[0].text == "−2000");
            }

            // ==== S1-2e: fast-forward, the chip says the damage dealt (as at normal speed), not the LP change (JAK-126) ============
            {
                fx.Tempo = 0;
                // An attack's damage, a batch of its own as play has it: 1200 at 300 LP (the board says why: Battle).
                yield return Begin(StageBoard(4, 0, Battle, 8000, 300));
                _view.Render(StageBoard(4, 0, Battle, 8000, 0, why1: LpChange.Battle), deferTurnDisplay: true);
                string atRender = _view.ChangeChip(1);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 1200) });
                string chip = _view.ChangeChip(1);
                var why = _view.ChangeChipReason(1);
                var nums = _view.DebugLpNumbers(1);
                // Two hits in one batch (an effect's 500, then 1200): the last one, as at normal speed.
                yield return Begin(StageBoard(4, 0, Main1, 8000, 2000));
                _view.Render(StageBoard(4, 0, Main1, 8000, 300, why1: LpChange.Effect), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 500), Hit(DuelEventKind.Damage, 1, 1200) });
                string twoChip = _view.ChangeChip(1);
                var twoWhy = _view.ChangeChipReason(1);
                // A number still in flight from a normal-speed batch (500), then fast-forward with a 1200 hit before it lands:
                // the chip reads −1200 and stays (the old number does not land over it).
                fx.Tempo = 1;
                yield return Begin(StageBoard(4, 0, Main1, 8000, 8000));
                _view.Render(StageBoard(4, 0, Main1, 8000, 7500, why1: LpChange.Effect), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 500) });
                yield return Wait(0.2f);
                bool inFlight = _view.DebugLpNumbers(1).Any(n => n.kind == "big");
                fx.Tempo = 0;
                _view.Render(StageBoard(4, 0, Main1, 8000, 6300, why1: LpChange.Effect), deferTurnDisplay: true);
                fx.Play(new[] { Hit(DuelEventKind.Damage, 1, 1200) });
                yield return Wait(1.2f);
                string stayChip = _view.ChangeChip(1);
                var stayNums = _view.DebugLpNumbers(1);
                fx.Tempo = 1;
                Report($"S1-2e fast-forward: 1200 battle damage at 300 LP: the render's chip \"{atRender}\", after the batch \"{chip}\" {why} "
                       + $"({string.Join(", ", nums.Select(n => $"{n.kind} {n.text}"))}; want \"−1200\" Battle, the chip alone); two hits in a batch (500, 1200 at 2000 LP): "
                       + $"\"{twoChip}\" {twoWhy} (want \"−1200\" Effect); a 500 {(inFlight ? "in flight" : "NOT in flight")} then 1200 fast-forwarded: 1.2 s later "
                       + $"\"{stayChip}\" ({string.Join(", ", stayNums.Select(n => $"{n.kind} {n.text}"))}; want the chip \"−1200\" alone)",
                    chip == "−1200" && why == LpChange.Battle && nums.Count == 1 && nums[0].kind == "chip" && twoChip == "−1200" && twoWhy == LpChange.Effect
                    && inFlight && stayChip == "−1200" && stayNums.Count == 1 && stayNums[0].kind == "chip");
            }

            // ==== S1-2f: the big number over its pop (peak 1.2) and its flight to the chip clears the LP bar, three sizes, both layouts (JAK-126, JAK-98) ====
            {
                var problems = new List<string>();
                var notes = new List<string>();
                int measured = 0;
                foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                    {
                        if (_view.DevPanel != dev) _view.DevPanel = dev;
                        yield return Begin(StageBoard(4, 0, Main1, 8000, 8000));
                        for (int p = 0; p < 2; p++)
                        {
                            fx.Play(new[] { Hit(DuelEventKind.Damage, p, 10000) }); // the biggest number: 84 (JAK-192) at 1.2
                            yield return null;
                            var where = $"{w}x{h} {(dev ? "developer" : "play")} layout, plate {p}";
                            var bar = _view.DebugLpBarRect(p);
                            foreach (float u in new[] { 0f, 0.04f, 0.08f, 0.70f, 0.75f, 0.80f, 0.85f, 0.89f }) // the peak, on down the pop, and the flight to the chip
                            {
                                var big = _view.DebugHitsAt(p, u);
                                if (big.Count != 1) { problems.Add($"{where} at {u:0.00} s: {big.Count} big numbers"); continue; }
                                var (text, r, scale) = big[0];
                                if (u == 0)
                                {
                                    measured++;
                                    if (Mathf.Abs(scale - 1.2f) > 0.01f) problems.Add($"{where}: scale {scale:0.00} at the peak (want 1.20)");
                                    notes.Add($"{where} {r.yMin - bar.yMax:0.0}");
                                }
                                if (r.Overlaps(bar)) problems.Add($"{where} at {u:0.00} s (scale {scale:0.00}): \"{text}\" {Fmt(r)} OVER the LP bar {Fmt(bar)}");
                            }
                            if (!dev && p == 0 && w == 1920) yield return Shot($"s1-pop-{w}x{h}");
                            _view.DebugResetLp(8000, 8000);
                        }
                    }
                }
                Report($"S1-2f the big number as drawn (glyphs, outline and shadow) at its pop's peak (1.2), on down and over its flight to the chip clear the LP bar at 1280x720, 1280x800 and 1920x1080, both layouts "
                       + $"({measured} of 12 measured; gap above the bar at the peak, px: {string.Join(", ", notes)}){(problems.Count > 0 ? ": " + string.Join("; ", problems.Take(6)) : "")}",
                    problems.Count == 0 && measured == 12);
            }
            _view.DevPanel = true;
            yield return Resize(1920, 1080);

            // ==== S1-4a: the ring, the header, the lit plate and the banner change on the same frame ===============================
            // As play has them: the summons in a batch, the new turn alone in the next (the board still holding the last turn's
            // End Phase: the core sends the new turn's phase after), then its phase in a third. JAK-95: the phase is the Battle
            // Phase, the one that still has a banner (Standby's went); the turn banner reads "{NAME}'S TURN · TURN 6".
            var turnBoard = StageBoard(6, 1, Battle, 8000, 8000, monsters: new[] { (0, 1, StageMonster(spare, 1000)), (0, 2, StageMonster(attacker, 1800)) });
            {
                var summoned = new[] { (0, 1, StageMonster(spare, 1000)), (0, 2, StageMonster(attacker, 1800)) };
                yield return Begin(StageBoard(5, 0, End, 8000, 8000));
                var problems = new List<string>();
                int ringFrame = -1, bannerFrame = -1, battleFrames = 0, turnBannerFrames = 0;
                string nameNext = _players[1].Name.Trim();
                static string Short(string phase) => phase.Replace("Main Phase ", "Main ").Replace(" Phase", "");
                static bool IsTurnBanner(string text) => text.Contains("TURN") && text != "BATTLE"; // "YOUR TURN · TURN 6", "{NAME}'S TURN · TURN 6"
                void LookTurn()
                {
                    var d = _view.DebugTurnDisplay;
                    var banner = fx.DebugBanner;
                    var parts = Regex.Split(d.header, "  -  ");
                    string headTurn = parts.Length > 0 ? parts[0] : "", headName = parts.Length > 1 ? parts[1] : "", headPhase = parts.Length > 2 ? parts[2] : "";
                    if (headTurn != d.ringTurn || d.lit < 0 || !headName.StartsWith(_view.PlayerName(d.lit)) || Short(headPhase) != d.ringPhase)
                        problems.Add($"frame {Time.frameCount}: ring \"{d.ringTurn} {d.ringPhase}\", header \"{d.header}\", lit {d.lit}");
                    if (ringFrame < 0 && d.ringTurn == "Turn 6") ringFrame = Time.frameCount;
                    if (bannerFrame < 0 && IsTurnBanner(banner.text)) bannerFrame = Time.frameCount;
                    if (IsTurnBanner(banner.text) && banner.alpha > 0.01f)
                    {
                        // The new turn's banner: the turn with no phase yet (not the last turn's End Phase).
                        turnBannerFrames++;
                        if (d.ringPhase != "" || d.header != $"Turn 6  -  {nameNext}")
                            problems.Add($"frame {Time.frameCount}: the turn banner showing, ring \"{d.ringTurn} {d.ringPhase}\", header \"{d.header}\" (want \"Turn 6  -  {nameNext}\")");
                    }
                    if (banner.text == "BATTLE" && banner.alpha > 0.01f)
                    {
                        battleFrames++;
                        if (d.ringPhase != "Battle" || !d.header.EndsWith("Battle Phase")) problems.Add($"frame {Time.frameCount}: BATTLE showing, ring \"{d.ringPhase}\", header \"{d.header}\"");
                    }
                }
                System.Collections.IEnumerator Step(BoardState board, params DuelEvent[] batch)
                {
                    _view.Render(board, deferTurnDisplay: true);
                    fx.Play(batch);
                    LookTurn();
                    var until = Time.unscaledTime + 3f;
                    while (Time.unscaledTime < until && fx.Busy) { yield return null; LookTurn(); }
                    yield return null;
                    LookTurn();
                }
                yield return Step(StageBoard(5, 0, End, 8000, 8000, monsters: summoned),
                    new DuelEvent { Kind = DuelEventKind.Move, Code = spare, From = new CardRef(spare, 0, Location.Hand, 0), To = new CardRef(spare, 0, Location.MZone, 1), Player = 0 },
                    new DuelEvent { Kind = DuelEventKind.Move, Code = attacker, From = new CardRef(attacker, 0, Location.Hand, 1), To = new CardRef(attacker, 0, Location.MZone, 2), Player = 0 });
                // The new turn alone: drawn first (the ring must still say turn 5), then its banner.
                _view.Render(StageBoard(6, 1, End, 8000, 8000, monsters: summoned), deferTurnDisplay: true);
                var shownAfterRender = _view.DebugTurnDisplay.ringTurn;
                int renderFrame = Time.frameCount;
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 1 } });
                LookTurn();
                var untilTurn = Time.unscaledTime + 3f;
                while (Time.unscaledTime < untilTurn && fx.Busy) { yield return null; LookTurn(); }
                yield return null;
                LookTurn();
                string betweenBatches = _view.DebugTurnDisplay.header; // the new turn's end: still no phase
                if (betweenBatches != $"Turn 6  -  {nameNext}") problems.Add($"after the new turn's batch the header said \"{betweenBatches}\"");
                yield return Step(turnBoard, new DuelEvent { Kind = DuelEventKind.Phase, Player = 1, Amount = Battle });
                Report($"S1-4a the ring, the header and the lit plate agree on every frame, and the new turn shows with no phase until its first "
                       + $"phase does{(problems.Count > 0 ? $" (NOT: {string.Join("; ", problems.Take(4))})" : "")}; after the new turn's render the ring said "
                       + $"\"{shownAfterRender}\" (frame {renderFrame}); the turn banner entered at frame {bannerFrame}, the ring showed Turn 6 at frame {ringFrame}; "
                       + $"{turnBannerFrames} frames of the turn banner, {battleFrames} of BATTLE",
                    problems.Count == 0 && shownAfterRender == "Turn 5" && bannerFrame > 0 && ringFrame == bannerFrame && turnBannerFrames > 0 && battleFrames > 0);
            }

            // ==== S1-4b: after the batch, after a fast-forwarded one, and after one with no turn in it: the board's turn ===========
            {
                var after = _view.DebugShownTurn;
                bool batchOk = after == (6, 1, Battle); // S1-4a's last batch (JAK-95: its Battle Phase, where it was Standby)
                fx.Tempo = 0;
                var ffBoard = StageBoard(7, 0, Main1, 8000, 8000);
                _view.Render(ffBoard, deferTurnDisplay: true);
                fx.Play(new[]
                {
                    new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 0 }, new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Draw },
                    new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Standby }, new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Main1 },
                });
                var afterFf = _view.DebugShownTurn;
                fx.Tempo = 1;
                yield return null;
                _view.Render(StageBoard(7, 0, Battle, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.Negate } });
                var afterQuiet = _view.DebugShownTurn;
                yield return Wait(0.8f);
                Report($"S1-4b the turn shown ends on the board's: after the batch {after} (board 6, 1, {Battle}), after a fast-forwarded batch {afterFf} "
                       + $"(board 7, 0, {Main1}), after a batch with no turn in it {afterQuiet} (board 7, 0, {Battle})",
                    batchOk && afterFf == (7, 0, Main1) && afterQuiet == (7, 0, Battle));
            }

            // ==== S1-4c: a redraw outside the duel's step (a replay jump) shows the board's turn on that frame =====================
            {
                _view.Render(StageBoard(9, 1, Main2, 8000, 8000));
                var d = _view.DebugTurnDisplay;
                var shown = _view.DebugShownTurn;
                Report($"S1-4c a replay jump's redraw shows its turn at once (ring \"{d.ringTurn} {d.ringPhase}\", header \"{d.header}\", lit {d.lit})",
                    shown == (9, 1, Main2) && d.ringTurn == "Turn 9" && d.ringPhase == "Main 2" && d.lit == 1 && d.header.StartsWith("Turn 9  -  "));
            }

            // ==== S1-4d: an older banner still up goes the frame the new turn shows (JAK-126) ======================================
            // JAK-95: there is no END PHASE banner now, and a banner holds the batch its whole length, so the collision is staged
            // the way it can still happen: a BATTLE banner entered, then the new turn shown before it ends (a second Play, as a
            // jump or a step that does not wait would).
            {
                yield return Begin(StageBoard(5, 0, Main1, 8000, 8000));
                _view.Render(StageBoard(5, 0, Battle, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Battle } });
                yield return Wait(0.3f); // mid-hold of its 0.7 s
                float oldUp = fx.DebugBanners.Where(b => b.text == "BATTLE").Select(b => b.alpha).DefaultIfEmpty(0).Max();
                _view.Render(StageBoard(6, 1, End, 8000, 8000), deferTurnDisplay: true);
                int turnFrames = 0, bad = 0;
                string first = "";
                void LookBanners()
                {
                    if (_view.DebugShownTurn.turn != 6) return;
                    turnFrames++;
                    foreach (var b in fx.DebugBanners)
                        if (b.text == "BATTLE" && b.alpha > 0.01f && bad++ == 0)
                            first = $"frame {Time.frameCount}: BATTLE at alpha {b.alpha:0.00} with {string.Join(", ", fx.DebugBanners.Select(x => $"{x.text} {x.alpha:0.00}"))}";
                }
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 1 } });
                LookBanners(); // the frame the new turn shows
                var look = Time.unscaledTime + 0.4f;
                while (Time.unscaledTime < look) { yield return null; LookBanners(); }
                // A jump (Fx.Clear) with a banner up: it goes that frame.
                _view.Render(StageBoard(6, 1, Battle, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.Phase, Player = 1, Amount = Battle } });
                yield return Wait(0.3f);
                int upBeforeClear = fx.DebugBanners.Count;
                fx.Clear();
                var afterClear = fx.DebugBanners;
                var newest = fx.DebugBanner;
                Report($"S1-4d the last turn's BATTLE banner (alpha {oldUp:0.00} as the new turn's batch came) is gone on every frame the new turn shows "
                       + $"({turnFrames} frames, {bad} with it{(first.Length > 0 ? $": {first}" : "")}); Fx.Clear with {upBeforeClear} banner(s) up leaves "
                       + $"{afterClear.Count}, newest \"{newest.text}\"",
                    oldUp > 0.01f && turnFrames > 0 && bad == 0 && upBeforeClear > 0 && afterClear.Count == 0 && newest.text.Length == 0);
            }

            // ==== S1-4e: a jump that stops on a new turn shows it with no phase, not the last turn's End Phase (JAK-126) =============
            // Through the jumps' own drawing (DrawJumped, as ShowJumped and SkipToNextTurn draw), fed the turn messages the jump ran
            // through (NoteTurnEvent, as the duel's listener is). A staged board: a replay records no staged setup to jump through.
            {
                bool flag0 = _turnEventsEndOnNewTurn;
                static string ShortPhase(ushort ph) => ph == 0 ? "" : Ygo.Engine.Phase.Name(ph).Replace("Main Phase ", "Main ").Replace(" Phase", "");
                // First the real wiring: the duel's own message listener fed a new turn, then ShowJumped on the check's own duel
                // (its board as it stands, the way a replay jump ends); then a phase message and ShowJumped again.
                var real = _board;
                OnDuelMessage(new byte[] { Ygo.Engine.Msg.NewTurn, (byte)Math.Max(0, real.TurnPlayer) });
                ShowJumped(0);
                var probeTurn = _view.DebugTurnDisplay;
                ushort realPhase = real.Phase;
                OnDuelMessage(new byte[] { Ygo.Engine.Msg.NewPhase, (byte)(realPhase & 0xff), (byte)(realPhase >> 8) });
                ShowJumped(0);
                var probePhase = _view.DebugTurnDisplay;
                bool probeOk = real.Turn > 0 && realPhase != 0 && probeTurn.ringTurn == $"Turn {real.Turn}" && probeTurn.ringPhase == ""
                               && probePhase.ringPhase == ShortPhase(realPhase);
                _view.DebugEndTurnLatch();
                yield return Begin(StageBoard(7, 0, Main2, 8000, 8000));
                NoteTurnEvent(new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = End });
                NoteTurnEvent(new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 1 });
                DrawJumped(StageBoard(8, 1, End, 8000, 8000)); // the board still holds turn 7's End Phase
                var onNew = _view.DebugTurnDisplay;
                var shownNew = _view.DebugShownTurn;
                // The duel plays on from there: its first phase shows.
                _view.Render(StageBoard(8, 1, Draw, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.Phase, Player = 1, Amount = Draw } });
                var next = _view.DebugTurnDisplay;
                yield return Wait(0.2f);
                // ...and on to that turn's own End Phase: "End", not "no phase yet".
                _view.Render(StageBoard(8, 1, End, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.Phase, Player = 1, Amount = End } });
                var untilEnd = Time.unscaledTime + 3f;
                while (Time.unscaledTime < untilEnd && fx.Busy) yield return null;
                var ownEnd = _view.DebugTurnDisplay;
                // A jump that stops in a turn's own End Phase still shows it.
                NoteTurnEvent(new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 0 });
                NoteTurnEvent(new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = End });
                DrawJumped(StageBoard(9, 0, End, 8000, 8000));
                var inEnd = _view.DebugTurnDisplay;
                _turnEventsEndOnNewTurn = flag0;
                Report($"S1-4e the check's own duel through its listener and ShowJumped: after a new turn message ring \"{probeTurn.ringTurn} {probeTurn.ringPhase}\" "
                       + $"(want Turn {real.Turn}, no phase), after a {ShortPhase(realPhase)} message \"{probePhase.ringTurn} {probePhase.ringPhase}\"; "
                       + $"staged: a jump that stops on turn 8's start: ring \"{onNew.ringTurn} {onNew.ringPhase}\", header \"{onNew.header}\" (want turn 8, no phase); "
                       + $"its Draw Phase then: ring \"{next.ringTurn} {next.ringPhase}\", its own End Phase: ring \"{ownEnd.ringTurn} {ownEnd.ringPhase}\"; a jump that stops in turn 9's End Phase: ring \"{inEnd.ringTurn} {inEnd.ringPhase}\"",
                    shownNew == (8, 1, 0) && onNew.ringTurn == "Turn 8" && onNew.ringPhase == "" && onNew.header.StartsWith("Turn 8") && !onNew.header.Contains("Phase")
                    && next.ringPhase == "Draw" && ownEnd.ringTurn == "Turn 8" && ownEnd.ringPhase == "End" && ownEnd.header.EndsWith("End Phase")
                    && inEnd.ringTurn == "Turn 9" && inEnd.ringPhase == "End" && probeOk);
            }

            // ==== S1-4f: a new turn shows with no phase, then its own phases, its End Phase as "End" (JAK-126 review) ================
            // As play delivers it: each phase a batch of its own after the new turn's; and fast-forwarded, a whole turn in one batch.
            {
                var seen = new List<string>();
                System.Collections.IEnumerator Batch(BoardState b, DuelEvent e)
                {
                    _view.Render(b, deferTurnDisplay: true);
                    fx.Play(new[] { e });
                    var until = Time.unscaledTime + 3f;
                    while (Time.unscaledTime < until && fx.Busy) yield return null;
                    yield return null;
                    seen.Add(_view.DebugTurnDisplay.ringPhase);
                }
                yield return Begin(StageBoard(7, 0, Main2, 8000, 8000));
                yield return Batch(StageBoard(7, 0, End, 8000, 8000), new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = End });
                yield return Batch(StageBoard(8, 1, End, 8000, 8000), new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 1 });
                foreach (var ph in new[] { Draw, Standby, Main1, Main2, End })
                    yield return Batch(StageBoard(8, 1, ph, 8000, 8000), new DuelEvent { Kind = DuelEventKind.Phase, Player = 1, Amount = ph });
                var animated = _view.DebugTurnDisplay;
                // Fast-forward: the new turn alone, then its whole turn in one batch.
                fx.Tempo = 0;
                _view.Render(StageBoard(9, 0, End, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 0 } });
                var ffStart = _view.DebugTurnDisplay;
                _view.Render(StageBoard(9, 0, End, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[]
                {
                    new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Draw }, new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Standby },
                    new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = Main1 }, new DuelEvent { Kind = DuelEventKind.Phase, Player = 0, Amount = End },
                });
                var ffEnd = _view.DebugTurnDisplay;
                fx.Tempo = 1;
                var want = new List<string> { "End", "", "Draw", "Standby", "Main 1", "Main 2", "End" };
                Report($"S1-4f turn 7's End, turn 8 alone, then each phase a batch: the ring said {string.Join(" > ", seen.Select(x => x.Length == 0 ? "(none)" : x))} "
                       + $"(want {string.Join(" > ", want.Select(x => x.Length == 0 ? "(none)" : x))}), header \"{animated.header}\"; fast-forwarded turn 9: "
                       + $"\"{ffStart.ringPhase}\" at its start, \"{ffEnd.ringPhase}\" after its whole turn (want none, then End)",
                    seen.SequenceEqual(want) && animated.header.EndsWith("End Phase") && ffStart.ringTurn == "Turn 9" && ffStart.ringPhase == ""
                    && ffEnd.ringPhase == "End" && ffEnd.header.EndsWith("End Phase"));
            }

            // ==== S1-5a: a chain's callout fades 0.5 s after the chain ends =========================================================
            uint pot = 55144522, raigeki = 12580477, ash = 14558127; // Pot of Greed, Raigeki, Ash Blossom & Joyous Spring
            float CalloutAlpha(uint code)
            {
                var name = _cardPack!.Get(code)?.Name ?? "?";
                var c = _view.DebugCalloutRects.FirstOrDefault(r => r.name == name);
                return c.name == null ? -1 : c.alpha; // -1: gone
            }
            {
                yield return Begin(StageBoard(10, 0, Main1, 8000, 8000));
                _view.DebugCallout(pot, 0, 1);
                yield return Wait(0.3f);
                float chainEnd = Time.unscaledTime;
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.ChainEnd } });
                while (Time.unscaledTime < chainEnd + 0.4f) yield return null;
                float mid = CalloutAlpha(pot);
                while (Time.unscaledTime < chainEnd + 0.5f + 0.35f) yield return null;
                yield return null;
                float end = CalloutAlpha(pot);
                Report($"S1-5a a callout whose chain ends 0.3 s after it: fully shown 0.4 s after the end (alpha {mid:0.00}), gone by 0.85 s and a frame ({(end < 0 ? "gone" : $"alpha {end:0.00}")})",
                    mid >= 0.99f && end <= 0.01f);
            }

            // ==== S1-5b: a new turn fades the callouts as it shows ==================================================================
            {
                yield return Begin(StageBoard(10, 0, Main1, 8000, 8000));
                _view.DebugCallout(raigeki, 1, 1);
                yield return Wait(0.3f);
                _view.Render(StageBoard(11, 1, Draw, 8000, 8000), deferTurnDisplay: true);
                fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.NewTurn, Player = 1 }, new DuelEvent { Kind = DuelEventKind.Phase, Player = 1, Amount = Draw } });
                float turnShown = -1, atTurn = -1, last = 1;
                bool rising = false, goneInTime = false, seenLate = false;
                int framesPast = 0;
                var until = Time.unscaledTime + 2f;
                for (bool first = true; Time.unscaledTime < until; first = false)
                {
                    if (!first) yield return null;
                    var d = _view.DebugTurnDisplay;
                    float a = CalloutAlpha(raigeki);
                    if (turnShown < 0 && d.ringTurn == "Turn 11") { turnShown = Time.unscaledTime; atTurn = a; }
                    if (turnShown < 0) continue;
                    if (a > last + 0.001f) rising = true;
                    if (a >= 0) last = a;
                    // Gone within 0.35 s and a frame: looked at on the second frame past 0.35 s.
                    if (Time.unscaledTime >= turnShown + 0.35f && ++framesPast == 2) goneInTime = a < 0;
                    if (Time.unscaledTime >= turnShown + 0.4f && d.ringTurn == "Turn 11" && a > 0.01f) seenLate = true;
                }
                Report($"S1-5b a callout up as a new turn shows: fading from that frame (alpha {atTurn:0.00} then falling{(rising ? ", ROSE" : "")}), "
                       + $"{(goneInTime ? "gone" : "NOT gone")} within 0.35 s, {(seenLate ? "SEEN" : "not seen")} 0.4 s into the new turn",
                    turnShown > 0 && atTurn >= 0 && !rising && goneInTime && !seenLate);
            }

            // ==== S1-5c: three callouts in a chain, a fourth as the first fades: no two visible callouts overlap ====================
            {
                var notes = new List<string>();
                foreach (bool dev in new[] { false, true })
                {
                    if (_view.DevPanel != dev) _view.DevPanel = dev;
                    yield return Begin(StageBoard(12, 0, Main1, 8000, 8000));
                    int overlaps = 0, frames = 0, maxShown = 0;
                    string first = "";
                    void LookCallouts()
                    {
                        frames++;
                        var shown = _view.DebugCalloutRects.Where(c => c.alpha > 0.05f).ToList();
                        maxShown = Math.Max(maxShown, shown.Count);
                        for (int i = 0; i < shown.Count; i++)
                            for (int j = i + 1; j < shown.Count; j++)
                                if (shown[i].rect.Overlaps(shown[j].rect) && overlaps++ == 0)
                                    first = $"frame {Time.frameCount}: {shown[i].name} ({shown[i].alpha:0.00}) {Fmt(shown[i].rect)} over {shown[j].name} ({shown[j].alpha:0.00}) {Fmt(shown[j].rect)}";
                    }
                    float born = Time.unscaledTime;
                    _view.DebugCallout(pot, 0, 1);
                    var steps = new (float at, uint code, int player, int link)[] { (0.3f, raigeki, 1, 2), (0.6f, ash, 1, 3), (3.0f, spare, 0, 4) };
                    foreach (var step in steps)
                    {
                        while (Time.unscaledTime < born + step.at) { yield return null; LookCallouts(); }
                        _view.DebugCallout(step.code, step.player, step.link);
                    }
                    var until = Time.unscaledTime + 4f;
                    while (Time.unscaledTime < until) { yield return null; LookCallouts(); }
                    notes.Add($"{(dev ? "developer" : "play")} layout: {overlaps} frames overlapping of {frames}, up to {maxShown} shown{(first.Length > 0 ? $" ({first})" : "")}");
                    if (overlaps > 0) notes[notes.Count - 1] = "FAIL " + notes[notes.Count - 1];
                }
                Report($"S1-5c no two visible callouts draw over each other ({string.Join("; ", notes)})", notes.All(n => !n.StartsWith("FAIL")));
            }
            _view.DevPanel = true;

            // ==== S1-7a: the header has no trailing dash ===========================================================================
            {
                const string name = "Bunny Rex";
                var dash = new Regex("^[^ -].*[^ -]$");
                var cases = new List<(string state, string got, string want)>
                {
                    ("before the duel", _view.DebugHeader(0, "", 0, false), "Starting duel..."),
                    ("turn start, no phase", _view.DebugHeader(1, name, 0, false), $"Turn 1  -  {name}"),
                    ("a phase", _view.DebugHeader(5, name, Battle, false), $"Turn 5  -  {name}  -  Battle Phase"),
                    ("replay", _view.DebugHeader(5, name, Main1, true), $"REPLAY  -  Turn 5  -  {name}  -  Main Phase 1"),
                    ("replay before the duel", _view.DebugHeader(0, "", 0, true), "REPLAY  -  Starting duel..."),
                    ("empty name", _view.DebugHeader(5, "", Main1, false), "Turn 5  -  Main Phase 1"),
                };
                _view.TurnCapLast = 40;
                cases.Add(("alley turn cap", _view.DebugHeader(34, name, Main1, false), $"Turn 34 / 40  -  {name}  -  Main Phase 1"));
                _view.TurnCapLast = cap0;
                // And through the real path: a new turn's banner showing turn 1 with no phase yet.
                yield return Begin(StageBoard(1, 0, 0, 8000, 8000));
                // Expected from the duel's own seat name (the check's duel is no tag duel: the plate shows the duelist's name).
                cases.Add(("the real line at a turn's start", _view.DebugTurnDisplay.header, $"Turn 1  -  {_players[0].Name.Trim()}"));
                var wrong = cases.Where(c => c.got != c.want || !dash.IsMatch(c.got)).ToList();
                Report($"S1-7a the header for each state ({string.Join(" | ", cases.Select(c => $"{c.state}: \"{c.got}\""))})"
                       + (wrong.Count > 0 ? $"; WRONG: {string.Join("; ", wrong.Select(c => $"{c.state} \"{c.got}\" (want \"{c.want}\")"))}" : ""), wrong.Count == 0);
                _view.DebugRefreshTurnDisplay();
            }
            yield return null;
        }

        /// <summary>Nested coroutines run as one, so an exception anywhere in them reaches <see cref="BoardStage1Rows"/>'s catch.</summary>
        private static IEnumerator Stage1Flat(IEnumerator root)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                yield return top.Current;
            }
        }

        private static string Fmt(Rect r) => $"({r.xMin:0},{r.yMin:0})-({r.xMax:0},{r.yMax:0})";
    }
}

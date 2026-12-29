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
    /// `-boardcheck`'s JAK-95 stage 2 rows (docs/dev/BOARD-STAGE2-SPEC-2026-12-18.md): two banners a turn in the turn player's
    /// colour, on the centre line; the ring's pulse only when something happens in Standby, Main Phase 2 and End; Reduced
    /// motion; nothing at Tempo 0 or after a jump; the play layout's title not gold. They run after stage 1's rows on staged
    /// boards of their own (the check's duel is paused), at Tempo 1 where a row measures time, and put back the window, the
    /// layout, the mats, the seats' names and partners, the hidden seat, Reduced motion and the tempo on every exit path. They
    /// write no settings and make no card pictures: the staged cards are face down, the mats flat colours the rows make.
    /// </summary>
    public sealed partial class DuelController
    {
        /// <summary>
        /// Stage 2's `-boardmutant` names and every row each one fails, its own row first, then the rows that fail with it
        /// (as the runs show them; BoardStage1Mutants looks here too). Stage 1's mutants that also fail stage 2 rows say so in
        /// BoardStage1MutantNames.
        /// </summary>
        private static readonly (string name, string rows)[] BoardStage2MutantNames =
        {
            ("fivebanners", "S2-1a, S2-4a"), ("longbanner", "S2-1b, S2-1a, S2-5"), ("allred", "S2-2a, S2-2b"),
            ("oldwords", "S2-2b, S2-1a, S1-4a, S1-4d"), ("oldlane", "S2-3"), ("nopulse", "S2-4a, S2-5, S2-6, S3-5b"),
            ("alwayspulse", "S2-4b, S2-1a, S2-4a, S2-6, S3-5b"), ("sweepcalm", "S2-5, S3-5b"), ("ffbanner", "S2-6, S1-4d"), ("goldtitle", "S2-7"),
            ("playglow", "S2-4a"), ("youword", "S2-2b"),
        };

        private IEnumerator BoardStage2Rows(string folder, Action<string, bool> report)
        {
            int width0 = Screen.width, height0 = Screen.height;
            var mode0 = Screen.fullScreenMode;
            float tempo0 = _view.Fx.Tempo;
            bool dev0 = _view.DevPanel, paused0 = _paused, hidden0 = _view.Dialogs.Hidden, ignore0 = BoardView.DebugIgnorePointer, alley0 = _view.AlleyBar;
            bool? reduced0 = FxSettings.ReducedMotionOverride;
            int hiddenSeat0 = _view.HiddenSeat, cap0 = _view.TurnCapLast;
            var (names0, decks0) = _view.DebugNames;
            names0 = (string[])names0.Clone();
            decks0 = (string[])decks0.Clone();
            var partners0 = new[] { _view.DebugPartner(0), _view.DebugPartner(1) };
            var mats0 = new[] { _view.Mat.DebugSave(0), _view.Mat.DebugSave(1) };
            var pending = _view.Prompt.Current;
            _paused = true; // the check's duel holds still under the staged boards
            BoardView.DebugIgnorePointer = true; // the real mouse holds nothing (a press on a card would hold the duel)
            if (BoardView.DebugStage1Mutant.Length > 0) Debug.Log($"board check: S2 rows run with mutant \"{BoardView.DebugStage1Mutant}\"");
            var rows = Stage1Flat(BoardStage2Body(folder, report));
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
                    report($"S2 rows stopped on an exception: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}", false);
                    break;
                }
                yield return current;
            }
            // Put everything back (no yield may run inside a finally, so the rows catch their own exceptions above).
            _view.Fx.Clear();
            _view.Fx.Tempo = tempo0;
            FxSettings.ReducedMotionOverride = reduced0;
            _view.HiddenSeat = hiddenSeat0;
            _view.TurnCapLast = cap0;
            for (int p = 0; p < 2; p++) _view.SetPlayerName(p, names0[p], decks0[p]);
            for (int p = 0; p < 2; p++) _view.SetPartner(p, partners0[p].id.Length > 0 ? partners0[p].id : null, partners0[p].name);
            for (int p = 0; p < 2; p++) _view.Mat.DebugRestore(p, mats0[p]);
            _view.AlleyBar = alley0;
            if (_view.DevPanel != dev0) _view.DevPanel = dev0;
            else { _view.DevPanel = !dev0; _view.DevPanel = dev0; } // the layout (and the title's colour) as it was
            _view.Dialogs.SetHidden(hidden0);
            _view.ClearCallouts();
            _view.HideAttackArrow();
            _view.Render(_board);
            _view.DebugResetLp(_board.Players[0].LifePoints, _board.Players[1].LifePoints);
            _view.ShowChoices(pending, false);
            BoardView.DebugIgnorePointer = ignore0;
            _paused = paused0;
            if (Screen.width != width0 || Screen.height != height0)
            {
                Screen.SetResolution(width0, height0, mode0);
                var until = Time.realtimeSinceStartup + 3;
                while (Time.realtimeSinceStartup < until && (Screen.width != width0 || Screen.height != height0)) yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            report($"S2 rows put the window back ({Screen.width}x{Screen.height}, started {width0}x{height0})", Screen.width == width0 && Screen.height == height0);
        }

        /// <summary>A flat-colour mat picture of the check's own (no card or mat art), so the mat shows exactly <paramref name="hex"/>.</summary>
        private static Texture2D FlatMat(string hex)
        {
            var c = Ui.Hex(hex);
            // The mat draws a picture at 0.75 grey (Playmat.SetTheme): the picture is made brighter so the mat shows the colour.
            var shown = new Color(Mathf.Clamp01(c.r / 0.75f), Mathf.Clamp01(c.g / 0.75f), Mathf.Clamp01(c.b / 0.75f), 1);
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.SetPixels(Enumerable.Repeat(shown, 16).ToArray());
            tex.Apply();
            return tex;
        }

        private IEnumerator BoardStage2Body(string folder, Action<string, bool> Report)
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
            _view.Dialogs.SetHidden(true); // the duel's pending decision stays out of the shots
            const ushort Draw = Ygo.Engine.Phase.Draw, Standby = Ygo.Engine.Phase.Standby, Main1 = Ygo.Engine.Phase.Main1,
                Battle = Ygo.Engine.Phase.BattleStart, Main2 = Ygo.Engine.Phase.Main2, End = Ygo.Engine.Phase.End;
            const string You = "You", Mika = "Mika", Wren = "Shepherd Wren";
            var deck0 = _view.DebugNames.decks;
            void Names(string n0, string n1)
            {
                _view.SetPlayerName(0, n0, deck0.ElementAtOrDefault(0) ?? "");
                _view.SetPlayerName(1, n1, deck0.ElementAtOrDefault(1) ?? "");
            }
            // Face-down cards only: nothing on the staged boards looks up a picture.
            FieldCard Set() => new FieldCard { Code = 0, Position = 0x8, Type = 0x21, Level = 4, IsPublic = false };
            BoardState Board(int turn, int turnPlayer, ushort phase, int hand0 = 5, int hand1 = 5, bool monster = false, bool extra = false)
            {
                var b = StageBoard(turn, turnPlayer, phase, 8000, 8000);
                for (int i = 0; i < hand0; i++) b.Players[0].Hand.Add(Set());
                for (int i = 0; i < hand1; i++) b.Players[1].Hand.Add(Set());
                if (monster) b.Players[turnPlayer].Monsters[2] = Set();
                if (extra) b.Players[1].Monsters[5] = Set();
                return b;
            }
            DuelEvent NewTurn(int p) => new DuelEvent { Kind = DuelEventKind.NewTurn, Player = p };
            DuelEvent PhaseOf(int p, ushort ph) => new DuelEvent { Kind = DuelEventKind.Phase, Player = p, Amount = ph };
            DuelEvent Summon(int p) => new DuelEvent
            {
                Kind = DuelEventKind.Move, Code = 0, Player = p,
                From = new CardRef(0, (byte)p, Location.Hand, 4), To = new CardRef(0, (byte)p, Location.MZone, 2, 0x8),
            };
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
            // One batch as the duel's step plays it: drawn first (the turn shown waits), then animated; sampled every frame
            // until it stops holding the duel, and one frame after.
            System.Collections.IEnumerator Batch(BoardState b, Action sample, params DuelEvent[] events)
            {
                _view.Render(b, deferTurnDisplay: true);
                fx.Play(events);
                sample();
                var until = Time.unscaledTime + 5f;
                while (Time.unscaledTime < until && fx.Busy) { yield return null; sample(); }
                yield return null;
                sample();
            }
            var turnWords = new Regex(@"^(YOUR|.+'S) TURN · TURN (\d+)( / \d+)?$|^TURN (\d+)( / \d+)?$");
            int TurnNumber(string s)
            {
                var m = Regex.Match(s, @"TURN (\d+)(?: ?/ ?\d+)?$");
                return m.Success ? int.Parse(m.Groups[1].Value) : -1;
            }
            int RingNumber(string s)
            {
                var m = Regex.Match(s, @"^Turn (\d+)");
                return m.Success ? int.Parse(m.Groups[1].Value) : -1;
            }
            Color white = Color.white, bright = Ui.Hex("#BDB190"), dark = Ui.Hex("#61130E");
            static bool Near(Color a, Color b, float tol = 0.01f) =>
                Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol;
            static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

            fx.Tempo = 1;
            FxSettings.ReducedMotionOverride = false;
            _view.DevPanel = true;
            yield return Resize(1920, 1080);

            // ==== S2-1a: two banners a turn: the turn's and the Battle Phase's; the three small phases empty, no pulse ============
            {
                _view.HiddenSeat = 1; // you play seat 0
                Names(You, Mika);
                var seen = new HashSet<string>();
                void Look() { foreach (var b in fx.DebugBanners) seen.Add(b.text); }
                yield return Begin(Board(5, 0, End));
                var c0 = fx.BannerCounts;
                float held0 = fx.BannerHeld;
                yield return Batch(Board(6, 1, End), Look, NewTurn(1));
                yield return Batch(Board(6, 1, Draw, hand1: 6), Look, PhaseOf(1, Draw), new DuelEvent { Kind = DuelEventKind.Draw, Player = 1, Amount = 1 });
                yield return Batch(Board(6, 1, Standby, hand1: 6), Look, PhaseOf(1, Standby));
                yield return Batch(Board(6, 1, Main1, hand1: 6), Look, PhaseOf(1, Main1));
                yield return Batch(Board(6, 1, Main1, monster: true), Look, Summon(1));
                yield return Batch(Board(6, 1, Battle, monster: true), Look, PhaseOf(1, Battle));
                yield return Batch(Board(6, 1, Battle, monster: true), Look,
                    new DuelEvent { Kind = DuelEventKind.Attack, Code = 0, Player = 1, From = new CardRef(0, 1, Location.MZone, 2), To = new CardRef(0, 0, 0, 0) },
                    new DuelEvent { Kind = DuelEventKind.Damage, Player = 0, Amount = 1000 }, new DuelEvent { Kind = DuelEventKind.AttackOver });
                yield return Batch(Board(6, 1, Main2, monster: true), Look, PhaseOf(1, Main2));
                yield return Batch(Board(6, 1, End, monster: true), Look, PhaseOf(1, End));
                yield return Batch(Board(7, 0, End, monster: true), Look, NewTurn(0));
                var c1 = fx.BannerCounts;
                float held = fx.BannerHeld - held0, want = 2 * BoardFx.TurnBannerSeconds + BoardFx.BattleBannerSeconds;
                var grew = (c1.turn - c0.turn, c1.battle - c0.battle, c1.pulse - c0.pulse);
                var odd = seen.Where(t => t != "BATTLE" && !turnWords.IsMatch(t)).ToList();
                Report($"S2-1a a scripted turn (new turn, Draw, Standby, Main 1, a summon, Battle, an attack, Main 2, End, new turn) at Tempo 1: "
                       + $"banners seen {string.Join(" | ", seen.Select(t => $"\"{t}\""))}{(odd.Count > 0 ? $" (NOT a turn or BATTLE banner: {string.Join(", ", odd)})" : "")}; "
                       + $"counts grew by {grew} (want (2, 1, 0)); held {held:0.000} s (want {want:0.00} within 0.05)",
                    odd.Count == 0 && seen.Contains("BATTLE") && seen.Count(t => turnWords.IsMatch(t)) == 2 && grew == (2, 1, 0) && Mathf.Abs(held - want) <= 0.05f);
            }

            // ==== S2-1b: each banner is drawn for its whole length, and gone on the frame the batch stops holding ==================
            {
                var notes = new List<string>();
                bool ok = true;
                foreach (float tempo in new[] { 1f, 0.5f })
                {
                    fx.Tempo = tempo;
                    foreach (bool battle in new[] { false, true })
                    {
                        if (battle) yield return Begin(Board(6, 0, Main1));
                        else yield return Begin(Board(5, 1, End));
                        _view.Render(battle ? Board(6, 0, Battle) : Board(6, 0, End), deferTurnDisplay: true);
                        float start = Time.unscaledTime, last = -1, maxDt = 0, heldFor = -1;
                        float barFirst = -1, barLast = -1, wordsFirst = -1, wordsLast = -1;
                        // What actually shows: the bar (a visible width of a pixel or more) and the words (alpha above 0.01).
                        void LookShown()
                        {
                            if (fx.DebugBannerDrawn is not { } d) return;
                            float now = Time.unscaledTime;
                            if (d.screen.width >= 1) { if (barFirst < 0) barFirst = now; barLast = now; }
                            if (d.screen.width >= 1 && d.alpha > 0.01f) { if (wordsFirst < 0) wordsFirst = now; wordsLast = now; }
                        }
                        fx.Play(new[] { battle ? PhaseOf(0, Battle) : NewTurn(0) });
                        if (fx.DebugBannerDrawn != null) last = Time.unscaledTime;
                        LookShown();
                        bool firstSeen = last >= 0, freeClean = false, freed = false;
                        var until = Time.unscaledTime + 4f;
                        while (Time.unscaledTime < until)
                        {
                            yield return null;
                            maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime);
                            bool drawn = fx.DebugBannerDrawn != null;
                            if (drawn) last = Time.unscaledTime;
                            LookShown();
                            if (!freed && !fx.Busy) { freed = true; freeClean = !drawn; heldFor = Time.unscaledTime - start; }
                            if (freed && !drawn) break;
                        }
                        float length = (battle ? BoardFx.BattleBannerSeconds : BoardFx.TurnBannerSeconds) * tempo, shown = last - start;
                        float barShown = barFirst < 0 ? -1 : barLast - barFirst, wordsShown = wordsFirst < 0 ? -1 : wordsLast - wordsFirst;
                        // Frames are sampled, so a span measured between first and last frames is short by up to a frame or two.
                        float tol = 2 * maxDt + 0.02f;
                        bool good = firstSeen && freeClean && Mathf.Abs(shown - length) <= 2 * maxDt + 0.001f
                                    && Mathf.Abs(heldFor - length) <= tol            // the duel waits the banner's whole length
                                    && Mathf.Abs(barShown - length) <= tol           // the bar shows for that length
                                    && Mathf.Abs(wordsShown - 0.9f * length) <= tol; // the words for u 0.05 to 0.95 of it (design D)
                        ok &= good;
                        notes.Add($"{(battle ? "Battle" : "turn")} at Tempo {tempo}: drawn {shown:0.000} s, held {heldFor:0.000} s, the bar shown {barShown:0.000} s, the words {wordsShown:0.000} s "
                                  + $"(want {length:0.00}, {length:0.00}, {length:0.00}, {0.9f * length:0.000}; frames up to {maxDt:0.000} s){(firstSeen ? "" : ", NOT drawn on its first frame")}"
                                  + $"{(freeClean ? "" : ", STILL drawn when the duel was free")}{(good ? "" : " WRONG")}");
                    }
                }
                fx.Tempo = 1;
                Report($"S2-1b {string.Join("; ", notes)}", ok);
            }

            // ==== S2-2a: colour: the turn player's, blue the near seat (yours), red the far seat's; white words at 4.5:1 ==========
            {
                var notes = new List<string>();
                bool ok = true;
                foreach (int hidden in new[] { 1, -1 })
                {
                    _view.HiddenSeat = hidden;
                    Names(hidden == 1 ? You : Wren, Mika);
                    foreach (int seat in new[] { 0, 1 })
                        foreach (bool battle in new[] { false, true })
                        {
                            if (battle)
                            {
                                yield return Begin(Board(4, seat, Main1));
                                _view.Render(Board(4, seat, Battle), deferTurnDisplay: true);
                                fx.Play(new[] { PhaseOf(seat, Battle) });
                            }
                            else
                            {
                                yield return Begin(Board(3, 1 - seat, End));
                                _view.Render(Board(4, seat, End), deferTurnDisplay: true);
                                fx.Play(new[] { NewTurn(seat) });
                            }
                            yield return Wait(battle ? 0.3f : 0.45f);
                            var d = fx.DebugBannerDrawn;
                            var w = fx.DebugBannerWords;
                            bool blue = seat == 0;
                            var wantBar = BoardFx.BannerBar(blue);
                            var wantEdge = BoardFx.BannerEdge(blue);
                            string where = $"{(hidden == 1 ? "you play" : "watching")}, seat {seat} {(battle ? "Battle" : "turn")}";
                            if (d is not { } b || w is not { } words) { ok = false; notes.Add($"{where}: NO banner"); continue; }
                            float cBright = Contrast(white, Over(b.bar, b.bar.a, bright)), cDark = Contrast(white, Over(b.bar, b.bar.a, dark));
                            bool good = Near(b.bar, wantBar) && Mathf.Abs(b.bar.a - 0.92f) <= 0.01f && Near(words.edge, wantEdge) && cBright >= 4.5f && cDark >= 4.5f;
                            ok &= good;
                            notes.Add($"{where} \"{b.text}\": bar {Hex(b.bar)} a{b.bar.a:0.00} (want {Hex(wantBar)} a0.92), edge {Hex(words.edge)} (want {Hex(wantEdge)}), "
                                      + $"white on it {cBright:0.00} / {cDark:0.00}{(good ? "" : " WRONG")}");
                        }
                }
                Report($"S2-2a {string.Join("; ", notes)}", ok);
            }

            // ==== S2-2b: words, case by case; a long name fits or is cut; the number is the ring's and the header's on every frame =
            {
                var cases = new List<(string what, string got, string want)>();
                var notes = new List<string>();
                bool ok = true;
                System.Collections.IEnumerator TurnCase(string what, int hidden, string n0, string n1, int turn, int seat, string want, bool partner = false, int cap = 0)
                {
                    _view.HiddenSeat = hidden;
                    Names(n0, n1);
                    _view.SetPartner(0, partner ? "jak95-staged" : null, partner ? You : "");
                    _view.TurnCapLast = cap;
                    yield return Begin(Board(turn - 1, 1 - seat, End));
                    _view.Render(Board(turn, seat, End), deferTurnDisplay: true);
                    fx.Play(new[] { NewTurn(seat) });
                    yield return Wait(0.3f);
                    cases.Add((what, fx.DebugBanner.text, want));
                }
                yield return TurnCase("you play, your turn", 1, You, Mika, 7, 0, "YOUR TURN · TURN 7");
                yield return TurnCase("you play, their turn", 1, You, Mika, 6, 1, "MIKA'S TURN · TURN 6");
                yield return TurnCase("tag duel, your partner's turn", 1, "Ryo", Mika, 9, 0, "RYO'S TURN · TURN 9", partner: true);
                bool partnerBlue = fx.DebugBannerDrawn is { } pb && Near(pb.bar, BoardFx.BannerBar(true));
                if (!partnerBlue) notes.Add("the partner's banner NOT blue");
                _view.SetPartner(0, null);
                yield return TurnCase("watching, near seat", -1, Wren, Mika, 6, 0, "SHEPHERD WREN'S TURN · TURN 6");
                // A replay of your own duel watches both seats, and your seat's recorded name is "You" (tag: "You & Ryo").
                yield return TurnCase("a replay of your duel, your turn", -1, You, Mika, 8, 0, "YOUR TURN · TURN 8");
                yield return TurnCase("a replay of your tag duel, your turn", -1, "You & Ryo", "Mika & Sol", 9, 0, "YOUR TURN · TURN 9");
                yield return TurnCase("a replay of your duel, their turn", -1, You, Mika, 9, 1, "MIKA'S TURN · TURN 9");
                yield return TurnCase("watching, far seat", -1, Wren, Mika, 7, 1, "MIKA'S TURN · TURN 7");
                yield return TurnCase("alley cap, yours", 1, You, Mika, 34, 0, "YOUR TURN · TURN 34 / 40", cap: 40);
                yield return TurnCase("alley cap, theirs", 1, You, Mika, 34, 1, "MIKA'S TURN · TURN 34 / 40", cap: 40);
                _view.TurnCapLast = 0;
                // The Battle banner.
                _view.HiddenSeat = 1;
                Names(You, Mika);
                yield return Begin(Board(6, 1, Main1));
                _view.Render(Board(6, 1, Battle), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(1, Battle) });
                yield return Wait(0.2f);
                cases.Add(("the Battle banner", fx.DebugBanner.text, "BATTLE"));
                // A 24-letter name (the widest letters): one line at 34 inside the 856 box, nothing cut.
                string w24 = new string('W', 24), long60 = string.Concat(Enumerable.Repeat("MWMWMWMWMW", 6)); // wide letters: too long even at 26
                yield return TurnCase("a 24-letter name", 1, You, w24, 12, 1, $"{w24}'S TURN · TURN 12");
                var fit24 = fx.DebugBannerWords;
                bool fits = fit24 is { } f24 && f24.fontSize == 34 && f24.lines == 1 && f24.preferred <= 856.5f && !fx.DebugBanner.text.Contains("…");
                notes.Add(fit24 is { } a24 ? $"24 letters: size {a24.fontSize}, {a24.lines} line(s), {a24.preferred:0} wide (room 856)" : "24 letters: NO banner");
                // A 60-letter name: down to 26, then the name is cut with "…" and the turn part kept whole.
                yield return TurnCase("a 60-letter name", 1, You, long60, 12, 1, "");
                var fit60 = fx.DebugBannerWords;
                string cut = fx.DebugBanner.text;
                cases.RemoveAt(cases.Count - 1);
                bool cutOk = fit60 is { } f60 && f60.fontSize == 26 && f60.lines == 1 && f60.preferred <= 856.5f && cut.EndsWith("…'S TURN · TURN 12") && cut.StartsWith("MWMWMWMWMW");
                notes.Add(fit60 is { } a60 ? $"60 letters: \"{cut}\" at {a60.fontSize}, {a60.lines} line(s), {a60.preferred:0} wide" : "60 letters: NO banner");
                // Every frame a turn banner is up, its number is the ring's and the header's.
                int frames = 0, wrong = 0;
                string firstWrong = "";
                Names(You, Mika);
                _view.HiddenSeat = 1;
                yield return Begin(Board(10, 0, End));
                void LookNumbers()
                {
                    var b = fx.DebugBanner;
                    if (b.text.Length == 0 || b.text == "BATTLE") return;
                    frames++;
                    var d = _view.DebugTurnDisplay;
                    int n = TurnNumber(b.text), ring = RingNumber(d.ringTurn), head = RingNumber(d.header);
                    if ((n != ring || n != head) && wrong++ == 0) firstWrong = $"frame {Time.frameCount}: banner \"{b.text}\", ring \"{d.ringTurn}\", header \"{d.header}\"";
                }
                yield return Batch(Board(11, 1, End), LookNumbers, NewTurn(1));
                yield return Batch(Board(12, 0, End), LookNumbers, NewTurn(0));
                var bad = cases.Where(c => c.got != c.want).ToList();
                ok = bad.Count == 0 && partnerBlue && fits && cutOk && frames > 0 && wrong == 0;
                Report($"S2-2b words: {string.Join(" | ", cases.Select(c => $"{c.what}: \"{c.got}\""))}"
                       + (bad.Count > 0 ? $"; WRONG: {string.Join("; ", bad.Select(c => $"{c.what} \"{c.got}\" (want \"{c.want}\")"))}" : "")
                       + $"; {string.Join("; ", notes)}; the number agrees with the ring and the header on {frames - wrong} of {frames} frames{(firstWrong.Length > 0 ? $" ({firstWrong})" : "")}",
                    ok);
            }

            // ==== S2-3: geometry: 56 high on the centre line, clear of every zone row, hand, plate and the ring =====================
            {
                // The rest rect in screen pixels (design note A), per window and layout (developer = DevPanel on).
                var table = new Dictionary<(int, int, bool), Rect>
                {
                    [(1920, 1080, false)] = Rect.MinMaxRect(504, 487.7f, 1416, 543.7f), [(1920, 1080, true)] = Rect.MinMaxRect(235.2f, 487.7f, 1147.2f, 543.7f),
                    [(1280, 720, false)] = Rect.MinMaxRect(336, 325.1f, 944, 362.5f), [(1280, 720, true)] = Rect.MinMaxRect(156.8f, 325.1f, 764.8f, 362.5f),
                    [(1280, 800, false)] = Rect.MinMaxRect(336, 363.3f, 944, 400.7f), [(1280, 800, true)] = Rect.MinMaxRect(156.8f, 363.3f, 764.8f, 400.7f),
                };
                var problems = new List<string>();
                var notes = new List<string>();
                int measured = 0, motionFrames = 0;
                _view.HiddenSeat = 1;
                Names(You, Mika);
                foreach (var (w, h) in new[] { (1920, 1080), (1280, 800), (1280, 720) })
                {
                    yield return Resize(w, h);
                    foreach (bool dev in new[] { false, true })
                        foreach (bool battle in new[] { false, true })
                        {
                            if (_view.DevPanel != dev) _view.DevPanel = dev;
                            var drawnRects = new List<Rect>();
                            void Sample() { if (fx.DebugBannerDrawn is { } s) drawnRects.Add(s.screen); }
                            if (battle) yield return Begin(Board(6, 1, Main1, extra: true));
                            else yield return Begin(Board(5, 0, End, extra: true));
                            _view.Render(battle ? Board(6, 1, Battle, extra: true) : Board(6, 1, End, extra: true), deferTurnDisplay: true);
                            fx.Play(new[] { battle ? PhaseOf(1, Battle) : NewTurn(1) });
                            Sample();
                            float rest = (battle ? BoardFx.BattleBannerSeconds : BoardFx.TurnBannerSeconds) * 0.45f, began = Time.unscaledTime;
                            while (Time.unscaledTime < began + rest) { yield return null; Sample(); }
                            var where = $"{w}x{h} {(dev ? "developer" : "play")} {(battle ? "Battle" : "turn")}";
                            if (fx.DebugBannerDrawn is not { } d) { problems.Add($"{where}: NO banner at rest"); continue; }
                            measured++;
                            var r = d.screen;
                            float scale = _view.DebugCanvasScale, high = r.height / Mathf.Max(0.0001f, scale);
                            var want = table[(w, h, dev)];
                            bool place = Mathf.Abs(r.xMin - want.xMin) <= 1 && Mathf.Abs(r.xMax - want.xMax) <= 1 && Mathf.Abs(r.yMin - want.yMin) <= 1 && Mathf.Abs(r.yMax - want.yMax) <= 1;
                            if (!place) problems.Add($"{where}: at {Fmt(r)} (want {Fmt(want)} within 1 px)");
                            if (Mathf.Abs(high - 56) > 0.5f) problems.Add($"{where}: {high:0.0} high (want 56)");
                            var field = _view.DebugFieldRect;
                            if (!(r.xMin >= field.xMin - 0.5f && r.xMax <= field.xMax + 0.5f && r.yMin >= field.yMin - 0.5f && r.yMax <= field.yMax + 0.5f))
                                problems.Add($"{where}: outside the field {Fmt(field)}");
                            // On the centre line: the banner's middle is the Extra Monster Zones' middle (the seam), within a pixel.
                            var emz = _view.DebugCentreLineObstacles().First(o => o.what == "emz5").rect;
                            if (Mathf.Abs(r.center.y - emz.center.y) > 1) problems.Add($"{where}: its middle at y {r.center.y:0.0}, the centre line at {emz.center.y:0.0}");
                            var hits = new List<string>();
                            foreach (var (what, o) in _view.DebugCentreLineObstacles())
                            {
                                if (!o.Overlaps(r)) continue;
                                if (what.StartsWith("emz")) continue; // the one crossing allowed (spec): the Extra Monster Zones

                                hits.Add($"{what} {Fmt(o)}");
                            }
                            foreach (var (what, o) in _view.DebugTrayObstacles())
                                if (what.StartsWith("hand") && o.Overlaps(r)) hits.Add($"{what} {Fmt(o)}");
                            if (hits.Count > 0) problems.Add($"{where}: {Fmt(r)} OVER {string.Join(", ", hits.Take(6))}");
                            // Every frame with motion on: nothing drawn outside the rest rect (the bar wipes in place).
                            if (!dev && w == 1920)
                            {
                                var untilEnd = Time.unscaledTime + 2f;
                                while (Time.unscaledTime < untilEnd && fx.DebugBannerDrawn != null) { yield return null; Sample(); }
                                foreach (var s in drawnRects)
                                {
                                    motionFrames++;
                                    if (s.width > 0 && (s.xMin < r.xMin - 0.5f || s.xMax > r.xMax + 0.5f || s.yMin < r.yMin - 0.5f || s.yMax > r.yMax + 0.5f))
                                    { problems.Add($"{where}: a frame drew {Fmt(s)} outside the rest rect {Fmt(r)}"); break; }
                                }
                            }
                            notes.Add($"{where} {Fmt(r)}");
                        }
                }
                _view.DevPanel = true;
                yield return Resize(1920, 1080);
                Report($"S2-3 the banners at rest, 56 high on the centre line, in the note's rect, inside the field, over no Monster or Spell & Trap row, "
                       + $"hand, plate or the ring, its middle on the Extra Monster Zones' ({measured} of 12 measured, {motionFrames} motion frames inside the rest rect)"
                       + $"{(problems.Count > 0 ? ": " + string.Join("; ", problems.Take(8)) : "")}",
                    problems.Count == 0 && measured == 12 && motionFrames > 0);
                Debug.Log($"board check: note S2-3 {string.Join("; ", notes)}");
            }

            // ==== S2-4a: a pulse plays when something happens in the phase, and the thing waits for it ===========================
            {
                _view.HiddenSeat = 1;
                Names(You, Mika);
                var problems = new List<string>();
                // (a) a Move in the Standby Phase.
                yield return Begin(Board(6, 0, Draw));
                _view.Render(Board(6, 0, Standby), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Standby) });
                ushort armed = fx.DebugPulseArmed;
                int earlyOn = 0;
                var quiet = Time.unscaledTime + 0.5f;
                while (Time.unscaledTime < quiet) { yield return null; if (_view.DebugRingPulse.on) earlyOn++; }
                var c0 = fx.BannerCounts;
                _view.Render(Board(6, 0, Standby, hand0: 4, monster: true), deferTurnDisplay: true);
                var ruleDisc = _view.DebugRingLook.disc; // the colour rule's ring colour here, before the pulse
                float start = Time.unscaledTime, firstOn = -1, lastOn = -1, peak = 1, peakAt = -1, maxDt = 0;
                int ringOff = 0, discWritten = 0, rippleOff = 0;
                float headerTop = 0; // the developer layout's header line: it pulses too
                bool devLayout = _view.DevPanel;
                void LookPulse()
                {
                    var p = _view.DebugRingPulse;
                    headerTop = Mathf.Max(headerTop, _view.DebugRingLook.header);
                    var look = _view.DebugRingLook;
                    if (p.on) { if (firstOn < 0) firstOn = Time.unscaledTime; lastOn = Time.unscaledTime; if (p.scale > peak) { peak = p.scale; peakAt = Time.unscaledTime - start; } }
                    if (p.on != look.ripple) rippleOff++;
                    if (_view.DebugTurnDisplay.ringPhase != "Standby") ringOff++;
                    // The ring's colour is the rule's on every frame; the pulse never writes it.
                    if (!Near(look.disc, ruleDisc)) discWritten++;
                }
                fx.Play(new[] { Summon(0) });
                var moveAt = fx.DebugBatchStarts.Where(s => s.kind == DuelEventKind.Move).Select(s => s.at).DefaultIfEmpty(-1).First();
                LookPulse();
                var until = Time.unscaledTime + 3f;
                while (Time.unscaledTime < until && (fx.Busy || _view.DebugRingPulse.on)) { yield return null; maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime); LookPulse(); }
                var c1 = fx.BannerCounts;
                float onFor = firstOn < 0 ? -1 : lastOn - firstOn;
                if (armed != Standby) problems.Add($"armed {armed} after the Standby Phase's batch (want {Standby})");
                if (earlyOn > 0) problems.Add($"a pulse on {earlyOn} frames while nothing happened");
                if (firstOn < 0) problems.Add("NO pulse");
                else
                {
                    if (Mathf.Abs(onFor - BoardFx.PhasePulseSeconds) > 2 * maxDt + 0.001f) problems.Add($"on for {onFor:0.000} s (want 0.3 within two frames of {maxDt:0.000})");
                    if (firstOn - start > 0.001f) problems.Add($"started {firstOn - start:0.000} s after the Move's batch");
                    if (Mathf.Abs(peak - 1.08f) > 0.01f || peakAt > 0.1f) problems.Add($"peak scale {peak:0.000} at {peakAt:0.000} s (want 1.08 within 0.1 s)");
                }
                if (moveAt < BoardFx.PhasePulseSeconds - 0.0001f) problems.Add($"the Move starts {moveAt:0.000} s into its batch (want 0.3 or later)");
                if (c1.pulse - c0.pulse != 1) problems.Add($"{c1.pulse - c0.pulse} pulses counted");
                if (ringOff > 0) problems.Add($"the ring left Standby on {ringOff} frames");
                if (discWritten > 0) problems.Add($"the ring's colour was not the rule's on {discWritten} frames");
                if (rippleOff > 0) problems.Add($"the ripple did not follow the pulse on {rippleOff} frames");
                if (!devLayout) problems.Add("not in the developer layout");
                else if (headerTop <= 0.2f) problems.Add($"the developer layout's header line pulsed to {headerTop:0.00} (want about 0.28)");
                string partA = $"a Move in the Standby Phase: armed {armed}, {earlyOn} early frames on, pulse on {onFor:0.000} s, peak {peak:0.000} at {peakAt:0.000} s, the Move at {moveAt:0.000} s, pulses +{c1.pulse - c0.pulse}";
                // (b) your decision drawn in the armed phase: the pulse plays now and holds nothing.
                yield return Begin(Board(6, 0, Draw));
                _view.Render(Board(6, 0, Standby), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Standby) });
                yield return null;
                float heldBefore = fx.BannerHeld;
                var cb0 = fx.BannerCounts;
                fx.PhaseActivity();
                float aStart = Time.unscaledTime, aFirst = -1, aLast = -1, aDt = 0;
                bool busyAfter = fx.Busy;
                var aUntil = Time.unscaledTime + 1f;
                if (_view.DebugRingPulse.on) aFirst = aLast = aStart;
                while (Time.unscaledTime < aUntil) { yield return null; aDt = Mathf.Max(aDt, Time.unscaledDeltaTime); if (_view.DebugRingPulse.on) { if (aFirst < 0) aFirst = Time.unscaledTime; aLast = Time.unscaledTime; } }
                var cb1 = fx.BannerCounts;
                float aOn = aFirst < 0 ? -1 : aLast - aFirst;
                if (aFirst < 0) problems.Add("PhaseActivity: NO pulse");
                else if (Mathf.Abs(aOn - BoardFx.PhasePulseSeconds) > 2 * aDt + 0.001f) problems.Add($"PhaseActivity: on for {aOn:0.000} s");
                if (Mathf.Abs(fx.BannerHeld - heldBefore) > 0.0001f || busyAfter) problems.Add($"PhaseActivity held the duel ({fx.BannerHeld - heldBefore:0.000} s, busy {busyAfter})");
                if (cb1.pulse - cb0.pulse != 1) problems.Add($"PhaseActivity: {cb1.pulse - cb0.pulse} pulses counted");
                // (c) the play layout: the ring pulses, the top bar does not (its header line is not shown there).
                _view.DevPanel = false;
                yield return Begin(Board(6, 0, Draw));
                _view.Render(Board(6, 0, Standby), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Standby) });
                yield return null;
                var band0 = _view.DebugBar.band;
                fx.PhaseActivity();
                int playOn = 0, barLit = 0, bandChanged = 0;
                var pUntil = Time.unscaledTime + 0.6f;
                while (Time.unscaledTime < pUntil)
                {
                    if (_view.DebugRingPulse.on) playOn++;
                    if (_view.DebugRingLook.header > 0) barLit++;
                    var band = _view.DebugBar.band;
                    if (!Near(band, band0, 0.001f) || Mathf.Abs(band.a - band0.a) > 0.001f) bandChanged++;
                    yield return null;
                }
                _view.DevPanel = true;
                if (playOn == 0) problems.Add("play layout: NO pulse");
                if (barLit > 0) problems.Add($"play layout: the top bar's pulse up on {barLit} frames");
                if (bandChanged > 0) problems.Add($"play layout: the top bar's colour changed on {bandChanged} frames");
                Report($"S2-4a {partA}; PhaseActivity in the armed Standby: on {aOn:0.000} s, held {fx.BannerHeld - heldBefore:0.000} s; the developer layout's header line up to {headerTop:0.00}; "
                       + $"the play layout: pulse on {playOn} frames, the top bar lit on {barLit}{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}",
                    problems.Count == 0);
            }

            // ==== S2-4b: no pulse for an empty phase; the ring's word still changes ===============================================
            {
                _view.HiddenSeat = 1;
                Names(You, Mika);
                var problems = new List<string>();
                int onFrames = 0;
                void Look() { if (_view.DebugRingPulse.on) onFrames++; }
                yield return Begin(Board(6, 0, Draw));
                var c0 = fx.BannerCounts;
                var seenWords = new List<string>();
                var armedAfter = new List<ushort>();
                System.Collections.IEnumerator Step(BoardState b, DuelEvent e)
                {
                    yield return Batch(b, Look, e);
                    var settle = Time.unscaledTime + 0.4f; // and a moment with nothing in it
                    while (Time.unscaledTime < settle) { yield return null; Look(); }
                    seenWords.Add(_view.DebugTurnDisplay.ringPhase);
                    armedAfter.Add(fx.DebugPulseArmed);
                }
                yield return Step(Board(6, 0, Standby), PhaseOf(0, Standby));
                yield return Step(Board(6, 0, Main1), PhaseOf(0, Main1));
                yield return Step(Board(6, 0, Main2), PhaseOf(0, Main2));
                yield return Step(Board(6, 0, End), PhaseOf(0, End));
                yield return Step(Board(7, 1, End), NewTurn(1));
                var c1 = fx.BannerCounts;
                var wantWords = new List<string> { "Standby", "Main 1", "Main 2", "End", "" };
                // Armed after each armable phase's own batch; dropped by the next turn or phase message.
                var wantArmed = new List<ushort> { Standby, 0, Main2, End, 0 };
                if (onFrames > 0) problems.Add($"a pulse on {onFrames} frames");
                if (c1.pulse != c0.pulse) problems.Add($"{c1.pulse - c0.pulse} pulses counted");
                if (!seenWords.SequenceEqual(wantWords)) problems.Add($"the ring said {string.Join(" > ", seenWords.Select(x => x.Length == 0 ? "(none)" : x))}");
                if (!armedAfter.SequenceEqual(wantArmed)) problems.Add($"armed after each: {string.Join(", ", armedAfter)} (want {string.Join(", ", wantArmed)})");
                Report($"S2-4b Standby then Main 1, Main 2 then End, End then a new turn, each phase a batch with nothing in it: the ring said "
                       + $"{string.Join(" > ", seenWords.Select(x => x.Length == 0 ? "(none)" : x))}, armed after each {string.Join(", ", armedAfter)} "
                       + $"(Main 2 dropped by End, End by the new turn), pulses +{c1.pulse - c0.pulse}{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}",
                    problems.Count == 0);
            }

            // ==== S2-5: Reduced motion: banners in place for their whole length; the pulse does not grow =========================
            {
                FxSettings.ReducedMotionOverride = true;
                _view.HiddenSeat = 1;
                Names(You, Mika);
                var problems = new List<string>();
                foreach (bool battle in new[] { false, true })
                {
                    if (battle) yield return Begin(Board(6, 1, Main1));
                    else yield return Begin(Board(5, 0, End));
                    _view.Render(battle ? Board(6, 1, Battle) : Board(6, 1, End), deferTurnDisplay: true);
                    float start = Time.unscaledTime, last = -1, maxDt = 0;
                    var rects = new List<(Rect r, float a)>();
                    int moved = 0;
                    void Look()
                    {
                        if (fx.DebugBannerDrawn is not { } d) return;
                        last = Time.unscaledTime;
                        if (Mathf.Abs(d.offsetX) > 0.001f) moved++;
                        rects.Add((d.screen, d.alpha));
                    }
                    fx.Play(new[] { battle ? PhaseOf(1, Battle) : NewTurn(1) });
                    Look();
                    var until = Time.unscaledTime + 3f;
                    while (Time.unscaledTime < until && (fx.Busy || fx.DebugBannerDrawn != null)) { yield return null; maxDt = Mathf.Max(maxDt, Time.unscaledDeltaTime); Look(); }
                    float length = battle ? BoardFx.BattleBannerSeconds : BoardFx.TurnBannerSeconds, shown = last - start;
                    var rest = rects.Count > 0 ? rects[rects.Count / 2].r : Rect.zero;
                    int clipped = rects.Count(x => x.a > 0 && (Mathf.Abs(x.r.xMin - rest.xMin) > 0.5f || Mathf.Abs(x.r.xMax - rest.xMax) > 0.5f));
                    if (moved > 0) problems.Add($"{(battle ? "Battle" : "turn")}: the words off their place on {moved} frames");
                    if (clipped > 0) problems.Add($"{(battle ? "Battle" : "turn")}: {clipped} frames drawn other than the rest rect");
                    if (Mathf.Abs(shown - length) > 2 * maxDt + 0.001f) problems.Add($"{(battle ? "Battle" : "turn")}: up {shown:0.000} s (want {length:0.00})");
                }
                // The pulse: a Move in the Standby Phase.
                yield return Begin(Board(6, 0, Draw));
                _view.Render(Board(6, 0, Standby), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Standby) });
                yield return null;
                _view.Render(Board(6, 0, Standby, hand0: 4, monster: true), deferTurnDisplay: true);
                fx.Play(new[] { Summon(0) });
                int grew = 0, onFrames = 0;
                float topGlow = 0;
                void LookPulse()
                {
                    var p = _view.DebugRingPulse;
                    if (Mathf.Abs(p.scale - 1) > 0.0001f) grew++;
                    if (p.on) { onFrames++; topGlow = Mathf.Max(topGlow, p.glow); }
                }
                LookPulse();
                var pUntil = Time.unscaledTime + 2f;
                while (Time.unscaledTime < pUntil && (fx.Busy || _view.DebugRingPulse.on)) { yield return null; LookPulse(); }
                if (grew > 0) problems.Add($"the ring's scale off 1 on {grew} frames");
                if (topGlow <= 0.99f) problems.Add($"the pulse's strength reached {topGlow:0.00} (want 1)");
                FxSettings.ReducedMotionOverride = false;
                Report($"S2-5 Reduced motion: the turn and Battle banners in place for their whole length; the pulse on {onFrames} frames, glow up to {topGlow:0.00}, "
                       + $"scale 1{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}", problems.Count == 0);
            }

            // ==== S2-6: nothing at Tempo 0; nothing armed or up after Clear ======================================================
            {
                _view.HiddenSeat = 1;
                Names(You, Mika);
                var problems = new List<string>();
                // (a) Tempo 0: a new turn and its Battle Phase in one batch.
                yield return Begin(Board(7, 0, End));
                var c0 = fx.BannerCounts;
                float h0 = fx.BannerHeld;
                fx.Tempo = 0;
                _view.Render(Board(8, 1, Battle), deferTurnDisplay: true);
                fx.Play(new[] { NewTurn(1), PhaseOf(1, Battle) });
                int drawn = 0, ffFrames = 0;
                if (fx.DebugBannerDrawn != null) drawn++;
                var shown = _view.DebugShownTurn;
                var ffUntil = Time.unscaledTime + 1.2f;
                while (Time.unscaledTime < ffUntil) { yield return null; ffFrames++; if (fx.DebugBannerDrawn != null || fx.DebugBanners.Count > 0) drawn++; }
                fx.Tempo = 1;
                var c1 = fx.BannerCounts;
                if (drawn > 0) problems.Add($"a banner on {drawn} of {ffFrames} frames at Tempo 0");
                if (c1 != c0 || Mathf.Abs(fx.BannerHeld - h0) > 0.0001f) problems.Add($"counts {c0} -> {c1}, held {h0:0.00} -> {fx.BannerHeld:0.00} at Tempo 0");
                if (shown != (8, 1, Battle)) problems.Add($"the turn shown {shown} (want the board's (8, 1, {Battle}))");
                // (b) armed, then Clear: nothing armed, and a later Move plays no pulse.
                yield return Begin(Board(6, 0, Draw));
                _view.Render(Board(6, 0, Standby), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Standby) });
                ushort armedBefore = fx.DebugPulseArmed;
                fx.Clear();
                ushort armedAfter = fx.DebugPulseArmed;
                var cb0 = fx.BannerCounts;
                _view.Render(Board(6, 0, Standby, hand0: 4, monster: true), deferTurnDisplay: true);
                fx.Play(new[] { Summon(0) });
                int pulseFrames = 0, leftovers = 0;
                void LookAfterClear()
                {
                    if (_view.DebugRingPulse.on) pulseFrames++;
                    var look = _view.DebugRingLook;
                    if (look.ripple || look.header > 0) leftovers++;
                }
                LookAfterClear();
                var bUntil = Time.unscaledTime + 1f;
                while (Time.unscaledTime < bUntil) { yield return null; LookAfterClear(); }
                var cb1 = fx.BannerCounts;
                if (armedBefore != Standby) problems.Add($"not armed before Clear ({armedBefore})");
                if (armedAfter != 0) problems.Add($"armed {armedAfter} after Clear");
                if (pulseFrames > 0 || cb1.pulse != cb0.pulse) problems.Add($"a pulse after Clear ({pulseFrames} frames, +{cb1.pulse - cb0.pulse})");
                if (leftovers > 0) problems.Add($"the ripple or the header's pulse up on {leftovers} frames after Clear");
                // (c) Clear with a banner up: none drawn that frame.
                yield return Begin(Board(5, 0, End));
                _view.Render(Board(6, 1, End), deferTurnDisplay: true);
                fx.Play(new[] { NewTurn(1) });
                yield return Wait(0.3f);
                bool upBefore = fx.DebugBannerDrawn != null;
                fx.Clear();
                bool upAfter = fx.DebugBannerDrawn != null || fx.DebugBanners.Count > 0;
                if (!upBefore) problems.Add("no banner up before Clear");
                if (upAfter) problems.Add("a banner still drawn the frame of Clear");
                // (d) a pulse on screen, then a batch at Tempo 0 (a skip): the pulse stops that frame, the ring back to scale 1.
                yield return Begin(Board(6, 0, Draw));
                _view.Render(Board(6, 0, Standby), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Standby) });
                yield return null;
                fx.PhaseActivity();
                yield return Wait(0.05f);
                bool pulseBefore = _view.DebugRingPulse.on;
                fx.Tempo = 0;
                _view.Render(Board(6, 0, Main1), deferTurnDisplay: true);
                fx.Play(new[] { PhaseOf(0, Main1) });
                var after = _view.DebugRingPulse;
                var afterLook = _view.DebugRingLook;
                fx.Tempo = 1;
                if (!pulseBefore) problems.Add("no pulse up before the Tempo 0 batch");
                if (after.on || Mathf.Abs(after.scale - 1) > 0.0001f || afterLook.ripple) problems.Add($"a pulse still up the frame of a Tempo 0 batch (on {after.on}, scale {after.scale:0.000}, ripple {afterLook.ripple})");
                Report($"S2-6 Tempo 0: a new turn and its Battle Phase draw no banner on {ffFrames} frames, counts and hold unchanged, the board's turn shown {shown}; "
                       + $"armed {armedBefore} then Clear: armed {armedAfter}, a later Move plays no pulse; Clear with a banner up: {(upAfter ? "STILL drawn" : "gone that frame")}; "
                       + $"a pulse on screen, then a Tempo 0 batch: {(after.on ? "STILL on" : "stopped that frame")}"
                       + $"{(problems.Count > 0 ? ": " + string.Join("; ", problems) : "")}", problems.Count == 0);
            }

            // ==== S2-7: the play layout's title is not gold, and reads over the brightest and the darkest mat ====================
            {
                _view.AlleyBar = false;
                _view.DevPanel = false; // the play layout (its title shows)
                yield return null;
                var title = _view.DebugBar.title;
                // Classic: the literal, to the value. Ink black: its role, a softer white on purpose, so 11:1 and not 12:1.
                bool classic = UiTheme.Palette == Palette.Classic;
                var want = classic ? Ui.Hex("#E8ECF4") : BoardTheme.InkBlack.TextTitle;
                float least = classic ? 12f : 11f;
                var alleyWant = UiTheme.Resolve(UiTheme.Palette, Place.BackAlley).Text;
                var black = Color.black;
                float edgeBright = Contrast(title, Over(black, 0.8f, bright)), edgeDark = Contrast(title, Over(black, 0.8f, dark)), direct = Contrast(title, bright);
                _view.AlleyBar = true;
                _view.DevPanel = true;
                _view.DevPanel = false;
                var alleyTitle = _view.DebugBar.title;
                _view.AlleyBar = false;
                _view.DevPanel = true;
                bool ok = Near(title, want) && title.a > 0.99f && edgeBright >= least && edgeDark >= least && direct > 1.39f && alleyTitle == alleyWant && (!classic || alleyTitle == UiTheme.BackAlley.Text);
                Report($"S2-7 the play layout's title {Hex(title)} (want {InkHex(want)}, not #FFC940): against its edge over #BDB190 {edgeBright:0.00}, over #61130E {edgeDark:0.00} "
                       + $"(want {least:0} or more), direct over #BDB190 {direct:0.00} (want more than 1.39); the alley bar's title {Hex(alleyTitle)} (want its theme's {Hex(alleyWant)})", ok);
            }

            // ==== Shots: each banner at rest on a bright mat and a dark one, the pulse, a calm turn; 1280x720 and 1920x1080 ======
            {
                _view.HiddenSeat = 1;
                Names(You, Mika);
                _view.DevPanel = false;
                var brightMat = FlatMat("#BDB190");
                var darkMat = FlatMat("#61130E");
                void Mats(Texture2D tex) { for (int p = 0; p < 2; p++) _view.Mat.SetTheme(p, _view.Mat.ThemeOf(p), tex); }
                foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                {
                    yield return Resize(w, h);
                    foreach (var (shot, seat, battle, tex) in new[] { ("turn-blue", 0, false, brightMat), ("battle-blue", 0, true, brightMat), ("turn-red", 1, false, darkMat), ("battle-red", 1, true, darkMat) })
                    {
                        Mats(tex);
                        if (battle) yield return Begin(Board(6, seat, Main1, extra: true));
                        else yield return Begin(Board(5, 1 - seat, End, extra: true));
                        _view.Render(battle ? Board(6, seat, Battle, extra: true) : Board(6, seat, End, extra: true), deferTurnDisplay: true);
                        fx.Play(new[] { battle ? PhaseOf(seat, Battle) : NewTurn(seat) });
                        yield return Wait(battle ? 0.3f : 0.45f);
                        yield return Shot($"s2-{shot}-{w}x{h}");
                    }
                    // The pulse near its peak (u 0.25), on the bright mat.
                    Mats(brightMat);
                    yield return Begin(Board(6, 0, Draw, extra: true));
                    _view.Render(Board(6, 0, Standby, extra: true), deferTurnDisplay: true);
                    fx.Play(new[] { PhaseOf(0, Standby) });
                    yield return null;
                    _view.Render(Board(6, 0, Standby, hand0: 4, monster: true, extra: true), deferTurnDisplay: true);
                    fx.Play(new[] { Summon(0) });
                    yield return Wait(0.06f);
                    yield return Shot($"s2-pulse-{w}x{h}");
                    // A calm turn banner (Reduced motion), at rest, on the dark mat.
                    FxSettings.ReducedMotionOverride = true;
                    Mats(darkMat);
                    yield return Begin(Board(5, 0, End, extra: true));
                    _view.Render(Board(6, 1, End, extra: true), deferTurnDisplay: true);
                    fx.Play(new[] { NewTurn(1) });
                    yield return Wait(0.45f);
                    yield return Shot($"s2-calm-turn-{w}x{h}");
                    FxSettings.ReducedMotionOverride = false;
                }
                fx.Clear();
                _view.DevPanel = true;
                yield return Resize(1920, 1080);
            }
            yield return null;
        }
    }
}

#nullable enable
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>
    /// Dev-only QA launch option: photographs a duel as it plays, at normal speed.
    /// <c>-watchshots &lt;folder&gt; [-watchevery 2.0] [-watchburst 25] [-watchmax 12]</c>: once a duel is on screen, a still every
    /// -watchevery seconds (still-mmss-n.png), a burst of 16 frames ~0.12 s apart every -watchburst seconds (burst-k-00..15.png),
    /// plus a burst when a chain panel shows 2+ links, the turn changes or the phase changes (at most one per 6 s), and end.png
    /// when the result shows. Quits 3 s after the result, or at -watchmax minutes. Changes no game behaviour.
    /// </summary>
    public sealed partial class DuelController
    {
        private bool _watchChainSeen;

        private void StartWatchShots(string folder, string[] args)
        {
            float Num(string name, float fallback)
            {
                var i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0 ? v : fallback;
            }
            StartCoroutine(WatchShots(folder, Num("-watchevery", 2f), Num("-watchburst", 25f), Num("-watchmax", 12f) * 60f));
        }

        private IEnumerator WatchShots(string folder, float every, float burstEvery, float maxSeconds)
        {
            Directory.CreateDirectory(folder);
            _view.ChainShown += _ => _watchChainSeen = true;
            while (_board.Turn < 1) yield return null; // wait for the duel to be on screen
            // Normal speed: this build's own (.qa) preferences domain may hold a fast speed an earlier check saved. Set for this run
            // only (assigned, not through the settings, so nothing is saved).
            speedIndex = NormalSpeed;
            UpdateControls();
            float t0 = Time.realtimeSinceStartup, nextStill = t0 + 1f, nextBurst = t0 + burstEvery, lastBurst = -100f;
            int still = 0, burst = 0, lastTurn = _board.Turn, lastPhase = _board.Phase;
            string Where() => $"turn {_board.Turn} player {_board.TurnPlayer} phase 0x{_board.Phase:x} lp {_board.Players[0].LifePoints}/{_board.Players[1].LifePoints}";
            float resultAt = -1f;
            while (true)
            {
                float now = Time.realtimeSinceStartup;
                if (_announcedResult && resultAt < 0) { resultAt = now; yield return new WaitForSecondsRealtime(1f); Save(Path.Combine(folder, "end.png"), "end " + Where()); }
                if (resultAt >= 0 && now - resultAt >= 3f) break;
                if (now - t0 >= maxSeconds) { Debug.Log("watchshots: -watchmax reached"); break; }
                bool eventBurst = (_watchChainSeen || _board.Turn != lastTurn || _board.Phase != lastPhase) && now - lastBurst >= 6f && !_announcedResult;
                bool timerBurst = now >= nextBurst && !_announcedResult;
                if (eventBurst || timerBurst)
                {
                    string why = timerBurst && !eventBurst ? "timer" : _watchChainSeen ? "chain" : _board.Turn != lastTurn ? "turn" : "phase";
                    _watchChainSeen = false; lastTurn = _board.Turn; lastPhase = _board.Phase;
                    for (int i = 0; i < 16; i++)
                    {
                        Save(Path.Combine(folder, $"burst-{burst}-{i:00}.png"), $"burst {burst} frame {i} ({why}) " + Where());
                        yield return new WaitForSecondsRealtime(0.12f);
                    }
                    burst++; lastBurst = nextBurst = Time.realtimeSinceStartup; nextBurst += burstEvery - 0f;
                    nextStill = Time.realtimeSinceStartup + every;
                    continue;
                }
                lastTurn = _board.Turn; lastPhase = _board.Phase;
                if (now >= nextStill)
                {
                    int s = (int)(now - t0);
                    Save(Path.Combine(folder, $"still-{s / 60:00}{s % 60:00}-{still++}.png"), "still " + Where());
                    nextStill = now + every;
                }
                yield return null;
            }
            Debug.Log($"watchshots: done, {still} stills, {burst} bursts, turn {_board.Turn}, finished: {_announcedResult}");
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }

        private static void Save(string path, string what)
        {
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"watchshots: {Path.GetFileName(path)}: {what}");
        }
    }
}

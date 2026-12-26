using System;
using System.Collections.Generic;

namespace Ygo.Engine.Audio
{
    /// <summary>
    /// Two channels of equal length at <see cref="Sfx.Rate"/>: the polished voices' output (audio S3,
    /// docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 3). Today's sounds stay mono in <see cref="Sfx"/>.
    /// </summary>
    public sealed class Stereo
    {
        public readonly float[] L, R;

        public Stereo(int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            L = new float[length];
            R = new float[length];
        }

        /// <summary>Wraps the two arrays (not copied). ArgumentException if their lengths differ.</summary>
        public Stereo(float[] l, float[] r)
        {
            if (l == null) throw new ArgumentNullException(nameof(l));
            if (r == null) throw new ArgumentNullException(nameof(r));
            if (l.Length != r.Length) throw new ArgumentException($"Stereo: the channels differ in length ({l.Length} and {r.Length})");
            L = l;
            R = r;
        }

        public int Length => L.Length;

        /// <summary>L and R are copies of <paramref name="mono"/>.</summary>
        public static Stereo FromMono(float[] mono) => new Stereo((float[])mono.Clone(), (float[])mono.Clone());

        /// <summary>
        /// Adds <paramref name="other"/> times <paramref name="gain"/> starting at sample <paramref name="at"/>. With
        /// <paramref name="wrap"/>, whatever runs past the end (or starts before 0) wraps around to the start (a loop);
        /// otherwise it is cut off.
        /// </summary>
        public void Add(Stereo other, int at, double gain = 1, bool wrap = false)
        {
            int n = Length;
            if (n == 0) return;
            float g = (float)gain;
            for (int i = 0; i < other.Length; i++)
            {
                int j = at + i;
                if (wrap) j = ((j % n) + n) % n;
                else if (j < 0) continue;
                else if (j >= n) break;
                L[j] += other.L[i] * g;
                R[j] += other.R[i] * g;
            }
        }
    }

    /// <summary>The polished instruments (plan 3.3).</summary>
    public enum Instrument
    {
        Keys, Guitar, Bass, Pad, Glock, Bell, Shaker, Kick, Snare, Clap, Rim, Hat, OpenHat, Crash,
        Accordion, Harmonica, Harpsichord,
    }

    /// <summary>
    /// One instrument's line in one section: notes (<see cref="Notes"/>), a chord-relative pattern (<see cref="Pattern"/>)
    /// or a drum grid (<see cref="Grid"/>), exactly one of them. Each repeats to fill its section.
    /// </summary>
    public sealed class Part
    {
        /// <summary>A <see cref="Sfx.LayerNames"/> name (duel scores) or "mix" (place scores).</summary>
        public string Layer = "bed";
        public Instrument Instrument;
        /// <summary>
        /// "C5:3 G4:3 r:1 G4:1 | ...": a note and its length in eighths (fractions allowed), "r" a rest, "+" stacks notes
        /// ("A3+C#4+E4+A4:8"), "|" between bars, 8 eighths a bar. A lone note may hold over several bars ("E4+F4:16").
        /// </summary>
        public string Notes = "";
        /// <summary>
        /// Chord-relative: tokens 1 3 5 7 8 10 12 15 (from the root in <see cref="Octave"/>), s (shell, E3-D4),
        /// c (the whole chord, G3-F#4), r (rest), "+" stacks, ":" length in eighths. Bars split by "|".
        /// </summary>
        public string Pattern = "";
        /// <summary>16 characters a bar: x 1.0, o 0.6, g 0.35, . none; "|" between bars.</summary>
        public string Grid = "";
        /// <summary>The pattern's root octave (MIDI octave: 2 = C2-B2).</summary>
        public int Octave = 4;
        public double Gain = 1, Pan, Room, Chorus, Strum;
        /// <summary>When 0 or more: the gain moves from <see cref="Gain"/> at the bar's first note to this at its last.</summary>
        public double GainRampTo = -1;
        /// <summary>Tremolo rate in notes per bar (16 = sixteenths); 0 off.</summary>
        public double Tremolo;
        /// <summary>"" every bar of the section; else 1-based bar numbers, e.g. "1" or "8,16".</summary>
        public string Bars = "";
    }

    /// <summary>A section of a score: its chords (one or two a bar) and its parts.</summary>
    public sealed class Section
    {
        /// <summary>intro, A, B, A2, tension, win, lose.</summary>
        public string Name = "";
        /// <summary>"F | Bbmaj7 | Gm7 C7 | F": bars split by "|", two chords in a bar split it in halves.</summary>
        public string Chords = "";
        /// <summary>Intro and tension wrap around (a loop); win and lose ring out for <see cref="TailSeconds"/>.</summary>
        public bool Loops;
        public double TailSeconds = 2.5;
        public List<Part> Parts = new List<Part>();

        /// <summary>The number of bars, from <see cref="Chords"/> (0 when there are none).</summary>
        public int Bars
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Chords)) return 0;
                return Chords.Split('|').Length;
            }
        }
    }

    /// <summary>A score for the polished voices (plan 2.1): sections of parts, some forming the main loop.</summary>
    public sealed class Score
    {
        public string Name = "";
        public double Bpm = 120;
        /// <summary>The tonic's pitch class, C = 0.</summary>
        public int Key;
        /// <summary>major, minor or dorian.</summary>
        public string Mode = "major";
        /// <summary>How late the off-beat eighths land, in sixteenths (as <see cref="Theme.Swing"/>).</summary>
        public double Swing;
        /// <summary>The RMS the <see cref="Everyday"/> layers of the loop are set to (both channels together).</summary>
        public double MixRms = 0.085;
        /// <summary>The layers <see cref="MixRms"/> is set on ("mix" for place scores).</summary>
        public string[] Everyday = { "bed", "drums", "lead" };
        /// <summary>Section names, in order, forming the main loop.</summary>
        public string[] Loop = new string[0];
        public List<Section> Sections = new List<Section>();
    }

    /// <summary>A rendered score: the main loop per layer, and every other section per layer.</summary>
    public sealed class ScoreMusic
    {
        public Score Score = new Score();
        public double BarSeconds;
        /// <summary>Samples in a bar: bar b of a section starts at b × BarSamples.</summary>
        public int BarSamples;
        public int LoopBars;
        /// <summary>Where each loop section starts (bar index in the loop, from 0).</summary>
        public IReadOnlyList<(string section, int bar)> LoopMap = new List<(string, int)>();
        public IReadOnlyList<string> Layers = new List<string>();
        /// <summary>Layer -> the whole loop (LoopBars × BarSamples long); it wraps without a seam.</summary>
        public Dictionary<string, Stereo> Loop = new Dictionary<string, Stereo>();
        /// <summary>
        /// The other sections: name -> layer -> audio. A looping section is Bars × BarSamples long and wraps; one that
        /// doesn't loop is Bars × BarSamples plus its tail, and whatever follows it starts at Bars × BarSamples.
        /// </summary>
        public Dictionary<string, Dictionary<string, Stereo>> Sections = new Dictionary<string, Dictionary<string, Stereo>>();
    }
}

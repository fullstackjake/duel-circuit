using System;
using System.Collections.Generic;
using System.Linq;

namespace Ygo.Engine.Audio
{
    /// <summary>
    /// The audio S3 listening pilot's scores, written out as docs/dev/AUDIO-S3-PILOT-PLAN-2026-12-26.md section 2 gives
    /// them: Home Morning (sketch H1, "the counter cloth"), the Table (sketch T1, "tick and answer"), the two other
    /// sketches (H2, T2, 16 bars each) and the colour appendix. Original tunes written for the brief. Not registered in
    /// <see cref="Sfx.Themes"/>: today's game never plays them (S3 is a pilot; the opt-in comes with S5's score format).
    /// </summary>
    public static class PilotScores
    {
        // ---- Home ---------------------------------------------------------------------------------------------------

        /// <summary>H1's A, bars 1-5 (A2 repeats them).</summary>
        private const string HomeA1to5 =
            "C5:3 G4:3 r:1 G4:1 | A4:1 Bb4:1 C5:2 D5:4 | C5:2 Bb4:2 A4:2 G4:2 | r:2 G4:1 Bb4:1 A4:4 | C5:3 G4:3 r:1 G4:1";

        private const string HomeA = HomeA1to5 + " | A4:1 C5:1 D5:2 E5:4 | F5:2 E5:1 D5:1 C5:4 | r:2 Bb4:1 G4:1 F4:4";

        private const string HomeB =
            "D5:4 C5:2 D5:2 | E5:4 C5:4 | Bb4:2 C5:2 D5:2 F5:2 | E5:6 r:2 | F5:4 E5:2 D5:2 | D5:2 C5:2 A4:4 | Bb4:2 A4:2 G4:2 A4:2 | G4:4 r:4";

        private const string HomeA2 = HomeA1to5 + " | A4:1 C5:1 D5:2 F5:4 | E5:2 D5:1 C5:1 Bb4:4 | r:2 G4:1 Bb4:1 A4:2 r:2";

        private const string HomeAChords = "F | Bbmaj7 | Gm7 C7 | F | F | Dm7 | Bbmaj7 C7 | F";
        private const string HomeBChords = "Bbmaj7 | Am7 | Gm7 | C7 | Dm7 | Bbmaj7 | Gm7 | Csus C7";
        private const string HomeA2Chords = "F | Bbmaj7 | Gm7 C7 | F | F | Dm7 | Bbmaj7 C7 | F C7";

        private static Part RightHand(string notes) =>
            new Part { Layer = "mix", Instrument = Instrument.Keys, Notes = notes, Gain = 1.0, Pan = 0, Room = 0.25 };

        private static Part Walk(double gain = 0.55) =>
            new Part { Layer = "mix", Instrument = Instrument.Keys, Pattern = "1:4 s:4", Octave = 2, Gain = gain, Pan = -0.15, Room = 0.25 };

        private static Part Tenths() =>
            new Part { Layer = "mix", Instrument = Instrument.Keys, Pattern = "1:1 5:1 10:1 5:1 1:1 5:1 10:1 5:1", Octave = 2, Gain = 0.50, Pan = -0.15, Room = 0.25 };

        private static Part ShakerA() =>
            new Part { Layer = "mix", Instrument = Instrument.Shaker, Grid = "..o...o...o...o.", Gain = 0.35, Pan = 0.30, Room = 0.10 };

        private static Part ShakerB() =>
            new Part { Layer = "mix", Instrument = Instrument.Shaker, Grid = "o.x.o.x.o.x.o.x.", Gain = 0.30, Pan = 0.30, Room = 0.10 };

        private static Score Home(string name, double mixRms, params Section[] sections) => new Score
        {
            Name = name, Bpm = 92, Key = 5, Mode = "major", Swing = 0.12, MixRms = mixRms, Everyday = new[] { "mix" },
            Sections = sections.ToList(),
        };

        /// <summary>The Home score's mix RMS: set so the mix measures -25 LUFS (plan 2.2; checked by --score-test).</summary>
        private const double HomeRms = 0.0425;

        /// <summary>"home.morning": H1 in full. Intro 2 bars (once), then the loop A 8, B 8, A2 8 = 24 bars at 92 bpm.</summary>
        public static Score HomeMorning { get; } = WithLoop(Home("home.morning", HomeRms,
            new Section
            {
                Name = "intro", Chords = "F | F", Loops = false,
                Parts =
                {
                    // M1, the Bell: struck C6 on beat 1, its ring settling a fourth lower. The intro only (spec 4.1).
                    new Part { Layer = "mix", Instrument = Instrument.Bell, Notes = "C6:8", Bars = "1", Gain = 0.50, Pan = -0.15, Room = 0.45 },
                    new Part { Layer = "mix", Instrument = Instrument.Keys, Pattern = "1+5:8", Octave = 2, Gain = 0.55, Pan = -0.15, Room = 0.25 },
                },
            },
            new Section { Name = "A", Chords = HomeAChords, Parts = { RightHand(HomeA), Walk(), ShakerA() } },
            new Section { Name = "B", Chords = HomeBChords, Parts = { RightHand(HomeB), Tenths(), ShakerB() } },
            new Section { Name = "A2", Chords = HomeA2Chords, Parts = { RightHand(HomeA2), Tenths(), ShakerA() } }),
            "A", "B", "A2");

        /// <summary>"home.morning.h2": sketch H2, 16 bars (its own A, then H1's B).</summary>
        public static Score HomeSketch2 { get; } = WithLoop(Home("home.morning.h2", HomeRms,
            new Section
            {
                Name = "A", Chords = "F | Bbmaj7 | C7 | F | F | Dm7 | Gm7 C7 | F",
                Parts =
                {
                    RightHand("C5:4 G4:4 | A4:2 Bb4:2 C5:2 D5:2 | E5:4 D5:2 C5:2 | Bb4:2 A4:6 | C5:4 G4:4 | A4:2 Bb4:2 C5:2 D5:2 | C5:2 Bb4:2 A4:2 G4:2 | F4:8"),
                    Walk(), ShakerA(),
                },
            },
            new Section { Name = "B", Chords = HomeBChords, Parts = { RightHand(HomeB), Tenths(), ShakerB() } }),
            "A", "B");

        /// <summary>"colours": H1's first two bars on Accordion, Harmonica and Harpsichord, each over the Keys' walk at 0.4.
        /// No loop: three sections, each 2 bars with a 1 s tail.</summary>
        public static Score Colours { get; } = Home("colours", HomeRms,
            Colour("accordion", Instrument.Accordion), Colour("harmonica", Instrument.Harmonica), Colour("harpsichord", Instrument.Harpsichord));

        private static Section Colour(string name, Instrument instrument) => new Section
        {
            Name = name, Chords = "F | Bbmaj7", Loops = false, TailSeconds = 1.0,
            Parts =
            {
                new Part { Layer = "mix", Instrument = instrument, Notes = "C5:3 G4:3 r:1 G4:1 | A4:1 Bb4:1 C5:2 D5:4", Gain = 1.0, Pan = 0, Room = 0.25 },
                Walk(0.4),
            },
        };

        // ---- The Table ----------------------------------------------------------------------------------------------

        private const string TablePhraseChords = "Am7 | D | Fmaj7 | Esus E";
        private const string TableBChords = "Fmaj7 | G | Am7 | Am7 | Fmaj7 | G | Esus | E";
        private const string TableTensionChords = "Am7 | Am7 | Fmaj7 | Fmaj7 | D | D | Esus | E";

        /// <summary>T1's riff, A: a 4-bar phrase (bar 16 turns into B).</summary>
        private const string RiffA =
            "E5:1.5 D5:1.5 A4:1 r:1 F#5:1 E5:2 | D5:1.5 C5:1.5 A4:1 r:1 B4:1 C5:1 D5:1 | E5:1.5 C5:1.5 A4:1 r:1 G5:1 E5:2 | D5:1.5 B4:1.5 E4:1 r:1 G#4:1 A4:1 B4:1";
        private const string RiffATurn = "D5:1.5 B4:1.5 E4:1 r:1 E5:1 D5:1 B4:1";

        /// <summary>T1's riff, B: an 8-bar phrase, the riff's head then an answer (bar 16 turns back to A).</summary>
        private const string RiffB =
            "E5:1.5 C5:1.5 A4:1 r:4 | r:4 B4:1 D5:1 G5:2 | E5:1.5 D5:1.5 A4:1 r:4 | r:4 C5:1 E5:1 F#5:2 | " +
            "E5:1.5 C5:1.5 A4:1 r:4 | r:4 D5:1 B4:1 G4:2 | A4:1.5 B4:1.5 E5:1 r:4 | r:4 G#4:1 B4:1 D5:2";
        private const string RiffBTurn = "r:4 G#4:1 A4:1 B4:2";

        private const string RiffHead = "E5:1.5 D5:1.5 A4:1 r:4";

        private const string LeadA = "r:4 C6:4 | B5:6 r:2 | A5:4 G5:4 | B5:4 G#5:2 r:2";
        private const string LeadB = "A5:8 | B5:8 | C6:6 r:2 | E6:4 D6:4 | C6:8 | D6:4 B5:4 | A5:4 B5:4 | G#5:6 r:2";
        private const string LeadTension = "A5:8 | C6:8 | A5:8 | G5:8 | F#5:8 | A5:8 | B5:8 | G#5:8";

        private const string BassLine = "1:1.5 1:1.5 5:1 r:1 8:1 1:2";

        private static Part Riff(string notes, string bars = "") =>
            new Part { Layer = "bed", Instrument = Instrument.Guitar, Notes = notes, Bars = bars, Gain = 1.0, Pan = -0.20, Chorus = 0.25, Room = 0.15 };

        private static Part Bass(string pattern, string layer = "bed", double gain = 0.8) =>
            new Part { Layer = layer, Instrument = Instrument.Bass, Pattern = pattern, Octave = 1, Gain = gain, Pan = 0, Room = 0 };

        private static Part PadChords(string pattern) =>
            new Part { Layer = "bed", Instrument = Instrument.Pad, Pattern = pattern, Gain = 0.35, Pan = 0, Room = 0.30 };

        /// <summary>The pad: the whole chord a bar, two-chord bars split in halves.</summary>
        private static string PadPattern(string chords) =>
            string.Join(" | ", chords.Split('|').Select(bar => bar.Trim().Split(' ').Length == 2 ? "c:4 c:4" : "c:8"));

        private static Part Drum(string layer, Instrument instrument, string grid, double gain, double pan, double room = 0, string bars = "") =>
            new Part { Layer = layer, Instrument = instrument, Grid = grid, Gain = gain, Pan = pan, Room = room, Bars = bars };

        /// <summary>A grid of <paramref name="bars"/> bars: <paramref name="last"/> in the last bar, <paramref name="rest"/> before it.</summary>
        private static string Every(int bars, string rest, string last) =>
            string.Join("|", Enumerable.Repeat(rest, bars - 1).Concat(new[] { last }));

        /// <summary>A grid of <paramref name="bars"/> bars: <paramref name="first"/> in the first bar, silence after it.</summary>
        private static string FirstOf(int bars, string first) =>
            string.Join("|", new[] { first }.Concat(Enumerable.Repeat("................", bars - 1)));

        private static Part Lead(string notes) =>
            new Part { Layer = "lead", Instrument = Instrument.Glock, Notes = notes, Gain = 0.55, Pan = 0.30, Room = 0.30 };

        /// <summary>The drums of A and B: the fill in every 8th bar, a crash on bar 1 of each 8.</summary>
        private static IEnumerable<Part> Drums() => new[]
        {
            Drum("drums", Instrument.Kick, "x.......x.x.....", 0.9, 0),
            Drum("drums", Instrument.Snare, Every(8, "....x.......x...", "....x...x.xgxxxx"), 0.7, 0),
            Drum("drums", Instrument.Clap, "....o.......o...", 0.45, 0.10),
            Drum("drums", Instrument.Hat, "x.o.x.o.x.o.x.o.", 0.35, 0.25),
            Drum("drums", Instrument.Crash, FirstOf(8, "x..............."), 0.4, -0.20, 0.3),
        };

        private static IEnumerable<Part> TensionDrums() => new[]
        {
            Drum("drums", Instrument.Kick, "x...x...x...x...", 0.9, 0),
            Drum("drums", Instrument.Snare, "....x.......x...", 0.7, 0),
            Drum("drums", Instrument.Clap, "....o.......o...", 0.45, 0.10),
            Drum("drums", Instrument.Hat, "x.x.x.x.x.x.x.x.", 0.35, 0.25),
        };

        /// <summary>drive, dread, hope and lethal: the same in every duel section (<paramref name="bars"/> long).</summary>
        private static IEnumerable<Part> StateLayers(int bars) => new[]
        {
            // Drive (low LP, either side): sixteenth hats, a pumping octave bass, a snare roll into every 4th bar.
            Drum("drive", Instrument.Hat, "xoooxoooxoooxooo", 0.30, 0.35),
            Bass("1:1 8:1 1:1 8:1 1:1 8:1 1:1 8:1", "drive", 0.45),
            new Part { Layer = "drive", Instrument = Instrument.Snare, Grid = "........xxxxxxxx", Gain = 0.10, GainRampTo = 0.40, Pan = 0,
                       Bars = string.Join(",", Enumerable.Range(1, bars / 4).Select(q => q * 4)) },
            // Dread (you are low): the dominant pedal on E, a minor-second swell every 2 bars, a clock ticking and tocking.
            new Part { Layer = "dread", Instrument = Instrument.Pad, Notes = "E1+E2:8", Gain = 0.50, Pan = 0 },
            new Part { Layer = "dread", Instrument = Instrument.Pad, Notes = "E4+F4:16", Gain = 0.20, Pan = 0, Room = 0.40 },
            Drum("dread", Instrument.Rim, "x.......x.......", 0.25, -0.30),
            Drum("dread", Instrument.Rim, "....x.......x...", 0.25, 0.30),
            // Hope (they are low): the guitar climbing the chord in sixteenths, louder up each bar (0.5 to 1.0 of 0.35).
            new Part { Layer = "hope", Instrument = Instrument.Guitar, Octave = 4, Gain = 0.175, GainRampTo = 0.35, Pan = 0.20, Room = 0.20,
                       Pattern = "1:0.5 3:0.5 5:0.5 8:0.5 3:0.5 5:0.5 8:0.5 10:0.5 5:0.5 8:0.5 10:0.5 12:0.5 8:0.5 10:0.5 12:0.5 15:0.5" },
            // Lethal (an attack that ends the duel): a heartbeat, a low A, a trembling fifth. All dry, centred.
            Drum("lethal", Instrument.Kick, "x.......x.......", 0.8, 0),
            Drum("lethal", Instrument.Kick, ".x.......x......", 0.5, 0),
            new Part { Layer = "lethal", Instrument = Instrument.Pad, Notes = "A1:8", Gain = 0.50, Pan = 0 },
            new Part { Layer = "lethal", Instrument = Instrument.Pad, Notes = "E5:8", Gain = 0.15, Pan = 0, Tremolo = 16 },
        };

        private static Score TableScore(string name, IEnumerable<Section> sections, params string[] loop) => new Score
        {
            Name = name, Bpm = 112, Key = 9, Mode = "dorian", Swing = 0, MixRms = TableRms,
            Everyday = new[] { "bed", "drums", "lead" }, Loop = loop, Sections = sections.ToList(),
        };

        /// <summary>The Table's mix RMS on bed + drums + lead: set so it measures -23 LUFS (plan 2.4; checked by --score-test).</summary>
        private const double TableRms = 0.062;

        private static Section Duel(string name, string chords, bool loops, IEnumerable<Part> parts)
        {
            var s = new Section { Name = name, Chords = chords, Loops = loops };
            s.Parts.AddRange(parts);
            return s;
        }

        private static string Times(int n, string chords) => string.Join(" | ", Enumerable.Repeat(chords, n));

        /// <summary>"table": T1 in full. Intro 4 bars (loops), the loop A 16 + B 16 = 32 bars at 112 bpm, tension 8 (loops),
        /// win 2, lose 2.</summary>
        public static Score Table { get; } = TableScore("table", new[]
        {
            Duel("intro", TablePhraseChords, true, new[]
            {
                // The versus screen: pad, bass and soft hats only, no riff.
                PadChords(PadPattern(TablePhraseChords)), Bass(BassLine),
                Drum("bed", Instrument.Hat, "x.o.x.o.x.o.x.o.", 0.20, 0.25),
            }),
            Duel("A", Times(4, TablePhraseChords), false, new[]
            {
                Riff(RiffA, "1-15"), Riff(RiffATurn, "16"), Bass(BassLine), PadChords(PadPattern(TablePhraseChords)),
                Lead(LeadA),
            }.Concat(Drums()).Concat(StateLayers(16))),
            Duel("B", Times(2, TableBChords), false, new[]
            {
                Riff(RiffB, "1-15"), Riff(RiffBTurn, "16"), Bass(BassLine), PadChords(PadPattern(TableBChords)),
                Lead(LeadB),
            }.Concat(Drums()).Concat(StateLayers(16))),
            Duel("tension", TableTensionChords, true, new[]
            {
                Riff(RiffHead), Bass("1:1 1:1 1:1 1:1 1:1 1:1 8:1 1:1"), PadChords(PadPattern(TableTensionChords)),
                Lead(LeadTension),
            }.Concat(TensionDrums()).Concat(StateLayers(8))),
            // The endings: they replace the win and lose effects in duels; each rings out 2.5 s.
            Duel("win", "Fmaj7 G | A", false, new[]
            {
                new Part { Layer = "bed", Instrument = Instrument.Guitar, Notes = "E5:1.5 D5:1.5 A4:1 r:1 F#5:1 E5:2 | A3+C#4+E4+A4:8",
                           Strum = 0.015, Gain = 1.0, Pan = -0.20, Chorus = 0.25, Room = 0.15 },
                new Part { Layer = "bed", Instrument = Instrument.Glock, Notes = "r:8 | C#6:2 E6:2 A6:4", Gain = 0.55, Pan = 0.30, Room = 0.30 },
                new Part { Layer = "bed", Instrument = Instrument.Bass, Notes = "r:8 | A1:8", Gain = 0.8, Pan = 0 },
                Drum("bed", Instrument.Kick, "x.......x.......|x...............", 0.9, 0),
                Drum("bed", Instrument.Crash, "................|x...............", 0.4, -0.20, 0.3),
            }),
            Duel("lose", "Fmaj7 | Am", false, new[]
            {
                new Part { Layer = "bed", Instrument = Instrument.Guitar, Notes = "E5:2 D5:2 A4:4 | C5:4 B4:4", Gain = 1.0, Pan = -0.20, Chorus = 0.25, Room = 0.40 },
                new Part { Layer = "bed", Instrument = Instrument.Pad, Pattern = "c:8", Gain = 0.35, Pan = 0, Room = 0.40 },
                new Part { Layer = "bed", Instrument = Instrument.Bass, Notes = "F1:8 | A1:8", Gain = 0.8, Pan = 0, Room = 0.40 },
            }),
        }, "A", "B");

        /// <summary>"table.t2": sketch T2, 16 bars (its own A, 8 bars, then T1's B bars 1-8), the same layers as T1.</summary>
        public static Score TableSketch2 { get; } = TableScore("table.t2", new[]
        {
            Duel("A", Times(2, TablePhraseChords), false, new[]
            {
                Riff("A4:1 A4:1 r:0.5 C5:1.5 B4:1 A4:1 r:2 | F#4:1 A4:1 r:0.5 D5:1.5 C5:1 A4:1 r:2 | " +
                     "A4:1 A4:1 r:0.5 C5:1.5 E5:1 D5:1 r:2 | B4:1 A4:1 r:0.5 G#4:1.5 E4:2 r:2"),
                Bass(BassLine), PadChords(PadPattern(TablePhraseChords)), Lead(LeadA),
            }.Concat(Drums()).Concat(StateLayers(8))),
            Duel("B", TableBChords, false, new[]
            {
                Riff(RiffB), Bass(BassLine), PadChords(PadPattern(TableBChords)), Lead(LeadB),
            }.Concat(Drums()).Concat(StateLayers(8))),
        }, "A", "B");

        // ---- All ----------------------------------------------------------------------------------------------------

        private static Score WithLoop(Score score, params string[] loop)
        {
            score.Loop = loop;
            return score;
        }

        /// <summary>Every pilot score by name.</summary>
        public static IReadOnlyDictionary<string, Score> All { get; } =
            new[] { HomeMorning, Table, HomeSketch2, TableSketch2, Colours }.ToDictionary(s => s.Name);
    }
}

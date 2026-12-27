using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Ygo.Engine.AI;

namespace Ygo.Engine.Campaign
{
    /// <summary>One box of Gus's back room (campaign/capsules.txt "box:"): its sets, whether it ships, Gus's note and its vault.</summary>
    public sealed class CapsuleBox
    {
        public string Id = "", Years = "", Note = "";
        public bool Ships;
        public List<(string set, int packs)> Mix = new List<(string set, int packs)>();
        /// <summary>The box's vault as loaded (empty, with a Problem, when there is no vault file).</summary>
        public CapsuleVault Vault = new CapsuleVault();
    }

    /// <summary>
    /// One level ("Tape n" on screen): the offset shift, the toss rule, Gus in round 5, Auto-build allowed; and its pay (JAK-153,
    /// CAPSULE-PAY-PROPOSAL R2): the deposit Gus holds beside a paid seat (returned when round 5 settles), the pay for each win and
    /// each played loss, the finish bonus (one fifth for each round played out, paid at the finish), the 4+ wins prize and the
    /// 5-0 extra. A level line without the pay columns pays 0 (a mod's file keeps the old, unpaid mode).
    /// </summary>
    public sealed class CapsuleLevel
    {
        public int Level, Shift;
        public TossMode Toss = TossMode.Random;   // Random (a coin) or Cpu (the seat calls it); Player is never a level's
        public bool Gus, AutoBuild = true;
        public int Deposit, WinPay, LossPay, FinishBonus, Prize4, Prize5;
    }

    /// <summary>Every tuned number of the mode ("rule:" lines; defaults are the build spec's 3.3).</summary>
    public sealed class CapsuleRules
    {
        /// <summary>FreeBelow is not read from the file (JAK-153): Parse sets it to level 0's seat plus its deposit, the same number
        /// <see cref="CapsulePlay.FreeBelow"/> derives, so a player who can't pay Tape 0 always has the free seat. Kept for readers.</summary>
        public int Packs = 12, Shelf = 3, Rounds = 5, Entry = 700, EntryStep = 200, Frame = 2500, FreeBelow = 700,
            OffsetStart = -160, WinStep = 20, LossStep = -30, OffsetMin = -220, OffsetMax = 60,
            Window = 60, Widen = 20, MinCandidates = 3, ClampMargin = 60, OpenAt = 4;
        public double GusFloor = 0.30;
        /// <summary>The most one sitting may pay in all, round pay and finish together (JAK-153 R2: no sitting pays more). 0 when the
        /// file has no pay-max rule: then nothing pays.</summary>
        public int PayMax;
    }

    /// <summary>
    /// Gus's Time Capsule as data (campaign/capsules.txt; CAPSULE-BUILD-SPEC 3.3): the host, the seats, the rules, the levels, the
    /// boxes with their vaults, and the words (line:, seatline:, arc:). A missing file gives <see cref="Empty"/>: the mode stays
    /// shut and nothing else changes. Problems are listed, never thrown.
    /// </summary>
    public sealed class Capsules
    {
        public const string FileName = "capsules.txt", VaultFolder = "capsule-vault";
        public const string OpenEvent = "capsule", UnlockScene = "capsule-unlock";
        public const string DonePrefix = "capsuledone:", PinEvent = "capsulepin";
        /// <summary>Raised once, by the finished capsule that first leaves every Open box with a finished capsule.</summary>
        public const string AllEvent = "capsuleall";
        public const double Skill = Personality.FullSkill;
        public const uint Salt = 0xCA95u;
        /// <summary>The <c>line:</c> keys the game asks for (the lines pass's R1-R7 rules lines and H1-H4 shelf lines).</summary>
        public static readonly string[] LineKeys = { "r1", "r2", "r3", "r4", "r5", "r6", "r6b", "r7", "h1", "h2", "h3", "h4" };
        /// <summary>The <c>seatline:</c> moments.</summary>
        public static readonly string[] SeatMoments = { "open", "close", "win", "lose" };

        public static readonly Capsules Empty = new Capsules();

        public string Host = "";
        private readonly List<string> _seats = new List<string>();
        private readonly List<CapsuleLevel> _levels = new List<CapsuleLevel>();
        private readonly List<CapsuleBox> _boxes = new List<CapsuleBox>();
        private readonly Dictionary<string, string> _lines = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _seatLines = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly Dictionary<int, string> _arc = new Dictionary<int, string>();

        public IReadOnlyList<string> Seats => _seats;
        public CapsuleRules Rules { get; } = new CapsuleRules();
        public IReadOnlyList<CapsuleLevel> Levels => _levels;
        public IReadOnlyList<CapsuleBox> Boxes => _boxes;
        /// <summary>The boxes a player can open: shipped, with a playable vault.</summary>
        public IEnumerable<CapsuleBox> Open => _boxes.Where(b => b.Ships && b.Vault.Playable);
        public List<string> Problems { get; } = new List<string>();
        /// <summary>The line: keys the file has (for the checks).</summary>
        public IEnumerable<string> LineKeysPresent => _lines.Keys;
        /// <summary>The seatline: characters the file has (for the checks).</summary>
        public IEnumerable<string> SeatLineCharacters => _seatLines.Keys.Select(k => k.Substring(0, k.IndexOf('|')));

        public CapsuleBox? Box(string id) => _boxes.FirstOrDefault(b => b.Id == id);

        /// <summary>The level's rules (null for a level the file doesn't have).</summary>
        public CapsuleLevel? Level(int level) => _levels.FirstOrDefault(l => l.Level == level);

        /// <summary>Open: the Library open (the Gauntlet cleared) and at least one shipped box with a playable vault.</summary>
        public bool IsOpen(Profile p) => p.LibraryOpen && Open.Any();

        /// <summary>Open and the unlock scene not seen: the campaign screen raises <see cref="OpenEvent"/> (the Road's pattern).</summary>
        public bool OpenDue(Profile p) => IsOpen(p) && !p.Seen.Contains(UnlockScene);

        /// <summary>Whether a story trigger is the capsule's: capsule, capsuledone:&lt;0-rounds&gt;, capsulepin, capsuleall.</summary>
        public bool IsTrigger(string trigger)
        {
            if (trigger == OpenEvent || trigger == PinEvent || trigger == AllEvent) return true;
            if (trigger != null && trigger.StartsWith(DonePrefix, StringComparison.Ordinal))
                return int.TryParse(trigger.Substring(DonePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0 && n <= Rules.Rounds
                       && trigger.Substring(DonePrefix.Length) == n.ToString(CultureInfo.InvariantCulture);
            return false;
        }

        // ---- Words --------------------------------------------------------------------------------------------------

        /// <summary>A status or rules line by key, with {name} fields filled from <paramref name="fill"/> ("" for an unknown key).</summary>
        public string Line(string key, IReadOnlyDictionary<string, string>? fill = null)
        {
            if (!_lines.TryGetValue(key ?? "", out var text)) return "";
            if (fill != null) foreach (var kv in fill) text = text.Replace("{" + kv.Key + "}", kv.Value);
            return text;
        }

        /// <summary>One of a character's lines for a moment (open, close, win, lose), picked by <paramref name="seed"/>; "" for none.</summary>
        public string SeatLine(string character, string when, uint seed)
        {
            if (!_seatLines.TryGetValue(character + "|" + when, out var list) || list.Count == 0) return "";
            return list[(int)(Hash.Mix(seed, CardUnlocks.StableHash(character), CardUnlocks.StableHash(when)) % (uint)list.Count)];
        }

        /// <summary>Gus's arc line at exactly this many finished capsules (null for none).</summary>
        public string? ArcLine(int finished) => _arc.TryGetValue(finished, out var t) ? t : null;

        // ---- Loading ------------------------------------------------------------------------------------------------

        /// <summary>
        /// campaign/capsules.txt with each box's vault from campaign/capsule-vault/&lt;id&gt;.txt (a box with no file has an empty vault).
        /// A missing capsules.txt gives <see cref="Empty"/>.
        /// </summary>
        public static Capsules Load(string campaignDir, IEnumerable<Personality> roster, Func<uint, bool>? cardExists = null)
        {
            var path = Path.Combine(campaignDir, FileName);
            string text;
            try
            {
                if (!File.Exists(path)) return Empty;
                text = File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return Empty; }
            string? Vault(string id)
            {
                try
                {
                    var p = Path.Combine(campaignDir, VaultFolder, id + ".txt");
                    return File.Exists(p) ? File.ReadAllText(p) : null;
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return null; }
            }
            return Parse(text, roster, Vault, cardExists);
        }

        /// <summary>
        /// Parses capsules.txt. <paramref name="vaultText"/> gives a box's vault text by id (null: no vault). Every problem is a
        /// <see cref="Problems"/> line: an unknown key or rule, a bad number, a character with no profile, a missing level, a box line
        /// that can't be read, ships yes on a box whose vault is missing, mismatched or not Playable, a seatline for a character
        /// not seated or hosting.
        /// </summary>
        public static Capsules Parse(string text, IEnumerable<Personality> roster, Func<string, string?> vaultText, Func<uint, bool>? cardExists = null)
        {
            var c = new Capsules();
            var problems = c.Problems;
            var characters = new HashSet<string>((roster ?? Enumerable.Empty<Personality>()).Select(p => p.Id), StringComparer.Ordinal);
            var seatLines = new List<(string who, string where)>();
            int lineNo = 0;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                var colon = line.IndexOf(':');
                if (colon <= 0) { problems.Add($"line {lineNo}: no \"key:\""); continue; }
                var key = line.Substring(0, colon).Trim().ToLowerInvariant();
                var value = line.Substring(colon + 1).Trim();
                string where = $"line {lineNo} ({key})";
                switch (key)
                {
                    case "host":
                        if (c.Host.Length > 0) problems.Add($"{where}: a second host");
                        c.Host = Road.StripComment(value);
                        if (!characters.Contains(c.Host)) problems.Add($"{where}: host \"{c.Host}\" has no profile");
                        break;
                    case "seats":
                        foreach (var id in Road.Words(Road.StripComment(value)))
                        {
                            if (!characters.Contains(id)) problems.Add($"{where}: seat \"{id}\" has no profile");
                            if (c._seats.Contains(id)) problems.Add($"{where}: seat \"{id}\" listed twice");
                            else c._seats.Add(id);
                        }
                        break;
                    case "rule":
                        foreach (var part in Road.Fields(Road.StripComment(value)))
                            if (part.Length > 0) c.ApplyRule(part, msg => problems.Add($"{where}: {msg}"));
                        break;
                    case "level": c.ParseLevel(Road.StripComment(value), msg => problems.Add($"{where}: {msg}")); break;
                    case "box": c.ParseBox(value, msg => problems.Add($"{where}: {msg}")); break;
                    case "line":
                    {
                        int bar = value.IndexOf('|');
                        var k = bar < 0 ? "" : value.Substring(0, bar).Trim().ToLowerInvariant();
                        var t = bar < 0 ? "" : value.Substring(bar + 1).Trim();
                        if (k.Length == 0 || t.Length == 0) problems.Add($"{where}: want \"line: <key> | <text>\"");
                        else if (c._lines.ContainsKey(k)) problems.Add($"{where}: line \"{k}\" given twice");
                        else c._lines[k] = t;
                        break;
                    }
                    case "seatline":
                    {
                        var f = value.Split(new[] { '|' }, 3).Select(x => x.Trim()).ToArray();
                        if (f.Length != 3 || f[0].Length == 0 || f[2].Length == 0 || !SeatMoments.Contains(f[1])) { problems.Add($"{where}: want \"seatline: <character> | open|close|win|lose | <text>\""); break; }
                        var k = f[0] + "|" + f[1];
                        if (!c._seatLines.TryGetValue(k, out var list)) c._seatLines[k] = list = new List<string>();
                        list.Add(f[2]);
                        seatLines.Add((f[0], where));
                        break;
                    }
                    case "arc":
                    {
                        int bar = value.IndexOf('|');
                        var t = bar < 0 ? "" : value.Substring(bar + 1).Trim();
                        if (bar < 0 || !int.TryParse(value.Substring(0, bar).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1 || t.Length == 0)
                            problems.Add($"{where}: want \"arc: <finished count> | <text>\"");
                        else if (c._arc.ContainsKey(n)) problems.Add($"{where}: arc {n} given twice");
                        else c._arc[n] = t;
                        break;
                    }
                    default: problems.Add($"{where}: unknown key"); break;
                }
            }
            if (c.Host.Length == 0) problems.Add("no host: line");
            if (c._seats.Count < c.Rules.Rounds) problems.Add($"seats: {c._seats.Count} characters for {c.Rules.Rounds} rounds (a capsule never repeats one)");
            if (c._seats.Contains(c.Host)) problems.Add($"seats: the host \"{c.Host}\" is also a seat");
            foreach (var (who, where) in seatLines)
                if (who != c.Host && !c._seats.Contains(who)) problems.Add($"{where}: seatline for \"{who}\", not in seats: or host:");
            c._levels.Sort((a, b) => a.Level.CompareTo(b.Level));
            for (int i = 0; i < c._levels.Count; i++)
                if (c._levels[i].Level != i) { problems.Add($"levels: want 0, 1, 2... in order with none missing (found {string.Join(", ", c._levels.Select(l => l.Level))})"); break; }
            if (c._levels.Count == 0) problems.Add("no level: lines");
            else if (!c._levels[0].AutoBuild) problems.Add("level 0 must allow Auto-build");
            if (c.Rules.OffsetMin > c.Rules.OffsetMax) problems.Add($"rule: offset-min {c.Rules.OffsetMin} above offset-max {c.Rules.OffsetMax}");
            if (c.Rules.Shelf < 1 || c.Rules.Rounds < 1 || c.Rules.Packs < 1 || c.Rules.MinCandidates < 1 || c.Rules.Window < 0 || c.Rules.Widen < 1)
                problems.Add("rule: shelf, rounds, packs, min-candidates and widen must be at least 1, window at least 0");
            if (c.Rules.Entry < 0 || c.Rules.EntryStep < 0 || c.Rules.Frame < 0) problems.Add("rule: no price may be negative");
            // JAK-153: the free seat is offered under exactly what Tape 0 costs to sit (seat + deposit), so no DP leaves you locked out.
            c.Rules.FreeBelow = c.Rules.Entry + Math.Max(0, c._levels.FirstOrDefault(l => l.Level == 0)?.Deposit ?? 0);
            if (c.Rules.PayMax < 0) problems.Add("rule: pay-max may not be negative");
            if (c.Rules.PayMax == 0 && c._levels.Any(l => l.Deposit + l.WinPay + l.LossPay + l.FinishBonus + l.Prize4 + l.Prize5 > 0))
                problems.Add("rule: the levels have pay columns but there is no pay-max rule (no sitting pays without one)");

            foreach (var box in c._boxes)
            {
                string? vt = null;
                try { vt = vaultText?.Invoke(box.Id); } catch (Exception e) { problems.Add($"box {box.Id}: its vault can't be read ({e.Message})"); }
                if (vt != null) box.Vault = CapsuleVault.Parse(vt, cardExists);
                else box.Vault.Problems.Add($"no vault for box {box.Id}");
                if (!box.Ships) continue;
                if (vt == null) { problems.Add($"box {box.Id}: ships yes, but it has no vault ({VaultFolder}/{box.Id}.txt)"); continue; }
                if (box.Vault.Box != box.Id) problems.Add($"box {box.Id}: ships yes, but its vault is for box \"{box.Vault.Box}\"");
                if (!box.Vault.Mix.SequenceEqual(box.Mix)) problems.Add($"box {box.Id}: ships yes, but its vault's packs ({string.Join(",", box.Vault.Mix.Select(m => m.set + ":" + m.packs))}) differ from the box line's");
                if (box.Mix.Sum(m => m.packs) != c.Rules.Packs) problems.Add($"box {box.Id}: ships yes, but its mix is {box.Mix.Sum(m => m.packs)} packs, rule packs {c.Rules.Packs}");
                if (!box.Vault.Playable) problems.Add($"box {box.Id}: ships yes, but its vault isn't Playable ({box.Vault.Problems.Count} problems; rated: \"{box.Vault.RatedStamp}\")");
            }
            return c;
        }

        private void ApplyRule(string part, Action<string> problem)
        {
            var t = Road.Words(part);
            if (t.Length != 2) { problem($"want \"<key> <number>\" in \"{part}\""); return; }
            var r = Rules;
            if (t[0] == "gus-floor")
            {
                if (double.TryParse(t[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d >= 0 && d <= 1) r.GusFloor = d;
                else problem($"gus-floor \"{t[1]}\" is not a chance from 0 to 1");
                return;
            }
            if (!int.TryParse(t[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n)) { problem($"{t[0]} \"{t[1]}\" is not a whole number"); return; }
            switch (t[0])
            {
                case "packs": r.Packs = n; break;
                case "shelf": r.Shelf = n; break;
                case "rounds": r.Rounds = n; break;
                case "entry": r.Entry = n; break;
                case "entry-step": r.EntryStep = n; break;
                case "frame": r.Frame = n; break;
                case "free-below": problem("free-below is retired (JAK-153): the free seat is offered under level 0's seat plus its deposit"); break;
                case "offset-start": r.OffsetStart = n; break;
                case "win-step": r.WinStep = n; break;
                case "loss-step": r.LossStep = n; break;
                case "offset-min": r.OffsetMin = n; break;
                case "offset-max": r.OffsetMax = n; break;
                case "window": r.Window = n; break;
                case "widen": r.Widen = n; break;
                case "min-candidates": r.MinCandidates = n; break;
                case "clamp-margin": r.ClampMargin = n; break;
                case "open-at": r.OpenAt = n; break;
                case "pay-max": r.PayMax = n; break;
                default: problem($"unknown rule \"{t[0]}\""); break;
            }
        }

        /// <summary>The level line's pay columns, each optional and at most once (a level without them pays 0).</summary>
        private static readonly string[] PayKeys = { "deposit", "win", "loss", "finish", "prize4", "prize5" };

        private void ParseLevel(string value, Action<string> problem)
        {
            const string want = "want \"level: <n> | shift <n> | toss random|cpu | gus yes|no | autobuild yes|no [| deposit <n> | win <n> | loss <n> | finish <n> | prize4 <n> | prize5 <n>]\"";
            var f = Road.Fields(value);
            if (f.Length < 5 || f.Length > 5 + PayKeys.Length || !int.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out var level))
            { problem(want); return; }
            var l = new CapsuleLevel { Level = level };
            bool ok = true;
            var seen = new HashSet<string>();
            for (int i = 1; i < f.Length; i++)
            {
                var w = Road.Words(f[i]);
                if (w.Length != 2) { ok = false; continue; }
                if (!seen.Add(w[0])) { problem($"level {level}: \"{w[0]}\" given twice"); ok = false; continue; }
                if (Array.IndexOf(PayKeys, w[0]) >= 0)
                {
                    if (!int.TryParse(w[1], NumberStyles.None, CultureInfo.InvariantCulture, out var dp)) { problem($"level {level}: {w[0]} \"{w[1]}\" is not a whole number of DP"); ok = false; continue; }
                    switch (w[0])
                    {
                        case "deposit": l.Deposit = dp; break;
                        case "win": l.WinPay = dp; break;
                        case "loss": l.LossPay = dp; break;
                        case "finish": l.FinishBonus = dp; break;
                        case "prize4": l.Prize4 = dp; break;
                        case "prize5": l.Prize5 = dp; break;
                    }
                    continue;
                }
                switch (w[0])
                {
                    case "shift": ok &= int.TryParse(w[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out l.Shift); break;
                    case "toss":
                        if (w[1] == "random") l.Toss = TossMode.Random;
                        else if (w[1] == "cpu") l.Toss = TossMode.Cpu;
                        else { problem($"level {level}: toss \"{w[1]}\" (want random or cpu)"); ok = false; }
                        break;
                    case "gus": if (w[1] == "yes" || w[1] == "no") l.Gus = w[1] == "yes"; else ok = false; break;
                    case "autobuild": if (w[1] == "yes" || w[1] == "no") l.AutoBuild = w[1] == "yes"; else ok = false; break;
                    default: ok = false; break;
                }
            }
            foreach (var need in new[] { "shift", "toss", "gus", "autobuild" }) if (!seen.Contains(need)) { problem($"level {level}: no \"{need}\""); ok = false; }
            if (!ok) { problem($"level {level}: {want}"); return; }
            if (_levels.Any(x => x.Level == level)) { problem($"level {level} given twice"); return; }
            _levels.Add(l);
        }

        private void ParseBox(string value, Action<string> problem)
        {
            var read = CapsuleVault.Boxes("box: " + value);
            if (read.Count != 1) { problem("want \"box: <id> | <years> | <SET>:<packs>,... | ships yes|no | <Gus's note>\""); return; }
            var (id, years, mix) = read[0];
            if (_boxes.Any(b => b.Id == id)) { problem($"box {id} listed twice"); return; }
            var f = value.Split('|').Select(x => x.Trim()).ToArray();
            var box = new CapsuleBox { Id = id, Years = years, Mix = mix };
            if (f.Length >= 4)
            {
                if (f[3] == "ships yes") box.Ships = true;
                else if (f[3] != "ships no") problem($"box {id}: \"{f[3]}\" (want ships yes or ships no)");
            }
            if (f.Length >= 5) box.Note = string.Join(" | ", f.Skip(4));
            _boxes.Add(box);
        }
    }
}

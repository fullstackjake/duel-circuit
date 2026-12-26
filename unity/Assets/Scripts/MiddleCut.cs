using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-194: a long one-line title cut on whole words so its distinguishing end shows: "LEGENDARY DUELISTS: … VOLCANO",
    /// "… CRYSTAL REVENGE". Used by the poster title (<see cref="PosterView"/>: Locker tiles, the Titles tab's plate preview,
    /// the duel board's plate) and by the Locker tile's name line.
    /// </summary>
    public static class MiddleCut
    {
        /// <summary>The mark put where words were taken out.</summary>
        public const string Mark = "…";

        /// <summary>For checks (`-campaignmutant endcut`): <see cref="Cut"/> and <see cref="OneLine"/> cut at the end again (as JAK-191 did).</summary>
        public static bool DebugEndCut;

        /// <summary>For checks (the Locker's build-time row): <see cref="OneLine"/> shrinks but never cuts (the cost without the cut).</summary>
        public static bool DebugNoCut;

        /// <summary>For checks: forgets <see cref="OneLine"/>'s kept results, so the next build measures as a first open does.</summary>
        public static void DebugClearCache() => Cache.Clear();

        /// <summary>
        /// <paramref name="text"/> as it fits: unchanged when <paramref name="fits"/> says it does. Else the first cut that fits
        /// and that no sibling could also read as (<paramref name="siblings"/>, the other titles shown beside it, as drawn: a
        /// sibling reads alike when it starts with the cut's head and ends with its tail), in this order:
        /// (b) whole words on both sides, "BATTLES OF … GALLERY"; (c) the start dropped, whole words at the end, "… CRYSTAL
        /// REVENGE"; (d) whole words at the start only, "CYBERNETIC …"; (e) a mid-word cut ("ABCDEFG…XYZ", about a third kept at
        /// the end), reached only by a single word or when no whole-word cut above fits and tells the title apart. Within a level
        /// the cut keeping the most characters wins (ties: more at the end). When no cut tells it apart, the same order without
        /// that test. "" stays ""; when nothing fits at all, <see cref="Mark"/>. Cheap: candidates are made in that order and
        /// measured first; the sibling test runs only on one that fits.
        /// </summary>
        public static string Cut(string text, Func<string, bool> fits, IEnumerable<string>? siblings = null)
        {
            if (string.IsNullOrEmpty(text) || fits(text)) return text ?? "";
            if (DebugEndCut)
            {
                // The mutant: the longest start that fits, then the mark (the end lost, as JAK-191's cut).
                for (int k = text.Length - 1; k >= 1; k--)
                    if (fits(text.Substring(0, k).TrimEnd() + Mark)) return text.Substring(0, k).TrimEnd() + Mark;
                return Mark;
            }
            var others = Rivals(text, siblings);
            bool Distinct(string head, string tail) => ReadsApart(head, tail, others);

            string? wordFallback = null;
            foreach (var (s, head, tail) in WholeWordShapes(text))
            {
                if (!fits(s)) continue;
                if (Distinct(head, tail)) return s;
                wordFallback ??= s;
            }
            string? midFallback = null;
            foreach (var (s, head, tail) in MidWordShapes(text, fits))
            {
                if (Distinct(head, tail)) return s;
                midFallback ??= s;
                if (others.Count == 0) break;
            }
            return wordFallback ?? midFallback ?? Mark;
        }

        /// <summary>
        /// For checks: every whole-word cut of <paramref name="text"/> in <see cref="Cut"/>'s order (levels b, c, d), and whether
        /// it tells the title apart from <paramref name="siblings"/>.
        /// </summary>
        public static IEnumerable<(string cut, bool distinct)> WholeWordCuts(string text, IEnumerable<string>? siblings = null)
        {
            var others = Rivals(text, siblings);
            foreach (var (s, head, tail) in WholeWordShapes(text)) yield return (s, ReadsApart(head, tail, others));
        }

        /// <summary>Whether a drawn line has its mark touching a letter where words were cut (a mid-word cut).</summary>
        public static bool IsMidWord(string drawn)
        {
            int at = drawn.IndexOf(Mark, StringComparison.Ordinal);
            if (at < 0) return false;
            bool before = at > 0 && drawn[at - 1] != ' ', after = at + Mark.Length < drawn.Length && drawn[at + Mark.Length] != ' ';
            return before || after;
        }

        /// <summary>The other titles (the title itself and empty ones left out).</summary>
        private static List<string> Rivals(string text, IEnumerable<string>? siblings)
        {
            var list = new List<string>();
            if (siblings == null) return list;
            foreach (var o in siblings)
                if (!string.IsNullOrEmpty(o) && o != text) list.Add(o);
            return list;
        }

        private static bool ReadsApart(string head, string tail, List<string> others)
        {
            foreach (var o in others)
                if (o.Length >= head.Length + tail.Length && o.StartsWith(head, StringComparison.Ordinal) && o.EndsWith(tail, StringComparison.Ordinal)) return false;
            return true;
        }

        /// <summary>The whole-word cuts, level by level (b both sides, c the end only, d the start only), most characters first.</summary>
        private static IEnumerable<(string s, string head, string tail)> WholeWordShapes(string text)
        {
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int n = words.Length;
            if (n < 2) yield break;
            // Lengths of the first i words and the last j words, spaces included.
            var headLen = new int[n + 1];
            var tailLen = new int[n + 1];
            for (int i = 1; i <= n; i++) headLen[i] = headLen[i - 1] + words[i - 1].Length + (i > 1 ? 1 : 0);
            for (int j = 1; j <= n; j++) tailLen[j] = tailLen[j - 1] + words[n - j].Length + (j > 1 ? 1 : 0);
            string Head(int i) => string.Join(" ", words, 0, i);
            string Tail(int j) => string.Join(" ", words, n - j, j);
            // (b) i words then j words, at least one dropped between: most kept first, then more at the end.
            var pairs = new List<(int i, int j)>();
            for (int i = 1; i < n; i++)
                for (int j = 1; i + j < n; j++) pairs.Add((i, j));
            pairs.Sort((a, b) =>
            {
                int ka = headLen[a.i] + tailLen[a.j], kb = headLen[b.i] + tailLen[b.j];
                return ka != kb ? kb.CompareTo(ka) : tailLen[b.j].CompareTo(tailLen[a.j]);
            });
            foreach (var (i, j) in pairs) { string h = Head(i), t = Tail(j); yield return ($"{h} {Mark} {t}", h, t); }
            // (c) the end only, longest first.
            for (int j = n - 1; j >= 1; j--) { string t = Tail(j); yield return ($"{Mark} {t}", "", t); }
            // (d) the start only, longest first.
            for (int i = n - 1; i >= 1; i--) { string h = Head(i); yield return ($"{h} {Mark}", h, ""); }
        }

        /// <summary>
        /// The mid-word cuts that fit, most characters first (ties: nearest a third kept at the end; a cut with no end last).
        /// The longest that fits is found by halving with the balanced split, then each length is tried downward from just over it.
        /// </summary>
        private static IEnumerable<(string s, string head, string tail)> MidWordShapes(string text, Func<string, bool> fits)
        {
            int n = text.Length;
            (string s, string head, string tail)? Make(int h, int t)
            {
                if (h < 1 || t < 0 || h + t >= n) return null;
                if (char.IsHighSurrogate(text[h - 1]) || (t > 0 && char.IsLowSurrogate(text[n - t]))) return null;
                if (text.Substring(h, n - h - t).Trim().Length == 0) return null;
                string head = text.Substring(0, h).TrimEnd(), tail = t > 0 ? text.Substring(n - t).TrimStart() : "";
                if (head.Length == 0) return null;
                bool headWord = text[h] == ' ' || text[h - 1] == ' ', tailWord = t > 0 && (text[n - t - 1] == ' ' || text[n - t] == ' ');
                string s = head + (headWord && t > 0 ? " " : "") + Mark + (tailWord ? " " : "") + tail;
                return (s, head, tail);
            }
            int Balanced(int k) => k >= 3 ? Math.Max(1, (int)Math.Round(k / 3.0)) : 0;
            bool FitsAt(int k) { var c = Make(k - Balanced(k), Balanced(k)); return c != null && fits(c.Value.s); }
            int lo = 0, hi = n - 1;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (FitsAt(mid)) lo = mid; else hi = mid - 1; }
            for (int k = Math.Min(n - 1, lo + 3); k >= 1; k--)
            {
                int tb = Balanced(k);
                var order = Enumerable.Range(1, Math.Max(0, k - 1)).OrderBy(t => Math.Abs(t - tb)).Append(0);
                foreach (int t in order)
                {
                    var c = Make(k - t, t);
                    if (c != null && fits(c.Value.s)) yield return c.Value;
                }
            }
        }

        /// <summary>
        /// One line in the text's box, as <see cref="Ui.OneLine"/>: the largest size from its own (its best-fit maximum) down to
        /// <paramref name="min"/> (default: its best-fit minimum, else its size) at which it fits the box's width; when none
        /// does, the least size and <see cref="Cut"/>. Best fit is turned off. Plain text only (no rich-text tags in titles).
        /// Results are kept per (text, font, sizes, width, siblings), so a Locker rebuilt with the same posters measures nothing.
        /// </summary>
        public static Text OneLine(Text t, int? min = null, IReadOnlyCollection<string>? siblings = null)
        {
            float room = t.rectTransform.rect.width;
            if (room <= 0 || string.IsNullOrEmpty(t.text)) return t;
            int max = t.resizeTextForBestFit ? t.resizeTextMaxSize : t.fontSize;
            int least = Mathf.Min(max, min ?? (t.resizeTextForBestFit ? t.resizeTextMinSize : max));
            t.resizeTextForBestFit = false;
            var key = (t.text, t.font != null ? t.font.GetInstanceID() : 0, (int)t.fontStyle, max, least, Mathf.RoundToInt(room * 100),
                Mathf.RoundToInt(t.pixelsPerUnit * 1000), SiblingsKey(siblings), DebugEndCut, DebugNoCut);
            if (Cache.TryGetValue(key, out var done)) { t.fontSize = done.size; t.text = done.text; return t; }
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            float Width(string s, int size) { settings.fontSize = size; return Gen.GetPreferredWidth(s, settings) / t.pixelsPerUnit; }
            int fitSize = -1;
            for (int size = max; size >= least && fitSize < 0; size--)
                if (Width(t.text, size) <= room) fitSize = size;
            string text = t.text;
            if (fitSize < 0)
            {
                fitSize = least;
                if (!DebugNoCut) text = Cut(t.text, s => Width(s, least) <= room, siblings);
            }
            if (Cache.Count > 4000) Cache.Clear();
            Cache[key] = (fitSize, text);
            t.fontSize = fitSize;
            t.text = text;
            return t;
        }

        /// <summary>A sibling list's content hash, worked out once per list object (the Locker passes one list to every tile).</summary>
        private static int SiblingsKey(IReadOnlyCollection<string>? siblings)
        {
            if (siblings == null) return 0;
            return SiblingHashes.GetValue(siblings, s =>
            {
                unchecked
                {
                    int h = 17;
                    foreach (var o in (IReadOnlyCollection<string>)s) h = h * 31 + (o?.GetHashCode() ?? 0);
                    return new StrongBox<int>(h);
                }
            }).Value;
        }

        private static readonly ConditionalWeakTable<object, StrongBox<int>> SiblingHashes = new ConditionalWeakTable<object, StrongBox<int>>();
        private static readonly Dictionary<(string, int, int, int, int, int, int, int, bool, bool), (int size, string text)> Cache =
            new Dictionary<(string, int, int, int, int, int, int, int, bool, bool), (int, string)>();
        private static readonly TextGenerator Gen = new TextGenerator();
    }
}

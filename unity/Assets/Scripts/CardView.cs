using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// A card drawn with the player's picture of it or, without one, its plain card (<see cref="CardFace"/>: the game's own
    /// drawn face), either with its rarity's foil. The game ships no card art: official images are Konami's.
    /// </summary>
    public sealed class CardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public static readonly Vector2 FieldSize = new Vector2(86, 120);

        /// <summary>The fill of the drawn card back (see <see cref="DrawBack"/>): also the color of a card you can't see.</summary>
        public static readonly Color BackFill = Ui.Hex("#13203A");
        private static readonly Color BackTrim = Ui.Hex("#C8901E");
        private static readonly Color[] OwnerBorder = { Ui.Hex("#4FA3FF"), Ui.Hex("#FF5A5A") };
        /// <summary>Border for cards you can act on right now.</summary>
        public static readonly Color Actionable = Ui.Hex("#FFC940");

        /// <summary>Player-supplied card pictures; null or missing pictures fall back to text cards.</summary>
        public static CardArt? Art { get; set; }

        private CardInfo? _info;
        private CopyLook? _look;
        /// <summary>The border round the card: the owner's colour, or the playable (highlight) colour.</summary>
        private Image _border = null!;
        private bool _highlighted;
        private Action<CardInfo>? _onHover;
        private Action? _onClick;

        /// <summary>The card this view draws (its code; 0 for a hidden one): a stat label stays with the card it was born on.</summary>
        public uint CardCode => _code;
        private uint _code;

        /// <summary>Whether this view shows a card you may read (not a back or a hidden card).</summary>
        public bool ShowsFace => _info != null;

        /// <summary>The face drawn (picture or plain card), and whether it's a plain one.</summary>
        private RawImage? _face;
        private bool _plainFace;
        /// <summary>The face is a plain card (drawn, no picture): it carries the name, so nothing repeats it under the tile.</summary>
        public bool PlainFace => _plainFace;

        /// <summary>For checks (CardFace.DebugAudit): this view draws a card's face (not a back, not a peek).</summary>
        public bool DebugFaceDrawn => _face != null;
        private Action? _onRightClick;

        /// <param name="reveal">Show the face even if the card is face-down (your own set cards, or spectating).</param>
        /// <param name="offField">In hand / pile: never sideways, no SET tag.</param>
        /// <param name="hand">A card in the duel's fanned hand (see <see cref="HandStats"/>).</param>
        /// <param name="fit">What a plain face leaves room for (the deck editor's limit badge and in-deck count).</param>
        public static CardView Create(Transform parent, Vector2 center, Vector2 size, FieldCard card, CardInfo? info,
            int owner, bool reveal, Action<CardInfo>? onHover, bool offField = false, Action? onClick = null, bool highlight = false,
            Action? onRightClick = null, bool flip = false, bool hand = false, CardFit fit = CardFit.Normal, bool genericBack = false)
        {
            // The Large stat plate is the field's only (owner decision 8): never a hand card, a pile, a viewer or a picker.
            bool plate = BoardDisplay.LargeStats && (Mutant == "largeeverywhere" || !offField && !hand && size == FieldSize);
            var view = Build(parent, center, size, card, info, owner, reveal, onHover, offField, onClick, highlight, onRightClick, fit, plate, genericBack);
            if (hand) HandStats(view, card, info, flip);
            if (!offField) StatusBadges(view, card, size, reveal || card.IsFaceUp);
            bool tag = highlight && FxSettings.PlayableTabs;
            if (tag && Mutant == "glyphtag") ActionTab(view.transform, size); // the check's mutant: the old ▶ tab
            if (flip)
            {
                // The opponent's cards face them: turned around, with their writing turned back so it reads upright.
                var root = (RectTransform)view.transform;
                root.localRotation *= Quaternion.Euler(0, 0, 180);
                foreach (var text in view.GetComponentsInChildren<Text>()) text.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
                if (view._plainFace) TurnBack(view);
            }
            // JAK-96's parts are made after the turn, upright on screen whatever the card's turn (each undoes the root's).
            if (view._plateFor != null) StatPlate(view, card, view._plateFor, highlight ? Actionable : OwnerBorder[owner], flip);
            if (view._labelFor != null) SetLabel(view, card, view._labelFor, highlight, flip);
            if (tag && Mutant != "glyphtag") WordTag(view.transform, hand ? WordAt.Hand : view._sideways ? WordAt.Sideways : WordAt.Field, size, flip);
            return view;
        }

        /// <summary>The check's switch for every stage's mutants (BoardView.DebugStage1Mutant).</summary>
        private static string Mutant => BoardView.DebugStage1Mutant;

        /// <summary>
        /// A turned plain card is turned back so its writing reads upright, as the text look's did (owner decision N2): the
        /// face and its rarity mark, and the live stat strip moved to the face's far end (the bottom as you see it), so it
        /// covers the plain card's footer as it covers a picture's. The border keeps the owner's colour.
        /// </summary>
        private static void TurnBack(CardView view)
        {
            var art = view._face!.rectTransform;
            art.localRotation = Quaternion.Euler(0, 0, 180);
            foreach (var text in art.GetComponentsInChildren<Text>(true)) text.rectTransform.localRotation = Quaternion.identity;
            if (view.transform.Find("Face/Stats") is RectTransform strip)
            {
                strip.anchorMin = new Vector2(0, 0.82f);
                strip.anchorMax = Vector2.one;
                strip.localRotation = Quaternion.Euler(0, 0, 180);
                foreach (var text in strip.GetComponentsInChildren<Text>(true)) text.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private static CardView Build(Transform parent, Vector2 center, Vector2 size, FieldCard card, CardInfo? info,
            int owner, bool reveal, Action<CardInfo>? onHover, bool offField, Action? onClick, bool highlight, Action? onRightClick, CardFit fit,
            bool plate, bool genericBack)
        {
            var root = Ui.Placed("Card", parent, center, size);
            var view = root.gameObject.AddComponent<CardView>();
            view._info = info;
            view._code = card.Code;
            view._onHover = onHover;
            view._onClick = onClick;
            view._onRightClick = onRightClick;

            // Defense position monsters on the field lie sideways, like on a real mat. The core also
            // reports cards in hand / GY with a defense position, so those stay upright.
            if (!offField && card.IsDefense && (card.Type & CardType.Monster) != 0)
            {
                root.localRotation = Quaternion.Euler(0, 0, 90);
                view._sideways = true;
            }

            view._border = Ui.Image(root, highlight ? Actionable : OwnerBorder[owner]);
            view._border.raycastTarget = true;
            view._highlighted = highlight;
            var face = Ui.Stretched("Face", root, Vector2.zero, Vector2.one);
            var border = highlight ? 5 : 3;
            face.offsetMin = new Vector2(border, border);
            face.offsetMax = new Vector2(-border, -border);

            // On the field a face-down card always shows its back. If you may see it (your own set card, or spectating),
            // hovering it still reads it, and a small tag names it.
            if (!card.IsFaceUp && !offField && (card.Position & 0x0f) != 0)
            {
                DrawBack(face, owner: genericBack ? -1 : owner, cover: card.Cover);
                // Set card labels (JAK-96 D): made in Create, after the turn. Only where the peek tag would be (`labelleak`, a
                // check's mutant: on cards the viewer may not see too).
                if (BoardDisplay.SetLabels && info != null && (reveal || Mutant == "labelleak")) view._labelFor = info;
                if (!reveal || info == null) { view._info = null; return view; }
                if (BoardDisplay.SetLabels || Mutant == "nopeek") return view; // (`nopeek`: a check's mutant, no tag with the switch off either)
                // A Trap set this turn wears its "set this turn" tag along the bottom: the name goes just above it.
                bool setTag = card.SetThisTurn && (card.Type & CardType.Trap) != 0;
                var peek = Ui.Stretched("Peek", face, new Vector2(0, setTag ? 0.2f : 0), new Vector2(1, setTag ? 0.44f : 0.24f));
                Ui.Image(peek, new Color(0, 0, 0, 0.7f)).raycastTarget = false;
                // On the card: the card's floor (7 px on screen), cut with "…" when even that doesn't fit.
                OnCard(Ui.Text(peek, info.Name, 10, new Color(1f, 0.9f, 0.6f)), 10, cut: true);
                return view;
            }

            bool showFace = card.IsFaceUp || reveal;
            if (!showFace)
            {
                DrawBack(face, owner: genericBack ? -1 : owner, cover: card.Cover);
                view._info = null; // hovering a hidden card must not reveal it
                return view;
            }
            // Every shown face: the player's picture, else the plain card (a card with no data too: "Card <code>"). Under
            // either the face is see-through, so the picture's rounded corners (CardFoil) show round.
            var texture = PlainFaces ? PlainOnly(card.Code, info, size, fit) : CardFace.Picture(card.Code, info, size, fit);
            Ui.Image(face, texture != null ? Color.clear : Ui.Hex("#6B3F1F")); // only code 0 has no face at all
            if (texture == null) return view;
            if (info != null) view._look = LookOf(card, info, offField);
            // A monster with the Large plate (JAK-96 B) has no Small strip: one set of numbers on a card.
            bool withPlate = plate && info != null && (info.Type & CardType.Monster) != 0;
            if (withPlate) view._plateFor = info;
            view._face = DrawArt(face, texture, card, info, offField, size, view._look, withStrip: !withPlate);
            view._plainFace = CardFace.IsPlain(texture);
            CardFace.Tag(view._face, card.Code, size, fit, info);
            return view;
        }

        // ---- Fitting words ------------------------------------------------------------------------------

        /// <summary>
        /// The smallest size <see cref="FitWords"/> goes to before it breaks a word: smaller reads worse than a hyphen at
        /// 1280x720 (a deck editor card's name at 8 is about 5 px).
        /// </summary>
        public const int MinWordSize = 10;

        /// <summary>A string's width on one line in <paramref name="t"/>'s font and style at <paramref name="size"/> (layout units).</summary>
        public static float TextWidth(Text t, string s, int size)
        {
            var settings = Settings(t, size, 0);
            return t.cachedTextGeneratorForLayout.GetPreferredWidth(s, settings);
        }

        /// <summary>A string's height wrapped at <paramref name="width"/> in <paramref name="t"/>'s font and style at <paramref name="size"/>.</summary>
        public static float TextHeight(Text t, string s, int size, float width)
        {
            var settings = Settings(t, size, width);
            return t.cachedTextGeneratorForLayout.GetPreferredHeight(s, settings);
        }

        private static TextGenerationSettings Settings(Text t, int size, float width)
        {
            var settings = t.GetGenerationSettings(new Vector2(width > 0 ? width : 100000, 0));
            settings.fontSize = size;
            settings.scaleFactor = 1; // layout units in, layout units out
            settings.resizeTextForBestFit = false;
            settings.horizontalOverflow = width > 0 ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.richText = false;
            return settings;
        }

        /// <summary>
        /// Keeps a name's words whole on its lines (the text's own wrap breaks a word too long for the line anywhere,
        /// "Polymerizatio n"): the largest size from <paramref name="max"/> down to <see cref="MinWordSize"/> where every
        /// word fits <paramref name="width"/>; when even that's too wide, a word breaks after its own hyphen ("Mekk-" /
        /// "Knight"), then with a hyphen added. The text then shrinks to fit its box's height (best fit), never wider.
        /// </summary>
        public static void FitWords(Text t, float width, int max) => FitWords(t, width, max, MinWordSize);

        /// <summary>
        /// <see cref="FitWords(Text, float, int)"/> never below <paramref name="least"/> (a card's floor, section 2 of the type
        /// spec): words that don't fit there break, and best fit stops there too.
        /// </summary>
        public static void FitWords(Text t, float width, int max, int least)
        {
            if (width <= 4 || string.IsNullOrEmpty(t.text)) return;
            var text = t.text;
            var words = text.Split(' ');
            int size = Mathf.Max(max, least);
            while (size > Mathf.Max(least, Mathf.Min(MinWordSize, max)) && !AllFit(t, words, size, width)) size--;
            if (!AllFit(t, words, size, width)) text = BreakWords(t, words, size, width);
            t.text = text;
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = size;
            t.resizeTextMinSize = Mathf.Min(size, least == MinWordSize ? 6 : least);
        }

        /// <summary>
        /// For checks: where a drawn text's lines break inside a word (a line starting with a letter right after one, with
        /// no space, hyphen or line break between). Read a frame after it's drawn.
        /// </summary>
        public static System.Collections.Generic.List<string> BrokenWords(Text t)
        {
            var problems = new System.Collections.Generic.List<string>();
            var text = t.text ?? "";
            var gen = t.cachedTextGenerator;
            var lines = gen.lines;
            for (int i = 1; i < lines.Count; i++)
            {
                int at = lines[i].startCharIdx;
                if (at <= 0 || at >= text.Length) continue;
                if (char.IsLetterOrDigit(text[at - 1]) && char.IsLetterOrDigit(text[at]))
                    problems.Add($"\"{text.Replace("\n", "/")}\" breaks \"{text.Substring(Math.Max(0, at - 6), Math.Min(text.Length, at + 6) - Math.Max(0, at - 6))}\" mid-word");
            }
            return problems;
        }

        private static bool AllFit(Text t, string[] words, int size, float width)
        {
            foreach (var w in words)
                if (w.Length > 0 && TextWidth(t, w, size) > width) return false;
            return true;
        }

        /// <summary>
        /// Where to hyphenate <paramref name="word"/> at or before <paramref name="most"/> letters (three or more on each
        /// side). First inside a run of consonants between two vowels, where the next syllable takes the longest start a word
        /// can have (<see cref="Onsets"/>): "Des-truction", "Con-struction", "Thunder-strike", "Syn-chron", "After-glow",
        /// "Air-knight", "Knight-mare", "Black-wing", "Arch-fiend"; never inside a <see cref="Digraph"/> ("Knig-htmare") or
        /// before an r or l that belongs with the consonant before it ("Dest-ruction"). The latest such place that fits wins.
        /// Else after a vowel before a single consonant ("Polymeri-zation"); else at <paramref name="most"/>, moved off a
        /// digraph when it can be.
        /// </summary>
        private static int SyllableCut(string word, int most)
        {
            static bool Vowel(char c) => "aeiouyAEIOUY".IndexOf(c) >= 0;
            static bool Consonant(char c) => char.IsLetter(c) && !Vowel(c);
            int hi = Math.Min(most, word.Length - 3), best = -1;
            for (int s = 1; s < word.Length; s++)
            {
                if (!(Vowel(word[s - 1]) && Consonant(word[s]))) continue;
                int e = s;
                while (e + 1 < word.Length && Consonant(word[e + 1])) e++;
                if (e == s || e + 1 >= word.Length || !Vowel(word[e + 1])) continue;
                // The run word[s..e]: the first cut from its left whose right part can start a syllable (the longest start).
                for (int c = s; c <= e; c++)
                {
                    if (c < 3 || Digraph(word[c - 1], word[c]) || !Onset(word.Substring(c, e + 1 - c))) continue;
                    if (c <= hi) best = Math.Max(best, c);
                    break;
                }
            }
            if (best > 0) return best;
            for (int c = hi; c >= 3; c--)
                if (Vowel(word[c - 1]) && Consonant(word[c]) && c + 1 < word.Length && Vowel(word[c + 1])) return c;
            if (most > 3 && most < word.Length && Digraph(word[most - 1], word[most])) return most - 1;
            return most;
        }

        /// <summary>
        /// Letters that can start a syllable together (one consonant always can). Not "sm", "sn", "gn": "Trans-migration" and
        /// "Electromag-netic", not "Tran-smigration" or "Electroma-gnetic".
        /// </summary>
        private static readonly string[] Onsets =
        {
            "bl", "br", "ch", "cl", "cr", "dr", "fl", "fr", "gl", "gr", "kn", "ph", "pl", "pr", "qu", "sc", "sh", "sk", "sl", "sp", "st", "sw",
            "th", "tr", "tw", "wh", "wr", "chr", "phr", "shr", "thr", "scr", "spl", "spr", "str", "squ", "sch",
        };

        private static bool Onset(string s) =>
            s.Length == 1 ? char.IsLetter(s[0]) && "aeiouyAEIOUY".IndexOf(s[0]) < 0 : Array.IndexOf(Onsets, s.ToLowerInvariant()) >= 0;

        /// <summary>For checks: <paramref name="word"/> hyphenated where a card <paramref name="most"/> letters wide would break it ("Des-truction").</summary>
        public static string DebugHyphenate(string word, int most)
        {
            int c = SyllableCut(word, most);
            return word.Substring(0, c) + "-" + word.Substring(c);
        }

        /// <summary>Two letters read as one sound ("gh", "th", "ck", "qu"...): a hyphen never goes between them.</summary>
        public static bool Digraph(char a, char b) =>
            (char.ToLowerInvariant(a), char.ToLowerInvariant(b)) is ('c', 'h') or ('g', 'h') or ('p', 'h') or ('s', 'h') or ('t', 'h')
                or ('w', 'h') or ('c', 'k') or ('q', 'u');

        /// <summary>
        /// For checks: hyphens this name was given that fall inside a digraph ("Knig-" / "htmare"). The word's own hyphens
        /// ("Mekk-" / "Knight") don't count: they're between a letter and a capital.
        /// </summary>
        public static System.Collections.Generic.List<string> SplitDigraphs(Text t)
        {
            var problems = new System.Collections.Generic.List<string>();
            var text = t.text ?? "";
            for (int i = text.IndexOf("-\n", StringComparison.Ordinal); i > 0 && i + 2 < text.Length; i = text.IndexOf("-\n", i + 1, StringComparison.Ordinal))
                if (char.IsLetter(text[i - 1]) && char.IsLower(text[i + 2]) && Digraph(text[i - 1], text[i + 2]))
                    problems.Add($"\"{text.Replace("\n", "/")}\" hyphenates inside \"{text[i - 1]}{text[i + 2]}\"");
            return problems;
        }

        /// <summary>The words with each one too wide broken onto lines: after its own hyphens first, then with a hyphen added.</summary>
        private static string BreakWords(Text t, string[] words, int size, float width)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var word in words)
            {
                if (word.Length == 0 || TextWidth(t, word, size) <= width) { parts.Add(word); continue; }
                // Its own hyphens: as many pieces on a line as fit ("Mekk-Knight" -> "Mekk-" / "Knight").
                var pieces = new System.Collections.Generic.List<string>();
                int start = 0;
                for (int i = 0; i < word.Length; i++)
                    if (word[i] == '-' && i > 0 && i < word.Length - 1) { pieces.Add(word.Substring(start, i + 1 - start)); start = i + 1; }
                pieces.Add(word.Substring(start));
                var lines = new System.Collections.Generic.List<string>();
                var line = "";
                foreach (var piece in pieces)
                {
                    if (line.Length > 0 && TextWidth(t, line + piece, size) <= width) { line += piece; continue; }
                    if (line.Length > 0) lines.Add(line);
                    line = piece;
                    // A piece still too wide: as many letters as fit with a hyphen, at least three on either side, cut where
                    // a syllable likely ends ("Bottom-less", "Polymeri-zation") when there's such a place.
                    while (line.Length > 5 && TextWidth(t, line, size) > width)
                    {
                        int cut = line.Length - 3;
                        while (cut > 3 && TextWidth(t, line.Substring(0, cut) + "-", size) > width) cut--;
                        cut = SyllableCut(line, cut);
                        lines.Add(line.Substring(0, cut) + "-");
                        line = line.Substring(cut);
                    }
                }
                lines.Add(line);
                parts.Add(string.Join("\n", lines));
            }
            return string.Join(" ", parts);
        }

        /// <summary>
        /// A hand card's stat line: the next card in the fan covers this one's far side (its right, or its left as the
        /// opponent sees it turned around), so ATK/DEF sit on the side still in view, without the Level (the hand shows
        /// it big on the card's edge).
        /// </summary>
        private static void HandStats(CardView view, FieldCard card, CardInfo? info, bool flip)
        {
            if (info == null || (info.Type & CardType.Monster) == 0) return;
            var face = view.transform.Find("Face");
            if (face == null || face.Find("Stats") is not Transform strip) return;
            var text = strip.GetComponentInChildren<Text>();
            if (text == null) return;
            text.text = StatLine(card, info, withLevel: false);
            if (text.TryGetComponent<CardText>(out var fit))
            {
                fit.Choices = new[] { text.text, StatLine(card, info, false, atkOnly: true) };
                fit.Full = text.text;
            }
            bool lower = text.alignment == TextAnchor.LowerCenter; // the text-only card's stats sit at its bottom
            text.alignment = flip ? (lower ? TextAnchor.LowerRight : TextAnchor.MiddleRight) : (lower ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft);
            text.rectTransform.offsetMin = new Vector2(5, text.rectTransform.offsetMin.y);
            text.rectTransform.offsetMax = new Vector2(-5, text.rectTransform.offsetMax.y);
        }

        /// <summary>
        /// What the engine says about a card on the field, drawn on it: NEGATED (its effects are negated right now) with a
        /// dimmed face, "set this turn" on a Trap that can't be activated yet, and its counters. Each is a word or a
        /// symbol as well as a color.
        /// </summary>
        private static void StatusBadges(CardView view, FieldCard card, Vector2 size, bool known)
        {
            var root = (RectTransform)view.transform;
            if (card.IsNegated)
            {
                var shade = Ui.Stretched("Negated", root, Vector2.zero, Vector2.one);
                Ui.Image(shade, new Color(0.15f, 0.05f, 0.25f, 0.45f)).raycastTarget = false;
                var strip = Ui.Stretched("NegatedTag", root, new Vector2(0, 0.6f), new Vector2(1, 0.78f));
                Ui.Image(strip, new Color(0.35f, 0.08f, 0.45f, 0.92f)).raycastTarget = false;
                var label = Ui.Text(strip, "⊘ NEGATED", 11, Color.white);
                Typography.Strong(label);
                label.raycastTarget = false;
                OnCard(label, 11, cut: true);
            }
            if (card.SetThisTurn && known && (card.Type & CardType.Trap) != 0 && !card.IsFaceUp)
            {
                // Opaque, so nothing under it shows through.
                var tag = Ui.Stretched("SetThisTurn", root, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.2f));
                Ui.Image(tag, new Color(0.04f, 0.04f, 0.06f, 1f)).raycastTarget = false;
                var t = Ui.Text(tag, "set this turn", 10, new Color(1f, 0.85f, 0.5f));
                t.raycastTarget = false;
                OnCard(t, 10, cut: true);
            }
            if (card.Counters > 0)
            {
                var badge = Ui.Rect("Counters", root);
                badge.anchorMin = badge.anchorMax = new Vector2(1, 0);
                badge.pivot = new Vector2(1, 0);
                badge.anchoredPosition = new Vector2(-2, 22);
                badge.sizeDelta = new Vector2(30, 22);
                Ui.Image(badge, new Color(0.1f, 0.3f, 0.5f, 0.95f)).raycastTarget = false;
                var t = Ui.Text(badge, $"⬢{card.Counters}", 13, Color.white);
                Typography.Strong(t);
                t.raycastTarget = false;
                OnCard(t, 13);
            }
        }

        /// <summary>The card's picture over its whole face, plus a strip with live stats for monsters.</summary>
        /// <summary>
        /// Which of your copies a card is: in a duel, the copy its deck slot stamped on it (a CPU's card or a borrowed
        /// one has none); in your collection and decks, your best copy.
        /// </summary>
        private static CopyLook? LookOf(FieldCard card, CardInfo info, bool offField)
        {
            if (card.Cover != 0) return CardFoil.DuelLooks?.Of(card);
            return offField ? CardFoil.OwnedLook?.Invoke(info.Alias != 0 ? info.Alias : info.Code) : null;
        }

        /// <summary>
        /// A slabbed grid tile (see <see cref="SlabView.RimGlass"/>): the owner's bright border becomes the case's dark well,
        /// so the rim's gilt line reads round the card. A highlight (playable, in the deck) keeps its colour: it means something.
        /// </summary>
        public void QuietBorder(Color well)
        {
            if (!_highlighted && _border != null) _border.color = well;
        }

        /// <summary>The copy under the pointer (its card id and look), for the detail panel to draw the same copy.</summary>
        public static (uint code, CopyLook? look) Hovered { get; private set; }

        /// <summary>The card's face (its picture or plain card) over its whole face, plus a strip with live stats for monsters.</summary>
        private static RawImage DrawArt(RectTransform face, Texture art, FieldCard card, CardInfo? info, bool offField, Vector2 size, CopyLook? look,
            bool withStrip = true)
        {
            var picture = Ui.Stretched("Art", face, Vector2.zero, Vector2.one);
            var raw = picture.gameObject.AddComponent<RawImage>();
            raw.texture = art;
            raw.raycastTarget = false;
            if (info == null)
            {
                // A card the game has no data for: its plain card, square (no foil without data).
                SetTag(face, card, offField);
                return raw;
            }
            // Your copy: its own rarity and wear. Anything else: the card's look as before (your best rarity or its printings).
            if (look is CopyLook copy && CardFoil.Mode == CardFoil.Display.On)
                CardFoil.Apply(raw, info, copy.Rarity, offField ? 0.75f : 0.6f, copy, card.Cover);
            else CardFoil.Apply(raw, info, info == null ? Rarity.Common : CardFoil.RarityOf(info), offField ? 0.75f : 0.6f, look ?? default);

            // Printed ATK/DEF can't show boosts or reductions, so monsters get the live values on top.
            if ((info.Type & CardType.Monster) != 0 && withStrip)
            {
                var strip = Ui.Stretched("Stats", face, new Vector2(0, 0), new Vector2(1, 0.18f));
                // Over a plain card's footer (its printed stats, inside this strip's 0.18 of the card) the strip is opaque, so
                // nothing printed shows through under the live numbers. Pictures keep today's see-through strip.
                var stripBack = Ui.Image(strip, new Color(0, 0, 0, CardFace.IsPlain(art) ? 1f : 0.72f));
                stripBack.raycastTarget = false;
                // Its bottom corners round with the card's own (0.028 card heights; see CardFoil), so they don't poke out.
                float height = face.rect.height > 0 ? face.rect.height : size.y;
                stripBack.sprite = SlabTextures.RoundBottom(0.028f * height);
                stripBack.type = Image.Type.Sliced;
                int stripSize = Mutant == "bigsmall" ? 13 : 11; // (`bigsmall`: a check's mutant, Small is no longer today's strip)
                var stripText = Ui.Text(strip, StatLine(card, info, size.x >= MinWidthForLevel), stripSize, Color.white);
                // The strip in Barlow Condensed SemiBold (section 3), bold for weight.
                stripText.font = Typography.Font(Face.Condensed);
                Typography.Strong(stripText);
                stripText.supportRichText = true;
                // Never under the card's floor of 7 px on screen (fitted again when the card's size on screen changes): the
                // Level gives way, then DEF (ATK alone, section 2); a strip too low for one line at 7 px grows up the card
                // (to 40% of it); only when even that can't hold ATK does the strip go.
                var fit = CardTextFit(stripText, stripSize, cut: false);
                fit.Choices = new[] { StatLine(card, info, size.x >= MinWidthForLevel), StatLine(card, info, false), StatLine(card, info, false, atkOnly: true) };
                fit.Holder = stripBack;
                fit.Adjust = (t, least) =>
                {
                    var faceRt = (RectTransform)strip.parent;
                    float h = faceRt.rect.height > 0 ? faceRt.rect.height : size.y;
                    float need = Mathf.Clamp(TextHeight(t, "Ag", least, 0) * 1.08f / Mathf.Max(1, h), 0.18f, 0.4f);
                    bool turned = strip.anchorMin.y > 0.5f;
                    if (turned) strip.anchorMin = new Vector2(0, 1 - need); else strip.anchorMax = new Vector2(1, need);
                };
                fit.Refit(force: true);
            }
            SetTag(face, card, offField);
            return raw;
        }

        /// <summary>A face-down card revealed to the viewer (spectating) still says it's set.</summary>
        private static void SetTag(RectTransform face, FieldCard card, bool offField)
        {
            if (card.IsFaceUp || offField) return;
            var tag = Ui.Stretched("SetTag", face, new Vector2(0, 0.42f), new Vector2(1, 0.58f));
            Ui.Image(tag, new Color(0, 0, 0, 0.6f)).raycastTarget = false;
            OnCard(Ui.Text(tag, "SET", 11, Color.white), 11);
        }

        /// <summary>
        /// Draw a duelist's own back, falling back to the global picture or the navy and gold design.
        /// Calls without an owner (e.g. the shop) always use the global back.
        /// </summary>
        public static Graphic DrawBack(RectTransform rt, bool star = true, int owner = -1, uint cover = 0)
        {
            var picture = Mutant == "wrongback" ? Art?.Back : DuelBacks.Picture(owner, cover) ?? Art?.Back;
            // Your own cards in a duel wear the Road card back you equipped (RoadArt); a mods/cards/back.png still wins.
            // (An EDOPro install's cover doesn't: only your own mods/cards/back.png or .jpg.)
            if (OwnBack != null && DuelBacks.IsHuman(owner, cover) && !ModsBack) picture = OwnBack;
            if (picture != null)
            {
                var raw = rt.gameObject.AddComponent<RawImage>();
                raw.texture = picture;
                return raw;
            }
            var fill = Ui.Image(rt, BackFill);
            // The border: four thin strips, set in a little from the edge (thicker on big cards, like a pack's).
            float width = rt.rect.width > 0 ? rt.rect.width : FieldSize.x;
            float inset = Mathf.Max(4, width * 0.045f), line = Mathf.Max(2, width * 0.03f);
            void Edge(string name, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
            {
                var edge = Ui.Stretched(name, rt, min, max);
                edge.offsetMin = offsetMin;
                edge.offsetMax = offsetMax;
                Ui.Image(edge, BackTrim).raycastTarget = false;
            }
            Edge("Top", new Vector2(0, 1), Vector2.one, new Vector2(inset, -inset - line), new Vector2(-inset, -inset));
            Edge("Bottom", Vector2.zero, new Vector2(1, 0), new Vector2(inset, inset), new Vector2(-inset, inset + line));
            Edge("Left", Vector2.zero, new Vector2(0, 1), new Vector2(inset, inset), new Vector2(inset + line, -inset));
            Edge("Right", new Vector2(1, 0), Vector2.one, new Vector2(-inset - line, inset), new Vector2(-inset, -inset));
            // The star: 40% of the card's width, square on a card-shaped back (about 0.72 wide to tall). Piles leave it
            // out: their count sits in the middle.
            if (!star) return fill;
            var mark = Ui.Stretched("Star", rt, new Vector2(0.3f, 0.356f), new Vector2(0.7f, 0.644f)).gameObject.AddComponent<RawImage>();
            mark.texture = Sparkle;
            mark.color = BackTrim;
            mark.raycastTarget = false;
            return fill;
        }

        /// <summary>The card back your own cards wear in this duel (the Road's equipped back; null: the drawn one). Set by NewDuel.</summary>
        public static Texture2D? OwnBack;

        private static bool? _modsBack;

        /// <summary>Whether mods/cards/back.png (or .jpg) exists: the player's own back beats the Road's.</summary>
        private static bool ModsBack => _modsBack ??= Art != null && (System.IO.File.Exists(System.IO.Path.Combine(Art.ModsRoot, "cards", "back.png"))
            || System.IO.File.Exists(System.IO.Path.Combine(Art.ModsRoot, "cards", "back.jpg")));

        private static Texture2D? _sparkle;

        /// <summary>
        /// A sharp four-point sparkle (like the mat's stars) for the card back: concave sides meeting in fine points, so it
        /// stays crisp at hand size (a five-point star blurs into a pinwheel there).
        /// </summary>
        internal static Texture2D Sparkle
        {
            get
            {
                if (_sparkle != null) return _sparkle;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    // |u|^p + |v|^p <= 1 with p < 1 bows the sides in; the edge is softened over a pixel or so.
                    float d = Mathf.Pow(Mathf.Abs(u), 0.62f) + Mathf.Pow(Mathf.Abs(v), 0.62f);
                    px[y * n + x] = new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 18));
                }
                tex.SetPixels(px);
                tex.Apply();
                return _sparkle = tex;
            }
        }

        /// <summary>A face-down stack (deck / extra deck) or the top card of a pile, with a count badge.</summary>
        /// <summary>
        /// Cards you can act on get a gold tab with ▶ above their top edge, a second signal beside the gold border
        /// (not only color).
        /// </summary>
        private static void ActionTab(Transform card, Vector2 size)
        {
            var tab = Ui.Placed("Act", card, new Vector2(0, size.y / 2 + 9), new Vector2(40, 20));
            Ui.Image(tab, Actionable).raycastTarget = false;
            var glyph = Ui.Placed("Play", tab, Vector2.zero, new Vector2(18, 18)).gameObject.AddComponent<RawImage>();
            glyph.texture = Icons.For("play");
            glyph.color = Ui.Hex("#1A1408");
            glyph.raycastTarget = false;
        }

        // ---- Board display (JAK-96, docs/dev/BOARD-STAGE3-SPEC-2026-12-19.md part B; numbers from the design note) ----------

        /// <summary>
        /// The word on the action tag of the cards being built now: "CAN PLAY" or "TARGET" (JAK-96). BoardView sets it around
        /// its card building; the tag carries it as a word (design note C).
        /// </summary>
        public static string ActionWord = "CAN PLAY";
        /// <summary>
        /// How far apart the cards of the hand being drawn are, in layout units: a hand card's action tag shortens its word when
        /// it is wider. 0: not a drawn hand, the full word. BoardView's render sets it for each hand and puts it back.
        /// </summary>
        public static float HandSpacing;
        /// <summary>While true, every face built is a plain card (CardFace.PlainOnly), whatever pictures are installed.</summary>
        public static bool PlainFaces;

        /// <summary>The plate's and the tag's ink, the set label's plate: #0E121B (board 1's dark ink).</summary>
        private static readonly Color Ink = Ui.Hex("#0E121B");
        /// <summary>The stat plate's size and where it sits on screen, relative to the card's centre (design note B).</summary>
        private static readonly Vector2 PlateSize = new Vector2(102, 23);
        private const float PlateY = 48.5f; // centre of -60..-37 (or +37..+60)

        /// <summary>A Defense Position monster lies sideways (its root turned 90).</summary>
        private bool _sideways;
        /// <summary>The card the Large plate is made for in Create (null: no plate), and the set label's.</summary>
        private CardInfo? _plateFor, _labelFor;
        private RectTransform? _plate;
        private Text? _plateText;
        private Text? _labelKind, _labelName;
        private RectTransform? _label;

        private static Texture? PlainOnly(uint code, CardInfo? info, Vector2 size, CardFit fit)
        {
            if (code == 0) return null;
            var layout = CardFace.LayoutFor(size);
            return CardFace.PlainOnly(code, info, layout, CardFace.PixelWidth(layout, size.x), fit);
        }

        /// <summary>A child of the card's root that stays upright on screen, centred at <paramref name="screenOffset"/> from the card's centre as the viewer sees it.</summary>
        private static RectTransform Upright(string name, Transform root, Vector2 screenOffset, Vector2 size)
        {
            var undo = Quaternion.Inverse(root.localRotation);
            var rt = Ui.Placed(name, root, Vector2.zero, size);
            rt.localRotation = undo;
            rt.localPosition = undo * new Vector3(screenOffset.x, screenOffset.y, 0);
            return rt;
        }

        /// <summary>
        /// Card stats, Large: Level (Rank, Link rating), ATK and DEF on one plate on the card's bottom edge, 8 wider than the card
        /// each side, rising 23 into it (its text box and lower margin only). A Defense Position monster's hangs under it, 6 into
        /// its bottom long edge; the opponent's pictured card (not turned back) wears it at the screen top, its own bottom.
        /// </summary>
        private static void StatPlate(CardView view, FieldCard card, CardInfo info, Color edge, bool flip)
        {
            var root = view.transform;
            bool top = flip && !view._plainFace && !view._sideways;
            float y = Mutant == "plateonart" ? 0 : top ? PlateY : -PlateY;
            var plate = Upright("StatPlate", root, new Vector2(0, y), PlateSize);
            var face = root.Find("Face");
            if (face != null) plate.SetSiblingIndex(face.GetSiblingIndex() + 1); // over the face, under NEGATED and the badges
            var fill = Ui.Image(plate, Color.white);
            fill.sprite = SlabTextures.RoundRect(4, 0, Ink, edge, 1.5f);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            var box = Ui.Stretched("Words", plate, Vector2.zero, Vector2.one);
            box.offsetMin = new Vector2(3, 1);
            box.offsetMax = new Vector2(-3, -1);
            var choices = PlateChoices(card, info);
            var t = Ui.Text(box, choices[0], 17, Color.white);
            t.font = Typography.Font(Face.CondensedBold);
            t.supportRichText = true;
            t.raycastTarget = false;
            // The plate never grows: 17 down to 9 px on screen (13 at 1080, 14 at 720), then a part drops (Level, materials, DEF).
            var fit = CardTextFit(t, 17, 9, cut: false);
            fit.MinSize = 13;
            fit.Choices = choices;
            fit.Holder = fill;
            fit.Refit(force: true);
            view._plate = plate;
            view._plateText = t;
        }

        /// <summary>The plate's words, longest first, from StatLine's own pieces: Level dimmed, then ATK/DEF and materials.</summary>
        private static string[] PlateChoices(FieldCard card, CardInfo info)
        {
            static string Dim(string s) => $"<color=#B9C4D6>{s}</color>";
            string atk = PlateStat(card, info, card.Attack, info.Attack);
            if ((info.Type & CardType.Link) != 0)
                return Mutant == "platenolevel" ? new[] { atk } : new[] { $"{Dim($"LINK-{card.LinkRating}")} {atk}", atk };
            string def = PlateStat(card, info, card.Defense, info.Defense);
            int rank = card.Rank > 0 ? (int)card.Rank : (int)(info.Level & 0xff);
            var stars = (info.Type & CardType.Xyz) != 0 ? $"R{rank}" : $"L{card.Level}";
            var mats = card.OverlayCount > 0 ? Dim($" [{card.OverlayCount}]") : "";
            var stats = $"{atk}<color=#8C97AB>/</color>{def}";
            var all = new System.Collections.Generic.List<string>();
            if (Mutant != "platenolevel") all.Add($"{Dim(stars)} {stats}{mats}");
            all.Add(stats + mats);
            if (mats.Length > 0) all.Add(stats);
            all.Add(atk);
            return all.ToArray();
        }

        /// <summary>One stat as the Small strip writes it (StatLine's Stat): ▲ blue above its printed value, ▼ red below, "?" plain.</summary>
        private static string PlateStat(FieldCard card, CardInfo info, int now, int printed) =>
            printed <= 0 || now == printed || !card.IsFaceUp ? CardDetail.Stat(now)
            : now > printed ? $"<color=#6FC3FF>▲{now}</color>" : $"<color=#FF7070>▼{now}</color>";

        /// <summary>
        /// Set card labels, On (design note D): your own set card's kind and name on a dark plate across the face's bottom (above
        /// "set this turn"), or under a sideways monster's back. Only where the peek tag goes (the viewer may see the card).
        /// </summary>
        private static void SetLabel(CardView view, FieldCard card, CardInfo info, bool highlight, bool flip)
        {
            var root = view.transform;
            string kind = (info.Type & CardType.Trap) != 0 ? "Trap" : (info.Type & CardType.Spell) != 0 ? "Spell" : "Monster";
            var kindColour = Ui.Hex(kind == "Trap" ? "#F08FC6" : kind == "Spell" ? "#7FD9B4" : "#F0B878");
            float border = highlight ? 5 : 3;
            float faceW = FieldSize.x - 2 * border, faceH = FieldSize.y - 2 * border;
            // Both lines at 14, never smaller (JAK-142: 9.3 px at 1280x720; they went down to 7): a line box is 1.2 em.
            // (`-boardmutant tinylabel`: the kind at 12 and the name shrunk to the card's 7 px floor, as it was.)
            const int Size = 14;
            const float KindH = 16.8f, NameLine = 16.8f, Pad = 3;
            bool tiny = Mutant == "tinylabel";
            var plate = Upright("SetLabel", root, Vector2.zero, new Vector2(faceW, 40));
            // (`-boardmutant thinplate`: see-through, so a light card back shows through and the kind's colour fades into it.)
            Ui.Image(plate, new Color(Ink.r, Ink.g, Ink.b, Mutant == "thinplate" ? 0.4f : 0.92f)).raycastTarget = false;
            Text Line(string name, string words, Face typeface, int size, Color colour)
            {
                var rt = Ui.Rect(name, plate);
                var t = Ui.Text(rt, words, size, colour);
                t.font = Typography.Font(typeface);
                t.raycastTarget = false;
                t.verticalOverflow = VerticalWrapMode.Overflow; // a line box of 1.2 em exactly: never truncate a whole line
                // Text on a card: the text rule judges it by the card's floor (7 px on screen), as the peek tag it replaces;
                // S3-6 holds it to 14.
                t.gameObject.AddComponent<CardText>().FloorPx = CardText.NameFloor;
                return t;
            }
            var kindText = Line("Kind", kind, Face.CondensedBold, tiny ? 12 : Size, kindColour);
            var nameText = Line("Name", info.Name, Face.Condensed, Size, Ui.Hex("#F4F6FA"));
            float canvasScale = nameText.canvas != null ? nameText.canvas.rootCanvas.scaleFactor : 1;
            int least = tiny ? CardText.LeastFor(canvasScale, CardText.NameFloor) : Size;
            float width, height, bottom;
            if (view._sideways)
            {
                // Under the sideways back: the face's width on screen, one name line (two would cover two thirds of it).
                width = faceH;
                height = Pad + KindH + NameLine + Pad;
                bottom = -FieldSize.x / 2 + border;
                nameText.rectTransform.sizeDelta = new Vector2(width - 8, NameLine);
                nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
                nameText.fontSize = Size;
                Ui.OneLine(nameText, least);
            }
            else
            {
                width = faceW;
                const float Room = 72;
                nameText.rectTransform.sizeDelta = new Vector2(Room, 2 * NameLine);
                // Widths as the canvas draws them: letters are whole pixels wide, so a name can be a few percent wider on screen
                // than in layout units and wrap once more, over the kind's line. (`-boardmutant looselabel`: layout units again.)
                float Drawn(string s)
                {
                    if (Mutant == "looselabel") return TextWidth(nameText, s, nameText.fontSize);
                    var drawn = nameText.GetGenerationSettings(Vector2.zero);
                    drawn.resizeTextForBestFit = false;
                    drawn.horizontalOverflow = HorizontalWrapMode.Overflow;
                    return nameText.cachedTextGeneratorForLayout.GetPreferredWidth(s, drawn) / nameText.pixelsPerUnit;
                }
                float wider = Mathf.Max(1, Drawn(nameText.text) / Mathf.Max(1, TextWidth(nameText, nameText.text, Size)));
                FitWords(nameText, Room / wider, Size, least); // (a word too wide for the plate breaks with a hyphen)
                nameText.resizeTextForBestFit = false;
                // One line of `s` from `from`: as many words as fit (one at least), up to a break of its own; returns where the next starts.
                int Row(string s, int from, out string row)
                {
                    int end = s.IndexOf('\n', from), fits = -1;
                    if (end < 0) end = s.Length;
                    for (int at = from; fits < end;)
                    {
                        int space = s.IndexOf(' ', at, end - at), stop = space < 0 ? end : space;
                        if (fits >= 0 && Drawn(s.Substring(from, stop - from)) > Room) break;
                        fits = stop;
                        at = stop + 1;
                    }
                    row = s.Substring(from, fits - from);
                    return Mathf.Min(s.Length, fits + 1);
                }
                // At most two lines: a longer name's second line is cut to the most letters that fit with "…" (a binary search:
                // this runs on every redraw), without the hyphen or space the cut leaves before it.
                // (`-boardmutant hyphencut`: the hyphen stays, "Recom-…".)
                var full = nameText.text;
                int second = Row(full, 0, out var name), lines = second < full.Length ? 2 : 1;
                if (lines == 2)
                {
                    if (Row(full, second, out var last) < full.Length)
                    {
                        string Cut(int n) => (Mutant == "hyphencut" ? full.Substring(second, n).TrimEnd(' ') : full.Substring(second, n).TrimEnd(' ', '-')) + "…";
                        int stop = full.IndexOf('\n', second), most = 1, over = (stop < 0 ? full.Length : stop) - second + 1;
                        while (over - most > 1)
                        {
                            int n = (most + over) / 2;
                            if (Drawn(Cut(n)) <= Room) most = n; else over = n;
                        }
                        last = Cut(most);
                    }
                    // The breaks are fixed here, so the drawn lines are these. (`looselabel` leaves them to the drawing, as it was.)
                    name += (Mutant == "looselabel" ? " " : "\n") + last;
                }
                nameText.text = name;
                if (Mutant != "looselabel") nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
                height = Pad + KindH + NameLine * lines + Pad;
                // Above "set this turn" when it is at the screen bottom (yours); a turned card's is at the screen top.
                bool tagBelow = !flip && card.SetThisTurn && (card.Type & CardType.Trap) != 0;
                bottom = -faceH / 2 + (tagBelow ? 0.2f * faceH : 0);
                nameText.rectTransform.sizeDelta = new Vector2(Room, NameLine * lines);
            }
            plate.sizeDelta = new Vector2(width, height);
            plate.localPosition = Quaternion.Inverse(root.localRotation) * new Vector3(0, bottom + height / 2, 0);
            var k = kindText.rectTransform;
            k.anchorMin = k.anchorMax = new Vector2(0.5f, 1);
            k.pivot = new Vector2(0.5f, 1);
            k.sizeDelta = new Vector2(width - 8, KindH);
            k.anchoredPosition = new Vector2(0, -Pad);
            var nm = nameText.rectTransform;
            nm.anchorMin = nm.anchorMax = new Vector2(0.5f, 1);
            nm.pivot = new Vector2(0.5f, 1);
            nm.anchoredPosition = new Vector2(0, -Pad - KindH);
            view._label = plate;
            view._labelKind = kindText;
            view._labelName = nameText;
        }

        private enum WordAt { Field, Sideways, Hand, Pile }

        /// <summary>
        /// The action tag (design note C): <see cref="ActionWord"/> on a gold ("CAN PLAY") or white ("TARGET") tag, dark words,
        /// upright on screen: above a field card, above a sideways one's screen box, straddling a hand card's top on its visible
        /// side, inside a pile's foot.
        /// </summary>
        /// <remarks>On a hand card with less room than the tag's own width (<see cref="HandSpacing"/>) it takes the shorter word:
        /// PLAY, PICK (JAK-142; `-boardmutant longtag`: always the long one, which the next card's tag covers).</remarks>
        private static void WordTag(Transform card, WordAt at, Vector2 size, bool flip)
        {
            var word = ActionWord ?? "";
            var fillColour = word == "TARGET" ? Color.white : Actionable;
            var tag = Upright("Act", card, Vector2.zero, new Vector2(62, 18));
            // (A white shape tinted by the image's colour: the fill reads as the tag's colour; the dark edge stays dark.)
            var fill = Ui.Image(tag, fillColour);
            fill.sprite = SlabTextures.RoundRect(3, 0, Color.white, Ink, 1.5f);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            var t = Ui.Text(Ui.Stretched("Word", tag, Vector2.zero, Vector2.one), word, 14, Ink);
            t.font = Typography.Font(Face.CondensedBold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            float w = Mathf.Ceil(TextWidth(t, word, 14) + 12);
            if (at == WordAt.Hand && HandSpacing > 0 && w > HandSpacing && Mutant != "longtag")
            {
                t.text = word == "TARGET" ? "PICK" : "PLAY";
                w = Mathf.Ceil(TextWidth(t, t.text, 14) + 12);
            }
            tag.sizeDelta = new Vector2(w, 18);
            Vector2 centre = at switch
            {
                // Inside the pile's foot, over the top card's stat strip: -56..-38. Its name bar is above, the count in the
                // middle, the caption from -59 down (Large labels; -61 Standard), 2 units clear or more (JAK-142; `-boardmutant
                // piletop`: inside the top, over the name, as it was).
                WordAt.Pile => new Vector2(0, Mutant == "piletop" ? size.y / 2 - 14 : -size.y / 2 + 13),
                WordAt.Sideways => new Vector2(0, size.x / 2 + 10),      // over the sideways card's screen box: 44..62
                WordAt.Hand => new Vector2(flip ? 41 - w / 2 : -41 + w / 2, size.y / 2), // straddling the top, its visible side
                _ => new Vector2(0, size.y / 2 + 10),                    // above the card: 61..79
            };
            tag.localPosition = Quaternion.Inverse(card.localRotation) * new Vector3(centre.x, centre.y, 0);
        }

        /// <summary>For checks: the Large stat plate of this card (null: none), with the face's name bar, art and text box, all in screen pixels.</summary>
        public (Rect screen, string text, int fontSize, Rect nameBar, Rect art, Rect textBox)? DebugStatPlate
        {
            get
            {
                if (_plate == null || _plateText == null || _face == null) return null;
                var art = _face.rectTransform;
                var r = art.rect;
                float border = _highlighted ? 5 : 3;
                Rect Frac(float x0, float x1, float y0, float y1) => ScreenBox(art, new Rect(r.x + x0 * r.width, r.y + y0 * r.height, (x1 - x0) * r.width, (y1 - y0) * r.height));
                Rect name, picture, text;
                if (_plainFace)
                {
                    name = Frac(0.06f, 0.94f, 0.56f, 0.95f);
                    picture = Frac(0.06f, 0.94f, 0.20f, 0.54f);
                    text = ScreenBox(art, Rect.MinMaxRect(r.xMin - border, r.yMin - border, r.xMax + border, r.yMin + 0.18f * r.height));
                }
                else
                {
                    var bar = Frac(0.06f, 0.83f, 0.885f, 0.955f);
                    var attribute = Frac(0.835f, 0.945f, 0.885f, 0.96f);
                    name = Rect.MinMaxRect(Mathf.Min(bar.xMin, attribute.xMin), Mathf.Min(bar.yMin, attribute.yMin),
                        Mathf.Max(bar.xMax, attribute.xMax), Mathf.Max(bar.yMax, attribute.yMax));
                    picture = Frac(0.12f, 0.885f, 0.285f, 0.82f);
                    text = ScreenBox(art, Rect.MinMaxRect(r.xMin - border, r.yMin - border, r.xMax + border, r.yMin + 0.262f * r.height));
                }
                // Best fit reports the size it used in pixels at the canvas's scale: back to layout units.
                int used = _plateText.cachedTextGenerator.fontSizeUsedForBestFit;
                int units = used > 0 ? Mathf.RoundToInt(used / Mathf.Max(0.01f, _plateText.pixelsPerUnit)) : _plateText.fontSize;
                return (ScreenBox(_plate, _plate.rect), _plateText.enabled ? _plateText.text : "", units, name, picture, text);
            }
        }

        /// <summary>For checks: the action tag's word ("" none).</summary>
        public string DebugActionTag => transform.Find("Act")?.GetComponentInChildren<Text>() is Text t ? t.text : "";

        /// <summary>For checks: your own set card's label (null: none): its kind and name as drawn ("kind\nname"), its screen rect and the name's size.</summary>
        public (string text, Rect screen, int fontSize)? DebugSetLabel => _label == null || _labelKind == null || _labelName == null ? null
            : ((string text, Rect screen, int fontSize)?)(_labelKind.text + "\n" + _labelName.text, ScreenBox(_label, _label.rect), _labelName.fontSize);

        /// <summary>
        /// For checks: that label's kind line's size and colour, its plate's colour (see-through), its name's lines and the widest
        /// one's width as drawn, and the plate's width (layout units).
        /// </summary>
        public (int kindSize, Color kind, Color plate, int nameLines, float widest, float plateWidth)? DebugSetLabelLook => _label == null || _labelKind == null || _labelName == null ? null
            : ((int, Color, Color, int, float, float)?)(_labelKind.fontSize, _labelKind.color, _label.GetComponent<Image>().color, _labelName.cachedTextGenerator.lineCount,
                DrawnWidth(_labelName), _label.rect.width);

        /// <summary>A drawn text's letters from the leftmost to the rightmost (layout units; its lines are centred, so the widest line's width).</summary>
        private static float DrawnWidth(Text t)
        {
            float x0 = float.MaxValue, x1 = float.MinValue;
            foreach (var v in t.cachedTextGenerator.verts) { x0 = Mathf.Min(x0, v.position.x); x1 = Mathf.Max(x1, v.position.x); }
            return x1 > x0 ? (x1 - x0) / t.pixelsPerUnit : 0;
        }

        /// <summary>
        /// The face's picture, between its name and its text box (which the Large plate covers), in world space: its centre and
        /// its half-extents along the face's own x and y (they turn with the card); null without a face. JAK-192: a stat change's
        /// label sits there, clear of the card's name and stat line (HE-18).
        /// </summary>
        public (Vector3 centre, Vector3 right, Vector3 up)? PictureFrame()
        {
            if (_face == null) return null;
            var art = _face.rectTransform;
            var r = art.rect;
            var f = PictureFrac;
            Vector3 P(float fx, float fy) => art.TransformPoint(new Vector3(r.x + fx * r.width, r.y + fy * r.height));
            var c = P(f.center.x, f.center.y);
            return (c, P(f.xMax, f.center.y) - c, P(f.center.x, f.yMax) - c);
        }

        /// <summary>The face's picture as fractions of the face (the plain face's and the card picture's art box).</summary>
        private Rect PictureFrac => _plainFace ? Rect.MinMaxRect(0.06f, 0.20f, 0.94f, 0.54f) : Rect.MinMaxRect(0.12f, 0.285f, 0.885f, 0.82f);


        /// <summary>
        /// For checks (HE-18): the face's name bar, picture and text box, and the Large plate, as the quads drawn on screen
        /// (turned with the card; corners in order); the plate's empty when none; null without a face.
        /// </summary>
        public (Vector2[] nameBar, Vector2[] picture, Vector2[] textBox, Vector2[] plate)? DebugFaceQuads
        {
            get
            {
                if (_face == null) return null;
                var art = _face.rectTransform;
                var r = art.rect;
                float border = _highlighted ? 5 : 3;
                Vector2[] Quad(RectTransform rt, Rect l) => new[] { new Vector3(l.xMin, l.yMin), new Vector3(l.xMax, l.yMin), new Vector3(l.xMax, l.yMax), new Vector3(l.xMin, l.yMax) }
                    .Select(v => (Vector2)rt.TransformPoint(v)).ToArray();
                Vector2[] Frac(float x0, float x1, float y0, float y1) => Quad(art, new Rect(r.x + x0 * r.width, r.y + y0 * r.height, (x1 - x0) * r.width, (y1 - y0) * r.height));
                var pf = PictureFrac;
                var picture = Frac(pf.xMin, pf.xMax, pf.yMin, pf.yMax);
                var name = _plainFace ? Frac(0.06f, 0.94f, 0.56f, 0.95f) : Frac(0.06f, 0.945f, 0.885f, 0.96f);
                var text = Quad(art, Rect.MinMaxRect(r.xMin - border, r.yMin - border, r.xMax + border, r.yMin + (_plainFace ? 0.18f : 0.262f) * r.height));
                var plate = _plate != null ? Quad(_plate, _plate.rect) : new Vector2[0];
                return (name, picture, text, plate);
            }
        }

        /// <summary>A rect in <paramref name="rt"/>'s own space as a box on screen (the board's canvas is an overlay).</summary>
        private static Rect ScreenBox(RectTransform rt, Rect local)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var p in new[] { new Vector3(local.xMin, local.yMin), new Vector3(local.xMax, local.yMin), new Vector3(local.xMin, local.yMax), new Vector3(local.xMax, local.yMax) })
            {
                var w = rt.TransformPoint(p);
                x0 = Mathf.Min(x0, w.x); y0 = Mathf.Min(y0, w.y); x1 = Mathf.Max(x1, w.x); y1 = Mathf.Max(y1, w.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        public static RectTransform Pile(Transform parent, string label, Vector2 center, int count, FieldCard? top, CardInfo? topInfo,
            int owner, Action<CardInfo>? onHover, Action? onClick = null, bool highlight = false, uint cover = 0)
        {
            var slot = Ui.Placed(label, parent, center, FieldSize);
            Ui.Image(slot, highlight ? Actionable : new Color(1, 1, 1, 0.06f));
            slot.gameObject.AddComponent<CardView>()._onClick = onClick;
            if (count > 0)
            {
                if (top != null && topInfo != null)
                    Create(slot, Vector2.zero, FieldSize - (highlight ? new Vector2(8, 8) : Vector2.zero), top, topInfo, owner, true,
                        onHover, offField: true, onClick: onClick);
                else
                {
                    var back = Ui.Stretched("Back", slot, Vector2.zero, Vector2.one);
                    if (highlight) back.offsetMin = new Vector2(4, 4);
                    if (highlight) back.offsetMax = new Vector2(-4, -4);
                    DrawBack(back, star: false, owner: owner, cover: cover).raycastTarget = false;
                }
            }
            if (count > 0)
            {
                // The count sits where a card back's star would: no star under it, however the pile's top was drawn.
                foreach (var part in slot.GetComponentsInChildren<Transform>(true))
                    if (part.name == "Star") part.gameObject.SetActive(false);
                // The count big on the pile itself (Link Evolution): readable at a glance across the table.
                var number = Ui.Text(Ui.Stretched("Number", slot, Vector2.zero, Vector2.one), count.ToString(), FxSettings.Scaled(34), Color.white);
                Typography.Hero(Typography.Counter(Typography.Strong(number)));
                number.raycastTarget = false;
                var outline = number.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0, 0, 0, 0.95f);
                outline.effectDistance = new Vector2(2, -2);
                number.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -3);
            }
            else
            {
                // Empty: the pile's own mark, faint (a cross for the GY, a crossed card for banished...).
                var icon = Ui.Placed("Empty", slot, Vector2.zero, new Vector2(48, 48)).gameObject.AddComponent<RawImage>();
                icon.texture = Icons.For(label switch { "GY" => "zone-gy", "Banished" => "zone-banish", "Extra" => "zone-extra", _ => "zone-deck" });
                icon.color = new Color(1, 1, 1, 0.28f);
                icon.raycastTarget = false;
            }
            // Its name on a dark plate underneath (the shared hint plate, Ui.HintPlate), so it reads on any mat picture.
            // (Shell text under the card, not on it: the zone label is Caption.)
            if (BoardDisplay.LargeLabels)
            {
                // Label size, Large (design note F): the Large Caption in a 22-high box at -70, its plate hugging the line (no
                // padding above and below: it sits in the 20-unit gap between stacked piles).
                var large = Ui.Placed("Count", slot, new Vector2(0, -FieldSize.y / 2 - 10), new Vector2(FieldSize.x + 30, 22));
                var words = Ui.Text(large, label, TextRole.Caption, new Color(1, 1, 1, 0.92f));
                words.fontSize = BoardView.LabelSize(TextRole.Caption);
                if (Ui.HintPlate(words) != null && words.TryGetComponent<HintPlateFollower>(out var follower))
                {
                    follower.Padding = new Vector2(8, 0);
                    follower.Fit();
                }
            }
            else
            {
                var badge = Ui.Placed("Count", slot, new Vector2(0, -FieldSize.y / 2 - 12), new Vector2(FieldSize.x + 30, 19));
                Ui.HintPlate(Ui.Text(badge, label, TextRole.Caption, new Color(1, 1, 1, 0.92f)));
            }
            if (highlight && FxSettings.PlayableTabs)
            {
                if (Mutant == "glyphtag") ActionTab(slot, FieldSize); // the check's mutant: the old ▶ tab
                else WordTag(slot, WordAt.Pile, FieldSize, flip: false);
            }
            return slot;
        }

        /// <summary>The card under the pointer (any screen), or null: the play layout keeps the card detail open while there is one.</summary>
        public static CardView? PointerCard { get; private set; }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_info == null) return;
            PointerCard = this;
            Hovered = (_info.Code, _look);
            _onHover?.Invoke(_info);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (PointerCard == this) PointerCard = null;
        }

        private void OnDisable()
        {
            if (PointerCard == this) PointerCard = null;
        }

        /// <summary>For checks: how many clicks cards have been given (S3-7g: none from a press on the board chooser).</summary>
        public static int DebugClicks { get; private set; }

        public void OnPointerClick(PointerEventData eventData)
        {
            DebugClicks++;
            if (eventData.dragging) return; // a drag that ends on the card isn't a click
            if (_editorClick != null) { _editorClick(eventData.button); return; }
            if (eventData.button == PointerEventData.InputButton.Right) _onRightClick?.Invoke();
            else _onClick?.Invoke();
        }

        private Action<PointerEventData.InputButton>? _editorClick;

        /// <summary>
        /// The deck editor's cards (click to focus, docs/dev/EDITOR-CLICK-FOCUS-SPEC-2026-11-19.md): every click goes to
        /// <paramref name="click"/> with its button (a drag that ends on the card still isn't one), and pointing at the card
        /// only lifts it with a hairline (a Tile hover, its border's colour left alone). Make the view with no hover action,
        /// so pointing never changes the card detail. Duel boards never call this: their cards keep hover as it is.
        /// </summary>
        public void EditorMode(Action<PointerEventData.InputButton> click)
        {
            _editorClick = click;
            var hover = UiHover.Add((RectTransform)transform, HoverStyle.Tile);
            hover.Fill = null; // lift and hairline only: the border keeps its meaning (gold, the owner's blue)
        }

        /// <summary>Cards narrower than this leave the Level / Rank out of their stat line (ATK/DEF come first).</summary>
        private const float MinWidthForLevel = 80;

        private static string StatLine(FieldCard card, CardInfo? info, bool withLevel = true, bool atkOnly = false)
        {
            var type = info?.Type ?? card.Type;
            if ((type & CardType.Monster) == 0) return (type & CardType.Spell) != 0 ? "SPELL" : "TRAP";
            // Stats above their printed values show in blue with ▲, below in red with ▼ (Master Duel's colors, plus an
            // arrow so it isn't color alone). "?" stats (printed 0) are left plain.
            string Stat(int now, int printed) =>
                info == null || printed <= 0 || now == printed || !card.IsFaceUp ? CardDetail.Stat(now)
                : now > printed ? $"<color=#6FC3FF>▲{now}</color>" : $"<color=#FF7070>▼{now}</color>";
            if ((type & CardType.Link) != 0)
                return withLevel ? $"ATK {Stat(card.Attack, info?.Attack ?? 0)} LINK-{card.LinkRating}" : $"ATK {Stat(card.Attack, info?.Attack ?? 0)}";
            // A card drawn outside a duel (shop, packs, editor) often has no Rank set: its printed one is in the card's
            // Level (low byte), as the data stores it.
            int rank = card.Rank > 0 ? (int)card.Rank : (int)((info?.Level ?? (uint)card.Level) & 0xff);
            var stars = (type & CardType.Xyz) != 0 ? $"R{rank}" : $"L{card.Level}";
            var mats = card.OverlayCount > 0 ? $" [{card.OverlayCount}]" : "";
            var stats = atkOnly ? Stat(card.Attack, info?.Attack ?? 0) : $"{Stat(card.Attack, info?.Attack ?? 0)}/{Stat(card.Defense, info?.Defense ?? 0)}{mats}";
            return withLevel ? $"{stars} {stats}" : stats;
        }

        public static Color FrameColor(uint type)
        {
            if ((type & CardType.Spell) != 0) return Ui.Hex("#1D9C73");
            if ((type & CardType.Trap) != 0) return Ui.Hex("#B0457F");
            if ((type & CardType.Token) != 0) return Ui.Hex("#9A9A9A");
            if ((type & CardType.Link) != 0) return Ui.Hex("#245FAF");
            if ((type & CardType.Xyz) != 0) return Ui.Hex("#262626");
            if ((type & CardType.Synchro) != 0) return Ui.Hex("#E4E4E4");
            if ((type & CardType.Fusion) != 0) return Ui.Hex("#8853B0");
            if ((type & CardType.Ritual) != 0) return Ui.Hex("#5B8DD9");
            if ((type & 0x20) != 0) return Ui.Hex("#D07A35"); // Effect
            return Ui.Hex("#D9B85C"); // Normal
        }

        private static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", "");

        /// <summary>
        /// Marks text drawn on a card (<see cref="CardText"/>) and gives it the card's floor: best fit from
        /// <paramref name="max"/> down to the size that is <paramref name="floorPx"/> on screen at this canvas's scale (and the
        /// card's own); returns that least size. <paramref name="cut"/>: a text that can't fit at it ends in "…".
        /// </summary>
        internal static int OnCard(Text t, int max, float floorPx = CardText.NameFloor, bool cut = false)
        {
            var fit = CardTextFit(t, max, floorPx, cut);
            fit.Refit(force: true);
            return fit.Least;
        }

        /// <summary>
        /// Text drawn on a card or a slab: a <see cref="CardText"/> that keeps it at <paramref name="floorPx"/> on screen or
        /// more, fitted now (when it has a canvas), when it's enabled and when the card's size on screen changes.
        /// </summary>
        internal static CardText CardTextFit(Text t, int max, float floorPx = CardText.NameFloor, bool cut = true)
        {
            if (!t.TryGetComponent<CardText>(out var fit)) fit = t.gameObject.AddComponent<CardText>();
            fit.FloorPx = floorPx;
            fit.Max = max;
            fit.Cut = cut;
            fit.Full = t.text;
            fit.Fitting = true;
            return fit;
        }

        public static Color TextColor(uint type) =>
            (type & (CardType.Xyz | CardType.Link | CardType.Spell | CardType.Trap | CardType.Fusion)) != 0
                ? Color.white
                : new Color(0.1f, 0.08f, 0.05f);
    }

    /// <summary>
    /// A text drawn on a card or a slab (the stat strip, NEGATED, a rarity mark, a slab's label rows): kept at
    /// <see cref="FloorPx"/> on screen or more (docs/dev/TYPE-AND-FONTS-SPEC-2026-11-21.md section 2), fitted when it's
    /// enabled and again when its size on screen changes (keyed by its scale and box, not every frame): best fit down to the
    /// size that is the floor; the first of <see cref="Choices"/> that fits; cut with "…" (<see cref="Cut"/>); else hidden,
    /// with its <see cref="Holder"/>. The layout rule judges it in screen pixels against <see cref="FloorPx"/>.
    /// </summary>
    public sealed class CardText : MonoBehaviour
    {
        /// <summary>Names, chips and stats: 7 px on screen; card text: 8 px.</summary>
        public const float NameFloor = 7, TextFloor = 8;
        public float FloorPx = NameFloor;
        public int Max = 11;
        public bool Cut;
        /// <summary>The words in full (a cut shows what fits of them).</summary>
        public string Full = "";
        /// <summary>Wordings from longest to shortest: the first that fits on one line at the floor is shown.</summary>
        public string[]? Choices;
        /// <summary>A graphic that goes with the text (its plate): hidden when the text is.</summary>
        public Graphic? Holder;
        /// <summary>Called with the least size before the text is measured (the strip grows to hold it).</summary>
        public System.Action<Text, int>? Adjust;
        /// <summary>The least size of the last fit (layout units).</summary>
        public int Least { get; private set; }
        /// <summary>False for a bare mark (added with AddComponent, as the layout rule's probes do): judged, never fitted.</summary>
        public bool Fitting;
        /// <summary>A least size of its own (layout units), above the floor's.</summary>
        public int MinSize;
        /// <summary>Hidden when its box is too low for one line at the floor (else it stays, best fit at the floor).</summary>
        public bool DropWhenShort = true;

        /// <summary>The least font size (layout units) whose whole pixels at <paramref name="pxPerUnit"/> are <paramref name="floorPx"/> or more.</summary>
        public static int LeastFor(float pxPerUnit, float floorPx)
        {
            float p = Mathf.Max(0.01f, pxPerUnit);
            int least = Mathf.Max(1, Mathf.CeilToInt(floorPx / p - 0.001f));
            while (least < 2000 && Mathf.Floor(least * p + 0.0001f) < floorPx - 0.001f) least++;
            return least;
        }

        private Text? _text;
        private string? _shown;
        private Vector4 _key = new Vector4(-1, -1, -1, -1);

        private void OnEnable() => Refit(force: true);
        private void LateUpdate() => Refit(force: false);

        public void Refit(bool force = false)
        {
            if (!Fitting || _text == null && !TryGetComponent(out _text)) return;
            var t = _text!;
            // Words set from outside since the last fit (a counter's new count) are the new full text.
            if (_shown != null && t.text != _shown) { Full = t.text; force = true; }
            var canvas = t.canvas != null ? t.canvas.rootCanvas : null;
            if (canvas == null) return; // not on screen yet: fitted when it is (OnEnable)
            float root = canvas.transform.lossyScale.y;
            float p = canvas.scaleFactor * (root > 0 && t.transform.lossyScale.y > 0 ? t.transform.lossyScale.y / root : 1);
            if (p <= 0.001f) return;
            var size = t.rectTransform.rect.size;
            var key = new Vector4(Mathf.Round(p * 1000) / 1000, size.x, size.y, t.text.Length > 0 ? 1 : 0);
            if (!force && key == _key) return;
            _key = key;
            if (_opened) { t.verticalOverflow = VerticalWrapMode.Truncate; _opened = false; }
            // Best fit sets text in whole pixels: the least size whose whole pixels are still the floor.
            int least = Mathf.Max(LeastFor(p, FloorPx), MinSize);
            Least = least;
            Adjust?.Invoke(t, least);
            size = t.rectTransform.rect.size;
            string text = Full;
            if (Choices != null)
            {
                text = Choices[Choices.Length - 1];
                foreach (var c in Choices)
                    if (CardView.TextWidth(t, System.Text.RegularExpressions.Regex.Replace(c, "<[^>]+>", ""), least) <= size.x - 2) { text = c; break; }
            }
            bool tall = CardView.TextHeight(t, "Ag", least, 0) <= size.y + 0.5f;
            bool wide = Cut || CardView.TextWidth(t, System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", ""), least) <= size.x + 0.5f
                        || text.Contains(" ") && CardView.TextHeight(t, text, least, size.x) <= size.y + 0.5f;
            bool show = (tall || !DropWhenShort) && (wide || !DropWhenShort) && text.Length > 0;
            t.enabled = show;
            if (Holder != null) Holder.enabled = show;
            if (!show) { _shown = t.text; return; }
            t.text = text;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = least;
            t.resizeTextMaxSize = Mathf.Max(Max, least);
            t.fontSize = Mathf.Max(Max, least);
            if (Cut)
            {
                Ui.OneLine(t, least);
                if (!DebugWidthOnly && !FitHeight(t, least) && tall) { t.verticalOverflow = VerticalWrapMode.Overflow; _opened = true; }
            }
            _shown = t.text;
        }

        /// <summary>For checks (`-albummutant widthonly`): a cut text fitted by its width alone, as before JAK-210.</summary>
        internal static bool DebugWidthOnly;

        /// <summary>The box was within the half unit <see cref="Refit"/> allows but still dropped the line at its least size: drawn over it.</summary>
        private bool _opened;

        private static readonly TextGenerator BoxGen = new TextGenerator(), OpenGen = new TextGenerator();

        /// <summary>
        /// Shrinks a one-line text, down to <paramref name="least"/>, until its box drops none of it (JAK-210): Ui.OneLine fits the
        /// width only, and a line a fraction taller than its box is dropped whole (a slab's "GEM MINT" at 1440x900). Judged with
        /// the text's own settings, as the screen draws it. False when its box still drops some of it at <paramref name="least"/>.
        /// </summary>
        private static bool FitHeight(Text t, int least)
        {
            if (t.verticalOverflow != VerticalWrapMode.Truncate) return true;
            var size = t.rectTransform.rect.size;
            if (size.x <= 0 || size.y <= 0) return true;
            for (; ; t.fontSize--)
            {
                var settings = t.GetGenerationSettings(size);
                BoxGen.Populate(t.text, settings);
                settings.verticalOverflow = VerticalWrapMode.Overflow;
                OpenGen.Populate(t.text, settings);
                if (Drawn(BoxGen) >= Drawn(OpenGen)) return true;
                if (t.fontSize <= least) return false;
            }
        }

        private static int Drawn(TextGenerator gen)
        {
            int n = 0;
            var chars = gen.characters;
            for (int i = 0; i < chars.Count; i++) if (chars[i].charWidth > 0) n++;
            return n;
        }
    }
}

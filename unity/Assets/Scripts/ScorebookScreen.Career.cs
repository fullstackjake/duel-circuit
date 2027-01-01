using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>The Scorebook's Career tab (spec 9.1): the top strip, the left page "Who you are", the right page "Your numbers".</summary>
    public sealed partial class ScorebookScreen
    {
        // Copy (docs/dev/CAREER-COPY-2026-12-01.md).
        public const string MarginPlayStyle = "Monsters, spells, traps. I just write down the split. What you do with it is yours.";
        public const string MarginNemesis = "Everybody gets one. Mine was a fellow with a tin of mints. Never did beat him.";
        public const string MarginLongest = "Longest one in the book. I brought a second coffee for that one.";
        public const string MarginFavCard = "You keep reaching for that one. I'd say it's earned the sleeve.";
        public const string MarginFavDeck = "A deck gets worn in, like a good chair. This one's got a dent in it.";
        public const string MarginStreak = "Streaks end. I write them down anyway, in pencil, for luck.";
        public const string EmptyPlayStyle = "Nothing written here yet. Gus is waiting on your next duel.";
        public const string EmptyPlayStyleDetail = "Play a few monsters and Gus will sort them for you.";
        public const string EmptyFavCard = "No favourite yet. Play a few cards and Gus will see which one you reach for.";
        public const string EmptyFavDeck = "No deck on the books yet. Win one with it and it goes in.";
        public const string EmptyNemesis = "No nemesis yet. Don't get cocky. They turn up eventually.";
        public const string EmptyMostPlayed = "Nobody on the books yet. Sit down across from someone.";
        public const string EmptyRecord = "No duels on the page yet. First one's on the house.";
        public const string EmptyBest = "-", EmptyBestContext = "Not set yet";
        public const string EmptyOpponents = "Nobody here yet. Everyone you duel gets a line.";
        public const string EmptyDecks = "No decks logged. Duel with one and Gus will write it down.";
        public const string EmptyTag = "No tag duels yet. Find a partner.";
        public const string EmptyGroup = "Nothing written here yet.";
        public const string MemoryMark = "* from Gus's memory";
        public const string MemoryNote = "Gus counted these from the old shop tally. Close, not exact.";

        /// <summary>The 14 bests' labels (spec 3.3), in <see cref="CareerStats.BestKeys"/>' order.</summary>
        public static readonly IReadOnlyDictionary<string, string> BestLabels = new Dictionary<string, string>
        {
            ["bighit"] = "Biggest hit", ["turndmg"] = "Most damage in one turn", ["dealt"] = "Most damage in one duel",
            ["turnsummons"] = "Most summons in one turn", ["effectmon"] = "Most Effect Monsters in one duel", ["traps"] = "Most traps in one duel",
            ["spells"] = "Most spells in one duel", ["chainlen"] = "Longest chain", ["turnextradraws"] = "Most extra draws in one turn",
            ["fastest"] = "Fastest win", ["longest"] = "Longest duel", ["lowlp"] = "Lowest LP you won from",
            ["gap"] = "Biggest deficit overturned", ["streak"] = "Best win streak",
        };

        /// <summary>The right page's folding groups, in order (Economy added beside Collection: the 3.4 read-outs of DP).</summary>
        public static readonly string[] Groups = { "Cards played", "Summons", "Damage", "Duel shape", "Opponents", "Decks", "Collection", "Economy", "Modes", "Tag duels" };

        /// <summary>Groups open now (Cards played by default); kept while the game runs.</summary>
        private static readonly HashSet<string> OpenGroups = new HashSet<string> { "Cards played" };

        private enum OppSort { Name, Wins, Losses, Rate }
        private static OppSort _oppSort = OppSort.Wins;
        private static bool _oppDescending = true;

        private void BuildCareer()
        {
            var T = UiTheme.Current;
            var p = Shown;
            var c = p.Career;
            _opponentOrder.Clear();
            _groupHeaders.Clear();
            LeftPage(p, c);
            RightPage(p, c);
            var footer = Line(_root!, 40, 1046, 1840, 26, Footer, TextRole.Caption, T.TextDim);
            footer.raycastTarget = false;
        }

        private bool Memory(string key) => Shown.Career.FromMemory.Contains(key);

        private string Starred(string key, int value) => N(value) + (Memory(key) ? "*" : "");

        // ---- The top strip ------------------------------------------------------------------------------------------

        /// <summary>The top strip (y 100-170) on both tabs: your plate, you and your title, level and since, your record.</summary>
        private void TopStrip(Profile p)
        {
            var T = UiTheme.Current;
            var c = p.Career;
            var plate = Ui.Box(_root!, 40, 100, 60, 80);
            Ui.Image(plate, T.Inset).raycastTarget = false;
            plate.gameObject.AddComponent<RectMask2D>(); // the poster's frame and the emblem's glow stay inside the 60x80 plate
            var poster = _state?.Circuits != null ? Posters.Current(_state.Circuits, p) : null;
            var art = Ui.Placed("Art", plate, Vector2.zero, new Vector2(240, 320));
            art.localScale = Vector3.one * 0.25f;
            if (poster != null)
            {
                // At a quarter of its size the poster's words would be under the floor: the thumbnail shows its picture only.
                PosterView.Create(art, poster, Vector2.zero, 0f, tagline: false);
                foreach (var words in art.GetComponentsInChildren<Text>(true)) words.enabled = false;
            }
            else Emblem(art);
            var title = Acc.TitleText(p);
            Line(_root!, 116, 102, 520, 30, title == null ? "You" : $"You · <color={T.GoldHex}>{title}</color>", TextRole.Subhead, T.Text, strong: true);
            var since = c.Since ?? DateTime.Today;
            string small = c.FromMemory.Count > 0 ? $"Scorebook opened {Day(since)} · {MemoryMark}"
                : p.Cycle > 0 ? $"Level {p.Level} · NG+{p.Cycle} · counting since {Day(since)}"
                : $"Level {p.Level} · counting since {Day(since)}";
            Line(_root!, 116, 136, 900, 26, small, TextRole.Small, T.TextDim);
            int wins = c.Total("wins"), losses = c.Total("losses"), draws = c.Total("draws"), duels = wins + losses + draws;
            string record = $"{Starred("wins", wins)} W · {Starred("losses", losses)} L · {N(draws)} D" + (duels > 0 ? $" · {Percent(wins, duels)}" : "");
            Figure(_root!, 1100, 104, 780, 40, "record.top", record, TextRole.Heading, T.Text);
        }

        /// <summary>The emblem as the plate draws it (the Locker's tile): the card back's sparkle in a gold ring, on a soft glow.</summary>
        private static void Emblem(RectTransform at)
        {
            void Layer(Texture texture, float size, Color color)
            {
                var image = Ui.Placed("Emblem", at, Vector2.zero, new Vector2(size, size)).gameObject.AddComponent<RawImage>();
                image.texture = texture;
                image.color = color;
                image.raycastTarget = false;
            }
            // theme: kept, the plate's emblem art (as the duel board and the Locker draw it)
            Layer(BoardFx.Textures.Glow, 300, new Color(1f, 0.79f, 0.25f, 0.18f));
            Layer(BoardFx.Textures.Ring, 200, Ui.Hex("#C8901E"));
            Layer(CardView.Sparkle, 112, Ui.Hex("#FFC940"));
        }

        // ---- The left page: who you are -----------------------------------------------------------------------------

        private void LeftPage(Profile p, CareerStats c)
        {
            var T = UiTheme.Current;
            var page = _root!;
            // PLAY STYLE
            Caption(page, 40, 190, 820, "PLAY STYLE");
            int monsters = c.Total("monsters"), spells = c.Total("spells"), traps = c.Total("traps"), played = monsters + spells + traps;
            if (played == 0)
            {
                Wrap(page, 40, 216, 820, 58, EmptyPlayStyle, TextRole.Subhead, T.TextSoft, min: TextRole.Small);
                Ui.Well(Ui.Box(page, 40, 278, 820, 18), T.Well).raycastTarget = false;
                Line(page, 40, 302, 820, 26, EmptyPlayStyleDetail, TextRole.Small, T.TextDim);
            }
            else
            {
                var shares = Shares(new[] { monsters, spells, traps });
                Wrap(page, 40, 216, 820, 58, $"You play {shares[0]}% monsters, {shares[1]}% spells, {shares[2]}% traps.", TextRole.Subhead, T.Text, min: TextRole.Small);
                // The bar in the deck editor's monster, spell and trap colours.
                // theme: kept, the deck editor's card-kind colours (monster, spell, trap)
                var colors = new[] { Ui.Hex("#D07A35"), Ui.Hex("#1D9C73"), Ui.Hex("#B0457F") };
                var counts = new[] { monsters, spells, traps };
                float x = 40;
                for (int i = 0; i < 3; i++)
                {
                    float w = i == 2 ? 860 - x : Mathf.Round(820f * counts[i] / played);
                    if (w > 0) Ui.Image(Ui.Box(page, x, 278, w, 18), colors[i]).raycastTarget = false;
                    x += w;
                }
                if (monsters == 0) Line(page, 40, 302, 820, 26, EmptyPlayStyleDetail, TextRole.Small, T.TextDim);
                else
                {
                    int effect = c.Total("effectmon"), normal = c.Total("normalmon");
                    var kinds = new[] { ("Fusion", c.Total("fusion")), ("Synchro", c.Total("synchro")), ("Xyz", c.Total("xyz")), ("Link", c.Total("link")) };
                    int extra = kinds.Sum(k => k.Item2);
                    var named = kinds.Where(k => k.Item2 > 0).Select(k => $"{k.Item1} {N(k.Item2)}").ToList();
                    string detail = $"Monsters: {Percent(effect, monsters)} Effect · {Percent(normal, monsters)} Normal · {Percent(Math.Min(extra, monsters), monsters)} Extra Deck"
                                    + (named.Count > 0 ? $" ({string.Join(", ", named)})" : "");
                    Line(page, 40, 302, 820, 26, detail, TextRole.Small, T.TextSoft);
                }
                Margin(page, 40, 330, 820, 24, MarginPlayStyle);
            }

            // FAVOURITE CARD: the existing card view (the player's own picture, or the plain frame), never new art.
            Caption(page, 40, 364, 820, "FAVOURITE CARD");
            var fav = c.Cards.Where(k => k.Value.plays > 0).OrderByDescending(k => k.Value.plays).ThenBy(k => k.Key).Select(k => (KeyValuePair<uint, (int plays, int finishes)>?)k).FirstOrDefault();
            var slot = Ui.Box(page, 40, 390, 120, 175);
            Ui.Image(slot, T.Inset).raycastTarget = false;
            if (fav is { } f)
            {
                var info = _cards?.Get(f.Key);
                var shown = new FieldCard
                {
                    Code = f.Key, Type = info?.Type ?? 0, Level = info?.Level ?? 0, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0, Position = 0x1,
                };
                CardView.Create(slot, Vector2.zero, new Vector2(120, 175), shown, info, 0, true, null, offField: true);
                Line(page, 176, 394, 560, 30, info?.Name ?? $"Card {f.Key}", TextRole.Subhead, T.Text, plain: true, strong: true);
                Line(page, 176, 428, 560, 26, f.Value.plays == 1 ? "played once" : $"played {N(f.Value.plays)} times", TextRole.Body, T.TextSoft);
                if (f.Value.finishes > 0)
                    Line(page, 176, 456, 560, 26, f.Value.finishes == 1 ? "finished 1 duel" : $"finished {N(f.Value.finishes)} duels", TextRole.Body, T.TextSoft);
                Margin(page, 176, 492, 684, 44, MarginFavCard);
            }
            else Wrap(page, 176, 394, 684, 60, EmptyFavCard, TextRole.Body, T.TextDim, min: TextRole.Small);

            // FAVOURITE DECK
            Caption(page, 40, 576, 820, "FAVOURITE DECK");
            var deck = c.Decks.Values.OrderByDescending(d => d.Duels).ThenByDescending(d => d.Wins).ThenBy(d => d.Name, StringComparer.Ordinal).FirstOrDefault();
            if (deck != null && deck.Duels > 0)
            {
                Line(page, 40, 602, 600, 30, deck.Name, TextRole.Subhead, T.Text, plain: true, strong: true);
                Line(page, 40, 634, 820, 26, $"{N(deck.Duels)} duels · {N(deck.Wins)} wins" + (deck.Loaner ? " · loaner" : ""), TextRole.Body, T.TextSoft);
                Margin(page, 40, 662, 820, 24, MarginFavDeck);
            }
            else Line(page, 40, 602, 820, 30, EmptyFavDeck, TextRole.Body, T.TextDim, min: TextRole.Small);

            // NEMESIS and MOST PLAYED
            var vs = Opponents(p);
            var nemesis = vs.Where(o => o.losses > 0).OrderByDescending(o => o.losses - o.wins).ThenByDescending(o => o.losses).ThenBy(o => o.name, StringComparer.Ordinal).FirstOrDefault();
            var regular = vs.Where(o => o.wins + o.losses > 0).OrderByDescending(o => o.wins + o.losses).ThenBy(o => o.name, StringComparer.Ordinal).FirstOrDefault();
            Caption(page, 40, 696, 400, "NEMESIS");
            Caption(page, 480, 696, 400, "MOST PLAYED");
            Person(page, 40, nemesis.id, nemesis.name, nemesis.wins, nemesis.losses, EmptyNemesis);
            Person(page, 480, regular.id, regular.name, regular.wins, regular.losses, EmptyMostPlayed);
            if (nemesis.id != null) Margin(page, 40, 826, 820, 24, MarginNemesis);

            // RECORD
            Caption(page, 40, 858, 820, "RECORD");
            int wins = c.Total("wins"), losses = c.Total("losses"), draws = c.Total("draws"), duels = c.Total("duels");
            if (duels == 0 && wins + losses + draws == 0) Line(page, 40, 884, 820, 30, EmptyRecord, TextRole.Body, T.TextDim);
            else
            {
                int first = c.Total("first"), second = c.Total("second");
                var rows = new (string label, string key, string value)[]
                {
                    ("Wins", "career.wins", Starred("wins", wins)), ("Losses", "career.losses", Starred("losses", losses)),
                    ("Draws", "career.draws", N(draws)), ("Win rate", "record.rate", Percent(wins, wins + losses + draws)),
                    ("Going first", "record.first", first > 0 ? $"{Percent(c.Total("firstwins"), first)} of {N(first)}" : "-"),
                    ("Going second", "record.second", second > 0 ? $"{Percent(c.Total("secondwins"), second)} of {N(second)}" : "-"),
                    ("Concessions", "career.conceded", N(c.Total("conceded"))), ("Left mid-way", "career.left", N(c.Total("left"))),
                };
                for (int i = 0; i < rows.Length; i++)
                {
                    float x = i < 4 ? 40 : 480, y = 884 + (i % 4) * 30;
                    Line(page, x, y, 220, 30, rows[i].label, TextRole.Body, T.TextSoft);
                    Figure(page, x + 224, y, 176, 30, rows[i].key, rows[i].value, TextRole.Subhead, T.Text);
                }
                if (c.FromMemory.Count > 0) Line(page, 40, 1004, 820, 24, $"{MemoryMark}: {MemoryNote}", TextRole.Caption, T.TextDim);
            }
        }

        /// <summary>Shares that add up to 100 (largest remainder).</summary>
        internal static int[] Shares(IReadOnlyList<int> counts)
        {
            int total = counts.Sum();
            var shares = new int[counts.Count];
            if (total <= 0) return shares;
            var rest = new List<(int i, double frac)>();
            int sum = 0;
            for (int i = 0; i < counts.Count; i++)
            {
                double exact = 100.0 * counts[i] / total;
                shares[i] = (int)Math.Floor(exact);
                sum += shares[i];
                rest.Add((i, exact - shares[i]));
            }
            foreach (var r in rest.OrderByDescending(r => r.frac).ThenBy(r => r.i).Take(100 - sum)) shares[r.i]++;
            return shares;
        }

        /// <summary>Everyone in the save's record: id, name, wins, losses.</summary>
        private List<(string id, string name, int wins, int losses)> Opponents(Profile p)
        {
            var ids = p.Wins.Where(w => w.Value > 0).Select(w => w.Key).Concat(p.Losses.Where(l => l.Value > 0).Select(l => l.Key)).Distinct();
            return ids.Select(id => (id, NameOf(id), p.WinsAgainst(id), p.Losses.TryGetValue(id, out var l) ? l : 0)).ToList();
        }

        private string NameOf(string id) => _state != null ? _state.CharacterName(id) : id;

        /// <summary>A portrait 96x96, the name and the record "W-L", or the empty line.</summary>
        private void Person(RectTransform page, float x, string? id, string? name, int wins, int losses, string empty)
        {
            var T = UiTheme.Current;
            if (id == null) { Wrap(page, x, 722, 400, 60, empty, TextRole.Body, T.TextDim, min: TextRole.Small); return; }
            Portrait(page, x, 722, 96, id, name ?? id);
            Line(page, x + 108, 726, 292, 30, name ?? id, TextRole.Subhead, T.Text, plain: true, strong: true);
            Figure(page, x + 108, 760, 292, 30, "", $"{N(wins)}-{N(losses)}", TextRole.Subhead, T.TextSoft, TextAnchor.MiddleLeft);
        }

        /// <summary>A character's existing portrait (head crop) in a square, else their initial.</summary>
        private void Portrait(RectTransform parent, float x, float y, float size, string id, string name)
        {
            var T = UiTheme.Current;
            var box = Ui.Box(parent, x, y, size, size);
            Ui.Image(box, T.Inset).raycastTarget = false;
            box.gameObject.AddComponent<RectMask2D>();
            if (!Portraits.PlaceHead(box, id))
            {
                var initial = Ui.Text(Ui.Stretched("Initial", box, Vector2.zero, Vector2.one), name.Length > 0 ? name.Substring(0, 1).ToUpperInvariant() : "?",
                    size >= 60 ? TextRole.Title : TextRole.Subhead, T.TextSoft);
                Typography.Strong(initial);
            }
        }

        // ---- The right page: your numbers ---------------------------------------------------------------------------

        private void RightPage(Profile p, CareerStats c)
        {
            var T = UiTheme.Current;
            var content = Scroller(_root!, 960, 190, 920, 840);
            const float W = 904;
            float y = 0;
            Caption(content, 0, y, W, "RECORDS");
            y += 30;
            var keys = CareerStats.BestKeys;
            for (int i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                float x = (i % 2) * 464, top = y + (i / 2) * 96;
                var cell = Ui.Box(content, x, top, 440, 90);
                Ui.Image(cell, T.Inset).raycastTarget = false;
                bool set = c.Bests.TryGetValue(key, out var best) && best != null;
                string figure = !set ? EmptyBest : key == "fastest" || key == "longest" ? $"{N(best!.Value)} turns" : N(best!.Value);
                Figure(cell, 14, 4, 412, 34, "best." + key, figure, TextRole.Heading, set ? T.Text : T.TextFaint, TextAnchor.MiddleLeft);
                Line(cell, 14, 40, 412, 22, BestLabels.TryGetValue(key, out var label) ? label : key, TextRole.Small, T.TextSoft);
                Line(cell, 14, 64, 412, 22, !set ? EmptyBestContext : GusSawBigger(p, key, best!) ? SeenBigger : BestContext(best!), TextRole.Caption, T.TextDim, plain: true);
            }
            y += 7 * 96 + 4;
            // Gus's notes beside the longest duel and the win streak, once there's one to remark on.
            if (c.Bests.ContainsKey("longest")) { Margin(content, 0, y, W, 24, MarginLongest); y += 26; }
            if (c.Bests.ContainsKey("streak")) { Margin(content, 0, y, W, 24, MarginStreak); y += 26; }
            y += 12;
            foreach (var group in Groups) y = Group(content, y, group, p, c);
            ContentHeight(y + 40);
        }

        /// <summary>Overkill's hint, on the biggest-hit record (JAK-60).</summary>
        public const string SeenBigger = "Gus: I've seen bigger. Once.";
        private const string BiggerSecret = "overkill";
        private const int BiggerFrom = 8000;

        /// <summary>A biggest hit of 8,000 or more has Gus's note for its context line until Overkill is found.</summary>
        private bool GusSawBigger(Profile p, string key, CareerBest best) =>
            key == "bighit" && best.Value >= BiggerFrom && Acc.Find(BiggerSecret) is { Hidden: true } && !Secrets.Found(p, BiggerSecret);

        /// <summary>"vs Vera · Warrior's Charge · 2 Dec 2026 · NG+1".</summary>
        private string BestContext(CareerBest best)
        {
            var parts = new List<string>();
            if (best.Opponent.Length > 0 && best.Opponent != "-") parts.Add($"vs {NameOf(best.Opponent)}");
            if (best.Deck.Length > 0) parts.Add(best.Deck);
            var day = Day(best.Date);
            if (day.Length > 0) parts.Add(day);
            if (best.Cycle > 0) parts.Add($"NG+{best.Cycle}");
            return parts.Count == 0 ? "" : string.Join(" · ", parts);
        }

        /// <summary>A folding group: its header (click to open or close), then its rows when open. Returns the y after it.</summary>
        private float Group(RectTransform content, float y, string name, Profile p, CareerStats c)
        {
            var T = UiTheme.Current;
            const float W = 904;
            bool open = OpenGroups.Contains(name);
            var header = Ui.Box(content, 0, y, W, 44);
            Ui.Image(header, open ? T.RowSelected : T.RowA);
            Line(header, 14, 0, W - 28, 44, (open ? "▾ " : "▸ ") + name.ToUpperInvariant(), TextRole.Label, T.Text, strong: true);
            Ui.Clickable(header, () => ToggleGroup(name), style: HoverStyle.Tile);
            _groupHeaders[name] = header;
            y += 48;
            if (!open) return y + 2;
            switch (name)
            {
                case "Opponents": return OpponentTable(content, p, Rows(content, OpponentRows(p), y)) + 8;
                case "Decks": return DeckTable(content, c, Rows(content, DeckRows(c), y)) + 8;
                case "Tag duels": return TagGroup(content, c, y) + 8;
            }
            var rows = GroupRows(name, p, c);
            if (rows.All(r => r.zero)) { Line(content, 14, y, W - 28, 30, EmptyGroup, TextRole.Body, T.TextDim); return y + 40; }
            return Rows(content, rows, y) + 8;
        }

        private readonly Dictionary<string, RectTransform> _groupHeaders = new Dictionary<string, RectTransform>();

        private void ToggleGroup(string name)
        {
            if (!OpenGroups.Remove(name)) OpenGroups.Add(name);
            float at = _content != null ? _content.anchoredPosition.y : 0;
            Build();
            ScrollTo(at);
        }

        /// <summary>A row of a group: figure (Subhead, right-aligned in 140) and label (Body, 280); zero: nothing counted yet.</summary>
        private readonly struct Row
        {
            public readonly string Key, Figure, Label;
            public readonly bool zero;
            public Row(string key, string figure, string label, bool isZero) { Key = key; Figure = figure; Label = label; zero = isZero; }
        }

        /// <summary>Rows in two columns, 32 high. Returns the y after them.</summary>
        private float Rows(RectTransform content, IReadOnlyList<Row> rows, float y)
        {
            var T = UiTheme.Current;
            for (int i = 0; i < rows.Count; i++)
            {
                float x = (i % 2) * 464, top = y + (i / 2) * 32;
                Figure(content, x, top, 140, 32, rows[i].Key, rows[i].Figure, TextRole.Subhead, rows[i].zero ? T.TextFaint : T.Text);
                Line(content, x + 152, top, 280, 32, rows[i].Label, TextRole.Body, T.TextSoft, plain: true, min: TextRole.Small);
            }
            return y + (rows.Count + 1) / 2 * 32;
        }

        private Row Career(string key, string label)
        {
            int v = Acc.Value(Shown, "career." + key);
            return new Row("career." + key, Starred(key, v), label, v == 0);
        }

        private static Row Read(string key, int value, string label, string? figure = null) =>
            new Row("read." + key, figure ?? N(value), label, value == 0);

        private List<Row> GroupRows(string name, Profile p, CareerStats c)
        {
            switch (name)
            {
                case "Cards played":
                    return new List<Row>
                    {
                        Career("played", "Cards played"), Career("distinct", "Different cards played"),
                        Career("monsters", "Monsters"), Career("effectmon", "Effect Monsters"), Career("normalmon", "Normal Monsters"),
                        Career("spells", "Spells"), Career("traps", "Traps"),
                        Career("spellnormal", "Normal Spells"), Career("spellquick", "Quick-Play Spells"), Career("spellcont", "Continuous Spells"),
                        Career("spellequip", "Equip Spells"), Career("spellfield", "Field Spells"), Career("spellritual", "Ritual Spells"),
                        Career("trapnormal", "Normal Traps"), Career("trapcont", "Continuous Traps"), Career("trapcounter", "Counter Traps"),
                    };
                case "Summons":
                    return new List<Row>
                    {
                        Career("summons", "Summons"), Career("specialsum", "Special Summons"), Career("fusion", "Fusion Summons"),
                        Career("synchro", "Synchro Summons"), Career("xyz", "Xyz Summons"), Career("link", "Link Summons"),
                        Career("tribute", "Tribute Summons"), Career("ritual", "Ritual Summons"),
                    };
                case "Damage":
                    return new List<Row>
                    {
                        Career("dealt", "Damage dealt"), Career("battledmg", "Battle damage"), Career("burndmg", "Effect damage"),
                        Career("taken", "Damage taken"), Career("paid", "LP paid as cost"), Career("gained", "LP gained"),
                    };
                case "Duel shape":
                    return new List<Row>
                    {
                        Career("duels", "Duels counted"), Career("turns", "Turns"), Career("first", "Went first"), Career("second", "Went second"),
                        Career("firstwins", "Wins going first"), Career("secondwins", "Wins going second"), Career("links", "Chain links you added"),
                        Career("drawn", "Cards drawn"), Career("extradraws", "Extra draws"), Career("attacks", "Attacks declared"),
                        Career("direct", "Direct attacks"), Career("battlekills", "Monsters destroyed in battle"),
                        Career("finnormal", "Finished by a Normal Monster"), Career("finextra", "Finished by an Extra Deck monster"),
                        Career("finbattle", "Finished in battle"), Career("fineffect", "Finished by effect damage"),
                        Career("flawless", "Flawless wins"), Career("comeback", "Comeback wins"), Career("streak", "Current win streak"),
                        Career("conceded", "Concessions"), Career("left", "Duels left mid-way"),
                    };
                case "Collection": return CollectionRows(p);
                case "Economy": return EconomyRows(p);
                case "Modes": return ModeRows(p);
            }
            return new List<Row>();
        }

        private List<Row> OpponentRows(Profile p) => new List<Row> { new Row("career.beaten", N(Acc.Value(p, "beaten")), "Different duelists beaten", Acc.Value(p, "beaten") == 0) };

        private List<Row> DeckRows(CareerStats c) => new List<Row>
        {
            Career("owndeckswon", "Own decks that won"), Career("loanerduels", "Duels with a loaner"), Career("loanerwins", "Wins with a loaner"),
        };

        private List<Row> CollectionRows(Profile p)
        {
            var rows = new List<Row>
            {
                Read("packs", p.PacksOpened, "Packs opened"), Read("cards", p.Collection.Total, "Cards owned"),
                Read("distinct", p.Collection.Distinct, "Different cards owned"), Read("sets", p.SetsDone.Count, "Sets completed"),
                Read("slabs", p.Collection.All.Count(x => x.IsSlab), "Slabs"), Read("gem", p.Collection.All.Count(x => x.Slab >= 10 && !x.IsKeepsake), "Gem Mint slabs"),
                Read("stamps", p.Stamps.Values.Count(s => AlbumStamps.Get(s.Id) != null), "Album stamps"),
            };
            if (_state != null)
            {
                rows.Add(Read("spreads", AlbumSpreads.FinishedCount(p, _state.Spreads), "Spreads finished"));
                var all = _state.Unlocks.Bounties.All;
                int claimed = all.Count(b => p.Unlocks.Contains("bounty:" + b.Id));
                rows.Add(Read("bounties", claimed, "Bounties claimed", $"{N(claimed)} of {N(all.Count)}"));
            }
            rows.Add(Read("tokens", p.Tokens + p.TokensSpent, "Card Tokens earned"));
            rows.Add(Read("tokensspent", p.TokensSpent, "Card Tokens spent"));
            return rows;
        }

        private List<Row> EconomyRows(Profile p)
        {
            var (earnedKinds, spentKinds) = EconomyKinds(p);
            int earned = earnedKinds.Values.Sum(), spent = spentKinds.Values.Sum();
            var rows = new List<Row> { Read("dpearned", earned, "DP earned"), Read("dpspent", spent, "DP spent") };
            var biggest = earnedKinds.Where(e => e.Value > 0).OrderByDescending(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal).FirstOrDefault();
            if (biggest.Key != null) rows.Add(Read("dpbiggest", biggest.Value, $"Biggest source: {KindLabel(biggest.Key)}"));
            foreach (var e in earnedKinds.Where(e => e.Value > 0).OrderByDescending(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal))
                rows.Add(Read("earned." + e.Key, e.Value, $"From {KindLabel(e.Key)}"));
            foreach (var s in spentKinds.Where(s => s.Value > 0).OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal))
                rows.Add(Read("spent." + s.Key, s.Value, $"On {KindLabel(s.Key)}"));
            return rows;
        }

        /// <summary>The ledger key the page uses for the deposit Gus holds on the sitting that is open now (not a ledger kind).</summary>
        internal const string CapsuleDepositHeld = "capsule.deposit.held";

        /// <summary>
        /// The ledger as the economy page shows it (JAK-153). A capsule deposit is DP held, not DP earned and spent: each
        /// <see cref="Ledger.CapsuleDepositBack"/> is netted against <see cref="Ledger.CapsuleDeposit"/>, so neither total grows
        /// with deposits that came back and "biggest source" is never a deposit. What is left of the deposits is split into the
        /// one Gus holds on the open sitting and the ones lost (by leaving, or cut back to the tape's deposit). Earned less spent still equals the ledger's net.
        /// </summary>
        internal static (Dictionary<string, int> earned, Dictionary<string, int> spent) EconomyKinds(Profile p)
        {
            var earned = new Dictionary<string, int>(p.DpEarned);
            var spent = new Dictionary<string, int>(p.DpSpent);
            int paid = spent.GetValueOrDefault(Ledger.CapsuleDeposit);
            int back = earned.GetValueOrDefault(Ledger.CapsuleDepositBack);
            earned.Remove(Ledger.CapsuleDepositBack);
            spent.Remove(Ledger.CapsuleDeposit);
            int net = paid - back;
            if (net < 0) earned[Ledger.CapsuleDepositBack] = -net; // more back than paid (never in play): shown, so the net still adds up
            else if (net > 0)
            {
                var run = p.Capsule?.Active;
                int holding = run != null && !run.Free ? Math.Min(net, Math.Max(0, run.Deposit)) : 0;
                if (holding > 0) spent[CapsuleDepositHeld] = holding;
                if (net - holding > 0) spent[Ledger.CapsuleDeposit] = net - holding;
            }
            return (earned, spent);
        }

        /// <summary>A ledger kind in words ("circuit" -> "circuit wins"); an unknown one as it is.</summary>
        internal static string KindLabel(string kind)
        {
            if (KindLabels.TryGetValue(kind, out var label)) return label;
            if (kind.EndsWith(".loss")) return KindLabel(kind.Substring(0, kind.Length - 5)).Replace(" wins", "") + " losses";
            if (kind.EndsWith(".prize")) return KindLabel(kind.Substring(0, kind.Length - 6)).Replace(" wins", "") + " prizes";
            return kind.Replace('.', ' ');
        }

        private static readonly Dictionary<string, string> KindLabels = new Dictionary<string, string>
        {
            [Ledger.Circuit] = "circuit wins", [Ledger.Tag] = "Tag Cup wins", [Ledger.Guest] = "guest wins", [Ledger.Cup] = "Library cup wins",
            [Ledger.Final] = "the final", [Ledger.Locals] = "Locals", [Ledger.LevelUp] = "level-ups", [Ledger.PackRefund] = "pack refunds",
            [Ledger.RecipeRefund] = "recipe refunds", [Ledger.StructureRefund] = "structure refunds", [Ledger.UsedRefund] = "used-card refunds",
            [Ledger.OrderRefund] = "order refunds", [Ledger.Sell] = "cards sold", [Ledger.PassRefund] = "pass refunds", [Ledger.Debug] = "testing",
            [Ledger.Alley] = "the Back Alley", [Ledger.AlleyRefund] = "Back Alley refunds", [Ledger.AccomplishDuel] = "accomplishments",
            [Ledger.AccomplishRepeat] = "repeat bonuses", [Ledger.AccomplishCareer] = "career lines", [Ledger.AccomplishBackfill] = "Gus's old tally",
            [Ledger.Packs] = "packs", [Ledger.SelectionPacks] = "selection packs", [Ledger.Boxes] = "boxes", [Ledger.RecipePack] = "recipe packs",
            [Ledger.RecipeOutright] = "recipes", [Ledger.MakeItYours] = "Make It Yours", [Ledger.Structure] = "structure decks",
            [Ledger.Tokens] = "Card Tokens", [Ledger.Grading] = "grading", [Ledger.Used] = "used cards", [Ledger.Order] = "orders",
            [Ledger.Mats] = "mats", [Ledger.Engrave] = "engraving", [Ledger.Brackets] = "Locals entries", [Ledger.AlleyStake] = "alley stakes",
            [Ledger.AlleyRail] = "the rail", [Ledger.AlleyShelf] = "the van's shelf", [Ledger.AlleyUsed] = "the van's used cards",
            [Ledger.AlleyBrackets] = "alley brackets", [Ledger.NoLimitsStake] = "No Limits stakes", [Ledger.NoLimitsEntry] = "No Limits entries",
            [Ledger.NoLimits] = "No Limits", [Ledger.Ladder] = "the Ladder", [Ledger.AlbumCover] = "Album covers", [Ledger.RoadFare] = "Road fares",
            [Ledger.RoadBus] = "Kit's bus",
            [Ledger.CapsuleEntry] = "capsule seats", [Ledger.CapsuleFrame] = "capsule frames", [Ledger.CapsuleRound] = "capsule round pay",
            [Ledger.CapsuleFinish] = "capsule finishes and prizes", [Ledger.CapsuleDeposit] = "capsule deposits lost or cut",
            [Ledger.CapsuleDepositBack] = "capsule deposits back", [CapsuleDepositHeld] = "the capsule deposit Gus holds",
        };

        private List<Row> ModeRows(Profile p)
        {
            var rows = new List<Row> { Read("level", p.Level, "Level"), Read("cycle", p.Cycle, "New Game+ cycles") };
            if (_state != null)
            {
                var circuits = _state.Circuits;
                int cleared = circuits.ClearedCount(p);
                rows.Add(Read("circuits", cleared, "Circuits cleared", $"{N(cleared)} of {N(circuits.All.Count)}"));
                rows.Add(Read("matches", p.MatchWins.Count, "Matches won this cycle"));
                // (A hidden cup still to be found is in neither number.)
                var listed = CampaignState.SecretsMutant("cupcount") ? Enumerable.Range(0, circuits.TagCups.Count).ToList() : circuits.ListedTagCups(p);
                int tag = listed.Count(i => circuits.IsTagCupCleared(i, p));
                rows.Add(Read("tagcups", tag, "Tag Cups cleared", $"{N(tag)} of {N(listed.Count)}"));
                // (A hidden guest still to be found is in neither number.)
                var known = _state.Guests.Listed(circuits, p);
                int guests = known.Count(g => p.HasBeaten(g.Character.Id));
                rows.Add(Read("guests", guests, "Guests beaten", $"{N(guests)} of {N(known.Count)}"));
                int cups = _state.Library.ClearedCount(p);
                rows.Add(Read("cups", cups, "Library cups cleared", $"{N(cups)} of {N(_state.Library.Cups.Count)}"));
                int rung = _state.Ladder.Climbed(p.Ladder);
                rows.Add(Read("ladder", rung, "Ladder's highest rung"));
            }
            int entries = p.Locals.Values.Sum(l => l.Entries), titles = p.Locals.Values.Sum(l => l.Titles);
            int bestPlace = p.Locals.Values.Where(l => l.Best >= 0).Select(l => l.Best).DefaultIfEmpty(-1).Min();
            rows.Add(Read("locals", entries, "Locals entries"));
            rows.Add(Read("localtitles", titles, "Locals titles"));
            rows.Add(Read("localbest", bestPlace >= 0 ? 1 : 0, "Best Locals placement", Placement(bestPlace)));
            rows.Add(Read("alley", p.AlleyDuels, "Back Alley duels"));
            rows.Add(Read("antewins", p.AnteWins, "Ante wins"));
            rows.Add(Read("antelosses", p.AnteLosses, "Ante losses"));
            rows.Add(Read("roadrank", p.Road.MaxRank, "Road rank reached"));
            rows.Add(Read("roadruns", p.Road.RunsFinished, "Road runs finished"));
            return rows;
        }

        private static string Placement(int best) => best switch { 0 => "Title", 1 => "Final", 2 => "Semi-final", 3 => "Last 8", 4 => "Last 16", _ => "-" };

        // ---- Tables ----------------------------------------------------------------------------------------------------

        /// <summary>The opponents table (portrait 40, name 300, W 80, L 80, win % 100), sortable by its header. Returns the y after it.</summary>
        private float OpponentTable(RectTransform content, Profile p, float y)
        {
            var T = UiTheme.Current;
            var vs = Opponents(p);
            if (vs.Count == 0) { Line(content, 14, y, 876, 30, EmptyOpponents, TextRole.Body, T.TextDim); return y + 40; }
            y += 6;
            void Head(float x, float w, string label, OppSort sort, TextAnchor anchor)
            {
                var box = Ui.Box(content, x, y, w, 30);
                Ui.Image(box, T.Scrim.WithAlpha(0.001f));
                var mark = _oppSort == sort ? (_oppDescending ? " ▾" : " ▴") : "";
                Line(box, 0, 0, w, 30, label + mark, TextRole.Small, _oppSort == sort ? T.Gold : T.TextSoft, anchor, strong: true);
                Ui.Clickable(box, () => SortOpponents(sort), style: HoverStyle.Tile);
            }
            Head(48, 300, "Name", OppSort.Name, TextAnchor.MiddleLeft);
            Head(356, 80, "W", OppSort.Wins, TextAnchor.MiddleRight);
            Head(444, 80, "L", OppSort.Losses, TextAnchor.MiddleRight);
            Head(532, 100, "Win %", OppSort.Rate, TextAnchor.MiddleRight);
            y += 34;
            // The column in the chosen direction; ties always by name, A to Z.
            static double Rate((string id, string name, int wins, int losses) o) => o.wins + o.losses == 0 ? 0 : (double)o.wins / (o.wins + o.losses);
            Func<(string id, string name, int wins, int losses), double> by = _oppSort switch
            {
                OppSort.Losses => o => o.losses,
                OppSort.Rate => Rate,
                _ => o => o.wins,
            };
            var list = _oppSort == OppSort.Name
                ? (_oppDescending ? vs.OrderByDescending(o => o.name, StringComparer.OrdinalIgnoreCase) : vs.OrderBy(o => o.name, StringComparer.OrdinalIgnoreCase)).ToList()
                : (_oppDescending ? vs.OrderByDescending(by) : vs.OrderBy(by)).ThenBy(o => o.name, StringComparer.OrdinalIgnoreCase).ToList();
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                var row = Ui.Box(content, 0, y, 640, 44);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB).raycastTarget = false;
                Portrait(row, 2, 2, 40, o.id, o.name);
                Line(row, 48, 0, 300, 44, o.name, TextRole.Body, T.Text, plain: true, min: TextRole.Small);
                Figure(row, 356, 0, 80, 44, "", N(o.wins), TextRole.Body, T.Text);
                Figure(row, 444, 0, 80, 44, "", N(o.losses), TextRole.Body, T.Text);
                Figure(row, 532, 0, 100, 44, "", Percent(o.wins, o.wins + o.losses), TextRole.Body, T.TextSoft);
                _opponentOrder.Add(o.id);
                y += 46;
            }
            return y;
        }

        private readonly List<string> _opponentOrder = new List<string>();

        private void SortOpponents(OppSort sort)
        {
            if (_oppSort == sort) _oppDescending = !_oppDescending;
            else { _oppSort = sort; _oppDescending = sort != OppSort.Name; }
            float at = _content != null ? _content.anchoredPosition.y : 0;
            Build();
            ScrollTo(at);
        }

        /// <summary>The decks table (name 420, duels, wins, win %, a loaner mark). Returns the y after it.</summary>
        private float DeckTable(RectTransform content, CareerStats c, float y)
        {
            var T = UiTheme.Current;
            var decks = c.Decks.Values.Where(d => d.Duels > 0).OrderByDescending(d => d.Duels).ThenBy(d => d.Name, StringComparer.Ordinal).ToList();
            if (decks.Count == 0) { Line(content, 14, y, 876, 30, EmptyDecks, TextRole.Body, T.TextDim); return y + 40; }
            // A renamed deck: the line whose name is a deck you still have adds the other names its main deck was logged under.
            var saved = new HashSet<string>(SavedDeckNames());
            y += 6;
            string[] heads = { "Deck", "Duels", "Wins", "Win %", "" };
            float[] xs = { 8, 436, 544, 652, 764 }, ws = { 420, 100, 100, 100, 132 };
            for (int h = 0; h < heads.Length; h++)
                if (heads[h].Length > 0) Line(content, xs[h], y, ws[h], 30, heads[h], TextRole.Small, T.TextSoft, h == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, strong: true);
            y += 34;
            for (int i = 0; i < decks.Count; i++)
            {
                var d = decks[i];
                var former = saved.Contains(d.Name) ? decks.Where(o => o != d && o.Hash == d.Hash && !saved.Contains(o.Name)).Select(o => o.Name).FirstOrDefault() : null;
                float h = former != null ? 54 : 36;
                var row = Ui.Box(content, 0, y, 904, h);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB).raycastTarget = false;
                Line(row, 8, former != null ? 2 : 0, 420, former != null ? 30 : h, d.Name, TextRole.Body, T.Text, plain: true, min: TextRole.Small);
                if (former != null) Line(row, 8, 30, 420, 22, $"formerly {former}", TextRole.Caption, T.TextDim, plain: true);
                Figure(row, 436, 0, 100, h, "", N(d.Duels), TextRole.Body, T.Text);
                Figure(row, 544, 0, 100, h, "", N(d.Wins), TextRole.Body, T.Text);
                Figure(row, 652, 0, 100, h, "", Percent(d.Wins, d.Duels), TextRole.Body, T.TextSoft);
                if (d.Loaner) Line(row, 764, 0, 132, h, "loaner", TextRole.Small, T.Info, TextAnchor.MiddleRight);
                y += h + 2;
            }
            return y;
        }

        /// <summary>Your saved decks' names, read once an opening (folding a group or sorting rebuilds the page, not the files).</summary>
        private IReadOnlyList<string> SavedDeckNames()
        {
            if (_savedDecks != null) return _savedDecks;
            if (_state == null) return _savedDecks = Array.Empty<string>();
            try { _savedDecks = _state.SavedDecks().Select(d => d.Name).ToList(); }
            catch (Exception) { _savedDecks = Array.Empty<string>(); }
            return _savedDecks;
        }

        private IReadOnlyList<string>? _savedDecks;

        /// <summary>Tag duels: team damage, duels and wins, a row per partner. Returns the y after it.</summary>
        private float TagGroup(RectTransform content, CareerStats c, float y)
        {
            var T = UiTheme.Current;
            if (c.Total("tagduels") == 0 && c.Partners.Count == 0) { Line(content, 14, y, 876, 30, EmptyTag, TextRole.Body, T.TextDim); return y + 40; }
            y = Rows(content, new List<Row> { Career("tagduels", "Tag duels"), Career("tagwins", "Tag wins"), Career("tagdealt", "Team damage in tag duels") }, y);
            foreach (var partner in c.Partners.OrderByDescending(x => x.Value.duels).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                var name = NameOf(partner.Key);
                Portrait(content, 0, y + 2, 36, partner.Key, name);
                Line(content, 48, y, 400, 40, $"With {name}", TextRole.Body, T.Text, plain: true, min: TextRole.Small);
                Figure(content, 452, y, 300, 40, "", $"{N(partner.Value.duels)} duels · {N(partner.Value.wins)} wins", TextRole.Body, T.TextSoft);
                y += 42;
            }
            return y;
        }

        // ---- For checks -------------------------------------------------------------------------------------------------

        /// <summary>Opens (true) or folds every group of the Career's right page.</summary>
        public void DebugOpenGroups(bool open)
        {
            OpenGroups.Clear();
            if (open) foreach (var g in Groups) OpenGroups.Add(g);
            else OpenGroups.Add("Cards played");
            if (IsOpen) Build();
        }

        /// <summary>Opens one group of the Career's right page, folds the rest and scrolls its header to the top (the economy check, JAK-153).</summary>
        public void DebugOpenOnly(string group)
        {
            OpenGroups.Clear();
            OpenGroups.Add(group);
            if (!IsOpen) return;
            Build();
            if (_content == null || !_groupHeaders.TryGetValue(group, out var header) || header == null) return;
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            header.GetWorldCorners(corners); // (1: the top left)
            float top = _content.InverseTransformPoint(corners[1]).y; // (0 at the content's top, negative below it)
            ScrollTo(-top - 12);
        }

        /// <summary>The Opponents table's ids in the order shown (after the last build).</summary>
        public IReadOnlyList<string> DebugOpponentOrder => _opponentOrder;
    }
}

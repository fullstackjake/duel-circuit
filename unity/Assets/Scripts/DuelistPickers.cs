using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// What the duelist and deck Pickers need to know (docs/dev/PICKERS-CONTROLLER-SPEC-2026-12-03.md B.4, A6 / A8 / A10):
    /// the roster, who is offered, who you've met, and each deck's title, stars and ban list. Filled by the screen that opens them.
    /// </summary>
    public sealed class DuelistPickerData
    {
        public IReadOnlyList<Personality> Roster = Array.Empty<Personality>();
        /// <summary>Whether a roster index is offered (free play: the characters open in free play).</summary>
        public Func<int, bool> Offered = _ => true;
        /// <summary>Whether you've met a character (beaten or faced, by id); false outside a campaign save.</summary>
        public Func<string, bool> Met = _ => false;
        /// <summary>A deck's title as players know it.</summary>
        public Func<string, string> DeckTitle = CampaignState.SlugTitle;
        /// <summary>A deck's strength in stars (0: unrated).</summary>
        public Func<string, int> Stars = _ => 0;
        /// <summary>The ban list a deck was built for ("" when it names none); read only for the preview.</summary>
        public Func<string, string> BanlistOf = _ => "";
        /// <summary>Whether a character, by id, may be named as a deck's owner (CampaignState.MayShow: never a hidden guest you haven't beaten).</summary>
        public Func<string, bool> Named = _ => true;
    }

    /// <summary>
    /// The two Pickers every "who plays, with which deck" screen shares: CHOOSE A DUELIST (You on top where offered, then MET and
    /// EVERYONE ELSE, A-Z) and CHOOSE THEIR DECK (THEIR DECKS, the character's own first, then ALL DECKS A-Z). Row ids are a
    /// roster index (<see cref="You"/> for you) and a deck name. Previews are built only when the cursor lands on a row.
    /// </summary>
    public static class DuelistPickers
    {
        /// <summary>The "You" row's id (roster index -1).</summary>
        public const string You = "you";

        /// <summary>A Picker id back to a roster index (-1 for you; null when it's neither).</summary>
        public static int? IndexOf(string id) => id == You ? -1 : int.TryParse(id, out var i) ? i : (int?)null;

        public static string IdOf(int index) => index < 0 ? You : index.ToString();

        /// <summary>A character's style in a word or two: the first of their traits ("attacks hard").</summary>
        public static string StyleWord(Personality p) => p.StyleSummary.Split(',')[0].Trim();

        /// <summary>CHOOSE A DUELIST: "You" first when <paramref name="offerYou"/>, then MET and EVERYONE ELSE, each A-Z.</summary>
        public static PickerSpec Duelists(string id, DuelistPickerData data, bool offerYou, int current, Func<int, IReadOnlyList<string>> decksOf)
        {
            var items = new List<PickerItem>();
            if (offerYou)
                items.Add(new PickerItem
                {
                    Id = You, Title = "You", Second = "you play", Right = "any deck", SearchWords = "me player",
                    Preview = () => "You play this seat with any deck.\nYour opponent's hand and set cards stay hidden.",
                });
            var offered = Enumerable.Range(0, data.Roster.Count).Where(data.Offered).ToList();
            foreach (var (group, met) in new[] { ("MET", true), ("EVERYONE ELSE", false) })
                foreach (var i in offered.Where(i => data.Met(data.Roster[i].Id) == met).OrderBy(i => data.Roster[i].Name, StringComparer.OrdinalIgnoreCase).ThenBy(i => i))
                {
                    var p = data.Roster[i];
                    int index = i;
                    int own = decksOf(i).Count(d => p.Decks.Contains(d));
                    items.Add(new PickerItem
                    {
                        Id = IdOf(i), Title = p.Name, Second = StyleWord(p), Group = group, SearchWords = p.Title + " " + p.Id,
                        Right = own == 1 ? "1 deck" : $"{own} decks", Tone = PickerTone.Muted,
                        Preview = () => DuelistPreview(data, data.Roster[index], decksOf(index)),
                    });
                }
            return new PickerSpec
            {
                Id = id, Title = "CHOOSE A DUELIST", CurrentId = IdOf(current), Items = items, Noun = "duelists", Empty = "No duelists to choose.",
            };
        }

        private static string DuelistPreview(DuelistPickerData data, Personality p, IReadOnlyList<string> decks)
        {
            var lines = new List<string>();
            if (p.Title.Length > 0) lines.Add(p.Title);
            lines.Add("Plays: " + p.StyleSummary + ".");
            var own = decks.Where(d => p.Decks.Contains(d)).Select(data.DeckTitle).ToList();
            lines.Add(own.Count == 0 ? "No decks of their own here." : "Their decks:\n" + string.Join("\n", own.Take(8).Select(t => "•  " + t)) + (own.Count > 8 ? $"\n  (+{own.Count - 8} more)" : ""));
            return string.Join("\n", lines);
        }

        /// <summary>
        /// CHOOSE THEIR DECK: <paramref name="choices"/> as THEIR DECKS (the character's own, in their order) then ALL DECKS (A-Z by
        /// title); for you (<paramref name="who"/> -1) one group, ALL DECKS.
        /// </summary>
        public static PickerSpec Decks(string id, DuelistPickerData data, int who, IReadOnlyList<string> choices, string current)
        {
            var T = UiTheme.Current;
            var p = who >= 0 && who < data.Roster.Count ? data.Roster[who] : null;
            // Who plays each deck (the first character with it who may be named), for the second column.
            var owner = new Dictionary<string, string>();
            foreach (var c in data.Roster.Where(c => data.Named(c.Id)))
                foreach (var d in c.Decks)
                    if (!owner.ContainsKey(d)) owner[d] = c.Name;
            var titles = choices.Distinct().ToDictionary(d => d, data.DeckTitle);
            PickerItem Row(string d, string group)
            {
                int stars = data.Stars(d);
                return new PickerItem
                {
                    Id = d, Title = titles[d], Second = owner.TryGetValue(d, out var o) ? o : "", Group = group, SearchWords = d,
                    Right = stars > 0 ? StrengthText.Stars(stars, T) : "unrated", Tone = stars > 0 ? PickerTone.Normal : PickerTone.Muted,
                    Preview = () => DeckPreview(data, d, owner.TryGetValue(d, out var who2) ? who2 : "", stars, p),
                };
            }
            var items = new List<PickerItem>();
            var theirs = p == null ? new List<string>() : choices.Where(d => p.Decks.Contains(d)).Distinct().ToList();
            items.AddRange(theirs.Select(d => Row(d, "THEIR DECKS")));
            items.AddRange(choices.Distinct().Where(d => !theirs.Contains(d)).OrderBy(d => titles[d], StringComparer.OrdinalIgnoreCase).ThenBy(d => d, StringComparer.Ordinal)
                .Select(d => Row(d, "ALL DECKS")));
            return new PickerSpec
            {
                Id = id, Title = "CHOOSE THEIR DECK", CurrentId = current, Items = items, Noun = "decks",
                Empty = p != null ? $"No decks for {p.Name}." : "No decks to choose.",
            };
        }

        private static string DeckPreview(DuelistPickerData data, string deck, string owner, int stars, Personality? who)
        {
            var T = UiTheme.Current;
            var lines = new List<string>();
            if (who != null && who.Decks.Contains(deck)) lines.Add($"{who.Name}'s own deck.");
            else if (owner.Length > 0) lines.Add($"{owner}'s deck.");
            lines.Add(stars > 0 ? "Strength " + StrengthText.Stars(stars, T) : "Strength: not rated yet.");
            var list = data.BanlistOf(deck);
            lines.Add(list.Length > 0 ? $"Built for the {list} list." : "Built for no ban list in particular.");
            return string.Join("\n", lines);
        }
    }
}

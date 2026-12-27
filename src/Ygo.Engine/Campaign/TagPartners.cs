using System;
using System.Collections.Generic;
using System.Linq;
using Ygo.Engine.AI;

namespace Ygo.Engine.Campaign
{
    /// <summary>
    /// Tag Cup partners. Anyone you've beaten can partner you with the deck you first met them with; the bond grows
    /// with every win against them: at <see cref="DeckBond"/> wins they'll bring any deck you've beaten them with, at
    /// <see cref="SharpBond"/> their signature card (CardUnlocks). Every partner plays at full strength (<see cref="Playing"/>). Kit, the shop regular, partners you from the start with one of
    /// your other campaign decks or a recipe you can borrow (a loaner), or Kit's own while there's neither. Once you've cleared
    /// Road Rank <see cref="OwnDeckRank"/> (JAK-28, docs/dev/KIT-DECK-SPEC-2026-11-30.md), Kit has built a deck of their own,
    /// <see cref="KitOwnDeck"/>: always one of Kit's choices, and Kit's fallback ahead of the Synchrons.
    /// </summary>
    public static class TagPartners
    {
        public const string ShopRegularId = "kit";
        public const int DeckBond = 3, SharpBond = 5;
        /// <summary>
        /// How well a partner played at <see cref="SharpBond"/> before every CPU seat played at full strength (JAK-186): read only
        /// under the harness's --profile-skill (<see cref="Personality.EnforceFullStrength"/> off), to measure the old game.
        /// </summary>
        public const double SharpSkill = 0.95;

        public static bool IsShopRegular(Personality p) => p.Id == ShopRegularId;

        /// <summary>Kit's own deck (decks/kit-swordsoul.ydk), built after the Borrowed Road.</summary>
        public const string KitOwnDeck = "kit-swordsoul";
        /// <summary>The scene that tells you (campaign/story.txt), on <see cref="OwnDeckEvent"/>.</summary>
        public const string OwnDeckScene = "kit-own-deck";
        /// <summary>The Road Rank whose first clear gives Kit their own deck: the last one.</summary>
        public const int OwnDeckRank = Road.Ranks - 1;
        /// <summary>What Kit says beside you holding their own deck (<see cref="Greeting"/>).</summary>
        public const string OwnDeckLine = "My own deck tonight, partner. Every card in it is mine. Let's break it in.";

        /// <summary>
        /// Whether Kit has their own deck on this save: Road Rank <see cref="OwnDeckRank"/> was cleared (RoadState.Cleared, the
        /// "roadcleared" save line) or its keepsake was given (the "keepsake:road:10" Seen key, which
        /// <see cref="CardUnlocks.GiveKeepsake"/> always writes; Seen only, as <see cref="AlbumRoad.IsOpen"/> reads it, since the
        /// partner picker asks on every draw). Both survive New Game+; a save without Road data has neither, so nothing changes for it.
        /// </summary>
        public static bool HasOwnDeck(Profile profile) =>
            profile.Road.Cleared.Contains(OwnDeckRank) || profile.Seen.Contains(Keepsakes.SeenKey(AlbumRoad.KeepsakeId(OwnDeckRank)));

        /// <summary>The story event that plays <see cref="OwnDeckScene"/> (after the Rank 10 postcard): "roadclear:10".</summary>
        public static string OwnDeckEvent => Road.ClearPrefix + OwnDeckRank;

        /// <summary>
        /// The catch-up: Kit has the deck but <see cref="OwnDeckScene"/> was never seen (a save that cleared Rank 10 before the
        /// scene existed, or quit between the postcard and the scene). The campaign screen raises <see cref="OwnDeckEvent"/> on its
        /// next Open, which plays whichever of the postcard and the scene is still unseen. The deck never waits on the scene.
        /// </summary>
        public static bool OwnDeckSceneDue(Profile profile) => HasOwnDeck(profile) && !profile.Seen.Contains(OwnDeckScene);

        /// <summary>
        /// The decks a partner can bring: the shop regular, any of <paramref name="yourDecks"/> but the one you play
        /// (their own while there's no other); anyone else their own first deck, and from <see cref="DeckBond"/> wins
        /// every deck you've beaten them with too. With <see cref="HasOwnDeck"/>, the shop regular adds <see cref="KitOwnDeck"/>
        /// after your decks, or brings it first (then the Synchrons) while there's no other.
        /// In a champion lap (<see cref="Circuits.IsChampionLap"/>; CHAMPIONS-CIRCUIT-SPEC section 2.7) anyone else brings their champion
        /// deck first (<see cref="Circuits.ChampionDeckOf"/>), and from <see cref="DeckBond"/> also the decks they played in the
        /// matches you've beaten them at this cycle, then their own first deck. In any lap, from <see cref="DeckBond"/>, every deck
        /// of theirs whose recipe is kept from an earlier cycle (<see cref="RecipeBook.KeptKey"/>).
        /// </summary>
        public static List<string> DeckChoices(Personality p, Circuits circuits, Profile profile, IEnumerable<string> yourDecks)
        {
            if (IsShopRegular(p))
            {
                var lent = yourDecks.Where(d => d != profile.Deck).ToList();
                if (!HasOwnDeck(profile)) return lent.Count > 0 ? lent : p.Decks.Take(1).ToList();
                if (lent.Count == 0) return new[] { KitOwnDeck }.Concat(p.Decks.Take(1)).Distinct().ToList();
                if (!lent.Contains(KitOwnDeck)) lent.Add(KitOwnDeck);
                return lent;
            }
            bool champion = Circuits.IsChampionLap(profile);
            var decks = new List<string>();
            var first = champion ? circuits.ChampionDeckOf(profile, p) : "";
            if (first.Length > 0) decks.Add(first);
            else if (p.Decks.Count > 0) decks.Add(p.Decks[0]);
            if (profile.WinsAgainst(p.Id) < DeckBond) return decks;
            // The decks they played in matches won this cycle (Opponent/TagOpponents: the matches themselves outside a champion lap).
            for (int c = 0; c < circuits.All.Count; c++)
                for (int m = 0; m < circuits.All[c].Matches.Count; m++)
                    if (circuits.All[c].Matches[m].Character.Id == p.Id && profile.HasWon(c, m)) decks.Add(circuits.Opponent(profile, c, m).Deck);
            for (int t = 0; t < circuits.TagCups.Count; t++)
                for (int m = 0; m < circuits.TagCups[t].Matches.Count; m++)
                {
                    if (!profile.MatchWins.ContainsKey(Circuits.TagKey(t, m))) continue;
                    var (lead, second) = circuits.TagCups[t].Matches[m];
                    if (lead.Character.Id != p.Id && second.Character.Id != p.Id) continue;
                    var played = circuits.TagOpponents(profile, t, m);
                    if (lead.Character.Id == p.Id) decks.Add(played.lead.Deck);
                    if (second.Character.Id == p.Id) decks.Add(played.partner.Deck);
                }
            if (champion && p.Decks.Count > 0) decks.Add(p.Decks[0]);
            // Their decks whose recipes are kept from an earlier cycle ("recipekept:<owner>|<deck>"), in key order.
            var kept = RecipeBook.KeptPrefix + RecipeBook.Key(p.Id, "");
            decks.AddRange(profile.Unlocks.Where(k => k.StartsWith(kept, StringComparison.Ordinal)).Select(k => k.Substring(kept.Length)).OrderBy(d => d, StringComparer.Ordinal));
            return decks.Where(d => d.Length > 0).Distinct().ToList();
        }

        /// <summary>The deck a partner brings: the one you picked for them if it's still a choice, else the first.</summary>
        public static string DeckFor(Personality p, Circuits circuits, Profile profile, IEnumerable<string> yourDecks)
        {
            var choices = DeckChoices(p, circuits, profile, yourDecks);
            return profile.PartnerDecks.TryGetValue(p.Id, out var picked) && choices.Contains(picked) ? picked : choices.FirstOrDefault() ?? "";
        }

        /// <summary>
        /// What a partner says beside you (the tag versus screen, the duel log, free play's tag setup): their "partner:" line,
        /// not their intro, which is for meeting them across the table ("My first real duel!"); their intro only when they
        /// have no partner line. Kit with her own deck says her intro (it's about her Synchrons); with a deck you lent her, a
        /// line about piloting it ("Warrior's Charge? Good list. Your deck, my hands."); with their own deck from the Road
        /// (<see cref="KitOwnDeck"/>) on a <paramref name="profile"/> that has it (<see cref="HasOwnDeck"/>), <see cref="OwnDeckLine"/>
        /// (with no profile, or before Rank 10, it's just a built-in deck); with anything else (a borrowed recipe,
        /// a built-in deck in free play), her partner line. <paramref name="deckTitle"/>: the deck's name as she'd say it
        /// (CampaignState.SpokenTitle); <paramref name="yours"/>: the deck is one of your campaign decks, lent to her.
        /// </summary>
        public static string Greeting(Personality p, string deck, string deckTitle, bool yours, Profile? profile = null)
        {
            if (IsShopRegular(p))
            {
                if (deck.Length == 0 || p.Decks.Contains(deck)) return p.Intro;
                if (deck == KitOwnDeck && profile != null && HasOwnDeck(profile)) return OwnDeckLine;
                if (yours && !Loaners.IsLoaner(deck) && deckTitle.Length > 0) return $"{deckTitle}? Good list. Your deck, my hands.";
            }
            return p.PartnerLine.Length > 0 ? p.PartnerLine : p.Intro;
        }

        /// <summary>
        /// How the partner plays: at full strength (<see cref="Personality.AtFullStrength"/>: itself when already at full skill,
        /// else a copy), whatever the bond; in a champion lap anyone but the shop regular as <see cref="Circuits.ChampionStyle"/>
        /// (a copy, always), except a guest-only partner, who has no champion deck (<see cref="Circuits.HasChampionDeck"/>) and
        /// plays as in the first lap. Under the harness's --profile-skill the old rule: the roster's skill, raised to
        /// <see cref="SharpSkill"/> at <see cref="SharpBond"/> wins (the shop regular always).
        /// </summary>
        public static Personality Playing(Personality p, Profile profile)
        {
            if (!IsShopRegular(p) && Circuits.IsChampionLap(profile) && Circuits.HasChampionDeck(p)) return Circuits.ChampionStyle(p);
            if (Personality.EnforceFullStrength) return p.AtFullStrength();
            if ((!IsShopRegular(p) && profile.WinsAgainst(p.Id) < SharpBond) || p.Skill >= SharpSkill) return p;
            var sharp = p.Copy();
            sharp.Skill = SharpSkill;
            return sharp;
        }

        /// <summary>The bond in a few words: what it gives now, and what the next win brings (a champion lap's own words: spec 2.7).</summary>
        public static string Bond(Personality p, Profile profile)
        {
            if (IsShopRegular(p))
                return HasOwnDeck(profile) ? "plays at full strength: their own deck, one of your other decks, or a recipe"
                    : "plays at full strength: one of your other decks, or any recipe you've unlocked";
            int wins = profile.WinsAgainst(p.Id);
            // The card unlocks at each bond (CardUnlocks): bond 3, one trade; bond 5, their signature.
            var gift = p.Signature.Length > 0 ? $"bond {SharpBond}: their {p.Signature}" : "";
            var cards = wins >= SharpBond ? "" : wins >= DeckBond ? (gift.Length > 0 ? " · " + gift : "")
                : $" · bond {DeckBond}: one trade" + (gift.Length > 0 ? " · " + gift : "");
            if (Circuits.IsChampionLap(profile) && Circuits.HasChampionDeck(p))
            {
                const string champion = "champion's deck, full strength";
                if (wins >= SharpBond) return $"beaten {wins}x · {champion} · bond: any deck you've beaten them with";
                if (wins >= DeckBond) return $"beaten {wins}x · {champion} · bond: any deck you've beaten them with{cards}";
                return $"beaten {wins}x · {champion} · {DeckBond - wins} more win{(DeckBond - wins == 1 ? "" : "s")}: pick their deck{cards}";
            }
            if (wins >= DeckBond) return $"beaten {wins}x · bond: any deck you've beaten them with{cards}";
            return $"beaten {wins}x · {DeckBond - wins} more win{(DeckBond - wins == 1 ? "" : "s")}: pick their deck{cards}";
        }
    }
}

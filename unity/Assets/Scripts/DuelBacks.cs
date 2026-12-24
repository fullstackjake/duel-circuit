using UnityEngine;
using Ygo.Engine;

namespace YgoCampaign.Game
{
    /// <summary>Card backs follow the deck a card came from, even after a tag swap or a change of control.</summary>
    internal static class DuelBacks
    {
        // Indexed like DuelRecipe.Create: the two initial decks, then the two waiting decks.
        private static readonly string?[] Characters = new string?[4];
        private static readonly int[] Active = { 0, 1 };
        private static int _humanDeck = -1;
        private static bool _tag;

        public static void Begin(int humanSeat, int firstPlayer, string lead0, string lead1,
            string? partner0 = null, string? partner1 = null)
        {
            Clear();
            _tag = partner0 != null && partner1 != null;
            _firstPlayer = firstPlayer;
            // TagDuel.Recipe puts the non-starting team's partner in play until its first turn.
            for (int team = 0; team < 2; team++)
            {
                int lead = _tag && firstPlayer != team ? team + 2 : team;
                if (humanSeat == team) _humanDeck = lead;
                else Characters[lead] = team == 0 ? lead0 : lead1;
                if (_tag) Characters[lead ^ 2] = team == 0 ? partner0 : partner1;
            }
        }

        public static bool PartnerActive(int team) => _tag && ((Active[team] >= 2) != (team != _firstPlayer));
        private static int _firstPlayer;

        public static void Swap(int team)
        {
            if (_tag && (uint)team < 2) Active[team] ^= 2;
        }

        public static void Clear()
        {
            System.Array.Clear(Characters, 0, Characters.Length);
            Active[0] = 0;
            Active[1] = 1;
            _humanDeck = -1;
            _tag = false;
        }

        // Deck piles have no stamp. Unstamped cards (tokens, lessons) also follow the active duelist.
        private static int Deck(int owner, uint cover)
        {
            if ((uint)owner >= 2) return -1; // generic back, e.g. in the shop
            int deck = (int)((cover >> 16) & 0xff);
            if ((cover & 0xff000000u) == CopyLooks.Tag && (cover & 0xffff) != 0 && deck < (_tag ? 4 : 2))
                return deck;
            return Active[owner];
        }

        public static Texture2D? Picture(int owner, uint cover)
        {
            int deck = Deck(owner, cover);
            return deck < 0 ? null : CharacterBacks.Get(Characters[deck]);
        }

        public static bool IsHuman(int owner, uint cover) => _humanDeck >= 0 && Deck(owner, cover) == _humanDeck;
    }
}

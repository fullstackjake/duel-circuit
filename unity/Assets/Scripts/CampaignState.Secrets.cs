using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>The duel secrets in the game (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.5). Stubs: nothing is bound, shown or found yet.</summary>
    public sealed partial class CampaignState
    {
        /// <summary>For checks (`-secretsmutant &lt;name&gt;`): one secrets rule switched off; "" in play.</summary>
        public static string DebugSecretsMutant = "";

        /// <summary>How many secrets this save has found; 0 with no save.</summary>
        public int SecretsFoundCount => 0;

        /// <summary>Gives the Career its <see cref="Accomplishments.Facts"/> and the shop's voice its SecretFound (once Unlocks exists).</summary>
        private void BindSecrets()
        {
        }

        /// <summary>One card for a result's finds; null when there are none.</summary>
        public UnlockCard? SecretCard(CareerResult result) => null;

        /// <summary>What a secret gave, in a word ("Keepsake", "Poster", "Title", "Card Token", "Scene": the first that fits).</summary>
        public static string SecretRewardWord(AccDef d) => "";

        /// <summary>F12: finds a secret, its card and scenes queued, and saves; null when nothing was found.</summary>
        public CareerResult? DebugFindSecret(string id) => null;

        /// <summary>F12: drops the secret's record only (its rewards stay).</summary>
        public void DebugForgetSecret(string id)
        {
        }
    }
}

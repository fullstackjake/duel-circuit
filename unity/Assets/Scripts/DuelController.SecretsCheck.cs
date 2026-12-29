using System.Collections;

namespace YgoCampaign.Game
{
    /// <summary>
    /// `-secretscheck &lt;folder&gt;` (absolute; with -mods &lt;empty folder&gt;; docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.6): the duel secrets in
    /// the game. `-secretsmutant &lt;name&gt;` switches one rule off, so its row must fail. Stub: no rows yet, and it doesn't quit the app.
    /// </summary>
    public sealed partial class DuelController
    {
        private IEnumerator SecretsCheck(string folder, string mutant)
        {
            yield return null;
        }
    }
}

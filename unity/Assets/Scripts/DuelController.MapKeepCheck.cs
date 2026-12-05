using System;
using System.Collections;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    public partial class DuelController
    {
        /// <summary>JAK-85: the circuit map stays on the circuit you were looking at; it follows the climb and a new profile.</summary>
        private IEnumerator MapKeepCampaignCheck(Action<string, bool> report)
        {
            void Report(string what, bool ok) => report("JAK-85 " + what, ok);
            _campaignScreen.Close();
            _scenes.Close();
            _campaign.Start(CampaignState.Starters[1]);
            var profile = _campaign.Profile!;
            var circuits = _campaign.Circuits;
            void Clear(int circuit)
            {
                for (int m = 0; m < circuits.All[circuit].Matches.Count; m++) profile.MatchWins[Profile.MatchKey(circuit, m)] = 1;
            }
            _campaignScreen.Open();
            yield return null;
            Report($"a fresh profile opens the map on the current circuit ({_campaignScreen.Selected} of {circuits.Current(profile)})",
                _campaignScreen.Selected == circuits.Current(profile) && circuits.Current(profile) == 0);
            Clear(0);
            _campaignScreen.Open();
            yield return null;
            Report($"clearing a circuit moves the map to the new current one ({_campaignScreen.Selected} of {circuits.Current(profile)})",
                circuits.Current(profile) == 1 && _campaignScreen.Selected == 1);
            _campaignScreen.DebugShowCircuit(0); // the cleared circuit picked, as a map click does
            _campaignScreen.Close();
            _campaignScreen.Open();
            yield return null;
            Report($"after Close and Open the map stays on the cleared circuit you picked ({_campaignScreen.Selected}, not the current {circuits.Current(profile)})",
                circuits.IsUnlocked(1, profile) && _campaignScreen.Selected == 0 && circuits.Current(profile) == 1);
            Clear(1);
            _campaignScreen.Open();
            yield return null;
            Report($"clearing the current circuit moves the picked map to the new current one ({_campaignScreen.Selected} of {circuits.Current(profile)})",
                circuits.Current(profile) == 2 && _campaignScreen.Selected == 2);
            _campaignScreen.Close();
        }
    }
}

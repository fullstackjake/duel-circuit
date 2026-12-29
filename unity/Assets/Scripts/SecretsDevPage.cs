using System;
using System.Collections.Generic;
using UnityEngine;

namespace YgoCampaign.Game
{
    /// <summary>The developer panel's Secrets page (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.6; developer mode only). Stub: it never opens.</summary>
    public sealed class SecretsDevPage : MonoBehaviour
    {
        public bool IsOpen => false;

        public void Open(CampaignState state)
        {
        }

        public void Close()
        {
        }

        /// <summary>For checks: the rows as drawn.</summary>
        public IReadOnlyList<(string id, bool found)> DebugRows => Array.Empty<(string id, bool found)>();
    }
}

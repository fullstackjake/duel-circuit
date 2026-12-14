using System.Linq;
using UnityEngine;
using Ygo.Engine;
using Ygo.Engine.Campaign;
using Ygo.Engine.Data;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The capsule's pack replay (docs/dev/CAPSULE-BUILD-SPEC-2026-12-05.md 4.3, stage U1): display only. It draws the pulls of
    /// <see cref="CapsuleRun.Packs"/>, as stored at payment, with the existing card view, one pack a press ("Open all" allowed),
    /// each reveal saved (<see cref="CapsulePlay.RevealPack"/>) so a reload resumes at the same pack with the same cards. It never
    /// opens a pack through the shop or the profile, and shows no value, sell price, "new" mark or pull-rate fanfare: the pile
    /// is the capsule's, never your binder's.
    /// </summary>
    public sealed partial class CampaignScreen
    {
        /// <summary>The card size on the pack replay: nine across.</summary>
        private static readonly Vector2 CapCard = new Vector2(176, 257);

        private void DrawCapPacks(CapsuleRun a)
        {
            CapsulePanel = "packs";
            var T = UiTheme.Current;
            CapRunLine(a);
            int total = a.Packs.Count, opened = Mathf.Clamp(a.Opened, 0, total);
            CapText(_capBody, 40, 130, 1300, 46, opened == 0 ? "THE TAPE IS CUT" : $"PACK {opened} OF {total} · {a.Packs[opened - 1].Set}",
                TextRole.Heading, T.LibraryGold, strong: true);
            CapText(_capBody, 40, 178, 1840, 30, "The packs come out in the order they went in. Everything here goes back in the box at the end.",
                TextRole.Small, T.TextSoft);
            if (opened > 0)
            {
                var pack = a.Packs[opened - 1];
                var layer = Ui.Box(_capBody, 0, 230, 1920, 400);
                int n = pack.Pulls.Count;
                float step = CapCard.x + 14, left = -(n - 1) * step / 2f;
                for (int i = 0; i < n; i++)
                {
                    var pull = pack.Pulls[i];
                    var info = _cards.Get(pull.Code);
                    var shown = new FieldCard
                    {
                        Code = pull.Code, Type = info?.Type ?? 0, Level = info?.Level ?? 0, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0, Position = 0x1,
                    };
                    // (Not offField: an off-field card wears your own best copy's foil; a pack's cards are the box's, so they show plain.)
                    CardView.Create(layer, new Vector2(left + i * step, 30), CapCard, shown, info, 0, true, null);
                    // The rarity as printed in the pack: a plain word, nothing more.
                    CapText(layer, 960 + left + i * step - CapCard.x / 2, 340, CapCard.x, 30, Rarities.Name(pull.Rarity), TextRole.Caption, T.TextMuted, TextAnchor.MiddleCenter);
                    CapsuleRows.Add($"pull {opened - 1}.{i} | {pull.Code} | {pull.Rarity}");
                }
            }
            else
            {
                var box = CapData.Box(a.Box);
                CapText(_capBody, 40, 300, 1840, 60, GusSays(CapLine("r3", a.Box, fallback: "Tape's off. Open it slow.")), TextRole.Subhead, T.Text, TextAnchor.MiddleCenter);
                CapText(_capBody, 40, 380, 1840, 40, box != null ? $"{total} packs: {MixWords(box)}" : $"{total} packs", TextRole.Body, T.TextSoft, TextAnchor.MiddleCenter);
            }
            bool more = opened < total;
            if (more) CapButton(_capBody, 40, 690, 560, 80, opened == 0 ? "Open the first pack" : "Open the next pack", "openone", RevealOne, primary: true, role: TextRole.Heading);
            else CapButton(_capBody, 40, 690, 560, 80, "To the build", "tobuild", ToBuildClicked, primary: true, role: TextRole.Heading);
            if (more) CapButton(_capBody, 620, 690, 360, 80, "Open all", "openall", RevealAll, role: TextRole.Heading);
            CapLeaveButton(_capBody, 40, 800);
            CapsuleRows.Add($"packs | opened {opened} of {total}");
            _capStatus.text = opened == 0 ? GusSays(CapLine("r2", a.Box, fallback: "Twelve packs, one shot.")) : "";
        }

        /// <summary>
        /// One pack revealed and saved. The engine moves the sitting to the build at the last pack; its cards stay on show here
        /// (<see cref="_capLastPack"/>) until "To the build".
        /// </summary>
        private void RevealOne()
        {
            var s = CapProfile.Capsule;
            if (s.Active is not CapsuleRun a || a.Phase != CapsulePhase.Open) { DrawCapsule(); return; }
            CapsulePlay.RevealPack(s);
            if (a.Phase == CapsulePhase.Build) _capLastPack = a.Counter;
            _state.Save();
            DrawCapsule();
        }

        /// <summary>"To the build", under the last pack: the build step (the sitting is already there).</summary>
        private void ToBuildClicked()
        {
            _capLastPack = null;
            DrawCapsule();
        }

        /// <summary>"Open all": every pack left revealed, each saved as it goes; the build shows next.</summary>
        private void RevealAll()
        {
            var s = CapProfile.Capsule;
            int guard = 0;
            while (s.Active is CapsuleRun a && a.Phase == CapsulePhase.Open && guard++ < 64)
            {
                CapsulePlay.RevealPack(s);
                if (a.Phase == CapsulePhase.Build) _capLastPack = a.Counter; // (the last pack's cards on show, then "To the build")
                _state.Save();
            }
            DrawCapsule();
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The final blow (JAK-23, docs/dev/FINAL-BLOW-SPEC-2026-12-25.md): per-seat defeat state, the DEFEATED tag, the colour
    /// drain, the hurt face kept, the sound hook and the checks' debug members. The moving glass (shock, reveal, chips) is
    /// <see cref="PlateShatter"/>'s; this file drives it.
    /// </summary>
    public sealed partial class BoardView
    {
        /// <summary>A lethal hit has landed on <c>seat</c>'s plate (contact). Raised once per seat per playthrough, in every look,
        /// never for a still state reached without a hit (a cost, a jump, fast-forward).</summary>
        public event Action<int>? FinalBlowLanded;

        private readonly DefeatPhase[] _defeatPhase = { DefeatPhase.None, DefeatPhase.None };
        private readonly DefeatLook[] _defeatLook = { DefeatLook.Bold, DefeatLook.Bold };
        /// <summary>Contact (unscaled seconds), -1 before it or for a still state reached without a hit.</summary>
        private readonly float[] _defeatContactAt = { -1, -1 };
        private readonly float[] _defeatScale = { 1, 1 };
        /// <summary>The frame a still state was entered without a contact (a render with a roll time of 0), -1 none.</summary>
        private readonly int[] _defeatStillFrame = { -1, -1 };
        /// <summary>Reduced motion: when DEFEATED shows (the lethal number's end); -1 shown or none.</summary>
        private readonly float[] _defeatTagAt = { -1, -1 };
        /// <summary>The drain's level now (1 colour .. 0 grey).</summary>
        private readonly float[] _defeatDrain = { 1, 1 };
        /// <summary>Gentle: the lethal hit's jolt doesn't move the plate (its red flash stays).</summary>
        private readonly bool[] _defeatNoJolt = new bool[2];
        /// <summary>From SetPlayers to the new duel's first SetLifePoints: the old duel's LP target (0) must not put the new
        /// duel's plate back into the still state (a refit or ApplyPanelFloor redraws LP before the first Render).</summary>
        private readonly bool[] _defeatAwaitLp = new bool[2];
        /// <summary>Whether the shatter's transient layers are still stepping.</summary>
        private readonly bool[] _shatterRunning = new bool[2];
        private static readonly int[] DefeatContacts = new int[2];

        private readonly PlateShatter?[] _shatter = new PlateShatter?[2];
        private readonly GameObject?[] _defeatTag = new GameObject?[2], _defeatSeam = new GameObject?[2];
        private readonly CanvasGroup?[] _defeatTagFade = new CanvasGroup?[2], _defeatSeamFade = new CanvasGroup?[2];
        private readonly Text?[] _defeatWord = new Text?[2];
        private readonly CanvasGroup?[] _flareTopFade = new CanvasGroup?[2], _flareFootFade = new CanvasGroup?[2];
        /// <summary>The graphics the drain greys, per plate: the portrait container's, both frame layers' (and their fallbacks),
        /// the partner badge's.</summary>
        private readonly List<UiSaturationLevel>[] _greyPortrait = { new List<UiSaturationLevel>(), new List<UiSaturationLevel>() };
        private readonly List<UiSaturationLevel>[] _greyFrames = { new List<UiSaturationLevel>(), new List<UiSaturationLevel>() };
        private readonly List<UiSaturationLevel>[] _greyPartner = { new List<UiSaturationLevel>(), new List<UiSaturationLevel>() };
        /// <summary>The defeated face (the hurt art, else the normal face), resolved in SetPortrait so nothing loads at contact.</summary>
        private readonly Texture?[] _defeatFace = new Texture?[2];

        /// <summary>The DEFEATED tag's back (fracture.js deadLabel), top-left plate units.</summary>
        internal static readonly Vector2[] DefeatTagBack = { L(188, 284), L(354, 284), L(340, 316), L(174, 316) };
        private const float DefeatWordX = 273, DefeatWordBaseline = 309;
        private static readonly float[] DefeatSeamPath = { 73, 334, 155, 334, 168, 329, 183, 337, 191, 328, 201, 333, 257, 333, 266, 331, 330, 331 };

        /// <summary>Still or Shattering: the chip stays hidden, the active marks off, the face held.</summary>
        private bool DefeatShown(int p) => _defeatPhase[p] is DefeatPhase.Still or DefeatPhase.Shattering;

        public DefeatPhase DefeatPhaseOf(int seat) => seat is 0 or 1 ? _defeatPhase[seat] : DefeatPhase.None;

        /// <summary>The look for a lethal hit now, with the checks' mutants (`fbcalm`: Reduced plays Bold; `fbgentlebold`: Gentle plays Bold).</summary>
        private static DefeatLook DefeatLookNow()
        {
            var look = FinalBlowTiming.LookNow();
            if (look == DefeatLook.Reduced && DebugStage1Mutant == "fbcalm") return DefeatLook.Bold;
            if (look == DefeatLook.Gentle && DebugStage1Mutant == "fbgentlebold") return DefeatLook.Bold;
            return look;
        }

        // ---- The trigger ------------------------------------------------------------------------------------------------

        /// <summary>BoardFx, at Play time: a lethal hit for <paramref name="seat"/> is scheduled; hold the still state off.
        /// Under Gentle the plate's jolt doesn't move it (HitGlow's flash stays). Ignored unless None (or a still state entered
        /// this same frame by a render with a roll time of 0, which waits for the contact again).</summary>
        public void ArmFinalBlow(int seat)
        {
            if (seat is not (0 or 1) || _plateRoot[seat] == null || DebugStage1Mutant == "fbnopending") return;
            var phase = _defeatPhase[seat];
            bool freshStill = phase == DefeatPhase.Still && _defeatStillFrame[seat] == Time.frameCount && _defeatContactAt[seat] < 0;
            if (phase != DefeatPhase.None && !freshStill) return;
            _defeatPhase[seat] = DefeatPhase.Pending;
            if (freshStill) { _shatterRunning[seat] = false; _shatter[seat]?.Hide(); }
            if (DefeatLookNow() == DefeatLook.Gentle)
            {
                _defeatNoJolt[seat] = true;
                _plateRoot[seat].anchoredPosition = _plateHome[seat];
            }
            ApplyDefeatLook(seat);
        }

        /// <summary>BoardFx, at contact (right after StartHit for the same hit): start the look for <paramref name="seat"/>.</summary>
        public void FinalBlowContact(int seat, float tempo)
        {
            if (seat is not (0 or 1) || _plateRoot[seat] == null) return;
            var phase = _defeatPhase[seat];
            bool freshStill = phase == DefeatPhase.Still && _defeatStillFrame[seat] == Time.frameCount && _defeatContactAt[seat] < 0;
            if (phase is DefeatPhase.Shattering || (phase == DefeatPhase.Still && !freshStill)) return;
            float now = Time.unscaledTime;
            var look = DefeatLookNow();
            _defeatLook[seat] = look;
            _defeatScale[seat] = FinalBlowTiming.Scale(tempo);
            _defeatContactAt[seat] = now;
            _defeatStillFrame[seat] = -1;
            MarkLethalHit(seat);
            if (look == DefeatLook.Reduced)
            {
                // Everything at once: LP shown 0, the bar empty, the glass whole, the plate grey. DEFEATED waits for the number's end.
                if (_lpTarget[seat] <= 0)
                {
                    _lpShown[seat] = _lpTarget[seat];
                    _lpTrail[seat] = _lpTarget[seat];
                }
                _defeatPhase[seat] = DefeatPhase.Still;
                _defeatTagAt[seat] = now + HitEnd * Mathf.Max(0.05f, tempo);
                _shatterRunning[seat] = false;
                _shatter[seat]?.ShowStill();
                DrawLifePoints(seat);
            }
            else
            {
                _defeatPhase[seat] = DefeatPhase.Shattering;
                _defeatTagAt[seat] = -1;
                if (_shatter[seat] is PlateShatter s)
                {
                    s.Begin(look, _defeatScale[seat], now);
                    _shatterRunning[seat] = true;
                }
            }
            HideChip(seat);
            ApplyDefeatLook(seat);
            DefeatContacts[seat]++;
            // Raised inside a tween callback (Fx.Tick): a throwing listener must not stop the board's tweens.
            try { FinalBlowLanded?.Invoke(seat); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>The newest LpHit of <paramref name="p"/> (the lethal one, just started) fades instead of landing in the chip.</summary>
        private void MarkLethalHit(int p)
        {
            // Only a hit started on this frame (StartHit runs in the same callback, just before): if StartHit threw, there is
            // none, and an older number of this plate lands as usual.
            for (int i = _hits.Count - 1; i >= 0; i--)
                if (_hits[i].Player == p && _hits[i].Start == Time.unscaledTime)
                {
                    var hit = _hits[i];
                    hit.Lethal = true;
                    if (hit.Fade == null && hit.Rt != null)
                    {
                        hit.Fade = hit.Rt.gameObject.AddComponent<CanvasGroup>();
                        hit.Fade.blocksRaycasts = false;
                        hit.Fade.interactable = false;
                    }
                    return;
                }
        }

        // ---- State changes ----------------------------------------------------------------------------------------------

        /// <summary>DrawPanel: the still state from the LP shown (a cost, an LP set to 0, a jump, fast-forward), or off when LP is up.</summary>
        private void DefeatFromLp(int p)
        {
            var phase = _defeatPhase[p];
            if (_defeatAwaitLp[p]) return;
            if (_lpTarget[p] > 0)
            {
                // A deferred render (the target hasn't dropped yet) keeps a pending or running shatter; a still one goes, unless
                // the held redraw (a card pressed: drawn on release) brings this plate's LP to 0 (a transient that ended under it).
                bool heldToZero = _renderPending != null && _renderPending.Players[p].LifePoints <= 0;
                // `fbnolpreset`: a check's mutant: LP back above 0 does not reset the defeat (here and in SetLifePoints).
                if (phase == DefeatPhase.Still && !heldToZero && DebugStage1Mutant != "fbnolpreset") ResetDefeat(p);
                return;
            }
            if (phase != DefeatPhase.None || _lpShown[p] > 0.5f) return;
            _defeatContactAt[p] = -1;
            _defeatStillFrame[p] = Time.frameCount;
            _defeatTagAt[p] = -1;
            _defeatLook[p] = DefeatLookNow();
            EnterStill(p);
        }

        /// <summary>The still state: the whole glass, grey plate, DEFEATED (unless Reduced motion's tag still waits), the chip hidden.</summary>
        private void EnterStill(int p)
        {
            _defeatPhase[p] = DefeatPhase.Still;
            _shatterRunning[p] = false;
            _shatter[p]?.ShowStill();
            HideChip(p);
            ApplyDefeatLook(p);
        }

        /// <summary>DropHitsInFlight (Fx.Clear: a jump): a pending or running shatter stops on this frame; the LP shown decides again.</summary>
        private void SettleDefeat()
        {
            if (DebugStage1Mutant == "fbnosettle") return; // a check's mutant: a jump leaves a pending or running shatter as it is
            for (int p = 0; p < 2; p++)
            {
                if (_plateRoot[p] == null || _defeatPhase[p] is not (DefeatPhase.Pending or DefeatPhase.Shattering)) continue;
                ResetDefeat(p);
                DrawLifePoints(p);
            }
        }

        /// <summary>Everything off: a new duel, a rematch, a replay's start or jump, LP back above 0.</summary>
        private void ResetDefeat(int p)
        {
            if (p is not (0 or 1) || _plateRoot[p] == null) return;
            bool wasShown = _defeatPhase[p] != DefeatPhase.None;
            _defeatPhase[p] = DefeatPhase.None;
            _defeatContactAt[p] = -1;
            _defeatStillFrame[p] = -1;
            _defeatTagAt[p] = -1;
            _defeatNoJolt[p] = false;
            HideDefeat(p);
            for (int i = 0; i < _hits.Count; i++) if (_hits[i].Player == p) _hits[i].Lethal = false;
            // The normal face again (a reaction or the mood puts their face of the moment back from here).
            if (wasShown && _portraitBase[p] is RawImage face && face != null) face.texture = Portraits.Get(_portraitId[p]);
        }

        /// <summary>The shatter, tag and seam off and the colour back (the phase is the caller's).</summary>
        private void HideDefeat(int p)
        {
            _shatterRunning[p] = false;
            _shatter[p]?.Hide();
            ApplyDefeatLook(p);
        }

        private void HideChip(int p)
        {
            if (_chipFade[p] != null) _chipFade[p].alpha = 0;
            _chipPending[p] = null;
        }

        // ---- The look -----------------------------------------------------------------------------------------------------

        /// <summary>Applies the plate's defeat look for its phase now: drain levels, tag, seam, flares, glass and face.</summary>
        private void ApplyDefeatLook(int p)
        {
            if (p is not (0 or 1) || _plateRoot[p] == null) return;
            switch (_defeatPhase[p])
            {
                case DefeatPhase.Shattering:
                    StepDefeat(p, Time.unscaledTime);
                    break;
                case DefeatPhase.Still:
                    SetDrain(p, 0);
                    bool waiting = _defeatTagAt[p] >= 0 && Time.unscaledTime < _defeatTagAt[p];
                    SetTag(p, waiting ? 0 : 1);
                    SetFlares(p, 0);
                    HoldDefeatFace(p);
                    break;
                default:
                    SetDrain(p, 1);
                    SetTag(p, 0);
                    SetFlares(p, 1);
                    break;
            }
        }

        /// <summary>The transient at <paramref name="now"/>: the drain, the tag's fade, the flares, the shatter's layers; Still at its end.</summary>
        private void StepDefeat(int p, float now)
        {
            float ds = (now - _defeatContactAt[p]) / Mathf.Max(0.0001f, _defeatScale[p]);
            if (ds >= FinalBlowTiming.End)
            {
                EnterStill(p);
                return;
            }
            if (_shatterRunning[p] && _shatter[p] is PlateShatter s && !s.Step(now))
            {
                _shatterRunning[p] = false;
                s.ShowStill();
            }
            float k = 1 - FinalBlowTiming.Ramp(FinalBlowTiming.GreyStart, FinalBlowTiming.GreyEnd, ds);
            SetDrain(p, k);
            SetTag(p, DebugStage1Mutant == "fbnotag" ? 0 : FinalBlowTiming.Ramp(FinalBlowTiming.TagStart, FinalBlowTiming.TagEnd, ds));
            SetFlares(p, k);
            HoldDefeatFace(p);
        }

        /// <summary>The drain's level on every graphic it greys: the portrait to 0.55 bright, the frames and the partner to 0.73.</summary>
        private void SetDrain(int p, float k)
        {
            _defeatDrain[p] = k;
            // `colourdefeat` (the old dark tint, no saturation) and a missing shader: the portrait is only tinted.
            bool tintOnly = DebugStage1Mutant == "colourdefeat" || UiSaturation.Driven == null;
            float s = tintOnly ? 1 : k;
            float portraitB = tintOnly ? 1 : Mathf.Lerp(FinalBlowTiming.PortraitBrightness, 1, k);
            float frameB = tintOnly ? 1 : Mathf.Lerp(FinalBlowTiming.FrameBrightness, 1, k);
            var portrait = _greyPortrait[p];
            for (int i = 0; i < portrait.Count; i++) if (portrait[i] != null) portrait[i].Set(s, portraitB);
            var frames = _greyFrames[p];
            for (int i = 0; i < frames.Count; i++) if (frames[i] != null) frames[i].Set(s, frameB);
            bool partnerKeeps = DebugStage1Mutant == "fbpartner";
            var partner = _greyPartner[p];
            for (int i = 0; i < partner.Count; i++) if (partner[i] != null) partner[i].Set(partnerKeeps ? 1 : s, partnerKeeps ? 1 : frameB);
            if (_portraitBase[p] is RawImage face && face != null)
                face.color = tintOnly ? Color.Lerp(new Color(0.42f, 0.42f, 0.46f, 1), Color.white, k) : Color.white;
        }

        /// <summary>DEFEATED and the seam under it at <paramref name="alpha"/> (inactive at 0, so the dump and the word list skip them).</summary>
        private void SetTag(int p, float alpha)
        {
            if (DebugStage1Mutant == "fbnotag") alpha = 0;
            bool on = alpha > 0.001f;
            if (_defeatTag[p] is GameObject tag)
            {
                if (tag.activeSelf != on) tag.SetActive(on);
                if (_defeatTagFade[p] is CanvasGroup g && g.alpha != alpha) g.alpha = alpha;
            }
            if (_defeatSeam[p] is GameObject seam)
            {
                if (seam.activeSelf != on) seam.SetActive(on);
                if (_defeatSeamFade[p] is CanvasGroup g && g.alpha != alpha) g.alpha = alpha;
            }
        }

        /// <summary>The corner flares fade with the colour; off on a still defeated plate.</summary>
        private void SetFlares(int p, float k)
        {
            bool on = k > 0.001f;
            if (_flareTop[p] != null && _flareTop[p].gameObject.activeSelf != on) _flareTop[p].gameObject.SetActive(on);
            if (_flareFoot[p] != null && _flareFoot[p].gameObject.activeSelf != on) _flareFoot[p].gameObject.SetActive(on);
            if (_flareTopFade[p] is CanvasGroup a && a.alpha != k) a.alpha = k;
            if (_flareFootFade[p] is CanvasGroup b && b.alpha != k) b.alpha = k;
        }

        /// <summary>The defeated face at its home place and size (no shake, no lean) until reset.</summary>
        private void HoldDefeatFace(int p)
        {
            if (_portraitBase[p] is not RawImage face || face == null) return;
            var tex = DefeatFace(p);
            if (tex != null && face.texture != tex) face.texture = tex;
            face.rectTransform.anchoredPosition = FaceTopFor(p);
            float flip = p == 1 && DebugStage1Mutant != "nomirror" ? -1 : 1;
            face.rectTransform.localScale = new Vector3(flip, 1, 1);
        }

        /// <summary>The hurt art when the character has it, else their normal face (null without a character portrait).</summary>
        private Texture? DefeatFace(int p) => _portraitBase[p] != null ? _defeatFace[p] : null;

        /// <summary>SetPortrait: the defeated face looked up now (Portraits.Get loads from disk on first use), so contact loads nothing.</summary>
        private void PreloadDefeatFace(int p, string id)
        {
            _defeatFace[p] = string.IsNullOrEmpty(id) || id == "you" ? null : Portraits.Get(id + "_hurt") ?? Portraits.Get(id);
        }

        /// <summary>
        /// The driven saturation on every graphic under <paramref name="root"/> (from child <paramref name="fromChild"/> on: older
        /// children may be waiting to be destroyed), added to <paramref name="list"/>. `fbposter`: a check's mutant greys only the
        /// character's portrait, as before JAK-23.
        /// </summary>
        private static void AddDrain(Transform root, int fromChild, List<UiSaturationLevel> list, Graphic? only = null)
        {
            var driven = UiSaturation.Driven;
            if (driven == null) return;
            for (int c = fromChild; c < root.childCount; c++)
                foreach (var g in root.GetChild(c).GetComponentsInChildren<Graphic>(true))
                    if (only == null || g == only) AddDrain(g, list, driven);
        }

        private static void AddDrain(Graphic g, List<UiSaturationLevel> list, Material? driven = null)
        {
            driven ??= UiSaturation.Driven;
            if (driven == null || g == null) return;
            g.material = driven;
            // (TryGetComponent, not `GetComponent ?? AddComponent`: the editor's missing component is a fake null that `??` keeps.)
            if (!g.TryGetComponent(out UiSaturationLevel level)) level = g.gameObject.AddComponent<UiSaturationLevel>();
            if (!list.Contains(level)) list.Add(level);
        }

        // ---- Building (BuildPanels) -------------------------------------------------------------------------------------

        private static PlateShatter.Colours ShatterColours(FramePalette pal) => new PlateShatter.Colours(pal.Hot, pal.Light, pal.Lens, pal.Deep, pal.Edge);

        /// <summary>GlassChipsBack, the plate's first child (behind FrameRear).</summary>
        private void BuildDefeatBack(int p, RectTransform plate)
        {
            var shatter = _shatter[p] = new PlateShatter(p, ShatterColours(Palettes[p]));
            shatter.BuildBack(plate);
        }

        /// <summary>Glass (its Fallback: the old crack strokes) and ShatterClip, right after LowGlow; the frames' drain.</summary>
        private void BuildDefeatFront(int p, RectTransform plate, FramePalette pal)
        {
            var shatter = _shatter[p] ??= new PlateShatter(p, ShatterColours(pal));
            var list = _greyFrames[p];
            shatter.BuildFront(plate, DuelFrames.Glass, root =>
            {
                // The crack JAK-163 drew at 0 LP (plate.js's jagged line): shown only when broken-glass.png is missing.
                var path = new[] { L(269, 99), L(234, 165), L(267, 152), L(217, 219), L(255, 209), L(214, 255) };
                for (int i = 0; i + 1 < path.Length; i++) AddDrain(Stroke("Stroke", root, path[i], path[i + 1], 3, new Color(0.83f, 0.96f, 1f, 0.75f)), list);
            });
            // The frames and their fallbacks grey with the plate.
            foreach (var layer in new[] { _frameRear[p], _frameFront[p] })
                if (layer != null)
                    foreach (var g in layer.GetComponentsInChildren<Graphic>(true)) AddDrain(g, list);
            // The corner flares fade with the colour.
            _flareTopFade[p] = _flareTop[p].gameObject.AddComponent<CanvasGroup>();
            _flareFootFade[p] = _flareFoot[p].gameObject.AddComponent<CanvasGroup>();
            _flareTopFade[p]!.blocksRaycasts = _flareFootFade[p]!.blocksRaycasts = false;
        }

        /// <summary>DEFEATED (fracture.js deadLabel), right after Change: its back, edge, two slashes and the word. Hidden until defeat.</summary>
        private void BuildDefeatTag(int p, RectTransform plate)
        {
            var tag = Ui.Placed("DefeatTag", plate, Vector2.zero, PanelSize);
            // `fbtagout` (build-time, so BuildMutant): a check's mutant puts the tag at the chip's place, over the "0".
            if (BuildMutant == "fbtagout") tag.anchoredPosition = new Vector2(-177, 0);
            var fade = tag.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            fade.interactable = false;
            Poly("Back", tag, DefeatTagBack, Vector2.zero, PanelSize, Ui.Hex("#1C293E"), 0);
            Stroke("Edge", tag, L(178, 315), L(191, 284), 1, Ui.Hex("#7A94B4"));
            Stroke("Edge", tag, L(191, 284), L(353, 284), 1, Ui.Hex("#7A94B4"));
            Poly("Slash", tag, Design(197, 289, 203, 289, 193, 311, 187, 311), Vector2.zero, PanelSize, Ui.Hex("#FF5567"), 0);
            Poly("Slash", tag, Design(208, 289, 214, 289, 204, 311, 198, 311), Vector2.zero, PanelSize, Ui.Hex("#FF5567"), 0);
            var box = Ui.Placed("Defeated", tag, Vector2.zero, new Vector2(160, 38));
            var word = Ui.Text(box, "DEFEATED", 26, Ui.Hex("#EDF3FF"), TextAnchor.MiddleCenter);
            word.font = Typography.Font(Face.Condensed);
            Typography.Strong(word);
            word.horizontalOverflow = HorizontalWrapMode.Overflow;
            word.verticalOverflow = VerticalWrapMode.Overflow;
            word.raycastTarget = false;
            _defeatWord[p] = word;
            SizeDefeatWord(p);
            _defeatTag[p] = tag.gameObject;
            _defeatTagFade[p] = fade;
            tag.gameObject.SetActive(false);
        }

        /// <summary>DEFEATED's size: 26, raised to the plate's floor (BuildDefeatTag, ApplyPanelFloor). `fbfloor` (build-time, so
        /// BuildMutant): a check's mutant draws it at 18, under the floor.</summary>
        private void SizeDefeatWord(int p)
        {
            if (_defeatWord[p] is not Text word) return;
            int size = BuildMutant == "fbfloor" ? 18 : PlateSize(26);
            var at = L(DefeatWordX, DefeatWordBaseline);
            word.fontSize = size;
            word.rectTransform.anchoredPosition = new Vector2(at.x, at.y + BaselineDrop * size);
            word.rectTransform.sizeDelta = new Vector2(160, size + 12);
        }

        /// <summary>The seam over the empty bar (fracture.js deadLabel's polyline), right after Segment7.</summary>
        private void BuildDefeatSeam(int p, RectTransform plate)
        {
            var seam = Ui.Placed("DefeatSeam", plate, Vector2.zero, PanelSize);
            var fade = seam.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = false;
            fade.interactable = false;
            var colour = new Color(0x81 / 255f, 0x98 / 255f, 0xB7 / 255f, 0x44 / 255f);
            for (int i = 0; i + 3 < DefeatSeamPath.Length; i += 2)
                Stroke("Line", seam, L(DefeatSeamPath[i], DefeatSeamPath[i + 1]), L(DefeatSeamPath[i + 2], DefeatSeamPath[i + 3]), 1, colour);
            _defeatSeam[p] = seam.gameObject;
            _defeatSeamFade[p] = fade;
            seam.gameObject.SetActive(false);
        }

        /// <summary>Each frame, after UpdatePanels: the transients step; Reduced motion's DEFEATED shows at the number's end.</summary>
        private void UpdateDefeat()
        {
            float now = Time.unscaledTime;
            for (int p = 0; p < 2; p++)
            {
                if (_plateRoot[p] == null) continue;
                if (_defeatPhase[p] == DefeatPhase.Shattering) StepDefeat(p, now);
                // (While the lethal number is still up, its own end shows the tag, in UpdateHits: never a frame of both.)
                else if (_defeatPhase[p] == DefeatPhase.Still && _defeatTagAt[p] >= 0 && now >= _defeatTagAt[p] && !LethalHitUp(p))
                    ShowWaitingTag(p);
            }
        }

        /// <summary>Whether the final blow's number is still on plate <paramref name="p"/>.</summary>
        private bool LethalHitUp(int p)
        {
            for (int i = 0; i < _hits.Count; i++)
                if (_hits[i].Player == p && _hits[i].Lethal && _hits[i].Rt != null) return true;
            return false;
        }

        /// <summary>Reduced motion: DEFEATED appears at once, as the lethal number goes (UpdateHits) or at its time.</summary>
        private void ShowWaitingTag(int p)
        {
            if (_defeatPhase[p] != DefeatPhase.Still || _defeatTagAt[p] < 0) return;
            _defeatTagAt[p] = -1;
            SetTag(p, 1);
        }

        // ---- Checks (DuelController.BoardCheck.Defeat.cs reads these) -------------------------------------------------------

        /// <summary>FinalBlowLanded raised for <paramref name="seat"/> since the app started.</summary>
        public int DebugDefeatContacts(int seat) => seat is 0 or 1 ? DefeatContacts[seat] : 0;

        public DefeatDebug DebugDefeat(int seat)
        {
            if (seat is not (0 or 1) || _plateRoot[seat] == null) return default;
            var s = _shatter[seat];
            var glass = s?.Glass;
            bool glassOn = glass != null && glass.gameObject.activeInHierarchy;
            var fallback = s?.Fallback;
            bool fallbackOn = fallback != null && fallback.gameObject.activeInHierarchy;
            bool plain = glass != null && (glass.material == null || glass.material == glass.defaultMaterial);
            float tagAlpha = _defeatTag[seat] is GameObject tag && tag.activeInHierarchy && _defeatTagFade[seat] is CanvasGroup g ? g.alpha : 0;
            string faceName = "";
            if (_portraitBase[seat] is RawImage face && face != null && face.texture != null)
            {
                faceName = face.texture.name;
                if (faceName.StartsWith("portrait ", StringComparison.Ordinal)) faceName = faceName.Substring("portrait ".Length);
            }
            var tagRect = _defeatWord[seat] is Text word ? GlyphRect(word) : default;
            float ds = _defeatContactAt[seat] < 0 ? -1 : (Time.unscaledTime - _defeatContactAt[seat]) / Mathf.Max(0.0001f, _defeatScale[seat]);
            return new DefeatDebug(_defeatPhase[seat], _defeatLook[seat], glassOn && (glass!.enabled || fallbackOn), fallbackOn, plain,
                glass != null ? glass.texture : null, s != null && s.TransientActive, tagAlpha, faceName, tagRect, ds,
                LiveChipsOf(s), LiveSparksOf(s), _plateRoot[seat].anchoredPosition - _plateHome[seat]);
        }

        private static int LiveChipsOf(PlateShatter? s) => s != null ? s.LiveChips : 0;
        private static int LiveSparksOf(PlateShatter? s) => s != null ? s.LiveSparks : 0;

        /// <summary>Puts seat's transient at <paramref name="designSeconds"/> from contact (for exact-time shots).</summary>
        public void DebugDefeatAt(int seat, float designSeconds)
        {
            if (seat is not (0 or 1) || _plateRoot[seat] == null || _defeatContactAt[seat] < 0) return;
            float now = Time.unscaledTime;
            float scale = _defeatScale[seat];
            _defeatContactAt[seat] = now - designSeconds * scale;
            for (int i = 0; i < _hits.Count; i++)
                if (_hits[i].Player == seat && _hits[i].Lethal) _hits[i].Start = _defeatContactAt[seat];
            var look = _defeatLook[seat];
            if (look == DefeatLook.Reduced)
            {
                if (_defeatTagAt[seat] >= 0) _defeatTagAt[seat] = _defeatContactAt[seat] + HitEnd * Mathf.Max(0.05f, Fx != null ? Fx.Tempo : 1);
                UpdateDefeat();
                ApplyDefeatLook(seat);
                return;
            }
            if (designSeconds >= FinalBlowTiming.End) { EnterStill(seat); return; }
            if (_defeatPhase[seat] != DefeatPhase.Shattering && _shatter[seat] is PlateShatter s0)
            {
                s0.Begin(look, scale, _defeatContactAt[seat]);
                _shatterRunning[seat] = true;
            }
            _defeatPhase[seat] = DefeatPhase.Shattering;
            if (_shatter[seat] is PlateShatter s)
            {
                s.DebugSetElapsed(designSeconds, now);
                _shatterRunning[seat] = true;
            }
            StepDefeat(seat, now);
        }

        /// <summary>The drain's level now (1 colour .. 0 grey).</summary>
        public float DebugPlateSaturation(int seat) => seat is 0 or 1 ? _defeatDrain[seat] : 1;

        /// <summary>For checks: the drain levels on the plate's graphics (portrait container, frames, partner badge).</summary>
        public List<(string where, float saturation, float brightness)> DebugDefeatLevels(int seat)
        {
            var list = new List<(string, float, float)>();
            void Add(string where, List<UiSaturationLevel> levels)
            {
                foreach (var l in levels) if (l != null) list.Add(($"{where}/{l.name}", l.Levels.saturation, l.Levels.brightness));
            }
            Add("portrait", _greyPortrait[seat]);
            Add("frames", _greyFrames[seat]);
            Add("partner", _greyPartner[seat]);
            return list;
        }
    }

    /// <summary>A plate's defeat state as the checks read it (JAK-23).</summary>
    public readonly struct DefeatDebug
    {
        public readonly DefeatPhase Phase;
        public readonly DefeatLook Look;
        public readonly bool GlassShown, GlassFallback, GlassPlain;   // plain: the UI default material (still state)
        public readonly Texture? GlassTexture;
        public readonly bool Transient;                               // any of GlassChipsBack, ShatterClip active
        public readonly float TagAlpha;                               // 0 hidden
        public readonly string FaceTexture;                           // the portrait's texture name, "" none
        public readonly Rect TagRect;                                 // DefeatTag's word glyphs on screen
        public readonly float DesignSeconds;                          // since contact, unscaled by s; -1 before contact
        public readonly int LiveChips, LiveSparks;                    // drawn this frame, all three chip layers
        public readonly Vector2 PlateOffset;                          // the plate's jolt offset now (0 at home)

        public DefeatDebug(DefeatPhase phase, DefeatLook look, bool glassShown, bool glassFallback, bool glassPlain,
            Texture? glassTexture, bool transient, float tagAlpha, string faceTexture, Rect tagRect, float designSeconds,
            int liveChips, int liveSparks, Vector2 plateOffset)
        {
            Phase = phase; Look = look; GlassShown = glassShown; GlassFallback = glassFallback; GlassPlain = glassPlain;
            GlassTexture = glassTexture; Transient = transient; TagAlpha = tagAlpha; FaceTexture = faceTexture ?? "";
            TagRect = tagRect; DesignSeconds = designSeconds; LiveChips = liveChips; LiveSparks = liveSparks; PlateOffset = plateOffset;
        }
    }
}

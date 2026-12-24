using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    public sealed partial class DuelController
    {
        // Check the real opponent chosen by NewDuel, independently of DuelBacks' seat and stamp lookup.
        private IEnumerator BoardCharacterBackCheck(string folder, Action<string, bool> report)
        {
            int width = Screen.width, height = Screen.height;
            var mode = Screen.fullScreenMode;
            var tempo = _view.Fx.Tempo;
            var reduced = FxSettings.ReducedMotionOverride;
            bool paused = _paused, dev = _view.DevPanel, hidden = _view.Dialogs.Hidden, plain = CardView.PlainFaces;
            int seat = _view.HiddenSeat;
            var pending = _view.Prompt.Current;
            var expected = CharacterBacks.Get(_players[1].Id);
            var staged = StageBoard(6, 0, Phase.Main1, 8000, 8000);
            var cpu = staged.Players[1];
            FieldCard Down(int slot) => new FieldCard { Code = 89631139, Position = Position.FaceDownDefense,
                Type = CardType.Monster, Cover = CopyLooks.Cover(1, slot) };
            for (int i = 0; i < 4; i++) cpu.Hand.Add(Down(i));
            cpu.Monsters[1] = Down(4);
            cpu.Monsters[3] = StageMonster(89631139, 3000);
            cpu.SpellTraps[2] = new FieldCard { Code = 44095762, Position = Position.FaceDownDefense,
                Type = CardType.Trap, Cover = CopyLooks.Cover(1, 5) };
            cpu.ExtraDeck.Add(Down(40));
            cpu.Banished.Add(Down(6));

            bool Back(uint location, int slot = 0, string child = "Back")
            {
                var root = _view.ViewAt(1, location, slot);
                return root != null && root.GetComponent<CardView>() is CardView v && !v.ShowsFace && !v.DebugFaceDrawn &&
                    root.Find("Face/Peek") == null && root.Find("SetLabel") == null &&
                    root.Find(child)?.GetComponent<RawImage>()?.texture == expected;
            }
            try
            {
                _paused = true;
                _view.DevPanel = false;
                _view.HiddenSeat = 1;
                _view.Dialogs.SetHidden(true);
                CardView.PlainFaces = true;
                _view.Fx.Clear();
                _view.ShowChoices(null, false);
                foreach (var (w, h) in new[] { (1280, 720), (1920, 1080) })
                {
                    Screen.SetResolution(w, h, FullScreenMode.Windowed);
                    var until = Time.realtimeSinceStartup + 3;
                    while (Time.realtimeSinceStartup < until && (Screen.width != w || Screen.height != h)) yield return null;
                    yield return new WaitForSecondsRealtime(0.5f);
                    _view.Render(staged);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    bool hand = true;
                    for (int i = 0; i < cpu.Hand.Count; i++) hand &= Back(Location.Hand, i, "Face");
                    bool piles = Back(Location.Deck) && Back(Location.Extra) && Back(Location.Removed);
                    bool sets = Back(Location.MZone, 1, "Face") && Back(Location.SZone, 2, "Face");
                    bool face = _view.ViewAt(1, Location.MZone, 3)?.GetComponent<CardView>()?.DebugFaceDrawn == true;
                    report($"JAK-152 {w}x{h} {_players[1].Id} hidden hand {hand}, piles {piles}, sets {sets}, face-up monster {face}",
                        Screen.width == w && Screen.height == h && expected != null && hand && piles && sets && face);
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"board-character-backs-{w}x{h}.png"));
                    yield return null;
                }

                // Both monsters are on the far side. One came from the near deck. The ghosts must use
                // the stamps from before the shuffle even when neither monster is at its old address.
                DuelBacks.Begin(-1, 0, "kit", "vera");
                cpu.Monsters[3] = Down(7);
                cpu.Monsters[3]!.Cover = CopyLooks.Cover(0, 7);
                _view.Render(staged);
                cpu.Monsters[1] = cpu.Monsters[3] = null;
                _view.Render(staged);
                _view.Fx.Tempo = 1;
                FxSettings.ReducedMotionOverride = false;
                _view.Fx.Play(new[] { new DuelEvent { Kind = DuelEventKind.ShuffleSet, Player = 1,
                    Cards = new List<CardRef> { new CardRef(0, 1, Location.MZone, 1), new CardRef(0, 1, Location.MZone, 3) } } });
                var ghosts = new List<Texture?>();
                foreach (var rt in _view.transform.GetComponentsInChildren<RectTransform>(true))
                    if (rt.name == "Riffle") ghosts.Add(rt.Find("Face")?.GetComponent<RawImage>()?.texture);
                report("JAK-152 shuffled set ghosts keep both owners' backs", ghosts.Count == 2 &&
                    ghosts[0] != null && ghosts[0] == CharacterBacks.Get("vera") &&
                    ghosts[1] != null && ghosts[1] == CharacterBacks.Get("kit"));
            }
            finally
            {
                _view.Fx.Clear();
                _view.Fx.Tempo = tempo;
                FxSettings.ReducedMotionOverride = reduced;
                DuelBacks.Begin(_human != null ? 0 : -1, 0, _players[0].Id, _players[1].Id);
                Screen.SetResolution(width, height, mode);
                CardView.PlainFaces = plain;
                _view.HiddenSeat = seat;
                _view.DevPanel = dev;
                _view.Dialogs.SetHidden(hidden);
                _view.Render(_board);
                _view.ShowChoices(pending, false);
                _paused = paused;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }

        /// <summary>JAK-152. Keep the override fixtures inside the check's explicit scratch mods folder.</summary>
        private IEnumerator CharacterBackCheck()
        {
            yield return null;
            int failed = 0;
            void Check(string label, bool ok)
            {
                if (!ok) failed++;
                Debug.Log($"character back check: {(ok ? "ok" : "FAIL")} {label}");
            }

            var root = new GameObject("Back check", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-mods") < 0 || !Path.IsPathRooted(_modsRoot))
                    throw new InvalidOperationException("Run -characterbackcheck with -mods pointing to a fresh absolute folder.");
                string scratch = Path.Combine(_modsRoot, "characterbackcheck");
                if (Directory.Exists(scratch)) throw new IOException($"Use a fresh -mods folder. Test fixtures already exist in {scratch}.");
                string dir = Directory.CreateDirectory(Path.Combine(scratch, "card-backs")).FullName;
                var sample = new Texture2D(17, 25, TextureFormat.RGB24, false);
                var pixels = new Color32[17 * 25];
                Array.Fill(pixels, new Color32(40, 120, 200, 255));
                sample.SetPixels32(pixels);
                File.WriteAllBytes(Path.Combine(dir, "kit.png"), sample.EncodeToPNG());
                File.WriteAllText(Path.Combine(dir, "vera.png"), "broken override");
                Destroy(sample);
                CharacterBacks.Init(scratch);
                var kit = CharacterBacks.Get("kit");
                var gus = CharacterBacks.Get("old-gus");
                var vera = CharacterBacks.Get("vera");
                Check("mod takes precedence over bundled Kit", kit != null && kit.width == 17 && kit.height == 25);
                Check("distinct bundled characters", gus != null && vera != null && gus != vera && gus != kit);
                Check("broken override falls through to bundled Vera at 4K picker size", vera != null && vera.width == 236 &&
                    vera.height == 344 && vera.mipmapCount > 1 && !vera.isReadable);
                Check("shared alley back", CharacterBacks.Get("alley-regular") is Texture2D alley && alley == CharacterBacks.Get("alley-grunt"));
                Check("unknown and unsafe ids", CharacterBacks.Get("no-such-profile") == null && CharacterBacks.Get("../card-backs/kit") == null);

                // Inspect the actual UI graphics. Give the view real card data to catch an accidental reveal.
                bool Hidden(int owner, uint cover, Texture2D? expected, bool hand = false, bool genericBack = false)
                {
                    var card = new FieldCard { Code = 89631139, Cover = cover, Position = 0x8, Type = 0x21 };
                    var view = CardView.Create(root.transform, Vector2.zero, CardView.FieldSize, card,
                        _cardPack!.Get(card.Code), owner, false, null, offField: hand, hand: hand, genericBack: genericBack);
                    var face = view.transform.Find("Face");
                    return !view.ShowsFace && !view.DebugFaceDrawn && face.Find("Peek") == null &&
                        (expected != null ? face.GetComponent<RawImage>()?.texture == expected : face.GetComponent<Image>()?.color == CardView.BackFill);
                }
                bool Pile(int team, Texture2D? expected)
                {
                    var pile = CardView.Pile(root.transform, "Deck", Vector2.zero, 33, null, null, team, null);
                    return expected != null && pile.Find("Back").GetComponent<RawImage>()?.texture == expected;
                }

                DuelBacks.Begin(0, 0, "vera", "kit");
                Check("hidden hand, set monster and deck", Hidden(1, 0, kit, true) && Hidden(1, 0, kit) && Pile(1, kit));
                Check("human keeps the normal back", Hidden(0, CopyLooks.Cover(0, 0), CardView.Art?.Back));
                var previousBack = CardView.OwnBack;
                try
                {
                    CardView.OwnBack = gus;
                    bool custom = File.Exists(Path.Combine(_modsRoot, "cards", "back.png")) ||
                        File.Exists(Path.Combine(_modsRoot, "cards", "back.jpg"));
                    var human = custom ? CardView.Art?.Back : gus;
                    Check($"changed control keeps the human {(custom ? "mod" : "Road")} back and CPU override", human != null &&
                        Hidden(1, CopyLooks.Cover(0, 0), human) && Hidden(0, CopyLooks.Cover(1, 0), kit));
                }
                finally { CardView.OwnBack = previousBack; }
                DuelBacks.Begin(-1, 1, "old-gus", "no-such-profile");
                Check("CPU on either side and missing back fallback", Pile(0, gus) && Hidden(1, 0, CardView.Art?.Back));
                Check("Van and chooser ignore the watched CPU's back", Hidden(0, CopyLooks.Cover(0, 0), CardView.Art?.Back, genericBack: true));

                foreach (int first in new[] { 0, 1 })
                {
                    DuelBacks.Begin(0, first, "human", "old-gus", "vera", "kit");
                    // The second team to play starts with its partner active until its first TagSwap.
                    var before = first == 0 ? kit : gus;
                    var after = first == 0 ? gus : kit;
                    Check($"first {first}: active deck before swap", Pile(1, before));
                    DuelBacks.Swap(1);
                    Check($"first {first}: new deck, old set card", Pile(1, after) &&
                        Hidden(1, CopyLooks.Cover(1, 3), before) && Hidden(1, CopyLooks.Cover(3, 5), after, true));
                    if (first == 0) DuelBacks.Swap(0);
                    Check($"first {first}: CPU partner on human side", Pile(0, vera) &&
                        Hidden(0, CopyLooks.Cover(first == 0 ? 0 : 2, 1), CardView.Art?.Back));
                }
                DuelBacks.Clear();
                Check("no stale back after clearing", Hidden(1, 0, CardView.Art?.Back));
            }
            catch (Exception ex)
            {
                Check(ex.ToString(), false);
            }
            Destroy(root);
            Debug.Log($"character back check: {failed} failures");
            Application.Quit(failed == 0 ? 0 : 1);
        }
    }
}

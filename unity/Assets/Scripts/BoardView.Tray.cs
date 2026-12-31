using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Interactive;
using Ygo.Engine.Presentation;
using Ygo.Engine.Protocol;

namespace YgoCampaign.Game
{
    /// <summary>
    /// JAK-119 on the board: the reveal tray (the cards a player revealed from the top of their Deck, over that player's own
    /// Spell &amp; Trap row, each tagged with where it went) and the one-screen summon form drawn on it (a position switch
    /// and a zone per monster, Confirm). docs/dev/CYBER-JAR-TRAY-SPEC-2026-12-17.md Part U; layout from the design note.
    /// The tray is drawn when the Reveal event PLAYS in the animation batch (BoardFx), never from the tracker's state
    /// ahead of it: the other seat's tray must not exist before their reveal is on screen. Fast-forward (Tempo 0) and a
    /// replay jump draw it from the tracker at once (<see cref="SyncTraysNow"/>).
    /// </summary>
    public sealed partial class BoardView
    {
        /// <summary>Checks only (`-revealmutant`): one tray or form behaviour off, to prove the rows that must fail do.</summary>
        public static string DebugRevealMutant = "";

        // Field coordinates (play layout), seat 0; seat 1 mirrors y only (the tray reads left to right for both).
        private const float TrayCardY = 296, TrayTop = 206, TrayBottom = 362, FormBottom = 478, TrayHeadY = 218;
        /// <summary>The form's panel ends here; its skirt (sized each frame) carries it on to the field's edge over the hand.</summary>
        private const float FormPanelBottom = FormBottom;
        private const float MinSeen = 1.00f, MinClosed = 1.20f, TrayFade = 0.25f, FanFlight = 0.30f, FanStagger = 0.08f;

        private static Color TrayFill => B.Tray.WithAlpha(0.85f);
        private static Color FormFill => B.Tray;
        private static Color HollowFill => B.TrayTag.WithAlpha(0.95f);
        private static readonly Color PlaceGold = Ui.Hex("#FFC940");

        private RevealTracker? _reveals;
        private RectTransform? _trayLayer;
        private readonly List<ShownTray> _shownTrays = new List<ShownTray>();
        private string _traySyncKey = "";

        /// <summary>The duel's reveal tracker (one per duel, fed before the narrator): set per duel, replay and jump.</summary>
        public RevealTracker? Reveals
        {
            get => _reveals;
            set
            {
                if (_reveals != null) _reveals.Changed -= TrayDataChanged;
                _reveals = value;
                if (_reveals != null) _reveals.Changed += TrayDataChanged;
                ClearTrays();
                if (DebugRevealMutant != "keepform") TearDownForm(); // a new duel, a replay or a lesson: nothing of an old form stays
            }
        }

        private void TrayDataChanged() => _trayTagsDirty = true;
        private bool _trayTagsDirty;

        private sealed class TrayCard
        {
            public uint Code;
            public int Index;
            public Vector2 Slot;
            public RectTransform? View;
            public CanvasGroup? Group;
            public RectTransform? Tag;
            public float StartAt, SettleAt;
            public float LeaveAt = -1;
            public RevealFate Settled;
            public DuelEvent? Claim;
            public RevealedCard? Data; // the tracker's card (its fate and prediction), found once when the tray is built
            public int TagState = -1;  // the tag drawn: fate * 2 + predicted (-1: none yet)
        }

        private sealed class ShownTray
        {
            public int Player;
            public uint Source;
            public RevealTray? Data;
            public readonly List<TrayCard> Cards = new List<TrayCard>();
            public float ShowAt, CloseAt = -1, GoneAt = -1, FadeFrom = -1, FadeFor;
            public bool Calm;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public Text Header = null!;
            public float HalfWidth;
        }

        private RectTransform TrayLayer
        {
            get
            {
                if (_trayLayer != null) return _trayLayer;
                _trayLayer = Ui.Stretched("Tray", _field, Vector2.zero, Vector2.one);
                _trayLayer.SetSiblingIndex(_cardLayer.GetSiblingIndex() + 1); // over the cards, under arrows, effects and dialogs
                return _trayLayer;
            }
        }

        private static float TraySign(int player) => player == 1 ? 1 : -1;
        private static float TrayHalfWidth(int n) => Mathf.Clamp((n - 1) * 64 + 74, 206, 330);

        private static float TrayCardX(int i, int n)
        {
            if (n <= 5) return (i - (n - 1) / 2f) * 128;
            return -256 + i * 512f / (n - 1);
        }

        private static RevealFate FateOf(CardRef to)
        {
            uint loc = to.Location & 0x7f;
            if (loc == Location.MZone) return (to.Position & 0xA) != 0 ? RevealFate.Set : RevealFate.Summoned;
            if (loc == Location.Hand) return RevealFate.ToHand;
            if (loc == Location.Grave) return RevealFate.ToGraveyard;
            if (loc == Location.Removed) return RevealFate.Banished;
            if (loc == Location.Deck) return RevealFate.Deck;
            return RevealFate.Elsewhere;
        }

        private static (string words, Color color) TagLook(RevealFate fate) => fate switch
        {
            RevealFate.Summoned => ("Summoned", Ui.Hex("#7BD88F")),
            RevealFate.Set => ("Set", Ui.Hex("#B98CFF")),
            RevealFate.ToHand => ("To hand", Ui.Hex("#7FB2FF")),
            RevealFate.ToGraveyard => ("To GY", Ui.Hex("#B8C0D0")),
            RevealFate.Banished => ("Banished", Ui.Hex("#BFE4FF")),
            RevealFate.Deck => ("In Deck", Ui.Hex("#8A93A6")),
            RevealFate.Elsewhere => ("Moved", Ui.Hex("#E3A21A")),
            _ => ("", Color.clear),
        };

        // ---- Driven by the animation batch (BoardFx.Play) ------------------------------------------

        /// <summary>A Reveal event plays at <paramref name="at"/> s from now: the tray fans in then. Returns how long the duel waits.</summary>
        internal float TrayOpen(DuelEvent e, float at, float tempo)
        {
            if (e.Cards == null || e.Cards.Count == 0) return 0;
            int p = e.Player & 1;
            if (DebugRevealMutant == "notray" && p == HumanSeat) return 0; // mutant: your own tray is never drawn as it plays
            float now = Time.unscaledTime, show = now + at;
            bool calm = FxSettings.ReducedMotion || tempo <= 0;
            // A new reveal by the same player replaces the old tray at once.
            foreach (var old in _shownTrays.Where(t => t.Player == p)) old.GoneAt = old.GoneAt < 0 ? show : Mathf.Min(old.GoneAt, show);
            var data = _reveals?.Trays.LastOrDefault(t => t.Player == p && t.Cards.Select(c => c.Code).SequenceEqual(e.Cards.Select(c => c.Code)));
            var tray = BuildTray(p, data?.Source ?? 0, data, e.Cards.Select(c => c.Code).ToList(), show, calm, tempo);
            if (DebugRevealMutant == "earlytray" && p == HumanSeat)
                BuildTray(1 - p, 0, null, e.Cards.Select(c => c.Code).ToList(), now, true, tempo); // mutant: the other seat's tray before its own reveal
            Fx.Schedule(at, () =>
            {
                if (DebugRevealsPlayed.Count >= 64) DebugRevealsPlayed.RemoveAt(0); // (checks read the last few; never grows in play)
                DebugRevealsPlayed.Add((p, Time.unscaledTime));
                Fx.Announce("reveal");
            });
            int n = tray.Cards.Count;
            return calm ? 0 : (FanFlight + FanStagger * (n - 1)) * tempo;
        }

        /// <summary>For checks: the last 64 Reveal events as they played (player, unscaled time).</summary>
        public readonly List<(int player, float at)> DebugRevealsPlayed = new List<(int, float)>();

        /// <summary>A Move plays at <paramref name="at"/>: a tray card leaving waits out its read time. Returns the extra wait.</summary>
        internal float TrayWait(DuelEvent e, float at, float tempo)
        {
            if ((e.From.Location & 0x7f) != Location.Deck) return 0;
            var tray = _shownTrays.LastOrDefault(t => t.Player == e.From.Controller && t.GoneAt < 0);
            var card = tray?.Cards.FirstOrDefault(c => c.Claim == null && c.LeaveAt < 0 && c.Code == e.Code && e.Code != 0);
            if (tray == null || card == null) return 0;
            float now = Time.unscaledTime, leave = now + at;
            float wait = Mathf.Max(0, card.SettleAt + MinSeen * tempo - leave);
            card.Claim = e;
            card.LeaveAt = leave + wait;
            card.Settled = FateOf(e.To);
            return wait;
        }

        /// <summary>Where a Move's card starts its flight when it leaves a tray (field coordinates), else null.</summary>
        internal Vector2? TraySource(DuelEvent e)
        {
            foreach (var tray in _shownTrays)
                foreach (var c in tray.Cards)
                    if (ReferenceEquals(c.Claim, e)) return c.Slot;
            return null;
        }

        /// <summary>End of a batch: a tray whose effect finished starts its linger there.</summary>
        internal void TrayCloseCheck(float at, float tempo)
        {
            if (DebugRevealMutant == "staytray") return;
            float now = Time.unscaledTime;
            foreach (var t in _shownTrays)
            {
                if (t.CloseAt >= 0 || t.GoneAt >= 0) continue;
                bool open = t.Data != null ? !t.Data.Closed && _reveals != null && _reveals.Trays.Contains(t.Data)
                                           : _reveals?.OpenTray(t.Player) != null;
                if (open) continue;
                t.CloseAt = now + at;
                float settled = t.Cards.Count > 0 ? t.Cards.Max(c => c.SettleAt) + MinSeen * tempo : t.CloseAt;
                t.FadeFrom = Mathf.Max(t.CloseAt + MinClosed * tempo, settled);
                t.FadeFor = t.Calm || FxSettings.ReducedMotion ? 0 : TrayFade * tempo;
                t.GoneAt = t.FadeFrom + t.FadeFor;
                foreach (var c in t.Cards)
                    if (c.LeaveAt < 0) { c.LeaveAt = -1; c.Settled = RevealFate.Deck; }
            }
        }

        /// <summary>A new chain's first link plays: closed trays go at once.</summary>
        internal void TraysChainStarts(float at)
        {
            if (DebugRevealMutant == "staytray") return;
            float when = Time.unscaledTime + at;
            foreach (var t in _shownTrays.Where(t => t.CloseAt >= 0)) t.GoneAt = Mathf.Min(t.GoneAt, when);
        }

        /// <summary>A new turn plays: every tray goes at once.</summary>
        internal void TraysNewTurn(float at)
        {
            if (DebugRevealMutant == "staytray") return;
            float when = Time.unscaledTime + at;
            foreach (var t in _shownTrays) t.GoneAt = t.GoneAt < 0 ? when : Mathf.Min(t.GoneAt, when);
        }

        /// <summary>No tray (a new duel, a jump: the caller redraws from the tracker with <see cref="SyncTraysNow"/>).</summary>
        public void ClearTrays()
        {
            foreach (var t in _shownTrays) if (t.Root != null) Destroy(t.Root.gameObject);
            _shownTrays.Clear();
            _traySyncKey = "";
        }

        /// <summary>The trays exactly as the tracker has them, no fan, no flight (fast-forward, a replay jump, a skip).</summary>
        public void SyncTraysNow()
        {
            var open = _reveals?.Trays.Where(t => !t.Closed).ToList() ?? new List<RevealTray>();
            if (DebugRevealMutant == "staytray") open = _reveals?.Trays.ToList() ?? open;
            var key = string.Join("|", open.Select(t => $"{t.Serial}:{string.Join(",", t.Cards.Select(c => $"{(int)c.Fate}{(c.Now != null ? "m" : "")}"))}"));
            if (key == _traySyncKey && _shownTrays.All(t => t.GoneAt < 0)) return;
            _traySyncKey = key;
            foreach (var t in _shownTrays) if (t.Root != null) Destroy(t.Root.gameObject);
            _shownTrays.Clear();
            float now = Time.unscaledTime;
            foreach (var data in open)
            {
                var tray = BuildTray(data.Player, data.Source, data, data.Cards.Select(c => c.Code).ToList(), now, true, 0);
                foreach (var c in tray.Cards)
                {
                    var d = data.Cards.FirstOrDefault(x => x.Index == c.Index);
                    if (d?.Now != null) { c.LeaveAt = now; c.Settled = d.Fate; c.Claim = new DuelEvent(); }
                }
            }
        }

        private ShownTray BuildTray(int p, uint source, RevealTray? data, List<uint> codes, float show, bool calm, float tempo)
        {
            int n = codes.Count;
            float sign = TraySign(p), r = TrayHalfWidth(n);
            var tray = new ShownTray { Player = p, Source = source, Data = data, ShowAt = show, Calm = calm, HalfWidth = r };
            var root = Ui.Placed($"RevealTray{p}", TrayLayer, new Vector2(0, sign * (TrayTop + TrayBottom) / 2), new Vector2(2 * r, TrayBottom - TrayTop));
            tray.Root = root;
            tray.Group = root.gameObject.AddComponent<CanvasGroup>();
            tray.Group.blocksRaycasts = true;
            Ui.Image(root, TrayFill).Paint(t => t.Tray).Edge(t => t.PaneEdge).raycastTarget = false;
            var stripe = Ui.Placed("Stripe", root, new Vector2(0, -sign * ((TrayBottom - TrayTop) / 2 - 1.5f)), new Vector2(2 * r, 3));
            Ui.Image(stripe, p == 0 ? Ui.Hex("#4FA3FF") : Ui.Hex("#FF5A5A")).raycastTarget = false;
            var head = Ui.Placed("Header", root, new Vector2(0, sign * (TrayHeadY - (TrayTop + TrayBottom) / 2)), new Vector2(2 * r - 16, 24));
            tray.Header = Ui.Text(head, TrayHeader(p, source, n, false), TextRole.Small, Ui.Hex("#CCD4E6"));
            tray.Header.supportRichText = true;
            tray.Header.raycastTarget = false;
            Ui.OneLine(tray.Header, UiTheme.Floor);
            for (int i = 0; i < n; i++)
            {
                var dc = data?.Cards.ElementAtOrDefault(i);
                var c = new TrayCard { Code = codes[i], Index = dc?.Index ?? i, Data = dc };
                c.Slot = new Vector2(TrayCardX(i, n), sign * TrayCardY);
                c.StartAt = calm ? show : show + FanStagger * i * tempo;
                c.SettleAt = calm ? show : c.StartAt + FanFlight * tempo;
                var info = _cards.Get(c.Code);
                var field = new FieldCard { Code = c.Code, Position = 0x1, Type = info?.Type ?? 0, Level = (info?.Level ?? 0) & 0xff, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0 };
                var view = CardView.Create(root, c.Slot - root.anchoredPosition, CardView.FieldSize, field, info, p, info != null, ShowInfo, offField: true,
                    onRightClick: () => PinCard(info));
                view.name = $"TrayCard{i}";
                c.View = (RectTransform)view.transform;
                c.Group = view.gameObject.AddComponent<CanvasGroup>();
                tray.Cards.Add(c);
            }
            root.gameObject.SetActive(false);
            _shownTrays.Add(tray);
            return tray;
        }

        private string TrayHeader(int p, uint source, int n, bool form)
        {
            string count = n == 1 ? "1 card" : $"{n} cards";
            if (form) return n == 1 ? "1 monster to Special Summon" : $"{n} monsters to Special Summon";
            bool you = p == HumanSeat;
            string who = you ? "you reveal" : $"{(p < _names.Length ? _names[p] : "")} reveals";
            var src = source != 0 ? _cards.Get(source)?.Name : null;
            if (src == null) return you ? $"You reveal {count} from the Deck" : $"{who} {count} from the Deck";
            return $"<color={B.TextTag}><b>{src}</b></color>: {who} {count}";
        }

        /// <summary>Each frame: the fan, read time, traces, tags, linger and fade (BoardFx.Tick).</summary>
        internal void TickTrays()
        {
            float now = Time.unscaledTime;
            bool hide = CheckingField;
            for (int k = _shownTrays.Count - 1; k >= 0; k--)
            {
                var t = _shownTrays[k];
                if (t.GoneAt >= 0 && now >= t.GoneAt)
                {
                    if (t.Root != null) Destroy(t.Root.gameObject);
                    _shownTrays.RemoveAt(k);
                    continue;
                }
                bool shown = now >= t.ShowAt;
                if (t.Root.gameObject.activeSelf != shown) t.Root.gameObject.SetActive(shown);
                if (!shown) continue;
                float alpha = t.Calm || FxSettings.ReducedMotion ? 1 : Mathf.Clamp01((now - t.ShowAt) / 0.15f);
                if (t.FadeFrom >= 0 && now >= t.FadeFrom) alpha = t.FadeFor <= 0 ? 0 : Mathf.Clamp01(1 - (now - t.FadeFrom) / t.FadeFor);
                bool underForm = FormVisible && _form!.Player == t.Player && _formTray == t;
                t.Group.alpha = hide || underForm ? 0 : alpha;
                t.Group.blocksRaycasts = !underForm && alpha > 0;
                var deck = t.Player == 0 ? new Vector2(384, -280) : new Vector2(-384, 280); // the owner's Deck pile
                foreach (var c in t.Cards)
                {
                    if (c.View == null) continue;
                    var slot = c.Slot - t.Root.anchoredPosition;
                    bool calm = t.Calm || FxSettings.ReducedMotion;
                    if (calm || now >= c.SettleAt) { c.View.anchoredPosition = slot; c.View.localScale = Vector3.one; }
                    else if (now < c.StartAt) c.View.localScale = Vector3.zero;
                    else
                    {
                        float k01 = Mathf.Clamp01((now - c.StartAt) / Mathf.Max(0.01f, c.SettleAt - c.StartAt));
                        float e = 1 - Mathf.Pow(1 - k01, 3);
                        var from = deck - t.Root.anchoredPosition;
                        var pt = Vector2.Lerp(from, slot, e) + new Vector2(0, 30 * Mathf.Sin(e * Mathf.PI));
                        c.View.anchoredPosition = pt;
                        c.View.localScale = new Vector3(Mathf.Max(0.05f, Mathf.Abs(1 - 2 * k01)), 1, 1);
                    }
                    bool left = c.LeaveAt >= 0 && now >= c.LeaveAt;
                    if (c.Group != null) c.Group.alpha = left ? 0.35f : 1f;
                    UpdateTrayTag(t, c, left);
                }
            }
            _trayTagsDirty = false;
            // The plain zone prompt's banner hides with Check Field like every overlay (PromptDialogs draws it on the field).
            var zone = Dialogs != null ? Dialogs.ZoneBannerGroup : null;
            if (zone != null) zone.alpha = hide && DebugRevealMutant != "bannerstays" ? 0 : 1;
            TickForm();
        }

        private void UpdateTrayTag(ShownTray t, TrayCard c, bool left)
        {
            RevealFate fate = RevealFate.Pending;
            bool predicted = false;
            if (left || (t.CloseAt >= 0 && Time.unscaledTime >= t.CloseAt && c.Settled == RevealFate.Deck)) fate = c.Settled;
            // (Not before the card has landed in its slot: a tag under an empty slot says nothing.)
            else if (t.Player == HumanSeat && c.Data != null && c.Data.Predicted && (Time.unscaledTime >= c.SettleAt || DebugRevealMutant == "earlytags"))
            {
                fate = c.Data.Fate;
                predicted = true;
            }
            if (DebugRevealMutant == "notags") fate = RevealFate.Pending;
            int state = (int)fate * 2 + (predicted ? 1 : 0);
            if (state == c.TagState) return;
            c.TagState = state;
            if (c.Tag != null) Destroy(c.Tag.gameObject);
            c.Tag = null;
            if (fate == RevealFate.Pending || c.View == null) return;
            c.Tag = TrayTag(t.Root, c.Slot - t.Root.anchoredPosition, fate, predicted, t.Cards.Count);
        }

        private RectTransform TrayTag(RectTransform parent, Vector2 cardCenter, RevealFate fate, bool predicted, int n, bool inForm = false)
        {
            var (words, color) = TagLook(fate);
            float pitch = n <= 5 ? 128 : 512f / Mathf.Max(1, n - 1);
            float width = Mathf.Min(Ui.LineWidth(words, Typography.Font(Typography.FaceOf(TextRole.Caption)), UiTheme.Size(TextRole.Caption)) + 12, 78, pitch - 6);
            var size = CardView.FieldSize;
            var center = cardCenter + new Vector2(-size.x / 2 + 4 + width / 2, -size.y / 2 + 4 + 11);
            var rt = Ui.Placed(predicted ? "TagExpected" : "Tag", parent, center, new Vector2(width, 22));
            var fill = Ui.Image(rt, predicted ? HollowFill : color).Paint(t => t.TrayTag);
            if (predicted)
            {
                var edge = fill.gameObject.AddComponent<Outline>();
                edge.effectColor = color;
                edge.effectDistance = new Vector2(2, -2);
                const string title = "Expected", body = "Where this card is expected to go. It has not moved yet.";
                if (inForm) FormTip(rt.gameObject, title, body);
                else
                {
                    var tip = rt.gameObject.AddComponent<TipOnHover>();
                    tip.Title = title;
                    tip.Body = body;
                }
            }
            else fill.raycastTarget = false;
            var text = Typography.Strong(Ui.Text(Ui.Stretched("Words", rt, Vector2.zero, Vector2.one), words, TextRole.Caption, predicted ? color : TagInk));
            text.raycastTarget = false;
            Ui.OneLine(text, UiTheme.Floor);
            return rt;
        }

        // ---- For checks ------------------------------------------------------------------------------

        public sealed class TrayCardShown
        {
            public uint Code;
            public int Index;
            public Rect Screen;
            public float Alpha;
            public string Tag = "";
            public bool Predicted;
            public Color TagFill, TagInk;
            public int TagSize;
            public float LeaveAt, SettleAt;
            public bool Left;
        }

        public sealed class TrayShown
        {
            /// <summary>When its last card landed (Time.unscaledTime): the read time runs 1.0 s from there.</summary>
            public float LastSettle;
            public Rect Panel;
            public string Header = "";
            public int HeaderSize;
            public float Alpha;
            public bool Closing;
            public uint Source;
            public List<TrayCardShown> Cards = new List<TrayCardShown>();
        }

        /// <summary>For checks: player <paramref name="p"/>'s tray as on screen now (screen pixels), or null when none shows.</summary>
        public TrayShown? DebugTray(int p)
        {
            float now = Time.unscaledTime;
            var t = _shownTrays.LastOrDefault(x => x.Player == p && now >= x.ShowAt && (x.GoneAt < 0 || now < x.GoneAt));
            if (t == null || t.Root == null) return null;
            var shown = new TrayShown
            {
                Panel = ScreenRect(t.Root), Header = t.Header.text, HeaderSize = t.Header.fontSize, Source = t.Source,
                Alpha = t.Group.alpha, Closing = t.CloseAt >= 0 && now >= t.CloseAt,
                LastSettle = t.Cards.Count > 0 ? t.Cards.Max(c => c.SettleAt) : t.ShowAt,
            };
            foreach (var c in t.Cards)
            {
                if (c.View == null) continue;
                var tagText = c.Tag != null ? c.Tag.GetComponentInChildren<Text>() : null;
                var fill = c.Tag != null ? c.Tag.GetComponent<Image>() : null;
                shown.Cards.Add(new TrayCardShown
                {
                    Code = c.Code, Index = c.Index, Screen = ScreenRect(c.View), Alpha = (c.Group != null ? c.Group.alpha : 1) * t.Group.alpha,
                    Tag = tagText != null ? tagText.text : "", Predicted = c.Tag != null && c.Tag.name == "TagExpected",
                    TagFill = fill != null ? fill.color : Color.clear, TagInk = tagText != null ? tagText.color : Color.clear,
                    TagSize = tagText != null ? tagText.fontSize : 0, LeaveAt = c.LeaveAt, SettleAt = c.SettleAt, Left = c.LeaveAt >= 0 && now >= c.LeaveAt,
                });
            }
            return shown;
        }

        /// <summary>
        /// For checks: what a tray or the form must keep clear of, in screen pixels: both plates, every hand card, the 8 piles,
        /// the chain panel, the phase ring and your Main Monster Zones ("mz0".."mz4"; the form's ghosts sit on those).
        /// </summary>
        public List<(string what, Rect rect)> DebugTrayObstacles()
        {
            var list = new List<(string, Rect)>();
            for (int p = 0; p < 2; p++)
            {
                // The whole duelist plate (JAK-163): its frame fills the 400 x 400 square, and the portrait rises to its top edge.
                if (_plateRoot[p] != null && _plateRoot[p].gameObject.activeInHierarchy) list.Add(($"plate{p}", ScreenRect(_plateRoot[p])));
                foreach (var (loc, name) in new[] { (Location.Deck, "Deck"), (Location.Extra, "Extra"), (Location.Grave, "GY"), (Location.Removed, "Banished") })
                    if (ViewAt(p, loc, -1) is RectTransform pile) list.Add(($"{name}{p}", ScreenRect(pile)));
                for (int i = 0; i < 20; i++)
                    if (ViewAt(p, Location.Hand, i) is RectTransform hand) list.Add(($"hand{p}:{i}", ScreenRect(hand)));
            }
            if (_chainPanel != null) list.Add(("chain panel", ScreenRect(_chainPanel)));
            if (_phaseRt != null) list.Add(("phase ring", ScreenRect(_phaseRt)));
            return list;
        }

        /// <summary>For checks: your Main Monster Zone <paramref name="seq"/> (the 86x120 card place) in screen pixels.</summary>
        public Rect DebugMonsterZone(int player, int seq)
        {
            var probe = Ui.Placed("ZoneProbe", TrayLayer, MonsterZone(player, seq), CardView.FieldSize);
            var r = ScreenRect(probe);
            DestroyImmediate(probe.gameObject);
            return r;
        }

        /// <summary>For checks: the field's own rect in screen pixels.</summary>
        public Rect DebugFieldRect => ScreenRect(_field);

    }
}

namespace YgoCampaign.Game
{
    /// <summary>
    /// The one-screen summon form (JAK-119 Part U, design note B): the tray grown down over your hand with a switch and a
    /// zone chip per monster, a Confirm wing, and a ghost of each monster on its target Monster Zone. Shown only when the
    /// decision carries <c>ChoiceSet.Form</c>; Confirm hands <c>Form.BuildPlan()</c> to <see cref="FormConfirmed"/>.
    /// </summary>
    public sealed partial class BoardView
    {
        /// <summary>The form's Confirm: the controller submits the plan and marks the answer ready, as a click does.</summary>
        /// <remarks>The set is the decision the form was drawn for: the controller ignores a plan for any other.</remarks>
        public event Action<ChoiceSet, SummonPlan>? FormConfirmed;

        private SummonForm? _form;
        private ChoiceSet? _formSet;
        private RectTransform? _formRoot;
        private ShownTray? _formTray;
        private int _formMoving = -1;
        private bool _formDone;
        private readonly List<RectTransform> _formGhosts = new List<RectTransform>();
        private readonly List<(CanvasGroup group, int zone)> _ghostGroups = new List<(CanvasGroup, int)>();
        private bool _formAllFromReveal; // every entry came from a reveal
        private bool _formWaitsForTray;  // ... and its tray wasn't up yet when drawn (drawn again once it is)
        private readonly List<FormColumnShown> _formColumns = new List<FormColumnShown>();
        private RectTransform? _formConfirm, _formWing, _formPanel;
        private Text? _formCounter, _formReason;

        /// <summary>For checks and the pad: what the form shows now.</summary>
        public sealed class FormColumnShown
        {
            public uint Code;
            public int Entry = -1;
            public RectTransform Card = null!;
            public RectTransform? Badge, Switch, Chip, Name;
            public string BadgeText = "", Selected = "", ChipText = "";
            public bool Included;
            public List<(RectTransform seg, uint position)> Segments = new List<(RectTransform, uint)>();
        }

        public bool FormShown => _formRoot != null && _form != null && !_formDone;
        /// <summary>The form is drawn once its tray's cards have fanned in (until then the tray shows them arriving).</summary>
        public bool FormVisible => FormShown && Time.unscaledTime >= _formShowAt;
        private float _formShowAt;
        private bool _formFanning; // drawn, its tray's cards still fanning in (not on screen yet)
        public SummonForm? FormShownFor => FormShown ? _form : null;
        /// <summary>The form is on screen and can be used: drawn (past its fan), not hidden by Check Field or the ▼.</summary>
        public bool FormLive => FormVisible && !CheckingField && !Dialogs.Hidden;

        /// <summary>The most columns the form lays out without overlap (five 128 px slots). More: no form, today's prompts.</summary>
        public const int FormMaxColumns = 5;

        /// <summary>Whether a form of <paramref name="columns"/> columns fits (else the decision is asked one prompt at a time).</summary>
        public static bool FormFits(int columns) => DebugRevealMutant == "nocap" || (columns >= 1 && columns <= FormMaxColumns);

        /// <summary>How many columns <paramref name="form"/> would draw: its tray's cards when every entry is from it and they fit, else its entries.</summary>
        private int FormColumnsFor(SummonForm form)
        {
            bool fromReveal = form.Entries.Count > 0;
            foreach (var e in form.Entries) if (e.RevealIndex < 0) { fromReveal = false; break; }
            var tray = fromReveal ? _reveals?.OpenTray(form.Player) : null;
            return tray != null && FormFits(tray.Cards.Count) ? tray.Cards.Count : form.Entries.Count;
        }

        /// <summary>
        /// Leaving the decision for good (a new duel, a replay, a lesson): the form, its ghosts, its slots and its banner go,
        /// and the pad's frame with them. A later Confirm finds no form (and the controller would refuse a stale one anyway).
        /// </summary>
        public void TearDownForm()
        {
            bool had = _formRoot != null || _form != null;
            HideForm();
            if (had && Dialogs != null && Dialogs.Kind == "form") Dialogs.Show(null);
        }
        public int FormMoving => _formMoving;

        private void ShowForm(ChoiceSet set)
        {
            if (set != _formSet) { _formMoving = -1; _formDone = false; }
            _formSet = set;
            _form = set.Form;
            DrawForm();
        }

        private void HideForm()
        {
            _formSet = null;
            _form = null;
            _formMoving = -1;
            _formDone = false;
            DestroyForm();
        }

        private void DestroyForm()
        {
            // Off at once (Destroy only lands at the frame's end): nothing of the old form is seen, hit or found after this.
            if (_formRoot != null) { _formRoot.gameObject.SetActive(false); Destroy(_formRoot.gameObject); }
            _formRoot = null;
            foreach (var g in _formGhosts) if (g != null) { g.gameObject.SetActive(false); Destroy(g.gameObject); }
            _formGhosts.Clear();
            _ghostGroups.Clear();
            _formColumns.Clear();
            _formConfirm = _formWing = _formPanel = _formSkirt = null;
            _formCounter = _formReason = null;
            _formTray = null;
        }

        private static readonly string[] ZoneWords = { "leftmost", "2nd from left", "middle", "2nd from right", "rightmost" };

        private static string PositionWord(uint position) => position switch
        {
            0x1 => "Attack", 0x2 => "Face-down", 0x4 => "Defense", 0x8 => "Set", _ => "",
        };

        private static string PositionIcon(uint position) => position switch
        {
            0x1 => "up-attack", 0x2 => "down-attack", 0x4 => "up-defense", _ => "down-defense",
        };

        private string CardName(uint code) => _cards.Get(code)?.Name ?? "a card";

        /// <summary>The form's banner words (PromptDialogs draws the banner): title and status.</summary>
        public (string title, string status) FormWords()
        {
            var form = _form;
            if (form == null) return ("", "");
            var src = form.Source != 0 ? _cards.Get(form.Source)?.Name : null;
            string Lead(string rest) => src != null ? $"{src}: {rest}" : char.ToUpperInvariant(rest[0]) + rest.Substring(1);
            string title;
            if (form.IsSelection)
            {
                var tray = _reveals?.OpenTray(form.Player);
                var outs = form.Entries.Where(e => e.Zone < 0).ToList();
                bool gy = tray != null && outs.Count > 0 && outs.All(e => tray.Cards.FirstOrDefault(c => c.Index == e.RevealIndex) is { Predicted: true, Fate: RevealFate.ToGraveyard });
                title = Lead($"Summon {form.Summon} of {form.Entries.Count}" + (gy ? "; the rest go to the Graveyard" : ""));
            }
            else if (form.Entries.All(e => CountBits(e.Positions) < 2)) title = Lead("choose zones for these monsters");
            else if (form.Entries.Count == 1) title = Lead($"Special Summon {CardName(form.Entries[0].Code)}");
            else title = Lead("Special Summon these monsters");
            bool pad = ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive && ControllerSupport.HighlightMode;
            string status = _formMoving >= 0 ? "Click a free zone for it, or another number to swap."
                : pad ? "Numbers on your zones show where each goes."
                : "Numbers on your zones show where each goes.   <color=#9AA4B8>Click a number to move it.</color>";
            return (title, status);
        }

        private static int CountBits(uint mask)
        {
            int n = 0;
            for (int b = 0; b < 4; b++) if ((mask & (1u << b)) != 0) n++;
            return n;
        }

        private void DrawForm()
        {
            DestroyForm();
            var form = _form;
            if (form == null || _formDone) return;
            int p = form.Player;
            float sign = TraySign(p);
            float now = Time.unscaledTime;
            var tray = _shownTrays.LastOrDefault(t => t.Player == p && t.Data != null && t.GoneAt < 0 && now >= t.ShowAt);
            _formAllFromReveal = form.Entries.Count > 0 && form.Entries.All(e => e.RevealIndex >= 0);
            // In the tray's order when the whole tray fits (5 columns); a longer tray (cards between the monsters): one column
            // per monster, in the tray's order, still drawn once the tray has fanned in.
            bool fromTray = tray != null && _formAllFromReveal && FormFits(tray.Data!.Cards.Count);
            _formTray = fromTray ? tray : null;
            _formWaitsForTray = _formAllFromReveal && tray == null;
            _formShowAt = tray != null && _formAllFromReveal ? tray.Cards.Select(x => x.SettleAt).DefaultIfEmpty(now).Max() : now;
            _formFanning = _formShowAt > now;
            var columns = new List<(uint code, int entry, int reveal)>();
            if (fromTray)
                foreach (var c in tray!.Cards)
                    columns.Add((c.Code, Enumerable.Range(0, form.Entries.Count).FirstOrDefault(j => form.Entries[j].RevealIndex == c.Index) is var j0
                        && j0 < form.Entries.Count && form.Entries[j0].RevealIndex == c.Index ? j0 : -1, c.Index));
            else
                for (int j = 0; j < form.Entries.Count; j++) columns.Add((form.Entries[j].Code, j, -1));
            int n = columns.Count;
            float r = TrayHalfWidth(n);
            var center = new Vector2(0, sign * (TrayTop + FormPanelBottom) / 2);
            // One container over the field (the pad's modal): the panel, the wing, the ghosts and the "Move here" slots.
            _formRoot = Ui.Stretched("SummonForm", TrayLayer, Vector2.zero, Vector2.one);
            _formRoot.gameObject.AddComponent<CanvasGroup>();
            var root = Ui.Placed("Panel", _formRoot, center, new Vector2(2 * r, FormPanelBottom - TrayTop));
            _formPanel = root;
            Ui.Image(root, FormFill).Paint(t => t.Tray).Edge(t => t.PaneEdge, EdgeSides.All & ~(sign < 0 ? EdgeSides.Bottom : EdgeSides.Top)); // blocks the hand under it (opaque: the hand doesn't show through)
            // The skirt: from the panel's edge to the field's edge (the hand's strip), sized in TickForm to the live field.
            _formSkirt = Ui.Placed("Skirt", _formRoot, Vector2.zero, Vector2.zero);
            _formSkirtSign = sign;
            _formSkirtWidth = 2 * r;
            _formSkirtFor = -1;
            Ui.Image(_formSkirt, FormFill).Paint(t => t.Tray).Edge(t => t.PaneEdge, EdgeSides.Left | EdgeSides.Right);
            Vector2 L(float x, float y) => new Vector2(x, sign * -y) - center; // y as written for seat 0 (negative down)
            var stripe = Ui.Placed("Stripe", root, L(0, -207.5f), new Vector2(2 * r, 3));
            Ui.Image(stripe, Ui.Hex("#4FA3FF")).raycastTarget = false;
            var head = Ui.Text(Ui.Placed("Header", root, L(0, -TrayHeadY), new Vector2(2 * r - 16, 24)),
                fromTray ? TrayHeader(p, tray!.Source, n, false) : TrayHeader(p, 0, n, true), TextRole.Small, Ui.Hex("#CCD4E6"));
            head.supportRichText = true;
            head.raycastTarget = false;
            Ui.OneLine(head, UiTheme.Floor);

            // Badges: 1..N in column order over the included monsters.
            var numbers = new Dictionary<int, int>();
            foreach (var col in columns) if (col.entry >= 0 && form.Entries[col.entry].Zone >= 0) numbers[col.entry] = numbers.Count + 1;
            bool noCount = DebugRevealMutant == "nocount";
            for (int i = 0; i < n; i++)
            {
                var (code, entry, reveal) = columns[i];
                float x = TrayCardX(i, n);
                var shown = new FormColumnShown { Code = code, Entry = entry };
                var e = entry >= 0 ? form.Entries[entry] : null;
                bool included = e != null && e.Zone >= 0;
                shown.Included = included;
                var info = _cards.Get(code);
                var field = new FieldCard { Code = code, Position = 0x1, Type = info?.Type ?? 0, Level = (info?.Level ?? 0) & 0xff, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0 };
                int entryIndex = entry;
                Action? click = e != null && form.IsSelection ? () => FormInclude(entryIndex) : null;
                var view = CardView.Create(root, L(x, -TrayCardY), CardView.FieldSize, field, info, p, info != null, ShowInfo, offField: true,
                    onClick: click, onRightClick: () => PinCard(info));
                view.name = $"FormCard{i}";
                shown.Card = (RectTransform)view.transform;
                if (e != null && form.IsSelection)
                {
                    FormTip(view.gameObject, "Summon or not",
                        "Click to choose whether this monster is summoned." + (FormWords().title.Contains("Graveyard") ? " The ones not chosen go to the Graveyard." : ""));
                }
                if (e != null && !included) view.gameObject.AddComponent<CanvasGroup>().alpha = 0.60f;
                // Tags: only what the engine predicts (it predicts no fate for a selection's candidates: a left-out monster
                // gets no tag); the `gytag` mutant brings back the invented "To GY".
                if (e != null && !included && DebugRevealMutant == "gytag") TrayTag(root, L(x, -TrayCardY), RevealFate.ToGraveyard, true, n, inForm: true);
                else if (fromTray && (e == null || !included) && tray!.Data!.Cards.FirstOrDefault(c => c.Index == reveal) is { Predicted: true } d && DebugRevealMutant != "notags")
                    TrayTag(root, L(x, -TrayCardY), d.Fate, true, n, inForm: true);
                if (included && numbers.TryGetValue(entry, out var number))
                {
                    shown.Badge = FormBadge(root, L(x - 43 + 14, -236 - 14), number.ToString());
                    shown.BadgeText = number.ToString();
                }
                var name = Ui.Text(Ui.Placed("Name", root, L(x, -374), new Vector2(112, 32)), info?.Name ?? "", TextRole.Caption, Ui.Hex("#E1E5F2"));
                Typography.Strong(name);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                name.verticalOverflow = VerticalWrapMode.Truncate;
                name.lineSpacing = 0.9f;
                name.raycastTarget = false;
                if (DebugRevealMutant != "cutnames") FitFormName(name); // (mutant: the box alone cuts it, with no "…")
                shown.Name = name.rectTransform;
                if (e != null)
                {
                    shown.Switch = FormSwitch(root, L(x, -414), entry, e, included, shown);
                    string chipText = !included ? "Not summoned" : _formMoving == entry ? "Choose a zone" : e.Zone is >= 0 and < 5 ? ZoneWords[e.Zone] : "";
                    shown.ChipText = chipText;
                    shown.Chip = FormChip(root, L(x, -458), entry, chipText, included, _formMoving == entry);
                }
                _formColumns.Add(shown);
            }

            // The Confirm wing at the bottom right.
            var wing = Ui.Placed("Wing", root, L(r + 110, -425), new Vector2(220, 106));
            _formWing = wing;
            Ui.Image(wing, TrayFill).Paint(t => t.Tray).Edge(t => t.PaneEdge, EdgeSides.All & ~EdgeSides.Left);
            if (form.IsSelection && !noCount)
            {
                int inc = form.Included;
                _formCounter = Ui.Text(Ui.Placed("Counter", root, L(r + 110, -386), new Vector2(200, 20)), $"{inc} of {form.Summon} chosen", TextRole.Small,
                    inc == form.Summon ? Ui.Hex("#7BD88F") : B.Text).Paint(t => t.Text);
                _formCounter.raycastTarget = false;
            }
            var problem = form.Problem;
            if (problem != null && !noCount)
            {
                _formReason = Ui.Text(Ui.Placed("Reason", root, L(r + 110, -407), new Vector2(200, 18)), problem, TextRole.Caption, Ui.Hex("#FF8A8A"));
                _formReason.raycastTarget = false;
                Ui.OneLine(_formReason, UiTheme.Floor);
            }
            bool enabled = problem == null || noCount;
            var ok = Ui.Placed("Confirm", root, L(r + 110, -447), new Vector2(200, 50));
            _formConfirm = ok;
            var okFill = Ui.Image(ok, enabled ? Ui.Hex("#2C5FB0") : B.ControlOff).Paint(t => t.ControlOff);
            var okEdge = okFill.gameObject.AddComponent<Outline>();
            okEdge.PaintEdge(t => t.OffEdge).effectColor = enabled ? Ui.Hex("#FFD24A") : B.OffEdge;
            okEdge.effectDistance = new Vector2(2, -2);
            var okText = Ui.Text(Ui.Stretched("Label", ok, Vector2.zero, Vector2.one), "Confirm", TextRole.Label, enabled ? B.Text : Ui.Hex("#8A93A6")).Paint(t => t.Text);
            okText.raycastTarget = false;
            Ui.Clickable(ok, FormConfirm, style: HoverStyle.Button);
            FormTip(ok.gameObject, "Confirm", enabled ? "Summon them as shown." : problem!);

            DrawGhosts(form);
            TickForm();
        }

        /// <summary>
        /// A tip on a part of the form. It goes above the panel: beside the pointer it hid the next column's switch, its chip or
        /// Confirm. With a move pending there is none: it would lie over the zones being chosen from, and the banner says what to click.
        /// </summary>
        private void FormTip(GameObject on, string title, string body)
        {
            if (_formMoving >= 0 && DebugRevealMutant != "movetip") return;
            var tip = on.AddComponent<TipOnHover>();
            tip.Clear = DebugRevealMutant == "tipover" ? null : _formPanel; // (mutant: beside the pointer again)
            tip.Title = title;
            tip.Body = body;
        }

        /// <summary>A column's name in its box: two lines at most, a longer one cut at a word with "…" (its size is the floor already).</summary>
        private static void FitFormName(Text name)
        {
            float width = name.rectTransform.rect.width;
            int size = Mathf.Max(UiTheme.Floor, name.fontSize);
            CardView.FitWords(name, width, size, size); // (a word wider than the column gets a hyphen, not a letter on its own line)
            name.resizeTextForBestFit = false;
            name.fontSize = size;
            name.verticalOverflow = VerticalWrapMode.Overflow; // two lines as measured: rounding never drops the second
            float two = CardView.TextHeight(name, "Ag\nAg", size, width) + 0.5f;
            bool Fits(string s) => CardView.TextHeight(name, s, size, width) <= two;
            if (Fits(name.text)) return;
            var full = name.text;
            int n = full.Length;
            while (n > 1 && !Fits(full.Substring(0, n).TrimEnd() + "…")) n--;
            int word = full.LastIndexOfAny(new[] { ' ', '\n' }, n < full.Length ? n : n - 1);
            if (word > n / 2) n = word;
            name.text = full.Substring(0, n).TrimEnd(' ', '\n', ',', '-', ':') + "…";
        }

        private RectTransform FormBadge(RectTransform parent, Vector2 at, string number)
        {
            var badge = Ui.Placed("Badge", parent, at, new Vector2(28, 28));
            var disc = badge.gameObject.AddComponent<RawImage>();
            disc.texture = Icons.Round;
            disc.Paint(t => t.Disc).color = B.Disc;
            disc.raycastTarget = false;
            var edge = disc.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(1, 1, 1, 0.9f);
            edge.effectDistance = new Vector2(2, -2);
            var t = Typography.Strong(Ui.Text(badge, number, TextRole.Small, B.Text).Paint(t => t.Text));
            t.raycastTarget = false;
            return badge;
        }

        private RectTransform FormSwitch(RectTransform root, Vector2 at, int entry, SummonEntry e, bool included, FormColumnShown shown)
        {
            var box = Ui.Placed("Switch", root, at, new Vector2(120, 40));
            var bits = Enumerable.Range(0, 4).Select(b => 1u << b).Where(b => (e.Positions & b) != 0).ToList();
            if (bits.Count < 2)
            {
                // A token (JAK-129): the core asks nothing, and the position it lands in is known.
                bool lands = bits.Count == 0 && e.LandsIn != 0 && DebugRevealMutant != "uprighttokens"; // (mutant: "Card decides", in Attack)
                string word = lands ? PositionWord(e.LandsIn) : bits.Count == 0 ? "Card decides" : PositionWord(bits[0]);
                var label = Ui.Text(box, word, TextRole.Caption, Ui.Hex("#9EABC4"));
                Typography.Strong(label);
                shown.Selected = word;
                if (bits.Count == 0)
                {
                    label.raycastTarget = DebugRevealMutant != "deadtip"; // the box has nothing else for the pointer to meet (mutant: the tip never opens)
                    FormTip(box.gameObject, "Position", "This card's effect decides the position.");
                }
                return box;
            }
            if (bits.Count > 2)
            {
                // One button stepping through the offered positions.
                var order = new[] { 0x1u, 0x8u, 0x4u, 0x2u }.Where(b => bits.Contains(b)).ToList();
                var word = PositionWord(e.Position);
                shown.Selected = word;
                Ui.Image(box, included ? B.ControlOn : B.ControlOff).Paint(t => included ? t.ControlOn : t.ControlOff)
                    .Edge(t => included ? Color.clear : t.ControlEdge);
                Typography.Strong(Ui.Text(box, $"‹ {word} ›", TextRole.Caption, included ? B.Text : Ui.Hex("#8A93A6")).Paint(t => t.Text)).raycastTarget = false;
                var next = order[(order.IndexOf(e.Position) + 1) % order.Count];
                if (included) Ui.Clickable(box, () => FormSetPosition(entry, next), style: HoverStyle.Button);
                shown.Segments.Add((box, next));
                return box;
            }
            for (int s = 0; s < 2; s++)
            {
                uint pos = bits[s];
                bool on = e.Position == pos;
                var seg = Ui.Placed(PositionWord(pos), box, new Vector2(s == 0 ? -30.5f : 30.5f, 0), new Vector2(59, 40));
                Ui.Image(seg, on && included ? B.ControlOn : B.ControlOff).Paint(t => on && included ? t.ControlOn : t.ControlOff)
                    .Edge(t => on && included ? Color.clear : t.ControlEdge);
                if (on && included) Ui.Image(Ui.Placed("Bar", seg, new Vector2(0, 18.5f), new Vector2(59, 3)), Color.white).raycastTarget = false;
                var icon = Ui.Placed("Icon", seg, new Vector2(0, 8), new Vector2(16, 16)).gameObject.AddComponent<RawImage>();
                icon.texture = Icons.For(PositionIcon(pos));
                icon.raycastTarget = false;
                var word = Ui.Text(Ui.Placed("Word", seg, new Vector2(0, -9), new Vector2(59, 20)), PositionWord(pos), TextRole.Caption, on && included ? B.Text : Ui.Hex("#8A93A6")).Paint(t => t.Text);
                Typography.Strong(word);
                word.raycastTarget = false;
                if (on) shown.Selected = PositionWord(pos);
                if (included) Ui.Clickable(seg, () => FormSetPosition(entry, pos), style: HoverStyle.Button);
                FormTip(seg.gameObject, "Position", (e.Positions & 0x4) != 0 && (e.Positions & 0x8) == 0
                    ? "Attack: face-up in Attack Position. Defense: face-up in Defense Position."
                    : "Attack: face-up in Attack Position. Set: face-down in Defense Position.");
                shown.Segments.Add((seg, pos));
            }
            return box;
        }

        private RectTransform FormChip(RectTransform root, Vector2 at, int entry, string words, bool included, bool moving)
        {
            var chip = Ui.Placed("Chip", root, at, new Vector2(120, 32));
            Ui.Image(chip, moving ? new Color(PlaceGold.r, PlaceGold.g, PlaceGold.b, 0.75f) : included ? B.ControlOff : B.ControlFaint.WithAlpha(0.6f)).Paint(t => included ? t.ControlOff : t.ControlFaint)
                .Edge(t => included && !moving ? t.ControlEdge : Color.clear);
            var t = Typography.Strong(Ui.Text(chip, words, TextRole.Caption, moving ? TagInk : included ? Ui.Hex("#E1E5F2") : Ui.Hex("#8A93A6")));
            t.raycastTarget = false;
            if (!included) return chip;
            Ui.Clickable(chip, () => FormChipClicked(entry), style: HoverStyle.Button);
            FormTip(chip.gameObject, "Zone", "Click, then click a free zone to move this monster there. Click another number to swap.");
            return chip;
        }

        private void DrawGhosts(SummonForm form)
        {
            int p = form.Player;
            var held = new HashSet<int>(form.Entries.Where(e => e.Zone >= 0).Select(e => e.Zone));
            var numbers = new Dictionary<int, int>();
            foreach (var col in _formColumns) if (col.Entry >= 0 && col.BadgeText.Length > 0) numbers[col.Entry] = int.Parse(col.BadgeText);
            for (int j = 0; j < form.Entries.Count; j++)
            {
                var e = form.Entries[j];
                if (e.Zone < 0) continue;
                var info = _cards.Get(e.Code);
                uint pos = e.Position != 0 ? e.Position : e.LandsIn != 0 && DebugRevealMutant != "uprighttokens" ? e.LandsIn : 0x1u;
                var field = new FieldCard { Code = e.Code, Position = pos, Type = info?.Type ?? 0, Level = (info?.Level ?? 0) & 0xff, Attack = info?.Attack ?? 0, Defense = info?.Defense ?? 0 };
                int zone = e.Zone;
                // Large stats are for cards on the field (design note, decision 8): a ghost is a preview, so it is drawn without the
                // stat plate (as Board display with Large stats off; everything else as set, so Classic draws it as before).
                var noPlate = BoardDisplay.Current;
                noPlate.LargeStats = DebugStage1Mutant == "ghostplate" && noPlate.LargeStats; // (the check's mutant: ghosts wear the plate)
                CardView view;
                using (BoardDisplay.As(noPlate))
                    view = CardView.Create(_formRoot!, MonsterZone(p, zone), CardView.FieldSize, field, info, p, true, ShowInfo,
                        onClick: () => FormZoneClicked(zone), flip: p == 1);
                view.name = $"Ghost{zone}";
                var rt = (RectTransform)view.transform;
                var ghostGroup = view.gameObject.AddComponent<CanvasGroup>();
                ghostGroup.alpha = 0.55f;
                _ghostGroups.Add((ghostGroup, zone));
                var frame = Ui.Placed("GhostFrame", rt, Vector2.zero, CardView.FieldSize);
                var img = Ui.Image(frame, Color.clear);
                img.raycastTarget = false;
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = PlaceGold;
                o.effectDistance = new Vector2(2, -2);
                if (numbers.TryGetValue(j, out var num))
                {
                    var b = FormBadge(_formRoot!, MonsterZone(p, zone) + new Vector2(-43 + 14, 60 - 14), num.ToString());
                    b.name = $"GhostBadge{zone}";
                    _formGhosts.Add(b);
                }
                _formGhosts.Add(rt);
                if (_formMoving >= 0 && _formMoving != j) _formGhosts.Add(GhostWord(rt, "Swap", zone));
            }
            if (_formMoving < 0) return;
            foreach (var zone in form.FreeZones)
            {
                if (held.Contains(zone)) continue;
                int z = zone;
                var slot = Ui.Placed($"MoveHere{zone}", _formRoot!, MonsterZone(p, zone), CardView.FieldSize);
                var glow = Ui.Image(slot, new Color(PlaceGold.r, PlaceGold.g, PlaceGold.b, 0.75f));
                var outline = glow.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(PlaceGold.r, PlaceGold.g, PlaceGold.b, 0.95f);
                outline.effectDistance = new Vector2(3, -3);
                Typography.Strong(Ui.Text(Ui.Stretched("Label", slot, Vector2.zero, Vector2.one), "Move\nhere", TextRole.Small, TagInk)).raycastTarget = false;
                Ui.Clickable(slot, () => FormZoneClicked(z));
                _formGhosts.Add(slot);
            }
        }

        /// <summary>
        /// A word on a ghost, upright and at full strength (beside the dimmed card, as its badge is), in the card's middle: between
        /// its name (which ends 7 above the centre) and its ATK/DEF line (from 37 below it). A set card has neither: its centre,
        /// or just above its label (Set card labels).
        /// </summary>
        private RectTransform GhostWord(RectTransform card, string words, int zone)
        {
            if (DebugRevealMutant == "lowswap") // (mutant: a part of the card, over its ATK/DEF line)
            {
                var low = Ui.Placed($"SwapTag{zone}", card, new Vector2(0, -60 + 15), new Vector2(60, 22));
                Ui.Image(low, PlaceGold).raycastTarget = false;
                Typography.Strong(Ui.Text(low, words, TextRole.Caption, TagInk)).raycastTarget = false;
                return low;
            }
            bool faceUp = card.Find("Face/Art") != null, sideways = Mathf.Abs(Mathf.DeltaAngle(card.localEulerAngles.z, 0)) is > 45 and < 135;
            Vector2 at = card.anchoredPosition;
            if (faceUp) at += (Vector2)(card.localRotation * ((card.Find("Face/Art").localRotation * new Vector3(0, -15, 0))));
            else if (card.Find("SetLabel") is RectTransform label)
            {
                var corners = new Vector3[4];
                label.GetWorldCorners(corners);
                float top = corners.Max(c => _formRoot!.InverseTransformPoint(c).y), y = _formRoot!.InverseTransformPoint(card.position).y;
                at += new Vector2(0, Mathf.Max(0, top + 3 + 11 - y));
            }
            // On a card lying on its side the free band runs up the screen, 42 wide.
            var tag = Ui.Placed($"SwapTag{zone}", _formRoot!, at, new Vector2(faceUp && sideways ? 40 : 60, 22));
            Ui.Image(tag, PlaceGold).raycastTarget = false;
            var text = Typography.Strong(Ui.Text(tag, words, TextRole.Caption, TagInk));
            text.raycastTarget = false;
            Ui.OneLine(text, UiTheme.Floor);
            return tag;
        }

        /// <summary>Each frame (from TickTrays): the form hides with Check Field or the banner's ▼; the moving ghost pulses.</summary>
        private RectTransform? _formSkirt;
        private float _formSkirtSign, _formSkirtWidth, _formSkirtFor = -1;

        /// <summary>Checks only: the skirt under the form's panel (null without a form).</summary>
        public RectTransform? DebugFormSkirt => _formSkirt;

        private void TickForm()
        {
            if (_formRoot == null) return;
            // Drawn before its tray was (the prompt and the reveal in one frame): drawn again over the tray, in the tray's order.
            if (_formWaitsForTray && _form != null && !_formDone)
            {
                float now = Time.unscaledTime;
                bool trayUp = false;
                foreach (var t in _shownTrays) if (t.Player == _form.Player && t.Data != null && t.GoneAt < 0 && now >= t.ShowAt) { trayUp = true; break; }
                if (trayUp)
                {
                    DrawForm();
                    if (_formRoot == null) return;
                }
            }
            float edge = _field.rect.height / 2;
            if (_formSkirt != null && !Mathf.Approximately(edge, _formSkirtFor))
            {
                _formSkirtFor = edge;
                float h = Mathf.Max(0, edge - FormPanelBottom);
                _formSkirt.sizeDelta = new Vector2(_formSkirtWidth, h);
                _formSkirt.anchoredPosition = new Vector2(0, _formSkirtSign * (FormPanelBottom + h / 2));
            }
            // A card's menu opened while the tray fanned in goes as the form comes up: it lay over the form (its card is under the
            // panel) and took the first click on Confirm.
            if (_formFanning && Time.unscaledTime >= _formShowAt)
            {
                _formFanning = false;
                if (DebugRevealMutant != "menustays") CloseActionMenu();
            }
            bool hide = CheckingField || Dialogs.Hidden || Time.unscaledTime < _formShowAt;
            var g = _formRoot.GetComponent<CanvasGroup>();
            g.alpha = hide ? 0 : 1;
            g.blocksRaycasts = !hide;
            float pulse = FxSettings.ReducedMotion ? 0.85f : 0.6f + 0.25f * Mathf.Sin(Time.unscaledTime * 2 * Mathf.PI * 1.2f);
            int movingZone = _form != null && _formMoving >= 0 ? _form.Entries[_formMoving].Zone : -99;
            foreach (var (cg, zone) in _ghostGroups)
                if (cg != null) cg.alpha = zone == movingZone ? pulse : 0.55f;
        }

        // ---- The form's inputs (mouse, Cursor style and the pad all land here) ----------------------

        private void FormRedraw()
        {
            DrawForm();
            Dialogs.Show(_formSet); // the banner's words follow (title, status)
        }

        private void FormSetPosition(int entry, uint position)
        {
            if (_form == null || _formDone) return;
            if ((_form.Entries[entry].Positions & position) == 0) return;
            if (DebugRevealMutant == "p:noflip" && ControllerSupport.Instance != null && ControllerSupport.Instance.IsActive) return; // (mutant: the pad's A doesn't flip)
            _form.SetPosition(entry, position);
            FormRedraw();
        }

        private void FormInclude(int entry)
        {
            if (_form == null || _formDone || !_form.IsSelection) return;
            _form.SetIncluded(entry, _form.Entries[entry].Zone < 0);
            _formMoving = -1;
            FormRedraw();
        }

        private void FormChipClicked(int entry)
        {
            if (_form == null || _formDone || _form.Entries[entry].Zone < 0) return;
            if (_formMoving == entry) _formMoving = -1;
            else if (_formMoving >= 0) { _form.MoveTo(_formMoving, _form.Entries[entry].Zone); _formMoving = -1; }
            else _formMoving = entry;
            FormRedraw();
        }

        private void FormZoneClicked(int zone)
        {
            if (_form == null || _formDone) return;
            int holder = -1;
            for (int j = 0; j < _form.Entries.Count; j++) if (_form.Entries[j].Zone == zone) holder = j;
            if (_formMoving < 0) { if (holder >= 0) _formMoving = holder; }
            else if (holder == _formMoving) _formMoving = -1;
            else if (_form.FreeZones.Contains(zone)) { _form.MoveTo(_formMoving, zone); _formMoving = -1; }
            FormRedraw();
        }

        /// <summary>Esc, right click or the pad's B: a pending move is cancelled. True if there was one.</summary>
        public bool FormCancelMove()
        {
            if (!FormLive || _formMoving < 0) return false;
            _formMoving = -1;
            FormRedraw();
            return true;
        }

        private void FormConfirm()
        {
            var form = _form;
            bool stays = DebugRevealMutant == "twoconfirms"; // (mutant: the form stays open to a second Confirm)
            if (form == null || _formDone && !stays) return;
            if (DebugRevealMutant == "ignoreform")
                for (int j = 0; j < form.Entries.Count && j < form.FreeZones.Count; j++)
                {
                    if (form.Entries[j].Positions != 0) form.SetPosition(j, SummonForm.DefaultPosition(form.Entries[j].Positions)); // (0: the card decides)
                    if (form.Entries[j].Zone >= 0) form.MoveTo(j, form.FreeZones[j]);
                }
            if (form.Problem != null) { Sounds.Play("deny", 0.6f, 1f, ui: true); return; }
            SummonPlan plan;
            try { plan = form.BuildPlan(); }
            catch (InvalidOperationException) { return; }
            var set = _formSet!;
            _formDone = true;
            if (!stays) DestroyForm();
            Dialogs.Show(null);
            FormConfirmed?.Invoke(set, plan);
        }

        // ---- The pad (Highlight style; BoardView.Pad) ----------------------------------------------------

        /// <summary>The pad's modal while the form is up (null otherwise or while hidden to look at the board).</summary>
        private RectTransform? FormPadModal =>
            (DebugRevealMutant == "p:blindconfirm" ? FormShown && !Dialogs.Hidden : FormLive) && _formRoot != null && _formRoot.gameObject.activeInHierarchy ? _formRoot : null;

        /// <summary>Where the frame starts: the first monster's switch (A there flips it), else its chip; in N of M its card.</summary>
        private RectTransform? FormPadStart()
        {
            var col = _formColumns.FirstOrDefault(c => c.Entry >= 0);
            if (col == null) return _formConfirm;
            if (_form != null && _form.IsSelection) return col.Card;
            var other = col.Segments.FirstOrDefault(sg => PositionWord(sg.position) != col.Selected || col.Segments.Count == 1);
            return other.seg != null ? other.seg : col.Chip ?? _formConfirm;
        }

        /// <summary>X: Confirm (disabled: the deny sound). True: the press is taken. Start is pause, never Confirm (decision 12).</summary>
        private bool FormPadConfirm()
        {
            if (DebugRevealMutant == "p:noconfirm") return false;
            // Only a form the player can see: during the fan, Check Field or the ▼, X does what it does today.
            if (DebugRevealMutant == "p:blindconfirm" ? !FormShown : !FormLive) return false;
            FormConfirm();
            return true;
        }

        // ---- For checks --------------------------------------------------------------------------

        public IReadOnlyList<FormColumnShown> DebugFormColumns => _formColumns;
        public RectTransform? DebugFormPanel => _formPanel;
        public RectTransform? DebugFormRoot => _formRoot;
        public RectTransform? DebugFormWing => _formWing;
        public RectTransform? DebugFormConfirmButton => _formConfirm;
        public string DebugFormCounter => _formCounter != null ? _formCounter.text : "";
        public string DebugFormReason => _formReason != null ? _formReason.text : "";
        public bool DebugFormConfirmEnabled => _form != null && (_form.Problem == null || DebugRevealMutant == "nocount");
        public IEnumerable<RectTransform> DebugFormGhosts => _formGhosts.Where(g => g != null);

        /// <summary>For checks: the same inputs a click gives.</summary>
        public void DebugFormSetPosition(int entry, uint position) => FormSetPosition(entry, position);
        public void DebugFormInclude(int entry) => FormInclude(entry);
        public void DebugFormChip(int entry) => FormChipClicked(entry);
        public void DebugFormZone(int zone) => FormZoneClicked(zone);
        public void DebugFormConfirm() => FormConfirm();

        /// <summary>For F5: every monster's code made wrong (as the engine's `wrongcode`), so the plan must drop at its first step.</summary>
        public void DebugFormTamper()
        {
            if (_form == null) return;
            foreach (var e in _form.Entries) e.Code ^= 1;
        }
    }
}

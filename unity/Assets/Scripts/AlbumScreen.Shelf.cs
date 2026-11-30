using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The Front tab's slabs (JAK-40; ALBUM-NEXT-UI sections 3-5, ALBUM-NEXT-ART sections 2-3): the Champion's shelf (two
    /// pages of lit stands, 5 + 5, drawn as max(5, min(10, slabs)); a stand's base shows its brass plate, Odile's pick tag
    /// or the card's name), the slab case pages (4 wells a page, only for slabs not on a stand), Odile's ledger in the
    /// docked panel's header on those spreads, the stand's panel buttons and the Choose plate menu. Every slab here is a
    /// pooled <see cref="SlabView.SlabPocket"/> (12 per holder kind, never destroyed) sharing one static glass; the
    /// cursor's slab gets the one live glass. Everything is free: no stand, plate or case page is bought.
    /// </summary>
    public sealed partial class AlbumScreen
    {
        private sealed class StandView
        {
            public RectTransform Root = null!, Chips = null!;
            public SlabView.SlabPocket Slab = null!;
            /// <summary>The slab card's cover key for the arrival sweep (the Album's reserved range).</summary>
            public uint Key;
            public GameObject Pool = null!, Dust = null!, Plate = null!, NameOnly = null!, Pick = null!, Target = null!;
            public Text PlateLine1 = null!, PlateLine2 = null!, PlateName = null!, Name = null!, PickName = null!;
            public int Stand = -1;
        }

        private sealed class ShelfPart
        {
            public RectTransform Root = null!;
            public readonly StandView[] Stands = new StandView[5];
            public GameObject Board0 = null!, Board1 = null!;
            public int First, Count;
        }

        private sealed class WellView
        {
            public RectTransform Root = null!, Chips = null!;
            public SlabView.SlabPocket Slab = null!;
            public uint Key;
            public GameObject Fill = null!;
            public Text LipLeft = null!, LipRight = null!;
            public int Index = -1;
        }

        private sealed class CasePart
        {
            public RectTransform Root = null!;
            public readonly WellView[] Wells = new WellView[4];
        }

        private static readonly Color Brass = Ui.Hex("#B8862B"), BrassLight = Ui.Hex("#E6C474"), BrassDark = Ui.Hex("#7A5A1E");

        // ---- The shelf --------------------------------------------------------------------------------------------------

        private ShelfPart MakeShelf(RectTransform parent)
        {
            var part = new ShelfPart { Root = Ui.Box(parent, 0, 0, 502, 702) };
            part.Root.name = "Shelf";
            GameObject Board(float y)
            {
                var board = Ui.Box(part.Root, 8, y, 486, 18);
                Ui.Image(board, AlbumLook.Wood).raycastTarget = false;
                Ui.Image(Ui.Box(board, 0, 0, 486, 2), Color.Lerp(AlbumLook.Wood, Color.white, 0.25f)).raycastTarget = false;
                Ui.Image(Ui.Box(board, 0, 18, 486, 6), UiTheme.Current.Scrim.WithAlpha(0.35f)).raycastTarget = false;
                return board.gameObject;
            }
            part.Board0 = Board(290);
            part.Board1 = Board(634);
            for (int k = 0; k < 5; k++) part.Stands[k] = MakeStand(part.Root);
            return part;
        }

        private StandView MakeStand(RectTransform parent)
        {
            var T = UiTheme.Current;
            var v = new StandView { Root = Ui.Box(parent, 0, 0, 152, 262) };
            v.Root.name = "Stand";
            var pool = Ui.Box(v.Root, -46, -40, 244, 244).gameObject.AddComponent<RawImage>();
            pool.texture = PoolTexture;
            pool.color = AlbumLook.Pool.WithAlpha(0.12f);
            pool.raycastTarget = false;
            v.Pool = pool.gameObject;
            v.Dust = Dashed(v.Root, 0, 0, 152, 222, T.TextDim.WithAlpha(0.25f), 1).gameObject;
            v.Slab = SlabView.Pocketed(v.Root, new Vector2(0, 20), SlabView.Size.Shelf);
            v.Key = CardFoil.AlbumKeys | (uint)_pocketKeys++;
            // The clear acrylic base: a veil, a lit top edge, a darker front face.
            var stand = Ui.Box(v.Root, -4, 222, 160, 40);
            Ui.Image(stand, T.Text.WithAlpha(0.06f)).raycastTarget = false;
            Ui.Image(Ui.Box(stand, 0, 0, 160, 1), T.Text.WithAlpha(0.32f)).raycastTarget = false;
            Ui.Image(Ui.Box(stand, 0, 18, 160, 22), T.Scrim.WithAlpha(0.22f)).raycastTarget = false;
            // The brass plate: two engraved lines (or the name alone, on two lines).
            var plate = Ui.Box(stand, 5, 3, 150, 34);
            plate.name = "Plate";
            Ui.Image(plate, Brass).raycastTarget = false;
            Ui.Image(Ui.Box(plate, 0, 0, 150, 1), BrassLight).raycastTarget = false;
            Ui.Image(Ui.Box(plate, 0, 33, 150, 1), BrassDark).raycastTarget = false;
            Text Engraved(float y, float h)
            {
                var t = Line(plate, 6, y, 138, h, "", TextRole.Caption, AlbumLook.Engraved, TextAnchor.MiddleCenter, strong: true);
                var light = t.gameObject.AddComponent<Shadow>();
                light.effectColor = new Color(1, 1, 1, 0.3f);
                light.effectDistance = new Vector2(0, -1);
                return t;
            }
            v.PlateLine1 = Engraved(1, 16);
            v.PlateLine2 = Engraved(17, 16);
            v.PlateName = Engraved(1, 32);
            v.Plate = plate.gameObject;
            v.Name = Line(stand, 5, 12, 150, 16, "", TextRole.Caption, T.TextSoft, TextAnchor.MiddleCenter);
            v.NameOnly = v.Name.gameObject;
            var chip = Ui.Box(stand, 34, 3, 92, 18);
            Ui.Image(chip, AlbumLook.OdileInk).raycastTarget = false;
            var chipText = Ui.Text(chip, "ODILE'S PICK", TextRole.Caption, T.Text);
            Typography.Strong(chipText);
            chipText.verticalOverflow = VerticalWrapMode.Overflow;
            chipText.horizontalOverflow = HorizontalWrapMode.Overflow;
            v.PickName = Line(stand, 5, 21, 150, 16, "", TextRole.Caption, T.TextSoft, TextAnchor.MiddleCenter);
            v.Pick = chip.gameObject;
            v.Chips = Ui.Box(v.Root, 6, 6, 140, 18);
            var target = Dashed(v.Root, -4, -4, 160, 270, T.Gold.WithAlpha(0.8f), 2);
            target.name = "StandTarget";
            v.Target = target.gameObject;
            var view = v;
            Ui.Clickable(v.Root, () => ClickFrontStop(StopStand + view.Stand));
            return v;
        }

        /// <summary>A shelf page: shelf A's 5 stands (dust where no slab), or shelf B's stands that hold a slab, rows of 3 then 2, centred.</summary>
        private void BindShelf(ShelfPart part, int first)
        {
            int count = first == 0 ? AlbumFront.MinStandsDrawn : Math.Max(0, Math.Min(AlbumFront.Stands, _fStandsDrawn) - AlbumFront.MinStandsDrawn);
            part.First = first;
            part.Count = count;
            int row0 = Math.Min(3, count), row1 = count - row0;
            float[] Xs(int n) => n >= 3 ? new float[] { 11, 175, 339 } : n == 2 ? new float[] { 93, 257 } : new float[] { 175 };
            for (int k = 0; k < 5; k++)
            {
                var v = part.Stands[k];
                if (k >= count)
                {
                    v.Stand = -1;
                    SlabView.Bind(v.Slab, null, null, "");
                    v.Root.gameObject.SetActive(false);
                    continue;
                }
                int r = k < 3 ? 0 : 1, col = r == 0 ? k : k - 3;
                v.Root.anchoredPosition = new Vector2(Xs(r == 0 ? row0 : row1)[col], r == 0 ? -28 : -372);
                v.Root.gameObject.SetActive(true);
                BindStand(v, first + k);
            }
            part.Board0.SetActive(row0 > 0);
            part.Board1.SetActive(row1 > 0);
        }

        private void BindStand(StandView v, int stand)
        {
            var T = UiTheme.Current;
            v.Stand = stand;
            var sc = Stand(stand);
            var copy = sc?.Copy;
            var info = copy != null ? Info(copy.Code) : null;
            if (!ReferenceEquals(v.Slab.Copy, copy)) CardFoil.Prizes.Remove(v.Key);
            SlabView.Bind(v.Slab, copy, info, copy?.Set ?? "", v.Key);
            v.Slab.Group.alpha = sc?.AtDesk == true ? 0.55f : 1;
            v.Dust.SetActive(copy == null);
            v.Pool.SetActive(true);
            Clear(v.Chips);
            var name = copy != null ? info?.Name ?? NameOf(copy.Code) : "";
            bool plated = copy != null && !sc!.Pick && Profile.Plates.ContainsKey(copy.Id);
            v.Plate.SetActive(plated);
            v.Pick.SetActive(copy != null && sc!.Pick);
            v.NameOnly.SetActive(copy != null && !sc!.Pick && !plated);
            v.PickName.gameObject.SetActive(copy != null && sc!.Pick);
            if (plated)
            {
                var line2 = AlbumFront.PlateLine(Profile, copy!);
                v.PlateLine1.gameObject.SetActive(line2.Length > 0);
                v.PlateLine2.gameObject.SetActive(line2.Length > 0);
                v.PlateName.gameObject.SetActive(line2.Length == 0);
                SetLine(v.PlateLine1, name);
                SetLine(v.PlateLine2, line2);
                v.PlateName.text = name;
                FitLines(v.PlateName);
            }
            SetLine(v.Name, name);
            SetLine(v.PickName, name);
            if (copy != null)
            {
                var chips = new List<(string, Color, Color)>();
                if (sc!.AtDesk) chips.Add(("AT DESK", T.WarnBar, T.Warn));
                if (copy.Id > Profile.AlbumLastSeen) chips.Add(("NEW", AlbumLook.NewTag, T.Text));
                Chips(v.Chips, chips, 140);
            }
            v.Target.SetActive(_placing != null && _placeStand);
            v.Target.transform.SetAsLastSibling();
        }

        /// <summary>A one-line text's words again, at its role's size, cut with "…" at the floor.</summary>
        private static void SetLine(Text t, string text)
        {
            t.text = text;
            t.fontSize = UiTheme.Size(TextRole.Caption);
            Ui.OneLine(t, UiTheme.Floor);
        }

        private IEnumerable<(int stand, RectTransform rt)> ShelfStops(ShelfPart part)
        {
            for (int k = 0; k < part.Count; k++) yield return (part.First + k, part.Stands[k].Root);
        }

        // ---- The slab case ----------------------------------------------------------------------------------------------

        private CasePart MakeCase(RectTransform parent)
        {
            var T = UiTheme.Current;
            var part = new CasePart { Root = Ui.Box(parent, 0, 0, 502, 702) };
            part.Root.name = "Case";
            for (int i = 0; i < 4; i++)
            {
                var w = new WellView { Root = Ui.Box(part.Root, 4 + 249 * (i % 2), 4 + 349 * (i / 2), 245, 345) };
                w.Root.name = "Well";
                var fill = Ui.Box(w.Root, 0, 0, 245, 345);
                Ui.Image(fill, T.Text.WithAlpha(0.035f)).raycastTarget = false;
                Stitch(fill, 245, 345, T.Text.WithAlpha(0.12f), 0);
                w.Fill = fill.gameObject;
                Notch(w.Root, 245);
                // The case at (13, 6, 218, 318) in the well: its centre from the well's.
                w.Slab = SlabView.Pocketed(w.Root, new Vector2(13 + 109 - 122.5f, 172.5f - (6 + 159)), SlabView.Size.Case);
                w.Key = CardFoil.AlbumKeys | (uint)_pocketKeys++;
                w.LipLeft = Line(w.Root, 13, 326, 218, 17, "", TextRole.Caption, T.Text);
                w.LipRight = Line(w.Root, 13, 326, 218, 17, "", TextRole.Caption, T.Gold, TextAnchor.MiddleRight);
                w.Chips = Ui.Box(w.Root, 19, 12, 200, 18);
                var view = w;
                Ui.Clickable(w.Root, () => ClickFrontStop(StopWell + view.Index));
                part.Wells[i] = w;
            }
            return part;
        }

        /// <summary>A case page: slabs <paramref name="page"/>*4 to +3 in Odile's order; the last page's unused wells show their mouth only.</summary>
        private void BindCase(CasePart part, int page)
        {
            var T = UiTheme.Current;
            for (int i = 0; i < 4; i++)
            {
                var w = part.Wells[i];
                int at = page * 4 + i;
                var copy = at < _fCase.Count ? _fCase[at] : null;
                w.Index = copy != null ? at : -1;
                var info = copy != null ? Info(copy.Code) : null;
                if (!ReferenceEquals(w.Slab.Copy, copy)) CardFoil.Prizes.Remove(w.Key); // another slab here: the last one's sweep ends
                SlabView.Bind(w.Slab, copy, info, copy?.Set ?? "", w.Key);
                w.Fill.SetActive(copy != null);
                Clear(w.Chips);
                if (copy == null) { w.LipLeft.text = w.LipRight.text = ""; continue; }
                w.Slab.Group.alpha = copy.AtDesk ? 0.55f : 1;
                int g = copy.IsSlab ? copy.Slab : copy.Floor;
                w.LipLeft.text = $"<color={Grades.Color(g)}>{Grades.Glyph(g)} Grade {g}</color>";
                w.LipRight.text = $"{Collection.Value(copy):N0} DP";
                Ui.OneLine(w.LipLeft, UiTheme.Floor);
                Ui.OneLine(w.LipRight, UiTheme.Floor);
                var chips = new List<(string, Color, Color)>();
                if (copy.AtDesk) chips.Add(("AT DESK", T.WarnBar, T.Warn));
                if (copy.Id > Profile.AlbumLastSeen) chips.Add(("NEW", AlbumLook.NewTag, T.Text));
                Chips(w.Chips, chips, 200);
                w.Chips.SetAsLastSibling();
            }
        }

        // ---- The live glass: on the cursor's slab only -------------------------------------------------------------------

        private SlabView.SlabPocket? _live;

        private void LiveSlab(SlabView.SlabPocket? p)
        {
            if (_live == p && (p == null || p.Live || p.Copy == null)) return;
            if (_live != null && _live != p) SlabView.SetLive(_live, false);
            _live = p;
            if (p != null) SlabView.SetLive(p, true);
        }

        private void UpdateLiveSlab()
        {
            SlabView.SlabPocket? slab = null;
            if (_tab == Tab.Front && !_fTurning && _fL != null)
            {
                var rt = _fStops.FirstOrDefault(s => s.code == _fCursor).rt;
                if (rt != null)
                    foreach (var h in new[] { _fL, _fR })
                    {
                        if (h.Shelf != null) foreach (var v in h.Shelf.Stands) if (v.Root == rt) slab = v.Slab;
                        if (h.Case != null) foreach (var w in h.Case.Wells) if (w.Root == rt) slab = w.Slab;
                    }
            }
            LiveSlab(slab?.Copy != null ? slab : null);
        }

        // ---- Odile's ledger: the panel's header on shelf and case spreads (UI doc 5) ------------------------------------

        private void LedgerHeader()
        {
            var T = UiTheme.Current;
            var head = Ui.Box(_panel, 0, 0, 780, 96);
            head.name = "Ledger";
            Ui.Image(head, T.PanelDeep).raycastTarget = false;
            Line(head, 20, 8, 400, 20, "ODILE'S LEDGER", TextRole.Caption, T.Caption);
            var slabs = Collection.All.Where(c => c.IsSlab).ToList();
            if (slabs.Count == 0)
            {
                Line(head, 20, 30, 560, 26, "No slabs yet.", TextRole.Body, T.Text);
                Line(head, 20, 58, 560, 22, "Send a card to the Grading Desk and it comes back in a slab, graded.", TextRole.Small, T.TextMuted);
                return;
            }
            int best = slabs.Max(c => c.Slab), worth = slabs.Sum(Collection.Value);
            Line(head, 20, 30, 560, 26, $"{slabs.Count} slab{(slabs.Count == 1 ? "" : "s")} · Best grade: {Grades.Word(best)}", TextRole.Body, T.Text);
            var desk = _fStands.Where(s => s.Copy != null && s.AtDesk).Select(s => s.Copy!).ToList();
            var deskWords = desk.Count > 0 ? $" · At the desk: {desk.Count} · back in {Ago(desk.Min(c => GradingDesk.DuelsLeft(Profile, c)), "duel")}" : "";
            Line(head, 20, 58, 560, 22, $"The case's worth: {worth:N0} DP (Odile's estimate){deskWords}", TextRole.Small, T.TextMuted);
            // Ten bars, grades 1 to 10 left to right; the best grade in gold.
            int most = Math.Max(1, Enumerable.Range(1, 10).Max(g => slabs.Count(c => c.Slab == g)));
            for (int g = 1; g <= 10; g++)
            {
                int n = slabs.Count(c => c.Slab == g);
                var track = Ui.Box(head, 600 + 16 * (g - 1), 10, 12, 48);
                Ui.Image(track, T.Well);
                var tip = track.gameObject.AddComponent<TipOnHover>();
                tip.Title = $"Grade {g}";
                tip.Body = $"Grade {g} · {n}";
                float h = n == 0 ? 0 : Mathf.Max(3, 48f * n / most);
                if (h > 0) Ui.Image(Ui.Box(track, 0, 48 - h, 12, h), g == best ? T.Gold : T.Meter).raycastTarget = false;
            }
            Line(head, 600, 60, 40, 18, "1", TextRole.Caption, T.TextDim);
            Line(head, 704, 60, 56, 18, "10", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
        }

        // ---- A stand's panel buttons (UI doc 3.5) and the Choose plate menu (3.4) ---------------------------------------

        private float StandButtons(RectTransform row)
        {
            int stand = _fCursor - StopStand;
            var sc = Stand(stand);
            if (sc?.Copy == null) return 0;
            var copy = sc.Copy;
            RowButton(row, 0, 100, "Move", "Move", () => BeginPlace(copy, stand: true, from: StopStand + stand));
            if (sc.Pick)
            {
                RowButton(row, 108, 150, "Choose plate", "ChoosePlate", () => OpenPlateMenu(stand));
                return 266;
            }
            RowButton(row, 108, 120, "Take off", "TakeOff", () => TakeOffStandAt(stand));
            RowButton(row, 236, 150, "Choose plate", "ChoosePlate", () => OpenPlateMenu(stand));
            return 394;
        }

        private RectTransform? _plateMenu, _plateCatcher, _plateMark;
        private readonly List<RectTransform> _plateRows = new List<RectTransform>();
        private readonly List<PlateKind?> _plateKinds = new List<PlateKind?>();
        private int _plateCursor, _plateStand;

        private void OpenPlateMenu(int stand)
        {
            var T = UiTheme.Current;
            var copy = Stand(stand)?.Copy;
            if (copy == null) return;
            ClosePlateMenu();
            _plateStand = stand;
            _plateKinds.Clear();
            foreach (var k in AlbumFront.PlateKinds(copy)) _plateKinds.Add(k);
            _plateKinds.Add(null);
            _plateCatcher = Ui.Stretched("PlateCatcher", _root, Vector2.zero, Vector2.one);
            Ui.Clickable(_plateCatcher, ClosePlateMenu);
            _plateCatcher.GetComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            _plateMenu = Ui.Box(_root, 1120, 578, 740, 288);
            _plateMenu.name = "PlateMenu";
            Ui.Image(_plateMenu, T.PanelDeep);
            var edge = _plateMenu.gameObject.AddComponent<Outline>();
            edge.effectColor = T.Focus;
            edge.effectDistance = new Vector2(1, -1);
            Line(_plateMenu, 16, 10, 300, 22, "PLATE", TextRole.Caption, T.Caption);
            Line(_plateMenu, 416, 10, 308, 22, "Up/Down choose · Enter choose · Esc close", TextRole.Caption, T.TextDim, TextAnchor.MiddleRight);
            var name = NameOf(copy.Code);
            var today = DateTime.Today;
            PlateKind? current = Profile.Plates.TryGetValue(copy.Id, out var plate) ? plate.Kind : (PlateKind?)null;
            _plateRows.Clear();
            _plateCursor = Math.Max(0, _plateKinds.IndexOf(current));
            for (int i = 0; i < _plateKinds.Count; i++)
            {
                var kind = _plateKinds[i];
                var row = Ui.Box(_plateMenu, 8, 40 + 48 * i, 724, 44);
                row.name = "PlateRow";
                bool on = kind == current;
                Ui.Image(row, on ? T.RowSelected : T.Well);
                if (on) Ui.Image(Ui.Box(row, 0, 0, 3, 44), T.Gold).raycastTarget = false;
                Line(row, 12, 2, 700, 22, AlbumFront.PlateMenuText(kind, copy, name, today), TextRole.Small, T.Text);
                Line(row, 12, 24, 700, 18, PlatePreview(kind, copy, name, today), TextRole.Caption, T.TextMuted);
                int at = i;
                Ui.Clickable(row, () => ChoosePlate(at), style: HoverStyle.Row);
                _plateRows.Add(row);
            }
            MarkPlate();
            Hints();
        }

        /// <summary>The plate's two lines as they will read on the base ("Dark Magician / Grade 9 · Mint"), or what No plate leaves.</summary>
        private static string PlatePreview(PlateKind? kind, CardCopy copy, string name, DateTime today)
        {
            if (kind == null) return "The stand shows the card's name plainly.";
            string line2 = kind switch
            {
                PlateKind.Date => "Placed " + today.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                PlateKind.Name => "",
                _ => AlbumFront.PlateMenuText(kind, copy, name, today) is string full && full.StartsWith(name + " · ") ? full.Substring(name.Length + 3) : "",
            };
            return line2.Length > 0 ? $"On the plate: {name} / {line2}" : $"On the plate: {name}";
        }

        private void MarkPlate()
        {
            if (_plateMenu == null || _plateRows.Count == 0) return;
            _plateCursor = Mathf.Clamp(_plateCursor, 0, _plateRows.Count - 1);
            ArrowNav.Mark(ref _plateMark, _plateMenu, _plateRows[_plateCursor], 2);
        }

        private void ClosePlateMenu()
        {
            if (_plateMenu != null) Destroy(_plateMenu.gameObject);
            if (_plateCatcher != null) Destroy(_plateCatcher.gameObject);
            _plateMenu = _plateCatcher = _plateMark = null;
            _plateRows.Clear();
            if (_hints != null) Hints();
        }

        /// <summary>Enter or a click: the plate is set (free, instant); an Odile's pick stand becomes yours.</summary>
        private void ChoosePlate(int row)
        {
            if (row < 0 || row >= _plateKinds.Count) return;
            var kind = _plateKinds[row];
            int stand = _plateStand;
            var sc = Stand(stand);
            var copy = sc?.Copy;
            ClosePlateMenu();
            if (copy == null) return;
            if (sc!.Pick) AlbumFront.PlaceStand(Profile, stand, copy);
            AlbumFront.SetPlate(Profile, copy.Id, kind, DateTime.Today);
            AfterFrontChange(null, StopStand + stand);
            if (kind != null) SayOdile("Brass. It'll outlast the label, the slab, and very likely me.");
            DebugPlatesChosen++;
        }

        private void PlateKeys(ArrowNav.Keys arrows, AlbumKeys k)
        {
            var move = arrows.Move;
            if (k.Esc) { ClosePlateMenu(); return; }
            if (move.y != 0) { _plateCursor += move.y; MarkPlate(); return; }
            if (k.Home) { _plateCursor = 0; MarkPlate(); return; }
            if (k.End) { _plateCursor = _plateRows.Count - 1; MarkPlate(); return; }
            if (arrows.Enter) ChoosePlate(_plateCursor);
        }

        // ---- For checks -------------------------------------------------------------------------------------------------

        public int DebugPlatesChosen { get; private set; }
        /// <summary>For checks: each shown stand's grade words and the space between its words on screen (px).</summary>
        public List<(string text, float gap)> DebugStandGaps => ShownHolders.Where(h => h.Shelf != null && h.Shelf.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Shelf!.Stands).Where(v => v.Root.gameObject.activeInHierarchy && v.Slab.Copy != null).Select(v => SlabView.DebugGradeGap(v.Slab)).ToList();
        /// <summary>For checks: each shown stand's page (0 shelf A, 1 shelf B) and its case's left x on the page.</summary>
        public List<(int stand, float x)> DebugStandX => ShownHolders.Where(h => h.Shelf != null && h.Shelf.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Shelf!.Stands.Where(v => v.Root.gameObject.activeInHierarchy)).Select(v => (v.Stand, v.Root.anchoredPosition.x)).ToList();
        public bool DebugPlateMenuOpen => _plateMenu != null;
        public List<string> DebugPlateRows => _plateRows.Select(r => string.Join(" | ", r.GetComponentsInChildren<Text>().Select(t => t.text))).ToList();
        public void DebugOpenPlateMenu(int stand) => OpenPlateMenu(stand);
        public void DebugChoosePlate(int row) => ChoosePlate(row);
        /// <summary>For checks: each shown stand's base words (plate lines, or the pick tag and name, or the name), dust as "".</summary>
        public List<(int stand, bool dust, string words)> DebugStandWords => ShownHolders.Where(h => h.Shelf != null && h.Shelf.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Shelf!.Stands.Where(v => v.Root.gameObject.activeInHierarchy))
            .Select(v => (v.Stand, v.Dust.activeSelf, string.Join(" | ", v.Root.GetComponentsInChildren<Text>().Where(t => t.isActiveAndEnabled && t.GetComponent<CardText>() == null)
                .Select(t => System.Text.RegularExpressions.Regex.Replace(t.text, "<.*?>", "")).Where(s => s.Length > 0)))).ToList();
        /// <summary>For checks: each shown case well (case index, lip words) and the slab label texts with their size on screen.</summary>
        public List<(int index, string lip)> DebugWells => ShownHolders.Where(h => h.Case != null && h.Case.Root.gameObject.activeInHierarchy)
            .SelectMany(h => h.Case!.Wells).Where(w => w.Index >= 0)
            .Select(w => (w.Index, System.Text.RegularExpressions.Regex.Replace(w.LipLeft.text + " | " + w.LipRight.text, "<.*?>", ""))).ToList();
        /// <summary>For checks: every slab label text showing on the spread: (words, px on screen).</summary>
        public List<(string text, float px)> DebugSlabLabels => ShownHolders.SelectMany(h => h.Root.GetComponentsInChildren<CardText>())
            .Select(c => c.GetComponent<Text>()).Where(t => t != null && t.isActiveAndEnabled && t.text.Length > 0)
            .Select(t => (t.text, t.fontSize * SlabView.LabelFit.PxPerUnit(t.rectTransform))).ToList();
        /// <summary>For checks: LabelFit components under the shown shelf and case pages (none: their labels are static).</summary>
        public int DebugLabelFits => ShownHolders.Sum(h => (h.Shelf != null && h.Shelf.Root.gameObject.activeInHierarchy ? h.Shelf.Root.GetComponentsInChildren<SlabView.LabelFit>().Length : 0)
            + (h.Case != null && h.Case.Root.gameObject.activeInHierarchy ? h.Case.Root.GetComponentsInChildren<SlabView.LabelFit>().Length : 0));
    }
}

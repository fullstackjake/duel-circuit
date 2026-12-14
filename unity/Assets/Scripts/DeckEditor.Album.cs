using System;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine;
using Ygo.Engine.Data;
using Ygo.Engine.DeckBuilding;

namespace YgoCampaign.Game
{
    /// <summary>
    /// "Open in Album" (JAK-43; ALBUM-NEXT-UI section 11): on the reading view's tab bar (campaign, your own collection, not a
    /// loaner), and key A anywhere in the editor with no text field or other overlay up. The Album opens over the editor on
    /// its Cards tab at that card's pocket; its Back reads "Back to deck", and Esc, B or Back to deck come back to the editor
    /// exactly as it was left. A Find in packs buy or trade there refreshes the editor's lists, deck and reading view.
    /// </summary>
    public sealed partial class DeckEditor
    {
        /// <summary>Campaign only: opens the Album over the editor on a base card's pocket (wired in DuelController).</summary>
        public Action<uint>? OpenInAlbum;
        /// <summary>Campaign only: the Album is over the editor: open, buying a pack (the shop's question and opening), or its
        /// opening scenes playing. The editor's keys wait.</summary>
        public Func<bool>? AlbumOver;
        private bool _albumWasOver;
        private Button? _albumButton;

        /// <summary>Open in Album is offered: the reading view's tab bar is (your own collection, not a loaner) and it's wired.</summary>
        private bool AlbumOffered => OpenInAlbum != null && PicksOffered;

        /// <summary>The tab bar's right end (absolute 1370, 258, 180 x 38): Open in Album, off when you own no copy.</summary>
        private void BuildAlbumButton(RectTransform panel, CardInfo info)
        {
            _albumButton = null;
            if (!AlbumOffered) return;
            var T = UiTheme.Current;
            var key = Banlist.BaseCode(info.Code, _cards);
            bool owned = (OwnedCards?.Owned(key) ?? 0) > 0;
            var b = Button(1040, 118, 180, 38, "Open in Album", () => OpenAlbumOn(info), panel);
            b.name = "OpenInAlbum";
            var tip = b.gameObject.AddComponent<TipOnHover>();
            tip.Title = "Open in Album";
            tip.Body = owned ? "This card's pocket in your Album. (A)" : "You don't own a copy yet.";
            if (!owned)
            {
                b.interactable = false;
                b.GetComponentInChildren<Text>().color = T.Text.WithAlpha(0.4f);
            }
            _albumButton = b;
        }

        /// <summary>A: the reading view's card, else the selected one; none: the status says to pick one.</summary>
        private void KeyOpenInAlbum()
        {
            var card = _reading != null ? _readingInfo : _selected;
            if (card == null) { SetStatus("Pick a card first, then press A."); return; }
            OpenAlbumOn(card);
        }

        private void OpenAlbumOn(CardInfo info)
        {
            if (OpenInAlbum == null || InCapsule) return; // (no Album in a capsule: DeckEditor.Capsule)
            var key = Banlist.BaseCode(info.Code, _cards);
            if ((OwnedCards?.Owned(key) ?? 0) == 0) { SetStatus("You don't own a copy yet."); return; }
            DebugAlbumOpens++;
            OpenInAlbum(key);
        }

        /// <summary>The Album closed over the editor: if it changed the collection (a buy or a trade there), the editor's
        /// lists, deck and reading view are worked out again; otherwise nothing moves.</summary>
        public void AfterAlbum(bool changed)
        {
            _keysTakenFrame = Time.frameCount;
            if (!IsOpen) return;
            PadLegend(); // the Album's close cleared the pad's legend
            if (!changed) return;
            AfterCollectionChanged();
        }

        // ---- For checks -----------------------------------------------------------------------------------------------------

        public int DebugAlbumOpens { get; private set; }
        /// <summary>For checks: the reading view's Open in Album button (shown, on, its tooltip's words).</summary>
        public (bool shown, bool on, string tip) DebugAlbumButton => _albumButton == null || _reading == null ? (false, false, "")
            : (_albumButton.gameObject.activeInHierarchy, _albumButton.interactable, _albumButton.GetComponent<TipOnHover>()?.Body ?? "");
        public void DebugAlbumClick() { if (_albumButton != null && _albumButton.interactable) _albumButton.onClick.Invoke(); }
        /// <summary>For checks: the reading view's card and tab, the selected card, the search text (what "as it was" means).</summary>
        public (uint reading, bool copiesTab, uint selected, string search, string deck, bool dirty, string focus) DebugEditorState =>
            (_readingInfo?.Code ?? 0, _copiesTab, _selected?.Code ?? 0, _searchField != null ? _searchField.text : "",
             $"{_deck.Main.Count}/{_deck.Extra.Count}/{_deck.Side.Count}:{string.Join(",", _deck.Main)}", _dirty, _focusZone.ToString());
        /// <summary>For checks: the status line without markup.</summary>
        public string DebugStatusLine => System.Text.RegularExpressions.Regex.Replace(_status.text, "<.*?>", "");
        /// <summary>For checks: no card picked (the left column empty), as when nothing has been chosen yet.</summary>
        public void DebugNoSelection() { CloseReading(); _selected = null; }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Ygo.Engine.Campaign;

namespace YgoCampaign.Game
{
    /// <summary>
    /// The developer panel's Secrets page (JAK-60, docs/dev/SECRETS-R1-SPEC-2026-12-29.md 3.6): a row for every secret in the data's
    /// order (id, name, how many should find it, found or not) with Find (found now, its rewards given, its card and scenes waiting
    /// for the campaign screen) and Forget (the record only: the rewards stay). It names everything the game hides, so only
    /// DuelController.OpenSecretsPage opens it, in developer mode.
    /// </summary>
    public sealed class SecretsDevPage : MonoBehaviour
    {
        private const float Left = 40, Width = 1840, ListTop = 190, ListHeight = 850, RowHeight = 58, RowStep = 60;

        private CampaignState _state = null!;
        private RectTransform? _root;
        private string _status = "";
        private readonly List<(string id, bool found)> _rows = new List<(string, bool)>();

        /// <summary>The page closed (Close, Esc).</summary>
        public event Action? Closed;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        /// <summary>For checks: the rows as drawn.</summary>
        public IReadOnlyList<(string id, bool found)> DebugRows => _rows;

        public void Open(CampaignState state)
        {
            _state = state;
            _status = "Find gives the rewards now; the card and scenes wait for the campaign screen. Forget keeps the rewards.";
            if (_root == null) _root = Ui.Overlay(transform, "SecretsDevPage", 30);
            _root.gameObject.SetActive(true);
            Build();
        }

        public void Close()
        {
            if (!IsOpen) return;
            _root!.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void Build()
        {
            for (int i = _root!.childCount - 1; i >= 0; i--) DestroyImmediate(_root.GetChild(i).gameObject);
            _rows.Clear();
            if (_state.Profile is not Profile p) return;
            var T = UiTheme.Current;
            var secrets = Secrets.All(_state.Career);
            Ui.Image(Ui.Stretched("Ground", _root, Vector2.zero, Vector2.one), T.Base);
            Ui.TopBar(Ui.Box(_root, 0, 0, 1920, 90), T.Deep);
            Typography.Strong(Cell(_root, Left, 0, 900, 90, "Secrets (developer mode)", TextRole.Title, T.Text));
            Ui.BoxButton(_root, 1740, 24, 140, 44, "Close", Close, TextRole.Label);
            Cell(_root, Left, 100, 500, 40, $"Found {Secrets.FoundCount(p, _state.Career)} of {secrets.Count}", TextRole.Subhead, T.Gold);
            Cell(_root, 560, 100, 1320, 40, _status, TextRole.Small, T.TextSoft);
            Row(Ui.Box(_root, Left, 146, Width, 36), "ID", "NAME", "FIND", "STATE", TextRole.Caption, T.Caption);

            var viewport = Ui.Box(_root, Left, ListTop, Width, ListHeight);
            Ui.Image(viewport, T.Scrim.WithAlpha(0.001f)); // catches the wheel
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Box(viewport, 0, 0, Width, Mathf.Max(ListHeight, secrets.Count * RowStep));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            for (int i = 0; i < secrets.Count; i++)
            {
                var d = secrets[i];
                bool found = Secrets.Found(p, d.Id);
                var row = Ui.Box(content, 0, i * RowStep, Width, RowHeight);
                Ui.Image(row, i % 2 == 0 ? T.RowA : T.RowB).raycastTarget = false;
                string state = found ? $"found {p.Career.Earned[d.Id].First}".TrimEnd() : "not found";
                Row(row, d.Id, d.Name, d.Find, state, TextRole.Body, found ? T.Good : T.TextSoft);
                Ui.BoxButton(row, 1590, 8, 110, 42, "Find", () => Find(d), TextRole.Label).interactable = !found;
                Ui.BoxButton(row, 1714, 8, 110, 42, "Forget", () => Forget(d), TextRole.Label).interactable = found;
                _rows.Add((d.Id, found));
            }
        }

        private static void Row(RectTransform row, string id, string name, string find, string state, TextRole role, Color color)
        {
            Cell(row, 16, 0, 340, row.sizeDelta.y, id, role, color);
            Cell(row, 372, 0, 480, row.sizeDelta.y, name, role, color);
            Cell(row, 868, 0, 240, row.sizeDelta.y, find, role, color);
            Cell(row, 1124, 0, 440, row.sizeDelta.y, state, role, color);
        }

        private static Text Cell(RectTransform parent, float x, float y, float w, float h, string words, TextRole role, Color color)
        {
            var t = Ui.Plain(Ui.Text(Ui.Box(parent, x, y, w, h), "", role, color, TextAnchor.MiddleLeft), words);
            return Ui.OneLine(t, UiTheme.Floor);
        }

        private void Find(AccDef d)
        {
            var result = _state.DebugFindSecret(d.Id);
            _status = result == null ? $"{d.Name}: nothing found." : $"{d.Name}: found. Its card and scenes wait for the campaign screen.";
            Build();
        }

        private void Forget(AccDef d)
        {
            _state.DebugForgetSecret(d.Id);
            _status = $"{d.Name}: forgotten. What it gave stays.";
            Build();
        }

        private void Update()
        {
            if (!IsOpen) return;
#if ENABLE_INPUT_SYSTEM
            bool escape = UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true;
#else
            bool escape = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (escape) Close();
        }

        /// <summary>For checks: a row's Find or Forget pressed as a click would; false when the button isn't there or is shut.</summary>
        public bool DebugPress(string id, string label)
        {
            int at = _rows.FindIndex(r => r.id == id);
            if (!IsOpen || at < 0) return false;
            var button = _root!.GetComponentsInChildren<Button>().Where(b => b.GetComponentInChildren<Text>().text == label).ElementAtOrDefault(at);
            if (button == null || !button.interactable) return false;
            button.onClick.Invoke();
            return true;
        }
    }
}

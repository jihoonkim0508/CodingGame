using System;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The block guide's controller (도감), on the BlockHelpUI module (UI/Modules/BlockHelpUI.prefab) under the scene's
    // BlockHelpCanvas (UI.unity holds one with no battle, for editing): the i buttons (the top bar's, the code editor's) open
    // it on the blocks the player owns, a list button chooses a block, 닫기 or Esc closes it; the battle waits while it is open
    // (HelpOpen). The entries are the guide's content, one per block with its list button: Tools > Develop > blockDict edits
    // them. Its view (BlockHelpView) shows the window. Switched off in the scene, the i buttons do nothing.
    [DefaultExecutionOrder(100)]
    public sealed class DefenseBlockHelp : MonoBehaviour
    {
        [Serializable] public sealed class Entry
        {
            public BlockKind kind;
            public Button button;
            public TMP_Text label;
            public string title;
            [TextArea(3, 8)] public string description, example;
        }
        [SerializeField] DefenseBattle battle;
        [SerializeField] BlockHelpView view;
        [SerializeField, Tooltip("The buttons that open the guide (the code editor's 블록 도감)")] Button[] infoButtons = Array.Empty<Button>();
        [SerializeField] Entry[] entries = Array.Empty<Entry>();
        Entry selected;
        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;

        void Start()
        {
            if (!battle) return; // UI.unity's copy, for editing
            if (!view || infoButtons.Length == 0 || infoButtons.Any(b => !b) || entries.Length == 0 || entries.Any(e => !e.button || !e.label))
                throw new InvalidOperationException("DefenseBlockHelp Inspector 참조를 연결하세요.");
            foreach (var button in infoButtons) button.onClick.AddListener(Open);
            view.CloseClicked += Close;
            foreach (var entry in entries) entry.button.onClick.AddListener(() => Select(entry));
            view.Show(false);
        }
        bool Owned(Entry entry) => battle.Simulation.Owned(entry.kind) > 0;
        public void Open()
        {
            if (!isActiveAndEnabled || !view || battle.Simulation == null) return;
            foreach (var entry in entries)
            {
                entry.button.gameObject.SetActive(Owned(entry));
                // The list: the name on the inventory's block; a kind the inventory counts as another (enemy.distance is a
                // variable's) keeps its own name, the title's part before " · ".
                entry.label.text = DefenseProgression.Canonical(entry.kind) == entry.kind ? DefenseProgression.Label(entry.kind) : entry.title.Split(" · ")[0];
            }
            view.Show(true);
            battle.HelpOpen = true;
            Select(selected != null && Owned(selected) ? selected : entries.FirstOrDefault(Owned));
            view.ToTop();
        }
        void Select(Entry entry)
        {
            selected = entry;
            view.Describe(entry?.title ?? "블록 도감", entry?.description ?? "보유한 블록이 없습니다. 웨이브 보상을 수령하면 사용법을 확인할 수 있습니다.", entry?.example ?? "");
            // Each in its block's face colour as on the code editor's blocks (2026-12-04, '코드 색 코드 창 참고해서 다 적용시켜': break
            // and continue, red there, were blue here).
            foreach (var item in entries)
                view.Mark(item.button, CommandBlockView.FaceColor(PythonTreeCompiler.HasBody(item.kind), PythonTreeCompiler.OutputSlot(item.kind)), item == entry);
        }
        public void Close() { if (view) view.Show(false); if (battle) battle.HelpOpen = false; }
        void Update() { if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close(); }
        void OnDisable() { if (battle) battle.HelpOpen = false; if (view) view.Show(false); }
    }
}

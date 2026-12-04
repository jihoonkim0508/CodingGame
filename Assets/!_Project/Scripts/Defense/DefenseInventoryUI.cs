using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CodingGame.Defense
{
    // The inventory's controller, on the InventoryUI module (UI/Modules/InventoryUI.prefab) under PlayerCanvas (UI.unity
    // holds one with no battle, for editing). Nothing in the game opens it any more: Tab did until the user asked it gone
    // (2026-12-04); only Toggle from editor tools (ScreenTour) shows it. Closed with 닫기 or Esc; a robot card picks that
    // robot to place and closes it; while open, the robot cards and each block's label follow the battle. Its view
    // (InventoryView) shows the window. Switched off in the scene, it never opens and nothing throws.
    public sealed class DefenseInventoryUI : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] InventoryView view;
        int[] shownCounts, shownBlocks; // what the cards and block labels last said
        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;
        void Start()
        {
            if (!battle) return; // UI.unity's copy, for editing
            if (!view || view.RobotButtons.Length != Rules.RoleCount || view.RobotLabels.Length != Rules.RoleCount ||
                Array.Exists(view.RobotButtons, b => !b) || Array.Exists(view.RobotLabels, t => !t) || Array.FindAll(view.BlockSlots, s => !DefenseProgression.Retired(s.kind)).Length != DefenseProgression.ItemKinds.Length || Array.Exists(view.BlockSlots, s => !s.label))
                throw new InvalidOperationException("인벤토리 Inspector 참조를 연결하세요.");
            // The rows of retired blocks (the lists, 2026-12-05) stay in the prefab, hidden.
            foreach (var slot in view.BlockSlots) if (DefenseProgression.Retired(slot.kind)) slot.label.transform.parent.gameObject.SetActive(false);
            view.CloseClicked += Close;
            view.RobotChosen += index => { battle.ChooseRobot(index); Close(); };
            Close();
        }
        public void Close() { if (view) view.Show(false); }
        public void Toggle() { if (isActiveAndEnabled && view) view.Show(!view.IsOpen); }
        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !IsOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Close(); return; }
            DeckController.RefreshRobotButtons(battle, view.RobotButtons, view.RobotLabels, "   x", ref shownCounts);
            if (shownBlocks == null) shownBlocks = new int[view.BlockSlots.Length];
            for (int i = 0; i < view.BlockSlots.Length; i++)
            {
                var kind = DefenseProgression.Canonical(view.BlockSlots[i].kind);
                int has = sim.Available(kind) > 0 ? 1 : 2; // 0: not drawn yet
                if (shownBlocks[i] == has) continue;
                shownBlocks[i] = has;
                view.SetBlock(i, DefenseProgression.Label(kind), has == 1);
            }
        }
    }
}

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
        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;
        void Start()
        {
            if (!battle) return; // UI.unity's copy, for editing
            if (!view || view.RobotButtons.Length != Rules.RoleCount || view.RobotLabels.Length != Rules.RoleCount ||
                Array.Exists(view.RobotButtons, b => !b) || Array.Exists(view.RobotLabels, t => !t) || view.BlockSlots.Length != DefenseProgression.ItemKinds.Length || Array.Exists(view.BlockSlots, s => !s.label))
                throw new InvalidOperationException("인벤토리 Inspector 참조를 연결하세요.");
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
            DeckController.RefreshRobotButtons(battle, view.RobotButtons, view.RobotLabels, "   x");
            for (int i = 0; i < view.BlockSlots.Length; i++)
            {
                var kind = DefenseProgression.Canonical(view.BlockSlots[i].kind);
                view.SetBlock(i, DefenseProgression.Label(kind), sim.Available(kind) > 0);
            }
        }
    }
}

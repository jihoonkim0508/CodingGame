using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The 전투 시작 check's controller (the user, 2026-11-19), on the ConfirmUI module in Defense.unity (UI.unity holds one
    // for editing): what is left over, then 예 starts and 아니요 (or Esc, DefenseBattle) closes. The prefab keeps it open for
    // editing; the game starts with it closed. Switched off in the scene, it asks nothing and the battle starts at once.
    public sealed class ConfirmController : MonoBehaviour
    {
        [SerializeField] ConfirmView view;
        Action confirmed;

        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;

        void Awake()
        {
            if (!view) return;
            view.Hide();
            view.YesClicked += () => { var start = confirmed; Close(); start?.Invoke(); };
            view.NoClicked += Close;
        }
        void OnDisable() => Close();

        public void Ask(IEnumerable<string> problems, Action start)
        {
            if (!isActiveAndEnabled || !view) { start?.Invoke(); return; }
            confirmed = start;
            view.Show(string.Join("\n", problems.Select(p => "· " + p)));
        }
        public void Close() { if (view) view.Hide(); confirmed = null; }
    }
}

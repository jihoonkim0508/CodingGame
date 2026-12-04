using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The 전투 시작 check's controller (the user, 2026-11-19), on the ConfirmUI module in Defense.unity (UI.unity holds one
    // for editing): what is left over, then 예 starts and 아니요 (or Esc, DefenseBattle) closes. The prefab keeps it open for
    // editing; the game starts with it closed. Switched off in the scene, it asks nothing and the battle starts at once.
    // 웨이브 재시작 asks in it too, with its own words (2026-12-05, '웨이브 재시작 누르면 팝업으로 공격 준비 상태부터 다시 됩니다는
    // 느낌으로 작성해줘'): cancelled runs whenever the card closes without its yes (아니요/취소, Esc, the module going off).
    public sealed class ConfirmController : MonoBehaviour
    {
        [SerializeField] ConfirmView view;
        Action confirmed, cancelled;

        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;

        void Awake()
        {
            if (!view) return;
            view.Hide();
            view.YesClicked += () => { var start = confirmed; cancelled = null; Close(); start?.Invoke(); };
            view.NoClicked += Close;
        }
        void OnDisable() => Close();

        public void Ask(IEnumerable<string> problems, Action start) => Ask(null, problems, null, null, null, start, null);
        // A null word keeps the start check's (the prefab's).
        public void Ask(string title, IEnumerable<string> lines, string question, string yes, string no, Action confirm, Action cancel)
        {
            if (!isActiveAndEnabled || !view) { confirm?.Invoke(); return; }
            Close();
            confirmed = confirm; cancelled = cancel;
            view.Show(title, string.Join("\n", lines.Select(p => "· " + p)), question, yes, no);
        }
        public void Close()
        {
            var cancel = cancelled;
            confirmed = null; cancelled = null;
            if (view) view.Hide();
            cancel?.Invoke();
        }
    }
}

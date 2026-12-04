using System.Collections.Generic;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The library on screen (the player sees the team board as 라이브러리; the class keeps its name for the script's GUID): a
    // small panel of its own, apart from the robots' code panels, with one row per library function (def name():). The panel
    // (title, 편집, the empty library's hint, the rows' box) is the TeamBoardUI module (UI/Modules/TeamBoardUI.prefab, under
    // PlayerCanvas); the rows follow the library at run time.
    public sealed class DefenseTeamBoardView : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("Shown once the library opens (4-4's clear); its height follows the rows")] RectTransform panel;
        [SerializeField] RectTransform rows;
        [SerializeField] Button edit;
        [SerializeField] TMP_Text hint;
        string shownSource;
        readonly List<GameObject> rowViews = new List<GameObject>();
        const float Width = 380, RowHeight = 30;

        DefenseSimulation Sim => battle ? battle.Simulation : null;
        bool Shown => Sim != null && Sim.LibraryUnlocked && Sim.Phase != BattlePhase.Victory && Sim.Phase != BattlePhase.Defeat &&
            Sim.Phase != BattlePhase.Reward && !battle.CodeEditor.IsOpen;

        void Awake()
        {
            if (edit) edit.onClick.AddListener(() =>
            {
                if (Sim == null || !Sim.CanEdit || !battle.TutorialAllows(TutorialKeys.TeamBoard)) return;
                battle.CodeEditor.OpenBoard();
                if (battle.CodeEditor.EditingBoard) battle.ReportTutorialAction(TutorialKeys.TeamBoard, TutorialSignals.TargetClicked, TutorialSignals.EditorOpened);
            });
        }

        void Rebuild()
        {
            foreach (var row in rowViews) Destroy(row);
            rowViews.Clear();
            float y = 0;
            foreach (var function in Sim.Board.Functions.Keys)
            {
                var label = new GameObject(function, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(rows, false); if (UITheme.Bold) label.font = UITheme.Bold;
                label.text = "def " + function + "():"; label.fontSize = 20; label.color = new Color(.1f, .44f, .76f);
                label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap;
                var rect = label.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(0, -y); rect.sizeDelta = new Vector2(Width - 28, 26);
                rowViews.Add(label.gameObject);
                y += RowHeight;
            }
            shownSource = Sim.Board.Source;
            var size = new Vector2(panel.sizeDelta.x, 66 + Mathf.Max(Sim.Board.IsEmpty ? 56 : 0, y));
            if (panel.sizeDelta != size) panel.sizeDelta = size;
        }

        void LateUpdate()
        {
            if (!battle || !panel) return;
            bool shown = Shown;
            if (panel.gameObject.activeSelf != shown) panel.gameObject.SetActive(shown);
            if (!shown) return;
            var board = Sim.Board;
            if (shownSource != board.Source || rowViews.Count != board.Functions.Count) Rebuild();
            edit.interactable = Sim.CanEdit;
            if (battle.Tutorial) battle.Tutorial.RegisterUITarget(TutorialKeys.TeamBoard, (RectTransform)edit.transform);
            hint.gameObject.SetActive(board.IsEmpty);
        }
    }
}

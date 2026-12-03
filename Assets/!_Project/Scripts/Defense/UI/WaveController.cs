using System;
using UnityEngine;

namespace CodingGame.Defense
{
    // The next-wave panel's controller, on the WaveUI module in Defense.unity (UI.unity holds one with no battle, for editing).
    // Its cards follow the wave's own enemy types in spawn order (a boss group is its own card even when it shares its
    // minions' kind): between waves the next wave's, while fighting the wave being fought, counting down as its enemies die.
    // The pause and speed buttons show while a wave is fought (speed once the battle allows it). The wave's start (Ready to
    // Running, not a resume) is called over the map with a horn. While the goal bar shows, the panel and the buttons keep
    // below it where it reaches over them (TargetController.Drop).
    [DefaultExecutionOrder(1)] // after the goal bar's controller, so the panel keeps below the bar in the same frame
    public sealed class WaveController : MonoBehaviour
    {
        [SerializeField] WaveView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The goal bar the panel and the pause/speed buttons keep below")] TargetController goal;
        [SerializeField, Tooltip("The Esc menu: the wave call hides while it is open")] UI.EscMenuController escMenu;

        int[] cardDefinitions = Array.Empty<int>(), cardCounts = Array.Empty<int>(), shownCounts = Array.Empty<int>();
        bool[] cardBosses = Array.Empty<bool>(); bool bossSeen;
        EnemySpec[] cardSpecs = Array.Empty<EnemySpec>();
        int shownSpeed = int.MinValue;
        BattlePhase lastPhase;

        void Awake()
        {
            if (!view) return;
            int n = view.CardCount;
            cardDefinitions = new int[n]; cardCounts = new int[n]; cardBosses = new bool[n]; cardSpecs = new EnemySpec[n];
            shownCounts = new int[n]; Array.Fill(shownCounts, -1);
            view.PauseClicked += () => { if (battle) battle.TogglePause(); };
            view.SpeedClicked += () => { if (battle) battle.ToggleSpeed(); };
            view.RestartClicked += () => { if (battle) battle.RetryWave(); };
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            CallWave(sim);
            bool fighting = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            view.ShowControls(fighting, fighting, fighting && battle.SpeedUnlocked, sim.Phase == BattlePhase.Paused ? "계속" : "일시정지");
            view.ShowRestart(battle.CanRestartWave);
            // The tutorial's rush (1-1's tank) shows its own pace, 1x to 5x.
            int speed = fighting && battle.Tutorial && battle.Tutorial.Rushing ? Mathf.RoundToInt(battle.Tutorial.BattlePace) : Mathf.RoundToInt(battle.BattleSpeed);
            if (speed != shownSpeed) { shownSpeed = speed; view.ShowSpeed(speed + "x"); }
            RefreshCards(sim, fighting);
            bool clear = goal && goal.isActiveAndEnabled;
            // Both stay up under the header (the user, 2026-12-01) unless a long goal's bar reaches over them.
            view.Lower(clear ? goal.Drop(view.NextWave, view.NextWaveDrop, true) : 0, clear ? goal.Drop(view.Combat, view.CombatDrop, true) : 0);
        }

        void RefreshCards(DefenseSimulation sim, bool fighting)
        {
            var groups = fighting ? sim.CurrentWave : sim.UpcomingWave;
            if (!fighting) bossSeen = false;
            int typeCount = 0;
            Array.Clear(cardCounts, 0, cardCounts.Length);
            for (int g = 0; g < groups.Count; g++)
            {
                var group = groups[g];
                int index = 0;
                while (index < typeCount && (cardDefinitions[index] != group.DefinitionIndex || cardBosses[index] != group.Boss)) index++;
                if (index == typeCount)
                {
                    if (typeCount == cardDefinitions.Length) continue;
                    cardSpecs[typeCount] = group.Enemy; // this wave's numbers (the stage's scaling, the F2 window's)
                    cardBosses[typeCount] = group.Boss; cardDefinitions[typeCount++] = group.DefinitionIndex;
                }
                cardCounts[index] += group.Count;
            }
            view.ShowCards(fighting ? "이번 웨이브" : "다음 웨이브", typeCount);
            for (int i = 0; i < typeCount; i++)
            {
                view.ShowEnemy(i, battle.EnemyAt(cardDefinitions[i]), cardSpecs[i], cardBosses[i]);
                int count = fighting ? RemainingOnCard(sim, i) : cardCounts[i];
                int shown = count * 2 + (cardBosses[i] ? 1 : 0); // strings only when the number changes
                if (shownCounts[i] == shown) continue;
                shownCounts[i] = shown;
                view.ShowCount(i, (cardBosses[i] ? "보스 × " : "× ") + count);
            }
        }
        // The boss waits for its minions, so until one is seen its whole group is still to come.
        int RemainingOnCard(DefenseSimulation sim, int card)
        {
            int definition = cardDefinitions[card], bossLeft = 0;
            foreach (var e in sim.Enemies) if (e.Active && e.Boss && e.DefinitionIndex == definition) { bossLeft++; bossSeen = true; }
            if (!bossSeen) foreach (var g in sim.CurrentWave) if (g.Boss && g.DefinitionIndex == definition) bossLeft += g.Count;
            return cardBosses[card] ? bossLeft : Math.Max(0, sim.RemainingOf(definition) - bossLeft);
        }

        void CallWave(DefenseSimulation sim)
        {
            if (sim.Phase == BattlePhase.Running && lastPhase == BattlePhase.Ready)
            {
                bool last = sim.WaveIndex + 1 == sim.Setup.Waves.Length;
                view.Call((last ? "마지막 웨이브" : $"WAVE {sim.WaveIndex + 1}") + $"\n<size=36%>오류 코드 {sim.RemainingEnemies}마리 접근!</size>", last ? UITheme.Coral : UITheme.Sunny);
                battle.PlaySound("wave-start");
            }
            lastPhase = sim.Phase;
            view.AnimateCall(escMenu && escMenu.IsOpen);
        }
    }
}

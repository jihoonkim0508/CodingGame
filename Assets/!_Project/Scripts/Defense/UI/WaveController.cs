using System;
using UnityEngine;

namespace CodingGame.Defense
{
    // The next-wave panel's controller, on the WaveUI module in Defense.unity (UI.unity holds one with no battle, for editing).
    // Its cards follow the wave's own enemy types in spawn order (a boss group is its own card even when it shares its
    // minions' kind): between waves the next wave's, while fighting the wave being fought, counting down as its enemies die.
    // The row of pause and speed (top right), with 웨이브 재시작 on a line under its right end, shows while a wave is fought
    // (speed once the battle allows it, 웨이브 재시작 while the wave can be started over). The wave's start (Ready to Running, not
    // a resume) is called over the map with a horn. While the goal bar shows, the panel and the row (웨이브 재시작 with it) keep
    // below it where it reaches over them (TargetController.Drop); while the boss's plate is up mid-screen (kept below the goal
    // bar as the row is), the row sits level with it, or below it in a window too narrow for both side by side (BelowBoss).
    [DefaultExecutionOrder(1)] // after the goal bar's controller, so the panel keeps below the bar in the same frame
    public sealed class WaveController : MonoBehaviour
    {
        [SerializeField] WaveView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The goal bar the panel and the row of pause and speed (웨이브 재시작 under it) keep below")] TargetController goal;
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
            // Both stay up under the header (the user, 2026-12-01) unless the goal bar reaches over them: while it shows, always
            // (it is as wide as the header since 2026-12-04, '2번째로 고정시켜줘').
            float combatDrop = clear ? goal.Drop(view.Combat, view.CombatDrop, true) : 0;
            view.Lower(clear ? goal.Drop(view.NextWave, view.NextWaveDrop, true) : 0, BelowBoss(view.Combat, view.CombatDrop, combatDrop));
        }

        // The boss's plate (DefenseBossBar, the BossBarUI module: mid-screen while a boss is on the road; its holder 640x76 in
        // 남색 HUD, the game's design since 2026-12-04). It rests where the row does, under the header (top 106 at 1920x1080),
        // and the open goal bar pushes both 8 under itself (top 168 with a one-line goal); folded, the bar lets both up
        // (2026-12-04, '목표 접히면 위 버튼 올라오는 거 처럼 보스 채력바로 올려줘'). Level with the plate the row sits beside it with
        // its middle on the plate's middle (2026-12-04, '시안 1이랑 사진으로 준 UI 배치 확인해서 수정해줘': 15 lower, top 183 under
        // the open bar, 121 with it folded or hidden; never up into the goal bar). The row is pause and speed, 324 wide, 24 in from
        // the right edge (1572 to 1896 at 1920x1080, the plate 640 to 1280); 웨이브 재시작 hangs 8 under its right end, inside its
        // width (2026-12-04, '이거 아래로 내려줘'), so it clears the plate wherever the row does, and only the row is measured: level,
        // the row's middle (not the two lines') is on the plate's. The row reaches over the plate's right end (its left edge
        // within BossGap of it) only in a window narrower than about 1352 canvas units (704 + twice its width; with the canvas
        // scaler matching width and height halfway, a window taller than about 8:9; was 1660, 5:4 and narrower, with 웨이브 재시작
        // in the row), so then it keeps below the plate instead, 웨이브 재시작 under it. drop: how far down the goal bar already
        // puts the parts; lowered: how far down they are now.
        readonly Vector3[] plateCorners = new Vector3[4], partCorners = new Vector3[4];
        const float BossGap = 8; // as the goal bar's gap
        float BelowBoss(RectTransform[] parts, float lowered, float drop)
        {
            if (!DefenseBossBar.Showing || parts == null || parts.Length == 0 || !parts[0]) return drop;
            var holder = DefenseBossBar.Holder;
            if (!holder) return drop;
            holder.GetWorldCorners(plateCorners); // the plate's holder: its resting place
            var s = parts[0].lossyScale;
            float shift = (lowered - drop) * s.y; // from where the parts are to where the goal bar puts them
            float top = float.MinValue, bottom = float.MaxValue, left = float.MaxValue, right = float.MinValue;
            foreach (var r in parts)
            {
                if (!r || !r.gameObject.activeInHierarchy) continue;
                r.GetWorldCorners(partCorners);
                top = Mathf.Max(top, partCorners[1].y + shift); bottom = Mathf.Min(bottom, partCorners[0].y + shift);
                left = Mathf.Min(left, partCorners[0].x); right = Mathf.Max(right, partCorners[2].x);
            }
            if (top == float.MinValue) return drop;
            bool over = right > plateCorners[0].x - BossGap * s.x && left < plateCorners[2].x + BossGap * s.x;
            bool level = bottom < plateCorners[1].y + BossGap * s.y && top > plateCorners[0].y - BossGap * s.y;
            if (!level) return drop;
            if (over) return drop + (top - plateCorners[0].y + BossGap * s.y) / s.y;
            float middle = (top + bottom) / 2, plateMiddle = (plateCorners[0].y + plateCorners[1].y) / 2;
            return drop + Mathf.Max(0, middle - plateMiddle) / s.y;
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

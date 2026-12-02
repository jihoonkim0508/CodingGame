using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;

namespace CodingGame.Defense
{
    // The result's controller, on the ResultUI module in Defense.unity (UI.unity holds one with no battle, for editing). A
    // wave cleared, the stage cleared or lost: the banner (English call over the Korean line), then the card with what this
    // result means (rewarded blocks and robots, the stage's stars and what the next star needs, kills and leaks), a debrief
    // card per robot (DefenseDebrief), and what the claim button does (next wave, the next stage or the map, retry the wave
    // with 스테이지 처음부터 beside it, or the stage again). Over the result every tutorial line goes to the top and the card
    // keeps below it. 디버's corner beside the card (GuideController) follows Shown, Fade and CardOffset.
    public sealed class ResultController : MonoBehaviour
    {
        [SerializeField] ResultView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The DeckUI module: a rewarded robot shows as a copy of its card there")] DeckController deck;

        public bool Shown => isActiveAndEnabled && view && view.Shown;
        public float Fade => view ? view.Fade : 1;
        public Vector2 CardOffset => view ? view.CardOffset : Vector2.zero;

        BattlePhase shownPhase;
        int shownWave = -1, shownStage = -1;

        void Awake()
        {
            if (!view) return;
            view.Claimed += () => { if (battle) battle.ContinueCampaign(); };
            view.Restarted += () => { if (battle) battle.Restart(); };
            view.StarRang += n => { if (battle) battle.PlaySound("star" + n); };
            view.CoinRang += () => { if (battle) battle.PlaySound("coin-get"); };
        }

        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null || !view) return;
            var line = battle.Tutorial ? battle.Tutorial.DialogueView : null;
            // A bottom line covered the card's lower half, the debrief and its MVP (the user: 'MVP 기능이 잘 안 보임'): over the
            // result every line goes to the top, and the card moves down under it (the user: '보상 결과 윗부분이 잘린다').
            if (view.Shown && line && line.IsVisible && !line.AtTop && !line.IsCentered) line.Place(TutorialDialoguePosition.Top);
            view.KeepCardBelow(line && line.IsVisible && line.AtTop ? line.Panel : null);
            bool reward = sim.Phase == BattlePhase.Reward, ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            view.Show(reward || ended);
            if (reward || ended) Refresh(sim, reward);
            else view.End();
            view.Animate(); // after the panel is switched on and its banner started, so its first visible frame is already the start state
            shownPhase = sim.Phase; shownWave = sim.WaveIndex; shownStage = battle.Stage;
        }

        void Refresh(DefenseSimulation sim, bool reward)
        {
            bool retry = battle.CanRetryWave;
            view.ShowClaim(sim.Phase != BattlePhase.Victory || sim.CanAdvanceStage || battle.FromStageMap, reward ? (sim.WaveIndex + 1 == sim.Setup.Waves.Length ? "보상 수령 · 스테이지 완료" : "보상 수령 · 다음 준비") :
                // Two lines in one button: smaller and closer together, or the second line touched the button's edge.
                retry ? $"<size=88%>WAVE {sim.Checkpoint.Wave + 1} 다시 도전</size>\n<size=60%>배치·코드 그대로</size>" : sim.Phase != BattlePhase.Victory ? "이 스테이지 재도전" : battle.ReturnsToMap ? "스테이지 맵으로" : sim.CanAdvanceStage ? $"스테이지 {battle.Stage + 1}로 진행" : "4스테이지 완료",
                retry);
            if (shownPhase == sim.Phase && shownWave == sim.WaveIndex && shownStage == battle.Stage) return;
            // Korean first; the banner keeps the English call as a small line above it.
            bool victory = sim.Phase == BattlePhase.Victory;
            string english = reward ? $"WAVE {sim.WaveIndex + 1} CLEAR" :
                victory ? $"STAGE {battle.Stage} COMPLETE" : sim.ObjectiveFailed ? "MINIONS ESCAPED" : "CORE LOST";
            string title = reward ? $"웨이브 {sim.WaveIndex + 1} 방어 성공!" :
                victory ? $"스테이지 {battle.Stage} 클리어!" : sim.ObjectiveFailed ? "보스 전에 작은 오류 코드를 놓쳤어요" : "코어가 무너졌어요";
            if (battle.PrototypeEnded) { english = "PROTOTYPE END"; title = "프로토타입은 여기까지 개발되었어요!"; }
            if (shownPhase != sim.Phase) view.Begin($"<size=40%>{english}</size>\n{title}", sim.Phase == BattlePhase.Defeat);
            // The victory sentence on two lines: in Pretendard Bold it no longer fits the card on one and left "다." alone.
            // Most waves since the 5/7/7/10 layout hand nothing out: say what the clear still gave (the kills' coins).
            string text = reward ? (sim.PendingDrops.Count == 0 && sim.PendingRobots.Count == 0 ? "이번 웨이브는 새 블록·로봇이 없어요.\n처치로 모은 코인으로 로봇을 레벨업할 수 있어요." : "") :
                (victory ? battle.ReturnsToMap && !battle.PrototypeEnded ? $"{sim.Setup.Waves.Length}개 웨이브 방어 성공\n스테이지 맵에서 다음 스테이지를 선택하세요." : sim.CanAdvanceStage ? $"{sim.Setup.Waves.Length}개 웨이브 방어 성공\n보유 블록과 로봇을 다음 스테이지로 가져갑니다." : $"1~4스테이지, 총 {sim.Setup.CampaignWaves?.Sum(waves => waves.Length) ?? sim.Setup.Waves.Length}개 웨이브를 완료했습니다." : "방어 실패 · 배치와 코드를 바꿔 도전하세요") + $"\n\n처치 {sim.Kills}   /   돌파 {sim.Leaks}";
            if (victory) text = StarLine(sim) + "\n\n" + text;
            if (battle.PrototypeEnded)
                text = StarLine(sim) + $"\n\n스테이지 {battle.Stage} · {battle.Stage}-{sim.Setup.Waves.Length}까지가 지금 개발된 프로토타입이에요.\n다음 스테이지는 개발 중입니다.\n\n처치 {sim.Kills}   /   돌파 {sim.Leaks}";
            // The rewarded blocks as they look in the editor's palette; a block with no palette item yet keeps its name, so no reward goes unseen.
            var blocks = new List<(BlockKind, RectTransform, int)>();
            var panel = battle.CodeEditor ? battle.CodeEditor.Panel : null;
            if (reward && sim.PendingDrops != null)
                foreach (var group in sim.PendingDrops.GroupBy(k => k).OrderBy(g => g.Key))
                {
                    var source = panel == null ? null : group.Key == BlockKind.Variable ? panel.VariableTemplate : panel.Palette.FirstOrDefault(p => p.view.BaseKind == group.Key).view;
                    if (source) blocks.Add((group.Key, source.Rect, group.Count()));
                    else text = DefenseProgression.Label(group.Key) + "\n" + text;
                }
            // Robots rewarded (GameData/Award.md) as their cards in the deck, before the blocks; with no deck card, a line
            // above the blocks, like a block with no palette item.
            var robots = new List<(RobotRole, RectTransform, TMP_Text, Vector2, int)>();
            if (reward)
                foreach (var group in sim.PendingRobots.GroupBy(r => r).Reverse())
                {
                    var (card, label, size) = deck ? deck.RobotCard(group.Key) : default;
                    if (card) robots.Insert(0, (group.Key, card, label, size, group.Count()));
                    else text = battle.RoleName(group.Key) + "   x" + group.Count() + "\n" + text;
                }
            view.ShowTexts(title, text);
            view.ShowBlocks(blocks, robots);
            view.ShowStars(victory, sim.StageStars, UITheme.Sunny, UITheme.PaperDeep);
            var (headline, lines) = DefenseDebrief.Summary(sim, bot => RobotLabel(battle, sim, bot));
            float most = Mathf.Max(1, lines.Length == 0 ? 0 : lines.Max(l => l.Bot.DamageThisWave));
            view.ShowDebrief(headline, lines.Select(l => (l.Name, l.Mvp, l.Stats, l.Mvp ? ResultView.Mark.Mvp : l.Issue != DefenseDebrief.Issue.None ? ResultView.Mark.Advice : ResultView.Mark.Fine,
                l.Bot.Spec.role == RobotRole.Tank ? -1f : l.Bot.DamageThisWave / most, l.Advice)).ToList()); // the tank holds: its damage share says little
            view.Settle();
        }

        // Under the big stars: a new record or the best one, and what the next star asks for.
        string StarLine(DefenseSimulation sim)
        {
            int earned = sim.StageStars, max = sim.Setup.BaseHealth;
            int best = battle.FromStageMap ? battle.BestStarsBefore : 0; // this clear is already recorded when the screen draws
            string line = earned > best && best > 0 ? $"<color={UITheme.GoodHex}><b>새 기록!</b></color>   " : best > earned ? $"<color={UITheme.MutedHex}>최고 기록 {new string('★', best)}</color>   " : "";
            line += $"코어 {sim.BaseHealth} / {max} · " + (earned < 3 ? $"코어를 {DefenseSimulation.CoreForStars(earned + 1, max, sim.Setup.RulesConfig)} 이상 남기면 ★{earned + 1}" : "최고 등급!");
            return line;
        }
        // Robots of one kind are numbered in placement order; the same name heads the debrief line and the robot's tag (DefensePlayerHUD).
        internal static string RobotLabel(DefenseBattle battle, DefenseSimulation sim, RobotState bot)
        {
            var same = sim.Robots.Where(r => r.DefinitionIndex == bot.DefinitionIndex).ToList();
            return battle.DefinitionName(bot.DefinitionIndex) + (same.Count > 1 ? " " + (same.IndexOf(bot) + 1) : "");
        }
    }
}

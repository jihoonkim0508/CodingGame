using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;

namespace CodingGame.Defense
{
    // The result's controller, on the ResultUI module in Defense.unity (UI.unity holds one with no battle, for editing). A
    // wave cleared, the stage cleared or lost: the banner (English call over the Korean line), then the card with the
    // rewarded blocks and robots or the stage's stars, the debrief's tip on one line (DefenseDebrief), and what the claim
    // button does (next wave, the next stage or the map, retry the wave with a small 스테이지 처음부터 under the card, or the
    // stage again), and on a won wave's result that the battle can replay, 이 웨이브 다시하기 beside the claim button in the
    // card's bottom bar (DefenseBattle.CanReplayWave, RetryWave). Over the result every tutorial line goes to the top and the card
    // keeps below it. 디버's corner beside the card (GuideController) follows Shown, Fade and CardOffset.
    public sealed class ResultController : MonoBehaviour
    {
        [SerializeField] ResultView view;
        [SerializeField] DefenseBattle battle;
        [SerializeField, Tooltip("The DeckUI module: a rewarded robot shows as a copy of its card there")] DeckController deck;

        public bool Shown => isActiveAndEnabled && view && view.Shown;
        public float Fade => view ? view.Fade : 1;
        public Vector2 CardOffset => view ? view.CardOffset : Vector2.zero;

        BattlePhase shownPhase; bool shownRetry;
        int shownWave = -1, shownStage = -1;

        void Awake()
        {
            if (!view) return;
            view.Claimed += () => { if (battle) battle.ContinueCampaign(); };
            view.Restarted += () => { if (battle) battle.Restart(); };
            // 이 웨이브 다시하기: the wave from its start, this result's reward unclaimed (earned again by winning again).
            view.Replayed += () => { if (battle) battle.RetryWave(); };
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
            bool retry = battle.CanRetryWave, changed = shownPhase != sim.Phase || shownWave != sim.WaveIndex || shownStage != battle.Stage;
            // The button's words follow the phase, wave, stage and retry; the rest of what they read stands for the result.
            if (changed || retry != shownRetry)
            {
                shownRetry = retry;
                view.ShowClaim(sim.Phase != BattlePhase.Victory || sim.CanAdvanceStage || battle.FromStageMap, reward ? (sim.WaveIndex + 1 == sim.Setup.Waves.Length ? "보상 수령 · 스테이지 완료" : "보상 수령 · 다음 준비") :
                    retry ? $"WAVE {sim.Checkpoint.Wave + 1} 다시 도전" : sim.Phase != BattlePhase.Victory ? "이 스테이지 재도전" : battle.ReturnsToMap ? "스테이지 맵으로" : sim.CanAdvanceStage ? $"스테이지 {battle.Stage + 1}로 진행" : "4스테이지 완료",
                    retry);
            }
            view.ShowReplay(reward && battle.CanReplayWave);
            if (!changed) return;
            // Korean first; the banner keeps the English call as a small line above it.
            bool victory = sim.Phase == BattlePhase.Victory;
            string english = reward ? $"WAVE {sim.WaveIndex + 1} CLEAR" :
                victory ? $"STAGE {battle.Stage} COMPLETE" : sim.ObjectiveFailed ? "MINIONS ESCAPED" : "CORE LOST";
            string title = reward ? $"웨이브 {sim.WaveIndex + 1} 방어 성공!" :
                victory ? $"스테이지 {battle.Stage} 클리어!" : sim.ObjectiveFailed ? "보스 전에 작은 오류 코드를 놓쳤어요" : "코어가 무너졌어요";
            if (battle.PrototypeEnded) { english = "PROTOTYPE END"; title = "프로토타입은 여기까지 개발되었어요!"; }
            if (shownPhase != sim.Phase) view.Begin($"<size=40%>{english}</size>\n{title}", sim.Phase == BattlePhase.Defeat);
            // The card holds the title, the rewards, one line of tip and the button (2026-12-03): what 디버 says beside it
            // (DefenseDebrief.GuideSays) is not said again in sentences here. Only a reward with no picture keeps a line.
            string text = "";
            // The rewarded blocks as they look in the editor's palette; a block with no palette item yet keeps its name, so no reward goes unseen.
            var blocks = new List<(BlockKind, RectTransform, int)>();
            var panel = battle.CodeEditor ? battle.CodeEditor.Panel : null;
            CommandBlockView standIn = null;
            if (reward && sim.PendingDrops != null)
                foreach (var group in sim.PendingDrops.GroupBy(k => k).OrderBy(g => g.Key))
                {
                    var source = panel == null ? null : group.Key == BlockKind.Variable ? panel.VariableTemplate : panel.Palette.FirstOrDefault(p => p.view.BaseKind == group.Key).view;
                    // is_dead() has no palette item (it is picked after `enemy.`): a stand-in enemy.is_dead() block for its picture,
                    // gone once copied (2026-12-05, 'is_dead()는 블록임시로 만들어서 적용해').
                    if (!source && panel && group.Key == BlockKind.IsDead)
                        source = standIn = panel.CreateBlock(new CodeBlock(BlockKind.IsDead, "", new CodeBlock(BlockKind.Variable, "enemy")), panel.transform);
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
            view.ShowBlocks(blocks, robots, kind => sim.Available(kind) > 0); // owned already: no NEW badge (시안4)
            if (standIn) { standIn.gameObject.SetActive(false); Destroy(standIn.gameObject); }
            view.ShowStars(victory, sim.StageStars, UITheme.Sunny, UITheme.PaperDeep);
            // No tip on a stage clear, its last wave's reward or the stars (2026-12-05, '보상창 다음웨이브팁을 스테이지 클리어할때는
            // 안뜨도록해', '별보여주는 창에서 다음웨이브팁 삭제'): there is no next wave to try it on.
            bool cleared = victory || reward && sim.WaveIndex + 1 == sim.Setup.Waves.Length;
            view.ShowTip(OneLine(DefenseDebrief.Summary(sim, bot => RobotLabel(battle, sim, bot), !cleared).headline));
            // Beside the card (2026-12-03, '다른창'): a stage clear's record and kills; a defeat's kills only; a wave's reward none.
            string counts = $"처치 {sim.Kills}   /   돌파 {sim.Leaks}";
            view.ShowStats(reward ? "" : victory ? StarLine(sim) + "\n" + counts : counts);
            view.Settle();
        }

        // A new record (or the best one), then the core left and what the next star asks for.
        string StarLine(DefenseSimulation sim)
        {
            int earned = sim.StageStars, max = sim.Setup.BaseHealth;
            int best = battle.FromStageMap ? battle.BestStarsBefore : 0; // this clear is already recorded when the screen draws
            string record = earned > best && best > 0 ? "<color=#8CE99A><b>새 기록!</b></color>\n" : best > earned ? $"최고 기록 {new string('★', best)}\n" : "";
            return record + $"코어 {sim.BaseHealth} / {max} · " + (earned < 3 ? $"코어를 {DefenseSimulation.CoreForStars(earned + 1, max, sim.Setup.RulesConfig)} 이상 남기면 ★{earned + 1}" : "최고 등급!");
        }
        // The tip on one line: its label (and robot) with only the advice's last sentence, the fix to try.
        internal static string OneLine(string headline)
        {
            const string label = "</color> "; // then "· " after 다시 도전 팁, nothing after TIP:
            int start = headline.IndexOf(label, System.StringComparison.Ordinal);
            if (start < 0) return headline;
            start += label.Length;
            if (string.CompareOrdinal(headline, start, "· ", 0, 2) == 0) start += 2;
            int name = headline.IndexOf(": ", start, System.StringComparison.Ordinal), body = name > 0 ? name + 2 : start;
            int last = headline.LastIndexOf(". ", System.StringComparison.Ordinal);
            return last >= body ? headline.Substring(0, body) + headline.Substring(last + 2) : headline;
        }
        // Robots of one kind are numbered in placement order; the same name heads the debrief line and the robot's tag (DefensePlayerHUD).
        internal static string RobotLabel(DefenseBattle battle, DefenseSimulation sim, RobotState bot)
        {
            int count = 0, at = 0;
            foreach (var r in sim.Robots) if (r.DefinitionIndex == bot.DefinitionIndex) { count++; if (r == bot) at = count; }
            return battle.DefinitionName(bot.DefinitionIndex) + (count > 1 ? " " + at : "");
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The reward window with a rewarded robot shown as its deck card: 1-1 (근접 로봇), 1-5 (two robot kinds and blocks).
    // TestResults/Editor/rewardrobots/NN_*.png, 1920x1080. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunRewardRobots -logFile reward.log
    public static partial class ScreenTour
    {
        public static void RunRewardRobots() => Start("TestResults/Editor/rewardrobots", RewardRobots());

        static IEnumerator RewardRobots()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no cyan stand-in shaders
            foreach (var (stage, wave) in new[] { (1, 1), (1, 5) })
            {
                DevTest.PlayDefense(stage, wave, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false }); // the core holds: the wave always ends in its reward
                yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
                yield return Seconds(1);
                DevTest.AutoDeploy();
                DevTest.Battle.StartBattle(); DevTest.RunWave();
                yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
                yield return Seconds(4);
                Debug.Log($"[RewardRobots] {stage}-{wave} ended: {DevTest.Sim.Phase}, rewards {DevTest.Sim.PendingDrops.Count}+{DevTest.Sim.PendingRobots.Count}");
                yield return Shot($"{stage}-{wave}_reward");
            }
            ShaderUtil.allowAsyncCompilation = async;
        }

        // Every wave's reward blocks in the reward window, each right after a result with nothing in it (as 2-2's after 2-1's,
        // which hid the list: its blocks measured hidden piled up at their minimum sizes, 2026-12-04), with a short and the
        // longest tip in turn. Logs per wave whether a picture has no size, is not as wide as its block, spills its words or
        // slots out of its block or overlaps another, and whether the tip runs into the reward window or the claim button.
        // TestResults/Editor/rewardblocks/NN_S-W.png. Batchmode without -nographics:
        //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunRewardBlocks -logFile rewardblocks.log
        [MenuItem("Tools/Develop/보상 블록 검사")]
        public static void RunRewardBlocks() => Start("TestResults/Editor/rewardblocks", RewardBlocks());

        static IEnumerator RewardBlocks()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DevTest.PlayDefense(2, 1, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(1);
            DevTest.AutoDeploy();
            DevTest.Battle.StartBattle(); DevTest.RunWave();
            yield return Until(() => DevTest.Sim.Phase != BattlePhase.Running, 60);
            yield return Seconds(3); // 2-1's result, nothing in it: the list hidden, the banner gone
            var view = Object.FindFirstObjectByType<ResultView>();
            var panel = DevTest.Battle.CodeEditor ? DevTest.Battle.CodeEditor.Panel : null;
            var deck = Object.FindFirstObjectByType<DeckController>();
            var rects = view.GetComponentsInChildren<RectTransform>(true);
            RectTransform Named(string name) => rects.FirstOrDefault(r => r.name == name);
            var scroll = Named("RewardScroll"); var claim = Named("Claim"); var tip = Named("Debrief");
            Debug.Log($"[RewardBlocks] 2-1 ended {DevTest.Sim.Phase}, reward list shown {scroll.gameObject.activeSelf} (an empty result hides it)");
            string[] tips = { "<color=#FFE066><b>다음 웨이브 팁</b></color> · 로봇을 더 놓거나 길이 꺾이는 곳 가까이 옮겨 보세요.",
                "<color=#FFE066><b>다음 스테이지 팁</b></color> · 원거리 로봇 2: 적이 올 때 로봇 아래 '실행'을 눌러 다시 부르거나 함수 안에 공격 블록을 더 넣어 보세요." };
            int problems = 0, shown = 0;
            foreach (var lesson in DevTest.Sim.Setup.Progression.lessons.Where(l => l.rewards.Length > 0).OrderBy(l => l.stage).ThenBy(l => l.wave))
            {
                // The result before it: nothing in the list.
                view.ShowTexts("", ""); view.ShowBlocks(null); view.ShowTip(""); view.Settle();
                bool hidden = !scroll.gameObject.activeSelf;
                // This wave's reward as ResultController gives it.
                var blocks = lesson.rewards.Select(r => DefenseProgression.Canonical(r.kind)).GroupBy(k => k).OrderBy(g => g.Key)
                    .Select(g => (g.Key, source: g.Key == BlockKind.Variable ? panel.VariableTemplate : panel.Palette.FirstOrDefault(p => p.view.BaseKind == g.Key).view, g.Count()))
                    .Where(b => b.source).Select(b => (b.Key, b.source.Rect, b.Item3)).ToList();
                var robots = new List<(RobotRole, RectTransform, TMP_Text, Vector2, int)>();
                foreach (var stock in lesson.rewardRobots ?? new RobotStock[0])
                {
                    var (card, label, size) = deck ? deck.RobotCard(stock.role) : default;
                    if (card) robots.Add((stock.role, card, label, size, stock.count));
                }
                view.ShowTexts($"웨이브 {lesson.wave} 방어 성공!", ""); view.ShowBlocks(blocks, robots); view.ShowTip(tips[shown++ % 2]); view.Settle();
                Canvas.ForceUpdateCanvases();
                var found = new List<string>();
                var list = Named("Reward blocks");
                var copies = RewardPictures(list);
                for (int i = 0; i < copies.Count; i++)
                {
                    var copy = copies[i];
                    if (copy.rect.width < 1 || copy.rect.height < 1) found.Add($"{copy.name} has no size {copy.rect.size}");
                    var block = copy.GetComponentInChildren<CommandBlockView>();
                    if (block)
                    {
                        var picture = (RectTransform)block.transform.parent; // the copy itself in 시안0, the picture in its slot in the other looks
                        if (Mathf.Abs(picture.rect.width - block.preferredWidth) > 1 || Mathf.Abs(picture.rect.height - block.preferredHeight) > 1)
                            found.Add($"{copy.name} drawn {picture.rect.size}, its block is {block.preferredWidth:0}x{block.preferredHeight:0}");
                        var outer = World(block.Rect); var header = block.Rect.Find("Header");
                        if (header) foreach (RectTransform part in header)
                            if (part.gameObject.activeInHierarchy && !Inside(World(part), outer)) found.Add($"{copy.name}: {part.name} out of its block");
                    }
                    var a = Local(copy);
                    for (int j = 0; j < i; j++) if (a.Overlaps(Local(copies[j]))) found.Add($"{copy.name} overlaps {copies[j].name}");
                }
                if (tip.gameObject.activeSelf)
                {
                    var line = World(tip);
                    if (line.yMin < World(claim).yMax - .5f) found.Add("the tip runs into the claim button");
                    if (scroll.gameObject.activeSelf && line.yMax > World(scroll).yMin + .5f) found.Add("the tip runs into the reward window");
                }
                if (!hidden) found.Add("the empty result before it did not hide the list (the case this checks)");
                problems += found.Count;
                Debug.Log($"[RewardBlocks] {lesson.stage}-{lesson.wave} {string.Join(", ", copies.Select(c => $"{PictureName(c)} {c.rect.width:0}x{c.rect.height:0}"))}: " +
                    (found.Count == 0 ? "ok" : string.Join("; ", found)));
                yield return Shot($"{lesson.stage}-{lesson.wave}");
            }
            Debug.Log($"[RewardBlocks] {(problems == 0 ? "all waves ok" : problems + " problems")}");
            if (problems > 0) failed = true;
            ShaderUtil.allowAsyncCompilation = async;
        }
        // The reward window's pictures as laid out: 시안0's block and card copies (not their counts), the other looks' slots (not
        // 시안2's headings), shown ones only.
        static List<RectTransform> RewardPictures(RectTransform list) => list ? list.Cast<Transform>().Select(t => (RectTransform)t)
            .Where(t => t.gameObject.activeSelf && t.name != "Count" && t.name != "Heading").ToList() : new List<RectTransform>();
        // A picture's name: the copy's (in a slot, the copy inside it), without "(preview)" or "(copy)".
        static string PictureName(RectTransform picture)
        {
            var copy = picture.name == "Reward slot" ? picture.Cast<Transform>().FirstOrDefault(t => t.name.EndsWith(" (preview)") || t.name.EndsWith(" (copy)")) ?? picture : picture;
            return copy.name.Replace(" (preview)", "").Replace(" (copy)", "");
        }
        static readonly Vector3[] worldCorners = new Vector3[4];
        static Rect World(RectTransform r) { r.GetWorldCorners(worldCorners); return Rect.MinMaxRect(worldCorners[0].x, worldCorners[0].y, worldCorners[2].x, worldCorners[2].y); }
        static bool Inside(Rect part, Rect outer) => part.xMin >= outer.xMin - 2 && part.xMax <= outer.xMax + 2 && part.yMin >= outer.yMin - 2 && part.yMax <= outer.yMax + 2;
        // In the list's space, unscaled (the pop animation scales the pictures).
        static Rect Local(RectTransform r) => new Rect(r.anchoredPosition - Vector2.Scale(r.rect.size, r.pivot), r.rect.size);
    }
}

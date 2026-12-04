using System;
using System.Linq;
using System.Text;
using CodingGame.BlockCoding;

namespace CodingGame.Defense
{
    // The wave result's robot debrief: what each robot did and the one thing most worth fixing, so the player can read
    // why the wave went the way it did (code → result) before trying again.
    public static class DefenseDebrief
    {
        // Most serious first; the headline picks the first robot with the smallest issue.
        public enum Issue { NoCode, Fault, NoEnemyInRange, NeverActed, LoopSpun, OutOfRuns, Reduced, None }
        // Enemies this wave let through (a wave has no time limit, so none are left alive at its end).
        public static int Missed(DefenseSimulation sim) => sim.WaveLeaks;

        public static Issue Diagnose(DefenseSimulation sim, RobotState bot)
        {
            // A tank's job is the road: one that held nobody stood too far from it, code or not.
            if (bot.Spec.role == RobotRole.Tank && bot.HeldThisWave == 0) return Issue.NoEnemyInRange;
            if (bot.Program == null || bot.Program.IsEmpty) return Issue.NoCode;
            if (bot.Program.Fault != null) return Issue.Fault;
            if (bot.ActionsThisWave == 0) return bot.SawEnemyThisWave ? Issue.NeverActed : Issue.NoEnemyInRange;
            // The function ended while enemies still got by. A for loop counts turns, not attacks: half its turns or more without
            // one spent the count on false conditions.
            if (!bot.Program.Running && Missed(sim) > 0)
                return bot.LoopTurnsThisWave >= 2 * Math.Max(1, bot.ActionsThisWave) ? Issue.LoopSpun : Issue.OutOfRuns;
            if (!Rules.Native(bot.Spec.role, bot.Action)) return Issue.Reduced;
            return Issue.None;
        }

        public static string Advice(DefenseSimulation sim, RobotState bot, Issue issue)
        {
            switch (issue)
            {
                case Issue.NoCode: return bot.Spec.role == RobotRole.Tank ? "코드가 없어 길을 막지 못했어요. while True: 안에 block()을 넣으면 방패로 길을 막아요."
                    : "코드가 없어 아무것도 하지 않았어요. 로봇을 클릭해 '개발'에서 코드를 넣어 보세요.";
                case Issue.Fault: return "코드가 실행 중에 멈췄어요: " + bot.Program.Fault;
                case Issue.NoEnemyInRange: return bot.Spec.role == RobotRole.Tank ? "적을 한 번도 붙잡지 못했어요. 적이 지나가는 길 위에 세워 보세요."
                    : "사거리 안에 적이 한 번도 들어오지 않았어요. 길 가까이 옮겨 보세요.";
                case Issue.NeverActed:
                    return bot.Program.BlockCount(BlockKind.If) > 0
                        ? "적이 사거리에 들어왔지만 공격하지 않았어요. if 조건이 참이 되는 값인지 확인해 보세요."
                        : "적이 사거리에 들어왔지만 공격 명령이 실행되지 않았어요. 공격 블록과 대상 칸을 확인해 보세요.";
                case Issue.LoopSpun:
                    return $"반복문이 {bot.LoopTurnsThisWave}번 도는 동안 공격은 {bot.ActionsThisWave}번뿐이었어요. if 조건이 거짓이거나 노린 적이 이미 사라져도 반복 횟수는 줄어요. " +
                        (sim.Owned(BlockKind.While) > 0 ? "끝까지 공격하려면 while True를 써 보세요." : "range() 횟수를 늘리거나 함수가 끝나면 로봇 아래 '실행'으로 다시 불러 보세요.");
                case Issue.OutOfRuns:
                    return $"함수가 끝나 멈춰 있었어요(이번 웨이브 {bot.Program.CompletedRuns}번 실행). 적이 올 때 로봇 아래 '실행'을 눌러 다시 부르거나 " +
                        (sim.LoopsUnlocked ? "반복문으로 계속 공격하게 해 보세요." : "함수 안에 공격 블록을 더 넣어 보세요.");
                case Issue.Reduced: return $"이 로봇의 공격이 아니라 피해가 {sim.Setup.RulesConfig.reducedStrength:0%}만 들어갔어요. 이 로봇은 {DefenseProgression.Label(DefenseProgression.ActionBlock(bot.Spec.NativeAction))}가 제일 강해요.";
                default: return null;
            }
        }

        // The tag over a robot's head: missing or stopped code at any time, and in battle a function that has ended (the robot
        // waits for its Play button). Null: nothing to show.
        public static string LiveStatus(DefenseSimulation sim, RobotState bot)
        {
            if (bot.AutoExecute) return null;
            if (bot.Program == null || bot.Program.IsEmpty) return sim.Setup.PlayerFlow ? "<color=#E8590C>코드 없음</color>" : null;
            if (bot.Program.Fault != null) return "<color=#E03131>코드 오류</color>";
            if (sim.Phase != BattlePhase.Running && sim.Phase != BattlePhase.Paused) return null;
            return bot.Program.Running ? null : "<color=#E8590C>함수 끝</color>";
        }
        // On the result screen: the robot's debrief name over its head, yellow when the debrief has advice for it.
        public static string ResultTag(DefenseSimulation sim, RobotState bot, string name) => Tag(Diagnose(sim, bot) == Issue.None ? "1971C2" : "E8590C", name);
        // The HUD draws the dark backing as an Image: TMP's <mark> is an overlay on top of the letters.
        static string Tag(string color, string text) => $"<color=#{color}>{text}</color>";

        // One robot's part of the debrief. Advice is null for the robot the headline already speaks about.
        public sealed class Line
        {
            public RobotState Bot;
            public Issue Issue;
            public string Name, Stats, Advice;
            public bool Mvp;
        }
        // The headline (rich text) and a line per robot, for the reward panel's cards.
        public static (string headline, Line[] lines) Summary(DefenseSimulation sim, Func<RobotState, string> name, bool tips = true)
        {
            if (sim.Robots.Count == 0) return ("", Array.Empty<Line>());
            var issues = sim.Robots.Select(bot => (bot, issue: Diagnose(sim, bot))).ToList();
            var worst = issues.OrderBy(x => x.issue).First();
            var mvp = sim.Robots.OrderByDescending(bot => bot.DamageThisWave).First();
            int missed = Missed(sim);
            // A won wave's tip reads "TIP: …" (2026-12-05, '이름을 TIP: --- 로 바꿔'). tips false: no tip line at all (the result
            // screen's stage clear), the headline empty unless it praises the wave.
            string tip = !tips ? null : sim.Phase == BattlePhase.Defeat ? "<color=#FFE066><b>다시 도전 팁</b></color> · "
                : sim.Phase == BattlePhase.Victory ? "<color=#FFE066><b>다음 스테이지 팁</b></color> · " : "<color=#FFE066><b>TIP:</b></color> ";
            // The headline carries the most serious robot's advice, so that robot's line below shows only its numbers. Only the
            // label is coloured, light enough for the blue result panel: orange and green text there had the panel's lightness
            // (contrast 1.1) and looked broken (play feedback).
            string headline = worst.issue != Issue.None ? (tip == null ? "" : $"{tip}{name(worst.bot)}: {Advice(sim, worst.bot, worst.issue)}")
                : missed == 0 ? $"<color=#8CE99A><b>완벽 방어!</b></color> MVP {name(mvp)} · 피해 {mvp.DamageThisWave:0}"
                : tip == null ? "" : $"{tip}모든 로봇이 일했지만 {missed}마리를 놓쳤어요. 로봇을 더 놓거나 길이 꺾이는 곳 가까이 옮겨 보세요.";
            var lines = issues.Select(x => new Line
            {
                Bot = x.bot, Issue = x.issue, Name = name(x.bot), Mvp = x.bot == mvp && mvp.DamageThisWave > 0,
                Stats = x.bot.Spec.role == RobotRole.Tank ? $"붙잡기 {x.bot.HeldThisWave} · 방패 {x.bot.ActionsThisWave}" + (x.bot.KnockedThisWave > 0 ? $" · 쓰러짐 {x.bot.KnockedThisWave}" : "")
                    : $"공격 {x.bot.ActionsThisWave} · 피해 {x.bot.DamageThisWave:0} · 처치 {x.bot.KillsThisWave}",
                Advice = x.bot == worst.bot ? null : Advice(sim, x.bot, x.issue),
            }).ToArray();
            return (headline, lines);
        }

        // 디버's word beside the result panel: cheer a clean wave, own up to a leak, and after a loss point at the fix.
        public static (GuideMood mood, string line) GuideSays(DefenseSimulation sim)
        {
            switch (sim.Phase)
            {
                case BattlePhase.Defeat: return (GuideMood.Determined, "아직 안 끝났어!\n팁 보고 코드를 고쳐서 다시 가자.");
                case BattlePhase.Victory:
                    int stars = sim.StageStars;
                    return stars >= 3 ? (GuideMood.Happy, "별 세 개다!\n코어가 끄떡없이 버텼어!")
                        : (GuideMood.Happy, $"이 구역은 지켜 냈어!\n코어를 {DefenseSimulation.CoreForStars(stars + 1, sim.Setup.BaseHealth, sim.Setup.RulesConfig)} 이상 지키면 별 하나 더!");
                default:
                    if (sim.WaveLeaks > 0) return (GuideMood.Worried, $"{sim.WaveLeaks}마리가 코어까지 갔어.\n팁 보고 길목을 다시 막자!");
                    return (GuideMood.Happy, "완벽 방어!\n한 마리도 못 지나갔어!");
            }
        }

        // The same as one rich-text block: headline, then each robot's numbers with its advice under them.
        public static string Report(DefenseSimulation sim, Func<RobotState, string> name)
        {
            var (headline, lines) = Summary(sim, name);
            var text = new StringBuilder(headline);
            foreach (var line in lines)
            {
                text.Append($"\n\n<b>{line.Name}</b>   {line.Stats}");
                if (line.Advice != null) text.Append($"\n<color=#6B7085><size=90%>{line.Advice}</size></color>");
            }
            return text.ToString();
        }
    }
}

using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 보스 출현 시안 (2026-12-04, the user: '이 애니메이션이 나올때 너무 아래로 보여주는 게 큰 거 같아 가운데로 바뀌면 좋을 거 같은데 그럼
    // 보스 출현이라는 글자랑 겹칠 거 같아서 보스 출현 다 다르게 영상 뽑아서 보여줘 그 중에서 선택할게'): the boss's real entrance on 1-5's boss
    // wave filmed in each DefenseBossWarning.Look, then the recommended look on stage 2's boss wave, as PNG frames (no FFmpeg
    // on the team's machine): 시안/2026-12-04/보스 출현/frames/시안N_<name>/0000.png ... 960 wide at 20 fps, with times.txt
    // (each frame's GameClock time) and entrance.txt (the entrance's first beat), one log line a look. The wave runs at 4x
    // until every minion is out and at most one is left, then at 1x from there: the last minion falls (finished off after
    // Lead seconds if it is still up) and the boss comes; the frames run on until Tail after the battle lets go, the camera
    // back by then. Capture~/boss_gifs.py makes the GIFs. Needs the Game view (the windowed Editor), which the tour sets to
    // 1920x1080 as the other tours do; it leaves Play by itself and puts the look back. About three and a half minutes (six
    // looks since 시안5 가운데 띠, the default, came: 2026-12-04, '경고 표시 가운데로 오게해줘', '보스 등장 애니메이션 너무
    // 하이앵글이야'). RunDefault films only the default (RecommendedLook) on 1-5 and stage 2, about a minute; the other looks'
    // folders are left as they were. Since stage 2's shot turns as 1-5's (2026-12-04, '2스테이지 보스도 1스테이지 보스처럼 카메라
    // 회전 다시 하도록 해줘') both log the same turn, pitch and side of the road (-75°, 28°, 15°); 2-7 its hidden share.
    //   unity command eval_file: CodingGame.Defense.Editor.BossEntranceLooks.Run();
    //   unity command eval_file: CodingGame.Defense.Editor.BossEntranceLooks.RunDefault();
    public static class BossEntranceLooks
    {
        [MenuItem("Tools/Develop/보스 출현 시안 촬영")]
        public static void Run() => ScreenTour.RunBossEntranceLooks();
        [MenuItem("Tools/Develop/보스 출현 기본 촬영")]
        public static void RunDefault() => ScreenTour.RunBossEntranceLooks(true);
    }

    public static partial class ScreenTour
    {
        const string BossLooksFolder = "시안/2026-12-04/보스 출현/frames";
        const double BossLead = 2.5, BossTail = .8;

        public static void RunBossEntranceLooks(bool onlyDefault = false)
        {
            var was = DefenseBossWarning.Look;
            // The look is a static: put back once Play is over, however the tour ended.
            void PutBack(PlayModeStateChange state)
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                DefenseBossWarning.Look = was; EditorApplication.playModeStateChanged -= PutBack;
            }
            EditorApplication.playModeStateChanged += PutBack;
            DefenseSelectionCamera.InputLocked = true; // the tour's end lets go of it
            Start(BossLooksFolder, BossLooks(onlyDefault));
        }

        static string LookFolder(BossEntranceLook look) => $"시안{(int)look}_{DefenseBossWarning.LookNames[(int)look]}";

        static IEnumerator BossLooks(bool onlyDefault)
        {
            foreach (BossEntranceLook look in System.Enum.GetValues(typeof(BossEntranceLook)))
                if (!onlyDefault || look == DefenseBossWarning.RecommendedLook)
                    yield return FilmBossLook(look, 1, 5, Path.Combine(BossLooksFolder, LookFolder(look)));
            var best = DefenseBossWarning.RecommendedLook;
            yield return FilmBossLook(best, 2, 0, Path.Combine(BossLooksFolder, "2스테이지_" + LookFolder(best)));
        }

        // One look on a stage's boss wave (`wave` 0: whichever wave of the stage has a boss).
        static IEnumerator FilmBossLook(BossEntranceLook look, int stage, int wave, string into)
        {
            string name = $"{LookFolder(look)} {stage}-";
            DefenseBossWarning.Look = look;
            var options = Sandbox.Copy(); options.baseDamage = false;
            DevTest.PlayDefense(stage, wave > 0 ? wave : 1, true, options);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            int bossWave = System.Array.FindIndex(DevTest.Sim.Setup.Waves, groups => groups.Any(g => g.Boss));
            if (bossWave < 0) { Debug.LogWarning($"[BossEntranceLooks] stage {stage} has no boss wave"); failed = true; yield break; }
            if (DevTest.Sim.WaveIndex != bossWave)
            {
                DevTest.PlayDefense(stage, bossWave + 1, true, options);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading && DevTest.Sim.WaveIndex == bossWave, 120);
            }
            name += bossWave + 1;
            yield return Seconds(.5);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            foreach (var mark in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None)) if (mark.name == "Dev") mark.enabled = false;
            battle.StartBattle(); DevTest.Speed(4);
            // Every minion of the wave out and at most one still up: the boss is next.
            bool Near()
            {
                var groups = sim.CurrentWave; var counts = Private<int[]>(sim, "groupCounts");
                for (int i = 0; i < groups.Count; i++) if (!groups[i].Boss && counts[i] < groups[i].Count) return false;
                return sim.Enemies.Count(e => e.Active && !e.Boss) <= 1;
            }
            yield return Until(() => battle.EditorBossEntered || sim.Phase != BattlePhase.Running || Near(), 180);
            DevTest.Speed(1);
            if (sim.Phase != BattlePhase.Running && !battle.EditorBossEntered)
            { Debug.LogWarning($"[BossEntranceLooks] {name}: the wave ended ({sim.Phase}) before its boss"); failed = true; yield break; }
            bool replay = battle.EditorBossEntered; // it came in a 4x frame: the entrance again once it is over
            if (replay) yield return Until(() => !battle.BossEntering, 10);
            PlayRecorder.StartFrames(into, 960, 20);
            if (replay)
            {
                yield return Seconds(1.5);
                battle.EditorReplayBossEntrance(DefenseBossWarning.Style);
            }
            else
            {
                yield return Until(() => battle.EditorBossEntered, BossLead);
                if (!battle.EditorBossEntered)
                {
                    // The last minion is still walking: it falls as a robot's blow would fell it.
                    var fall = typeof(DefenseSimulation).GetMethod("Fall", BindingFlags.NonPublic | BindingFlags.Instance);
                    foreach (var minion in sim.Enemies.Where(e => e.Active && !e.Boss).ToArray()) fall.Invoke(sim, new object[] { minion, 0 });
                    yield return Until(() => battle.EditorBossEntered, 3);
                }
            }
            if (!battle.EditorBossEntered)
            { Debug.LogWarning($"[BossEntranceLooks] {name}: no boss — " + PlayRecorder.Stop()); failed = true; yield break; }
            float began = Private<float>(battle, "bossEntranceUntil") - DefenseBossWarning.Seconds;
            int before = PlayRecorder.FramesTaken;
            yield return Until(() => GameClock.Now >= began + DefenseBossWarning.Seconds + BossTail, 15);
            var saved = PlayRecorder.Stop();
            File.WriteAllText(Path.Combine(into, "entrance.txt"), began.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + "\n");
            // How the shot looked at the boss too (2026-12-04, after 2-7's capture, '보스 등장 애니메이션 너무 하이앵글이야 4번째
            // 사진처럼 각도를 바꿔줘'): the turn from the player's heading, the rise and the pitch, the share of the boss props hide.
            // And (the same day, '2스테이지 보스도 1스테이지 보스처럼 카메라 회전 다시 하도록 해줘') where the camera stands from the
            // boss's road, so 1-5 and stage 2 compare from their own gates (both 15° expected), and whether the props over it
            // leave the body's middle in view (none clear on 2-7: the coral pillar over the south arm, a mug before a foot).
            var c = System.Globalization.CultureInfo.InvariantCulture;
            float road = DefenseSelectionCamera.FramedRoad;
            string way = string.Format(c, "turn {0:0}°, rise {1:0}° (pitch {2:0}°), {3}hidden {4:0.000}{5}", DefenseSelectionCamera.FramedTurn,
                DefenseSelectionCamera.FramedRise, DefenseSelectionCamera.FramedPitch, float.IsNaN(road) ? "" : string.Format(c, "{0:0}° round from its road, ", road),
                DefenseSelectionCamera.FramedHidden,
                DefenseSelectionCamera.FramedClear ? "" : DefenseSelectionCamera.FramedBody ? " (no clear way; the least blocked, some of the body's middle hidden)" :
                " (not clear; the body's middle in view, props over its sides or feet)");
            Debug.Log($"[BossEntranceLooks] {name}{(replay ? " (replayed)" : "")}: the entrance from frame {before}, camera {DefenseSelectionCamera.FramedBoss}, {way} — {saved}");
        }
    }
}

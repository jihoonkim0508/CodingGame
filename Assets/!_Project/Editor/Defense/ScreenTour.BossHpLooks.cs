using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.LowLevel;

namespace CodingGame.Defense.Editor
{
    // 보스 체력 시안 (2026-12-04, the user: '보스 피 깎이는 거 시안 여러 개 영상 찍어서 보여줘'): every DefenseBossBar.Look filmed on the
    // same hits, as PNG frames cropped round the boss's plate at the screen's own pixels (1920x1080, so its text is sharp):
    // 시안/2026-12-04/보스 체력/frames/시안N_<name>/0000.png ... at 20 fps, with times.txt (each frame's GameClock time), start.txt
    // (the hits' zero), beats.txt (when each beat of the hits starts) and hits.txt (each hit: planned, landed, damage, health
    // after, beat). One log line a look. Capture~/boss_hp_gifs.py makes the GIFs.
    // Each look plays 1-5's boss wave with no robots and no enemy walking: its minions are struck down as they come at 20x,
    // the boss enters, the plate comes up, then the battle stands still (timeScale 0; the plate runs on GameClock) and the
    // hits below go into the boss through the simulation's own Hit, as a robot's would, from the player loop before the
    // game's Update, each on the first frame at or past its time less half a frame: every look gets them on the same frames.
    // Needs the Game view (the windowed Editor), which the tour sets to 1920x1080; it leaves Play by itself and puts the
    // look, the speed and the player loop back. About two minutes.
    //   unity command eval_file: CodingGame.Defense.Editor.BossHpLooks.Run();
    public static class BossHpLooks
    {
        [MenuItem("Tools/Develop/보스 체력 시안 촬영")]
        public static void Run() => ScreenTour.RunBossHpLooks();
    }

    public static partial class ScreenTour
    {
        const string BossHpFolder = "시안/2026-12-04/보스 체력/frames";
        const int HpFps = 20;
        // The frame round the plate's holder (640 x 76 canvas units in 남색 HUD, the game's design since 2026-12-04; 680 x 80 in
        // Current): the goal bar above, the falling numbers and pieces below.
        const float HpCropSide = 80, HpCropTop = 80, HpCropBottom = 110;
        // The hits are in 1-5's boss's health (183.68: '/ 184'), scaled to another boss's.
        const float HpBossHealth = 183.68f;
        // From the hits' zero: the last hit, then the fall (DefenseBossBar's FallSeconds, 1.35) and a breath after.
        const float HpKillAt = 10.9f, HpEnd = HpKillAt + 1.35f + .75f;

        // (seconds from the zero, damage, beat): damage 0 only marks a beat. 184 → 150.7 (82%) → 116.8 (64%) → 76.2 (41%) →
        // 49.7 (27%, under the 30% pulse) → 39.8 (22%) → 0.
        static readonly (float at, float damage, string beat)[] HpHits = HpPlan();
        static (float, float, string)[] HpPlan()
        {
            var hits = new List<(float, float, string)> { (0, 0, "가득") };
            for (int i = 0; i < 10; i++) hits.Add((.6f + i * .2f, 3.3f, "① 작은 타격 연속"));
            hits.Add((2.6f, 0, "멈춤"));
            hits.Add((3.6f, 33.9f, "② 큰 한 방 (-33.9)"));
            hits.Add((3.8f, 0, "멈춤"));
            float[] burst = { 5.2f, 7.4f, 4.6f, 9.1f, 6.3f, 8 };
            for (int i = 0; i < burst.Length; i++) hits.Add((5.4f + i * .1f, burst[i], "③ 몰아치기"));
            hits.Add((6.1f, 0, "멈춤"));
            hits.Add((7.0f, 12.5f, "④ 저체력으로")); hits.Add((7.5f, 14, "④ 저체력으로"));
            hits.Add((7.7f, 0, "저체력 (붉은 맥박)"));
            for (int i = 0; i < 3; i++) hits.Add((9.3f + i * .2f, 3.3f, "저체력에서 작은 타격"));
            hits.Add((9.9f, 0, "멈춤"));
            hits.Add((HpKillAt, 999, "⑤ 마무리 (격파)"));
            return hits.ToArray();
        }

        public static void RunBossHpLooks()
        {
            var was = DefenseBossBar.Look;
            // The look is a static, the hook in the player loop outlives Play: both put back once Play is over, however it ended.
            void PutBack(PlayModeStateChange state)
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                DefenseBossBar.Look = was; HpDisarm(); EditorApplication.playModeStateChanged -= PutBack;
            }
            EditorApplication.playModeStateChanged += PutBack;
            DefenseSelectionCamera.InputLocked = true; // the tour's end lets go of it
            Start(BossHpFolder, BossHpSteps());
        }

        static IEnumerator BossHpSteps()
        {
            hpResults.Clear();
            foreach (BossHpLook look in System.Enum.GetValues(typeof(BossHpLook)))
            {
                // Play stopped by hand: the tour ends there rather than starting Play again for the next look.
                if (hpResults.Count > 0 && !EditorApplication.isPlaying) { Debug.LogWarning("[BossHpLooks] Play was stopped: the tour ends here"); failed = true; yield break; }
                yield return FilmBossHp(look);
            }
            DevTest.Speed(1);
            Debug.Log($"[BossHpLooks] {hpResults.Count(r => r)}/{hpResults.Count} looks filmed → {Path.GetFullPath(BossHpFolder)}" +
                " · GIFs: python \"Assets/!_Project/Editor/Defense/Capture~/boss_hp_gifs.py\"");
        }
        static readonly List<bool> hpResults = new List<bool>();

        static IEnumerator FilmBossHp(BossHpLook look)
        {
            string name = $"시안{(int)look}_{DefenseBossBar.LookNames[(int)look]}", into = Path.Combine(BossHpFolder, name);
            hpResults.Add(false);
            DefenseBossBar.Look = look;
            yield return BossPlateUp("BossHpLooks", name);
            var boss = plateBoss;
            if (boss == null) yield break;
            var sim = DevTest.Sim;
            var crop = HpCrop();
            PlayRecorder.StartFrames(into, crop.width, HpFps, crop);
            HpArm(sim, boss);
            yield return Until(() => !float.IsNaN(hpStart) && GameClock.Now >= hpStart + HpEnd, HpEnd + 15);
            float start = hpStart; int next = hpNext, late = hpLate; var landed = hpLanded.ToList();
            HpDisarm();
            string saved = PlayRecorder.Stop();
            if (float.IsNaN(start)) { Debug.LogWarning($"[BossHpLooks] {name}: the hits never started — {saved}"); failed = true; yield break; }

            string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
            File.WriteAllText(Path.Combine(into, "start.txt"), F(start) + "\n");
            var beats = new List<string>(); string last = null;
            foreach (var hit in HpHits) if (hit.beat != last) { beats.Add(F(hit.at) + " " + hit.beat); last = hit.beat; }
            File.WriteAllLines(Path.Combine(into, "beats.txt"), beats);
            File.WriteAllLines(Path.Combine(into, "hits.txt"), new[] { "# planned landed damage health-after beat (seconds from start.txt)" }.Concat(landed));
            // The frames as written: how many, and how many came later than a frame's step after the one before.
            var times = File.Exists(Path.Combine(into, "times.txt")) ? File.ReadAllLines(Path.Combine(into, "times.txt"))
                .Select(l => l.Split(' ')).Where(p => p.Length == 2).Select(p => float.Parse(p[1], CultureInfo.InvariantCulture)).ToArray() : new float[0];
            int frames = Directory.GetFiles(into, "*.png").Length, gaps = 0; float longest = 0;
            for (int i = 1; i < times.Length; i++) { float gap = times[i] - times[i - 1]; longest = Mathf.Max(longest, gap); if (gap > 1.5f / HpFps) gaps++; }
            int planned = HpHits.Count(h => h.damage > 0);
            bool good = frames >= (int)(HpEnd * HpFps * .9f) && next == HpHits.Length && landed.Count == planned && late == 0 && !boss.Active && DefenseBossBar.UpFor < 0;
            string line = $"[BossHpLooks] {name}: {frames} frames {crop.width}x{crop.height} ({gaps} late, longest gap {longest:0.000} s), " +
                $"hits {landed.Count}/{planned} ({late} off their frame), boss {(boss.Active ? "STILL UP" : "fallen")}, plate {(DefenseBossBar.UpFor < 0 ? "gone" : "STILL UP")} → {into}";
            if (good) Debug.Log(line); else { Debug.LogWarning(line + "\n" + saved); failed = true; }
            hpResults[hpResults.Count - 1] = good;
        }

        // 1-5's boss wave up to its plate (2026-12-04; shared with ScreenTour.BossHpDesigns): plateBoss is the boss on the road,
        // its plate up 1.6 s and more (dropped in, its fill swept up and the shine along it), the battle standing still
        // (timeScale 0; the plate runs on GameClock); null after a warning (tag, name) and a failed tour if it went wrong.
        // Nothing but the caller's hits touches the boss: no robots, the core takes no damage, no enemy walks (none leaks: the
        // boss would never come), no block drops; its minions are struck down as they come at 20x.
        static EnemyState plateBoss;
        static IEnumerator BossPlateUp(string tag, string name)
        {
            plateBoss = null;
            var options = Sandbox.Copy(); options.baseDamage = false; options.enemyMovement = false; options.drops = false;
            DevTest.PlayDefense(1, 5, false, options);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            if (!DevTest.Ready) { Debug.LogWarning($"[{tag}] {name}: no battle"); failed = true; yield break; }
            int bossWave = System.Array.FindIndex(DevTest.Sim.Setup.Waves, groups => groups.Any(g => g.Boss));
            if (bossWave < 0) { Debug.LogWarning($"[{tag}] {name}: stage 1 has no boss wave"); failed = true; yield break; }
            if (DevTest.Sim.WaveIndex != bossWave)
            {
                DevTest.PlayDefense(1, bossWave + 1, false, options);
                yield return Until(() => DevTest.Ready && !GameFlow.Loading && DevTest.Sim.WaveIndex == bossWave, 120);
            }
            var battle = DevTest.Battle; var sim = battle.Simulation;
            yield return Seconds(.3);
            battle.StartBattle();
            if (sim.Phase != BattlePhase.Running) { Debug.LogWarning($"[{tag}] {name}: the wave did not start ({sim.Phase})"); failed = true; yield break; }
            // The minions struck down as they come (as a robot's blow would fell them), at 20x, until the boss comes in.
            DevTest.Speed(20);
            var fall = typeof(DefenseSimulation).GetMethod("Fall", BindingFlags.NonPublic | BindingFlags.Instance);
            for (double end = EditorApplication.timeSinceStartup + 60; !battle.EditorBossEntered && sim.Phase == BattlePhase.Running && EditorApplication.timeSinceStartup < end;)
            {
                foreach (var minion in sim.Enemies.Where(e => e.Active && !e.Boss).ToArray()) fall.Invoke(sim, new object[] { minion, 0 });
                yield return null;
            }
            DevTest.Speed(1);
            if (!battle.EditorBossEntered) { Debug.LogWarning($"[{tag}] {name}: no boss came ({sim.Phase})"); failed = true; yield break; }
            // Its entrance, then the plate's: down, its fill swept up and the shine along it.
            yield return Until(() => !battle.BossEntering, 10);
            yield return Until(() => DefenseBossBar.UpFor >= 1.6f, 10);
            var boss = sim.Enemies.FirstOrDefault(e => e.Active && e.Boss);
            DevTest.Speed(0); // the battle stands still from here
            if (DefenseBossBar.UpFor < 1.6f || boss == null)
            { Debug.LogWarning($"[{tag}] {name}: the plate is not up (up for {DefenseBossBar.UpFor:0.00} s, boss {(boss == null ? "gone" : "here")})"); failed = true; yield break; }
            if (boss.Health < boss.Spec.health - .01f) Debug.LogWarning($"[{tag}] {name}: the boss was hit before the hits ({boss.Health:0.##}/{boss.Spec.health:0.##})");
            yield return Seconds(.3);
            plateBoss = boss;
        }

        // The plate's holder on the screen, with HpCrop* canvas units round it, in whole pixels, even sizes, inside the screen.
        static RectInt HpCrop()
        {
            var holder = DefenseBossBar.Holder;
            var canvas = holder.GetComponentInParent<Canvas>().rootCanvas;
            var eye = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners = new Vector3[4]; holder.GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(eye, corners[0]), high = RectTransformUtility.WorldToScreenPoint(eye, corners[2]);
            float unit = canvas.scaleFactor;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(low.x - HpCropSide * unit)), x1 = Mathf.Min(Screen.width, Mathf.CeilToInt(high.x + HpCropSide * unit));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(low.y - HpCropBottom * unit)), y1 = Mathf.Min(Screen.height, Mathf.CeilToInt(high.y + HpCropTop * unit));
            return new RectInt(x0, y0, (x1 - x0) & ~1, (y1 - y0) & ~1);
        }

        // ---- The hits, from the player loop ----
        struct BossHpBeat { } // the player loop entry's name
        static DefenseSimulation hpSim;
        static EnemyState hpBoss;
        static MethodInfo hpHit;
        static float hpStart = float.NaN, hpScale = 1;
        static int hpNext, hpLate;
        static readonly List<string> hpLanded = new List<string>();

        static void HpArm(DefenseSimulation sim, EnemyState boss)
        {
            hpHit = typeof(DefenseSimulation).GetMethod("Hit", BindingFlags.NonPublic | BindingFlags.Instance);
            hpSim = sim; hpBoss = boss; hpScale = boss.Spec.health / HpBossHealth;
            hpStart = float.NaN; hpNext = hpLate = 0; hpLanded.Clear();
            HpHook(true);
        }
        static void HpDisarm() { hpSim = null; hpBoss = null; HpHook(false); }

        // At the front of the player loop's Update, so the battle reads the hit's events and the plate its health that frame.
        static void HpHook(bool on)
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            if (loop.subSystemList == null) return;
            bool changed = false;
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.Update)) continue;
                var systems = (loop.subSystemList[i].subSystemList ?? new PlayerLoopSystem[0]).ToList();
                changed |= systems.RemoveAll(s => s.type == typeof(BossHpBeat)) > 0;
                if (on) { systems.Insert(0, new PlayerLoopSystem { type = typeof(BossHpBeat), updateDelegate = HpStep }); changed = true; }
                loop.subSystemList[i].subSystemList = systems.ToArray();
            }
            if (changed) PlayerLoop.SetPlayerLoop(loop);
        }

        // Once a frame: the zero on the first, then each hit due by this frame's GameClock (its time less half a frame step, so
        // a frame a millisecond early or late still takes it on the same frame).
        static void HpStep()
        {
            if (hpSim == null || !Application.isPlaying) return;
            try
            {
                float now = GameClock.Now;
                if (float.IsNaN(hpStart)) hpStart = now;
                float t = now - hpStart;
                while (hpNext < HpHits.Length && t >= HpHits[hpNext].at - .5f / HpFps)
                {
                    var (at, damage, beat) = HpHits[hpNext++];
                    if (damage <= 0) continue;
                    if (!hpBoss.Active) { Debug.LogWarning($"[BossHpLooks] the hit at {at:0.00} s found the boss gone"); continue; }
                    hpHit.Invoke(hpSim, new object[] { hpBoss, damage * hpScale, 0, false, null, null });
                    if (t >= at + .5f / HpFps) hpLate++;
                    hpLanded.Add(string.Join(" ", new[] { at, t, damage * hpScale, hpBoss.Health }.Select(v => v.ToString("0.0000", CultureInfo.InvariantCulture))) + " " + beat);
                }
            }
            catch (System.Exception error) { Debug.LogError("[BossHpLooks] " + error); hpSim = null; failed = true; }
        }
    }
}

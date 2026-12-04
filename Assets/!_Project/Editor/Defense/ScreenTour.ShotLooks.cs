using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // 원거리 발사 시안 (2026-12-04, the user: '여기서 총 나가는 효과 조금 더 넣어줘. 근접이 이펙트가 크다보니까 원거리가 잘 안 보이는 거
    // 같아서 더 화려하게 해줘. 여러 개 영상으로 찍어서 시안 보내줘'): every DefenseShotLooks.Look on 2-3, the shooter firing at one
    // enemy that stands still with the melee robot slashing it from the other side, so the shot is seen next to the slash.
    // Per look: two full-screen stills at the battle's own distance (시안/2026-12-04/원거리 발사/<n>_<name>_발사.png mid-flight,
    // _명중.png just after the hit, the battle stopped for each), then 4 s of PNG frames closer in, 960x540 cropped round the
    // shooter and the enemy at the screen's own pixels: frames/<n>_<name>/0000.png ... at 20 fps with times.txt (each frame's
    // GameClock time) and shots.txt (each shot's launch and impact on that clock). The enemy walks in at 4x, then no enemy
    // walks or spawns, the others fall, and its health is kept full (nothing hits the core or the robots, no block drops).
    // Capture~/shot_gifs.py makes the GIFs. Needs the Game view (the windowed Editor), which the tour sets to 1920x1080; it
    // leaves Play by itself and puts the look back. About two minutes.
    //   unity command eval_file: CodingGame.Defense.Editor.ShotLooks.Run();
    public static class ShotLooks
    {
        [MenuItem("Tools/Develop/원거리 발사 시안 촬영")]
        public static void Run() => ScreenTour.RunShotLooks();

        // The look the battle draws, to try one in Play (a static: it holds until the scripts reload, then RecommendedLook, the railgun since 2026-12-05).
        const string Pick = "Tools/Develop/원거리 발사 시안 고르기/";
        [MenuItem(Pick + "0 현재")] static void Pick0() => DefenseShotLooks.Look = ShotLook.Current;
        [MenuItem(Pick + "1 플라즈마 포")] static void Pick1() => DefenseShotLooks.Look = ShotLook.Plasma;
        [MenuItem(Pick + "2 탄환 연사")] static void Pick2() => DefenseShotLooks.Look = ShotLook.Volley;
        [MenuItem(Pick + "3 번개")] static void Pick3() => DefenseShotLooks.Look = ShotLook.Lightning;
        [MenuItem(Pick + "4 레일건")] static void Pick4() => DefenseShotLooks.Look = ShotLook.Railgun;
        [MenuItem(Pick + "0 현재", true)] static bool Picked0() => Picked(ShotLook.Current);
        [MenuItem(Pick + "1 플라즈마 포", true)] static bool Picked1() => Picked(ShotLook.Plasma);
        [MenuItem(Pick + "2 탄환 연사", true)] static bool Picked2() => Picked(ShotLook.Volley);
        [MenuItem(Pick + "3 번개", true)] static bool Picked3() => Picked(ShotLook.Lightning);
        [MenuItem(Pick + "4 레일건", true)] static bool Picked4() => Picked(ShotLook.Railgun);
        static bool Picked(ShotLook look)
        {
            Menu.SetChecked($"{Pick}{(int)look} {DefenseShotLooks.LookNames[(int)look]}", DefenseShotLooks.Look == look);
            return true;
        }
    }

    public static partial class ScreenTour
    {
        const string ShotLooksRoot = "시안/2026-12-04/원거리 발사", ShotLooksFolder = ShotLooksRoot + "/frames";
        const int ShotFps = 20, ShotCropWidth = 960, ShotCropHeight = 540;
        // Seconds filmed; the muzzle-to-enemy span the close-up aims for, in screen pixels; the robots' distances to the enemy.
        const float ShotFilm = 4, ShotSpan = 520, ShotApart = 5, MeleeApart = 2.4f;

        public static void RunShotLooks()
        {
            var was = DefenseShotLooks.Look;
            // The look is a static, the health keeper hangs on the editor's update: both put back once Play is over, however it ended.
            void PutBack(PlayModeStateChange state)
            {
                if (state != PlayModeStateChange.EnteredEditMode) return;
                DefenseShotLooks.Look = was; ShotDisarm(); EditorApplication.playModeStateChanged -= PutBack;
            }
            EditorApplication.playModeStateChanged += PutBack;
            DefenseSelectionCamera.InputLocked = true; // the tour's end lets go of it
            Start(ShotLooksFolder, ShotLookSteps());
        }

        static string ShotLookName(ShotLook look) => $"{(int)look}_{DefenseShotLooks.LookNames[(int)look]}";
        static readonly List<bool> shotResults = new List<bool>();

        static IEnumerator ShotLookSteps()
        {
            shotResults.Clear();
            foreach (ShotLook look in System.Enum.GetValues(typeof(ShotLook)))
            {
                // Play stopped by hand: the tour ends there rather than starting Play again for the next look.
                if (shotResults.Count > 0 && !EditorApplication.isPlaying) { Debug.LogWarning("[ShotLooks] Play was stopped: the tour ends here"); failed = true; yield break; }
                yield return FilmShotLook(look);
                ShotDisarm(); DevTest.Speed(1);
            }
            Debug.Log($"[ShotLooks] {shotResults.Count(r => r)}/{shotResults.Count} looks filmed → {Path.GetFullPath(ShotLooksRoot)}" +
                " · GIFs: python \"Assets/!_Project/Editor/Defense/Capture~/shot_gifs.py\"");
        }

        static IEnumerator FilmShotLook(ShotLook look)
        {
            string name = ShotLookName(look), into = Path.Combine(ShotLooksFolder, name);
            shotResults.Add(false);
            DefenseShotLooks.Look = look; // before the battle loads, so its pool warms this look's pieces
            var options = Sandbox.Copy(); options.baseDamage = false; options.enemyAttack = false; options.robotDamage = false; options.drops = false;
            DevTest.PlayDefense(2, 3, true, options);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            if (!DevTest.Ready) { Debug.LogWarning($"[ShotLooks] {name}: no battle"); failed = true; yield break; }
            var build = DevTest.Battle.CoreModel ? DevTest.Battle.CoreModel.GetComponentInParent<MapBuildSequence>() : null;
            yield return Until(() => !build || !build.IsAnimating, 30);
            yield return Seconds(.5);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            var shooter = sim.Robots.FirstOrDefault(r => r.Spec.role == RobotRole.Ranged);
            var melee = sim.Robots.FirstOrDefault(r => r.Spec.role == RobotRole.Melee);
            if (shooter == null) { Debug.LogWarning($"[ShotLooks] {name}: 2-3 has no shooter on the field"); failed = true; yield break; }
            foreach (var mark in Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None)) if (mark.name == "Dev") mark.enabled = false;

            // The first enemy walks in at 4x, every robot holding its fire, until it is 30% along its road.
            battle.StartBattle();
            if (sim.Phase != BattlePhase.Running) { Debug.LogWarning($"[ShotLooks] {name}: the wave did not start ({sim.Phase})"); failed = true; yield break; }
            foreach (var bot in sim.Robots) bot.NextAction = sim.Time + 999;
            ShotArm(sim, shooter);
            DevTest.Speed(4);
            var holds = sim.Setup.Routes.Select(road => Beside(road, .3f, 0)).ToArray();
            EnemyState target = null;
            yield return Until(() => (target = sim.Enemies.FirstOrDefault(e => e.Active && e.RouteIndex < holds.Length &&
                Point.Distance(e.Position, holds[e.RouteIndex]) < 1.2f)) != null || sim.Phase != BattlePhase.Running, 90);
            DevTest.Speed(1);
            if (target == null) { Debug.LogWarning($"[ShotLooks] {name}: no enemy came 30% along its road ({sim.Phase})"); failed = true; yield break; }

            // From here it stands: no enemy walks or comes, the others fall as a blow would fell them.
            var still = sim.Setup.TestOptions.Copy(); still.enemyMovement = false; still.enemySpawn = false; DevTest.SetOptions(still);
            var fall = typeof(DefenseSimulation).GetMethod("Fall", BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (var other in sim.Enemies.Where(e => e.Active && e != target).ToArray()) fall.Invoke(sim, new object[] { other, 0 });

            // The shooter ShotApart to the screen's right or left of it (whichever side has room in range), the melee robot as
            // close on the other side, so the shot crosses the screen (ShotPlace: the battle is running).
            var right = View.transform.right; var across = Point.Normalize(new Point(right.x, right.z));
            int side = 0;
            foreach (int sign in new[] { 1, -1 })
            {
                if (!ShotPlace(sim, shooter, target.Position + across * (ShotApart * sign))) continue;
                float d = Point.Distance(shooter.Position, target.Position);
                if (d >= 3 && d <= shooter.Range - .6f) { side = sign; break; }
            }
            if (side == 0) { Debug.LogWarning($"[ShotLooks] {name}: no spot for the shooter in range of the enemy"); failed = true; yield break; }
            if (melee != null)
            {
                if (!ShotPlace(sim, melee, target.Position - across * (MeleeApart * side))) Debug.LogWarning($"[ShotLooks] {name}: no spot for the melee robot");
                else if (Point.Distance(melee.Position, target.Position) > melee.Range - .3f) Debug.LogWarning($"[ShotLooks] {name}: the melee robot stands out of reach");
                melee.NextAction = sim.Time;
            }
            shooter.NextAction = sim.Time;
            Vector3 muzzle = Ground(shooter.Position) + Vector3.up, aim = Ground(target.Position) + Vector3.up * .45f, mid = (muzzle + aim) / 2;

            // The stills, at the player's own distance (home zoom, the shot in the middle where the pan lets it).
            yield return Frame(mid, 1);
            int seen = shotLog.Count;
            yield return Until(() => shotLog.Count > seen, 6);
            if (shotLog.Count == seen) { Debug.LogWarning($"[ShotLooks] {name}: the shooter does not fire"); failed = true; yield break; }
            var shot = shotLast;
            yield return Until(() => sim.Time >= shot.LaunchedAt + .5 * (shot.ImpactAt - shot.LaunchedAt), 2);
            DevTest.Speed(0);
            yield return ShotStill(Path.Combine(ShotLooksRoot, name + "_발사.png"));
            DevTest.Speed(1);
            yield return Until(() => sim.Time >= shot.ImpactAt + .06, 2);
            DevTest.Speed(0);
            yield return ShotStill(Path.Combine(ShotLooksRoot, name + "_명중.png"));
            DevTest.Speed(1);

            // Closer in for the frames: the muzzle and the enemy ShotSpan pixels apart, the crop round both.
            yield return Frame(mid, CloseZoom);
            float span = Vector2.Distance(ScreenOf(muzzle), ScreenOf(aim));
            if (span > 1 && Mathf.Abs(span - ShotSpan) > 40) yield return Frame(mid, PlayerCamera.Zoom * span / ShotSpan);
            Vector2 a = ScreenOf(muzzle), b = ScreenOf(aim), centre = (a + b) / 2;
            span = Vector2.Distance(a, b);
            RectInt? crop = null;
            if (Screen.width >= ShotCropWidth && Screen.height >= ShotCropHeight)
                crop = new RectInt(Mathf.Clamp(Mathf.RoundToInt(centre.x - ShotCropWidth / 2f), 0, Screen.width - ShotCropWidth),
                    Mathf.Clamp(Mathf.RoundToInt(centre.y - ShotCropHeight / 2f), 0, Screen.height - ShotCropHeight), ShotCropWidth, ShotCropHeight);
            var area = crop ?? new RectInt(0, 0, Screen.width, Screen.height);
            bool framed = area.Contains(Vector2Int.RoundToInt(a)) && area.Contains(Vector2Int.RoundToInt(b));

            int before = shotLog.Count;
            PlayRecorder.StartFrames(into, ShotCropWidth, ShotFps, crop);
            float start = GameClock.Now;
            yield return Until(() => GameClock.Now >= start + ShotFilm, ShotFilm + 20);
            string saved = PlayRecorder.Stop();

            var c = CultureInfo.InvariantCulture;
            var filmed = shotLog.Where(s => s.impact >= start - .5f).ToList();
            File.WriteAllLines(Path.Combine(into, "shots.txt"), new[] { "# launch impact (GameClock, as times.txt)" }
                .Concat(filmed.Select(s => string.Format(c, "{0:0.0000} {1:0.0000}", s.launch, s.impact))));
            int frames = Directory.GetFiles(into, "*.png").Length, landed = filmed.Count(s => s.impact >= start && s.impact <= start + ShotFilm);
            bool good = frames >= (int)(ShotFilm * ShotFps * .9f) && landed >= 2 && target.Active && framed;
            string line = string.Format(c, "[ShotLooks] {0}: {1} frames {2}x{3}, {4} shots landed in the clip ({5} fired), flight {6:0.00} s over {7:0.0} units, " +
                "{8:0} px apart{9}, enemy {10}, melee {11} → {12}", name, frames, area.width, area.height, landed, shotLog.Count - before,
                shot.ImpactAt - shot.LaunchedAt, Point.Distance(shooter.Position, target.Position), span, framed ? "" : " (NOT BOTH IN THE CROP)",
                target.Active ? "standing" : "FALLEN", melee == null ? "none" : $"{Point.Distance(melee.Position, target.Position):0.0} units off", into);
            if (good) Debug.Log(line); else { Debug.LogWarning(line + "\n" + saved); failed = true; }
            shotResults[shotResults.Count - 1] = good;
        }

        static IEnumerator ShotStill(string path)
        {
            bool saved = false;
            var host = EditorCapture.Screen(path, () => saved = true);
            yield return Until(() => saved, 10);
            if (!saved) { Debug.LogWarning("[ShotLooks] no frame captured for " + path); failed = true; }
            if (host) Object.DestroyImmediate(host);
        }

        // A placed robot set straight on the free spot nearest to `want` (a quarter-unit search, as MoveNear's), the battle
        // running: MoveRobot refuses every move then (2026-12-05, the tour's first run: 'no spot for the shooter' on every look).
        // The spot passes DefenseSimulation.PlacementError's rules but the phase's: inside the map and on its floor, clear of
        // the other robots and the props, off the road. The view follows the next frame (DefenseActorView.SyncRobot).
        static bool ShotPlace(DefenseSimulation sim, RobotState bot, Point want)
        {
            for (float r = 0; r < 4; r += .25f)
                for (int k = 0; k < 16; k++)
                {
                    var at = want + r * new Point(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8));
                    if (ShotSpotFree(sim, bot, at)) { bot.Position = at; bot.DownUntil = 0; return true; }
                    if (r == 0) break;
                }
            return false;
        }
        static bool ShotSpotFree(DefenseSimulation sim, RobotState bot, Point at)
        {
            var setup = sim.Setup; float r = bot.Spec.radius;
            if (at.X - r < setup.Min.X || at.X + r > setup.Max.X || at.Y - r < setup.Min.Y || at.Y + r > setup.Max.Y) return false;
            if (setup.Floor.Length > 0 && !new[] { Point.Zero, new Point(r, 0), new Point(-r, 0), new Point(0, r), new Point(0, -r) }
                .All(offset => setup.Floor.Any(tile => tile.Contains(at + offset)))) return false;
            if (sim.Robots.Any(other => other != bot && Point.Distance(other.Position, at) < other.Spec.radius + r)) return false;
            if (setup.Obstacles.Any(area => area.Overlaps(at, r))) return false;
            return !setup.Routes.Any(route => route.Distance(at) < route.HalfWidth + r);
        }

        // ---- Every editor update while a look is filmed: the enemies' health kept full, the shooter's shots noted ----
        static DefenseSimulation shotSim;
        static int shotShooter;
        static ProjectileState shotLast;
        static readonly Dictionary<int, float> shotFull = new Dictionary<int, float>();
        static readonly HashSet<int> shotSeen = new HashSet<int>();
        static readonly List<(float launch, float impact)> shotLog = new List<(float, float)>();

        static void ShotArm(DefenseSimulation sim, RobotState shooter)
        {
            ShotDisarm();
            shotSim = sim; shotShooter = shooter.Id; shotLast = null;
            shotFull.Clear(); shotSeen.Clear(); shotLog.Clear();
            EditorApplication.update += ShotKeep;
        }
        static void ShotDisarm() { shotSim = null; EditorApplication.update -= ShotKeep; }

        static void ShotKeep()
        {
            var sim = shotSim;
            if (sim == null || !Application.isPlaying) return;
            foreach (var e in sim.Enemies)
            {
                if (!e.Active) continue;
                if (!shotFull.TryGetValue(e.Id, out float full)) shotFull[e.Id] = full = Mathf.Max(e.Health, e.Spec.health);
                if (e.Health < full) e.Health = full;
            }
            // A shot's times on GameClock (the battle at 1x: its clock and GameClock run alike).
            foreach (var p in sim.Projectiles)
                if (p.Source == shotShooter && p.Target != 0 && shotSeen.Add(p.Id))
                {
                    float launch = GameClock.Now - (float)(sim.Time - p.LaunchedAt);
                    shotLog.Add((launch, launch + (float)(p.ImpactAt - p.LaunchedAt))); shotLast = p;
                }
        }
    }
}

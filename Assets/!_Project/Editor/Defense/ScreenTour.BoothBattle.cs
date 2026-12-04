using System.Collections;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense.Editor
{
    // The booth trailer's three fight clips (My/부스영상/footage/bNN_*.mp4, 1920x1080, 60 fps), the fight in the middle of the
    // frame: the robots stand round one road point near the map's middle, the enemies walk there unrecorded (Engage), then
    // about 10 s with the camera close on them, the HUD hidden. Batchmode as RunBooth:
    //   Unity.exe -batchmode -force-d3d11 -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunBoothBattle -logFile booth.log
    public static partial class ScreenTour
    {
        static readonly string[] BoothBattleClips = { "b01_melee5", "b02_tank_answer", "b03_ds_monsters" };
        [MenuItem("Tools/Develop/부스 전투 영상 촬영")]
        public static void RunBoothBattle() { only = BoothBattleClips; fps = 60; DefenseSelectionCamera.InputLocked = true; Start("My/부스영상/footage", BoothBattle()); }
        static bool Booth => only == BoothClips || only == BoothBattleClips;

        const string SlashCode = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.reflecting:\n        continue\n" +
            "    if enemy.distance(get_my_pos()) <= my_attack_range():\n        slash()";
        // 4-2's lesson: a centipede's front (a stack's top), never a reflecting one, the first in range.
        const string ShootCode = "while True:\n    for enemy in get_enemies():\n        target = enemy.front()\n" +
            "        if enemy.type == Enemy.Stack:\n            target = enemy.top()\n        if target.reflecting:\n            continue\n" +
            "        if target.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(target)\n        break";
        // 4-4's lesson: down the tree to a leaf.
        const string LeafCode = "while True:\n    target = get_nearest_enemy()\n    while target.left or target.right:\n" +
            "        if target.left:\n            target = target.left\n        else:\n            target = target.right\n" +
            "    if target.reflecting:\n        continue\n    shoot(target)";
        // {R}: the robot's distance to the road point the clip is set round (BoothFight).
        const string PointCode = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.distance(get_my_pos()) <= {R}:\n        slash()";
        const string BlockCode = "while True:\n    block()";

        static IEnumerator BoothBattle()
        {
            var m = RobotRole.Melee; var r = RobotRole.Ranged;
            // Five warriors on both sides of a straight, the enemies in clumps (groups a tenth of a second apart: the road has
            // one file, so a clump is enemies on top of each other), fast ones overtaking plain ones, each dying to one slash.
            // With the full reach the first ring an enemy entered killed it and the warriors further down never swung. Now all
            // five stand at or past the road point and swing once the nearest enemy is as near as that point (PointCode): an
            // enemy gets that near first at the point, so a clump walks into all five rings at once.
            yield return BoothFight("b01_melee5", 2, 5, .44f, -.9f,
                new[] { (m, 0f, 1.8f, PointCode), (m, 0f, -1.8f, PointCode), (m, 1.8f, 1.8f, PointCode), (m, 1.8f, -1.8f, PointCode), (m, .9f, -3.4f, PointCode) },
                Enumerable.Range(0, 4).Select(k => (EnemyType.Fast, 14, k * .1f, .9f))
                    .Concat(Enumerable.Range(0, 3).Select(k => (EnemyType.Normal, 12, .45f + k * .1f, 1.1f))).ToArray());
            // Three shooters (the railgun) and two warriors on a column of tank enemies.
            yield return BoothFight("b02_tank_answer", 2, 6, .48f, .12f,
                new[] { (m, -1f, .3f, SlashCode), (m, .4f, -.3f, SlashCode), (r, -2.4f, 2.6f, ShootCode), (r, 0f, -2.6f, ShootCode), (r, 2.2f, 2.6f, ShootCode) },
                new[] { (EnemyType.Tank, 12, 0f, 1.5f) });
            // The tank holding the road, two warriors by it, three shooters behind, on the four data-structure monsters.
            yield return BoothFight("b03_ds_monsters", 4, 5, .56f, .8f,
                new[] { (RobotRole.Tank, 1.5f, 0f, BlockCode), (m, -.4f, .3f, SlashCode), (m, -.4f, -.3f, SlashCode),
                    (r, -2.2f, 2.8f, ShootCode), (r, .6f, -2.8f, LeafCode), (r, 2.6f, 2.8f, LeafCode) },
                new[] { (EnemyType.Queue, 6, 0f, .6f), (EnemyType.Stack, 5, 1f, .6f), (EnemyType.Tree, 0, 2f, 1f), (EnemyType.Reflector, 2, 2.5f, 1.5f) },
                .51f); // the middle stretch of Stage 4's road, across the screen
        }

        // One fight clip: stage-wave's map with its robots taken off, `team` placed round a road point (along the road and to its
        // left, in units), `enemies` as the wave (a count of 0: the campaign group's own) at `health` of their campaign health
        // (negative: that share of a warrior's slash, so one slash kills),
        // the camera at `zoom` of home on the robots and the enemies coming at them. The core takes no damage: no defeat.
        static IEnumerator BoothFight(string clip, int stage, int wave, float zoom, float health, (RobotRole role, float along, float side, string code)[] team,
            (EnemyType type, int count, float delay, float interval)[] enemies, float spot = 0)
        {
            var options = Sandbox.Copy(); options.baseDamage = false; options.deploymentLimit = false; options.drops = false;
            DevTest.PlayDefense(stage, wave, true, options);
            yield return Until(() => DevTest.Ready && !GameFlow.Loading, 120);
            yield return Seconds(.5);
            var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
            foreach (var bot in sim.Robots.ToArray()) sim.RemoveRobot(bot.Id);

            // The road point `spot` of the way along, else the one near the map's middle on a straight running up or down the
            // screen, so the robots at its sides do not stand between the camera and the enemies.
            var middle = (sim.Setup.Min + sim.Setup.Max) / 2; var right = View.transform.right;
            var across = Point.Normalize(new Point(right.x, right.z));
            Point Left(float a) => Beside(road, a, 1) - Beside(road, a, 0);
            float at = Enumerable.Range(30, 46).Select(k => k / 100f)
                .OrderBy(a => spot > 0 ? Mathf.Abs(a - spot) : Point.Distance(Beside(road, a, 0), middle) + 6 * (1 - Mathf.Abs(Point.Dot(Left(a), across))) + 6 * Point.Distance(Left(a - .05f), Left(a + .05f))).First();
            Point hold = Beside(road, at, 0), left = Left(at), ahead = new Point(left.Y, -left.X);
            Debug.Log($"[ScreenTour] {clip}: road {string.Join(" ", road.Points.Select(q => $"({q.X:0.0},{q.Y:0.0})"))} half {road.HalfWidth:0.0}, at {at:0.00} {hold}, camera right {across}");
            foreach (var (role, along, side, code) in team) PlaceNear(battle, role, hold + ahead * along + left * side, code, hold, ahead);
            typeof(DefenseBattle).GetField("selected", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(battle, 0);
            var ring = Private<object>(battle, "rangeRing"); ring.GetType().GetMethod("Hide").Invoke(ring, null); // the last placed robot's range
            foreach (var bot in sim.Robots) Debug.Log($"[ScreenTour] {clip}: {bot.Spec.role} at {bot.Position.X:0.0},{bot.Position.Y:0.0} range {bot.Range:0.0}");

            float slash = sim.Robots.Where(b => b.Spec.role == RobotRole.Melee).Select(b => b.Damage).DefaultIfEmpty(1).Min();
            var kinds = sim.Setup.CampaignWaves.SelectMany(s => s).SelectMany(w => w).Where(g => !g.Boss).ToArray();
            sim.SetWaveGroups(stage, sim.WaveIndex, enemies.Select(e =>
            {
                var like = kinds.First(g => g.Enemy.type == e.type); var spec = like.Enemy.Copy();
                float scaled = sim.Setup.RulesConfig.Scale(spec, stage, sim.WaveIndex).health;
                spec.health *= health > 0 ? health : -health * slash / scaled;
                Debug.Log($"[ScreenTour] {clip}: {e.type} health {scaled * spec.health / like.Enemy.health:0.0} (slash {slash:0.0})");
                return new SpawnGroup { Enemy = spec, DefinitionIndex = like.DefinitionIndex, Count = e.count > 0 ? e.count : like.Count, Delay = e.delay, Interval = e.interval };
            }).ToArray());

            var centre = (sim.Robots.Aggregate(Point.Zero, (sum, bot) => sum + bot.Position) / Mathf.Max(1, sim.Robots.Count) + hold) / 2 - ahead * 1.5f; // toward the coming enemies
            yield return Frame(Ground(centre), zoom);
            battle.StartBattle();
            // The wave at 3x until the first enemies reach the road point (Engage waits on robots, and a far shooter acts long
            // before); with five warriors (b01) until three have swung, so the clip opens on the clumps being cut.
            DevTest.Speed(3);
            int Swung() => sim.Robots.Count(b => b.Spec.role == RobotRole.Melee && b.ActionsThisWave > 0);
            bool gauntlet = sim.Robots.Count(b => b.Spec.role == RobotRole.Melee) >= 5;
            yield return Until(() => gauntlet ? Swung() >= 3 : sim.Enemies.Any(e => e.Active && Point.Distance(e.Position, hold) < 2.5f) || Swung() > 0, 60);
            DevTest.Speed(1);
            // The frame's middle between the robots and the enemies near them, wherever the fight met.
            var near = sim.Enemies.Where(e => e.Active && Point.Distance(e.Position, hold) < 6).ToArray();
            if (near.Length > 0)
                centre = (sim.Robots.Aggregate(Point.Zero, (sum, bot) => sum + bot.Position) / sim.Robots.Count + near.Aggregate(Point.Zero, (sum, e) => sum + e.Position) / near.Length) / 2;
            yield return Frame(Ground(centre), zoom);
            var hud = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.enabled).ToArray();
            foreach (var canvas in hud) canvas.enabled = false;
            var before = sim.Robots.ToDictionary(b => b.Id, b => (b.ActionsThisWave, b.KillsThisWave));
            Debug.Log($"[ScreenTour] {clip}: {stage}-{wave}, the frame's middle at {Pixel(Ground(centre))}, the road point at {Pixel(Ground(hold))}, zoom {PlayerCamera.Zoom:0.00}");
            Begin(clip);
            for (int s = 0; s < 11; s++)
            {
                yield return Seconds(1);
                Debug.Log($"[ScreenTour] {clip} {s + 1}s: {sim.Enemies.Count(e => e.Active)} enemies, {sim.Robots.Sum(b => b.KillsThisWave - before[b.Id].KillsThisWave)} kills, core {sim.BaseHealth}, " +
                    string.Join(", ", sim.Robots.Select(b => $"{b.Spec.role} {b.ActionsThisWave - before[b.Id].ActionsThisWave}{(b.Down(sim.Time) ? " down" : "")}")));
            }
            End();
            foreach (var canvas in hud) if (canvas) canvas.enabled = true;
            Debug.Log($"[ScreenTour] {clip}: " + string.Join(", ", sim.Robots.Select(b => $"{b.Spec.role} {(b.Program != null && b.Program.Running ? "running" : "IDLE")} " +
                $"{b.ActionsThisWave - before[b.Id].ActionsThisWave} actions {b.KillsThisWave - before[b.Id].KillsThisWave} kills")));
        }

        // Where a point lands in the 1920x1080 clip (the batchmode screen is smaller, the recording 16:9).
        static Vector2Int Pixel(Vector3 world) { var v = View.WorldToViewportPoint(world); return new Vector2Int(Mathf.RoundToInt(v.x * 1920), Mathf.RoundToInt((1 - v.y) * 1080)); }

        // A robot of `role` placed (as a player would, the stock granted) on the free spot nearest to `want`, its code in ({R}: its
        // distance to `hold`, and then never up the road from it: walking down, an enemy is nearest to it there first).
        static void PlaceNear(DefenseBattle battle, RobotRole role, Point want, string code, Point hold, Point ahead)
        {
            var sim = battle.Simulation;
            int index = Enumerable.Range(0, battle.RobotDefinitions.Count).First(i => battle.DefinitionRole(i) == role);
            var stats = battle.RobotDefinition(index).stats;
            if (sim.RobotAvailable(role) < 1) sim.AddRobots(role, 1);
            for (float r = 0; r < 4; r += .25f)
                for (int k = 0; k < 16; k++)
                {
                    var at = want + r * new Point(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8));
                    bool before = code.Contains("{R}") && Point.Dot(at - hold, ahead) < -.1f; // PointCode: never up the road from the point
                    if (!before && sim.PlacementError(stats, at) == null && battle.PlaceRobot(index, Ground(at)))
                    {
                        var bot = sim.Robots.Last();
                        code = code.Replace("{R}", (Point.Distance(bot.Position, hold) + .2f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
                        Relaxed(() => sim.ApplyProgram(bot.Id, "robot_" + bot.Id, PythonTreeParser.Parse(code)));
                        return;
                    }
                    if (r == 0) break;
                }
            Debug.LogWarning($"[ScreenTour] no spot for {role} near {want}");
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense
{
    public sealed partial class DefenseBattle
    {
        Bounds[] floorParts, firstSpotPart;
        int tutorialUnits;
        public bool TutorialAllows(string key) => !tutorial || tutorial.CanPerformAction(key);
        public void ReportTutorialAction(string key, params string[] signals) { if (tutorial) foreach (var signal in signals) tutorial.ReportSuccess(key, signal); }
        public void ReportTutorialDrop(RectTransform source, RectTransform destination, string signal) => tutorial?.ReportDrop(source, destination, signal);
        public bool InTutorial => tutorial && tutorial.IsActive;
        // 2-1 and 2-3: the tutorial stands the lesson's robot by the road, far enough past the entrance (8) that the enemies walk
        // into its range and close enough to the road (2 to 2.8) that a warrior's range reaches them.
        public void PlaceLessonShooter() => PlaceLessonRobot(RobotRole.Ranged);
        // Robots of the role by the road until count of them stand (another: one more, for a lesson that teaches the newest,
        // 2-3; count 3 for a lesson on Stage 4's third shooter); a warrior comes with while True: slash() (2-3's code to
        // compare, 2-8's for the small ones). Stops when the stock or the field's limit runs out.
        public void PlaceLessonRobot(RobotRole role, bool another = false, int count = 1)
        {
            int index = Array.FindIndex(robots, r => r.stats.role == role);
            var sim = Simulation;
            if (index < 0 || sim == null || !sim.CanEdit || !another && sim.Robots.Count(r => r.Spec.role == role) >= count || sim.DeploymentError(role) != null) return;
            var groups = sim.Setup.Waves[sim.WaveIndex];
            var road = sim.Setup.Routes[groups.Length > 0 ? groups[0].RouteIndex : 0].Points;
            foreach (var spot in LessonSpots(role, road, sim.Robots.Count(r => r.Spec.role == role)))
                    {
                        if (sim.PlacementError(robots[index].stats, spot) != null) continue;
                        var bot = sim.Place(robots[index].stats, index, spot, out _);
                        SpawnRobotView(bot);
                        if (role == RobotRole.Melee)
                        {
                            var loop = new CodingGame.BlockCoding.CodeBlock(CodingGame.BlockCoding.BlockKind.While); loop.Body.Add(new CodingGame.BlockCoding.CodeBlock(CodingGame.BlockCoding.BlockKind.Slash));
                            // Without the blocks in stock (GameData/Award.md gives none) the warrior stands without code.
                            try { sim.ApplyProgram(bot.Id, "warrior_" + bot.Id, new[] { loop }); }
                            catch (FormatException error) { Debug.LogWarning("수업 근접 로봇 코드를 넣지 못함: " + error.Message); }
                        }
                        sounds.Play("place"); SyncViews(0); RefreshHUD();
                        if (!another) PlaceLessonRobot(role, false, count);
                        return;
                    }
            throw new InvalidOperationException("수업 로봇을 세울 자리가 없습니다.");
        }
        // Stage 2's robots stand where the user stood them (2026-12-05, '2스 배치 이렇게해. 캐시랑 튜토 둘다'), the n-th of each
        // role on its n-th spot, as its wave table (Resources/Dev/WaveSetups.json 2-x) has them; elsewhere, or when that spot is
        // taken, the first free one by the road.
        static readonly Dictionary<RobotRole, Point[]> StageTwoSpots = new()
        {
            [RobotRole.Ranged] = new[] { new Point(-3.571f, -.494f), new Point(.7f, 1.9f), new Point(-5.587f, -.217f) },
            [RobotRole.Melee] = new[] { new Point(-4.84f, 2.89f), new Point(5.7f, -.1f) },
            [RobotRole.Tank] = new[] { new Point(3.7f, .9f) },
        };
        // Stage 4's as the user stood them on its map (2026-12-05, '4스 배치 이렇게되게 만들어'), as its wave table has them (4-x).
        static readonly Dictionary<RobotRole, Point[]> StageFourSpots = new()
        {
            [RobotRole.Ranged] = new[] { new Point(7.334f, 4.964f), new Point(13.577f, 9.212f), new Point(11.511f, 9.367f) },
            [RobotRole.Melee] = new[] { new Point(7.91f, 9.367f), new Point(9.548f, 9.328f) },
            [RobotRole.Tank] = new[] { new Point(9.574f, 11.789f) },
        };
        IEnumerable<Point> LessonSpots(RobotRole role, Point[] road, int nth)
        {
            if ((stage == 2 ? StageTwoSpots : stage == 4 ? StageFourSpots : null) is { } table && table.TryGetValue(role, out var spots) && nth < spots.Length) yield return spots[nth];
            float near = role == RobotRole.Tank ? 0 : 2, far = role == RobotRole.Tank ? 0 : 2.81f; // the tank on the road's middle
            for (float along = 8; along < 20; along += .5f)
                for (float off = near; off <= far + .001f; off += .2f)
                    foreach (float side in new[] { 1f, -1f })
                    {
                        var (point, normal) = Along(road, along);
                        yield return point + normal * off * side;
                    }
        }
        // The point at distance s along a polyline and the unit normal to its left there.
        static (Point point, Point normal) Along(Point[] points, float s)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var segment = points[i] - points[i - 1]; float length = segment.Length();
                if (s <= length || i == points.Length - 1)
                {
                    var dir = length > 0 ? segment / length : new Point(1, 0);
                    return (points[i - 1] + dir * Math.Min(s, length), new Point(-dir.Y, dir.X));
                }
                s -= length;
            }
            return (points[0], new Point(0, 1));
        }
        // 1-1's first warrior stands at one spot by the road: the lesson lights a square round it, only a click inside it
        // places the robot, and the robot stands exactly on the spot, the square's centre. The square (1.4 map cells, 2.24)
        // sits in the road's inner corner with its sides on the painted road's edges (x 3.3, z -.9: the walkable half-width
        // 1.2 × 1.25), so it lights none of the road. The spot is 2.62 from the road's middle, in the warrior's reach of 3.6;
        // .36 further off (2.98) the third enemy of 1-1 got through the Play lesson.
        static readonly Point FirstWarriorSpot = new Point(2.18f, .22f);
        public static Vector3 FirstWarriorPosition => DefenseViews.World(FirstWarriorSpot);
        // Lit on the ground in line with the map (a square in perspective, not a screen rect), as the round focus (1-1 B02).
        public Bounds FirstSpotCell
        {
            get
            {
                var map = routes[0].Map; float size = 1.4f * (map ? map.cellSize * map.transform.lossyScale.x : 1.6f);
                return new Bounds(FirstWarriorPosition, new Vector3(size, .1f, size));
            }
        }
        // Only with the lessons' input limits on: developer placings lift them (DevTest.PlaceTeachingRobot), so they never fail here.
        bool FirstLessonPlacement => stage == 1 && Simulation != null && Simulation.WaveIndex == 0 && Simulation.Robots.Count == 0 &&
            tutorial && tutorial.IsActive && Simulation.Options.tutorialInput;
        void RegisterSelectedRobot(RobotState robot, DefenseActorView view)
        {
            if (tutorial) tutorial.RegisterWorldTarget(TutorialKeys.SelectedRobot, view.gameObject, RobotBounds(robot, view));
        }
        // A robot's clickable body as a tutorial target, tall enough to take the status tag over its head too (play
        // feedback 3: the focus box ran along the '코드 없음' tag's top edge).
        static Bounds RobotBounds(RobotState robot, DefenseActorView view)
        {
            float width = Mathf.Max(robot.Spec.radius * 2.5f, RobotWidth), height = Mathf.Max(RobotHeight, view.TagTop);
            return new Bounds(DefenseViews.World(robot.Position, height / 2), new Vector3(width, height, width));
        }
        // Tutorial world targets: Robot.Unit.N / Robot.Range.N for each robot in id order, Battle.Route for the routes in use.
        // The route's points with the last one pulled back one cell: the walk ends on the core, the painted road a cell before.
        internal static Point[] RoadPoints(Route path)
        {
            var points = path.Points.ToArray();
            if (points.Length < 2) return points;
            Point last = points[points.Length - 1], before = points[points.Length - 2];
            float cell = path.HalfWidth * 2, length = Point.Distance(before, last);
            if (length > cell) points[points.Length - 1] = last + (before - last) / length * cell;
            return points;
        }
        // The first route in use, entrance to the road's end, in world space (tutorial path arrows).
        public IEnumerable<Vector3> TutorialRoutePath()
        {
            if (Simulation == null) yield break;
            for (int i = 0; i < Simulation.Setup.Routes.Length; i++)
            {
                if (!Simulation.RouteInUse(i)) continue;
                foreach (var point in TutorialRoad(i)) yield return DefenseViews.World(point, .1f);
                yield break;
            }
        }
        void SyncTutorialTargets()
        {
            // Nothing points at robots, ranges, the road or the floor without a lesson (13차 135): this sorted the robots, built
            // road bounds and key strings every frame in every stage. A lesson that starts registers them on its first frame.
            if (!tutorial || !tutorial.HasSequence) return;
            var bots = TutorialWatcher.OrderedRobots(Simulation);
            for (int i = 0; i < bots.Count; i++)
            {
                if (!robotViews.TryGetValue(bots[i].Id, out var view) || !view) continue;
                float range = bots[i].Range;
                tutorial.RegisterWorldTarget(TutorialKeys.Unit(i), view.gameObject, RobotBounds(bots[i], view));
                tutorial.RegisterWorldTarget(TutorialKeys.Range(i), view.gameObject,
                    new Bounds(DefenseViews.World(bots[i].Position), new Vector3(range * 2, .1f, range * 2)), true);
            }
            for (int i = bots.Count; i < tutorialUnits; i++)
            { tutorial.UnregisterRuntimeTarget(TutorialKeys.Unit(i), null); tutorial.UnregisterRuntimeTarget(TutorialKeys.Range(i), null); }
            tutorialUnits = bots.Count;
            // The newest robot as Robot.Unit.-1 too (2-3's warrior, see TutorialWatcher.Robot).
            if (bots.Count > 0 && robotViews.TryGetValue(bots[bots.Count - 1].Id, out var newest) && newest)
                tutorial.RegisterWorldTarget(TutorialKeys.Unit(-1), newest.gameObject, RobotBounds(bots[bots.Count - 1], newest));
            // The n-th robot of each kind as Robot.Unit.(NthOf role, n) (Stage 3 on: "the shooter", whatever stands first;
            // Stage 4's shooters A, B, C). n stays below 10, the key's encoding.
            foreach (var role in Roles)
            {
                int n = 0;
                for (int b = 0; b < bots.Count && n < 10; b++)
                {
                    if (bots[b].Spec.role != role) continue;
                    string key = TutorialKeys.Unit(TutorialKeys.NthOf(role, n++));
                    if (robotViews.TryGetValue(bots[b].Id, out var botView) && botView) tutorial.RegisterWorldTarget(key, botView.gameObject, RobotBounds(bots[b], botView));
                    else tutorial.UnregisterRuntimeTarget(key, null);
                }
                for (; n < 10; n++) tutorial.UnregisterRuntimeTarget(TutorialKeys.Unit(TutorialKeys.NthOf(role, n)), null);
            }
            var route = tutorialRoute; route.Clear();
            // Clipped to the map, in case a route starts off it.
            var min = DefenseViews.World(Simulation.Setup.Min); var max = DefenseViews.World(Simulation.Setup.Max);
            for (int i = 0; i < Simulation.Setup.Routes.Length; i++)
            {
                if (!Simulation.RouteInUse(i)) continue;
                // The painted road is narrower than the walkable width; 1.25× the walkable width leaves a margin around it.
                var path = Simulation.Setup.Routes[i]; var width = Vector3.one * (path.HalfWidth * 2.5f);
                var points = TutorialRoad(i);
                for (int p = 1; p < points.Length; p++)
                {
                    // One ground rect per straight segment; the spotlight shapes the road on the ground (TutorialInputBridge.AddRoad).
                    var b = new Bounds(DefenseViews.World(points[p - 1]), width);
                    b.Encapsulate(new Bounds(DefenseViews.World(points[p]), width));
                    b.SetMinMax(new Vector3(Mathf.Max(b.min.x, min.x), 0, Mathf.Max(b.min.z, min.z)), new Vector3(Mathf.Min(b.max.x, max.x), .1f, Mathf.Min(b.max.z, max.z)));
                    for (int e = 0; e < routeEnds.Length; e++) b = OffModel(b, routeEnds[e], routeEnds[e] == coreRenderers ? CoreReach : 0);
                    if (b.size.x > 0 && b.size.z > 0) route.Add(b);
                }
            }
            if (route.Count > 0) tutorial.RegisterWorldTarget(TutorialKeys.Route, gameObject, route);
            else tutorial.UnregisterRuntimeTarget(TutorialKeys.Route, null);
            // Battle.Floor: the painted floor cells, boxed as one (tighter on screen than the placement area's rect in perspective).
            if (floorParts == null)
            {
                var map = routes[0].Map;
                float size = map ? map.cellSize * map.transform.lossyScale.x : 0;
                floorParts = map ? map.floorCells.Select(c => new Bounds(map.CellPosition(c), new Vector3(size, .1f, size))).ToArray() : new[] { MapArea(null) };
            }
            // 1-1's cell: one ground part, which the round focus shapes on the ground in perspective.
            if (FirstLessonPlacement && firstSpotPart == null) firstSpotPart = new[] { FirstSpotCell };
            tutorial.RegisterWorldTarget(TutorialKeys.Floor, gameObject, FirstLessonPlacement ? firstSpotPart : floorParts, box: !FirstLessonPlacement);
            var placing = new Bounds(); placing.SetMinMax(new Vector3(min.x, 0, min.z), new Vector3(max.x, .1f, max.z));
            tutorial.RegisterWorldTarget(TutorialKeys.Deployment, gameObject, placing); // the active map's DeploymentArea (Setup.Min/Max)
        }
        static readonly RobotRole[] Roles = (RobotRole[])Enum.GetValues(typeof(RobotRole));
        readonly List<Bounds> tutorialRoute = new List<Bounds>();
        // RoadPoints per route of the session's setup, made once.
        Route[] tutorialRoadsOf; Point[][] tutorialRoads;
        Point[] TutorialRoad(int index)
        {
            var all = Simulation.Setup.Routes;
            if (tutorialRoadsOf != all) { tutorialRoadsOf = all; tutorialRoads = new Point[all.Length][]; }
            return tutorialRoads[index] ??= RoadPoints(all[index]);
        }
    }
}

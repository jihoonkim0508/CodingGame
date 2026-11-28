using System;
using System.Linq;
using System.Numerics;
using CodingGame.Defense;

// Placement checks the robot's whole body, the disc its marker shows (2026-11-28; 9차 102's lean let the disc hang past the
// map's edge, a neighbour and an obstacle): a spot fits when the disc does, right up to the road, a neighbour, the map's
// edge and an obstacle.
static class PlacementCheck
{
    static int checks;
    static void Assert(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
    static RobotSpec Spec(RobotRole role, float radius = .75f) => new RobotSpec { role = role, range = 3, damage = 10, interval = 1, radius = radius };
    static DefenseSimulation Make() => new DefenseSimulation(new BattleSetup {
        Progression = FixtureProgression.Create(), Min = new Vector2(-12, -8), Max = new Vector2(12, 8),
        ActionProfiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => Spec(r)).ToArray(),
        Routes = new[] { new Route(new[] { new Vector2(-10, 0), new Vector2(10, 0) }, 1) },
        Obstacles = new[] { new PlacementObstacle { Min = new Vector2(5.5f, 4.5f), Max = new Vector2(6.5f, 5.5f) } },
        Waves = new[] { new[] { new SpawnGroup { Enemy = new EnemySpec(), Count = 1, Interval = 1 } } } });

    public static void Run()
    {
        var sim = Make();
        var warrior = Spec(RobotRole.Melee);
        // Road: half-width 1, radius .75: the disc may touch the road (1.75 out), not cover it. Before, 1.7 fitted with the lean.
        Assert(sim.PlacementError(warrior, new Vector2(-5, 1.76f)) == null, "a warrior whose disc touches the road's edge fits");
        Assert(sim.PlacementError(warrior, new Vector2(-5, 1.7f)) == "적 경로에는 로봇을 설치할 수 없습니다.", "a warrior whose disc covers the road's edge is turned away");
        Assert(sim.PlacementError(Spec(RobotRole.Ranged, .5f), new Vector2(-5, .6f)) != null, "no robot stands on the road (the tank that did is gone)");
        // Neighbours: two radii .75 need 1.5 apart (discs touching); 1.35 fitted with the lean.
        var first = sim.Place(warrior, 1, new Vector2(-5, 4), out var error);
        Assert(first != null, "first warrior placed: " + error);
        Assert(sim.PlacementError(warrior, new Vector2(-3.5f, 4)) == null, "a warrior 1.5 from another fits");
        Assert(sim.PlacementError(warrior, new Vector2(-3.6f, 4)) == "다른 로봇과 겹칩니다.", "a warrior 1.4 from another is turned away (it fitted with the lean)");
        // The map's edge: the whole disc inside.
        Assert(sim.PlacementError(warrior, new Vector2(-11.25f, 6)) == null, "a warrior .75 from the map's edge fits");
        Assert(sim.PlacementError(warrior, new Vector2(-11.5f, 6)) == "설치 허용 영역 밖입니다.", "a warrior .5 from the map's edge is turned away (it fitted with the lean)");
        // Obstacles: the disc may touch the box, not reach into it.
        Assert(sim.PlacementError(warrior, new Vector2(6, 6.26f)) == null, "a warrior whose disc touches an obstacle fits");
        Assert(sim.PlacementError(warrior, new Vector2(6, 6.1f)) == "장애물 또는 목표 시설과 겹칩니다.", "a warrior .6 past an obstacle's edge is turned away (it fitted with the lean)");
        // A smaller body (the utility robot, .45) stands nearer: its marker is that much smaller.
        Assert(sim.PlacementError(Spec(RobotRole.Utility, .45f), new Vector2(-8, 1.46f)) == null, "a .45 body fits 1.46 from the road");
        Console.WriteLine($"PlacementCheck: {checks} checks passed");
    }
}

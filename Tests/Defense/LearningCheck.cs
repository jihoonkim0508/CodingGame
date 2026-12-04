using System;
using System.Linq;
using System.Numerics;
using CodingGame.BlockCoding;
using CodingGame.Defense;

static class LearningCheck
{
    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    public static void Run()
    {
        var progression = new DefenseProgression { lessons = FixtureCurriculum.Create() };
        Require(progression.initial.Length == 0 && progression.robots.Length == 0, "No blanket starting stock");
        Require(progression.lessons.Length == 15, "15 explicit lessons");
        var profiles = Enum.GetValues(typeof(RobotRole)).Cast<RobotRole>().Select(r => new RobotSpec { role=r }).ToArray();
        profiles[(int)RobotRole.Melee] = new RobotSpec { role = RobotRole.Melee, damage = 7, damageOverrideFromStage = 3, stageDamage = 7.5f };
        var setup = new BattleSetup { Stage=1, PlayerFlow=true, Progression=progression,
            Min=new Vector2(-20,-20), Max=new Vector2(20,20), ActionProfiles=profiles,
            Routes=new[]{new Route(new[]{new Vector2(-10,0),new Vector2(10,0)},1)},
            Waves=Enumerable.Range(0,5).Select(_=>new[]{new SpawnGroup { Enemy=new EnemySpec(), Count=1, Interval=1 }}).ToArray() };
        var sim = new DefenseSimulation(setup);
        Require(sim.RobotAvailable(RobotRole.Ranged)==2 && sim.Inventory[BlockKind.Shot]==2 && !sim.Inventory.ContainsKey(BlockKind.For), "Only lesson 1-1 supplies");
        var bot=sim.Place(profiles[(int)RobotRole.Ranged],2,new Vector2(0,3),out _);
        Require(bot!=null,"Starting supplies playable");
        sim.ApplyProgram(bot.Id,"fire",new[]{new CodeBlock(BlockKind.Shot,"0",new CodeBlock(BlockKind.NearestEnemy))});
        // Stage 1 starts 1-2 and 1-4 only with two warriors whose code finds an enemy and slashes it when the distance check passes.
        sim.Options.unlockAll=true; sim.Options.inventoryLimit=false;
        foreach(var x in new[]{-6f,6f})
        {
            var warrior=sim.Place(profiles[(int)RobotRole.Melee],1,new Vector2(x,3),out _);
            Require(warrior!=null,"Warrior placed for the 1-2 and 1-4 start goals");
            // Inside a loop, as 1-1 teaches: 1-2 needs a slash in a for, 1-4 the distance if (anywhere in the program).
            sim.ApplyProgram(warrior.Id,"guard_"+warrior.Id,new[]{ new CodeBlock(BlockKind.For,"0",new CodeBlock(BlockKind.Number,"10")) { Body={
                new CodeBlock(BlockKind.DeclareVariable,"enemy",new CodeBlock(BlockKind.NearestEnemy)),
                new CodeBlock(BlockKind.DeclareVariable,"enemy_distance",new CodeBlock(BlockKind.Distance,"0",new CodeBlock(BlockKind.Variable,"enemy"),new CodeBlock(BlockKind.MyPos))),
                new CodeBlock(BlockKind.If,"0",new CodeBlock(BlockKind.Comparison,"<=",new CodeBlock(BlockKind.Variable,"enemy_distance"),new CodeBlock(BlockKind.MyAttackRange))) { Body={ new CodeBlock(BlockKind.Slash) } } } } });
        }
        sim.Options.unlockAll=false; sim.Options.inventoryLimit=true;
        RobotState tank=null;
        for(int stage=1;stage<=3;stage++)
        {
            Require(sim.Setup.Stage==stage,"Stage advances sequentially");
            float meleeDamage = stage >= 3 ? 7.5f : 7f;
            Require(sim.Robots.Where(r => r.Spec.role == RobotRole.Melee).All(r => r.Damage == meleeDamage), "Carried warriors use the current stage damage");
            if(stage==3) { tank=sim.Place(profiles[(int)RobotRole.Melee],1,new Vector2(0,-3),out _); }
            if (stage == 3) Require(tank != null && tank.Damage == 7.5f, "A newly placed stage 3 warrior uses damage 7.5");
            Require(profiles[(int)RobotRole.Melee].damage == 7, "Stage damage preserves the original profile");
            for(int wave=1;wave<=5;wave++)
            {
                Require(sim.WaveIndex==wave-1 && sim.Lesson.stage==stage && sim.Lesson.wave==wave,"Correct lesson");
                var expected=sim.Lesson.rewards.SelectMany(s=>Enumerable.Repeat(s.kind,s.count)).ToArray();
                sim.Start();for(int i=0;i<4000 && sim.Phase==BattlePhase.Running;i++)sim.Advance(.05);
                Require(sim.Phase==BattlePhase.Reward && sim.PendingDrops.SequenceEqual(expected),"Fixed rewards independent of kills");
                Require(sim.ClaimRewards() && !sim.ClaimRewards(),"Claim exactly once");
                if(tank!=null)Require(sim.Robots.Contains(tank),"Tank survives transitions");
            }
            Require(sim.Phase==BattlePhase.Victory,"Stage clear");
            int stock=sim.Inventory[BlockKind.Shot];
            Require(sim.AdvanceStage()==(stage<3),"Campaign ends at 3");
            Require(sim.Inventory[BlockKind.Shot]>=stock && sim.Robots.Contains(bot) && bot.Program!=null,"Inventory, placement and code persist");
        }
        setup.Stage=0; setup.PlayerFlow=false;
        var combat=new DefenseSimulation(setup);
        var ranged=combat.Place(profiles[(int)RobotRole.Ranged],2,new Vector2(0,2),out _);
        combat.Start();ranged.NextAction=0;
        var target=new EnemyState { Id=999, Spec=new EnemySpec { health=1000 }, Health=1000, Position=new Vector2(0,0) };
        combat.Enemies.Add(target);
        Require(combat.RequestAction(ranged.Id,RobotAction.Attack)==ActionResult.Executed,"Near hit executes");
        float near=1000-target.Health;
        target.Health=1000;target.Position=new Vector2(0,-2);ranged.NextAction=0;
        Require(combat.RequestAction(ranged.Id,RobotAction.Attack)==ActionResult.Executed,"Far hit executes");
        Require(Math.Abs(near-2*(1000-target.Health))<.001f,"Actual hit damage halves at double distance");
        Console.WriteLine("Learning checks passed: 15-wave flow, supplies, fixed rewards, retained tank, distance damage");
    }
}

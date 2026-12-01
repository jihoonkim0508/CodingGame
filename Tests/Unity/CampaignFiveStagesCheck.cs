// Run: unity command run_script --file Tests/Unity/CampaignFiveStagesCheck.cs --entry CampaignFiveStagesCheck.Main
// Requires a fresh Defense Play Mode session. Plays the real campaign from 1-1 to the last stage through the result screen's
// button (ResultUI's claim): every wave, every reward, every stage change (1 to 2 is a new session on the second map). It checks
// the flow, not a strategy: robots are placed and coded as a player would, and every enemy on the field falls at once (winning
// a lesson with its taught code is BeginnerLessonChecks' job; a generic program cannot hold 3-4's boss wave, where one leaked
// minion fails it).
using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using Point = System.Numerics.Vector2;

public static class CampaignFiveStagesCheck
{
    static BlockKind Action(RobotRole role) => DefenseProgression.ActionBlock(Rules.NativeAction(role));
    static readonly System.Reflection.MethodInfo Hit=typeof(DefenseSimulation).GetMethod("Hit",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
    static float Coverage(DefenseSimulation sim, RobotSpec spec, Point p)
    {
        float score=0;
        foreach(var route in sim.Setup.Routes)
            for(int i=1;i<route.Points.Length;i++)
                for(int s=0;s<=20;s++)
                    if(Point.Distance(p,Point.Lerp(route.Points[i-1],route.Points[i],s/20f))<=spec.range)
                        score+=Point.Distance(route.Points[i-1],route.Points[i])/21;
        return spec.role==RobotRole.Utility ? sim.Robots.Count(r=>Point.Distance(r.Position,p)<=spec.range)*100+score : score;
    }
    static void Deploy(DefenseBattle battle, RobotRole role)
    {
        var sim=battle.Simulation;
        if(sim.RobotAvailable(role)<1 || sim.Available(Action(role))<1 || sim.Robots.Count>=sim.Setup.RobotLimit) return;
        int index=Enumerable.Range(0,battle.RobotDefinitions.Count).Single(i=>battle.DefinitionRole(i)==role);
        var spec=battle.RobotDefinition(index).stats;
        var candidates=from x in Enumerable.Range(0,(int)(sim.Setup.Max.X-sim.Setup.Min.X))
                       from y in Enumerable.Range(0,(int)(sim.Setup.Max.Y-sim.Setup.Min.Y))
                       let p=new Point(sim.Setup.Min.X+x+.5f,sim.Setup.Min.Y+y+.5f)
                       where sim.PlacementError(spec,p)==null orderby Coverage(sim,spec,p) descending select p;
        foreach(var p in candidates) if(battle.PlaceRobot(index,new Vector3(p.X,0,p.Y)))break;
    }
    static void Program(DefenseSimulation sim, RobotState bot)
    {
        sim.ApplyProgram(bot.Id,"robot_"+bot.Id,Array.Empty<CodeBlock>());
        // Stage 1 starts 1-2 only with a warrior that finds an enemy into a variable and slashes it, and 1-4 only with two
        // warriors that slash inside a distance check; use the richest of those the shared stock still allows.
        if(sim.Setup.Stage==1 && bot.Spec.role==RobotRole.Melee)
            foreach(var form in Stage1Warrior())
                try{sim.ApplyProgram(bot.Id,"robot_"+bot.Id,form);return;}catch(FormatException){}
        var body=new System.Collections.Generic.List<CodeBlock>();
        var kind=Action(bot.Spec.role);
        // Attacks need an explicit target: the nearest enemy, or the declared `enemy` inside the distance check.
        CodeBlock command=PythonTreeCompiler.HasEnemyArgument(kind)?new CodeBlock(kind,"0",new CodeBlock(BlockKind.NearestEnemy)):new CodeBlock(kind);
        bool condition = sim.Setup.Stage>=2 && bot.Spec.role!=RobotRole.Utility &&
            new[]{BlockKind.If,BlockKind.Comparison,BlockKind.DeclareVariable,BlockKind.Variable,BlockKind.NearestEnemy,BlockKind.MyPos}
                .All(k=>sim.Available(k)>0) && sim.Available(BlockKind.Number)>1;
        if(condition)
        {
            // Declared inside the loop so each pass re-targets; a stale `enemy` stops attacking after the first kill.
            body.Add(new CodeBlock(BlockKind.DeclareVariable,"enemy",new CodeBlock(BlockKind.NearestEnemy)));
            var distance=new CodeBlock(BlockKind.Distance,"0",new CodeBlock(BlockKind.Variable,"enemy"),new CodeBlock(BlockKind.MyPos));
            var branch=new CodeBlock(BlockKind.If,"0",new CodeBlock(BlockKind.Comparison,"<",distance,new CodeBlock(BlockKind.Number,"10")));
            if(PythonTreeCompiler.HasEnemyArgument(kind)) command.Arguments[0]=new CodeBlock(BlockKind.Variable,"enemy");
            branch.Body.Add(command);command=branch;
        }
        body.Add(command);
        // Once loops unlock a function runs once per wave, so the whole body must repeat.
        if(sim.LoopsUnlocked && sim.Available(BlockKind.For)>0 && sim.Available(BlockKind.Number)>0)
        { var loop=new CodeBlock(BlockKind.For,"0",new CodeBlock(BlockKind.Number,"50"));loop.Body.AddRange(body);body=new System.Collections.Generic.List<CodeBlock>{loop}; }
        sim.ApplyProgram(bot.Id,"robot_"+bot.Id,body.ToArray());
    }
    static CodeBlock Enemy()=>new CodeBlock(BlockKind.Variable,"enemy");
    static CodeBlock[][] Stage1Warrior()=>new[]{
        new[]{new CodeBlock(BlockKind.DeclareVariable,"enemy",new CodeBlock(BlockKind.NearestEnemy)),
            new CodeBlock(BlockKind.DeclareVariable,"enemy_distance",new CodeBlock(BlockKind.Distance,"0",Enemy(),new CodeBlock(BlockKind.MyPos))),
            new CodeBlock(BlockKind.If,"0",new CodeBlock(BlockKind.Comparison,"<=",new CodeBlock(BlockKind.Variable,"enemy_distance"),new CodeBlock(BlockKind.MyAttackRange))){Body={new CodeBlock(BlockKind.Slash)}}},
        new[]{new CodeBlock(BlockKind.DeclareVariable,"enemy",new CodeBlock(BlockKind.NearestEnemy)),new CodeBlock(BlockKind.Slash)}};
    public static string Main()
    {
        var lines = new System.Collections.Generic.List<string>();
        if(!Application.isPlaying)throw new Exception("Enter Play Mode first");
        var battle=UnityEngine.Object.FindFirstObjectByType<DefenseBattle>();
        // Real campaign from stage 1; the tutorial is off so the scripted player can act freely.
        battle.EditorStartSession(1,1,false,new DefenseTestOptions{tutorial=false,tutorialInput=false});var sim=battle.Simulation;
        var result=UnityEngine.Object.FindFirstObjectByType<ResultView>(FindObjectsInactive.Include);
        var button=(UnityEngine.UI.Button)new SerializedObject(result).FindProperty("claim").objectReferenceValue;
        int stages=sim.Setup.CampaignWaves?.Length ?? 1;
        for(int stage=1;stage<=stages;stage++)
        {
            for(int wave=1;wave<=sim.Setup.Waves.Length;wave++)
            {
                if(stage>=2 && sim.Robots.Count==sim.Setup.RobotLimit)
                {
                    var replace=sim.Robots.FirstOrDefault(r=>r.Spec.role==RobotRole.Melee && sim.RobotAvailable(RobotRole.Utility)>0 && sim.Robots.All(b=>b.Spec.role!=RobotRole.Utility));
                    if(replace!=null)sim.RemoveRobot(replace.Id);
                }
                if(stage>=3 && sim.Robots.Count==sim.Setup.RobotLimit)
                {
                    var replace=sim.Robots.FirstOrDefault(r=>r.Spec.role==RobotRole.Melee || r.Spec.role==RobotRole.Utility);
                    if(replace!=null && sim.RobotAvailable(RobotRole.Ranged)>0)sim.RemoveRobot(replace.Id);
                }
                if(stage>=3 && sim.Robots.All(r=>r.Spec.role!=RobotRole.Melee) && sim.RobotAvailable(RobotRole.Melee)>0 && sim.Robots.Count==sim.Setup.RobotLimit)
                    sim.RemoveRobot(sim.Robots.Last(r=>r.Spec.role==RobotRole.Ranged).Id);
                if(stage>=3)Deploy(battle,RobotRole.Melee);
                if(stage>=3)Deploy(battle,RobotRole.Ranged);
                if(stage>=2)Deploy(battle,RobotRole.Utility);
                Deploy(battle,RobotRole.Ranged);Deploy(battle,RobotRole.Ranged);
                Deploy(battle,RobotRole.Utility);Deploy(battle,RobotRole.Melee);Deploy(battle,RobotRole.Melee);
                foreach(var bot in sim.Robots) Program(sim,bot);
                foreach(var bot in sim.Robots.OrderByDescending(r=>r.Damage))sim.UpgradeRobot(bot.Id);
                battle.StartBattle();int kills=sim.Kills;
                // Like a player, press each robot's 실행 whenever its function has ended (it does nothing while one runs); every enemy
                // on the field falls (a centipede's segments one by one from its open end, a tree from its leaves).
                for(int tick=0;tick<60*600&&sim.Phase==BattlePhase.Running;tick++)
                {
                    foreach(var bot in sim.Robots)sim.Invoke(bot.Id);
                    foreach(var e in sim.Enemies.ToArray())if(e.Active)Hit.Invoke(sim,new object[]{e,1e6f,0,false,null,false});
                    sim.Advance(1.0/60);
                }
                lines.Add($"S{stage} W{wave}: {sim.Phase}, core={sim.BaseHealth}, kills={sim.Kills-kills}, leaks={sim.WaveLeaks}, robots={sim.Robots.Count}, rewards={sim.PendingDrops.Count}");
                if(sim.Phase!=BattlePhase.Reward)throw new Exception("Campaign failed: "+string.Join(" | ",lines));
                // A wounded tank stays wounded into the next wave (no enemy reaches it here, so it is wounded by hand).
                foreach(var tank in sim.Robots.Where(r=>r.Health.HasValue))tank.Health=Math.Max(1,tank.Health.Value*.5f);
                var tankHealth=sim.Robots.Where(r=>r.Health.HasValue).ToDictionary(r=>r.Id,r=>r.Health);
                button.onClick.Invoke();
                if(sim.Robots.Any(r=>tankHealth.ContainsKey(r.Id)&&r.Health!=tankHealth[r.Id]))throw new Exception("Tank healed between waves");
            }
            if(stage<stages)
            {
                button.onClick.Invoke();
                // Stage 1 to 2 changes map, so it is a new session; later stages go on in the same one.
                bool newSession=stage==1&&battle.Simulation!=sim;
                if(battle.Stage!=stage+1||(!newSession&&battle.Simulation!=sim)||battle.Simulation.Phase!=BattlePhase.Ready)throw new Exception("UI failed to advance stage "+stage);
                sim=battle.Simulation;
            }
        }
        if(sim.Phase!=BattlePhase.Victory||battle.Stage!=stages||sim.CanAdvanceStage)throw new Exception("Campaign did not finish stage "+stages);
        lines.Add($"PASS: real scene, {stages} stages, every wave, reward button, stage changes, tank health");
        return string.Join("\n",lines);
    }
}

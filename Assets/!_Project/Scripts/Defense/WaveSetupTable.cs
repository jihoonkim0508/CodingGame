using System;
using System.Linq;
using CodingGame.BlockCoding;

namespace CodingGame.Defense
{
    // The developer jumps' table (Resources/Dev/WaveSetups.json): for every stage-wave, what stands on the map as its battle
    // starts (전투 시작): each robot (role, place, level, its code as the Python tab prints it), the team board and the coins.
    // A jump builds the wave's setup and places these (DefenseBattle.SetUpWave); nothing is replayed, so a balance, lesson or
    // map change does not break it. Seeded from the level-0 lesson runners (BeginnerLessonChecks.RecordAllCaches, menu
    // Tools/Develop/캐시 표 다시 만들기); after that plain data, to edit by hand.
    [Serializable] public sealed class WaveSetupTable
    {
        public const string Resource = "Dev/WaveSetups", File = "Assets/!_Project/Resources/" + Resource + ".json";
        public WaveSetup[] waves = Array.Empty<WaveSetup>();
        public WaveSetup Find(int stage, int wave) => waves.FirstOrDefault(w => w.id == stage + "-" + wave);
    }
    [Serializable] public sealed class WaveSetup
    {
        public string id; // "2-4"
        public int coins;
        public string board = ""; // the team board's lines (stage 4 from 4-5)
        public WaveRobot[] robots = Array.Empty<WaveRobot>();

        // A battle's start (DefenseSimulation.Checkpoint) as a row.
        public static WaveSetup From(WaveCheckpoint c) => new WaveSetup
        {
            id = c.Stage + "-" + (c.Wave + 1), coins = c.Coins,
            board = c.Board == null || c.Board.Count == 0 ? "" : PythonTreeCompiler.Print(c.Board),
            robots = c.Robots.Select(r => new WaveRobot { role = r.Spec.role.ToString(), x = r.Position.X, y = r.Position.Y,
                level = r.Level, code = r.Code == null ? "" : PythonTreeCompiler.PrintProgram(r.Name, r.Code) }).ToArray(),
        };
    }
    [Serializable] public sealed class WaveRobot
    {
        public string role; // RobotRole: Melee, Ranged, Tank
        public float x, y;
        public int level = 1;
        public string code = ""; // "def name():" and its lines; "" for none
    }
}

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

        // The ideal play upgrades too (2026-12-05, '캐시기능에다가 업그레이드도 넣어놔'): at each wave's 전투 시작 its coins buy
        // level-ups, the lowest-level robot first (the first placed on a tie), up to maxLevel; a level bought stays for the
        // stage's later waves (robot i is the same robot in every row of a stage, as placements only add). Balance is still
        // judged at level 1 (the lesson runners); these levels are only the jumps'. The coins a row holds are what is left.
        // Worked out again from level 1 each time (a row's coins plus what its levels cost give back what it had), so running
        // it twice changes nothing.
        public void AddUpgrades(int upgradeCost, int maxLevel)
        {
            int Paid(int level) => upgradeCost * level * (level - 1) / 2; // 1 → level: cost x 1 + cost x 2 + ...
            foreach (var stage in waves.GroupBy(w => w.id.Split('-')[0]))
            {
                WaveRobot[] before = Array.Empty<WaveRobot>();
                foreach (var row in stage.OrderBy(w => int.Parse(w.id.Split('-')[1])))
                {
                    var robots = row.robots ?? Array.Empty<WaveRobot>();
                    int coins = row.coins + robots.Sum(r => Paid(Math.Max(1, r.level)));
                    for (int i = 0; i < robots.Length; i++)
                    {
                        robots[i].level = i < before.Length && before[i].role == robots[i].role ? before[i].level : 1;
                        coins -= Paid(robots[i].level);
                    }
                    if (row.id == "1-1") { row.coins = coins; before = robots; continue; } // level-ups open at 1-2 (DefenseSimulation.UpgradeUnlocked)
                    while (robots.Where(r => r.level < maxLevel).OrderBy(r => r.level).FirstOrDefault() is WaveRobot next && coins >= upgradeCost * next.level)
                    { coins -= upgradeCost * next.level; next.level++; }
                    row.coins = coins; before = robots;
                }
            }
        }
    }
    [Serializable] public sealed class WaveSetup
    {
        public string id; // "2-4"
        public int coins;
        public string board = ""; // the library's lines (DefenseTeamBoard.Text: with def cards under def library():)
        public WaveRobot[] robots = Array.Empty<WaveRobot>();

        // A battle's start (DefenseSimulation.Checkpoint) as a row.
        public static WaveSetup From(WaveCheckpoint c) => new WaveSetup
        {
            id = c.Stage + "-" + (c.Wave + 1), coins = c.Coins,
            board = DefenseTeamBoard.Text(c.Board),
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

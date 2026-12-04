using System;
using CodingGame.Defense;

// WaveSetupTable.AddUpgrades: each wave's coins buy level-ups, lowest level first, kept through the stage; run twice, the same.
static class WaveUpgradeCheck
{
    static WaveRobot R(string role, int level = 1) => new WaveRobot { role = role, level = level };
    public static void Run()
    {
        var table = new WaveSetupTable { waves = new[] {
            new WaveSetup { id = "1-1", coins = 100, robots = new[] { R("Melee") } },
            new WaveSetup { id = "2-1", coins = 100, robots = new[] { R("Ranged"), R("Melee") } },
            new WaveSetup { id = "2-2", coins = 155, robots = new[] { R("Ranged"), R("Melee"), R("Ranged") } },
            new WaveSetup { id = "3-1", coins = 100, robots = new[] { R("Ranged") } } } };
        table.AddUpgrades(50, 3);
        string Levels(int i) => string.Join("/", Array.ConvertAll(table.waves[i + 1].robots, r => r.level)) + " " + table.waves[i + 1].coins;
        // 2-1 (after 1-1's row): 100 buys both robots' level 2. 2-2: 155 - 100 spent = 55 buys the new robot's level 2, 5 left.
        // 3-1: a new stage starts from level 1 again: 100 buys level 2 (50), then level 3 (100) is out of reach.
        if (Levels(0) != "2/2 0" || Levels(1) != "2/2/2 5" || Levels(2) != "2 50") throw new Exception("upgrades: " + Levels(0) + ", " + Levels(1) + ", " + Levels(2));
        // 1-1: level-ups open at 1-2, so its robot stays level 1 with all its coins.
        if (table.waves[0].robots[0].level != 1 || table.waves[0].coins != 100) throw new Exception("1-1 has no level-up");
        table.AddUpgrades(50, 3);
        if (Levels(0) != "2/2 0" || Levels(1) != "2/2/2 5" || Levels(2) != "2 50") throw new Exception("upgrades twice: " + Levels(0) + ", " + Levels(1) + ", " + Levels(2));
        Console.WriteLine("WaveUpgrade: 2 checks");
    }
}

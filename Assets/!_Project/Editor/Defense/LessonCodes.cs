// The code each wave's lesson teaches (and its hint shows), and the code a player who followed the lessons has on each kind
// of robot at each wave. One table for the tutorial builder (answers and hints), the lesson runner (BeginnerLessonChecks plays
// every wave with it) and the GameData check (the stock at each wave unlocks exactly what its code uses). No Unity here.
// Each answer grows out of the one before it by its wave's one new piece.
namespace CodingGame.Defense.Editor
{
    public static class LessonCodes
    {
        // Stage 1: one swing a call, then the loop.
        public const string Code11 = "slash()";
        public const string Code13 = "while True:\n    slash()";
        // 2-1: the found enemy kept in a variable. 2-3: the warrior slashes only once the nearest enemy is within its range.
        public const string Code21 = "while True:\n    enemy = get_nearest_enemy()\n    shoot(enemy)";
        public const string Code23 = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n        slash()";
        // 2-5: 2-1's shot inside `while not enemy.is_dead():` (the chosen enemy until it falls).
        public const string Code25 = "while True:\n    enemy = get_nearest_enemy()\n    while not enemy.is_dead():\n        shoot(enemy)";
        // 3-1: the way out of that loop for an enemy that left the range alive (the exit the loop's condition does not give).
        public const string Code31 = "while True:\n    enemy = get_nearest_enemy()\n    while not enemy.is_dead():\n        if enemy.distance(get_my_pos()) > my_attack_range():\n            break\n        shoot(enemy)";
        // 3-3: a turn whose nearest enemy is no tank is skipped.
        public const string Code33 = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.type != Enemy.Tank:\n        continue\n    while not enemy.is_dead():\n        if enemy.distance(get_my_pos()) > my_attack_range():\n            break\n        shoot(enemy)";
        // 3-4 (free): a reflecting enemy is skipped, by the shooter and by the warrior.
        public const string Code34 = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.reflecting:\n        continue\n    shoot(enemy)";
        public const string Melee34 = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.reflecting:\n        continue\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n        slash()";
        // 3-5: every enemy in turn instead of the nearest one.
        public const string Code35 = "while True:\n    for enemy in get_enemies():\n        if enemy.reflecting:\n            continue\n        shoot(enemy)";
        // Given without a lesson: block() to the melee robot and the tank (3-2), the utility robot's slow() (3-6).
        public const string CodeBlock = "while True:\n    enemy = get_nearest_enemy()\n    block(enemy)";
        public const string CodeSlow = "while True:\n    enemy = get_nearest_enemy()\n    slow(enemy)";

        // What the robots of a player who followed the lessons run at a wave: the wave's own lesson on every shooter, the
        // last taught code on the others. Null: that kind of robot has no code yet (the tank before block(), 3-2).
        public sealed class Plan { public string Ranged, Melee, Tank, Utility, Board; }
        public static Plan At(int stage, int wave)
        {
            if (stage == 1) return new Plan { Melee = wave < 3 ? Code11 : Code13 };
            if (stage == 2) return new Plan { Ranged = wave < 5 ? Code21 : Code25, Melee = wave < 3 ? Code13 : Code23 };
            if (stage == 3) return new Plan {
                Ranged = wave < 3 ? Code31 : wave == 3 ? Code33 : wave == 4 ? Code34 : Code35,
                Melee = wave < 4 ? Code23 : Melee34, Tank = wave < 2 ? null : CodeBlock, Utility = wave < 6 ? null : CodeSlow };
            return null; // stage 4: phase 2
        }
        public static int Waves(int stage) => stage == 1 ? 5 : stage == 2 ? 7 : stage == 3 ? 7 : 0;
    }
}

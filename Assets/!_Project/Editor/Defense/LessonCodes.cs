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
        // Stage 4, data structures: every shooter keeps 3-5's pass over get_enemies() and aims it. 4-1: a queue centipede is
        // hit only at its front; 4-3: a stack centipede only at its top (the target put in a box first, changed for a stack);
        // 4-5: the team board's queue, the tank looking out for healers (Tank45) and the shooters taking the first job out
        // and shooting it until it falls or leaves the range (2-5's loop with 3-1's break: a healer queued far off is let go
        // and queued again by the tank); 4-7: a shield broken before the shot; 4-9: down a tree to a leaf.
        const string Pass = "    for enemy in get_enemies():\n        if enemy.reflecting:\n            continue\n";
        const string Aim = "        target = enemy.front()\n        if enemy.type == Enemy.Stack:\n            target = enemy.top()\n";
        const string Jobs = "    if len(jobs) > 0:\n        target = jobs.pop(0)\n        while not target.is_dead():\n            if target.distance(get_my_pos()) > my_attack_range():\n                break\n            shoot(target)\n";
        const string Leaf = "        while target.left or target.right:\n            if target.left:\n                target = target.left\n            else:\n                target = target.right\n";
        const string Shield = "        if target.shield > 0:\n            break_shield(target)\n";
        public const string Code41 = "while True:\n" + Pass + "        shoot(enemy.front())";
        public const string Code43 = "while True:\n" + Pass + Aim + "        shoot(target)";
        public const string Board45 = "jobs = []";
        public const string Tank45 = "while True:\n    for enemy in get_enemies():\n        if enemy.type == Enemy.Healer:\n            if enemy not in jobs:\n                jobs.append(enemy)\n    enemy = get_nearest_enemy()\n    block(enemy)";
        public const string Code45 = "while True:\n" + Jobs + Pass + Aim + "        shoot(target)";
        public const string Code47 = "while True:\n" + Jobs + Pass + Aim + Shield + "        shoot(target)";
        public const string Code49 = "while True:\n" + Jobs + Pass + Aim + Leaf + Shield + "        shoot(target)";
        // Given without a lesson: block() to the melee robot and the tank (3-2).
        public const string CodeBlock = "while True:\n    enemy = get_nearest_enemy()\n    block(enemy)";

        // What the robots of a player who followed the lessons run at a wave: the wave's own lesson on every shooter, the
        // last taught code on the others. Null: that kind of robot has no code yet (the tank before block(), 3-2).
        public sealed class Plan { public string Ranged, Melee, Tank, Board; }
        public static Plan At(int stage, int wave)
        {
            if (stage == 1) return new Plan { Melee = wave < 3 ? Code11 : Code13 };
            if (stage == 2) return new Plan { Ranged = wave < 5 ? Code21 : Code25, Melee = wave < 3 ? Code13 : Code23 };
            if (stage == 3) return new Plan {
                Ranged = wave < 3 ? Code31 : wave == 3 ? Code33 : wave == 4 ? Code34 : Code35,
                Melee = wave < 4 ? Code23 : Melee34, Tank = wave < 2 ? null : CodeBlock };
            return new Plan {
                Ranged = wave < 3 ? Code41 : wave < 5 ? Code43 : wave < 7 ? Code45 : wave < 9 ? Code47 : Code49,
                Melee = Melee34, Tank = wave < 5 ? CodeBlock : Tank45, Board = wave < 5 ? null : Board45 };
        }
        public static int Waves(int stage) => stage == 1 ? 5 : stage == 2 || stage == 3 ? 7 : 10;
    }
}

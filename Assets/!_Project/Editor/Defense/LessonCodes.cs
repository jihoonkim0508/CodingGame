// The code each wave's lesson teaches (and its hint shows), and the code a player who followed the lessons has on each kind
// of robot at each wave. One table for the tutorial builder (answers and hints), the lesson runner (BeginnerLessonChecks plays
// every wave with it) and the GameData check (the stock at each wave unlocks exactly what its code uses). No Unity here.
// Each answer grows out of the one before it by its wave's one new piece.
using System;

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
        // 3-4 (free): 3-3's kind check becomes a reflecting check inside the shooting loop, a break (a reflector can start
        // shining mid-burst); the warrior skips a reflecting enemy.
        public const string Code34 = "while True:\n    enemy = get_nearest_enemy()\n    while not enemy.is_dead():\n        if enemy.reflecting:\n            break\n        if enemy.distance(get_my_pos()) > my_attack_range():\n            break\n        shoot(enemy)";
        public const string Melee34 = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.reflecting:\n        continue\n    if enemy.distance(get_my_pos()) <= my_attack_range():\n        slash()";
        // 3-5: the same two checks over every enemy, front first: a search loop (continue skips one, break ends the search
        // once one is shot, and it starts again from the front).
        public const string Code35 = "while True:\n    for enemy in get_enemies():\n        if enemy.reflecting:\n            continue\n        if enemy.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(enemy)\n        break";
        // Stage 4, data structures: one robot, one job. Shooter A (the first placed) the centipedes: 4-1 the search aimed at
        // a queue's front, 4-3 a stack's top (copied to B and C until their own jobs come). Shooter B the team board's queue (4-5: the tank scouts each healer into jobs
        // once, seen remembering who was reported; B takes the first job and shoots it until it falls). Shooter C the
        // nearest enemy opened up: 4-7 its shield broken, 4-9 down a tree to a leaf first.
        public const string Code41 = "while True:\n    for enemy in get_enemies():\n        target = enemy.front()\n        if target.reflecting:\n            continue\n        if target.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(target)\n        break";
        public const string Code43 = "while True:\n    for enemy in get_enemies():\n        target = enemy.front()\n        if enemy.type == Enemy.Stack:\n            target = enemy.top()\n        if target.reflecting:\n            continue\n        if target.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(target)\n        break";
        public const string Board45 = "jobs = []\nseen = []";
        public const string Tank45 = "while True:\n    for enemy in get_enemies():\n        if enemy.type != Enemy.Healer:\n            continue\n        if enemy not in seen:\n            seen.append(enemy)\n            jobs.append(enemy)";
        public const string Code45 = "while True:\n    if len(jobs) > 0:\n        target = jobs.pop(0)\n        while not target.is_dead():\n            shoot(target)";
        const string Nearest = "while True:\n    target = get_nearest_enemy()\n", Shield = "    if target.shield > 0:\n        break_shield(target)\n    shoot(target)";
        public const string Code47 = Nearest + Shield;
        public const string Code49 = Nearest + "    while target.left or target.right:\n        if target.left:\n            target = target.left\n        else:\n            target = target.right\n" + Shield;
        // Given without a lesson: block() to the melee robot and the tank (3-2).
        public const string CodeBlock = "while True:\n    enemy = get_nearest_enemy()\n    block(enemy)";

        // What the robots of a player who followed the lessons run at a wave: the last taught code on each robot. Ranged: per
        // shooter by placement order (A, B, C; one entry for every shooter before Stage 4, a shooter past the list runs the
        // last). Null: that kind of robot has no code yet (the tank before block(), 3-2).
        public sealed class Plan
        {
            public string[] Ranged; public string Melee, Tank, Board;
            // The code of the n-th placed (from 0) robot of the role.
            public string For(RobotRole role, int n) => role == RobotRole.Ranged ? Ranged?[Math.Min(n, Ranged.Length - 1)] : role == RobotRole.Melee ? Melee : Tank;
        }
        public static Plan At(int stage, int wave)
        {
            if (stage == 1) return new Plan { Melee = wave < 3 ? Code11 : Code13 };
            if (stage == 2) return new Plan { Ranged = new[] { wave < 5 ? Code21 : Code25 }, Melee = wave < 3 ? Code13 : Code23 };
            if (stage == 3) return new Plan {
                Ranged = new[] { wave < 3 ? Code31 : wave == 3 ? Code33 : wave == 4 ? Code34 : Code35 },
                Melee = wave < 4 ? Code23 : Melee34, Tank = wave < 2 ? null : CodeBlock };
            return new Plan {
                // 4-1..4-4 every shooter on the centipede code (the lessons tell the player to copy it), B leaves at 4-5, C at 4-7.
                Ranged = new[] { wave < 3 ? Code41 : Code43, wave < 3 ? Code41 : wave < 5 ? Code43 : Code45, wave < 3 ? Code41 : wave < 7 ? Code43 : wave < 9 ? Code47 : Code49 },
                Melee = Melee34, Tank = wave < 5 ? CodeBlock : Tank45, Board = wave < 5 ? null : Board45 };
        }
        public static int Waves(int stage) => stage == 1 ? 5 : stage == 2 || stage == 3 ? 7 : 10;
    }
}

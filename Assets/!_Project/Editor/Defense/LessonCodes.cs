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
        // 3-1: a turn whose nearest enemy is no tank is skipped (2-1's shot, no is_dead() loop: the code finds its enemy anew every
        // turn, so stage 3 has none, 2026-12-05 '3-1부분부터 isdead코드 뺴. 타게팅을 위한코드였네').
        public const string Code31 = "while True:\n    enemy = get_nearest_enemy()\n    if enemy.type != Enemy.Tank:\n        continue\n    shoot(enemy)";
        // 3-2: the tank looked for among every enemy, front first, not only the nearest (3-1's code waits while a non-tank is the
        // nearest); the first in range is shot and the search starts over from the front (break), so the front tank falls first.
        public const string Code32 = "while True:\n    for enemy in get_enemies():\n        if enemy.type != Enemy.Tank:\n            continue\n        if enemy.distance(get_my_pos()) <= my_attack_range():\n            shoot(enemy)\n            break";
        // 3-3 (the reflector comes): the warrior holds its slash while a reflecting enemy is in its range, a True/False flag set by
        // looking at every enemy (2026-12-05, 'True False 블록만들어서 flag 두는거 어떄? 근접코드에서').
        public const string Melee33 = "while True:\n    safe = True\n    for e in get_enemies():\n        if e.reflecting:\n            if e.distance(get_my_pos()) <= my_attack_range():\n                safe = False\n    enemy = get_nearest_enemy()\n    if safe:\n        if enemy.distance(get_my_pos()) <= my_attack_range():\n            slash()";
        // 4-1 on (the queue centipede comes): a slash hits a queue only at its front, so the warrior swings when the front is in
        // range, not a segment behind it that would bounce it off ('4-1 근접코드 잘못된거같은데', 2026-12-05).
        public const string Melee41 = "while True:\n    safe = True\n    for e in get_enemies():\n        if e.reflecting:\n            if e.distance(get_my_pos()) <= my_attack_range():\n                safe = False\n    enemy = get_nearest_enemy()\n    if enemy.type == Enemy.Queue:\n        enemy = enemy.front()\n    if safe:\n        if enemy.distance(get_my_pos()) <= my_attack_range():\n            slash()";
        // 3-3: every enemy, front first: a reflector that is reflecting is skipped (continue), and every other one in range is shot;
        // no break, the for goes through them all and the outer loop starts again from the front (2026-12-05, the user's code).
        public const string Code33 = "while True:\n    for enemy in get_enemies():\n        if enemy.type == Enemy.Reflector:\n            if enemy.reflecting:\n                continue\n        if enemy.distance(get_my_pos()) <= my_attack_range():\n            shoot(enemy)";
        // Stage 4, data structures: 4-1 the search aimed at a queue's front, 4-2 a stack's top (on shooter A, copied to the
        // others). 4-3 the library (2026-12-04): 4-2's search moves into one library function, shoot_centipede(), and every
        // shooter calls it in one line. 4-4 the tree: shooter C goes down to a leaf (Tree44, built in its own code), and that
        // code moves into the library as shoot_leaf(), which B and C call. Each kind is asked first (2026-12-05, '전체적으로 enemy type
        // 체크가 없네. 추가해'): target is the enemy itself, its front only for a queue, its top only for a stack, and reflecting is
        // looked at only on a reflector.
        public const string Code41 = "while True:\n    for enemy in get_enemies():\n        target = enemy\n        if enemy.type == Enemy.Queue:\n            target = enemy.front()\n        if target.type == Enemy.Reflector:\n            if target.reflecting:\n                continue\n        if target.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(target)\n        break";
        public const string Code42 = "while True:\n    for enemy in get_enemies():\n        target = enemy\n        if enemy.type == Enemy.Queue:\n            target = enemy.front()\n        if enemy.type == Enemy.Stack:\n            target = enemy.top()\n        if target.type == Enemy.Reflector:\n            if target.reflecting:\n                continue\n        if target.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(target)\n        break";
        // The library's text (DefenseTeamBoard.Text): its def functions, a blank line between them.
        const string Loop = "while True:\n";
        public const string Library43 = "def shoot_centipede():\n    for enemy in get_enemies():\n        target = enemy\n        if enemy.type == Enemy.Queue:\n            target = enemy.front()\n        if enemy.type == Enemy.Stack:\n            target = enemy.top()\n        if target.type == Enemy.Reflector:\n            if target.reflecting:\n                continue\n        if target.distance(get_my_pos()) > my_attack_range():\n            continue\n        shoot(target)\n        break";
        public const string Code43 = Loop + "    shoot_centipede()";
        const string Nearest = Loop + "    target = get_nearest_enemy()\n";
        const string Descend = "    while target.left or target.right:\n        if target.left:\n            target = target.left\n        else:\n            target = target.right\n    shoot(target)";
        public const string Tree44 = Nearest + Descend;
        public const string Library44 = Library43 + "\n\ndef shoot_leaf():\n    target = get_nearest_enemy()\n" + Descend;
        public const string Code44 = Loop + "    shoot_leaf()";
        // Given without a lesson with the tank (2-5's reward): block() is the hold, the tank holds only while it runs.
        public const string CodeBlock = "while True:\n    block()";

        // What the robots of a player who followed the lessons run at a wave: the last taught code on each robot. Ranged: per
        // shooter by placement order (A, B, C; one entry for every shooter before Stage 4, a shooter past the list runs the
        // last). Null: that kind of robot has no code yet (the tank before 2-6). Board: the library's text, if any.
        public sealed class Plan
        {
            public string[] Ranged; public string Melee, Tank, Board;
            // The code of the n-th placed (from 0) robot of the role.
            public string For(RobotRole role, int n) => role == RobotRole.Ranged ? Ranged?[Math.Min(n, Ranged.Length - 1)] : role == RobotRole.Melee ? Melee : Tank;
        }
        public static Plan At(int stage, int wave)
        {
            if (stage == 1) return new Plan { Melee = wave < 3 ? Code11 : Code13 };
            if (stage == 2) return new Plan { Ranged = new[] { wave == 5 ? Code25 : Code21 }, Melee = wave < 3 ? Code13 : Code23, Tank = wave < 6 ? null : CodeBlock };
            if (stage == 3) return new Plan {
                Ranged = new[] { wave < 2 ? Code31 : wave == 2 ? Code32 : Code33 },
                Melee = wave < 3 ? Code23 : Melee33, Tank = CodeBlock };
            return new Plan {
                // 4-1, 4-2 every shooter on the centipede code (the lessons tell the player to copy it); from 4-3 every shooter
                // calls the library's shoot_centipede(), from 4-4 B and C its shoot_leaf().
                Ranged = wave < 3 ? new[] { wave < 2 ? Code41 : Code42 } : wave == 3 ? new[] { Code43 } : new[] { Code43, Code44, Code44 },
                Melee = Melee41, Tank = CodeBlock, Board = wave < 3 ? null : wave == 3 ? Library43 : Library44 };
        }
        // Stages 3 and 4 have no free waves since 2026-12-04 (six robots, the cap, stand by then): every wave but the boss teaches.
        // The sixth robot, the third shooter, comes with 2-7's clear (2026-12-05, '초반부터 너무 로봇 다주지 않도록').
        public static int Waves(int stage) => stage == 1 ? 5 : stage == 2 ? 7 : stage == 3 ? 4 : 5;
        public static bool Lesson(int stage, int wave) => wave < Waves(stage) && (stage > 2 || wave % 2 == 1);
    }
}

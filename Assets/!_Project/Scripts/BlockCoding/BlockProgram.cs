using System;
using System.Collections.Generic;

namespace CodingGame.BlockCoding
{
    public enum BlockKind
    {
        Attack, Wait, While, If, Elif, Else, NearestEnemy, Distance,
        PositionX, PositionY, Number, Comparison, True, False, DeclareVariable, Variable,
        For, Break, Continue, Slash, Block, Boom, Shot,
        // Scenes and assets store these as ints, so every member from here on is pinned: 23 was slow() (removed 2026-12-01).
        Buff = 24, Hp = 25, MyAttackRange = 26, MyPos = 27,
        IsDead = 28, Arithmetic = 29,
        EnemyTypeOf = 30, // enemy.type: a member of an enemy variable (receiver in Arguments[0])
        EnemyTypeName = 31, // Enemy.Normal / Enemy.Fast / Enemy.Tank: Value is the name
        ForEach = 32, // for e in get_enemies(): Value is the loop variable's name, Arguments[0] the list
        GetEnemies = 33, // get_enemies(): the active enemies, front of the road first (only as a for-each's list)
        Shield = 34, // enemy.shield: a member like hp
        BreakShield = 35, // break_shield(enemy): the shooter's second action
        Front = 36, Top = 37, // enemy.front() / enemy.top(): a centipede's hittable end as an Enemy (queue: first in, stack: last in)
        Size = 38, // enemy.size: how many segments its centipede has (1 for any other enemy)
        // 39..41 came with the reflector, 42..45 with the tree legion (they were 39..42 on that branch; the merge rewrote its
        // scene/asset ints, see BlockKindOrderCheck). New kinds append after the last.
        And = 39, // a and b: two conditions
        Reflecting = 40, // enemy.reflecting: a member condition like is_dead() (a Reflector bouncing hits back)
        MyHp = 41, // my_hp(): the robot's own health
        Left = 42, Right = 43, // enemy.left / enemy.right: a tree node's child as an Enemy, None when it has none (or it died)
        Or = 44, // a or b: two conditions
        WhileCondition = 45, // while <condition>: a loop that tests its condition before every turn
        // The team (stage 4): lists, dicts and robots as objects. A list or dict made on the team board is one object every
        // robot's code shares (DefenseTeamBoard).
        EmptyList = 46, // []: a new empty list
        DictLiteral = 47, // {k: v, k: v, k: v}: three key/value holes; a pair left empty is left out
        Append = 48, // x.append(v): statement, receiver in Arguments[0]
        Pop = 49, // x.pop(0): a list's member, takes its first item out
        Len = 50, // len(x)
        In = 51, // v in x / v not in x: Value is "in" or "not in"
        Not = 52, // not c
        Index = 53, // d[k]: a dict's value (or a list's item)
        GetRobots = 54, // get_robots(): the placed robots
        Role = 55, // r.role: a robot's member
        RobotRoleName = 56, // Robot.Melee / Robot.Ranged / Robot.Tank: Value is the name
        BuffRobot = 57, // retired with Buff (2026-11-26): kept for the ints after it, nothing makes or compiles either
        WeakPoint = 58 // e.weak_point(): the part of the enemy that can be hit now
    }

    public static class BlockKinds
    {
        // The buff's blocks left the game (2026-11-26); their ints stay, nothing grants, lists, compiles or runs them.
        public static bool Retired(BlockKind kind) => kind == BlockKind.Buff || kind == BlockKind.BuffRobot;
    }

    [Serializable]
    public sealed class CodeBlock
    {
        public BlockKind Kind;
        public string Value = "0";
        public List<CodeBlock> Arguments = new List<CodeBlock>();
        public List<CodeBlock> Body = new List<CodeBlock>();

        public CodeBlock(BlockKind kind, string value = "0", params CodeBlock[] arguments)
        {
            Kind = kind;
            Value = value;
            Arguments.AddRange(arguments);
        }
    }
}

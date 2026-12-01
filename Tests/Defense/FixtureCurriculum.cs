using CodingGame.BlockCoding;
using CodingGame.Defense;

// A 15-wave supply-and-reward table for LearningCheck's flow checks (supplies before a lesson, rewards once after a wave).
// It was DefenseCurriculum.Create(), the game's default lessons, long after the campaign moved to GameData/Award.md: a
// DefenseProgression made without lessons silently got this older curriculum (stage 1 = variables). The game has no default
// lessons now; the table lives on only as this fixture.
static class FixtureCurriculum
{
    static BlockStock B(BlockKind kind, int count = 1) => new BlockStock { kind = kind, count = count };
    static RobotStock R(RobotRole role, int count = 1) => new RobotStock { role = role, count = count };
    public static WaveLesson[] Create() => new[] {
        new WaveLesson { stage=1, wave=1, topic="변수: damage 값 변경", robots=new[]{R(RobotRole.Ranged,2)}, blocks=new[]{B(BlockKind.Shot,2),B(BlockKind.DeclareVariable,4),B(BlockKind.Number,4),B(BlockKind.NearestEnemy,2),B(BlockKind.Variable,2)}, rewards=new[]{B(BlockKind.Shot)} },
        new WaveLesson { stage=1, wave=2, topic="여러 변수: damage와 range", blocks=new[]{B(BlockKind.DeclareVariable,2),B(BlockKind.Number,2)}, rewards=new[]{B(BlockKind.Shot)} },
        new WaveLesson { stage=1, wave=3, topic="조건: 거리 비교", blocks=new[]{B(BlockKind.If,2),B(BlockKind.Comparison,2),B(BlockKind.Variable,4),B(BlockKind.Number,4)}, rewards=new[]{B(BlockKind.Comparison)} },
        new WaveLesson { stage=1, wave=4, topic="조건값 변경과 배치 전략", rewards=new[]{B(BlockKind.Number)} },
        new WaveLesson { stage=1, wave=5, topic="변수와 조건: 보스 종합 실습", blocks=new[]{B(BlockKind.DeclareVariable,2),B(BlockKind.Variable,2),B(BlockKind.Number,2)}, rewards=new[]{B(BlockKind.Shot)} },
        new WaveLesson { stage=2, wave=1, topic="반복 해금: while True", robots=new[]{R(RobotRole.Utility)}, blocks=new[]{B(BlockKind.While,2),B(BlockKind.If,2),B(BlockKind.Comparison,2),B(BlockKind.DeclareVariable),B(BlockKind.Variable,3),B(BlockKind.NearestEnemy,3),B(BlockKind.PositionX),B(BlockKind.PositionY),B(BlockKind.Number,4),B(BlockKind.Slow)}, rewards=new[]{B(BlockKind.While)} },
        new WaveLesson { stage=2, wave=2, topic="거리 기준값 조정", rewards=new[]{B(BlockKind.Comparison)} },
        new WaveLesson { stage=2, wave=3, topic="거리 조건과 감속", rewards=new[]{B(BlockKind.Slow)} },
        new WaveLesson { stage=2, wave=4, topic="탱커 로봇: 길막기", robots=new[]{R(RobotRole.Tank)}, blocks=new[]{B(BlockKind.Block),B(BlockKind.Elif),B(BlockKind.Else),B(BlockKind.True),B(BlockKind.False),B(BlockKind.BreakShield),B(BlockKind.Shield,2)}, rewards=new[]{B(BlockKind.Comparison)} },
        new WaveLesson { stage=2, wave=5, topic="거리 조건과 분기 종합", rewards=new[]{B(BlockKind.If)} },
        new WaveLesson { stage=3, wave=1, topic="while True로 계속 반복", robots=new[]{R(RobotRole.Melee)}, blocks=new[]{B(BlockKind.While,2),B(BlockKind.Number,3),B(BlockKind.Boom),B(BlockKind.Block),B(BlockKind.NearestEnemy,2),B(BlockKind.Variable,2)}, rewards=new[]{B(BlockKind.While)} },
        new WaveLesson { stage=3, wave=2, topic="반복 안 명령 바꾸기", rewards=new[]{B(BlockKind.Number),B(BlockKind.WhileCondition),B(BlockKind.Or),B(BlockKind.Left,2),B(BlockKind.Right,2),B(BlockKind.Else)} },
        new WaveLesson { stage=3, wave=3, topic="반복과 공격 효율", rewards=new[]{B(BlockKind.While),B(BlockKind.Front),B(BlockKind.Top),B(BlockKind.Elif)} },
        new WaveLesson { stage=3, wave=4, topic="반복 멈추기: break와 continue", blocks=new[]{B(BlockKind.Break),B(BlockKind.Continue),B(BlockKind.ForEach),B(BlockKind.GetEnemies),B(BlockKind.If),B(BlockKind.Comparison),B(BlockKind.EnemyTypeName),B(BlockKind.DeclareVariable),B(BlockKind.Variable,2)}, rewards=new[]{B(BlockKind.Wait)} },
        new WaveLesson { stage=3, wave=5, topic="반복문 선택과 응용", rewards=new[]{B(BlockKind.While)} }
    };
}

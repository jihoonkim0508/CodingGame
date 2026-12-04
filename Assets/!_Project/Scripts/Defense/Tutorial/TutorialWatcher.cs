using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodingGame.Defense
{
    // Turns live simulation changes into tutorial signals (TutorialSignals.FirstKill/FirstAttack/Leak/WaveCleared/ProgramMatches).
    // Plain C# so the headless checks cover it; TutorialDirector polls it once per frame.
    public sealed class TutorialWatcher
    {
        DefenseSimulation session;
        int wave = -1, killsAtWaveStart, leaks;
        bool firstKill, firstAttack, cleared, ended, near;
        double swingEnds, playEnds, killSwingEnds;
        bool killSwingEnded;
        int runsSeen;
        DefenseProgram watchedProgram;
        readonly List<string> signals = new List<string>();
        readonly List<EnemyState> road = new List<EnemyState>();

        // Installation order: Robot.Unit.0 is the first robot placed (1-3's loop lesson teaches the warrior from 1-1).
        // Sorted again only when the simulation's robot list changed (asked many times a frame); a new array then, so a list
        // a caller still holds stays as it was.
        public static IReadOnlyList<RobotState> OrderedRobots(DefenseSimulation sim)
        {
            if (sim == null) return Array.Empty<RobotState>();
            if (sim == orderedOf && SameRobots(sim.Robots)) return ordered;
            orderedOf = sim; orderedFrom.Clear(); orderedFrom.AddRange(sim.Robots);
            return ordered = sim.Robots.OrderBy(robot => robot.Id).ToArray();
        }
        static DefenseSimulation orderedOf;
        static RobotState[] ordered;
        static readonly List<RobotState> orderedFrom = new List<RobotState>();
        static bool SameRobots(List<RobotState> robots)
        {
            if (robots.Count != orderedFrom.Count) return false;
            for (int i = 0; i < robots.Count; i++) if (robots[i] != orderedFrom[i]) return false;
            return true;
        }
        // A negative index counts from the newest (-1: 2-3's warrior, stood by the road by the lesson itself).
        // From TutorialKeys.RoleUnit on: the first placed robot of that kind (RoleUnit + (int)RobotRole), for a lesson that
        // teaches "the shooter" in a stage where the player chose what to place first (Stage 3 on); NthOf the n-th of that kind.
        public static RobotState Robot(DefenseSimulation sim, int index)
        {
            var robots = OrderedRobots(sim);
            if (index >= TutorialKeys.RoleUnit)
            {
                var role = TutorialKeys.RoleOf(index); int n = TutorialKeys.NthIn(index);
                foreach (var robot in robots) if (robot.Spec.role == role && n-- == 0) return robot;
                return null;
            }
            if (index < 0) index += robots.Count;
            return index >= 0 && index < robots.Count ? robots[index] : null;
        }
        public static int RobotIndex(DefenseSimulation sim, int id)
        {
            var robots = OrderedRobots(sim);
            for (int i = 0; i < robots.Count; i++) if (robots[i].Id == id) return i;
            return -1;
        }
        public static RobotState TeachingRobot(DefenseSimulation sim) => Robot(sim, 0);

        // Generated Python body equals the expected lines, ignoring the def header, indentation, blank lines and the names the
        // player gave variables (any name holding the enemy object works, not only `enemy`). The same lines in another order
        // also count: the program only runs once it compiles, so a line that uses a variable before it is set never gets here.
        // Any loop count of one or more counts as the lesson's (play feedback 3: a player who typed range(100) into 1-1's new
        // loop was stuck on the next step).
        public static bool Matches(DefenseProgram program, string expected)
        {
            if (program == null) return false;
            // Asked every frame while a step waits on the code: worked out again only when the code or the lesson's lines change.
            string source = program.Source;
            if (source != null && source == matchedSource && expected == matchedExpected) return matched;
            matchedSource = source; matchedExpected = expected;
            return matched = Compare(program, expected);
        }
        static string matchedSource, matchedExpected;
        static bool matched;
        static bool Compare(DefenseProgram program, string expected)
        {
            var actual = Canonical(Lines(Own(program))).Select(AnyCount).ToList();
            var wanted = Canonical(Lines(expected)).Select(AnyCount).ToList();
            return actual.SequenceEqual(wanted) || actual.OrderBy(l => l).SequenceEqual(wanted.OrderBy(l => l));
        }
        public static bool ConditionMatches(string condition, DefenseProgram program, string expected, string reference)
        {
            string Bare(string text) => Regex.Replace(text ?? "", @"\s", "");
            if (program == null || string.IsNullOrWhiteSpace(reference)) return Bare(condition) == Bare(expected);
            var actual = Canonical(Lines(Own(program)).Append("if " + condition).ToList());
            var wanted = Canonical(Lines(reference).Append("if " + expected).ToList());
            return Bare(actual.Last()) == Bare(wanted.Last());
        }
        // The robot's own function without its def line; the player's own functions written after it are not the lesson's.
        static string Own(DefenseProgram program) => string.Join("\n", program.Source.Replace("\r", "").Split('\n').Skip(1).TakeWhile(line => !line.StartsWith("def ")));
        static string AnyCount(string line) => Regex.Replace(line, @"\brange\([1-9]\d*\)", "range(n)");
        static List<string> Lines(string text) =>
            (text ?? "").Replace("\r", "").Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        static readonly Regex Assignment = new Regex(@"^([^\W\d]\w*)\s*=(?!=)"); // any Python name, Korean included
        // Variables renamed v0, v1… in the order they are first set; attributes and calls (.hp, get_my_pos()) keep their names.
        static List<string> Canonical(List<string> lines)
        {
            var names = new List<string>();
            foreach (var line in lines) { var m = Assignment.Match(line); if (m.Success && !names.Contains(m.Groups[1].Value)) names.Add(m.Groups[1].Value); }
            if (names.Count == 0) return lines;
            var name = new Regex(@"(?<![\w.])(" + string.Join("|", names.Select(Regex.Escape)) + @")(?!\w)");
            return lines.Select(line => name.Replace(line, m => "v" + names.IndexOf(m.Value))).ToList();
        }

        // From now on only runs that end later count for PlayEnded (a run ended before, swing still playing, does not).
        public void ForgetRuns() { playEnds = -1; runsSeen = watchedProgram?.CompletedRuns ?? 0; }
        // Signals raised since the last poll. expectedCode (optional) adds ProgramMatches while robot robotIndex's code matches it.
        public IReadOnlyList<string> Poll(DefenseSimulation sim, string expectedCode = null, int robotIndex = 0)
        {
            signals.Clear();
            if (sim == null) return signals;
            if (sim != session || sim.WaveIndex != wave)
            {
                session = sim; wave = sim.WaveIndex; killsAtWaveStart = sim.Kills; leaks = sim.Leaks; firstKill = firstAttack = cleared = ended = near = killSwingEnded = false; road.Clear(); swingEnds = playEnds = killSwingEnds = -1;
            }
            if (!firstKill && sim.Kills > killsAtWaveStart)
            {
                firstKill = true; signals.Add(TutorialSignals.FirstKill);
                // The robot that made it: its swing ends when it could act again.
                var killer = sim.Robots.Where(r => r.KillsThisWave > 0).OrderByDescending(r => r.NextAction).FirstOrDefault();
                killSwingEnds = killer != null ? killer.NextAction : sim.Time;
            }
            if (!killSwingEnded && killSwingEnds >= 0 && sim.Time + 1e-6 >= killSwingEnds) { killSwingEnded = true; signals.Add(TutorialSignals.KillSwingEnded); }
            // The line is about the lesson's robot (the step's: robot 0 but in 2-3), not another robot swinging first.
            if (!firstAttack && Robot(sim, robotIndex)?.ActionsThisWave > 0)
            { firstAttack = true; signals.Add(TutorialSignals.FirstAttack); }
            if (sim.Leaks > leaks) { leaks = sim.Leaks; signals.Add(TutorialSignals.Leak); }
            // An enemy on the road last poll, now off it with health left, reached the core (a killed one has none).
            foreach (var e in road) if (!e.Active && e.Health > 0 && e.Spec.type == EnemyType.Tank) { signals.Add(TutorialSignals.LeakTank); break; }
            road.Clear(); foreach (var e in sim.Enemies) if (e.Active) road.Add(e);
            var teacher = TeachingRobot(sim);
            // Once the first run has ended and its swing has played out (the robot could act again), at any attack speed; a
            // later 실행 does not push it back.
            if (swingEnds < 0 && teacher?.Program != null && teacher.Program.CompletedRuns > 0) swingEnds = teacher.NextAction;
            if (!ended && swingEnds >= 0 && sim.Time + 1e-6 >= swingEnds) { ended = true; signals.Add(TutorialSignals.FunctionEnded); }
            // A run's end once its swing has played out, so a line about a 실행 press waits until that swing has landed: the
            // first run to end since ForgetRuns (a later press does not push it back, so pressing on cannot hold the line off).
            if (teacher?.Program != watchedProgram) { watchedProgram = teacher?.Program; runsSeen = 0; }
            if (watchedProgram != null && watchedProgram.CompletedRuns > runsSeen) { runsSeen = watchedProgram.CompletedRuns; if (playEnds < 0) playEnds = teacher.NextAction; }
            if (playEnds >= 0 && sim.Time + 1e-6 >= playEnds) { playEnds = -1; signals.Add(TutorialSignals.PlayEnded); }
            if (!near && teacher != null && sim.Phase == BattlePhase.Running && sim.Enemies.Any(e => e.Active &&
                System.Numerics.Vector2.DistanceSquared(e.Position, teacher.Position) <= teacher.Range * teacher.Range))
            { near = true; signals.Add(TutorialSignals.EnemyInRange); }
            if (!cleared && sim.BaseHealth > 0 && (sim.Phase == BattlePhase.Reward || sim.Phase == BattlePhase.Victory))
            { cleared = true; signals.Add(TutorialSignals.WaveCleared); }
            if (!string.IsNullOrWhiteSpace(expectedCode) && Matches(Robot(sim, robotIndex)?.Program, expectedCode)) signals.Add(TutorialSignals.ProgramMatches);
            return signals;
        }
    }
}

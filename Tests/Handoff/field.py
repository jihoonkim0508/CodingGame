import io, sys
path = sys.argv[1] + '/Assets/!_Project/Editor/Defense/BeginnerLessonChecks.cs'
raw = io.open(path, encoding='utf-8', newline='').read()
s = raw.replace('\r\n', '\n')
old = '''            battle.StartBattle();
            Require(sim.Phase == BattlePhase.Running, wave + " did not start: " + sim.StartError());'''
new = '''            // The field as it is fought on, for Tests/Defense/BalanceCheck (BalanceField.txt holds these lines): the road and
            // where each robot stands.
            string N(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            Log("FIELD " + wave + " bounds=" + N(sim.Setup.Min.X) + "," + N(sim.Setup.Min.Y) + ";" + N(sim.Setup.Max.X) + "," + N(sim.Setup.Max.Y) +
                " routes=" + string.Join("|", sim.Setup.Routes.Select(r => N(r.HalfWidth) + ":" + string.Join(";", r.Points.Select(p => N(p.X) + "," + N(p.Y))))) +
                " robots=" + string.Join(";", TutorialWatcher.OrderedRobots(sim).Select(r => r.Spec.role + "@" + N(r.Position.X) + "," + N(r.Position.Y))));
            battle.StartBattle();
            Require(sim.Phase == BattlePhase.Running, wave + " did not start: " + sim.StartError());'''
assert old in s
io.open(path, 'w', encoding='utf-8', newline='').write(s.replace(old, new).replace('\n', '\r\n'))
print('ok')

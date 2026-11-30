using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 군단 트리 자연물 (2026-11-30): the tree legion in the approved 자연물 design on the 3-3 road at the battle camera's angle,
    // a full depth-3, a full depth-2 and a depth-1 tree (the wave cut to its trees, their seed picked for those shapes; the
    // robots hold their fire and the core takes no damage), a close-up of the depth-3 tree from in front, its stone dust early
    // in a drag, and the depth-2 tree once a leaf is cut (withered branch, leaf puff): TestResults/Editor/treelook/NN_*.png,
    // 1920x1080. Logs the trunk's pose through one drag. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunTreeLook -logFile tree.log
    public static partial class ScreenTour
    {
        public static void RunTreeLook() => Start("TestResults/Editor/treelook", TreeLook());

        static IEnumerator TreeLook()
        {
            DevTest.PlayDefense(3, 3, true, new DefenseTestOptions { tutorial = false, tutorialInput = false, baseDamage = false });
            yield return Until(() => DevTest.Ready);
            yield return Seconds(.5);
            Deploy();
            var battle = DevTest.Battle; var sim = battle.Simulation;
            // The wave's trees alone (as the F2 balance window sets a wave), in the order they come: full to depth 3, full to
            // depth 2, the root alone.
            sim.SetWaveGroups(sim.Setup.Stage, sim.WaveIndex, sim.Setup.Waves[sim.WaveIndex].Where(g => g.Enemy.type == EnemyType.Tree).ToArray());
            int Full(int seed, int count)
            {
                var nodes = TreeNode.Roll((uint)(seed + sim.Setup.Stage * 1000003 + sim.WaveIndex * 7919 + count), out int depth);
                return nodes.Count == (1 << depth) - 1 ? depth : 0;
            }
            sim.Setup.TreeSeed = Enumerable.Range(0, 1 << 22).First(s => Full(s, 0) == 3 && Full(s, 1) == 2 && Full(s, 2) == 1);
            Debug.Log($"[ScreenTour] tree seed {sim.Setup.TreeSeed}");
            var selection = Object.FindAnyObjectByType<DefenseSelectionCamera>();
            var view = (Camera)typeof(DefenseSelectionCamera).GetField("battleCamera", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(selection);
            battle.StartBattle(); DevTest.Speed(3);
            void Hold() { foreach (var bot in sim.Robots) bot.NextAction = sim.Time + 999; }
            Hold();
            EnemyState Tree(int depth) => sim.Enemies.FirstOrDefault(e => e.Active && e.Node != null && e.Node.Parent == null &&
                sim.Enemies.Where(c => c.Node?.Root == e).Max(c => c.Node.Depth) == depth);
            string Nodes(EnemyState tree) => string.Join(", ", sim.Enemies.Where(e => e.Node?.Root == tree).Select(e => $"{e.Node.Depth}/{e.Node.Slot}{(e.Active ? e.Node.Open ? "*" : "" : " dead")}"));
            Vector3 Centre(EnemyState tree, int depth) => new Vector3(tree.Position.X, .8f + .55f * depth, tree.Position.Y);
            // The tree's drag cycle (DefenseTreeView: 1.2 s, its own phase by id).
            float Cycle(EnemyState tree) => Mathf.Repeat((float)(sim.Time / 1.2) + tree.Id * .618f, 1);
            foreach (int depth in new[] { 3, 2, 1 })
            {
                EnemyState tree = null;
                yield return Until(() => (tree = Tree(depth)) != null, 120);
                if (tree == null) { Debug.LogWarning("[ScreenTour] no depth-" + depth + " tree"); continue; }
                Hold();
                yield return Until(() => sim.Time > tree.SpawnedAt + 3.5, 20); // a few drags onto the road
                DevTest.Speed(1);
                selection.FocusBoss(Centre(tree, depth));
                yield return Seconds(1.1);
                Debug.Log($"[ScreenTour] depth-{depth} tree: " + Nodes(tree));
                yield return Shot("tree_depth" + depth);
                if (depth == 3)
                {
                    // Close, from in front of it at the battle camera's pitch: the face, the crown spread out to the camera.
                    var battleTurn = view.transform.rotation;
                    var from = tree.Position; yield return Seconds(.3);
                    var walk = new Vector3(tree.Position.X - from.X, 0, tree.Position.Y - from.Y).normalized;
                    float pitch = Mathf.Asin(-(battleTurn * Vector3.forward).y);
                    view.transform.position = Centre(tree, depth) + (walk * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * 8.5f;
                    view.transform.rotation = Quaternion.LookRotation(Centre(tree, depth) - view.transform.position);
                    yield return Seconds(.4);
                    yield return Shot("tree_close");
                    // The stone dust a moment after a drag starts (u = .3), close to the trunk from behind and to its right at the
                    // battle camera's pitch, so the lean and the dust behind and beside the base both show.
                    yield return Until(() => Cycle(tree) > .9f, 3);
                    var side = (Vector3.Cross(Vector3.up, walk) - walk * .7f).normalized;
                    view.transform.position = Centre(tree, 1) + (side * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * 6.5f;
                    view.transform.rotation = Quaternion.LookRotation(Centre(tree, 1) - view.transform.position);
                    yield return Until(() => Cycle(tree) > .48f && Cycle(tree) < .56f, 3);
                    Debug.Log($"[ScreenTour] dust at u {Cycle(tree):0.00}, blocked {tree.BlockedBy}, stunned {tree.Stunned(sim.Time)}");
                    yield return Shot("tree_dust");
                    // The trunk's pose through one drag (the root's view stands at its feet, the nodes up on branches).
                    var at = new Vector3(tree.Position.X, 0, tree.Position.Y);
                    var model = Object.FindObjectsByType<DefenseTreeView>(FindObjectsSortMode.None).OrderBy(v => (v.transform.position - at).sqrMagnitude).First().transform.Find("Model");
                    foreach (float u in new[] { .15f, .29f, .45f, .8f, .97f })
                    {
                        yield return Until(() => Mathf.Abs(Cycle(tree) - u) < .025f, 2);
                        var e = model.localEulerAngles;
                        Debug.Log($"[ScreenTour] drag u {Cycle(tree):0.00}: lean {Mathf.DeltaAngle(0, e.x):0.0}, roll {Mathf.DeltaAngle(0, e.z):0.0}, yaw {Mathf.DeltaAngle(0, e.y):0.0}, " +
                                  $"ahead {model.localPosition.z:0.00}, height x{model.localScale.y / DefenseTreeView.Unit:0.000}");
                    }
                }
                if (depth == 2)
                {
                    // A leaf cut (a hit as a robot's would land, through the simulation's own Hit): its branch greys and droops,
                    // its leaves puff.
                    var leaf = sim.Enemies.First(e => e.Node?.Root == tree && e.Node.Depth == 2);
                    typeof(DefenseSimulation).GetMethod("Hit", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(sim, new object[] { leaf, 9999f, sim.Robots[0].Id, false, null, null });
                    yield return Seconds(.35);
                    Debug.Log("[ScreenTour] withered: " + Nodes(tree));
                    yield return Shot("tree_withered");
                }
                selection.Restore(); DevTest.Speed(3);
            }
            Debug.Log($"[ScreenTour] tree look done: {sim.Phase}, {sim.Time:0.0} s");
        }
    }
}

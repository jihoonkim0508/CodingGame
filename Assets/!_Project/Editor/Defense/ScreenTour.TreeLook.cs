using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 군단 트리 자연물 (2026-11-30): the tree legion in the approved 자연물 design on the 3-3 road at the battle camera's angle,
    // a full depth-3, a full depth-2 and a depth-1 tree (the wave cut to its trees, their seed picked for those shapes; the
    // robots hold their fire and the core takes no damage); the depth-3 tree walking through its mud (진흙 속 이동) at two more
    // beats, turned to one side and the other, its dirt splash (흙 튀김) at the battle camera, two beats of its walk filmed for
    // a GIF (walk/NNN.png at 20 fps; PIL makes the GIF), the splash close (clods in the air, the soil heaps), then from its
    // side (walking across the screen, the crown edge-on), at an angle
    // and from in front (close), the crown turning with the trunk, and its mud close from behind and to its right (the
    // patch's lip and outline, the wet trail, the stone dust), then stunned (upright and still, all of it purple, its mud kept); the depth-2
    // tree once a leaf is cut (withered branch, leaf puff): TestResults/Editor/treelook/NN_*.png, 1920x1080. Logs the
    // trunk's pose through one beat. Batchmode without -nographics:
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
            // The tree's beat (DefenseTreeView: 1.2 s, its own phase by id); turned furthest at .25 and .75.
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
                    // The walk at the battle camera, turned to one side and then the other (the lean shows in each).
                    foreach (float u in new[] { .25f, .75f })
                    {
                        selection.FocusBoss(Centre(tree, depth)); yield return Seconds(.8); // it walked on
                        yield return Until(() => Mathf.Abs(Cycle(tree) - u) < .02f, 3);
                        yield return Shot(u < .5f ? "tree_turn_a" : "tree_turn_b");
                    }
                    // At the battle camera's pitch, turned to the root's own heading as it is at each shot: from its right (walking
                    // across the screen, the crown edge-on), at an angle (front right), from in front (close: the face, the crown
                    // face-on), and the mud close from behind and to its right, aimed low (the patch's lip and outline, the wet
                    // trail behind it, the stone dust off its back edge).
                    var at = new Vector3(tree.Position.X, 0, tree.Position.Y);
                    var root = Object.FindObjectsByType<DefenseTreeView>(FindObjectsSortMode.None).OrderBy(v => (v.transform.position - at).sqrMagnitude).First().transform;
                    float pitch = Mathf.Asin(-(view.transform.rotation * Vector3.forward).y);
                    // The dirt splash (흙 튀김) at the battle camera, framed at the beat's start so it is centred when roots 1 and 3's
                    // clods come down and root 4's fly up (u .87); two beats of the walk on the game's own fixed step at 20 fps, the camera
                    // riding along (walk/NNN.png, a GIF's frames); the splash close, low from its right and a little ahead as roots 0 and
                    // 2's clods top their arc (u .2): the clods in the air, the soil heaps.
                    yield return Until(() => Cycle(tree) < .04f, 3);
                    selection.FocusBoss(Centre(tree, depth)); yield return Seconds(.8);
                    yield return Until(() => Mathf.Abs(Cycle(tree) - .87f) < .02f, 3);
                    Debug.Log($"[ScreenTour] splash: {root.GetComponentsInChildren<Renderer>().Count(r => r.name == "Clod" && r.enabled)} clods up");
                    yield return Shot("tree_splash");
                    yield return Film("walk", 48, root, view);
                    yield return Until(() => Mathf.Abs(Cycle(tree) - .2f) < .02f, 3);
                    var low = new Vector3(tree.Position.X, .6f, tree.Position.Y);
                    view.transform.position = low + ((root.right + root.forward * .35f).normalized * Mathf.Cos(.45f) + Vector3.up * Mathf.Sin(.45f)) * 6.5f;
                    view.transform.rotation = Quaternion.LookRotation(low - view.transform.position);
                    Debug.Log($"[ScreenTour] splash close: {root.GetComponentsInChildren<Renderer>().Count(r => r.name == "Clod" && r.enabled)} clods up");
                    yield return Shot("tree_splash_close");
                    foreach (var (side, ahead, distance, height, name) in new[] { (1f, 0f, 11f, 2.45f, "tree_across"), (1f, 1f, 11f, 2.45f, "tree_angle"),
                                 (0f, 1f, 8.5f, 2.45f, "tree_close"), (1f, -.7f, 6f, .5f, "tree_mud") })
                    {
                        yield return Seconds(.4);
                        var toward = (root.right * side + root.forward * ahead).normalized;
                        var aim = new Vector3(tree.Position.X, height, tree.Position.Y);
                        view.transform.position = aim + (toward * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * distance;
                        view.transform.rotation = Quaternion.LookRotation(aim - view.transform.position);
                        yield return Shot(name);
                    }
                    Debug.Log($"[ScreenTour] mud at u {Cycle(tree):0.00}, blocked {tree.BlockedBy}, stunned {tree.Stunned(sim.Time)}");
                    // The trunk's pose through one beat (the root's view stands at its feet, the nodes up on branches).
                    var model = root.Find("Model");
                    foreach (float u in new[] { 0f, .25f, .5f, .75f })
                    {
                        yield return Until(() => Mathf.Abs(Mathf.DeltaAngle(Cycle(tree) * 360, u * 360)) < 9, 2);
                        var e = model.localEulerAngles;
                        Debug.Log($"[ScreenTour] walk u {Cycle(tree):0.00}: lean {Mathf.DeltaAngle(0, e.x):0.0}, yaw {Mathf.DeltaAngle(0, e.y):0.0}, " +
                                  $"sink {model.localPosition.y:0.000}, mud {root.Find("Mud").GetComponent<Renderer>().bounds.size}");
                    }
                    // Stunned it stands upright and still: no dust or clods, the trail faded, the mud kept; the whole tree in the
                    // stun's purple (trunk, roots, branches, balls), so the camera stands back to show all of it.
                    tree.Effects.Add(new MovementEffect { Source = -1, StunUntil = sim.Time + 3 });
                    yield return Seconds(1);
                    var stopped = new Vector3(tree.Position.X, 1.3f, tree.Position.Y);
                    view.transform.position = stopped + ((root.right - root.forward * .7f).normalized * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * 10f;
                    view.transform.rotation = Quaternion.LookRotation(stopped - view.transform.position);
                    var still = model.localEulerAngles;
                    Debug.Log($"[ScreenTour] stunned: lean {Mathf.DeltaAngle(0, still.x):0.0}, yaw {Mathf.DeltaAngle(0, still.y):0.0}, sink {model.localPosition.y:0.000}");
                    yield return Shot("tree_stopped");
                    // Its own colours again once the stun is over.
                    yield return Until(() => !tree.Stunned(sim.Time), 5); yield return Seconds(.2);
                    var block = new MaterialPropertyBlock(); root.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith("Leg")).GetPropertyBlock(block);
                    Debug.Log($"[ScreenTour] stun over: a root's colour {(block.isEmpty ? "cleared" : block.GetColor("_BaseColor").ToString())}");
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

        // Frames on the game's own fixed step (Time.captureDeltaTime), the camera riding along with `follow` from where it is
        // now: folder/name/NNN.png.
        static IEnumerator Film(string name, int frames, Transform follow, Camera view)
        {
            bool filmed = false;
            var host = new GameObject("ScreenTour film").AddComponent<Filming>();
            (host.into, host.frames, host.follow, host.view, host.done) = (Path.Combine(folder, name), frames, follow, view, () => filmed = true);
            yield return Until(() => filmed, 60);
            if (!filmed) { Time.captureDeltaTime = 0; Debug.LogWarning("[ScreenTour] film not finished: " + host.into); }
            if (host) Object.DestroyImmediate(host.gameObject);
        }
        [DefaultExecutionOrder(-50)] // after DefenseSelectionCamera, before the battle places its bars from the camera
        sealed class Filming : MonoBehaviour
        {
            public string into; public int frames; public Transform follow; public Camera view; public System.Action done;
            Vector3 offset;
            void Update() => view.transform.position = follow.position + offset;
            IEnumerator Start()
            {
                offset = view.transform.position - follow.position;
                Directory.CreateDirectory(into); foreach (var old in Directory.GetFiles(into, "*.png")) File.Delete(old);
                Time.captureDeltaTime = 1f / 20;
                yield return null; // this frame's step was taken before
                for (int i = 0; i < frames; i++)
                {
                    yield return new WaitForEndOfFrame();
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(into, $"{i:000}.png"), image.EncodeToPNG());
                    Destroy(image);
                }
                Time.captureDeltaTime = 0; done();
            }
        }
    }
}

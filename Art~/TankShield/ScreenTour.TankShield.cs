using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CodingGame.Defense.Editor
{
    // Mockup only (시안/2026-12-03/탱커 방패 막기): records the two tank remodels (Art~/TankShield/tank_shield.py) in 2-6, the tank on the
    // road holding a line, its model swapped at runtime for TankShieldA/B, Idle while free and Block while it holds, the front
    // shield effect (FX_Glass, FX_Lines, GuardShield's shader) on or off. Copy this file into Assets/!_Project/Editor/Defense and
    // the two FBX into Assets/_TankShieldMockup first, then batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunTankShield -logFile ts.log
    // TestResults/Editor/tank-shield/*.mp4 and NN_*.png, 1920x1080.
    public static partial class ScreenTour
    {
        const string Mock = "Assets/_TankShieldMockup";

        public static void RunTankShield()
        {
            foreach (var option in new[] { "A", "B" })
            {
                string fbx = $"{Mock}/TankShield{option}.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
                importer.animationType = ModelImporterAnimationType.Generic;
                var clips = importer.defaultClipAnimations;
                foreach (var c in clips) { c.loopTime = true; c.name = c.name.Contains("Block") ? "Block" : "Idle"; }
                importer.clipAnimations = clips; importer.SaveAndReimport();
                string path = $"{Mock}/TankShield{option}.controller";
                AssetDatabase.DeleteAsset(path);
                var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                var motions = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
                Debug.Log($"[TankShield] {option} clips: {string.Join(", ", motions.Select(c => $"{c.name} {c.length:0.00}s loop {c.isLooping}"))}");
                foreach (var name in new[] { "Idle", "Block" })
                    controller.layers[0].stateMachine.AddState(name).motion = motions.First(c => c.name == name);
            }
            AssetDatabase.SaveAssets();
            Start("TestResults/Editor/tank-shield", TankShield());
        }

        // The swapped tank: its model, animator, effect renderers, and whether the effect is on.
        static Animator mockAnimator; static Renderer[] mockFx; static bool mockFxOn; static float mockFxShown; static string mockState;
        static RobotState mockTank; static DefenseActorView mockView; static MaterialPropertyBlock mockFade;
        static Vector3 mockToCamera; static Renderer mockRobot; static Vector3 mockUpstream; static Transform mockModel, mockFront, mockBase;

        static IEnumerator TankShield()
        {
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            DefenseSelectionCamera.InputLocked = true;
            InputSystem.QueueStateEvent(FakeMouse, new MouseState { position = new Vector2(960, 1060) });
            EditorApplication.update += DriveMock;
            foreach (var option in new[] { "A", "B" })
            {
                yield return Ready(2, 6);
                Deploy();
                var battle = DevTest.Battle; var sim = battle.Simulation; var road = sim.Setup.Routes[0];
                if (!sim.Robots.Any(r => r.Spec.role == RobotRole.Tank)) DevTest.PlaceTeachingRobot(battle, RobotRole.Tank);
                var tank = sim.Robots.Single(r => r.Spec.role == RobotRole.Tank);
                // On a stretch the camera sees side-on: the shield and the enemy it stops are both in view.
                var look = View.transform.forward; look.y = 0; look.Normalize();
                var away = Enumerable.Range(20, 66).Select(k => k / 100f).Where(a =>
                {
                    var d = Beside(road, a + .01f, 0) - Beside(road, a, 0);
                    return Mathf.Abs(Vector3.Dot(new Vector3(d.X, 0, d.Y).normalized, look)) < .25f;
                }).ToArray();
                // the middle of the longest unbroken stretch (a corner splits them)
                int runStart = 0, bestStart = 0, bestLength = 0;
                for (int i = 0; i < away.Length; i++)
                {
                    if (i > 0 && away[i] - away[i - 1] > .015f) runStart = i;
                    if (i - runStart + 1 > bestLength) { bestLength = i - runStart + 1; bestStart = runStart; }
                }
                float along = away.Length > 0 ? away[bestStart + bestLength / 2] : .45f;
                mockToCamera = -look;
                Debug.Log($"[TankShield] {option} spot {along:0.00} of the road ({away.Length} candidates)");
                MoveNear(sim, tank, Beside(road, along, 0));
                foreach (var bot in sim.Robots.Where(r => r != tank))
                    MoveNear(sim, bot, tank.Position + (bot.Spec.role == RobotRole.Melee ? new System.Numerics.Vector2(-5.5f, -3.5f) : new System.Numerics.Vector2(-5.5f, 3.5f)));
                yield return Seconds(.5);
                var views = Private<Dictionary<int, DefenseActorView>>(battle, "robotViews");
                mockView = views[tank.Id]; mockTank = tank; mockFxOn = false; mockFxShown = 0; mockState = null;
                Swap(mockView, option);
                Deselect(battle);
                mockUpstream = Upstream(battle.TutorialRoutePath().ToArray(), mockView.transform.position, 2.5f);
                var body = mockRobot.bounds;
                Relaxed(() => sim.ApplyProgram(tank.Id, "robot_" + tank.Id, new[] { new CodeBlock(BlockKind.While) { Body = { new CodeBlock(DefenseProgression.ActionBlock(tank.Spec.NativeAction), "0", new CodeBlock(BlockKind.NearestEnemy)) } } }));
                yield return Frame(mockRobot.bounds.center, .22f);
                yield return Seconds(.5);
                yield return Record($"{option}_idle", 4.4);
                yield return Shot($"{option}_idle");

                var others = sim.Robots.Where(r => r != tank).ToArray();
                battle.StartBattle(); foreach (var bot in others) bot.NextAction = sim.Time + 999; DevTest.Speed(2);
                yield return Until(() => Held(sim, tank) >= 3 || sim.Phase != BattlePhase.Running, 60);
                DevTest.Speed(1);
                Debug.Log($"[TankShield] {option} holds {Held(sim, tank)}");
                yield return Frame(mockRobot.bounds.center, .22f);
                yield return Record($"{option}_block", 4.4);
                yield return Shot($"{option}_block");
                mockFxOn = true; yield return Seconds(.6);
                yield return Record($"{option}_block_fx", 4.4);
                yield return Shot($"{option}_block_fx");
                mockFxOn = false;
                yield return Frame(mockRobot.bounds.center, .75f);
                yield return Record($"{option}_battle", 5);
                mockFxOn = true; yield return Seconds(.4);
                yield return Record($"{option}_battle_fx", 5);
                Debug.Log($"[TankShield] {option} done, holds {Held(sim, tank)}, phase {sim.Phase}");
                mockAnimator = null; mockFx = null; mockTank = null; mockView = null;
            }
            EditorApplication.update -= DriveMock;
            ShaderUtil.allowAsyncCompilation = async;
            DefenseSelectionCamera.InputLocked = false;
        }

        // The old model hidden (its renderers still give the view its bounds), the draft put in its place: same height, feet on
        // the same spot, facing the old model's way; the robot material and smooth outline tangents as CharacterOutlineImporter.
        static void Swap(DefenseActorView view, string option)
        {
            var old = view.GetComponentsInChildren<Animator>(true).First().transform;
            var oldRenderers = old.GetComponentsInChildren<Renderer>();
            var oldBox = Box(oldRenderers);
            var robotMaterial = oldRenderers.OfType<SkinnedMeshRenderer>().First().sharedMaterial;
            foreach (var r in oldRenderers) r.forceRenderingOff = true;
            var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Mock}/TankShield{option}.fbx"), old.parent);
            model.name = "Mockup " + option; mockModel = model.transform;
            model.transform.localPosition = old.localPosition; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            var all = model.GetComponentsInChildren<Renderer>();
            var robot = all.OfType<SkinnedMeshRenderer>().First(r => !r.name.StartsWith("FX"));
            var fx = model.GetComponentsInChildren<Transform>().First(t => t.name == "fx");
            var basePart = model.GetComponentsInChildren<Transform>().First(t => t.name == "base");
            mockFront = fx; mockBase = basePart;
            var ahead = fx.position - basePart.position; ahead.y = 0;
            var want = old.parent.forward; want.y = 0;
            model.transform.rotation = Quaternion.FromToRotation(ahead.normalized, want.normalized) * model.transform.rotation;
            var box = Box(new Renderer[] { robot });
            model.transform.localScale *= oldBox.size.y / box.size.y;
            var spine = old.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "spine");
            box = Box(new Renderer[] { robot });
            var shift = new Vector3((spine ? spine.position : oldBox.center).x - basePart.position.x, oldBox.min.y - box.min.y, (spine ? spine.position : oldBox.center).z - basePart.position.z);
            model.transform.position += shift;
            Debug.Log($"[TankShield] {option}: old box {oldBox.size}, new {Box(new Renderer[] { robot }).size}, scale {model.transform.localScale.x:0.###}");

            var mesh = Object.Instantiate(robot.sharedMesh);
            var vertices = mesh.vertices; var normals = mesh.normals; var smooth = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < vertices.Length; i++) smooth[vertices[i]] = (smooth.TryGetValue(vertices[i], out var s) ? s : Vector3.zero) + normals[i];
            mesh.tangents = vertices.Select((v, i) => { var n = smooth[v].normalized; if (n.sqrMagnitude < .01f) n = normals[i]; return new Vector4(n.x, n.y, n.z, 1); }).ToArray();
            robot.sharedMesh = mesh; robot.sharedMaterial = robotMaterial; mockRobot = robot;

            var look = Resources.Load<Material>("Effects/Robots/GuardShield");
            var glass = new Material(look) { name = "FrontShield glass" };
            glass.SetColor("_BaseColor", new Color(.55f, .88f, 1, .10f)); glass.SetColor("_FresnelColor", new Color(.6f, 2.0f, 3.0f));
            glass.SetFloat("_FresnelPower", 2.2f); glass.SetFloat("_Smoothness", .95f); glass.SetFloat("_IntersectionPower", 8);
            var lines = new Material(look) { name = "FrontShield lines" };
            lines.SetColor("_BaseColor", new Color(.55f, .92f, 1, .75f)); lines.SetColor("_FresnelColor", new Color(.9f, 2.6f, 3.6f));
            lines.SetFloat("_FresnelPower", .5f); lines.SetFloat("_Smoothness", .5f);
            mockFx = all.Where(r => r.name.StartsWith("FX")).ToArray();
            foreach (var r in mockFx)
            {
                r.sharedMaterial = r.name.Contains("Lines") ? lines : glass;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false;
            }
            mockFade ??= new MaterialPropertyBlock();
            mockAnimator = model.GetComponent<Animator>(); if (!mockAnimator) mockAnimator = model.AddComponent<Animator>();
            mockAnimator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{Mock}/TankShield{option}.controller");
            mockAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // The point `back` units up the road (toward where the enemies come from) from the road's point nearest `at`.
        static Vector3 Upstream(Vector3[] road, Vector3 at, float back)
        {
            int best = 1; float bestT = 0, bestD = float.MaxValue;
            for (int i = 1; i < road.Length; i++)
            {
                Vector3 a = road[i - 1], b = road[i]; a.y = b.y = at.y;
                float t = Mathf.Clamp01(Vector3.Dot(at - a, b - a) / Mathf.Max(1e-4f, (b - a).sqrMagnitude));
                float d = (a + (b - a) * t - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; bestT = t; }
            }
            for (int i = best; i >= 1; i--)
            {
                Vector3 a = road[i - 1], b = road[i]; a.y = b.y = at.y;
                var p = i == best ? a + (b - a) * bestT : b;
                if ((p - a).magnitude >= back) return p + (a - p).normalized * back;
                back -= (p - a).magnitude;
            }
            return road[0];
        }

        // No robot selected: its menu and range ring off (placing the tank selected it).
        static void Deselect(DefenseBattle battle)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            var type = battle.GetType();
            type.GetField("selected", any).SetValue(battle, 0);
            var ring = type.GetField("rangeRing", any)?.GetValue(battle);
            ring?.GetType().GetMethod("Hide", any, null, System.Type.EmptyTypes, null)?.Invoke(ring, null);
            type.GetMethod("RefreshHUD", any, null, System.Type.EmptyTypes, null)?.Invoke(battle, null);
        }

        static Bounds Box(Renderer[] renderers)
        {
            var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds); return b;
        }

        // Every editor frame: Block while it holds someone, Idle otherwise; the guard kept full (no knock-back in the
        // recording); the game's guard bubble hidden (being taken out of the game); the front effect faded in while blocking.
        static void DriveMock()
        {
            if (!mockAnimator || mockTank == null || !mockView) return;
            var sim = DevTest.Sim; if (sim == null) return;
            mockTank.Guard = mockTank.MaxGuard;
            bool blocking = sim.Phase == BattlePhase.Running && sim.Enemies.Any(e => e.Active && e.BlockedBy == mockTank.Id);
            string state = blocking ? "Block" : "Idle";
            if (state != mockState) { mockAnimator.CrossFadeInFixedTime(state, mockState == null ? 0 : .15f); mockState = state; }
            // Turned to the enemies it holds (or up the road), about its own spot.
            var held = sim.Enemies.Where(e => e.Active && e.BlockedBy == mockTank.Id && !e.Queued).ToArray();
            var robots = Private<Dictionary<int, DefenseActorView>>(DevTest.Battle, "enemyViews");
            var aim = mockUpstream;
            if (held.Length > 0 && robots != null)
            {
                var spots = held.Where(e => robots.ContainsKey(e.Id) && robots[e.Id]).Select(e => robots[e.Id].transform.position).ToArray();
                if (spots.Length > 0) aim = spots.Aggregate(Vector3.zero, (a, b) => a + b) / spots.Length;
            }
            var have = mockFront.position - mockBase.position; have.y = 0;
            var want = aim - mockBase.position; want.y = 0;
            // a three-quarter view: turned partly toward the camera, so the shield's face shows
            if (want.sqrMagnitude > 1e-4f) want = Vector3.RotateTowards(want.normalized, mockToCamera, 35 * Mathf.Deg2Rad, 0);
            if (have.sqrMagnitude > 1e-4f && want.sqrMagnitude > 1e-4f)
            {
                float turn = Vector3.SignedAngle(have, want, Vector3.up);
                mockModel.RotateAround(mockBase.position, Vector3.up, Mathf.Clamp(turn, -360 * Time.unscaledDeltaTime, 360 * Time.unscaledDeltaTime));
            }
            var bubble = mockView.transform.Find("Guard shield");
            if (bubble) foreach (var r in bubble.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
            mockFxShown = Mathf.MoveTowards(mockFxShown, blocking && mockFxOn ? 1 : 0, Time.unscaledDeltaTime / .25f);
            foreach (var r in mockFx)
            {
                r.enabled = mockFxShown > 0;
                mockFade.SetFloat("_Fade", mockFxShown); r.SetPropertyBlock(mockFade);
            }
        }
    }
}

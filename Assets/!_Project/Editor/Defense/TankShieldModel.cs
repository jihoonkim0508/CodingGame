using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // The tank's model A (시안/2026-12-03/탱커 방패 막기 A-2, 2026-12-03): TankShieldA.fbx (Art~/TankShield/tank_shield.py) with its
    // Idle/Block/Fall/Rise clips, a controller the view drives by state name (DefenseActorView.ShowTank), the lens
    // (FX_Glass) in its own material, put in Tank.prefab in place of TankRobot: same height, feet on the same spot.
    // Rerun after re-exporting the FBX: Tools/Develop/Tank Shield Model, or batchmode
    //   -executeMethod CodingGame.Defense.Editor.TankShieldModel.Build
    public static class TankShieldModel
    {
        const string Dir = "Assets/!_Project/Resources/Models/CharacterAnimation/";
        const string Fbx = Dir + "FBX/TankShieldA.fbx", ControllerPath = Dir + "Controllers/TankShieldA.controller",
            PrefabPath = Dir + "Prefabs/TankShieldA.prefab", LensPath = Dir + "Materials/TankLens.mat",
            OldPrefab = Dir + "Prefabs/TankRobot.prefab", RobotMaterial = Dir + "Materials/TankRobot.mat",
            Tank = "Assets/!_Project/Defense/Prefabs/Tank.prefab";
        static readonly string[] Loops = { "Idle", "Block" }, States = { "Idle", "Block", "Fall", "Rise" };

        [MenuItem("Tools/Develop/Tank Shield Model")]
        public static void Build()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = States.First(s => c.name.EndsWith(s));
                c.loopTime = Loops.Contains(c.name);
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            var motions = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();

            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            var states = States.ToDictionary(n => n, n => { var s = machine.AddState(n); s.motion = motions.First(c => c.name == n); return s; });
            machine.defaultState = states["Idle"];
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger); // block() still sets it (AimAt); unused here
            var up = states["Rise"].AddTransition(states["Idle"]); // back to Idle once it stands
            up.hasExitTime = true; up.exitTime = 1; up.hasFixedDuration = true; up.duration = .1f;

            // Plain smooth glass (GuardShield's EnergyShield): a faint tint, the fresnel glow toward its curve, no contact band,
            // faded out to its rim.
            var guard = Resources.Load<Material>("Effects/Robots/GuardShield");
            var lens = AssetDatabase.LoadAssetAtPath<Material>(LensPath);
            if (!lens) AssetDatabase.CreateAsset(lens = new Material(guard) { name = "TankLens" }, LensPath);
            lens.CopyPropertiesFromMaterial(guard);
            lens.SetColor("_BaseColor", new Color(.55f, .88f, 1, .16f)); lens.SetColor("_FresnelColor", new Color(.45f, 1.5f, 2.2f));
            lens.SetFloat("_FresnelPower", 3); lens.SetFloat("_Smoothness", .95f); lens.SetFloat("_IntersectionPower", 100);
            lens.SetFloat("_RimFade", .3f); lens.SetFloat("_Fade", 1);
            lens.renderQueue = 2999; // before the enemies' health bars (Transparent), so the lens does not cover them (2026-12-05)
            EditorUtility.SetDirty(lens);

            var model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
            model.name = "TankShieldA";
            var robot = model.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => !r.name.StartsWith("FX"));
            robot.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(RobotMaterial);
            foreach (var r in model.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("FX")))
            {
                r.sharedMaterial = lens; r.enabled = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            var animator = model.GetComponent<Animator>(); if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(model, PrefabPath);

            // The size and feet of the old model: both baked in their rest pose at the origin.
            var old = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(OldPrefab));
            var (oldLow, oldHigh) = Span(old.GetComponentsInChildren<SkinnedMeshRenderer>().First());
            var (newLow, newHigh) = Span(robot);
            var oldFoot = old.GetComponentsInChildren<Transform>().First(t => t.name == "spine").position;
            var newFoot = model.GetComponentsInChildren<Transform>().First(t => t.name == "base").position;
            float k = (oldHigh - oldLow) / (newHigh - newLow);
            var shift = new Vector3(oldFoot.x - newFoot.x * k, oldLow - newLow * k, oldFoot.z - newFoot.z * k);
            Object.DestroyImmediate(old); Object.DestroyImmediate(model);

            var root = PrefabUtility.LoadPrefabContents(Tank);
            var view = root.GetComponentInChildren<DefenseActorView>(true);
            if (!view) throw new System.InvalidOperationException(Tank + ": no DefenseActorView (scripts not imported?)");
            var was = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Model");
            var placed = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), was.parent);
            placed.name = "Model";
            placed.transform.SetSiblingIndex(was.GetSiblingIndex());
            placed.transform.localRotation = was.localRotation;
            placed.transform.localScale = was.localScale * k;
            placed.transform.localPosition = was.localPosition + Vector3.Scale(was.localScale, shift);
            Object.DestroyImmediate(was.gameObject);
            var so = new SerializedObject(view);
            so.FindProperty("body").objectReferenceValue = placed.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => !r.name.StartsWith("FX"));
            so.FindProperty("lens").objectReferenceValue = placed.GetComponentsInChildren<Renderer>(true).First(r => r.name.StartsWith("FX_Glass"));
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, Tank);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[TankShieldModel] clips {string.Join(", ", motions.Select(c => $"{c.name} {c.length:0.00}s{(c.isLooping ? " loop" : "")}"))}; " +
                $"old height {oldHigh - oldLow:0.###}, new {newHigh - newLow:0.###}, scale x{k:0.####}, shift {shift}");
        }

        // The lowest and highest point of a skinned mesh in the world, as posed now.
        static (float, float) Span(SkinnedMeshRenderer r)
        {
            var mesh = new Mesh(); r.BakeMesh(mesh);
            var ys = mesh.vertices.Select(v => r.transform.TransformPoint(v).y).ToArray();
            Object.DestroyImmediate(mesh);
            return (ys.Min(), ys.Max());
        }
    }
}

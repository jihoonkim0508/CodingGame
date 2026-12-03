using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The Reflector (반사병, 3-3 on) as the approved 육각 거북봇 (시안/2026-12-03/반사병 육각 거북봇 완성본). Its 원본/export_game.py writes
    // Models/Monsters/MonsterReflectTurtle.fbx (the turtle and its spiked shield on one armature, the takes Walk, Curl, Curled,
    // Uncurl) and .json; Apply() imports it, paints the turtle as the monsters are (MonsterModels' palette on Monster.mat), gives
    // the shield the draft's see-through tan (MonsterRim), puts it on Reflector.prefab at the draft's size beside the robots and
    // photographs its next-wave card again (needs a GPU: batchmode without -nographics):
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ReflectorTurtleModel.Apply -quit
    // Its controller (DefenseActorView sets Walking, WalkSpeed and Reflecting): Walk at WalkSpeed, Idle while it may not walk;
    // Reflecting curls it up (Curl, then Curled held), its end uncurls it (Uncurl, then Walk). The Shield bone grows the shield
    // from nothing in Curl and takes it back in Uncurl.
    public static class ReflectorTurtleModel
    {
        const string Folder = "Assets/!_Project/Resources/Models/Monsters/", Model = "MonsterReflectTurtle",
            Prefab = "Assets/!_Project/Defense/Prefabs/Reflector.prefab";
        // The draft's design unit in the world (rig_turtle.py: the melee robot stands 1.55 of them and 1.27 world units).
        const float Design = 1.27f / 1.55f;
        [Serializable] sealed class Info { public float height = 1, speed, cycle; }

        public static void Apply()
        {
            Fit();
            AssetDatabase.SaveAssets();
            RobotIcons.EnemyIcon(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/!_Project/Defense/Data/Reflector.asset"));
            AssetDatabase.SaveAssets();
        }

        static AnimatorController Import()
        {
            string path = Folder + Model + ".fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.bakeAxisConversion = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.Off; // reduced keys would let planted feet creep
            var takes = importer.defaultClipAnimations;
            foreach (var c in takes) { c.name = c.takeName.Split('|').Last(); c.loopTime = c.name == "Walk" || c.name == "Curled"; }
            importer.clipAnimations = takes;
            importer.SaveAndReimport();
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);

            string controllerPath = Folder + Model + ".controller";
            AssetDatabase.DeleteAsset(controllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Walking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("WalkSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Reflecting", AnimatorControllerParameterType.Bool);
            var parameters = controller.parameters;
            parameters[0].defaultBool = true; parameters[1].defaultFloat = 1;
            controller.parameters = parameters;
            var machine = controller.layers[0].stateMachine;
            var walk = machine.AddState("Walk"); walk.motion = clip["Walk"]; walk.speedParameter = "WalkSpeed"; walk.speedParameterActive = true;
            var idle = machine.AddState("Idle"); idle.motion = clip["Curl"]; idle.speed = 0; // the curl's first frame: standing, feet at rest
            var curl = machine.AddState("Curl"); curl.motion = clip["Curl"];
            var curled = machine.AddState("Curled"); curled.motion = clip["Curled"];
            var uncurl = machine.AddState("Uncurl"); uncurl.motion = clip["Uncurl"];
            machine.defaultState = walk;
            // The curl first: it stops walking the moment it starts reflecting, and should curl, not stand.
            Go(walk, curl, .1f, (AnimatorConditionMode.If, "Reflecting"));
            Go(idle, curl, .1f, (AnimatorConditionMode.If, "Reflecting"));
            Go(walk, idle, .12f, (AnimatorConditionMode.IfNot, "Walking"), (AnimatorConditionMode.IfNot, "Reflecting"));
            Go(idle, walk, .12f, (AnimatorConditionMode.If, "Walking"));
            Go(curl, curled, 0);
            Go(curl, uncurl, 0, (AnimatorConditionMode.IfNot, "Reflecting"));
            Go(curled, uncurl, 0, (AnimatorConditionMode.IfNot, "Reflecting"));
            Go(uncurl, walk, 0);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // No condition: at the clip's end.
        static void Go(AnimatorState from, AnimatorState to, float fade, params (AnimatorConditionMode mode, string parameter)[] when)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = when.Length == 0; t.exitTime = 1; t.hasFixedDuration = true; t.duration = fade;
            foreach (var (mode, parameter) in when) t.AddCondition(mode, 0, parameter);
        }

        // The draft's shield (hp_turtle.py shield_mat): its colour, see-through in the middle (core) and denser at the rim (edge).
        static Material Shield(string name, Color32 rgb, float core, float edge)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(Shader.Find("CodingGame/MonsterRim")); AssetDatabase.CreateAsset(material, path); }
            Color c = rgb;
            material.SetColor("_BaseColor", new Color(c.r, c.g, c.b, core)); material.SetColor("_RimColor", new Color(c.r, c.g, c.b, edge - core));
            material.SetFloat("_RimPower", 1.2f); material.SetFloat("_LineStrength", 0);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Fit()
        {
            var controller = Import();
            var info = JsonUtility.FromJson<Info>(File.ReadAllText(Folder + Model + ".json"));
            var material = MonsterModels.Material(Model);
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                foreach (var old in root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Model")).ToArray()) Object.DestroyImmediate(old.gameObject);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Model + ".fbx");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
                instance.name = "Model";
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var body = skins.First(r => r.name == "ReflectorTurtle");
                body.sharedMaterial = material; body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                var shield = skins.First(r => r.name == "ReflectShield");
                shield.sharedMaterials = new[] { Shield(Model + "_Shield", new Color32(255, 196, 120, 255), .16f, .8f), Shield(Model + "_ShieldSpike", new Color32(240, 160, 70, 255), .7f, .95f) };
                shield.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shield.receiveShadows = false;
                shield.enabled = false; // DefenseActorView switches it on in battle
                var animator = instance.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                // Front (its head) down +Z, the draft's ground on the enemy's, as tall beside the robots as in the draft.
                var model = instance.transform;
                model.localPosition = Vector3.zero; model.localRotation = source.transform.localRotation; model.localScale = source.transform.localScale;
                var head = instance.GetComponentsInChildren<Transform>().First(t => t.name == "Head");
                if (root.transform.InverseTransformPoint(head.position).z < 0) model.localRotation = Quaternion.Euler(0, 180, 0) * model.localRotation;
                float tall = info.height * Design / root.transform.lossyScale.y;
                model.localScale *= tall / MonsterModels.LocalBounds(root.transform, body).max.y;
                root.transform.Find("Health").localPosition = Vector3.up * (tall + .1f); // the view lifts it HealthLift more

                var view = new SerializedObject(root.GetComponent<DefenseActorView>());
                view.FindProperty("body").objectReferenceValue = body;
                view.FindProperty("pulsePart").objectReferenceValue = null; // the old model's crystal
                view.FindProperty("walkSpeed").floatValue = info.speed * Design / root.transform.lossyScale.z;
                view.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
                Debug.Log($"[ReflectorTurtleModel] {tall * root.transform.lossyScale.y:0.00} world units tall, {body.sharedMesh.triangles.Length / 3} + " +
                          $"{shield.sharedMesh.triangles.Length / 3} triangles, walk {info.cycle:0.00} s at {info.speed * Design:0.00} world units/s");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

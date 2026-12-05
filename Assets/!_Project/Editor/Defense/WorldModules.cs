using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CodingGame.Defense.Editor
{
    // The battle's world modules (MVC, 2026-11-29): what Defense.unity shows besides its UI, each a prefab in Defense/Modules
    // that Defense.unity holds an instance of, edited in prefab mode or in the edit scene Scenes/Edit/Maps.unity.
    //   BattleCamera: the battle camera (Main Camera, with its lens offset), the full-screen BackgroundCamera behind it and the
    //     player's camera control (DefenseSelectionCamera, which sat on the DefenseBattle object).
    //   Core: the base the enemies walk to (Base: DefenseCoreGlitch and its hidden shapes, moved onto the map's base cell at
    //     setup) and its world health bar (CoreHealth). What the player sees of the core is the map's CodeBase.
    //   Maps/WorkshopMap: Stage 2's map, a variant of the painter's Resources/ArtPrefabs/Stage01 Workshop holding what the
    //     battle set on it (its route and base, no shadows). Maps/Stage1Map: Stage 1's map (StageOneMap builds it). Maps/Stage3Map:
    //     Stage 3's, the workshop's cells as a factory (StageThreeMap). Maps/Stage4Map: Stage 4's (StageFourMap).
    // Prefabs, not an additive scene: the painter already saves and reloads maps as prefabs, and DefenseBattle keeps its direct
    // references (workshopMap, stageOneMap, core, battleCamera, selectionCamera) with nothing to find at run time.
    // Rerunnable (after a merge took another branch's Defense.unity): a prefab already there is kept; each module's old objects,
    // or an earlier instance, give way to a new instance in their place, and references into them and out of them follow.
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.WorldModules.PlaceAll -quit
    public static class WorldModules
    {
        const string DefenseScene = "Assets/!_Project/Scenes/Defense.unity";
        public const string Folder = "Assets/!_Project/Defense/Modules", CameraPrefab = Folder + "/BattleCamera.prefab", CorePrefab = Folder + "/Core.prefab",
            WorkshopPrefab = Folder + "/Maps/WorkshopMap.prefab", StageOnePrefab = Folder + "/Maps/Stage1Map.prefab", StageThreePrefab = Folder + "/Maps/Stage3Map.prefab", StageFourPrefab = Folder + "/Maps/Stage4Map.prefab";
        public const string MapsScene = UIScreenModules.EditFolder + "/Maps.unity";

        public static void PlaceAll()
        {
            var scene = DevTest.OpenSceneAlone(DefenseScene);
            var battle = All<DefenseBattle>(scene).Single();
            PlaceCamera(scene, battle);
            PlaceCore(scene, battle);
            Swap(scene, Field<ModularMapRoot>(battle, "workshopMap").transform, WorkshopPrefab);
            Swap(scene, Field<ModularMapRoot>(battle, "stageOneMap").transform, StageOnePrefab);
            if (Field<ModularMapRoot>(battle, "stageThreeMap")) Swap(scene, Field<ModularMapRoot>(battle, "stageThreeMap").transform, StageThreePrefab);
            if (Field<ModularMapRoot>(battle, "stageFourMap")) Swap(scene, Field<ModularMapRoot>(battle, "stageFourMap").transform, StageFourPrefab);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            UIScreenModules.BuildEditScenes(); // Robots and Enemies copy Defense.unity's camera
            BuildMapsScene();
            Debug.Log("[WorldModules] Defense.unity's world modules placed, edit scenes built");
        }

        // The old layout (Main Camera and BackgroundCamera at the scene's root, the camera control on the battle) gathered under
        // the rig's root first.
        static void PlaceCamera(Scene scene, DefenseBattle battle)
        {
            var camera = Field<Camera>(battle, "battleCamera").transform;
            var rig = camera.parent;
            if (!rig || !Instance(rig.gameObject, CameraPrefab))
            {
                rig = new GameObject("BattleCamera").transform;
                rig.SetSiblingIndex(camera.GetSiblingIndex());
                camera.SetParent(rig, true);
                var background = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "BackgroundCamera");
                if (background) background.transform.SetParent(rig, true);
                var old = battle.GetComponent<DefenseSelectionCamera>();
                Check(old, "no DefenseSelectionCamera on the battle");
                var control = rig.gameObject.AddComponent<DefenseSelectionCamera>();
                EditorUtility.CopySerialized(old, control);
                foreach (var component in All<Component>(scene))
                    EachReference(component, p => { if (p.objectReferenceValue == old) p.objectReferenceValue = control; });
                Object.DestroyImmediate(old);
            }
            Swap(scene, rig, CameraPrefab);
        }
        // The core and its bar (a root object) under one root, where the core was. The bar stays out of the core's own children:
        // the core's glitch takes every renderer under it.
        static void PlaceCore(Scene scene, DefenseBattle battle)
        {
            var core = Field<Transform>(battle, "core");
            var module = core.parent;
            if (!module || !Instance(module.gameObject, CorePrefab))
            {
                module = new GameObject("Core").transform;
                module.SetParent(core.parent, false); module.SetSiblingIndex(core.GetSiblingIndex());
                core.SetParent(module, true); core.name = "Base";
                All<DefenseCoreHealthBar>(scene).Single().transform.SetParent(module, true);
            }
            Swap(scene, module, CorePrefab);
        }

        // The module's prefab (saved from `old` when there is none yet, or when `resave`) instanced in old's place: same parent,
        // sibling index, pose, name and active state. The prefab holds the module alone, active and at its own origin at scale 1
        // (so it shows when opened, and the map painter can edit a map module as it is); where it stands is the scene's.
        // References from the rest of the scene into old's objects move to their counterparts (same path) in the instance;
        // references out of old's objects to the scene are set on the counterparts. Then old goes.
        public static GameObject Swap(Scene scene, Transform old, string path, bool resave = false)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset || resave)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var (position, rotation, scale, on) = (old.localPosition, old.localRotation, old.localScale, old.gameObject.activeSelf);
                old.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity); old.localScale = Vector3.one; old.gameObject.SetActive(true);
                asset = PrefabUtility.SaveAsPrefabAsset(old.gameObject, path, out bool saved);
                old.SetLocalPositionAndRotation(position, rotation); old.localScale = scale; old.gameObject.SetActive(on);
                Check(saved, path + " not saved");
            }
            var module = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            module.transform.SetParent(old.parent, false);
            module.transform.SetSiblingIndex(old.GetSiblingIndex());
            module.transform.SetLocalPositionAndRotation(old.localPosition, old.localRotation); module.transform.localScale = old.localScale;
            module.name = old.name; module.SetActive(old.gameObject.activeSelf);
            var to = module.transform;
            foreach (var component in old.GetComponentsInChildren<Component>(true))
                EachReference(component, p =>
                {
                    var target = TransformOf(p.objectReferenceValue);
                    if (!target || target.IsChildOf(old) || EditorUtility.IsPersistent(p.objectReferenceValue) || !(Counterpart(component, old, to) is Component mine)) return;
                    var there = new SerializedObject(mine); var q = there.FindProperty(p.propertyPath);
                    if (q != null && q.objectReferenceValue != p.objectReferenceValue) { q.objectReferenceValue = p.objectReferenceValue; there.ApplyModifiedPropertiesWithoutUndo(); }
                });
            foreach (var component in All<Component>(scene).Where(c => !c.transform.IsChildOf(old) && !c.transform.IsChildOf(to)))
                EachReference(component, p => { var target = TransformOf(p.objectReferenceValue); if (target && target.IsChildOf(old)) p.objectReferenceValue = Counterpart(p.objectReferenceValue, old, to); });
            Object.DestroyImmediate(old.gameObject);
            Debug.Log($"[WorldModules] {module.name}: instance of {path}");
            return module;
        }
        // The object at the same path under `to` as `o` under `from` (a component by type and index on it).
        static Object Counterpart(Object o, Transform from, Transform to)
        {
            var t = TransformOf(o);
            var there = t == from ? to : to.Find(AnimationUtility.CalculateTransformPath(t, from));
            if (!there) return null;
            if (o is GameObject) return there.gameObject;
            var mine = t.GetComponents(o.GetType()); var theirs = there.GetComponents(o.GetType());
            int i = Array.IndexOf(mine, o);
            return i >= 0 && i < theirs.Length ? theirs[i] : null;
        }
        static Transform TransformOf(Object o) => o is GameObject g ? g.transform : o is Component c ? c.transform : null;
        static void EachReference(Component component, Action<SerializedProperty> visit)
        {
            if (!component || component is Transform) return;
            var so = new SerializedObject(component); var p = so.GetIterator();
            while (p.Next(true))
                if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue && p.propertyPath != "m_Script" && p.propertyPath != "m_GameObject") visit(p);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static bool Instance(GameObject go, string path) => PrefabUtility.IsOutermostPrefabInstanceRoot(go) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == path;
        static T Field<T>(Object o, string name) where T : Object => (T)new SerializedObject(o).FindProperty(name).objectReferenceValue;
        static T[] All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
        static void Check(bool ok, string what) { if (!ok) throw new InvalidOperationException("[WorldModules] " + what); }

        // ---- the edit scene ----
        // Scenes/Edit/Maps.unity (not in Build Settings): Defense.unity's light and lighting settings with the battle's look
        // (BattleLook, as Robots and Enemies have it) and a top-level box per module, each module where Defense.unity has it:
        // BattleCamera (at the workshop's view), Map (the workshop), Stage1Map (box off: the battle shows it instead of the
        // workshop at Stage 1) and Core. The core alone shows nothing (its shapes are hidden, its bar is drawn in battle), so it
        // sits on its map here.
        public static void BuildMapsScene()
        {
            var defense = DevTest.OpenSceneAlone(DefenseScene);
            Check(EditorSceneManager.SaveScene(defense, MapsScene, true), MapsScene + " not saved");
            var scene = DevTest.OpenSceneAlone(MapsScene);
            var modules = new[] { ("BattleCamera", CameraPrefab), ("Map", WorkshopPrefab), ("Stage1Map", StageOnePrefab), ("Stage3Map", StageThreePrefab), ("Stage4Map", StageFourPrefab), ("Core", CorePrefab) };
            var placed = modules.Select(m => All<Transform>(scene).Single(t => Instance(t.gameObject, m.Item2))).ToArray();
            var boxes = new List<GameObject>();
            for (int i = 0; i < modules.Length; i++)
            {
                var box = new GameObject(modules[i].Item1).transform;
                var module = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modules[i].Item2), box)).transform;
                module.SetPositionAndRotation(placed[i].position, placed[i].rotation); module.localScale = placed[i].lossyScale;
                box.gameObject.SetActive(placed[i].gameObject.activeSelf);
                boxes.Add(box.gameObject);
            }
            foreach (var root in scene.GetRootGameObjects().Where(g => g.name != "Directional Light" && !boxes.Contains(g))) Object.DestroyImmediate(root);
            foreach (var script in All<MonoBehaviour>(scene).Where(b => b.name == "Directional Light" && !(b is UniversalAdditionalLightData)).ToArray()) Object.DestroyImmediate(script);
            var volume = new GameObject("Battle look", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetSiblingIndex(1);
            volume.isGlobal = true; volume.priority = 10; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(UIScreenModules.LookProfile);
            Check(volume.sharedProfile, "no " + UIScreenModules.LookProfile);
            All<Camera>(scene).First(c => c.CompareTag("MainCamera")).GetUniversalAdditionalCameraData().renderPostProcessing = true; // as the battle sets it (DefenseBattleFx)
            Check(EditorBuildSettings.scenes.All(s => s.path != MapsScene), MapsScene + " is in Build Settings");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[WorldModules] {MapsScene}: " + string.Join(", ", scene.GetRootGameObjects().Select(g => g.name)));
        }

        // Edit-mode pictures of the edit scenes as the Game view and the Scene view show them (batchmode without -nographics):
        //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.WorldModules.ShootEditScenes
        // TestResults/Editor/edit-mode/<scene>_game.png and <scene>_sceneview.png. Each scene gets a few editor frames before its
        // picture: a render in the same editor tick as the scene's opening drew the robots and monsters black (their albedo
        // textures were not on the GPU yet; the untextured robot and a second render were right).
        public static void ShootEditScenes()
        {
            const string into = "TestResults/Editor/edit-mode";
            DevTest.SaveSceneEdits("the edit scenes"); // each is opened alone below
            Directory.CreateDirectory(into);
            var scenes = new Queue<string>(new[] { UIScreenModules.RobotsScene, UIScreenModules.EnemiesScene, MapsScene });
            var view = EditorWindow.GetWindow<SceneView>(); view.position = new Rect(0, 0, 1920, 1080);
            Camera camera = null; int frames = 0; string name = null; bool failed = false;
            EditorApplication.update += Step;
            void Step()
            {
                try { Next(); }
                catch (Exception error) { Debug.LogException(error); failed = true; camera = null; } // that scene has no pictures
            }
            void Next()
            {
                if (!camera)
                {
                    if (scenes.Count == 0) { EditorApplication.update -= Step; if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0); return; }
                    var path = scenes.Dequeue(); name = Path.GetFileNameWithoutExtension(path);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    camera = All<Camera>(scene).First(c => c.CompareTag("MainCamera"));
                    view.AlignViewToObject(camera.transform); view.Repaint();
                    frames = 0;
                    return;
                }
                if (++frames < 10) return;
                Render(camera, $"{into}/{name}_game.png");
                Render(view.camera, $"{into}/{name}_sceneview.png");
                camera = null;
            }
        }
        static void Render(Camera camera, string file)
        {
            File.WriteAllBytes(file, EditorCapture.Render(camera, 1920, 1080));
            Debug.Log("[WorldModules] " + file);
        }

        // ---- a test's edit to each module's prefab (ScreenTour.RunWorldModulesEdited) ----
        // As a person would make them in the prefab: the camera's field of view, the core's hidden shapes shown and enlarged, each
        // map's floor colour. Returns how to undo them: the prefab files written back as they were.
        public static Action Edits()
        {
            var edited = new[] { CameraPrefab, CorePrefab, WorkshopPrefab, StageOnePrefab };
            Check(edited.All(File.Exists), "the world modules are not built");
            var before = edited.Select(File.ReadAllText).ToArray();
            Edit(CameraPrefab, root => { var camera = root.GetComponentInChildren<Camera>(); camera.fieldOfView -= 4; Debug.Log($"[WorldModules] BattleCamera: fov {camera.fieldOfView}"); });
            Edit(CorePrefab, root =>
            {
                var core = root.transform.Find("Base"); core.localScale *= 2;
                foreach (var shape in core.GetComponentsInChildren<MeshRenderer>(true)) shape.enabled = true;
                Debug.Log("[WorldModules] Core: its shapes shown, twice the size");
            });
            Edit(WorkshopPrefab, root => { root.GetComponent<ModularMapRoot>().upperColor = new Color(.55f, .85f, .6f); Debug.Log("[WorldModules] WorkshopMap: floor green"); });
            Edit(StageOnePrefab, root => { root.GetComponent<ModularMapRoot>().upperColor = new Color(.6f, .75f, 1); Debug.Log("[WorldModules] Stage1Map: floor blue"); });
            return () =>
            {
                for (int i = 0; i < edited.Length; i++) File.WriteAllText(edited[i], before[i]);
                foreach (var path in edited) AssetDatabase.ImportAsset(path);
                Debug.Log("[WorldModules] prefabs put back");
            };
        }
        static void Edit(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}

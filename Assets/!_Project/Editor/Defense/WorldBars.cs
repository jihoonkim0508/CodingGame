using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CodingGame.Defense.Editor
{
    // 2026-11-28: the core health bar and the robots' status tags leave the HUD for the world (DefenseCoreHealthBar,
    // DefenseWorldBar). In the Defense scene the HUD's CoreHealth frame goes and a world CoreHealth with the bar's textures
    // takes its place, the tutorial's Battle.CoreHealth becomes a target the bar registers while a lesson runs, and the HUD's
    // baked status tags go. Rerunnable. Batchmode:
    //   -executeMethod CodingGame.Defense.Editor.WorldBars.Apply -quit
    public static class WorldBars
    {
        const string Scene = "Assets/!_Project/Scenes/Defense.unity", Skins = "Assets/!_Project/Resources/LearningSkins/";

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var hudParts = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<RectTransform>(true))
                .Where(t => t.name == "CoreHealth" || t.name == "Status tag").ToList();
            foreach (var old in hudParts) if (old) Object.DestroyImmediate(old.gameObject);
            var bar = Object.FindFirstObjectByType<DefenseCoreHealthBar>(FindObjectsInactive.Include);
            if (!bar) { bar = new GameObject("CoreHealth").AddComponent<DefenseCoreHealthBar>(); SceneManager.MoveGameObjectToScene(bar.gameObject, scene); }
            var so = new SerializedObject(bar);
            so.FindProperty("battle").objectReferenceValue = Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include);
            so.FindProperty("frameTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Skins + "CoreHealthSegmentFrame.png");
            so.FindProperty("fillTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Skins + "CoreHealthContinuousFill.png");
            so.ApplyModifiedPropertiesWithoutUndo();
            var bridge = new SerializedObject(Object.FindFirstObjectByType<TutorialInputBridge>(FindObjectsInactive.Include));
            var targets = bridge.FindProperty("targets");
            for (int i = 0; i < targets.arraySize; i++)
            {
                var target = targets.GetArrayElementAtIndex(i);
                if (target.FindPropertyRelative("key").stringValue != TutorialKeys.CoreHealth) continue;
                target.FindPropertyRelative("uiTarget").objectReferenceValue = null;
                target.FindPropertyRelative("allowRuntimeTarget").boolValue = true;
            }
            bridge.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[WorldBars] removed {hudParts.Count} HUD parts; scene saved {EditorSceneManager.SaveScene(scene)}");
        }
    }
}

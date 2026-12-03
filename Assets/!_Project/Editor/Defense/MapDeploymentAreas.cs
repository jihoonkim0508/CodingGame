using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Each map prefab's own DeploymentArea: a trigger box over its floor and road cells, where its tile models lie (the user,
    // 2026-12-03: 'collider랑 맵모델링을 똑같이 배치하면되잖아'). DefenseBattle takes the active map's box as the placement
    // area, the camera's pan area and the orbit's centre; the scene's one shared box (the workshop's) goes. Re-run after
    // painting a map's cells:
    //   Unity.exe -batchmode -quit -projectPath . -executeMethod CodingGame.Defense.Editor.MapDeploymentAreas.Fit -logFile fit.log
    public static class MapDeploymentAreas
    {
        [MenuItem("Tools/Develop/Fit Map Deployment Areas")]
        public static void Fit()
        {
            foreach (var name in new[] { "Stage1Map", "WorkshopMap", "Stage4Map" })
            {
                string path = "Assets/!_Project/Defense/Modules/Maps/" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var map = root.GetComponentInChildren<ModularMapRoot>(true);
                    var cells = map.floorCells.Concat(map.roadCells).ToArray();
                    float s = map.cellSize, x0 = (cells.Min(c => c.x) - .5f) * s, x1 = (cells.Max(c => c.x) + .5f) * s,
                        z0 = (cells.Min(c => c.z) - .5f) * s, z1 = (cells.Max(c => c.z) + .5f) * s;
                    var area = map.transform.Find("DeploymentArea");
                    if (!area) { area = new GameObject("DeploymentArea").transform; area.SetParent(map.transform, false); }
                    area.localPosition = Vector3.zero; area.localRotation = Quaternion.identity; area.localScale = Vector3.one;
                    var box = area.GetComponent<BoxCollider>();
                    if (!box) box = area.gameObject.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.center = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
                    box.size = new Vector3(x1 - x0, .1f, z1 - z0);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[MapArea] {name}: local centre ({box.center.x:0.00}, {box.center.z:0.00}), size ({box.size.x:0.0}, {box.size.z:0.0})");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            // The scene: the shared box goes, and the lessons' Battle.DeploymentArea target is the battle's runtime one.
            var scene = EditorSceneManager.OpenScene("Assets/!_Project/Scenes/Defense.unity");
            foreach (var box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .Where(b => b.name == "DeploymentArea" && !b.GetComponentInParent<ModularMapRoot>(true)).ToArray())
            { Debug.Log("[MapArea] removed the scene's shared " + box.name); Object.DestroyImmediate(box.gameObject); }
            foreach (var bridge in Object.FindObjectsByType<TutorialInputBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(bridge);
                var targets = so.FindProperty("targets");
                for (int i = 0; i < targets.arraySize; i++)
                {
                    var t = targets.GetArrayElementAtIndex(i);
                    if (t.FindPropertyRelative("key").stringValue != TutorialKeys.Deployment) continue;
                    t.FindPropertyRelative("worldTarget").objectReferenceValue = null;
                    t.FindPropertyRelative("allowRuntimeTarget").boolValue = true;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}

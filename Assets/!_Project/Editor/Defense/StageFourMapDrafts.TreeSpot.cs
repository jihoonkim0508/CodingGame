using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 시안: five replacements for the shipped Stage 4 map's switch tree (front-left notch). Opens Defense.unity, turns on Stage4Map,
    // hides the switch tree's model and puts each option (Art~/ServerRoom/tree_spot_options.py's FBX in TreeSpotDrafts/, or two
    // ServerRack_Low) in its holder, on the server materials, and photographs it from the battle camera's home pose (Stage4View):
    // the whole map and a closer shot of the notch at the same angle, into 시안/2026-12-03/4스테이지 트리 소품 대체/. Nothing saved.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.StageFourMapDrafts.RenderTreeSpotBatch -logFile -
    public static partial class StageFourMapDrafts
    {
        const string TreeSpotFolder = "시안/2026-12-03/4스테이지 트리 소품 대체", TreeSpotModels = "Assets/!_Project/Editor/Defense/TreeSpotDrafts";
        const string ServerModels = "Assets/!_Project/Resources/Models/Stage04_Server";
        // name, then the models with their spot in draft units (x right, z away from the camera, from the switch tree's spot): moved
        // right and forward into the notch (its cells reach x -1.5..2.5, z -1.28..-.28 from that spot)
        static readonly (string name, (string path, float x, float z)[] parts)[] TreeSpotOptions =
        {
            ("냉각기", new[] { ($"{TreeSpotModels}/TreeSpot_Cooler.fbx", .45f, -.35f) }),
            ("세운 스위치 트리", new[] { ($"{TreeSpotModels}/TreeSpot_SwitchStand.fbx", .45f, -.15f) }),
            ("작업 카트", new[] { ($"{TreeSpotModels}/TreeSpot_Cart.fbx", .45f, -.3f) }),
            ("UPS 배터리와 케이블 드럼", new[] { ($"{TreeSpotModels}/TreeSpot_UPS.fbx", .45f, -.35f) }),
            ("낮은 랙 두 대", new[] { ($"{ServerModels}/ServerRack_Low.fbx", .03f, -.8f), ($"{ServerModels}/ServerRack_Low.fbx", .87f, -.8f) }),
        };

        public static void RenderTreeSpotBatch()
        {
            try { RenderTreeSpot(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/Develop/Stage 4 Switch Tree Replacements (시안)")]
        public static void RenderTreeSpot()
        {
            const string defense = "Assets/!_Project/Scenes/Defense.unity";
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 종료 후 실행하세요.");
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                throw new System.InvalidOperationException("저장하지 않은 씬이 있습니다. 저장 후 실행하세요.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene(defense, OpenSceneMode.Single);
            try
            {
                var battle = new SerializedObject(Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include));
                var map = (ModularMapRoot)battle.FindProperty("stageFourMap").objectReferenceValue;
                var home = (Transform)battle.FindProperty("stageFourView").objectReferenceValue;
                foreach (var other in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ModularMapRoot>(true))) other.gameObject.SetActive(false);
                map.gameObject.SetActive(true);
                var holder = map.transform.Find("Stage4_Art").Cast<Transform>().First(t => t.name.StartsWith("Server_SwitchTree"));
                var tree = holder.GetChild(0).gameObject;
                float unit = map.cellSize * map.transform.lossyScale.x, perUnit = unit / holder.lossyScale.x;

                // The close view: the home pose slid onto the notch and in along its own forward (same angle).
                var camera = Camera.main;
                var view = new GameObject("TreeSpotView").transform; view.SetPositionAndRotation(home.position, home.rotation);
                var close = new GameObject("TreeSpotClose").transform;
                var spot = holder.TransformPoint(new Vector3(.5f, 0, -.75f) * perUnit);
                float depth = Vector3.Dot(map.floorGroup.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).center - home.position, home.forward);
                close.SetPositionAndRotation(spot - home.forward * depth * .3f, home.rotation);
                // The battle camera's projection is not centred on its forward: slide until the spot sits mid-frame.
                var pose = (camera.transform.position, camera.transform.rotation); var rect = camera.rect; camera.rect = new Rect(0, 0, 1, 1); camera.aspect = 16f / 9;
                for (int i = 0; i < 6; i++)
                {
                    camera.transform.SetPositionAndRotation(close.position, close.rotation);
                    Vector2 off = (Vector2)camera.WorldToViewportPoint(spot) - new Vector2(.5f, .5f);
                    float tan = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
                    close.position += close.right * (off.x * 2 * depth * .3f * tan * camera.aspect) + close.up * (off.y * 2 * depth * .3f * tan);
                }
                camera.transform.SetPositionAndRotation(pose.Item1, pose.Item2); camera.rect = rect; camera.ResetAspect();
                foreach (var r in map.GetComponentsInChildren<Renderer>().Where(r => Vector3.Distance(r.bounds.center, spot) < unit * 1.5f && !r.transform.IsChildOf(holder)))
                    Debug.Log($"[TreeSpot] near: {r.name} under {r.transform.parent.name}, size {(r.bounds.size / unit).ToString("F2")}");

                System.IO.Directory.CreateDirectory(TreeSpotFolder);
                // The first frame after opening the scene in batch mode comes out with wrong lights: shoot it twice.
                for (int i = 0; i < 2; i++) StageOneMap.Photo(camera, close, $"{TreeSpotFolder}/현재 스위치 트리.png");
                tree.SetActive(false);
                for (int n = 0; n < TreeSpotOptions.Length; n++)
                {
                    var (name, parts) = TreeSpotOptions[n];
                    var option = new GameObject("Option").transform; option.SetParent(holder, false);
                    foreach (var (path, x, z) in parts)
                    {
                        var at = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path)).transform; at.SetParent(option, false);
                        at.localPosition = new Vector3(x, 0, z) * perUnit;
                        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? throw new System.InvalidOperationException("모델 없음: " + path);
                        var piece = Object.Instantiate(asset, at, false);
                        foreach (var renderer in piece.GetComponentsInChildren<MeshRenderer>())
                            renderer.sharedMaterials = renderer.sharedMaterials.Select(m =>
                                AssetDatabase.LoadAssetAtPath<Material>($"{ServerModels}/Materials/{m.name.Split('.')[0]}.mat") ?? throw new System.InvalidOperationException("머티리얼 없음: " + m.name)).ToArray();
                    }
                    var bounds = option.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    StageOneMap.Photo(camera, view, $"{TreeSpotFolder}/시안 {n + 1} {name}.png");
                    StageOneMap.Photo(camera, close, $"{TreeSpotFolder}/시안 {n + 1} {name} 가까이.png");
                    Debug.Log($"[TreeSpot] {n + 1} {name}: {option.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3)} tris, height {bounds.size.y / unit:0.00} cells, footprint {bounds.size.x / unit:0.00}x{bounds.size.z / unit:0.00}");
                    Object.DestroyImmediate(option.gameObject);
                }
            }
            finally
            {
                // The scene was only borrowed: reopen it unchanged, also after an error (no drafts left in Defense.unity).
                EditorSceneManager.OpenScene(defense, OpenSceneMode.Single);
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }
    }
}

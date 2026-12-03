using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using CodingGame.Art.MapPainter.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense.Editor
{
    // Stage 4's map, the user's pick of the four 시안 (2026-12-03): 시안 1 큐 대기열 컨베이어. Its grid built by StageFourMapDrafts.Build
    // (the workshop's tiles, wide road, gate, core and desk props) in Defense.unity beside the other maps, then each run of 'q'
    // dressed as a queue conveyor (Resources/Models/Stage04_Queue, made by Art~/QueueConveyor/queue_conveyor.py): a tail, belt
    // segments and a head with its scanner arch, crates queued along it towards the head. DefenseBattle shows it for Stage 4
    // (stageFourMap, its home camera Stage4View). Saved as its module (WorldModules.StageFourPrefab). Rerunnable.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.StageFourMap.Build -quit
    public static class StageFourMap
    {
        const string Scene = "Assets/!_Project/Scenes/Defense.unity", Name = "Stage4Map", View = "Stage4View";
        const string Models = "Assets/!_Project/Resources/Models/Stage04_Queue", Materials = "Assets/!_Project/Resources/Models/Stage01_Prop/Materials";
        // 시안 1's grid, with the workshop's lamp and speaker on the back bumps and notes and a mug on the front ones. Robots fit
        // only along the middle of the strips between the lanes (1.9 off each road), so the queues keep off the stretches the
        // robots need (lesson check 2026-12-03: 시안 1's belts there lost 4-8): a short one by the gate, the middle one moved to
        // the strip's end by the core, the upper right one behind the top lane, the bottom one as drawn.
        static readonly string[] Rows =
        {
            "..#l#......#v#..",
            "######qqqq######",
            "#S============##",
            "#qq##########=##",
            "###########p#=##",
            "##============##",
            "##=#######qqqb##",
            "##=#############",
            "##============B#",
            "#qqq###########.",
            ".n###......##m#.",
        };
        const int Left = -1; // StageFourMapDrafts' x of a row's first character
        static readonly string[] CrateColors = { "Coral", "Mint", "Gold", "Azure" };
        const float ModelCell = .76f; // one cell in the models' units (queue_conveyor.py's L): the belt top's and a crate's height


        [MenuItem("Tools/Develop/4스테이지 큐 컨베이어 맵 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 종료 후 실행하세요.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                throw new System.InvalidOperationException("저장하지 않은 씬이 있습니다. 저장 후 실행하세요.");
            PrepareModels();
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var battle = Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include);
            var wiring = new SerializedObject(battle);
            var workshop = (ModularMapRoot)wiring.FindProperty("workshopMap").objectReferenceValue;
            var stageOne = (ModularMapRoot)wiring.FindProperty("stageOneMap").objectReferenceValue;
            var world = workshop.transform.parent;
            foreach (var old in world.Cast<Transform>().Where(t => t.name == Name).ToArray()) Object.DestroyImmediate(old.gameObject);

            // The draft's builder takes the props it knows; the queue cells are plain floor to it and dressed here.
            bool workshopOn = workshop.gameObject.activeSelf; workshop.gameObject.SetActive(true);
            var look = StageFourMapDrafts.Drafts[0];
            var map = StageFourMapDrafts.Build(scene, workshop, Rows.Select(r => r.Replace('q', '#')).ToArray(), look.upper, look.lower);
            map.name = Name;
            var art = map.transform.Find("Stage4_Art");
            Conveyors(map, art);
            foreach (var r in map.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off; // 160: the maps cast none

            // The build animation as on Stage 1's map (its timing), with an identity of its own.
            var build = MapBuildAssets.Ensure(map, false);
            var from = stageOne ? stageOne.GetComponent<MapBuildSequence>() : null;
            if (from)
            {
                EditorUtility.CopySerialized(from, build);
                var key = new SerializedObject(build); key.FindProperty("playbackKey").stringValue = ""; key.ApplyModifiedPropertiesWithoutUndo();
                build.EnsureIdentity();
            }
            build.playOnStart = false; // no build animation on entering a battle (2026-12-03, '맵로딩 애니메이션 삭제')

            var camera = Camera.main;
            // A first fit by the camera's viewport; ScreenTour.RunStage4Map logs the spot between the goal bar and the dock that
            // SetView then keeps (a rebuild leaves it).
            var view = world.Find(View);
            if (!view)
            {
                view = new GameObject(View).transform; view.SetParent(world, true);
                view.SetPositionAndRotation(StageOneMap.Fit(camera, StageOneMap.Visible(map)), camera.transform.rotation);
            }
            workshop.gameObject.SetActive(false); StageOneMap.Photo(camera, view, "TestResults/Editor/stage4-map.png");
            workshop.gameObject.SetActive(workshopOn);

            wiring.Update();
            wiring.FindProperty("stageFourMap").objectReferenceValue = map;
            wiring.FindProperty("stageFourView").objectReferenceValue = view;
            wiring.ApplyModifiedPropertiesWithoutUndo();
            map.gameObject.SetActive(false); // DefenseBattle turns it on for Stage 4
            string report = $"[StageFourMap] floor {map.floorCells.Count}, road {map.roadCells.Count}, route {map.routes[0].path.Count} cells, props {art.childCount}, " +
                $"tris {map.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh).Sum(f => (long)f.sharedMesh.triangles.Length / 3)}, view {view.position.ToString("F3")}";
            WorldModules.Swap(scene, map.transform, WorldModules.StageFourPrefab, true);
            Canvas.ForceUpdateCanvases();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log(report);
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        // Sets the home camera to a measured spot (ScreenTour's fitted pose between the goal bar and the dock).
        public static void SetView(Vector3 position)
        {
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var battle = new SerializedObject(Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include));
            var view = (Transform)battle.FindProperty("stageFourView").objectReferenceValue;
            view.position = position;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log("[StageFourMap] Stage4View " + position.ToString("F4"));
        }
        public static void SetViewFromArgs()
        {
            var a = System.Environment.GetCommandLineArgs(); var v = a[System.Array.IndexOf(a, "-stage4View") + 1].Split(',').Select(float.Parse).ToArray();
            SetView(new Vector3(v[0], v[1], v[2]));
        }

        // The models read/write (the battle combines them once built) with no rig or animation.
        static void PrepareModels()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
                if (importer.isReadable && !importer.importAnimation && importer.animationType == ModelImporterAnimationType.None) continue;
                importer.isReadable = true; importer.importAnimation = false; importer.animationType = ModelImporterAnimationType.None;
                importer.SaveAndReimport();
            }
        }

        // Each horizontal run of 'q': a belt from tail to head, the head where the road beside it flows to, crates queued
        // towards it; a single 'q' is two crates stacked. Every piece is a prop of its own (its own footprint and turn in
        // the build animation).
        static void Conveyors(ModularMapRoot map, Transform art)
        {
            float unit = map.cellSize * map.transform.lossyScale.x;
            float top = map.floorGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            var road = new HashSet<GridCell>(map.roadCells);
            var path = map.routes[0].path;
            int Order(GridCell c) => path.IndexOf(c);
            int belts = 0, crates = 0;
            for (int r = 0; r < Rows.Length; r++)
            {
                int z = Rows.Length - 1 - r;
                for (int c = 0; c < Rows[r].Length; c++)
                {
                    if (Rows[r][c] != 'q' || c > 0 && Rows[r][c - 1] == 'q') continue;
                    int n = 0; while (c + n < Rows[r].Length && Rows[r][c + n] == 'q') n++;
                    var cells = Enumerable.Range(Left + c, n).Select(x => new GridCell(x, z)).ToList();
                    // Away from the road beside the run (the wide road reaches into the cells next to it), as the drafts' props.
                    int side = cells.Any(k => road.Contains(new GridCell(k.x, z + 1))) ? -1 : cells.Any(k => road.Contains(new GridCell(k.x, z - 1))) ? 1 : -1;
                    var away = map.transform.forward * side * .3f * unit;
                    Vector3 At(float x) => map.CellPosition(new GridCell(0, z)) + map.transform.right * (x * unit) + away + Vector3.up * (top - map.CellPosition(new GridCell(0, z)).y);
                    var motor = map.transform.forward * side;
                    if (n == 1)
                    {
                        var at = At(cells[0].x);
                        Crate(art, at, unit, map.transform.right, motor, cells[0], 0, 0);
                        Crate(art, at + Vector3.up * (.34f / ModelCell * unit), unit, map.transform.right, motor, cells[0], 1, 12);
                        crates += 2; continue;
                    }
                    // Flow: the way the road next to it runs (by the route's order along the neighbour row).
                    var beside = cells.Select(k => new GridCell(k.x, z - side)).Where(road.Contains).ToList();
                    int flow = beside.Count >= 2 && Order(beside[beside.Count - 1]) < Order(beside[0]) ? -1 : 1;
                    var forward = map.transform.right * flow;
                    for (int i = 0; i < n; i++)
                    {
                        int along = flow > 0 ? i : n - 1 - i; // 0 = tail
                        string model = along == 0 ? "QueueConveyor_Tail" : along == n - 1 ? "QueueConveyor_Head" : "QueueConveyor_Segment";
                        Piece(art, model, At(cells[i].x), unit, forward, motor, $"Belt{belts}_{along:00}_{model.Substring(model.LastIndexOf('_') + 1)}");
                    }
                    float headX = flow > 0 ? cells[n - 1].x : cells[0].x;
                    Piece(art, "QueueScanArch", At(headX), unit, forward, motor, $"Belt{belts}_Arch");
                    // Crates from the head back: one under the arch, a gap behind it, then the queue .7 of a cell apart.
                    var head = At(headX) + Vector3.up * (.3f / ModelCell * unit); // on the belt
                    int count = 0;
                    for (float back = 0; back <= n - .95f; back = back == 0 ? 1f : back + .7f, count++)
                        Crate(art, head - forward * (back * unit), unit, forward, motor, cells[0], belts * 7 + count, (count * 37 % 11) - 5);
                    crates += count; belts++;
                }
            }
            Debug.Log($"[StageFourMap] {belts} belts, {crates} crates");
        }

        // A model as a prop: a holder (the prop the build animation and the placement planner see) with the model inside as
        // imported. The models' head points along their local -X and the motor sits at local -Z (Blender +X, +Y): the head
        // turns along `forward`, and the holder mirrors when the motor would face away from `motor`. One cell long.
        static Transform Piece(Transform art, string model, Vector3 at, float unit, Vector3 forward, Vector3 motor, string name)
        {
            var holder = new GameObject(name).transform; holder.SetParent(art, false);
            var piece = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.fbx"))).transform;
            PrefabUtility.UnpackPrefabInstance(piece.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            piece.SetParent(holder, false);
            holder.rotation = Quaternion.FromToRotation(-Vector3.right, forward);
            float mirror = Vector3.Dot(holder.rotation * -Vector3.forward, motor) >= 0 ? 1 : -1;
            holder.localScale = new Vector3(1, 1, mirror) * (unit / CellLength / art.lossyScale.x);
            holder.position = at;
            Dress(holder, null);
            return holder;
        }
        static void Crate(Transform art, Vector3 at, float unit, Vector3 forward, Vector3 motor, GridCell cell, int index, float turn)
        {
            var crate = Piece(art, "QueueCrate", at, unit, forward, motor, $"Crate_{cell.x}_{cell.z}_{index}");
            crate.Rotate(0, turn, 0, Space.World);
            Dress(crate, CrateColors[Mathf.Abs(index * 3 + cell.x) % CrateColors.Length]);
        }
        // The belt segment's length (one cell) in the model's own units, as imported.
        static float CellLength
        {
            get
            {
                var segment = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/QueueConveyor_Segment.fbx"));
                float length = segment.GetComponentInChildren<Renderer>().bounds.size.x;
                Object.DestroyImmediate(segment);
                return length;
            }
        }
        // The model's materials by name are the map's own (Stage01_Prop/Materials); CrateBody takes the crate's colour.
        static void Dress(Transform piece, string body)
        {
            foreach (var renderer in piece.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m =>
                {
                    string name = m ? m.name.Split('.')[0] : "Ink";
                    if (name == "CrateBody" || body != null && CrateColors.Contains(name)) name = body ?? "Coral";
                    var material = AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/{name}.mat");
                    if (!material) throw new System.InvalidOperationException("머티리얼 없음: " + name);
                    return material;
                }).ToArray();
        }
    }
}

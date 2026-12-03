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
    // Stage 4's map, the user's pick (2026-12-03): 서버실, the server room draft (StageFourMapDrafts.ServerRoom) with real models.
    // Its grid built by StageFourMapDrafts.Build (wide road, gate, core) in Defense.unity beside the other maps in the draft's
    // colours, then dressed with Resources/Models/Stage04_Server (made by Art~/ServerRoom/server_room.py) as the draft places
    // them: a seam on each raised-floor tile, two cables along the tray road, a rack-corridor door for the gate, racks at the
    // outer bumps, the packet queue, firewall, monitoring screen, disk stack and cooling unit. DefenseBattle shows it for Stage 4
    // (stageFourMap, its home camera Stage4View). Saved as its module (WorldModules.StageFourPrefab). Rerunnable.
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.StageFourMap.Build -quit
    public static class StageFourMap
    {
        const string Scene = "Assets/!_Project/Scenes/Defense.unity", Name = "Stage4Map", View = "Stage4View";
        const string Models = "Assets/!_Project/Resources/Models/Stage04_Server", Materials = Models + "/Materials";
        // The server room draft's grid: same floor, road, gate and core cells as the conveyor map it replaces. Props stay off the
        // robot bands between the lanes (lesson check 2026-12-03: props there lost 4-8): r rack (outer bumps), Q packet queue,
        // F firewall, M monitoring screen, D disk stack, C cooling unit (the model sits centred in the notch in front of this cell).
        static readonly string[] Rows =
        {
            "..rrr......rrr..",
            "######QQQQ######",
            "#S============##",
            "#FF##########=##",
            "###########M#=##",
            "##============##",
            "##=########D####",
            "##=#############",
            "##============B#",
            "##C############.",
            ".####......rrr#.",
        };
        const int Left = -1; // StageFourMapDrafts' x of a row's first character
        // The server colours (the draft's), each a copy of the props' Ivory (same shader and light).
        static readonly Dictionary<string, string> Colors = new Dictionary<string, string>
        {
            ["ServerWhite"] = "F4F7F9", ["ServerGrey"] = "BCC7D0", ["ServerDark"] = "2E3843", ["RackGrey"] = "4A5662", ["Void"] = "151C24",
            ["Amber"] = "F0A63A", ["CableTray"] = "B5D5EA", ["CableBlue"] = "3F78AD", ["Seam"] = "C9D3DB", ["DiskSilver"] = "A9B7C2", ["ScreenBlue"] = "1E3347",
        };
        const string Prop = "Server_"; // the dressed props' holders (DefenseBattle static-batches them once built)

        [MenuItem("Tools/Develop/4스테이지 서버실 맵 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 종료 후 실행하세요.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                throw new System.InvalidOperationException("저장하지 않은 씬이 있습니다. 저장 후 실행하세요.");
            PrepareModels(); PrepareMaterials();
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var battle = Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include);
            var wiring = new SerializedObject(battle);
            var workshop = (ModularMapRoot)wiring.FindProperty("workshopMap").objectReferenceValue;
            var stageOne = (ModularMapRoot)wiring.FindProperty("stageOneMap").objectReferenceValue;
            var world = workshop.transform.parent;
            foreach (var old in world.Cast<Transform>().Where(t => t.name == Name).ToArray()) Object.DestroyImmediate(old.gameObject);

            // The draft's builder knows none of the server letters: they are plain floor to it and dressed here.
            bool workshopOn = workshop.gameObject.activeSelf; workshop.gameObject.SetActive(true);
            var map = StageFourMapDrafts.Build(scene, workshop, Rows, new Color(.80f, .85f, .89f), new Color(.52f, .58f, .64f), new Color(.71f, .83f, .92f), new Color(.36f, .53f, .70f));
            map.name = Name;
            var art = map.transform.Find("Stage4_Art");
            Dress(map, art);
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
        static void PrepareMaterials()
        {
            System.IO.Directory.CreateDirectory(Materials);
            var ivory = AssetDatabase.LoadAssetAtPath<Material>("Assets/!_Project/Resources/Models/Stage01_Prop/Materials/Ivory.mat");
            foreach (var (name, hex) in Colors.Select(p => (p.Key, p.Value)))
            {
                string path = $"{Materials}/{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { material = new Material(ivory) { name = name }; AssetDatabase.CreateAsset(material, path); }
                ColorUtility.TryParseHtmlString("#" + hex, out var color);
                material.SetColor("_BaseColor", color); EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }

        // The draft's dressing with the models. Seams and cables lie on the tiles, so they go into the floor and road groups
        // (not props: no footprint for the robots' planner, combined with the tiles); every other model is a prop of its own.
        static void Dress(ModularMapRoot map, Transform art)
        {
            float unit = map.cellSize * map.transform.lossyScale.x;
            float top = map.floorGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            float roadTop = map.roadGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            var road = new HashSet<GridCell>(map.roadCells);
            var face = Quaternion.LookRotation(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up));

            foreach (var cell in map.floorCells.Where(c => !road.Contains(c)))
            {
                var c = map.CellPosition(cell); c.y = top;
                Place(map.floorGroup, "ServerFloorSeam", c, map.transform.rotation, unit, $"Seam_{cell.x}_{cell.z}");
            }

            // Two cables along the tray road, gate to core, each offset from the centre line and mitred at the turns.
            var route = map.routes[0];
            var points = new List<GridCell> { route.start }; foreach (var p in route.path) if (!points[points.Count - 1].Equals(p)) points.Add(p);
            if (!points[points.Count - 1].Equals(map.baseCell)) points.Add(map.baseCell);
            var centres = points.Select(p => { var c = map.CellPosition(p); c.y = roadTop; return c; }).ToList();
            Vector3 Side(int i) => Vector3.Cross(Vector3.up, (centres[i + 1] - centres[i]).normalized);
            int pieces = 0;
            foreach (float s in new[] { -.24f, .24f })
            {
                var line = centres.Select((c, i) =>
                {
                    Vector3 n1 = Side(Mathf.Max(0, i - 1)), n2 = Side(Mathf.Min(centres.Count - 2, i));
                    return c + (n1 + n2) * (s * unit / (1 + Vector3.Dot(n1, n2)));
                }).ToList();
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    var cable = Place(map.roadGroup, "ServerCable", (line[i] + line[i + 1]) * .5f, Quaternion.LookRotation(line[i + 1] - line[i]), unit, $"Cable_{pieces++}");
                    cable.localScale = Vector3.Scale(cable.localScale, new Vector3(1, 1, Vector3.Distance(line[i], line[i + 1]) / unit + .035f));
                }
            }

            // The gate: the workshop's ErrorGate swapped for the rack-corridor door across the road's first step (the battle
            // and the planner know the gate by its name).
            var gate = art.Cast<Transform>().First(t => t.name.StartsWith("ErrorGate"));
            var back = (map.CellPosition(route.start) - map.CellPosition(route.path.Count > 0 ? route.path[0] : map.baseCell)).normalized;
            var doorAt = map.CellPosition(route.start) + back * unit * .45f; doorAt.y = top;
            int index = gate.GetSiblingIndex(); Object.DestroyImmediate(gate.gameObject);
            Place(art, "ServerGateDoor", doorAt, Quaternion.LookRotation(-back), unit, "ErrorGate").SetSiblingIndex(index);

            // Props, off the road beside a cell as the drafts' props (the wide road reaches into the cells next to it).
            for (int r = 0; r < Rows.Length; r++)
                for (int c = 0; c < Rows[r].Length; c++)
                {
                    char k = Rows[r][c]; if ("rQFMDC".IndexOf(k) < 0) continue;
                    var cell = new GridCell(Left + c, Rows.Length - 1 - r);
                    var at = map.CellPosition(cell); at.y = top;
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        if (road.Contains(new GridCell(cell.x + dx, cell.z + dz))) at -= (map.CellPosition(new GridCell(cell.x + dx, cell.z + dz)) - map.CellPosition(cell)) * .22f;
                    string model = k switch
                    {
                        'r' => cell.z == 0 ? "ServerRack_Low" : "ServerRack", 'Q' => "ServerPacketTray", 'F' => "ServerFirewall",
                        'M' => "ServerMonitor", 'D' => "ServerDiskStack", _ => "ServerCooler",
                    };
                    Place(art, model, at, face, unit, $"{Prop}{model.Substring(6)}_{cell.x}_{cell.z}");
                }
        }

        // A model (one cell = one unit in its own space) placed at `at`, turned to `rotation`, one cell to a unit: a holder with
        // the model inside as imported, on the server materials by name.
        static Transform Place(Transform parent, string model, Vector3 at, Quaternion rotation, float unit, string name)
        {
            var holder = new GameObject(name).transform; holder.SetParent(parent, false);
            var piece = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.fbx"))).transform;
            PrefabUtility.UnpackPrefabInstance(piece.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            piece.SetParent(holder, false);
            holder.SetPositionAndRotation(at, rotation);
            holder.localScale = Vector3.one * (unit / ModelUnit / parent.lossyScale.x);
            foreach (var renderer in piece.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m =>
                {
                    var material = m ? AssetDatabase.LoadAssetAtPath<Material>($"{Materials}/{m.name.Split('.')[0]}.mat") : null;
                    if (!material) throw new System.InvalidOperationException("머티리얼 없음: " + (m ? m.name : "(none)"));
                    return material;
                }).ToArray();
            return holder;
        }
        // One model unit as imported: the floor seam is .96 wide in server_room.py.
        static float modelUnit;
        static float ModelUnit
        {
            get
            {
                if (modelUnit > 0) return modelUnit;
                var seam = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/ServerFloorSeam.fbx"));
                modelUnit = seam.GetComponentInChildren<Renderer>().bounds.size.x / .96f;
                Object.DestroyImmediate(seam);
                Debug.Log($"[StageFourMap] model unit {modelUnit:0.000}");
                return modelUnit;
            }
        }
    }
}

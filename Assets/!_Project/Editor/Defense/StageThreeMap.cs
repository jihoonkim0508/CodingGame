using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodingGame.Art.MapPainter;
using CodingGame.Art.MapPainter.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense.Editor
{
    // Stage 3's map, 자동화 생산 공장 (the stage select's island 3, Docs/dialogue/stage3_대사.md): the workshop map's copy (Stages 2·3
    // fought on it, so its cells, road, route, base and DeploymentArea stay and the 3-x lessons and balance hold), its painted
    // tiles and desk props swapped for Resources/Models/Stage03_Factory (made by Art~/FactoryRoom/factory_room.py): one floor
    // slab with rounded corners and steel plates, the road as a conveyor belt, the gate as the line's intake (named ErrorGate),
    // and factory props where the desk props stood. The core (CodeBase) stays. DefenseBattle shows it for Stage 3
    // (stageThreeMap; its camera is the workshop's). Saved as its module (WorldModules.StageThreePrefab). Rerunnable:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.StageThreeMap.Build [-palette A|B|C] -quit
    public static class StageThreeMap
    {
        const string Scene = "Assets/!_Project/Scenes/Defense.unity", Name = "Stage3Map", Art = "Stage3_Art";
        const string Models = "Assets/!_Project/Resources/Models/Stage03_Factory", Materials = Models + "/Materials";
        const string Prop = "Factory_"; // the props' holders (DefenseBattle static-batches them once built)
        // The props: model, where the desk prop of its size stood (world x, z; the map stands where the workshop's does), turn
        // (degrees, 0 facing the camera). None stands on the 3-x robots' spots (BeginnerLessonChecks.StageThree).
        static readonly (string model, float x, float z, float yaw)[] Props =
        {
            ("FactoryPress", -5.6f, 8.65f, 0), ("FactoryConsole", -2.2f, 8.4f, -12), ("FactoryBarrels", -9.6f, 7.2f, 10), ("FactoryCone", -.4f, 7.3f, 0),
            ("FactoryGearShelf", -12.4f, 3.9f, 8), ("FactoryCrates", -11.5f, -2.3f, 15), ("FactoryCone", -13.6f, -1.5f, 0), ("FactoryToolbox", -6.2f, -3.8f, 8),
            ("FactoryToolBoard", 5.76f, 5.3f, 0), ("FactoryCrates", 8.9f, 5.2f, -10), ("FactoryRobotArm", -.64f, -7.3f, 160), ("FactoryPallet", 4.2f, -6.8f, -8),
            ("FactoryRobotArm", 10.56f, -.2f, 20), ("FactoryPallet", 12f, 1f, 10), ("FactoryCrates", 14.4f, -.4f, -12),
            ("FactoryConsole", 13.3f, -5.9f, -20), ("FactoryCone", 15.1f, -6.2f, 0), ("FactoryCone", 15.8f, -6.9f, 0), ("FactoryToolbox", 9.9f, -5.4f, -15),
        };
        // Props a quarter bigger than modelled (one cell to a unit read small beside the desk props they replace); the cones as made.
        static float Size(string model) => model == "FactoryCone" ? 1 : 1.25f;
        // The factory colours (copies of the props' Ivory: same shader and light). The map's own (floor, plates, sides, belt) by
        // palette: A the island's slate floor, B a cream floor, C the desk's wood with a cream belt (stages 1 and 2's road).
        static readonly Dictionary<string, string> Colors = new Dictionary<string, string>
        {
            ["FactoryWhite"] = "F5F3EE", ["FactorySteel"] = "C3CCD4", ["FactoryInk"] = "2B333C", ["FactoryAmber"] = "FFB547", ["FactoryScreen"] = "26313C",
            ["FactoryCardboard"] = "D6A56B", ["FactoryTape"] = "F0D9A8", ["FactoryWood"] = "C8915A",
        };
        static readonly Dictionary<string, Dictionary<string, string>> Palettes = new Dictionary<string, Dictionary<string, string>>
        {
            ["A"] = new Dictionary<string, string> { ["FactoryFloor"] = "9AA7B4", ["FactoryPlate"] = "AAB6C2", ["FactoryFloorSide"] = "C4935F", ["FactoryBelt"] = "3B4551", ["FactoryBeltSlat"] = "505B68", ["FactoryLine"] = "FFB547" },
            ["B"] = new Dictionary<string, string> { ["FactoryFloor"] = "E2D5BC", ["FactoryPlate"] = "ECE2CF", ["FactoryFloorSide"] = "C4935F", ["FactoryBelt"] = "3B4551", ["FactoryBeltSlat"] = "505B68", ["FactoryLine"] = "FFB547" },
            ["C"] = new Dictionary<string, string> { ["FactoryFloor"] = "C99A62", ["FactoryPlate"] = "D4A76E", ["FactoryFloorSide"] = "9E704C", ["FactoryBelt"] = "F3E2BF", ["FactoryBeltSlat"] = "DDC795", ["FactoryLine"] = "FFB547" },
        };
        public const string Palette = "A";

        [MenuItem("Tools/Develop/3스테이지 공장 맵 만들기")]
        public static void Build() => Build(Argument("-palette") ?? Palette, Argument("-photo"));

        public static void Build(string palette, string photo)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 종료 후 실행하세요.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                throw new System.InvalidOperationException("저장하지 않은 씬이 있습니다. 저장 후 실행하세요.");
            PrepareModels(); PrepareMaterials(palette);
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var battle = Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include);
            var wiring = new SerializedObject(battle);
            var workshop = (ModularMapRoot)wiring.FindProperty("workshopMap").objectReferenceValue;
            var world = workshop.transform.parent;
            foreach (var old in world.Cast<Transform>().Where(t => t.name == Name).ToArray()) Object.DestroyImmediate(old.gameObject);

            // The workshop's copy, a plain object (not its prefab's instance), where the workshop stands.
            var map = Object.Instantiate(workshop.gameObject, world).GetComponent<ModularMapRoot>();
            map.name = Name; map.gameObject.SetActive(true);
            map.transform.SetLocalPositionAndRotation(workshop.transform.localPosition, workshop.transform.localRotation);
            map.transform.localScale = workshop.transform.localScale;
            map.useFloorColors = false; map.useRoadColors = false; // the factory materials' own colours, not the desk's
            float unit = map.cellSize * map.transform.lossyScale.x;
            var origin = map.CellPosition(new GridCell(0, 0));
            foreach (var group in new[] { map.floorGroup, map.roadGroup })
                foreach (var tile in group.Cast<Transform>().ToArray()) Object.DestroyImmediate(tile.gameObject);
            Place(map.floorGroup, "FactoryFloor", origin, map.transform.rotation, unit, "FactoryFloor");
            Place(map.roadGroup, "FactoryBelt", origin, map.transform.rotation, unit, "FactoryBelt");

            var art = map.transform.Find("Stage01_Workshop_Art"); art.name = Art;
            var core = art.Cast<Transform>().First(t => t.name == "CodeBase");
            foreach (var prop in art.Cast<Transform>().Where(t => t != core).ToArray()) Object.DestroyImmediate(prop.gameObject);
            // The gate on the start cell, its +z down the road's first step (the battle and the planner know it by its name).
            var route = map.routes[0];
            var ahead = (map.CellPosition(route.path.Count > 0 ? route.path[0] : map.baseCell) - map.CellPosition(route.start)).normalized;
            Place(art, "FactoryGate", map.CellPosition(route.start) - ahead * unit * .05f, Quaternion.LookRotation(ahead), unit, "ErrorGate").SetSiblingIndex(0);
            var face = Quaternion.LookRotation(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up));
            int n = 0;
            foreach (var (model, x, z, yaw) in Props)
                Place(art, model, new Vector3(x, origin.y, z), face * Quaternion.Euler(0, yaw, 0), unit * Size(model), $"{Prop}{model.Substring(7)}_{n++}");
            foreach (var r in map.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off; // 160: the maps cast none

            var build = map.GetComponent<MapBuildSequence>();
            if (build)
            {
                var key = new SerializedObject(build); key.FindProperty("playbackKey").stringValue = ""; key.ApplyModifiedPropertiesWithoutUndo();
                build.EnsureIdentity(); build.playOnStart = false;
            }
            map.ApplyFloorColors();

            if (photo != null)
            {
                bool workshopOn = workshop.gameObject.activeSelf; workshop.gameObject.SetActive(false);
                bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false; // no placeholder shaders in the shots
                var camera = Camera.main;
                var view = new GameObject("view").transform; view.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
                StageOneMap.Photo(camera, view, photo + "_전체.png"); // a first render in batchmode draws the props unlit: drawn again
                StageOneMap.Photo(camera, view, photo + "_전체.png");
                foreach (var (label, at) in new[] { ("가까이 왼쪽", new Vector3(-7.5f, 0, 3)), ("가까이 오른쪽", new Vector3(8.5f, 0, -1.5f)) })
                {
                    view.position = at - view.forward * 17;
                    StageOneMap.Photo(camera, view, photo + "_" + label + ".png");
                }
                Object.DestroyImmediate(view.gameObject);
                ShaderUtil.allowAsyncCompilation = async;
                workshop.gameObject.SetActive(workshopOn);
            }

            wiring.Update();
            wiring.FindProperty("stageThreeMap").objectReferenceValue = map;
            wiring.ApplyModifiedPropertiesWithoutUndo();
            map.gameObject.SetActive(false); // DefenseBattle turns it on for Stage 3
            string report = $"[StageThreeMap] palette {palette}, floor {map.floorCells.Count} cells, road {map.roadCells.Count}, route {route.path.Count} cells, " + Triangles(map);
            WorldModules.Swap(scene, map.transform, WorldModules.StageThreePrefab, true);
            Canvas.ForceUpdateCanvases();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log(report);
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        static string Argument(string name)
        {
            var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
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
        static void PrepareMaterials(string palette)
        {
            System.IO.Directory.CreateDirectory(Materials);
            var ivory = AssetDatabase.LoadAssetAtPath<Material>("Assets/!_Project/Resources/Models/Stage01_Prop/Materials/Ivory.mat");
            foreach (var (name, hex) in Colors.Concat(Palettes[palette]).Select(p => (p.Key, p.Value)))
            {
                string path = $"{Materials}/{name}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { material = new Material(ivory) { name = name }; AssetDatabase.CreateAsset(material, path); }
                ColorUtility.TryParseHtmlString("#" + hex, out var color);
                material.SetColor("_BaseColor", color); EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
        }

        // A model (one cell = one unit in its own space) placed at `at`, turned to `rotation`, one cell to a unit: a holder with
        // the model inside as imported, on the factory materials by name.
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
        // One model unit as imported: the cone's foot is .3 wide in factory_room.py.
        static float modelUnit;
        static float ModelUnit
        {
            get
            {
                if (modelUnit > 0) return modelUnit;
                var cone = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/FactoryCone.fbx"));
                modelUnit = cone.GetComponentInChildren<Renderer>().bounds.size.x / .3f;
                Object.DestroyImmediate(cone);
                return modelUnit;
            }
        }

        // The workshop's grid (Stages 2·3 fight on it: the 3-x lessons and balance are set on its road) and its props, written to
        // Art~/FactoryRoom/workshop_layout.json for factory_room.py; and the triangles of each map, split into the map itself
        // (floor and road groups) and its props.
        //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.StageThreeMap.Survey -quit
        public static void Survey()
        {
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var battle = new SerializedObject(Object.FindFirstObjectByType<DefenseBattle>(FindObjectsInactive.Include));
            var workshop = (ModularMapRoot)battle.FindProperty("workshopMap").objectReferenceValue;
            string Cell(GridCell c) => $"[{c.x},{c.z}]";
            string V(Vector3 v) => $"[{v.x:0.###},{v.y:0.###},{v.z:0.###}]";
            var json = new StringBuilder("{\n");
            json.Append($"  \"cellSize\": {workshop.cellSize}, \"unit\": {workshop.cellSize * workshop.transform.lossyScale.x:0.####},\n");
            json.Append($"  \"origin\": {V(workshop.CellPosition(new GridCell(0, 0)))}, \"stepX\": {V(workshop.CellPosition(new GridCell(1, 0)) - workshop.CellPosition(new GridCell(0, 0)))}, \"stepZ\": {V(workshop.CellPosition(new GridCell(0, 1)) - workshop.CellPosition(new GridCell(0, 0)))},\n");
            float top = workshop.floorGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            float roadTop = workshop.roadGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            json.Append($"  \"floorTop\": {top:0.####}, \"roadTop\": {roadTop:0.####}, \"floorBottom\": {workshop.floorGroup.GetComponentsInChildren<Renderer>().Min(r => r.bounds.min.y):0.####},\n");
            json.Append($"  \"floor\": [{string.Join(",", workshop.floorCells.Select(Cell))}],\n");
            json.Append($"  \"road\": [{string.Join(",", workshop.roadCells.Select(Cell))}],\n");
            json.Append($"  \"base\": {Cell(workshop.baseCell)},\n");
            json.Append($"  \"routes\": [{string.Join(",", workshop.routes.Select(r => $"{{\"start\": {Cell(r.start)}, \"path\": [{string.Join(",", r.path.Select(Cell))}]}}"))}],\n");
            var art = workshop.transform.Find("Stage01_Workshop_Art");
            json.Append("  \"props\": [\n");
            json.Append(string.Join(",\n", art.Cast<Transform>().Select(t =>
            {
                var rs = t.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return $"    {{\"name\": \"{t.name}\", \"pos\": {V(t.position)}, \"yaw\": {t.eulerAngles.y:0.##}, \"min\": {V(b.min)}, \"max\": {V(b.max)}, \"active\": {(t.gameObject.activeSelf ? "true" : "false")}}}";
            })));
            json.Append("\n  ],\n");
            var cam = Camera.main.transform;
            json.Append($"  \"camera\": {{\"pos\": {V(cam.position)}, \"euler\": {V(cam.eulerAngles)}, \"fov\": {Camera.main.fieldOfView:0.###}}}\n}}\n");
            System.IO.Directory.CreateDirectory("Art~/FactoryRoom");
            System.IO.File.WriteAllText("Art~/FactoryRoom/workshop_layout.json", json.ToString());

            foreach (var field in new[] { "stageOneMap", "workshopMap", "stageThreeMap", "stageFourMap" })
                if (battle.FindProperty(field)?.objectReferenceValue is ModularMapRoot m) Debug.Log("[StageThreeMap] " + Triangles(m));
            foreach (var t in art.Cast<Transform>()) Debug.Log($"[StageThreeMap] workshop prop {t.name} at {t.position:F2}");
        }

        // "name: map N (floor a, road b), props M (k objects), total": the map itself is its floor and road groups; props are the
        // rest but the blueprint backdrop (the game's grid behind every map).
        internal static string Triangles(ModularMapRoot map)
        {
            long Count(Transform t) => t ? t.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh).Sum(f => (long)f.sharedMesh.triangles.Length / 3) : 0;
            long floor = Count(map.floorGroup), road = Count(map.roadGroup);
            var props = map.transform.Cast<Transform>().Where(g => g != map.floorGroup && g != map.roadGroup && !g.GetComponent<BlueprintBackdrop>()).ToArray();
            long prop = props.Sum(Count);
            int objects = props.Sum(g => g.childCount);
            var biggest = props.SelectMany(g => g.Cast<Transform>()).Select(t => (t.name, n: Count(t))).OrderByDescending(p => p.n).Take(4);
            return $"{map.name}: map {floor + road} (floor {floor}, road {road}), props {prop} ({objects} objects; biggest {string.Join(", ", biggest.Select(p => $"{p.name} {p.n}"))}), total {floor + road + prop}";
        }
    }
}

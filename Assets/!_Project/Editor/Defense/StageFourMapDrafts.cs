using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using CodingGame.Art.MapPainter.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // Four 시안 for a Stage 4 map (자료구조: queue, stack, team board, legion tree), built like StageOneMap beside the workshop
    // map in the Maps edit scene (the battle look), photographed from the battle camera's angle into 시안/2026-12-02/4스테이지 맵/ and thrown away (the scene is not
    // saved, nothing is wired). Each layout is a grid drawn row by row from the top (far) row: '#' floor, '=' road, 'S' a gate's
    // road cell, 'B' the core's, '.' nothing; a letter on floor is a prop there (q crate, s block stack, T team board,
    // Y tree sculpture, t round tree, p/b/n/m/l/v the workshop's plant, books, notes, mug, lamp, speaker). The chosen one can be built from its grid.
    public static partial class StageFourMapDrafts
    {
        const string Scene = WorldModules.MapsScene, Folder = "시안/2026-12-02/4스테이지 맵";
        const int Left = -1; // the x of each row's first character

        internal static readonly (string name, Color upper, Color lower, string[] rows)[] Drafts =
        {
            ("큐 대기열 컨베이어", new Color(.70f, .84f, .88f), new Color(.33f, .46f, .55f), new[]
            {
                "..###......###..",
                "################",
                "#S============##",
                "#qqqq####qq##=##",
                "###########p#=##",
                "##============##",
                "##=##qqqq####b##",
                "##=#########q###",
                "##============B#",
                "#qqq###########.",
                ".####......####.",
            }),
            ("스택 블록 나선", new Color(.93f, .85f, .74f), new Color(.55f, .40f, .31f), new[]
            {
                ".####......####.",
                "#S=============#",
                "#ss###########=#",
                "#s############=#",
                "####========##=#",
                "####=#ssss#=#b=#",
                "#p##=#ssss#B##=#",
                "####=######s##=#",
                "#ss#=#########=#",
                "####===========#",
                ".#ss#########ss.",
            }),
            ("팀 보드 작전실", new Color(.84f, .88f, .80f), new Color(.38f, .47f, .40f), new[]
            {
                "..############..",
                "################",
                "#S===##T###====#",
                "#n##=######=##=#",
                "####=#qqq##=#m=#",
                "#b##=######=##=#",
                "####=######=##=#",
                "#p##=######=##B#",
                "####========####",
                "#pp###########p#",
                ".####......####.",
            }),
            ("군단 트리 숲", new Color(.82f, .90f, .78f), new Color(.33f, .45f, .33f), new[]
            {
                "...##########...",
                "..##t##B##t###..",
                ".######=#######.",
                "#Y#####=######Y#",
                "##===========###",
                "##=#########=###",
                "#t=##t###t##=#t#",
                "##=#########=###",
                "##S####Y####S###",
                ".##############.",
                "..####....####..",
            }),
        };

        [MenuItem("Tools/Develop/Stage 4 Map Drafts (시안)")]
        public static void RenderAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 종료 후 실행하세요.");
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                throw new System.InvalidOperationException("저장하지 않은 씬이 있습니다. 저장 후 실행하세요.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var workshop = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ModularMapRoot>(true)).First(m => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(m) == WorldModules.WorkshopPrefab);
            foreach (var other in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ModularMapRoot>(true))) other.gameObject.SetActive(false);
            System.IO.Directory.CreateDirectory(Folder);
            for (int i = 0; i < Drafts.Length; i++)
            {
                var map = Build(scene, workshop, Drafts[i].rows, Drafts[i].upper, Drafts[i].lower);
                string path = $"{Folder}/시안 {i + 1} {Drafts[i].name}.png";
                var camera = Camera.main; var view = new GameObject("Stage4View").transform;
                view.SetPositionAndRotation(StageOneMap.Fit(camera, StageOneMap.Visible(map)), camera.transform.rotation);
                StageOneMap.Photo(camera, view, path);
                Debug.Log($"[StageFourMapDrafts] {path}: floor {map.floorCells.Count}, road {map.roadCells.Count}, routes {string.Join("/", map.routes.Select(r => r.path.Count))}");
                Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(map.gameObject);
            }
            // The scene was only borrowed: reopen it unchanged.
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        // Stage 1's map build animation (MapBuildSequence, played on battle start) as numbered 960x540 frames from Stage1View
        // into TestResults/Editor/map-build-frames, `fps` frames a second, for ffmpeg to turn into a GIF.
        public static void CaptureStageOneBuild() => CaptureStageOneBuild(18);
        static void CaptureStageOneBuild(int fps)
        {
            var defense = EditorSceneManager.OpenScene("Assets/!_Project/Scenes/Defense.unity", OpenSceneMode.Single);
            var battle = new SerializedObject(defense.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DefenseBattle>(true)).First());
            var spot = (Transform)battle.FindProperty("stageOneView").objectReferenceValue;
            var pose = (spot.position, spot.rotation);
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            foreach (var box in scene.GetRootGameObjects()) if (box.name == "Stage1Map") box.SetActive(true);
            var build = scene.GetRootGameObjects().First(g => g.name == "Stage1Map").GetComponentInChildren<MapBuildSequence>(true);
            foreach (var other in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ModularMapRoot>(true))) other.gameObject.SetActive(other.gameObject == build.gameObject);
            var camera = Camera.main; camera.transform.SetPositionAndRotation(pose.Item1, pose.Item2); camera.rect = new Rect(0, 0, 1, 1);
            const string into = "TestResults/Editor/map-build-frames";
            if (System.IO.Directory.Exists(into)) System.IO.Directory.Delete(into, true);
            System.IO.Directory.CreateDirectory(into);
            build.BeginPreview();
            int frames = Mathf.CeilToInt(build.duration * fps);
            for (int i = 0; i <= frames; i++)
            {
                build.SamplePreview(i / (float)frames);
                System.IO.File.WriteAllBytes($"{into}/{i:000}.png", EditorCapture.Render(camera, 960, 540, false, 4));
            }
            build.Finish(false);
            Debug.Log($"[StageFourMapDrafts] {frames + 1} frames of {build.duration}s in {into}");
        }

        // StageOneMap.Make's map (the workshop's look, wide road, gate and core) from a grid, plus the grid's props.
        internal static ModularMapRoot Build(UnityEngine.SceneManagement.Scene scene, ModularMapRoot workshop, string[] rows, Color upper, Color lower, Color? roadInner = null, Color? roadBorder = null)
        {
            var floor = new List<GridCell>(); var road = new List<GridCell>(); var props = new List<(GridCell cell, char kind)>();
            var starts = new List<GridCell>(); GridCell end = default;
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < rows[r].Length; c++)
                {
                    char k = rows[r][c]; var cell = new GridCell(Left + c, rows.Length - 1 - r);
                    if (k == '.') continue;
                    floor.Add(cell);
                    if (k == '=' || k == 'S' || k == 'B') road.Add(cell); else if (k != '#') props.Add((cell, k));
                    if (k == 'S') starts.Add(cell); if (k == 'B') end = cell;
                }
            var map = MapPainterEditing.CreateRoot(scene, workshop.palette, false);
            map.name = "Stage4Draft"; map.transform.SetParent(workshop.transform.parent, false);
            map.transform.localPosition = workshop.transform.localPosition; map.transform.localRotation = workshop.transform.localRotation;
            map.transform.localScale = workshop.transform.localScale;
            map.cellSize = workshop.cellSize; map.floorHeight = workshop.floorHeight;
            map.useFloorColors = true; map.upperColor = upper; map.lowerColor = lower;
            map.useRoadColors = workshop.useRoadColors; map.roadInnerColor = roadInner ?? workshop.roadInnerColor; map.roadBorderColor = roadBorder ?? workshop.roadBorderColor;
            map.lightSoftness = workshop.lightSoftness; map.shadowStrength = workshop.shadowStrength; map.bodyGradient = workshop.bodyGradient;
            map.bevelHighlight = workshop.bevelHighlight; map.blueprintBackground = workshop.blueprintBackground; map.blueprintBlue = workshop.blueprintBlue;
            map.blueprintLines = workshop.blueprintLines; map.blueprintSpacing = workshop.blueprintSpacing; map.blueprintLineWidth = workshop.blueprintLineWidth;
            map.blueprintMinorOpacity = workshop.blueprintMinorOpacity; map.blueprintMajorOpacity = workshop.blueprintMajorOpacity; map.blueprintMajorEvery = workshop.blueprintMajorEvery;
            MapPainterEditing.Paint(map, floor, false, false, false);
            MapPainterEditing.Paint(map, road, true, false, false);
            MapRouteEditing.SetBase(map, end);
            foreach (var start in starts)
            {
                int route = MapRouteEditing.AddStart(map, start);
                if (route < 0 || !MapRouteEditing.AutoRoute(map, map.routes[route])) throw new System.InvalidOperationException("길의 경로를 만들 수 없습니다.");
            }
            map.roadWidthScale = workshop.roadWidthScale;
            WideRoadAssets.Apply(map, false);
            StageOneMap.Restyle(map.floorGroup, workshop.floorGroup); StageOneMap.Restyle(map.roadGroup, workshop.roadGroup);

            var art = new GameObject("Stage4_Art").transform; art.SetParent(map.transform, false);
            var source = workshop.transform.Find("Stage01_Workshop_Art");
            float unit = map.cellSize * map.transform.lossyScale.x;
            float top = map.floorGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            Transform Copy(string name, Vector3 at)
            {
                var prop = source.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith(name));
                if (!prop) { Debug.LogWarning("[StageFourMapDrafts] 작업실 소품 없음: " + name); return null; }
                var copy = Object.Instantiate(prop.gameObject, art).transform;
                copy.name = prop.name; copy.SetPositionAndRotation(at + Vector3.up * (prop.position.y - workshop.transform.position.y), prop.rotation);
                copy.localScale = prop.lossyScale.x / art.lossyScale.x * Vector3.one;
                return copy;
            }
            // The gate half a cell behind the start (against the road's first step), the core on the base as on the workshop.
            foreach (var route in map.routes)
            {
                var back = (map.CellPosition(route.start) - map.CellPosition(route.path.Count > 0 ? route.path[0] : end)).normalized;
                Copy("ErrorGate", map.CellPosition(route.start) + back * unit * .5f)?.Rotate(0, Vector3.SignedAngle(-map.transform.right, back, Vector3.up), 0, Space.World);
            }
            var core = source.Cast<Transform>().First(t => t.name == "CodeBase");
            Copy("CodeBase", map.CellPosition(end) + (core.position - workshop.CellPosition(workshop.baseCell)) - Vector3.up * (core.position.y - workshop.transform.position.y));

            var face = Quaternion.LookRotation(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up));
            foreach (var (cell, kind) in props)
            {
                var at = map.CellPosition(cell); at.y = top;
                // Off the wide road where it runs beside the cell (it reaches into the cells next to it).
                foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (road.Contains(new GridCell(cell.x + dx, cell.z + dz))) at -= (map.CellPosition(new GridCell(cell.x + dx, cell.z + dz)) - map.CellPosition(cell)) * .22f;
                switch (kind)
                {
                    case 'q': Box(art, at + Vector3.up * .25f * unit, Vector3.one * .5f * unit, Pick(cell, "Coral", "Mint", "Gold", "Azure")); break;
                    case 's':
                        int height = 2 + Mathf.Abs(cell.x * 7 + cell.z * 3) % 4;
                        for (int i = 0; i < height; i++) Box(art, at + Vector3.up * (.11f + i * .22f) * unit, new Vector3(.56f, .2f, .56f) * unit, new[] { "Coral", "Gold", "Mint", "Azure", "Ivory" }[i % 5]);
                        break;
                    case 'T': Board(art, at, face, unit); break;
                    case 'Y': TreeSculpture(art, at, face, unit); break;
                    case 't':
                        Cylinder(art, at + Vector3.up * .25f * unit, new Vector3(.18f, .25f, .18f) * unit, "Coffee");
                        Sphere(art, at + Vector3.up * .75f * unit, new Vector3(.7f, .7f, .7f) * unit, Pick(cell, "LeafLight", "LeafDark"));
                        break;
                    case 'p': Copy("Plant", at - Vector3.up * (top - map.transform.position.y)); break;
                    case 'b': Copy("Books", at - Vector3.up * (top - map.transform.position.y)); break;
                    case 'n': Copy("Notes", at - Vector3.up * (top - map.transform.position.y)); break;
                    case 'm': Copy("Mug", at - Vector3.up * (top - map.transform.position.y)); break;
                    case 'l': Copy("Lamp", at - Vector3.up * (top - map.transform.position.y)); break;
                    case 'v': Copy("Speaker", at - Vector3.up * (top - map.transform.position.y)); break;
                }
            }
            BlueprintBackdropAssets.Ensure(map, Camera.main, false);
            map.ApplyFloorColors();
            return map;
        }

        // The team board: an ivory panel on two ink legs facing the camera, three rows of job cards on it (a queue, front left).
        static void Board(Transform art, Vector3 at, Quaternion face, float unit)
        {
            Vector3 P(float x, float y, float z) => at + face * new Vector3(x, y, z) * unit;
            var right = face * Vector3.right;
            foreach (float x in new[] { -1.1f, 1.1f }) Box(art, P(x, .8f, 0), new Vector3(.12f, 1.6f, .12f) * unit, "Ink", face);
            Box(art, P(0, 1.15f, 0), new Vector3(2.6f, 1.3f, .1f) * unit, "Ivory", face);
            string[] colors = { "Coral", "Mint", "Gold" };
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 4 - row; i++)
                    Box(art, P(-.95f + i * .52f, 1.6f - row * .4f, -.07f), new Vector3(.42f, .28f, .05f) * unit, colors[row], face);
        }
        // A legion tree as a data structure: a gold root on a post, two mint children, four leaf balls, joined by beams.
        static void TreeSculpture(Transform art, Vector3 at, Quaternion face, float unit)
        {
            Vector3 P(float x, float y) => at + face * new Vector3(x, y, 0) * unit;
            Cylinder(art, P(0, .05f), new Vector3(.9f, .05f, .9f) * unit, "DeskEdge");
            Cylinder(art, P(0, .6f), new Vector3(.08f, .55f, .08f) * unit, "Coffee");
            var root = P(0, 1.7f); var kids = new[] { P(-.5f, 1.25f), P(.5f, 1.25f) };
            var leaves = new[] { P(-.75f, .8f), P(-.25f, .8f), P(.25f, .8f), P(.75f, .8f) };
            for (int i = 0; i < 2; i++) Beam(art, root, kids[i], unit);
            for (int i = 0; i < 4; i++) Beam(art, kids[i / 2], leaves[i], unit);
            Sphere(art, root, Vector3.one * .34f * unit, "Gold");
            foreach (var k in kids) Sphere(art, k, Vector3.one * .28f * unit, "Mint");
            foreach (var l in leaves) Sphere(art, l, Vector3.one * .24f * unit, "LeafLight");
        }

        static string Pick(GridCell cell, params string[] names) => names[Mathf.Abs(cell.x * 3 + cell.z) % names.Length];
        static void Beam(Transform art, Vector3 a, Vector3 b, float unit) =>
            Cylinder(art, (a + b) * .5f, new Vector3(.05f, Vector3.Distance(a, b) * .5f / unit, .05f) * unit, "Ink", Quaternion.FromToRotation(Vector3.up, b - a));
        static void Box(Transform art, Vector3 at, Vector3 size, string material, Quaternion? rotation = null) => Part(art, PrimitiveType.Cube, at, size, material, rotation);
        static void Sphere(Transform art, Vector3 at, Vector3 size, string material) => Part(art, PrimitiveType.Sphere, at, size, material, null);
        static void Cylinder(Transform art, Vector3 at, Vector3 size, string material, Quaternion? rotation = null) => Part(art, PrimitiveType.Cylinder, at, size, material, rotation);
        static void Part(Transform art, PrimitiveType type, Vector3 at, Vector3 size, string material, Quaternion? rotation)
        {
            var part = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(art, true);
            part.transform.SetPositionAndRotation(at, rotation ?? Quaternion.identity);
            part.transform.localScale = size / art.lossyScale.x;
            part.GetComponent<MeshRenderer>().sharedMaterial = DraftMaterial(material) ?? AssetDatabase.LoadAssetAtPath<Material>($"Assets/!_Project/Resources/Models/Stage01_Prop/Materials/{material}.mat");
        }
    }
}

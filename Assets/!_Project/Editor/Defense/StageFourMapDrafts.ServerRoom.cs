using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 서버실 시안 for Stage 4: the shipped map's grid (StageFourMap.Rows: same road, gate and core cells), raised-floor tiles with
    // seams, a pale-blue cable-tray road with two cables, a dark rack-corridor door for the gate, and server props where the
    // shipped conveyors and desk props sit (never in the robot bands between the lanes): r rack (outer bumps), Q packet queue,
    // F firewall, M monitoring screen, D disk pile, C switch tree (root here, branches into the cells in front).
    // Rendered from the battle camera into 시안/2026-12-03/4스테이지 서버실/ and thrown away (the scene is not saved).
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.StageFourMapDrafts.RenderServerRoomBatch -logFile -
    public static partial class StageFourMapDrafts
    {
        const string ServerFolder = "시안/2026-12-03/4스테이지 서버실";
        static readonly string[] ServerRows =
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
        static readonly Dictionary<string, string> ServerColors = new Dictionary<string, string>
        {
            ["ServerWhite"] = "F4F7F9", ["ServerGrey"] = "BCC7D0", ["ServerDark"] = "2E3843", ["RackGrey"] = "4A5662", ["Void"] = "151C24",
            ["Amber"] = "F0A63A", ["CableTray"] = "B5D5EA", ["CableBlue"] = "3F78AD", ["Seam"] = "C9D3DB", ["DiskSilver"] = "A9B7C2", ["ScreenBlue"] = "1E3347",
        };
        static readonly Dictionary<string, Material> draftMaterials = new Dictionary<string, Material>();
        // The server colours as copies of the props' own Ivory (same shader and light), kept in memory only.
        static Material DraftMaterial(string name)
        {
            if (!ServerColors.TryGetValue(name, out var hex)) return null;
            if (draftMaterials.TryGetValue(name, out var cached) && cached) return cached;
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/!_Project/Resources/Models/Stage01_Prop/Materials/Ivory.mat")) { name = name };
            ColorUtility.TryParseHtmlString("#" + hex, out var color); material.SetColor("_BaseColor", color);
            return draftMaterials[name] = material;
        }

        public static void RenderServerRoomBatch()
        {
            try { RenderServerRoom(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        [MenuItem("Tools/Develop/Stage 4 Server Room Draft (시안)")]
        public static void RenderServerRoom()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Play 종료 후 실행하세요.");
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
                throw new System.InvalidOperationException("저장하지 않은 씬이 있습니다. 저장 후 실행하세요.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var workshop = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ModularMapRoot>(true)).First(m => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(m) == WorldModules.WorkshopPrefab);
            foreach (var other in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ModularMapRoot>(true))) other.gameObject.SetActive(false);
            System.IO.Directory.CreateDirectory(ServerFolder);

            var map = Build(scene, workshop, ServerRows, new Color(.80f, .85f, .89f), new Color(.52f, .58f, .64f), new Color(.71f, .83f, .92f), new Color(.36f, .53f, .70f));
            map.name = "Stage4ServerDraft";
            ServerDress(map);

            var camera = Camera.main; var view = new GameObject("Stage4View").transform;
            var fit = StageOneMap.Fit(camera, StageOneMap.Visible(map));
            view.SetPositionAndRotation(fit, camera.transform.rotation);
            // The first frame after opening the scene in batch mode comes out with wrong lights: shoot it twice.
            for (int i = 0; i < 2; i++) StageOneMap.Photo(camera, view, $"{ServerFolder}/서버실 맵 전체.png");
            // Closer views: the camera slid towards a cell and in along its own forward, same angle.
            var center = map.floorGroup.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; }).center;
            float near = Vector3.Distance(fit, center) * .35f;
            foreach (var (col, row, name) in new[] { (4, 3, "왼쪽"), (11, 5, "오른쪽") })
            {
                var target = map.CellPosition(new GridCell(Left + col, ServerRows.Length - 1 - row));
                view.position = fit + (target - center) + view.forward * near;
                StageOneMap.Photo(camera, view, $"{ServerFolder}/서버실 맵 가까이 {name}.png");
            }
            Debug.Log($"[StageFourMapDrafts] 서버실: floor {map.floorCells.Count}, road {map.roadCells.Count}, route {map.routes[0].path.Count}");
            Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(map.gameObject);
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
        }

        static void ServerDress(ModularMapRoot map)
        {
            var art = map.transform.Find("Stage4_Art");
            float unit = map.cellSize * map.transform.lossyScale.x;
            float top = map.floorGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            float roadTop = map.roadGroup.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
            var road = new HashSet<GridCell>(map.roadCells);
            var face = Quaternion.LookRotation(Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up));
            Vector3 right = map.transform.right, forward = map.transform.forward;

            // Raised-floor seams: a thin line just inside each floor tile's border (two lines read as one seam between tiles).
            foreach (var cell in map.floorCells.Where(c => !road.Contains(c)))
            {
                var c = map.CellPosition(cell); c.y = top + .002f * unit;
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(art, c + right * (s * .47f * unit), new Vector3(.012f, .004f, .96f) * unit, "Seam", map.transform.rotation);
                    Box(art, c + forward * (s * .47f * unit), new Vector3(.96f, .004f, .012f) * unit, "Seam", map.transform.rotation);
                }
            }

            // Two cables along the tray road, gate to core.
            var route = map.routes[0];
            var points = new List<GridCell> { route.start }; foreach (var p in route.path) if (!points[points.Count - 1].Equals(p)) points.Add(p);
            if (!points[points.Count - 1].Equals(map.baseCell)) points.Add(map.baseCell);
            var centres = points.Select(p => { var c = map.CellPosition(p); c.y = roadTop + .006f * unit; return c; }).ToList();
            Vector3 Side(int i) => Vector3.Cross(Vector3.up, (centres[i + 1] - centres[i]).normalized);
            foreach (float s in new[] { -.24f, .24f })
            {
                // Each cable offset from the centre line, mitred at the turns so the two lines stay parallel.
                var line = centres.Select((c, i) =>
                {
                    Vector3 n1 = Side(Mathf.Max(0, i - 1)), n2 = Side(Mathf.Min(centres.Count - 2, i));
                    return c + (n1 + n2) * (s * unit / (1 + Vector3.Dot(n1, n2)));
                }).ToList();
                for (int i = 0; i + 1 < line.Count; i++)
                    Box(art, (line[i] + line[i + 1]) * .5f, new Vector3(.035f, .012f, Vector3.Distance(line[i], line[i + 1]) / unit + .035f) * unit, "CableBlue", Quaternion.LookRotation(line[i + 1] - line[i]));
            }

            // The gate: ErrorGate swapped for a dark rack-corridor door across the road's first step.
            var gate = art.Cast<Transform>().First(t => t.name.StartsWith("ErrorGate"));
            var back = (map.CellPosition(route.start) - map.CellPosition(route.path.Count > 0 ? route.path[0] : map.baseCell)).normalized;
            var doorAt = map.CellPosition(route.start) + back * unit * .45f; doorAt.y = top;
            Object.DestroyImmediate(gate.gameObject);
            Door(art, doorAt, Quaternion.LookRotation(-back), unit);

            // Props. Off the road beside a cell as the drafts' props (the wide road reaches into the cells next to it).
            for (int r = 0; r < ServerRows.Length; r++)
                for (int c = 0; c < ServerRows[r].Length; c++)
                {
                    char k = ServerRows[r][c]; if ("rQFMDC".IndexOf(k) < 0) continue;
                    var cell = new GridCell(Left + c, ServerRows.Length - 1 - r);
                    var at = map.CellPosition(cell); at.y = top;
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        if (road.Contains(new GridCell(cell.x + dx, cell.z + dz))) at -= (map.CellPosition(new GridCell(cell.x + dx, cell.z + dz)) - map.CellPosition(cell)) * .22f;
                    switch (k)
                    {
                        case 'r': Rack(art, at, face, unit, cell.z == 0 ? .5f : .75f, cell.x); break;
                        case 'Q': PacketTray(art, at, face, unit, cell.x); break;
                        case 'F': Firewall(art, at, face, unit); break;
                        case 'M': Monitor(art, at, face, unit); break;
                        case 'D': Disks(art, at, face, unit); break;
                        case 'C': SwitchTree(art, at, face, unit); break;
                    }
                }
        }

        // A rack: white body, dark grille with thin light slats facing the camera, three small status lights top right.
        static void Rack(Transform art, Vector3 at, Quaternion face, float unit, float h, int seed)
        {
            Vector3 P(float x, float y, float z) => at + face * new Vector3(x, y, z) * unit;
            Box(art, P(0, h * .5f, 0), new Vector3(.78f, h, .7f) * unit, "ServerWhite", face);
            Box(art, P(0, h + .015f, 0), new Vector3(.8f, .03f, .72f) * unit, "ServerGrey", face);
            Box(art, P(0, h * .47f, -.355f), new Vector3(.6f, h * .78f, .02f) * unit, "ServerDark", face);
            for (float y = h * .16f; y < h * .76f; y += .1f) Box(art, P(0, y, -.37f), new Vector3(.5f, .018f, .01f) * unit, "ServerGrey", face);
            for (int i = 0; i < 3; i++) Box(art, P(.2f - i * .08f, h * .8f, -.37f), new Vector3(.065f, .045f, .01f) * unit, (i + seed) % 3 == 0 ? "Amber" : "CableTray", face);
        }
        // One cell of the packet queue: a low grey tray, two white packets with a label each, waiting in a row.
        static void PacketTray(Transform art, Vector3 at, Quaternion face, float unit, int seed)
        {
            Vector3 P(float x, float y, float z) => at + face * new Vector3(x, y, z) * unit;
            Box(art, P(0, .04f, 0), new Vector3(1.0f, .08f, .5f) * unit, "ServerGrey", face);
            foreach (float x in new[] { -.25f, .25f })
            {
                Box(art, P(x, .2f, 0), new Vector3(.32f, .24f, .32f) * unit, "ServerWhite", face);
                Box(art, P(x, .22f, -.165f), new Vector3(.2f, .06f, .01f) * unit, (seed + (x > 0 ? 1 : 0)) % 2 == 0 ? "Amber" : "CableBlue", face);
            }
        }
        // The firewall: a low wall of bricks (thin dark joints) between two dark posts, an amber bar on top.
        static void Firewall(Transform art, Vector3 at, Quaternion face, float unit)
        {
            Vector3 P(float x, float y, float z) => at + face * new Vector3(x, y, z) * unit;
            Box(art, P(0, .25f, 0), new Vector3(.96f, .5f, .2f) * unit, "ServerGrey", face);
            foreach (float x in new[] { -.46f, .46f }) Box(art, P(x, .28f, 0), new Vector3(.08f, .56f, .24f) * unit, "ServerDark", face);
            Box(art, P(0, .52f, -.06f), new Vector3(.84f, .04f, .1f) * unit, "Amber", face);
            for (int row = 0; row < 3; row++)
            {
                float y = .14f + row * .14f; Box(art, P(0, y, -.105f), new Vector3(.84f, .014f, .01f) * unit, "ServerDark", face);
                for (float x = row % 2 == 0 ? -.21f : -.35f; x < .4f; x += .28f) Box(art, P(x, y - .07f, -.105f), new Vector3(.014f, .14f, .01f) * unit, "ServerDark", face);
            }
        }
        // The monitoring screen (team board): a small console, a dark screen with four columns of cards.
        static void Monitor(Transform art, Vector3 at, Quaternion face, float unit)
        {
            Vector3 P(float x, float y, float z) => at + face * new Vector3(x, y, z) * unit;
            Box(art, P(0, .14f, .1f), new Vector3(.8f, .28f, .4f) * unit, "ServerWhite", face);
            Box(art, P(0, .4f, .18f), new Vector3(.06f, .28f, .06f) * unit, "ServerGrey", face);
            Box(art, P(0, .72f, .18f), new Vector3(.92f, .52f, .05f) * unit, "ServerDark", face);
            Box(art, P(0, .72f, .15f), new Vector3(.84f, .44f, .01f) * unit, "ScreenBlue", face);
            for (int col = 0; col < 4; col++)
            {
                float x = -.3f + col * .2f; Box(art, P(x, .88f, .14f), new Vector3(.16f, .04f, .01f) * unit, col % 2 == 0 ? "Amber" : "CableTray", face);
                for (int row = 0; row < 3 - col % 2; row++) Box(art, P(x, .79f - row * .1f, .14f), new Vector3(.15f, .07f, .01f) * unit, "ServerGrey", face);
            }
        }
        // The disk pile (stack): platters on a spindle, the top one's hub amber.
        static void Disks(Transform art, Vector3 at, Quaternion face, float unit)
        {
            Cylinder(art, at + Vector3.up * .03f * unit, new Vector3(.82f, .03f, .82f) * unit, "ServerGrey");
            for (int i = 0; i < 6; i++) Cylinder(art, at + Vector3.up * (.1f + i * .085f) * unit, new Vector3(.68f, .03f, .68f) * unit, i % 2 == 0 ? "ServerWhite" : "DiskSilver");
            Cylinder(art, at + Vector3.up * .36f * unit, new Vector3(.06f, .3f, .06f) * unit, "ServerDark");
            Cylinder(art, at + Vector3.up * .55f * unit, new Vector3(.2f, .012f, .2f) * unit, "Amber");
        }
        // The switch tree: one root switch, two, then four, joined by cables lying low, branching towards the camera.
        static void SwitchTree(Transform art, Vector3 at, Quaternion face, float unit)
        {
            Vector3 P(float x, float z) => at + face * new Vector3(x, 0, z) * unit;
            var root = P(0, 0); var kids = new[] { P(-.8f, -.5f), P(.8f, -.5f) };
            for (int k = 0; k < 2; k++)
            {
                Cable(art, root, kids[k], unit);
                for (int l = 0; l < 2; l++) { var leaf = P((k == 0 ? -.8f : .8f) + (l == 0 ? -.4f : .4f), -1.05f); Cable(art, kids[k], leaf, unit); Switch(art, leaf, face, unit, .3f); }
                Switch(art, kids[k], face, unit, .38f);
            }
            Switch(art, root, face, unit, .5f);
        }
        static void Cable(Transform art, Vector3 a, Vector3 b, float unit) =>
            Box(art, (a + b) * .5f + Vector3.up * .05f * unit, new Vector3(.06f, .04f, Vector3.Distance(a, b) / unit) * unit, "CableBlue", Quaternion.LookRotation(b - a));
        static void Switch(Transform art, Vector3 at, Quaternion face, float unit, float w)
        {
            Vector3 P(float x, float y, float z) => at + face * new Vector3(x, y, z) * unit;
            Box(art, P(0, .1f, 0), new Vector3(w, .2f, w * .6f) * unit, "ServerWhite", face);
            Box(art, P(-w * .1f, .1f, -w * .3f - .006f), new Vector3(w * .6f, .04f, .01f) * unit, "ServerDark", face);
            Box(art, P(w * .36f, .1f, -w * .3f - .006f), new Vector3(.05f, .04f, .01f) * unit, "Amber", face);
        }
        // The gate: two dark rack pillars either side of the road, a lintel with an amber bar, a dark corridor behind.
        static void Door(Transform art, Vector3 at, Quaternion look, float unit)
        {
            Vector3 P(float x, float y, float z) => at + look * new Vector3(x, y, z) * unit;
            foreach (float x in new[] { -.68f, .68f })
            {
                Box(art, P(x, .45f, 0), new Vector3(.3f, .9f, .45f) * unit, "RackGrey", look);
                for (float y = .2f; y < .8f; y += .12f) Box(art, P(x, y, .23f), new Vector3(.2f, .02f, .01f) * unit, "ServerDark", look);
                Box(art, P(x, .82f, .23f), new Vector3(.06f, .04f, .01f) * unit, "Amber", look);
            }
            Box(art, P(0, .96f, 0), new Vector3(1.66f, .13f, .47f) * unit, "RackGrey", look);
            Box(art, P(0, .96f, .24f), new Vector3(.6f, .04f, .01f) * unit, "Amber", look);
            Box(art, P(0, .45f, -.2f), new Vector3(1.06f, .9f, .04f) * unit, "Void", look);
        }
    }
}

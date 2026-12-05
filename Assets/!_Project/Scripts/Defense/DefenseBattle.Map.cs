using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense
{
    public sealed partial class DefenseBattle
    {
        Pose workshopView; bool workshopViewKnown;
        // Stage 1 plays on a short road, Stage 3 on its factory (the workshop's cells and road), Stage 4 on its server room map and
        // Stage 2 on the workshop (play feedback: the workshop was too big for the first lessons). Only one map is active, so routes, tiles and props (DefenseRoute.Map) come from it; the camera and the
        // core's glitch follow.
        // The core model of the map in use (the core bar stands over it) and the camera that shows it.
        public Transform CoreModel { get; private set; }
        // The spawn gate's and the core's renderers: the road focus stops at their edge instead of lighting them.
        Renderer[][] routeEnds = System.Array.Empty<Renderer[]>();
        Transform errorGate;
        Renderer[] coreRenderers;
        // How far the lit road runs on into the core's model, to its entrance (the user: '코어는 입구 정도까지').
        const float CoreReach = 1.2f;
        // A road part cut back along its length to the model's edge where they overlap on the ground, less reach (world units).
        static Bounds OffModel(Bounds part, Renderer[] model, float reach = 0)
        {
            Bounds? hull = null;
            foreach (var r in model) if (r && r.enabled && r.gameObject.activeInHierarchy) { if (hull is Bounds h) { h.Encapsulate(r.bounds); hull = h; } else hull = r.bounds; }
            if (!(hull is Bounds m) || m.max.x <= part.min.x || m.min.x >= part.max.x || m.max.z <= part.min.z || m.min.z >= part.max.z) return part;
            Vector3 min = part.min, max = part.max;
            if (part.size.x >= part.size.z) { if (m.center.x < part.center.x) min.x = Mathf.Min(max.x, m.max.x - reach); else max.x = Mathf.Max(min.x, m.min.x + reach); }
            else { if (m.center.z < part.center.z) min.z = Mathf.Min(max.z, m.max.z - reach); else max.z = Mathf.Max(min.z, m.min.z + reach); }
            part.SetMinMax(min, max);
            return part;
        }
        void UseStageMap(int selectedStage)
        {
            if (!stageOneMap || !workshopMap || !stageOneView) return;
            if (!workshopViewKnown) { workshopView = new Pose(battleCamera.transform.position, battleCamera.transform.rotation); workshopViewKnown = true; }
            var map = MapFor(selectedStage);
            foreach (var each in new[] { stageOneMap, workshopMap, stageThreeMap, stageFourMap }) if (each) each.gameObject.SetActive(each == map);
            var spot = map == stageOneMap ? stageOneView : map == stageFourMap ? stageFourView : null;
            var view = spot ? new Pose(spot.position, spot.rotation) : workshopView;
            // Stage 2 starts two wheel notches in and nudged as the user framed its first wave (2026-12-05, '1웨이브 디폴트
            // 카메라구도 이렇게해'): the pan read off the live camera. Stage 4 likewise, two notches in and nudged as the user framed
            // it (2026-12-05, '카메라구도는 2번째 사진기준으로': the live camera at (10.559, 21.291, -13.019)).
            // Stage 3 two notches in, its centre where it was (2026-12-05, '3스테이지 카메라 디폴트구도를 사진처럼 만들어': the map
            // 78% of the screen's width in the photo, 60% at home).
            bool stageTwo = selectedStage == 2 && map == workshopMap, stageFour = map == stageFourMap;
            var nudge = stageTwo ? new Vector3(-.201f, 0, -.783f) : stageFour ? new Vector3(-.379f, 0, -.28f) : Vector3.zero;
            selectionCamera.SetHome(view.position + nudge, view.rotation, map == stageOneMap || stageTwo || map == stageThreeMap || stageFour ? 2 : 0);
            floorParts = null;
            CoreModel = map.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CodeBase");
            var gate = map.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ErrorGate");
            errorGate = gate;
            routeEnds = new[] { gate, CoreModel }.Where(t => t).Select(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
            coreRenderers = CoreModel ? routeEnds[routeEnds.Length - 1] : null;
            if (coreGlitch) coreGlitch.SetModel(CoreModel);
            StartCoroutine(CombineTiles(map));
        }
        // The map's own DeploymentArea, a trigger box placed over its floor and road tiles as the model is (the user: 'collider랑
        // 맵모델링을 똑같이 배치'; Tools/Develop/Fit Map Deployment Areas places it); without a map, 30 x 30 round the origin.
        static Bounds MapArea(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            var box = map ? map.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c => c.name == "DeploymentArea") : null;
            if (!box) return new Bounds(Vector3.zero, new Vector3(30, .1f, 30));
            var t = box.transform; // off the transform: a box just switched on with its map may not have its physics bounds yet
            return new Bounds(t.TransformPoint(box.center), Vector3.Scale(box.size, t.lossyScale));
        }
        // Stage 1 on its ㄷ road, Stage 3 on the factory and Stage 4 on the server room map (when built), the rest on the workshop.
        CodingGame.Art.MapPainter.ModularMapRoot MapFor(int selectedStage) =>
            selectedStage == 1 ? stageOneMap : selectedStage == 3 && stageThreeMap ? stageThreeMap
            : selectedStage == 4 && stageFourMap && stageFourView ? stageFourMap : workshopMap;
        // 163: the floor and road tiles (about 250 renderers) drawn as a few combined meshes once they stop moving. Not marked
        // static in the scene, since the map's build animation raises and scales each tile when the map first shows.
        System.Collections.IEnumerator CombineTiles(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            yield return null; // the build animation starts in the map's Start
            var build = map.GetComponent<CodingGame.Art.MapPainter.MapBuildSequence>();
            while (build && build.IsAnimating) yield return null;
            foreach (var group in new[] { map.floorGroup, map.roadGroup })
                if (group && !group.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.isPartOfStaticBatch)) StaticBatchingUtility.Combine(group.gameObject);
            // Stage 3's factory props and Stage 4's server props likewise; the gate and the core keep moving.
            if (map == stageThreeMap || map == stageFourMap)
            {
                var parts = map.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.isPartOfStaticBatch && r.transform.parent.name.StartsWith(map == stageFourMap ? "Server_" : "Factory_"))
                    .Select(r => r.gameObject).ToArray();
                if (parts.Length > 0) StaticBatchingUtility.Combine(parts, map.gameObject);
            }
        }
        // The ground of the map, one square per floor or road cell (cells are centred on CellPosition).
        static IEnumerable<PlacementObstacle> MapTiles(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            if (!map) yield break;
            foreach (var cell in map.floorCells.Concat(map.roadCells))
            {
                Vector3 a = map.transform.TransformPoint(new Vector3((cell.x - .5f) * map.cellSize, 0, (cell.z - .5f) * map.cellSize));
                Vector3 b = map.transform.TransformPoint(new Vector3((cell.x + .5f) * map.cellSize, 0, (cell.z + .5f) * map.cellSize));
                yield return new PlacementObstacle { Min = new Point(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z)), Max = new Point(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)) };
            }
        }
        // Props the map carries besides its floor, road and backdrop (Stage01 Workshop's pots, books, base…): no robot on them
        // (planner). One footprint per prop: the floor outline of what it holds up to a robot's height (2026-12-05, '바닥을 기준으로';
        // the box round its renderers took in a turned prop's corners, a lamp's arm and a monitor's reach as if all stood on the floor).
        // Read once per map: stage 3's and 4's props are static-batched after their build (CombineTiles), their meshes merged.
        readonly Dictionary<CodingGame.Art.MapPainter.ModularMapRoot, PlacementObstacle[]> propFootprints = new();
        PlacementObstacle[] MapProps(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            if (!map) return System.Array.Empty<PlacementObstacle>();
            if (propFootprints.TryGetValue(map, out var known)) return known;
            var found = new List<PlacementObstacle>();
            float floor = map.transform.position.y;
            foreach (var group in PropGroups(map))
                foreach (Transform prop in group)
                {
                    var parts = prop.GetComponentsInChildren<Renderer>();
                    if (parts.Length == 0) continue;
                    var points = new List<Point>();
                    foreach (var part in parts)
                    {
                        var mesh = part is MeshRenderer && !part.isPartOfStaticBatch && part.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                        if (mesh && mesh.isReadable)
                        {
                            var toWorld = part.transform.localToWorldMatrix;
                            foreach (var v in mesh.vertices) { var p = toWorld.MultiplyPoint3x4(v); if (p.y - floor <= RobotHeight) points.Add(new Point(p.x, p.z)); }
                        }
                        else { var b = part.bounds; points.Add(new Point(b.min.x, b.min.z)); points.Add(new Point(b.max.x, b.min.z)); points.Add(new Point(b.min.x, b.max.z)); points.Add(new Point(b.max.x, b.max.z)); }
                    }
                    if (points.Count == 0) continue;
                    var hull = Hull(points);
                    found.Add(new PlacementObstacle { Min = new Point(hull.Min(p => p.X), hull.Min(p => p.Y)), Max = new Point(hull.Max(p => p.X), hull.Max(p => p.Y)), Hull = hull });
                }
            return propFootprints[map] = found.ToArray();
        }
        // The convex outline round the points (monotone chain), counter-clockwise.
        static Point[] Hull(List<Point> points)
        {
            points.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y));
            var hull = new List<Point>();
            static float Turn(Point o, Point a, Point b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[pass == 0 ? i : points.Count - 1 - i];
                    while (hull.Count >= start + 2 && Turn(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1);
            }
            return hull.Count >= 3 ? hull.ToArray() : points.ToArray();
        }
        // The map's groups of props: all but its floor, road and backdrop.
        static IEnumerable<Transform> PropGroups(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            if (!map) yield break;
            foreach (Transform group in map.transform)
                if (group != map.floorGroup && group != map.roadGroup && !group.GetComponent<CodingGame.Art.MapPainter.BlueprintBackdrop>()) yield return group;
        }
        // The same props' renderers one by one, for the boss's shot to keep clear of (DefenseSelectionCamera.FocusBoss): the
        // gate a boss comes out of is pillars, a panel and a screen round it, where one box round them all would hold the boss.
        // pieces (the low shot, 2026-12-04: '2스테이지 보스도 1스테이지 보스처럼 카메라 회전 다시 하도록 해줘'): each renderer's
        // mesh in its separate pieces (DefenseSelectionCamera.AddPieces): the gate's cream panels and red strips are one mesh
        // each over both pillars, and the box round either filled the doorway stage 2's boss stands in.
        static List<Bounds> ShotParts(CodingGame.Art.MapPainter.ModularMapRoot map, bool pieces = false)
        {
            var parts = new List<Bounds>();
            foreach (var group in PropGroups(map))
            {
                foreach (var part in group.GetComponentsInChildren<Renderer>())
                    if ((part is MeshRenderer || part is SkinnedMeshRenderer) && part.enabled)
                    { if (pieces) DefenseSelectionCamera.AddPieces(part, parts); else parts.Add(part.bounds); }
            }
            return parts;
        }
        // The map's floor and road cells as squares on the ground (x-z, as MapTiles), for the boss's shot to fill the screen
        // with the map rather than the grid round it (2026-12-03).
        static List<UnityEngine.Rect> ShotFloor(CodingGame.Art.MapPainter.ModularMapRoot map) =>
            MapTiles(map).Select(t => UnityEngine.Rect.MinMaxRect(t.Min.X, t.Min.Y, t.Max.X, t.Max.Y)).ToList();
    }
}

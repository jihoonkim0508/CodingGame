using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // patch.gg props on the workshop map (2026-11-30, adopted from the trial's PatchggTrial): Polyfork's laptop on the desk and
    // its graphite pencil in the lower-right memo (models, their flat colours and credits: Resources/Models/Stage01_Prop/Polyfork,
    // CREDITS.md at the repo root).
    // - The pencil stands in the memo's own pencil (its Orange renderer, switched off), fitted inside the memo's footprint, so the
    //   memo's placement obstacle (DefenseBattle.MapProps: the box round a prop's renderers, switched-off ones too) stays the same.
    // - The laptop is a prop of its own in the memo's group, so its box is a new obstacle. LaptopSpot is the spot
    //   ScreenTour.RunLaptopSpots found to cost the fewest placement cells (5 of the 1-unit grid, 136 -> 131 for a 0.45 body
    //   and 85 -> 80 for a 0.7 one), clear of the lessons' and checks' robots; the trial's spot cost 9.
    // - Stage 1's map (Stage1Map) carries the same memo, so its pencil too.
    // Rerunnable (the last ones come off first):
    //   Unity.exe -batchmode -nographics -projectPath . -executeMethod CodingGame.Defense.Editor.WorkshopProps.Build -quit
    public static class WorkshopProps
    {
        public const string Folder = "Assets/!_Project/Resources/Models/Stage01_Prop/Polyfork/";
        public const string Laptop = "Laptop (Polyfork)", Pencil = "Pencil (Polyfork)";
        // Map local, on the desk top, turned to the camera, ×9 as tried.
        public static readonly Vector3 LaptopSpot = new Vector3(16.66f, .025f, -6.41f); // the user's spot (2026-12-03), not the cheapest one
        public const float LaptopYaw = -163.229f, LaptopScale = 9;
        public static readonly Vector2 Memo = new Vector2(19.12f, -7.03f);

        public static void Build()
        {
            Edit(WorldModules.WorkshopPrefab, true);
            // Stage 1's map is a copy of the workshop props on its cells (StageOneMap.Build): the lower-right memo is one of them,
            // so it gets the same pencil; the laptop's cell is not one.
            Edit(WorldModules.StageOnePrefab, false);
            Debug.Log("[WorkshopProps] built");
        }
        static void Edit(string prefab, bool withLaptop)
        {
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var map = root.GetComponent<ModularMapRoot>();
                foreach (var old in root.GetComponentsInChildren<Transform>(true).Where(t => t && (t.name == Laptop || t.name == Pencil)).ToArray())
                    if (old) Object.DestroyImmediate(old.gameObject);
                var memo = Find(map.transform, "Notes", Memo);
                var oldPencil = memo.GetComponentsInChildren<Renderer>(true).Where(r => r.name == "Orange").ToArray();
                PlacePencil(memo, oldPencil);
                if (withLaptop)
                {
                    var laptop = Model("PG_Laptop", Laptop, memo.parent);
                    laptop.SetPositionAndRotation(map.transform.TransformPoint(LaptopSpot), map.transform.rotation * Quaternion.Euler(0, LaptopYaw, 0));
                    laptop.localScale = Vector3.one * LaptopScale / memo.parent.lossyScale.x;
                    Debug.Log($"[WorkshopProps] laptop at {LaptopSpot} (map), box {Box(laptop.GetComponentsInChildren<Renderer>()).size}");
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // The trial's fit: turned -15°, stretched along its length, at the old pencil's middle nudged toward the paper's edge,
        // then shrunk and pushed until it lies inside the memo's footprint.
        static void PlacePencil(Transform memo, Renderer[] old)
        {
            foreach (var r in old) r.enabled = true;
            var footprint = Box(memo.GetComponentsInChildren<Renderer>(true));
            var spot = Box(old).center;
            var pencil = Model("PG_GraphitePencil", Pencil, memo);
            pencil.rotation = memo.rotation * Quaternion.Euler(0, -15, 0);
            pencil.localScale = Vector3.Scale(new Vector3(8.3f, 16, 16), new Vector3(1 / memo.lossyScale.x, 1 / memo.lossyScale.y, 1 / memo.lossyScale.z));
            Vector3 Spot() => new Vector3(spot.x, memo.position.y, spot.z) + memo.rotation * Vector3.Scale(new Vector3(-.6f, .09f, 0), memo.lossyScale);
            pencil.position = Spot();
            var fits = Box(pencil.GetComponentsInChildren<Renderer>());
            float shrink = Mathf.Min(1, footprint.size.x / fits.size.x, footprint.size.z / fits.size.z);
            if (shrink < 1) { pencil.localScale *= shrink * .98f; pencil.position = Spot(); fits = Box(pencil.GetComponentsInChildren<Renderer>()); }
            pencil.position += new Vector3(Mathf.Clamp(fits.min.x, footprint.min.x, footprint.max.x) - fits.min.x + Mathf.Min(0, footprint.max.x - fits.max.x), 0,
                Mathf.Clamp(fits.min.z, footprint.min.z, footprint.max.z) - fits.min.z + Mathf.Min(0, footprint.max.z - fits.max.z));
            foreach (var r in old) r.enabled = false;
            var after = Box(memo.GetComponentsInChildren<Renderer>(true));
            Debug.Log($"[WorkshopProps] pencil in {memo.name} at {memo.localPosition}: scale {pencil.lossyScale.x:0.00} (shrunk {shrink:0.00}); " +
                $"memo box {footprint.center} {footprint.size} -> {after.center} {after.size}");
            if (Vector3.Distance(after.min, footprint.min) > .001f || Vector3.Distance(after.max, footprint.max) > .001f)
                throw new System.InvalidOperationException("the pencil changed the memo's placement obstacle");
        }
        static Transform Model(string file, string name, Transform parent)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + file + ".fbx"));
            model.name = name;
            model.transform.SetParent(parent, false);
            // As the rest of the battle maps (Optimize13 160): only robots and enemies cast shadows.
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return model.transform;
        }
        public static Bounds Box(IEnumerable<Renderer> renderers)
        {
            var all = renderers.ToArray(); var box = all[0].bounds;
            foreach (var r in all) box.Encapsulate(r.bounds);
            return box;
        }
        // The map's prop of that name nearest `near` (map local x, z); props are the children of the map's groups.
        public static Transform Find(Transform map, string name, Vector2 near) =>
            map.GetComponentsInChildren<Transform>(true).Where(t => t.name == name && t.parent && t.parent.parent == map)
                .OrderBy(t => Vector2.Distance(new Vector2(t.localPosition.x, t.localPosition.z), near)).FirstOrDefault();
    }
}

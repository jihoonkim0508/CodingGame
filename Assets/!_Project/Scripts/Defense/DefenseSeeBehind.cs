using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense
{
    // Robots drawn over the desk's props, and the props faded round them (2026-11-30; the user on a 1-1 screenshot of a melee
    // robot behind the sticky-note board: "소품 위에 로봇이 렌더되게 하고 소품을 흐림 처리로"; the study: Docs/소품_가림_해결_방법.md).
    // - A robot's parts mark stencil bit 4 where they are drawn: its Character Surface parts (body and ink outline) through a
    //   copy of their material with _SeeMark, its other parts (the bases) through an extra
    //   material slot drawing See Behind Mark right after them.
    // - The map's desk props (each child of its prop groups but the error gate and the core; never the floor, the road or the
    //   backdrop) draw with copies of their materials one step later (Geometry+10), where the stencil keeps them off a robot's
    //   pixels; their URP Unlit parts (the lamp's bulb, the monitor's screen) become flat Workshop Surface copies to do the same.
    // - Round a robot on screen behind a desk prop (a ray from the camera to its body passes a prop's box), the prop's pixels in
    //   front of it dither half away in a circle about the robot's size, faded in over 0.2 s and out again after (_SEE_BEHIND).
    //   The placement hologram gets the circle too; its own shader draws it over everything. The robot's box is taken once, when
    //   it is first seen, and follows its position, so the idle animation never flickers the fade.
    // Only what is drawn changes: the props keep their shadows and placement obstacles, the rules never see any of it. Disabled,
    // every material is back as it was (the screen tour's before shots).
    public sealed class DefenseSeeBehind : MonoBehaviour
    {
        const string CharacterSurface = "CodingGame/Art/Character Surface", WorkshopSurface = "CodingGame/Art/Workshop Surface";
        const int Mark = 4, MaxUnits = 8; // ponytail: the shader's arrays; past 8 robots behind props at once the rest get no circle
        const float FadeSeconds = .2f, Grow = 1.15f; // the circle's radius over the model's half-height (arms and weapons widen its box)
        static readonly int SeeUnits = Shader.PropertyToID("_SeeUnits"), SeeFades = Shader.PropertyToID("_SeeFades"), SeeCount = Shader.PropertyToID("_SeeCount");
        // box: round the model when first seen, its centre relative to root's position.
        sealed class Unit { public Transform root; public Bounds box; public Renderer[] parts; public Material[][] was; public float fade; public int seen; }

        DefenseBattle battle;
        DefensePlacementHologram hologram;
        ModularMapRoot map;
        readonly List<(Renderer r, Material[] was)> props = new List<(Renderer, Material[])>();
        readonly List<Renderer[]> propParts = new List<Renderer[]>(); // each desk prop's parts
        // The props' boxes stand still once the map is built: taken again when the map changes, while its build animation moves
        // the props (and the frame after), and when it is switched on or off.
        readonly List<Bounds> propBoxes = new List<Bounds>();
        Transform coreFor; MapBuildSequence build; bool boxesStale, wasBuilding, mapOn;
        readonly Dictionary<DefenseActorView, Unit> robots = new Dictionary<DefenseActorView, Unit>();
        readonly List<DefenseActorView> gone = new List<DefenseActorView>();
        readonly Unit ghost = new Unit();
        readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
        readonly Vector4[] circles = new Vector4[MaxUnits];
        readonly float[] fades = new float[MaxUnits];
        Material mark;
        Shader workshop;
        int frame;

        internal void Setup(DefenseBattle owner, DefensePlacementHologram placing) { battle = owner; hologram = placing; }

        void LateUpdate()
        {
            var camera = battle ? battle.BattleCamera : null;
            if (!camera) return;
            var core = battle.CoreModel;
            if (core != coreFor)
            {
                coreFor = core;
                var now = core ? core.GetComponentInParent<ModularMapRoot>() : null;
                if (now != map) { RestoreProps(); map = now; if (map) UseProps(); boxesStale = true; }
            }
            frame++;
            bool building = build && build.IsAnimating, on = map && map.gameObject.activeInHierarchy;
            if (boxesStale || building || wasBuilding || on != mapOn)
            {
                propBoxes.Clear();
                foreach (var parts in propParts) if (Around(parts) is Bounds box) propBoxes.Add(box);
                boxesStale = false; mapOn = on;
            }
            wasBuilding = building;
            int count = 0;
            float step = Time.unscaledDeltaTime / FadeSeconds; // fades while the battle is paused too
            if (battle.Simulation != null)
                foreach (var bot in battle.Simulation.Robots)
                {
                    var view = battle.RobotView(bot.Id);
                    if (!view) continue;
                    if (!robots.TryGetValue(view, out var unit)) robots[view] = unit = MarkRobot(view);
                    unit.seen = frame;
                    Circle(unit, camera, step, ref count);
                }
            gone.Clear(); foreach (var pair in robots) if (pair.Value.seen != frame) gone.Add(pair.Key);
            foreach (var view in gone) robots.Remove(view);
            var shown = hologram?.Shown;
            if (shown != ghost.root) { ghost.root = shown; ghost.fade = 0; if (shown) ghost.box = Box(shown, shown.GetComponentsInChildren<Renderer>()); }
            if (shown) Circle(ghost, camera, step, ref count);
            Shader.SetGlobalVectorArray(SeeUnits, circles);
            Shader.SetGlobalFloatArray(SeeFades, fades);
            Shader.SetGlobalFloat(SeeCount, count);
        }

        // The unit's fade one step toward whether it is on screen behind a desk prop, and its circle while it shows.
        void Circle(Unit unit, Camera camera, float step, ref int count)
        {
            var box = unit.box; box.center += unit.root.position;
            var seen = camera.WorldToViewportPoint(box.center);
            bool behind = seen.z > 0 && seen.x > -.2f && seen.x < 1.2f && seen.y > -.2f && seen.y < 1.2f && Behind(camera.transform.position, box);
            unit.fade = Mathf.MoveTowards(unit.fade, behind ? 1 : 0, step);
            if (unit.fade <= 0 || count == MaxUnits) return;
            circles[count] = new Vector4(box.center.x, box.center.y, box.center.z, box.extents.y * Grow);
            fades[count++] = unit.fade;
        }
        // The box round the parts that show, or null.
        static Bounds? Around(Renderer[] parts)
        {
            Bounds? around = null;
            foreach (var r in parts) if (r && r.enabled && r.gameObject.activeInHierarchy) { var b = around ?? r.bounds; b.Encapsulate(r.bounds); around = b; }
            return around;
        }
        // The box round the parts that show, its centre relative to root's position.
        static Bounds Box(Transform root, Renderer[] parts)
        {
            var box = Around(parts) ?? new Bounds(root.position, Vector3.one);
            box.center -= root.position;
            return box;
        }
        // Rays to the model's feet, legs, body and head, each in the middle and half way to either side (across the view), against
        // the box round each desk prop (its placement obstacle's box): a prop that might hide any of it.
        static readonly float[] Heights = { .12f, .35f, .65f, .9f };
        bool Behind(Vector3 eye, Bounds box)
        {
            var side = Vector3.Cross(Vector3.up, box.center - eye).normalized * Mathf.Min(box.extents.x, box.extents.z) * .5f;
            foreach (float up in Heights)
                for (int s = -1; s <= 1; s++)
                {
                    var point = new Vector3(box.center.x, box.min.y + box.size.y * up, box.center.z) + side * s;
                    var ray = new Ray(eye, point - eye); float reach = (point - eye).magnitude;
                    foreach (var b in propBoxes) if (b.IntersectRay(ray, out float d) && d < reach) return true;
                }
            return false;
        }

        // The robot's model (its renderers in the art shaders and URP Lit, as the placement hologram picks them) marked.
        Unit MarkRobot(DefenseActorView view)
        {
            if (!mark) mark = new Material(Resources.Load<Shader>("Effects/Robots/SeeBehindMark")) { name = "See behind mark" };
            var parts = view.GetComponentsInChildren<Renderer>().Where(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && r.enabled && r.sharedMaterial &&
                !r.GetComponent<TMPro.TMP_Text>() && (r.sharedMaterial.shader.name == CharacterSurface || r.sharedMaterial.shader.name == "Universal Render Pipeline/Lit")).ToArray();
            var unit = new Unit { root = view.transform, box = Box(view.transform, parts), parts = parts, was = parts.Select(r => r.sharedMaterials).ToArray() };
            foreach (var r in parts)
                r.sharedMaterials = r.sharedMaterial.shader.name == CharacterSurface ? r.sharedMaterials.Select(RobotCopy).ToArray() : r.sharedMaterials.Append(mark).ToArray();
            return unit;
        }
        Material RobotCopy(Material m)
        {
            if (!m || m.shader.name != CharacterSurface) return m;
            if (copies.TryGetValue(m, out var copy)) return copy;
            copy = new Material(m) { name = m.name + " (on top)" };
            copy.SetFloat("_SeeMark", Mark);
            return copies[m] = copy;
        }

        void UseProps()
        {
            if (!workshop) workshop = Shader.Find(WorkshopSurface);
            build = map.GetComponent<MapBuildSequence>();
            foreach (Transform group in map.transform)
            {
                if (group == map.floorGroup || group == map.roadGroup || group.GetComponent<BlueprintBackdrop>()) continue;
                foreach (Transform prop in group)
                {
                    if (prop.name == "ErrorGate" || prop.name == "CodeBase") continue; // the gate and the core are no desk props
                    var parts = prop.GetComponentsInChildren<MeshRenderer>(true);
                    propParts.Add(parts);
                    foreach (var r in parts)
                    {
                        var was = r.sharedMaterials;
                        props.Add((r, was));
                        r.sharedMaterials = was.Select(PropCopy).ToArray();
                    }
                }
            }
        }
        Material PropCopy(Material m)
        {
            if (!m || !workshop) return m;
            if (copies.TryGetValue(m, out var copy)) return copy;
            bool flat = m.shader.name == "Universal Render Pipeline/Unlit";
            if (m.shader != workshop && !flat) return copies[m] = m; // another shader stays as it is
            copy = flat ? new Material(workshop) : new Material(m);
            copy.name = m.name + " (see behind)";
            if (flat)
            {
                copy.SetColor("_BaseColor", m.GetColor("_BaseColor")); copy.SetFloat("_Flat", 1);
                copy.SetShaderPassEnabled("ShadowCaster", false); // URP Unlit casts none
            }
            copy.renderQueue = (int)RenderQueue.Geometry + 10; // after the robots have marked their pixels
            copy.SetFloat("_SeeStencil", (float)CompareFunction.NotEqual);
            copy.EnableKeyword("_SEE_BEHIND");
            return copies[m] = copy;
        }

        void RestoreProps()
        {
            foreach (var (r, was) in props) if (r) r.sharedMaterials = was;
            props.Clear(); propParts.Clear(); build = null;
        }
        void OnDisable()
        {
            RestoreProps(); map = null; coreFor = null; // LateUpdate looks the map up again
            foreach (var pair in robots)
                for (int i = 0; i < pair.Value.parts.Length; i++) if (pair.Value.parts[i]) pair.Value.parts[i].sharedMaterials = pair.Value.was[i];
            robots.Clear(); ghost.fade = 0;
            Shader.SetGlobalFloat(SeeCount, 0);
        }
        void OnDestroy()
        {
            foreach (var pair in copies) if (pair.Value != pair.Key) Destroy(pair.Value); // the rest are the assets themselves
            if (mark) Destroy(mark);
        }
    }
}

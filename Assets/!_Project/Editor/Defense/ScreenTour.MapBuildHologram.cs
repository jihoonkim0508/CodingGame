using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CodingGame.Art.MapPainter;
using UnityEditor;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    // 시안 only (2026-12-02, '홀로그램 에셋 활용해서 생성되는것도 시안으로'): the map's build with each prop, the gate and the core
    // first drawn as the placement hologram (Resources/Effects/Robots/PlacementHologram, patch.gg's CC0 Basic Hologram) and
    // then turning solid, in the build's own order. Nothing of it is in the game: this Editor code plays it over the real
    // build while a clip is recorded. Batchmode without -nographics:
    //   Unity.exe -batchmode -projectPath . -executeMethod CodingGame.Defense.Editor.ScreenTour.RunMapBuildHologram -logFile hologram.log
    // TestResults/Editor/mapbuild-hologram/hologram-<look>.mp4, Stage 1's map.
    public static partial class ScreenTour
    {
        // Solidify: the hologram rises in with the build's motion, stands, turns solid. Scan: a line builds the hologram up
        // from the ground, then it turns solid. Flicker: the hologram flickers on like a bad signal, steadies, turns solid.
        enum HologramLook { Solidify, Scan, Flicker }

        public static void RunMapBuildHologram() => Start("TestResults/Editor/mapbuild-hologram", HologramClips());
        static IEnumerator HologramClips()
        {
            // The Editor draws a shader still compiling in flat cyan: the holograms' first frames were that.
            ShaderUtil.allowAsyncCompilation = false;
            yield return MapBuildClip(1, null, null); // the scene's shaders compiled
            foreach (HologramLook look in System.Enum.GetValues(typeof(HologramLook)))
                yield return MapBuildClip(1, "hologram-" + look, build => new HologramBuild(build, look));
        }

        // Plays over the build: the floor and the road as the game has them (in their own seconds), the props on this clock.
        sealed class HologramBuild
        {
            sealed class Part { public Renderer renderer; public bool enabled; public Material[] solid, hologram, shown; }
            sealed class Prop { public Transform root; public Vector3 position, scale; public float start, bottom, top; public List<Part> parts = new List<Part>(); public bool made; }
            // Seconds: the props left to right from where the game brings them in, the gate, the core; each a hologram this long.
            const float PropStart = 2.1f, Sweep = 1f, GateStart = 3.3f, CoreStart = 3.8f, Lasts = .8f, End = 4.7f, Rise = .3f, FlickerFor = .5f;
            readonly MapBuildSequence build; readonly HologramLook look; readonly float applied;
            readonly List<Prop> props = new List<Prop>();
            readonly List<Material> made = new List<Material>();
            readonly Material hologram = Resources.Load<Material>("Effects/Robots/PlacementHologram");
            readonly Shader scan = AssetDatabase.LoadAssetAtPath<Shader>("Assets/!_Project/Editor/Defense/MapBuildHologramScan.shader");
            float elapsed = -1;

            public HologramBuild(MapBuildSequence sequence, HologramLook chosen)
            {
                build = sequence; look = chosen; applied = build.duration; build.duration = End; // the build ends when the core is solid
                var map = build.GetComponent<ModularMapRoot>();
                build.SamplePreview(1); // everything where it stands
                var byRoot = new Dictionary<Transform, Prop>();
                foreach (var renderer in map.GetComponentsInChildren<Renderer>(true))
                {
                    // The build's props (MapBuildPlayback): what a group of the map holds besides tiles.
                    if (renderer.GetComponentInParent<MapTileMarker>(true) || renderer.GetComponent<BlueprintBackdrop>()) continue;
                    var holder = renderer.transform;
                    while (holder != map.transform && holder.parent != map.transform && holder.parent.parent != map.transform) holder = holder.parent;
                    if (holder == map.transform || holder.parent == map.transform) continue;
                    if (!byRoot.TryGetValue(holder, out var prop))
                    {
                        byRoot[holder] = prop = new Prop { root = holder, position = holder.localPosition, scale = holder.localScale, bottom = float.MaxValue, top = float.MinValue };
                        props.Add(prop);
                    }
                    prop.parts.Add(new Part { renderer = renderer, enabled = renderer.enabled });
                    if (Model(renderer)) { prop.bottom = Mathf.Min(prop.bottom, renderer.bounds.min.y); prop.top = Mathf.Max(prop.top, renderer.bounds.max.y); }
                }
                float X(Prop p) => map.transform.InverseTransformPoint(p.root.position).x;
                float left = props.Min(X), right = props.Max(X);
                foreach (var prop in props)
                    prop.start = prop.root.name == "CodeBase" ? CoreStart : prop.root.name == "ErrorGate" ? GateStart : PropStart + Mathf.InverseLerp(left, right, X(prop)) * Sweep;
                build.SamplePreview(0);
                Application.onBeforeRender += Tick; // after the build's own sample of the frame
            }

            void Tick()
            {
                if (!build || !build.IsAnimating)
                {
                    Application.onBeforeRender -= Tick;
                    foreach (var prop in props) if (prop.made) foreach (var part in prop.parts) if (part.renderer) Show(part, part.solid, part.enabled);
                    foreach (var material in made) Object.Destroy(material);
                    if (build) build.duration = applied;
                    return;
                }
                if (GameFlow.Loading) return;
                elapsed = elapsed < 0 ? 0 : elapsed + Time.unscaledDeltaTime;
                build.SamplePreview(Mathf.Min(elapsed / applied, 1));
                foreach (var prop in props)
                {
                    float time = elapsed - prop.start;
                    if (time < 0) { foreach (var part in prop.parts) part.renderer.enabled = false; continue; }
                    if (!prop.made) Make(prop);
                    bool solid = time >= Lasts;
                    float risen = look == HologramLook.Solidify ? Mathf.SmoothStep(0, 1, time / Rise) : 1;
                    prop.root.localPosition = prop.position + Vector3.down * (build.riseHeight * (1 - risen));
                    prop.root.localScale = prop.scale * Mathf.Lerp(.85f, 1, risen);
                    // On more and more of the frames (thirtieths of a second) until it holds.
                    bool on = look != HologramLook.Flicker || time > FlickerFor ||
                        Mathf.Repeat(Mathf.Sin((Mathf.Floor(time * 30) + prop.start * 100) * 12.9898f) * 43758.5453f, 1) < time / FlickerFor;
                    foreach (var part in prop.parts)
                    {
                        if (solid) { Show(part, part.solid, part.enabled); continue; }
                        Show(part, part.hologram, part.enabled && part.hologram != null && on);
                        if (look == HologramLook.Scan && part.hologram != null)
                            foreach (var material in part.hologram) material.SetFloat("_BuildTop", Mathf.Lerp(prop.bottom, prop.top + .05f, time / (Lasts * .8f)));
                    }
                }
            }
            static void Show(Part part, Material[] materials, bool enabled)
            {
                if (materials != null && part.shown != materials) part.renderer.sharedMaterials = part.shown = materials;
                part.renderer.enabled = enabled;
            }
            // The prop's materials as they are when its turn comes, and a hologram for each on the parts that are its model.
            void Make(Prop prop)
            {
                prop.made = true;
                foreach (var part in prop.parts)
                {
                    part.solid = part.shown = part.renderer.sharedMaterials;
                    if (Model(part.renderer)) part.hologram = part.solid.Select(Carry).ToArray();
                }
            }
            // As DefensePlacementHologram picks a robot's model parts.
            static bool Model(Renderer r)
            {
                if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || !r.sharedMaterial || r.GetComponent<TMPro.TMP_Text>()) return false;
                var shader = r.sharedMaterial.shader.name;
                return shader.StartsWith("CodingGame/Art/") || shader == "Universal Render Pipeline/Lit";
            }
            // As DefensePlacementHologram.Carry: the hologram's cyan times the part's colour, its texture under it. Depth-tested
            // here (the placement hologram shows through props; a prop of the map must not).
            Material Carry(Material original)
            {
                var m = new Material(hologram);
                made.Add(m);
                if (look == HologramLook.Scan) m.shader = scan;
                m.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
                if (!original) return m;
                var texture = original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : original.HasProperty("_MainTex") ? original.GetTexture("_MainTex") : null;
                if (texture) m.SetTexture("_BaseTexture", texture);
                var c = original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : Color.white; var tint = hologram.GetColor("_BaseColor");
                m.SetColor("_BaseColor", new Color(tint.r * c.r, tint.g * c.g, tint.b * c.b, tint.a));
                return m;
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense
{
    // The core's health in segments, a world object over the core of the map in use (2026-11-28: on the HUD it kept its size
    // on screen while the battle camera zoomed and panned). PR #21's frame and fill textures on one mesh turned to the battle
    // camera, about as wide as the core, so it stays on the core and zooms with the world. A hit shakes and swells it; the
    // segments it took fade through pale blue to the empty navy.
    public sealed class DefenseCoreHealthBar : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] Texture2D frameTexture, fillTexture;

        // World units: the HUD frame's 256x30 shape, its bottom middle this far over the core model's top.
        public const float Width = 4.2f, Height = Width * 30 / 256, AboveCore = .45f;
        const float ShakeSeconds = .45f, EnterSeconds = .35f;
        static readonly Color EmptyColor = new Color(.18f, .28f, .37f);
        static readonly Color TrailColor = new Color(.63f, .8f, .91f);
        static readonly Color SeparatorShade = new Color(.67f, .78f, .74f);
        readonly DefenseHealthTrail trail = new DefenseHealthTrail();
        int maxHealth = -1, health = -1;
        float trailHealth = -1, shake, entered;
        Transform placedModel, body, builtFor;
        CodingGame.Art.MapPainter.MapBuildSequence build;
        Vector3 coreTop;
        Mesh mesh;
        MeshRenderer shown;
        public Renderer Shown => shown;

        void Awake()
        {
            body = new GameObject("Bar", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            body.gameObject.layer = gameObject.layer; body.SetParent(transform, false);
            mesh = new Mesh { name = "Core health" };
            body.GetComponent<MeshFilter>().sharedMesh = mesh;
            shown = body.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Sprites/Default");
            // The fill a queue after the frame: the two stand at the same depth.
            shown.sharedMaterials = new[] { new Material(shader) { name = "Core health frame", mainTexture = frameTexture },
                new Material(shader) { name = "Core health fill", mainTexture = fillTexture, renderQueue = 3001 } };
            shown.shadowCastingMode = ShadowCastingMode.Off; shown.receiveShadows = false;
            shown.enabled = false;
        }

        void LateUpdate()
        {
            var model = battle ? battle.CoreModel : null; var camera = battle ? battle.BattleCamera : null;
            // Not before the core stands (2026-12-02: it hung over an empty map while the build animation brought the core in
            // last); then it grows in over the core.
            if (model != builtFor) { builtFor = model; build = model ? model.GetComponentInParent<CodingGame.Art.MapPainter.MapBuildSequence>() : null; }
            shown.enabled = model && camera && battle.Simulation != null && !(build && build.IsAnimating);
            if (!shown.enabled) { entered = 0; return; }
            entered = Mathf.MoveTowards(entered, 1, Time.unscaledDeltaTime / EnterSeconds);
            if (model != placedModel) { placedModel = model; coreTop = Top(model); }
            var facing = camera.transform.rotation;
            transform.SetPositionAndRotation(coreTop + Vector3.up * AboveCore + facing * Vector3.up * (Height * .5f), facing);
            var sim = battle.Simulation;
            int maximum = sim.Setup.BaseHealth, current = Mathf.Clamp(sim.BaseHealth, 0, maximum);
            float fading = trail.Step((float)current / maximum, Time.unscaledDeltaTime) * maximum;
            Shake();
            if (maxHealth != maximum || health != current || trailHealth != fading) { maxHealth = maximum; health = current; trailHealth = fading; Rebuild(); }
            if (battle.Tutorial && battle.Tutorial.HasSequence) battle.Tutorial.RegisterWorldTarget(TutorialKeys.CoreHealth, gameObject, shown.bounds);
        }

        // The top middle of the core model's meshes.
        static Vector3 Top(Transform model)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return model.position;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        void Shake()
        {
            if (trail.JustHit) shake = ShakeSeconds;
            shake = Mathf.Max(0, shake - Time.unscaledDeltaTime);
            float fade = shake / ShakeSeconds;
            body.localPosition = Vector3.right * (Mathf.Sin(shake * 70) * Width * 9 / 256 * fade);
            body.localScale = Vector3.one * ((1 + .14f * fade * fade) * Mathf.SmoothStep(0, 1, entered));
        }

        void OnDisable() { shake = 0; if (body) { body.localPosition = Vector3.zero; body.localScale = Vector3.one; } }
        void OnDestroy() { if (mesh) Destroy(mesh); if (shown) foreach (var m in shown.sharedMaterials) Destroy(m); }

        static readonly List<Vector3> vertices = new List<Vector3>();
        static readonly List<Color> colors = new List<Color>();
        static readonly List<Vector2> uvs = new List<Vector2>();
        static readonly List<int> frame = new List<int>(), fill = new List<int>();
        void Rebuild()
        {
            vertices.Clear(); colors.Clear(); uvs.Clear(); frame.Clear(); fill.Clear();
            Strip(frame, 0, 1, Color.white, Color.white);
            // Geometry and UVs share the frame's coordinates, so the end caps fit the rim.
            const float left = .018f, right = .983f, halfSeparator = .08f;
            Color previousTint = default;
            float previousEnd = left;
            for (int i = 0; i < maxHealth; i++)
            {
                float start = Mathf.Lerp(left, right, (i + (i == 0 ? 0 : halfSeparator)) / maxHealth);
                float end = Mathf.Lerp(left, right, (i + 1 - (i == maxHealth - 1 ? 0 : halfSeparator)) / maxHealth);
                Color tint = i < health ? Color.white : Color.Lerp(EmptyColor, TrailColor, Mathf.Clamp01(trailHealth - i));

                // Shade the same fill across each seam, with no gap exposing the navy frame.
                if (i > 0)
                {
                    float middle = (previousEnd + start) * .5f;
                    Color seam = Color.Lerp(previousTint, tint, .5f) * SeparatorShade;
                    Strip(fill, previousEnd, middle, previousTint, seam);
                    Strip(fill, middle, start, seam, tint);
                }
                Strip(fill, start, end, tint, tint);
                previousTint = tint;
                previousEnd = end;
            }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2; mesh.SetTriangles(frame, 0); mesh.SetTriangles(fill, 1);
            mesh.RecalculateBounds();
        }

        // start/end: shares of the frame's width, left to right.
        static void Strip(List<int> triangles, float start, float end, Color startTint, Color endTint)
        {
            float xMin = (start - .5f) * Width, xMax = (end - .5f) * Width, y = Height * .5f;
            int vertex = vertices.Count;
            Add(xMin, -y, start, 0, startTint); Add(xMin, y, start, 1, startTint);
            Add(xMax, y, end, 1, endTint); Add(xMax, -y, end, 0, endTint);
            triangles.Add(vertex); triangles.Add(vertex + 1); triangles.Add(vertex + 2);
            triangles.Add(vertex + 2); triangles.Add(vertex + 3); triangles.Add(vertex);
        }
        static void Add(float x, float y, float u, float v, Color tint)
        {
            vertices.Add(new Vector3(x, y)); uvs.Add(new Vector2(u, v));
            colors.Add(QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint); // vertex colours are not converted
        }
    }
}

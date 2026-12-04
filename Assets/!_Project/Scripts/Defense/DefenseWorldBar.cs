using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense
{
    // A robot's health bar (and the tank's guard bar) in the world (2026-11-28): on the HUD's bar layer the robots' bars and
    // their '코드 없음' tags kept their size on screen while the battle camera zoomed, and the tag covered the bar. Sized in
    // world units and turned to the camera, the bar zooms with its robot and the tag (DefenseWorldTag) stands on it at any
    // zoom. One mesh with the HUD bar's look, its parts drawn in order: the dark track, the pale part the last hit took, the
    // fill. Enemies' bars too (2026-11-28): as UI they were placed before the camera moved and trailed their enemies in a pan.
    public sealed class DefenseWorldBar
    {
        public const float Aspect = .13f, Inset = .19f; // height to width, and the fill's inset in the track, as the HUD bars
        static readonly Color Track = new Color32(0x1B, 0x34, 0x45, 255), Fill = new Color32(0x64, 0xE6, 0xDA, 255), Lag = new Color(1, .93f, .8f);
        readonly Transform root;
        readonly Mesh mesh;
        readonly DefenseHealthTrail lag = new DefenseHealthTrail();
        (float ratio, float lag, Color fill, float width, float height) drawn;
        public float Height { get; private set; }
        public bool Shown => root.gameObject.activeSelf;

        public DefenseWorldBar(Transform owner, string name, bool onTop = true) { root = WorldShape.Make(owner, name, out mesh, onTop); }

        // The bar's bottom middle at `at`, width world units wide, turned as `facing` (the camera's rotation).
        public void Show(Vector3 at, Quaternion facing, float width, float health, float maximum, Color? fill = null, float thickness = 1)
        {
            if (!Shown) { lag.Reset(); root.gameObject.SetActive(true); }
            root.SetPositionAndRotation(at, facing); WorldShape.KeepWorldScale(root);
            Height = width * Aspect * thickness;
            float ratio = maximum > 0 ? Mathf.Clamp01(health / maximum) : 0;
            var now = (ratio, lag.Step(ratio, Time.unscaledDeltaTime), fill ?? Fill, width, Height);
            if (now == drawn) return;
            drawn = now;
            float x = width * .5f, e = Height * Inset, inside = width - 2 * e;
            WorldShape.Begin();
            WorldShape.Rounded(-x, x, 0, Height, Height * .5f, Track);
            WorldShape.Rounded(-x + e, -x + e + inside * now.Item2, e, Height - e, Height * .5f, Lag);
            WorldShape.Rounded(-x + e, -x + e + inside * ratio, e, Height - e, Height * .5f, now.Item3);
            WorldShape.End(mesh);
        }
        public void Hide() => root.gameObject.SetActive(false);
        public void Dispose() { if (mesh) Object.Destroy(mesh); } // its owner's OnDestroy: the mesh is no child of it
    }

    // The status tag over a robot ('코드 없음', '함수 끝', its name on the result screen): ink text on a paper chip with an ink
    // rim, as the HUD's tags were, in world units and turned to the camera.
    public sealed class DefenseWorldTag
    {
        // TextMeshPro's size (a tenth of a world unit an em); the chip's height for one line, padding included.
        public const float FontSize = 4.2f, ChipHeight = .77f;
        readonly Transform root;
        readonly Mesh chip;
        readonly TextMeshPro text;
        string shown;

        public DefenseWorldTag(Transform owner)
        {
            root = WorldShape.Make(owner, "Status tag", out chip);
            text = new GameObject("Status", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            text.gameObject.layer = root.gameObject.layer; text.transform.SetParent(root, false);
            if (UITheme.Bold) text.font = UITheme.Bold;
            text.fontSharedMaterial = OnTop(text.font.material); // over the props, as its chip
            text.fontSize = FontSize; text.fontStyle = FontStyles.Bold; text.color = UITheme.Ink;
            text.alignment = TextAlignmentOptions.Center; text.textWrappingMode = TextWrappingModes.NoWrap;
            root.gameObject.SetActive(false);
        }

        static Material onTop;
        // The font's material with the depth test off (TextMeshPro's shaders read it from unity_GUIZTestMode), one for every tag.
        static Material OnTop(Material font)
        {
            if (!onTop) { onTop = new Material(font) { name = font.name + " (on top)" }; onTop.SetFloat("unity_GUIZTestMode", (float)CompareFunction.Always); }
            return onTop;
        }

        // value null: no tag. Its bottom middle at `at`, turned as `facing`.
        public void Show(string value, Vector3 at, Quaternion facing)
        {
            root.gameObject.SetActive(value != null);
            if (value == null) return;
            root.SetPositionAndRotation(at, facing); WorldShape.KeepWorldScale(root);
            if (value == shown) return;
            shown = value; text.text = value;
            var size = text.GetPreferredValues(value);
            float width = size.x + ChipHeight * .9f, rim = ChipHeight * .07f; // the HUD tag's side padding, .73 em
            text.rectTransform.sizeDelta = size;
            text.transform.localPosition = new Vector3(0, ChipHeight * .5f, -.02f); // in front of the chip
            WorldShape.Begin();
            WorldShape.Rounded(-width * .5f, width * .5f, 0, ChipHeight, ChipHeight * .32f, UITheme.Ink);
            WorldShape.Rounded(-width * .5f + rim, width * .5f - rim, rim, ChipHeight - rim, ChipHeight * .32f - rim, UITheme.Paper);
            WorldShape.End(chip);
        }
        public void Dispose() { if (chip) Object.Destroy(chip); }
    }

    // Flat shapes for the bars and tags: one mesh per object, built in local units with vertex colours, drawn by Sprites/Default
    // (like the battle's other made-up world shapes) with no shadows.
    static class WorldShape
    {
        static Material onTopMaterial, plainMaterial;
        static readonly List<Vector3> points = new List<Vector3>();
        static readonly List<Color> colors = new List<Color>();
        static readonly List<int> triangles = new List<int>();

        // A child of owner at world scale, on its layer.
        public static Transform Make(Transform owner, string name, out Mesh mesh, bool onTop = true)
        {
            var made = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            made.layer = owner.gameObject.layer; made.transform.SetParent(owner, false);
            KeepWorldScale(made.transform);
            mesh = new Mesh { name = name };
            made.GetComponent<MeshFilter>().sharedMesh = mesh;
            // A robot's bar and tag draw over everything (2026-11-30): no desk prop hides them. Enemies' bars keep the depth
            // test ('몬스터는 하지마').
            if (!onTopMaterial) onTopMaterial = new Material(Resources.Load<Shader>("Effects/WorldShapeOnTop")) { name = "World bars (on top)" };
            if (!plainMaterial) plainMaterial = new Material(Shader.Find("Sprites/Default")) { name = "World bars" };
            var shown = made.GetComponent<MeshRenderer>(); shown.sharedMaterial = onTop ? onTopMaterial : plainMaterial;
            shown.shadowCastingMode = ShadowCastingMode.Off; shown.receiveShadows = false;
            return made.transform;
        }
        // At world scale under its owner, set again on every Show (2026-12-02): an owner that changes size after its bar was made
        // (a boss grows in from 8% of its size, DefenseBossAura; a healer swells 1.18x) blew the bar up with it, the boss's to
        // about 20 enemy bars wide.
        public static void KeepWorldScale(Transform shape)
        {
            var owner = shape.parent;
            if (!owner) return;
            var scale = Vector3.one / Mathf.Max(.01f, owner.lossyScale.x);
            if (!shape.localScale.Equals(scale)) shape.localScale = scale; // the owner's scale rarely changes, so most frames write nothing
        }
        public static void Begin() { points.Clear(); colors.Clear(); triangles.Clear(); }
        public static void End(Mesh mesh)
        {
            mesh.Clear(); mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
        }
        // A rectangle from x0..x1, y0..y1 with round corners, as a fan from its middle; later shapes draw over earlier ones.
        public static void Rounded(float x0, float x1, float y0, float y1, float radius, Color color)
        {
            float r = Mathf.Min(radius, (x1 - x0) * .5f, (y1 - y0) * .5f);
            if (r <= 0) return;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear; // vertex colours are not converted
            const int Steps = 6; // a corner's segments
            int middle = points.Count; points.Add(new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f)); colors.Add(color);
            for (int corner = 0; corner < 4; corner++) // from the bottom right, counter-clockwise
            {
                float cx = corner < 2 ? x1 - r : x0 + r, cy = corner == 1 || corner == 2 ? y1 - r : y0 + r;
                for (int i = 0; i <= Steps; i++)
                {
                    float a = (corner - 1 + i / (float)Steps) * Mathf.PI * .5f;
                    points.Add(new Vector3(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r)); colors.Add(color);
                }
            }
            int count = 4 * (Steps + 1);
            for (int i = 0; i < count; i++) { triangles.Add(middle); triangles.Add(middle + 1 + i); triangles.Add(middle + 1 + (i + 1) % count); }
        }
    }
}

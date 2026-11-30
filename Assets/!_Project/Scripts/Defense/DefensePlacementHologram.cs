using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CodingGame.Defense
{
    // The robot being placed or moved, standing over the placement marker as a hologram (2026-11-30, patch.gg's CC0 Basic
    // Hologram, Resources/Effects/Robots/PlacementHologram): its model only, facing the camera as a placed robot does, its
    // texture under the hologram's cyan, and warm red on a spot the rules refuse (where the range ring greys). It is only
    // drawn: no collider, no script, and the rules never see it.
    sealed class DefensePlacementHologram
    {
        static readonly Color Refused = new Color(.85f, .16f, .09f, .9f); // about as bright as the cyan on a white part
        sealed class Copy { public GameObject root; public Renderer[] parts; public Material[][] fits, refused; public bool? fitting; }
        readonly Dictionary<DefenseActorView, Copy> copies = new Dictionary<DefenseActorView, Copy>();
        Material look;
        Copy shown;
        // The copy while it shows (DefenseSeeBehind fades the desk props round it), else null.
        public Transform Shown => shown != null && shown.root && shown.root.activeSelf ? shown.root.transform : null;

        public void Show(DefenseActorView robot, Transform parent, Vector3 at, Vector3 camera, bool fits)
        {
            if (!robot) return;
            if (!copies.TryGetValue(robot, out var copy) || !copy.root) copies[robot] = copy = Make(robot, parent);
            if (copy == null) return;
            if (shown != copy) { Hide(); shown = copy; }
            var toward = camera - at; toward.y = 0;
            copy.root.transform.SetPositionAndRotation(at, toward.sqrMagnitude > .001f ? Quaternion.LookRotation(toward) : Quaternion.identity);
            if (copy.fitting != fits)
            {
                for (int i = 0; i < copy.parts.Length; i++) copy.parts[i].sharedMaterials = fits ? copy.fits[i] : copy.refused[i];
                copy.fitting = fits;
            }
            copy.root.SetActive(true);
        }
        public void Hide()
        {
            if (shown != null && shown.root) shown.root.SetActive(false);
            shown = null;
        }

        // The robot's prefab copied while inactive, so none of its scripts wake; its model's renderers kept (the rest off),
        // its scripts and colliders taken off, its animator left to play the idle pose.
        Copy Make(DefenseActorView robot, Transform parent)
        {
            if (!look) look = Resources.Load<Material>("Effects/Robots/PlacementHologram");
            if (!look) return null;
            var holder = new GameObject("Placement hologram (" + robot.name + ")");
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var model = Object.Instantiate(robot.gameObject, holder.transform, false);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity;
            var parts = model.GetComponentsInChildren<Renderer>(true).Where(r => Model(r, model.transform)).ToArray();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) if (!parts.Contains(r)) r.enabled = false;
            // Reversed: a component another one requires goes after it.
            foreach (var c in model.GetComponentsInChildren<Component>(true).Reverse())
                if (c is MonoBehaviour || c is Collider) Object.DestroyImmediate(c);
            foreach (var r in parts) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            return new Copy
            {
                root = holder, parts = parts,
                fits = parts.Select(r => r.sharedMaterials.Select(m => Carry(m, true)).ToArray()).ToArray(),
                refused = parts.Select(r => r.sharedMaterials.Select(m => Carry(m, false)).ToArray()).ToArray(),
            };
        }
        static bool Model(Renderer r, Transform root)
        {
            if (!(r is SkinnedMeshRenderer || r is MeshRenderer) || !r.enabled || !r.sharedMaterial || r.GetComponent<TMPro.TMP_Text>()) return false;
            for (var t = r.transform; t && t != root.parent; t = t.parent) if (!t.gameObject.activeSelf) return false;
            var shader = r.sharedMaterial.shader.name;
            return shader.StartsWith("CodingGame/Art/") || shader == "Universal Render Pipeline/Lit";
        }
        // The hologram carrying the part's own texture: on a free spot the hologram's cyan times the part's colour (the trial's
        // look); on a refused one plain warm red, since the parts' bluish colours would dull a red to grey.
        Material Carry(Material original, bool fits)
        {
            var m = new Material(look);
            if (!original) return m;
            var texture = original.HasProperty("_BaseMap") ? original.GetTexture("_BaseMap") : original.mainTexture;
            if (texture) m.SetTexture("_BaseTexture", texture);
            var c = original.HasProperty("_BaseColor") ? original.GetColor("_BaseColor") : Color.white; var tint = look.GetColor("_BaseColor");
            m.SetColor("_BaseColor", fits ? new Color(tint.r * c.r, tint.g * c.g, tint.b * c.b, tint.a) : Refused);
            return m;
        }
    }
}

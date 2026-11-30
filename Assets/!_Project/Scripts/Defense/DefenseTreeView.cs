using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Defense
{
    // The look of a tree legion (Enemy.Tree) node on its DefenseActorView, in the approved 자연물 design (시안/이진트리 모델링
    // 2차 자연물 and 3차 VFX; models from Art~/TreeLegion/tree_nature.py). In the simulation every node stands where the root
    // stands; here the root drags itself along the floor on its five roots and each node below it sits up on its branches:
    // depth d at HeightOf(d), spread left to right by its slot as the camera sees it (so the tree always reads as a tree on
    // screen), a quarter smaller per depth, swaying with the trunk's lean a little later the higher it sits. Each view draws
    // the branches to its own children: bark while the child lives, withered (grey, drooping, short) once it died, with a
    // puff of leaves that moment. The root is always as painted; a node that can be hit (no living children) glows yellow
    // in a soft halo, one with living children (1 / 2^k of a hit) is leaf green.
    // ponytail: hits, shots and death sparks still land at the root's feet (the simulation's position), not up on the branch.
    public sealed class DefenseTreeView : MonoBehaviour
    {
        // One design unit of tree_nature.py in world units: the trunk (1.44) three quarters of the ranged robot (2.86), as in
        // 시안 로봇과 크기 비교. SupportEnemies scales both models by it.
        public const float Unit = 1.5f;
        // The 시안's layout: the depth-2 balls 1.55 up, each depth .62 higher, the slots spread 4 wide; the depth-2 branches
        // leave the trunk's sides at shoulder height; the lean pivots on the front of the base.
        const float Width = 4 * Unit, FirstHeight = 1.55f * Unit, Step = .62f * Unit, Shoulder = 1.08f * Unit, ShoulderOut = .12f * Unit,
            Pivot = .3f * Unit, Ball = .33f * Unit, Lag = .05f;
        static readonly Color Leaf = new Color32(0x62, 0xc2, 0x5e, 255), Glow = new Color32(0xff, 0xd2, 0x3c, 255);
        static readonly Vector2 BarkCell = new Vector2(.125f, .125f); // TreePalette.png cell 0
        [SerializeField, Tooltip("뿌리를 끌 때 이는 돌먼지 (Defense/Effects/TankerDust 프리팹, SupportEnemies가 넣음)")] ParticleSystem dust;
        static Material branchMaterial, spriteMaterial, haloNearMaterial, haloFarMaterial, dustMaterial;
        static Mesh branchMesh, haloMesh;
        EnemyState node;
        double now;
        Vector3 rootAt;
        readonly Transform[] branches = new Transform[2];
        readonly bool[] withered = new bool[2];
        Renderer haloNear, haloFar;

        public static DefenseTreeView Of(DefenseActorView view) => view.TryGetComponent<DefenseTreeView>(out var tree) ? tree : view.gameObject.AddComponent<DefenseTreeView>();
        static float HeightOf(int depth) => FirstHeight + (depth - 2) * Step;
        static float ScaleOf(int depth) => depth <= 1 ? 1 : Mathf.Pow(.75f, depth - 2);
        // Where a node stands at rest, from where its root stands: right and away are the camera's, level. A depth-3 tree's
        // leaves arch into a crown (the inner two higher).
        static Vector3 Spot(TreeNode n, Vector3 root, Vector3 right, Vector3 away)
        {
            if (n.Parent == null) return root;
            float across = ((n.Slot + .5f) / (1 << (n.Depth - 1)) - .5f) * Width;
            float arch = n.Depth == 3 ? (n.Slot == 1 || n.Slot == 2 ? .1f : -.1f) * Unit : 0;
            return root + right * across + Vector3.up * (HeightOf(n.Depth) + arch) + away * (.04f * Unit * (n.Depth - 1));
        }

        // Called from DefenseActorView.SyncEnemy with where the simulation has it (every node rides at its root's feet, in
        // the battle or the code preview's arena): where the node stands (the root walks its own way, the others face the camera).
        public Vector3 Place(EnemyState enemy, double time, Vector3 feet, Quaternion viewRotation)
        {
            node = enemy; now = time;
            var n = enemy.Node;
            rootAt = feet;
            Track(n.Root, time);
            transform.localScale = Vector3.one * ScaleOf(n.Depth);
            var right = viewRotation * Vector3.right; right.y = 0; right = right.sqrMagnitude > 1e-6f ? right.normalized : Vector3.right;
            var away = Vector3.Cross(right, Vector3.up);
            var at = rootAt;
            if (n.Parent == null) DragRoot(n.Root, time);
            else
            {
                var drag = Lagged(n.Depth);
                at = Posed(Spot(n, rootAt, right, away), drag);
                transform.rotation = Turn(drag, walk) * Quaternion.LookRotation(-away); // the leaf faces look at the player
            }
            ShowHalo(n.Parent != null && n.Open, time);
            for (int side = 0; side < 2; side++)
            {
                var child = side == 0 ? n.Left : n.Right;
                if (child == null) continue;
                var from = n.Parent == null ? Posed(rootAt + Vector3.up * Shoulder + right * ((side == 0 ? -1 : 1) * ShoulderOut), Lagged(1)) : at;
                Branch(side, child, from, Posed(Spot(child.Node, rootAt, right, away), Lagged(child.Node.Depth)));
            }
            return at;
        }
        // The root as painted; a node glows yellow (HDR, so the battle's bloom catches it) with a gentle pulse while it can be
        // hit, leaf green while a child still lives. The foliage's palette cell is white, so this is its colour.
        public static Color Tint(EnemyState enemy, double time) => enemy.Node.Parent == null ? Color.white
            : enemy.Node.Open ? Glow * (1.35f + .1f * Mathf.Sin((float)time * 4)) : Leaf;

        // ---- The drag: the root hauls itself along the floor (T = 1.2 s). The lurch (u < .3) tips the trunk forward over the
        // front of its base, stretched a little, its front roots reaching out; the drag slides the body forward to catch up
        // while the lean eases back with a small overshoot, squashed a little at first, the front roots pulling back and the
        // rear ones scraping. It rolls a little to alternate sides each cycle and wobbles its heading. Visual only: the slide
        // ((g(u) - u) * speed * T) is bounded, so the view never drifts from the simulation. Still while blocked or stunned.
        const float Period = 1.2f;
        struct Drag { public float u, lean, roll, yaw, stretch, slide, reach, scrape; }
        static Drag DragAt(EnemyState root, double time, float weight)
        {
            float cycles = (float)(time / Period) + root.Id * .618f, u = Mathf.Repeat(cycles, 1);
            float g = u < .3f ? .15f * u / .3f : .15f + .85f * Ease((u - .3f) / .7f);
            return new Drag
            {
                u = u,
                slide = weight * (g - u) * root.Speed(time) * Period,
                lean = weight * (u < .3f ? 14 * Ease(u / .3f) : 14 * (1 - Ease((u - .3f) / .4f)) - 3 * Bump((u - .6f) / .4f)),
                stretch = 1 + weight * (u < .3f ? .03f * Mathf.Sin(Mathf.PI * u / .3f) : u < .6f ? -.03f * Mathf.Sin(Mathf.PI * (u - .3f) / .3f) : 0),
                reach = weight * (u < .3f ? 18 * Ease(u / .3f) : u < .55f ? Mathf.Lerp(18, -8, Ease((u - .3f) / .25f)) : -8 * (1 - Ease((u - .55f) / .45f))),
                scrape = weight * (u < .3f ? 0 : 2.5f * Mathf.Sin(12 * Mathf.PI * u) * Bump((u - .3f) / .7f)),
                roll = weight * 3 * Mathf.Sin(Mathf.PI * cycles),
                yaw = weight * 2 * Mathf.Sin(2 * Mathf.PI * cycles + 1),
            };
        }
        static float Ease(float x) => Mathf.SmoothStep(0, 1, x); // clamped to 0..1
        static float Bump(float x) { float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(x)); return s * s; }
        // Leaned (about the side axis), rolled (about the walk) and turned (about up), in a frame whose forward is `forward`.
        static Quaternion Turn(Drag d, Vector3 forward) =>
            Quaternion.AngleAxis(d.yaw, Vector3.up) * Quaternion.AngleAxis(d.roll, forward) * Quaternion.AngleAxis(d.lean, Vector3.Cross(Vector3.up, forward));
        // The drag as a node at this depth follows it: Lag later per depth below the root, so the crown sways.
        Drag Lagged(int depth) => DragAt(node.Node.Root, now - Lag * (depth - 1), weight);
        // A point of the tree at rest, moved with the trunk: turned about the front of the base, slid along the walk.
        Vector3 Posed(Vector3 p, Drag d)
        {
            var pivot = rootAt + walk * Pivot;
            return pivot + Turn(d, walk) * (p - pivot) + walk * d.slide;
        }

        // The walk's direction from the root's own steps (as DefenseActorView turns it), and how much of the drag shows: eased
        // in and out over a fifth of a second as the root starts and stops (blocked, stunned).
        Vector3 walk = Vector3.forward, lastRoot;
        double lastTime = double.NaN;
        float weight;
        void Track(EnemyState root, double time)
        {
            var step = rootAt - lastRoot; step.y = 0;
            if (!double.IsNaN(lastTime) && step.sqrMagnitude > 1e-8f) walk = step.normalized;
            float dt = double.IsNaN(lastTime) ? 1 : Mathf.Max(0, (float)(time - lastTime));
            weight = Mathf.MoveTowards(weight, root.BlockedBy == 0 && !root.Stunned(time) ? 1 : 0, dt * 5);
            lastRoot = rootAt; lastTime = time;
        }

        // The root's model (the trunk, its roots under it) posed in the actor's own frame, which faces the walk.
        struct RootLeg { public Transform bone; public Quaternion rest; public Vector3 axis; public float lift; public bool front; }
        Transform model;
        Vector3 modelPosition, modelScale;
        Quaternion modelRotation;
        RootLeg[] legs;
        float lastU = float.NaN;
        void DragRoot(EnemyState root, double time)
        {
            if (!model) Rig();
            var d = DragAt(root, time, weight);
            var turn = Turn(d, Vector3.forward);
            var pivot = Vector3.forward * Pivot;
            model.localRotation = turn * modelRotation;
            model.localPosition = pivot + turn * (modelPosition - pivot) + Vector3.forward * d.slide;
            float thin = 1 / Mathf.Sqrt(d.stretch);
            model.localScale = Vector3.Scale(modelScale, new Vector3(thin, d.stretch, thin));
            // Each root first keeps its tip on the floor as the trunk leans, then the front ones reach and the rest scrape.
            foreach (var leg in legs)
                leg.bone.localRotation = Quaternion.AngleAxis(-d.lean * leg.lift + (leg.front ? d.reach : d.scrape), leg.axis) * leg.rest;
            if (puffs)
            {
                float pace = actor.Pace; var main = puffs.main;
                if (main.simulationSpeed != pace) { main.simulationSpeed = pace; main = chips.main; main.simulationSpeed = pace; }
            }
            if (weight > .5f && (lastU < .3f || lastU > d.u) && d.u >= .3f) StoneDust(rootAt + walk * d.slide);
            lastU = d.u;
        }
        // Where each root leaves the trunk, which way raising its tip turns it, and how far it must turn to keep its tip down
        // per degree of lean (its tip's distance behind the pivot over its length).
        void Rig()
        {
            model = transform.Find("Model"); actor = GetComponent<DefenseActorView>();
            modelPosition = model.localPosition; modelRotation = model.localRotation; modelScale = model.localScale;
            var found = new List<RootLeg>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Leg")) continue;
                var hip = transform.InverseTransformPoint(t.position); hip.y = 0;
                var tip = hip * 4.6f; // tree_nature.py: a root leaves the trunk .12 out and runs out to .5-.62
                found.Add(new RootLeg
                {
                    bone = t, rest = t.localRotation, front = hip.normalized.z > .5f,
                    axis = t.parent.InverseTransformDirection(transform.TransformDirection(Vector3.Cross(hip.normalized, Vector3.up))),
                    lift = (Pivot - tip.z) / Mathf.Max(.01f, hip.magnitude * 3.6f),
                });
            }
            legs = found.ToArray();
        }

        // ---- Stone dust (돌먼지) as each drag starts: a low grey-beige puff behind and beside the base, spreading along the
        // floor, and three pebble chips tumbling out. The puffs reuse the tanker's footfall dust (its soft smoke texture).
        DefenseActorView actor;
        ParticleSystem puffs, chips;
        void StoneDust(Vector3 at)
        {
            if (!dust) return;
            if (!puffs)
            {
                puffs = Instantiate(dust, transform); chips = Chips();
                // Its own colour (the tanker's is brightened) and a short soft fade, so a puff low on the floor still shows.
                var look = puffs.GetComponent<ParticleSystemRenderer>();
                if (!dustMaterial)
                {
                    dustMaterial = new Material(look.sharedMaterial) { name = "Tree stone dust" };
                    dustMaterial.SetColor("_BaseColor", Color.white);
                    dustMaterial.SetFloat("_SoftParticlesFarFadeDistance", .15f); dustMaterial.SetVector("_SoftParticleFadeParams", new Vector4(0, 1 / .15f, 0, 0));
                }
                look.sharedMaterial = dustMaterial;
            }
            int count = Random.Range(5, 8);
            for (int i = 0; i < count; i++)
            {
                var dir = Quaternion.AngleAxis(Mathf.Lerp(-105, 105, (i + Random.value * .6f) / count), Vector3.up) * -walk;
                puffs.Emit(new ParticleSystem.EmitParams
                {
                    position = at + dir * (.38f * Unit) + Vector3.up * (.1f * Unit), velocity = dir * Random.Range(.45f, .85f) + Vector3.up * Random.Range(.04f, .16f),
                    startSize = Random.Range(.5f, .75f) * Unit, startLifetime = Random.Range(.8f, 1f), rotation = Random.Range(0f, 360f),
                    startColor = new Color32(0xb9, 0xb2, 0xa6, 140),
                }, 1);
            }
            for (int i = 0; i < 3; i++)
            {
                var dir = Quaternion.AngleAxis(Random.Range(-120f, 120f), Vector3.up) * -walk;
                chips.Emit(new ParticleSystem.EmitParams
                {
                    position = at + dir * (.4f * Unit) + Vector3.up * .05f, velocity = dir * Random.Range(.5f, 1f) + Vector3.up * Random.Range(1.6f, 2.2f),
                    startSize = Random.Range(.04f, .06f) * Unit, startLifetime = .5f, rotation = Random.Range(0f, 360f),
                    startColor = new Color32(0x8d, 0x86, 0x7c, 255),
                }, 1);
            }
        }
        // Small grey chips that fall back and sink below the floor (it hides them) as they fade.
        ParticleSystem Chips()
        {
            var go = new GameObject("Stone chips", typeof(ParticleSystem));
            go.layer = gameObject.layer; go.transform.SetParent(transform, false);
            var ps = go.GetComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startSpeed = 0; main.gravityModifier = 1; main.maxParticles = 30;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.rateOverTime = 0;
            var spin = ps.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-12, 12);
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
            var color = ps.colorOverLifetime; color.enabled = true; color.color = fade;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Sprites;
            ps.Play();
            return ps;
        }
        static Material Sprites => spriteMaterial ? spriteMaterial : spriteMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Tree particles" };

        // The soft yellow halo of a node that can be hit: two see-through shells round its ball, 1.3 and 1.75 times its size
        // (3차 VFX), breathing a little.
        void ShowHalo(bool shown, double time)
        {
            if (!shown) { if (haloNear) haloNear.enabled = haloFar.enabled = false; return; }
            if (!haloNear)
            {
                var view = GetComponent<DefenseActorView>();
                haloNear = view.Shell("Glow halo", PrimitiveType.Sphere, ref haloMesh, ref haloNearMaterial, new Color(1, .82f, .24f, .22f));
                haloFar = view.Shell("Glow halo (outer)", PrimitiveType.Sphere, ref haloMesh, ref haloFarMaterial, new Color(1, .82f, .24f, .08f));
            }
            haloNear.enabled = haloFar.enabled = true;
            float pulse = 1 + .05f * Mathf.Sin((float)time * 4);
            haloNear.transform.localScale = Vector3.one * (2 * 1.3f * Ball * pulse);
            haloFar.transform.localScale = Vector3.one * (2 * 1.75f * Ball * pulse);
        }

        // The branch from this node up to one child: tapered bark (the model's own toon material), or a withered grey one
        // once that child died.
        void Branch(int side, EnemyState child, Vector3 from, Vector3 to)
        {
            if (!branches[side])
            {
                var stick = new GameObject("Branch", typeof(MeshFilter), typeof(MeshRenderer));
                stick.layer = gameObject.layer; stick.transform.SetParent(transform, false);
                stick.GetComponent<MeshFilter>().sharedMesh = branchMesh ? branchMesh : branchMesh = Tube();
                if (!branchMaterial) branchMaterial = transform.Find("Model").GetComponentInChildren<Renderer>().sharedMaterial;
                stick.GetComponent<MeshRenderer>().sharedMaterial = branchMaterial;
                branches[side] = stick.transform;
            }
            if (!child.Active && !withered[side])
            {
                withered[side] = true;
                var grey = new MaterialPropertyBlock(); grey.SetFloat("_TextureSaturation", 0); grey.SetColor("_BaseColor", new Color(.95f, .92f, .88f));
                branches[side].GetComponent<Renderer>().SetPropertyBlock(grey);
                Leaves(to);
            }
            if (withered[side]) to = from + (to - from) * .45f + Vector3.down * (.3f * Unit); // drooping, half as long
            var span = to - from;
            float scale = Mathf.Max(.01f, transform.lossyScale.x);
            branches[side].SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, span));
            float thick = (withered[side] ? .06f : .1f) * Unit * ScaleOf(child.Node.Depth) / scale;
            branches[side].localScale = new Vector3(thick, span.magnitude / scale, thick);
        }
        // A round branch a unit long up +Y, radius 1 at its base tapering to .55 at its capped tip, all on the palette's bark
        // cell; its tangents carry the normals for the toon outline (CharacterSurface's smooth-normal outline).
        static Mesh Tube()
        {
            const int sides = 10; const float tip = .55f;
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            for (int ring = 0; ring < 2; ring++)
                for (int k = 0; k < sides; k++)
                {
                    float a = 2 * Mathf.PI * k / sides, r = ring == 0 ? 1 : tip;
                    vertices.Add(new Vector3(r * Mathf.Cos(a), ring, r * Mathf.Sin(a)));
                    normals.Add(new Vector3(Mathf.Cos(a), 1 - tip, Mathf.Sin(a)).normalized);
                }
            int top = vertices.Count; vertices.Add(Vector3.up); normals.Add(Vector3.up);
            for (int k = 0; k < sides; k++)
            {
                int a = k, b = (k + 1) % sides;
                triangles.AddRange(new[] { a, sides + a, sides + b, a, sides + b, b, top, sides + b, sides + a });
            }
            var mesh = new Mesh { name = "Tree branch" };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, new List<Vector2>(System.Linq.Enumerable.Repeat(BarkCell, vertices.Count)));
            mesh.SetTangents(normals.ConvertAll(n => new Vector4(n.x, n.y, n.z, 1)));
            mesh.RecalculateBounds();
            return mesh;
        }
        // A puff of green leaves where a node died, falling.
        void Leaves(Vector3 at)
        {
            var go = new GameObject("Leaves", typeof(ParticleSystem));
            go.layer = gameObject.layer; go.transform.position = at;
            var ps = go.GetComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.duration = .5f; main.loop = false; main.startLifetime = 1.1f; main.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(.08f, .16f); main.gravityModifier = .5f; main.stopAction = ParticleSystemStopAction.Destroy;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.45f, .8f, .35f), new Color(.8f, .95f, .5f));
            var emission = ps.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 16) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .2f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Sprites;
            ps.Play();
        }
    }
}

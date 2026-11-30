using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The look of a tree legion (Enemy.Tree) node on its DefenseActorView, in the approved 자연물 design (시안/이진트리 모델링
    // 2차 자연물 and 3차 VFX; models from Art~/TreeLegion/tree_nature.py). In the simulation every node stands where the root
    // stands; here the root glides through a patch of mud on its five roots (시안/이진트리 애니메이션 진흙 속 이동) and each node
    // below it sits up on its branches: depth d at HeightOf(d), spread along the trunk's side by its slot, a quarter smaller
    // per depth, the whole tree one rigid model that leans and turns with the trunk (a tree walking across the screen shows
    // its crown edge-on, as the 시안 does). Each view draws the branches to its own children: bark while the child lives,
    // withered (grey, drooping, short) once it died, with a puff of leaves that moment. The root is always as painted; a
    // node that can be hit (no living children) glows yellow in a soft halo, one with living children (1 / 2^k of a hit) is
    // leaf green.
    // ponytail: hits, shots and death sparks still land at the root's feet (the simulation's position), not up on the branch.
    public sealed class DefenseTreeView : MonoBehaviour
    {
        // One design unit of tree_nature.py in world units: the trunk (1.44, so 1.73 tall) three fifths of the ranged robot
        // (2.86), 80% of the 1.5 in 시안 로봇과 크기 비교 ('몬스터 크기를 80%로'). SupportEnemies scales both models by it (run
        // its Trees again after a change); every length here is in these units.
        public const float Unit = 1.2f;
        // The 시안's layout: the depth-2 balls 1.55 up, each depth .62 higher, the slots spread 4 wide; the depth-2 branches
        // leave the trunk's sides at shoulder height.
        const float Width = 4 * Unit, FirstHeight = 1.55f * Unit, Step = .62f * Unit, Shoulder = 1.08f * Unit, ShoulderOut = .12f * Unit,
            Ball = .33f * Unit;
        static readonly Color Leaf = new Color32(0x62, 0xc2, 0x5e, 255), Glow = new Color32(0xff, 0xd2, 0x3c, 255);
        static readonly Vector2 BarkCell = new Vector2(.125f, .125f), WhiteCell = new Vector2(.875f, .875f); // TreePalette.png cells 0 and 15
        [SerializeField, Tooltip("진흙 뒤로 이는 돌먼지 (Defense/Effects/TankerDust 프리팹, SupportEnemies가 넣음)")] ParticleSystem dust;
        static Material branchMaterial, spriteMaterial, haloNearMaterial, haloFarMaterial, dustMaterial, lineMaterial, trailMaterial;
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
        // Where a node sits at rest in its root's own frame (at the feet, facing the walk), as binary_tree_vfx.py's spot():
        // slots spread along the trunk's side, the left child on the tree's right, each depth a little further back; a
        // depth-3 tree's leaves arch into a crown (the inner two higher). The 시안's x is the tree's left, its y the back.
        static Vector3 Spot(TreeNode n)
        {
            if (n.Parent == null) return Vector3.zero;
            float across = ((n.Slot + .5f) / (1 << (n.Depth - 1)) - .5f) * Width;
            float arch = n.Depth == 3 ? (n.Slot == 1 || n.Slot == 2 ? .1f : -.1f) * Unit : 0;
            return new Vector3(-across, HeightOf(n.Depth) + arch, -.04f * Unit * (n.Depth - 1));
        }
        // Each tree's root view, so the nodes pose from the trunk's own pose (DefenseSimulation adds a root before its nodes,
        // so it is placed first each frame).
        static readonly Dictionary<EnemyState, DefenseTreeView> Roots = new Dictionary<EnemyState, DefenseTreeView>();
        void OnDisable() { if (node != null && Roots.TryGetValue(node, out var root) && root == this) Roots.Remove(node); }

        // Called from DefenseActorView.SyncEnemy, after it turned the root to its walk, with where the simulation has it (every
        // node rides at its root's feet, in the battle or the code preview's arena): where the node stands.
        public Vector3 Place(EnemyState enemy, double time, Vector3 feet)
        {
            node = enemy;
            var n = enemy.Node;
            transform.localScale = Vector3.one * ScaleOf(n.Depth);
            DefenseTreeView root = this;
            if (n.Parent == null) { Roots[enemy] = this; now = time; rootAt = feet; Track(enemy, time); Walk(time); }
            else if (!Roots.TryGetValue(n.Root, out root)) return feet;
            var at = n.Parent == null ? feet : root.Posed(Spot(n));
            if (n.Parent != null) transform.rotation = root.Pose;
            ShowHalo(n.Parent != null && n.Open, time);
            for (int side = 0; side < 2; side++)
            {
                var child = side == 0 ? n.Left : n.Right;
                if (child == null) continue;
                var from = n.Parent == null ? root.Posed(Vector3.up * Shoulder + Vector3.right * ((side == 0 ? 1 : -1) * ShoulderOut)) : at;
                Branch(side, child, from, root.Posed(Spot(child.Node)));
            }
            return at;
        }
        // The root as painted; a node glows yellow (HDR, so the battle's bloom catches it) with a gentle pulse while it can be
        // hit, leaf green while a child still lives. The foliage's palette cell is white, so this is its colour.
        public static Color Tint(EnemyState enemy, double time) => enemy.Node.Parent == null ? Color.white
            : enemy.Node.Open ? Glow * (1.35f + .1f * Mathf.Sin((float)time * 4)) : Leaf;

        // ---- The walk (T = 1.2 s): the simulation moves the root at a constant speed and the view stands exactly there. The
        // whole tree is one rigid piece, leaned Lean° forward and turned Yaw° left and right once a beat, both about the
        // trunk's centre on the floor, and sunk Sink so its base stays in the mud; only the five roots move, under the mud,
        // each swinging Swing° forward and back (never sideways) about its hip, diagonal pairs out of step like a trot.
        // Upright and still while blocked or stunned.
        const float Period = 1.2f, Lean = 10, Yaw = 9, Swing = 15, Sink = .04f * Unit;
        const float Road = .08f; // the road's top over the simulation's floor (as the battle's ground rings): the mud, trail and dust lie on it
        // tree_nature.py's roots Leg0..Leg4: how far each runs out along the floor, and its beat.
        static readonly float[] Reach = { .62f, .58f, .55f, .52f, .5f }, Phase = { 0, Mathf.PI, 0, Mathf.PI, Mathf.PI / 2 };
        float Beat => 2 * Mathf.PI * Mathf.Repeat((float)(now / Period) + node.Node.Root.Id * .618f, 1);
        float Yawed => -weight * Yaw * Mathf.Sin(Beat); // the 시안's +yaw turns toward the tree's left, Unity's toward its right
        // In the root's own frame: leaned (about its side axis), then turned (about up).
        Quaternion Turn => Quaternion.AngleAxis(Yawed, Vector3.up) * Quaternion.AngleAxis(weight * Lean, Vector3.right);
        // The trunk's pose in the world (the root actor as DefenseActorView turned it, then the walk), and a point given in the
        // root's frame moved with it: every part of the tree goes through these, so none ever parts from the trunk.
        Quaternion Pose => transform.rotation * Turn;
        Vector3 Posed(Vector3 local) => rootAt + Pose * local + Vector3.down * (weight * Sink);

        // How much of the walk shows: eased in and out over a fifth of a second as the root starts and stops (blocked, stunned).
        double lastTime = double.NaN;
        float weight;
        void Track(EnemyState root, double time)
        {
            float dt = double.IsNaN(lastTime) ? 1 : Mathf.Max(0, (float)(time - lastTime));
            weight = Mathf.MoveTowards(weight, root.BlockedBy == 0 && !root.Stunned(time) ? 1 : 0, dt * 5);
            lastTime = time;
        }

        // The root's model (the trunk, its roots under it) posed in the actor's own frame, which faces the walk.
        struct RootLeg { public Transform bone; public Quaternion rest; public Vector3 axis, hip, from, tip, turn; public float phase; }
        Transform model;
        Vector3 modelPosition;
        Quaternion modelRotation;
        RootLeg[] legs;
        void Walk(double time)
        {
            if (!model) Rig();
            var turn = Turn;
            model.localRotation = turn * modelRotation;
            model.localPosition = turn * modelPosition + Vector3.down * (weight * Sink);
            float beat = Beat;
            foreach (var leg in legs) leg.bone.localRotation = Quaternion.AngleAxis(SwingOf(leg, beat), leg.axis) * leg.rest;
            Mud(beat);
            Trail();
            Dust(time);
        }
        float SwingOf(RootLeg leg, float beat) => weight * Swing * Mathf.Sin(beat + leg.phase);
        // Each root at rest in design units in the actor's frame: its hip, where its mud capsule starts, its tip, and the turn
        // that swings its tip forward (also in its parent's frame, for the bone, whose origin is the hip).
        void Rig()
        {
            model = transform.Find("Model"); actor = GetComponent<DefenseActorView>();
            modelPosition = model.localPosition; modelRotation = model.localRotation;
            var found = new List<RootLeg>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Leg")) continue;
                int i = t.name[3] - '0';
                var hip = (transform.InverseTransformPoint(t.position) - modelPosition) / Unit;
                var way = new Vector3(hip.x, 0, hip.z) / .12f; // tree_nature.py: a root leaves the trunk .45 up at way * .12
                var tip = way * Reach[i] + Vector3.up * .03f;
                var turn = Vector3.Cross(tip - hip, Vector3.forward).normalized;
                found.Add(new RootLeg
                {
                    bone = t, rest = t.localRotation, hip = hip, from = way * .2f + Vector3.up * .03f, tip = tip, turn = turn, phase = Phase[i],
                    axis = t.parent.InverseTransformDirection(transform.TransformDirection(turn)),
                });
            }
            legs = found.ToArray();
        }

        // ---- The mud (진흙), rebuilt each frame in design units on the floor, turned with the body's yaw but not its lean:
        // its edge a smooth union of the trunk's ellipse and a capsule along each posed root, the floor a little raised inside,
        // a rounded lighter lip piled higher in front, a mound over each root tip while it pushes forward, and a flat dark ring
        // just outside the edge as its outline (mud_anim.py's build_mud, at half its 120 segments).
        const int Seg = 64;
        static readonly float[] Rings = { 0, .25f, .45f, .6f, .7f, .76f, .79f, .82f, .85f, .88f, .91f, .935f, .955f, .97f, .985f, .995f, 1 };
        static readonly Color MudColor = new Color32(0x5c, 0x43, 0x33, 255), LipColor = new Color32(0x87, 0x67, 0x4e, 255);
        Transform mud;
        Mesh mudMesh;
        Vector3[] mudVertices;
        readonly Vector2[] capFrom = new Vector2[5], capTo = new Vector2[5];
        readonly float[] mound = new float[5], edges = new float[Seg];
        void Mud(float beat)
        {
            if (!mud) mud = MakeMud();
            mud.localRotation = Quaternion.AngleAxis(Yawed, Vector3.up);
            var lean = Quaternion.AngleAxis(weight * Lean, Vector3.right);
            for (int k = 0; k < legs.Length; k++)
            {
                var leg = legs[k]; var swing = Quaternion.AngleAxis(SwingOf(leg, beat), leg.turn);
                capFrom[k] = Floor(lean * (leg.hip + swing * (leg.from - leg.hip)));
                capTo[k] = Floor(lean * (leg.hip + swing * (leg.tip - leg.hip)));
                mound[k] = .04f + .06f * weight * Mathf.Max(0, Mathf.Cos(beat + leg.phase));
            }
            for (int j = 0; j < Seg; j++) edges[j] = Edge(Way(j));
            int v = 0;
            for (int r = 0; r < Rings.Length; r++)
                for (int j = 0; j < (r == 0 ? 1 : Seg); j++)
                {
                    float s = Rings[r];
                    var way = Way(j);
                    var p = way * (edges[j] * s);
                    float rim = s <= .8f ? 1 : Mathf.Sqrt(Mathf.Max(0, 1 - Square((s - .8f) / .2f))); // rounded down to the floor
                    float y = .04f + .08f * (1 + .8f * Mathf.Max(0, way.y)) * Mathf.Exp(-Square((s - .85f) / .08f));
                    for (int k = 0; k < legs.Length; k++) y += mound[k] * Mathf.Exp(-(p - capTo[k]).sqrMagnitude / .02f);
                    mudVertices[v++] = new Vector3(p.x, y * rim + .004f, p.y);
                }
            for (int j = 0; j < Seg; j++)
            {
                var edge = mudVertices[v - Seg]; edge.y = 0;
                mudVertices[v++] = edge + edge.normalized * .028f + Vector3.up * .003f;
            }
            mudMesh.vertices = mudVertices;
            mudMesh.RecalculateNormals(); mudMesh.RecalculateBounds();
        }
        static Vector2 Way(int j) => new Vector2(Mathf.Cos(2 * Mathf.PI * j / Seg), Mathf.Sin(2 * Mathf.PI * j / Seg));
        static Vector2 Floor(Vector3 p) => new Vector2(p.x, p.z);
        static float Square(float x) => x * x;
        // How far the edge is from the trunk's centre along `way` (the patch is star-shaped round it).
        float Edge(Vector2 way)
        {
            float lo = .3f, hi = .3f;
            while (Inside(way * hi) < 0) { lo = hi; hi += .04f; }
            for (int i = 0; i < 8; i++) { float mid = (lo + hi) / 2; if (Inside(way * mid) < 0) lo = mid; else hi = mid; }
            return (lo + hi) / 2;
        }
        // Signed distance to the edge: the trunk's ellipse and the roots' capsules (.25 wide at the trunk, .15 at the tip), blended.
        float Inside(Vector2 p)
        {
            float d = new Vector2(p.x, p.y / .9f).magnitude - .47f;
            for (int k = 0; k < legs.Length; k++)
            {
                Vector2 a = capFrom[k], ba = capTo[k] - a, pa = p - a;
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude), e = (pa - ba * h).magnitude - Mathf.Lerp(.25f, .15f, h);
                float blend = Mathf.Max(.12f - Mathf.Abs(d - e), 0) / .12f;
                d = Mathf.Min(d, e) - blend * blend * .03f;
            }
            return d;
        }
        // The patch's mesh: a centre, a ring of Seg vertices per Rings step, the outline ring; the floor and the lip in the
        // model's toon material on a white palette cell coloured per part, the outline unlit in the models' outline colour.
        Transform MakeMud()
        {
            var go = new GameObject("Mud", typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = gameObject.layer; go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * Road; go.transform.localScale = Vector3.one * Unit;
            int count = 1 + Rings.Length * Seg;
            mudVertices = new Vector3[count];
            var floor = new List<int>(); var lip = new List<int>(); var line = new List<int>();
            for (int j = 0; j < Seg; j++) floor.AddRange(new[] { 0, 1 + (j + 1) % Seg, 1 + j });
            for (int r = 1; r < Rings.Length; r++)
            {
                var into = r == Rings.Length - 1 ? line : Rings[r] >= .76f ? lip : floor;
                int a = 1 + (r - 1) * Seg, b = a + Seg;
                for (int j = 0; j < Seg; j++) { int k = (j + 1) % Seg; into.AddRange(new[] { a + j, a + k, b + k, a + j, b + k, b + j }); }
            }
            mudMesh = new Mesh { name = "Tree mud", subMeshCount = 3 };
            mudMesh.MarkDynamic();
            mudMesh.vertices = mudVertices;
            mudMesh.uv = Enumerable.Repeat(WhiteCell, count).ToArray();
            mudMesh.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), count).ToArray();
            mudMesh.SetTriangles(floor, 0); mudMesh.SetTriangles(lip, 1); mudMesh.SetTriangles(line, 2);
            go.GetComponent<MeshFilter>().sharedMesh = mudMesh;
            var toon = model.GetComponentInChildren<Renderer>().sharedMaterial;
            if (!lineMaterial)
            {
                var ink = toon.GetColor("_OutlineColor"); ink.a = 1;
                lineMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Tree mud outline", color = ink };
            }
            var look = go.GetComponent<MeshRenderer>();
            look.sharedMaterials = new[] { toon, toon, lineMaterial };
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var colour = new MaterialPropertyBlock(); colour.SetFloat("_OutlineWidth", 0); // the ring is its outline
            colour.SetColor("_BaseColor", MudColor); look.SetPropertyBlock(colour, 0);
            colour.SetColor("_BaseColor", LipColor); look.SetPropertyBlock(colour, 1);
            return go.transform;
        }

        // ---- The wet trail (젖은 자국): a strip on the road from the trunk to 1.7 behind it, soft at the sides and fading out,
        // as the 시안 lays it (mud_anim.py's build_trail); it fades away while the root stands.
        // ponytail: it swings round with the trunk at the road's corners. A trail left on the road (TrailRenderer) folds this
        // wide a ribbon over itself on those square turns, the overlaps darker; it would need a draw-once (stencil) shader.
        static readonly Color WetColor = new Color32(0x8a, 0x73, 0x5f, 255);
        static Mesh trailMesh;
        Renderer trail;
        MaterialPropertyBlock wet;
        void Trail()
        {
            if (!trail)
            {
                var go = new GameObject("Wet trail", typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = gameObject.layer; go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.up * Road; go.transform.localScale = Vector3.one * Unit;
                go.GetComponent<MeshFilter>().sharedMesh = trailMesh ? trailMesh : trailMesh = Strip();
                trail = go.GetComponent<MeshRenderer>();
                trail.sharedMaterial = trailMaterial ? trailMaterial : trailMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Tree wet trail" };
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; trail.receiveShadows = false;
                wet = new MaterialPropertyBlock();
            }
            var shown = WetColor; shown.a = weight;
            wet.SetColor("_Color", shown); trail.SetPropertyBlock(wet);
        }
        // Design units, back along -z: 16 rows of four columns, see-through at the outer two; its opacity in the colours.
        static Mesh Strip()
        {
            float[] across = { -1.25f, -.7f, .7f, 1.25f };
            var vertices = new List<Vector3>(); var colours = new List<Color32>(); var triangles = new List<int>();
            for (int k = 0; k <= 16; k++)
            {
                float f = k / 16f, fade = .8f * Mathf.Pow(1 - f, 1.3f) * Mathf.Min(1, f / .1f + .4f);
                for (int j = 0; j < 4; j++)
                {
                    vertices.Add(new Vector3(across[j] * .42f, .002f, -1.7f * f));
                    colours.Add(new Color32(255, 255, 255, (byte)(j == 0 || j == 3 ? 0 : 255 * fade)));
                    if (k > 0 && j < 3) { int a = 4 * (k - 1) + j, b = a + 4; triangles.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 }); }
                }
            }
            var mesh = new Mesh { name = "Tree wet trail" };
            mesh.SetVertices(vertices); mesh.SetColors(colours); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Stone dust (돌먼지): a puff every DustEvery off the mud's back edge while it walks, rising and spreading as it
        // fades (the tanker's footfall dust, its soft smoke texture), on the battle's clock.
        const float DustEvery = .1f, DustLife = .9f;
        DefenseActorView actor;
        ParticleSystem puffs;
        double dustAt;
        void Dust(double time)
        {
            if (!dust) return;
            if (!puffs)
            {
                puffs = Instantiate(dust, transform);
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
            var main = puffs.main; main.simulationSpeed = actor.Pace;
            if (time >= dustAt && time < dustAt + DustEvery) return;
            dustAt = time;
            if (weight < .5f) return;
            Vector3 side = transform.right, walk = transform.forward; float x = Random.Range(-.45f, .45f);
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = rootAt + (side * x - walk * Random.Range(.5f, .62f) + Vector3.up * .04f) * Unit + Vector3.up * Road,
                velocity = (side * (x * .6f) - walk * .35f + Vector3.up * .16f) * (Unit / DustLife),
                startSize = .4f * Unit, startLifetime = DustLife, rotation = Random.Range(0f, 360f),
                startColor = new Color32(0xb3, 0xaa, 0x9b, 128),
            }, 1);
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
            mesh.SetUVs(0, Enumerable.Repeat(BarkCell, vertices.Count).ToList());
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

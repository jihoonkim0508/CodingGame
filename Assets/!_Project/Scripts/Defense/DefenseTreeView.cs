using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CodingGame.Defense
{
    // The look of a tree legion (Enemy.Tree) node on its DefenseActorView, in the approved 자연물 design (시안/2026-11-30/이진트리 모델링
    // 2차 자연물 and 3차 VFX; models from Art~/TreeLegion/tree_nature.py). In the simulation every node stands where the root
    // stands; here the root glides through a patch of mud on its five roots (시안/2026-11-30/이진트리 애니메이션 진흙 속 이동) and each node
    // below it sits up on its branches: depth d at HeightOf(d), spread along the trunk's side by its slot, a quarter smaller
    // per depth, the whole tree one rigid model that leans and turns with the trunk (a tree walking across the screen shows
    // its crown edge-on, as the 시안 does). Each view draws the branches to its own children: bark while the child lives,
    // withered (grey, drooping, short) once it died, with a puff of leaves that moment. The root is always as painted; a
    // node that can be hit (no living children) is yellow, one with living children (1 / 2^k of a hit) is leaf green.
    // ponytail: hits, shots and death sparks still land at the root's feet (the simulation's position), not up on the branch.
    public sealed class DefenseTreeView : MonoBehaviour
    {
        // One design unit of tree_nature.py in world units: the trunk (1.44, so 1.73 tall) three fifths of the ranged robot
        // (2.86), 80% of the 1.5 in 시안 로봇과 크기 비교 ('몬스터 크기를 80%로'). SupportEnemies scales both models by it (run
        // its Trees again after a change); every length here is in these units.
        public const float Unit = 1.2f;
        // The 시안's layout: the depth-2 balls 1.55 up, each depth .62 higher, the slots spread 4 wide; the depth-2 branches
        // leave the trunk's sides at shoulder height.
        const float Width = 4 * Unit, FirstHeight = 1.55f * Unit, Step = .62f * Unit, Shoulder = 1.08f * Unit, ShoulderOut = .12f * Unit;
        static readonly Color Leaf = new Color32(0x62, 0xc2, 0x5e, 255), Glow = new Color32(0xff, 0xd2, 0x3c, 255);
        static readonly Vector2 BarkCell = new Vector2(.125f, .125f), WhiteCell = new Vector2(.875f, .875f); // TreePalette.png cells 0 and 15
        [SerializeField, Tooltip("진흙 뒤로 이는 돌먼지 (Defense/Effects/TankerDust 프리팹, SupportEnemies가 넣음)")] ParticleSystem dust;
        static Material branchMaterial, spriteMaterial, dustMaterial, lineMaterial, trailMaterial;
        static Mesh branchMesh;
        EnemyState node;
        double now;
        Vector3 rootAt;
        readonly Transform[] branches = new Transform[2];
        readonly bool[] withered = new bool[2];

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
        void OnDestroy() { if (mudMesh) Destroy(mudMesh); }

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
            ShowStun(n.Root.Stunned(time));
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
            Clods(beat);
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
        // just outside the edge as its outline (mud_anim.py's build_mud, at half its 120 segments). The lip is pushed up into
        // soil heaps at the front and sides like a bow wave (흙 더미), swelling as the roots push and settling while it stands.
        const int Seg = 64;
        static readonly float[] Rings = { 0, .25f, .45f, .6f, .7f, .76f, .79f, .82f, .85f, .88f, .91f, .935f, .955f, .97f, .985f, .995f, 1 };
        static readonly Color MudColor = new Color32(0x5c, 0x43, 0x33, 255), LipColor = new Color32(0x87, 0x67, 0x4e, 255);
        // The heaps by direction round the lip: a small one in front, the biggest to either side of it, one more at each side,
        // none behind (its angle from the front, to the right).
        static readonly float[] Heaps = Enumerable.Range(0, Seg).Select(j =>
        {
            float a = Mathf.Atan2(Way(j).x, Way(j).y);
            return .5f * Bump(a, 0) + Bump(a, .95f) + Bump(a, -.95f) + .8f * (Bump(a, 1.7f) + Bump(a, -1.7f));
        }).ToArray();
        static float Bump(float a, float at) => Mathf.Exp(-Square((a - at) / .35f));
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
            float push = 0;
            for (int k = 0; k < legs.Length; k++)
            {
                var leg = legs[k]; var swing = Quaternion.AngleAxis(SwingOf(leg, beat), leg.turn);
                capFrom[k] = Floor(lean * (leg.hip + swing * (leg.from - leg.hip)));
                capTo[k] = Floor(lean * (leg.hip + swing * (leg.tip - leg.hip)));
                mound[k] = .04f + .06f * weight * Mathf.Max(0, Mathf.Cos(beat + leg.phase));
                push += Mathf.Max(0, Mathf.Cos(beat + leg.phase)); // 0 to 2 with these phases
            }
            float heaped = weight * (.1f + .04f * push);
            for (int j = 0; j < Seg; j++) edges[j] = Edge(Way(j));
            int v = 0;
            for (int r = 0; r < Rings.Length; r++)
                for (int j = 0; j < (r == 0 ? 1 : Seg); j++)
                {
                    float s = Rings[r];
                    var way = Way(j);
                    var p = way * (edges[j] * s);
                    float rim = s <= .8f ? 1 : Mathf.Sqrt(Mathf.Max(0, 1 - Square((s - .8f) / .2f))); // rounded down to the floor
                    float y = .04f + .08f * (1 + .8f * Mathf.Max(0, way.y)) * Mathf.Exp(-Square((s - .85f) / .08f))
                        + heaped * Heaps[j] * Mathf.Exp(-Square((s - .86f) / .1f));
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

        // ---- Dirt clods (흙 튀김): as each root ploughs forward (its mound at its highest) it throws four lumpy clods and a
        // pebble off the mud's edge by its tip, out to its side and back, up in a short arc; they fall, a pebble skips once,
        // and each sinks away (shrinks) at the end of its .7-.9 s. Real 3D lumps in the model's toon material and outline, in
        // the mud's two tones and a lighter tan that reads on the beige road; stepped on the effects' pace.
        const float Gravity = 11; // design units / s²
        static readonly Color TanColor = new Color32(0xb0, 0x91, 0x6c, 255);
        static readonly Color[] ClodColors = { MudColor, LipColor, LipColor, TanColor, TanColor };
        static Mesh[] lumps;
        static MaterialPropertyBlock clodColour;
        struct Clod { public Renderer look; public Vector3 at, velocity, spin; public Quaternion turn; public float size, age, life; public int skips; }
        readonly Clod[] clods = new Clod[24];
        float lastBeat;
        void Clods(float beat)
        {
            for (int k = 0; k < legs.Length && weight > .5f; k++)
            {
                float was = lastBeat + legs[k].phase, swing = beat + legs[k].phase; // its swing passing the middle, going forward
                if (Mathf.Sin(was) < 0 && Mathf.Sin(swing) >= 0 && Mathf.Cos(swing) > 0) for (int n = 0; n < 5; n++) Throw(capTo[k], n == 4);
            }
            lastBeat = beat;
            float dt = Time.deltaTime * actor.Pace, floor = rootAt.y + Road;
            for (int i = 0; i < clods.Length; i++)
            {
                ref var c = ref clods[i];
                if (!c.look || !c.look.enabled) continue;
                c.age += dt;
                if (c.age >= c.life) { c.look.enabled = false; continue; }
                if (c.skips >= 0) // still in the air
                {
                    c.velocity += Vector3.down * (Gravity * Unit * dt); c.at += c.velocity * dt; c.turn = Quaternion.Euler(c.spin * dt) * c.turn;
                    float rest = floor + .5f * c.size * Unit; // sitting half in the ground
                    if (c.at.y < rest && c.velocity.y < 0)
                    {
                        c.at.y = rest;
                        if (c.skips-- > 0) c.velocity = new Vector3(c.velocity.x * .6f, -c.velocity.y * .4f, c.velocity.z * .6f);
                    }
                }
                c.look.transform.SetPositionAndRotation(c.at, c.turn);
                c.look.transform.localScale = Vector3.one * (c.size * Unit * Mathf.Clamp01((c.life - c.age) / .18f));
            }
        }
        // One clod (or a smaller, faster pebble) from the mud's edge toward a root's tip (in the mud's design units).
        void Throw(Vector2 tip, bool pebble)
        {
            int i = System.Array.FindIndex(clods, free => !free.look || !free.look.enabled);
            if (i < 0) return;
            ref var c = ref clods[i];
            if (!c.look) c.look = Lump();
            var way = tip.normalized;
            int j = (Mathf.RoundToInt(Mathf.Atan2(way.y, way.x) / (2 * Mathf.PI) * Seg) + Seg) % Seg;
            var from = way * (edges[j] * Random.Range(.8f, .95f));
            c.at = mud.TransformPoint(new Vector3(from.x, .1f, from.y));
            var outward = mud.TransformDirection(new Vector3(way.x, 0, way.y));
            var flat = (outward - transform.forward * Random.Range(.1f, .6f) + Vector3.Cross(Vector3.up, outward) * Random.Range(-.4f, .4f)).normalized;
            c.velocity = (flat * (pebble ? Random.Range(1.6f, 2.2f) : Random.Range(.7f, 1.3f)) + Vector3.up * (pebble ? Random.Range(1.8f, 2.3f) : Random.Range(2.8f, 3.6f))) * Unit;
            c.size = pebble ? Random.Range(.035f, .05f) : Random.Range(.07f, .12f);
            c.age = 0; c.life = Random.Range(.7f, .9f); c.skips = pebble ? 1 : 0;
            c.turn = Random.rotation; c.spin = Random.onUnitSphere * Random.Range(300f, 700f);
            clodColour ??= new MaterialPropertyBlock();
            clodColour.SetColor("_BaseColor", pebble ? TanColor : ClodColors[Random.Range(0, ClodColors.Length)]);
            c.look.SetPropertyBlock(clodColour);
            c.look.enabled = true;
        }
        Renderer Lump()
        {
            if (lumps == null || !lumps[0]) lumps = new[] { LumpMesh(1), LumpMesh(2), LumpMesh(3) };
            var go = new GameObject("Clod", typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = gameObject.layer; go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = lumps[Random.Range(0, lumps.Length)];
            var look = go.GetComponent<MeshRenderer>();
            look.sharedMaterial = model.GetComponentInChildren<Renderer>().sharedMaterial;
            return look;
        }
        // A lumpy ball of radius about 1 on the palette's white cell: one seamless grid (10 round, 7 rings pole to pole) so
        // its normals and outline stay whole, pushed in and out by two waves along its own random directions, a little flat.
        static Mesh LumpMesh(int seed)
        {
            const int around = 10, rings = 7;
            var random = new System.Random(seed);
            Vector3 Pick() => new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f).normalized;
            Vector3 a = Pick(), b = Pick();
            var vertices = new List<Vector3> { Vector3.up };
            for (int r = 1; r < rings; r++)
                for (int k = 0; k < around; k++)
                {
                    float polar = Mathf.PI * r / rings, turn = 2 * Mathf.PI * k / around;
                    vertices.Add(new Vector3(Mathf.Sin(polar) * Mathf.Cos(turn), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(turn)));
                }
            vertices.Add(Vector3.down);
            for (int i = 0; i < vertices.Count; i++)
            {
                var d = vertices[i] * (1 + .15f * Mathf.Sin(4 * Vector3.Dot(vertices[i], a) + seed) + .1f * Mathf.Sin(7 * Vector3.Dot(vertices[i], b)));
                vertices[i] = new Vector3(d.x, d.y * .8f, d.z);
            }
            var triangles = new List<int>();
            for (int k = 0; k < around; k++) triangles.AddRange(new[] { 0, 1 + (k + 1) % around, 1 + k });
            for (int r = 1; r < rings - 1; r++)
            {
                int top = 1 + (r - 1) * around, low = top + around;
                for (int k = 0; k < around; k++) { int n = (k + 1) % around; triangles.AddRange(new[] { top + k, top + n, low + n, top + k, low + n, low + k }); }
            }
            int pole = vertices.Count - 1, last = pole - around;
            for (int k = 0; k < around; k++) triangles.AddRange(new[] { last + k, last + (k + 1) % around, pole });
            var mesh = new Mesh { name = "Tree clod" };
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, Enumerable.Repeat(WhiteCell, vertices.Count).ToList());
            mesh.RecalculateNormals();
            mesh.SetTangents(mesh.normals.Select(n => new Vector4(n.x, n.y, n.z, 1)).ToArray()); // the outline's smooth normals
            mesh.RecalculateBounds();
            return mesh;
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
                Paint(side);
            }
            if (!child.Active && !withered[side])
            {
                withered[side] = true;
                Paint(side);
                Leaves(to);
            }
            if (withered[side]) to = from + (to - from) * .45f + Vector3.down * (.3f * Unit); // drooping, half as long
            var span = to - from;
            float scale = Mathf.Max(.01f, transform.lossyScale.x);
            branches[side].SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, span));
            float thick = (withered[side] ? .06f : .1f) * Unit * ScaleOf(child.Node.Depth) / scale;
            branches[side].localScale = new Vector3(thick, span.magnitude / scale, thick);
        }
        // ---- The stun (기절): while its root is stunned the whole tree stands, and every part takes the stun colour that
        // DefenseActorView gives each view's body (the trunk, a node's ball): the five roots and the branches too, a withered
        // one grey again after. The ground (mud, trail, dust, clods) keeps its own colours.
        static MaterialPropertyBlock stunBlock, greyBlock;
        bool stunShown;
        void ShowStun(bool stunned)
        {
            if (stunned == stunShown) return;
            stunShown = stunned;
            if (legs != null) foreach (var leg in legs) leg.bone.GetComponentInChildren<Renderer>().SetPropertyBlock(stunned ? Stun : null);
            for (int side = 0; side < 2; side++) Paint(side);
        }
        void Paint(int side)
        {
            if (branches[side]) branches[side].GetComponent<Renderer>().SetPropertyBlock(stunShown ? Stun : withered[side] ? Grey : null);
        }
        static MaterialPropertyBlock Stun => stunBlock ??= Colour(DefenseActorView.StunTint);
        static MaterialPropertyBlock Grey { get { if (greyBlock == null) { greyBlock = Colour(new Color(.95f, .92f, .88f)); greyBlock.SetFloat("_TextureSaturation", 0); } return greyBlock; } }
        static MaterialPropertyBlock Colour(Color colour) { var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", colour); return block; }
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

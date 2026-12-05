using UnityEngine;

namespace CodingGame.Defense
{
    // Draft (시안/2026-12-05/탱커 보호막 화려하게; the game does not use it yet): the tank's lens bigger and livelier. It stands in
    // for the model's FX_Glass, which DefenseActorView.ShowTank still switches but which is no longer drawn: its own cap on the
    // same fx bone (so it follows the Block clip's shove), drawn with TankLensFX.shader. It pops up with a flash as the lens
    // comes on and ripples where it is hit: the Block clip's shove (the fx bone swells), an enemy newly held, and lighter knocks
    // while it holds; optionally sparks fly off the lens at each hit. Feed tells it how many enemies the tank holds and where.
    public class TankLensFX : MonoBehaviour
    {
        [System.Serializable]
        public struct Shape
        {
            public float width;      // the rim's width, × the model lens's (FX_Glass)
            public float capAngle;   // the cap's half angle (degrees): deeper bulges further forward
            public float lift;       // its middle raised, × the model lens's rim radius
            public float popFrom, popTime; // coming up it grows from popFrom of its size in popTime seconds, overshooting a little
            public float knockEvery; // seconds between the light knocks while it holds (0: none)
            public int sparks;       // sparks off the lens at each full hit (0: none)
            public float hitReach;   // hits land within this much of the radius from the middle (0: .7)
            // Round 3 (시안/2026-12-05/탱커 보호막 3차):
            public int petals;       // B: a fan of this many hand-painted petals (TankPetals.shader) in place of the cap; each full hit
                                     // breaks the outermost on its side; they grow back when the lens comes up again (block() anew)
            public int pieces;       // shards falling off at each full hit (D) or each broken petal (B)
            public Color pieceColor;
            public float nudge;      // D: the robot knocked back this far (world units) at each full hit
        }

        // How many enemies the tank holds and where.
        public System.Func<(int held, Vector3 at)> Feed;
        public bool autoHits = true; // off: only Hit and Restore (close-ups)
        public int Triangles { get; private set; }
        Renderer source; MeshRenderer shown; Transform fx, model; Shape shape; ParticleSystem sparks, pieces;
        MaterialPropertyBlock block; readonly Vector4[] hits = new Vector4[3]; int nextHit;
        float showTime = -100, lastKnock, rimRadius, ground, fxRest = 1, nudgeTime = -100; Vector3 size, modelRest; bool wasOn, wasShove; int wasHeld;
        float[] petalState; Petal[] petalShape; // petalState: >0 broke then, <0 grew back at -it, 0 standing
        struct Petal { public Vector2 foot, along, across; public float length, width, angle; }
        static readonly int NowId = Shader.PropertyToID("_Now"), ShowId = Shader.PropertyToID("_ShowTime"), GroundId = Shader.PropertyToID("_GroundY");
        static readonly int Petals0Id = Shader.PropertyToID("_Petals0"), Petals1Id = Shader.PropertyToID("_Petals1");
        static readonly int[] HitIds = { Shader.PropertyToID("_Hit0"), Shader.PropertyToID("_Hit1"), Shader.PropertyToID("_Hit2") };
        const int Rings = 16, Segments = 64;

        public static TankLensFX Attach(Renderer lens, Material look, Shape shape, Material sparkMaterial = null, Material pieceMaterial = null)
        {
            var old = lens.transform.parent.Find("FX_LensFX"); if (old) DestroyImmediate(old.gameObject);
            var go = new GameObject("FX_LensFX"); go.transform.SetParent(lens.transform.parent, false);
            var fx = go.AddComponent<TankLensFX>();
            fx.Build(lens, look, shape, sparkMaterial, pieceMaterial);
            return fx;
        }

        void Build(Renderer lens, Material look, Shape shape, Material sparkMaterial, Material pieceMaterial)
        {
            source = lens; fx = lens.transform.parent; this.shape = shape; fxRest = Mathf.Max(.0001f, Mathf.Abs(fx.localScale.x));
            lens.forceRenderingOff = true; // still switched by the view, drawn here instead
            // The model lens's frame from its mesh: the apex (UV middle), the rim's middle, its sideways and upward axes.
            var mesh = lens.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices; var uv = mesh.uv;
            int apex = 0, right = 0, top = 0; var rimMiddle = Vector3.zero; int rimCount = 0;
            for (int k = 0; k < v.Length; k++)
            {
                var d = uv[k] - new Vector2(.5f, .5f);
                if (d.sqrMagnitude < (uv[apex] - new Vector2(.5f, .5f)).sqrMagnitude) apex = k;
                if (uv[k].x > uv[right].x) right = k;
                if (uv[k].y > uv[top].y) top = k;
                if (d.magnitude > .49f) { rimMiddle += v[k]; rimCount++; }
            }
            rimMiddle /= Mathf.Max(1, rimCount);
            var forward = (v[apex] - rimMiddle).normalized;
            float modelRim = Vector3.ProjectOnPlane(v[right] - rimMiddle, forward).magnitude;
            var up = Vector3.ProjectOnPlane(v[top] - rimMiddle, forward).normalized;
            var t = lens.transform;
            transform.localPosition = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, rimMiddle + up * modelRim * shape.lift);
            transform.localRotation = t.localRotation * Quaternion.LookRotation(forward, up);
            transform.localScale = size = t.localScale;

            // A cap of a sphere, its rim's middle at the origin, bulging toward +z; UVs: the disc onto the unit square.
            rimRadius = modelRim * shape.width;
            float half = shape.capAngle * Mathf.Deg2Rad, radius = rimRadius / Mathf.Sin(half);
            var vertices = new Vector3[1 + Rings * Segments]; var normals = new Vector3[vertices.Length]; var uvs = new Vector2[vertices.Length];
            vertices[0] = new Vector3(0, 0, radius - radius * Mathf.Cos(half)); normals[0] = Vector3.forward; uvs[0] = new Vector2(.5f, .5f);
            for (int i = 1; i <= Rings; i++)
                for (int j = 0; j < Segments; j++)
                {
                    float a = half * i / Rings, f = 2 * Mathf.PI * j / Segments;
                    var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(f), Mathf.Sin(a) * Mathf.Sin(f), Mathf.Cos(a));
                    int at = 1 + (i - 1) * Segments + j;
                    vertices[at] = n * radius - new Vector3(0, 0, radius * Mathf.Cos(half)); normals[at] = n;
                    uvs[at] = new Vector2(.5f + .5f * n.x / Mathf.Sin(half), .5f + .5f * n.y / Mathf.Sin(half));
                }
            int Ring(int i, int j) => 1 + (i - 1) * Segments + (j % Segments);
            var triangles = new int[3 * (Segments + (Rings - 1) * Segments * 2)]; int w = 0;
            for (int j = 0; j < Segments; j++) { triangles[w++] = 0; triangles[w++] = Ring(1, j + 1); triangles[w++] = Ring(1, j); }
            for (int i = 1; i < Rings; i++)
                for (int j = 0; j < Segments; j++)
                {
                    triangles[w++] = Ring(i, j); triangles[w++] = Ring(i, j + 1); triangles[w++] = Ring(i + 1, j + 1);
                    triangles[w++] = Ring(i, j); triangles[w++] = Ring(i + 1, j + 1); triangles[w++] = Ring(i + 1, j);
                }
            var cap = shape.petals > 0 ? BuildPetals(half, radius) : new Mesh { name = "TankLensFX", vertices = vertices, normals = normals, uv = uvs, triangles = triangles };
            cap.RecalculateBounds();
            Triangles = cap.triangles.Length / 3;
            gameObject.AddComponent<MeshFilter>().sharedMesh = cap;
            shown = gameObject.AddComponent<MeshRenderer>(); shown.sharedMaterial = look; shown.enabled = false;
            shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shown.receiveShadows = false;
            block = new MaterialPropertyBlock();
            var view = GetComponentInParent<DefenseActorView>();
            ground = (view ? view.transform : transform.root).position.y;

            if (shape.sparks > 0 && sparkMaterial) sparks = MakeSparks(sparkMaterial, view ? view.transform.parent : null);
            if (shape.pieces > 0 && pieceMaterial) pieces = MakePieces(pieceMaterial, view ? view.transform.parent : null);
            var animator = GetComponentInParent<Animator>();
            if (animator) { model = animator.transform; modelRest = model.localPosition; }
        }

        // B's petals on the cap's curve, fanned up from a foot low in the middle, the outer ones behind; each a grid the painted
        // petal is laid on (uv), uv2 = (petal, 0, where it sits on the lens, -1..1). Widths, lengths and angles set by hand, unequal.
        Mesh BuildPetals(float half, float radius)
        {
            int n = shape.petals; const int Across = 6, Along = 10;
            float[] tilt = { -63, -31, 1, 32, 61, -80, 78, 0 }, reach = { 1.0f, 1.2f, 1.3f, 1.17f, .98f, .8f, .8f, 1 }, wide = { .62f, .67f, .72f, .66f, .6f, .5f, .5f, .6f };
            int[] order = n switch { 3 => new[] { 1, 2, 3 }, 4 => new[] { 0, 1, 3, 4 }, _ => new[] { 0, 1, 2, 3, 4, 5, 6, 7 } };
            petalShape = new Petal[n]; petalState = new float[n];
            var vertices = new System.Collections.Generic.List<Vector3>(); var normals = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>(); var uv2 = new System.Collections.Generic.List<Vector4>(); var triangles = new System.Collections.Generic.List<int>();
            Vector3 OnCap(Vector2 d, float lift)
            {
                var flat = d * rimRadius;
                float z = Mathf.Sqrt(Mathf.Max(0, radius * radius - flat.sqrMagnitude)) - radius * Mathf.Cos(half);
                return new Vector3(flat.x, flat.y, z + lift);
            }
            // outer petals first (drawn behind), the middle one last
            foreach (int k in System.Linq.Enumerable.OrderByDescending(System.Linq.Enumerable.Range(0, n), k => Mathf.Abs(tilt[order[k]])))
            {
                int s = order[k]; float a = tilt[s] * Mathf.Deg2Rad;
                var p = new Petal { foot = new Vector2(0, -.62f), along = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), length = reach[s], width = wide[s], angle = tilt[s] };
                p.across = new Vector2(p.along.y, -p.along.x); petalShape[k] = p;
                float lift = (90 - Mathf.Abs(tilt[s])) / 90 * .04f * rimRadius;
                int first = vertices.Count;
                for (int j = 0; j < Along; j++)
                    for (int i = 0; i < Across; i++)
                    {
                        float u = i / (Across - 1f), v = j / (Along - 1f);
                        var d = p.foot + p.along * (v * p.length) + p.across * ((u - .5f) * p.width);
                        var at = OnCap(d, lift);
                        vertices.Add(at); normals.Add((at + new Vector3(0, 0, radius * Mathf.Cos(half))).normalized);
                        uv.Add(new Vector2(u, v)); uv2.Add(new Vector4(k, 0, d.x, d.y));
                    }
                for (int j = 0; j < Along - 1; j++)
                    for (int i = 0; i < Across - 1; i++)
                    {
                        int q = first + j * Across + i;
                        triangles.AddRange(new[] { q, q + Across, q + Across + 1, q, q + Across + 1, q + 1 });
                    }
            }
            var mesh = new Mesh { name = "TankPetals" };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv2); mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        // Hand-cut shards (an atlas of four) tumbling down, emitted by hand (Hit, BreakPetal).
        ParticleSystem MakePieces(Material material, Transform parent)
        {
            var go = new GameObject("Shield pieces"); go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float world = rimRadius * transform.lossyScale.x * (shape.petals > 0 ? 1.4f : 1); // a petal's pieces bigger
            var main = system.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 64;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.55f, .9f);
            main.startSize = new ParticleSystem.MinMaxCurve(.07f * world, .13f * world);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, 2 * Mathf.PI);
            main.startColor = shape.pieceColor;
            main.gravityModifier = 1.1f;
            var emission = system.emission; emission.enabled = false;
            var sheet = system.textureSheetAnimation; sheet.enabled = true; sheet.numTilesX = 2; sheet.numTilesY = 2;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0, .999f); // one frame each, picked at random
            var spin = system.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-7, 7);
            var fade = system.colorOverLifetime; fade.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .65f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard; renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        void Shards(Vector3 at, Vector3 spread, int count)
        {
            float world = rimRadius * transform.lossyScale.x;
            for (int k = 0; k < count; k++)
                pieces.Emit(new ParticleSystem.EmitParams
                {
                    position = at + transform.rotation * Vector3.Scale(Random.insideUnitSphere, spread),
                    velocity = (transform.forward * Random.Range(.1f, .5f) + transform.right * Random.Range(-.5f, .5f) + Vector3.up * Random.Range(.1f, .6f)) * world,
                    applyShapeToPosition = false,
                }, 1);
        }

        // A petal's point on the lens (u across, v along), in the world.
        Vector3 OnPetal(Petal p, float u, float v)
        {
            var d = (p.foot + p.along * (v * p.length) + p.across * ((u - .5f) * p.width)) * rimRadius;
            float half = shape.capAngle * Mathf.Deg2Rad, radius = rimRadius / Mathf.Sin(half);
            return transform.TransformPoint(new Vector3(d.x, d.y, Mathf.Sqrt(Mathf.Max(0, radius * radius - d.sqrMagnitude)) - radius * Mathf.Cos(half)));
        }

        // The outermost standing petal on the hit's side breaks: a flash, then gone, its pieces falling.
        void BreakPetal(Vector2 p)
        {
            int pick = -1; float best = -1;
            for (int k = 0; k < petalState.Length; k++)
            {
                if (petalState[k] > 0) continue;
                float a = petalShape[k].angle, score = Mathf.Abs(a) + (Mathf.Sign(a) == Mathf.Sign(p.x) ? 5 : 0);
                if (score > best) { best = score; pick = k; }
            }
            if (pick < 0) return;
            petalState[pick] = Time.time;
            if (!pieces) return;
            var petal = petalShape[pick];
            for (int k = 0; k < shape.pieces; k++)
                Shards(OnPetal(petal, Random.Range(.2f, .8f), Random.Range(.2f, .95f)), Vector3.one * .02f, 1);
        }

        // Every broken petal grows back, the middle ones first (the lens coming up: block() anew).
        public void Restore()
        {
            if (petalState == null) return;
            float now = Time.time;
            for (int k = 0; k < petalState.Length; k++)
                if (petalState[k] > 0 || !wasOn) petalState[k] = -(now + Mathf.Abs(petalShape[k].angle) / 60 * .08f);
        }

        // Short bright streaks thrown off the lens's face where it is hit, falling a little; emitted by hand (Hit).
        ParticleSystem MakeSparks(Material material, Transform parent)
        {
            var go = new GameObject("Lens sparks"); go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float world = rimRadius * transform.lossyScale.x;
            var main = system.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.16f, .32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.9f * world, 2.2f * world);
            main.startSize = new ParticleSystem.MinMaxCurve(.035f * world, .07f * world);
            main.startColor = new Color(.7f, .97f, 1f);
            main.gravityModifier = .5f;
            var emission = system.emission; emission.enabled = false;
            var cone = system.shape; cone.shapeType = ParticleSystemShapeType.Cone; cone.angle = 45; cone.radius = .02f * world;
            var fade = system.colorOverLifetime; fade.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.4f, .85f, 1f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .6f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.velocityScale = .06f; renderer.lengthScale = 1.5f;
            renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return system;
        }

        void LateUpdate()
        {
            if (!source) return;
            bool on = source.enabled; // DefenseActorView.ShowTank: while it holds and stands
            float now = Time.time;
            if (on && !wasOn) { showTime = now; lastKnock = now; Restore(); }
            wasOn = on; shown.enabled = on;
            if (model && shape.nudge > 0) // D: knocked back a little at each full hit, then easing back
            {
                float t = now - nudgeTime, k = t < .05f ? t / .05f : Mathf.Pow(Mathf.Max(0, 1 - (t - .05f) / .3f), 2);
                var back = -transform.forward; back.y = 0;
                model.localPosition = modelRest + (model.parent ? model.parent.InverseTransformVector(back.normalized) : back.normalized) * shape.nudge * k;
            }
            if (!on) { wasHeld = 0; return; }
            transform.localScale = size * Pop(now - showTime);
            var (held, at) = Feed != null ? Feed() : (0, transform.position + transform.forward * 3);
            bool shove = Mathf.Abs(fx.localScale.x) > fxRest * 1.035f; // the Block clip's shove swells the fx bone to 1.07
            if (autoHits)
            {
                if (held > wasHeld || shove && !wasShove) Hit(at, 1);
                else if (shape.knockEvery > 0 && held > 0 && now - lastKnock > shape.knockEvery) Hit(at, .5f);
            }
            wasHeld = held; wasShove = shove;

            block.SetFloat(NowId, now); block.SetFloat(ShowId, showTime); block.SetFloat(GroundId, ground);
            for (int k = 0; k < 3; k++) block.SetVector(HitIds[k], hits[k]);
            if (petalState != null)
            {
                float P(int k) => k < petalState.Length ? petalState[k] : 1;
                block.SetVector(Petals0Id, new Vector4(P(0), P(1), P(2), P(3))); block.SetVector(Petals1Id, new Vector4(P(4), P(5), P(6), P(7)));
            }
            shown.SetPropertyBlock(block);
        }

        // Grows from popFrom to its size with a small overshoot (ease-out-back).
        float Pop(float t)
        {
            if (shape.popTime <= 0 || t >= shape.popTime) return 1;
            float x = Mathf.Clamp01(t / shape.popTime) - 1;
            return Mathf.LerpUnclamped(shape.popFrom, 1, 1 + 2.70158f * x * x * x + 1.70158f * x * x);
        }

        // A hit where the line from the enemies meets the lens (at the lens's height), scattered a little.
        public void Hit(Vector3 from, float strength)
        {
            float now = Time.time; lastKnock = now;
            from.y = transform.position.y;
            var local = transform.InverseTransformPoint(from);
            var p = new Vector2(local.x, local.y) / rimRadius + Random.insideUnitCircle * .3f;
            p = Vector2.ClampMagnitude(p, shape.hitReach > 0 ? shape.hitReach : .7f);
            hits[nextHit] = new Vector4(p.x, p.y, now, strength); nextHit = (nextHit + 1) % hits.Length;
            if (strength < 1) return;
            if (petalState != null) { BreakPetal(p); return; }
            nudgeTime = now;
            float half = shape.capAngle * Mathf.Deg2Rad, radius = rimRadius / Mathf.Sin(half);
            float z = Mathf.Sqrt(Mathf.Max(0, radius * radius - p.sqrMagnitude * rimRadius * rimRadius)) - radius * Mathf.Cos(half);
            var onLens = transform.TransformPoint(new Vector3(p.x * rimRadius, p.y * rimRadius, z));
            if (pieces) Shards(onLens, Vector3.one * .1f * rimRadius, shape.pieces);
            if (!sparks) return;
            sparks.transform.SetPositionAndRotation(onLens, transform.rotation);
            sparks.Emit(shape.sparks);
        }

        void OnDestroy()
        {
            if (source) source.forceRenderingOff = false;
            if (sparks) Destroy(sparks.gameObject);
            if (pieces) Destroy(pieces.gameObject);
            if (model && shape.nudge > 0) model.localPosition = modelRest;
        }
    }
}

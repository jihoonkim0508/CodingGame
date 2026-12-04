using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Defense
{
    // The ranged robot's shot drawn five ways (원거리 발사 시안, 2026-12-04, the user on a screenshot of the shooter's thin blue laser
    // at a tank: '여기서 총 나가는 효과 조금 더 넣어줘. 근접이 이펙트가 크다보니까 원거리가 잘 안 보이는 거 같아서 더 화려하게 해줘. 여러 개
    // 영상으로 찍어서 시안 보내줘', then '현재 효과가 별로라서 수정하라는 거니까 비슷하게하지 말고 완전 다른 시안이면 더 좋을 거 같아').
    //   Current: the Stylized Projectile Pack's blue laser (DefenseHitVisuals' shot, flare and impact prefabs), the game's until 2026-12-05.
    //   Plasma: a magenta orb swells at the muzzle, flies with a fat trail and bursts in rings, droplets and violet smoke.
    //   Volley: three amber tracer rounds, a white-gold star flash and a kick of the robot for each, sparks and dust where they land.
    //   Lightning: an aqua bolt crawls zigzagging to the enemy, then the whole bolt strikes with branches and crackles at both ends.
    //   Railgun (the game's since 2026-12-05, RecommendedLook): lime rings draw into the muzzle, then a thick straight beam with
    //   shockwave rings along it, a hard kick and a burst.
    // Each new look is built in code from the monster effects' materials (DefenseBattleFx.Find: Kenney's ring, crackle, star and
    // smoke) and textures drawn here; its colours are over 1 so the battle's bloom (threshold 1.2) lights them, alpha-blended so
    // they read on the cream road where added light washes out. The hit still lands with the simulation's own "projectile-hit".
    public enum ShotLook { Current, Plasma, Volley, Lightning, Railgun }

    public static class DefenseShotLooks
    {
        public static readonly string[] LookNames = { "현재", "플라즈마 포", "탄환 연사", "번개", "레일건" };
        // The game's shot: the railgun (2026-12-05, the user on the looks' GIFs: '4번 이펙트로 진행해줘 반동 애니메이션까지 다
        // 적용시켜줘'; was Current, the blue laser). The others stay to pick from (Tools/Develop/원거리 발사 시안 고르기) and
        // ScreenTour.ShotLooks films them all.
        public const ShotLook RecommendedLook = ShotLook.Railgun;
        public static ShotLook Look = RecommendedLook;

        // The pieces of a look, each a template ParticleSystem that DefenseHitVisuals pools as it pools a prefab:
        // Charge at the muzzle before it fires, Muzzle as it fires, Body in flight, Chip where a volley's early round lands,
        // Strike the beam or bolt drawn from the muzzle to the enemy at the hit, Impact at the hit.
        internal enum Part { Charge, Muzzle, Body, Chip, Strike, Impact }
        const int PartCount = 6;
        static readonly int LookCount = System.Enum.GetNames(typeof(ShotLook)).Length;
        static ParticleSystem[,] templates;
        static bool[] built;
        static Transform holder; // inactive, so the templates never play or draw
        static readonly List<Object> made = new List<Object>();

        // null: the look has no such part, or could not be built (callers draw Current's instead).
        internal static ParticleSystem Template(ShotLook look, Part part)
        {
            if (look == ShotLook.Current) return null;
            if (!holder || !built[(int)look]) Build(look);
            return templates[(int)look, (int)part];
        }
        internal static bool Ready(ShotLook look) => look != ShotLook.Current && Template(look, Part.Impact);
        // The look's templates, for DefenseHitVisuals.Warm.
        internal static void AddTemplates(ShotLook look, List<ParticleSystem> into)
        {
            if (!Ready(look)) return;
            for (int part = 0; part < PartCount; part++) { var t = templates[(int)look, part]; if (t) into.Add(t); }
        }

        static void Build(ShotLook look)
        {
            if (!holder)
            {
                // A new Play (the holder went with the last) or the first use: everything made again.
                foreach (var o in made) if (o) Object.Destroy(o);
                made.Clear();
                templates = new ParticleSystem[LookCount, PartCount]; built = new bool[LookCount];
                var go = new GameObject("Shot look templates"); go.SetActive(false);
                if (Application.isPlaying) Object.DontDestroyOnLoad(go);
                holder = go.transform;
            }
            built[(int)look] = true;
            if (!DefenseBattleFx.Find("FxGlow") || !DefenseBattleFx.Find("FxRing") || !DefenseBattleFx.Find("FxSpark") || !DefenseBattleFx.Find("FxSmoke"))
                return;
            switch (look)
            {
                case ShotLook.Plasma: BuildPlasma(); break;
                case ShotLook.Volley: BuildVolley(); break;
                case ShotLook.Lightning: BuildLightning(); break;
                case ShotLook.Railgun: BuildRailgun(); break;
            }
            void Keep(Part part, ParticleSystem t) => templates[(int)look, (int)part] = t;

            // Plasma (magenta): sizes in world units (about 29 px a unit at the battle's start, 1080p), times in seconds.
            void BuildPlasma()
            {
                Material pink = Mat(false, Dot, new Color(2.6f, .22f, 1.7f)), ring = Mat(false, Ring, new Color(2.6f, .22f, 1.7f)),
                    violet = Mat(false, Ring, new Color(.9f, .3f, 2.6f)), hot = Mat(true, Soft, new Color(2.4f, 1.2f, 2.2f)),
                    aura = Mat(true, Soft, new Color(1.5f, .25f, 1.6f)), white = Mat(false, Dot, new Color(3, 2.4f, 3)),
                    smoke = Mat(false, Smoke, new Color(.38f, .12f, .45f, .7f)),
                    trail = Mat(false, Beam, new Color(2.6f, .22f, 1.7f)), trailCore = Mat(true, Core, new Color(2.4f, 1.3f, 2.2f));
                // A ring drawing in on the muzzle and sparks pulled into it while the orb swells (DefenseHitVisuals' hold).
                var charge = Root("PlasmaCharge");
                Emitter(charge, "ring", ring, V(.2f), V(2.6f), grow: Ease(1, .25f), fadeIn: true);
                var gather = Emitter(charge, "gather", pink, V(.17f, .2f), V(.16f, .28f), 12, radius: 1.4f, fadeIn: true);
                Inward(gather, 7);
                Keep(Part.Charge, charge);
                // As it leaves: a flash, a ring rolling out, a jet of droplets along the shot, violet wisps.
                var muzzle = Root("PlasmaMuzzle");
                Emitter(muzzle, "flash", hot, V(.14f), V(2.8f), grow: Ease(1, 1.5f));
                Emitter(muzzle, "ring", ring, V(.3f), V(3.4f), grow: Ease(.25f, 1));
                Emitter(muzzle, "jet", pink, V(.15f, .3f), V(.14f, .3f), 14, speed: V(6, 12), radius: .1f, cone: 20, stretch: 1);
                Emitter(muzzle, "wisp", smoke, V(.6f, .9f), V(.7f, 1.1f), 4, speed: V(.3f, .9f), radius: .3f, spin: true, grow: Ease(1, 2.1f), fadeFrom: .2f);
                Keep(Part.Muzzle, muzzle);
                // The orb: a magenta disc round a white-hot core in a soft aura, shedding sparks, a trail behind it (its lines).
                var orb = Root("PlasmaOrb");
                Emitter(orb, "aura", aura, V(5), V(2.3f), world: false, fadeFrom: .95f);
                Emitter(orb, "halo", pink, V(5), V(1.25f), world: false, fadeFrom: .95f);
                Emitter(orb, "core", hot, V(5), V(.95f), world: false, fadeFrom: .95f);
                Emitter(orb, "shed", pink, V(.18f, .32f), V(.1f, .22f), 0, rate: 70, speed: V(.4f, 1.4f), radius: .25f, gravity: .3f);
                Line(orb, "trail", trail, .95f, Taper);
                Line(orb, "trailCore", trailCore, .32f, Taper);
                Keep(Part.Body, orb);
                // The burst: a flash, a white core, two rings one after the other, droplets falling, violet smoke.
                var impact = Root("PlasmaImpact");
                Emitter(impact, "flash", hot, V(.14f), V(3.8f), grow: Ease(1, 1.35f));
                Emitter(impact, "core", white, V(.08f), V(1.5f));
                Emitter(impact, "ring", ring, V(.32f), V(4.6f), grow: Ease(.2f, 1));
                Emitter(impact, "ring2", violet, V(.34f), V(3.4f), at: .07f, grow: Ease(.2f, 1));
                Emitter(impact, "drops", pink, V(.3f, .5f), V(.15f, .3f), 18, speed: V(4, 9), radius: .25f, gravity: 1.6f, stretch: 1);
                Emitter(impact, "smoke", smoke, V(.7f, 1), V(1, 1.5f), 5, speed: V(.4f, 1.1f), radius: .35f, spin: true, grow: Ease(1, 1.9f), fadeFrom: .25f);
                Keep(Part.Impact, impact);
            }

            // Volley (amber): one muzzle flash a round, so three rounds read as a burst.
            void BuildVolley()
            {
                Material flash = Mat(false, Flash, new Color(3.2f, 2.6f, 1.1f)), star = Mat(false, Star, new Color(3.2f, 2.6f, 1.1f)),
                    gold = Mat(false, Dot, new Color(2.8f, .78f, .12f)), brass = Mat(false, Dot, new Color(2.2f, 1.5f, .4f)),
                    warm = Mat(true, Soft, new Color(2.2f, 1.1f, .25f)), ring = Mat(false, Ring, new Color(2.8f, .78f, .12f)),
                    smoke = Mat(false, Smoke, new Color(.6f, .56f, .5f, .55f)), dust = Mat(false, Smoke, new Color(.72f, .62f, .48f, .55f)),
                    debris = Mat(false, Dot, new Color(.22f, .2f, .18f)), head = Mat(false, Dot, new Color(3.2f, 2.6f, 1.1f)),
                    glow = Mat(false, Beam, new Color(2.6f, .5f, .06f)), core = Mat(true, Core, new Color(2.6f, 2, .8f));
                // Each round: a six-point star flash, a warm glow, sparks forward, a brass casing flicked out to the right, smoke.
                var muzzle = Root("VolleyMuzzle");
                Emitter(muzzle, "star", flash, V(.06f), V(2.1f, 2.6f), spin: true, grow: Ease(.7f, 1.1f), fadeFrom: .5f);
                Emitter(muzzle, "glow", warm, V(.09f), V(2.4f));
                Emitter(muzzle, "sparks", gold, V(.08f, .16f), V(.1f, .18f), 6, speed: V(6, 12), radius: .05f, cone: 30, stretch: 1);
                var casing = Emitter(muzzle, "casing", brass, V(.45f), V(.14f), 1, speed: V(2.5f, 3.5f), radius: .01f, cone: 12, gravity: 3.5f, fadeFrom: .7f);
                var aim = casing.shape; aim.rotation = new Vector3(-40, 90, 0); // out to the gun's right and up
                Emitter(muzzle, "smoke", smoke, V(.5f, .8f), V(.5f, .8f), 2, speed: V(.5f, 1.2f), radius: .1f, cone: 25, spin: true, grow: Ease(1, 2.3f), fadeFrom: .2f);
                Keep(Part.Muzzle, muzzle);
                // A tracer: a bright head and a short streak (its lines), white-gold in an amber glow.
                var tracer = Root("VolleyTracer");
                Emitter(tracer, "head", head, V(5), V(.38f), world: false, fadeFrom: .95f);
                Line(tracer, "glow", glow, .42f, Taper);
                Line(tracer, "core", core, .15f, Taper);
                Keep(Part.Body, tracer);
                // Where an early round lands: a small star, sparks, a puff.
                var chip = Root("VolleyChip");
                Emitter(chip, "star", star, V(.06f), V(1.2f), spin: true);
                Emitter(chip, "sparks", gold, V(.1f, .2f), V(.08f, .15f), 6, speed: V(3, 7), radius: .1f, gravity: 2, stretch: 1);
                Emitter(chip, "dust", dust, V(.4f), V(.6f), grow: Ease(1, 1.8f), fadeFrom: .2f);
                Keep(Part.Chip, chip);
                // The last round's hit: a big star, glow, a ring, a spray of sparks, dark chips, dust.
                var impact = Root("VolleyImpact");
                Emitter(impact, "star", flash, V(.09f), V(2.8f), spin: true, grow: Ease(.7f, 1.15f), fadeFrom: .5f);
                Emitter(impact, "glow", warm, V(.14f), V(3.2f));
                Emitter(impact, "ring", ring, V(.2f), V(2.8f), grow: Ease(.2f, 1));
                Emitter(impact, "sparks", gold, V(.16f, .32f), V(.1f, .2f), 22, speed: V(5, 11), radius: .15f, gravity: 2.4f, stretch: 1);
                Emitter(impact, "chips", debris, V(.4f, .6f), V(.1f, .18f), 6, speed: V(3, 6), radius: .1f, gravity: 4, fadeFrom: .7f);
                Emitter(impact, "dust", dust, V(.5f, .8f), V(.9f, 1.3f), 3, speed: V(.4f, 1), radius: .3f, spin: true, grow: Ease(1, 1.8f), fadeFrom: .25f);
                Keep(Part.Impact, impact);
            }

            // Lightning (aqua, white core, lilac branches).
            void BuildLightning()
            {
                Material arc = Mat(false, Crackle, new Color(.35f, 2.2f, 3)), white = Mat(false, Dot, new Color(2.6f, 3, 3.2f)),
                    glow = Mat(true, Soft, new Color(.4f, 1.4f, 2.6f)), ring = Mat(false, Ring, new Color(.35f, 2.2f, 3)),
                    boltGlow = Mat(false, Beam, new Color(.3f, 1.3f, 3.2f)), boltCore = Mat(true, Core, new Color(2, 2.6f, 3)),
                    branch = Mat(false, Core, new Color(1.2f, .7f, 3.2f));
                // At the gun: crackles flickering three times, a glow, sparks.
                var muzzle = Root("LightningMuzzle");
                var arcs = Emitter(muzzle, "arcs", arc, V(.07f, .1f), V(1.4f, 2.1f), 2, spin: true);
                Bursts(arcs, (0, 2), (.06f, 1), (.12f, 1));
                Emitter(muzzle, "glow", glow, V(.25f), V(2.2f), fadeFrom: .3f);
                Emitter(muzzle, "dots", white, V(.12f, .22f), V(.08f, .14f), 8, speed: V(2, 5), radius: .15f, stretch: 1);
                Keep(Part.Muzzle, muzzle);
                // The bolt crawling to the enemy: its lines, and crackles where its head is.
                var bolt = Root("LightningBolt");
                Emitter(bolt, "head", arc, V(.06f, .1f), V(.9f, 1.4f), 0, rate: 40, world: false, spin: true);
                Emitter(bolt, "headGlow", glow, V(5), V(1.3f), world: false, fadeFrom: .95f);
                Line(bolt, "glow", boltGlow, .62f, null, BoltPoints);
                Line(bolt, "core", boltCore, .17f, null, BoltPoints);
                Keep(Part.Body, bolt);
                // The strike: the whole bolt, wider, and two branches off it (lines only; DefenseHitVisuals draws them).
                var strike = Root("LightningStrike");
                Line(strike, "glow", boltGlow, 1.05f, null, StrikePoints);
                Line(strike, "core", boltCore, .3f, null, StrikePoints);
                Line(strike, "branchA", branch, .14f, Taper, BranchPoints);
                Line(strike, "branchB", branch, .14f, Taper, BranchPoints);
                Keep(Part.Strike, strike);
                // At the enemy: big crackles flickering, a flash, a white core, a ring, sparks.
                var impact = Root("LightningImpact");
                var big = Emitter(impact, "arcs", arc, V(.08f, .14f), V(1.8f, 3), 3, spin: true);
                Bursts(big, (0, 3), (.05f, 2), (.1f, 1));
                Emitter(impact, "flash", glow, V(.1f), V(3.8f));
                Emitter(impact, "core", white, V(.06f), V(1.4f));
                Emitter(impact, "ring", ring, V(.25f), V(3.8f), grow: Ease(.2f, 1));
                Emitter(impact, "dots", white, V(.18f, .32f), V(.08f, .16f), 14, speed: V(3, 7), radius: .2f, gravity: .5f, stretch: 1);
                Keep(Part.Impact, impact);
            }

            // Railgun (lime): charges for the shot's flight, fires at the hit.
            void BuildRailgun()
            {
                Material lime = Mat(false, Dot, new Color(.55f, 3, .2f)), ring = Mat(false, Ring, new Color(.55f, 3, .2f)),
                    green = Mat(true, Soft, new Color(.5f, 2.2f, .25f)), hot = Mat(true, Soft, new Color(1.8f, 2.8f, 1.6f)),
                    white = Mat(false, Dot, new Color(3, 3.4f, 3)), whiteRing = Mat(false, Ring, new Color(3, 3.4f, 3)),
                    smoke = Mat(false, Smoke, new Color(.3f, .38f, .3f, .6f)),
                    beamGlow = Mat(false, Beam, new Color(.55f, 2.8f, .2f)), beamCore = Mat(true, Core, new Color(2, 3, 1.8f));
                // Charging (looping until the hit): rings drawing in, sparks pulled in, a glow growing.
                var charge = Root("RailCharge");
                Emitter(charge, "rings", ring, V(.22f), V(2.4f), 1, rate: 9, world: false, grow: Ease(1, .2f), fadeIn: true);
                var gather = Emitter(charge, "gather", lime, V(.2f), V(.1f, .18f), 0, rate: 70, radius: 1.3f, world: false, fadeIn: true);
                Inward(gather, 6);
                var swell = Emitter(charge, "glow", green, V(1), V(1.8f), world: false, fadeFrom: .95f);
                var size = swell.sizeOverLifetime; size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .2f), new Keyframe(.35f, 1, 0, 0), new Keyframe(1, 1)));
                Keep(Part.Charge, charge);
                // Firing: a flash, a white core, a ring, sparks vented backwards, smoke.
                var muzzle = Root("RailMuzzle");
                Emitter(muzzle, "flash", hot, V(.12f), V(3.4f), grow: Ease(1, 1.4f));
                Emitter(muzzle, "core", white, V(.07f), V(1.4f));
                Emitter(muzzle, "ring", ring, V(.3f), V(3.6f), grow: Ease(.2f, 1));
                var vent = Emitter(muzzle, "vent", lime, V(.14f, .28f), V(.1f, .2f), 10, speed: V(4, 8), radius: .05f, cone: 30, stretch: 1);
                var back = vent.shape; back.rotation = new Vector3(0, 180, 0);
                Emitter(muzzle, "smoke", smoke, V(.6f, .9f), V(.8f, 1.2f), 4, speed: V(.3f, .8f), radius: .3f, spin: true, grow: Ease(1, 2.2f), fadeFrom: .2f);
                Keep(Part.Muzzle, muzzle);
                // The beam (its lines), shockwave rings round it and motes left along it (emitted by DefenseHitVisuals).
                var beam = Root("RailBeam");
                Line(beam, "glow", beamGlow, 1.35f);
                Line(beam, "core", beamCore, .44f);
                var round = Emitter(beam, "rings", ring, V(.4f), V(2.2f), 0, grow: Ease(.25f, 1));
                round.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local; // square to the beam
                Emitter(beam, "motes", lime, V(.3f, .5f), V(.1f, .2f), 0, gravity: -.2f);
                Keep(Part.Strike, beam);
                // At the enemy: a flash, a white core, a lime ring and a white one after it, sparks, smoke.
                var impact = Root("RailImpact");
                Emitter(impact, "flash", hot, V(.12f), V(4));
                Emitter(impact, "core", white, V(.07f), V(1.8f));
                Emitter(impact, "ring", ring, V(.3f), V(4.6f), grow: Ease(.2f, 1));
                Emitter(impact, "ring2", whiteRing, V(.25f), V(3), at: .05f, grow: Ease(.2f, 1));
                Emitter(impact, "sparks", lime, V(.2f, .35f), V(.1f, .2f), 20, speed: V(5, 10), radius: .2f, gravity: 1.5f, stretch: 1);
                Emitter(impact, "smoke", smoke, V(.7f, 1), V(1, 1.5f), 4, speed: V(.4f, 1), radius: .35f, spin: true, grow: Ease(1, 1.9f), fadeFrom: .25f);
                Keep(Part.Impact, impact);
            }
        }

        // ---- Building blocks.
        internal const int BoltPoints = 12, StrikePoints = 14, BranchPoints = 5;
        static Vector2 V(float a) => new Vector2(a, a);
        static Vector2 V(float a, float b) => new Vector2(a, b);
        static readonly AnimationCurve Taper = new AnimationCurve(new Keyframe(0, 0, 0, 1.6f), new Keyframe(1, 1, .6f, 0)); // tail thin, head full
        // From `from` to `to` times the start size, fast at first.
        static AnimationCurve Ease(float from, float to) => new AnimationCurve(new Keyframe(0, from, (to - from) * 2.2f, (to - from) * 2.2f), new Keyframe(1, to, 0, 0));

        // A template's root: no particles of its own, its renderer off; its children are the pieces.
        static ParticleSystem Root(string name)
        {
            var go = new GameObject(name); go.transform.SetParent(holder, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = false; main.duration = 1; main.maxParticles = 1;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            go.GetComponent<ParticleSystemRenderer>().enabled = false;
            return ps;
        }
        // One kind of particle: `count` at `at` seconds (or `rate` a second, looping), its life, size and speed (ranges), from a
        // sphere of `radius` or a cone of `cone` degrees along +Z; world: left behind where they start (else they move with it).
        static ParticleSystem Emitter(ParticleSystem root, string name, Material material, Vector2 life, Vector2 size, int count = 1,
            float at = 0, Vector2 speed = default, float rate = 0, float radius = 0, float cone = -1, bool world = true, float gravity = 0,
            bool spin = false, AnimationCurve grow = null, float stretch = 0, float fadeFrom = .4f, bool fadeIn = false)
        {
            var go = new GameObject(name); go.transform.SetParent(root.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = rate > 0; main.duration = 1;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startRotation = spin ? new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2) : new ParticleSystem.MinMaxCurve(0);
            main.startColor = Color.white;
            main.gravityModifier = gravity;
            main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Max(8, count * 4 + Mathf.CeilToInt(rate * life.y * 2) + 4);
            var emission = ps.emission; emission.enabled = true; emission.rateOverTime = rate;
            emission.SetBursts(count > 0 ? new[] { new ParticleSystem.Burst(at, (short)count) } : new ParticleSystem.Burst[0]);
            var shape = ps.shape; shape.enabled = radius > 0 || cone >= 0;
            if (cone >= 0) { shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = cone; }
            else shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(.001f, radius);
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                fadeIn ? new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(1, Mathf.Max(.21f, fadeFrom)), new GradientAlphaKey(0, 1) }
                       : new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, fadeFrom), new GradientAlphaKey(0, 1) });
            fade.color = g;
            if (grow != null) { var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, grow); }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = stretch > 0 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch > 0) { r.lengthScale = stretch; r.velocityScale = .05f; }
            r.sharedMaterial = material; r.minParticleSize = 0; r.maxParticleSize = 4;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return ps;
        }
        static void Bursts(ParticleSystem ps, params (float at, int count)[] bursts)
        {
            var list = new ParticleSystem.Burst[bursts.Length];
            for (int i = 0; i < bursts.Length; i++) list[i] = new ParticleSystem.Burst(bursts[i].at, (short)bursts[i].count);
            var emission = ps.emission; emission.SetBursts(list);
        }
        // Started on a sphere's surface and pulled into its middle at `speed`.
        static void Inward(ParticleSystem ps, float speed)
        {
            var shape = ps.shape; shape.radiusThickness = 0;
            var pull = ps.velocityOverLifetime; pull.enabled = true; pull.radial = new ParticleSystem.MinMaxCurve(-speed);
        }
        // A line in the world (DefenseHitVisuals sets its points each frame), `width` wide, `shape` along it (tail 0, head 1).
        static LineRenderer Line(ParticleSystem root, string name, Material material, float width, AnimationCurve shape = null, int points = 2)
        {
            var go = new GameObject(name); go.transform.SetParent(root.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = points; line.sharedMaterial = material;
            line.widthMultiplier = width; line.widthCurve = shape ?? AnimationCurve.Constant(0, 1, 1);
            line.textureMode = LineTextureMode.Stretch; line.alignment = LineAlignment.View;
            line.numCapVertices = 0; line.numCornerVertices = 0;
            line.startColor = line.endColor = Color.white;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; line.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return line;
        }
        // A copy of a monster effect's particle material (alpha-blended, or FxGlow's added light) with this texture and colour.
        static Material Mat(bool additive, Texture texture, Color color)
        {
            var m = new Material(DefenseBattleFx.Find(additive ? "FxGlow" : "FxRing")) { name = "Shot look " + (texture ? texture.name : "") };
            m.mainTexture = texture; m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            made.Add(m);
            return m;
        }

        // ---- Textures: Kenney's (through the monster materials) and a few drawn here, white with the shape in alpha.
        static Texture Ring => DefenseBattleFx.Find("FxRing").mainTexture;     // circle_03: a bright ring
        static Texture Crackle => DefenseBattleFx.Find("FxSpark").mainTexture; // spark_01: an electric crackle
        static Texture Smoke => DefenseBattleFx.Find("FxSmoke").mainTexture;   // smoke_04
        static Texture Star => DefenseBattleFx.Find("FxStar") ? DefenseBattleFx.Find("FxStar").mainTexture : Flash; // star_04: four points
        static Texture2D dot, soft, beam, core, flash;
        // A disc, solid to half its radius, soft to the edge.
        static Texture2D Dot => dot ? dot : dot = Paint("Shot dot", 64, 64, (u, v) => Mathf.Pow(Mathf.Clamp01((1 - Radius(u, v)) / .5f), 1.2f));
        // A glow falling off from the middle.
        static Texture2D Soft => soft ? soft : soft = Paint("Shot glow", 64, 64, (u, v) => Mathf.Pow(Mathf.Clamp01(1 - Radius(u, v)), 2.2f));
        // Across a line: a soft glow, and a solid core with soft edges (the same all along it).
        static Texture2D Beam => beam ? beam : beam = Paint("Shot beam", 4, 64, (u, v) => Mathf.Exp(-Mathf.Pow((v - .5f) / .22f, 2)));
        static Texture2D Core => core ? core : core = Paint("Shot core", 4, 64, (u, v) => Mathf.Clamp01((1 - Mathf.Abs(v - .5f) * 2) / .4f));
        // A muzzle flash: six spikes, long and short by turns, round a hot middle.
        static Texture2D Flash => flash ? flash : flash = Paint("Shot flash", 128, 128, (u, v) =>
        {
            float x = u * 2 - 1, y = v * 2 - 1, r = Mathf.Sqrt(x * x + y * y), angle = Mathf.Atan2(y, x), a = Mathf.Exp(-Mathf.Pow(r / .2f, 2));
            for (int k = 0; k < 6; k++)
            {
                float toward = angle - (k * Mathf.PI / 3 + Mathf.PI / 2), along = r * Mathf.Cos(toward), across = Mathf.Abs(r * Mathf.Sin(toward));
                float length = k % 2 == 0 ? .97f : .62f, left = 1 - along / length;
                if (along <= 0 || left <= 0) continue;
                a = Mathf.Max(a, left * Mathf.Exp(-Mathf.Pow(across / (.012f + .1f * left), 2)));
            }
            return Mathf.Clamp01(a);
        });
        static float Radius(float u, float v) { float x = u * 2 - 1, y = v * 2 - 1; return Mathf.Sqrt(x * x + y * y); }
        static Texture2D Paint(string name, int width, int height, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha((x + .5f) / width, (y + .5f) / height))));
            texture.SetPixels32(pixels); texture.Apply(true, true);
            return texture;
        }
    }
}

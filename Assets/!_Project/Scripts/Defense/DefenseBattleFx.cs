using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CodingGame.Defense
{
    // The battle's show (2026-11-25, the user: "화려하고 재밌게, 하지만 읽히게"), all built at runtime so the scene stays as it is:
    // - the look: a post-processing volume on the battle camera (bloom on HDR glows only, a soft vignette, a little contrast),
    //   red at the edges while the core is low, colour drained with a chromatic split on defeat; the overlay HUD is untouched;
    // - the desk alive: glowing monitor code and lamp, coffee steam, dust motes (the road's chevrons and the core's dome went
    //   on 2026-11-26: not asked for; the road's data packets and the spawn rift on 2026-11-28, the user's request);
    // - combat juice: a burst on every kill (big for a boss, with hit-stop), bomb blasts, leaks, screen shake on big moments
    //   (boss footsteps, boss fall, blasts, leaks, the wave's last kill), slow motion on the last kill;
// - the boss's entrance (2026-12-03): its build-up, landing and roar (BossBuildUp, BossLanded, BossRoared).
    // Everything moves on the battle's pace (still while paused, faster at 2x/3x); shakes go through the lens
    // (DefenseCameraLensOffset.Shake), so they sit on top of the player's pan and zoom and never move the camera.
    [DefaultExecutionOrder(900)]
    public sealed class DefenseBattleFx : MonoBehaviour
    {
        DefenseBattle battle;
        Camera view;
        // Everything this makes, under one root at the scene's top (gone with the scene).
        Transform root;
        public void Setup(DefenseBattle owner, Camera camera)
        {
            battle = owner; view = camera;
            root = new GameObject("Battle FX").transform;
            BuildLook(); BuildBursts();
        }
        // Off: the battle as it looked before.
        public bool Shown
        {
            get => root && root.gameObject.activeSelf;
            set
            {
                if (root) root.gameObject.SetActive(value);
                enabled = value; TimeScale = EffectScale = 1; DefenseCameraLensOffset.Shake = Vector2.zero;
                var data = view.GetUniversalAdditionalCameraData(); if (data) data.renderPostProcessing = value;
            }
        }

        // ---- Time: hit-stop dips the battle's pace (DefenseBattle.Pace) for a moment; slow motion slows the effects that
        // linger after the wave's last kill. Both run on GameClock (still behind the Esc menu).
        public float TimeScale { get; private set; } = 1;
        public float EffectScale { get; private set; } = 1;
        float hitStop, slowMo;
        void HitStop(float seconds) { hitStop = Mathf.Max(hitStop, seconds); TimeScale = .05f; }

        // ---- Shake: trauma (0-1) decays; the offset is trauma² of MaxShake (a share of the screen), plus the boss's footsteps.
        const float MaxShake = .011f;
        float trauma, shakeClock, steps, walking;
        public void Kick(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        // ---- Materials: the monster effects' (Resources/Effects/Monsters), found by name, so nothing new is loaded.
        static readonly Dictionary<string, Material> found = new Dictionary<string, Material>();
        internal static Material Find(string name)
        {
            if (found.Count == 0 || found.ContainsValue(null))
            {
                found.Clear();
                foreach (var effect in new[] { "HealPulse", "SegmentDeath", "ShieldShatter", "StackPush", "BlockedSpark", "ShieldBubble", "OpenEndMarker", "ShieldCast" })
                {
                    var prefab = DefenseActorView.Effect(effect); if (!prefab) continue;
                    foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials) if (m && !found.ContainsKey(m.name)) found[m.name] = m;
                }
            }
            found.TryGetValue(name, out var material);
            return material;
        }
        // An instance of a found material in a colour; above 1 it blooms. alpha: the alpha-blended particle look (the
        // marker ring's) with the found material's texture, which reads on the cream road where added light washes out.
        readonly List<Object> made = new List<Object>();
        Material Tinted(string name, Color color, bool alpha = false, Texture texture = null)
        {
            var source = Find(name); var shell = alpha ? Find("FxMarkerRing") : source;
            if (!shell) return null;
            var m = new Material(shell); made.Add(m);
            var tex = texture ? texture : source ? source.mainTexture : null;
            if (tex) m.mainTexture = tex;
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0); // ground strips and quads show from either side
            return m;
        }

        // ---- The look.
        Volume volume; Bloom bloom; Vignette vignette; ColorAdjustments grade; ChromaticAberration aberration;
        float bloomKick;
        // The battle's look at rest (the edit scenes Robots and Enemies save a copy, UIScreenModules.BuildEditScenes).
        public static VolumeProfile NewLook()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            // Only HDR glows bloom (effects, the props' glow parts); white UI-like text on the map stays crisp.
            var bloom = profile.Add<Bloom>(true); bloom.threshold.Override(1.2f); bloom.intensity.Override(.45f); bloom.scatter.Override(.55f);
            bloom.highQualityFiltering.Override(false);
            var vignette = profile.Add<Vignette>(true); vignette.intensity.Override(.2f); vignette.smoothness.Override(.45f); vignette.color.Override(Color.black);
            var grade = profile.Add<ColorAdjustments>(true); grade.contrast.Override(6); grade.saturation.Override(8);
            profile.Add<ChromaticAberration>(true).intensity.Override(0);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.None); // the URP asset's default profile would tone-map the art
            return profile;
        }
        void BuildLook()
        {
            volume = new GameObject("Battle look", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(root, false);
            volume.isGlobal = true; volume.priority = 10;
            var profile = NewLook(); made.Add(profile);
            volume.sharedProfile = profile;
            profile.TryGet(out bloom); profile.TryGet(out vignette); profile.TryGet(out grade); profile.TryGet(out aberration);
            var data = view.GetUniversalAdditionalCameraData();
            if (data) data.renderPostProcessing = true;
        }
        void Look(DefenseSimulation sim, float dt)
        {
            int full = Mathf.Max(1, sim.Setup.BaseHealth);
            float health = Mathf.Clamp01(sim.BaseHealth / (float)full);
            bool defeat = sim.Phase == BattlePhase.Defeat, boss = BossOnRoad(sim) != null;
            float danger = defeat ? 0 : Mathf.InverseLerp(.4f, .1f, health);
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            bloomKick = Mathf.MoveTowards(bloomKick, 0, dt * 1.2f);
            roarPulse = Mathf.MoveTowards(roarPulse, 0, dt * 1.6f); // the boss's roar: red at the edges for a moment (BossRoared)
            float k = 1 - Mathf.Exp(-dt * 6);
            // Each value is written only when it moves: at rest they have converged.
            float next = Mathf.Lerp(bloom.intensity.value, .45f + bloomKick * .7f + (boss ? .1f : 0), k);
            if (next != bloom.intensity.value) bloom.intensity.value = next;
            next = Mathf.Lerp(vignette.intensity.value, defeat ? .42f : .2f + danger * (.12f + .08f * pulse) + (boss ? .05f : 0) + .22f * roarPulse, k);
            if (next != vignette.intensity.value) vignette.intensity.value = next;
            var edge = Color.Lerp(vignette.color.value, defeat ? new Color(.25f, 0, .05f) : Color.Lerp(Color.black, new Color(.55f, 0, .05f), Mathf.Max(danger, roarPulse)), k);
            if (!edge.Equals(vignette.color.value)) vignette.color.value = edge;
            next = Mathf.Lerp(grade.saturation.value, defeat ? -55 : 8, k * .6f);
            if (next != grade.saturation.value) grade.saturation.value = next;
            next = Mathf.Lerp(aberration.intensity.value, defeat ? .55f + .3f * pulse : (boss ? .12f : 0) + .35f * roarPulse, k);
            if (next != aberration.intensity.value) aberration.intensity.value = next;
        }

        // ---- Bursts: a few long-lived world-space particle systems that emit where something happens (no object per hit).
        ParticleSystem flash, sparks, ring, smoke, shards, stars;
        readonly List<ParticleSystem> paced = new List<ParticleSystem>();
        ParticleSystem Burster(string name, Material material, ParticleSystemRenderMode mode, int max, float life, float speedMin, float speedMax,
            float gravity = 0, float radius = 0, float grow = 1, bool keep = false)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = true; main.duration = 1; main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .75f, life); main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.gravityModifier = gravity; main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = radius > 0; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = Mathf.Max(.01f, radius);
            var fade = ps.colorOverLifetime; fade.enabled = !keep;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.8f, .5f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            if (grow != 1)
            {
                var size = ps.sizeOverLifetime; size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, grow < 1 ? AnimationCurve.EaseInOut(0, 1, 1, grow) : new AnimationCurve(new Keyframe(0, 1 / grow, 0, 4 / grow), new Keyframe(1, 1)));
            }
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode; renderer.sharedMaterial = material; renderer.sortingFudge = -10;
            if (mode == ParticleSystemRenderMode.Stretch) { renderer.lengthScale = 1.5f; renderer.velocityScale = .06f; }
            ps.Play(); paced.Add(ps);
            return ps;
        }
        void BuildBursts()
        {
            flash = Burster("Flash", Tinted("FxGlow", new Color(1.8f, 1.8f, 1.8f)), ParticleSystemRenderMode.Billboard, 64, .22f, 0, 0, grow: 1.6f);
            sparks = Burster("Sparks", Tinted("FxSpark", new Color(2f, 2f, 2f)), ParticleSystemRenderMode.Stretch, 600, .45f, 4, 9, gravity: 1.4f, radius: .2f);
            ring = Burster("Ring", Tinted("FxRing", new Color(2.2f, 2.2f, 2.2f)), ParticleSystemRenderMode.HorizontalBillboard, 64, .42f, 0, 0, grow: 6f);
            smoke = Burster("Smoke", Tinted("FxSmoke", new Color(1, 1, 1, .8f)), ParticleSystemRenderMode.Billboard, 200, 1.1f, .4f, 1.4f, gravity: -.08f, radius: .35f, grow: 1.8f);
            shards = Burster("Shards", Tinted("FxShard", Color.white), ParticleSystemRenderMode.Billboard, 300, .7f, 3, 6.5f, gravity: 2.6f, radius: .15f, grow: .3f);
            stars = Burster("Stars", Tinted("FxStar", new Color(2, 2, 2)), ParticleSystemRenderMode.Billboard, 300, .8f, 1.5f, 4.5f, gravity: .4f, radius: .25f, grow: .2f);
            // The boss's entrance: a ring drawing in on the floor while it gathers, a ring rolling out at the camera as it roars.
            gather = Burster("Gather", Tinted("FxRing", new Color(2.2f, 2.2f, 2.2f)), ParticleSystemRenderMode.HorizontalBillboard, 32, .5f, 0, 0, grow: .12f);
            wave = Burster("Wave", Tinted("FxRing", new Color(2.2f, 2.2f, 2.2f)), ParticleSystemRenderMode.Billboard, 16, .55f, 0, 0, grow: 5f);
        }
        static void Emit(ParticleSystem ps, Vector3 at, Color color, float size, int count = 1)
        {
            if (!ps) return;
            var p = new ParticleSystem.EmitParams { position = at, startColor = color, startSize = size, applyShapeToPosition = true };
            ps.Emit(p, count);
        }
        // One particle sent off with its own velocity (a dust ring rolling out).
        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, Color color, float size)
        {
            if (!ps) return;
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startColor = color, startSize = size, applyShapeToPosition = true }, 1);
        }

        // ---- The boss's entrance (2026-12-03, '보스 등장 애니메이션인데 조금 더 웅장하면 좋을 거 같아'), on DefenseBossAura's
        // beats and GameClock (still behind the Esc menu): before it drops in, a rumble growing in the shake, dust and violet
        // sparks puffing up off the floor round its spawn and rings drawing in on it (BossBuildUp); its landing slams (two
        // rings out over the floor, a dust ring rolling out, chips of floor, a flash, a hard shake: BossLanded); its roar rolls
        // out (a ring at the camera, a red flash, a red pulse at the screen's edges with a colour split, the hardest shake:
        // BossRoared). Only the bursts above and the found materials (no new material: URP draws them).
        ParticleSystem gather, wave;
        static readonly Color Violet = new Color(.75f, .3f, 1), Dust = new Color(.6f, .55f, .66f, .6f), Rage = new Color(1, .22f, .25f);
        Vector3 buildAt; float buildFrom = -1, nextPuff, nextGather, roarPulse;
        public void BossBuildUp(Vector3 feet) { buildAt = feet; buildFrom = GameClock.Now; nextPuff = nextGather = 0; }
        void BuildUp()
        {
            if (buildFrom < 0) return;
            float t = GameClock.Now - buildFrom;
            if (t >= DefenseBossAura.DropAt) { buildFrom = -1; return; }
            float k = t / DefenseBossAura.DropAt;
            trauma = Mathf.Max(trauma, .3f + .45f * k); // the rumble: the shake is trauma², about 1 px growing to 6
            if (t >= nextPuff)
            {
                nextPuff = t + Mathf.Lerp(.14f, .05f, k);
                float angle = Random.value * Mathf.PI * 2, reach = Random.Range(.3f, 1.5f);
                var at = buildAt + new Vector3(Mathf.Cos(angle) * reach, .1f, Mathf.Sin(angle) * reach);
                Emit(smoke, at, Dust, Mathf.Lerp(.45f, .85f, k));
                Emit(sparks, at, Violet, .12f, 1 + (int)(3 * k));
            }
            if (t >= nextGather) { nextGather = t + .24f; Emit(gather, buildAt + Vector3.up * .06f, Violet, 4.5f + 2 * k); }
        }
        public void BossLanded(Vector3 feet, float height)
        {
            var floor = feet + Vector3.up * .08f;
            Emit(ring, floor, Violet, 10); Emit(ring, floor + Vector3.up * .02f, Color.white, 6.5f);
            Emit(flash, feet + Vector3.up * (height * .3f), Violet, 6); Emit(flash, feet + Vector3.up * .3f, Color.white, 3);
            for (int i = 0; i < 20; i++)
            {
                float angle = i * Mathf.PI * 2 / 20; var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Emit(smoke, feet + outward * .7f + Vector3.up * .25f, outward * Random.Range(2.2f, 3.2f) + Vector3.up * .3f, Dust, Random.Range(.7f, 1.1f));
            }
            Emit(shards, feet + Vector3.up * .3f, new Color(.45f, .48f, .6f), .3f, 22);
            Emit(sparks, feet + Vector3.up * .4f, Violet, .25f, 36);
            Kick(.8f); bloomKick = Mathf.Max(bloomKick, 1);
        }
        public void BossRoared(Vector3 feet, float height)
        {
            var chest = feet + Vector3.up * (height * .6f);
            Emit(wave, chest, Rage, height * 2.6f); Emit(wave, chest, Color.white, height * 1.6f);
            Emit(ring, feet + Vector3.up * .08f, Rage, 12);
            Emit(flash, chest, Rage, height * 2);
            Emit(sparks, chest, Violet, .2f, 30);
            Kick(.95f); roarPulse = 1; bloomKick = Mathf.Max(bloomKick, 1.2f);
        }
        static readonly Color Taunt = new Color(1, .22f, .15f), Error = new Color(1, .3f, .45f), Cyan = new Color(.35f, .9f, 1), Gold = new Color(1, .82f, .3f), Mint = new Color(.3f, 1, .7f), Ember = new Color(1, .55f, .2f);
        static Color Accent(EnemyType type) => type == EnemyType.Healer ? Mint : type == EnemyType.Shielder ? Cyan : type == EnemyType.Tank ? Ember :
            type == EnemyType.Fast ? new Color(.6f, .95f, 1) : type == EnemyType.Stack ? new Color(.8f, .6f, 1) : type == EnemyType.Queue ? Ember : Error;

        // ---- Enemies as last seen (the battle drops a killed one before its events are shown).
        struct Seen { public EnemyType type; public bool boss, chain; public Vector3 at; }
        readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
        Vector3 lastKill; bool lastKillSet;

        // Called by DefenseBattle for every combat event, after the views were synced.
        public void OnEvent(CombatEvent evt)
        {
            var sim = battle.Simulation; if (sim == null || !sim.Options.hitEffects) return;
            var at = DefenseViews.World(evt.Position, .6f);
            switch (evt.Kind)
            {
                case "killed":
                {
                    bool has = seen.TryGetValue(evt.Target, out var e);
                    if (has) at = e.at + Vector3.up * .6f;
                    lastKill = at; lastKillSet = true;
                    var color = has ? Accent(e.type) : Error;
                    if (has && e.boss)
                    {
                        Emit(flash, at + Vector3.up * .4f, Color.white, 7); Emit(flash, at, color, 10);
                        Emit(ring, DefenseViews.World(evt.Position, .08f), color, 12); Emit(ring, DefenseViews.World(evt.Position, .1f), Color.white, 7);
                        Emit(sparks, at, color, .35f, 60); Emit(shards, at, color, .35f, 40); Emit(smoke, at, new Color(.35f, .2f, .4f, .7f), 1.6f, 14);
                        Emit(stars, at, Gold, .5f, 30);
                        Kick(1); HitStop(.18f); bloomKick = 1.2f;
                        break;
                    }
                    if (has && e.chain) { Emit(sparks, at, color, .2f, 8); Emit(ring, DefenseViews.World(evt.Position, .08f), color, 2.2f); break; }
                    // The burst itself is DefenseHitVisuals' EnemyDeath (2026-12-04); here its colour: a ring, sparks and shards.
                    Emit(ring, DefenseViews.World(evt.Position, .08f), color, 3.4f);
                    Emit(sparks, at, color, .24f, 14); Emit(shards, at, color, .22f, 8);
                    if (has && e.type == EnemyType.Tank) { Emit(smoke, at, new Color(.5f, .4f, .35f, .6f), 1.1f, 5); Kick(.12f); }
                    break;
                }
                case "blast":
                    Emit(flash, at, Ember, 2.5f + evt.Radius * 1.4f); Emit(flash, at, Color.white, 1.6f);
                    Emit(ring, DefenseViews.World(evt.Position, .08f), Ember, evt.Radius * 2.3f);
                    Emit(sparks, at, Ember, .26f, 24); Emit(smoke, at, new Color(.45f, .4f, .38f, .7f), 1.2f, 7);
                    Kick(.22f);
                    break;
                case "leaked":
                    Emit(flash, at, Error, 3.2f); Emit(ring, DefenseViews.World(evt.Position, .08f), Error, 5);
                    Emit(sparks, at, Error, .25f, 18);
                    Kick(.45f);
                    break;
                case "stun": // the tank's block(): a red shout rolling out over the floor to its range (the taunt)
                    Emit(ring, DefenseViews.World(evt.Position, .06f), Taunt, evt.Radius * 2);
                    break;
                case "shield-break":
                    Emit(sparks, at + Vector3.up * .3f, Cyan, .22f, 16); Emit(ring, DefenseViews.World(evt.Position, .1f), Cyan, 2.6f); Kick(.1f);
                    break;
                case "guard-break": // a tank knocked back (its guard gone)
                    Emit(flash, at, Ember, 3); Emit(sparks, at, Ember, .26f, 22); Emit(smoke, at, new Color(.4f, .4f, .4f, .7f), 1.2f, 8); Kick(.35f);
                    break;
                case "wave-completed":
                    // The wave's last kill: a moment of slow motion, a white flash, a ring and stars where it fell.
                    var where = lastKillSet ? lastKill : at;
                    Emit(flash, where, Color.white, 5); Emit(ring, new Vector3(where.x, .1f, where.z), Color.white, 8);
                    Emit(stars, where, Gold, .45f, 30);
                    slowMo = 1.1f; Kick(.45f); bloomKick = Mathf.Max(bloomKick, .8f);
                    break;
            }
        }

        // ---- The map: props, dust.
        Transform mapRoot; DefenseSimulation mapFor;
        readonly List<(Renderer renderer, Color color, int role, float phase)> props = new List<(Renderer, Color, int, float)>();
        MaterialPropertyBlock block;
        ParticleSystem motes;
        readonly List<Object> mapMade = new List<Object>();

        void BuildMap(DefenseSimulation sim)
        {
            foreach (var o in mapMade) if (o) Destroy(o is Component c ? c.gameObject : o);
            mapMade.Clear(); props.Clear();
            if (motes) paced.Remove(motes);
            mapFor = sim;
            var core = battle.CoreModel;
            mapRoot = core ? core.root : null;
            if (mapRoot) Props(mapRoot);
            Motes(sim);
        }
        GameObject Made(string name) { var go = new GameObject(name); go.transform.SetParent(root, false); mapMade.Add(go); return go; }
        // The desk's glowing parts (Stage01 props: CyanGlow, AmberGlow, WhiteGlow) breathe, the monitor's and the core's
        // code lines (Coral/Gold/Azure/Mint under Monitor or CodeBase) blink like code being run, the coffee steams.
        void Props(Transform root)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.sharedMaterial || !r.sharedMaterial.HasProperty("_BaseColor")) continue;
                string n = r.gameObject.name; var parent = r.transform.parent ? r.transform.parent.name : "";
                bool core = parent.StartsWith("CodeBase") || n == "CodeBase";
                int role = n == "CyanGlow" || n == "WhiteGlow" ? (core ? 3 : 1) : n == "AmberGlow" ? 2 :
                    (n == "Coral" || n == "Gold" || n == "Azure" || n == "Mint") && (parent.StartsWith("Monitor") || core) ? 4 : 0;
                if (n == "Coffee") Steam(r.bounds);
                if (role != 0) props.Add((r, r.sharedMaterial.GetColor("_BaseColor"), role, Random.value * 6.28f));
                // No light pool under the desk lamp (2026-12-03, '조명에서 나오는 spot light를 삭제해').
            }
        }
        void Steam(Bounds cup)
        {
            var go = Made("Coffee steam");
            go.transform.position = new Vector3(cup.center.x, cup.max.y + .05f, cup.center.z);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.6f); main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, .45f);
            main.startSize = new ParticleSystem.MinMaxCurve(.25f, .4f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 20;
            main.startColor = new Color(1, 1, 1, .32f); main.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var emission = ps.emission; emission.rateOverTime = 3.5f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = Mathf.Max(.05f, cup.extents.x * .4f); shape.rotation = new Vector3(-90, 0, 0);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 2.2f));
            var noise = ps.noise; noise.enabled = true; noise.strength = .15f; noise.frequency = .6f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .25f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Tinted("FxSmoke", Color.white);
            ps.Play(); paced.Add(ps);
        }
        void Motes(DefenseSimulation sim)
        {
            var go = Made("Dust motes");
            var min = DefenseViews.World(sim.Setup.Min); var max = DefenseViews.World(sim.Setup.Max);
            go.transform.position = (min + max) / 2 + Vector3.up * 1.6f;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(5, 8); main.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .14f); main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 120;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .95f, .8f, .8f), new Color(.6f, .9f, 1, .8f));
            main.prewarm = true;
            var emission = ps.emission; emission.rateOverTime = 14;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(Mathf.Abs(max.x - min.x), 2.6f, Mathf.Abs(max.z - min.z));
            var noise = ps.noise; noise.enabled = true; noise.strength = .25f; noise.frequency = .3f;
            var fade = ps.colorOverLifetime; fade.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .3f), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Tinted("FxGlow", new Color(1.6f, 1.6f, 1.6f, 1));
            ps.Play(); paced.Add(ps); motes = ps;
        }
        // ---- Per frame.
        BattlePhase shownPhase = BattlePhase.Ready;
        Transform builtFor; CodingGame.Art.MapPainter.MapBuildSequence build; // the core model's map build, looked up when the model changes
        void LateUpdate()
        {
            var sim = battle ? battle.Simulation : null;
            if (sim == null) return;
            // Built once the map stands (its build animation raises and scales the tiles and props first).
            var core = battle.CoreModel;
            if (core != builtFor) { builtFor = core; build = core ? core.GetComponentInParent<CodingGame.Art.MapPainter.MapBuildSequence>() : null; }
            if ((sim != mapFor || (core ? core.root : null) != mapRoot) && !(build && build.IsAnimating)) BuildMap(sim);
            bool menu = GameClock.Paused;
            float real = menu ? 0 : Time.unscaledDeltaTime;
            // Hit-stop and slow motion on the real clock.
            if (hitStop > 0) { hitStop -= real; TimeScale = .05f; }
            else TimeScale = Mathf.MoveTowards(TimeScale, 1, real / .25f);
            if (slowMo > 0) slowMo -= real;
            EffectScale = slowMo > .45f ? .22f : slowMo > 0 ? Mathf.Lerp(1, .22f, slowMo / .45f) : 1;
            float pace = menu ? 0 : battle.ViewPace * EffectScale;
            foreach (var ps in paced) if (ps) { var main = ps.main; if (main.simulationSpeed != pace) main.simulationSpeed = pace; }
            Phase(sim);
            BuildUp();
            Shake(sim, real, Time.deltaTime * battle.ViewPace);
            Look(sim, real);
            Map(sim);
            seen.Clear();
            foreach (var e in sim.Enemies)
            {
                if (!e.Active) continue;
                var at = DefenseViews.World(e.Position);
                seen[e.Id] = new Seen { type = e.Spec.type, boss = e.Boss, chain = e.Chain != null, at = at };
                if (spawned.Add(e.Id)) Spawned(e, at);
            }
            if (sim.Phase == BattlePhase.Ready) { spawned.Clear(); lastKillSet = false; }
        }
        readonly HashSet<int> spawned = new HashSet<int>();
        void Spawned(EnemyState e, Vector3 at)
        {
            if (e.Boss && battle.BossEntering) return; // its entrance builds up and slams down instead (BossBuildUp, BossLanded)
            // A burst where it comes in.
            var color = Accent(e.Spec.type);
            Emit(flash, at + Vector3.up * .6f, new Color(1, .4f, .9f), e.Boss ? 6 : 2.2f);
            Emit(ring, at + Vector3.up * .08f, new Color(1, .35f, .85f), e.Boss ? 9 : 2.8f);
            Emit(sparks, at + Vector3.up * .5f, color, .18f, e.Boss ? 30 : 6);
            if (e.Boss) Kick(.6f);
        }
        void Phase(DefenseSimulation sim)
        {
            if (sim.Phase == shownPhase) return;
            if (sim.Phase == BattlePhase.Defeat) Kick(.9f);
            shownPhase = sim.Phase;
        }
        EnemyState BossOnRoad(DefenseSimulation sim)
        {
            foreach (var e in sim.Enemies) if (e.Active && e.Boss) return e;
            return null;
        }
        void Shake(DefenseSimulation sim, float real, float battleDelta)
        {
            trauma = Mathf.Max(0, trauma - real * 1.4f);
            bool still = real <= 0 || sim.Phase == BattlePhase.Paused;
            if (!still) shakeClock += real;
            float amp = still ? 0 : trauma * trauma * MaxShake;
            var s = new Vector2(Mathf.PerlinNoise(shakeClock * 21, 3.1f) - .5f, Mathf.PerlinNoise(7.7f, shakeClock * 21) - .5f) * (2 * amp);
            // The boss's footsteps: a jolt down and back 1.6 times a battle second, left and right foot by foot, while it walks.
            var boss = BossOnRoad(sim);
            bool walks = boss != null && sim.Phase == BattlePhase.Running && boss.BlockedBy == 0 && !boss.Stunned(sim.Time) && !battle.BossEntering;
            walking = Mathf.MoveTowards(walking, walks ? 1 : 0, real * 4);
            steps += battleDelta * 1.6f;
            float u = steps - Mathf.Floor(steps);
            float jolt = still ? 0 : walking * .0022f * Mathf.Exp(-7 * u) * Mathf.Sin(u * 45);
            s += new Vector2((Mathf.Floor(steps) % 2 == 0 ? .35f : -.35f) * jolt, -jolt);
            DefenseCameraLensOffset.Shake = s;
        }
        void Map(DefenseSimulation sim)
        {
            if (props.Count == 0) return;
            int full = Mathf.Max(1, sim.Setup.BaseHealth);
            float health = Mathf.Clamp01(sim.BaseHealth / (float)full), t = Time.unscaledTime;
            foreach (var (r, color, role, phase) in props)
            {
                if (!r) continue;
                Color c = color;
                switch (role)
                {
                    case 1: c *= 1.5f + .45f * Mathf.Sin(t * 2.1f + phase); break;
                    case 2: c *= 1.6f + .25f * Mathf.Sin(t * 1.3f + phase); break;
                    case 3: c = Color.Lerp(new Color(1, .25f, .2f), color, health) * (1.7f + (health < .35f ? .9f * Mathf.PerlinNoise(t * 8, phase) : .25f * Mathf.Sin(t * 2 + phase))); break;
                    case 4: c *= Mathf.Sin(t * 2.6f + phase) > -.2f ? 1.35f : .55f; break;
                }
                c.a = color.a;
                block.SetColor("_BaseColor", c); r.SetPropertyBlock(block);
            }
        }

        void OnDisable() => DefenseCameraLensOffset.Shake = Vector2.zero;
        void OnDestroy()
        {
            foreach (var o in made) if (o) Destroy(o);
            DefenseCameraLensOffset.Shake = Vector2.zero;
        }
    }
}

using UnityEngine;

namespace CodingGame.Defense
{
    // Uses the ordinary enemy model; only the marked boss receives this visual treatment. The violet motes and light
    // are a prefab (Resources/Effects/BossAura, Tools/Optimize/Stage Visuals) copied onto the boss; only without it are
    // they built here.
    public sealed class DefenseBossAura : MonoBehaviour
    {
        Light glow;
        static GameObject visual;
        static bool looked;
        Vector3 fullScale;
        // The grow-in, motes and flicker run on the battle clock (the enemy view's pace): still while paused, faster at 2x-5x.
        DefenseActorView view;
        ParticleSystem[] motes;
        float clock, shownPace = 1;
        // The entrance (2026-12-02, '보스 출현할때 소리를 지른다는 등의 등장 애니메이션 ... 뒤돌아 있는 상태는 고쳐줘'): the battle
        // stands still for it (DefenseBattle.bossEntranceUntil) and the boss, made before its first step, faced away from the
        // camera. It turns to face Viewer, roars at RoarAt (a swell, the camera's kick and its growl, Roared), and turns back
        // down its road when the entrance ends (heading: the way the battle faced it before adding this, down its road from its
        // entrance), then the way it walks. On GameClock, as the entrance's hold is, so 2x-5x does not hurry it.
        // Grander (2026-12-03, '보스 등장 애니메이션인데 조금 더 웅장하면 좋을 거 같아'): it only scaled up where it stood. Now it is
        // not there while the battle's effects gather at its spawn (DefenseBattleFx.BossBuildUp); at DropAt it falls in from
        // DropHeight at full size, drawn out, already turned to the camera, and slams down at LandAt (Landed: the slam's rings,
        // dust and thud, the lens's kick), squashed for SquashSeconds; at RoarAt it roars (Roared).
        public Transform Viewer;
        public bool Entrance;
        // Where it stands (on the ground, not lifted by the fall) and its full height: the slam's and the roar's bursts go by them.
        public System.Action<Vector3, float> Landed, Roared;
        // The entrance's beats, in seconds from the boss's first frame. The battle's hold (DefenseBossWarning.Seconds is
        // EntranceSeconds), the camera's way back (CameraBackAt) and the WARNING's middle band (folded away by then) count from
        // the same frame.
        public const float DropAt = .95f, DropSeconds = .28f, LandAt = DropAt + DropSeconds, RoarAt = 1.8f, RoarSeconds = .6f,
            CameraBackAt = 2.75f, EntranceSeconds = 3.4f;
        // How much bigger the roar swells it at its height (the camera's shot leaves it the room under the WARNING band).
        public const float RoarSwell = .2f;
        const float Grow = 1.65f, DropHeight = 7, SquashSeconds = .28f, TurnDegrees = 420; // a second
        // Its violet light, at half its height (inside its waist) over where it stands (2026-12-04, '보스 보라색 이펙은 버그난 거
        // 같아 확인하고 제대로 수정해줘'). It sat .13 over the floor between its feet: a point light falls off as 1/d², so the
        // floor under it took about 60 times its intensity and burned white, and the inside of its feet with it. From half its
        // height the floor round it gets a soft violet pool. Never lower than half its full height, so it does not sink to the
        // floor while the boss is shrunk (before it drops in, growing in).
        const float GlowShare = .5f;
        // Stage 2's pod (2026-12-05, '2스보스 등장애니메이션으로 적용해': BossTransformOnly, 보스 2번 포드 변신형): a model whose
        // animator has a SpawnTransform state drops in by its own clip: an armoured pod falls, lands at PodLand, opens into the
        // boss by PodFormed, its shell sinks into the floor by PodShellGone, and the clip ends at PodClip. The clip starts at
        // PodStartAt, so the pod lands on LandAt's slam as the drop did; the boss roars once it has its form, the camera comes back
        // when the shell is gone, and the battle holds until it stands. No lift, stretch, squash or swell here: the clip has the fall.
        static readonly int SpawnState = Animator.StringToHash("SpawnTransform");
        const float PodLand = .8f, PodFormed = 2.95f, PodShellGone = 4.85f, PodClip = 5f, PodStartAt = LandAt - PodLand;
        Animator podAnimator;
        public bool Pod => podAnimator;
        // All its clip lays on the floor round its feet (the shell open flat), in the model's own units with its front +Z, from the
        // clip's vertices; Footprint is that at its full size in the world. DefenseBattle sets it down where it misses the spawn gate.
        static readonly Rect PodFloor = Rect.MinMaxRect(-2.56f, -2.83f, 2.56f, 2.74f);
        public Rect Footprint { get; private set; }
        // Its clip stands at its first frame (DefenseBattle gives its view pace 0) and it is not there until PodStartAt.
        public bool Held => Pod && Entrance && GameClock.Now - enteredAt < PodStartAt;
        float RoarTime => Pod ? PodStartAt + PodFormed : RoarAt;
        // When the battle's camera comes back and when the battle goes on, from its first frame.
        public float CameraBack => Pod ? PodStartAt + PodShellGone : CameraBackAt;
        public float EntranceEnd => Pod ? Mathf.Max(PodStartAt + PodClip, CameraBack + EntranceSeconds - CameraBackAt) : EntranceSeconds;
        float enteredAt; bool landed, roared;
        Quaternion shownTurn, heading;
        Vector3 ground, shownAt;
        // Its full size (its renderers at the prefab's scale, times Grow), measured before it is shrunk: the camera frames it by it.
        public float Height { get; private set; } = 2.4f;
        public float Radius { get; private set; } = .9f;
        // Standing at its full size: grown in, or (entering) landed and its squash over.
        public bool Grown => Entrance ? GameClock.Now - enteredAt >= LandAt + SquashSeconds : clock >= 1.15f;
        void Awake()
        {
            Measure();
            var animator = GetComponentInChildren<Animator>();
            if (animator && animator.HasState(0, SpawnState))
            {
                podAnimator = animator;
                float size = animator.transform.lossyScale.x * Grow;
                Footprint = new Rect(PodFloor.position * size, PodFloor.size * size);
            }
            fullScale = transform.localScale * Grow;
            transform.localScale = fullScale * .08f;
            enteredAt = GameClock.Now; shownTurn = heading = transform.rotation; ground = shownAt = transform.position;
            view = GetComponent<DefenseActorView>();
            if (!looked) { visual = Resources.Load<GameObject>("Effects/BossAura"); looked = true; }
            if (visual)
            {
                var made = Instantiate(visual, transform, false); made.name = "Boss aura";
                glow = made.GetComponentInChildren<Light>();
            }
            else Build(transform, out glow);
            motes = GetComponentsInChildren<ParticleSystem>(true);
        }
        // The model's height over its feet and its reach round them (its mesh renderers only: the beam and effects are not it).
        void Measure()
        {
            Bounds? hull = null;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled) continue;
                if (hull is Bounds h) { h.Encapsulate(r.bounds); hull = h; } else hull = r.bounds;
            }
            if (!(hull is Bounds b)) return;
            var feet = transform.position;
            Height = Mathf.Max(.5f, (b.max.y - feet.y) * Grow);
            Radius = Mathf.Max(.3f, Mathf.Max(Mathf.Max(b.max.x - feet.x, feet.x - b.min.x), Mathf.Max(b.max.z - feet.z, feet.z - b.min.z)) * Grow);
        }
        // The entrance again from its first beat (the editor's replay, DefenseBattle.EditorReplayBossEntrance).
        public void Replay()
        {
            Entrance = true; enteredAt = GameClock.Now; landed = roared = false;
            if (Pod) podAnimator.Play(SpawnState, 0, 0);
        }
        // The visuals under parent (the boss, or the prefab's root when the editor saves them).
        // The motes' ring lies flat round its feet and grows with it (2026-12-04, '보스 보라색 이펙은 버그난 거 같아 확인하고
        // 제대로 수정해줘'): a donut stands upright unless turned (its ring is in its own XY plane), so it was an arch through the
        // legs, half under the floor; and it kept its own size (radius .63) whatever the boss's, inside the big boss's feet.
        public static void Build(Transform parent, out Light glow)
        {
            var aura = new GameObject("Boss violet aura");
            aura.transform.SetParent(parent, false);
            aura.transform.localPosition = Vector3.up * .2f;
            var particles = aura.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = true;
            main.duration = 2;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .48f);
            main.startSize = new ParticleSystem.MinMaxCurve(.08f, .21f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.72f, .26f, 1f, .75f), new Color(.16f, .9f, 1f, .5f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = particles.emission;
            emission.rateOverTime = 32;
            emission.SetBursts(new[] { new ParticleSystem.Burst(.12f, 56) });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = .63f;
            shape.donutRadius = .18f;
            shape.rotation = new Vector3(-90, 0, 0);
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.85f, .25f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            // The motes' soft violet glow (2026-12-02): a particle system added in code has no material, which URP drew as
            // magenta squares (the saved prefab had kept that empty slot since 11-08).
            aura.GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("Effects/BossAuraMotes");
            particles.Play();

            // Its light on its own object, placed at GlowShare of its height (LateUpdate), not on the motes' at the floor.
            var light = new GameObject("Boss violet glow");
            light.transform.SetParent(parent, false);
            light.transform.localPosition = Vector3.up * 1.2f;
            glow = light.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(.49f, .16f, 1f);
            glow.range = 3.2f;
            glow.intensity = 1.8f;
            glow.shadows = LightShadows.None;
        }

        void Update()
        {
            float pace = view ? view.Pace : 1;
            if (pace != shownPace) { shownPace = pace; foreach (var p in motes) { var main = p.main; main.simulationSpeed = pace; } }
            clock += Time.deltaTime * pace;
            float since = GameClock.Now - enteredAt, roar = Entrance && !Pod ? Mathf.Clamp01((since - RoarAt) / RoarSeconds) : 0;
            float swell = roar > 0 && roar < 1 ? 1 + RoarSwell * Mathf.Sin(Mathf.PI * roar) : 1;
            transform.localScale = Vector3.Scale(fullScale, Shape(since)) * swell;
            if (Entrance && !landed && since >= LandAt)
            {
                landed = true; Landed?.Invoke(ground, Height);
                foreach (var p in motes) p.Emit(30); // its motes knocked up off it
            }
            if (Entrance && !roared && since >= RoarTime)
            {
                roared = true; Roared?.Invoke(ground, Height);
                foreach (var p in motes) p.Emit(60); // a puff of its motes with the roar
            }
            // Its light gathers at the spawn through the build-up (it is not there yet) and flares as it lands.
            float gathered = Entrance && since < DropAt ? since / DropAt : 1, flare = Entrance && since >= LandAt ? 3 * Mathf.Exp(-(since - LandAt) * 5) : 0;
            if (glow) glow.intensity = (1.6f + .45f * Mathf.Sin(clock * 3.2f)) * (1 + 1.5f * (swell - 1) / .2f) * gathered + flare;
        }
        // Its shape: grown in on the battle clock as before; entering, not there until DropAt (1% of its size), drawn out while it
        // falls, squashed flat for a moment as it lands and back up.
        Vector3 Shape(float since)
        {
            if (!Entrance) return Vector3.one * Mathf.SmoothStep(.08f, 1f, Mathf.Clamp01(clock / 1.15f));
            if (Pod) return Vector3.one * (since < PodStartAt ? .01f : 1);
            if (since < DropAt) return Vector3.one * .01f;
            if (since < LandAt) return new Vector3(.88f, 1.18f, .88f);
            float v = (since - LandAt) / SquashSeconds;
            if (v >= 1) return Vector3.one;
            float thump = Mathf.Sin(Mathf.PI * v) * (1 - v);
            return new Vector3(1 + .22f * thump, 1 - .3f * thump, 1 + .22f * thump);
        }
        // After the enemy view's SyncEnemy (which places it, faces it the way it stepped, and leaves it be while it stands):
        // falling, it is lifted over where the battle put it this frame (falling faster and faster, DropHeight up at DropAt, on
        // the ground at LandAt); a position other than the one written here last frame is the battle's.
        // Through the entrance it faces the viewer, then its heading (down its road until it steps, then the way it walks): it
        // drops in already turned to the viewer, then turns at TurnDegrees a second instead of snapping round. A rotation other
        // than the one written here last frame is a step's.
        void LateUpdate()
        {
            float since = GameClock.Now - enteredAt;
            if (transform.position != shownAt) ground = transform.position;
            float fall = Entrance && !Pod && since >= DropAt && since < LandAt ? (since - DropAt) / DropSeconds : 1;
            transform.position = shownAt = ground + Vector3.up * (DropHeight * (1 - fall * fall));
            if (glow) glow.transform.position = shownAt + Vector3.up * (Height * GlowShare * Mathf.Max(1, transform.localScale.y / fullScale.y));
            if (Quaternion.Angle(transform.rotation, shownTurn) > .01f) heading = transform.rotation;
            Quaternion want = heading;
            bool facing = Entrance && Viewer && since < EntranceSeconds;
            if (facing)
            {
                var toward = Viewer.position - transform.position; toward.y = 0;
                if (toward.sqrMagnitude > 1e-4f) want = Quaternion.LookRotation(toward);
            }
            shownTurn = facing && since < LandAt ? want : Quaternion.RotateTowards(shownTurn, want, TurnDegrees * Time.deltaTime);
            transform.rotation = shownTurn;
        }
    }
}

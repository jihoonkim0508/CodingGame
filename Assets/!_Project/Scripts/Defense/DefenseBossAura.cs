using UnityEngine;

namespace CodingGame.Defense
{
    // Uses the ordinary enemy model; only the marked boss receives this visual treatment. The violet motes, light and halo
    // are a prefab (Resources/Effects/BossAura, Tools/Optimize/Stage Visuals) copied onto the boss; only without it are
    // they built here.
    public sealed class DefenseBossAura : MonoBehaviour
    {
        Light glow;
        LineRenderer halo;
        Material haloMaterial;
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
        public Transform Viewer;
        public bool Entrance;
        public System.Action Roared;
        const float RoarAt = 1.25f, RoarSeconds = .45f, EntranceSeconds = 2.9f, TurnDegrees = 420; // a second
        float enteredAt; bool roared;
        Quaternion shownTurn, heading;
        void Awake()
        {
            fullScale = transform.localScale * 1.65f;
            transform.localScale = fullScale * .08f;
            enteredAt = GameClock.Now; shownTurn = heading = transform.rotation;
            view = GetComponent<DefenseActorView>();
            if (!looked) { visual = Resources.Load<GameObject>("Effects/BossAura"); looked = true; }
            if (visual)
            {
                var made = Instantiate(visual, transform, false); made.name = "Boss aura";
                glow = made.GetComponentInChildren<Light>(); halo = made.GetComponentInChildren<LineRenderer>();
            }
            else Build(transform, out glow, out halo, out haloMaterial);
            motes = GetComponentsInChildren<ParticleSystem>(true);
        }
        // The visuals under parent (the boss, or the prefab's root when the editor saves them).
        public static void Build(Transform parent, out Light glow, out LineRenderer halo, out Material haloMaterial)
        {
            var aura = new GameObject("Boss violet aura");
            aura.transform.SetParent(parent, false);
            aura.transform.localPosition = Vector3.up * .08f;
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
            var emission = particles.emission;
            emission.rateOverTime = 32;
            emission.SetBursts(new[] { new ParticleSystem.Burst(.12f, 56) });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = .63f;
            shape.donutRadius = .18f;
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

            glow = aura.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(.49f, .16f, 1f);
            glow.range = 2.6f;
            glow.intensity = 1.8f;
            glow.shadows = LightShadows.None;

            haloMaterial = new Material(Shader.Find("Sprites/Default"));
            var ring = new GameObject("Boss violet halo");
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = Vector3.up * .55f;
            halo = ring.AddComponent<LineRenderer>();
            halo.sharedMaterial = haloMaterial;
            halo.useWorldSpace = false;
            halo.loop = true;
            halo.positionCount = 64;
            halo.widthMultiplier = .055f;
            halo.numCornerVertices = 2;
            halo.startColor = halo.endColor = new Color(.85f, .35f, 1f, .85f);
            for (int i = 0; i < halo.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / halo.positionCount;
                halo.SetPosition(i, new Vector3(Mathf.Cos(angle) * .86f, 0, Mathf.Sin(angle) * .86f));
            }
        }

        void Update()
        {
            float pace = view ? view.Pace : 1;
            if (pace != shownPace) { shownPace = pace; foreach (var p in motes) { var main = p.main; main.simulationSpeed = pace; } }
            clock += Time.deltaTime * pace;
            float since = GameClock.Now - enteredAt, roar = Entrance ? Mathf.Clamp01((since - RoarAt) / RoarSeconds) : 0;
            float swell = roar > 0 && roar < 1 ? 1 + .2f * Mathf.Sin(Mathf.PI * roar) : 1;
            transform.localScale = fullScale * Mathf.SmoothStep(.08f, 1f, Mathf.Clamp01(clock / 1.15f)) * swell;
            if (Entrance && !roared && since >= RoarAt)
            {
                roared = true; Roared?.Invoke();
                foreach (var p in motes) p.Emit(40); // a puff of its motes with the roar
            }
            if (glow) glow.intensity = (1.6f + .45f * Mathf.Sin(clock * 3.2f)) * (1 + 1.5f * (swell - 1) / .2f);
            if (halo) halo.widthMultiplier = .05f + .015f * Mathf.Sin(clock * 3.2f);
        }
        // After the enemy view's SyncEnemy (which faces it the way it stepped, and leaves it be while it stands): through the
        // entrance it faces the viewer, then its heading (down its road until it steps, then the way it walks), turning at
        // TurnDegrees a second instead of snapping round. A rotation other than the one written here last frame is a step's.
        void LateUpdate()
        {
            if (Quaternion.Angle(transform.rotation, shownTurn) > .01f) heading = transform.rotation;
            Quaternion want = heading;
            if (Entrance && Viewer && GameClock.Now - enteredAt < EntranceSeconds)
            {
                var toward = Viewer.position - transform.position; toward.y = 0;
                if (toward.sqrMagnitude > 1e-4f) want = Quaternion.LookRotation(toward);
            }
            shownTurn = Quaternion.RotateTowards(shownTurn, want, TurnDegrees * Time.deltaTime);
            transform.rotation = shownTurn;
        }

        void OnDestroy()
        {
            if (haloMaterial) Destroy(haloMaterial);
        }
    }
}

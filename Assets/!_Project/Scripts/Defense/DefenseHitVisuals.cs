using System;
using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Defense
{
    [Serializable]
    sealed partial class DefenseHitVisuals
    {
        [SerializeField] ParticleSystem prefab;
        [SerializeField] ParticleSystem slashPrefab; // Super Anime FX DefaultSlash_Rotation, one turn (Resources/Effects/SlashRotationOnce, planner)
        [SerializeField] DefenseRangeRing hitRangePrefab;
        [SerializeField, Min(.01f)] float lifetime = 1.5f;
        // Ranged attack (2026-12-04, Defense/Effects copies): Laser_Blue_Medium's flare at the muzzle and shot flying to the target,
        // the same pack's Laser_Blue_Big_Impact where it lands, its burst turned towards the camera (ShotImpact; 2026-12-04,
        // '원거리 타격 이펙트 적용이 아직 안 됐어 확인하고 적용해', in place of Super Anime FX's Hit_Pierce that hardly showed).
        // DefenseShotLooks.Look picks it (Current) or one of the looks built in code (원거리 발사 시안, 2026-12-04;
        // DefenseHitVisuals.Looks.cs); the game draws the railgun since 2026-12-05 ('4번 이펙트로 진행해줘'), these only for Current.
        [SerializeField] ParticleSystem shotPrefab, shotFlarePrefab, shotImpactPrefab;
        // An enemy's fall (Defense/Effects/EnemyDeath, Stylized Projectile Pack's Bullet_BlazingRed_Big_Impact); none: only DefenseBattleFx's burst.
        [SerializeField] ParticleSystem deathPrefab;
        // The slash is one flat ring round the robot that sweeps once: at scale 1 its outer edge is 3 from the centre, it shows
        // from about .1 s to .45 s and is fullest about .25 s in. Scaled so the outer edge is the attack range, started so it
        // is fullest as the strike lands.
        const float SlashOuterRadius = 3f;
        const float SlashLead = .25f;
        const float InFront = .7f;
        readonly List<(float wait, Action show)> delayed = new List<(float, Action)>();
        readonly List<(ParticleSystem shot, Vector3 target, float speed, Quaternion rotation)> shots = new List<(ParticleSystem, Vector3, float, Quaternion)>();
        readonly List<(ParticleSystem effect, float remaining)> active = new List<(ParticleSystem, float)>();
        readonly List<(DefenseRangeRing ring, float remaining)> hitRanges = new List<(DefenseRangeRing, float)>();
        public DefenseTestOptions Options { get; set; } = new DefenseTestOptions();
        Action<ParticleSystem> giveBack; // made once: a method group converts to a new delegate on every call
        // Effects are made per hit, slash and shot; a finished one waits switched off for the next of its kind (13차 133).
        readonly Dictionary<ParticleSystem, Stack<ParticleSystem>> pools = new Dictionary<ParticleSystem, Stack<ParticleSystem>>();
        readonly Dictionary<ParticleSystem, ParticleSystem> made = new Dictionary<ParticleSystem, ParticleSystem>();
        ParticleSystem Take(ParticleSystem effectPrefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            ParticleSystem effect = null;
            if (pools.TryGetValue(effectPrefab, out var pool))
                while (pool.Count > 0 && !effect) effect = pool.Pop();   // one destroyed with its old parent is skipped
            if (effect)
            {
                effect.transform.SetParent(parent, false);
                effect.transform.SetPositionAndRotation(position, rotation);
                effect.transform.localScale = effectPrefab.transform.localScale;
                effect.gameObject.SetActive(true);
            }
            else { effect = UnityEngine.Object.Instantiate(effectPrefab, position, rotation, parent); made[effect] = effectPrefab; }
            effect.Simulate(0, true, true, false);
            return effect;
        }
        void Return(ParticleSystem effect)
        {
            if (!effect) return;
            if (!made.TryGetValue(effect, out var origin)) { UnityEngine.Object.Destroy(effect.gameObject); return; }
            effect.Clear(true); effect.gameObject.SetActive(false);
            if (!pools.TryGetValue(origin, out var pool)) pools[origin] = pool = new Stack<ParticleSystem>();
            pool.Push(effect);
        }
        // Loading (DefenseBattle.WarmPools): each effect's first copies, a moment into their play so there is something to
        // draw, one at a time for the caller to spread over frames; EndWarm (and Clear) parks them. monsters: the casts too.
        readonly List<ParticleSystem> warm = new List<ParticleSystem>();
        public IEnumerable<ParticleSystem> Warm(Transform parent, Vector3 at, int copies, bool monsters)
        {
            var kinds = new List<ParticleSystem> { prefab, slashPrefab, deathPrefab };
            // The shot look in play (the railgun's since 2026-12-05); the laser's prefabs only when it draws them (Current, or a
            // look that could not be built).
            if (DefenseShotLooks.Ready(DefenseShotLooks.Look)) DefenseShotLooks.AddTemplates(DefenseShotLooks.Look, kinds);
            else kinds.AddRange(new[] { shotPrefab, shotFlarePrefab, shotImpactPrefab });
            if (monsters) foreach (var named in new[] { "HealPulse", "ShieldCast", "BlockedSpark" })
                { var cast = DefenseActorView.Effect(named); if (cast) kinds.Add(cast.GetComponent<ParticleSystem>()); }
            foreach (var kind in kinds)
                for (int i = 0; kind && i < copies; i++)
                {
                    var effect = Take(kind, at, kind.transform.rotation, parent);
                    effect.Simulate(.1f, true, false, false); warm.Add(effect);
                    yield return effect;
                }
        }
        public void EndWarm() { foreach (var effect in warm) Return(effect); warm.Clear(); }
        bool showHitRanges;
        DefenseRangeRing areaRing;
        float areaSeconds;
        public bool IsConfigured => prefab && slashPrefab && hitRangePrefab && shotPrefab && shotFlarePrefab && shotImpactPrefab && lifetime > 0 && !float.IsInfinity(lifetime);
        public void SetHitRangesVisible(bool visible)
        {
            showHitRanges = visible;
            if (!visible) ClearRanges();
        }
        void ClearRanges()
        {
            foreach (var (ring, _) in hitRanges) if (ring) { ring.Hide(); UnityEngine.Object.Destroy(ring.gameObject); }
            hitRanges.Clear();
        }

        public void Show(CombatEvent evt, Transform parent, Vector3 offset, Quaternion rotation,
            DefenseActorView source, DefenseRangeRing area)
        {
            var position = offset + DefenseViews.World(evt.Position);
            // The shooter's laser impact (on arrival, with the damage) replaces the generic hit spark.
            bool laser = source && source.HasMuzzle;
            if (source && Options.launchEffects)
            {
                if (evt.Kind == "launch") source.AimAt(position);
                else if (evt.Kind == "slash") source.Spin(position, evt.Seconds);
                else if (evt.Kind == "shot") Fire(source, position + Vector3.up * .45f, evt.Seconds, rotation, parent, evt.Source, evt.Target);
                else if (evt.Kind == "stun") source.AimAt(position); // block(): the shield raise (its hit is close, no beam)
                else if (!evt.Melee && evt.Kind == "hit" && !laser) source.FireAt(position); // a shooter's shot already flew there
            }
            if (Options.ranges && area && evt.Radius > 0 && evt.Kind != "slash")
            {
                areaRing = area;
                // Green for a Healer's heal, blue for a Shielder's shield, red for a tank's guard breaking, orange for the rest.
                areaRing.Show(position, evt.Radius, evt.Kind == "heal" ? new Color(.4f, 1, .5f) : evt.Kind == "shield" ? new Color(.4f, .7f, 1) :
                    evt.Kind == "guard-break" ? DefenseHealthBars.KnockedColor : new Color(1, .65f, .25f));
                areaSeconds = evt.Kind == "guard-break" ? .6f : .25f;
                if (evt.Kind == "guard-break" && source) source.Flash();
            }
            // A drafted look's shot lands (DefenseShotLooks, 2026-12-04): its beam or bolt and its own impact.
            if (laser && (evt.Kind == "hit" || evt.Kind == "projectile-hit") && LandLook(evt, offset, rotation, parent)) return;
            // Started so it is fullest as the strike lands.
            if (evt.Kind == "slash") { Later(evt.Seconds - SlashLead, () => Slash(evt, parent, offset)); return; }
            if (!Options.hitEffects) return;
            // The hit, impact and fall bursts stand a little in front of the enemy (towards the camera): their soft particles fade
            // where they meet a model, so inside its body they hardly showed.
            var front = rotation * Vector3.back * InFront;
            if (evt.Kind == "killed") { if (deathPrefab) Play(active, deathPrefab, offset + DefenseViews.World(evt.Position, .45f) + front, rotation, parent); return; }
            // The 2-4 / 3-4 monsters' events (Resources/Effects/Monsters): a heal or shield cast round the caster, the spark of a
            // hit on a centipede segment or book that is not the open end.
            var named = evt.Kind == "heal" ? "HealPulse" : evt.Kind == "shield" ? "ShieldCast" : evt.Kind == "blocked" ? "BlockedSpark" : null;
            var monsterEffect = named == null ? null : DefenseActorView.Effect(named);
            if (monsterEffect) { Play(active, monsterEffect.GetComponent<ParticleSystem>(), offset + DefenseViews.World(evt.Position, named == "BlockedSpark" ? .35f : .05f), Quaternion.identity, parent); return; }
            if ((evt.Kind != "hit" && evt.Kind != "projectile-hit") || evt.Amount <= 0) return;
            // The laser's impact is drawn where the enemy is when the hit lands, not where it was at launch.
            if (laser) { Play(active, shotImpactPrefab, offset + DefenseViews.World(evt.Position, .45f) + Scatter() + front, rotation, parent); return; }
            // Manual simulation keeps every child particle in sync with battle pause and speed.
            Play(active, prefab, offset + DefenseViews.World(evt.Position, .45f) + Scatter() + front, rotation, parent);
        }
        // A random nudge round a hit point, so hits landing together on one enemy (two warriors' 7s) burst and number
        // apart instead of exactly on top of each other. Visuals only: UnityEngine.Random never touches the simulation.
        internal static Vector3 Scatter()
        {
            var flat = UnityEngine.Random.insideUnitCircle * .35f;
            return new Vector3(flat.x, UnityEngine.Random.Range(-.1f, .15f), flat.y);
        }
        void Later(float wait, Action show)
        {
            if (wait > 0) delayed.Add((wait, show)); else show();
        }
        void Slash(CombatEvent evt, Transform parent, Vector3 offset)
        {
            var origin = offset + DefenseViews.World(evt.Origin, .1f);
            if (Options.slashEffects)
            {
                // Stepped by Tick with the other particle effects, so it keeps to battle pause and speed.
                var slash = Take(slashPrefab, origin + Vector3.up * .35f, slashPrefab.transform.rotation, parent);
                slash.transform.localScale = slashPrefab.transform.localScale * (evt.Radius / SlashOuterRadius);
                active.Add((slash, lifetime));
            }
            if (showHitRanges)
            {
                var ring = UnityEngine.Object.Instantiate(hitRangePrefab, parent);
                ring.Show(origin + Vector3.up * .005f, evt.Radius, Color.cyan);
                hitRanges.Add((ring, .6f));
            }
        }

        // Flies for the simulation's flight time, so it lands with the damage. shooter, aimed: the shot's ids (its hit's).
        void Fire(DefenseActorView source, Vector3 target, float seconds, Quaternion rotation, Transform parent, int shooter, int aimed)
        {
            source.AimAt(target);
            if (FireLook(source, target, seconds, parent, shooter, aimed)) return;
            var from = source.Muzzle;
            var facing = Quaternion.LookRotation(target - from);
            Play(active, shotFlarePrefab, from, facing, parent);
            var flying = Take(shotPrefab, from, facing, parent);
            shots.Add((flying, target, Vector3.Distance(from, target) / Mathf.Max(seconds, .01f), rotation));
        }
        void Play(List<(ParticleSystem, float)> list, ParticleSystem effectPrefab, Vector3 position, Quaternion rotation, Transform parent)
        {
            list.Add((Take(effectPrefab, position, rotation, parent), lifetime));
        }

        public void Tick(float elapsed)
        {
            if (elapsed <= 0) return;
            for (int i = delayed.Count - 1; i >= 0; i--)
            {
                var (wait, show) = delayed[i];
                if ((wait -= elapsed) > 0) { delayed[i] = (wait, show); continue; }
                delayed.RemoveAt(i);
                show();
            }
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var (flying, target, speed, rotation) = shots[i];
                if (!flying) { shots.RemoveAt(i); continue; }
                flying.transform.position = Vector3.MoveTowards(flying.transform.position, target, speed * elapsed);
                flying.Simulate(elapsed, true, false, false);
                if (flying.transform.position != target) continue;
                Return(flying);
                shots.RemoveAt(i);
            }
            TickLooks(elapsed);
            areaSeconds -= elapsed;
            if (areaRing && areaSeconds <= 0) areaRing.Hide();
            // Simulate leaves systems paused, so IsAlive remains true after their last particle; expire by time instead.
            foreach (var (effect, _) in active) effect.Simulate(elapsed, true, false, false);
            Expire(active, elapsed, giveBack ??= Return);
            Expire(hitRanges, elapsed, ring => UnityEngine.Object.Destroy(ring.gameObject)); // debug rings only
        }
        static void Expire<T>(List<(T, float)> items, float elapsed, Action<T> done) where T : Component
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var (item, remaining) = items[i];
                remaining -= elapsed;
                if (remaining > 0) { items[i] = (item, remaining); continue; }
                done(item);
                items.RemoveAt(i);
            }
        }

        public void Clear()
        {
            areaSeconds = 0;
            delayed.Clear(); EndWarm();
            if (areaRing) areaRing.Hide();
            foreach (var (effect, _) in active) Return(effect);
            active.Clear();
            foreach (var (flying, _, _, _) in shots) Return(flying);
            shots.Clear();
            ClearLooks();
            ClearRanges();
        }
    }
}

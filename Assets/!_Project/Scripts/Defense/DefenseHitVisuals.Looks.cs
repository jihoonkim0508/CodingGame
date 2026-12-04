using System.Collections.Generic;
using UnityEngine;
using Part = CodingGame.Defense.DefenseShotLooks.Part;

namespace CodingGame.Defense
{
    // The drafted shot looks in flight and landing (DefenseShotLooks; 원거리 발사 시안, 2026-12-04). A shot flies for the
    // simulation's flight (the "shot" event's Seconds): each look's last round, bolt or beam reaches the enemy with its
    // "projectile-hit", where the look's impact is drawn; the hit and its time are the simulation's as before. The effects come
    // from the same pools as the laser's (Take/Return) and the lines' points are set in place, so once warm a shot makes nothing.
    sealed partial class DefenseHitVisuals
    {
        // One round of a shot. age runs from the shot (a volley's later rounds start below 0); hold: its seconds at the muzzle
        // before it flies (the plasma orb swelling); travel: its flight after that; final: the round the hit lands with.
        struct Flight
        {
            public ShotLook look;
            public ParticleSystem body; // the orb, tracer or bolt; the railgun's charge
            public DefenseActorView source;
            public Transform parent;
            public int shooter, target, seed;
            public Vector3 from, to;
            public float age, hold, travel;
            public bool final, launched;
        }
        // A beam or bolt from the muzzle to the enemy for a moment (owner: its pooled effect, simulated and returned in `active`).
        struct Strike { public ParticleSystem owner; public ShotLook look; public Vector3 from, to; public float age; public int seed, rings; }
        // A pooled effect's lines (their template widths) and the beam's emitters, looked up once per copy.
        sealed class Rig { public LineRenderer[] lines; public float[] widths; public ParticleSystem rings, motes; }
        readonly List<Flight> flights = new List<Flight>();
        readonly List<Strike> strikes = new List<Strike>();
        readonly Dictionary<ParticleSystem, Rig> rigs = new Dictionary<ParticleSystem, Rig>();
        static readonly Quaternion HalfTurn = Quaternion.Euler(0, 180, 0);
        static readonly Vector3[] points = new Vector3[DefenseShotLooks.StrikePoints], twig = new Vector3[DefenseShotLooks.BranchPoints];
        // Plasma: the orb waits at the muzzle up to PlasmaHold (under half the flight), its trail PlasmaTrail long. Volley: rounds
        // VolleyGap apart (one when the flight is under three gaps), each streak VolleyTrail long. A final round whose hit never
        // came (the enemy fell to another blow first, or turned the shot back) ends HitGrace after its flight. The railgun's beam
        // shows BeamSeconds, the struck bolt BoltSeconds, a bolt zigzags anew every BoltFlicker.
        const float PlasmaHold = .2f, PlasmaTrail = 2.6f, VolleyGap = .05f, VolleyTrail = 1.6f, HitGrace = .12f;
        const float BeamSeconds = .45f, BoltSeconds = .3f, BoltFlicker = .035f;
        // The robot's kick back (DefenseActorView.Recoil) for a plasma shot, each volley round and the railgun.
        const float PlasmaKick = .2f, VolleyKick = .13f, RailKick = .32f;

        static ParticleSystem T(ShotLook look, Part part) => DefenseShotLooks.Template(look, part);
        static Quaternion Facing(Vector3 from, Vector3 to) { var d = to - from; return d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d) : Quaternion.identity; }
        Rig RigOf(ParticleSystem effect)
        {
            if (rigs.TryGetValue(effect, out var rig)) return rig;
            rig = new Rig { lines = effect.GetComponentsInChildren<LineRenderer>(true) };
            rig.widths = new float[rig.lines.Length];
            for (int i = 0; i < rig.lines.Length; i++) rig.widths[i] = rig.lines[i].widthMultiplier;
            var t = effect.transform.Find("rings"); if (t) rig.rings = t.GetComponent<ParticleSystem>();
            t = effect.transform.Find("motes"); if (t) rig.motes = t.GetComponent<ParticleSystem>();
            rigs[effect] = rig;
            return rig;
        }

        // The "shot" event in a drafted look; false for Current (or a look that could not be built), drawn as before.
        bool FireLook(DefenseActorView source, Vector3 target, float seconds, Transform parent, int shooter, int aimed)
        {
            var look = DefenseShotLooks.Look;
            if (!DefenseShotLooks.Ready(look)) return false;
            var from = source.Muzzle; var facing = Facing(from, target);
            var shot = new Flight { look = look, source = source, parent = parent, shooter = shooter, target = aimed, from = from, to = target,
                travel = Mathf.Max(seconds, .01f), final = true, seed = Random.Range(1, int.MaxValue) };
            switch (look)
            {
                case ShotLook.Plasma:
                    shot.hold = Mathf.Min(PlasmaHold, shot.travel * .45f); shot.travel -= shot.hold;
                    Play(active, T(look, Part.Charge), from, facing, parent);
                    shot.body = Take(T(look, Part.Body), from, facing, parent);
                    break;
                case ShotLook.Volley:
                    int rounds = shot.travel >= VolleyGap * 3 ? 3 : 1;
                    shot.travel -= (rounds - 1) * VolleyGap; // the last round lands with the hit, the others just before it, a little off
                    for (int k = 0; k < rounds - 1; k++)
                    {
                        var round = shot; round.final = false; round.age = -k * VolleyGap; round.seed = shot.seed ^ (k + 1);
                        round.to = target + new Vector3(Random.Range(-.3f, .3f), Random.Range(-.15f, .2f), Random.Range(-.3f, .3f));
                        Begin(round);
                    }
                    shot.age = -(rounds - 1) * VolleyGap;
                    break;
                case ShotLook.Lightning: shot.body = Take(T(look, Part.Body), from, facing, parent); break;
                case ShotLook.Railgun: shot.body = Take(T(look, Part.Charge), from, facing, parent); break;
            }
            Begin(shot);
            return true;
        }
        // Added as it stands now: this frame is drawn before the next Tick.
        void Begin(Flight flight) { if (Fly(ref flight, 0)) flights.Add(flight); }

        // One round on by `elapsed`; false once it is over.
        bool Fly(ref Flight f, float elapsed)
        {
            f.age += elapsed;
            if (f.age < 0) return true; // a volley's later round, not fired yet
            if (!f.launched && f.age >= f.hold) Launch(ref f);
            float end = f.hold + f.travel, k = Mathf.Clamp01((f.age - f.hold) / f.travel);
            if (f.body)
            {
                var body = f.body.transform; var rig = RigOf(f.body);
                switch (f.look)
                {
                    case ShotLook.Plasma:
                        // Swelling on the muzzle (it moves with the robot's attack), then off along the shot.
                        if (!f.launched) { body.position = f.source ? f.source.Muzzle : f.from; body.localScale = Vector3.one * Mathf.Lerp(.35f, 1, f.age / Mathf.Max(f.hold, .001f)); Lines(rig, false); }
                        else { body.localScale = Vector3.one; body.position = Vector3.Lerp(f.from, f.to, k); Trail(rig, f.from, body.position, PlasmaTrail); }
                        break;
                    case ShotLook.Volley: body.position = Vector3.Lerp(f.from, f.to, k); Trail(rig, f.from, body.position, VolleyTrail); break;
                    case ShotLook.Lightning:
                        // The head crawls, then rushes in; the bolt from the gun to it zigzags anew every BoltFlicker.
                        var gun = f.source ? f.source.Muzzle : f.from;
                        body.position = Vector3.Lerp(gun, f.to, Mathf.Pow(k, 1.4f));
                        Bolt(DefenseShotLooks.BoltPoints, gun, body.position, f.seed, Mathf.FloorToInt(f.age / BoltFlicker), .4f);
                        for (int i = 0; i < rig.lines.Length; i++) Apply(rig.lines[i], DefenseShotLooks.BoltPoints, rig.widths[i], 1);
                        break;
                }
                f.body.Simulate(elapsed, true, false, false);
                // Arrived: gone (the railgun's charge waits for the hit); an early round chips the ground by the enemy.
                if (f.age >= end && f.look != ShotLook.Railgun)
                {
                    Return(f.body); f.body = null;
                    if (!f.final) Play(active, T(f.look, Part.Chip), f.to, Quaternion.identity, f.parent);
                }
            }
            if (!f.final) return f.age < end;
            if (f.age < end + HitGrace) return true;
            // No hit came: the beam or bolt still goes where it was aimed, and the charge ends.
            if (f.body) { Return(f.body); f.body = null; }
            if (f.look == ShotLook.Railgun || f.look == ShotLook.Lightning) StrikeLook(f, f.to);
            return false;
        }
        // Leaving the muzzle: its flash (each volley round its own), the round's tracer, the robot's kick.
        void Launch(ref Flight f)
        {
            f.launched = true;
            if (f.source) f.from = f.source.Muzzle;
            var facing = Facing(f.from, f.to);
            if (f.look == ShotLook.Railgun) return; // it fires at the hit (StrikeLook)
            Play(active, T(f.look, Part.Muzzle), f.from, facing, f.parent);
            if (f.look == ShotLook.Volley) f.body = Take(T(f.look, Part.Body), f.from, facing, f.parent);
            float kick = f.look == ShotLook.Plasma ? PlasmaKick : f.look == ShotLook.Volley ? VolleyKick : 0;
            if (kick > 0 && f.source) f.source.Recoil(kick);
        }

        // The hit of a drafted look's shot (the "projectile-hit" from its shooter to its target): its beam or bolt and its impact.
        // false when no such shot is in flight (Current's laser, a launched bomb): drawn as before.
        bool LandLook(CombatEvent evt, Vector3 offset, Quaternion rotation, Transform parent)
        {
            int i = 0;
            while (i < flights.Count && !(flights[i].final && flights[i].shooter == evt.Source && flights[i].target == evt.Target)) i++;
            if (i == flights.Count) return false;
            var f = flights[i]; flights.RemoveAt(i);
            if (f.body) { Return(f.body); f.body = null; }
            // Where the enemy is now, a little towards the camera as the laser's impact stands.
            var at = offset + DefenseViews.World(evt.Position, .45f) + rotation * Vector3.back * InFront;
            bool beam = f.look == ShotLook.Railgun || f.look == ShotLook.Lightning;
            if (beam && Options.launchEffects) StrikeLook(f, at);
            if (Options.hitEffects && evt.Amount > 0) Play(active, T(f.look, Part.Impact), beam ? at : at + Scatter(), rotation * HalfTurn, parent);
            return true;
        }
        // The railgun's beam or the whole bolt from the muzzle to `to`, with the muzzle's flash (the railgun's kick too).
        void StrikeLook(in Flight f, Vector3 to)
        {
            var from = f.source ? f.source.Muzzle : f.from; var facing = Facing(from, to);
            var owner = Take(T(f.look, Part.Strike), (from + to) / 2, facing, f.parent);
            active.Add((owner, lifetime));
            Play(active, T(f.look, Part.Muzzle), from, facing, f.parent); // the bolt crackles at the gun end too
            if (f.look == ShotLook.Railgun)
            {
                if (f.source) f.source.Recoil(RailKick);
                // Motes left all along the beam, drifting up as it thins.
                var motes = RigOf(owner).motes;
                if (motes) for (int i = 0; i < 16; i++)
                    motes.Emit(new ParticleSystem.EmitParams { position = Vector3.Lerp(from, to, Random.value), velocity = Random.insideUnitSphere * .6f + Vector3.up * .4f }, 1);
            }
            var strike = new Strike { owner = owner, look = f.look, from = from, to = to, seed = f.seed };
            if (Draw(ref strike, 0)) strikes.Add(strike);
        }
        // A strike on by `elapsed`; false once it is over (its lines off).
        bool Draw(ref Strike s, float elapsed)
        {
            s.age += elapsed;
            if (!s.owner) return false;
            var rig = RigOf(s.owner);
            float life = s.look == ShotLook.Railgun ? BeamSeconds : BoltSeconds;
            if (!s.owner.gameObject.activeSelf || s.age >= life) { Lines(rig, false); return false; }
            float k = s.age / life, fade = k < .6f ? 1 : 1 - (k - .6f) / .4f;
            if (s.look == ShotLook.Railgun)
            {
                // Full at once (a little over at first), thinning away; the shockwave rings go off along it from the muzzle.
                float width = (s.age < .05f ? 1.25f : 1) * Mathf.Pow(1 - k, 1.4f);
                points[0] = s.from; points[1] = s.to;
                for (int i = 0; i < rig.lines.Length; i++) Apply(rig.lines[i], 2, rig.widths[i] * width, fade);
                while (rig.rings && s.rings < 5 && s.age >= s.rings * .025f)
                {
                    rig.rings.Emit(new ParticleSystem.EmitParams { position = Vector3.Lerp(s.from, s.to, .1f + .2f * s.rings), startSize = Random.Range(1.8f, 2.4f) }, 1);
                    s.rings++;
                }
                return true;
            }
            // The bolt, brightest for its first frames, zigzagging anew every BoltFlicker; a branch off it to either side.
            int step = Mathf.FloorToInt(s.age / BoltFlicker);
            float flash = s.age < .06f ? 1.2f : 1 - k * .6f;
            Bolt(DefenseShotLooks.StrikePoints, s.from, s.to, s.seed, step, .5f);
            var axis = s.to - s.from; float length = axis.magnitude; axis = length > 1e-4f ? axis / length : Vector3.forward;
            var side = Vector3.Cross(axis, Vector3.up); side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            for (int b = 0; b < 2 && b + 2 < rig.lines.Length; b++)
            {
                // From a point a third to two thirds along, out at about 35° to its side, 1.2 to 1.8 long.
                int fork = Mathf.RoundToInt(Mathf.Lerp(.3f, .7f, Noise(s.seed, step, 40 + b) * .5f + .5f) * (DefenseShotLooks.StrikePoints - 1));
                var start = points[fork];
                var reach = (axis * .8f + side * (b == 0 ? .6f : -.6f) + Vector3.up * .25f * Noise(s.seed, step, 42 + b)).normalized * (1.5f + .3f * Noise(s.seed, step, 44 + b));
                for (int i = 0; i < twig.Length; i++)
                {
                    float t = i / (twig.Length - 1f);
                    twig[i] = start + reach * t + (side * Noise(s.seed, step, 50 + b * 16 + i) + Vector3.up * Noise(s.seed, step, 60 + b * 16 + i)) * (.2f * t);
                }
                var line = rig.lines[b + 2];
                line.positionCount = twig.Length;
                for (int i = 0; i < twig.Length; i++) line.SetPosition(i, twig[i]);
                Shade(line, rig.widths[b + 2] * flash, fade);
            }
            for (int i = 0; i < 2 && i < rig.lines.Length; i++) Apply(rig.lines[i], DefenseShotLooks.StrikePoints, rig.widths[i] * flash, fade);
            return true;
        }

        void TickLooks(float elapsed)
        {
            for (int i = flights.Count - 1; i >= 0; i--) { var f = flights[i]; if (Fly(ref f, elapsed)) flights[i] = f; else flights.RemoveAt(i); }
            for (int i = strikes.Count - 1; i >= 0; i--) { var s = strikes[i]; if (Draw(ref s, elapsed)) strikes[i] = s; else strikes.RemoveAt(i); }
        }
        void ClearLooks()
        {
            foreach (var f in flights) if (f.body) Return(f.body);
            flights.Clear(); strikes.Clear(); // the strikes' effects are in `active`
        }

        // ---- Lines.
        static void Lines(Rig rig, bool on) { foreach (var line in rig.lines) if (line.enabled != on) line.enabled = on; }
        // A streak behind the head, as long as `length` once it has flown that far, thin and faint at its tail.
        static void Trail(Rig rig, Vector3 from, Vector3 head, float length)
        {
            var back = head - from; float flown = back.magnitude;
            var tail = flown > 1e-4f ? head - back / flown * Mathf.Min(length, flown) : head;
            for (int i = 0; i < rig.lines.Length; i++)
            {
                var line = rig.lines[i];
                line.enabled = flown > 1e-3f;
                line.positionCount = 2; line.SetPosition(0, tail); line.SetPosition(1, head);
                line.widthMultiplier = rig.widths[i];
                line.startColor = new Color(1, 1, 1, .25f); line.endColor = Color.white;
            }
        }
        // `points`' first `count` into the line, `width` wide, at `alpha`.
        static void Apply(LineRenderer line, int count, float width, float alpha)
        {
            line.positionCount = count;
            for (int i = 0; i < count; i++) line.SetPosition(i, points[i]);
            Shade(line, width, alpha);
        }
        static void Shade(LineRenderer line, float width, float alpha)
        {
            line.widthMultiplier = width;
            line.startColor = line.endColor = new Color(1, 1, 1, alpha);
            line.enabled = true;
        }
        // A zigzag of `count` points from a to b into `points`: each pushed off the straight line, most in its middle, by up to
        // `amp` (less on a short one); the same seed and step give the same zigzag.
        static void Bolt(int count, Vector3 a, Vector3 b, int seed, int step, float amp)
        {
            var d = b - a; float length = d.magnitude;
            var axis = length > 1e-4f ? d / length : Vector3.forward;
            var side = Vector3.Cross(axis, Vector3.up); side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
            var lift = Vector3.Cross(side, axis);
            float scale = amp * Mathf.Clamp(length / 5, .35f, 1);
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), w = Mathf.Sqrt(Mathf.Sin(Mathf.PI * t));
                points[i] = a + d * t + (side * Noise(seed, step, 2 * i) + lift * (.6f * Noise(seed, step, 2 * i + 1))) * (scale * w);
            }
        }
        // -1..1, the same for the same numbers (visuals only, so UnityEngine.Random's sequence is left alone).
        static float Noise(int seed, int step, int i)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)step * 0x85EBCA77u ^ (uint)i * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x7FFFFF - 1;
            }
        }
    }
}

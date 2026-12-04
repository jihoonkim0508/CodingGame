using System.Collections.Generic;
using UnityEngine;

namespace CodingGame.Defense
{
    // The selected robot's shimmer drawn six ways (선택 반짝임 시안, 2026-12-05, the user: "로봇 선택했을 때 흰색으로 반짝이는
    // 거 시안 여러 개 뽑아서 보여줘"). DefenseActorView.ShowSelected turns it on and off with the robot's menu (DeckController);
    // every look runs on unscaled time from the click, as the 12-04 twinkle does, so it shimmers the same while paused, at
    // 2x-5x and behind the Esc menu.
    //   Current (the game's, RecommendedLook): the outline twinkles black to a dark charcoal (2026-12-05, "로봇 현재에서 색은
    //   검은색으로 바꿔줘"; pale gold to warm white before, 2026-12-04, "외각선 부분만 반짝이게 해줘 너무 노래보여"), 3 px,
    //   3.6 px at a glint every 1.2 s.
    //   Pulse: the outline all white, cool grey-white to pure white and 2.6 to 3.7 px wide, a smooth beat every .9 s.
    //   Orbit: a thin steady white outline (2.3 px) and a four-point star going once round the robot's waist every 1.6 s,
    //   a fading tail behind it, hidden by the body as it passes behind.
    //   Rim: the body's own edge light (Character Surface's _RimStrength, turned white) breathing .06 to .7 over 1.8 s, the
    //   dark ink outline lightening to pale grey-white and 1.8 to 2.3 px with it.
    //   Sparkle: a thin steady white outline and small four-point stars popping in and out round the robot on the camera's
    //   side, seven at a time at most, each showing .6-.8 s.
    //   Ring: thin white rings rising from its feet to over its head, one every .75 s, fading in and out; the ink outline as it is.
    // The outline and edge light go through the robot's own property block (no material copied), every channel at most 1,
    // under the battle's bloom threshold (1.2) as the robot's own white is. The world pieces (stars, tail, rings) are one rig
    // shared by whichever robot is selected, built once from the monster effects' alpha-blended particle material
    // (DefenseBattleFx.Find("FxRing")) with textures drawn here; their points are set in place each frame, so nothing is
    // allocated once built. The stars' cores are 1.35, so the bloom gives them a small glow.
    public enum SelectLook { Current, Pulse, Orbit, Rim, Sparkle, Ring }

    public static class DefenseSelectLooks
    {
        public static readonly string[] LookNames = { "현재", "흰 외곽선 맥박", "도는 별빛", "테두리빛 숨쉬기", "반짝이 별", "떠오르는 빛 고리" };
        // The game's: the 12-04 twinkle until the user picks another (Tools/Develop/선택 반짝임 시안 고르기 tries them in Play;
        // ScreenTour.SelectLooks films them all).
        public const SelectLook RecommendedLook = SelectLook.Current;
        public static SelectLook Look = RecommendedLook;
        // The battle's camera (DeckController sets it): the glint and the stars start on the robot's side facing it.
        public static Camera Viewer;

        // Seconds after the click at which the look shows well in a still (ScreenTour.SelectLooks): a glint, a beat or a
        // breath at its brightest, the orbiting star just past the front, two rings on the body.
        public static float Showcase(SelectLook look) => look switch
        {
            SelectLook.Current => 2 * CurrentPeriod,
            SelectLook.Pulse => 3 * PulsePeriod,
            SelectLook.Orbit => OrbitSeconds * 1.1f,
            SelectLook.Rim => RimPeriod,
            SelectLook.Ring => RingSeconds * 1.23f,
            _ => 2,
        };

        // ---- The outline and the edge light (Character Surface's outline pass and _RimStrength), t seconds after the click.
        static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth"), OutlineColorId = Shader.PropertyToID("_OutlineColor"),
            RimStrengthId = Shader.PropertyToID("_RimStrength"), AccentColorId = Shader.PropertyToID("_AccentColor");
        // Current: as DefenseActorView had it on 12-04, a squared cosine, so it rests black and glints a dark charcoal for about
        // a third of each period, a glint first. Black since 2026-12-05 ("로봇 현재에서 색은 검은색으로 바꿔줘"; pale gold
        // (1, .93, .65) to warm white (1, .99, .92) before): the charcoal is just light enough for the beat to show.
        const float CurrentPeriod = 1.2f, CurrentWidth = 3, CurrentSwell = .6f;
        static readonly Color CurrentInk = Color.black, CurrentGlint = new Color(.2f, .22f, .26f);
        // Pulse: a plain cosine, at its widest and whitest the moment it is clicked.
        const float PulsePeriod = .9f, PulseWidth = 2.6f, PulseSwell = 1.1f;
        static readonly Color PulseRest = new Color(.84f, .88f, .93f), PulsePeak = Color.white;
        // Orbit's and Sparkle's thin steady outline (the robots' own ink is 1.8 px).
        const float QuietWidth = 2.3f;
        static readonly Color QuietWhite = new Color(.93f, .95f, .98f);
        // Rim: from the robots' materials' own edge light and ink (MeleeRobot, RangedRobot and TankRobot.mat) to the breath's top.
        const float RimPeriod = 1.8f, RimRest = .06f, RimPeak = .7f, InkWidth = 1.8f, InkSwell = .5f;
        static readonly Color Ink = new Color(.09f, .12f, .16f), InkLit = new Color(.8f, .84f, .9f);
        // Character Surface lights the edge in lerp((.6, .7, .85), _AccentColor, .3): this accent makes that white.
        static readonly Color WhiteAccent = new Color(1.933f, 1.7f, 1.35f, 1);

        // Into the robot's block; the caller sets it on the renderer. Ring leaves the outline as the material has it.
        internal static void Paint(SelectLook look, float t, MaterialPropertyBlock block)
        {
            switch (look)
            {
                case SelectLook.Current:
                {
                    float wave = Beat(t, CurrentPeriod), glint = wave * wave;
                    block.SetFloat(OutlineWidthId, CurrentWidth + CurrentSwell * glint);
                    block.SetColor(OutlineColorId, Color.Lerp(CurrentInk, CurrentGlint, glint));
                    break;
                }
                case SelectLook.Pulse:
                {
                    float beat = Beat(t, PulsePeriod);
                    block.SetFloat(OutlineWidthId, PulseWidth + PulseSwell * beat);
                    block.SetColor(OutlineColorId, Color.Lerp(PulseRest, PulsePeak, beat));
                    break;
                }
                case SelectLook.Orbit:
                case SelectLook.Sparkle:
                    block.SetFloat(OutlineWidthId, QuietWidth); block.SetColor(OutlineColorId, QuietWhite);
                    break;
                case SelectLook.Rim:
                {
                    float breath = Beat(t, RimPeriod);
                    block.SetFloat(RimStrengthId, Mathf.Lerp(RimRest, RimPeak, breath)); block.SetColor(AccentColorId, WhiteAccent);
                    block.SetFloat(OutlineWidthId, InkWidth + InkSwell * breath); block.SetColor(OutlineColorId, Color.Lerp(Ink, InkLit, breath));
                    break;
                }
            }
        }
        // 1 at t = 0 and at every period, 0 halfway.
        static float Beat(float t, float period) => .5f + .5f * Mathf.Cos(t * 2 * Mathf.PI / period);

        // ---- The world pieces (Orbit, Sparkle, Ring), in world units: about 29 px a unit at the battle's start, 1080p.
        // Orbit: once round every OrbitSeconds, OrbitOut times the robot's girth out, at OrbitAt of its height, OrbitTilt of it
        // lower in front than behind; the tail OrbitArc radians long.
        const float OrbitSeconds = 1.6f, OrbitOut = 1.25f, OrbitAt = .45f, OrbitTilt = .1f, OrbitArc = 2.1f, TailWidth = .2f, GlintSize = .75f;
        const int TailPoints = 20;
        // Sparkle: each star's cycle .95-1.35 s, shown for SparkleShown of it, within SparkleSpread radians either side of the
        // camera's side; .4-.7 wide at its fullest.
        const int Sparkles = 7;
        const float SparkleShown = .6f, SparkleSpread = 1.9f;
        // Ring: each ring rises over RingSeconds, RingCount of them evenly apart.
        const float RingSeconds = 1.5f, RingWidth = .15f;
        const int RingCount = 2, RingPoints = 40;
        static Transform rig;
        static ParticleSystem stars; static ParticleSystemRenderer starRenderer;
        static LineRenderer tail;
        static readonly LineRenderer[] rings = new LineRenderer[RingCount];
        static readonly ParticleSystem.Particle[] starPoints = new ParticleSystem.Particle[Sparkles];
        static readonly Vector3[] tailPoints = new Vector3[TailPoints], ringPoints = new Vector3[RingPoints];
        static readonly List<Object> made = new List<Object>();
        static bool missing; // the monster effects' material is not there: no world pieces (the outline still shows)
        static Behaviour owner; static SelectLook shown; static int rigLayer = -1;
        // The selected robot's height and girth (from its body's box when it is selected) and the angle toward the camera.
        static float height, girth, facing;

        // Every frame the robot is selected (DefenseActorView.TwinkleSelected): its look's pieces round it, or none.
        internal static void Place(Behaviour view, SelectLook look, float t, Renderer body)
        {
            if (look != SelectLook.Orbit && look != SelectLook.Sparkle && look != SelectLook.Ring) { Hide(view); return; }
            // One robot at a time (DeckController unselects the last first): one still shown and selected keeps them.
            if (!ReferenceEquals(owner, view) && owner && owner.isActiveAndEnabled) return;
            if ((!ReferenceEquals(owner, view) || shown != look || !rig) && !Begin(view, look, body)) return;
            var foot = view.transform.position;
            if (look == SelectLook.Orbit) PlaceOrbit(foot, t);
            else if (look == SelectLook.Sparkle) PlaceSparkles(foot, t);
            else PlaceRings(foot, t);
        }
        // The robot unselected or switched off: its pieces go (another robot's stay).
        internal static void Hide(Object view)
        {
            if (!ReferenceEquals(owner, view)) return;
            owner = null;
            if (rig) Show(false, false, false);
        }

        static bool Begin(Behaviour view, SelectLook look, Renderer body)
        {
            if (!rig && !Build()) return false;
            owner = view; shown = look;
            // A sword held out does not stretch the orbit: the girth is at most .38 of the height.
            var box = body.bounds; var foot = view.transform.position;
            height = Mathf.Max(.5f, box.max.y - foot.y);
            girth = Mathf.Clamp(Mathf.Max(box.extents.x, box.extents.z), .3f, .38f * height);
            var toward = Viewer ? -Viewer.transform.forward : Vector3.back;
            facing = Mathf.Atan2(toward.z, toward.x);
            int layer = view.gameObject.layer;
            if (layer != rigLayer)
            {
                rigLayer = layer; rig.gameObject.layer = layer;
                foreach (Transform piece in rig) piece.gameObject.layer = layer;
            }
            Show(look == SelectLook.Orbit || look == SelectLook.Sparkle, look == SelectLook.Orbit, look == SelectLook.Ring);
            return true;
        }
        static void Show(bool showStars, bool showTail, bool showRings)
        {
            if (!showStars) stars.Clear();
            starRenderer.enabled = showStars; tail.enabled = showTail;
            foreach (var ring in rings) ring.enabled = showRings;
        }

        // The star going round, its tail fading back along the way it came (positions tail end first, the star last).
        static void PlaceOrbit(Vector3 foot, float t)
        {
            float head = facing - t * 2 * Mathf.PI / OrbitSeconds; // from the camera's side, clockwise seen from above
            for (int i = 0; i < TailPoints; i++) tailPoints[i] = OrbitPoint(foot, head + OrbitArc * (1 - i / (TailPoints - 1f)));
            tail.SetPositions(tailPoints);
            SetStar(0, tailPoints[TailPoints - 1], GlintSize * (1 + .18f * Mathf.Sin(t * 2 * Mathf.PI * 2.5f)), t * 120, 1);
            stars.SetParticles(starPoints, 1);
        }
        static Vector3 OrbitPoint(Vector3 foot, float angle) => foot + new Vector3(Mathf.Cos(angle) * girth * OrbitOut,
            height * (OrbitAt - OrbitTilt * Mathf.Cos(angle - facing)), Mathf.Sin(angle) * girth * OrbitOut);

        // Each star slot pops up at a new spot every cycle (the spot and size from a hash of the slot and the cycle, so the same
        // each run), grows and shrinks over its shown part, turning a little, and rests the rest of the cycle.
        static void PlaceSparkles(Vector3 foot, float t)
        {
            for (int i = 0; i < Sparkles; i++)
            {
                float cycle = .95f + .4f * Hash(i, 0, 1), u = t / cycle + Hash(i, 0, 2), round = Mathf.Floor(u), p = (u - round) / SparkleShown;
                int n = (int)round;
                if (p >= 1) { SetStar(i, foot, 0, 0, 0); continue; }
                float angle = facing + (Hash(i, n, 3) * 2 - 1) * SparkleSpread, up = height * (.12f + .92f * Hash(i, n, 4)),
                    reach = girth * (.85f + .5f * Hash(i, n, 5)), pop = Mathf.Pow(Mathf.Sin(Mathf.PI * p), 1.5f);
                SetStar(i, foot + new Vector3(Mathf.Cos(angle) * reach, up, Mathf.Sin(angle) * reach), (.4f + .3f * Hash(i, n, 6)) * pop,
                    Hash(i, n, 7) * 90 + p * 60, 1);
            }
            stars.SetParticles(starPoints, Sparkles);
        }

        // Each ring rises from the feet to just over the head, quick at first, narrowing a little, faded in and out.
        static void PlaceRings(Vector3 foot, float t)
        {
            for (int k = 0; k < RingCount; k++)
            {
                float p = Mathf.Repeat(t / RingSeconds + (float)k / RingCount, 1), y = height * (.03f + 1.02f * p * (1.6f - .6f * p)),
                    reach = girth * (1.15f - .15f * p), alpha = .9f * Mathf.Pow(Mathf.Sin(Mathf.PI * p), .8f);
                for (int i = 0; i < RingPoints; i++)
                {
                    float angle = i * 2 * Mathf.PI / RingPoints;
                    ringPoints[i] = foot + new Vector3(Mathf.Cos(angle) * reach, y, Mathf.Sin(angle) * reach);
                }
                var ring = rings[k];
                ring.SetPositions(ringPoints);
                ring.startColor = ring.endColor = new Color(1, 1, 1, alpha);
            }
        }

        static void SetStar(int i, Vector3 at, float size, float spin, float alpha)
        {
            var star = starPoints[i];
            star.position = at; star.velocity = Vector3.zero; star.startSize = size; star.rotation = spin;
            star.startColor = new Color(1, 1, 1, alpha); star.startLifetime = star.remainingLifetime = 100;
            starPoints[i] = star;
        }
        // A number in 0..1 from three integers, the same every run.
        static float Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        // ---- Built once a Play (the rig goes with it; a new Play makes everything again).
        static bool Build()
        {
            if (missing || !Application.isPlaying) return false;
            var shell = DefenseBattleFx.Find("FxRing");
            if (!shell) { missing = true; return false; }
            foreach (var o in made) if (o) Object.Destroy(o);
            made.Clear(); rigLayer = -1;
            var go = new GameObject("Select look"); Object.DontDestroyOnLoad(go); rig = go.transform; made.Add(go);
            Material star = Mat(shell, Paint("Select star", 64, 64, StarAlpha), new Color(1.35f, 1.35f, 1.35f, 1)),
                line = Mat(shell, Paint("Select line", 4, 32, (x, y) => Mathf.Exp(-Sq(y / .3f)) + .35f * Mathf.Exp(-Sq(y / .75f))), Color.white);
            stars = Stars(star); starRenderer = stars.GetComponent<ParticleSystemRenderer>();
            tail = Line("Glint tail", line, TailWidth, TailPoints, false);
            tail.widthCurve = new AnimationCurve(new Keyframe(0, 0, 0, 1.6f), new Keyframe(1, 1, .6f, 0)); // the end thin, the star's end full
            tail.startColor = new Color(1, 1, 1, 0); tail.endColor = new Color(1, 1, 1, .95f);
            for (int k = 0; k < RingCount; k++) rings[k] = Line("Rising ring " + k, line, RingWidth, RingPoints, true);
            Show(false, false, false);
            return true;
        }
        // A particle system used as a sprite list: no emission, its particles set each frame (SetParticles), in the world.
        static ParticleSystem Stars(Material material)
        {
            var go = new GameObject("Stars"); go.transform.SetParent(rig, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.duration = 1; main.maxParticles = Sparkles;
            main.startLifetime = 100; main.startSpeed = 0; main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard; r.sharedMaterial = material; r.minParticleSize = 0; r.maxParticleSize = 1;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            ps.Play();
            return ps;
        }
        static LineRenderer Line(string name, Material material, float width, int points, bool loop)
        {
            var go = new GameObject(name); go.transform.SetParent(rig, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.loop = loop; line.positionCount = points; line.sharedMaterial = material;
            line.widthMultiplier = width; line.textureMode = LineTextureMode.Stretch; line.alignment = LineAlignment.View;
            line.numCapVertices = loop ? 0 : 2; line.numCornerVertices = 0;
            line.startColor = line.endColor = Color.white;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows = false;
            line.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; line.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return line;
        }
        // A copy of the monster effects' alpha-blended particle material with this texture and colour.
        static Material Mat(Material shell, Texture texture, Color color)
        {
            var m = new Material(shell) { name = "Select look " + texture.name };
            m.mainTexture = texture; m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            made.Add(m);
            return m;
        }
        // A four-point star: thin rays to the edge, a round core, a faint halo (x, y from -1 to 1).
        static float StarAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y), ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float core = Mathf.Exp(-Sq(r / .14f)), halo = .3f * Mathf.Exp(-Sq(r / .42f));
            float rayX = Sq(Mathf.Clamp01(1 - ax)) * Mathf.Exp(-Sq(ay / (.02f + .07f * (1 - ax)))),
                rayY = Sq(Mathf.Clamp01(1 - ay)) * Mathf.Exp(-Sq(ax / (.02f + .07f * (1 - ay))));
            return Mathf.Max(Mathf.Max(core, halo), Mathf.Max(rayX, rayY));
        }
        static float Sq(float v) => v * v;
        // White, the shape in alpha; alpha(x, y) with x across and y up, each from -1 to 1.
        static Texture2D Paint(string name, int width, int height, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255,
                        (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(alpha((x + .5f) / width * 2 - 1, (y + .5f) / height * 2 - 1))));
            texture.SetPixels32(pixels); texture.Apply(true, true);
            made.Add(texture);
            return texture;
        }
    }
}

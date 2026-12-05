using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CodingGame.Defense
{
    // Moves in Update ahead of the battle's (2026-11-28, '화면이동할 때 렉'): the battle's view sync and the HUD place things on
    // screen from this camera, and placed before it moved (it moved in LateUpdate) they trailed their robots and enemies by a
    // frame's pan, up to 13-19 px at 130 fps.
    [DefaultExecutionOrder(-100)]
    public sealed class DefenseSelectionCamera : MonoBehaviour
    {
        [SerializeField] Camera battleCamera;
        [SerializeField] float transitionSeconds = .3f;
        Vector3 homePosition, fromPosition, destination;
        Quaternion homeRotation, fromRotation, rotation;
        Rect homeRect, fromRect, viewport;
        float homeFov, fromFov, fov, elapsed;
        float activeSeconds;
        bool initialized, focused;
        void Initialize()
        {
            if (initialized) return;
            if (!battleCamera) throw new InvalidOperationException("선택 카메라 참조를 연결하세요.");
            homePosition = battleCamera.transform.position; homeRotation = battleCamera.transform.rotation;
            homeRect = battleCamera.rect; homeFov = battleCamera.fieldOfView; initialized = true;
            destination = homePosition; rotation = homeRotation; viewport = homeRect; fov = homeFov; elapsed = transitionSeconds;
            activeSeconds = transitionSeconds;
        }
        // The battle's own view changes with the map (Stage 1's short map is framed closer): the camera goes there at once,
        // and the player's pan and zoom start over from it, StartDistance out from the authored view (2026-12-02: '처음 시작할 때
        // 맵이 너무 가깝다'; the map with room round it, the authored view a wheel or two in).
        // wheelsIn: that many wheel notches closer (Stage 1: 2, 2026-12-04, '1스 카메라구도 이정도로 만들어', '2번확대한거야').
        public const float StartDistance = 1.3f;
        public void SetHome(Vector3 position, Quaternion orientation, int wheelsIn = 0)
        {
            Initialize();
            homePosition = destination = position; homeRotation = rotation = orientation; elapsed = activeSeconds; focused = false;
            pushSeconds = 0; punchTime = -1;
            pan = panTarget = panVelocity = Vector3.zero; dollyVelocity = 0; held = null;
            dolly = dollyTarget = HomeDistance * (1 - StartDistance * Mathf.Pow(WheelStep, wheelsIn));
            battleCamera.transform.SetPositionAndRotation(UserPosition, orientation);
        }
        // Back to the player's view (the home view moved by their pan and zoom), in seconds (the boss's shot: ShotBackSeconds).
        public void Restore() => Restore(transitionSeconds);
        public void Restore(float seconds)
        {
            if (!initialized) return;
            focused = false; pushSeconds = 0; punchTime = -1;
            Begin(seconds); destination = UserPosition; rotation = homeRotation; viewport = homeRect; fov = homeFov;
        }
        // 13 units back from target along the player's view (the screen tours' look at a model; the battle's boss has its own
        // shot below).
        public void FocusBoss(Vector3 target)
        {
            Initialize(); Begin(.75f); focused = true; pushSeconds = 0;
            destination = target - homeRotation * Vector3.forward * 13f;
            rotation = Quaternion.LookRotation(target - destination, Vector3.up);
            viewport = homeRect;
            fov = Mathf.Min(homeFov, 48f);
        }
        void Begin(float seconds)
        {
            fromPosition = battleCamera.transform.position; fromRotation = battleCamera.transform.rotation;
            fromRect = battleCamera.rect; fromFov = battleCamera.fieldOfView; elapsed = 0; activeSeconds = seconds;
        }
        void Update()
        {
            Initialize();
            float kick = Punched();
            if (elapsed >= activeSeconds)
            {
                if (!focused) Steer();
                else if (pushSeconds > 0) Push(kick);
                return;
            }
            elapsed += GameClock.Delta; // stands still behind the Esc menu, like the entrance it serves
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / Mathf.Max(.01f, activeSeconds)));
            battleCamera.transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, destination, t), Quaternion.Slerp(fromRotation, rotation, t));
            battleCamera.rect = new Rect(Mathf.Lerp(fromRect.x, viewport.x, t), Mathf.Lerp(fromRect.y, viewport.y, t),
                Mathf.Lerp(fromRect.width, viewport.width, t), Mathf.Lerp(fromRect.height, viewport.height, t));
            battleCamera.fieldOfView = Mathf.Lerp(fromFov, fov, t) - kick;
        }

        // ---- The boss's entrance shot (2026-12-03, '보스 등장씬이 확대가 되는데 그럼 ... 건물하고 너무 겹쳐서 보스가 눈에 안
        // 들어와. 조금 떨어진 상태에서 애니메이션을 적용 시켜'): it was 13 units back along the player's own view, the boss in the
        // middle of the screen, the gate it comes out of across it and the WARNING band over it. The first answer searched every
        // way round the boss and framed it small: on stage 1 it looked at the boss from off the map's edge, the map in the
        // bottom third and half the screen the empty grid, the boss a tenth of the screen high (the team's capture of 1-5, the
        // same day). Now it looks from about the player's own way (FrameBoss), the boss WideShare of the screen high in the
        // part the WARNING leaves clear (DefenseBossWarning.BossZone), no prop between the camera and it, the map filling the
        // frame round it. At .28 it stood too close among the buildings (the team, after the second capture: 'pull back a
        // little more', the user's '조금 떨어진 상태'): .21. It moves there in ShotMoveSeconds, then pushes in a little along
        // the same line (the boss stays where it is on screen and grows to 1/PushIn, gently: its size should not jump about,
        // and the whole of it still shows at the closest) until the battle calls Restore at DefenseBossAura.CameraBackAt; the
        // landing and the roar kick the lens narrower for a moment (Punch). On GameClock, as the entrance is.
        // Where the shot holds the boss is the entrance look's (2026-12-04, DefenseBossWarning.Look): Current's in the middle of
        // the strip BossZone leaves (low: about 36% up the screen); the others' at DefenseBossWarning.CentreHeight, slid at most
        // CentredSlide across. FramedBoss: where on screen the last shot put the boss's middle (the side tag goes the other way).
        // The low close shot (DefenseBossWarning.LowShot, the default 가운데 띠; 2026-12-04: '보스 등장 애니메이션 너무 하이앵글이야
        // 4번째 사진처럼 각도를 바꿔줘', the user's picture from low down and close, the boss big with the robots in front of it):
        // LowPitch down (was the player's 47.5° and up to 15° more), the boss's box LowShare of the screen high (was WideShare:
        // about 3.6 times its height from its middle, was 6.2), the box's foot FeetUnderBand under the WARNING band's lower
        // edge, so the band lies over its legs and its chest, arms and head stand over the band through the landing and roar.
        public static Vector2 FramedBoss { get; private set; } = new Vector2(.5f, .5f);
        // How the last shot looked at the boss, for the entrance tour's log (2026-12-04, after 2-7's capture: '보스 등장
        // 애니메이션 너무 하이앵글이야 4번째 사진처럼 각도를 바꿔줘'): degrees turned from the player's heading, degrees risen
        // over the starting pitch and the pitch it came to, the share of the boss props hide (Hidden), and whether it saw the
        // boss clear (false: no way round did, and this was the least blocked).
        // FramedBody: whether any of the body's middle was hidden (the low shot's strict Hidden); FramedRoad: degrees round from
        // the boss's road (the way it walks out) to where the camera stands from it, flat (NaN without a road; 2026-12-04:
        // '2스테이지 보스도 1스테이지 보스처럼 카메라 회전 다시 하도록 해줘', to compare the stages' shots from their own gates).
        public static float FramedTurn { get; private set; }
        public static float FramedRise { get; private set; }
        public static float FramedPitch { get; private set; }
        public static float FramedHidden { get; private set; }
        public static bool FramedClear { get; private set; } = true;
        public static bool FramedBody { get; private set; }
        public static float FramedRoad { get; private set; } = float.NaN;
        public const float ShotMoveSeconds = .8f, ShotBackSeconds = .55f;
        const float WideShare = .21f, PushIn = .94f, PunchSeconds = .8f;
        const float LowPitch = 28, LowShare = .4f, FeetUnderBand = .08f;
        Vector3 shotWide, shotClose;
        float pushSeconds, pushTime, punch, punchTime = -1;
        // road: which way the boss's road goes on from its feet (the low shot looks from that side; zero: any side).
        // facingRoad: the boss faces down its road (stage 2): the low shot looks at it from in front, along its road, the boss centred.
        public void FocusBoss(Vector3 feet, float height, float radius, IReadOnlyList<Bounds> parts, IReadOnlyList<Rect> floor, Vector3 road = default, bool facingRoad = false)
        {
            Initialize();
            SetFloor(floor, feet.y);
            var shot = FrameBoss(new Body(feet, height, radius), parts, road, facingRoad, out var framed);
            FramedBoss = framed;
            var middle = feet + Vector3.up * (height * .5f);
            Begin(ShotMoveSeconds); focused = true;
            destination = shotWide = shot.eye; shotClose = middle + (shot.eye - middle) * PushIn;
            rotation = Quaternion.LookRotation(shot.forward, shot.up); viewport = homeRect; fov = homeFov;
            pushSeconds = DefenseBossAura.CameraBackAt - ShotMoveSeconds; pushTime = 0;
        }
        // The lens kicked narrower by degrees, easing back over PunchSeconds (the boss's landing and roar).
        public void Punch(float degrees) { punch = degrees; punchTime = 0; }
        float Punched()
        {
            if (punchTime < 0) return 0;
            punchTime += GameClock.Delta;
            if (punchTime >= PunchSeconds) { punchTime = -1; return 0; }
            return punch * (punchTime < .06f ? punchTime / .06f : Mathf.Exp(-(punchTime - .06f) * 7));
        }
        // Eased in and out from where the move left it at rest to where Restore takes it over at rest.
        void Push(float kick)
        {
            pushTime += GameClock.Delta;
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(pushTime / pushSeconds));
            battleCamera.transform.SetPositionAndRotation(Vector3.Lerp(shotWide, shotClose, k), rotation);
            battleCamera.fieldOfView = fov - kick;
        }

        // The way to look at the boss (the team, 2026-12-03: 'yaw within about ±35° of the home view, pitch close to the home
        // pitch, +15° at most; only turn further if nothing in that range can see the boss clearly'): first turned up to
        // NearTurns either way from the player's heading and up to NearRises steeper than they look (between ShotPitches),
        // each with the boss slid up to MaxSlide of the screen's width off its middle, away from the map's middle (the view
        // slides over the map: 'slide the aim point toward the map's centre, by up to about 25%'). Each is scored by how much
        // of the boss the props in front of it hide (Hidden, HideCost, and Blocked more for any more than Clear of it: a way
        // that sees all of the boss beats every way that does not), how much of the open screen shows no map (Filled,
        // VoidCost), and a little for turning, tilting and sliding; the cheapest wins. Only if none of those sees the boss
        // clear are the ways further round (FarTurns, to 120°: stage 1's gate opens to the side of the player's view, its
        // pillars stand either side of the boss) and steeper (FarRises) tried too, dearer the further.
        // The low shot (2026-12-04) starts at LowPitch whatever the player's pitch and rises only as far as it must: at each of
        // LowRises in turn, lowest first, the near turns and then the far ones, stopping at the first rise where one sees the
        // boss clear (turning keeps the low angle, so every turn is tried before rising; was the near turns up to 12°, then
        // the far turns and 16° and 20°). Its Hidden is strict (below), it is clear only with none of the body's middle hidden,
        // and a way that is not clear costs LowHideCost (was HideCost) for each share hidden and Blocked more again if any of
        // the body's middle is hidden. On 2-7 (the capture of the same day: the gate's coral pillar over the boss's belly and
        // middle from the chest down for the whole landing and roar) the boss stands in the gate's doorway, its reach wider
        // than the doorway, and no way at all came out clear: from the gate's outer side, where nothing stands in front of it,
        // its lowest points sat a hair under the pillars (they stand .08 off the ground) and counted hidden; so the cheapest
        // blocked way won (10° turned, 20° up, hidden .17, HideCost too little against the empty grid and the turn). Now a
        // point a hair under a part is in it, and the least blocked way wins if none is clear, up to 40° (68°) up.
        // Stage 2 turns as stage 1 does (2026-12-04: '2스테이지 보스도 1스테이지 보스처럼 카메라 회전 다시 하도록 해줘'). On 1-5
        // the view turns 75° left of the player's heading (-75°) and stays at 28°: the camera stands on the map 15° round from
        // the boss's road toward the player's side, the gate behind the boss and the robots in front. On 2-7 the view had
        // turned 75° right (+75°) instead, the camera across the map beyond the gate, looking along the road from off the map's
        // edge with the grid round the boss, because from the map's side no way came out clear: the gate's cream face panels
        // and red edge strips are one mesh each over both pillars, and the box round either filled the doorway the boss
        // stands in on stage 2 (hidden .56 from the map's side; the panels leave the doorway open). Now:
        // - the low shot never looks from behind the boss's road (road, FocusBoss): turns that put the camera on the side the
        //   road comes from are not tried;
        // - it looks at the props piece by piece (DefenseBattle.ShotParts, AddPieces), and leaves out a piece its upright
        //   centre line runs through (Pieces: the gate's top bar runs through its chest on stage 2);
        // - it rises only while every way at that pitch hides some of the body's middle: a way that keeps the middle in view
        //   ends the rise (was: only a clear one), so the arms a pillar stands over do not lift it off 28°.
        // 1-5 comes out as before (-75°, 28°, slid .125, clear). 2-7: -75°, 28°, slid .125, 15° round from its road, as 1-5;
        // hidden .125, none of the body's middle: the boss's south arm, which reaches into the coral pillar, behind the
        // pillar's cream panel, and a mug before its front foot (was +75°, hidden 0).
        static readonly float[] NearTurns = { 0, 10, -10, 20, -20, 30, -30 }, NearRises = { 0, 5, 10, 15 },
            FarTurns = { 45, -45, 60, -60, 75, -75, 90, -90, 105, -105, 120, -120 }, FarRises = { 25, 30 }, Slides = { 0, .0625f, .125f, .1875f, .25f },
            LowRises = { 0, 4, 8, 12, 16, 20, 30, 40 };
        static readonly Vector2 ShotPitches = new Vector2(35, 70);
        const float NearTurn = 35, NearRise = 15, MaxSlide = .25f, Clear = .02f;
        const float Blocked = 5, HideCost = 3, LowHideCost = 40, VoidCost = 1, TurnCost = .12f, RiseCost = .1f, SlideCost = .08f;
        static readonly float[] RoadTurns = { 0, 10, -10, 20, -20 };
        View FrameBoss(Body boss, IReadOnlyList<Bounds> parts, Vector3 road, bool facingRoad, out Vector2 framed)
        {
            var lens = new Lens(homeFov, battleCamera.aspect, battleCamera.TryGetComponent(out DefenseCameraLensOffset offset) ? offset.Offset : Vector2.zero);
            var zone = DefenseBossWarning.BossZone(Screen.width, Screen.height);
            var open = DefenseBossWarning.Open(Screen.width, Screen.height);
            // Its box at the end of the push-in, swollen by the roar, stands in the zone: its middle half way up the room left.
            bool lowShot = DefenseBossWarning.LowShot;
            var pieces = Pieces(parts, boss, lowShot);
            road.y = 0; bool front = lowShot && road.sqrMagnitude > 1e-6f; road = front ? road.normalized : Vector3.zero;
            float swell = 1 + DefenseBossAura.RoarSwell, share = Mathf.Min(lowShot ? LowShare : WideShare, (zone.y - zone.x - .02f) * PushIn / swell), close = share / PushIn;
            float middle = (zone.x + .01f + close * .5f + zone.y - .01f - (swell - .5f) * close) * .5f, maxSlide = MaxSlide;
            if (DefenseBossWarning.Centred)
            {
                float low = zone.x + .01f + close * .5f, high = Mathf.Max(low, zone.y - .01f - (swell - .5f) * close);
                // The low shot: the box's foot FeetUnderBand under the band (open.y, its lower edge), as long as it still fits.
                float want = lowShot ? open.y - FeetUnderBand + share * .5f : DefenseBossWarning.CentreHeight;
                middle = Mathf.Clamp(want, low, high); maxSlide = DefenseBossWarning.CentredSlide;
            }
            var forward = homeRotation * Vector3.forward;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            float pitch = lowShot ? LowPitch : Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-forward.y, -1, 1)) * Mathf.Rad2Deg, ShotPitches.x, ShotPitches.y);
            View best = default; Vector2 bestAt = new Vector2(.5f, middle); float least = float.PositiveInfinity; bool clear = false, free = false;
            float bestTurn = 0, bestRise = 0, bestHidden = 0; bool bestSeen = true, bestBody = false;
            // The low shot keeps the player's heading (2026-12-05, '보스 등장 후 우측으로 잠깐 도는데 이거 안돌아가도록 만들어': the
            // -75° turn on 1-5 and 2-7 swung back right as the camera returned): it only rises, as far as it must.
            // Facing its road: the camera stands in front of it (the turn from the player's heading to the road, a little either
            // side if props are in the way), the boss in the middle of the screen.
            float ahead = front && facingRoad ? Vector3.SignedAngle(Back(0), road, Vector3.up) : float.NaN;
            if (!float.IsNaN(ahead)) maxSlide = 0;
            if (lowShot)
                foreach (float rise in LowRises)
                {
                    if (float.IsNaN(ahead)) Try(0, rise);
                    else foreach (float turn in RoadTurns) Try(ahead + turn, rise);
                    if (clear || free) break; // free: a way here keeps the body's middle in view (2026-12-04)
                }
            else
            {
                foreach (float turn in NearTurns) foreach (float rise in NearRises) Try(turn, rise);
                if (!clear)
                {
                    foreach (float turn in FarTurns) foreach (float rise in NearRises) Try(turn, rise);
                    foreach (float turn in NearTurns) foreach (float rise in FarRises) Try(turn, rise);
                    foreach (float turn in FarTurns) foreach (float rise in FarRises) Try(turn, rise);
                }
            }
            framed = bestAt;
            FramedTurn = bestTurn; FramedRise = bestRise; FramedPitch = Mathf.Min(pitch + bestRise, 82); FramedHidden = bestHidden; FramedClear = bestSeen;
            FramedBody = bestBody; FramedRoad = front ? Vector3.SignedAngle(road, Back(bestTurn), Vector3.up) : float.NaN;
            return best;

            // Where the camera stands from the boss, flat, turned that much from the player's heading.
            Vector3 Back(float turn) => Quaternion.Euler(0, yaw + turn, 0) * Vector3.back;
            void Try(float turn, float rise)
            {
                var turned = Quaternion.Euler(Mathf.Min(pitch + rise, 82), yaw + turn, 0);
                float bias = TurnCost * Sq(turn / NearTurn) + RiseCost * Sq(rise / NearRise);
                // Which way the map's middle lies across the view from the boss: the boss slides the other way.
                float across = Vector3.Dot(mapMiddle - boss.feet, turned * Vector3.right), away = Mathf.Abs(across) < .5f ? 0 : Mathf.Sign(across);
                foreach (float slide in Slides)
                {
                    if (slide > 0 && away == 0 || slide > maxSlide) break;
                    var at = new Vector2(.5f - away * slide, middle);
                    var view = Place(boss, turned, at, share, lens);
                    var pushed = view; pushed.eye = boss.middle + (view.eye - boss.middle) * PushIn;
                    float hidden = Mathf.Max(Hidden(view, boss, pieces, lowShot, out bool body), Hidden(pushed, boss, pieces, lowShot, out bool pushedBody));
                    body |= pushedBody;
                    bool seen = hidden <= Clear && !body;
                    float hide = seen ? HideCost * hidden : Blocked + (lowShot ? LowHideCost : HideCost) * hidden + (body ? Blocked : 0);
                    float cost = hide + VoidCost * (1 - Filled(view, lens, open)) + bias + SlideCost * slide / MaxSlide;
                    clear |= seen; free |= !body;
                    if (cost < least) { least = cost; best = view; bestAt = at; bestTurn = turn; bestRise = rise; bestHidden = hidden; bestSeen = seen; bestBody = body; }
                }
            }
        }
        static float Sq(float x) => x * x;
        // The camera turned to rotation, the boss's box share of the screen high with its middle at at (0-1 from the bottom
        // left): on the line through the boss's middle that shows there, as far back as gives that height, measured on screen
        // and set again a few times over (the box's middle is a little off its middle point's).
        static View Place(Body boss, Quaternion rotation, Vector2 at, float share, Lens lens)
        {
            var view = new View { right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward };
            var aim = at;
            float depth = boss.height / (share * 2 * lens.tan);
            for (int i = 0; i < 3; i++)
            {
                view.eye = boss.middle - view.Ray(aim, lens) * depth;
                var rect = boss.Rect(view, lens);
                depth *= rect.height / share;
                aim -= rect.center - at;
            }
            view.eye = boss.middle - view.Ray(aim, lens) * depth;
            return view;
        }
        // How much of the boss props hide from view: 0 all of it seen, 1 none of it, 100 with the camera inside a part. Only a
        // part between the camera and the boss counts (the team: 'treat props behind the boss as fine ... only props between
        // the camera and the boss that hide the boss's body count'; stage 1's rack stands right behind its spawn). The second
        // answer weighed a part by its middle's depth against the boss's and its outline's overlap with the boss's box, and
        // stage 1's orange box (the gate's coral pillar, as tall as the boss and beside its feet) still hid its feet and lower
        // body for the whole shot (the team's capture of 1-5 on develop, 2026-12-03: 'use the boss's full bounds, feet
        // included ... no prop between the camera and any part of the boss ... penalize lower-body occlusion strongly'). Now
        // points over the boss's full reach across the view and its full height, on the upright plane through its feet, and
        // along its front at its feet, are each looked at from the eye: a point is hidden when the line to it passes through
        // a part on the way (a part the point stands inside is the boss reaching into it, not in the way). The lower body's
        // points (under LowBody of its height, and the feet's front) count LowWeight times.
        // Strict, for the low shot (2026-12-04, after 2-7's capture: '보스 등장 애니메이션 너무 하이앵글이야 4번째 사진처럼 각도를
        // 바꿔줘', the gate's coral pillar over the boss's belly): the body's middle (across less than Core of its reach either
        // way) is looked at in more columns (LowAcross: ±.25 too), and a point of it inside a part is hidden (the prop stands
        // over the body; only the arms reach into the parts beside it); a point up to Snug of the boss's height under a part
        // is in it (the gate's pillars stand .08 off the ground, its lowest points .08 up). body: whether any point of the
        // middle is hidden.
        static readonly float[] Across = { -1, -.5f, 0, .5f, 1 }, Up = { .02f, .18f, .34f, .5f, .66f, .82f, .98f }, FeetAcross = { -.5f, 0, .5f },
            LowAcross = { -1, -.5f, -.25f, 0, .25f, .5f, 1 };
        const float LowBody = .4f, LowWeight = 2.5f, Core = .5f, Snug = .03f;
        static readonly List<Bounds> inWay = new List<Bounds>();
        static float Hidden(View view, Body boss, List<Bounds> pieces, bool strict, out bool body)
        {
            body = false;
            var across = view.right; across.y = 0; across = across.normalized * boss.radius;
            var ahead = Vector3.Cross(across, Vector3.up).normalized * (boss.radius * .5f); // away from the camera, as deep as Rect's box
            // Only parts near the lines from the eye to the boss can cross them (the boss within reach of its middle).
            float reach = Mathf.Sqrt(Sq(boss.radius) + Sq(boss.height * .5f));
            inWay.Clear();
            foreach (var b in pieces)
            {
                if (b.Contains(view.eye)) { body = strict; return 100; }
                if (Distance(b.center, view.eye, boss.middle) <= b.extents.magnitude + reach) inWay.Add(b);
            }
            if (inWay.Count == 0) return 0;
            float hidden = 0, all = 0, snug = strict ? boss.height * Snug : 0; bool middleHidden = false;
            foreach (float v in Up) foreach (float u in strict ? LowAcross : Across) Look(boss.feet + across * u + Vector3.up * (boss.height * v), v < LowBody ? LowWeight : 1, u);
            foreach (float u in FeetAcross) Look(boss.feet - ahead + across * u + Vector3.up * (boss.height * Up[0]), LowWeight, u);
            body = middleHidden;
            return hidden / all;

            void Look(Vector3 point, float weight, float u)
            {
                all += weight;
                bool middle = strict && Mathf.Abs(u) < Core;
                foreach (var b in inWay)
                {
                    bool inside = point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z && point.y >= b.min.y - snug && point.y <= b.max.y;
                    if (inside && !middle) continue; // the boss reaching into it
                    if (inside || Blocks(b, view.eye, point)) { hidden += weight; middleHidden |= middle; return; }
                }
            }
        }
        // How far point lies from the segment a-b.
        static float Distance(Vector3 point, Vector3 a, Vector3 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (a + ab * t - point).magnitude;
        }
        // Whether the line from from to to passes through the box on the way (stopping a little short of to): the slabs.
        static bool Blocks(Bounds box, Vector3 from, Vector3 to)
        {
            var d = to - from; float t0 = 0, t1 = 1 - .1f / Mathf.Max(.2f, d.magnitude);
            for (int i = 0; i < 3; i++)
            {
                float o = from[i], v = d[i], lo = box.min[i], hi = box.max[i];
                if (Mathf.Abs(v) < 1e-6f) { if (o < lo || o > hi) return false; continue; }
                float a = (lo - o) / v, c = (hi - o) / v;
                if (a > c) (a, c) = (c, a);
                t0 = Mathf.Max(t0, a); t1 = Mathf.Min(t1, c);
                if (t0 > t1) return false;
            }
            return true;
        }
        // The map's floor and road cells (DefenseBattle.ShotFloor), looked up by where they lie on a grid of their size; the
        // ground they lie on (the boss's feet) and their middle.
        readonly HashSet<Vector2Int> floorCells = new HashSet<Vector2Int>();
        Vector2 floorOrigin; float floorSize = 1, groundY; Vector3 mapMiddle;
        void SetFloor(IReadOnlyList<Rect> cells, float ground)
        {
            floorCells.Clear(); groundY = ground; mapMiddle = new Vector3(area.center.x, ground, area.center.z);
            if (cells == null || cells.Count == 0) return;
            floorOrigin = cells[0].min; floorSize = Mathf.Max(.01f, cells[0].width);
            var sum = Vector2.zero;
            foreach (var cell in cells) { floorCells.Add(Vector2Int.RoundToInt((cell.min - floorOrigin) / floorSize)); sum += cell.center; }
            sum /= cells.Count; mapMiddle = new Vector3(sum.x, ground, sum.y);
        }
        // The share of the open screen (DefenseBossWarning.Open: under the raised band and, counted half, over it) that shows
        // the map from view (the team: 'the map should fill the frame behind and around the boss, with no large empty void'):
        // a grid of points on screen, each looked through to the ground and found on a floor cell or not.
        float Filled(View view, Lens lens, Vector4 open)
        {
            if (floorCells.Count == 0) return 1;
            float seen = 0, all = 0;
            for (int row = 0; row < 7; row++)
            {
                bool under = row < 5; float weight = under ? 1 : .5f;
                float y = under ? Mathf.Lerp(open.x, open.y, (row + .5f) / 5) : Mathf.Lerp(open.z, open.w, (row - 4.5f) / 2);
                for (int column = 0; column < 12; column++)
                {
                    all += weight;
                    var ray = view.Ray(new Vector2((column + .5f) / 12, y), lens);
                    if (ray.y > -.01f) continue; // over the horizon
                    var p = view.eye + ray * ((groundY - view.eye.y) / ray.y);
                    if (floorCells.Contains(Vector2Int.FloorToInt((new Vector2(p.x, p.z) - floorOrigin) / floorSize))) seen += weight;
                }
            }
            return seen / all;
        }
        // The parts that may stand in the way, each as its renderer's box: what lies flat on the floor is left out, and so is
        // any part the boss stands inside (an outline drawn round a whole prop, as the gate's: the prop's own parts count).
        // The low shot's parts are pieces of meshes (AddPieces, 2026-12-04): it leaves out a piece the boss's upright centre
        // line, feet to head, runs through (the gate's black top bar through its chest on stage 2, inside its body).
        static List<Bounds> Pieces(IReadOnlyList<Bounds> parts, Body boss, bool low)
        {
            var pieces = new List<Bounds>();
            foreach (var b in parts) if (b.max.y >= boss.feet.y + .15f && !(low ? Through(b, boss) : b.Contains(boss.middle))) pieces.Add(b);
            return pieces;
        }
        static bool Through(Bounds b, Body boss) => boss.feet.x >= b.min.x && boss.feet.x <= b.max.x && boss.feet.z >= b.min.z &&
            boss.feet.z <= b.max.z && b.max.y >= boss.feet.y && b.min.y <= boss.feet.y + boss.height;
        // A renderer's mesh in its separate pieces (triangles joined through shared corners, corners at one place taken as one),
        // each piece's box made as the renderer's own bounds are (its local box's corners through the renderer's matrix): the
        // gate's cream panels and red strips, one mesh each over both pillars, are a box on each pillar, not one across the
        // doorway. The renderer's bounds when its mesh cannot be read (not readable, statically batched, skinned, not
        // triangles). Each mesh is split once (2026-12-04: '2스테이지 보스도 1스테이지 보스처럼 카메라 회전 다시 하도록 해줘').
        static readonly Dictionary<Mesh, Bounds[]> meshPieces = new Dictionary<Mesh, Bounds[]>();
        public static void AddPieces(Renderer renderer, List<Bounds> into)
        {
            var mesh = renderer is MeshRenderer && !renderer.isPartOfStaticBatch && renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (!mesh || !mesh.isReadable) { into.Add(renderer.bounds); return; }
            if (!meshPieces.TryGetValue(mesh, out var local)) meshPieces[mesh] = local = LocalPieces(mesh);
            if (local.Length == 0) { into.Add(renderer.bounds); return; }
            var matrix = renderer.localToWorldMatrix;
            foreach (var box in local)
            {
                var world = new Bounds(matrix.MultiplyPoint3x4(box.center), Vector3.zero);
                for (int c = 0; c < 8; c++)
                    world.Encapsulate(matrix.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents,
                        new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1))));
                into.Add(world);
            }
        }
        static Bounds[] LocalPieces(Mesh mesh)
        {
            for (int s = 0; s < mesh.subMeshCount; s++) if (mesh.GetTopology(s) != MeshTopology.Triangles) return Array.Empty<Bounds>();
            var vertices = mesh.vertices; var triangles = mesh.triangles;
            // One corner a place, to a tenth of a millimetre: a mesh split at its hard edges is still one piece.
            var places = new Dictionary<Vector3Int, int>(); var corner = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = Vector3Int.RoundToInt(vertices[i] * 10000);
                if (!places.TryGetValue(key, out corner[i])) places[key] = corner[i] = places.Count;
            }
            var parent = new int[places.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Root(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int a = Root(corner[triangles[t]]);
                parent[Root(corner[triangles[t + 1]])] = a; parent[Root(corner[triangles[t + 2]])] = a;
            }
            var boxes = new Dictionary<int, Bounds>();
            foreach (int v in triangles)
            {
                int root = Root(corner[v]);
                if (boxes.TryGetValue(root, out var box)) { box.Encapsulate(vertices[v]); boxes[root] = box; }
                else boxes[root] = new Bounds(vertices[v], Vector3.zero);
            }
            var pieces = new Bounds[boxes.Count]; boxes.Values.CopyTo(pieces, 0);
            return pieces;
        }
        // The battle camera's lens: the tangent of half its height's angle, its width over height, and the shift
        // DefenseCameraLensOffset gives it (a share of the screen; the view's middle sits that much up).
        readonly struct Lens
        {
            public readonly float tan, aspect; public readonly Vector2 shift;
            public Lens(float fov, float aspect, Vector2 shift) { tan = Mathf.Tan(fov * .5f * Mathf.Deg2Rad); this.aspect = aspect; this.shift = shift; }
        }
        // The boss as a box: its feet, full height and reach round them.
        readonly struct Body
        {
            public readonly Vector3 feet, middle; public readonly float height, radius;
            public Body(Vector3 feet, float height, float radius) { this.feet = feet; this.height = height; this.radius = radius; middle = feet + Vector3.up * (height * .5f); }
            // Its box on screen (0-1 from the bottom left): its height, its reach either side across the view and half that
            // ahead and behind (it faces the camera through its entrance, and its reach is mostly across: its arms). A box its
            // reach every way stood much taller on screen than the boss looks from above (the team measured the boss a tenth of
            // the screen high where that box was framed at .16).
            public Rect Rect(View view, Lens lens)
            {
                var across = view.right; across.y = 0; across = across.normalized * radius;
                var ahead = Vector3.Cross(across, Vector3.up).normalized * (radius * .5f);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int c = 0; c < 8; c++)
                {
                    var s = view.Screen(feet + ((c & 1) == 0 ? -across : across) + ((c & 4) == 0 ? -ahead : ahead) + Vector3.up * ((c & 2) == 0 ? 0 : height), lens);
                    x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
                }
                return UnityEngine.Rect.MinMaxRect(x0, y0, x1, y1);
            }
        }
        // A camera as its position and axes.
        struct View
        {
            public Vector3 eye, right, up, forward;
            // The way from the eye through a point on screen (0-1 from the bottom left, with the lens's shift), one unit ahead.
            public Vector3 Ray(Vector2 at, Lens lens) =>
                forward + right * ((2 * at.x - 1 - 2 * lens.shift.x) * lens.tan * lens.aspect) + up * ((2 * at.y - 1 - 2 * lens.shift.y) * lens.tan);
            // A point on screen (0-1 from the bottom left, as the camera draws it with the lens's shift) and its depth ahead.
            public Vector3 Screen(Vector3 world, Lens lens)
            {
                var p = world - eye; float z = Vector3.Dot(p, forward), d = Mathf.Max(z, .01f);
                return new Vector3(.5f + .5f * (Vector3.Dot(p, right) / (d * lens.tan * lens.aspect) + 2 * lens.shift.x),
                    .5f + .5f * (Vector3.Dot(p, up) / (d * lens.tan) + 2 * lens.shift.y), z);
            }
        }

        // The player's camera (2026-11-25): the mouse wheel dollies toward the cursor, WASD and the arrows pan over the ground
        // (the screen's edges no longer pan, 2026-12-01). Targets move at once; the camera follows them a hair behind (SmoothDamp .1 s; the zoom .11 s,
        // 2026-11-28: '줌 러프 어지럽다 0.11초로') on unscaled time,
        // so pause and 2x/3x do not change it. The authored view frames the whole map; the wheel goes out past it to MaxDistance
        // (2026-12-02: '최소로 보는 거 더 줄일 수 있게'). The centre of the view may wander as far over the map as the zoom shows
        // less of it.
        // Dragging pans too (2026-11-28): the middle button pressed anywhere off UI (Alt held or not), the left one pressed on
        // empty ground (GrabGround). The ground under the cursor follows it once the cursor is DragPixels from the press; less
        // stays a click. A drag is not smoothed ('러프 없애봐'): the ground stays under the cursor every frame and nothing glides
        // after release.
        // Nothing the player does turns the view (2026-12-03: '우클릭 길게 누르면 맵 회전이 가능한데 이 기능 없애'): the same
        // day's orbit, the right button dragged round the map's centre as in 3ds Max, is gone. The view keeps the authored
        // heading and pitch, and a right press is the battle's alone (it drops a robot being placed).
        // Gate: whether the keys and the pointer may move the camera this frame (DefenseBattle.CameraInput: the code panel,
        // text fields, menus, the lesson's locks and the pointer over UI); drag: nothing blocks a held drag.
        public Func<(bool keys, bool wheel, bool drag)> Gate;
        // Recordings (ScreenTour) lock out the real mouse and keyboard; a build has no screen tour.
#if UNITY_EDITOR
        public static bool InputLocked;
#else
        const bool InputLocked = false;
#endif
        public const float MinDistance = .42f, MaxDistance = 1.8f; // of the home view's distance to the ground (the start is StartDistance)
        const float SmoothSeconds = .1f, ZoomSeconds = .11f, PanSpeed = .85f;
        public const float WheelStep = .88f;
        public const float DragPixels = 7;
        Vector3 pan, panTarget, panVelocity;
        float dolly, dollyTarget, dollyVelocity;
        // Not kept over a script reload in Play: the reload brought it back, held or not, as an empty control with no device
        // that threw every frame (2026-11-29, CameraReloadCheck).
        [NonSerialized] UnityEngine.InputSystem.Controls.ButtonControl held; Vector2 pressAt, dragAt; bool dragging, groundPress;
        // DefenseBattle: this left press found nothing to click (empty ground, no robot), or armed a placement that places only
        // if it stays a click, so dragging it may pan.
        public void GrabGround() => groundPress = true;
        Bounds area = new Bounds(Vector3.zero, Vector3.one * 30);
        public void SetArea(Bounds ground) => area = ground; // the map's DeploymentArea, placed as its model is: the pan's limits
        // The home view's distance to the ground along its view (where its centre ray meets y = 0).
        float HomeDistance => Mathf.Max(1, homePosition.y / Mathf.Max(.05f, -(homeRotation * Vector3.forward).y));
        Vector3 UserPosition => homePosition + pan + homeRotation * Vector3.forward * dolly;
        public float Zoom => (HomeDistance - dolly) / HomeDistance; // 1 = home, MinDistance = closest, MaxDistance = furthest
        void Steer()
        {
            var (keys, wheelOn, drag) = Gate != null && !InputLocked ? Gate() : (!InputLocked, !InputLocked, !InputLocked);
            float dt = Time.unscaledDeltaTime;
            var keyboard = Keyboard.current; var mouse = Mouse.current;
            Vector2 move = Vector2.zero;
            if (keys && keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1;
            }
            if (mouse != null)
            {
                var at = mouse.position.ReadValue();
                DragPan(mouse, at, wheelOn, drag);
                if (at.x >= 0 && at.y >= 0 && at.x <= Screen.width && at.y <= Screen.height)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheelOn && Mathf.Abs(wheel) > .01f) ZoomAt(at, wheel > 0 ? WheelStep : 1 / WheelStep); // a notch a step, whatever its units
                }
            }
            if (move != Vector2.zero)
            {
                var forward = homeRotation * Vector3.forward; forward.y = 0; forward.Normalize();
                var right = homeRotation * Vector3.right; right.y = 0; right.Normalize();
                panTarget += (right * move.x + forward * move.y).normalized * (PanSpeed * (HomeDistance - dollyTarget) * dt);
            }
            panTarget = ClampPan(panTarget, dollyTarget);
            if (held != null && dragging) { pan = panTarget; panVelocity = Vector3.zero; }
            else pan = Vector3.SmoothDamp(pan, panTarget, ref panVelocity, SmoothSeconds, Mathf.Infinity, dt);
            dolly = Mathf.SmoothDamp(dolly, dollyTarget, ref dollyVelocity, ZoomSeconds, Mathf.Infinity, dt);
            var position = UserPosition;
            if ((battleCamera.transform.position - position).sqrMagnitude > 1e-8f || battleCamera.transform.rotation != homeRotation)
                battleCamera.transform.SetPositionAndRotation(position, homeRotation);
        }
        void DragPan(Mouse mouse, Vector2 at, bool offUI, bool open)
        {
            if (held == null && open)
            {
                held = mouse.middleButton.wasPressedThisFrame && offUI ? mouse.middleButton : groundPress && mouse.leftButton.isPressed ? mouse.leftButton : null;
                pressAt = dragAt = at; dragging = false;
            }
            groundPress = false;
            if (held == null) return;
            if (!open || !held.isPressed) { held = null; return; }
            if (!dragging && (at - pressAt).sqrMagnitude < DragPixels * DragPixels) return;
            if (!dragging) { panTarget = pan; panVelocity = Vector3.zero; } // the drag holds the view where it is drawn: a glide under way stops
            dragging = true;
            // The rays through the two points keep their directions wherever the camera is: it moves by the ground between them.
            var from = homePosition + homeRotation * Vector3.forward * dollyTarget;
            Vector3 a = battleCamera.ScreenPointToRay(dragAt).direction, b = battleCamera.ScreenPointToRay(at).direction;
            dragAt = at;
            if (a.y < -.01f && b.y < -.01f) Pan(a * (-from.y / a.y) - b * (-from.y / b.y));
        }
        // Zoom by factor (of the distance to the ground) keeping the ground under the screen point where it is.
        public void ZoomAt(Vector2 screen, float factor)
        {
            float distance = HomeDistance;
            float next = Mathf.Clamp(distance - dollyTarget, distance * MinDistance, distance * MaxDistance);
            next = Mathf.Clamp(next * factor, distance * MinDistance, distance * MaxDistance);
            float newDolly = distance - next;
            // The ray through the point keeps its direction whatever the camera's position (rotation and lens stay).
            var direction = battleCamera.ScreenPointToRay(screen).direction;
            if (direction.y > -.01f) { dollyTarget = newDolly; return; }
            Vector3 Ground(Vector3 from) => from + direction * (-from.y / direction.y);
            var before = Ground(homePosition + panTarget + homeRotation * Vector3.forward * dollyTarget);
            var after = Ground(homePosition + panTarget + homeRotation * Vector3.forward * newDolly);
            dollyTarget = newDolly;
            var shift = before - after; shift.y = 0;
            panTarget = ClampPan(panTarget + shift, dollyTarget);
        }
        public void Pan(Vector3 worldShift) { panTarget = ClampPan(panTarget + new Vector3(worldShift.x, 0, worldShift.z), dollyTarget); }
        // The view's centre (where the home view's centre ray meets the ground, moved by the pan) stays over the map: at home it
        // moves a quarter of the map (2026-11-28: 4% read as no pan at all), and the closer the zoom, the further it may go, up to
        // the map's edges. Out past home it keeps home's quarter. Both limits are the map's box made Looser times as big round its
        // centre (2026-12-05, '카메라 이동제한 조금 풀거야. 30%정도 더 풀어').
        public const float HomePan = .25f, Looser = 1.3f;
        Vector3 ClampPan(Vector3 value, float dollyAt)
        {
            float closer = Mathf.InverseLerp(1f, MinDistance, (HomeDistance - dollyAt) / HomeDistance);
            var area = new Bounds(this.area.center, this.area.size * Looser);
            var half = area.extents * Mathf.Lerp(HomePan, 1f, closer);
            var centre = homePosition + homeRotation * Vector3.forward * HomeDistance;
            float Axis(float c, float v, float h, float min, float max)
            {
                // The home view's own centre always counts as over the map, even where it lies off the map's box.
                float lo = Mathf.Max(Mathf.Min(min, c), c - h), hi = Mathf.Min(Mathf.Max(max, c), c + h);
                return Mathf.Clamp(c + v, lo, hi) - c;
            }
            return new Vector3(Axis(centre.x, value.x, half.x, area.min.x, area.max.x), 0, Axis(centre.z, value.z, half.z, area.min.z, area.max.z));
        }
    }
}

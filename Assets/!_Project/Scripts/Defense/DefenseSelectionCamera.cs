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
        public const float StartDistance = 1.3f;
        public void SetHome(Vector3 position, Quaternion orientation)
        {
            Initialize();
            homePosition = destination = position; homeRotation = rotation = orientation; elapsed = activeSeconds; focused = false;
            pushSeconds = 0; punchTime = -1;
            pan = panTarget = panVelocity = Vector3.zero; dollyVelocity = 0; held = null;
            dolly = dollyTarget = HomeDistance * (1 - StartDistance);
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
        // 들어와. 조금 떨어진 상태에서 애니메이션을 적용 시켜'): it was 13 units back along the player's own view, the boss big on
        // screen, the gate it comes out of across it and the WARNING band over it. Now the way to look at it is worked out round
        // it from the map (FrameBoss), the camera further back (the boss WideShare of the screen high, with the map round it),
        // the boss low on the screen in the part the WARNING leaves clear (DefenseBossWarning.BossZone). It moves there in
        // ShotMoveSeconds, then pushes in slowly along the same line (the boss stays where it is on screen, PushIn of the
        // distance at the end) until the battle calls Restore at DefenseBossAura.CameraBackAt; the landing and the roar kick the
        // lens narrower for a moment (Punch). On GameClock, as the entrance is.
        public const float ShotMoveSeconds = .8f, ShotBackSeconds = .55f;
        const float WideShare = .16f, PushIn = .84f, PunchSeconds = .8f;
        Vector3 shotWide, shotClose;
        float pushSeconds, pushTime, punch, punchTime = -1;
        public void FocusBoss(Vector3 feet, float height, float radius, IReadOnlyList<Bounds> parts)
        {
            Initialize();
            var shot = FrameBoss(new Body(feet, height, radius), parts);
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

        // The way to look at the boss: turned up to 105° either way from the player's heading (Turns) and pitched 40-78°
        // (Pitches), each scored by how much of the boss (and a Margin round it) the map's parts cover on screen at the shot's
        // start and at the end of its push-in (Covered), plus a little for turning from the player's heading (TurnCost) and
        // for leaving their usual pitch (PitchCost). A part nearer than the boss is in the way and counts Front times; one
        // behind it is backdrop and counts Behind times (the gate a boss comes out of stands right at its back on every map:
        // behind it is the best there is). The cheapest way wins.
        static readonly float[] Turns = { 0, 15, -15, 30, -30, 45, -45, 60, -60, 75, -75, 90, -90, 105, -105 }, Pitches = { 40, 50, 60, 70, 78 };
        const float Front = 4, Behind = .35f, TurnCost = .3f, PitchCost = .15f, Margin = .2f;
        View FrameBoss(Body boss, IReadOnlyList<Bounds> parts)
        {
            var lens = new Lens(homeFov, battleCamera.aspect, battleCamera.TryGetComponent(out DefenseCameraLensOffset offset) ? offset.Offset : Vector2.zero);
            var zone = DefenseBossWarning.BossZone(Screen.width, Screen.height);
            var pieces = Pieces(parts, boss);
            var forward = homeRotation * Vector3.forward;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            float usual = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-forward.y, -1, 1)) * Mathf.Rad2Deg, 45, 60);
            View best = default; float least = float.PositiveInfinity; bool any = false;
            foreach (float turn in Turns) foreach (float pitch in Pitches)
            {
                var view = Aim(boss, Quaternion.Euler(pitch, yaw + turn, 0) * Vector3.forward, lens, zone);
                var close = view; close.eye = boss.middle + (view.eye - boss.middle) * PushIn;
                float cost = Mathf.Max(Covered(view, boss, pieces, lens), Covered(close, boss, pieces, lens)) +
                    TurnCost * Sq(turn / 90) + PitchCost * Sq((pitch - usual) / 30);
                if (!any || cost < least) { any = true; least = cost; best = view; }
            }
            return best;
        }
        static float Sq(float x) => x * x;
        // The camera on the line dir through the boss's middle, tilted up so the boss stands a little under the middle of the
        // clear part of the screen (the roar's swell grows up into the room over it), far enough back that it stands WideShare
        // of the screen high: measured on screen and set again, a few times over.
        static View Aim(Body boss, Vector3 dir, Lens lens, Vector2 zone)
        {
            float aim = Mathf.Lerp(zone.x, zone.y, .44f);
            float slope = (2 * aim - 1 - 2 * lens.shift.y) * lens.tan; // the boss's middle in the view: up over ahead
            float distance = boss.height / (WideShare * 2 * lens.tan);
            for (int i = 0; i < 3; i++)
            {
                var rect = boss.Rect(View.Along(boss.middle - dir * distance, dir, slope), lens);
                distance *= rect.height / WideShare;
                slope -= (rect.center.y - aim) * 2 * lens.tan; // the box's middle on screen, a little off its middle point's
            }
            return View.Along(boss.middle - dir * distance, dir, slope);
        }
        // How much of the boss, a Margin round it, the parts cover on screen from view: each part's outline (the hull of its
        // box's corners) clipped to the boss's box, as a share of it, Front times for a part nearer than the boss's middle.
        // A part reaching behind the camera is beside it, not between it and the boss: left out.
        static float Covered(View view, Body boss, List<Bounds> pieces, Lens lens)
        {
            var rect = boss.Rect(view, lens);
            float pad = rect.height * Margin;
            rect = Rect.MinMaxRect(rect.xMin - pad, rect.yMin - pad, rect.xMax + pad, rect.yMax + pad);
            float area = rect.width * rect.height, depth = Vector3.Dot(boss.middle - view.eye, view.forward), sum = 0;
            if (area <= 0) return 0;
            foreach (var b in pieces)
            {
                if (b.Contains(view.eye)) return 100; // the camera inside a prop
                bool near = false; float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int c = 0; c < 8 && !near; c++)
                {
                    var s = view.Screen(new Vector3((c & 1) == 0 ? b.min.x : b.max.x, (c & 2) == 0 ? b.min.y : b.max.y, (c & 4) == 0 ? b.min.z : b.max.z), lens);
                    near = s.z < .3f; corners[c] = s;
                    x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
                }
                if (near || x1 <= rect.xMin || x0 >= rect.xMax || y1 <= rect.yMin || y0 >= rect.yMax) continue;
                float covered = Clipped(rect);
                if (covered <= 0) continue;
                sum += covered / area * (Vector3.Dot(b.center - view.eye, view.forward) < depth ? Front : Behind);
            }
            return sum;
        }
        // The parts cut into pieces at most a unit across near the boss (a long panel half in front of it and half behind it
        // counts as both), leaving out what lies flat on the floor and any part the boss stands inside (an outline drawn round
        // a whole prop: the prop's own pieces count).
        static List<Bounds> Pieces(IReadOnlyList<Bounds> parts, Body boss)
        {
            var pieces = new List<Bounds>();
            foreach (var b in parts)
            {
                if (b.max.y < boss.feet.y + .15f || b.Contains(boss.middle)) continue;
                var gap = new Vector2(Mathf.Max(0, Mathf.Max(b.min.x - boss.feet.x, boss.feet.x - b.max.x)), Mathf.Max(0, Mathf.Max(b.min.z - boss.feet.z, boss.feet.z - b.max.z)));
                int nx = 1, nz = 1;
                if (gap.magnitude < 8) { nx = Mathf.Clamp(Mathf.CeilToInt(b.size.x), 1, 6); nz = Mathf.Clamp(Mathf.CeilToInt(b.size.z), 1, 6); }
                var size = new Vector3(b.size.x / nx, b.size.y, b.size.z / nz);
                for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
                    pieces.Add(new Bounds(new Vector3(b.min.x + size.x * (i + .5f), b.center.y, b.min.z + size.z * (j + .5f)), size));
            }
            return pieces;
        }
        // The area of the hull of corners (on screen) inside rect: the hull (Andrew's monotone chain), cut by each side of the
        // rect in turn (Sutherland-Hodgman), then its area (the shoelace).
        static readonly Vector3[] corners = new Vector3[8];
        static readonly List<Vector2> hull = new List<Vector2>(16), cut = new List<Vector2>(16), sorted = new List<Vector2>(8);
        static float Clipped(Rect rect)
        {
            sorted.Clear(); foreach (var c in corners) sorted.Add(c);
            sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            hull.Clear();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = hull.Count;
                for (int k = 0; k < sorted.Count; k++)
                {
                    var p = sorted[pass == 0 ? k : sorted.Count - 1 - k];
                    while (hull.Count >= start + 2 && Turn(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count - 1); // each chain's last point starts the other
            }
            for (int side = 0; side < 4 && hull.Count > 2; side++)
            {
                cut.Clear();
                for (int k = 0; k < hull.Count; k++)
                {
                    Vector2 a = hull[k], b = hull[(k + 1) % hull.Count];
                    bool ina = Inside(a, rect, side), inb = Inside(b, rect, side);
                    if (ina) cut.Add(a);
                    if (ina != inb) cut.Add(Cross(a, b, rect, side));
                }
                hull.Clear(); hull.AddRange(cut);
            }
            float area = 0;
            for (int k = 0; k < hull.Count; k++) { Vector2 a = hull[k], b = hull[(k + 1) % hull.Count]; area += a.x * b.y - b.x * a.y; }
            return Mathf.Abs(area) * .5f;
        }
        static float Turn(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        static bool Inside(Vector2 p, Rect r, int side) => side == 0 ? p.x >= r.xMin : side == 1 ? p.x <= r.xMax : side == 2 ? p.y >= r.yMin : p.y <= r.yMax;
        static Vector2 Cross(Vector2 a, Vector2 b, Rect r, int side)
        {
            float edge = side == 0 ? r.xMin : side == 1 ? r.xMax : side == 2 ? r.yMin : r.yMax;
            float t = side < 2 ? (edge - a.x) / (b.x - a.x) : (edge - a.y) / (b.y - a.y);
            return Vector2.Lerp(a, b, t);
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
            // Its box on screen (0-1 from the bottom left).
            public Rect Rect(View view, Lens lens)
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int c = 0; c < 8; c++)
                {
                    var s = view.Screen(feet + new Vector3((c & 1) == 0 ? -radius : radius, (c & 2) == 0 ? 0 : height, (c & 4) == 0 ? -radius : radius), lens);
                    x0 = Mathf.Min(x0, s.x); y0 = Mathf.Min(y0, s.y); x1 = Mathf.Max(x1, s.x); y1 = Mathf.Max(y1, s.y);
                }
                return UnityEngine.Rect.MinMaxRect(x0, y0, x1, y1);
            }
        }
        // A camera as its position and axes.
        struct View
        {
            public Vector3 eye, right, up, forward;
            // At eye, looking along dir tilted up so that dir is slope (up over ahead) in its view.
            public static View Along(Vector3 eye, Vector3 dir, float slope)
            {
                var right = Vector3.Cross(Vector3.up, dir).normalized; var lift = Vector3.Cross(dir, right);
                float tilt = Mathf.Atan(-slope);
                var forward = dir * Mathf.Cos(tilt) + lift * Mathf.Sin(tilt);
                return new View { eye = eye, right = right, forward = forward, up = Vector3.Cross(forward, right) };
            }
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
        // Dragging pans too (2026-11-28): the middle button pressed anywhere off UI, the left one pressed on empty ground
        // (GrabGround). The ground under the cursor follows it once the cursor is DragPixels from the press; less stays a click.
        // A drag is not smoothed ('러프 없애봐'): the ground stays under the cursor every frame and nothing glides after release.
        // Orbit as in 3ds Max (2026-12-03: '회전축을 0,0,0을 기준으로 해 ... alt+휠로 하는 기능이랑 똑같이'): the right button
        // (only it: '회전은 우클릭으로만', the middle button pans with or without Alt) dragged turns the view round the map's centre on the ground (its DeploymentArea's x-z centre, '앵커포인트를 맵중앙에'): across round the up axis, up and
        // down round the view's horizontal axis, its pitch kept between MinPitch and MaxPitch. Less than DragPixels stays a
        // plain right click.
        // Gate: whether the keys and the pointer may move the camera this frame (DefenseBattle.CameraInput: the code panel,
        // text fields, menus, the lesson's locks and the pointer over UI); drag: nothing blocks a held drag.
        public Func<(bool keys, bool wheel, bool drag)> Gate;
        // Recordings (ScreenTour) lock out the real mouse and keyboard.
        public static bool InputLocked;
        const float DegreesPerPixel = .3f, MinPitch = 15, MaxPitch = 85;
        public const float MinDistance = .42f, MaxDistance = 1.8f; // of the home view's distance to the ground (the start is StartDistance)
        const float SmoothSeconds = .1f, ZoomSeconds = .11f, WheelStep = .88f, PanSpeed = .85f;
        public const float DragPixels = 7;
        Vector3 pan, panTarget, panVelocity;
        float dolly, dollyTarget, dollyVelocity;
        // Not kept over a script reload in Play: the reload brought it back, held or not, as an empty control with no device
        // that threw every frame (2026-11-29, CameraReloadCheck).
        [NonSerialized] UnityEngine.InputSystem.Controls.ButtonControl held; Vector2 pressAt, dragAt; bool dragging, groundPress;
        // DefenseBattle: this left press found nothing to click (empty ground, no robot, no placement), so dragging it may pan.
        public void GrabGround() => groundPress = true;
        Bounds area = new Bounds(Vector3.zero, Vector3.one * 30);
        public void SetArea(Bounds ground) => area = ground; // the map's DeploymentArea, placed as its model is: its x-z centre is the orbit's
        // The home view's distance to the ground along its view (where its centre ray meets y = 0).
        float HomeDistance => Mathf.Max(1, homePosition.y / Mathf.Max(.05f, -(homeRotation * Vector3.forward).y));
        Vector3 UserPosition => homePosition + pan + homeRotation * Vector3.forward * dolly;
        public float Zoom => (HomeDistance - dolly) / HomeDistance; // 1 = home, MinDistance = closest, MaxDistance = furthest
        public bool Panned => pan.sqrMagnitude > .01f || Mathf.Abs(dolly) > .05f;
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
                held = mouse.middleButton.wasPressedThisFrame && offUI ? mouse.middleButton : mouse.rightButton.wasPressedThisFrame && offUI ? mouse.rightButton :
                    groundPress && mouse.leftButton.isPressed ? mouse.leftButton : null;
                pressAt = dragAt = at; dragging = false;
            }
            groundPress = false;
            if (held == null) return;
            if (!open || !held.isPressed) { held = null; return; }
            if (!dragging && (at - pressAt).sqrMagnitude < DragPixels * DragPixels) return;
            if (!dragging) { panTarget = pan; panVelocity = Vector3.zero; } // the drag holds the view where it is drawn: a glide under way stops
            dragging = true;
            if (held == mouse.rightButton)
            { Orbit(new Vector3(area.center.x, 0, area.center.z), (at.x - dragAt.x) * DegreesPerPixel, (dragAt.y - at.y) * DegreesPerPixel); dragAt = at; return; }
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
        // The camera turned rigidly round point: by yaw round the up axis, by pitch (down is +) round its horizontal axis,
        // clamped to MinPitch..MaxPitch; the point stays where it is on screen. The pan so far goes into the turned home view
        // (the pan's limits then count from where the view looks, so they cannot pull it off the point), the glide under way
        // turns with the yaw and stays level.
        public void Orbit(Vector3 point, float yaw, float pitch)
        {
            float now = Mathf.Asin(Mathf.Clamp(-(homeRotation * Vector3.forward).y, -1, 1)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(now + pitch, Mathf.Min(MinPitch, now), Mathf.Max(MaxPitch, now)) - now;
            var spin = Quaternion.AngleAxis(yaw, Vector3.up);
            var turn = spin * Quaternion.AngleAxis(pitch, homeRotation * Vector3.right);
            homePosition = point + turn * (homePosition + pan - point); homeRotation = turn * homeRotation;
            panTarget = spin * (panTarget - pan); panVelocity = spin * panVelocity; pan = Vector3.zero;
        }
        public void Pan(Vector3 worldShift) { panTarget = ClampPan(panTarget + new Vector3(worldShift.x, 0, worldShift.z), dollyTarget); }
        // The view's centre (where the home view's centre ray meets the ground, moved by the pan) stays over the map: at home it
        // moves a quarter of the map (2026-11-28: 4% read as no pan at all), and the closer the zoom, the further it may go, up to
        // the map's edges. Out past home it keeps home's quarter.
        public const float HomePan = .25f;
        Vector3 ClampPan(Vector3 value, float dollyAt)
        {
            float closer = Mathf.InverseLerp(1f, MinDistance, (HomeDistance - dollyAt) / HomeDistance);
            var half = area.extents * Mathf.Lerp(HomePan, 1f, closer);
            var centre = homePosition + homeRotation * Vector3.forward * HomeDistance;
            float Axis(float c, float v, float h, float min, float max)
            {
                // The home view's own centre always counts as over the map: turned round a point near the edge it may lie off it.
                float lo = Mathf.Max(Mathf.Min(min, c), c - h), hi = Mathf.Min(Mathf.Max(max, c), c + h);
                return Mathf.Clamp(c + v, lo, hi) - c;
            }
            return new Vector3(Axis(centre.x, value.x, half.x, area.min.x, area.max.x), 0, Axis(centre.z, value.z, half.z, area.min.z, area.max.z));
        }
    }
}

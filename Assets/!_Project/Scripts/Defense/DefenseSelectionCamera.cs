using System;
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
            pan = panTarget = panVelocity = Vector3.zero; dollyVelocity = 0; held = null;
            dolly = dollyTarget = HomeDistance * (1 - StartDistance);
            battleCamera.transform.SetPositionAndRotation(UserPosition, orientation);
        }
        // Back to the player's view (the home view moved by their pan and zoom).
        public void Restore()
        {
            if (!initialized) return;
            focused = false;
            Begin(transitionSeconds); destination = UserPosition; rotation = homeRotation; viewport = homeRect; fov = homeFov;
        }
        public void FocusBoss(Vector3 target)
        {
            Initialize(); Begin(.75f); focused = true;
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
            if (elapsed >= activeSeconds) { if (!focused) Steer(); return; }
            elapsed += GameClock.Delta; // stands still behind the Esc menu, like the entrance it serves
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / Mathf.Max(.01f, activeSeconds)));
            battleCamera.transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, destination, t), Quaternion.Slerp(fromRotation, rotation, t));
            battleCamera.rect = new Rect(Mathf.Lerp(fromRect.x, viewport.x, t), Mathf.Lerp(fromRect.y, viewport.y, t),
                Mathf.Lerp(fromRect.width, viewport.width, t), Mathf.Lerp(fromRect.height, viewport.height, t));
            battleCamera.fieldOfView = Mathf.Lerp(fromFov, fov, t);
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
        // (only it: '회전은 우클릭으로만', the middle button pans with or without Alt) dragged turns the view round the map's centre on the ground (its tiles' x-z centre, '앵커포인트를 맵중앙에'): across round the up axis, up and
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
        Vector3 pivot; // the orbit's centre: the map tiles' x-z centre on the ground ('중앙이라는건 xz축')
        public void SetArea(Bounds ground, Vector3 mapCentre) { area = ground; pivot = new Vector3(mapCentre.x, 0, mapCentre.z); }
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
            { Orbit(pivot,(at.x - dragAt.x) * DegreesPerPixel, (dragAt.y - at.y) * DegreesPerPixel); dragAt = at; return; }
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

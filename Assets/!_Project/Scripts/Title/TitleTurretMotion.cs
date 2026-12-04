using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CodingGame.TitleScreen
{
    // The title's turret robot: its gun sways, and every shotInterval it fires a burst of burstCount shots (the recoil and the
    // muzzle flash here, the projectiles in TitleProjectileEffect), all from ShotPhase, the seconds since the burst began.
    // Clicks fire it too (2026-12-03: '처음에 뾰뾰뾱하고 총 쏘는 거 3번 클릭 시에 총이 나오게도 추가해줘 하지만 총 나오면 5초
    // 정도는 총 안 나와야해 효과음도 추가해줘 어울리는 걸로 뽑아서'): clicksToFire clicks on the robot (clickArea), each within
    // clickGap of the one before and with nothing of the interface over it, fire a burst at once, and for clickCooldown after it
    // clicks do nothing and do not count. That burst starts the round over, so the next one on its own comes a whole
    // shotInterval later, past the cooldown; a burst still under way (its projectiles too) ends first: two never overlap.
    // Each shot of the clicks' burst sounds: the battle's ranged shot (Resources/Sounds/shot, Kenney's laserSmall_000), a step
    // higher each time ("뾰뾰뾱"). The bursts it fires on its own stay silent as before (autoShotVolume 0): the title can idle
    // for minutes, and a burst every 6.4 s over the music would wear.
    public sealed class TitleTurretMotion : MonoBehaviour
    {
        public TitlePresentation presentation;
        public RectTransform gun;
        public TitleMuzzleFlash flash;
        public Vector2 home;
        public float shotInterval = 6.4f;
        public float aimDegrees = 2.5f;
        public float recoilDistance = 6;
        [Range(1, 4)] public int burstCount = 3;
        [Min(.1f)] public float burstSpacing = .16f;
        [Header("Clicks")]
        [Min(1), Tooltip("Clicks on the robot in a row that fire a burst")] public int clicksToFire = 3;
        [Min(.1f), Tooltip("Seconds allowed from one click to the next; a longer wait starts the count over")] public float clickGap = 1.5f;
        [Min(0), Tooltip("Seconds after a click-fired burst in which clicks do nothing and do not count")] public float clickCooldown = 5;
        [Tooltip("Where a click counts, in the gun's own space (its pivot at 0,0): the head, the gun and the legs under them")]
        public Rect clickArea = new Rect(-112, -86, 244, 180);
        [Header("Sound (Resources/Sounds/shot)")]
        [Range(0, 1), Tooltip("Each shot of a click-fired burst")] public float clickShotVolume = .7f;
        [Range(0, 1), Tooltip("Each shot of the bursts it fires on its own (0: silent)")] public float autoShotVolume;

        const float FirstPhase = 2.1f, RecoilSeconds = .25f, PitchStep = .04f;
        const string ShotSound = "Sounds/shot";
        public float MotionTime { get; private set; }
        public float AimAngle { get; private set; }
        public float Recoil { get; private set; }
        // Seconds since the burst under way began (the first comes on its own 4.3 s into the idle, as before).
        public float ShotPhase { get; private set; } = FirstPhase;
        // Clicks counted so far toward clicksToFire, and seconds left before clicks count again.
        public int Clicks { get; private set; }
        public float Cooldown { get; private set; }
        // The clicks' burst, waiting for the one under way to end.
        public bool BurstWaiting { get; private set; }
        // The projectiles drawn for its shots (the TitleProjectileEffect says so when it comes on).
        public TitleProjectileEffect Projectiles { get; set; }
        // From a burst's first shot until its last shot's recoil has settled and its projectile has struck.
        public float BurstSeconds => Mathf.Max((burstCount - 1) * burstSpacing + RecoilSeconds,
            Projectiles && Projectiles.isActiveAndEnabled ? Projectiles.BurstSeconds : 0);
        // It fires once the title's intro is over; without a title around it (UI.unity) it holds still.
        public bool Ready => presentation && presentation.IsReady;

        readonly List<RaycastResult> hits = new List<RaycastResult>();
        TitleBattlefieldView battlefield;
        Canvas canvas;
        float lastClick, burstVolume;
        AudioClip shotClip;
        AudioSource[] voices;

        // In the TitleBattlefieldUI prefab: the title it is shown on.
        void Awake()
        {
            if (!presentation) presentation = GetComponentInParent<TitlePresentation>();
            battlefield = GetComponentInParent<TitleBattlefieldView>();
            canvas = GetComponentInParent<Canvas>();
        }
        void Update()
        {
            if (!Ready) return;
            float delta = Time.unscaledDeltaTime;
            MotionTime += delta;
            AimAngle = Mathf.Sin(MotionTime * .7f) * aimDegrees;
            Cooldown = Mathf.Max(0, Cooldown - delta);
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) Click(mouse.position.ReadValue());
            float before = ShotPhase;
            ShotPhase += delta;
            bool clicked = BurstWaiting && ShotPhase >= BurstSeconds;
            if (clicked || ShotPhase >= shotInterval)
            {
                // A burst begins: the clicks' (the round starts over from it, and the cooldown runs) or the round's own.
                ShotPhase = clicked ? 0 : Mathf.Repeat(ShotPhase, shotInterval);
                before = -1;
                burstVolume = clicked ? clickShotVolume : autoShotVolume;
                if (clicked) { BurstWaiting = false; Cooldown = clickCooldown; }
            }
            float shot = ShotPhase;
            Recoil = 0;
            float flashIntensity = 0;
            for(int i=0;i<burstCount;i++)
            {
                float age=shot-i*burstSpacing;
                if(age>=0&&before<i*burstSpacing)Sound(i);
                if(age>=0&&age<RecoilSeconds)Recoil=Mathf.Max(Recoil,recoilDistance*Mathf.Pow(1-age/RecoilSeconds,2));
                if(age>=0&&age<.09f)flashIntensity=Mathf.Max(flashIntensity,1-age/.09f);
            }
            gun.localRotation = Quaternion.Euler(0, 0, AimAngle);
            gun.anchoredPosition = home + Vector2.left * Recoil;
            if (flash && !Mathf.Approximately(flash.Intensity, flashIntensity))
            { flash.Intensity = flashIntensity; flash.SetVerticesDirty(); }
        }

        // A click counts on the robot, each within clickGap of the one before; one elsewhere starts the count over. None counts
        // while the clicks' burst waits or cools down, or while the Esc menu or the coding-experience question is up.
        void Click(Vector2 at)
        {
            if (BurstWaiting || Cooldown > 0 || presentation.OverlayOpen) return;
            Clicks = !OnRobot(at) ? 0 : Time.unscaledTime - lastClick <= clickGap ? Clicks + 1 : 1;
            lastClick = Time.unscaledTime;
            if (Clicks < clicksToFire) return;
            Clicks = 0; BurstWaiting = true;
        }
        // In clickArea, with nothing of the interface over it there (the menu's buttons, the fade between scenes): the
        // battlefield's pictures take no clicks, so anything the pointer hits lies over the robot.
        bool OnRobot(Vector2 at)
        {
            var root = canvas ? canvas.rootCanvas : null;
            var eye = root && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(gun, at, eye, out var local) || !clickArea.Contains(local)) return false;
            var events = EventSystem.current;
            if (!events) return true;
            hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = at }, hits);
            return hits.Count == 0 || battlefield && hits[0].gameObject.transform.IsChildOf(battlefield.transform);
        }

        // One shot's sound as it leaves the muzzle, each of a burst a step higher, at the game's sound volume (VolumeSettings).
        // None while the Esc menu holds the sound (AudioListener.pause), so none is left to play when it closes.
        void Sound(int shot)
        {
            if (burstVolume <= 0 || AudioListener.pause) return;
            if (!shotClip) shotClip = Resources.Load<AudioClip>(ShotSound);
            if (!shotClip) return;
            voices ??= new AudioSource[4];
            var voice = voices[shot];
            if (!voice)
            {
                voice = voices[shot] = VolumeSettings.Route(gameObject.AddComponent<AudioSource>());
                voice.playOnAwake = false; voice.spatialBlend = 0; voice.pitch = 1 + PitchStep * shot;
            }
            voice.PlayOneShot(shotClip, burstVolume);
        }
    }
}

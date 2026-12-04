using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense
{
    // Shared conversions for views that mirror the simulation's XZ plane.
    static class DefenseViews
    {
        public static Vector3 World(Point p, float y = 0) => new Vector3(p.X, y, p.Y);
        // Deactivate first so the object stops rendering and raycasting this frame, before Destroy runs.
        public static void Discard(Component view)
        {
            if (!view) return;
            view.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(view.gameObject);
        }
        // A look-alike of a UI element (e.g. a palette block) under parent: copied while inactive so none of its scripts run,
        // then stripped to graphics and layout; the palette's stock count ("x1") is dropped. Returned inactive.
        public static RectTransform GraphicCopy(RectTransform source, Transform parent)
        {
            if(source.GetComponent<CodingGame.BlockCoding.CommandBlockView>())return BlockCopy(source,parent);
            var holder = new GameObject(source.name + " (copy)", typeof(RectTransform));
            holder.SetActive(false);
            holder.transform.SetParent(parent, false);
            var copy = (RectTransform)UnityEngine.Object.Instantiate(source.gameObject, holder.transform, false).transform;
            copy.gameObject.SetActive(true);
            // Reversed: a component that requires another goes first.
            foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
                if (!(behaviour is Graphic || behaviour is BaseMeshEffect || behaviour is LayoutGroup || behaviour is ContentSizeFitter || behaviour is LayoutElement || behaviour is RectMask2D || behaviour is Mask))
                {
                    // A slot's size comes from its script; keep that size once the script is gone.
                    var size = behaviour is ILayoutElement e ? new Vector2(e.preferredWidth, e.preferredHeight) : Vector2.zero;
                    var target = behaviour.gameObject;
                    UnityEngine.Object.DestroyImmediate(behaviour);
                    if (size != Vector2.zero && !target.GetComponent<LayoutElement>()) { var keep = target.AddComponent<LayoutElement>(); keep.preferredWidth = size.x; keep.preferredHeight = size.y; }
                }
            foreach (var label in copy.GetComponentsInChildren<Transform>(true)) if (label && label.name == "Stock") UnityEngine.Object.DestroyImmediate(label.gameObject);
            // An item out of stock is faded in the palette; the copy shows the block itself.
            foreach (var faded in copy.GetComponentsInChildren<CanvasGroup>(true)) faded.alpha = 1;
            copy.anchorMin = Vector2.zero; copy.anchorMax = Vector2.one; copy.pivot = new Vector2(.5f, .5f);
            copy.offsetMin = copy.offsetMax = Vector2.zero; copy.localScale = Vector3.one;
            var group = holder.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
            return (RectTransform)holder.transform;
        }
        static RectTransform BlockCopy(RectTransform source,Transform parent)
        {
            var holder=new GameObject(source.name+" (preview)",typeof(RectTransform),typeof(CanvasGroup));holder.SetActive(false);holder.transform.SetParent(parent,false);
            var rect=(RectTransform)holder.transform;rect.sizeDelta=new Vector2(Mathf.Max(100,source.rect.width),Mathf.Max(38,source.rect.height));
            var copy=(RectTransform)UnityEngine.Object.Instantiate(source.gameObject,rect,false).transform;copy.gameObject.SetActive(true);
            copy.anchorMin=Vector2.zero;copy.anchorMax=Vector2.one;copy.offsetMin=copy.offsetMax=Vector2.zero;
            foreach(var block in copy.GetComponentsInChildren<CodingGame.BlockCoding.CommandBlockView>(true))block.PreparePreview();
            var group=holder.GetComponent<CanvasGroup>();group.interactable=false;group.blocksRaycasts=false;
            return rect;
        }
    }

    public sealed class DefenseActorView : MonoBehaviour
    {
        [SerializeField] Transform head;
        [SerializeField] Renderer body;
        // Where an enemy's health bar (a world bar, ShowHealth) stands, a knocked-down robot's repair icon (ShowRepair).
        [SerializeField] Transform healthRoot;
        [SerializeField] LineRenderer beam;
        [SerializeField, Tooltip("레이저가 나가는 곳(사격형: 포신 끝). 비우면 머리 위치")] Transform muzzle;
        [SerializeField, Tooltip("떠서 나는 몸(이속형: 모델과 발 불꽃, Tools/Develop/Runner Thrusters). 비우면 뜨지 않음")] Transform hover;
        [SerializeField] ParticleSystem[] thrusters = Array.Empty<ParticleSystem>();
        // The 2-4 / 3-4 monsters (SupportMonsterArt): the part that swells on each heal/shield cast (healer's cross, shielder's
        // dome); a centipede's head/body/tail models or a pile's walking base and its layer colours, one shown per segment;
        // how high a pile's layers above the base sit; the Resources/Effects/Monsters effect played where a segment ends.
        [SerializeField] Transform pulsePart;
        [SerializeField] GameObject[] parts = Array.Empty<GameObject>();
        [SerializeField] float pileBase, pileStep;
        [SerializeField] string deathEffect = "";
        // The hovering body bobs on the battle clock (still while paused), each enemy at its own phase.
        float hoverY, hoverTime;
        const float HoverHeight = .06f, HoverHz = 1.1f;
        MaterialPropertyBlock colors;
        // The rigged models (CharacterAnimation): robots idle and play "Attack" on each attack, the monster walks on its own.
        Animator animator;
        static readonly int AttackTrigger = Animator.StringToHash("Attack"), AttackState = Animator.StringToHash("Attack");
        // The enemy robots (Resources/Models/CasualEnemyRobots, QueueEnemy; EnemyArtModels): Walking switches Idle/Walk,
        // WalkSpeed plays the walk at the enemy's speed. -1: not looked yet (the animator's parameters are read once it runs).
        static readonly int WalkingId = Animator.StringToHash("Walking"), WalkSpeedId = Animator.StringToHash("WalkSpeed");
        int walkParams = -1;
        // The queue's cargo train (EnemyQueue): each segment's view shows one car of it, following the road (FollowRoute).
        CodingGame.Art.EnemyRobots.QueueEnemyVisual train;
        CodingGame.Art.EnemyRobots.QueueTrainPathFollower follower;
        int car = -1; Vector3 trainScale; Vector3[] route; float routeAt;
        // A dequeue: the face slides back from where the fallen front car was onto this car (the next target), on the battle clock.
        bool wasFront; float headSlide; Vector3[] faceRest;
        const float HeadSlideSeconds = .4f;
        // The attack clip plays faster when the robot attacks more often than the clip lasts (0.8 s ranged clip);
        // a slash plays it so the sword passes straight ahead when the simulation's strike lands.
        float attackClip, attackInterval, strikeSpeed, pace = 1, walkRate = 1;
        // The monster's walk (build_game.py, fitted by MonsterModels) keeps its planted feet still at this speed, in the prefab's
        // own units a second; the view plays it faster or slower with the enemy's own speed. 0: played as it is.
        [SerializeField, Tooltip("걷기 클립에서 디딘 발이 뒤로 가는 속도(프리팹 단위/초, MonsterModels가 넣음). 0이면 그대로 재생")] float walkSpeed;
        public float WalkSpeed => walkSpeed;
        // Melee_Attack (1 s): the sampled sword sweeps clockwise from the left (-64° at .40, -10° at .45, +22° at .50).
        const float StrikeAt = .46f;
        Color baseColor, materialColor;
        float beamTime;
        public const float HealthLift = .3f;
        public Vector3 HealthAnchor => healthRoot.position;
        // The bar's width in the world: one unit at the actor's own scale (Heavy 1.3, Runner 0.8), as the cubes were.
        public float HealthWidth => transform.lossyScale.x;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        // Taunted by the tank's block() (stunned): reddened, angry, not purple (2026-12-04). A tree legion paints its whole tree with it (DefenseTreeView).
        public static readonly Color StunTint = new Color(1, .6f, .55f);
        Color shownTint = new Color(-1, -1, -1, -1);
        void Awake()
        {
            if (!head || !body || !healthRoot || !beam || !beam.sharedMaterial)
                throw new InvalidOperationException(name + ": ActorView Inspector 참조 누락");
            colors = new MaterialPropertyBlock(); materialColor = baseColor = body.sharedMaterial.GetColor("_BaseColor");
            healthRoot.position += Vector3.up * HealthLift; // clear of the head (9차 100: the bar sat on it)
            beam.enabled = false;
            animator = GetComponentInChildren<Animator>();
            train = GetComponentInChildren<CodingGame.Art.EnemyRobots.QueueEnemyVisual>(true);
            if (train) { follower = train.GetComponent<CodingGame.Art.EnemyRobots.QueueTrainPathFollower>(); trainScale = train.transform.localScale; faceRest = train.faces.Select(f => f.transform.localPosition).ToArray(); }
            partScales = parts.Select(p => p.transform.localScale).ToArray();
            if (hover) { hoverY = hover.localPosition.y; hoverTime = UnityEngine.Random.value * 10; }
            if (animator) attackClip = animator.runtimeAnimatorController.animationClips.Where(c => c.name.Contains("Attack")).Select(c => c.length).DefaultIfEmpty(0).First();
            if (animator) { model = animator.transform; modelRest = model.localRotation; headBone = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Head"); }
            shield = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "ReflectShield");
            if (body.sharedMaterial.HasProperty(SaturationId)) materialSaturation = body.sharedMaterial.GetFloat(SaturationId);
        }
        public void SyncRobot(RobotState bot, double time, Vector3 position, Quaternion viewRotation)
        {
            attackInterval = bot.Interval;
            down = bot.Down(time);
            Sync(position, false, false, knocked);
            ShowRepair(down ? (float)(bot.DownUntil - time) : 0, (float)time, viewRotation);
        }
        // Knocked down by a reflected hit (DefenseSimulation.KnockDown), as Overwatch's hacked turret: over DownSeconds the
        // model tilts forward DownTilt degrees, its head bone (the melee and ranged rigs'; the tank has none) droops and its
        // colours drain (Sync); held while down, then it stands back up over UpSeconds. Run on the battle clock (TickVisual).
        const float DownSeconds = .3f, UpSeconds = .4f, DownTilt = 15, HeadDroop = 30, DrainDark = .45f;
        static readonly int SaturationId = Shader.PropertyToID("_TextureSaturation");
        bool down, slumped; float downPose, materialSaturation = 1; // downPose: 0 standing .. 1 down
        Transform model, headBone; Quaternion modelRest, headBase, headSet;
        float Slump => Mathf.SmoothStep(0, 1, downPose);
        // After the animator: the model's tilt about its facing's side axis, the head bone turned on from the pose the
        // animator gave it this frame (or the one it had, when no clip keys it).
        void Droop()
        {
            float k = Slump;
            model.localRotation = Quaternion.AngleAxis(DownTilt * k, Vector3.right) * modelRest;
            if (headBone)
            {
                if (headBone.localRotation != headSet) headBase = headBone.localRotation;
                headBone.localRotation = headBase;
                if (k > 0) headBone.rotation = Quaternion.AngleAxis(HeadDroop * k, model.right) * headBone.rotation;
                headSet = headBone.localRotation;
            }
            slumped = k > 0;
        }
        // While down, where the health bar stood: three stars going round a faint ring over its head (dazed; 시안1 of
        // 시안/2026-12-04/다운 수리 아이콘, the user 2026-12-04) and the seconds left beside them, drawn over everything as the
        // status tag is. Hidden while up.
        Transform repair; Transform[] stars; TMPro.TextMeshPro repairTimer;
        // RepairTop: how far the stars reach over the ring's middle (the tag stands on it).
        const float OrbitWidth = .9f, OrbitHeight = .33f, StarSize = .38f, RepairLift = .5f, RepairTop = OrbitHeight / 2 + StarSize / 2, OrbitSeconds = 1.2f;
        static Material starMaterial, orbitMaterial, timerMaterial;
        public bool RepairShown => repair && repair.gameObject.activeSelf;
        void ShowRepair(float left, float time, Quaternion viewRotation)
        {
            if (left <= 0) { if (repair) { repair.gameObject.SetActive(false); repairTimer.enabled = false; } return; }
            if (!repair) BuildRepair();
            repair.gameObject.SetActive(true); repairTimer.enabled = true;
            var at = HealthAnchor + viewRotation * Vector3.up * RepairLift;
            repair.SetPositionAndRotation(at, viewRotation); WorldShape.KeepWorldScale(repair);
            float turn = time / OrbitSeconds * 360;
            for (int i = 0; i < stars.Length; i++)
            {
                // far: the back of the ring (up on screen), where a star is smaller and behind the front ones.
                float a = (turn + i * 120) * Mathf.Deg2Rad, far = Mathf.Sin(a);
                stars[i].localPosition = new Vector3(Mathf.Cos(a) * OrbitWidth / 2, far * OrbitHeight / 2, -.01f * (1 - far));
                stars[i].localScale = Vector3.one * StarSize * (1 - .2f * far);
                stars[i].localRotation = Quaternion.Euler(0, 0, -turn * .5f);
            }
            repairTimer.text = left.ToString("0.0") + "s";
            repairTimer.transform.SetPositionAndRotation(at + viewRotation * Vector3.right * (OrbitWidth / 2 + StarSize * .4f + repairTimer.rectTransform.sizeDelta.x * .5f), viewRotation);
        }
        void BuildRepair()
        {
            if (!starMaterial)
            {
                var shader = Resources.Load<Shader>("Effects/WorldIconOnTop");
                starMaterial = new Material(shader) { name = "Dizzy star", mainTexture = Resources.Load<Texture2D>("Effects/Robots/DizzyStar"), renderQueue = 3001 };
                orbitMaterial = new Material(shader) { name = "Dizzy orbit", mainTexture = Resources.Load<Texture2D>("Effects/Robots/DizzyOrbit"), renderQueue = 3000 };
            }
            repair = new GameObject("Repair icon").transform; repair.gameObject.layer = gameObject.layer; repair.SetParent(transform, false);
            IconQuad(repair, "Dizzy orbit", orbitMaterial, 1, new Vector3(0, 0, .01f)).localScale = new Vector3(OrbitWidth, OrbitHeight, 1);
            stars = new Transform[3];
            for (int i = 0; i < stars.Length; i++) stars[i] = IconQuad(repair, "Dizzy star", starMaterial, StarSize, Vector3.zero);
            repairTimer = OverheadLabel("Repair timer"); repairTimer.alignment = TMPro.TextAlignmentOptions.Left;
            repairTimer.color = UITheme.Sunny;
            if (!timerMaterial) { timerMaterial = new Material(repairTimer.fontSharedMaterial) { name = "Repair timer (on top)" }; timerMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always); }
            repairTimer.fontSharedMaterial = timerMaterial;
        }
        Transform IconQuad(Transform parent, string name, Material material, float size, Vector3 at)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>()); go.name = name;
            go.layer = gameObject.layer; go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size; go.transform.localPosition = at;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }
        // An enemy's health bar and a robot's status tag over its head, world objects turned to the camera (DefenseWorldBar),
        // the tag standing on the bar, or on a knocked-down robot's repair icon, so they never overlap at any zoom.
        DefenseWorldBar healthBar, guardBar; DefenseWorldTag statusTag;
        const float TagGap = .1f;
        public void ShowHealth(float health, float maximum, Quaternion viewRotation, float thickness = 1)
        {
            healthBar ??= new DefenseWorldBar(transform, "Health bar");
            healthBar.Show(HealthAnchor, viewRotation, HealthWidth, health, maximum, null, thickness);
        }
        // An enemy's bar (none on a pile's lower layers), 1.15 times a robot's thickness: the UI bars it replaces were at least
        // 6 px tall, and a normal enemy's is 41 px wide at the home view.
        public void ShowHealth(EnemyState enemy, Quaternion viewRotation)
        {
            healthBar ??= new DefenseWorldBar(transform, "Health bar", onTop: false);
            // A boss's health is at the top of the screen while that bar is up (DefenseBossBar), not over its head.
            if (ShowsHealth && !(enemy.Boss && DefenseBossBar.Showing)) ShowHealth(enemy.Health, enemy.Spec.health, viewRotation, 1.15f); else healthBar.Hide();
        }
        // text null: no tag. On the health bar or the repair icon, or where they would stand.
        public void ShowTag(string text, Quaternion viewRotation)
        {
            if (text == null && statusTag == null) return;
            statusTag ??= new DefenseWorldTag(transform);
            float lift = healthBar != null && healthBar.Shown ? healthBar.Height + TagGap : RepairShown ? RepairLift + RepairTop + TagGap : 0;
            statusTag.Show(text, HealthAnchor + viewRotation * Vector3.up * lift, viewRotation);
        }
        // The world height the tag's top reaches over the bar (the tutorial's box round the robot takes it in).
        public float TagTop => HealthAnchor.y + HealthWidth * DefenseWorldBar.Aspect + TagGap + DefenseWorldTag.ChipHeight;
        // The tank (2026-11-26; model A, 2026-12-03): its guard bar stands upright on its right (it lay under it and hid the
        // run button, 2026-12-03); it turns to the enemies it holds and plays Block with its lens (FX_Glass) up in front; with
        // the guard gone the lens shatters (ShieldShatter) and it plays Fall (slumped forward, held while down), then Rise when
        // the guard is full again; greyed, the guard bar red as it fills, a countdown over it.
        [SerializeField, Tooltip("탱커의 앞 보호막(렌즈, TankShieldA의 FX_Glass). 막는 동안만 보임")] Renderer lens;
        TMPro.TextMeshPro knockLabel; bool knocked; int tankState;
        static readonly int IdleState = Animator.StringToHash("Idle"), BlockState = Animator.StringToHash("Block"),
            FallState = Animator.StringToHash("Fall"), RiseState = Animator.StringToHash("Rise");
        const float GaugeLength = 1.6f, GaugeSide = 1.3f, GaugeHeight = 1.1f, TurnSpeed = 540;
        public void ShowTank(DefenseSimulation sim, RobotState bot, Camera camera)
        {
            double time = sim.Time; bool was = knocked; knocked = !bot.Holding(time);
            if (knocked && !was && time - (bot.KnockedUntil - bot.Knockback) < .2)
                Burst("ShieldShatter", lens && lens.enabled ? lens.bounds.center : body.bounds.center);
            // The enemies it holds at the front of their lines: it turns to them.
            var aim = Vector3.zero; int held = 0;
            foreach (var e in sim.Enemies)
                if (e.Active && e.BlockedBy == bot.Id && !e.Queued) { aim += DefenseViews.World(e.Position); held++; }
            if (held > 0 && !knocked)
            {
                var toward = aim / held - head.position; toward.y = 0;
                if (toward.sqrMagnitude > .001f) head.rotation = Quaternion.RotateTowards(head.rotation, Quaternion.LookRotation(toward), TurnSpeed * Time.deltaTime);
            }
            if (lens) lens.enabled = held > 0 && !knocked;
            int want = knocked ? FallState : was ? RiseState : held > 0 ? BlockState : IdleState;
            bool rising = tankState == RiseState && animator && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == RiseState;
            if (animator && want != tankState && !(rising && want != FallState))
            {
                animator.CrossFadeInFixedTime(want, .12f); tankState = want;
            }
            // Upright on its right, its middle at the robot's middle height: clear of the run button under its feet, the
            // health bar and tag over its head. The bar's fill runs bottom to top.
            var right = camera.transform.right;
            var gauge = transform.position + Vector3.up * GaugeHeight + right * GaugeSide;
            guardBar ??= new DefenseWorldBar(transform, "Guard bar");
            guardBar.Show(gauge + right * (GaugeLength * DefenseWorldBar.Aspect * .5f), camera.transform.rotation * Quaternion.Euler(0, 0, 90),
                GaugeLength, bot.Guard, bot.MaxGuard, knocked ? DefenseHealthBars.KnockedColor : DefenseHealthBars.GuardColor);
            if (!knockLabel) { knockLabel = OverheadLabel("Knock timer"); knockLabel.fontSize = 6; knockLabel.alignment = TMPro.TextAlignmentOptions.Left; }
            knockLabel.enabled = knocked;
            if (knocked)
            {
                knockLabel.text = "쓰러짐 " + ((float)(bot.KnockedUntil - time)).ToString("0.0") + "s"; knockLabel.color = DefenseHealthBars.KnockedColor;
                // left-aligned in its 4-unit box, starting just right of the bar
                knockLabel.transform.SetPositionAndRotation(gauge + right * (.3f + knockLabel.rectTransform.sizeDelta.x * .5f), camera.transform.rotation);
            }
        }
        // No energy shield round it while it guards (removed 2026-12-03, the user: '탱커로봇 보호막 이펙트 빼').
        public void SyncEnemy(EnemyState enemy, double time, Vector3 position, Quaternion viewRotation)
        {
            // Faces the way it walks (the monster model has a walk cycle).
            var step = position - transform.position; step.y = 0;
            // A tree legion's node sits up on its branch (DefenseTreeView), turned as its root is: the root turns here first, so
            // its whole tree poses from the heading it actually has.
            if (enemy.Node?.Parent != null) step = Vector3.zero;
            if (step.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(step);
            if (enemy.Node != null) position = DefenseTreeView.Of(this).Place(enemy, time, position);
            // Planted feet stay put at any speed (slowed, 1.0-1.95 by stage, the boss 1.65 times as big) and stand still while
            // it is stunned, blocked or (a reflector) reflecting.
            if (walkSpeed > 0)
                walkRate = enemy.BlockedBy != 0 || enemy.Stunned(time) || enemy.Reflecting ? 0 : enemy.Speed(time) / (walkSpeed * transform.lossyScale.z);
            baseColor = materialColor;
            sinceCast = (float)(time - enemy.LastAbility);
            if (bornAt < 0) bornAt = time;
            float lift = 0;
            if (enemy.Chain != null)
            {
                int at = ShowPart(enemy);
                if (train) ShowCar(enemy, at);
                float fall = Mathf.Clamp01((float)(time - bornAt) / .3f);
                if (enemy.Chain.Stack && at > 0)
                {
                    // A layer falls onto the pile from above, faster and faster, lands with a thump (squashed flat for a
                    // moment, a dust ring) and sits pileStep over the one below; higher layers a little narrower.
                    lift = pileBase + (at - 1) * pileStep + 1.8f * (1 - fall * fall);
                    if (fall >= 1 && !landed) { landed = true; Burst("StackPush", transform.position); }
                    float since = (float)(time - bornAt) - .3f, thump = since > 0 && since < .22f ? Mathf.Sin(Mathf.PI * since / .22f) : 0;
                    shape = new Vector3(1 + .18f * thump, 1 - .32f * thump, 1 + .18f * thump);
                    shape.x = shape.z *= 1 - .035f * (at - 1);
                    popScale = 1;
                }
                // A centipede segment (and a pile's walking base) pops in.
                else popScale = Mathf.Min(1, .3f + .7f * Mathf.Sin(Mathf.PI * .5f * fall) + .15f * Mathf.Sin(Mathf.PI * fall));
            }
            position += Vector3.up * lift;
            if (enemy.Node != null) baseColor = DefenseTreeView.Tint(enemy, time);
            if (enemy.Spec.type == EnemyType.Healer) ShowBeacon((float)time, viewRotation);
            ShowBubble(enemy.Shield > 0);
            bool open = enemy.Chain != null && enemy.Chain.Hittable == enemy;
            ShowsHealth = enemy.Chain == null || !enemy.Chain.Stack || open; // a pile shows one bar, its top layer's
            // The arrow and count over the open end: a pile's only, none over the queue train (the user asked it gone, 2026-12-03).
            ShowOpenEnd(open && enemy.Chain.Stack, open ? enemy.Chain.Segments.Count : 0, viewRotation, (float)time);
            ShowMirror(enemy.Spec.type == EnemyType.Reflector, enemy.Reflecting, Math.Max(0, enemy.PhaseEnds - time), viewRotation);
            // A tree legion's node shows its root's stun too: the whole tree stands.
            Sync(position, enemy.Stunned(time) || enemy.Node != null && enemy.Node.Root.Stunned(time), enemy.Speed(time) < enemy.Spec.speed, false);
        }
        // Idle this frame though its enemy would walk (after SyncEnemy): the boss through its entrance, while the battle holds
        // (2026-12-03). Only a model with an idle to go to (Walking): any other keeps playing as it was.
        public void StandStill() { if (walkParams == 1) walkRate = 0; }
        public bool ShowsHealth { get; private set; } = true;
        double bornAt = -1; bool landed; float popScale = 1, sinceCast = float.PositiveInfinity;
        Vector3 shape = Vector3.one; // a pile layer's squash on landing and its taper
        int part = -1;
        // Which model a segment shows: a queue's head (front), tail (last) or body; a pile's walking base or a layer colour. Each starts its walk at its own phase, so a centipede ripples and a pile sways.
        int ShowPart(EnemyState enemy)
        {
            int at = enemy.Chain.Segments.IndexOf(enemy);
            if (parts.Length < 2 || at < 0) return Math.Max(0, at);
            int want = enemy.Chain.Stack ? (at == 0 ? 0 : 1 + (at - 1) % (parts.Length - 1)) // the colours alternate up the pile
                : at == 0 ? 0 : at == enemy.Chain.Segments.Count - 1 ? 2 : 1;
            if (want == part) return at;
            part = want;
            for (int i = 0; i < parts.Length; i++) parts[i].SetActive(i == want);
            body = parts[want].GetComponentInChildren<Renderer>(); shownTint = new Color(-1, -1, -1, -1);
            animator = parts[want].GetComponent<Animator>();
            if (animator) animator.Play(0, 0, enemy.Id * .37f % 1);
            // A pile's layers sit a little askew, alternately, so their edges show.
            if (enemy.Chain.Stack && at > 0) parts[want].transform.localRotation = Quaternion.Euler(0, 180 + (at % 2 == 0 ? 4 : -4), 0);
            return at;
        }
        // A queue segment's car: the one it joined as (the head car first), kept for its life; its face on while it is the
        // queue's front, so a dequeue takes the front car away and lights the next one's face (as QueueEnemyVisual.RemoveFront).
        void ShowCar(EnemyState enemy, int at)
        {
            if (car < 0)
            {
                car = at % train.modules.Length;
                for (int i = 0; i < train.modules.Length; i++) train.modules[i].SetActive(i == car);
                follower.modules = new[] { train.modules[car].transform };
                body = train.modules[car].GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "Body") ?? train.modules[car].GetComponentInChildren<Renderer>();
                shownTint = new Color(-1, -1, -1, -1);
                wasFront = at == 0;
            }
            bool front = enemy.Chain.Front == enemy;
            if (front && !wasFront) headSlide = 1;
            wasFront = front;
            for (int i = 0; i < train.faces.Length; i++) if (train.faces[i].activeSelf != (front && i == car)) train.faces[i].SetActive(front && i == car);
        }
        // The face one segment gap ahead (where the fallen front car was) eased back onto this car in a low hop.
        void SlideHead()
        {
            var face = train.faces[car].transform;
            face.localPosition = faceRest[car];
            if (headSlide <= 0) return;
            float k = headSlide * headSlide * (3 - 2 * headSlide);
            // A low hop on the way, so it reads over the cars from the battle camera's height.
            face.position += train.modules[car].transform.forward * DefenseSimulation.SegmentGap * k + Vector3.up * .45f * Mathf.Sin(Mathf.PI * k);
        }
        public bool FollowsRoute => follower;
        // The road in the world and how far along it the segment is: its car is placed on it round corners (after the animator).
        public void FollowRoute(Vector3[] path, float distance)
        {
            if (route != path) { route = path; follower.SetPath(path, false); }
            routeAt = distance;
        }
        static readonly System.Collections.Generic.Dictionary<string, GameObject> effects = new System.Collections.Generic.Dictionary<string, GameObject>();
        internal static GameObject Effect(string name)
        {
            if (!effects.TryGetValue(name, out var effect)) effects[name] = effect = Resources.Load<GameObject>("Effects/Monsters/" + name);
            return effect;
        }
        // A one-off effect where this actor is, left in the world (it outlives the actor) and gone after 2 s: switched off
        // then, it waits for the next burst of its kind (a stack per prefab, as DefenseHitVisuals' effects).
        static readonly System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.Stack<DefenseBurst>> spareBursts = new System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.Stack<DefenseBurst>>();
        void Burst(string name, Vector3 at, Quaternion facing = default) => Burst(Effect(name), at, facing, transform.parent, pace);
        internal static DefenseBurst Burst(GameObject prefab, Vector3 at, Quaternion facing, Transform parent, float pace)
        {
            if (!prefab) return null;
            if (!spareBursts.TryGetValue(prefab, out var spare)) spareBursts[prefab] = spare = new System.Collections.Generic.Stack<DefenseBurst>();
            DefenseBurst effect = null;
            while (spare.Count > 0 && !effect) effect = spare.Pop();   // one destroyed with its scene is skipped
            if (facing == default) facing = Quaternion.identity;
            if (effect) { effect.transform.SetParent(parent, false); effect.transform.SetPositionAndRotation(at, facing); }
            else { effect = Instantiate(prefab, at, facing, parent).AddComponent<DefenseBurst>(); effect.Home = spare; }
            effect.gameObject.SetActive(true);
            foreach (var p in effect.GetComponentsInChildren<ParticleSystem>()) { var main = p.main; main.simulationSpeed = Mathf.Max(pace, .01f); }
            var system = effect.GetComponent<ParticleSystem>(); if (system) system.Play(true);
            return effect;
        }
        // Taunted (the tank's block(), its enemy stunned): an anger mark (Kenney's Emote_Anger) pops up over its head and
        // shakes, and it turns to face the tank holding it. tank: the robot that stunned it, null when not taunted.
        Transform tauntMark; static Material tauntMaterial;
        double tauntSince = -1;
        const float TauntMarkSize = .8f, TauntTurn = 540;
        public void ShowTaunt(Vector3? tank, double time, Quaternion viewRotation, bool turn)
        {
            if (tank == null) { tauntSince = -1; if (tauntMark) tauntMark.gameObject.SetActive(false); return; }
            if (!tauntMark)
            {
                if (!tauntMaterial) tauntMaterial = new Material(Resources.Load<Shader>("Effects/WorldIconOnTop")) { name = "Taunt mark", mainTexture = Resources.Load<Texture2D>("Effects/Robots/TauntMark"), renderQueue = 3002 };
                tauntMark = new GameObject("Taunt mark").transform; tauntMark.gameObject.layer = gameObject.layer; tauntMark.SetParent(transform, false);
                IconQuad(tauntMark, "Taunt mark", tauntMaterial, TauntMarkSize, Vector3.zero);
            }
            if (tauntSince < 0) tauntSince = time;
            float t = (float)(time - tauntSince);
            // Pops up big and settles (.25 s), then a small angry shake.
            float pop = t < .12f ? 1.3f * t / .12f : t < .25f ? Mathf.Lerp(1.3f, 1, (t - .12f) / .13f) : 1;
            tauntMark.gameObject.SetActive(true);
            tauntMark.SetPositionAndRotation(HealthAnchor + viewRotation * Vector3.up * (.45f + .08f * Mathf.Min(1, t / .12f)),
                viewRotation * Quaternion.Euler(0, 0, 8 * Mathf.Sin(t * 26)));
            WorldShape.KeepWorldScale(tauntMark); tauntMark.localScale *= Mathf.Max(.01f, pop);
            if (!turn) return;
            var toward = tank.Value - transform.position; toward.y = 0;
            if (toward.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(toward), TauntTurn * Time.deltaTime * pace);
        }
        // A killed enemy's fall (DefenseBattle keeps its view this long after its enemy is gone, apart from the enemy views):
        // knocked back towards the camera with a hop, out of the crowd at a tank, it tips over sideways across the picture (a
        // fall away from the camera hides behind the enemy in front) and sinks away. Visual only. True while it is still falling.
        public const float FallSeconds = .5f;
        float fallen = -1; Quaternion fallFrom; Vector3 fallAt, fallScale, fallAxis;
        public bool Falls => parts.Length < 2 && !train; // not a centipede's or a pile's segment (their own pop, SegmentDeath)
        public bool Falling(float delta, Quaternion viewRotation)
        {
            if (fallen < 0)
            {
                fallen = 0; fallFrom = transform.rotation; fallAt = transform.position; fallScale = transform.localScale;
                fallAxis = Vector3.ProjectOnPlane(viewRotation * Vector3.forward, Vector3.up).normalized;
                healthBar?.Hide(); if (tauntMark) tauntMark.gameObject.SetActive(false); if (animator) animator.speed = 0;
                if (bubble) bubble.SetActive(false); if (marker) marker.SetActive(false); if (mirror) mirror.SetActive(false);
            }
            fallen += delta;
            float k = Mathf.Clamp01(fallen / FallSeconds), tip = 1 - (1 - k) * (1 - k) * (1 - k);
            transform.rotation = Quaternion.AngleAxis(90 * tip, fallAxis) * fallFrom;
            transform.position = fallAt + Vector3.up * (.45f * Mathf.Sin(Mathf.PI * Mathf.Min(1, k * 1.7f))) - fallAxis * (.8f * tip);
            transform.localScale = fallScale * (k < .6f ? 1 : 1 - (k - .6f) / .4f * .9f);
            return k < 1;
        }
        void EndFall() { if (fallen < 0) return; transform.localScale = fallScale; transform.rotation = fallFrom; fallen = -1; }
        // The segment's end: a pop where it was (its view goes with it).
        public void Die() { if (!string.IsNullOrEmpty(deathEffect)) Burst(deathEffect, body.bounds.center); }
        GameObject bubble, marker;
        TMPro.TextMeshPro segmentCount;
        // The Reflector (3-3): while reflecting, the 육각 거북봇 (ReflectorTurtleModel) curls up under its spiked shield (its
        // controller's Reflecting: Curl, Curled, then Uncurl back to the walk; the Shield bone grows the shield with the curl);
        // a look without that shield (the 4-10 boss) shows the mirror shimmer round its model (SupportMonsterArt's ReflectShimmer).
        // The seconds to its next flip over its bar.
        GameObject mirror; TMPro.TextMeshPro phaseTimer;
        SkinnedMeshRenderer shield; // off in the prefab, so the next-wave card's photo leaves it out
        static readonly int ReflectingId = Animator.StringToHash("Reflecting");
        void ShowMirror(bool reflector, bool reflecting, double left, Quaternion viewRotation)
        {
            if (!reflector) return;
            if (!phaseTimer) phaseTimer = OverheadLabel("Reflect timer");
            if (shield) { shield.enabled = true; animator.SetBool(ReflectingId, reflecting); }
            else if (reflecting && !mirror && Effect("ReflectShimmer"))
            {
                mirror = Instantiate(Effect("ReflectShimmer"), transform);
                var bounds = body.bounds;
                mirror.transform.position = bounds.center;
                mirror.transform.localScale = Vector3.one * (2.3f * Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) / Mathf.Max(.01f, transform.lossyScale.x));
            }
            if (mirror) mirror.SetActive(reflecting);
            phaseTimer.text = (reflecting ? "반사 " : "") + left.ToString("0.0") + "s";
            phaseTimer.color = reflecting ? new Color(.8f, .97f, 1) : new Color(.7f, .75f, .85f);
            phaseTimer.transform.SetPositionAndRotation(healthRoot.position + Vector3.up * .45f, viewRotation);
            // Kept at one world size: a boss is made shrunk and grows in (DefenseBossAura), which blew the label up to fill the screen.
            phaseTimer.transform.localScale = Vector3.one / Mathf.Max(.01f, transform.lossyScale.x);
        }
        TMPro.TextMeshPro OverheadLabel(string name)
        {
            var label = new GameObject(name, typeof(TMPro.TextMeshPro)).GetComponent<TMPro.TextMeshPro>();
            label.gameObject.layer = gameObject.layer; label.transform.SetParent(transform, false);
            label.transform.localScale = Vector3.one / Mathf.Max(.01f, transform.lossyScale.x);
            if (UITheme.Display && UITheme.Label) { label.font = UITheme.Display; label.fontSharedMaterial = UITheme.Label; }
            label.fontSize = 5; label.alignment = TMPro.TextAlignmentOptions.Center; label.color = new Color(1, .93f, .45f);
            label.rectTransform.sizeDelta = new Vector2(4, 1.5f);
            return label;
        }
        void ShowBubble(bool shown)
        {
            if (!shown)
            {
                // Broken (break_shield, or used up by damage): it shatters.
                if (bubble && bubble.activeSelf) { bubble.SetActive(false); Burst("ShieldShatter", bubble.transform.position); }
                return;
            }
            if (!bubble)
            {
                bubble = Instantiate(Effect("ShieldBubble"), transform);
                // Round the model as it stands (its renderer's bounds), a little larger than it.
                var bounds = body.bounds;
                bubble.transform.position = bounds.center;
                bubble.transform.localScale = Vector3.one * (2.3f * Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) / Mathf.Max(.01f, transform.lossyScale.x));
            }
            bubble.SetActive(true);
        }
        // The one segment that takes damage: a yellow arrow bobbing over it, a glowing ring at its feet, the segment count over
        // the arrow, and the segment a little bigger.
        void ShowOpenEnd(bool shown, int count, Quaternion viewRotation, float time)
        {
            if (!shown) { if (marker) { marker.SetActive(false); segmentCount.enabled = false; } return; }
            if (!marker)
            {
                marker = Instantiate(Effect("OpenEndMarker"), transform);
                marker.transform.Find("Arrow").localScale = Vector3.one * 1.5f;
                RestyleArrow(marker.transform.Find("Arrow"));
                marker.transform.localScale = Vector3.one / Mathf.Max(.01f, transform.lossyScale.x);
                segmentCount = OverheadLabel("Segment count");
            }
            marker.SetActive(true); segmentCount.enabled = true;
            var arrow = marker.transform.Find("Arrow");
            arrow.position = healthRoot.position + Vector3.up * (.35f + .12f * Mathf.Abs(Mathf.Sin(time * 4)));
            arrow.rotation = viewRotation * Quaternion.Euler(0, 22 * Mathf.Sin(time * 2.4f), 0); // faces the camera, swinging
            marker.transform.Find("Ring").localScale = Vector3.one * (2.2f + .25f * Mathf.Sin(time * 8));
            segmentCount.text = count.ToString();
            segmentCount.transform.SetPositionAndRotation(arrow.position + Vector3.up * .85f, viewRotation);
        }
        // The healer stands out among the grey spider-bots (2026-11-25): it is a little bigger, a mint plus with an ink rim
        // bobs over its health bar facing the camera, and a mint ring breathes at its feet.
        Transform beacon, beaconRing;
        static Material beaconRim, beaconFace, beaconFloor;
        void ShowBeacon(float time, Quaternion viewRotation)
        {
            if (!beacon)
            {
                var plus = DefenseBattleFx.Find("FxPlus"); var shell = DefenseBattleFx.Find("FxMarkerRing");
                if (!plus || !shell) return;
                transform.localScale *= 1.18f;
                float unit = 1 / Mathf.Max(.01f, transform.lossyScale.x);
                beacon = new GameObject("Healer beacon").transform; beacon.SetParent(transform, false); beacon.localScale = Vector3.one * unit;
                if (!beaconRim) { beaconRim = Tint(shell, plus.mainTexture, new Color(.15f, .17f, .26f, .95f)); beaconFace = Tint(shell, plus.mainTexture, new Color(.35f, 1, .72f, 1)); beaconFloor = Tint(shell, shell.mainTexture, new Color(.3f, 1, .65f, .8f)); }
                BeaconQuad(beacon, beaconRim, 1.35f, 0);
                BeaconQuad(beacon, beaconFace, 1.05f, -.02f);
                beaconRing = BeaconQuad(transform, beaconFloor, 2.4f * unit, 0);
            }
            beacon.SetPositionAndRotation(healthRoot.position + Vector3.up * (.55f + .07f * Mathf.Sin(time * 3.2f)), viewRotation);
            beaconRing.SetPositionAndRotation(transform.position + Vector3.up * .05f, Quaternion.Euler(90, time * 40, 0));
            beaconRing.localScale = Vector3.one * (2.4f / Mathf.Max(.01f, transform.lossyScale.x)) * (1 + .08f * Mathf.Sin(time * 4));
        }
        static Material Tint(Material shell, Texture texture, Color color)
        {
            var m = new Material(shell); if (texture) m.mainTexture = texture; m.SetColor("_BaseColor", color);
            return m;
        }
        static Transform BeaconQuad(Transform parent, Material material, float size, float z)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false); go.transform.localScale = Vector3.one * size; go.transform.localPosition = new Vector3(0, 0, z);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
        // The hittable segment's arrow (2026-11-25): a flat gold arrow with an ink rim, like a sticker, turned to the camera
        // and swinging a little, in place of the pyramid (whose box it fills). Read at a glance from the battle's height.
        static Mesh arrowFace, arrowRim; static Material arrowInk;
        void RestyleArrow(Transform arrow)
        {
            var filter = arrow ? arrow.GetComponent<MeshFilter>() : null; var shown = arrow ? arrow.GetComponent<MeshRenderer>() : null;
            if (!filter || !filter.sharedMesh || !shown || !shown.sharedMaterial) return;
            var fit = filter.sharedMesh.bounds;
            if (!arrowFace)
            {
                // Pointing down, in a unit box: x -.5..5, y 0 (the tip) to 1.
                arrowFace = FlatShape(fit, 0, new Vector2(0, 0), new Vector2(.5f, .48f), new Vector2(.19f, .48f), new Vector2(.19f, 1), new Vector2(-.19f, 1), new Vector2(-.19f, .48f), new Vector2(-.5f, .48f));
                arrowRim = FlatShape(fit, .04f, new Vector2(0, -.16f), new Vector2(.69f, .56f), new Vector2(.29f, .56f), new Vector2(.29f, 1.09f), new Vector2(-.29f, 1.09f), new Vector2(-.29f, .56f), new Vector2(-.69f, .56f));
            }
            if (!arrowInk) { arrowInk = new Material(shown.sharedMaterial) { name = "Arrow rim" }; arrowInk.SetColor("_BaseColor", UITheme.Ink); }
            filter.sharedMesh = arrowFace;
            var rim = new GameObject("Rim", typeof(MeshFilter), typeof(MeshRenderer));
            rim.transform.SetParent(arrow, false);
            rim.GetComponent<MeshFilter>().sharedMesh = arrowRim;
            var rr = rim.GetComponent<MeshRenderer>(); rr.sharedMaterial = arrowInk; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        // A flat arrow outline (a triangle head under a shaft: tip, head right, shaft right bottom/top, shaft left top/bottom,
        // head left) at depth z, in the box fit, both sides drawn.
        internal static Mesh FlatShape(Bounds fit, float z, params Vector2[] p)
        {
            var size = fit.size;
            var vertices = new Vector3[p.Length];
            for (int i = 0; i < p.Length; i++) vertices[i] = fit.center + new Vector3(p[i].x * size.x, (p[i].y - .5f) * size.y, z * size.y);
            // Head (0,1,6) and shaft (2,3,4,5), each wound both ways.
            int[] one = { 0, 6, 1, 2, 5, 3, 3, 5, 4 };
            var triangles = new int[one.Length * 2];
            for (int i = 0; i < one.Length; i += 3)
            {
                triangles[i] = one[i]; triangles[i + 1] = one[i + 1]; triangles[i + 2] = one[i + 2];
                triangles[one.Length + i] = one[i]; triangles[one.Length + i + 1] = one[i + 2]; triangles[one.Length + i + 2] = one[i + 1];
            }
            var mesh = new Mesh { name = "Flat arrow" };
            mesh.vertices = vertices; mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
        void LateUpdate()
        {
            // After the walk clip has posed the bones: the cast pulse swells its part, a new segment pops in, the open end stands bigger.
            if (pulsePart && sinceCast < .5f) pulsePart.localScale *= 1 + .7f * Mathf.Sin(Mathf.PI * sinceCast / .5f);
            if (parts.Length > 0 && part >= 0) parts[part].transform.localScale = Vector3.Scale(partScales[part], shape) * popScale * (marker && marker.activeSelf ? 1.12f : 1);
            if (train && car >= 0) { train.transform.localScale = trainScale * popScale; if (route != null) follower.ApplyDistance(routeAt); SlideHead(); }
            if (model && (downPose > 0 || slumped)) Droop();
            if (selected) TwinkleSelected();
        }
        Vector3[] partScales;
        // Animation speed follows the battle clock: 0 while paused, 2-3 at 2x/3x.
        public float Pace => pace;
        public void SetPace(float pace)
        {
            if (pace == this.pace) return;
            this.pace = pace;
            foreach (var flame in thrusters) { var main = flame.main; main.simulationSpeed = pace; }
        }
        // ponytail: placeholder hit-back flash on a robot a reflector sent its hit back to (red-white for a moment).
        float flash;
        public void Flash() => flash = .35f;
        // The hit-back line from a reflector to the robot its mirror sent the hit to (the actor's own beam) and its flash of
        // rays, the streaks pointing at the robot (ReflectFlash shoots along +Z).
        public void HitBack(Vector3 target)
        {
            beam.useWorldSpace = true; beam.positionCount = 2;
            beam.SetPosition(0, head.position); beam.SetPosition(1, target + Vector3.up * .45f);
            beam.enabled = true; beamTime = .2f;
            var toward = target - transform.position; toward.y = 0;
            Burst("ReflectFlash", body.bounds.center, toward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(toward) : default);
        }
        void Sync(Vector3 position, bool stunned, bool slowed, bool dimmed)
        {
            transform.position = position;
            Color tint = flash > 0 ? Color.Lerp(new Color(1, .25f, .2f), Color.white, flash * 2) :
                stunned ? StunTint : slowed ? new Color(.2f,.8f,1) : dimmed ? Color.Lerp(baseColor, new Color(.45f, .45f, .5f), .6f) : baseColor;
            // Knocked down: grey and darker, the texture's colours drained with it.
            float drain = Slump;
            if (drain > 0) tint = Color.Lerp(tint, new Color(tint.grayscale, tint.grayscale, tint.grayscale, tint.a) * DrainDark, drain);
            // Set only when it changes (13차 134): this ran for every actor every frame.
            if (tint == shownTint) return;
            shownTint = tint; colors.SetColor(BaseColorId, tint);
            if (body.sharedMaterial.HasProperty(SaturationId)) colors.SetFloat(SaturationId, Mathf.Lerp(materialSaturation, 0, drain));
            body.SetPropertyBlock(colors);
        }
        // The robot whose menu is up shows its outline twinkling, pale gold to warm white, nothing else (2026-12-04, the user on
        // a screenshot of the steady yellow outline: "외각선 부분만 반짝이게 해줘 너무 노래보여"). Earlier on 12-04 it was a steady
        // yellow (1, .84, .12) outline 4 px wide (the user on the selected robot glowing white-yellow all over: "너무 반짝여
        // 테두리만 노랗게 해서 알려줘"); since 12-03 it had beaten gold to HDR white with the body's edge light ("로봇 선택했을 때
        // 로봇 지금 선택된거 확실하게 알아볼수있도록 로봇 근처 테두리 반짝 거리게 해"). DeckController turns it on and off with
        // the menu. Only the ink outline (Character Surface's outline pass, 1.8 px) changes: pale gold, a glint to warm white
        // every 1.2 s (a glint first, the moment it is clicked) and 3 px wide, 3.6 px at a glint. Every channel at most 1,
        // under the battle's bloom threshold (1.2) as the robot's own white is. On unscaled time, so it twinkles the same
        // while paused, at 2x-5x and behind the Esc menu. Written by LateUpdate only while selected, through the tint's
        // property block, so no material is copied; Sync's tint and drain sit in the same block. The edge light (_RimStrength)
        // keeps the material's own value.
        bool selected; float selectedAt;
        const float SelectedPeriod = 1.2f, SelectedWidth = 3, SelectedSwell = .6f;
        static readonly Color SelectedGold = new Color(1, .93f, .65f), SelectedGlint = new Color(1, .99f, .92f);
        static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth"), OutlineColorId = Shader.PropertyToID("_OutlineColor");
        public void ShowSelected(bool on)
        {
            if (on == selected) return;
            selected = on; selectedAt = Time.unscaledTime;
            if (on) { TwinkleSelected(); return; }
            // Off at once: the block holds what Sync gives every other robot again (the tint and the knocked-down drain).
            colors.Clear();
            if (shownTint.r >= 0) colors.SetColor(BaseColorId, shownTint);
            if (body.sharedMaterial.HasProperty(SaturationId)) colors.SetFloat(SaturationId, Mathf.Lerp(materialSaturation, 0, Slump));
            body.SetPropertyBlock(colors);
        }
        // A glint: a squared cosine, so the outline rests pale gold and brightens to warm white for about a third of each period.
        void TwinkleSelected()
        {
            float wave = .5f + .5f * Mathf.Cos((Time.unscaledTime - selectedAt) * 2 * Mathf.PI / SelectedPeriod), glint = wave * wave;
            colors.SetFloat(OutlineWidthId, SelectedWidth + SelectedSwell * glint);
            colors.SetColor(OutlineColorId, Color.Lerp(SelectedGold, SelectedGlint, glint));
            body.SetPropertyBlock(colors);
        }
        // Called on every attack (slash, launch, ranged shot); strikeSeconds: a slash's time until its damage lands.
        public void AimAt(Vector3 target, float strikeSeconds = 0)
        {
            strikeSpeed = strikeSeconds > 0 ? StrikeAt * attackClip / strikeSeconds : 0;
            if (animator) animator.SetTrigger(AttackTrigger);
            Face(target);
        }
        // Turns the head (and the model under it) toward a point, level; robots face the camera when placed.
        public void Face(Vector3 target)
        {
            Vector3 direction = target - head.position; direction.y = 0;
            if (direction.sqrMagnitude > .001f) head.rotation = Quaternion.LookRotation(direction);
        }
        // slash() cuts all the way round: the robot plays its attack and turns one full circle, ending where it started
        // (facing the nearest enemy), the turn's middle when the strike lands.
        float spinTime, spinSeconds;
        Quaternion spinFrom;
        public void Spin(Vector3 target, float strikeSeconds)
        {
            AimAt(target, strikeSeconds);
            spinFrom = head.rotation; spinSeconds = Mathf.Max(.2f, strikeSeconds * 2); spinTime = 0;
        }
        public Vector3 Muzzle => muzzle ? muzzle.position : head.position;
        public bool HasMuzzle => muzzle;
        float AttackSpeed => strikeSpeed > 0 ? strikeSpeed : attackInterval > 0 ? Mathf.Max(1, attackClip / (attackInterval * .9f)) : 1;
        public void FireAt(Vector3 target)
        {
            AimAt(target);
            beam.useWorldSpace = true; beam.positionCount = 2;
            beam.SetPosition(0, Muzzle); beam.SetPosition(1, target + Vector3.up * .45f);
            beam.enabled = true; beamTime = .12f;
        }
        public void TickVisual(float delta)
        {
            if (animator && walkParams < 0 && animator.isInitialized) walkParams = animator.parameters.Any(p => p.nameHash == WalkingId) ? 1 : 0;
            if (animator && walkParams == 1)
            {
                // Idle while blocked or stunned, the walk at the enemy's speed; the battle clock (still while paused) runs both.
                animator.SetBool(WalkingId, walkRate > 0);
                if (walkRate > 0) animator.SetFloat(WalkSpeedId, walkRate);
                animator.speed = pace;
            }
            else if (animator)
            {
                bool attacking = animator.GetCurrentAnimatorStateInfo(0).shortNameHash == AttackState || animator.GetNextAnimatorStateInfo(0).shortNameHash == AttackState;
                animator.speed = pace * (attacking ? AttackSpeed : walkRate);
            }
            if (spinSeconds > 0)
            {
                spinTime += delta; // delta is already the battle clock's (scaled by battle speed)
                float k = Mathf.Clamp01(spinTime / spinSeconds);
                head.rotation = spinFrom * Quaternion.Euler(0, 360 * Mathf.SmoothStep(0, 1, k), 0);
                if (k >= 1) spinSeconds = 0;
            }
            if (hover)
            {
                hoverTime += delta;
                var at = hover.localPosition; at.y = hoverY + HoverHeight * Mathf.Sin(hoverTime * HoverHz * 2 * Mathf.PI); hover.localPosition = at;
            }
            beamTime -= delta; flash -= delta; headSlide = Mathf.Max(0, headSlide - delta / HeadSlideSeconds);
            downPose = down ? Mathf.Min(1, downPose + delta / DownSeconds) : Mathf.Max(0, downPose - delta / UpSeconds);
            if (beamTime <= 0) beam.enabled = false;
        }
        // A wave ending mid-spin would leave the model turned: the clock stops with the wave, so put it back at its facing.
        public void ClearVisuals()
        {
            beamTime = 0; beam.enabled = false;
            if (spinSeconds > 0) { head.rotation = spinFrom; spinSeconds = 0; }
            downPose = 0; // the wave is over: up at once
        }
        // Ready to stand for another actor (the code preview reuses its views): no beam, spin or strike under way, facing
        // ahead, the animator back at its first state.
        public void Recycle()
        {
            ShowSelected(false); EndFall(); ShowTaunt(null, 0, default, false);
            ClearVisuals(); spinSeconds = 0; strikeSpeed = 0;
            head.localRotation = Quaternion.identity;
            if (knockLabel) { knockLabel.enabled = false; knocked = false; }
            down = false; downPose = 0; if (model && slumped) Droop();
            if (repair) { repair.gameObject.SetActive(false); repairTimer.enabled = false; }
            tankState = 0; if (lens) lens.enabled = false;
            healthBar?.Hide(); guardBar?.Hide(); statusTag?.Show(null, default, default); // a new robot's bars start without a trail
            if (animator) { animator.Rebind(); animator.Update(0); }
            // An enemy's view (the battle's pool): the next one is unborn, without the last one's shield, marker, mirror or tint.
            bornAt = -1; landed = false; popScale = 1; shape = Vector3.one; sinceCast = float.PositiveInfinity; flash = 0; walkRate = 1;
            part = -1; ShowsHealth = true; car = -1; route = null; headSlide = 0; wasFront = false;
            shownTint = new Color(-1, -1, -1, -1);
            if (train) { train.ResetQueue(); train.transform.localScale = trainScale; for (int i = 0; i < faceRest.Length; i++) train.faces[i].transform.localPosition = faceRest[i]; }
            if (bubble) bubble.SetActive(false);
            if (marker) { marker.SetActive(false); segmentCount.enabled = false; }
            if (mirror) mirror.SetActive(false);
        }
    }
    // On a burst effect (DefenseActorView.Burst): 2 s after it is switched on it switches off and waits in its prefab's stack.
    sealed class DefenseBurst : MonoBehaviour
    {
        internal System.Collections.Generic.Stack<DefenseBurst> Home;
        void OnEnable() => Invoke(nameof(Park), 2);
        void OnDisable() => CancelInvoke();
        internal void Park() { if (!gameObject.activeSelf) return; gameObject.SetActive(false); Home.Push(this); }
    }
}

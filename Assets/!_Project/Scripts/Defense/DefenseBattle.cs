using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Point = System.Numerics.Vector2;

namespace CodingGame.Defense
{
    public sealed partial class DefenseBattle : MonoBehaviour
    {
        [Serializable] public sealed class SpawnEntry
        {
            public EnemyDefinition enemy;
            public int route, count = 5;
            public float delay, interval = 1.5f;
            public float healthOverride, speedOverride;
            public int leakDamageOverride;
            public bool boss;
        }
        [Serializable] public sealed class Wave { public SpawnEntry[] groups = Array.Empty<SpawnEntry>(); }

        [SerializeField] DefenseCampaignDefinition campaign;
        [Header("Authored scene references")]
        [SerializeField] Camera battleCamera;
        [SerializeField, Tooltip("Stage 1 전용 일자 맵과 그 카메라 자리(Tools/Develop/1스테이지 일자 맵 만들기). 비우면 모든 스테이지가 작업실 맵")]
        CodingGame.Art.MapPainter.ModularMapRoot stageOneMap;
        [SerializeField] CodingGame.Art.MapPainter.ModularMapRoot workshopMap;
        [SerializeField] Transform stageOneView;
        [SerializeField, Tooltip("Stage 4 전용 큐 컨베이어 맵과 그 카메라 자리(Tools/Develop/4스테이지 큐 컨베이어 맵 만들기). 비우면 Stage 4도 작업실 맵")]
        CodingGame.Art.MapPainter.ModularMapRoot stageFourMap;
        [SerializeField] Transform stageFourView;
        Pose workshopView; bool workshopViewKnown;
        [SerializeField] EventSystem eventSystem;
        [SerializeField] DefenseCodeEditor codeEditor;
        [SerializeField] Collider[] blockedAreas = Array.Empty<Collider>();
        [SerializeField] Transform actorsRoot;
        [SerializeField] DefenseRoute[] routes = Array.Empty<DefenseRoute>();
        [Tooltip("Moved onto the painted map's base cell when the routes come from a map.")]
        [SerializeField] Transform core;
        DefenseCoreGlitch coreGlitch;
        float particlePace = 1;
        static readonly Color RangeColor = new Color(.35f, .9f, 1); // attack ranges: a MOBA-like cyan rim; the tutorial highlight pulses blue and fills (DefenseRangeRing)
        Bounds[] floorParts, firstSpotPart;
        [SerializeField] RobotDefinition[] robots = Array.Empty<RobotDefinition>();
        [SerializeField] EnemyDefinition[] enemies = Array.Empty<EnemyDefinition>();
        [SerializeField] DefenseRangeRing rangeRing;
        [SerializeField] DefenseRangeRing effectRing;
        // The robot being placed or moved, as a hologram at its spot (DefensePlacementHologram); no pad under it (the user, 2026-12-01).
        readonly DefensePlacementHologram hologram = new DefensePlacementHologram();
        [SerializeField] Transform blockDropPrefab;
        [SerializeField] Transform projectilePrefab;
        [SerializeField] DefenseHitVisuals hitEffects = new DefenseHitVisuals();
        [SerializeField] GameObject developerRoot;
        [SerializeField, Tooltip("상단 바의 'F1 개발자' 안내(PR #19 상단 바 이후 숨김).")] GameObject developerHint;
        [SerializeField] TutorialDirector tutorial;
        [SerializeField] DefensePlayerHUD playerHUD;
        [SerializeField] DefenseSelectionCamera selectionCamera;
        [SerializeField] DefenseInventoryUI inventoryUI;
        [SerializeField] DefenseAttackPreview attackPreview;
        [SerializeField, Min(1)] int stage = 1;
        public int Stage => stage;
        // The prototype is built up to Stage 4 (4-10, 자료구조): winning it ends the play-through with a notice.
        public const int PrototypeLastStage = 4;
        public bool PrototypeEnded => Simulation != null && Simulation.Phase == BattlePhase.Victory && stage >= PrototypeLastStage;
        public bool FromStageMap => StageMap.StageProgress.SelectedStage > 0;
        // The stage map has three islands: Stage 4 has none yet, so a Stage 3 won from the map goes on to it here.
        // ponytail: when the map gets a fourth island, set MapStages to 4 and Stage 4 starts from the map like the others.
        public const int MapStages = 3;
        public bool ReturnsToMap => PrototypeEnded || FromStageMap && !(Simulation != null && Simulation.CanAdvanceStage && stage >= MapStages);
        public RobotDefinition RobotDefinition(int index) => robots[index];
        public IReadOnlyList<RobotDefinition> RobotDefinitions => robots;
        [Header("Authored HUD")]
        [SerializeField] TMP_Text header;
        [SerializeField] TMP_Text selectionText;
        [SerializeField] TMP_Text message;
        [SerializeField] TMP_Text stateText;
        [SerializeField] TMP_Text resultText;
        [SerializeField] GameObject resultPanel;
        [SerializeField] Button startButton, pauseButton, speedButton, resetButton, removeButton;
        [SerializeField] TMP_Text pauseLabel, speedLabel;
        [SerializeField] Button[] robotButtons = Array.Empty<Button>();
        [SerializeField] TMP_Text[] developerRobotLabels = Array.Empty<TMP_Text>();

        readonly Dictionary<int, DefenseActorView> robotViews = new Dictionary<int, DefenseActorView>();
        DefenseSounds sounds;
        DefenseBattleFx fx; // the battle's show: bursts, shakes, the desk's glows, the look (2026-11-25)
        public void PlaySound(string kind) => sounds.Play(kind);
        readonly Dictionary<int, DefenseActorView> enemyViews = new Dictionary<int, DefenseActorView>();
        readonly List<Transform> dropViews = new List<Transform>();
        // An enemy's view was made at its spawn and destroyed at its end, wave after wave: now one whose enemy is gone waits
        // switched off for the next enemy of its prefab (a stack per prefab, as the code preview's views), and a block drop
        // for the next drop. Not a boss's view (its aura) or a tree legion's (DefenseTreeView's mud and branches): one a stage.
        readonly Dictionary<DefenseActorView, Stack<DefenseActorView>> spareEnemies = new Dictionary<DefenseActorView, Stack<DefenseActorView>>();
        readonly Dictionary<DefenseActorView, DefenseActorView> enemyPrefab = new Dictionary<DefenseActorView, DefenseActorView>();
        readonly Stack<Transform> spareDrops = new Stack<Transform>();
        DefenseActorView TakeEnemyView(DefenseActorView prefab, Vector3 at, bool pooled)
        {
            if (pooled && spareEnemies.TryGetValue(prefab, out var spare) && spare.Count > 0)
            {
                var view = spare.Pop();
                view.transform.SetPositionAndRotation(at, Quaternion.identity);
                view.gameObject.SetActive(true); view.Recycle();
                return view;
            }
            var made = Instantiate(prefab, at, Quaternion.identity, actorsRoot);
            if (pooled) enemyPrefab[made] = prefab;
            return made;
        }
        void ReleaseEnemyView(DefenseActorView view)
        {
            if (!view || !enemyPrefab.TryGetValue(view, out var prefab)) { DefenseViews.Discard(view); return; }
            view.gameObject.SetActive(false);
            if (!spareEnemies.TryGetValue(prefab, out var spare)) spareEnemies[prefab] = spare = new Stack<DefenseActorView>();
            spare.Push(view);
        }
        Transform TakeDrop(Vector3 at)
        {
            if (spareDrops.Count == 0) return Instantiate(blockDropPrefab, at, Quaternion.Euler(0, 45, 0), actorsRoot);
            var drop = spareDrops.Pop(); drop.position = at; drop.gameObject.SetActive(true);
            return drop;
        }
        // Loading (GameFlow.WhileLoading): the stage's pools get their first copies under the loading screen, a few a frame so
        // the screen keeps moving. They stand on the road, in the camera's view, until they have been drawn (their meshes,
        // textures and shader variants load there instead of at the wave's first spawn), then wait switched off.
        const int WarmCopies = 6;
        const float WarmFrameSeconds = .004f;
        System.Collections.IEnumerator WarmPools()
        {
            var road = Simulation.Setup.Routes[0].Points; var at = DefenseViews.World(road[road.Length / 2]);
            float began = UnityEngine.Time.realtimeSinceStartup; int frame = UnityEngine.Time.frameCount;
            // True once this frame's share of time is used up: the caller yields.
            bool Spent()
            {
                if (frame != UnityEngine.Time.frameCount) { frame = UnityEngine.Time.frameCount; began = UnityEngine.Time.realtimeSinceStartup; }
                return UnityEngine.Time.realtimeSinceStartup - began >= WarmFrameSeconds;
            }
            // Each enemy of the stage's waves: as many copies as its biggest wave has, six at most. A tree legion's views are
            // not pooled: one of each, to be drawn.
            var copies = new Dictionary<DefenseActorView, int>(); bool monsters = false;
            foreach (var wave in Simulation.Setup.Waves) foreach (var kind in wave.GroupBy(g => g.DefinitionIndex))
            {
                var definition = enemies[kind.Key]; monsters |= definition.stats.type > EnemyType.Tank;
                int count = definition.stats.type == EnemyType.Tree ? 0 : Mathf.Clamp(kind.Where(g => !g.Boss).Sum(g => g.Count), 1, WarmCopies);
                foreach (var prefab in new[] { definition.prefab, definition.nodePrefab })
                    if (prefab) copies[prefab] = Mathf.Max(count, copies.TryGetValue(prefab, out int had) ? had : 0);
            }
            var warmed = new List<DefenseActorView>();
            foreach (var pair in copies)
                for (int i = 0; i < Mathf.Max(1, pair.Value); i++)
                {
                    warmed.Add(TakeEnemyView(pair.Key, at, pair.Value > 0));
                    if (Spent()) yield return null;
                }
            var drops = new List<Transform>();
            for (int i = 0; i < WarmCopies; i++) drops.Add(TakeDrop(at + Vector3.up * .35f));
            foreach (var effect in hitEffects.Warm(actorsRoot, at + Vector3.up * .45f, WarmCopies, monsters)) if (Spent()) yield return null;
            // The 2-4 / 3-4 monsters' own effects (shield, marker, shatter, segment pop…), each shown for a frame.
            if (monsters) foreach (var effect in Resources.LoadAll<GameObject>("Effects/Monsters"))
            {
                var shown = DefenseActorView.Burst(effect, at + Vector3.up * .45f, default, actorsRoot, 1);
                yield return null;
                if (shown) shown.Park();
            }
            // The bombs last: the battle's next Sync parks them as landed, so they are made in the frame they are drawn in.
            projectileViews.Warm(projectilePrefab, actorsRoot, at + Vector3.up, WarmCopies);
            // Drawn: two frames, and in the Editor until its background shader compiling is done (it draws them blank until
            // then), 15 s at most.
            float until = UnityEngine.Time.realtimeSinceStartup + 15;
            for (int drawn = 0; drawn < 2 || GameFlow.CompilingShaders && UnityEngine.Time.realtimeSinceStartup < until; drawn++) yield return null;
            foreach (var view in warmed) ReleaseEnemyView(view);
            foreach (var drop in drops) if (drop) { drop.gameObject.SetActive(false); spareDrops.Push(drop); }
            hitEffects.EndWarm(); projectileViews.Clear();
        }
        readonly DefenseProjectileVisuals projectileViews = new DefenseProjectileVisuals();
        bool bossEntranceStarted, bossCameraRestored;
        bool bossMusic; // the boss track plays while a boss is on the map
        readonly HashSet<int> liveIds = new HashSet<int>();
        readonly List<int> goneIds = new List<int>();
        [SerializeField, HideInInspector] DefenseBossWarning bossWarning; // baked in the scene (Tools/Optimize/128 Bake Battle UI)
        DefenseBossWarning BossWarning => bossWarning ? bossWarning : bossWarning = new GameObject("BossWarning").AddComponent<DefenseBossWarning>();
        float bossEntranceUntil, bossCameraRestoreAt;
        public bool DeveloperMode { get; private set; }
        // The developer panel (F1) and the balance window (F2) are for the team only: developer rights (GameFlow.Developer).
        public static bool DeveloperTools => GameFlow.Developer;
        // The guided lessons: on in normal play, off with developer rights; the F1 panel's 튜토리얼 button picks for the game's run.
        public static bool? TutorialChoice;
        public static bool TutorialDefault => TutorialChoice ?? !GameFlow.Developer;
        public bool HelpOpen { get; internal set; }
        public bool HasDialogueBlockingWindow => HelpOpen || (inventoryUI && inventoryUI.IsOpen) || (codeEditor && codeEditor.HintOpen) || (playerHUD && playerHUD.MenuOpen);
        int palette = -1, selected, moving; // moving: the placed robot being moved (MoveSelected), 0 for none
        bool draggingRobot;
        public DefenseSimulation Simulation { get; private set; }
        public int SelectedId => selected;
        public bool IsPlacing => palette >= 0;
        public int PlacingDefinition => palette;
        public float BattleSpeed { get; private set; } = 1;
        public bool SpeedUnlocked => Simulation != null && (!Simulation.Setup.PlayerFlow || !Simulation.Options.tutorial ||
            Stage != 1 || Simulation.WaveIndex > 0);
        public string StatusMessage { get; private set; }
        public TutorialDirector Tutorial => tutorial;
        public DefenseCodeEditor CodeEditor => codeEditor;
        int tutorialUnits;
        public bool TutorialBlocksInput => tutorial && tutorial.BlocksGameplayInput;
        public bool TutorialBlocksPreview => tutorial && tutorial.BlocksPreview;
        public bool CanShowRobotActions => Simulation != null && Simulation.CanPrepare && !DeveloperMode && !HelpOpen && !codeEditor.IsOpen && !inventoryUI.IsOpen && moving == 0 &&
            (TutorialAllows("Battle.Develop") || TutorialAllows("Battle.Upgrade") || TutorialAllows("Battle.Recall") || TutorialAllows("Battle.Move") ||
             tutorial && (tutorial.Focused("Battle.Upgrade") || tutorial.Focused("Battle.Recall")));
        bool Placing => palette >= 0 || moving != 0;
        // The battle's pace: the player's speed under the tutorial's hold, or the tutorial's own rush in its place.
        // The effects' hit-stop (a boss's fall) dips it for a moment.
        float Pace => (tutorial && tutorial.Rushing ? tutorial.BattlePace : BattleSpeed * (tutorial ? tutorial.BattlePace : 1f)) * (fx ? fx.TimeScale : 1);
        // The views' pace: still while paused, the battle's pace in a wave, normal outside one and through the boss's entrance
        // (the battle stands still for it, so 2x/3x does not hurry its effects or the boss's idle either).
        public float ViewPace => Simulation == null ? 1 : Simulation.Phase == BattlePhase.Paused ? 0 : BossEntering ? 1 : Simulation.Phase == BattlePhase.Running ? Pace : 1;
        // The boss's entrance is under way: the battle holds for it (on GameClock, still behind the Esc menu).
        public bool BossEntering => bossEntranceStarted && GameClock.Now < bossEntranceUntil;
        public string DefinitionName(int index) => robots[index].displayName;
        public RobotRole DefinitionRole(int index) => robots[index].stats.role;
        // A robot button's tutorial key names its role's int (Battle.Robot.1 is the melee robot's), not its place in robots: the
        // lessons name robots by role, and the places moved when the utility robot (role 0) left.
        string RobotKey(int index) => TutorialKeys.RobotButton((int)DefinitionRole(index));
        public string RoleName(RobotRole role) => robots.FirstOrDefault(r => r.stats.role == role)?.displayName ?? role.ToString();
        public EnemyDefinition EnemyAt(int index) => enemies[index];
        public void BeginCodeView(RobotState robot)
        {
            inventoryUI.Close(); playerHUD.SetVisible(false); developerRoot.SetActive(false);
            if (!TutorialBlocksPreview) attackPreview.Open(robot);
            else attackPreview.Close();
        }
        public void EndCodeView()
        {
            selectionCamera.Restore(); playerHUD.SetVisible(!DeveloperMode); developerRoot.SetActive(DeveloperMode);
            attackPreview.Close();
        }
        public void RestartCodePreview(float hold = 0) => attackPreview.Restart(hold);
        public string RobotName(int id)
        { var bot = Simulation.FindRobot(id); return bot == null ? "로봇 없음" : robots[bot.DefinitionIndex].displayName; }

        void Start()
        {
            if (!campaign) throw new InvalidOperationException("DefenseBattle에 캠페인 asset을 연결하세요.");
            campaign.ValidateContent(); robots = campaign.robots; enemies = campaign.enemies;
            ValidateReferences();
            // Body texts are saved in Pretendard Bold (Tools/Optimize/126); no font pass at load.
            sounds = gameObject.AddComponent<DefenseSounds>();
            fx = gameObject.AddComponent<DefenseBattleFx>(); fx.Setup(this, battleCamera);
            gameObject.AddComponent<DefenseSeeBehind>().Setup(this, hologram); // robots over the desk props, the props faded round them
            selectionCamera.Gate = CameraInput;
            developerRoot.SetActive(false);
            developerHint.SetActive(false); // PR #19's header puts the coin stat in this corner; F1 still works in developer mode
            startButton.onClick.AddListener(RequestStartBattle);
            pauseButton.onClick.AddListener(TogglePause);
            speedButton.onClick.AddListener(ToggleSpeed);
            resetButton.onClick.AddListener(Restart);
            removeButton.onClick.AddListener(RemoveSelected);
            for (int i = 0; i < robotButtons.Length; i++) { int index = i; robotButtons[i].onClick.AddListener(() => DeveloperGrantRobot(index)); }
            if (FromStageMap) stage = StageMap.StageProgress.SelectedStage;
            devWindow = DefenseDevWindow.Instance; // on GameFlow's root, in every scene
            if (devWindow) devWindow.Battle = this;
            if (core) core.TryGetComponent(out coreGlitch);
            Restart();
            GameFlow.WhileLoading(WarmPools());
        }
        void ValidateReferences()
        {
            if (!hitEffects.IsConfigured) throw new InvalidOperationException("피격 이펙트 프리팹을 Inspector에 연결하세요.");
            if (!selectionCamera || !inventoryUI || !attackPreview) throw new InvalidOperationException("선택 카메라·인벤토리·미리보기 참조를 연결하세요.");
            if (!projectilePrefab || !blockDropPrefab || !developerRoot || !developerHint || !playerHUD || !battleCamera || !eventSystem || !codeEditor || !actorsRoot || !rangeRing || !effectRing ||
                !header || !selectionText || !message || !stateText || !resultText || !resultPanel || !startButton || !pauseButton ||
                !speedButton || !resetButton || !removeButton || !pauseLabel || !speedLabel)
                throw new InvalidOperationException("DefenseBattle의 필수 Inspector 참조가 누락되었습니다.");
            if (robots.Length == 0 || robotButtons.Length != robots.Length || developerRobotLabels.Length != robots.Length || developerRobotLabels.Any(t => !t) || robots.Any(r => !r || !r.prefab) ||
                robotButtons.Any(b => !b) || blockedAreas.Any(area => !area) || enemies.Length == 0 || enemies.Any(e => !e || !e.prefab) || routes.Length == 0 || routes.Any(r => !r))
                throw new InvalidOperationException("로봇·적·경로·버튼 목록의 Inspector 참조를 확인하세요.");
            foreach (var r in robots) r.stats.Validate();
        }
        BattleSetup MakeSetup(DefenseCampaignDefinition content, int selectedStage)
        {
            content.ValidateContent();
            if (selectedStage < 1 || selectedStage > content.stages.Length) throw new ArgumentException("스테이지 범위 오류");
            UseStageMap(selectedStage);
            var map=routes[0].Map;
            var bounds=MapArea(map);
            var tiles=MapTiles(map).ToArray();
            if(map&&map.hasBase&&core)core.position=map.CellPosition(map.baseCell);
            selectionCamera.SetArea(bounds); // the pan keeps the view over the map, the orbit turns round its centre
#if UNITY_EDITOR
            var options = EditorOptions;
#else
            var options = new DefenseTestOptions { tutorial = TutorialDefault };
#endif
            // A cleared stage played again from the map: its battles without the lessons' guided steps, in every session made
            // for it (a restart and a wave retry alike; a retry with the lesson on would relaunch it and its steps could wipe code).
            if (FromStageMap && StageMap.StageProgress.GetState(selectedStage) == StageMap.StageState.Cleared)
            { options = options.Copy(); options.tutorial = false; }
            // The props' footprints where they stand: the map's build animation, begun when the map was switched on, holds them
            // sunk and shrunk until its turn comes.
            var build = map ? map.GetComponent<CodingGame.Art.MapPainter.MapBuildSequence>() : null;
            if (build) build.SamplePreview(1);
            var props = MapProps(map).ToArray();
            if (build) build.SamplePreview(0);
            return new BattleSetup {
                PlayerFlow=true, Stage=selectedStage, BaseHealth=content.baseHealth, RobotLimit=content.robotLimit, TestOptions=options,
                RulesConfig=JsonUtility.FromJson<DefenseBalanceRules>(JsonUtility.ToJson(content.rules)),
                Progression=content.progression.Copy(),
                ActionProfiles=content.robots.Select(r=>r.stats.Copy()).ToArray(),
                Min=new Point(bounds.min.x,bounds.min.z), Max=new Point(bounds.max.x,bounds.max.z),
                Routes=routes.Select(r=>r.Read()).ToArray(),
                Obstacles=blockedAreas.Select(a=>a.bounds).Concat(props).Select(b=>new PlacementObstacle {Min=new Point(b.min.x,b.min.z),Max=new Point(b.max.x,b.max.z)}).ToArray(),
                Floor=tiles,
                Waves=ReadWaves(content,selectedStage),
                CampaignWaves=Enumerable.Range(1,content.stages.Length).Select(s=>ReadWaves(content,s)).ToArray()
            };
        }
        // Stage 1 plays on a short road, Stage 4 on its queue conveyor map and Stages 2·3 on the workshop (play feedback: the workshop was too big for the
        // first lessons). Only one map is active, so routes, tiles and props (DefenseRoute.Map) come from it; the camera and the
        // core's glitch follow.
        // The core model of the map in use (the core bar stands over it) and the camera that shows it.
        public Transform CoreModel { get; private set; }
        // The spawn gate's and the core's renderers: the road focus stops at their edge instead of lighting them.
        Renderer[][] routeEnds = System.Array.Empty<Renderer[]>();
        Renderer[] coreRenderers;
        // How far the lit road runs on into the core's model, to its entrance (the user: '코어는 입구 정도까지').
        const float CoreReach = 1.2f;
        // A road part cut back along its length to the model's edge where they overlap on the ground, less reach (world units).
        static Bounds OffModel(Bounds part, Renderer[] model, float reach = 0)
        {
            Bounds? hull = null;
            foreach (var r in model) if (r && r.enabled && r.gameObject.activeInHierarchy) { if (hull is Bounds h) { h.Encapsulate(r.bounds); hull = h; } else hull = r.bounds; }
            if (!(hull is Bounds m) || m.max.x <= part.min.x || m.min.x >= part.max.x || m.max.z <= part.min.z || m.min.z >= part.max.z) return part;
            Vector3 min = part.min, max = part.max;
            if (part.size.x >= part.size.z) { if (m.center.x < part.center.x) min.x = Mathf.Min(max.x, m.max.x - reach); else max.x = Mathf.Max(min.x, m.min.x + reach); }
            else { if (m.center.z < part.center.z) min.z = Mathf.Min(max.z, m.max.z - reach); else max.z = Mathf.Max(min.z, m.min.z + reach); }
            part.SetMinMax(min, max);
            return part;
        }
        public Camera BattleCamera => battleCamera;
        void UseStageMap(int selectedStage)
        {
            if (!stageOneMap || !workshopMap || !stageOneView) return;
            if (!workshopViewKnown) { workshopView = new Pose(battleCamera.transform.position, battleCamera.transform.rotation); workshopViewKnown = true; }
            var map = MapFor(selectedStage);
            foreach (var each in new[] { stageOneMap, workshopMap, stageFourMap }) if (each) each.gameObject.SetActive(each == map);
            var spot = map == stageOneMap ? stageOneView : map == stageFourMap ? stageFourView : null;
            var view = spot ? new Pose(spot.position, spot.rotation) : workshopView;
            selectionCamera.SetHome(view.position, view.rotation);
            floorParts = null;
            CoreModel = map.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CodeBase");
            var gate = map.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ErrorGate");
            routeEnds = new[] { gate, CoreModel }.Where(t => t).Select(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
            coreRenderers = CoreModel ? routeEnds[routeEnds.Length - 1] : null;
            if (coreGlitch) coreGlitch.SetModel(CoreModel);
            StartCoroutine(CombineTiles(map));
        }
        // The map's own DeploymentArea, a trigger box placed over its floor and road tiles as the model is (the user: 'collider랑
        // 맵모델링을 똑같이 배치'; Tools/Develop/Fit Map Deployment Areas places it); without a map, 30 x 30 round the origin.
        static Bounds MapArea(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            var box = map ? map.GetComponentsInChildren<BoxCollider>(true).FirstOrDefault(c => c.name == "DeploymentArea") : null;
            if (!box) return new Bounds(Vector3.zero, new Vector3(30, .1f, 30));
            var t = box.transform; // off the transform: a box just switched on with its map may not have its physics bounds yet
            return new Bounds(t.TransformPoint(box.center), Vector3.Scale(box.size, t.lossyScale));
        }
        // Stage 1 on its ㄷ road, Stage 4 on the queue conveyor map (when built), the rest on the workshop.
        CodingGame.Art.MapPainter.ModularMapRoot MapFor(int selectedStage) =>
            selectedStage == 1 ? stageOneMap : selectedStage == 4 && stageFourMap && stageFourView ? stageFourMap : workshopMap;
        // 163: the floor and road tiles (about 250 renderers) drawn as a few combined meshes once they stop moving. Not marked
        // static in the scene, since the map's build animation raises and scales each tile when the map first shows.
        System.Collections.IEnumerator CombineTiles(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            yield return null; // the build animation starts in the map's Start
            var build = map.GetComponent<CodingGame.Art.MapPainter.MapBuildSequence>();
            while (build && build.IsAnimating) yield return null;
            foreach (var group in new[] { map.floorGroup, map.roadGroup })
                if (group && !group.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.isPartOfStaticBatch)) StaticBatchingUtility.Combine(group.gameObject);
            // Stage 4's conveyor pieces and crates (about 50 props) likewise; the gate and the core keep moving.
            if (map == stageFourMap)
            {
                var parts = map.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.isPartOfStaticBatch && (r.transform.parent.name.StartsWith("Belt") || r.transform.parent.name.StartsWith("Crate_")))
                    .Select(r => r.gameObject).ToArray();
                if (parts.Length > 0) StaticBatchingUtility.Combine(parts, map.gameObject);
            }
        }
        // The ground of the map, one square per floor or road cell (cells are centred on CellPosition).
        static IEnumerable<PlacementObstacle> MapTiles(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            if (!map) yield break;
            foreach (var cell in map.floorCells.Concat(map.roadCells))
            {
                Vector3 a = map.transform.TransformPoint(new Vector3((cell.x - .5f) * map.cellSize, 0, (cell.z - .5f) * map.cellSize));
                Vector3 b = map.transform.TransformPoint(new Vector3((cell.x + .5f) * map.cellSize, 0, (cell.z + .5f) * map.cellSize));
                yield return new PlacementObstacle { Min = new Point(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z)), Max = new Point(Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)) };
            }
        }
        // Props the map carries besides its floor, road and backdrop (Stage01 Workshop's pots, books, base…): no robot on them
        // (planner). One footprint per prop, the box around its renderers.
        static IEnumerable<Bounds> MapProps(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            if (!map) yield break;
            foreach (Transform group in map.transform)
            {
                if (group == map.floorGroup || group == map.roadGroup || group.GetComponent<CodingGame.Art.MapPainter.BlueprintBackdrop>()) continue;
                foreach (Transform prop in group)
                {
                    var parts = prop.GetComponentsInChildren<Renderer>();
                    if (parts.Length == 0) continue;
                    var box = parts[0].bounds;
                    foreach (var part in parts) box.Encapsulate(part.bounds);
                    yield return box;
                }
            }
        }
        // The same props' renderers one by one, for the boss's shot to keep clear of (DefenseSelectionCamera.FocusBoss): the
        // gate a boss comes out of is pillars, a panel and a screen round it, where one box round them all would hold the boss.
        static List<Bounds> ShotParts(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            var parts = new List<Bounds>();
            if (!map) return parts;
            foreach (Transform group in map.transform)
            {
                if (group == map.floorGroup || group == map.roadGroup || group.GetComponent<CodingGame.Art.MapPainter.BlueprintBackdrop>()) continue;
                foreach (var part in group.GetComponentsInChildren<Renderer>())
                    if ((part is MeshRenderer || part is SkinnedMeshRenderer) && part.enabled) parts.Add(part.bounds);
            }
            return parts;
        }
        // The map's floor and road cells as squares on the ground (x-z, as MapTiles), for the boss's shot to fill the screen
        // with the map rather than the grid round it (2026-12-03).
        static List<UnityEngine.Rect> ShotFloor(CodingGame.Art.MapPainter.ModularMapRoot map)
        {
            var cells = new List<UnityEngine.Rect>();
            if (!map) return cells;
            foreach (var cell in map.floorCells.Concat(map.roadCells))
            {
                Vector3 a = map.transform.TransformPoint(new Vector3((cell.x - .5f) * map.cellSize, 0, (cell.z - .5f) * map.cellSize));
                Vector3 b = map.transform.TransformPoint(new Vector3((cell.x + .5f) * map.cellSize, 0, (cell.z + .5f) * map.cellSize));
                cells.Add(UnityEngine.Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
            }
            return cells;
        }
        public void Restart()
        {
            if (!TutorialAllows("Battle.Restart") && !(Simulation != null && Simulation.Phase == BattlePhase.Defeat && TutorialAllows("Battle.ContinueCampaign"))) return;
            var setup = MakeSetup(campaign, stage);
            setup.PreviousStageRewards = FromStageMap;
            ResetSession(setup);
        }
        // A lost wave starts over as it began (robots, code, levels, coins, core health), so a defeat costs one wave, not the
        // stage. The new session replays the wave's tutorial sequence, so only one that just talks before the battle allows
        // it (1-2, 1-4, 1-5); 1-1 and 1-3 would ask for placing and coding again.
        bool CheckpointRetryable => Simulation != null && Simulation.Checkpoint != null && !LessonRedoes(Simulation.Checkpoint.Wave);
        bool LessonRedoes(int wave) => tutorial && Simulation.Options.tutorial && tutorial.Sequences.Any(s => s && s.enabled && s.stage == stage && s.wave == wave + 1 && !s.OnlyTalksBeforeBattle);
        public bool CanRetryWave => Simulation != null && Simulation.Phase == BattlePhase.Defeat && CheckpointRetryable;
        // The same retry taken while the wave runs or is paused, from two places (2026-12-02): the HUD's 웨이브 재시작 (bottom
        // right, WaveController) and the pause menu's 이 웨이브 다시하기 ('일시정지에서 이 웨이브 다시하기', DefensePlayerHUD hands
        // it to EscMenuController.CanRetryWave). Both start it over from where it began, the same lessons only, and only while
        // the lesson under way lets the battle go on (TutorialAllows, as a lost wave's retry asks).
        public bool CanRestartWave => Simulation != null && (Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused) && CheckpointRetryable && TutorialAllows("Battle.ContinueCampaign");
        public void RetryWave()
        {
            if (!(CanRetryWave || CanRestartWave) || !TutorialAllows("Battle.ContinueCampaign")) return;
            var checkpoint = Simulation.Checkpoint;
            var setup = MakeSetup(campaign, stage);
            setup.InitialWave = checkpoint.Wave; setup.PreviousStageRewards = true;
            ResetSession(setup);
            try
            {
                Simulation.Restore(checkpoint); sessionRun.retry = true; sessionRun.restore = PlayLog.Save(checkpoint);
                if (waveEdits.Keys.Any(k => k.stage == stage && k.wave == checkpoint.Wave)) Simulation.SetWaveGroups(stage, checkpoint.Wave, Simulation.Setup.Waves[checkpoint.Wave]);
            }
            catch (Exception error) when (error is ArgumentException || error is FormatException)
            {
                Trace("retry-failed " + error.Message);
                Restart(); Tell("웨이브를 되돌리지 못해 스테이지를 처음부터 시작합니다."); return;
            }
            foreach (var bot in Simulation.Robots) SpawnRobotView(bot);
            Tell($"WAVE {checkpoint.Wave + 1} 다시 도전 · 배치와 코드를 고친 뒤 전투를 시작하세요.");
            SyncViews(0); RefreshHUD();
        }
        void ResetSession(BattleSetup setup)
        {
            setup.Validate();
            inventoryUI.Close();
            codeEditor.Close(false);
            tutorial?.UnregisterRuntimeTarget(TutorialKeys.SelectedRobot, null);
            foreach (var view in robotViews.Values) DefenseViews.Discard(view);
            foreach (var view in enemyViews.Values) ReleaseEnemyView(view);
            robotViews.Clear(); enemyViews.Clear();
            ClearDrops();
            projectileViews.Clear();
            hitEffects.Clear();
            Simulation = new DefenseSimulation(setup);
            sessionRun = new PlayRun { stage = setup.Stage, wave = setup.InitialWave, previous = setup.PreviousStageRewards, options = setup.TestOptions.Copy() };
            bossEntranceStarted = bossCameraRestored = false;
            bossEntranceUntil = bossCameraRestoreAt = 0;
            selectionCamera.Restore();
            selected = 0; BattleSpeed = 1; HidePlacement();
            rangeRing.Hide(); effectRing.Hide(); resultPanel.SetActive(false);
            StatusMessage = message.text = ""; // no standing hint
            RefreshHUD();
        }

        // F2 balance window (developer rights): a stage-wave's enemy groups (count, delay, interval, health, speed, core damage,
        // as the campaign asset has them before the stage's scaling) changed by hand, for the battle under way and every battle
        // until the game quits; null gives the authored ones back.
        public sealed class GroupEdit { public int count, leak; public float delay, interval, health, speed; }
        static readonly Dictionary<(int stage, int wave, int group), GroupEdit> waveEdits = new Dictionary<(int, int, int), GroupEdit>();
        DefenseDevWindow devWindow;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBalance() { waveEdits.Clear(); TutorialChoice = null; }
        public IReadOnlyList<EnemyDefinition> EnemyDefinitions => enemies;
        public static bool WaveGroupEdited(int stage, int wave, int group) => waveEdits.ContainsKey((stage, wave, group));
        // A stage's waves as authored, with the edits made in F2.
        internal static SpawnGroup[][] ReadWaves(DefenseCampaignDefinition content, int stage) => content.ReadWaves(stage).Select((groups, wave) =>
        {
            for (int i = 0; i < groups.Length; i++)
                if (waveEdits.TryGetValue((stage, wave, i), out var e))
                {
                    var g = groups[i]; g.Count = e.count; g.Delay = e.delay; g.Interval = e.interval;
                    g.Enemy.health = e.health; g.Enemy.speed = e.speed; g.Enemy.leakDamage = e.leak;
                }
            return groups;
        }).ToArray();
        // Kept for every later battle of that stage-wave; outside a battle (the F2 window on the stage map) this is all of it.
        public static void StoreWaveGroup(int stage, int wave, int group, GroupEdit edit)
        {
            if (edit != null && (edit.count < 1 || !(edit.delay >= 0) || !(edit.interval > 0) || !(edit.health > 0) || !(edit.speed > 0) || edit.leak < 1))
                throw new ArgumentException("수 1 이상, 출현 0 이상, 간격·체력·속도 0보다 크게, 코어 피해 1 이상");
            if (edit == null) waveEdits.Remove((stage, wave, group)); else waveEdits[(stage, wave, group)] = edit;
        }
        // True when the battle takes it now (DefenseSimulation.SetWaveGroups).
        public bool SetWaveGroup(int stage, int wave, int group, GroupEdit edit)
        {
            StoreWaveGroup(stage, wave, group, edit);
            bool now = Simulation.SetWaveGroups(stage, wave, ReadWaves(campaign, stage)[wave]);
            SyncViews(0); RefreshHUD();
            Trace(edit == null ? $"balance {stage}-{wave + 1} group {group + 1} authored" :
                $"balance {stage}-{wave + 1} group {group + 1}: x{edit.count} at {edit.delay}s every {edit.interval}s hp {edit.health} speed {edit.speed} leak {edit.leak}" + (now ? "" : " (from the wave's next start)"));
            return now;
        }

        // F1 panel (developer rights): "1-3.C05" opens that line as the ideal play recorded for the cache had it
        // ("1-3" at its start): that play's session set up again and its inputs replayed to the line (PlayLog), enemies in
        // mid-battle too. Without a recording of the line the wave starts over and the lesson opens there. A cache made
        // before the data or code changed is replayed all the same and says it is out of date (ReplayTo). folder: read the
        // stage's file from there instead of Resources (checks). Returns a notice, or null; the notice shows on the HUD too.
        public string DeveloperJump(string id, string folder = null)
        {
            if (!DeveloperTools || !tutorial) return "개발자 권한이 없습니다.";
            var parts = (id ?? "").Trim().Split('.');
            var sequence = tutorial.Sequences.FirstOrDefault(s => s && s.sequenceId == parts[0]);
            if (!sequence) return "없는 시퀀스: " + parts[0];
            int step = parts.Length > 1 ? Array.FindIndex(sequence.steps, s => s.stepId == parts[1]) : 0;
            if (step < 0) return "없는 대사 ID: " + id;
            SetDeveloperMode(false);
            stage = sequence.stage;
            var cache = PlayCache(stage, folder);
            var mark = cache?.steps.FirstOrDefault(m => m.id == sequence.sequenceId + "." + sequence.steps[step].stepId);
            if (mark != null) return Notice(ReplayTo(cache, mark, sequence, step));
            var setup = MakeSetup(campaign, stage);
            setup.InitialWave = sequence.wave - 1; setup.PreviousStageRewards = true;
#if UNITY_EDITOR
            setup.TestOptions = EditorOptions; // a jump to a lesson's line shows it, on a cleared stage too
#endif
            ResetSession(setup);
            tutorial.JumpWhenBegun(sequence.sequenceId, step);
            return Notice((cache == null ? "캐시 없음" : "캐시에 없는 대사") + " · " + Remake);
        }
        // F1 panel's S-W Go ("2-4"): that stage-wave's preparation from scratch, nothing replayed (the user: '캐싱불러오기 기능도
        // 안쓰고 그냥 맨땅으로 이동', '해당 s-w의 대기로'): the stock the waves before it give (BattleSetup.PreviousStageRewards),
        // no robot placed, the battle not started, the lessons left on or off as they are ('onoff를 이 기능이 건드리면 안돼').
        public string DeveloperGoToWave(string id)
        {
            if (!DeveloperTools || Simulation == null) return "개발자 권한이 없습니다.";
            if (!WaveId(id, out int s, out int w)) return "없는 스테이지-웨이브: " + id;
            var options = (Simulation.Options ?? new DefenseTestOptions()).Copy();
            SetDeveloperMode(false);
            stage = s;
            var setup = MakeSetup(campaign, s); setup.InitialWave = w - 1; setup.PreviousStageRewards = true; setup.TestOptions = options;
            ResetSession(setup);
            return Notice(s + "-" + w + " 대기로 이동");
        }
        bool WaveId(string id, out int s, out int w)
        {
            var parts = (id ?? "").Trim().Split('-'); s = w = 0;
            return parts.Length == 2 && int.TryParse(parts[0], out s) && int.TryParse(parts[1], out w) &&
                s >= 1 && s <= Math.Min(campaign.stages.Length, PrototypeLastStage) && w >= 1 && w <= campaign.stages[s - 1].waves.Length;
        }
        // DevTest's jumps (editor checks): "2-4" starts that stage-wave in its preparation as the recorded play began it
        // (the ideal play's cache), robots and code included; a wave whose lesson begins in its preparation opens at the
        // lesson's first line. Without a recording, the wave starts with the stock the waves before it give
        // (BattleSetup.PreviousStageRewards). Returns a notice, or null.
        public string DeveloperJumpWave(string id, string folder = null)
        {
            if (!DeveloperTools || !tutorial) return "개발자 권한이 없습니다.";
            if (!WaveId(id, out int s, out int w)) return "없는 스테이지-웨이브: " + id;
            var lesson = tutorial.Sequences.FirstOrDefault(q => q && q.enabled && q.stage == s && q.wave == w && q.entryPhase == TutorialEntryPhase.Preparation && q.steps.Length > 0);
            if (lesson) return DeveloperJump(lesson.sequenceId, folder);
            SetDeveloperMode(false);
            stage = s;
            var cache = PlayCache(s, folder);
            var mark = cache?.steps.FirstOrDefault(m => m.id == s + "-" + w);
            if (mark != null) return Notice(ReplayTo(cache, mark, null, 0));
            var setup = MakeSetup(campaign, s); setup.InitialWave = w - 1; setup.PreviousStageRewards = true;
#if UNITY_EDITOR
            setup.TestOptions = EditorOptions; // as a jump to a lesson's line (DeveloperJump)
#endif
            ResetSession(setup);
            return Notice((cache == null ? "캐시 없음" : "캐시에 없는 웨이브") + " · " + Remake);
        }
        // F1 panel's 캐싱 불러오기: this stage-wave set up as the play cache has it, robots placed and their code typed, just
        // before its 전투 시작 (the user: '로봇 배치랑 코드입력까지 되어있는 상태'; PlayCache_<stage>.json, the ideal play
        // the lesson runner recorded: the session's setup and inputs, replayed), the lessons kept as they are now, on or off. A
        // wave not in the cache is only said so: the cache is made from the ideal play alone, never from this session. A cache
        // made before the data or code changed loads all the same and says it is out of date. folder: the cache files' folder
        // instead of Resources (checks).
        public string DeveloperLoadCache(string folder = null)
        {
            if (!DeveloperTools || Simulation == null || !tutorial) return "개발자 권한이 없습니다.";
            int at = Simulation.Setup.Stage; string id = at + "-" + (Simulation.WaveIndex + 1);
            bool lessons = Simulation.Options.tutorial;
            var cache = PlayCache(at, folder);
            var mark = cache?.steps.FirstOrDefault(m => m.id == id);
            if (mark == null) return Notice((cache == null ? "캐시 없음" : "캐시에 없는 웨이브: " + id) + " · " + Remake);
            SetDeveloperMode(false);
            string diverged = ReplayTo(cache, SetUp(cache, mark), null, 0);
            Simulation.Options.tutorial = lessons; // the recorded play's own setting gives way to the panel's 튜토리얼
            return Notice(id + " 캐시 불러옴" + (diverged == null ? "" : " · " + diverged));
        }
        // The wave-start mark carried on to the input before the recorded run's next "start" (전투 시작), so the robots and code
        // the play set up in the preparation are in; a run cut before it (a wave saved from a session) stays at its mark. The
        // wave's own lessons count as begun, so they do not start over the robots already placed.
        PlayStep SetUp(PlayCacheFile cache, PlayStep start)
        {
            var ready = JsonUtility.FromJson<PlayStep>(JsonUtility.ToJson(start));
            ready.launched = (start.launched ?? new string[0]).Concat(tutorial.Sequences.Where(q => q && q.stage == start.stage && q.wave == start.wave).Select(q => q.sequenceId)).Distinct().ToArray();
            var replay = start.replay;
            var inputs = replay != null && replay.run >= 0 && replay.run < cache.runs.Length ? cache.runs[replay.run].inputs ?? new PlayInput[0] : new PlayInput[0];
            int battle = replay != null && replay.input < inputs.Length ? Array.FindIndex(inputs, replay.input, i => i.kind == "start") : -1;
            if (battle < 0) return ready;
            ready.replay.input = battle; ready.replay.tick = inputs[battle].tick; ready.replay.digest = null; ready.ui = null; // no snapshot was taken there
            return ready;
        }
        // The F1 panel closes with the jump (SetDeveloperMode(false)), its notice line with it: the HUD's status line keeps it.
        string Notice(string text) { if (text != null) Tell(text); return text; }
        public static string PlayCachePath(int stage) => "Dev/PlayCache_" + stage;
        static PlayCacheFile PlayCache(int stage, string folder)
        {
            string path = folder + "/PlayCache_" + stage + ".json";
            string json = folder != null ? (System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : null)
                : Resources.Load<TextAsset>(PlayCachePath(stage)) is TextAsset text ? text.text : null;
            var cache = json == null ? null : JsonUtility.FromJson<PlayCacheFile>(json);
            return cache?.steps == null || cache.runs == null ? null : cache;
        }
        const string Remake = "이상적인 플레이로 캐시를 다시 제작하세요";
        // What a stage's recorded play depended on, written into the cache: the campaign (its robots and enemies too) and the
        // stage's lessons, without the asset references, whose ids change from session to session. A cache whose fingerprint
        // differs is out of date (ReplayTo, CacheStale); a change in code shows in the replay's digest instead.
        public string StageFingerprint(int stage)
        {
            var assets = new UnityEngine.Object[] { campaign }.Concat(campaign.robots).Concat(campaign.enemies).Concat(tutorial.Sequences.Where(s => s && s.stage == stage));
            ulong hash = 14695981039346656037; // FNV-1a
            foreach (var asset in assets)
                foreach (char c in System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(asset), "\"instanceID\":-?\\d+", "")) { hash ^= c; hash *= 1099511628211; }
            return hash.ToString("x16");
        }
        // The first thing that makes a stage's cache out of date, or null when it is fresh: no file, another fingerprint, or a
        // mark whose headless replay (each run played once, its marks taken in order along it) ends off the recorded digest.
        public string CacheStale(int stage, string folder = null)
        {
            var cache = PlayCache(stage, folder);
            if (cache == null) return "캐시 없음";
            if (cache.fingerprint != StageFingerprint(stage)) return "지문이 다름: 캠페인·로봇·적·수업 데이터가 기록 뒤에 바뀜";
            foreach (var marks in cache.steps.GroupBy(m => m.replay.run))
            {
                if (marks.Key < 0 || marks.Key >= cache.runs.Length) return marks.First().id + ": 재생 기록 없음";
                var run = cache.runs[marks.Key];
                var setup = MakeSetup(campaign, run.stage); setup.InitialWave = run.wave; setup.PreviousStageRewards = run.previous;
                setup.TestOptions = run.options ?? new DefenseTestOptions();
                var sim = new DefenseSimulation(setup);
                if (run.retry) sim.Restore(PlayLog.Load(run.restore, sim.Setup));
                var inputs = run.inputs ?? Array.Empty<PlayInput>();
                int from = 0;
                foreach (var mark in marks.OrderBy(m => m.replay.input).ThenBy(m => m.replay.tick))
                {
                    string diverged = PlayLog.Replay(sim, inputs, mark.replay.input, mark.replay.tick, from);
                    from = mark.replay.input;
                    if (diverged == null && !string.IsNullOrEmpty(mark.replay.digest) && PlayLog.Digest(sim) != mark.replay.digest) diverged = "상태가 기록과 다릅니다";
                    if (diverged != null) return $"{mark.id}: {diverged}";
                }
            }
            return null;
        }
        // The step's session set up again as it began, its inputs replayed headless to the step, then the views, the robot,
        // editor and inventory the step had on screen, and the lesson at the step as the play left it (sequence null: a wave's
        // start, where the wave's lesson begins by itself).
        string ReplayTo(PlayCacheFile cache, PlayStep mark, TutorialSequence sequence, int step)
        {
            if (mark.replay == null || mark.replay.run < 0 || mark.replay.run >= cache.runs.Length) return "캐시 오래됨(재생 기록 없음): " + Remake;
            var run = cache.runs[mark.replay.run];
            stage = run.stage;
            var setup = MakeSetup(campaign, stage); setup.InitialWave = run.wave; setup.PreviousStageRewards = run.previous;
            setup.TestOptions = run.options ?? new DefenseTestOptions();
#if UNITY_EDITOR
            EditorOptions = setup.TestOptions;
#endif
            ResetSession(setup);
            string diverged = null;
            if (run.retry)
                try { Simulation.Restore(PlayLog.Load(run.restore, Simulation.Setup)); sessionRun.retry = true; sessionRun.restore = run.restore; }
                catch (ArgumentException error) { diverged = error.Message; }
            diverged = diverged ?? PlayLog.Replay(Simulation, run.inputs ?? Array.Empty<PlayInput>(), mark.replay.input, mark.replay.tick);
            if (diverged == null && !string.IsNullOrEmpty(mark.replay.digest) && PlayLog.Digest(Simulation) != mark.replay.digest) diverged = "상태가 기록과 다릅니다";
            if (diverged == null && cache.fingerprint != StageFingerprint(run.stage)) diverged = "캠페인·로봇·적·수업 데이터가 기록 뒤에 바뀜";
            stage = Simulation.Setup.Stage;
            // Only this wave's block drops are still on the ground.
            Simulation.Events.RemoveAll(e => e.Kind != "drop");
            foreach (var bot in Simulation.Robots) SpawnRobotView(bot);
            SyncViews(0);
            var ui = mark.ui ?? new PlayUI();
            if (robotViews.TryGetValue(ui.selected, out var view)) { selected = ui.selected; RegisterSelectedRobot(Simulation.FindRobot(selected), view); }
            if (ui.editing != 0)
            {
                codeEditor.Open(ui.editing);
                if (codeEditor.IsOpen && ui.draft != null) codeEditor.Panel.LoadProgram(ui.draftName, PlayLog.Unflatten(ui.draft));
            }
            if (ui.inventory && !inventoryUI.IsOpen) inventoryUI.Toggle();
            RefreshHUD();
            tutorial.JumpFromCache(sequence, step, mark);
            Trace($"jump {mark.id} replayed {mark.replay.input} inputs to tick {mark.replay.tick}" + (diverged == null ? "" : " · " + diverged));
            return diverged == null ? null : "캐시 오래됨(" + diverged + "): " + Remake;
        }

        // The ideal play's recording (BeginnerLessonChecks.RecordStage*Cache): while Recording is set, every tutorial step this game enters (the first time a session
        // enters it) and every wave's start is saved with the session it belongs to. Static, so it goes on across sessions and
        // scenes until it is stopped.
        public static PlayRecording Recording { get; private set; }
        public static void StartRecording() => Recording = new PlayRecording();
        public static PlayRecording StopRecording() { var recording = Recording; Recording = null; return recording; }
        PlayRun sessionRun; // how this session began; its log is Simulation.Inputs
        public void MarkTutorialStep(string id, IEnumerable<string> signals, IEnumerable<string> completed, IEnumerable<string> launched)
        {
            if (Recording == null || Simulation == null) return;
            MarkWave();
            Mark(id, signals, completed, launched);
        }
        // A wave's start (its preparation, "2-4"), so a wave without a lesson can be opened as the play had it too. The lesson
        // that begins with the wave is left out of it, so that lesson begins again after the jump.
        void MarkWave()
        {
            if (Recording == null || Simulation == null || Simulation.Phase != BattlePhase.Ready) return;
            int wave = Simulation.WaveIndex + 1, at = Simulation.Setup.Stage;
            string id = at + "-" + wave;
            if (Recording.Has(id, sessionRun)) return;
            // No signals: the lesson forgets them as a wave begins.
            var state = tutorial ? tutorial.CacheState() : new[] { new string[0], new string[0] };
            Mark(id, new string[0], state[0], state[1].Where(s => !tutorial.Sequences.Any(q => q && q.sequenceId == s && q.stage == at && q.wave == wave)));
        }
        void Mark(string id, IEnumerable<string> signals, IEnumerable<string> completed, IEnumerable<string> launched)
        {
            if (Recording.Has(id, sessionRun)) return;
            int at = Simulation.Setup.Stage;
            if (!Recording.Fingerprints.ContainsKey(at)) Recording.Fingerprints[at] = StageFingerprint(at);
            var step = PlayLog.Snapshot(Simulation, id);
            bool open = codeEditor.IsOpen;
            step.recordedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            step.ui = new PlayUI { selected = selected, editing = open ? codeEditor.EditingId : 0, inventory = inventoryUI.IsOpen,
                paused = Simulation.Phase == BattlePhase.Paused, reward = Simulation.Phase == BattlePhase.Reward,
                draftName = open ? codeEditor.Panel.FunctionName : null, draft = open ? PlayLog.Flatten(codeEditor.Panel.Program.Read()) : null };
            step.signals = signals.ToArray(); step.completed = completed.ToArray(); step.launched = launched.ToArray();
            sessionRun.live = Simulation.Inputs;
            Recording.Add(step, sessionRun);
        }
        // The 전투 시작 button and Space (the user, 2026-11-19): robots or blocks left over ask first. A tutorial step that
        // guides the click starts directly (lessons leave blocks unused on purpose); free play in a lesson asks too.
        public void RequestStartBattle()
        {
            var problems = TutorialBlocksInput || Simulation.StartError() != null ? null : LeftoverProblems();
            if (problems == null) StartBattle(); else playerHUD.ConfirmStart(problems, StartBattle);
        }
        // Robots the player could place now, in the palette's names; null when nothing is left (blocks are unlimited).
        public List<string> LeftoverProblems()
        {
            var sim = Simulation;
            if (!sim.Setup.PlayerFlow || !sim.Options.inventoryLimit) return null; // sandbox stock is endless
            bool limits = sim.Options.deploymentLimit;
            int room = limits ? sim.Setup.RobotLimit - sim.Robots.Count : int.MaxValue;
            var robotsLeft = new List<string>();
            foreach (var stock in sim.RobotInventory.OrderBy(p => p.Key))
            {
                int n = Math.Min(stock.Value, room);
                if (limits) n = Math.Min(n, sim.Setup.RulesConfig.roleLimits[(int)stock.Key] - sim.Robots.Count(r => r.Spec.role == stock.Key));
                if (n <= 0) continue;
                room -= n; robotsLeft.Add($"{RoleName(stock.Key)} {n}대");
            }
            return robotsLeft.Count > 0 ? new List<string> { "배치하지 않은 로봇: " + string.Join(", ", robotsLeft) } : null;
        }
        public void StartBattle()
        {
            if (!TutorialAllows("Battle.Start")) { if (tutorial) tutorial.NudgeBlocked(); return; }
            string error = Simulation.StartError();
            if (error != null) { Tell(error); return; }
            HidePlacement();
            Trace("wave-start " + string.Join(", ", Simulation.UpcomingWave.Select(g => $"{enemies[g.DefinitionIndex].name} x{g.Count} HP={g.Enemy.health:0.0} speed={g.Enemy.speed:0.00}")));
            Trace(InventoryLine());
            Simulation.Start();
            Tell("전투 중 · 웨이브 종료 후 지정 보상을 수령하세요.");
            RefreshHUD();
            ReportTutorialAction("Battle.Start", "TargetClicked", "BattleStarted");
        }
        public void ClaimRewards()
        {
            if (!TutorialAllows("Battle.ClaimRewards") && !(Simulation.Phase == BattlePhase.Reward && TutorialAllows("Battle.ContinueCampaign"))) return;
            if (Simulation.Phase == BattlePhase.Reward) Trace($"wave-end kills={Simulation.Kills} leaks={Simulation.Leaks} rewards={Simulation.PendingDrops.Count}");
            if (!Simulation.ClaimRewards()) return;
            // The stage is won here, so it counts here: the Esc menu's buttons leave the result screen without ContinueCampaign.
            if (Simulation.Phase == BattlePhase.Victory && FromStageMap)
            {
                BestStarsBefore = StageMap.StageProgress.BestStars(stage);
                StageMap.StageProgress.RecordStars(stage, Simulation.StageStars);
                StageMap.StageProgress.MarkCleared(stage);
            }
            UISound.Play("reward"); UISound.Play("coin", .7f);
            selected = 0; rangeRing.Hide(); ClearCombatVisuals();
            ClearDrops(); Tell(Simulation.Phase == BattlePhase.Victory ? Simulation.CanAdvanceStage ?
                "스테이지 완료 · 다음 스테이지로 진행하세요." : "모든 스테이지를 완료했습니다." :
                "보상을 수령했습니다. 로봇과 코드를 정비하고 다음 전투를 시작하세요."); RefreshHUD();
            Trace(InventoryLine());
            ReportTutorialAction("Battle.ClaimRewards", "TargetClicked", "RewardsClaimed");
            ReportTutorialAction("Battle.ContinueCampaign", "TargetClicked", "RewardsClaimed");
        }
        // The stage's best stars before this clear: the result screen's "새 기록!" compares with it (the new record is written by then).
        public int BestStarsBefore { get; private set; }
        void ClearDrops() { foreach (var drop in dropViews) if (drop) { drop.gameObject.SetActive(false); spareDrops.Push(drop); } dropViews.Clear(); }
        public void ContinueCampaign()
        {
            if (Simulation.Phase == BattlePhase.Reward) { ClaimRewards(); return; }
            if (Simulation.Phase == BattlePhase.Defeat) { if (CanRetryWave) RetryWave(); else Restart(); return; }
            if (!TutorialAllows("Battle.ContinueCampaign")) return;
            if (ReturnsToMap) { GameFlow.LoadScene(GameFlow.StageScene); return; }
            if (Simulation.CanAdvanceStage && stageOneMap && MapFor(stage + 1) != MapFor(stage))
            {
                // The next stage is on another map (1→2, 3→4), so it starts as a new session with the earlier rewards (as from the stage map).
                codeEditor.Close(false); inventoryUI.Close();
                stage++; var next = MakeSetup(campaign, stage); next.PreviousStageRewards = true;
                ResetSession(next);
                ReportTutorialAction("Battle.ContinueCampaign", "TargetClicked", "StageAdvanced");
                return;
            }
            if (Simulation.CanAdvanceStage)
            {
                codeEditor.Close(false); inventoryUI.Close();
                Simulation.AdvanceStage(); stage = Simulation.Setup.Stage;
                bossEntranceStarted = bossCameraRestored = false; // the next stage's boss enters too
                selected = 0; ClearDrops(); ClearCombatVisuals();
                Tell($"STAGE {stage} · {Simulation.Lesson?.topic}"); RefreshHUD();
                ReportTutorialAction("Battle.ContinueCampaign", "TargetClicked", "StageAdvanced");
            }
        }
        public void NotifyCodeApplied(int id, bool empty)
        {
            Tell(RobotName(id) + (empty ? " · 코드 없음" : " · 적용 완료"));
            ReportTutorialAction("Editor.ApplyProgram", "TargetClicked", "ProgramApplied");
        }
        public bool TutorialAllows(string key) => !tutorial || tutorial.CanPerformAction(key);
        // The robot's Play button (play feedback 4): calls its function again once it has ended; a press while it runs does
        // nothing. The tutorial knows the button by the robot's place in id order, like Robot.Unit.
        public void PlayRobot(int id)
        {
            string key = TutorialKeys.Play(TutorialWatcher.RobotIndex(Simulation, id));
            if (!TutorialAllows(key)) { if (tutorial) tutorial.NudgeBlocked(); return; }
            if (!Simulation.Invoke(id)) return;
            UISound.Play("click"); ReportTutorialAction(key, TutorialSignals.TargetClicked);
        }
        public void ReportTutorialAction(string key, params string[] signals) { if (tutorial) foreach (var signal in signals) tutorial.ReportSuccess(key, signal); }
        public void ReportTutorialDrop(RectTransform source, RectTransform destination, string signal) => tutorial?.ReportDrop(source, destination, signal);
        public void ToggleDeveloper()
        {
            if (!TutorialAllows("Battle.ToggleDeveloper")) return;
            SetDeveloperMode(!DeveloperMode);
            ReportTutorialAction("Battle.ToggleDeveloper", "TargetClicked");
        }
        void SetDeveloperMode(bool on)
        {
            inventoryUI.Close(); codeEditor.Close(); CancelPlacement(); DeveloperMode = on;
            developerRoot.SetActive(on); playerHUD.SetVisible(!on);
        }
        // The Esc menu: it opens at any time, the tutorial included. Its pause is not the player's pause button, so the tutorial
        // neither gates nor counts it; the tutorial and the battle's sounds wait while it is open.
        public void ToggleMenu() => playerHUD.ToggleMenu();
        public bool InTutorial => tutorial && tutorial.IsActive;
        public bool CanRestart => TutorialAllows("Battle.Restart");
        // pausedWave: the menu paused a running wave (opening) / resumes it (closing); a wave the player paused stays paused.
        public void MenuOpened(bool open, bool pausedWave)
        {
            if (pausedWave && Simulation != null && Simulation.Phase == (open ? BattlePhase.Running : BattlePhase.Paused)) { Simulation.TogglePause(); RefreshHUD(); }
            if (tutorial) tutorial.SetPaused(open);
            GameClock.Pause(open); // the world, the lesson's clock and the sound stand still
        }
        public void TogglePause()
        {
            if (!TutorialAllows(TutorialKeys.Pause)) return;
            Simulation.TogglePause(); RefreshHUD(); ReportTutorialAction(TutorialKeys.Pause, TutorialSignals.TargetClicked);
        }
        // F1 panel: granted the way a wave's supply grants blocks, so a recorded play replays it; a restart locks them again.
        public string DeveloperUnlockBlocks()
        {
            if (!DeveloperTools || Simulation == null) return "개발자 권한이 없습니다.";
            int count = 0;
            foreach (var kind in DefenseProgression.ItemKinds) if (Simulation.Available(kind) == 0) { Simulation.GrantBlock(kind, 1); count++; }
            RefreshHUD();
            return Notice(count == 0 ? "블록이 모두 해금되어 있습니다." : $"블록 {count}종 해금");
        }
        // F1 panel: a press grants one robot of that kind, up to 50 in stock (as a reward grants it, so a recorded play replays it).
        public const int DeveloperRobotMax = 50;
        public string DeveloperGrantRobot(int index)
        {
            if (!DeveloperTools || Simulation == null || index < 0 || index >= robots.Length) return "개발자 권한이 없습니다.";
            var role = robots[index].stats.role;
            Simulation.RobotInventory.TryGetValue(role, out int have);
            if (have >= DeveloperRobotMax) return Notice($"{robots[index].displayName}: 최대 {DeveloperRobotMax}대");
            Simulation.GrantRobot(role, 1); RefreshHUD();
            return Notice($"{robots[index].displayName} 지급 · 보유 {have + 1}대");
        }
        public void ToggleSpeed()
        {
            if (!SpeedUnlocked || !TutorialAllows(TutorialKeys.Speed)) return;
            if (Simulation.Phase != BattlePhase.Running && Simulation.Phase != BattlePhase.Paused) return;
            // 1x, 2x, 3x; developer mode adds 5x (GameFlow.FastSpeed).
            BattleSpeed = BattleSpeed < 3 ? BattleSpeed + 1 : BattleSpeed == 3 && GameFlow.FastSpeed ? 5 : 1; RefreshHUD();
            ReportTutorialAction(TutorialKeys.Speed, TutorialSignals.TargetClicked);
        }
        public void ChooseRobot(int index)
        {
            if (index < 0 || index >= robots.Length || !TutorialAllows(RobotKey(index)) || !Simulation.CanPrepare) return;
            string error = Simulation.DeploymentError(robots[index].stats.role);
            if (error != null) { palette = -1; RejectPlacement(index, error); return; }
            palette = index; selected = 0; moving = 0;
            Tell(robots[index].displayName + " 배치 · 허용 위치 클릭 / 우클릭 또는 ESC 취소");
            RefreshHUD();
            ReportTutorialAction(RobotKey(index), "TargetClicked");
        }
        public void BeginRobotDrag(int index)
        {
            if (!Simulation.CanPrepare || DeveloperMode) return;
            ChooseRobot(index);
            if (palette == index) { draggingRobot = true; inventoryUI.Close(); }
        }
        public void EndRobotDrag(Vector2 screen)
        {
            if (!draggingRobot) return;
            draggingRobot = false;
            int index = palette;
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = screen }, hits);
            if (index >= 0 && hits.Count == 0 && PointerPosition(screen, out var point) && PlaceRobot(index, point)) return;
            // A short drag ending on the button is still a robot selection. Keep it armed for a map click.
            hologram.Hide(); rangeRing.Hide();
        }
        DefenseActorView SpawnRobotView(RobotState bot)
        {
            var view = Instantiate(robots[bot.DefinitionIndex].prefab, DefenseViews.World(bot.Position), Quaternion.identity, actorsRoot);
            view.Face(battleCamera.transform.position); // face shown to the player when placed
            robotViews.Add(bot.Id, view);
            return view;
        }
        // 2-1 and 2-3: the tutorial stands the lesson's robot by the road, far enough past the entrance (8) that the enemies walk
        // into its range and close enough to the road (2 to 2.8) that a warrior's range reaches them.
        public void PlaceLessonShooter() => PlaceLessonRobot(RobotRole.Ranged);
        // Robots of the role by the road until count of them stand (another: one more, for a lesson that teaches the newest,
        // 2-3; count 3 for a lesson on Stage 4's third shooter); a warrior comes with while True: slash() (2-3's code to
        // compare, 2-8's for the small ones). Stops when the stock or the field's limit runs out.
        public void PlaceLessonRobot(RobotRole role, bool another = false, int count = 1)
        {
            int index = Array.FindIndex(robots, r => r.stats.role == role);
            var sim = Simulation;
            if (index < 0 || sim == null || !sim.CanEdit || !another && sim.Robots.Count(r => r.Spec.role == role) >= count || sim.DeploymentError(role) != null) return;
            var groups = sim.Setup.Waves[sim.WaveIndex];
            var road = sim.Setup.Routes[groups.Length > 0 ? groups[0].RouteIndex : 0].Points;
            float near = role == RobotRole.Tank ? 0 : 2, far = role == RobotRole.Tank ? 0 : 2.81f; // the tank on the road's middle
            for (float along = 8; along < 20; along += .5f)
                for (float off = near; off <= far + .001f; off += .2f)
                    foreach (float side in new[] { 1f, -1f })
                    {
                        var (point, normal) = Along(road, along);
                        var spot = point + normal * off * side;
                        if (sim.PlacementError(robots[index].stats, spot) != null) continue;
                        var bot = sim.Place(robots[index].stats, index, spot, out _);
                        SpawnRobotView(bot);
                        if (role == RobotRole.Melee)
                        {
                            var loop = new CodingGame.BlockCoding.CodeBlock(CodingGame.BlockCoding.BlockKind.While); loop.Body.Add(new CodingGame.BlockCoding.CodeBlock(CodingGame.BlockCoding.BlockKind.Slash));
                            // Without the blocks in stock (GameData/Award.md gives none) the warrior stands without code.
                            try { sim.ApplyProgram(bot.Id, "warrior_" + bot.Id, new[] { loop }); }
                            catch (FormatException error) { Debug.LogWarning("수업 근접 로봇 코드를 넣지 못함: " + error.Message); }
                        }
                        sounds.Play("place"); SyncViews(0); RefreshHUD();
                        if (!another) PlaceLessonRobot(role, false, count);
                        return;
                    }
            throw new InvalidOperationException("수업 로봇을 세울 자리가 없습니다.");
        }
        // The point at distance s along a polyline and the unit normal to its left there.
        static (Point point, Point normal) Along(Point[] points, float s)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var segment = points[i] - points[i - 1]; float length = segment.Length();
                if (s <= length || i == points.Length - 1)
                {
                    var dir = length > 0 ? segment / length : new Point(1, 0);
                    return (points[i - 1] + dir * Math.Min(s, length), new Point(-dir.Y, dir.X));
                }
                s -= length;
            }
            return (points[0], new Point(0, 1));
        }
        // 1-1's first warrior stands at one spot by the road: the lesson lights a square round it, only a click inside it
        // places the robot, and the robot stands exactly on the spot, the square's centre. The square (1.4 map cells, 2.24)
        // sits in the road's inner corner with its sides on the painted road's edges (x 3.3, z -.9: the walkable half-width
        // 1.2 × 1.25), so it lights none of the road. The spot is 2.62 from the road's middle, in the warrior's reach of 3.6;
        // .36 further off (2.98) the third enemy of 1-1 got through the Play lesson.
        static readonly Point FirstWarriorSpot = new Point(2.18f, .22f);
        public static Vector3 FirstWarriorPosition => DefenseViews.World(FirstWarriorSpot);
        // Lit on the ground in line with the map (a square in perspective, not a screen rect), as the round focus (1-1 B02).
        public Bounds FirstSpotCell
        {
            get
            {
                var map = routes[0].Map; float size = 1.4f * (map ? map.cellSize * map.transform.lossyScale.x : 1.6f);
                return new Bounds(FirstWarriorPosition, new Vector3(size, .1f, size));
            }
        }
        bool FirstLessonPlacement => stage == 1 && Simulation != null && Simulation.WaveIndex == 0 && Simulation.Robots.Count == 0 &&
            tutorial && tutorial.IsActive;
        public bool PlaceRobot(int index, Vector3 position)
        {
            if (index < 0 || index >= robots.Length ||
                tutorial && (!tutorial.AllowsWorldPoint(position) || !tutorial.AllowsRobotChoice(RobotKey(index)))) return false;
            if (FirstLessonPlacement)
            {
                var cell = FirstSpotCell;
                if (position.x < cell.min.x || position.x > cell.max.x || position.z < cell.min.z || position.z > cell.max.z)
                { RejectPlacement(index, "디버가 밝혀 준 칸에 세워 주세요."); return false; }
                position = FirstWarriorPosition;
            }
            var bot = Simulation.Place(robots[index].stats, index, new Point(position.x, position.z), out var error);
            if (bot == null) { RejectPlacement(index, error); return false; }
            var view = SpawnRobotView(bot);
            sounds.Play("place");
            // The tutorial asks the player to click the new robot next, so its range and menu stay hidden until then.
            selected = TutorialBlocksInput ? 0 : bot.Id; HidePlacement();
            RegisterSelectedRobot(bot, view);
            Tell(robots[index].displayName + " 배치 완료 · 개발 버튼으로 코드 작성");
            SyncViews(0); RefreshHUD();
            tutorial?.ReportWorldSuccess(position, "TargetClicked");
            tutorial?.ReportWorldSuccess(position, "RobotPlaced");
            return true;
        }
        public void SelectRobot(int id)
        {
            if (!robotViews.TryGetValue(id, out var view) || !view) return;
            string unit = TutorialKeys.Unit(TutorialWatcher.RobotIndex(Simulation, id));
            if (!TutorialAllows(unit) && TutorialWatcher.Robot(Simulation, -1)?.Id == id) unit = TutorialKeys.Unit(-1);
            // The n-th robot of its kind is also Robot.Unit.(NthOf role, n), the key a Stage 3 or 4 lesson asks for.
            var role = Simulation.FindRobot(id).Spec.role;
            string nth = TutorialKeys.Unit(TutorialKeys.NthOf(role, Simulation.Robots.Count(r => r.Spec.role == role && r.Id < id)));
            if (!TutorialAllows(unit)) unit = nth;
            string key = TutorialAllows(unit) ? unit : TutorialAllows(TutorialKeys.SelectedRobot) ? TutorialKeys.SelectedRobot : "Battle.SelectRobot";
            if (!TutorialAllows(key)) return;
            var robot = Simulation.FindRobot(id);
            if (robot == null) return;
            selected = id; HidePlacement();
            RegisterSelectedRobot(robot, view);
            RefreshHUD();
            tutorial?.ReportSuccess(key, TutorialSignals.TargetClicked, key == "Battle.SelectRobot" ? null : view.gameObject);
        }
        void RegisterSelectedRobot(RobotState robot, DefenseActorView view)
        {
            if (tutorial) tutorial.RegisterWorldTarget(TutorialKeys.SelectedRobot, view.gameObject, RobotBounds(robot, view));
        }
        // A robot's clickable body as a tutorial target, tall enough to take the status tag over its health bar too (play
        // feedback 3: the focus box ran along the '코드 없음' tag's top edge).
        static Bounds RobotBounds(RobotState robot, DefenseActorView view)
        {
            float width = Mathf.Max(robot.Spec.radius * 2.5f, RobotWidth), height = Mathf.Max(RobotHeight, view.TagTop);
            return new Bounds(DefenseViews.World(robot.Position, height / 2), new Vector3(width, height, width));
        }
        public DefenseActorView RobotView(int id) => robotViews.TryGetValue(id, out var view) ? view : null;
        // A road in the world and its length (the queue train's cars follow it round corners), made once per simulation setup.
        BattleSetup roadsOf; (Vector3[] points, float length)[] worldRoads;
        (Vector3[] points, float length) WorldRoute(int index)
        {
            if (roadsOf != Simulation.Setup) { roadsOf = Simulation.Setup; worldRoads = new (Vector3[], float)[roadsOf.Routes.Length]; }
            if (worldRoads[index].points == null)
            {
                var points = roadsOf.Routes[index].Points;
                float length = 0; for (int i = 1; i < points.Length; i++) length += Point.Distance(points[i - 1], points[i]);
                worldRoads[index] = (points.Select(p => DefenseViews.World(p)).ToArray(), length);
            }
            return worldRoads[index];
        }
        public DefenseActorView EnemyView(int id) => enemyViews.TryGetValue(id, out var view) ? view : null;
        public void DevelopSelected()
        {
            if (!TutorialAllows("Battle.Develop")) return;
            codeEditor.Open(selected);
            if (codeEditor.IsOpen) ReportTutorialAction("Battle.Develop", "TargetClicked", "EditorOpened");
        }
        public void UpgradeSelected()
        {
            if (!TutorialAllows("Battle.Upgrade")) return;
            string error = Simulation.UpgradeError(selected);
            if (error != null) { Tell(error); UISound.Play("error"); return; }
            if (Simulation.UpgradeRobot(selected))
            {
                Tell(RobotName(selected) + " · 레벨업 완료"); UISound.Play("upgrade");
                ReportTutorialAction("Battle.Upgrade", "TargetClicked", "RobotUpgraded");
            }
        }
        public void RemoveSelected()
        {
            if (!TutorialAllows("Battle.Recall")) return;
            if (!Simulation.CanPrepare) return;
            if (!Simulation.RecallUnlocked) { Tell("회수는 1-2부터 열립니다."); return; }
            codeEditor.Close();
            if (robotViews.TryGetValue(selected, out var removed)) tutorial?.UnregisterRuntimeTarget(TutorialKeys.SelectedRobot, removed.gameObject);
            Simulation.RemoveRobot(selected); selected = 0; rangeRing.Hide();
            Tell("로봇과 사용 블록을 인벤토리로 회수했습니다."); SyncViews(0); RefreshHUD();
            ReportTutorialAction("Battle.Recall", "TargetClicked", "RobotRecalled");
        }
        // 이동: the robot is picked up into placement mode (its body marker and range ring follow the cursor); a click on a
        // spot that fits moves it there as it is, right-click or Esc leaves it where it stood. Gated like recall.
        public void MoveSelected()
        {
            if (!TutorialAllows("Battle.Move")) return;
            if (!Simulation.CanPrepare) return;
            if (!Simulation.RecallUnlocked) { Tell(DefenseSimulation.MoveLocked); return; }
            var bot = Simulation.FindRobot(selected);
            if (bot == null) return;
            codeEditor.Close(); palette = -1; moving = bot.Id;
            Tell(robots[bot.DefinitionIndex].displayName + " 이동 · 허용 위치 클릭 / 우클릭 또는 ESC 취소");
            RefreshHUD();
            ReportTutorialAction("Battle.Move", "TargetClicked");
        }
        public bool MoveRobot(Vector3 position)
        {
            var bot = Simulation.FindRobot(moving);
            if (bot == null || tutorial && !tutorial.AllowsWorldPoint(position)) return false;
            if (!Simulation.MoveRobot(bot.Id, new Point(position.x, position.z), out var error)) { RejectPlacement(bot.DefinitionIndex, error); return false; }
            HidePlacement(); selected = bot.Id;
            if (robotViews.TryGetValue(bot.Id, out var view))
            {
                view.transform.position = DefenseViews.World(bot.Position); view.Face(battleCamera.transform.position);
                RegisterSelectedRobot(bot, view);
            }
            sounds.Play("place");
            Tell(robots[bot.DefinitionIndex].displayName + " 이동 완료");
            SyncViews(0); RefreshHUD();
            ReportTutorialAction("Battle.Move", "RobotMoved");
            return true;
        }
        void Update()
        {
            if (Simulation == null || HelpOpen) return;
            // The start check takes all input: Esc answers 아니요, and nothing reaches the map or the menu behind it.
            bool confirming = playerHUD.ConfirmOpen;
            if (confirming && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) playerHUD.CloseConfirm();
            bool dialogueInput = confirming || (tutorial && tutorial.DialogueInputCaptured);
            var mouse = dialogueInput ? null : Mouse.current; var keyboard = dialogueInput ? null : Keyboard.current;
            bool tutorialActive = TutorialBlocksInput;
            // F1 works in a tutorial too (its dialogue-id jump is for the tutorial); the tutorial does not gate it.
            if (DeveloperTools && keyboard != null && keyboard.f1Key.wasPressedThisFrame) SetDeveloperMode(!DeveloperMode);
            if (!tutorialActive && keyboard != null && keyboard.tabKey.wasPressedThisFrame && !codeEditor.IsOpen)
            {
                if (DeveloperMode) ToggleDeveloper();
                CancelPlacement(); inventoryUI.Toggle();
            }
            if (!tutorialActive && keyboard != null && !DeveloperMode && !codeEditor.IsOpen && !inventoryUI.IsOpen)
            {
                if (keyboard.spaceKey.wasPressedThisFrame && !playerHUD.MenuOpen) { if (Simulation.Phase == BattlePhase.Ready) RequestStartBattle(); else TogglePause(); }
            }
            // Esc first drops a robot being placed (outside the tutorial); otherwise it opens or closes the menu, the tutorial
            // included (play feedback: there was no way out of a lesson). The code editor and inventory use Esc themselves.
            var esc = confirming ? null : Keyboard.current;
            if (esc != null && esc.escapeKey.wasPressedThisFrame && !DeveloperMode && !codeEditor.IsOpen && !inventoryUI.IsOpen)
            { if (!tutorialActive && (Placing || draggingRobot)) CancelPlacement(); else playerHUD.ToggleMenu(); }
            if (keyboard != null && keyboard.fKey.wasPressedThisFrame && SpeedUnlocked && !DeveloperMode &&
                !codeEditor.IsOpen && !inventoryUI.IsOpen) ToggleSpeed();
            if (draggingRobot && mouse != null && mouse.leftButton.wasReleasedThisFrame) EndRobotDrag(mouse.position.ReadValue());
            if (mouse != null && !codeEditor.IsOpen && !inventoryUI.IsOpen && !DeveloperMode && !ResultOpen && !(devWindow && devWindow.HasPointer(mouse.position.ReadValue())))
            {
                if (!tutorialActive && mouse.rightButton.wasPressedThisFrame) CancelPlacement();
                if (!eventSystem.IsPointerOverGameObject() && PointerPosition(mouse.position.ReadValue(), out var point))
                {
                    if (Placing)
                    {
                        var spot = new Point(point.x, point.z); var bot = Simulation.FindRobot(moving);
                        string error = bot != null ? Simulation.MoveError(bot.Id, spot) : Simulation.PlacementError(robots[palette].stats, spot);
                        bool tutorialAllowed = !tutorial || tutorial.AllowsWorldPoint(point);
                        rangeRing.Show(point, bot != null ? bot.Range : robots[palette].stats.range, error == null ? RangeColor : new Color(.55f,.55f,.58f));
                        hologram.Show(robots[bot != null ? bot.DefinitionIndex : palette].prefab, actorsRoot.parent, point, battleCamera.transform.position, error == null);
                        if (mouse.leftButton.wasPressedThisFrame && tutorialAllowed) { if (bot != null) MoveRobot(point); else PlaceRobot(palette, point); }
                    }
                    else if (mouse.leftButton.wasPressedThisFrame)
                    {
                        var bot = RobotUnder(mouse.position.ReadValue());
                        if (bot != null && (!tutorial || tutorial.AllowsWorldPoint(DefenseViews.World(bot.Position)))) SelectRobot(bot.Id);
                        else if (!tutorialActive) { selected = 0; rangeRing.Hide(); if (bot == null) selectionCamera.GrabGround(); }
                    }
                }
                else if (Placing) { hologram.Hide(); rangeRing.Hide(); }
            }
            MarkWave();
            double previous = Simulation.Time;
            // The entrance runs on GameClock, which stands still behind the Esc menu.
            if (bossEntranceStarted && !bossCameraRestored && GameClock.Now >= bossCameraRestoreAt)
            { selectionCamera.Restore(DefenseSelectionCamera.ShotBackSeconds); bossCameraRestored = true; }
            if (!bossEntranceStarted || GameClock.Now >= bossEntranceUntil)
                Simulation.Advance(UnityEngine.Time.deltaTime * Pace);
            float elapsed = (float)(Simulation.Time - previous);
            SyncViews(elapsed);
            SyncTutorialTargets();
            hitEffects.Tick(Simulation.Phase == BattlePhase.Paused ? 0 :
                Simulation.Phase == BattlePhase.Running ? elapsed : UnityEngine.Time.deltaTime * BattleSpeed * fx.EffectScale);
            foreach (var evt in Simulation.Events)
            {
                robotViews.TryGetValue(evt.Source, out var source);
                #if UNITY_EDITOR
                EditorObserve("Battle",Simulation,evt);
#endif
                hitEffects.Show(evt, actorsRoot, Vector3.zero, battleCamera.transform.rotation, source, effectRing);
                fx.OnEvent(evt);
                sounds.Play(evt.Kind);
                playerHUD.ShowCombatText(evt);
                if (evt.Kind == "reflect" && robotViews.TryGetValue(evt.Target, out var hitBack))
                { hitBack.Flash(); if (enemyViews.TryGetValue(evt.Source, out var mirror)) mirror.HitBack(hitBack.transform.position); }
                if (evt.Kind == "drop") dropViews.Add(TakeDrop(DefenseViews.World(evt.Position, .35f)));
            }
            Simulation.Events.Clear();
            sounds.Follow(Simulation);
            if (Simulation.Phase != BattlePhase.Running && Simulation.Phase != BattlePhase.Paused) ClearCombatVisuals();
            var current = Simulation.FindRobot(selected);
            // A tutorial highlight (Robot.Range.N) shows that robot's range glowing, selected or not.
            var lit = tutorial ? TutorialWatcher.OrderedRobots(Simulation).Where((r, i) => tutorial.Highlighted(TutorialKeys.Range(i))).FirstOrDefault() : null;
            if (lit != null && !Placing && !codeEditor.IsOpen)
                rangeRing.Show(DefenseViews.World(lit.Position), lit.Range, RangeColor, .65f + .35f * Mathf.Sin(Time.unscaledTime * 5));
            else if (Simulation.Options.ranges && current != null && !Placing && !codeEditor.IsOpen && !inventoryUI.IsOpen && !DeveloperMode)
                rangeRing.Show(DefenseViews.World(current.Position), current.Range, RangeColor, 0);
            else if (!Placing) rangeRing.Hide();
            if (current == null) selected = 0;
            RefreshHUD();
        }
        // The player's camera (DefenseSelectionCamera): the keys pan unless something takes the keyboard (the code panel, a
        // text field, a menu, the start check, a lesson's lock); the wheel zooms unless the pointer is on UI; a drag goes on
        // over anything.
        (bool keys, bool wheel, bool drag) CameraInput()
        {
            if (Simulation == null || HelpOpen || DeveloperMode || inventoryUI.IsOpen || playerHUD.MenuOpen || playerHUD.ConfirmOpen ||
                ResultOpen || TutorialBlocksInput || tutorial && tutorial.DialogueInputCaptured) return default;
            if (codeEditor.IsOpen) return default; // the code panel has its own wheel zoom and pan, and WASD types there
            var focus = eventSystem.currentSelectedGameObject;
            bool typing = focus && focus.TryGetComponent<TMP_InputField>(out var field) && field.isFocused;
            var mouse = Mouse.current; var at = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            bool onDev = devWindow && devWindow.HasPointer(at);
            return (!typing, !onDev && !eventSystem.IsPointerOverGameObject(), true);
        }
        // The result window (ResultController) is up over a wave's reward, a win and a loss: nothing behind it takes the camera
        // or a click while it is (2026-12-02: the wheel over its debrief list zoomed the map behind it).
        bool ResultOpen => Simulation != null && (Simulation.Phase == BattlePhase.Reward || Simulation.Phase == BattlePhase.Victory || Simulation.Phase == BattlePhase.Defeat);
        void CancelPlacement()
        {
            bool move = moving != 0;
            draggingRobot = false; HidePlacement(); rangeRing.Hide();
            Tell(move ? "이동 취소 · 로봇은 제자리에 있습니다." : "배치 취소 · 설치한 로봇을 클릭하면 상세 정보를 볼 수 있습니다.");
        }
        void HidePlacement() { palette = -1; moving = 0; hologram.Hide(); }
        void ClearCombatVisuals()
        {
            effectRing.Hide();
            foreach (var view in robotViews.Values) view.ClearVisuals();
            foreach (var view in enemyViews.Values) view.ClearVisuals();
        }
        bool PointerPosition(Vector2 screen, out Vector3 point)
        {
            if (!battleCamera.pixelRect.Contains(screen)) { point = default; return false; }
            var ray = battleCamera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float distance)) { point = ray.GetPoint(distance); return true; }
            point = default; return false;
        }
        // Tutorial world targets: Robot.Unit.N / Robot.Range.N for each robot in id order, Battle.Route for the routes in use.
        // The robot whose body (a capsule from the ground to its head, seen on screen) is under the pointer, nearest first.
        RobotState RobotUnder(Vector2 screen)
        {
            RobotState best = null; float bestDistance = float.MaxValue;
            foreach (var bot in Simulation.Robots)
            {
                Vector2 foot = battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position));
                Vector2 head = battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position, RobotClickHeight));
                float radius = Vector2.Distance(foot, (Vector2)battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position + new Point(bot.Spec.radius + .5f, 0))));
                Vector2 axis = head - foot; float t = Mathf.Clamp01(Vector2.Dot(screen - foot, axis) / Mathf.Max(1, axis.sqrMagnitude));
                float distance = Vector2.Distance(screen, foot + axis * t);
                if (distance <= radius && distance < bestDistance) { best = bot; bestDistance = distance; }
            }
            return best;
        }
        // The robot models at scale 1.15 (CharacterAnimation): about 2.5-2.6 tall and 1.9 wide, standing on a .24 plate.
        public const float RobotHeight = 2.7f;
        const float RobotWidth = 2f, RobotClickHeight = RobotHeight;
        // The route's points with the last one pulled back one cell: the walk ends on the core, the painted road a cell before.
        internal static Point[] RoadPoints(Route path)
        {
            var points = path.Points.ToArray();
            if (points.Length < 2) return points;
            Point last = points[points.Length - 1], before = points[points.Length - 2];
            float cell = path.HalfWidth * 2, length = Point.Distance(before, last);
            if (length > cell) points[points.Length - 1] = last + (before - last) / length * cell;
            return points;
        }
        // The first route in use, entrance to the road's end, in world space (tutorial path arrows).
        public IEnumerable<Vector3> TutorialRoutePath()
        {
            if (Simulation == null) yield break;
            for (int i = 0; i < Simulation.Setup.Routes.Length; i++)
            {
                if (!Simulation.RouteInUse(i)) continue;
                foreach (var point in RoadPoints(Simulation.Setup.Routes[i])) yield return DefenseViews.World(point, .1f);
                yield break;
            }
        }
        void SyncTutorialTargets()
        {
            // Nothing points at robots, ranges, the road or the floor without a lesson (13차 135): this sorted the robots, built
            // road bounds and key strings every frame in every stage. A lesson that starts registers them on its first frame.
            if (!tutorial || !tutorial.HasSequence) return;
            var bots = TutorialWatcher.OrderedRobots(Simulation);
            for (int i = 0; i < bots.Count; i++)
            {
                if (!robotViews.TryGetValue(bots[i].Id, out var view) || !view) continue;
                float range = bots[i].Range;
                tutorial.RegisterWorldTarget(TutorialKeys.Unit(i), view.gameObject, RobotBounds(bots[i], view));
                tutorial.RegisterWorldTarget(TutorialKeys.Range(i), view.gameObject,
                    new Bounds(DefenseViews.World(bots[i].Position), new Vector3(range * 2, .1f, range * 2)), true);
            }
            for (int i = bots.Count; i < tutorialUnits; i++)
            { tutorial.UnregisterRuntimeTarget(TutorialKeys.Unit(i), null); tutorial.UnregisterRuntimeTarget(TutorialKeys.Range(i), null); }
            tutorialUnits = bots.Count;
            // The newest robot as Robot.Unit.-1 too (2-3's warrior, see TutorialWatcher.Robot).
            if (bots.Count > 0 && robotViews.TryGetValue(bots[bots.Count - 1].Id, out var newest) && newest)
                tutorial.RegisterWorldTarget(TutorialKeys.Unit(-1), newest.gameObject, RobotBounds(bots[bots.Count - 1], newest));
            // The n-th robot of each kind as Robot.Unit.(NthOf role, n) (Stage 3 on: "the shooter", whatever stands first;
            // Stage 4's shooters A, B, C). n stays below 10, the key's encoding.
            foreach (RobotRole role in Enum.GetValues(typeof(RobotRole)))
            {
                var ofRole = bots.Where(b => b.Spec.role == role).ToList();
                for (int n = 0; n < 10; n++)
                {
                    string key = TutorialKeys.Unit(TutorialKeys.NthOf(role, n));
                    var bot = n < ofRole.Count ? ofRole[n] : null;
                    if (bot != null && robotViews.TryGetValue(bot.Id, out var botView) && botView) tutorial.RegisterWorldTarget(key, botView.gameObject, RobotBounds(bot, botView));
                    else tutorial.UnregisterRuntimeTarget(key, null);
                }
            }
            var route = new List<Bounds>();
            // Clipped to the map, in case a route starts off it.
            var min = DefenseViews.World(Simulation.Setup.Min); var max = DefenseViews.World(Simulation.Setup.Max);
            for (int i = 0; i < Simulation.Setup.Routes.Length; i++)
            {
                if (!Simulation.RouteInUse(i)) continue;
                // The painted road is narrower than the walkable width; 1.25× the walkable width leaves a margin around it.
                var path = Simulation.Setup.Routes[i]; var width = Vector3.one * (path.HalfWidth * 2.5f);
                var points = RoadPoints(path);
                for (int p = 1; p < points.Length; p++)
                {
                    // One ground rect per straight segment; the spotlight shapes the road on the ground (TutorialInputBridge.AddRoad).
                    var b = new Bounds(DefenseViews.World(points[p - 1]), width);
                    b.Encapsulate(new Bounds(DefenseViews.World(points[p]), width));
                    b.SetMinMax(new Vector3(Mathf.Max(b.min.x, min.x), 0, Mathf.Max(b.min.z, min.z)), new Vector3(Mathf.Min(b.max.x, max.x), .1f, Mathf.Min(b.max.z, max.z)));
                    for (int e = 0; e < routeEnds.Length; e++) b = OffModel(b, routeEnds[e], routeEnds[e] == coreRenderers ? CoreReach : 0);
                    if (b.size.x > 0 && b.size.z > 0) route.Add(b);
                }
            }
            if (route.Count > 0) tutorial.RegisterWorldTarget(TutorialKeys.Route, gameObject, route.ToArray());
            else tutorial.UnregisterRuntimeTarget(TutorialKeys.Route, null);
            // Battle.Floor: the painted floor cells, boxed as one (tighter on screen than the placement area's rect in perspective).
            if (floorParts == null)
            {
                var map = routes[0].Map;
                float size = map ? map.cellSize * map.transform.lossyScale.x : 0;
                floorParts = map ? map.floorCells.Select(c => new Bounds(map.CellPosition(c), new Vector3(size, .1f, size))).ToArray() : new[] { MapArea(null) };
            }
            // 1-1's cell: one ground part, which the round focus shapes on the ground in perspective.
            if (FirstLessonPlacement && firstSpotPart == null) firstSpotPart = new[] { FirstSpotCell };
            tutorial.RegisterWorldTarget(TutorialKeys.Floor, gameObject, FirstLessonPlacement ? firstSpotPart : floorParts, box: !FirstLessonPlacement);
            var placing = new Bounds(); placing.SetMinMax(new Vector3(min.x, 0, min.z), new Vector3(max.x, .1f, max.z));
            tutorial.RegisterWorldTarget(TutorialKeys.Deployment, gameObject, new[] { placing }); // the active map's DeploymentArea (Setup.Min/Max)
        }
        void SyncViews(float elapsed)
        {
            // Animations follow the battle: still while paused (or held by the tutorial), faster at 2x/3x, normal outside a wave.
            float pace = ViewPace;
            if (coreGlitch) coreGlitch.Show(Simulation.BaseHealth, Simulation.Phase == BattlePhase.Defeat, pace);
            // Every self-playing particle under the actors keeps the pace too (hit effects are stepped by hitEffects.Tick and
            // stay paused between steps, so they are left alone).
            // ponytail: applied when the pace changes; a self-playing effect spawned mid-wave at 2x plays at 1x until the next change.
            if (pace != particlePace)
            {
                particlePace = pace;
                foreach (var p in actorsRoot.GetComponentsInChildren<ParticleSystem>()) if (!p.isPaused) { var main = p.main; main.simulationSpeed = pace; }
            }
            if (Simulation.Options.projectiles) projectileViews.Sync(Simulation, projectilePrefab, actorsRoot, Vector3.zero);
            else projectileViews.Clear();
            // Views of robots and enemies that are gone, found with a set instead of a search per view (13차 134).
            liveIds.Clear(); foreach (var r in Simulation.Robots) liveIds.Add(r.Id);
            goneIds.Clear(); foreach (var id in robotViews.Keys) if (!liveIds.Contains(id)) goneIds.Add(id);
            foreach (var id in goneIds) { DefenseViews.Discard(robotViews[id]); robotViews.Remove(id); }
            liveIds.Clear(); foreach (var e in Simulation.Enemies) liveIds.Add(e.Id);
            goneIds.Clear(); foreach (var id in enemyViews.Keys) if (!liveIds.Contains(id)) goneIds.Add(id);
            foreach (var id in goneIds) { enemyViews[id].Die(); ReleaseEnemyView(enemyViews[id]); enemyViews.Remove(id); }
            foreach (var bot in Simulation.Robots)
            {
                // A robot placed straight into the simulation (dev tools, tests) has no view; skip it instead of throwing every frame.
                if (!robotViews.TryGetValue(bot.Id, out var view)) continue;
                view.SyncRobot(bot, DefenseViews.World(bot.Position), battleCamera.transform.rotation); view.TickVisual(elapsed); view.SetPace(pace);
                if (bot.Health.HasValue) view.ShowHealth(bot.Health.Value, bot.MaxHealth, battleCamera.transform.rotation);
                if (bot.Spec.role == RobotRole.Tank) view.ShowTank(Simulation, bot, battleCamera);
            }
            foreach (var enemy in Simulation.Enemies)
            {
                if (!enemyViews.TryGetValue(enemy.Id, out var view))
                {
                    var definition = enemies[enemy.DefinitionIndex];
                    view = TakeEnemyView(DefenseSimulation.Rides(enemy) && definition.nodePrefab ? definition.nodePrefab : definition.prefab, DefenseViews.World(enemy.Position), !enemy.Boss && enemy.Node == null);
                    if (enemy.Boss)
                    {
                        // It stands still through its entrance (the battle waits), so it faces down its road from the start
                        // instead of the new view's identity until its first step ('보스배치될때 오른쪽 봐야해'). Set before the aura
                        // comes, which takes it as the way to face once the entrance's turn to the camera is over.
                        var road = Simulation.Setup.Routes[enemy.RouteIndex].Points;
                        var ahead = DefenseViews.World(road[Math.Min(enemy.NextPoint, road.Length - 1)]) - view.transform.position; ahead.y = 0;
                        if (ahead.sqrMagnitude > 1e-6f) view.transform.rotation = Quaternion.LookRotation(ahead);
                        var aura = view.gameObject.AddComponent<DefenseBossAura>();
                        if (!bossEntranceStarted && Simulation.Setup.PlayerFlow) // every stage's boss
                        {
                            BeginBossEntrance(aura, DefenseViews.World(enemy.Position));
                            Tell("보스 출현! · 작은 오류 코드를 모두 막아 낸 뒤 강력한 오류 코드가 등장했습니다.");
                            BossWarning.Play(DefenseBossWarning.Style);
                        }
                    }
                    enemyViews.Add(enemy.Id, view);
                }
                view.SyncEnemy(enemy, Simulation.Time, DefenseViews.World(enemy.Position), battleCamera.transform.rotation);
                if (enemy.Boss && BossEntering) view.StandStill(); // it roars standing, not walking on the spot
                if (view.FollowsRoute) { var road = WorldRoute(enemy.RouteIndex); view.FollowRoute(road.points, road.length - Simulation.RemainingPath(enemy)); }
                view.TickVisual(elapsed); view.SetPace(pace);
                view.ShowHealth(enemy, battleCamera.transform.rotation);
            }
            bool boss = false; foreach (var e in Simulation.Enemies) boss |= e.Active && e.Boss;
            if (boss != bossMusic) GameFlow.PlayMusic((bossMusic = boss) ? "boss" : "battle");
        }
        // The boss's entrance, standing at feet (2026-12-02; grander and seen from further off, 2026-12-03: '보스 등장 애니메이션인데
        // 조금 더 웅장하면 좋을 거 같아', '조금 떨어진 상태에서 애니메이션을 적용 시켜'). The battle holds for DefenseBossWarning.Seconds.
        // The camera frames the boss from about the player's own view, the map round it, clear of the props in front of it and
        // of the WARNING band (DefenseSelectionCamera.FocusBoss, ShotParts, ShotFloor) and comes back at CameraBackAt; the effects and a rumble build up at the spawn (DefenseBattleFx.BossBuildUp) until the boss drops
        // in; its landing slams (rings, dust, a thud, the lens kicked) and its roar rolls out (a ring, a red pulse, the layered
        // roar, the lens kicked harder), on DefenseBossAura's beats.
        void BeginBossEntrance(DefenseBossAura aura, Vector3 feet)
        {
            aura.Entrance = true; aura.Viewer = battleCamera.transform;
            aura.Landed = (at, height) => { fx.BossLanded(at, height); selectionCamera.Punch(2.5f); PlaySound("boss-slam"); };
            aura.Roared = (at, height) => { fx.BossRoared(at, height); selectionCamera.Punch(5); PlaySound("boss-roar"); };
            bossEntranceStarted = true; bossCameraRestored = false;
            bossCameraRestoreAt = GameClock.Now + DefenseBossAura.CameraBackAt;
            bossEntranceUntil = GameClock.Now + DefenseBossWarning.Seconds;
            selectionCamera.FocusBoss(feet, aura.Height, aura.Radius, ShotParts(routes[0].Map), ShotFloor(routes[0].Map));
            fx.BossBuildUp(feet);
            PlaySound("boss-rumble");
        }
        void RefreshHUD()
        {
            if (Simulation == null) return;
            bool ended = Simulation.Phase == BattlePhase.Victory || Simulation.Phase == BattlePhase.Defeat;
            if (ended) BattleSpeed = 1;
            for (int i = 0; i < routes.Length; i++) routes[i].ShowVisual(Simulation.RouteInUse(i));
            // The developer panel (F1) is hidden in play; its dozen formatted texts were built every frame anyway (13차 136).
            if (!DeveloperMode) { resultPanel.SetActive(ended); if (ended) HidePlacement(); return; }
            string phase = Simulation.Phase == BattlePhase.Ready ? "준비" : Simulation.Phase == BattlePhase.Running ? "전투 중" :
                Simulation.Phase == BattlePhase.Paused ? "일시정지" : Simulation.Phase == BattlePhase.Reward ? "보상 수령 대기 · F1 사용자 화면" : Simulation.Phase == BattlePhase.Victory ? "방어 성공" : "방어 실패";
            header.text = $"WAVE {Simulation.WaveIndex + 1:00} / {Simulation.Setup.Waves.Length:00}    |    CORE {Simulation.BaseHealth:00}    |    KILL {Simulation.Kills:00}  LEAK {Simulation.Leaks:00}";
            stateText.text = $"{phase}   ·   {Simulation.Time:0.0}s   ·   적 {Simulation.Enemies.Count}   ·   로봇 {Simulation.Robots.Count}/{Simulation.Setup.RobotLimit}";
            pauseLabel.text = Simulation.Phase == BattlePhase.Paused ? "재개" : "일시정지";
            speedLabel.text = BattleSpeed + "x";
            startButton.interactable = Simulation.Phase == BattlePhase.Ready;
            pauseButton.interactable = Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused;
            speedButton.interactable = SpeedUnlocked &&
                (Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused);
            for (int i = 0; i < robotButtons.Length; i++)
                developerRobotLabels[i].text = robots[i].displayName + " 지급";
            var bot = Simulation.FindRobot(selected);
            removeButton.interactable = bot != null && Simulation.CanPrepare;
            if (bot != null)
            {
                string health = $"HP {bot.Health:0}/{bot.MaxHealth:0}";
                string control = bot.Program == null || bot.Program.IsEmpty ? "빈 로봇 · 코드 필요" : bot.Program.Fault == null ? "코드: " + bot.Program.Name : "코드 중지: " + bot.Program.Fault;
                if (bot.Program != null && !bot.Program.IsEmpty) control += bot.Program.Running ? " · 실행 중" : $" · 실행 {bot.Program.CompletedRuns}번 끝";
                string attacks = $"공격 {bot.ActionsThisWave}회";
                selectionText.text = $"{robots[bot.DefinitionIndex].displayName}  #{bot.Id}\n\n{health}\n사거리 {bot.Range:0.00}    피해 {bot.Damage:0.##}\n공격 간격 {bot.Interval:0.00}s\n\n{ActionName(bot.Action)}\n{control}\n실행 {bot.Executions}회 · {attacks}" + (bot.Spec.role == RobotRole.Tank ? $" · 가드 {bot.Guard:0}/{bot.MaxGuard:0}" : "");
            }
            else if (palette >= 0) selectionText.text = robots[palette].displayName + "\n\n자유 배치 중\n초록: 설치 가능\n빨강: 설치 불가\n\n로봇: 경로 밖\n\n클릭 설치 / 우클릭 취소";
            else selectionText.text = "로봇 클릭: 코드 편집\nTAB 인벤토리\nSPACE 시작 / 정지";
            resultPanel.SetActive(ended);
            if (ended)
            {
                HidePlacement();
                resultText.text = (Simulation.Phase == BattlePhase.Victory ? "DEFENSE COMPLETE\n방어 성공" :
                    Simulation.ObjectiveFailed ? "MINIONS ESCAPED\n보스 등장 전 작은 오류 코드 방어 실패" : "CORE LOST\n방어 실패") +
                    $"\n\n처치 {Simulation.Kills} · 돌파 {Simulation.Leaks}\n상단 초기화로 다시 시작";
            }
        }
        void RejectPlacement(int index, string error)
        {
            Tell($"{robots[index].displayName} · {error}");
            playerHUD.ShowPlacementError(error);
            sounds.Play("deny");
        }
        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        void Trace(string text) => Debug.Log($"[Defense] S{stage} W{Simulation.WaveIndex + 1} {Simulation.Phase} robots={Simulation.Robots.Count}/{Simulation.Setup.RobotLimit} core={Simulation.BaseHealth} | {text}", this);
        void Tell(string text) { StatusMessage = text; message.text = text; Trace(text); }
        // The unlocked blocks (each one unlimited).
        string InventoryLine() => "blocks " + string.Join(", ", Simulation.Inventory.Keys.OrderBy(k => k));
        static string ActionName(RobotAction action) => DefenseProgression.Label(DefenseProgression.ActionBlock(action));
    }
}

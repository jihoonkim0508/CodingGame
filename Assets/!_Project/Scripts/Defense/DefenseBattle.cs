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
        [SerializeField, Tooltip("Stage 3 전용 자동화 생산 공장 맵(Tools/Develop/3스테이지 공장 맵 만들기): 작업실 맵의 칸·길 그대로, 카메라도 작업실의 자리. 비우면 Stage 3도 작업실 맵")]
        CodingGame.Art.MapPainter.ModularMapRoot stageThreeMap;
        [SerializeField, Tooltip("Stage 4 전용 서버실 맵과 그 카메라 자리(Tools/Develop/4스테이지 서버실 맵 만들기). 비우면 Stage 4도 작업실 맵")]
        CodingGame.Art.MapPainter.ModularMapRoot stageFourMap;
        [SerializeField] Transform stageFourView;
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
        // The prototype is built up to Stage 4 (4-5, 자료구조), but winning Stage 3 already ends the play-through with a notice
        // whose 스테이지 4 플레이 plays Stage 4 without its lessons (2026-12-05, '3스테이지 끝나면 프로토타입 여기까지입니다 카드 넣어놔').
        public const int PrototypeLastStage = 4, PrototypeEndStage = 3;
        public bool PrototypeEnded => Simulation != null && Simulation.Phase == BattlePhase.Victory && stage >= PrototypeEndStage;
        public bool FromStageMap => StageMap.StageProgress.SelectedStage > 0;
        // Every stage has its island on the map, so a stage won from the map goes back there (the next island opens there).
        public bool ReturnsToMap => PrototypeEnded || FromStageMap;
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
        // A boss's look: its stage's own (stage 2's pod, DefenseCampaignStage.bossPrefab) or its enemy's.
        DefenseActorView BossLook(EnemyDefinition definition)
        {
            int at = Simulation.Setup.Stage - 1;
            var look = at >= 0 && at < campaign.stages.Length ? campaign.stages[at].bossPrefab : null;
            return look ? look : definition.ViewFor(true);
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
                if (kind.Any(g => g.Boss)) copies.TryAdd(BossLook(definition), 0); // one, drawn, not pooled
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
        readonly List<DefenseActorView> falling = new List<DefenseActorView>();
        bool Killed(int id) { foreach (var evt in Simulation.Events) if (evt.Kind == "killed" && evt.Target == id) return true; return false; }
        // The robot whose block() holds this enemy stunned (the taunt), if any: a centipede or pile shows it on its front only, a
        // tree legion on its root.
        RobotState Taunter(EnemyState enemy)
        {
            if (enemy.Chain != null && enemy.Chain.Front != enemy || enemy.Node != null && enemy.Node.Parent != null) return null;
            foreach (var effect in enemy.Effects) if (effect.StunUntil > Simulation.Time) return Simulation.FindRobot(effect.Source);
            return null;
        }
        // Effects' time this frame: the battle's while it runs, still while paused, on after a wave (DefenseHitVisuals.Tick).
        float EffectStep(float elapsed) => Simulation.Phase == BattlePhase.Paused ? 0 :
            Simulation.Phase == BattlePhase.Running ? elapsed : UnityEngine.Time.deltaTime * BattleSpeed * fx.EffectScale;
        readonly List<int> goneIds = new List<int>();
        [SerializeField, HideInInspector] DefenseBossWarning bossWarning; // baked in the scene (Tools/Optimize/128 Bake Battle UI)
        DefenseBossWarning BossWarning => bossWarning ? bossWarning : bossWarning = new GameObject("BossWarning").AddComponent<DefenseBossWarning>();
        float bossEntranceUntil, bossCameraRestoreAt;
        public bool HelpOpen { get; internal set; }
        // Windows that take a click anywhere, so it does not move 디버's line on. Not the code editor's hint (2026-12-04): it stays
        // open until its ✕, beside the lesson, so a click off it goes on to 디버 again; one on it is its own (TutorialDirector.InHintWindow).
        public bool HasDialogueBlockingWindow => HelpOpen || (inventoryUI && inventoryUI.IsOpen) || (playerHUD && playerHUD.MenuOpen);
        int palette = -1, selected, moving; // moving: the placed robot being moved (MoveSelected), 0 for none
        bool draggingRobot;
        // A left press on the map while placing or moving places on its release, and only if it stayed a click: dragged, it
        // pans the map as outside placement (placePressPans: the camera may pan; placePressMoved: the cursor went DragPixels
        // from placePressAt, and stays so). It placed on the press, so a drag meant to pan showed the road's '설치 불가능!'
        // (2026-12-04, '종종 갑자기 이 창이 뜰 때가 있는데 어떤 경우에서 이 창이 뜨는지 확인하고 뜨면 안 되는 경우 없애줘').
        bool placePress, placePressPans, placePressMoved; Vector2 placePressAt;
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
        public DefensePlayerHUD HUD => playerHUD;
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
        public string RoleName(RobotRole role)
        {
            foreach (var r in robots) if (r.stats.role == role) return r.displayName ?? role.ToString();
            return role.ToString();
        }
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
            // The 파이썬 tab picked in one stage opened the next one's editor on it (2026-12-05, '3스 디폴트가 파이썬으로 변경되는건지'): each stage starts on 블록.
            CodingGame.BlockCoding.CommandCodingPanel.ResetMode();
            var map=routes[0].Map;
            var bounds=MapArea(map);
            var tiles=MapTiles(map).ToArray();
            if(map&&map.hasBase&&core)core.position=map.CellPosition(map.baseCell);
            selectionCamera.SetArea(bounds); // the pan keeps the view over the map
#if UNITY_EDITOR
            var options = EditorOptions;
#else
            var options = new DefenseTestOptions { tutorial = TutorialDefault };
#endif
            // A cleared stage played again from the map: its battles without the lessons' guided steps, in every session made
            // for it (a restart and a wave retry alike; a retry with the lesson on would relaunch it and its steps could wipe code).
            if (FromStageMap && StageMap.StageProgress.GetState(selectedStage) == StageMap.StageState.Cleared)
            { options = options.Copy(); options.tutorial = false; }
            // 튜토리얼 필요 없어요 (the title's level 3): every battle without the lessons, as a cleared stage replayed.
            if (StageMap.StageProgress.Experience >= 3) { options = options.Copy(); options.tutorial = false; }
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
        public Camera BattleCamera => battleCamera;
        public void Restart()
        {
            if (!TutorialAllows("Battle.Restart") && !(Simulation != null && Simulation.Phase == BattlePhase.Defeat && TutorialAllows("Battle.ContinueCampaign"))) return;
            var setup = MakeSetup(campaign, stage);
            setup.PreviousStageRewards = FromStageMap;
            ResetSession(setup);
        }
        // A lost wave starts over as it began (robots, code, levels, core health; the coins as they are), so a defeat costs one wave, not the
        // stage. Every wave of every stage, lesson waves too (2026-12-05, '웨이브재시작은 시스템이야. 모든스테이지에 다 있어야해'):
        // the wave's lesson is not played again (TutorialDirector.SkipRetriedWave; '재시작에 대한 튜토리얼을 해줄필요는 없어').
        bool CheckpointRetryable => Simulation != null && Simulation.Checkpoint != null;
        public bool CanRetryWave => Simulation != null && Simulation.Phase == BattlePhase.Defeat && CheckpointRetryable;
        // The same retry taken while the wave runs or is paused (2026-12-02): the HUD's 웨이브 재시작 (WaveController, after
        // AskRestartWave's check since 2026-12-05; the pause menu's 이 웨이브 다시하기 went on 2026-12-04, leaving this the one).
        // It starts the wave over from where it began, on every wave, and only while the lesson under way lets the battle go on
        // (TutorialAllows, as a lost wave's retry asks).
        public bool CanRestartWave => Simulation != null && (Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused) && CheckpointRetryable && TutorialAllows("Battle.ContinueCampaign");
        // A won wave played again from its start, from its result (2026-12-04, '보상창 옆에 이 웨이브 다시하기 버튼도 있으면 좋을 거
        // 같아'; ResultView's button, beside the claim button in the card's bottom bar since the same day's '보상창 이렇게
        // 바꿔줘'). The same checkpoint: Start() took it as this wave began and nothing replaces it before the next Start(), so
        // on the result it is still this wave's (claiming leaves it too, but moves on to
        // the next wave, so only an unclaimed result offers this). The result's reward is never claimed: the new session's stock
        // is the checkpoint's (what this wave began with, robots and blocks), and
        // PendingDrops/PendingRobots go with the old session; winning again earns them again. Not while a lesson runs the result
        // (1-2, 1-4, 1-5 point at the claim button).
        // Only when the core lost health in this wave (2026-12-04, '보상창에서 이 웨이브 다시하기는 코어가 깎였을때만 나오게
        // 해줘'): the core now below the checkpoint's, what the wave began with; a wave won with the core whole offers none.
        // Never on 1-1 (2026-12-04, '1-1에도 보상창 이 웨이브 다시하기 없애줘'), lessons on or off: with them off (a cleared
        // stage 1 from the map, developer rights, F1's 튜토리얼 꺼짐) HasSequence no longer keeps it away.
        public bool CanReplayWave => Simulation != null && Simulation.Phase == BattlePhase.Reward && Simulation.Checkpoint != null &&
            Simulation.Checkpoint.Stage == Simulation.Setup.Stage && Simulation.Checkpoint.Wave == Simulation.WaveIndex &&
            Simulation.BaseHealth < Simulation.Checkpoint.BaseHealth && !(Simulation.Setup.Stage == 1 && Simulation.WaveIndex == 0) &&
            CheckpointRetryable && !(tutorial && tutorial.HasSequence) && TutorialAllows("Battle.ContinueCampaign");
        public void RetryWave()
        {
            if (!(CanRetryWave || CanRestartWave || CanReplayWave) || !TutorialAllows("Battle.ContinueCampaign")) return;
            var checkpoint = Simulation.Checkpoint;
            var setup = MakeSetup(campaign, stage);
            setup.InitialWave = checkpoint.Wave; setup.PreviousStageRewards = true;
            // Restored before the session is swapped (Restore no longer runs short of stock): a checkpoint that still cannot be
            // restored leaves the battle as it was, never a half-restored wave or the stage from its start.
            var restored = new DefenseSimulation(setup);
            try { restored.Restore(checkpoint); }
            catch (Exception error) when (error is ArgumentException || error is FormatException)
            {
                Trace("retry-failed " + error.Message);
                Tell("웨이브를 되돌리지 못했습니다."); return;
            }
            // The coins stay as they are now, not the wave start's (2026-12-04, '1-4W 에서 웨이브 다시 하기 하면은 코인이 이전 웨이브
            // 기준으로 되돌아감 이거 수정해야할꺼같음'): what this try earned is kept.
            restored.SetCoins(Simulation.Coins);
            if (tutorial) tutorial.SkipRetriedWave();
            ResetSession(setup, restored);
            if (waveEdits.Keys.Any(k => k.stage == stage && k.wave == checkpoint.Wave)) Simulation.SetWaveGroups(stage, checkpoint.Wave, Simulation.Setup.Waves[checkpoint.Wave]);
            foreach (var bot in Simulation.Robots) SpawnRobotView(bot);
            Tell($"WAVE {checkpoint.Wave + 1} 다시 도전 · 배치와 코드를 고친 뒤 전투를 시작하세요.");
            SyncViews(0); RefreshHUD();
        }
        // The HUD's 웨이브 재시작 asks first (2026-12-05, '웨이브 재시작 누르면 팝업으로 공격 준비 상태부터 다시 됩니다는 느낌으로
        // 작성해줘'), in the start check's card (ConfirmUI) with its own words. The words say what RetryWave does: back to the
        // preparation before 전투 시작, the robots where they stood, their levels and code, and the core's health as the wave
        // began (the checkpoint), the coins as they are now. While it is open the wave stands still as under the Esc menu
        // (MenuOpened: the wave paused, the lesson and the world's clock waiting), and 취소 or Esc lets it go on as it was.
        public void AskRestartWave()
        {
            if (!CanRestartWave) return;
            bool pausedWave = Simulation.Phase == BattlePhase.Running;
            MenuOpened(true, pausedWave);
            playerHUD.Confirm("웨이브 재시작",
                new[] { "공격 준비 상태부터 다시 시작해요.", "로봇 배치와 코드는 웨이브 시작 때로 돌아가요.", "코어 체력도 돌아오고, 모은 코인은 그대로예요." },
                "이번 웨이브를 처음부터 다시 시작할까요?", "다시 시작", "취소",
                () => { MenuOpened(false, pausedWave); RetryWave(); }, // as it was, then over (a failed retry leaves the wave running on)
                () => { if (this && isActiveAndEnabled) MenuOpened(false, pausedWave); }); // not as the scene goes (GameClock resumes on the next)
        }
        void ResetSession(BattleSetup setup, DefenseSimulation restored = null)
        {
            setup.Validate();
            inventoryUI.Close();
            codeEditor.Close(false);
            tutorial?.UnregisterRuntimeTarget(TutorialKeys.SelectedRobot, null);
            foreach (var view in robotViews.Values) DefenseViews.Discard(view);
            foreach (var view in enemyViews.Values) ReleaseEnemyView(view);
            foreach (var view in falling) ReleaseEnemyView(view);
            robotViews.Clear(); enemyViews.Clear(); falling.Clear();
            ClearDrops();
            projectileViews.Clear();
            hitEffects.Clear();
            Simulation = restored ?? new DefenseSimulation(setup);
            bossEntranceStarted = bossCameraRestored = false;
            bossEntranceUntil = bossCameraRestoreAt = 0;
            selectionCamera.Restore();
            selected = 0; BattleSpeed = 1; HidePlacement();
            rangeRing.Hide(); effectRing.Hide(); resultPanel.SetActive(false);
            StatusMessage = message.text = ""; // no standing hint
            RefreshHUD();
        }

        // The 전투 시작 button (the user, 2026-11-19; Space no longer starts it, 2026-12-04): robots or blocks left over ask
        // first. A tutorial step that guides the click starts directly (lessons leave blocks unused on purpose); free play in
        // a lesson asks too.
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
            UISound.Play("reward"); UISound.Play("coin", .7f);
            selected = 0; rangeRing.Hide(); ClearCombatVisuals();
            ClearDrops(); Tell(Simulation.Phase == BattlePhase.Victory ? Simulation.CanAdvanceStage ?
                "스테이지 완료 · 다음 스테이지로 진행하세요." : "모든 스테이지를 완료했습니다." :
                "보상을 수령했습니다. 로봇과 코드를 정비하고 다음 전투를 시작하세요."); RefreshHUD();
            Trace(InventoryLine());
            ReportTutorialAction("Battle.ClaimRewards", "TargetClicked", "RewardsClaimed");
            ReportTutorialAction("Battle.ContinueCampaign", "TargetClicked", "RewardsClaimed");
        }
        // The stage counts as won once its last wave ends (the reward card): the Esc menu can leave before the claim.
        // The stars are StageStars' (the claim leaves the core as it is).
        void RecordStageClear()
        {
            if (!FromStageMap || Simulation.Phase != BattlePhase.Reward || Simulation.WaveIndex + 1 != Simulation.Setup.Waves.Length) return;
            BestStarsBefore = StageMap.StageProgress.BestStars(stage);
            StageMap.StageProgress.RecordStars(stage, DefenseSimulation.Stars(Simulation.BaseHealth, Simulation.Setup.BaseHealth, Simulation.Setup.RulesConfig));
            StageMap.StageProgress.MarkCleared(stage);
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
        // The robot's Play button (play feedback 4): calls its function again once it has ended; a press while it runs does
        // nothing. The tutorial knows the button by the robot's place in id order, like Robot.Unit.
        public void PlayRobot(int id)
        {
            string key = TutorialKeys.Play(TutorialWatcher.RobotIndex(Simulation, id));
            if (!TutorialAllows(key)) { if (tutorial) tutorial.NudgeBlocked(); return; }
            if (!Simulation.Invoke(id)) return;
            UISound.Play("click"); ReportTutorialAction(key, TutorialSignals.TargetClicked);
        }
        // The Esc menu: it opens at any time, the tutorial included. Its pause is not the player's pause button, so the tutorial
        // neither gates nor counts it; the tutorial and the battle's sounds wait while it is open.
        public void ToggleMenu() => playerHUD.ToggleMenu();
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
            ShowMoved(true); palette = index; selected = 0; moving = 0;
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
        // 이동: the robot is lifted off the map into placement mode, only its hologram and range ring following the cursor
        // (2026-12-04, '이동 누르면 이전로봇 사라지고 홀로그램을 변하게. 취소되면 원래위치로'); a click on a spot that fits moves it
        // there as it is, its old spot included, and right-click or Esc puts it back where it stood. Gated like recall.
        public void MoveSelected()
        {
            if (!TutorialAllows("Battle.Move")) return;
            if (!Simulation.CanPrepare) return;
            if (!Simulation.RecallUnlocked) { Tell(DefenseSimulation.MoveLocked); return; }
            var bot = Simulation.FindRobot(selected);
            if (bot == null) return;
            codeEditor.Close(); palette = -1; moving = bot.Id; ShowMoved(false);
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
            // A placement press (placePress) goes stale on a new press, with no mouse, or once the button is up without this
            // frame's release: one that moved a dialogue on, took a card or came while help was open never places. Read off
            // Mouse.current, as the mouse below is null while a dialogue or the start check takes the input.
            var pointer = Mouse.current;
            if (pointer == null || pointer.leftButton.wasPressedThisFrame || (!pointer.leftButton.isPressed && !pointer.leftButton.wasReleasedThisFrame))
                placePress = false;
            else if (placePress && (pointer.position.ReadValue() - placePressAt).sqrMagnitude >= DefenseSelectionCamera.DragPixels * DefenseSelectionCamera.DragPixels)
                placePressMoved = true; // a drag that comes back has still panned
            if (Simulation == null || HelpOpen) return;
            // The start check takes all input: Esc answers 아니요, and nothing reaches the map or the menu behind it.
            bool confirming = playerHUD.ConfirmOpen;
            if (confirming && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) playerHUD.CloseConfirm();
            bool dialogueInput = confirming || (tutorial && tutorial.DialogueInputCaptured);
            var mouse = dialogueInput ? null : Mouse.current; var keyboard = dialogueInput ? null : Keyboard.current;
            bool tutorialActive = TutorialBlocksInput;
            // F1 works in a tutorial too (its dialogue-id jump is for the tutorial); the tutorial does not gate it.
            if (DeveloperTools && keyboard != null && keyboard.f1Key.wasPressedThisFrame) SetDeveloperMode(!DeveloperMode);
            // Tab no longer opens the inventory (the user, 2026-12-04): no key or button opens it now.
            if (!tutorialActive && keyboard != null && !DeveloperMode && !codeEditor.IsOpen && !inventoryUI.IsOpen)
            {
                // Space pauses and resumes a wave only; it no longer starts the battle, and does nothing outside a wave
                // (the user, 2026-12-04: "스페이스바 누르면 전투 시작되는 거 빼줘"). The 전투 시작 button starts it.
                if (keyboard.spaceKey.wasPressedThisFrame && !playerHUD.MenuOpen &&
                    (Simulation.Phase == BattlePhase.Running || Simulation.Phase == BattlePhase.Paused)) TogglePause();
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
                        // Over another robot the hologram stays and shows red (PlacementError: 다른 로봇과 겹칩니다); the pointer no
                        // longer hides it or selects that robot (2026-12-05, '겹치는 조건검사 없애. 빨간색으로 보일테니까').
                        var spot = new Point(point.x, point.z); var bot = Simulation.FindRobot(moving);
                        string error = bot != null ? Simulation.MoveError(bot.Id, spot) : Simulation.PlacementError(robots[palette].stats, spot);
                        bool tutorialAllowed = !tutorial || tutorial.AllowsWorldPoint(point);
                        rangeRing.Show(point, bot != null ? bot.Range : robots[palette].stats.range, error == null ? RangeColor : new Color(.55f,.55f,.58f));
                        hologram.Show(robots[bot != null ? bot.DefinitionIndex : palette].prefab, actorsRoot.parent, point, battleCamera.transform.position, error == null);
                        // The press only arms the click (placePress, placed on its release below); dragged, it pans.
                        if (mouse.leftButton.wasPressedThisFrame && tutorialAllowed)
                        {
                            placePress = true; placePressAt = mouse.position.ReadValue(); placePressMoved = false;
                            placePressPans = CameraInput().drag;
                            if (placePressPans) selectionCamera.GrabGround();
                        }
                    }
                    else if (mouse.leftButton.wasPressedThisFrame)
                    {
                        var bot = RobotUnder(mouse.position.ReadValue());
                        if (bot != null && (!tutorial || tutorial.AllowsWorldPoint(DefenseViews.World(bot.Position)))) SelectRobot(bot.Id);
                        else if (!tutorialActive) { selected = 0; rangeRing.Hide(); if (bot == null) selectionCamera.GrabGround(); }
                    }
                }
                else if (Placing) { hologram.Hide(); rangeRing.Hide(); }
                // The placement press's release, over UI or not: it places where the button comes up if it stayed a click (a
                // lesson's camera cannot pan, so any press there does), the placement is still on and the spot is off UI.
                if (placePress && mouse.leftButton.wasReleasedThisFrame)
                {
                    placePress = false;
                    var up = mouse.position.ReadValue();
                    if ((!placePressMoved || !placePressPans) && Placing && !eventSystem.IsPointerOverGameObject() &&
                        PointerPosition(up, out var released) && (!tutorial || tutorial.AllowsWorldPoint(released)))
                    { if (moving != 0) MoveRobot(released); else PlaceRobot(palette, released); }
                }
            }
            double previous = Simulation.Time;
            // The entrance runs on GameClock, which stands still behind the Esc menu.
            if (bossEntranceStarted && !bossCameraRestored && GameClock.Now >= bossCameraRestoreAt)
            { selectionCamera.Restore(DefenseSelectionCamera.ShotBackSeconds); bossCameraRestored = true; }
            if (!bossEntranceStarted || GameClock.Now >= bossEntranceUntil)
                Simulation.Advance(UnityEngine.Time.deltaTime * Pace);
            float elapsed = (float)(Simulation.Time - previous);
            SyncViews(elapsed);
            SyncTutorialTargets();
            hitEffects.Tick(EffectStep(elapsed));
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
                if (evt.Kind == "wave-completed") RecordStageClear();
            }
            Simulation.Events.Clear();
            sounds.Follow(Simulation);
            if (Simulation.Phase != BattlePhase.Running && Simulation.Phase != BattlePhase.Paused) ClearCombatVisuals();
            var current = Simulation.FindRobot(selected);
            // A tutorial highlight (Robot.Range.N) shows that robot's range glowing, selected or not.
            RobotState lit = null;
            if (tutorial && tutorial.IsActive)
            {
                var bots = TutorialWatcher.OrderedRobots(Simulation);
                for (int i = 0; i < bots.Count && lit == null; i++) if (tutorial.Highlighted(TutorialKeys.Range(i))) lit = bots[i];
            }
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
            Tell(move ? "이동 취소 · 로봇이 원래 자리로 돌아갔습니다." : "배치 취소 · 설치한 로봇을 클릭하면 상세 정보를 볼 수 있습니다.");
        }
        void HidePlacement() { ShowMoved(true); palette = -1; moving = 0; placePress = false; hologram.Hide(); }
        // The robot being moved, off the map while it is (only the hologram shows) and back once moving ends.
        void ShowMoved(bool shown) { if (moving != 0 && robotViews.TryGetValue(moving, out var view) && view) view.gameObject.SetActive(shown); }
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
        // The robot whose body (a capsule from the ground to its head, seen on screen) is under the pointer, nearest first.
        RobotState RobotUnder(Vector2 screen)
        {
            RobotState best = null; float bestDistance = float.MaxValue;
            foreach (var bot in Simulation.Robots)
            {
                if (bot.Id == moving) continue; // lifted off the map: its old spot is free to put it back on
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
            foreach (var id in goneIds)
            {
                var gone = enemyViews[id]; gone.Die(); enemyViews.Remove(id);
                // Killed (not leaked): a pooled single body tips over first (DefenseActorView.Falling), off the enemy views already.
                if (Simulation.Options.hitEffects && gone.Falls && enemyPrefab.ContainsKey(gone) && Killed(id)) falling.Add(gone); else ReleaseEnemyView(gone);
            }
            float step = EffectStep(elapsed);
            for (int i = falling.Count - 1; i >= 0; i--)
                if (!falling[i] || !falling[i].Falling(step, battleCamera.transform.rotation)) { if (falling[i]) ReleaseEnemyView(falling[i]); falling.RemoveAt(i); }
            foreach (var bot in Simulation.Robots)
            {
                // A robot placed straight into the simulation (dev tools, tests) has no view; skip it instead of throwing every frame.
                if (!robotViews.TryGetValue(bot.Id, out var view)) continue;
                view.SyncRobot(bot, Simulation.Time, DefenseViews.World(bot.Position), battleCamera.transform.rotation); view.TickVisual(elapsed); view.SetPace(pace);
                if (bot.Spec.role == RobotRole.Tank) view.ShowTank(Simulation, bot, battleCamera);
            }
            foreach (var enemy in Simulation.Enemies)
            {
                if (!enemyViews.TryGetValue(enemy.Id, out var view))
                {
                    var definition = enemies[enemy.DefinitionIndex];
                    view = TakeEnemyView(DefenseSimulation.Rides(enemy) && definition.nodePrefab ? definition.nodePrefab : enemy.Boss ? BossLook(definition) : definition.prefab, DefenseViews.World(enemy.Position), !enemy.Boss && enemy.Node == null);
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
                            if (aura.Pod) ahead = ClearOfGate(enemy, view, aura, ahead);
                            BeginBossEntrance(aura, DefenseViews.World(enemy.Position), ahead);
                            Tell("보스 출현! · 작은 오류 코드를 모두 막아 낸 뒤 강력한 오류 코드가 등장했습니다.");
                            BossWarning.Play();
                        }
                    }
                    enemyViews.Add(enemy.Id, view);
                }
                view.SyncEnemy(enemy, Simulation.Time, DefenseViews.World(enemy.Position), battleCamera.transform.rotation);
                var taunter = Taunter(enemy);
                view.ShowTaunt(taunter != null ? DefenseViews.World(taunter.Position) : (Vector3?)null, Simulation.Time, battleCamera.transform.rotation, enemy.Chain == null && enemy.Node == null);
                if (enemy.Boss && BossEntering) view.StandStill(); // it roars standing, not walking on the spot
                if (view.FollowsRoute) { var road = WorldRoute(enemy.RouteIndex); view.FollowRoute(road.points, road.length - Simulation.RemainingPath(enemy)); }
                // The pod boss's clip waits at its first frame until its drop (DefenseBossAura.Held).
                view.TickVisual(elapsed); view.SetPace(enemy.Boss && view.TryGetComponent(out DefenseBossAura entering) && entering.Held ? 0 : pace);
                view.ShowHealth(enemy, battleCamera.transform.rotation);
            }
            bool boss = false; foreach (var e in Simulation.Enemies) boss |= e.Active && e.Boss;
            if (boss != bossMusic) GameFlow.PlayMusic((bossMusic = boss) ? "boss" : "battle");
        }
        // The boss's entrance, standing at feet (2026-12-02; grander and seen from further off, 2026-12-03: '보스 등장 애니메이션인데
        // 조금 더 웅장하면 좋을 거 같아', '조금 떨어진 상태에서 애니메이션을 적용 시켜'). The battle holds until the aura's EntranceEnd.
        // The camera frames the boss from about the player's own view, the map round it, clear of the props in front of it and
        // of the WARNING band (DefenseSelectionCamera.FocusBoss, ShotParts, ShotFloor) and comes back at CameraBackAt; the effects and a rumble build up at the spawn (DefenseBattleFx.BossBuildUp) until the boss drops
        // in; its landing slams (rings, dust, a thud, the lens kicked) and its roar rolls out (a ring, a red pulse, the layered
        // roar, the lens kicked harder), on DefenseBossAura's beats. Where the shot holds the boss (low under the band, or at the
        // middle) and where the title goes are DefenseBossWarning.Look's (2026-12-04); the beats are the same for every look. The
        // default 가운데 띠 lays the band across the screen's middle and shoots the boss big from low down, the band over its legs
        // (the same day: '경고 표시 가운데로 오게해줘', '보스 등장 애니메이션 너무 하이앵글이야'). road: which way its road goes on from
        // its feet; that shot looks from the side the road goes to, as on stage 1 (the same day: '2스테이지 보스도 1스테이지 보스처럼
        // 카메라 회전 다시 하도록 해줘').
        // The pod boss lands clear of the spawn gate (2026-12-05, '보스애니메이션이 스폰장소랑 안겹치게 만들어. 문제 걸리네'): its shell,
        // open on the floor round its feet (DefenseBossAura.Footprint, its front down its road), lay through the gate. It goes on
        // down its road a step at a time until that would not touch the gate's models. Returns the way its road goes on from there.
        Vector3 ClearOfGate(EnemyState enemy, DefenseActorView view, DefenseBossAura aura, Vector3 ahead)
        {
            if (!(errorGate && StandingParts(errorGate, out var box))) return ahead;
            var road = Simulation.Setup.Routes[enemy.RouteIndex].Points;
            for (int step = 0; step < 150 && Touches(box, DefenseViews.World(enemy.Position), ahead, aura.Footprint); step++)
            {
                Simulation.PutAhead(enemy, .1f);
                ahead = DefenseViews.World(road[Math.Min(enemy.NextPoint, road.Length - 1)]) - DefenseViews.World(enemy.Position); ahead.y = 0;
            }
            view.transform.position = DefenseViews.World(enemy.Position);
            if (ahead.sqrMagnitude > 1e-6f) view.transform.rotation = Quaternion.LookRotation(ahead);
            return ahead;
        }
        // The gate's posts, panels and lintel, not its floor plate: the open shell lies flat (.3 high) and may cover that 10 cm
        // plate, so the boss lands just short of the posts (2026-12-05, '2스 보스배치가 문에서 너무 멀리 떨어져있어. 모델링
        // 안겹칠정도로만 문에서 떨어트려': the whole gate's box, plate and all, held it a cell further off).
        static bool StandingParts(Transform gate, out Bounds box)
        {
            box = default; bool any = false; float floor = gate.position.y + .1f;
            foreach (var filter in gate.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                if (!mesh.isReadable) // no vertices to read: the part whole
                {
                    var whole = filter.GetComponent<Renderer>().bounds;
                    if (any) box.Encapsulate(whole); else { box = whole; any = true; }
                    continue;
                }
                var toWorld = filter.transform.localToWorldMatrix;
                foreach (var corner in mesh.vertices)
                {
                    var p = toWorld.MultiplyPoint3x4(corner);
                    if (p.y < floor) continue;
                    if (any) box.Encapsulate(p); else { box = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            return any;
        }
        // Whether the box (the gate) on the floor meets the rect round feet, in the frame of one facing ahead (x right, y front).
        static bool Touches(Bounds box, Vector3 feet, Vector3 ahead, Rect floor)
        {
            var into = Quaternion.Inverse(Quaternion.LookRotation(ahead.sqrMagnitude > 1e-6f ? ahead : Vector3.forward));
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (float x in new[] { box.min.x, box.max.x }) foreach (float z in new[] { box.min.z, box.max.z })
            {
                var p = into * new Vector3(x - feet.x, 0, z - feet.z);
                x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z);
            }
            return x0 < floor.xMax && x1 > floor.xMin && z0 < floor.yMax && z1 > floor.yMin;
        }
        void BeginBossEntrance(DefenseBossAura aura, Vector3 feet, Vector3 road)
        {
            // Stage 2 (2026-12-05, '2스 보스등장에서 길기준 정면보고 등장하게 만들어. 카메라가 보스에게 맞춰야해'): the boss faces down its
            // road the whole time (no turn to the camera and back), and the camera comes to it: it frames the boss from in front.
            // Stage 3 the same (2026-12-05, '3스 보스도 2스랑 똑같이 길기준 정면 보는거랑 카메라구도도 따라해').
            bool alongRoad = stage == 2 || stage == 3;
            aura.Entrance = true; aura.Viewer = alongRoad ? null : battleCamera.transform;
            aura.Landed = (at, height) => { fx.BossLanded(at, height); selectionCamera.Punch(2.5f); PlaySound("boss-slam"); };
            aura.Roared = (at, height) => { fx.BossRoared(at, height); selectionCamera.Punch(5); PlaySound("boss-roar"); };
            bossEntranceStarted = true; bossCameraRestored = false;
            bossCameraRestoreAt = GameClock.Now + aura.CameraBack;
            bossEntranceUntil = GameClock.Now + aura.EntranceEnd;
            selectionCamera.FocusBoss(feet, aura.Height, aura.Radius, ShotParts(routes[0].Map, DefenseBossWarning.LowShot), ShotFloor(routes[0].Map), road, alongRoad);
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
            RefreshDeveloperPanel(ended);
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

using System.Collections;
using System.Linq;
using CodingGame.Art.StageSelection;
using CodingGame.Defense;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace CodingGame.StageMap
{
    // The stage map's model and world: the islands and their states, the camera, the unlock cinematic, entering a stage.
    // Its UI is modules (UI/Modules/StageMap, MVC 2026-11-29) under Stage.unity's StageMapCanvas, each a controller that
    // reads Current and drives its view: StageCardsUI, StageLocksUI, StageSealsUI, StageHintUI, StageDevUI, StageGuideUI.
    // The map knows none of them, so a module switched off is simply not there.
    [DisallowMultipleComponent]
    public sealed class StageMapController : MonoBehaviour
    {
        StageNode[] nodes;
        Camera mapCamera;
        StageCameraController cameraController;
        UI.EscMenuController menu; // the scene's EscMenuUI module (none if it is switched off or missing)
        public const string GuideSpeaker = "디버"; // 디버 talks in the battle's dialogue box (11차 116), StageGuideUI on the map
        bool entering, unlocking; // entering: a stage was chosen, the camera flies there and the scene fades
        const float LockedHoverPitch = .78f, LockedHoverVolume = .8f; // a locked island's hover: about four semitones down, 0.8x as loud
        float enteredAt;
        StageNode recommendedStage, hovered;
        string guideMessage = "지켜 낸 구역에도 언제든 다시 갈 수 있어. 섬을 눌러 봐!";
        StageIslandView[] islands;
        readonly System.Collections.Generic.Dictionary<StageNode, StageGlitchVisual> bridges = new System.Collections.Generic.Dictionary<StageNode, StageGlitchVisual>();
        // The map of the loaded Stage scene; none elsewhere (UI.unity), where the modules keep what their prefabs show.
        public static StageMapController Current { get; private set; }
        public StageNode[] Nodes => nodes;
        public StageIslandView[] Islands => islands; // per node, null where an island has no art view
        public StageNode RecommendedStage => recommendedStage;
        public string GuideMessage => guideMessage;
        public bool IsUnlocking => unlocking;
        public bool Entering => entering;
        public float EnteredAt => enteredAt;
        // The island the unlock cinematic shows (the cleared one, then the one it opens); null outside it.
        public StageNode Spotlight { get; private set; }
        // The selection UI (cards, pointer) steps aside: a stage was chosen, the cinematic runs or the camera moves.
        public bool Quiet => entering || unlocking || cameraController.IsMoving;
        // Goes up each time the islands' states are refreshed.
        public int Version { get; private set; }
        public Vector3 ToScreen(Vector3 world) => mapCamera.WorldToScreenPoint(world);
        // A world point on a UI rect that fills its canvas (a module's root), in the rect's units.
        public Vector2 OnCanvas(RectTransform area, Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, ToScreen(world), null, out var point);
            return point;
        }
        void OnDestroy() { if (Current == this) Current = null; }

        public void Configure(StageNode[] stageNodes, Camera camera)
        {
            nodes = stageNodes; mapCamera = camera;
            islands = nodes.Select(node => node.GetComponent<StageIslandView>()).ToArray();
            var cameraData=camera.GetUniversalAdditionalCameraData();
            // No forced SMAA: it came in when the pipeline had no MSAA; the graphics option's MSAA decides now, "끔" included.
            cameraData.antialiasing=AntialiasingMode.None;
            cameraData.renderPostProcessing=true;
            cameraController = gameObject.AddComponent<StageCameraController>();
            cameraController.Configure(camera, nodes);
            Current = this;
            menu = FindFirstObjectByType<UI.EscMenuController>();
            // The bridge out of each island has the code error too until that island compiles; the unlock's energy fixes it.
            camera.gameObject.AddComponent<StageTextGlitch>();
            var walkways = GameObject.Find("Connecting Circuit Walkways");
            foreach (var node in nodes)
            {
                var next = nodes.FirstOrDefault(n => n.Number == node.Number + 1);
                var bridge = walkways && next ? walkways.transform.Find($"Bridge {node.Number} to {next.Number}") : null;
                if (!bridge) continue;
                var glitch = bridge.gameObject.AddComponent<StageGlitchVisual>();
                glitch.Build(bridge.GetComponentsInChildren<Renderer>(), false);
                bridges[node] = glitch;
            }
            RefreshNodes();
            PlayPendingUnlock();
        }

        void Update()
        {
            // Esc opens and closes the menu (not once a stage is chosen or during an unlock); while it is open the map waits.
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !entering && !unlocking && menu) menu.Toggle();
            bool busy = entering || unlocking || cameraController.IsMoving || (menu && menu.IsOpen);
            Mouse mouse = Mouse.current;
            StageNode over = null;
            // Native Canvas buttons handle cards. Only unobstructed map points raycast into the world.
            if (!busy && mouse != null && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject()) &&
                Physics.Raycast(mapCamera.ScreenPointToRay(mouse.position.ReadValue()), out RaycastHit hit))
                over = hit.collider.GetComponentInParent<StageNode>();
            if (over != hovered)
            {
                hovered = over;
                // A locked island's hover lower and a little softer, so it already sounds shut (2026-12-03, '잠겨져있는 맵 위에
                // 커서를 올리면 소리가 조금 더 낮게 나오게 해줘'); an open or cleared one as before.
                bool locked = over && over.State == StageState.Locked;
                if (over) UISound.Play("hover", locked ? .6f * LockedHoverVolume : .6f, false, locked ? LockedHoverPitch : 1);
                for (int i = 0; i < nodes.Length; i++) if (islands[i]) islands[i].SetHovered(nodes[i] == over);
            }
            if (busy) return;
            // Developer mode only (opened on the title); not while the F1·F2 windows are up, whose boxes take typing.
            if (GameFlow.Developer && keyboard != null && !DefenseDevWindow.Open)
            {
                if (keyboard.zKey.wasPressedThisFrame) { DeveloperClear(); return; }
                if (keyboard.qKey.wasPressedThisFrame) { DeveloperReset(); return; }
            }
            if (over && mouse.leftButton.wasPressedThisFrame) Enter(over);
        }

        // An island chosen (clicked, or its card): a locked one shakes, an open one is entered.
        public void Enter(StageNode node)
        {
            if (entering || unlocking || cameraController.IsMoving) return;
            if (node.State == StageState.Locked)
            {
                node.LockVisual.Reject();
                UISound.Play("deny");
                return;
            }
            UISound.Play("stage-select");
            StageProgress.SelectedStage = node.Number;
            entering = true; enteredAt = GameClock.Now;
            cameraController.Focus(node.transform);
            GameFlow.LoadScene(GameFlow.DefenseScene, StageCameraController.Duration);
        }

        void DeveloperClear()
        {
            if (entering || unlocking) return;
            StageNode target = nodes.FirstOrDefault(node => node.State == StageState.Available);
            if (target == null) return;
            StageProgress.MarkClearedForPreview(target.Number);
            RefreshNodes();
            PlayPendingUnlock();
        }

        void DeveloperReset()
        {
            if (entering || unlocking) return;
            StageProgress.ResetAll(nodes.Length);
            RefreshNodes();
        }

        void RefreshNodes()
        {
            recommendedStage = null;
            foreach (var node in nodes)
            {
                node.Refresh();
                if (bridges.TryGetValue(node, out var bridge)) bridge.SetStrength(node.State == StageState.Cleared ? 0 : 1);
                if (node.State == StageState.Available && (!recommendedStage || node.Number < recommendedStage.Number)) recommendedStage = node;
            }
            guideMessage = recommendedStage ? Attack(recommendedStage.Number) :
                nodes.Any(node => StageProgress.BestStars(node.Number) < 3) ? Revisit : AllStars;
            Version++;
        }

        static string Attack(int stage) => $"오류 코드가 {StageProgress.Title(stage)}에 몰려오고 있어! 빛나는 섬을 눌러 줘!";
        const string Revisit = "다녀온 구역에 다시 가 볼까? 코어를 더 많이 지키면 별이 늘어나!", AllStars = "모든 구역에서 별 세 개! 이번엔 다른 코드로 막아 볼래?";
        // Every line 디버 can say on the map, for the voice recorder (GuideVoice records them with the lessons' lines).
        public static string[] GuideLines => new[] { Attack(1), Attack(2), Attack(3), Attack(4), Revisit, AllStars };

        bool PlayPendingUnlock()
        {
            int number = StageProgress.ConsumePendingUnlock();
            int purified = StageProgress.ConsumePendingPurification();
            var target = nodes.FirstOrDefault(n => n.Number == number && n.State == StageState.Available);
            var source = nodes.FirstOrDefault(n => n.Number == (purified>0?purified:number-1) && n.State==StageState.Cleared);
            if (!source) return false;
            StartCoroutine(UnlockRoute(source,target));
            return true;
        }

        IEnumerator UnlockRoute(StageNode source, StageNode target)
        {
            unlocking = true;
            Spotlight=source;
            var sourceIsland=source.GetComponent<StageIslandView>();
            if(sourceIsland)sourceIsland.BeginPurification();
            source.PurificationVisual.Begin();
            if(target)target.LockVisual.SetLocked(true);
            var island = target?target.GetComponent<StageIslandView>():null;
            if(island) island.RefreshState(StageState.Locked);
            bridges.TryGetValue(source,out var bridge);
            if(bridge)bridge.SetStrength(1);
            yield return new WaitForSecondsRealtime(.4f);
            cameraController.ShowPurificationIsland(source);
            yield return new WaitForSecondsRealtime(.9f);
            cameraController.RiseOverPurification(source);
            for(float elapsed=0;elapsed<1.25f;elapsed+=GameClock.Delta)
            {
                float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/1.25f));
                if(sourceIsland)sourceIsland.Purify(t);
                source.PurificationVisual.SetProgress(t);
                yield return null;
            }
            if(sourceIsland)sourceIsland.Purify(1);source.PurificationVisual.SetProgress(1);
            yield return new WaitForSecondsRealtime(.35f);
            if(!target)
            {
                cameraController.RestoreOverview();yield return new WaitForSecondsRealtime(1.1f);
                unlocking=false;Spotlight=null;RefreshNodes();yield break;
            }
            Spotlight=target;
            cameraController.ShowUnlockRoute(source,target);
            yield return new WaitForSecondsRealtime(.85f);
            var effectRoot = new GameObject("Stage unlock journey");
            effectRoot.transform.SetParent(transform,false);
            var effect = effectRoot.AddComponent<StageUnlockEffect>(); effect.Configure(source,target);
            bool approaching = false;
            for(float elapsed=0;elapsed<1.5f;elapsed+=GameClock.Delta)
            {
                float t = Mathf.Clamp01(elapsed/1.5f);
                effect.Show(Mathf.SmoothStep(0,1,t));
                if(bridge)bridge.SetStrength(1-Mathf.SmoothStep(0,1,t));
                if(t>.15f&&!approaching)cameraController.FollowUnlockPulse(effect.HeadPosition);
                if(!approaching && t>.68f) { approaching=true; cameraController.ShowUnlockIsland(target); }
                yield return null;
            }
            effect.Show(1); effect.Burst();
            for(float elapsed=0;elapsed<1f;elapsed+=GameClock.Delta)
            {
                float t=Mathf.Clamp01(elapsed);
                target.LockVisual.Release(t);
                if(t>.45f && island) island.RefreshState(StageState.Available);
                yield return null;
            }
            target.Refresh();
            cameraController.ShowOpenedIsland(target);
            yield return new WaitForSecondsRealtime(.7f);
            cameraController.RestoreOverview();
            yield return new WaitForSecondsRealtime(1.1f);
            Destroy(effectRoot);
            unlocking=false; Spotlight=null; RefreshNodes();
        }
    }
}

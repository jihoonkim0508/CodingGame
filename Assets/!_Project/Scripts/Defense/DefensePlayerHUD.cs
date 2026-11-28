using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    public sealed partial class DefensePlayerHUD : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] GameObject canvasRoot, rewardPanel;
        [SerializeField, Tooltip("튜토리얼 보상 집중(Battle.RewardPanel) 영역: 보상 카드 위쪽부터 '잔여 적' 줄 바로 아래까지")] RectTransform rewardFocus;
        [SerializeField, Tooltip("상단 바 왼쪽: 스테이지-웨이브와 섬 이름")] TMP_Text brand;
        [SerializeField] TMP_Text counters, guide, inventory, notice, pauseLabel, speedLabel, rewardTitle, rewardItems, claimLabel;
        [SerializeField] Button startButton, pauseButton, speedButton, claimButton;
        [SerializeField] GameObject combatControls;
        [SerializeField] GameObject[] enemyCards = Array.Empty<GameObject>();
        [SerializeField] TMP_Text[] enemyCounts = Array.Empty<TMP_Text>();
        [SerializeField] Button[] robotButtons = Array.Empty<Button>();
        [SerializeField] TMP_Text[] robotLabels = Array.Empty<TMP_Text>();
        [SerializeField] TMP_Text upcoming;
        [SerializeField] GameObject upcomingTab;
        [SerializeField] TMP_Text waveCounter, enemyCounter, timeCounter, coinCounter;
        [SerializeField] ScrollRect rewardScroll;
        [SerializeField] CanvasGroup placementToast;
        [SerializeField] TMP_Text placementToastText;
        [SerializeField] Camera battleCamera;
        [SerializeField] RectTransform robotActions;
        [SerializeField] Button upgradeRobotButton, developRobotButton, recallRobotButton;
        Button moveRobotButton;
        [SerializeField] TMP_Text upgradeRobotLabel;
        RawImage[] enemyImages;
        DefenseHoverInfo[] enemyHovers;
        int[] cardDefinitions, cardCounts, shownCardCounts;
        bool[] cardBosses; bool bossSeen; // a boss group is its own card even when it shares its minions' definition
        EnemySpec[] cardSpecs;
        Button[] upperRobotButtons;
        Coroutine placementFeedback;
        Vector2 toastPosition;
        RectTransform goalRect;
        RectTransform[] nextWaveParts = Array.Empty<RectTransform>(), combatParts = Array.Empty<RectTransform>(), infoParts = Array.Empty<RectTransform>();
        Vector2[] upcomingPositions = Array.Empty<Vector2>(), combatPositions = Array.Empty<Vector2>(), infoPositions = Array.Empty<Vector2>(); bool upcomingLowered;
        // Moves the next-wave tab and cards, and on the right the pause/speed buttons, just below the goal bar (by the bar's
        // resting place, so its gentle bob does not shake them). Each group drops as one by what it needs. The i stays in its
        // place beside them unless the bar, as wide as its line (FitGoal), reaches over it (2026-11-28: it dropped every time).
        void LowerUpcoming(bool lower)
        {
            upcomingLowered = lower;
            Lower(nextWaveParts, upcomingPositions, lower);
            Lower(combatParts, combatPositions, lower);
            Lower(infoParts, infoPositions, lower, true);
        }
        void Lower(RectTransform[] parts, Vector2[] positions, bool lower, bool onlyUnder = false)
        {
            for (int i = 0; i < parts.Length; i++) parts[i].anchoredPosition = positions[i];
            if (!lower || parts.Length == 0) return;
            var bar = new Vector3[4]; var tab = new Vector3[4];
            var at = goalRect.anchoredPosition; goalRect.anchoredPosition = goalPosition;
            goalRect.GetWorldCorners(bar); goalRect.anchoredPosition = at;
            float top = float.MinValue, gap = 8 * parts[0].lossyScale.x; bool under = !onlyUnder;
            foreach (var r in parts) { r.GetWorldCorners(tab); top = Mathf.Max(top, tab[1].y); under |= tab[2].x > bar[0].x - gap && tab[0].x < bar[2].x + gap; }
            if (!under) return;
            float drop = Mathf.Max(0, top - bar[0].y + 8 * parts[0].lossyScale.y) / parts[0].lossyScale.y;
            for (int i = 0; i < parts.Length; i++) parts[i].anchoredPosition = positions[i] + Vector2.down * drop;
        }
        Image goalBackground;
        Vector2 goalPosition;
        Vector3 goalScale;
        Color goalColor;
        float goalAnimationStart;
        BattlePhase shownRewardPhase;
        int shownRewardWave = -1, shownRewardStage = -1;
        void Start()
        {
            if (!battleCamera || !robotActions || !upgradeRobotButton || !developRobotButton || !recallRobotButton || !upgradeRobotLabel || !placementToast || !placementToastText || !battle || !rewardScroll || !combatControls || enemyCards.Length != 3 || enemyCounts.Length != 3 || enemyCards.Any(x => !x) || enemyCounts.Any(x => !x) ||
                !upcoming || !brand || !canvasRoot || !rewardPanel || !counters || !guide || !inventory || !notice || !pauseLabel || !speedLabel ||
                !rewardTitle || !rewardItems || !claimLabel || !startButton || !pauseButton || !speedButton || !claimButton ||
                robotLabels.Length != Rules.RoleCount || robotLabels.Any(t => !t) || robotButtons.Length != Rules.RoleCount || robotButtons.Any(b => !b)) throw new InvalidOperationException("DefensePlayerHUD Inspector 참조를 연결하세요.");
            startButton.onClick.AddListener(battle.RequestStartBattle);
            pauseButton.onClick.AddListener(battle.TogglePause); speedButton.onClick.AddListener(battle.ToggleSpeed);
            // The speed button's "F" key hint reads 2 sizes under the "3x" label, bold, set here so the scene stays as it is.
            if (speedButton.transform.Find("Shortcut") is RectTransform shortcutRect && shortcutRect.GetComponent<TMP_Text>() is TMP_Text shortcut)
            {
                shortcut.fontSize = (speedLabel.enableAutoSizing ? speedLabel.fontSizeMax : speedLabel.fontSize) - 2; shortcut.fontStyle |= FontStyles.Bold;
                shortcutRect.sizeDelta = new Vector2(20, 26);
            }
            // No wave time limit (the user, 2026-11-19): the header's 시간 stat goes, and 웨이브 and 남은 적 move one slot right
            // to close the gap before 코인. Set here so the scene stays as it is.
            if (timeCounter && waveCounter && enemyCounter)
            {
                var timeStat = (RectTransform)timeCounter.transform.parent; var enemyStat = (RectTransform)enemyCounter.transform.parent;
                var step = new Vector2(timeStat.anchoredPosition.x - enemyStat.anchoredPosition.x, 0);
                timeStat.gameObject.SetActive(false);
                enemyStat.anchoredPosition += step; ((RectTransform)waveCounter.transform.parent).anchoredPosition += step;
            }
            claimButton.onClick.AddListener(battle.ContinueCampaign);
            upgradeRobotButton.onClick.AddListener(battle.UpgradeSelected);
            developRobotButton.onClick.AddListener(battle.DevelopSelected);
            recallRobotButton.onClick.AddListener(battle.RemoveSelected);
            // 이동 (the user, 2026-11-19): a copy of 회수 built here so the scene stays as it is; the bottom row holds 이동 on the
            // left and 회수 on the right, under 레벨업 and 개발.
            moveRobotButton = Instantiate(recallRobotButton, recallRobotButton.transform.parent);
            moveRobotButton.name = "Move"; moveRobotButton.onClick = new Button.ButtonClickedEvent();
            moveRobotButton.onClick.AddListener(battle.MoveSelected);
            if (moveRobotButton.transform.Find("Label")?.GetComponent<TMP_Text>() is TMP_Text moveLabel) moveLabel.text = "이동";
            if (moveRobotButton.transform.Find("Icon")?.GetComponent<Image>() is Image moveIcon && Resources.Load<Sprite>("UI/ui_move") is Sprite moveSprite) moveIcon.sprite = moveSprite;
            if (!baked) Bake(battle.RobotDefinitions);
            toastPosition = ((RectTransform)placementToast.transform).anchoredPosition;
            placementToast.alpha = 0;
            goalRect = (RectTransform)guide.transform.parent;
            goalPosition = goalRect.anchoredPosition;
            goalScale = goalRect.localScale;
            goalBackground = goalRect.GetComponent<Image>();
            if (goalBackground) goalColor = goalBackground.color;
            // The target icon in the middle of its cell (2026-11-26): the bar sprite's (WebtoonGoalPanel) left cell runs from the
            // frame's inner edge to the divider, sprite x 43 to 289, in the sliced left border; vertically it is the bar's middle.
            if (goalRect.Find("GoalIcon") is RectTransform goalIcon && goalBackground)
                goalIcon.anchoredPosition = new Vector2((43 + 289) / 2f / (goalBackground.pixelsPerUnit * goalBackground.pixelsPerUnitMultiplier), 0);
            // The next-wave tab and cards sit under the goal bar's place: they move down below it while a goal shows.
            nextWaveParts = new[] { upcoming.rectTransform, goalRect.parent.Find("UpcomingTab") as RectTransform, enemyCards.Length > 0 ? enemyCards[0].transform.parent as RectTransform : null }
                .Where(r => r).ToArray();
            upcomingPositions = nextWaveParts.Select(r => r.anchoredPosition).ToArray();
            combatParts = new[] { combatControls.transform as RectTransform };
            combatPositions = combatParts.Select(r => r.anchoredPosition).ToArray();
            infoParts = new[] { combatControls.transform.parent.Find("Header/Info") as RectTransform }.Where(r => r).ToArray();
            infoPositions = infoParts.Select(r => r.anchoredPosition).ToArray();
            // The core health bar stays under them, so it comes down with them (it was left under the lowered buttons).
            if (combatControls.transform.parent.GetComponentInChildren<DefenseCoreHealthBar>(true) is DefenseCoreHealthBar coreBar) coreBar.KeepBelow = combatParts.Concat(infoParts).ToArray();

            for (int i = 0; i < robotButtons.Length; i++) { int index = i; robotButtons[i].onClick.AddListener(() => battle.ChooseRobot(index)); }
            enemyImages = enemyCards.Select(c => c.GetComponentInChildren<RawImage>(true)).ToArray();
            enemyHovers = enemyCards.Select(c => c.GetComponent<DefenseHoverInfo>()).ToArray();
            cardDefinitions = new int[enemyCards.Length];
            cardCounts = new int[enemyCards.Length]; cardBosses = new bool[enemyCards.Length]; cardSpecs = new EnemySpec[enemyCards.Length];
            shownCardCounts = Enumerable.Repeat(-1, enemyCards.Length).ToArray();
            upperRobotButtons = new[] { upgradeRobotButton, developRobotButton };
            // Parts baked in the scene (BakeParts) get their listeners and pools here.
            foreach (var label in floaterLabels) floaters.Add(new Floater { label = label });
            foreach (var button in bakedPlayButtons) AddPlayButton(button);
            claimAnchorMax = ((RectTransform)claimButton.transform).anchorMax;
            if (restartStageButton) restartStageButton.onClick.AddListener(battle.Restart);
            if (menu) WireMenu();
        }
#if UNITY_EDITOR
        // The parts the battle used to build the first time it needed them (the wave call, combat numbers, the leak glow, Play
        // buttons and robot tags, the result banner, 디버's corner, the stars, debrief cards, the Esc menu, the stage-restart
        // button), built once in the editor and saved with the scene (13차); the glow and the Play triangle are textures in
        // Resources/LearningSkins instead of made at load. Rerunnable: what is there stays.
        public void BakeParts(Sprite glow, Sprite triangle, Sprite guide, Sprite guideSurprised)
        {
            edgeGlow = glow; playIcon = triangle; guideArt = guide; guideArtSurprised = guideSurprised;
            if (!waveCall) BuildWaveCall();
            if (!floaterLayer) BuildFloaterLayer();
            while (floaterLabels.Count < MaxFloaters) MakeFloaterLabel();
            if (!leakFlash) BuildLeakFlash();
            if (!statusLayer) BuildStatusLayer();
            while (statusLabels.Count < 6) statusLabels.Add(BuildStatusTag());
            while (bakedPlayButtons.Count < 6) bakedPlayButtons.Add(BuildPlayButton());
            if (!banner) BuildBanner();
            if (!guideCorner) BuildGuide();
            if (!starRow) BuildStars();
            if (!menu || !MenuHasMsaa || !stageButton) RebakeMenu(); // stageButton: the restart button became 스테이지 선택
            if (!debriefRoot) BuildDebrief();
            while (debriefCards.Count < 6) MakeDebriefCard();
            if (!restartStageButton) BuildRestartStage();
        }
        // 164: the saved Esc menu built again (the anti-aliasing row was added to it).
        public void RebakeMenu() { if (menu) DestroyImmediate(menu); BuildMenu(); }
        bool MenuHasMsaa => msaaButtons != null && msaaButtons.Length == GraphicsOptions.MsaaLevels.Length && msaaButtons.All(b => b);
        public bool PartsBaked => waveCall && floaterLayer && leakFlash && statusLayer && banner && guideCorner && starRow && menu && MenuHasMsaa && stageButton && debriefRoot && restartStageButton;
#endif
        // The look the battle used to give these on start (status line, next-wave label, goal banner, robot photos on the cards),
        // built once in the editor and saved with the scene (13차: the scene showed the old look until Play). Start builds it
        // only in a scene that was never baked.
        [SerializeField, HideInInspector] bool baked;
        public bool Baked => baked;
        public void Bake(System.Collections.Generic.IReadOnlyList<RobotDefinition> definitions)
        {
            // Safe to run again on a baked scene: the empty-robot count colour and each enemy card's portrait (blank white in
            // the editor until the first wave filled them).
            inventory.color = new Color(.1f, .28f, .36f);
            for (int i = 0; i < enemyCards.Length; i++)
                if (enemyCards[i].GetComponentInChildren<RawImage>(true) is RawImage image && battle.EnemyAt(i).icon) ShowEnemy(image, battle.EnemyAt(i).icon);
            if (baked) return;
            // Clear of the deck's ink edge: top-aligned at the very top, the status line touched it.
            notice.alignment = TextAlignmentOptions.MidlineLeft; ((RectTransform)notice.transform).anchoredPosition += new Vector2(0, -8);
            upcoming.text = "다음 웨이브";
            // White on the blue backdrop: Jalnan with a thin ink outline (3.7:1 bare, below the 4.5:1 small text needs).
            if (UITheme.Display && UITheme.Label) { upcoming.font = UITheme.Display; upcoming.fontSharedMaterial = UITheme.Label; upcoming.color = Color.white; }
            var goal = (RectTransform)guide.transform.parent;
            goal.anchorMin = goal.anchorMax = new Vector2(.5f, 1);
            goal.sizeDelta = new Vector2(880, 64);
            goal.anchoredPosition = new Vector2(0, -128);
            guide.alignment = TextAlignmentOptions.Center;
            // Later stages' goal lines are longer than Stage 1's; shrink rather than spill out of the 56 px banner.
            guide.fontSizeMax = guide.fontSize; guide.fontSizeMin = 17; guide.enableAutoSizing = true;
            if (goal.TryGetComponent<Image>(out var back)) back.raycastTarget = false;
            // Each robot card shows the robot itself (RobotDefinition.icon, photographed from its prefab) left of its name.
            robotIcons = new Image[robotButtons.Length];
            for (int i = 0; i < robotButtons.Length && i < definitions.Count; i++)
            {
                var sprite = definitions[i] ? definitions[i].icon : null;
                // PR #21's deck card (LearningRobotBadge) has its own role emblem and stock box.
                if (!sprite || robotButtons[i].GetComponent<LearningRobotBadge>()) continue;
                var icon = robotIcons[i] = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.rectTransform.SetParent(robotButtons[i].transform, false);
                icon.rectTransform.anchorMin = Vector2.zero; icon.rectTransform.anchorMax = new Vector2(0, 1); icon.rectTransform.pivot = new Vector2(0, .5f);
                icon.rectTransform.sizeDelta = new Vector2(58, -18); icon.rectTransform.anchoredPosition = new Vector2(14, 1); // inside the card's ink outline
                icon.sprite = sprite; icon.preserveAspect = true; icon.raycastTarget = false;
                var label = robotLabels[i].rectTransform; label.offsetMin = new Vector2(label.offsetMin.x + 62, label.offsetMin.y);
            }
            baked = true;
        }
        static string Label(string name) => $"<color={UITheme.MutedHex}><size=82%>{name}</size></color> ";
        public void SetVisible(bool visible) => canvasRoot.SetActive(visible);
        public void ShowPlacementError(string reason)
        {
            if (placementFeedback != null) StopCoroutine(placementFeedback);
            placementToastText.text = "설치 불가능!\n" + reason;
            placementFeedback = StartCoroutine(PlacementFeedback());
        }
        IEnumerator PlacementFeedback()
        {
            var rect = (RectTransform)placementToast.transform;
            for (float elapsed = 0; elapsed < 1.8f; elapsed += Time.unscaledDeltaTime)
            {
                rect.anchoredPosition = toastPosition + Vector2.right * (elapsed < .35f ? Mathf.Sin(elapsed * 90) * 9 * (1 - elapsed / .35f) : 0);
                placementToast.alpha = 1 - Mathf.Clamp01((elapsed - 1.1f) / .7f);
                yield return null;
            }
            rect.anchoredPosition = toastPosition; placementToast.alpha = 0; placementFeedback = null;
        }
        void LateUpdate()
        {
            var sim = battle.Simulation;
            if (sim == null) return;
            ClearOfTutorialLine();
            FlashLeak(sim);
            AnimateFloaters();
            CallWave(sim);
            // While the tutorial's own 디버 is talking (1-1 reward lines), the result panel's 디버 steps aside.
            if (guideCorner) guideCorner.gameObject.SetActive(!(battle.Tutorial && battle.Tutorial.IsActive));
            bool ready = sim.CanPrepare, reward = sim.Phase == BattlePhase.Reward;
            bool ended = sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            bool fighting = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            string state = ended ? "작전 종료" : fighting ? "전투 중" : "정비 중";
            // Strings are made only when the number behind them changes (13차 132): this ran every frame.
            if (Changed(ref shownCounters, (battle.Stage, ended ? 2 : fighting ? 1 : 0, 0)))
                counters.text = $"{battle.Stage} 스테이지  ·  {state}";
            if (waveCounter && Changed(ref shownWave, (sim.WaveIndex, sim.Setup.Waves.Length, 0))) waveCounter.text = $"{sim.WaveIndex+1} / {sim.Setup.Waves.Length}";
            int enemies = sim.RemainingEnemies;
            if (enemyCounter && Changed(ref shownEnemies, (enemies, 0, 0))) enemyCounter.text = enemies.ToString();
            if (coinCounter && Changed(ref shownCoins, (sim.Coins, 0, 0))) coinCounter.text = sim.Coins.ToString("N0");
            combatControls.SetActive(fighting);
            RefreshEnemyCards(sim, fighting);
            // Every wave shows its lesson's goal while preparing and fighting; a tutorial line at the top or centred hides it, so the bar never covers the line.
            string lessonGoal = sim.Lesson?.goal;
            var line = battle.Tutorial ? battle.Tutorial.DialogueView : null;
            bool freePlayGoal = !string.IsNullOrEmpty(lessonGoal) && !reward && !ended && !(line && line.IsVisible && (line.AtTop || line.IsCentered));
            if (freePlayGoal && !goalRect.gameObject.activeSelf) goalAnimationStart = Time.unscaledTime;
            guide.transform.parent.gameObject.SetActive(freePlayGoal);
            if (freePlayGoal != upcomingLowered) LowerUpcoming(freePlayGoal);
            if (freePlayGoal)
            {
                if (!ReferenceEquals(lessonGoal, shownGoal)) { guide.text = "목표 · " + lessonGoal; fittedFor = -1; }
                shownGoal = lessonGoal;
                FitGoal();
                AnimateGoal();
                battle.Tutorial?.RegisterUITarget(TutorialKeys.Goal, goalRect);
            }
            else
            {
                goalRect.anchoredPosition = goalPosition;
                goalRect.localScale = goalScale;
                if (goalBackground) goalBackground.color = goalColor;
            }
            notice.text = battle.StatusMessage;
            // The one-of-a-kind limits only once that robot is in the game (유틸 from stage 3, 탱커 from 2-4).
            int unlocked = (sim.RobotUnlocked(RobotRole.Utility) ? 1 : 0) | (sim.RobotUnlocked(RobotRole.Tank) ? 2 : 0);
            if (Changed(ref shownPlaced, (sim.Robots.Count, sim.Setup.RobotLimit, unlocked)))
            {
                string Limit(RobotRole role) => sim.RobotUnlocked(role) ? $"  ·  {Rules.RoleName(role).Replace(" 로봇", "")} 최대 {sim.Setup.RulesConfig.roleLimits[(int)role]}대" : "";
                inventory.text = $"설치 {sim.Robots.Count} / {sim.Setup.RobotLimit}대{Limit(RobotRole.Tank)}{Limit(RobotRole.Utility)}  ·  Esc 메뉴";
                inventory.color = sim.Robots.Count >= sim.Setup.RobotLimit ? new Color(.64f,.2f,.14f) : new Color(.1f,.28f,.36f);
            }
            startButton.interactable = ready;
            pauseButton.interactable = fighting;
            speedButton.interactable = fighting && battle.SpeedUnlocked;
            pauseLabel.text = sim.Phase == BattlePhase.Paused ? "계속" : "일시정지";
            // The tutorial's rush (1-1's tank) shows its own pace, 1x to 5x.
            int speed = fighting && battle.Tutorial && battle.Tutorial.Rushing ? Mathf.RoundToInt(battle.Tutorial.BattlePace) : Mathf.RoundToInt(battle.BattleSpeed);
            if (Changed(ref shownSpeed, (speed, 0, 0))) speedLabel.text = speed + "x";
            RefreshRobotButtons(battle, robotButtons, robotLabels, "\nx");
            RefreshRobotIcons(sim);
            RefreshRobotActions(sim);
            RefreshRobotStatus(sim);
            RefreshPlayButtons(sim);
            RefreshCodeHolograms(sim); AnimateCoins(); // DefensePlayerHUD.Fx.cs
            rewardPanel.SetActive(reward || ended);
            if (reward || ended) RefreshRewardPanel(sim, reward);
            ShowPrototypeEnd(ended && battle.PrototypeEnded, sim);
            if (!(reward || ended)) resultShown = -100; // a restart right after the result clears its banner too, not only after BannerSeconds
            AnimateResult(); // after the panel is switched on and its banner started, so its first visible frame is already the start state
            shownRewardPhase = sim.Phase; shownRewardWave = sim.WaveIndex; shownRewardStage = battle.Stage;
        }
        (int, int, int) shownCounters = (-1, -1, -1), shownWave = (-1, -1, -1), shownEnemies = (-1, -1, -1),
            shownCoins = (-1, -1, -1), shownPlaced = (-1, -1, -1), shownSpeed = (int.MinValue, 0, 0);
        string shownGoal;
        static bool Changed(ref (int, int, int) shown, (int, int, int) now) { if (shown == now) return false; shown = now; return true; }
        // A layer that moves or changes every frame gets its own canvas, so only it is rebuilt, not the whole PlayerCanvas.
        static void OwnCanvas(GameObject layer, bool clickable)
        {
            if (!layer.GetComponent<Canvas>()) layer.AddComponent<Canvas>();
            if (clickable && !layer.GetComponent<GraphicRaycaster>()) layer.AddComponent<GraphicRaycaster>();
        }
        // The goal bar as wide as its line (2026-11-26; it stretched across the screen, 24 a side, whatever the line): the
        // line's width plus the text's insets (the target cell on the left), centred where it was, at least GoalMinWidth and at
        // most the old full width, past which the line shrinks as before (auto size). Refitted when the line or screen changes.
        const float GoalMinWidth = 360;
        float fittedFor = -1;
        void FitGoal()
        {
            float full = ((RectTransform)goalRect.parent).rect.width - 48;
            if (full == fittedFor) return;
            fittedFor = full;
            // Laid out at full width first and measured as drawn (GetPreferredValues came out a few % short of the drawn line).
            goalRect.anchorMin = goalRect.anchorMax = new Vector2(.5f, 1);
            goalRect.sizeDelta = new Vector2(full, goalRect.sizeDelta.y);
            guide.ForceMeshUpdate();
            var text = guide.rectTransform;
            float width = guide.renderedWidth + text.offsetMin.x - text.offsetMax.x + 32;
            goalRect.sizeDelta = new Vector2(Mathf.Clamp(width, GoalMinWidth, full), goalRect.sizeDelta.y);
            Lower(infoParts, infoPositions, upcomingLowered, true); // the i by the bar's new width
        }
        void AnimateGoal()
        {
            // Unscaled time keeps the gentle motion consistent while the player pauses or changes battle speed.
            float phase = (Time.unscaledTime - goalAnimationStart) * (2 * Mathf.PI / 3.6f);
            float wave = Mathf.Sin(phase);
            goalRect.anchoredPosition = goalPosition + Vector2.up * (2f * wave);
            goalRect.localScale = goalScale * (1f + .004f * (.5f + .5f * Mathf.Sin(phase + .5f)));
            if (!goalBackground) return;
            float glow = .5f + .5f * Mathf.Sin(phase - .7f);
            goalBackground.color = new Color(goalColor.r + .015f * glow,
                goalColor.g + .025f * glow, goalColor.b + .03f * glow, goalColor.a);
        }
        // Shared with the inventory window: unlocked robots show, and only stocked ones can be picked while preparing.
        // Each robot card shows the robot itself (RobotDefinition.icon, photographed from its prefab) left of its name,
        // faded while none are left to place.
        [SerializeField, HideInInspector] Image[] robotIcons = Array.Empty<Image>();
        void RefreshRobotIcons(DefenseSimulation sim)
        {
            for (int i = 0; i < robotIcons.Length; i++)
                if (robotIcons[i]) robotIcons[i].color = new Color(1, 1, 1, sim.RobotAvailable(battle.DefinitionRole(i)) > 0 ? 1 : .4f);
        }
        internal static void RefreshRobotButtons(DefenseBattle battle, Button[] buttons, TMP_Text[] labels, string separator)
        {
            var sim = battle.Simulation;
            for (int i = 0; i < buttons.Length; i++)
            {
                var role = battle.DefinitionRole(i);
                int count = sim.RobotAvailable(role);
                buttons[i].gameObject.SetActive(sim.RobotUnlocked(role));
                buttons[i].interactable = sim.CanPrepare && count > 0;
                if(buttons[i].TryGetComponent<LearningRobotBadge>(out var badge)) {
                    labels[i].text = count.ToString(); badge.Refresh(count,battle.IsPlacing&&battle.PlacingDefinition==i,buttons[i].interactable);
                } else labels[i].text = battle.DefinitionName(i) + separator + count;
            }
        }
        void RefreshEnemyCards(DefenseSimulation sim, bool fighting)
        {
            // Cards follow the wave's own enemy types (in spawn order), so tutorial enemies get cards too. While fighting they
            // stay on the wave being fought and count down as its enemies die; between waves they show the next wave.
            var groups = fighting ? sim.CurrentWave : sim.UpcomingWave;
            if (!fighting) bossSeen = false;
            int typeCount = 0;
            Array.Clear(cardCounts, 0, cardCounts.Length);
            for (int g = 0; g < groups.Count; g++)
            {
                var group = groups[g];
                int index = 0;
                while (index < typeCount && (cardDefinitions[index] != group.DefinitionIndex || cardBosses[index] != group.Boss)) index++;
                if (index == typeCount)
                {
                    if (typeCount == cardDefinitions.Length) continue;
                    cardSpecs[typeCount] = group.Enemy; // this wave's numbers (the stage's scaling, the F2 window's)
                    cardBosses[typeCount] = group.Boss; cardDefinitions[typeCount++] = group.DefinitionIndex;
                }
                cardCounts[index] += group.Count;
            }
            upcoming.gameObject.SetActive(typeCount > 0);
            if (upcomingTab) upcomingTab.SetActive(typeCount > 0);
            upcoming.text = fighting ? "이번 웨이브" : "다음 웨이브";
            for (int i = 0; i < enemyCards.Length; i++)
            {
                enemyCards[i].SetActive(i < typeCount);
                if (i >= typeCount) continue;
                var definition = battle.EnemyAt(cardDefinitions[i]);
                if (definition.icon && enemyImages[i] && enemyImages[i].texture != Rimmed(definition.icon)) ShowEnemy(enemyImages[i], definition.icon);
                if (enemyHovers[i]) enemyHovers[i].SetEnemy(definition, cardSpecs[i]);
                int count = fighting ? RemainingOnCard(sim, i) : cardCounts[i];
                int shown = count * 2 + (cardBosses[i] ? 1 : 0);
                if (shownCardCounts[i] != shown)
                {
                    shownCardCounts[i] = shown;
                    enemyCounts[i].text = (cardBosses[i] ? "보스 × " : "× ") + count;
                }
            }
        }
        // The boss waits for its minions, so until one is seen its whole group is still to come.
        int RemainingOnCard(DefenseSimulation sim, int card)
        {
            int definition = cardDefinitions[card], bossLeft = 0;
            foreach (var e in sim.Enemies) if (e.Active && e.Boss && e.DefinitionIndex == definition) { bossLeft++; bossSeen = true; }
            if (!bossSeen) foreach (var g in sim.CurrentWave) if (g.Boss && g.DefinitionIndex == definition) bossLeft += g.Count;
            return cardBosses[card] ? bossLeft : Math.Max(0, sim.RemainingOf(definition) - bossLeft);
        }
        static void ShowEnemy(RawImage image, Texture icon)
        {
            image.texture = Rimmed(icon);
            // Existing portraits contain camera padding. Crop only their UVs,
            // then preserve the cropped image's aspect ratio inside the card.
            image.uvRect = icon.name == "EnemyTemp" ? new Rect(.32f, .25f, .36f, .52f) :
                icon.name == "EnemyPortrait" ? new Rect(.18f, .12f, .64f, .76f) : new Rect(0, 0, 1, 1);
            float aspect = icon.width * image.uvRect.width / (icon.height * image.uvRect.height);
            float height = Mathf.Min(78, 72 / aspect);
            image.rectTransform.sizeDelta = new Vector2(height * aspect, height);
        }
        // A thin black rim round each monster's silhouette (2026-11-26: the dark monsters blurred into the dark slot), made once per
        // icon at run time: the icon read back through a RenderTexture (the imported icons are not readable), a chamfer distance
        // from its opaque pixels (3 a step, 4 a diagonal), and a black rim RimWidth texels wide under the picture, its outer edge
        // faded over one texel. In the editor (Bake, saved with the scene) and without a GPU the plain icon stays.
        const float RimWidth = 4.5f; // texels of the 256 px photo: about 1.3 px on the 72 px card
        static readonly System.Collections.Generic.Dictionary<Texture, Texture2D> rimmed = new System.Collections.Generic.Dictionary<Texture, Texture2D>();
        static Texture Rimmed(Texture icon)
        {
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return icon;
            if (rimmed.TryGetValue(icon, out var done) && done) return done;
            int w = icon.width, h = icon.height;
            var target = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            Graphics.Blit(icon, target); RenderTexture.active = target;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = icon.name + " rimmed", wrapMode = TextureWrapMode.Clamp };
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
            var px = copy.GetPixels32();
            const int Far = 1 << 20;
            var d = new int[px.Length];
            for (int i = 0; i < d.Length; i++) d[i] = px[i].a > 127 ? 0 : Far;
            int At(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? Far : d[y * w + x];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                d[y * w + x] = Math.Min(d[y * w + x], Math.Min(Math.Min(At(x - 1, y), At(x, y - 1)) + 3, Math.Min(At(x - 1, y - 1), At(x + 1, y - 1)) + 4));
            for (int y = h - 1; y >= 0; y--) for (int x = w - 1; x >= 0; x--)
                d[y * w + x] = Math.Min(d[y * w + x], Math.Min(Math.Min(At(x + 1, y), At(x, y + 1)) + 3, Math.Min(At(x + 1, y + 1), At(x - 1, y + 1)) + 4));
            var rim = new Color32(0, 0, 0, 255);
            for (int i = 0; i < px.Length; i++)
            {
                float sa = px[i].a / 255f, ra = Mathf.Clamp01(RimWidth + .5f - d[i] / 3f) * (1 - sa), a = sa + ra;
                if (a <= 0) continue;
                var c = px[i];
                px[i] = new Color32((byte)((c.r * sa + rim.r * ra) / a), (byte)((c.g * sa + rim.g * ra) / a), (byte)((c.b * sa + rim.b * ra) / a), (byte)(a * 255));
            }
            copy.SetPixels32(px); copy.Apply(true, true);
            return rimmed[icon] = copy;
        }
        const float ButtonGap = 6;
        void RefreshRobotActions(DefenseSimulation sim)
        {
            var selected = sim.FindRobot(battle.SelectedId);
            robotActions.gameObject.SetActive(selected != null && battle.CanShowRobotActions);
            if (!robotActions.gameObject.activeSelf) return;
            var canvas = (RectTransform)canvasRoot.transform;
            Vector2 Local(float height)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, battleCamera.WorldToScreenPoint(DefenseViews.World(selected.Position, height)), null, out var p);
                return p;
            }
            // The buttons go above the robot's head and below its feet, measured on screen (the robot models are 2.5 tall).
            Vector2 foot = Local(0), head = Local(DefenseBattle.RobotHeight), point = (foot + head) / 2;
            float above = head.y - point.y + ButtonGap, below = point.y - foot.y + ButtonGap;
            point.x = Mathf.Clamp(point.x, canvas.rect.xMin + 160, canvas.rect.xMax - 160);
            point.y = Mathf.Clamp(point.y, canvas.rect.yMin + below + 90, canvas.rect.yMax - above - 90);
            robotActions.anchoredPosition = point;
            foreach (var button in upperRobotButtons)
            { var r = (RectTransform)button.transform; r.anchoredPosition = new Vector2(r.anchoredPosition.x, above + r.rect.height / 2); }
            var recall = (RectTransform)recallRobotButton.transform; var move = (RectTransform)moveRobotButton.transform;
            move.anchoredPosition = new Vector2(((RectTransform)upgradeRobotButton.transform).anchoredPosition.x, -below - move.rect.height / 2);
            recall.anchoredPosition = new Vector2(((RectTransform)developRobotButton.transform).anchoredPosition.x, -below - recall.rect.height / 2);
            upgradeRobotButton.interactable = sim.UpgradeError(selected.Id) == null;
            recallRobotButton.interactable = moveRobotButton.interactable = sim.RecallUnlocked;
            upgradeRobotLabel.text = !sim.UpgradeUnlocked ? "레벨업\n1-2 해금" : selected.IsMaxLevel ? "최고 레벨" : $"레벨업\n{sim.UpgradeCostFor(selected)} 코인";
        }
        // A tag over each robot's head (DefenseDebrief.LiveStatus). Labels sit in a layer behind the other HUD parts; the
        // selected robot's tag hides while its action menu is open over its head.
        // The wave's start: its number large over the map for a moment, with a horn, so each fight has a beginning.
        // Only Ready → Running counts; resuming from a pause does not call the wave again.
        [SerializeField, HideInInspector] TextMeshProUGUI waveCall;
        float waveCallAt = -100;
        BattlePhase lastPhase;
        const float WaveCallSeconds = 1.4f;
        void CallWave(DefenseSimulation sim)
        {
            if (sim.Phase == BattlePhase.Running && lastPhase == BattlePhase.Ready)
            {
                if (!waveCall) BuildWaveCall();
                bool last = sim.WaveIndex + 1 == sim.Setup.Waves.Length;
                waveCall.text = (last ? "마지막 웨이브" : $"WAVE {sim.WaveIndex + 1}") + $"\n<size=36%>오류 코드 {sim.RemainingEnemies}마리 접근!</size>";
                waveCall.color = last ? UITheme.Coral : UITheme.Sunny;
                waveCall.transform.SetAsLastSibling();
                WaveBand().SetSiblingIndex(waveCall.transform.GetSiblingIndex());
                waveCallAt = Time.unscaledTime; battle.PlaySound("wave-start");
            }
            lastPhase = sim.Phase;
            if (!waveCall) return;
            float t = Time.unscaledTime - waveCallAt;
            waveCall.gameObject.SetActive(t < WaveCallSeconds && !MenuOpen); // it would show through the Esc menu's shade
            AnimateWaveBand(t, t < WaveCallSeconds && !MenuOpen, waveCall.color);
            if (t >= WaveCallSeconds) return;
            float slide = t < .25f ? -240 * Mathf.Pow(1 - t / .25f, 3) : t > WaveCallSeconds - .3f ? 300 * Mathf.Pow((t - (WaveCallSeconds - .3f)) / .3f, 2) : 0;
            waveCall.rectTransform.anchoredPosition = new Vector2(slide, 110);
            waveCall.rectTransform.localScale = Vector3.one * (t < .2f ? Mathf.Lerp(1.6f, 1, Mathf.SmoothStep(0, 1, t / .2f)) : 1 + .02f * (t - .2f));
            waveCall.alpha = t < .2f ? t / .2f : t > WaveCallSeconds - .45f ? (WaveCallSeconds - t) / .45f : 1;
        }
        void BuildWaveCall()
        {
            waveCall = new GameObject("Wave call", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            waveCall.rectTransform.SetParent(canvasRoot.transform, false); OwnCanvas(waveCall.gameObject, false);
            waveCall.rectTransform.anchorMin = waveCall.rectTransform.anchorMax = new Vector2(.5f, .5f);
            waveCall.rectTransform.sizeDelta = new Vector2(1400, 260); waveCall.rectTransform.anchoredPosition = new Vector2(0, 110);
            // Regular weight: TMP's bold adds spacing per letter, which at this size pulls the Korean line apart.
            waveCall.font = UITheme.Display ? UITheme.Display : rewardItems.font; waveCall.fontSize = 110; waveCall.characterSpacing = -2;
            waveCall.alignment = TextAlignmentOptions.Center; waveCall.raycastTarget = false;
            if (UITheme.Banner) waveCall.fontSharedMaterial = UITheme.Banner;
            waveCall.gameObject.SetActive(false);
        }

        // The damage a hit did, over the enemy (a kill's coin flies to the counter, DefensePlayerHUD.Fx): rising and fading, so every attack the code makes
        // shows its result. A small pool is reused oldest first, so a burst of hits never piles up labels.
        // lastAt: the last hit rolled into it (its fade and pop count from there, its rise from born); enemy/total: whose hits it sums.
        sealed class Floater { public TextMeshProUGUI label; public Vector3 world; public float born, lastAt, life, rise, drift, pop = .35f, total; public int enemy; }
        float usualHit;
        // One number per enemy: hits on it within RollSeconds of the last add up in the number shown, so a group under
        // several robots reads "12.4" over each enemy, not "4.8 4 2 8.4" (2026-11-26).
        const float RollSeconds = .4f;
        readonly System.Collections.Generic.Dictionary<int, Floater> rolling = new System.Collections.Generic.Dictionary<int, Floater>();
        readonly System.Collections.Generic.List<Floater> floaters = new System.Collections.Generic.List<Floater>();
        [SerializeField, HideInInspector] RectTransform floaterLayer;
        [SerializeField, HideInInspector] System.Collections.Generic.List<TextMeshProUGUI> floaterLabels = new System.Collections.Generic.List<TextMeshProUGUI>();
        const int MaxFloaters = 24;
        const float EnemyHeadHeight = 1.8f;
        public void ShowCombatText(CombatEvent evt)
        {
            var sim = battle.Simulation;
            if (sim == null || !sim.Options.hitEffects) return;
            NoteAction(evt);
            if ((evt.Kind == "hit" || evt.Kind == "projectile-hit") && evt.AppliedAmount > 0)
            {
                // A hit well above the usual (the running average) pops bigger and golden.
                float amount = evt.AppliedAmount; usualHit = usualHit <= 0 ? amount : Mathf.Lerp(usualHit, amount, .08f);
                bool big = amount >= 6 && amount >= usualHit * 1.6f;
                float now = Time.unscaledTime;
                if (rolling.TryGetValue(evt.Target, out var shown) && shown.enemy == evt.Target && shown.label.gameObject.activeSelf && now - shown.lastAt < RollSeconds)
                {
                    shown.total += amount; shown.lastAt = now; shown.label.text = shown.total.ToString("0.#");
                    if (big) { shown.label.color = new Color(1, .8f, .3f); shown.label.fontSize = Mathf.Max(shown.label.fontSize, 40); shown.pop = .8f; }
                    return;
                }
                var floater = Float(evt.Position, amount.ToString("0.##"), big ? new Color(1, .8f, .3f) : Color.white, big ? 40 : 30, big ? .8f : .6f, big ? 64 : 46, big ? .8f : .35f);
                floater.enemy = evt.Target; floater.total = amount; rolling[evt.Target] = floater;
            }
            else if (evt.Kind == "reflect") // a reflector sent the hit back: over the robot that made it
                Float(evt.Position, "반사 -" + evt.Amount.ToString("0.#"), new Color(1, .42f, .36f), 32, .8f, 60);
            else if (evt.Kind == "reflect-on")
                Float(evt.Position, "반사!", new Color(.8f, .97f, 1), 28, .7f, 50);
            else if (evt.Kind == "hold") // a tank's shield stopped an enemy on the road
                Float(evt.Position, "붙잡음", new Color(.86f, .74f, 1), 26, .6f, 44);
            else if (evt.Kind == "guard-break") // the guard is gone: the tank is knocked back, the ones it held walk on
                Float(evt.Position, "가드 붕괴!", DefenseHealthBars.KnockedColor, 36, 1.1f, 70, .8f);
            else if (evt.Kind == "blocked") // a centipede segment that is not its open end
                Float(evt.Position, "막힘", new Color(.62f, .7f, .82f), 28, .6f, 46);
            else if (evt.Kind == "killed" && sim.Setup.PlayerFlow && sim.KillCoins > 0)
                FlyCoin(evt.Position, sim.KillCoins); // a coin with "+n" flies into the header's coin count
        }
        Floater Float(System.Numerics.Vector2 position, string text, Color color, float size, float life, float rise, float pop = .35f)
        {
            if (!floaterLayer) BuildFloaterLayer();
            // A resting label, else a new one up to the pool's size, else the oldest (a loop, not a query per hit).
            Floater floater = null, oldest = null;
            foreach (var f in floaters)
            {
                if (!f.label.gameObject.activeSelf) { floater = f; break; }
                if (oldest == null || f.born < oldest.born) oldest = f;
            }
            if (floater == null && floaters.Count < MaxFloaters) floaters.Add(floater = new Floater { label = MakeFloaterLabel() });
            floater ??= oldest;
            // Scattered round the head and rising at its own pace, so hits landing together read as separate numbers.
            floater.world = DefenseViews.World(position, EnemyHeadHeight) + DefenseHitVisuals.Scatter();
            floater.born = floater.lastAt = Time.unscaledTime; floater.life = life; floater.rise = rise * UnityEngine.Random.Range(.85f, 1.15f); floater.enemy = 0;
            // px to the side; a number landing on one just shown over the same enemy goes to its other side, so two hits
            // together never read as one number ("78.4"). ponytail: a third at once may overlap the first; fine at 0.6 s life.
            Floater beside = null;
            foreach (var f in floaters)
                if (f != floater && f.label.gameObject.activeSelf && Time.unscaledTime - f.born < .3f && (f.world - floater.world).sqrMagnitude < 1) beside = f;
            floater.label.text = text; floater.label.fontSize = size; floater.label.color = color; floater.pop = pop;
            floater.drift = UnityEngine.Random.Range(-30f, 30f);
            if (beside != null)
            {
                // From the same point as that one, clear of its width (with the pop's 1.35x) on its other side; the world
                // scatter could otherwise undo the side.
                float gap = (beside.label.preferredWidth + floater.label.preferredWidth) * .5f * 1.35f + UnityEngine.Random.Range(4f, 16f);
                floater.world = beside.world + Vector3.up * UnityEngine.Random.Range(-.1f, .15f);
                floater.drift = beside.drift - (beside.drift < 0 ? -1 : 1) * gap;
            }
            floater.label.gameObject.SetActive(true);
            return floater;
        }
        void BuildFloaterLayer()
        {
            floaterLayer = new GameObject("Combat text", typeof(RectTransform)).GetComponent<RectTransform>();
            floaterLayer.SetParent(canvasRoot.transform, false); floaterLayer.SetSiblingIndex(0); OwnCanvas(floaterLayer.gameObject, false);
            floaterLayer.anchorMin = Vector2.zero; floaterLayer.anchorMax = Vector2.one; floaterLayer.sizeDelta = Vector2.zero;
        }
        TextMeshProUGUI MakeFloaterLabel()
        {
            var label = new GameObject("Floater", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(floaterLayer, false); label.rectTransform.sizeDelta = new Vector2(200, 40);
            label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap; label.raycastTarget = false;
            // Numbers over the world share Jalnan's thin-outline Label look (one material, not an instance per floater).
            if (UITheme.Display && UITheme.Label) { label.font = UITheme.Display; label.fontSharedMaterial = UITheme.Label; }
            else { label.font = rewardItems.font; label.outlineWidth = .32f; label.outlineColor = UITheme.Ink; }
            label.gameObject.SetActive(false);
            floaterLabels.Add(label);
            return label;
        }
        void AnimateFloaters()
        {
            var canvas = (RectTransform)canvasRoot.transform;
            float now = Time.unscaledTime;
            foreach (var f in floaters)
            {
                if (!f.label.gameObject.activeSelf) continue;
                // k: the fade and pop since the last hit rolled in; the rise runs once from the first.
                float k = (now - f.lastAt) / f.life, up = Mathf.Min(1, (now - f.born) / f.life);
                if (k >= 1) { f.label.gameObject.SetActive(false); if (rolling.TryGetValue(f.enemy, out var r) && r == f) rolling.Remove(f.enemy); continue; }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, battleCamera.WorldToScreenPoint(f.world), null, out var at);
                // Pops up fast, then drifts; fades over the last half.
                f.label.rectTransform.anchoredPosition = at + new Vector2(f.drift, f.rise * (1 - (1 - up) * (1 - up)));
                f.label.alpha = k < .5f ? 1 : 1 - (k - .5f) * 2;
                f.label.transform.localScale = Vector3.one * (k < .12f ? 1 + f.pop * (1 - k / .12f) : 1);
                shownFloaters.Add(f.label);
            }
            // Numbers over a crowd that would overlap: each one (lowest first) moves up clear of those below it.
            shownFloaters.Sort((a, b) => a.rectTransform.anchoredPosition.y.CompareTo(b.rectTransform.anchoredPosition.y));
            for (int i = 0; i < shownFloaters.Count; i++)
            {
                var upper = shownFloaters[i]; var p = upper.rectTransform.anchoredPosition;
                for (int j = 0; j < i; j++)
                {
                    var lower = shownFloaters[j]; var q = lower.rectTransform.anchoredPosition;
                    float clear = q.y + (upper.fontSize + lower.fontSize) * .5f + 2;
                    if (Mathf.Abs(p.x - q.x) < (upper.preferredWidth + lower.preferredWidth) * .5f + 4 && p.y < clear) p.y = clear;
                }
                upper.rectTransform.anchoredPosition = p;
            }
            shownFloaters.Clear();
        }
        readonly System.Collections.Generic.List<TextMeshProUGUI> shownFloaters = new System.Collections.Generic.List<TextMeshProUGUI>();

        // When an enemy reaches the core the screen's edges glow red for a moment (the core bar shakes with it), so a leak
        // is felt even while the player is looking at the other end of the road.
        [SerializeField, HideInInspector] Image leakFlash;
        [SerializeField, HideInInspector] Sprite edgeGlow, playIcon; // Resources/LearningSkins/LeakEdgeGlow, PlayTriangle
        int shownCoreHealth = -1;
        float leakFlashAt = -100;
        const float LeakFlashSeconds = .7f;
        void FlashLeak(DefenseSimulation sim)
        {
            if (!leakFlash) BuildLeakFlash();
            if (shownCoreHealth >= 0 && sim.BaseHealth < shownCoreHealth) leakFlashAt = Time.unscaledTime;
            shownCoreHealth = sim.BaseHealth;
            float k = 1 - Mathf.Clamp01((Time.unscaledTime - leakFlashAt) / LeakFlashSeconds);
            leakFlash.color = new Color(1, .16f, .12f, .6f * k * k);
            leakFlash.enabled = k > 0;
        }
        void BuildLeakFlash()
        {
            leakFlash = new GameObject("Leak flash", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = leakFlash.rectTransform; rect.SetParent(canvasRoot.transform, false); rect.SetSiblingIndex(1);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            leakFlash.sprite = edgeGlow ? edgeGlow : Sprite.Create(EdgeGlowTexture(), new Rect(0, 0, 128, 128), new Vector2(.5f, .5f));
            leakFlash.raycastTarget = false; leakFlash.enabled = false;
        }
        // Clear in the middle, opaque toward the edges (saved as Resources/LearningSkins/LeakEdgeGlow by the editor).
        public static Texture2D EdgeGlowTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2 - 1, dy = (y + .5f) / size * 2 - 1;
                    float edge = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * .6f + Mathf.Sqrt(dx * dx + dy * dy) / 1.414f * .4f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, 1, edge))));
                }
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }

        // A Play button under each robot with code while a battle is on (play feedback 4, like 'The Farmer Was Replaced'): it
        // calls the robot's function, and shows a small "···" (locked) until the function ends.
        readonly System.Collections.Generic.List<(Button button, TextMeshProUGUI label, Image icon)> playButtons = new System.Collections.Generic.List<(Button, TextMeshProUGUI, Image)>();
        [SerializeField, HideInInspector] System.Collections.Generic.List<Button> bakedPlayButtons = new System.Collections.Generic.List<Button>();
        int playShown;
        static Sprite playTriangle;
        static readonly Vector2 RunningChip = new Vector2(64, 22);
        void RefreshPlayButtons(DefenseSimulation sim)
        {
            var canvas = (RectTransform)canvasRoot.transform;
            var ordered = TutorialWatcher.OrderedRobots(sim);
            bool battleOn = sim.Phase == BattlePhase.Running || sim.Phase == BattlePhase.Paused;
            int shown = 0;
            for (int index = 0; battleOn && statusLayer && index < ordered.Count; index++)
            {
                var bot = ordered[index];
                if (bot.Program == null || bot.Program.IsEmpty || bot.Program.Fault != null) continue;
                if (shown == playButtons.Count) AddPlayButton(BuildPlayButton());
                var (button, label, icon) = playButtons[shown++];
                playIds[shown - 1] = bot.Id;
                bool running = bot.Program.Running;
                button.interactable = !running && sim.Phase == BattlePhase.Running;
                // Running: a small, flat "···" pill (the chip's top and bottom cut off, its corners still round), so it says busy
                // without competing with the robots (play feedback 2026-11-12).
                label.text = running ? RunningDots() : "실행";
                label.fontSize = running ? 36 : 22; // big dots on the flat pill
                // The dots sit at the font's middle, above the line's centre: in the whole pill (the chip's padding is 6 over 8
                // under), centred by their shape and lowered 0.14 em (measured on screen: they showed 3.5 px high).
                label.alignment = running ? TextAlignmentOptions.CenterGeoAligned : TextAlignmentOptions.Center;
                var row = button.GetComponent<HorizontalLayoutGroup>();
                if (row.padding.top != (running ? 0 : 6)) row.padding = running ? new RectOffset(14, 14, 0, 0) : new RectOffset(14, 16, 6, 8);
                icon.gameObject.SetActive(!running);
                button.transform.localScale = Vector3.one * (running ? .7f : 1);
                var rect = (RectTransform)button.transform;
                var fit = button.GetComponent<ContentSizeFitter>();
                fit.horizontalFit = fit.verticalFit = running ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize;
                if (running) rect.sizeDelta = RunningChip;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position)), null, out var foot);
                rect.anchoredPosition = foot + Vector2.down * 30;
                rect.gameObject.SetActive(true);
                battle.Tutorial?.RegisterUITarget(TutorialKeys.Play(index), rect);
            }
            for (int i = shown; i < playButtons.Count; i++) playButtons[i].button.gameObject.SetActive(false);
            for (int i = shown; i < playShown; i++) battle.Tutorial?.UnregisterRuntimeTarget(TutorialKeys.Play(i), null);
            playShown = shown;
        }
        // A right-pointing triangle, antialiased (saved as Resources/LearningSkins/PlayTriangle by the editor).
        public static Texture2D PlayTriangleTexture()
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float u = (x + .5f) / 64, v = (y + .5f) / 64;
                float inside = Mathf.Min(u - .12f, (.5f - Mathf.Abs(v - .5f)) * 1.6f - (u - .12f) * .8f);
                pixels[y * 64 + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(inside * 40)));
            }
            texture.SetPixels32(pixels); texture.Apply();
            return texture;
        }
        // A Play button's call: the robot in its slot this frame.
        void AddPlayButton(Button button)
        {
            int slot = playIds.Count; playIds.Add(0);
            button.onClick.AddListener(() => battle.PlayRobot(playIds[slot]));
            playButtons.Add((button, button.transform.Find("Label").GetComponent<TextMeshProUGUI>(), button.transform.Find("Icon").GetComponent<Image>()));
        }
        Button BuildPlayButton()
        {
            if (!statusLayer) BuildStatusLayer();
            var made = new GameObject("Play", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            var rect = (RectTransform)made.transform; rect.SetParent(statusLayer, false);
            rect.anchorMin = rect.anchorMax = ((RectTransform)canvasRoot.transform).pivot; rect.pivot = new Vector2(.5f, 1);
            var back = UITheme.Style(made.GetComponent<Image>(), UITheme.Chip, UITheme.Sunny); back.pixelsPerUnitMultiplier = 1.7f;
            var button = made.GetComponent<Button>();
            var colors = button.colors; colors.disabledColor = new Color(.78f, .78f, .78f, .85f); button.colors = colors;
            var layout = made.GetComponent<HorizontalLayoutGroup>(); layout.padding = new RectOffset(14, 16, 6, 8); layout.spacing = 6;
            layout.childAlignment = TextAnchor.MiddleCenter; layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = made.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (!playTriangle) playTriangle = playIcon;
            if (!playTriangle) playTriangle = Sprite.Create(PlayTriangleTexture(), new Rect(0, 0, 64, 64), new Vector2(.5f, .5f));
            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
            icon.rectTransform.SetParent(rect, false); icon.sprite = playTriangle; icon.color = UITheme.Ink; icon.raycastTarget = false;
            var size = icon.GetComponent<LayoutElement>(); size.preferredWidth = size.preferredHeight = 18;
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(rect, false);
            label.font = UITheme.Display ? UITheme.Display : rewardItems.font; label.fontSize = 22; label.color = UITheme.Ink;
            label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.NoWrap; label.raycastTarget = false;
            made.SetActive(false);
            return button;
        }
        [SerializeField, HideInInspector] RectTransform statusLayer;
        readonly System.Collections.Generic.List<int> playIds = new System.Collections.Generic.List<int>();
        [SerializeField, HideInInspector] System.Collections.Generic.List<TextMeshProUGUI> statusLabels = new System.Collections.Generic.List<TextMeshProUGUI>();
        void RefreshRobotStatus(DefenseSimulation sim)
        {
            var canvas = (RectTransform)canvasRoot.transform;
            if (!statusLayer) BuildStatusLayer();
            int shown = 0;
            bool results = sim.Phase == BattlePhase.Reward || sim.Phase == BattlePhase.Victory || sim.Phase == BattlePhase.Defeat;
            foreach (var bot in sim.Robots)
            {
                // With the result up, every robot wears its debrief name so the advice points at a robot on the map.
                string text = results ? DefenseDebrief.ResultTag(sim, bot, RobotLabel(sim, bot)) : DefenseDebrief.LiveStatus(sim, bot);
                if (text == null || robotActions.gameObject.activeSelf && bot.Id == battle.SelectedId) continue;
                if (shown == statusLabels.Count) statusLabels.Add(BuildStatusTag());
                var label = statusLabels[shown++];
                if (label.text != text) label.text = text;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, battleCamera.WorldToScreenPoint(DefenseViews.World(bot.Position, DefenseBattle.RobotHeight)), null, out var head);
                var tag = (RectTransform)label.transform.parent;
                tag.anchoredPosition = head + Vector2.up * 10;
                tag.gameObject.SetActive(true);
            }
            for (int i = shown; i < statusLabels.Count; i++) statusLabels[i].transform.parent.gameObject.SetActive(false);
        }
        void BuildStatusLayer()
        {
            var canvas = (RectTransform)canvasRoot.transform;
            statusLayer = new GameObject("Robot status", typeof(RectTransform)).GetComponent<RectTransform>();
            statusLayer.SetParent(canvas, false); statusLayer.SetSiblingIndex(0); OwnCanvas(statusLayer.gameObject, true);
            statusLayer.anchorMin = Vector2.zero; statusLayer.anchorMax = Vector2.one; statusLayer.sizeDelta = Vector2.zero; statusLayer.pivot = canvas.pivot;
        }
        // A dark plate sized to the text behind each tag.
        TextMeshProUGUI BuildStatusTag()
        {
            if (!statusLayer) BuildStatusLayer();
            var plate = new GameObject("Status tag", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            var rect = (RectTransform)plate.transform; rect.SetParent(statusLayer, false);
            rect.anchorMin = rect.anchorMax = ((RectTransform)canvasRoot.transform).pivot; rect.pivot = new Vector2(.5f, 0);
            var back = UITheme.Style(plate.GetComponent<Image>(), UITheme.Chip, UITheme.Paper); back.pixelsPerUnitMultiplier = 1.7f; back.raycastTarget = false;
            var layout = plate.GetComponent<HorizontalLayoutGroup>(); layout.padding = new RectOffset(16, 16, 6, 8);
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = plate.GetComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var made = new GameObject("Status", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            made.rectTransform.SetParent(rect, false);
            made.font = rewardItems.font; made.fontSize = 22; made.fontStyle = FontStyles.Bold; made.alignment = TextAlignmentOptions.Center; made.color = UITheme.Ink;
            made.textWrappingMode = TextWrappingModes.NoWrap; made.raycastTarget = false;
            plate.SetActive(false);
            return made;
        }
        // The wave's result in large letters over the screen; the result panel fades in under it, then the rewarded blocks
        // pop out in turn. Driven from LateUpdate by the time it started, so an interrupted frame never leaves the panel or a
        // block invisible; a later result (the stage, right after the last wave) replaces the banner.
        // The panel waits until the banner has nearly faded, so TIME UP/CLEAR never sits on top of the reward text.
        const float BannerSeconds = 1.4f, PanelFadeFrom = 1.3f, BlocksFrom = 1.6f, BlockStagger = .15f, BlockPop = .3f;
        [SerializeField, HideInInspector] TextMeshProUGUI banner;
        [SerializeField, HideInInspector] CanvasGroup bannerGroup;
        CanvasGroup resultGroup;
        float resultShown = -100;
        readonly System.Collections.Generic.List<RectTransform> popping = new System.Collections.Generic.List<RectTransform>();
        void ShowEndBanner(string text, bool lost)
        {
            if (!banner) BuildBanner();
            banner.transform.parent.SetAsLastSibling();
            banner.color = lost ? new Color(1, .35f, .35f) : new Color(.88f, .96f, 1); banner.text = text.Replace("  /  ", "  ");
            resultGroup = rewardPanel.GetComponent<CanvasGroup>();
            if (!resultGroup) resultGroup = rewardPanel.AddComponent<CanvasGroup>();
            resultShown = GameClock.Now; // GameClock stands still behind the Esc menu
        }
        // The prototype's last stage won: the whole screen goes black with white Jalnan letters (the planner); a click goes to the stage map.
        GameObject prototypeEnd;
        void ShowPrototypeEnd(bool show, DefenseSimulation sim)
        {
            if (!show) { if (prototypeEnd) prototypeEnd.SetActive(false); return; }
            if (!prototypeEnd)
            {
                var cover = new GameObject("Prototype end", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
                cover.SetParent(canvasRoot.transform, false);
                cover.anchorMin = Vector2.zero; cover.anchorMax = Vector2.one; cover.offsetMin = cover.offsetMax = Vector2.zero;
                var black = cover.GetComponent<Image>(); black.color = Color.black;
                var click = cover.GetComponent<Button>(); click.transition = Selectable.Transition.None; click.onClick.AddListener(battle.ContinueCampaign);
                var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                text.rectTransform.SetParent(cover, false);
                text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one; text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
                text.font = UITheme.Display ? UITheme.Display : rewardItems.font; text.fontStyle = FontStyles.Bold; text.color = Color.white;
                text.fontSize = 88; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
                prototypeEnd = cover.gameObject;
                prototypeEnd.SetActive(false); // the text is filled below as it shows
            }
            if (!prototypeEnd.activeSelf)
            {
                prototypeEnd.GetComponentInChildren<TextMeshProUGUI>().text =
                    $"<size=45%>PROTOTYPE END</size>\n프로토타입은 여기까지 개발되었어요!\n\n<size=45%>스테이지 {battle.Stage} · {battle.Stage}-{sim.Setup.Waves.Length}까지가 지금 개발된 프로토타입이에요.\n다음 스테이지는 개발 중입니다.\n\n\n화면을 누르면 스테이지 맵으로 돌아가요</size>";
                prototypeEnd.SetActive(true);
                prototypeEnd.transform.SetAsLastSibling(); // once, as it shows: an Esc menu opened later stays above it
            }
        }
        // A dark strip across the screen keeps the letters readable over the bright floor.
        void BuildBanner()
        {
            var strip = new GameObject("Result banner", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)).GetComponent<RectTransform>();
            strip.SetParent(canvasRoot.transform, false);
            strip.anchorMin = new Vector2(0, .5f); strip.anchorMax = new Vector2(1, .5f); strip.sizeDelta = new Vector2(0, 200);
            var shade = strip.GetComponent<Image>(); shade.color = new Color(UITheme.Night.r, UITheme.Night.g, UITheme.Night.b, .8f); shade.raycastTarget = false;
            bannerGroup = strip.GetComponent<CanvasGroup>(); bannerGroup.blocksRaycasts = false; bannerGroup.interactable = false;
            banner = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            banner.rectTransform.SetParent(strip, false);
            banner.rectTransform.anchorMin = banner.rectTransform.anchorMax = new Vector2(.5f, .5f); banner.rectTransform.sizeDelta = new Vector2(1600, 220);
            // The body font in regular weight: bold spreads Korean letters apart at this size (see the wave call).
            banner.font = UITheme.Display ? UITheme.Display : rewardItems.font; banner.fontSize = 112; banner.characterSpacing = -2; banner.alignment = TextAlignmentOptions.Center; banner.raycastTarget = false;
            if (UITheme.Banner) banner.fontSharedMaterial = UITheme.Banner;
            strip.gameObject.SetActive(false);
        }
        // A lesson's line shown at the top over the result (its claim-the-reward steps) covered the card's title and first row
        // (the user: '보상 결과 윗부분이 잘린다'): the card moves down under the line by the overlap, and back once it goes.
        Vector2 cardRest; bool cardRestSet; float cardShift;
        const float CardLineGap = 12, CardShiftSpeed = 1600;
        static readonly Vector3[] screenCorners = new Vector3[4];
        static float ScreenY(RectTransform r, bool top)
        {
            r.GetWorldCorners(screenCorners);
            var canvas = r.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, screenCorners[top ? 1 : 0]).y;
        }
        void ClearOfTutorialLine()
        {
            var card = (RectTransform)rewardTitle.transform.parent;
            if (!cardRestSet) { cardRest = card.anchoredPosition; cardRestSet = true; }
            float target = 0;
            var line = battle.Tutorial ? battle.Tutorial.DialogueView : null;
            // A bottom line covered the card's lower half, the debrief and its MVP (the user: 'MVP 기능이 잘 안 보임'):
            // over the result every line goes to the top, and the card moves down under it.
            if (rewardPanel.activeInHierarchy && line && line.IsVisible && !line.AtTop && !line.IsCentered) line.Place(TutorialDialoguePosition.Top);
            if (rewardPanel.activeInHierarchy && line && line.IsVisible && line.AtTop && card.rect.height > 0)
            {
                float top = ScreenY(card, true), perUnit = (top - ScreenY(card, false)) / card.rect.height;
                // Where the card's top would be unmoved, against the line's bottom edge (screen pixels to card units).
                target = Mathf.Max(0, (top + cardShift * perUnit - ScreenY(line.Panel, false)) / perUnit + CardLineGap);
            }
            cardShift = rewardPanel.activeInHierarchy ? Mathf.MoveTowards(cardShift, target, CardShiftSpeed * Time.unscaledDeltaTime) : 0;
            card.anchoredPosition = cardRest - new Vector2(0, cardShift);
        }
        void AnimateResult()
        {
            float t = GameClock.Now - resultShown;
            if (banner)
            {
                banner.transform.parent.gameObject.SetActive(t < BannerSeconds);
                float k = Mathf.Clamp01(t / .25f);
                banner.rectTransform.localScale = Vector3.one * (t < .25f ? Mathf.Lerp(1.8f, 1, Mathf.SmoothStep(0, 1, k)) : 1 + .03f * (t - .25f));
                bannerGroup.alpha = t < .25f ? k : t > BannerSeconds - .4f ? Mathf.Clamp01((BannerSeconds - t) / .4f) : 1;
            }
            if (resultGroup) resultGroup.alpha = Mathf.Clamp01((t - PanelFadeFrom) / .4f);
            // Stage clear: the stars land left, right, then the middle one, each spinning a full turn in; every earned one rings
            // a bell a step higher than the last (star1 to star3).
            for (int i = 0; starRow && starRow.gameObject.activeInHierarchy && i < stars.Count; i++)
            {
                float p = Mathf.Clamp01((t - StarsFrom - StarTurn[i] * StarStagger) / StarPop);
                stars[i].rectTransform.localScale = Vector3.one * (p < .55f ? Mathf.Lerp(0, 1.4f, p / .55f) : Mathf.Lerp(1.4f, 1, (p - .55f) / .45f));
                stars[i].rectTransform.localEulerAngles = new Vector3(0, 0, (1 - p) * (1 - p) * 360);
                if (p > 0 && StarTurn[i] < starsEarned && (starsRung & 1 << i) == 0) { starsRung |= 1 << i; battle.PlaySound("star" + ++starsChimed); }
            }
            // Blocks come in pairs with their counts.
            for (int i = 0; i < popping.Count; i++)
            {
                if (!popping[i]) continue;
                float p = Mathf.Clamp01((t - BlocksFrom - i / 2 * BlockStagger) / BlockPop);
                popping[i].localScale = Vector3.one * (p < .6f ? Mathf.Lerp(0, 1.15f, p / .6f) : Mathf.Lerp(1.15f, 1, (p - .6f) / .4f));
            }
        }

        // The rewarded blocks as they look in the editor (planner: an image, not a name), in a row above the reward text.
        RectTransform rewardBlocks;
        // A block's picture and count are made the first time that block is a reward and kept for the next (each result
        // destroyed and rebuilt them all).
        readonly System.Collections.Generic.Dictionary<CodingGame.BlockCoding.BlockKind, (RectTransform copy, TextMeshProUGUI count)> rewardShown =
            new System.Collections.Generic.Dictionary<CodingGame.BlockCoding.BlockKind, (RectTransform, TextMeshProUGUI)>();
        void ShowRewardBlocks(System.Collections.Generic.IReadOnlyList<CodingGame.BlockCoding.BlockKind> drops)
        {
            rewardItems.margin = new Vector4(8, ListTop + 8, 8, 12);
            if (rewardBlocks) foreach (Transform child in rewardBlocks) child.gameObject.SetActive(false);
            popping.Clear();
            var panel = battle.CodeEditor ? battle.CodeEditor.Panel : null;
            if (drops == null || drops.Count == 0) return;
            if (!rewardBlocks)
            {
                rewardBlocks = new GameObject("Reward blocks", typeof(RectTransform)).GetComponent<RectTransform>();
                rewardBlocks.SetParent(rewardItems.transform, false);
                // RewardTop clear of the list's top edge, which clipped the blocks as they popped to 1.15x (play feedback 4).
                rewardBlocks.anchorMin = rewardBlocks.anchorMax = rewardBlocks.pivot = new Vector2(0, 1); rewardBlocks.anchoredPosition = new Vector2(RewardInset, -ListTop - RewardTop);
            }
            float x = 0, y = 0, rowHeight = 0, width = ((RectTransform)rewardItems.transform).rect.width - 2 * RewardInset;
            foreach (var group in drops.GroupBy(k => k).OrderBy(g => g.Key))
            {
                if (!rewardShown.TryGetValue(group.Key, out var made))
                {
                    var view = panel == null ? null : group.Key == CodingGame.BlockCoding.BlockKind.Variable ? panel.VariableTemplate : panel.Palette.FirstOrDefault(p => p.view.BaseKind == group.Key).view;
                    // A block with no palette item yet keeps its name, so no reward goes unseen.
                    if (!view) { rewardItems.text = DefenseProgression.Label(group.Key) + "   x" + group.Count() + "\n" + rewardItems.text; continue; }
                    var newCount = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                    newCount.rectTransform.SetParent(rewardBlocks, false); newCount.rectTransform.anchorMin = newCount.rectTransform.anchorMax = new Vector2(0, 1); newCount.rectTransform.pivot = new Vector2(.5f, .5f);
                    newCount.font = rewardItems.font; newCount.fontSize = 26; newCount.alignment = TextAlignmentOptions.MidlineLeft; newCount.raycastTarget = false;
                    newCount.color = new Color(.81f, .87f, .91f);
                    rewardShown[group.Key] = made = (DefenseViews.GraphicCopy(view.Rect, rewardBlocks), newCount);
                    // An edge on the block itself (not its slot wells): a while True was the panel's own blue.
                    foreach (var block in made.copy.GetComponentsInChildren<CodingGame.BlockCoding.CommandBlockView>(true))
                        if (block.TryGetComponent<CodingGame.BlockCoding.CommandBlockShape>(out var shape)) shape.Outline = RewardOutline;
                }
                var copy = made.copy;
                copy.gameObject.SetActive(true);
                var preview=copy.GetComponentInChildren<CodingGame.BlockCoding.CommandBlockView>();
                LayoutRebuilder.ForceRebuildLayoutImmediate(preview.Rect);
                float w=preview.preferredWidth,h=preview.preferredHeight;
                if (x > 0 && x + w+60 > width) { x = 0; y += rowHeight + 12; rowHeight = 0; }
                // Centred pivots, so the pop grows from the middle.
                copy.anchorMin = copy.anchorMax = new Vector2(0, 1); copy.pivot = new Vector2(.5f, .5f); copy.sizeDelta = new Vector2(w, h); copy.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(preview.Rect);
                var count = made.count; count.gameObject.SetActive(true);
                count.rectTransform.anchoredPosition = new Vector2(x + w + 30, -y - h * .5f); count.rectTransform.sizeDelta = new Vector2(48, h);
                count.text = "x" + group.Count();
                x += w + 60; rowHeight = Mathf.Max(rowHeight, h);
                popping.Add(copy); popping.Add(count.rectTransform);
            }
            rewardItems.margin = new Vector4(8, ListTop + RewardTop + y + rowHeight + 16, 8, 12);
        }
        const float RewardTop = 14, RewardInset = 6;
        // 시안 (블록 외곽선 보상창): the look the user picks stays.
        const CodingGame.BlockCoding.CommandBlockShape.OutlineLook RewardOutline = CodingGame.BlockCoding.CommandBlockShape.OutlineLook.Dark;
        // The scroll area reaches up to the title band and the list starts ListTop under its top: the area cuts what goes
        // past its edge, and the stars popping to 1.4x lost their tops on it while they sat right under it.
        const float ListTop = 36;
        // The stage's stars, the core left and what the next star needs, so a clear invites a better run.
        // 디버 to the left of the result card (the title's parent; the reward panel itself is the full-screen shade), so it
        // fades in with the panel: face and one line for this result.
        [SerializeField, HideInInspector] RectTransform guideCorner;
        [SerializeField, HideInInspector] Image guidePortrait;
        [SerializeField, HideInInspector] TextMeshProUGUI guideLine;
        // 디버's art (UI/Learning/GuideRobot, GuideRobotSurprised), set by the editor with the baked parts.
        [SerializeField, HideInInspector] Sprite guideArt, guideArtSurprised;
        void ShowGuide(DefenseSimulation sim)
        {
            if (!guideCorner) BuildGuide();
            var (mood, line) = DefenseDebrief.GuideSays(sim);
            guidePortrait.sprite = mood == GuideMood.Worried || mood == GuideMood.Surprised ? guideArtSurprised : guideArt; guidePortrait.enabled = guidePortrait.sprite;
            guideLine.text = $"<color={UITheme.CalmHex}><b>디버</b></color>\n{line}";
        }
        void BuildGuide()
        {
            {
                guideCorner = new GameObject("Guide", typeof(RectTransform)).GetComponent<RectTransform>();
                guideCorner.SetParent(rewardTitle.transform.parent, false);
                guideCorner.anchorMin = guideCorner.anchorMax = new Vector2(0, 1); guideCorner.pivot = new Vector2(1, 1);
                guideCorner.sizeDelta = new Vector2(300, 330); guideCorner.anchoredPosition = new Vector2(-28, -30);
                guidePortrait = new GameObject("Face", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                guidePortrait.rectTransform.SetParent(guideCorner, false); guidePortrait.preserveAspect = true; guidePortrait.raycastTarget = false;
                guidePortrait.rectTransform.anchorMin = guidePortrait.rectTransform.anchorMax = new Vector2(.5f, 1); guidePortrait.rectTransform.pivot = new Vector2(.5f, 1);
                guidePortrait.rectTransform.sizeDelta = new Vector2(150, 150); guidePortrait.rectTransform.anchoredPosition = Vector2.zero;
                var bubble = new GameObject("Line", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bubble.rectTransform.SetParent(guideCorner, false); bubble.raycastTarget = false;
                bubble.rectTransform.anchorMin = new Vector2(0, 1); bubble.rectTransform.anchorMax = new Vector2(1, 1); bubble.rectTransform.pivot = new Vector2(.5f, 1);
                bubble.rectTransform.sizeDelta = new Vector2(0, 150); bubble.rectTransform.anchoredPosition = new Vector2(0, -162);
                UITheme.Style(bubble, UITheme.Card, UITheme.Paper);
                guideLine = Text(bubble.transform, 24); guideLine.alignment = TextAlignmentOptions.Center; guideLine.color = UITheme.Ink;
                if (UITheme.Lines) guideLine.font = UITheme.Lines; // 디버's lines are A2Z (9차 105)
                guideLine.rectTransform.anchorMin = Vector2.zero; guideLine.rectTransform.anchorMax = Vector2.one;
                guideLine.rectTransform.sizeDelta = new Vector2(-28, -20); guideLine.enableAutoSizing = true; guideLine.fontSizeMin = 17; guideLine.fontSizeMax = 24;
            }
        }

        // Under the big stars: a new record or the best one, and what the next star asks for.
        string StarLine(DefenseSimulation sim)
        {
            int earned = sim.StageStars, max = sim.Setup.BaseHealth;
            int best = battle.FromStageMap ? battle.BestStarsBefore : 0; // this clear is already recorded when the screen draws
            string line = earned > best && best > 0 ? $"<color={UITheme.GoodHex}><b>새 기록!</b></color>   " : best > earned ? $"<color={UITheme.MutedHex}>최고 기록 {new string('★', best)}</color>   " : "";
            line += $"코어 {sim.BaseHealth} / {max} · " + (earned < 3 ? $"코어를 {DefenseSimulation.CoreForStars(earned + 1, max, sim.Setup.RulesConfig)} 이상 남기면 ★{earned + 1}" : "최고 등급!");
            return line;
        }
        // Three large stars in the reward text's top margin (stage clear has no reward blocks there), gold when earned.
        [SerializeField, HideInInspector] System.Collections.Generic.List<TextMeshProUGUI> stars = new System.Collections.Generic.List<TextMeshProUGUI>();
        [SerializeField, HideInInspector] RectTransform starRow;
        int starsEarned, starsRung, starsChimed; // starsRung: a bit for each star that has rung
        // The landing turn of the left, middle and right star: the middle one comes last, and the stars fill in that order
        // (2 stars: left and right, the middle stays empty).
        static readonly int[] StarTurn = { 0, 2, 1 };
        const float StarsFrom = 1.7f, StarStagger = .4f, StarPop = .5f, StarRowHeight = 110;
        void ShowStars(DefenseSimulation sim)
        {
            bool show = sim.Phase == BattlePhase.Victory;
            if (!starRow && show) BuildStars();
            if (starRow) starRow.gameObject.SetActive(show);
            if (!show) return;
            starsEarned = sim.StageStars; starsRung = starsChimed = 0;
            for (int i = 0; i < stars.Count; i++)
            {
                stars[i].color = StarTurn[i] < starsEarned ? UITheme.Sunny : UITheme.PaperDeep;
                stars[i].rectTransform.localScale = Vector3.zero;
            }
            starRow.anchoredPosition = new Vector2(0, -ListTop);
            var margin = rewardItems.margin; margin.y = ListTop + StarRowHeight + 8; rewardItems.margin = margin;
        }
        void BuildStars()
        {
            {
                starRow = new GameObject("Stars", typeof(RectTransform)).GetComponent<RectTransform>();
                starRow.SetParent(rewardItems.transform, false);
                starRow.anchorMin = new Vector2(0, 1); starRow.anchorMax = Vector2.one; starRow.pivot = new Vector2(.5f, 1);
                starRow.sizeDelta = new Vector2(0, StarRowHeight); starRow.anchoredPosition = Vector2.zero;
                for (int i = 0; i < 3; i++)
                {
                    var star = new GameObject("Star", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                    star.rectTransform.SetParent(starRow, false);
                    star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(.5f, .5f);
                    star.rectTransform.sizeDelta = new Vector2(120, 120); star.rectTransform.anchoredPosition = new Vector2((i - 1) * 124, 0);
                    star.font = rewardItems.font; star.fontSize = 104; star.alignment = TextAlignmentOptions.Center; star.raycastTarget = false;
                    star.text = "★";
                    if (UITheme.Display && UITheme.Banner) { star.font = UITheme.Display; star.fontSharedMaterial = UITheme.Banner; }
                    else { star.outlineWidth = .2f; star.outlineColor = UITheme.Ink; }
                    stars.Add(star);
                }
                starRow.gameObject.SetActive(false);
            }
        }
        // Esc: a menu over the battle (and over a lesson) to resume, set the sound and voice volume, or leave for the stage
        // select or the title. A running wave pauses while it is open and resumes when it closes; a lesson waits.
        [SerializeField, HideInInspector] GameObject menu;
        [SerializeField, HideInInspector] Slider soundSlider, voiceSlider;
        [SerializeField, HideInInspector] Button stageButton, resumeButton, leaveButton;
        [SerializeField, HideInInspector] TMP_Text soundPercent, voicePercent;
        [SerializeField, HideInInspector] Button[] msaaButtons; // 끔, 2x, 4x (GraphicsOptions.MsaaLevels)
        bool pausedByMenu;
        public bool MenuOpen => menu && menu.activeSelf;
        public void ToggleMenu()
        {
            if (!menu) { BuildMenu(); WireMenu(); }
            bool open = !menu.activeSelf;
            menu.SetActive(open); menu.transform.SetAsLastSibling();
            var sim = battle.Simulation;
            if (open) pausedByMenu = sim.Phase == BattlePhase.Running;
            battle.MenuOpened(open, pausedByMenu);
            if (!open) pausedByMenu = false;
            soundSlider.value = DefenseSounds.Volume; voiceSlider.value = TutorialDialogueView.VoiceVolume;
            ShowMsaa();
        }
        // The chosen anti-aliasing level filled in, the others plain.
        void ShowMsaa()
        {
            for (int i = 0; i < msaaButtons.Length; i++)
                UITheme.Style((Image)msaaButtons[i].targetGraphic, UITheme.Button, GraphicsOptions.MsaaLevels[i] == GraphicsOptions.Msaa ? UITheme.Primary : UITheme.PaperDeep);
        }
        void BuildMenu()
        {
            var shade = new GameObject("Menu", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            shade.SetParent(canvasRoot.transform, false); shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.sizeDelta = Vector2.zero;
            shade.GetComponent<Image>().color = new Color(UITheme.Night.r, UITheme.Night.g, UITheme.Night.b, .75f);
            menu = shade.gameObject;
            // Over the tutorial (80) and the code editor (20), under the scene fade.
            var layer = menu.AddComponent<Canvas>(); layer.overrideSorting = true; layer.sortingOrder = 90; menu.AddComponent<GraphicRaycaster>();
            // A paper card holding the title and buttons.
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            card.SetParent(shade, false); card.anchorMin = card.anchorMax = new Vector2(.5f, .5f); card.sizeDelta = new Vector2(500, 720); card.anchoredPosition = new Vector2(0, 0);
            UITheme.Style(card.GetComponent<Image>(), UITheme.Card, UITheme.Paper);
            TMP_Text Text(string text, float y, float size)
            {
                var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(card, false); label.rectTransform.sizeDelta = new Vector2(440, 60); label.rectTransform.anchoredPosition = new Vector2(0, y);
                label.font = rewardTitle.font; label.fontSize = size; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.text = text;
                label.color = UITheme.Ink; label.textWrappingMode = TextWrappingModes.Normal;
                return label;
            }
            Button Add(string text, float y, Color fill)
            {
                var button = Instantiate(claimButton, card);
                var r = (RectTransform)button.transform;
                r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(380, 66); r.anchoredPosition = new Vector2(0, y);
                button.interactable = true;
                UITheme.Style((Image)button.targetGraphic, UITheme.Button, fill);
                var label = button.GetComponentInChildren<TMP_Text>(); label.text = text; label.color = UITheme.Ink;
                return button;
            }
            var title = Text("일시정지", 290, 46);
            if (UITheme.Display) title.font = UITheme.Display;
            // A label, a slider and its percent on one row.
            Slider Volume(string name, float y, out TMP_Text shown)
            {
                var label = Text(name, y, 24); label.rectTransform.sizeDelta = new Vector2(150, 60); label.rectTransform.anchoredPosition = new Vector2(-150, y);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                var percent = Text("", y, 22); percent.rectTransform.sizeDelta = new Vector2(80, 60); percent.rectTransform.anchoredPosition = new Vector2(180, y);
                percent.alignment = TextAlignmentOptions.MidlineRight; percent.color = UITheme.Muted;
                var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                root.SetParent(card, false); root.sizeDelta = new Vector2(190, 30); root.anchoredPosition = new Vector2(32, y);
                RectTransform Part(string partName, Transform parent, Sprite sprite, Color color)
                {
                    var part = new GameObject(partName, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                    part.SetParent(parent, false); part.anchorMin = Vector2.zero; part.anchorMax = Vector2.one; part.sizeDelta = Vector2.zero;
                    UITheme.Style(part.GetComponent<Image>(), sprite, color);
                    return part;
                }
                var track = Part("Track", root, UITheme.Pill, UITheme.PaperDeep); track.sizeDelta = new Vector2(0, -12);
                var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
                fillArea.SetParent(root, false); fillArea.anchorMin = Vector2.zero; fillArea.anchorMax = Vector2.one; fillArea.sizeDelta = new Vector2(0, -12);
                var fill = Part("Fill", fillArea, UITheme.Pill, UITheme.Primary);
                var handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
                handleArea.SetParent(root, false); handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one; handleArea.sizeDelta = new Vector2(-30, 0);
                var handle = Part("Handle", handleArea, UITheme.Circle, UITheme.Paper); handle.sizeDelta = new Vector2(30, 0);
                var slider = root.gameObject.AddComponent<Slider>();
                slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
                slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0; slider.maxValue = 1;
                // Starts at 0 with "0%"; opening the menu moves it to the saved volume (the percent follows any change).
                percent.text = "0%"; shown = percent;
                return slider;
            }
            resumeButton = Add("계속하기", 200, UITheme.Primary);
            soundSlider = Volume("소리", 120, out soundPercent);
            voiceSlider = Volume("디버 목소리", 40, out voicePercent);
            // 164: anti-aliasing, one small button per level; the chosen one is filled in (ShowMsaa).
            var msaaLabel = Text("안티에일리어싱", -40, 22); msaaLabel.rectTransform.sizeDelta = new Vector2(175, 60);
            msaaLabel.rectTransform.anchoredPosition = new Vector2(-137, -40); msaaLabel.alignment = TextAlignmentOptions.MidlineLeft;
            msaaButtons = GraphicsOptions.MsaaLevels.Select((level, i) =>
            {
                var button = Add(level == 1 ? "끔" : level + "x", -40, UITheme.PaperDeep);
                var r = (RectTransform)button.transform; r.sizeDelta = new Vector2(80, 46); r.anchoredPosition = new Vector2(i * 90, -40);
                var label = button.GetComponentInChildren<TMP_Text>(); label.enableAutoSizing = false; label.fontSize = 22;
                return button;
            }).ToArray();
            stageButton = Add("스테이지 선택", -120, UITheme.PaperDeep);
            leaveButton = Add("타이틀로", -200, UITheme.Coral);
            Text("스테이지 도중에 나가면 이 스테이지 진행은 저장되지 않아요.", -290, 19).color = UITheme.Muted;
            menu.SetActive(false); // built closed, so the first Esc opens it
        }
        // The 전투 시작 check (the user, 2026-11-19): what is left over, then 예 starts and 아니요 (or Esc) closes. Built at run
        // time in the Esc menu's look; the shade catches clicks so none reach the map or the HUD behind.
        GameObject startConfirm; TMP_Text startConfirmBody; Action startConfirmed;
        public bool ConfirmOpen => startConfirm && startConfirm.activeSelf;
        public void ConfirmStart(System.Collections.Generic.IEnumerable<string> problems, Action start)
        {
            if (!startConfirm) BuildStartConfirm();
            startConfirmBody.text = string.Join("\n", problems.Select(p => "· " + p));
            startConfirmed = start;
            startConfirm.SetActive(true); startConfirm.transform.SetAsLastSibling();
        }
        public void CloseConfirm() { if (startConfirm) startConfirm.SetActive(false); startConfirmed = null; }
        void BuildStartConfirm()
        {
            var shade = new GameObject("StartConfirm", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            shade.SetParent(canvasRoot.transform, false); shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.sizeDelta = Vector2.zero;
            shade.GetComponent<Image>().color = new Color(UITheme.Night.r, UITheme.Night.g, UITheme.Night.b, .75f);
            startConfirm = shade.gameObject;
            var layer = startConfirm.AddComponent<Canvas>(); layer.overrideSorting = true; layer.sortingOrder = 90; startConfirm.AddComponent<GraphicRaycaster>();
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            card.SetParent(shade, false); card.anchorMin = card.anchorMax = new Vector2(.5f, .5f); card.sizeDelta = new Vector2(640, 440);
            UITheme.Style(card.GetComponent<Image>(), UITheme.Card, UITheme.Paper);
            TMP_Text Text(string text, float y, float size, float height)
            {
                var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(card, false); label.rectTransform.sizeDelta = new Vector2(560, height); label.rectTransform.anchoredPosition = new Vector2(0, y);
                label.font = rewardTitle.font; label.fontSize = size; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false; label.text = text;
                label.color = UITheme.Ink; label.textWrappingMode = TextWrappingModes.Normal;
                return label;
            }
            Button Add(string text, float x, Color fill, Action click)
            {
                var button = Instantiate(claimButton, card);
                var r = (RectTransform)button.transform;
                r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(240, 66); r.anchoredPosition = new Vector2(x, -150);
                button.interactable = true; button.gameObject.SetActive(true);
                UITheme.Style((Image)button.targetGraphic, UITheme.Button, fill);
                var label = button.GetComponentInChildren<TMP_Text>(); label.text = text; label.color = UITheme.Ink;
                button.onClick.AddListener(() => click());
                return button;
            }
            var title = Text("아직 준비가 덜 됐어요", 160, 42, 60);
            if (UITheme.Display) title.font = UITheme.Display;
            startConfirmBody = Text("", 40, 25, 150);
            startConfirmBody.alignment = TextAlignmentOptions.MidlineLeft; startConfirmBody.enableAutoSizing = true;
            startConfirmBody.fontSizeMin = 16; startConfirmBody.fontSizeMax = 25; startConfirmBody.lineSpacing = 12;
            Text("그래도 전투를 시작할까요?", -68, 26, 50).fontStyle = FontStyles.Bold;
            Add("예", -130, UITheme.Primary, () => { var start = startConfirmed; CloseConfirm(); start?.Invoke(); });
            Add("아니요", 130, UITheme.PaperDeep, CloseConfirm);
            startConfirm.SetActive(false);
        }
        // The menu's calls, added at run time (a baked menu keeps none).
        void WireMenu()
        {
            resumeButton.onClick.AddListener(ToggleMenu);
            stageButton.onClick.AddListener(() => GameFlow.LoadScene(GameFlow.StageScene));
            leaveButton.onClick.AddListener(() => GameFlow.LoadScene(GameFlow.TitleScene));
            soundSlider.onValueChanged.AddListener(v => { DefenseSounds.Volume = v; soundPercent.text = Mathf.RoundToInt(v * 100) + "%"; });
            voiceSlider.onValueChanged.AddListener(v => { TutorialDialogueView.VoiceVolume = v; voicePercent.text = Mathf.RoundToInt(v * 100) + "%"; });
            for (int i = 0; i < msaaButtons.Length; i++)
            {
                int level = GraphicsOptions.MsaaLevels[i];
                msaaButtons[i].onClick.AddListener(() => { GraphicsOptions.Msaa = level; ShowMsaa(); });
            }
        }
        // On a defeat that can go back one wave, the result button retries the wave and a copy beside it restarts the stage
        // (a wave that began with little core health may be better started over).
        [SerializeField, HideInInspector] Button restartStageButton;
        Vector2 claimAnchorMax;
        void SplitDefeatButtons(bool split)
        {
            var claim = (RectTransform)claimButton.transform;
            if (split && !restartStageButton) { BuildRestartStage(); restartStageButton.onClick.AddListener(battle.Restart); }
            if (!restartStageButton) return;
            restartStageButton.gameObject.SetActive(split);
            claim.anchorMax = new Vector2(split ? .62f : claimAnchorMax.x, claimAnchorMax.y);
        }
        void BuildRestartStage()
        {
            var claim = (RectTransform)claimButton.transform;
            restartStageButton = Instantiate(claimButton, claim.parent);
            restartStageButton.name = "RestartStage";
            ((Image)restartStageButton.targetGraphic).color = UITheme.Paper; // the retry beside it stays the one yellow button
            var label = restartStageButton.GetComponentInChildren<TMP_Text>();
            label.text = "스테이지 처음부터"; label.fontSize = claimLabel.fontSize * .85f;
            var r = (RectTransform)restartStageButton.transform;
            r.anchorMin = new Vector2(.64f, claim.anchorMin.y); r.anchorMax = claim.anchorMax;
            restartStageButton.gameObject.SetActive(false);
        }
        // Robots of one kind are numbered in placement order; the same name heads the debrief line and the robot's tag.
        string RobotLabel(DefenseSimulation sim, RobotState bot)
        {
            var same = sim.Robots.Where(r => r.DefinitionIndex == bot.DefinitionIndex).ToList();
            return battle.DefinitionName(bot.DefinitionIndex) + (same.Count > 1 ? " " + (same.IndexOf(bot) + 1) : "");
        }
        // The debrief under the reward text: the headline, then a card per robot with a stripe in its state's colour
        // (green MVP, yellow advice, blue fine), its numbers, a bar for its share of the wave's damage and its own advice.
        // The cards sit in the reward text's bottom margin so the tutorial's reward focus above them is unchanged.
        [Serializable] sealed class DebriefCard { public RectTransform root; public Image stripe, share; public TextMeshProUGUI title, advice; }
        [SerializeField, HideInInspector] System.Collections.Generic.List<DebriefCard> debriefCards = new System.Collections.Generic.List<DebriefCard>();
        [SerializeField, HideInInspector] RectTransform debriefRoot;
        [SerializeField, HideInInspector] TextMeshProUGUI debriefHeadline;
        static readonly Color MvpColor = UITheme.Hex(0x40C057), AdviceColor = UITheme.Hex(0xFD7E14), FineColor = UITheme.Hex(0x4DABF7);
        void ShowDebrief(DefenseSimulation sim)
        {
            var (headline, lines) = DefenseDebrief.Summary(sim, bot => RobotLabel(sim, bot));
            if (!debriefRoot) BuildDebrief();
            debriefHeadline.text = headline;
            ShowDebriefCards(lines);
        }
        void BuildDebrief()
        {
            {
                debriefRoot = new GameObject("Debrief", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
                debriefRoot.SetParent(rewardItems.transform, false);
                debriefRoot.anchorMin = Vector2.zero; debriefRoot.anchorMax = new Vector2(1, 0); debriefRoot.pivot = new Vector2(.5f, 0);
                debriefRoot.sizeDelta = Vector2.zero; // a new RectTransform is 100 wide: stretched, that would overhang both sides
                var column = debriefRoot.GetComponent<VerticalLayoutGroup>(); column.spacing = 10;
                column.childControlWidth = column.childControlHeight = true; column.childForceExpandWidth = true; column.childForceExpandHeight = false;
                debriefRoot.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                debriefHeadline = Text(debriefRoot, rewardItems.fontSize * .85f);
                debriefRoot.gameObject.SetActive(false);
            }
        }
        void ShowDebriefCards(DefenseDebrief.Line[] lines)
        {
            float most = Mathf.Max(1, lines.Length == 0 ? 0 : lines.Max(l => l.Bot.DamageThisWave));
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var card = i < debriefCards.Count ? debriefCards[i] : MakeDebriefCard();
                card.root.gameObject.SetActive(true);
                card.stripe.color = line.Mvp ? MvpColor : line.Issue != DefenseDebrief.Issue.None ? AdviceColor : FineColor;
                card.title.color = UITheme.Ink; // the reward text's light colour left the robot's name unreadable on the paper card (baked cards too)
                card.title.text = $"<b>{line.Name}</b>" + (line.Mvp ? $"  <color={UITheme.GoodHex}><size=80%>MVP</size></color>" : "") +
                    $"\n<color={UITheme.MutedHex}><size=88%>{line.Stats}</size></color>";
                card.share.rectTransform.anchorMax = new Vector2(line.Bot.DamageThisWave / most, 1);
                card.share.color = card.stripe.color;
                card.share.transform.parent.gameObject.SetActive(line.Bot.Spec.role != RobotRole.Tank); // the tank holds, its damage share says little
                card.advice.text = line.Advice ?? "";
                card.advice.gameObject.SetActive(line.Advice != null);
            }
            for (int i = lines.Length; i < debriefCards.Count; i++) debriefCards[i].root.gameObject.SetActive(false);
            debriefRoot.gameObject.SetActive(lines.Length > 0);
            LayoutRebuilder.ForceRebuildLayoutImmediate(debriefRoot);
            float height = lines.Length == 0 ? 0 : debriefRoot.rect.height;
            debriefRoot.anchoredPosition = Vector2.zero;
            var margin = rewardItems.margin; margin.w = height > 0 ? height + 28 : 0; rewardItems.margin = margin;
        }
        TextMeshProUGUI Text(Transform parent, float size)
        {
            var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            text.font = rewardItems.font; text.fontSize = size; text.color = rewardItems.color;
            text.alignment = TextAlignmentOptions.TopLeft; text.raycastTarget = false;
            return text;
        }
        DebriefCard MakeDebriefCard()
        {
            var root = new GameObject("Robot card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            root.SetParent(debriefRoot, false);
            var back = UITheme.Style(root.GetComponent<Image>(), UITheme.FlatCard, UITheme.PaperDeep); back.pixelsPerUnitMultiplier = 1.4f; back.raycastTarget = false;
            var column = root.GetComponent<VerticalLayoutGroup>(); column.padding = new RectOffset(22, 14, 10, 12); column.spacing = 6;
            column.childControlWidth = column.childControlHeight = true; column.childForceExpandWidth = true; column.childForceExpandHeight = false;
            var stripe = new GameObject("Stripe", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
            stripe.rectTransform.SetParent(root, false); stripe.GetComponent<LayoutElement>().ignoreLayout = true; stripe.raycastTarget = false;
            stripe.rectTransform.anchorMin = Vector2.zero; stripe.rectTransform.anchorMax = new Vector2(0, 1); stripe.rectTransform.pivot = new Vector2(0, .5f);
            stripe.rectTransform.sizeDelta = new Vector2(8, -16); stripe.rectTransform.anchoredPosition = new Vector2(8, 0); stripe.rectTransform.anchoredPosition = Vector2.zero;
            var title = Text(root, rewardItems.fontSize * .85f);
            // The share bar: a dark track with a fill whose width is this robot's damage over the top damage dealer's.
            var track = new GameObject("Share", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<Image>();
            track.rectTransform.SetParent(root, false); track.color = UITheme.Hex(0xDCCFB6); track.raycastTarget = false;
            track.GetComponent<LayoutElement>().preferredHeight = 6;
            var share = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            share.rectTransform.SetParent(track.rectTransform, false); share.raycastTarget = false;
            share.rectTransform.anchorMin = Vector2.zero; share.rectTransform.anchorMax = Vector2.one; share.rectTransform.sizeDelta = Vector2.zero;
            var advice = Text(root, rewardItems.fontSize * .76f); advice.color = UITheme.Hex(0x7A4E0C);
            var card = new DebriefCard { root = root, stripe = stripe, share = share, title = title, advice = advice };
            debriefCards.Add(card);
            root.gameObject.SetActive(false);
            return card;
        }
        // The tutorial's reward focus (1-1 E06a) ends just under the reward text, so the dialogue box below does not cover it.
        const float FocusMargin = 24;
        void FitRewardFocus()
        {
            if (!rewardFocus) return;
            rewardItems.ForceMeshUpdate();
            var card = (RectTransform)rewardFocus.parent;
            var textBottom = rewardItems.rectTransform.TransformPoint(new Vector3(0, rewardItems.textBounds.min.y));
            float bottom = card.InverseTransformPoint(textBottom).y - FocusMargin;
            rewardFocus.anchorMin = Vector2.zero; rewardFocus.anchorMax = Vector2.one;
            rewardFocus.offsetMax = Vector2.zero; rewardFocus.offsetMin = new Vector2(0, Mathf.Max(0, bottom - card.rect.yMin));
        }
        void RefreshRewardPanel(DefenseSimulation sim, bool reward)
        {
            claimButton.interactable = sim.Phase != BattlePhase.Victory || sim.CanAdvanceStage || battle.FromStageMap;
            bool retry = battle.CanRetryWave;
            SplitDefeatButtons(retry);
            claimLabel.text = reward ? (sim.WaveIndex + 1 == sim.Setup.Waves.Length ? "보상 수령 · 스테이지 완료" : "보상 수령 · 다음 준비") :
                // Two lines in one button: smaller and closer together, or the second line touched the button's edge.
                retry ? $"<size=88%>WAVE {sim.Checkpoint.Wave + 1} 다시 도전</size>\n<size=60%>배치·코드 그대로</size>" : sim.Phase != BattlePhase.Victory ? "이 스테이지 재도전" : battle.ReturnsToMap ? "스테이지 맵으로" : sim.CanAdvanceStage ? $"스테이지 {battle.Stage + 1}로 진행" : "4스테이지 완료";
            if (shownRewardPhase != sim.Phase || shownRewardWave != sim.WaveIndex || shownRewardStage != battle.Stage)
            {
                // Korean first; the banner keeps the English call as a small line above it.
                bool victory = sim.Phase == BattlePhase.Victory;
                string english = reward ? $"WAVE {sim.WaveIndex + 1} CLEAR" :
                    victory ? $"STAGE {battle.Stage} COMPLETE" : sim.ObjectiveFailed ? "MINIONS ESCAPED" : "CORE LOST";
                rewardTitle.text = reward ? $"웨이브 {sim.WaveIndex + 1} 방어 성공!" :
                    victory ? $"스테이지 {battle.Stage} 클리어!" : sim.ObjectiveFailed ? "보스 전에 작은 오류 코드를 놓쳤어요" : "코어가 무너졌어요";
                if (battle.PrototypeEnded) { english = "PROTOTYPE END"; rewardTitle.text = "프로토타입은 여기까지 개발되었어요!"; }
                if (shownRewardPhase != sim.Phase) ShowEndBanner($"<size=40%>{english}</size>\n{rewardTitle.text}", sim.Phase == BattlePhase.Defeat);
                // The victory sentence on two lines: in Pretendard Bold it no longer fits the card on one and left "다." alone.
                rewardItems.text = reward ? (sim.PendingDrops.Count == 0 && sim.PendingRobots.Count == 0 ? "지급할 보상이 없습니다." : "") :
                    (sim.Phase == BattlePhase.Victory ? battle.ReturnsToMap && !battle.PrototypeEnded ? $"{sim.Setup.Waves.Length}개 웨이브 방어 성공\n스테이지 맵에서 다음 스테이지를 선택하세요." : sim.CanAdvanceStage ? $"{sim.Setup.Waves.Length}개 웨이브 방어 성공\n보유 블록과 로봇을 다음 스테이지로 가져갑니다." : $"1~4스테이지, 총 {sim.Setup.CampaignWaves?.Sum(waves => waves.Length) ?? sim.Setup.Waves.Length}개 웨이브를 완료했습니다." : "방어 실패 · 배치와 코드를 바꿔 도전하세요") + $"\n\n처치 {sim.Kills}   /   돌파 {sim.Leaks}";
                if (sim.Phase == BattlePhase.Victory) rewardItems.text = StarLine(sim) + "\n\n" + rewardItems.text;
                if (battle.PrototypeEnded)
                    rewardItems.text = StarLine(sim) + $"\n\n스테이지 {battle.Stage} · {battle.Stage}-{sim.Setup.Waves.Length}까지가 지금 개발된 프로토타입이에요.\n다음 스테이지는 개발 중입니다.\n\n처치 {sim.Kills}   /   돌파 {sim.Leaks}";
                ShowRewardBlocks(reward ? sim.PendingDrops : null);
                // Robots rewarded (GameData/Award.md) as a line above the blocks, like a block with no palette item.
                if (reward && sim.PendingRobots.Count > 0)
                    rewardItems.text = string.Join("\n", sim.PendingRobots.GroupBy(r => r).Select(g => battle.RoleName(g.Key) + " 로봇   x" + g.Count())) + "\n" + rewardItems.text;
                ShowStars(sim);
                ShowDebrief(sim);
                ShowGuide(sim);
                Canvas.ForceUpdateCanvases(); rewardScroll.verticalNormalizedPosition = 1;
                FitRewardFocus();
            }
        }
    }
}

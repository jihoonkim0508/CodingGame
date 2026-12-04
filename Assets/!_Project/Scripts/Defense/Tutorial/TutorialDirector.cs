using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CodingGame.Defense
{
    // Runs the TutorialSequence for the current stage/wave: shows each step's dialogue, limits input through the bridge,
    // and advances on the next button or on signals from the game (ReportSuccess) and the simulation (TutorialWatcher).
    public sealed class TutorialDirector : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] TutorialInputBridge bridge;
        [SerializeField, Tooltip("The TutorialUI module: the dialogue box, the pointer, the system alert")] TutorialView ui;
        TutorialDialogueView view => ui ? ui.Dialogue : null;
        // 디버's dialogue box: the result card keeps clear of it (DefensePlayerHUD).
        public TutorialDialogueView DialogueView => view;
        // Optional: without them arrows are skipped and system lines use the dialogue box.
        TutorialPointer pointer => ui ? ui.Pointer : null;
        TutorialSystemAlert alert => ui ? ui.Alert : null;
        [SerializeField] TutorialSequence[] sequences = Array.Empty<TutorialSequence>();
        readonly TutorialWatcher watcher = new TutorialWatcher();
        readonly HashSet<string> launched = new HashSet<string>();
        // A retried wave (DefenseBattle.RetryWave) starts over without its lessons: they count as launched in the new session.
        bool skipRetried;
        public void SkipRetriedWave() => skipRetried = true;
        readonly HashSet<TutorialSequence> rejected = new HashSet<TutorialSequence>();
        readonly HashSet<string> duplicateEntries = new HashSet<string>();
        readonly HashSet<string> visitedText = new HashSet<string>();
        readonly HashSet<string> completedStep = new HashSet<string>();
        // Signals seen during the current wave; Poll and ReportSuccess say each one once, trigger steps may come later.
        readonly HashSet<string> signals = new HashSet<string>();
        readonly Dictionary<string, float> signalAt = new Dictionary<string, float>();
        int signalWave = -1;
        TutorialSequence active;
        DefenseSimulation session;
        int viewedStep, viewedText, progressStep;
        float stepEntered, targetsLostAt = -1;
        string pointedAt;
        // A line that moves on by itself: set once its text has finished typing (planner: no skipping the dot operator lines).
        float autoNextAt = -1;
        // holdSeconds: when the current line may move on (MaxValue while it still types), and an action that came too early.
        float heldUntil;
        TutorialStep held;
        // Free coding (1-2 C06, 1-4 D04): the player pressed next, so the guide is gone until the step is done.
        bool guideDismissed;
        bool pendingAutoSlot;
        string[] highlight = Array.Empty<string>(), focused = Array.Empty<string>();
        readonly List<Vector2> pathPoints = new List<Vector2>();
        bool targetsSeen;
        string shownText;
        bool initialized, bannerUp;
        TutorialDialogueInput dialogueInput;
        public int DialogueRevision { get; private set; }
        public bool DialogueInputCaptured => dialogueInput && dialogueInput.ConsumedThisFrame;
        public bool HasVisibleDialogue => IsActive && view.IsVisible;
        public bool CanUseDialogueShortcut => initialized && IsActive && view.IsVisible && view.CanAdvance &&
            !bannerUp && autoNextAt <= 0 && (!battle || !battle.HasDialogueBlockingWindow);
        public void AdvanceDialogueShortcut() { if (CanUseDialogueShortcut) NextText(); }
        // The code editor's open hint window (or 디버's gate): under a screen point, and what a press landed on. It closes only by
        // its ✕ or 힌트 (2026-12-04, '엑스를 눌러야만 없어지게 바꿔줘'), so a step's spotlight lets presses over it through (else a
        // hint opened while no line was up could hide a step's target with its ✕ out of reach), and a press on it does not count
        // as a click for the next line; a click off it does (DefenseBattle.HasDialogueBlockingWindow no longer lists the hint).
        public bool OverHintWindow(Vector2 screen) => battle && Editor && Editor.HintWindowContains(screen);
        public bool InHintWindow(GameObject part) => battle && Editor && Editor.InHintWindow(part);
        // While the Esc menu is open (it opens mid-tutorial too): no steps or timed lines; the timers go on where they were.
        // The Esc menu: the lesson waits. Its timers run on GameClock, which stands still meanwhile, so none needs shifting.
        public bool Paused { get; private set; }
        public void SetPaused(bool pause) => Paused = pause;
        // Waiting for a trigger hides the dialogue and leaves the game free; a system banner still holds input.
        public bool IsActive => active && view && (view.IsVisible || bannerUp || guideDismissed);
        // A lesson is loaded, shown or not (its hidden free-play steps still point at robots and the road).
        public bool HasSequence => active;
        public bool BlocksGameplayInput => IsActive && InputLimited;
        public bool BlocksPreview => BlocksGameplayInput && !AllowPreview;
        // Tutorial off, idle, or with input limiting disabled in the developer options.
        bool Unrestricted => !initialized || !IsActive || !InputLimited;
        bool InputLimited => !battle || battle.Simulation == null || battle.Simulation.Options.tutorialInput;
        public bool PauseBattle => IsActive && bridge && bridge.PauseBattle;
        public float BattlePace => PauseBattle ? 0 : Rushing ? rushPace : IsActive && bridge && bridge.SlowBattle ? .2f : 1f;
        // The tutorial's rush sets the pace by itself, over the player's speed (DefenseBattle.Pace).
        public bool Rushing => rushPace > 1;
        float rushPace = 1, rushStart = -1; double rushOut = -1; bool rushReached, rushWithoutGuide;
        // rushTank (1-1 E05a, E05): the tank-bodied enemy meant to get through walks the rest fast. Once it has been in a
        // robot's reach and left it, with no other enemy on the road, 2 s of battle time later the pace eases from 1x to
        // 5x over 2.5 s and stays there until it is off the road (the leak), then 1x at once.
        void UpdateRush(TutorialStep step)
        {
            bool tankInReach = false, onlyTanks = true; int onRoad = 0;
            foreach (var e in session.Enemies)
            {
                if (!e.Active) continue;
                onRoad++;
                if (e.Spec.type != EnemyType.Tank) { onlyTanks = false; continue; }
                if (!tankInReach) foreach (var r in session.Robots)
                    if (System.Numerics.Vector2.DistanceSquared(e.Position, r.Position) <= r.Range * r.Range) { tankInReach = true; break; }
            }
            rushReached |= tankInReach;
            bool on = (rushWithoutGuide || step?.rushTank == true) && !IsActive && session.Phase == BattlePhase.Running && rushReached && !tankInReach &&
                onRoad > 0 && onlyTanks;
            if (!on) { StopRush(); return; }
            if (rushOut < 0) rushOut = session.Time;
            if (session.Time - rushOut < 2) return;
            if (rushStart < 0) rushStart = GameClock.Now;
            rushPace = Mathf.Lerp(1, 5, Mathf.SmoothStep(0, 1, (GameClock.Now - rushStart) / 2.5f));
        }
        void StopRush()
        {
            rushOut = -1; rushStart = -1; rushPace = 1;
        }
        public bool SpeedControlAvailable => battle && battle.SpeedUnlocked;
        public bool AllowPreview => IsActive && bridge && bridge.AllowPreview;
        public IReadOnlyList<TutorialSequence> Sequences => sequences;
        // The line on screen lights this target (1-2 A00a: the robot's 레벨업 shows while it is told about).
        public bool Focused(string key) => initialized && IsActive && view.IsVisible && Array.IndexOf(focused, key) >= 0;
        // The dialogue on screen asks the game to make this target glow (e.g. Robot.Range.0).
        public bool Highlighted(string key) => initialized && IsActive && view.IsVisible && Array.IndexOf(highlight, key) >= 0;
        TutorialStep Current => active && progressStep < active.steps.Length ? active.steps[progressStep] : null;
        DefenseCodeEditor Editor => battle.CodeEditor;

        void Start()
        {
            // The TutorialUI module switched off in the scene: no lessons are shown, the battle plays without them.
            if (ui && !ui.isActiveAndEnabled) { if (bridge) bridge.SetStep(null); enabled = false; return; }
            if (!battle || !bridge || !view) { DisableWithError("Battle, Bridge, View 참조를 연결하세요."); return; }
            try
            {
                bridge.Initialize(this); bridge.Completed += CompleteAction;
                bridge.SetEditorAreas((key, corners) => Editor && Editor.TryGetTutorialCorners(key, corners));
                bridge.SetPassThrough(OverHintWindow);
                view.Initialize(PreviousText, NextText);
                dialogueInput=GetComponent<TutorialDialogueInput>();
                if(!dialogueInput)dialogueInput=gameObject.AddComponent<TutorialDialogueInput>();
                dialogueInput.Initialize(this);
                session = battle.Simulation;
                initialized = true;
            }
            catch (Exception error) { DisableWithError(error.Message); }
        }

        void DisableWithError(string message)
        {
            Debug.LogError(name + ": 튜토리얼 비활성화 — " + message, this);
            if (bridge) bridge.SetStep(null);
            if (view) view.Hide();
            enabled = false;
        }

        void Update()
        {
            if (!initialized || Paused || GameFlow.Loading) return; // the first line and its voice start when the scene shows
            bridge.SetInputLimited(InputLimited);
            // Lessons off (the default): a lesson still loaded (turned off mid-way) is finished once, then nothing runs per frame.
            // Every step's UI, hint and bridge step is set only while a lesson is loaded, so none is left without one.
            if (battle.Simulation != null && !battle.Simulation.Options.tutorial) { if (active) Finish(); return; }
            if (session != battle.Simulation)
            {
                Finish(); session = battle.Simulation; launched.Clear(); rejected.Clear(); duplicateEntries.Clear(); visitedText.Clear(); completedStep.Clear();
                signalWave = -1;
                if (skipRetried && session != null)
                    foreach (var s in sequences) if (s && s.stage == battle.Stage && s.wave == session.WaveIndex + 1) launched.Add(s.sequenceId);
                skipRetried = false;
            }
            if (session == null) return;
            if (session.WaveIndex != signalWave)
            {
                signals.Clear(); signalAt.Clear(); signalWave = session.WaveIndex;
                rushReached = rushWithoutGuide = false;
                StopRush();
            }
            var step = Current;
            var polled = watcher.Poll(session, step != null && step.completionSignal == TutorialSignals.ProgramMatches ? step.expectedCode : null, step?.robotIndex ?? 0);
            for (int i = 0; i < polled.Count; i++) Signal(polled[i]);
            UpdateRush(active ? Current : null);
            if (active) { Tick(); return; }
            var phase = EntryPhase(session.Phase);
            if (phase == null) return;
            TutorialSequence match = null; int matches = 0;
            foreach (var s in sequences)
                if (s && s.enabled && s.stage == battle.Stage && s.wave == session.WaveIndex + 1 && s.entryPhase == phase) { match ??= s; matches++; }
            if (matches > 1)
            {
                string key = battle.Stage + "-" + (session.WaveIndex + 1) + "-" + phase;
                if (duplicateEntries.Add(key)) Debug.LogError("튜토리얼 시퀀스 중복: " + key, this);
                return;
            }
            if (matches == 0 || rejected.Contains(match) || launched.Contains(match.sequenceId)) return;
            if (!Validate(match)) { rejected.Add(match); return; }
            Begin(match);
        }

        void Tick()
        {
            var step = Current;
            if (step == null) return;
            if (jumping)
            {
                // Every target on screen, editor ones too (TargetsAvailable counts an editor position as there while the editor is shut).
                if (progressStep == 0 || step.kind == TutorialStepKind.ActionGuide && step.targetKeys.All(k => bridge.TryGetArea(k, out _))) jumping = false;
                else if (GameClock.Now - stepEntered > .5f)
                {
                    int back = progressStep - 1;
                    while (back > 0 && active.steps[back].kind != TutorialStepKind.ActionGuide) back--;
                    Enter(back); return;
                }
            }
            // A disconnected line can be reattached while the guide stays open.
            // Retry only until the slot is available, so later clicks keep their selection.
            if (pendingAutoSlot && viewedStep == progressStep && Editor)
                pendingAutoSlot = !Editor.SelectTutorialSlot(step.autoSelectSlot);
            if (step.completionSignal == TutorialSignals.ConditionBuilt && Editor &&
                Editor.LooseExpressions().Any(text => Same(text, step.expectedCode))) Signal(TutorialSignals.ConditionBuilt);
            if (step.completionSignal == TutorialSignals.SlotFilled && Editor && Editor.SlotFilled(step.expectedCode)) Signal(TutorialSignals.SlotFilled);
            if (step.completionSignal == TutorialSignals.CodeLinePlaced && Editor && Editor.CodeLinePlaced(step.expectedCode)) Signal(TutorialSignals.CodeLinePlaced);
            if (step.completionSignal == TutorialSignals.SlotSelected && Editor && Editor.SlotSelected(step.expectedCode)) Signal(TutorialSignals.SlotSelected);
            if (step.completionSignal == TutorialSignals.DraftValueMatches && Editor && Editor.DraftValueMatches(step.expectedCode)) Signal(TutorialSignals.DraftValueMatches);
            if (step.completionSignal == TutorialSignals.ConditionBuilt && Editor && Editor.ConditionMatches(step.expectedCode)) Signal(TutorialSignals.ConditionBuilt);
            if (Current != step) return;
            // A preview strike can occur while the dialogue is opening. Keep that result for this step
            // so the player does not have to wait for the looping demonstration to strike again.
            if (step.kind == TutorialStepKind.ActionGuide && step.completionMode == TutorialCompletionMode.ExternalSignal &&
                (step.completionSignal == TutorialSignals.PreviewSingleHit || step.completionSignal == TutorialSignals.PreviewMultiHit) &&
                signals.Contains(step.completionSignal) && viewedStep == progressStep && !view.IsTyping)
            { CompleteAction(step); return; }
            if (!string.IsNullOrWhiteSpace(step.skipIf) && signals.Contains(step.skipIf) && Triggered(step) && viewedStep == progressStep) { Enter(progressStep + 1); return; }
            if (!Triggered(step))
            {
                // No leak before the wave ended: a "show on leak" line never comes, so move on (WaveCleared steps still show).
                if (signals.Contains(TutorialSignals.WaveCleared)) { Enter(progressStep + 1); return; }
                Hide(); return;
            }
            if (!view.IsVisible && !bannerUp && !guideDismissed) { ShowText(true); return; }
            // Opening the hint is the player's own help: the highlight and the arrow step aside (planner).
            if (Editor && Editor.HintOpen) bridge.Dismiss();
            if (autoNextAt == float.MaxValue && !view.IsTyping) autoNextAt = GameClock.Now + step.autoAdvance;
            if (heldUntil == float.MaxValue && !view.IsTyping) heldUntil = GameClock.Now + step.holdSeconds;
            if (held == step && GameClock.Now >= heldUntil) { held = null; CompleteAction(step); return; }
            if (autoNextAt > 0 && autoNextAt != float.MaxValue && GameClock.Now >= autoNextAt) { autoNextAt = -1; Enter(progressStep + 1); return; }
            // The banner faded: same as pressing next (ShowText resets bannerUp for the following line).
            if (bannerUp && alert && !alert.IsShowing) { NextText(); return; }
            UpdatePointer(step);
            FollowEditor();
            AvoidTargets(step);
            // Reading an earlier line turns the step's actions off, so its targets (the robot menu) hide; that is not a loss.
            if (step.kind != TutorialStepKind.ActionGuide || completedStep.Contains(step.stepId) || viewedStep != progressStep)
            { targetsLostAt = -1; return; }
            // Targets such as the robot menu appear a frame after the step starts; only a target that was there and stays gone ends the tutorial.
            if (bridge.TargetsAvailable(step)) { targetsSeen = true; targetsLostAt = -1; }
            else if (targetsSeen && targetsLostAt < 0) targetsLostAt = GameClock.Now;
            else if (targetsSeen && GameClock.Now - targetsLostAt > 1)
            {
                Debug.LogError($"튜토리얼 중단 [{active.sequenceId}/{step.stepId}]: 대상이 사라졌습니다.", active);
                Finish();
            }
        }

        static bool Same(string a, string b) => Regex.Replace(a ?? "", @"\s", "") == Regex.Replace(b ?? "", @"\s", "");
        bool Triggered(TutorialStep step)
        {
            // The first attack can still be cooling down when an enemy enters range. Do not pause the battle
            // for the Play instruction until the robot can actually accept that press.
            if (active && active.sequenceId == "1-1" && step.stepId == "E03b" &&
                (TutorialWatcher.TeachingRobot(session) is not RobotState robot || !session.CanInvoke(robot.Id))) return false;
            return string.IsNullOrWhiteSpace(step.trigger) || signals.Contains(step.trigger) && GameClock.Now - signalAt[step.trigger] >= step.triggerDelay;
        }
        void Remember(string signal) { if (signals.Add(signal)) signalAt[signal] = GameClock.Now; }

        // A signal from the game or the watcher: remember it for trigger steps and complete an action step waiting on it.
        void Signal(string signal)
        {
            Remember(signal);
            var step = Current;
            if (step != null && step.kind == TutorialStepKind.ActionGuide && step.completionMode == TutorialCompletionMode.ExternalSignal &&
                step.completionSignal == signal && viewedStep == progressStep && Triggered(step)) CompleteAction(step);
        }

        void UpdatePointer(TutorialStep step)
        {
            if (!pointer) return;
            Rect area = default; string chosen = null;
            bool show = viewedStep == progressStep && !completedStep.Contains(step.stepId) && !string.IsNullOrWhiteSpace(step.pointerKey) && !(Editor && Editor.HintOpen) && LivePointer(step) is string live &&
                GameClock.Now - stepEntered >= step.pointerDelay && bridge.TryGetArea(live, out area, out chosen);
            // Slots under or inside a code line are pointed at from below; from above the arrow would cover the line above. Palette
            // blocks from their right: from above the arrow sat on the category tabs (play test), from below it covered the next
            // block (2-1 B01's while True read as def func_1(), 2026-12-04).
            if (show) pointer.Show(view ? view.Portrait : null, area, chosen.Contains(".After.") || chosen.Contains(".Arg.") || chosen.Contains(".Name.") || chosen.Contains(".Option.") || chosen.Contains(".Body"),
                chosen.StartsWith(TutorialKeys.PalettePrefix, StringComparison.Ordinal)); else pointer.HideArrow();
            UpdateDragDemo(step);
            UpdateRoutePath();
            // Once the arrow moves to an empty argument slot, open the values tab, where the variables to drop in are.
            if (show && chosen != pointedAt && chosen.Contains(".Arg.") && Editor) Editor.RevealPalette(TutorialKeys.PalettePrefix + "Variable");
            if (show) pointedAt = chosen;
        }

        // A dialogue that covers what the step points at or waits on moves to the other edge (top or bottom) when it covers less
        // there. Checked every frame, both ways: targets such as the robot menu or the reward panel appear after the line does,
        // and a line raised for a target can end up over it (2-1 A04: the shooter's arrow hidden under the top line while the
        // bottom one only touched its outline). Over the result panel the HUD keeps the line at the top
        // (DefensePlayerHUD.ClearOfTutorialLine).
        void AvoidTargets(TutorialStep step)
        {
            if (!view.IsVisible || view.IsCentered || view.Moving || viewedStep != progressStep || completedStep.Contains(step.stepId)) return;
            if (view.AtTop && session != null && (session.Phase == BattlePhase.Reward || session.Phase == BattlePhase.Victory || session.Phase == BattlePhase.Defeat)) return;
            float here = Covered(step);
            if (here <= 0) return;
            var from = view.Panel.localPosition; bool top = view.AtTop;
            view.Place(top ? TutorialDialoguePosition.Bottom : TutorialDialoguePosition.Top);
            float there = Covered(step);
            if (there >= here) { view.Place(top ? TutorialDialoguePosition.Top : TutorialDialoguePosition.Bottom); there = here; }
            // A little still covered (a robot between the two places): the line steps that far further off towards its edge when
            // that clears it, within the room past its usual place (the bottom sits 170 above the screen's edge, the top 96 under it).
            if (there > 0 && there + 8 <= NudgeMax) view.Panel.anchoredPosition += new Vector2(0, (view.AtTop ? 1 : -1) * (there + 8));
            if ((view.Panel.localPosition - from).sqrMagnitude > 1) view.SlideFrom(from);
        }
        const float NudgeMax = 60;
        // Over the open code editor the line keeps right of its stats card, at the screen's bottom edge (the HUD bar is hidden
        // under the editor); it moves there or back when the editor opens or closes under a line.
        void FollowEditor()
        {
            bool open = Editor && Editor.IsOpen;
            if (view.OverEditor == open) return;
            view.OverEditor = open;
            if (view.IsVisible && !view.IsCentered) view.Place(view.AtTop ? TutorialDialoguePosition.Top : TutorialDialoguePosition.Bottom);
        }
        // How far the dialogue reaches into what the player must see (spotlight-local height, 0 when clear): what the arrow
        // points at with the outline drawn round it, and the arrow; without an arrow, the step's targets. (Next to an arrow the
        // targets are large areas such as the whole code area, which no placement clears.)
        float Covered(TutorialStep step)
        {
            var panel = bridge.ToLocal(view.Panel);
            float pad = step.highlightPadding, most = 0;
            void Add(Rect r) { if (r.Overlaps(panel)) most = Mathf.Max(most, Mathf.Min(r.yMax, panel.yMax) - Mathf.Max(r.yMin, panel.yMin)); }
            void AddKey(string key) { if (bridge.TryGetArea(key, out var area)) Add(Rect.MinMaxRect(area.xMin - pad, area.yMin - pad, area.xMax + pad, area.yMax + pad)); }
            if (!string.IsNullOrWhiteSpace(step.pointerKey)) AddKey(step.pointerKey);
            else if (step.targetKeys != null) foreach (var key in step.targetKeys) AddKey(key);
            if (pointer && pointer.IsVisible) Add(pointer.ArrowArea);
            return most;
        }

        // While the road is focused, arrows run along it from the entrance to the core, once it is drawn.
        void UpdateRoutePath()
        {
            pathPoints.Clear();
            if (view.IsVisible && Array.IndexOf(focused, TutorialKeys.Route) >= 0 && bridge.RoadDrawn)
                foreach (var world in battle.TutorialRoutePath())
                    if (bridge.ToLocal(world, out var local)) pathPoints.Add(local);
            if (pathPoints.Count > 1) pointer.ShowPath(pathPoints); else pointer.HidePath();
        }

        // The arrow on a palette block whose every demo slot is filled has nothing left to show (2-6 C03b's get_my_pos()): of a
        // pointer "a|b" the options still to drag are left, so the arrow moves on to the next block (null: none left).
        string LivePointer(TutorialStep step)
        {
            var keys = TutorialInputBridge.Options(step.pointerKey);
            var demos = TutorialInputBridge.Options(step.dragDemo ?? "");
            int live = 0, count = 0;
            for (int k = 0; k < keys.Length; k++)
            {
                bool demoed = false, done = true;
                if (Editor)
                    foreach (var pair in demos)
                    {
                        var ends = TutorialInputBridge.Options(pair, '>');
                        if (ends.Length != 2 || ends[0] != keys[k]) continue;
                        demoed = true; if (done) done = Editor.DemoDone(ends[1]);
                    }
                if (demoed && done) continue;
                count++; live |= 1 << k; // ponytail: a pointer of more than 32 options would need a wider mask
            }
            if (count == 0) return null;
            if (count == keys.Length) return step.pointerKey; // the same options, as TryGetArea reads them
            var at = (step.pointerKey, live);
            if (!livePointers.TryGetValue(at, out var joined))
            {
                var kept = new List<string>();
                for (int k = 0; k < keys.Length; k++) if ((live & 1 << k) != 0) kept.Add(keys[k]);
                livePointers[at] = joined = string.Join("|", kept);
            }
            return joined;
        }
        readonly Dictionary<(string, int), string> livePointers = new Dictionary<(string, int), string>();
        // The first "palette>slot" pair with both ends on screen and its slot still empty plays as a drag demo until the step is done;
        // with block coding known none plays, but the slot is still boxed at the block's size (2-1 B01's box ran past def's body).
        void UpdateDragDemo(TutorialStep step)
        {
            if (viewedStep == progressStep && !completedStep.Contains(step.stepId) && !string.IsNullOrWhiteSpace(step.dragDemo) && Editor && !StageMap.StageProgress.BlockCoding)
                foreach (var pair in TutorialInputBridge.Options(step.dragDemo))
                {
                    var ends = TutorialInputBridge.Options(pair, '>');
                    if (ends.Length == 2 && !Editor.DemoDone(ends[1]) && Editor.TutorialPaletteItem(ends[0]) is RectTransform item &&
                        bridge.TryGetArea(ends[0], out var from) && bridge.TryGetArea(ends[1], out var to))
                    { pointer.ShowDrag(item, from, to); return; }
                }
            pointer.HideDrag();
        }

        static TutorialEntryPhase? EntryPhase(BattlePhase phase)
        {
            if (phase == BattlePhase.Ready) return TutorialEntryPhase.Preparation;
            if (phase == BattlePhase.Running || phase == BattlePhase.Paused) return TutorialEntryPhase.Battle;
            if (phase == BattlePhase.Reward) return TutorialEntryPhase.Reward;
            return null;
        }

        bool Validate(TutorialSequence sequence, bool standalone = false)
        {
            if (string.IsNullOrWhiteSpace(sequence.sequenceId) || sequence.stage < 1 || sequence.wave < 1 || sequence.steps == null || sequence.steps.Length == 0 || sequence.typeSpeed < 1f || sequence.typeSpeed > 40f)
                return Invalid(sequence, "시퀀스 ID, 대사, 단계 또는 타이핑 속도를 확인하세요.");
            if (!standalone && sequences.Count(item => item && item.sequenceId == sequence.sequenceId) != 1)
                return Invalid(sequence, "sequenceId가 중복됐습니다.");
            var stepIds = new HashSet<string>();
            foreach (var step in sequence.steps)
            {
                if (step == null || string.IsNullOrWhiteSpace(step.stepId) || !stepIds.Add(step.stepId) || step.texts == null || step.texts.Length == 0 ||
                    step.texts.Any(t => t == null || string.IsNullOrWhiteSpace(t.textId))) return Invalid(sequence, "단계/대사 ID와 문장을 확인하세요.");
                if (step.texts.Select(t => t.textId).Distinct().Count() != step.texts.Length)
                    return Invalid(sequence, "한 단계 안에서 textId가 중복됐습니다.");
                if (step.texts.SelectMany(t => t.focusKeys ?? Array.Empty<string>()).Any(k => !bridge.HasTarget(k)))
                    return Invalid(sequence, $"{step.stepId}: 집중 대상 키를 Bridge에 연결하세요.");
                if (step.kind != TutorialStepKind.ActionGuide) continue;
                if (step.completionMode == TutorialCompletionMode.Unconfigured || step.targetKeys == null || step.targetKeys.Length == 0 ||
                    step.targetKeys.Any(k => string.IsNullOrWhiteSpace(k) || !bridge.HasTarget(k))) return Invalid(sequence, $"{step.stepId}: 행동유도 조건과 대상 키를 Bridge에 연결하세요.");
                if (step.completionMode == TutorialCompletionMode.ExternalSignal && string.IsNullOrWhiteSpace(step.completionSignal))
                    return Invalid(sequence, "완료 신호를 지정하세요.");
                if (step.completionMode == TutorialCompletionMode.DragDrop &&
                    (string.IsNullOrWhiteSpace(step.sourceKey) || string.IsNullOrWhiteSpace(step.destinationKey) ||
                     !bridge.HasTarget(step.sourceKey) || !bridge.HasTarget(step.destinationKey) ||
                     !step.targetKeys.Contains(step.sourceKey) || !step.targetKeys.Contains(step.destinationKey)))
                    return Invalid(sequence, "드래그 출발·도착 대상을 연결하세요.");
            }
            return true;
        }

        bool Invalid(TutorialSequence sequence,string message)
        { Debug.LogError($"튜토리얼 설정 오류 [{sequence.sequenceId}]: {message}", sequence); return false; }

        void Begin(TutorialSequence sequence)
        {
            // Step ids repeat across waves (A05a in 1-2 and 1-3), so completion is per sequence run.
            launched.Add(sequence.sequenceId); shownText = null; completedStep.Clear();
            // The player's coding experience (asked after the title) leaves out what they know; the robots a left-out step
            // would have stood are stood now (only a lesson left out up to its end drops one: TutorialSequenceBuilder checks).
            var shown = sequence.ForExperience(Mathf.Max(0, StageMap.StageProgress.Experience), StageMap.StageProgress.BlockCoding, out var dropped);
            rushWithoutGuide = dropped.Any(step => step.rushTank) && !shown.steps.Any(step => step.rushTank);
            if (shown != sequence) copies.Add(shown);
            if (Editor) foreach (var step in dropped) Place(step);
            if (shown.steps.Length == 0) return;
            active = shown;
            int start = 0;
            if (sequence.sequenceId == jumpSequence)
            {
                start = Mathf.Max(0, Array.FindIndex(shown.steps, s => s.stepId == sequence.steps[jumpStep].stepId));
                jumping = shown.steps[start].kind == TutorialStepKind.ActionGuide; jumpSequence = null;
            }
            Enter(start);
        }
        // Lessons cut down for the player's experience, made at run time.
        readonly List<TutorialSequence> copies = new List<TutorialSequence>();

        // A developer jump (the F1 panel's dialogue id): the sequence opens at that step. An action whose target is not on
        // screen yet (no robot placed, the editor closed) steps back to the previous action until one can be done; the lines
        // after it then play in order up to the one asked for.
        string jumpSequence; int jumpStep; bool jumping;
        public void JumpWhenBegun(string sequenceId, int step) { jumpSequence = sequenceId; jumpStep = step; }
        // A developer jump built from the wave table (DefenseBattle.DeveloperJump, DeveloperLoadCache), on its new session: the
        // wave's lessons count as begun, so none starts over the robots the table placed (sequence null: none shown, 캐싱
        // 불러오기). A battle the jump has started runs headless, each robot called again once its code has ended with an enemy
        // in reach (the ideal play's 실행), until the trigger of the line or of the last line before it with one has come (or
        // the wave is over); then the line opens.
        public void JumpFromTable(TutorialSequence sequence, int step)
        {
            if (!initialized) return;
            Finish(); session = battle.Simulation; jumpSequence = null; jumping = false;
            StopRush(); rushReached = rushWithoutGuide = false;
            launched.Clear(); launched.UnionWith(sequences.Where(q => q && q.stage == battle.Stage && q.wave == session.WaveIndex + 1).Select(q => q.sequenceId));
            rejected.Clear(); duplicateEntries.Clear(); visitedText.Clear(); completedStep.Clear();
            signals.Clear(); signalAt.Clear(); signalWave = session.WaveIndex;
            watcher.Poll(session);
            if (!sequence) return;
            if (session.Phase == BattlePhase.Running)
            {
                Remember(TutorialSignals.BattleStarted);
                string wait = sequence.steps.Take(step + 1).Select(s => s.trigger).LastOrDefault(t => !string.IsNullOrWhiteSpace(t));
                for (int tick = 0; wait != null && !signals.Contains(wait) && session.Phase == BattlePhase.Running && tick < 60 * 900; tick++)
                {
                    session.Advance(DefenseSimulation.TickDuration);
                    foreach (var bot in session.Robots.ToArray())
                        if (session.CanInvoke(bot.Id) && session.Enemies.Any(e => e.Active && System.Numerics.Vector2.DistanceSquared(e.Position, bot.Position) <= bot.Range * bot.Range))
                            session.Invoke(bot.Id);
                    foreach (var signal in watcher.Poll(session)) Remember(signal);
                }
            }
            active = sequence; shownText = null;
            Enter(step);
        }

        // Makes step index the progress step: applies its entry effects, then shows it unless it waits for a trigger.
        void Enter(int index)
        {
            if (index >= active.steps.Length) { Finish(); return; }
            progressStep = viewedStep = index; viewedText = 0; stepEntered = GameClock.Now; guideDismissed = false;
            targetsSeen = false; targetsLostAt = -1;
            if (pointer) pointer.Hide();
            var step = active.steps[index];
            if (Editor) Editor.TutorialDemo = step.dragDemo;
            if (step.completionSignal == TutorialSignals.PreviewSingleHit || step.completionSignal == TutorialSignals.PreviewMultiHit)
                signals.Remove(step.completionSignal);
            // Only a run ending from now on counts (an earlier 실행 or the battle start's run has ended already).
            if (step.trigger == TutorialSignals.PlayEnded) { signals.Remove(step.trigger); watcher.ForgetRuns(); }
            held = null; heldUntil = step.holdSeconds > 0 ? float.MaxValue : 0;
            pendingAutoSlot = false;
            ApplyEntry(step);
            // ShowText / Hide set the bridge step.
            if (Triggered(step)) ShowText(true); else Hide();
        }

        void ApplyEntry(TutorialStep step)
        {
            if (!Editor) return;
            var robot = TutorialWatcher.Robot(session, step.robotIndex); // the robot before this step stands one, as it always was
            Place(step);
            if (step.closeEditor) Editor.Close(false);
            if (step.clearProgram && robot != null) Editor.ClearRobotProgram(robot.Id);
            if (step.openEditor && robot != null) { Editor.Close(false); Editor.Open(robot.Id); }
            if (step.prepareBaselineExample) Editor.PrepareBaselineExample();
            if (step.prepareDistanceExample) Editor.PrepareDistanceExample();
            if (!string.IsNullOrEmpty(step.prepareExample)) Editor.PrepareExample(step.prepareExample);
            if (step.restartPreview) Editor.RestartPreview(TutorialSpotlight.IntroTotal); // the demo starts once the spotlight has reached it
            if (!string.IsNullOrEmpty(step.autoSelectSlot) && !Editor.SelectTutorialSlot(step.autoSelectSlot))
            {
                pendingAutoSlot = true;
                Editor.Panel.ShowMessage("안내할 값 칸을 찾을 수 없습니다. 필요한 블록을 시작 위치에 연결하고 값 칸을 확인해 주세요.");
            }
        }

        void Place(TutorialStep step)
        {
            // As many shooters as the step's robot needs (NthOf: Stage 4's second or third shooter).
            if (step.placeShooter) battle.PlaceLessonRobot(RobotRole.Ranged, false, TutorialKeys.NthIn(step.robotIndex) + 1);
            if (step.placeWarrior) battle.PlaceLessonRobot(RobotRole.Melee, step.robotIndex < 0);
            if (step.placeTank) battle.PlaceLessonRobot(RobotRole.Tank);
        }

        string TextKey(TutorialStep step, TutorialText text) => active.sequenceId + "/" + step.stepId + "/" + text.textId;
        // The script's emphasis (<b>) is bold, a size up and yellow (draft 7 of ten, MDA 180); code is teal and the concepts
        // gold inside it as anywhere else.
        const string Emphasis = "<b><size=118%><color=#FFD43B>$1</color></size></b>";
        static string Code(string text) => Regex.Replace(Regex.Replace(Regex.Replace(text ?? "", "<b>(.*?)</b>", Emphasis, RegexOptions.Singleline),
            "`([^`]+)`", "<b><color=#88D4CA>$1</color></b>"),
            "(변수|조건문|조건식|반복문|점\\(\\.\\))", "<b><color=#D9BB7D>$1</color></b>");

        void ShowText(bool firstVisit)
        {
            DialogueRevision++;
            var step = active.steps[viewedStep]; var text = step.texts[viewedText];
            string key = TextKey(step,text);
            // The second half of a two-step action repeats the same line; do not type it again.
            bool animate = firstVisit && !visitedText.Contains(key) && text.text != shownText;
            visitedText.Add(key); shownText = text.text;
            bridge.SetStep(active.steps[progressStep], viewedStep == progressStep);
            var focus = text.focusKeys ?? Array.Empty<string>();
            // Open the palette tab holding what this line shows or the arrow points at (1-3 C03's comparison sits in another tab).
            if (Editor) foreach (var target in focus.Concat((step.pointerKey ?? "").Split('|').Select(k => k.Trim()))) Editor.RevealPalette(target);
            pointedAt = null;
            bridge.SetFocus(focus);
            highlight = text.highlightKeys ?? Array.Empty<string>(); focused = focus;
            bool system = IsAlert(text);
            // Spoken when it first appears or when the player pages back to it, not when a line only repeats.
            string voice = animate || !firstVisit ? text.text : null;
            if (system)
            {
                // The alarm (red banner, cards, sound) belongs to 1-1 only (12차 119); elsewhere the line passes unseen, and
                // Update moves on next frame because no banner is showing.
                view.Hide(); bannerUp = true;
                if (AlarmLesson) alert.Show(text.text, step.alertCards, view.Speak(voice));
                return;
            }
            bannerUp = false;
            view.OverEditor = Editor && Editor.IsOpen;
            view.Show(active, step.dialoguePosition, Code(text.text), animate, text.speaker, voice);
            view.SetDebugId(active.sequenceId + "." + step.stepId);
            // Only the opening lines sit in the middle; every other line keeps to its edge, away from what it points at
            // (2026-12-03: explanation lines in the middle covered the robot just placed, 2-1 A03).
            view.SetCentered(step.introEntrance);
            autoNextAt = step.autoAdvance > 0 && viewedStep == progressStep ? float.MaxValue : -1;
            bool previous = HasPreviousText() && !Waiting;
            bool next = viewedText + 1 < step.texts.Length || viewedStep < progressStep || step.kind != TutorialStepKind.ActionGuide || completedStep.Contains(step.stepId) ||
                step.dismissable;
            if (autoNextAt > 0) next = false;
            view.SetNavigation(previous,next, step.kind == TutorialStepKind.ActionGuide, step.dismissable, autoNextAt > 0);
        }

        // Waiting for a trigger: no dialogue, no spotlight, no click blocking until the signal comes.
        void Hide()
        {
            if (view.IsVisible) view.Hide();
            bannerUp = false;
            bridge.SetStep(null);
            if (pointer) pointer.Hide();
        }

        // The player owes the current step an action: going back would hide the targets it asks for (planner request, 1-2 A05).
        bool Waiting => active && viewedStep == progressStep && progressStep < active.steps.Length &&
            active.steps[progressStep].kind == TutorialStepKind.ActionGuide && !completedStep.Contains(active.steps[progressStep].stepId);
        bool IsAlert(TutorialText text) => alert && text.speaker == TutorialSignals.SystemSpeaker;
        bool AlarmLesson => active && active.stage == 1 && active.wave == 1;
        bool HasPreviousText()
        {
            for (int s = viewedStep; s >= 0; s--)
                for (int t = s == viewedStep ? viewedText - 1 : active.steps[s].texts.Length - 1; t >= 0; t--)
                    if (!IsAlert(active.steps[s].texts[t])) return true;
            return false;
        }
        void PreviousText()
        {
            if (!IsActive || Waiting) return;
            if (view.IsTyping) view.FinishTyping();
            // Warning banners play once: going back steps over them to the line before (planner, 1-1 E01).
            int step = viewedStep, text = viewedText;
            do
            {
                if (text > 0) text--;
                else if (step > 0) { step--; text = active.steps[step].texts.Length - 1; }
                else return;
            } while (IsAlert(active.steps[step].texts[text]));
            viewedStep = step; viewedText = text;
            ShowText(false);
        }

        void NextText()
        {
            if (!IsActive || bannerUp && alert && alert.IsShowing) return;
            var step = active.steps[viewedStep];
            if (autoNextAt > 0) return;
            if (view.IsTyping) { DialogueRevision++; view.FinishTyping(); return; }
            if (Waiting && step.dismissable) { bridge.Dismiss(); view.Hide(); guideDismissed = true; return; }
            if (viewedText + 1 < step.texts.Length) { viewedText++; ShowText(true); return; }
            if (viewedStep < progressStep)
            {
                do { viewedStep++; viewedText = 0; } while (viewedStep < progressStep && IsAlert(active.steps[viewedStep].texts[0]));
                ShowText(!visitedText.Contains(TextKey(active.steps[viewedStep],active.steps[viewedStep].texts[0]))); return;
            }
            if (viewedStep != progressStep || step.kind == TutorialStepKind.ActionGuide && !completedStep.Contains(step.stepId)) return;
            Enter(progressStep + 1);
        }

        void CompleteAction(TutorialStep step)
        {
            if (!active || progressStep >= active.steps.Length || active.steps[progressStep] != step) return;
            if (!string.IsNullOrEmpty(step.requiredSlotBlock) && (!Editor || !Editor.SlotFilled(step.requiredSlotBlock))) return;
            if (step.holdSeconds > 0 && GameClock.Now < heldUntil) { held = step; return; }
            if (!completedStep.Add(step.stepId)) return;
            if ((step.completionSignal == TutorialSignals.ProgramMatches || step.completionSignal == TutorialSignals.DraftValueMatches) && Editor) Editor.FinishTutorialInput();
            Enter(progressStep + 1);
        }

        // A hidden step's wait frees the game, but not a button a step still to come asks for (1-1: 실행 pressed before E03b
        // or E03c called the function again, and the step's hold then froze that call, so its own press did nothing).
        public bool CanPerformAction(string key) => !initialized || !InputLimited ||
            (IsActive ? bridge.CanPerformAction(key, null) : !active || !Untaught(key));
        bool Untaught(string key)
        {
            for (int i = active.steps.Length - 1; i >= progressStep; i--)
                if (active.steps[i].kind == TutorialStepKind.ActionGuide && Array.IndexOf(active.steps[i].targetKeys, key) >= 0) return true;
            return false;
        }
        // The player pressed something this step does not take yet (play test: 전투 시작 'did nothing' while a line waited).
        public void NudgeBlocked()
        {
            if (!active) return;
            UISound.Play("deny");
            if (view.IsVisible) view.Nudge();
        }
        public bool AllowsWorldPoint(Vector3 point) => Unrestricted || bridge.AllowsWorldPoint(point);
        public bool AllowsRobotChoice(string robotKey) => Unrestricted || bridge.AllowsRobotChoice(robotKey);
        public void ReportSuccess(string key, string signal, GameObject target = null)
        {
            if (!initialized) return;
            // Game signals count for trigger steps even when the bridge ignores the click itself.
            if (signal != TutorialSignals.TargetClicked) Remember(signal);
            bridge.ReportSuccess(key, signal, target);
        }
        public void ReportWorldSuccess(Vector3 point,string signal) { if (initialized) bridge.ReportWorldSuccess(point,signal); }
        public void ReportDrop(RectTransform source, RectTransform destination, string signal) { if (initialized) bridge.ReportDrop(source,destination,signal); }
        // The bridge keeps its own copy, and only when it changed: callers pass the same buffers every frame.
        public void RegisterWorldTarget(string key, GameObject owner, Bounds bounds, bool round = false) { one[0] = bounds; RegisterWorldTarget(key, owner, one, round); }
        readonly Bounds[] one = new Bounds[1];
        public void RegisterWorldTarget(string key, GameObject owner, IReadOnlyList<Bounds> parts, bool round = false, bool box = false)
        { if (initialized && bridge.HasRuntimeTarget(key)) bridge.RegisterWorldTarget(key,owner,parts,round,box); }
        public void UnregisterRuntimeTarget(string key, GameObject owner) { if (initialized) bridge.UnregisterRuntimeTarget(key,owner); }
        public void RegisterUITarget(string key, RectTransform target) { if (initialized && bridge.HasRuntimeTarget(key)) bridge.RegisterUITarget(key, target); }

        void Finish()
        {
            active = null; progressStep = viewedStep = viewedText = 0; bannerUp = false; shownText = null;
            if (battle && Editor) Editor.TutorialDemo = null;
            if (bridge) bridge.SetStep(null);
            if (view) view.Hide();
            if (alert) alert.Hide();
            if (pointer) pointer.Hide();
        }

        #if UNITY_EDITOR
        TutorialSequence editorSequence;
        // False until Update has picked up a new battle session (it resets the tutorial then, undoing an earlier jump).
        public bool EditorSynced => battle && session == battle.Simulation;
        public TutorialStep EditorStep => active && viewedStep < active.steps.Length ? active.steps[viewedStep] : null;
        public TutorialInputBridge EditorBridge => bridge;
        public void EditorStop() { Finish(); if(editorSequence) Destroy(editorSequence); editorSequence=null; }
        public void EditorPrevious() => PreviousText();
        public void EditorNext() => NextText();
        public void EditorFinishTyping() => view.FinishTyping();
        public void EditorRun(TutorialSequence sequence,int step)
        {
            if (!initialized || !sequence || step < 0 || step >= sequence.steps.Length) throw new InvalidOperationException("시퀀스·step 확인 필요");
            if (!Validate(sequence,true)) throw new InvalidOperationException("시퀀스 설정 오류: Unity Console 확인");
            if (!bridge.TargetsAvailable(sequence.steps[step])) throw new InvalidOperationException("현재 step의 선행 대상이 없습니다.");
            EditorStop(); editorSequence=Instantiate(sequence); active=editorSequence; session=battle.Simulation;
            launched.Add(sequence.sequenceId); visitedText.Clear(); completedStep.Clear(); shownText=null;
            Enter(step);
        }
#endif
        void OnDestroy() { if (bridge) bridge.Completed -= CompleteAction;
            foreach (var copy in copies) if (copy) Destroy(copy);
#if UNITY_EDITOR
            if(editorSequence)Destroy(editorSequence);
#endif
        }
    }
}

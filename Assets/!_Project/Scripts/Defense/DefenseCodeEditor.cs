using System;
using System.Collections.Generic;
using System.Linq;
using CodingGame.BlockCoding;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CodingGame.Defense
{
    // The code editor's controller, on the CodeEditorUI module (UI/Modules/CodeEditorUI.prefab) under Defense.unity's
    // CodeEditorCanvas (UI.unity holds one with no battle, for editing): which robot's code (or the team board) is open, its
    // drafts, applying edits to the battle, the tutorial's hint and targets inside the editor, and the keys (Esc closes the
    // Python tab's completion list first, then the editor, or opens the menu in a lesson). Its view (CodeEditorView) shows
    // the window. Switched off in the scene, the editor never opens (IsOpen stays false) and nothing throws.
    public sealed class DefenseCodeEditor : MonoBehaviour
    {
        [SerializeField] DefenseBattle battle;
        [SerializeField] CodeEditorView view;
        int editingId;
        DefenseSimulation editingSession;
        DefenseSimulation draftSession;
        readonly Dictionary<int, CommandCodingPanel.EditHistory> drafts = new Dictionary<int, CommandCodingPanel.EditHistory>();
        CommandCodingPanel panel => view ? view.Panel : null;
        public bool IsOpen => isActiveAndEnabled && view && view.IsOpen;
        // The team board's lines are open instead of a robot's code (DefenseTeamBoardView's 편집).
        public bool EditingBoard => IsOpen && editingId == DefenseSimulation.BoardId;
        public bool HintOpen => IsOpen && view.HintOpen;
        // A screen point over the open hint window (or 디버's gate), and a part of it: the lesson leaves presses there to it
        // (TutorialDirector.OverHintWindow, InHintWindow).
        public bool HintWindowContains(Vector2 screen) => HintOpen && view.HintWindowContains(screen);
        public bool InHintWindow(GameObject part) => HintOpen && view.InHintWindow(part);
        public int EditingId => editingId;
        public CommandCodingPanel Panel => panel;
        bool HasCurrentSession => editingSession != null && editingSession == battle.Simulation;
        void Start()
        {
            if (!battle) return; // UI.unity's copy, for editing
            if (!view || !panel) throw new InvalidOperationException("DefenseCodeEditor Inspector 참조를 연결하세요.");
            panel.ApplyToTarget = Apply;
            panel.Shared = () => battle.Simulation?.SharedFor(editingId); // the board's names and the other robots' functions
            panel.FunctionRenamed = (previous, current) => renamed.Add((previous, current));
            panel.ActionWarning = ActionWarning; panel.ActionError = ActionError;
            panel.BlockDropped += OnBlockDropped;
            panel.BlockDropped += (kind, source, destination) => UISound.Play("block-drop");
            panel.Feedback += kind => UISound.Play(kind);
            panel.CanCopy = () => battle.Stage >= 2; // the right-click menu offers 복사 and 붙여넣기 from Stage 2 (삭제 only in Stage 1)
            panel.Copied += () => battle.ReportTutorialAction(TutorialKeys.DropZone, TutorialSignals.CodeCopied);
            panel.CategoryChosen += category => battle.ReportTutorialAction(TutorialKeys.PaletteTab(category), TutorialSignals.TargetClicked);
            // Unlocked blocks are unlimited, so the palette shows a kind once it is unlocked and no count beside it.
            panel.IsAvailable = kind => editingSession == null || editingSession.Available(kind) > 0;
            // A click on the block a tutorial step's demo drags puts it where the demo drops it (1-3 C08: slash() inside the while).
            panel.PaletteClicking = source =>
            {
                foreach (var ends in (TutorialDemo ?? "").Split('|').Select(pair => pair.Split('>')).Where(ends => ends.Length == 2))
                    if (TutorialPaletteItem(ends[0].Trim()) == source.Rect) { SelectTutorialSlot(ends[1].Trim()); return; }
            };
            panel.GuidedDropZone = GuidedBodyDropZone;
            view.CloseClicked += () => Close();
            view.ClearClicked += RestoreAutomatic;
            view.HintClicked += ToggleHint;
            // 보기 on 디버's gate: from then on 힌트 opens the hint itself while this window stays open; closed, the gate comes back
            // (2026-12-05, '해당 개발툴창에서 유지되도록만 바꿔. 개발툴창 닫으면 다시 사고하세요 뜨도록'). No lesson step points at the
            // gate or 보기 (none targets Editor.Hint either), so none waits on it.
            view.RevealClicked += () => HintGatePassed = true;
            panel.ModeChanged += ShowHint;
            ShowHint();
            panel.UseModeTabs();
            view.Show(false);
        }
        public void Open(int id)
        {
            var sim = battle.Simulation;
            var robot = sim?.FindRobot(id);
            if (!isActiveAndEnabled || !view || robot == null || !sim.CanEdit) return;
            if (IsOpen && editingId == id && editingSession == sim) return;
            Close(false); editingSession = sim; editingId = id; panel.BoardMode = false; renamed.Clear();
            if (draftSession != sim) { drafts.Clear(); draftSession = sim; }
            foreach (int removed in drafts.Keys.Where(key => key != DefenseSimulation.BoardId && !sim.Robots.Exists(r => r.Id == key)).ToArray()) drafts.Remove(removed);
            view.SetTitle("미리보기 · " + battle.RobotName(id));
            battle.BeginCodeView(robot);
            view.Show(true); UISound.Play("open"); view.ShowStats(true);
            // A lesson's steps point at blocks: it opens on the 블록 tab (the player may still switch).
            if (battle.InTutorial) panel.UseMode(CodingMode.Block);
            if (drafts.TryGetValue(id, out var history)) panel.LoadHistory(history);
            else panel.LoadProgram(robot.Program?.Name ?? DefaultName(sim, id), robot.Program?.CopyBlocks() ?? Array.Empty<CodeBlock>());
            panel.ShowCategory(1); panel.RefreshPalette();
            view.ShowHintPopup(false); ShowHint(); // this robot's own hint, closed until asked for
        }
        // A robot's own function's first name, robot_<number>; robot_<number>_2 ... when another robot's function took it (renamed so).
        public static string DefaultName(DefenseSimulation sim, int id)
        {
            var shared = sim.SharedFor(id); int number = sim.FindRobot(id)?.Number ?? id; string name = "robot_" + number;
            for (int n = 2; shared.Taken(name); n++) name = "robot_" + number + "_" + n;
            return name;
        }
        // The library (the team board) in the same editor: its def cards alone, from the code area's top-left (no 라이브러리 card
        // round a start since 2026-12-05), in the room a robot's preview and stats take; its code compiles as the library's def cards.
        public void OpenBoard()
        {
            var sim = battle.Simulation;
            if (!isActiveAndEnabled || !view || sim == null || !sim.CanEdit || !sim.LibraryUnlocked || EditingBoard) return;
            Close(false); editingSession = sim; editingId = DefenseSimulation.BoardId; renamed.Clear();
            if (draftSession != sim) { drafts.Clear(); draftSession = sim; }
            view.SetTitle("라이브러리");
            view.Show(true); UISound.Play("open"); view.ShowStats(false);
            panel.BoardMode = true;
            if (drafts.TryGetValue(DefenseSimulation.BoardId, out var history)) panel.LoadHistory(history);
            else panel.LoadProgram("라이브러리", sim.Board.Blocks);
            panel.ShowCategory(0); panel.RefreshPalette();
            view.ShowHintPopup(false); ShowHint(); // the library's own hint
            panel.ShowMessage("여기 만든 함수는 모든 로봇이 불러 쓸 수 있어요");
        }
        readonly List<(string previous, string current)> renamed = new List<(string, string)>();
        static void Rename(CommandCodingPanel.EditHistory history, string previous, string current)
        {
            void Follow(IEnumerable<CodeBlock> blocks)
            {
                foreach (var b in blocks.Where(b => b != null)) { if (b.Kind == BlockKind.Call && b.Value == previous) b.Value = current; Follow(b.Arguments); Follow(b.Body); }
            }
            Follow(history.commit);
            foreach (var group in history.states.SelectMany(state => state.groups).Concat(history.blockRecord ?? Enumerable.Empty<CommandDropZone.DraftGroup>())) Follow(group.blocks);
            if (history.pythonRecord != null)
                history.pythonRecord = System.Text.RegularExpressions.Regex.Replace(history.pythonRecord, @"(?<![\w.])" + System.Text.RegularExpressions.Regex.Escape(previous) + @"(?=\(\))", current);
        }
        void FollowRenames()
        {
            foreach (var (previous, current) in renamed)
            {
                editingSession.RenameCalls(editingId, previous, current);
                foreach (var draft in drafts.Where(d => d.Key != editingId)) Rename(draft.Value, previous, current);
            }
            renamed.Clear();
        }
        // 에러 (Docs/코딩_모드_3탭.md): another robot's attack block runs on this one at DefenseBalanceRules.reducedStrength.
        string ActionWarning(BlockKind kind)
        {
            var robot = HasCurrentSession ? editingSession.FindRobot(editingId) : null;
            if (robot == null) return null;
            foreach (var action in new[] { RobotAction.Slash, RobotAction.Attack })
                if (DefenseProgression.ActionBlock(action) == DefenseProgression.Canonical(kind) && !Rules.Native(robot.Spec.role, action))
                    return ActionWarningText(kind, editingSession.Setup.RulesConfig.reducedStrength);
            return null;
        }
        // 오류: block() on any robot but the tank (the robot refuses the code, DefenseSimulation.Install).
        string ActionError(BlockKind kind) =>
            DefenseProgression.Canonical(kind) == BlockKind.Block && HasCurrentSession && editingSession.FindRobot(editingId) is RobotState robot &&
            robot.Spec.role != RobotRole.Tank ? Rules.BlockTankOnly : null;
        public static string ActionWarningText(BlockKind kind, float strength) =>
            $"{PythonTreeCompiler.Label(kind)}은(는) 이 로봇의 공격이 아니라 피해가 1/{1 / strength:0.#}만 들어가요";
        string Apply(string name, IReadOnlyList<CodeBlock> blocks)
        {
            if (!IsOpen || !HasCurrentSession) throw new FormatException("로봇을 다시 선택하세요.");
            if (editingId == DefenseSimulation.BoardId)
            {
                editingSession.ApplyBoard(blocks);
                FollowRenames(); // a library def renamed: every robot's calls follow it
                panel.RefreshPalette();
                return blocks.Count == 0 ? "라이브러리 비어 있음" : "라이브러리 적용됨";
            }
            // Emptying the robot does not depend on the name field: under a name Python rejects the last code kept running
            // while the editor said the robot does nothing.
            if (blocks.Count == 0) try { PythonTreeCompiler.NormalizeIdentifier(name); } catch (FormatException) { name = DefaultName(editingSession, editingId); }
            editingSession.ApplyProgram(editingId, name, blocks);
            // A def renamed: once its new name is applied, the other robots' calls (their code and their drafts) follow it.
            FollowRenames();
            panel.RefreshPalette();
            battle.NotifyCodeApplied(editingId, blocks.Count == 0);
            return ""; // no "코드 없음 · 행동하지 않음" line under an empty robot (2026-12-03)
        }
        void OnBlockDropped(BlockKind kind, RectTransform source, RectTransform destination)
            => battle.ReportTutorialDrop(source, destination, "BlockDropped:" + DefenseProgression.Canonical(kind));
        public void Close(bool resume = true)
        {
            if (resume && !battle.TutorialAllows("Editor.Close")) return;
            bool wasOpen = IsOpen;
            if (IsOpen && HasCurrentSession && (editingSession.Robots.Exists(r => r.Id == editingId) || editingId == DefenseSimulation.BoardId))
            {
                panel.FlushPython(); // typed less than the pause before closing
                drafts[editingId] = panel.History;
            }
            if (IsOpen) { if (editingId != DefenseSimulation.BoardId) battle.EndCodeView(); UISound.Play("close"); }
            if (panel) panel.BoardMode = false;
            if (view) view.Show(false);
            editingId = 0; editingSession = null; HintGatePassed = false;
            if (resume && wasOpen) battle.ReportTutorialAction("Editor.Close", "TargetClicked", "EditorClosed");
        }
        // The hint button's code: this wave's best code for the robot being edited (or the team board), from GameData/Hint.md
        // (WaveLesson.Hint; a shooter's by its place among the shooters: Stage 4's one job each). No code: no button. In the
        // form of the tab: in 블록 and 자연어 a picture of its blocks in that tab when TutorialHintPictures has made one (text
        // code read hard), else and in 파이썬 the code as coloured Python text (comments only, where no code is best: text in all three).
        public bool HintGatePassed { get; private set; } // 보기 pressed on 디버's gate since this window opened
        void ToggleHint()
        {
            // Not held by a lesson's step (2026-12-02: the hint shows this wave's code in every state); a step teaching it still hears the click.
            // 디버's gate until its 보기 has been pressed in this window (HintGatePassed). A plain click: open, it shuts the
            // hint, as the window's ✕ does; a press off the hint leaves it open (2026-12-04, '엑스를 눌러야만 없어지게 바꿔줘').
            view.ShowHintPopup(!view.HintOpen, !HintGatePassed);
            ShowHint(); // sized once shown: a text never yet enabled measures as nothing (the first Python hint opened 258×73)
            battle.ReportTutorialAction(TutorialKeys.Hint, TutorialSignals.TargetClicked);
        }
        public string HintCode
        {
            get
            {
                var lesson = IsOpen && HasCurrentSession ? editingSession.Lesson : null;
                if (lesson == null) return "";
                if (editingId == DefenseSimulation.BoardId) return lesson.hintBoard ?? "";
                var robot = editingSession.FindRobot(editingId);
                return robot == null ? "" : lesson.Hint(robot.Spec.role, editingSession.Robots.Count(r => r.Spec.role == robot.Spec.role && r.Id < robot.Id));
            }
        }
        // The picture's Resources path for a hint code in a block tab (TutorialHintPictures saves it there): named by the code
        // itself, so an edited hint shows as text until the pictures are made again rather than as an old picture.
        public static string HintPicture(string code, CodingMode mode)
        {
            uint hash = 2166136261;
            foreach (char c in (code ?? "").Replace("\r", "").Trim()) hash = (hash ^ c) * 16777619;
            return "TutorialHints/hint_" + hash.ToString("x8") + (mode == CodingMode.Natural ? "_natural" : "");
        }
        void ShowHint()
        {
            if (!view) return;
            string code = HintCode;
            view.ShowHintButton(code.Length > 0);
            if (code.Length == 0) view.ShowHintPopup(false);
            var mode = panel ? panel.Mode : CodingMode.Block;
            var sprite = code.Length > 0 && mode != CodingMode.Python ? Resources.Load<Sprite>(HintPicture(code, mode)) : null;
            view.SetHint(code, sprite, EditingBoard ? "예제 힌트 · 라이브러리" : IsOpen && HasCurrentSession ? "예제 힌트 · " + battle.RobotName(editingId) : "예제 힌트");
        }
        // Empties a robot's code; through the editor when it is open on that robot.
        public void ClearRobotProgram(int id)
        {
            drafts.Remove(id);
            if (IsOpen && editingId == id) { panel.ClearProgram(); panel.RefreshPalette(); return; }
            var sim = battle.Simulation; var robot = sim?.FindRobot(id);
            if (robot != null && sim.CanEdit) sim.ApplyProgram(id, robot.Program?.Name ?? DefaultName(sim, id), Array.Empty<CodeBlock>());
        }

        public void PrepareDistanceExample()
        {
            if (!IsOpen || !HasCurrentSession) return;
            // 2-3 B02: the warrior's loop finds the nearest enemy; the player adds the if on its distance, and the slash.
            LoadLesson(new[] { Loop(new CodeBlock(BlockKind.DeclareVariable, "enemy", new CodeBlock(BlockKind.NearestEnemy))) }, "2-3 조건문 기초 코드");
        }
        public void PrepareBaselineExample()
        {
            if (!IsOpen || !HasCurrentSession) return;
            // 2-3 A05: the warrior slashing on and on, at air or not (each swing rests it 1.6 s), to compare against.
            LoadLesson(new[] { Loop(new CodeBlock(BlockKind.Slash)) }, "2-3 비교용 기본 베기 코드");
            RestartPreview();
        }
        // The code a lesson starts its robot on (TutorialStep.prepareExample, the wave's id), as Python: what the waves before
        // it left the robot with, so the lesson's one new piece is all the player adds. 2-5: the loop finds an enemy (the
        // player builds `while not enemy.is_dead():` and the shot under it); 3-1: the nearest enemy shot, as in stage 2 (no
        // is_dead() loop in stage 3 since 2026-12-05). The answers put in whole (the lesson tells them line by line), kept in step
        // with Editor/Defense/LessonCodes.cs: 3-2b once the player has built the for line, 3-3b the shooter's, 3-3m the warrior's.
        const string Find = "while True:\n    enemy = get_nearest_enemy()\n";
        public static string ExampleCode(string id)
        {
            switch (id)
            {
                case "2-5": return Find;
                case "3-1": return Find + "    shoot(enemy)\n";
                // 3-2b: a tank in range searched for front first, shot, and the search ended (break).
                case "3-2b": return "while True:\n    for enemy in get_enemies():\n        if enemy.type != Enemy.Tank:\n            continue\n" +
                    "        if enemy.distance(get_my_pos()) <= my_attack_range():\n            shoot(enemy)\n            break\n";
                // 3-3m: the warrior's flag: no slash while a reflecting enemy is in range.
                case "3-3m": return "while True:\n    safe = True\n    for e in get_enemies():\n        if e.reflecting:\n" +
                    "            if e.distance(get_my_pos()) <= my_attack_range():\n                safe = False\n    enemy = get_nearest_enemy()\n" +
                    "    if safe:\n        if enemy.distance(get_my_pos()) <= my_attack_range():\n            slash()\n";
                // 3-3b: the shooter's (2026-12-05, the user's code: a reflecting reflector skipped, every other enemy in range
                // shot, no break).
                case "3-3b": return "while True:\n    for enemy in get_enemies():\n        if enemy.type == Enemy.Reflector:\n            if enemy.reflecting:\n" +
                    "                continue\n        if enemy.distance(get_my_pos()) <= my_attack_range():\n            shoot(enemy)\n";
                // Stage 4 (the answers are the lesson runner's too: Editor/Defense/LessonCodes.cs, kept in step by Tests/Defense).
                // 4-1: the first shooter's answer with its target line left out (ExampleHole); 4-2: 4-1's answer; 4-3l: the
                // library with 4-2's search as shoot_target(); 4-3c, 4-4c: a shooter's loop emptied for the call the player
                // builds (ExampleBlocks); 4-4: the third shooter's start (the nearest enemy shot); 4-4b: the whole tree answer,
                // put in once the player has built the loop's line; 4-4l: the library with that answer as shoot_leaf() too.
                case "4-1": case "4-2": return "while True:\n" + Centipede;
                case "4-3l": return "def shoot_target():\n" + Stacked;
                case "4-3c": case "4-4c": return "while True:\n";
                case "4-4": return Nearest + "    shoot(target)\n";
                case "4-4b": return Nearest + Descend;
                case "4-4l": return "def shoot_target():\n" + Stacked + "\ndef shoot_leaf():\n    target = get_nearest_enemy()\n" + Descend;
                default: return null;
            }
        }
        static string Checks(string name) => $"        if {name}.type == Enemy.Reflector:\n            if {name}.reflecting:\n                continue\n        if {name}.distance(get_my_pos()) > my_attack_range():\n            continue\n";
        const string Nearest = "while True:\n    target = get_nearest_enemy()\n";
        const string Descend = "    while target.left or target.right:\n        if target.left:\n            target = target.left\n        else:\n            target = target.right\n    shoot(target)\n";
        // The kind asked first (2026-12-05): target is the enemy itself, a queue's front only for a queue.
        const string Front = "    for enemy in get_enemies():\n        target = enemy\n        if enemy.type == Enemy.Queue:\n            target = enemy.front()\n";
        static readonly string Centipede = Front + Checks("target") + "        shoot(target)\n        break\n";
        // 4-2's answer's search: a stack centipede's top instead of its front.
        static readonly string Stacked = Front + "        if enemy.type == Enemy.Stack:\n            target = enemy.top()\n" + Checks("target") + "        shoot(target)\n        break\n";
        // The line a lesson's player builds, left out of its prepared code ("1/1/2/1" is the first line inside the second line
        // inside the first line inside line 1): 4-1's front() line inside the queue's if, on the first shooter.
        static string ExampleHole(string id) => id == "4-1" ? "1/1/2/1" : null;
        public static CodeBlock[] ExampleBlocks(string id)
        {
            string code = ExampleCode(id);
            if (code == null) return null;
            if (id == "4-3c" || id == "4-4c") return new[] { Loop() }; // an empty while True, which the parser would not take
            var blocks = (id.EndsWith("l") ? DefenseTeamBoard.Parse(code) : PythonTreeParser.Parse(code)).ToArray();
            string hole = ExampleHole(id);
            if (hole == null) return blocks;
            IList<CodeBlock> lines = blocks; var path = hole.Split('/').Select(int.Parse).ToArray();
            foreach (int number in path.Take(path.Length - 1)) lines = lines[number - 1].Body;
            lines.RemoveAt(path[path.Length - 1] - 1);
            return blocks;
        }
        public void PrepareExample(string id)
        {
            if (!IsOpen || !HasCurrentSession) return;
            var code = ExampleBlocks(id);
            if (code == null) { Debug.LogWarning("준비 코드가 없는 수업: " + id); return; }
            LoadLesson(code, id + " 준비 코드");
        }
        // The lesson's prepared code unlocks no block (GameData/Award.md gives the blocks, on wave clears only): with a block
        // still locked it stays unapplied in the editor and the lesson warns (no crash).
        void LoadLesson(CodeBlock[] code, string what)
        {
            panel.LoadProgram(panel.FunctionName, code);
            if (panel.IsApplied) return;
            // A prepared code with its line left out may not compile yet (4-5: target used before the player takes it out):
            // only a locked block is a mistake in the tables.
            var locked = DefenseProgression.Used(code).Distinct().Where(k => editingSession.Available(k) < 1).Select(DefenseProgression.Label).ToArray();
            if (locked.Length > 0) Debug.LogWarning(what + ": 해금되지 않은 블록이 있어 적용되지 않음 (" + string.Join(", ", locked) + ")");
        }
        static CodeBlock Loop(params CodeBlock[] body)
        {
            var loop = new CodeBlock(BlockKind.While); // while True (no for for the player, 12차 121)
            loop.Body.AddRange(body);
            return loop;
        }
        public void RestartPreview(float hold = 0) => battle.RestartCodePreview(hold);
        // Python text of condition/value blocks lying in the workspace away from the start anchor (not part of the program).
        public IEnumerable<string> LooseExpressions() => !IsOpen ? Enumerable.Empty<string>() : panel.Program.LooseRoots()
            .Where(root => PythonTreeCompiler.OutputSlot(root.Kind) != BlockSlotKind.Statement)
            .Select(root => PythonTreeCompiler.ExpressionText(root.Read()));
        // Tutorial targets inside the editor (TutorialKeys.IsEditorArea): Editor.Code.Start | Loose | Line.N | After.N | Body.N | Arg.N.i[.j…],
        // with N counted from 1 along the start chain (N/k for the k-th line inside its body, see Line), and Editor.Palette.<BlockKind>.
        // False when not on screen.
        public bool TryGetTutorialCorners(string key, Vector3[] corners)
        {
            if (!IsOpen || key == null) return false;
            if (key.StartsWith(TutorialKeys.PaletteTabPrefix))
                return int.TryParse(key.Substring(TutorialKeys.PaletteTabPrefix.Length), out int tab) && Corners(panel.CategoryTab(tab), null, corners);
            if (key.StartsWith(TutorialKeys.PalettePrefix)) return Corners(TutorialPaletteItem(key), null, corners);
            if (!key.StartsWith(TutorialKeys.CodePrefix)) return false;
            if (key == TutorialKeys.Status) return Corners(panel.StatusLine, null, corners);
            if (key == TutorialKeys.Modes) return Corners(panel.ModeTabs, null, corners);
            var program = panel.Program;
            var parts = key.Substring(TutorialKeys.CodePrefix.Length).Split('.');
            // The start slot, or the block once one sits there (the slot is narrower than e.g. enemy = get_nearest_enemy()). Empty,
            // it is boxed at the size of the block the step's demo drops there (play feedback 3: the for went past a one-line box).
            if (parts[0] == "Start")
            {
                var first = program.StartChain().FirstOrDefault();
                if (first) return Corners(first.Rect, null, corners);
                var slot = program.StartArea;
                var size = Incoming(key) ?? slot.size;
                return Corners(program.Rect, new Rect(slot.xMin, slot.yMax - size.y, size.x, size.y), corners);
            }
            if (parts[0] == "Loose") { var loose = program.LooseRoots().FirstOrDefault(); return Corners(loose ? loose.Rect : null, null, corners); }
            var block = parts.Length < 2 ? null : Line(parts[1]);
            if (!block) return false;
            switch (parts[0])
            {
                case "Name":
                case "Option":
                    for (int i = 2; i < parts.Length; i++)
                    {
                        if (!int.TryParse(parts[i], out int arg) || arg < 0 || arg >= block.Arguments.Count || block.Arguments[arg].Blocks.Count == 0) return false;
                        block = block.Arguments[arg].Blocks[0];
                    }
                    return Corners(parts[0] == "Name" ? block.InputRect : block.OptionRect, null, corners);
                case "BodyArg":
                case "BodyName":
                    var bodySlot = BodyArgument(parts);
                    return Corners(parts[0] == "BodyArg" ? bodySlot?.Rect : bodySlot?.Blocks.FirstOrDefault()?.InputRect, null, corners);
                case "Line": return Corners(block.Rect, null, corners);
                // Line N's own row without its body (the right-click 복사 on a long loop: the whole block left the line no
                // place clear of it, 2-8 F01).
                case "Head": var head = block.Rect.rect; return Corners(block.Rect, new Rect(head.xMin, head.yMax - block.HeaderHeight, head.width, block.HeaderHeight), corners);
                // The slot where the next block snaps: one line high, right under line N.
                case "After": var r = block.Rect.rect; return Corners(block.Rect, new Rect(r.xMin, r.yMin - r.height, r.width, r.height), corners);
                // The upper half of line N: a block dropped there goes in front of it (2-5's if above shoot(enemy)).
                case "Before": var b = block.Rect.rect; return Corners(block.Rect, new Rect(b.xMin, b.center.y, b.width, b.height / 2), corners);
                case "Body":
                    if (!block.Body) return false;
                    return Corners(block.Body.Rect, block.Body.Blocks.Count == 0 ? EmptyBodyGuide(block.Body, key) : (Rect?)null, corners);
                case "Arg":
                    CommandDropZone slot = null;
                    for (int i = 2; i < parts.Length; i++)
                    {
                        if (slot) { if (slot.Blocks.Count == 0) return false; block = slot.Blocks[0]; }
                        if (!int.TryParse(parts[i], out int index) || index < 0 || index >= block.Arguments.Count) return false;
                        slot = block.Arguments[index];
                    }
                    return Corners(slot ? slot.Rect : null, null, corners);
                default: return false;
            }
        }
        // The tutorial step's drag demo ("Editor.Palette.X>destination|…", TutorialStep.dragDemo), set by the director.
        public string TutorialDemo { get; set; }
        Rect EmptyBodyGuide(CommandDropZone body, string key)
        {
            var area = body.Rect.rect;
            var size = Incoming(key) ?? new Vector2(area.width - CommandDropZone.Inset.x, 46);
            return new Rect(area.xMin + CommandDropZone.Inset.x, area.yMax - CommandDropZone.Inset.y - size.y, size.x, size.y);
        }

        // The block-sized guide can extend past an empty loop's actual body (4-3 C05). A drop inside it belongs to that body.
        CommandDropZone GuidedBodyDropZone(CommandBlockView source, PointerEventData pointer)
        {
            if (!source || !battle.InTutorial || string.IsNullOrEmpty(TutorialDemo)) return null;
            var camera = pointer.pressEventCamera;
            foreach (var pair in TutorialInputBridge.Options(TutorialDemo))
            {
                var ends = TutorialInputBridge.Options(pair, '>');
                if (ends.Length != 2 || !ends[1].StartsWith(TutorialKeys.CodePrefix + "Body.", StringComparison.Ordinal) ||
                    !PaletteKind(ends[0], out var kind) || source.BaseKind != kind) continue;
                var body = TutorialSlot(ends[1]);
                if (!body || body.Blocks.Count != 0) continue;
                var codeArea = panel.CodeArea;
                if (!codeArea || !RectTransformUtility.RectangleContainsScreenPoint(codeArea, pointer.position, camera)) return null;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(body.Rect, pointer.position, camera, out var point) &&
                    EmptyBodyGuide(body, ends[1]).Contains(point)) return body;
            }
            return null;
        }

        // Match the size of the placed copy, which resets the palette block's scale. Keep the last measurement when a tab hides it.
        readonly Dictionary<string, Vector2> incomingSeen = new Dictionary<string, Vector2>();
        Vector2? Incoming(string destination)
        {
            foreach (var pair in TutorialInputBridge.Options(TutorialDemo ?? ""))
            {
                var ends = TutorialInputBridge.Options(pair, '>');
                if (ends.Length != 2 || ends[1] != destination) continue;
                string source = ends[0];
                if (TutorialPaletteItem(source) is RectTransform item)
                {
                    var view = item.GetComponent<CommandBlockView>();
                    return incomingSeen[source] = new Vector2(view.preferredWidth, view.preferredHeight);
                }
                if (incomingSeen.TryGetValue(source, out var seen)) return seen;
            }
            return null;
        }
        // A demo whose value slot holds a block already is done (2-6 C03b: get_my_pos() kept gliding into the filled brackets).
        public bool DemoDone(string destination) => TutorialSlot(destination) is CommandDropZone slot && slot.Slot != BlockSlotKind.Statement && slot.Blocks.Count > 0;
        // An Editor.Code.Arg.N.i[.j…] slot that holds a block (the slot exists, empty, as soon as its line does).
        public bool SlotFilled(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            // Optional ':BlockKind' makes teaching steps check what was placed, not just occupancy.
            var parts = key.Split(':');
            var slot = TutorialSlot(parts[0]);
            if (slot == null || slot.Blocks.Count == 0) return false;
            return parts.Length == 1 || parts.Length == 2 &&
                Enum.TryParse(parts[1], out BlockKind kind) && (slot.Blocks[0].BaseKind == kind || slot.Blocks[0].Kind == kind);
        }

        public bool SlotSelected(string key)
            => TutorialSlot(key) is CommandDropZone slot && (panel.SelectedZone == slot || slot.Blocks.Count > 0);

        public bool SelectTutorialSlot(string key)
        {
            // Editor.Code.Before.N / After.N: a click on the palette puts its block right there (2-5, 2-6, 2-8 C01).
            var place = IsOpen && key != null && key.StartsWith(TutorialKeys.CodePrefix) ? key.Substring(TutorialKeys.CodePrefix.Length).Split('.') : new string[0];
            // Editor.Code.Start (1-1 C05, 1-3 C05, on an empty program): the program itself, where a click starts the code.
            if (place.Length == 1 && place[0] == "Start") { panel.Select(panel.Program); return true; }
            if (place.Length == 2 && (place[0] == "Before" || place[0] == "After"))
            {
                var line = Line(place[1]);
                if (!line || !line.Owner || line.Owner.FreePlacement) return false;
                panel.Select(line.Owner, line.Owner.Blocks.ToList().IndexOf(line) + (place[0] == "After" ? 1 : 0));
                return true;
            }
            var slot = TutorialSlot(key);
            if (slot == null) return false;
            // A player may have filled the slot before this guide started. Keep their work;
            // the tutorial's normal completion checks decide whether it is correct. A body (a statement slot) takes more
            // lines at its end, so it is chosen even when it holds some (1-3 C01: the if goes under the loop's two lines).
            if (slot.Blocks.Count > 0 && slot.Slot != BlockSlotKind.Statement) return true;
            panel.Select(slot);
            return true;
        }

        // A draft block's input/option can be checked before its surrounding if is complete.
        // Expected: "3.0|<=" or "3.0.0|enemy_distance" (line, then argument indexes).
        public bool DraftValueMatches(string expected)
        {
            if (!IsOpen || string.IsNullOrEmpty(expected)) return false;
            var pair = expected.Split('|');
            if (pair.Length != 2) return false;
            var path = pair[0].Split('.');
            var block = Line(path[0]);
            if (!block) return false;
            for (int i = 1; i < path.Length; i++)
            {
                if (!int.TryParse(path[i], out int arg) || arg < 0 || arg >= block.Arguments.Count) return false;
                block = block.Arguments[arg].Blocks.FirstOrDefault();
                if (!block) return false;
            }
            return block.Read().Value == pair[1];
        }

        public bool ConditionMatches(string expected)
        {
            if (!IsOpen) return false;
            foreach (var block in panel.Program.AllBlocks().Where(b => PythonTreeCompiler.OutputSlot(b.Kind) == BlockSlotKind.Condition))
            {
                try { if (PythonTreeCompiler.ExpressionText(block.Read()) == expected) return true; }
                catch (FormatException) { } // An unfinished comparison is not a match yet.
            }
            return false;
        }

        // Expected form: "1:DeclareVariable". Checks the connected draft, not the last compiled program.
        public bool CodeLinePlaced(string expected)
        {
            if (!IsOpen || string.IsNullOrEmpty(expected)) return false;
            var parts = expected.Split(':');
            var block = parts.Length == 2 ? Line(parts[0]) : null;
            return block && Enum.TryParse(parts[1], out BlockKind kind) && block.BaseKind == kind;
        }

        // A line of the program: "N" is the N-th block on the start chain (from 1), "N/k" the k-th block inside its body,
        // "N/k/j" one level further (1-3's if sits inside the for: "1/3").
        public CommandBlockView Line(string token)
        {
            var steps = token.Split('/');
            var chain = panel.Program.StartChain();
            if (!int.TryParse(steps[0], out int line) || line < 1 || line > chain.Count) return null;
            var block = chain[line - 1];
            for (int i = 1; i < steps.Length; i++)
            {
                if (!block.Body || !int.TryParse(steps[i], out int index) || index < 1 || index > block.Body.Blocks.Count) return null;
                block = block.Body.Blocks[index - 1];
            }
            return block;
        }

        // Finish editing before the next dialogue can receive stray keystrokes from the completed name field.
        public void FinishTutorialInput()
        {
            var current = EventSystem.current;
            var selected = current ? current.currentSelectedGameObject : null;
            if (IsOpen && selected && selected.transform.IsChildOf(panel.transform) && panel.TextInputFocused)
                current.SetSelectedGameObject(null);
        }

        CommandDropZone TutorialSlot(string key)
        {
            if (!IsOpen || key == null || !key.StartsWith(TutorialKeys.CodePrefix)) return null;
            var parts = key.Substring(TutorialKeys.CodePrefix.Length).Split('.');
            if (parts[0] == "BodyArg") return BodyArgument(parts);
            var block = parts.Length < 2 ? null : Line(parts[1]);
            if (!block) return null;
            if (parts[0] == "Body") return block.Body;
            if (parts[0] != "Arg" || parts.Length < 3) return null;
            CommandDropZone slot = null;
            for (int i = 2; i < parts.Length; i++)
            {
                if (slot) { if (slot.Blocks.Count == 0) return null; block = slot.Blocks[0]; }
                if (!int.TryParse(parts[i], out int index) || index < 0 || index >= block.Arguments.Count) return null;
                slot = block.Arguments[index];
            }
            return slot;
        }

        CommandDropZone BodyArgument(string[] parts)
        {
            var chain = panel.Program.StartChain();
            if (parts.Length < 4 || !int.TryParse(parts[1], out int line) || line < 1 || line > chain.Count) return null;
            var body = chain[line - 1].Body;
            if (!body || !int.TryParse(parts[2], out int index) || index < 0 || index >= body.Blocks.Count) return null;
            var block = body.Blocks[index];
            CommandDropZone slot = null;
            for (int i = 3; i < parts.Length; i++)
            {
                if (slot) { block = slot.Blocks.FirstOrDefault(); if (!block) return null; }
                if (!int.TryParse(parts[i], out int arg) || arg < 0 || arg >= block.Arguments.Count) return null;
                slot = block.Arguments[arg];
            }
            return slot;
        }
        static bool Corners(RectTransform target, Rect? local, Vector3[] corners)
        {
            if (!target || !target.gameObject.activeInHierarchy) return false;
            var r = local ?? target.rect;
            corners[0] = target.TransformPoint(new Vector3(r.xMin, r.yMin)); corners[1] = target.TransformPoint(new Vector3(r.xMin, r.yMax));
            corners[2] = target.TransformPoint(new Vector3(r.xMax, r.yMax)); corners[3] = target.TransformPoint(new Vector3(r.xMax, r.yMin));
            return true;
        }
        // Switches the palette to the category holding an Editor.Palette.<BlockKind> target so its outline can show.
        public void RevealPalette(string key)
        {
            if (!IsOpen || !PaletteKind(key, out var kind)) return;
            if (panel.Mode == CodingMode.Python) panel.SetMode(CodingMode.Block); // the Python tab has no block list to point at
            int category = kind == BlockKind.Variable ? 2 : panel.Palette.Where(p => p.view.BaseKind == kind).Select(p => p.category).DefaultIfEmpty(-1).First();
            if (category >= 0) panel.ShowCategory(category);
        }
        // The palette block for an Editor.Palette.<BlockKind> key (the variable template for Variable); null when not on screen.
        public RectTransform TutorialPaletteItem(string key)
        {
            if (!IsOpen || !PaletteKind(key, out var kind)) return null;
            var item = kind == BlockKind.Variable ? panel.VariableTemplate : panel.Palette.FirstOrDefault(p => p.view.BaseKind == kind).view;
            return item && item.Rect.gameObject.activeInHierarchy ? item.Rect : null;
        }
        static bool PaletteKind(string key, out BlockKind kind)
        {
            kind = default;
            return key != null && key.StartsWith(TutorialKeys.PalettePrefix) && Enum.TryParse(key.Substring(TutorialKeys.PalettePrefix.Length), out kind);
        }
        public void RestoreAutomatic()
        {
            if (!battle.TutorialAllows(TutorialKeys.RestoreAutomatic)) return;
            if (!IsOpen || !HasCurrentSession) return;
            panel.ClearProgram();
            panel.RefreshPalette();
            if (!panel.IsApplied) return;
            panel.ShowMessage("코드를 비웠습니다. 블록 예약이 해제됩니다.");
            battle.ReportTutorialAction(TutorialKeys.RestoreAutomatic, TutorialSignals.TargetClicked);
        }
        void Update()
        {
            if (!battle || battle.HelpOpen || !IsOpen) return;
            var sim = battle.Simulation;
            // 재시작이나 도메인 리로드로 세션이 사라지면 이전 로봇 편집을 즉시 종료합니다.
            if (!HasCurrentSession || !sim.CanEdit || editingId != DefenseSimulation.BoardId && sim.FindRobot(editingId) == null) { Close(false); return; }
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            // In a lesson Esc opens the menu over the editor; closing the editor there would leave the step behind.
            // Esc on the Python tab's completion list closes only the list.
            if (keyboard.escapeKey.wasPressedThisFrame && (panel.CompletionOpen || panel.CompletionWasOpen)) { panel.CloseCompletion(); return; }
            if (keyboard.escapeKey.wasPressedThisFrame) { if (battle.InTutorial) battle.ToggleMenu(); else Close(); return; }
            if (battle.TutorialBlocksInput) return;
            // 텍스트 입력 중에는 입력창 단축키를 유지하고, 그 밖에서만 블록 실행 취소를 처리합니다.
            // 파이썬 칸은 입력창에 실행 취소가 없어서, 패널이 글자 기록으로 되돌립니다(Undo/Redo가 알아서 고릅니다).
            if (panel.TextInputFocused && !panel.PythonFocused || keyboard.altKey.isPressed || keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed) return;
            if (keyboard.ctrlKey.isPressed)
            {
                if (keyboard.zKey.wasPressedThisFrame) { if (keyboard.shiftKey.isPressed) panel.Redo(); else panel.Undo(); }
                else if (keyboard.yKey.wasPressedThisFrame) panel.Redo();
            }
        }
        void OnDestroy()
        {
            if (!panel) return;
            panel.BlockDropped -= OnBlockDropped;
            panel.ApplyToTarget = null; panel.IsAvailable = null;panel.PaletteClicking = null;
        }
    }
}

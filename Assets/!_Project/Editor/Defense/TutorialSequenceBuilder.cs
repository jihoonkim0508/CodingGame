// Builds the tutorial sequences of every stage from Docs/flow_stage1/tutorial_stage1_대본.md, applies the campaign's waves and
// rewards from GameData/, and wires the sequences into Defense.unity. Waves alternate 학습 (a scripted lesson, one new thing)
// and 자유 (free play, a short opening): Stage 1 1-1 melee, 1-3 loops, 1-5 boss; Stage 2 2-1 variables, 2-3 conditions, 2-5
// is_dead() in a while condition, 2-7 boss; Stage 3 3-1 break, 3-2 continue and enemy.type, 3-3 for over get_enemies(), 3-4 boss;
// Stage 4 4-1 a queue's front(), 4-2 a stack's top(), 4-3 the library, 4-4 a tree's leaf (in the library), 4-5 boss.
// Run from Tools/Develop after editing the script document; Defense.unity must be the open scene.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodingGame.BlockCoding;
using CodingGame.Defense;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CodingGame.Defense.Editor
{
    public static class TutorialSequenceBuilder
    {
        public static void Menu() => Debug.Log(Run());

        [MenuItem("Tools/Develop/Apply Tutorials (all stages)")]
        public static void ApplyAllFive()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 종료 후 적용하세요.");
            DevTest.OpenSceneAlone("Assets/!_Project/Scenes/Defense.unity"); // the Verify menus come through here too
            Debug.Log(Run());
        }

        public static void ApplyOneOne()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 종료 후 적용하세요.");
            lines = ParseScript(Path.Combine(Directory.GetCurrentDirectory(), Script));
            var sequence = Write("1-1", 1, OneOne());
            Campaign();
            AssetDatabase.SaveAssets();
            Debug.Log("Beginner tutorial 1-1 applied: " + sequence.steps.Length + " steps and the campaign from GameData");
        }

        const string Folder = "Assets/!_Project/Defense/Tutorial/Stage1";
        public static void ApplyFirstThree()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play 종료 후 적용하세요.");
            lines = ParseScript(Path.Combine(Directory.GetCurrentDirectory(), Script));
            var updated = new[] { Write("1-1", 1, OneOne()), Write("1-2", 2, OneTwo()), Write("1-3", 3, OneThree()) };
            Campaign();
            AssetDatabase.SaveAssets();
            Debug.Log("Beginner lessons applied: " + string.Join(", ", updated.Select(s => s.sequenceId + "=" + s.steps.Length)) + " (campaign from GameData)");
        }
        const string Script = "Docs/flow_stage1/tutorial_stage1_대본.md";
        const string Start = TutorialKeys.Start, Develop = TutorialKeys.Develop, Drop = TutorialKeys.DropZone, Palette = TutorialKeys.Palette,
            Hint = TutorialKeys.Hint, Close = TutorialKeys.Close, Route = TutorialKeys.Route, Core = TutorialKeys.CoreHealth, Preview = TutorialKeys.Preview;
        const float PreviewHoldSeconds = 3;
        static readonly string Unit0 = TutorialKeys.Unit(0), Range0 = TutorialKeys.Range(0), Range1 = TutorialKeys.Range(1);
        // Stage 3 on, a lesson teaches the first shooter the player has, whatever was placed first (a stage begun from the map
        // or carried on from the one before): Robot.Unit.(RoleUnit + Ranged), the step's robot the same index.
        // Stage 4: shooter n (from 0) is the n-th placed (A the centipede lessons, C the tree's).
        static readonly int ShooterIndex = TutorialKeys.FirstOf(RobotRole.Ranged);
        static readonly string Shooter = TutorialKeys.Unit(ShooterIndex), ShooterC = ShooterUnit(2);
        static string ShooterUnit(int n) => TutorialKeys.Unit(TutorialKeys.NthOf(RobotRole.Ranged, n));
        static List<S> OnShooter(IEnumerable<S> steps, int n = 0) =>
            steps.Select(s => { if (s.Robot == 0) s.Robot = TutorialKeys.NthOf(RobotRole.Ranged, n); return s; }).ToList();

        // The answers and hints (LessonCodes: each one grows out of the one before it by its wave's one new piece).
        const string Code11 = LessonCodes.Code11, Code13 = LessonCodes.Code13, Code21 = LessonCodes.Code21, Code23 = LessonCodes.Code23,
            Code25 = LessonCodes.Code25, Code31 = LessonCodes.Code31, Code32 = LessonCodes.Code32,
            Code33 = LessonCodes.Code33, CodeBlock = LessonCodes.CodeBlock, Code41 = LessonCodes.Code41, Code42 = LessonCodes.Code42,
            Code43 = LessonCodes.Code43, Code44 = LessonCodes.Code44;
        const string StagesFolder = "Assets/!_Project/Defense/Tutorial/Stages23";

        // Hidden: the experience level from which the line is left out (the script's {1}, {2}; untagged 3; {!} 4, never);
        // Block: {b}, left out for a player who has done block coding (TutorialText.Hidden).
        sealed class Line { public string Speaker, Text; public int Hidden = 3; public bool Block; }

        // One step per script ID; options shape the step (see 튜토리얼_아키텍처.md §6). An ID written on several lines gives
        // the step several texts in order; an action step waits on its last text, so that line carries the instruction.
        sealed class S
        {
            public string Id;
            public Line[] Lines;
            public TutorialStepKind Kind = TutorialStepKind.Dialogue;
            public string[] Targets = Array.Empty<string>(), Focus = Array.Empty<string>();
            public TutorialCompletionMode Mode;
            public string Signal, Trigger, Expected, Pointer, HintCode, AutoSlot, RequiredSlotBlock;
            public float PointerDelay;
            public bool Dim, ClearProgram, OpenEditor, Preview;
            public int Robot;
            public float Padding = 10;
            public string[] Highlight = Array.Empty<string>();
            public bool Intro, Cards, Undimmed, Dismissable, Round, Rush;
            public float Auto;
            public string SkipIf;
            public string Demo;
            public bool Top;
            public float Hold, TriggerDelay;
            public bool DistanceExample, BaselineExample, RestartPreview, PlaceShooter, PlaceWarrior, PlaceTank;
            public string Example;
        }

        static Dictionary<string, List<Line>> lines;
        static S L(string id, Action<S> configure = null)
        {
            var step = new S { Id = id.Substring(id.IndexOf('.') + 1), Lines = lines[id].ToArray() };
            configure?.Invoke(step);
            return step;
        }
        static Action<S> Act(string[] targets, TutorialCompletionMode mode, string signal = null, Action<S> more = null) => s =>
        { s.Kind = TutorialStepKind.ActionGuide; s.Targets = targets; s.Mode = mode; s.Signal = signal; more?.Invoke(s); };
        static Action<S> Click(string target, Action<S> more = null) => Act(new[] { target }, TutorialCompletionMode.TargetClick, null, more);
        static Action<S> Signal(string signal, string[] targets, Action<S> more = null) => Act(targets, TutorialCompletionMode.ExternalSignal, signal, more);
        static Action<S> Code(string expected, Action<S> more = null) => Signal(TutorialSignals.ProgramMatches, new[] { Drop, Palette }, s => { s.Expected = expected; s.Preview = true; more?.Invoke(s); });
        static Action<S> Focus(params string[] keys) => s => s.Focus = keys;
        static Action<S> Highlight(params string[] keys) => s => s.Highlight = keys;
        static Action<S> With(params Action<S>[] parts) => s => { foreach (var part in parts) part?.Invoke(s); };
        static Action<S> Ed => s => s.Preview = true;
        // The player closes the editor with its 닫기 (no step closes it: the user, 2026-11-19); the code is applied as it is built.
        static Action<S> CloseClick => Click(Close, s => { s.Pointer = Close; s.Preview = true; });
        // 디버's entrance lines: the HUD dims with the greyed map, so the dialogue is the one bright thing (focus report 1-3).
        static Action<S> Intro => s => { s.Intro = true; s.Dim = true; };
        static List<S> OneOne() => new List<S> {
            L("1-1.A01", s => s.Cards = true), L("1-1.A02", Intro), L("1-1.A03", Intro), L("1-1.A04a", Focus(Route)), L("1-1.A04b", Focus(Core)), L("1-1.A05"),
            L("1-1.B01", Click(TutorialKeys.RobotButton((int)RobotRole.Melee), s => s.Dim = true)),
            L("1-1.B02", Signal(TutorialSignals.RobotPlaced, new[] { TutorialKeys.Deployment }, With(s => { s.Dim = true; s.Round = true; }, Focus(TutorialKeys.Floor)))),
            L("1-1.B03", Click(Unit0, s => s.Pointer = Unit0)),
            // The range itself is the highlight (tinted inside), not a dimmed screen with a round hole: seen in perspective
            // the hole never lined up with the ring (play test).
            L("1-1.B04", Highlight(Range0)),
            L("1-1.C01", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("1-1.C02", Focus(Drop)),
            // The three tabs show the same code (자연어 · 블록 · 파이썬), told about once the editor is first open.
            L("1-1.C02a", Focus(TutorialKeys.Modes)), L("1-1.C03", Focus(Preview)),
            L("1-1.C05", Code(Code11, With(
                s => { s.Pointer = "Editor.Palette.Slash"; s.Demo = "Editor.Palette.Slash>Editor.Code.Start"; s.Padding = 4; },
                Focus("Editor.Palette.Slash", "Editor.Code.Start")))),
            L("1-1.C09", Focus("Editor.Code.Line.1")), L("1-1.C10", Focus("Editor.Code.Line.1")),
            // The line is about when the function is called (the preview calls it again whenever it ends).
            L("1-1.D06", Focus("Editor.Code.Line.1", Preview)),
            L("1-1.D08", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(
                s => { s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            // "베었다!" over the preview: it plays the swing again (slash() runs once per demo and stood still for this line).
            L("1-1.D09", With(Ed, With(s => { s.Preview = true; s.RestartPreview = true; }, Focus(Preview)))),
            // Before the first workspace closes: the bottom line is where the code's problems show (debugging).
            L("1-1.D09a", With(Ed, Focus(TutorialKeys.Status))),
            L("1-1.D09b", CloseClick),
            L("1-1.D10"),
            L("1-1.E01", Focus(TutorialKeys.NextWave)),
            L("1-1.E03", Signal(TutorialSignals.BattleStarted, new[] { Start }, s => s.Top = true)),
            // Battle start called the function once and it ended (a swing, likely at nobody); then the first enemy in range is
            // the moment for the robot's Play button, which does nothing before (TutorialDirector.CanPerformAction).
            // The swing-paced lines (E03a, E03c, E04) come when the robot's swing has played out, so they follow its attack
            // speed instead of fixed delays (the user: '공속 가져와서, 하드코딩하지 말고').
            L("1-1.E03a", s => s.Trigger = TutorialSignals.FunctionEnded),
            L("1-1.E03b", Click(TutorialKeys.Play(0), s => { s.Trigger = TutorialSignals.EnemyInRange; s.Pointer = TutorialKeys.Play(0); s.Top = true; })),
            // A basic enemy takes two swings (the warrior's 7 against 12.6): once the pressed call has ended and its swing has
            // landed and played out, at normal speed (FunctionEnded came at the battle start's call), the second press.
            L("1-1.E03c", Click(TutorialKeys.Play(0), s => { s.Trigger = TutorialSignals.PlayEnded; s.Pointer = TutorialKeys.Play(0); s.Top = true; })),
            // After the kill the battle runs on at 1x until the killing swing is over, then stands still under the line.
            L("1-1.E04", s => s.Trigger = TutorialSignals.KillSwingEnded),
            // Pause and speed are only told about in 1-2 (the user: '1-1 보상 이후로, 클릭하지 말고 말로만').
            L("1-1.E04d"),
            // A basic enemy at the core first: only that the core lost health (once); the tank's arrival, first or later,
            // the line about the tough one. Meanwhile the tank, once past the warrior, walks the rest fast (rushTank).
            L("1-1.E05a", With(Focus(Core), s => { s.Trigger = TutorialSignals.Leak; s.SkipIf = TutorialSignals.LeakTank; s.Rush = true; })),
            L("1-1.E05", With(Focus(Core), s => { s.Trigger = TutorialSignals.LeakTank; s.Rush = true; })),
            L("1-1.E06", s => s.Trigger = TutorialSignals.WaveCleared),
            // Claiming the reward starts 1-2, so it comes last.
            L("1-1.E09", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
        };

        static List<S> OneTwo()
        {
            // The trigger hides the guide and releases input until the wave ends. Keep all player code.
            // Free play has no exact answer, compulsory editor visit or forced clear.
            return new List<S> {
                // The robot's 레벨업 and 회수, told about first (no press: 회수 would take the warrior away); both open from 1-2.
                L("1-2.A00", Click(Unit0, s => s.Pointer = Unit0)),
                L("1-2.A00a", With(Focus("Battle.Upgrade"), s => s.Pointer = "Battle.Upgrade")),
                L("1-2.A00b", With(Focus("Battle.Recall"), s => s.Pointer = "Battle.Recall")),
                L("1-2.A02"), L("1-2.A03"),
                // The battle's controls show from its start: told about there, under a held battle, no click asked (both work
                // from 1-2 on, DefenseBattle.SpeedUnlocked).
                // A04 waits, hidden, through the free setup: the hint (slash()) is there already.
                L("1-2.A04", s => { s.Trigger = TutorialSignals.BattleStarted; s.Focus = new[] { TutorialKeys.Pause }; s.HintCode = Code11; }),
                L("1-2.A05", With(Focus(TutorialKeys.Speed), s => s.HintCode = Code11)),
                L("1-2.B01", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = Code11; }),
                L("1-2.B02"),
                L("1-2.B03", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
            };
        }

        // 1-3: the loop lesson moved from 1-1. The warrior from 1-1 gets a while True with the swing inside; the code is cleared first.
        static List<S> OneThree() => new List<S> {
            L("1-3.A01"),
            L("1-3.A03", Click(Unit0, s => s.Pointer = Unit0)),
            L("1-3.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            // The slash() lines are seen as the step clears them (13차 176; the line before it was cut for length).
            L("1-3.C01a", With(Ed, s => s.ClearProgram = true, Focus(Drop))),
            // The player opens the 제어 tab, where the loop is (the editor opens on 명령).
            L("1-3.C04", Click(TutorialKeys.PaletteTab(0), With(Ed, s => s.Pointer = TutorialKeys.PaletteTab(0), Focus(TutorialKeys.PaletteTab(0))))),
            L("1-3.C05", Signal(TutorialSignals.CodeLinePlaced, new[] { Drop, Palette }, With(
                s => { s.Expected = "1:While"; s.Pointer = "Editor.Palette.While"; s.Preview = true;
                    s.Demo = "Editor.Palette.While>Editor.Code.Start"; },
                Focus("Editor.Palette.While", "Editor.Code.Start")))),
            L("1-3.C06", With(Ed, Focus("Editor.Code.Line.1"))),
            L("1-3.C08", Code(Code13, With(
                s => { s.Pointer = "Editor.Palette.Slash"; s.AutoSlot = "Editor.Code.Body.1";
                    s.Demo = "Editor.Palette.Slash>Editor.Code.Body.1"; },
                Focus("Editor.Palette.Slash", "Editor.Code.Body.1")))),
            L("1-3.C10", With(Ed, Focus("Editor.Code.Line.1"))),
            L("1-3.D01", With(Ed, Focus("Editor.Code.Line.1", Preview))),
            L("1-3.D01a", CloseClick),
            L("1-3.E01"),
            L("1-3.B01", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = Code13; }),
            L("1-3.B03", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
        };

        // A guided block placement: the step finishes on signal (expected says what), with the pointer on the palette block and
        // the drag preview from it to the code slot it fills.
        static Action<S> EditSignal(string signal, string expected, string pointer, params string[] focus) =>
            Signal(signal, new[] { Drop, Palette }, With(s => {
                s.Expected = expected; s.Pointer = pointer;
                if (signal == TutorialSignals.CodeLinePlaced || signal == TutorialSignals.SlotFilled)
                {
                    // A ':Kind' after the slot says what must be there (2-3 C07: get_my_pos()); a demo needs a palette block to drag.
                    string slot = !pointer.StartsWith(TutorialKeys.PalettePrefix, StringComparison.Ordinal) ? null :
                        signal == TutorialSignals.SlotFilled ? expected.Split(':')[0] :
                        focus.LastOrDefault(key => key.StartsWith(TutorialKeys.CodePrefix, StringComparison.Ordinal));
                    if (!string.IsNullOrEmpty(slot)) s.Demo = pointer + ">" + slot;
                }
            }, Focus(focus)));

        // 2-1 (play feedback 4: variables open in Stage 2): a shooter stood by the road; while True, then enemy = get_nearest_enemy()
        // inside it, then shoot(enemy) under that.
        static List<S> TwoOne() => new List<S> {
            L("2-1.A03", s => s.PlaceShooter = true),
            L("2-1.A04", Click(Unit0, s => s.Pointer = Unit0)),
            L("2-1.A05", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("2-1.B01", EditSignal(TutorialSignals.CodeLinePlaced, "1:While", "Editor.Palette.While", "Editor.Palette.While", "Editor.Code.Start")),
            L("2-1.B02", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/1:DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Code.Body.1"),
                s => s.AutoSlot = "Editor.Code.Body.1")),
            L("2-1.B03", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/1.0", "Editor.Palette.NearestEnemy", "Editor.Palette.NearestEnemy", "Editor.Code.Arg.1/1.0"),
                s => s.AutoSlot = "Editor.Code.Arg.1/1.0")),
            L("2-1.B04", With(Ed, Focus("Editor.Code.Line.1/1"))),
            L("2-1.B05", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2:Shot", "Editor.Palette.Shot", "Editor.Palette.Shot", "Editor.Code.After.1/1"),
                s => { s.AutoSlot = "Editor.Code.Body.1"; s.Demo = "Editor.Palette.Shot>Editor.Code.After.1/1"; })),
            L("2-1.B06", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/2.0", "Editor.Palette.Variable", "Editor.Palette.Variable", "Editor.Code.Arg.1/2.0"),
                s => s.AutoSlot = "Editor.Code.Arg.1/2.0")),
            L("2-1.B07", EditSignal(TutorialSignals.ProgramMatches, Code21, "Editor.Code.Name.1/2.0", "Editor.Code.Name.1/2.0")),
            L("2-1.C02", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(s => { s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            L("2-1.C02a", CloseClick),
            // 1-5's clear brought a warrior (GameData/Award.md): the lesson stands it by the road after the shooter (2-1's balance
            // assumes that spot, and installation order keeps the shooter Unit 0 and the warrior the newest for 2-3), then the
            // player gives it 1-3's loop (the stand-in code PlaceLessonRobot gives is cleared as the arrow points at it).
            L("2-1.C03", s => s.PlaceWarrior = true),
            L("2-1.C04", Click(Newest, s => { s.Pointer = Newest; s.Robot = -1; s.ClearProgram = true; })),
            L("2-1.C05", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; s.Robot = -1; })),
            L("2-1.C06", With(EditSignal(TutorialSignals.CodeLinePlaced, "1:While", "Editor.Palette.While", "Editor.Palette.While", "Editor.Code.Start"), s => s.Robot = -1)),
            L("2-1.C07", Code(Code13, With(
                s => { s.Pointer = "Editor.Palette.Slash"; s.AutoSlot = "Editor.Code.Body.1"; s.Demo = "Editor.Palette.Slash>Editor.Code.Body.1"; s.Robot = -1; },
                Focus("Editor.Palette.Slash", "Editor.Code.Body.1")))),
            L("2-1.C08", CloseClick),
            L("2-1.D02"),
            L("2-1.E01", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = Code21; }),
            L("2-1.E02", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
        };

        // 2-3 (게임 논리 검토, 3e52879): the warrior 2-1 stood by the road (the first warrior, not the newest robot: 2-2's shooter
        // stands after it) first shows slash() on and on, resting after each swing at air; then its loop finds
        // the nearest enemy and the player builds the if on its distance round slash().
        static readonly string Newest = TutorialKeys.Unit(-1);
        static readonly int WarriorIndex = TutorialKeys.FirstOf(RobotRole.Melee);
        static readonly string Warrior = TutorialKeys.Unit(WarriorIndex);
        static List<S> TwoThree() => new List<S> {
            L("2-3.A01"),
            L("2-3.A03", Click(Warrior, s => s.Pointer = Warrior)),
            L("2-3.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            // Held past the first swing until the enemy has walked through while the warrior rests.
            L("2-3.A05", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(
                s => { s.BaselineExample = true; s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            L("2-3.B01", With(Ed, Focus(Preview))),
            L("2-3.B02", With(Ed, s => s.DistanceExample = true, Focus("Editor.Code.Line.1/1"))),
            L("2-3.B04"), L("2-3.B05"),
            // The if becomes the loop's second line ("1/2"), a click adds it at the body's end.
            L("2-3.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2:If", "Editor.Palette.If", "Editor.Palette.If", "Editor.Code.After.1/1"),
                s => { s.AutoSlot = "Editor.Code.Body.1"; s.Demo = "Editor.Palette.If>Editor.Code.After.1/1"; })),
            L("2-3.C03", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/2.0", "Editor.Palette.Comparison", "Editor.Palette.Comparison", "Editor.Code.Arg.1/2.0"), s => s.AutoSlot = "Editor.Code.Arg.1/2.0")),
            L("2-3.C04", EditSignal(TutorialSignals.DraftValueMatches, "1/2.0|<=", "Editor.Code.Option.1/2.0", "Editor.Code.Option.1/2.0")),
            // enemy.distance() is the variable block named enemy. with distance( chosen after the dot (no block of its own).
            // `enemy.` typed up to the dot, then distance( from the picker the dot opens: two steps (the user, 2026-11-19: players
            // typed ".distance" on and skipped the step; the field now takes nothing after the dot).
            L("2-3.C06", EnemyIn("1/2.0.0", "enemy.")),
            L("2-3.C06a", Member("1/2.0.0", nameof(BlockKind.Distance))),
            L("2-3.C07", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/2.0.0.0:MyPos", "Editor.Palette.MyPos", "Editor.Palette.MyPos", "Editor.Code.Arg.1/2.0.0.0"), s => s.AutoSlot = "Editor.Code.Arg.1/2.0.0.0")),
            L("2-3.C09", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/2.0.1:MyAttackRange", "Editor.Palette.MyAttackRange", "Editor.Palette.MyAttackRange", "Editor.Code.Arg.1/2.0.1"), s => s.AutoSlot = "Editor.Code.Arg.1/2.0.1")),
            L("2-3.C10", With(Ed, Focus("Editor.Code.Arg.1/2.0"))),
            L("2-3.D02", With(EditSignal(TutorialSignals.ProgramMatches, Code23, "Editor.Palette.Slash", "Editor.Palette.Slash", "Editor.Code.Body.1/2"),
                s => { s.AutoSlot = "Editor.Code.Body.1/2"; s.Demo = "Editor.Palette.Slash>Editor.Code.Body.1/2"; })),
            L("2-3.D06", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(s => { s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            L("2-3.D07", With(Ed, Focus("Editor.Code.Body.1/2"))),
            L("2-3.D07a", CloseClick),
            L("2-3.E02", Signal(TutorialSignals.BattleStarted, new[] { Start }, s => s.Top = true)),
            // A beat after the warrior's first swing, so the player sees it before '벴다!'.
            L("2-3.E03", With(s => { s.Trigger = TutorialSignals.FirstAttack; s.TriggerDelay = 1.2f; })),
            L("2-3.E04", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = Code23; }),
            L("2-3.E06", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
        }.Select(s => { s.Robot = WarriorIndex; return s; }).ToList();

        static Action<S> Claim => Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; });
        // A variable block put in the slot and named, said in one line: enemy, or `enemy.` up to the dot that opens its member picker.
        static Action<S> EnemyIn(string path, string name = "enemy") => With(EditSignal(TutorialSignals.DraftValueMatches, path + "|" + name,
            "Editor.Code.Name." + path + "|Editor.Palette.Variable", "Editor.Palette.Variable", "Editor.Code.Arg." + path),
            s => { s.AutoSlot = "Editor.Code.Arg." + path; s.Demo = "Editor.Palette.Variable>Editor.Code.Arg." + path; });
        // The member chosen from the picker `enemy.` opened (distance(, is_dead(), type), the picker in the spotlight.
        static Action<S> Member(string path, string kind) => EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg." + path + ":" + kind,
            "Editor.Code.Option." + path, "Editor.Code.Option." + path);

        // The lesson's last steps: 닫기, a line that leaves the setup to the player, then the wave (hidden) and the reward.
        // Stage 3 on (a stage started from the map has most of its robots still in stock) and wherever other robots want the
        // new code too (2-5: the second shooter, by copy).
        static S[] FreeBattle(string wave, string hint) => new[] {
            L(wave + ".E00", CloseClick), L(wave + ".E01"),
            L(wave + ".E02", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = hint; }),
            L(wave + ".E03", Claim) };
        // A free wave: its opening lines (the goal bar lit on the last), the wave, the reward.
        static List<S> Free(string wave, string hint, int lines, int after = 0, Action<S> second = null)
        {
            var steps = new List<S>();
            for (int i = 2; i <= lines; i++) steps.Add(L(wave + ".A0" + i, i == 2 ? second : i == lines && after == 0 ? Focus(TutorialKeys.Goal) : null));
            steps.Add(L(wave + ".B01", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = hint; }));
            for (int i = 2; i <= 1 + after; i++) steps.Add(L(wave + ".B0" + i));
            steps.Add(L(wave + ".B0" + (2 + after), Claim));
            return steps;
        }
        // 2-2 (a second shooter, given by 2-1, to code alone with 2-1's code), 2-4 (2-3's condition), 2-6 (the tank, given: it holds the road without code), 2-7 the boss.
        static List<S> TwoTwo() => Free("2-2", Code21, 4);
        static List<S> TwoFour() => Free("2-4", Code23, 4);
        static List<S> TwoSix() => Free("2-6", Code21, 4, 1);
        static List<S> TwoSeven() => Free("2-7", null, 4, 1);
        // Stages 3 and 4 have no free waves but the boss (2026-12-04: six robots, the cap, stand by then): 3-4 and 4-5.
        static List<S> ThreeFour() => Free("3-4", null, 4, 1);
        static List<S> FourFive() => Free("4-5", null, 4, 1);

        // 2-5: 2-1's loop finds an enemy and shoots it once a turn, so the target changes with every shot; the player puts the
        // shot in `while not enemy.is_dead():` (the while with a condition, not, then enemy.is_dead() from the member picker).
        static List<S> TwoFive() => new List<S> {
            L("2-5.A02"),
            L("2-5.A03", Click(Unit0, s => s.Pointer = Unit0)),
            L("2-5.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("2-5.A05", With(Ed, s => s.Example = "2-5", Focus("Editor.Code.Line.1/1"))),
            L("2-5.B01", With(Ed, Focus("Editor.Code.Line.1"))),
            L("2-5.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2:WhileCondition", "Editor.Palette.WhileCondition", "Editor.Palette.WhileCondition", "Editor.Code.After.1/1"),
                s => { s.AutoSlot = "Editor.Code.Body.1"; s.Demo = "Editor.Palette.WhileCondition>Editor.Code.After.1/1"; })),
            L("2-5.C02", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/2.0:Not", "Editor.Palette.Not", "Editor.Palette.Not", "Editor.Code.Arg.1/2.0"),
                s => s.AutoSlot = "Editor.Code.Arg.1/2.0")),
            L("2-5.C03", EnemyIn("1/2.0.0", "enemy.")),
            L("2-5.C04", Member("1/2.0.0", nameof(BlockKind.IsDead))),
            L("2-5.C05", With(Ed, Focus("Editor.Code.Arg.1/2.0"))),
            L("2-5.D01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2/1:Shot", "Editor.Palette.Shot", "Editor.Palette.Shot", "Editor.Code.Body.1/2"),
                s => { s.AutoSlot = "Editor.Code.Body.1/2"; s.Demo = "Editor.Palette.Shot>Editor.Code.Body.1/2"; })),
            L("2-5.D02", EnemyIn("1/2/1.0")),
            L("2-5.D03", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(s => { s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            L("2-5.D04", With(Ed, Focus("Editor.Code.Line.1/2"))),
        }.Concat(FreeBattle("2-5", Code25)).ToList();

        // 3-1 (the old 2-6, now a stage's first wave: the lesson stands a shooter by the road when none stands, as a stage
        // started from the map has none): 2-5's inner loop keeps shooting its enemy after it ran out of range; break leaves
        // the loop then, and the outer one finds the nearest again. Then a second shooter gets the code by copy and paste.
        static List<S> ThreeOne() => OnShooter(new List<S> {
            L("3-1.A02"), L("3-1.A02a", s => s.PlaceShooter = true),
            L("3-1.A03", Click(Shooter, s => s.Pointer = Shooter)),
            L("3-1.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("3-1.B01", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(
                s => { s.Example = "3-1"; s.RestartPreview = true; s.Preview = true; s.Hold = PreviewHoldSeconds; }, Focus("Editor.Code.Line.1/2", Preview)))),
            L("3-1.B02", With(Ed, Focus("Editor.Code.Line.1/2"))), L("3-1.B03", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("3-1.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2/1:If", "Editor.Palette.If", "Editor.Palette.If", "Editor.Code.Before.1/2/1"),
                s => s.Demo = "Editor.Palette.If>Editor.Code.Before.1/2/1")),
            L("3-1.C02", With(EditSignal(TutorialSignals.DraftValueMatches, "1/2/1.0|>", "Editor.Code.Option.1/2/1.0|Editor.Palette.Comparison", "Editor.Palette.Comparison", "Editor.Code.Arg.1/2/1.0"),
                s => { s.AutoSlot = "Editor.Code.Arg.1/2/1.0"; s.Demo = "Editor.Palette.Comparison>Editor.Code.Arg.1/2/1.0"; })),
            // `enemy.` and distance( from its picker, then get_my_pos() in its brackets and my_attack_range() on the right.
            L("3-1.C03", EnemyIn("1/2/1.0.0", "enemy.")),
            L("3-1.C03a", Member("1/2/1.0.0", nameof(BlockKind.Distance))),
            L("3-1.C03b", Signal(TutorialSignals.ConditionBuilt, new[] { Drop, Palette }, With(s => {
                s.Expected = "enemy.distance(get_my_pos()) > my_attack_range()"; s.AutoSlot = "Editor.Code.Arg.1/2/1.0.0";
                // get_my_pos() first, then my_attack_range(): the arrow and the drag demo move on once the bracket is filled.
                s.Pointer = "Editor.Palette.MyPos|Editor.Palette.MyAttackRange";
                s.Demo = "Editor.Palette.MyPos>Editor.Code.Arg.1/2/1.0.0.0|Editor.Palette.MyAttackRange>Editor.Code.Arg.1/2/1.0.1"; },
                Focus("Editor.Code.Arg.1/2/1.0.0", "Editor.Code.Arg.1/2/1.0.1")))),
            L("3-1.C04", With(EditSignal(TutorialSignals.ProgramMatches, Code31, "Editor.Palette.Break", "Editor.Palette.Break", "Editor.Code.Body.1/2/1"),
                s => { s.AutoSlot = "Editor.Code.Body.1/2/1"; s.Demo = "Editor.Palette.Break>Editor.Code.Body.1/2/1"; })),
            L("3-1.D01", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(s => { s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            L("3-1.D02", With(Ed, Focus("Editor.Code.Body.1/2/1"))),
            // The second shooter gets this code by copy and paste (the user, 2026-11-19: the right-click 복사 where a second robot
            // needs the first one's code). The right-click on the top line, while True, copies the loop with every line in it.
            L("3-1.F01", With(Ed, Focus("Editor.Code.Line.1"))),
            // The arrow and the outline on while True's own row (Editor.Code.Head.1): round the whole loop they left the line no
            // place clear of the row to right-click.
            L("3-1.F02", Signal(TutorialSignals.CodeCopied, new[] { Drop }, With(s => { s.Pointer = "Editor.Code.Head.1"; s.Preview = true; }, Focus("Editor.Code.Head.1")))),
            L("3-1.F02a", CloseClick),
            // 2-6's clear brought this shooter, and a stage starts with every robot in stock, so one is there however it began.
            L("3-1.F03", Click(TutorialKeys.RobotButton((int)RobotRole.Ranged), s => s.Dim = true)),
            // Beside the road, so no road lit (play test 2026-11-20: the lit road drew the click onto it, where only a tank may
            // stand) and no dim: the whole map shows, and the placement ring greys over the road.
            L("3-1.F04", Signal(TutorialSignals.RobotPlaced, new[] { TutorialKeys.Deployment }, s => s.Undimmed = true)),
            L("3-1.F05", Click(Newest, s => { s.Pointer = Newest; s.Robot = -1; })),
            L("3-1.F06", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; s.Robot = -1; })),
            // Pasted where it was clicked; near the start slot it snaps there.
            L("3-1.F07", Signal(TutorialSignals.ProgramMatches, new[] { Drop }, With(s => { s.Expected = Code31; s.Pointer = "Editor.Code.Start"; s.Preview = true; s.Robot = -1; },
                Focus("Editor.Code.Start")))),
            L("3-1.F08", With(Ed, s => s.Robot = -1, Focus(Palette))),
        }.Concat(FreeBattle("3-1", Code31)));

        // 3-2 (the old 2-8; block(), 3-1's reward, told first): 3-1's answer, then an if under enemy = get_nearest_enemy() that continues while the nearest enemy
        // is no tank; a warrior stands by the road for the small ones (stood by the lesson when none does). The other shooters
        // get the code from the player (a line says how): the old lesson pasted it onto the newest robot, which in a stage
        // begun from the map can be any robot.
        static List<S> ThreeTwo() => OnShooter(new List<S> {
            L("3-2.A01"), L("3-2.A02", s => s.PlaceWarrior = true),
            L("3-2.A03", Click(Shooter, s => s.Pointer = Shooter)),
            L("3-2.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("3-2.B01", With(Ed, s => s.Example = "3-2", Focus("Editor.Code.Line.1/1"))),
            L("3-2.B02", With(Ed, Focus("Editor.Code.Line.1/2"))), L("3-2.B03", With(Ed, Focus("Editor.Code.Line.1"))),
            L("3-2.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2:If", "Editor.Palette.If", "Editor.Palette.If", "Editor.Code.After.1/1"),
                s => s.Demo = "Editor.Palette.If>Editor.Code.After.1/1")),
            // The comparison put in the if and its sign turned to != (one line: the block, then its picker).
            L("3-2.C02", With(EditSignal(TutorialSignals.DraftValueMatches, "1/2.0|!=", "Editor.Code.Option.1/2.0|Editor.Palette.Comparison", "Editor.Palette.Comparison", "Editor.Code.Arg.1/2.0"),
                s => { s.AutoSlot = "Editor.Code.Arg.1/2.0"; s.Demo = "Editor.Palette.Comparison>Editor.Code.Arg.1/2.0"; })),
            L("3-2.C03", EnemyIn("1/2.0.0", "enemy.")),
            L("3-2.C03a", Member("1/2.0.0", nameof(BlockKind.EnemyTypeOf))),
            L("3-2.C04", With(EditSignal(TutorialSignals.DraftValueMatches, "1/2.0.1|Tank", "Editor.Code.Option.1/2.0.1|Editor.Palette.EnemyTypeName", "Editor.Palette.EnemyTypeName", "Editor.Code.Arg.1/2.0.1"),
                s => { s.AutoSlot = "Editor.Code.Arg.1/2.0.1"; s.Demo = "Editor.Palette.EnemyTypeName>Editor.Code.Arg.1/2.0.1"; })),
            L("3-2.C05", With(EditSignal(TutorialSignals.ProgramMatches, Code32, "Editor.Palette.Continue", "Editor.Palette.Continue", "Editor.Code.Body.1/2"),
                s => { s.AutoSlot = "Editor.Code.Body.1/2"; s.Demo = "Editor.Palette.Continue>Editor.Code.Body.1/2"; })),
            L("3-2.D01", Signal(TutorialSignals.PreviewHit, new[] { Preview }, With(s => { s.Preview = true; s.RestartPreview = true; s.Hold = PreviewHoldSeconds; }, Focus(Preview)))),
            L("3-2.D02", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("3-2.F01", With(Ed, Focus("Editor.Code.Head.1"))),
        }.Concat(FreeBattle("3-2", Code32)));

        // 3-3 (the reflector, 3-2's reward, told first): the shooter's code built again from the first line, around `for enemy in get_enemies():` (the list slot
        // comes filled with get_enemies(); the loop's name, e, is renamed enemy): a search over every enemy, front first.
        static List<S> ThreeThree() => OnShooter(new List<S> {
            L("3-3.A01"), L("3-3.A02", s => s.PlaceShooter = true),
            L("3-3.A03", Click(Shooter, s => s.Pointer = Shooter)),
            L("3-3.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("3-3.B01", With(Ed, s => s.ClearProgram = true, Focus(Drop))),
            L("3-3.B02", EditSignal(TutorialSignals.CodeLinePlaced, "1:While", "Editor.Palette.While", "Editor.Palette.While", "Editor.Code.Start")),
            L("3-3.B03", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/1:ForEach", "Editor.Palette.ForEach", "Editor.Palette.ForEach", "Editor.Code.Body.1"),
                s => s.AutoSlot = "Editor.Code.Body.1")),
            L("3-3.B04", With(Ed, Focus("Editor.Code.Arg.1/1.0"))), L("3-3.B05", With(Ed, Focus("Editor.Code.Line.1/1"))),
            L("3-3.B06", EditSignal(TutorialSignals.DraftValueMatches, "1/1|enemy", "Editor.Code.Name.1/1", "Editor.Code.Name.1/1")),
            // The rest, a reflecting reflector skipped and every enemy in range shot (no break since 2026-12-05: the for goes through them
            // all), is put in with the whole answer and told about line by line.
            L("3-3.C01", With(Ed, s => s.Example = "3-3b", Focus("Editor.Code.Body.1/1"))),
            L("3-3.C02", With(Ed, Focus("Editor.Code.Line.1/1/1"))), L("3-3.C03", With(Ed, Focus("Editor.Code.Line.1/1/2"))),
            L("3-3.C04", With(Ed, Focus("Editor.Code.Line.1/1/2/1"))),
            L("3-3.D01", With(Ed, Focus("Editor.Code.Line.1/1"))), L("3-3.D02", With(Ed, Focus("Editor.Code.Line.1/1"))),
        }.Concat(FreeBattle("3-3", Code33)));

        // 4-1 (a stage's first wave: the lesson stands a shooter by the road when none stands): 3-3's search shoots any segment
        // of a queue centipede, and only its front takes the hit. The first shooter (A, the centipedes from now on) gets the
        // search on `target = enemy.front()`: prepared with that line left out, which the player builds.
        static List<S> FourOne() => OnShooter(new List<S> {
            L("4-1.A02"), L("4-1.A02a", s => s.PlaceShooter = true),
            L("4-1.A03", Click(Shooter, s => s.Pointer = Shooter)),
            L("4-1.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("4-1.B01", With(Ed, s => s.Example = "3-3b", Focus("Editor.Code.Line.1/1/2/1"))),
            L("4-1.B02", With(Ed, Focus("Editor.Code.Line.1/1/2/1"))), L("4-1.B03", With(Ed, Focus("Editor.Code.Line.1/1/2/1"))),
            L("4-1.B04", With(Ed, s => s.Example = "4-1", Focus("Editor.Code.Line.1/1/1", "Editor.Code.Line.1/1/2"))),
            L("4-1.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/1/2/1:DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Code.Body.1/1/2"),
                s => { s.AutoSlot = "Editor.Code.Body.1/1/2"; s.Demo = "Editor.Palette.DeclareVariable>Editor.Code.Body.1/1/2"; })),
            L("4-1.C01a", EditSignal(TutorialSignals.DraftValueMatches, "1/1/2/1|target", "Editor.Code.Name.1/1/2/1", "Editor.Code.Name.1/1/2/1")),
            L("4-1.C02", EnemyIn("1/1/2/1.0", "enemy.")),
            L("4-1.C02a", Member("1/1/2/1.0", nameof(BlockKind.Front))),
            L("4-1.D01", With(Ed, Focus("Editor.Code.Line.1/1/2"))),
            L("4-1.D02", With(Ed, Focus("Editor.Code.Head.1"))),
        }.Concat(FreeBattle("4-1", Code41)));

        // 4-2: 4-1's answer on the same shooter, then an if under its queue's if that puts the top in the box for a stack
        // centipede (its front is the bottom, which takes nothing).
        static List<S> FourTwo() => OnShooter(new List<S> {
            L("4-2.A02", s => s.PlaceShooter = true),
            L("4-2.A03", Click(Shooter, s => s.Pointer = Shooter)),
            L("4-2.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("4-2.B01", With(Ed, s => s.Example = "4-2", Focus("Editor.Code.Line.1/1/2"))),
            L("4-2.B02", With(Ed, Focus("Editor.Code.Arg.1/1/2/1.0"))), L("4-2.B03", With(Ed, Focus("Editor.Code.Line.1/1/2"))),
            // 4-1's answer has ifs at 1/1/2 to 1/1/4 already: a new if is in once line 1/1/5 (the shot before) is an if.
            L("4-2.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/1/5:If", "Editor.Palette.If", "Editor.Palette.If", "Editor.Code.After.1/1/2"),
                s => s.Demo = "Editor.Palette.If>Editor.Code.After.1/1/2")),
            L("4-2.C02", With(EditSignal(TutorialSignals.DraftValueMatches, "1/1/3.0|==", "Editor.Code.Option.1/1/3.0|Editor.Palette.Comparison", "Editor.Palette.Comparison", "Editor.Code.Arg.1/1/3.0"),
                s => { s.AutoSlot = "Editor.Code.Arg.1/1/3.0"; s.Demo = "Editor.Palette.Comparison>Editor.Code.Arg.1/1/3.0"; })),
            L("4-2.C03", EnemyIn("1/1/3.0.0", "enemy.")),
            L("4-2.C03a", Member("1/1/3.0.0", nameof(BlockKind.EnemyTypeOf))),
            L("4-2.C04", With(EditSignal(TutorialSignals.DraftValueMatches, "1/1/3.0.1|Stack", "Editor.Code.Option.1/1/3.0.1|Editor.Palette.EnemyTypeName", "Editor.Palette.EnemyTypeName", "Editor.Code.Arg.1/1/3.0.1"),
                s => { s.AutoSlot = "Editor.Code.Arg.1/1/3.0.1"; s.Demo = "Editor.Palette.EnemyTypeName>Editor.Code.Arg.1/1/3.0.1"; })),
            L("4-2.C05", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/1/3/1:DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Palette.DeclareVariable", "Editor.Code.Body.1/1/3"),
                s => { s.AutoSlot = "Editor.Code.Body.1/1/3"; s.Demo = "Editor.Palette.DeclareVariable>Editor.Code.Body.1/1/3"; })),
            L("4-2.C05a", EditSignal(TutorialSignals.DraftValueMatches, "1/1/3/1|target", "Editor.Code.Name.1/1/3/1", "Editor.Code.Name.1/1/3/1")),
            L("4-2.C06", EnemyIn("1/1/3/1.0", "enemy.")),
            L("4-2.C06a", Member("1/1/3/1.0", nameof(BlockKind.Top))),
            L("4-2.D01", With(Ed, Focus("Editor.Code.Line.1/1/3"))),
            L("4-2.D02", With(Ed, Focus("Editor.Code.Head.1"))),
        }.Concat(FreeBattle("4-2", Code42)));

        // 4-3: the library (4-2's reward). Its 편집 opens it with 4-2's search moved into shoot_centipede() (told about, not built); the
        // first shooter's loop is emptied and the player builds the one line that calls it (the 함수 부르기 block, named).
        // The other shooters are told to take the same line (the lesson runner gives it to them).
        static Action<S> Library(Action<S> more = null) => Signal(TutorialSignals.EditorOpened, new[] { TutorialKeys.TeamBoard }, With(s => s.Pointer = TutorialKeys.TeamBoard, more));
        // The 함수 부르기 block put in the emptied loop (the 제어 tab first, where it is) and named: two steps.
        static S[] CallSteps(string name, params string[] ids) => new[] {
            L(ids[0], Click(TutorialKeys.PaletteTab(0), With(Ed, s => s.Pointer = TutorialKeys.PaletteTab(0), Focus(TutorialKeys.PaletteTab(0))))),
            L(ids[1], With(EditSignal(TutorialSignals.CodeLinePlaced, "1/1:Call", "Editor.Palette.Call", "Editor.Palette.Call", "Editor.Code.Body.1"),
                s => { s.AutoSlot = "Editor.Code.Body.1"; s.Demo = "Editor.Palette.Call>Editor.Code.Body.1"; })),
            L(ids[2], EditSignal(TutorialSignals.DraftValueMatches, "1/1|" + name, "Editor.Code.Name.1/1", "Editor.Code.Name.1/1")) };
        static List<S> FourThree() => OnShooter(new List<S> {
            L("4-3.A02"), L("4-3.A03"),
            L("4-3.B01", Library()),
            L("4-3.B02", With(Ed, s => s.Example = "4-3l", Focus(Drop))),
            L("4-3.B03", With(Ed, Focus(Drop))),
            L("4-3.B04", CloseClick),
            L("4-3.C01", Click(Shooter, s => s.Pointer = Shooter)),
            L("4-3.C02", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("4-3.C03", With(Ed, s => s.Example = "4-3c", Focus("Editor.Code.Line.1"))),
        }.Concat(CallSteps("shoot_centipede", "4-3.C04", "4-3.C05", "4-3.C06")).Concat(new[] {
            L("4-3.D01", With(Ed, Focus("Editor.Code.Line.1/1"))),
            L("4-3.D02", With(Ed, Focus("Editor.Code.Head.1"))),
        }).Concat(FreeBattle("4-3", Code43)));

        // 4-4: the third shooter (C; stood if fewer than three stand) starts on the nearest enemy put in target and shot;
        // `while target.left or target.right:` above the shot is built by the player; its body (one step down, left when
        // there is one, else right) is put in with the whole answer and told about. Then that code moves into the library
        // as shoot_leaf() (put in and told about), and C's loop is emptied for the call the player builds.
        static List<S> FourFour() => OnShooter(new List<S> {
            L("4-4.A02", s => s.PlaceShooter = true),
            L("4-4.A03", Click(ShooterC, s => s.Pointer = ShooterC)),
            L("4-4.A04", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("4-4.B01", With(Ed, s => s.Example = "4-4", Focus("Editor.Code.Line.1/1"))),
            L("4-4.B02", With(Ed, Focus("Editor.Code.Line.1/1"))), L("4-4.B03", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("4-4.C01", With(EditSignal(TutorialSignals.CodeLinePlaced, "1/2:WhileCondition", "Editor.Palette.WhileCondition", "Editor.Palette.WhileCondition", "Editor.Code.Before.1/2"),
                s => s.Demo = "Editor.Palette.WhileCondition>Editor.Code.Before.1/2")),
            L("4-4.C02", With(EditSignal(TutorialSignals.SlotFilled, "Editor.Code.Arg.1/2.0:Or", "Editor.Palette.Or", "Editor.Palette.Or", "Editor.Code.Arg.1/2.0"),
                s => s.AutoSlot = "Editor.Code.Arg.1/2.0")),
            L("4-4.C03", EnemyIn("1/2.0.0", "target.")),
            L("4-4.C03a", Member("1/2.0.0", nameof(BlockKind.Left))),
            L("4-4.C04", EnemyIn("1/2.0.1", "target.")),
            L("4-4.C04a", Member("1/2.0.1", nameof(BlockKind.Right))),
            L("4-4.C05", With(Ed, s => s.Example = "4-4b", Focus("Editor.Code.Line.1/2"))),
            L("4-4.D01", With(Ed, Focus("Editor.Code.Body.1/2"))),
            L("4-4.D02", With(Ed, Focus("Editor.Code.Line.1/2"))),
            L("4-4.D03", CloseClick),
            L("4-4.F01", Library()),
            L("4-4.F02", With(Ed, s => s.Example = "4-4l", Focus(Drop))),
            L("4-4.F03", CloseClick),
            L("4-4.G01", Click(ShooterC, s => s.Pointer = ShooterC)),
            L("4-4.G02", Signal(TutorialSignals.EditorOpened, new[] { Develop }, s => { s.Pointer = Develop; s.Preview = true; })),
            L("4-4.G03", With(Ed, s => s.Example = "4-4c", Focus("Editor.Code.Line.1"))),
        }.Concat(CallSteps("shoot_leaf", "4-4.G04", "4-4.G05", "4-4.G06"))
        .Concat(new[] { L("4-4.H01", With(Ed, Focus("Editor.Code.Line.1/1"))) }).Concat(FreeBattle("4-4", Code44)), 2);

        static List<S> OneFour() => new List<S> {
            L("1-4.A02"), L("1-4.A03"), L("1-4.A04"),
            L("1-4.B01", s => { s.Trigger = TutorialSignals.WaveCleared; s.HintCode = Code13; }),
            L("1-4.B03"),
            L("1-4.B04", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
        };

        static List<S> OneFive() => new List<S> {
            L("1-5.A02"), L("1-5.A03"), L("1-5.A04"),
            L("1-5.B01", s => { s.Trigger = TutorialSignals.WaveCleared; }),
            L("1-5.B02"), L("1-5.B03"),
            L("1-5.B04", Click("Battle.ClaimRewards", s => { s.Pointer = "Battle.ClaimRewards"; s.Top = true; })),
        };
        // Script code names in the code colour (1-4 already has backticks).
        static readonly Regex CodeNames = new Regex(@"(?<![A-Za-z0-9_.`])(" + string.Join("|", new[] {
            "enemy.distance(get_my_pos())", ".distance(get_my_pos())", "enemy.distance()", "get_nearest_enemy()", "get_my_pos()", "my_attack_range()",
            "enemy.is_dead()", "is_dead()", "enemy.reflecting", "reflecting", "get_enemies()", "enemy.type", "Enemy.Tank", "Enemy.", "Tank", "type", "break", "continue",
            "enemy.front()", "front()", "enemy.top()", "top()", "shoot_centipede()", "shoot_leaf()", "def", "target.left", "target.right", "target",
            "enemy_distance", "while True", "slash()", "block()", "shoot()", ".hp", "enemy", "while", "for", "not", "if", "<=", "!=" }.Select(Regex.Escape)) + @")(?![A-Za-z0-9_(`])");

        static Dictionary<string, List<Line>> ParseScript(string path)
        {
            var result = new Dictionary<string, List<Line>>();
            var pattern = new Regex(@"^\[(\d-\d+\.[A-Z]\d\d[a-z]?)\] (?:\{(!|[12]?b?)\} )?(?:\((?:ui|UI)로 표시\)\s*)?(\S+) : (.*)$");
            foreach (var raw in File.ReadAllLines(path))
            {
                var m = pattern.Match(raw);
                if (!m.Success) continue;
                string text = m.Groups[4].Value.Trim().Replace("\\n", "\n").Replace(" \n ", "\n");
                if (!text.Contains("`")) text = CodeNames.Replace(text, "`$1`");
                if (!result.TryGetValue(m.Groups[1].Value, out var said)) result.Add(m.Groups[1].Value, said = new List<Line>());
                string tag = m.Groups[2].Value;
                said.Add(new Line { Speaker = m.Groups[3].Value, Text = text, Block = tag.EndsWith("b"),
                    Hidden = tag == "!" ? 4 : tag.StartsWith("1") ? 1 : tag.StartsWith("2") ? 2 : 3 });
            }
            return result;
        }

        static TutorialSequence Write(string id, int wave, List<S> steps, int stage = 1)
        {
            string path = $"{(stage == 1 ? Folder : StagesFolder)}/Tutorial_{id}.asset";
            var sequence = AssetDatabase.LoadAssetAtPath<TutorialSequence>(path);
            if (!sequence) { sequence = ScriptableObject.CreateInstance<TutorialSequence>(); AssetDatabase.CreateAsset(sequence, path); }
            sequence.sequenceId = id; sequence.enabled = true; sequence.stage = stage; sequence.wave = wave;
            sequence.entryPhase = TutorialEntryPhase.Preparation; sequence.typeSpeed = 40;
            sequence.steps = steps.Select(s =>
            {
                return new TutorialStep {
                    stepId = s.Id, kind = s.Kind, dialoguePosition = s.Top ? TutorialDialoguePosition.Top : TutorialDialoguePosition.Bottom,
                    texts = s.Lines.Select((line, i) => new TutorialText { textId = "t" + (i + 1), speaker = line.Speaker, text = line.Text, focusKeys = s.Focus, highlightKeys = s.Highlight,
                        hiddenFromLevel = line.Hidden, blockHowTo = line.Block }).ToArray(),
                    targetKeys = s.Targets, dim = s.Dim, blockInput = true, outline = true, roundFocus = s.Round, rushTank = s.Rush,
                    completionMode = s.Kind == TutorialStepKind.ActionGuide ? s.Mode : TutorialCompletionMode.Unconfigured, completionSignal = s.Signal,
                    requiredSlotBlock = s.RequiredSlotBlock,
                    // A line on screen holds the battle, a hidden step's wait lets it run (the user: '대사 나올 때에는 0.2배속이 아닌 일시정지').
                    skipIf = s.SkipIf, pauseBattle = true, slowBattle = false,
                    allowPreview = s.Preview || id == "1-1" &&
                        ((s.Id.StartsWith("C", StringComparison.Ordinal) || s.Id.StartsWith("D", StringComparison.Ordinal)) && s.Id != "D10"),
                    highlightPadding = s.Padding, trigger = s.Trigger, expectedCode = s.Expected,
                    pointerKey = s.Pointer, autoSelectSlot = s.AutoSlot, hintCode = s.HintCode, pointerDelay = s.PointerDelay,
                    closeEditor = false, clearProgram = s.ClearProgram, openEditor = s.OpenEditor, robotIndex = s.Robot,
                    prepareDistanceExample = s.DistanceExample, prepareBaselineExample = s.BaselineExample, prepareExample = s.Example, restartPreview = s.RestartPreview, placeShooter = s.PlaceShooter, placeWarrior = s.PlaceWarrior, placeTank = s.PlaceTank,
                    introEntrance = s.Intro, undimmed = s.Undimmed, alertCards = s.Cards, autoAdvance = s.Auto, dismissable = s.Dismissable, holdSeconds = s.Hold, triggerDelay = s.TriggerDelay, dragDemo = s.Demo };
            }).ToArray();
            EditorUtility.SetDirty(sequence);
            return sequence;
        }

        // GameData/Award.md and Balance.md (GameDataApply): every wave's rewards on its clear, 1-1's start stock (the only
        // grant at a wave's start), coins, enemy groups and the robots' level-1 numbers; here only the lessons' topics and goals.
        public static string ApplyGameData()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Play 종료 후 적용하세요.");
            string log = Campaign();
            AssetDatabase.SaveAssets();
            return log;
        }
        static string Campaign()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<DefenseCampaignDefinition>($"{Folder}/StageOneCampaign.asset");
            var data = GameDataApply.Load(campaign.rules.upgradeMultiplier);
            var so = new SerializedObject(campaign);
            var lessons = so.FindProperty("progression.lessons");
            SerializedProperty Lesson(int stage, int wave)
            {
                for (int i = 0; i < lessons.arraySize; i++)
                {
                    var lesson = lessons.GetArrayElementAtIndex(i);
                    if (lesson.FindPropertyRelative("stage").intValue == stage && lesson.FindPropertyRelative("wave").intValue == wave) return lesson;
                }
                lessons.arraySize++;
                var added = lessons.GetArrayElementAtIndex(lessons.arraySize - 1);
                added.FindPropertyRelative("stage").intValue = stage; added.FindPropertyRelative("wave").intValue = wave;
                added.FindPropertyRelative("topic").stringValue = stage + "-" + wave; added.FindPropertyRelative("goal").stringValue = "";
                return added;
            }
            void Topic(int stage, int wave, string topic, string goal = "")
            { var lesson = Lesson(stage, wave); lesson.FindPropertyRelative("topic").stringValue = topic; lesson.FindPropertyRelative("goal").stringValue = goal; }
            // What each wave teaches (학습) or asks for (자유): shown on the stage card and as the wave's goal bar.
            Topic(1, 1, "베기와 실행 버튼", "근접 로봇을 배치하고 slash()와 '실행'으로 적 막기");
            Topic(1, 2, "베기 자유 플레이", "새 근접 로봇을 배치하고 '실행'으로 베기");
            Topic(1, 3, "반복문", "반복문으로 slash()를 여러 번 실행해 적 8마리 막기");
            Topic(1, 4, "반복 자유 플레이", "새 근접 로봇과 반복문으로 몰려오는 적 막기");
            Topic(1, 5, "반복 보스 실습", "반복문으로 작은 적을 모두 막고 보스 쓰러뜨리기");
            Topic(2, 1, "변수: 찾은 적을 상자에 담기(원거리)", "찾은 적을 변수에 담아 원거리 로봇으로 공격하기");
            Topic(2, 2, "자유: 두 번째 원거리 로봇", "새 원거리 로봇을 배치하고 2-1에서 만든 코드를 혼자 넣어 막기 · 빠른 적 첫 등장");
            Topic(2, 3, "조건문: 벨 때 고르기(근접 로봇)", "적이 공격 범위에 들어왔을 때만 베는 조건문으로 막기");
            Topic(2, 4, "자유: 두 번째 근접 로봇", "새 근접 로봇을 배치하고 2-3에서 배운 조건문을 혼자 넣어 빠른 적까지 막기");
            Topic(2, 5, "is_dead(): 한 적을 끝까지", "while not enemy.is_dead():로 고른 적을 쓰러질 때까지 쏘기");
            Topic(2, 6, "자유: 탱커 로봇 길막기", "탱커 로봇을 길 위에 세워 적을 몸으로 막고, 다른 로봇으로 처치하기");
            Topic(2, 7, "보스", "보스 등장 · 작은 적을 모두 막고 보스를 쓰러뜨리기");
            Topic(3, 1, "break: 사거리를 벗어나면 놓아주기", "빠른 적 등장 · 사거리 밖으로 나간 적은 break로 놓아주기 · 새 원거리 로봇엔 코드 복사");
            Topic(3, 2, "continue와 enemy.type", "단단한 적 등장 · 원거리 로봇은 continue로 단단한 적만, 작은 적은 근접 로봇이 · 근접·탱커 로봇은 block()으로 기절시키기");
            Topic(3, 3, "for: 여러 적 중에서 찾기", "반사병 등장 · for enemy in get_enemies():로 앞에서부터 찾기 · 반사 중(enemy.reflecting)이거나 사거리 밖이면 continue, 쏘면 break");
            Topic(3, 4, "보스", "보스 등장 · 작은 적을 모두 막고 보스를 쓰러뜨리기");
            // Stage 4 (자료구조): queue, stack, the team board's shared queue, a tree.
            Topic(4, 1, "큐: front()로 맨 앞 마디", "큐 지네 등장 · 첫 원거리 로봇이 target = enemy.front()로 맨 앞 마디를 담아 검사하고 쏘기");
            Topic(4, 2, "스택: top()으로 맨 위 마디", "스택 지네 등장 · target에 front()를 담고, 스택 지네면 top()으로 바꿔 담아 쏘기");
            Topic(4, 3, "라이브러리: 함께 쓰는 함수", "지네 떼 등장 · 라이브러리의 shoot_centipede()를 원거리 로봇마다 한 줄로 부르기");
            Topic(4, 4, "트리: 잎까지 내려가는 함수", "군단 트리 등장 · 잎까지 내려가 쏘는 코드를 라이브러리의 shoot_leaf()로 만들어 부르기");
            Topic(4, 5, "보스", "보스 등장 · 작은 적을 모두 막고 거대한 반사병 보스를 쓰러뜨리기");
            void Stock(SerializedProperty list, string field, IList<(int value, int count)> items)
            {
                list.arraySize = items.Count;
                for (int i = 0; i < items.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).FindPropertyRelative(field).intValue = items[i].value;
                    list.GetArrayElementAtIndex(i).FindPropertyRelative("count").intValue = items[i].count;
                }
            }
            var summary = new System.Text.StringBuilder("GameData 적용\n");
            var start = data.Awards.FirstOrDefault(a => a.Stage == 0) ?? new GameDataTables.Award();
            string Items(GameDataTables.Award a)
            {
                string text = string.Join(", ", a.Robots.Select(r => r.role + " ×" + r.count).Concat(a.Blocks.Select(b => b.kind + " ×" + b.count)));
                return text.Length > 0 ? text : "-";
            }
            summary.AppendLine("start: " + Items(start));
            var waves = data.Groups.Select(g => (g.Stage, g.Wave)).Concat(data.Awards.Where(a => a.Stage > 0).Select(a => (a.Stage, a.Wave))).Distinct().OrderBy(w => w).ToArray();
            foreach (var (stage, wave) in waves)
            {
                var lesson = Lesson(stage, wave);
                var award = data.Awards.FirstOrDefault(a => a.Stage == stage && a.Wave == wave) ?? new GameDataTables.Award();
                // No grants at a wave's start but 1-1's start stock; a wave's row is what its clear gives.
                var first = stage == 1 && wave == 1 ? start : new GameDataTables.Award();
                Stock(lesson.FindPropertyRelative("robots"), "role", first.Robots.Select(r => ((int)r.role, r.count)).ToList());
                Stock(lesson.FindPropertyRelative("blocks"), "kind", first.Blocks.Select(b => ((int)b.kind, b.count)).ToList());
                Stock(lesson.FindPropertyRelative("rewardRobots"), "role", award.Robots.Select(r => ((int)r.role, r.count)).ToList());
                Stock(lesson.FindPropertyRelative("rewards"), "kind", award.Blocks.Select(b => ((int)b.kind, b.count)).ToList());
                var coins = data.CoinRows.FirstOrDefault(c => c.Stage == stage && c.Wave == wave);
                lesson.FindPropertyRelative("startCoins").intValue = coins?.Start ?? -1;
                lesson.FindPropertyRelative("coinsPerKill").intValue = coins?.PerKill ?? -1;
                // Hint.md: the hint button's code for each robot this wave.
                data.Hints.TryGetValue((stage, wave), out var hints);
                lesson.FindPropertyRelative("hintMelee").stringValue = hints?.Melee ?? "";
                lesson.FindPropertyRelative("hintTank").stringValue = hints?.Tank ?? "";
                lesson.FindPropertyRelative("hintBoard").stringValue = hints?.Board ?? "";
                var ranged = lesson.FindPropertyRelative("hintRanged");
                ranged.arraySize = hints?.Ranged?.Length ?? 0;
                for (int i = 0; i < ranged.arraySize; i++) ranged.GetArrayElementAtIndex(i).stringValue = hints.Ranged[i];
                summary.AppendLine($"{stage}-{wave} 클리어 보상: {Items(award)}" + (coins != null && coins.Start >= 0 ? $" · 시작 코인 {coins.Start}" : ""));
            }
            for (int i = lessons.arraySize - 1; i >= 0; i--)
            {
                var lesson = lessons.GetArrayElementAtIndex(i);
                if (!waves.Contains((lesson.FindPropertyRelative("stage").intValue, lesson.FindPropertyRelative("wave").intValue))) lessons.DeleteArrayElementAtIndex(i);
            }
            // Balance.md: a boss comes once every minion is down (its delay unused) and takes 12 core health on reaching it; the
            // others the enemy's own. Roads stay as they were (1-5's minions walk the second one).
            var stages = so.FindProperty("stages");
            var enemyList = so.FindProperty("enemies");
            EnemyDefinition Data(string name)
            {
                var enemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"Assets/!_Project/Defense/Data/{name}.asset") ??
                    throw new InvalidOperationException(name + " enemy asset not found");
                // A kind the campaign did not have yet (Healer) joins its enemy list.
                if (!Enumerable.Range(0, enemyList.arraySize).Any(i => enemyList.GetArrayElementAtIndex(i).objectReferenceValue == enemy))
                { enemyList.arraySize++; enemyList.GetArrayElementAtIndex(enemyList.arraySize - 1).objectReferenceValue = enemy; }
                return enemy;
            }
            foreach (var stageGroups in data.Groups.GroupBy(g => g.Stage))
            {
                // A stage the tables add (4) starts as a copy of the last one (its roads), its waves rewritten below.
                if (stageGroups.Key == stages.arraySize + 1) stages.arraySize++;
                if (stageGroups.Key > stages.arraySize) throw new InvalidOperationException($"캠페인에 {stageGroups.Key}스테이지가 없습니다.");
                var waveList = stages.GetArrayElementAtIndex(stageGroups.Key - 1).FindPropertyRelative("waves");
                waveList.arraySize = stageGroups.Max(g => g.Wave);
                foreach (var waveGroups in stageGroups.GroupBy(g => g.Wave))
                {
                    var groups = waveList.GetArrayElementAtIndex(waveGroups.Key - 1).FindPropertyRelative("groups");
                    var routes = Enumerable.Range(0, groups.arraySize).Select(i => groups.GetArrayElementAtIndex(i).FindPropertyRelative("route").intValue).ToArray();
                    var list = waveGroups.ToArray();
                    groups.arraySize = list.Length;
                    for (int i = 0; i < list.Length; i++)
                    {
                        var g = groups.GetArrayElementAtIndex(i); var x = list[i];
                        g.FindPropertyRelative("enemy").objectReferenceValue = Data(x.Enemy);
                        g.FindPropertyRelative("route").intValue = i < routes.Length ? routes[i] : 0;
                        g.FindPropertyRelative("count").intValue = x.Count;
                        g.FindPropertyRelative("delay").floatValue = x.Delay;
                        g.FindPropertyRelative("interval").floatValue = x.Interval;
                        g.FindPropertyRelative("healthOverride").floatValue = x.Health;
                        g.FindPropertyRelative("speedOverride").floatValue = x.Speed;
                        g.FindPropertyRelative("leakDamageOverride").intValue = x.Boss ? 12 : 0;
                        g.FindPropertyRelative("boss").boolValue = x.Boss;
                    }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(campaign);
            foreach (var stats in data.Robots)
            {
                var robot = campaign.robots.FirstOrDefault(r => r && r.stats.role == stats.Role) ?? throw new InvalidOperationException(stats.Role + " 로봇 asset이 캠페인에 없습니다.");
                var r = new SerializedObject(robot);
                r.FindProperty("stats.damage").floatValue = stats.Damage;
                r.FindProperty("stats.interval").floatValue = stats.Interval;
                r.FindProperty("stats.range").floatValue = stats.Range;
                r.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(robot);
            }
            GameDataApply.MarkApplied();
            summary.Append($"적 그룹 {data.Groups.Count}개 · 로봇 {data.Robots.Count}종 · 경고 {data.Warnings.Count}개");
            return summary.ToString();
        }

        // Each experience level, with and without block coding: a lesson cut down must not get stuck. An action left out (but
        // a palette tab's click, whose tab the next step opens by itself) leaves out every action after it; so does a left-out
        // step that sets up the code (clears it, puts in an example), as the code is then not what the actions build on.
        // Robots a left-out step stands are stood at the lesson's start (TutorialDirector).
        public static string CheckExperience(IEnumerable<TutorialSequence> sequences)
        {
            var summary = new System.Text.StringBuilder("experience:");
            foreach (int level in new[] { 0, 1, 2, 3 })
                foreach (bool block in new[] { false, true })
                {
                    int lines = 0, steps = 0;
                    foreach (var sequence in sequences)
                    {
                        var shown = sequence.ForExperience(level, block, out var dropped);
                        try
                        {
                            lines += sequence.steps.Sum(s => s.texts.Length) - shown.steps.Sum(s => s.texts.Length); steps += dropped.Length;
                            for (int i = 0; i < sequence.steps.Length; i++)
                            {
                                var step = sequence.steps[i];
                                if (!dropped.Contains(step)) continue;
                                bool tab = step.targetKeys.Any(k => k.StartsWith(TutorialKeys.PaletteTabPrefix, StringComparison.Ordinal));
                                bool setsCode = step.clearProgram || step.prepareDistanceExample || step.prepareBaselineExample || !string.IsNullOrEmpty(step.prepareExample);
                                if (step.kind != TutorialStepKind.ActionGuide && !setsCode || step.kind == TutorialStepKind.ActionGuide && tab) continue;
                                var after = sequence.steps.Skip(i + 1).FirstOrDefault(s => s.kind == TutorialStepKind.ActionGuide && !dropped.Contains(s));
                                // Level 3 retains the standalone close, start and play controls after omitting code lessons.
                                if (level == 3 && after != null && after.targetKeys.All(k => k == TutorialKeys.Close || k == TutorialKeys.Start || k.StartsWith("Robot.Play.", StringComparison.Ordinal))) continue;
                                if (after != null) throw new InvalidOperationException($"경험 {level}{(block ? "+블록" : "")}: {sequence.sequenceId}.{step.stepId}을 건너뛰면 뒤의 {after.stepId}에서 막힙니다.");
                            }
                            if (level == 0 && !block && shown != sequence) throw new InvalidOperationException(sequence.sequenceId + ": 0단계에서 대사가 빠졌습니다.");
                        }
                        finally { if (shown != sequence) UnityEngine.Object.DestroyImmediate(shown); }
                    }
                    summary.Append($" {level}{(block ? "b" : "")}=-{lines} lines/-{steps} steps");
                }
            return summary.ToString();
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            lines = ParseScript(Path.Combine(Directory.GetCurrentDirectory(), Script));
            log.AppendLine("lines " + lines.Count);
            var sequences = new[] { Write("1-1", 1, OneOne()), Write("1-2", 2, OneTwo()), Write("1-3", 3, OneThree()), Write("1-4", 4, OneFour()), Write("1-5", 5, OneFive()),
                Write("2-1", 1, TwoOne(), 2), Write("2-2", 2, TwoTwo(), 2), Write("2-3", 3, TwoThree(), 2), Write("2-4", 4, TwoFour(), 2), Write("2-5", 5, TwoFive(), 2),
                Write("2-6", 6, TwoSix(), 2), Write("2-7", 7, TwoSeven(), 2),
                Write("3-1", 1, ThreeOne(), 3), Write("3-2", 2, ThreeTwo(), 3), Write("3-3", 3, ThreeThree(), 3), Write("3-4", 4, ThreeFour(), 3),
                Write("4-1", 1, FourOne(), 4), Write("4-2", 2, FourTwo(), 4), Write("4-3", 3, FourThree(), 4), Write("4-4", 4, FourFour(), 4),
                Write("4-5", 5, FourFive(), 4) };
            // A lesson asset no wave has any more (2-8 to 2-10 after the stages were cut to 5/7/7/10) would still play: every
            // enabled sequence in the project counts as a lesson (DevTest.Lessons).
            foreach (var guid in AssetDatabase.FindAssets("t:TutorialSequence", new[] { Folder, StagesFolder }))
            {
                string stale = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileName(stale).StartsWith("Tutorial_") && !sequences.Any(q => AssetDatabase.GetAssetPath(q) == stale)) { AssetDatabase.DeleteAsset(stale); log.AppendLine("removed " + stale); }
            }
            foreach (var s in sequences) log.AppendLine(s.sequenceId + ": " + s.steps.Length + " steps");
            log.AppendLine(CheckExperience(sequences));
            log.AppendLine(Campaign());
            AssetDatabase.SaveAssets();
            var director = UnityEngine.Object.FindObjectsByType<TutorialDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            var so = new SerializedObject(director);
            var list = so.FindProperty("sequences");
            // Only these: the old hand-made intros (Stages23 Intro_2-4 if/elif/else, Intro_3-1 for and boom(), Intro_3-4 while True)
            // taught what the new layout no longer does there (13차 179).
            var wired = sequences;
            list.arraySize = wired.Length;
            for (int i = 0; i < wired.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = wired[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            log.AppendLine("scene saved " + EditorSceneManager.SaveScene(director.gameObject.scene));
            return log.ToString();
        }
    }
}

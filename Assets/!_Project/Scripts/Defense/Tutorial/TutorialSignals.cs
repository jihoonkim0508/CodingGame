namespace CodingGame.Defense
{
    // Names shared by tutorial data (TutorialStep.completionSignal / trigger), the game hooks that report them,
    // and TutorialWatcher. Keep spellings in sync with the sequence assets.
    public static class TutorialSignals
    {
        // Reported by DefenseBattle / DefenseCodeEditor / DefenseAttackPreview through ReportTutorialAction.
        public const string TargetClicked = "TargetClicked", RobotPlaced = "RobotPlaced", EditorOpened = "EditorOpened",
            EditorClosed = "EditorClosed", BattleStarted = "BattleStarted", PreviewHit = "PreviewHit",
            PreviewSingleHit = "PreviewSingleHit", PreviewMultiHit = "PreviewMultiHit";
        // Produced by TutorialWatcher from the live simulation.
        public const string FirstKill = "FirstKill", FirstAttack = "FirstAttack", Leak = "Leak", WaveCleared = "WaveCleared", ProgramMatches = "ProgramMatches";
        // A tank-bodied enemy reached the core (besides Leak; 1-1 E05 waits for it, E05a is skipped by it).
        public const string LeakTank = "LeakTank";
        // The teaching robot's function has run to its end once this wave; an enemy has come into its range (1-1's Play lesson).
        public const string FunctionEnded = "FunctionEnded", EnemyInRange = "EnemyInRange";
        // A run of the teaching robot's function has ended and its swing played out, each run; a step that waits for it counts
        // only runs ending after it began (1-1 E03c: the one its 실행 called, watched at normal speed).
        public const string PlayEnded = "PlayEnded";
        // The swing that made the wave's first kill has played out (the robot could act again): 1-1 E04 waits for it, so the
        // line comes when the swing is over at whatever attack speed, not a fixed time after the kill.
        public const string KillSwingEnded = "KillSwingEnded";
        // Produced by TutorialDirector: a loose condition block in the editor reads as the step's expectedCode.
        public const string ConditionBuilt = "ConditionBuilt";
        // Produced by TutorialDirector: the editor slot named by the step's expectedCode (an Editor.Code.Arg.* key) holds a block,
        // before the line compiles (1-1 D04 places the variable block first, the name is typed in the next step).
        public const string SlotFilled = "SlotFilled";
        // Incomplete programs cannot emit ProgramMatches: inspect the live editor draft instead.
        public const string CodeLinePlaced = "CodeLinePlaced", SlotSelected = "SlotSelected";
        public const string DraftValueMatches = "DraftValueMatches";
        // A placed block copied with the code area's right-click menu (2-5: the second shooter gets the first one's code).
        public const string CodeCopied = "CodeCopied";
        // Speaker whose lines show as the system alert banner instead of the dialogue box.
        public const string SystemSpeaker = "시스템";
    }

    // Target keys bound in TutorialInputBridge (scene) and checked by DefenseBattle.TutorialAllows.
    public static class TutorialKeys
    {
        public const string Start = "Battle.Start", Pause = "Battle.Pause", Speed = "Battle.ToggleSpeed", Develop = "Battle.Develop", Deployment = "Battle.DeploymentArea", SelectedRobot = "Robot.Selected",
            DropZone = "Editor.ProgramDropZone", Palette = "Editor.BlockPalette", Close = "Editor.Close", RestoreAutomatic = "Editor.RestoreAutomatic",
            Hint = "Editor.Hint", Preview = "Editor.Preview", CoreHealth = "Battle.CoreHealth", Route = "Battle.Route", RewardPanel = "Battle.RewardPanel", NextWave = "Battle.NextWave",
            Floor = "Battle.Floor";
        // The wave's goal bar at the top (DefensePlayerHUD registers it while it shows): 2-2's first line points at it.
        public const string Goal = "Battle.Goal";
        // The team board's 편집 button (DefenseTeamBoardView registers it while the board shows): 4-5 opens the board with it.
        public const string TeamBoard = "Battle.TeamBoard";
        public const string CodePrefix = "Editor.Code.", PalettePrefix = "Editor.Palette.";
        // The code editor's bottom line (errors and state): 1-1 introduces it as the debugging line.
        public const string Status = CodePrefix + "Status";
        // The 자연어 · 블록 · 파이썬 tabs (the same code three ways): 1-1 tells about them.
        public const string Modes = CodePrefix + "Modes";
        const string UnitPrefix = "Robot.Unit.", RangePrefix = "Robot.Range.", PlayPrefix = "Robot.Play.";
        public const string RobotButtonPrefix = "Battle.Robot.";
        public static string RobotButton(int index) => Cached(buttons, RobotButtonPrefix, index);
        // Made once per index: the battle and the lesson ask for these every frame.
        static readonly System.Collections.Generic.Dictionary<int, string> buttons = new System.Collections.Generic.Dictionary<int, string>(),
            units = new System.Collections.Generic.Dictionary<int, string>(), ranges = new System.Collections.Generic.Dictionary<int, string>(),
            plays = new System.Collections.Generic.Dictionary<int, string>();
        static string Cached(System.Collections.Generic.Dictionary<int, string> made, string prefix, int index) =>
            made.TryGetValue(index, out var key) ? key : made[index] = prefix + index;
        // The index-th placed robot (by id, from 0, any role) and its attack range circle; DefenseBattle registers them.
        // TutorialStep.robotIndex counts warriors only; the two agree while Stage 1 has only warriors.
        public static string Unit(int index) => Cached(units, UnitPrefix, index);
        // Unit(RoleUnit + (int)role): the first placed robot of that kind, whatever was placed before it (TutorialWatcher.Robot);
        // NthOf(role, n): the n-th (from 0) placed robot of that kind (Stage 4's shooters A, B, C: one robot, one job).
        public const int RoleUnit = 100;
        public static int FirstOf(RobotRole role) => NthOf(role, 0);
        public static int NthOf(RobotRole role, int n) => RoleUnit + (int)role + 10 * n;
        // A role index's kind and place among its kind (NthOf read back).
        public static RobotRole RoleOf(int index) => (RobotRole)((index - RoleUnit) % 10);
        public static int NthIn(int index) => index >= RoleUnit ? (index - RoleUnit) / 10 : 0;
        public static string Range(int index) => Cached(ranges, RangePrefix, index);
        // The index-th robot's Play button under it (the HUD registers it while it shows).
        public static string Play(int index) => Cached(plays, PlayPrefix, index);
        // The code editor's palette tab (0 제어, 1 명령, 2 값, 3 논리); clicking it reports this key.
        public const string PaletteTabPrefix = PalettePrefix + "Tab.";
        public static string PaletteTab(int category) => PaletteTabPrefix + category;
        public static bool IsRange(string key) => key != null && key.StartsWith(RangePrefix, System.StringComparison.Ordinal);
        // World targets the game registers at run time; they need no scene binding.
        public static bool IsRuntime(string key) => key != null && (key == Route || key == Floor || key == Goal || key == TeamBoard || key.StartsWith(UnitPrefix, System.StringComparison.Ordinal) ||
            key.StartsWith(RangePrefix, System.StringComparison.Ordinal) || key.StartsWith(PlayPrefix, System.StringComparison.Ordinal));
        // Positions inside the code editor (Editor.Code.*, Editor.Palette.*), resolved by DefenseCodeEditor each frame.
        public static bool IsEditorArea(string key) => key != null && (key.StartsWith(CodePrefix, System.StringComparison.Ordinal) || key.StartsWith(PalettePrefix, System.StringComparison.Ordinal));
    }
}

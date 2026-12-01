WIP handoff (2026-12-01): patch scripts written for the stage restructure but NOT applied and NOT verified. Delete this folder
once they are applied. Each takes the worktree root as its first argument: python Tests/Handoff/<name>.py .

Ready to apply (small, independent of phase 2):
  stale.py           PythonTreeCompiler.StaleLoop: 2-5's new answer (while not enemy.is_dead():) is warned as a stale-target loop
                     today (the check looks for is_dead() in the loop's body only). Fix + RangedFocusCheck assertions.
  field.py           BeginnerLessonChecks.StartWave logs a FIELD line per wave (road + robot positions). Copy the FIELD lines of a
                     RunStageTwo / RunStageThree / RunStageFour log into Tests/Defense/BalanceField.txt: Tests/Defense/BalanceCheck.cs
                     (already in the dotnet project, it skips itself without that file) then plays stages 2-4 in the game's own
                     simulation in seconds (taught code / with level-ups / the code of the wave before). BALANCE_REPORT=1 prints the
                     table without the pass/fail check. Not run yet.

Balance tables:
  balance.py         the monster rows in the game's real numbers (stage 4 is still the old three waves); write_balance.py . balance.py
                     regenerates GameData/Balance.md's monster table and Award.md's coin table from it.

Phase 2 (stage 4, 10 waves), in this order, then ApplyAllFive:
  engine_phase2.py   TutorialKeys.TeamBoard + the board's 편집 as a tutorial target, TutorialStep.placeUtility, the team board shown
                     once [] is unlocked, DefenseCodeEditor.ExampleCode ids 4-1 ... 4-9b with holes (ExampleBlocks).
                     Check before running: DefenseTeamBoardView.cs needs `using CodingGame.BlockCoding;` for BlockKind; LoadLesson's
                     warning ("해금되지 않은 블록…") will fire for the examples with a hole, make it warn only when a block is locked.
  checks_phase2.py   LessonCodes stage 4 (Code41 ... Team410, Plan.Extra, Waves(4) = 10), GameDataCheck reads the board/extra codes
                     and checks every code reads back, BeginnerLessonChecks.RunStageFour / RecordStageFourForCheck, the team board
                     click, members after any name (jobs., node.).
  builder_phase2.py  FourOne ... FourTen, stage 4 topics, Write() list. Known issues to fix before running:
                     - remove its last rep(...) line (the Regex one, a no-op that may assert);
                     - 4-7: drop `s.Example = "4-7b0"` from B01; the shooter's steps must become C04 comparison placed and set to
                       "<" (DraftValueMatches "1/2/1.0|<", as 3-1.C02), C05 Fill("1/2/1.0.0", Index), C06 Named(".0.0.0", "priority"),
                       C07 Named(".0.0.1", "enemy."), C07a Member(type), C08 Example "4-7" (the whole answer) + its line; the
                       script document (doc_phase2.py) needs the matching [4-7.C04] ... [4-7.C08] lines.
  doc_phase2.py      appends the stage 4 sections (4-1 ... 4-10) to Docs/flow_stage1/tutorial_stage1_대본.md.
  Award.md / Balance.md stage 4 rows are not written yet (planned rows are in the handoff report).

runs.sh <method> ...  runs BeginnerLessonChecks.<method> headless one after another and keeps TestResults/Editor/<method>.log.

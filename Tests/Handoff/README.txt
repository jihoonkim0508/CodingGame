Balance and run tools of the 2026-12-01 stage rework (5 / 7 / 7 / 10 waves). The one-off patch scripts are applied and gone.

  balance.py         the monster rows (S-W, kind, count, delay, interval, health, speed, boss) of every wave in the game's real
                     numbers; write_balance.py . balance.py rewrites GameData/Balance.md's monster table and Award.md's coin table.
  runs.sh <method>   runs BeginnerLessonChecks.<method> headless one after another (RunStageTwo, RecordStageFourForCheck ...) and
                     keeps TestResults/Editor/<method>.log; the worktree path in it is this worktree's.

Tuning loop: edit balance.py, run write_balance.py, then
  BALANCE_ONLY=1 BALANCE_REPORT=1 dotnet run --project Tests/Defense/Defense.Check.csproj   (BALANCE_DETAIL=1: damage per role)
Tests/Defense/BalanceField.txt holds the runner's FIELD lines (road and robot spots) the table is played on; copy them again
from a RunStage* log when the lessons place robots differently.

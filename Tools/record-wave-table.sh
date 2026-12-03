#!/bin/bash
# Re-seeds the wave table (Assets/!_Project/Resources/Dev/WaveSetups.json) from the ideal play, then checks every jump on it.
#   Tools/record-wave-table.sh        stages 1 to 4, one after the other in one Unity run
#   Tools/record-wave-table.sh 3      that stage only
# Run it where no Unity editor has this project open (a worktree). A stage whose lesson run fails is not written; the script
# says so and exits 1. Logs: TestResults/Editor/record-wave-table.log (Unity), beginner-lessons.log (the last run's lessons),
# wave-table-check.log (the check).
cd "$(dirname "$0")/.." || exit 1
UNITY="/c/Program Files/Unity/Hub/Editor/6000.3.21f1/Editor/Unity.exe"
P=$(pwd -W)
mkdir -p TestResults/Editor
if [ -n "$1" ]; then method=RecordStage$1Cache; want=1; else method=RecordAllCaches; want=4; fi

# No -quit and no -nographics: the lesson run needs the game view and exits by itself (exit 139 at shutdown is harmless).
"$UNITY" -batchmode -projectPath "$P" -logFile "$P/TestResults/Editor/record-wave-table.log" -executeMethod CodingGame.Defense.Editor.BeginnerLessonChecks.$method
passed=$(grep -ac "^PASS" "$P/TestResults/Editor/record-wave-table.log")
if [ "$passed" -ne "$want" ]; then echo "seed failed: $passed of $want stages passed (only those were written)"; failed=1; fi

"$UNITY" -batchmode -projectPath "$P" -logFile "$P/TestResults/Editor/wave-table-check.unity.log" -executeMethod CodingGame.Defense.Editor.WaveSetupCheck.Run
tail -n 1 "$P/TestResults/Editor/wave-table-check.log"
grep -aq "^PASS" "$P/TestResults/Editor/wave-table-check.log" || failed=1
exit ${failed:-0}

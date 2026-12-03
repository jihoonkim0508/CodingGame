#!/bin/bash
# Re-makes the play caches (Assets/!_Project/Resources/Dev/PlayCache_N.json) from the ideal play, then checks none is out of date.
#   Tools/record-play-caches.sh        stages 1 to 4, one after the other in one Unity run
#   Tools/record-play-caches.sh 3      that stage only
# Run it where no Unity editor has this project open (a worktree). A stage whose lesson run fails is not written; the script
# says so and exits 1. Logs: TestResults/Editor/record-play-caches.log (Unity), beginner-lessons.log (the last run's lessons),
# play-cache-check.log (the check).
cd "$(dirname "$0")/.." || exit 1
UNITY="/c/Program Files/Unity/Hub/Editor/6000.3.21f1/Editor/Unity.exe"
P=$(pwd -W)
mkdir -p TestResults/Editor
if [ -n "$1" ]; then method=RecordStage$1Cache; want=1; else method=RecordAllCaches; want=4; fi

# No -quit and no -nographics: the lesson run needs the game view and exits by itself (exit 139 at shutdown is harmless).
"$UNITY" -batchmode -projectPath "$P" -logFile "$P/TestResults/Editor/record-play-caches.log" -executeMethod CodingGame.Defense.Editor.BeginnerLessonChecks.$method
grep -aE "^(PASS|FAIL|INTERRUPTED)|^\[캐시 제작\]|^PlayCache_[0-9]\.json" "$P/TestResults/Editor/record-play-caches.log"
passed=$(grep -ac "^PASS" "$P/TestResults/Editor/record-play-caches.log")
if [ "$passed" -ne "$want" ]; then echo "제작 실패: $want 중 $passed 스테이지만 통과 (통과한 스테이지만 새로 씀)"; failed=1; fi

"$UNITY" -batchmode -projectPath "$P" -logFile "$P/TestResults/Editor/play-cache-check.unity.log" -executeMethod CodingGame.Defense.Editor.PlayCacheCheck.Run
grep -a "^\[PlayCache\]\|^STALE\|^FRESH" "$P/TestResults/Editor/play-cache-check.log"
grep -aq "^FRESH" "$P/TestResults/Editor/play-cache-check.log" || failed=1
exit ${failed:-0}

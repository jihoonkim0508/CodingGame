#!/bin/bash
# usage: runs.sh <method> [<method> ...]; each runs the lesson check headless and keeps its log as TestResults/Editor/<method>.log
W="C:\\Dev\\CodingGame\\.claude\\worktrees\\agent-a2a11fbc95a0639a4"
cd /c/Dev/CodingGame/.claude/worktrees/agent-a2a11fbc95a0639a4 || exit 1
for m in "$@"; do
  "/c/Program Files/Unity/Hub/Editor/6000.3.21f1/Editor/Unity.exe" -batchmode -projectPath "$W" -logFile "$W\\TestResults\\Editor\\unity-$m.log" -executeMethod CodingGame.Defense.Editor.BeginnerLessonChecks.$m
  echo "== $m exit=$?"
  cp TestResults/Editor/beginner-lessons.log "TestResults/Editor/$m.log"
  grep -v "^STEP" "TestResults/Editor/$m.log" | grep "CLEAR\|PASS\|FAIL\|INTERRUPTED\|KEEP"
  grep -c "error CS" "TestResults/Editor/unity-$m.log"
done

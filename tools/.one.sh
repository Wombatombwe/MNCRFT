#!/usr/bin/env bash
# Runs Unity tests on Linux. "Game" builds the real game and plays it on a virtual screen, saving pictures.
# Usage: unity_tests.sh Rules|Game OUT_DIR   (UNITY=path to the Editor binary)
set -uo pipefail
mode=$1
out=$(mkdir -p "$2" && cd "$2" && pwd)
root=$(cd "$(dirname "$0")/.." && pwd)
unity=${UNITY:-$HOME/Unity/Hub/Editor/6000.3.31f1/Editor/Unity}
args=(-batchmode -projectPath "$root/Glubina" -runTests -testFilter 'TheHordeLearnsAndSendsAScout' -testResults "$out/$mode.xml" -logFile "$out/$mode.log")
if [ "$mode" = Game ]; then
  GLUBINA_SHOTS=$out xvfb-run -a -s "-screen 0 1600x900x24" "$unity" "${args[@]}" -testPlatform StandaloneLinux64
else
  "$unity" -nographics "${args[@]}" -testPlatform EditMode
fi
code=$?
grep -m1 -oE '<test-run [^>]*' "$out/$mode.xml" | grep -oE '(result|total|passed|failed)="[^"]*"' | tr '\n' ' '
echo
exit $code

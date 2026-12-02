#!/bin/zsh
# Rebuild the scene, build the APK, install and launch it on the connected PICO headset.
# Usage: tools/deploy.sh [--build-only] [--serial <adb serial>]   (the Unity Editor must have this project open)
set -e
PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
export PATH="$HOME/.unity/bin:$PATH"
U=(unity --no-banner)
P=(--project-path "$PROJECT")
cd "$PROJECT"

# wait until the Editor for this project is up and settled (first open: package download, import, compile)
wait_ready() {
  local i=0 st
  while true; do
    st=$("${U[@]}" status 2>/dev/null | awk -v p="$PROJECT" -F'\t' '$3==p {print $2}')
    if [ "$st" = "ready" ] && "${U[@]}" command "${P[@]}" --timeout 20 console get --tail 1 >/dev/null 2>&1; then return 0; fi
    [ -z "$st" ] && [ $i -gt 2 ] && { echo "no Unity Editor has this project open (open it first)"; exit 5; }
    (( i++ > 360 )) && { echo "the Editor did not become ready in 30 minutes"; exit 5; }
    sleep 5
  done
}
# run a main-thread command; retry while the Editor reports it is still settling (503)
cmd() {
  local o n=0
  while true; do
    o=$("${U[@]}" command "${P[@]}" "$@" 2>&1) && { echo "$o"; return 0; }
    if echo "$o" | grep -q "503\|still settling\|Server Busy" && (( n++ < 60 )); then sleep 5; continue; fi
    echo "$o"; return 1
  done
}

BUILD_ONLY=0; SERIAL=""
while [ $# -gt 0 ]; do
  case "$1" in
    --build-only) BUILD_ONLY=1 ;;
    --serial) SERIAL="$2"; shift ;;
  esac
  shift
done

PKG=$(sed -n '/applicationIdentifier:/,/^  [a-zA-Z]/s/^    Android: //p' ProjectSettings/ProjectSettings.asset | head -1)
SLUG=$(python3 -c 'import json;print(json.load(open("world.json"))["slug"])' 2>/dev/null || basename "$PROJECT")
APK="$PROJECT/Builds/$SLUG.apk"
# worlds other people are still working on: never overwrite them on a headset from here
for p in ${=PICO_WORLD_PROTECTED:-com.cyberzen.llmworld}; do
  if [ "$PKG" = "$p" ]; then echo "package $PKG is protected; give this world its own package id"; exit 3; fi
done
[ -z "$PKG" ] && { echo "no Android package id in ProjectSettings"; exit 3; }
wait_ready

echo "== compile"
out=$("${U[@]}" recompile "${P[@]}" 2>&1 || true)
echo "$out" | grep -E "error CS" && { echo "compile errors"; exit 1; }
# recompile can return before the new code is loaded; building the scene then would use the old Course (old look,
# old chapter order). Wait until the compiled scripts are newer than every script source and the Editor is idle.
src=$(find Assets -name '*.cs' -exec stat -f %m {} + 2>/dev/null | sort -n | tail -1)
for i in $(seq 1 80); do
  dll=$(find Library/ScriptAssemblies -name '*.dll' -exec stat -f %m {} + 2>/dev/null | sort -n | tail -1); dll=${dll:-0}
  if [ "$dll" -ge "${src:-0}" ]; then
    st=$(cmd script eval --timeout 30 --code 'return UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating ? "busy" : "idle";' 2>/dev/null | tail -1 | tr -d '"')
    [ "$st" = "idle" ] && break
  fi
  [ $i = 1 ] && echo "== waiting for the new code to load"
  sleep 3
done

echo "== setup scene"
cmd script eval --timeout 300 --code 'return PicoWorld.EditorTools.WorldSetup.Run();' | tail -1

echo "== build $PKG"
# an APK, not a Gradle project (a Gradle export for another tool leaves this switched on, and the "apk" comes out as a folder);
# and a stale file at the output path makes Unity refuse the build ("collides")
cmd script eval --code 'UnityEditor.EditorUserBuildSettings.exportAsGoogleAndroidProject = false; UnityEditor.EditorUserBuildSettings.buildAppBundle = false; return "apk";' >/dev/null
rm -rf "$APK"
"${U[@]}" command "${P[@]}" build run --target Android --output-path "Builds/$SLUG.apk" --confirm true | grep -E "status|buildId"
while true; do
  s=$("${U[@]}" command "${P[@]}" build status 2>&1 | head -12)
  echo "$s" | grep -q "status: completed" && break
  echo "$s" | grep -q "status: failed" && { echo "$s"; exit 1; }
  sleep 10
done
echo "$s" | grep -E "result|totalErrors|buildTimeMs"
echo "$s" | grep -q "result: Succeeded" || exit 1
echo "apk: $APK"
[ "$BUILD_ONLY" = 1 ] && exit 0

A=(adb); [ -n "$SERIAL" ] && A=(adb -s "$SERIAL")
n=$(adb devices | awk 'NR>1 && $2=="device"' | wc -l | tr -d ' ')
if [ -z "$SERIAL" ] && [ "$n" != 1 ]; then echo "$n headsets connected over adb; connect one, or pass --serial"; exit 4; fi

echo "== install"
"${A[@]}" install -r "$APK" | tail -1
"${A[@]}" shell am force-stop "$PKG" || true
"${A[@]}" logcat -c
"${A[@]}" shell monkey -p "$PKG" -c android.intent.category.LAUNCHER 1 >/dev/null 2>&1
echo "launched $PKG"

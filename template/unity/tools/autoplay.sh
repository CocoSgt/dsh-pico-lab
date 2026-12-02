#!/bin/zsh
# Play the whole course in the open Unity Editor without a headset (Lesson.Autopilot): waits for the hand give up
# after a moment, time runs 3x, sound is muted, every narration line saves a screenshot to Builds/autoplay/.
# Ends with Builds/autoplay/report.json (chapters, lines, which have audio, skipped waits) and the console errors.
# Usage: tools/autoplay.sh [timeout-seconds]      (the Unity Editor must have this project open)
set -e
PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
TIMEOUT="${1:-900}"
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

wait_ready

echo "== compile"
out=$("${U[@]}" recompile "${P[@]}" 2>&1 || true)
echo "$out" | grep -E "error CS" && { echo "compile errors"; exit 1; }
# recompile can return before the new code is loaded; building the scene then would use the old Course (old Theme,
# old chapter order). Wait until the Editor is idle and reports what Course.cs now says.
want=$(python3 - <<'PY'
import re
s=open("Assets/PicoWorld/Scripts/Course/Course.cs",encoding="utf8").read()
t=re.search(r"Theme\s*=\s*Theme\.(\w+)",s); o=re.search(r"Order\s*=\s*\{([^}]*)\}",s)
print((t.group(1) if t else "Night")+"|"+",".join(re.findall(r'"(\w+)"',o.group(1)) if o else []))
PY
)
for i in $(seq 1 60); do
  got=$(cmd script eval --timeout 30 --code 'return (UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating ? "busy|" : "") + PicoWorld.Course.Theme + "|" + string.Join(",", PicoWorld.Course.Order);' 2>/dev/null | tail -1 | tr -d '"' | sed 's/^.*: //')
  [ "$got" = "$want" ] && break
  echo "$got" | grep -q -i "error" && break   # a Course without Theme (older worlds): nothing to wait for
  [ $i = 1 ] && echo "== waiting for the new code to load ($want)"
  sleep 3
done
echo "$out" | tail -1

echo "== setup scene"
cmd script eval --timeout 300 --code 'return PicoWorld.EditorTools.WorldSetup.Run();' | tail -1

echo "== play"
mkdir -p Builds/autoplay
rm -f Builds/autoplay/report.json
cursor=$("${U[@]}" command "${P[@]}" --format json console get --tail 1 2>/dev/null | python3 -c 'import json,sys
try: d=json.load(sys.stdin); r=d.get("result",d); print(r.get("cursor",-1))
except Exception: print(-1)')
cmd editor.playmode start >/dev/null || { echo "could not enter play mode"; exit 1; }
start=$(date +%s)
while [ ! -f Builds/autoplay/report.json ]; do
  sleep 5
  now=$(date +%s)
  if (( now - start > TIMEOUT )); then echo "timeout after ${TIMEOUT}s (a chapter may have thrown; see errors)"; break; fi
done
"${U[@]}" command "${P[@]}" editor.playmode stop >/dev/null || true

echo "== console errors"
"${U[@]}" command "${P[@]}" --format json console get --level error --tail 50 --since "$cursor" 2>/dev/null | python3 -c 'import json,sys
try:
  d=json.load(sys.stdin); r=d.get("result",d); es=r.get("entries",r.get("logs",[]))
except Exception: es=[]
seen=set(); own=0
for e in es:
  m=(e.get("message") or e.get("text") or str(e)).strip().split("\n")[0]
  st=e.get("stackTrace") or ""
  mine="PicoWorld" in st or "PicoWorld" in m or not st
  if m in seen: continue
  seen.add(m); own+=mine
  print(("  " if mine else "  [Unity 编辑器自己的，不是课的问题] ")+m)
  if mine and st: print("      "+"\n      ".join(l for l in st.splitlines() if "PicoWorld" in l)[:600])
print("  (%d, of which from the course: %d)" % (len(seen), own))'

echo "== report"
if [ -f Builds/autoplay/report.json ]; then
  python3 - <<'PY'
import json
r = json.load(open("Builds/autoplay/report.json"))
print(f"  finished in {r['seconds']:.0f}s game time, {len(r['chapters'])} chapters, {len(r['lines'])} lines")
for c in r["chapters"]:
    print(f"   {c['index']:>2} {c['type']:<16} {c['title']}  @{c['start']:.0f}s")
miss = [l["key"] for l in r["lines"] if not l["audio"]]
print("  lines without narration audio:", ", ".join(miss) if miss else "none")
print("  waits skipped by autopilot:", ", ".join(r["skippedWaits"]) or "none")
PY
  ls Builds/autoplay/*.png 2>/dev/null | wc -l | xargs echo "  screenshots in Builds/autoplay:"
else
  exit 2
fi

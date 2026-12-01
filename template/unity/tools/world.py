#!/usr/bin/env python3
"""
The course's line table and its checks. SCRIPT.md is the source of truth for every narrated line.

  python3 tools/world.py lines            SCRIPT.md -> audio-src/lines.json + audio-src/prompt_<ch>.txt (Seed Audio 1.5)
  python3 tools/world.py check            SCRIPT.md vs the chapter code vs the narration clips (exit 1 on problems)
  python3 tools/world.py status           one JSON summary (chapters, lines, which have audio)

SCRIPT.md line format (one per line, under a "## ch<N> 标题 · English" heading, or "## intro" for an opening prelude):
  - `c1_a` 讲 | 字幕（书面） | 口播（只在和字幕不同时写，如数字、英文要念成汉字）
Kinds: 讲 statement, 示 action hint (played only when the hand is late), 续 follow-up after the action.

In the chapter code every line appears as L.Say("key", "字幕") or as the hint pair of
L.WaitFor(..., "key", "字幕"); the subtitle text there must equal SCRIPT.md's.
"""
import json, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCRIPT = ROOT / "SCRIPT.md"
COURSE = ROOT / "Assets/PicoWorld/Scripts/Course"
NARR = ROOT / "Assets/PicoWorld/Resources/Narration"
SRC = ROOT / "audio-src"
WORLD = ROOT / "world.json"

DEFAULT_VOICE = ("同一位约40岁的男性解说员。温润清亮的中音，声带振动饱满，发声扎实，吐字清楚，音色干净通透；"
                 "不要气声，不要沙哑，不要颗粒感和气泡音。气质沉稳亲切，讲述从容，语速适中，句内连贯不拖字，每一句之间留约两秒的停顿。"
                 "像纪录片解说，不是播音腔，不是上课，也不是广告")
LINE = re.compile(r"^-\s*`([A-Za-z0-9_]+)`\s*(讲|示|续)\s*\|\s*([^|]+?)\s*(?:\|\s*(.+?)\s*)?$")
HEAD = re.compile(r"^##\s*(?:ch(\d+)|(intro))\b\s*(.*)$", re.I)
SAY = re.compile(r'(?:Say|SayAsync)\(\s*"([A-Za-z0-9_]+)"\s*,\s*"((?:[^"\\]|\\.)*)"')
WAIT = re.compile(r'WaitFor\([^;]*?,\s*"([A-Za-z0-9_]+)"\s*,\s*"((?:[^"\\]|\\.)*)"', re.S)
AUDIO_EXT = (".wav", ".mp3", ".ogg", ".aif", ".aiff")


def world():
    return json.loads(WORLD.read_text()) if WORLD.exists() else {}


def parse_script():
    chapters, cur = [], None
    for n, raw in enumerate(SCRIPT.read_text(encoding="utf-8").splitlines(), 1):
        h = HEAD.match(raw.strip())
        if h:
            cur = {"chapter": int(h.group(1)) if h.group(1) else "intro", "title": h.group(3).strip(), "lines": []}
            chapters.append(cur)
            continue
        m = LINE.match(raw.strip())
        if m:
            if cur is None:
                raise SystemExit(f"SCRIPT.md:{n}: line before any '## ch<N>' heading")
            key, kind, sub, spoken = m.groups()
            cur["lines"].append({"key": key, "kind": kind, "subtitle": sub.strip(), "spoken": (spoken or sub).strip(), "at": n})
    return chapters


def code_lines():
    found = {}
    for f in sorted(COURSE.glob("*.cs")):
        text = f.read_text(encoding="utf-8")
        for rx in (SAY, WAIT):
            for m in rx.finditer(text):
                found.setdefault(m.group(1), []).append((f.name, m.group(2).replace('\\"', '"')))
    return found


def clip(key):
    for ext in AUDIO_EXT:
        p = NARR / f"{key}{ext}"
        if p.exists():
            return p
    return None


def seconds(text):
    # a calm documentary read is about 4 characters a second, plus a 2 s pause after each line
    return len(re.sub(r"[\s，。、：；！？“”‘’（）《》—…·]", "", text)) / 4.0


def prompt_for(ch, first):
    w = world()
    voice = w.get("voice", DEFAULT_VOICE)
    style = w.get("narrationStyle", "中文科普纪录片的画外旁白，只有一位旁白。录音棚近场录音，音质干净、清晰、温暖；全程不要背景音乐，不要音效。")
    total = sum(seconds(l["spoken"]) + 2 for l in ch["lines"])
    ref = "使用参考音频1的声音：" if not first else ""
    out = [f"约{round(total)}秒，{style}", ""]
    for i, l in enumerate(ch["lines"]):
        who = f"旁白（{ref}{voice}）" if i == 0 else "旁白"
        out += [f"{who}：\"{l['spoken']}\"", ""]
    return "\n".join(out).rstrip() + "\n"


def cmd_lines():
    chapters = parse_script()
    SRC.mkdir(exist_ok=True)
    lines = {str(c["chapter"]): [[l["key"], l["spoken"]] for l in c["lines"]] for c in chapters}
    (SRC / "lines.json").write_text(json.dumps(lines, ensure_ascii=False, indent=1))
    has_ref = (SRC / "voice_ref.wav").exists()
    prompts = {}
    for c in chapters:
        if not c["lines"]:
            continue
        p = prompt_for(c, first=not has_ref)
        prompts[str(c["chapter"])] = p
        (SRC / f"prompt_{c['chapter']}.txt").write_text(p)
    (SRC / "prompts.json").write_text(json.dumps(prompts, ensure_ascii=False, indent=1))
    print(json.dumps({"lines": str(SRC / "lines.json"), "prompts": [str(SRC / f"prompt_{k}.txt") for k in prompts],
                      "voiceRef": str(SRC / "voice_ref.wav") if has_ref else None,
                      "note": None if has_ref else "还没有参考音色：先生成第一章，满意后把它的一句截成 audio-src/voice_ref.wav，再重跑 lines，后面各章就会用同一个声音"},
                     ensure_ascii=False, indent=1))


def cmd_check():
    problems, warnings = [], []
    chapters = parse_script()
    script = {l["key"]: l for c in chapters for l in c["lines"]}
    seen = set()
    for c in chapters:
        for l in c["lines"]:
            if l["key"] in seen:
                problems.append(f"SCRIPT.md:{l['at']} key {l['key']} appears twice")
            seen.add(l["key"])
            if l["subtitle"][-1:] not in "。！？”":
                warnings.append(f"{l['key']}: 字幕没有句末标点（字幕按句拆分要靠它）")
    code = code_lines()
    for key, uses in code.items():
        if key not in script:
            problems.append(f"{uses[0][0]}: line {key} is in the code but not in SCRIPT.md")
            continue
        for f, text in uses:
            if text != script[key]["subtitle"]:
                problems.append(f"{f}: {key} subtitle differs from SCRIPT.md\n    code:   {text}\n    script: {script[key]['subtitle']}")
    for key in script:
        if key not in code:
            warnings.append(f"{key}: in SCRIPT.md but no chapter says it")
    missing = [k for k in script if clip(k) is None]
    order = None
    cs = COURSE / "Course.cs"
    if cs.exists():
        m = re.search(r"Order\s*=\s*\{([^}]*)\}", cs.read_text())
        if m:
            order = re.findall(r'"([A-Za-z0-9_]+)"', m.group(1))
            for t in order:
                if not (COURSE / f"{t}.cs").exists() and not any(re.search(rf"class\s+{t}\b", f.read_text()) for f in COURSE.glob("*.cs")):
                    problems.append(f"Course.Order names {t}, but no class {t} in Scripts/Course")
    print(json.dumps({"ok": not problems, "problems": problems, "warnings": warnings, "order": order,
                      "lines": len(script), "missingNarration": missing}, ensure_ascii=False, indent=1))
    return 0 if not problems else 1


def cmd_status():
    chapters = parse_script()
    print(json.dumps({"chapters": [{"chapter": c["chapter"], "title": c["title"],
                                    "lines": [{"key": l["key"], "kind": l["kind"], "subtitle": l["subtitle"],
                                               "audio": bool(clip(l["key"]))} for l in c["lines"]]} for c in chapters]},
                     ensure_ascii=False, indent=1))


if __name__ == "__main__":
    cmd = sys.argv[1] if len(sys.argv) > 1 else "check"
    if cmd == "lines":
        cmd_lines()
    elif cmd == "check":
        sys.exit(cmd_check())
    elif cmd == "status":
        cmd_status()
    else:
        sys.exit(__doc__)

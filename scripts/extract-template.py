#!/usr/bin/env python3
"""
Build template/ and examples/ from the source Unity project (read-only; nothing in it is changed).

  python3 scripts/extract-template.py /path/to/llm-world --force

template/unity   = a PICO XR Unity project skeleton + the lesson framework (Assets/PicoWorld) + tools/
examples/llm-lesson = the course 《走进大模型》: chapters, script, lines, narration (mp3), voice reference

Renames on the way: namespace/folder/shader prefix LLMWorld -> PicoWorld, materials LLM* -> World*.
Generated assets (materials, font atlas, scene, cubemap, volume profile) are not copied: WorldSetup makes them.

This was the one-time bootstrap. template/ has been edited by hand since (Course hook, autopilot report, tools,
AUTHORING.md, starter course), so re-running would throw those edits away: it refuses unless --force.
"""
import json, re, shutil, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = Path(next((a for a in sys.argv[1:] if not a.startswith("--")), None) or sys.exit("usage: extract-template.py /path/to/source-unity-project [--force]"))
T = ROOT / "template/unity"
EX = ROOT / "examples/llm-lesson"

MAT = {"LLMGlow": "WorldGlow", "LLMGlass": "WorldGlass", "LLMLine": "WorldLine", "LLMSpark": "WorldSpark",
       "LLMPlateTop": "WorldPlateTop", "LLMPlate": "WorldPlate", "LLMSky": "WorldSky", "LLMHaze": "WorldHaze"}


def rename(text: str) -> str:
    for a in sorted(MAT, key=len, reverse=True):
        text = text.replace(a, MAT[a])
    text = text.replace("Assets/LLMWorld/LLMWorld.unity", "Assets/PicoWorld/PicoWorld.unity")
    text = text.replace("llmworld-font-chars", "picoworld-font-chars")
    text = text.replace('MenuItem("LLM World/', 'MenuItem("PICO World/')
    text = text.replace('Replace("LLM World"', 'Replace("PICO World"')
    text = text.replace("LLM World scene", "PICO World scene")
    return text.replace("LLMWorld", "PicoWorld")


def copy(src: Path, dst: Path, transform=None):
    dst.parent.mkdir(parents=True, exist_ok=True)
    if transform:
        dst.write_text(transform(src.read_text(encoding="utf-8")), encoding="utf-8")
    else:
        shutil.copy2(src, dst)
    meta = src.with_name(src.name + ".meta")
    if meta.exists():
        shutil.copy2(meta, dst.with_name(dst.name + ".meta"))


def copytree(src: Path, dst: Path, skip=()):
    for p in src.rglob("*"):
        if p.is_dir() or any(s in p.parts for s in skip):
            continue
        q = dst / p.relative_to(src)
        q.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(p, q)


def main():
    if T.exists() and "--force" not in sys.argv:
        sys.exit("template/ exists and carries hand edits; pass --force to rebuild it from the source project anyway")
    for d in (T, EX):
        if d.exists():
            shutil.rmtree(d)

    # ---- Unity project skeleton (PICO XR template parts the framework relies on)
    A = SRC / "Assets"
    for name in ["Resources", "Scenes", "Settings", "TextMesh Pro", "XR", "XRI"]:
        copytree(A / name, T / "Assets" / name)
        shutil.copy2(A / f"{name}.meta", T / "Assets" / f"{name}.meta")
    for f in ["InputSystem_Actions.inputactions"]:
        copy(A / f, T / "Assets" / f)
    for f in (T / "Assets/Settings").glob("SpatialAdapterRuntimeSettings.asset*"):
        f.unlink()   # SpatialAdapter is not part of the template's packages
    copytree(SRC / "ProjectSettings", T / "ProjectSettings", skip=("Packages",))

    # trimmed package list: PICO XR SDK + what the framework and the CLI driving need
    manifest = json.loads((SRC / "Packages/manifest.json").read_text())
    drop = {"com.bytedance.ide.trae", "com.bytedance.pico.mcp-extensions", "com.bytedance.pico.spatialadapter",
            "com.plattar.unitygltf", "com.unity.formats.usd", "com.unity.ai.assistant", "com.unity.collab-proxy",
            "com.unity.multiplayer.center", "com.unity.visualscripting", "com.unity.ide.rider", "com.unity.ai.navigation"}
    manifest["dependencies"] = {k: v for k, v in manifest["dependencies"].items() if k not in drop}
    (T / "Packages").mkdir(parents=True, exist_ok=True)
    (T / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")

    ps = T / "ProjectSettings/ProjectSettings.asset"
    s = ps.read_text()
    s = re.sub(r"productName: .*", "productName: __PRODUCT_NAME__", s, count=1)
    s = re.sub(r"companyName: .*", "companyName: __COMPANY__", s, count=1)
    s = s.replace("Android: com.cyberzen.llmworld", "Android: __PACKAGE_ID__")
    ps.write_text(s)
    eb = T / "ProjectSettings/EditorBuildSettings.asset"
    eb.write_text(eb.read_text().replace("Assets/LLMWorld/LLMWorld.unity", "Assets/PicoWorld/PicoWorld.unity"))

    # ---- the framework
    W = SRC / "Assets/LLMWorld"
    P = T / "Assets/PicoWorld"
    for d in ["Editor", "Fonts", "Shaders", "Scripts", "Resources", "Scripts/Core", "Scripts/Course", "Resources/SFX", "Resources/Narration", "Resources/Audio"]:
        meta = W / f"{d}.meta"
        (P / d).mkdir(parents=True, exist_ok=True)
        if meta.exists():
            shutil.copy2(meta, P / f"{d}.meta")
    shutil.copy2(SRC / "Assets/LLMWorld.meta", T / "Assets/PicoWorld.meta")
    for f in (W / "Scripts/Core").glob("*.cs"):
        copy(f, P / "Scripts/Core" / f.name, rename)
    copy(W / "Scripts/WorldKit.cs", P / "Scripts/Core/WorldKit.cs", rename)
    # Wobble + Burst are shared effects; the rest of Act1Tokenize.cs is an old prototype
    act = rename((W / "Scripts/Act1Tokenize.cs").read_text())
    head = act[: act.index("namespace PicoWorld")]
    effects = head + "namespace PicoWorld\n{\n" + act[act.index("    /// <summary>Springy wobble"):]
    (P / "Scripts/Core/Effects.cs").write_text(effects)
    copy(W / "Editor/WorldSetup.cs", P / "Editor/WorldSetup.cs", rename)
    for f in (W / "Shaders").glob("*.shader"):
        copy(f, P / "Shaders" / f.name, rename)
    copy(W / "Fonts/NotoSansSC-Medium.ttf", P / "Fonts/NotoSansSC-Medium.ttf")
    for f in (W / "Resources/Audio").glob("*.wav"):   # the ambience bed (Lesson plays Resources/Audio/ambient)
        copy(f, P / "Resources/Audio" / f.name)
    for f in (W / "Resources/SFX").glob("*.wav"):
        copy(f, P / "Resources/SFX" / f.name)

    # tools
    for f in ["deploy.sh", "make_sfx.py", "make_ambient.py", "split_narration.py", "audio_report.py"]:
        copy(SRC / "tools" / f, T / "tools" / f, lambda t: t.replace("Assets/LLMWorld", "Assets/PicoWorld"))

    # ---- example course: 走进大模型
    for f in sorted((W / "Scripts/Chapters").glob("*.cs")):
        copy(f, EX / "Course" / f.name, rename)
    for f in ["LESSON.md", "SCRIPT.md", "ART.md"]:
        shutil.copy2(SRC / f, EX / f)
    (EX / "audio-src").mkdir(parents=True, exist_ok=True)
    shutil.copy2(SRC / "audio-src/lines.json", EX / "audio-src/lines.json")
    shutil.copy2(SRC / "audio-src/voice_ref.wav", EX / "audio-src/voice_ref.wav")
    nar = EX / "Narration"
    nar.mkdir(parents=True, exist_ok=True)
    for f in sorted((W / "Resources/Narration").glob("*.wav")):
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", str(f), "-c:a", "libmp3lame", "-b:a", "160k",
                        str(nar / (f.stem + ".mp3"))], check=True)
    print("template:", T)
    print("example:", EX, len(list(nar.glob("*.mp3"))), "narration clips")


if __name__ == "__main__":
    main()

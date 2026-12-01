#!/usr/bin/env python3
"""
Cut one generated narration take (all lines of a chapter, with pauses between them) into one
clip per line, named by the line keys, and check every clip against the script with whisper.

  python3 tools/split_narration.py audio-src/ch1.wav 1
  python3 tools/split_narration.py audio-src/ch5.wav 5 --cuts 10.39-11.52,15.73-17.64,...   (pauses picked by hand)

Reads audio-src/lines.json ({chapter: [[key, spoken text], ...]}, made by tools/world.py lines), writes
Assets/PicoWorld/Resources/Narration/<key>.wav at -16 LUFS, prints a similarity score per line (whisper.cpp, optional).
Cut points = the N-1 longest silences, so pauses inside a sentence don't split it.
"""
import difflib, json, re, subprocess, sys, tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets/PicoWorld/Resources/Narration"
import os
# whisper.cpp model for the check (optional): $WHISPER_MODEL, or the copy Vidi keeps
MODEL = next((m for m in [os.environ.get("WHISPER_MODEL", ""), str(Path.home() / ".dsh/live/models/ggml-large-v3-turbo-q5_0.bin"),
                          "/opt/homebrew/share/whisper-cpp/ggml-large-v3-turbo-q5_0.bin"] if m and Path(m).exists()), None)


def silences(wav):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-i", wav, "-af", "silencedetect=noise=-40dB:d=0.45", "-f", "null", "-"],
                       capture_output=True, text=True).stderr
    starts = [float(x) for x in re.findall(r"silence_start: ([\d.]+)", r)]
    ends = [float(x) for x in re.findall(r"silence_end: ([\d.]+)", r)]
    dur = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", wav],
                               capture_output=True, text=True).stdout)
    return list(zip(starts, ends)), dur


def norm(s):
    return re.sub(r"[^\w]", "", s)


def transcribe(wav):
    if MODEL is None or subprocess.run(["which", "whisper-cli"], capture_output=True).returncode:
        return None
    with tempfile.TemporaryDirectory() as d:
        w16 = f"{d}/a.wav"
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", wav, "-ar", "16000", "-ac", "1", w16], check=True)
        r = subprocess.run(["whisper-cli", "-m", MODEL, "-l", "zh", "-f", w16, "-np", "-nt"], capture_output=True, text=True)
        return r.stdout.strip()


def main():
    wav, ch = sys.argv[1], sys.argv[2]
    lines = json.load(open(ROOT / "audio-src/lines.json"))[ch]
    gaps, dur = silences(wav)
    # ignore leading/trailing silence
    inner = [g for g in gaps if g[0] > 0.2 and g[1] < dur - 0.2]
    n = len(lines)
    if len(inner) < n - 1:
        sys.exit(f"only {len(inner)} pauses for {n} lines; split by hand")
    if "--cuts" in sys.argv:
        spec = sys.argv[sys.argv.index("--cuts") + 1]
        cuts = [tuple(float(v) for v in c.split("-")) for c in spec.split(",")]
        if len(cuts) != n - 1:
            sys.exit(f"need {n - 1} cuts, got {len(cuts)}")
    else:
        cuts = sorted(sorted(inner, key=lambda g: g[1] - g[0], reverse=True)[: n - 1])
    bounds, start = [], 0.0
    for s, e in cuts:
        bounds.append((max(0, start), s + 0.12))
        start = e - 0.08
    bounds.append((start, dur))
    OUT.mkdir(parents=True, exist_ok=True)
    worst = 1.0
    for (key, text), (a, b) in zip(lines, bounds):
        out = OUT / f"{key}.wav"
        subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", wav, "-ss", f"{a:.3f}", "-to", f"{b:.3f}", "-ac", "1",
                        "-af", "afade=t=in:d=0.04,areverse,afade=t=in:d=0.12,areverse", str(out)], check=True)
        heard = transcribe(str(out))
        if heard is None:
            print(f"-- {key} {a:6.2f}-{b:6.2f}  (no whisper: not checked)")
            continue
        score = difflib.SequenceMatcher(None, norm(text), norm(heard)).ratio()
        worst = min(worst, score)
        flag = "OK " if score > 0.8 else "?? "
        print(f"{flag}{key} {a:6.2f}-{b:6.2f}  {score:.2f}  {heard}")
    print(f"worst {worst:.2f}")
    # every clip at the house loudness (-16 LUFS, true peak <= -1 dBTP)
    subprocess.run([sys.executable, str(Path(__file__).with_name("normalize_narration.py"))] + [str(OUT / f"{k}.wav") for k, _ in lines], check=True)


if __name__ == "__main__":
    main()

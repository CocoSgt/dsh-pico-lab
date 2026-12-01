#!/usr/bin/env python3
"""
Bring narration clips to the house loudness: -16 LUFS integrated, true peak at most -1 dBTP.
Every line of the course sits at the same level, so no line is louder than the one before it.

  python3 tools/normalize_narration.py                      (all clips in Assets/PicoWorld/Resources/Narration)
  python3 tools/normalize_narration.py a.wav b.wav --target -16
"""
import re, subprocess, sys, tempfile, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
NARR = ROOT / "Assets/PicoWorld/Resources/Narration"


def measure(path):
    err = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", "ebur128=peak=true", "-f", "null", "-"],
                         capture_output=True, text=True).stderr
    tail = err[err.rfind("Summary:"):]
    i = float(re.search(r"I:\s+(-?[\d.]+) LUFS", tail).group(1))
    p = float(re.search(r"Peak:\s+(-?[\d.]+) dBFS", tail).group(1))
    return i, p


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    target = -16.0
    if "--target" in sys.argv:
        target = float(sys.argv[sys.argv.index("--target") + 1])
        args = [a for a in args if a != sys.argv[sys.argv.index("--target") + 1]]
    files = [Path(a) for a in args] or sorted(NARR.glob("*.wav"))
    for f in files:
        first, _ = measure(f)
        for _ in range(3):   # the limiter takes a little loudness back: go round until it lands
            before, peak = measure(f)
            gain = target - before
            if abs(gain) < 0.3 and peak <= -1.0:
                break
            af = f"volume={gain:.2f}dB"
            if peak + gain > -1.0:
                af += ",alimiter=limit=0.85:level=false:attack=3:release=60"   # 0.85 = -1.4 dBFS, room for inter-sample peaks
            with tempfile.TemporaryDirectory() as d:
                tmp = Path(d) / f.name
                subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", str(f), "-af", af, "-ar", "44100", "-ac", "1",
                                "-c:a", "pcm_s16le", str(tmp)], check=True)
                shutil.move(str(tmp), str(f))
        after, peak = measure(f)
        print(f"{'ok ' if abs(after - first) < 0.05 else 'set'}  {f.name}  {first:.1f} -> {after:.1f} LUFS  peak {peak:.1f}")

if __name__ == "__main__":
    main()

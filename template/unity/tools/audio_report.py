#!/usr/bin/env python3
"""
Objective checks for the lesson's audio (nobody on the build side can listen, so we measure).

  python tools/audio_report.py file.wav [more.wav ...] [--loop]

Per file: peak, integrated loudness (LUFS, via ffmpeg ebur128), share of energy per band,
the longest-lived tonal peak (a drone shows up as one frequency that stays a peak for the
whole file), how even the level is, the attack time of short sounds, and with --loop the jump across the loop seam.
"""
import re
import subprocess
import sys
import wave

import numpy as np

BANDS = [(0, 120), (120, 300), (300, 1000), (1000, 2000), (2000, 4000), (4000, 8000), (8000, 22050)]


def load(path):
    with wave.open(path, "rb") as w:
        sr, ch, n = w.getframerate(), w.getnchannels(), w.getnframes()
        x = np.frombuffer(w.readframes(n), "<i2").astype(np.float64) / 32768
    return sr, x.reshape(-1, ch)


def lufs(path):
    out = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", path, "-af", "ebur128=peak=true", "-f", "null", "-"],
                         capture_output=True, text=True).stderr
    tail = out[out.rfind("Summary:"):]
    i = re.search(r"I:\s+(-?[\d.]+) LUFS", tail)
    tp = re.search(r"Peak:\s+(-?[\d.]+) dBFS", tail)
    return (float(i.group(1)) if i else float("nan")), (float(tp.group(1)) if tp else float("nan"))


def band_share(sr, m):
    spec = np.abs(np.fft.rfft(m)) ** 2
    f = np.fft.rfftfreq(len(m), 1 / sr)
    tot = spec.sum() + 1e-30
    return [spec[(f >= lo) & (f < hi)].sum() / tot for lo, hi in BANDS]


def tonal_runs(sr, m, win=8192, hop=4096):
    """Longest time any one frequency stays a narrow peak (>= 12 dB over its 1/3-octave surroundings)."""
    if len(m) < win:
        return 0.0, 0.0
    w = np.hanning(win)
    frames = 1 + (len(m) - win) // hop
    f = np.fft.rfftfreq(win, 1 / sr)
    run = np.zeros(len(f), int)
    best, best_f = 0, 0.0
    for k in range(frames):
        s = 20 * np.log10(np.abs(np.fft.rfft(m[k * hop:k * hop + win] * w)) + 1e-12)
        top = s.max()
        peak = np.zeros(len(f), bool)
        cand = np.where((s[1:-1] > s[:-2]) & (s[1:-1] >= s[2:]) & (s[1:-1] > top - 30))[0] + 1
        for i in cand:
            if f[i] < 40:
                continue
            lo, hi = int(i / 1.26), min(len(f) - 1, int(i * 1.26) + 1)
            if s[i] - np.median(s[lo:hi]) >= 12:
                peak[max(0, i - 1):i + 2] = True
        run = np.where(peak, run + 1, 0)
        j = run.argmax()
        if run[j] > best:
            best, best_f = run[j], f[j]
    return best * hop / sr, best_f


def attack_ms(sr, m):
    """For short sounds: time the 2 ms envelope takes to climb from 10% to 90% of its peak."""
    n = max(1, int(sr * 0.002))
    env = np.sqrt(np.convolve(m ** 2, np.ones(n) / n, "same"))
    pk = env.argmax()
    lo = np.where(env[:pk + 1] < 0.1 * env[pk])[0]
    hi = np.where(env[:pk + 1] >= 0.9 * env[pk])[0]
    return (hi[0] - (lo[-1] if len(lo) else 0)) / sr * 1000


def steadiness(sr, m, sec=2.0):
    """Spread of the level over 2 s windows (dB): how even the density is."""
    n = int(sr * sec)
    k = len(m) // n
    if k < 3:
        return None
    r = 10 * np.log10((m[:k * n].reshape(k, n) ** 2).mean(1) + 1e-20)
    return r.max() - r.min(), r.std()


def seam(sr, x):
    d = np.abs(np.diff(x, axis=0)).max(1)
    jump = np.abs(x[0] - x[-1]).max()
    n = int(sr * 0.05)
    a = 20 * np.log10(np.sqrt((x[-n:] ** 2).mean()) + 1e-12)
    b = 20 * np.log10(np.sqrt((x[:n] ** 2).mean()) + 1e-12)
    return jump, np.percentile(d, 99.9), d.max(), b - a


def report(path, loop=False):
    sr, x = load(path)
    m = x.mean(1)
    i, tp = lufs(path)
    peak = 20 * np.log10(np.abs(x).max() + 1e-12)
    rms = 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-12)
    sh = band_share(sr, m)
    run, rf = tonal_runs(sr, m)
    print(f"\n{path}\n  {len(x) / sr:.2f}s {x.shape[1]}ch  peak {peak:.1f} dBFS (true {tp:.1f})  rms {rms:.1f} dB  crest {peak - rms:.1f} dB  loudness {i:.1f} LUFS")
    print("  energy  " + "  ".join(f"{lo}-{hi}Hz {s * 100:.2f}%" for (lo, hi), s in zip(BANDS, sh)))
    print(f"  above 1 kHz {sum(sh[3:]) * 100:.3f}%   above 2 kHz {sum(sh[4:]) * 100:.4f}%  ({10 * np.log10(sum(sh[4:]) + 1e-30):.1f} dB rel. total)")
    print(f"  longest tonal peak {run:.1f}s at {rf:.0f} Hz" + (f"   attack {attack_ms(sr, m):.0f} ms" if len(m) < 5 * sr else ""))
    st = steadiness(sr, m)
    if st:
        print(f"  level over 2 s windows: range {st[0]:.1f} dB, sd {st[1]:.1f} dB")
    if loop:
        j, p999, dmax, lvl = seam(sr, x)
        print(f"  loop seam: jump {j:.5f} (typical step p99.9 {p999:.5f}, max {dmax:.5f})  level across seam {lvl:+.2f} dB")
    return dict(lufs=i, peak=peak, bands=sh, run=run)


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    for p in args:
        report(p, "--loop" in sys.argv)

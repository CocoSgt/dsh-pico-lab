#!/usr/bin/env python3
"""
Background ambience for the lesson, version 3: "slow breath".

Two earlier beds were rejected: a synth drone (one low pitch held for the whole file: "my head
is buzzing") and sparse high glass pings (660-2000 Hz, struck: "too sharp"). So this one has
  - no pitch that stays: three soft voices take turns moving to a new note (one move every 2 s, each note lasts 6-8 s), so the
    harmony keeps moving and nothing is held for the length of the file;
  - nothing low: the lowest note is A3 (220 Hz) and everything under ~110 Hz is filtered out;
  - nothing bright or struck: every note fades in over 2 s, each is half breath (narrow-band
    noise) and half sine, and the whole mix is low-passed near 1 kHz, which also leaves the
    1-4 kHz band where speech is understood entirely to the narrator;
  - a quiet bed of soft "air" under the notes so the density never drops to silence.
Everything is built circularly (events wrap, filters and reverb are FFT-domain), so the file
loops without a seam.

  python tools/make_ambient.py              -> Assets/PicoWorld/Resources/Audio/ambient.wav (stereo, 120 s)
                                               + audio-src/ambient/ambient_v3*.mp3 previews
  python tools/make_ambient.py --air-only   -> audio-src/ambient/ambient_v3_air_only.{wav,mp3}  (fallback: no notes at all)
"""
import itertools
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

SR, DUR = 44100, 120.0
N = int(SR * DUR)
ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "Assets/PicoWorld/Resources/Audio/ambient.wav"
SRC = ROOT / "audio-src/ambient"
TARGET_LUFS = -28.0  # Lesson.cs plays it at volume 0.3 -> about -38.5 LUFS, ~18 dB under the narration (-20 LUFS)
rng = np.random.default_rng(23)

# D major pentatonic, A3..D5 (220-587 Hz).
PITCHES = [220.0, 246.94, 293.66, 329.63, 369.99, 440.0, 493.88, 587.33]
STEP = 2.0   # every 2 s one of the three voices moves to a new note (low, high, middle, low, ...), so each note lasts 6 s
FADE = 2.0   # ... plus a 2 s equal-power crossfade into the next one; fades of different voices never overlap
MOVES = int(DUR / STEP)


def shape(n, fn):
    """Zero-phase filter of a length-n signal's spectrum: fn(freqs) -> gain. Periodic, so loop-safe."""
    return fn(np.maximum(np.fft.rfftfreq(n, 1 / SR), 1e-6))


def note(f, length):
    """One soft note, stereo, unit-ish level: detuned sines + narrow-band 'breath' around the same pitch."""
    n = int(SR * length)
    t = np.arange(n) / SR
    out = np.zeros((n, 2))
    # tone: three sines a fraction of a hertz apart, spread across the stereo field, a trace of 2nd/3rd harmonic
    for hz, pan in [(-0.25, 0.2), (0.0, 0.5), (0.4, 0.8)]:  # beats of 1.5-4 s: a slow shimmer, never a flutter
        ff = f + hz
        s = np.sin(2 * np.pi * ff * t + rng.uniform(0, 6.28))
        s += 0.10 * np.sin(2 * np.pi * 2 * ff * t + rng.uniform(0, 6.28))
        s += 0.03 * np.sin(2 * np.pi * 3 * ff * t + rng.uniform(0, 6.28))
        out[:, 0] += s * np.cos(pan * np.pi / 2) / 3
        out[:, 1] += s * np.sin(pan * np.pi / 2) / 3
    # breath: noise squeezed into a few Hz around the pitch; its level wanders by itself, like a bowed glass
    for ch in range(2):
        spec = np.fft.rfft(rng.standard_normal(n))
        g = shape(n, lambda fr: np.exp(-0.5 * ((fr - f) / 3.0) ** 2) + 0.08 * np.exp(-0.5 * ((fr - 2 * f) / 5.0) ** 2))
        b = np.fft.irfft(spec * g, n)
        out[:, ch] += 0.55 * b / (b.std() + 1e-12) * 0.4
    k = int(SR * FADE)
    env = np.ones(n)
    env[:k] = np.sin(np.linspace(0, np.pi / 2, k))
    env[-k:] = np.cos(np.linspace(0, np.pi / 2, k))
    return out * env[:, None]


def apart(a, b):
    """At least a minor third apart. Seconds beat against each other at 20-50 Hz, which is exactly the
    'buzz' to avoid; a unison would make one pitch linger."""
    return max(a, b) / min(a, b) >= 1.18


def score():
    """The harmony: three notes sound at any time, always pairwise 'apart'. One voice moves per step,
    by a leap, to a note that is 'apart' from the two held ones and from the note it leaves (they
    crossfade). Returns the list of chords, one per step, closing back on the first so the loop is
    seamless. Found by dynamic programming over the 198 allowed chords, then the most evenly spread
    of a few hundred random walks is kept."""
    chords = [c for c in itertools.permutations(PITCHES, 3) if all(apart(a, b) for a, b in itertools.combinations(c, 2))]
    nxt = {}
    for c in chords:
        for v in range(3):
            nxt[c, v] = [c[:v] + (q,) + c[v + 1:] for q in PITCHES if apart(q, c[v]) and all(apart(q, c[u]) for u in range(3) if u != v)]
    order = [0, 2, 1]
    best = None
    for start in chords:
        can = [set() for _ in range(MOVES + 1)]  # can[k]: chords at step k from which the walk can still close
        can[MOVES] = {start}
        for k in range(MOVES - 1, -1, -1):
            can[k] = {c for c in chords if any(d in can[k + 1] for d in nxt[c, order[k % 3]])}
        if start not in can[0]:
            continue
        for _ in range(8):
            walk = [start]
            for k in range(MOVES):
                opts = [d for d in nxt[walk[-1], order[k % 3]] if d in can[k + 1]]
                walk.append(opts[rng.integers(len(opts))])
            use = [sum(c.count(q) for c in walk[:-1]) for q in PITCHES]
            merit = min(use) - 0.5 * use[-1] - 0.2 * max(use)  # use every pitch, lean away from the top one
            if best is None or merit > best[0]:
                best = (merit, walk)
    walk = best[1]
    return [(k * STEP, order[k % 3], walk[k + 1][order[k % 3]]) for k in range(MOVES)]


def pad():
    x = np.zeros((N, 2))
    for t0, v, f in score():
        g = note(f, 3 * STEP + FADE) * (300 / f) ** 0.25  # the top notes stay a little softer
        idx = (int(t0 * SR) + np.arange(len(g))) % N  # wrap -> seamless
        np.add.at(x[:, 0], idx, g[:, 0])
        np.add.at(x[:, 1], idx, g[:, 1])
    return x


def air():
    """Soft pitchless bed, 200-700 Hz, breathing slowly; periodic by construction."""
    t = np.arange(N) / SR
    g = shape(N, lambda f: f ** -0.5 / (1 + (160 / f) ** 4) / np.sqrt(1 + (f / 650) ** 6))
    common = np.fft.irfft(np.fft.rfft(rng.standard_normal(N)) * g, N)
    x = np.zeros((N, 2))
    for ch in range(2):
        own = np.fft.irfft(np.fft.rfft(rng.standard_normal(N)) * g, N)
        swell = 1 + 0.22 * np.sin(2 * np.pi * 7 * t / DUR + rng.uniform(0, 6.28)) + 0.13 * np.sin(2 * np.pi * 11 * t / DUR + rng.uniform(0, 6.28))
        x[:, ch] = (0.6 * common + 0.8 * own) * swell
    return x / x.std()


def reverb(x, rt=2.8, mix=0.45):
    """Distance: circular convolution with a decaying, dark noise tail (FFT-domain, so the tail wraps)."""
    n = int(SR * rt * 1.5)
    t = np.arange(n) / SR
    out = np.empty_like(x)
    for ch in range(2):
        ir = rng.standard_normal(n) * np.exp(-t * 6.9 / rt)
        ir[: int(SR * 0.02)] *= np.linspace(0, 1, int(SR * 0.02))
        full = np.zeros(N)
        full[:n] = ir
        H = np.fft.rfft(full)
        H /= np.sqrt(np.mean(np.abs(H) ** 2))
        wet = np.fft.irfft(np.fft.rfft(x[:, ch]) * H, N)
        out[:, ch] = (1 - mix) * x[:, ch] + mix * wet
    return out


def tidy(x):
    """Final tone shaping: nothing under ~110 Hz (hum), steep roll-off above ~1 kHz (harshness, speech band)."""
    g = shape(N, lambda f: 1 / np.sqrt(1 + (110 / f) ** 8) / np.sqrt(1 + (f / 1000) ** 10))
    return np.stack([np.fft.irfft(np.fft.rfft(x[:, c]) * g, N) for c in range(2)], 1)


def pad_and_air(a):
    p = pad()
    return p / p.std() + 0.5 * a  # the air sits 6 dB under the notes


def lufs(path):
    import re
    err = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", "ebur128", "-f", "null", "-"], capture_output=True, text=True).stderr
    return float(re.search(r"I:\s+(-?[\d.]+) LUFS", err[err.rfind("Summary:"):]).group(1))


def write(path, x):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        # triangular dither: the bed is quiet, keep 16-bit rounding from adding grit
        d = (rng.random(x.shape) - rng.random(x.shape)) / 32767
        w.writeframes(np.round(np.clip(x + d, -1, 1) * 32767).astype("<i2").tobytes())


def mp3(src, dst, loops=0, gain_db=0.0):
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-stream_loop", str(loops), "-i", str(src), "-af", f"volume={gain_db}dB", "-c:a", "libmp3lame", "-b:a", "192k", str(dst)], check=True)


def main():
    air_only = "--air-only" in sys.argv
    a = air()
    x = a if air_only else pad_and_air(a)
    x = tidy(reverb(x))
    x /= np.abs(x).max() * 2
    out = SRC / "ambient_v3_air_only.wav" if air_only else OUT
    write(out, x)
    x *= 10 ** ((TARGET_LUFS - lufs(out)) / 20)  # second pass: land on the target loudness
    write(out, x)
    print(out, f"{DUR:.0f}s  {lufs(out):.1f} LUFS  peak {20 * np.log10(np.abs(x).max()):.1f} dBFS")
    SRC.mkdir(parents=True, exist_ok=True)
    if air_only:
        mp3(out, SRC / "ambient_v3_air_only.mp3", gain_db=10)
        return
    # previews: +10 dB so it is easy to judge on laptop speakers; one plays the loop twice to expose the seam
    mp3(out, SRC / "ambient_v3_preview.mp3", gain_db=10)
    mp3(out, SRC / "ambient_v3_two_loops_seam_at_2min.mp3", loops=1, gain_db=10)
    narr = ROOT / "audio-src/ch5.wav"
    if narr.exists():  # the bed at the in-game level (volume 0.3) under real narration
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(narr), "-i", str(out), "-filter_complex",
                        "[1:a]volume=0.3[b];[0:a]aformat=channel_layouts=stereo[v];[v][b]amix=inputs=2:duration=first:normalize=0",
                        "-c:a", "libmp3lame", "-b:a", "192k", str(SRC / "ambient_v3_under_narration_ch5.mp3")], check=True)


if __name__ == "__main__":
    main()

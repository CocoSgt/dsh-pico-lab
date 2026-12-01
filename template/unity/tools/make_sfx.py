#!/usr/bin/env python3
"""
Synthesize the lesson's short sound effects into Assets/PicoWorld/Resources/SFX/<name>.wav.
Lesson.Sfx() loads these by name and plays them at 0.6-1.6x pitch.

  python tools/make_sfx.py          (needs numpy)

Version 2, "felt and wood" instead of "glass". The headset speakers sit right at the ear, and
the first set had struck-glass partials and clicks at 2-6 kHz. Rules for this set:
  - fundamentals 200-600 Hz, only a trace of 2nd/3rd harmonic, no inharmonic (bell) partials;
  - everything low-passed so that even at 1.6x pitch nothing meaningful lands above 2 kHz;
  - no instant attacks: 5-12 ms raised-cosine fade-ins, no noise clicks;
  - pitched ones use D major pentatonic, the same key as the ambience (tools/make_ambient.py).

snap   soft wooden tock          - things settling into place, touches
pop    low rising bubble         - something appears / is picked up
whoosh dark breath of air        - things moving, layers passing
error  two muted falling notes   - wrong slot, gentle not punitive
done   three soft rising notes   - a step completed
"""
import wave
from pathlib import Path

import numpy as np

SR = 44100
OUT = Path(__file__).resolve().parent.parent / "Assets/PicoWorld/Resources/SFX"
rng = np.random.default_rng(7)


def t_of(sec):
    return np.arange(int(SR * sec)) / SR


def lowpass(x, fc, order=6):
    """Zero-phase low-pass in the FFT domain (fine for sub-2 s clips)."""
    f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(np.fft.rfft(x) / np.sqrt(1 + (f / fc) ** (2 * order)), len(x))


def fade_in(t, ms):
    """Raised-cosine attack: no click, no 'struck' edge."""
    return np.where(t < ms / 1000, 0.5 - 0.5 * np.cos(np.pi * np.clip(t / (ms / 1000), 0, 1)), 1.0)


def bandpass(x, f0, q):
    """RBJ biquad band-pass; f0 may be an array (sweeping)."""
    f0 = np.broadcast_to(np.asarray(f0, float), x.shape)
    y = np.zeros_like(x)
    x1 = x2 = y1 = y2 = 0.0
    for i in range(len(x)):
        w = 2 * np.pi * f0[i] / SR
        alpha = np.sin(w) / (2 * q)
        b0, b2 = alpha, -alpha
        a0, a1, a2 = 1 + alpha, -2 * np.cos(w), 1 - alpha
        yi = (b0 * x[i] + b2 * x2 - a1 * y1 - a2 * y2) / a0
        x2, x1, y2, y1 = x1, x[i], y1, yi
        y[i] = yi
    return y


def space(x, tail=0.4, mix=0.15):
    """A little dark room: convolve with decaying noise that has no highs."""
    n = int(SR * tail)
    ir = lowpass(rng.standard_normal(n), 900, 3) * np.exp(-t_of(tail)[:n] * 10)
    ir[: int(SR * 0.01)] *= np.linspace(0, 1, int(SR * 0.01))
    wet = np.convolve(x, ir)
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    return dry + mix * wet / (np.abs(wet).max() + 1e-9) * np.abs(x).max()


def soft_note(f, t, decay):
    """Felt-mallet tone: fundamental, a trace of 2nd and 3rd harmonic that die sooner."""
    return (np.sin(2 * np.pi * f * t) * np.exp(-t * decay)
            + 0.16 * np.sin(2 * np.pi * 2 * f * t) * np.exp(-t * decay * 2.2)
            + 0.04 * np.sin(2 * np.pi * 3 * f * t) * np.exp(-t * decay * 3.5))


def snap():
    t = t_of(0.3)
    f = 310 + 50 * np.exp(-t * 90)  # tiny downward settle, like wood on wood
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = (np.sin(ph) + 0.18 * np.sin(2 * ph) * np.exp(-t * 70)) * np.exp(-t * 34)
    contact = lowpass(rng.standard_normal(len(t)), 900, 4) * np.exp(-t * 160) * 0.5  # the touch itself: a dull puff, not a click
    return space((body + contact) * fade_in(t, 5), 0.25, 0.10)


def pop():
    t = t_of(0.26)
    f = 250 + 190 * (1 - np.exp(-t * 32))  # 250 -> 440 Hz
    ph = 2 * np.pi * np.cumsum(f) / SR
    s = (np.sin(ph) + 0.14 * np.sin(2 * ph)) * fade_in(t, 8) * np.exp(-t * 20)
    return space(s, 0.3, 0.12)


def whoosh():
    t = t_of(0.7)
    f = 180 * (4 ** (t / t[-1]))  # band centre 180 -> 720 Hz
    s = bandpass(rng.standard_normal(len(t)), f, 1.1)
    env = np.sin(np.pi * np.clip(t / t[-1], 0, 1)) ** 1.6
    return space(lowpass(s * env, 1100, 5), 0.4, 0.18)


def error():
    t = t_of(0.5)
    out = np.zeros_like(t)
    for start, f in [(0.0, 293.66), (0.14, 220.0)]:  # D4 down to A3
        tt = np.clip(t - start, 0, None)
        out += (t >= start) * soft_note(f, tt, 11) * fade_in(tt, 12)
    return space(out, 0.35, 0.12)


def done():
    t = t_of(1.3)
    out = np.zeros_like(t)
    for k, f in enumerate([369.99, 440.0, 587.33]):  # F#4 A4 D5
        start = k * 0.09
        tt = np.clip(t - start, 0, None)
        out += (t >= start) * soft_note(f, tt, 4.2 if k == 2 else 6.0) * fade_in(tt, 10) * (0.8 + 0.1 * k)
    return space(out, 0.6, 0.20)


def write(name, x, peak_db, fc):
    x = lowpass(x, fc, 6)  # final guard: nothing bright survives, even pitched up 1.6x
    x = x / (np.abs(x).max() + 1e-9) * 10 ** (peak_db / 20)
    n = int(SR * 0.003)
    x[:n] *= np.linspace(0, 1, n)
    x[-n * 8:] *= np.linspace(1, 0, n * 8)
    OUT.mkdir(parents=True, exist_ok=True)
    with wave.open(str(OUT / f"{name}.wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(np.round(x * 32767).astype("<i2").tobytes())
    print(f"{name}.wav  {len(x) / SR:.2f}s")


if __name__ == "__main__":
    write("snap", snap(), -10, 1100)  # the most frequent one: keep it the quietest
    write("pop", pop(), -8, 1100)
    write("whoosh", whoosh(), -9, 1100)
    write("error", error(), -10, 1100)
    write("done", done(), -8, 1250)

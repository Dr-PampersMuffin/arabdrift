"""Weather and slow-motion sounds made from scratch (filtered noise, impulses, sweeps): rain, storm, thunder, sandstorm
wind, tyre hiss on water, splashes, and the bullet-time whooshes. No samples, no AI: every sound is synthesised here.
Usage: python3 tools/audio/synth_weather.py <out dir>   (writes .wav, 44.1 kHz)"""
import sys, os
import numpy as np
from scipy import signal
from scipy.io import wavfile

SR = 44100
rng = np.random.default_rng(1987)


def bp(x, lo, hi, order=4):
    sos = signal.butter(order, [lo, hi], btype="band", fs=SR, output="sos")
    return signal.sosfilt(sos, x)


def lp(x, f, order=4):
    return signal.sosfilt(signal.butter(order, f, btype="low", fs=SR, output="sos"), x)


def hp(x, f, order=4):
    return signal.sosfilt(signal.butter(order, f, btype="high", fs=SR, output="sos"), x)


def noise(sec):
    return rng.standard_normal(int(sec * SR))


def brown(sec):
    b = np.cumsum(noise(sec))
    b -= signal.savgol_filter(b, 4001, 2) if len(b) > 4001 else b.mean()
    return b / (np.abs(b).max() + 1e-9)


def smooth_env(sec, rate, lo, hi):
    """A slow random swell between lo and hi (gusts, rain waves)."""
    n = int(sec * SR)
    k = max(2, int(sec * rate))
    pts = rng.uniform(lo, hi, k + 1)
    return np.interp(np.linspace(0, k, n), np.arange(k + 1), pts)


def drops(sec, per_sec, lo, hi, decay_ms=(2, 9)):
    """Individual drops hitting hard surfaces: short filtered clicks at random times and pitches."""
    n = int(sec * SR)
    out = np.zeros(n)
    for _ in range(int(sec * per_sec)):
        t = rng.integers(0, n - 2000)
        L = int(SR * rng.uniform(*decay_ms) / 1000)
        f = rng.uniform(lo, hi)
        tt = np.arange(L) / SR
        click = np.sin(2 * np.pi * f * tt) * np.exp(-tt * 1000 / rng.uniform(*decay_ms)) * rng.uniform(0.2, 1.0)
        out[t:t + L] += click
    return out


def loopable(x, xf=1.5):
    """Crossfade the tail into the head so the loop has no seam."""
    m = int(xf * SR)
    head, tail = x[:m], x[-m:]
    w = np.linspace(0, 1, m)
    y = x[m:].copy()
    y[-m:] = tail * (1 - w) + head * w
    return y


def norm(x, peak=0.89):
    return x / (np.abs(x).max() + 1e-9) * peak


def fade(x, a=0.01, b=0.05):
    n = len(x)
    e = np.ones(n)
    ia, ib = int(a * SR), int(b * SR)
    if ia: e[:ia] = np.linspace(0, 1, ia)
    if ib: e[-ib:] = np.linspace(1, 0, ib)
    return x * e


def rain(sec=13.5, heavy=False):
    hiss = bp(noise(sec), 900, 9000) * 0.55
    body = bp(noise(sec), 250, 1800) * 0.35 * smooth_env(sec, 0.6, 0.7, 1.0)
    d = drops(sec, 1400 if heavy else 650, 1800, 6500) * (0.32 if heavy else 0.4)
    near = drops(sec, 40, 600, 1600, (8, 25)) * 0.6        # fat drops on the car roof and bonnet
    x = hiss * smooth_env(sec, 0.3, 0.85, 1.0) + body + d + near
    if heavy:
        gust = bp(noise(sec), 120, 700) * smooth_env(sec, 0.5, 0.05, 1.0) ** 2 * 1.2
        gutter = lp(noise(sec), 300) * 0.4 * smooth_env(sec, 1.2, 0.6, 1.0)
        x = x * smooth_env(sec, 0.4, 0.75, 1.0) + gust + gutter
    return norm(loopable(x), 0.8)


def thunder(sec=7.0, close=True):
    n = int(sec * SR)
    t = np.arange(n) / SR
    rumble = lp(brown(sec), 140) * 1.6
    env = np.zeros(n)
    # several rolling swells that die away
    for k in range(5 if close else 3):
        c = rng.uniform(0.15, 0.55) + k * rng.uniform(0.5, 1.1)
        w = rng.uniform(0.6, 1.6)
        env += np.exp(-((t - c) / w) ** 2) * rng.uniform(0.5, 1.0) * np.exp(-k * 0.25)
    x = rumble * env
    if close:
        crack_n = int(0.45 * SR)
        crack = hp(noise(0.45), 300) * np.exp(-np.arange(crack_n) / SR * 9)
        crack += bp(noise(0.45), 80, 900) * np.exp(-np.arange(crack_n) / SR * 5) * 1.4
        x[:crack_n] += crack * 1.3
    x = lp(x, 2500 if close else 900)
    return norm(fade(x, 0.002, 1.2), 0.95 if close else 0.7)


def sandstorm(sec=13.5):
    wind = bp(noise(sec), 120, 1200) * smooth_env(sec, 0.45, 0.35, 1.0)
    whistle = sum(bp(noise(sec), f, f * 1.06, 2) * smooth_env(sec, 0.3, 0.0, 0.5) for f in (520, 780, 1150))
    grains = hp(drops(sec, 3500, 3000, 9000, (0.5, 2)), 2500) * 0.5 * smooth_env(sec, 0.45, 0.3, 1.0)
    x = wind + whistle * 2.2 + grains + hp(noise(sec), 4000) * 0.12
    return norm(loopable(x), 0.8)


def tyre_water(sec=7.5):
    x = bp(noise(sec), 1200, 10000) * smooth_env(sec, 3, 0.75, 1.0) + bp(noise(sec), 200, 900) * 0.4
    return norm(loopable(x, 1.0), 0.8)


def splash(sec=1.3, heavy=True):
    n = int(sec * SR)
    t = np.arange(n) / SR
    env = (1 - np.exp(-t * 60)) * np.exp(-t * (3.2 if heavy else 5))
    sweep = np.zeros(n)
    x = noise(sec)
    # a band that opens then closes: the sheet of water hitting and falling
    for i, (lo, hi) in enumerate([(300, 2500), (800, 6000), (1500, 9000)]):
        sweep += bp(x, lo, hi) * np.exp(-t * (2 + i * 2))
    drip = drops(sec, 120, 1500, 5000, (3, 10)) * np.clip((t - 0.25) * 2, 0, 1) * 0.6
    return norm(fade(sweep * env + drip, 0.002, 0.2), 0.9)


def slowmo_in(sec=1.7):
    n = int(sec * SR)
    t = np.arange(n) / SR
    f = 75 * np.exp(-t * 0.9) + 30                      # sub drop
    phase = 2 * np.pi * np.cumsum(f) / SR
    sub = np.tanh(np.sin(phase) * 2.2) * np.exp(-t * 1.4) * (1 - np.exp(-t * 40))
    # a whoosh falling in pitch (reversed-air feel): noise through a band sliding down
    w = noise(sec)
    out = np.zeros(n)
    steps = 40
    for i in range(steps):
        a, b = int(i * n / steps), int((i + 1) * n / steps)
        c = 5000 * (1 - i / steps) ** 2 + 250
        seg = bp(w[max(0, a - 2000):b], c * 0.6, min(c * 1.6, 20000), 2)[-(b - a):]
        out[a:b] = seg
    whoosh = out * np.sin(np.pi * np.clip(t / 0.9, 0, 1)) * 0.7
    boom = lp(noise(sec), 90) * np.exp(-t * 3) * 1.5
    return norm(fade(sub * 1.2 + whoosh + boom, 0.003, 0.3), 0.95)


def slowmo_out(sec=0.9):
    n = int(sec * SR)
    t = np.arange(n) / SR
    w = noise(sec)
    out = np.zeros(n)
    steps = 30
    for i in range(steps):
        a, b = int(i * n / steps), int((i + 1) * n / steps)
        c = 300 + 7000 * (i / steps) ** 2
        out[a:b] = bp(w[max(0, a - 2000):b], c * 0.6, min(c * 1.7, 20000), 2)[-(b - a):]
    env = np.sin(np.pi * np.clip(t / sec, 0, 1)) ** 1.5
    return norm(fade(out * env, 0.01, 0.15), 0.85)


def main(out):
    os.makedirs(out, exist_ok=True)
    sounds = {
        "wx_rain": rain(), "wx_storm": rain(heavy=True), "wx_thunder_a": thunder(), "wx_thunder_b": thunder(8.5, close=False),
        "wx_sandstorm": sandstorm(), "wx_tyre_water": tyre_water(), "wx_splash_a": splash(), "wx_splash_b": splash(0.9, False),
        # slowmo_in / slowmo_out: the game uses the bullet-time effect Dr Z supplied (not written from here)
    }
    for k, v in sounds.items():
        wavfile.write(os.path.join(out, k + ".wav"), SR, (v * 32767).astype(np.int16))
        print(k, f"{len(v)/SR:.1f}s")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")

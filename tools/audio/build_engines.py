"""Builds each car's engine set from Dr Z's own exhaust recordings (his compilation, one clip per car).

From one clip: the idle loop is cut from its steadiest idle stretch; the mid and high loops are grown from short
grains of his revs (on load from the rising revs and holds, off load from the falling ones), each grain nudged to the
loop's exact firing frequency, laid end to end with crossfades and made seamless. The game crossfades the five
loops by RPM; because a free rev only spans about 3x the idle, the game maps its RPM onto that span with a power
curve (gamma), printed here, so every loop keeps its natural pitch near where it plays.

  python3 build_engines.py <compilation.mp3> <out_dir>
"""
import sys, io, json, subprocess, numpy as np, scipy.io.wavfile as w, scipy.signal as ss

sys.path.insert(0, __file__.rsplit("/", 1)[0])
from engine_track import track

SR = 44100
# car: (clip start, clip end, cue code, name, idle rpm, mid rpm, high rpm) - the rpm values are the game's
CARS = [
    (201.2, 212.7, 1, "Sahm", 850, 3600, 6800),
    (361.7, 375.2, 2, "Jamuh", 700, 3000, 5800),
    (136.2, 149.0, 3, "Zafir", 900, 3800, 7200),
    (351.2, 361.7, 4, "Barq", 800, 3600, 6800),
    (253.7, 267.7, 5, "Dhib", 650, 2400, 4000),
]

def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "wav", "-"], capture_output=True, check=True).stdout
    _, x = w.read(io.BytesIO(raw))
    return x.astype(np.float32) / 32768

def octave_fix(f0, ref):
    """The tracker sometimes drops an octave below the idle: lift those back up (revs are left as tracked)."""
    out = f0.copy()
    out[out < ref * 0.7] *= 2.0
    return ss.medfilt(out, 9)

def loopify(y, fade):
    """Seamless loop: the tail crossfades (equal power) into the head."""
    n = int(fade * SR)
    a = np.sqrt(np.linspace(0, 1, n))
    head, tail = y[:n], y[-n:]
    body = y[n:-n] if len(y) > 2 * n else y[n:]
    mix = tail * a[::-1] + head * a
    return np.concatenate([body, mix]).astype(np.float32)

def shift(g, ratio):
    """Resample a grain by `ratio` (>1 = higher pitch, shorter)."""
    n = max(8, int(round(len(g) / ratio)))
    return np.interp(np.linspace(0, len(g) - 1, n), np.arange(len(g)), g).astype(np.float32)

def grow(x, centres, f0s, target, seconds, rng, glen=0.12):
    """A steady texture at `target` Hz from grains around the given centres (sample indices) with their f0."""
    out = np.zeros(int(seconds * SR) + SR, np.float32)
    pos = 0
    hop = int(glen * SR * 0.5)
    order = rng.permutation(len(centres))
    k = 0
    while pos < len(out) - int(glen * SR * 2):
        i = order[k % len(order)]; k += 1
        c = centres[i]; ratio = target / f0s[i]
        L = int(glen * SR * ratio)
        a = max(0, c - L // 2); g = x[a:a + L]
        if len(g) < L // 2: continue
        g = shift(g, ratio)
        g = g * np.hanning(len(g)).astype(np.float32)
        e = min(len(out), pos + len(g))
        out[pos:e] += g[:e - pos]
        pos += hop
    y = out[:int(seconds * SR)]
    return y / (np.sqrt((y ** 2).mean()) + 1e-9)

def main(src, dst):
    x = load(src)
    t, f0, rms, conf = track(x, SR)
    report = {}
    rng = np.random.default_rng(7)
    for a, b, code, name, r_idle, r_mid, r_high in CARS:
        m = (t > a + 0.3) & (t < b - 0.3)
        ti, fi, ri = t[m], f0[m].copy(), rms[m]
        idle_f = float(np.percentile(fi, 25))
        fi = octave_fix(fi, idle_f)
        idle_f = float(np.median(fi[fi < np.percentile(fi, 40)]))
        # the steadiest idle stretch (within 8% of idle), up to 4 s
        ok = np.abs(np.log(fi / idle_f)) < 0.08
        best, run, start = (0, 0), 0, 0
        for i, v in enumerate(ok):
            if v:
                if run == 0: start = i
                run += 1
                if run > best[1]: best = (start, run)
            else: run = 0
        s0 = int(ti[best[0]] * SR); s1 = int(ti[best[0] + best[1] - 1] * SR)
        s1 = min(s1, s0 + 4 * SR)
        idle = x[s0:s1]
        if len(idle) < int(2.5 * SR):   # too short a steady stretch to loop without a heard repeat: grow it from idle grains
            sel = np.where(ok)[0]
            idle = grow(x, (ti[sel] * SR).astype(int), fi[sel], idle_f, 3.8, rng, glen=0.2)
        idle = loopify(idle / (np.sqrt((idle ** 2).mean()) + 1e-9), 0.3)

        # revs: rising (or held high) = on load; falling = off load
        d = np.gradient(fi)
        high_f = float(np.percentile(fi, 97))
        gamma = float(np.log(high_f / idle_f) / np.log(r_high / r_idle))
        mid_f = float(idle_f * (r_mid / r_idle) ** gamma)   # on the same curve the game pitches along
        loops = {"idle": idle}
        for label, tf in (("mid", mid_f), ("high", high_f)):
            for load_kind in ("onload", "offload"):
                if load_kind == "onload": sel = (d >= -0.02) & (fi > idle_f * 1.25)
                else: sel = (d < -0.02) & (fi > idle_f * 1.25)
                near = sel & (np.abs(np.log(fi / tf)) < 0.12)
                if near.sum() < 12: near = sel & (np.abs(np.log(fi / tf)) < 0.3)
                if near.sum() < 6: near = (fi > idle_f * 1.25) & (np.abs(np.log(fi / tf)) < 0.35)
                idx = np.where(near)[0]
                y = grow(x, (ti[idx] * SR).astype(int), fi[idx], tf, 4.3, rng)
                if load_kind == "offload":   # off throttle: softer, darker
                    bq, aq = ss.butter(2, 1800 / (SR / 2))
                    y = ss.lfilter(bq, aq, y).astype(np.float32) * 0.8
                loops[f"{label}_{load_kind}"] = loopify(y, 0.35)
        report[name] = {"idle_f0": idle_f, "mid_f0": mid_f, "high_f0": high_f, "gamma": round(gamma, 3), "grains": int(len(fi))}
        rpms = {"idle": r_idle, "mid": r_mid, "high": r_high}
        for key, y in loops.items():
            band = key.split("_")[0]
            peak = np.abs(y).max() + 1e-9
            y = (y / peak * 0.7)
            fn = f"{dst}/C0{code}_engine_{name}_{key}_{rpms[band]}rpm_loop.wav"
            w.write(fn, SR, (y * 32767).astype(np.int16))
        print(name, report[name])
    json.dump(report, open(f"{dst}/engines.json", "w"), indent=1)

if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])

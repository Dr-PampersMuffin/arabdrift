"""Firing-frequency tracker for Dr Z's engine recordings: a harmonic-sum pitch track (25-400 Hz fundamental) per
11.6 ms frame, plus loudness. Saves t, f0, rms, confidence for the whole file to an .npz."""
import sys, numpy as np, subprocess, io, scipy.io.wavfile as w, scipy.signal as ss

def load(path, sr=44100):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(sr), "-f", "wav", "-"], capture_output=True, check=True).stdout
    r, x = w.read(io.BytesIO(raw))
    return r, x.astype(np.float32) / 32768

def track(x, sr, n=4096, hop=512):
    win = np.hanning(n).astype(np.float32)
    frames = 1 + (len(x) - n) // hop
    fr = np.fft.rfftfreq(n, 1 / sr)
    cands = np.exp(np.linspace(np.log(25), np.log(400), 360))
    H = 10
    idx = np.clip(np.round(np.outer(cands, np.arange(1, H + 1)) / (sr / n)).astype(int), 0, n // 2)
    wts = 1.0 / np.arange(1, H + 1) ** 0.5
    f0 = np.zeros(frames, np.float32); conf = np.zeros(frames, np.float32); rms = np.zeros(frames, np.float32)
    for i in range(frames):
        s = x[i * hop:i * hop + n]
        rms[i] = 20 * np.log10(np.sqrt((s ** 2).mean()) + 1e-9)
        S = np.log(np.abs(np.fft.rfft(s * win)) + 1e-6)
        S = S - ss.medfilt(S, 31)              # whiten: peaks over the local floor
        sc = (np.maximum(S[idx], 0) * wts).sum(1)
        # discourage sub-harmonics: a candidate must also have energy at its own fundamental
        sc *= 0.6 + 0.4 * (np.maximum(S[idx[:, 0]], 0) > 0.5)
        j = int(sc.argmax()); f0[i] = cands[j]; conf[i] = sc[j]
    t = (np.arange(frames) * hop + n / 2) / sr
    f0 = ss.medfilt(f0, 7)
    return t, f0, rms, conf

if __name__ == "__main__":
    sr, x = load(sys.argv[1])
    t, f0, rms, conf = track(x, sr)
    np.savez(sys.argv[2], t=t, f0=f0, rms=rms, conf=conf, sr=sr)
    print("frames", len(t))

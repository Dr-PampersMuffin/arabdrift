#!/usr/bin/env python3
"""Packs Dr Z's 36 stage files (stage.json + 1025 heightmap) into the game:
Resources/DriftKuwait/Stages/sNN.json  (flat fields Unity's JsonUtility can read)
Resources/DriftKuwait/Stages/sNN_h.bytes (513 x 513, 16-bit little endian, rows = z, cols = x)
Resources/DriftKuwait/Stages/sNN_splat.png (512 x 512 RGBA weights for the stage's four terrain layers)

The terrain under the road is carved to the road's own height (a 12 m road sits 8 cm proud of the ground, the
shoulders blend back over 10 m), so the road mesh never floats or sinks. Splat weights come from the road distance,
the slope and a soft noise, so the user's four layer names land where they make sense.

Usage: pack_stages.py <stage_pairs.json>   (stage number -> [heightmap file, order, stage.json file])
"""
import json, os, sys
import numpy as np
import cv2
from scipy import ndimage

OUT = os.path.join(os.path.dirname(__file__), '../../client/Assets/DriftKuwait/Resources/DriftKuwait/Stages')
os.makedirs(OUT, exist_ok=True)
N = 1025
CELL = 1000.0 / (N - 1)

WATER = {'coast': 1.6}            # sea level on the coast stages (the sea sits at 0-1.9 m in the heightmaps)
WATER_STAGE = {10: 2.3}           # Wadi Crossing: three fords where the road dips to 1.7 m


def fbm(seed, n=512):
    rng = np.random.default_rng(seed)
    acc = np.zeros((n, n), np.float32)
    amp, tot = 1.0, 0.0
    for octave in (8, 16, 32, 64):
        g = rng.random((octave + 1, octave + 1)).astype(np.float32)
        acc += amp * cv2.resize(g, (n, n), interpolation=cv2.INTER_CUBIC)
        tot += amp
        amp *= 0.5
    acc /= tot
    return (acc - acc.min()) / (acc.max() - acc.min() + 1e-6)


MAX_GRADE = 0.16                  # 16 %: steep for a road, still drivable


def drivable(pts, closed):
    """The road's height profile, smoothed along its length (about 30 m) and limited to MAX_GRADE: the source points
    carry metre-scale jumps (up to 115 % between neighbours) that a car can only climb as a wall or fall through."""
    p = pts.copy()
    n = len(p)
    seq = np.vstack([p, p[:1]]) if closed else p
    ds = np.hypot(np.diff(seq[:, 0]), np.diff(seq[:, 2]))
    step = max(0.5, float(np.median(ds)))
    y = p[:, 1].astype(np.float64)
    y = ndimage.gaussian_filter1d(y, max(1.0, 15.0 / step), mode='wrap' if closed else 'nearest')
    seg = ds if closed else np.append(ds, ds[-1])
    for _ in range(4 if closed else 1):
        for i in range(1, n):              # forward and backward passes: no step steeper than the cap
            lim = MAX_GRADE * seg[i - 1]
            y[i] = min(max(y[i], y[i - 1] - lim), y[i - 1] + lim)
        for i in range(n - 2, -1, -1):
            lim = MAX_GRADE * seg[i]
            y[i] = min(max(y[i], y[i + 1] - lim), y[i + 1] + lim)
    p[:, 1] = y.astype(np.float32)
    return p


def pack(num, hm_file, js_file):
    j = json.load(open(js_file))
    t = j['terrain']
    hmax = float(t['heightMetres'])
    h = np.fromfile(hm_file, '<u2').reshape(N, N).astype(np.float32) / 65535.0 * hmax
    # the source maps carry metre-scale noise (0.4-1 m of height change per metre on the mountain stages): smooth it
    # out so the ground reads as dunes, slopes and rock faces and a car can cross it; big shapes stay
    sea = h < 1.0
    h = ndimage.gaussian_filter(h, 4.0)
    h[sea] = np.minimum(h[sea], 1.0)
    pts = np.array(j['road']['points'], np.float32)
    closed = bool(j['road'].get('closedLoop', False))
    width = float(j['road'].get('widthMetres', 12))
    pts = drivable(pts, closed)

    # centre line on the 1025 grid, carrying the road's own height
    line = np.zeros((N, N), np.uint8)
    hline = np.zeros((N, N), np.float32)
    seq = list(pts) + ([pts[0]] if closed else [])
    for a, b in zip(seq[:-1], seq[1:]):
        steps = int(max(2, np.hypot(b[0] - a[0], b[2] - a[2]) / (CELL * 0.5)))
        for k in range(steps + 1):
            f = k / steps
            x, y, z = a[0] + (b[0] - a[0]) * f, a[1] + (b[1] - a[1]) * f, a[2] + (b[2] - a[2]) * f
            c, r = int(round(x / CELL)), int(round(z / CELL))
            if 0 <= c < N and 0 <= r < N:
                line[r, c] = 1
                hline[r, c] = y
    dist, idx = ndimage.distance_transform_edt(line == 0, return_indices=True)
    dist *= CELL
    road_h = hline[idx[0], idx[1]]
    half = width * 0.5
    core = half + 1.5
    blend = np.clip((dist - core) / 10.0, 0.0, 1.0)
    blend = blend * blend * (3 - 2 * blend)
    carved = road_h - 0.08
    h2 = np.where(dist <= core, carved, carved * (1 - blend) + h * blend)
    h2 = np.clip(h2, 0.0, hmax)

    # 513 heightmap: every other sample of the carved 1025 grid
    h513 = h2[::2, ::2]
    q = np.clip(np.round(h513 / hmax * 65535.0), 0, 65535).astype('<u2')
    q.tofile(os.path.join(OUT, f's{num:02d}_h.bytes'))

    # splat 512: [base, rock/slope, patches, track]
    hs = cv2.resize(h2, (512, 512), interpolation=cv2.INTER_AREA)
    gy, gx = np.gradient(hs, 1000.0 / 512)
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    d512 = cv2.resize(dist.astype(np.float32), (512, 512), interpolation=cv2.INTER_AREA)
    n = fbm(num * 7 + 1)
    w_track = np.clip(1.0 - (d512 - half) / 7.0, 0, 1) * (d512 > half - 2)
    w_rock = np.clip((slope - 22.0) / 14.0, 0, 1)
    w_patch = np.clip((n - 0.52) / 0.16, 0, 1) * 0.85
    w_base = np.ones_like(n)
    # mix: track wins near the road, rock on steep ground, patches in between
    w_rock *= (1 - w_track)
    w_patch *= (1 - w_track) * (1 - w_rock)
    w_base = (1 - w_track) * (1 - w_rock) * (1 - w_patch)
    W = np.stack([w_base, w_rock, w_patch, w_track], -1)
    W /= W.sum(-1, keepdims=True) + 1e-6
    img = np.clip(np.round(W * 255), 0, 255).astype(np.uint8)
    cv2.imwrite(os.path.join(OUT, f's{num:02d}_splat.png'), cv2.cvtColor(img, cv2.COLOR_RGBA2BGRA))

    road = [round(float(v), 2) for p in pts for v in p]
    props = []
    for p in j.get('props', []):
        x, y, z = p['position']
        fp = p.get('footprint', [4, 4])
        props.append({'t': p['type'], 'x': round(x, 2), 'y': round(y, 2), 'z': round(z, 2), 'yaw': round(p.get('yawDegrees', 0), 1),
                      'w': round(fp[0], 2), 'd': round(fp[1], 2), 'h': round(p.get('height', 4), 2)})
    water = WATER_STAGE.get(num, WATER.get(j['biome'], -1.0))
    meta = {'stage': num, 'chapter': j['chapter'], 'region': j['region'], 'title': j['title'], 'biome': j['biome'],
            'timeOfDay': j['timeOfDay'], 'experience': j['experience'], 'heightMetres': hmax, 'res': 513,
            'layers': t['splatLayers'], 'closedLoop': closed, 'width': width, 'road': road,
            'start': [round(float(v), 2) for v in j['start']], 'props': props, 'water': water}
    json.dump(meta, open(os.path.join(OUT, f's{num:02d}.json'), 'w'), ensure_ascii=False, separators=(',', ':'))
    return j['title'], len(props), round(float(dist.max()), 1)


if __name__ == '__main__':
    pairs = json.load(open(sys.argv[1]))
    up = os.path.dirname(os.path.abspath(sys.argv[1])) if len(sys.argv) < 3 else sys.argv[2]
    for s, (hm, _, js) in sorted(pairs.items(), key=lambda kv: int(kv[0])):
        print(s, *pack(int(s), os.path.join(up, hm), os.path.join(up, js)))

#!/usr/bin/env python3
"""Makes the packed stages drivable in place: smooths each road's height profile (about 30 m) and caps its grade
(pack_stages.drivable), then re-carves the packed 513 terrain under and beside the road to the new profile.

The source points carry metre-scale jumps (up to 115 % between neighbours), which a car can only climb as a wall or
fall through. pack_stages.py applies the same fix when packing from the originals; this tool fixes the packs
already in the game without them.

  python3 fix_road_grades.py
"""
import json, os, sys
import numpy as np
from scipy import ndimage

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pack_stages import drivable, OUT

R = 513
CELL = 1000.0 / (R - 1)


def fix(num):
    jp = os.path.join(OUT, f's{num:02d}.json'); hp = os.path.join(OUT, f's{num:02d}_h.bytes')
    j = json.load(open(jp))
    hmax = float(j['heightMetres'])
    h = np.fromfile(hp, '<u2').reshape(R, R).astype(np.float32) / 65535.0 * hmax
    pts = np.array(j['road'], np.float32).reshape(-1, 3)
    closed = bool(j['closedLoop']); width = float(j['width'])
    before = grade(pts, closed)
    pts = drivable(pts, closed)
    line = np.zeros((R, R), np.uint8); hline = np.zeros((R, R), np.float32)
    seq = list(pts) + ([pts[0]] if closed else [])
    for a, b in zip(seq[:-1], seq[1:]):
        steps = int(max(2, np.hypot(b[0] - a[0], b[2] - a[2]) / (CELL * 0.5)))
        for k in range(steps + 1):
            f = k / steps
            x, y, z = a + (b - a) * f
            c, r = int(round(x / CELL)), int(round(z / CELL))
            if 0 <= c < R and 0 <= r < R:
                line[r, c] = 1; hline[r, c] = y
    dist, idx = ndimage.distance_transform_edt(line == 0, return_indices=True)
    dist *= CELL
    road_h = hline[idx[0], idx[1]]
    core = width * 0.5 + 1.5
    blend = np.clip((dist - core) / 12.0, 0.0, 1.0)
    blend = blend * blend * (3 - 2 * blend)
    carved = road_h - 0.08
    h2 = np.where(dist <= core, carved, carved * (1 - blend) + h * blend)
    h2 = np.clip(h2, 0.0, hmax)
    np.clip(np.round(h2 / hmax * 65535.0), 0, 65535).astype('<u2').tofile(hp)
    j['road'] = [round(float(v), 2) for p in pts for v in p]
    # the start sits on the road: give it the road's new height there
    s = np.array(j['start'], np.float32)
    k = int(np.argmin(np.hypot(pts[:, 0] - s[0], pts[:, 2] - s[2])))
    j['start'][1] = round(float(pts[k, 1]), 2)
    json.dump(j, open(jp, 'w'), ensure_ascii=False, separators=(',', ':'))
    return before, grade(pts, closed)


def grade(p, closed):
    seq = np.vstack([p, p[:1]]) if closed else p
    ds = np.hypot(np.diff(seq[:, 0]), np.diff(seq[:, 2]))
    return float(np.max(np.abs(np.diff(seq[:, 1])) / np.maximum(ds, 0.1)))


if __name__ == '__main__':
    for n in range(1, 37):
        b, a = fix(n)
        print(f'stage {n:2d}: steepest {b * 100:4.0f}% -> {a * 100:3.0f}%')

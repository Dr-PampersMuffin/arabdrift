#!/usr/bin/env python3
"""Stage 1, rebuilt from Dr Z's board (scenes 1-3): the Gulf Road promenade start grid, the Marina corniche
S-curves and the roundabout clash, by day, one connected run on flat ground beside the sea.

The road is one way, 20 m wide, no centre divider (Dr Z: "it is one way"). The ground is flat at 3 m, the sea starts
behind the sea wall on the north side (z > 872). Writes the stage pack the game loads:
Resources/DriftKuwait/Stages/s01.json, s01_h.bytes (513 x 513, u16 LE, rows = z) and s01_splat.png
(512 x 512 RGBA weights for [pavers, rock, concrete, asphalt], first row = z 0).

  python3 make_stage1.py
"""
import json, math, os
import numpy as np
from PIL import Image
from scipy import ndimage

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../client/Assets/DriftKuwait/Resources/DriftKuwait/Stages')
R = 513
CELL = 1000.0 / (R - 1)
LAND = 3.0
HMAX = 6.0
WIDTH = 20.0
SEA_Z = 872.0
RING_C = (760.0, 520.0)
RING_R = 38.0


def catmull(points, step=4.0):
    p = [np.array(points[0]) * 2 - np.array(points[1])] + [np.array(q, float) for q in points] + [np.array(points[-1]) * 2 - np.array(points[-2])]
    out = []
    for i in range(1, len(p) - 2):
        p0, p1, p2, p3 = p[i - 1], p[i], p[i + 1], p[i + 2]
        n = max(2, int(np.linalg.norm(p2 - p1) / step))
        for k in range(n):
            t = k / n
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    return out


def arcs(p, hd, seq, step=3.0):
    """Points along a chain of circular arcs: (turn in degrees, + = left, radius in metres)."""
    out = []; p = np.array(p, float)
    for turn, Rr in seq:
        n = max(2, int(abs(math.radians(turn)) * Rr / step)); dth = math.radians(turn) / n
        for _ in range(n):
            hd += dth
            p = p + np.array([math.cos(hd - dth / 2), math.sin(hd - dth / 2)]) * (2 * Rr * math.sin(abs(dth) / 2))
            out.append(p.copy())
    return out, p, hd


def bezier(p0, h0, p3, h3, l0, l3, step=3.0):
    p1 = p0 + l0 * np.array([math.cos(h0), math.sin(h0)]); p2 = p3 - l3 * np.array([math.cos(h3), math.sin(h3)])
    n = max(4, int(np.linalg.norm(p3 - p0) / step * 1.6)); t = np.linspace(0, 1, n)[1:, None]
    return list((1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t ** 2 * p2 + t ** 3 * p3)


def road():
    # scene 1: the start grid along the promenade, heading east
    pts = [np.array([x, 850.0]) for x in np.arange(90.0, 400.0, 4.0)]
    # scene 2: the Marina S-curves down the corniche, then the turn in towards the roundabout, arriving heading west
    # (five 75 m arcs that stay along the sea wall, then a long sweeping right-hander inland into the roundabout)
    s, end, hd = arcs((400.0, 850.0), 0.0, [(-27.5, 75), (55, 75), (-55, 75), (55, 75), (-55, 75)])
    pts += s
    pts += bezier(end, hd, np.array([RING_C[0], RING_C[1] + RING_R]), math.pi, 120.0, 90.0)
    # scene 3: half the roundabout, anticlockwise from its north point to its south point...
    cx, cz = RING_C
    for a in np.arange(90.0, 270.0 + 0.1, 3.0):
        r = math.radians(a)
        pts.append(np.array([cx + RING_R * math.cos(r), cz + RING_R * math.sin(r)]))
    # ...and out east to the finish
    pts += [np.array([x, cz - RING_R]) for x in np.arange(cx + 4.0, 930.0, 4.0)]
    clean = [pts[0]]
    for q in pts[1:]:
        if np.linalg.norm(q - clean[-1]) > 1.0: clean.append(q)
    return np.array(clean)


def dist_to_line(px, pz, line):
    """Distance from each grid point to the road polyline (vectorised per segment, min over segments)."""
    d = np.full(px.shape, 1e9)
    for a, b in zip(line[:-1], line[1:]):
        ab = b - a; L2 = float(ab @ ab) or 1e-6
        t = np.clip(((px - a[0]) * ab[0] + (pz - a[1]) * ab[1]) / L2, 0, 1)
        d = np.minimum(d, np.hypot(px - (a[0] + t * ab[0]), pz - (a[1] + t * ab[1])))
    return d


def props(line):
    rng = np.random.default_rng(1)
    out = []
    def far(x, z, need):
        return float(np.min(np.hypot(line[:, 0] - x, line[:, 1] - z))) > need and math.hypot(x - RING_C[0], z - RING_C[1]) > RING_R + WIDTH / 2 + need - 10
    def add(t, x, z, yaw, w, d, h, need=None):
        need = need if need is not None else max(w, d) * 0.75 + WIDTH / 2 + 4
        if 0 < x < 1000 and 0 < z < 1000 and far(x, z, need):
            out.append({'t': t, 'x': round(float(x), 2), 'y': LAND, 'z': round(float(z), 2), 'yaw': round(float(yaw), 1), 'w': round(float(w), 2), 'd': round(float(d), 2), 'h': round(float(h), 2)})
    # scene 1: grandstands on the inland side of the start straight, facing the road; palms on the promenade
    for x in (140, 230, 320):
        add('Grandstand', x, 822, 180, 60, 12, 7, need=WIDTH / 2 + 6)
    for x in np.arange(100, 900, 19):
        add('Palm', x, 866, 0, 1, 1, rng.uniform(8, 11), need=WIDTH / 2 + 3)
    # the city behind the stands and around the corniche: apartment blocks, then towers further back
    for x in np.arange(110, 420, 42):
        add('Stone_Apartment', x + rng.uniform(-6, 6), 770 + rng.uniform(-8, 8), rng.choice([0, 90]), rng.uniform(26, 34), rng.uniform(16, 22), rng.uniform(14, 26))
    for (x, z) in [(470, 760), (540, 740), (610, 750), (680, 760), (560, 680), (640, 660), (700, 690), (620, 590), (950, 760), (960, 660), (960, 560), (880, 430), (650, 440)]:
        add('Stone_Apartment', x, z, rng.choice([0, 90]), rng.uniform(24, 32), rng.uniform(16, 22), rng.uniform(14, 24))
    for i in range(26):
        x, z = rng.uniform(40, 960), rng.uniform(60, 420)
        add('Tower', x, z, rng.uniform(0, 90), rng.uniform(24, 36), rng.uniform(24, 36), rng.uniform(35, 110))
    # scene 3: around the roundabout, low whitewashed blocks and palms
    for a in range(0, 360, 30):
        r = math.radians(a)
        add('Whitewash_House', RING_C[0] + 95 * math.cos(r), RING_C[1] + 95 * math.sin(r), -a, 18, 14, 9)
        add('Palm', RING_C[0] + 58 * math.cos(r + 0.26), RING_C[1] + 58 * math.sin(r + 0.26), 0, 1, 1, rng.uniform(8, 11), need=WIDTH / 2 + 3)
    # the run inland into the roundabout (board scene 3): a lived-in street, not open sand. Palms on the pavement,
    # villas facing the road on both sides, shop blocks behind, then a grid of villa plots filling the district
    seg = np.hypot(*np.diff(line, axis=0).T); along = np.concatenate([[0], np.cumsum(seg)])
    def at(dd):
        i = int(np.clip(np.searchsorted(along, dd), 1, len(line) - 1))
        f = line[i] - line[i - 1]; f = f / max(np.linalg.norm(f), 1e-6)
        return line[i], f, np.array([f[1], -f[0]])   # point, direction, the driver's right
    for dd in np.arange(640, along[-1] - 5, 14):
        p, f, r = at(dd)
        for sgn in (-1, 1):
            q = p + r * sgn * (WIDTH / 2 + 5); add('Palm', q[0], q[1], 0, 1, 1, rng.uniform(7.5, 10), need=WIDTH / 2 + 3)
    for k, dd in enumerate(np.arange(650, along[-1] - 10, 27)):
        p, f, r = at(dd)
        for sgn in (-1, 1):
            q = p + r * sgn * (WIDTH / 2 + 17)
            yaw = math.degrees(math.atan2(-r[0] * sgn, -r[1] * sgn))   # front to the road
            t = 'Villa' if (k + (sgn > 0)) % 3 else 'Stone_Apartment'
            add(t, q[0], q[1], yaw, rng.uniform(16, 22), rng.uniform(14, 18), rng.uniform(8, 13) if t == 'Villa' else rng.uniform(12, 18), need=WIDTH / 2 + 9)
    for x in np.arange(470, 990, 38):
        for z in np.arange(330, 800, 38):
            if math.hypot(x - RING_C[0], z - RING_C[1]) < 80: continue
            add('Villa' if rng.random() < 0.75 else 'Medina_House', x + rng.uniform(-4, 4), z + rng.uniform(-4, 4), rng.choice([0, 90, 180, 270]), rng.uniform(16, 22), rng.uniform(14, 20), rng.uniform(8, 13), need=WIDTH / 2 + 26)
    # the island's own palms (inside the ring, so not through add's clearance test)
    for i in range(6):
        r = (i + 0.5) / 6 * 2 * math.pi
        out.append({'t': 'Palm', 'x': round(RING_C[0] + 16 * math.cos(r), 2), 'y': LAND + 0.26, 'z': round(RING_C[1] + 16 * math.sin(r), 2), 'yaw': 0.0, 'w': 1.0, 'd': 1.0, 'h': round(7.5 + (i % 3) * 0.9, 2)})
    return out


def main():
    line = road()
    gx, gz = np.meshgrid(np.arange(R) * CELL, np.arange(R) * CELL)
    # heights: flat land, a sea wall drop behind the promenade, the seabed
    h = np.full((R, R), LAND, np.float32)
    sea = np.clip((gz - SEA_Z) / 4.0, 0, 1)
    h = h * (1 - sea) + 0.2 * sea
    np.clip(np.round(h / HMAX * 65535), 0, 65535).astype('<u2').tofile(os.path.join(OUT, 's01_h.bytes'))

    # ground layers on a 512 grid
    S = 512
    sx, sz = np.meshgrid((np.arange(S) + 0.5) * 1000.0 / S, (np.arange(S) + 0.5) * 1000.0 / S)
    d = dist_to_line(sx, sz, line)
    ring = np.abs(np.hypot(sx - RING_C[0], sz - RING_C[1]) - RING_R)
    d = np.minimum(d, ring)
    pavers = np.clip(1 - np.abs(sz - 864) / 8, 0, 1) + np.clip(1 - (d - WIDTH / 2 - 7) / 2, 0, 1) * 1.6   # promenade + 7 m pavements both sides
    rock = np.clip((sz - SEA_Z + 2) / 4, 0, 1)                                                           # the sea wall's rock
    asphalt = np.clip(1 - (d - WIDTH / 2) / 1.5, 0, 1)
    noise = ndimage.gaussian_filter(np.random.default_rng(3).random((S, S)), 6)
    concrete = np.clip(0.6 + (noise - noise.mean()) * 30, 0.2, 1.0)
    w = np.stack([pavers, rock, concrete, asphalt], -1).astype(np.float32)
    w[asphalt > 0.5] = [0, 0, 0, 1]
    w = w / np.maximum(w.sum(-1, keepdims=True), 1e-6)
    Image.fromarray(np.round(w * 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 's01_splat.png'))

    road3 = [round(v, 2) for p in line for v in (float(p[0]), LAND, float(p[1]))]
    j = {'stage': 1, 'chapter': 'I - The Gulf', 'region': 'Kuwait City', 'title': 'Gulf Road Shakedown', 'biome': 'coast',
         'timeOfDay': 'day', 'experience': 'promenade grid, corniche S-curves, roundabout clash', 'heightMetres': HMAX, 'res': R,
         'layers': ['Pavers_Limestone', 'Rock_Limestone', 'Concrete', 'Asphalt'], 'closedLoop': False, 'width': WIDTH,
         'road': road3, 'start': [float(line[3][0]), LAND, float(line[3][1])], 'props': props(line), 'water': 1.6}
    json.dump(j, open(os.path.join(OUT, 's01.json'), 'w'), ensure_ascii=False, separators=(',', ':'))
    seg = np.hypot(*np.diff(line, axis=0).T)
    # tightest bend, for the record
    hd = np.unwrap(np.arctan2(np.diff(line[:, 1]), np.diff(line[:, 0])))
    curv = np.abs(np.diff(hd)) / np.maximum(seg[1:], 0.1)
    print(f'road {seg.sum():.0f} m, {len(line)} points, tightest radius {1 / max(curv.max(), 1e-6):.0f} m, {len(j["props"])} props')


if __name__ == '__main__':
    main()

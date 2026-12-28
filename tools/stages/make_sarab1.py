"""SARAB world 1, Cloud Dunes (stage 37): golden dune islands floating over a sea of cloud, a glowing road that
winds through the dunes of the main island and leaps out on rainbow bridges to two smaller islands and back.

The whole stage is still one of our ordinary stage packs (heightmap + splat + road + props): the islands are plateaus in
the heightmap with sheer cliffs down to a floor far below, which StageWorld.Sarab hides under the cloud sea. Where the
road leaves an island it runs on as a bridge (road higher than the ground under it); StageWorld.Sarab paints those
stretches as rainbows and gives them low rails.

    python3 tools/stages/make_sarab1.py
"""
import json, math, os
import numpy as np
from PIL import Image
from scipy import ndimage

OUT = os.path.join(os.path.dirname(__file__), '../../client/Assets/DriftKuwait/Resources/DriftKuwait/Stages')
R = 513; CELL = 1000.0 / (R - 1)
HMAX = 140.0        # heightmap range in metres
TOP = 100.0         # island tops (dunes ride on this)
FLOOR = 2.0         # the hidden floor under the clouds
WIDTH = 18.0
rng = np.random.default_rng(37)

# islands: centre, radius
ISLANDS = [((400.0, 520.0), 290.0), ((830.0, 300.0), 105.0), ((815.0, 760.0), 95.0)]


def catmull(points, step=4.0, closed=False):
    pts = [np.array(q, float) for q in points]
    if closed:
        p = [pts[-1]] + pts + [pts[0], pts[1]]
    else:
        p = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    for i in range(1, len(p) - 2):
        p0, p1, p2, p3 = p[i - 1], p[i], p[i + 1], p[i + 2]
        n = max(2, int(np.linalg.norm(p2 - p1) / step))
        for k in range(n):
            t = k / n; t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    if closed: out.append(out[0].copy())
    return np.array(out)


def island_mask(gx, gz):
    """0..1 how far inside an island each point is (1 = well inside, 0 = over the void), with a wavy coastline."""
    m = np.zeros_like(gx)
    ang = np.arctan2
    for (cx, cz), r in ISLANDS:
        a = ang(gz - cz, gx - cx)
        wob = 1 + 0.08 * np.sin(3 * a + cx) + 0.05 * np.sin(7 * a + cz) + 0.03 * np.sin(13 * a)
        d = np.hypot(gx - cx, gz - cz) / (r * wob)
        m = np.maximum(m, np.clip((1.0 - d) / 0.07, 0, 1))
    return m


def dunes(gx, gz):
    """Wind-shaped dune ridges, a few metres high."""
    return (3.2 * np.sin(gx / 37.0 + 0.6 * np.sin(gz / 53.0)) * np.sin(gz / 61.0 + 0.3)
            + 1.8 * np.sin((gx + gz) / 23.0) * np.cos((gx - gz) / 41.0) + 2.5)


def road():
    # a closed course: dune S-curves on the main island, out east over a rainbow to the south-east island, round it,
    # a rainbow north to the north-east island, round it, a long rainbow home, back through the dunes to the start
    ctrl = [(170, 470), (230, 380), (330, 340), (420, 400), (500, 330), (600, 300),   # dunes, then the east cliff
            (700, 290), (780, 250), (870, 255), (905, 320), (875, 390), (815, 425),    # bridge 1, round island SE
            (800, 480), (805, 590), (825, 685), (885, 740), (865, 825), (790, 845),    # bridge 2 north, round island NE
            (735, 795), (650, 745), (565, 705), (480, 650), (400, 690), (300, 640),    # bridge 3 home, dunes
            (220, 600), (160, 540)]
    return catmull(ctrl, 4.0, closed=True)


def main():
    line = road()
    gx, gz = np.meshgrid(np.arange(R) * CELL, np.arange(R) * CELL)
    mask = island_mask(gx, gz)
    top = TOP + dunes(gx, gz)

    # the road's own height: on an island follow the (smoothed) dunes; over the void bridge between the island edges
    # with a gentle arch. Island-ness of each road point:
    def mask_at(x, z):
        return island_mask(np.array([[x]]), np.array([[z]]))[0, 0]
    seg = np.hypot(*np.diff(line, axis=0).T); along = np.concatenate([[0], np.cumsum(seg)])
    on = np.array([mask_at(x, z) > 0.98 for x, z in line])
    base = np.array([TOP + dunes(np.array(x), np.array(z)) for x, z in line], float)
    base = ndimage.uniform_filter1d(base, 41, mode='wrap')
    y = base.copy()
    i = 0; n = len(line)
    while i < n:
        if on[i]: i += 1; continue
        j = i
        while j < n and not on[j]: j += 1
        a, b = max(i - 1, 0), min(j, n - 1)
        L = along[b] - along[a]
        for k in range(a, b + 1):
            t = (along[k] - along[a]) / max(L, 1)
            y[k] = base[a] * (1 - t) + base[b] * t + 14.0 * math.sin(math.pi * t)   # the rainbow's arch
        i = j
    # grade limit 14%
    for _ in range(40):
        g = np.diff(y) / np.maximum(seg, 0.1)
        if np.abs(g).max() <= 0.14: break
        y = ndimage.uniform_filter1d(y, 9, mode='wrap')

    # heights: island plateaus with sheer cliffs, the road's corridor levelled to the road
    h = FLOOR + (top - FLOOR) * np.clip(mask * 1.0, 0, 1) ** 0.35
    # carve the corridor: nearest road point's height wherever we are within 14 m on an island
    from scipy.spatial import cKDTree
    tree = cKDTree(line)
    dd, ii = tree.query(np.stack([gx.ravel(), gz.ravel()], -1))
    dd = dd.reshape(gx.shape); ii = ii.reshape(gx.shape)
    ry = y[ii]
    blend = np.clip(1 - (dd - WIDTH / 2) / 14.0, 0, 1) * (mask > 0.98)
    h = h * (1 - blend) + (ry - 0.05) * blend
    np.clip(np.round(h / HMAX * 65535), 0, 65535).astype('<u2').tofile(os.path.join(OUT, 's37_h.bytes'))

    # ground layers: golden sand on top, red-banded rock on the cliffs, rose sand in the hollows, the road
    S = 512
    sx, sz = np.meshgrid((np.arange(S) + 0.5) * 1000.0 / S, (np.arange(S) + 0.5) * 1000.0 / S)
    sm = island_mask(sx, sz)
    sd, _ = tree.query(np.stack([sx.ravel(), sz.ravel()], -1)); sd = sd.reshape(sx.shape)
    sand = np.clip(sm * 1.4 - 0.3, 0, 1)
    rock = np.clip(1 - sm * 1.6, 0, 1)
    rose = np.clip((np.sin(sx / 29.0) * np.cos(sz / 33.0) + 0.3), 0, 1) * sand
    asphalt = np.clip(1 - (sd - WIDTH / 2) / 1.5, 0, 1) * (sm > 0.5)
    w = np.stack([sand, rock, rose, asphalt], -1).astype(np.float32)
    w[asphalt > 0.5] = [0, 0, 0, 1]
    w = w / np.maximum(w.sum(-1, keepdims=True), 1e-6)
    Image.fromarray(np.round(w * 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 's37_splat.png'))

    # props: palms in groves on the dunes, festival tents (the crowd's camp) near the start, a grandstand at the start
    props = []
    def ok(x, z, need):
        d, _ = tree.query([x, z])
        return d > need and mask_at(x, z) > 0.99
    def ground(x, z):
        return float(TOP + dunes(np.array(x), np.array(z)))
    for k in range(260):
        (cx, cz), r = ISLANDS[0] if k < 190 else ISLANDS[1 + k % 2]
        a = rng.uniform(0, 2 * math.pi); rr = r * math.sqrt(rng.uniform(0.02, 0.85))
        x, z = cx + rr * math.cos(a), cz + rr * math.sin(a)
        if ok(x, z, WIDTH / 2 + 5):
            props.append({'t': 'Palm', 'x': round(x, 2), 'y': round(ground(x, z), 2), 'z': round(z, 2), 'yaw': 0.0, 'w': 1.0, 'd': 1.0, 'h': round(rng.uniform(7, 12), 2)})
    p0, p1 = line[6], line[14]
    f = (p1 - p0) / np.linalg.norm(p1 - p0); r_ = np.array([f[1], -f[0]])
    for k, off in enumerate((-30, -10, 10)):
        q = p0 + f * (off + 20) + r_ * 22
        yaw = math.degrees(math.atan2(r_[0], r_[1]))
        props.append({'t': 'Grandstand', 'x': round(float(q[0]), 2), 'y': round(ground(*q), 2), 'z': round(float(q[1]), 2), 'yaw': round(yaw, 1), 'w': 18.0, 'd': 8.0, 'h': 5.0})
    for k in range(10):
        a = rng.uniform(0, 2 * math.pi); x, z = 250 + 60 * math.cos(a), 470 + 60 * math.sin(a)
        if ok(x, z, WIDTH / 2 + 10):
            props.append({'t': 'Festival_Tent', 'x': round(x, 2), 'y': round(ground(x, z), 2), 'z': round(z, 2), 'yaw': round(rng.uniform(0, 360), 1), 'w': 8.0, 'd': 8.0, 'h': 4.0})

    road3 = [round(v, 2) for p, yy in zip(line, y) for v in (float(p[0]), float(yy), float(p[1]))]
    j = {'stage': 37, 'chapter': 'IV - Sarab', 'region': 'Sarab', 'title': 'Cloud Dunes', 'biome': 'sarab',
         'timeOfDay': 'dream', 'experience': 'dune islands over a sea of cloud, rainbow bridges, waterfalls', 'heightMetres': HMAX, 'res': R,
         'layers': ['Sand', 'Rock_Sandstone', 'Sand_Red', 'Asphalt'], 'closedLoop': True, 'width': WIDTH,
         'road': road3, 'start': [float(line[3][0]), float(y[3]), float(line[3][1])], 'props': props}
    json.dump(j, open(os.path.join(OUT, 's37.json'), 'w'), ensure_ascii=False, separators=(',', ':'))
    hd = np.unwrap(np.arctan2(np.diff(line[:, 1]), np.diff(line[:, 0])))
    curv = np.abs(np.diff(hd)) / np.maximum(seg[1:], 0.1)
    bridges = sum(1 for k in range(1, n) if on[k - 1] and not on[k])
    k = int(np.argmax(curv)); print('tightest at', line[k + 1].round())
    print(f'road {seg.sum():.0f} m, {n} points, tightest radius {1 / max(curv.max(), 1e-6):.0f} m, max grade {np.abs(np.diff(y) / np.maximum(seg, .1)).max():.2f}, '
          f'{bridges} bridges, {(~on).sum() * 4:.0f} m of bridge, {len(props)} props, road y {y.min():.0f}..{y.max():.0f}')


if __name__ == '__main__':
    main()

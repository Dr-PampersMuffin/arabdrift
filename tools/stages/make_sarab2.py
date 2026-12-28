"""SARAB world 2, the Glass Sea (stage 38): a mirror-calm sea you race and drift on, a glowing lane loop past
coral-stone arches, a sail-shaped lighthouse and small palm islands; water pours from islands floating overhead.

The sea itself is drivable (StageWorld.Sarab lays a solid surface at sea level); the stage pack's road is the racing
line the rivals follow, drawn on the water as glowing edges and buoys.

    python3 tools/stages/make_sarab2.py
"""
import json, math, os
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from make_sarab1 import catmull, OUT

R = 513; CELL = 1000.0 / (R - 1)
HMAX = 40.0
SEA = 3.0
WIDTH = 22.0
rng = np.random.default_rng(38)
ISLES = [((140, 170), 55), ((860, 140), 45), ((880, 870), 60), ((130, 860), 50), ((500, 500), 70), ((520, 930), 35)]


def road():
    ctrl = [(250, 300), (420, 210), (620, 230), (780, 320), (860, 470), (820, 640), (700, 760),
            (540, 800), (380, 770), (260, 690), (215, 570), (290, 470), (240, 370)]
    return catmull(ctrl, 4.0, closed=True)


def main():
    line = road()
    gx, gz = np.meshgrid(np.arange(R) * CELL, np.arange(R) * CELL)
    h = np.full((R, R), 0.5, np.float32)          # the sea floor, hidden under the glass water
    for (cx, cz), r in ISLES:
        d = np.hypot(gx - cx, gz - cz) / r
        h = np.maximum(h, (SEA + 9.0) * np.clip(1 - d ** 2, 0, 1) ** 0.5 + (np.clip(1 - d, 0, 1) > 0) * 0.5)
    tree = cKDTree(line)
    dd, _ = tree.query(np.stack([gx.ravel(), gz.ravel()], -1)); dd = dd.reshape(gx.shape)
    h = np.where(dd < WIDTH / 2 + 30, np.minimum(h, 0.5), h)   # no island in the racing lane
    np.clip(np.round(h / HMAX * 65535), 0, 65535).astype('<u2').tofile(os.path.join(OUT, 's38_h.bytes'))
    S = 512
    sx, sz = np.meshgrid((np.arange(S) + 0.5) * 1000.0 / S, (np.arange(S) + 0.5) * 1000.0 / S)
    isl = np.zeros_like(sx)
    for (cx, cz), r in ISLES: isl = np.maximum(isl, np.clip(1 - np.hypot(sx - cx, sz - cz) / r, 0, 1))
    sand = np.clip(isl * 4, 0, 1); rock = 1 - sand
    w = np.stack([sand, rock, sand * 0, sand * 0], -1).astype(np.float32)
    w = w / np.maximum(w.sum(-1, keepdims=True), 1e-6)
    Image.fromarray(np.round(w * 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 's38_splat.png'))
    props = []
    for (cx, cz), r in ISLES:
        if math.hypot(cx - 500, cz - 500) < 5: continue
        for k in range(int(r / 6)):
            a = rng.uniform(0, 2 * math.pi); rr = r * math.sqrt(rng.uniform(0, 0.45))
            x, z = cx + rr * math.cos(a), cz + rr * math.sin(a)
            gy = (SEA + 9.0) * max(0, 1 - (rr / r) ** 2) ** 0.5
            props.append({'t': 'Palm', 'x': round(x, 2), 'y': round(gy, 2), 'z': round(z, 2), 'yaw': 0.0, 'w': 1.0, 'd': 1.0, 'h': round(rng.uniform(7, 11), 2)})
    road3 = [round(v, 2) for p in line for v in (float(p[0]), SEA + 0.02, float(p[1]))]
    j = {'stage': 38, 'chapter': 'IV - Sarab', 'region': 'Sarab', 'title': 'Glass Sea', 'biome': 'sarab',
         'timeOfDay': 'dream', 'experience': 'race and drift on a mirror sea, coral arches, a sail lighthouse, sky waterfalls', 'heightMetres': HMAX, 'res': R,
         'layers': ['Sand', 'Rock_Sandstone', 'Sand_Red', 'Asphalt'], 'closedLoop': True, 'width': WIDTH,
         'road': road3, 'start': [float(line[3][0]), SEA + 0.02, float(line[3][1])], 'props': props}
    json.dump(j, open(os.path.join(OUT, 's38.json'), 'w'), ensure_ascii=False, separators=(',', ':'))
    seg = np.hypot(*np.diff(line, axis=0).T)
    hd = np.unwrap(np.arctan2(np.diff(line[:, 1]), np.diff(line[:, 0])))
    curv = np.abs(np.diff(hd)) / np.maximum(seg[1:], 0.1)
    print(f'road {seg.sum():.0f} m, tightest radius {1 / max(curv.max(), 1e-6):.0f} m, {len(props)} props')


if __name__ == '__main__':
    main()

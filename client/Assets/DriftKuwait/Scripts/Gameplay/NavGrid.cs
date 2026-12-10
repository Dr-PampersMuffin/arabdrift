using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Road routing for the guide: every drivable road in the world (Salwa's streets, the corniche, the suburb, the farm
    /// tracks, the desert highway) painted onto a 5 m grid once, then A* along the roads from the car to wherever the
    /// player is heading. The result is the line on the minimap and the turn the big arrow points at.
    public static class NavGrid
    {
        const float Cell = 5f, X0 = -2500f, Z0 = -1800f, X1 = 2700f, Z1 = 1700f;
        static readonly int W = Mathf.CeilToInt((X1 - X0) / Cell), H = Mathf.CeilToInt((Z1 - Z0) / Cell);
        static bool[] road;
        static bool built;

        public static void Invalidate() { built = false; road = null; }

        static void Build()
        {
            road = new bool[W * H];
            foreach (var r in SalwaBlockBuilder.RoadRects) Rect(r.x, r.y, r.z, r.w);
            foreach (var r in SuburbBuilder.Roads) Rect(r.x, r.y, r.z, r.w);
            // the corniche: the highway north, the Gulf Road, the road to the towers and their car park
            Rect(-10f, 10f, 430f, 1160f);
            Rect(-17f, 17f, 1136f, 1164f);
            Line(CornicheBuilder.GulfRoad, 17f, false);
            Rect(233f, 247f, 1160f, 1395f);
            Rect(205f, 275f, 1387f, 1423f);
            // the farms: the country road and the gravel tracks
            Rect(-1290f, -425f, -7f, 7f);
            foreach (var (a, b) in FarmsBuilder.TrackSegs) Line(new List<Vector3> { a, b }, 11f, false);
            Line(FarmsBuilder.Loop, 11f, true);
            // the desert highway
            Line(DesertBuilder.Route, 12f, false);
            built = true;
        }

        static void Rect(float x0, float x1, float z0, float z1)
        {
            int i0 = Ix(Mathf.Min(x0, x1)), i1 = Ix(Mathf.Max(x0, x1)), j0 = Iz(Mathf.Min(z0, z1)), j1 = Iz(Mathf.Max(z0, z1));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) Set(i, j);
        }

        static void Line(List<Vector3> pts, float width, bool closed)
        {
            if (pts == null || pts.Count < 2) return;
            int n = closed ? pts.Count : pts.Count - 1;
            int rad = Mathf.Max(1, Mathf.RoundToInt(width * 0.5f / Cell));
            for (int k = 0; k < n; k++)
            {
                Vector3 a = pts[k], b = pts[(k + 1) % pts.Count];
                float len = Vector3.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / (Cell * 0.5f)));
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = Vector3.Lerp(a, b, s / (float)steps);
                    int ci = Ix(p.x), cj = Iz(p.z);
                    for (int dj = -rad; dj <= rad; dj++) for (int di = -rad; di <= rad; di++)
                        if (di * di + dj * dj <= rad * rad + 1) Set(ci + di, cj + dj);
                }
            }
        }

        static int Ix(float x) => Mathf.Clamp(Mathf.FloorToInt((x - X0) / Cell), 0, W - 1);
        static int Iz(float z) => Mathf.Clamp(Mathf.FloorToInt((z - Z0) / Cell), 0, H - 1);
        static void Set(int i, int j) { if (i >= 0 && j >= 0 && i < W && j < H) road[j * W + i] = true; }
        static bool Road(int i, int j) => i >= 0 && j >= 0 && i < W && j < H && road[j * W + i];
        static Vector3 Centre(int idx) => new Vector3(X0 + (idx % W + 0.5f) * Cell, 0f, Z0 + (idx / W + 0.5f) * Cell);

        /// Nearest road cell within `maxCells` of a point (-1 if none).
        static int Nearest(Vector3 p, int maxCells)
        {
            int ci = Ix(p.x), cj = Iz(p.z);
            if (Road(ci, cj)) return cj * W + ci;
            for (int r = 1; r <= maxCells; r++)
            {
                int best = -1; float bd = float.MaxValue;
                for (int dj = -r; dj <= r; dj++)
                    for (int di = -r; di <= r; di++)
                    {
                        if (Mathf.Abs(di) != r && Mathf.Abs(dj) != r) continue;
                        int i = ci + di, j = cj + dj;
                        if (!Road(i, j)) continue;
                        float d = di * di + dj * dj;
                        if (d < bd) { bd = d; best = j * W + i; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }

        // reusable A* buffers
        static float[] g; static int[] from; static int[] stamp; static int stampNow;
        static readonly List<(float f, int idx)> heap = new List<(float, int)>();

        /// A road route from `a` to `b` as world points (a first, b last), or null when no road joins them.
        public static List<Vector3> Route(Vector3 a, Vector3 b)
        {
            if (!built) Build();
            int s = Nearest(a, 40), t = Nearest(b, 40);
            if (s < 0 || t < 0) return null;
            if (g == null) { g = new float[W * H]; from = new int[W * H]; stamp = new int[W * H]; }
            stampNow++;
            heap.Clear();
            int ti = t % W, tj = t / W;
            float Hc(int idx) { int di = Mathf.Abs(idx % W - ti), dj = Mathf.Abs(idx / W - tj); return (Mathf.Max(di, dj) + 0.414f * Mathf.Min(di, dj)) * 1.02f; }
            stamp[s] = stampNow; g[s] = 0f; from[s] = -1;
            Push(Hc(s), s);
            int expanded = 0;
            while (heap.Count > 0)
            {
                var (f, cur) = Pop();
                if (cur == t) break;
                if (++expanded > 120000) return null;   // a safety limit (a phone frame budget)
                int ci = cur % W, cj = cur / W;
                float gc = g[cur];
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        if (di == 0 && dj == 0) continue;
                        int ni = ci + di, nj = cj + dj;
                        if (!Road(ni, nj)) continue;
                        if (di != 0 && dj != 0 && (!Road(ci + di, cj) || !Road(ci, cj + dj))) continue;   // no corner cutting
                        int n = nj * W + ni;
                        float ng = gc + (di != 0 && dj != 0 ? 1.414f : 1f);
                        if (stamp[n] == stampNow && ng >= g[n]) continue;
                        stamp[n] = stampNow; g[n] = ng; from[n] = cur;
                        Push(ng + Hc(n), n);
                    }
            }
            if (stamp[t] != stampNow) return null;
            var cells = new List<int>();
            for (int c = t; c >= 0; c = from[c]) cells.Add(c);
            cells.Reverse();
            // keep the turns, thin the straights
            var pts = new List<Vector3> { new Vector3(a.x, 0f, a.z) };
            Vector2Int lastDir = Vector2Int.zero;
            for (int k = 1; k < cells.Count; k++)
            {
                var d = new Vector2Int(cells[k] % W - cells[k - 1] % W, cells[k] / W - cells[k - 1] / W);
                if (d != lastDir || k % 6 == 0) pts.Add(Centre(cells[k - 1]));
                lastDir = d;
            }
            pts.Add(Centre(t));
            pts.Add(new Vector3(b.x, 0f, b.z));
            return pts;
        }

        static void Push(float f, int idx)
        {
            heap.Add((f, idx));
            int i = heap.Count - 1;
            while (i > 0) { int p = (i - 1) / 2; if (heap[p].f <= heap[i].f) break; (heap[p], heap[i]) = (heap[i], heap[p]); i = p; }
        }

        static (float, int) Pop()
        {
            var top = heap[0];
            heap[0] = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < heap.Count && heap[l].f < heap[m].f) m = l;
                if (r < heap.Count && heap[r].f < heap[m].f) m = r;
                if (m == i) break;
                (heap[m], heap[i]) = (heap[i], heap[m]); i = m;
            }
            return top;
        }

        public static float Length(List<Vector3> p) { float L = 0f; for (int i = 1; i < p.Count; i++) L += Vector3.Distance(p[i - 1], p[i]); return L; }
    }
}

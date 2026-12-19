using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// One of Dr Z's 36 stage files, packed by tools/stages/pack_stages.py: the 1 km square of ground (heightmap and
    /// layer weights), the road's centre line, the start, and the props. Positions are metres in the stage's own square
    /// (x and z from 0 to 1000), which is where the stage is built in the world.
    [System.Serializable]
    public class StagePack
    {
        public int stage, res;
        public string chapter, region, title, biome, timeOfDay, experience;
        public float heightMetres, width, water;
        public string[] layers;
        public bool closedLoop;
        public float[] road, start;
        public PropDef[] props;

        [System.NonSerialized] public List<Vector3> Road;
        [System.NonSerialized] float[] cum;   // distance along the road at each point

        public float Length => cum != null && cum.Length > 0 ? cum[cum.Length - 1] : 0f;
        public Vector3 Start => start != null && start.Length >= 3 ? new Vector3(start[0], start[1], start[2]) : Road[0];

        public static StagePack Load(int n)
        {
            var ta = Resources.Load<TextAsset>($"DriftKuwait/Stages/s{n:00}");
            if (ta == null) { Debug.LogWarning("[Stage] no pack for stage " + n); return null; }
            var p = JsonUtility.FromJson<StagePack>(ta.text);
            p.Init();
            return p;
        }

        public float[,] Heights()
        {
            var ta = Resources.Load<TextAsset>($"DriftKuwait/Stages/s{stage:00}_h");
            int n = res > 0 ? res : 513;
            var h = new float[n, n];
            if (ta == null) return h;
            var b = ta.bytes;
            for (int z = 0, i = 0; z < n; z++)
                for (int x = 0; x < n; x++, i += 2)
                    if (i + 1 < b.Length) h[z, x] = (b[i] | (b[i + 1] << 8)) / 65535f;
            return h;
        }

        void Init()
        {
            Road = new List<Vector3>();
            if (road != null)
                for (int i = 0; i + 2 < road.Length; i += 3) Road.Add(new Vector3(road[i], road[i + 1], road[i + 2]));
            if (closedLoop && Road.Count > 2 && (Road[0] - Road[Road.Count - 1]).sqrMagnitude > 0.01f) Road.Add(Road[0]);
            cum = new float[Road.Count];
            for (int i = 1; i < Road.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(Road[i - 1], Road[i]);
            if (props == null) props = new PropDef[0];
            if (width <= 0f) width = 12f;
        }

        /// The point and heading at a distance along the road (wraps on a closed loop, clamps on a point-to-point).
        public Vector3 PointAt(float d) { Locate(d, out var p, out _); return p; }
        public Vector3 DirAt(float d) { Locate(d, out _, out var f); return f; }

        public void Locate(float d, out Vector3 pos, out Vector3 fwd)
        {
            int n = Road.Count;
            if (n < 2) { pos = n == 1 ? Road[0] : Vector3.zero; fwd = Vector3.forward; return; }
            float L = Length;
            if (closedLoop) { d %= L; if (d < 0f) d += L; } else d = Mathf.Clamp(d, 0f, L);
            int lo = 0, hi = n - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (cum[m] <= d) lo = m; else hi = m; }
            float seg = Mathf.Max(0.001f, cum[hi] - cum[lo]);
            pos = Vector3.Lerp(Road[lo], Road[hi], (d - cum[lo]) / seg);
            fwd = Road[hi] - Road[lo]; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector3.forward;
        }

        /// Where a position is relative to the road: the distance along it, the signed distance off the centre line
        /// (right is positive), and the nearest point's index. 'hint' (the last index) keeps it fast and stops a looped
        /// road from jumping across itself.
        public float Project(Vector3 p, ref int hint, out float lateral)
        {
            int n = Road.Count;
            lateral = 0f;
            if (n < 2) return 0f;
            int best = Mathf.Clamp(hint, 0, n - 2);
            float bestD = float.MaxValue;
            int from = hint < 0 ? 0 : Mathf.Max(0, hint - 40), to = hint < 0 ? n - 2 : Mathf.Min(n - 2, hint + 40);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = from; i <= to; i++)
                {
                    Vector3 a = Road[i], b = Road[i + 1];
                    Vector3 ab = b - a; ab.y = 0f;
                    Vector3 ap = p - a; ap.y = 0f;
                    float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                    float dd = (ap - ab * t).sqrMagnitude;
                    if (dd < bestD) { bestD = dd; best = i; }
                }
                if (bestD < 64f || hint < 0) break;   // on the road near the hint; else search the whole road once (a parallel straight within reach must never win)
                from = 0; to = n - 2;
            }
            hint = best;
            Vector3 A = Road[best], B = Road[best + 1];
            Vector3 AB = B - A; AB.y = 0f;
            Vector3 AP = p - A; AP.y = 0f;
            float tt = Mathf.Clamp01(Vector3.Dot(AP, AB) / Mathf.Max(1e-4f, AB.sqrMagnitude));
            Vector3 right = Vector3.Cross(Vector3.up, AB.normalized);
            lateral = Vector3.Dot(AP - AB * tt, right);
            return cum[best] + Mathf.Sqrt(AB.sqrMagnitude) * tt;
        }

        /// The road from 'from' to 'to' metres as a list of points (for an AI driver's route).
        public List<Vector3> Route(float from = 0f, float to = -1f, float step = 4f)
        {
            if (to < 0f) to = Length;
            var l = new List<Vector3>();
            for (float d = from; d <= to; d += step) l.Add(PointAt(d));
            return l;
        }

        /// A looped route: 'laps' times round from the start (for circuits and tandem passes).
        public List<Vector3> Laps(int laps, float step = 4f)
        {
            var l = new List<Vector3>();
            for (float d = 0f; d <= Length * laps; d += step) l.Add(PointAt(d));
            return l;
        }

        public bool IsTarmac => layers != null && layers.Length > 3 && (layers[3].StartsWith("Asphalt") || layers[3] == "Concrete" || layers[3].StartsWith("Pavers"));
    }

    [System.Serializable]
    public class PropDef
    {
        public string t;
        public float x, y, z, yaw, w, d, h;
        public Vector3 Pos => new Vector3(x, y, z);
    }
}

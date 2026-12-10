using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Race lines through the maps, as centre-line points about 6 m apart (what RivalRacer and the race HUD follow).
    public static class RaceRoutes
    {
        public static List<Vector3> Get(string id)
        {
            switch (id)
            {
                case "gulf_east":   // from the junction east, past the towers' turn, to the end of the Gulf Road
                {
                    var g = CornicheBuilder.GulfRoad; var r = new List<Vector3>();
                    for (int i = 0; i < g.Count; i++) if (g[i].x >= -4f) r.Add(g[i]);
                    return r;
                }
                case "gulf_full": return new List<Vector3>(CornicheBuilder.GulfRoad);
                case "desert": return new List<Vector3>(DesertBuilder.Route);
                case "suburb_loop":
                {
                    Vector3 C = SuburbBuilder.Centre; float h = 300f;
                    return Poly(true, C + new Vector3(-h, 0f, 20f), C + new Vector3(-h, 0f, h), C + new Vector3(h, 0f, h), C + new Vector3(h, 0f, -h), C + new Vector3(-h, 0f, -h));
                }
                case "farms_loop":
                {
                    // start on the east side just south of the gate, run anticlockwise round the loop
                    var L = FarmsBuilder.Loop; if (L.Count == 0) return null;
                    Vector3 start = FarmsBuilder.Centre + new Vector3(330f, 0f, -60f);
                    int k = 0; float bd = float.MaxValue;
                    for (int i = 0; i < L.Count; i++) { float d = (L[i] - start).sqrMagnitude; if (d < bd) { bd = d; k = i; } }
                    var r = new List<Vector3>();
                    for (int i = 0; i <= L.Count; i++) r.Add(L[(k + i) % L.Count]);
                    return r;
                }
            }
            return null;
        }

        /// A polyline through corners, resampled every ~6 m (closed: back to the first corner).
        static List<Vector3> Poly(bool closed, params Vector3[] c)
        {
            var r = new List<Vector3>();
            int n = closed ? c.Length : c.Length - 1;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = c[i], b = c[(i + 1) % c.Length];
                int s = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 6f));
                for (int k = 0; k < s; k++) r.Add(Vector3.Lerp(a, b, k / (float)s));
            }
            r.Add(closed ? c[0] : c[c.Length - 1]);
            return r;
        }

        /// The route repeated for a number of laps (a circuit is one long line to the race code).
        public static List<Vector3> Laps(List<Vector3> loop, int laps)
        {
            if (loop == null || laps <= 1) return loop;
            var r = new List<Vector3>();
            for (int l = 0; l < laps; l++) for (int i = l == 0 ? 0 : 1; i < loop.Count; i++) r.Add(loop[i]);
            return r;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// المزارع (Wafra / Abdali style), west of Salwa: the cross street runs on as a country road to a farm district laid
    /// out on gravel tracks. Mud-brick walled plots with date-palm groves, white plastic greenhouse tunnels, sheep pens,
    /// camels wandering, farmhouses with water tanks on stilts. Loose gravel: rally-style drifting.
    public static class FarmsBuilder
    {
        public static Vector3 Gate => new Vector3(-1280f, 0f, 0f);           // where the asphalt ends and the farms begin
        public static Vector3 Centre => new Vector3(-1700f, 0f, 0f);
        public static readonly List<Vector3> Loop = new List<Vector3>();      // the gravel loop round the farms (closed)
        public static readonly List<(Vector3 a, Vector3 b)> TrackSegs = new List<(Vector3, Vector3)>();   // every gravel track, for routing
        const float TrackW = 11f;

        static MeshKit trunk, frond, coll, dates, mud, white, tunnel, gravel, wool, dark, paint, steel;

        public static void Build(Transform parent)
        {
            var root = new GameObject("Farms").transform;
            root.SetParent(parent, false);
            Random.State saved = Random.state; Random.InitState(1983);
            trunk = new MeshKit(); frond = new MeshKit(); coll = new MeshKit(); dates = new MeshKit(); mud = new MeshKit(); white = new MeshKit();
            tunnel = new MeshKit(); gravel = new MeshKit(); wool = new MeshKit(); dark = new MeshKit(); paint = new MeshKit(); steel = new MeshKit();

            // farm soil west of the Salwa ground
            var g = new MeshKit();
            g.Box(new Vector3(-1900f, -0.1f, 0f), new Vector3(1400f, 0.2f, 1600f));
            var go = g.ToObject("F_Ground", root, Mat.Textured("M_FarmSoil", TextureKit.Sand, new Color(0.78f, 0.66f, 0.50f), 0.08f, new Vector2(0.1f, 0.1f)));
            go.AddComponent<BoxCollider>();
            var st = go.AddComponent<SurfaceType>(); st.id = "sand"; st.grip = 0.6f;

            CountryRoad(root);
            Tracks();
            Plots(root);

            trunk.ToObject("F_PalmTrunks", root, SalwaBlockBuilder.PalmTrunkMat());
            frond.ToObject("F_PalmFronds", root, SalwaBlockBuilder.PalmFrondMat());
            dates.ToObject("F_Dates", root, Mat.Paint("M_Dates", new Color(0.55f, 0.30f, 0.08f), 0.3f));
            mud.ToObject("F_MudWalls", root, Mat.Textured("M_MudBrick", TextureKit.Plaster, new Color(0.74f, 0.58f, 0.42f), 0.08f, new Vector2(0.3f, 0.3f)));
            white.ToObject("F_White", root, Mat.Textured("M_FarmPlaster", TextureKit.Plaster, new Color(0.93f, 0.91f, 0.86f), 0.15f, new Vector2(0.4f, 0.4f)));
            tunnel.ToObject("F_Greenhouses", root, Mat.Paint("M_GreenhouseFilm", new Color(0.92f, 0.94f, 0.92f), 0.6f));
            wool.ToObject("F_Sheep", root, Mat.Paint("M_Wool", new Color(0.9f, 0.87f, 0.8f), 0.05f));
            dark.ToObject("F_Dark", root, Mat.Paint("M_FarmDark", new Color(0.18f, 0.15f, 0.12f), 0.2f));
            steel.ToObject("F_Steel", root, Mat.Paint("M_FarmSteel", new Color(0.62f, 0.63f, 0.62f), 0.5f, 0.6f));
            var gr = gravel.ToObject("F_Gravel", root, Mat.Textured("M_Gravel", TextureKit.Sand, new Color(0.66f, 0.62f, 0.56f), 0.05f, new Vector2(0.2f, 0.2f)));
            var gmc = gr.AddComponent<MeshCollider>(); gmc.sharedMesh = gr.GetComponent<MeshFilter>().sharedMesh;
            var gst = gr.AddComponent<SurfaceType>(); gst.id = "sand"; gst.grip = 0.72f;   // loose gravel: slides, but holds better than sand
            paint.ToObject("F_RoadPaint", root, Mat.Paint("M_RoadPaint", new Color(0.92f, 0.92f, 0.88f), 0.45f));
            var c = new GameObject("F_Colliders"); c.transform.SetParent(root, false);
            c.AddComponent<MeshCollider>().sharedMesh = coll.ToMesh("F_Colliders");
            c.AddComponent<SurfaceType>();

            // camels wander the open ground between the plots
            for (int i = 0; i < 5; i++)
                Animal.Camel(Centre + new Vector3(Random.Range(-60f, 60f), 0f, Random.Range(-250f, -200f)), root, Random.Range(0.9f, 1.1f), i % 3 == 0);
            Random.state = saved;
        }

        // ------------------------------------------------------------------ asphalt from Salwa's cross street
        static void CountryRoad(Transform root)
        {
            float x0 = -430f, x1 = Gate.x;
            var k = new MeshKit();
            k.Box(new Vector3((x0 + x1) * 0.5f, -0.03f, 0f), new Vector3(x0 - x1, 0.1f, 12f), Quaternion.identity, true);
            var go = k.ToObject("F_CountryRoad", root, Mat.Textured("M_DesertAsphalt", TextureKit.Asphalt, new Color(0.72f, 0.72f, 0.74f), 0.16f, new Vector2(0.125f, 0.125f)));
            go.AddComponent<BoxCollider>(); go.AddComponent<SurfaceType>();
            for (float x = x1; x < x0; x += 9f) paint.Box(new Vector3(x + 1.5f, 0.025f, 0f), new Vector3(3f, 0.01f, 0.14f));
            // power poles along the north side, like the desert highway
            for (float x = x1 + 10f; x < x0 - 20f; x += 54f)
            {
                dark.Box(new Vector3(x, 5.5f, 16f), new Vector3(0.3f, 11f, 0.3f));
                dark.Box(new Vector3(x, 10.4f, 16f), new Vector3(0.22f, 0.22f, 3.2f));
                coll.Box(new Vector3(x, 2f, 16f), new Vector3(0.45f, 4f, 0.45f));
            }
        }

        // ------------------------------------------------------------------ gravel tracks
        static void Tracks()
        {
            // a loop round the district plus a cross track through the middle
            Vector3 c = Centre;
            float hx = 330f, hz = 280f;
            Vector3[] corners = { c + new Vector3(hx, 0f, -hz), c + new Vector3(hx, 0f, hz), c + new Vector3(-hx, 0f, hz), c + new Vector3(-hx, 0f, -hz) };
            Loop.Clear(); TrackSegs.Clear();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i], b = corners[(i + 1) % 4];
                int n = Mathf.RoundToInt(Vector3.Distance(a, b) / 6f);
                for (int k = 0; k < n; k++) Loop.Add(Vector3.Lerp(a, b, k / (float)n));
                Track(a, b);
            }
            Track(Gate, c + new Vector3(hx, 0f, 0f));                          // from the asphalt in
            Track(c + new Vector3(hx, 0f, 0f), c + new Vector3(-hx, 0f, 0f));  // the middle track
            Track(c + new Vector3(0f, 0f, -hz), c + new Vector3(0f, 0f, hz));
        }

        static void Track(Vector3 a, Vector3 b)
        {
            TrackSegs.Add((a, b));
            Vector3 f = b - a; float len = f.magnitude; f /= len;
            gravel.Box((a + b) * 0.5f + Vector3.up * 0.01f, new Vector3(TrackW, 0.08f, len + TrackW), Quaternion.LookRotation(f), true);
        }

        // ------------------------------------------------------------------ the farm plots
        static void Plots(Transform root)
        {
            Vector3 c = Centre;
            // four big plots between the tracks, each split in two
            float[] xs = { -1f, 1f }, zs = { -1f, 1f };
            int kind = 0;
            foreach (float sx in xs)
                foreach (float sz in zs)
                    for (int half = 0; half < 2; half++)
                    {
                        float w = 120f, d = 230f;
                        Vector3 pc = c + new Vector3(sx * (14f + 18f + w * 0.5f + half * (w + 24f)), 0f, sz * (14f + d * 0.5f + 8f));
                        if (Mathf.Abs(pc.x - c.x) + w * 0.5f > 322f) continue;
                        Plot(pc, w, d, sz > 0f ? 0f : 180f, kind++ % 4);   // gates face the middle track
                    }
        }

        /// One walled farm: a gate facing the middle track, a farmhouse and a water tank, and either a palm grove,
        /// greenhouse tunnels, a sheep pen or a mix.
        static void Plot(Vector3 pc, float w, float d, float yaw, int kind)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(float x, float z) => pc + q * new Vector3(x, 0f, z);
            float wallH = 2.4f, t = 0.5f;
            // walls with a gate gap on the track side (local -z)
            void Wall(Vector3 a, Vector3 b)
            {
                Vector3 f = b - a; float len = f.magnitude;
                if (len < 0.5f) return;
                var r = Quaternion.LookRotation(f / len);
                mud.Box((a + b) * 0.5f + Vector3.up * wallH * 0.5f, new Vector3(t, wallH, len), r, true);
                mud.Box((a + b) * 0.5f + Vector3.up * (wallH + 0.1f), new Vector3(t + 0.15f, 0.2f, len), r, true);
                coll.Box((a + b) * 0.5f + Vector3.up * wallH * 0.5f, new Vector3(t, wallH, len), r);
            }
            float hw = w * 0.5f, hd = d * 0.5f, gate = 7f;
            Wall(P(-hw, -hd), P(-gate, -hd)); Wall(P(gate, -hd), P(hw, -hd));
            Wall(P(hw, -hd), P(hw, hd)); Wall(P(hw, hd), P(-hw, hd)); Wall(P(-hw, hd), P(-hw, -hd));
            steel.Box(P(-gate, -hd) + Vector3.up * 1.6f, new Vector3(0.4f, 3.2f, 0.4f), q, true);
            steel.Box(P(gate, -hd) + Vector3.up * 1.6f, new Vector3(0.4f, 3.2f, 0.4f), q, true);

            // farmhouse and water tank near the gate
            Vector3 h = P(-hw + 18f, -hd + 16f);
            white.Box(h + Vector3.up * 2f, new Vector3(14f, 4f, 9f), q, true);
            white.Box(h + Vector3.up * 4.15f, new Vector3(14.6f, 0.3f, 9.6f), q, true);
            dark.Box(h + q * new Vector3(0f, 1.3f, -4.55f), new Vector3(1.6f, 2.6f, 0.1f), q, true);
            coll.Box(h + Vector3.up * 2f, new Vector3(14f, 4f, 9f), q);
            Vector3 tk = P(-hw + 34f, -hd + 14f);
            foreach (var o in new[] { new Vector3(-1.2f, 0f, -1.2f), new Vector3(1.2f, 0f, -1.2f), new Vector3(-1.2f, 0f, 1.2f), new Vector3(1.2f, 0f, 1.2f) })
                steel.Box(tk + q * o + Vector3.up * 3f, new Vector3(0.2f, 6f, 0.2f), q, true);
            white.Cylinder(tk + Vector3.up * 7.2f, Vector3.up, 1.9f, 2.4f, 14);
            coll.Box(tk + Vector3.up * 2f, new Vector3(3f, 4f, 3f), q);

            switch (kind)
            {
                case 0:   // date palm grove in rows
                case 3:
                    for (float x = -hw + 14f; x < hw - 10f; x += 12f)
                        for (float z = -hd + (kind == 3 ? 110f : 40f); z < hd - 10f; z += 12f)
                            SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, P(x + Random.Range(-1.5f, 1.5f), z + Random.Range(-1.5f, 1.5f)), Random.Range(6f, 9.5f));
                    if (kind == 3) Pen(P(10f, -hd + 60f), q);
                    break;
                case 1:   // greenhouse tunnels
                    for (float x = -hw + 16f; x < hw - 12f; x += 13f) Tunnel(P(x, 20f), q, d - 80f);
                    break;
                case 2:   // sheep and a few palms
                    Pen(P(0f, 20f), q);
                    Pen(P(0f, 75f), q);
                    for (int i = 0; i < 10; i++) SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, P(Random.Range(-hw + 10f, hw - 10f), Random.Range(-hd + 40f, hd - 10f)), Random.Range(6f, 9f));
                    break;
            }
        }

        /// A greenhouse tunnel: white film over hoops, a half-cylinder 9 m wide.
        static void Tunnel(Vector3 c, Quaternion q, float len)
        {
            const int S = 10; float r = 4.2f;
            for (int i = 0; i < S; i++)
            {
                float a0 = Mathf.PI * i / S, a1 = Mathf.PI * (i + 1) / S;
                Vector3 p0 = q * new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0f), p1 = q * new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0f);
                Vector3 L = q * Vector3.forward * (len * 0.5f);
                tunnel.Quad(c + p0 - L, c + p0 + L, c + p1 + L, c + p1 - L, (p0 + p1).normalized);
                tunnel.Quad(c + p1 - L, c + p1 + L, c + p0 + L, c + p0 - L, -(p0 + p1).normalized);   // inside too
            }
            coll.Box(c + Vector3.up * 1.6f, new Vector3(r * 2f, 3.2f, len), q);
        }

        /// A sheep pen: a low steel fence and a flock standing about.
        static void Pen(Vector3 c, Quaternion q)
        {
            float w = 30f, d = 22f;
            foreach (var (a, b) in new[] { (new Vector3(-w / 2, 0, -d / 2), new Vector3(w / 2, 0, -d / 2)), (new Vector3(w / 2, 0, -d / 2), new Vector3(w / 2, 0, d / 2)),
                                           (new Vector3(w / 2, 0, d / 2), new Vector3(-w / 2, 0, d / 2)), (new Vector3(-w / 2, 0, d / 2), new Vector3(-w / 2, 0, -d / 2)) })
            {
                Vector3 A = c + q * a, B = c + q * b, f = (B - A);
                steel.Box((A + B) * 0.5f + Vector3.up * 1.0f, new Vector3(0.08f, 0.08f, f.magnitude), Quaternion.LookRotation(f.normalized), true);
                steel.Box((A + B) * 0.5f + Vector3.up * 0.5f, new Vector3(0.08f, 0.08f, f.magnitude), Quaternion.LookRotation(f.normalized), true);
                for (float s = 0f; s <= 1f; s += 0.1f) steel.Box(Vector3.Lerp(A, B, s) + Vector3.up * 0.6f, new Vector3(0.1f, 1.2f, 0.1f));
                coll.Box((A + B) * 0.5f + Vector3.up * 0.6f, new Vector3(0.2f, 1.2f, f.magnitude), Quaternion.LookRotation(f.normalized));
            }
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = c + q * new Vector3(Random.Range(-w / 2 + 2f, w / 2 - 2f), 0f, Random.Range(-d / 2 + 2f, d / 2 - 2f));
                var r = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                wool.Box(p + Vector3.up * 0.6f, new Vector3(0.6f, 0.55f, 1.0f), r, true);
                dark.Box(p + r * new Vector3(0f, 0.8f, 0.6f), new Vector3(0.28f, 0.3f, 0.36f), r, true);
                foreach (var o in new[] { new Vector3(-0.2f, 0f, -0.35f), new Vector3(0.2f, 0f, -0.35f), new Vector3(-0.2f, 0f, 0.35f), new Vector3(0.2f, 0f, 0.35f) })
                    dark.Box(p + r * o + Vector3.up * 0.18f, new Vector3(0.08f, 0.36f, 0.08f), r, true);
            }
        }
    }
}

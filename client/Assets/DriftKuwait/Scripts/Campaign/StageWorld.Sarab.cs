using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// SARAB (the mirage), Dr Z's dream world (Dec 2026: "an avatar colourful world ... ride the clouds, drift rainbows,
    /// waterfalls, mystic creatures, Alice in Wonderland like, a dream drifty world"). Everything here is stylised on
    /// purpose: bold shapes, saturated colour, glow. Over an ordinary stage pack (dune islands in the heightmap) it adds
    /// the cloud sea that hides the floor, rainbow lanes and rails where the road leaves an island, waterfalls of water
    /// and of sand pouring off the cliffs, floating islands in the distance, cloud puffs, sky whales, glowing jellyfish,
    /// flocks of light birds, giant glowing mushrooms, floating teacups and slow clocks, and dream-coloured tyre smoke.
    public partial class StageWorld
    {
        public const float CloudY = 72f;
        Material sandFallMat;
        static readonly Color[] Rainbow = {
            new Color(1f, 0.22f, 0.3f), new Color(1f, 0.55f, 0.12f), new Color(1f, 0.88f, 0.2f), new Color(0.3f, 0.9f, 0.4f),
            new Color(0.2f, 0.7f, 1f), new Color(0.38f, 0.38f, 1f), new Color(0.78f, 0.36f, 1f) };

        public const float SeaY = 3f;
        bool sea;   // the Glass Sea (stage 38): drive on the water itself

        void BuildSarab()
        {
            var root = new GameObject("Sarab").transform;
            root.SetParent(transform, false);
            sea = pack.stage == 38;
            TyreFX.Dream = true;
            if (sea) { TyreFX.DreamA = new Color(1f, 1f, 1f, 0.85f); TyreFX.DreamB = new Color(0.55f, 0.95f, 1f, 0.85f); }
            else { TyreFX.DreamA = new Color(1f, 0.62f, 0.86f, 0.9f); TyreFX.DreamB = new Color(0.55f, 0.82f, 1f, 0.9f); }
            var rng = new System.Random(pack.stage * 131);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Vector3 c = Centre;

            SkyDome(root);
            Restyle();
            if (sea) { GlassSea(root); SeaSet(root, rng); }
            else { FallY = CloudY + 4f; CloudSea(root, c); Waterfalls(root, rng); }
            RainbowRoad(root);

            // cloud puffs: clusters of soft balls, some low over the sea of cloud (or water), some drifting high
            var puff = new MeshKit();
            float low = sea ? 45f : CloudY;
            for (int i = 0; i < 70; i++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(250f, 1500f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                p.y = i % 3 == 0 ? R(95f, 150f) : low + R(-4f, 10f);
                if (GroundY(p) > low && p.y < GroundY(p) + 20f) continue;   // never inside an island
                int balls = 4 + rng.Next(5);
                float s = R(14f, 40f);
                for (int k = 0; k < balls; k++)
                    Ball(puff, p + new Vector3(R(-1.4f, 1.4f) * s, R(-0.2f, 0.5f) * s, R(-1f, 1f) * s), s * R(0.45f, 0.8f), 11);
            }
            var pm = Mat.Glow("M_SarabPuff", new Color(1f, 0.9f, 0.94f), 0.55f);
            Unshadowed(Smooth(puff.ToObject("Sarab_Clouds", root, pm)));

            // floating islands out in the sky: sand domes on striped rock cones; some pour sand (or, over the sea, water)
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f + R(-0.15f, 0.15f), r = sea ? R(380f, 1100f) : R(700f, 1350f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, sea ? R(70f, 190f) : R(85f, 230f), Mathf.Sin(a) * r);
                FloatingIsland(root, p, R(40f, 110f), rng, sea ? i % 2 == 0 : i % 3 == 0);
            }

            Mushrooms(root, rng);
            Teacups(root, rng);
            Clocks(root, rng);
            Creatures(root, rng);
            CloudAnimals(root, rng);
            Motes(root);
        }

        // ------------------------------------------------------------------ the sky and the ground's colours

        /// A painted sky: a dome that travels with the camera, lilac overhead, rose and peach at the horizon, with a
        /// soft sun (the procedural skybox can't make these colours).
        void SkyDome(Transform root)
        {
            const int H = 128;
            var grad = new Texture2D(4, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SarabSky" };
            // dawn over the cloud dunes; a violet-and-tangerine sunset over the glass sea
            Color under = sea ? new Color(1f, 0.62f, 0.5f) : new Color(1f, 0.8f, 0.86f);
            Color hor = sea ? new Color(1f, 0.6f, 0.28f) : new Color(1f, 0.72f, 0.5f);
            Color mid = sea ? new Color(0.95f, 0.36f, 0.6f) : new Color(0.98f, 0.45f, 0.7f);
            Color up = sea ? new Color(0.3f, 0.22f, 0.72f) : new Color(0.42f, 0.32f, 0.92f);
            for (int y = 0; y < H; y++)
            {
                float v = y / (H - 1f);   // 0 = 20 degrees below the horizon, 1 = straight up
                Color col = v < 0.18f ? Color.Lerp(under, hor, v / 0.18f) : v < 0.3f ? Color.Lerp(hor, mid, (v - 0.18f) / 0.12f) : Color.Lerp(mid, up, Mathf.Clamp01((v - 0.3f) / 0.32f));
                for (int x = 0; x < 4; x++) grad.SetPixel(x, y, col);
            }
            grad.Apply(false);
            var dome = new MeshKit();
            const float Rd = 2100f; const int Seg = 40, Rings = 14;
            for (int ri = 0; ri < Rings; ri++)
            {
                float e0 = Mathf.Lerp(-20f, 90f, ri / (float)Rings) * Mathf.Deg2Rad, e1 = Mathf.Lerp(-20f, 90f, (ri + 1) / (float)Rings) * Mathf.Deg2Rad;
                for (int sg = 0; sg < Seg; sg++)
                {
                    float a0 = sg * Mathf.PI * 2f / Seg, a1 = (sg + 1) * Mathf.PI * 2f / Seg;
                    Vector3 P(float e, float a) => new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)) * Rd;
                    Vector3 p00 = P(e0, a0), p01 = P(e0, a1), p11 = P(e1, a1), p10 = P(e1, a0);
                    float v0 = ri / (float)Rings, v1 = (ri + 1) / (float)Rings;
                    dome.QuadUvFacing(p00, p01, p11, p10, new Vector2(0.5f, v0), new Vector2(0.5f, v0), new Vector2(0.5f, v1), new Vector2(0.5f, v1), -(p00 + p11).normalized);
                }
            }
            var m = new Material(Mat.Textured("M_SarabSky", grad, Color.black, 0f, Vector2.one)) { name = "M_SarabSkyGlow" };
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", grad); m.SetColor("_EmissionColor", Color.white);
            var go = dome.ToObject("Sarab_Sky", root, m);
            Unshadowed(go);
            go.AddComponent<SkyFollow>().Set(m);
            // the sun: a soft glowing disc where the light comes from, on the dome
            var sun = new MeshKit();
            Vector3 toSun = -(Quaternion.Euler(14f, -50f, 0f) * Vector3.forward);
            sun.Ring(Vector3.zero, 0f, 70f, 32);
            var sg2 = sun.ToObject("Sarab_Sun", go.transform, Mat.Glow("M_SarabSun", new Color(1f, 0.95f, 0.8f), 3f));
            sg2.transform.localPosition = toSun * (Rd - 40f);
            sg2.transform.localRotation = Quaternion.FromToRotation(Vector3.up, -toSun);
            Unshadowed(sg2);
            RenderSettings.fogDensity = 0.00022f;
        }

        /// Paints the islands and the road in the dream palette (the photo textures of the other stages look wrong here):
        /// gold dunes with rose hollows, red rock where the ground falls to the cliffs, a plum road.
        void Restyle()
        {
            const int N = 512;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "SarabGround" };
            var px = new Color32[N * N];
            Color gold = new Color(1f, 0.76f, 0.4f), rose = new Color(0.98f, 0.56f, 0.56f), cream = new Color(1f, 0.9f, 0.7f), rock = new Color(0.78f, 0.32f, 0.32f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector3((x + 0.5f) / N * 1000f, 0f, (y + 0.5f) / N * 1000f);
                    float h = GroundY(p);
                    float above = h - CloudY;
                    float ripple = 0.5f + 0.5f * Mathf.Sin((p.x * 0.7f + p.z * 0.4f) * 0.35f + Mathf.Sin(p.z * 0.05f) * 3f);
                    float dune = sea ? Mathf.Clamp01((h - SeaY) / 6f) : Mathf.Clamp01((h - 100f) / 7f);
                    Color col = Color.Lerp(rose, gold, dune);
                    col = Color.Lerp(col, cream, ripple * 0.18f * dune);
                    float cliff = sea ? Mathf.Clamp01(1f - (h - SeaY - 0.4f) / 1.5f) : Mathf.Clamp01(1f - (above - 10f) / 18f);
                    col = Color.Lerp(col, rock, cliff);
                    px[y * N + x] = col;
                }
            t.SetPixels32(px); t.Apply(true);
            var gm = Mat.Textured("M_SarabGround", t, Color.white, 0.12f, Vector2.one);
            var ground = transform.Find("Stage_Ground");
            if (ground != null) foreach (var mr in ground.GetComponentsInChildren<MeshRenderer>()) mr.sharedMaterial = gm;
            var road = transform.Find("Stage_Road");
            if (road != null && sea)
            {
                // on the glass sea the water is the road: the ribbon goes (its collider too, so there is no step at its edge)
                road.GetComponent<MeshRenderer>().enabled = false;
                var rc = road.GetComponent<MeshCollider>(); if (rc != null) rc.enabled = false;
            }
            else if (road != null) road.GetComponent<MeshRenderer>().sharedMaterial = Mat.Paint("M_SarabRoad", new Color(0.3f, 0.2f, 0.44f), 0.25f);
            var paint = transform.Find("Stage_RoadPaint");
            if (paint != null) paint.gameObject.SetActive(false);   // the gold glow lines take the place of the white paint
        }

        // ------------------------------------------------------------------ the cloud sea

        void CloudSea(Transform root, Vector3 c)
        {
            var tex = CloudTexture();
            var sea = new MeshKit();
            // a big disc, UVs in world metres / 180 so the cloud pattern tiles softly
            const int Seg = 64, Rings = 6;
            float[] radii = { 0f, 300f, 700f, 1300f, 2200f, 3400f, 5000f };
            for (int ri = 0; ri < Rings; ri++)
                for (int s = 0; s < Seg; s++)
                {
                    float a0 = s * Mathf.PI * 2f / Seg, a1 = (s + 1) * Mathf.PI * 2f / Seg;
                    Vector3 Pt(float r, float a) => c + new Vector3(Mathf.Cos(a) * r, CloudY - (r > 1300f ? (r - 1300f) * 0.02f : 0f) - c.y, Mathf.Sin(a) * r);
                    Vector3 p00 = Pt(radii[ri], a0), p01 = Pt(radii[ri], a1), p10 = Pt(radii[ri + 1], a0), p11 = Pt(radii[ri + 1], a1);
                    Vector2 U(Vector3 v) => new Vector2(v.x, v.z) / 180f;
                    sea.QuadUvFacing(p00, p01, p11, p10, U(p00), U(p01), U(p11), U(p10), Vector3.up);
                }
            var m = new Material(Mat.Textured("M_SarabCloudSea", tex, Color.white, 0.1f, Vector2.one)) { name = "M_SarabCloudSeaGlow" };
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", new Color(0.62f, 0.5f, 0.56f));
            var go = sea.ToObject("Sarab_CloudSea", root, m);
            Unshadowed(go);
            go.AddComponent<Scroller>().Set(m, new Vector2(0.004f, 0.0015f));
        }

        /// A soft, tileable cloud pattern: a few octaves of value noise, rose in the hollows, cream on the tops.
        static Texture2D CloudTexture()
        {
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "SarabClouds" };
            var px = new Color32[N * N];
            Color lo = new Color(0.92f, 0.62f, 0.76f), mid = new Color(1f, 0.84f, 0.86f), hi = new Color(1f, 0.97f, 0.9f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float v = 0f, amp = 0.55f, f = 4f;
                    for (int o = 0; o < 4; o++)
                    {
                        v += amp * Tile(x / (float)N * f, y / (float)N * f, (int)f);
                        amp *= 0.5f; f *= 2f;
                    }
                    v = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((v - 0.25f) * 1.6f));
                    px[y * N + x] = v < 0.5f ? Color.Lerp(lo, mid, v * 2f) : Color.Lerp(mid, hi, (v - 0.5f) * 2f);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        /// Tileable value noise with period p.
        static float Tile(float x, float y, int p)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float H(int i, int j) { i = ((i % p) + p) % p; j = ((j % p) + p) % p; uint h = (uint)(i * 374761393 + j * 668265263) ^ 0x5bd1e995u; h = (h ^ (h >> 13)) * 1274126177u; return (h & 0xffff) / 65535f; }
            float u = fx * fx * (3f - 2f * fx), w = fy * fy * (3f - 2f * fy);
            return Mathf.Lerp(Mathf.Lerp(H(xi, yi), H(xi + 1, yi), u), Mathf.Lerp(H(xi, yi + 1), H(xi + 1, yi + 1), u), w);
        }

        // ------------------------------------------------------------------ rainbow lanes and glowing edges

        void RainbowRoad(Transform root)
        {
            var pts = pack.Road;
            int n = pts.Count;
            float half = pack.width * 0.5f;
            var lanes = new MeshKit[Rainbow.Length];
            for (int k = 0; k < lanes.Length; k++) lanes[k] = new MeshKit();
            var rail = new MeshKit(); var glow = new MeshKit(); var under = new MeshKit();
            var railCols = new List<(Vector3, Vector3)>();
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = pts[i], p1 = pts[i + 1];
                Vector3 f = p1 - p0; f.y = 0f; if (f.sqrMagnitude < 1e-6f) continue; f.Normalize();
                Vector3 r = Vector3.Cross(Vector3.up, f);
                bool bridge = p0.y - GroundY(p0) > 2.5f || p1.y - GroundY(p1) > 2.5f;
                // gold glowing edge lines the whole way round
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 e0 = p0 + r * s * (half - 0.35f) + Vector3.up * 0.07f, e1 = p1 + r * s * (half - 0.35f) + Vector3.up * 0.07f;
                    glow.Quad(e0 - r * 0.18f, e1 - r * 0.18f, e1 + r * 0.18f, e0 + r * 0.18f, Vector3.up);
                }
                if (!bridge) continue;
                // the rainbow: seven bands across the lane
                for (int k = 0; k < Rainbow.Length; k++)
                {
                    float a = -half + pack.width * k / Rainbow.Length, b = -half + pack.width * (k + 1) / Rainbow.Length;
                    Vector3 lift = Vector3.up * 0.055f;
                    lanes[k].Quad(p0 + r * a + lift, p1 + r * a + lift, p1 + r * b + lift, p0 + r * b + lift, Vector3.up);
                }
                // the bridge's underside, so it reads as a solid ribbon of light from below
                under.Quad(p0 + r * half - Vector3.up * 0.6f, p1 + r * half - Vector3.up * 0.6f, p1 - r * half - Vector3.up * 0.6f, p0 - r * half - Vector3.up * 0.6f, Vector3.down);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 q0 = p0 + r * s * (half + 0.3f), q1 = p1 + r * s * (half + 0.3f);
                    under.Quad(q0, q1, q1 - Vector3.up * 0.6f, q0 - Vector3.up * 0.6f, r * s);
                    // a low glowing rail you can lean on (solid)
                    rail.Box((q0 + q1) * 0.5f + Vector3.up * 0.45f, new Vector3(0.25f, 0.9f, Vector3.Distance(q0, q1) + 0.05f), Quaternion.LookRotation(q1 - q0));
                    railCols.Add((q0, q1));
                }
            }
            for (int k = 0; k < lanes.Length; k++)
                if (lanes[k].VertexCount > 0) Unshadowed(lanes[k].ToObject("Sarab_Rainbow" + k, root, Mat.Glow("M_SarabBand" + k, Rainbow[k], 0.9f)));
            if (under.VertexCount > 0) Unshadowed(under.ToObject("Sarab_BridgeUnder", root, Mat.Glow("M_SarabBridgeUnder", new Color(0.9f, 0.6f, 1f), 0.7f)));
            if (glow.VertexCount > 0) Unshadowed(glow.ToObject("Sarab_RoadGlow", root, Mat.Glow("M_SarabEdgeGold", new Color(1f, 0.78f, 0.3f), 1.6f)));
            if (rail.VertexCount > 0)
            {
                var rg = rail.ToObject("Sarab_Rails", root, Mat.Glow("M_SarabRail", new Color(1f, 0.92f, 0.98f), 1.1f));
                rg.AddComponent<MeshCollider>().sharedMesh = rg.GetComponent<MeshFilter>().sharedMesh;
                Unshadowed(rg);
            }
        }

        // ------------------------------------------------------------------ waterfalls

        void Waterfalls(Transform root, System.Random rng)
        {
            var water = StreakTexture(new Color(0.55f, 0.85f, 1f), new Color(0.95f, 1f, 1f));
            var sand = StreakTexture(new Color(0.95f, 0.66f, 0.3f), new Color(1f, 0.88f, 0.55f));
            var wm = new Material(Mat.Textured("M_SarabFallWater", water, Color.white, 0.6f, new Vector2(1f, 3f))) { name = "M_SarabFallWaterGlow" };
            wm.EnableKeyword("_EMISSION"); wm.SetTexture("_EmissionMap", water); wm.SetColor("_EmissionColor", new Color(0.45f, 0.6f, 0.7f));
            var sm = new Material(Mat.Textured("M_SarabFallSand", sand, Color.white, 0.1f, new Vector2(1f, 3f))) { name = "M_SarabFallSandGlow" };
            sm.EnableKeyword("_EMISSION"); sm.SetTexture("_EmissionMap", sand); sm.SetColor("_EmissionColor", new Color(0.6f, 0.42f, 0.2f));
            sandFallMat = sm;
            var wk = new MeshKit(); var sk = new MeshKit(); var pools = new MeshKit();
            var mists = new List<Vector3>();
            // walk round the stage square looking for cliff tops (island ground next to the void), well away from the road
            int found = 0;
            for (int t = 0; t < 4000 && found < 14; t++)
            {
                float x = (float)rng.NextDouble() * 1000f, z = (float)rng.NextDouble() * 1000f;
                Vector3 p = new Vector3(x, 0f, z);
                float g = GroundY(p);
                if (g < CloudY + 15f) continue;
                Vector3 outDir = Vector3.zero;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    if (GroundY(p + d * 22f) < g - 12f) { outDir = d; break; }
                }
                if (outDir == Vector3.zero) continue;
                int hint = -1;
                pack.Project(p, ref hint, out var lat);
                if (Mathf.Abs(lat) < pack.width * 0.5f + 25f) continue;
                bool isSand = found % 3 == 2;
                var mk = isSand ? sk : wk;
                float w = 8f + (float)rng.NextDouble() * 10f;
                Vector3 side = Vector3.Cross(Vector3.up, outDir) * w * 0.5f;
                // the lip: walk out to where the ground starts to fall away
                Vector3 lip = p;
                for (int k = 0; k < 22 && GroundY(lip + outDir) > g - 1.5f; k++) lip += outDir;
                lip.y = g + 0.4f;
                // a curtain that bows out from the lip and falls into the clouds
                const int Steps = 10;
                for (int i = 0; i < Steps; i++)
                {
                    float t0 = i / (float)Steps, t1 = (i + 1) / (float)Steps;
                    float drop = g - CloudY + 30f;
                    Vector3 a0 = lip + outDir * (Mathf.Sqrt(t0) * 9f) - Vector3.up * (t0 * drop);
                    Vector3 a1 = lip + outDir * (Mathf.Sqrt(t1) * 9f) - Vector3.up * (t1 * drop);
                    mk.QuadUvFacing(a0 - side, a0 + side, a1 + side * 1.15f, a1 - side * 1.15f,
                        new Vector2(0f, 1f - t0), new Vector2(1f, 1f - t0), new Vector2(1f, 1f - t1), new Vector2(0f, 1f - t1), outDir);
                    mk.QuadUvFacing(a0 - side, a0 + side, a1 + side * 1.15f, a1 - side * 1.15f,
                        new Vector2(0f, 1f - t0), new Vector2(1f, 1f - t0), new Vector2(1f, 1f - t1), new Vector2(0f, 1f - t1), -outDir);   // seen from the island too
                }
                if (!isSand) pools.Ring(lip - outDir * 7f + Vector3.up * 0.1f, 0f, w * 0.7f, 20);
                mists.Add(new Vector3(lip.x, CloudY + 2f, lip.z) + outDir * 9f);
                found++;
            }
            if (wk.VertexCount > 0) { var go = wk.ToObject("Sarab_Waterfalls", root, wm); Unshadowed(go); go.AddComponent<Scroller>().Set(wm, new Vector2(0f, 0.9f)); }
            if (sk.VertexCount > 0) { var go = sk.ToObject("Sarab_Sandfalls", root, sm); Unshadowed(go); go.AddComponent<Scroller>().Set(sm, new Vector2(0f, 0.55f)); }
            if (pools.VertexCount > 0) Unshadowed(pools.ToObject("Sarab_Springs", root, Mat.Glow("M_SarabSpring", new Color(0.35f, 0.85f, 1f), 0.8f)));
            foreach (var m in mists) Mist(root, m);
            Debug.Log($"[Sarab] {found} waterfalls");
        }

        static Texture2D StreakTexture(Color a, Color b)
        {
            const int W = 64, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "SarabStreaks" };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = 0.5f + 0.25f * Mathf.Sin(x * 0.9f + Mathf.Sin(y * 0.15f) * 2f) + 0.25f * Tile(x / 8f, y / 16f, 8);
                    px[y * W + x] = Color.Lerp(a, b, Mathf.Clamp01(v));
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        void Mist(Transform root, Vector3 at)
        {
            var go = new GameObject("Sarab_Mist");
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 4f; main.startSpeed = 2.5f; main.startSize = new ParticleSystem.MinMaxCurve(10f, 22f);
            main.startColor = new Color(1f, 1f, 1f, 0.35f); main.maxParticles = 40; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 8f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 6f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = TyreFX.SmokeMaterial();
        }

        // ------------------------------------------------------------------ scenery islands

        void FloatingIsland(Transform root, Vector3 p, float r, System.Random rng, bool sandfall)
        {
            var top = new MeshKit(); var rockA = new MeshKit(); var rockB = new MeshKit(); var palm = new MeshKit(); var leaf = new MeshKit();
            top.Lathe(p, new[] { new Vector2(0f, r * 0.22f), new Vector2(r * 0.55f, r * 0.18f), new Vector2(r * 0.92f, r * 0.06f), new Vector2(r, 0f) }, 28);
            // the underside: a cone in red and cream bands
            const int Bands = 6;
            for (int b = 0; b < Bands; b++)
            {
                float t0 = b / (float)Bands, t1 = (b + 1) / (float)Bands;
                float y0 = -t0 * r * 1.6f, y1 = -t1 * r * 1.6f;
                float r0 = r * (1f - t0 * t0 * 0.95f), r1 = r * (1f - t1 * t1 * 0.95f);
                (b % 2 == 0 ? rockA : rockB).Lathe(p, new[] { new Vector2(r0, y0), new Vector2(r1, y1) }, 28);
            }
            int palms = 3 + rng.Next(5);
            for (int i = 0; i < palms; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = (float)rng.NextDouble() * r * 0.55f;
                Vector3 b = p + new Vector3(Mathf.Cos(a) * d, r * 0.2f - d / r * r * 0.05f, Mathf.Sin(a) * d);
                float h = r * 0.12f + 6f;
                palm.Cylinder(b + Vector3.up * h * 0.5f, Vector3.up, 0.5f, h, 6);
                for (int k = 0; k < 6; k++)
                {
                    float fa = k * Mathf.PI / 3f;
                    Vector3 dir = new Vector3(Mathf.Cos(fa), -0.35f, Mathf.Sin(fa));
                    Vector3 s = Vector3.Cross(Vector3.up, dir).normalized * 1.1f;
                    Vector3 tip = b + Vector3.up * h + dir * 6f;
                    leaf.Tri(b + Vector3.up * h, tip + s, tip - s, Vector3.up);
                    leaf.Tri(b + Vector3.up * h, tip - s, tip + s, Vector3.down);
                }
            }
            Unshadowed(Smooth(top.ToObject("Sarab_IslandTop", root, Mat.Paint("M_SarabIslandSand", new Color(1f, 0.76f, 0.42f), 0.1f))));
            Unshadowed(rockA.ToObject("Sarab_IslandRockA", root, Mat.Paint("M_SarabRockRed", new Color(0.82f, 0.36f, 0.3f), 0.1f)));
            Unshadowed(rockB.ToObject("Sarab_IslandRockB", root, Mat.Paint("M_SarabRockCream", new Color(0.98f, 0.78f, 0.6f), 0.1f)));
            Unshadowed(palm.ToObject("Sarab_IslandPalms", root, Mat.Paint("M_SarabTrunk", new Color(0.55f, 0.36f, 0.24f), 0.1f)));
            Unshadowed(leaf.ToObject("Sarab_IslandLeaves", root, Mat.Glow("M_SarabLeaf", new Color(0.3f, 0.85f, 0.55f), 0.35f)));
            if (sandfall)
            {
                var sk = new MeshKit();
                Vector3 lip = p + new Vector3(r * 0.9f, 0f, 0f);
                float bottom = sea ? SeaY : CloudY - 20f;
                for (int face = -1; face <= 1; face += 2)
                    sk.QuadUvFacing(lip + new Vector3(0f, 0f, -6f), lip + new Vector3(0f, 0f, 6f), new Vector3(lip.x + 4f, bottom, lip.z + 9f), new Vector3(lip.x + 4f, bottom, lip.z - 9f),
                        new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(0f, 0f), Vector3.right * face);
                var fm = sea ? FallWaterMat() : sandFallMat;
                if (fm != null) { var go = sk.ToObject("Sarab_IslandFall", root, fm); Unshadowed(go); if (sea && go.GetComponent<Scroller>() == null) go.AddComponent<Scroller>().Set(fm, new Vector2(0f, 0.9f)); }
                if (sea) Mist(root, new Vector3(lip.x + 4f, SeaY + 2f, lip.z));
            }
        }

        Material waterFallMat;
        Material FallWaterMat()
        {
            if (waterFallMat != null) return waterFallMat;
            var water = StreakTexture(new Color(0.55f, 0.85f, 1f), new Color(0.95f, 1f, 1f));
            waterFallMat = new Material(Mat.Textured("M_SarabFallWater", water, Color.white, 0.6f, new Vector2(1f, 3f))) { name = "M_SarabFallWaterGlow" };
            waterFallMat.EnableKeyword("_EMISSION"); waterFallMat.SetTexture("_EmissionMap", water); waterFallMat.SetColor("_EmissionColor", new Color(0.45f, 0.6f, 0.7f));
            return waterFallMat;
        }

        // ------------------------------------------------------------------ wonderland

        /// Points on the main island's dunes, off the road by at least `clear` metres.
        List<Vector3> DunePoints(int want, float clear, System.Random rng)
        {
            var list = new List<Vector3>();
            for (int t = 0; t < want * 40 && list.Count < want; t++)
            {
                var p = new Vector3((float)rng.NextDouble() * 1000f, 0f, (float)rng.NextDouble() * 1000f);
                p.y = GroundY(p);
                if (p.y < (sea ? SeaY + 3f : CloudY + 20f) || GroundY(p + Vector3.right * 15f) < p.y - 6f || GroundY(p - Vector3.right * 15f) < p.y - 6f
                    || GroundY(p + Vector3.forward * 15f) < p.y - 6f || GroundY(p - Vector3.forward * 15f) < p.y - 6f) continue;
                int hint = -1;
                pack.Project(p, ref hint, out var lat);
                if (Mathf.Abs(lat) < pack.width * 0.5f + clear) continue;
                list.Add(p);
            }
            return list;
        }

        void Mushrooms(Transform root, System.Random rng)
        {
            var stem = new MeshKit(); var capA = new MeshKit(); var capB = new MeshKit(); var spots = new MeshKit();
            int k = 0;
            foreach (var p in DunePoints(26, 9f, rng))
            {
                float h = 5f + (float)rng.NextDouble() * 12f, r = h * (0.45f + (float)rng.NextDouble() * 0.25f);
                stem.Lathe(p - Vector3.up * 0.5f, new[] { new Vector2(r * 0.22f, 0f), new Vector2(r * 0.16f, h * 0.6f), new Vector2(r * 0.18f, h) }, 12);
                var cap = k++ % 2 == 0 ? capA : capB;
                cap.Lathe(p + Vector3.up * h, new[] { new Vector2(r * 0.15f, -0.2f), new Vector2(r, -0.1f), new Vector2(r * 0.9f, r * 0.25f), new Vector2(r * 0.55f, r * 0.5f), new Vector2(0f, r * 0.6f) }, 20);
                for (int s = 0; s < 6; s++)
                {
                    float a = s * Mathf.PI / 3f + (float)rng.NextDouble();
                    Vector3 sp = p + Vector3.up * (h + r * 0.38f) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * 0.62f;
                    Ball(spots, sp, r * 0.11f, 6);
                }
            }
            Unshadowed(stem.ToObject("Sarab_MushStems", root, Mat.Paint("M_SarabStem", new Color(1f, 0.93f, 0.85f), 0.2f)));
            Smooth(capA.ToObject("Sarab_MushCapsRose", root, Mat.Glow("M_SarabCapRose", new Color(1f, 0.3f, 0.55f), 0.5f)));
            Smooth(capB.ToObject("Sarab_MushCapsTeal", root, Mat.Glow("M_SarabCapTeal", new Color(0.2f, 0.85f, 0.85f), 0.5f)));
            Unshadowed(spots.ToObject("Sarab_MushSpots", root, Mat.Glow("M_SarabSpots", new Color(1f, 0.98f, 0.8f), 1.4f)));
        }

        void Teacups(Transform root, System.Random rng)
        {
            Color[] cols = { new Color(0.55f, 0.75f, 1f), new Color(1f, 0.7f, 0.85f), new Color(0.98f, 0.88f, 0.5f), new Color(0.7f, 1f, 0.8f) };
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.3f + 0.4f, r = 380f + i * 90f;
                Vector3 p = Centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                p.y = 140f + i * 12f;
                var cup = new MeshKit(); var tea = new MeshKit();
                float s = 14f + i * 3f;
                cup.Lathe(Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(s * 0.5f, 0f), new Vector2(s * 0.75f, s * 0.35f), new Vector2(s, s), new Vector2(s * 0.92f, s), new Vector2(s * 0.68f, s * 0.38f), new Vector2(0f, s * 0.12f) }, 24);
                cup.Lathe(Vector3.down * 0.6f, new[] { new Vector2(0f, 0f), new Vector2(s * 1.25f, 0f), new Vector2(s * 1.3f, 0.6f), new Vector2(0f, 0.6f) }, 24);   // the saucer
                for (int k = 0; k < 8; k++)   // the handle, a ring of boxes
                {
                    float t0 = k / 8f * Mathf.PI, t1 = (k + 1) / 8f * Mathf.PI;
                    Vector3 h0 = new Vector3(s * 0.98f + Mathf.Sin(t0) * s * 0.35f, s * 0.5f + Mathf.Cos(t0) * s * 0.3f, 0f);
                    Vector3 h1 = new Vector3(s * 0.98f + Mathf.Sin(t1) * s * 0.35f, s * 0.5f + Mathf.Cos(t1) * s * 0.3f, 0f);
                    cup.Box((h0 + h1) * 0.5f, new Vector3(s * 0.09f, Vector3.Distance(h0, h1) + 0.1f, s * 0.09f), Quaternion.FromToRotation(Vector3.up, h1 - h0));
                }
                tea.Ring(Vector3.up * s * 0.86f, 0f, s * 0.9f, 24);
                var go = new GameObject("Sarab_Teacup" + i);
                go.transform.SetParent(root, false);
                go.transform.position = p;
                var cg = cup.ToObject("Cup", go.transform, Mat.Paint("M_SarabCup" + i, cols[i % cols.Length], 0.85f));
                tea.ToObject("Tea", go.transform, Mat.Glow("M_SarabTea", new Color(1f, 0.6f, 0.3f), 0.6f));
                Unshadowed(cg);
                go.AddComponent<Floater>().Set(4f + i, 0.12f + i * 0.02f, 6f);
            }
        }

        void Clocks(Transform root, System.Random rng)
        {
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.7f + 2.2f, r = 520f + i * 120f;
                Vector3 p = Centre + new Vector3(Mathf.Cos(a) * r, 150f + i * 25f, Mathf.Sin(a) * r);
                var go = new GameObject("Sarab_Clock" + i);
                go.transform.SetParent(root, false);
                go.transform.position = p;
                go.transform.rotation = Quaternion.LookRotation(new Vector3(Centre.x - p.x, 0f, Centre.z - p.z)) * Quaternion.Euler(-90f, 0f, 0f);
                float s = 20f + i * 6f;
                var face = new MeshKit(); var rim = new MeshKit(); var ticks = new MeshKit();
                face.Ring(Vector3.zero, 0f, s, 40);
                face.Ring(Vector3.zero, 0f, s, 40);   // (one each way: seen from both sides)
                rim.Ring(Vector3.up * 0.2f, s, s * 1.12f, 40);
                rim.Ring(Vector3.down * 0.2f, s, s * 1.12f, 40);
                for (int k = 0; k < 12; k++)
                {
                    float ta = k * Mathf.PI / 6f;
                    ticks.Box(new Vector3(Mathf.Cos(ta), 0.25f, Mathf.Sin(ta)) * s * 0.85f, new Vector3(s * 0.04f, 0.3f, s * 0.12f), Quaternion.Euler(0f, -ta * Mathf.Rad2Deg, 0f));
                }
                Unshadowed(face.ToObject("Face", go.transform, Mat.Glow("M_SarabClockFace", new Color(1f, 0.95f, 0.85f), 0.5f)));
                Unshadowed(rim.ToObject("Rim", go.transform, Mat.Paint("M_SarabGold", new Color(1f, 0.75f, 0.3f), 0.9f, 0.9f)));
                Unshadowed(ticks.ToObject("Ticks", go.transform, Mat.Paint("M_SarabInk", new Color(0.25f, 0.18f, 0.4f), 0.4f)));
                for (int hnd = 0; hnd < 2; hnd++)
                {
                    var hk = new MeshKit();
                    float len = s * (hnd == 0 ? 0.55f : 0.8f);
                    hk.Box(new Vector3(0f, 0.45f, len * 0.5f), new Vector3(s * 0.05f, 0.25f, len));
                    var hg = hk.ToObject(hnd == 0 ? "HourHand" : "MinuteHand", go.transform, Mat.Get("M_SarabInk"));
                    Unshadowed(hg);
                    hg.AddComponent<Spinner>().Set(Vector3.up, hnd == 0 ? 3f + i : 30f + i * 7f);
                }
                go.AddComponent<Floater>().Set(6f, 0.08f, 2f);
            }
        }

        // ------------------------------------------------------------------ mystic creatures

        void Creatures(Transform root, System.Random rng)
        {
            // sky whales: long glowing bodies with slow fins, cruising in big circles above the islands
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Sarab_SkyWhale" + i);
                go.transform.SetParent(root, false);
                var body = new MeshKit(); var belly = new MeshKit();
                float L = 60f + i * 15f;
                // a lathe along z: build along y then turn the object so y points forward
                body.Lathe(Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(L * 0.12f, L * 0.08f), new Vector2(L * 0.17f, L * 0.3f), new Vector2(L * 0.15f, L * 0.6f), new Vector2(L * 0.07f, L * 0.88f), new Vector2(0f, L) }, 20);
                for (int k = 0; k < 10; k++) Ball(belly, new Vector3(Mathf.Sin(k) * L * 0.1f, L * (0.15f + k * 0.07f), -L * 0.13f), L * 0.018f, 6);
                var bodyGo = Smooth(body.ToObject("Body", go.transform, Mat.Glow("M_SarabWhale", new Color(0.45f, 0.55f, 1f), 0.45f)));
                var spotGo = belly.ToObject("Lights", go.transform, Mat.Glow("M_SarabWhaleLights", new Color(0.6f, 1f, 0.95f), 2.2f));
                bodyGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                spotGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                for (int s = -1; s <= 1; s += 2)
                {
                    var fin = new MeshKit();
                    fin.Tri(Vector3.zero, new Vector3(s * L * 0.45f, 0f, -L * 0.1f), new Vector3(0f, 0f, -L * 0.28f), Vector3.up);
                    fin.Tri(Vector3.zero, new Vector3(0f, 0f, -L * 0.28f), new Vector3(s * L * 0.45f, 0f, -L * 0.1f), Vector3.down);
                    var fg = fin.ToObject(s < 0 ? "FinL" : "FinR", go.transform, Mat.Glow("M_SarabFin", new Color(0.75f, 0.55f, 1f), 0.7f));
                    fg.transform.localPosition = new Vector3(s * L * 0.12f, 0f, L * 0.45f);
                    fg.AddComponent<Flapper>().Set(s * 22f, 0.35f + i * 0.05f);
                }
                var tail = new MeshKit();
                tail.Tri(Vector3.zero, new Vector3(-L * 0.18f, 0f, -L * 0.15f), new Vector3(L * 0.18f, 0f, -L * 0.15f), Vector3.up);
                tail.Tri(Vector3.zero, new Vector3(L * 0.18f, 0f, -L * 0.15f), new Vector3(-L * 0.18f, 0f, -L * 0.15f), Vector3.down);
                var tg = tail.ToObject("Tail", go.transform, Mat.Get("M_SarabFin"));
                tg.AddComponent<Flapper>().Set(16f, 0.5f);
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.AddComponent<Orbiter>().Set(Centre + Vector3.up * (175f + i * 30f), 520f + i * 260f, 0.018f - i * 0.004f, i * 2.1f, 12f);
            }

            // glowing jellyfish drifting beside the rainbow bridges
            var jellyCols = new[] { new Color(0.4f, 1f, 0.95f), new Color(1f, 0.45f, 0.9f), new Color(0.7f, 0.6f, 1f) };
            int made = 0;
            for (float d = 0f; d < pack.Length && made < 24; d += 37f)
            {
                pack.Locate(d, out var p, out var f);
                if (!sea && p.y - GroundY(p) < 8f) continue;   // over the sea they hang over the water all the way round
                Vector3 r = Vector3.Cross(Vector3.up, f);
                Vector3 at = p + r * ((made % 2 == 0 ? 1f : -1f) * (pack.width * 0.5f + 10f + made % 3 * 6f)) + Vector3.up * (4f + made % 4 * 3f);
                var go = new GameObject("Sarab_Jelly" + made);
                go.transform.SetParent(root, false);
                go.transform.position = at;
                var bell = new MeshKit(); var strands = new MeshKit();
                float s = 2.2f + made % 3;
                bell.Lathe(Vector3.zero, new[] { new Vector2(s, 0f), new Vector2(s * 0.9f, s * 0.5f), new Vector2(s * 0.55f, s * 0.9f), new Vector2(0f, s) }, 16);
                bell.Lathe(Vector3.zero, new[] { new Vector2(0f, s * 0.2f), new Vector2(s * 0.85f, 0.05f), new Vector2(s, 0f) }, 16);
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    Vector3 b = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * s * 0.6f;
                    strands.Box(b - Vector3.up * s * 1.2f, new Vector3(0.12f, s * 2.4f, 0.12f));
                }
                var col = jellyCols[made % jellyCols.Length];
                Unshadowed(Smooth(bell.ToObject("Bell", go.transform, Mat.Glow("M_SarabJelly" + (made % 3), col, 1.3f))));
                Unshadowed(strands.ToObject("Strands", go.transform, Mat.Glow("M_SarabJellyS" + (made % 3), col, 0.8f)));
                go.AddComponent<Floater>().Set(2.5f, 0.35f + made % 5 * 0.07f, 0f);
                made++;
            }

            // flocks of light birds: each a little V of glow, the flock wheeling in a loose ring
            for (int fl = 0; fl < 3; fl++)
            {
                var flock = new GameObject("Sarab_LightBirds" + fl);
                flock.transform.SetParent(root, false);
                var m = Mat.Glow("M_SarabLightBird", new Color(1f, 0.85f, 0.45f), 2.4f);
                for (int b = 0; b < 14; b++)
                {
                    var bk = new MeshKit();
                    bk.Tri(Vector3.zero, new Vector3(-1.6f, 0.3f, -0.9f), new Vector3(0f, 0f, -0.6f), Vector3.up);
                    bk.Tri(Vector3.zero, new Vector3(0f, 0f, -0.6f), new Vector3(1.6f, 0.3f, -0.9f), Vector3.up);
                    bk.Tri(Vector3.zero, new Vector3(0f, 0f, -0.6f), new Vector3(-1.6f, 0.3f, -0.9f), Vector3.down);
                    bk.Tri(Vector3.zero, new Vector3(1.6f, 0.3f, -0.9f), new Vector3(0f, 0f, -0.6f), Vector3.down);
                    var bg = bk.ToObject("Bird", flock.transform, m);
                    Unshadowed(bg);
                    bg.transform.localPosition = new Vector3((b % 5 - 2) * 4f, (b / 5) * 2.5f, -Mathf.Abs(b % 5 - 2) * 3f - (b / 5) * 4f);
                    bg.AddComponent<Flapper>().Set(0f, 2.5f + b * 0.13f, true);
                }
                flock.AddComponent<Orbiter>().Set(Centre + Vector3.up * (125f + fl * 18f), 260f + fl * 140f, 0.06f + fl * 0.015f, fl * 2f, 18f);
            }
        }

        // ------------------------------------------------------------------ the glass sea

        /// A mirror-calm sea you can drive on anywhere: glassy turquoise with slow light ripples, solid at sea level.
        void GlassSea(Transform root)
        {
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "SarabRipples" };
            var px = new Color32[N * N];
            Color deep = new Color(0.1f, 0.56f, 0.72f), light = new Color(0.36f, 0.9f, 0.95f), glint = new Color(0.9f, 1f, 1f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float v = Tile(x / (float)N * 6f, y / (float)N * 6f, 6) * 0.6f + Tile(x / (float)N * 13f, y / (float)N * 13f, 13) * 0.4f;
                    float line = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v - 0.55f) * 6f), 6f);   // caustic-like bright threads
                    Color col = Color.Lerp(deep, light, v);
                    px[y * N + x] = Color.Lerp(col, glint, Mathf.Clamp01(line) * 0.7f);
                }
            t.SetPixels32(px); t.Apply(true);
            var k = new MeshKit();
            const int Seg = 64;
            float[] radii = { 0f, 400f, 900f, 1600f, 2600f };
            for (int ri = 0; ri < radii.Length - 1; ri++)
                for (int sg = 0; sg < Seg; sg++)
                {
                    float a0 = sg * Mathf.PI * 2f / Seg, a1 = (sg + 1) * Mathf.PI * 2f / Seg;
                    Vector3 P(float rr, float aa) => Centre + new Vector3(Mathf.Cos(aa) * rr, SeaY, Mathf.Sin(aa) * rr);
                    Vector3 p00 = P(radii[ri], a0), p01 = P(radii[ri], a1), p10 = P(radii[ri + 1], a0), p11 = P(radii[ri + 1], a1);
                    Vector2 U(Vector3 q) => new Vector2(q.x, q.z) / 60f;
                    k.QuadUvFacing(p00, p01, p11, p10, U(p00), U(p01), U(p11), U(p10), Vector3.up);
                }
            var m = new Material(Mat.Textured("M_SarabGlassSea", t, Color.white, 0.9f, Vector2.one)) { name = "M_SarabGlassSeaGlow" };
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", new Color(0.32f, 0.42f, 0.48f));
            var go = k.ToObject("Sarab_GlassSea", root, m);
            Unshadowed(go);
            go.AddComponent<Scroller>().Set(m, new Vector2(0.006f, 0.004f));
            // solid water: a slab whose top is the sea
            var slab = new GameObject("Sarab_SeaSurface");
            slab.transform.SetParent(root, false);
            var bc = slab.AddComponent<BoxCollider>();
            bc.center = new Vector3(Centre.x, SeaY - 1f, Centre.z); bc.size = new Vector3(1100f, 2f, 1100f);
            var st = slab.AddComponent<SurfaceType>(); st.id = "asphalt"; st.grip = 0.92f;
        }

        /// The sea's set pieces: coral-stone arches over the lane, the sail lighthouse, buoys marking the lane.
        void SeaSet(Transform root, System.Random rng)
        {
            float half = pack.width * 0.5f, L = pack.Length;
            var stone = new MeshKit(); var band = new MeshKit(); var lamps = new MeshKit();
            foreach (float u in new[] { 0.12f, 0.33f, 0.55f, 0.78f })
            {
                pack.Locate(L * u, out var p, out var f);
                Vector3 r = Vector3.Cross(Vector3.up, f);
                float span = half + 8f, hgt = 22f + (float)rng.NextDouble() * 10f;
                var rot = Quaternion.LookRotation(f);
                foreach (float sd in new[] { -1f, 1f })
                {
                    Vector3 b = p + r * sd * span; b.y = SeaY;
                    stone.Box(b + Vector3.up * hgt * 0.5f, new Vector3(5f, hgt, 5f), rot);
                    band.Box(b + Vector3.up * hgt * 0.62f, new Vector3(5.3f, 1.2f, 5.3f), rot);
                }
                const int Seg = 14;
                for (int i = 0; i < Seg; i++)
                {
                    float a0 = Mathf.PI * i / Seg, a1 = Mathf.PI * (i + 1) / Seg;
                    Vector3 q0 = p + r * (-Mathf.Cos(a0) * span) + Vector3.up * (hgt + Mathf.Sin(a0) * span * 0.75f);
                    Vector3 q1 = p + r * (-Mathf.Cos(a1) * span) + Vector3.up * (hgt + Mathf.Sin(a1) * span * 0.75f);
                    q0.y += SeaY - p.y; q1.y += SeaY - p.y;
                    stone.Box((q0 + q1) * 0.5f, new Vector3(4f, 3.4f, Vector3.Distance(q0, q1) + 0.4f), Quaternion.LookRotation(q1 - q0, Vector3.Cross(q1 - q0, r)));
                }
                Vector3 key = p + Vector3.up * (hgt + span * 0.75f - 1.5f); key.y += SeaY - p.y;
                Ball(lamps, key, 1.6f, 8);
            }
            Unshadowed(stone.ToObject("Sarab_Arches", root, Mat.Paint("M_SarabCoral", new Color(1f, 0.8f, 0.66f), 0.15f)));
            Unshadowed(band.ToObject("Sarab_ArchBands", root, Mat.Glow("M_SarabArchBand", new Color(0.3f, 0.85f, 1f), 1.2f)));
            Unshadowed(lamps.ToObject("Sarab_ArchLamps", root, Mat.Glow("M_SarabLamp", new Color(1f, 0.8f, 0.4f), 2.5f)));

            // the sail lighthouse on the middle island
            Vector3 lh = new Vector3(500f, GroundY(new Vector3(500f, 0f, 500f)), 500f);
            var tower = new MeshKit(); var sail = new MeshKit(); var light = new MeshKit();
            tower.Lathe(lh, new[] { new Vector2(6f, 0f), new Vector2(4.5f, 30f), new Vector2(3.5f, 52f), new Vector2(0f, 54f) }, 20);
            Vector3 mast = lh + Vector3.up * 10f;
            for (int sd = -1; sd <= 1; sd += 2)
            {
                sail.Tri(mast + new Vector3(5f, 0f, 0f), mast + new Vector3(5f, 42f, 0f), mast + new Vector3(26f, 6f, 0f), Vector3.forward * sd);
            }
            Ball(light, lh + Vector3.up * 55f, 3f, 10);
            Unshadowed(tower.ToObject("Sarab_LighthouseTower", root, Mat.Paint("M_SarabCoral", new Color(1f, 0.8f, 0.66f), 0.15f)));
            Unshadowed(sail.ToObject("Sarab_LighthouseSail", root, Mat.Glow("M_SarabSail", new Color(1f, 0.94f, 0.84f), 0.6f)));
            Unshadowed(light.ToObject("Sarab_LighthouseLight", root, Mat.Glow("M_SarabBeacon", new Color(1f, 0.9f, 0.6f), 4f)));

            // buoys along both edges of the lane, pink and aqua
            var bp = new MeshKit(); var ba = new MeshKit();
            int n = 0;
            for (float d = 0f; d < L; d += 26f, n++)
            {
                pack.Locate(d, out var p, out var f);
                Vector3 r = Vector3.Cross(Vector3.up, f);
                foreach (float sd in new[] { -1f, 1f })
                {
                    Vector3 b = p + r * sd * (half + 1.6f); b.y = SeaY + 0.3f;
                    Ball(n % 2 == 0 ? bp : ba, b, 0.7f, 8);
                }
            }
            Unshadowed(Smooth(bp.ToObject("Sarab_BuoysPink", root, Mat.Glow("M_SarabBuoyPink", new Color(1f, 0.4f, 0.75f), 1.8f))));
            Unshadowed(Smooth(ba.ToObject("Sarab_BuoysAqua", root, Mat.Glow("M_SarabBuoyAqua", new Color(0.3f, 0.95f, 1f), 1.8f))));

            // manta rays gliding low over the water
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Sarab_Manta" + i);
                go.transform.SetParent(root, false);
                var body = new MeshKit();
                float w = 14f + i * 4f;
                body.Tri(new Vector3(0f, 0f, w * 0.6f), new Vector3(-w, 0f, -w * 0.2f), new Vector3(0f, 0.8f, -w * 0.3f), Vector3.up);
                body.Tri(new Vector3(0f, 0f, w * 0.6f), new Vector3(0f, 0.8f, -w * 0.3f), new Vector3(w, 0f, -w * 0.2f), Vector3.up);
                body.Tri(new Vector3(0f, 0f, w * 0.6f), new Vector3(0f, 0.8f, -w * 0.3f), new Vector3(-w, 0f, -w * 0.2f), Vector3.down);
                body.Tri(new Vector3(0f, 0f, w * 0.6f), new Vector3(w, 0f, -w * 0.2f), new Vector3(0f, 0.8f, -w * 0.3f), Vector3.down);
                body.Box(new Vector3(0f, 0.2f, -w * 0.9f), new Vector3(0.3f, 0.3f, w * 1.2f));
                var bg = body.ToObject("Body", go.transform, Mat.Glow("M_SarabManta", new Color(0.5f, 0.45f, 1f), 0.9f));
                Unshadowed(bg);
                bg.AddComponent<Flapper>().Set(10f, 0.4f + i * 0.1f);
                go.AddComponent<Orbiter>().Set(Centre + Vector3.up * (SeaY + 8f + i * 5f), 160f + i * 130f, -(0.05f + i * 0.01f), i * 2f, 3f);
            }
        }

        // ------------------------------------------------------------------ raining cats and dogs

        /// Clouds shaped like cats and dogs drifting over the course, raining glowing star drops on the road.
        void CloudAnimals(Transform root, System.Random rng)
        {
            var m = Mat.Glow("M_SarabCloudAnimal", new Color(1f, 0.92f, 0.96f), 0.7f);
            for (int i = 0; i < 6; i++)
            {
                bool cat = i % 2 == 0;
                var k = new MeshKit();
                float s = 7f + (float)rng.NextDouble() * 4f;
                // built facing +z: body, head, then the cat's pointed ears and curling tail, or the dog's snout and floppy ears
                Ball(k, Vector3.zero, s, 10);
                Ball(k, new Vector3(0f, 0f, -s * 0.9f), s * 0.85f, 10);
                Vector3 head = new Vector3(0f, s * 0.55f, s * 1.25f);
                Ball(k, head, s * 0.62f, 10);
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    if (cat)
                    {
                        Vector3 e = head + new Vector3(sd * s * 0.32f, s * 0.48f, 0f);
                        k.Tri(e + new Vector3(-s * 0.18f, 0f, 0f), e + new Vector3(0f, s * 0.42f, 0f), e + new Vector3(s * 0.18f, 0f, 0f), Vector3.forward);
                        k.Tri(e + new Vector3(s * 0.18f, 0f, 0f), e + new Vector3(0f, s * 0.42f, 0f), e + new Vector3(-s * 0.18f, 0f, 0f), Vector3.back);
                    }
                    else Ball(k, head + new Vector3(sd * s * 0.55f, -s * 0.15f, -s * 0.05f), s * 0.28f, 8);   // floppy ears
                    for (int leg = 0; leg < 2; leg++) Ball(k, new Vector3(sd * s * 0.5f, -s * 0.75f, leg == 0 ? s * 0.5f : -s * 1.2f), s * 0.3f, 8);
                }
                if (!cat) Ball(k, head + new Vector3(0f, -s * 0.12f, s * 0.55f), s * 0.3f, 8);   // snout
                for (int tl = 0; tl < 5; tl++)
                {
                    float tt = tl / 4f;
                    Ball(k, new Vector3(0f, s * (0.2f + tt * (cat ? 1.3f : 0.6f)), -s * (1.6f + tt * 0.8f)) + (cat ? new Vector3(0f, 0f, tt * tt * s) : Vector3.zero), s * (0.28f - tt * 0.04f), 8);
                }
                var go = new GameObject(cat ? "Sarab_CloudCat" + i : "Sarab_CloudDog" + i);
                go.transform.SetParent(root, false);
                Unshadowed(Smooth(k.ToObject("Cloud", go.transform, m)));
                // the rain of stars beneath it
                var rain = new GameObject("StarRain");
                rain.transform.SetParent(go.transform, false);
                rain.transform.localPosition = Vector3.down * s;
                var ps = rain.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.startLifetime = 6f; main.startSpeed = 0f; main.gravityModifier = 0.12f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f, 1f), new Color(0.75f, 0.9f, 1f, 1f));
                main.maxParticles = 220; main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 36f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(s * 2.4f, 1f, s * 3f);
                var pr = rain.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = TyreFX.SmokeMaterial();
                // drifting along the course, high enough to fly over the car
                pack.Locate(pack.Length * (i + 0.5f) / 6f, out var at, out _);
                go.AddComponent<Orbiter>().Set(new Vector3(at.x, at.y + 38f + i % 3 * 8f, at.z), 40f + i * 12f, 0.03f + i * 0.004f, i * 1.1f, 4f);
            }
        }

        /// Dream motes: tiny glowing specks always floating around the camera, the air of the place.
        void Motes(Transform root)
        {
            var go = new GameObject("Sarab_Motes");
            go.transform.SetParent(root, false);
            go.AddComponent<CamFollow>();
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 7f; main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f, 0.9f), new Color(1f, 0.6f, 0.9f, 0.9f));
            main.maxParticles = 160; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 22f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 22f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.3f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = TyreFX.SmokeMaterial();
        }

        // ------------------------------------------------------------------ helpers

        static void Ball(MeshKit k, Vector3 c, float r, int seg)
        {
            var prof = new Vector2[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float a = -Mathf.PI / 2f + Mathf.PI * i / seg;
                prof[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r + r);
            }
            prof[0].x = 0f; prof[seg].x = 0f;
            k.Lathe(c - Vector3.up * r, prof, seg * 2);
        }

        /// Welds the faceted mesh's normals (vertices at the same place share one averaged normal) so balls, caps
        /// and bodies read soft and round instead of cut from facets.
        static GameObject Smooth(GameObject go)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return go;
            var mesh = mf.sharedMesh;
            var v = mesh.vertices; var n = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 50f), Mathf.RoundToInt(p.y * 50f), Mathf.RoundToInt(p.z * 50f));
            for (int i = 0; i < v.Length; i++) { var k = Key(v[i]); sum[k] = (sum.TryGetValue(k, out var a) ? a : Vector3.zero) + n[i]; }
            for (int i = 0; i < v.Length; i++) n[i] = sum[Key(v[i])].normalized;
            mesh.normals = n;
            return go;
        }

        static void Unshadowed(GameObject go)
        {
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// Keeps the painted sky dome round the camera.
    public class SkyFollow : MonoBehaviour
    {
        Material m;
        public void Set(Material sky) { m = sky; }
        // the lucid part: the whole sky slowly drifts through rose, lilac and aqua tints, a breath every few minutes
        static readonly Color[] Drift = { Color.white, new Color(0.82f, 0.9f, 1.22f), new Color(1.18f, 0.84f, 1.06f), new Color(0.9f, 1.14f, 1.08f) };
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.position = cam.transform.position;
            if (m == null) return;
            float t = Time.time / 45f;
            int i = Mathf.FloorToInt(t) % Drift.Length;
            m.SetColor("_EmissionColor", Color.Lerp(Drift[i], Drift[(i + 1) % Drift.Length], Mathf.SmoothStep(0f, 1f, t - Mathf.Floor(t))));
        }
    }

    /// Keeps an object on the camera (the dream motes).
    public class CamFollow : MonoBehaviour
    {
        void LateUpdate() { var cam = Camera.main; if (cam != null) transform.position = cam.transform.position; }
    }

    /// Slides a material's texture (waterfalls, the cloud sea).
    public class Scroller : MonoBehaviour
    {
        Material m; Vector2 speed;
        public void Set(Material mat, Vector2 v) { m = mat; speed = v; }
        void Update() { if (m != null) m.mainTextureOffset += speed * Time.deltaTime; }
    }

    /// Bobs up and down and turns slowly (teacups, clocks, jellyfish).
    public class Floater : MonoBehaviour
    {
        Vector3 home; float amp, freq, spin, phase;
        public void Set(float amplitude, float frequency, float degPerSec) { home = transform.position; amp = amplitude; freq = frequency; spin = degPerSec; phase = home.x * 0.013f; }
        void Update()
        {
            transform.position = home + Vector3.up * Mathf.Sin(Time.time * freq * Mathf.PI * 2f + phase) * amp;
            if (spin != 0f) transform.Rotate(Vector3.up, spin * Time.deltaTime, Space.World);
        }
    }

    /// Turns about a local axis (clock hands).
    public class Spinner : MonoBehaviour
    {
        Vector3 axis; float speed;
        public void Set(Vector3 a, float degPerSec) { axis = a; speed = degPerSec; }
        void Update() { transform.Rotate(axis, speed * Time.deltaTime, Space.Self); }
    }

    /// Flaps a fin or wing about its local z axis (or x for birds' wings).
    public class Flapper : MonoBehaviour
    {
        float amp, freq; bool wings; Quaternion rest;
        public void Set(float degrees, float hz, bool birdWings = false) { amp = birdWings ? 28f : degrees; freq = hz; wings = birdWings; rest = transform.localRotation; }
        void Update()
        {
            float a = Mathf.Sin(Time.time * freq * Mathf.PI * 2f) * amp;
            transform.localRotation = rest * (wings ? Quaternion.Euler(a * 0.5f, 0f, 0f) : Quaternion.Euler(0f, 0f, a));
        }
    }

    /// Glides round a centre in a wide circle, gently rising and falling, facing the way it goes.
    public class Orbiter : MonoBehaviour
    {
        Vector3 centre; float radius, speed, angle, bob;
        public void Set(Vector3 c, float r, float radPerSec, float start, float bobMetres) { centre = c; radius = r; speed = radPerSec; angle = start; bob = bobMetres; Update(); }
        void Update()
        {
            angle += speed * Time.deltaTime;
            Vector3 p = centre + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle * 2.3f) * bob, Mathf.Sin(angle) * radius);
            Vector3 dir = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Sign(speed);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
        }
    }
}

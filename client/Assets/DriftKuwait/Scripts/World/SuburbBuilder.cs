using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// الرميثية (a Rumaithiya/Jabriya-style suburb), east of Salwa: the cross street runs on to a newer neighbourhood
    /// with its own look. Two-storey villas in pastel plaster with arched windows and roof parapets, a co-op (جمعية)
    /// with its car park and a shop strip with coloured awnings, a boys' school behind a long wall, and a big
    /// roundabout with a sail monument. Tight back streets, a wide boulevard, kerbs to clip.
    public static class SuburbBuilder
    {
        public static Vector3 Centre => new Vector3(1560f, 0f, 0f);
        public static Vector3 Entry => new Vector3(1180f, 0f, 0f);
        public static Vector3 Coop => Centre + new Vector3(-150f, 0f, 150f);
        public static readonly List<Vector4> Roads = new List<Vector4>();   // x0, x1, z0, z1
        public static (Vector3 c, float r) Island;

        static MeshKit coll, paint, kerbY, kerbB, dark, glass, trim, awnR, awnG, awnB, signK, ac, trunk, frond, dates, steel, paving;
        static MeshKit[] plaster;
        static readonly Color[] Pastels =
        {
            new Color(0.94f, 0.78f, 0.66f), new Color(0.76f, 0.88f, 0.72f), new Color(0.72f, 0.84f, 0.94f),
            new Color(0.97f, 0.86f, 0.56f), new Color(0.93f, 0.72f, 0.74f), new Color(0.96f, 0.95f, 0.90f)
        };

        public static void Build(Transform parent)
        {
            var root = new GameObject("Suburb").transform;
            root.SetParent(parent, false);
            Random.State saved = Random.state; Random.InitState(1986);
            coll = new MeshKit(); paint = new MeshKit(); kerbY = new MeshKit(); kerbB = new MeshKit(); dark = new MeshKit(); glass = new MeshKit();
            trim = new MeshKit(); awnR = new MeshKit(); awnG = new MeshKit(); awnB = new MeshKit(); signK = new MeshKit(); ac = new MeshKit();
            trunk = new MeshKit(); frond = new MeshKit(); dates = new MeshKit(); steel = new MeshKit(); paving = new MeshKit();
            plaster = new MeshKit[Pastels.Length];
            for (int i = 0; i < plaster.Length; i++) plaster[i] = new MeshKit();

            var g = new MeshKit();
            g.Box(new Vector3(1900f, -0.1f, 0f), new Vector3(1400f, 0.2f, 1600f));
            var go = g.ToObject("S_Ground", root, Mat.Textured("M_Sand", TextureKit.Sand, new Color(0.86f, 0.82f, 0.76f), 0.08f, new Vector2(0.1f, 0.1f)));
            go.AddComponent<BoxCollider>();
            var st = go.AddComponent<SurfaceType>(); st.id = "sand"; st.grip = 0.6f;

            Streets(root);
            Blocks();
            Monument();

            for (int i = 0; i < plaster.Length; i++) plaster[i].ToObject("S_Plaster" + i, root, Mat.Textured("M_SubPlaster" + i, TextureKit.Plaster, Pastels[i], 0.15f, new Vector2(0.4f, 0.4f)));
            trim.ToObject("S_Trim", root, Mat.Paint("M_Trim", new Color(0.95f, 0.94f, 0.90f), 0.35f));
            dark.ToObject("S_Dark", root, Mat.Paint("M_SubDark", new Color(0.12f, 0.12f, 0.13f), 0.3f));
            glass.ToObject("S_Glass", root, Mat.Paint("M_SubGlass", new Color(0.18f, 0.24f, 0.28f), 0.85f));
            ac.ToObject("S_ACs", root, Mat.Paint("M_AC", new Color(0.82f, 0.80f, 0.74f), 0.4f, 0.3f));
            awnR.ToObject("S_AwnRed", root, Mat.Paint("M_AwnRed", new Color(0.72f, 0.16f, 0.14f), 0.2f));
            awnG.ToObject("S_AwnGreen", root, Mat.Paint("M_AwnGreen", new Color(0.12f, 0.45f, 0.24f), 0.2f));
            awnB.ToObject("S_AwnBlue", root, Mat.Paint("M_AwnBlue", new Color(0.14f, 0.32f, 0.62f), 0.2f));
            signK.ToObject("S_Signs", root, Mat.Glow("M_CoopSign", new Color(0.2f, 0.65f, 0.3f), 1.2f));
            steel.ToObject("S_Steel", root, Mat.Paint("M_Rail", new Color(0.12f, 0.13f, 0.13f), 0.5f, 0.6f));
            paving.ToObject("S_Paving", root, Mat.Textured("M_Paving", TextureKit.Paving, new Color(0.8f, 0.79f, 0.77f), 0.12f, new Vector2(0.6f, 0.6f)));
            kerbY.ToObject("S_KerbY", root, Mat.Paint("M_KerbY", new Color(0.80f, 0.64f, 0.16f), 0.2f));
            kerbB.ToObject("S_KerbB", root, Mat.Paint("M_KerbB", new Color(0.11f, 0.105f, 0.10f), 0.2f));
            paint.ToObject("S_RoadPaint", root, Mat.Paint("M_RoadPaint", new Color(0.92f, 0.92f, 0.88f), 0.45f));
            trunk.ToObject("S_PalmTrunks", root, SalwaBlockBuilder.PalmTrunkMat());
            frond.ToObject("S_PalmFronds", root, SalwaBlockBuilder.PalmFrondMat());
            dates.ToObject("S_Dates", root, Mat.Paint("M_Dates", new Color(0.55f, 0.30f, 0.08f), 0.3f));
            var c = new GameObject("S_Colliders"); c.transform.SetParent(root, false);
            c.AddComponent<MeshCollider>().sharedMesh = coll.ToMesh("S_Colliders");
            c.AddComponent<SurfaceType>();
            Random.state = saved;
        }

        // ------------------------------------------------------------------ streets
        static void Road(Transform root, float x0, float x1, float z0, float z1, float top = 0.02f)
        {
            Roads.Add(new Vector4(x0, x1, z0, z1));
            var k = new MeshKit();
            k.Box(new Vector3((x0 + x1) * 0.5f, top - 0.05f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.1f, z1 - z0), Quaternion.identity, true);
            var go = k.ToObject("S_Road", root, Mat.Textured("M_Asphalt", TextureKit.Asphalt, TextureKit.Pbr ? new Color(0.92f, 0.92f, 0.93f) : new Color(0.72f, 0.72f, 0.74f), 0.16f, TextureKit.Pbr ? new Vector2(0.25f, 0.25f) : new Vector2(0.125f, 0.125f)));
            go.AddComponent<BoxCollider>(); go.AddComponent<SurfaceType>();
        }

        static readonly float[] GridX = { -300f, -150f, 0f, 150f, 300f };
        static readonly float[] GridZ = { -300f, -150f, 0f, 150f, 300f };

        static void Streets(Transform root)
        {
            Roads.Clear();
            Vector3 C = Centre;
            // the road in from Salwa's cross street (Salwa's ends at x = 430)
            Road(root, 430f, C.x - 300f, -7f, 7f, 0.021f);
            for (float x = 430f; x < C.x - 300f; x += 9f) paint.Box(new Vector3(x + 1.5f, 0.025f, 0f), new Vector3(3f, 0.01f, 0.14f));
            // the boulevard (east-west, wide, palm median) and a grid of back streets
            Road(root, C.x - 300f, C.x + 300f, -11f, 11f, 0.022f);
            // the palm median, with gaps where the back streets cross
            foreach (var (a, b) in new[] { (-296f, -157f), (-143f, -42f), (42f, 143f), (157f, 296f) })
            {
                paving.Box(new Vector3(C.x + (a + b) * 0.5f, 0.12f, 0f), new Vector3(b - a, 0.24f, 2.2f));
                kerbY.Box(new Vector3(C.x + (a + b) * 0.5f, 0.13f, 1.15f), new Vector3(b - a, 0.26f, 0.2f));
                kerbY.Box(new Vector3(C.x + (a + b) * 0.5f, 0.13f, -1.15f), new Vector3(b - a, 0.26f, 0.2f));
                coll.Box(new Vector3(C.x + (a + b) * 0.5f, 0.12f, 0f), new Vector3(b - a, 0.24f, 2.4f));
            }
            for (float x = C.x - 290f; x < C.x + 290f; x += 26f)
                if (Mathf.Abs(x - C.x) > 46f && Mathf.Abs(Mathf.Abs(x - C.x) - 150f) > 10f) SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, new Vector3(x, 0.24f, 0f), Random.Range(7f, 9.5f));
            foreach (float gx in GridX)
                if (Mathf.Abs(gx) > 1f) Road(root, C.x + gx - 4.5f, C.x + gx + 4.5f, -305f, 305f, 0.019f);
            foreach (float gz in GridZ)
                if (Mathf.Abs(gz) > 1f) Road(root, C.x - 305f, C.x + 305f, gz - 4.5f, gz + 4.5f, 0.0185f);
            // the north-south avenue through the roundabout
            Road(root, C.x - 9f, C.x + 9f, -305f, 305f, 0.021f);
            for (float z = -300f; z < 300f; z += 6f)
                if (Mathf.Abs(z) > 40f) { paint.Box(new Vector3(C.x - 0.18f, 0.025f, z + 1.5f), new Vector3(0.14f, 0.01f, 3f)); paint.Box(new Vector3(C.x + 0.18f, 0.025f, z + 1.5f), new Vector3(0.14f, 0.01f, 3f)); }
            // the big roundabout at the crossing
            Road(root, C.x - 40f, C.x + 40f, -40f, 40f, 0.023f);
            Island = (C, 16f);
            kerbY.Ring(C + Vector3.up * 0.16f, 15.6f, 16.2f, 48);
            var isl = new MeshKit(); isl.Lathe(C, new[] { new Vector2(0f, 0.3f), new Vector2(16f, 0.3f), new Vector2(16f, 0f) }, 48);
            isl.ToObject("S_Island", root, Mat.Paint("M_IslandGrass", new Color(0.32f, 0.52f, 0.22f), 0.15f));
            coll.Cylinder(C + Vector3.up * 0.2f, Vector3.up, 16f, 0.4f, 24);
        }

        // ------------------------------------------------------------------ blocks of villas, the co-op, the shops, the school
        static void Blocks()
        {
            Vector3 C = Centre;
            for (int ix = 0; ix < GridX.Length - 1; ix++)
                for (int iz = 0; iz < GridZ.Length - 1; iz++)
                {
                    float x0 = C.x + GridX[ix] + 6f, x1 = C.x + GridX[ix + 1] - 6f;
                    float z0 = GridZ[iz] + 6f, z1 = GridZ[iz + 1] - 6f;
                    if (Mathf.Abs(GridZ[iz]) < 1f) z0 = 13f;            // keep off the boulevard
                    if (Mathf.Abs(GridZ[iz + 1]) < 1f) z1 = -13f;
                    if (Mathf.Abs(GridX[ix]) < 1f) x0 = C.x + 11f;      // and the avenue
                    if (Mathf.Abs(GridX[ix + 1]) < 1f) x1 = C.x - 11f;
                    if (x0 < C.x + 46f && x1 > C.x - 46f && z0 < 46f && z1 > -46f)   // keep clear of the roundabout plaza
                    { if (x0 >= C.x) x0 = C.x + 46f; else x1 = C.x - 46f; }
                    bool nearRound = Mathf.Abs((x0 + x1) * 0.5f - C.x) < 160f && Mathf.Abs((z0 + z1) * 0.5f) < 160f;
                    // pavement round the block
                    paving.Box(new Vector3((x0 + x1) * 0.5f, 0.06f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.12f, z1 - z0), Quaternion.identity, true);
                    kerbB.Box(new Vector3((x0 + x1) * 0.5f, 0.1f, z0), new Vector3(x1 - x0, 0.2f, 0.25f));
                    kerbB.Box(new Vector3((x0 + x1) * 0.5f, 0.1f, z1), new Vector3(x1 - x0, 0.2f, 0.25f));
                    if (ix == 1 && iz == 2) { CoopAndShops(x0, x1, z0, z1); continue; }
                    if (ix == 2 && iz == 1) { School(x0, x1, z0, z1); continue; }
                    Villas(x0 + 3f, x1 - 3f, z0 + 3f, z1 - 3f, nearRound);
                }
        }

        static void Villas(float x0, float x1, float z0, float z1, bool tall)
        {
            // two rows of plots back to back, facing the streets north and south
            float plotW = 26f;
            int n = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / plotW));
            float w = (x1 - x0) / n, d = (z1 - z0) * 0.5f;
            for (int i = 0; i < n; i++)
                for (int row = 0; row < 2; row++)
                {
                    float cx = x0 + w * (i + 0.5f);
                    float cz = row == 0 ? z0 + d * 0.5f : z1 - d * 0.5f;
                    float face = row == 0 ? -1f : 1f;   // the street side
                    Villa(new Vector3(cx, 0f, cz), w - 2f, d - 2f, face, tall || Random.value < 0.6f);
                }
        }

        static void Villa(Vector3 c, float w, float d, float face, bool twoStorey)
        {
            var pk = plaster[Random.Range(0, plaster.Length)];
            float h = twoStorey ? 7.4f : 4f;
            float hw = w * 0.5f, hd = d * 0.5f;
            // boundary wall with a gate on the street side
            float wallH = 1.5f;   // low fronts: the two-storey pastel houses are what you see from the street
            void Wall(Vector3 a, Vector3 b) { Vector3 f = b - a; float L = f.magnitude; if (L < 0.4f) return; var q = Quaternion.LookRotation(f / L);
                pk.Box((a + b) * 0.5f + Vector3.up * wallH * 0.5f, new Vector3(0.3f, wallH, L), q, true); trim.Box((a + b) * 0.5f + Vector3.up * (wallH + 0.08f), new Vector3(0.42f, 0.16f, L), q, true);
                coll.Box((a + b) * 0.5f + Vector3.up * wallH * 0.5f, new Vector3(0.3f, wallH, L), q); }
            Vector3 S(float x, float z) => c + new Vector3(x, 0f, z * face);
            Wall(S(-hw, hd), S(-2.6f, hd)); Wall(S(2.6f, hd), S(hw, hd));
            Wall(S(hw, hd), S(hw, -hd)); Wall(S(-hw, -hd), S(-hw, hd)); Wall(S(-hw, -hd), S(hw, -hd));
            steel.Box(S(0f, hd) + Vector3.up * 0.8f, new Vector3(5.2f, 1.4f, 0.1f));   // the iron gate
            // the house, set back
            float hx = w * 0.62f, hz = d * 0.55f;
            Vector3 hc = S(Random.Range(-1.5f, 1.5f), -hd * 0.18f);
            pk.Box(hc + Vector3.up * h * 0.5f, new Vector3(hx, h, hz), Quaternion.identity, true);
            coll.Box(hc + Vector3.up * h * 0.5f, new Vector3(hx, h, hz));
            trim.Box(hc + Vector3.up * (h + 0.45f), new Vector3(hx + 0.3f, 0.9f, hz + 0.3f), Quaternion.identity, true);   // parapet
            if (twoStorey) trim.Box(hc + Vector3.up * 3.7f, new Vector3(hx + 0.4f, 0.25f, hz + 0.4f), Quaternion.identity, true);   // floor band
            // arched windows on the street face, an AC unit, a door
            float fz = hc.z + face * (hz * 0.5f + 0.02f);
            int floors = twoStorey ? 2 : 1;
            for (int fl = 0; fl < floors; fl++)
                for (float x = -hx * 0.5f + 2f; x < hx * 0.5f - 1.5f; x += 3.2f)
                {
                    float y = 1.4f + fl * 3.6f;
                    glass.Box(new Vector3(hc.x + x, y + 0.6f, fz), new Vector3(1.3f, 1.6f, 0.06f));
                    glass.Cylinder(new Vector3(hc.x + x, y + 1.4f, fz), Vector3.forward, 0.65f, 0.06f, 10);   // the arch top
                    trim.Box(new Vector3(hc.x + x, y - 0.25f, fz + face * 0.06f), new Vector3(1.6f, 0.12f, 0.16f));
                    if (Random.value < 0.25f) ac.Box(new Vector3(hc.x + x + 1.3f, y + 0.6f, fz + face * 0.35f), new Vector3(0.7f, 0.5f, 0.6f));
                }
            dark.Box(new Vector3(hc.x, 1.15f, fz + face * 0.02f), new Vector3(1.4f, 2.3f, 0.06f));
            // roof: stair hut and a water tank
            pk.Box(hc + new Vector3(hx * 0.25f, h + 1.3f, 0f), new Vector3(3f, 2.6f, 3.2f), Quaternion.identity, true);
            trim.Cylinder(hc + new Vector3(-hx * 0.25f, h + 1.0f, 0f), Vector3.up, 0.8f, 1.6f, 10);
            if (Random.value < 0.4f) SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, S(hw - 3f, hd - 3f), Random.Range(6f, 8.5f));
        }

        static void CoopAndShops(float x0, float x1, float z0, float z1)
        {
            // الجمعية: a long low hall with a green sign band, a car park in front, a shop strip with awnings beside it
            Vector3 hall = new Vector3((x0 + x1) * 0.5f, 0f, z1 - 30f);
            float hw = (x1 - x0) * 0.7f;
            plaster[5].Box(hall + Vector3.up * 3.5f, new Vector3(hw, 7f, 40f), Quaternion.identity, true);
            coll.Box(hall + Vector3.up * 3.5f, new Vector3(hw, 7f, 40f));
            signK.Box(hall + new Vector3(0f, 5.8f, -20.15f), new Vector3(hw * 0.8f, 1.4f, 0.2f));
            glass.Box(hall + new Vector3(0f, 1.8f, -20.05f), new Vector3(hw * 0.7f, 2.8f, 0.1f));
            awnG.Box(hall + new Vector3(0f, 3.6f, -21.4f), new Vector3(hw * 0.75f, 0.15f, 2.8f), Quaternion.Euler(-10f, 0f, 0f), false);
            // car park lines
            for (float x = x0 + 8f; x < x1 - 8f; x += 3.2f) paint.Box(new Vector3(x, 0.14f, z0 + 30f), new Vector3(0.12f, 0.01f, 5f));
            // shop strip along the west side
            MeshKit[] awn = { awnR, awnB, awnG };
            for (int i = 0; i < 7; i++)
            {
                Vector3 s = new Vector3(x0 + 8f, 0f, z0 + 14f + i * 11f);
                plaster[i % 4].Box(s + Vector3.up * 2.4f, new Vector3(12f, 4.8f, 10.4f), Quaternion.identity, true);
                coll.Box(s + Vector3.up * 2.4f, new Vector3(12f, 4.8f, 10.4f));
                glass.Box(s + new Vector3(6.05f, 1.5f, 0f), new Vector3(0.08f, 2.4f, 7f));
                awn[i % 3].Box(s + new Vector3(7.3f, 3.1f, 0f), new Vector3(2.6f, 0.12f, 9f), Quaternion.Euler(0f, 0f, -12f), false);
            }
        }

        static void School(float x0, float x1, float z0, float z1)
        {
            // a long wall round the grounds, a two-storey block, a flag pole, a sand football pitch
            float wallH = 3f;
            void Wall(Vector3 a, Vector3 b) { Vector3 f = b - a; float L = f.magnitude; var q = Quaternion.LookRotation(f / L);
                plaster[0].Box((a + b) * 0.5f + Vector3.up * wallH * 0.5f, new Vector3(0.4f, wallH, L), q, true); coll.Box((a + b) * 0.5f + Vector3.up * wallH * 0.5f, new Vector3(0.4f, wallH, L), q); }
            Vector3 A = new Vector3(x0 + 2f, 0f, z0 + 2f), B = new Vector3(x1 - 2f, 0f, z0 + 2f), Cc = new Vector3(x1 - 2f, 0f, z1 - 2f), D = new Vector3(x0 + 2f, 0f, z1 - 2f);
            float mid = (x0 + x1) * 0.5f;
            Wall(A, new Vector3(mid - 5f, 0f, A.z)); Wall(new Vector3(mid + 5f, 0f, A.z), B); Wall(B, Cc); Wall(Cc, D); Wall(D, A);
            Vector3 blk = new Vector3(mid, 0f, z1 - 32f);
            plaster[3].Box(blk + Vector3.up * 3.8f, new Vector3((x1 - x0) * 0.75f, 7.6f, 18f), Quaternion.identity, true);
            coll.Box(blk + Vector3.up * 3.8f, new Vector3((x1 - x0) * 0.75f, 7.6f, 18f));
            for (float x = -((x1 - x0) * 0.75f) * 0.5f + 3f; x < ((x1 - x0) * 0.75f) * 0.5f - 2f; x += 4f)
                for (int fl = 0; fl < 2; fl++) glass.Box(blk + new Vector3(x, 1.8f + fl * 3.6f, -9.05f), new Vector3(2.2f, 1.6f, 0.06f));
            steel.Cylinder(new Vector3(mid, 6f, z0 + 20f), Vector3.up, 0.08f, 12f, 6);
            awnG.Box(new Vector3(mid + 1.1f, 11f, z0 + 20f), new Vector3(2f, 0.4f, 0.05f));
            awnR.Box(new Vector3(mid + 1.1f, 10.6f, z0 + 20f), new Vector3(2f, 0.4f, 0.05f));
            trim.Box(new Vector3(mid + 1.1f, 10.2f, z0 + 20f), new Vector3(2f, 0.4f, 0.05f));
            for (int k = 0; k < 2; k++)
            {
                float gx = mid + (k == 0 ? -22f : 22f);
                steel.Box(new Vector3(gx, 1.2f, z0 + 50f), new Vector3(0.12f, 2.4f, 7.3f));
            }
        }

        // ------------------------------------------------------------------ the sail monument on the roundabout
        static void Monument()
        {
            Vector3 c = Centre + Vector3.up * 0.3f;
            trim.Lathe(c, new[] { new Vector2(0f, 0f), new Vector2(3.2f, 0f), new Vector2(3.2f, 1.2f), new Vector2(0f, 1.2f) }, 24);
            // three curved white "sails" (a dhow's sails in concrete)
            for (int s = 0; s < 3; s++)
            {
                var q = Quaternion.Euler(0f, s * 120f, 0f);
                const int N = 8;
                for (int i = 0; i < N; i++)
                {
                    float t0 = i / (float)N, t1 = (i + 1) / (float)N;
                    Vector3 a0 = c + q * new Vector3(0.4f + Mathf.Sin(t0 * Mathf.PI) * 2.4f, 1.2f + t0 * 16f, 0f);
                    Vector3 a1 = c + q * new Vector3(0.4f + Mathf.Sin(t1 * Mathf.PI) * 2.4f, 1.2f + t1 * 16f, 0f);
                    Vector3 w0 = q * new Vector3(0f, 0f, Mathf.Lerp(2.2f, 0.2f, t0)), w1 = q * new Vector3(0f, 0f, Mathf.Lerp(2.2f, 0.2f, t1));
                    trim.Quad(a0 - w0, a1 - w1, a1 + w1, a0 + w0, q * Vector3.right);
                    trim.Quad(a0 + w0, a1 + w1, a1 - w1, a0 - w0, q * Vector3.left);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 11f, Random.Range(7f, 9f));
            }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Builds 3D people in code: a skinned body (dishdasha, ghutra or red shemagh with agal, an older man's bisht,
    /// or the casual 80s shirt-and-trousers look) on a 14-bone skeleton that Spectator animates from script.
    /// One mesh and one material per look, one draw call per person; small props (VHS camcorder, flash camera,
    /// a ghutra waved like a flag) hang off the hand bones. Everything is original geometry; colours come from a
    /// tiny palette atlas so a whole crowd shares a handful of materials.
    public static class PersonKit
    {
        public enum B { Root, Hips, Spine, Chest, Neck, Head, ArmL, ForeL, ArmR, ForeR, ThighL, ShinL, ThighR, ShinR, Count }

        public enum Headwear { Ghutra, Shemagh, Bare }
        public enum Prop { None, Camcorder, FlashCamera, Flag }

        public class Look
        {
            public string key;
            public Color cloth = new Color(0.86f, 0.86f, 0.84f), cloth2 = new Color(0.25f, 0.22f, 0.2f);
            public Color skin = new Color(0.72f, 0.53f, 0.40f), hair = new Color(0.08f, 0.07f, 0.06f);
            public Headwear head = Headwear.Ghutra;
            public bool casual, bisht, beard = true;
            public Prop prop;
        }

        public class Person
        {
            public GameObject go;
            public Transform root;
            public Transform[] bones;
            public Quaternion[] rest;
            public Transform prop;      // null when empty-handed
            public Prop propKind;
            public Look look;
            public SkinnedMeshRenderer smr;
        }

        // Rest pose (metres, 1.75 m man facing +z, feet at y = 0)
        static readonly Vector3[] BonePos =
        {
            new Vector3(0f, 0f, 0f), new Vector3(0f, 0.95f, 0f), new Vector3(0f, 1.12f, 0f), new Vector3(0f, 1.30f, 0f),
            new Vector3(0f, 1.50f, 0f), new Vector3(0f, 1.58f, 0f),
            new Vector3(-0.205f, 1.44f, 0f), new Vector3(-0.205f, 1.15f, 0f), new Vector3(0.205f, 1.44f, 0f), new Vector3(0.205f, 1.15f, 0f),
            new Vector3(-0.09f, 0.93f, 0f), new Vector3(-0.09f, 0.50f, 0f), new Vector3(0.09f, 0.93f, 0f), new Vector3(0.09f, 0.50f, 0f),
        };
        static readonly int[] Parent = { -1, 0, 1, 2, 3, 4, 3, 6, 3, 8, 1, 10, 1, 12 };

        // ---------------------------------------------------------------- palette atlas (4 x 4 cells)
        const int Cloth = 0, Cloth2 = 1, Skin = 2, Hair = 3, Black = 4, White = 5, Check = 6, Leather = 7, Glass = 9, Lip = 12;
        static Vector2 Cell(int i) => new Vector2((i % 4 + 0.5f) / 4f, (i / 4 + 0.5f) / 4f);
        static Vector2 InCell(int i, float u, float v) => new Vector2((i % 4 + 0.08f + 0.84f * Mathf.Repeat(u, 1f)) / 4f, (i / 4 + 0.08f + 0.84f * Mathf.Clamp01(v)) / 4f);

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Material propMat;

        static Material MaterialFor(Look l)
        {
            if (mats.TryGetValue(l.key, out var m)) return m;
            const int N = 128, C = 32;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "DK_Person_" + l.key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N];
            Color[] cells = new Color[16];
            cells[Cloth] = l.cloth; cells[Cloth2] = l.cloth2; cells[Skin] = l.skin; cells[Hair] = l.hair;
            cells[Black] = new Color(0.05f, 0.05f, 0.055f); cells[White] = new Color(0.88f, 0.88f, 0.86f);
            cells[Leather] = new Color(0.36f, 0.22f, 0.12f); cells[8] = new Color(0.08f, 0.08f, 0.09f); cells[Glass] = new Color(0.12f, 0.16f, 0.22f);
            cells[10] = new Color(0.78f, 0.6f, 0.25f); cells[11] = new Color(0.6f, 0.6f, 0.62f); cells[Lip] = l.skin * 0.72f; cells[13] = new Color(0.75f, 0.75f, 0.77f);
            cells[14] = cells[15] = Color.gray;
            var red = new Color(0.70f, 0.07f, 0.08f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int ci = (y / C) * 4 + x / C;
                    Color c = cells[ci];
                    if (ci == Check)
                    {
                        // the red shemagh: small red/white checks with a fine diagonal (houndstooth-like at a distance)
                        int lx = x % C, ly = y % C;
                        bool a = ((lx / 3) + (ly / 3)) % 2 == 0;
                        bool d = (lx + ly) % 6 < 2;
                        c = a ? red : (d ? Color.Lerp(red, Color.white, 0.5f) : new Color(0.95f, 0.94f, 0.92f));
                    }
                    // a little cloth noise so the white reads as fabric, not plastic
                    float n = (Mathf.PerlinNoise(x * 0.35f, y * 0.35f) - 0.5f) * 0.05f;
                    px[y * N + x] = new Color(Mathf.Clamp01(c.r + n), Mathf.Clamp01(c.g + n), Mathf.Clamp01(c.b + n), 1f);
                }
            tex.SetPixels(px); tex.Apply(true, true);
            m = new Material(Mat.Paint("M_PersonBase", Color.white, 0.18f)) { name = "M_Person_" + l.key };
            m.SetTexture("_BaseMap", tex); m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", Color.white);
            m.enableInstancing = false;
            mats[l.key] = m;
            return m;
        }

        // ---------------------------------------------------------------- skinned mesh builder
        class SB
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<BoneWeight> w = new List<BoneWeight>();
            public readonly List<int> t = new List<int>();

            int Add(Vector3 p, Vector2 u, BoneWeight bw) { v.Add(p); uv.Add(u); w.Add(bw); return v.Count - 1; }

            void Tri(int a, int b, int c, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), outward) < 0f) { int s = b; b = c; c = s; }
                t.Add(a); t.Add(b); t.Add(c);
            }

            /// Elliptical lathe through rings (y, rx, rz) around (cx, cz); theta 0 = front (+z). Partial shells can be double-sided.
            public void Lathe(float cx, float cz, IList<Vector3> rings, int segs, float a0, float a1, int cell, bool pattern,
                              System.Func<Vector3, BoneWeight> wf, bool doubleSided = false, bool capBottom = false)
            {
                for (int side = 0; side < (doubleSided ? 2 : 1); side++)
                {
                    int start = v.Count;
                    for (int r = 0; r < rings.Count; r++)
                        for (int j = 0; j <= segs; j++)
                        {
                            float th = Mathf.Lerp(a0, a1, j / (float)segs);
                            var p = new Vector3(cx + Mathf.Sin(th) * rings[r].y, rings[r].x, cz + Mathf.Cos(th) * rings[r].z);
                            Add(p, pattern ? InCell(cell, j / (float)segs * 3f, r / (float)(rings.Count - 1)) : Cell(cell), wf(p));
                        }
                    for (int r = 0; r < rings.Count - 1; r++)
                        for (int j = 0; j < segs; j++)
                        {
                            int a = start + r * (segs + 1) + j, b = a + 1, d = a + segs + 1, c = d + 1;
                            float th = Mathf.Lerp(a0, a1, (j + 0.5f) / segs);
                            var o = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
                            if (side == 1) o = -o;
                            Tri(a, b, c, o); Tri(a, c, d, o);
                        }
                    if (capBottom && side == 0)
                    {
                        var r0 = rings[0];
                        int ctr = Add(new Vector3(cx, r0.x, cz), Cell(cell), wf(new Vector3(cx, r0.x, cz)));
                        for (int j = 0; j < segs; j++) Tri(ctr, start + j, start + j + 1, Vector3.down);
                    }
                }
            }

            public void Ellipsoid(Vector3 c, Vector3 r, int segs, int rings, int cell, System.Func<Vector3, BoneWeight> wf, float phiMax = Mathf.PI)
            {
                // phi is measured from the top pole: PI = the whole ellipsoid, less = only a cap (hair, the headdress crown)
                var list = new List<Vector3>();
                for (int i = 0; i <= rings; i++)
                {
                    float phi = Mathf.Lerp(phiMax, 0f, i / (float)rings);
                    list.Add(new Vector3(c.y + Mathf.Cos(phi) * r.y, Mathf.Sin(phi) * r.x + 1e-4f, Mathf.Sin(phi) * r.z + 1e-4f));
                }
                Lathe(c.x, c.z, list, segs, 0f, Mathf.PI * 2f, cell, false, wf);
            }

            /// A tube between two points (arms, legs), radius r0 -> r1, closed at the far end.
            public void Tube(Vector3 p0, Vector3 p1, float r0, float r1, int segs, int cell, System.Func<Vector3, BoneWeight> wf)
            {
                Vector3 ax = (p1 - p0).normalized;
                Vector3 u = Vector3.Cross(ax, Mathf.Abs(ax.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 w2 = Vector3.Cross(ax, u);
                int start = v.Count;
                for (int r = 0; r < 2; r++)
                    for (int j = 0; j <= segs; j++)
                    {
                        float th = j / (float)segs * Mathf.PI * 2f;
                        Vector3 p = (r == 0 ? p0 : p1) + (u * Mathf.Cos(th) + w2 * Mathf.Sin(th)) * (r == 0 ? r0 : r1);
                        Add(p, Cell(cell), wf(p));
                    }
                for (int j = 0; j < segs; j++)
                {
                    int a = start + j, b = a + 1, d = a + segs + 1, c = d + 1;
                    float th = (j + 0.5f) / segs * Mathf.PI * 2f;
                    Vector3 o = u * Mathf.Cos(th) + w2 * Mathf.Sin(th);
                    Tri(a, b, c, o); Tri(a, c, d, o);
                }
                int e0 = Add(p0, Cell(cell), wf(p0)), e1 = Add(p1, Cell(cell), wf(p1));
                for (int j = 0; j < segs; j++)
                {
                    Tri(e0, start + j, start + j + 1, -ax);
                    Tri(e1, start + segs + 1 + j, start + segs + 2 + j, ax);
                }
            }

            public void Box(Vector3 c, Vector3 s, Quaternion q, int cell, System.Func<Vector3, BoneWeight> wf)
            {
                Vector3 h = s * 0.5f;
                Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var f in n)
                {
                    Vector3 a = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 b = Vector3.Cross(f, a);
                    Vector3 fc = Vector3.Scale(f, h);
                    Vector3 ea = Vector3.Scale(a, h), eb = Vector3.Scale(b, h);
                    Vector3[] corners = { fc - ea - eb, fc + ea - eb, fc + ea + eb, fc - ea + eb };
                    int i0 = v.Count;
                    foreach (var k in corners) { var p = c + q * k; Add(p, Cell(cell), wf(p)); }
                    Tri(i0, i0 + 1, i0 + 2, q * f); Tri(i0, i0 + 2, i0 + 3, q * f);
                }
            }

            public void Torus(Vector3 c, float rx, float rz, float tube, int segs, int cell, System.Func<Vector3, BoneWeight> wf)
            {
                int start = v.Count, ts = 6;
                for (int j = 0; j <= segs; j++)
                {
                    float th = j / (float)segs * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
                    Vector3 mid = c + new Vector3(dir.x * rx, 0f, dir.z * rz);
                    for (int k = 0; k <= ts; k++)
                    {
                        float ph = k / (float)ts * Mathf.PI * 2f;
                        Vector3 p = mid + (dir * Mathf.Cos(ph) + Vector3.up * Mathf.Sin(ph)) * tube;
                        Add(p, Cell(cell), wf(p));
                    }
                }
                for (int j = 0; j < segs; j++)
                    for (int k = 0; k < ts; k++)
                    {
                        int a = start + j * (ts + 1) + k, b = a + 1, d = a + ts + 1, e = d + 1;
                        float th = (j + 0.5f) / segs * Mathf.PI * 2f, ph = (k + 0.5f) / ts * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));
                        Vector3 o = dir * Mathf.Cos(ph) + Vector3.up * Mathf.Sin(ph);
                        Tri(a, b, e, o); Tri(a, e, d, o);
                    }
            }
        }

        static BoneWeight One(B b) => new BoneWeight { boneIndex0 = (int)b, weight0 = 1f };
        static BoneWeight Two(B a, B b, float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0.001f) return One(a);
            if (t >= 0.999f) return One(b);
            return new BoneWeight { boneIndex0 = (int)a, weight0 = 1f - t, boneIndex1 = (int)b, weight1 = t };
        }

        /// The torso/robe weighting: feet -> hips -> spine -> chest -> neck by height (a long dishdasha has no legs of its own).
        static BoneWeight TorsoW(Vector3 p)
        {
            float y = p.y;
            if (y < 0.55f) return One(B.Root);
            if (y < 0.95f) return Two(B.Root, B.Hips, (y - 0.55f) / 0.4f);
            if (y < 1.12f) return Two(B.Hips, B.Spine, (y - 0.95f) / 0.17f);
            if (y < 1.28f) return Two(B.Spine, B.Chest, (y - 1.12f) / 0.16f);
            if (y < 1.47f) return One(B.Chest);
            return Two(B.Chest, B.Neck, (y - 1.47f) / 0.05f);
        }

        static Mesh MeshFor(Look l)
        {
            if (meshes.TryGetValue(l.key, out var mesh)) return mesh;
            var s = new SB();
            const int S = 14;

            if (!l.casual)
            {
                // Dishdasha: hem to collar, slightly flared at the ankle
                s.Lathe(0f, 0f, new[] {
                    new Vector3(0.035f, 0.265f, 0.235f), new Vector3(0.30f, 0.240f, 0.205f), new Vector3(0.60f, 0.207f, 0.168f),
                    new Vector3(0.90f, 0.190f, 0.146f), new Vector3(1.05f, 0.186f, 0.137f), new Vector3(1.25f, 0.202f, 0.138f),
                    new Vector3(1.38f, 0.206f, 0.132f), new Vector3(1.45f, 0.172f, 0.112f), new Vector3(1.495f, 0.066f, 0.062f), new Vector3(1.525f, 0.056f, 0.056f) },
                    S, 0f, Mathf.PI * 2f, Cloth, false, TorsoW, false, true);
                // sandals peeking from under the hem
                s.Box(new Vector3(-0.085f, 0.02f, 0.17f), new Vector3(0.085f, 0.04f, 0.12f), Quaternion.identity, Leather, p => One(B.Root));
                s.Box(new Vector3(0.085f, 0.02f, 0.17f), new Vector3(0.085f, 0.04f, 0.12f), Quaternion.identity, Leather, p => One(B.Root));
            }
            else
            {
                // 80s casual: tucked-in shirt, belt, flared trousers, shoes
                s.Lathe(0f, 0f, new[] {
                    new Vector3(0.86f, 0.176f, 0.13f), new Vector3(1.05f, 0.183f, 0.135f), new Vector3(1.25f, 0.200f, 0.138f),
                    new Vector3(1.38f, 0.205f, 0.132f), new Vector3(1.45f, 0.172f, 0.112f), new Vector3(1.495f, 0.07f, 0.065f), new Vector3(1.525f, 0.058f, 0.058f) },
                    S, 0f, Mathf.PI * 2f, Cloth, false, TorsoW, false, true);
                s.Lathe(0f, 0f, new[] { new Vector3(0.88f, 0.18f, 0.133f), new Vector3(0.93f, 0.181f, 0.134f) }, S, 0f, Mathf.PI * 2f, Leather, false, TorsoW);
                s.Lathe(0f, 0f, new[] { new Vector3(0.74f, 0.17f, 0.125f), new Vector3(0.88f, 0.178f, 0.131f) }, S, 0f, Mathf.PI * 2f, Cloth2, false, p => One(B.Hips), false, true);
                foreach (int sd in new[] { -1, 1 })
                {
                    var th = sd < 0 ? B.ThighL : B.ThighR; var sh = sd < 0 ? B.ShinL : B.ShinR;
                    s.Tube(new Vector3(sd * 0.09f, 0.90f, 0f), new Vector3(sd * 0.092f, 0.48f, 0.005f), 0.085f, 0.06f, 10, Cloth2, p => One(th));
                    s.Tube(new Vector3(sd * 0.092f, 0.52f, 0.005f), new Vector3(sd * 0.095f, 0.07f, 0f), 0.058f, 0.068f, 10, Cloth2, p => One(sh));   // 80s flares
                    s.Box(new Vector3(sd * 0.095f, 0.04f, 0.04f), new Vector3(0.095f, 0.08f, 0.25f), Quaternion.identity, Black, p => One(sh));
                }
            }

            if (l.bisht)   // the older man's cloak, open at the front
                s.Lathe(0f, -0.005f, new[] {
                    new Vector3(0.20f, 0.300f, 0.250f), new Vector3(0.50f, 0.285f, 0.215f), new Vector3(0.90f, 0.255f, 0.182f),
                    new Vector3(1.20f, 0.245f, 0.168f), new Vector3(1.40f, 0.238f, 0.158f), new Vector3(1.475f, 0.205f, 0.13f) },
                    S, 0.55f, Mathf.PI * 2f - 0.55f, Cloth2, false, TorsoW, true);

            // Arms: shoulder cap, sleeve (long for the dishdasha, short for a shirt), forearm, hand
            foreach (int sd in new[] { -1, 1 })
            {
                var ua = sd < 0 ? B.ArmL : B.ArmR; var fa = sd < 0 ? B.ForeL : B.ForeR;
                float x = sd * 0.205f;
                s.Ellipsoid(new Vector3(sd * 0.19f, 1.415f, 0f), new Vector3(0.068f, 0.062f, 0.066f), 10, 6, l.bisht ? Cloth2 : Cloth, p => One(ua));
                s.Tube(new Vector3(x, 1.43f, 0f), new Vector3(x, 1.13f, 0f), 0.062f, 0.055f, 10, l.bisht ? Cloth2 : Cloth, p => One(ua));
                bool shortSleeve = l.casual;
                s.Tube(new Vector3(x, 1.18f, 0f), new Vector3(x, 0.90f, 0.012f), shortSleeve ? 0.043f : 0.052f, shortSleeve ? 0.036f : 0.047f, 10, shortSleeve ? Skin : Cloth, p => One(fa));
                if (shortSleeve) s.Tube(new Vector3(x, 1.40f, 0f), new Vector3(x, 1.24f, 0f), 0.066f, 0.062f, 10, Cloth, p => One(ua));
                s.Ellipsoid(new Vector3(x, 0.85f, 0.014f), new Vector3(0.033f, 0.058f, 0.044f), 8, 5, Skin, p => One(fa));
            }

            // Neck and head
            s.Tube(new Vector3(0f, 1.47f, -0.005f), new Vector3(0f, 1.60f, 0f), 0.05f, 0.048f, 10, Skin, p => One(B.Neck));
            System.Func<Vector3, BoneWeight> headW = p => One(B.Head);
            s.Ellipsoid(new Vector3(0f, 1.665f, 0.005f), new Vector3(0.087f, 0.112f, 0.100f), 14, 9, Skin, headW);
            // the face: rounded features rather than blocks, so it reads as a face at a few metres
            s.Ellipsoid(new Vector3(0f, 1.700f, 0.084f), new Vector3(0.074f, 0.013f, 0.018f), 10, 5, Skin, headW);                       // brow ridge
            s.Ellipsoid(new Vector3(0f, 1.657f, 0.098f), new Vector3(0.013f, 0.027f, 0.017f), 8, 6, Skin, headW);                        // nose bridge
            s.Ellipsoid(new Vector3(0f, 1.637f, 0.110f), new Vector3(0.016f, 0.013f, 0.013f), 8, 5, Skin, headW);                        // nose tip
            foreach (int sd in new[] { -1, 1 })
            {
                s.Ellipsoid(new Vector3(sd * 0.087f, 1.66f, -0.002f), new Vector3(0.013f, 0.029f, 0.021f), 8, 5, Skin, headW);          // ears
                s.Ellipsoid(new Vector3(sd * 0.052f, 1.638f, 0.074f), new Vector3(0.026f, 0.02f, 0.022f), 8, 5, Skin, headW);           // cheekbones
                s.Ellipsoid(new Vector3(sd * 0.033f, 1.683f, 0.088f), new Vector3(0.0145f, 0.0075f, 0.009f), 8, 5, White, headW);       // eyes
                s.Ellipsoid(new Vector3(sd * 0.033f, 1.683f, 0.0935f), new Vector3(0.0062f, 0.0062f, 0.005f), 8, 5, Black, headW);     // irises
                s.Box(new Vector3(sd * 0.034f, 1.703f, 0.097f), new Vector3(0.03f, 0.007f, 0.008f), Quaternion.Euler(0, 0, sd * -6f), Hair, headW);   // brows
            }
            s.Ellipsoid(new Vector3(0f, 1.627f, 0.097f), new Vector3(0.033f, 0.0085f, 0.009f), 10, 5, Hair, headW);                     // moustache
            s.Ellipsoid(new Vector3(0f, 1.611f, 0.093f), new Vector3(0.021f, 0.0062f, 0.007f), 8, 5, Lip, headW);                       // lips
            if (l.beard)
                s.Ellipsoid(new Vector3(0f, 1.598f, 0.022f), new Vector3(0.083f, 0.058f, 0.078f), 12, 6, Hair, headW);

            if (l.head == Headwear.Bare)
            {
                // full late-80s hair
                // crown cap stops above the brows; the back-of-head mass sits behind the face
                s.Ellipsoid(new Vector3(0f, 1.672f, -0.004f), new Vector3(0.096f, 0.12f, 0.108f), 14, 5, Hair, headW, Mathf.PI * 0.40f);
                s.Ellipsoid(new Vector3(0f, 1.668f, -0.032f), new Vector3(0.093f, 0.116f, 0.088f), 14, 6, Hair, headW, Mathf.PI * 0.64f);
            }
            else
            {
                int cell = l.head == Headwear.Shemagh ? Check : White;
                bool pat = l.head == Headwear.Shemagh;
                System.Func<Vector3, BoneWeight> gw = p => p.y > 1.56f ? One(B.Head) : Two(B.Chest, B.Head, (p.y - 1.44f) / 0.12f);
                // the cap of the headdress (closed) and the drape down the sides and back, open at the face
                s.Ellipsoid(new Vector3(0f, 1.69f, -0.004f), new Vector3(0.102f, 0.105f, 0.114f), 14, 5, cell, gw, Mathf.PI * 0.5f);
                s.Lathe(0f, -0.012f, new[] {
                    new Vector3(1.40f, 0.215f, 0.165f), new Vector3(1.47f, 0.19f, 0.155f), new Vector3(1.53f, 0.15f, 0.14f),
                    new Vector3(1.60f, 0.122f, 0.13f), new Vector3(1.66f, 0.112f, 0.124f), new Vector3(1.70f, 0.104f, 0.118f) },
                    12, 0.78f, Mathf.PI * 2f - 0.78f, cell, pat, gw, true);
                // the long tail at the back
                s.Lathe(0f, -0.02f, new[] { new Vector3(1.24f, 0.17f, 0.15f), new Vector3(1.40f, 0.215f, 0.165f) },
                    8, Mathf.PI - 0.95f, Mathf.PI + 0.95f, cell, pat, p => Two(B.Chest, B.Head, 0.15f), true);
                // agal: two black cords round the crown
                s.Torus(new Vector3(0f, 1.742f, -0.004f), 0.099f, 0.111f, 0.0115f, 18, Black, headW);
                s.Torus(new Vector3(0f, 1.763f, -0.004f), 0.093f, 0.104f, 0.0105f, 18, Black, headW);
            }

            mesh = new Mesh { name = "DK_Person_" + l.key };
            mesh.SetVertices(s.v);
            mesh.SetUVs(0, s.uv);
            mesh.boneWeights = s.w.ToArray();
            mesh.SetTriangles(s.t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            meshes[l.key] = mesh;
            return mesh;
        }

        static Material PropMaterial()
        {
            if (propMat != null) return propMat;
            propMat = MaterialFor(new Look { key = "props" });
            return propMat;
        }

        /// Builds one person at 'pos' facing 'yaw' (degrees), scaled to height 'h' metres.
        public static Person Build(Look l, Transform parent, Vector3 pos, float yaw, float h, bool shadows)
        {
            var go = new GameObject("Person_" + l.key);
            go.transform.SetParent(parent, false);
            var bones = new Transform[(int)B.Count];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = i == 0 ? new GameObject("Root").transform : new GameObject(((B)i).ToString()).transform;
                bones[i].SetParent(i == 0 ? go.transform : bones[Parent[i]], false);
                bones[i].localPosition = i == 0 ? BonePos[0] : BonePos[i] - BonePos[Parent[i]];
            }
            var mesh = MeshFor(l);
            if (mesh.bindposes == null || mesh.bindposes.Length != bones.Length)
            {
                var bp = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) bp[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
                mesh.bindposes = bp;
            }
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[0];
            smr.sharedMaterial = MaterialFor(l);
            smr.quality = SkinQuality.Bone2;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(new Vector3(0f, 1.0f, 0f), new Vector3(1.6f, 2.6f, 1.6f));
            smr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            smr.receiveShadows = true;

            var p = new Person { go = go, root = bones[0], bones = bones, look = l, smr = smr, propKind = l.prop };
            p.rest = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) p.rest[i] = bones[i].localRotation;
            if (l.prop != Prop.None) p.prop = BuildProp(l.prop, bones[(int)B.ForeR]);

            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * (h / 1.75f);
            return p;
        }

        static Transform BuildProp(Prop kind, Transform fore)
        {
            var k = new SB();
            System.Func<Vector3, BoneWeight> w0 = q => One(B.Root);
            switch (kind)
            {
                case Prop.Camcorder:   // shoulder-style VHS camcorder: body, lens barrel, viewfinder, handle
                    k.Box(new Vector3(0f, 0f, 0f), new Vector3(0.10f, 0.13f, 0.30f), Quaternion.identity, 8, w0);
                    k.Tube(new Vector3(0f, 0.01f, 0.15f), new Vector3(0f, 0.01f, 0.26f), 0.045f, 0.05f, 10, 8, w0);
                    k.Box(new Vector3(0f, 0.01f, 0.262f), new Vector3(0.07f, 0.07f, 0.006f), Quaternion.identity, 9, w0);
                    k.Box(new Vector3(-0.07f, 0.06f, 0.02f), new Vector3(0.05f, 0.05f, 0.09f), Quaternion.identity, 8, w0);
                    k.Box(new Vector3(0f, 0.09f, 0.0f), new Vector3(0.03f, 0.03f, 0.2f), Quaternion.identity, 11, w0);
                    k.Box(new Vector3(0.052f, -0.01f, -0.02f), new Vector3(0.004f, 0.06f, 0.12f), Quaternion.identity, 10, w0);   // red/gold logo stripe
                    break;
                case Prop.FlashCamera:   // 35 mm compact with a flash bar on top
                    k.Box(Vector3.zero, new Vector3(0.13f, 0.075f, 0.05f), Quaternion.identity, 8, w0);
                    k.Tube(new Vector3(0f, 0f, 0.025f), new Vector3(0f, 0f, 0.055f), 0.024f, 0.022f, 10, 13, w0);
                    k.Box(new Vector3(0.035f, 0.055f, 0f), new Vector3(0.05f, 0.035f, 0.035f), Quaternion.identity, 5, w0);
                    break;
                case Prop.Flag:   // a white ghutra held by one corner, flapping (shaped by Spectator)
                    for (int i = 0; i < 6; i++)
                    {
                        float y0 = i * 0.11f, y1 = (i + 1) * 0.11f;
                        k.Box(new Vector3(0f, (y0 + y1) * 0.5f + 0.05f, 0.25f), new Vector3(0.012f, 0.11f, 0.5f), Quaternion.identity, 5, w0);
                    }
                    break;
            }
            var mesh = new Mesh { name = "DK_Prop_" + kind };
            mesh.SetVertices(k.v); mesh.SetUVs(0, k.uv); mesh.SetTriangles(k.t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Prop_" + kind);
            go.transform.SetParent(fore, false);
            go.transform.localPosition = new Vector3(0f, -0.32f, 0.03f);   // in the hand
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = PropMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        // ---------------------------------------------------------------- the 1987 crowd
        static readonly Color[] WinterThobes = { new Color(0.78f, 0.74f, 0.66f), new Color(0.52f, 0.55f, 0.58f), new Color(0.42f, 0.36f, 0.30f), new Color(0.70f, 0.72f, 0.74f) };
        static readonly Color[] Shirts = { new Color(0.80f, 0.36f, 0.20f), new Color(0.25f, 0.38f, 0.62f), new Color(0.88f, 0.80f, 0.55f), new Color(0.32f, 0.48f, 0.34f), new Color(0.92f, 0.92f, 0.9f), new Color(0.55f, 0.18f, 0.20f) };
        static readonly Color[] Trousers = { new Color(0.18f, 0.20f, 0.30f), new Color(0.55f, 0.47f, 0.36f), new Color(0.12f, 0.12f, 0.13f), new Color(0.40f, 0.33f, 0.26f) };
        static readonly Color[] Skins = { new Color(0.78f, 0.60f, 0.46f), new Color(0.70f, 0.52f, 0.38f), new Color(0.60f, 0.43f, 0.31f), new Color(0.50f, 0.35f, 0.25f), new Color(0.82f, 0.66f, 0.52f) };

        /// A random spectator look, weighted the way a Salwa crowd in 1987 would look: mostly white dishdasha and ghutra,
        /// red shemaghs, a few winter thobes, young men in shirts and flares, the odd older man in a bisht.
        public static Look RandomLook()
        {
            var l = new Look();
            int skin = Random.Range(0, Skins.Length);
            l.skin = Skins[skin];
            float r = Random.value;
            string kind;
            if (r < 0.46f) { kind = "g"; l.head = Headwear.Ghutra; }
            else if (r < 0.64f) { kind = "s"; l.head = Headwear.Shemagh; }
            else if (r < 0.72f) { kind = "w"; l.head = Random.value < 0.5f ? Headwear.Ghutra : Headwear.Shemagh; int c = Random.Range(0, WinterThobes.Length); l.cloth = WinterThobes[c]; kind += c; }
            else if (r < 0.80f) { kind = "f"; l.head = Headwear.Bare; l.prop = Prop.Flag; }
            else if (r < 0.95f)
            {
                kind = "c"; l.casual = true; l.head = Headwear.Bare; l.beard = Random.value < 0.3f;
                int a = Random.Range(0, Shirts.Length), b = Random.Range(0, Trousers.Length);
                l.cloth = Shirts[a]; l.cloth2 = Trousers[b]; kind += a + "" + b + (l.beard ? "b" : "");
            }
            else { kind = "o"; l.bisht = true; l.cloth2 = Random.value < 0.5f ? new Color(0.20f, 0.15f, 0.11f) : new Color(0.07f, 0.07f, 0.075f); l.hair = new Color(0.62f, 0.60f, 0.58f); kind += l.cloth2.r > 0.1f ? "b" : "k"; }
            if (l.prop == Prop.None && !l.bisht)
            {
                float pr = Random.value;
                if (pr < 0.12f) l.prop = Prop.Camcorder; else if (pr < 0.24f) l.prop = Prop.FlashCamera;
            }
            if (!l.bisht && Random.value < 0.25f) l.beard = false;
            l.key = kind + skin + (l.beard ? "B" : "") + (int)l.prop;
            return l;
        }
    }
}

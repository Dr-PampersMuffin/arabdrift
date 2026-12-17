using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Kuwait Towers (1979) at their real proportions: the 187 m main tower with the big water/restaurant sphere and the
    /// smaller viewing sphere, the 147 m water tower with one sphere and the 113 m slim needle, standing on the coast far to
    /// the north of Salwa so they read through the haze the way they do from the city. The spheres are sheathed in rows of
    /// enamelled steel discs in blues, greens and greys (a generated texture) over a pale steel skin; the shafts are pale
    /// grey concrete tapering to needle points.
    public static partial class SalwaBlockBuilder
    {
        public static readonly Vector3 TowersPos = new Vector3(240f, 0f, 1480f);

        /// The three towers stood somewhere else (a stage's skyline): built as usual, then moved so the main tower is at 'pos'.
        public static Transform TowersAt(Transform root, Vector3 pos)
        {
            var holder = new GameObject("DK_TowersHolder").transform;
            holder.SetParent(root, false);
            KuwaitTowers(holder);
            holder.position = pos - TowersPos;
            return holder;
        }

        static void KuwaitTowers(Transform root)
        {
            var parent = new GameObject("KuwaitTowers").transform;
            parent.SetParent(root, false);
            var shaft = new MeshKit(); var discs = new MeshKit(); var steel = new MeshKit();
            Vector3 main = TowersPos, water = TowersPos + new Vector3(-58f, 0f, 22f), light = TowersPos + new Vector3(-30f, 0f, -30f);

            // shafts: a flared foot, a long gentle taper, needle points
            shaft.Lathe(main, new[] { new Vector2(0f, 0f), new Vector2(7.5f, 0f), new Vector2(5.2f, 6f), new Vector2(4.1f, 40f), new Vector2(3.1f, 100f),
                                      new Vector2(2.2f, 140f), new Vector2(1.1f, 165f), new Vector2(0.25f, 187f), new Vector2(0f, 187.2f) }, 24);
            shaft.Lathe(water, new[] { new Vector2(0f, 0f), new Vector2(6.5f, 0f), new Vector2(4.6f, 6f), new Vector2(3.6f, 40f), new Vector2(2.4f, 100f),
                                       new Vector2(1.0f, 128f), new Vector2(0.2f, 147f), new Vector2(0f, 147.2f) }, 24);
            shaft.Lathe(light, new[] { new Vector2(0f, 0f), new Vector2(3.2f, 0f), new Vector2(2.2f, 5f), new Vector2(1.4f, 50f), new Vector2(0.5f, 95f),
                                       new Vector2(0.12f, 113f), new Vector2(0f, 113.1f) }, 16);
            shaft.ToObject("KT_Shafts", parent, Mat.Paint("M_KT_Shaft", new Color(0.80f, 0.80f, 0.78f), 0.35f));

            // spheres (centre height, radius): main tower 82 m / 16.5 m and 123 m / 10 m, water tower 72 m / 14 m
            Sphere(discs, steel, main + Vector3.up * 82f, 16.5f);
            Sphere(discs, steel, main + Vector3.up * 123f, 10f);
            Sphere(discs, steel, water + Vector3.up * 72f, 14f);
            var dm = Mat.Textured("M_KT_Discs", DiscTexture(), Color.white, 0.82f, Vector2.one);
            dm.SetFloat("_Metallic", 0.55f);
            discs.ToObject("KT_Spheres", parent, dm);
            // the restaurant ring's dark glass band round the upper half of the big sphere
            var band = new MeshKit();
            band.Lathe(main + Vector3.up * 86f, new[] { new Vector2(16.45f, 0f), new Vector2(16.0f, 2.6f) }, 40);
            band.ToObject("KT_Glass", parent, Mat.Paint("M_KT_Glass", new Color(0.06f, 0.09f, 0.12f), 0.92f, 0.3f));
        }

        /// A sphere with proper latitude/longitude UVs so the disc texture wraps once round it.
        static void Sphere(MeshKit discs, MeshKit steel, Vector3 c, float r)
        {
            const int lon = 48, lat = 24;
            for (int i = 0; i < lat; i++)
            {
                float v0 = i / (float)lat, v1 = (i + 1) / (float)lat;
                float p0 = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, v0), p1 = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, v1);
                for (int j = 0; j < lon; j++)
                {
                    float u0 = j / (float)lon, u1 = (j + 1) / (float)lon;
                    float t0 = u0 * Mathf.PI * 2f, t1 = u1 * Mathf.PI * 2f;
                    Vector3 a = c + Pt(p0, t0) * r, b = c + Pt(p0, t1) * r, d = c + Pt(p1, t0) * r, e = c + Pt(p1, t1) * r;
                    Vector3 o = Pt((p0 + p1) * 0.5f, (t0 + t1) * 0.5f);
                    // wind by the outward normal (QuadUv does not fix winding)
                    if (Vector3.Dot(Vector3.Cross(b - a, e - a), o) >= 0f)
                        discs.QuadUv(a, b, e, d, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
                    else
                        discs.QuadUv(a, d, e, b, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                }
            }
        }

        static Vector3 Pt(float phi, float theta) => new Vector3(Mathf.Cos(phi) * Mathf.Cos(theta), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(theta));

        static Texture2D discTex;
        /// Rows of round enamelled discs on a pale steel skin, coloured in spiralling bands of blue, sea green, teal and grey.
        static Texture2D DiscTexture()
        {
            if (discTex != null) return discTex;
            const int W = 1024, H = 512;
            discTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "DK_KT_Discs", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[W * H];
            Color skin = new Color(0.74f, 0.76f, 0.78f);
            Color[] pal = { new Color(0.08f, 0.22f, 0.48f), new Color(0.10f, 0.36f, 0.52f), new Color(0.12f, 0.44f, 0.42f), new Color(0.20f, 0.50f, 0.36f),
                            new Color(0.30f, 0.44f, 0.58f), new Color(0.46f, 0.52f, 0.58f), new Color(0.06f, 0.16f, 0.34f), new Color(0.16f, 0.30f, 0.30f) };
            int rows = 40;
            for (int y = 0; y < H; y++)
            {
                float lat = (y + 0.5f) / H;                       // 0 bottom pole .. 1 top pole
                int row = Mathf.FloorToInt(lat * rows);
                float rowC = (row + 0.5f) / rows;
                float circ = Mathf.Max(0.05f, Mathf.Sin(rowC * Mathf.PI));
                int perRow = Mathf.Max(6, Mathf.RoundToInt(circ * 96f));   // fewer discs per row near the poles: discs stay round
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float colF = u * perRow + (row % 2) * 0.5f;
                    int col = Mathf.FloorToInt(colF);
                    float dx = (colF - col - 0.5f) / perRow * circ * rows * 2f, dy = (lat * rows - row - 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    int band = Mathf.FloorToInt(u * 8f + rowC * 5f + Mathf.Sin(rowC * 9f) * 0.6f);
                    Color disc = pal[((band % pal.Length) + pal.Length) % pal.Length];
                    float n = Mathf.PerlinNoise(col * 0.37f, row * 0.53f);
                    disc = Color.Lerp(disc, pal[(band + 3) % pal.Length], n > 0.7f ? 0.6f : 0f) * Mathf.Lerp(0.9f, 1.08f, n);
                    float edge = Mathf.Clamp01((0.42f - d) * 18f);
                    Color c = Color.Lerp(skin * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f)), disc, edge);
                    c *= 1f + Mathf.Clamp01((0.3f - Mathf.Abs(d - 0.18f)) * 2f) * 0.08f * edge;   // a sheen ring on each disc
                    px[y * W + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }
            discTex.SetPixels(px); discTex.Apply(true, true);
            return discTex;
        }
    }
}

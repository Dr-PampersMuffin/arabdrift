using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The hero roundabout (دوّار الدلّة) dressed as a real 1987 neighbourhood drift spot: the square plaza becomes a
    /// round arena with raised corner pavements (the stands, yellow-and-black kerbs, where the crowd and the parked
    /// cars gather), a grass ring round the dallah, old rubber donuts and oil stains on the tarmac, wooden power poles
    /// with sagging wires, a corner baqala with a hand-painted Arabic sign and street lamps round the circle.
    public static partial class SalwaBlockBuilder
    {
        public const float ArenaOuterR = 31f;
        static readonly List<(Vector3 c, float r)> stands = new List<(Vector3, float)>();
        static Vector3 arenaC;
        static bool arenaBuilt;

        /// True on a raised corner pavement of the hero roundabout (the crowd stands there).
        public static bool OnStand(Vector3 p)
        {
            if (!arenaBuilt) return false;
            float x = p.x - arenaC.x, z = p.z - arenaC.z;
            if (Mathf.Abs(x) > 40f || Mathf.Abs(z) > 40f) return false;
            return Mathf.Abs(x) > 11.5f && Mathf.Abs(z) > 8.5f && x * x + z * z > ArenaOuterR * ArenaOuterR;
        }

        static void HeroArena(Transform root, Vector3 c, float islandR)
        {
            arenaC = c; arenaBuilt = true; stands.Clear();
            var parent = new GameObject("DallahArena").transform;
            parent.SetParent(root, false);
            const float H = 0.16f, R = ArenaOuterR, half = 40f;

            // ---- the four corner pavements (stands)
            var topKit = new MeshKit();
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    float xa = 11.5f, za = 8.5f;
                    float zStart = Mathf.Sqrt(R * R - xa * xa), xEnd = Mathf.Sqrt(R * R - za * za);
                    var poly = new List<Vector2>();
                    int steps = 14;
                    float a0 = Mathf.Atan2(zStart, xa), a1 = Mathf.Atan2(za, xEnd);
                    for (int i = 0; i <= steps; i++) { float a = Mathf.Lerp(a0, a1, i / (float)steps); poly.Add(new Vector2(Mathf.Cos(a) * R, Mathf.Sin(a) * R)); }
                    poly.Add(new Vector2(half, za)); poly.Add(new Vector2(half, half)); poly.Add(new Vector2(xa, half));
                    for (int i = 0; i < poly.Count; i++) poly[i] = new Vector2(poly[i].x * sx, poly[i].y * sz);
                    // top
                    var tris = MeshKit.Triangulate(poly);
                    for (int i = 0; i < tris.Count; i += 3)
                    {
                        Vector3 A = c + new Vector3(poly[tris[i]].x, H, poly[tris[i]].y), B = c + new Vector3(poly[tris[i + 1]].x, H, poly[tris[i + 1]].y), C = c + new Vector3(poly[tris[i + 2]].x, H, poly[tris[i + 2]].y);
                        pavingKit.Tri(A, B, C, Vector3.up);
                        topKit.Tri(A, B, C, Vector3.up);
                    }
                    // kerb faces on every edge that meets the road, painted yellow/black along the arc
                    for (int i = 0; i < poly.Count; i++)
                    {
                        var p0 = poly[i]; var p1 = poly[(i + 1) % poly.Count];
                        if (Mathf.Abs(p0.x) >= half - 0.01f && Mathf.Abs(p1.x) >= half - 0.01f) continue;   // plaza edge: meets the block
                        if (Mathf.Abs(p0.y) >= half - 0.01f && Mathf.Abs(p1.y) >= half - 0.01f) continue;
                        Vector3 q0 = c + new Vector3(p0.x, 0f, p0.y), q1 = c + new Vector3(p1.x, 0f, p1.y);
                        Vector3 mid = (q0 + q1) * 0.5f - c; mid.y = 0f;
                        Vector3 edge = q1 - q0; Vector3 nrm = Vector3.Cross(Vector3.up, edge).normalized;
                        if (Vector3.Dot(nrm, -mid) < 0f) nrm = -nrm;            // faces the road
                        bool arc = i < steps;
                        var kit = arc ? ((i % 2 == 0) ? kerbYellow : kerbBlack) : kerbBlack;
                        if (!arc)
                        {
                            // straight kerbs along the side roads: stripes every 1.2 m
                            int n = Mathf.Max(1, Mathf.RoundToInt(edge.magnitude / 1.2f));
                            for (int s = 0; s < n; s++)
                            {
                                Vector3 a = Vector3.Lerp(q0, q1, s / (float)n), b = Vector3.Lerp(q0, q1, (s + 1f) / n);
                                ((s % 2 == 0) ? kerbYellow : kerbBlack).Quad(a + Vector3.up * 0.02f, b + Vector3.up * 0.02f, b + Vector3.up * (H + 0.003f), a + Vector3.up * (H + 0.003f), nrm);
                            }
                        }
                        else kit.Quad(q0 + Vector3.up * 0.02f, q1 + Vector3.up * 0.02f, q1 + Vector3.up * (H + 0.003f), q0 + Vector3.up * (H + 0.003f), nrm);
                        collKit.Box((q0 + q1) * 0.5f + Vector3.up * H * 0.5f, new Vector3(edge.magnitude + 0.05f, H, 0.3f), Quaternion.LookRotation(nrm));
                    }
                    stands.Add((c + new Vector3(sx, 0f, sz).normalized * (R + 5f), 6f));
                }

            // the pavement tops are solid: a car that jumps the kerb rides on them
            var topGo = new GameObject("StandTops");
            topGo.transform.SetParent(parent, false);
            topGo.AddComponent<MeshCollider>().sharedMesh = topKit.ToMesh("StandTops");
            topGo.AddComponent<SurfaceType>();

            // ---- grass ring round the dallah plinth (municipal planting of the 80s) and a low shrub border
            var grass = new MeshKit();
            grass.Ring(c + Vector3.up * 0.252f, 4.2f, islandR - 0.6f, 48);
            var gmat = Mat.Paint("M_RoundaboutGrass", new Color(0.30f, 0.42f, 0.18f), 0.08f);
            grass.ToObject("IslandGrass", parent, gmat);
            var shrubs = new MeshKit();
            int nShrub = 36;
            for (int i = 0; i < nShrub; i++)
            {
                float a = i / (float)nShrub * Mathf.PI * 2f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (islandR - 1.3f) + Vector3.up * 0.25f;
                float s = Random.Range(0.55f, 0.85f);
                shrubs.Lathe(p, new[] { new Vector2(0f, 0f), new Vector2(s * 0.8f, 0.05f), new Vector2(s, s * 0.5f), new Vector2(s * 0.7f, s * 0.95f), new Vector2(0f, s * 1.05f) }, 9);
            }
            shrubs.ToObject("IslandShrubs", parent, Mat.Paint("M_Shrub", new Color(0.20f, 0.30f, 0.12f), 0.05f));

            // ---- rubber: old donuts and S-marks burnt into the ring road, and dark oil drips in the lanes
            var rubber = new MeshKit();
            for (int d = 0; d < 16; d++)
            {
                float r = Random.Range(islandR + 3.5f, R - 3f);
                float start = Random.Range(0f, Mathf.PI * 2f), len = Random.Range(1.2f, 4.5f);
                float wob = Random.Range(0.3f, 1.1f), track = 1.45f;
                for (int side = -1; side <= 1; side += 2)
                {
                    int segs = Mathf.CeilToInt(len * r / 0.8f);
                    for (int k = 0; k < segs; k++)
                    {
                        float t0 = start + len * k / segs, t1 = start + len * (k + 1) / segs;
                        float rr0 = r + side * track * 0.5f + Mathf.Sin(t0 * 3f + d) * wob, rr1 = r + side * track * 0.5f + Mathf.Sin(t1 * 3f + d) * wob;
                        float w = 0.24f * Mathf.Lerp(1f, 0.4f, Mathf.Abs(k / (float)segs - 0.5f) * 2f);
                        Vector3 e0 = new Vector3(Mathf.Cos(t0), 0f, Mathf.Sin(t0)), e1 = new Vector3(Mathf.Cos(t1), 0f, Mathf.Sin(t1));
                        float y = 0.0245f + d * 0.00005f;
                        rubber.Quad(c + e0 * (rr0 - w) + Vector3.up * y, c + e1 * (rr1 - w) + Vector3.up * y, c + e1 * (rr1 + w) + Vector3.up * y, c + e0 * (rr0 + w) + Vector3.up * y, Vector3.up);
                    }
                }
            }
            var rmat = TyreFX.ParticleMaterial("M_ArenaRubber", Texture2D.whiteTexture, new Color(0.03f, 0.028f, 0.025f, 0.38f));
            var rgo = rubber.ToObject("RubberMarks", parent, rmat);
            rgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var oil = new MeshKit();
            for (int i = 0; i < 26; i++)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(islandR + 2f, R - 1.5f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0.0262f, Mathf.Sin(a) * r);
                float s = Random.Range(0.4f, 1.3f);
                oil.Ring(p, 0.02f, s, 10);
            }
            var omat = TyreFX.ParticleMaterial("M_ArenaOil", Texture2D.whiteTexture, new Color(0.05f, 0.045f, 0.04f, 0.22f));
            oil.ToObject("OilStains", parent, omat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---- wooden power poles with crossarms and sagging wires along the stands' outer edges
            var poles = new MeshKit(); var wires = new MeshKit();
            var polePts = new List<Vector3>();
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    polePts.Add(c + new Vector3(sx * 13.2f, H, sz * 38.5f));
                    polePts.Add(c + new Vector3(sx * 38.5f, H, sz * 10.2f));
                }
            foreach (var b in polePts)
            {
                poles.Lathe(b, new[] { new Vector2(0f, 0f), new Vector2(0.17f, 0f), new Vector2(0.13f, 9.5f), new Vector2(0f, 9.6f) }, 8);
                poles.Box(b + Vector3.up * 8.9f, new Vector3(2.4f, 0.14f, 0.14f), Quaternion.LookRotation((c - b).normalized));
                poles.Box(b + Vector3.up * 8.2f, new Vector3(1.6f, 0.12f, 0.12f), Quaternion.LookRotation((c - b).normalized));
                collKit.Box(b + Vector3.up * 1.5f, new Vector3(0.35f, 3f, 0.35f));
            }
            // wires between neighbouring poles round the square (a slack catenary)
            var ring = new List<Vector3>(polePts);
            ring.Sort((p, q) => Mathf.Atan2(p.z - c.z, p.x - c.x).CompareTo(Mathf.Atan2(q.z - c.z, q.x - c.x)));
            for (int i = 0; i < ring.Count; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % ring.Count];
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized);
                for (int w = -1; w <= 1; w++)
                {
                    Vector3 off = side * (w * 0.9f) + Vector3.up * 8.95f;
                    float span = (b - a).magnitude, sag = span * 0.035f;
                    int segs = 14; Vector3 prev = a + off;
                    for (int k = 1; k <= segs; k++)
                    {
                        float t = k / (float)segs;
                        Vector3 p = Vector3.Lerp(a, b, t) + off + Vector3.down * sag * 4f * t * (1f - t);
                        wires.Box((prev + p) * 0.5f, new Vector3(0.025f, 0.025f, (p - prev).magnitude + 0.02f), Quaternion.LookRotation(p - prev));
                        prev = p;
                    }
                }
            }
            poles.ToObject("PowerPoles", parent, Mat.Textured("M_PoleWood", TextureKit.Trunk, new Color(0.55f, 0.47f, 0.40f), 0.1f, new Vector2(1f, 3f)));
            var wgo = wires.ToObject("PowerWires", parent, Mat.Paint("M_Wire", new Color(0.05f, 0.05f, 0.05f), 0.3f));
            wgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---- the corner baqala (NE stand): a small block shop with a hand-painted sign, a shutter and crates
            Baqala(parent, c + new Vector3(33.5f, H, 33.5f), Quaternion.LookRotation(new Vector3(-1f, 0f, -1f).normalized));

            // ---- lamps round the circle, on the stands (the existing sodium lamp head)
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    Vector3 b = c + new Vector3(sx, 0f, sz).normalized * (R + 1.4f) + Vector3.up * H;
                    Vector3 inward = (c - b); inward.y = 0f; inward.Normalize();
                    var pole = new MeshKit();
                    pole.Lathe(b, new[] { new Vector2(0, 0), new Vector2(0.16f, 0), new Vector2(0.11f, 1.0f), new Vector2(0.08f, 9f), new Vector2(0, 9.05f) }, 8);
                    pole.Box(b + inward * 0.9f + Vector3.up * 8.9f, new Vector3(0.1f, 0.1f, 1.8f), Quaternion.LookRotation(inward));
                    pole.ToObject("ArenaLampPole", parent, Mat.Paint("M_LampPole", new Color(0.55f, 0.55f, 0.52f), 0.45f, 0.6f));
                    collKit.Box(b + Vector3.up * 1.5f, new Vector3(0.3f, 3f, 0.3f));
                    var head = new GameObject("Lamp");
                    head.transform.SetParent(parent, false);
                    head.transform.position = b + inward * 1.75f + Vector3.up * 8.8f;
                    head.transform.rotation = Quaternion.LookRotation(inward);
                    var hk = new MeshKit(); hk.Box(Vector3.zero, new Vector3(0.32f, 0.18f, 0.7f));
                    head.AddComponent<MeshFilter>().sharedMesh = hk.ToMesh("LampHead");
                    var mr = head.AddComponent<MeshRenderer>();
                    var sl = head.AddComponent<StreetLamp>(); sl.bulb = mr;
                    var lgo = new GameObject("Pool"); lgo.transform.SetParent(head.transform, false);
                    lgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    var l = lgo.AddComponent<Light>();
                    l.type = LightType.Spot; l.range = 26f; l.spotAngle = 130f; l.innerSpotAngle = 60f;
                    l.intensity = 150f; l.color = new Color(1f, 0.6f, 0.26f); l.shadows = LightShadows.None;
                    sl.lamp = l; sl.SetOn(false);
                }
        }

        static void Baqala(Transform parent, Vector3 at, Quaternion facing)
        {
            var shop = new GameObject("Baqala").transform;
            shop.SetParent(parent, false);
            shop.SetPositionAndRotation(at, facing);
            // shell: 5 x 3.4 m, 3.2 m tall, plaster, a flat roof with a parapet, a rolled-up shutter over the door
            var shell = new MeshKit();
            shell.Box(new Vector3(0f, 1.6f, -1.7f), new Vector3(5f, 3.2f, 3.4f));
            shell.Box(new Vector3(0f, 3.3f, -1.7f), new Vector3(5.2f, 0.2f, 3.6f));
            var sgo = shell.ToObject("Shell", shop, Mat.Textured("M_BaqalaWall", TextureKit.Plaster, new Color(0.90f, 0.85f, 0.74f), 0.1f, new Vector2(0.35f, 0.35f)));
            sgo.AddComponent<BoxCollider>();
            var dark = new MeshKit();
            dark.Box(new Vector3(-0.8f, 1.15f, 0.01f), new Vector3(2.2f, 2.3f, 0.04f));   // open doorway: the dim shop inside
            dark.Box(new Vector3(1.55f, 1.4f, 0.01f), new Vector3(1.4f, 1.1f, 0.04f));     // window
            dark.ToObject("Openings", shop, Mat.Paint("M_ShopDark", new Color(0.09f, 0.08f, 0.07f), 0.6f));
            var metal = new MeshKit();
            metal.Box(new Vector3(-0.8f, 2.45f, 0.08f), new Vector3(2.4f, 0.32f, 0.22f));  // rolled shutter drum
            for (int i = 0; i < 6; i++) metal.Box(new Vector3(1.55f, 0.95f + i * 0.18f, 0.06f), new Vector3(1.45f, 0.03f, 0.03f));   // window grille
            metal.ToObject("Shutter", shop, Mat.Paint("M_Shutter", new Color(0.42f, 0.44f, 0.42f), 0.35f, 0.6f));
            // the sign board and its painted Arabic lettering
            var board = new MeshKit();
            board.Box(new Vector3(0f, 2.9f, 0.06f), new Vector3(4.8f, 0.7f, 0.08f));
            board.ToObject("SignBoard", shop, Mat.Paint("M_SignGreen", new Color(0.10f, 0.34f, 0.22f), 0.3f));
            var txt = new GameObject("SignText");
            txt.transform.SetParent(shop, false);
            txt.transform.localPosition = new Vector3(0f, 2.9f, 0.115f);
            txt.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = txt.AddComponent<TextMesh>();
            tm.font = UIKit.Black; tm.text = UIKit.Ar("بقالة الدوّار"); tm.fontSize = 96; tm.characterSize = 0.045f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = new Color(0.97f, 0.93f, 0.80f);
            var tmr = txt.GetComponent<MeshRenderer>(); tmr.sharedMaterial = tm.font.material;
            tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // crates of soft-drink bottles and a gas bottle by the door
            var crates = new MeshKit();
            for (int i = 0; i < 5; i++) crates.Box(new Vector3(0.9f + (i % 2) * 0.5f, 0.17f + (i / 2) * 0.32f, 0.5f), new Vector3(0.45f, 0.3f, 0.32f), Quaternion.Euler(0f, Random.Range(-6f, 6f), 0f));
            crates.ToObject("Crates", shop, Mat.Paint("M_Crate", new Color(0.62f, 0.12f, 0.10f), 0.3f));
            var gas = new MeshKit();
            gas.Lathe(new Vector3(-2.1f, 0f, 0.4f), new[] { new Vector2(0, 0), new Vector2(0.17f, 0), new Vector2(0.17f, 0.5f), new Vector2(0.1f, 0.6f), new Vector2(0.04f, 0.68f), new Vector2(0, 0.68f) }, 12);
            gas.ToObject("GasBottle", shop, Mat.Paint("M_GasBottle", new Color(0.78f, 0.62f, 0.18f), 0.4f, 0.3f));
        }
    }
}

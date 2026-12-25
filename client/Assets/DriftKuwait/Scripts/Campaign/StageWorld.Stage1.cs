using UnityEngine;

namespace DriftKuwait
{
    /// Stage 1 dressed from Dr Z's board: the Gulf Road promenade start grid (sea wall and railing on the left,
    /// red and white barriers, tyre stacks, the start gantry and its banner), the corniche S-curves along the sea
    /// wall, and the roundabout clash (full ring of tarmac, raised island with a sail monument, palms, give-way
    /// signs, a zebra at the exit). One-way roads: no centre line. The bay skyline behind the sea is the board's own
    /// panel, far off in the haze.
    public partial class StageWorld
    {
        public static readonly Vector3 S1Ring = new Vector3(760f, 0f, 520f);
        public const float S1RingR = 38f;
        const float S1SeaZ = 871.5f;

        void BuildStage1()
        {
            var root = new GameObject("Stage1_Dressing").transform;
            root.SetParent(transform, false);
            float half = pack.width * 0.5f, L = pack.Length;
            float sEnd = 650f;   // the S-curves end here; the long right-hander inland follows

            // ---- sea wall and promenade railing along the whole front
            var wall = new MeshKit(); var rail = new MeshKit();
            for (float x = -300f; x < 1300f; x += 4f)
            {
                float y = GroundY(new Vector3(x, 0f, S1SeaZ - 2f));
                wall.Box(new Vector3(x + 2f, y - 1.2f, S1SeaZ), new Vector3(4.02f, 2.8f, 1.1f));
                wall.Box(new Vector3(x + 2f, y + 0.12f, S1SeaZ), new Vector3(4.02f, 0.24f, 1.3f));   // coping
                rail.Box(new Vector3(x, y + 0.75f, S1SeaZ - 0.3f), new Vector3(0.08f, 1.0f, 0.08f));
                rail.Box(new Vector3(x + 2f, y + 1.22f, S1SeaZ - 0.3f), new Vector3(4.02f, 0.07f, 0.07f));
                rail.Box(new Vector3(x + 2f, y + 0.7f, S1SeaZ - 0.3f), new Vector3(4.02f, 0.05f, 0.05f));
            }
            wall.ToObject("S1_SeaWall", root, Mat.Paint("M_S1SeaWall", new Color(0.78f, 0.74f, 0.66f), 0.15f));
            rail.ToObject("S1_Railing", root, Mat.Paint("M_S1Rail", new Color(0.86f, 0.87f, 0.88f), 0.6f, 0.7f)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---- red and white concrete barriers both sides, start to the end of the S-curves (solid: a tap is a tap)
            var red = new MeshKit(); var white = new MeshKit(); var tyres = new MeshKit();
            int k = 0;
            for (float d = 2f; d < Mathf.Min(sEnd, L - 2f); d += 2.05f, k++)
            {
                pack.Locate(d, out var p, out var f);
                Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
                var rot = Quaternion.LookRotation(f);
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 b = p + r * s * (half + 1.4f); b.y = GroundY(b);
                    var m = k % 2 == 0 ? red : white;
                    m.Box(b + Vector3.up * 0.2f, new Vector3(0.62f, 0.4f, 2.0f), rot);
                    m.Box(b + Vector3.up * 0.62f, new Vector3(0.3f, 0.46f, 2.0f), rot);
                }
                // tyre stacks on the inland side of the straight
                if (d < 300f && k % 5 == 0)
                {
                    Vector3 b = p + r * (half + 2.6f); b.y = GroundY(b);
                    for (int h = 0; h < 3; h++)
                        tyres.Cylinder(b + Vector3.up * (0.13f + h * 0.27f), Vector3.up, 0.34f, 0.26f, 12);
                }
            }
            // more tyres on the outside of the long right-hander into the roundabout
            for (float d = sEnd + 10f; d < sEnd + 190f && d < L; d += 4.5f)
            {
                pack.Locate(d, out var p, out var f);
                Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
                Vector3 b = p - r * (half + 2.2f); b.y = GroundY(b);
                for (int h = 0; h < 3; h++) tyres.Cylinder(b + Vector3.up * (0.13f + h * 0.27f), Vector3.up, 0.34f, 0.26f, 12);
            }
            Solid(red.ToObject("S1_BarrierR", root, Mat.Paint("M_S1BarrierRed", new Color(0.72f, 0.1f, 0.08f), 0.3f)));
            Solid(white.ToObject("S1_BarrierW", root, Mat.Paint("M_S1BarrierWhite", new Color(0.9f, 0.9f, 0.87f), 0.3f)));
            Solid(tyres.ToObject("S1_Tyres", root, Mat.Paint("M_S1Tyre", new Color(0.06f, 0.06f, 0.06f), 0.15f)));

            // ---- the start: grid boxes, the line, the gantry with its banner
            var paint = new MeshKit();
            pack.Locate(22f, out var lp, out var lf);
            Vector3 lr = Vector3.Cross(Vector3.up, lf).normalized;
            for (int c = 0; c < 10; c++)   // chequered line
                for (int row = 0; row < 2; row++)
                    if ((c + row) % 2 == 0)
                    {
                        Vector3 q = lp + lr * (-half + 1f + c * 2f) + lf * (row * 0.8f) + Vector3.up * 0.06f;
                        paint.Box(q, new Vector3(2f, 0.01f, 0.8f), Quaternion.LookRotation(lf));
                    }
            foreach (float gd in new[] { 14f, 4f })
                foreach (float side in new[] { -4.5f, 4.5f })
                {
                    pack.Locate(gd + (side > 0f ? 0f : -3f), out var gp, out var gf);
                    Vector3 gr = Vector3.Cross(Vector3.up, gf).normalized;
                    Vector3 c0 = gp + gr * side + Vector3.up * 0.06f;
                    var rot = Quaternion.LookRotation(gf);
                    paint.Box(c0 + gf * 2.6f, new Vector3(3.2f, 0.01f, 0.18f), rot);
                    paint.Box(c0 + gf * 1.3f - gr * 1.5f, new Vector3(0.18f, 0.01f, 2.6f), rot);
                    paint.Box(c0 + gf * 1.3f + gr * 1.5f, new Vector3(0.18f, 0.01f, 2.6f), rot);
                }
            paint.ToObject("S1_GridPaint", root, Mat.Paint("M_StagePaint", new Color(0.92f, 0.92f, 0.88f), 0.4f)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Gantry(root, 24f, "تحدّي الكورنيش", new Color(0.62f, 0.08f, 0.07f));

            // ---- day lamps along the promenade (the board's tall street lamps)
            var steel = new MeshKit();
            if (!Atmosphere.IsNight)
                for (float d = 30f; d < sEnd; d += 46f)
                {
                    pack.Locate(d, out var p, out var f);
                    Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
                    Vector3 b = p + r * (half + 3.4f); b.y = GroundY(b);
                    var rot = Quaternion.LookRotation(-r);
                    steel.Box(b + Vector3.up * 5f, new Vector3(0.24f, 10f, 0.24f), rot);
                    steel.Box(b + Vector3.up * 9.9f - r * 1.4f, new Vector3(0.14f, 0.14f, 2.9f), rot);
                    steel.Box(b + Vector3.up * 9.78f - r * 2.8f, new Vector3(0.5f, 0.16f, 0.9f), rot);
                }
            if (steel.VertexCount > 0) steel.ToObject("S1_Lamps", root, Mat.Paint("M_S1Lamp", new Color(0.5f, 0.52f, 0.54f), 0.5f, 0.6f));

            // ---- the roundabout: a full ring of tarmac, a raised island, the monument, palms
            Vector3 c1 = S1Ring; c1.y = GroundY(S1Ring + Vector3.right * S1RingR);
            var ring = new MeshKit();
            ring.Ring(c1 + Vector3.up * 0.035f, S1RingR - half, S1RingR + half, 72);
            var rgo = ring.ToObject("S1_RingRoad", root, roadMat);
            rgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rgo.AddComponent<MeshCollider>().sharedMesh = rgo.GetComponent<MeshFilter>().sharedMesh;
            var rst = rgo.AddComponent<SurfaceType>(); rst.id = "asphalt"; rst.grip = 1f;
            float isl = S1RingR - half - 0.6f;
            var kr = new MeshKit(); var kw = new MeshKit(); var grass = new MeshKit(); var mon = new MeshKit();
            for (int i = 0; i < 48; i++)
            {
                float a0 = i / 48f * Mathf.PI * 2f, a1 = (i + 1) / 48f * Mathf.PI * 2f;
                Vector3 o0 = c1 + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * isl, o1 = c1 + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * isl;
                Vector3 mid = (o0 + o1) * 0.5f;
                (i % 2 == 0 ? kr : kw).Box(mid + Vector3.up * 0.14f, new Vector3(0.6f, 0.28f, Vector3.Distance(o0, o1) + 0.02f), Quaternion.LookRotation(o1 - o0));
            }
            grass.Ring(c1 + Vector3.up * 0.26f, 0f, isl - 0.25f, 48);
            Solid(kr.ToObject("S1_IslandKerbR", root, Mat.Paint("M_KerbRed", new Color(0.75f, 0.12f, 0.1f), 0.35f)));
            Solid(kw.ToObject("S1_IslandKerbW", root, Mat.Paint("M_KerbWhite", new Color(0.92f, 0.92f, 0.9f), 0.35f)));
            Solid(grass.ToObject("S1_IslandGrass", root, Mat.Paint("M_S1Grass", new Color(0.24f, 0.42f, 0.16f), 0.1f)));
            // the monument: a stepped plinth, a fountain bowl, three concrete sails
            Vector3 mc = c1 + Vector3.up * 0.26f;
            mon.Lathe(mc, new[] { new Vector2(0f, 0f), new Vector2(7.5f, 0f), new Vector2(7.5f, 0.6f), new Vector2(7.1f, 0.6f), new Vector2(7.1f, 0.3f), new Vector2(3.4f, 0.3f), new Vector2(3.4f, 1.5f), new Vector2(0f, 1.5f) }, 32);
            for (int s = 0; s < 3; s++)
            {
                var q = Quaternion.Euler(0f, s * 120f + 15f, 0f);
                const int N = 10;
                for (int i = 0; i < N; i++)
                {
                    float t0 = i / (float)N, t1 = (i + 1) / (float)N;
                    Vector3 a0 = mc + q * new Vector3(0.4f + Mathf.Sin(t0 * Mathf.PI) * 2.6f, 1.5f + t0 * 17f, 0f);
                    Vector3 a1 = mc + q * new Vector3(0.4f + Mathf.Sin(t1 * Mathf.PI) * 2.6f, 1.5f + t1 * 17f, 0f);
                    Vector3 w0 = q * new Vector3(0f, 0f, Mathf.Lerp(2.3f, 0.2f, t0)), w1 = q * new Vector3(0f, 0f, Mathf.Lerp(2.3f, 0.2f, t1));
                    mon.Quad(a0 - w0, a1 - w1, a1 + w1, a0 + w0, q * Vector3.right);
                    mon.Quad(a0 + w0, a1 + w1, a1 - w1, a0 - w0, q * Vector3.left);
                }
            }
            Solid(mon.ToObject("S1_Monument", root, Mat.Paint("M_S1Monument", new Color(0.9f, 0.88f, 0.82f), 0.35f)));
            var water = new MeshKit();
            water.Ring(mc + Vector3.up * 0.5f, 3.5f, 7.05f, 32);
            water.ToObject("S1_Fountain", root, Mat.Paint("M_S1Fountain", new Color(0.18f, 0.42f, 0.5f), 0.95f));
            // (the island's palms are in the stage pack's props)

            // ---- give-way signs at the entry, a blue direction sign, a zebra at the exit
            pack.Locate(Mathf.Max(0f, Along(S1Ring + new Vector3(0f, 0f, S1RingR)) - 28f), out var ep, out var ef);
            Vector3 er = Vector3.Cross(Vector3.up, ef).normalized;
            Sign(root, ep + er * (half + 2f), ef, "الدوّار", true);
            pack.Locate(Mathf.Max(0f, Along(S1Ring + new Vector3(0f, 0f, S1RingR)) - 70f), out var bp, out var bf);
            Sign(root, bp + Vector3.Cross(Vector3.up, bf).normalized * (half + 2.5f), bf, "المثنى ↑", false);
            var zeb = new MeshKit();
            float ez = S1Ring.z - S1RingR;
            for (int i = 0; i < 6; i++)
            {
                Vector3 zc = new Vector3(S1Ring.x + 62f, 0f, ez - half + 1.6f + i * 3.4f); zc.y = GroundY(zc) + 0.07f;
                zeb.Box(zc, new Vector3(4f, 0.01f, 1.7f));
            }
            zeb.ToObject("S1_Zebra", root, Mat.Paint("M_StagePaint", new Color(0.92f, 0.92f, 0.88f), 0.4f)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // ---- parked cars along the kerb of the inland street (a lived-in neighbourhood; solid, like the barriers)
            string[] ids = { "tr_sedan_big", "tr_taxi", "tr_suv", "tr_compact", "tr_pickup" };
            int parked = 0;
            for (float d = sEnd + 45f; d < L - 70f && parked < 8; d += 31f)
            {
                pack.Locate(d, out var p, out var f);
                Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
                float sgn = parked % 2 == 0 ? 1f : -1f;
                Vector3 at = p + r * sgn * (half + 3.4f); at.y = GroundY(at) + 0.02f;
                var car = CarFactory.BuildDisplay(ids[parked % ids.Length], root);
                if (car == null) { parked++; continue; }
                car.transform.SetPositionAndRotation(at, Quaternion.LookRotation(f * (parked % 3 == 0 ? -1f : 1f)));
                var bc = car.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.75f, 0f); bc.size = new Vector3(1.8f, 1.4f, 4.6f);
                parked++;
            }

            // ---- the bay skyline from the board, far across the water in the haze
            var bay = Resources.Load<Texture2D>("DriftKuwait/Tex/s01_bay");
            if (bay != null)
            {
                var bk = new MeshKit();
                float w = 1500f, h = w * bay.height / bay.width;
                Vector3 bc = new Vector3(300f, 0f, 2300f);
                bk.QuadUvFacing(bc + new Vector3(w * 0.5f, -6f, 0f), bc + new Vector3(-w * 0.5f, -6f, 0f), bc + new Vector3(-w * 0.5f, h - 6f, 0f), bc + new Vector3(w * 0.5f, h - 6f, 0f),
                          new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), Vector3.back);
                var m = new Material(Mat.Textured("M_S1Bay", bay, Color.black, 0f, Vector2.one)) { name = "M_S1BayGlow" };
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", bay);
                m.SetColor("_EmissionColor", Color.white * 0.92f);
                var bgo = bk.ToObject("S1_BaySkyline", root, m);
                bgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// Distance along the road of the road point nearest to p.
        float Along(Vector3 p)
        {
            float best = 0f, bd = float.MaxValue;
            for (float d = 0f; d < pack.Length; d += 2f)
            {
                float dd = (pack.PointAt(d) - p).sqrMagnitude;
                if (dd < bd) { bd = dd; best = d; }
            }
            return best;
        }

        static void Solid(GameObject go)
        {
            go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        }

        /// A steel truss over the road at distance d, with a banner (Arabic, white on the colour) both ways.
        void Gantry(Transform root, float d, string text, Color banner)
        {
            float half = pack.width * 0.5f;
            pack.Locate(d, out var p, out var f);
            Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
            var rot = Quaternion.LookRotation(f);
            var steel = new MeshKit(); var cloth = new MeshKit();
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 b = p + r * s * (half + 1.8f); b.y = GroundY(b);
                steel.Box(b + Vector3.up * 4.4f, new Vector3(0.7f, 8.8f, 0.7f), rot);
                steel.Box(b + Vector3.up * 0.2f, new Vector3(1.4f, 0.4f, 1.4f), rot);
            }
            Vector3 top = p; top.y = GroundY(p) + 8.2f;
            steel.Box(top + Vector3.up * 0.55f, new Vector3((half + 2.2f) * 2f, 0.22f, 0.9f), Quaternion.LookRotation(f));
            steel.Box(top - Vector3.up * 1.95f, new Vector3((half + 2.2f) * 2f, 0.22f, 0.9f), Quaternion.LookRotation(f));
            cloth.Box(top - Vector3.up * 0.7f, new Vector3(half * 2f - 1f, 2.3f, 0.06f), rot);
            steel.ToObject("S1_Gantry", root, Mat.Paint("M_S1Truss", new Color(0.2f, 0.21f, 0.22f), 0.5f, 0.6f));
            cloth.ToObject("S1_Banner", root, Mat.Paint("M_S1Banner", banner, 0.2f));
            // the banner's face: drawn offline with proper Arabic shaping (TextMesh breaks the joined letters)
            var face = Resources.Load<Texture2D>("DriftKuwait/Tex/s01_banner");
            if (face != null)
            {
                var fk = new MeshKit();
                Vector3 bc = top - Vector3.up * 0.7f, hw = r * (half - 0.5f), hh = Vector3.up * 1.15f;
                Vector3 nf = bc - f * 0.04f, nb = bc + f * 0.04f;
                fk.QuadUvFacing(nf - hw - hh, nf + hw - hh, nf + hw + hh, nf - hw + hh, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), -f);
                fk.QuadUvFacing(nb + hw - hh, nb - hw - hh, nb - hw + hh, nb + hw + hh, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), f);
                fk.ToObject("S1_BannerFace", root, Mat.Textured("M_S1BannerFace", face, Color.white, 0.2f, Vector2.one)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// A road sign by the kerb facing the oncoming driver: a red give-way triangle, or a blue direction board.
        void Sign(Transform root, Vector3 at, Vector3 roadDir, string text, bool giveWay)
        {
            at.y = GroundY(at);
            var face = Quaternion.LookRotation(-roadDir);
            var pole = new MeshKit(); var board = new MeshKit();
            pole.Box(at + Vector3.up * 1.5f, new Vector3(0.1f, 3f, 0.1f), face);
            Vector3 c = at + Vector3.up * (giveWay ? 2.6f : 3.0f) + -roadDir * 0.08f;
            if (giveWay)
            {
                Vector3 r = face * Vector3.right;
                board.Tri(c + Vector3.down * 0.5f, c + Vector3.up * 0.5f + r * 0.58f, c + Vector3.up * 0.5f - r * 0.58f, -roadDir);
                board.Tri(c + Vector3.down * 0.5f, c + Vector3.up * 0.5f - r * 0.58f, c + Vector3.up * 0.5f + r * 0.58f, roadDir);
            }
            else board.Box(c, new Vector3(2.8f, 1.4f, 0.06f), face);
            pole.ToObject("S1_SignPole", root, Mat.Paint("M_S1Rail", new Color(0.86f, 0.87f, 0.88f), 0.6f, 0.7f));
            board.ToObject("S1_Sign", root, giveWay ? Mat.Paint("M_S1SignRed", new Color(0.78f, 0.1f, 0.08f), 0.4f) : Mat.Paint("M_S1SignBlue", new Color(0.05f, 0.25f, 0.6f), 0.4f));
            var tex = giveWay ? null : Resources.Load<Texture2D>("DriftKuwait/Tex/s01_sign_muthana");
            if (tex != null)
            {
                Vector3 n = c - roadDir * 0.04f;
                Vector3 hw = Vector3.Cross(Vector3.up, roadDir).normalized * 1.4f, hh = Vector3.up * 0.7f;   // the driver's right
                var fk = new MeshKit();
                fk.QuadUvFacing(n - hw - hh, n + hw - hh, n + hw + hh, n - hw + hh, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), -roadDir);
                fk.ToObject("S1_SignFace", root, Mat.Textured("M_S1SignFace", tex, Color.white, 0.3f, Vector2.one)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}

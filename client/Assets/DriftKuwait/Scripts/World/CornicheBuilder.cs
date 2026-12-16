using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// شارع الخليج, 1980s: Salwa's main avenue runs on north as a lit highway to the coast, where the Gulf Road sweeps
    /// east-west along the sea for two kilometres: two lanes each way with a palm median, a paved promenade, a beach with
    /// palm-thatch umbrellas and white chalets, a fishing harbour with wooden dhows at a pier, the open Gulf, and the
    /// Kuwait Towers on their headland. Long fast bends: the place for speed.
    public static class CornicheBuilder
    {
        public static readonly List<Vector3> GulfRoad = new List<Vector3>();   // centre line, west to east, every ~6 m
        public static Vector3 Junction => new Vector3(0f, 0f, 1150f);
        public static Vector3 TowersPark => new Vector3(240f, 0f, 1405f);
        public const float SeaZ = 1250f;          // the waterline
        const float RoadW = 19f, Median = 2.6f;

        static MeshKit trunk, frond, coll, dates, paving, kerb, paint, wood, white, sail, sandK, wet, poles;

        public static void Build(Transform parent)
        {
            var root = new GameObject("Corniche").transform;
            root.SetParent(parent, false);
            Random.State saved = Random.state; Random.InitState(1979);
            trunk = new MeshKit(); frond = new MeshKit(); coll = new MeshKit(); dates = new MeshKit(); paving = new MeshKit();
            kerb = new MeshKit(); paint = new MeshKit(); wood = new MeshKit(); poles = new MeshKit(); white = new MeshKit(); sail = new MeshKit(); sandK = new MeshKit(); wet = new MeshKit();

            Ground(root);
            Connector(root);
            Gulf(root);
            Headland(root);
            Beach();
            Harbour();
            Chalets();

            trunk.ToObject("C_PalmTrunks", root, SalwaBlockBuilder.PalmTrunkMat());
            frond.ToObject("C_PalmFronds", root, SalwaBlockBuilder.PalmFrondMat());
            dates.ToObject("C_Dates", root, Mat.Paint("M_Dates", new Color(0.55f, 0.30f, 0.08f), 0.3f));
            paving.ToObject("C_Promenade", root, Mat.Textured("M_Paving", TextureKit.Paving, new Color(0.8f, 0.79f, 0.77f), 0.12f, new Vector2(0.6f, 0.6f)));
            kerb.ToObject("C_Kerb", root, Mat.Paint("M_KerbY", new Color(0.80f, 0.64f, 0.16f), 0.2f));
            paint.ToObject("C_RoadPaint", root, Mat.Paint("M_RoadPaint", new Color(0.92f, 0.92f, 0.88f), 0.45f));
            wood.ToObject("C_Wood", root, Mat.Paint("M_DhowWood", new Color(0.45f, 0.29f, 0.15f), 0.35f));
            white.ToObject("C_White", root, Mat.Textured("M_ChaletPlaster", TextureKit.Plaster, new Color(0.96f, 0.95f, 0.91f), 0.2f, new Vector2(0.4f, 0.4f)));
            sail.ToObject("C_Thatch", root, Mat.Paint("M_Thatch", new Color(0.72f, 0.58f, 0.36f), 0.1f));
            poles.ToObject("C_LampPoles", root, Mat.Paint("M_LampPole", new Color(0.55f, 0.55f, 0.52f), 0.45f, 0.6f));
            wet.ToObject("C_WetSand", root, Mat.Paint("M_WetSand", new Color(0.62f, 0.52f, 0.38f), 0.55f));
            var c = new GameObject("C_Colliders"); c.transform.SetParent(root, false);
            c.AddComponent<MeshCollider>().sharedMesh = coll.ToMesh("C_Colliders");
            c.AddComponent<SurfaceType>();
            Random.state = saved;
        }

        // ------------------------------------------------------------------ ground and sea
        static void Ground(Transform root)
        {
            // beach sand from the end of the Salwa ground to the water, and the open Gulf beyond
            var g = new MeshKit();
            g.Box(new Vector3(0f, -0.1f, 1225f), new Vector3(2400f, 0.2f, 50f));
            var go = g.ToObject("C_Beach", root, Mat.Textured("M_BeachSand", TextureKit.Sand, new Color(0.95f, 0.90f, 0.80f), 0.1f, new Vector2(0.1f, 0.1f)));
            go.AddComponent<BoxCollider>();
            var st = go.AddComponent<SurfaceType>(); st.id = "sand"; st.grip = 0.62f;

            var s = new MeshKit();
            s.Quad(new Vector3(-3000f, -0.35f, SeaZ), new Vector3(-3000f, -0.35f, 5000f), new Vector3(3000f, -0.35f, 5000f), new Vector3(3000f, -0.35f, SeaZ), Vector3.up);
            var sea = Mat.Paint("M_Gulf", new Color(0.10f, 0.42f, 0.50f), 0.93f);
            var sgo = s.ToObject("C_Sea", root, sea);
            sgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // the shallows: a paler band along the shore
            var sh = new MeshKit();
            sh.Quad(new Vector3(-3000f, -0.3f, SeaZ), new Vector3(-3000f, -0.3f, SeaZ + 40f), new Vector3(3000f, -0.3f, SeaZ + 40f), new Vector3(3000f, -0.3f, SeaZ), Vector3.up);
            sh.ToObject("C_Shallows", root, Mat.Paint("M_Shallows", new Color(0.32f, 0.66f, 0.66f), 0.9f));
            // nobody drives into the sea: a low sea wall along the waterline (and round the headland)
            coll.Box(new Vector3(-700f, 1f, SeaZ + 1f), new Vector3(1800f, 2f, 2f));
            coll.Box(new Vector3(800f, 1f, SeaZ + 1f), new Vector3(1000f, 2f, 2f));
        }

        // ------------------------------------------------------------------ Salwa avenue to the coast
        static void Connector(Transform root)
        {
            float z0 = 430f, z1 = Junction.z - RoadW * 0.5f;
            Road(root, new Vector3(0f, 0f, (z0 + z1) * 0.5f), new Vector3(20f, 0.1f, z1 - z0), Quaternion.identity, "C_Highway");
            for (float z = z0; z < z1; z += 6f)
            {
                PaintBox(new Vector3(-0.18f, 0.025f, z + 1.5f), new Vector3(0.14f, 0.01f, 3f));
                PaintBox(new Vector3(0.18f, 0.025f, z + 1.5f), new Vector3(0.14f, 0.01f, 3f));
                if (((int)(z / 6f)) % 2 == 0) { PaintBox(new Vector3(-5f, 0.025f, z + 1.5f), new Vector3(0.14f, 0.01f, 2.2f)); PaintBox(new Vector3(5f, 0.025f, z + 1.5f), new Vector3(0.14f, 0.01f, 2.2f)); }
            }
            for (float z = z0 + 20f; z < z1 - 10f; z += 40f)
                foreach (float sgn in new[] { -1f, 1f }) Lamp(root, new Vector3(sgn * 11.5f, 0f, z), -sgn);
            for (float z = z0 + 40f; z < z1 - 20f; z += 34f)
                foreach (float sgn in new[] { -1f, 1f }) SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, new Vector3(sgn * 15f, 0f, z), Random.Range(7f, 9.5f));
            // the junction square where it meets the Gulf Road
            Road(root, Junction + new Vector3(0f, 0f, 0f), new Vector3(34f, 0.1f, RoadW + 6f), Quaternion.identity, "C_Junction");
        }

        // ------------------------------------------------------------------ the Gulf Road
        static void Gulf(Transform root)
        {
            Vector3[] ctrl =
            {
                new Vector3(-1150f, 0f, 1105f), new Vector3(-900f, 0f, 1150f), new Vector3(-600f, 0f, 1175f), new Vector3(-300f, 0f, 1150f),
                new Vector3(0f, 0f, 1150f), new Vector3(300f, 0f, 1172f), new Vector3(560f, 0f, 1190f), new Vector3(850f, 0f, 1165f), new Vector3(1150f, 0f, 1110f)
            };
            GulfRoad.Clear();
            for (int i = 0; i < ctrl.Length - 1; i++)
            {
                Vector3 p0 = ctrl[Mathf.Max(0, i - 1)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(ctrl.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(p1, p2) / 6f));
                for (int k = 0; k < n; k++) GulfRoad.Add(CatmullRom(p0, p1, p2, p3, k / (float)n));
            }
            GulfRoad.Add(ctrl[ctrl.Length - 1]);

            var road = new MeshKit(); var med = new MeshKit();
            var cols = new GameObject("C_GulfColliders").transform; cols.SetParent(root, false);
            for (int i = 0; i < GulfRoad.Count - 1; i++)
            {
                Vector3 a = GulfRoad[i], b = GulfRoad[i + 1];
                Vector3 f = b - a; f.y = 0f; float len = f.magnitude; f /= Mathf.Max(0.01f, len);
                Vector3 r = Vector3.Cross(Vector3.up, f), y = Vector3.up * 0.025f;
                float hw = RoadW * 0.5f;
                road.QuadUv(a - r * hw + y, b - r * hw + y, b + r * hw + y, a + r * hw + y,
                    new Vector2(0, i * len / 8f), new Vector2(0, (i + 1) * len / 8f), new Vector2(RoadW / 8f, (i + 1) * len / 8f), new Vector2(RoadW / 8f, i * len / 8f));
                // palm median (raised, yellow kerbs), the promenade on the sea side, lane dashes
                med.Box((a + b) * 0.5f + Vector3.up * 0.12f, new Vector3(Median, 0.2f, len + 0.05f), Quaternion.LookRotation(f));
                kerb.Box((a + b) * 0.5f + r * (Median * 0.5f) + Vector3.up * 0.1f, new Vector3(0.25f, 0.22f, len + 0.05f), Quaternion.LookRotation(f));
                kerb.Box((a + b) * 0.5f - r * (Median * 0.5f) + Vector3.up * 0.1f, new Vector3(0.25f, 0.22f, len + 0.05f), Quaternion.LookRotation(f));
                coll.Box((a + b) * 0.5f + Vector3.up * 0.2f, new Vector3(Median, 0.4f, len + 0.05f), Quaternion.LookRotation(f));
                bool seaLeft = Vector3.Dot(r, Vector3.forward) < 0f;   // which side faces the water (north)
                Vector3 sea = seaLeft ? -r : r;
                paving.Box((a + b) * 0.5f + sea * (hw + 3.5f) + Vector3.up * 0.08f, new Vector3(7f, 0.16f, len + 0.05f), Quaternion.LookRotation(f));
                if (i % 2 == 0)
                    foreach (float lane in new[] { -5.3f, 5.3f })
                        PaintBox((a + b) * 0.5f + r * lane + Vector3.up * 0.03f, new Vector3(0.14f, 0.01f, 3f), Quaternion.LookRotation(f));
                var c = new GameObject("Seg").AddComponent<BoxCollider>();
                c.transform.SetParent(cols, false);
                c.transform.SetPositionAndRotation((a + b) * 0.5f + Vector3.down * 0.12f + Vector3.up * 0.025f, Quaternion.LookRotation(f));
                c.size = new Vector3(RoadW + 14f, 0.3f, len + 0.4f);
                if (i % 6 == 0 && Vector3.Distance(a, Junction) > 24f) SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, a + Vector3.up * 0.22f, Random.Range(7.5f, 10f));
                if (i % 8 == 4) { Lamp(root, a + sea * (hw + 1.2f), -1f, sea); Lamp(root, a - sea * (hw + 1.2f), 1f, -sea); }
            }
            road.ToObject("C_GulfRoad", root, Mat.Textured("M_Asphalt", TextureKit.Asphalt, TextureKit.Pbr ? new Color(0.92f, 0.92f, 0.93f) : new Color(0.72f, 0.72f, 0.74f), 0.16f, TextureKit.Pbr ? new Vector2(0.25f, 0.25f) : new Vector2(0.125f, 0.125f)));
            med.ToObject("C_Median", root, Mat.Paint("M_MedianSand", new Color(0.78f, 0.66f, 0.48f), 0.1f));
        }

        // ------------------------------------------------------------------ the towers' headland
        static void Headland(Transform root)
        {
            var g = new MeshKit();
            g.Box(new Vector3(240f, -0.1f, 1400f), new Vector3(300f, 0.2f, 330f));
            var go = g.ToObject("C_Headland", root, Mat.Textured("M_BeachSand", TextureKit.Sand, new Color(0.95f, 0.90f, 0.80f), 0.1f, new Vector2(0.1f, 0.1f)));
            go.AddComponent<BoxCollider>();
            var st = go.AddComponent<SurfaceType>(); st.id = "sand"; st.grip = 0.62f;
            // a road out to the towers and a car park at their feet
            Road(root, new Vector3(240f, 0f, 1280f), new Vector3(12f, 0.1f, 220f), Quaternion.identity, "C_TowersRoad");
            Road(root, new Vector3(240f, 0f, 1392f), new Vector3(110f, 0.1f, 104f), Quaternion.identity, "C_TowersPark");   // big enough for ليلة الأبراج
            for (float x = 212f; x <= 268f; x += 4f) PaintBox(new Vector3(x, 0.03f, TowersPark.z - 10f), new Vector3(0.12f, 0.01f, 5f));
            // sea wall round the headland
            coll.Box(new Vector3(89f, 1f, 1400f), new Vector3(2f, 2f, 330f));
            coll.Box(new Vector3(391f, 1f, 1400f), new Vector3(2f, 2f, 330f));
            coll.Box(new Vector3(240f, 1f, 1566f), new Vector3(300f, 2f, 2f));
            for (int i = 0; i < 7; i++) SalwaBlockBuilder.PalmInto(trunk, frond, coll, dates, new Vector3(i % 2 == 0 ? 226f : 254f, 0f, 1185f + 20f + i * 20f), Random.Range(7f, 9f));   // stop short of the car park ring
        }

        // ------------------------------------------------------------------ the beach
        static void Beach()
        {
            // wet sand at the water's edge
            wet.Quad(new Vector3(-1200f, 0.005f, SeaZ - 8f), new Vector3(-1200f, 0.005f, SeaZ), new Vector3(1200f, 0.005f, SeaZ), new Vector3(1200f, 0.005f, SeaZ - 8f), Vector3.up);
            // palm-thatch umbrellas in small groups
            for (int i = 0; i < 34; i++)
            {
                float x = Random.Range(-1050f, 1050f);
                if (Mathf.Abs(x - 240f) < 170f || Mathf.Abs(x + 450f) < 90f) continue;   // the headland and the harbour
                float z = Random.Range(1205f, SeaZ - 14f);
                if (z < RoadEdgeZ(x) + 12f) continue;
                Vector3 b = new Vector3(x, 0f, z);
                wood.Cylinder(b + Vector3.up * 1.4f, Vector3.up, 0.08f, 2.8f, 6);
                sail.Lathe(b + Vector3.up * 2.4f, new[] { new Vector2(0f, 0.9f), new Vector2(1.9f, 0f), new Vector2(1.7f, -0.05f), new Vector2(0f, 0.75f) }, 10);
                coll.Box(b + Vector3.up * 1f, new Vector3(0.2f, 2f, 0.2f));
            }
        }

        static float RoadEdgeZ(float x)
        {
            float best = 1e9f, z = 1150f;
            for (int i = 0; i < GulfRoad.Count; i += 2) { float d = Mathf.Abs(GulfRoad[i].x - x); if (d < best) { best = d; z = GulfRoad[i].z; } }
            return z + RoadW * 0.5f + 7f;
        }

        // ------------------------------------------------------------------ the fishing harbour
        static void Harbour()
        {
            float x = -450f;
            // a timber pier out into the water
            wood.Box(new Vector3(x, 0.55f, SeaZ + 45f), new Vector3(6f, 0.3f, 100f));
            for (float z = SeaZ + 2f; z < SeaZ + 95f; z += 8f)
                foreach (float s in new[] { -2.6f, 2.6f }) wood.Cylinder(new Vector3(x + s, -0.2f, z), Vector3.up, 0.18f, 1.6f, 6);
            coll.Box(new Vector3(x, 0.4f, SeaZ + 45f), new Vector3(6f, 0.6f, 100f));
            // wooden dhows moored along it
            for (int i = 0; i < 5; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                Dhow(new Vector3(x + side * 9.5f, -0.2f, SeaZ + 20f + i * 17f), Quaternion.Euler(0f, Random.Range(-6f, 6f), 0f), Random.Range(12f, 17f));
            }
            Dhow(new Vector3(x + 60f, -0.2f, SeaZ + 140f), Quaternion.Euler(0f, 70f, 0f), 18f);
            Dhow(new Vector3(x - 120f, -0.2f, SeaZ + 200f), Quaternion.Euler(0f, -40f, 0f), 15f);
        }

        /// A boom dhow: a long timber hull with a raised stern, a mast and a furled lateen yard.
        static void Dhow(Vector3 at, Quaternion rot, float len)
        {
            float w = len * 0.26f, h = len * 0.16f;
            Vector3 P(float x, float y, float z) => at + rot * new Vector3(x, y, z);
            // hull: tapered boxes stepping to the bow
            for (int k = 0; k < 6; k++)
            {
                float t = k / 5f, zz = Mathf.Lerp(-len * 0.45f, len * 0.4f, t);
                float ww = w * Mathf.Lerp(0.85f, 0.25f, t * t);
                wood.Box(P(0f, h * 0.5f + (k == 0 ? h * 0.25f : 0f), zz), new Vector3(ww, h * (k == 0 ? 1.5f : 1f), len / 5.5f), rot);
            }
            wood.Box(P(0f, h * 1.4f, len * 0.5f), new Vector3(0.3f, h * 0.9f, len * 0.12f), rot * Quaternion.Euler(-35f, 0f, 0f));   // the bow post
            wood.Cylinder(P(0f, h + len * 0.32f, len * 0.08f), rot * Vector3.up, 0.14f, len * 0.64f, 6);                          // mast
            wood.Cylinder(P(0f, h + len * 0.55f, len * 0.08f), rot * new Vector3(0f, 0.35f, 1f).normalized, 0.09f, len * 0.9f, 6);  // the yard
            sail.Box(P(0f, h + len * 0.53f, len * 0.08f), new Vector3(0.5f, 0.5f, len * 0.7f), rot * Quaternion.LookRotation(new Vector3(0f, 0.35f, 1f)));   // furled sail
        }

        // ------------------------------------------------------------------ chalets
        static void Chalets()
        {
            for (int i = 0; i < 9; i++)
            {
                float x = -1080f + i * 32f;
                float z = RoadEdgeZ(x) + 16f;
                Vector3 b = new Vector3(x, 0f, z);
                white.Box(b + Vector3.up * 2f, new Vector3(14f, 4f, 10f));
                white.Box(b + new Vector3(0f, 4.15f, 0f), new Vector3(15f, 0.3f, 11f));
                wood.Box(b + new Vector3(0f, 1.4f, 5.05f), new Vector3(2.2f, 2.8f, 0.15f));
                sail.Box(b + new Vector3(0f, 2.9f, 6.8f), new Vector3(12f, 0.12f, 3.6f), Quaternion.Euler(-8f, 0f, 0f));   // a shade over the sea-side terrace
                coll.Box(b + Vector3.up * 2f, new Vector3(14f, 4f, 10f));
            }
        }

        // ------------------------------------------------------------------ helpers
        static void Road(Transform root, Vector3 c, Vector3 size, Quaternion q, string name)
        {
            var k = new MeshKit();
            k.Box(c + Vector3.up * (0.02f - 0.05f), size, q, true);
            var go = k.ToObject(name, root, Mat.Textured("M_Asphalt", TextureKit.Asphalt, TextureKit.Pbr ? new Color(0.92f, 0.92f, 0.93f) : new Color(0.72f, 0.72f, 0.74f), 0.16f, TextureKit.Pbr ? new Vector2(0.25f, 0.25f) : new Vector2(0.125f, 0.125f)));
            go.AddComponent<BoxCollider>();
            go.AddComponent<SurfaceType>();
        }

        static void PaintBox(Vector3 c, Vector3 s) => paint.Box(c, s);
        static void PaintBox(Vector3 c, Vector3 s, Quaternion q) => paint.Box(c, s, q);

        static void Lamp(Transform root, Vector3 b, float armDir, Vector3? armAxis = null)
        {
            Vector3 arm = armAxis.HasValue ? -armAxis.Value.normalized : new Vector3(armDir, 0f, 0f);
            if (!armAxis.HasValue) arm = new Vector3(armDir, 0f, 0f);
            var pole = poles;
            pole.Lathe(b, new[] { new Vector2(0, 0), new Vector2(0.16f, 0), new Vector2(0.11f, 1.0f), new Vector2(0.08f, 9f), new Vector2(0, 9.05f) }, 8);
            pole.Box(b + arm * 0.9f + Vector3.up * 8.9f, new Vector3(Mathf.Abs(arm.x) * 1.8f + 0.1f, 0.1f, Mathf.Abs(arm.z) * 1.8f + 0.1f));
            coll.Box(b + Vector3.up * 1.5f, new Vector3(0.3f, 3f, 0.3f));
            var head = new GameObject("C_Lamp");
            head.transform.SetParent(root, false);
            head.transform.position = b + arm * 1.75f + Vector3.up * 8.8f;
            var hk = new MeshKit(); hk.Box(Vector3.zero, new Vector3(0.7f, 0.18f, 0.32f));
            head.AddComponent<MeshFilter>().sharedMesh = hk.ToMesh("LampHead");
            var mr = head.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat.Paint("M_LampHead", new Color(0.9f, 0.85f, 0.7f), 0.5f);
            var sl = head.AddComponent<StreetLamp>();
            sl.bulb = mr;
            var lgo = new GameObject("Pool"); lgo.transform.SetParent(head.transform, false); lgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Spot; l.range = 24f; l.spotAngle = 125f; l.innerSpotAngle = 60f; l.intensity = 140f; l.color = new Color(1f, 0.6f, 0.26f); l.shadows = LightShadows.None;
            sl.lamp = l;
            sl.SetOn(false);
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Builds one of Dr Z's stages where the car can drive it: his ground (meshes from his heightmap over a hidden terrain collider, real
    /// photo-scanned layers in his four layer names), his road (a 12 m ribbon on his centre line, lane paint on the
    /// tarmac ones, a solid collider), his props, the sea or the ford, the light for his time of day, a landscape
    /// running on past the edges into the haze, and walls you cannot see at the edge of the square.
    /// While a stage is up the Salwa world is switched off (it shares the origin), and it comes back after.
    public partial class StageWorld : MonoBehaviour
    {
        public static StageWorld Current { get; private set; }

        public StagePack pack;
        public Terrain terrain;
        /// Below this the car has fallen off the world (Sarab: into the cloud sea) and goes back on the road.
        public float FallY = -10000f;
        public float waterLevel = -1f;
        public PropKit props;
        public Material roadMat;
        readonly List<GameObject> hidden = new List<GameObject>();
        readonly List<Light> floodLights = new List<Light>();

        public static readonly Vector3 Centre = new Vector3(500f, 0f, 500f);

        public static StageWorld Build(StagePack pack, Atmosphere.Preset light)
        {
            if (Current != null) Destroy(Current.gameObject);
            var go = new GameObject("DK_Stage_" + pack.stage);
            var w = go.AddComponent<StageWorld>();
            Current = w;
            w.pack = pack;
            float t0 = Time.realtimeSinceStartup;
            w.HideSalwa();
            SkidMarks.Clear();
            Atmosphere.Apply(light);
            w.BuildTerrain();
            w.BuildSkirt();
            w.BuildRoad();
            w.BuildNightRoad();
            if (pack.stage == 1) w.BuildStage1();
            if (pack.biome == "sarab") w.BuildSarab();
            w.props = new PropKit(go.transform, Atmosphere.IsNight, pack.stage * 977);
            w.props.Build(pack.props, pack.biome);
            w.BuildFloodlights();
            w.BuildWater();
            w.BuildEdges();
            if (pack.stage == 1) SalwaBlockBuilder.TowersAt(go.transform, new Vector3(872f, w.GroundY(new Vector3(872f, 0f, 900f)), 900f));   // the Towers over the city stage
            Atmosphere.ProbeAt(Centre);
            var spots = new List<Vector3>();
            for (float d = 30f; d < pack.Length; d += 60f) spots.Add(pack.PointAt(d) + Vector3.up * 0.1f);
            WeatherSystem.PuddleSpots = spots;
            WeatherSystem.AllowSnow = pack.biome == "snow";
            Debug.Log($"[Stage] {pack.stage} {pack.title}: built in {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms, road {pack.Length:F0} m, {pack.props.Length} props, water {w.waterLevel}");
            return w;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            TyreFX.Dream = false;
            foreach (var g in hidden) if (g != null) g.SetActive(true);
            WeatherSystem.PuddleSpots = null;
            WeatherSystem.AllowSnow = false;
            SkidMarks.Clear();
            Atmosphere.ProbeAt(Vector3.zero);
        }

        void HideSalwa()
        {
            var world = GameObject.Find("DK_World");
            if (world == null) return;
            foreach (Transform c in world.transform)
            {
                if (c.name == "Sun" || c.name == "DK_PostFX" || c.name == "DK_Reflections") continue;
                if (!c.gameObject.activeSelf) continue;
                c.gameObject.SetActive(false);
                hidden.Add(c.gameObject);
            }
        }

        public float GroundY(Vector3 p)
        {
            if (terrain != null) return terrain.SampleHeight(new Vector3(p.x, 0f, p.z)) + terrain.transform.position.y;
            return p.y;
        }

        // ------------------------------------------------------------------ the ground

        static Texture2D Tex(string n) => Resources.Load<Texture2D>("DriftKuwait/Tex/" + n);

        /// One of Dr Z's layer names as a terrain layer: the CC0 photo scan fetched for it, else the nearest texture we
        /// have, tinted toward what the name says.
        static TerrainLayer Layer(string name)
        {
            var d = Tex("ter_" + name);
            var n = Tex("ter_" + name + "_n");
            Color tint = Color.white;
            float tile = 6f, smooth = 0.05f;
            if (d == null)
            {
                switch (name)
                {
                    case "Asphalt": case "Asphalt_Patched": d = TextureKit.Asphalt; break;
                    case "Asphalt_Wet": d = TextureKit.Asphalt; break;
                    case "Concrete": case "Pavers_Limestone": d = TextureKit.Paving; break;
                    case "Snow": d = Texture2D.whiteTexture; tint = new Color(0.92f, 0.94f, 0.98f); break;
                    case "Sand_Red": d = TextureKit.Sand; tint = new Color(1.05f, 0.72f, 0.55f); break;
                    case "Salt_Crust": d = TextureKit.Sand; tint = new Color(1.2f, 1.18f, 1.12f); break;
                    case "Grass_Dry": case "Soil_Farm": case "Forest_Floor": d = TextureKit.Sand; tint = new Color(0.72f, 0.62f, 0.44f); break;
                    case "Mud_Wet": d = TextureKit.Sand; tint = new Color(0.52f, 0.42f, 0.32f); smooth = 0.35f; break;
                    case "Rock_Limestone": case "Rock_Sandstone": case "Gravel": d = TextureKit.Stone; break;
                    default: d = TextureKit.Sand; break;
                }
                if (name.StartsWith("Rock") || name == "Gravel") n = Tex("stone_n");
                else if (name.StartsWith("Sand")) n = Tex("sand_n");
                else if (name.StartsWith("Asphalt")) n = Tex("asphalt_n");
            }
            if (name == "Asphalt_Wet") { tint *= 0.62f; smooth = 0.55f; }
            if (name == "Sand_Red" && Tex("ter_Sand_Red") == null) tint = new Color(1.05f, 0.72f, 0.55f);
            if (name.StartsWith("Rock")) tile = 10f;
            if (name.StartsWith("Sand")) tile = 8f;
            if (name == "Snow") tile = 7f;
            if (name.StartsWith("Asphalt") || name == "Concrete" || name.StartsWith("Pavers")) tile = 5f;
            var l = new TerrainLayer { diffuseTexture = d, normalMapTexture = n, tileSize = new Vector2(tile, tile), smoothness = smooth, metallic = 0f };
            l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            l.normalScale = 1f;
            return l;
        }

        /// Keeps the ground a little under the road ribbon everywhere. The packs level the ground to the road, but between
        /// heightmap points (2 m apart) the terrain could stand a few millimetres above the ribbon in places; once the
        /// iPhone build had its terrain collider back, a wheel's ray hit ribbon, terrain, ribbon, terrain ... and the car
        /// shook ("the game is jittering"). Now the ground is held 15 cm below the road across its width, rising gently
        /// to meet the verge a metre and a half out.
        float[,] CarveUnderRoad(float[,] h, int res)
        {
            var pts = pack.Road;
            if (pts == null || pts.Count < 2 || pack.heightMetres <= 0f) return h;
            float cell = 1000f / (res - 1), H = pack.heightMetres, half = pack.width * 0.5f;
            float inner = half + 0.3f, reach = half + 1.6f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector2 a2 = new Vector2(a.x, a.z), ab = new Vector2(b.x - a.x, b.z - a.z);
                float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach) / cell)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach) / cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, b.z) - reach) / cell)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.z, b.z) + reach) / cell));
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 q = new Vector2(x * cell, z * cell);
                        float t = Mathf.Clamp01(Vector2.Dot(q - a2, ab) / len2);
                        float d = (q - (a2 + ab * t)).magnitude;
                        if (d > reach) continue;
                        float roadY = Mathf.Lerp(a.y, b.y, t);
                        float allowed = roadY - 0.15f + Mathf.Max(0f, d - inner) * 0.25f;
                        float hv = allowed / H;
                        if (h[z, x] > hv) h[z, x] = Mathf.Max(0f, hv);
                    }
            }
            return h;
        }

        void BuildTerrain()
        {
            var td = new TerrainData();
            int res = pack.res > 0 ? pack.res : 513;
            td.heightmapResolution = res;
            td.size = new Vector3(1000f, pack.heightMetres, 1000f);
            td.SetHeights(0, 0, CarveUnderRoad(pack.Heights(), res));
            var layers = new TerrainLayer[4];
            for (int i = 0; i < 4; i++) layers[i] = Layer(pack.layers != null && i < pack.layers.Length ? pack.layers[i] : "Sand_Dune");
            td.terrainLayers = layers;
            td.alphamapResolution = 512;
            var splat = Resources.Load<Texture2D>($"DriftKuwait/Stages/s{pack.stage:00}_splat");
            var a = new float[512, 512, 4];
            if (splat != null && splat.isReadable && splat.width == 512)
            {
                var px = splat.GetPixels32();
                for (int z = 0; z < 512; z++)
                    for (int x = 0; x < 512; x++)
                    {
                        var c = px[(511 - z) * 512 + x];   // the PNG's first row is the stage's z = 0
                        float s = c.r + c.g + c.b + c.a;
                        if (s < 1f) { a[z, x, 0] = 1f; continue; }
                        a[z, x, 0] = c.r / s; a[z, x, 1] = c.g / s; a[z, x, 2] = c.b / s; a[z, x, 3] = c.a / s;
                    }
            }
            else for (int z = 0; z < 512; z++) for (int x = 0; x < 512; x++) a[z, x, 0] = 1f;
            td.SetAlphamaps(0, 0, a);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Stage_Terrain";
            go.transform.SetParent(transform, false);
            terrain = go.GetComponent<Terrain>();
            // the ground you stand on off the road. Named here on purpose: with nothing in the code naming
            // TerrainCollider, the iPhone build stripped Unity's terrain-physics module, the terrain came with no
            // collider at all, and the car sank through the ground the moment a wheel left the road (fine on the
            // build machine, which runs the editor and strips nothing)
            var tcol = go.GetComponent<TerrainCollider>();
            if (tcol == null) tcol = go.AddComponent<TerrainCollider>();
            tcol.terrainData = td;
            // the terrain itself is only the collider and the height lookups; what you see is StageGround's meshes
            terrain.drawHeightmap = false;
            terrain.drawTreesAndFoliage = false;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            StageGround.Build(transform, td, a, layers);
            // how the ground off the road grips and sounds (the road has its own)
            var st = go.AddComponent<SurfaceType>();
            switch (pack.biome)
            {
                case "dunes": case "festival": st.id = "sand"; st.grip = 0.62f; break;
                case "snow": st.id = "snow"; st.grip = 0.5f; break;
                case "salt": st.id = "gravel"; st.grip = 0.8f; break;
                default: st.id = "gravel"; st.grip = 0.72f; break;
            }
        }

        /// The land runs on past the square into the haze, so the world never ends at a cliff edge: a wide ring of
        /// low ground carrying on from the edge heights, the sea staying sea on the coast.
        void BuildSkirt()
        {
            const int Seg = 48;        // samples along each edge
            const float Out = 2600f;   // how far the ring goes
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var ring = new List<Vector3>();
            for (int side = 0; side < 4; side++)
                for (int i = 0; i < Seg; i++)
                {
                    float t = i / (float)Seg * 1000f;
                    Vector3 p = side == 0 ? new Vector3(t, 0f, 0f) : side == 1 ? new Vector3(1000f, 0f, t) : side == 2 ? new Vector3(1000f - t, 0f, 1000f) : new Vector3(0f, 0f, 1000f - t);
                    p.y = GroundY(p) - 0.05f;
                    ring.Add(p);
                }
            float avg = 0f; foreach (var p in ring) avg += p.y; avg /= ring.Count;
            int rings = 6;
            for (int r = 0; r <= rings; r++)
            {
                float f = r / (float)rings;
                foreach (var p in ring)
                {
                    Vector3 dir = new Vector3(p.x - 500f, 0f, p.z - 500f).normalized;
                    Vector3 q = p + dir * (Out * f * f + 1f * f);
                    float hills = (Mathf.PerlinNoise(q.x * 0.0018f, q.z * 0.0018f) - 0.4f) * pack.heightMetres * 0.9f * f;
                    bool sea = waterLevelFor(pack) > 0f && pack.biome == "coast" && p.y < waterLevelFor(pack) + 0.5f;   // the sea stays sea
                    float target = sea ? -6f : Mathf.Max(avg * 0.85f + hills, 0.5f);
                    q.y = Mathf.Lerp(p.y, target, Mathf.SmoothStep(0f, 1f, f));
                    verts.Add(q);
                    uvs.Add(new Vector2(q.x / 8f, q.z / 8f));
                }
            }
            int n = ring.Count;
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < n; i++)
                {
                    int a = r * n + i, b = r * n + (i + 1) % n, c = (r + 1) * n + i, d = (r + 1) * n + (i + 1) % n;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            var m = new Mesh { name = "DK_StageSkirt" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            // make the ring face up whatever the winding came out as
            var nr = m.normals; int up = 0; foreach (var v in nr) if (v.y > 0f) up++;
            if (up < nr.Length / 2) { for (int i = 0; i < tris.Count; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; } m.SetTriangles(tris, 0); m.RecalculateNormals(); }
            var go = new GameObject("Stage_Skirt");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var l0 = terrain.terrainData.terrainLayers[0];
            var mat = Mat.Textured("M_StageSkirt_" + pack.stage, l0.diffuseTexture as Texture2D, new Color(l0.diffuseRemapMax.x, l0.diffuseRemapMax.y, l0.diffuseRemapMax.z) * 0.92f, 0.05f, Vector2.one);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        static float waterLevelFor(StagePack p) => p.water;

        // ------------------------------------------------------------------ the road

        void BuildRoad()
        {
            var pts = pack.Road;
            int n = pts.Count;
            if (n < 2) return;
            float half = pack.width * 0.5f;
            bool tar = pack.IsTarmac;
            var road = new MeshKit(); var paint = new MeshKit(); var yellow = new MeshKit();
            var right = new Vector3[n]; var dist = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(n - 1, i + 1)];
                if (pack.closedLoop && (i == 0 || i == n - 1)) { a = pts[n - 2]; b = pts[1]; }
                Vector3 f = b - a; f.y = 0f; f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
                right[i] = Vector3.Cross(Vector3.up, f);
                if (i > 0) dist[i] = dist[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            }
            const float lift = 0.04f;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = pts[i] + Vector3.up * lift, p1 = pts[i + 1] + Vector3.up * lift;
                Vector3 l0 = p0 - right[i] * half, r0 = p0 + right[i] * half, l1 = p1 - right[i + 1] * half, r1 = p1 + right[i + 1] * half;
                // UVs in metres: across the road and along it (the shared road material tiles them)
                road.QuadUvFacing(l0, r0, r1, l1, new Vector2(-half, dist[i]), new Vector2(half, dist[i]), new Vector2(half, dist[i + 1]), new Vector2(-half, dist[i + 1]), Vector3.up);
                if (!tar) continue;
                // edge lines, and a dashed centre line (3 m paint, 6 m gap)
                foreach (float off in new[] { -half + 0.45f, half - 0.45f })
                    Stripe(paint, p0 + right[i] * off, p1 + right[i + 1] * off, right[i], right[i + 1], 0.16f);
                float m0 = dist[i] % 9f;
                if (m0 < 3f && pack.stage != 1 && pack.biome != "sarab") Stripe(yellow, p0, p1, right[i], right[i + 1], 0.14f);
            }
            var key = tar ? "M_Asphalt" : "M_StageTrack_" + pack.layers[3];
            roadMat = Mat.Get(key);
            if (roadMat == null || !tar)
            {
                var trackLayer = terrain.terrainData.terrainLayers[3];
                var tex = tar ? TextureKit.Asphalt : trackLayer.diffuseTexture as Texture2D;
                roadMat = Mat.Textured(key, tex, tar ? new Color(0.9f, 0.9f, 0.9f) : new Color(trackLayer.diffuseRemapMax.x, trackLayer.diffuseRemapMax.y, trackLayer.diffuseRemapMax.z), tar ? 0.25f : 0.08f, Vector2.one / (tar ? 6f : 7f));
            }
            var rgo = road.ToObject("Stage_Road", transform, roadMat);
            rgo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rgo.AddComponent<MeshCollider>().sharedMesh = rgo.GetComponent<MeshFilter>().sharedMesh;
            var st = rgo.AddComponent<SurfaceType>();
            string track = pack.layers != null && pack.layers.Length > 3 ? pack.layers[3] : "Asphalt";
            if (pack.biome == "snow") { st.id = "snow"; st.grip = pack.stage == 17 ? 0.6f : 0.72f; }   // Faraya's road is iced; the passes are packed snow
            else if (tar) { st.id = "asphalt"; st.grip = 1f; }
            else if (track == "Gravel") { st.id = "gravel"; st.grip = 0.8f; }
            else if (track.StartsWith("Mud")) { st.id = "sand"; st.grip = 0.62f; }
            else { st.id = "sand"; st.grip = 0.74f; }
            if (paint.VertexCount > 0) paint.ToObject("Stage_RoadPaint", transform, Mat.Paint("M_StagePaint", new Color(0.92f, 0.92f, 0.88f), 0.4f)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (yellow.VertexCount > 0) yellow.ToObject("Stage_RoadPaintY", transform, Mat.Paint("M_StagePaintY", new Color(0.95f, 0.72f, 0.2f), 0.4f)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (pack.biome == "stadium" || pack.stage <= 2) Kerbs(right, dist);
        }

        static void Stripe(MeshKit k, Vector3 a, Vector3 b, Vector3 ra, Vector3 rb, float w)
        {
            Vector3 up = Vector3.up * 0.012f;
            k.Quad(a - ra * w * 0.5f + up, a + ra * w * 0.5f + up, b + rb * w * 0.5f + up, b - rb * w * 0.5f + up, Vector3.up);
        }

        /// Red and white kerbs on the insides of the bends (the stadium circuits and the Salwa meet).
        void Kerbs(Vector3[] right, float[] dist)
        {
            var pts = pack.Road; int n = pts.Count;
            var red = new MeshKit(); var white = new MeshKit();
            float half = pack.width * 0.5f;
            for (int i = 1; i < n - 2; i++)
            {
                float turn = Vector3.SignedAngle(pts[i] - pts[i - 1], pts[i + 2] - pts[i + 1], Vector3.up);
                if (Mathf.Abs(turn) < 1.2f) continue;
                float side = turn > 0f ? 1f : -1f;   // the inside of the bend
                Vector3 a = pts[i] + right[i] * side * (half + 0.5f) + Vector3.up * 0.08f, b = pts[i + 1] + right[i + 1] * side * (half + 0.5f) + Vector3.up * 0.08f;
                var k = (int)(dist[i] / 2f) % 2 == 0 ? red : white;
                k.Quad(a - right[i] * 0.5f, a + right[i] * 0.5f, b + right[i + 1] * 0.5f, b - right[i + 1] * 0.5f, Vector3.up);
            }
            if (red.VertexCount > 0) red.ToObject("Stage_KerbR", transform, Mat.Paint("M_KerbRed", new Color(0.75f, 0.12f, 0.1f), 0.35f));
            if (white.VertexCount > 0) white.ToObject("Stage_KerbW", transform, Mat.Paint("M_KerbWhite", new Color(0.92f, 0.92f, 0.9f), 0.35f));
        }

        // ------------------------------------------------------------------ water, light, edges

        void BuildWater()
        {
            waterLevel = pack.water;
            if (waterLevel <= 0f) return;
            var k = new MeshKit();
            float big = pack.biome == "coast" ? 6000f : 1000f;
            Vector3 c = Centre + Vector3.up * waterLevel;
            k.Quad(c + new Vector3(-big, 0f, -big), c + new Vector3(big, 0f, -big), c + new Vector3(big, 0f, big), c + new Vector3(-big, 0f, big), Vector3.up);
            var m = Mat.Paint("M_StageWater_" + (pack.biome == "coast" ? "sea" : "ford"), pack.biome == "coast" ? new Color(0.05f, 0.20f, 0.24f) : new Color(0.18f, 0.20f, 0.16f), 0.94f, 0.05f);
            var go = k.ToObject("Stage_Water", transform, m);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void BuildFloodlights()
        {
            if (props == null || props.Floodlights.Count == 0 || !Atmosphere.IsNight) return;
            // real light from the masts down onto the track: a wide spot each
            foreach (var p in props.Floodlights)
            {
                var lg = new GameObject("Floodlight");
                lg.transform.SetParent(transform, false);
                lg.transform.position = p;
                Vector3 to = new Vector3(Centre.x - p.x, -48f, Centre.z - p.z);
                lg.transform.rotation = Quaternion.LookRotation(to);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot; l.range = 900f; l.spotAngle = 78f; l.innerSpotAngle = 46f;
                l.intensity = 30000f; l.color = new Color(1f, 0.96f, 0.9f);
                l.shadows = LightShadows.None;
                floodLights.Add(l);
            }
        }

        void BuildEdges()
        {
            // walls you cannot see round the square (the car stays on the ground it can drive)
            for (int i = 0; i < 4; i++)
            {
                var g = new GameObject("Stage_Edge" + i);
                g.transform.SetParent(transform, false);
                var b = g.AddComponent<BoxCollider>();
                b.size = i < 2 ? new Vector3(1040f, 400f, 4f) : new Vector3(4f, 400f, 1040f);
                b.center = i == 0 ? new Vector3(500f, 100f, 6f) : i == 1 ? new Vector3(500f, 100f, 994f) : i == 2 ? new Vector3(6f, 100f, 500f) : new Vector3(994f, 100f, 500f);
            }
        }

        int putHint = -1;
        /// Sets a car back on the road beside where it is (stuck, flipped, in the sea), facing the way the road runs.
        public void PutOnRoad(DriftCarController car, float extraAlong = 0f)
        {
            if (car == null) return;
            float along = pack.Project(car.transform.position, ref putHint, out _) + extraAlong;
            pack.Locate(along, out var p, out var f);
            if (Vector3.Dot(f, car.transform.forward) < -0.3f && car.SpeedKmh > 20f) f = -f;   // going the other way round: keep it
            p.y = Mathf.Max(GroundY(p), p.y) + 0.6f;   // the road itself where it runs above the ground (Sarab's bridges)
            var rb = car.Body;
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            car.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f));
            Physics.SyncTransforms();
            var tw = car.GetComponent<TyreWear>(); if (tw != null) tw.Refit();
            var hud = Object.FindAnyObjectByType<DriveHUD>();
            if (hud != null && car.GetComponent<CarInput>() != null && !car.GetComponent<CarInput>().ai) hud.Callout("رجّعناك للطريق", UIKit.Gold);
        }

        /// Where a point at a distance along the road sits on the ground (for markers, enemies and cones).
        public Vector3 OnRoad(float d, float lateral = 0f)
        {
            pack.Locate(d, out var p, out var f);
            p += Vector3.Cross(Vector3.up, f) * lateral;
            p.y = Mathf.Max(GroundY(p), p.y) + 0.05f;
            return p;
        }
    }
}

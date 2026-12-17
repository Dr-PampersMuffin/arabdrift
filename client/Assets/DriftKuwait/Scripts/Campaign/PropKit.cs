using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Builds a stage's props from Dr Z's placements (type, position, heading, footprint, height): towers, villas,
    /// apartments, medina and whitewash houses, harbour houses, mud-brick houses, chalets, farm houses, grandstands
    /// with a crowd, floodlight masts, tents, cedars, palms and rock spires. Real photo-scanned plaster and stone on
    /// the walls, a grid of glass windows (lit at night), solid colliders. Everything of one material is merged into
    /// one mesh, so a stage with a thousand houses is a handful of draw calls.
    public class PropKit
    {
        readonly Transform root;
        readonly bool night;
        readonly System.Random rng;
        readonly Dictionary<string, MeshKit> kits = new Dictionary<string, MeshKit>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        readonly MeshKit coll = new MeshKit();
        public readonly List<Vector3> Floodlights = new List<Vector3>();
        public readonly List<(Vector3 pos, Vector3 face, float len)> Stands = new List<(Vector3, Vector3, float)>();
        int crowdCount;

        public PropKit(Transform root, bool night, int seed)
        {
            this.root = root; this.night = night;
            rng = new System.Random(seed);
        }

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;

        MeshKit K(string mat) { if (!kits.TryGetValue(mat, out var k)) kits[mat] = k = new MeshKit(); return k; }

        Material Wall(string key, Texture2D tex, Color tint, float metres)
        {
            if (mats.TryGetValue(key, out var m)) return m;
            m = tex != null ? Mat.Textured("M_St_" + key, tex, tint, 0.12f, Vector2.one / metres) : Mat.Paint("M_St_" + key, tint, 0.15f);
            mats[key] = m;
            return m;
        }

        void Use(string key, Material m) { if (!mats.ContainsKey(key)) mats[key] = m; }

        static Texture2D Tex(string n) => Resources.Load<Texture2D>("DriftKuwait/Tex/" + n);

        public void Build(PropDef[] props, string biome)
        {
            // materials: real plaster and stone photos tinted to each style
            var plaster = TextureKit.Plaster; var stone = TextureKit.Stone;
            Wall("villa", plaster, new Color(0.93f, 0.86f, 0.74f), 4f);
            Wall("tower", Tex("pbr_concrete") ?? plaster, new Color(0.78f, 0.78f, 0.76f), 6f);
            Wall("apartment", stone, new Color(0.92f, 0.88f, 0.80f), 3f);
            Wall("medina", plaster, new Color(0.86f, 0.58f, 0.40f), 4f);
            Wall("white", plaster, new Color(0.97f, 0.97f, 0.95f), 4f);
            Wall("harbour", plaster, new Color(0.90f, 0.82f, 0.66f), 4f);
            Wall("mud", Tex("ter_Soil_Farm") ?? plaster, new Color(0.72f, 0.55f, 0.38f), 3f);
            Wall("wood", Tex("ter_Forest_Floor") ?? stone, new Color(0.45f, 0.32f, 0.22f), 2f);
            Wall("rock", Tex("ter_Rock_Sandstone") ?? Tex("ter_Rock_Limestone") ?? stone, new Color(0.84f, 0.62f, 0.46f), 8f);
            Use("roof", Mat.Paint("M_St_Roof", new Color(0.36f, 0.20f, 0.16f), 0.25f));
            Use("snowroof", Mat.Paint("M_St_SnowRoof", new Color(0.93f, 0.95f, 0.98f), 0.45f));
            Use("steel", Mat.Paint("M_St_Steel", new Color(0.44f, 0.46f, 0.48f), 0.5f, 0.6f));
            Use("seat", Mat.Paint("M_St_Seat", new Color(0.12f, 0.33f, 0.38f), 0.4f));
            Use("glass", Mat.Paint("M_St_Glass", new Color(0.05f, 0.07f, 0.09f), 0.92f, 0.2f));
            Use("lit", Mat.Glow(night ? "M_St_LitN" : "M_St_LitD", new Color(1f, 0.76f, 0.46f), night ? 2.2f : 0.15f));
            Use("blue", Mat.Paint("M_St_Blue", new Color(0.10f, 0.32f, 0.60f), 0.35f));
            Use("tent", Mat.Paint("M_St_Tent", new Color(0.12f, 0.10f, 0.09f), 0.1f));
            Use("canvas", Mat.Paint("M_St_Canvas", new Color(0.94f, 0.91f, 0.84f), 0.15f));
            Use("stripe", Mat.Paint("M_St_Stripe", new Color(0.66f, 0.16f, 0.14f), 0.2f));
            Use("cedar", Mat.Paint("M_St_Cedar", new Color(0.12f, 0.22f, 0.13f), 0.1f));
            Use("bark", Mat.Paint("M_St_Bark", new Color(0.30f, 0.22f, 0.16f), 0.1f));
            Use("flood", Mat.Glow(night ? "M_St_FloodN" : "M_St_FloodD", new Color(1f, 0.97f, 0.9f), night ? 6f : 0.3f));
            Use("ac", Mat.Paint("M_St_AC", new Color(0.78f, 0.78f, 0.74f), 0.3f));

            foreach (var p in props)
            {
                var rot = Quaternion.Euler(0f, p.yaw, 0f);
                Vector3 c = new Vector3(p.x, p.y - 0.3f, p.z);   // a little into the ground so slopes never show a gap
                float w = Mathf.Max(1f, p.w), d = Mathf.Max(1f, p.d), h = Mathf.Max(1f, p.h);
                switch (p.t)
                {
                    case "Tower": Tower(c, rot, w, d, h); break;
                    case "Villa": House(c, rot, w, d, h, "villa", 3.4f, true, 0.35f); break;
                    case "Stone_Apartment": House(c, rot, w, d, h, "apartment", 3.1f, true, 0.4f); break;
                    case "Medina_House": House(c, rot, w, d, h, "medina", 3.0f, false, 0.2f); break;
                    case "Whitewash_House": House(c, rot, w, d, h, "white", 3.0f, false, 0.3f, "blue"); break;
                    case "Harbour_House": House(c, rot, w, d, h, "harbour", 3.0f, true, 0.3f, Chance(0.5f) ? "blue" : null); break;
                    case "Mudbrick_House": Mudbrick(c, rot, w, d, h); break;
                    case "Farm_House": Farm(c, rot, w, d, h); break;
                    case "Chalet": Chalet(c, rot, w, d, h, biome == "snow"); break;
                    case "Grandstand": Grandstand(c, rot, w, d, h); break;
                    case "Floodlight_Mast": Mast(c, h); break;
                    case "Camp_Tent": Tent(c, rot, w, d, h, "tent"); break;
                    case "Festival_Tent": Tent(c, rot, w, d, h, "canvas"); break;
                    case "Cedar": Cedar(c, h); break;
                    case "Palm": Palm(c, h); break;
                    case "Rock_Spire": Spire(c, w, h); break;
                    default: House(c, rot, w, d, h, "villa", 3.2f, true, 0.3f); break;
                }
            }

            foreach (var kv in kits)
            {
                if (kv.Value.VertexCount == 0) continue;
                var go = kv.Value.ToObject("Props_" + kv.Key, root, mats.TryGetValue(kv.Key, out var m) ? m : Mat.Paint("M_St_" + kv.Key, Color.grey));
                if (kv.Key == "lit" || kv.Key == "glass" || kv.Key == "flood") go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (coll.VertexCount > 0)
            {
                var cgo = new GameObject("Props_Collision");
                cgo.transform.SetParent(root, false);
                cgo.AddComponent<MeshCollider>().sharedMesh = coll.ToMesh("Props_Collision");
            }
            Debug.Log($"[Stage] props: {props.Length} placed, {kits.Count} materials, {crowdCount} spectators, {Floodlights.Count} masts");
        }

        // ------------------------------------------------------------------ buildings

        void Solid(Vector3 c, Vector3 size, Quaternion rot) => coll.Box(c + Vector3.up * size.y * 0.5f, size, rot);

        /// A grid of windows on the four faces of a block (dark glass, some lit at night).
        void Windows(Vector3 c, Quaternion rot, float w, float d, float h, float floor, float baseY, float spacing, float ww, float wh, float litShare)
        {
            int floors = Mathf.Max(1, Mathf.FloorToInt((h - baseY - 0.6f) / floor));
            for (int face = 0; face < 4; face++)
            {
                Vector3 n = rot * (face == 0 ? Vector3.forward : face == 1 ? Vector3.back : face == 2 ? Vector3.right : Vector3.left);
                float half = face < 2 ? d * 0.5f : w * 0.5f, span = face < 2 ? w : d;
                Vector3 along = Vector3.Cross(Vector3.up, n);
                int cols = Mathf.Max(1, Mathf.FloorToInt((span - 1.5f) / spacing));
                float start = -(cols - 1) * spacing * 0.5f;
                for (int f = 0; f < floors; f++)
                    for (int i = 0; i < cols; i++)
                    {
                        Vector3 m = c + n * (half + 0.04f) + along * (start + i * spacing) + Vector3.up * (baseY + 0.9f + f * floor + wh * 0.5f);
                        Vector3 ax = along * ww * 0.5f, ay = Vector3.up * wh * 0.5f;
                        string key = night && Chance(litShare) ? "lit" : "glass";
                        K(key).Quad(m - ax - ay, m + ax - ay, m + ax + ay, m - ax + ay, n);
                    }
            }
        }

        void Tower(Vector3 c, Quaternion rot, float w, float d, float h)
        {
            K("tower").Box(c + Vector3.up * h * 0.5f, new Vector3(w, h, d), rot, true);
            // a lighter set-back crown and roof plant
            float cw = w * 0.82f, cd = d * 0.82f;
            K("tower").Box(c + Vector3.up * (h + 1.6f), new Vector3(cw, 3.2f, cd), rot, true);
            for (int i = 0; i < 3; i++) K("ac").Box(c + rot * new Vector3(R(-cw, cw) * 0.35f, h + 3.6f, R(-cd, cd) * 0.35f), new Vector3(2.4f, 1.4f, 1.6f), rot);
            Windows(c, rot, w, d, h, 3.4f, 1.2f, 2.6f, 1.9f, 2.4f, 0.45f);
            Solid(c, new Vector3(w, h, d), rot);
        }

        void House(Vector3 c, Quaternion rot, float w, float d, float h, string mat, float floor, bool parapet, float lit, string trim = null)
        {
            K(mat).Box(c + Vector3.up * h * 0.5f, new Vector3(w, h, d), rot, true);
            if (parapet)
            {
                // a parapet round the flat roof, and a water tank or two
                float t = 0.25f, ph = 0.9f;
                K(mat).Box(c + rot * new Vector3(0f, h + ph * 0.5f, d * 0.5f - t * 0.5f), new Vector3(w, ph, t), rot);
                K(mat).Box(c + rot * new Vector3(0f, h + ph * 0.5f, -d * 0.5f + t * 0.5f), new Vector3(w, ph, t), rot);
                K(mat).Box(c + rot * new Vector3(w * 0.5f - t * 0.5f, h + ph * 0.5f, 0f), new Vector3(t, ph, d), rot);
                K(mat).Box(c + rot * new Vector3(-w * 0.5f + t * 0.5f, h + ph * 0.5f, 0f), new Vector3(t, ph, d), rot);
                if (Chance(0.6f)) K("ac").Box(c + rot * new Vector3(R(-w, w) * 0.25f, h + 0.7f, R(-d, d) * 0.25f), new Vector3(1.4f, 1.2f, 1.4f), rot);
            }
            Windows(c, rot, w, d, h, floor, 0.2f, 3.2f, 1.3f, 1.6f, lit);
            if (trim != null)
            {
                // painted door and shutters on the front
                Vector3 n = rot * Vector3.forward;
                Vector3 m = c + n * (d * 0.5f + 0.05f) + Vector3.up * 1.15f;
                Vector3 ax = rot * Vector3.right * 0.6f, ay = Vector3.up * 1.15f;
                K(trim).Quad(m - ax - ay, m + ax - ay, m + ax + ay, m - ax + ay, n);
            }
            Solid(c, new Vector3(w, h, d), rot);
        }

        void Mudbrick(Vector3 c, Quaternion rot, float w, float d, float h)
        {
            K("mud").Box(c + Vector3.up * h * 0.5f, new Vector3(w, h, d), rot, true);
            // crenellated parapet: small merlons along the roof edge
            for (int s = 0; s < 4; s++)
            {
                bool ns = s < 2;
                float len = ns ? w : d, off = (ns ? d : w) * 0.5f - 0.2f;
                int n = Mathf.Max(2, Mathf.FloorToInt(len / 1.4f));
                for (int i = 0; i < n; i++)
                {
                    float a = -len * 0.5f + (i + 0.5f) * len / n;
                    Vector3 lp = ns ? new Vector3(a, h + 0.45f, s == 0 ? off : -off) : new Vector3(s == 2 ? off : -off, h + 0.45f, a);
                    K("mud").Box(c + rot * lp, new Vector3(0.6f, 0.9f, 0.6f), rot);
                }
            }
            Windows(c, rot, w, d, h, 3.2f, 0.4f, 3.6f, 0.8f, 1.0f, 0.25f);
            Solid(c, new Vector3(w, h, d), rot);
        }

        void Farm(Vector3 c, Quaternion rot, float w, float d, float h)
        {
            K("villa").Box(c + Vector3.up * h * 0.5f, new Vector3(w, h, d), rot, true);
            K("steel").Box(c + Vector3.up * (h + 0.15f), new Vector3(w + 0.8f, 0.3f, d + 0.8f), rot);
            Windows(c, rot, w, d, h, 3f, 0.2f, 3.6f, 1.2f, 1.2f, 0.3f);
            Solid(c, new Vector3(w, h, d), rot);
        }

        void Chalet(Vector3 c, Quaternion rot, float w, float d, float h, bool snow)
        {
            float wallH = h * 0.55f;
            K("wood").Box(c + Vector3.up * wallH * 0.5f, new Vector3(w, wallH, d), rot, true);
            // steep gable roof
            var k = K(snow ? "snowroof" : "roof");
            float o = 0.6f;
            Vector3 P(float x, float y, float z) => c + rot * new Vector3(x, y, z);
            Vector3 a = P(-w * 0.5f - o, wallH, -d * 0.5f - o), b = P(w * 0.5f + o, wallH, -d * 0.5f - o);
            Vector3 e = P(-w * 0.5f - o, wallH, d * 0.5f + o), f = P(w * 0.5f + o, wallH, d * 0.5f + o);
            Vector3 r0 = P(-w * 0.5f - o, h, 0f), r1 = P(w * 0.5f + o, h, 0f);
            k.Quad(a, b, r1, r0, rot * new Vector3(0f, 1f, -1f));
            k.Quad(f, e, r0, r1, rot * new Vector3(0f, 1f, 1f));
            K("wood").Tri(P(-w * 0.5f, wallH, -d * 0.5f), P(-w * 0.5f, wallH, d * 0.5f), P(-w * 0.5f, h - 0.3f, 0f), rot * Vector3.left);
            K("wood").Tri(P(w * 0.5f, wallH, -d * 0.5f), P(w * 0.5f, wallH, d * 0.5f), P(w * 0.5f, h - 0.3f, 0f), rot * Vector3.right);
            Windows(c, rot, w, d, wallH, 2.8f, 0.3f, 2.8f, 1.1f, 1.2f, 0.6f);
            Solid(c, new Vector3(w, h, d), rot);
        }

        void Tent(Vector3 c, Quaternion rot, float w, float d, float h, string mat)
        {
            // Bedouin or festival tent: low sloped walls and a ridged roof on poles
            var k = K(mat);
            Vector3 P(float x, float y, float z) => c + rot * new Vector3(x, y, z);
            float eave = h * 0.45f;
            Vector3 a = P(-w * 0.5f, eave, -d * 0.5f), b = P(w * 0.5f, eave, -d * 0.5f), e = P(-w * 0.5f, eave, d * 0.5f), f = P(w * 0.5f, eave, d * 0.5f);
            Vector3 r0 = P(-w * 0.5f, h, 0f), r1 = P(w * 0.5f, h, 0f);
            k.Quad(a, b, r1, r0, rot * new Vector3(0f, 1f, -1f));
            k.Quad(f, e, r0, r1, rot * new Vector3(0f, 1f, 1f));
            k.Tri(a, e, r0, rot * Vector3.left); k.Tri(b, f, r1, rot * Vector3.right);
            // the back and sides hang down; the front is open
            k.Quad(P(-w * 0.5f, 0f, d * 0.5f), P(w * 0.5f, 0f, d * 0.5f), f, e, rot * Vector3.forward);
            k.Quad(P(-w * 0.5f, 0f, -d * 0.5f), a, e, P(-w * 0.5f, 0f, d * 0.5f), rot * Vector3.left);
            k.Quad(P(w * 0.5f, 0f, -d * 0.5f), P(w * 0.5f, 0f, d * 0.5f), f, b, rot * Vector3.right);
            if (mat == "canvas") K("stripe").Box(c + Vector3.up * (h + 0.05f), new Vector3(w * 0.98f, 0.12f, 0.5f), rot);
            for (int i = -1; i <= 1; i++) K("bark").Box(P(i * w * 0.4f, eave * 0.5f, -d * 0.5f), new Vector3(0.12f, eave, 0.12f), rot);
            Solid(c, new Vector3(w * 0.9f, eave, d * 0.9f), rot);
        }

        // ------------------------------------------------------------------ the stadium

        void Grandstand(Vector3 c, Quaternion rot, float w, float d, float h)
        {
            // the stand's front (local -z) faces the track
            Vector3 front = rot * Vector3.back;
            int tiers = 9;
            float rise = (h - 4f) / tiers, depth = (d - 4f) / tiers;
            for (int i = 0; i < tiers; i++)
            {
                float z = -d * 0.5f + 2f + i * depth;
                K("tower").Box(c + rot * new Vector3(0f, (i + 1) * rise * 0.5f, z + depth * 0.5f), new Vector3(w, (i + 1) * rise, depth), rot);
                K("seat").Box(c + rot * new Vector3(0f, (i + 1) * rise + 0.18f, z + depth * 0.3f), new Vector3(w - 1f, 0.36f, depth * 0.4f), rot);
            }
            // roof canopy on columns
            K("steel").Box(c + rot * new Vector3(0f, h, d * 0.1f), new Vector3(w + 2f, 0.5f, d * 0.95f), rot);
            for (float x = -w * 0.5f + 2f; x <= w * 0.5f - 2f; x += w / 5f)
                K("steel").Box(c + rot * new Vector3(x, h * 0.5f, d * 0.5f - 0.5f), new Vector3(0.6f, h, 0.6f), rot);
            Solid(c, new Vector3(w, h, d), rot);
            Stands.Add((c, front, w));
            Crowd(c, rot, w, d, tiers, rise, depth);
        }

        static Material[] crowdMats;

        void Crowd(Vector3 c, Quaternion rot, float w, float d, int tiers, float rise, float depth)
        {
            if (crowdMats == null)
            {
                var l = new List<Material>();
                foreach (var n in new[] { "crowd_a", "crowd_b", "crowd_c", "crowd_d", "crowd2_a", "crowd2_b", "crowd2_c", "crowd2_d", "crowd2_e", "crowd2_f", "crowd2_g", "crowd2_h" })
                {
                    var t = Resources.Load<Texture2D>("DriftKuwait/Crowd/" + n);
                    if (t == null) continue;
                    var m = Mat.Textured("M_St_Crowd_" + n, t, Color.white, 0.05f, Vector2.one);
                    m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f);
                    l.Add(m);
                }
                crowdMats = l.ToArray();
            }
            if (crowdMats.Length == 0) return;
            Vector3 front = rot * Vector3.back, along = rot * Vector3.right;
            // every other tier, a row of spectators facing the track (cut-out photos, two-sided)
            for (int i = 1; i < tiers; i += 2)
            {
                float z = -d * 0.5f + 2f + i * depth + depth * 0.65f;
                float y = (i + 1) * rise;
                for (float x = -w * 0.5f + 1.2f; x < w * 0.5f - 1.2f; x += R(1.1f, 2.4f))
                {
                    if (Chance(0.25f)) continue;
                    int mi = rng.Next(crowdMats.Length);
                    string key = "crowd" + mi;
                    Use(key, crowdMats[mi]);
                    float ph = R(1.62f, 1.85f), pw = ph * 0.5f;
                    Vector3 b = c + rot * new Vector3(x, y, z);
                    Vector3 ax = along * pw * 0.5f;
                    K(key).QuadUv(b - ax, b + ax, b + ax + Vector3.up * ph, b - ax + Vector3.up * ph, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                    crowdCount++;
                }
            }
        }

        void Mast(Vector3 c, float h)
        {
            K("steel").Lathe(c, new[] { new Vector2(0f, 0f), new Vector2(0.9f, 0f), new Vector2(0.55f, 2f), new Vector2(0.35f, h), new Vector2(0f, h + 0.1f) }, 10);
            // the lamp bank faces the middle of the stage
            Vector3 toMid = new Vector3(500f, c.y, 500f) - c; toMid.y = 0f;
            var rot = Quaternion.LookRotation(toMid.sqrMagnitude > 1f ? toMid.normalized : Vector3.forward);
            K("steel").Box(c + Vector3.up * (h + 1.6f), new Vector3(5.2f, 3.4f, 0.4f), rot);
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                {
                    Vector3 m = c + Vector3.up * (h + 0.6f + j * 1.9f) + rot * new Vector3(-1.7f + i * 1.7f, 0f, 0.25f);
                    Vector3 ax = rot * Vector3.right * 0.7f, ay = Vector3.up * 0.7f;
                    K("flood").Quad(m - ax - ay, m + ax - ay, m + ax + ay, m - ax + ay, rot * Vector3.forward);
                }
            coll.Box(c + Vector3.up * 3f, new Vector3(1.4f, 6f, 1.4f), Quaternion.identity);
            Floodlights.Add(c + Vector3.up * (h + 1.6f));
        }

        // ------------------------------------------------------------------ nature

        void Cedar(Vector3 c, float h)
        {
            // a Lebanon cedar: flat spreading tiers on a stout trunk
            K("bark").Lathe(c, new[] { new Vector2(0f, 0f), new Vector2(0.55f, 0f), new Vector2(0.4f, h * 0.5f), new Vector2(0.18f, h), new Vector2(0f, h + 0.1f) }, 8);
            int tiers = 4;
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)(tiers - 1);
                float y = h * Mathf.Lerp(0.32f, 0.92f, t), r = h * Mathf.Lerp(0.36f, 0.12f, t) * R(0.85f, 1.15f);
                K("cedar").Lathe(c + Vector3.up * y, new[] { new Vector2(0f, -0.2f), new Vector2(r, 0f), new Vector2(r * 0.85f, 0.6f), new Vector2(r * 0.3f, 1.3f), new Vector2(0f, 1.4f) }, 9);
            }
            coll.Box(c + Vector3.up * 1.5f, new Vector3(0.9f, 3f, 0.9f), Quaternion.identity);
        }

        MeshKit palmTrunk, palmFrond, palmDates;

        void Palm(Vector3 c, float h)
        {
            if (palmTrunk == null)
            {
                palmTrunk = K("palmtrunk"); palmFrond = K("palmfrond"); palmDates = K("palmdates");
                Use("palmtrunk", SalwaBlockBuilder.PalmTrunkMat()); Use("palmfrond", SalwaBlockBuilder.PalmFrondMat());
                Use("palmdates", Mat.Paint("M_St_Dates", new Color(0.55f, 0.32f, 0.12f), 0.3f));
            }
            SalwaBlockBuilder.PalmInto(palmTrunk, palmFrond, coll, palmDates, c + Vector3.up * 0.3f, h);
        }

        void Spire(Vector3 c, float w, float h)
        {
            // an eroded sandstone pillar: a lumpy column, wider at the foot
            var prof = new List<Vector2> { new Vector2(0f, 0f) };
            float r0 = Mathf.Max(3f, w * 0.5f);
            for (int i = 0; i <= 6; i++)
            {
                float t = i / 6f;
                prof.Add(new Vector2(r0 * Mathf.Lerp(1f, 0.45f, t) * R(0.8f, 1.15f), h * t));
            }
            prof.Add(new Vector2(0f, h + 0.5f));
            K("rock").Lathe(c - Vector3.up * 1f, prof, 9);
            coll.Box(c + Vector3.up * h * 0.4f, new Vector3(r0 * 1.3f, h * 0.8f, r0 * 1.3f), Quaternion.Euler(0f, R(0f, 90f), 0f));
        }
    }
}

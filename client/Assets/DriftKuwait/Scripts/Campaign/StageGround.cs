using UnityEngine;
using UnityEngine.Rendering;

namespace DriftKuwait
{
    /// What you see of a stage's ground: Dr Z's heightmap as plain meshes on the same Lit shader as the rest of the
    /// game, coloured by one map baked from his four ground layers and their weights, with the dominant layer's photo
    /// grain laid over it as a fine detail texture so the ground stays sharp under the wheels. The Unity terrain stays
    /// underneath, hidden, for the collider and the height lookups.
    public static class StageGround
    {
        const int Bake = 2048;     // the colour map over the 1 km square: about half a metre a pixel
        const int Tile = 24;       // each layer read back small: the bake only needs its tone and broad variation

        public static GameObject Build(Transform parent, TerrainData td, float[,,] alpha, TerrainLayer[] layers)
        {
            var root = new GameObject("Stage_Ground");
            root.transform.SetParent(parent, false);
            var mat = Material(td, alpha, layers);
            int res = td.heightmapResolution;            // 513: 512 cells
            var h = td.GetHeights(0, 0, res, res);      // [z, x], 0..1
            float sy = td.size.y, cell = td.size.x / (res - 1);
            const int CX = 128, CZ = 128;               // cells per chunk: 129 x 129 vertices, 16-bit indices
            for (int z0 = 0; z0 < res - 1; z0 += CZ)
                for (int x0 = 0; x0 < res - 1; x0 += CX)
                {
                    int nx = Mathf.Min(CX, res - 1 - x0), nz = Mathf.Min(CZ, res - 1 - z0);
                    var v = new Vector3[(nx + 1) * (nz + 1)];
                    var n = new Vector3[v.Length];
                    var uv = new Vector2[v.Length];
                    for (int j = 0; j <= nz; j++)
                        for (int i = 0; i <= nx; i++)
                        {
                            int gx = x0 + i, gz = z0 + j, k = j * (nx + 1) + i;
                            v[k] = new Vector3(gx * cell, h[gz, gx] * sy, gz * cell);
                            float hl = h[gz, Mathf.Max(0, gx - 1)], hr = h[gz, Mathf.Min(res - 1, gx + 1)];
                            float hd = h[Mathf.Max(0, gz - 1), gx], hu = h[Mathf.Min(res - 1, gz + 1), gx];
                            n[k] = new Vector3((hl - hr) * sy, 2f * cell, (hd - hu) * sy).normalized;
                            uv[k] = new Vector2(v[k].x / td.size.x, v[k].z / td.size.z);
                        }
                    var t = new int[nx * nz * 6];
                    int q = 0;
                    for (int j = 0; j < nz; j++)
                        for (int i = 0; i < nx; i++)
                        {
                            int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                            t[q++] = a; t[q++] = c; t[q++] = b;
                            t[q++] = b; t[q++] = c; t[q++] = d;
                        }
                    var m = new Mesh { name = $"DK_Ground_{x0}_{z0}" };
                    m.vertices = v; m.normals = n; m.uv = uv; m.triangles = t;
                    m.RecalculateBounds();
                    m.RecalculateTangents();
                    var go = new GameObject("Ground");
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                }
            return root;
        }

        /// A texture shrunk on the GPU by halving steps (so nothing aliases) and read back.
        static Color32[] Small(Texture src, int size)
        {
            if (src == null) return null;
            int w = src.width, hh = src.height;
            RenderTexture prev = null;
            var active = RenderTexture.active;
            Texture from = src;
            while (true)
            {
                w = Mathf.Max(size, w / 2); hh = Mathf.Max(size, hh / 2);
                var rt = RenderTexture.GetTemporary(w, hh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.filterMode = FilterMode.Bilinear;
                Graphics.Blit(from, rt);
                if (prev != null) RenderTexture.ReleaseTemporary(prev);
                prev = rt; from = rt;
                if (w == size && hh == size) break;
            }
            RenderTexture.active = prev;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply(false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(prev);
            var px = tex.GetPixels32();
            Object.Destroy(tex);
            return px;
        }

        static Material Material(TerrainData td, float[,,] alpha, TerrainLayer[] layers)
        {
            int L = layers.Length, sp = alpha.GetLength(0);
            var tiles = new Color32[L][];
            var tint = new Vector3[L];
            var tsize = new float[L];
            var total = new float[L];
            for (int i = 0; i < L; i++)
            {
                tiles[i] = Small(layers[i].diffuseTexture, Tile);
                var r = layers[i].diffuseRemapMax;
                tint[i] = new Vector3(r.x, r.y, r.z);
                tsize[i] = Mathf.Max(1f, layers[i].tileSize.x);
            }
            for (int z = 0; z < sp; z++) for (int x = 0; x < sp; x++) for (int i = 0; i < L; i++) total[i] += alpha[z, x, i];
            int dom = 0; for (int i = 1; i < L; i++) if (total[i] > total[dom]) dom = i;

            // the colour map: each pixel the layers' colours (tinted, at their own tiling) mixed by the weights
            var outPx = new Color32[Bake * Bake];
            float wsx = td.size.x / Bake, wsz = td.size.z / Bake, toSp = (sp - 1) / td.size.x;
            var w = new float[L];
            for (int pz = 0; pz < Bake; pz++)
            {
                float wz = (pz + 0.5f) * wsz;
                float fz = wz * toSp; int z0 = Mathf.Min((int)fz, sp - 2); float tz = fz - z0;
                for (int pxi = 0; pxi < Bake; pxi++)
                {
                    float wx = (pxi + 0.5f) * wsx;
                    float fx = wx * toSp; int x0 = Mathf.Min((int)fx, sp - 2); float tx = fx - x0;
                    float r = 0f, g = 0f, b = 0f, sum = 0f;
                    for (int i = 0; i < L; i++)
                    {
                        float a = Mathf.Lerp(Mathf.Lerp(alpha[z0, x0, i], alpha[z0, x0 + 1, i], tx), Mathf.Lerp(alpha[z0 + 1, x0, i], alpha[z0 + 1, x0 + 1, i], tx), tz);
                        if (a < 0.004f || tiles[i] == null) continue;
                        int u = (int)(wx / tsize[i] * Tile) % Tile, vv = (int)(wz / tsize[i] * Tile) % Tile;
                        var c = tiles[i][vv * Tile + u];
                        r += c.r * tint[i].x * a; g += c.g * tint[i].y * a; b += c.b * tint[i].z * a; sum += a;
                    }
                    if (sum <= 0f) { outPx[pz * Bake + pxi] = new Color32(150, 130, 105, 255); continue; }
                    float k = 1f / sum;
                    outPx[pz * Bake + pxi] = new Color32((byte)Mathf.Min(255f, r * k), (byte)Mathf.Min(255f, g * k), (byte)Mathf.Min(255f, b * k), 255);
                }
            }
            var baseMap = new Texture2D(Bake, Bake, TextureFormat.RGBA32, true, false) { name = "DK_GroundColour", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            baseMap.SetPixels32(outPx);
            baseMap.Apply(true, true);

            // the grain: the dominant layer's photo as a grey detail (multiplied x2, so 0.5 grey leaves the colour be)
            var src = layers[dom].diffuseTexture;
            Texture2D detail = null;
            if (src != null)
            {
                const int D = 512;
                var dp = Small(src, D);
                double mean = 0; foreach (var c in dp) mean += 0.299 * c.r + 0.587 * c.g + 0.114 * c.b;
                mean = System.Math.Max(1.0, mean / dp.Length);
                for (int i = 0; i < dp.Length; i++)
                {
                    float lum = (float)((0.299 * dp[i].r + 0.587 * dp[i].g + 0.114 * dp[i].b) / mean);
                    byte gv = (byte)Mathf.Clamp(128f * Mathf.Lerp(1f, lum, 0.85f), 0f, 255f);
                    dp[i] = new Color32(gv, gv, gv, 255);
                }
                detail = new Texture2D(D, D, TextureFormat.RGBA32, true, true) { name = "DK_GroundGrain", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
                detail.SetPixels32(dp);
                detail.Apply(true, true);
            }

            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "DK_StageGround" };
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", Mathf.Clamp(layers[dom].smoothness, 0.02f, 0.5f));
            mat.SetFloat("_Metallic", 0f);
            if (detail != null)
            {
                float reps = td.size.x / tsize[dom];
                mat.SetTexture("_DetailAlbedoMap", detail);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(reps, reps));
                mat.SetFloat("_DetailAlbedoMapScale", 1f);
                if (layers[dom].normalMapTexture != null)
                {
                    mat.SetTexture("_DetailNormalMap", layers[dom].normalMapTexture);
                    mat.SetFloat("_DetailNormalMapScale", 0.9f);
                }
                mat.EnableKeyword("_DETAIL_MULX2");
            }
            return mat;
        }
    }
}

using UnityEngine;

namespace DriftKuwait
{
    /// Night on a stage: street lamps along a tarmac road (glowing heads, and a real light under every few so the road
    /// shows in pools), and white marker posts along both edges of every road so you can read the bends in the dark.
    /// The ground off the road gets a little moonlight so it never goes black.
    public partial class StageWorld
    {
        void BuildNightRoad()
        {
            if (!Atmosphere.IsNight || pack.Road == null || pack.Road.Count < 2) return;
            // a little more sky light on the ground: dark, never a void
            RenderSettings.ambientGroundColor = RenderSettings.ambientGroundColor * 2.4f + new Color(0.02f, 0.02f, 0.03f);
            RenderSettings.ambientEquatorColor *= 1.5f;

            float half = pack.width * 0.5f, L = pack.Length;
            bool tar = pack.IsTarmac;
            var steel = new MeshKit(); var heads = new MeshKit(); var posts = new MeshKit(); var reflect = new MeshKit();
            var root = new GameObject("Stage_NightRoad").transform;
            root.SetParent(transform, false);
            int lights = 0;
            const int MaxLights = 26;

            // marker posts: every 22 m, both edges
            for (float d = 6f; d < L - 4f; d += 22f)
            {
                pack.Locate(d, out var p, out var f);
                Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 b = p + r * s * (half + 1.3f);
                    b.y = GroundY(b);
                    var rot = Quaternion.LookRotation(f);
                    posts.Box(b + Vector3.up * 0.5f, new Vector3(0.12f, 1.0f, 0.12f), rot);
                    reflect.Box(b + Vector3.up * 0.85f + f * -0.065f, new Vector3(0.1f, 0.16f, 0.02f), rot);
                }
            }

            // street lamps on tarmac: every 38 m, alternating sides, arm over the road
            if (tar)
            {
                int i = 0;
                float every = Mathf.Max(38f, L / (MaxLights * 3f));
                for (float d = 10f; d < L - 6f; d += every, i++)
                {
                    pack.Locate(d, out var p, out var f);
                    Vector3 r = Vector3.Cross(Vector3.up, f).normalized;
                    float s = i % 2 == 0 ? 1f : -1f;
                    Vector3 b = p + r * s * (half + 2.2f);
                    b.y = GroundY(b);
                    var rot = Quaternion.LookRotation(-r * s);
                    steel.Box(b + Vector3.up * 4f, new Vector3(0.22f, 8f, 0.22f), rot);
                    Vector3 armEnd = b + Vector3.up * 7.9f - r * s * 2.4f;
                    steel.Box((b + Vector3.up * 7.9f + armEnd) * 0.5f, new Vector3(0.12f, 0.12f, 2.5f), rot);
                    heads.Box(armEnd + Vector3.down * 0.12f, new Vector3(0.55f, 0.12f, 0.9f), rot);
                    if (i % 3 == 0 && lights < MaxLights)
                    {
                        var lg = new GameObject("Lamp");
                        lg.transform.SetParent(root, false);
                        lg.transform.position = armEnd + Vector3.down * 0.4f;
                        var l = lg.AddComponent<Light>();
                        l.type = LightType.Point;
                        l.range = 26f;
                        l.intensity = 9f;
                        l.color = new Color(1f, 0.78f, 0.52f);
                        l.shadows = LightShadows.None;
                        lights++;
                    }
                }
            }
            if (posts.VertexCount > 0) posts.ToObject("NightRoad_Posts", root, Mat.Paint("M_St_Post", new Color(0.86f, 0.86f, 0.84f), 0.3f));
            if (reflect.VertexCount > 0) reflect.ToObject("NightRoad_Reflectors", root, Mat.Glow("M_St_Reflector", new Color(1f, 0.92f, 0.75f), 1.6f));
            if (steel.VertexCount > 0) steel.ToObject("NightRoad_Poles", root, Mat.Paint("M_St_Steel", new Color(0.44f, 0.46f, 0.48f), 0.5f, 0.6f));
            if (heads.VertexCount > 0) heads.ToObject("NightRoad_Heads", root, Mat.Glow("M_St_LampHead", new Color(1f, 0.82f, 0.55f), 4f));
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log($"[Stage] night road: {lights} lamp lights, tarmac {tar}");
        }
    }
}

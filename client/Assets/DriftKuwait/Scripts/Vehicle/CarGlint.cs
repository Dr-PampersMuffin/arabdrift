using UnityEngine;
using UnityEngine.Rendering;

namespace DriftKuwait
{
    /// The sun catching the car: a diamond-bright star glint where the paint's curve mirrors the sun into the lens
    /// (the half-way direction between sun and camera), with a long thin streak like a film lens. It is strongest when
    /// the body rolls through the angle in a drift, and in slow motion it blazes and the whole image blooms.
    public class CarGlint : MonoBehaviour
    {
        public DriftCamera cam;
        DriftCarController car;
        Transform star, streak;
        Material mat;
        float shown;

        void Start()
        {
            car = GetComponent<DriftCarController>();
            mat = TyreFX.ParticleMaterial("DK_GlintMat", StarTex(), Color.white);
            // additive: light only adds
            mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.One); mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.renderQueue = 3100;
            star = Quad("Glint", mat);
            var sm = new Material(mat) { name = "DK_GlintStreak" };
            sm.SetTexture("_BaseMap", StreakTex()); sm.SetTexture("_MainTex", StreakTex());
            streak = Quad("GlintStreak", sm);
        }

        Transform Quad(string n, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = n;
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            q.SetActive(false);
            return q.transform;
        }

        void OnDestroy()
        {
            if (star != null) Destroy(star.gameObject);
            if (streak != null) Destroy(streak.gameObject);
            Atmosphere.SlowGlow(0f);
        }

        void LateUpdate()
        {
            var sun = RenderSettings.sun;
            var c = cam != null ? cam.transform : (Camera.main != null ? Camera.main.transform : null);
            if (sun == null || c == null || car == null || car.Body == null) return;
            bool slow = cam != null && cam.InLaqta;
            Atmosphere.SlowGlow(lastGlow = Mathf.MoveTowards(lastGlow, slow ? 1f : 0f, Time.unscaledDeltaTime * 3f));

            float want = 0f;
            Vector3 at = Vector3.zero;
            // the sun must be up and actually shining (clouds and dust take it away)
            float sunUp = Mathf.Clamp01(-sun.transform.forward.y * 4f) * Mathf.Clamp01(sun.intensity - 0.4f);
            if (!Atmosphere.IsNight && sunUp > 0.05f)
            {
                Vector3 toSun = -sun.transform.forward, toCam = (c.position - car.transform.position).normalized;
                Vector3 h = (toSun + toCam).normalized;
                // find the point on the body facing h: a ray in from outside along -h, onto the car itself
                Vector3 centre = car.Body.worldCenterOfMass + Vector3.up * 0.25f;
                var hits = Physics.RaycastAll(centre + h * 4f, -h, 4f, ~0, QueryTriggerInteraction.Ignore);
                float best = 99f;
                foreach (var hit in hits)
                {
                    if (hit.rigidbody != car.Body || hit.distance > best) continue;
                    best = hit.distance;
                    float facing = Mathf.Max(0f, Vector3.Dot(hit.normal, h));
                    want = Mathf.Pow(facing, 24f) * sunUp;
                    at = hit.point + h * 0.06f;
                }
                // the roll through a slide sweeps the highlight across the body: let it flare as the drift swings
                want *= 0.55f + Mathf.Clamp01(Mathf.Abs(car.DriftAngle) / 35f) * 0.45f;
                if (slow) want = Mathf.Min(1f, want * 2.4f + 0.25f * sunUp);
            }
            shown = Mathf.Lerp(shown, want, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            bool on = shown > 0.03f && best_ok(at);
            star.gameObject.SetActive(on); streak.gameObject.SetActive(on && slow);
            if (!on) return;
            float d = Vector3.Distance(c.position, at);
            float tw = 1f + Mathf.Sin(Time.unscaledTime * 23f) * 0.08f;   // a little twinkle
            star.position = at; star.rotation = Quaternion.LookRotation(at - c.position, c.up) * Quaternion.Euler(0f, 0f, Time.unscaledTime * (slow ? 25f : 60f));
            star.localScale = Vector3.one * (0.25f + shown * 1.1f) * Mathf.Clamp(d * 0.12f, 0.6f, 3f) * tw;
            streak.position = at; streak.rotation = Quaternion.LookRotation(at - c.position, c.up);
            streak.localScale = new Vector3(4.5f * shown, 0.14f, 1f) * Mathf.Clamp(d * 0.12f, 0.6f, 3f);
        }

        float lastGlow;
        public bool Visible => star != null && star.gameObject.activeSelf;
        public float Strength => shown;
        static bool best_ok(Vector3 p) => p != Vector3.zero;

        static Texture2D StarTex()
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DK_GlintStar" };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Exp(-r * r * 60f) * 1.6f + Mathf.Exp(-r * r * 9f) * 0.35f;
                    // four sharp rays and four fainter diagonals: the diamond
                    float rays = Mathf.Exp(-Mathf.Abs(u) * 70f) * Mathf.Exp(-Mathf.Abs(v) * 2.2f) + Mathf.Exp(-Mathf.Abs(v) * 70f) * Mathf.Exp(-Mathf.Abs(u) * 2.2f);
                    float du = (u + v) * 0.7071f, dv = (u - v) * 0.7071f;
                    float diag = (Mathf.Exp(-Mathf.Abs(du) * 90f) * Mathf.Exp(-Mathf.Abs(dv) * 4f) + Mathf.Exp(-Mathf.Abs(dv) * 90f) * Mathf.Exp(-Mathf.Abs(du) * 4f)) * 0.45f;
                    float a = Mathf.Clamp01(core + rays + diag) * Mathf.Clamp01(1f - r);
                    t.SetPixel(x, y, new Color(1f, 0.97f, 0.9f, 1f) * a);
                }
            t.Apply(); return t;
        }

        static Texture2D StreakTex()
        {
            const int W = 256, H = 16;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DK_GlintStreak" };
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f, v = (y + 0.5f) / H * 2f - 1f;
                    float a = Mathf.Exp(-u * u * 3f) * Mathf.Exp(-v * v * 9f);
                    t.SetPixel(x, y, new Color(0.75f, 0.85f, 1f, 1f) * a);   // a cool lens streak, like an anamorphic flare
                }
            t.Apply(); return t;
        }
    }
}

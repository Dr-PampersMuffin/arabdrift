using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Smooth organic shapes for code-built animals and props: ellipsoids with proper smooth normals, joined into one
    /// mesh per colour.
    public class Blob
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<int> t = new List<int>();

        public Blob E(Vector3 c, Vector3 r, Quaternion q, int seg = 12, int rings = 8)
        {
            int start = v.Count;
            for (int i = 0; i <= rings; i++)
            {
                float th = Mathf.PI * i / rings;
                for (int j = 0; j <= seg; j++)
                {
                    float ph = 2f * Mathf.PI * j / seg;
                    var u = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    v.Add(c + q * Vector3.Scale(u, r));
                    n.Add((q * new Vector3(u.x / r.x, u.y / r.y, u.z / r.z)).normalized);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = start + i * (seg + 1) + j, b = a + seg + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b);
                    t.Add(a + 1); t.Add(b + 1); t.Add(b);
                }
            return this;
        }
        public Blob E(Vector3 c, Vector3 r) => E(c, r, Quaternion.identity);
        public Blob E(Vector3 c, Vector3 r, float pitch) => E(c, r, Quaternion.Euler(pitch, 0f, 0f));

        public GameObject Make(string name, Transform parent, Material m, bool shadows = true)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }

    /// The desert's animals, each built from smooth shapes in natural colours and animated in code: a camel herd
    /// grazing and pacing, Rüppell's foxes, houbara bustards, jerboas hopping by the camp and a falcon circling.
    /// They wander near home, and the shy ones run from a car that comes fast.
    public class Animal : MonoBehaviour
    {
        public string species, nameAr;
        public Vector3 home; public float range = 40f, walk = 1.2f, run = 0f, shy = 0f, gait = 1.6f;
        public bool flies, hops;
        public readonly List<(Transform t, float phase)> legs = new List<(Transform, float)>();
        public Transform wingL, wingR, neck;
        Vector3 goal; float wait, phase, groundY, groundT, speed;
        public float Height = 2f;   // for the camera check (centre of the animal)

        void Start() { goal = transform.position; groundY = transform.position.y; }

        public static float Ground(Vector3 p)
        {
            return Physics.Raycast(new Vector3(p.x, 80f, p.z), Vector3.down, out var h, 200f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point.y : 0f;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam != null && (cam.transform.position - transform.position).sqrMagnitude > 600f * 600f) return;   // nobody near: sleep
            float dt = Time.deltaTime;
            if (flies)
            {
                // circles on the thermals, a few slow wingbeats now and then
                phase += dt;
                float a = phase * 0.22f;
                Vector3 p = home + new Vector3(Mathf.Cos(a) * range, Mathf.Sin(phase * 0.3f) * 3f, Mathf.Sin(a) * range);
                Vector3 vel = p - transform.position;
                transform.position = p;
                if (vel.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(vel.normalized) * Quaternion.Euler(0f, 0f, 22f);
                float flap = Mathf.Sin(phase * 0.5f) > 0.6f ? Mathf.Sin(phase * 9f) * 28f : 4f;
                if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
                return;
            }

            // flee a car that comes close and fast
            bool fleeing = false;
            var player = GameFlow.I != null && GameFlow.I.car != null ? GameFlow.I.car.transform : null;
            if (player != null && shy > 0f && run > 0f)
            {
                Vector3 d = transform.position - player.position; d.y = 0f;
                var rb = player.GetComponent<Rigidbody>();
                float v = rb != null ? rb.linearVelocity.magnitude : 0f;
                if (d.magnitude < shy && v > 6f) { goal = transform.position + d.normalized * 25f; wait = 0f; fleeing = true; }
            }
            Vector3 to = goal - transform.position; to.y = 0f;
            if (to.magnitude < 0.6f)
            {
                wait -= dt;
                if (wait <= 0f)
                {
                    Vector2 r = Random.insideUnitCircle * range;
                    goal = home + new Vector3(r.x, 0f, r.y);
                    wait = Random.Range(2f, 7f);
                }
                speed = Mathf.MoveTowards(speed, 0f, dt * 2f);
            }
            else speed = Mathf.MoveTowards(speed, fleeing ? run : walk, dt * (fleeing ? 6f : 1.5f));
            if (to.sqrMagnitude > 0.01f && speed > 0.05f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-2.5f * dt));
            Vector3 pos = transform.position + transform.forward * speed * dt;
            groundT -= dt;
            if (groundT <= 0f) { groundT = 0.25f; groundY = Ground(pos); }
            pos.y = Mathf.Lerp(pos.y, groundY, 1f - Mathf.Exp(-8f * dt));
            phase += dt * speed * gait;
            if (hops) pos.y = groundY + Mathf.Abs(Mathf.Sin(phase * 2f)) * Mathf.Min(0.25f, speed * 0.12f);
            transform.position = pos;
            float swing = Mathf.Clamp01(speed / Mathf.Max(0.1f, walk)) * 24f;
            foreach (var (t, ph) in legs) t.localRotation = Quaternion.Euler(Mathf.Sin(phase + ph) * swing, 0f, 0f);
            if (neck != null) neck.localRotation = Quaternion.Euler(speed < 0.05f ? 38f + Mathf.Sin(Time.time * 0.7f) * 6f : Mathf.Sin(phase * 2f) * 3f, 0f, 0f);   // head down grazing when still
        }

        // ------------------------------------------------------------------ builders
        static Material M(string key, Color c, float smooth = 0.18f) => Mat.Paint(key, c, smooth);

        static Transform Leg(Transform root, Vector3 hip, float len, float thick, Material m, Animal a, float phase, float footScale = 1f)
        {
            var pivot = new GameObject("Leg").transform;
            pivot.SetParent(root, false); pivot.localPosition = hip;
            new Blob().E(new Vector3(0f, -len * 0.27f, 0f), new Vector3(thick, len * 0.3f, thick * 1.15f))
                      .E(new Vector3(0f, -len * 0.72f, 0f), new Vector3(thick * 0.55f, len * 0.3f, thick * 0.6f))
                      .E(new Vector3(0f, -len * 0.98f, thick * 0.3f), new Vector3(thick * 0.9f * footScale, len * 0.035f, thick * 1.2f * footScale))
                      .Make("LegMesh", pivot, m);
            a.legs.Add((pivot, phase));
            return pivot;
        }

        public static Animal Camel(Vector3 pos, Transform parent, float scale = 1f, bool dark = false)
        {
            var go = new GameObject("Camel"); go.transform.SetParent(parent, false);
            var a = go.AddComponent<Animal>();
            a.species = "camel"; a.nameAr = "البوش"; a.walk = 0.9f; a.gait = 2.1f; a.range = 45f; a.Height = 1.8f * scale;
            var m = M(dark ? "M_CamelDark" : "M_Camel", dark ? new Color(0.36f, 0.25f, 0.16f) : new Color(0.66f, 0.5f, 0.32f));
            var body = new GameObject("Body").transform; body.SetParent(go.transform, false);
            new Blob().E(new Vector3(0f, 1.55f, 0f), new Vector3(0.52f, 0.5f, 0.98f))
                      .E(new Vector3(0f, 2.0f, -0.12f), new Vector3(0.38f, 0.42f, 0.55f))     // the hump
                      .E(new Vector3(0f, 1.5f, -0.95f), new Vector3(0.36f, 0.4f, 0.22f))
                      .E(new Vector3(0f, 1.25f, -1.12f), new Vector3(0.05f, 0.34f, 0.05f), -12f)   // tail
                      .E(new Vector3(0f, 1.32f, 0.35f), new Vector3(0.3f, 0.12f, 0.3f))      // chest pad
                      .Make("Torso", body, m);
            var neck = new GameObject("Neck").transform; neck.SetParent(go.transform, false); neck.localPosition = new Vector3(0f, 1.7f, 0.85f);
            new Blob().E(new Vector3(0f, 0.02f, 0.22f), new Vector3(0.2f, 0.26f, 0.34f), -35f)
                      .E(new Vector3(0f, 0.3f, 0.5f), new Vector3(0.16f, 0.32f, 0.18f), -15f)
                      .E(new Vector3(0f, 0.62f, 0.6f), new Vector3(0.14f, 0.22f, 0.14f))
                      .E(new Vector3(0f, 0.78f, 0.82f), new Vector3(0.14f, 0.15f, 0.3f), 8f)     // head
                      .E(new Vector3(0f, 0.72f, 1.06f), new Vector3(0.11f, 0.1f, 0.1f))         // muzzle
                      .E(new Vector3(0.1f, 0.92f, 0.66f), new Vector3(0.03f, 0.06f, 0.03f))
                      .E(new Vector3(-0.1f, 0.92f, 0.66f), new Vector3(0.03f, 0.06f, 0.03f))
                      .Make("NeckHead", neck, m);
            a.neck = neck;
            // camels pace: both legs on one side move together
            Leg(go.transform, new Vector3(0.28f, 1.38f, 0.62f), 1.38f, 0.13f, m, a, 0f, 1.3f);
            Leg(go.transform, new Vector3(0.28f, 1.38f, -0.62f), 1.38f, 0.14f, m, a, 0f, 1.3f);
            Leg(go.transform, new Vector3(-0.28f, 1.38f, 0.62f), 1.38f, 0.13f, m, a, Mathf.PI, 1.3f);
            Leg(go.transform, new Vector3(-0.28f, 1.38f, -0.62f), 1.38f, 0.14f, m, a, Mathf.PI, 1.3f);
            go.transform.localScale = Vector3.one * scale;
            Place(a, pos);
            return a;
        }

        public static Animal Fox(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Fox"); go.transform.SetParent(parent, false);
            var a = go.AddComponent<Animal>();
            a.species = "fox"; a.nameAr = "الثعلب"; a.walk = 1.1f; a.run = 8f; a.shy = 30f; a.gait = 9f; a.range = 30f; a.Height = 0.35f;
            var m = M("M_Fox", new Color(0.78f, 0.6f, 0.4f)); var w = M("M_FoxPale", new Color(0.92f, 0.86f, 0.76f));
            new Blob().E(new Vector3(0f, 0.32f, 0f), new Vector3(0.11f, 0.12f, 0.25f))
                      .E(new Vector3(0f, 0.42f, 0.29f), new Vector3(0.085f, 0.08f, 0.1f))
                      .E(new Vector3(0f, 0.39f, 0.41f), new Vector3(0.032f, 0.032f, 0.08f))
                      .E(new Vector3(0.055f, 0.53f, 0.27f), new Vector3(0.026f, 0.075f, 0.016f))   // the big ears
                      .E(new Vector3(-0.055f, 0.53f, 0.27f), new Vector3(0.026f, 0.075f, 0.016f))
                      .E(new Vector3(0f, 0.3f, -0.42f), new Vector3(0.06f, 0.06f, 0.2f), 18f)
                      .Make("Fox", go.transform, m);
            new Blob().E(new Vector3(0f, 0.27f, -0.56f), new Vector3(0.045f, 0.045f, 0.06f)).E(new Vector3(0f, 0.27f, 0.08f), new Vector3(0.08f, 0.07f, 0.16f)).Make("FoxPale", go.transform, w);
            Leg(go.transform, new Vector3(0.06f, 0.26f, 0.16f), 0.26f, 0.025f, m, a, 0f);
            Leg(go.transform, new Vector3(-0.06f, 0.26f, 0.16f), 0.26f, 0.025f, m, a, Mathf.PI);
            Leg(go.transform, new Vector3(0.06f, 0.26f, -0.16f), 0.26f, 0.028f, m, a, Mathf.PI);
            Leg(go.transform, new Vector3(-0.06f, 0.26f, -0.16f), 0.26f, 0.028f, m, a, 0f);
            Place(a, pos);
            return a;
        }

        public static Animal Houbara(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Houbara"); go.transform.SetParent(parent, false);
            var a = go.AddComponent<Animal>();
            a.species = "houbara"; a.nameAr = "الحبارى"; a.walk = 0.5f; a.run = 6f; a.shy = 35f; a.gait = 7f; a.range = 25f; a.Height = 0.6f;
            var m = M("M_Houbara", new Color(0.7f, 0.6f, 0.43f)); var w = M("M_HoubaraNeck", new Color(0.9f, 0.88f, 0.82f)); var k = M("M_HoubaraDark", new Color(0.18f, 0.16f, 0.14f));
            new Blob().E(new Vector3(0f, 0.55f, 0f), new Vector3(0.16f, 0.16f, 0.3f), 8f).E(new Vector3(0f, 0.6f, -0.3f), new Vector3(0.08f, 0.05f, 0.14f), -12f).Make("Body", go.transform, m);
            var neck = new GameObject("Neck").transform; neck.SetParent(go.transform, false); neck.localPosition = new Vector3(0f, 0.62f, 0.18f);
            new Blob().E(new Vector3(0f, 0.15f, 0.04f), new Vector3(0.06f, 0.19f, 0.065f), -10f).E(new Vector3(0f, 0.36f, 0.08f), new Vector3(0.05f, 0.05f, 0.07f)).Make("Neck", neck, w);
            new Blob().E(new Vector3(0f, 0.37f, 0.16f), new Vector3(0.016f, 0.014f, 0.04f)).E(new Vector3(0.04f, 0.18f, 0.06f), new Vector3(0.02f, 0.12f, 0.03f)).E(new Vector3(-0.04f, 0.18f, 0.06f), new Vector3(0.02f, 0.12f, 0.03f)).Make("Marks", neck, k);
            a.neck = neck;
            Leg(go.transform, new Vector3(0.06f, 0.42f, 0.02f), 0.42f, 0.018f, m, a, 0f);
            Leg(go.transform, new Vector3(-0.06f, 0.42f, 0.02f), 0.42f, 0.018f, m, a, Mathf.PI);
            Place(a, pos);
            return a;
        }

        public static Animal Jerboa(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Jerboa"); go.transform.SetParent(parent, false);
            var a = go.AddComponent<Animal>();
            a.species = "jerboa"; a.nameAr = "الجربوع"; a.walk = 1.4f; a.run = 5f; a.shy = 12f; a.gait = 6f; a.range = 14f; a.hops = true; a.Height = 0.1f;
            var m = M("M_Jerboa", new Color(0.82f, 0.68f, 0.48f)); var w = M("M_JerboaBelly", new Color(0.95f, 0.92f, 0.86f));
            new Blob().E(new Vector3(0f, 0.08f, 0f), new Vector3(0.045f, 0.05f, 0.06f), -20f).E(new Vector3(0f, 0.12f, 0.06f), new Vector3(0.03f, 0.03f, 0.035f))
                      .E(new Vector3(0.018f, 0.16f, 0.05f), new Vector3(0.008f, 0.025f, 0.006f)).E(new Vector3(-0.018f, 0.16f, 0.05f), new Vector3(0.008f, 0.025f, 0.006f))
                      .E(new Vector3(0f, 0.05f, -0.14f), new Vector3(0.006f, 0.006f, 0.12f), -8f).Make("Jerboa", go.transform, m);
            new Blob().E(new Vector3(0f, 0.04f, -0.26f), new Vector3(0.014f, 0.014f, 0.022f)).E(new Vector3(0f, 0.07f, 0.01f), new Vector3(0.035f, 0.035f, 0.045f)).Make("Belly", go.transform, w);
            Place(a, pos);
            return a;
        }

        public static Animal Falcon(Vector3 centre, Transform parent)
        {
            var go = new GameObject("Falcon"); go.transform.SetParent(parent, false);
            var a = go.AddComponent<Animal>();
            a.species = "falcon"; a.nameAr = "الصقر"; a.flies = true; a.range = 38f; a.Height = 0f;
            var m = M("M_Falcon", new Color(0.42f, 0.35f, 0.28f)); var w = M("M_FalconBreast", new Color(0.86f, 0.8f, 0.7f));
            new Blob().E(Vector3.zero, new Vector3(0.09f, 0.09f, 0.24f)).E(new Vector3(0f, 0.03f, 0.22f), new Vector3(0.06f, 0.06f, 0.07f))
                      .E(new Vector3(0f, 0f, -0.3f), new Vector3(0.08f, 0.015f, 0.12f)).Make("Body", go.transform, m);
            new Blob().E(new Vector3(0f, -0.03f, 0.05f), new Vector3(0.07f, 0.06f, 0.15f)).Make("Breast", go.transform, w);
            a.wingL = new GameObject("WingL").transform; a.wingL.SetParent(go.transform, false); a.wingL.localPosition = new Vector3(-0.06f, 0.02f, 0.02f);
            a.wingR = new GameObject("WingR").transform; a.wingR.SetParent(go.transform, false); a.wingR.localPosition = new Vector3(0.06f, 0.02f, 0.02f);
            new Blob().E(new Vector3(-0.45f, 0f, -0.03f), new Vector3(0.45f, 0.014f, 0.13f), Quaternion.Euler(0f, 8f, 0f)).Make("W", a.wingL, m);
            new Blob().E(new Vector3(0.45f, 0f, -0.03f), new Vector3(0.45f, 0.014f, 0.13f), Quaternion.Euler(0f, -8f, 0f)).Make("W", a.wingR, m);
            go.transform.localScale = Vector3.one * 1.5f;
            a.home = centre; go.transform.position = centre;
            return a;
        }

        static void Place(Animal a, Vector3 pos)
        {
            pos.y = Ground(pos);
            a.home = pos;
            a.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        }
    }

    /// A traffic cone: orange with a white band, light, knocked flying when hit.
    public static class Cone
    {
        public static Rigidbody Make(Vector3 pos, Transform parent)
        {
            var go = new GameObject("Cone");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var mk = new MeshKit();
            mk.Lathe(Vector3.zero, new[] { new Vector2(0.24f, 0f), new Vector2(0.24f, 0.04f), new Vector2(0.15f, 0.05f), new Vector2(0.035f, 0.7f), new Vector2(0f, 0.7f) }, 14);
            mk.ToObject("ConeBody", go.transform, Mat.Paint("M_Cone", new Color(1f, 0.38f, 0.08f), 0.45f));
            var band = new MeshKit();
            band.Lathe(Vector3.up * 0.3f, new[] { new Vector2(0.107f, 0f), new Vector2(0.075f, 0.16f), new Vector2(0f, 0.16f) }, 14);
            var b = band.ToObject("ConeBand", go.transform, Mat.Paint("M_ConeBand", new Color(0.95f, 0.95f, 0.92f), 0.6f));
            b.transform.localScale = new Vector3(1.04f, 1f, 1.04f);
            var col = go.AddComponent<CapsuleCollider>(); col.center = new Vector3(0f, 0.33f, 0f); col.radius = 0.16f; col.height = 0.7f;
            var rb = go.AddComponent<Rigidbody>(); rb.mass = 3f; rb.linearDamping = 0.4f; rb.angularDamping = 0.6f;
            return rb;
        }
    }
}

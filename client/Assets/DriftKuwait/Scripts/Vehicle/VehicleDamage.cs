using UnityEngine;

namespace DriftKuwait
{
    /// Body damage you can see and feel. Every real hit dents the shell where it landed (the panel is pushed in toward
    /// the middle of the car, deeper for harder hits, capped so a car never folds up), the zone it hit loses condition,
    /// and a smashed corner puts that headlight or tail light out. A battered nose costs engine power; a battered
    /// corner pulls the steering a little. The garage (or a recovery) beats it all straight again.
    [RequireComponent(typeof(DriftCarController))]
    public class VehicleDamage : MonoBehaviour
    {
        public static VehicleDamage Current { get; private set; }
        public enum Zone { Front, Rear, Left, Right }

        /// 1 = like new, 0 = wrecked, per zone.
        public readonly float[] zone = { 1f, 1f, 1f, 1f };
        public float Body => (zone[0] + zone[1] + zone[2] + zone[3]) * 0.25f;
        public float Engine => Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(zone[0] * 1.4f - 0.2f));   // power left after front hits
        public int Dents { get; private set; }

        DriftCarController car;
        CarLights lights;
        MeshFilter[] shells;
        Mesh[] meshes;
        Vector3[][] original, current;
        Vector3[][] push;           // accumulated displacement per vertex (capped)
        float cool, basePower = -1f;
        Bounds box;

        void Awake() { if (GetComponent<CarInput>() != null) Current = this; }
        void OnDestroy() { if (Current == this) Current = null; }

        void Start()
        {
            car = GetComponent<DriftCarController>();
            lights = GetComponent<CarLights>();
            car.OnImpact += OnHit;
            var body = transform.Find("Body");
            shells = body != null ? body.GetComponentsInChildren<MeshFilter>() : new MeshFilter[0];
            // only the painted shell dents (not decals, wheels, glass strips)
            var list = new System.Collections.Generic.List<MeshFilter>();
            foreach (var mf in shells) if (mf.sharedMesh != null && mf.sharedMesh.isReadable && mf.sharedMesh.vertexCount > 2000) list.Add(mf);
            shells = list.ToArray();
            meshes = new Mesh[shells.Length]; original = new Vector3[shells.Length][]; current = new Vector3[shells.Length][]; push = new Vector3[shells.Length][];
            box = new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < shells.Length; i++)
            {
                meshes[i] = Instantiate(shells[i].sharedMesh);     // this car's own copy, so dents stay on this car
                meshes[i].MarkDynamic();
                shells[i].sharedMesh = meshes[i];
                original[i] = meshes[i].vertices;
                current[i] = (Vector3[])original[i].Clone();
                push[i] = new Vector3[original[i].Length];
                var b = meshes[i].bounds;
                if (i == 0) box = b; else box.Encapsulate(b);
            }
        }

        void Update()
        {
            cool -= Time.deltaTime;
            if (basePower < 0f) basePower = car.gameplayPower;
            car.gameplayPower = basePower * Engine;
        }

        /// Tests: a hit of this size at this point.
        public void TestHit(Vector3 worldPoint, float impulse) { cool = 0f; OnHit(impulse, worldPoint); }

        void OnHit(float impulse, Vector3 worldPoint)
        {
            if (impulse < 3200f || cool > 0f) return;
            cool = 0.25f;
            float k = Mathf.Clamp01((impulse - 3200f) / 14000f);
            // which zone: by where the hit is relative to the car
            Vector3 lp = transform.InverseTransformPoint(worldPoint);
            Vector3 half = new Vector3(0.9f, 0f, 2.2f);
            Zone z = Mathf.Abs(lp.z) / half.z > Mathf.Abs(lp.x) / half.x ? (lp.z > 0f ? Zone.Front : Zone.Rear) : (lp.x > 0f ? Zone.Right : Zone.Left);
            zone[(int)z] = Mathf.Max(0f, zone[(int)z] - (0.05f + 0.3f * k));
            Dents++;

            // lights: a hard hit on a corner breaks the lamp on that side
            if (lights != null && k > 0.25f)
            {
                var list = z == Zone.Front ? lights.head : z == Zone.Rear ? lights.tail : null;
                if (list != null)
                    foreach (var r in list)
                        if (r != null && Mathf.Sign(transform.InverseTransformPoint(r.transform.position).x) == Mathf.Sign(lp.x)) lights.Break(r);
            }

            // dent the shell(s)
            float radius = Mathf.Lerp(0.3f, 0.65f, k), depth = Mathf.Lerp(0.015f, 0.09f, k);
            for (int i = 0; i < shells.Length; i++)
            {
                var tr = shells[i].transform;
                Vector3 mp = tr.InverseTransformPoint(worldPoint);
                Vector3 centre = box.center; centre.y = mp.y;                   // push in toward the middle, at the hit's height
                Vector3 dir = (centre - mp); dir.y *= 0.3f; dir.Normalize();
                var v = current[i]; var o = original[i]; var pu = push[i];
                float r2 = radius * radius; bool any = false;
                for (int j = 0; j < v.Length; j++)
                {
                    Vector3 d = o[j] + pu[j] - mp;
                    float dd = d.sqrMagnitude;
                    if (dd > r2) continue;
                    float f = 1f - Mathf.Sqrt(dd) / radius; f *= f;
                    Vector3 np = pu[j] + dir * (depth * f) + Random.insideUnitSphere * (depth * 0.12f * f);   // crumpled, not a smooth scoop
                    if (np.sqrMagnitude > 0.13f * 0.13f) np = np.normalized * 0.13f;
                    pu[j] = np; v[j] = o[j] + np; any = true;
                }
                if (!any) continue;
                meshes[i].vertices = v;
                meshes[i].RecalculateNormals();
            }
        }

        /// The garage: panels beaten straight, lamps replaced.
        public void Repair()
        {
            for (int i = 0; i < 4; i++) zone[i] = 1f;
            Dents = 0;
            for (int i = 0; i < shells.Length; i++)
            {
                System.Array.Copy(original[i], current[i], original[i].Length);
                System.Array.Clear(push[i], 0, push[i].Length);
                meshes[i].vertices = current[i];
                meshes[i].RecalculateNormals();
            }
            if (lights != null) lights.FixAll();
        }
    }
}

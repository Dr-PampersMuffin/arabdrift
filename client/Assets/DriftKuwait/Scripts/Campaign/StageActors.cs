using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// One of his men behind cover: crouches, rises to fire a burst at your car, ducks again. Two hits and he goes
    /// down (falls back out of the fight, no gore). Also a figure to watch through the lens on a stakeout.
    public class Gunman : MonoBehaviour
    {
        public PersonKit.Person person;
        public Transform target;          // the player's car
        public bool hostile = true, down;
        public bool tagged;               // stakeout: marked through the lens
        public float health = 2f;
        public System.Action<Gunman> OnShotAtPlayer;
        float t, upFor, baseY, fallT;
        bool up;
        Light muzzle;
        Renderer heat;

        public static Gunman Spawn(Transform parent, Vector3 pos, Vector3 face, int variant, bool withCover)
        {
            var look = new PersonKit.Look
            {
                key = "gm_" + variant % 4,
                cloth = variant % 2 == 0 ? new Color(0.10f, 0.10f, 0.11f) : new Color(0.24f, 0.22f, 0.20f),
                cloth2 = new Color(0.12f, 0.12f, 0.12f),
                head = variant % 3 == 0 ? PersonKit.Headwear.Shemagh : variant % 3 == 1 ? PersonKit.Headwear.Ghutra : PersonKit.Headwear.Bare,
                casual = variant % 4 == 3, beard = true,
            };
            float yaw = Quaternion.LookRotation(new Vector3(face.x, 0f, face.z)).eulerAngles.y;
            var p = PersonKit.Build(look, parent, pos, yaw, 1.78f, true);
            var g = p.go.AddComponent<Gunman>();
            g.person = p;
            g.baseY = pos.y;
            var cc = p.go.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 0.95f, 0f); cc.height = 1.9f; cc.radius = 0.45f;
            var ml = new GameObject("Muzzle").AddComponent<Light>();
            ml.transform.SetParent(p.go.transform, false); ml.transform.localPosition = new Vector3(0.3f, 1.35f, 0.6f);
            ml.type = LightType.Point; ml.range = 6f; ml.intensity = 0f; ml.color = new Color(1f, 0.75f, 0.4f); ml.shadows = LightShadows.None;
            g.muzzle = ml;
            if (withCover)
            {
                // a crate or a barrier between him and you, a metre in front of him
                var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cover.name = "Cover";
                cover.transform.SetParent(parent, false);
                Vector3 f = new Vector3(face.x, 0f, face.z).normalized;
                cover.transform.position = pos + f * 1.2f + Vector3.up * 0.55f;
                cover.transform.rotation = Quaternion.LookRotation(f);
                cover.transform.localScale = new Vector3(2.4f, 1.1f, 1.0f);
                cover.GetComponent<Renderer>().sharedMaterial = Mat.Textured("M_St_Crate", TextureKit.Stone, new Color(0.55f, 0.45f, 0.32f), 0.1f, new Vector2(0.5f, 0.5f));
            }
            // a warm glow only the thermal lens shows
            var hq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(hq.GetComponent<Collider>());
            hq.name = "Heat"; hq.transform.SetParent(p.go.transform, false);
            hq.transform.localPosition = new Vector3(0f, 1.0f, 0f); hq.transform.localScale = new Vector3(1.1f, 2.1f, 1f);
            var hr = hq.GetComponent<Renderer>();
            hr.sharedMaterial = TyreFX.ParticleMaterial("DK_HeatGlow", TextureKit.Smoke, new Color(1f, 0.55f, 0.15f, 0.9f));
            hr.enabled = false;
            hq.AddComponent<FaceCamera>();
            g.heat = hr;
            g.t = Random.Range(0.5f, 2.5f);
            return g;
        }

        public void ShowHeat(bool on) { if (heat != null) heat.enabled = on && !down; }

        public void Activate(Transform car) { target = car; hostile = true; up = false; t = Random.Range(0.6f, 2f); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (down)
            {
                if (fallT < 1f)
                {
                    fallT += dt * 2.2f;
                    person.root.localRotation = Quaternion.Euler(-88f * Mathf.SmoothStep(0f, 1f, fallT), 0f, 0f);
                }
                return;
            }
            if (target == null || !hostile) return;
            // face the car
            Vector3 to = target.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 4f);
            t -= dt;
            if (t <= 0f)
            {
                up = !up;
                t = up ? Random.Range(1.4f, 2.4f) : Random.Range(1.2f, 2.8f);
                upFor = 0f;
            }
            // crouched behind the cover, or standing up to fire
            float y = up ? 0f : -0.75f;
            var p = transform.position;
            p.y = Mathf.MoveTowards(p.y, baseY + y, dt * 5f);
            transform.position = p;
            if (up)
            {
                upFor += dt;
                if (upFor > 0.45f && upFor - dt <= 0.45f) Fire();
                muzzle.intensity = upFor > 0.45f && upFor < 0.95f && (Time.time * 30f) % 2f < 1f ? 6f : 0f;
            }
            else muzzle.intensity = 0f;
        }

        void Fire()
        {
            float d = target != null ? Vector3.Distance(target.position, transform.position) : 50f;
            Sfx.PlayAt(d < 30f ? "Q8/A02_enemy_rifle_burst_near" : "Q8/A02_enemy_rifle_burst_far", transform.position + Vector3.up * 1.4f, 0.9f);
            OnShotAtPlayer?.Invoke(this);
        }

        public bool IsUp => !down && transform.position.y > baseY - 0.35f;

        /// A shot from the player; returns true if he went down.
        public bool Shot(float dmg)
        {
            if (down) return false;
            health -= dmg;
            if (health > 0f) { t = Mathf.Min(t, 0.2f); up = false; return false; }   // hit: he ducks
            down = true; muzzle.intensity = 0f; ShowHeat(false);
            var c = GetComponent<Collider>(); if (c != null) c.enabled = false;
            var p = transform.position; p.y = baseY; transform.position = p;
            return true;
        }
    }

    /// A billboard that always faces the camera (heat glows, markers).
    public class FaceCamera : MonoBehaviour
    {
        void LateUpdate()
        {
            var c = Camera.main;
            if (c == null) return;
            Vector3 f = transform.position - c.transform.position; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f);
        }
    }

    /// His helicopter: a dark airframe with spinning rotors and a searchlight sweeping the ground. Flies to a point and
    /// hovers or sweeps; tells you where the light falls (for Ghost Mode), and makes the noise.
    public class Helicopter : MonoBehaviour
    {
        public Vector3 aim;                 // where the searchlight points on the ground
        public Vector3 hoverAt;             // where it wants to be
        public float lightRadius = 11f;
        public bool searchlight = true;
        Transform rotor, tail, beamT;
        Light spot;
        AudioSource loop;
        Vector3 vel;

        public static Helicopter Spawn(Transform parent, Vector3 pos)
        {
            var go = new GameObject("DK_Helicopter");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var h = go.AddComponent<Helicopter>();
            var body = new MeshKit();
            body.Lathe(Vector3.zero, new[] { new Vector2(0f, -1.6f), new Vector2(1.0f, -1.2f), new Vector2(1.25f, 0f), new Vector2(1.0f, 1.3f), new Vector2(0.4f, 2.2f), new Vector2(0f, 2.3f) }, 12);
            var bgo = body.ToObject("Body", go.transform, Mat.Paint("M_Heli", new Color(0.08f, 0.09f, 0.1f), 0.55f, 0.3f));
            bgo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // the lathe's axis along the nose
            var bits = new MeshKit();
            bits.Box(new Vector3(0f, 0.2f, -4.2f), new Vector3(0.35f, 0.45f, 5.2f));      // tail boom
            bits.Box(new Vector3(0f, 0.9f, -6.6f), new Vector3(0.15f, 1.6f, 0.9f));       // fin
            bits.Box(new Vector3(-0.8f, -1.5f, 0.2f), new Vector3(0.12f, 0.12f, 3.4f));   // skids
            bits.Box(new Vector3(0.8f, -1.5f, 0.2f), new Vector3(0.12f, 0.12f, 3.4f));
            bits.Box(new Vector3(0f, 1.35f, 0f), new Vector3(0.3f, 0.5f, 0.3f));          // mast
            bits.ToObject("Bits", go.transform, Mat.Paint("M_HeliBits", new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.4f));
            var rk = new MeshKit();
            rk.Box(Vector3.zero, new Vector3(11f, 0.05f, 0.3f)); rk.Box(Vector3.zero, new Vector3(0.3f, 0.05f, 11f));
            h.rotor = rk.ToObject("Rotor", go.transform, Mat.Paint("M_HeliRotor", new Color(0.05f, 0.05f, 0.05f), 0.3f)).transform;
            h.rotor.localPosition = new Vector3(0f, 1.65f, 0f);
            var tk = new MeshKit();
            tk.Box(Vector3.zero, new Vector3(0.05f, 1.6f, 0.15f));
            h.tail = tk.ToObject("TailRotor", go.transform, Mat.Get("M_HeliRotor")).transform;
            h.tail.localPosition = new Vector3(0.2f, 0.9f, -6.6f);
            // the searchlight and its faint beam
            var sl = new GameObject("Searchlight");
            sl.transform.SetParent(go.transform, false); sl.transform.localPosition = new Vector3(0f, -1.3f, 1.2f);
            h.spot = sl.AddComponent<Light>();
            h.spot.type = LightType.Spot; h.spot.spotAngle = 16f; h.spot.innerSpotAngle = 8f; h.spot.range = 260f; h.spot.intensity = 9000f;
            h.spot.color = new Color(0.92f, 0.95f, 1f); h.spot.shadows = LightShadows.None;
            var beam = new MeshKit();
            beam.Lathe(Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(0.4f, 0f), new Vector2(7f, 60f), new Vector2(0f, 60f) }, 14);
            var bm = beam.ToObject("Beam", sl.transform, TyreFX.ParticleMaterial("DK_HeliBeam", Texture2D.whiteTexture, new Color(0.9f, 0.95f, 1f, 0.07f)));
            bm.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            bm.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            h.beamT = bm.transform;
            h.loop = go.AddComponent<AudioSource>();
            h.loop.clip = Sfx.Clip("Q8/V03_helicopter_loop"); h.loop.loop = true; h.loop.spatialBlend = 1f; h.loop.minDistance = 20f; h.loop.maxDistance = 600f;
            h.loop.volume = 0.9f * Sfx.SfxVolume; h.loop.dopplerLevel = 0.3f;
            if (h.loop.clip != null) h.loop.Play();
            h.hoverAt = pos; h.aim = pos - Vector3.up * 40f;
            return h;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            rotor.Rotate(0f, 1400f * dt, 0f, Space.Self);
            tail.Rotate(2200f * dt, 0f, 0f, Space.Self);
            transform.position = Vector3.SmoothDamp(transform.position, hoverAt, ref vel, 2.2f, 40f);
            Vector3 fwd = vel; fwd.y = 0f;
            if (fwd.sqrMagnitude > 1f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd) * Quaternion.Euler(Mathf.Clamp(vel.magnitude * 0.6f, 0f, 14f), 0f, 0f), dt * 1.5f);
            spot.enabled = searchlight; beamT.gameObject.SetActive(searchlight);
            spot.transform.rotation = Quaternion.Slerp(spot.transform.rotation, Quaternion.LookRotation(aim - spot.transform.position), dt * 3f);
        }

        /// Where the light is actually falling on the ground now.
        public Vector3 LightOnGround
        {
            get
            {
                var o = spot.transform.position; var d = spot.transform.forward;
                if (d.y > -0.05f) return o + d * 200f;
                return o + d * ((o.y - aim.y) / -d.y);
            }
        }

        public bool InLight(Vector3 p) => searchlight && Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(LightOnGround.x, 0f, LightOnGround.z)) < lightRadius;
    }

    /// Markers on the course: a light column (a waypoint, a drop-off, a viewpoint, a bay), and gates of cones.
    public static class Markers
    {
        public static GameObject Beacon(string name, Vector3 pos, Color c)
        {
            var m = TyreFX.ParticleMaterial("DK_StageBeacon_" + ColorUtility.ToHtmlStringRGB(c), Texture2D.whiteTexture, new Color(c.r, c.g, c.b, 0.55f));
            var b = FreeRoam.MakeBeacon(name, pos, m);
            var l = b.GetComponentInChildren<Light>(); if (l != null) l.color = c;
            return b;
        }

        /// Two cone posts across the road at 'along' with a gap of 'width'; returns the root (destroyed when passed).
        public static GameObject Gate(StageWorld w, float along, float width, float lateral = 0f)
        {
            var root = new GameObject("DK_Gate");
            root.transform.SetParent(w.transform, false);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p = w.OnRoad(along, lateral + s * width * 0.5f);
                for (int k = 0; k < 2; k++) Cone.Make(p + w.pack.DirAt(along) * (k * 0.8f), root.transform);
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(post.GetComponent<Collider>());
                post.transform.SetParent(root.transform, false);
                post.transform.position = p + Vector3.up * 1.4f; post.transform.localScale = new Vector3(0.18f, 1.4f, 0.18f);
                post.GetComponent<Renderer>().sharedMaterial = Mat.Paint("M_GatePost", new Color(0.95f, 0.45f, 0.1f), 0.4f);
            }
            return root;
        }
    }
}

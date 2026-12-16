using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The drift crowd: young Kuwaiti and Bedouin men on the pavements round the roundabouts and along the avenue,
    /// in dishdashas and shemaghs, filming on VHS camcorders and snapping flash cameras (it is 1987). They murmur and
    /// whistle while waiting, and jump, cheer and flash when you slide past them. Each one is a 3D skinned person
    /// (PersonKit) with his own body language (Spectator); the crowd size follows the graphics tier.
    public class CrowdSystem : MonoBehaviour
    {
        public DriftCarController player;

        class Fan { public Spectator s; }
        class Group { public Vector3 c, outward; public bool hero; public List<Fan> fans = new List<Fan>(); public AudioSource loop, burst; public float excite, cheerCd, hornCd; public List<GameObject> hazards = new List<GameObject>(); public List<AudioSource> horns = new List<AudioSource>(); public List<Light> heads = new List<Light>(); }

        readonly List<Group> groups = new List<Group>();
        float share = 1f; bool shadows;
        /// Tests: >= 0 forces every group's excitement (crowd reaction screenshots).
        public static float ForceExcite = -1f;
        /// Tests and cutscenes: the camera the crowd should show itself to (null = the main camera).
        public static Camera ViewOverride;
        Light flash; float flashT;
        AudioClip cheer, whistle;
        int groundMask;

        void Start()
        {
            groundMask = ~((1 << 2) | (1 << TrafficSystem.TrafficLayer));
            cheer = Resources.Load<AudioClip>("DriftKuwait/Audio/crowd_cheer_big");
            whistle = Resources.Load<AudioClip>("DriftKuwait/Audio/crowd_whistle");
            var loopClip = Resources.Load<AudioClip>("DriftKuwait/Audio/crowd_drift_loop");
            streetLoop = loopClip;
            share = GfxTier.CrowdShare; shadows = GfxTier.CrowdShadows;

            Random.State saved = Random.state; Random.InitState(87);
            // Round every roundabout: four groups on the corners between the roads (the hero roundabout's corner pavements are the stands)
            foreach (var (c, r) in SalwaBlockBuilder.Islands)
                for (int q = 0; q < 4; q++)
                {
                    float a = (45f + q * 90f + Random.Range(-10f, 10f)) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    bool hero = r > 12f;
                    if (OffRoad(new Vector3(c.x, 0f, c.z), dir, r + 12f, 90f, out var spot))
                    {
                        AddGroup(spot, hero ? Random.Range(10, 14) : Random.Range(6, 10), loopClip, dir, hero ? 7.5f : 5.5f);
                        if (hero) { var g = groups[groups.Count - 1]; g.hero = true; g.outward = dir; ParkCars(g, 7.5f); }
                    }
                }
            // Along the main avenue pavements, where the long slides happen
            for (float z = -330f; z <= 330f; z += 110f)
            {
                float side = Random.value > 0.5f ? 1f : -1f;
                if (OffRoad(new Vector3(0f, 0f, z + Random.Range(-20f, 20f)), new Vector3(side, 0f, 0f), 6f, 60f, out var spot)) AddGroup(spot, Random.Range(5, 8), loopClip, new Vector3(side, 0f, 0f), 5.5f);
            }
            int people = 0; foreach (var g in groups) people += g.fans.Count;
            Debug.Log("[Crowd] groups " + groups.Count + " people " + people + " tier " + GfxTier.Current);
            Random.state = saved;

            flash = new GameObject("CameraFlash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point; flash.color = new Color(0.9f, 0.95f, 1f); flash.range = 7f; flash.intensity = 0f; flash.shadows = LightShadows.None;

            if (player != null) player.OnImpact += OnCarImpact;
            DriftCamera.OnLaqta += OnLaqta;
            started = true;
            foreach (var (z0, z1, edge) in pendingStreets) BuildStreet(z0, z1, edge);
            pendingStreets.Clear();
            foreach (var (c, r, d) in pendingRings) { started = true; AddRing(c, r, d); }
            pendingRings.Clear();
        }

        void OnDestroy() { if (player != null) player.OnImpact -= OnCarImpact; DriftCamera.OnLaqta -= OnLaqta; }

        // ------------------------------------------------------------------ the street: both kerbs lined for a tafheet night
        AudioClip streetLoop; bool started;
        readonly List<(float, float, float)> pendingStreets = new List<(float, float, float)>();

        /// Lines both sides of the north straight (x = 0) from z0 to z1 with the crowd, a few deep, and parked cars nose-in.
        public void AddStreet(float z0, float z1, float edge)
        {
            if (!started) { pendingStreets.Add((z0, z1, edge)); return; }
            BuildStreet(z0, z1, edge);
        }

        /// A ring of onlookers round a circle (the Towers car park, a sand circle in the dunes); parked cars between them,
        /// every other group in the dunes (they all came in their cars), every third in town.
        public void AddRing(Vector3 c, float radius, bool desert)
        {
            if (!started) { pendingRings.Add((c, radius, desert)); return; }
            Random.State saved = Random.state; Random.InitState(1990);
            int n = Mathf.Max(8, Mathf.RoundToInt(2f * Mathf.PI * radius / 15f));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n + Random.Range(-0.05f, 0.05f);
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                AddGroup(c + outward * (radius + 2.4f), Random.Range(7, 11), streetLoop, outward, 7f);
                var g = groups[groups.Count - 1]; g.outward = outward;
                if (i % (desert ? 2 : 3) == 0) { g.hero = true; ParkCars(g, 7f); }
            }
            Random.state = saved;
        }
        readonly List<(Vector3, float, bool)> pendingRings = new List<(Vector3, float, bool)>();

        void BuildStreet(float z0, float z1, float edge)
        {
            Random.State saved = Random.state; Random.InitState(1987);
            int i = 0;
            for (float z = z0; z < z1; z += 24f, i++)
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var outward = new Vector3(sgn, 0f, 0f);
                    var c = new Vector3(sgn * (edge + 2.4f), 0f, z + Random.Range(-4f, 4f));
                    AddGroup(c, Random.Range(8, 12), streetLoop, outward, 8f);
                    var g = groups[groups.Count - 1]; g.outward = outward;
                    if ((i + (sgn > 0 ? 1 : 0)) % 3 == 0) { g.hero = true; ParkCars(g, 8f); }
                }
            Random.state = saved;
        }

        // ------------------------------------------------------------------ the meet: parked cars, hazards, horns
        static readonly string[] ParkedIds = { "tr_pickup", "tr_suv", "tr_sedan_big", "tr_taxi" };
        AudioClip horn;
        float flashy = -1f;
        /// Parked cars at the meet (tests read it).
        public int Parked;
        public int Groups => groups.Count;

        /// The crowd came in their cars: parked along the kerb beside the group, hazards blinking, horns ready.
        void ParkCars(Group g, float halfWidth)
        {
            if (horn == null) horn = Resources.Load<AudioClip>("DriftKuwait/Audio/horn");
            Vector3 along = Vector3.Cross(Vector3.up, g.outward).normalized;
            int n = GfxTier.CrowdShare >= 0.6f ? 2 : 1;
            var amber = Mat.Glow("DK_Hazard", new Color(1f, 0.55f, 0.08f), 6f);
            for (int i = 0; i < n; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Vector3 p = g.c + along * side * (halfWidth + 4.2f) + g.outward * 1.2f;
                if (OnRoad(p, 1.5f)) continue;
                // nose-in toward the roundabout at an angle, like cars pulled up to watch: their headlights light the slide at night
                Quaternion rot = Quaternion.LookRotation((-g.outward + along * side * 0.7f).normalized) * Quaternion.Euler(0f, Random.Range(-6f, 6f), 0f);
                if (Physics.CheckBox(p + Vector3.up * 1.1f, new Vector3(1.2f, 0.6f, 2.6f), rot, ~((1 << 2) | (1 << TrafficSystem.TrafficLayer)), QueryTriggerInteraction.Ignore)) continue;
                var car = CarFactory.BuildDisplay(ParkedIds[(groups.Count + i) % ParkedIds.Length], transform);
                if (car == null) continue;
                p.y = Ground(p) + 0.02f;
                car.transform.SetPositionAndRotation(p, rot);
                var head = new GameObject("Headlights").AddComponent<Light>();
                head.transform.SetParent(car.transform, false);
                head.transform.localPosition = new Vector3(0f, 0.75f, 2.3f);
                head.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                head.type = LightType.Spot; head.spotAngle = 62f; head.range = 34f; head.intensity = 5f;
                head.color = new Color(1f, 0.93f, 0.78f); head.shadows = LightShadows.None;
                head.enabled = Atmosphere.IsNight;
                g.heads.Add(head);
                var bc = car.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.75f, 0f); bc.size = new Vector3(1.8f, 1.4f, 4.5f);
                foreach (var (x, z) in new[] { (-0.72f, 2.18f), (0.72f, 2.18f), (-0.72f, -2.2f), (0.72f, -2.2f) })
                {
                    var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(lamp.GetComponent<Collider>());
                    lamp.transform.SetParent(car.transform, false);
                    lamp.transform.localPosition = new Vector3(x, 0.72f, z); lamp.transform.localScale = Vector3.one * 0.16f;
                    lamp.GetComponent<Renderer>().sharedMaterial = amber;
                    lamp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    g.hazards.Add(lamp);
                }
                Parked++;
                var hs = car.AddComponent<AudioSource>();
                hs.spatialBlend = 1f; hs.minDistance = 8f; hs.maxDistance = 110f; hs.rolloffMode = AudioRolloffMode.Linear;
                g.horns.Add(hs);
            }
        }

        /// A big slide past the meet: every horn goes, one after the other, like at a real meet.
        System.Collections.IEnumerator HornChorus(Group g)
        {
            int k = groups.IndexOf(g);
            foreach (var h in g.horns)
            {
                if (h == null || horn == null) continue;
                var clip = Sfx.HornClip(k++) ?? horn;   // a different car, a different horn
                h.pitch = Random.Range(0.96f, 1.04f);
                h.PlayOneShot(clip, 0.8f * Sfx.SfxVolume);
                yield return new WaitForSeconds(Random.Range(0.08f, 0.3f));
                h.pitch = Random.Range(0.96f, 1.04f);
                h.PlayOneShot(clip, 0.6f * Sfx.SfxVolume);
                yield return new WaitForSeconds(Random.Range(0.15f, 0.35f));
            }
        }

        /// The لقطة: the crowd nearby explodes, flashes go off, horns.
        void OnLaqta()
        {
            if (player == null) return;
            Vector3 pp = player.transform.position; pp.y = 0f;
            foreach (var g in groups)
            {
                if ((g.c - pp).magnitude > 95f) continue;
                g.excite = 1f; g.cheerCd = 4f;
                if (cheer != null) { g.burst.pitch = Random.Range(0.96f, 1.04f); g.burst.PlayOneShot(cheer, 1f * Sfx.SfxVolume); }
                if (g.horns.Count > 0) { g.hornCd = 6f; StartCoroutine(HornChorus(g)); }
            }
            flashT = 0.08f;
        }

        /// A real hit near a group: hands on heads.
        void OnCarImpact(float impulse, Vector3 at)
        {
            if (impulse < 4000f) return;
            foreach (var g in groups)
                if ((g.c - new Vector3(at.x, 0f, at.z)).sqrMagnitude < 45f * 45f)
                    foreach (var f in g.fans) f.s.Shock();
        }

        /// All spectators (tests and the event camera read them).
        public IEnumerable<Spectator> All { get { foreach (var g in groups) foreach (var f in g.fans) yield return f.s; } }

        static bool OnRoad(Vector3 p, float margin)
        {
            if (SalwaBlockBuilder.OnStand(p)) return false;   // the hero roundabout's corner pavements
            foreach (var r in SalwaBlockBuilder.RoadRects)
                if (p.x > r.x - margin && p.x < r.y + margin && p.z > r.z - margin && p.z < r.w + margin) return true;
            foreach (var (c, rad) in SalwaBlockBuilder.Islands)
                if ((new Vector3(p.x - c.x, 0f, p.z - c.z)).magnitude < rad + 16f) return true;   // the roundabout ring road
            return false;
        }

        /// Walks out from 'from' along 'dir' until it leaves the asphalt, then a few metres more onto the pavement.
        static bool OffRoad(Vector3 from, Vector3 dir, float start, float max, out Vector3 spot)
        {
            for (float d = start; d < max; d += 2f)
            {
                var p = from + dir * d;
                if (!OnRoad(p, 0.5f)) { spot = p + dir * 1.6f; return true; }   // just past the kerb: on the pavement, in front of the walls
            }
            spot = Vector3.zero; return false;
        }

        void AddGroup(Vector3 c, int n, AudioClip loopClip, Vector3 outward, float halfWidth)
        {
            var g = new Group { c = c };
            var root = new GameObject("CrowdGroup").transform; root.SetParent(transform, false); root.position = c;
            n = Mathf.Max(3, Mathf.RoundToInt(n * share));
            Vector3 along = Vector3.Cross(Vector3.up, outward).normalized;
            float faceYaw = Mathf.Atan2(-outward.x, -outward.z) * Mathf.Rad2Deg;   // facing back toward the road
            Spectator prev = null;
            for (int i = 0; i < n; i++)
            {
                // a line along the kerb, one or two deep, in little clusters of friends
                Vector3 pos = c + along * Mathf.Lerp(-halfWidth, halfWidth, (i + Random.Range(-0.3f, 0.3f)) / Mathf.Max(1, n - 1)) + outward * Random.Range(-0.5f, 1.4f);
                pos.y = Ground(pos);
                float h = Random.Range(1.66f, 1.86f);
                var person = PersonKit.Build(PersonKit.RandomLook(), root, pos, faceYaw + Random.Range(-25f, 25f), h, shadows);
                var s = new Spectator(person, pos, faceYaw + Random.Range(-20f, 20f));
                if (prev != null && Random.value < 0.7f) { s.neighbour = prev; if (prev.neighbour == null) prev.neighbour = s; }
                prev = s;
                g.fans.Add(new Fan { s = s });
            }
            g.loop = root.gameObject.AddComponent<AudioSource>();
            g.loop.clip = loopClip; g.loop.loop = true; g.loop.spatialBlend = 1f; g.loop.minDistance = 6f; g.loop.maxDistance = 70f;
            g.loop.rolloffMode = AudioRolloffMode.Linear; g.loop.volume = 0f;
            if (loopClip != null) { g.loop.time = Random.Range(0f, loopClip.length * 0.9f); g.loop.Play(); }
            g.burst = root.gameObject.AddComponent<AudioSource>();
            g.burst.spatialBlend = 1f; g.burst.minDistance = 8f; g.burst.maxDistance = 90f; g.burst.rolloffMode = AudioRolloffMode.Linear;
            groups.Add(g);
        }

        float Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 40f, groundMask, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return 0f;
        }

        void Update()
        {
            var cam = ViewOverride != null ? ViewOverride : Camera.main;
            if (cam == null) return;
            if (player == null)
            {
                // no car (menus, tests between cars): still show/hide by distance so nobody stays switched off
                Vector3 c0 = cam.transform.position;
                foreach (var g in groups)
                {
                    bool vis = (g.c - c0).magnitude < 260f;
                    foreach (var f in g.fans) if (f.s.p.smr.enabled != vis) { f.s.p.smr.enabled = vis; if (f.s.p.prop != null) f.s.p.prop.gameObject.SetActive(vis); }
                }
                return;
            }
            float dt = Time.deltaTime;
            Vector3 pp = player.transform.position;
            Vector3 cp = cam.transform.position;
            float drift = Mathf.Abs(player.DriftAngle);
            flashT -= dt; flash.intensity = flashT > 0f ? 6f : 0f;
            bool blink = Mathf.Repeat(Time.time, 0.9f) < 0.45f;

            if (flashy < 0f)
            {
                // a car dressed to show off: every premium piece fitted turns heads from further away, and louder
                flashy = 0f;
                foreach (var cat in new[] { Customs.Cat.Wing, Customs.Cat.Neon, Customs.Cat.Smoke, Customs.Cat.Stickers, Customs.Cat.Exhaust, Customs.Cat.Fenders })
                    if (Customs.Fitted(CarCatalog.SelectedId, cat) >= 0) flashy += 1f;
            }
            foreach (var g in groups)
            {
                float d = Vector3.Distance(new Vector3(pp.x, 0f, pp.z), g.c);
                float show = Mathf.Clamp01((55f + flashy * 8f - d) / 40f) * Mathf.Clamp01((drift - 12f) / 25f) * Mathf.Clamp01(player.SpeedKmh / 30f) * (1f + flashy * 0.12f);
                if (ForceExcite >= 0f) show = ForceExcite;
                g.excite = Mathf.MoveTowards(g.excite, show, dt * (show > g.excite ? 3f : 0.6f));
                g.cheerCd -= dt; g.hornCd -= dt;
                foreach (var hz in g.hazards) if (hz != null && hz.activeSelf != blink) hz.SetActive(blink);
                foreach (var hl in g.heads) if (hl != null && hl.enabled != Atmosphere.IsNight) hl.enabled = Atmosphere.IsNight;
                if (g.horns.Count > 0 && g.excite > 0.9f && g.hornCd <= 0f) { g.hornCd = Random.Range(9f, 14f); StartCoroutine(HornChorus(g)); }
                if (g.loop.clip != null) g.loop.volume = (0.18f + 0.62f * g.excite) * Sfx.SfxVolume;
                if (g.excite > 0.55f && g.cheerCd <= 0f && cheer != null)
                {
                    g.cheerCd = Random.Range(5f, 8f);
                    g.burst.pitch = Random.Range(0.95f, 1.05f);
                    g.burst.PlayOneShot(Random.value > 0.35f ? cheer : (whistle ?? cheer), 0.9f * Sfx.SfxVolume);
                }

                float camD = (g.c - cp).magnitude;
                bool animate = camD < GfxTier.CrowdAnimRange;
                bool visible = camD < 260f;
                foreach (var f in g.fans)
                {
                    if (f.s.p.smr.enabled != visible) { f.s.p.smr.enabled = visible; if (f.s.p.prop != null) f.s.p.prop.gameObject.SetActive(visible); }
                    if (!animate) continue;
                    f.s.Tick(dt, Time.time, pp, player.Body.linearVelocity, player.SpeedKmh, drift, g.excite);
                    Vector3 away = f.s.home - pp; away.y = 0f;
                    if (away.magnitude < 1.8f && player.SpeedKmh > 8f)   // ploughing into the crowd scrubs speed, never traps the car
                        player.Body.linearVelocity *= 1f - Mathf.Clamp01(2.5f * dt);
                    // camera flashes from the ones taking photos
                    if (f.s.Snapping && g.excite > 0.3f && flashT <= -0.25f && Random.value < dt * 2f)
                    {
                        var head = f.s.p.bones[(int)PersonKit.B.Head].position;
                        flash.transform.position = head + (cp - head).normalized * 0.4f;
                        flashT = 0.06f;
                    }
                }
            }
        }
    }
}

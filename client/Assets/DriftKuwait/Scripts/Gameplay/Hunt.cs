using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// صيد الطيور: Bu Nabeel drives the pickup out along the desert highway; you stand in the back with a pump shotgun.
    /// Flocks cross the sky; drag to move the sight, lift your finger to fire. Five shells, then reload (tap the shells,
    /// or it reloads by itself when empty). Ninety seconds; whoever brings down the most birds wins. Only flying birds,
    /// they fall in a puff of feathers.
    public class Hunt : MonoBehaviour
    {
        public DriftCarController car;
        public DriveHUD hud;
        public static Hunt I { get; private set; }
        public static bool Running => I != null && I.running;

        public const float RoundTime = 90f;
        public const int MagSize = 5;
        public const float TruckKmh = 46f;
        public const float Range = 78f;

        // ---- state (public for the tests)
        public bool running, finished;
        public int birds, shots, hitShots, doubles, streak, bestStreak, shells;
        public float timeLeft;
        public long lastPay;
        public Vector2 sight = new Vector2(0.5f, 0.62f);   // viewport position of the sight
        public float spreadDeg = 2.1f;
        public static long Best { get { try { return long.Parse(PlayerPrefs.GetString("dk_hunt_best", "0")); } catch { return 0; } } }

        GameObject beacon, truck;
        DisplayWheels wheels;
        PersonKit.Person gunner;
        Transform gun;
        float[] cum; float s;
        Vector3 carPos; Quaternion carRot;
        DriftCamera driftCam;
        float camYaw, pan, fireCool, reloadT, spawnT, sayT, enterHold;
        bool reloading, away = true;   // away: the car has left the beacon since the last hunt

        void Awake() { I = this; }

        void Start()
        {
            var r = DesertBuilder.Route;
            if (r.Count < 30) return;
            cum = new float[r.Count];
            for (int i = 1; i < r.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(r[i - 1], r[i]);
            Vector3 f = (r[11] - r[9]).normalized, right = Vector3.Cross(Vector3.up, f);
            beacon = FreeRoam.MakeBeacon("Beacon_Hunt", r[10] - right * 9.5f, TyreFX.ParticleMaterial("DK_BeaconMat", Texture2D.whiteTexture, new Color(1f, 0.74f, 0.2f, 0.75f)));
            BuildBirdPrototype();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (running) Restore();
            if (beacon != null) Destroy(beacon);
            if (proto != null) Destroy(proto);
            ClearBirds();
        }

        public Vector3 BeaconPos => beacon != null ? beacon.transform.position : Vector3.zero;

        void OnRoute(float d, out Vector3 pos, out Vector3 fwd)
        {
            var r = DesertBuilder.Route;
            int i = 1;
            while (i < r.Count - 1 && cum[i] < d) i++;
            float k = Mathf.InverseLerp(cum[i - 1], cum[i], d);
            fwd = r[i] - r[i - 1]; fwd.y = 0f; fwd.Normalize();
            pos = Vector3.Lerp(r[i - 1], r[i], k) + Vector3.Cross(Vector3.up, fwd) * 3f;
        }

        // =============================================================================================== start / end
        public void StartHunt()
        {
            if (running || cum == null || car == null) return;
            running = true; finished = false;
            birds = shots = hitShots = doubles = streak = bestStreak = 0; shells = MagSize; timeLeft = RoundTime;
            reloading = false; fireCool = 0f; spawnT = 0.3f; sayT = 6f; pan = 0f; sight = new Vector2(0.5f, 0.62f);
            ClearBirds();

            carPos = car.transform.position; carRot = car.transform.rotation;
            car.gameObject.SetActive(false);
            var cam = Camera.main;
            if (cam != null) { driftCam = cam.GetComponent<DriftCamera>(); if (driftCam != null) driftCam.enabled = false; }
            if (hud != null) { var hc = hud.GetComponent<Canvas>(); if (hc != null) hc.enabled = false; }

            truck = CarFactory.BuildDisplay("tr_pickup", null);
            if (truck == null) truck = new GameObject("HuntTruck");
            wheels = truck.GetComponent<DisplayWheels>();
            s = cum[10];
            OnRoute(s, out var p, out var fw);
            p.y = 0.03f;
            truck.transform.SetPositionAndRotation(p, Quaternion.LookRotation(fw));
            camYaw = Quaternion.LookRotation(fw).eulerAngles.y;

            var look = new PersonKit.Look { key = "hunter", head = PersonKit.Headwear.Shemagh, casual = true, cloth = new Color(0.55f, 0.5f, 0.38f), cloth2 = new Color(0.36f, 0.33f, 0.24f) };
            gunner = PersonKit.Build(look, null, Vector3.zero, 0f, 1.76f, true);
            gunner.go.transform.SetParent(truck.transform, false);
            gunner.go.transform.localPosition = new Vector3(0f, 0.92f, -1.35f);
            gunner.go.transform.localRotation = Quaternion.identity;
            gun = BuildGun(gunner.go.transform);
            PoseArms();

            BuildUI();
            Sfx.Play("ui_whoosh", 0.8f);
            Sfx.Play("shotgun_pump", 0.9f);
            Line("يلّا .. الطيور طالعة من الجنوب. صيدها وهي طايرة!");
            Place(0f);
        }

        void EndHunt()
        {
            if (!running) return;
            running = false; finished = true;
            lastPay = birds * 120L + doubles * 150L + bestStreak * 40L;
            Wallet.Add(lastPay, birds);
            bool record = birds > Best;
            if (record) { try { PlayerPrefs.SetString("dk_hunt_best", birds.ToString()); PlayerPrefs.Save(); } catch { } }
            GameCenter.Report(GameCenter.HuntBirds, birds);
            Sfx.Play("ui_reward", 0.9f);
            ShowResults(record);
        }

        void Restore()
        {
            running = false; away = false;
            ClearBirds();
            if (truck != null) Destroy(truck);
            truck = null; gunner = null; gun = null;
            if (car != null)
            {
                car.transform.SetPositionAndRotation(carPos, carRot);
                car.gameObject.SetActive(true);
                var rb = car.GetComponent<Rigidbody>();
                if (rb != null) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                Physics.SyncTransforms();
            }
            if (driftCam != null) driftCam.enabled = true;
            if (hud != null) { var hc = hud.GetComponent<Canvas>(); if (hc != null) hc.enabled = true; }
            if (ui != null) Destroy(ui.gameObject);
            ui = null;
        }

        /// Leave now (the "اطلع" button, the results screen, tests).
        public void Leave() { if (running) { running = false; finished = false; } Restore(); }

        // =============================================================================================== the gunner and his gun
        static Transform BuildGun(Transform parent)
        {
            var root = new GameObject("Shotgun").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0.12f, 1.42f, 0.28f);
            var steel = Mat.Paint("M_GunSteel", new Color(0.09f, 0.09f, 0.1f), 0.55f);
            var wood = Mat.Paint("M_GunWood", new Color(0.36f, 0.2f, 0.1f), 0.35f);
            var mk = new MeshKit();
            mk.Cylinder(new Vector3(0f, 0.02f, 0.42f), Vector3.forward, 0.018f, 0.78f, 10);   // barrel
            mk.Cylinder(new Vector3(0f, -0.02f, 0.34f), Vector3.forward, 0.016f, 0.6f, 10);   // magazine tube
            mk.Box(new Vector3(0f, 0f, 0.02f), new Vector3(0.05f, 0.08f, 0.2f));               // receiver
            mk.ToObject("Steel", root, steel);
            var wk = new MeshKit();
            wk.Box(new Vector3(0f, -0.03f, 0.32f), new Vector3(0.055f, 0.05f, 0.2f));          // pump
            wk.Box(new Vector3(0f, -0.04f, -0.2f), new Vector3(0.045f, 0.09f, 0.3f), Quaternion.Euler(-8f, 0f, 0f));   // stock
            wk.ToObject("Wood", root, wood);
            return root;
        }

        void PoseArms()
        {
            if (gunner == null) return;
            void Rot(PersonKit.B b, Vector3 e) { var t = gunner.bones[(int)b]; if (t != null) t.localRotation = gunner.rest[(int)b] * Quaternion.Euler(e); }
            Rot(PersonKit.B.ArmR, new Vector3(-75f, 0f, 12f));
            Rot(PersonKit.B.ForeR, new Vector3(-30f, 0f, 0f));
            Rot(PersonKit.B.ArmL, new Vector3(-85f, 0f, -18f));
            Rot(PersonKit.B.ForeL, new Vector3(-10f, 0f, 0f));
        }

        // =============================================================================================== birds
        class Bird { public Transform t, wingL, wingR; public Vector3 vel; public bool dead, scattered; public float flap, life; public Flock flock; }
        class Flock { public Vector3 vel; public bool scattered; }
        public readonly List<Transform> Alive = new List<Transform>();   // tests: birds still flying
        readonly List<Bird> flying = new List<Bird>();
        GameObject proto;

        void BuildBirdPrototype()
        {
            proto = new GameObject("BirdProto");
            proto.SetActive(false);
            var brown = Mat.Paint("M_DuckBrown", new Color(0.45f, 0.33f, 0.22f), 0.2f);
            var grey = Mat.Paint("M_DuckGrey", new Color(0.55f, 0.52f, 0.48f), 0.2f);
            var green = Mat.Paint("M_DuckHead", new Color(0.06f, 0.32f, 0.16f), 0.6f);
            var white = Mat.Paint("M_DuckRing", new Color(0.92f, 0.92f, 0.88f), 0.2f);
            var bill = Mat.Paint("M_DuckBill", new Color(0.95f, 0.7f, 0.15f), 0.3f);
            new Blob().E(Vector3.zero, new Vector3(0.13f, 0.11f, 0.25f)).E(new Vector3(0f, 0f, -0.26f), new Vector3(0.07f, 0.03f, 0.08f)).Make("Body", proto.transform, brown, false);
            new Blob().E(new Vector3(0f, -0.04f, 0.06f), new Vector3(0.11f, 0.08f, 0.16f)).Make("Breast", proto.transform, grey, false);
            new Blob().E(new Vector3(0f, 0.06f, 0.29f), new Vector3(0.065f, 0.065f, 0.08f)).Make("Head", proto.transform, green, false);
            new Blob().E(new Vector3(0f, 0.03f, 0.22f), new Vector3(0.06f, 0.025f, 0.03f)).Make("Ring", proto.transform, white, false);
            new Blob().E(new Vector3(0f, 0.05f, 0.38f), new Vector3(0.03f, 0.015f, 0.05f)).Make("Bill", proto.transform, bill, false);
            var wl = new GameObject("WingL").transform; wl.SetParent(proto.transform, false); wl.localPosition = new Vector3(-0.09f, 0.04f, 0.04f);
            var wr = new GameObject("WingR").transform; wr.SetParent(proto.transform, false); wr.localPosition = new Vector3(0.09f, 0.04f, 0.04f);
            new Blob().E(new Vector3(-0.3f, 0f, -0.04f), new Vector3(0.3f, 0.015f, 0.12f), Quaternion.Euler(0f, 10f, 0f)).Make("W", wl, grey, false);
            new Blob().E(new Vector3(0.3f, 0f, -0.04f), new Vector3(0.3f, 0.015f, 0.12f), Quaternion.Euler(0f, -10f, 0f)).Make("W", wr, grey, false);
            proto.transform.localScale = Vector3.one * 2.6f;
        }

        void ClearBirds()
        {
            foreach (var b in flying) if (b.t != null) Destroy(b.t.gameObject);
            flying.Clear(); Alive.Clear();
        }

        /// A flock in a V, crossing in front of the truck; 'head-on' ones come straight over.
        public void SpawnFlock(int n = -1, bool headOn = false)
        {
            var cam = Camera.main;
            if (cam == null || proto == null) return;
            if (n < 0) n = Random.Range(5, 10);
            Vector3 F = cam.transform.forward; F.y = 0f; F.Normalize();
            Vector3 R = Vector3.Cross(Vector3.up, F);
            float side = Random.value < 0.5f ? -1f : 1f;
            float truckV = TruckKmh / 3.6f;
            Vector3 centre, vel;
            if (headOn)
            {
                centre = cam.transform.position + F * Random.Range(80f, 100f) + R * Random.Range(-14f, 14f) + Vector3.up * Random.Range(16f, 24f);
                vel = -F * Random.Range(7f, 9f) + R * Random.Range(-1.5f, 1.5f);
            }
            else
            {
                centre = cam.transform.position + F * Random.Range(38f, 62f) + R * side * Random.Range(30f, 44f) + Vector3.up * Random.Range(11f, 21f);
                vel = -R * side * Random.Range(8.5f, 11.5f) + F * truckV * 0.85f;
            }
            var fl = new Flock { vel = vel };
            Vector3 back = -vel.normalized; Vector3 perp = Vector3.Cross(Vector3.up, vel.normalized);
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) / 2; float sgn = i % 2 == 0 ? 1f : -1f;
                Vector3 off = i == 0 ? Vector3.zero : back * (k * 2.6f) + perp * sgn * (k * 2.1f) + Vector3.up * Random.Range(-0.6f, 0.6f);
                var go = Instantiate(proto, centre + off, Quaternion.LookRotation(vel.normalized));
                go.name = "Bird"; go.SetActive(true);
                var b = new Bird { t = go.transform, wingL = go.transform.Find("WingL"), wingR = go.transform.Find("WingR"), vel = vel, flap = Random.value * 6f, flock = fl };
                flying.Add(b); Alive.Add(b.t);
            }
        }

        void Birds(float dt)
        {
            var cam = Camera.main;
            Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var b = flying[i];
                if (b.t == null) { flying.RemoveAt(i); continue; }
                if (b.dead)
                {
                    b.vel += Vector3.down * 14f * dt;
                    b.t.position += b.vel * dt;
                    b.t.Rotate(new Vector3(260f, 90f, 410f) * dt, Space.Self);
                    b.life += dt;
                    if (b.life > 3.5f || b.t.position.y < Animal.Ground(b.t.position) - 0.5f) { Destroy(b.t.gameObject); flying.RemoveAt(i); }
                    continue;
                }
                if (b.flock.scattered && !b.scattered)
                {
                    b.scattered = true;
                    b.vel = b.vel * 1.35f + Random.insideUnitSphere * 5f + Vector3.up * Random.Range(2f, 5f);
                }
                b.flap += dt * (b.scattered ? 16f : 11f);
                b.t.position += b.vel * dt + Vector3.up * Mathf.Sin(b.flap * 0.35f) * 0.25f * dt;
                b.t.rotation = Quaternion.LookRotation(b.vel.normalized);
                float a = Mathf.Sin(b.flap) * 38f;
                if (b.wingL != null) b.wingL.localRotation = Quaternion.Euler(0f, 0f, a);
                if (b.wingR != null) b.wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
                Vector3 d = b.t.position - cp;
                bool behind = cam != null && Vector3.Dot(d, cam.transform.forward) < -25f;
                if (d.magnitude > 230f || behind) { Alive.Remove(b.t); Destroy(b.t.gameObject); flying.RemoveAt(i); }
            }
        }

        static void Feathers(Vector3 at)
        {
            var go = new GameObject("Feathers"); go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.duration = 0.3f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f); main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.93f, 0.88f, 0.95f), new Color(0.5f, 0.38f, 0.26f, 0.95f));
            main.gravityModifier = 0.12f; main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)30) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.25f;
            var ns = ps.noise; ns.enabled = true; ns.strength = 0.8f; ns.frequency = 0.6f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = TyreFX.ParticleMaterial("DK_FeatherMat", Texture2D.whiteTexture, Color.white);
            ps.Play();
        }

        // =============================================================================================== shooting
        /// Fires at the current sight. Returns the birds brought down (tests call this directly).
        public int Fire()
        {
            if (!running || fireCool > 0f) return 0;
            if (shells <= 0) { Sfx.Play("ui_click", 0.6f); if (!reloading) StartReload(); return 0; }
            var cam = Camera.main;
            if (cam == null) return 0;
            shells--; shots++; fireCool = 0.55f; reloading = false;
            Sfx.Play("shotgun_fire", 1f);
            StartCoroutine(PumpLater());
            kick = 1f;
            var ray = cam.ViewportPointToRay(new Vector3(sight.x, sight.y, 0f));
            int down = 0; bool scare = false;
            foreach (var b in flying)
            {
                if (b.dead || b.t == null) continue;
                Vector3 d = b.t.position - ray.origin;
                float dist = d.magnitude;
                if (dist > 120f) continue;
                if (dist < 60f && !b.flock.scattered) { b.flock.scattered = true; scare = true; }   // the bang scares the flock nearby
                if (dist > Range) continue;
                float allowed = spreadDeg + Mathf.Atan2(0.45f, dist) * Mathf.Rad2Deg;
                if (Vector3.Angle(ray.direction, d) > allowed) continue;
                b.dead = true; down++;
                b.vel = b.vel * 0.3f + ray.direction * 3f;
                Alive.Remove(b.t);
                Feathers(b.t.position);
            }
            if (scare) Sfx.Play("birds_takeoff", 0.6f);
            if (down > 0)
            {
                birds += down; hitShots++; streak++; bestStreak = Mathf.Max(bestStreak, streak);
                Sfx.Play("bird_hit", 0.9f);
                if (down >= 2) { doubles++; Popup(down == 2 ? "ضربة مزدوجة!" : "ضربة ثلاثية!", UIKit.Gold, true); }
                else Popup(streak >= 3 ? "إصابة " + streak + "x" : "إصابة", streak >= 3 ? UIKit.Gold : UIKit.Cream, false);
                if (Random.value < 0.35f) Line(down >= 2 ? "يا سلااام! ثنتين بطلقة وحدة!" : streak >= 3 ? "ما شاء الله .. ما تخطي!" : "زين يا ولدي!");
            }
            else { streak = 0; if (Random.value < 0.25f) Line("فاتتك! قدّم شوي عن الطير."); }
            if (shells == 0) StartReload();
            return down;
        }

        IEnumerator PumpLater()
        {
            yield return new WaitForSeconds(0.28f);
            if (running && shells > 0) Sfx.Play("shotgun_pump", 0.9f);
        }

        public void StartReload()
        {
            if (!running || shells >= MagSize) return;
            reloading = true; reloadT = 0.45f;
        }

        void ReloadTick(float dt)
        {
            if (!reloading) return;
            reloadT -= dt;
            if (reloadT > 0f) return;
            shells++; reloadT = 0.34f;
            Sfx.Play("shotgun_shell", 0.8f);
            if (shells >= MagSize) { reloading = false; Sfx.Play("shotgun_pump", 0.9f); }
        }

        // =============================================================================================== loop
        float kick;
        int touchId = -1; Vector2 lastTouch; bool mouseDrag;

        void HandleInput()
        {
            if (PreviewHooks.Active) return;
            float k = 1.15f / Mathf.Max(1f, Screen.height);
            if (Input.touchCount > 0)
            {
                foreach (var t in Input.touches)
                {
                    if (touchId < 0 && t.phase == TouchPhase.Began)
                    {
                        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
                        touchId = t.fingerId; lastTouch = t.position;
                    }
                    if (t.fingerId != touchId) continue;
                    if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary) { Move((t.position - lastTouch) * k); lastTouch = t.position; }
                    if (t.phase == TouchPhase.Ended) { touchId = -1; Fire(); }
                    if (t.phase == TouchPhase.Canceled) touchId = -1;
                }
                return;
            }
            if (Input.GetMouseButtonDown(0) && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())) { mouseDrag = true; lastTouch = Input.mousePosition; }
            if (mouseDrag && Input.GetMouseButton(0)) { Vector2 m = Input.mousePosition; Move((m - lastTouch) * k); lastTouch = m; }
            if (mouseDrag && Input.GetMouseButtonUp(0)) { mouseDrag = false; Fire(); }
        }

        void Move(Vector2 d)
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 2f;
            sight += new Vector2(d.x / aspect, d.y);
            sight.x = Mathf.Clamp(sight.x, 0.06f, 0.94f);
            sight.y = Mathf.Clamp(sight.y, 0.3f, 0.78f);
        }

        /// Truck along the road, camera behind the gunner, the gun following the sight.
        void Place(float dt)
        {
            float total = cum[cum.Length - 1];
            float step = TruckKmh / 3.6f * dt;
            s = Mathf.Min(s + step, total - 5f);
            OnRoute(s, out var p, out var fw);
            p.y = 0.03f;
            var want = Quaternion.LookRotation(fw);
            truck.transform.SetPositionAndRotation(p, dt > 0f ? Quaternion.Slerp(truck.transform.rotation, want, 1f - Mathf.Exp(-3f * dt)) : want);
            if (wheels != null) wheels.Roll(step);

            // the view pans when the sight nears an edge
            float edge = sight.x < 0.18f ? sight.x - 0.18f : sight.x > 0.82f ? sight.x - 0.82f : 0f;
            pan = Mathf.Clamp(pan + edge * 160f * dt, -70f, 70f);
            float ty = truck.transform.eulerAngles.y;
            camYaw = dt > 0f ? Mathf.LerpAngle(camYaw, ty + pan, 1f - Mathf.Exp(-4f * dt)) : ty + pan;
            var cam = Camera.main;
            if (cam != null)
            {
                var yaw = Quaternion.Euler(0f, camYaw, 0f);
                Vector3 eye = truck.transform.position + yaw * new Vector3(0.7f, 3.4f, -7.6f);
                cam.transform.SetPositionAndRotation(eye, yaw * Quaternion.Euler(-5f - kick * 1.5f, 0f, 0f));
                if (cam.fieldOfView < 55f || cam.fieldOfView > 70f) cam.fieldOfView = 62f;
                // the gunner turns to the sight; the gun points where the sight is
                if (gunner != null && gun != null)
                {
                    var ray = cam.ViewportPointToRay(new Vector3(sight.x, sight.y, 0f));
                    Vector3 aim = ray.GetPoint(60f);
                    Vector3 flat = aim - gunner.go.transform.position; flat.y = 0f;
                    if (flat.sqrMagnitude > 1f)
                        gunner.go.transform.rotation = Quaternion.Slerp(gunner.go.transform.rotation, Quaternion.LookRotation(flat.normalized), dt > 0f ? 1f - Mathf.Exp(-10f * dt) : 1f);
                    gun.rotation = Quaternion.LookRotation((aim - gun.position).normalized) * Quaternion.Euler(-kick * 12f, 0f, 0f);
                }
            }
            kick = Mathf.MoveTowards(kick, 0f, dt * 5f);
        }

        void Update()
        {
            if (car == null) return;
            float dt = Time.deltaTime;
            if (!running)
            {
                if (finished || beacon == null || hud == null || hud.InPursuit || DesertActivities.Busy || !car.gameObject.activeSelf) { enterHold = 0f; return; }
                Vector3 d = beacon.transform.position - car.transform.position; d.y = 0f;
                if (!away) { if (d.sqrMagnitude > 100f) away = true; enterHold = 0f; return; }
                if (d.sqrMagnitude < 25f && car.SpeedKmh < 35f)
                {
                    if (enterHold == 0f) hud.Callout("صيد الطيور", UIKit.Gold);
                    enterHold += dt;
                    if (enterHold > 1.2f) { enterHold = 0f; StartHunt(); }
                }
                else enterHold = 0f;
                return;
            }
            timeLeft -= dt;
            fireCool = Mathf.Max(0f, fireCool - dt);
            HandleInput();
            ReloadTick(dt);
            spawnT -= dt;
            if (spawnT <= 0f && timeLeft > 3f)
            {
                int live = 0; foreach (var b in flying) if (!b.dead) live++;
                if (live < 22) SpawnFlock(-1, Random.value < 0.22f);
                spawnT = Random.Range(2.2f, 4.2f);
            }
            Birds(dt);
            Place(dt);
            sayT -= dt;
            UpdateUI();
            if (timeLeft <= 0f) EndHunt();
        }

        void LateUpdate()
        {
            // keep the scripted camera after anything else that moved it
            if (running && truck != null) Place(0f);
        }

        // =============================================================================================== UI
        Canvas ui;
        Text countTxt, timeTxt, popTxt, lineTxt;
        RectTransform sightRt;
        Image[] shellImgs;
        GameObject resultsPanel;
        float popT, lineT;

        void BuildUI()
        {
            if (ui != null) Destroy(ui.gameObject);
            ui = UIKit.MakeCanvas("DK_Hunt", 25);
            var safe = UIKit.SafeArea(ui.transform);

            // the sight
            var tex = SightTexture();
            var si = UIKit.Img(ui.transform, "Sight", Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)), Color.white);
            si.raycastTarget = false;
            sightRt = si.rectTransform; sightRt.anchorMin = sightRt.anchorMax = new Vector2(0.5f, 0.5f); sightRt.sizeDelta = new Vector2(150f, 150f);

            // birds and clock, top centre
            var top = UIKit.Panel(safe, "Top", new Color(0.035f, 0.06f, 0.11f, 0.72f), "hud/panel");
            UIKit.Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(520f, 120f));
            countTxt = UIKit.Label(top.transform, "Count", "", 52, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Black, false);
            UIKit.Place(countTxt.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(300f, 100f));
            timeTxt = UIKit.Label(top.transform, "Time", "", 52, UIKit.Cream, TextAnchor.MiddleLeft, UIKit.Digital, false);
            UIKit.Place(timeTxt.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(180f, 100f));

            // shells, top left: tap to reload
            var sb = UIKit.Button(safe, "Shells", new Color(0.035f, 0.06f, 0.11f, 0.72f), StartReload, "hud/panel");
            UIKit.Place((RectTransform)sb.transform, new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(420f, 120f));
            shellImgs = new Image[MagSize];
            for (int i = 0; i < MagSize; i++)
            {
                var sh = UIKit.Img(sb.transform, "Shell" + i, null, new Color(0.82f, 0.1f, 0.08f));
                UIKit.Place(sh.rectTransform, new Vector2(0f, 0.5f), new Vector2(146f + i * 52f, 8f), new Vector2(34f, 74f));
                var brass = UIKit.Img(sh.transform, "Brass", null, new Color(0.85f, 0.66f, 0.25f));
                UIKit.Place(brass.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(38f, 18f));
                shellImgs[i] = sh;
            }
            var rl = UIKit.Label(sb.transform, "T", "تلقيم", 34, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(rl.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(112f, 100f));   // left of the shells, not under them

            // leave, top right
            var lv = UIKit.Button(safe, "Leave", UIKit.Ink, Leave, "hud/panel_sharp");
            UIKit.Place((RectTransform)lv.transform, new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(200f, 100f));
            var ll = UIKit.Label(lv.transform, "T", "اطلع", 38, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(ll.rectTransform);

            popTxt = UIKit.Label(safe, "Pop", "", 66, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black, false);
            UIKit.Place(popTxt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(900f, 120f));
            popTxt.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.7f);

            var lp = UIKit.Panel(safe, "LineBox", new Color(0.035f, 0.06f, 0.11f, 0.8f), "hud/panel");
            UIKit.Place(lp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(1100f, 100f));   // under the clock, clear of the truck
            lineTxt = UIKit.Label(lp.transform, "T", "", 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black, false);
            UIKit.Stretch(lineTxt.rectTransform, 24f, 24f, 8f, 8f);
            lp.gameObject.SetActive(false);
        }

        static Texture2D sightTex;
        static Texture2D SightTexture()
        {
            if (sightTex != null) return sightTex;
            const int N = 128;
            sightTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "DK_Sight", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x - N / 2 + 0.5f, dy = y - N / 2 + 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f; Color c = Color.white;
                    if (Mathf.Abs(r - 50f) < 2.6f) a = 1f;                                                   // ring
                    if ((Mathf.Abs(dx) < 2f && Mathf.Abs(dy) > 30f && Mathf.Abs(dy) < 62f) || (Mathf.Abs(dy) < 2f && Mathf.Abs(dx) > 30f && Mathf.Abs(dx) < 62f)) a = 1f;   // ticks
                    if (r < 4.5f) { a = 1f; c = new Color(0.95f, 0.15f, 0.1f); }                              // red dot
                    if (a == 0f && (Mathf.Abs(r - 50f) < 4.5f)) { a = 0.45f; c = Color.black; }              // dark edge for contrast on the sky
                    px[y * N + x] = new Color(c.r, c.g, c.b, a);
                }
            sightTex.SetPixels32(px); sightTex.Apply();
            return sightTex;
        }

        void Popup(string text, Color c, bool big)
        {
            if (popTxt == null) return;
            popTxt.text = UIKit.Ar(text); popTxt.color = c; popTxt.fontSize = big ? 78 : 60; popT = 1.1f;
        }

        void Line(string text)
        {
            if (lineTxt == null || sayT > 0f && lineT > 0f) return;
            lineTxt.text = UIKit.Ar("بو نبيل:  " + text);
            lineTxt.transform.parent.gameObject.SetActive(true);
            lineT = 2.6f; sayT = 5f;
        }

        void UpdateUI()
        {
            if (ui == null) return;
            if (sightRt != null)
            {
                var cr = (RectTransform)ui.transform;
                sightRt.anchoredPosition = new Vector2((sight.x - 0.5f) * cr.rect.width, (sight.y - 0.5f) * cr.rect.height);
                sightRt.localScale = Vector3.one * (1f + kick * 0.25f);
            }
            if (countTxt != null) countTxt.text = UIKit.Ar("الطيور  " + UIKit.Num(birds));
            if (timeTxt != null) { int n = Mathf.Max(0, Mathf.CeilToInt(timeLeft)); timeTxt.text = (n / 60) + ":" + (n % 60).ToString("00"); }
            if (shellImgs != null) for (int i = 0; i < shellImgs.Length; i++) shellImgs[i].color = i < shells ? new Color(0.82f, 0.1f, 0.08f) : new Color(1f, 1f, 1f, 0.12f);
            popT -= Time.deltaTime;
            if (popTxt != null) { popTxt.enabled = popT > 0f; popTxt.transform.localScale = Vector3.one * (1f + Mathf.Max(0f, popT - 0.9f) * 1.5f); }
            lineT -= Time.deltaTime;
            if (lineTxt != null && lineT <= 0f) lineTxt.transform.parent.gameObject.SetActive(false);
        }

        void ShowResults(bool record)
        {
            if (ui == null) BuildUI();
            if (sightRt != null) sightRt.gameObject.SetActive(false);
            if (lineTxt != null) lineTxt.transform.parent.gameObject.SetActive(false);
            var p = UIKit.Panel(ui.transform, "Results", new Color(0.07f, 0.06f, 0.05f, 0.94f), "hud/panel");
            resultsPanel = p.gameObject;
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 620f));
            var t = UIKit.Label(p.transform, "T", record ? "رقم جديد!" : "انتهى الصيد", 64, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 90f));
            float acc = shots > 0 ? hitShots * 100f / shots : 0f;
            string[] rows =
            {
                UIKit.Ar("صدت  " + UIKit.Num(birds) + "  طير"),
                UIKit.Ar("ضربات مزدوجة  " + UIKit.Num(doubles) + "     أطول سلسلة  " + UIKit.Num(bestStreak)),
                UIKit.Ar("أفضل صيد لك  " + UIKit.Num(Best) + "     الدقة  " + UIKit.Num(Mathf.RoundToInt(acc)) + "٪"),
                UIKit.Ar("+" + UIKit.Dig(lastPay) + " كاش"),
            };
            var l = UIKit.Label(p.transform, "L", string.Join("\n", rows), 44, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Black, false);
            UIKit.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 280f));
            void Btn(string txt, Vector2 at, System.Action a, bool gold)
            {
                var b = UIKit.Button(p.transform, txt, gold ? UIKit.Gold : new Color(0.26f, 0.28f, 0.32f), a, "hud/panel_sharp");
                UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), at, new Vector2(300f, 100f));
                var bl = UIKit.Label(b.transform, "T", txt, 38, gold ? new Color(0.12f, 0.08f, 0.03f) : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(bl.rectTransform);
            }
            Btn("صيدة ثانية", new Vector2(-170f, 50f), () => { Restore(); finished = false; StartHunt(); }, true);
            Btn("رجوع", new Vector2(170f, 50f), () => { Restore(); finished = false; }, false);
        }
    }
}

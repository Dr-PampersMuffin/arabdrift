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
    public partial class Hunt : MonoBehaviour
    {
        public DriftCarController car;
        public DriveHUD hud;
        public static Hunt I { get; private set; }
        public static bool Running => I != null && I.running;

        public const float RoundTime = 90f;
        public const int MagSize = 5;
        public const float TruckKmh = 46f;
        public const float Range = 78f;
        /// The hunting 4x4: سفاري, the 2007-style desert SUV (no real badges).
        public const string HuntCar = "tr_safari";
        /// Inside the cabin (driver and shooter in view) or behind the car; the player switches, and it is remembered.
        public static bool CabinView { get { try { return PlayerPrefs.GetInt("dk_hunt_cabin2", 0) == 1; } catch { return false; } } set { try { PlayerPrefs.SetInt("dk_hunt_cabin2", value ? 1 : 0); } catch { } } }

        // ---- state (public for the tests)
        public bool running, finished;
        public int birds, shots, hitShots, doubles, streak, bestStreak, shells;
        public float timeLeft;
        public long lastPay;
        public Vector2 sight = new Vector2(0.5f, 0.62f);   // viewport position of the sight
        public float spreadDeg = 2.1f;
        public static long Best { get { try { return long.Parse(PlayerPrefs.GetString("dk_hunt_best", "0")); } catch { return 0; } } }

        GameObject beacon, truck;
        public Transform Truck => truck != null ? truck.transform : null;   // footage: the drone camera follows it
        DisplayWheels wheels;
        PersonKit.Person gunner, driver;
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
            Guide.Add("hunt", "صيد الطيور", "اطلع من سلوى على طريق البر .. العمود الذهبي على يسار الطريق بعد البداية بشوي",
                "خفّف تحت ٣٥ وادخل الدائرة الذهبية ووقّف .. وبتطلع لك «صيد الطيور»",
                () => beacon != null ? beacon.transform.position : (Vector3?)null, new Color(1f, 0.55f, 0.15f), 1);
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            Guide.Remove("hunt");
            if (running) Restore();
            if (beacon != null) Destroy(beacon);
            if (protos != null) foreach (var pr in protos) if (pr != null) Destroy(pr);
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
            pos = Vector3.Lerp(r[i - 1], r[i], k) + Vector3.Cross(Vector3.up, fwd) * (3f + lane);   // online: each player in a lane of their own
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

            truck = CarFactory.BuildDisplay(HuntCar, null);
            if (truck == null) truck = new GameObject("HuntTruck");
            wheels = truck.GetComponent<DisplayWheels>();
            s = cum[10];
            OnRoute(s, out var p, out var fw);
            p.y = 0.03f;
            truck.transform.SetPositionAndRotation(p, Quaternion.LookRotation(fw));
            camYaw = Quaternion.LookRotation(fw).eulerAngles.y;

            // Bu Nabeel drives (left), the player shoots from the passenger seat (right)
            HuntCabin.Build(truck.transform, out driver, out gunner);
            gun = BuildGun(gunner.go.transform);
            System.Array.Clear(Bag, 0, Bag.Length);
            PoseArms();

            BuildUI();
            Sfx.Play("ui_whoosh", 0.8f);
            Sfx.Play("shotgun_shell", 0.9f);
            Line("يلّا .. الطيور طالعة من يمينك. الشوزن فيه خمس طلقات!");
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
            truck = null; gunner = null; driver = null; gun = null;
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
            ClearRivals();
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
        /// The three kinds of bird in the hunt, all common in Kuwait's desert in winter. None protected.
        public enum Kind { Duck, Qata, Dove }
        public static string NameAr(Kind k) => k == Kind.Duck ? "بطّة خضيري" : k == Kind.Qata ? "قطا" : "قمري";

        class Bird { public Transform t, wingL, wingR, legs; public Vector3 vel, walk; public bool dead, scattered, ground; public float flap, life, peck; public Flock flock; public Kind kind; public int id = -1; }
        class Flock { public Vector3 vel; public bool scattered, ground, flushed; public Kind kind; public Vector3 centre; }
        public readonly List<Transform> Alive = new List<Transform>();   // tests: birds still alive (flying or on the ground)
        public readonly int[] Bag = new int[3];                          // birds down by kind
        readonly List<Bird> flying = new List<Bird>();
        GameObject[] protos;

        void BuildBirdPrototype()
        {
            protos = new[] { MakeProto(Kind.Duck), MakeProto(Kind.Qata), MakeProto(Kind.Dove) };
        }

        static GameObject MakeProto(Kind k)
        {
            var go = new GameObject("BirdProto_" + k);
            go.SetActive(false);
            Material M(string n, Color c, float sm) => Mat.Paint("M_Bird" + k + n, c, sm);
            var tr = go.transform;
            if (k == Kind.Duck)
            {
                // mallard drake: green head, white collar, chestnut breast, grey flanks, brown back, black curled tail,
                // grey wings with the blue speculum, yellow bill, orange legs
                new Blob().E(new Vector3(0f, 0.01f, 0f), new Vector3(0.13f, 0.1f, 0.24f)).Make("Flank", tr, M("Flank", new Color(0.66f, 0.64f, 0.6f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.06f, -0.02f), new Vector3(0.1f, 0.05f, 0.2f)).Make("Back", tr, M("Back", new Color(0.36f, 0.3f, 0.24f), 0.25f), false);
                new Blob().E(new Vector3(0f, -0.01f, 0.13f), new Vector3(0.1f, 0.09f, 0.1f)).Make("Breast", tr, M("Breast", new Color(0.42f, 0.2f, 0.12f), 0.3f), false);
                new Blob().E(new Vector3(0f, 0.02f, -0.25f), new Vector3(0.06f, 0.035f, 0.07f)).Make("Tail", tr, M("Tail", new Color(0.06f, 0.06f, 0.07f), 0.4f), false);
                new Blob().E(new Vector3(0f, 0.09f, 0.21f), new Vector3(0.035f, 0.04f, 0.05f)).Make("Ring", tr, M("Ring", new Color(0.95f, 0.95f, 0.92f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.13f, 0.27f), new Vector3(0.055f, 0.06f, 0.07f)).Make("Head", tr, M("Head", new Color(0.05f, 0.33f, 0.18f), 0.8f), false);
                new Blob().E(new Vector3(0f, 0.115f, 0.36f), new Vector3(0.026f, 0.012f, 0.045f)).Make("Bill", tr, M("Bill", new Color(0.92f, 0.78f, 0.2f), 0.4f), false);
                Wings(tr, 0.34f, M("Wing", new Color(0.55f, 0.53f, 0.5f), 0.2f), M("Prim", new Color(0.34f, 0.32f, 0.3f), 0.2f), M("Spec", new Color(0.18f, 0.25f, 0.75f), 0.8f));
                Legs(tr, M("Legs", new Color(0.95f, 0.5f, 0.12f), 0.3f), 0.09f);
                tr.localScale = Vector3.one * 2.4f;
            }
            else if (k == Kind.Qata)
            {
                // sandgrouse: sandy buff, black throat band, pin tail, dark primaries; small, fast
                var sand = M("Body", new Color(0.78f, 0.66f, 0.45f), 0.15f);
                new Blob().E(Vector3.zero, new Vector3(0.1f, 0.085f, 0.16f)).Make("Body", tr, sand, false);
                new Blob().E(new Vector3(0f, 0.04f, -0.02f), new Vector3(0.08f, 0.04f, 0.13f)).Make("Back", tr, M("Back", new Color(0.62f, 0.5f, 0.32f), 0.15f), false);
                new Blob().E(new Vector3(0f, -0.01f, 0.1f), new Vector3(0.075f, 0.02f, 0.03f)).Make("Band", tr, M("Band", new Color(0.12f, 0.1f, 0.08f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.05f, 0.17f), new Vector3(0.045f, 0.045f, 0.05f)).Make("Head", tr, M("Head", new Color(0.8f, 0.64f, 0.38f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.04f, 0.225f), new Vector3(0.012f, 0.01f, 0.02f)).Make("Bill", tr, M("Bill", new Color(0.4f, 0.4f, 0.42f), 0.3f), false);
                new Blob().E(new Vector3(0f, 0.0f, -0.24f), new Vector3(0.012f, 0.008f, 0.1f)).Make("Pin", tr, M("Pin", new Color(0.3f, 0.26f, 0.2f), 0.2f), false);
                Wings(tr, 0.26f, sand, M("Prim", new Color(0.2f, 0.18f, 0.16f), 0.2f), null);
                Legs(tr, M("Legs", new Color(0.7f, 0.62f, 0.5f), 0.2f), 0.06f);
                tr.localScale = Vector3.one * 2.3f;
            }
            else
            {
                // turtle dove: blue-grey head, pinkish breast, rufous scaled back, dark tail with a white tip
                new Blob().E(Vector3.zero, new Vector3(0.085f, 0.08f, 0.15f)).Make("Body", tr, M("Body", new Color(0.62f, 0.5f, 0.48f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.04f, -0.02f), new Vector3(0.07f, 0.035f, 0.12f)).Make("Back", tr, M("Back", new Color(0.55f, 0.36f, 0.22f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.06f, 0.15f), new Vector3(0.04f, 0.042f, 0.045f)).Make("Head", tr, M("Head", new Color(0.5f, 0.54f, 0.6f), 0.3f), false);
                new Blob().E(new Vector3(0f, 0.05f, 0.2f), new Vector3(0.01f, 0.009f, 0.018f)).Make("Bill", tr, M("Bill", new Color(0.2f, 0.2f, 0.22f), 0.3f), false);
                new Blob().E(new Vector3(0f, 0.01f, -0.2f), new Vector3(0.04f, 0.012f, 0.09f)).Make("Tail", tr, M("Tail", new Color(0.22f, 0.22f, 0.24f), 0.2f), false);
                new Blob().E(new Vector3(0f, 0.01f, -0.29f), new Vector3(0.042f, 0.012f, 0.02f)).Make("Tip", tr, M("Tip", new Color(0.95f, 0.95f, 0.95f), 0.2f), false);
                Wings(tr, 0.24f, M("Wing", new Color(0.5f, 0.36f, 0.25f), 0.2f), M("Prim", new Color(0.28f, 0.26f, 0.26f), 0.2f), null);
                Legs(tr, M("Legs", new Color(0.8f, 0.35f, 0.35f), 0.3f), 0.05f);
                tr.localScale = Vector3.one * 2.2f;
            }
            return go;
        }

        /// Two wings, each an inner wing plus darker primaries toward the tip (and a coloured patch if given).
        static void Wings(Transform tr, float span, Material inner, Material prim, Material patch)
        {
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var w = new GameObject(sd < 0 ? "WingL" : "WingR").transform;
                w.SetParent(tr, false); w.localPosition = new Vector3(sd * 0.07f, 0.05f, 0.03f);
                new Blob().E(new Vector3(sd * span * 0.38f, 0f, -0.02f), new Vector3(span * 0.4f, 0.014f, 0.1f), Quaternion.Euler(0f, sd * -6f, 0f)).Make("Inner", w, inner, false);
                new Blob().E(new Vector3(sd * span * 0.86f, 0f, -0.06f), new Vector3(span * 0.3f, 0.01f, 0.07f), Quaternion.Euler(0f, sd * -18f, 0f)).Make("Prim", w, prim, false);
                if (patch != null) new Blob().E(new Vector3(sd * span * 0.42f, 0.008f, -0.08f), new Vector3(span * 0.16f, 0.006f, 0.03f)).Make("Patch", w, patch, false);
            }
        }

        static void Legs(Transform tr, Material m, float len)
        {
            var legs = new GameObject("Legs").transform; legs.SetParent(tr, false);
            var k = new MeshKit();
            for (int sd = -1; sd <= 1; sd += 2)
            {
                k.Cylinder(new Vector3(sd * 0.035f, -0.06f - len * 0.5f, 0.02f), Vector3.up, 0.008f, len, 6);
                k.Box(new Vector3(sd * 0.035f, -0.06f - len, 0.04f), new Vector3(0.035f, 0.006f, 0.05f));
            }
            k.ToObject("L", legs, m);
            legs.gameObject.SetActive(false);   // tucked in flight
        }

        static readonly float[] KindSpeed = { 10f, 14f, 11.5f };

        void ClearBirds()
        {
            foreach (var b in flying) if (b.t != null) Destroy(b.t.gameObject);
            flying.Clear(); Alive.Clear();
        }

        Bird NewBird(Kind kind, Vector3 pos, Vector3 vel, Flock fl, bool ground)
        {
            var go = Instantiate(protos[(int)kind], pos, Quaternion.LookRotation(vel.sqrMagnitude > 0.01f ? vel.normalized : Vector3.forward));
            go.name = "Bird"; go.SetActive(true);
            var b = new Bird { t = go.transform, wingL = go.transform.Find("WingL"), wingR = go.transform.Find("WingR"), legs = go.transform.Find("Legs"), vel = vel, flap = Random.value * 6f, flock = fl, kind = kind, ground = ground, peck = Random.value * 5f };
            if (b.legs != null) b.legs.gameObject.SetActive(ground);
            if (ground) { b.walk = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(0.15f, 0.4f); b.t.rotation = Quaternion.LookRotation(b.walk.normalized); }
            flying.Add(b); Alive.Add(b.t);
            return b;
        }

        static Kind RandomKind() { float r = Random.value; return r < 0.5f ? Kind.Duck : r < 0.8f ? Kind.Qata : Kind.Dove; }

        /// A flock in a V, crossing in front of the car; 'head-on' ones come straight over.
        public void SpawnFlock(int n = -1, bool headOn = false)
        {
            var cam = Camera.main;
            if (cam == null || protos == null) return;
            var kind = RandomKind();
            if (n < 0) n = kind == Kind.Qata ? Random.Range(8, 14) : Random.Range(5, 10);
            Vector3 F = truck != null ? truck.transform.forward : cam.transform.forward; F.y = 0f; F.Normalize();
            Vector3 R = Vector3.Cross(Vector3.up, F);
            Vector3 from = truck != null ? truck.transform.position : cam.transform.position;
            float side = Random.value < 0.7f ? 1f : -1f;   // mostly the shooter's side
            float truckV = TruckKmh / 3.6f, v = KindSpeed[(int)kind] * Random.Range(0.9f, 1.15f);
            Vector3 centre, vel;
            if (headOn)
            {
                centre = from + F * Random.Range(80f, 100f) + R * Random.Range(-14f, 14f) + Vector3.up * Random.Range(16f, 24f);
                vel = -F * v * 0.8f + R * Random.Range(-1.5f, 1.5f);
            }
            else
            {
                centre = from + F * Random.Range(38f, 62f) + R * side * Random.Range(30f, 44f) + Vector3.up * Random.Range(11f, 21f);
                vel = -R * side * v + F * truckV * 0.85f;
            }
            Place(-1, kind, false, n, centre, vel);
        }

        /// Spawns or (online, as host) sends a flock; online guests only spawn what the host sends.
        void Place(int id, Kind kind, bool ground, int n, Vector3 centre, Vector3 vel)
        {
            if (net != null && net.phase == HuntNet.Phase.Running)
            {
                if (!net.IsHost) return;
                id = net.SendFlock(kind, ground, n, centre, vel);
            }
            SpawnAt(id, kind, ground, n, centre, vel);
        }

        /// Online: a flock the host sent.
        public void SpawnFromNet(int id, Kind kind, bool ground, int n, Vector3 centre, Vector3 vel)
        {
            if (!running || protos == null) return;
            SpawnAt(id, kind, ground, n, centre, vel);
        }

        /// Lays the flock out the same way on every phone (the offsets come from the flock's id).
        void SpawnAt(int id, Kind kind, bool ground, int n, Vector3 centre, Vector3 vel)
        {
            var rng = new System.Random(id >= 0 ? id * 7919 + 17 : Random.Range(0, int.MaxValue));
            float Rr(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
            var fl = new Flock { vel = vel, kind = kind, centre = centre, ground = ground };
            Vector3 back = vel.sqrMagnitude > 0.01f ? -vel.normalized : Vector3.back, perp = Vector3.Cross(Vector3.up, -back);
            for (int i = 0; i < n; i++)
            {
                Bird b;
                if (ground)
                {
                    Vector3 p = centre + new Vector3(Rr(-4f, 4f), 0f, Rr(-4f, 4f));
                    p.y = Animal.Ground(p) + 0.17f * protos[(int)kind].transform.localScale.y;
                    b = NewBird(kind, p, Vector3.zero, fl, true);
                }
                else
                {
                    int k = (i + 1) / 2; float sgn = i % 2 == 0 ? 1f : -1f;
                    float gap = kind == Kind.Qata ? 1.4f : 2.4f;
                    Vector3 off = i == 0 ? Vector3.zero : back * (k * gap) + perp * sgn * (k * gap * 0.8f) + Vector3.up * Rr(-0.6f, 0.6f);
                    b = NewBird(kind, centre + off, vel, fl, false);
                }
                b.id = id >= 0 ? id * 32 + i : -1;
            }
        }

        /// Birds resting and feeding on the sand ahead, off the road; they take off when the car gets close or at a shot.
        public void SpawnGroundFlock(int n = -1, float ahead = -1f)
        {
            if (protos == null || truck == null) return;
            var kind = Random.value < 0.6f ? Kind.Qata : Random.value < 0.5f ? Kind.Dove : Kind.Duck;
            if (n < 0) n = Random.Range(6, 12);
            if (ahead < 0f) ahead = Random.Range(75f, 120f);
            Vector3 F = truck.transform.forward; F.y = 0f; F.Normalize();
            Vector3 R = Vector3.Cross(Vector3.up, F);
            float side = Random.value < 0.7f ? 1f : -1f;
            Vector3 c = truck.transform.position + F * ahead + R * side * Random.Range(16f, 40f);
            Place(-1, kind, true, n, c, Vector3.zero);
        }

        /// The flock on the ground takes off, away from the car.
        void Flush(Flock fl)
        {
            if (fl.flushed) return;
            fl.flushed = true; fl.ground = false;
            Vector3 away = fl.centre - (truck != null ? truck.transform.position : fl.centre - Vector3.forward); away.y = 0f; away.Normalize();
            Vector3 dir = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * away;
            fl.vel = dir * KindSpeed[(int)fl.kind] + Vector3.up * 3.5f;
            foreach (var b in flying)
                if (b.flock == fl && !b.dead)
                {
                    b.ground = false; b.vel = fl.vel + Random.insideUnitSphere * 1.5f;
                    if (b.legs != null) b.legs.gameObject.SetActive(false);
                }
            Sfx.Play("birds_takeoff", 0.7f);
        }

        void Birds(float dt)
        {
            var cam = Camera.main;
            Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
            Vector3 tp = truck != null ? truck.transform.position : cp;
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
                    if (b.life > 3.5f || b.t.position.y < Animal.Ground(b.t.position) + 0.05f) { if (b.life > 3.5f || b.ground) { Destroy(b.t.gameObject); flying.RemoveAt(i); } else { b.vel = Vector3.zero; b.ground = true; } }
                    continue;
                }
                if (b.ground)
                {
                    // walk, stop, peck
                    if ((b.t.position - tp).sqrMagnitude < 38f * 38f) { Flush(b.flock); continue; }
                    b.peck += dt;
                    float phase = Mathf.Repeat(b.peck, 3f);
                    if (phase < 1.6f) { b.t.position += b.walk * dt; b.t.rotation = Quaternion.LookRotation(b.walk.normalized) * Quaternion.Euler(Mathf.Sin(b.peck * 14f) * 4f, 0f, 0f); }
                    else b.t.rotation = Quaternion.LookRotation(b.walk.normalized) * Quaternion.Euler(Mathf.Abs(Mathf.Sin(b.peck * 9f)) * 38f, 0f, 0f);
                    if (phase > 2.9f) b.walk = Quaternion.Euler(0f, Random.Range(-80f, 80f), 0f) * b.walk;
                    continue;
                }
                if (b.flock.scattered && !b.scattered)
                {
                    b.scattered = true;
                    b.vel = b.vel * 1.35f + Random.insideUnitSphere * 5f + Vector3.up * Random.Range(2f, 5f);
                }
                if (b.flock.flushed && b.t.position.y < Animal.Ground(b.t.position) + 14f) b.vel.y = Mathf.Max(b.vel.y, 2.5f);   // climb after take-off
                else if (b.flock.flushed) b.vel.y = Mathf.MoveTowards(b.vel.y, 0f, dt * 2f);
                b.flap += dt * (b.scattered || b.flock.flushed ? 17f : b.kind == Kind.Qata ? 15f : 11f);
                b.t.position += b.vel * dt + Vector3.up * Mathf.Sin(b.flap * 0.35f) * 0.25f * dt;
                if (b.vel.sqrMagnitude > 0.01f) b.t.rotation = Quaternion.LookRotation(b.vel.normalized);
                float a = Mathf.Sin(b.flap) * (b.kind == Kind.Qata ? 32f : 40f);
                if (b.wingL != null) b.wingL.localRotation = Quaternion.Euler(0f, 0f, a);
                if (b.wingR != null) b.wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
                Vector3 d = b.t.position - cp;
                bool behind = cam != null && Vector3.Dot(d, cam.transform.forward) < -25f && (b.t.position - tp).sqrMagnitude > 900f;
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
            shells--; shots++; fireCool = 0.3f; reloading = false;   // semi-automatic: 5 shots as fast as you can aim
            Sfx.Play("shotgun_fire", 1f);
            kick = 1f;
            var ray = cam.ViewportPointToRay(new Vector3(sight.x, sight.y, 0f));
            int down = 0; bool scare = false;
            foreach (var b in flying)
            {
                if (b.dead || b.t == null) continue;
                Vector3 d = b.t.position - ray.origin;
                float dist = d.magnitude;
                if (dist > 120f) continue;
                if (dist < 60f && b.flock.ground && !b.flock.flushed) Flush(b.flock);                   // the bang lifts the birds on the sand
                if (dist < 60f && !b.flock.scattered) { b.flock.scattered = true; scare = true; }   // and scatters the flock nearby
                if (dist > Range) continue;
                float allowed = spreadDeg + Mathf.Atan2(0.45f, dist) * Mathf.Rad2Deg;
                if (Vector3.Angle(ray.direction, d) > allowed) continue;
                b.dead = true; down++; Bag[(int)b.kind]++; lastKind = b.kind;
                if (net != null && b.id >= 0) net.ClaimHit(b.id);   // online: the host decides who got it first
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
                else Popup(streak >= 3 ? NameAr(lastKind) + "  " + streak + "x" : NameAr(lastKind), streak >= 3 ? UIKit.Gold : UIKit.Cream, false);
                if (Random.value < 0.35f) Line(down >= 2 ? "يا سلااام! ثنتين بطلقة وحدة!" : streak >= 3 ? "ما شاء الله .. ما تخطي!" : "زين يا ولدي!");
            }
            else { streak = 0; if (Random.value < 0.25f) Line("فاتتك! قدّم شوي عن الطير."); }
            if (shells == 0) StartReload();
            return down;
        }

        Kind lastKind;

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
            if (shells >= MagSize) reloading = false;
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
            MoveRivals(step);

            // the view pans when the sight nears an edge
            float edge = sight.x < 0.18f ? sight.x - 0.18f : sight.x > 0.82f ? sight.x - 0.82f : 0f;
            pan = Mathf.Clamp(pan + edge * 160f * dt, -70f, 70f);
            float ty = truck.transform.eulerAngles.y;
            camYaw = dt > 0f ? Mathf.LerpAngle(camYaw, ty + pan, 1f - Mathf.Exp(-4f * dt)) : ty + pan;
            var cam = Camera.main;
            if (cam != null)
            {
                var yaw = Quaternion.Euler(0f, camYaw, 0f);
                if (CabinView)
                {
                    // from the back seat: Bu Nabeel at the wheel, the shooter beside him, the desert through the glass
                    float look = Mathf.DeltaAngle(ty, camYaw) * 0.6f;
                    // between and just behind the front seats at head height, so both men and the road are in view
                    Vector3 eye = truck.transform.TransformPoint(new Vector3(0.05f, 1.8f, -0.45f));
                    cam.transform.SetPositionAndRotation(eye, Quaternion.Euler(-2f - kick * 1.5f, ty + look, 0f));
                    cam.fieldOfView = 80f;
                    if (cam.nearClipPlane > 0.06f) cam.nearClipPlane = 0.05f;
                }
                else
                {
                    Vector3 eye = truck.transform.position + yaw * new Vector3(0.7f, 3.4f, -7.6f);
                    cam.transform.SetPositionAndRotation(eye, yaw * Quaternion.Euler(-5f - kick * 1.5f, 0f, 0f));
                    cam.fieldOfView = 62f;
                }
                // the gunner turns to the sight; the gun points where the sight is
                if (gunner != null && gun != null)
                {
                    var ray = cam.ViewportPointToRay(new Vector3(sight.x, sight.y, 0f));
                    Vector3 aim = ray.GetPoint(60f);
                    Vector3 flat = aim - gunner.go.transform.position; flat.y = 0f;
                    if (flat.sqrMagnitude > 1f)
                    {
                        // he turns in his seat toward the birds, within what a seat allows (mostly to his right, out of the window)
                        float rel = Mathf.Clamp(Mathf.DeltaAngle(ty, Quaternion.LookRotation(flat.normalized).eulerAngles.y), -35f, 110f);
                        var turn = Quaternion.Euler(0f, ty + rel, 0f);
                        gunner.go.transform.rotation = Quaternion.Slerp(gunner.go.transform.rotation, turn, dt > 0f ? 1f - Mathf.Exp(-10f * dt) : 1f);
                    }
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
                    if (enterHold > 1.2f) { enterHold = 0f; if (PreviewHooks.Active) StartHunt(); else ShowChoice(); }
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
                if (live < 24) { if (Random.value < 0.35f) SpawnGroundFlock(); else SpawnFlock(-1, Random.value < 0.2f); }
                spawnT = Random.Range(2.2f, 4.2f);
            }
            Birds(dt);
            Place(dt);
            sayT -= dt;
            UpdateUI();
            if (Online) timeLeft = net.timeLeft;
            if (timeLeft <= 0f && !Online) EndHunt();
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
            var cb = UIKit.Button(safe, "CamView", new Color(0.035f, 0.06f, 0.11f, 0.72f), () => { CabinView = !CabinView; Sfx.Play("ui_click"); }, "hud/panel");
            UIKit.Place((RectTransform)cb.transform, new Vector2(0f, 1f), new Vector2(30f, -158f), new Vector2(240f, 90f));
            var cl = UIKit.Label(cb.transform, "T", "الكاميرا", 34, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(cl.rectTransform);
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
            if (countTxt != null) countTxt.text = UIKit.Ar("الطيور  " + UIKit.Num(Online ? net.MyBirds : birds));
            OnlineTick();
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
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 720f));
            var t = UIKit.Label(p.transform, "T", record ? "رقم جديد!" : "انتهى الصيد", 64, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 90f));
            float acc = shots > 0 ? hitShots * 100f / shots : 0f;
            string[] rows =
            {
                UIKit.Ar("صدت  " + UIKit.Num(birds) + "  طير"),
                UIKit.Ar(NameAr(Kind.Duck) + " " + UIKit.Num(Bag[0]) + "    " + NameAr(Kind.Qata) + " " + UIKit.Num(Bag[1]) + "    " + NameAr(Kind.Dove) + " " + UIKit.Num(Bag[2])),
                UIKit.Ar("ضربات مزدوجة  " + UIKit.Num(doubles) + "     أطول سلسلة  " + UIKit.Num(bestStreak)),
                UIKit.Ar("أفضل صيد لك  " + UIKit.Num(Best) + "     الدقة  " + UIKit.Num(Mathf.RoundToInt(acc)) + "٪"),
                UIKit.Ar("+" + UIKit.Dig(lastPay) + " كاش"),
            };
            var l = UIKit.Label(p.transform, "L", string.Join("\n", rows), 38, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Black, false);
            l.lineSpacing = 1.05f;
            UIKit.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(940f, 400f));   // five rows, clear of the buttons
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

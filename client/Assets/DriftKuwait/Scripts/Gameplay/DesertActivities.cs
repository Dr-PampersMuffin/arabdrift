using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Things to do out in the desert in free roam:
    ///  - تحدي الكونات: a figure-eight of cone gates on flat sand; drift through the gates, don't knock the cones.
    ///  - القافلة: the crew drives out to the camp in convoy; keep up with them all the way.
    ///  - البالونات: balloons tied out on the dunes; the first one you pop starts the clock.
    ///  - التصوير: camels, foxes, houbara, jerboas and a falcon live out here; stop near one and take its photo.
    ///  - أماكن مخفية: an old well, a lone sidr tree, a wreck, a mud ruin, a cairn and an old palm-frond shelter.
    public class DesertActivities : MonoBehaviour
    {
        public DriftCarController car;
        public DriveHUD hud;
        public DriftScorer scorer;
        public static DesertActivities I { get; private set; }
        /// An activity is running and owns the mission line on the HUD.
        public static bool Busy => I != null && I.mode != Mode.None;
        public enum Mode { None, Course, Convoy, Balloons }
        public Mode mode;

        // where things are (dunes are kept off these spots)
        public static readonly Vector3 CoursePad = new Vector3(-150f, 0f, -800f);
        public static readonly Vector3 BalloonField = new Vector3(330f, 0f, -1150f);
        public static readonly Vector3 SandRing = new Vector3(-80f, 0f, -1610f);
        public static readonly (string id, string ar, Vector3 pos)[] Spots =
        {
            ("well", "البير القديم", new Vector3(-380f, 0f, -1050f)),
            ("sidr", "السدرة", new Vector3(420f, 0f, -700f)),
            ("wreck", "السيارة المهجورة", new Vector3(-300f, 0f, -1900f)),
            ("ruin", "قصر الطين", new Vector3(500f, 0f, -1800f)),
            ("cairn", "الرجم", new Vector3(230f, 0f, -560f)),
            ("arish", "العريش", new Vector3(-90f, 0f, -1120f)),
        };
        public static bool Reserved(Vector3 p, float r)
        {
            if ((p - CoursePad).magnitude < r + 80f) return true;
            foreach (var s in Spots) if ((p - s.pos).magnitude < r + 22f) return true;
            if ((p - SandRing).magnitude < r + 50f) return true;   // دوّاسة البر: the crew's sand circle stays flat
            return false;
        }

        Transform root;
        Material beaconMat;

        void Awake() { I = this; }

        void Start()
        {
            root = new GameObject("DK_DesertActivities").transform;
            beaconMat = TyreFX.ParticleMaterial("DK_BeaconMat", Texture2D.whiteTexture, new Color(1f, 0.74f, 0.2f, 0.75f));
            Random.State saved = Random.state; Random.InitState(4242);
            BuildCourse();
            BuildConvoyStart();
            DriftKuwait.Guide.Add("course", "تحدي الكونات", "اطلع على طريق البر .. الحلبة بالبر جنب الطريق، اتبع السهم الذهبي", "خفّف تحت ٣٥ وادخل الدائرة الذهبية ووقّف ثانية",
                () => courseBeacon != null ? courseBeacon.transform.position : (Vector3?)null);
            DriftKuwait.Guide.Add("convoy", "القافلة", "اطلع على طريق البر .. الربع ينطرونك أول الطريق على اليمين", "خفّف تحت ٣٥ وادخل الدائرة الذهبية ووقّف ثانية",
                () => convoyBeacon != null ? convoyBeacon.transform.position : (Vector3?)null);
            BuildBalloons();
            BuildAnimals();
            BuildSpots();
            Random.state = saved;
            BuildUI();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            DriftKuwait.Guide.Remove("course"); DriftKuwait.Guide.Remove("convoy");
            if (root != null) Destroy(root.gameObject);
            if (ui != null) Destroy(ui.gameObject);
            if (arrow != null) Destroy(arrow.gameObject);
            foreach (var c in convoy) if (c.go != null) Destroy(c.go);
        }

        static string Clock(float s) { int n = Mathf.Max(0, Mathf.CeilToInt(s)); return (n / 60) + ":" + (n % 60).ToString("00"); }
        static bool Seen(string key) { try { return PlayerPrefs.GetInt(key, 0) == 1; } catch { return false; } }
        static void Mark(string key) { try { PlayerPrefs.SetInt(key, 1); PlayerPrefs.Save(); } catch { } }

        // =============================================================================================== cone course
        public readonly List<(Vector3 pos, Vector3 dir)> gates = new List<(Vector3, Vector3)>();
        readonly List<(Rigidbody rb, Vector3 home)> cones = new List<(Rigidbody, Vector3)>();
        GameObject courseBeacon;
        public int gateIdx, conesHit; public float courseT, coursePts; long courseDrift0;
        public bool courseDone; public long lastCoursePay;
        const float CourseTime = 100f;

        void BuildCourse()
        {
            // two loops round centres 30 m apart, crossing in the middle: a figure eight
            var c1 = CoursePad + new Vector3(-28f, 0f, 0f); var c2 = CoursePad + new Vector3(28f, 0f, 0f);
            const float R = 19f;
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 0.25f + i * Mathf.PI * 0.5f;            // left loop, anticlockwise
                gates.Add((c1 + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R, new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))));
            }
            for (int i = 0; i < 4; i++)
            {
                float a = Mathf.PI * 0.75f - i * Mathf.PI * 0.5f;            // right loop, clockwise
                gates.Add((c2 + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R, new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a))));
            }
            var cr = new GameObject("ConeCourse").transform; cr.SetParent(root, false);
            foreach (var g in gates)
            {
                Vector3 across = Vector3.Cross(Vector3.up, g.dir);
                foreach (float s in new[] { -4.6f, 4.6f })
                {
                    Vector3 p = g.pos + across * s; p.y = Animal.Ground(p) + 0.02f;
                    cones.Add((Cone.Make(p, cr), p));
                }
            }
            // tyre-track grooves would come from play; a few marker flags at the start
            Vector3 start = gates[0].pos - gates[0].dir * 26f;
            courseBeacon = FreeRoam.MakeBeacon("Beacon_Course", start, beaconMat);
            courseBeacon.transform.SetParent(root, true);
        }

        public void StartCourse()
        {
            if (mode != Mode.None) return;
            mode = Mode.Course; gateIdx = 0; conesHit = 0; courseT = CourseTime; coursePts = 0f; courseDone = false;
            courseDrift0 = scorer != null ? scorer.Total : 0;
            foreach (var (rb, home) in cones) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.transform.SetPositionAndRotation(home, Quaternion.identity); rb.Sleep(); }
            hud.Pop("تحدي الكونات", UIKit.Gold);
            hud.Callout("قحّص من بين الكونات .. لا تطيّحها", UIKit.Cream);
            Sfx.Play("ui_whoosh", 0.8f);
        }

        void CourseUpdate(float dt)
        {
            courseT -= dt;
            // knocked cones cost points
            int hit = 0;
            foreach (var (rb, home) in cones) if ((rb.position - home).sqrMagnitude > 0.35f * 0.35f) hit++;
            if (hit > conesHit) { hud.Callout("-١٥٠ كون!", new Color(1f, 0.45f, 0.35f)); coursePts -= 150f * (hit - conesHit); conesHit = hit; }
            int idx = gateIdx % gates.Count;
            var g = gates[idx];
            Vector3 d = car.transform.position - g.pos; d.y = 0f;
            if (d.magnitude < 4.6f)
            {
                bool drifting = scorer != null && scorer.Drifting;
                float pts = drifting ? 500f : 250f;
                coursePts += pts;
                gateIdx++;
                hud.Callout((drifting ? "بوابة بتقحيص! +" : "بوابة +") + UIKit.Num((long)pts), drifting ? UIKit.Gold : UIKit.Cream);
                Sfx.Play("ui_click", 0.8f);
            }
            hud.MissionTitle = "تحدي الكونات";
            hud.MissionSub = "البوابة " + UIKit.Num(Mathf.Min(gateIdx + 1, gates.Count + 1)) + " من " + UIKit.Num(gates.Count + 1);
            hud.MissionTime = Clock(courseT) + "     " + UIKit.Dig((long)Mathf.Max(0f, coursePts));
            Guide(gateIdx <= gates.Count ? gates[gateIdx % gates.Count].pos : gates[0].pos);
            if (gateIdx > gates.Count) EndCourse(true);           // round the eight and back through the first gate
            else if (courseT <= 0f) EndCourse(false);
        }

        void EndCourse(bool finished)
        {
            long drift = scorer != null ? scorer.Total - courseDrift0 : 0;
            float total = coursePts + drift * 0.5f + (finished ? Mathf.Max(0f, courseT - 30f) * 40f : 0f);
            total = Mathf.Max(0f, total);
            long pay = (long)(total / 3f);
            lastCoursePay = pay; courseDone = finished;
            Wallet.Add(pay, finished ? 15 : 3);
            try { if ((long)total > long.Parse(PlayerPrefs.GetString("dk_course_best", "0"))) { PlayerPrefs.SetString("dk_course_best", ((long)total).ToString()); PlayerPrefs.Save(); } } catch { }
            hud.Pop(finished ? "خلّصت الكونات!" : "خلص الوقت", finished ? UIKit.Gold : UIKit.Cream);
            hud.Callout("+" + UIKit.Dig(pay) + " كاش", UIKit.Gold);
            Sfx.Play("ui_reward", 0.9f);
            Stop();
        }

        // =============================================================================================== convoy
        class ConvoyCar { public GameObject go; public DisplayWheels wheels; public float s; }
        readonly List<ConvoyCar> convoy = new List<ConvoyCar>();
        GameObject convoyBeacon;
        public float convoyKmh = 78f, convoyAway, convoyS;
        public bool convoyDone, convoyFailed;
        /// Tests: the last car of the convoy.
        public Transform ConvoyTail => convoy.Count > 0 && convoy[convoy.Count - 1].go != null ? convoy[convoy.Count - 1].go.transform : null;
        public Vector3 CourseBeaconPos => courseBeacon != null ? courseBeacon.transform.position : Vector3.zero;
        public Vector3 ConvoyBeaconPos => convoyBeacon != null ? convoyBeacon.transform.position : Vector3.zero;
        public bool BalloonUp(int i) => !balloons[i].popped;
        float[] cum;

        void BuildConvoyStart()
        {
            var r = DesertBuilder.Route;
            if (r.Count < 30) return;
            cum = new float[r.Count];
            for (int i = 1; i < r.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(r[i - 1], r[i]);
            Vector3 f = (r[4] - r[2]).normalized, right = Vector3.Cross(Vector3.up, f);
            convoyBeacon = FreeRoam.MakeBeacon("Beacon_Convoy", r[3] + right * 9.5f, beaconMat);
            convoyBeacon.transform.SetParent(root, true);
        }

        /// Point and heading at a distance along the desert highway (right-hand lane).
        void OnRoute(float s, out Vector3 pos, out Vector3 fwd)
        {
            var r = DesertBuilder.Route;
            int i = 1;
            while (i < r.Count - 1 && cum[i] < s) i++;
            float k = Mathf.InverseLerp(cum[i - 1], cum[i], s);
            fwd = (r[i] - r[i - 1]); fwd.y = 0f; fwd.Normalize();
            pos = Vector3.Lerp(r[i - 1], r[i], k) + Vector3.Cross(Vector3.up, fwd) * 3f;
        }

        public void StartConvoy()
        {
            if (mode != Mode.None || cum == null) return;
            mode = Mode.Convoy; convoyAway = 0f; convoyDone = convoyFailed = false;
            foreach (var c in convoy) if (c.go != null) Destroy(c.go);
            convoy.Clear();
            string[] ids = { "tr_pickup", "tr_suv", "tr_sedan_big" };
            for (int i = 0; i < 3; i++)
            {
                var go = CarFactory.BuildDisplay(ids[i], null);
                if (go == null) continue;
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 0.75f, 0f); bc.size = new Vector3(1.8f, 1.4f, 4.6f);
                var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;   // placed every frame
                convoy.Add(new ConvoyCar { go = go, wheels = go.GetComponent<DisplayWheels>(), s = 90f - i * 16f });
            }
            convoyS = 0f;
            PlaceConvoy(0f);
            hud.Pop("القافلة", UIKit.Gold);
            hud.Say(null, "por_abu_rashid", "بو نبيل:", "يلّا نطلع المخيم .. خلّك ورانا ولا تضيع.");
        }

        void PlaceConvoy(float dt)
        {
            float total = cum[cum.Length - 1];
            foreach (var c in convoy)
            {
                if (c.go == null) continue;
                float step = convoyKmh / 3.6f * dt;
                c.s = Mathf.Min(c.s + step, total - 2f - convoy.IndexOf(c) * 16f);
                OnRoute(c.s, out var p, out var f);
                p.y = 0.03f;
                c.go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f));
                if (c.wheels != null) c.wheels.Roll(step);
            }
        }

        void ConvoyUpdate(float dt)
        {
            PlaceConvoy(dt);
            float near = float.MaxValue;
            foreach (var c in convoy) if (c.go != null) near = Mathf.Min(near, Vector3.Distance(c.go.transform.position, car.transform.position));
            if (near > 55f) { convoyAway += dt; if (convoyAway > 1f && Mathf.Repeat(convoyAway, 2f) < dt) hud.Callout("الحق القافلة! " + UIKit.Num(Mathf.CeilToInt(8f - convoyAway)), new Color(1f, 0.5f, 0.35f)); }
            else convoyAway = Mathf.Max(0f, convoyAway - dt * 2f);
            float total = cum[cum.Length - 1];
            float lead = convoy.Count > 0 ? convoy[0].s : total;
            convoyS = lead / total;
            hud.MissionTitle = "القافلة";
            hud.MissionSub = "خلك قريب من الربع لين المخيم";
            hud.MissionTime = UIKit.Num(Mathf.RoundToInt(convoyS * 100f)) + "٪     " + (near < 1e6f ? UIKit.Num((long)near) + UIKit.Ar(" م") : "");
            if (convoy.Count > 0) Guide(convoy[convoy.Count - 1].go.transform.position);
            if (convoyAway > 8f) { convoyFailed = true; hud.Pop("ضيّعت القافلة", new Color(1f, 0.45f, 0.35f)); EndConvoy(); }
            else if (lead >= total - 3f) { convoyDone = true; Wallet.Add(4000, 40); hud.Pop("وصلت مع الربع!", UIKit.Gold); hud.Callout("+" + UIKit.Dig(4000) + " كاش", UIKit.Gold); Sfx.Play("ui_reward", 0.9f); EndConvoy(); }
        }

        void EndConvoy()
        {
            Stop();
            StartCoroutine(ParkConvoy());
        }

        IEnumerator ParkConvoy()
        {
            yield return new WaitForSeconds(convoyDone ? 25f : 4f);
            foreach (var c in convoy) if (c.go != null) Destroy(c.go);
            convoy.Clear();
        }

        // =============================================================================================== balloons
        class Balloon { public GameObject go; public Vector3 home; public bool popped; public float bob; }
        readonly List<Balloon> balloons = new List<Balloon>();
        public int popped; public float balloonT; public long lastBalloonPay;
        const float BalloonTime = 80f;

        void BuildBalloons()
        {
            Color[] cols = { new Color(0.85f, 0.1f, 0.12f), new Color(1f, 0.8f, 0.15f), new Color(0.95f, 0.95f, 0.95f), new Color(0.15f, 0.6f, 0.25f), new Color(0.15f, 0.4f, 0.85f) };
            var br = new GameObject("Balloons").transform; br.SetParent(root, false);
            for (int i = 0; i < 14; i++)
            {
                Vector2 r = Random.insideUnitCircle * 120f;
                Vector3 p = BalloonField + new Vector3(r.x, 0f, r.y);
                float gy = Animal.Ground(p);
                var go = new GameObject("Balloon"); go.transform.SetParent(br, false);
                go.transform.position = new Vector3(p.x, gy + 1.7f, p.z);
                var m = Mat.Paint("M_Balloon" + (i % cols.Length), cols[i % cols.Length], 0.85f);
                new Blob().E(Vector3.zero, new Vector3(0.48f, 0.58f, 0.48f)).E(new Vector3(0f, -0.6f, 0f), new Vector3(0.06f, 0.06f, 0.06f)).Make("Skin", go.transform, m);
                var line = new GameObject("String").AddComponent<LineRenderer>();
                line.transform.SetParent(go.transform, false);
                line.useWorldSpace = false; line.positionCount = 2; line.widthMultiplier = 0.015f;
                line.SetPosition(0, new Vector3(0f, -0.62f, 0f)); line.SetPosition(1, new Vector3(0f, -1.7f, 0f));
                line.material = Mat.Paint("M_String", new Color(0.9f, 0.9f, 0.85f), 0.1f);
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                balloons.Add(new Balloon { go = go, home = go.transform.position, bob = Random.value * 6f });
            }
        }

        public int BalloonCount => balloons.Count;
        public Vector3 BalloonPos(int i) => balloons[i].home;

        void BalloonsTick(float dt)
        {
            if (car == null) return;
            Vector3 cp = car.transform.position;
            foreach (var b in balloons)
            {
                if (b.popped) continue;
                b.go.transform.position = b.home + new Vector3(Mathf.Sin(Time.time * 0.9f + b.bob) * 0.12f, Mathf.Sin(Time.time * 1.3f + b.bob) * 0.15f, 0f);
                Vector3 d = b.home - cp; float dy = Mathf.Abs(d.y); d.y = 0f;
                if (d.magnitude < 2.8f && dy < 3.5f && (mode == Mode.None || mode == Mode.Balloons)) Pop(b);
            }
        }

        void Pop(Balloon b)
        {
            b.popped = true; b.go.SetActive(false);
            Burst(b.home);
            Sfx.Play("balloon_pop", 1f);
            if (mode == Mode.None) { mode = Mode.Balloons; popped = 0; balloonT = BalloonTime; hud.Pop("تحدي البالونات!", UIKit.Gold); }
            if (mode != Mode.Balloons) return;
            popped++;
            hud.Callout("+" + UIKit.Num(150) + "  " + UIKit.Num(popped) + "/" + UIKit.Num(balloons.Count), UIKit.Gold);
        }

        void BalloonUpdate(float dt)
        {
            balloonT -= dt;
            hud.MissionTitle = "البالونات";
            hud.MissionSub = "فقّع أكبر عدد قبل لا يخلص الوقت";
            hud.MissionTime = Clock(balloonT) + "     " + UIKit.Num(popped) + "/" + UIKit.Num(balloons.Count);
            Balloon nearest = null; float best = float.MaxValue;
            foreach (var b in balloons) if (!b.popped) { float d = (b.home - car.transform.position).sqrMagnitude; if (d < best) { best = d; nearest = b; } }
            if (nearest != null) Guide(nearest.home);
            if (popped >= balloons.Count || balloonT <= 0f)
            {
                bool all = popped >= balloons.Count;
                long pay = popped * 150 + (all ? 2000 : 0);
                lastBalloonPay = pay;
                Wallet.Add(pay, all ? 20 : 5);
                hud.Pop(all ? "فقّعتهم كلهم!" : "خلص الوقت", all ? UIKit.Gold : UIKit.Cream);
                hud.Callout("+" + UIKit.Dig(pay) + " كاش", UIKit.Gold);
                Sfx.Play("ui_reward", 0.9f);
                Stop();
                StartCoroutine(RefillBalloons());
            }
        }

        IEnumerator RefillBalloons()
        {
            yield return new WaitForSeconds(PreviewHooks.Active ? 1f : 30f);
            foreach (var b in balloons) { b.popped = false; b.go.SetActive(true); }
        }

        static void Burst(Vector3 at)
        {
            var go = new GameObject("Pop"); go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // a new system starts playing: stop it before setting it up
            var main = ps.main; main.duration = 0.3f; main.loop = false; main.startLifetime = 0.6f; main.startSpeed = 4f; main.startSize = 0.12f;
            main.startColor = new Color(1f, 1f, 1f, 0.9f); main.gravityModifier = 0.6f; main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)24) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = TyreFX.ParticleMaterial("DK_PopMat", Texture2D.whiteTexture, new Color(1f, 0.95f, 0.9f, 0.9f));
            ps.Play();
        }

        // =============================================================================================== wildlife
        public readonly List<Animal> animals = new List<Animal>();
        public static readonly string[] Species = { "camel", "fox", "houbara", "jerboa", "falcon" };

        void BuildAnimals()
        {
            var ar = new GameObject("Wildlife").transform; ar.SetParent(root, false);
            Vector3 herd = new Vector3(-220f, 0f, -1350f);
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Random.insideUnitCircle * 14f;
                var c = Animal.Camel(herd + new Vector3(r.x, 0f, r.y), ar, i == 5 ? 0.6f : Random.Range(0.92f, 1.06f), i % 3 == 1);
                c.home = herd; animals.Add(c);
            }
            animals.Add(Animal.Fox(new Vector3(250f, 0f, -1500f), ar));
            animals.Add(Animal.Fox(new Vector3(262f, 0f, -1488f), ar));
            for (int i = 0; i < 3; i++) animals.Add(Animal.Houbara(new Vector3(-120f + i * 5f, 0f, -1600f + i * 3f), ar));
            for (int i = 0; i < 3; i++) animals.Add(Animal.Jerboa(DesertBuilder.Camp + new Vector3(22f + i * 3f, 0f, 14f - i * 2f), ar));
            animals.Add(Animal.Falcon(new Vector3(150f, 45f, -1250f), ar));
        }

        public static bool HasPhoto(string sp) => Seen("dk_photo_" + sp);
        public static int PhotoCount { get { int n = 0; foreach (var s in Species) if (HasPhoto(s)) n++; return n; } }

        /// The animal a photo would show now: in view, close enough, and the car (nearly) stopped.
        public Animal InShot()
        {
            var cam = Camera.main;
            if (cam == null || car == null || car.SpeedKmh > 25f) return null;
            Animal best = null; float bestD = float.MaxValue;
            foreach (var a in animals)
            {
                if (a == null) continue;
                Vector3 c = a.transform.position + Vector3.up * a.Height * 0.5f;
                float d = Vector3.Distance(cam.transform.position, c);
                if (d > (a.flies ? 130f : a.Height < 0.3f ? 22f : 60f)) continue;
                Vector3 vp = cam.WorldToViewportPoint(c);
                if (vp.z <= 0f || vp.x < 0.12f || vp.x > 0.88f || vp.y < 0.1f || vp.y > 0.9f) continue;
                if (d < bestD) { bestD = d; best = a; }
            }
            return best;
        }

        public string lastPhoto;
        public bool Snap()
        {
            var a = InShot();
            if (a == null) return false;
            StartCoroutine(Flash());
            Sfx.Play("camera_shutter", 1f);
            bool first = !HasPhoto(a.species);
            lastPhoto = a.species;
            if (first)
            {
                Mark("dk_photo_" + a.species);
                Wallet.Add(1500, 20);
                hud.Pop("صورة جديدة: " + a.nameAr, UIKit.Gold);
                hud.Callout("+" + UIKit.Dig(1500) + " كاش     " + UIKit.Num(PhotoCount) + "/" + UIKit.Num(Species.Length), UIKit.Gold);
            }
            else { Wallet.Add(100, 0); hud.Callout(a.nameAr + "  +" + UIKit.Num(100), UIKit.Cream); }
            return true;
        }

        // =============================================================================================== hidden spots
        public static bool Found(string id) => Seen("dk_spot_" + id);
        public static int FoundCount { get { int n = 0; foreach (var s in Spots) if (Found(s.id)) n++; return n; } }

        void BuildSpots()
        {
            var sr = new GameObject("HiddenSpots").transform; sr.SetParent(root, false);
            var stone = Mat.Paint("M_SpotStone", new Color(0.55f, 0.5f, 0.44f), 0.1f);
            var wood = Mat.Paint("M_SpotWood", new Color(0.36f, 0.26f, 0.17f), 0.15f);
            var mud = Mat.Textured("M_SpotMud", TextureKit.Plaster, new Color(0.95f, 0.82f, 0.64f), 0.05f, new Vector2(0.25f, 0.25f));   // sun-baked mud plaster
            var leaf = Mat.Paint("M_SidrLeaf", new Color(0.27f, 0.33f, 0.16f), 0.1f);
            var frond = Mat.Paint("M_Frond", new Color(0.6f, 0.5f, 0.3f), 0.05f);
            foreach (var (id, ar, p0) in Spots)
            {
                Vector3 p = p0; p.y = Animal.Ground(p);
                var t = new GameObject("Spot_" + id).transform; t.SetParent(sr, false); t.position = p;
                switch (id)
                {
                    case "well":
                    {
                        var mk = new MeshKit();
                        mk.Lathe(Vector3.zero, new[] { new Vector2(1.5f, 0f), new Vector2(1.5f, 0.85f), new Vector2(1.15f, 0.9f), new Vector2(1.15f, -0.5f), new Vector2(0f, -0.5f) }, 18);
                        mk.ToObject("WellRing", t, stone);
                        var wm = new MeshKit();
                        wm.Box(new Vector3(-1.4f, 1.3f, 0f), new Vector3(0.18f, 2.6f, 0.18f)); wm.Box(new Vector3(1.4f, 1.3f, 0f), new Vector3(0.18f, 2.6f, 0.18f));
                        wm.Box(new Vector3(0f, 2.55f, 0f), new Vector3(3.1f, 0.14f, 0.14f)); wm.Box(new Vector3(0.2f, 1.4f, 0f), new Vector3(0.3f, 0.32f, 0.3f));
                        wm.ToObject("WellFrame", t, wood);
                        Solid(t, new Vector3(0f, 0.5f, 0f), new Vector3(3f, 1f, 3f));
                        break;
                    }
                    case "sidr":
                    {
                        var tr = new MeshKit();
                        tr.Cylinder(new Vector3(0f, 1.2f, 0f), Vector3.up, 0.32f, 2.4f, 10);
                        tr.Cylinder(new Vector3(0.6f, 2.6f, 0.2f), new Vector3(0.5f, 1f, 0.2f).normalized, 0.16f, 1.6f, 8);
                        tr.Cylinder(new Vector3(-0.6f, 2.7f, -0.1f), new Vector3(-0.6f, 1f, -0.1f).normalized, 0.15f, 1.6f, 8);
                        tr.ToObject("Trunk", t, wood);
                        var crown = new Blob();
                        for (int i = 0; i < 9; i++)
                        {
                            Vector2 r = Random.insideUnitCircle * 2.6f;
                            crown.E(new Vector3(r.x, Random.Range(3.2f, 4.6f), r.y), new Vector3(Random.Range(1.5f, 2.2f), Random.Range(0.9f, 1.3f), Random.Range(1.5f, 2.2f)));
                        }
                        crown.Make("Crown", t, leaf);
                        Solid(t, new Vector3(0f, 1.2f, 0f), new Vector3(0.7f, 2.4f, 0.7f));
                        break;
                    }
                    case "wreck":
                    {
                        var w = CarFactory.BuildDisplay("tr_sedan_big", t);
                        if (w != null)
                        {
                            w.transform.localPosition = new Vector3(0f, -0.28f, 0f);
                            w.transform.localRotation = Quaternion.Euler(4f, 37f, -7f);
                            var rust = Mat.Paint("M_Rust", new Color(0.4f, 0.22f, 0.12f), 0.05f);
                            foreach (var r in w.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = rust; r.sharedMaterials = ms; }
                        }
                        Solid(t, new Vector3(0f, 0.6f, 0f), new Vector3(2.2f, 1.2f, 4.8f), Quaternion.Euler(0f, 37f, 0f));
                        break;
                    }
                    case "ruin":
                    {
                        var mk = new MeshKit();
                        mk.Box(new Vector3(0f, 1.6f, -6f), new Vector3(12f, 3.2f, 0.7f));
                        mk.Box(new Vector3(-6f, 1.1f, -1f), new Vector3(0.7f, 2.2f, 10f));
                        mk.Box(new Vector3(6f, 0.7f, -3f), new Vector3(0.7f, 1.4f, 6f));
                        mk.Box(new Vector3(-3f, 0.5f, 4f), new Vector3(6f, 1f, 0.7f));
                        mk.Box(new Vector3(-6f, 2.4f, -6f), new Vector3(2.4f, 4.8f, 2.4f));   // the tower stub in the corner
                        mk.ToObject("Ruin", t, mud);
                        Solid(t, new Vector3(0f, 1.6f, -6f), new Vector3(12f, 3.2f, 0.7f)); Solid(t, new Vector3(-6f, 1.1f, -1f), new Vector3(0.7f, 2.2f, 10f));
                        Solid(t, new Vector3(6f, 0.7f, -3f), new Vector3(0.7f, 1.4f, 6f)); Solid(t, new Vector3(-3f, 0.5f, 4f), new Vector3(6f, 1f, 0.7f));
                        Solid(t, new Vector3(-6f, 2.4f, -6f), new Vector3(2.4f, 4.8f, 2.4f));
                        break;
                    }
                    case "cairn":
                    {
                        var b = new Blob();
                        float y = 0f;
                        for (int i = 0; i < 6; i++) { float r = 0.9f - i * 0.13f; b.E(new Vector3(Random.Range(-0.1f, 0.1f), y + r * 0.45f, Random.Range(-0.1f, 0.1f)), new Vector3(r, r * 0.5f, r * 0.85f), Quaternion.Euler(0f, i * 40f, Random.Range(-6f, 6f)), 10, 6); y += r * 0.8f; }
                        b.Make("Cairn", t, stone);
                        Solid(t, new Vector3(0f, 1.2f, 0f), new Vector3(1.6f, 2.4f, 1.6f));
                        break;
                    }
                    case "arish":
                    {
                        var mk = new MeshKit();
                        foreach (var c in new[] { new Vector3(-2.5f, 0f, -2f), new Vector3(2.5f, 0f, -2f), new Vector3(-2.5f, 0f, 2f), new Vector3(2.5f, 0f, 2f) })
                            mk.Box(c + Vector3.up * 1.2f, new Vector3(0.16f, 2.4f, 0.16f));
                        mk.ToObject("Posts", t, wood);
                        var roof = new MeshKit();
                        roof.Box(new Vector3(0f, 2.45f, 0f), new Vector3(5.8f, 0.14f, 4.8f));
                        roof.Box(new Vector3(0f, 1.2f, -2.05f), new Vector3(5.4f, 2.3f, 0.08f), Quaternion.identity, true);   // the back screen of fronds
                        roof.ToObject("Fronds", t, frond);
                        new Blob().E(new Vector3(1.5f, 0.35f, 1f), new Vector3(0.28f, 0.35f, 0.28f)).E(new Vector3(1.5f, 0.75f, 1f), new Vector3(0.1f, 0.1f, 0.1f)).Make("Jar", t, Mat.Paint("M_Jar", new Color(0.62f, 0.38f, 0.24f), 0.2f));
                        foreach (var c in new[] { new Vector3(-2.5f, 0f, -2f), new Vector3(2.5f, 0f, -2f), new Vector3(-2.5f, 0f, 2f), new Vector3(2.5f, 0f, 2f) }) Solid(t, c + Vector3.up * 1.2f, new Vector3(0.3f, 2.4f, 0.3f));
                        Solid(t, new Vector3(0f, 1.2f, -2.05f), new Vector3(5.4f, 2.3f, 0.3f));
                        break;
                    }
                }
            }
        }

        static void Solid(Transform parent, Vector3 local, Vector3 size, Quaternion? rot = null)
        {
            var go = new GameObject("Solid"); go.transform.SetParent(parent, false);
            go.transform.localPosition = local; go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
        }

        void SpotsTick()
        {
            Vector3 cp = car.transform.position;
            foreach (var s in Spots)
            {
                if (Found(s.id)) continue;
                Vector3 d = s.pos - cp; d.y = 0f;
                if (d.magnitude < 16f)
                {
                    Mark("dk_spot_" + s.id);
                    Wallet.Add(1500, 20);
                    hud.Pop("اكتشفت: " + s.ar, UIKit.Gold);
                    hud.Callout("+" + UIKit.Dig(1500) + " كاش     " + UIKit.Num(FoundCount) + "/" + UIKit.Num(Spots.Length) + " أماكن", UIKit.Gold);
                    Sfx.Play("ui_reward", 0.9f);
                }
            }
        }

        // =============================================================================================== loop and UI
        Canvas ui; GameObject photoBtn; Image flash;
        Transform arrow;
        float enterHold; GameObject enterAt;

        void BuildUI()
        {
            ui = UIKit.MakeCanvas("DK_Desert", 20);
            var safe = UIKit.SafeArea(ui.transform);
            var b = UIKit.Button(safe, "Photo", UIKit.Ink, () => Snap(), "hud/panel_sharp");
            photoBtn = b.gameObject;
            UIKit.Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(-190f, 170f), new Vector2(220f, 96f));   // just left of the side buttons
            var l = UIKit.Label(b.transform, "T", "صوّر", 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(l.rectTransform);
            photoBtn.SetActive(false);
            flash = UIKit.Img(ui.transform, "Flash", null, new Color(1f, 1f, 1f, 0f));
            UIKit.Stretch(flash.rectTransform); flash.raycastTarget = false;
        }

        IEnumerator Flash()
        {
            for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime) { if (flash != null) flash.color = new Color(1f, 1f, 1f, 0.85f * (1f - t / 0.35f)); yield return null; }
            if (flash != null) flash.color = new Color(1f, 1f, 1f, 0f);
        }

        void Guide(Vector3 target)
        {
            if (arrow == null) arrow = FreeRoam.MakeGuideArrow(new Color(1f, 0.78f, 0.18f, 0.8f), "DK_GuideMat");
            Vector3 to = target - car.transform.position; to.y = 0f;
            arrow.gameObject.SetActive(to.magnitude > 8f);
            arrow.position = car.transform.position + Vector3.up * (2.6f + Mathf.Sin(Time.time * 3f) * 0.12f);
            if (to.sqrMagnitude > 0.01f) arrow.rotation = Quaternion.Slerp(arrow.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        public void Stop()
        {
            mode = Mode.None;
            if (arrow != null) arrow.gameObject.SetActive(false);
            if (hud != null) { hud.MissionTitle = ""; hud.MissionSub = ""; hud.MissionTime = ""; }
        }

        void Update()
        {
            if (car == null || hud == null) return;
            if (Hunt.Running) { if (photoBtn != null) photoBtn.SetActive(false); return; }   // the hunt has the screen
            float dt = Time.deltaTime;
            bool inDesert = car.transform.position.z < -380f;   // the desert highway starts at z = -400
            if (photoBtn != null) photoBtn.SetActive(inDesert && !hud.InPursuit && InShot() != null);
            if (!inDesert && mode == Mode.None) return;
            BalloonsTick(dt);
            SpotsTick();
            switch (mode)
            {
                case Mode.Course: CourseUpdate(dt); return;
                case Mode.Convoy: ConvoyUpdate(dt); return;
                case Mode.Balloons: BalloonUpdate(dt); return;
            }
            if (hud.InPursuit) return;
            // roll slowly into a beacon to start its activity
            GameObject at = null;
            Vector3 cp = car.transform.position; cp.y = 0f;
            foreach (var bgo in new[] { courseBeacon, convoyBeacon })
            {
                if (bgo == null) continue;
                Vector3 bp = bgo.transform.position; bp.y = 0f;
                if ((bp - cp).sqrMagnitude < 25f) at = bgo;
            }
            if (at != null && car.SpeedKmh < 35f)
            {
                if (enterAt != at) { enterAt = at; enterHold = 0f; hud.Callout(at == courseBeacon ? "تحدي الكونات" : "القافلة", UIKit.Gold); }
                enterHold += dt;
                if (enterHold > 1.2f) { enterHold = -999f; if (at == courseBeacon) StartCourse(); else StartConvoy(); }
            }
            else { enterAt = null; enterHold = 0f; }
        }
    }
}

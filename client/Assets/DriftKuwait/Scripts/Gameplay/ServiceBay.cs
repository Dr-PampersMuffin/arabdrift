using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The lift bay at كراج بو نبيل. Roll in slowly and the car is taken onto the lift: the mechanics look it over and
    /// you get the bill (body work by how bent it is, tyres by how worn each one is). Pay for everything, only the
    /// tyres, or drive off. The work plays out on the lift (it goes up, each wheel comes off and a fresh one goes on,
    /// panels get beaten straight) and can be skipped with a tap; then the car rolls out onto the street facing the road.
    public class ServiceBay : MonoBehaviour
    {
        public Vector3 lift, exit;
        public Vector3[] mechanicSpots;
        Spectator[] mechanics;
        bool busy; float cooldown;
        static ServiceBay instance;
        public static ServiceBay Instance => instance;
        public static bool Servicing { get; private set; }

        void Start()
        {
            instance = this;
            mechanics = new Spectator[mechanicSpots.Length];
            for (int i = 0; i < mechanicSpots.Length; i++)
            {
                var look = new PersonKit.Look { casual = true, head = PersonKit.Headwear.Bare, beard = i == 0,
                    cloth = new Color(0.16f, 0.22f, 0.36f), cloth2 = new Color(0.16f, 0.22f, 0.36f), key = "mech" + i };   // navy overalls
                var p = PersonKit.Build(look, transform.parent, mechanicSpots[i], i == 0 ? 160f : -20f, 1.74f, GfxTier.CrowdShadows);
                mechanics[i] = new Spectator(p, mechanicSpots[i], i == 0 ? 160f : -20f);
            }
        }

        void Update()
        {
            cooldown -= Time.deltaTime;
            var flow = GameFlow.I; var car = flow != null && flow.car != null ? flow.car.GetComponent<DriftCarController>() : null;
            Vector3 cp = car != null ? car.transform.position : transform.position + Vector3.forward * 50f;
            Vector3 cv = car != null ? car.Body.linearVelocity : Vector3.zero;
            foreach (var m in mechanics) m?.Tick(Time.deltaTime, Time.time, cp, cv, car != null ? car.SpeedKmh : 0f, 0f, 0f);
        }

        void OnTriggerStay(Collider other)
        {
            if (busy || cooldown > 0f) return;
            var flow = GameFlow.I;
            if (flow == null || flow.car == null || other.attachedRigidbody == null || other.attachedRigidbody.gameObject != flow.car) return;
            var car = flow.car.GetComponent<DriftCarController>();
            if (car.SpeedKmh > 14f) { if (cooldown < -2f) { flow.Toast("خفّف السرعة وادخل الكراج"); cooldown = 0f; } return; }
            StartCoroutine(Service(flow, car));
        }

        public static int BodyPrice(VehicleDamage d) => d == null ? 0 : Mathf.RoundToInt((1f - d.Body) * 5000f / 50f) * 50;
        public static int TyrePrice(TyreWear t)
        {
            if (t == null) return 0;
            int sum = 0;
            for (int i = 0; i < 4; i++) { int st = t.Stage(i); sum += st == 0 ? 0 : st == 1 ? 250 : st == 2 ? 400 : 600; }
            return sum;
        }

        IEnumerator Service(GameFlow flow, DriftCarController car)
        {
            busy = true; Servicing = true;
            var rb = car.Body; var dmg = car.GetComponent<VehicleDamage>(); var tw = car.GetComponent<TyreWear>();
            rb.isKinematic = true;
            car.transform.SetPositionAndRotation(lift + Vector3.up * 0.55f, Quaternion.LookRotation(Vector3.forward));
            Physics.SyncTransforms();
            // a fixed shot from the corner of the bay
            var cam = flow.driftCam; cam.enabled = false;
            var hud = Object.FindAnyObjectByType<DriveHUD>();
            var hudCanvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
            if (hudCanvas != null) hudCanvas.enabled = false;                       // no wheel and pedals over the workshop
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchBrake = 0f; CarInput.TouchHandbrake = false;
            var camT = cam.transform;
            camT.position = lift + new Vector3(3.4f, 2.1f, -3.6f);
            camT.LookAt(lift + Vector3.up * 0.8f);
            foreach (var m in mechanics) m.home = lift + (m.home - lift).normalized * 2.3f;   // they come over to the car

            int body = BodyPrice(dmg), tyres = TyrePrice(tw);
            int choice = -1;
            var panel = ServicePanel.Show(dmg, tw, body, tyres, c => choice = c);
            while (choice < 0) yield return null;
            Object.Destroy(panel);

            int price = choice == 0 ? body + tyres : choice == 1 ? tyres : 0;
            if (choice < 2 && price > 0)
            {
                if (Wallet.Cash < price) { flow.Toast("ما عندك فلوس كافية"); Offers.ShortOfCash(flow, price); choice = 2; }
                else Wallet.Add(-price, 0);
            }
            if (choice < 2 && price > 0)
            {
                bool skip = false;
                var skipC = UIKit.MakeCanvas("DK_ServiceSkip", 95);
                var sbtn = UIKit.Button(skipC.transform, "Skip", UIKit.Ink, () => skip = true, "hud/panel_sharp");
                UIKit.Place((RectTransform)sbtn.transform, new Vector2(1f, 0f), new Vector2(-60f, 60f), new Vector2(300f, 100f));
                var st = UIKit.Label(sbtn.transform, "T", "تخطي", 42, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(st.rectTransform);
                // up on the lift
                Vector3 low = car.transform.position, high = low + Vector3.up * 1.1f;
                for (float t = 0f; t < 1f && !skip; t += Time.deltaTime / 1.2f) { car.transform.position = Vector3.Lerp(low, high, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
                car.transform.position = high;
                // wheels off and on, one at a time (tyre job), and the hammer on the panels (body job)
                if (choice <= 1 && tyres > 0)
                    for (int i = 0; i < car.wheels.Length && !skip; i++)
                    {
                        var vis = car.wheels[i].visual;
                        if (vis != null) vis.gameObject.SetActive(false);
                        Sfx.Play("ui_click", 0.8f);
                        for (float t = 0f; t < 0.45f && !skip; t += Time.deltaTime) yield return null;
                        if (vis != null) vis.gameObject.SetActive(true);
                        Sfx.Play("ui_click", 0.8f);
                        for (float t = 0f; t < 0.2f && !skip; t += Time.deltaTime) yield return null;
                    }
                if (choice == 0 && body > 0)
                    for (int k = 0; k < 4 && !skip; k++) { Sfx.Play("kerb_hit", 0.5f); for (float t = 0f; t < 0.35f && !skip; t += Time.deltaTime) yield return null; }
                // down again
                for (float t = 0f; t < 1f && !skip; t += Time.deltaTime / 1f) { car.transform.position = Vector3.Lerp(high, low, Mathf.SmoothStep(0f, 1f, t)); yield return null; }
                foreach (var w in car.wheels) if (w.visual != null) w.visual.gameObject.SetActive(true);
                Object.Destroy(skipC.gameObject);
                if (tw != null) tw.Refit();
                if (choice == 0 && dmg != null) dmg.Repair();
                Sfx.Play("ui_reward", 0.8f);
                flow.Toast(choice == 0 ? "السيارة جديدة .. يالله عالشارع" : "كفرات جديدة .. يالله عالشارع");
            }

            // out onto the street, facing the road
            foreach (var m in mechanics) m.home = m.home + (m.home - lift).normalized * 0.3f;
            car.transform.SetPositionAndRotation(exit + Vector3.up * 0.55f, Quaternion.LookRotation(Vector3.right));
            Physics.SyncTransforms();
            rb.isKinematic = false; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
            cam.enabled = true;
            if (hudCanvas != null) hudCanvas.enabled = true;
            busy = false; Servicing = false; cooldown = 6f;
        }
    }

    /// The bill on the workshop wall: body condition, each tyre's state, and the three choices.
    public static class ServicePanel
    {
        /// Tests: press a choice on the open bill.
        public static System.Action<int> Pending;

        public static GameObject Show(VehicleDamage d, TyreWear t, int body, int tyres, System.Action<int> pick)
        {
            Pending = code => { Pending = null; pick(code); };
            var c = UIKit.MakeCanvas("DK_Service", 94);
            var dim = UIKit.Img(c.transform, "Dim", null, new Color(0, 0, 0, 0.35f), true); UIKit.Stretch(dim.rectTransform);
            var p = UIKit.Panel(c.transform, "Bill", new Color(0.07f, 0.06f, 0.05f, 0.94f), "hud/panel");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1100f, 760f));
            UIKit.Outline(p.transform, new Color(0.85f, 0.6f, 0.2f, 0.7f));
            var title = UIKit.Label(p.transform, "Title", "كراج بو نبيل", 64, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1000f, 90f));
            float y = -160f;
            void Line(string label, string value, Color col)
            {
                var l = UIKit.Label(p.transform, "L", label, 40, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
                UIKit.Place(l.rectTransform, new Vector2(1f, 1f), new Vector2(-60f, y), new Vector2(480f, 56f));
                var v = UIKit.Label(p.transform, "V", value, 40, col, TextAnchor.MiddleLeft, UIKit.Black);
                UIKit.Place(v.rectTransform, new Vector2(0f, 1f), new Vector2(60f, y), new Vector2(480f, 56f));
                y -= 62f;
            }
            Line("البودي", d != null ? Mathf.RoundToInt(d.Body * 100f) + "%" : "100%", d != null && d.Body < 0.7f ? new Color(1f, 0.45f, 0.3f) : new Color(0.6f, 0.9f, 0.6f));
            string[] names = { "الكفر الأمامي اليسار", "الكفر الأمامي اليمين", "الكفر الخلفي اليسار", "الكفر الخلفي اليمين" };
            for (int i = 0; i < 4; i++)
            {
                int st = t != null ? t.Stage(i) : 0;
                Line(names[i], TyreWear.StageAr[st], st == 0 ? new Color(0.6f, 0.9f, 0.6f) : st <= 2 ? new Color(1f, 0.8f, 0.35f) : new Color(1f, 0.4f, 0.3f));
            }
            y -= 20f;
            void Btn(string label, int code, Color col, Vector2 at, bool enabled)
            {
                var b = UIKit.Button(p.transform, "B" + code, enabled ? col : new Color(0.3f, 0.3f, 0.3f), () => { if (enabled) Pending?.Invoke(code); }, "hud/panel_sharp");
                UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), at, new Vector2(330f, 110f));
                var tl = UIKit.Label(b.transform, "T", label, 34, code == 0 ? new Color(0.12f, 0.08f, 0.03f) : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Stretch(tl.rectTransform);
            }
            Btn("صلّح الكل  " + (body + tyres), 0, UIKit.Gold, new Vector2(-350f, 50f), body + tyres > 0);
            Btn("الكفرات بس  " + tyres, 1, UIKit.Ink, new Vector2(0f, 50f), tyres > 0);
            Btn("اطلع", 2, UIKit.Ink, new Vector2(350f, 50f), true);
            return c.gameObject;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DriftKuwait
{
    /// Chapter 1's own rounds:
    ///  - Activity: the desert activities played as a story round (القافلة, المقناص), scored and starred like any event.
    ///  - Finale (الطريق لمخيم الصقّار): from Salwa down the avenue and the desert highway to الصقّار's camp, against
    ///    two of their drivers. On the way: move gates (a drift gate, a 360 circle, a held slide on the big bend), each
    ///    landed gives a shove of speed; balloons on the dunes to pop with a tap (each one a shove too); the patrol joins
    ///    half way. First to the camp takes the invitation to Beirut.
    public partial class EventRunner
    {
        // ------------------------------------------------------------------ activity rounds
        GameObject actRoot;
        DesertActivities act;
        Hunt actHunt;
        bool actGo;
        float actMaxAway;
        public DesertActivities RoundActivity => act;
        public Hunt RoundHunt => actHunt;

        void ActivityStart()
        {
            actRoot = new GameObject("DK_RoundActivity");
            act = actRoot.AddComponent<DesertActivities>();
            act.car = car; act.hud = hud; act.scorer = scorer;
            if (ev.activity == "hunt") { actHunt = actRoot.AddComponent<Hunt>(); actHunt.car = car; actHunt.hud = hud; }
        }

        bool actWant;
        void ActivityGo() => actWant = true;   // started from Update: the activity's own Start must have run first

        void ActivityUpdate()
        {
            if (!actGo)
            {
                if (!actWant) return;
                if (ev.activity == "convoy") { act.StartConvoy(); actGo = DesertActivities.Busy; }
                else if (actHunt != null) { actHunt.StartHunt(); actGo = Hunt.Running; }
                return;
            }
            if (ev.activity == "convoy")
            {
                actMaxAway = Mathf.Max(actMaxAway, act.convoyAway);
                if (act.convoyDone) Finish(actMaxAway < 3f ? 3 : actMaxAway < 6f ? 2 : 1);
                else if (act.convoyFailed) Finish(0);
            }
            else if (actHunt != null && (actHunt.finished || !actHunt.running))
            {
                long birds = actHunt.birds;
                actHunt.Leave();
                Finish(birds);
            }
        }

        void ActivityCleanup()
        {
            if (actHunt != null && actHunt.running) actHunt.Leave();
            if (actRoot != null) Destroy(actRoot);
        }

        // ------------------------------------------------------------------ the finale
        enum GateKind { Drift, Spin, Hold }
        class Gate
        {
            public GateKind kind; public int idx; public float radius; public bool done, missed; public GameObject go;
            public float held;
        }
        readonly List<Vector3> finRoute = new List<Vector3>();
        readonly List<Gate> gates = new List<Gate>();
        class FinBalloon { public GameObject go; public bool popped; public Vector3 home; public float bob; }
        readonly List<FinBalloon> finBalloons = new List<FinBalloon>();
        int finIdx, gatesLanded, balloonsPopped;
        bool finCops;
        Transform finArrow;
        TafheetMoves finMoves;
        GameObject finRoot;
        public int FinaleGatesLanded => gatesLanded;
        public int FinaleBalloons => balloonsPopped;
        public int FinaleGateCount => gates.Count;
        public int FinalePlace => place;
        public IReadOnlyList<Vector3> FinaleRoute => finRoute;
        public Vector3 FinaleGatePos(int i) => finRoute[gates[i].idx];
        public Vector3 FinaleBalloonPos(int i) => finBalloons[i].go != null ? finBalloons[i].go.transform.position : Vector3.zero;
        public int FinaleBalloonCount => finBalloons.Count;

        void FinaleStart()
        {
            // the avenue south from the roundabout, then the whole desert highway
            for (float z = car.transform.position.z; z > -400f; z -= 6f) finRoute.Add(new Vector3(2f, 0f, z));
            finRoute.AddRange(DesertBuilder.Route);
            finRoot = new GameObject("DK_Finale");

            var rot = car.transform.rotation; var right = car.transform.right;
            var r1 = RivalRacer.Spawn("shaheen", car.transform.position + right * -3.4f + car.transform.forward * 7f, rot, finRoute, -3f, 0.98f, car);
            var r2 = RivalRacer.Spawn("faris", car.transform.position + right * 3.4f + car.transform.forward * 3f, rot, finRoute, 3f, 1.0f, car);
            foreach (var r in new[] { r1, r2 }) if (r != null) { r.car.Body.isKinematic = true; rivals.Add(r); }

            int avenueN = Mathf.CeilToInt((car.transform.position.z + 400f) / 6f);
            int desertN = DesertBuilder.Route.Count;
            AddGate(GateKind.Drift, Mathf.Clamp(avenueN / 2 + 6, 4, avenueN - 2), 12f);              // the avenue
            AddGate(GateKind.Spin, avenueN + Mathf.RoundToInt(desertN * 0.14f), 20f);                // a 360 on the straight
            AddGate(GateKind.Hold, avenueN + Mathf.RoundToInt(desertN * 0.62f), 10f);                // the long bend: hold the slide
            // balloons on the dunes beside the road, between the 360 and the patrol
            for (int i = 0; i < 10; i++)
            {
                int k = avenueN + Mathf.RoundToInt(desertN * Mathf.Lerp(0.2f, 0.42f, i / 9f));
                Vector3 a = finRoute[Mathf.Min(k, finRoute.Count - 2)], b = finRoute[Mathf.Min(k + 1, finRoute.Count - 1)];
                Vector3 f = (b - a); f.y = 0f; f.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, f) * ((i % 2 == 0 ? 1f : -1f) * Random.Range(13f, 19f));
                var bal = MakeBalloon(a + side + Vector3.up * Random.Range(3f, 5.5f), i);
                finBalloons.Add(new FinBalloon { go = bal, home = bal.transform.position, bob = Random.value * 6f });
            }
            finArrow = FreeRoam.MakeGuideArrow(new Color(1f, 0.78f, 0.2f, 0.95f), "DK_FinArrowMat");
            finMoves = car.GetComponent<TafheetMoves>();
            if (finMoves == null) finMoves = car.gameObject.AddComponent<TafheetMoves>();
            pursuit.OnEnd += escaped => { if (running && !escaped && ev.kind == Career.Kind.Finale) Finish(0); };   // caught: race lost
        }

        void AddGate(GateKind k, int idx, float radius)
        {
            idx = Mathf.Clamp(idx, 2, finRoute.Count - 3);
            var g = new Gate { kind = k, idx = idx, radius = radius };
            Vector3 p = finRoute[idx], f = finRoute[idx + 1] - finRoute[idx - 1]; f.y = 0f; f.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, f);
            g.go = new GameObject("Gate_" + k); g.go.transform.SetParent(finRoot.transform, false);
            var mat = TyreFX.ParticleMaterial("DK_GateMat", Texture2D.whiteTexture, new Color(1f, 0.74f, 0.2f, 0.8f));
            foreach (float s in new[] { -1f, 1f })
            {
                var post = FreeRoam.MakeBeacon("Post", p + side * s * 11f, mat);
                post.transform.SetParent(g.go.transform, true);
                post.transform.localScale = new Vector3(0.5f, 1.2f, 0.5f);
            }
            if (k == GateKind.Spin) { var ring = ZoneRing(p, radius); ring.transform.SetParent(g.go.transform, true); }
            // the move in pictures, big over the road, facing the cars coming
            var glyphs = k == GateKind.Spin ? GestureIcons.ForMove(TafheetMoves.Move.Tageed) : k == GateKind.Hold ? GestureIcons.ForMove(TafheetMoves.Move.Death) : GestureIcons.ForMove(TafheetMoves.Move.Slide);
            float w = glyphs.Length * 5f, x = -w / 2f + 2.5f;
            foreach (var gl in glyphs)
            {
                var sgo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(sgo.GetComponent<Collider>());
                sgo.name = "Sign_" + gl; sgo.transform.SetParent(g.go.transform, false);
                var sp = GestureIcons.Get(gl);
                var rend = sgo.GetComponent<Renderer>();
                rend.sharedMaterial = TyreFX.ParticleMaterial("DK_Glyph_" + gl, sp != null ? sp.texture : Texture2D.whiteTexture, Color.white);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sgo.transform.position = p + Vector3.up * 8f + side * x;
                sgo.transform.rotation = Quaternion.LookRotation(f);   // the sprite's face looks back at the cars
                sgo.transform.localScale = Vector3.one * (gl == GestureIcons.G.Plus ? 2.4f : 4.4f);
                x += 5f;
            }
            gates.Add(g);
        }

        GameObject MakeBalloon(Vector3 pos, int i)
        {
            Color[] cols = { new Color(0.85f, 0.1f, 0.12f), new Color(1f, 0.8f, 0.15f), new Color(0.95f, 0.95f, 0.95f), new Color(0.15f, 0.6f, 0.25f), new Color(0.15f, 0.4f, 0.85f) };
            var go = new GameObject("FinBalloon"); go.transform.SetParent(finRoot.transform, false);
            go.transform.position = pos;
            var m = Mat.Glow("M_FinBalloon" + (i % cols.Length), cols[i % cols.Length], 1.6f);   // they glow at night
            new Blob().E(Vector3.zero, new Vector3(0.9f, 1.1f, 0.9f)).Make("Skin", go.transform, m);
            var sc = go.AddComponent<SphereCollider>(); sc.radius = 1.6f; sc.isTrigger = true;   // a generous target for a thumb
            return go;
        }

        string GateName(GateKind k) => k == GateKind.Spin ? "دائرة التعقيد" : k == GateKind.Hold ? "منعطف الموت" : "بوابة تفحيط";

        void FinaleUpdate()
        {
            RivalRacer.ProgressOf(car.transform.position, finRoute, ref finIdx);
            int ahead = 0;
            foreach (var r in rivals) if (r != null && (r.finished || r.index > finIdx)) ahead++;
            if (ahead + 1 < place) hud.Pop(ahead == 0 ? "الأول!" : "تقدّمت!", UIKit.Gold);
            place = ahead + 1;

            // the next gate: what to do there (pictures on the HUD), the arrow, landing it
            Gate next = null;
            foreach (var g in gates) if (!g.done && !g.missed) { next = g; break; }
            Vector3 cp = car.transform.position;
            float kmh = car.SpeedKmh;
            if (next != null)
            {
                Vector3 gp = finRoute[next.idx];
                float d = Vector3.Distance(new Vector3(cp.x, 0f, cp.z), new Vector3(gp.x, 0f, gp.z));
                hud.ExternalHint(next.kind == GateKind.Spin ? GestureIcons.ForMove(TafheetMoves.Move.Tageed) : next.kind == GateKind.Hold ? GestureIcons.ForMove(TafheetMoves.Move.Death) : GestureIcons.ForMove(TafheetMoves.Move.Slide),
                    GateName(next.kind));
                car.TafheetMode = next.kind == GateKind.Spin && d < next.radius + 25f;   // let it spin round at the circle
                if (d < next.radius)
                {
                    switch (next.kind)
                    {
                        case GateKind.Drift: if (Mathf.Abs(finMoves.Slip) > 18f && kmh > 30f) Land(next); break;
                        case GateKind.Spin: if (finMoves.Landed > spinLanded0 && finMoves.Recent.Contains(TafheetMoves.NameAr[(int)TafheetMoves.Move.Tageed])) Land(next); break;
                        case GateKind.Hold:
                            if (Mathf.Abs(finMoves.Slip) > 18f && kmh > 40f) next.held += Time.deltaTime; else next.held = Mathf.Max(0f, next.held - Time.deltaTime * 0.5f);
                            if (next.held > 1.2f) Land(next);
                            break;
                    }
                }
                else spinLanded0 = finMoves.Landed;
                if (!next.done && finIdx > next.idx + Mathf.CeilToInt(next.radius / 6f) + 2)
                {
                    next.missed = true; car.TafheetMode = false;
                    hud.Callout("فاتتك البوابة", new Color(1f, 0.5f, 0.35f));
                }
            }
            else { hud.ExternalHint(new[] { GestureIcons.G.Gas, GestureIcons.G.Plus, GestureIcons.G.Straight }, "دوس للمخيم!"); car.TafheetMode = false; }

            // the arrow: down the road ahead
            if (finArrow != null)
            {
                Vector3 to = finRoute[Mathf.Min(finIdx + 7, finRoute.Count - 1)] - cp; to.y = 0f;
                finArrow.position = cp + Vector3.up * (2.6f + Mathf.Sin(Time.time * 3f) * 0.12f);
                if (to.sqrMagnitude > 0.01f) finArrow.rotation = Quaternion.Slerp(finArrow.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }

            // balloons: bob, and a tap on one pops it
            foreach (var b in finBalloons) if (!b.popped && b.go != null) b.go.transform.position = b.home + Vector3.up * Mathf.Sin(Time.time * 1.4f + b.bob) * 0.3f;
            if (!PreviewHooks.Active) TapBalloons();

            // the patrol half way
            if (!finCops && finIdx > finRoute.Count * 0.5f) { finCops = true; pursuit.ForceStart(); hud.Pop("دورية!", new Color(0.4f, 0.85f, 1f)); if (WeatherSystem.I != null) WeatherSystem.I.Set(WeatherSystem.State.Dust); }   // and a غبار rolls in over the desert

            int sl = Mathf.Max(0, Mathf.CeilToInt(elapsed));
            hud.JudgedValue = -1;
            hud.MissionTime = (sl / 60) + ":" + (sl % 60).ToString("00") + "     " + UIKit.Ar("المركز ") + place + "/3     " + UIKit.Ar("البوابات ") + gatesLanded + "/" + gates.Count;

            Vector3 dc = cp - DesertBuilder.Camp; dc.y = 0f;
            if (finIdx >= finRoute.Count - 3 || dc.magnitude < 26f)
            {
                pursuit.Cleanup(); hud.InPursuit = false;
                Finish(4 - place);   // 1st = 3 stars
            }
        }
        int spinLanded0;

        void Land(Gate g)
        {
            g.done = true; gatesLanded++;
            car.TafheetMode = false;
            Shove(14f);
            hud.Pop(g.kind == GateKind.Spin ? "تعقيد!" : g.kind == GateKind.Hold ? "حركة الموت!" : "بوابة!", UIKit.Gold);
            hud.Callout("دفعة +١٤ كم", UIKit.Gold);
            Sfx.Play("crowd_cheer", 0.5f);
            if (g.go != null) Destroy(g.go, 0.4f);
        }

        void Shove(float kmh)
        {
            var rb = car.Body;
            Vector3 f = car.transform.forward; f.y = 0f; f.Normalize();
            rb.AddForce(f * (kmh / 3.6f), ForceMode.VelocityChange);
        }

        void TapBalloons()
        {
            var cam = Camera.main;
            if (cam == null) return;
            for (int t = 0; t < Input.touchCount; t++)
            {
                var touch = Input.GetTouch(t);
                if (touch.phase != TouchPhase.Began) continue;
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId)) continue;   // a control, not the sky
                TryPop(cam.ScreenPointToRay(touch.position));
            }
            if (Input.touchCount == 0 && Input.GetMouseButtonDown(0) && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                TryPop(cam.ScreenPointToRay(Input.mousePosition));
        }

        /// A tap's ray: the nearest balloon it passes close to (within 2.2 m, up to 90 m away).
        public bool TryPop(Ray ray)
        {
            FinBalloon best = null; float bestD = 2.2f;
            foreach (var b in finBalloons)
            {
                if (b.popped || b.go == null) continue;
                Vector3 to = b.go.transform.position - ray.origin;
                float along = Vector3.Dot(to, ray.direction);
                if (along < 2f || along > 90f) continue;
                float off = (to - ray.direction * along).magnitude;
                if (off < bestD) { bestD = off; best = b; }
            }
            if (best == null) return false;
            PopBalloon(best);
            return true;
        }

        public void PopFinaleBalloon(int i) { if (i < finBalloons.Count && !finBalloons[i].popped) PopBalloon(finBalloons[i]); }

        void PopBalloon(FinBalloon b)
        {
            b.popped = true; balloonsPopped++;
            Sfx.Play("balloon_pop", 1f);
            hud.Ticker("بالونة! +٦ كم", UIKit.Gold);
            Shove(6f);
            Destroy(b.go);
        }

        void FinaleCleanup()
        {
            if (finRoot != null) Destroy(finRoot);
            if (finArrow != null) Destroy(finArrow.gameObject);
            if (finMoves != null) Destroy(finMoves);
            if (car != null) car.TafheetMode = false;
            if (hud != null) hud.ExternalHint(null, null);
        }

        string FinaleWhy()
        {
            if (gatesLanded < gates.Count) return "كل بوابة تعطيك دفعة سرعة .. الصور فوق البوابة تقولك شنو تسوي";
            if (balloonsPopped < 5) return "افقع البالونات بإصبعك وانت ماشي .. كل وحدة دفعة";
            return "خلك على الإسفلت بالمنعطفات .. الرمل يبطّئ، والدورية تلحقك لو بطّأت";
        }
    }
}

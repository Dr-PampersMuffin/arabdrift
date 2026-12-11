using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Street rivals: named local drivers who cruise Salwa. Every minute or so one pulls up beside you, flashes his lights,
    /// honks and throws a line: "تعال الدوّار!". Accept and he heads for the nearest roundabout; meet him there and it is
    /// a 40-second drift battle round the island, him sliding right next to you. Beat him for cash and reputation; he
    /// takes it well or badly in his own words. Six of them, from Bu Saleh (easy) up to the legend of Salwa.
    public class StreetRivals : MonoBehaviour
    {
        public DriftCarController player;
        public DriftScorer scorer;
        public DriveHUD hud;

        public class Rival
        {
            public string id, name, nick, car;
            public int level;          // 1 .. 6
            public long target;        // his score in a 40 s battle
            public long cash, rep;
            public string call, accept, hisWin, hisLoss, noShow, decline;
        }

        public static readonly Rival[] Roster =
        {
            new Rival { id = "bu_saleh", name = "بو صالح", nick = "الذيب", car = "faris", level = 1, target = 1500, cash = 3000, rep = 30,
                call = "هاه يا ولد! تقحّص ولا بس تسوق؟", accept = "يلّا .. الدوّار اللي جدّام!", hisWin = "روح تعلّم وتعال", hisLoss = "كفو والله .. ما توقعتها منك",
                noShow = "ما جيت؟ خفت؟", decline = "خلاص .. يوم ثاني" },
            new Rival { id = "fahad", name = "فهد", nick = "البرق", car = "ghazal", level = 2, target = 2500, cash = 4500, rep = 45,
                call = "سمعت إنك تقحّص .. وريني!", accept = "على الدوّار .. لا تتأخر", hisWin = "البرق ما ينغلب", hisLoss = "عيّنت خير .. الحين عرفتك",
                noShow = "وين رحت؟ الدوّار ينطرك", decline = "براحتك .. بس لا تنسى" },
            new Rival { id = "mutlaq", name = "مطلق", nick = "أبو الدخان", car = "wanait", level = 3, target = 3500, cash = 6000, rep = 60,
                call = "دخاني يغطّي الديرة .. تقدر عليه؟", accept = "الحقني .. الدوّار", hisWin = "شمّيت دخاني؟", hisLoss = "والله إنك وحش",
                noShow = "هربت؟", decline = "الجبان ما يقحّص" },
            new Rival { id = "saud", name = "سعود", nick = "الشبح", car = "shaheen", level = 4, target = 5000, cash = 8000, rep = 80,
                call = "...تحدّي؟", accept = "الدوّار", hisWin = "ما شفتني حتى", hisLoss = "...كفو", noShow = "...", decline = "..." },
            new Rival { id = "naser", name = "ناصر", nick = "الملك", car = "abusitta", level = 5, target = 6500, cash = 11000, rep = 110,
                call = "الملك يبي يشوف وش عندك!", accept = "تعال الدوّار .. وجيب معاك ربعك يتفرجون", hisWin = "الملك يبقى ملك", hisLoss = "خذ التاج .. بس برجع آخذه",
                noShow = "الملك ما ينطر أحد", decline = "خسارة .. كان ودّي" },
            new Rival { id = "jaber", name = "جابر", nick = "أسطورة سلوى", car = "abusitta", level = 6, target = 9000, cash = 18000, rep = 200,
                call = "سمعت باسمك وايد .. خلنا نشوف", accept = "الدوّار .. وخل الجماهير تحكم", hisWin = "الأسطورة ما تنكسر", hisLoss = "الحين إنت الأسطورة .. كفو",
                noShow = "اسمك أكبر منك", decline = "الأسطورة ما تعيد الطلب مرتين" },
        };

        public static int Wins(Rival r) => PlayerPrefs.GetInt("dk_rival_" + r.id, 0);
        public static int Beaten { get { int n = 0; foreach (var r in Roster) if (Wins(r) > 0) n++; return n; } }

        public enum State { Idle, PullUp, Asking, Leaving, ToRoundabout, Countdown, Battle, Result }
        public State state = State.Idle;
        public Rival rival;
        public long myScore, hisScore;
        public bool lastWon;

        GameObject car; DisplayWheels wheels; Light[] flash; ParticleSystem[] smoke;
        float timer = 45f, t, offset, battleT, lastAng, his0;
        long start;
        Vector3 islandC; float islandR, ang;
        int groundMask;
        public float BattleSecs = 40f;
        /// The first night (cold open): no challenges until the script calls one.
        public static bool Hold;
        /// The first night: بو صالح pushes you all the way and you beat him by a hair (if you drift at all).
        public static bool FirstNight;

        /// His score on the first night: neck and neck, him ahead at times, a few percent behind you at the end.
        public static long FirstNightScore(long mine, float t, float secs)
        {
            float k = Mathf.Clamp01(t / secs);
            float lead = t < secs - 6f ? 0.95f + 0.09f * Mathf.Sin(t * 0.55f + 1.2f) : 0.955f;
            long floor = (long)(300f * k);   // you do have to drift: standing still loses
            return System.Math.Max(floor, (long)(mine * lead));
        }

        // UI
        Canvas canvas; RectTransform safe, card, bar; Text barMe, barHim, barTime, cardName, cardLine, cardInfo;

        void Start()
        {
            groundMask = ~((1 << 2) | (1 << TrafficSystem.TrafficLayer));
            canvas = UIKit.MakeCanvas("DK_Rivals", 22);
            safe = UIKit.SafeArea(canvas.transform);
            BuildCard(); BuildBar();
        }

        void OnDestroy()
        {
            if (car != null) Destroy(car);
            if (canvas != null) Destroy(canvas.gameObject);
            Guide.Remove("rival");
        }

        bool Blocked => player == null || hud == null || hud.InPursuit || DesertActivities.Busy || Hunt.Running || NetSession.Main != null || !player.gameObject.activeSelf;

        /// The next rival: the easiest one you have not beaten yet; once all are beaten, any of them for a rematch.
        public static Rival Next()
        {
            foreach (var r in Roster) if (Wins(r) == 0) return r;
            return Roster[Random.Range(0, Roster.Length)];
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Blocked && state != State.Idle) { Abort(hud != null && hud.InPursuit ? "الدورية! نكملها بعدين" : null); return; }
            switch (state)
            {
                case State.Idle:
                    if (Blocked || Hold) return;
                    if (player.SpeedKmh > 20f && NearestIsland(player.transform.position, 520f, out _, out _)) timer -= dt;
                    if (timer <= 0f) Challenge(Next());
                    break;
                case State.PullUp:
                    t += dt; offset = Mathf.MoveTowards(offset, 0.5f, Mathf.Max(6f, player.SpeedKmh / 3.6f * 0.6f) * dt);
                    Beside(dt);
                    Flash(t < 2.2f && Mathf.Repeat(t, 0.5f) < 0.25f);
                    if (Mathf.Abs(offset - 0.5f) < 0.3f || t > 7f) { state = State.Asking; t = 0f; ShowCard(); }
                    break;
                case State.Asking:
                    t += dt; Beside(dt); Flash(false);
                    if (t > 12f) Decline();
                    break;
                case State.Leaving:
                    t += dt; offset += (14f + t * 10f) * dt; Beside(dt);
                    if (t > 5f) Despawn();
                    break;
                case State.ToRoundabout:
                    t += dt;
                    if (car != null && t < 4f) { offset += (12f + t * 8f) * dt; Beside(dt); }
                    else if (car != null && t >= 4f) PlaceOnIsland();
                    if (car != null && t >= 4f) Drift(dt, 0.6f);
                    Vector3 d = player.transform.position - islandC; d.y = 0f;
                    if (d.magnitude < islandR + 26f && t > 1f) { state = State.Countdown; t = 0f; hud.Pop("٣", UIKit.Gold); Sfx.Play("ui_click", 0.8f); }
                    else if (t > 70f) { Say(rival.noShow, false); End(false, true); }
                    break;
                case State.Countdown:
                    t += dt; Drift(dt, 0.8f);
                    if (t > 1f && t - dt <= 1f) hud.Pop("٢", UIKit.Gold);
                    if (t > 2f && t - dt <= 2f) hud.Pop("١", UIKit.Gold);
                    if (t > 3f) { hud.Pop("قحّص!", UIKit.Gold); Sfx.Play("horn", 0.8f); state = State.Battle; battleT = 0f; start = scorer.Total; myScore = hisScore = 0; bar.gameObject.SetActive(true); }
                    break;
                case State.Battle:
                    battleT += dt; Drift(dt, 1f);
                    myScore = scorer.Total - start + (long)scorer.Current;
                    // his run: a steady build with a driver's ups and downs; ends within ±10% of his level
                    float k = Mathf.Clamp01(battleT / BattleSecs);
                    float wob = 1f + 0.08f * Mathf.Sin(battleT * 0.9f + his0) + 0.04f * Mathf.Sin(battleT * 2.3f);
                    hisScore = (long)(rival.target * (0.92f + 0.16f * Mathf.PerlinNoise(his0, 0.3f)) * k * wob);
                    if (FirstNight) hisScore = FirstNightScore(myScore, battleT, BattleSecs);
                    Vector3 pd = player.transform.position - islandC; pd.y = 0f;
                    bool away = pd.magnitude > islandR + 60f;
                    barMe.text = UIKit.Ar("إنت  " + UIKit.Dig(myScore)); barHim.text = UIKit.Ar(UIKit.Dig(hisScore) + "  " + rival.nick);
            UIKit.Fit(barMe, 30, 40); UIKit.Fit(barHim, 30, 40);
                    barTime.text = UIKit.Num(Mathf.CeilToInt(BattleSecs - battleT));
                    barMe.color = myScore >= hisScore ? UIKit.Gold : UIKit.Cream;
                    if (away && Mathf.Repeat(battleT, 3f) < dt) hud.Callout("ارجع للدوّار!", new Color(1f, 0.45f, 0.35f));
                    if (battleT >= BattleSecs) { myScore = scorer.Total - start + (long)scorer.Current; End(myScore > hisScore, false); }
                    break;
                case State.Result:
                    t += dt; Drift(dt, 0.5f);
                    if (t > 6f) { HideCard(); state = State.Leaving; t = 0f; offset = 0f; }
                    break;
            }
        }

        // ------------------------------------------------------------------ flow
        public void Challenge(Rival r)
        {
            rival = r; his0 = Random.value * 10f; lastAng = 0f;
            if (!Spawn()) { timer = 30f; return; }
            offset = -42f; t = 0f; state = State.PullUp;
            Sfx.Play("horn", 0.9f);
            hud.Callout(r.name + " «" + r.nick + "»", UIKit.Gold);
        }

        public void Accept()
        {
            if (state != State.Asking) return;
            HideCard();
            if (!NearestIsland(player.transform.position, 2000f, out islandC, out islandR)) { Abort(null); return; }
            Say(rival.accept, true);
            Guide.Add("rival", "تحدّي " + rival.nick, "الحق " + rival.name + " للدوّار .. ادخل الدائرة والعدّ يبدأ", "ادخل حول الدوّار .. التحدي يبدأ", () => islandC, new Color(1f, 0.35f, 0.3f), -1);
            Guide.Set(Guide.Get("rival"));
            state = State.ToRoundabout; t = 0f;
        }

        public void Decline()
        {
            if (state != State.Asking) return;
            HideCard(); Say(rival.decline, false);
            state = State.Leaving; t = 0f; timer = 90f;
        }

        void End(bool won, bool noShow)
        {
            bar.gameObject.SetActive(false);
            Guide.Remove("rival");
            lastWon = won;
            if (noShow) { state = State.Leaving; t = 0f; timer = 80f; return; }
            if (won)
            {
                PlayerPrefs.SetInt("dk_rival_" + rival.id, Wins(rival) + 1);
                Wallet.Add(rival.cash, rival.rep);
                hud.Pop("فزت على " + rival.nick + "!", UIKit.Gold);
                Sfx.Play("ui_reward", 0.9f);
                ShowResult(true);
            }
            else { hud.Pop(rival.nick + " فاز", new Color(1f, 0.45f, 0.35f)); ShowResult(false); }
            state = State.Result; t = 0f; timer = 75f;
        }

        void Abort(string why)
        {
            if (why != null && hud != null) hud.Callout(why, new Color(1f, 0.45f, 0.35f));
            bar.gameObject.SetActive(false); HideCard();
            Guide.Remove("rival");
            Despawn(); timer = 60f;
        }

        void Despawn()
        {
            if (car != null) Destroy(car);
            car = null; state = State.Idle;
        }

        void Say(string line, bool good)
        {
            hud.Callout(rival.nick + ": " + line, good ? UIKit.Gold : UIKit.Cream);
        }

        // ------------------------------------------------------------------ his car
        bool Spawn()
        {
            if (car != null) Destroy(car);
            car = CarFactory.BuildDisplay(rival.car, transform);
            if (car == null) return false;
            foreach (var tr in car.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = TrafficSystem.TrafficLayer;
            var rb = car.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;   // moved every frame
            wheels = car.GetComponent<DisplayWheels>();
            flash = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                var l = new GameObject("Flash").AddComponent<Light>();
                l.transform.SetParent(car.transform, false); l.transform.localPosition = new Vector3(i == 0 ? -0.65f : 0.65f, 0.7f, 2.3f);
                l.type = LightType.Spot; l.spotAngle = 70f; l.range = 30f; l.intensity = 0f; l.color = new Color(1f, 0.95f, 0.82f); l.shadows = LightShadows.None;
                flash[i] = l;
            }
            smoke = new ParticleSystem[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("RivalSmoke"); go.transform.SetParent(car.transform, false);
                go.transform.localPosition = new Vector3(i == 0 ? -0.8f : 0.8f, 0.25f, -1.4f);
                var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f); m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                m.startColor = new Color(0.94f, 0.93f, 0.91f, 0.38f); m.maxParticles = 220;
                var em = ps.emission; em.rateOverTime = 0f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.25f;
                var pr = go.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = TyreFX.SmokeMaterial(); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ps.Play(); smoke[i] = ps;
            }
            Place(player.transform.position - player.transform.forward * 42f + player.transform.right * 3.4f, player.transform.rotation);
            return true;
        }

        void Place(Vector3 p, Quaternion q)
        {
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 40f, groundMask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + 0.02f;
            car.transform.position = p;
            car.transform.rotation = q;
        }

        /// Alongside the player, in the next lane, `offset` metres ahead (negative: behind).
        void Beside(float dt)
        {
            if (car == null) return;
            var T = player.transform;
            Vector3 fwd = T.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 want = T.position + fwd * offset + right * 3.4f;
            Vector3 cur = car.transform.position;
            Vector3 next = Vector3.Lerp(cur, want, 1f - Mathf.Exp(-5f * dt));
            float moved = (next - cur).magnitude;
            Place(next, Quaternion.Slerp(car.transform.rotation, Quaternion.LookRotation(fwd), 1f - Mathf.Exp(-6f * dt)));
            if (wheels != null) wheels.Roll(moved);
            SetSmoke(false);
        }

        void PlaceOnIsland()
        {
            if (car == null || lastAng != 0f) return;
            Vector3 d = player.transform.position - islandC; d.y = 0f;
            ang = Mathf.Atan2(d.z, d.x) + Mathf.PI;   // the far side from you
            lastAng = 1f;
        }

        void Drift(float dt, float pace)
        {
            if (car == null) return;
            float r = islandR + 11f, v = 12.5f * pace + 1.5f;
            ang += v / r * dt;
            Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
            float a = (38f + Mathf.Sin(Time.time * 1.7f) * 6f) * Mathf.Clamp01(pace * 1.5f);
            Place(islandC + radial * r, Quaternion.Slerp(car.transform.rotation, Quaternion.LookRotation(Quaternion.AngleAxis(-a, Vector3.up) * tangent), 1f - Mathf.Exp(-6f * dt)));
            if (wheels != null) wheels.Roll(v * 1.25f * dt);
            SetSmoke(true);
        }

        void SetSmoke(bool on)
        {
            if (smoke == null) return;
            foreach (var s in smoke) { if (s == null) continue; var em = s.emission; em.rateOverTime = on ? 26f * Mathf.Lerp(0.3f, 1.2f, GameSettings.Smoke) : 0f; }
        }

        void Flash(bool on) { if (flash != null) foreach (var l in flash) if (l != null) l.intensity = on ? 9f : 0f; }

        static bool NearestIsland(Vector3 p, float within, out Vector3 c, out float r)
        {
            c = Vector3.zero; r = 0f; float best = within * within; bool found = false;
            int i = 0;
            foreach (var (ic, ir) in SalwaBlockBuilder.Islands)
            {
                bool takenByLocals = i++ < 2;   // the two locals already drift the first two roundabouts
                Vector3 d = ic - p; d.y = 0f;
                float s = d.sqrMagnitude * (takenByLocals ? 1.6f : 1f);
                if (s < best) { best = s; c = new Vector3(ic.x, 0f, ic.z); r = ir; found = true; }
            }
            return found;
        }

        // ------------------------------------------------------------------ UI
        void BuildCard()
        {
            var p = UIKit.Panel(safe, "Card", UIKit.Ink);
            card = p.rectTransform;
            UIKit.Place(card, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1100f, 330f));
            cardName = UIKit.Label(card, "N", "", 54, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(cardName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1060f, 72f)); UIKit.Fit(cardName, 40, 54);
            cardLine = UIKit.Label(card, "L", "", 42, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(cardLine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(1060f, 62f)); UIKit.Fit(cardLine, 36, 42);
            cardInfo = UIKit.Label(card, "I", "", 36, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, UIKit.Arabic);
            UIKit.Place(cardInfo.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1060f, 52f)); UIKit.Fit(cardInfo, 36, 36);
            var yes = UIKit.Button(card, "Yes", UIKit.Gold, Accept);
            UIKit.Place((RectTransform)yes.transform, new Vector2(0.5f, 0f), new Vector2(-200f, 22f), new Vector2(360f, 92f));
            var yl = UIKit.Label(yes.transform, "T", "قبول", 44, new Color(0.12f, 0.08f, 0.03f), TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(yl.rectTransform);
            var no = UIKit.Button(card, "No", UIKit.InkSoft, Decline);
            UIKit.Place((RectTransform)no.transform, new Vector2(0.5f, 0f), new Vector2(200f, 22f), new Vector2(360f, 92f));
            var nl = UIKit.Label(no.transform, "T", "مو الحين", 42, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(nl.rectTransform);
            card.gameObject.SetActive(false);
        }

        void BuildBar()
        {
            var p = UIKit.Panel(safe, "Battle", UIKit.Ink);
            bar = p.rectTransform;
            UIKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(-20f, -30f), new Vector2(800f, 110f));   // clear of the mission panel and the score
            barMe = UIKit.Label(bar, "Me", "", 40, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(barMe.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(310f, 90f));
            barTime = UIKit.Label(bar, "T", "", 56, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display, false);
            UIKit.Place(barTime.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(160f, 90f));
            barHim = UIKit.Label(bar, "Him", "", 40, new Color(1f, 0.55f, 0.45f), TextAnchor.MiddleLeft, UIKit.Black);
            UIKit.Place(barHim.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(310f, 90f));
            bar.gameObject.SetActive(false);
        }

        void ShowCard()
        {
            int stars = rival.level;
            cardName.text = UIKit.Ar(rival.name + "  «" + rival.nick + "»  يتحدّاك");
            cardLine.text = UIKit.Ar("“" + rival.call + "”");
            cardInfo.text = UIKit.Ar("تحدّي تقحيص ٤٠ ثانية على الدوّار   •   الجايزة " + UIKit.Dig(rival.cash) + " كاش   •   المستوى " + UIKit.Num(stars) + "/٦");
            card.Find("Yes").gameObject.SetActive(true); card.Find("No").gameObject.SetActive(true);
            card.gameObject.SetActive(true);
            Sfx.Play("horn", 0.7f);
        }

        void ShowResult(bool won)
        {
            cardName.text = UIKit.Ar(won ? "فزت على " + rival.nick + "!" : rival.nick + " فاز عليك");
            cardLine.text = UIKit.Ar("“" + (won ? rival.hisLoss : rival.hisWin) + "”");
            cardInfo.text = UIKit.Ar("إنت " + UIKit.Dig(myScore) + "   •   " + rival.nick + " " + UIKit.Dig(hisScore) +
                (won ? "   •   +" + UIKit.Dig(rival.cash) + " كاش" : "") + "   •   هزمت " + UIKit.Num(Beaten) + " من ٦");
            card.Find("Yes").gameObject.SetActive(false); card.Find("No").gameObject.SetActive(false);
            card.gameObject.SetActive(true);
        }

        void HideCard() { if (card != null) card.gameObject.SetActive(false); }
    }
}

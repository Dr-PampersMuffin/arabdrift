using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Gulf tafheet, scored like a trick game: the named street moves, detected from the car's motion, chained into combos.
    ///   تنطيل  (Tanteel)  quick left-right flicks of the tail at speed
    ///   عكسيات (Axeyat)   180 one way, then back again: the street sweep
    ///   تعقيد  (Ta'geed)  a full 360 at speed (each extra turn counts again)
    ///   سفتي   (Sefty)    a 360, a short slide, then a 360 the other way
    ///   حركة الموت        a long slide held flat out: points every second you hold it
    /// Points = base x speed x closeness to the crowd; a combo (moves less than 3.5 s apart) multiplies by the number of
    /// different moves in it, and the same move twice in a row is worth half. A hit loses the combo.
    [RequireComponent(typeof(DriftCarController))]
    public class TafheetMoves : MonoBehaviour
    {
        public enum Move { Tanteel, Axeyat, Tageed, Sefty, Death, Slide }
        public static readonly string[] NameAr = { "تنطيل", "عكسيات", "تعقيد", "سفتي", "حركة الموت", "تفحيط" };
        static readonly int[] BasePts = { 350, 900, 1400, 2600, 300, 120 };   // Death, Slide: per second held
        /// The move list (HUD and mission card): easiest first, each with how to do it on the phone.
        public static readonly Move[] ListOrder = { Move.Slide, Move.Tanteel, Move.Axeyat, Move.Tageed, Move.Sefty, Move.Death };
        public static readonly string[] HowAr = {
            "سكّان يمين يسار يمين بسرعة",          // تنطيل
            "هاند بريك .. نص لفّة وارجع",          // عكسيات
            "هاند بريك + سكّان .. لفّة ٣٦٠",       // تعقيد
            "تعقيد .. وبعدها تعقيد بالعكس",        // سفتي
            "تفحيط طويل فوق ٧٥ كم",              // حركة الموت
            "ميّل السيارة وثبّتها" };   // تفحيط

        public long Total { get; private set; }
        public float Pending { get; private set; }          // points in the open combo (before its multiplier)
        public float ComboMult => 1f + 0.5f * Mathf.Max(0, distinct.Count - 1);
        public int ComboMoves { get; private set; }
        public readonly List<string> Recent = new List<string>();   // the last moves, newest first (HUD)
        public int Landed { get; private set; }             // moves landed (tests, results)
        public long BestCombo { get; private set; }

        /// Distance (m) from the car to the crowd's edge of the street; null = no crowd (multiplier 1).
        public Func<Vector3, float> CrowdEdge;
        public event Action<string, long> OnMove;            // name, points as scored
        public event Action<long> OnComboBanked;
        public event Action OnComboLost;

        DriftCarController car;
        Rigidbody rb;
        float prevSlip, spin, straightFor, comboTimer;
        bool hadSlip;
        // تنطيل
        int flips; float lastFlipT = -9f, flipPeak; int lastSign;
        // عكسيات
        float episodePeak;
        // سفتي
        float lastTageedT = -9f; int lastTageedDir;
        // حركة الموت
        float deathT; bool deathOn;
        // تفحيط: any slide held
        float slideT; bool slideOn;
        Move? lastMove;
        readonly HashSet<Move> distinct = new HashSet<Move>();

        public const float ComboWindow = 3.5f;

        void Start()
        {
            car = GetComponent<DriftCarController>();
            rb = car.Body;
            car.OnImpact += OnImpact;
        }

        void OnDestroy() { if (car != null) car.OnImpact -= OnImpact; }

        /// Full-range slip: the angle from the direction of travel to the nose, -180..180 (positive = nose right of travel).
        public float Slip { get; private set; }
        public float Spin => spin;

        // On the physics clock: a slow frame (a phone heating up, a CI renderer) can't skip half a spin between samples
        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f || rb == null) return;
            Vector3 v = rb.linearVelocity; v.y = 0f;
            float kmh = v.magnitude * 3.6f;
            Vector3 fwd = transform.forward; fwd.y = 0f;

            if (kmh > 25f && fwd.sqrMagnitude > 0.01f)
            {
                float slip = Vector3.SignedAngle(v.normalized, fwd.normalized, Vector3.up);
                if (hadSlip) spin += Mathf.DeltaAngle(prevSlip, slip);
                prevSlip = slip; hadSlip = true; Slip = slip;
                float a = Mathf.Abs(slip);

                // the episode: from leaving straight to coming back straight
                if (a < 10f) straightFor += dt; else straightFor = 0f;
                episodePeak = Mathf.Max(episodePeak, Mathf.Abs(spin));

                // تعقيد: every full turn in one episode
                if (Mathf.Abs(spin) >= 340f)
                {
                    int dir = spin > 0f ? 1 : -1;
                    spin -= dir * 360f;
                    bool sefty = Time.time - lastTageedT < 4f && lastTageedDir == -dir;
                    Land(Move.Tageed, kmh);
                    if (sefty) Land(Move.Sefty, kmh);
                    lastTageedT = Time.time; lastTageedDir = dir;
                    episodePeak = 0f;
                }

                // تنطيل: the tail flicked from side to side, each flick quick and real
                int sign = slip > 12f ? 1 : slip < -12f ? -1 : 0;
                if (sign != 0)
                {
                    flipPeak = Mathf.Max(flipPeak, a);
                    if (sign != lastSign && lastSign != 0 && kmh > 45f && a < 100f)
                    {
                        flips = Time.time - lastFlipT < 1.8f ? flips + 1 : 1;
                        lastFlipT = Time.time;
                        if (flips >= 3) { Land(Move.Tanteel, kmh); flips = 1; }
                    }
                    lastSign = sign;
                }

                // تفحيط: any slide held, the move every player can do from the first night
                bool sliding = a > 18f && a < 100f && kmh > 35f;
                if (sliding) slideT += dt; else { if (slideOn) EndHold(Move.Slide); slideOn = false; slideT = 0f; }
                if (slideT > 0.8f && !deathOn)
                {
                    if (!slideOn) { slideOn = true; Announce(Move.Slide, 0); }
                    Pending += BasePts[(int)Move.Slide] * SpeedMult(kmh) * CrowdMult() * dt;
                    comboTimer = ComboWindow;
                }

                // حركة الموت: a long slide held flat out
                bool holding = a > 20f && a < 75f && kmh > 75f;
                if (holding) deathT += dt; else { if (deathOn) EndHold(Move.Death); deathOn = false; deathT = 0f; }
                if (deathT > 2f)
                {
                    if (!deathOn) { if (slideOn) { EndHold(Move.Slide); slideOn = false; } deathOn = true; Announce(Move.Death, 0); }
                    Pending += BasePts[(int)Move.Death] * SpeedMult(kmh) * CrowdMult() * dt;
                    comboTimer = ComboWindow;
                }

                // back straight: an episode that went round to ~180 and came back is عكسيات
                if (straightFor > 0.25f)
                {
                    if (episodePeak >= 150f && Mathf.Abs(spin) < 60f) Land(Move.Axeyat, kmh);
                    spin = 0f; episodePeak = 0f;
                }
            }
            else
            {
                hadSlip = false; spin = 0f; episodePeak = 0f;
                if (deathOn) EndHold(Move.Death); if (slideOn) EndHold(Move.Slide);
                deathOn = slideOn = false; deathT = slideT = 0f;
            }

            if (ComboMoves > 0 || Pending > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) Bank();
            }
        }

        float SpeedMult(float kmh) => Mathf.Clamp(kmh / 100f, 0.6f, 2.6f);

        float CrowdMult()
        {
            if (CrowdEdge == null) return 1f;
            float d = CrowdEdge(transform.position);
            return d < 3f ? 2f : d < 6f ? 1.5f : 1f;
        }

        /// A held move (تفحيط, حركة الموت) ends: it counts as one move in the combo.
        void EndHold(Move m)
        {
            distinct.Add(m); ComboMoves++; Landed++; lastMove = m;
            Push(NameAr[(int)m]);
        }

        void Land(Move m, float kmh)
        {
            float pts = BasePts[(int)m] * SpeedMult(kmh) * CrowdMult();
            if (lastMove == m) pts *= 0.5f;   // the same move again: half
            lastMove = m;
            distinct.Add(m);
            ComboMoves++; Landed++;
            Pending += pts;
            comboTimer = ComboWindow;
            Push(NameAr[(int)m]);
            Announce(m, (long)pts);
        }

        void Announce(Move m, long pts) => OnMove?.Invoke(NameAr[(int)m], pts);

        void Push(string name)
        {
            Recent.Insert(0, name);
            if (Recent.Count > 3) Recent.RemoveAt(3);
        }

        void Bank()
        {
            long pts = (long)(Pending * ComboMult);
            if (pts > 0)
            {
                Total += pts;
                if (pts > BestCombo) BestCombo = pts;
                OnComboBanked?.Invoke(pts);
            }
            Reset();
        }

        void Reset()
        {
            Pending = 0f; ComboMoves = 0; distinct.Clear(); lastMove = null; comboTimer = 0f; Recent.Clear();
        }

        void OnImpact(float impulse, Vector3 point)
        {
            if (impulse < 3000f || (Pending <= 0f && ComboMoves == 0)) return;
            Reset();
            deathOn = slideOn = false; deathT = slideT = 0f;
            OnComboLost?.Invoke();
        }

        /// Tests: feed a move directly (detector logic is tested separately on recorded motion).
        public void TestLand(Move m, float kmh) => Land(m, kmh);
        public void TestBank() => Bank();
    }
}

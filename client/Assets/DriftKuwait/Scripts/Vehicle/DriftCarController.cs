using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Raycast-suspension car with a slip-angle tyre model, friction circle (power oversteer),
    /// turbo lag, auto gearbox, rev limiter and counter-steer assist. Tuned for الشاهين.
    [RequireComponent(typeof(Rigidbody))]
    public class DriftCarController : MonoBehaviour
    {
        [Serializable]
        public class Wheel
        {
            public Transform visual;
            public Vector3 localMount;
            public bool front, left;
            [NonSerialized] public bool grounded;
            [NonSerialized] public Vector3 contactPoint, contactNormal;
            [NonSerialized] public Collider surface;
            [NonSerialized] public float compression, lastCompression, load, spinDeg, skid, latSpeed;
            [NonSerialized] public float gripMul = 1f;   // tyre condition (TyreWear): 1 = fresh, lower = shredded / blown
        }

        public Wheel[] wheels;

        [Header("Suspension")]
        public float restLength = 0.30f;
        public float springRate = 42000f;
        public float damperRate = 3800f;
        public float antiRoll = 9000f;
        public float wheelRadius = 0.31f;

        [Header("Tyres")]
        public float frontGrip = 1.15f;
        public float rearGrip = 1.0f;
        public float handbrakeGripFactor = 0.42f;
        public float latB = 8f;     // slip-curve stiffness
        public float latC = 1.6f;   // shape: >1 means grip falls after the peak (slides hold)

        [Header("Engine (turbo four)")]
        public float idleRpm = 900f, maxRpm = 7200f;
        public float baseTorque = 175f;      // Nm off boost
        public float boostTorque = 0.55f;    // +55% on full boost
        public float gameplayPower = 1.5f;   // mobile fun factor
        public float turboSpoolTime = 0.55f; // the lag, then the kick
        public float[] gears = { 3.32f, 1.90f, 1.30f, 1.00f, 0.80f };
        public float finalDrive = 3.9f, reverseRatio = 3.4f, drivetrainEff = 0.85f;
        public float brakeForce = 9000f;

        [Header("Steering")]
        public float maxSteerLow = 38f, maxSteerHigh = 17f, maxDriftSteer = 46f, steerSpeedRef = 38f;
        [Range(0, 1)] public float counterSteerAssist = 0.75f;

        // Read by camera, HUD, audio, FX, scorer.
        public float Rpm { get; private set; }
        public int Gear { get; private set; } = 1;   // -1 = reverse
        public int GearCount => gears.Length;
        /// Raised on a manual shift (true = up), for the shift sound and HUD flash.
        public event System.Action<bool> Shifted;
        public float SpeedKmh { get; private set; }
        public float DriftAngle { get; private set; } // signed, degrees
        public float Boost { get; private set; }
        public float ThrottleInput { get; private set; }
        public bool LimiterCut { get; private set; }
        public bool Handbrake { get; private set; }
        /// Gulf street tafheet: the handbrake spins the car right round at speed, a sideways car glides on in a straight
        /// line (sand on the asphalt), and sharp steering flicks the tail. Off = the normal drift assists.
        public bool TafheetMode;
        bool gliding; Vector3 glideDir; float glideSpeed;
        public float RearSlip { get; private set; }   // 0..1, drives smoke + squeal
        public float RearSpin => rearSpin;
        public int GroundedCount { get; private set; }
        public float SteerAngle => steer;
        /// Drift mode: the slide is held at an angle set by the steering (CarX-style: steer where you want to go,
        /// the counter-steer is automatic). Turning the wheel firmly the other way swings it into the opposite drift.
        public bool InDrift { get; private set; }
        public int DriftSide => driftSide;          // +1 drifting round to the right, -1 to the left
        public float TargetDriftAngle { get; private set; }
        [NonSerialized] public int DriftsStarted, Transitions;
        int driftSide;
        float driftBlend, transCool, exitT, powerOverT, wheelBase = 2.5f;
        public Rigidbody Body => rb;

        public event Action<float, Vector3> OnImpact; // impulse, point

        Rigidbody rb;
        CarInput input;
        float steer, rearSpin, shiftTimer, reverseTimer, limiterTimer, flickT;

        // ---------- Nitro (bought with cash in the customs shop) ----------
        [NonSerialized] public float nitroCapacity;   // seconds of boost when full (0 = no nitro fitted)
        [NonSerialized] public float nitroLeft;
        public bool NitroActive { get; private set; }
        public float NitroFill => nitroCapacity > 0f ? nitroLeft / nitroCapacity : 0f;
        int groundMask;
        readonly Dictionary<int, float> gripCache = new Dictionary<int, float>();

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            input = GetComponent<CarInput>();
            if (input == null) input = gameObject.AddComponent<CarInput>();
            groundMask = ~(1 << 2); // everything but Ignore Raycast (the car lives there)
            if (wheels != null && wheels.Length >= 4) wheelBase = Mathf.Max(1.8f, Mathf.Abs(wheels[0].localMount.z - wheels[2].localMount.z));
            Rpm = idleRpm;
        }

        float SurfaceGrip(Collider c)
        {
            if (c == null) return 1f;
            int id = c.GetInstanceID();
            if (gripCache.TryGetValue(id, out float g)) return g;
            var s = c.GetComponent<SurfaceType>();
            g = s != null ? s.grip : 1f;
            gripCache[id] = g;
            return g;
        }

        // ---------- Remote cars (online): no physics, the network drives the state and the visuals follow ----------
        /// True for another player's car in an online session: position comes from NetSession, the wheels, sound and
        /// smoke follow the received state.
        [NonSerialized] public bool remote;

        public void ApplyRemote(float speedKmh, float driftAngle, float steerDeg, float throttle, float rpm, int gear, float rearSkid, float frontSkid, float boost)
        {
            SpeedKmh = speedKmh; DriftAngle = driftAngle; ThrottleInput = throttle; Rpm = rpm; Gear = gear; Boost = boost;
            LimiterCut = rpm > maxRpm - 120f && throttle > 0.9f;
            steer = steerDeg;
            float dt = Time.deltaTime;
            foreach (var w in wheels)
            {
                w.grounded = true; w.compression = restLength * 0.4f;
                w.skid = w.front ? frontSkid : rearSkid;
                float surf = speedKmh / 3.6f * (w.front ? 1f : 1f + rearSkid * 0.6f);
                w.spinDeg += surf / wheelRadius * Mathf.Rad2Deg * dt;
            }
            rearSpin = rearSkid;
        }

        void FixedUpdate()
        {
            if (remote) return;
            float dt = Time.fixedDeltaTime;
            Vector3 v = rb.linearVelocity;
            float fwdSpeed = Vector3.Dot(v, transform.forward);
            SpeedKmh = v.magnitude * 3.6f;

            Vector3 flatV = Vector3.ProjectOnPlane(v, transform.up);
            float da = flatV.magnitude > 2f ? Vector3.SignedAngle(transform.forward, flatV, transform.up) : 0f;
            DriftAngle = Mathf.Abs(da) > 120f ? 0f : da; // rolling backwards is not a drift

            // ---------- Gear selection ----------
            bool manual = GameSettings.Manual && !input.ai && !PreviewHooks.Active;
            if (!input.ai)
            {
                if (CarInput.ShiftUpRequest)
                {
                    CarInput.ShiftUpRequest = false;
                    if (Gear == -1) Gear = 1;
                    else if (manual && Gear < gears.Length) { Gear++; shiftTimer = 0.18f; Shifted?.Invoke(true); }
                }
                if (CarInput.ShiftDownRequest)
                {
                    CarInput.ShiftDownRequest = false;
                    if (Gear == 1 && fwdSpeed < 1.5f) Gear = -1;
                    else if (manual && Gear > 1) { Gear--; shiftTimer = 0.18f; Shifted?.Invoke(false); }
                }
            }
            if (!manual && input.Brake > 0.5f && fwdSpeed < 1f && input.Throttle < 0.1f && Gear != -1)
            {
                reverseTimer += dt;
                if (reverseTimer > 0.35f) { Gear = -1; reverseTimer = 0; }
            }
            else reverseTimer = 0;
            if (!manual && Gear == -1 && input.Throttle > 0.1f && fwdSpeed > -1f) Gear = 1;

            // Auto: reverse is driven by holding the brake. Manual: reverse is a gear, the gas pedal drives it.
            bool autoRev = Gear == -1 && !manual;
            float throttle = autoRev ? input.Brake : input.Throttle;
            float brake = autoRev ? input.Throttle : input.Brake;
            if (Handbrake && !input.Handbrake) flickT = 0.6f;   // just let go of the handbrake: let the slide develop
            flickT -= dt;
            Handbrake = input.Handbrake;
            ThrottleInput = throttle;

            // ---------- Steering with counter-steer assist ----------
            // Gripping: less lock as speed rises (stable on the straight). Sliding: the full lock opens up so the
            // driver can counter-steer as far as the slide needs; the assist only nudges toward the right angle.
            float speedT = Mathf.Clamp01(Mathf.Abs(fwdSpeed) / steerSpeedRef);
            float driftT = Gear != -1 ? Mathf.Clamp01((Mathf.Abs(DriftAngle) - 6f) / 14f) : 0f;
            float maxSteer = Mathf.Lerp(Mathf.Lerp(maxSteerLow, maxSteerHigh, speedT), maxDriftSteer, Mathf.Max(driftT, Handbrake ? 0.55f : 0f));
            float target = input.Steer * maxSteer;
            if (driftT > 0f)
            {
                float cs = Mathf.Clamp(DriftAngle, -maxDriftSteer, maxDriftSteer) + input.Steer * maxSteerHigh;
                target = Mathf.Clamp(Mathf.Lerp(target, cs, counterSteerAssist * 0.7f * driftT), -maxDriftSteer, maxDriftSteer);
            }
            steer = Mathf.MoveTowards(steer, target, (Handbrake ? 420f : 300f) * dt);

            // ---------- Drift mode: when a slide starts, and when it ends ----------
            {
                float st = input.Steer;
                bool canDrift = Gear > 0 && GroundedCount >= 3 && SpeedKmh > 22f;
                if (!InDrift)
                {
                    if (canDrift && input.Handbrake && Mathf.Abs(st) > 0.3f) StartDrift(Mathf.Sign(st));                          // handbrake flick
                    else if (canDrift && Mathf.Abs(DriftAngle) > 16f && throttle > 0.4f && st * -Mathf.Sign(DriftAngle) > -0.2f) StartDrift(-Mathf.Sign(DriftAngle));   // already sliding, on the gas
                    else if (canDrift && SpeedKmh > 45f && throttle > 0.85f && Mathf.Abs(st) > 0.85f)                               // full lock + full gas: power-over
                    { powerOverT += dt; if (powerOverT > 0.3f) StartDrift(Mathf.Sign(st)); }
                    else powerOverT = 0f;
                }
                else
                {
                    transCool -= dt;
                    float into = st * driftSide;
                    // the wheel turned firmly the other way: swing through into the opposite drift (the S)
                    if (into < -0.45f && transCool <= 0f) { driftSide = -driftSide; transCool = 0.45f; Transitions++; }
                    bool letGo = throttle < 0.15f && Mathf.Abs(st) < 0.3f;
                    exitT = letGo ? exitT + dt : 0f;
                    if ((SpeedKmh < 16f) || Gear <= 0 || GroundedCount < 2 || (brake > 0.6f && SpeedKmh < 30f)) InDrift = false;
                    if (exitT > 0.35f && Mathf.Abs(DriftAngle) < 7f) InDrift = false;
                }
                driftBlend = Mathf.MoveTowards(driftBlend, InDrift ? 1f : 0f, dt * (InDrift ? 6f : 3f));
            }

            // ---------- Engine ----------
            float ratio = Gear == -1 ? reverseRatio : gears[Gear - 1];
            float rearSurface = Mathf.Abs(fwdSpeed) + rearSpin;
            float wheelRpm = rearSurface / (2f * Mathf.PI * wheelRadius) * 60f;
            float floorRpm = idleRpm + throttle * 2600f * (1f - Mathf.Clamp01(Mathf.Abs(fwdSpeed) / 8f)); // clutch slip off the line
            float targetRpm = Mathf.Max(wheelRpm * ratio * finalDrive, floorRpm);
            Rpm = Mathf.Lerp(Rpm, targetRpm, 1f - Mathf.Exp(-12f * dt));

            LimiterCut = false;
            if (Rpm >= maxRpm)
            {
                Rpm = maxRpm;
                limiterTimer += dt;
                LimiterCut = (limiterTimer % 0.1f) < 0.05f; // bounce
            }
            else limiterTimer = 0;

            shiftTimer -= dt;
            if (Gear > 0 && shiftTimer <= 0f && !manual)
            {
                if (Rpm > maxRpm - 350f && Gear < gears.Length && rearSpin < 3f) { Gear++; shiftTimer = 0.35f; }
                else if (Rpm < 2900f && Gear > 1 && !Handbrake) { Gear--; shiftTimer = 0.35f; }
            }
            bool shifting = shiftTimer > 0.15f;

            bool spooling = throttle > 0.6f && Rpm > 2800f;
            Boost = Mathf.MoveTowards(Boost, spooling ? 1f : 0f, dt / (spooling ? turboSpoolTime : 0.25f));

            float curve = 0.55f + 0.45f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((Rpm - 1000f) / 6000f));
            float engineTorque = baseTorque * curve * (1f + boostTorque * Boost) * gameplayPower;
            if (LimiterCut || shifting) engineTorque = 0f;
            float driveTotal = engineTorque * throttle * ratio * finalDrive * drivetrainEff / wheelRadius;
            // Slide control: past ~40 degrees the drive eases off (more with more assist), so flooring it holds a big
            // slide instead of spinning the car round. Full power comes back as soon as the angle comes down.
            if (Gear > 0 && !InDrift)
            {
                float overA = Mathf.Clamp01((Mathf.Abs(DriftAngle) - 40f) / 35f);
                driveTotal *= 1f - overA * Mathf.Lerp(0.35f, 0.75f, counterSteerAssist);
            }
            float drivePerRear = (Gear == -1 ? -1f : 1f) * driveTotal * 0.5f;

            // ---------- Suspension pass ----------
            GroundedCount = 0;
            foreach (var w in wheels)
            {
                Vector3 mount = transform.TransformPoint(w.localMount);
                if (Physics.Raycast(mount, -transform.up, out RaycastHit hit, restLength + wheelRadius, groundMask, QueryTriggerInteraction.Ignore))
                {
                    w.grounded = true;
                    w.contactPoint = hit.point;
                    w.contactNormal = hit.normal;
                    w.surface = hit.collider;
                    w.compression = Mathf.Max(0f, restLength - (hit.distance - wheelRadius));
                    float compVel = (w.compression - w.lastCompression) / dt;
                    w.load = Mathf.Max(0f, w.compression * springRate + compVel * damperRate);
                    GroundedCount++;
                }
                else
                {
                    w.grounded = false; w.compression = 0f; w.load = 0f; w.surface = null;
                }
                w.lastCompression = w.compression;
            }

            // Anti-roll bars (front pair = 0,1 ; rear pair = 2,3)
            ApplyAntiRoll(wheels[0], wheels[1]);
            ApplyAntiRoll(wheels[2], wheels[3]);

            // ---------- Tyre forces ----------
            float spinTarget = 0f;
            float rearSkidSum = 0f;
            foreach (var w in wheels)
            {
                Vector3 mount = transform.TransformPoint(w.localMount);
                if (!w.grounded) { w.skid = 0; continue; }
                rb.AddForceAtPosition(transform.up * w.load, mount);

                Vector3 n = w.contactNormal;
                Vector3 heading = w.front ? Quaternion.AngleAxis(steer, transform.up) * transform.forward : transform.forward;
                Vector3 fwd = Vector3.ProjectOnPlane(heading, n).normalized;
                Vector3 right = Vector3.Cross(n, fwd);

                Vector3 pv = rb.GetPointVelocity(w.contactPoint);
                float vLong = Vector3.Dot(pv, fwd);
                float vLat = Vector3.Dot(pv, right);
                w.latSpeed = vLat;

                float grip = (w.front ? frontGrip : rearGrip) * SurfaceGrip(w.surface);
                grip *= w.gripMul;
                grip *= WeatherSystem.GripFor(this, w.surface);   // wet roads, puddles, snow (the player's car)
                // Handbrake locks the rears: they lose most of their side grip so the tail steps out right away
                if (!w.front && Handbrake) grip *= handbrakeGripFactor * 0.68f;
                float fMax = grip * w.load;

                // Lateral: slip angle -> force, past the peak the grip drops so slides can be held.
                float alpha = Mathf.Atan2(vLat, Mathf.Max(Mathf.Abs(vLong), 0.6f));
                float fy = -Mathf.Sin(latC * Mathf.Atan(latB * alpha)) * fMax;
                fy *= Mathf.Lerp(1f, 0.3f, driftBlend);
                float lowT = 1f - Mathf.Clamp01(pv.magnitude / 3f);
                if (lowT > 0f)
                {
                    float damp = Mathf.Clamp(-vLat * rb.mass * 0.25f / dt * 0.2f, -fMax, fMax);
                    fy = Mathf.Lerp(fy, damp, lowT);
                }

                // Longitudinal
                float fx = 0f;
                if (!w.front) fx += drivePerRear;
                float stopT = Mathf.Clamp01(Mathf.Abs(vLong) / 1.5f);
                if (brake > 0f) fx -= Mathf.Sign(vLong) * brakeForce * 0.25f * brake * stopT * (w.front ? 1.2f : 0.8f);
                if (!w.front && Handbrake) fx -= Mathf.Sign(vLong) * fMax * 0.35f * stopT;   // a flick, not an anchor: the slide keeps its speed
                fx -= vLong * 12f;                                    // rolling resistance
                if (!w.front && throttle < 0.05f) fx -= vLong * 35f;   // engine braking

                // Friction circle, longitudinal first: flooring it steals rear lateral grip = power oversteer.
                float demand = fx;
                fx = Mathf.Clamp(fx, -fMax, fMax);
                float latCap = Mathf.Max(Mathf.Sqrt(Mathf.Max(0f, fMax * fMax - fx * fx)), fMax * 0.38f);
                // traction control while gripping: full gas no longer steals the rear's side grip (straight stays straight)
                if (!w.front && !InDrift && !Handbrake) latCap = Mathf.Max(latCap, fMax * 0.8f);
                fy = Mathf.Clamp(fy, -latCap, latCap);

                if (!w.front)
                {
                    float excess = Mathf.Abs(demand) - fMax;
                    if (excess > 0f && throttle > 0.1f) spinTarget += excess / Mathf.Max(fMax, 1f) * 9f * (InDrift || Handbrake ? 1f : 0.3f);
                }

                rb.AddForceAtPosition(fwd * fx + right * fy, w.contactPoint + transform.up * 0.12f);

                float slide = Mathf.Clamp01((Mathf.Abs(vLat) - 2.5f) / 6f);
                float spin = w.front ? 0f : Mathf.Clamp01(rearSpin / 8f);
                float lockSlide = (!w.front && Handbrake) ? Mathf.Clamp01(Mathf.Abs(vLong) / 10f) : 0f;
                w.skid = Mathf.Clamp01(Mathf.Max(slide, Mathf.Max(spin, lockSlide)));
                if (!w.front) rearSkidSum += w.skid;

                float surf = w.front ? vLong : vLong + (Gear == -1 ? -1f : 1f) * rearSpin;
                if (!w.front && Handbrake) surf = 0f;
                w.spinDeg += surf / wheelRadius * Mathf.Rad2Deg * dt;
            }

            rearSpin = Mathf.Lerp(rearSpin, spinTarget * 0.5f, 1f - Mathf.Exp(-6f * dt));
            RearSlip = rearSkidSum * 0.5f;

            // ---------- Drift control: hold the angle, curve the slide, swing through transitions ----------
            float yawNow = Vector3.Dot(rb.angularVelocity, transform.up);
            if (driftBlend > 0.01f && GroundedCount >= 3 && Gear > 0 && !(TafheetMode && (Handbrake || gliding)))   // tafheet spins are not held to an angle
            {
                float st = input.Steer;
                float into = st * driftSide;
                // the angle: ~30 deg with the wheel centred, up to ~52 steering into the corner; lifting off shrinks it
                float mag = Mathf.Lerp(28f, 34f, counterSteerAssist) + Mathf.Max(0f, into) * 20f - Mathf.Max(0f, -into) * 8f;
                mag *= Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(throttle / 0.35f));
                if (exitT > 0f) mag *= Mathf.Clamp01(1f - exitT / 0.35f);
                if (!InDrift) mag = 0f;
                TargetDriftAngle = -driftSide * mag;   // a drift round to the right has the velocity left of the nose (negative)
                // the slide's path curves the way she's going: tighter steering into it, straighter steering out
                float spd = flatV.magnitude;
                float k = Mathf.Clamp01((into + 0.45f) / 1.45f);
                float wPath = driftSide * Mathf.Lerp(0.12f, 0.95f, k) * Mathf.Clamp01(spd / 10f) * (InDrift ? 1f : 0.3f);
                Vector3 vNew = Quaternion.AngleAxis(wPath * Mathf.Rad2Deg * dt, transform.up) * flatV;
                rb.AddForce((vNew - flatV) * driftBlend, ForceMode.VelocityChange);
                // yaw: the angle follows its target (d angle / dt = path rate - yaw rate)
                float err = (TargetDriftAngle - DriftAngle) * Mathf.Deg2Rad;
                float gain = Mathf.Lerp(3.2f, 5.5f, counterSteerAssist);
                float yawDes = Mathf.Clamp(wPath - err * gain, -3.4f, 3.4f);
                rb.AddTorque(transform.up * (yawDes - yawNow) * (1f - Mathf.Exp(-14f * dt)) * driftBlend, ForceMode.VelocityChange);
                // speed: the tyres scrub sideways, more the bigger the angle, so a held drift settles at a steady speed
                // on the gas (it doesn't keep accelerating) and slows down off it
                if (spd > 1f)
                {
                    float scrub = 0.15f * Mathf.Abs(Mathf.Sin(DriftAngle * Mathf.Deg2Rad)) * spd + (throttle < 0.3f ? 2f : 0f);
                    rb.AddForce(-flatV.normalized * scrub * driftBlend, ForceMode.Acceleration);
                }
            }
            // ---------- Grip: stability control (gas on a straight goes straight; turns follow the wheel) ----------
            if (driftBlend < 0.99f && GroundedCount >= 3 && SpeedKmh > 10f && !Handbrake)
            {
                float esc = Mathf.Lerp(0.55f, 1f, counterSteerAssist) * (1f - driftBlend) * (TafheetMode ? 0.4f : 1f);   // tafheet: the tail is allowed to swing
                float spdF = Mathf.Max(1f, Mathf.Abs(fwdSpeed));
                float yawDes = fwdSpeed * Mathf.Tan(steer * Mathf.Deg2Rad) / wheelBase;
                float yCap = (TafheetMode ? 22f : 9f) / spdF;
                yawDes = Mathf.Clamp(yawDes, -yCap, yCap);   // no more turn than the tyres could give (tafheet: sharp flicks)
                rb.AddTorque(transform.up * (yawDes - yawNow) * (1f - Mathf.Exp(-5f * dt)) * esc, ForceMode.VelocityChange);
                if (Mathf.Abs(DriftAngle) < 20f)
                {
                    Vector3 lat = Vector3.Project(flatV, transform.right);
                    rb.AddForce(-lat * (1f - Mathf.Exp(-4f * dt)) * esc, ForceMode.VelocityChange);
                }
            }

            // ---------- Handbrake entry ----------
            // Real e-brake entry: locked rears + steering = the car pivots round the front axle. The tyre model alone
            // made it lazy on a phone (no weight transfer feel), so add the rotation a real flick gives, toward the
            // steering, fading out as the angle builds so it hands over to throttle and counter-steer.
            if ((!InDrift || TafheetMode) && Handbrake && GroundedCount >= 3 && Gear != -1 && SpeedKmh > 15f && Mathf.Abs(input.Steer) > 0.15f)
            {
                float yawRate = Vector3.Dot(rb.angularVelocity, transform.up);
                float absA = Mathf.Abs(DriftAngle);
                float speedK = Mathf.Clamp01((SpeedKmh - 15f) / 35f);
                float fade = TafheetMode ? 1f : Mathf.Clamp01(1f - absA / 48f);   // tafheet: keep turning, right round
                float dir = Mathf.Sign(input.Steer);
                if (yawRate * dir < (TafheetMode ? 4.5f : 3.2f))   // cap the swing (tafheet: a full turn in about a second)
                    rb.AddTorque(transform.up * input.Steer * (TafheetMode ? 18f : 12f) * speedK * fade, ForceMode.Acceleration);
                // weight goes onto the nose: a touch of extra front bite while the tail swings
                rb.AddForceAtPosition(-transform.up * rb.mass * 1.5f * speedK, transform.TransformPoint(0f, 0f, 1.2f), ForceMode.Force);
            }

            // ---------- Tafheet glide: sideways or spinning, the car slides on in a straight line and bleeds speed slowly ----------
            if (TafheetMode && GroundedCount >= 3)
            {
                Vector3 gv = rb.linearVelocity; gv.y = 0f;
                Vector3 gf = transform.forward; gf.y = 0f;
                float slipA = gv.sqrMagnitude > 1f ? Vector3.Angle(gv, gf) : 0f;
                if ((Handbrake || slipA > 55f) && gv.magnitude > 8f)
                {
                    if (!gliding) { gliding = true; glideDir = gv.normalized; glideSpeed = gv.magnitude; }
                    glideSpeed = Mathf.Max(0f, glideSpeed - (5.5f + (throttle < 0.1f ? 3f : 0f)) * dt);   // about 20 km/h a second
                    glideDir = Quaternion.AngleAxis(input.Steer * 8f * dt, Vector3.up) * glideDir;            // a little steering on the slide
                    rb.AddForce((glideDir * glideSpeed - gv) * (1f - Mathf.Exp(-10f * dt)), ForceMode.VelocityChange);
                }
                else gliding = false;
            }
            else gliding = false;

            // ---------- Nitro ----------
            // Hold the button with the gas down: a hard push for a few seconds, then it refills in about 20 s.
            NitroActive = nitroCapacity > 0f && CarInput.TouchNitro && nitroLeft > 0f && input.Throttle > 0.5f && GroundedCount >= 2 && Gear >= 1;
            if (NitroActive)
            {
                nitroLeft = Mathf.Max(0f, nitroLeft - dt);
                rb.AddForce(transform.forward * (nitroCapacity > 4f ? 4.2f : 3.4f), ForceMode.Acceleration);
            }
            else if (nitroCapacity > 0f) nitroLeft = Mathf.Min(nitroCapacity, nitroLeft + dt * nitroCapacity / 20f);

            // Light downforce keeps it planted over kerbs.
            rb.AddForce(-transform.up * v.sqrMagnitude * 0.6f);
        }

        void StartDrift(float side)
        {
            InDrift = true; driftSide = side >= 0f ? 1 : -1;
            transCool = 0.3f; exitT = 0f; powerOverT = 0f; DriftsStarted++;
        }

        void ApplyAntiRoll(Wheel a, Wheel b)
        {
            float diff = (a.compression - b.compression) * antiRoll;
            if (a.grounded) a.load = Mathf.Max(0f, a.load + diff);
            if (b.grounded) b.load = Mathf.Max(0f, b.load - diff);
        }

        void LateUpdate()
        {
            foreach (var w in wheels)
            {
                if (w.visual == null) continue;
                float drop = w.grounded ? restLength - w.compression : restLength;
                w.visual.localPosition = w.localMount - Vector3.up * drop;
                float yaw = w.front ? steer : 0f;
                w.visual.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(w.spinDeg % 360f, 0f, 0f);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount > 0) OnImpact?.Invoke(c.impulse.magnitude, c.GetContact(0).point);
        }

        public Wheel GetWheel(int i) => wheels[i];
    }
}

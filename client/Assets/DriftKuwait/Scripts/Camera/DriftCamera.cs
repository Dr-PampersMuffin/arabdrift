using UnityEngine;

namespace DriftKuwait
{
    /// Chase camera built for drifting: swings wide to show the car's angle, pulls back with
    /// speed (FOV 62 -> 78), punches in on near-misses, shakes on hits.
    /// Tap camera button = next mode; long-press = toggle near/far.
    /// Low: the street-video chase, a metre off the tarmac and swinging wide with the slide.
    /// Side: tracks the car from the outside of the slide, low, like a camera car running alongside.
    /// Comfort (pause menu): no shake, no slow-motion punch, calmer FOV.
    public class DriftCamera : MonoBehaviour
    {
        public enum Mode { ChaseNear, ChaseFar, Low, Side, Bumper, Hood }
        public static bool Comfort
        {
            get { try { return PlayerPrefs.GetInt("dk_cam_comfort", 0) == 1; } catch { return false; } }
            set { PlayerPrefs.SetInt("dk_cam_comfort", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        float sideSign = 1f;
        public Rigidbody target;
        public Mode mode = Mode.ChaseNear;

        Camera cam;
        DriftCarController car;
        Vector3 travelDir, pos;
        float shake, punch, fov;
        bool initialised;
        // Smoothed distance the camera may sit from the car (walls pull it in fast, it eases back out): no snapping.
        float pullD = 99f;
        // Time-scale ownership: the camera only puts back the slow motion it set itself (pause and results keep theirs).
        bool ownsScale;
        float slowFor;   // watchdog: no slow motion (other than pause) outlives 3 real seconds
        // لقطة: a one-second slow-motion moment, low and wide, on a big drift.
        float laqtaT, laqtaCd = 6f, bigDriftT;
        /// Off in races, tests and cutscenes.
        public static bool LaqtaEnabled = true;
        /// Fired when a لقطة starts (the HUD pops it, the crowd erupts).
        public static event System.Action OnLaqta;
        public bool InLaqta => laqtaT > 0f;

        Rigidbody boundTarget;

        void Start()
        {
            cam = GetComponent<Camera>();
            fov = 62f;
        }

        // The target changes when the player picks another car: re-bind and snap the camera behind it.
        void Bind()
        {
            boundTarget = target;
            if (target == null) return;
            car = target.GetComponent<DriftCarController>();
            if (car != null) car.OnImpact += (impulse, point) =>
            {
                if (impulse > 2500f) shake = Mathf.Max(shake, Mathf.Clamp01(impulse / 14000f));
            };
            travelDir = target.transform.forward;
            initialised = false;
        }

        public void NextMode() => mode = (Mode)(((int)mode + 1) % System.Enum.GetValues(typeof(Mode)).Length);
        public void ToggleNearFar() => mode = mode == Mode.ChaseNear ? Mode.ChaseFar : Mode.ChaseNear;
        public void Punch() => punch = 0.3f;
        /// After a teleport: jump straight behind the car instead of sweeping across the map.
        public void Snap() { initialised = false; pullD = 99f; }

        /// Starts a لقطة: one real second at a third speed, the camera low and swung wide on the slide.
        public void Laqta()
        {
            if (Comfort || laqtaT > 0f) return;
            laqtaT = 1.15f; laqtaCd = 22f;
            OnLaqta?.Invoke();
        }

        /// The camera's allowed distance from the car's roof: pulled in at once when something is in the way,
        /// eased back out after. Thin things (lamp posts, palm trunks, signs) never pull it in.
        float Clear(Vector3 pivot, Vector3 toCam, float minD, float dt)
        {
            float want = toCam.magnitude;
            if (Physics.SphereCast(pivot, 0.3f, toCam.normalized, out var hit, want, 1, QueryTriggerInteraction.Ignore)
                && hit.rigidbody == null && !Thin(hit.collider))
                want = Mathf.Max(minD, hit.distance - 0.1f);
            if (!initialised || pullD > 98f) pullD = want;
            pullD = Mathf.Lerp(pullD, want, 1f - Mathf.Exp(-(want < pullD ? 30f : 3.5f) * dt));
            return Mathf.Min(pullD, toCam.magnitude);
        }

        static bool Thin(Collider c)
        {
            var e = c.bounds.extents;
            return e.x < 0.7f && e.z < 0.7f;
        }

        void LateUpdate()
        {
            if (target != boundTarget) Bind();
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            Transform t = target.transform;
            Vector3 up = Vector3.up;
            Vector3 fwd = Vector3.ProjectOnPlane(t.forward, up).normalized;
            Vector3 v = target.linearVelocity;
            float kmh = v.magnitude * 3.6f;
            float speedT = Mathf.InverseLerp(40f, 180f, kmh);

            Vector3 flatV = Vector3.ProjectOnPlane(v, up);
            Vector3 travel = flatV.magnitude > 3f && Vector3.Dot(flatV, fwd) > -0.2f ? flatV.normalized : fwd;
            travelDir = Vector3.Slerp(travelDir, travel, 1f - Mathf.Exp(-4f * dt));

            float driftAbs = Mathf.Abs(car.DriftAngle);
            float baseFov;

            if (mode == Mode.ChaseNear || mode == Mode.ChaseFar)
            {
                bool far = mode == Mode.ChaseFar;
                float swing = Mathf.Clamp01(driftAbs / 40f);
                // Look along the direction of travel more than the nose: you see the car's side in a slide.
                Vector3 lookDir = Vector3.Slerp(fwd, travelDir, 0.35f + swing * 0.4f).normalized;
                float dist = (far ? 8f : 5.5f) + speedT * 0.8f + (driftAbs > 60f ? 0.5f : 0f);
                float height = far ? 2.4f : 1.6f;
                Vector3 desired = t.position - lookDir * dist + up * height;

                if (laqtaT > 0f)
                {
                    // لقطة: down low on the outside of the slide, swinging round
                    float side = -Mathf.Sign(car.DriftAngle == 0f ? 1f : car.DriftAngle);
                    Vector3 rgt = Vector3.Cross(up, travelDir).normalized;
                    desired = t.position - travelDir * 3.2f + rgt * side * 4.2f + up * 0.55f;
                }
                if (!initialised) { pos = desired; pullD = 99f; }
                pos = Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-(laqtaT > 0f ? 4f : 9f) * dt));
                // Never sink below the road.
                if (pos.y < t.position.y + 0.45f) pos.y = t.position.y + 0.45f;

                // Don't go through walls: pull in along the line from the car's roof to the camera, smoothly.
                Vector3 pivot = t.position + up * 1.2f;
                Vector3 toCam = pos - pivot;
                Vector3 shown = pivot + toCam.normalized * Clear(pivot, toCam, 0.8f, dt);
                initialised = true;

                transform.position = shown;
                Vector3 look = t.position + up * (laqtaT > 0f ? 0.6f : 0.9f) + fwd * (laqtaT > 0f ? 0.4f : 1.2f);
                transform.rotation = Quaternion.LookRotation(look - shown, up);
                baseFov = far ? Mathf.Lerp(58f, 72f, speedT) : Mathf.Lerp(62f, 78f, speedT);
            }
            else if (mode == Mode.Low)
            {
                float swing = Mathf.Clamp01(driftAbs / 35f);
                Vector3 lookDir = Vector3.Slerp(fwd, travelDir, 0.5f + swing * 0.45f).normalized;
                float dist = 6.2f + speedT * 1.2f;
                Vector3 desired = t.position - lookDir * dist + up * 0.85f;
                if (!initialised) { pos = desired; pullD = 99f; }
                pos = Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-5.5f * dt));      // lags a little, like a following camera car
                if (pos.y < t.position.y + 0.45f) pos.y = t.position.y + 0.45f;
                Vector3 pivot = t.position + up * 0.9f, toCam = pos - pivot;
                Vector3 shown = pivot + toCam.normalized * Clear(pivot, toCam, 0.8f, dt);
                initialised = true;
                transform.position = shown;
                transform.rotation = Quaternion.LookRotation(t.position + up * 0.55f + travelDir * 0.8f - shown, up);
                baseFov = Mathf.Lerp(58f, 70f, speedT);
            }
            else if (mode == Mode.Side)
            {
                // run alongside on the outside of the slide (the side the tail swings to), slightly behind
                if (driftAbs > 12f) sideSign = Mathf.Lerp(sideSign, -Mathf.Sign(car.DriftAngle), 1f - Mathf.Exp(-1.5f * dt));
                Vector3 right = Vector3.Cross(up, travelDir).normalized;
                Vector3 desired = t.position + right * (7.5f * Mathf.Sign(sideSign == 0f ? 1f : sideSign)) - travelDir * 2.5f + up * 1.1f;
                if (!initialised) { pos = desired; pullD = 99f; }
                pos = Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-4f * dt));
                Vector3 pivot = t.position + up * 1f, toCam = pos - pivot;
                Vector3 shown = pivot + toCam.normalized * Clear(pivot, toCam, 1.2f, dt);
                initialised = true;
                transform.position = shown;
                transform.rotation = Quaternion.LookRotation(t.position + up * 0.6f - shown, up);
                baseFov = 55f;
            }
            else if (mode == Mode.Bumper)
            {
                transform.SetPositionAndRotation(t.TransformPoint(new Vector3(0f, 0.55f, 2.5f)), t.rotation);
                baseFov = 75f;
                initialised = false;
            }
            else
            {
                transform.SetPositionAndRotation(t.TransformPoint(new Vector3(-0.35f, 1.16f, 0.1f)),
                    t.rotation * Quaternion.Euler(0f, car.SteerAngle * 0.15f, 0f));
                baseFov = 68f;
                initialised = false;
            }

            // لقطة trigger: a big angle held at speed, at most every 22 s
            laqtaCd -= dt;
            if (LaqtaEnabled && !PreviewHooks.Active && (mode == Mode.ChaseNear || mode == Mode.ChaseFar) && driftAbs > 40f && kmh > 45f && Time.timeScale > 0.99f) bigDriftT += dt; else bigDriftT = 0f;
            if (bigDriftT > 1.2f && laqtaCd <= 0f) Laqta();

            // Near-miss punch-in with a touch of slow motion; the لقطة at a third speed, easing back
            if (punch > 0f && Comfort) punch = 0f;
            float wantScale = 1f;
            if (laqtaT > 0f)
            {
                laqtaT -= dt;
                wantScale = laqtaT > 0.25f ? 0.33f : Mathf.Lerp(1f, 0.33f, laqtaT / 0.25f);
                baseFov = Mathf.Lerp(baseFov, 54f, 0.7f);
            }
            else if (punch > 0f)
            {
                punch -= dt;
                baseFov = Mathf.Lerp(baseFov, 50f, 0.75f);
                wantScale = 0.85f;
            }
            if (wantScale < 1f) { if (Time.timeScale > 0f) { Time.timeScale = wantScale; ownsScale = true; } }
            else if (ownsScale) { if (Time.timeScale > 0f) Time.timeScale = 1f; ownsScale = false; }
            if (Time.timeScale > 0f && Time.timeScale < 0.999f && laqtaT <= 0f && punch <= 0f)
            {
                slowFor += dt;
                if (slowFor > 3f) { Time.timeScale = 1f; slowFor = 0f; }   // something set slow motion and was gone before putting it back
            }
            else slowFor = 0f;

            if (Comfort) baseFov = Mathf.Lerp(62f, baseFov, 0.4f);
            fov = Mathf.Lerp(fov, baseFov, 1f - Mathf.Exp(-6f * dt));
            cam.fieldOfView = fov;

            if (Comfort) shake = 0f;
            if (shake > 0.001f)
            {
                // a smooth, quickly settling kick (noise, not random jumps every frame)
                float n = Time.unscaledTime * 18f;
                Vector3 kick = new Vector3(Mathf.PerlinNoise(n, 0.37f) - 0.5f, Mathf.PerlinNoise(0.71f, n) - 0.5f, 0f) * 2f;
                transform.position += transform.rotation * kick * shake * 0.16f;
                shake = Mathf.MoveTowards(shake, 0f, dt * 3.5f);
            }
        }
    }
}

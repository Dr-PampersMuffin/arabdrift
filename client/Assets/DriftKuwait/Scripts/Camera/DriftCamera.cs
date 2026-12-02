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

                if (!initialised) { pos = desired; initialised = true; }
                pos = Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-9f * dt));
                // Never sink below the road.
                if (pos.y < t.position.y + 0.6f) pos.y = t.position.y + 0.6f;

                // Don't go through walls: pull in along the line from the car's roof to the camera.
                Vector3 pivot = t.position + up * 1.2f;
                Vector3 toCam = pos - pivot;
                Vector3 shown = pos;
                if (Physics.SphereCast(pivot, 0.3f, toCam.normalized, out var wallHit, toCam.magnitude, 1, QueryTriggerInteraction.Ignore)
                    && wallHit.rigidbody == null)
                    shown = pivot + toCam.normalized * Mathf.Max(0.8f, wallHit.distance - 0.1f);

                transform.position = shown;
                Vector3 look = t.position + up * 0.9f + fwd * 1.2f;
                transform.rotation = Quaternion.LookRotation(look - shown, up);
                baseFov = far ? Mathf.Lerp(58f, 72f, speedT) : Mathf.Lerp(62f, 78f, speedT);
            }
            else if (mode == Mode.Low)
            {
                float swing = Mathf.Clamp01(driftAbs / 35f);
                Vector3 lookDir = Vector3.Slerp(fwd, travelDir, 0.5f + swing * 0.45f).normalized;
                float dist = 6.2f + speedT * 1.2f;
                Vector3 desired = t.position - lookDir * dist + up * 0.85f;
                if (!initialised) { pos = desired; initialised = true; }
                pos = Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-5.5f * dt));      // lags a little, like a following camera car
                if (pos.y < t.position.y + 0.45f) pos.y = t.position.y + 0.45f;
                Vector3 pivot = t.position + up * 0.9f, toCam = pos - pivot, shown = pos;
                if (Physics.SphereCast(pivot, 0.3f, toCam.normalized, out var hitL, toCam.magnitude, 1, QueryTriggerInteraction.Ignore) && hitL.rigidbody == null)
                    shown = pivot + toCam.normalized * Mathf.Max(0.8f, hitL.distance - 0.1f);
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
                if (!initialised) { pos = desired; initialised = true; }
                pos = Vector3.Lerp(pos, desired, 1f - Mathf.Exp(-4f * dt));
                Vector3 pivot = t.position + up * 1f, toCam = pos - pivot, shown = pos;
                if (Physics.SphereCast(pivot, 0.3f, toCam.normalized, out var hitS, toCam.magnitude, 1, QueryTriggerInteraction.Ignore) && hitS.rigidbody == null)
                    shown = pivot + toCam.normalized * Mathf.Max(1.2f, hitS.distance - 0.1f);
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

            // Near-miss punch-in with a touch of slow motion
            if (punch > 0f && Comfort) punch = 0f;
            if (punch > 0f)
            {
                punch -= dt;
                baseFov = Mathf.Lerp(baseFov, 50f, 0.75f);
                Time.timeScale = 0.85f;
            }
            else if (Time.timeScale < 1f) Time.timeScale = 1f;

            if (Comfort) baseFov = Mathf.Lerp(62f, baseFov, 0.4f);
            fov = Mathf.Lerp(fov, baseFov, 1f - Mathf.Exp(-6f * dt));
            cam.fieldOfView = fov;

            if (Comfort) shake = 0f;
            if (shake > 0.001f)
            {
                transform.position += Random.insideUnitSphere * shake * 0.18f;
                shake = Mathf.MoveTowards(shake, 0f, dt * 3.5f);
            }
        }
    }
}

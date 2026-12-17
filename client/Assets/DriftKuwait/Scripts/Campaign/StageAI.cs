using UnityEngine;

namespace DriftKuwait
{
    /// Every other car on a stage: rivals in a race or a tandem, his men chasing you, the convoy you intercept, the
    /// stranded car that follows you out. Drives the stage's road with the same car physics as yours: aims at a point
    /// ahead on the centre line (in its own lane), brakes for the bends, slides a little. A chaser closes in and,
    /// if aggressive, steers into you; a follower holds station behind you. Shot tyres or a slam stop it.
    public class StageAI : MonoBehaviour
    {
        public enum Mode { Race, Chase, Convoy, Follow, Lead }

        public Mode mode;
        public DriftCarController car;
        public CarInput input;
        public StagePack pack;
        public DriftCarController player;
        public float lane, skill = 1f, cruise = 95f;
        public bool aggressive, police;
        public bool Disabled { get; private set; }
        public int lap;
        public float Along { get; private set; }
        public float Progress => lap * pack.Length + Along;   // metres driven along the road from the start
        public float hitPoints = 2f;
        public float followGap = 14f;
        public bool rubberBand = true;
        public float lockSpeed = -1f;   // a tandem pass: the pace the lead car holds (km/h), -1 off
        public System.Action<StageAI> OnDisabled;

        int hint = -1;
        float lastAlong, stuckT, ramT;
        AudioSource loop, siren;

        public static StageAI Spawn(string id, StagePack pack, float along, float lane, Mode mode, DriftCarController player)
        {
            var w = StageWorld.Current;
            Vector3 pos = w != null ? w.OnRoad(along, lane) + Vector3.up * 0.6f : pack.PointAt(along);
            var rot = Quaternion.LookRotation(pack.DirAt(along));
            var go = CarFactory.Build(id, pos, rot);
            if (go == null) return null;
            go.name = "StageAI_" + id;
            foreach (var c in go.GetComponents<MonoBehaviour>()) if (c is EngineAudio || c is TyreAudio) Destroy(c);
            var ai = go.AddComponent<StageAI>();
            ai.car = go.GetComponent<DriftCarController>();
            ai.input = go.GetComponent<CarInput>();
            ai.input.ai = true;
            ai.car.gameplayPower = 1.45f;
            ai.car.counterSteerAssist = 1f;
            ai.pack = pack; ai.lane = lane; ai.mode = mode; ai.player = player;
            ai.Along = ai.lastAlong = along;
            ai.hint = -1;
            ai.pack.Project(pos, ref ai.hint, out _);
            ai.Voice(id);
            return ai;
        }

        /// One looping sound per AI car (cheaper than a full engine): his men's SUVs and trucks, a rival's own engine.
        void Voice(string id)
        {
            string key = id == "tr_suv" ? "Q8/V04_armoured_suv_engine_loop" : id == "tr_pickup" || id == "tr_safari" ? "Q8/V04_truck_diesel_engine_loop"
                       : id == "dawriya" ? "Q8/V02_police_car_engine_loop" : null;
            if (key == null)
            {
                var set = CarCatalog.Get(id).engineSet;
                string nm = EngineAudio.RecordedName(set);
                if (nm != null)
                {
                    int code = nm == "Sahm" ? 1 : nm == "Jamuh" ? 2 : nm == "Zafir" ? 3 : nm == "Barq" ? 4 : 5;
                    string rpm = nm == "Sahm" || nm == "Barq" ? "6800" : nm == "Jamuh" ? "5800" : nm == "Zafir" ? "7200" : "4000";
                    key = $"Q8/C0{code}_engine_{nm}_high_onload_{rpm}rpm_loop";
                }
            }
            var clip = key != null ? Sfx.Clip(key) : null;
            if (clip == null) return;
            loop = gameObject.AddComponent<AudioSource>();
            loop.clip = clip; loop.loop = true; loop.spatialBlend = 1f; loop.minDistance = 6f; loop.maxDistance = 160f; loop.dopplerLevel = 0.5f;
            loop.volume = 0.55f * Sfx.SfxVolume; loop.time = Random.Range(0f, clip.length * 0.9f);
            loop.Play();
        }

        public void Siren()
        {
            if (siren != null) return;
            police = true;
            siren = gameObject.AddComponent<AudioSource>();
            siren.clip = Sfx.Clip("siren_dawriya"); siren.loop = true; siren.spatialBlend = 1f; siren.minDistance = 8f; siren.maxDistance = 240f; siren.dopplerLevel = 0.6f;
            siren.volume = 0.75f * Sfx.SfxVolume;
            if (siren.clip != null) siren.Play();
        }

        void Update()
        {
            if (car == null || pack == null) return;
            float dt = Time.deltaTime;
            if (loop != null) loop.pitch = Mathf.Lerp(0.62f, 1.08f, Mathf.Clamp01(car.SpeedKmh / 160f)) * (Disabled ? 0.6f : 1f);
            if (Disabled)
            {
                input.aiThrottle = 0f; input.aiBrake = 1f; input.aiHandbrake = true; input.aiSteer = 0f;
                return;
            }

            float a = pack.Project(transform.position, ref hint, out float lat);
            if (pack.closedLoop)
            {
                if (a < lastAlong - pack.Length * 0.5f) lap++;
                else if (a > lastAlong + pack.Length * 0.5f) lap--;
            }
            lastAlong = a; Along = a;
            float kmh = car.SpeedKmh; if (float.IsNaN(kmh)) kmh = 0f;

            // where to aim
            float look = 9f + kmh * 0.16f;
            pack.Locate(a + look, out var aim, out var fwd);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 target = aim + right * lane;
            float want = CornerSpeed(a) * skill;

            Vector3 pp = player != null ? player.transform.position : transform.position;
            float toPlayer = Vector3.Distance(pp, transform.position);
            int ph = -1; float pAlong = player != null ? pack.Project(pp, ref ph, out _) : a;
            float gap = Gap(a, pAlong);   // metres I am ahead of the player along the road (negative: behind)

            switch (mode)
            {
                case Mode.Race:
                    if (rubberBand && player != null) { if (gap > 80f) want *= 0.86f; else if (gap < -80f) want *= 1.14f; }
                    if (aggressive && player != null && toPlayer < 14f && Mathf.Abs(gap) < 8f && ramT <= 0f) { target = pp; ramT = 2.5f; }   // lean on you in a pack
                    break;
                case Mode.Chase:
                    // catch up fast, then close in; aggressive ones put the nose into your rear quarter
                    if (gap < -25f) want = Mathf.Max(want, 210f);
                    else if (player != null)
                    {
                        want = Mathf.Max(want, player.SpeedKmh + 15f);
                        if (toPlayer < 35f) target = pp + player.Body.linearVelocity * 0.25f + (aggressive ? Vector3.zero : -player.transform.forward * 4f);
                    }
                    break;
                case Mode.Convoy:
                    want = Mathf.Min(want, cruise);
                    if (player != null && gap < 35f && gap > -10f) want = Mathf.Min(want * 1.25f, cruise * 1.35f);   // you are on them: they push on
                    break;
                case Mode.Follow:
                    if (player != null)
                    {
                        target = pp - player.transform.forward * followGap;
                        float d = Vector3.Distance(transform.position, target);
                        want = Mathf.Clamp(player.SpeedKmh + (d - 4f) * 3f, 0f, 120f);
                        if (toPlayer < followGap * 0.6f) want = 0f;
                    }
                    break;
                case Mode.Lead:
                    // a tandem lead: a steady, readable pace round the course
                    want = lockSpeed > 0f ? Mathf.Min(want, lockSpeed) : want;
                    break;
            }
            ramT -= dt;

            Vector3 to = target - transform.position; to.y = 0f;
            float ang = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            input.aiSteer = Mathf.Clamp(ang / 24f, -1f, 1f);
            bool tooFast = kmh > want + 5f;
            input.aiThrottle = tooFast ? 0f : (Mathf.Abs(ang) > 70f ? 0.5f : 1f);
            input.aiBrake = kmh > want + 18f ? 0.7f : 0f;
            input.aiHandbrake = Mathf.Abs(ang) > 38f && kmh > 70f;

            // stuck against something: back onto the road a little further on
            if (kmh < 3f && (mode != Mode.Follow || toPlayer > followGap * 1.5f)) stuckT += dt; else stuckT = 0f;
            if (stuckT > 3f || Vector3.Dot(transform.up, Vector3.up) < 0.3f || Mathf.Abs(lat) > 60f)
            {
                stuckT = 0f;
                var w = StageWorld.Current;
                if (w != null)
                {
                    float back = mode == Mode.Chase ? -30f : 6f;
                    Vector3 p = w.OnRoad(a + back, lane) + Vector3.up * 0.6f;
                    if (player == null || Vector3.Distance(p, pp) > 10f)
                    {
                        car.Body.linearVelocity = Vector3.zero; car.Body.angularVelocity = Vector3.zero;
                        transform.SetPositionAndRotation(p, Quaternion.LookRotation(pack.DirAt(a + back)));
                        Physics.SyncTransforms();
                    }
                }
            }
        }

        /// metres 'a' is ahead of 'b' along the road (a loop wraps to the short way round)
        float Gap(float a, float b)
        {
            float g = a - b;
            if (pack.closedLoop)
            {
                float L = pack.Length;
                if (g > L * 0.5f) g -= L; else if (g < -L * 0.5f) g += L;
            }
            return g;
        }

        float CornerSpeed(float a)
        {
            pack.Locate(a + 4f, out _, out var d0);
            pack.Locate(a + 40f, out _, out var d1);
            pack.Locate(a + 70f, out _, out var d2);
            float bend = Mathf.Max(Vector3.Angle(d0, d1), Vector3.Angle(d0, d2) * 0.8f);
            return Mathf.Lerp(185f, 62f, Mathf.InverseLerp(6f, 75f, bend));
        }

        /// A hit (a shot tyre, a slam): after enough of them the car spins out and stops for good.
        public bool Hit(float dmg, Vector3 from)
        {
            if (Disabled) return false;
            hitPoints -= dmg;
            if (hitPoints > 0f) return false;
            Disabled = true;
            var rb = car.Body;
            rb.AddTorque(Vector3.up * Random.Range(-1f, 1f) * rb.mass * 9f, ForceMode.Impulse);
            var push = transform.position - from; push.y = 0f;
            rb.AddForce(push.normalized * rb.mass * 3f, ForceMode.Impulse);
            if (siren != null) siren.Stop();
            OnDisabled?.Invoke(this);
            return true;
        }
    }
}

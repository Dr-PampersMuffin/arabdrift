using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Plays one campaign stage: the story scene and the mission card, the countdown, then each phase in turn
    /// (a stakeout, a gunfight, a chase ...) until one fails or the last is won; then the stars, the reward, the story
    /// after, and the results. Also keeps the player's place on the road, the water and the sea, and the clean-up.
    public class StageRunner : MonoBehaviour
    {
        public static StageRunner Current { get; private set; }

        public Campaign.Stage def;
        public StagePack pack;
        public StageWorld world;
        public DriftCarController car;
        public DriveHUD hud;
        public DriftScorer scorer;
        public DriftCamera cam;
        public Camera worldCam;
        public GameFlow flow;
        public ActionPad pad;

        // the player on the road
        public float Along { get; private set; }
        public float Lateral { get; private set; }
        public int Lap { get; private set; }
        public float Progress => Lap * pack.Length + Along;
        int hint = -1;
        float lastAlong;

        public float health = 100f;
        public int phaseIndex;
        public StagePhase phase;
        public string failWhy;
        public long stageScore = -1;
        public long[] stageStars;
        public bool running;
        readonly List<Object> owned = new List<Object>();
        float drownT;

        void Awake() { Current = this; }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            phase?.End();
            foreach (var o in owned) if (o != null) Destroy(o is Component c ? c.gameObject : o);
            if (pad != null) Destroy(pad.gameObject);
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            DriftCamera.HeldSlow = false;
            if (cam != null) cam.enabled = true;
        }

        /// Cleaned up with the stage (enemy cars, beacons, the helicopter).
        public T Own<T>(T o) where T : Object { if (o != null) owned.Add(o); return o; }

        public float L => pack.Length;
        public float From(Campaign.Phase p) => pack.closedLoop ? 0f : p.from * L;
        public float To(Campaign.Phase p) => pack.closedLoop ? L * Mathf.Max(1, p.laps) : Mathf.Max(p.to, p.from + 0.05f) * L - 12f;

        IEnumerator Start()
        {
            pad = ActionPad.Build();
            car.Body.isKinematic = true;
            hud.MissionTitle = def.titleAr;
            hud.MissionSub = def.placeAr + " · " + def.verbAr;
            hud.MissionTime = "";
            Track(true);
            if (!PreviewHooks.Active)
            {
                if (def.before != null && def.before.Length > 0)
                {
                    bool seen = false;
                    StoryScene.Play(def.before, () => seen = true);
                    while (!seen) yield return null;
                }
                bool go = false;
                StageCard.Show(def, () => go = true);
                while (!go) yield return null;
            }
            Sfx.Music(def.music);
            // now the engine: the car's own starter, then its idle
            var ea = car.GetComponent<EngineAudio>();
            if (ea != null) ea.Muted = false;
            var cs = CarCatalog.Get(def.Car);
            string rn = cs != null ? EngineAudio.RecordedName(cs.engineSet) : null;
            Sfx.Play(rn != null ? "Q8/C09_starter_crank_start_" + rn : "shaheen_start", 0.9f);
            var first = def.phases[0].kind;
            bool parked = first == Campaign.Kind.Stakeout || first == Campaign.Kind.Shootout || first == Campaign.Kind.Ghost || first == Campaign.Kind.Heist;
            if (!parked && !PreviewHooks.Active)
            {
                foreach (var n in new[] { "٣", "٢", "١" })
                {
                    hud.Pop(n, UIKit.Cream);
                    Sfx.Play("Q8/U04_countdown_beep", 1f);
                    yield return new WaitForSeconds(0.8f);
                }
                hud.Pop("يلّا!", UIKit.Gold);
                Sfx.Play("Q8/U04_countdown_go", 1f);
            }
            car.Body.isKinematic = false;
            running = true;

            for (phaseIndex = 0; phaseIndex < def.phases.Length; phaseIndex++)
            {
                var spec = def.phases[phaseIndex];
                phase = StagePhase.Make(spec, this);
                hud.MissionSub = spec.goalAr ?? def.verbAr;
                if (phaseIndex > 0) Sfx.Play("Q8/U05_objective_complete", 0.8f);
                phase.Begin();
                Debug.Log($"[Stage] {def.n} phase {phaseIndex} {spec.kind} begins");
                var r = StagePhase.Result.Running;
                while (r == StagePhase.Result.Running)
                {
                    yield return null;
                    r = phase.Tick(Time.deltaTime);
                    if (SkipPhase) { SkipPhase = false; r = StagePhase.Result.Won; }   // the preview tour walks every phase
                }
                phase.End();
                Debug.Log($"[Stage] {def.n} phase {phaseIndex} {spec.kind} {r} score {phase.score} {phase.failAr}");
                if (spec.stars != null) { stageScore = phase.score; stageStars = spec.stars; }
                if (r == StagePhase.Result.Failed)
                {
                    failWhy = phase.failAr;
                    yield return Finish(false);
                    yield break;
                }
            }
            phase = null;
            yield return Finish(true);
        }

        /// Set by the preview tour: the current phase counts as won and the next one begins.
        public static bool SkipPhase;

        Transform roadArrow;
        float wrongWayT, lostT;

        /// The way on: an arrow over the car pointing down the road, wherever the phase has no guide of its own,
        /// and a warning when you are driving the wrong way or have left the road.
        void Guide()
        {
            var k = phase != null && running ? def.phases[phaseIndex].kind : Campaign.Kind.Stakeout;
            bool own = k == Campaign.Kind.Navigation || k == Campaign.Kind.Rescue || k == Campaign.Kind.Photo
                || k == Campaign.Kind.Stakeout || k == Campaign.Kind.Shootout || k == Campaign.Kind.Ghost || k == Campaign.Kind.Choice || k == Campaign.Kind.Roundabout;
            if (roadArrow == null)
            {
                roadArrow = FreeRoam.MakeGuideArrow(new Color(0.98f, 0.78f, 0.2f, 0.85f), "DK_RoadArrow");
                roadArrow.SetParent(transform, true);
            }
            bool show = !own && !car.Body.isKinematic;
            roadArrow.gameObject.SetActive(show);
            if (!show) { wrongWayT = 0f; return; }
            Vector3 p = car.transform.position;
            float off = Mathf.Abs(Lateral) - pack.width * 0.5f;
            Vector3 target = off > 6f ? pack.PointAt(Along + 8f) : pack.PointAt(Along + 35f);
            Vector3 to = target - p; to.y = 0f;
            roadArrow.position = p + Vector3.up * 3.1f;
            if (to.sqrMagnitude > 0.1f) roadArrow.rotation = Quaternion.LookRotation(to.normalized);
            // the wrong way, or lost off the road: say so
            bool wrong = Vector3.Dot(car.transform.forward, pack.DirAt(Along)) < -0.4f && car.SpeedKmh > 15f;
            wrongWayT = wrong ? wrongWayT + Time.deltaTime : 0f;
            if (wrongWayT > 1.2f) { hud.Callout("الاتجاه غلط! لف ورا", new Color(1f, 0.45f, 0.35f)); wrongWayT = -2.5f; }
            // on a tarmac stage the race is on the road: wander far off it and you are put back
            if (pack.IsTarmac && off > 22f) { lostT += Time.deltaTime; if (lostT > 1.5f && lostT - Time.deltaTime <= 1.5f) hud.Callout("ارجع للطريق!", new Color(1f, 0.6f, 0.3f)); }
            else lostT = 0f;
            if (lostT > 5f) { Debug.Log($"[Stage] {def.n} off the road: along {Along:F0} lateral {Lateral:F1} at {car.transform.position} phase {(phase != null ? phase.GetType().Name : "-")}, put back"); lostT = 0f; world.PutOnRoad(car); }   // PutOnRoad says so itself
        }

        void Update()
        {
            if (car == null || pack == null) return;
            Track(false);
            Guide();
            // water: a ford drags at the wheels, the sea swallows the car and puts it back on the road
            if (world != null && world.waterLevel > 0f)
            {
                float depth = world.waterLevel - car.transform.position.y;
                if (depth > 0.05f)
                {
                    var rb = car.Body;
                    float k = Mathf.Clamp01(depth / 0.8f) * 1.6f;
                    var v = rb.linearVelocity; v.x *= 1f - k * Time.deltaTime; v.z *= 1f - k * Time.deltaTime;
                    rb.linearVelocity = v;
                    if (Random.value < Time.deltaTime * car.SpeedKmh * 0.08f) Sfx.Play(Random.value < 0.5f ? "wx_splash_a" : "wx_splash_b", 0.6f);
                }
                if (depth > 1.1f) { drownT += Time.deltaTime; if (drownT > 0.8f) { drownT = 0f; world.PutOnRoad(car); Sfx.Play("Q8/U05_objective_failed", 0.6f); } }
                else drownT = 0f;
            }
        }

        void Track(bool reset)
        {
            float a = pack.Project(car.transform.position, ref hint, out float lat);
            if (reset) { lastAlong = a; Lap = 0; }
            if (pack.closedLoop)
            {
                if (a < lastAlong - L * 0.5f) Lap++;
                else if (a > lastAlong + L * 0.5f) Lap--;
            }
            lastAlong = a; Along = a; Lateral = lat;
        }

        public int StarsFor(long score, long[] stars)
        {
            if (stars == null || stars.Length < 3) return 1;
            int s = 0;
            for (int i = 0; i < 3; i++) if (score >= stars[i]) s = i + 1;
            return Mathf.Max(1, s);
        }

        IEnumerator Finish(bool won)
        {
            running = false;
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            DriftCamera.HeldSlow = false;
            if (cam != null) cam.enabled = true;
            pad.AimMode = false; pad.Crosshair(false); pad.Tint(new Color(0, 0, 0, 0));
            foreach (var b in pad.buttons) b.Show(false);
            hud.ShowDriveControls(true);
            int stars = 0, gained = 0; long reward = 0;
            if (won)
            {
                stars = StarsFor(stageScore < 0 ? 1 : stageScore, stageStars);
                gained = Campaign.Record(def.n, stars);
                reward = gained > 0 ? def.cash * gained / 3 : def.cash / 10;   // new stars pay a third of the purse each; a replay pays a little
                Wallet.Add(reward, 15 * Mathf.Max(1, gained));
                Season.AddXp(200 + 150 * gained);
                Sfx.Play("Q8/M12_sting_win", 1f);
                hud.Pop("فزت!", UIKit.Gold);
            }
            else
            {
                Sfx.Play("Q8/M12_sting_lose", 1f);
                hud.Pop("خسرت", new Color(1f, 0.45f, 0.35f));
            }
            Debug.Log($"[Stage] {def.n} {(won ? "won" : "lost")} stars {stars} reward {reward} why {failWhy}");
            yield return new WaitForSecondsRealtime(PreviewHooks.Active ? 0.3f : 1.6f);
            if (won && def.after != null && def.after.Length > 0 && !PreviewHooks.Active)
            {
                bool seen = false;
                StoryScene.Play(def.after, () => seen = true);
                while (!seen) yield return null;
            }
            StageResults.Show(this, won, stars, reward, failWhy);
        }

        // ------------------------------------------------------------------ the camera, for the parked phases

        /// Takes the camera off the car (stakeout lens, gunfight, photo) and puts it back after.
        public void HoldCamera(bool hold)
        {
            if (cam == null) return;
            cam.enabled = !hold;
            if (!hold) { cam.Snap(); if (worldCam != null) worldCam.fieldOfView = 62f; }
        }

        public void Look(Vector3 from, Vector3 at, float fov, float lerp = 1f)
        {
            if (worldCam == null) return;
            var t = worldCam.transform;
            var rot = Quaternion.LookRotation(at - from);
            t.position = Vector3.Lerp(t.position, from, lerp);
            t.rotation = Quaternion.Slerp(t.rotation, rot, lerp);
            worldCam.fieldOfView = Mathf.Lerp(worldCam.fieldOfView, fov, lerp);
        }

        /// The thing closest to a tap on screen, among some world points (within 'px' pixels); -1 if none.
        public int Pick(Vector2 tap, IList<Vector3> pts, float px = 110f)
        {
            if (worldCam == null) return -1;
            int best = -1; float bd = px * Screen.height / 1080f;
            for (int i = 0; i < pts.Count; i++)
            {
                var s = worldCam.WorldToScreenPoint(pts[i]);
                if (s.z < 0f) continue;
                float d = Vector2.Distance(tap, new Vector2(s.x, s.y));
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public void Stop(bool hard = true)
        {
            var rb = car.Body;
            if (hard) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            CarInput.TouchThrottle = 0f;
        }

        /// The player's car is hit (a burst from a gunman, a ram): health, a shake, the sound of metal or glass.
        public void Damage(float amount, Vector3 from)
        {
            health = Mathf.Max(0f, health - amount);
            cam?.Punch();
            Sfx.PlayAt(Random.value < 0.25f ? "Q8/A03_bullet_hit_glass" : "Q8/A03_bullet_hit_metal", car.transform.position + Vector3.up, 0.8f, 60f);
            if (Random.value < 0.5f) Sfx.Play("Q8/A04_bullet_whiz_by", 0.6f);
            pad.Flash(new Color(0.8f, 0.1f, 0.05f, 0.25f));
        }
    }
}

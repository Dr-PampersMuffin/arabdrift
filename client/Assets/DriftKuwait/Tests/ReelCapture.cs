using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DriftKuwait.Preview
{
    /// Real game footage for social reels: frame-by-frame vertical video (1080 x 1920, 30 fps, fixed game time per frame
    /// so a slow CI renderer still gives smooth motion), no HUD, from cinematic cameras. Runs only when the file
    /// ci/reel_only exists (then the normal preview test skips itself). Frames go to previews/reel/<clip>/; the
    /// workflow turns each clip into an mp4.
    public class ReelCapture
    {
        public static bool On => File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/reel_only")));
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../previews/reel"));
        const int W = 1080, H = 1920, FPS = 24;   // cinematic rate: fewer frames for the slow CI renderer
        public static string CarId = "abusitta";   // سكاي لاين
        /// ci/reel_only may hold "clips: c_police e_hunt_cabin ..." to film only those; with no list, all of them.
        static bool Want(string clip)
        {
            string s = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/reel_only")));
            int k = s.IndexOf("clips:");
            return k < 0 || s.IndexOf(clip, k) >= 0;
        }
        /// each clip gets at most 30 min of CI time; past that it keeps the frames it has and the next clip starts
        readonly System.Collections.Generic.Dictionary<string, float> began = new System.Collections.Generic.Dictionary<string, float>();
        bool Over(string clip) => began.TryGetValue(clip, out var t0) && Time.realtimeSinceStartup - t0 > 1800f;

        Camera rc;
        RenderTexture rt;
        Texture2D tex;

        [UnityTest, Timeout(9600000)]
        public IEnumerator CaptureReel()
        {
            if (!On || CineCapture.On) yield break;   // a cinematic run films with CineCapture instead
            if (Stage1Film.On) yield break;   // a gameplay-film run films stage 1 instead
            LogAssert.ignoreFailingMessages = true;   // a footage run: a stray engine warning must not stop the camera
            PreviewHooks.Active = true;
            if (GameFlow.I == null) GameBootstrap.Boot();
            yield return new WaitForSeconds(1f);
            GameFlow.I.StartDrive(CarId, false);
            yield return new WaitForSeconds(3f);
            var car = Object.FindAnyObjectByType<DriftCarController>();
            Assert.IsNotNull(car, "no car");
            car.counterSteerAssist = 1f;
            var hud = Object.FindAnyObjectByType<DriveHUD>();
            if (hud != null) { var hc = hud.GetComponent<Canvas>(); if (hc != null) hc.enabled = false; }   // clean shots

            rc = new GameObject("ReelCam").AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) { rc.CopyFrom(main); }
            rc.fieldOfView = 62f; rc.nearClipPlane = 0.08f; rc.farClipPlane = 2500f;
            rc.enabled = false;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            rc.allowMSAA = false;
            tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            Time.captureFramerate = FPS;
            var rb = car.Body;
            rb.interpolation = RigidbodyInterpolation.None;   // placed by hand each frame: draw it where we put it
            if (main != null) { main.cullingMask = 0; main.clearFlags = CameraClearFlags.SolidColor; }   // only the reel camera draws

            // ---- 1. the Skyline drifting round the dallah roundabout, smoke and marks
            if (Want("a_roundabout"))
            {
                const float R = 22f, kmh = 58f, drift = 38f;
                float v = kmh / 3.6f, w = v / R, a = 0f;
                CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0.6f;
                for (int i = 0; i < 120; i++)   // 2 s warm-up (smoke builds), then 3 s filmed
                {
                    a += w / FPS;
                    Vector3 pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R;
                    Vector3 tan = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    pos.y = car.transform.position.y;
                    { var q = Quaternion.LookRotation(Quaternion.Euler(0f, -drift, 0f) * tan); rb.position = pos; rb.rotation = q; car.transform.SetPositionAndRotation(pos, q); }
                    rb.linearVelocity = tan * v; rb.angularVelocity = Vector3.down * w;
                    Vector3 outw = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float k = Mathf.Clamp01((i - 48) / 72f);
                    Vector3 eye = Vector3.Lerp(pos + outw * 6.5f - tan * 4.5f + Vector3.up * 1.1f, pos + outw * 9f + tan * 5f + Vector3.up * 2.4f, k);
                    rc.transform.position = eye; rc.transform.LookAt(pos + Vector3.up * 0.7f);
                    yield return Frame("a_roundabout", i - 48);
                }
            }
            // ---- 2. from the crowd's corner: the car sweeps past, the dallah behind
            if (Want("b_crowd"))
            {
                const float R = 22f, kmh = 60f, drift = 40f;
                float v = kmh / 3.6f, w = v / R, a = 3.6f;
                for (int i = 0; i < 60; i++)
                {
                    a += w / FPS;
                    Vector3 pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R; pos.y = car.transform.position.y;
                    Vector3 tan = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    { var q = Quaternion.LookRotation(Quaternion.Euler(0f, -drift, 0f) * tan); rb.position = pos; rb.rotation = q; car.transform.SetPositionAndRotation(pos, q); }
                    rb.linearVelocity = tan * v; rb.angularVelocity = Vector3.down * w;
                    rc.transform.position = new Vector3(-31f, 1.75f, -31f);
                    rc.transform.rotation = Quaternion.Slerp(rc.transform.rotation, Quaternion.LookRotation(pos + Vector3.up * 0.8f - rc.transform.position), i == 0 ? 1f : 0.35f);
                    rc.fieldOfView = 48f;
                    yield return Frame("b_crowd", i);
                }
                rc.fieldOfView = 62f;
            }
            // ---- 5. the hunt in the Safari: inside the cabin (driver and shooter), then from outside, shooting a flock
            if (Want("e_hunt_cabin") || Want("f_hunt_outside"))
            {
                var da = Object.FindAnyObjectByType<DesertActivities>();
                if (da == null) { da = new GameObject("DK_Desert").AddComponent<DesertActivities>(); da.car = car; da.hud = hud; da.scorer = car.GetComponent<DriftScorer>(); yield return null; }
                var hunt = da.GetComponent<Hunt>();
                if (hunt == null) { hunt = da.gameObject.AddComponent<Hunt>(); hunt.car = car; hunt.hud = hud; yield return null; }
                Hunt.CabinView = true;
                hunt.StartHunt();
                var hcan = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var cv in hcan) if (cv.name == "DK_Hunt") cv.enabled = false;   // clean footage
                var hc = Camera.main;
                for (int i = 0; i < 192; i++)
                {
                    if (Over("e_hunt_cabin") && i < 96) i = 96;
                    if (Over("f_hunt_outside")) break;
                    if (i == 0 || i == 80) hunt.SpawnFlock(10, false);
                    if (i == 120) hunt.SpawnGroundFlock(10, 45f);
                    if (i == 96) Hunt.CabinView = false;
                    // aim at the nearest bird in view and fire every 0.5 s
                    if (i > 16 && i % 12 == 0 && hc != null)
                    {
                        Transform best = null; float bd = 1e9f;
                        foreach (var bt in hunt.Alive) { if (bt == null) continue; var vp = hc.WorldToViewportPoint(bt.position); if (vp.z > 5f && vp.z < Hunt.Range - 5f && vp.x > 0.1f && vp.x < 0.9f && vp.y > 0.3f && vp.y < 0.85f && vp.z < bd) { bd = vp.z; best = bt; } }
                        if (best != null) { var v = hc.WorldToViewportPoint(best.position); hunt.sight = new Vector2(v.x, v.y); hunt.Fire(); }
                    }
                    // film through the hunt's own camera, vertically
                    if (hc != null) { rc.transform.SetPositionAndRotation(hc.transform.position, hc.transform.rotation); rc.fieldOfView = Hunt.CabinView ? 78f : 66f; }
                    yield return Frame(Hunt.CabinView ? "e_hunt_cabin" : "f_hunt_outside", Hunt.CabinView ? i : i - 96);
                }
                hunt.Leave();
            }

            // ---- 3. police chase up the avenue: patrols and lights behind, camera ahead looking back
            {
                var pu = Object.FindAnyObjectByType<Pursuit>();
                if (pu != null && Want("c_police"))
                {
                    pu.Cleanup(); pu.allowHeat = false; pu.difficulty = 2; pu.roadblocks = false; pu.startHeat = 3;
                    rb.position = new Vector3(-3f, 0.6f, -380f); rb.rotation = Quaternion.identity;
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -380f), Quaternion.identity); Physics.SyncTransforms();
                    pu.ForceStart();
                    for (int i = 0; i < 168; i++)   // 3 s for the patrols to close in, then 4 s filmed
                    {
                        if (Over("c_police")) break;
                        if (car.transform.position.z > 300f) { car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -380f), Quaternion.identity); Physics.SyncTransforms(); }
                        car.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(i * 0.05f) * 6f, 0f);
                        rb.linearVelocity = car.transform.forward * 31f; rb.angularVelocity = Vector3.zero;
                        for (int p = 0; p < pu.PatrolCount; p++)
                        {
                            var po = pu.PatrolObject(p);
                            if (po == null) continue;
                            float back = Vector3.Dot(car.transform.position - po.transform.position, Vector3.forward);
                            // keep each patrol close behind, placed through its rigidbody (a transform move alone is undone by physics)
                            var prb = po.GetComponent<Rigidbody>();
                            if (back > 28f || back < 5f)
                            {
                                Vector3 at = car.transform.position - Vector3.forward * (9f + p * 6f) + Vector3.right * (p % 2 == 0 ? 2.2f : -2.2f);
                                if (prb != null) { prb.interpolation = RigidbodyInterpolation.None; prb.position = at; prb.rotation = Quaternion.identity; }
                                po.transform.SetPositionAndRotation(at, Quaternion.identity);
                            }
                            if (prb != null) prb.linearVelocity = Vector3.forward * 31f;
                        }
                        Vector3 c = car.transform.position;
                        float k = Mathf.Clamp01((i - 72) / 96f);
                        rc.transform.position = c + new Vector3(Mathf.Lerp(2.4f, -1.6f, k), Mathf.Lerp(0.9f, 1.6f, k), Mathf.Lerp(9f, 6f, k));
                        rc.transform.LookAt(c - Vector3.forward * 7f + Vector3.up * 0.5f);
                        yield return Frame("c_police", i - 72);
                    }
                    pu.Cleanup();
                }
            }
            // ---- 4. night: a real (physics) slide down the avenue, low chase camera
            if (PreviewHooks.SetNight != null && Want("d_night"))
            {
                car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -390f), Quaternion.identity); Physics.SyncTransforms();
                rb.linearVelocity = car.transform.forward * 18f;
                PreviewHooks.SetNight(true);
                CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false;
                for (int i = 0; i < 120; i++)
                {
                    if (Over("d_night")) break;
                    if (i == 24) { CarInput.TouchSteer = 0.9f; CarInput.TouchHandbrake = true; }
                    if (i == 34) { CarInput.TouchHandbrake = false; CarInput.TouchSteer = -0.2f; }
                    Vector3 c = car.transform.position, f = rb.linearVelocity.sqrMagnitude > 1f ? rb.linearVelocity.normalized : car.transform.forward;
                    var want = c - f * 6.5f + Vector3.up * 1.5f + Vector3.Cross(Vector3.up, f) * 1.5f;
                    rc.transform.position = i == 0 ? want : Vector3.Lerp(rc.transform.position, want, 0.25f);
                    rc.transform.LookAt(c + Vector3.up * 0.6f + f * 2f);
                    yield return Frame("d_night", i - 24);
                }
                PreviewHooks.SetNight(false);
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            }

            Time.captureFramerate = 0;
            Object.Destroy(rc.gameObject); rt.Release();
            Debug.Log("[Reel] done");
        }

        /// Waits one frame and saves it (frames before 0 are run but not saved: warm-up).
        IEnumerator Frame(string clip, int n)
        {
            yield return null;
            if (n < 0) yield break;
            if (!began.ContainsKey(clip)) began[clip] = Time.realtimeSinceStartup;
            if (n % 24 == 0)
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type != LightType.Directional) l.shadows = LightShadows.None;
            if (n % 24 == 0)   // no mission beacon pillars in the footage
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.name.StartsWith("Beacon") || (r.transform.parent != null && r.transform.parent.name.StartsWith("Beacon"))) r.enabled = false;
            rc.farClipPlane = 900f;
            float f0 = Time.realtimeSinceStartup;
            var dir = Path.Combine(Dir, clip);
            Directory.CreateDirectory(dir);
            rc.targetTexture = rt; rc.aspect = (float)W / H;
            rc.Render();
            rc.targetTexture = null;
            var old = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(dir, n.ToString("0000") + ".jpg"), tex.EncodeToJPG(90));
            if (n % 24 == 0 || n < 3) Debug.Log($"[Reel] {clip} frame {n}  t={Time.realtimeSinceStartup:F0}s  this frame {Time.realtimeSinceStartup - f0:F1}s");
        }
    }
}

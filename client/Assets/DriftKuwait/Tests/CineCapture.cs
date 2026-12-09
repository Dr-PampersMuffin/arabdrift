using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DriftKuwait.Preview
{
    /// Trailer footage: movie-style camera work on real game scenes. 1080 x 1920 at 30 fps with a fixed game step per
    /// frame (exactly two physics steps each), so nothing judders; slow motion is real game time slowed (Time.timeScale),
    /// so smoke, sparks and birds slow down too. Post FX on: ACES, bloom, motion blur, depth of field, SMAA.
    /// Runs when ci/reel_only holds the word "cine". Frames go to previews/reel/<shot>/ with an fps file.
    public class CineCapture
    {
        static string Flag => Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/reel_only"));
        public static bool On => File.Exists(Flag) && File.ReadAllText(Flag).Contains("cine");
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../previews/reel"));
        const int W = 1080, H = 1920, FPS = 30;

        Camera rc; RenderTexture rt; Texture2D tex;
        DriftCarController car; Rigidbody rb;
        DepthOfField dof;
        float speed = 1f;          // game-time scale: 1 real time, 0.25 four times slower
        float carLift;             // car pivot height above the road
        /// ci/reel_only may say "clips: a_low g_hero ..." to film only those shots
        static bool Want(string shot) { string f = File.ReadAllText(Flag); int k = f.IndexOf("clips:"); return k < 0 || f.IndexOf(shot, k) >= 0; }
        readonly System.Collections.Generic.Dictionary<string, float> began = new System.Collections.Generic.Dictionary<string, float>();
        bool Late(string shot) => began.TryGetValue(shot, out var t0) && Time.realtimeSinceStartup - t0 > 1500f;   // 25 min per shot at most

        [UnityTest, Timeout(9600000)]
        public IEnumerator CaptureCine()
        {
            if (!On) yield break;
            LogAssert.ignoreFailingMessages = true;
            PreviewHooks.Active = true;
            if (GameFlow.I == null) GameBootstrap.Boot();
            yield return new WaitForSeconds(1f);
            GameFlow.I.StartDrive(ReelCapture.CarId, false);
            yield return new WaitForSeconds(3f);
            car = Object.FindAnyObjectByType<DriftCarController>();
            Assert.IsNotNull(car, "no car");
            rb = car.Body;
            rb.interpolation = RigidbodyInterpolation.None;
            carLift = car.transform.position.y - Ground(car.transform.position.x, car.transform.position.z);
            var hud = Object.FindAnyObjectByType<DriveHUD>();
            if (hud != null) { var hc = hud.GetComponent<Canvas>(); if (hc != null) hc.enabled = false; }

            // the film camera: post FX on, SMAA (no MSAA: manual renders into a texture)
            rc = new GameObject("CineCam").AddComponent<Camera>();
            var main = Camera.main;
            if (main != null) rc.CopyFrom(main);
            rc.enabled = false; rc.allowMSAA = false; rc.allowHDR = true;
            rc.nearClipPlane = 0.05f; rc.farClipPlane = 900f;   // the long avenue view past 900 m made frames take minutes
            var data = rc.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) urp.msaaSampleCount = 1;
            if (main != null) { main.cullingMask = 0; main.clearFlags = CameraClearFlags.SolidColor; }
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            var vol = new GameObject("CineFX").AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 50f;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            vol.sharedProfile = prof;
            dof = prof.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian); dof.gaussianMaxRadius.Override(1.1f); dof.highQualitySampling.Override(true);
            var vig = prof.Add<Vignette>(true); vig.intensity.Override(0.32f); vig.smoothness.Override(0.5f);

            Time.captureFramerate = FPS;
            Atmosphere.Apply(Atmosphere.Day);
            CarInput.TouchThrottle = 1f;

            // ================= the avenue, golden hour: manji weave at a camera on the road =================
            Debug.Log($"[Reel] section the avenue  t={Time.realtimeSinceStartup:F0}s");
            {
                float z = -352f, tau = 0f; const float v = 27f, x0 = -3f, A = 1.7f, Om = 1.25f;
                Vector3 cam0 = new Vector3(-0.6f, 0f, -300f); cam0.y = Ground(cam0.x, cam0.z) + 0.2f;
                void Drive()
                {
                    tau += Step; z += v * Step;
                    float x = x0 + A * Mathf.Sin(Om * tau), vx = A * Om * Mathf.Cos(Om * tau);
                    var vel = new Vector3(vx, 0f, v);
                    var q = Quaternion.LookRotation(Quaternion.Euler(0f, 26f * Mathf.Cos(Om * tau), 0f) * vel.normalized);
                    var p = new Vector3(x, Ground(x, z) + carLift, z);
                    rb.position = p; rb.rotation = q; car.transform.SetPositionAndRotation(p, q);
                    rb.linearVelocity = vel; rb.angularVelocity = Vector3.zero;
                }
                for (int i = 0; i < 20; i++) { SetSpeed(1f); Drive(); yield return Frame("_", -10, null); }
                // 5. ground level: the car snakes straight at the lens, everything slows as it passes, then it is gone
                for (int i = -2; i < 120 && Want("a_low") && !Late("a_low"); i++)
                {
                    float d = Mathf.Abs(car.transform.position.z - cam0.z);
                    SetSpeed(Mathf.Lerp(0.18f, 1f, Smooth(Mathf.Clamp01((d - 2f) / 16f))));
                    Drive();
                    if (car.transform.position.z > cam0.z + 26f) break;
                    yield return Frame("a_low", i, () => Aim(cam0 + Vector3.forward * 0.6f * i / FPS, car.transform.position + Vector3.up * 0.45f, 64f, 0.5f));
                }
                // 6. hero: a long broadside slide to a stop, low three-quarter camera pushing in
                z = -262f; tau = 0f;
                float zEnd = z + 30f, slide = 0f;
                Vector3 hero0 = new Vector3(x0 + 5.5f, 0f, zEnd + 6.5f); hero0.y = Ground(hero0.x, hero0.z) + 0.35f;
                for (int i = -2; i < 150 && Want("g_hero") && !Late("g_hero"); i++)
                {
                    float k = Mathf.Clamp01(slide / 2.6f);
                    SetSpeed(k < 0.95f ? 0.42f : Mathf.Lerp(0.42f, 1f, (k - 0.95f) / 0.05f));
                    slide += Step;
                    float vz = Mathf.Lerp(23f, 0f, Smooth(k));
                    z = Mathf.Min(zEnd, z + vz * Step);
                    var p = new Vector3(x0, Ground(x0, z) + carLift, z);
                    var q = Quaternion.Euler(0f, Mathf.Lerp(12f, 82f, Smooth(Mathf.Clamp01(k * 1.3f))), 0f);
                    rb.position = p; rb.rotation = q; car.transform.SetPositionAndRotation(p, q);
                    rb.linearVelocity = new Vector3(0f, 0f, vz); rb.angularVelocity = Vector3.zero;
                    CarInput.TouchThrottle = k < 0.8f ? 1f : 0f;
                    float push = Smooth(Mathf.Clamp01(i / 149f));
                    yield return Frame("g_hero", i, () => Aim(Vector3.Lerp(hero0, hero0 + (car.transform.position - hero0).normalized * 2.2f, push), car.transform.position + Vector3.up * 0.55f, 46f, 0.6f));
                }
            }

            // ================= night: the police on your tail =================
            Debug.Log($"[Reel] section night: the police  t={Time.realtimeSinceStartup:F0}s");
            {
                var pu = Object.FindAnyObjectByType<Pursuit>();
                if (pu != null && Want("f_police"))
                {
                    Atmosphere.Apply(Atmosphere.Preset.Night);
                    pu.Cleanup(); pu.allowHeat = false; pu.difficulty = 2; pu.roadblocks = false; pu.startHeat = 3;
                    float z = -380f, tau = 0f; const float v = 31f;
                    void Drive()
                    {
                        tau += Step; z += v * Step;
                        float x = -3f + 0.8f * Mathf.Sin(tau * 1.6f) + (tau > 2.4f ? Mathf.Min(3.2f, (tau - 2.4f) * 4f) : 0f);
                        var p = new Vector3(x, Ground(x, z) + carLift, z);
                        var q = Quaternion.Euler(0f, 7f * Mathf.Cos(tau * 1.6f) + (tau > 2.4f && tau < 3.2f ? 9f : 0f), 0f);
                        rb.position = p; rb.rotation = q; car.transform.SetPositionAndRotation(p, q);
                        rb.linearVelocity = q * Vector3.forward * v; rb.angularVelocity = Vector3.zero;
                    }
                    void Patrols()
                    {
                        var c = car.transform.position;
                        for (int p = 0; p < pu.PatrolCount; p++)
                        {
                            var po = pu.PatrolObject(p); if (po == null) continue;
                            Vector3 at = new Vector3(-3f + (p % 2 == 0 ? 2.3f : -2.3f) + 0.6f * Mathf.Sin(tau * 1.3f + p), 0f, c.z - 9f - p * 7f);
                            at.y = Ground(at.x, at.z) + carLift;
                            var prb = po.GetComponent<Rigidbody>();
                            if (prb != null) { prb.interpolation = RigidbodyInterpolation.None; prb.position = at; prb.rotation = Quaternion.identity; prb.linearVelocity = Vector3.forward * v; prb.angularVelocity = Vector3.zero; }
                            po.transform.SetPositionAndRotation(at, Quaternion.identity);
                        }
                    }
                    pu.ForceStart();
                    for (int i = 0; i < 70; i++) { SetSpeed(1f); Drive(); yield return Frame("_", -10, Patrols); }
                    // 7. a low camera racing backwards in front: the Skyline closes in, cuts out and blows past in slow motion
                    tau = 0f;
                    Vector3 camOff = new Vector3(0.4f, 0f, 11f);
                    for (int i = -2; i < 130 && Want("f_police") && !Late("f_police"); i++)
                    {
                        float gap = camOff.z;
                        SetSpeed(gap < 4.5f && gap > -6f ? 0.3f : 1f);
                        Drive();
                        camOff.z -= 3.2f * Step;   // the car gains on the camera
                        Vector3 cpos = new Vector3(-3f + camOff.x, 0f, car.transform.position.z + camOff.z);
                        cpos.y = Ground(cpos.x, cpos.z) + 0.45f;
                        if (camOff.z < -9f) break;
                        yield return Frame("f_police", i, () => { Patrols(); Aim(new Vector3(cpos.x, cpos.y, car.transform.position.z + camOff.z), car.transform.position + Vector3.up * 0.5f + Vector3.back * 2f, 58f, 0.55f); });
                    }
                    pu.Cleanup();
                    Atmosphere.Apply(Atmosphere.Day);
                }
            }

            // ================= the Safari hunt: drone alongside, a flock overhead =================
            Debug.Log($"[Reel] section the Safari hunt  t={Time.realtimeSinceStartup:F0}s");
            if (Want("g_hunt") || Want("h_hunt_pass"))
            {
                var da = Object.FindAnyObjectByType<DesertActivities>();
                if (da == null) { da = new GameObject("DK_Desert").AddComponent<DesertActivities>(); da.car = car; da.hud = hud; da.scorer = car.GetComponent<DriftScorer>(); yield return null; }
                var hunt = da.GetComponent<Hunt>();
                if (hunt == null) { hunt = da.gameObject.AddComponent<Hunt>(); hunt.car = car; hunt.hud = hud; yield return null; }
                Hunt.CabinView = false;
                hunt.StartHunt();
                foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.name == "DK_Hunt") cv.enabled = false;
                var hc = Camera.main;
                Vector3 vel = Vector3.zero, look = Vector3.zero, eye = Vector3.zero;
                int slow = 0;
                for (int i = -24; i < 230 && !Late("g_hunt") && !Late("h_hunt_pass"); i++)
                {
                    var T = hunt.Truck;
                    if (T == null) break;
                    if (i == -24 || i == 70 || i == 150) hunt.SpawnFlock(12, false);
                    if (i > 10 && i % 10 == 0 && hc != null)
                    {
                        Transform best = null; float bd = 1e9f;
                        foreach (var bt in hunt.Alive) { if (bt == null) continue; var vp = hc.WorldToViewportPoint(bt.position); if (vp.z > 5f && vp.z < Hunt.Range - 5f && vp.x > 0.1f && vp.x < 0.9f && vp.y > 0.3f && vp.y < 0.85f && vp.z < bd) { bd = vp.z; best = bt; } }
                        if (best != null) { var vv = hc.WorldToViewportPoint(best.position); hunt.sight = new Vector2(vv.x, vv.y); if (hunt.Fire() > 0) slow = 22; }
                    }
                    SetSpeed(slow > 0 ? Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(slow / 8f)) : 1f);
                    if (slow > 0) slow--;
                    bool pass = i >= 160;
                    if (i == 160) eye = T.position + T.forward * 24f + T.right * 3.6f;
                    yield return Frame(pass ? "h_hunt_pass" : "g_hunt", pass ? i - 160 : i, () =>
                    {
                        var t = hunt.Truck; if (t == null) return;
                        if (!pass)
                        {
                            Vector3 want = t.position + t.right * 7.5f + Vector3.up * 3.4f - t.forward * 1.5f;
                            Vector3 lookWant = t.position + t.forward * 10f + Vector3.up * 5f;
                            if (i <= -24 + 1) { eye = want; look = lookWant; vel = Vector3.zero; }
                            eye = Vector3.SmoothDamp(eye, want, ref vel, 0.45f, Mathf.Infinity, 1f / FPS);
                            look = Vector3.Lerp(look, lookWant, 0.12f);
                            Aim(eye, look, 54f);
                        }
                        else
                        {
                            var g = new Vector3(eye.x, Ground(eye.x, eye.z) + 0.3f, eye.z);
                            Aim(g, t.position + Vector3.up * 1.1f, 50f, 0.5f);
                        }
                    });
                }
                hunt.Leave();
            }

            // ================= roundabout: one long drift round the dallah, filmed four ways =================
            Debug.Log($"[Reel] section roundabout: one long  t={Time.realtimeSinceStartup:F0}s");
            if (Want("b_orbit") || Want("c_aerial") || Want("d_wheel"))
            {
                const float R = 22f, v = 60f / 3.6f, drift = 40f;
                float a = 0f;
                Vector3 Pos(float ang) { var p = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * R; p.y = Ground(p.x, p.z) + carLift; return p; }
                Vector3 Tan(float ang) => new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                void Drive()
                {
                    a += v / R * Step;
                    Vector3 p = Pos(a), t = Tan(a);
                    var q = Quaternion.LookRotation(Quaternion.Euler(0f, -drift, 0f) * t);
                    rb.position = p; rb.rotation = q; car.transform.SetPositionAndRotation(p, q);
                    rb.linearVelocity = t * v; rb.angularVelocity = Vector3.down * (v / R);
                }
                // warm-up: smoke and a full ring of tyre marks
                for (int i = 0; i < 150; i++) { SetSpeed(1f); Drive(); yield return Frame("_", -10, null); }

                // 1. orbit: slow motion, the camera circles the sliding car at bumper height
                for (int i = -2; i < 110 && Want("b_orbit") && !Late("b_orbit"); i++)
                {
                    float k = Mathf.Clamp01(i / 109f);
                    SetSpeed(i < 70 ? 0.28f : Mathf.Lerp(0.28f, 1f, Smooth((i - 70) / 39f)));
                    Drive();
                    float phi = Mathf.Lerp(55f, 175f, Smooth(k)), rad = Mathf.Lerp(8.2f, 9.4f, k), h = Mathf.Lerp(0.7f, 1.3f, k);
                    yield return Frame("b_orbit", i, () =>
                    {
                        var c = car.transform.position;
                        var dir = Quaternion.Euler(0f, phi, 0f) * car.transform.forward;
                        Aim(c + dir * rad + Vector3.up * h, c + Vector3.up * 0.55f, 52f);
                    });
                }
                // 2. aerial crane: high over the roundabout, sinking and turning, the black ring of marks below
                for (int i = -2; i < 80 && Want("c_aerial") && !Late("c_aerial"); i++)
                {
                    float k = Mathf.Clamp01(i / 79f);
                    SetSpeed(1f); Drive();
                    yield return Frame("c_aerial", i, () =>
                    {
                        var c = car.transform.position;
                        float yaw = Mathf.Lerp(-20f, 25f, k);
                        Vector3 eye = c + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, -9f) + Vector3.up * Mathf.Lerp(24f, 12f, Smooth(k));
                        Aim(eye, Vector3.Lerp(Vector3.zero, c, 0.8f), 56f);
                    });
                }
                // 3. wheel cam: rigid to the car, low by the flank, the rear tyre burning in very slow motion
                for (int i = -2; i < 70 && Want("d_wheel") && !Late("d_wheel"); i++)
                {
                    float k = Mathf.Clamp01(i / 69f);
                    SetSpeed(0.2f); Drive();
                    yield return Frame("d_wheel", i, () =>
                    {
                        var T = car.transform;
                        Aim(T.TransformPoint(new Vector3(3.8f, 0.5f, Mathf.Lerp(2.6f, 1.2f, k))), T.TransformPoint(new Vector3(0.2f, 0.4f, -1.2f)), 50f);
                    });
                }
                // 4. crowd-side long lens: the car sweeps past the dallah, real speed
                for (int i = -2; i < 60 && Want("e_longlens") && !Late("e_longlens"); i++)
                {
                    SetSpeed(Mathf.Lerp(1f, 0.45f, Smooth(Mathf.Clamp01(i / 59f)))); Drive();
                    yield return Frame("e_longlens", i, () =>
                    {
                        Vector3 eye = new Vector3(-31f, Ground(-31f, -31f) + 1.6f, -31f);
                        Aim(eye, car.transform.position + Vector3.up * 0.7f, 30f, 0.25f);
                    });
                }
            }

            SetSpeed(1f); Time.fixedDeltaTime = 0.02f;
            Time.captureFramerate = 0;
            Object.Destroy(rc.gameObject); rt.Release();
            Debug.Log("[Reel] cine done");
        }

        // ---------------------------------------------------------------- helpers
        float Step => speed / FPS;   // game seconds per frame
        void SetSpeed(float s) { speed = Mathf.Clamp(s, 0.05f, 1f); Time.timeScale = speed; Time.fixedDeltaTime = speed / (FPS * 2f); }   // always two physics steps a frame
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// Road height under (x, z): the highest static collider (cars ignored).
        float Ground(float x, float z)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(new Vector3(x, 80f, z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider.attachedRigidbody == null && h.point.y > best) best = h.point.y;
            return float.IsNegativeInfinity(best) ? 0f : best;
        }

        /// Points the film camera; focus (depth of field) on the target, the far background soft.
        void Aim(Vector3 eye, Vector3 target, float fov, float focusSoft = 1f)
        {
            rc.transform.position = eye;
            rc.transform.rotation = Quaternion.LookRotation(target - eye);
            rc.fieldOfView = fov;
            float d = Vector3.Distance(eye, target);
            dof.gaussianStart.Override(d + 4f + 10f * (1f - focusSoft));
            dof.gaussianEnd.Override(d + 30f + 40f * (1f - focusSoft));
        }

        /// One frame: waits for the game step, runs the camera rig (after physics, so camera and car agree), then films.
        /// n < 0 renders without saving (motion blur settles after a cut); n <= -10 skips rendering.
        IEnumerator Frame(string shot, int n, Action rig)
        {
            yield return null;
            rig?.Invoke();
            if (n <= -10) yield break;
            if (n % 30 == 0 || n == -2)
            {
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type != LightType.Directional) l.shadows = LightShadows.None;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.name.StartsWith("Beacon") || (r.transform.parent != null && r.transform.parent.name.StartsWith("Beacon"))) r.enabled = false;
            }
            if (!began.ContainsKey(shot)) began[shot] = Time.realtimeSinceStartup;
            float f0 = Time.realtimeSinceStartup;
            rc.targetTexture = rt; rc.aspect = (float)W / H;
            rc.Render();
            rc.targetTexture = null;
            if (n < 0) yield break;
            var dir = Path.Combine(Dir, shot);
            Directory.CreateDirectory(dir);
            if (n == 0) File.WriteAllText(Path.Combine(dir, "fps"), FPS.ToString());
            var old = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(dir, n.ToString("0000") + ".jpg"), tex.EncodeToJPG(94));
            if (n % 10 == 0 || n < 2) Debug.Log($"[Reel] {shot} frame {n}  speed {speed:F2}  t={Time.realtimeSinceStartup:F0}s  render {Time.realtimeSinceStartup - f0:F1}s");
        }
    }
}

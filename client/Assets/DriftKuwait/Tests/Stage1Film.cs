using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DriftKuwait.Preview
{
    /// A gameplay video of stage 1 (scenes 1 to 3: the start grid, the corniche S-curves, the roundabout) for Dr Z
    /// to judge before any TestFlight: the real game camera and HUD, 1280 x 720 at 30 fps of fixed game time, driven
    /// by a simple drift bot (a target point ahead on the road, a weave and a handbrake kick on the straight, a
    /// circle round the island). Runs when ci/reel_only holds the word "film"; frames go to previews/reel/s1_gameplay.
    public class Stage1Film
    {
        static string Flag => Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/reel_only"));
        public static bool On => File.Exists(Flag) && File.ReadAllText(Flag).Contains("film");
        static bool Hud => File.ReadAllText(Flag).Contains("hud");
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../previews/reel/s1_gameplay"));
        const int W = 960, H = 540, FPS = 30, MaxFrames = 2400;

        [UnityTest, Timeout(9000000)]
        public IEnumerator FilmStage1()
        {
            if (!On) yield break;
            LogAssert.ignoreFailingMessages = true;
            PreviewHooks.Active = true;   // no story panels, card or countdown: straight into the drive
            if (GameFlow.I == null) { GameBootstrap.Boot(); yield return new WaitForSecondsRealtime(1f); }
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, "fps"), FPS.ToString());
            GameFlow.I.StartStage(1);
            float wait = 0f;
            while ((StageRunner.Current == null || !StageRunner.Current.running) && wait < 90f) { wait += Time.unscaledDeltaTime; yield return null; }
            var r = StageRunner.Current;
            Assert.IsNotNull(r, "stage 1 did not start");
            r.car.counterSteerAssist = 1f;
            float smoke = GameSettings.Smoke;
            GameSettings.Smoke = 0.15f;   // the build machine draws smoke in software: thinner smoke keeps it from crawling

            var cam = Camera.main;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            // the way the reel films (fast on the build machine): our own camera copies the game camera each frame and
            // draws alone, no MSAA, no point-light shadows, 900 m far plane; the game camera itself draws nothing
            fc = new GameObject("FilmCam").AddComponent<Camera>();
            fc.CopyFrom(cam); fc.enabled = false; fc.allowMSAA = false;
            mask = cam.cullingMask; flags = cam.clearFlags;
            Time.captureFramerate = FPS;
            float kick = 0f; int lastSide = 0; int frame = 0;
            float t0 = Time.realtimeSinceStartup;
            while (frame < MaxFrames && StageRunner.Current == r && r.running)
            {
                Drive(r, ref kick, ref lastSide);
                yield return null;
                if (Time.realtimeSinceStartup - t0 > 7800f) { Debug.Log("[Film] out of CI time"); break; }
                cam = Camera.main;
                if (cam == null) continue;
                Follow(cam, frame);
                float ft = Time.realtimeSinceStartup;
                Shot(fc, rt, tex, frame++);
                float took = Time.realtimeSinceStartup - ft;
                if (took > 15f) Debug.Log($"[Film] slow frame {frame}: {took:F0}s render, {Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length} particle systems, {r.car.SpeedKmh:F0} km/h angle {r.car.DriftAngle:F0}");
                if (frame % 30 == 0)
                    Debug.Log($"[Film] frame {frame} phase {r.phaseIndex} {(r.phase != null ? r.phase.GetType().Name : "-")} along {r.Along:F0} lat {r.Lateral:F1} {r.car.SpeedKmh:F0} km/h angle {r.car.DriftAngle:F0} x{(r.scorer != null ? r.scorer.Multiplier : 0)} total {(r.scorer != null ? r.scorer.Total : 0)} score {(r.phase != null ? r.phase.score : 0)} t={Time.realtimeSinceStartup - t0:F0}s");
            }
            CarInput.TouchSteer = 0f; CarInput.TouchThrottle = 0f; CarInput.TouchHandbrake = false;
            // a second and a half more: the results card, if the stage ended
            for (int i = 0; i < 45 && cam != null; i++) { yield return null; cam = Camera.main; if (cam != null) { Follow(cam, frame); Shot(fc, rt, tex, frame++); } }
            if (cam != null) { cam.cullingMask = mask; cam.clearFlags = flags; }
            Object.Destroy(fc.gameObject);
            Time.captureFramerate = 0;
            GameSettings.Smoke = smoke;
            Debug.Log($"[Film] done: {frame} frames, stage running {r != null && r.running}, phase {r?.phaseIndex}");
            rt.Release();
            PreviewHooks.Active = false;
        }

        static Camera fc;
        static int mask;
        static CameraClearFlags flags;

        static void Follow(Camera main, int n)
        {
            if (main.cullingMask != 0) { mask = main.cullingMask; flags = main.clearFlags; }
            main.cullingMask = 0; main.clearFlags = CameraClearFlags.SolidColor;
            fc.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            fc.fieldOfView = main.fieldOfView; fc.nearClipPlane = main.nearClipPlane; fc.farClipPlane = 900f;
            fc.cullingMask = mask; fc.clearFlags = flags; fc.backgroundColor = main.backgroundColor;
            fc.aspect = (float)W / H;
            if (n % 30 == 0)
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type != LightType.Directional) l.shadows = LightShadows.None;
        }

        static void Drive(StageRunner r, ref float kick, ref int lastSide)
        {
            var car = r.car;
            if (car == null || car.Body.isKinematic) return;
            Vector3 p = car.transform.position;
            float kmh = car.SpeedKmh;
            bool ring = r.phase is RoundaboutPhase;
            Vector3 target; float want;
            if (ring)
            {
                Vector3 rel = p - StageWorld.S1Ring; rel.y = 0f;
                float a = Mathf.Atan2(rel.z, rel.x) + 0.55f;   // anticlockwise, the way the road runs
                target = StageWorld.S1Ring + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (StageWorld.S1RingR - 2f);
                want = 52f;
            }
            else
            {
                float look = 14f + kmh * 0.22f;
                target = r.pack.PointAt(r.Along + look);
                if (r.Along < 290f)   // the straight: weave from side to side so the tail swings
                {
                    float s = Mathf.Sin(r.Along / 38f * Mathf.PI);
                    Vector3 f = r.pack.DirAt(r.Along + look), rr = Vector3.Cross(Vector3.up, f).normalized;
                    target += rr * s * 6.5f;
                    int side = s > 0f ? 1 : -1;
                    if (side != lastSide && kmh > 45f) { kick = 0.22f; lastSide = side; }
                }
                want = r.Along < 290f ? 78f : 64f;
            }
            Vector3 to = target - p; to.y = 0f;
            var v = car.Body.linearVelocity; v.y = 0f;
            Vector3 head = v.magnitude > 4f ? v.normalized : car.transform.forward;
            float err = Vector3.SignedAngle(head, to, Vector3.up);
            CarInput.TouchSteer = Mathf.Clamp(err / 22f, -1f, 1f);
            bool sliding = Mathf.Abs(car.DriftAngle) > 14f;
            CarInput.TouchThrottle = kmh < want ? 1f : sliding ? 0.75f : 0.25f;
            kick -= Time.deltaTime;
            CarInput.TouchHandbrake = kick > 0f;
            if (ring && Mathf.Abs(car.DriftAngle) < 10f && kmh > 40f && kick < -1.2f) kick = 0.3f;   // round the island: kick it back into a slide
        }

        static void Shot(Camera cam, RenderTexture rt, Texture2D tex, int n)
        {
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            // the HUD only on request ("film hud"): pulling the overlay canvases into the camera made every frame
            // take minutes on the build machine's software renderer
            var canvases = Hud ? Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None) : new Canvas[0];
            var modes = new RenderMode[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                if (canvases[i].isRootCanvas && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = cam;
                    canvases[i].planeDistance = cam.nearClipPlane + 0.05f;
                }
            }
            if (canvases.Length > 0) Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = prev;
            for (int i = 0; i < canvases.Length; i++) if (canvases[i] != null) canvases[i].renderMode = modes[i];
            var old = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(Dir, n.ToString("0000") + ".jpg"), tex.EncodeToJPG(92));
        }
    }
}

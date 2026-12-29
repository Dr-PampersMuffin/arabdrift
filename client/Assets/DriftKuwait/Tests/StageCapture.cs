using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;

namespace DriftKuwait.Preview
{
    /// The campaign tour: every one of the 36 stages built, its first phase run for a few seconds with a simple
    /// road-following autopilot, and three shots each (the start line, on the move, from the air). Errors and
    /// exceptions are counted per stage and listed at the end. ci/stages_only on the run branch runs this alone.
    public partial class PreviewCapture
    {
        static bool StagesOnly => File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/stages_only")));

        static readonly Dictionary<int, List<string>> stageErrors = new Dictionary<int, List<string>>();
        static int tourStage;

        static void OnStageLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (!stageErrors.TryGetValue(tourStage, out var l)) stageErrors[tourStage] = l = new List<string>();
            if (l.Count < 6) l.Add(type + ": " + msg + (type == LogType.Exception ? " @ " + (stack ?? "").Split('\n')[0] : ""));
        }

        /// Milliseconds per frame with each part of the stage switched off in turn, to find what is slow.
        static IEnumerator PerfProbe(int n)
        {
            IEnumerator Measure(string label)
            {
                yield return null;
                float t = Time.realtimeSinceStartup;
                for (int i = 0; i < 2; i++) yield return null;
                Debug.Log($"[StageTour] perf stage {n} {label}: {(Time.realtimeSinceStartup - t) * 1000f / 2f:F0} ms/frame");
            }
            yield return Measure("all");
            var w = StageWorld.Current;
            if (w == null) { Debug.Log("[StageTour] perf: no world"); yield break; }
            var ter = Object.FindAnyObjectByType<Terrain>();
            if (ter != null)
            {
                Debug.Log($"[StageTour] perf terrain instanced={ter.drawInstanced} pixelError={ter.heightmapPixelError} shadows={ter.shadowCastingMode} layers={ter.terrainData.terrainLayers.Length} mat={(ter.materialTemplate != null ? ter.materialTemplate.shader.name : "none")}");
                ter.drawInstanced = !ter.drawInstanced;
                yield return Measure("terrain instanced=" + ter.drawInstanced);
                ter.drawInstanced = !ter.drawInstanced;
                var sc = ter.shadowCastingMode;
                ter.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                yield return Measure("terrain shadows off");
                ter.shadowCastingMode = sc;
            }
            var parts = new List<GameObject>();
            foreach (Transform c in w.transform) parts.Add(c.gameObject);
            var groups = new Dictionary<string, List<GameObject>>();
            foreach (var g in parts)
            {
                string k = g.name.StartsWith("Props_") ? "Props" : g.name.StartsWith("Floodlight") ? "Floodlight" : g.name;
                if (!groups.TryGetValue(k, out var l)) groups[k] = l = new List<GameObject>();
                l.Add(g);
            }
            foreach (var kv in groups)
            {
                foreach (var g in kv.Value) g.SetActive(false);
                yield return Measure("without " + kv.Key + " x" + kv.Value.Count);
                foreach (var g in kv.Value) g.SetActive(true);
            }
            foreach (var nm in new[] { "DK_Weather", "DK_ActionPad", "DK_DriveHUD", "DK_Stage" })
            {
                var o = GameObject.Find(nm);
                if (o == null) continue;
                o.SetActive(false);
                yield return Measure("without " + nm);
                o.SetActive(true);
            }
            var r = StageRunner.Current;
            if (r != null && r.car != null)
            {
                r.car.gameObject.SetActive(false);
                yield return Measure("without car");
                r.car.gameObject.SetActive(true);
            }
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                bool pp = data != null && data.renderPostProcessing;
                if (data != null) { data.renderPostProcessing = false; yield return Measure("without postfx"); data.renderPostProcessing = pp; }
                float sd = QualitySettings.shadowDistance;
                var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                if (urp != null) { float d = urp.shadowDistance; urp.shadowDistance = 0f; yield return Measure("without shadows"); urp.shadowDistance = d; }
                cam.enabled = false;
                yield return Measure("camera off");
                cam.enabled = true;
            }
        }

        [UnityTest, Timeout(16800000)]
        public IEnumerator StageTour()
        {
            if (ReelCapture.On || CineCapture.On || M1Only) yield break;
            LogAssert.ignoreFailingMessages = true;   // count the errors, see every stage
            Directory.CreateDirectory(OutDir);
            Beat.Start();
            PreviewHooks.Active = true;
            if (GameFlow.I == null) { GameBootstrap.Boot(); yield return new WaitForSecondsRealtime(1f); }
            var flow = GameFlow.I;
            Application.logMessageReceived += OnStageLog;

            tourStage = 0;
            flow.ShowStages();
            yield return new WaitForSecondsRealtime(0.8f);
            Capture("st_00_select");
            StageCard.Show(Campaign.Get(1), null);
            yield return null;
            Capture("st_00_card");
            { var c = GameObject.Find("DK_StageCard"); if (c != null) Object.Destroy(c); }

            string mode = StagesOnly ? File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/stages_only"))).Trim() : "";
            if (mode.StartsWith("perf"))
            {
                foreach (int pn in new[] { 1, 5, 13 })
                {
                    flow.StartStage(pn);
                    int fr = 0;
                    float rt = Time.realtimeSinceStartup;
                    while ((StageRunner.Current == null || !StageRunner.Current.running) && fr < 30) { fr++; yield return null; }
                    Debug.Log($"[StageTour] perf stage {pn}: running={(StageRunner.Current != null && StageRunner.Current.running)} after {fr} frames, {Time.realtimeSinceStartup - rt:F1}s");
                    yield return PerfProbe(pn);
                    flow.ShowTitle();
                    yield return null;
                }
                Application.logMessageReceived -= OnStageLog;
                PreviewHooks.Active = false;
                yield break;
            }

            int firstStage = 1;   // "tour 16" starts the tour at stage 16
            var parts = mode.Split(' ');
            if (parts.Length > 1 && int.TryParse(parts[1], out int fs)) firstStage = Mathf.Clamp(fs, 1, Campaign.Stages.Count);
            int lastStage = Campaign.Stages.Count;   // "tour 13 24" runs 13 to 24
            if (parts.Length > 2 && int.TryParse(parts[2], out int ls)) lastStage = Mathf.Clamp(ls, firstStage, Campaign.Stages.Count);
            var stages = new List<int>();
            if (parts.Length > 1 && parts[1] == "list") { for (int q = 2; q < parts.Length; q++) if (int.TryParse(parts[q], out int sn)) stages.Add(sn); }   // "tour list 5 10 16"
            else for (int q = firstStage; q <= lastStage; q++) stages.Add(q);
            foreach (int n in stages)
            {
                tourStage = n;
                string tag = "st_" + n.ToString("00");
                float t0 = Time.realtimeSinceStartup;
                Debug.Log($"[StageTour] building stage {n}");
                flow.StartStage(n);
                float wait = 0f;
                while ((StageRunner.Current == null || !StageRunner.Current.running) && wait < 60f) { wait += Time.unscaledDeltaTime; yield return null; }
                var r = StageRunner.Current;
                if (r == null) { Debug.LogError($"[StageTour] stage {n} did not start"); continue; }
                Debug.Log($"[StageTour] stage {n} '{r.def.titleAr}' ready in {Time.realtimeSinceStartup - t0:F1}s, road {r.pack.Length:F0} m, first phase {r.def.phases[0].kind}");
                {
                    // the ground off the road must be solid: a ray from high above, 60 m beside the road's middle
                    r.pack.Locate(r.pack.Length * 0.5f, out var mp, out var mf);
                    Vector3 off = mp + Vector3.Cross(Vector3.up, mf).normalized * 60f;
                    var tc = Object.FindAnyObjectByType<TerrainCollider>();
                    bool hit = Physics.Raycast(off + Vector3.up * 300f, Vector3.down, out var gh, 900f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                    float want = StageWorld.Current.GroundY(off);
                    bool ok = tc != null && tc.enabled && hit && Mathf.Abs(gh.point.y - want) < 1.5f;
                    Debug.Log($"[Ground] {(ok ? "PASS" : "FAIL")} stage {n}: terrain collider {(tc != null)}, ray hit {(hit ? gh.collider.GetType().Name + " at " + gh.point.y.ToString("F1") : "nothing")}, ground {want:F1}");
                    // the road surface must be the road: rays down across the lane every 5 m; any that hit the terrain first
                    // mean the ground pokes through the ribbon there (wheels then alternate surfaces and the car shakes)
                    int rs = 0, rt = 0;
                    float rhalf = r.pack.width * 0.5f - 1f;
                    for (float rd = 0f; rd < r.pack.Length; rd += 5f)
                    {
                        r.pack.Locate(rd, out var rp, out var rf);
                        Vector3 rr = Vector3.Cross(Vector3.up, rf).normalized;
                        for (float lat = -rhalf; lat <= rhalf; lat += rhalf * 0.5f)
                        {
                            rs++;
                            if (Physics.Raycast(rp + rr * lat + Vector3.up * 3f, Vector3.down, out var rh, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore) && rh.collider is TerrainCollider) rt++;
                        }
                    }
                    Debug.Log($"[RoadSurface] {(rt == 0 ? "PASS" : "FAIL")} stage {n}: terrain above the road at {rt} of {rs} points");
                    Perf.Start();
                }
                if (r.pack.biome == "sarab")
                {
                    // the dream world's beauty shots: drone over the car, a rainbow bridge, the whole archipelago,
                    // a waterfall, a sky vWhale (a camera of our own, the game's camera left alone)
                    var vMain = Camera.main;
                    var vCam = new GameObject("TourViewCam").AddComponent<Camera>();
                    vCam.CopyFrom(vMain); vCam.enabled = false; vCam.farClipPlane = 4000f;
                    var vWorld = StageWorld.Current;
                    Vector3 vCp = r.car.transform.position, vCf = r.car.transform.forward;
                    var vList = new System.Collections.Generic.List<(string, Vector3, Vector3)>();
                    vList.Add(("drone", vCp - vCf * 28f + Vector3.up * 13f, vCp + vCf * 45f));
                    for (float vD = 0f; vD < r.pack.Length; vD += 6f)
                    {
                        r.pack.Locate(vD, out var vBp, out var vBf);
                        if (vBp.y - vWorld.GroundY(vBp) < 10f) continue;
                        Vector3 vBr = Vector3.Cross(Vector3.up, vBf);
                        vList.Add(("rainbow", vBp + vBr * 38f - vBf * 30f + Vector3.up * 10f, vBp + vBf * 20f));
                        break;
                    }
                    vList.Add(("vista", new Vector3(-250f, 230f, 180f), new Vector3(620f, 105f, 520f)));
                    var vFalls = GameObject.Find("Sarab_Waterfalls");
                    if (vFalls != null)
                    {
                        var vBounds = vFalls.GetComponent<MeshRenderer>().bounds;
                        vList.Add(("waterfall", vBounds.center + new Vector3(70f, 15f, -70f), vBounds.center));
                    }
                    var vWhale = GameObject.Find("Sarab_SkyWhale0");
                    if (vWhale != null) vList.Add(("whale", vWhale.transform.position - vWhale.transform.forward * 120f + Vector3.up * 20f + vWhale.transform.right * 60f, vWhale.transform.position));
                    foreach (var (vName, vFrom, vTo) in vList)
                    {
                        vCam.transform.SetPositionAndRotation(vFrom, Quaternion.LookRotation(vTo - vFrom));
                        CaptureWith(vCam, $"st_{n:00}_view_{vName}", false);
                        yield return null;
                    }
                    Object.Destroy(vCam.gameObject);
                }
                yield return new WaitForSecondsRealtime(1.2f);
                Capture(tag + "_a_start");

                // every phase in turn: a few seconds of it (driving where it drives), a shot, then on to the next
                for (int k = 0; k < r.def.phases.Length && StageRunner.Current == r; k++)
                {
                    float t1 = 0f;
                    while (StageRunner.Current == r && r.phaseIndex < k && t1 < 15f) { t1 += Time.unscaledDeltaTime; yield return null; }
                    if (StageRunner.Current != r || !r.running) break;
                    // a phase that starts further down the road (stage 1's S-curves, its roundabout): put the car there,
                    // rolling, so the shot shows the place the phase is played in rather than the start grid
                    if (!r.pack.closedLoop && r.car != null && r.Along < r.From(r.def.phases[k]) - 30f)
                    {
                        float d0 = r.From(r.def.phases[k]) + 3f;
                        Vector3 dir = r.pack.DirAt(d0);
                        r.car.Body.position = r.pack.PointAt(d0) + Vector3.up * 0.6f;
                        r.car.Body.rotation = Quaternion.LookRotation(dir);
                        r.car.transform.SetPositionAndRotation(r.car.Body.position, r.car.Body.rotation);
                        r.car.Body.linearVelocity = dir * (50f / 3.6f); r.car.Body.angularVelocity = Vector3.zero;
                        yield return null;
                    }
                    float drive = 0f;
                    while (drive < 4.5f && StageRunner.Current == r && r.running && r.phaseIndex == k)
                    {
                        drive += Time.unscaledDeltaTime;
                        if (r.car != null && !r.car.Body.isKinematic)
                        {
                            var target = r.pack.PointAt(r.Along + 24f);
                            Vector3 to = target - r.car.transform.position; to.y = 0f;
                            float ang = Vector3.SignedAngle(r.car.transform.forward, to, Vector3.up);
                            CarInput.TouchSteer = Mathf.Clamp(ang / 30f, -1f, 1f);
                            CarInput.TouchThrottle = r.car.SpeedKmh < 70f ? 0.8f : 0.2f;
                        }
                        yield return null;
                    }
                    CarInput.TouchSteer = 0f; CarInput.TouchThrottle = 0f;
                    if (StageRunner.Current == r && r.running && r.phaseIndex == k)
                    {
                        Capture(tag + "_p" + k + "_" + r.def.phases[k].kind);
                        Debug.Log($"[StageTour] stage {n} phase {k} {r.def.phases[k].kind} shot");
                        StageRunner.SkipPhase = true;
                    }
                    else Debug.Log($"[StageTour] stage {n} phase {k} {r.def.phases[k].kind} ended by itself");
                }
                CarInput.TouchSteer = 0f; CarInput.TouchThrottle = 0f;
                // the results card
                float t2 = 0f;
                float r0 = Time.realtimeSinceStartup; int f2 = 0;
                while (GameObject.Find("DK_StageResults") == null && (Time.realtimeSinceStartup - r0 < 20f || f2 < 120)) { f2++; yield return null; }   // 120 frames too: one slow CI frame is not a missing card
                yield return null;
                if (GameObject.Find("DK_StageResults") != null) Capture(tag + "_z_result");
                else Debug.LogError($"[StageTour] stage {n}: no results card");

                int errs = stageErrors.TryGetValue(n, out var el) ? el.Count : 0;
                Perf.Report(n);
                Debug.Log($"[StageTour] stage {n} done, phase {r.phaseIndex} {(r.phase != null ? r.phase.GetType().Name : "-")}, errors {errs}");
                flow.ShowTitle();
                yield return new WaitForSecondsRealtime(0.5f);
            }

            // a finished stage's results card
            tourStage = 99;
            flow.StartStage(2);
            float w2 = 0f;
            while ((StageRunner.Current == null || !StageRunner.Current.running) && w2 < 60f) { w2 += Time.unscaledDeltaTime; yield return null; }
            if (StageRunner.Current != null)
            {
                StageResults.Show(StageRunner.Current, true, 2, 6000, null);
                yield return null;
                Capture("st_99_results");
            }
            flow.ShowTitle();

            Application.logMessageReceived -= OnStageLog;
            int bad = 0;
            foreach (var kv in stageErrors)
            {
                bad++;
                Debug.Log($"[StageTour] stage {kv.Key}: {kv.Value.Count} error(s)\n  " + string.Join("\n  ", kv.Value));
            }
            Debug.Log($"[StageTour] finished: {Campaign.Stages.Count} stages, {bad} with errors");
            PreviewHooks.Active = false;
        }
    }

    /// The CPU side of each stage's frame, measured while it plays (the GPU here is software, so only the CPU numbers
    /// mean anything): scripts, physics, garbage made per frame. Over budget means a phone stutters there.
    static class Perf
    {
        static readonly string[] Names = { "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "Physics.Simulate", "Physics.Processing" };
        static Unity.Profiling.ProfilerRecorder[] recs;
        static Unity.Profiling.ProfilerRecorder gc;

        public static void Start()
        {
            Stop();
            recs = new Unity.Profiling.ProfilerRecorder[Names.Length];
            for (int i = 0; i < Names.Length; i++) recs[i] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, Names[i], 900);
            for (int i = 2; i < Names.Length; i++) if (!recs[i].Valid) { recs[i].Dispose(); recs[i] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Physics, Names[i], 900); }
            gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 900);
        }

        static double Avg(Unity.Profiling.ProfilerRecorder r)
        {
            if (!r.Valid || r.Count == 0) return 0;
            double sum = 0;
            for (int i = 0; i < r.Count; i++) sum += r.GetSample(i).Value;
            return sum / r.Count;
        }

        public static void Report(int n)
        {
            if (recs == null) return;
            var sb = new System.Text.StringBuilder();
            double total = 0;
            for (int i = 0; i < Names.Length; i++)
            {
                double ms = Avg(recs[i]) / 1e6;
                if (i != 4) total += ms;   // Physics.Processing sits inside Physics.Simulate
                sb.Append($"{Names[i]} {ms:F2} ms, ");
            }
            double kb = Avg(gc) / 1024.0;
            bool ok = total < 8.0 && kb < 4.0;
            Debug.Log($"[Perf] {(ok ? "PASS" : "FAIL")} stage {n}: {sb}cpu {total:F2} ms/frame, garbage {kb:F1} KB/frame");
            Stop();
        }

        static void Stop()
        {
            if (recs != null) foreach (var r in recs) r.Dispose();
            recs = null;
            gc.Dispose();
        }
    }
}

using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DriftKuwait.Preview
{
    /// Cloud preview: runs the real game in play mode on the CI machine, drives the car with scripted inputs, and saves
    /// screenshots to <repo>/previews/*.png (the preview workflow publishes them). No TestFlight build is used.
    /// Overlay canvases are switched to the camera so the HUD shows up in the captures.
    public partial class PreviewCapture : IPrebuildSetup
    {
        /// Runs in the editor before play mode: the same project set-up the iOS build does (URP, car materials).
        public void Setup()
        {
            var t = System.Type.GetType("BuildScript, Assembly-CSharp-Editor");
            var m = t?.GetMethod("PrepareForTests");
            if (m != null) m.Invoke(null, null);
            else Debug.LogWarning("[Preview] BuildScript.PrepareForTests not found");
        }

        const int W = 1920, H = 886;   // iPhone landscape aspect (19.5:9)
        static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../previews"));

        [UnityTest, Timeout(6900000)]
        public IEnumerator CaptureScenes()
        {
            if (ReelCapture.On) yield break;   // a reel-only run: the footage test does the work
            if (M1Only) yield break;            // an M1-only run: just the feel tests
            if (StagesOnly) yield break;        // a stages-only run: StageTour does the work
            Directory.CreateDirectory(OutDir);
            Debug.Log($"[Preview] graphics {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}, out {OutDir}");
            Beat.Start();
            PreviewHooks.Active = true;

            // Menu and garage first.
            if (GameFlow.I == null) GameBootstrap.Boot();
            yield return new WaitForSeconds(1.0f);
            foreach (var shot in PreviewHooks.MenuShots)
            {
                yield return shot.setup();
                yield return new WaitForSeconds(1.0f);
                Capture(shot.name);
                shot.teardown?.Invoke();
                yield return null;
            }

            Debug.Log("[Preview] starting drive");
            PreviewHooks.StartDrive?.Invoke();
            for (int fr = 0; fr < 6; fr++)
            {
                float t0 = Time.realtimeSinceStartup;
                yield return null;
                Debug.Log($"[Preview] drive frame {fr}: {(Time.realtimeSinceStartup - t0) * 1000f:F0} ms");
            }
            yield return new WaitForSeconds(2.0f);
            var car = Object.FindAnyObjectByType<DriftCarController>();
            Assert.IsNotNull(car, "no car spawned");
            // Start at the south end of the avenue: a long straight with room for a slide.
            car.Body.linearVelocity = Vector3.zero; car.Body.angularVelocity = Vector3.zero;
            car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -390f), Quaternion.identity);
            car.counterSteerAssist = 1f;
            yield return new WaitForSeconds(1.0f);
            Capture("10_start");
            {
                // Subtitle box layout check: a two-line line from بو نبيل
                var hudSay = Object.FindAnyObjectByType<DriveHUD>();
                if (hudSay != null)
                {
                    hudSay.Say("ev_salwa_first", "por_abu_rashid", "بو نبيل:", "الشارع الطويل والدوار الصغير. قرب من الجدران عشان نقاط الاقتراب.");
                    yield return null; yield return null;
                    Capture("10b_dialog");
                }
            }

            // Accelerate down the straight, then a handbrake flick into a held drift.
            CarInput.TouchThrottle = 1f;
            yield return new WaitForSeconds(3.5f);
            Capture("11_speed");
            // Timed in physics steps, so a slow CI renderer can't hold the handbrake longer than a player would
            int Steps(float sec) => Mathf.RoundToInt(sec / Time.fixedDeltaTime);
            float hb0 = Time.fixedTime;
            CarInput.TouchSteer = 1f; CarInput.TouchHandbrake = true;
            for (int k = Steps(0.35f); k > 0; k--) yield return new WaitForFixedUpdate();
            CarInput.TouchHandbrake = false;
            CarInput.TouchSteer = -0.25f;            // catch the slide with counter-steer
            Debug.Log($"[Preview] handbrake held {Time.fixedTime - hb0:F2}s (physics time)");
            for (int k = 0; k < 9; k++)
            {
                for (int j = Steps(0.1f); j > 0; j--) yield return new WaitForFixedUpdate();
                Debug.Log($"[Preview] drift t={Time.fixedTime - hb0:F2}s angle {car.DriftAngle:F0} speed {car.SpeedKmh:F0} yawRate {Vector3.Dot(car.Body.angularVelocity, car.transform.up):F2} steer {car.SteerAngle:F0}");
            }
            Capture("12_drift");
            yield return new WaitForSeconds(0.7f);
            Capture("13_drift_smoke");
            {
                int n = 0; string mat = "";
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                {
                    n += ps.particleCount;
                    if (ps.name == "TyreSmoke" && ps.particleCount > 0)
                    {
                        var arr = new ParticleSystem.Particle[1];
                        ps.GetParticles(arr, 1);
                        Debug.Log($"[Preview] smoke sample pos {arr[0].position} size {arr[0].GetCurrentSize(ps):F2} colour {arr[0].GetCurrentColor(ps)} car {car.transform.position} renderer enabled {ps.GetComponent<ParticleSystemRenderer>().enabled} layer {ps.gameObject.layer}");
                    }
                    var pr = ps.GetComponent<ParticleSystemRenderer>();
                    if (ps.name == "TyreSmoke" && pr != null && pr.sharedMaterial != null)
                        mat = pr.sharedMaterial.name + " / " + pr.sharedMaterial.shader.name + " supported=" + pr.sharedMaterial.shader.isSupported;
                }
                Debug.Log($"[Preview] particles alive {n}, smoke material {mat}, speed {car.SpeedKmh:F0} angle {car.DriftAngle:F0}");
            }
            {
                // Diagnostic: the same smoke with an unlit material, to tell a lighting/shader problem from an emission one.
                var swapped = new System.Collections.Generic.List<(ParticleSystemRenderer, Material)>();
                var unlit = TyreFX.ParticleMaterial("DK_SmokeDiag", Resources.Load<Texture2D>("DriftKuwait/FX/smoke_puff"), new Color(1f, 1f, 1f, 1f));
                foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                    if (ps.name == "TyreSmoke") { var pr = ps.GetComponent<ParticleSystemRenderer>(); swapped.Add((pr, pr.sharedMaterial)); pr.sharedMaterial = unlit; }
                Capture("13b_smoke_unlit");
                foreach (var (pr, m) in swapped) pr.sharedMaterial = m;
            }
            CarInput.TouchSteer = -1f; CarInput.TouchHandbrake = true;
            yield return new WaitForSeconds(0.3f);
            CarInput.TouchHandbrake = false; CarInput.TouchSteer = 0.25f;
            yield return new WaitForSeconds(1.1f);
            Capture("14_transition");
            // Lift off high in the revs: exhaust flames and pops
            CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0f;
            yield return new WaitForSeconds(1.2f);
            Debug.Log($"[Preview] before lift rpm {car.Rpm:F0}");
            CarInput.TouchThrottle = 0f;
            yield return new WaitForSeconds(0.05f);
            Capture("14b_backfire");
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchBrake = 1f;
            yield return new WaitForSeconds(1.5f);
            CarInput.TouchBrake = 0f;

            // ---------- HANDLING: on a flat test pad far from the city (no walls in the way) ----------
            {
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "HandlingPad"; pad.transform.position = new Vector3(20000f, 299.5f, 20000f); pad.transform.localScale = new Vector3(4000f, 1f, 4000f);
                Vector3 P0 = new Vector3(20000f, 300.6f, 18500f);
                int Fx(float sec) => Mathf.RoundToInt(sec / Time.fixedDeltaTime);
                IEnumerator Hold(float sec, System.Action<float> each = null)
                {
                    float t0h = Time.fixedTime;
                    for (int k = Fx(sec); k > 0; k--) { yield return new WaitForFixedUpdate(); each?.Invoke(Time.fixedTime - t0h); }
                }
                void Reset(Vector3 at, float yaw)
                {
                    car.Body.linearVelocity = Vector3.zero; car.Body.angularVelocity = Vector3.zero;
                    car.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                    CarInput.TouchSteer = 0f; CarInput.TouchThrottle = 0f; CarInput.TouchBrake = 0f; CarInput.TouchHandbrake = false;
                    var tw = car.GetComponent<TyreWear>(); if (tw != null) tw.Refit();   // fresh tyres for every test
                    Physics.SyncTransforms();
                }
                void Log(string tag) => Debug.Log($"[Handling] {tag} t={Time.fixedTime:F2} speed {car.SpeedKmh:F0} angle {car.DriftAngle:F1} target {car.TargetDriftAngle:F0} drift {car.InDrift} side {car.DriftSide} steerIn {CarInput.TouchSteer:F2} yaw {Vector3.Dot(car.Body.angularVelocity, car.transform.up):F2}");
                float assist0 = car.counterSteerAssist;
                foreach (float assist in new[] { 0.6f, 1f })
                {
                    car.counterSteerAssist = assist;
                    Debug.Log($"[Handling] ===== assist {assist:F1} =====");
                    // A) full gas from a standstill on a straight: must stay straight
                    Reset(P0, 0f);
                    yield return Hold(0.5f);
                    float maxA = 0f; bool anyDrift = false; float x0 = car.transform.position.x;
                    CarInput.TouchThrottle = 1f;
                    yield return Hold(6f, t => { maxA = Mathf.Max(maxA, Mathf.Abs(car.DriftAngle)); anyDrift |= car.InDrift; });
                    float dx = Mathf.Abs(car.transform.position.x - x0), heading = Mathf.Abs(Mathf.DeltaAngle(0f, car.transform.eulerAngles.y));
                    bool okA = maxA < 4f && dx < 1.2f && heading < 3f && !anyDrift;
                    Debug.Log($"[Handling] {(okA ? "PASS" : "FAIL")} straight_full_gas: max slip {maxA:F1} deg, drifted sideways {dx:F2} m, heading change {heading:F1} deg, speed {car.SpeedKmh:F0} km/h, drift mode {anyDrift}");
                    // B) handbrake flick to the right, then wheel centred on full gas: the angle must lock
                    CarInput.TouchSteer = 1f; CarInput.TouchHandbrake = true;
                    yield return Hold(0.3f);
                    CarInput.TouchHandbrake = false; CarInput.TouchSteer = 0f;
                    float vEntry = car.SpeedKmh, vMaxDrift = 0f;
                    var samples = new System.Collections.Generic.List<float>();
                    yield return Hold(2.4f, t => { vMaxDrift = Mathf.Max(vMaxDrift, car.SpeedKmh); if (t > 1.1f) samples.Add(car.DriftAngle); if (Mathf.Repeat(t, 0.3f) < Time.fixedDeltaTime) Log("hold"); });
                    float mean = 0f; foreach (var a in samples) mean += a; mean /= Mathf.Max(1, samples.Count);
                    float sd = 0f; foreach (var a in samples) sd += (a - mean) * (a - mean); sd = Mathf.Sqrt(sd / Mathf.Max(1, samples.Count));
                    bool okB = car.InDrift && Mathf.Abs(mean) > 20f && Mathf.Abs(mean) < 42f && sd < 4f && car.SpeedKmh > 30f && vMaxDrift < vEntry + 6f;
                    Debug.Log($"[Handling] {(okB ? "PASS" : "FAIL")} hold_angle: in drift {car.InDrift} side {car.DriftSide}, angle {mean:F1} deg steady to +/-{sd:F1}, speed {vEntry:F0} at entry, top {vMaxDrift:F0}, now {car.SpeedKmh:F0} km/h");
                    if (assist >= 1f) Capture("60_handling_hold");
                    // C) steer into the corner: more angle
                    CarInput.TouchSteer = 1f * car.DriftSide;
                    float maxIn = 0f;
                    yield return Hold(1.2f, t => maxIn = Mathf.Max(maxIn, Mathf.Abs(car.DriftAngle)));
                    bool okC = car.InDrift && maxIn > Mathf.Abs(mean) + 7f && maxIn < 62f;
                    Debug.Log($"[Handling] {(okC ? "PASS" : "FAIL")} more_angle: steering into it reached {maxIn:F1} deg (held {Mathf.Abs(mean):F1})");
                    // D) the S: wheel firmly the other way -> swings into the opposite drift and holds it
                    int side0 = car.DriftSide, tr0 = car.Transitions; float flipAt = -1f;
                    CarInput.TouchSteer = -1f * side0;
                    yield return Hold(0.3f, t => { if (flipAt < 0f && Mathf.Sign(car.DriftAngle) == side0 && Mathf.Abs(car.DriftAngle) > 10f) flipAt = t; });
                    CarInput.TouchSteer = 0f;
                    var s2 = new System.Collections.Generic.List<float>();
                    yield return Hold(1.8f, t => { if (flipAt < 0f && Mathf.Sign(car.DriftAngle) == side0 && Mathf.Abs(car.DriftAngle) > 10f) flipAt = t + 0.3f; if (t > 0.9f) s2.Add(car.DriftAngle); if (Mathf.Repeat(t, 0.3f) < Time.fixedDeltaTime) Log("flip"); });
                    float m2 = 0f; foreach (var a in s2) m2 += a; m2 /= Mathf.Max(1, s2.Count);
                    bool okD = car.SpeedKmh < vEntry + 10f && car.InDrift && car.DriftSide == -side0 && car.Transitions > tr0 && Mathf.Sign(m2) == side0 && Mathf.Abs(m2) > 18f && flipAt > 0f && flipAt < 1.3f;
                    Debug.Log($"[Handling] {(okD ? "PASS" : "FAIL")} s_transition: side {side0} -> {car.DriftSide}, swung through in {flipAt:F2}s, new angle {m2:F1} deg, speed {car.SpeedKmh:F0}");
                    if (assist >= 1f) Capture("61_handling_transition");
                    // E) and back again (a second S), then let go: it straightens and grips
                    side0 = car.DriftSide; tr0 = car.Transitions;
                    CarInput.TouchSteer = -1f * side0;
                    yield return Hold(0.5f);
                    CarInput.TouchSteer = 0f;
                    yield return Hold(1.2f);
                    bool okE1 = car.InDrift && car.DriftSide == -side0 && car.Transitions > tr0;
                    float vLinked = car.SpeedKmh;
                    CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
                    float outAt = -1f;
                    yield return Hold(3f, t => { if (outAt < 0f && !car.InDrift && Mathf.Abs(car.DriftAngle) < 7f) outAt = t; });
                    bool okE = okE1 && vLinked > 55f && outAt > 0f && outAt < 2.5f && Mathf.Abs(car.DriftAngle) < 6f;
                    Debug.Log($"[Handling] {(okE ? "PASS" : "FAIL")} second_s_and_exit: second transition {okE1} at {vLinked:F0} km/h, back to grip after {outAt:F2}s, angle {car.DriftAngle:F1}, speed {car.SpeedKmh:F0}");
                    // F) a normal corner on the gas (no handbrake, part lock): turns without spinning out
                    Reset(P0 + new Vector3(300f, 0f, 0f), 0f);
                    yield return Hold(0.4f);
                    CarInput.TouchThrottle = 1f;
                    yield return Hold(3f);
                    CarInput.TouchSteer = 0.5f;
                    float maxF = 0f; float h0 = car.transform.eulerAngles.y;
                    yield return Hold(2f, t => maxF = Mathf.Max(maxF, Mathf.Abs(car.DriftAngle)));
                    float turned = Mathf.Abs(Mathf.DeltaAngle(h0, car.transform.eulerAngles.y));
                    bool okF = maxF < 12f && turned > 25f && !car.InDrift;
                    Debug.Log($"[Handling] {(okF ? "PASS" : "FAIL")} grip_corner: turned {turned:F0} deg in 2 s, max slip {maxF:F1} deg, speed {car.SpeedKmh:F0}, drift mode {car.InDrift}");
                    // G) power-over: full lock + full gas at speed starts a drift without the handbrake
                    CarInput.TouchSteer = 0f;
                    yield return Hold(1f);
                    CarInput.TouchSteer = 1f;
                    yield return Hold(1.2f);
                    bool okG = car.InDrift || car.SpeedKmh < 45f;
                    Debug.Log($"[Handling] {(okG ? "PASS" : "FAIL")} power_over: full lock and gas at {car.SpeedKmh:F0} km/h -> drift {car.InDrift}, angle {car.DriftAngle:F1}");
                    Reset(P0, 0f);
                    yield return Hold(0.3f);
                }
                car.counterSteerAssist = assist0;

                // ---- damage and tyres: dents, zones, engine power, broken lamps, the five tyre stages, the garage fix
                {
                    Reset(P0, 0f);
                    car.Body.isKinematic = true;
                    yield return null;
                    var dmg = car.GetComponent<VehicleDamage>();
                    var twd = car.GetComponent<TyreWear>();
                    if (dmg == null) Debug.LogError("[Damage] FAIL no VehicleDamage on the player car");
                    else
                    {
                        dmg.Repair();                                                         // start from a straight car (earlier tests bumped it)
                        int dents0 = dmg.Dents;
                        var shell = car.transform.Find("Body").GetComponentInChildren<MeshFilter>();
                        Vector3[] before = shell.sharedMesh.vertices;
                        Vector3 nose = car.transform.TransformPoint(new Vector3(0.45f, 0.65f, 2.1f));
                        for (int h = 0; h < 3; h++) { dmg.TestHit(nose, 15000f); yield return new WaitForSeconds(0.3f); }
                        Vector3[] after = shell.sharedMesh.vertices;
                        float maxMove = 0f; for (int j = 0; j < after.Length && j < before.Length; j++) maxMove = Mathf.Max(maxMove, (after[j] - before[j]).magnitude);
                        bool okDent = maxMove > 0.03f && maxMove <= 0.14f && dmg.zone[0] < 0.6f && dmg.Engine < 1f && dmg.Dents - dents0 == 3;
                        Debug.Log($"[Damage] {(okDent ? "PASS" : "FAIL")} dents: deepest {maxMove * 100f:F1} cm, front zone {dmg.zone[0]:F2}, body {dmg.Body:F2}, engine {dmg.Engine:F2}, readable {shell.sharedMesh.isReadable}");
                        var mainCam = Camera.main; var dc = mainCam != null ? mainCam.GetComponent<DriftCamera>() : null;
                        if (dc != null) dc.enabled = false;
                        if (mainCam != null) { mainCam.transform.position = car.transform.TransformPoint(new Vector3(2.6f, 1.1f, 4.2f)); mainCam.transform.LookAt(nose); }
                        yield return new WaitForSeconds(0.2f);
                        Capture("64_damage_front");
                        if (dc != null) dc.enabled = true;
                        dmg.Repair();
                        Vector3[] fixedV = shell.sharedMesh.vertices; float back = 0f;
                        for (int j = 0; j < fixedV.Length && j < before.Length; j++) back = Mathf.Max(back, (fixedV[j] - before[j]).magnitude);
                        bool okFix = back < 1e-4f && dmg.Body > 0.999f;
                        Debug.Log($"[Damage] {(okFix ? "PASS" : "FAIL")} repair: leftover {back * 1000f:F2} mm, body {dmg.Body:F2}");
                    }
                    if (twd != null)
                    {
                        int[] want = { 0, 1, 2, 3 }; float[] hp = { 0.95f, 0.7f, 0.4f, 0.1f }; bool okSt = true;
                        for (int i = 0; i < 4; i++) { twd.health[i] = hp[i]; okSt &= twd.Stage(i) == want[i]; }
                        yield return new WaitForSeconds(0.3f);
                        Capture("65_condition_hud");
                        twd.Refit();
                        okSt &= twd.Stage(0) == 0 && twd.Stage(3) == 0;
                        Debug.Log($"[Damage] {(okSt ? "PASS" : "FAIL")} tyre stages and refit");
                    }
                    car.Body.isKinematic = false;
                }
                Object.Destroy(pad);
                yield return null;

                // ---- the workshop: dent the car, wear the tyres, roll into the lift bay, pay for everything, roll out fixed
                if (ServiceBay.Instance != null)
                {
                    var dmg2 = car.GetComponent<VehicleDamage>(); var tw2 = car.GetComponent<TyreWear>();
                    if (dmg2 != null) dmg2.TestHit(car.transform.TransformPoint(new Vector3(0.4f, 0.6f, 2.1f)), 16000f);
                    if (tw2 != null) { tw2.health[2] = 0.2f; tw2.health[3] = 0.5f; }
                    long cash0 = Wallet.Cash;
                    int price = ServiceBay.BodyPrice(dmg2) + ServiceBay.TyrePrice(tw2);
                    car.Body.isKinematic = false;
                    car.transform.SetPositionAndRotation(SalwaBlockBuilder.WorkshopLift + new Vector3(0f, 0.6f, -1.5f), Quaternion.LookRotation(Vector3.forward));
                    car.Body.linearVelocity = Vector3.zero; Physics.SyncTransforms();
                    float tw0 = Time.time;
                    while (ServicePanel.Pending == null && Time.time - tw0 < 6f) yield return null;
                    bool opened = ServicePanel.Pending != null;
                    yield return new WaitForSeconds(0.5f);
                    Capture("66_workshop_bill");
                    ServicePanel.Pending?.Invoke(0);
                    yield return new WaitForSeconds(1.6f);
                    Capture("67_workshop_lift");
                    float tw1 = Time.time;
                    while (ServiceBay.Servicing && Time.time - tw1 < 15f) yield return null;
                    yield return new WaitForSeconds(0.5f);
                    bool okW = opened && !ServiceBay.Servicing && (dmg2 == null || dmg2.Body > 0.999f) && (tw2 == null || tw2.Stage(2) == 0)
                               && Wallet.Cash == cash0 - price && price > 0 && Vector3.Distance(car.transform.position, SalwaBlockBuilder.WorkshopExit) < 3f;
                    Debug.Log($"[Damage] {(okW ? "PASS" : "FAIL")} workshop: bill opened {opened}, price {price}, paid {cash0 - Wallet.Cash}, body {(dmg2 != null ? dmg2.Body : 1f):F2}, car at exit {Vector3.Distance(car.transform.position, SalwaBlockBuilder.WorkshopExit):F1} m");
                    Capture("68_workshop_out");
                    Wallet.Add(price, 0);
                }

                // ---- online: a four-player session at the dallah roundabout over a simulated network (80 ms, jitter, 2% loss)
                {
                    // game time per frame like a slow phone (the build machine draws a frame in about a second)
                    float maxDtWas = Time.maximumDeltaTime; Time.maximumDeltaTime = 0.1f;
                    var hub = new LoopbackHub();
                    var me = NetSession.Create(hub.Join("a_player", "أنت"), new PlayerCarSource(car), false);
                    var sims = new NetSession[3];
                    var srcs = new SimCarSource[3];
                    string[] nm = { "بو فهد", "سعود", "الغشاش" };
                    for (int i = 0; i < 3; i++)
                    {
                        srcs[i] = new SimCarSource { phase = i == 1 ? -0.22f : i * 2.2f, CarId = i == 0 ? "abusitta" : i == 1 ? "ghazal" : "wanait" };
                        sims[i] = NetSession.Create(hub.Join("sim_" + i, nm[i]), srcs[i], true);
                    }
                    srcs[1].phase = srcs[0].phase - 5.5f / srcs[0].radius;   // سعود sits 5.5 m behind بو فهد: a tandem
                    sims[2].cheatAdd = 4000f;                               // الغشاش pads every score report
                    var hud = OnlineHUD.Attach(me);
                    car.Body.isKinematic = false;
                    car.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, -33f), Quaternion.LookRotation(Vector3.right));
                    car.Body.linearVelocity = Vector3.zero; Physics.SyncTransforms();
                    for (float t = 0f; t < 1.5f; t += Time.deltaTime) { hub.Pump(); yield return null; }
                    int remotes = 0; foreach (var p in me.peers.Values) if (p.car != null) remotes++;
                    bool host = me.IsHost;
                    me.HostStart(22f);
                    float maxStep = 0f, maxSpeed = 0f; bool sawTandem = false, shot = false;
                    var mainCam = Camera.main; var dc = mainCam != null ? mainCam.GetComponent<DriftCamera>() : null;
                    if (dc != null) dc.enabled = false;
                    for (float t = 0f; t < 14f; t += Time.deltaTime)
                    {
                        hub.Pump();
                        if (mainCam != null) { mainCam.transform.position = new Vector3(-30f, 16f, -34f); mainCam.transform.LookAt(new Vector3(0f, 0f, 0f)); }
                        if (me.phase == NetSession.Phase.Running)
                            foreach (var p in me.peers.Values) if (p.car != null) { maxStep = Mathf.Max(maxStep, p.car.MaxStepThisFrame); maxSpeed = Mathf.Max(maxSpeed, p.last.vel.magnitude); }
                        sawTandem |= sims[1].myTandem;
                        if (t > 9f && !shot) { shot = true; Capture("69_online_roundabout"); }
                        yield return null;
                    }
                    float frameDt = Mathf.Max(Time.maximumDeltaTime, 0.1f);
                    bool okSync = remotes == 3 && host && maxStep < maxSpeed * frameDt * 1.6f + 0.4f;
                    Debug.Log($"[Online] {(okSync ? "PASS" : "FAIL")} sync: {remotes} remote cars, host {host}, biggest step {maxStep:F2} m (speed {maxSpeed:F1} m/s)");
                    var cheat = me.peers["sim_2"];
                    bool okCheat = me.RejectedScores > 0 && cheat.flagged && cheat.validated < cheat.claimed * 0.6f && !me.peers["sim_0"].flagged;
                    Debug.Log($"[Online] {(okCheat ? "PASS" : "FAIL")} host check: cheater claimed {cheat.claimed:F0}, accepted {cheat.validated:F0}, rejections {me.RejectedScores}; honest player flagged {me.peers["sim_0"].flagged}");
                    bool okTandem = sawTandem && sims[1].myScore > sims[0].myScore;
                    Debug.Log($"[Online] {(okTandem ? "PASS" : "FAIL")} tandem: chaser {sims[1].myScore:F0} vs leader {sims[0].myScore:F0}, tandem seen {sawTandem}");

                    // a player drops out and comes back
                    sims[2].Leave();
                    for (float t = 0f; t < 0.6f; t += Time.deltaTime) { hub.Pump(); yield return null; }
                    bool gone = !me.peers.ContainsKey("sim_2");
                    sims[2] = NetSession.Create(hub.Join("sim_2", nm[2]), srcs[2], true);
                    for (float t = 0f; t < 1.2f; t += Time.deltaTime) { hub.Pump(); yield return null; }
                    bool back = me.peers.TryGetValue("sim_2", out var rp) && rp.car != null;
                    Debug.Log($"[Online] {((gone && back) ? "PASS" : "FAIL")} leave and rejoin: removed {gone}, back with a car {back}");

                    // the end, results, replay
                    for (float t = 0f; t < 12f && me.phase != NetSession.Phase.Results; t += Time.deltaTime) { hub.Pump(); yield return null; }
                    for (float t = 0f; t < 0.6f; t += Time.deltaTime) { hub.Pump(); yield return null; }
                    bool okEnd = me.phase == NetSession.Phase.Results && sims[0].phase == NetSession.Phase.Results && me.standings.Count >= 3;
                    for (int i = 1; i < me.standings.Count; i++) okEnd &= me.standings[i - 1].score >= me.standings[i].score;
                    Debug.Log($"[Online] {(okEnd ? "PASS" : "FAIL")} results: {me.standings.Count} in the standings, everyone at results {sims[0].phase == NetSession.Phase.Results}");
                    Capture("70_online_results");
                    float recLen = me.replay.Length;
                    hud.WatchReplay();
                    yield return new WaitForSeconds(1.5f);
                    var rpPlay = ReplayPlayer.Active;
                    bool okReplay = recLen > 10f && rpPlay != null && rpPlay.PositionOf("sim_0").sqrMagnitude > 1f;
                    Debug.Log($"[Online] {(okReplay ? "PASS" : "FAIL")} replay: {recLen:F0} s recorded, playing {rpPlay != null}");
                    Capture("71_online_replay");
                    if (rpPlay != null) rpPlay.Stop();
                    foreach (var sm in sims) if (sm != null) sm.Leave();
                    me.Leave();
                    if (hud != null) Object.Destroy(hud.gameObject);
                    foreach (var cv in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.name == "DK_Online") Object.Destroy(cv.gameObject);
                    if (dc != null) dc.enabled = true;
                    Time.maximumDeltaTime = maxDtWas;
                    yield return null;
                }

                // ---- the desert: hidden spots, wildlife photos, balloons, the cone course, the convoy
                {
                    var da = Object.FindAnyObjectByType<DesertActivities>();
                    var dhud = Object.FindAnyObjectByType<DriveHUD>();
                    if (da == null)
                    {
                        da = new GameObject("DK_Desert").AddComponent<DesertActivities>();
                        da.car = car; da.hud = dhud; da.scorer = car.GetComponent<DriftScorer>();
                        yield return null;
                    }
                    foreach (var sp in DesertActivities.Spots) PlayerPrefs.DeleteKey("dk_spot_" + sp.id);
                    foreach (var sp in DesertActivities.Species) PlayerPrefs.DeleteKey("dk_photo_" + sp);
                    void Put(Vector3 at, Vector3 fwd, float kmh)
                    {
                        fwd.y = 0f; fwd.Normalize();
                        at.y = Animal.Ground(at) + 0.6f;
                        car.Body.isKinematic = false;
                        car.transform.SetPositionAndRotation(at, Quaternion.LookRotation(fwd));
                        car.Body.linearVelocity = fwd * kmh / 3.6f; car.Body.angularVelocity = Vector3.zero;
                        Physics.SyncTransforms();
                    }

                    // hidden spots: look at the ruin from a distance, then visit each one
                    foreach (var sp in DesertActivities.Spots)
                    {
                        if (sp.id == "ruin" || sp.id == "well")
                        {
                            Put(sp.pos + new Vector3(18f, 0f, 22f), -new Vector3(18f, 0f, 22f), 0f);
                            yield return new WaitForSeconds(1.2f);
                            Capture("72_desert_" + sp.id);
                        }
                        Put(sp.pos + new Vector3(9f, 0f, 9f), -new Vector3(1f, 0f, 1f), 0f);
                        yield return new WaitForSeconds(0.4f);
                    }
                    bool okSpots = DesertActivities.FoundCount == DesertActivities.Spots.Length;
                    Debug.Log($"[Desert] {(okSpots ? "PASS" : "FAIL")} hidden spots: {DesertActivities.FoundCount}/{DesertActivities.Spots.Length} found");

                    // wildlife: stop near the camels, the foxes and the houbara and take their photos; a moving car can't
                    int snaps = 0; bool movingRefused = true;
                    foreach (var spc in new[] { "camel", "fox", "houbara" })
                    {
                        Animal an = null; foreach (var x in da.animals) if (x != null && x.species == spc) { an = x; break; }
                        if (an == null) continue;
                        float back = spc == "camel" ? 26f : 11f;
                        Vector3 dir = Quaternion.Euler(0f, 35f, 0f) * Vector3.forward;
                        Put(an.transform.position - dir * back, dir, 0f);
                        yield return new WaitForSeconds(1.3f);
                        if (spc == "camel") { Capture("73_desert_camels"); car.Body.linearVelocity = dir * 15f; yield return new WaitForFixedUpdate(); movingRefused = !da.Snap(); car.Body.linearVelocity = Vector3.zero; yield return new WaitForSeconds(0.6f); }
                        if (da.Snap()) snaps++;
                        yield return new WaitForSeconds(0.5f);
                    }
                    bool okPhoto = snaps == 3 && DesertActivities.HasPhoto("camel") && DesertActivities.HasPhoto("fox") && DesertActivities.HasPhoto("houbara") && movingRefused;
                    Debug.Log($"[Desert] {(okPhoto ? "PASS" : "FAIL")} photos: {snaps}/3 taken, album {DesertActivities.PhotoCount}/{DesertActivities.Species.Length}, refused while moving {movingRefused}");

                    // balloons: the first pop starts the clock; pop them all
                    Put(DesertActivities.BalloonField + new Vector3(0f, 0f, -150f), Vector3.forward, 0f);
                    yield return new WaitForSeconds(1.2f);
                    Capture("74_desert_balloons");
                    for (int i = 0; i < da.BalloonCount; i++)
                    {
                        Put(da.BalloonPos(i), Vector3.forward, 10f);
                        yield return null; yield return null;
                    }
                    yield return null;
                    bool popAll = da.mode == DesertActivities.Mode.None && da.lastBalloonPay == da.BalloonCount * 150 + 2000;
                    yield return new WaitForSeconds(1.5f);
                    bool refilled = true; for (int i = 0; i < da.BalloonCount; i++) refilled &= da.BalloonUp(i);
                    Debug.Log($"[Desert] {((popAll && refilled) ? "PASS" : "FAIL")} balloons: {da.popped}/{da.BalloonCount} popped, paid {da.lastBalloonPay}, back up {refilled}");

                    // cone course: roll into the beacon, knock a cone, take every gate and come back through the first
                    Put(da.CourseBeaconPos, da.gates[0].dir, 0f);
                    yield return new WaitForSeconds(1.8f);
                    bool started = da.mode == DesertActivities.Mode.Course;
                    Put(da.gates[0].pos - da.gates[0].dir * 14f, da.gates[0].dir, 20f);
                    yield return new WaitForSeconds(0.6f);
                    Capture("75_desert_course");
                    foreach (var rbc in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (rbc.name == "Cone" && rbc.transform.parent != null && rbc.transform.parent.name == "ConeCourse") { rbc.position += Vector3.right * 1.2f; break; }
                    yield return new WaitForFixedUpdate(); yield return null;
                    for (int g = 0; g <= da.gates.Count; g++)
                    {
                        var gt = da.gates[g % da.gates.Count];
                        Put(gt.pos, gt.dir, 40f);
                        yield return null; yield return null;
                    }
                    yield return null;
                    bool okCourse = started && da.courseDone && da.mode == DesertActivities.Mode.None && da.conesHit >= 1 && da.lastCoursePay > 0;
                    Debug.Log($"[Desert] {(okCourse ? "PASS" : "FAIL")} cone course: started from beacon {started}, finished {da.courseDone}, cones hit {da.conesHit}, paid {da.lastCoursePay}");

                    // convoy: start from its beacon, keep up all the way (the crew drives fast for the test), then lose them once
                    Put(da.ConvoyBeaconPos, Vector3.back, 0f);
                    yield return new WaitForSeconds(1.8f);
                    bool cStarted = da.mode == DesertActivities.Mode.Convoy;
                    da.convoyKmh = 320f;
                    bool shotC = false;
                    for (float t = 0f; t < 40f && da.mode == DesertActivities.Mode.Convoy; t += Time.deltaTime)
                    {
                        var tail = da.ConvoyTail;
                        if (tail != null) Put(tail.position - tail.forward * 16f, tail.forward, 60f);
                        if (!shotC && t > 1f) { da.convoyKmh = 78f; yield return new WaitForSeconds(0.8f); Capture("76_desert_convoy"); da.convoyKmh = 320f; shotC = true; }
                        yield return null;
                    }
                    bool okConvoy = cStarted && da.convoyDone && !da.convoyFailed;
                    da.convoyKmh = 78f;
                    yield return new WaitForSeconds(0.5f);
                    da.StartConvoy();
                    Put(da.ConvoyBeaconPos + new Vector3(-300f, 0f, 0f), Vector3.back, 0f);
                    for (float t = 0f; t < 12f && da.mode == DesertActivities.Mode.Convoy; t += Time.deltaTime) { car.Body.linearVelocity = Vector3.zero; yield return null; }
                    okConvoy &= da.convoyFailed;
                    Debug.Log($"[Desert] {(okConvoy ? "PASS" : "FAIL")} convoy: started {cStarted}, arrived {da.convoyDone}, fell behind fails {da.convoyFailed}");
                    da.Stop();

                    // ---- bird hunt: start from the beacon, shoot, double, reload, a full round, leave; then an aim-bot stress round
                    var hunt = da.GetComponent<Hunt>();
                    if (hunt == null) { hunt = da.gameObject.AddComponent<Hunt>(); hunt.car = car; hunt.hud = dhud; yield return null; }
                    var hcam = Camera.main;
                    Vector3 hBeacon = hunt.BeaconPos;

                    // ---- directions: pick the hunt from "وين أروح؟", then the pin, the edge arrow, the banner, the list
                    {
                        var gh = Object.FindAnyObjectByType<GuideHUD>();
                        var gp = Guide.Get("hunt");
                        bool gOk = gh != null && gp != null;
                        if (gOk)
                        {
                            Guide.Set(gp);
                            var rd = DesertBuilder.Route;
                            Vector3 gdir = (rd[10] - rd[6]).normalized; gdir.y = 0f;
                            Put(hBeacon - gdir * 220f, gdir, 0f);
                            yield return new WaitForSeconds(1.2f);
                            var gc = GameObject.Find("DK_Guide");
                            bool pinOn = gc != null && gc.transform.Find("SafeArea/Pin").gameObject.activeSelf;
                            bool bannerOn = gc != null && gc.transform.Find("SafeArea/Banner").gameObject.activeSelf;
                            Capture("77_guide_pin");
                            Put(hBeacon + gdir * 120f, gdir, 0f);   // past it: it is behind now
                            yield return new WaitForSeconds(0.8f);
                            bool edgeOn = gc != null && gc.transform.Find("SafeArea/BigArrow").gameObject.activeSelf;   // the big arrow, behind or not
                            Capture("77b_guide_edge");
                            gh.OpenSheet();
                            yield return null; yield return null;
                            Capture("77c_guide_list");
                            gh.Close();
                            var groute = NavGrid.Route(new Vector3(0f, 0f, 0f), hBeacon);
                            var groute2 = NavGrid.Route(new Vector3(0f, 0f, 0f), CornicheBuilder.TowersPark);
                            var groute3 = NavGrid.Route(new Vector3(0f, 0f, 0f), FarmsBuilder.Centre);
                            var groute4 = NavGrid.Route(new Vector3(0f, 0f, 0f), SuburbBuilder.Coop);
                            bool routes = groute != null && groute2 != null && groute3 != null && groute4 != null;
                            gOk = pinOn && bannerOn && edgeOn && routes && Guide.Current == gp;
                            Debug.Log($"[Guide] {(gOk ? "PASS" : "FAIL")} hunt: pin {pinOn}, banner {bannerOn}, big arrow {edgeOn}, places {Guide.Places.Count}, road routes from Salwa: hunt {(groute != null ? NavGrid.Length(groute) : -1):F0} m, towers {(groute2 != null ? NavGrid.Length(groute2) : -1):F0} m, farms {(groute3 != null ? NavGrid.Length(groute3) : -1):F0} m, co-op {(groute4 != null ? NavGrid.Length(groute4) : -1):F0} m");
                        }
                        else Debug.Log($"[Guide] FAIL setup: guide HUD {gh != null}, hunt place {gp != null}");
                        Guide.Set(null);
                    }

                    // ---- a street rival: pulls up, challenges, the battle at the roundabout, the result
                    {
                        var sr = Object.FindAnyObjectByType<StreetRivals>();
                        bool rOk = false; string rWhy = "no rivals";
                        if (sr != null)
                        {
                            var isl = new System.Collections.Generic.List<(Vector3 c, float r)>(SalwaBlockBuilder.Islands);
                            var (ic, ir) = isl[isl.Count - 1];
                            Put(ic + new Vector3(ir + 40f, 0f, -60f), Vector3.forward, 30f);
                            yield return new WaitForSeconds(0.5f);
                            sr.BattleSecs = 6f;
                            sr.Challenge(StreetRivals.Roster[0]);
                            for (float tt = 0f; tt < 10f && sr.state != StreetRivals.State.Asking; tt += Time.deltaTime) yield return null;
                            bool asked = sr.state == StreetRivals.State.Asking;
                            Capture("78_rival_call");
                            sr.Accept();
                            yield return new WaitForSeconds(4.5f);
                            Put(ic + new Vector3(ir + 12f, 0f, 0f), Vector3.forward, 0f);
                            for (float tt = 0f; tt < 8f && sr.state != StreetRivals.State.Battle; tt += Time.deltaTime) yield return null;
                            bool fought = sr.state == StreetRivals.State.Battle;
                            yield return new WaitForSeconds(2f);
                            Capture("78b_rival_battle");
                            for (float tt = 0f; tt < 10f && sr.state == StreetRivals.State.Battle; tt += Time.deltaTime) yield return null;
                            bool ended = sr.state == StreetRivals.State.Result;
                            Capture("78c_rival_result");
                            rOk = asked && fought && ended;
                            rWhy = $"asked {asked}, battle {fought}, result {ended} (me {sr.myScore}, him {sr.hisScore}, won {sr.lastWon})";
                            sr.BattleSecs = 40f;
                        }
                        Debug.Log($"[Rival] {(rOk ? "PASS" : "FAIL")} pull-up and battle: {rWhy}");
                    }

                    // ---- the corniche: the highway north, the Gulf Road by the sea, the harbour, the towers
                    {
                        var gr = CornicheBuilder.GulfRoad;
                        bool cOk = gr.Count > 100;
                        if (cOk)
                        {
                            Put(new Vector3(3f, 0.6f, 900f), Vector3.forward, 25f);
                            yield return new WaitForSeconds(1.5f);
                            Capture("79_corniche_highway");
                            int gi = gr.Count / 5;
                            Vector3 gdir2 = (gr[gi + 3] - gr[gi]).normalized;
                            Put(gr[gi] - Vector3.Cross(Vector3.up, gdir2) * 4.5f + Vector3.up * 0.6f, gdir2, 30f);
                            yield return new WaitForSeconds(1.5f);
                            Capture("79b_corniche_gulfroad");
                            Put(new Vector3(-430f, 0.6f, 1215f), Vector3.left, 0f);
                            yield return new WaitForSeconds(1.2f);
                            Capture("79c_corniche_harbour");
                            Put(CornicheBuilder.TowersPark + new Vector3(0f, 0.6f, -60f), Vector3.forward, 0f);
                            yield return new WaitForSeconds(1.2f);
                            Capture("79d_corniche_towers");
                            cOk = car.transform.position.y > -1f;   // still on the ground (no holes)
                        }
                        Debug.Log($"[Corniche] {(cOk ? "PASS" : "FAIL")} built: road points {gr.Count}, car y {car.transform.position.y:F2}");
                    }

                    // ---- the farms: the country road, the gravel loop, a palm grove, greenhouses
                    {
                        bool fOk = FarmsBuilder.Loop.Count > 50;
                        if (fOk)
                        {
                            Put(new Vector3(-900f, 0.6f, -3f), Vector3.left, 25f);
                            yield return new WaitForSeconds(1.5f);
                            Capture("80_farms_road");
                            Put(FarmsBuilder.Centre + new Vector3(330f, 0.6f, -120f), Vector3.forward, 20f);
                            yield return new WaitForSeconds(1.5f);
                            Capture("80b_farms_loop");
                            Put(FarmsBuilder.Centre + new Vector3(10f, 0.6f, 60f), Vector3.forward, 0f);
                            yield return new WaitForSeconds(1.2f);
                            Capture("80c_farms_middle");
                            fOk = car.transform.position.y > -1f;
                        }
                        Debug.Log($"[Farms] {(fOk ? "PASS" : "FAIL")} built: loop points {FarmsBuilder.Loop.Count}, car y {car.transform.position.y:F2}");
                    }

                    // ---- the suburb: the boulevard, the roundabout and its monument, the co-op
                    {
                        bool sOk = SuburbBuilder.Roads.Count > 8;
                        if (sOk)
                        {
                            Put(SuburbBuilder.Centre + new Vector3(-200f, 0.6f, -5f), Vector3.right, 25f);
                            yield return new WaitForSeconds(1.5f);
                            Capture("81_suburb_boulevard");
                            Put(SuburbBuilder.Centre + new Vector3(-5f, 0.6f, -70f), Vector3.forward, 15f);
                            yield return new WaitForSeconds(1.5f);
                            Capture("81b_suburb_roundabout");
                            Put(SuburbBuilder.Coop + new Vector3(0f, 0.6f, -80f), Vector3.forward, 0f);
                            yield return new WaitForSeconds(1.2f);
                            Capture("81c_suburb_coop");
                            Put(SuburbBuilder.Centre + new Vector3(150f, 0.6f, 200f), Vector3.back, 20f);
                            yield return new WaitForSeconds(1.2f);
                            Capture("81d_suburb_backstreet");
                            sOk = car.transform.position.y > -1f;
                        }
                        Debug.Log($"[Suburb] {(sOk ? "PASS" : "FAIL")} built: roads {SuburbBuilder.Roads.Count}, car y {car.transform.position.y:F2}");
                    }

                    // ---- the races: every route exists; a sprint on the Gulf Road and a speed-trap run start, with arches and rivals
                    {
                        var rts = new[] { "gulf_east", "gulf_full", "suburb_loop", "farms_loop", "desert" };
                        var counts = new System.Collections.Generic.List<string>(); bool rOk2 = true;
                        foreach (var id in rts) { var rr = RaceRoutes.Get(id); int n = rr != null ? rr.Count : 0; counts.Add(id + " " + n); rOk2 &= n > 40; }
                        Debug.Log($"[Race] {(rOk2 ? "PASS" : "FAIL")} routes: {string.Join(", ", counts)}");
                        float thr0 = CarInput.TouchThrottle;
                        foreach (var rid in new[] { "gulf_sprint", "rum_circuit", "gulf_traps", "rum_knockout", "farm_smash" })
                        {
                            var rev = Career.Get(rid);
                            var holder = new GameObject("DK_TestRace");
                            var er = holder.AddComponent<EventRunner>();
                            er.ev = rev; er.car = car; er.scorer = car.GetComponent<DriftScorer>(); er.hud = Object.FindAnyObjectByType<DriveHUD>();
                            er.pursuit = Object.FindAnyObjectByType<Pursuit>(); er.flow = GameFlow.I;
                            yield return new WaitForSeconds(1.5f);
                            int rivalsN = 0; foreach (var rr in Object.FindObjectsByType<RivalRacer>(FindObjectsSortMode.None)) rivalsN++;
                            bool arches = GameObject.Find("DK_Race") != null;
                            car.Body.isKinematic = false;
                            CarInput.TouchThrottle = 1f;
                            yield return new WaitForSeconds(3f);
                            Capture("82_race_" + rid);
                            string line = er.hud != null ? er.hud.MissionTime : "";
                            int cratesN = 0; foreach (var t in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (t.name == "Crate") cratesN++;
                            bool ok = arches && (rev.kind == Career.Kind.SpeedTrap ? true : rev.kind == Career.Kind.Smash ? cratesN > 60 : rivalsN == 3);
                            Debug.Log($"[Race] {(ok ? "PASS" : "FAIL")} {rid}: arches {arches}, rivals {rivalsN}, crates {cratesN}, hud '{line}'");
                            Object.Destroy(holder);
                            yield return null;
                            car.Body.isKinematic = false;
                        }
                        CarInput.TouchThrottle = thr0;
                    }
                    Put(hBeacon, Vector3.back, 0f);
                    yield return new WaitForSeconds(1.8f);
                    bool hStarted = Hunt.Running && !car.gameObject.activeSelf;
                    Debug.Log($"[Hunt] {(hStarted ? "PASS" : "FAIL")} start: from beacon {Hunt.Running}, car parked {!car.gameObject.activeSelf}, shells {hunt.shells}");
                    yield return new WaitForSeconds(0.8f);
                    hunt.SpawnFlock(9, false);
                    yield return new WaitForSeconds(1.6f);
                    Capture("79_hunt_flock");
                    // birds on the sand ahead: legs down, pecking; they lift off as the car comes near
                    hunt.SpawnGroundFlock(9, 55f);
                    yield return new WaitForSeconds(0.4f);
                    Hunt.CabinView = false;
                    yield return new WaitForSeconds(0.3f);
                    Capture("79f_hunt_ground");
                    int onSand = 0; foreach (var bt in hunt.Alive) { var lg = bt != null ? bt.Find("Legs") : null; if (lg != null && lg.gameObject.activeSelf) onSand++; }
                    yield return new WaitForSeconds(3.5f);
                    int stillDown = 0; foreach (var bt in hunt.Alive) { var lg = bt != null ? bt.Find("Legs") : null; if (lg != null && lg.gameObject.activeSelf) stillDown++; }
                    Capture("79g_hunt_outside");
                    Hunt.CabinView = true;
                    bool okGround = onSand >= 9 && stillDown == 0;
                    Debug.Log($"[Hunt] {(okGround ? "PASS" : "FAIL")} ground birds: on the sand {onSand}, still down after the car came near {stillDown}");
                    // aim at a bird and fire
                    int Aim()
                    {
                        Transform best = null; float bd = float.MaxValue;
                        foreach (var bt in hunt.Alive)
                        {
                            if (bt == null) continue;
                            var vp = hcam.WorldToViewportPoint(bt.position);
                            if (vp.z <= 0f || vp.z > Hunt.Range - 5f || vp.x < 0.08f || vp.x > 0.92f || vp.y < 0.3f || vp.y > 0.94f) continue;
                            if (vp.z < bd) { bd = vp.z; best = bt; }
                        }
                        if (best == null) return -1;
                        var v = hcam.WorldToViewportPoint(best.position);
                        hunt.sight = new Vector2(v.x, v.y);
                        return hunt.Fire();
                    }
                    int first = -1;
                    for (int tries = 0; tries < 30 && first <= 0; tries++) { first = Aim(); if (first <= 0) { if (hunt.Alive.Count == 0) hunt.SpawnFlock(9, false); yield return new WaitForSeconds(0.6f); } }
                    yield return new WaitForSeconds(0.15f);
                    Capture("79b_hunt_hit");
                    bool okShot = first >= 1 && hunt.birds >= 1 && hunt.shots >= 1;
                    // the pump: a second shot straight away is refused
                    // semi-automatic, but not faster than the action cycles: a second shot in the same instant is refused
                    // (tested within one frame: a slow CI frame can be longer than the 0.3 s cycle)
                    yield return new WaitForSeconds(0.4f);
                    hunt.Fire(); int shotsNow = hunt.shots; hunt.Fire(); bool pumpOk = hunt.shots == shotsNow;
                    Debug.Log($"[Hunt] {((okShot && pumpOk) ? "PASS" : "FAIL")} shoot: birds down {first}, total {hunt.birds}, shots {hunt.shots}, pump blocks a 2nd shot {pumpOk}");
                    // a double: two birds side by side, one shell
                    yield return new WaitForSeconds(0.6f);
                    int d0 = hunt.doubles;
                    {
                        var ray = hcam.ViewportPointToRay(new Vector3(0.5f, 0.66f, 0f));
                        Vector3 mid = ray.GetPoint(40f), gap = hcam.transform.right * 0.35f;
                        hunt.SpawnFlock(2, false);
                        System.Collections.Generic.List<Transform> two = new System.Collections.Generic.List<Transform>(); foreach (var bt in hunt.Alive) two.Add(bt);
                        if (two.Count >= 2) { two[two.Count - 1].position = mid + gap; two[two.Count - 2].position = mid - gap; }
                        hunt.sight = new Vector2(0.5f, 0.66f);
                        yield return null;
                        two = new System.Collections.Generic.List<Transform>(); foreach (var bt in hunt.Alive) two.Add(bt);
                        if (two.Count >= 2) { two[two.Count - 1].position = mid + gap; two[two.Count - 2].position = mid - gap; }
                        hunt.Fire();
                    }
                    bool okDouble = hunt.doubles == d0 + 1;
                    yield return new WaitForSeconds(0.2f);
                    Capture("79c_hunt_double");
                    Debug.Log($"[Hunt] {(okDouble ? "PASS" : "FAIL")} double: doubles {hunt.doubles}");
                    // empty the gun, it reloads by itself shell by shell
                    for (int k = 0; k < 8 && hunt.shells > 0; k++) { yield return new WaitForSeconds(0.6f); hunt.sight = new Vector2(0.5f, 0.9f); hunt.Fire(); }
                    bool emptied = hunt.shells == 0;
                    yield return new WaitForSeconds(0.9f);
                    Capture("79d_hunt_reload");
                    yield return new WaitForSeconds(2.2f);
                    bool okReload = emptied && hunt.shells == Hunt.MagSize;
                    Debug.Log($"[Hunt] {(okReload ? "PASS" : "FAIL")} reload: emptied {emptied}, back to {hunt.shells}/{Hunt.MagSize}");
                    // stress: an aim-bot plays 25 s, then the clock runs out
                    long cash0 = Wallet.Cash; int b0 = hunt.birds; int maxBirds = 0;
                    for (float t = 0f; t < 25f; t += 0.6f)
                    {
                        Aim();
                        int n = 0; foreach (var go in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (go.name == "Bird") n++;
                        maxBirds = Mathf.Max(maxBirds, n);
                        yield return new WaitForSeconds(0.6f);
                    }
                    int botBirds = hunt.birds - b0;
                    hunt.timeLeft = 0.5f;
                    yield return new WaitForSeconds(1.2f);
                    Capture("79e_hunt_results");
                    bool okRound = hunt.finished && !Hunt.Running && hunt.lastPay > 0 && Wallet.Cash >= cash0 + hunt.lastPay && Hunt.Best >= hunt.birds && botBirds >= 6 && maxBirds < 70;
                    Debug.Log($"[Hunt] {(okRound ? "PASS" : "FAIL")} round: bot got {botBirds} in 25 s, total {hunt.birds} birds from {hunt.shots} shots, paid {hunt.lastPay}, best {Hunt.Best}, most birds alive {maxBirds}");
                    hunt.Leave();
                    yield return new WaitForSeconds(0.5f);
                    var dcam = hcam != null ? hcam.GetComponent<DriftCamera>() : null;
                    bool okLeave = car.gameObject.activeSelf && (car.transform.position - hBeacon).magnitude < 4f && (dcam == null || dcam.enabled) && dhud.GetComponent<Canvas>().enabled;
                    Debug.Log($"[Hunt] {(okLeave ? "PASS" : "FAIL")} leave: car back {car.gameObject.activeSelf}, at beacon {(car.transform.position - hBeacon).magnitude:F1} m, camera back {(dcam == null || dcam.enabled)}, HUD back {dhud.GetComponent<Canvas>().enabled}");

                    // ---- online hunt: me (host) and three simulated players over a lossy loopback; one of them cheats
                    {
                        var hHub = new LoopbackHub();
                        var hTMe = hHub.Join("a_me", "أنا");
                        var hNets = new System.Collections.Generic.List<HuntNet>();
                        var hMe = HuntNet.Create(hTMe, hunt, false);
                        string[] hSimNames = { "بو فهد", "الذيب", "غشاش" };
                        for (int k = 0; k < 3; k++)
                        {
                            var hTk = hHub.Join(((char)('b' + k)) + "_sim", hSimNames[k]);
                            var hNk = HuntNet.Create(hTk, null, true);
                            if (k == 2) { hNk.botAccuracy = 1f; hNk.botCadence = 0.02f; }   // claims a bird every frame
                            hNets.Add(hNk);
                        }
                        for (int k = 0; k < 10; k++) { hHub.Pump(); yield return null; }
                        hMe.HostStart(30f);
                        int hRivals = 0;
                        for (float ht = 0f; ht < 33f && hMe.phase != HuntNet.Phase.Results; ht += Time.deltaTime)
                        {
                            hHub.Pump();
                            if (ht > 1f && hunt.shells > 0 && Mathf.Repeat(ht, 0.6f) < Time.deltaTime) Aim();
                            if (ht > 12f && ht - Time.deltaTime <= 12f)
                            {
                                foreach (var hTr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (hTr.name.StartsWith("Rival_")) hRivals++;
                                Capture("79h_hunt_online");
                            }
                            yield return null;
                        }
                        for (int k = 0; k < 30; k++) { hHub.Pump(); yield return null; }
                        Capture("79i_hunt_online_results");
                        bool hAgree = true;
                        foreach (var hNk in hNets) foreach (var hkv in hMe.counts) if (!hNk.counts.TryGetValue(hkv.Key, out var hc) || hc != hkv.Value) hAgree = false;
                        int hCheat = hMe.counts.TryGetValue("d_sim", out var hCc) ? hCc : 0, hMine = hMe.MyBirds;
                        bool okHuntOnline = hMe.phase == HuntNet.Phase.Results && hunt.finished && hMe.counts.Count == 4 && hRivals == 3 && hAgree
                                        && hMe.RejectedHits > 0 && hMine > 0 && hunt.lastPay >= Hunt.RankCash[3];
                        Debug.Log($"[Hunt] {(okHuntOnline ? "PASS" : "FAIL")} online 4: me {hMine}, sims {string.Join("/", hNets.ConvertAll(hx => (hMe.counts.TryGetValue(hx.transport.LocalId, out var hv) ? hv : -1).ToString()))}, cheater capped (rejected {hMe.RejectedHits}, kept {hCheat}), all phones hAgree {hAgree}, rival cars {hRivals}, paid {hunt.lastPay}, rank points {HuntRank.Points} {HuntRank.NameAr}");
                        hunt.Leave();
                        hMe.Leave(); foreach (var hNk in hNets) if (hNk != null) Object.Destroy(hNk.gameObject);
                        yield return null;
                    }
                    car.Body.linearVelocity = Vector3.zero;
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -140f), Quaternion.identity); Physics.SyncTransforms();
                    yield return new WaitForSeconds(0.5f);
                }

                // ---- police: a hard manhunt (roadblocks, coordinated patrols), a bust and an easy escape
                {
                    var pu = Object.FindAnyObjectByType<Pursuit>();
                    var phud = Object.FindAnyObjectByType<DriveHUD>();
                    bool? ended = null;
                    System.Action<bool> onEnd = e => ended = e;
                    pu.OnEnd += onEnd;
                    pu.Cleanup(); pu.allowHeat = false;
                    pu.difficulty = 2; pu.roadblocks = true; pu.startHeat = 3;
                    car.Body.isKinematic = false;
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -380f), Quaternion.identity); Physics.SyncTransforms();
                    pu.ForceStart();
                    float drive = 0f; bool blockAhead = false; int maxPatrols = 0; var roles = new System.Collections.Generic.HashSet<Pursuit.Role>();
                    for (float t = 0f; t < 21f && ended == null; t += Time.deltaTime)
                    {
                        // cruise up the avenue; loop back to the south end before the top
                        drive += Time.deltaTime;
                        if (car.transform.position.z > 300f) { car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -380f), Quaternion.identity); Physics.SyncTransforms(); }
                        car.Body.linearVelocity = Vector3.forward * 20f; car.Body.angularVelocity = Vector3.zero;
                        car.transform.rotation = Quaternion.identity;
                        maxPatrols = Mathf.Max(maxPatrols, pu.PatrolCount);
                        for (int i = 0; i < pu.PatrolCount; i++) roles.Add(pu.RoleOf(i));
                        if (!blockAhead && pu.RoadblockCount > 0) blockAhead = Vector3.Dot(pu.RoadblockPos(0) - car.transform.position, Vector3.forward) > 30f;
                        // keep them off the player's bumper so the hunt runs its course
                        for (int i = 0; i < pu.PatrolCount; i++) { var po = pu.PatrolObject(i); if (po != null && Vector3.Distance(po.transform.position, car.transform.position) < 9f) po.transform.position -= Vector3.forward * 20f; }
                        yield return null;
                    }
                    bool okHunt = ended == null && maxPatrols >= 3 && roles.Count >= 3 && blockAhead && phud.Heat >= 3;
                    Debug.Log($"[Police] {(okHunt ? "PASS" : "FAIL")} manhunt: {maxPatrols} patrols, {roles.Count} roles ({string.Join(",", roles)}), roadblock ahead {blockAhead}, heat {phud.Heat}");
                    // through the roadblock's gap: look at it, then come out the far side
                    if (pu.RoadblockCount > 0)
                    {
                        Vector3 bp = pu.RoadblockPos(0), al = pu.RoadblockAlong(0);
                        car.transform.SetPositionAndRotation(bp - al * 30f + Vector3.up * 0.6f, Quaternion.LookRotation(al)); car.Body.linearVelocity = al * 8f; Physics.SyncTransforms();
                        for (int i = 0; i < pu.PatrolCount; i++) { var po = pu.PatrolObject(i); if (po != null) po.transform.position = bp - al * 90f + Vector3.up * 0.6f; }
                        yield return new WaitForSeconds(1.0f);
                        Capture("77_police_roadblock");
                        car.transform.SetPositionAndRotation(bp + al * 12f + Vector3.up * 0.6f, Quaternion.LookRotation(al)); Physics.SyncTransforms();
                        yield return new WaitForSeconds(0.3f);
                    }
                    bool okPass = pu.RoadblocksPassed >= 1;
                    Debug.Log($"[Police] {(okPass ? "PASS" : "FAIL")} roadblock: passed {pu.RoadblocksPassed}");
                    // stop next to a patrol: busted within the hard bust time
                    var p0 = pu.PatrolObject(0);
                    car.Body.linearVelocity = Vector3.zero;
                    float bustT = 0f;
                    for (float t = 0f; t < 6f && ended == null; t += Time.deltaTime)
                    {
                        car.Body.linearVelocity = Vector3.zero;
                        if (p0 != null) { var prb = p0.GetComponent<Rigidbody>(); Vector3 bustAt = car.transform.position + car.transform.right * 4f; if (prb != null) { prb.position = bustAt; prb.linearVelocity = Vector3.zero; } p0.transform.position = bustAt; Physics.SyncTransforms(); }
                        bustT = t;
                        yield return null;
                    }
                    bool okBust = ended == false && bustT < pu.BustTime + 1.2f && pu.PatrolCount == 0;
                    Debug.Log($"[Police] {(okBust ? "PASS" : "FAIL")} bust: busted {ended == false} after {bustT:F1} s (hard limit {pu.BustTime:F1} s), patrols cleared {pu.PatrolCount == 0}");
                    yield return new WaitForSeconds(3f);   // the impound

                    // easy chase: get far enough away and hold it
                    ended = null;
                    pu.difficulty = 0; pu.roadblocks = false; pu.startHeat = 1;
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -140f), Quaternion.identity); Physics.SyncTransforms();
                    pu.ForceStart();
                    yield return new WaitForSeconds(1.5f);
                    car.transform.SetPositionAndRotation(new Vector3(5f, 0.6f, -900f), Quaternion.identity); car.Body.linearVelocity = Vector3.zero; Physics.SyncTransforms();
                    float escT = 0f;
                    for (float t = 0f; t < 12f && ended == null; t += Time.deltaTime) { escT = t; car.Body.linearVelocity = Vector3.zero; yield return null; }
                    bool okEsc = ended == true && pu.MaxPatrols == 2;
                    Debug.Log($"[Police] {(okEsc ? "PASS" : "FAIL")} escape (easy): escaped {ended == true} after {escT:F1} s; easy allows {pu.MaxPatrols} patrols, hard allows 4");
                    var mh = Career.Get("salwa_manhunt"); var rbk = Career.Get("salwa_roadblock"); var hd = Career.Get("salwa_hotdrop");
                    bool okList = mh != null && rbk != null && hd != null && mh.difficulty == 2 && mh.police == 2 && rbk.police == 1 && hd.police == 3 && hd.dest != Vector3.zero;
                    Debug.Log($"[Police] {(okList ? "PASS" : "FAIL")} mission list: roadblock, hot delivery, manhunt present with their difficulty");
                    pu.OnEnd -= onEnd;
                    pu.Cleanup(); pu.difficulty = 1; pu.startHeat = 1; pu.roadblocks = false;
                    phud.InPursuit = false;
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -140f), Quaternion.identity); car.Body.linearVelocity = Vector3.zero; Physics.SyncTransforms();
                    yield return new WaitForSeconds(0.5f);
                }

                // ---- the radio: every station plays, tracks move on, a chase takes over and hands back, off restores the drive music
                {
                    while (Radio.Current != -1) Radio.Next();
                    bool okSt = true; var heard = new System.Collections.Generic.List<string>();
                    for (int st = 0; st < Radio.Stations.Length; st++)
                    {
                        string label = Radio.Next();
                        yield return new WaitForSeconds(0.4f);
                        bool on = Radio.Current == st && Radio.NowPlaying != null && Sfx.IsPlaying(Radio.NowPlaying) && System.Array.IndexOf(Radio.Stations[st].tracks, Radio.NowPlaying) >= 0;
                        okSt &= on; heard.Add(Radio.NowPlaying ?? "none");
                        if (st == 1) Capture("78_radio");
                    }
                    Debug.Log($"[Radio] {(okSt ? "PASS" : "FAIL")} stations: {string.Join(", ", heard)}");
                    string before = Radio.NowPlaying;
                    Radio.EndTrackNow(); Radio.Tick();
                    yield return new WaitForSeconds(0.2f);
                    bool okNext = Radio.NowPlaying != null && Radio.NowPlaying != before && Sfx.IsPlaying(Radio.NowPlaying);
                    Debug.Log($"[Radio] {(okNext ? "PASS" : "FAIL")} next track: {before} -> {Radio.NowPlaying}");
                    Sfx.Music("mus_pursuit", 0.2f);
                    bool chase = Sfx.IsPlaying("mus_pursuit");
                    Sfx.Music("mus_drive_day", 0.2f);
                    bool okBack = chase && Sfx.IsPlaying(Radio.NowPlaying) && System.Array.IndexOf(Radio.Stations[Radio.Current].tracks, Radio.NowPlaying) >= 0;
                    Debug.Log($"[Radio] {(okBack ? "PASS" : "FAIL")} chase music then back to the station ({Radio.NowPlaying})");
                    Radio.Next();   // off
                    yield return new WaitForSeconds(0.2f);
                    bool okOff = Radio.Current == -1 && Sfx.IsPlaying("mus_drive_day");
                    Debug.Log($"[Radio] {(okOff ? "PASS" : "FAIL")} off: drive music back {okOff}");
                }
            }

            // ---- store logic: season points from play, levels, claims, the pass gate, the perks' cash boost, pearls for cash
            {
                PlayerPrefs.DeleteKey("dk_doubler"); PlayerPrefs.DeleteKey("dk_card_until"); PlayerPrefs.DeleteKey("dk_card_day");
                Season.NowOverride = new System.DateTime(2027, 2, 1, 12, 0, 0, System.DateTimeKind.Utc);   // a fresh season for the test
                Perks.NowOverride = Season.NowOverride;
                int sn = Season.Number;
                long c0 = Wallet.Cash, x0 = Season.Xp;
                Wallet.Add(12340, 0);
                bool okXp = Wallet.Cash == c0 + 12340 && Season.Xp == x0 + 1234 && Season.Level == 1;
                long c1 = Wallet.Cash;
                bool freeOk = Season.Claim(1, false) && Wallet.Cash == c1 + Season.Free(1).cash && !Season.Claim(1, false);
                bool gate = !Season.Claim(1, true);   // no pass yet
                Season.GrantPass();
                long p0 = Customs.Pearls;
                bool passOk = Season.Claim(1, true) && !Season.Claim(2, true);   // level 2 not reached
                bool okSeason = okXp && freeOk && gate && passOk && Season.HasPass && sn >= 2 && Season.DaysLeft > 0 && Season.DaysLeft <= 42;
                Debug.Log($"[Store] {(okSeason ? "PASS" : "FAIL")} season {sn}: xp from play {okXp}, free claim once {freeOk}, pass gated {gate}, pass claim {passOk}, days left {Season.DaysLeft}, pass pearls total {Season.PassPearlsTotal}");
                // perks: doubler x2, card x1.25 and its daily pearls once a day
                Perks.Doubler = true;
                long c2 = Wallet.Cash; Wallet.Add(1000, 0); bool dbl = Wallet.Cash == c2 + 2000;
                Perks.CardUntil = Season.NowOverride.Value.AddDays(30);
                long c3 = Wallet.Cash; Wallet.Add(1000, 0); bool both = Wallet.Cash == c3 + 2500;
                long p1 = Customs.Pearls; bool daily = Perks.ClaimCardDaily() && Customs.Pearls == p1 + Perks.CardDaily && !Perks.ClaimCardDaily();
                Perks.NowOverride = Season.NowOverride.Value.AddDays(1);
                bool nextDay = Perks.ClaimCardDaily();
                Perks.NowOverride = Season.NowOverride.Value.AddDays(31);
                bool expired = !Perks.CardActive && !Perks.ClaimCardDaily() && Perks.CashBoost == 2f;
                long c4 = Wallet.Cash; Wallet.Add(-500, 0); bool spendPlain = Wallet.Cash == c4 - 500;
                bool okPerks = dbl && both && daily && nextDay && expired && spendPlain;
                Debug.Log($"[Store] {(okPerks ? "PASS" : "FAIL")} perks: doubler x2 {dbl}, with card x2.5 {both}, card daily once {daily}, next day {nextDay}, expires {expired}, spending not boosted {spendPlain}");
                // pearls for cash
                Customs.AddPearls(150 - Customs.Pearls);
                long c5 = Wallet.Cash;
                bool swap = Perks.Swap(0) && Customs.Pearls == 50 && Wallet.Cash == c5 + Perks.Swaps[0].cash && !Perks.Swap(0);
                Debug.Log($"[Store] {(swap ? "PASS" : "FAIL")} swap: 100 pearls -> {Perks.Swaps[0].cash} cash, refused when short {swap}");
                Perks.Doubler = false; PlayerPrefs.DeleteKey("dk_card_until");
                Season.NowOverride = null; Perks.NowOverride = null;
            }

            // Showroom angles of the car itself (front three-quarter, rear three-quarter, side).
            var rb = car.Body;
            rb.isKinematic = true;
            car.transform.SetPositionAndRotation(new Vector3(-3f, car.transform.position.y, -300f), Quaternion.Euler(0f, 20f, 0f));
            yield return null;
            var cam = new GameObject("PreviewCam").AddComponent<Camera>();
            cam.fieldOfView = 34f;
            CrowdSystem.ViewOverride = cam;   // the crowd shows and animates for this camera
            cam.farClipPlane = 2300f;         // same reach as the game camera (Kuwait Towers ~1.5 km away)
            var main = Camera.main;
            if (main != null) { cam.backgroundColor = main.backgroundColor; cam.clearFlags = main.clearFlags; }
            Vector3 c = car.transform.position + Vector3.up * 0.7f;
            (string name, Vector3 off)[] angles =
            {
                ("20_car_front34", car.transform.TransformDirection(new Vector3(3.6f, 0.9f, 5.6f))),
                ("21_car_rear34", car.transform.TransformDirection(new Vector3(-3.8f, 1.1f, -5.4f))),
                ("22_car_side", car.transform.TransformDirection(new Vector3(7.2f, 0.6f, 0.2f))),
                ("23_car_wheel", car.transform.TransformDirection(new Vector3(2.2f, 0.1f, 2.6f))),
            };
            foreach (var a in angles)
            {
                cam.transform.position = c + a.off;
                cam.transform.LookAt(a.name == "23_car_wheel" ? car.transform.TransformPoint(new Vector3(0.75f, 0.35f, 1.4f)) : c);
                yield return null;
                CaptureWith(cam, a.name, false);
            }

            // Street-level realism checks: a residential street of villas, the avenue, the dallah roundabout.
            (string name, Vector3 pos, Vector3 look)[] streets =
            {
                ("15_street_villas", new Vector3(-140f, 1.5f, -162f), new Vector3(-60f, 3.5f, -158f)),
                ("16_street_gate", new Vector3(-120f, 1.4f, -78f), new Vector3(-112f, 2.6f, -70f)),
                ("17_avenue", new Vector3(4f, 2.2f, -200f), new Vector3(-6f, 3f, -90f)),
                ("18_roundabout", new Vector3(30f, 4f, -32f), new Vector3(0f, 5f, 0f)),
                ("19_mosque", new Vector3(6f, 2.2f, -100f), new Vector3(-26f, 8f, -122f)),
                ("19b_shops", new Vector3(-6f, 2f, -104f), new Vector3(18f, 3f, -122f)),
                ("40_desert_highway", new Vector3(8f, 2.2f, -640f), new Vector3(40f, 2f, -820f)),
                ("41_desert_camp", new Vector3(10f, 3.5f, -1680f), new Vector3(-14f, 1f, -1734f)),
                ("42_kuwait_towers", new Vector3(4f, 2.2f, 380f), SalwaBlockBuilder.TowersPos + new Vector3(-30f, 70f, 0f)),
                ("18b_arena_above", new Vector3(-38f, 26f, -52f), new Vector3(0f, 0f, 2f)),
                ("18d_baqala", new Vector3(18f, 1.7f, 16f), new Vector3(34f, 2.2f, 34f)),
            };
            cam.fieldOfView = 62f;
            foreach (var s in streets)
            {
                cam.transform.position = s.pos;
                cam.transform.LookAt(s.look);
                yield return null;
                CaptureWith(cam, s.name, false);
            }

            // The crowd: the group nearest the dallah roundabout, seen from the road
            {
                Transform best = null;
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.name == "CrowdGroup" && (best == null || t.position.sqrMagnitude < best.position.sqrMagnitude)) best = t;
                if (best != null)
                {
                    Vector3 toC = (-best.position).normalized; toC.y = 0f;
                    cam.transform.position = best.position + toC * 14f + Vector3.up * 1.8f;
                    cam.transform.LookAt(best.position + Vector3.up * 1.2f);
                    yield return null;
                    CaptureWith(cam, "43_crowd", false);
                    // close up, idle, then the same people when a big slide goes past (excitement forced on)
                    cam.transform.position = best.position + toC * 6.5f + Vector3.up * 1.6f;
                    cam.transform.LookAt(best.position + Vector3.up * 1.35f);
                    yield return new WaitForSeconds(1f);
                    CaptureWith(cam, "43b_crowd_close", false);
                    CrowdSystem.ForceExcite = 1f;
                    yield return new WaitForSeconds(2.2f);
                    CaptureWith(cam, "43c_crowd_cheer", false);
                    CrowdSystem.ForceExcite = -1f;
                    int people = 0; foreach (var g in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) if (g.name.StartsWith("Person_")) people++;
                    Debug.Log("[Preview] crowd people " + people);
                    if (people < 40) Debug.LogError("[Preview] FAIL crowd too small: " + people);
                }
                else Debug.LogWarning("[Preview] no crowd groups");
            }

            // Overview of the whole district from above (layout check).
            {
                var top = new GameObject("OverviewCam").AddComponent<Camera>();
                top.orthographic = true; top.orthographicSize = 260f;
                top.transform.position = new Vector3(0f, 400f, 0f);
                top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                top.farClipPlane = 800f;
                yield return null;
                CaptureWith(top, "05_overview", false);
                Object.Destroy(top.gameObject);
            }

            // Repair job car: a customer's taxi built as a drivable car (traffic body + physics), driven a few seconds.
            {
                var taxi = CarFactory.Build("tr_taxi", new Vector3(-95f, 0.6f, -120f), Quaternion.identity);
                if (taxi != null)
                {
                    var ti = taxi.GetComponent<CarInput>(); ti.ai = true; ti.aiThrottle = 0.7f;
                    foreach (var c2 in taxi.GetComponents<MonoBehaviour>()) if (c2 is EngineAudio || c2 is TyreAudio) Object.Destroy(c2);
                    yield return new WaitForSeconds(2.5f);
                    var tc = new GameObject("TaxiCam").AddComponent<Camera>();
                    tc.fieldOfView = 55f;
                    tc.transform.position = taxi.transform.TransformPoint(new Vector3(2.5f, 2.2f, -7.5f));
                    tc.transform.LookAt(taxi.transform.position + Vector3.up * 0.8f);
                    yield return null;
                    CaptureWith(tc, "50_job_taxi", false);
                    Debug.Log($"[Preview] taxi speed {taxi.GetComponent<DriftCarController>().SpeedKmh:F0} km/h at {taxi.transform.position}");
                    Object.Destroy(tc.gameObject); Object.Destroy(taxi);
                }
            }

            // Stress test: boxed in front and back while flooring it, then upside down. The StuckGuard must free the car both times.
            {
                rb.isKinematic = false;
                car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -250f), Quaternion.identity);
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                var front = GameObject.CreatePrimitive(PrimitiveType.Cube); front.transform.position = new Vector3(-3f, 1f, -246.6f); front.transform.localScale = new Vector3(4f, 2f, 1f);
                var back = GameObject.CreatePrimitive(PrimitiveType.Cube); back.transform.position = new Vector3(-3f, 1f, -253.4f); back.transform.localScale = new Vector3(4f, 2f, 1f);
                yield return new WaitForSeconds(0.5f);
                Vector3 before = car.transform.position;
                CarInput.TouchThrottle = 1f;
                yield return new WaitForSeconds(3.2f);
                CarInput.TouchThrottle = 0f;
                float moved = Vector3.Distance(before, car.transform.position);
                Debug.Log($"[StressTest] boxed-in: moved {moved:F1} m -> {(moved > 3f ? "PASS (freed)" : "FAIL (still stuck)")}");
                Object.Destroy(front); Object.Destroy(back);
                yield return new WaitForSeconds(0.5f);
                car.transform.SetPositionAndRotation(car.transform.position + Vector3.up * 1.5f, Quaternion.Euler(0f, 0f, 180f));
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                yield return new WaitForSeconds(2.6f);
                float up = Vector3.Dot(car.transform.up, Vector3.up);
                Debug.Log($"[StressTest] flipped: up {up:F2} -> {(up > 0.9f ? "PASS (upright)" : "FAIL (still flipped)")}");
            }

            // Wall test (the reported glitch): slide into a real villa wall, then try to back out.
            // First with the StuckGuard off, to see whether the bare physics traps the car, then with it on.
            {
                var guard = car.GetComponent<StuckGuard>();
                Vector3 street = new Vector3(-140f, 0.6f, -162f);
                Vector3 wallDir = Vector3.zero; float wallDist = 99f;
                foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    if (Physics.Raycast(street + Vector3.up * 0.4f, d, out var wh, 30f, ~((1 << 2) | (1 << 29)), QueryTriggerInteraction.Ignore) && wh.distance < wallDist) { wallDist = wh.distance; wallDir = d; }
                Debug.Log($"[StressTest] wall at {wallDist:F1} m towards {wallDir}");
                for (int pass = 0; pass < 2 && wallDir != Vector3.zero; pass++)
                {
                    if (guard != null) guard.enabled = pass == 1;
                    car.transform.SetPositionAndRotation(street - wallDir * Mathf.Max(0f, 14f - wallDist), Quaternion.LookRotation(Quaternion.AngleAxis(25f, Vector3.up) * wallDir));
                    rb.linearVelocity = car.transform.forward * 14f; rb.angularVelocity = Vector3.zero;
                    CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0.6f;
                    yield return new WaitForSeconds(2.0f);
                    CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
                    Debug.Log($"[StressTest] pass {pass}: after hitting wall pos {car.transform.position} up {Vector3.Dot(car.transform.up, Vector3.up):F2} grounded {car.GroundedCount} gear {car.Gear} speed {car.SpeedKmh:F1}");
                    Vector3 hitPos = car.transform.position;
                    CarInput.TouchBrake = 1f;   // automatic gearbox: holding the brake when stopped engages reverse
                    yield return new WaitForSeconds(3.0f);
                    CarInput.TouchBrake = 0f;
                    float back = Vector3.Distance(hitPos, car.transform.position);
                    Debug.Log($"[StressTest] pass {pass} ({(pass == 0 ? "guard off" : "guard on")}): reversed {back:F1} m, gear {car.Gear}, grounded {car.GroundedCount} -> {(back > 2f ? "PASS" : "STUCK")}");
                }
                if (guard != null) guard.enabled = true;
            }

            // Spin tests, driven like a player with the default assist (0.5): gas and steering only, no handbrake.
            // A car may slide big but must not spin all the way round.
            {
                float keepAssist = car.counterSteerAssist;
                car.counterSteerAssist = GameSettings.Assist;   // what players start with
                var cases = new (string name, float startKmh, float steer, float secs)[]
                {
                    ("gas + half steer at 45 km/h", 45f, 0.6f, 3f),
                    ("gas + full steer at 45 km/h", 45f, 1f, 3f),
                    ("gas + full steer from a stop", 0f, 1f, 3f),
                    ("gas + full steer at 70 km/h", 70f, 1f, 3f),
                };
                foreach (var sc in cases)
                {
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -300f), Quaternion.identity);
                    var twS = car.GetComponent<TyreWear>(); if (twS != null) twS.Refit();          // each case on fresh tyres (wear from earlier tests would skew it)
                    var dmS = car.GetComponent<VehicleDamage>(); if (dmS != null) dmS.Repair();
                    rb.linearVelocity = car.transform.forward * (sc.startKmh / 3.6f); rb.angularVelocity = Vector3.zero;
                    CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false; CarInput.TouchBrake = 0f;
                    for (int k = 0; k < 10; k++) yield return new WaitForFixedUpdate();
                    CarInput.TouchThrottle = 1f; CarInput.TouchSteer = sc.steer;
                    float turned = 0f, maxA = 0f;
                    int n = Mathf.RoundToInt(sc.secs / Time.fixedDeltaTime);
                    for (int k = 0; k < n; k++)
                    {
                        yield return new WaitForFixedUpdate();
                        turned += Vector3.Dot(car.Body.angularVelocity, Vector3.up) * Time.fixedDeltaTime * Mathf.Rad2Deg;
                        if (car.SpeedKmh > 10f) maxA = Mathf.Max(maxA, Mathf.Abs(car.DriftAngle));
                    }
                    bool ok = maxA < 88f && Mathf.Abs(turned) < 330f || (sc.startKmh == 0f && Mathf.Abs(turned) < 360f);
                    Debug.Log($"[StressTest] spin '{sc.name}': max angle {maxA:F0}, turned {turned:F0} deg in {sc.secs:F0} s, speed {car.SpeedKmh:F0} -> {(ok ? "PASS" : "FAIL (spun)")}");
                    if (sc.steer == 1f && sc.startKmh == 45f) Capture("19_gas_slide");
                }
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
                // and the handbrake held a whole second (a player, not a tap)
                car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -300f), Quaternion.identity);
                rb.linearVelocity = car.transform.forward * (60f / 3.6f); rb.angularVelocity = Vector3.zero;
                for (int k = 0; k < 10; k++) yield return new WaitForFixedUpdate();
                CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 1f; CarInput.TouchHandbrake = true;
                float hbTurn = 0f, hbMax = 0f;
                for (int k = Mathf.RoundToInt(3f / Time.fixedDeltaTime); k > 0; k--)
                {
                    if (k == Mathf.RoundToInt(2f / Time.fixedDeltaTime)) CarInput.TouchHandbrake = false;   // held 1 s
                    yield return new WaitForFixedUpdate();
                    hbTurn += Vector3.Dot(car.Body.angularVelocity, Vector3.up) * Time.fixedDeltaTime * Mathf.Rad2Deg;
                    if (car.SpeedKmh > 10f) hbMax = Mathf.Max(hbMax, Mathf.Abs(car.DriftAngle));
                }
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false;
                Debug.Log($"[StressTest] spin 'handbrake held 1 s + gas + full steer at 60 km/h': max angle {hbMax:F0}, turned {hbTurn:F0} deg -> {(hbMax < 88f && Mathf.Abs(hbTurn) < 330f ? "PASS" : "FAIL (spun)")}");
                car.counterSteerAssist = keepAssist;
            }

            // Nitro test (the shop shots fitted nitro stage 2): a run up the avenue with and without the boost.
            if (car.nitroCapacity > 0f)
            {
                car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -300f), Quaternion.identity);
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                yield return new WaitForSeconds(0.5f);
                CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0f; CarInput.TouchNitro = false;
                yield return new WaitForSeconds(2f);
                float plain = car.SpeedKmh;
                car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -300f), Quaternion.identity);
                rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                car.nitroLeft = car.nitroCapacity;
                yield return new WaitForSeconds(0.5f);
                CarInput.TouchNitro = true;
                bool seen = false;
                for (float t = 0f; t < 2f; t += Time.deltaTime) { seen |= car.NitroActive; yield return null; }
                float boosted = car.SpeedKmh;
                Capture("18_nitro");
                CarInput.TouchNitro = false; CarInput.TouchThrottle = 0f;
                Debug.Log($"[StressTest] nitro: {(seen && boosted > plain + 3f ? "PASS" : "FAIL")} 2 s from rest {plain:F0} km/h plain vs {boosted:F0} km/h with nitro, left {car.nitroLeft:F1}/{car.nitroCapacity:F0} s");
            }

            // Tyre test: a fresh standing burnout heats the rears; then a nearly worn tyre is cooked until it blows.
            {
                var tw = car.GetComponent<TyreWear>();
                if (tw != null)
                {
                    tw.Refit();
                    car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -330f), Quaternion.identity);
                    rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                    yield return new WaitForSeconds(0.4f);
                    CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 1f;   // a donut: max wheelspin and slide
                    yield return new WaitForSeconds(4f);
                    Debug.Log($"[StressTest] tyres after 4 s donut: heat {tw.Heat(2):F2}/{tw.Heat(3):F2} health {tw.health[2]:F2}/{tw.health[3]:F2} spin {car.RearSpin:F1} grip {car.wheels[2].gripMul:F2}");
                    Capture("16_hot_tyres");
                    tw.health[2] = 0.04f; tw.health[3] = 0.04f; tw.heat[2] = 0.95f; tw.heat[3] = 0.95f;
                    yield return new WaitForSeconds(2.5f);
                    Debug.Log($"[StressTest] tyre blowout: {(tw.Blown(2) || tw.Blown(3) ? "PASS (blown)" : "FAIL (no blowout)")} grip {car.wheels[2].gripMul:F2}/{car.wheels[3].gripMul:F2}");
                    Capture("17_blowout_sparks");
                    CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
                    tw.Refit();
                    Debug.Log($"[StressTest] refit: grip {car.wheels[2].gripMul:F2} blown {tw.Blown(2)}");
                }
            }

            // Night, if the world supports it.
            if (PreviewHooks.SetNight != null)
            {
                Object.Destroy(cam.gameObject);
                rb.isKinematic = false;
                car.transform.SetPositionAndRotation(new Vector3(-3f, 0.6f, -390f), Quaternion.identity);
                rb.linearVelocity = car.transform.forward * 16f;
                PreviewHooks.SetNight(true);
                yield return new WaitForSeconds(0.5f);
                CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0.8f; CarInput.TouchHandbrake = true;
                yield return new WaitForSeconds(0.4f);
                CarInput.TouchHandbrake = false; CarInput.TouchSteer = 0.3f;
                yield return new WaitForSeconds(1.6f);
                Capture("30_night_drift");
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            }

            PreviewHooks.Active = false;
            Debug.Log("[Preview] done");
        }

        /// M1, the feel: no judder (a fixed-frame-time drive with traffic), the لقطة, the meet at the roundabout,
        /// the live star bar and the results breakdown, and the scripted first night.
        /// ci/m1_only on the run branch: skip the long tour, run only the M1 tests.
        static bool M1Only => File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "../../ci/m1_only")));

        [UnityTest, Timeout(4500000)]   // the CI renderer compiles the rain and night shaders on first sight
        public IEnumerator M1FirstNight()
        {
            if (ReelCapture.On) yield break;
            if (StagesOnly) yield break;
            Directory.CreateDirectory(OutDir);
            if (GameFlow.I == null) { PreviewHooks.Active = true; GameBootstrap.Boot(); yield return new WaitForSeconds(1f); }
            var flow = GameFlow.I;
            PreviewHooks.Active = false;   // the لقطة and crowd behave as in the game
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false; CarInput.TouchBrake = 0f;
            Time.timeScale = 1f;
            flow.StartDrive("shaheen", false);
            yield return new WaitForSeconds(2.5f);
            var car = Object.FindAnyObjectByType<DriftCarController>();
            Assert.IsNotNull(car, "no car");
            var rb = car.Body;
            var cam = flow.driftCam;
            void Put(Vector3 at, float yaw, float kmh)
            {
                rb.linearVelocity = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * kmh / 3.6f; rb.angularVelocity = Vector3.zero;
                car.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                Physics.SyncTransforms();
                cam.Snap();
            }

            // ---- 1. Jank: a fixed 60 fps frame time (two physics steps a frame), a drive and a slide past traffic.
            {
                Time.captureDeltaTime = 1f / 60f;
                Put(new Vector3(-3f, 0.6f, -330f), 0f, 40f);
                for (int w = 0; w < 30; w++) yield return null;   // settle behind the car
                var traffic = new System.Collections.Generic.List<Transform>();
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    if (t.parent != null && t.parent.name == "DK_Traffic" && t.gameObject.activeInHierarchy) traffic.Add(t);
                var lastT = new Vector3[traffic.Count];
                for (int i = 0; i < traffic.Count; i++) lastT[i] = traffic[i].position;
                int trafficStalls = 0, trafficMoves = 0;
                var camSteps = new System.Collections.Generic.List<float>();
                var carSteps = new System.Collections.Generic.List<float>();
                Vector3 lastCam = cam.transform.position, lastCar = car.transform.position;
                float worstFrame = 0f;
                CarInput.TouchThrottle = 1f;
                for (int f = 0; f < 300; f++)
                {
                    if (f == 120) { CarInput.TouchSteer = 1f; CarInput.TouchHandbrake = true; }
                    if (f == 141) { CarInput.TouchHandbrake = false; CarInput.TouchSteer = -0.2f; }
                    if (f == 230) CarInput.TouchSteer = 0f;
                    float r0 = Time.realtimeSinceStartup;
                    yield return null;
                    worstFrame = Mathf.Max(worstFrame, Time.realtimeSinceStartup - r0);
                    camSteps.Add((cam.transform.position - lastCam).magnitude); lastCam = cam.transform.position;
                    carSteps.Add((car.transform.position - lastCar).magnitude); lastCar = car.transform.position;
                    for (int i = 0; i < traffic.Count; i++)
                    {
                        if (traffic[i] == null) continue;
                        float d = (traffic[i].position - lastT[i]).magnitude; lastT[i] = traffic[i].position;
                        if (f > 5 && d < 0.0005f && Vector3.Distance(traffic[i].position, car.transform.position) < 400f) { /* parked or waiting: only a stall if it moved the frame before and after */ }
                        if (d > 0.001f) trafficMoves++;
                    }
                    if (f == 180) Capture("90_jank_drive");
                }
                // a stall = a car that moved, then 0 for one frame, then moved again (the old judder)
                // measured as a second pass over a short window
                for (int i = 0; i < traffic.Count; i++) lastT[i] = traffic[i] != null ? traffic[i].position : Vector3.zero;
                var prevD = new float[traffic.Count];
                for (int f = 0; f < 90; f++)
                {
                    yield return null;
                    for (int i = 0; i < traffic.Count; i++)
                    {
                        if (traffic[i] == null) continue;
                        float d = (traffic[i].position - lastT[i]).magnitude; lastT[i] = traffic[i].position;
                        if (f > 1 && d < 0.0005f && prevD[i] > 0.05f) trafficStalls++;
                        prevD[i] = d;
                    }
                }
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
                // camera smoothness: the biggest frame-to-frame change in the camera's step, against its typical step
                float maxJump = 0f, mean = 0f;
                for (int i = 1; i < camSteps.Count; i++) { mean += camSteps[i]; maxJump = Mathf.Max(maxJump, Mathf.Abs(camSteps[i] - camSteps[i - 1])); }
                mean /= Mathf.Max(1, camSteps.Count - 1);
                float carJump = 0f; for (int i = 1; i < carSteps.Count; i++) carJump = Mathf.Max(carJump, Mathf.Abs(carSteps[i] - carSteps[i - 1]));
                bool okJ = maxJump < Mathf.Max(0.12f, mean * 0.6f) && trafficStalls == 0;
                Debug.Log($"[M1] {(okJ ? "PASS" : "FAIL")} jank: camera step {mean * 100f:F1} cm/frame, worst change {maxJump * 100f:F1} cm, car worst change {carJump * 100f:F1} cm, traffic cars {traffic.Count} moving samples {trafficMoves} stalls {trafficStalls}, fixed dt {Time.fixedDeltaTime * 1000f:F2} ms, slowest CI frame {worstFrame * 1000f:F0} ms");
                Time.captureDeltaTime = 0f;
            }

            // ---- 2. The لقطة: a third speed for a second, then back to full speed by itself.
            {
                Put(new Vector3(-3f, 0.6f, -300f), 0f, 70f);
                CarInput.TouchThrottle = 1f;
                yield return new WaitForSeconds(0.5f);
                CarInput.TouchSteer = 1f; CarInput.TouchHandbrake = true;
                yield return new WaitForSeconds(0.3f);
                CarInput.TouchHandbrake = false; CarInput.TouchSteer = 0f;
                yield return new WaitForSeconds(0.4f);
                bool fired = false; DriftCamera.OnLaqta += () => fired = true;
                cam.Laqta();
                yield return null; yield return null;
                float during = Time.timeScale;
                yield return new WaitForSecondsRealtime(0.45f);
                Capture("91_laqta");
                yield return new WaitForSecondsRealtime(1.4f);
                float after = Time.timeScale;
                // and the camera hands back a slow motion someone else set (results, pause)
                Time.timeScale = 0.25f; yield return null; yield return null;
                float kept = Time.timeScale; Time.timeScale = 1f;
                bool okL = fired && during < 0.4f && Mathf.Approximately(after, 1f) && kept < 0.3f;
                Debug.Log($"[M1] {(okL ? "PASS" : "FAIL")} laqta: fired {fired}, time scale during {during:F2}, after {after:F2}, someone else's slow motion kept {kept:F2}");
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            }

            // ---- 3. The meet at the main roundabout, at night: parked cars with hazards, the crowd.
            {
                var crowd = Object.FindAnyObjectByType<CrowdSystem>();
                PreviewHooks.SetNight?.Invoke(true);
                Put(new Vector3(-4f, 0.6f, -42f), 0f, 0f);   // clear of the event beacons
                yield return new WaitForSeconds(1.5f);
                Capture("92_meet_night");
                CrowdSystem.ForceExcite = 1f;
                yield return new WaitForSeconds(1.2f);
                Capture("92b_meet_cheer");
                CrowdSystem.ForceExcite = -1f;
                int lamps = 0; foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.sharedMaterial != null && r.sharedMaterial.name == "DK_Hazard") lamps++;
                bool okM = crowd != null && crowd.Parked >= 2;
                Debug.Log($"[M1] {(okM ? "PASS" : "FAIL")} meet: parked cars {(crowd != null ? crowd.Parked : -1)}, hazard lamps {lamps}");
                PreviewHooks.SetNight?.Invoke(false);
            }

            // ---- 4. The star bar in a score event, and the results breakdown.
            {
                PreviewHooks.Active = true;   // skip the countdown
                flow.StartEvent(Career.Get("salwa_first"));   // the real path: a fresh car, the runner, the HUD
                yield return new WaitForSeconds(2.5f);
                var er = Object.FindAnyObjectByType<EventRunner>();
                car = Object.FindAnyObjectByType<DriftCarController>();
                Assert.IsNotNull(er, "no event runner");
                CarInput.TouchThrottle = 1f;
                yield return new WaitForSeconds(2.5f);
                CarInput.TouchSteer = 1f; CarInput.TouchHandbrake = true;
                yield return new WaitForSeconds(0.35f);
                CarInput.TouchHandbrake = false; CarInput.TouchSteer = -0.2f;
                yield return new WaitForSeconds(2.2f);
                bool shown = er.hud != null && er.hud.StarsShown;
                Capture("93_star_bar");
                CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
                var fin = typeof(EventRunner).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                fin.Invoke(er, new object[] { 1450L });
                yield return new WaitForSecondsRealtime(3f);
                var res = Object.FindAnyObjectByType<ResultsScreen>();
                var bd = res != null ? res.transform.GetComponentsInChildren<UnityEngine.UI.Text>(true) : new UnityEngine.UI.Text[0];
                string bdText = null; foreach (var tx in bd) if (tx.name == "Breakdown") bdText = tx.text;
                Capture("94_results_breakdown");
                bool okS = shown && !string.IsNullOrEmpty(bdText);
                Debug.Log($"[M1] {(okS ? "PASS" : "FAIL")} star bar shown {shown}, results breakdown '{bdText}'");
                if (res != null) Object.Destroy(res.gameObject);
                PreviewHooks.Active = false;
                yield return null;
            }

            // ---- 5. بو صالح on the first night: ahead of you at times, a hair behind at the end; standing still loses.
            {
                bool ahead = false; for (float t = 0f; t < 34f; t += 0.5f) ahead |= StreetRivals.FirstNightScore(2000, t, 40f) > 2000;
                long end = StreetRivals.FirstNightScore(2000, 40f, 40f), idle = StreetRivals.FirstNightScore(0, 40f, 40f);
                bool okR = ahead && end < 2000 && end > 1800 && idle > 0;
                Debug.Log($"[M1] {(okR ? "PASS" : "FAIL")} first-night battle: he leads at times {ahead}, his end score vs your 2000: {end}, if you never drift: {idle}");
            }

            // ---- 6. The first night itself: night, the roundabout, the hint, the لقطة stage, بو صالح pulls up, the police, then the title.
            {
                PlayerPrefs.DeleteKey("dk_coldopen");
                flow.StartColdOpen();
                yield return new WaitForSeconds(4.5f);
                var co = Object.FindAnyObjectByType<ColdOpen>();
                bool found = co != null;   // it removes itself at the end
                bool night = Atmosphere.IsNight;
                Capture("95_first_night");
                bool hint = GameObject.Find("DK_FirstNightHint") != null;
                Debug.Log($"[M1] first night: running {ColdOpen.Running}, stage {(co != null ? co.stage.ToString() : "none")}, night {night}, hint {hint}");
                if (co != null) { co.Advance(); yield return new WaitForSeconds(2.5f); co.Advance(); yield return new WaitForSeconds(1f); co.Advance(); }
                yield return new WaitForSeconds(4f);
                var sr = Object.FindAnyObjectByType<StreetRivals>();
                string rstate = sr != null ? sr.state.ToString() : "none";
                Capture("96_bu_saleh_pulls_up");
                if (co != null) co.Advance();
                yield return new WaitForSeconds(2f);
                string stageP = co != null ? co.stage.ToString() : "none";
                Capture("97_police");
                if (co != null) co.Finish();
                yield return new WaitForSeconds(2.5f);
                bool done = !ColdOpen.Running && PlayerPrefs.GetInt("dk_coldopen", 0) == 1 && !Atmosphere.IsNight;
                Capture("98_after_first_night");
                bool okC = found && night && hint && (rstate == "PullUp" || rstate == "Asking") && stageP == "Police" && done;
                Debug.Log($"[M1] {(okC ? "PASS" : "FAIL")} first night: night {night}, hint {hint}, rival {rstate}, then {stageP}, finished to the title {done}");
            }
            PreviewHooks.Active = false;
        }

        /// Step 2: the tafheet moves. Each move fed through the detector by turning the body while it travels straight,
        /// a real handbrake spin at speed, and the street event with its crowd and kerbs.
        [UnityTest, Timeout(4500000)]   // the CI renderer compiles the rain and night shaders on first sight
        public IEnumerator M2Street()
        {
            if (ReelCapture.On) yield break;
            if (StagesOnly) yield break;
            Directory.CreateDirectory(OutDir);
            Beat.Start();
            if (GameFlow.I == null) { PreviewHooks.Active = true; GameBootstrap.Boot(); yield return new WaitForSeconds(1f); }
            var flow = GameFlow.I;
            PreviewHooks.Active = true;
            Time.timeScale = 1f; Time.captureDeltaTime = 0f;
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false; CarInput.TouchBrake = 0f;
            flow.StartDrive("shaheen", false);
            yield return new WaitForSeconds(2.5f);
            var car = Object.FindAnyObjectByType<DriftCarController>();
            var rb = car.Body;
            var mv = car.gameObject.AddComponent<TafheetMoves>();
            var landed = new System.Collections.Generic.List<string>();
            mv.OnMove += (n, p) => landed.Add(n);
            car.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, 560f), Quaternion.identity);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.5f);

            // drive the body: travel straight north at kmh while the nose turns by yawDeg over secs
            IEnumerator Turn(float yawDeg, float secs, float kmh)
            {
                // the rotation is set outright each step: an angular velocity would be fought by the car's own yaw limiter
                float w = yawDeg / secs, yaw = rb.rotation.eulerAngles.y;
                for (float t = 0f; t < secs; t += Time.fixedDeltaTime)
                {
                    yaw += w * Time.fixedDeltaTime;
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, kmh / 3.6f);
                    rb.angularVelocity = Vector3.zero;
                    rb.rotation = Quaternion.Euler(0f, yaw, 0f);
                    yield return new WaitForFixedUpdate();
                }
                rb.angularVelocity = Vector3.zero;
            }
            IEnumerator Hold(float secs, float kmh)
            {
                for (float t = 0f; t < secs; t += Time.fixedDeltaTime)
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, kmh / 3.6f); rb.angularVelocity = Vector3.zero;
                    yield return new WaitForFixedUpdate();
                }
            }
            void Face(float yaw) { car.transform.rotation = Quaternion.Euler(0f, yaw, 0f); rb.rotation = car.transform.rotation; }
            void Reset() { car.transform.position = new Vector3(0f, 0.6f, 560f); Face(0f); Physics.SyncTransforms(); }

            Reset(); yield return Hold(0.4f, 110f);
            yield return Turn(360f, 1.2f, 110f); yield return Hold(0.6f, 110f);      // تعقيد
            yield return Turn(-360f, 1.2f, 110f); yield return Hold(0.6f, 110f);     // تعقيد the other way -> سفتي
            Reset(); yield return Hold(0.4f, 110f);
            yield return Turn(180f, 0.8f, 100f); yield return Turn(-180f, 0.8f, 100f); yield return Hold(0.6f, 100f);   // عكسيات
            Reset(); yield return Hold(0.4f, 110f);
            for (int k = 0; k < 4; k++) { yield return Turn(k == 0 ? 25f : (k % 2 == 1 ? -50f : 50f), 0.35f, 110f); }   // تنطيل
            yield return Turn(25f, 0.35f, 110f); yield return Hold(0.6f, 110f);
            Reset(); yield return Hold(0.4f, 110f);
            yield return Turn(35f, 0.3f, 110f); yield return Hold(3.4f, 110f); yield return Turn(-35f, 0.3f, 110f); yield return Hold(0.6f, 110f);   // حركة الموت
            string got = string.Join("، ", landed);
            bool all = landed.Contains("تعقيد") && landed.Contains("سفتي") && landed.Contains("عكسيات") && landed.Contains("تنطيل") && landed.Contains("حركة الموت");
            yield return new WaitForSeconds(TafheetMoves.ComboWindow + 0.5f);
            Debug.Log($"[M2] {(all ? "PASS" : "FAIL")} moves detected: {got} | banked total {mv.Total}, best combo {mv.BestCombo}");
            Object.Destroy(mv);

            // a real handbrake spin at speed: can the car actually do it?
            car.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, 540f), Quaternion.identity); Physics.SyncTransforms();
            rb.linearVelocity = new Vector3(0f, 0f, 130f / 3.6f); rb.angularVelocity = Vector3.zero;
            car.TafheetMode = true;
            var mv2 = car.gameObject.AddComponent<TafheetMoves>();
            var real = new System.Collections.Generic.List<string>(); mv2.OnMove += (n, p) => real.Add(n);
            float maxSpin = 0f;
            CarInput.TouchThrottle = 1f;
            yield return new WaitForSeconds(0.3f);
            CarInput.TouchHandbrake = true; CarInput.TouchSteer = 1f;
            for (float t = 0f; t < 2.2f; t += Time.deltaTime) { maxSpin = Mathf.Max(maxSpin, Mathf.Abs(mv2.Spin)); yield return null; }
            CarInput.TouchHandbrake = false; CarInput.TouchSteer = 0f; CarInput.TouchThrottle = 0f;
            Capture("99a_real_spin");
            yield return new WaitForSeconds(1.5f);
            bool spunRound = real.Contains("تعقيد") || maxSpin >= 300f;
            Debug.Log($"[M2] {(spunRound ? "PASS" : "FAIL")} real handbrake spin from 130 km/h (tafheet mode): most rotation {maxSpin:F0} deg, moves {string.Join("، ", real)}, now {car.SpeedKmh:F0} km/h");
            // and a flick: steering left-right-left at speed without the handbrake should wag the tail (تنطيل)
            car.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, 560f), Quaternion.identity); Physics.SyncTransforms();
            rb.linearVelocity = new Vector3(0f, 0f, 120f / 3.6f); rb.angularVelocity = Vector3.zero;
            yield return new WaitForSeconds(0.3f);
            real.Clear(); float maxSlip = 0f;
            CarInput.TouchThrottle = 1f;
            for (int k = 0; k < 6; k++)
            {
                CarInput.TouchSteer = k % 2 == 0 ? 1f : -1f;
                for (float t = 0f; t < 0.45f; t += Time.deltaTime) { maxSlip = Mathf.Max(maxSlip, Mathf.Abs(mv2.Slip)); yield return null; }
            }
            CarInput.TouchSteer = 0f; CarInput.TouchThrottle = 0f;
            Debug.Log($"[M2] flicks at 120 km/h (tafheet mode): biggest slip {maxSlip:F0} deg, moves {string.Join("، ", real)}");
            car.TafheetMode = false;
            Object.Destroy(mv2);

            // the street event: closed street, kerbs, the crowd both sides, the moves HUD
            var crowd0 = Object.FindAnyObjectByType<CrowdSystem>();
            flow.StartEvent(Career.Get("salwa_street"));
            yield return new WaitForSeconds(3f);
            var er = Object.FindAnyObjectByType<EventRunner>();
            var crowd = Object.FindAnyObjectByType<CrowdSystem>();
            car = Object.FindAnyObjectByType<DriftCarController>();
            int kerbs = 0; foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tr.name == "Kerb") kerbs++;
            var hud = Object.FindAnyObjectByType<DriveHUD>();
            Capture("99b_street_start");
            CarInput.TouchThrottle = 1f;
            yield return new WaitForSeconds(3f);
            CarInput.TouchHandbrake = true; CarInput.TouchSteer = -1f;
            yield return new WaitForSeconds(0.5f);
            Capture("99c_street_move");
            CarInput.TouchHandbrake = false; CarInput.TouchSteer = 0.6f;
            yield return new WaitForSeconds(1.5f);
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            Capture("99d_street_hud");
            bool ok = er != null && crowd != null && crowd.Groups >= 40 && crowd.Parked >= 8 && kerbs > 300 && hud != null && hud.Moves != null && Atmosphere.IsNight;
            Debug.Log($"[M2] {(ok ? "PASS" : "FAIL")} street: runner {er != null}, crowd groups {(crowd != null ? crowd.Groups : -1)}, parked {(crowd != null ? crowd.Parked : -1)}, kerbs {kerbs}, moves HUD {hud != null && hud.Moves != null}, night {Atmosphere.IsNight}");
            // a beginner's run: no tricks, just a slide held. It must score (build 36 gave 0 for this), and the move list must be up
            var mvS = car.GetComponent<TafheetMoves>();
            long before = mvS != null ? mvS.Total + (long)mvS.Pending : -1;
            // a held slide in the middle of the street: travelling north at 60 with the nose 35 degrees off, for 2 s
            car.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, 620f), Quaternion.Euler(0f, 35f, 0f)); Physics.SyncTransforms();
            float maxSlipS = 0f;
            for (float t = 0f; t < 2f; t += Time.fixedDeltaTime)
            {
                car.Body.linearVelocity = new Vector3(0f, car.Body.linearVelocity.y, 60f / 3.6f); car.Body.angularVelocity = Vector3.zero;
                car.Body.rotation = Quaternion.Euler(0f, 35f, 0f);
                if (mvS != null) maxSlipS = Mathf.Max(maxSlipS, Mathf.Abs(mvS.Slip));
                yield return new WaitForFixedUpdate();
            }
            Capture("99e_movelist");
            long after = mvS != null ? mvS.Total + (long)mvS.Pending : -1;
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            Transform ml = null;
            if (hud != null) foreach (var tr in hud.GetComponentsInChildren<Transform>(true)) if (tr.name == "MoveHint") ml = tr;
            // the full list, paused, from the (i) button
            MoveList.HoldForTest = true;
            hud.StartCoroutine(MoveList.Popup());
            yield return null; yield return null;
            Capture("99f_movelist_popup");
            bool paused = Time.timeScale == 0f && MoveList.Open;
            MoveList.HoldForTest = false;
            for (int f = 0; f < 120 && MoveList.Open; f++) yield return null;
            Debug.Log($"[M2] {(paused && !MoveList.Open && Time.timeScale == 1f ? "PASS" : "FAIL")} move list pop-up: paused {paused}, closed {!MoveList.Open}, time scale after {Time.timeScale}");
            bool listUp = ml != null && ml.gameObject.activeInHierarchy;
            bool slideScores = after > before;
            Debug.Log($"[M2] {(listUp && slideScores ? "PASS" : "FAIL")} beginner: move hint on screen {listUp}, a plain slide scores {before} -> {after} (biggest slip {maxSlipS:F0} deg), recent {(mvS != null ? string.Join("، ", mvS.Recent) : "-")}");
            if (er != null)
            {
                var fin = typeof(EventRunner).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                fin.Invoke(er, new object[] { 9000L });
                yield return new WaitForSecondsRealtime(3f);
                Capture("99e_street_results");
                var res = Object.FindAnyObjectByType<ResultsScreen>(); if (res != null) Object.Destroy(res.gameObject);
            }
            flow.ShowTitle();
            yield return new WaitForSeconds(1f);
            Debug.Log($"[M2] after: scorer enabled {(Object.FindAnyObjectByType<DriftScorer>() == null ? "n/a (title)" : "?")}, night {Atmosphere.IsNight}");

            // ليل الخليج: build 36 ended this chase in ~3 s (the patrol spawned far off, so "nobody near" counted as escaped)
            flow.StartEvent(Career.Get("gulf_night"));
            yield return new WaitForSeconds(4f);
            var erN = Object.FindAnyObjectByType<EventRunner>();
            CarInput.TouchThrottle = 1f;
            yield return new WaitForSeconds(12f);
            CarInput.TouchThrottle = 0f;
            var pu = Object.FindAnyObjectByType<Pursuit>();
            bool stillOn = erN != null && pu != null && pu.Active;
            Capture("99g_gulf_night");
            Debug.Log($"[M2] {(stillOn && pu.Engaged ? "PASS" : "FAIL")} gulf night chase lasts: still running after 12 s {stillOn}, a patrol on your tail {(pu != null && pu.Engaged)}, patrols {(pu != null ? pu.PatrolCount : -1)}");
            if (erN != null) { var finN = typeof(EventRunner).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); finN.Invoke(erN, new object[] { 0L }); yield return new WaitForSecondsRealtime(2f); var resN = Object.FindAnyObjectByType<ResultsScreen>(); if (resN != null) Object.Destroy(resN.gameObject); }
            flow.ShowTitle();
            yield return new WaitForSeconds(1f);
            PreviewHooks.Active = false;
        }

        /// Chapter 1 as one story: every round on the ladder exists and is open, and each new round works: the Towers ring,
        /// the sand ring, the convoy and the hunt as rounds, and the finale (gates, balloons, rivals, the finish).
        [UnityTest, Timeout(4500000)]   // the CI renderer compiles new night shaders under the Towers: one frame can take half an hour
        public IEnumerator M3Chapter()
        {
            if (ReelCapture.On) yield break;
            if (StagesOnly) yield break;
            Directory.CreateDirectory(OutDir);
            Beat.Start();
            if (GameFlow.I == null) { PreviewHooks.Active = true; GameBootstrap.Boot(); yield return new WaitForSeconds(1f); }
            var flow = GameFlow.I;
            PreviewHooks.Active = true;
            Time.timeScale = 1f; Time.captureDeltaTime = 0f;
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false; CarInput.TouchBrake = 0f;

            // the ladder
            var missing = new System.Collections.Generic.List<string>();
            foreach (var id in Story.Ch1Ladder) { var e = Career.Get(id); if (e == null || e.needStars > 0 || e.chapter > 1) missing.Add(id); }
            // every story scene of the chapter: its picture loads and its line has text
            var badArt = new System.Collections.Generic.List<string>();
            var scenes = new System.Collections.Generic.List<StoryScene.Beat>();
            foreach (var id in Story.Ch1Ladder) { PlayerPrefs.DeleteKey("dk_stage_" + id); var b = Story.StageIntro(Career.Get(id)); if (b != null) scenes.AddRange(b); PlayerPrefs.DeleteKey("dk_stage_" + id); }
            scenes.AddRange(Story.FinaleWin);
            foreach (var b in scenes)
            {
                var tex = Resources.Load<Texture2D>("DriftKuwait/Story/" + b.panel);
                if (tex == null || tex.width < 1000 || string.IsNullOrEmpty(Sfx.Line(b.voice, null))) badArt.Add(b.panel + "/" + b.voice);
            }
            Debug.Log($"[M3] {(badArt.Count == 0 && scenes.Count >= 12 ? "PASS" : "FAIL")} story scenes: {scenes.Count} scenes, all pictures and lines load {badArt.Count == 0} {string.Join(",", badArt)}");
            Debug.Log($"[M3] {(missing.Count == 0 ? "PASS" : "FAIL")} chapter 1 ladder: {Story.Ch1Ladder.Length} rounds, all open from the start {missing.Count == 0} {string.Join(",", missing)}");

            EventRunner Runner() => Object.FindAnyObjectByType<EventRunner>();
            IEnumerator End(long r)
            {
                var er = Runner();
                if (er != null)
                {
                    var fin = typeof(EventRunner).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    fin.Invoke(er, new object[] { r });
                    yield return new WaitForSecondsRealtime(2.5f);
                    var res = Object.FindAnyObjectByType<ResultsScreen>(); if (res != null) Object.Destroy(res.gameObject);
                }
                flow.ShowTitle();
                yield return new WaitForSeconds(1f);
            }
            IEnumerator HeldSlide(DriftCarController c, Vector3 at, float headingDeg, float kmh, float secs)
            {
                var b = c.Body;
                Quaternion nose = Quaternion.Euler(0f, headingDeg + 35f, 0f);
                Vector3 v = Quaternion.Euler(0f, headingDeg, 0f) * Vector3.forward * (kmh / 3.6f);
                c.transform.SetPositionAndRotation(at + Vector3.up * 0.6f, nose); Physics.SyncTransforms();
                var dc = Camera.main != null ? Camera.main.GetComponent<DriftCamera>() : null; if (dc != null) dc.Snap();
                for (float t = 0f; t < secs; t += Time.fixedDeltaTime)
                {
                    b.linearVelocity = new Vector3(v.x, b.linearVelocity.y, v.z); b.angularVelocity = Vector3.zero; b.rotation = nose;
                    yield return new WaitForFixedUpdate();
                }
            }
            int KerbCount() { int k = 0; foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (tr.name == "Kerb") k++; return k; }

            // 1. ليلة الأبراج: the ring under the Towers at night
            var crowd0 = Object.FindAnyObjectByType<CrowdSystem>();
            flow.StartEvent(Career.Get("kc_towers"));
            yield return new WaitForSeconds(4f);
            var car = Runner().car;
            var crowd = Object.FindAnyObjectByType<CrowdSystem>();
            int groups0 = crowd != null ? crowd.Groups : -1, kerbs = KerbCount();
            Capture("m3a_towers_start");
            CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 1f;
            yield return new WaitForSeconds(1.2f);
            CarInput.TouchHandbrake = true;
            yield return new WaitForSeconds(1.6f);
            CarInput.TouchHandbrake = false;
            yield return new WaitForSeconds(1.5f);
            Capture("m3b_towers_drift");
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            yield return HeldSlide(car, Career.Get("kc_towers").zone + new Vector3(-12f, 0f, 0f), 0f, 55f, 1.8f);
            var mvT = car != null ? car.GetComponent<TafheetMoves>() : null;
            long ptsT = mvT != null ? mvT.Total + (long)mvT.Pending : -1;
            Vector3 dT = car.transform.position - Career.Get("kc_towers").zone; dT.y = 0f;
            bool towersOk = Atmosphere.IsNight && kerbs > 50 && groups0 >= 8 && ptsT > 0;
            Debug.Log($"[M3] {(towersOk ? "PASS" : "FAIL")} towers ring: night {Atmosphere.IsNight}, kerbs {kerbs}, crowd groups {groups0}, parked {(crowd != null ? crowd.Parked : -1)}, points {ptsT}, car {dT.magnitude:F0} m from centre");
            yield return End(9000);

            // 2. دوّاسة البر: the sand ring at sunset
            flow.StartEvent(Career.Get("rq_ring"));
            yield return new WaitForSeconds(4f);
            crowd = Object.FindAnyObjectByType<CrowdSystem>();
            car = Runner().car;
            CarInput.TouchThrottle = 1f; CarInput.TouchSteer = -1f;
            yield return new WaitForSeconds(1.2f);
            CarInput.TouchHandbrake = true; yield return new WaitForSeconds(1.2f); CarInput.TouchHandbrake = false;
            yield return new WaitForSeconds(1f);
            Capture("m3c_sand_ring");
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            yield return HeldSlide(car, Career.Get("rq_ring").zone + new Vector3(-14f, 0f, 0f), 0f, 55f, 1.8f);
            var mvR = car.GetComponent<TafheetMoves>();
            bool ringOk = crowd != null && crowd.Groups >= 8 && crowd.Parked >= 3 && mvR != null && (mvR.Total + mvR.Pending) > 0 && car.transform.position.y > -1f;
            Debug.Log($"[M3] {(ringOk ? "PASS" : "FAIL")} sand ring: crowd groups {(crowd != null ? crowd.Groups : -1)}, parked {(crowd != null ? crowd.Parked : -1)}, points {(mvR != null ? mvR.Total + (long)mvR.Pending : -1)}, car y {car.transform.position.y:F1}");
            yield return End(9000);

            // 3. القافلة as a round
            flow.StartEvent(Career.Get("rq_convoy"));
            yield return new WaitForSeconds(4f);
            var er3 = Runner();
            CarInput.TouchThrottle = 0.8f;
            yield return new WaitForSeconds(4f);
            CarInput.TouchThrottle = 0f;
            Capture("m3d_convoy");
            var act = er3 != null ? er3.RoundActivity : null;
            bool convoyOk = act != null && act.ConvoyTail != null && DesertActivities.Busy;
            Debug.Log($"[M3] {(convoyOk ? "PASS" : "FAIL")} convoy round: activity {act != null}, convoy on the road {(act != null && act.ConvoyTail != null)}, running {DesertActivities.Busy}, away {(act != null ? act.convoyAway : -1):F1}s");
            yield return End(3);

            // 4. المقناص as a round: the hunt takes over, its end ends the round
            flow.StartEvent(Career.Get("rq_hunt"));
            yield return new WaitForSeconds(4.5f);
            var er4 = Runner();
            bool huntOn = Hunt.Running;
            Capture("m3e_hunt");
            if (er4 != null && er4.RoundHunt != null) er4.RoundHunt.Leave();
            yield return new WaitForSeconds(2.5f);
            bool ended = Object.FindAnyObjectByType<ResultsScreen>() != null;
            car = Object.FindAnyObjectByType<DriftCarController>();
            Debug.Log($"[M3] {(huntOn && ended ? "PASS" : "FAIL")} hunt round: hunt running {huntOn}, leaving it ends the round {ended}, car back {(car != null && car.gameObject.activeSelf)}");
            { var res = Object.FindAnyObjectByType<ResultsScreen>(); if (res != null) Object.Destroy(res.gameObject); flow.ShowTitle(); yield return new WaitForSeconds(1f); }

            // 5. the finale
            flow.StartEvent(Career.Get("rq_finale"));
            yield return new WaitForSeconds(4.5f);
            var er5 = Runner();
            car = er5.car;   // not FindAnyObjectByType: the rivals are cars too
            var rb = car.Body;
            int nGates = er5 != null ? er5.FinaleGateCount : -1, nBal = er5 != null ? er5.FinaleBalloonCount : -1;
            Capture("m3f_finale_start");
            // gate 1 (drift): arrive at speed and slide through it
            Vector3 g1 = er5.FinaleGatePos(0);
            yield return HeldSlide(car, g1 + new Vector3(0f, 0f, 14f), 180f, 60f, 1.2f);   // sliding south through the gate
            Capture("m3g_finale_gate");
            int g1Landed = er5.FinaleGatesLanded;
            // a balloon: a tap's ray from the camera straight at it
            Vector3 bp = er5.FinaleBalloonPos(0);
            car.transform.SetPositionAndRotation(bp + new Vector3(0f, -bp.y + 0.6f, 30f), Quaternion.Euler(0f, 180f, 0f)); Physics.SyncTransforms();
            rb.linearVelocity = Vector3.zero;
            { var dc = Camera.main != null ? Camera.main.GetComponent<DriftCamera>() : null; if (dc != null) dc.Snap(); }
            yield return new WaitForSeconds(1f);
            Capture("m3h_finale_balloon");
            var cam = Camera.main;
            bool popped = cam != null && er5.TryPop(new Ray(cam.transform.position, (er5.FinaleBalloonPos(0) - cam.transform.position).normalized));
            // the finish: at the camp
            var route = er5.FinaleRoute;
            Vector3 last = route[route.Count - 2];
            car.transform.SetPositionAndRotation(last + Vector3.up * 0.6f, Quaternion.Euler(0f, 180f, 0f)); Physics.SyncTransforms();
            rb.linearVelocity = new Vector3(0f, 0f, -20f / 3.6f);
            { var dc = Camera.main != null ? Camera.main.GetComponent<DriftCamera>() : null; if (dc != null) dc.Snap(); }
            yield return new WaitForSeconds(3f);
            bool finishedAtCamp = Object.FindAnyObjectByType<ResultsScreen>() != null;
            Capture("m3i_finale_results");
            bool finOk = nGates == 3 && nBal == 10 && g1Landed >= 1 && popped && finishedAtCamp;
            Debug.Log($"[M3] {(finOk ? "PASS" : "FAIL")} finale: gates {nGates}, balloons {nBal}, drift gate landed {g1Landed >= 1}, balloon popped by a tap {popped} (popped {er5.FinaleBalloons}), finish at the camp {finishedAtCamp}, place {er5.FinalePlace}");
            { var res = Object.FindAnyObjectByType<ResultsScreen>(); if (res != null) Object.Destroy(res.gameObject); flow.ShowTitle(); yield return new WaitForSeconds(1f); }
            PreviewHooks.Active = false;
        }

        /// Weather and the director: rain (wet roads, grip, streaks, lens drops, spray), a storm's lightning, a dust storm,
        /// snow; the four slow-motion shots with the world muffled; the sun's glint on the paint.
        [UnityTest, Timeout(4500000)]
        public IEnumerator M4Weather()
        {
            if (ReelCapture.On) yield break;
            if (StagesOnly) yield break;
            Directory.CreateDirectory(OutDir);
            Beat.Start();
            if (GameFlow.I == null) { PreviewHooks.Active = true; GameBootstrap.Boot(); yield return new WaitForSeconds(1f); }
            var flow = GameFlow.I;
            PreviewHooks.Active = true;
            Time.timeScale = 1f; Time.captureDeltaTime = 0f;
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f; CarInput.TouchHandbrake = false;

            // the street in the rain (its round is set to rain)
            flow.StartEvent(Career.Get("salwa_street"));
            yield return new WaitForSeconds(4f);
            var er = Object.FindAnyObjectByType<EventRunner>();
            var car = er.car;
            var wx = WeatherSystem.I;
            float grip = WeatherSystem.GripFor(car, null);
            CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 0.6f;
            yield return new WaitForSeconds(2.5f);
            Capture("m4a_rain_night");
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            bool rainOk = wx != null && WeatherSystem.Now == WeatherSystem.State.Rain && WeatherSystem.Wetness > 0.7f && grip < 0.7f && wx.RainParticles > 200 && wx.LensDrops > 0 && wx.PuddleCount > 20;
            Debug.Log($"[M4] {(rainOk ? "PASS" : "FAIL")} rain: state {WeatherSystem.Now}, wet {WeatherSystem.Wetness:F2}, player grip x{grip:F2}, rain particles {(wx != null ? wx.RainParticles : -1)}, lens drops {(wx != null ? wx.LensDrops : -1)}, puddles {(wx != null ? wx.PuddleCount : -1)}");

            // the director's four shots, each in slow motion with the world muffled
            var dc = Camera.main != null ? Camera.main.GetComponent<DriftCamera>() : null;
            var muffle = Object.FindAnyObjectByType<AudioListener>();
            string[] names = { "wheel", "orbit", "drone", "swing" };
            var shotLog = new System.Text.StringBuilder(); bool shotsOk = dc != null;
            for (int sh = 0; sh < 4 && dc != null; sh++)
            {
                car.transform.SetPositionAndRotation(new Vector3(0f, 0.6f, 700f + sh * 80f), Quaternion.Euler(0f, 30f, 0f)); Physics.SyncTransforms();
                car.Body.linearVelocity = new Vector3(0f, 0f, 70f / 3.6f); car.Body.angularVelocity = new Vector3(0f, 0.8f, 0f);
                dc.Snap();
                yield return new WaitForSecondsRealtime(0.4f);
                dc.Laqta(sh);
                yield return new WaitForSecondsRealtime(sh == 1 ? 0.9f : 0.6f);
                float ts = Time.timeScale;
                var lp = muffle != null ? muffle.GetComponent<AudioLowPassFilter>() : null;
                float cut = lp != null ? lp.cutoffFrequency : 22000f;
                Capture("m4b_shot_" + names[sh]);
                bool ok = dc.InLaqta && dc.CurrentShot == (DriftCamera.Shot)sh && ts < 0.5f && cut < 6000f;
                shotsOk &= ok;
                shotLog.Append($"{names[sh]} slow x{ts:F2} muffled {cut:F0} Hz {(ok ? "ok" : "BAD")}; ");
                for (int f = 0; f < 400 && dc.InLaqta; f++) yield return null;
                yield return new WaitForSecondsRealtime(0.3f);
            }
            Debug.Log($"[M4] {(shotsOk ? "PASS" : "FAIL")} director shots: {shotLog}time scale after {Time.timeScale:F2}");

            // a big splash through a puddle: spray, water on the lens
            int before = wx != null ? wx.LensDrops : 0;
            if (wx != null) wx.BigSplash(90f);
            yield return null; yield return null;
            Capture("m4c_splash");
            Debug.Log($"[M4] {(wx != null && wx.LensDrops > before ? "PASS" : "FAIL")} splash: lens drops {before} -> {(wx != null ? wx.LensDrops : -1)}");

            // a storm: a lightning bolt on the horizon
            if (wx != null) { wx.Set(WeatherSystem.State.Storm, true); wx.allowLightning = true; wx.Strike(); }
            bool bolt = false;
            for (int f = 0; f < 30 && !bolt; f++) { yield return null; bolt = wx != null && wx.BoltShown; }
            Capture("m4d_storm_lightning");
            Debug.Log($"[M4] {(bolt ? "PASS" : "FAIL")} storm: lightning bolt shown {bolt}, state {WeatherSystem.Now}");

            // a dust storm and snow
            if (wx != null) wx.Set(WeatherSystem.State.Dust, true);
            yield return new WaitForSeconds(2f);
            Capture("m4e_dust");
            float fogDust = RenderSettings.fogDensity;
            WeatherSystem.AllowSnow = true;
            if (wx != null) wx.Set(WeatherSystem.State.Snow, true);
            yield return new WaitForSeconds(2f);
            Capture("m4f_snow");
            WeatherSystem.AllowSnow = false;
            Debug.Log($"[M4] {(fogDust > 0.012f && WeatherSystem.Snow > 0.5f ? "PASS" : "FAIL")} dust fog {fogDust:F4}, snow {WeatherSystem.Snow:F2}");
            { var fin = typeof(EventRunner).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); fin.Invoke(er, new object[] { 0L }); }
            yield return new WaitForSecondsRealtime(2.5f);
            { var res = Object.FindAnyObjectByType<ResultsScreen>(); if (res != null) Object.Destroy(res.gameObject); flow.ShowTitle(); yield return new WaitForSeconds(1f); }

            // the sun's glint on the paint, in the day, in slow motion
            flow.StartEvent(Career.Get("salwa_dallah"));
            yield return new WaitForSeconds(4f);
            er = Object.FindAnyObjectByType<EventRunner>(); car = er.car;
            if (WeatherSystem.I != null) WeatherSystem.I.Set(WeatherSystem.State.Clear, true);
            dc = Camera.main != null ? Camera.main.GetComponent<DriftCamera>() : null;
            var glint = car.GetComponent<CarGlint>();
            float best = 0f; bool seen = false;
            CarInput.TouchThrottle = 1f; CarInput.TouchSteer = 1f;
            yield return new WaitForSeconds(1f);
            if (dc != null) dc.Laqta(1);
            for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime)
            {
                if (glint != null && glint.Visible) { seen = true; if (glint.Strength > best) { best = glint.Strength; } }
                yield return null;
            }
            Capture("m4g_glint_slowmo");
            CarInput.TouchThrottle = 0f; CarInput.TouchSteer = 0f;
            Debug.Log($"[M4] {(glint != null && seen ? "PASS" : "FAIL")} sun glint: component {glint != null}, seen in slow motion {seen}, strongest {best:F2}");
            { var fin = typeof(EventRunner).GetMethod("Finish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); fin.Invoke(er, new object[] { 0L }); }
            yield return new WaitForSecondsRealtime(2.5f);
            { var res = Object.FindAnyObjectByType<ResultsScreen>(); if (res != null) Object.Destroy(res.gameObject); flow.ShowTitle(); yield return new WaitForSeconds(1f); }
            Time.timeScale = 1f;
            PreviewHooks.Active = false;
        }

        /// Every 30 real seconds: time scale, frame rate, physics step and the last screenshot (tells a hang from a crawl).
        class Beat : MonoBehaviour
        {
            public static string Last = "";
            float t0, frames; static Beat me;
            public static void Start() { if (me != null) return; var go = new GameObject("DK_TestBeat"); Object.DontDestroyOnLoad(go); me = go.AddComponent<Beat>(); me.t0 = Time.realtimeSinceStartup; }
            void Update()
            {
                frames++;
                float now = Time.realtimeSinceStartup;
                if (now - t0 < 30f) return;
                int bodies = 0; foreach (var rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) if (!rb.isKinematic && !rb.IsSleeping()) bodies++;
                Debug.Log($"[Beat] t={now:F0}s timeScale {Time.timeScale:F2} fps {frames / (now - t0):F1} fixedDt {Time.fixedDeltaTime * 1000f:F1}ms awake bodies {bodies} last '{Last}'");
                t0 = now; frames = 0;
            }
        }

        static void Capture(string name)
        {
            Beat.Last = name;
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Preview] no main camera for " + name); return; }
            CaptureWith(cam, name, true);
            // App Store screenshots: the same frame again at the 6.9-inch iPhone size (2868 x 1320).
            if (System.Array.IndexOf(StoreShots, name) >= 0)
                CaptureWith(cam, "store/" + name, true, 2868, 1320);
        }

        static readonly string[] StoreShots =
            { "01_title", "12_drift", "30_night_drift", "09e_shop", "04_map", "02_garage", "07_story", "18_roundabout", "13_drift_smoke" };

        static void CaptureWith(Camera cam, string name, bool withUi, int W = PreviewCapture.W, int H = PreviewCapture.H)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(OutDir, name + ".png")));
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            var prev = cam.targetTexture;
            cam.targetTexture = rt;   // set before the canvases lay out, so the UI fits this size
            var canvases = withUi ? Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None) : new Canvas[0];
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
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = prev;
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);

            for (int i = 0; i < canvases.Length; i++)
                if (canvases[i] != null && canvases[i].isRootCanvas) canvases[i].renderMode = modes[i];
            Debug.Log("[Preview] saved " + name + "  t=" + Time.realtimeSinceStartup.ToString("F0") + "s  fps=" + (1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime)).ToString("F1"));   // where CI time goes
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The races (Need for Speed style): a sprint from A to B or laps of a circuit against three rival cars, through
    /// checkpoint arches under a start gantry, with your position, lap and splits on screen; and the speed-trap run past
    /// radar cameras that flash and add up your speed. One star per place you beat (1st = three stars).
    public partial class EventRunner
    {
        bool IsRace => ev.kind == Career.Kind.Sprint || ev.kind == Career.Kind.Circuit;
        bool IsRaceLike => IsRace || ev.kind == Career.Kind.SpeedTrap || ev.kind == Career.Kind.Smash;

        List<Vector3> raceRoute;
        int lapLen, racePlace = 4, nextArch, nextTrap;
        long trapSum;
        readonly List<int> archIdx = new List<int>(), trapIdx = new List<int>();
        readonly List<Light> trapFlash = new List<Light>();
        GameObject raceRoot;
        float flashT;

        void RaceStart()
        {
            DriftCamera.LaqtaEnabled = false;   // no slow motion in a race
            var baseRoute = RaceRoutes.Get(ev.route);
            if (baseRoute == null || baseRoute.Count < 10) { Debug.LogWarning("[Race] no route " + ev.route); return; }
            lapLen = baseRoute.Count;
            raceRoute = ev.kind == Career.Kind.Circuit ? RaceRoutes.Laps(baseRoute, Mathf.Max(1, ev.laps)) : baseRoute;
            raceRoot = new GameObject("DK_Race");

            // the grid: you on the left of the line, the rivals around and behind you
            Vector3 p0 = raceRoute[2], f0 = (raceRoute[4] - raceRoute[2]).normalized; f0.y = 0f; f0.Normalize();
            Vector3 r0 = Vector3.Cross(Vector3.up, f0);
            float lane = Mathf.Min(2.4f, ev.width * 0.22f);
            var rot = Quaternion.LookRotation(f0);
            var rb = car.Body;
            Vector3 me = p0 - r0 * lane + Vector3.up * 0.6f;
            rb.position = me; rb.rotation = rot; car.transform.SetPositionAndRotation(me, rot);
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;

            if (IsRace && ev.rivalCars != null)
            {
                Vector3[] slots = { r0 * lane + f0 * 1f, -r0 * lane - f0 * 8f, r0 * lane - f0 * 9f };
                float[] skill = { 1.0f, 0.97f, 1.02f };
                for (int i = 0; i < ev.rivalCars.Length && i < slots.Length; i++)
                {
                    var rr = RivalRacer.Spawn(ev.rivalCars[i], p0 + slots[i] + Vector3.up * 0.6f, rot, raceRoute, (i % 2 == 0 ? 1f : -1f) * lane * 0.8f, skill[i] * (0.96f + 0.03f * ev.difficulty), car);
                    if (rr != null) { rr.car.Body.isKinematic = true; rivals.Add(rr); }
                }
            }

            // arches: the start gantry, checkpoints along the way, the finish
            var kit = new MeshKit(); var glow = new MeshKit(); var chk = new MeshKit();
            Arch(kit, glow, chk, 3, true);
            if (ev.kind == Career.Kind.Circuit)
            {
                for (int q = 1; q < 4; q++) archIdx.Add(lapLen * q / 4);   // three splits a lap, repeated each lap
                var all = new List<int>();
                for (int l = 0; l < Mathf.Max(1, ev.laps); l++) foreach (var a in archIdx) all.Add(a + l * (lapLen - 1));
                for (int l = 1; l < Mathf.Max(1, ev.laps); l++) all.Add(l * (lapLen - 1));   // the line again each lap
                all.Sort(); archIdx.Clear(); archIdx.AddRange(all);
                foreach (var a in archIdx) if (a < lapLen) Arch(kit, glow, chk, a, false);
            }
            else
            {
                for (int a = 40; a < raceRoute.Count - 25; a += 38) archIdx.Add(a);
                foreach (var a in archIdx) Arch(kit, glow, chk, a, false);
                Arch(kit, glow, chk, raceRoute.Count - 4, true);
            }
            if (ev.kind == Career.Kind.Smash) BuildCrates();
            if (ev.kind == Career.Kind.SpeedTrap)
            {
                archIdx.Clear();
                int n = Mathf.Max(3, ev.traps);
                for (int t = 1; t <= n; t++) trapIdx.Add(Mathf.RoundToInt(raceRoute.Count * (t / (float)(n + 1))));
                foreach (var t in trapIdx) Trap(kit, glow, t);
            }
            kit.ToObject("Arches", raceRoot.transform, Mat.Paint("M_ArchPost", new Color(0.1f, 0.1f, 0.11f), 0.4f, 0.4f));
            glow.ToObject("ArchGlow", raceRoot.transform, Mat.Glow("M_ArchGlow", new Color(1f, 0.72f, 0.18f), 2.2f));
            chk.ToObject("ArchChecks", raceRoot.transform, Mat.Paint("M_ArchCheck", new Color(0.95f, 0.95f, 0.95f), 0.3f));
            nextArch = 0; nextTrap = 0; trapSum = 0; playerIdx = 0;

            // the big arrow points along the race to the next arch (or camera, or the line)
            Guide.Add("race", ev.titleAr, null, null, () => NextMark(), UIKit.Gold, -2);
            Guide.Set(Guide.Get("race"));
            if (GetComponent<GuideHUD>() == null) { var gh = gameObject.AddComponent<GuideHUD>(); gh.car = car; gh.hud = hud; gh.raceMode = true; }
        }

        Vector3? NextMark()
        {
            if (raceRoute == null) return null;
            int i = raceRoute.Count - 4;
            if (ev.kind == Career.Kind.SpeedTrap && nextTrap < trapIdx.Count) i = trapIdx[nextTrap];
            else if (nextArch < archIdx.Count) i = archIdx[nextArch];
            // never further than ~180 m ahead, so the arrow follows the road's turns
            i = Mathf.Min(i, playerIdx + 30);
            return raceRoute[Mathf.Clamp(i, 0, raceRoute.Count - 1)];
        }

        /// An arch across the road at route point i: two posts, a beam with a glowing strip (and a chequered band at
        /// the start and finish).
        void Arch(MeshKit kit, MeshKit glow, MeshKit chk, int i, bool line)
        {
            i = Mathf.Clamp(i, 1, raceRoute.Count - 2);
            Vector3 p = raceRoute[i], f = (raceRoute[i + 1] - raceRoute[i - 1]); f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            float hw = ev.width * 0.5f + 1.2f, h = 6.2f;
            var q = Quaternion.LookRotation(f);
            foreach (float s in new[] { -1f, 1f }) kit.Box(p + r * s * hw + Vector3.up * h * 0.5f, new Vector3(0.55f, h, 0.55f), q);
            kit.Box(p + Vector3.up * h, new Vector3(hw * 2f + 0.6f, 0.9f, 0.6f), q);
            glow.Box(p + Vector3.up * h + f * -0.32f, new Vector3(hw * 2f - 0.6f, 0.36f, 0.04f), q);
            glow.Box(p + Vector3.up * h + f * 0.32f, new Vector3(hw * 2f - 0.6f, 0.36f, 0.04f), q);
            if (line)
            {
                // a chequered band on the road and on the beam
                int n = Mathf.RoundToInt(ev.width / 1f);
                for (int k = 0; k < n; k++)
                    for (int row = 0; row < 2; row++)
                        if ((k + row) % 2 == 0) chk.Box(p + r * (-ev.width * 0.5f + k + 0.5f) + f * (row - 0.5f) + Vector3.up * 0.03f, new Vector3(1f, 0.01f, 1f), q);
                for (int k = 0; k < n; k++) if (k % 2 == 0) chk.Box(p + r * (-ev.width * 0.5f + k + 0.5f) + Vector3.up * (h + 0.75f), new Vector3(1f, 0.5f, 0.1f), q);
            }
        }

        /// A radar speed camera on a pole at the roadside, with a flash.
        void Trap(MeshKit kit, MeshKit glow, int i)
        {
            Vector3 p = raceRoute[i], f = (raceRoute[i + 1] - raceRoute[i - 1]); f.y = 0f; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Vector3 b = p + r * (ev.width * 0.5f + 2f);
            var q = Quaternion.LookRotation(-f);
            kit.Box(b + Vector3.up * 2.6f, new Vector3(0.25f, 5.2f, 0.25f), q);
            kit.Box(b + Vector3.up * 5.4f - r * 0.5f, new Vector3(1.4f, 0.8f, 0.9f), q);
            glow.Box(b + Vector3.up * 5.4f - r * 0.5f - f * 0.47f, new Vector3(0.5f, 0.5f, 0.05f), q);
            var l = new GameObject("TrapFlash").AddComponent<Light>();
            l.transform.SetParent(raceRoot.transform, false);
            l.transform.position = b + Vector3.up * 5.4f - f * 1f;
            l.type = LightType.Point; l.range = 40f; l.intensity = 0f; l.color = new Color(0.9f, 0.95f, 1f); l.shadows = LightShadows.None;
            trapFlash.Add(l);
        }

        void RaceUpdate()
        {
            if (raceRoute == null) return;
            RivalRacer.ProgressOf(car.transform.position, raceRoute, ref playerIdx);
            if (IsRace)
            {
                int ahead = 0;
                foreach (var r in rivals) if (r != null && (r.finished || r.index > playerIdx)) ahead++;
                int nowPlace = ahead + 1;
                if (nowPlace < racePlace && elapsed > 2f) hud.Pop(nowPlace == 1 ? "الأول!" : "تقدّمت!", UIKit.Gold);
                racePlace = nowPlace;
            }
            // checkpoints: a split and a sound as you go under each arch
            while (nextArch < archIdx.Count && playerIdx >= archIdx[nextArch])
            {
                nextArch++;
                Sfx.Play("ui_click", 0.9f);
                hud.Callout(UIKit.Ar("نقطة " + UIKit.Num(nextArch) + "  •  " + Clock(elapsed)), UIKit.Gold);
            }
            // speed traps
            if (flashT > 0f) { flashT -= Time.deltaTime; foreach (var l in trapFlash) l.intensity = Mathf.Max(0f, l.intensity - 400f * Time.deltaTime); }
            while (nextTrap < trapIdx.Count && playerIdx >= trapIdx[nextTrap])
            {
                int kmh = Mathf.RoundToInt(car.SpeedKmh);
                trapSum += kmh;
                if (nextTrap < trapFlash.Count) trapFlash[nextTrap].intensity = 60f;
                flashT = 0.25f;
                nextTrap++;
                Sfx.Play("camera_shutter", 1f);
                hud.Pop(UIKit.Num(kmh) + " كم/س", kmh >= 180 ? UIKit.Gold : UIKit.Cream);
            }
            if (ev.knockout) Knockout();
            if (finished) return;
            if (ev.kind == Career.Kind.Smash) CountCrates();
            // the finish
            if (playerIdx >= raceRoute.Count - 4)
            {
                if (ev.kind == Career.Kind.SpeedTrap) { Finish(trapSum); return; }
                if (ev.kind == Career.Kind.Smash) { Finish(smashed); return; }
                Finish(Mathf.Max(0, 4 - racePlace));   // 1st = 3 stars, 4th = none
            }
        }

        string RaceHudLine()
        {
            string clock = Clock(ev.seconds > 0f ? Mathf.Max(0f, timeLeft) : elapsed);
            if (ev.kind == Career.Kind.Smash)
                return clock + "     " + UIKit.Ar("كسرت " + UIKit.Num(smashed) + " من " + UIKit.Num(crates.Count));
            if (ev.kind == Career.Kind.SpeedTrap)
                return clock + "     " + UIKit.Ar("الكاميرا " + UIKit.Num(nextTrap) + " من " + UIKit.Num(trapIdx.Count) + "   •   " + UIKit.Num(trapSum));
            string s = UIKit.Ar("المركز " + UIKit.Num(racePlace) + " من " + UIKit.Num(rivals.Count + 1));
            if (ev.kind == Career.Kind.Circuit && lapLen > 1)
                s = UIKit.Ar("اللفة " + UIKit.Num(Mathf.Min(ev.laps, playerIdx / (lapLen - 1) + 1)) + " من " + UIKit.Num(ev.laps)) + "     " + s;
            return clock + "     " + s;
        }

        // ---------------------------------------------------------------- knockout: last place out every lap
        int lapsDone;
        void Knockout()
        {
            if (lapLen < 2) return;
            int lap = playerIdx / (lapLen - 1);
            if (lap <= lapsDone || lap >= ev.laps) return;
            lapsDone = lap;
            // who is last now (you included)
            RivalRacer last = null; int lastIdx = playerIdx;
            foreach (var r in rivals) if (r != null && !r.finished && r.index < lastIdx) { lastIdx = r.index; last = r; }
            if (last == null)
            {
                hud.Pop("طلعت!", new Color(1f, 0.45f, 0.35f));
                Finish(0);
                return;
            }
            hud.Pop("طلع " + CarCatalog.Get(last.car.name.Replace("Rival_", "")).nameAr, UIKit.Gold);
            Sfx.Play("ui_reward", 0.8f);
            rivals.Remove(last);
            Destroy(last.gameObject);
        }

        // ---------------------------------------------------------------- smash run: crates and barrels to break
        readonly List<Rigidbody> crates = new List<Rigidbody>();
        readonly HashSet<Rigidbody> broken = new HashSet<Rigidbody>();
        int smashed;

        void BuildCrates()
        {
            var wood = Mat.Paint("M_DateCrate", new Color(0.62f, 0.44f, 0.24f), 0.2f);
            var barrel = Mat.Paint("M_Barrel", new Color(0.72f, 0.22f, 0.14f), 0.4f, 0.3f);
            var rnd = new System.Random(7);
            for (int i = 18; i < raceRoute.Count - 10; i += 9)
            {
                Vector3 p = raceRoute[i], f = (raceRoute[i + 1] - raceRoute[i - 1]); f.y = 0f; f.Normalize();
                Vector3 r = Vector3.Cross(Vector3.up, f);
                float side = (float)(rnd.NextDouble() * 2.0 - 1.0) * ev.width * 0.3f;
                int n = 2 + rnd.Next(3);
                for (int k = 0; k < n; k++)
                {
                    bool isBarrel = rnd.NextDouble() < 0.3;
                    var go = GameObject.CreatePrimitive(isBarrel ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                    go.name = "Crate";
                    go.transform.SetParent(raceRoot.transform, false);
                    go.transform.localScale = isBarrel ? new Vector3(0.7f, 0.5f, 0.7f) : new Vector3(0.9f, 0.7f, 0.9f);
                    go.transform.position = p + r * (side + (k % 2) * 0.95f - 0.5f) + Vector3.up * (0.4f + (k / 2) * 0.75f);
                    go.transform.rotation = Quaternion.LookRotation(f) * Quaternion.Euler(0f, (float)rnd.NextDouble() * 30f, 0f);
                    go.GetComponent<MeshRenderer>().sharedMaterial = isBarrel ? barrel : wood;
                    var rb = go.AddComponent<Rigidbody>(); rb.mass = isBarrel ? 25f : 12f;
                    crates.Add(rb);
                }
            }
        }

        void CountCrates()
        {
            foreach (var rb in crates)
            {
                if (rb == null || broken.Contains(rb)) continue;
                // only what you hit counts (not stacks settling when they appear)
                if ((rb.position - car.transform.position).sqrMagnitude > 49f) continue;
                if (rb.linearVelocity.sqrMagnitude > 9f || rb.transform.up.y < 0.6f)
                {
                    broken.Add(rb); smashed++;
                    if (smashed % 5 == 0) hud.Pop(UIKit.Num(smashed) + "!", UIKit.Gold);
                    Sfx.Play("kerb_hit", 0.7f);
                }
            }
        }

        static string Clock(float t) { int s = Mathf.Max(0, Mathf.FloorToInt(t)); return (s / 60) + ":" + (s % 60).ToString("00"); }

        void RaceCleanup() { DriftCamera.LaqtaEnabled = true; if (raceRoot != null) Destroy(raceRoot); if (raceRoute != null) Guide.Remove("race"); }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The roadbook: waypoints off the road (dunes, canyons, wadis) or along it (heritage roads), the co-driver's
    /// bearing to the next one, heritage zones where you keep under 40, fords you cross under 25.
    public class NavigationPhase : StagePhase
    {
        readonly List<(Vector3 p, GameObject go)> points = new List<(Vector3, GameObject)>();
        readonly List<Vector3> zones = new List<Vector3>();
        Transform arrow;
        int next, strikes;
        float strikeCd, zoneWarn;

        public override void Begin()
        {
            float a = R.Along + 70f, b = R.To(spec);
            bool offRoad = Pack.biome == "dunes" || Pack.biome == "canyon" || Pack.biome == "wadi" || Pack.biome == "valley";
            for (int i = 0; i < spec.count; i++)
            {
                float d = Mathf.Lerp(a, b, i / Mathf.Max(1f, spec.count - 1f));
                float lat = i == spec.count - 1 ? 0f : offRoad ? (i % 2 == 0 ? -1f : 1f) * Random.Range(16f, 34f) : (i % 2 == 0 ? -1f : 1f) * 4f;
                var p = World.OnRoad(d, lat);
                points.Add((p, R.Own(Markers.Beacon("DK_Waypoint", p, new Color(1f, 0.75f, 0.2f)))));
            }
            if (spec.heritage)
                foreach (float f in new[] { 0.35f, 0.7f })
                {
                    var p = World.OnRoad(Mathf.Lerp(a, b, f), 0f);
                    zones.Add(p);
                    var z = R.Own(Markers.Beacon("DK_Heritage", p, new Color(0.65f, 0.45f, 1f)));
                    z.transform.localScale = new Vector3(11f, 0.06f, 11f);   // a wide violet ring on the ground: the protected area
                }
            arrow = R.Own(FreeRoam.MakeGuideArrow(new Color(1f, 0.78f, 0.18f, 0.85f), "DK_NavArrow").gameObject).transform;
            if (!PreviewHooks.Active)
                Speak(R.def.chapter == 2 && R.def.n >= 19 ? Campaign.Rita : Campaign.Shaikha, spec.water ? "الماي يغطي الصخر. تحت ٢٥ .. وخل البانزين ثابت." : spec.heritage ? "بالمنطقة البنفسجية لا تزيد عن ٤٠." : "اتبع السهم .. والعلامة الجاية.");
        }

        static string Bearing(float ang)
        {
            float a = Mathf.Abs(ang);
            if (a < 20f) return "قدّام";
            if (a > 140f) return "ورا";
            return ang > 0f ? (a < 70f ? "يمين خفيف" : "يمين") : (a < 70f ? "يسار خفيف" : "يسار");
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            Vector3 p = Car.transform.position;
            if (next < points.Count)
            {
                Vector3 to = points[next].p - p; to.y = 0f;
                float ang = Vector3.SignedAngle(Car.transform.forward, to, Vector3.up);
                Pad.Say("العلامة " + UIKit.Num(next + 1) + " / " + UIKit.Num(points.Count) + "  ·  " + UIKit.Num((long)to.magnitude) + " م  ·  " + Bearing(ang));
                arrow.position = p + Vector3.up * 3.1f;
                arrow.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.1f ? to.normalized : Car.transform.forward);
                if (to.magnitude < 15f)
                {
                    Object.Destroy(points[next].go);
                    next++;
                    Sfx.Play("ui_reward", 0.6f);
                    Hud.Callout(next < points.Count ? "العلامة " + UIKit.Num(next) + " تمام" : "وصلت!", UIKit.Gold);
                }
            }
            // heritage zones: under 40
            foreach (var z in zones)
                if (Vector3.Distance(new Vector3(z.x, 0f, z.z), new Vector3(p.x, 0f, p.z)) < 55f && Car.SpeedKmh > 42f)
                {
                    timeLeft -= dt * 2f;
                    zoneWarn -= dt;
                    if (zoneWarn <= 0f) { zoneWarn = 1.6f; Hud.Callout("منطقة تراثية! خفّف تحت ٤٠", new Color(0.75f, 0.55f, 1f)); }
                }
            // fords: under 25 or the water gets into the engine
            strikeCd -= dt;
            if (spec.water && World.waterLevel > 0f && p.y < World.waterLevel + 0.15f && Car.SpeedKmh > 26f && strikeCd <= 0f)
            {
                strikes++; strikeCd = 2f;
                Hud.Pop(strikes >= 3 ? "الماي دخل المكينة!" : "بطّئ بالماي! " + UIKit.Num(strikes) + " / ٣", new Color(1f, 0.5f, 0.3f));
                Sfx.Play("wx_splash_a", 1f);
                if (strikes >= 3) return Fail("الماي دخل المكينة");
            }
            if (next >= points.Count) { score = (long)Mathf.Max(1f, timeLeft); return Result.Won; }
            if (timeUp) return Fail("خلص الوقت قبل آخر علامة");
            return Result.Running;
        }

        public override void End() { Pad.Say(""); if (arrow != null) Object.Destroy(arrow.gameObject); }
    }

    /// The rescue: get to the stranded car (before his men, sometimes), stop beside it until it is hooked up, then
    /// bring it out to the end of the road behind you.
    public class RescuePhase : StagePhase
    {
        GameObject stranded, beacon;
        Vector3 pickup;
        float pickupAlong, hookT;
        bool hooked;
        readonly List<StageAI> followers = new List<StageAI>();
        readonly List<StageAI> rivals = new List<StageAI>();
        Transform arrow;
        string carId;

        public override void Begin()
        {
            bool afterFight = R.phaseIndex > 0;
            pickupAlong = afterFight ? R.Along + 20f : Mathf.Lerp(R.From(spec), R.To(spec), 0.5f);
            float lat = afterFight ? 7f : (Pack.biome == "dunes" ? 34f : 18f);
            pickup = World.OnRoad(pickupAlong, lat);
            carId = R.def.n == 34 ? Campaign.Zafir : "tr_safari";
            stranded = CarFactory.BuildDisplay(carId, World.transform);
            if (stranded != null)
            {
                stranded.transform.SetPositionAndRotation(pickup, Quaternion.LookRotation(Pack.DirAt(pickupAlong)) * Quaternion.Euler(0f, 35f, afterFight ? 0f : 6f));
                R.Own(stranded);
            }
            beacon = R.Own(Markers.Beacon("DK_Stranded", pickup, new Color(1f, 0.6f, 0.2f)));
            arrow = R.Own(FreeRoam.MakeGuideArrow(new Color(1f, 0.6f, 0.2f, 0.85f), "DK_RescueArrow").gameObject).transform;
            for (int i = 0; i < spec.count; i++)
            {
                var ai = StageAI.Spawn(spec.enemy, Pack, Mathf.Max(0f, R.Along - 30f - i * 15f), i % 2 == 0 ? -4.5f : 4.5f, StageAI.Mode.Race, Car);
                if (ai == null) continue;
                ai.rubberBand = false; ai.skill = 0.92f;
                rivals.Add(R.Own(ai));
            }
            if (afterFight) Pad.Say("القافلة وراك .. اطلع فيها من الوادي");
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            Vector3 p = Car.transform.position;
            if (!hooked)
            {
                Vector3 to = pickup - p; to.y = 0f;
                arrow.position = p + Vector3.up * 3.1f;
                arrow.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.1f ? to.normalized : Car.transform.forward);
                float d = to.magnitude;
                Pad.Say(d > 12f ? "السيارة العالقة: " + UIKit.Num((long)d) + " م" : Car.SpeedKmh > 6f ? "وقّف جنبها" : "نشبكها .. " + UIKit.Num(Mathf.CeilToInt(2.5f - hookT)));
                if (d < 12f && Car.SpeedKmh < 6f) hookT += dt; else hookT = Mathf.Max(0f, hookT - dt);
                foreach (var r in rivals) if (r != null && r.Along >= pickupAlong - 5f) return Fail("رجاله وصلوا قبلك");
                if (hookT >= 2.5f) Hook();
            }
            else
            {
                arrow.gameObject.SetActive(false);
                float behind = 0f;
                foreach (var f in followers) if (f != null) behind = Mathf.Max(behind, Vector3.Distance(f.transform.position, p));
                Pad.Say(behind > 120f ? "انتظرهم .. بعدوا عنك" : "وصّلهم للمخرج");
                if (AtEnd) { score = (long)Mathf.Max(1f, timeLeft); return Result.Won; }
            }
            if (timeUp) return Fail("خلص الوقت");
            return Result.Running;
        }

        void Hook()
        {
            hooked = true;
            Sfx.Play("ui_reward", 0.8f); Hud.Pop("شبكتها!", UIKit.Gold);
            if (stranded != null) Object.Destroy(stranded);
            if (beacon != null) Object.Destroy(beacon);
            foreach (var r in rivals) if (r != null) { r.mode = StageAI.Mode.Chase; r.aggressive = true; }
            int n = R.phaseIndex > 0 ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                var ai = StageAI.Spawn(i == 0 ? carId : "tr_pickup", Pack, pickupAlong - i * 10f, 0f, StageAI.Mode.Follow, Car);
                if (ai == null) continue;
                ai.followGap = 12f + i * 11f;
                followers.Add(R.Own(ai));
            }
        }

        public override void End() { Pad.Say(""); }
    }

    /// A photograph: stop at the viewpoint, the lens frames the subject (the sea, a fort, his trucks), the hand is
    /// never quite still; take it when the subject sits in the middle of the frame.
    public class PhotoPhase : StagePhase
    {
        readonly List<(Vector3 at, Vector3 subject, GameObject go)> spots = new List<(Vector3, Vector3, GameObject)>();
        int next, points;
        bool framing;
        ActionPad.Btn shutter;
        float sway;
        Transform arrow;

        public override void Begin()
        {
            for (int i = 0; i < spec.count; i++)
            {
                float d = Mathf.Min(R.Along + 90f + i * 160f, R.L * (Pack.closedLoop ? 1f : 0.97f) - 10f);
                var at = World.OnRoad(d, 5f);
                spots.Add((at, Subject(d, i), R.Own(Markers.Beacon("DK_Viewpoint", at, new Color(0.35f, 0.75f, 1f)))));
            }
            shutter = Pad.Button("صوّر", new Vector2(-60f, 330f), 170f, new Color(0.35f, 0.75f, 1f), Shoot);
            shutter.Show(false);
            arrow = R.Own(FreeRoam.MakeGuideArrow(new Color(0.35f, 0.75f, 1f, 0.85f), "DK_PhotoArrow").gameObject).transform;
        }

        /// What to photograph from a viewpoint: the sea on the coast, the nearest old building on a heritage road,
        /// a parked smuggling truck in the hills.
        Vector3 Subject(float d, int i)
        {
            var at = World.OnRoad(d, 0f);
            if (Pack.biome == "coast" && Pack.water > 0f) return new Vector3(Mathf.Max(0f, at.x - 260f), Pack.water + 6f, at.z + 40f);
            PropDef best = null; float bd = 260f;
            foreach (var p in Pack.props)
            {
                if (p.t != "Mudbrick_House" && p.t != "Tower" && p.t != "Whitewash_House" && p.t != "Rock_Spire") continue;
                float dd = Vector3.Distance(p.Pos, at);
                if (dd > 25f && dd < bd) { bd = dd; best = p; }
            }
            if (best != null && R.def.n != 21) return best.Pos + Vector3.up * best.h * 0.5f;
            // his hidden trucks, parked off the road
            var tp = World.OnRoad(d + 40f, 55f);
            var tr = CarFactory.BuildDisplay(i % 2 == 0 ? "tr_pickup" : "tr_suv", World.transform);
            if (tr != null) { tr.transform.SetPositionAndRotation(tp, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)); R.Own(tr); }
            return tp + Vector3.up * 1.2f;
        }

        void Shoot()
        {
            if (!framing) return;
            var s = spots[next];
            var sp = R.worldCam.WorldToScreenPoint(s.subject);
            float off = sp.z < 0f ? 1f : Vector2.Distance(new Vector2(sp.x, sp.y), new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)) / Screen.height;
            Sfx.Play("Q8/A14_camera_shutter", 1f);
            Pad.Flash(new Color(1f, 1f, 1f, 0.7f));
            int got = off < 0.08f ? 2 : off < 0.2f ? 1 : 0;
            if (got == 0) { Hud.Callout("طلعت برّا الإطار .. جرّب مرة ثانية", new Color(1f, 0.6f, 0.35f)); return; }
            Sfx.Play("Q8/U09_photo_saved", 0.8f);
            Hud.Pop(got == 2 ? "صورة ممتازة!" : "صورة زينة", UIKit.Gold);
            points += got;
            framing = false;
            shutter.Show(false);
            R.HoldCamera(false);
            Hud.ShowDriveControls(true);
            Object.Destroy(s.go);
            next++;
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            if (next >= spots.Count) { score = Mathf.Clamp(1 + points / Mathf.Max(1, spots.Count), 1, 3); return Result.Won; }
            var s = spots[next];
            Vector3 p = Car.transform.position;
            if (!framing)
            {
                Vector3 to = s.at - p; to.y = 0f;
                arrow.gameObject.SetActive(true);
                arrow.position = p + Vector3.up * 3.1f;
                arrow.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.1f ? to.normalized : Car.transform.forward);
                Pad.Say("نقطة التصوير: " + UIKit.Num((long)to.magnitude) + " م");
                if (to.magnitude < 11f && Car.SpeedKmh < 6f)
                {
                    framing = true; sway = 0f;
                    R.Stop();
                    Hud.ShowDriveControls(false);
                    R.HoldCamera(true);
                    shutter.Show(true);
                    arrow.gameObject.SetActive(false);
                    Pad.Say("خلّ الهدف بنص الإطار .. وصوّر");
                }
            }
            else
            {
                // the hand drifts: the subject wanders round the middle of the frame
                sway += dt;
                Vector3 eye = p + Vector3.up * 1.4f;
                Vector3 look = s.subject - eye;
                Vector3 right = Vector3.Cross(Vector3.up, look.normalized);
                float amp = look.magnitude * 0.05f;
                Vector3 aim = s.subject + right * Mathf.Sin(sway * 0.9f) * amp + Vector3.up * Mathf.Sin(sway * 1.37f + 1f) * amp * 0.6f;
                R.Look(eye, aim, 22f, 1f - Mathf.Exp(-5f * dt));
                Pad.Crosshair(true);
            }
            return Result.Running;
        }

        public override void End()
        {
            Pad.Say(""); Pad.Crosshair(false); shutter.Show(false);
            if (framing) { R.HoldCamera(false); Hud.ShowDriveControls(true); }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// الرصد: parked in the dark, watch the deal through the thermal lens and tag the men without being seen. The
    /// detection meter fills if the car moves, or when a guard wanders close.
    public class StakeoutPhase : StagePhase
    {
        readonly List<Gunman> men = new List<Gunman>();
        Gunman guard;
        Vector3 site, eye;
        ActionPad.Btn lens;
        ActionPad.Meter detect;
        bool lensOn;
        float detection, guardT;
        int tagged;

        public override void Begin()
        {
            R.Stop();
            var root = R.Own(new GameObject("DK_StakeoutSite")).transform;
            site = RoadAhead(80f, 16f);
            var face = (Car.transform.position - site).normalized;
            for (int i = 0; i < spec.count + 1; i++)
            {
                Vector3 p = site + Quaternion.Euler(0f, i * 360f / (spec.count + 1), 0f) * Vector3.forward * Random.Range(2.5f, 5f);
                p.y = World.GroundY(p);
                var g = Gunman.Spawn(root, p, (site - p).normalized, i, false);
                g.hostile = false;
                men.Add(g);
            }
            // the cars the deal came in
            foreach (var off in new[] { new Vector3(6f, 0f, 3f), new Vector3(-6f, 0f, -2f) })
            {
                var c = CarFactory.BuildDisplay(off.x > 0f ? "tr_suv" : "tr_sedan_big", root);
                if (c == null) continue;
                Vector3 p = site + off; p.y = World.GroundY(p);
                c.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Quaternion.Euler(0f, off.x * 9f, 0f) * face));
            }
            // a guard who walks out toward the road now and then
            Vector3 gp = site + face * 8f; gp.y = World.GroundY(gp);
            guard = Gunman.Spawn(root, gp, face, 7, false);
            guard.hostile = false;
            eye = Car.transform.position + Vector3.up * 1.15f + Car.transform.forward * 0.3f;
            R.HoldCamera(true);
            R.Look(eye, site + Vector3.up * 1.2f, 46f);
            lens = Pad.Button("العدسة", new Vector2(-60f, 330f), 170f, new Color(0.95f, 0.55f, 0.15f), () => SetLens(!lensOn));
            detect = Pad.Bar("الانكشاف", -150f, new Color(1f, 0.4f, 0.3f));
            Pad.AimMode = true;
            Pad.Say("اضغط العدسة، والمس الرجال عشان تعلّمهم");
            Sfx.Music("M04_mus_stakeout_loop");
            if (!PreviewHooks.Active) Speak(Campaign.Detective, "لا تتحرك. العدسة الحرارية .. وعلّم الوجوه.");
        }

        void SetLens(bool on)
        {
            lensOn = on;
            Sfx.Play(on ? "Q8/A10_thermal_on" : "Q8/A10_thermal_off", 0.9f);
            Pad.Tint(on ? new Color(0.55f, 0.18f, 0.02f, 0.32f) : new Color(0f, 0f, 0f, 0f));
            foreach (var m in men) m.ShowHeat(on && !m.tagged);
            guard.ShowHeat(on);
            lens.Text(on ? "اطفي" : "العدسة");
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            // the guard strolls toward the road and back
            guardT += dt;
            Vector3 gHome = site + (eye - site).normalized * 8f;
            Vector3 gOut = Vector3.Lerp(site, eye, 0.62f);
            float k = Mathf.PingPong(guardT / 14f, 1f);
            Vector3 gp = Vector3.Lerp(gHome, gOut, Mathf.SmoothStep(0f, 1f, k)); gp.y = World.GroundY(gp);
            guard.transform.position = gp;
            guard.transform.rotation = Quaternion.LookRotation(((Mathf.PingPong(guardT / 14f + 0.01f, 1f) > k) ? gOut - gHome : gHome - gOut).normalized + Vector3.up * 0f);
            float gd = Vector3.Distance(gp, Car.transform.position);

            // what gives you away: moving the car, a guard close by
            float rise = 0f;
            if (Car.SpeedKmh > 2f) rise += 0.45f;
            if (gd < 20f) rise += (20f - gd) / 20f * 0.35f;
            detection = Mathf.Clamp01(detection + (rise > 0f ? rise * dt : -0.05f * dt));
            detect.Set(detection, Color.Lerp(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.25f, 0.2f), detection));
            if (detection > 0.6f && Random.value < dt * 2f) Sfx.Play("Q8/A11_detection_alarm_rising", 0.5f);

            // the view: wide through the windscreen, tight through the lens
            R.Look(eye, site + Vector3.up * 1.2f, lensOn ? 17f : 46f, 1f - Mathf.Exp(-6f * dt));

            var tap = Pad.TakeTap();
            if (tap.HasValue)
            {
                if (!lensOn) Pad.Say("افتح العدسة أول");
                else
                {
                    var pts = new List<Vector3>();
                    foreach (var m in men) pts.Add(m.tagged ? Vector3.down * 9999f : m.transform.position + Vector3.up * 1.3f);
                    int i = PickNearest(tap.Value, pts, 120f);
                    if (i >= 0)
                    {
                        men[i].tagged = true; men[i].ShowHeat(false); tagged++;
                        Sfx.Play("Q8/A14_camera_shutter", 0.9f); Sfx.Play("Q8/U09_photo_saved", 0.6f);
                        Pad.Flash(new Color(1f, 1f, 1f, 0.35f));
                        Hud.Callout("تعلّم " + UIKit.Num(tagged) + " / " + UIKit.Num(spec.count), UIKit.Gold);
                    }
                }
            }
            if (tagged >= spec.count) { score = (long)Mathf.Max(1f, timeLeft); Pad.Say(""); return Result.Won; }
            if (detection >= 1f || timeUp)
            {
                // spotted: the last phase ends here; otherwise the ambush begins
                if (LastPhase) return Fail(timeUp ? "خلص الوقت قبل لا تعلّمهم" : "انكشفت .. شافوك");
                score = 0; Hud.Pop("انكشفت!", new Color(1f, 0.4f, 0.3f)); Sfx.Play("Q8/A11_detection_alarm_rising", 1f);
                return Result.Won;
            }
            return Result.Running;
        }

        public override void End()
        {
            Pad.Tint(new Color(0f, 0f, 0f, 0f)); Pad.AimMode = false; Pad.Say("");
            lens.Show(false); detect.Show(false);
            R.HoldCamera(false);
            foreach (var m in men) if (m != null) Object.Destroy(m.gameObject);
            if (guard != null) Object.Destroy(guard.gameObject);
        }
    }

    /// الاشتباك: the car is your cover. Tap a man when he stands up to fire, hold تغطّى to duck behind the car,
    /// reload when the magazine is out. Two hits put a man down. Your car takes the bursts you don't duck.
    public class ShootoutPhase : StagePhase
    {
        readonly List<Gunman> men = new List<Gunman>();
        ActionPad.Btn duck, reload;
        ActionPad.Meter hp;
        int ammo = 8, down;
        float reloadT, camLow;
        Vector3 site, eye;

        public override void Begin()
        {
            R.Stop();
            Hud.ShowDriveControls(false);
            var root = R.Own(new GameObject("DK_Gunfight")).transform;
            site = RoadAhead(30f, 2f);
            for (int i = 0; i < spec.count; i++)
            {
                float along = 22f + (i % 3) * 6f + Random.Range(-2f, 2f);
                float lat = -13f + 26f * (spec.count > 1 ? i / (float)(spec.count - 1) : 0.5f) + Random.Range(-2f, 2f);
                Vector3 p = RoadAhead(along, lat);
                var g = Gunman.Spawn(root, p, (Car.transform.position - p).normalized, i, true);
                g.Activate(Car.transform);
                g.OnShotAtPlayer += OnBurst;
                men.Add(g);
            }
            eye = Car.transform.position - Car.transform.forward * 3.2f + Vector3.up * 2.1f;
            R.HoldCamera(true);
            R.Look(eye, site + Vector3.up * 1f, 50f);
            duck = Pad.Button("تغطّى", new Vector2(-60f, 60f), 190f, new Color(0.2f, 0.6f, 0.9f));
            reload = Pad.Button("تعبئة ٨", new Vector2(-300f, 60f), 150f, new Color(0.95f, 0.75f, 0.2f), Reload);
            hp = Pad.Bar("السيارة", -150f, new Color(0.3f, 0.85f, 0.4f));
            Pad.AimMode = true;
            Pad.Crosshair(true);
            Pad.Say("المس الرجل لما يوقف عشان ترمي");
            Sfx.Music("M05_mus_shootout_loop");
        }

        void OnBurst(Gunman g)
        {
            if (duck.Pressed) { Sfx.PlayAt("Q8/A03_bullet_hit_concrete", Car.transform.position + Vector3.up * 0.6f, 0.6f, 60f); return; }
            if (Random.value < 0.6f) R.Damage(Random.Range(5f, 9f), g.transform.position);
            else Sfx.Play("Q8/A04_bullet_whiz_by", 0.7f);
        }

        void Reload()
        {
            if (reloadT > 0f || ammo == 8) return;
            reloadT = 1.4f;
            Sfx.Play("Q8/A01_sidearm_reload", 0.9f);
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            if (reloadT > 0f) { reloadT -= dt; if (reloadT <= 0f) { ammo = 8; } }
            reload.Text(reloadT > 0f ? "..." : "تعبئة " + UIKit.Num(ammo));
            reload.Fill(reloadT > 0f ? 1f - reloadT / 1.4f : ammo / 8f);
            hp.Set(R.health / 100f, Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.3f, 0.85f, 0.4f), R.health / 100f));
            camLow = Mathf.MoveTowards(camLow, duck.Pressed ? 1f : 0f, dt * 5f);
            R.Look(eye - Vector3.up * 1.2f * camLow, site + Vector3.up * (1f - 0.8f * camLow), 50f, 1f - Mathf.Exp(-10f * dt));

            var tap = Pad.TakeTap();
            if (tap.HasValue && !duck.Pressed)
            {
                Pad.Crosshair(true, tap.Value);
                if (reloadT > 0f) { }
                else if (ammo <= 0) Sfx.Play("Q8/A05_empty_mag_click", 0.9f);
                else
                {
                    ammo--;
                    Sfx.Play("Q8/A01_sidearm_shot_v" + Random.Range(1, 4), 0.95f);
                    Pad.Flash(new Color(1f, 0.85f, 0.6f, 0.12f));
                    var pts = new List<Vector3>();
                    foreach (var m in men) pts.Add(m.IsUp ? m.transform.position + Vector3.up * 1.3f : Vector3.down * 9999f);
                    int i = PickNearest(tap.Value, pts, 95f);
                    if (i >= 0)
                    {
                        if (men[i].Shot(1f)) { down++; Hud.Callout("طاح " + UIKit.Num(down) + " / " + UIKit.Num(men.Count), UIKit.Gold); }
                        else Hud.Callout("إصابة", UIKit.Cream);
                    }
                    else
                    {
                        var ray = R.worldCam.ScreenPointToRay(tap.Value);
                        if (Physics.Raycast(ray, out var hit, 120f, ~(1 << 2), QueryTriggerInteraction.Ignore)) Sfx.PlayAt("Q8/A03_bullet_hit_concrete", hit.point, 0.7f, 80f);
                    }
                    if (ammo == 0) Reload();
                }
            }
            if (down >= men.Count) { score = (long)R.health; return Result.Won; }
            if (R.health <= 0f) return Fail("السيارة تعطّلت تحت الرصاص");
            return Result.Running;
        }

        public override void End()
        {
            Pad.AimMode = false; Pad.Crosshair(false); Pad.Say("");
            duck.Show(false); reload.Show(false); hp.Show(false);
            Hud.ShowDriveControls(true);
            R.HoldCamera(false);
            foreach (var m in men) if (m != null) Object.Destroy(m.gameObject);
        }
    }

    /// وضع الشبح: his helicopter sweeps the forest with a searchlight. Stop under the trees and cut the engine and
    /// lights; a cold, dark car under cover is invisible. Move on when the light has gone by.
    public class GhostPhase : StagePhase
    {
        Helicopter heli;
        readonly List<Vector3> covers = new List<Vector3>();
        ActionPad.Btn ghostBtn;
        ActionPad.Meter detect;
        bool ghost;
        float detection, sweepT, powerWas;
        int coverIdx = -1;

        public override void Begin()
        {
            float a = R.From(spec), b = R.To(spec);
            for (int i = 0; i < spec.count; i++)
            {
                float d = Mathf.Lerp(a, b, (i + 1f) / (spec.count + 1f));
                var p = World.OnRoad(d, 0f);
                covers.Add(p);
                var m = R.Own(Markers.Beacon("DK_Cover", p, new Color(0.25f, 0.8f, 0.45f)));
                m.transform.localScale = new Vector3(1.3f, 0.12f, 1.3f);   // a low green ring: the shadow of the trees
            }
            heli = R.Own(Helicopter.Spawn(World.transform, RoadAhead(240f) + Vector3.up * 48f));
            ghostBtn = Pad.Button("طفّي", new Vector2(-640f, 270f), 170f, new Color(0.3f, 0.8f, 0.5f), Toggle);
            detect = Pad.Bar("الانكشاف", -150f, new Color(1f, 0.4f, 0.3f));
            powerWas = Car.gameplayPower;
            Pad.Say("وقف عند الدايرة الخضرا وطفّي المكينة لين يعدّي الضوء");
            Sfx.Music("M04_mus_stakeout_loop");
            if (!PreviewHooks.Active) Speak(Campaign.Detective, "السيارة الباردة تحت الشجر ما تبين. طفّي كل شي .. واصبر.");
        }

        void Toggle()
        {
            ghost = !ghost;
            Sfx.Play(ghost ? "Q8/A12_ghost_mode_engine_cut" : "Q8/A12_ghost_mode_engine_restart", 0.9f);
            Car.gameplayPower = ghost ? 0f : powerWas;
            var ea = Car.GetComponent<EngineAudio>(); if (ea != null) ea.Muted = ghost;
            var cl = Car.GetComponent<CarLights>(); if (cl != null) cl.Off = ghost;
            ghostBtn.Text(ghost ? "شغّل" : "طفّي");
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            Vector3 p = Car.transform.position;
            // nearest cover
            coverIdx = -1;
            for (int i = 0; i < covers.Count; i++) if (Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(covers[i].x, 0f, covers[i].z)) < 11f) coverIdx = i;
            bool hidden = ghost && Car.SpeedKmh < 4f && coverIdx >= 0;

            // the helicopter works the road toward you; when you are under cover it comes right over you
            sweepT += dt;
            float lead = Mathf.Sin(sweepT * 0.45f) * 55f;
            Vector3 sweep = RoadAhead(lead, Mathf.Sin(sweepT * 1.3f) * 14f);
            float suspicion = Mathf.Clamp01((Car.SpeedKmh - 5f) / 40f) * (ghost ? 0f : 1f);
            heli.aim = Vector3.Lerp(sweep, p, coverIdx >= 0 ? 0.85f : suspicion * 0.6f);
            heli.hoverAt = heli.aim + Vector3.up * 46f - Car.transform.forward * 10f;

            bool lit = heli.InLight(p);
            if (lit && !hidden) detection += dt * 0.42f;
            else detection = Mathf.Max(0f, detection - dt * 0.12f);
            detect.Set(Mathf.Clamp01(detection), Color.Lerp(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.25f, 0.2f), detection));
            float lightD = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(heli.LightOnGround.x, 0f, heli.LightOnGround.z));
            Pad.Say(hidden ? "مختفي .. اصبر" : lightD < 35f ? "الضوء جاي! وقف تحت الشجر وطفّي" : coverIdx >= 0 ? "تحت الشجر: طفّي المكينة" : "تحرّك للدايرة الخضرا الجاية");
            if (lit && !hidden && Random.value < dt * 2f) Sfx.Play("Q8/A11_detection_alarm_rising", 0.5f);
            if (detection >= 1f) return Fail("الهليكوبتر شافك");
            if (AtEnd) { score = (long)Mathf.Max(1f, 120f - t); return Result.Won; }
            return Result.Running;
        }

        public override void End()
        {
            if (ghost) Toggle();
            ghostBtn.Show(false); detect.Show(false); Pad.Say("");
            if (heli != null) heli.searchlight = false;
        }
    }

    /// The heist: into the guarded yard slow and dark, keep out of the guards' torch beams, reach the truck. Then the
    /// crew drives it out while you draw them off.
    public class HeistPhase : StagePhase
    {
        readonly List<(Gunman g, Vector3 a, Vector3 b, Light torch)> guards = new List<(Gunman, Vector3, Vector3, Light)>();
        GameObject truck;
        Vector3 truckPos;
        ActionPad.Btn lightsBtn;
        ActionPad.Meter detect;
        float detection;
        bool dark;
        float truckAlong;

        public override void Begin()
        {
            truckAlong = R.Along + Mathf.Min(260f, R.L * 0.35f);
            truckPos = World.OnRoad(truckAlong, 9f);
            var root = R.Own(new GameObject("DK_Yard")).transform;
            truck = CarFactory.BuildDisplay("tr_pickup", root);
            if (truck != null) truck.transform.SetPositionAndRotation(truckPos, Quaternion.LookRotation(Pack.DirAt(truckAlong)));
            R.Own(Markers.Beacon("DK_Truck", truckPos, new Color(1f, 0.75f, 0.2f)));
            for (int i = 0; i < spec.count; i++)
            {
                float d = truckAlong - 120f + i * 70f;
                Vector3 a = World.OnRoad(d, -9f), b = World.OnRoad(d + 30f, 9f);
                var g = Gunman.Spawn(root, a, b - a, i + 2, false);
                g.hostile = false;
                var torch = new GameObject("Torch").AddComponent<Light>();
                torch.transform.SetParent(g.transform, false); torch.transform.localPosition = new Vector3(0.25f, 1.3f, 0.3f);
                torch.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
                torch.type = LightType.Spot; torch.spotAngle = 50f; torch.range = 28f; torch.intensity = 60f; torch.color = new Color(1f, 0.92f, 0.75f);
                guards.Add((g, a, b, torch));
            }
            lightsBtn = Pad.Button("طفّي الأنوار", new Vector2(-640f, 270f), 170f, new Color(0.9f, 0.8f, 0.3f), () =>
            {
                dark = !dark;
                var cl = Car.GetComponent<CarLights>(); if (cl != null) cl.Off = dark;
                lightsBtn.Text(dark ? "شغّل الأنوار" : "طفّي الأنوار");
                Sfx.Play("ui_click", 0.6f);
            });
            detect = Pad.Bar("الانكشاف", -150f, new Color(1f, 0.4f, 0.3f));
            Pad.Say("طفّي الأنوار وادخل بهدوء .. لا تدخل ضوء الحرس");
            Sfx.Music("M16_mus_heist_loop");
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            Vector3 p = Car.transform.position;
            float rise = 0f;
            for (int i = 0; i < guards.Count; i++)
            {
                var (g, a, b, torch) = guards[i];
                if (g == null) continue;
                float k = Mathf.PingPong((t + i * 3.1f) / 9f, 1f);
                Vector3 gp = Vector3.Lerp(a, b, Mathf.SmoothStep(0f, 1f, k)); gp.y = World.GroundY(gp);
                bool forward = Mathf.PingPong((t + i * 3.1f + 0.05f) / 9f, 1f) > k;
                g.transform.SetPositionAndRotation(gp, Quaternion.LookRotation(((forward ? b - a : a - b).normalized)));
                Vector3 to = p - gp; to.y = 0f;
                float d = to.magnitude;
                float ang = Vector3.Angle(g.transform.forward, to);
                if (d < 7f) rise += 1.1f;
                else if (d < 27f && ang < 30f) rise += (Car.SpeedKmh > 18f || !dark ? 1.0f : 0.35f) * (1f - d / 30f) * 2f;
            }
            if (!dark && Atmosphere.IsNight) rise += 0.05f;
            detection = Mathf.Clamp01(detection + (rise > 0f ? rise * dt : -0.08f * dt));
            detect.Set(detection, Color.Lerp(new Color(1f, 0.8f, 0.3f), new Color(1f, 0.25f, 0.2f), detection));
            if (rise > 0.3f && Random.value < dt * 2f) Sfx.Play("Q8/A11_detection_alarm_rising", 0.5f);
            if (detection >= 1f) return Fail("الحرس شافوك");
            if (Vector3.Distance(p, truckPos) < 8f && Car.SpeedKmh < 25f)
            {
                score = (long)Mathf.Max(1f, 100f - t);
                Hud.Pop("الشاحنة لنا!", UIKit.Gold);
                return Result.Won;
            }
            return Result.Running;
        }

        public override void End()
        {
            lightsBtn.Show(false); detect.Show(false); Pad.Say("");
            var cl = Car.GetComponent<CarLights>(); if (cl != null) cl.Off = false;
            // the crew takes the truck out toward the end of the road while you draw his men off
            if (truck != null) Object.Destroy(truck);
            var ai = StageAI.Spawn("tr_pickup", Pack, truckAlong, 3.5f, StageAI.Mode.Convoy, Car);
            if (ai != null) { ai.cruise = 85f; R.Own(ai.gameObject); }
            foreach (var g in guards) if (g.g != null) { g.g.hostile = true; }
        }
    }
}

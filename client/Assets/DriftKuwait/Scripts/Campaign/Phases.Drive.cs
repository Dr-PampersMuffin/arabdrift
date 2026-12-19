using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Shared bits for the phases that are a run down the road: his men or the police behind you, a helicopter over
    /// you, gusts of crosswind, pace notes from the co-driver.
    public abstract class RunPhase : StagePhase
    {
        protected readonly List<StageAI> chasers = new List<StageAI>();
        protected Helicopter heli;
        float bustT, gustT = 5f, gust, noteAt = -1f, respawnT;
        Vector3 gustDir;

        protected void SpawnChasers(int n, bool police, bool aggressive)
        {
            for (int i = 0; i < n; i++)
            {
                string id = police ? "dawriya" : spec.enemy;
                // behind you; at the very start of a point-to-point road there is no behind, so they wait at the line
                // a few metres to the side and give you a head start
                float at = R.Along - 90f - i * 25f, lat = i % 2 == 0 ? -2.5f : 2.5f;
                bool wait = true;   // they always give you a few seconds to get going
                if (!Pack.closedLoop && at < 0f) { at = 0f; lat = (i % 2 == 0 ? -1f : 1f) * (Pack.width * 0.5f + 3f + i * 2f); }
                var ai = StageAI.Spawn(id, Pack, at, lat, StageAI.Mode.Chase, Car);
                if (ai == null && !police) ai = StageAI.Spawn("tr_safari", Pack, at, lat, StageAI.Mode.Chase, Car);
                if (ai == null) continue;
                if (wait) { ai.enabled = false; ai.car.Body.isKinematic = true; waiting.Add(ai); headStart = 4f; Pad.Say("عندك ثواني .. انطلق!"); }
                ai.aggressive = aggressive; ai.skill = 1.04f;
                if (police) ai.Siren();
                chasers.Add(R.Own(ai));
            }
        }

        /// Caught: boxed in at a crawl next to one of them for three seconds.
        readonly List<StageAI> waiting = new List<StageAI>();
        float headStart;

        protected bool Busted(float dt)
        {
            if (headStart > 0f)
            {
                headStart -= dt;
                if (headStart > 0f) return false;
                foreach (var w in waiting) if (w != null) { w.car.Body.isKinematic = false; w.enabled = true; }
                waiting.Clear();
            }
            float nearest = float.MaxValue;
            foreach (var c in chasers) if (c != null && !c.Disabled) nearest = Mathf.Min(nearest, Vector3.Distance(c.transform.position, Car.transform.position));
            if (nearest < 6.5f && Car.SpeedKmh < 12f) bustT += dt; else bustT = Mathf.Max(0f, bustT - dt * 1.5f);
            if (bustT > 1f) Pad.Say("حاصروك! تحرّك");
            // a chaser that fell far behind comes back into the fight
            respawnT -= dt;
            if (respawnT <= 0f)
            {
                respawnT = 2f;
                foreach (var c in chasers)
                {
                    if (c == null || c.Disabled) continue;
                    float gap = R.Progress - c.Progress;
                    if (gap > 260f && R.Along > 80f)
                    {
                        var p = World.OnRoad(R.Along - 90f, 0f) + Vector3.up * 0.6f;
                        c.car.Body.linearVelocity = Car.Body.linearVelocity * 0.8f; c.car.Body.angularVelocity = Vector3.zero;
                        c.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Pack.DirAt(R.Along - 90f)));
                    }
                }
            }
            return bustT > 3f;
        }

        protected float NearestChaser()
        {
            float nearest = 999f;
            foreach (var c in chasers) if (c != null && !c.Disabled) nearest = Mathf.Min(nearest, Vector3.Distance(c.transform.position, Car.transform.position));
            return nearest;
        }

        protected void Heli(float dt)
        {
            if (heli == null) return;
            heli.aim = Car.transform.position + Car.Body.linearVelocity * 0.6f;
            heli.hoverAt = Car.transform.position + Vector3.up * 42f - Car.transform.forward * 25f + Car.Body.linearVelocity * 1.2f;
            heli.searchlight = Atmosphere.IsNight || WeatherSystem.Now == WeatherSystem.State.Storm;
        }

        /// A gust of crosswind every few seconds, felt as a push across the road.
        protected void Wind(float dt)
        {
            gustT -= dt;
            if (gustT <= 0f)
            {
                gustT = Random.Range(5f, 9f); gust = 1f;
                gustDir = Vector3.Cross(Vector3.up, Pack.DirAt(R.Along)) * (Random.value < 0.5f ? -1f : 1f);
                Hud.Callout("ريح عرضية!", UIKit.Cream);
                Sfx.Play("Q8/C19_wind_rush_speed_loop", 0.7f);
            }
            if (gust > 0f)
            {
                gust = Mathf.Max(0f, gust - dt / 1.6f);
                Car.Body.AddForce(gustDir * Car.Body.mass * 3.2f * Mathf.Sin(gust * Mathf.PI) * Mathf.Clamp01(Car.SpeedKmh / 80f), ForceMode.Force);
            }
        }

        /// The co-driver reads the next bend: direction and how tight, a little before you get there.
        protected void PaceNotes()
        {
            float ahead = R.Along + 70f + Car.SpeedKmh * 0.4f;
            if (ahead < noteAt) return;
            Pack.Locate(ahead, out _, out var d0);
            Pack.Locate(ahead + 45f, out _, out var d1);
            float turn = Vector3.SignedAngle(d0, d1, Vector3.up);
            noteAt = ahead + 45f;
            if (Mathf.Abs(turn) < 14f) return;
            int grade = Mathf.Clamp(6 - Mathf.RoundToInt(Mathf.Abs(turn) / 18f), 1, 6);   // 1 tightest .. 6 flat
            string note = (turn > 0f ? "يمين " : "يسار ") + UIKit.Num(grade) + (grade <= 2 ? " .. فرّم!" : grade <= 3 ? " .. خفّف" : "");
            Hud.Ticker(note, grade <= 2 ? new Color(1f, 0.5f, 0.35f) : UIKit.Gold);
        }

        public override void End()
        {
            Pad.Say("");
            foreach (var c in chasers) if (c != null) Object.Destroy(c.gameObject);
            chasers.Clear();
            if (heli != null) heli.searchlight = false;
        }
    }

    /// The chase: his men (or the police) behind you to the end of the road; lose them, never stop beside them.
    public class EscapePhase : RunPhase
    {
        public override void Begin()
        {
            SpawnChasers(spec.count, spec.police, spec.aggressive || !spec.police);
            if (spec.heli) heli = R.Own(Helicopter.Spawn(World.transform, Car.transform.position + Vector3.up * 50f - Car.transform.forward * 60f));
            Sfx.Music(R.def.chapter == 3 ? "M15_mus_north_africa_loop" : "mus_pursuit");
            if (spec.police) Sfx.Play("siren_yelp", 0.7f);
            Hud.InPursuit = false;
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            Heli(dt);
            float near = NearestChaser();
            Hud.MissionTime = UIKit.Dig((long)Mathf.Min(near, 999f)) + " م";
            if (Busted(dt)) return Fail(spec.police ? "الدورية حاصرتك" : "رجاله حاصروك");
            if (AtEnd) { score = (long)Mathf.Clamp(near, 1f, 200f); return Result.Won; }
            return Result.Running;
        }
    }

    /// The race: you against the grid to the end of the road (or round the laps); only first place wins.
    public class RacePhase : RunPhase
    {
        readonly List<StageAI> grid = new List<StageAI>();

        public override void Begin()
        {
            var cars = new List<string> { Campaign.Sahm, Campaign.Zafir, Campaign.Barq, Campaign.Jamuh };
            cars.Remove(R.def.Car);
            for (int i = 0; i < spec.count; i++)
            {
                string id = spec.aggressive && i == spec.count - 1 ? spec.enemy : cars[i % cars.Count];
                var ai = StageAI.Spawn(id, Pack, R.Along + 7f + (i / 2) * 8f, i % 2 == 0 ? -3f : 3f, StageAI.Mode.Race, Car);
                if (ai == null) continue;
                ai.aggressive = spec.aggressive; ai.skill = 0.97f + 0.03f * i + R.def.chapter * 0.01f;
                ai.lane = i % 2 == 0 ? -2.5f : 2.5f;
                grid.Add(R.Own(ai));
            }
        }

        int Place()
        {
            int p = 1;
            foreach (var g in grid) if (g != null && g.Progress > R.Progress) p++;
            return p;
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            if (spec.wind) Wind(dt);
            PaceNotes();
            int place = Place();
            Hud.MissionTime = "المركز " + UIKit.Num(place) + " / " + UIKit.Num(grid.Count + 1);
            foreach (var g in grid) if (g != null && g.Progress >= R.To(spec) + 10f && place > 1) return Fail("سبقك واحد منهم على الخط");
            if (AtEnd)
            {
                if (place > 1) return Fail("خلصت بالمركز " + UIKit.Num(place));
                float lead = float.MaxValue;
                foreach (var g in grid) if (g != null) lead = Mathf.Min(lead, R.Progress - g.Progress);
                score = 1 + (lead > 40f ? 1 : 0) + (lead > 110f ? 1 : 0);
                return Result.Won;
            }
            return Result.Running;
        }

        public override void End()
        {
            base.End();
            foreach (var g in grid) if (g != null) Object.Destroy(g.gameObject);
        }
    }

    /// التركيز: run down his convoy; hold Focus and time slows, then touch a car's tyres to shoot them out. The
    /// meter refills as you drift. Every car stopped before they reach the end of the road.
    public class InterceptionPhase : RunPhase
    {
        readonly List<StageAI> convoy = new List<StageAI>();
        ActionPad.Btn focusBtn;
        float focus = 1f;
        bool slow;
        int stopped;

        public override void Begin()
        {
            for (int i = 0; i < spec.count; i++)
            {
                var ai = StageAI.Spawn(spec.enemy, Pack, R.Along + 70f + i * 26f, i % 2 == 0 ? -2f : 2f, StageAI.Mode.Convoy, Car);
                if (ai == null) continue;
                ai.cruise = 108f; ai.hitPoints = 2f;
                ai.OnDisabled += a => { stopped++; Hud.Pop("وقّفته!", UIKit.Gold); Sfx.PlayAt("Q8/D04_tyre_blowout", a.transform.position, 1f, 150f); };
                convoy.Add(R.Own(ai));
            }
            if (spec.police) SpawnChasers(1, true, false);
            focusBtn = Pad.Button("التركيز", new Vector2(-470f, 270f), 160f, new Color(0.95f, 0.55f, 0.2f));
            if (timeLeft <= 0f) timeLeft = 160f;
            spec.seconds = Mathf.Max(spec.seconds, 160f);
            Sfx.Music("mus_pursuit");
            if (!PreviewHooks.Active) Speak(Campaign.Hamad, "قرّب منهم واضغط التركيز .. الوقت يبطى، المس الكفرات.");
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(Time.unscaledDeltaTime);
            bool want = focusBtn.Pressed && focus > 0.02f;
            if (want != slow)
            {
                slow = want;
                Sfx.Play(slow ? "slowmo_in" : "slowmo_out", 0.8f);
                Pad.AimMode = slow;
                Pad.Crosshair(slow);
                DriftCamera.HeldSlow = slow;
            }
            if (Time.timeScale > 0f) Time.timeScale = Mathf.MoveTowards(Time.timeScale, slow ? 0.32f : 1f, Time.unscaledDeltaTime * 3f);
            Pad.Tint(slow ? new Color(0.9f, 0.45f, 0.1f, 0.14f) : new Color(0f, 0f, 0f, 0f));
            if (slow) focus = Mathf.Max(0f, focus - Time.unscaledDeltaTime * 0.22f);
            else focus = Mathf.Min(1f, focus + Time.unscaledDeltaTime * (R.scorer != null && R.scorer.Drifting ? 0.35f : 0.05f));
            focusBtn.Fill(focus);

            var tap = Pad.TakeTap();
            if (tap.HasValue && slow)
            {
                Pad.Crosshair(true, tap.Value);
                Sfx.Play("Q8/A01_sidearm_shot_v" + Random.Range(1, 4), 0.9f);
                var pts = new List<Vector3>();
                foreach (var c in convoy) pts.Add(c != null && !c.Disabled && Vector3.Distance(c.transform.position, Car.transform.position) < 90f ? c.transform.position + Vector3.up * 0.5f : Vector3.down * 9999f);
                int i = PickNearest(tap.Value, pts, 130f);
                if (i >= 0)
                {
                    Sfx.PlayAt("Q8/A06_tyre_shot_bang_deflate", convoy[i].transform.position, 1f, 120f);
                    if (!convoy[i].Hit(1f, Car.transform.position)) Hud.Callout("كفر! واحد بعد", UIKit.Cream);
                }
            }
            if (Busted(dt)) return Fail("حاصروك");
            if (stopped >= convoy.Count) { score = (long)Mathf.Max(1f, timeLeft); return Result.Won; }
            foreach (var c in convoy) if (c != null && !c.Disabled && c.Progress >= R.To(spec)) return Fail("الموكب وصل .. فاتك");
            if (timeUp) return Fail("خلص الوقت");
            if (AtEnd && stopped < convoy.Count)
            {
                bool any = false; foreach (var c in convoy) if (c != null && !c.Disabled && c.Progress > R.Progress - 30f) any = true;
                if (!any) return Fail("فاتوك");
            }
            Hud.MissionTime = UIKit.Num(stopped) + " / " + UIKit.Num(convoy.Count) + "   " + Mmss(Mathf.Max(0f, timeLeft));
            return Result.Running;
        }

        public override void End()
        {
            base.End();
            DriftCamera.HeldSlow = false;
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            Pad.AimMode = false; Pad.Crosshair(false); Pad.Tint(new Color(0f, 0f, 0f, 0f));
            focusBtn.Show(false);
        }
    }

    /// الصدمة: his men alongside, the armoured car charged; press Slam next to one and he goes off the road. Ramps on
    /// the way for a nitro jump.
    public class SlamPhase : RunPhase
    {
        ActionPad.Btn slamBtn;
        float charge = 1f;
        int takedowns;

        public override void Begin()
        {
            SpawnChasers(spec.count + 1, false, true);
            foreach (var c in chasers) c.OnDisabled += a => { takedowns++; Hud.Pop("طاح!", UIKit.Gold); };
            slamBtn = Pad.Button("الصدمة", new Vector2(-470f, 270f), 160f, new Color(0.9f, 0.25f, 0.2f), Slam);
            if (spec.ramps)
                foreach (float f in new[] { 0.32f, 0.62f })
                {
                    float d = Mathf.Lerp(R.From(spec), R.To(spec), f);
                    var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    ramp.name = "DK_Ramp";
                    var p = World.OnRoad(d, 0f);
                    ramp.transform.SetPositionAndRotation(p + Vector3.up * 0.55f, Quaternion.LookRotation(Pack.DirAt(d)) * Quaternion.Euler(-12f, 0f, 0f));
                    ramp.transform.localScale = new Vector3(7f, 0.4f, 6f);
                    ramp.GetComponent<Renderer>().sharedMaterial = Mat.Paint("M_Ramp", new Color(0.85f, 0.55f, 0.1f), 0.3f, 0.4f);
                    R.Own(ramp);
                }
            Sfx.Music("M16_mus_heist_loop");
            if (!PreviewHooks.Active) Speak(Campaign.BuNabeel, "لما يكون جنبك اضغط الصدمة. وعلى الطلعات .. نيترو.");
        }

        void Slam()
        {
            if (charge < 1f) return;
            charge = 0f;
            Car.Body.AddForce(Car.transform.forward * Car.Body.mass * 4f, ForceMode.Impulse);
            R.cam?.Punch();
            bool hit = false;
            foreach (var c in chasers)
            {
                if (c == null || c.Disabled) continue;
                Vector3 to = c.transform.position - Car.transform.position;
                if (to.magnitude > 9.5f) continue;
                Vector3 side = Vector3.Project(to, Car.transform.right);
                c.car.Body.AddForce((side.normalized + Vector3.up * 0.2f) * c.car.Body.mass * 9f, ForceMode.Impulse);
                c.Hit(5f, Car.transform.position);
                hit = true;
            }
            Sfx.Play(hit ? "Q8/D06_slam_takedown_hit" : "Q8/D01_bump_light", 1f);
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            charge = Mathf.Min(1f, charge + dt / 3.5f);
            slamBtn.Fill(charge);
            Hud.MissionTime = UIKit.Num(takedowns) + " / " + UIKit.Num(spec.count);
            if (takedowns >= spec.count) { score = (long)Mathf.Max(1f, 150f - t); return Result.Won; }
            if (Busted(dt)) return Fail("حاصروك");
            if (AtEnd) return Fail("خلص الطريق وهم وراك");
            return Result.Running;
        }

        public override void End() { base.End(); slamBtn.Show(false); }
    }

    /// Against the clock to the end of the road: hairpins, a rally with the co-driver's notes, a service stop.
    public class TimeTrialPhase : RunPhase
    {
        GameObject bay;
        Vector3 bayPos;
        bool serviced, bayPassed;
        float stopT;

        public override void Begin()
        {
            if (spec.service)
            {
                float d = Mathf.Lerp(R.From(spec), R.To(spec), 0.5f);
                bayPos = World.OnRoad(d, 0f);
                bay = R.Own(Markers.Beacon("DK_ServiceBay", bayPos, new Color(0.3f, 0.7f, 1f)));
            }
            if (spec.heli) heli = R.Own(Helicopter.Spawn(World.transform, Car.transform.position + Vector3.up * 50f));
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            PaceNotes();
            Heli(dt);
            if (bay != null && !serviced)
            {
                float d = Vector3.Distance(Car.transform.position, bayPos);
                if (d < 9f && Car.SpeedKmh < 6f)
                {
                    stopT += dt;
                    Pad.Say("صيانة .. " + UIKit.Num(Mathf.CeilToInt(2.5f - stopT)));
                    if (stopT > 2.5f)
                    {
                        serviced = true; Object.Destroy(bay);
                        var vd = Car.GetComponent<VehicleDamage>(); if (vd != null) vd.Repair();
                        var tw = Car.GetComponent<TyreWear>(); if (tw != null) tw.Refit();
                        Pad.Say(""); Hud.Callout("السيارة جديدة!", UIKit.Gold); Sfx.Play("ui_reward", 0.8f);
                    }
                }
                else stopT = 0f;
                if (!bayPassed && R.Progress > Pack.Project(bayPos, ref bayHint, out _) + 25f) { bayPassed = true; timeLeft -= 10f; Hud.Callout("فاتتك الصيانة -١٠ث", new Color(1f, 0.5f, 0.35f)); }
            }
            if (AtEnd) { score = (long)Mathf.Max(1f, timeLeft); return Result.Won; }
            if (timeUp) return Fail("خلص الوقت");
            return Result.Running;
        }
        int bayHint = -1;
    }

    /// Precision through gates of cones: a clean line through each, every miss costs five seconds.
    public class GatesPhase : RunPhase
    {
        readonly List<(GameObject go, float along, float lateral)> gates = new List<(GameObject, float, float)>();
        int next, missed;

        public override void Begin()
        {
            float a = R.Along + 40f, b = R.To(spec) - 20f;
            for (int i = 0; i < spec.count; i++)
            {
                float d = Mathf.Lerp(a, b, i / Mathf.Max(1f, spec.count - 1f));
                float lat = (i % 2 == 0 ? -1f : 1f) * 2.4f;
                gates.Add((R.Own(Markers.Gate(World, d, 6.5f, lat)), d, lat));
            }
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            if (next < gates.Count && R.Progress >= gates[next].along)
            {
                bool clean = Mathf.Abs(R.Lateral - gates[next].lateral) < 3.25f;
                if (clean) { Hud.Callout("نظيف", UIKit.Gold); Sfx.Play("ui_click", 0.6f); }
                else { missed++; timeLeft -= 5f; Hud.Callout("فاتتك البوابة -٥ث", new Color(1f, 0.5f, 0.35f)); }
                Object.Destroy(gates[next].go);
                next++;
            }
            Pad.Say(next < gates.Count ? "البوابة " + UIKit.Num(next + 1) + " / " + UIKit.Num(gates.Count) : "");
            if (AtEnd || next >= gates.Count && R.Progress >= R.To(spec) - 30f) { score = (long)Mathf.Max(1f, timeLeft); return Result.Won; }
            if (timeUp) return Fail("خلص الوقت");
            return Result.Running;
        }
    }

    /// A timed delivery: the cargo (and the car) takes damage from every knock; through the herd zones, slow.
    /// Sometimes his men are behind you.
    public class ConvoyPhase : RunPhase
    {
        float condition = 100f;
        readonly List<(Vector3 c, float r)> herds = new List<(Vector3, float)>();
        ActionPad.Meter cargo;
        float warnT;

        public override void Begin()
        {
            cargo = Pad.Bar("الحمولة", -150f, new Color(0.35f, 0.8f, 0.45f));
            Car.OnImpact += OnHit;
            if (spec.herd)
                foreach (float f in new[] { 0.3f, 0.55f, 0.8f })
                {
                    float d = Mathf.Lerp(R.From(spec), R.To(spec), f);
                    var p = World.OnRoad(d, 0f);
                    herds.Add((p, 40f));
                    R.Own(Markers.Beacon("DK_Herd", p, new Color(1f, 0.85f, 0.3f)));
                    Herd(p, Pack.DirAt(d));
                }
            if (spec.count > 0 && spec.aggressive) SpawnChasers(spec.count, false, true);
        }

        /// Camels grazing beside the road (the desert's own animals).
        void Herd(Vector3 c, Vector3 along)
        {
            var root = R.Own(new GameObject("DK_HerdZone")).transform;
            root.position = c;
            Vector3 side = Vector3.Cross(Vector3.up, along);
            for (int i = 0; i < 5; i++)
            {
                var cam = Animal.Camel(c + side * Random.Range(12f, 22f) + along * Random.Range(-12f, 12f), root, Random.Range(0.9f, 1.1f), i % 3 == 0);
                cam.range = 18f;   // they graze by the road, and now and then step onto it
            }
        }

        void OnHit(float imp, Vector3 at)
        {
            if (imp < 1400f || !R.running) return;
            float dmg = Mathf.Clamp((imp - 1400f) / 380f, 2f, 25f);
            condition = Mathf.Max(0f, condition - dmg);
            Hud.Callout("-" + UIKit.Num((long)dmg) + "٪ الحمولة", new Color(1f, 0.45f, 0.35f));
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            foreach (var (c, r) in herds)
                if (Vector3.Distance(c, Car.transform.position) < r && Car.SpeedKmh > 32f)
                {
                    condition = Mathf.Max(0f, condition - dt * 6f);
                    warnT -= dt;
                    if (warnT <= 0f) { warnT = 1.5f; Hud.Callout("خفّف! الهجن", new Color(1f, 0.6f, 0.3f)); Sfx.Play("Q8/W12_camel_grunt_v" + Random.Range(1, 4), 0.8f); }
                }
            cargo.Set(condition / 100f, Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(0.35f, 0.8f, 0.45f), condition / 100f));
            if (chasers.Count > 0 && Busted(dt)) return Fail("رجاله حاصروك");
            if (condition <= 0f) return Fail("الحمولة تكسّرت");
            if (AtEnd) { score = (long)condition; return Result.Won; }
            if (timeUp) return Fail("تأخرت .. خلص الوقت");
            return Result.Running;
        }

        public override void End() { base.End(); Car.OnImpact -= OnHit; cargo.Show(false); }
    }
}

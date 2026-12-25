using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The drift battle: points for angle, speed and closeness to the kerb in front of the crowd, against the clock.
    public class DriftBattlePhase : StagePhase
    {
        long start;
        readonly List<Spectator> crowd = new List<Spectator>();
        float excite;

        public override void Begin()
        {
            start = R.scorer != null ? R.scorer.Total : 0;
            if (R.scorer != null) R.scorer.OnBank += Cheer;
            // spectators along the kerbs (the stadiums have their stands)
            if (Pack.biome != "stadium")
            {
                var root = R.Own(new GameObject("DK_Kerbside")).transform;
                for (int i = 0; i < 34; i++)
                {
                    float u = i * 0.97f / 34f + 0.015f;
                    float d = Pack.closedLoop ? u * R.L : Mathf.Lerp(R.From(spec), R.To(spec), u);   // the crowd stands along this phase's stretch
                    float side = i % 2 == 0 ? 1f : -1f;
                    var p = World.OnRoad(d, side * (Pack.width * 0.5f + Random.Range(2.2f, 4.5f)));
                    float yaw = Quaternion.LookRotation(World.OnRoad(d, 0f) - p).eulerAngles.y;
                    var person = PersonKit.Build(PersonKit.RandomLook(), root, p, yaw, Random.Range(1.68f, 1.85f), i % 3 == 0);
                    if (person?.go != null) crowd.Add(new Spectator(person, p, yaw));
                }
            }
            Sfx.Play("Q8/W10_stadium_crowd_cheer", 0.6f);
        }

        void Cheer(long pts)
        {
            excite = Mathf.Min(1f, excite + pts / 3000f);
            if (pts > 2500) Sfx.Play("Q8/W10_stadium_crowd_roar", 0.7f);
            else if (pts > 900) Sfx.Play("crowd_cheer", 0.6f);
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            score = (R.scorer != null ? R.scorer.Total : 0) - start;
            excite = Mathf.Max(0f, excite - dt * 0.25f);
            var cp = Car.transform.position; var cv = Car.Body.linearVelocity;
            foreach (var s in crowd) s.Tick(dt, Time.time, cp, cv, Car.SpeedKmh, Car.DriftAngle, excite);
            Hud.SetStars(score, spec.stars, Hud.MissionTime);
            if (timeUp || (!Pack.closedLoop && AtEnd))
            {
                if (R.scorer != null) score += (long)R.scorer.Current;   // a drift still going at the line counts
                if (spec.stars != null && score < spec.stars[0]) return Fail("ناقصك " + UIKit.Num(spec.stars[0] - score) + " نقطة للنجمة الأولى");
                return Result.Won;
            }
            return Result.Running;
        }

        public override void End()
        {
            if (R.scorer != null) R.scorer.OnBank -= Cheer;
            Hud.ClearStars();
        }
    }

    /// The judged tandem (and the pink-slip duel, and the high-speed lead/chase): two passes, swapping roles. Each
    /// pass is judged out of 100: line 30, angle 20, proximity (chasing) or a steady lead 20, speed 10, control 15,
    /// style 5. Contact never scores; a spin costs control. A duel judges only the gap and the pace.
    public class TandemPhase : StagePhase
    {
        enum State { Setup, Running, Between, Done }
        State state;
        int pass;                  // 0: you chase, 1: you lead
        StageAI rival;
        float passStart, holdT;
        float sOn, sAngle, sProx, sSpeed, sStyle, n;
        int spins, contacts;
        float spinCd;
        readonly float[] passScore = new float[2];
        float rivalScore;
        string rivalId;

        public override void Begin()
        {
            rivalId = spec.rival ?? Campaign.Barq;
            if (rivalId == R.def.Car && !rivalId.StartsWith("tr_")) rivalId = rivalId == Campaign.Zafir ? Campaign.Sahm : Campaign.Zafir;
            rivalScore = Mathf.Clamp(54f + R.def.n * 0.75f, 56f, 82f);
            Car.OnImpact += OnHit;
            Setup();
        }

        void OnHit(float imp, Vector3 at) { if (state == State.Running && imp > 2500f) contacts++; }

        void Setup()
        {
            state = State.Setup; holdT = PreviewHooks.Active ? 0.2f : 2.4f;
            float a = R.From(spec) + 6f;
            if (rival != null) Object.Destroy(rival.gameObject);
            bool youChase = pass == 0;
            float youAt = youChase ? a : a + 14f, rivalAt = youChase ? a + 14f : a;
            Pack.Locate(youAt, out var p, out var f);
            p.y = World.GroundY(p) + 0.6f;
            Car.Body.linearVelocity = Vector3.zero; Car.Body.angularVelocity = Vector3.zero;
            Car.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f));
            Car.Body.isKinematic = true;
            Physics.SyncTransforms();
            rival = StageAI.Spawn(rivalId, Pack, rivalAt, 0f, youChase ? StageAI.Mode.Lead : StageAI.Mode.Follow, Car);
            if (rival != null)
            {
                rival.car.Body.isKinematic = true;
                rival.followGap = spec.duel ? 9f : 6.5f;
                rival.lockSpeed = spec.duel ? 170f : 105f;
                rival.skill = spec.duel ? 1.0f : 0.92f;
                R.Own(rival);
            }
            R.cam?.Snap();
            sOn = sAngle = sProx = sSpeed = sStyle = n = 0f; spins = contacts = 0;
            Hud.Pop(youChase ? "الجولة ١: إنت وراه" : "الجولة ٢: إنت قدّام", UIKit.Gold);
            Pad.Say(youChase ? (spec.duel ? "لا تبعد عنه أكثر من ٢٠ م" : "خلك لازق فيه .. وقلّد خطّه") : (spec.duel ? "لا تخليه يقرب منك" : "قد بخط ثابت .. هو بيلحقك"));
        }

        public override Result Tick(float dt)
        {
            switch (state)
            {
                case State.Setup:
                    holdT -= dt;
                    if (holdT <= 0f)
                    {
                        state = State.Running;
                        Car.Body.isKinematic = false;
                        if (rival != null) rival.car.Body.isKinematic = false;
                        passStart = R.Progress;
                        Sfx.Play("Q8/M11_sting_start", 0.9f);
                    }
                    return Result.Running;
                case State.Between:
                    holdT -= dt;
                    if (holdT <= 0f) { pass = 1; Setup(); }
                    return Result.Running;
                case State.Done:
                    return Result.Won;
            }

            Clock(dt);
            float kmh = Car.SpeedKmh;
            float gap = rival != null ? Vector3.Distance(rival.transform.position, Car.transform.position) : 99f;
            bool ahead = rival != null && R.Progress > rival.Progress;
            if (kmh > 20f)
            {
                n += dt;
                if (Mathf.Abs(R.Lateral) < Pack.width * 0.5f + 1f) sOn += dt;
                sAngle += dt * Mathf.Clamp01(Mathf.Abs(Car.DriftAngle) / 42f);
                if (pass == 0) sProx += dt * (gap < 3f ? 0.4f : gap < 15f ? 1f : gap < 26f ? Mathf.InverseLerp(26f, 15f, gap) : 0f);
                else sProx += dt * (ahead && gap < 28f ? (spec.duel ? (gap > 10f ? 1f : 0.4f) : 1f) : 0f);
                sSpeed += dt * Mathf.Clamp01(kmh / 75f);
                if (R.scorer != null && R.scorer.Drifting) sStyle += dt;
            }
            spinCd -= dt;
            if (Mathf.Abs(Car.DriftAngle) > 110f && spinCd <= 0f) { spins++; spinCd = 3f; Hud.Callout("لفّة! -٥ تحكم", new Color(1f, 0.45f, 0.35f)); }

            float live = Judge();
            Hud.JudgedValue = (long)live;
            Hud.MissionTime = (pass == 0 ? "وراه" : "قدّامه") + "  " + UIKit.Num((long)gap) + " م";

            float lapDone = R.Progress - passStart;
            float needed = Pack.closedLoop ? R.L : R.To(spec) - R.From(spec) - 10f;
            if (lapDone >= needed || (!Pack.closedLoop && AtEnd))
            {
                passScore[pass] = live;
                Hud.Pop(UIKit.Num((long)live) + " / ١٠٠", UIKit.Gold);
                Sfx.Play("Q8/U05_objective_complete", 0.8f);
                Debug.Log($"[Tandem] stage {R.def.n} pass {pass} score {live:F0} (line {sOn / Mathf.Max(1f, n):F2} angle {sAngle / Mathf.Max(1f, n):F2} prox {sProx / Mathf.Max(1f, n):F2} spins {spins} contacts {contacts})");
                if (pass == 0) { state = State.Between; holdT = PreviewHooks.Active ? 0.2f : 1.6f; Car.Body.isKinematic = true; return Result.Running; }
                state = State.Done;
                float avg = (passScore[0] + passScore[1]) * 0.5f;
                score = (long)Mathf.Round(avg);
                Hud.JudgedValue = -1;
                bool beat = avg >= rivalScore;
                if (spec.pinkSlip || spec.duel)
                {
                    Sfx.Play(beat ? "Q8/U10_pink_slip_won" : "Q8/U10_pink_slip_lost", 1f);
                    if (!beat) return Fail("حصلت " + UIKit.Num(score) + " وهو " + UIKit.Num((long)rivalScore) + (spec.pinkSlip ? " .. راحت الورقة" : ""));
                    if (spec.pinkSlip) Hud.Pop("الورقة لك!", UIKit.Gold);
                }
                else if (spec.stars != null && score < spec.stars[0]) return Fail("حكم لطيفة: " + UIKit.Num(score) + " / ١٠٠ .. ناقصك " + UIKit.Num(spec.stars[0] - score));
                return Result.Won;
            }
            // chasing and lost him completely: the pass is over, judged as it stands
            return Result.Running;
        }

        float Judge()
        {
            float k = Mathf.Max(1f, n);
            if (spec.duel)
                return Mathf.Clamp(70f * sProx / k + 20f * sSpeed / k + 10f * sOn / k - 4f * spins - 2f * contacts, 0f, 100f);
            float line = 30f * sOn / k, angle = 20f * sAngle / k * 1.2f, prox = 20f * sProx / k, speed = 10f * sSpeed / k;
            float control = Mathf.Max(0f, 15f - 5f * spins - 3f * contacts), style = 5f * sStyle / k;
            return Mathf.Clamp(line + Mathf.Min(20f, angle) + prox + speed + control + style, 0f, 100f);
        }

        public override void End()
        {
            Car.OnImpact -= OnHit;
            Car.Body.isKinematic = false;
            Hud.JudgedValue = -1;
            Pad.Say("");
            if (rival != null) Object.Destroy(rival.gameObject);
        }
    }

    /// The end: hand الصقّار to the detectives and clear the garage's name, or let the badge go and vanish into the
    /// street with the crew. Either way every stage stays open to replay for its stars.
    public class ChoicePhase : StagePhase
    {
        bool done;
        GameObject ui;

        public override void Begin()
        {
            R.Stop();
            Hud.ShowDriveControls(false);
            Sfx.Music("M18_mus_ending");
            if (PreviewHooks.Active) { Choose(1); return; }
            var c = UIKit.MakeCanvas("DK_Choice", 95);
            ui = c.gameObject;
            var bg = UIKit.Img(c.transform, "Bg", null, new Color(0.03f, 0.04f, 0.06f, 0.86f), true);
            UIKit.Stretch(bg.rectTransform);
            var safe = UIKit.SafeArea(c.transform);
            var title = UIKit.Label(safe, "T", "القرار لك", 84, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1600f, 120f));
            var sub = UIKit.Label(safe, "S", "الصقّار بين إيدينك. شنو بتسوّي؟", 44, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Arabic);
            UIKit.Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(1600f, 70f));
            Option(safe, new Vector2(-380f, -80f), "الشارة", "سلّمه للمحققين .. ونظّف اسم الكراج", 1);
            Option(safe, new Vector2(380f, -80f), "الشارع", "خلّ الشارة واختفِ مع الربع", 2);
        }

        void Option(Transform parent, Vector2 pos, string head, string body, int ending)
        {
            var b = UIKit.Button(parent, "Opt" + ending, ending == 1 ? UIKit.Petrol : UIKit.Ink, () => Choose(ending), "hud/panel_sharp");
            UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), pos, new Vector2(680f, 300f));
            UIKit.Outline(b.transform, new Color(0.97f, 0.72f, 0.16f, 0.6f), "hud/panel_sharp_outline");
            var h = UIKit.Label(b.transform, "H", head, 70, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(640f, 100f));
            var t = UIKit.Label(b.transform, "B", body, 38, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Arabic);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(640f, 120f));
            UIKit.Fit(t, 30, 38);
        }

        void Choose(int ending)
        {
            Campaign.Ending = ending;
            if (ui != null) Object.Destroy(ui);
            var beats = ending == 1
                ? new[] {
                    StoryScene.Beat.Line("story_k_police", Campaign.Detective, "سلّمته. الصقّار ورا القضبان .. والكراج اسمه نظيف من اليوم."),
                    StoryScene.Beat.Line("story_ch1_return", Campaign.Dalal, "رجّعت السهم سليم .. ورجّعت لنا الكراج. الشارع يعرفك الحين بالاسم."),
                    StoryScene.Beat.Line("story_k_crew", Campaign.Mutheeb, "الشارع ما ينام. كل المراحل مفتوحة لك .. ارجع لها وخذ نجومها كلها.") }
                : new[] {
                    StoryScene.Beat.Line("story_k_dunes", Campaign.Rita, "خلّيت الشارة؟ إذاً إنت منّا. الطريق مفتوح .. من البحر للأرز."),
                    StoryScene.Beat.Line("story_k_falconer", Campaign.Saqqar, "تركتني .. بس الشارع ما ينسى. يوم بنتقابل."),
                    StoryScene.Beat.Line("story_k_crew", Campaign.Mutheeb, "الشارع ما ينام. كل المراحل مفتوحة لك .. ارجع لها وخذ نجومها كلها.") };
            if (PreviewHooks.Active) { done = true; return; }
            StoryScene.Play(beats, () => Credits.Roll(() => done = true));
        }

        public override Result Tick(float dt) => done ? Result.Won : Result.Running;
        public override void End() { if (ui != null) Object.Destroy(ui); }
    }
}

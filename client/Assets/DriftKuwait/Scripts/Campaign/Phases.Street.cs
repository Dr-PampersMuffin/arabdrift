using UnityEngine;

namespace DriftKuwait
{
    /// The corniche S-curves: link the bends into one long chain until the multiplier reaches x5 (spec.count).
    /// Reaching x5 wins at once; reaching the end of the stretch with at least x2 still lets you through to the
    /// roundabout (only a run with no chain at all fails).
    public class ComboPhase : StagePhase
    {
        long start;
        int best = 1, said = 1;

        public override void Begin()
        {
            start = R.scorer != null ? R.scorer.Total : 0;
            Sfx.Play("crowd_cheer", 0.5f);
        }

        public override Result Tick(float dt)
        {
            Clock(dt);
            if (R.scorer == null) return AtEnd ? Result.Won : Result.Running;
            score = R.scorer.Total - start + (long)R.scorer.Current;
            int m = R.scorer.Multiplier;
            if (m > best) best = m;
            if (m > said && m >= 2)
            {
                said = m;
                Hud.Callout("x" + UIKit.Dig(m, false) + (m >= spec.count ? " !" : ""), new Color(1f, 0.78f, 0.25f));
            }
            if (R.scorer.Multiplier < 2) said = 1;
            int target = Mathf.Max(2, spec.count);
            if (best >= target) { Hud.Callout("سلسلة كاملة! x" + UIKit.Dig(target, false), new Color(0.4f, 1f, 0.6f)); return Result.Won; }
            if (AtEnd)
            {
                if (best < 2) return Fail("ما ربطت ولا منعطف .. خلك مقحّص من منعطف لمنعطف");
                Hud.Callout("وصلت x" + UIKit.Dig(best, false) + " .. الدوّار قدّامك", new Color(1f, 0.78f, 0.25f));
                return Result.Won;
            }
            return Result.Running;
        }
    }

    /// The roundabout clash: one full turn around the island while drifting (angle swept about the centre counts
    /// only while the car is sliding, close to the ring). An arrow on the ring shows the way round.
    public class RoundaboutPhase : StagePhase
    {
        float swept, lastAng;
        bool has;
        int quarter;
        long start;
        Transform arrow;

        public override void Begin()
        {
            start = R.scorer != null ? R.scorer.Total : 0;
            arrow = FreeRoam.MakeGuideArrow(new Color(0.98f, 0.78f, 0.2f, 0.85f), "DK_RingArrow");
            R.Own(arrow.gameObject);
            Speak(Campaign.Mutheeb, "الدوّار كله لك .. لفّة كاملة وإنت مقحّص، لا تفلت.");
        }

        public override Result Tick(float dt)
        {
            bool timeUp = Clock(dt);
            Vector3 c = StageWorld.S1Ring;
            Vector3 p = Car.transform.position;
            Vector3 rel = p - c; rel.y = 0f;
            float dist = rel.magnitude;
            float ang = Mathf.Atan2(rel.z, rel.x) * Mathf.Rad2Deg;
            bool near = Mathf.Abs(dist - StageWorld.S1RingR) < Pack.width * 0.5f + 6f;
            bool sliding = R.scorer != null && R.scorer.Drifting;
            if (has && near && sliding) swept += Mathf.DeltaAngle(lastAng, ang);
            lastAng = ang; has = true;
            score = (R.scorer != null ? R.scorer.Total - start + (long)R.scorer.Current : 0);
            int q = Mathf.FloorToInt(Mathf.Abs(swept) / 90f);
            if (q > quarter && q < 4) { quarter = q; Hud.Callout(UIKit.Dig(q * 25, false) + "٪ من اللفّة", new Color(1f, 0.78f, 0.25f)); }

            // the way round: the arrow over the car points along the ring, anticlockwise as the road runs
            if (arrow != null)
            {
                Vector3 tan = new Vector3(-rel.z, 0f, rel.x).normalized;
                Vector3 target = dist > StageWorld.S1RingR + 16f ? c + rel.normalized * StageWorld.S1RingR - p : tan;
                target.y = 0f;
                arrow.position = p + Vector3.up * 3.1f;
                if (target.sqrMagnitude > 0.01f) arrow.rotation = Quaternion.LookRotation(target.normalized);
            }

            if (Mathf.Abs(swept) >= 360f) { Hud.Callout("لفّة كاملة! الدوّار لك", new Color(0.4f, 1f, 0.6f)); return Result.Won; }
            if (timeUp) return Fail("ما كمّلت اللفّة وإنت مقحّص .. حاول مرة ثانية");
            return Result.Running;
        }

        public override void End()
        {
            if (arrow != null) Object.Destroy(arrow.gameObject);
        }
    }
}

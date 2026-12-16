using UnityEngine;

namespace DriftKuwait
{
    /// The inside of the hunting 4x4 for the cabin camera: dashboard, steering wheel, front seats and the rear bench,
    /// roof, pillars, door panels; Bu Nabeel at the wheel (left) and the shooter in the passenger seat (right), both
    /// seated. Built around the car body's own size so it fits whichever body the hunt uses.
    public static class HuntCabin
    {
        public const float SeatX = 0.42f, HipY = 0.95f, SeatZ = 0.15f;

        public static Transform Build(Transform car, out PersonKit.Person driver, out PersonKit.Person shooter)
        {
            var root = new GameObject("Cabin").transform;
            root.SetParent(car, false);
            var trim = Mat.Paint("M_CabinTrim", new Color(0.32f, 0.29f, 0.25f), 0.25f);
            var cloth = Mat.Paint("M_CabinSeat", new Color(0.72f, 0.64f, 0.52f), 0.1f);
            var roofM = Mat.Paint("M_CabinRoof", new Color(0.72f, 0.69f, 0.62f), 0.1f);

            var t = new MeshKit();
            t.Box(new Vector3(0f, 1.06f, 1.08f), new Vector3(1.62f, 0.3f, 0.5f));                                  // dashboard
            t.Box(new Vector3(0f, 1.24f, 0.92f), new Vector3(1.62f, 0.06f, 0.2f), Quaternion.Euler(-12f, 0f, 0f));   // dash top lip
            t.Box(new Vector3(0f, 0.56f, -0.25f), new Vector3(1.62f, 0.04f, 2.9f));                                // floor
            t.Box(new Vector3(0f, 0.8f, 0.45f), new Vector3(0.22f, 0.36f, 0.9f));                                  // centre console
            t.Box(new Vector3(0.06f, 1.02f, 0.62f), new Vector3(0.03f, 0.16f, 0.03f), Quaternion.Euler(-20f, 0f, 0f));   // gear lever
            for (int sd = -1; sd <= 1; sd += 2)
            {
                t.Box(new Vector3(sd * 0.83f, 0.92f, -0.25f), new Vector3(0.05f, 0.62f, 2.8f));                    // door panel
                t.Box(new Vector3(sd * 0.8f, 1.52f, -0.22f), new Vector3(0.07f, 0.72f, 0.1f));                     // B pillar
                t.Box(new Vector3(sd * 0.8f, 1.52f, -1.62f), new Vector3(0.07f, 0.72f, 0.16f));                    // C pillar
                Strut(t, new Vector3(sd * 0.8f, 1.2f, 1.2f), new Vector3(sd * 0.76f, 1.88f, 0.66f), 0.07f);       // A pillar
                t.Box(new Vector3(sd * 0.83f, 1.22f, -0.25f), new Vector3(0.06f, 0.05f, 2.8f));                    // window sill
            }
            t.ToObject("Trim", root, trim);

            var r = new MeshKit();
            r.Box(new Vector3(0f, 1.9f, -0.5f), new Vector3(1.64f, 0.05f, 2.4f));                                 // headliner
            r.Box(new Vector3(-0.3f, 1.84f, 0.55f), new Vector3(0.32f, 0.03f, 0.16f));                            // sun visors
            r.Box(new Vector3(0.3f, 1.84f, 0.55f), new Vector3(0.32f, 0.03f, 0.16f));
            r.Box(new Vector3(0f, 1.82f, 0.62f), new Vector3(0.22f, 0.06f, 0.04f));                               // mirror
            r.ToObject("Roof", root, roofM);

            var c = new MeshKit();
            for (int sd = -1; sd <= 1; sd += 2)
            {
                c.Box(new Vector3(sd * SeatX, 0.84f, SeatZ + 0.05f), new Vector3(0.52f, 0.14f, 0.52f));            // cushion
                c.Box(new Vector3(sd * SeatX, 1.26f, SeatZ - 0.24f), new Vector3(0.52f, 0.72f, 0.13f), Quaternion.Euler(-10f, 0f, 0f));   // back
                c.Box(new Vector3(sd * SeatX, 1.62f, SeatZ - 0.3f), new Vector3(0.24f, 0.14f, 0.09f), Quaternion.Euler(-10f, 0f, 0f));    // headrest (low, so the view stays open)
            }
            c.Box(new Vector3(0f, 0.84f, -0.95f), new Vector3(1.5f, 0.14f, 0.5f));                                 // rear bench
            c.Box(new Vector3(0f, 1.24f, -1.22f), new Vector3(1.5f, 0.66f, 0.13f), Quaternion.Euler(-8f, 0f, 0f));
            c.ToObject("Seats", root, cloth);

            // steering wheel: a ring of short segments, tilted toward the driver
            var wheelT = new GameObject("SteeringWheel").transform;
            wheelT.SetParent(root, false);
            wheelT.localPosition = new Vector3(-SeatX, 1.24f, 0.78f);
            wheelT.localRotation = Quaternion.Euler(-62f, 0f, 0f);
            var w = new MeshKit();
            const int N = 18; const float R = 0.19f;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                Strut(w, new Vector3(Mathf.Cos(a0) * R, 0f, Mathf.Sin(a0) * R), new Vector3(Mathf.Cos(a1) * R, 0f, Mathf.Sin(a1) * R), 0.028f);
            }
            Strut(w, Vector3.zero, new Vector3(-R, 0f, 0f), 0.02f); Strut(w, Vector3.zero, new Vector3(R, 0f, 0f), 0.02f); Strut(w, Vector3.zero, new Vector3(0f, 0f, -R), 0.02f);
            w.Box(Vector3.zero, new Vector3(0.09f, 0.04f, 0.09f));
            w.ToObject("Wheel", wheelT, trim);

            // daylight through the glass: a soft fill inside the cabin so the cab is not a black box
            var fill = new GameObject("CabinFill").AddComponent<Light>();
            fill.transform.SetParent(root, false); fill.transform.localPosition = new Vector3(0f, 1.05f, 0.9f);   // low, at the dash: no hot spot on the roof
            fill.type = LightType.Point; fill.range = 2.4f; fill.intensity = 0.55f; fill.color = new Color(1f, 0.95f, 0.86f); fill.shadows = LightShadows.None;

            // the two men
            driver = Seat(car, new PersonKit.Look { key = "driver_bn", head = PersonKit.Headwear.Ghutra, cloth = new Color(0.94f, 0.93f, 0.9f), cloth2 = new Color(0.9f, 0.89f, 0.86f) }, -SeatX);
            shooter = Seat(car, new PersonKit.Look { key = "shooter", head = PersonKit.Headwear.Shemagh, casual = true, cloth = new Color(0.5f, 0.46f, 0.34f), cloth2 = new Color(0.33f, 0.31f, 0.23f) }, SeatX);
            // the driver's hands on the wheel
            Pose(driver, PersonKit.B.ArmL, new Vector3(-62f, 0f, -12f)); Pose(driver, PersonKit.B.ForeL, new Vector3(-28f, 0f, 0f));
            Pose(driver, PersonKit.B.ArmR, new Vector3(-62f, 0f, 12f)); Pose(driver, PersonKit.B.ForeR, new Vector3(-28f, 0f, 0f));
            return root;
        }

        static PersonKit.Person Seat(Transform car, PersonKit.Look look, float x)
        {
            var p = PersonKit.Build(look, null, Vector3.zero, 0f, 1.76f, true);
            p.go.transform.SetParent(car, false);
            p.go.transform.localPosition = new Vector3(x, 0f, SeatZ);
            p.go.transform.localRotation = Quaternion.identity;
            // sitting: thighs forward, shins down
            Pose(p, PersonKit.B.ThighL, new Vector3(-84f, 0f, 0f)); Pose(p, PersonKit.B.ShinL, new Vector3(84f, 0f, 0f));
            Pose(p, PersonKit.B.ThighR, new Vector3(-84f, 0f, 0f)); Pose(p, PersonKit.B.ShinR, new Vector3(84f, 0f, 0f));
            return p;
        }

        public static void Pose(PersonKit.Person p, PersonKit.B b, Vector3 euler)
        {
            if (p == null) return;
            var t = p.bones[(int)b];
            if (t != null) t.localRotation = p.rest[(int)b] * Quaternion.Euler(euler);
        }

        /// A square bar from a to b.
        public static void Strut(MeshKit k, Vector3 a, Vector3 b, float thick)
        {
            Vector3 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            k.Box((a + b) * 0.5f, new Vector3(thick, thick, d.magnitude + thick * 0.5f), Quaternion.LookRotation(d.normalized, Mathf.Abs(Vector3.Dot(d.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up));
        }
    }
}

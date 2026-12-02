using UnityEngine;

namespace DriftKuwait
{
    /// كراج بو نبيل: a real 1980s neighbourhood workshop on the block east of the dallah roundabout, facing the cross
    /// street. A concrete forecourt with a lowered kerb you drive up, two open bays under a hand-painted Arabic sign,
    /// a hydraulic lift in the service bay, tool cabinets, tyre stacks, a compressor, a workbench, oil stains, strip
    /// lights and faded posters, two mechanics in overalls. Drive slowly into the lift bay and the service starts
    /// (ServiceBay).
    public static partial class SalwaBlockBuilder
    {
        static bool workshopBuilt;
        public static Vector3 WorkshopLift { get; private set; }
        public static Vector3 WorkshopExit { get; private set; }

        static void Workshop(R slab, float h, Transform root)
        {
            var parent = new GameObject("Workshop_BuNabeel").transform;
            parent.SetParent(root, false);
            const float W = 22f, D = 16f, H = 6f, fore = 10f;
            float x0 = slab.x0 + 3f, z0 = slab.z0 + fore;          // building front-left corner; it faces -z (the street)
            float cx = x0 + W * 0.5f;
            var walls = new MeshKit(); var floor = new MeshKit(); var dark = new MeshKit(); var red = new MeshKit(); var steel = new MeshKit();
            var tyres = new MeshKit(); var lightsK = new MeshKit(); var yellow = new MeshKit();

            // forecourt concrete and the lowered kerb ramp from the road
            floor.Box(new Vector3(cx, h + 0.012f, slab.z0 + fore * 0.5f), new Vector3(W + 4f, 0.024f, fore), Quaternion.identity, true);
            floor.Box(new Vector3(cx, h + 0.012f, z0 + D * 0.5f), new Vector3(W - 0.4f, 0.024f, D - 0.4f), Quaternion.identity, true);
            var ramp = new GameObject("KerbRamp"); ramp.transform.SetParent(parent, false);
            ramp.transform.position = new Vector3(cx, h * 0.5f - 0.05f, slab.z0 - 0.3f);
            ramp.transform.rotation = Quaternion.Euler(-9f, 0f, 0f);
            ramp.AddComponent<BoxCollider>().size = new Vector3(W, 0.1f, 1.6f);

            // shell: back wall, side walls, front wall with two open bays, roof with a parapet
            walls.Box(new Vector3(cx, h + H * 0.5f, z0 + D - 0.15f), new Vector3(W, H, 0.3f));
            walls.Box(new Vector3(x0 + 0.15f, h + H * 0.5f, z0 + D * 0.5f), new Vector3(0.3f, H, D));
            walls.Box(new Vector3(x0 + W - 0.15f, h + H * 0.5f, z0 + D * 0.5f), new Vector3(0.3f, H, D));
            walls.Box(new Vector3(x0 + 1.25f, h + H * 0.5f, z0 + 0.15f), new Vector3(2.5f, H, 0.3f));            // left pier
            walls.Box(new Vector3(cx, h + H * 0.5f, z0 + 0.15f), new Vector3(2f, H, 0.3f));                      // middle pier
            walls.Box(new Vector3(x0 + W - 1.25f, h + H * 0.5f, z0 + 0.15f), new Vector3(2.5f, H, 0.3f));        // right pier
            walls.Box(new Vector3(cx, h + H - 0.6f, z0 + 0.15f), new Vector3(W, 1.2f, 0.3f));                    // lintel over the bays
            walls.Box(new Vector3(cx, h + H + 0.1f, z0 + D * 0.5f), new Vector3(W + 0.3f, 0.2f, D + 0.3f));      // roof
            walls.Box(new Vector3(cx, h + H + 0.6f, z0 + 0.1f), new Vector3(W + 0.3f, 0.8f, 0.2f));              // parapet
            foreach (var (c, s) in new[] { (new Vector3(cx, h + H * 0.5f, z0 + D - 0.15f), new Vector3(W, H, 0.3f)),
                                           (new Vector3(x0 + 0.15f, h + H * 0.5f, z0 + D * 0.5f), new Vector3(0.3f, H, D)),
                                           (new Vector3(x0 + W - 0.15f, h + H * 0.5f, z0 + D * 0.5f), new Vector3(0.3f, H, D)),
                                           (new Vector3(x0 + 1.25f, h + H * 0.5f, z0 + 0.15f), new Vector3(2.5f, H, 0.3f)),
                                           (new Vector3(cx, h + H * 0.5f, z0 + 0.15f), new Vector3(2f, H, 0.3f)),
                                           (new Vector3(x0 + W - 1.25f, h + H * 0.5f, z0 + 0.15f), new Vector3(2.5f, H, 0.3f)) })
                collKit.Box(c, s);
            // rolled-up shutters above each bay
            steel.Box(new Vector3(x0 + 5.75f, h + H - 1.35f, z0 + 0.45f), new Vector3(7.8f, 0.42f, 0.4f));
            steel.Box(new Vector3(x0 + W - 5.75f, h + H - 1.35f, z0 + 0.45f), new Vector3(7.8f, 0.42f, 0.4f));

            // the lift bay (left): two lift posts and arms, oil-stained floor; the right bay: a car under a cover
            float liftX = x0 + 5.75f, liftZ = z0 + D * 0.5f;
            WorkshopLift = new Vector3(liftX, h + 0.02f, liftZ);
            WorkshopExit = new Vector3(liftX, h + 0.02f, slab.z0 - 4f);
            foreach (int sd in new[] { -1, 1 })
            {
                yellow.Box(new Vector3(liftX + sd * 1.75f, h + 1.9f, liftZ), new Vector3(0.28f, 3.8f, 0.42f));
                yellow.Box(new Vector3(liftX + sd * 1.75f, h + 0.06f, liftZ), new Vector3(0.7f, 0.12f, 0.8f));
                steel.Box(new Vector3(liftX + sd * 1.1f, h + 0.12f, liftZ - 0.9f), new Vector3(1.2f, 0.08f, 0.14f));
                steel.Box(new Vector3(liftX + sd * 1.1f, h + 0.12f, liftZ + 0.9f), new Vector3(1.2f, 0.08f, 0.14f));
                collKit.Box(new Vector3(liftX + sd * 1.75f, h + 1.9f, liftZ), new Vector3(0.28f, 3.8f, 0.42f));
            }
            // back wall: red tool cabinets, a workbench, tyre stacks, a compressor, shelves of parts
            for (int i = 0; i < 3; i++) red.Box(new Vector3(x0 + 1.4f + i * 0.85f, h + 0.65f, z0 + D - 0.65f), new Vector3(0.8f, 1.3f, 0.6f));
            steel.Box(new Vector3(x0 + 9.5f, h + 0.9f, z0 + D - 0.7f), new Vector3(3.2f, 0.08f, 0.9f));
            for (int i = 0; i < 4; i++) dark.Box(new Vector3(x0 + 8.2f + i * 0.9f, h + 0.45f, z0 + D - 0.7f), new Vector3(0.06f, 0.9f, 0.06f));
            for (int i = 0; i < 3; i++) steel.Box(new Vector3(x0 + W - 4f, h + 1f + i * 0.9f, z0 + D - 0.45f), new Vector3(3.4f, 0.05f, 0.6f));
            dark.Lathe(new Vector3(x0 + W - 1.2f, h, z0 + D - 1f), new[] { new Vector2(0, 0.1f), new Vector2(0.32f, 0.1f), new Vector2(0.32f, 1.1f), new Vector2(0, 1.1f) }, 12);   // compressor tank
            for (int stack = 0; stack < 4; stack++)
                for (int k = 0; k < 4 + stack % 2; k++)
                    tyres.Lathe(new Vector3(x0 + 0.9f, h + 0.01f + k * 0.21f, z0 + 2.5f + stack * 1.1f),
                        new[] { new Vector2(0.17f, 0f), new Vector2(0.29f, 0f), new Vector2(0.32f, 0.1f), new Vector2(0.29f, 0.2f), new Vector2(0.17f, 0.2f) }, 14);
            // workshop strip lights under the roof
            for (int i = 0; i < 4; i++) lightsK.Box(new Vector3(x0 + 3f + i * 5.3f, h + H - 0.25f, z0 + D * 0.5f), new Vector3(1.4f, 0.06f, 0.18f));
            // oil stains on the bay floors
            var oil = new MeshKit();
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = new Vector3(x0 + Random.Range(2f, W - 2f), h + 0.026f, z0 + Random.Range(1f, D - 1.5f));
                oil.Ring(p, 0.02f, Random.Range(0.3f, 1.1f), 10);
            }

            var plaster = Mat.Textured("M_WorkshopWall", TextureKit.Plaster, new Color(0.84f, 0.80f, 0.70f), 0.08f, new Vector2(0.3f, 0.3f));
            walls.ToObject("Shell", parent, plaster);
            floor.ToObject("Concrete", parent, Mat.Textured("M_WorkshopFloor", TextureKit.Plaster, new Color(0.56f, 0.55f, 0.52f), 0.2f, new Vector2(0.5f, 0.5f)));
            dark.ToObject("Dark", parent, Mat.Paint("M_WorkshopDark", new Color(0.12f, 0.12f, 0.12f), 0.35f, 0.4f));
            red.ToObject("Cabinets", parent, Mat.Paint("M_ToolRed", new Color(0.62f, 0.10f, 0.08f), 0.45f, 0.3f));
            steel.ToObject("Steel", parent, Mat.Paint("M_WorkshopSteel", new Color(0.52f, 0.53f, 0.52f), 0.45f, 0.7f));
            yellow.ToObject("LiftPosts", parent, Mat.Paint("M_LiftYellow", new Color(0.86f, 0.66f, 0.10f), 0.4f, 0.2f));
            tyres.ToObject("TyreStacks", parent, Mat.Paint("M_TyreStack", new Color(0.07f, 0.07f, 0.07f), 0.25f));
            var lit = lightsK.ToObject("StripLights", parent, Mat.Paint("M_StripLight", new Color(1f, 1f, 0.95f), 0.5f));
            var lm = lit.GetComponent<MeshRenderer>().sharedMaterial; lm.EnableKeyword("_EMISSION"); lm.SetColor("_EmissionColor", new Color(2.2f, 2.2f, 2f));
            var om = oil.ToObject("Oil", parent, TyreFX.ParticleMaterial("M_WorkshopOil", Texture2D.whiteTexture, new Color(0.03f, 0.03f, 0.03f, 0.45f)));
            om.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // warm interior light so the bays read as open and lived in
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject("BayLight" + i); lg.transform.SetParent(parent, false);
                lg.transform.position = new Vector3(x0 + 5.75f + i * (W - 11.5f), h + H - 0.6f, z0 + D * 0.5f);
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.range = 11f; l.intensity = 2.2f; l.color = new Color(1f, 0.92f, 0.78f); l.shadows = LightShadows.None;
            }

            // the hand-painted sign over the bays and a smaller one with the services
            var board = new MeshKit();
            board.Box(new Vector3(cx, h + H + 0.6f, z0 - 0.02f), new Vector3(W - 2f, 0.9f, 0.08f));
            board.ToObject("SignBoard", parent, Mat.Paint("M_WorkshopSign", new Color(0.72f, 0.12f, 0.09f), 0.3f));
            Sign(parent, "كراج بو نبيل", new Vector3(cx, h + H + 0.62f, z0 - 0.07f), 0.07f, new Color(0.98f, 0.93f, 0.78f));
            Sign(parent, "ميكانيك  •  كفرات  •  صبغ  •  سمكرة", new Vector3(cx, h + H - 0.6f, z0 - 0.02f), 0.032f, new Color(0.96f, 0.92f, 0.80f));

            // customers' cars waiting in the forecourt
            parkSpots.Add((new Vector3(x0 + W - 3f, h, slab.z0 + 4f), Quaternion.LookRotation(Vector3.forward)));
            parkSpots.Add((new Vector3(x0 + W + 1.2f, h, slab.z0 + 8f), Quaternion.LookRotation(Vector3.left)));

            // the service trigger in the lift bay
            var bay = new GameObject("ServiceBay"); bay.transform.SetParent(parent, false);
            bay.transform.position = WorkshopLift + Vector3.up * 1f;
            var bc = bay.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(3.4f, 2f, 6.5f);
            var sb = bay.AddComponent<ServiceBay>();
            sb.lift = WorkshopLift; sb.exit = WorkshopExit;
            sb.mechanicSpots = new[] { new Vector3(liftX - 2.6f, h, liftZ + 1.6f), new Vector3(liftX + 2.6f, h, liftZ - 1.2f) };
        }

        static void Sign(Transform parent, string ar, Vector3 at, float size, Color col)
        {
            var go = new GameObject("Sign"); go.transform.SetParent(parent, false);
            go.transform.position = at; go.transform.rotation = Quaternion.identity;   // text faces -z, toward the street
            var tm = go.AddComponent<TextMesh>();
            tm.font = UIKit.Black; tm.text = UIKit.Ar(ar); tm.fontSize = 96; tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = col;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = tm.font.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;

namespace DriftKuwait
{
    /// Tyre smoke (white on asphalt, tan dust on sand) and persistent skid marks.
    [RequireComponent(typeof(DriftCarController))]
    public class TyreFX : MonoBehaviour
    {
        /// SARAB worlds: smoke in dream colours (a random mix of rose, lilac and sky blue per puff)
        public static bool Dream;
        public static Color DreamA = new Color(1f, 0.62f, 0.86f, 0.9f), DreamB = new Color(0.55f, 0.82f, 1f, 0.9f);   // (the Glass Sea: white and aqua spray)

        DriftCarController car;
        ParticleSystem[] smoke;
        ParticleSystem bank;      // the slow lingering cloud a long slide leaves hanging over the road
        float bankFeed;
        TyreWear wear;
        CarCustoms customs; bool customsChecked;
        ParticleSystem.MinMaxGradient customSmoke;

        /// The shop's coloured smoke: one colour, or the Kuwait flag (green, white, red puffs mixed in the cloud).
        static ParticleSystem.MinMaxGradient SmokeOf(Customs.Item it)
        {
            if (it.style == 1)
            {
                var g = new Gradient { mode = GradientMode.Fixed };
                g.SetKeys(new[] { new GradientColorKey(it.color, 0.34f), new GradientColorKey(it.color2, 0.67f), new GradientColorKey(it.color3, 1f) },
                          new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.85f, 1f) });
                return new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            }
            var c = it.color; c.a = 0.85f;
            return new ParticleSystem.MinMaxGradient(c);
        }
        static readonly Color HotSmoke = new Color(0.62f, 0.61f, 0.6f, 0.92f);   // cooked rubber: thick grey
        int[] lastSkid;
        Vector3[] lastSkidPos;

        static readonly Color AsphaltSmoke = new Color(0.96f, 0.95f, 0.93f, 0.8f);   // dense white tyre smoke that reads in bright daylight
        static readonly Color SandDust = new Color(0.80f, 0.68f, 0.50f, 0.28f);

        void Start()
        {
            car = GetComponent<DriftCarController>();
            int n = car.wheels.Length;
            smoke = new ParticleSystem[n];
            lastSkid = new int[n];
            lastSkidPos = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                lastSkid[i] = -1;
                smoke[i] = MakeSmoke(car.wheels[i].front ? 0.35f : 1f);
            }
            if (GfxTier.Current != GfxTier.Level.Low) bank = MakeBank(GfxTier.Current == GfxTier.Level.High ? 160 : 80);
            SkidMarks.Ensure();
        }

        public static Material ParticleMaterial(string key, Texture tex, Color tint)
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = key };
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        /// Lit, soft smoke: street lamps and the sun light it (blueprint: "lit by streetlights"), and it fades into the road.
        public static Material SmokeMaterial()
        {
            var tex = Resources.Load<Texture2D>("DriftKuwait/FX/smoke_puff");
            // Unlit, tinted by time of day (see LateUpdate): lit particles read as dark soot at night on phones.
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null || tex == null) return ParticleMaterial("M_Smoke", TextureKit.Smoke, Color.white);
            var m = new Material(sh) { name = "M_Smoke" };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.93f, 0.92f, 0.90f, 1f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // No soft particles / camera fade: both depend on depth data that some devices and capture paths do not
            // provide, and with it missing the smoke renders fully transparent. Puffs spawn above the road instead.
            m.SetFloat("_SoftParticlesEnabled", 0f);
            m.SetFloat("_CameraFadingEnabled", 0f);
            m.DisableKeyword("_SOFTPARTICLES_ON");
            m.DisableKeyword("_FADING_ON");
            m.SetFloat("_Smoothness", 0f);
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        static Material smokeMat;

        ParticleSystem MakeSmoke(float scale)
        {
            var go = new GameObject("TyreSmoke");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.0f);     // a thick billowing cloud that hangs behind the car (the camera stays clear: see maxParticleSize)
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.0f * scale, 1.8f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = AsphaltSmoke;
            main.gravityModifier = -0.012f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            main.playOnAwake = true;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.25f;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1.6f), new Keyframe(1f, 2.8f)));

            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.5f);   // the cloud billows along with the sliding car (in front of the chase camera), then hangs
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.035f;
            limit.limit = new ParticleSystem.MinMaxCurve(1.2f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.06f), new GradientAlphaKey(0.22f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.15f;

            var r = go.GetComponent<ParticleSystemRenderer>();
            if (smokeMat == null) smokeMat = SmokeMaterial();
            r.sharedMaterial = smokeMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.minParticleSize = 0f;
            r.maxParticleSize = 0.16f;   // fraction of the screen: a puff next to the camera can never blind the player

            ps.Play();
            return ps;
        }

        /// A second, slower layer: big soft puffs that live 5-8 s, swell to 8-10 m and drift on the breeze, so a session
        /// of slides leaves the roundabout hazy with smoke the way it does at a real meet.
        ParticleSystem MakeBank(int max)
        {
            var go = new GameObject("SmokeBank");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 3.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = AsphaltSmoke;
            main.gravityModifier = -0.006f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.8f;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.4f, 1.8f), new Keyframe(1f, 3f)));
            var inherit = ps.inheritVelocity; inherit.enabled = true; inherit.mode = ParticleSystemInheritVelocityMode.Initial; inherit.curve = new ParticleSystem.MinMaxCurve(0.15f);
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.05f; limit.limit = new ParticleSystem.MinMaxCurve(0.6f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f); vel.y = new ParticleSystem.MinMaxCurve(0.05f); vel.z = new ParticleSystem.MinMaxCurve(0.2f);   // the evening breeze off the Gulf
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.2f, 0.15f), new GradientAlphaKey(0.13f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.12f; noise.scrollSpeed = 0.05f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (smokeMat == null) smokeMat = SmokeMaterial();
            r.sharedMaterial = smokeMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 0.5f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static bool smokeNight;
        static bool smokeTinted;

        void LateUpdate()
        {
            if (smokeMat != null && (!smokeTinted || smokeNight != Atmosphere.IsNight))
            {
                smokeTinted = true;
                smokeNight = Atmosphere.IsNight;
                // Day: warm sunlit white. Night: sodium-washed grey, like smoke under the street lamps.
                smokeMat.SetColor("_BaseColor", smokeNight ? new Color(0.62f, 0.52f, 0.42f, 0.9f) : new Color(0.95f, 0.91f, 0.85f, 1f));
            }
            // Keep the view clear: when the camera is close to the car (stopped burnouts, slow donuts) the smoke
            // thins out so you can always see the car and the road ahead.
            float camK = 1f;
            var cam = Camera.main;
            if (cam != null)
            {
                float d = Vector3.Distance(cam.transform.position, transform.position);
                camK = Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(5f, 11f, d)) * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(10f, 40f, car.SpeedKmh));
            }
            for (int i = 0; i < car.wheels.Length; i++)
            {
                var w = car.wheels[i];
                var ps = smoke[i];
                ps.transform.position = w.grounded ? w.contactPoint + Vector3.up * 0.45f : transform.position;

                bool sandy = w.surface != null && w.surface.GetComponent<SurfaceType>() is SurfaceType st && st.grip < 0.8f;
                var main = ps.main;
                if (wear == null) wear = GetComponent<TyreWear>();
                float hot = wear != null && i < 4 ? Mathf.Clamp01((wear.Heat(i) - 0.4f) / 0.5f) : 0f;
                if (!customsChecked) { customsChecked = true; customs = GetComponent<CarCustoms>(); if (customs != null && customs.smoke != null) customSmoke = SmokeOf(customs.smoke); }
                if (Dream && !sandy) main.startColor = new ParticleSystem.MinMaxGradient(DreamA, DreamB);
                else if (!sandy && customs != null && customs.smoke != null) main.startColor = customSmoke;
                else main.startColor = sandy ? SandDust : Color.Lerp(AsphaltSmoke, HotSmoke, hot);

                var em = ps.emission;
                float k = w.grounded ? w.skid : 0f;
                float rate = k * k * (w.front ? 3f : 44f) + (w.front ? 0f : car.RearSpin * 2.4f * (w.grounded ? 1f : 0f));   // both rear tyres burn
                rate *= Mathf.Lerp(0.22f, 1f, Mathf.InverseLerp(5f, 45f, car.SpeedKmh));   // standing burnouts stay modest
                if (sandy) rate *= 0.5f;
                rate *= 1f + hot * 0.5f;   // hot tyres pour out smoke
                em.rateOverTime = rate * camK * Mathf.Lerp(0.25f, 1.4f, GameSettings.Smoke);

                if (bank != null && !w.front && w.grounded && !sandy)
                    bankFeed = Mathf.Max(bankFeed, rate);
                // Skid marks only on hard surfaces (sand gets tracks later)
                if (w.grounded && w.skid > 0.3f && !sandy)
                {
                    if (lastSkid[i] < 0 || (w.contactPoint - lastSkidPos[i]).sqrMagnitude > 0.09f)
                    {
                        lastSkid[i] = SkidMarks.Instance.Add(w.contactPoint, w.contactNormal, Mathf.Clamp01(w.skid), lastSkid[i]);
                        lastSkidPos[i] = w.contactPoint;
                    }
                }
                else lastSkid[i] = -1;
            }
            if (bank != null)
            {
                // fed by a sustained slide (both rear tyres burning), sits behind the rear axle
                bank.transform.position = transform.position - transform.forward * 1.6f + Vector3.up * 0.9f;
                var bem = bank.emission;
                bem.rateOverTime = Mathf.Clamp(bankFeed * 0.16f, 0f, 9f) * Mathf.Lerp(0.3f, 1.3f, GameSettings.Smoke);
                var bm = bank.main;
                bm.startColor = customs != null && customs.smoke != null ? customSmoke : AsphaltSmoke;
                bankFeed = 0f;
            }
        }
    }

}

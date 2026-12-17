using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Weather on top of the time of day: clear, cloudy, rain, a thunderstorm, a dust storm (غبار), and snow for the
    /// mountain regions. It changes while you drive (free roam) or is set per round.
    ///  - Rain: streaks round the camera, splashes on the road, roads going dark and shiny, puddles, the player's car
    ///    really slipping (wet asphalt about 60% grip, a puddle less), spray off the tyres in a slide, drops on the lens,
    ///    a big splash through a puddle in slow motion at the wheel.
    ///  - Storm: heavier rain, wind, lightning bolts on the horizon with thunder a moment later, the crowd roaring.
    ///  - Dust: the light turns orange-brown, the distance disappears, sand blows sideways and peppers the lens.
    ///  - Snow: flakes drifting, white roads, low grip (only where it snows: not Kuwait).
    /// Every sound is synthesised (tools/audio/synth_weather.py); all the visuals are built here.
    public class WeatherSystem : MonoBehaviour
    {
        public enum State { Clear, Cloudy, Rain, Storm, Dust, Snow }

        public static WeatherSystem I { get; private set; }
        public static State Now => I != null ? I.state : State.Clear;
        /// 0 dry .. 1 soaked (roads, grip, spray). Lags the rain: roads take a while to get wet and to dry.
        public static float Wetness => I != null ? I.wet : 0f;
        public static float Rain => I != null ? I.rain : 0f;
        public static float Dust => I != null ? I.dust : 0f;
        public static float Snow => I != null ? I.snow : 0f;
        public static bool AllowSnow;   // mountain regions only
        /// Where puddles may form (a stage's road); null: the Salwa streets.
        public static List<Vector3> PuddleSpots;

        /// Grip on a road surface for the player's car now: wet asphalt ~0.6, in a puddle ~0.45, snow ~0.5.
        public static float GripFor(DriftCarController car, Collider surface)
        {
            if (I == null || car != I.car) return 1f;
            var st = surface != null ? surface.GetComponent<SurfaceType>() : null;
            bool paved = st == null || st.id == "asphalt" || st.id == "paving" || st.grip >= 0.9f;
            float g = 1f;
            if (paved) g *= Mathf.Lerp(1f, 0.6f, I.wet);
            g *= Mathf.Lerp(1f, 0.5f, I.snowCover);
            if (I.puddleT > 0f) g *= 0.75f;
            return g;
        }

        public DriftCarController car;
        public Camera cam;
        public bool autoChange = true;     // free roam: the weather moves on by itself
        public bool allowLightning = true;

        State state = State.Clear, target = State.Clear;
        float rain, dust, snow, cloud, wet, snowCover, storm;
        float holdT;
        ParticleSystem rainPs, splashPs, snowPs, dustPs, dustSheets;
        ParticleSystem[] spray;
        AudioSource rainSrc, windSrc, hissSrc, oneShot;
        AudioClip clipRain, clipStorm, clipSand, clipHiss, clipThunderA, clipThunderB, clipSplashA, clipSplashB;
        readonly List<(Material m, float smooth, Color col)> wetMats = new List<(Material, float, Color)>();
        readonly List<Transform> puddles = new List<Transform>();
        Material puddleMat;
        float puddleT, splashCd, thunderT, flashT;
        int atmoVersion = -1;
        float baseSun, baseFog, baseExposure, baseSat; Color baseFogCol, baseSky, baseEq, baseGround;
        ColorAdjustments ca;
        Material overcastSky; Material baseSkybox;
        Lens lens;
        LineRenderer bolt;

        void Awake() { I = this; }
        void OnDestroy()
        {
            if (I == this) I = null;
            foreach (var w in wetMats) if (w.m != null) { w.m.SetFloat("_Smoothness", w.smooth); w.m.SetColor("_BaseColor", w.col); }
            if (lens != null) Destroy(lens.gameObject);
            if (atmoVersion == Atmosphere.Version && RenderSettings.sun != null)
            {
                if (baseSkybox != null) RenderSettings.skybox = baseSkybox;
                RenderSettings.sun.intensity = baseSun; RenderSettings.fogDensity = baseFog; RenderSettings.fogColor = baseFogCol;
                RenderSettings.ambientSkyColor = baseSky; RenderSettings.ambientEquatorColor = baseEq; RenderSettings.ambientGroundColor = baseGround;
                if (ca != null) { ca.postExposure.Override(baseExposure); ca.saturation.Override(baseSat); }
            }
        }

        /// Set the weather now (a round's weather), or let it drift (free roam). instant: no fade in.
        public void Set(State s, bool instant = false)
        {
            if (s == State.Snow && !AllowSnow) s = State.Cloudy;
            if (!instant && s != target && GameFlow.I != null)
            {
                string say = s == State.Rain ? "بدا المطر .. الشارع يزلّق، خفّف بالمنعطفات" : s == State.Storm ? "عاصفة! رعد ومطر .. الشارع مثل الصابون"
                    : s == State.Dust ? "غبار! ما تشوف قدّامك .. انتبه" : s == State.Snow ? "ثلج .. الطريق أبيض ويزلّق" : s == State.Clear && target != State.Cloudy ? "صحت الدنيا" : null;
                if (say != null) GameFlow.I.Toast(say);
            }
            target = s; holdT = Random.Range(120f, 240f);
            if (instant)
            {
                state = target;
                rain = Want(target, 0); dust = Want(target, 1); snow = Want(target, 2); cloud = Want(target, 3);
                wet = rain > 0.1f ? 0.9f : 0f; storm = target == State.Storm ? 1f : 0f;
            }
        }

        static float Want(State s, int k)
        {
            switch (k)
            {
                case 0: return s == State.Rain ? 0.65f : s == State.Storm ? 1f : 0f;
                case 1: return s == State.Dust ? 1f : 0f;
                case 2: return s == State.Snow ? 1f : 0f;
                default: return s == State.Cloudy ? 0.6f : s == State.Rain ? 0.85f : s == State.Storm ? 1f : s == State.Snow ? 0.8f : s == State.Dust ? 0.3f : 0f;
            }
        }

        void Start()
        {
            if (cam == null) cam = Camera.main;
            string A = "DriftKuwait/Audio/";
            clipRain = Sfx.Clip("wx_rain"); clipStorm = Sfx.Clip("wx_storm");
            clipSand = Sfx.Clip("wx_sandstorm"); clipHiss = Sfx.Clip("wx_tyre_water");
            clipThunderA = Sfx.Clip("wx_thunder_a"); clipThunderB = Sfx.Clip("wx_thunder_b");
            clipSplashA = Sfx.Clip("wx_splash_a"); clipSplashB = Sfx.Clip("wx_splash_b");
            rainSrc = Loop(clipRain); windSrc = Loop(clipSand); hissSrc = Loop(clipHiss);
            oneShot = gameObject.AddComponent<AudioSource>(); oneShot.spatialBlend = 0f;

            var streak = Streak();
            rainPs = MakeRain(streak);
            splashPs = MakeSplashes();
            snowPs = MakeSnow();
            dustPs = MakeDust(false); dustSheets = MakeDust(true);
            if (car != null)
            {
                spray = new ParticleSystem[car.wheels.Length];
                for (int i = 0; i < spray.Length; i++) spray[i] = MakeSpray(car.wheels[i].front ? 0.5f : 1f);
            }
            foreach (var key in new[] { "M_Asphalt", "M_DesertAsphalt", "M_Paving" })
            {
                var m = Mat.Get(key);
                if (m != null) wetMats.Add((m, m.GetFloat("_Smoothness"), m.GetColor("_BaseColor")));
            }
            MakePuddles();
            var vol = Object.FindAnyObjectByType<Volume>();
            if (vol != null && vol.sharedProfile != null) vol.sharedProfile.TryGet(out ca);
            var oc = Resources.Load<Texture2D>("DriftKuwait/Tex/sky_overcast");
            var pano = Shader.Find("Skybox/Panoramic");
            if (oc != null && pano != null)
            {
                overcastSky = new Material(pano) { name = "DK_OvercastSky" };
                overcastSky.SetTexture("_MainTex", oc); overcastSky.SetFloat("_Mapping", 1f); overcastSky.SetFloat("_ImageType", 0f);
                overcastSky.SetFloat("_Exposure", 0.9f);
            }
            lens = new GameObject("DK_Lens").AddComponent<Lens>();
            bolt = MakeBolt();
            if (holdT <= 0f) holdT = Random.Range(90f, 200f);
        }

        AudioSource Loop(AudioClip c)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = c; s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.playOnAwake = false;
            if (c != null) s.Play();
            return s;
        }

        // ------------------------------------------------------------------ the frame
        void Update()
        {
            float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            // free roam: the weather moves on
            if (autoChange && !PreviewHooks.Active)
            {
                holdT -= udt;
                if (holdT <= 0f) Set(Pick());
            }
            // blend toward the target over ~20 s (storms build faster)
            float k = 1f - Mathf.Exp(-udt / (target == State.Storm ? 8f : 18f));
            rain = Mathf.Lerp(rain, Want(target, 0), k); dust = Mathf.Lerp(dust, Want(target, 1), k);
            snow = Mathf.Lerp(snow, Want(target, 2), k); cloud = Mathf.Lerp(cloud, Want(target, 3), k);
            storm = Mathf.Lerp(storm, target == State.Storm ? 1f : 0f, k);
            state = target;
            // roads soak in ~25 s of rain and dry over ~2 minutes
            wet = rain > 0.05f ? Mathf.MoveTowards(wet, Mathf.Min(1f, 0.4f + rain), udt / 25f) : Mathf.MoveTowards(wet, 0f, udt / 120f);
            snowCover = snow > 0.1f ? Mathf.MoveTowards(snowCover, 1f, udt / 40f) : Mathf.MoveTowards(snowCover, 0f, udt / 90f);

            Vector3 cp = cam.transform.position;
            Vector3 carV = car != null && car.Body != null ? car.Body.linearVelocity : Vector3.zero;
            float kmh = carV.magnitude * 3.6f;

            Emit(rainPs, rain * 5200f, cp + Vector3.up * 14f + carV * 0.35f);
            Emit(splashPs, rain * 900f, new Vector3(cp.x, GroundY(cp), cp.z) + carV * 0.4f);
            Emit(snowPs, snow * 900f, cp + Vector3.up * 10f + carV * 0.6f);
            Emit(dustPs, dust * 1600f, cp + cam.transform.forward * 8f);
            Emit(dustSheets, dust * 18f, cp + cam.transform.forward * 20f);

            // sound
            float sfx = Sfx.SfxVolume * GameSettings.Effects;
            rainSrc.volume = Mathf.Max(rain * 0.55f, 0f) * sfx * (1f - storm * 0.4f);
            if (clipStorm != null && storm > 0.5f && rainSrc.clip != clipStorm) { rainSrc.clip = clipStorm; rainSrc.Play(); }
            else if (clipRain != null && storm < 0.3f && rainSrc.clip != clipRain) { rainSrc.clip = clipRain; rainSrc.Play(); }
            if (storm > 0.5f) rainSrc.volume = rain * 0.75f * sfx;
            windSrc.volume = (dust * 0.7f + storm * 0.15f) * sfx;
            hissSrc.volume = car != null ? wet * Mathf.Clamp01(kmh / 70f) * 0.55f * sfx : 0f;
            rainSrc.pitch = windSrc.pitch = hissSrc.pitch = Mathf.Lerp(0.75f, 1f, Time.timeScale);   // slow motion drags the world's sound down

            Wheels(kmh, dt);
            Puddles(kmh, udt);
            Light(udt);
            Lightning(udt);
            lens.Drive(rain, dust, snow, Mathf.Clamp01(kmh / 120f), udt);

            foreach (var w in wetMats)
            {
                if (w.m == null) continue;
                w.m.SetFloat("_Smoothness", Mathf.Lerp(w.smooth, 0.86f, wet) * (1f - snowCover * 0.6f));
                Color dark = w.col * Mathf.Lerp(1f, 0.5f, wet);
                w.m.SetColor("_BaseColor", Color.Lerp(dark, new Color(0.92f, 0.93f, 0.96f), snowCover * 0.85f));
            }
            if (puddleMat != null)
            {
                var c = puddleMat.GetColor("_BaseColor"); c.a = Mathf.Clamp01(wet * 1.4f - 0.3f) * 0.85f;
                puddleMat.SetColor("_BaseColor", c);
            }
        }

        State Pick()
        {
            float r = Random.value;
            if (AllowSnow && r < 0.25f) return State.Snow;
            return r < 0.45f ? State.Clear : r < 0.62f ? State.Cloudy : r < 0.80f ? State.Rain : r < 0.88f ? State.Storm : State.Dust;
        }

        static void Emit(ParticleSystem ps, float rate, Vector3 at)
        {
            if (ps == null) return;
            ps.transform.position = at;
            var e = ps.emission; e.rateOverTime = rate;
            if (rate > 0.5f && !ps.isPlaying) ps.Play();
        }

        static float GroundY(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 60f, 1, QueryTriggerInteraction.Ignore) ? h.point.y + 0.05f : p.y - 1.5f;

        // ------------------------------------------------------------------ tyres: spray and the sound of water
        void Wheels(float kmh, float dt)
        {
            if (car == null || spray == null) return;
            float slip = Mathf.Abs(car.DriftAngle);
            for (int i = 0; i < spray.Length; i++)
            {
                var w = car.wheels[i];
                var ps = spray[i];
                bool on = w.grounded && wet > 0.25f && kmh > 12f && GripFor(car, w.surface) < 0.98f;
                float rate = on ? wet * (kmh * 3f + slip * 9f) * (w.front ? 0.4f : 1f) : 0f;
                ps.transform.position = w.contactPoint + Vector3.up * 0.15f;
                ps.transform.rotation = Quaternion.LookRotation(-car.Body.linearVelocity.normalized + Vector3.up * 0.35f);
                var e = ps.emission; e.rateOverTime = rate;
                if (rate > 1f && !ps.isPlaying) ps.Play();
            }
        }

        // ------------------------------------------------------------------ puddles: a big splash, slow motion at the wheel
        void MakePuddles()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            puddleMat = new Material(shader) { name = "DK_Puddle" };
            puddleMat.SetTexture("_BaseMap", PuddleMask());
            puddleMat.SetColor("_BaseColor", new Color(0.05f, 0.055f, 0.06f, 0f));
            puddleMat.SetFloat("_Smoothness", 0.97f);
            puddleMat.SetFloat("_Metallic", 0.1f);
            puddleMat.SetFloat("_Surface", 1f); puddleMat.SetFloat("_Blend", 0f);
            puddleMat.SetOverrideTag("RenderType", "Transparent");
            puddleMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); puddleMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            puddleMat.SetInt("_ZWrite", 0);
            puddleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            puddleMat.renderQueue = (int)RenderQueue.Transparent - 10;
            var root = new GameObject("DK_Puddles").transform; root.SetParent(transform, false);
            var rects = new List<Vector4>(SalwaBlockBuilder.RoadRects);
            rects.AddRange(SuburbBuilder.Roads);
            var rs = Random.state; Random.InitState(4242);
            for (int i = 0; i < 90 && (rects.Count > 0 || PuddleSpots != null); i++)
            {
                Vector3 p;
                if (PuddleSpots != null && PuddleSpots.Count > 0) p = PuddleSpots[Random.Range(0, PuddleSpots.Count)] + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
                else { var r = rects[Random.Range(0, rects.Count)]; p = new Vector3(Random.Range(r.x, r.y), 0f, Random.Range(r.z, r.w)); }
                p.y = GroundY(p + Vector3.up * 3f) - 0.03f;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.name = "Puddle"; q.transform.SetParent(root, false);
                q.transform.SetPositionAndRotation(p, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
                q.transform.localScale = new Vector3(Random.Range(2.5f, 6f), Random.Range(1.5f, 3.5f), 1f);
                var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = puddleMat; mr.shadowCastingMode = ShadowCastingMode.Off;
                puddles.Add(q.transform);
            }
            Random.state = rs;
        }

        void Puddles(float kmh, float udt)
        {
            puddleT -= Time.deltaTime; splashCd -= udt;
            if (car == null || wet < 0.5f) return;
            Vector3 c = car.transform.position;
            foreach (var p in puddles)
            {
                Vector3 d = c - p.position; d.y = 0f;
                float r = Mathf.Max(p.localScale.x, p.localScale.y) * 0.5f + 1f;
                if (d.sqrMagnitude > r * r) continue;
                puddleT = 0.35f;
                if (kmh > 35f && splashCd <= 0f) BigSplash(kmh);
                break;
            }
        }

        /// Through a puddle at speed: a sheet of water off the tyres, water across the lens, and (fast and sideways)
        /// the director cuts to the wheel in slow motion.
        public void BigSplash(float kmh)
        {
            splashCd = 2.5f;
            if (car == null) return;
            foreach (var ps in spray) if (ps != null) ps.Emit(60);
            if (splashPs != null) { splashPs.transform.position = car.transform.position; splashPs.Emit(120); }
            oneShot.PlayOneShot(Random.value < 0.5f ? clipSplashA : clipSplashB, 0.9f * Sfx.SfxVolume);
            lens.Splash(Mathf.Clamp01(kmh / 90f));
            var dc = cam != null ? cam.GetComponent<DriftCamera>() : null;
            if (dc != null && kmh > 60f && Mathf.Abs(car.DriftAngle) > 18f) dc.Laqta((int)DriftCamera.Shot.Wheel);
        }

        // ------------------------------------------------------------------ light, sky, grade
        void Light(float udt)
        {
            var sun = RenderSettings.sun;
            if (sun == null) return;
            if (atmoVersion != Atmosphere.Version)
            {
                atmoVersion = Atmosphere.Version;
                baseSun = sun.intensity; baseFog = RenderSettings.fogDensity; baseFogCol = RenderSettings.fogColor;
                baseSky = RenderSettings.ambientSkyColor; baseEq = RenderSettings.ambientEquatorColor; baseGround = RenderSettings.ambientGroundColor;
                baseSkybox = RenderSettings.skybox;
                if (ca != null) { baseExposure = ca.postExposure.value; baseSat = ca.saturation.value; }
            }
            bool night = Atmosphere.IsNight;
            float dim = 1f - cloud * 0.72f - dust * 0.35f;
            sun.intensity = baseSun * dim * (1f + flashT * 6f);
            Color grey = night ? new Color(0.14f, 0.13f, 0.13f) : new Color(0.56f, 0.58f, 0.61f);
            Color sand = night ? new Color(0.2f, 0.14f, 0.08f) : new Color(0.80f, 0.60f, 0.38f);
            Color snowFog = night ? new Color(0.18f, 0.2f, 0.25f) : new Color(0.86f, 0.88f, 0.92f);
            Color fc = Color.Lerp(baseFogCol, grey, cloud * 0.85f);
            fc = Color.Lerp(fc, sand, dust); fc = Color.Lerp(fc, snowFog, snow * 0.8f);
            RenderSettings.fogColor = fc;
            // at night the street lamps carry the scene: clouds take little away and the rain haze stays light
            RenderSettings.fogDensity = baseFog + cloud * (night ? 0.0008f : 0.0035f) + rain * (night ? 0.0012f : 0.004f) + dust * 0.018f + snow * 0.008f;
            float amb = 1f - cloud * (night ? 0.06f : 0.3f);
            Color flash = new Color(0.7f, 0.75f, 0.9f) * flashT * 2.5f;
            RenderSettings.ambientSkyColor = Color.Lerp(baseSky * amb, sand * 0.9f, dust * 0.5f) + flash;
            RenderSettings.ambientEquatorColor = Color.Lerp(baseEq * amb, sand * 0.8f, dust * 0.5f) + flash;
            RenderSettings.ambientGroundColor = baseGround * amb;
            if (ca != null)
            {
                ca.saturation.Override(baseSat - cloud * 18f - dust * 10f);
                ca.postExposure.Override(baseExposure + flashT * 1.5f + (night ? wet * 0.3f : 0f));   // a wet night glistens
            }
            if (!night && overcastSky != null)
                RenderSettings.skybox = cloud > 0.5f ? overcastSky : baseSkybox;
        }

        /// A lightning strike now (tests; the storm makes its own).
        public void Strike() { thunderT = 0f; storm = 1f; }
        public int LensDrops => lens != null ? lens.Live : 0;
        public int RainParticles => rainPs != null ? rainPs.particleCount : 0;
        public bool BoltShown => bolt != null && bolt.enabled;
        public int PuddleCount => puddles.Count;

        void Lightning(float udt)
        {
            flashT = Mathf.MoveTowards(flashT, 0f, Mathf.Min(udt, 0.05f) * 6f);   // a slow frame must not skip the flash
            if (bolt != null) bolt.enabled = flashT > 0.35f;
            if (!allowLightning || storm < 0.6f) { thunderT = Random.Range(6f, 14f); return; }
            thunderT -= udt;
            if (thunderT > 0f) return;
            thunderT = Random.Range(7f, 18f);
            flashT = 1f;
            // a jagged bolt from the clouds down to the horizon, somewhere in front of you
            Vector3 cp = cam.transform.position, f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 ground = cp + Quaternion.Euler(0f, Random.Range(-60f, 60f), 0f) * f * Random.Range(350f, 800f);
            int n = 14;
            bolt.positionCount = n;
            Vector3 top = ground + Vector3.up * 320f + Random.insideUnitSphere * 60f;
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f);
                Vector3 p = Vector3.Lerp(top, ground, u);
                if (i > 0 && i < n - 1) p += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 26f;
                bolt.SetPosition(i, p);
            }
            bolt.enabled = true;
            float dist = Vector3.Distance(cp, ground);
            StartCoroutine(Thunder(dist / 340f * 0.6f, dist < 550f ? clipThunderA : clipThunderB));
        }

        System.Collections.IEnumerator Thunder(float delay, AudioClip c)
        {
            yield return new WaitForSecondsRealtime(Mathf.Clamp(delay, 0.2f, 2.2f));
            if (c != null) oneShot.PlayOneShot(c, Sfx.SfxVolume);
            // the crowd at a meet roars with the sky
            if (Object.FindAnyObjectByType<CrowdSystem>() != null) Sfx.Play("crowd_cheer_big", 0.5f);
        }

        // ------------------------------------------------------------------ particle systems
        static Texture2D Streak()
        {
            var t = new Texture2D(8, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DK_RainStreak" };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 8; x++)
                {
                    float a = Mathf.Clamp01(1f - Mathf.Abs(x - 3.5f) / 3.5f) * Mathf.Sin(Mathf.PI * y / 63f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(); return t;
        }

        static Texture2D Soft(int size, float hard)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DK_Soft" };
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x - size / 2f + 0.5f, y - size / 2f + 0.5f).magnitude / (size / 2f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - d), hard)));
                }
            t.Apply(); return t;
        }

        static Texture2D PuddleMask()
        {
            const int N = 128;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DK_PuddleMask" };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    Vector2 p = new Vector2(x / (float)N - 0.5f, y / (float)N - 0.5f) * 2f;
                    float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.5f + Mathf.PerlinNoise(x * 0.17f + 9f, y * 0.17f) * 0.25f;
                    float a = Mathf.Clamp01((1f - p.magnitude) * 2.2f + n - 0.55f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(); return t;
        }

        ParticleSystem NewPs(string name, Material m, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.playOnAwake = false;
            var e = ps.emission; e.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        ParticleSystem MakeRain(Texture2D streak)
        {
            var ps = NewPs("DK_Rain", TyreFX.ParticleMaterial("DK_RainMat", streak, new Color(0.8f, 0.85f, 0.95f, 0.45f)), 6000);
            var main = ps.main; main.startLifetime = 0.9f; main.startSpeed = 0f; main.startSize = 0.035f;
            main.startColor = new Color(1f, 1f, 1f, 0.55f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(46f, 1f, 46f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f); vel.y = new ParticleSystem.MinMaxCurve(-24f, -20f); vel.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.045f; r.lengthScale = 1f;
            return ps;
        }

        ParticleSystem MakeSplashes()
        {
            var ps = NewPs("DK_RainSplash", TyreFX.ParticleMaterial("DK_SplashMat", Soft(32, 2f), new Color(0.85f, 0.9f, 1f, 0.5f)), 1500);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f); main.gravityModifier = 0.6f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(30f, 0.05f, 30f);
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 1.4f));
            return ps;
        }

        ParticleSystem MakeSnow()
        {
            var ps = NewPs("DK_Snow", TyreFX.ParticleMaterial("DK_SnowMat", Soft(32, 1.5f), Color.white), 4000);
            var main = ps.main; main.startLifetime = 6f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(50f, 1f, 50f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.9f); vel.y = new ParticleSystem.MinMaxCurve(-2.2f, -1.2f); vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            var no = ps.noise; no.enabled = true; no.strength = 0.6f; no.frequency = 0.4f;
            return ps;
        }

        ParticleSystem MakeDust(bool sheets)
        {
            var ps = NewPs(sheets ? "DK_DustSheets" : "DK_Sand",
                TyreFX.ParticleMaterial(sheets ? "DK_DustSheetMat" : "DK_SandMat", Soft(64, sheets ? 1f : 2.5f), sheets ? new Color(0.78f, 0.6f, 0.4f, 0.22f) : new Color(0.85f, 0.7f, 0.5f, 0.7f)), sheets ? 120 : 3000);
            var main = ps.main;
            main.startLifetime = sheets ? 6f : 1.2f; main.startSpeed = 0f;
            main.startSize = sheets ? new ParticleSystem.MinMaxCurve(14f, 30f) : new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = sheets ? new Vector3(60f, 8f, 60f) : new Vector3(30f, 6f, 30f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = sheets ? new ParticleSystem.MinMaxCurve(7f, 11f) : new ParticleSystem.MinMaxCurve(16f, 24f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.5f, 0.8f); vel.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            if (!sheets) { var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; }
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        ParticleSystem MakeSpray(float strength)
        {
            var ps = NewPs("DK_TyreSpray", TyreFX.ParticleMaterial("DK_SprayMat", Soft(64, 1.4f), new Color(0.88f, 0.9f, 0.94f, 0.5f)), 900);
            var main = ps.main; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * strength, 9f * strength);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.7f); main.gravityModifier = 0.35f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.12f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            return ps;
        }

        LineRenderer MakeBolt()
        {
            var go = new GameObject("DK_Lightning"); go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.widthMultiplier = 4.5f; lr.numCapVertices = 2;
            lr.sharedMaterial = TyreFX.ParticleMaterial("DK_BoltMat", Soft(16, 0.6f), new Color(0.9f, 0.93f, 1f, 1f));
            lr.shadowCastingMode = ShadowCastingMode.Off; lr.enabled = false;
            return lr;
        }

        // ------------------------------------------------------------------ the lens
        /// Drops on the lens in the rain (they bead, then run down), sand peppering it in a dust storm, flakes in snow,
        /// a sheet of water after a big splash. A screen overlay above the world, below the HUD.
        public class Lens : MonoBehaviour
        {
            class Drop { public RectTransform rt; public Image img; public float life, age, run; }
            readonly List<Drop> drops = new List<Drop>();
            public int Live { get { int n = 0; foreach (var d in drops) if (d.age < d.life) n++; return n; } }
            Sprite drop, speck;
            RectTransform root;
            float acc;

            void Awake()
            {
                var c = UIKit.MakeCanvas("DK_LensCanvas", 5);
                c.transform.SetParent(transform, false);
                root = (RectTransform)c.transform;
                drop = Sprite.Create(DropTex(), new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
                speck = Sprite.Create(Soft(16, 2f), new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f));
            }

            static Texture2D DropTex()
            {
                // a bead of water: clear middle, dark rim on the lower edge, a bright highlight top-left (it reads as a lens)
                const int N = 64;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DK_Drop" };
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        Vector2 p = new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f) * 2f;
                        float r = p.magnitude;
                        if (r > 1f) { t.SetPixel(x, y, Color.clear); continue; }
                        float rim = Mathf.SmoothStep(0.65f, 1f, r);
                        float low = Mathf.Clamp01(-p.y) * rim;
                        float hi = Mathf.Clamp01(1f - (p - new Vector2(-0.35f, 0.4f)).magnitude * 3.5f);
                        // mostly see-through: a faint body, a thin darker rim underneath, a small sharp highlight
                        float a = 0.035f + rim * 0.16f + hi * 0.45f;
                        Color c = Color.Lerp(new Color(0.62f, 0.68f, 0.74f), new Color(0.08f, 0.09f, 0.11f), low);
                        c = Color.Lerp(c, Color.white, hi);
                        c.a = a * Mathf.SmoothStep(1f, 0.92f, r);
                        t.SetPixel(x, y, c);
                    }
                t.Apply(); return t;
            }

            Drop Spawn(bool water, float size)
            {
                Drop d = null;
                foreach (var x in drops) if (x.age >= x.life) { d = x; break; }
                if (d == null)
                {
                    if (drops.Count > 70) return null;
                    var im = UIKit.Img(root, "Drop", water ? drop : speck, Color.white); im.raycastTarget = false;
                    d = new Drop { rt = im.rectTransform, img = im };
                    drops.Add(d);
                }
                d.img.sprite = water ? drop : speck;
                d.rt.anchorMin = d.rt.anchorMax = new Vector2(Random.value, Random.Range(0.1f, 1f));
                d.rt.anchoredPosition = Vector2.zero;
                d.rt.sizeDelta = Vector2.one * size;
                d.age = 0f; d.life = water ? Random.Range(1.5f, 4f) : Random.Range(0.4f, 1.2f);
                d.run = water && Random.value < 0.35f ? Random.Range(40f, 140f) : 0f;
                d.img.color = water ? Color.white : new Color(0.85f, 0.7f, 0.5f, 0.8f);
                return d;
            }

            public void Drive(float rain, float dust, float snow, float speed, float dt)
            {
                acc += dt * (rain * (6f + speed * 14f) + dust * 22f + snow * 5f);
                while (acc > 1f)
                {
                    acc -= 1f;
                    float pick = Random.value * (rain + dust + snow + 0.001f);
                    if (pick < rain) Spawn(true, Random.Range(10f, 30f));
                    else if (pick < rain + dust) Spawn(false, Random.Range(4f, 10f));
                    else { var d = Spawn(false, Random.Range(10f, 22f)); if (d != null) d.img.color = new Color(1f, 1f, 1f, 0.85f); }
                }
                foreach (var d in drops)
                {
                    if (d.age >= d.life) { if (d.img.enabled) d.img.enabled = false; continue; }
                    d.img.enabled = true;
                    d.age += dt;
                    if (d.run > 0f) d.rt.anchoredPosition += Vector2.down * d.run * dt;
                    var c = d.img.color; c.a = Mathf.Clamp01((d.life - d.age) / 0.6f) * (d.img.sprite == drop ? 1f : 0.8f);
                    d.img.color = c;
                }
                // in a slow-motion shot the drops hang, like in the film

            }

            /// A sheet of water across the lens after a big splash.
            public void Splash(float strength)
            {
                int n = Mathf.RoundToInt(Mathf.Lerp(10f, 34f, strength));
                for (int i = 0; i < n; i++) { var d = Spawn(true, Random.Range(16f, 52f)); if (d != null) { d.life = Random.Range(1f, 2.6f); d.run = Random.Range(60f, 220f); } }
            }
        }
    }
}

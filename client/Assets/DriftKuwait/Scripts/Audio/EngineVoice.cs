using UnityEngine;

namespace DriftKuwait
{
    /// A live engine voice that follows the revs exactly. Every engine note is a sum of crank-speed orders (half-orders
    /// 0.5 .. 20). Their strengths come from measurement (tools/engine_synth: the straight-six was fitted to a real
    /// drift-car recording and then deepened with the header boom; the V8 and the four are shaped the same way).
    /// The orders are baked into two wavetables (off-throttle and on-throttle, one cycle = two crank turns) played at
    /// rpm/120 Hz, then given life on the audio thread: cycle-to-cycle combustion jitter, an uneven lope at low revs,
    /// exhaust noise in bursts on each firing, header and pipe resonances, saturation, limiter stutter and crackles and
    /// pops on the overrun. Cheap enough for four cars on an iPhone.
    public class EngineVoice
    {
        public class Profile
        {
            public float[] amp;                 // half-orders 0.5, 1.0, ... 20.0
            public float firingOrder = 3f;      // straight-six 3, V8 4, four 2
            public (float f, float q, float gain)[] formants;
            public float drive = 2.6f, lope = 0.15f, crackle = 0.6f, noise = 0.12f, level = 0.5f, whistle;
            public float norm = 0.23f;          // brings the summed signal to ~1 before the drive (measured per profile)
            // Optional: order strengths measured in rev bands (low / mid / high), with a tone curve baked in per band
            public float[] bandRpm; public float[][] bandAmp; public float[] eqF, eqDb;
            public float whineRatio, whineLevel;   // supercharger whine: pitch = crank speed x ratio
            public float rough;                    // random amplitude flutter (combustion roughness)
            public float lowpassHz = 0f;           // overall top-end roll-off (0 = off)
            public float pitch = 1f;               // <1 = a bigger, lower-revving voice for the same rpm
            public float echoMs, echoMix, echoFb;  // slap-back echo off the walls and villas
        }

        /// The measured Cobra V8, the family every car's voice is built from.
        static Profile Cobra() => new Profile { amp = CobraHigh, bandRpm = new[] { 1400f, 3300f, 5500f }, bandAmp = new[] { CobraLow, CobraMid, CobraHigh },
            eqF = CobraEqF, eqDb = CobraEqDb, firingOrder = 4f, formants = new[] { (560f, 1.2f, 0.5f), (110f, 0.8f, 1.2f), (55f, 1.0f, 0.6f) },
            drive = 1.6f, lope = 0.2f, crackle = 0.9f, noise = 0.2f, whineRatio = 16.5f, whineLevel = 0.06f, rough = 0.25f, lowpassHz = 3200f, norm = 0.3f, level = 0.8f };

        public static bool TryGet(string key, out Profile p)
        {
            switch (key)
            {
                case "deep6":
                    p = new Profile { amp = Deep6, firingOrder = 3f, formants = new[] { (95f, 2.5f, 1.4f), (210f, 3f, 0.8f) }, drive = 2.6f, lope = 0.15f, crackle = 0.6f };
                    return true;
                case "deep6t":   // the same deep six with a turbo whistling over it
                    p = new Profile { amp = Deep6, firingOrder = 3f, formants = new[] { (100f, 2.5f, 1.3f), (230f, 3f, 0.8f) }, drive = 2.4f, lope = 0.12f, crackle = 0.7f, whistle = 1f, norm = 0.23f };
                    return true;
                case "v8monster":
                    p = new Profile { amp = V8, firingOrder = 4f, formants = new[] { (75f, 2f, 1.8f), (160f, 3f, 1.0f), (420f, 4f, 0.3f) }, drive = 3.0f, lope = 0.45f, crackle = 0.9f, norm = 0.245f };
                    return true;
                case "cobra":   // fitted to a supercharged 4.6 V8 (Terminator Cobra) recording, 1.7 dB spectral match
                    p = Cobra();
                    return true;
                // The other cars: the Cobra's depth (tone curve, pipe boom, saturation) on their own engine types,
                // so each one has its own firing rhythm, plus a slap-back echo off the walls.
                case "cobra_deep":    // سكاي لاين: a deep straight-six howl
                    p = Cobra(); p.bandAmp = null; p.bandRpm = null; p.amp = Deep6; p.firingOrder = 3f; p.pitch = 0.9f; p.lope = 0.3f;
                    p.whineLevel = 0f; p.formants = new[] { (520f, 1.2f, 0.45f), (100f, 0.8f, 1.3f), (52f, 1.0f, 0.9f) };
                    p.echoMs = 95f; p.echoMix = 0.28f; p.echoFb = 0.25f;
                    return true;
                case "cobra_light":   // زيد: a high-revving straight-six scream, bright and quick
                    p = Cobra(); p.bandAmp = null; p.bandRpm = null; p.amp = Deep6; p.firingOrder = 3f; p.pitch = 1.15f; p.lowpassHz = 5200f;
                    p.drive = 2.0f; p.lope = 0.1f; p.whineLevel = 0f; p.formants = new[] { (700f, 1.4f, 0.6f), (140f, 1f, 0.8f) };
                    p.echoMs = 70f; p.echoMix = 0.2f; p.echoFb = 0.18f;
                    return true;
                case "cobra_turbo":   // سوبرا: a turbo six, smooth growl under a loud spooling whistle
                    p = Cobra(); p.bandAmp = null; p.bandRpm = null; p.amp = Deep6; p.firingOrder = 3f; p.pitch = 1.0f; p.lope = 0.08f;
                    p.whineLevel = 0f; p.whistle = 2.2f; p.lowpassHz = 3800f; p.formants = new[] { (600f, 1.2f, 0.5f), (120f, 0.9f, 1.0f) };
                    p.echoMs = 85f; p.echoMix = 0.25f; p.echoFb = 0.22f;
                    return true;
                case "cobra_truck":   // هيليكس: a big lumpy four, the deepest, like a truck on huge headers
                    p = Cobra(); p.bandAmp = null; p.bandRpm = null; p.amp = Four; p.firingOrder = 2f; p.pitch = 0.75f; p.lope = 0.5f;
                    p.lowpassHz = 2200f; p.drive = 2.1f; p.whineLevel = 0f; p.formants = new[] { (420f, 1.2f, 0.4f), (85f, 0.8f, 1.5f), (42f, 1.0f, 1.1f) };
                    p.echoMs = 125f; p.echoMix = 0.32f; p.echoFb = 0.32f;
                    return true;
                case "cobra_taxi":    // تاكسي: an 80s Chevy-style small-block V8 sedan: the real Cobra V8 recording without its supercharger,
                                      // lower and lazier, a loose burbling idle, soft single exhaust, a big echo off the villas
                    p = Cobra(); p.whineLevel = 0f; p.pitch = 0.82f; p.lope = 0.42f; p.rough = 0.35f; p.drive = 1.9f;
                    p.lowpassHz = 2400f; p.crackle = 0.5f; p.formants = new[] { (480f, 1.1f, 0.35f), (95f, 0.8f, 1.5f), (48f, 1.0f, 1.0f) };
                    p.echoMs = 110f; p.echoMix = 0.3f; p.echoFb = 0.28f;
                    return true;
                case "cobra_pickup":  // بيك أب: the taxi's V8, deeper still: a big-block muscle-car roar, slow heavy lope, chest-deep boom
                    p = Cobra(); p.whineLevel = 0f; p.pitch = 0.68f; p.lope = 0.55f; p.rough = 0.4f; p.drive = 2.3f;
                    p.lowpassHz = 1900f; p.crackle = 0.8f; p.formants = new[] { (380f, 1.1f, 0.3f), (70f, 0.8f, 1.9f), (36f, 1.0f, 1.4f) };
                    p.echoMs = 130f; p.echoMix = 0.34f; p.echoFb = 0.3f;
                    return true;
                case "cobra_sheikh":  // سيارة الشيخ: a big luxury V8 saloon: deep and powerful like the pickup but smooth and even,
                                      // little lope, no crackle, a rich long exhaust
                    p = Cobra(); p.whineLevel = 0f; p.pitch = 0.72f; p.lope = 0.18f; p.rough = 0.15f; p.drive = 1.8f;
                    p.lowpassHz = 2100f; p.crackle = 0.15f; p.formants = new[] { (420f, 1.1f, 0.3f), (78f, 0.8f, 1.7f), (40f, 1.0f, 1.2f) };
                    p.echoMs = 120f; p.echoMix = 0.3f; p.echoFb = 0.26f;
                    return true;
                case "deep4":
                    p = new Profile { amp = Four, firingOrder = 2f, formants = new[] { (90f, 2.5f, 1.3f), (240f, 3f, 0.7f) }, drive = 2.8f, lope = 0.25f, crackle = 0.7f, norm = 0.31f };
                    return true;
            }
            p = null; return false;
        }

        static readonly float[] Deep6 = { 0.4909f, 1.0539f, 1.7348f, 0.4487f, 0.0988f, 1.0000f, 0.1717f, 0.0792f, 0.1858f, 0.0995f, 0.1582f, 0.3531f, 0.1752f, 0.1606f, 0.1431f, 0.1010f, 0.0536f, 0.0480f, 0.0468f, 0.0413f, 0.0480f, 0.0324f, 0.0267f, 0.0285f, 0.0246f, 0.0236f, 0.0251f, 0.0220f, 0.0182f, 0.0176f, 0.0161f, 0.0160f, 0.0182f, 0.0159f, 0.0151f, 0.0151f, 0.0151f, 0.0132f, 0.0135f, 0.0120f };
        static readonly float[] V8 = { 0.5409f, 0.7738f, 0.4756f, 0.8420f, 0.3220f, 0.3619f, 0.0356f, 0.8752f, 0.0344f, 0.2539f, 0.0333f, 0.2866f, 0.0322f, 0.0317f, 0.0312f, 0.3447f, 0.0301f, 0.0296f, 0.0291f, 0.0287f, 0.0282f, 0.0277f, 0.0273f, 0.1207f, 0.0264f, 0.0259f, 0.0255f, 0.0251f, 0.0247f, 0.0243f, 0.0239f, 0.0235f, 0.0231f, 0.0227f, 0.0223f, 0.0220f, 0.0216f, 0.0212f, 0.0209f, 0.0205f };
        static readonly float[] CobraLow = { 0.0077f, 0.0107f, 0.0124f, 0.0279f, 0.0489f, 0.7389f, 0.1159f, 0.8492f, 0.0840f, 1.0000f, 0.1535f, 0.4267f, 0.3884f, 0.3027f, 0.1239f, 0.6890f, 0.1140f, 0.1209f, 0.0864f, 0.2736f, 0.2013f, 0.3490f, 0.1123f, 0.4266f, 0.1170f, 0.1014f, 0.1510f, 0.1452f, 0.2863f, 0.4586f, 0.2141f, 0.2344f, 0.2065f, 0.1833f, 0.1528f, 0.2428f, 0.1302f, 0.1285f, 0.0883f, 0.1234f };
        static readonly float[] CobraMid = { 0.0353f, 0.1456f, 0.2029f, 0.4400f, 0.1045f, 0.4659f, 0.1502f, 1.0000f, 0.1249f, 0.2526f, 0.2706f, 0.4498f, 0.2398f, 0.3504f, 0.1848f, 0.4011f, 0.1579f, 0.2575f, 0.2352f, 0.1680f, 0.1518f, 0.1618f, 0.1526f, 0.3020f, 0.1534f, 0.1231f, 0.1546f, 0.1276f, 0.1117f, 0.1715f, 0.1155f, 0.2194f, 0.0948f, 0.0883f, 0.1174f, 0.1324f, 0.0852f, 0.0874f, 0.0663f, 0.0839f };
        static readonly float[] CobraHigh = { 0.0171f, 0.1905f, 0.2494f, 0.5091f, 0.3170f, 0.7274f, 0.2690f, 1.0000f, 0.5441f, 0.4209f, 0.5026f, 0.7146f, 0.3845f, 0.4669f, 0.3152f, 0.4138f, 0.2113f, 0.2379f, 0.2253f, 0.2007f, 0.2009f, 0.1805f, 0.1619f, 0.1441f, 0.1464f, 0.1099f, 0.1080f, 0.0953f, 0.0938f, 0.0774f, 0.0890f, 0.0857f, 0.0833f, 0.0626f, 0.0749f, 0.0650f, 0.0617f, 0.0541f, 0.0487f, 0.0468f };
        static readonly float[] CobraEqF = { 44f, 52f, 61f, 73f, 86f, 102f, 121f, 144f, 171f, 203f, 241f, 286f, 339f, 402f, 477f, 566f, 671f, 796f, 945f, 1121f, 1330f, 1577f, 1871f, 2220f, 2634f, 3125f, 3707f, 4398f, 5218f, 6191f, 7345f };
        static readonly float[] CobraEqDb = { -6.1f, -1.9f, 1.1f, 3.6f, 2.9f, 4.5f, 4.5f, 3.0f, 4.9f, 3.3f, 2.1f, 1.3f, 4.2f, 5.1f, 7.7f, 7.4f, 7.0f, 5.5f, 2.3f, -0.6f, -1.8f, -2.3f, -3.5f, -3.5f, -4.3f, -6.1f, -8.4f, -10.3f, -13.1f, -15.2f, -16.7f };

        static float EqAt(Profile p, float hz)
        {
            if (p.eqF == null) return 1f;
            if (hz <= p.eqF[0]) return Mathf.Pow(10f, p.eqDb[0] / 20f);
            for (int i = 1; i < p.eqF.Length; i++)
                if (hz <= p.eqF[i])
                {
                    float k = Mathf.InverseLerp(Mathf.Log(p.eqF[i - 1]), Mathf.Log(p.eqF[i]), Mathf.Log(hz));
                    return Mathf.Pow(10f, Mathf.Lerp(p.eqDb[i - 1], p.eqDb[i], k) / 20f);
                }
            return Mathf.Pow(10f, p.eqDb[p.eqDb.Length - 1] / 20f);
        }

        static readonly float[] Four = { 0.3431f, 0.6726f, 0.2825f, 0.9231f, 0.1810f, 0.3104f, 0.0348f, 0.5113f, 0.0334f, 0.0327f, 0.0321f, 0.1967f, 0.0308f, 0.0302f, 0.0296f, 0.1452f, 0.0285f, 0.0279f, 0.0274f, 0.0268f, 0.0263f, 0.0258f, 0.0253f, 0.0248f, 0.0243f, 0.0238f, 0.0233f, 0.0228f, 0.0224f, 0.0220f, 0.0215f, 0.0211f, 0.0207f, 0.0203f, 0.0199f, 0.0195f, 0.0191f, 0.0187f, 0.0183f, 0.0180f };

        const int N = 2048;
        readonly float[] sinTab = new float[N];
        float[][] tOn, tOff;     // per rev band (one band when the profile has a single order set)
        float roughLp, lpState, lpK;
        float[] echo; int echoPos;
        readonly Profile prof;
        readonly int sr;
        // biquad state per formant
        readonly float[] b0, b1, b2, a1, a2, z1, z2;
        double phase;            // 0..1 over one cycle (two crank turns)
        float cycleGain = 1f, cycleTarget = 1f, nHp, nLp, popEnv, whistlePh, whinePh, smRpm = 900f, smLoad;

        float Sample(int b, int k0, int k1, float fr)
        {
            float on = tOn[b][k0] + (tOn[b][k1] - tOn[b][k0]) * fr;
            float off = tOff[b][k0] + (tOff[b][k1] - tOff[b][k0]) * fr;
            return off + (on - off) * smLoad;
        }
        uint rng = 0x9E3779B9u;

        public EngineVoice(Profile p, int sampleRate)
        {
            prof = p; sr = sampleRate;
            var rnd = new System.Random(1234);
            var ph = new float[p.amp.Length];
            for (int o = 0; o < ph.Length; o++) ph[o] = (float)(rnd.NextDouble() * Mathf.PI * 2f);
            for (int k = 0; k < N; k++) sinTab[k] = Mathf.Sin(k / (float)N * Mathf.PI * 2f);
            var sets = p.bandAmp ?? new[] { p.amp };
            int nb = sets.Length;
            tOn = new float[nb][]; tOff = new float[nb][];
            float mOn = 0f;
            for (int b = 0; b < nb; b++)
            {
                tOn[b] = new float[N]; tOff[b] = new float[N];
                float bandRpm = p.bandRpm != null ? p.bandRpm[b] : 4000f;
                var g = new float[sets[b].Length];
                for (int o = 0; o < g.Length; o++) g[o] = sets[b][o] * EqAt(p, (o + 1) * 0.5f * bandRpm / 60f);   // the tone curve at this band's pitch
                for (int k = 0; k < N; k++)
                {
                    float x = k / (float)N * Mathf.PI * 2f, off = 0f, on = 0f;
                    for (int o = 0; o < g.Length; o++)
                    {
                        float order = (o + 1) * 0.5f, h = o + 1;             // half-order o+1 = harmonic o+1 of the two-turn cycle
                        float sv = g[o] * Mathf.Sin(h * x + ph[o % ph.Length]);
                        on += sv;
                        off += sv * (order > 5f ? 0.3f : 0.85f);             // the rasp closes up off-throttle, the rumble stays
                    }
                    tOn[b][k] = on; tOff[b][k] = off;
                    mOn = Mathf.Max(mOn, Mathf.Abs(on));
                }
            }
            for (int b = 0; b < nb; b++) for (int k = 0; k < N; k++) { tOn[b][k] /= mOn; tOff[b][k] /= mOn; }
            lpK = p.lowpassHz > 0f ? 1f - Mathf.Exp(-2f * Mathf.PI * p.lowpassHz / sr) : 1f;
            if (p.echoMs > 0f && p.echoMix > 0f) echo = new float[Mathf.Max(1, (int)(p.echoMs * 0.001f * sr))];

            int m = p.formants.Length;
            b0 = new float[m]; b1 = new float[m]; b2 = new float[m]; a1 = new float[m]; a2 = new float[m]; z1 = new float[m]; z2 = new float[m];
            for (int i = 0; i < m; i++)
            {
                // RBJ band-pass (constant peak gain), added on top of the dry signal
                float w0 = 2f * Mathf.PI * p.formants[i].f / sr, alpha = Mathf.Sin(w0) / (2f * p.formants[i].q), a0 = 1f + alpha;
                b0[i] = alpha / a0; b1[i] = 0f; b2[i] = -alpha / a0; a1[i] = -2f * Mathf.Cos(w0) / a0; a2[i] = (1f - alpha) / a0;
            }
        }

        float Rand()
        {
            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            return (rng & 0xFFFFFF) / (float)0xFFFFFF * 2f - 1f;
        }

        static float Sat(float x) { x = Mathf.Clamp(x, -3f, 3f); return x * (27f + x * x) / (27f + 9f * x * x); }

        /// Fill an audio buffer (mono or interleaved; every channel gets the same sample).
        public void Render(float[] data, int channels, float rpm, float load, float boost, bool cut)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                smRpm += (rpm - smRpm) * 0.002f;
                smLoad += (load - smLoad) * 0.0015f;
                float f = smRpm * prof.pitch / 120f;                  // one cycle = two crank turns
                phase += f / sr;
                if (phase >= 1.0) { phase -= 1.0; cycleTarget = 1f + Rand() * 0.12f; }
                cycleGain += (cycleTarget - cycleGain) * 0.01f;
                float pos = (float)phase * N;
                int k0 = (int)pos; float fr = pos - k0; int k1 = (k0 + 1) & (N - 1); k0 &= N - 1;
                float x = 0f;
                if (tOn.Length == 1) x = Sample(0, k0, k1, fr);
                else
                {
                    var br = prof.bandRpm;
                    if (smRpm <= br[0]) x = Sample(0, k0, k1, fr);
                    else if (smRpm >= br[br.Length - 1]) x = Sample(br.Length - 1, k0, k1, fr);
                    else
                        for (int b = 0; b < br.Length - 1; b++)
                            if (smRpm < br[b + 1])
                            {
                                float kk = (smRpm - br[b]) / (br[b + 1] - br[b]);
                                x = Sample(b, k0, k1, fr) * (1f - kk) + Sample(b + 1, k0, k1, fr) * kk;
                                break;
                            }
                }
                x *= cycleGain;
                if (prof.rough > 0f) { roughLp += (Rand() - roughLp) * 0.005f; x *= 1f + prof.rough * roughLp * 6f; }

                // lope: the uneven beat of a big-cam engine, strongest at low revs
                float lopeK = prof.lope * Mathf.Clamp(1f - (smRpm - 900f) / 4000f, 0.15f, 1f);
                x *= 1f + lopeK * sinTab[k0];

                // exhaust noise in bursts on each firing
                int fk = (int)(phase * prof.firingOrder * 2.0 * N) & (N - 1);
                float gate = Mathf.Max(0f, sinTab[fk]); gate = 0.5f + 0.5f * gate * gate;
                float w = Rand();
                nHp += (w - nHp) * 0.01f; float hp = w - nHp;           // remove the rumble
                nLp += (hp - nLp) * 0.3f;                               // and the hiss
                x += nLp * gate * prof.noise * (0.4f + 0.6f * smLoad) * 3f;

                // overrun crackle and pops (lifting off high in the revs)
                if (smLoad < 0.2f && smRpm > 2500f && Rand() > 0.9965f) popEnv = 1f;
                if (cut && Rand() > 0.992f) popEnv = 1f;
                popEnv *= 0.9985f;
                x += prof.crackle * popEnv * Rand() * 1.2f;

                // header / pipe resonances
                float y = x;
                for (int j = 0; j < b0.Length; j++)
                {
                    float o = b0[j] * x + z1[j];
                    z1[j] = b1[j] * x - a1[j] * o + z2[j];
                    z2[j] = b2[j] * x - a2[j] * o;
                    y += prof.formants[j].gain * o;
                }

                if (prof.whistle > 0f && boost > 0.05f)
                {
                    whistlePh += (1800f + boost * 3200f) / sr; if (whistlePh > 1f) whistlePh -= 1f;
                    y += sinTab[(int)(whistlePh * N) & (N - 1)] * 0.06f * boost * smLoad * prof.whistle / Mathf.Max(prof.norm, 0.05f) * 0.5f;
                }

                if (prof.whineRatio > 0f)
                {
                    whinePh += smRpm * prof.pitch / 60f * prof.whineRatio / sr; if (whinePh > 1f) whinePh -= 1f;
                    y += sinTab[(int)(whinePh * N) & (N - 1)] * prof.whineLevel / Mathf.Max(prof.norm, 0.05f) * smLoad * Mathf.Clamp01((smRpm - 2000f) / 3000f);
                }
                lpState += (y - lpState) * lpK; y = lpState;
                float s = Sat(y * prof.norm * prof.drive) * prof.level * (cut ? 0.35f : 1f) * (0.55f + 0.45f * smLoad);
                if (echo != null)
                {
                    float e = echo[echoPos];
                    echo[echoPos] = s + e * prof.echoFb;
                    echoPos = (echoPos + 1) % echo.Length;
                    s = s * (1f - prof.echoMix * 0.5f) + e * prof.echoMix;
                }
                for (int c = 0; c < channels; c++) data[i + c] = s;
            }
        }
    }
}

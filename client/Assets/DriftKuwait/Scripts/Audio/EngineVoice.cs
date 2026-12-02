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
        }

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
                case "deep4":
                    p = new Profile { amp = Four, firingOrder = 2f, formants = new[] { (90f, 2.5f, 1.3f), (240f, 3f, 0.7f) }, drive = 2.8f, lope = 0.25f, crackle = 0.7f, norm = 0.31f };
                    return true;
            }
            p = null; return false;
        }

        static readonly float[] Deep6 = { 0.4909f, 1.0539f, 1.7348f, 0.4487f, 0.0988f, 1.0000f, 0.1717f, 0.0792f, 0.1858f, 0.0995f, 0.1582f, 0.3531f, 0.1752f, 0.1606f, 0.1431f, 0.1010f, 0.0536f, 0.0480f, 0.0468f, 0.0413f, 0.0480f, 0.0324f, 0.0267f, 0.0285f, 0.0246f, 0.0236f, 0.0251f, 0.0220f, 0.0182f, 0.0176f, 0.0161f, 0.0160f, 0.0182f, 0.0159f, 0.0151f, 0.0151f, 0.0151f, 0.0132f, 0.0135f, 0.0120f };
        static readonly float[] V8 = { 0.5409f, 0.7738f, 0.4756f, 0.8420f, 0.3220f, 0.3619f, 0.0356f, 0.8752f, 0.0344f, 0.2539f, 0.0333f, 0.2866f, 0.0322f, 0.0317f, 0.0312f, 0.3447f, 0.0301f, 0.0296f, 0.0291f, 0.0287f, 0.0282f, 0.0277f, 0.0273f, 0.1207f, 0.0264f, 0.0259f, 0.0255f, 0.0251f, 0.0247f, 0.0243f, 0.0239f, 0.0235f, 0.0231f, 0.0227f, 0.0223f, 0.0220f, 0.0216f, 0.0212f, 0.0209f, 0.0205f };
        static readonly float[] Four = { 0.3431f, 0.6726f, 0.2825f, 0.9231f, 0.1810f, 0.3104f, 0.0348f, 0.5113f, 0.0334f, 0.0327f, 0.0321f, 0.1967f, 0.0308f, 0.0302f, 0.0296f, 0.1452f, 0.0285f, 0.0279f, 0.0274f, 0.0268f, 0.0263f, 0.0258f, 0.0253f, 0.0248f, 0.0243f, 0.0238f, 0.0233f, 0.0228f, 0.0224f, 0.0220f, 0.0215f, 0.0211f, 0.0207f, 0.0203f, 0.0199f, 0.0195f, 0.0191f, 0.0187f, 0.0183f, 0.0180f };

        const int N = 2048;
        readonly float[] tabOff = new float[N], tabOn = new float[N], sinTab = new float[N];
        readonly Profile prof;
        readonly int sr;
        // biquad state per formant
        readonly float[] b0, b1, b2, a1, a2, z1, z2;
        double phase;            // 0..1 over one cycle (two crank turns)
        float cycleGain = 1f, cycleTarget = 1f, nHp, nLp, popEnv, whistlePh, smRpm = 900f, smLoad;
        uint rng = 0x9E3779B9u;

        public EngineVoice(Profile p, int sampleRate)
        {
            prof = p; sr = sampleRate;
            var rnd = new System.Random(1234);
            var ph = new float[p.amp.Length];
            for (int o = 0; o < ph.Length; o++) ph[o] = (float)(rnd.NextDouble() * Mathf.PI * 2f);
            float mOff = 0f, mOn = 0f;
            for (int k = 0; k < N; k++)
            {
                float x = k / (float)N * Mathf.PI * 2f, off = 0f, on = 0f;
                for (int o = 0; o < p.amp.Length; o++)
                {
                    float order = (o + 1) * 0.5f, h = o + 1;             // half-order o+1 = harmonic o+1 of the two-turn cycle
                    float s = p.amp[o] * Mathf.Sin(h * x + ph[o]);
                    on += s;
                    off += s * (order > 5f ? 0.3f : 0.85f);              // the rasp closes up off-throttle, the rumble stays
                }
                tabOn[k] = on; tabOff[k] = off;
                mOn = Mathf.Max(mOn, Mathf.Abs(on)); mOff = Mathf.Max(mOff, Mathf.Abs(off));
                sinTab[k] = Mathf.Sin(x);
            }
            for (int k = 0; k < N; k++) { tabOn[k] /= mOn; tabOff[k] /= mOn; }   // same scale: off-throttle is genuinely quieter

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
                float f = smRpm / 120f;                               // one cycle = two crank turns
                phase += f / sr;
                if (phase >= 1.0) { phase -= 1.0; cycleTarget = 1f + Rand() * 0.12f; }
                cycleGain += (cycleTarget - cycleGain) * 0.01f;
                float pos = (float)phase * N;
                int k0 = (int)pos; float fr = pos - k0; int k1 = (k0 + 1) & (N - 1); k0 &= N - 1;
                float on = tabOn[k0] + (tabOn[k1] - tabOn[k0]) * fr;
                float off = tabOff[k0] + (tabOff[k1] - tabOff[k0]) * fr;
                float x = Mathf.Lerp(off, on, smLoad) * cycleGain;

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
                    y += sinTab[(int)(whistlePh * N) & (N - 1)] * 0.06f * boost * smLoad * prof.whistle;
                }

                float s = Sat(y * prof.norm * prof.drive) * prof.level * (cut ? 0.35f : 1f) * (0.55f + 0.45f * smLoad);
                for (int c = 0; c < channels; c++) data[i + c] = s;
            }
        }
    }
}

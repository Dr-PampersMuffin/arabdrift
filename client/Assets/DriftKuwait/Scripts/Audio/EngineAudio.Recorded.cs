using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// Dr Z's recorded engines (bible cues C01-C05), cut from his own exhaust recordings by tools/audio/build_engines.py:
    /// five steady loops per car, idle, mid and high RPM, each high and mid on load and off load, at a constant pitch. Crossfaded by RPM, blended by throttle, pitched to the RPM.
    /// Plus the car's own backfire pops on a lift (C06), and Barq's turbo whistle and spool (C07).
    public partial class EngineAudio
    {
        struct RecSet { public string name; public int code; public float idle, mid, high, gamma; }
        static readonly Dictionary<string, RecSet> Recorded = new Dictionary<string, RecSet>
        {
            { "q8_sahm",  new RecSet { name = "Sahm",  code = 1, idle = 850f, mid = 3600f, high = 6800f, gamma = 0.706f } },
            { "q8_jamuh", new RecSet { name = "Jamuh", code = 2, idle = 700f, mid = 3000f, high = 5800f, gamma = 0.537f } },
            { "q8_zafir", new RecSet { name = "Zafir", code = 3, idle = 900f, mid = 3800f, high = 7200f, gamma = 0.591f } },
            { "q8_barq",  new RecSet { name = "Barq",  code = 4, idle = 800f, mid = 3600f, high = 6800f, gamma = 0.516f } },
            { "q8_dhib",  new RecSet { name = "Dhib",  code = 5, idle = 650f, mid = 2400f, high = 4000f, gamma = 0.518f } },
        };

        /// The car's name in the cue files (Sahm, Jamuh ...) for its start, stop and backfire sounds; null if not recorded.
        public static string RecordedName(string engineSet) => engineSet != null && Recorded.TryGetValue(engineSet, out var r) ? r.name : null;

        bool recorded;
        RecSet rec;
        AudioSource rIdle, rMidOn, rMidOff, rHighOn, rHighOff, rWhistle, rPop, rSpool;
        float popCooldown, lastThrottle, lastBoostRec;
        public bool Muted;   // Ghost Mode: the engine is off

        bool TryRecorded()
        {
            if (engineSet == null || !Recorded.TryGetValue(engineSet, out rec)) return false;
            string p = $"DriftKuwait/Audio/Q8/C0{rec.code}_engine_{rec.name}_";
            var idle = Resources.Load<AudioClip>(p + $"idle_{rec.idle:0}rpm_loop");
            var mOn = Resources.Load<AudioClip>(p + $"mid_onload_{rec.mid:0}rpm_loop");
            var mOff = Resources.Load<AudioClip>(p + $"mid_offload_{rec.mid:0}rpm_loop");
            var hOn = Resources.Load<AudioClip>(p + $"high_onload_{rec.high:0}rpm_loop");
            var hOff = Resources.Load<AudioClip>(p + $"high_offload_{rec.high:0}rpm_loop");
            if (idle == null || mOn == null || mOff == null || hOn == null || hOff == null) return false;
            recorded = true;
            rIdle = MakeSource(idle, true, 0f); rMidOn = MakeSource(mOn, true, 0f); rMidOff = MakeSource(mOff, true, 0f);
            rHighOn = MakeSource(hOn, true, 0f); rHighOff = MakeSource(hOff, true, 0f);
            // the loops are different lengths: start each at a random point so the layers never phase against each other
            foreach (var s in new[] { rIdle, rMidOn, rMidOff, rHighOn, rHighOff }) s.timeSamples = Random.Range(0, Mathf.Max(1, s.clip.samples - 1));
            rPop = MakeSource(null, false, 0.9f);
            if (rec.code == 4)
            {
                var wh = Resources.Load<AudioClip>("DriftKuwait/Audio/Q8/C07_turbo_whistle_Barq_loop");
                if (wh != null) rWhistle = MakeSource(wh, true, 0f);
                rSpool = MakeSource(Resources.Load<AudioClip>("DriftKuwait/Audio/Q8/C07_turbo_spool_Barq"), false, 0.6f);
            }
            return true;
        }

        void UpdateRecorded()
        {
            float dt = Time.deltaTime;
            float rpm = car.Rpm;
            float thr = Muted ? 0f : car.ThrottleInput;
            load = Mathf.MoveTowards(load, thr, dt * (thr > load ? 6f : 3.5f));
            float cut = car.LimiterCut ? 0.45f : 1f;
            float v = Muted ? 0f : Sfx.SfxVolume;

            // three RPM bands, each a triangle that peaks at its recorded RPM
            float wIdle = 1f - Mathf.InverseLerp(rec.idle, rec.mid, rpm);
            float wHigh = Mathf.InverseLerp(rec.mid, rec.high, rpm);
            float wMid = Mathf.Clamp01(1f - wIdle - wHigh);
            // equal-power blends sound even through the crossfade
            wIdle = Mathf.Sqrt(Mathf.Clamp01(wIdle)); wMid = Mathf.Sqrt(wMid); wHigh = Mathf.Sqrt(Mathf.Clamp01(wHigh));
            float on = Mathf.Sqrt(load), off = Mathf.Sqrt(1f - load);

            // Dr Z's revs span about 3x the idle where the game's rev range spans 6-8x: the pitch follows the RPM on
            // a power curve (gamma) so every loop sits at its own recorded pitch where it plays loudest
            float g = rec.gamma > 0f ? rec.gamma : 1f;
            Set(rIdle, wIdle * 0.85f * v * cut, Mathf.Pow(rpm / rec.idle, g));
            Set(rMidOn, wMid * on * v * cut, Mathf.Pow(rpm / rec.mid, g));
            Set(rMidOff, wMid * off * 0.9f * v, Mathf.Pow(rpm / rec.mid, g));
            Set(rHighOn, wHigh * on * v * cut, Mathf.Pow(rpm / rec.high, g));
            Set(rHighOff, wHigh * off * 0.9f * v, Mathf.Pow(rpm / rec.high, g));

            // a sharp lift from high revs: the exhaust pops and crackles
            popCooldown -= dt;
            if (!Muted && popCooldown <= 0f && lastThrottle > 0.7f && thr < 0.15f && rpm > rec.mid * 1.05f)
            {
                var clip = Resources.Load<AudioClip>($"DriftKuwait/Audio/Q8/C06_backfire_{rec.name}_v{Random.Range(1, 3)}");
                if (clip != null && Random.value < 0.75f) { rPop.pitch = Random.Range(0.94f, 1.06f); rPop.PlayOneShot(clip, 0.85f * Sfx.SfxVolume); }
                popCooldown = 0.6f;
            }
            lastThrottle = thr;

            if (rWhistle != null) Set(rWhistle, car.Boost * load * 0.55f * v, 0.85f + car.Boost * 0.3f);
            if (rSpool != null && rSpool.clip != null && !Muted && car.Boost > 0.25f && lastBoostRec <= 0.25f && load > 0.6f) { rSpool.volume = 0.5f * Sfx.SfxVolume; rSpool.Play(); }
            lastBoostRec = car.Boost;
        }

        static void Set(AudioSource s, float vol, float pitch)
        {
            if (s == null) return;
            s.volume = vol;
            s.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        }
    }
}

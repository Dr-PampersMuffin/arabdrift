using UnityEngine;

namespace DriftKuwait
{
    /// Graphics tier: Low / Medium / High. Picked from the phone's memory on first launch (A12-class 3 GB phones get Low,
    /// 4 GB Medium, 6 GB and up High) and changeable in the pause menu settings. Systems ask it how much to spend:
    /// crowd size, crowd shadows, smoke particles, shadow distance.
    public static class GfxTier
    {
        public enum Level { Low = 0, Medium = 1, High = 2 }
        const string Key = "dk_gfx";
        static Level? cached;

        public static Level Auto
        {
            get
            {
                int mb = SystemInfo.systemMemorySize;
                if (mb >= 5500) return Level.High;
                if (mb >= 3600) return Level.Medium;
                return Level.Low;
            }
        }

        public static Level Current
        {
            get
            {
                if (cached.HasValue) return cached.Value;
                int v = PlayerPrefs.GetInt(Key, -1);
                cached = v < 0 ? Auto : (Level)Mathf.Clamp(v, 0, 2);
                return cached.Value;
            }
            set { cached = value; PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.Save(); Changed?.Invoke(value); }
        }

        public static event System.Action<Level> Changed;

        /// Share of the full crowd that is spawned (1 = every spectator).
        public static float CrowdShare => Current == Level.High ? 1f : Current == Level.Medium ? 0.7f : 0.45f;
        public static bool CrowdShadows => Current == Level.High;
        /// Spectators further than this keep their last pose (no bone work).
        public static float CrowdAnimRange => Current == Level.High ? 140f : Current == Level.Medium ? 100f : 70f;
    }
}

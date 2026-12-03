using UnityEngine;

namespace DriftKuwait
{
    /// The car radio: three made-up local stations playing the game's own original music, plus "off" (the place's
    /// own music). Tap the radio button to tune to the next station: a burst of static, the station name on screen,
    /// then the music. Each station plays its tracks in turn. A police chase still brings its own music; when it ends,
    /// the radio comes back.
    public static class Radio
    {
        public class Station
        {
            public string nameAr, freq;
            public string[] tracks;
        }

        public static readonly Station[] Stations =
        {
            new Station { nameAr = "صوت البحر", freq = "٩٢.٥", tracks = new[] { "mus_drive_day", "mus_radio_sea_b" } },
            new Station { nameAr = "شعبي سلوى", freq = "٩٨.١", tracks = new[] { "mus_q8_shaabi", "mus_q8_shaabi_b" } },
            new Station { nameAr = "ليل الدائري", freq = "١٠٤.٧", tracks = new[] { "mus_drive_night", "mus_radio_gfunk_b" } },
        };

        /// -1 = off, else the station index. Saved.
        public static int Current
        {
            get { try { return Mathf.Clamp(PlayerPrefs.GetInt("dk_radio", -1), -1, Stations.Length - 1); } catch { return -1; } }
            private set { try { PlayerPrefs.SetInt("dk_radio", value); PlayerPrefs.Save(); } catch { } }
        }

        static int track;
        static float trackEnds;
        public static string NowPlaying { get; private set; }

        /// What the drive music should be now: the station's track, or null for the place's own music.
        public static string Override
        {
            get
            {
                int s = Current;
                if (s < 0) return null;
                var st = Stations[s];
                if (NowPlaying == null || System.Array.IndexOf(st.tracks, NowPlaying) < 0) Pick(st, 0);
                return NowPlaying;
            }
        }

        static void Pick(Station st, int i)
        {
            for (int k = 0; k < st.tracks.Length; k++)
            {
                int idx = (i + k) % st.tracks.Length;
                var clip = Resources.Load<AudioClip>("DriftKuwait/Audio/Music/" + st.tracks[idx]);
                if (clip == null) continue;
                track = idx; NowPlaying = st.tracks[idx];
                trackEnds = Time.unscaledTime + clip.length - 1.5f;
                return;
            }
            NowPlaying = null;
        }

        /// Tune to the next station (off → 1 → 2 → 3 → off).
        public static string Next()
        {
            int n = Current + 1;
            if (n >= Stations.Length) n = -1;
            Current = n;
            Sfx.Play("radio_squelch", 0.7f);
            NowPlaying = null;
            string label;
            if (n < 0) { label = "الراديو مطفّى"; Sfx.Music("mus_drive_day", 0.8f); }
            else
            {
                var st = Stations[n];
                Pick(st, 0);
                label = st.nameAr + "  " + st.freq + " FM";
                if (NowPlaying != null) Sfx.Music(NowPlaying, 0.6f);
            }
            return label;
        }

        /// Call every frame while driving: moves on to the station's next track when one ends.
        public static void Tick()
        {
            int s = Current;
            if (s < 0 || NowPlaying == null || !Sfx.IsPlaying(NowPlaying)) return;
            if (Time.unscaledTime < trackEnds) return;
            var st = Stations[s];
            Pick(st, track + 1);
            if (NowPlaying != null) Sfx.Music(NowPlaying, 2.5f);
        }

        /// Tests: pretend the current track just ended.
        public static void EndTrackNow() { trackEnds = 0f; }

        public static string Label => Current < 0 ? "مطفّى" : Stations[Current].nameAr;
    }
}

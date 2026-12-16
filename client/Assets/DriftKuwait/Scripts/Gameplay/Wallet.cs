using System;
using UnityEngine;

namespace DriftKuwait
{
    /// Cash (in-game) and سمعة (reputation), earned only by play (blueprint section 10). Saved locally for now;
    /// the server will validate these when multiplayer arrives.
    public static class Wallet
    {
        // a new player starts lean (5,000): the first upgrades are earned
        public static long Cash { get => Get("dk_cash", 5000); private set => Set("dk_cash", value); }
        public static long Rep { get => Get("dk_rep", 0); private set => Set("dk_rep", value); }
        public static long Best { get => Get("dk_best", 0); set => Set("dk_best", value); }

        /// Cash from play: boosted by the cash doubler / pearl card, and it fills the season bar. Spending (negative) is plain.
        public static void Add(long cash, long rep)
        {
            if (cash > 0) { cash = (long)Math.Round(cash * Perks.CashBoost); Season.AddXp(cash / 10); }
            Cash += cash; Rep += rep;
        }

        /// Cash that is a reward or a swap, not play: no boost, no season points.
        public static void AddRaw(long cash, long rep) { Cash += cash; Rep += rep; }

        static long Get(string k, long d) { try { return long.Parse(PlayerPrefs.GetString(k, d.ToString())); } catch { return d; } }
        static void Set(string k, long v) { try { PlayerPrefs.SetString(k, v.ToString()); } catch { } }
    }

    /// Player settings (pause menu): control layout, drift assist, camera, volumes, numerals.
    public static class GameSettings
    {
        public enum Controls { Buttons, Wheel, Tilt }
        public static Controls Layout { get => (Controls)GetI("dk_ctrl2", (int)Controls.Wheel); set => SetI("dk_ctrl2", (int)value); }
        /// Manual gearbox: shift paddles on screen, no automatic shifts.
        public static bool Manual { get => GetI("dk_manual2", 0) == 1; set => SetI("dk_manual2", value ? 1 : 0); }
        /// Steering sensitivity 0..1 (wheel turn needed for full lock, tilt gain).
        public static float SteerSens { get => GetF("dk_sens", 0.6f); set => SetF("dk_sens", value); }
        /// Tyre smoke density 0..1.
        public static float Smoke { get => GetF("dk_smoke", 0.55f); set => SetF("dk_smoke", value); }
        public static float Assist { get => GetF("dk_assist2", 0.5f); set => SetF("dk_assist2", value); }   // v2: the player keeps the wheel; assist steadies the slide
        public static float Music { get => GetF("dk_music", 0.55f); set { SetF("dk_music", value); Sfx.MusicVolume = value; } }
        public static float Effects { get => GetF("dk_sfx", 1f); set { SetF("dk_sfx", value); Sfx.SfxVolume = value; } }
        public static bool Haptics { get => GetI("dk_hap", 1) == 1; set => SetI("dk_hap", value ? 1 : 0); }
        public static bool EasternNumerals { get => GetI("dk_num", 0) == 1; set { SetI("dk_num", value ? 1 : 0); UIKit.EasternNumerals = value; } }

        public static void Load()
        {
            Sfx.MusicVolume = Music;
            Sfx.SfxVolume = Effects;
            UIKit.EasternNumerals = EasternNumerals;
        }

        static int GetI(string k, int d) { try { return PlayerPrefs.GetInt(k, d); } catch { return d; } }
        static void SetI(string k, int v) { try { PlayerPrefs.SetInt(k, v); PlayerPrefs.Save(); } catch { } }
        static float GetF(string k, float d) { try { return PlayerPrefs.GetFloat(k, d); } catch { return d; } }
        static void SetF(string k, float v) { try { PlayerPrefs.SetFloat(k, v); PlayerPrefs.Save(); } catch { } }
    }
}

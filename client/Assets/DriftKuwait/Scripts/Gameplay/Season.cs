using System;
using UnityEngine;

namespace DriftKuwait
{
    /// موسم التقحيص: a 6-week season pass. Every cash you earn by playing also fills the season bar (1 point per 10
    /// cash). 40 levels; each level has a free reward and a pass reward. The pass is bought once per season.
    /// Seasons start on Sundays from 6 Dec 2026, Kuwait time.
    public static class Season
    {
        public const int Levels = 40;
        public const int XpPerLevel = 1000;
        public const int Weeks = 6;
        static readonly DateTime Epoch = new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc).AddHours(-3);   // 00:00 Kuwait

        /// Tests can move the clock.
        public static DateTime? NowOverride;
        static DateTime Now => NowOverride ?? DateTime.UtcNow;

        /// 1, 2, 3 ... (0 before the first season starts, which counts as season 1).
        public static int Number => Math.Max(1, (int)Math.Floor((Now - Epoch).TotalDays / (Weeks * 7)) + 1);
        public static DateTime EndsUtc => Epoch.AddDays(Number * Weeks * 7);
        public static int DaysLeft => Math.Max(0, (int)Math.Ceiling((EndsUtc - Now).TotalDays));

        static string K(string k) => "dk_s" + Number + "_" + k;
        public static long Xp { get => GetL(K("xp"), 0); private set => SetL(K("xp"), value); }
        public static int Level => (int)Math.Min(Levels, Xp / XpPerLevel);
        public static float LevelProgress => Level >= Levels ? 1f : (Xp % XpPerLevel) / (float)XpPerLevel;
        public static bool HasPass => PlayerPrefs.GetInt(K("pass"), 0) == 1;
        public static event Action<int> LevelUp;

        public static void AddXp(long n)
        {
            if (n <= 0) return;
            int before = Level;
            Xp += n;
            if (Level > before)
            {
                LevelUp?.Invoke(Level);
                var hud = UnityEngine.Object.FindAnyObjectByType<DriveHUD>();
                if (hud != null) hud.Callout("مستوى الموسم " + UIKit.Num(Level), UIKit.Gold);
            }
        }

        public static void GrantPass()
        {
            PlayerPrefs.SetInt(K("pass"), 1); PlayerPrefs.Save();
            Customs.Notify();
        }

        // ---- rewards: (cash, pearls, label) for level 1..40
        public static (long cash, int pearls) Free(int lvl) => lvl % 5 == 0 ? (10000, 20) : (2500 + lvl * 100, 0);
        public static (long cash, int pearls) Pass(int lvl) =>
            lvl == Levels ? (100000, 500) : lvl % 10 == 0 ? (40000, 200) : lvl % 5 == 0 ? (15000, 100) : (5000 + lvl * 150, lvl % 2 == 0 ? 25 : 0);

        /// Everything on the pass track adds up to (shown on the buy card).
        public static int PassPearlsTotal { get { int s = 0; for (int i = 1; i <= Levels; i++) s += Pass(i).pearls; return s; } }

        public static bool Claimed(int lvl, bool pass) => PlayerPrefs.GetInt(K((pass ? "p" : "f") + lvl), 0) == 1;
        public static bool CanClaim(int lvl, bool pass) => lvl <= Level && !Claimed(lvl, pass) && (!pass || HasPass);

        public static bool Claim(int lvl, bool pass)
        {
            if (!CanClaim(lvl, pass)) return false;
            var r = pass ? Pass(lvl) : Free(lvl);
            PlayerPrefs.SetInt(K((pass ? "p" : "f") + lvl), 1); PlayerPrefs.Save();
            Wallet.AddRaw(r.cash, 0);
            if (r.pearls > 0) Customs.AddPearls(r.pearls);
            Customs.Notify();
            return true;
        }

        /// Claims everything reached; returns how many rewards.
        public static int ClaimAll()
        {
            int n = 0;
            for (int l = 1; l <= Level; l++) { if (Claim(l, false)) n++; if (Claim(l, true)) n++; }
            return n;
        }

        static long GetL(string k, long d) { try { return long.Parse(PlayerPrefs.GetString(k, d.ToString())); } catch { return d; } }
        static void SetL(string k, long v) { try { PlayerPrefs.SetString(k, v.ToString()); PlayerPrefs.Save(); } catch { } }
    }

    /// What pearls and the paid perks give beyond packs: the monthly pearl card, the cash doubler, and swapping pearls
    /// for cash.
    public static class Perks
    {
        // ---- بطاقة اللؤلؤ: 300 pearls on purchase, 60 a day while active, cash x1.25
        public const int CardNow = 300, CardDaily = 60;
        public const float CardCashBoost = 1.25f;
        public static DateTime? NowOverride;
        static DateTime Now => NowOverride ?? DateTime.UtcNow;

        /// Until when the subscription is paid for (from Apple's receipt; kept so it works offline).
        public static DateTime CardUntil
        {
            get { try { return new DateTime(long.Parse(PlayerPrefs.GetString("dk_card_until", "0")), DateTimeKind.Utc); } catch { return DateTime.MinValue; } }
            set { try { PlayerPrefs.SetString("dk_card_until", value.Ticks.ToString()); PlayerPrefs.Save(); } catch { } }
        }
        public static bool CardActive => CardUntil > Now;
        public static int CardDaysLeft => CardActive ? Math.Max(1, (int)Math.Ceiling((CardUntil - Now).TotalDays)) : 0;

        static string Today => Now.AddHours(3).ToString("yyyyMMdd");   // the day in Kuwait
        public static bool CardClaimedToday => PlayerPrefs.GetString("dk_card_day", "") == Today;
        public static bool ClaimCardDaily()
        {
            if (!CardActive || CardClaimedToday) return false;
            PlayerPrefs.SetString("dk_card_day", Today); PlayerPrefs.Save();
            Customs.AddPearls(CardDaily);
            return true;
        }

        // ---- مضاعف الكاش: one-time, restorable, x2 cash from play
        public static bool Doubler { get => PlayerPrefs.GetInt("dk_doubler", 0) == 1; set { PlayerPrefs.SetInt("dk_doubler", value ? 1 : 0); PlayerPrefs.Save(); Customs.Notify(); } }

        /// Multiplier on cash earned by playing.
        public static float CashBoost => (Doubler ? 2f : 1f) * (CardActive ? CardCashBoost : 1f);

        // ---- swapping pearls for cash (no cap; online rooms are matched by performance, not by wallet)
        public static readonly (int pearls, long cash)[] Swaps = { (100, 20000), (550, 120000), (1200, 280000) };
        public static bool Swap(int i)
        {
            if (i < 0 || i >= Swaps.Length) return false;
            if (!Customs.SpendPearls(Swaps[i].pearls)) return false;
            Wallet.AddRaw(Swaps[i].cash, 0);
            Customs.Notify();
            return true;
        }
    }
}

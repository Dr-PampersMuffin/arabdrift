using System;
using System.Collections;
using UnityEngine;

namespace DriftKuwait
{
    /// When the game shows an offer, and which: never while driving, at most one at a time, each one with a reason the
    /// player already feels. Every round can be won without paying: these make you faster, flashier, or save the grind.
    ///  - The first night over: a gift of 100 pearls and a pointer to try a premium paint (a taste, no price).
    ///  - The first round won: the starter pack, once, for 48 hours.
    ///  - Just missing a star: what would have done it (an upgrade at the garage), with the button there.
    ///  - Short of cash at the repair lift: pearls into cash, from the store.
    ///  - The Chapter 1 finale won: the season pass, with Beirut ahead.
    public static class Offers
    {
        const string StarterUntil = "dk_offer_starter_until", StarterSeen = "dk_offer_starter_seen", SeasonSeen = "dk_offer_season_seen";
        const string GiftGiven = "dk_gift_firstnight", NearCount = "dk_offer_near_n";

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public static void FirstNightGift(GameFlow flow)
        {
            if (PlayerPrefs.GetInt(GiftGiven, 0) == 1) return;
            PlayerPrefs.SetInt(GiftGiven, 1); PlayerPrefs.Save();
            Customs.AddPearls(100);
            if (flow != null && !PreviewHooks.Active) flow.StartCoroutine(Card(flow, "هدية أول ليلة", "١٠٠ لؤلؤة لك .. جرّب صبغ مميز أو جنوط بالكراج، وخل الربع يشوفون سيارتك",
                "روح الكراج", () => flow.ShowGarage(), null, 0.2f, true));
        }

        /// After the results of a round: at most one offer, if one fits.
        public static void AfterResults(GameFlow flow, Career.EventDef ev, long result, int stars, Action closeResults)
        {
            if (flow == null || ev == null || PreviewHooks.Active) return;
            // the finale won: the season pass with Beirut ahead
            if (ev.kind == Career.Kind.Finale && stars >= 3 && PlayerPrefs.GetInt(SeasonSeen, 0) == 0)
            {
                PlayerPrefs.SetInt(SeasonSeen, 1); PlayerPrefs.Save();
                flow.StartCoroutine(Card(flow, "جواز الموسم: الطريق لبيروت", "مكافآت كل مرحلة بالموسم: لؤلؤ، صبغات ما تنباع، وجنوط نادرة .. قبل لا تنزل بيروت",
                    "افتح الجواز  " + IapStore.Price(IapStore.SeasonPass, IapStore.SeasonPassFallback), () => IapStore.Buy(IapStore.SeasonPass, (ok, msg) => flow.Toast(msg)), closeResults, 1.6f));
                return;
            }
            // the first win: the starter pack, 48 hours
            if (stars > 0 && !Customs.StarterOwned && PlayerPrefs.GetInt(StarterSeen, 0) == 0)
            {
                PlayerPrefs.SetInt(StarterSeen, 1);
                PlayerPrefs.SetString(StarterUntil, (Now + 48 * 3600).ToString()); PlayerPrefs.Save();
                flow.StartCoroutine(Card(flow, "عرض البداية · ٤٨ ساعة", "٥٠٠ لؤلؤة، دخان علم الكويت، وجنوط ذهبية لكل سياراتك .. مرة وحدة بس، وبعد يومين يروح",
                    IapStore.Price(IapStore.Starter, IapStore.StarterFallback), () => IapStore.Buy(IapStore.Starter, (ok, msg) => flow.Toast(msg)), closeResults, 1.6f));
                return;
            }
            // just missed a star: what would have done it (not every time: every third near miss)
            if (ev.stars != null && stars < 3 && HigherIsBetter(ev))
            {
                long need = ev.stars[Mathf.Clamp(stars, 0, 2)];
                if (need > 0 && result >= need * 0.85f && result < need)
                {
                    int n = PlayerPrefs.GetInt(NearCount, 0) + 1; PlayerPrefs.SetInt(NearCount, n);
                    if (n % 3 == 1)
                        flow.StartCoroutine(Card(flow, "كان ناقصك " + UIKit.Num(need - result) + " بس!",
                            "كفرات أعرض أو مكينة أقوى تعطيك هالفرق .. شوف التطوير بالكراج", "الكراج", () => { closeResults?.Invoke(); flow.ShowGarage(); }, null, 1.6f));
                }
            }
        }

        /// The repair lift wants more cash than you have.
        public static void ShortOfCash(GameFlow flow, long need)
        {
            if (flow == null || PreviewHooks.Active) return;
            flow.StartCoroutine(Card(flow, "ناقصك " + UIKit.Dig(need - Wallet.Cash) + " كاش",
                "اللؤلؤ يتحوّل كاش بالمتجر .. أو العب مرحلة وارجع", "المتجر", () => { flow.ShowGarage(); GarageScreen.Current?.OpenShop(); }, null, 0.1f));
        }

        public static bool StarterLive => !Customs.StarterOwned && long.TryParse(PlayerPrefs.GetString(StarterUntil, "0"), out long u) && u > Now;

        static bool HigherIsBetter(Career.EventDef ev) =>
            ev.kind != Career.Kind.Escape && ev.kind != Career.Kind.Delivery && ev.kind != Career.Kind.Run && ev.kind != Career.Kind.Finale && ev.kind != Career.Kind.Activity;

        static bool open;

        /// A small card over everything: a title, a line, the one thing to do, and لاحقاً.
        static IEnumerator Card(GameFlow flow, string title, string body, string action, Action act, Action closeResults, float delay, bool menuOnly = false)
        {
            if (open) yield break;
            open = true;
            yield return new WaitForSecondsRealtime(delay);
            // never over the road: a menu-only offer waits until you're off the street (title, garage)
            while (menuOnly && UnityEngine.Object.FindAnyObjectByType<DriveHUD>() != null) yield return new WaitForSecondsRealtime(0.5f);
            if (PreviewHooks.Active) { open = false; yield break; }
            bool done = false;
            var c = UIKit.MakeCanvas("DK_Offer", 80);
            var dim = UIKit.Img(c.transform, "Dim", null, new Color(0f, 0f, 0f, 0.45f), true); UIKit.Stretch(dim.rectTransform);
            var safe = UIKit.SafeArea(c.transform);
            var p = UIKit.Panel(safe, "Card", new Color(0.035f, 0.05f, 0.09f, 0.97f), "hud/panel_sharp");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 520f));
            UIKit.Outline(p.transform, UIKit.Gold, "hud/panel_sharp_outline");
            var t = UIKit.Label(p.transform, "T", title, 56, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1000f, 80f));
            UIKit.Fit(t, 40, 56);
            var b = UIKit.Label(p.transform, "B", "", 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Arabic);
            b.text = UIKit.ArWrap(body, 44);
            UIKit.Place(b.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1000f, 170f));
            var go = UIKit.Button(p.transform, "Go", UIKit.Gold, () => { done = true; act?.Invoke(); }, "hud/panel_sharp");
            UIKit.Place((RectTransform)go.transform, new Vector2(0.5f, 0f), new Vector2(170f, 40f), new Vector2(460f, 110f));
            var gt = UIKit.Label(go.transform, "T", action, 44, new Color(0.12f, 0.08f, 0.03f), TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(gt.rectTransform);
            UIKit.Fit(gt, 32, 44);
            var later = UIKit.Button(p.transform, "Later", new Color(1f, 1f, 1f, 0.1f), () => done = true, "hud/panel_sharp");
            UIKit.Place((RectTransform)later.transform, new Vector2(0.5f, 0f), new Vector2(-260f, 40f), new Vector2(300f, 110f));
            var lt = UIKit.Label(later.transform, "T", "لاحقاً", 42, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(lt.rectTransform);
            // a menu-only card never floats over the road: if driving starts, it closes
            while (!done && !(menuOnly && UnityEngine.Object.FindAnyObjectByType<DriveHUD>() != null)) yield return null;
            Sfx.Play("ui_click");
            UnityEngine.Object.Destroy(c.gameObject);
            open = false;
        }
    }
}

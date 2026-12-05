using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The store's other two pages: العروض (season pass, monthly pearl card, cash doubler, pearls for cash) and
    /// الموسم (the season track, 40 levels, free and pass rewards). Tabs on top switch between اللؤلؤ, العروض, الموسم.
    public partial class ShopScreen
    {
        int seasonPage = -1;
        public void ShowOffers() => Show(View.Offers);
        public void ShowSeason() => Show(View.SeasonPass);
        const int PerPage = 5;
        static readonly Color CardBg = new Color(0.02f, 0.04f, 0.08f, 1f), Dim = new Color(1f, 1f, 1f, 0.75f), DarkTxt = new Color(0.12f, 0.08f, 0.03f);

        /// Tab pills along the top of the store pages.
        void Tabs(View on)
        {
            (string ar, View v)[] tabs = { ("اللؤلؤ", View.Packs), ("العروض", View.Offers), ("الموسم", View.SeasonPass) };
            for (int i = 0; i < tabs.Length; i++)
            {
                var t = tabs[i];
                bool sel = t.v == on;
                var b = UIKit.Button(body, "Tab" + i, sel ? UIKit.Gold : UIKit.InkSoft, () => { Sfx.Play("ui_click"); Show(t.v); }, "hud/pill");
                UIKit.Place((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(-i * 236f, 0f), new Vector2(222f, 72f));
                if (!sel) UIKit.Outline(b.transform, new Color(1, 1, 1, 0.25f), "hud/pill");
                var l = UIKit.Label(b.transform, "T", t.ar, 38, sel ? DarkTxt : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Stretch(l.rectTransform);
                if (t.v == View.SeasonPass && HasUnclaimed())
                {
                    var dot = UIKit.Img(b.transform, "Dot", UIKit.S("hud/circle_mask"), new Color(0.95f, 0.2f, 0.15f));
                    UIKit.Place(dot.rectTransform, new Vector2(0f, 1f), new Vector2(6f, -4f), new Vector2(24f, 24f));
                }
            }
        }

        static bool HasUnclaimed()
        {
            for (int l = 1; l <= Season.Level; l++) if (Season.CanClaim(l, false) || Season.CanClaim(l, true)) return true;
            return false;
        }

        Text L(RectTransform p, string txt, int size, Color c, TextAnchor a, Vector2 anchor, Vector2 pos, Vector2 sizeDelta, Font f = null, bool ar = true)
        {
            var t = UIKit.Label(p, "T", txt, size, c, a, f ?? UIKit.Black, ar);
            UIKit.Place(t.rectTransform, anchor, pos, sizeDelta);
            UIKit.Fit(t, Mathf.Min(20, size), size);   // one line, shrunk to its box so it never spills out
            return t;
        }

        Image Pill(RectTransform p, string txt, Color bg, Color fg, Vector2 anchor, Vector2 pos, Vector2 size, System.Action onTap, bool ar = true)
        {
            Image img;
            if (onTap != null) { var b = UIKit.Button(p, "Btn", bg, () => onTap(), "hud/pill"); img = b.GetComponent<Image>(); }
            else { img = UIKit.Panel(p, "Pill", bg, "hud/pill"); img.raycastTarget = false; }
            UIKit.Place(img.rectTransform, anchor, pos, size);
            var t = UIKit.Label(img.transform, "T", txt, 36, fg, TextAnchor.MiddleCenter, UIKit.Black, ar);
            UIKit.Stretch(t.rectTransform, 10f, 10f, 0f, 0f);
            UIKit.Fit(t, 22, 36);
            return img;
        }

        // ================================================================================================ العروض
        void BuildOffers()
        {
            Tabs(View.Offers);
            float cw = (W - 40f - 14f) / 2f;

            // ---- season pass (right)
            {
                var c = UIKit.Button(body, "Season", CardBg, () => { Sfx.Play("ui_click"); Show(View.SeasonPass); }, "hud/panel_sharp");
                var rt = (RectTransform)c.transform;
                UIKit.Place(rt, new Vector2(1f, 1f), new Vector2(0f, -86f), new Vector2(cw, 330f));
                UIKit.Outline(c.transform, UIKit.Gold, "hud/panel_sharp_outline");
                L(rt, "جواز الموسم " + UIKit.Num(Season.Number), 46, UIKit.Gold, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -10f), new Vector2(cw - 40f, 64f), UIKit.Display);
                L(rt, UIKit.Num(Season.Levels) + " مستوى .. جائزة مع كل مستوى", 32, UIKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -78f), new Vector2(cw - 40f, 48f));
                L(rt, "يرجّع لك " + UIKit.Num(Season.PassPearlsTotal) + " لؤلؤة", 32, UIKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -126f), new Vector2(cw - 40f, 48f));
                L(rt, "باقي " + UIKit.Num(Season.DaysLeft) + " يوم على نهاية الموسم", 30, Dim, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -174f), new Vector2(cw - 40f, 46f));
                if (Season.HasPass) Pill(rt, "عندك الجواز .. افتح الموسم", new Color(0.2f, 0.5f, 0.28f), Color.white, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(cw - 40f, 76f), null);
                else Pill(rt, IapStore.Price(IapStore.SeasonPass, IapStore.SeasonPassFallback), UIKit.Gold, DarkTxt, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(cw - 40f, 76f), BuySeasonPass, false);
            }

            // ---- monthly pearl card (left): Apple wants the price, the length and the renewal terms on this screen
            {
                var p = UIKit.Panel(body, "Card", CardBg, "hud/panel_sharp");
                var rt = p.rectTransform;
                UIKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, -86f), new Vector2(cw, 330f));
                UIKit.Outline(p.transform, new Color(0.85f, 0.9f, 1f, 0.6f), "hud/panel_sharp_outline");
                L(rt, "بطاقة اللؤلؤ الشهرية", 44, new Color(0.88f, 0.93f, 1f), TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -10f), new Vector2(cw - 40f, 64f), UIKit.Display);
                L(rt, UIKit.Num(Perks.CardNow) + " لؤلؤة فوراً + " + UIKit.Num(Perks.CardDaily) + " كل يوم", 32, UIKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -78f), new Vector2(cw - 40f, 48f));
                L(rt, "وكل كاش تكسبه يزيد ربع", 32, UIKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -126f), new Vector2(cw - 40f, 48f));
                if (Perks.CardActive)
                {
                    L(rt, "شغّالة .. باقي " + UIKit.Num(Perks.CardDaysLeft) + " يوم", 30, new Color(0.5f, 0.9f, 0.55f), TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -174f), new Vector2(cw - 40f, 46f));
                    if (Perks.CardClaimedToday) Pill(rt, "استلمت لؤلؤ اليوم", UIKit.InkSoft, Dim, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(cw - 40f, 76f), null);
                    else Pill(rt, "استلم " + UIKit.Num(Perks.CardDaily) + " لؤلؤة اليوم", UIKit.Gold, DarkTxt, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(cw - 40f, 76f), ClaimCard);
                }
                else
                {
                    // two short lines: one long shaped line would shrink too small to read
                    L(rt, "اشتراك شهري يتجدد تلقائياً بنفس السعر", 26, Dim, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -170f), new Vector2(cw - 40f, 34f));
                    L(rt, "ألغه من إعدادات حسابك قبل التجديد بيوم", 26, Dim, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-20f, -204f), new Vector2(cw - 40f, 34f));
                    Pill(rt, IapStore.Price(IapStore.Card, IapStore.CardFallback) + " / شهرياً", UIKit.Gold, DarkTxt, new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(cw - 40f, 76f), BuyCard);
                }
            }

            // ---- cash doubler
            {
                var p = UIKit.Panel(body, "Doubler", CardBg, "hud/panel_sharp");
                var rt = p.rectTransform;
                UIKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(W - 40f, 118f));
                L(rt, "مضاعف الكاش", 44, UIKit.Gold, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-20f, 18f), new Vector2(520f, 60f), UIKit.Display);
                L(rt, "كل كاش تكسبه من اللعب دبل .. للأبد", 30, UIKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-20f, -30f), new Vector2(620f, 46f));
                if (Perks.Doubler) Pill(rt, "عندك المضاعف", new Color(0.2f, 0.5f, 0.28f), Color.white, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(330f, 76f), null);
                else Pill(rt, IapStore.Price(IapStore.Doubler, IapStore.DoublerFallback), UIKit.Gold, DarkTxt, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(330f, 76f), BuyDoubler, false);
            }

            // ---- pearls for cash
            {
                L(body, "بدّل لؤلؤ بكاش", 40, UIKit.Cream, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-8f, -566f), new Vector2(400f, 56f), UIKit.Display);
                float bw = (W - 40f - 28f) / 3f;
                for (int i = 0; i < Perks.Swaps.Length; i++)
                {
                    int k = i;
                    var s = Perks.Swaps[i];
                    bool can = Customs.Pearls >= s.pearls;
                    var b = UIKit.Button(body, "Swap" + i, can ? new Color(0.13f, 0.2f, 0.32f) : new Color(0.08f, 0.1f, 0.14f), () => DoSwap(k), "hud/panel_sharp");
                    var rt = (RectTransform)b.transform;
                    UIKit.Place(rt, new Vector2(1f, 1f), new Vector2(-i * (bw + 14f), -628f), new Vector2(bw, 96f));
                    L(rt, UIKit.Num(s.pearls) + " لؤلؤة", 30, PearlCol, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(bw - 20f, 42f));
                    L(rt, "+" + UIKit.Dig(s.cash) + " كاش", 34, can ? UIKit.Gold : Dim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(bw - 20f, 46f));
                }
            }

            Footer();
            var ms = UIKit.Button(body, "Manage", UIKit.InkSoft, () => Application.OpenURL(IapStore.ManageSubscriptions), "hud/pill");
            UIKit.Place((RectTransform)ms.transform, new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(300f, 72f));
            UIKit.Outline(ms.transform, new Color(1, 1, 1, 0.25f), "hud/pill");
            var mt = UIKit.Label(ms.transform, "T", "إدارة الاشتراك", 34, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(mt.rectTransform);
        }

        void BuySeasonPass() => Purchase(IapStore.SeasonPass, () => Show(View.SeasonPass));
        void BuyCard() => Purchase(IapStore.Card, () => Show(View.Offers));
        void BuyDoubler() => Purchase(IapStore.Doubler, () => Show(View.Offers));

        void Purchase(string id, System.Action after)
        {
            Sfx.Play("ui_click");
            IapStore.Buy(id, (ok, msg) =>
            {
                if (!string.IsNullOrEmpty(msg)) flow.Toast(msg);
                if (ok) { Sfx.Play("ui_reward"); after?.Invoke(); }
                Refresh();
            });
        }

        void ClaimCard()
        {
            if (Perks.ClaimCardDaily()) { Sfx.Play("ui_reward"); flow.Toast("وصلتك " + UIKit.Num(Perks.CardDaily) + " لؤلؤة"); }
            Show(View.Offers);
        }

        void DoSwap(int i)
        {
            var s = Perks.Swaps[i];
            if (!Perks.Swap(i)) { Sfx.Play("ui_click"); flow.Toast("لؤلؤك ما يكفي .. اشحن من صفحة اللؤلؤ"); return; }
            Sfx.Play("ui_reward");
            flow.Toast("+" + UIKit.Dig(s.cash) + " كاش");
            Show(View.Offers);
        }

        // ================================================================================================ الموسم
        void BuildSeason()
        {
            Tabs(View.SeasonPass);
            int lvl = Season.Level;
            if (seasonPage < 0) seasonPage = Mathf.Clamp((Mathf.Max(1, lvl) - 1) / PerPage, 0, (Season.Levels - 1) / PerPage);

            // header: season, days left, level bar, claim all
            L(body, "موسم " + UIKit.Num(Season.Number) + "   •   باقي " + UIKit.Num(Season.DaysLeft) + " يوم", 34, Dim, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-8f, -86f), new Vector2(600f, 50f));
            L(body, "المستوى " + UIKit.Num(lvl) + " / " + UIKit.Num(Season.Levels), 46, UIKit.Gold, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-8f, -140f), new Vector2(420f, 62f), UIKit.Display);
            var bar = UIKit.Panel(body, "Bar", new Color(1f, 1f, 1f, 0.12f), "hud/pill");
            UIKit.Place(bar.rectTransform, new Vector2(1f, 1f), new Vector2(-440f, -154f), new Vector2(420f, 34f));
            var fill = UIKit.Panel(bar.transform, "Fill", UIKit.Gold, "hud/pill");
            fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, Season.LevelProgress), 1f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            L(body, "كل ١٠ كاش تكسبها = نقطة للموسم", 28, Dim, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-440f, -196f), new Vector2(420f, 40f));
            if (HasUnclaimed()) Pill(body, "استلم الكل", UIKit.Gold, DarkTxt, new Vector2(0f, 1f), new Vector2(0f, -100f), new Vector2(260f, 76f), () =>
            {
                int n = Season.ClaimAll();
                if (n > 0) { Sfx.Play("ui_reward"); flow.Toast("استلمت " + UIKit.Num(n) + " جائزة"); }
                Show(View.SeasonPass);
            });

            // the track: a page of levels; pass rewards on top, free below
            float top = 250f, arrow = 70f, gap = 10f;
            float cw = (W - 40f - arrow * 2f - gap * (PerPage + 1)) / PerPage, ch = 180f;
            L(body, "الجواز", 32, UIKit.Gold, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(-8f, -top + 6f), new Vector2(200f, 40f));
            for (int k = 0; k < PerPage; k++)
            {
                int l = seasonPage * PerPage + k + 1;
                if (l > Season.Levels) break;
                float x = -(arrow + gap + k * (cw + gap));
                LevelCell(l, true, new Vector2(x, -top - 40f), new Vector2(cw, ch));
                LevelCell(l, false, new Vector2(x, -top - ch - 84f), new Vector2(cw, ch));
                L(body, UIKit.Num(l), 30, l <= lvl ? UIKit.Gold : Dim, TextAnchor.MiddleCenter, new Vector2(1f, 1f), new Vector2(x, -top - ch - 42f), new Vector2(cw, 40f), UIKit.Digital, false);
            }
            int pages = (Season.Levels - 1) / PerPage + 1;
            if (seasonPage > 0) Pill(body, "›", UIKit.InkSoft, UIKit.Cream, new Vector2(1f, 1f), new Vector2(0f, -top - 40f - ch + 40f), new Vector2(arrow, 120f), () => { seasonPage--; Show(View.SeasonPass); }, false);
            if (seasonPage < pages - 1) Pill(body, "‹", UIKit.InkSoft, UIKit.Cream, new Vector2(0f, 1f), new Vector2(0f, -top - 40f - ch + 40f), new Vector2(arrow, 120f), () => { seasonPage++; Show(View.SeasonPass); }, false);

            if (!Season.HasPass)
                Pill(body, "افتح الجواز  " + IapStore.Price(IapStore.SeasonPass, IapStore.SeasonPassFallback), UIKit.Gold, DarkTxt, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(560f, 84f), BuySeasonPass);
        }

        void LevelCell(int l, bool pass, Vector2 pos, Vector2 size)
        {
            var r = pass ? Season.Pass(l) : Season.Free(l);
            bool claimed = Season.Claimed(l, pass), can = Season.CanClaim(l, pass), reached = l <= Season.Level;
            bool locked = pass && !Season.HasPass;
            Color bg = claimed ? new Color(0.1f, 0.22f, 0.13f) : can ? new Color(0.3f, 0.22f, 0.05f) : CardBg;
            var b = UIKit.Button(body, "L" + l + (pass ? "p" : "f"), bg, () =>
            {
                if (Season.Claim(l, pass)) { Sfx.Play("ui_reward"); flow.Toast("+" + UIKit.Dig(r.cash) + " كاش" + (r.pearls > 0 ? "  +" + UIKit.Num(r.pearls) + " لؤلؤة" : "")); }
                else Sfx.Play("ui_click");
                Show(View.SeasonPass);
            }, "hud/panel_sharp");
            var rt = (RectTransform)b.transform;
            UIKit.Place(rt, new Vector2(1f, 1f), pos, size);
            UIKit.Outline(b.transform, can ? UIKit.Gold : new Color(1f, 1f, 1f, pass ? 0.28f : 0.14f), "hud/panel_sharp_outline");
            // pearls (icon + number on one line), then cash, then the state along the bottom
            float y = -12f;
            if (r.pearls > 0)
            {
                var pe = UIKit.Img(rt, "P", UIKit.S("hud/circle_mask"), PearlCol); pe.raycastTarget = false;
                UIKit.Place(pe.rectTransform, new Vector2(0.5f, 1f), new Vector2(36f, y - 4f), new Vector2(28f, 28f));
                L(rt, UIKit.Num(r.pearls), 30, PearlCol, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(-14f, y), new Vector2(size.x - 70f, 36f), UIKit.Digital, false);
                y -= 42f;
            }
            else y -= 24f;
            L(rt, UIKit.Dig(r.cash), 30, UIKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(size.x - 10f, 36f), UIKit.Digital, false);
            L(rt, "كاش", 26, Dim, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, y - 36f), new Vector2(size.x - 10f, 32f));
            string state = claimed ? "✓" : locked ? "مقفول" : can ? "استلم" : reached ? "" : "";
            if (state.Length > 0)
                L(rt, state, 28, claimed ? new Color(0.5f, 0.9f, 0.55f) : locked ? Dim : UIKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(size.x - 10f, 36f), null, state != "✓");
        }
    }
}

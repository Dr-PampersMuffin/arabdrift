using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The campaign map: three chapter tabs, twelve stage cards each (number, title, place, verb, stars, a lock until
    /// the stage before is cleared). Tap a card to play it.
    public static class StageSelect
    {
        public static int Chapter = 0;   // 0: the chapter you are on

        public static RectTransform Build(GameFlow flow)
        {
            var c = UIKit.MakeCanvas("DK_StageSelect", 30);
            var bg = UIKit.Cover(c.transform, "Bg", Resources.Load<Texture2D>("DriftKuwait/UI/title_bg"));
            UIKit.Stretch(bg.rectTransform);
            bg.color = new Color(0.55f, 0.55f, 0.6f);
            var shade = UIKit.Img(c.transform, "Shade", null, new Color(0.03f, 0.04f, 0.07f, 0.72f));
            UIKit.Stretch(shade.rectTransform);
            var safe = UIKit.SafeArea(c.transform);
            int cur = Chapter > 0 ? Chapter : 4;   // Sarab first: the new world opens on its own tab

            var title = UIKit.Label(safe, "Title", "تقحيص: الجزيرة العربية", 64, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Display);
            UIKit.Place(title.rectTransform, new Vector2(1f, 1f), new Vector2(-60f, -40f), new Vector2(1100f, 90f));
            var stars = UIKit.Label(safe, "Stars", "النجوم " + UIKit.Num(Campaign.TotalStars) + " / " + UIKit.Num(Campaign.Stages.Count * 3), 38, UIKit.Cream, TextAnchor.MiddleLeft, UIKit.Black);
            UIKit.Place(stars.rectTransform, new Vector2(0f, 1f), new Vector2(300f, -52f), new Vector2(600f, 60f));

            var back = UIKit.Button(safe, "Back", UIKit.Ink, () => flow.ShowTitle(), "hud/pill");
            UIKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(220f, 80f));
            var bt = UIKit.Label(back.transform, "T", "رجوع", 38, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(bt.rectTransform);

            // chapter tabs
            for (int ch = 1; ch <= 4; ch++)
            {
                int chapter = ch;
                bool open = Campaign.Unlocked((ch - 1) * 12 + 1);
                var tab = UIKit.Button(safe, "Tab" + ch, ch == cur ? UIKit.Gold : UIKit.Ink, () => { if (open) { Chapter = chapter; flow.ShowStages(); } else flow.Toast("خلّص الفصل اللي قبله"); }, "hud/panel_sharp");
                UIKit.Place((RectTransform)tab.transform, new Vector2(1f, 1f), new Vector2(-60f - (ch - 1) * 470f, -150f), new Vector2(450f, 86f));
                var tl = UIKit.Label(tab.transform, "T", Campaign.ChapterAr(ch), 36, ch == cur ? UIKit.Navy : (open ? UIKit.Cream : new Color(1, 1, 1, 0.4f)), TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Stretch(tl.rectTransform, 12, 12, 0, 0);
                UIKit.Fit(tl, 28, 36);
            }

            // the twelve stages of the chapter, 4 x 3, right to left
            var grid = UIKit.Rect(safe, "Grid");
            UIKit.Place(grid, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(2160f, 760f));
            for (int i = 0; i < 12; i++)
            {
                int n = (cur - 1) * 12 + i + 1;
                var st = Campaign.Get(n);
                if (st == null) continue;
                bool open = Campaign.Unlocked(n);
                int got = Campaign.StarsOf(n);
                int col = i % 4, row = i / 4;
                var card = UIKit.Button(grid, "Stage" + n, open ? new Color(0.04f, 0.07f, 0.12f, 0.94f) : new Color(0.06f, 0.06f, 0.07f, 0.85f),
                    () => { if (open) flow.StartStage(n); else flow.Toast("خلّص المرحلة اللي قبلها"); }, "hud/panel_sharp");
                var rt = (RectTransform)card.transform;
                UIKit.Place(rt, new Vector2(1f, 1f), new Vector2(-col * 540f, -row * 255f), new Vector2(520f, 240f));
                if (n == Campaign.Current && open) UIKit.Outline(card.transform, UIKit.Gold, "hud/panel_sharp_outline");
                var num = UIKit.Label(card.transform, "N", UIKit.Num(n), 64, open ? UIKit.Gold : new Color(1, 1, 1, 0.3f), TextAnchor.MiddleCenter, UIKit.Display);
                UIKit.Place(num.rectTransform, new Vector2(1f, 1f), new Vector2(-14f, -8f), new Vector2(110f, 90f));
                var t1 = UIKit.Label(card.transform, "T", st.titleAr, 42, open ? UIKit.Cream : new Color(1, 1, 1, 0.45f), TextAnchor.MiddleRight, UIKit.Black);
                UIKit.Place(t1.rectTransform, new Vector2(1f, 1f), new Vector2(-130f, -22f), new Vector2(370f, 60f));
                UIKit.Fit(t1, 30, 42);
                var t2 = UIKit.Label(card.transform, "P", st.placeAr + "  ·  " + st.verbAr, 30, new Color(1, 1, 1, open ? 0.75f : 0.35f), TextAnchor.MiddleRight, UIKit.Arabic);
                UIKit.Place(t2.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -100f), new Vector2(480f, 50f));
                UIKit.Fit(t2, 28, 32);
                var carName = UIKit.Label(card.transform, "C", st.car == null ? "سيارتك" : CarCatalog.Get(st.car).nameAr, 30, new Color(0.6f, 0.85f, 0.88f, open ? 1f : 0.4f), TextAnchor.MiddleRight, UIKit.Arabic);
                UIKit.Place(carName.rectTransform, new Vector2(1f, 0f), new Vector2(-24f, 18f), new Vector2(260f, 46f));
                if (!open)
                {
                    var lk = UIKit.Img(card.transform, "Lock", UIKit.S("hud/ic_lock"), new Color(1, 1, 1, 0.8f));
                    UIKit.Place(lk.rectTransform, new Vector2(0f, 0f), new Vector2(26f, 24f), new Vector2(50f, 50f));
                }
                else
                    for (int s = 0; s < 3; s++)
                    {
                        var si = UIKit.Img(card.transform, "Star" + s, UIKit.S("hud/ic_star_big"), s < got ? UIKit.Gold : new Color(1, 1, 1, 0.18f));
                        UIKit.Place(si.rectTransform, new Vector2(0f, 0f), new Vector2(22f + s * 58f, 22f), new Vector2(50f, 50f));
                    }
            }
            Sfx.Music("mus_menu");
            return (RectTransform)c.transform;
        }
    }

    /// The card before a stage: where, what you do, which car, and يلّا.
    public static class StageCard
    {
        public static void Show(Campaign.Stage st, System.Action go)
        {
            var c = UIKit.MakeCanvas("DK_StageCard", 80);
            var shade = UIKit.Img(c.transform, "Shade", null, new Color(0.02f, 0.03f, 0.05f, 0.78f), true);
            UIKit.Stretch(shade.rectTransform);
            var safe = UIKit.SafeArea(c.transform);
            var p = UIKit.Panel(safe, "Card", UIKit.Ink, "hud/panel_sharp");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1500f, 700f));
            UIKit.Outline(p.transform, new Color(0.97f, 0.72f, 0.16f, 0.5f), "hud/panel_sharp_outline");
            var ch = UIKit.Label(p.transform, "Ch", Campaign.ChapterAr(st.chapter) + "  ·  المرحلة " + UIKit.Num(st.n), 32, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleRight, UIKit.Arabic);
            UIKit.Place(ch.rectTransform, new Vector2(1f, 1f), new Vector2(-50f, -40f), new Vector2(1400f, 50f));
            var t = UIKit.Label(p.transform, "T", st.titleAr, 76, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Display);
            UIKit.Place(t.rectTransform, new Vector2(1f, 1f), new Vector2(-50f, -110f), new Vector2(1400f, 100f));
            var v = UIKit.Label(p.transform, "V", st.placeAr + "  ·  " + st.verbAr + "  ·  " + (st.car == null ? "سيارتك" : CarCatalog.Get(st.car).nameAr), 38, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(v.rectTransform, new Vector2(1f, 1f), new Vector2(-50f, -190f), new Vector2(1400f, 60f));
            UIKit.Fit(v, 30, 38);
            var how = UIKit.Label(p.transform, "How", UIKit.ArWrap(st.howAr, 60), 38, new Color(0.97f, 0.93f, 0.85f, 0.92f), TextAnchor.UpperRight, UIKit.Arabic, false);
            how.lineSpacing = 1.2f;
            UIKit.Place(how.rectTransform, new Vector2(1f, 1f), new Vector2(-50f, -270f), new Vector2(1400f, 280f));
            var b = UIKit.Button(p.transform, "Go", UIKit.Gold, () => { Object.Destroy(c.gameObject); go?.Invoke(); }, "hud/panel_sharp");
            UIKit.Place((RectTransform)b.transform, new Vector2(0f, 0f), new Vector2(50f, 40f), new Vector2(340f, 110f));
            var bl = UIKit.Label(b.transform, "T", "يلّا", 60, UIKit.Navy, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(bl.rectTransform);
        }
    }

    /// After a stage: won or lost, the stars, the purse, why it went wrong, and retry / next / the map.
    public static class StageResults
    {
        public static void Show(StageRunner r, bool won, int stars, long reward, string why)
        {
            var flow = r.flow; int n = r.def.n;
            var c = UIKit.MakeCanvas("DK_StageResults", 85);
            var shade = UIKit.Img(c.transform, "Shade", null, new Color(0.02f, 0.03f, 0.05f, 0.7f), true);
            UIKit.Stretch(shade.rectTransform);
            var safe = UIKit.SafeArea(c.transform);
            var p = UIKit.Panel(safe, "Card", UIKit.Ink, "hud/panel_sharp");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1400f, 640f));
            UIKit.Outline(p.transform, won ? new Color(0.97f, 0.72f, 0.16f, 0.6f) : new Color(1f, 0.45f, 0.35f, 0.5f), "hud/panel_sharp_outline");
            var t = UIKit.Label(p.transform, "T", won ? "خلصت المرحلة!" : "ما خلصت", 80, won ? UIKit.Gold : new Color(1f, 0.55f, 0.45f), TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(1300f, 110f));
            var s = UIKit.Label(p.transform, "S", r.def.titleAr + "  ·  " + r.def.placeAr, 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1300f, 60f));
            if (won)
            {
                for (int i = 0; i < 3; i++)
                {
                    var si = UIKit.Img(p.transform, "Star" + i, UIKit.S("hud/ic_star_big"), i < stars ? UIKit.Gold : new Color(1, 1, 1, 0.18f));
                    UIKit.Place(si.rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 1) * 140f, -290f), new Vector2(120f, 120f));
                }
                var rw = UIKit.Label(p.transform, "R", "+" + UIKit.Num(reward) + " د.ك", 48, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Place(rw.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -400f), new Vector2(800f, 70f));
                Sfx.Play("Q8/U08_level_up", 0.8f);
            }
            else
            {
                var w = UIKit.Label(p.transform, "W", why ?? "حاول مرة ثانية", 44, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Place(w.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(1300f, 80f));
                UIKit.Fit(w, 30, 44);
                Sfx.Play("Q8/U05_objective_failed", 0.8f);
            }
            void Btn(string ar, Vector2 anchor, Vector2 pos, bool primary, System.Action act)
            {
                var b = UIKit.Button(p.transform, "B_" + ar, primary ? UIKit.Gold : new Color(0.08f, 0.12f, 0.18f, 0.95f), () => { Object.Destroy(c.gameObject); act(); }, "hud/panel_sharp");
                UIKit.Place((RectTransform)b.transform, anchor, pos, new Vector2(380f, 110f));
                var l = UIKit.Label(b.transform, "T", ar, 46, primary ? UIKit.Navy : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Stretch(l.rectTransform);
                UIKit.Fit(l, 30, 46);
            }
            Btn("إعادة", new Vector2(1f, 0f), new Vector2(-50f, 40f), !won, () => flow.StartStage(n));
            Btn("الخريطة", new Vector2(0.5f, 0f), new Vector2(0f, 40f), false, () => flow.ShowStages());
            if (won && Campaign.Get(n + 1) != null) Btn("التالي", new Vector2(0f, 0f), new Vector2(50f, 40f), true, () => flow.StartStage(n + 1));
            else if (won) Btn("الكراج", new Vector2(0f, 0f), new Vector2(50f, 40f), false, () => flow.ShowGarage());
        }
    }

    /// The credits after the ending, over the ending music.
    public static class Credits
    {
        public static void Roll(System.Action done)
        {
            var c = UIKit.MakeCanvas("DK_Credits", 96);
            var bg = UIKit.Img(c.transform, "Bg", null, Color.black, true);
            UIKit.Stretch(bg.rectTransform);
            var host = c.gameObject.AddComponent<CreditsRoll>();
            host.done = done;
            var col = UIKit.Rect(c.transform, "Col");
            UIKit.Place(col, new Vector2(0.5f, 0f), new Vector2(0f, -200f), new Vector2(1600f, 10f));
            host.col = col;
            string[] lines =
            {
                "تقحيص: الجزيرة العربية", "",
                "فكرة وإنتاج", "Dr Z · Embur", "",
                "المراحل والخرائط", "Dr Z", "",
                "الموسيقى والأصوات", "Dr Z", "",
                "مواد الأرض والسماء", "Poly Haven (CC0)", "",
                "كل الأسماء والأماكن والسيارات بالقصة خيالية", "",
                "شكراً لأنك لعبت",
            };
            for (int i = 0; i < lines.Length; i++)
            {
                bool head = i == 0 || (i > 0 && lines[i - 1] == "" && i + 1 < lines.Length && lines[i + 1] != "");
                var l = UIKit.Label(col, "L" + i, lines[i], head ? 52 : 40, head ? UIKit.Gold : UIKit.Cream, TextAnchor.MiddleCenter, head ? UIKit.Display : UIKit.Arabic, true);
                UIKit.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -i * 74f), new Vector2(1600f, 70f));
            }
            var skip = UIKit.Button(c.transform, "Skip", UIKit.Ink, () => host.Finish(), "hud/pill");
            UIKit.Place((RectTransform)skip.transform, new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(170f, 64f));
            var st = UIKit.Label(skip.transform, "T", "تخطّي", 28, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(st.rectTransform);
        }
    }

    public class CreditsRoll : MonoBehaviour
    {
        public RectTransform col;
        public System.Action done;
        float t;
        void Update()
        {
            t += Time.unscaledDeltaTime;
            col.anchoredPosition = new Vector2(0f, -200f + t * 90f);
            if (t > 22f) Finish();
        }
        public void Finish()
        {
            var d = done; done = null;
            Destroy(gameObject);
            d?.Invoke();
        }
    }
}

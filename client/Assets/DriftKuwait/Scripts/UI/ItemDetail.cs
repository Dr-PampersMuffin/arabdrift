using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Full-screen detail for an upgrade or a shop item: the garage panels slide away, the turntable camera flies in
    /// to the part (the wheel for rims and tyres, the bonnet for the engine and turbo, the tail for wings and exhausts),
    /// and a big card shows what it is, what it does, before and after, the price and the button. Back returns to the list.
    public class ItemDetail : MonoBehaviour
    {
        public struct Stat
        {
            public string ar; public float before, after, max; public string unit;
            public Stat(string ar, float before, float after, float max, string unit = "") { this.ar = ar; this.before = before; this.after = after; this.max = max; this.unit = unit; }
        }

        public static ItemDetail Current { get; private set; }

        Showroom room; GameObject[] hidden; CanvasGroup group; RectTransform card; float t; Action onClose;

        public static ItemDetail Open(Showroom room, string focus, string kicker, string title, string desc, Stat[] stats,
                                      string price, bool pearls, string action, bool canAct, Action act, GameObject[] hide, Action onClose = null, Texture2D art = null)
        {
            if (Current != null) Current.Close();
            var canvas = UIKit.MakeCanvas("DK_ItemDetail", 40);
            var d = canvas.gameObject.AddComponent<ItemDetail>();
            Current = d;
            d.room = room; d.hidden = hide; d.onClose = onClose;
            if (hide != null) foreach (var g in hide) if (g != null) g.SetActive(false);
            if (room != null) room.Focus(focus);
            d.group = canvas.gameObject.AddComponent<CanvasGroup>(); d.group.alpha = 0f;
            var root = canvas.transform;

            // a dark wash on the right so the card reads over the workshop photo; the car stays bright on the left
            var wash = UIKit.Img(root, "Wash", UIKit.S("hud/grad_v"), new Color(0f, 0f, 0f, 0.75f));
            wash.rectTransform.anchorMin = new Vector2(0.52f, 0f); wash.rectTransform.anchorMax = Vector2.one;
            wash.rectTransform.offsetMin = wash.rectTransform.offsetMax = Vector2.zero;
            wash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            wash.rectTransform.localScale = new Vector3(2.2f, 1f, 1f);
            wash.raycastTarget = false;
            var safe = UIKit.SafeArea(root);

            // back
            var back = UIKit.Button(safe, "Back", UIKit.Ink, d.Close, "hud/panel_sharp");
            UIKit.Place((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(34f, -34f), new Vector2(230f, 96f));
            var bl = UIKit.Label(back.transform, "T", "رجوع", 44, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(bl.rectTransform);

            // optional artwork (high-resolution part art) over the left half
            if (art != null)
            {
                var ri = new GameObject("Art", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                ri.transform.SetParent(safe, false); ri.texture = art; ri.raycastTarget = false;
                float a = art.width / (float)art.height;
                UIKit.Place(ri.rectTransform, new Vector2(0.27f, 0.5f), new Vector2(0f, -20f), new Vector2(880f, 880f / a));
            }

            // the card
            var p = UIKit.Panel(safe, "Card", new Color(0.03f, 0.05f, 0.09f, 0.94f));
            d.card = p.rectTransform;
            UIKit.Place(d.card, new Vector2(1f, 0.5f), new Vector2(-34f, 0f), new Vector2(1000f, 960f));
            UIKit.Outline(p.transform, new Color(1f, 1f, 1f, 0.14f));
            var tr = p.transform;
            UIKit.Stripe(tr, new Vector2(1f, 1f), new Vector2(-40f, -20f), 260f, 6f, true);
            var k = UIKit.Label(tr, "Kicker", kicker, 40, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(k.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -34f), new Vector2(920f, 60f));
            var tt = UIKit.Label(tr, "Title", title, 92, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Display);
            UIKit.Place(tt.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -96f), new Vector2(920f, 120f));
            UIKit.Fit(tt, 56, 92);
            var ds = UIKit.Label(tr, "Desc", "", 40, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperRight, UIKit.Arabic, false);
            ds.text = UIKit.ArWrap(desc ?? "", 44);
            ds.lineSpacing = 1.1f;
            UIKit.Place(ds.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -226f), new Vector2(920f, 110f));

            // before / after
            float y = -350f;
            if (stats != null)
                foreach (var s in stats)
                {
                    var l = UIKit.Label(tr, "S", s.ar, 40, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Arabic);
                    UIKit.Place(l.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, y), new Vector2(300f, 56f));
                    var bg = UIKit.Img(tr, "Bg", null, new Color(1f, 1f, 1f, 0.1f));
                    UIKit.Place(bg.rectTransform, new Vector2(1f, 1f), new Vector2(-360f, y - 20f), new Vector2(330f, 16f));
                    float fa = Mathf.Clamp01(s.after / Mathf.Max(0.01f, s.max)), fb = Mathf.Clamp01(s.before / Mathf.Max(0.01f, s.max));
                    var after = UIKit.Img(tr, "A", null, UIKit.Gold);
                    UIKit.Place(after.rectTransform, new Vector2(1f, 1f), new Vector2(-360f - 330f * (1f - fa), y - 20f), new Vector2(330f * fa, 16f));
                    var before = UIKit.Img(tr, "B", null, new Color(0.85f, 0.88f, 0.92f));
                    UIKit.Place(before.rectTransform, new Vector2(1f, 1f), new Vector2(-360f - 330f * (1f - fb), y - 20f), new Vector2(330f * fb, 16f));
                    string num = Mathf.Approximately(s.before, s.after) ? Fmt(s.after) + s.unit : Fmt(s.before) + "  ◀  " + Fmt(s.after) + s.unit;
                    var v = UIKit.Label(tr, "V", num, 40, Mathf.Approximately(s.before, s.after) ? UIKit.Cream : UIKit.Gold, TextAnchor.MiddleLeft, UIKit.Black, false);
                    UIKit.Place(v.rectTransform, new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(270f, 56f));
                    y -= 66f;
                }

            // price and the button
            if (!string.IsNullOrEmpty(price))
            {
                var pr = UIKit.Label(tr, "Price", price, 64, pearls ? new Color(0.75f, 0.9f, 1f) : UIKit.Gold, TextAnchor.MiddleRight, UIKit.Digital, false);
                UIKit.Place(pr.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 150f), new Vector2(520f, 80f));
                var pi = UIKit.Img(tr, "Ic", UIKit.S(pearls ? "hud/circle_mask" : "hud/ic_coin"), pearls ? new Color(0.85f, 0.92f, 1f) : Color.white);
                UIKit.Place(pi.rectTransform, new Vector2(1f, 0f), new Vector2(-580f, 160f), new Vector2(60f, 60f));
            }
            var ab = UIKit.Button(tr, "Act", canAct ? UIKit.Gold : new Color(0.3f, 0.3f, 0.32f, 0.9f), () => { if (canAct) { act?.Invoke(); } }, "hud/panel_sharp");
            UIKit.Place((RectTransform)ab.transform, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(920f, 110f));
            var al = UIKit.Label(ab.transform, "T", action, 52, canAct ? new Color(0.12f, 0.08f, 0.03f) : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(al.rectTransform);
            Sfx.Play("ui_click");
            return d;
        }

        static string Fmt(float v) => v >= 100f ? UIKit.Dig((long)Mathf.Round(v)) : v.ToString(v % 1f == 0f ? "0" : "0.0");

        void Update()
        {
            // slide and fade in
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 0.28f);
            float e = 1f - (1f - t) * (1f - t);
            group.alpha = e;
            if (card != null) card.anchoredPosition = new Vector2(-34f + 260f * (1f - e), 0f);
        }

        public void Close()
        {
            if (room != null) room.Focus(null);
            if (hidden != null) foreach (var g in hidden) if (g != null) g.SetActive(true);
            if (Current == this) Current = null;
            Destroy(gameObject);
            onClose?.Invoke();
        }
    }
}

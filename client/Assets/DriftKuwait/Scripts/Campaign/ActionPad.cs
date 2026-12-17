using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The action controls over the driving HUD for a stage: big round buttons (fire, reload, the thermal lens,
    /// the shutter, التركيز, وضع الشبح, الصدمة), the crosshair, a tap-to-aim layer (tap a target to tag or shoot it),
    /// and meters (detection, health, focus, ammo, cargo). Each phase turns on what it needs.
    public class ActionPad : MonoBehaviour
    {
        public class Btn
        {
            public GameObject go;
            public HoldButton hold;
            public Image fill, body;
            public Text label;
            public bool Pressed => hold != null && hold.Pressed;
            public void Show(bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
            public void Fill(float v) { if (fill != null) fill.fillAmount = Mathf.Clamp01(v); }
            public void Text(string t) { if (label != null) label.text = UIKit.Ar(t); }
        }

        public class Meter
        {
            public GameObject go;
            public Image fill;
            public Text label;
            public void Show(bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
            public void Set(float v, Color c) { if (fill == null) return; UIKit.SetBar(fill, v); fill.color = c; }
        }

        RectTransform safe;
        Canvas canvas;
        TapLayer tapLayer;
        Image crosshair, flash, tint;
        Text centreText;
        public readonly List<Btn> buttons = new List<Btn>();

        /// A tap on the open screen (not on a button): its screen position, kept until TakeTap reads it.
        public Vector2? Tap { get; set; }
        public bool AimMode { set { if (tapLayer != null) { tapLayer.gameObject.SetActive(value); if (!value) Tap = null; } } }

        public static ActionPad Build()
        {
            var c = UIKit.MakeCanvas("DK_ActionPad", 25);
            var p = c.gameObject.AddComponent<ActionPad>();
            p.canvas = c;
            // full-screen tint under everything (thermal lens, Focus), then the tap layer, then the controls
            p.tint = UIKit.Img(c.transform, "Tint", null, new Color(0f, 0f, 0f, 0f));
            UIKit.Stretch(p.tint.rectTransform);
            var tl = UIKit.Img(c.transform, "TapLayer", null, new Color(0f, 0f, 0f, 0f), true);
            // the middle band of the screen: the pedals and wheel below and the HUD's top bar stay touchable
            tl.rectTransform.anchorMin = new Vector2(0f, 0.27f); tl.rectTransform.anchorMax = new Vector2(1f, 0.84f);
            tl.rectTransform.offsetMin = tl.rectTransform.offsetMax = Vector2.zero;
            p.tapLayer = tl.gameObject.AddComponent<TapLayer>();
            p.tapLayer.pad = p;
            tl.gameObject.SetActive(false);
            p.safe = UIKit.SafeArea(c.transform);
            p.crosshair = UIKit.Img(c.transform, "Crosshair", UIKit.S("hud/circle_mask"), new Color(1f, 1f, 1f, 0f));
            UIKit.Place(p.crosshair.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            var dot = UIKit.Img(p.crosshair.transform, "Dot", UIKit.S("hud/circle_mask"), new Color(0.95f, 0.3f, 0.2f, 1f));
            UIKit.Place(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 14f));
            p.flash = UIKit.Img(c.transform, "Flash", null, new Color(1f, 1f, 1f, 0f));
            UIKit.Stretch(p.flash.rectTransform);
            p.centreText = UIKit.Label(p.safe, "Centre", "", 44, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(p.centreText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(1500f, 70f));
            UIKit.AddShadow(p.centreText, 3f, 0.8f);
            return p;
        }

        /// A round button, bottom right by default. pos: offset from the bottom-right corner (reference pixels).
        public Btn Button(string labelAr, Vector2 pos, float size, Color col, System.Action onTap = null)
        {
            var ring = UIKit.Img(safe, "Ring_" + labelAr, UIKit.S("hud/circle_mask"), new Color(col.r, col.g, col.b, 0.95f));
            UIKit.Place(ring.rectTransform, new Vector2(1f, 0f), pos - new Vector2(10f, 10f), new Vector2(size + 20f, size + 20f));
            ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = 2; ring.raycastTarget = false;
            var body = UIKit.Img(ring.transform, "Body", UIKit.S("hud/circle_mask"), new Color(0.04f, 0.06f, 0.1f, 0.88f), true);
            UIKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            var hb = body.gameObject.AddComponent<HoldButton>();
            if (onTap != null) hb.onTap = onTap;
            var l = UIKit.Label(body.transform, "L", labelAr, 36, Color.white, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(l.rectTransform);
            UIKit.Fit(l, 28, 38);
            UIKit.AddShadow(l, 2f, 0.8f);
            var b = new Btn { go = ring.gameObject, hold = hb, fill = ring, body = body, label = l };
            b.Fill(1f);
            buttons.Add(b);
            return b;
        }

        /// A meter bar with a label, top centre by default (y offset from the top).
        public Meter Bar(string labelAr, float y, Color col)
        {
            var root = UIKit.Rect(safe, "Meter_" + labelAr);
            UIKit.Place(root, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(620f, 64f));
            var l = UIKit.Label(root, "L", labelAr, 36, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
            UIKit.Place(l.rectTransform, new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(230f, 56f));
            UIKit.AddShadow(l, 2f, 0.8f);
            var f = UIKit.Bar(root, "Bar", 0f, col, new Vector2(370f, 22f));
            var brt = (RectTransform)f.transform.parent;
            UIKit.Place(brt, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(370f, 22f));
            return new Meter { go = root.gameObject, fill = f, label = l };
        }

        public void Crosshair(bool on, Vector2? screen = null)
        {
            crosshair.color = new Color(1f, 1f, 1f, on ? 0.9f : 0f);
            crosshair.transform.GetChild(0).GetComponent<Image>().enabled = on;
            if (screen.HasValue)
            {
                var rt = (RectTransform)canvas.transform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen.Value, null, out var lp);
                crosshair.rectTransform.anchorMin = crosshair.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                crosshair.rectTransform.anchoredPosition = lp;
            }
            else crosshair.rectTransform.anchoredPosition = Vector2.zero;
        }

        public void Tint(Color c) => tint.color = c;
        public void Flash(Color c) => flash.color = c;
        public void Say(string ar) => centreText.text = string.IsNullOrEmpty(ar) ? "" : UIKit.Ar(ar);

        void Update()
        {
            // the white flash of a shot or a camera fades by itself
            if (flash.color.a > 0f) flash.color = new Color(flash.color.r, flash.color.g, flash.color.b, Mathf.MoveTowards(flash.color.a, 0f, Time.unscaledDeltaTime * 3f));
        }

        /// The last tap on the open screen, once (null if none since the last call).
        public Vector2? TakeTap() { var t = Tap; Tap = null; return t; }

        public class TapLayer : MonoBehaviour, IPointerDownHandler
        {
            public ActionPad pad;
            public void OnPointerDown(PointerEventData e) { if (pad != null) pad.Tap = e.position; }
        }
    }
}

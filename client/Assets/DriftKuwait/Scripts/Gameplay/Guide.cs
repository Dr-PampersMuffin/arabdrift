using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Where to go, always clear. Every place you can drive to (the next level, the bird hunt, the desert course and
    /// convoy, each challenge) registers here. In free roam the player taps "وين أروح؟" (or the minimap) for the list,
    /// picks one, and gets: a short spoken-style instruction on screen for a few seconds, a pin over the place on screen
    /// with its name and distance (an arrow at the screen edge when it is behind you), a dot on the minimap, the gold
    /// chevron over the car pointing there, and "قرّبت!" with what to do when you arrive.
    public static class Guide
    {
        public class Place
        {
            public string id, name, how, arrive;
            public Func<Vector3?> pos;
            public Color color = UIKit.Gold;
            public int order;   // lower first in the list (the next level is 0)
        }

        static readonly List<Place> places = new List<Place>();
        public static IReadOnlyList<Place> Places => places;
        public static Place Active;
        public static event Action<Place> OnSet;

        public static Place Add(string id, string name, string how, string arrive, Func<Vector3?> pos, Color? color = null, int order = 10)
        {
            Remove(id);
            var p = new Place { id = id, name = name, how = how, arrive = arrive, pos = pos, color = color ?? UIKit.Gold, order = order };
            places.Add(p);
            return p;
        }

        public static void Remove(string id)
        {
            for (int i = places.Count - 1; i >= 0; i--)
                if (places[i].id == id) { if (Active == places[i]) Active = null; places.RemoveAt(i); }
        }

        public static Place Get(string id) { foreach (var p in places) if (p.id == id) return p; return null; }

        public static void Set(Place p) { Active = p; OnSet?.Invoke(p); }

        /// The place the player is heading to: their pick, else the next level.
        public static Place Current => Active != null && Active.pos() != null ? Active : Get("story") is Place s && s.pos() != null ? s : null;
    }

    /// The on-screen part of the guide (lives on the free-roam object, so it exists exactly while free roam does).
    public class GuideHUD : MonoBehaviour
    {
        public DriftCarController car;
        public DriveHUD hud;

        Canvas canvas; RectTransform safe, pin, edge, mapLayer, sheet, banner;
        Text pinName, pinDist, edgeDist, bannerTitle, bannerHow;
        Image pinDot, edgeArrow;
        readonly Dictionary<Guide.Place, Image> blips = new Dictionary<Guide.Place, Image>();
        GameObject destBtn;
        float bannerT, tipT = 4f;
        Guide.Place arrivedAt, lastCurrent;
        const float MapRadiusPx = 150f, MapMetres = 70f;   // the minimap: 300 px circle, orthographic size 70 m

        void Start()
        {
            canvas = UIKit.MakeCanvas("DK_Guide", 21);
            safe = UIKit.SafeArea(canvas.transform);

            // minimap dots: same box as the HUD's minimap
            mapLayer = UIKit.Rect(safe, "MapBlips");
            UIKit.Place(mapLayer, new Vector2(0f, 0f), new Vector2(34f, 300f), new Vector2(300f, 300f));

            // "وين أروح؟" right above the minimap; the minimap itself is a button too
            var b = UIKit.Button(safe, "Dest", UIKit.Ink, OpenSheet);
            UIKit.Place((RectTransform)b.transform, new Vector2(0f, 0f), new Vector2(34f, 612f), new Vector2(300f, 76f));
            var bl = UIKit.Label(b.transform, "T", "وين أروح؟", 38, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(bl.rectTransform); UIKit.Fit(bl, 30, 38);
            destBtn = b.gameObject;
            var mapHit = UIKit.Img(mapLayer, "Hit", null, new Color(0, 0, 0, 0), true);
            UIKit.Stretch(mapHit.rectTransform);
            mapHit.gameObject.AddComponent<Button>().onClick.AddListener(OpenSheet);

            // the pin over the destination, and the edge arrow when it is off screen
            pin = UIKit.Rect(safe, "Pin");
            UIKit.Place(pin, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 150f));
            pinDot = UIKit.Img(pin, "Dot", UIKit.S("hud/ic_pin"), UIKit.Gold);
            UIKit.Place(pinDot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(56f, 56f));
            pinName = UIKit.Label(pin, "N", "", 36, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(pinName.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(320f, 56f));
            UIKit.AddShadow(pinName, 3f, 0.9f);
            pinDist = UIKit.Label(pin, "D", "", 32, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(pinDist.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(320f, 48f));
            UIKit.AddShadow(pinDist, 3f, 0.9f);

            edge = UIKit.Rect(safe, "Edge");
            UIKit.Place(edge, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f));
            edgeArrow = UIKit.Img(edge, "A", UIKit.S("hud/player_arrow"), UIKit.Gold);
            UIKit.Place(edgeArrow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(84f, 84f));
            edgeArrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            edgeDist = UIKit.Label(edge, "D", "", 32, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(edgeDist.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(240f, 46f));
            UIKit.AddShadow(edgeDist, 3f, 0.9f);

            // the instruction banner (a few seconds after picking, arriving, or on the first drive)
            var bp = UIKit.Panel(safe, "Banner", UIKit.Ink);
            banner = bp.rectTransform;
            // sits between the HUD's left column (mission, minimap) and the gauges on the right, under the score
            UIKit.Place(banner, new Vector2(0.5f, 1f), new Vector2(-20f, -150f), new Vector2(820f, 236f));
            bannerTitle = UIKit.Label(banner, "T", "", 44, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(790f, 62f));
            UIKit.Fit(bannerTitle, 36, 44);
            bannerHow = UIKit.Label(banner, "H", "", 36, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Arabic, false);
            bannerHow.lineSpacing = 1.05f;
            UIKit.Place(bannerHow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(790f, 150f));
            banner.gameObject.SetActive(false);

            Guide.OnSet += Picked;
        }

        void OnDestroy()
        {
            Guide.OnSet -= Picked;
            if (canvas != null) Destroy(canvas.gameObject);
            if (Time.timeScale == 0f) Time.timeScale = 1f;
        }

        void Picked(Guide.Place p)
        {
            arrivedAt = null;
            if (p == null) return;
            var at = p.pos();
            string d = at != null && car != null ? Dist(at.Value) : "";
            Show(p.name + (d != "" ? "   •   " + d : ""), p.how, 6f);
        }

        void Show(string title, string how, float secs)
        {
            bannerTitle.text = UIKit.Ar(title);
            bannerHow.text = UIKit.ArWrap(how ?? "", 38);   // two lines, wrapped before shaping
            bannerT = secs;
            banner.gameObject.SetActive(true);
        }

        string Dist(Vector3 at)
        {
            Vector3 d = at - car.transform.position; d.y = 0f;
            float m = d.magnitude;
            if (m < 1000f) return UIKit.Ar(UIKit.Dig((long)m) + " م");
            int tenths = Mathf.RoundToInt(m / 100f);   // 1.2 km
            return UIKit.Ar(UIKit.Num(tenths / 10) + "٫" + UIKit.Num(tenths % 10) + " كم");
        }

        bool Hidden => car == null || hud == null || hud.InPursuit || DesertActivities.Busy || Hunt.Running || NetSession.Main != null || !car.gameObject.activeSelf;

        void LateUpdate()
        {
            bool hide = Hidden || sheet != null;
            if (canvas == null) return;
            destBtn.SetActive(!Hidden);
            mapLayer.gameObject.SetActive(!Hidden);

            if (bannerT > 0f) { bannerT -= Time.unscaledDeltaTime; if (bannerT <= 0f || Hidden) banner.gameObject.SetActive(false); }

            // first drive after the update: point at the new things
            if (tipT > 0f && !Hidden)
            {
                tipT -= Time.deltaTime;
                if (tipT <= 0f && PlayerPrefs.GetInt("dk_guide_tip", 0) == 0)
                {
                    PlayerPrefs.SetInt("dk_guide_tip", 1);
                    Show("جديد: صيد الطيور بالسفاري!", "اضغط «وين أروح؟» فوق الخريطة واختر الصيد .. السهم الذهبي يوديك", 7f);
                }
            }

            Blips(hide);
            var cur = Guide.Current;
            if (cur != lastCurrent) { lastCurrent = cur; arrivedAt = null; }
            if (hide || cur == null) { pin.gameObject.SetActive(false); edge.gameObject.SetActive(false); return; }
            Vector3 at = cur.pos().Value;
            Vector3 flat = at - car.transform.position; flat.y = 0f;
            float m = flat.magnitude;

            // arriving: say exactly what to do, once
            if (m < 60f && arrivedAt != cur) { arrivedAt = cur; if (!string.IsNullOrEmpty(cur.arrive)) Show("قرّبت!  " + cur.name, cur.arrive, 5f); }

            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(at + Vector3.up * 7f);
            bool onScreen = sp.z > 0f && sp.x > 0f && sp.x < Screen.width && sp.y > 0f && sp.y < Screen.height;
            string dist = Dist(at);
            pinDot.color = cur.color; edgeArrow.color = cur.color;
            if (onScreen)
            {
                pin.gameObject.SetActive(m > 12f); edge.gameObject.SetActive(false);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, sp, null, out var lp);
                pin.anchoredPosition = lp + new Vector2(0f, 60f);
                pinName.text = UIKit.Ar(cur.name); pinDist.text = dist;
                float s = Mathf.Lerp(1f, 0.8f, Mathf.InverseLerp(50f, 900f, m));
                pin.localScale = Vector3.one * s;
            }
            else
            {
                pin.gameObject.SetActive(false); edge.gameObject.SetActive(true);
                // direction to the place in screen space (behind the camera: mirrored)
                Vector2 c = new Vector2(Screen.width, Screen.height) * 0.5f;
                Vector2 dir = new Vector2(sp.x, sp.y) - c;
                if (sp.z < 0f) dir = -dir;
                if (dir.sqrMagnitude < 1f) dir = Vector2.down;
                dir.Normalize();
                var r = safe.rect;
                float hx = r.width * 0.5f - 120f, hy = r.height * 0.5f - 120f;
                float k = Mathf.Min(hx / Mathf.Max(0.001f, Mathf.Abs(dir.x)), hy / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
                edge.anchoredPosition = dir * k;
                edgeArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                edgeDist.text = dist;
            }
        }

        void Blips(bool hide)
        {
            var cur = Guide.Current;
            foreach (var p in Guide.Places)
            {
                if (!blips.TryGetValue(p, out var im))
                {
                    im = UIKit.Img(mapLayer, "B_" + p.id, UIKit.S("hud/circle_mask"), p.color);
                    UIKit.Place(im.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
                    im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    blips[p] = im;
                }
                var at = p.pos();
                if (hide || at == null) { im.gameObject.SetActive(false); continue; }
                im.gameObject.SetActive(true);
                Vector3 d = at.Value - car.transform.position;
                Vector2 v = new Vector2(d.x, d.z) * (MapRadiusPx / MapMetres);   // north-up map
                bool far = v.magnitude > MapRadiusPx - 16f;
                if (far) v = v.normalized * (MapRadiusPx - 16f);
                im.rectTransform.anchoredPosition = v;
                bool active = p == cur;
                float pulse = active ? 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
                im.rectTransform.sizeDelta = Vector2.one * (active ? 34f : far ? 18f : 24f) * pulse;
                im.color = new Color(p.color.r, p.color.g, p.color.b, active ? 1f : 0.85f);
                if (active) im.transform.SetAsLastSibling();
            }
            // forget places that went away
            List<Guide.Place> gone = null;
            foreach (var kv in blips) if (!ContainsPlace(kv.Key)) (gone ??= new List<Guide.Place>()).Add(kv.Key);
            if (gone != null) foreach (var g in gone) { if (blips[g] != null) Destroy(blips[g].gameObject); blips.Remove(g); }
        }

        static bool ContainsPlace(Guide.Place p) { foreach (var q in Guide.Places) if (q == p) return true; return false; }

        // ---------------------------------------------------------------- the list
        public void OpenSheet()
        {
            if (sheet != null || Hidden) return;
            Time.timeScale = 0f;
            var dim = UIKit.Img(safe, "Sheet", null, new Color(0f, 0f, 0f, 0.6f), true);
            sheet = dim.rectTransform; UIKit.Stretch(sheet);
            var p = UIKit.Panel(sheet, "P", UIKit.Ink);
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 900f));
            var t = UIKit.Label(p.transform, "T", "وين تبي تروح؟", 56, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(1200f, 80f));

            var list = new List<Guide.Place>();
            foreach (var g in Guide.Places) if (g.pos() != null) list.Add(g);
            list.Sort((a, b) =>
            {
                int o = a.order.CompareTo(b.order);
                if (o != 0) return o;
                return (a.pos().Value - car.transform.position).sqrMagnitude.CompareTo((b.pos().Value - car.transform.position).sqrMagnitude);
            });
            int rows = Mathf.Min(6, list.Count);
            for (int i = 0; i < rows; i++)
            {
                var g = list[i];
                var row = UIKit.Button(p.transform, "R" + i, g == Guide.Current ? new Color(0.25f, 0.18f, 0.04f, 0.95f) : UIKit.InkSoft, () => { Close(); Guide.Set(g); });
                UIKit.Place((RectTransform)row.transform, new Vector2(0.5f, 1f), new Vector2(0f, -110f - i * 112f), new Vector2(1160f, 100f));
                var dot = UIKit.Img(row.transform, "Dot", UIKit.S("hud/circle_mask"), g.color);
                UIKit.Place(dot.rectTransform, new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(30f, 30f));
                var n = UIKit.Label(row.transform, "N", g.name, 42, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Black);
                UIKit.Place(n.rectTransform, new Vector2(1f, 0.5f), new Vector2(-74f, 0f), new Vector2(800f, 90f));
                UIKit.Fit(n, 34, 42);
                var d = UIKit.Label(row.transform, "D", "", 38, UIKit.Gold, TextAnchor.MiddleLeft, UIKit.Black);
                d.text = Dist(g.pos().Value);
                UIKit.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(260f, 90f));
            }
            var close = UIKit.Button(p.transform, "Close", UIKit.InkSoft, Close);
            UIKit.Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(360f, 84f));
            var cl = UIKit.Label(close.transform, "T", "سكّر", 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(cl.rectTransform);
        }

        public void Close()
        {
            if (sheet != null) Destroy(sheet.gameObject);
            sheet = null;
            Time.timeScale = 1f;
        }
    }
}

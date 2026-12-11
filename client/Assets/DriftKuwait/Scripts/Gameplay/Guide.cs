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
        public bool raceMode;   // in a race: only the big arrow and the minimap route

        Canvas canvas; RectTransform safe, pin, edge, mapLayer, sheet, banner, big;
        Image bigArrow; Text bigDist, bigName;
        List<Vector3> route; Guide.Place routeFor; float routeAge;
        readonly List<Image> routeDots = new List<Image>();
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
            UIKit.Place(banner, new Vector2(0.5f, 1f), new Vector2(-20f, -390f), new Vector2(860f, 272f));
            bannerTitle = UIKit.Label(banner, "T", "", 44, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(bannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(790f, 62f));
            UIKit.Fit(bannerTitle, 36, 44);
            bannerHow = UIKit.Label(banner, "H", "", 36, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Arabic, false);
            bannerHow.lineSpacing = 1.05f;
            UIKit.Place(bannerHow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(830f, 190f));
            banner.gameObject.SetActive(false);

            // the big arrow, top centre: always points at the next turn of the road route, with the distance left
            big = UIKit.Rect(safe, "BigArrow");
            UIKit.Place(big, new Vector2(0.5f, 1f), new Vector2(-20f, -150f), new Vector2(300f, 220f));
            var glow = UIKit.Img(big, "Glow", UIKit.S("hud/circle_mask"), new Color(0f, 0f, 0f, 0.35f));
            UIKit.Place(glow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(150f, 150f));
            bigArrow = UIKit.Img(big, "A", UIKit.S("hud/player_arrow"), UIKit.Gold);
            UIKit.Place(bigArrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(138f, 138f));
            bigArrow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var ol = bigArrow.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(0f, 0f, 0f, 0.9f); ol.effectDistance = new Vector2(4f, -4f);
            bigDist = UIKit.Label(big, "D", "", 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(bigDist.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(300f, 50f));
            UIKit.AddShadow(bigDist, 3f, 0.9f);
            bigName = UIKit.Label(big, "N", "", 30, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(bigName.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(420f, 40f));
            UIKit.AddShadow(bigName, 3f, 0.9f);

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
            if (raceMode) return;
            arrivedAt = null;
            if (p == null) return;
            var at = p.pos();
            string d = at != null && car != null ? Dist(at.Value) : "";
            Show(p.name + (d != "" ? "   •   " + d : ""), p.how, 6f);
        }

        /// A card for big news (a new map open), a little later so it is not lost in the drive's first second.
        public void Announce(string title, string how) { pending = (title, how); }
        (string, string)? pending;

        void Show(string title, string how, float secs)
        {
            bannerTitle.text = UIKit.Ar(title);
            bannerHow.text = UIKit.ArWrap(how ?? "", 42);   // two lines, wrapped before shaping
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

        bool Hidden => car == null || hud == null || hud.InPursuit || DesertActivities.Busy || Hunt.Running || NetSession.Main != null || !car.gameObject.activeSelf
                       || (ColdOpen.Running && (Guide.Active == null || Guide.Active.id != "rival"));   // the first night: only بو صالح's roundabout

        void LateUpdate()
        {
            bool hide = Hidden || sheet != null;
            if (canvas == null) return;
            destBtn.SetActive(!Hidden && !raceMode && !hud.DialogOpen);
            mapLayer.gameObject.SetActive(!Hidden);

            if (bannerT > 0f) { bannerT -= Time.unscaledDeltaTime; if (bannerT <= 0f || Hidden) banner.gameObject.SetActive(false); }

            if (pending.HasValue && !Hidden && Time.timeSinceLevelLoad > 2.5f) { var (pt, ph) = pending.Value; pending = null; tipT = 0f; Show(pt, ph, 7f); Sfx.Play("ui_reward", 0.9f); }
            // first drive after the update: point at the new things
            if (tipT > 0f && !Hidden && !raceMode)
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
            if (hide || cur == null) { pin.gameObject.SetActive(false); edge.gameObject.SetActive(false); big.gameObject.SetActive(false); Route(null); return; }
            Vector3 at = cur.pos().Value;
            BigArrow(cur, at);
            Vector3 flat = at - car.transform.position; flat.y = 0f;
            float m = flat.magnitude;

            // arriving: say exactly what to do, once
            if (m < 60f && arrivedAt != cur && !raceMode) { arrivedAt = cur; if (!string.IsNullOrEmpty(cur.arrive)) Show("قرّبت!  " + cur.name, cur.arrive, 5f); }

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
                pin.gameObject.SetActive(false); edge.gameObject.SetActive(false);   // the big arrow at the top does this job now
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
                Vector2 v = ToMap(at.Value);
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

        /// World point to minimap pixels (heading-up: the map is turned by DriveHUD.MapYaw).
        Vector2 ToMap(Vector3 w)
        {
            Vector3 d = Quaternion.Euler(0f, -DriveHUD.MapYaw, 0f) * (w - car.transform.position);
            return new Vector2(d.x, d.z) * (MapRadiusPx / MapMetres);
        }

        // ---------------------------------------------------------------- the road route and the big arrow
        void BigArrow(Guide.Place cur, Vector3 at)
        {
            Vector3 cp = car.transform.position;
            // (re)route when the target changes, or every 2 s if the car has left the line
            routeAge += Time.deltaTime;
            // (a failed search is not retried every frame: on a phone that would be a stall)
            if (cur != routeFor || (routeAge > 2f && (route == null || OffRoute(cp) > 28f)))
            {
                routeFor = cur; routeAge = 0f;
                route = NavGrid.Route(cp, at);
            }
            // the point the arrow aims at: ~40 m ahead along the route (the next turn), or the place itself
            Vector3 aim = at; float left = Flat(at - cp);
            if (route != null && route.Count > 1)
            {
                int k = Closest(cp);
                float acc = 0f; aim = route[route.Count - 1];
                Vector3 prev = cp;
                for (int i = k + 1; i < route.Count; i++)
                {
                    float seg = Flat(route[i] - prev);
                    if (acc + seg >= 40f) { aim = Vector3.Lerp(prev, route[i], (40f - acc) / Mathf.Max(0.01f, seg)); break; }
                    acc += seg; prev = route[i];
                }
                left = 0f; prev = cp;
                for (int i = k + 1; i < route.Count; i++) { left += Flat(route[i] - prev); prev = route[i]; }
            }
            Route(route);
            var cam = Camera.main;
            bool near = Flat(at - cp) < 30f;
            big.gameObject.SetActive(cam != null && !near);
            if (cam == null || near) return;
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            Vector3 to = aim - cp; to.y = 0f;
            float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
            float z = -ang;
            bigArrow.rectTransform.localRotation = Quaternion.Slerp(bigArrow.rectTransform.localRotation, Quaternion.Euler(0f, 0f, z), 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 5f);
            bigArrow.rectTransform.localScale = Vector3.one * pulse;
            bigArrow.color = Mathf.Abs(ang) > 100f ? new Color(1f, 0.45f, 0.35f) : cur.color;   // red: turn around
            bigDist.text = left >= 1000f ? UIKit.Ar(UIKit.Num(Mathf.RoundToInt(left / 100f) / 10) + "٫" + UIKit.Num(Mathf.RoundToInt(left / 100f) % 10) + " كم") : UIKit.Ar(UIKit.Dig((long)left) + " م");
            bigName.text = UIKit.Ar(Mathf.Abs(ang) > 100f ? "ارجع .. لف وراك" : cur.name);
        }

        static float Flat(Vector3 d) { d.y = 0f; return d.magnitude; }

        int Closest(Vector3 p)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < route.Count; i++) { float d = Flat(route[i] - p); if (d < bd) { bd = d; best = i; } }
            return best;
        }

        float OffRoute(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 1; i < route.Count; i++)
            {
                Vector3 a = route[i - 1], b = route[i]; a.y = b.y = p.y;
                Vector3 ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector3.Distance(p, a + ab * t));
            }
            return best;
        }

        /// The route on the minimap: a chain of bright dots along the roads, inside the map circle.
        void Route(List<Vector3> pts)
        {
            int used = 0;
            if (pts != null && car != null)
            {
                const float step = 7f;   // metres between dots
                Vector2? last = null;
                for (int i = 1; i < pts.Count && used < 70; i++)
                {
                    Vector3 a = pts[i - 1], b = pts[i];
                    float L = Flat(b - a);
                    for (float d = 0f; d < L && used < 70; d += step)
                    {
                        Vector2 m = ToMap(Vector3.Lerp(a, b, d / Mathf.Max(0.01f, L)));
                        if (m.magnitude > MapRadiusPx - 10f) { if (last.HasValue && last.Value.magnitude <= MapRadiusPx - 10f) { i = pts.Count; break; } continue; }
                        last = m;
                        if (used >= routeDots.Count)
                        {
                            var im = UIKit.Img(mapLayer, "R", UIKit.S("hud/circle_mask"), Color.white);
                            UIKit.Place(im.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f));
                            im.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                            im.raycastTarget = false;
                            routeDots.Add(im);
                        }
                        var dot = routeDots[used++];
                        dot.gameObject.SetActive(true);
                        dot.rectTransform.anchoredPosition = m;
                        dot.color = routeFor != null ? routeFor.color : UIKit.Gold;
                        dot.transform.SetAsFirstSibling();
                    }
                }
            }
            for (int i = used; i < routeDots.Count; i++) routeDots[i].gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- the list
        public void OpenSheet()
        {
            if (sheet != null || Hidden || raceMode) return;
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

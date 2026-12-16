using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Visual move hints instead of words: a straight arrow, a curve, a U-turn, a full circle, a zigzag, drawn in code
    /// (thick antialiased strokes with an arrowhead), plus the HUD's own handbrake and pedal pictures.
    /// A hint is a row of glyphs, read left to right: e.g. [handbrake] + [full circle] = تعقيد.
    public static class GestureIcons
    {
        public enum G { Straight, CurveR, CurveL, UTurn, Circle, CircleCCW, Zigzag, Handbrake, Gas, Plus }

        static readonly Dictionary<G, Sprite> cache = new Dictionary<G, Sprite>();

        /// The hint for each tafheet move (TafheetMoves.Move order).
        public static G[] ForMove(TafheetMoves.Move m)
        {
            switch (m)
            {
                case TafheetMoves.Move.Slide: return new[] { G.Gas, G.Plus, G.CurveR };
                case TafheetMoves.Move.Tanteel: return new[] { G.Zigzag };
                case TafheetMoves.Move.Axeyat: return new[] { G.Handbrake, G.Plus, G.UTurn };
                case TafheetMoves.Move.Tageed: return new[] { G.Handbrake, G.Plus, G.Circle };
                case TafheetMoves.Move.Sefty: return new[] { G.Circle, G.Plus, G.CircleCCW };
                default: return new[] { G.Gas, G.Plus, G.CurveR, G.Straight };   // حركة الموت: flat out, held long
            }
        }

        public static Sprite Get(G g)
        {
            if (g == G.Handbrake) return UIKit.S("hud/handbrake");
            if (g == G.Gas) return UIKit.S("hud/pedal_gas");
            if (cache.TryGetValue(g, out var s) && s != null) return s;
            var pts = new List<Vector2[]>();
            switch (g)
            {
                case G.Straight: pts.Add(Arrow(new[] { P(0.5f, 0.12f), P(0.5f, 0.84f) })); break;
                case G.CurveR: pts.Add(Arrow(Arc(new Vector2(0.86f, 0.14f), 0.42f, 180f, 95f, 14))); break;
                case G.CurveL: pts.Add(Arrow(Arc(new Vector2(0.14f, 0.14f), 0.42f, 0f, 85f, 14))); break;
                case G.UTurn:
                {
                    var l = new List<Vector2> { P(0.3f, 0.12f), P(0.3f, 0.55f) };
                    l.AddRange(Arc(new Vector2(0.5f, 0.55f), 0.2f, 180f, 0f, 12));
                    l.Add(P(0.7f, 0.28f));
                    pts.Add(Arrow(l.ToArray()));
                    break;
                }
                case G.Circle: pts.Add(Arrow(Arc(new Vector2(0.5f, 0.5f), 0.32f, 100f, -225f, 30))); break;
                case G.CircleCCW: pts.Add(Arrow(Arc(new Vector2(0.5f, 0.5f), 0.32f, 80f, 405f, 30))); break;
                case G.Zigzag: pts.Add(Arrow(new[] { P(0.5f, 0.1f), P(0.28f, 0.34f), P(0.72f, 0.56f), P(0.42f, 0.84f) })); break;
                case G.Plus: pts.Add(new[] { P(0.5f, 0.3f), P(0.5f, 0.7f) }); pts.Add(new[] { P(0.3f, 0.5f), P(0.7f, 0.5f) }); break;
            }
            s = Draw(pts, g == G.Plus ? 0.05f : 0.075f);
            cache[g] = s;
            return s;
        }

        /// A row of glyph images under parent, centred; returns the images (for colouring/pulsing).
        public static List<Image> Row(Transform parent, G[] glyphs, float size, float gap)
        {
            var list = new List<Image>();
            float w = 0f; foreach (var g in glyphs) w += (g == G.Plus ? size * 0.5f : size) + gap; w -= gap;
            float x = -w / 2f;
            foreach (var g in glyphs)
            {
                float gw = g == G.Plus ? size * 0.5f : size;
                var im = UIKit.Img(parent, "G_" + g, Get(g), Color.white);
                im.preserveAspect = true; im.raycastTarget = false;
                UIKit.Place(im.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(x + gw / 2f, 0f), new Vector2(gw, gw));
                list.Add(im);
                x += gw + gap;
            }
            return list;
        }

        static Vector2 P(float x, float y) => new Vector2(x, y);

        static Vector2[] Arc(Vector2 c, float r, float fromDeg, float toDeg, int n)
        {
            var a = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = Mathf.Lerp(fromDeg, toDeg, i / (float)n) * Mathf.Deg2Rad;
                a[i] = c + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r;
            }
            return a;
        }

        /// The line plus an arrowhead at its end, as one polyline (head drawn as a separate V).
        static Vector2[] Arrow(Vector2[] line)
        {
            var l = new List<Vector2>(line);
            Vector2 end = line[line.Length - 1], dir = (end - line[line.Length - 2]).normalized;
            Vector2 back = -dir * 0.17f, side = new Vector2(-dir.y, dir.x) * 0.13f;
            headA.Add(new[] { end + back + side, end, end + back - side });
            return l.ToArray();
        }
        static readonly List<Vector2[]> headA = new List<Vector2[]>();

        static Sprite Draw(List<Vector2[]> lines, float halfW)
        {
            lines.AddRange(headA); headA.Clear();
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "DK_Gesture", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            float hw = halfW * N, outline = hw + 2.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = float.MaxValue;
                    foreach (var l in lines)
                        for (int i = 0; i + 1 < l.Length; i++) d = Mathf.Min(d, SegDist(p, l[i] * N, l[i + 1] * N));
                    float core = Mathf.Clamp01(hw + 0.5f - d), edge = Mathf.Clamp01(outline + 0.5f - d);
                    // white stroke with a dark rim so it reads over a bright road
                    byte c = (byte)(255f * (edge > 0f ? core / edge : 0f));
                    px[y * N + x] = new Color32(c, c, c, (byte)(255f * Mathf.Max(core, edge * 0.75f)));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }
    }
}

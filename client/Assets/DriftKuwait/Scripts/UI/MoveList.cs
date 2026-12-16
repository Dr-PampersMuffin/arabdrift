using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The tafheet move list: every move's name and how to do it, so a player never has to guess.
    /// Built into the mission card before the street, and kept on screen (tap to fold) while driving it.
    public static class MoveList
    {
        /// Rows from the top of parent: name (gold, right) and how (cream, left). Returns the name labels in
        /// TafheetMoves.Move order, so the HUD can light the one just landed.
        public static Text[] Rows(Transform parent, float top, float width, float rowH, int nameSize = 40, int howSize = 36)
        {
            var names = new Text[TafheetMoves.NameAr.Length];
            float nameW = width * 0.34f;
            for (int i = 0; i < TafheetMoves.ListOrder.Length; i++)
            {
                int m = (int)TafheetMoves.ListOrder[i];
                float y = top - i * rowH;
                var n = UIKit.Label(parent, "N" + m, TafheetMoves.NameAr[m], nameSize, UIKit.Gold, TextAnchor.MiddleRight, UIKit.Black);
                UIKit.Place(n.rectTransform, new Vector2(0.5f, 1f), new Vector2(width / 2f - nameW / 2f, y), new Vector2(nameW, rowH));
                UIKit.Fit(n, 34, nameSize);
                var h = UIKit.Label(parent, "H" + m, TafheetMoves.HowAr[m], howSize, UIKit.Cream, TextAnchor.MiddleRight, UIKit.Arabic);
                UIKit.Place(h.rectTransform, new Vector2(0.5f, 1f), new Vector2(-nameW / 2f - 10f, y), new Vector2(width - nameW - 20f, rowH));
                UIKit.Fit(h, 30, howSize);
                names[m] = n;
                // the move in pictures, left of the words
                var g = UIKit.Rect(parent, "G" + m);
                UIKit.Place(g, new Vector2(0.5f, 1f), new Vector2(-width / 2f + 110f, y), new Vector2(220f, rowH));
                GestureIcons.Row(g, GestureIcons.ForMove((TafheetMoves.Move)m), rowH * 0.86f, 2f);
                h.rectTransform.sizeDelta -= new Vector2(230f, 0f);
                h.rectTransform.anchoredPosition += new Vector2(115f, 0f);
            }
            return names;
        }

        public static bool Open { get; private set; }
        /// Tests: keep the pop-up up until released (CI frames can be slower than the auto-close).
        public static bool HoldForTest;

        /// The full list over the game, paused, until the player taps تمام.
        public static IEnumerator Popup()
        {
            if (Open) yield break;
            Open = true;
            bool done = false;
            float was = Time.timeScale; Time.timeScale = 0f;
            var c = UIKit.MakeCanvas("DK_MoveList", 70);
            var dim = UIKit.Img(c.transform, "Dim", null, new Color(0f, 0f, 0f, 0.6f)); UIKit.Stretch(dim.rectTransform);
            var safe = UIKit.SafeArea(c.transform);
            var p = UIKit.Panel(safe, "Card", new Color(0.035f, 0.05f, 0.09f, 0.97f), "hud/panel_sharp");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 800f));
            UIKit.Outline(p.transform, UIKit.Gold, "hud/panel_sharp_outline");
            var t = UIKit.Label(p.transform, "T", "الحركات .. وكيف تسويها", 52, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1120f, 70f));
            Rows(p.transform, -110f, 1160f, 82f, 46, 40);
            var b = UIKit.Button(p.transform, "Ok", UIKit.Gold, () => done = true, "hud/panel_sharp");
            UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(380f, 96f));
            var bt = UIKit.Label(b.transform, "T", "تمام", 48, new Color(0.12f, 0.08f, 0.03f), TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(bt.rectTransform);
            float tt = 0f;
            while (!done) { tt += Time.unscaledDeltaTime; if (PreviewHooks.Active && tt > 0.6f && !HoldForTest) done = true; yield return null; }
            Sfx.Play("ui_click", 1f);
            Object.Destroy(c.gameObject);
            Time.timeScale = was > 0f ? was : 1f;
            Open = false;
        }
    }
}

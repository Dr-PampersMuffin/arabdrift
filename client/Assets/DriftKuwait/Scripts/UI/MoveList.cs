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
            }
            return names;
        }
    }
}

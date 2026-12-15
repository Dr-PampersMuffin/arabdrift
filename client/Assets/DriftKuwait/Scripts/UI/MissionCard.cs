using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The mission card before an event: what to do, how, and the three star targets, in big clear type.
    /// It stays until the player taps يلّا; nothing about the objective ever times out. After it, the objective
    /// stays pinned in the mission panel for the whole event.
    public static class MissionCard
    {
        public static IEnumerator Show(Career.EventDef ev)
        {
            bool go = false;
            var c = UIKit.MakeCanvas("DK_MissionCard", 60);
            var dim = UIKit.Img(c.transform, "Dim", null, new Color(0f, 0f, 0f, 0.55f));
            UIKit.Stretch(dim.rectTransform);
            var safe = UIKit.SafeArea(c.transform);

            var p = UIKit.Panel(safe, "Card", new Color(0.035f, 0.05f, 0.09f, 0.96f), "hud/panel_sharp");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1240f, ev.kind == Career.Kind.Tafheet ? 960f : 700f));
            UIKit.Outline(p.transform, UIKit.Gold, "hud/panel_sharp_outline");
            var tr = p.transform;

            var title = UIKit.Label(tr, "Title", ev.titleAr ?? "", 64, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1120f, 84f));
            UIKit.Fit(title, 44, 64);

            var goal = UIKit.Label(tr, "Goal", ev.goalAr ?? "", 52, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(goal.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(1120f, 76f));
            UIKit.Fit(goal, 34, 52);

            if (ev.kind == Career.Kind.Tafheet)
            {
                // the street: the whole move list, name and how, before the first metre
                var lt = UIKit.Label(tr, "ListT", "الحركات .. وكيف تسويها", 40, new Color(0.55f, 0.9f, 1f), TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Place(lt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(1120f, 56f));
                MoveList.Rows(tr, -282f, 1080f, 66f, 44, 40);
            }
            else if (!string.IsNullOrEmpty(ev.howAr))
            {
                var how = UIKit.Label(tr, "How", "", 38, new Color(1f, 1f, 1f, 0.92f), TextAnchor.UpperCenter, UIKit.Arabic);
                how.text = UIKit.ArWrap(ev.howAr, 52);
                UIKit.Place(how.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -236f), new Vector2(1120f, 200f));
            }

            if (ev.stars != null && ev.stars.Length == 3)
            {
                var st = UIKit.Label(tr, "Stars", "النجوم:  " + UIKit.Dig(ev.stars[0]) + "  ·  " + UIKit.Dig(ev.stars[1]) + "  ·  " + UIKit.Dig(ev.stars[2]),
                                     40, new Color(0.55f, 0.9f, 1f), TextAnchor.MiddleCenter, UIKit.Black);
                UIKit.Place(st.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 170f), new Vector2(1120f, 60f));
            }

            var b = UIKit.Button(tr, "Go", UIKit.Gold, () => go = true, "hud/panel_sharp");
            UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(460f, 110f));
            var bt = UIKit.Label(b.transform, "T", "يلّا", 52, new Color(0.12f, 0.08f, 0.03f), TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Stretch(bt.rectTransform);

            float t = 0f;
            while (!go)
            {
                t += Time.unscaledDeltaTime;
                if (PreviewHooks.Active && t > 0.6f) go = true;   // tests: no one to tap
                float s = 1f + 0.03f * Mathf.Sin(t * 4f);
                b.transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            Sfx.Play("ui_click", 1f);
            Object.Destroy(c.gameObject);
        }
    }
}

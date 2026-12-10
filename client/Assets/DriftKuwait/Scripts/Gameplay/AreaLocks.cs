using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// The maps open as the story goes (Need for Speed style): the corniche opens with its first race, the suburb and
    /// the farms with Chapter 2. Until then the road into each is closed by concrete barriers and a sign saying what opens
    /// it; the day it opens, the barriers are gone and a card says so.
    public static class AreaLocks
    {
        public class Area
        {
            public string id, nameAr, opensAr, stage;
            public Vector3 gate; public float yaw, width;
        }

        public static readonly Area[] Areas =
        {
            new Area { id = "corniche", nameAr = "شارع الخليج", stage = "gulf_sprint", opensAr = "ينفتح مع «سباق شارع الخليج»", gate = new Vector3(0f, 0f, 440f), yaw = 0f, width = 70f },
            new Area { id = "suburb", nameAr = "الرميثية", stage = "rum_circuit", opensAr = "ينفتح بالفصل الثاني", gate = new Vector3(440f, 0f, 0f), yaw = 90f, width = 60f },
            new Area { id = "farms", nameAr = "المزارع", stage = "farm_rally", opensAr = "ينفتح بالفصل الثاني", gate = new Vector3(-440f, 0f, 0f), yaw = 90f, width = 60f },
        };

        public static bool Open(string id)
        {
            foreach (var a in Areas) if (a.id == id) { var ev = Career.Get(a.stage); return ev == null || Career.Unlocked(ev); }
            return true;
        }

        /// Barriers across the roads into every area still closed. Returns the objects to destroy with free roam.
        public static List<GameObject> Build()
        {
            var made = new List<GameObject>();
            var conc = Mat.Paint("M_Jersey", new Color(0.82f, 0.80f, 0.76f), 0.15f);
            var stripe = Mat.Paint("M_JerseyStripe", new Color(0.85f, 0.18f, 0.12f), 0.3f);
            foreach (var a in Areas)
            {
                if (Open(a.id)) continue;
                var root = new GameObject("DK_Lock_" + a.id);
                root.transform.SetPositionAndRotation(a.gate, Quaternion.Euler(0f, a.yaw, 0f));
                var k = new MeshKit(); var s = new MeshKit();
                int n = Mathf.CeilToInt((a.width + 6f) / 3.2f);
                for (int i = 0; i < n; i++)
                {
                    float x = -((n - 1) * 3.2f) * 0.5f + i * 3.2f;
                    k.Lathe(new Vector3(x, 0f, 0f), new[] { new Vector2(0f, 0f), new Vector2(0.4f, 0f), new Vector2(0.4f, 0.25f), new Vector2(0.18f, 0.55f), new Vector2(0.16f, 0.95f), new Vector2(0f, 0.95f) }, 4);
                    k.Box(new Vector3(x, 0.5f, 0f), new Vector3(3.1f, 0.9f, 0.4f), Quaternion.identity, true);
                    s.Box(new Vector3(x, 0.75f, -0.21f), new Vector3(3.1f, 0.18f, 0.02f), Quaternion.identity, true);
                    s.Box(new Vector3(x, 0.75f, 0.21f), new Vector3(3.1f, 0.18f, 0.02f), Quaternion.identity, true);
                }
                var kg = k.ToObject("Barriers", root.transform, conc);
                s.ToObject("Stripes", root.transform, stripe);
                var bc = kg.AddComponent<BoxCollider>(); bc.center = new Vector3(0f, 1f, 0f); bc.size = new Vector3(n * 3.2f, 2f, 0.8f);
                // the sign: what is behind and what opens it
                var board = new MeshKit();
                board.Box(new Vector3(0f, 3.2f, 0.4f), new Vector3(7.5f, 2.2f, 0.12f));
                board.Box(new Vector3(-3.2f, 1.6f, 0.45f), new Vector3(0.18f, 3.2f, 0.18f));
                board.Box(new Vector3(3.2f, 1.6f, 0.45f), new Vector3(0.18f, 3.2f, 0.18f));
                board.ToObject("Sign", root.transform, Mat.Paint("M_LockSign", new Color(0.08f, 0.22f, 0.45f), 0.3f));
                foreach (float face in new[] { -1f, 1f })
                {
                    var t = new GameObject("Text").AddComponent<TextMesh>();
                    t.transform.SetParent(root.transform, false);
                    t.transform.localPosition = new Vector3(0f, 3.25f, 0.4f + face * 0.08f);
                    t.transform.localRotation = Quaternion.Euler(0f, face > 0f ? 0f : 180f, 0f);
                    t.text = UIKit.Ar(a.nameAr + " .. مسكّر") + "\n" + UIKit.Ar(a.opensAr);
                    t.font = UIKit.Black; t.GetComponent<MeshRenderer>().sharedMaterial = UIKit.Black.material;
                    t.fontSize = 64; t.characterSize = 0.05f; t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
                    t.color = Color.white;
                }
                made.Add(root);
            }
            return made;
        }

        /// The first time an area is open in free roam: a card saying so (once per area).
        public static Area NewlyOpen()
        {
            foreach (var a in Areas)
                if (Open(a.id) && PlayerPrefs.GetInt("dk_area_open_" + a.id, 0) == 0)
                {
                    // a save that already had the area open before this update counts as seen only after the card
                    PlayerPrefs.SetInt("dk_area_open_" + a.id, 1); PlayerPrefs.Save();
                    return a;
                }
            return null;
        }
    }
}

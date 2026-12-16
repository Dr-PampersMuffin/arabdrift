using System.Collections.Generic;
using UnityEngine;

namespace DriftKuwait
{
    /// ليلة الشارع: street tafheet on the long straight north of Salwa, closed for the night and lined with the crowd.
    /// Scored by TafheetMoves (named moves, combos, speed and crowd multipliers); the drift scorer sits it out.
    public partial class EventRunner
    {
        public const float StreetZ0 = 500f, StreetZ1 = 1120f, StreetHalf = 10f;
        TafheetMoves moves;
        public CrowdSystem crowd;   // this drive's crowd (set by GameFlow)
        GameObject streetRoot;
        readonly HashSet<string> movesSeen = new HashSet<string>();
        int combosLost;

        /// Metres from the car to the crowd's kerb (99 off the street).
        public static float StreetEdge(Vector3 p) =>
            p.z < StreetZ0 || p.z > StreetZ1 ? 99f : Mathf.Max(0f, StreetHalf - Mathf.Abs(p.x));

        void TafheetStart()
        {
            moves = car.GetComponent<TafheetMoves>();
            if (moves == null) moves = car.gameObject.AddComponent<TafheetMoves>();
            moves.CrowdEdge = ev.arena == 1 ? (System.Func<Vector3, float>)RingEdge : StreetEdge;
            car.TafheetMode = true;
            scorer.enabled = false;                      // the moves are the score here
            hud.Moves = moves;
            moves.OnMove += OnTafheetMove;
            moves.OnComboBanked += OnTafheetBank;
            moves.OnComboLost += OnTafheetLost;

            // the kerbs: low, solid, yellow and black like the old Salwa kerbs; touch one and the combo is gone
            streetRoot = new GameObject("DK_Street");
            if (ev.arena == 1) { RingStart(); return; }
            var yellow = Mat.Paint("DK_KerbY", new Color(0.95f, 0.78f, 0.15f));
            var black = Mat.Paint("DK_KerbK", new Color(0.08f, 0.08f, 0.08f));
            foreach (float sgn in new[] { -1f, 1f })
                for (float z = StreetZ0; z < StreetZ1; z += 3f)
                {
                    var k = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    k.name = "Kerb"; k.transform.SetParent(streetRoot.transform, false);
                    k.transform.position = new Vector3(sgn * (StreetHalf + 0.3f), 0.18f, z + 1.5f);
                    k.transform.localScale = new Vector3(0.5f, 0.36f, 3f);
                    var r = k.GetComponent<Renderer>(); r.sharedMaterial = ((int)(z / 3f)) % 2 == 0 ? yellow : black;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            if (crowd == null) crowd = Object.FindAnyObjectByType<CrowdSystem>();
            if (crowd != null) crowd.AddStreet(StreetZ0 + 30f, StreetZ1 - 20f, StreetHalf);
        }

        /// Metres from the car to the crowd round a ring arena (99 outside it).
        float RingEdge(Vector3 p)
        {
            Vector3 d = p - ev.zone; d.y = 0f;
            float r = d.magnitude;
            return r > ev.zoneRadius + 4f ? 99f : Mathf.Max(0f, ev.zoneRadius - r);
        }

        /// A ring arena: the Towers car park at night (kerbs round it) or a sand circle in the dunes (the crew's cars).
        void RingStart()
        {
            bool sand = ev.sky == (int)Atmosphere.Preset.GoldenHour || ev.zone.z < -500f;
            if (!sand)
            {
                var yellow = Mat.Paint("DK_KerbY", new Color(0.95f, 0.78f, 0.15f));
                var black = Mat.Paint("DK_KerbK", new Color(0.08f, 0.08f, 0.08f));
                int n = Mathf.CeilToInt(2f * Mathf.PI * (ev.zoneRadius + 0.3f) / 3f);
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var k = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    k.name = "Kerb"; k.transform.SetParent(streetRoot.transform, false);
                    k.transform.position = ev.zone + dir * (ev.zoneRadius + 0.3f) + Vector3.up * 0.18f;
                    k.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir));
                    k.transform.localScale = new Vector3(0.5f, 0.36f, 3f);
                    var r = k.GetComponent<Renderer>(); r.sharedMaterial = i % 2 == 0 ? yellow : black;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                // tyre tracks of old sessions: a darker packed-sand disc so the circle reads from the camera
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(disc.GetComponent<Collider>());
                disc.name = "PackedSand"; disc.transform.SetParent(streetRoot.transform, false);
                disc.transform.position = ev.zone + Vector3.up * 0.02f;
                disc.transform.localScale = new Vector3(ev.zoneRadius * 2f, 0.01f, ev.zoneRadius * 2f);
                disc.GetComponent<Renderer>().sharedMaterial = Mat.Paint("DK_PackedSand", new Color(0.62f, 0.48f, 0.32f), 0.15f);
            }
            if (crowd == null) crowd = Object.FindAnyObjectByType<CrowdSystem>();
            if (crowd != null) crowd.AddRing(ev.zone, ev.zoneRadius, sand);
        }

        void OnTafheetMove(string name, long pts)
        {
            movesSeen.Add(name);
            hud.Ticker(pts > 0 ? name + "  +" + UIKit.Num(pts) : name + "!", UIKit.Gold);
            Sfx.Play("crowd_whistle", 0.35f);
        }

        void OnTafheetBank(long pts)
        {
            if (pts < 1500) return;
            hud.Callout("كومبو +" + UIKit.Num(pts), UIKit.Gold);
            string[] lines = pts < 5000 ? new[] { "cl_adel", "cl_kafu" } : pts < 12000 ? new[] { "cl_kafu", "cl_mumtaz", "cl_wahsh" } : new[] { "cl_yasalam", "cl_khateer" };
            Sfx.Voice(lines[Random.Range(0, lines.Length)], 0.9f);
            if (pts >= 5000) Sfx.Play("crowd_cheer", 0.6f);
        }

        void OnTafheetLost()
        {
            combosLost++;
            hud.Ticker("ضاع الكومبو!", new Color(1f, 0.38f, 0.3f));
        }

        string TafheetWhy()
        {
            if (moves == null || moves.Landed < 3) return "أسهل حركة تفحيط: ميّل السيارة وثبّتها، النقاط تعدّ كل ثانية. قائمة الحركات تحت يسار الشاشة";
            if (combosLost >= 2) return "صدمت " + UIKit.Num(combosLost) + " مرات .. كل صدمة تضيّع الكومبو اللي تجمعه";
            if (movesSeen.Count < 3) return "نوّع الحركات: كل حركة جديدة بالكومبو تزيد المضاعف، ونفس الحركة مرتين ورا بعض بنص النقاط";
            return "قرّب من الجمهور وزد سرعتك: جنب الرصيف النقاط تتضاعف";
        }

        void TafheetCleanup()
        {
            if (streetRoot != null) Destroy(streetRoot);
            if (moves != null)
            {
                moves.OnMove -= OnTafheetMove; moves.OnComboBanked -= OnTafheetBank; moves.OnComboLost -= OnTafheetLost;
                Destroy(moves);
            }
            if (scorer != null) scorer.enabled = true;
            if (car != null) car.TafheetMode = false;
            if (hud != null) hud.Moves = null;
        }
    }
}

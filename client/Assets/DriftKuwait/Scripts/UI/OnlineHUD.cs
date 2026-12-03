using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Online play: finding a match (Apple's Game Center screen: invite friends or play with anyone), the lobby
    /// (who is in, the host starts), the 3-2-1, the live standings with the clock and a tandem badge, and the results
    /// with the replay.
    public class OnlineHUD : MonoBehaviour
    {
        NetSession s;
        Canvas c;
        Text top, list, big, tandem;
        GameObject lobby, results;
        DriveHUD dh;
        public static OnlineHUD Instance { get; private set; }

        /// From the pause menu: open Apple's matchmaker; when a match is found, start the session.
        public static void FindMatch(GameFlow flow)
        {
            if (!GameKitTransport.Available) { flow.Toast("سجّل دخول Game Center عشان تلعب أونلاين"); GameCenter.SignIn(); return; }
            var t = GameKitTransport.FindMatch(4);
            void OnState(int st)
            {
                GameKitTransport.MatchState -= OnState;
                if (st != 1) { flow.Toast(st == 0 ? "تم الإلغاء" : "ما قدرنا نوصل .. جرّب مرة ثانية"); return; }
                Attach(NetSession.Create(t, new PlayerCarSource(flow.car.GetComponent<DriftCarController>()), false));
            }
            GameKitTransport.MatchState += OnState;
        }

        public static OnlineHUD Attach(NetSession session)
        {
            var go = new GameObject("OnlineHUD");
            var h = go.AddComponent<OnlineHUD>();
            h.s = session; Instance = h;
            h.Build();
            session.PhaseChanged += h.OnPhase;
            return h;
        }

        void Build()
        {
            c = UIKit.MakeCanvas("DK_Online", 30);
            var safe = UIKit.SafeArea(c.transform);
            // the standings sit under the condition widget on the left, out of the way of the road; the clock and the
            // phase go in the HUD's own mission panel
            var p = UIKit.Panel(safe, "Board", new Color(0.035f, 0.06f, 0.11f, 0.72f), "hud/panel");
            UIKit.Place(p.rectTransform, new Vector2(0f, 1f), new Vector2(500f, -226f), new Vector2(380f, 196f));
            top = UIKit.Label(p.transform, "Top", "", 30, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            top.gameObject.SetActive(false);
            list = UIKit.Label(p.transform, "List", "", 30, UIKit.Cream, TextAnchor.UpperRight, UIKit.Black);
            UIKit.Place(list.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(350f, 176f));
            big = UIKit.Label(safe, "Big", "", 160, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(big.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(900f, 220f));
            tandem = UIKit.Label(safe, "Tandem", "تاندم ×1.5", 54, new Color(1f, 0.75f, 0.25f), TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(tandem.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -470f), new Vector2(600f, 80f));

            lobby = new GameObject("Lobby", typeof(RectTransform)); lobby.transform.SetParent(safe, false);
            var start = UIKit.Button(lobby.transform, "Start", UIKit.Gold, () => s.HostStart(180f), "hud/panel_sharp");
            UIKit.Place((RectTransform)start.transform, new Vector2(0.5f, 0f), new Vector2(-170f, 210f), new Vector2(300f, 100f));
            var sl = UIKit.Label(start.transform, "T", "ابدأ التقحيص", 38, new Color(0.12f, 0.08f, 0.03f), TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(sl.rectTransform);
            var leave = UIKit.Button(lobby.transform, "Leave", UIKit.Ink, Leave, "hud/panel_sharp");
            UIKit.Place((RectTransform)leave.transform, new Vector2(0.5f, 0f), new Vector2(170f, 210f), new Vector2(300f, 100f));
            var ll = UIKit.Label(leave.transform, "T", "اطلع", 38, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(ll.rectTransform);
        }

        void OnPhase(NetSession.Phase ph)
        {
            if (ph == NetSession.Phase.Results) ShowResults();
        }

        void ShowResults()
        {
            if (results != null) Destroy(results);
            var p = UIKit.Panel(c.transform, "Results", new Color(0.07f, 0.06f, 0.05f, 0.94f), "hud/panel");
            results = p.gameObject;
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 640f));
            var t = UIKit.Label(p.transform, "T", "النتيجة", 64, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 90f));
            // each row shaped on its own (shaping a multi-line string flips the line order); the rank sits on the right
            var sb = new System.Text.StringBuilder();
            int i = 1;
            foreach (var st in s.standings)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(UIKit.Ar((st.name ?? "") + "   " + Mathf.RoundToInt(st.score).ToString("N0")) + "   ." + UIKit.Num(i++));
            }
            var l = UIKit.Label(p.transform, "L", sb.ToString(), 44, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Black, false);
            UIKit.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 300f));   // between the title and the buttons
            void Btn(string txt, Vector2 at, System.Action a, bool gold)
            {
                var b = UIKit.Button(p.transform, txt, gold ? UIKit.Gold : UIKit.Ink, a, "hud/panel_sharp");
                UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), at, new Vector2(280f, 100f));
                var bl = UIKit.Label(b.transform, "T", txt, 36, gold ? new Color(0.12f, 0.08f, 0.03f) : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(bl.rectTransform);
            }
            Btn("الإعادة", new Vector2(-310f, 50f), WatchReplay, true);
            Btn("جولة ثانية", new Vector2(0f, 50f), () => { Destroy(results); s.phase = NetSession.Phase.Lobby; }, false);
            Btn("اطلع", new Vector2(310f, 50f), Leave, false);
        }

        public void WatchReplay()
        {
            if (s.replay == null) return;
            var ids = new System.Collections.Generic.Dictionary<string, string> { [s.transport.LocalId] = s.source.CarId };
            foreach (var p in s.peers.Values) ids[p.id] = p.carId;
            ReplayPlayer.Play(s.replay, ids);
        }

        void Leave()
        {
            if (s != null) s.Leave();
            if (c != null) Destroy(c.gameObject);
            Destroy(gameObject);
        }

        void Update()
        {
            if (s == null) { if (c != null) Destroy(c.gameObject); Destroy(gameObject); return; }
            lobby.SetActive(s.phase == NetSession.Phase.Lobby && s.IsHost && s.peers.Count > 0);
            if (dh == null) dh = FindAnyObjectByType<DriveHUD>();
            if (dh != null)
            {
                dh.MissionTitle = "أونلاين  •  دوّار الدلّة";
                switch (s.phase)
                {
                    case NetSession.Phase.Lobby: dh.MissionSub = s.IsHost ? "أنت المضيف .. ابدأ لما يكتمل الربع" : "بانتظار المضيف"; dh.MissionTime = ""; break;
                    case NetSession.Phase.Countdown: dh.MissionSub = "استعد"; dh.MissionTime = ""; break;
                    case NetSession.Phase.Results: dh.MissionSub = "النتيجة"; dh.MissionTime = ""; break;
                    default:
                        int sl = Mathf.Max(0, Mathf.CeilToInt(s.timeLeft));
                        dh.MissionSub = "قحّص .. والتاندم يضاعف"; dh.MissionTime = (sl / 60) + ":" + (sl % 60).ToString("00"); break;
                }
            }
            // best first; each row shaped on its own so the order on screen stays top-down
            var rows = new System.Collections.Generic.List<(string n, float v)>();
            if (s.standings.Count > 0) foreach (var st in s.standings) rows.Add((st.name ?? "", st.score));
            else
            {
                rows.Add((s.transport.LocalName, s.myScore));
                foreach (var p in s.peers.Values) rows.Add((p.name, p.reported));
            }
            rows.Sort((a, b) => b.v.CompareTo(a.v));
            var sb = new System.Text.StringBuilder();
            foreach (var r in rows) { if (sb.Length > 0) sb.Append('\n'); sb.Append(UIKit.Ar(r.n + "   " + Mathf.RoundToInt(r.v).ToString("N0"))); }
            list.text = sb.ToString();
            big.text = s.phase == NetSession.Phase.Countdown ? Mathf.Max(1, Mathf.CeilToInt(s.Countdown)).ToString() : "";
            tandem.gameObject.SetActive(s.phase == NetSession.Phase.Running && s.myTandem);
        }
    }
}

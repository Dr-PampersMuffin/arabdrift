using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// The hunt with other players: at the hunt marker you choose alone or online; online opens Apple's matchmaker
    /// for up to 4, the host starts, everyone rides their own 4x4 side by side on the desert road shooting at the same
    /// flocks; most birds wins. Rank pays cash and moves your hunt rank (divisions).
    public partial class Hunt
    {
        public HuntNet net;
        public bool Online => net != null && (net.phase == HuntNet.Phase.Running || net.phase == HuntNet.Phase.Results) && running;
        float lane;
        readonly Dictionary<string, (GameObject go, float lane)> rivals = new Dictionary<string, (GameObject, float)>();
        GameObject choice, lobby;
        Text standTxt;

        public static readonly long[] RankCash = { 30000, 18000, 10000, 6000 };
        public static readonly int[] RankPoints = { 30, 15, 5, -10 };

        // ------------------------------------------------------------------ the marker: alone or online
        void ShowChoice()
        {
            if (choice != null || running) return;
            var c = UIKit.MakeCanvas("DK_HuntChoice", 26);
            choice = c.gameObject;
            var p = UIKit.Panel(c.transform, "Box", new Color(0.035f, 0.06f, 0.11f, 0.92f), "hud/panel");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 420f));
            var t = UIKit.Label(p.transform, "T", "صيد الطيور", 60, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(800f, 80f));
            var s = UIKit.Label(p.transform, "S", "مين يصيد أكثر خلال ٩٠ ثانية؟", 38, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(s.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(800f, 60f));
            void B(string txt, Vector2 at, System.Action a, bool gold)
            {
                var b = UIKit.Button(p.transform, txt, gold ? UIKit.Gold : new Color(0.26f, 0.28f, 0.32f), a, "hud/panel_sharp");
                UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), at, new Vector2(260f, 100f));
                var l = UIKit.Label(b.transform, "T", txt, 38, gold ? new Color(0.12f, 0.08f, 0.03f) : UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(l.rectTransform);
            }
            B("لحالك", new Vector2(280f, 50f), () => { CloseChoice(); StartHunt(); }, true);
            B("أونلاين (٤)", new Vector2(0f, 50f), () => { CloseChoice(); FindOnline(); }, true);
            B("لا", new Vector2(-280f, 50f), CloseChoice, false);
        }

        void CloseChoice() { if (choice != null) Destroy(choice); choice = null; away = false; }

        void FindOnline()
        {
            var flow = GameFlow.I;
            if (!GameKitTransport.Available) { flow?.Toast("سجّل دخول Game Center عشان تلعب أونلاين"); GameCenter.SignIn(); return; }
            var t = GameKitTransport.FindMatch(4);
            void OnState(int st)
            {
                GameKitTransport.MatchState -= OnState;
                if (st != 1) { flow?.Toast(st == 0 ? "تم الإلغاء" : "ما قدرنا نوصل .. جرّب مرة ثانية"); return; }
                HuntNet.Create(t, this, false);
                ShowLobby();
            }
            GameKitTransport.MatchState += OnState;
        }

        /// Who is in; the host starts.
        void ShowLobby()
        {
            if (lobby != null) Destroy(lobby);
            var c = UIKit.MakeCanvas("DK_HuntLobby", 26);
            lobby = c.gameObject;
            var p = UIKit.Panel(c.transform, "Box", new Color(0.035f, 0.06f, 0.11f, 0.92f), "hud/panel");
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 560f));
            var t = UIKit.Label(p.transform, "T", "صيد أونلاين", 58, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Display);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(800f, 80f));
            var list = UIKit.Label(p.transform, "L", "", 40, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Black, false);
            UIKit.Place(list.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(800f, 250f));
            var lt = list.gameObject.AddComponent<LobbyList>(); lt.hunt = this; lt.txt = list;
            var start = UIKit.Button(p.transform, "Start", UIKit.Gold, () => { if (net != null && net.IsHost && net.transport != null) net.HostStart(RoundTime); }, "hud/panel_sharp");
            UIKit.Place((RectTransform)start.transform, new Vector2(0.5f, 0f), new Vector2(160f, 40f), new Vector2(280f, 100f));
            var sl = UIKit.Label(start.transform, "T", "ابدأ", 40, new Color(0.12f, 0.08f, 0.03f), TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(sl.rectTransform);
            lt.start = start.gameObject;
            var leave = UIKit.Button(p.transform, "Leave", new Color(0.26f, 0.28f, 0.32f), LeaveOnline, "hud/panel_sharp");
            UIKit.Place((RectTransform)leave.transform, new Vector2(0.5f, 0f), new Vector2(-160f, 40f), new Vector2(280f, 100f));
            var ll = UIKit.Label(leave.transform, "T", "اطلع", 40, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(ll.rectTransform);
        }

        /// Keeps the lobby list and the start button current.
        class LobbyList : MonoBehaviour
        {
            public Hunt hunt; public Text txt; public GameObject start;
            void Update()
            {
                var n = hunt.net;
                if (n == null) { Destroy(transform.root.gameObject); return; }
                if (n.phase != HuntNet.Phase.Lobby) { Destroy(transform.root.gameObject); return; }
                var rows = new List<string>();
                foreach (var kv in n.names) rows.Add(UIKit.Ar(kv.Value + (kv.Key == n.transport.LocalId ? "  (أنت)" : "")));
                rows.Add(UIKit.Ar(n.IsHost ? "أنت المضيف .. ابدأ لما يكتمل الربع" : "بانتظار المضيف"));
                txt.text = string.Join("\n", rows);
                if (start != null) start.SetActive(n.IsHost && n.names.Count > 1);
            }
        }

        void LeaveOnline()
        {
            if (net != null) net.Leave();
            net = null;
            if (lobby != null) Destroy(lobby);
            lobby = null;
            away = false;
        }

        // ------------------------------------------------------------------ the round
        /// Called by HuntNet when the host starts.
        public void StartOnline(HuntNet n)
        {
            net = n;
            if (lobby != null) Destroy(lobby);
            lobby = null;
            if (running) Restore();
            lane = (n.Slot - 1.5f) * 4.2f;
            StartHunt();
            timeLeft = n.duration;
            // the others, each in their own 4x4 beside us
            foreach (var id in n.order)
            {
                if (id == n.transport.LocalId) continue;
                var go = CarFactory.BuildDisplay(HuntCar, null);
                if (go == null) continue;
                go.name = "Rival_" + id;
                var tag = new GameObject("Name").AddComponent<TextMesh>();
                tag.transform.SetParent(go.transform, false); tag.transform.localPosition = new Vector3(0f, 2.9f, 0f);
                tag.text = UIKit.Ar(n.names.TryGetValue(id, out var nm) ? nm : id); tag.characterSize = 0.12f; tag.fontSize = 48; tag.anchor = TextAnchor.MiddleCenter; tag.color = UIKit.Gold;
                tag.font = UIKit.Black; tag.GetComponent<MeshRenderer>().sharedMaterial = UIKit.Black.material;
                rivals[id] = (go, (n.order.IndexOf(id) - 1.5f) * 4.2f);
            }
            MoveRivals(0f);
        }

        void MoveRivals(float step)
        {
            if (rivals.Count == 0 || cum == null) return;
            float keep = lane;
            var cam = Camera.main;
            foreach (var kv in rivals)
            {
                if (kv.Value.go == null) continue;
                lane = kv.Value.lane;
                OnRoute(s, out var p, out var fw);
                lane = keep;
                p.y = 0.03f;
                kv.Value.go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(fw));
                var dw = kv.Value.go.GetComponent<DisplayWheels>(); if (dw != null) dw.Roll(step);
                var tag = kv.Value.go.transform.Find("Name");
                if (tag != null && cam != null) tag.rotation = Quaternion.LookRotation(tag.position - cam.transform.position);
            }
        }

        public void RemoveRival(string id)
        {
            if (rivals.TryGetValue(id, out var r) && r.go != null) Destroy(r.go);
            rivals.Remove(id);
        }

        void ClearRivals()
        {
            foreach (var r in rivals.Values) if (r.go != null) Destroy(r.go);
            rivals.Clear();
            lane = 0f;
        }

        /// The host says who got a bird. Someone else's bird falls on our screen too.
        public void OnAward(int birdId, bool mine)
        {
            foreach (var b in flying)
            {
                if (b.id != birdId) continue;
                if (!b.dead)
                {
                    b.dead = true; b.vel *= 0.3f;
                    Alive.Remove(b.t);
                    if (b.t != null) Feathers(b.t.position);
                }
                break;
            }
            if (mine) { /* already counted by the host; the popup showed when we fired */ }
        }

        void OnlineTick()
        {
            if (!Online || ui == null) { if (standTxt != null && !Online) standTxt.transform.parent.gameObject.SetActive(false); return; }
            if (standTxt == null)
            {
                var p = UIKit.Panel(ui.transform, "Stand", new Color(0.035f, 0.06f, 0.11f, 0.72f), "hud/panel");
                UIKit.Place(p.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -150f), new Vector2(420f, 230f));
                standTxt = UIKit.Label(p.transform, "T", "", 34, UIKit.Cream, TextAnchor.UpperRight, UIKit.Black, false);
                UIKit.Stretch(standTxt.rectTransform, 18f, 18f, 12f, 12f);
            }
            var rows = new List<(string n, int b, bool me)>();
            foreach (var id in net.order) rows.Add((net.names.TryGetValue(id, out var nm) ? nm : id, net.counts.TryGetValue(id, out var c) ? c : 0, id == net.transport.LocalId));
            rows.Sort((a, b) => b.b.CompareTo(a.b));
            var sb = new System.Text.StringBuilder();
            foreach (var r in rows) { if (sb.Length > 0) sb.Append('\n'); sb.Append(UIKit.Ar(r.n + (r.me ? " (أنت)" : "") + "   " + UIKit.Num(r.b))); }
            standTxt.text = sb.ToString();
        }

        /// The host ended the round: pay by rank, move the hunt rank, show the table.
        public void OnlineEnded(HuntNet n)
        {
            if (!running) return;
            running = false; finished = true;
            int rank = Mathf.Clamp(n.RankOf(n.transport.LocalId), 1, 4);
            int mine = n.MyBirds;
            lastPay = mine * 120L + RankCash[rank - 1];
            Wallet.Add(lastPay, mine);
            HuntRank.Add(n.order.Count > 1 ? RankPoints[rank - 1] : 0);
            if (mine > Best) { try { PlayerPrefs.SetString("dk_hunt_best", mine.ToString()); PlayerPrefs.Save(); } catch { } }
            GameCenter.Report(GameCenter.HuntBirds, mine);
            Sfx.Play(rank == 1 ? "crowd_cheer" : "ui_reward", 0.9f);
            ShowOnlineResults(n, rank, mine);
        }

        void ShowOnlineResults(HuntNet n, int rank, int mine)
        {
            if (ui == null) BuildUI();
            if (sightRt != null) sightRt.gameObject.SetActive(false);
            var p = UIKit.Panel(ui.transform, "Results", new Color(0.07f, 0.06f, 0.05f, 0.94f), "hud/panel");
            resultsPanel = p.gameObject;
            UIKit.Place(p.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 660f));
            var t = UIKit.Label(p.transform, "T", rank == 1 ? "أنت الأول!" : "المركز " + UIKit.Num(rank), 64, UIKit.Gold, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(900f, 90f));
            var rows = new List<(string n, int b)>();
            foreach (var id in n.order) rows.Add((n.names.TryGetValue(id, out var nm) ? nm : id, n.counts.TryGetValue(id, out var c) ? c : 0));
            rows.Sort((a, b) => b.b.CompareTo(a.b));
            var lines = new List<string>();
            for (int i = 0; i < rows.Count; i++) lines.Add(UIKit.Ar(rows[i].n + "   " + UIKit.Num(rows[i].b) + " طير") + "   ." + UIKit.Num(i + 1));
            lines.Add(UIKit.Ar("+" + UIKit.Dig(lastPay) + " كاش     " + HuntRank.NameAr + "  " + UIKit.Num(HuntRank.Points)));
            var l = UIKit.Label(p.transform, "L", string.Join("\n", lines), 40, UIKit.Cream, TextAnchor.UpperCenter, UIKit.Black, false);
            UIKit.Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(920f, 330f));
            var b1 = UIKit.Button(p.transform, "Back", new Color(0.26f, 0.28f, 0.32f), () => { LeaveOnline(); Restore(); finished = false; }, "hud/panel_sharp");
            UIKit.Place((RectTransform)b1.transform, new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(300f, 100f));
            var bl = UIKit.Label(b1.transform, "T", "رجوع", 38, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(bl.rectTransform);
        }
    }

    /// Hunt rank: points from online hunts, and the division they put you in.
    public static class HuntRank
    {
        static readonly (int min, string ar)[] Divisions = { (0, "برونزي"), (100, "فضي"), (250, "ذهبي"), (450, "لؤلؤي"), (700, "أسطورة") };
        public static int Points { get { try { return PlayerPrefs.GetInt("dk_hunt_rp", 0); } catch { return 0; } } }
        public static void Add(int n) { try { PlayerPrefs.SetInt("dk_hunt_rp", Mathf.Max(0, Points + n)); PlayerPrefs.Save(); } catch { } }
        public static string NameAr { get { string s = Divisions[0].ar; foreach (var d in Divisions) if (Points >= d.min) s = d.ar; return s; } }
    }
}

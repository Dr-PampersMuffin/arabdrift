using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DriftKuwait
{
    /// Keeps the last 60 seconds of an online session: every car's state 15 times a second (about 1 KB/s for four
    /// cars, a ring buffer, nothing on disk).
    public class ReplayRecorder : MonoBehaviour
    {
        public NetSession session;
        public const float Hz = 15f, Seconds = 60f;
        public readonly Dictionary<string, List<NetState>> tracks = new Dictionary<string, List<NetState>>();
        public readonly Dictionary<string, string> names = new Dictionary<string, string>();
        float t;

        void Update()
        {
            if (session == null || session.phase != NetSession.Phase.Running) return;
            t -= Time.deltaTime;
            if (t > 0f) return;
            t = 1f / Hz;
            Add(session.transport.LocalId, session.transport.LocalName, session.source.Sample());
            foreach (var p in session.peers.Values) if (p.hasState) Add(p.id, p.name, p.last);
        }

        void Add(string id, string name, NetState s)
        {
            if (!tracks.TryGetValue(id, out var l)) { l = new List<NetState>(); tracks[id] = l; }
            s.t = Time.time; l.Add(s); names[id] = name;
            int max = (int)(Hz * Seconds);
            if (l.Count > max) l.RemoveRange(0, l.Count - max);
        }

        public float Length
        {
            get { float len = 0f; foreach (var l in tracks.Values) if (l.Count > 1) len = Mathf.Max(len, l[l.Count - 1].t - l[0].t); return len; }
        }
    }

    /// Plays a recording back with stand-in cars: follow any player, switch between chase, low and orbit cameras,
    /// slow motion. Tap a name to follow that car.
    public class ReplayPlayer : MonoBehaviour
    {
        public static ReplayPlayer Active { get; private set; }
        ReplayRecorder rec;
        readonly Dictionary<string, GameObject> ghosts = new Dictionary<string, GameObject>();
        readonly List<string> order = new List<string>();
        float t0, t1, cursor; public float speed = 1f; int follow, camMode;
        Camera cam; Canvas ui; Text label;
        public bool Done { get; private set; }

        public static ReplayPlayer Play(ReplayRecorder r, Dictionary<string, string> carIds)
        {
            var go = new GameObject("Replay");
            var p = go.AddComponent<ReplayPlayer>();
            p.rec = r; Active = p;
            p.t0 = float.MaxValue; p.t1 = 0f;
            foreach (var kv in r.tracks)
            {
                if (kv.Value.Count < 2) continue;
                p.t0 = Mathf.Min(p.t0, kv.Value[0].t); p.t1 = Mathf.Max(p.t1, kv.Value[kv.Value.Count - 1].t);
                string id = carIds != null && carIds.TryGetValue(kv.Key, out var c) ? c : "shaheen";
                var ghost = CarFactory.BuildDisplay(id, go.transform);
                p.ghosts[kv.Key] = ghost; p.order.Add(kv.Key);
            }
            p.cursor = p.t0;
            p.cam = new GameObject("ReplayCam").AddComponent<Camera>();
            p.cam.transform.SetParent(go.transform, false);
            p.cam.fieldOfView = 55f; p.cam.depth = 50; p.cam.farClipPlane = 2300f;
            CrowdSystem.ViewOverride = p.cam;
            p.BuildUI();
            return p;
        }

        void BuildUI()
        {
            ui = UIKit.MakeCanvas("DK_Replay", 96);
            label = UIKit.Label(ui.transform, "Who", "", 44, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black);
            UIKit.Place(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200f, 70f));
            void Btn(string txt, Vector2 at, System.Action a)
            {
                var b = UIKit.Button(ui.transform, txt, UIKit.Ink, a, "hud/panel_sharp");
                UIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), at, new Vector2(260f, 96f));
                var l = UIKit.Label(b.transform, "T", txt, 36, UIKit.Cream, TextAnchor.MiddleCenter, UIKit.Black); UIKit.Stretch(l.rectTransform);
            }
            Btn("السيارة التالية", new Vector2(-420f, 50f), () => follow = (follow + 1) % Mathf.Max(1, order.Count));
            Btn("الكاميرا", new Vector2(-140f, 50f), () => camMode = (camMode + 1) % 3);
            Btn("بطيء", new Vector2(140f, 50f), () => speed = speed < 0.9f ? 1f : 0.35f);
            Btn("خروج", new Vector2(420f, 50f), Stop);
        }

        public void Stop()
        {
            Done = true; Active = null;
            if (CrowdSystem.ViewOverride == cam) CrowdSystem.ViewOverride = null;
            if (ui != null) Destroy(ui.gameObject);
            Destroy(gameObject);
        }

        static NetState At(List<NetState> l, float t)
        {
            if (t <= l[0].t) return l[0];
            for (int i = 0; i < l.Count - 1; i++)
                if (l[i + 1].t >= t)
                {
                    float k = Mathf.InverseLerp(l[i].t, l[i + 1].t, t);
                    var s = l[i]; s.pos = Vector3.Lerp(l[i].pos, l[i + 1].pos, k); s.rot = Quaternion.Slerp(l[i].rot, l[i + 1].rot, k); s.t = t;
                    return s;
                }
            return l[l.Count - 1];
        }

        /// Tests: the position the replay shows for this player now.
        public Vector3 PositionOf(string id) => ghosts.TryGetValue(id, out var g) ? g.transform.position : Vector3.zero;
        public float Cursor => cursor;

        void Update()
        {
            if (rec == null || order.Count == 0) { Stop(); return; }
            cursor += Time.unscaledDeltaTime * speed;
            if (cursor > t1) cursor = t0;                       // loops until closed
            foreach (var id in order)
            {
                var s = At(rec.tracks[id], cursor);
                ghosts[id].transform.SetPositionAndRotation(s.pos, s.rot);
            }
            var target = ghosts[order[follow % order.Count]].transform;
            string nm = rec.names.TryGetValue(order[follow % order.Count], out var n) ? n : "";
            label.text = UIKit.Ar("إعادة  •  " + nm + (speed < 0.9f ? "  •  بطيء" : ""));
            Vector3 f = target.forward;
            switch (camMode)
            {
                case 0: cam.transform.position = Vector3.Lerp(cam.transform.position, target.position - f * 7f + Vector3.up * 2.4f, 0.15f); break;
                case 1: cam.transform.position = Vector3.Lerp(cam.transform.position, target.position - f * 5.5f + target.right * 2f + Vector3.up * 0.8f, 0.12f); break;
                default:
                    float a = Time.unscaledTime * 0.35f;
                    cam.transform.position = target.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 11f + Vector3.up * 4f; break;
            }
            cam.transform.LookAt(target.position + Vector3.up * 0.7f);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DriftKuwait
{
    /// The online bird hunt, up to 4 players over Game Center (same transport as the drift rooms, its own messages).
    /// The host (the id that sorts first) starts the round, sends every flock to everyone, and is the judge: a bird
    /// counts for the first player whose hit reaches the host while that bird is still alive and within that
    /// player's range. Everyone sees the same flocks; each player rides in their own 4x4, side by side on the road.
    /// Results pay cash by rank and move the hunt rank points (divisions).
    public class HuntNet : MonoBehaviour
    {
        enum Msg : byte { Start = 40, Flock = 41, Hit = 42, Award = 43, Stand = 44, End = 45, Hello = 46 }
        public enum Phase { Lobby, Running, Results }

        public INetTransport transport;
        public bool headless;                 // tests: a simulated player
        public Hunt hunt;                     // the player's own hunt (null when headless)
        public Phase phase = Phase.Lobby;
        public float duration = Hunt.RoundTime, timeLeft;
        public readonly List<string> order = new List<string>();          // slot order (lanes)
        public readonly Dictionary<string, string> names = new Dictionary<string, string>();
        public readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        public readonly List<(string id, string name, int birds)> standings = new List<(string, string, int)>();
        public int RejectedHits { get; private set; }
        public static HuntNet Main { get; private set; }
        public event Action<Phase> PhaseChanged;

        // the host's book: every bird it has sent, alive or whose
        class BirdRec { public int id; public Vector3 pos, vel; public float born; public string owner; }
        readonly Dictionary<int, BirdRec> book = new Dictionary<int, BirdRec>();
        readonly Dictionary<string, float> lastHitT = new Dictionary<string, float>();
        readonly Dictionary<string, int> hitsInBurst = new Dictionary<string, int>();
        int nextFlock = 1;
        float standT;

        // tests: a simulated player's aim
        public float botAccuracy = 0.5f, botCadence = 0.7f;
        float botT;
        readonly List<int> seen = new List<int>();

        public bool IsHost
        {
            get { foreach (var id in transport.Peers) if (string.CompareOrdinal(id, transport.LocalId) < 0) return false; return true; }
        }
        public int Slot => Mathf.Max(0, order.IndexOf(transport.LocalId));
        public int MyBirds => counts.TryGetValue(transport.LocalId, out var n) ? n : 0;

        public static HuntNet Create(INetTransport t, Hunt hunt, bool headless, Transform parent = null)
        {
            var go = new GameObject(headless ? "HuntNet_Sim_" + t.LocalId : "HuntNet");
            if (parent != null) go.transform.SetParent(parent, false);
            var n = go.AddComponent<HuntNet>();
            n.transport = t; n.hunt = hunt; n.headless = headless;
            t.Received += n.OnReceived; t.PeerJoined += n.OnJoined; t.PeerLeft += n.OnLeft;
            n.names[t.LocalId] = t.LocalName;
            foreach (var p in t.Peers) n.OnJoined(p, p);
            if (!headless) { Main = n; if (hunt != null) hunt.net = n; }
            n.Send(Msg.Hello, w => w.Write(t.LocalName ?? ""), true);
            return n;
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
            if (hunt != null && hunt.net == this) hunt.net = null;
            if (transport != null) { transport.Received -= OnReceived; transport.PeerJoined -= OnJoined; transport.PeerLeft -= OnLeft; }
        }

        public void Leave()
        {
            transport.Leave();
            Destroy(gameObject);
        }

        void OnJoined(string id, string name) { if (!names.ContainsKey(id)) names[id] = name; }
        void OnLeft(string id)
        {
            names.Remove(id);
            if (hunt != null) hunt.RemoveRival(id);
            if (!headless && GameFlow.I != null) GameFlow.I.Toast((names.TryGetValue(id, out var n) ? n : "لاعب") + " طلع");
        }

        void Send(Msg m, Action<BinaryWriter> body, bool reliable)
        {
            using (var ms = new MemoryStream(64))
            using (var w = new BinaryWriter(ms)) { w.Write((byte)m); body(w); w.Flush(); transport.Send(ms.ToArray(), reliable); }
        }

        static void W(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 V(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        // ------------------------------------------------------------------ host: start, flocks, judging
        public void HostStart(float seconds = Hunt.RoundTime)
        {
            if (!IsHost) return;
            var ids = new List<string>(transport.Peers) { transport.LocalId };
            ids.Sort(string.CompareOrdinal);
            Send(Msg.Start, w => { w.Write(seconds); w.Write(ids.Count); foreach (var id in ids) { w.Write(id); w.Write(names.TryGetValue(id, out var n) ? n ?? "" : ""); } }, true);
            Begin(seconds, ids);
        }

        void Begin(float seconds, List<string> ids)
        {
            order.Clear(); order.AddRange(ids);
            counts.Clear(); foreach (var id in ids) counts[id] = 0;
            book.Clear(); lastHitT.Clear(); hitsInBurst.Clear(); seen.Clear(); RejectedHits = 0;
            duration = seconds; timeLeft = seconds; phase = Phase.Running; PhaseChanged?.Invoke(phase);
            if (hunt != null) hunt.StartOnline(this);
        }

        /// Host: a flock goes to everyone (and into the book). Returns its id; birds are id * 32 + index.
        public int SendFlock(Hunt.Kind kind, bool ground, int n, Vector3 centre, Vector3 vel)
        {
            int id = nextFlock++;
            Send(Msg.Flock, w => { w.Write(id); w.Write((byte)kind); w.Write(ground); w.Write((byte)n); W(w, centre); W(w, vel); }, true);
            Book(id, n, centre, vel);
            return id;
        }

        void Book(int flock, int n, Vector3 centre, Vector3 vel)
        {
            for (int i = 0; i < n; i++) book[flock * 32 + i] = new BirdRec { id = flock * 32 + i, pos = centre, vel = vel, born = Time.time };
            for (int i = 0; i < n; i++) seen.Add(flock * 32 + i);
        }

        /// Everyone: I hit this bird. The host judges straight away; the others ask the host.
        public void ClaimHit(int birdId)
        {
            if (phase != Phase.Running) return;
            if (IsHost) Judge(transport.LocalId, birdId);
            else Send(Msg.Hit, w => w.Write(birdId), true);
        }

        void Judge(string who, int birdId)
        {
            if (!book.TryGetValue(birdId, out var b) || b.owner != null) return;                  // unknown or already down: first hit won
            // no more than 5 shots a burst and 3 birds a shot: a phone cannot do better
            float now = Time.time;
            if (!lastHitT.TryGetValue(who, out var lt) || now - lt > 0.25f) hitsInBurst[who] = 0;
            hitsInBurst[who] = (hitsInBurst.TryGetValue(who, out var h) ? h : 0) + 1;
            lastHitT[who] = now;
            if (hitsInBurst[who] > 3) { RejectedHits++; return; }
            // the bird must have been in that player's reach: within 160 m of where the flock was sent (birds fly ~15 m/s)
            if (Vector3.Distance(b.pos + b.vel * Mathf.Min(12f, now - b.born), b.pos) > 220f) { RejectedHits++; return; }
            b.owner = who;
            counts[who] = (counts.TryGetValue(who, out var c) ? c : 0) + 1;
            Send(Msg.Award, w => { w.Write(birdId); w.Write(who); }, true);
            Awarded(birdId, who);
        }

        void Awarded(int birdId, string who)
        {
            if (book.TryGetValue(birdId, out var b)) b.owner = who;
            if (hunt != null) hunt.OnAward(birdId, who == transport.LocalId);
        }

        void PublishStandings()
        {
            standings.Clear();
            foreach (var id in order) standings.Add((id, names.TryGetValue(id, out var n) ? n : id, counts.TryGetValue(id, out var c) ? c : 0));
            standings.Sort((a, b) => b.birds.CompareTo(a.birds));
            var copy = new List<(string, string, int)>(standings);
            Send(Msg.Stand, w => { w.Write(copy.Count); foreach (var s in copy) { w.Write(s.Item1); w.Write(s.Item2 ?? ""); w.Write(s.Item3); } }, true);
        }

        // ------------------------------------------------------------------ receiving
        void OnReceived(string from, byte[] data)
        {
            if (data == null || data.Length < 1 || data[0] < 40 || data[0] > 46) return;   // the drift session's messages
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                var m = (Msg)r.ReadByte();
                switch (m)
                {
                    case Msg.Hello: names[from] = r.ReadString(); break;
                    case Msg.Start:
                    {
                        float secs = r.ReadSingle(); int n = r.ReadInt32(); var ids = new List<string>();
                        for (int i = 0; i < n; i++) { var id = r.ReadString(); var nm = r.ReadString(); ids.Add(id); if (nm.Length > 0) names[id] = nm; }
                        Begin(secs, ids);
                        break;
                    }
                    case Msg.Flock:
                    {
                        int id = r.ReadInt32(); var kind = (Hunt.Kind)r.ReadByte(); bool ground = r.ReadBoolean(); int n = r.ReadByte();
                        var c = V(r); var v = V(r);
                        Book(id, n, c, v);
                        if (hunt != null) hunt.SpawnFromNet(id, kind, ground, n, c, v);
                        break;
                    }
                    case Msg.Hit: if (IsHost) Judge(from, r.ReadInt32()); break;
                    case Msg.Award: { int bid = r.ReadInt32(); string who = r.ReadString(); counts[who] = (counts.TryGetValue(who, out var c) ? c : 0) + 1; Awarded(bid, who); break; }
                    case Msg.Stand:
                    {
                        int n = r.ReadInt32(); standings.Clear();
                        for (int i = 0; i < n; i++) { var id = r.ReadString(); var nm = r.ReadString(); int b = r.ReadInt32(); standings.Add((id, nm, b)); counts[id] = b; }
                        break;
                    }
                    case Msg.End: Finish(); break;
                }
            }
        }

        void Finish()
        {
            if (phase == Phase.Results) return;
            phase = Phase.Results; PhaseChanged?.Invoke(phase);
            if (hunt != null) hunt.OnlineEnded(this);
        }

        /// 1-based rank of a player in the final standings.
        public int RankOf(string id)
        {
            var list = new List<(string id, int b)>(); foreach (var kv in counts) list.Add((kv.Key, kv.Value));
            list.Sort((a, b) => b.b.CompareTo(a.b));
            int i = list.FindIndex(x => x.id == id);
            return i < 0 ? list.Count : i + 1;
        }

        void Update()
        {
            transport.Poll();
            if (phase != Phase.Running) return;
            float dt = Time.deltaTime;
            timeLeft -= dt;
            if (headless && !IsHost)
            {
                // a simulated rival: every so often it shoots at a bird it was sent
                botT -= dt;
                if (botT <= 0f && seen.Count > 0)
                {
                    botT = botCadence * UnityEngine.Random.Range(0.7f, 1.3f);
                    if (UnityEngine.Random.value < botAccuracy) ClaimHit(seen[UnityEngine.Random.Range(0, seen.Count)]);
                }
            }
            if (IsHost)
            {
                // with no player of its own (tests), the host keeps flocks coming
                if (hunt == null) { botT -= dt; if (botT <= 0f) { botT = 2.5f; SendFlock(Hunt.Kind.Duck, false, 8, new Vector3(0f, 20f, 50f), Vector3.right * 10f); } }
                standT -= dt;
                if (standT <= 0f) { standT = 1f; PublishStandings(); }
                if (timeLeft <= 0f) { PublishStandings(); Send(Msg.End, w => { }, true); Finish(); }
            }
        }
    }
}

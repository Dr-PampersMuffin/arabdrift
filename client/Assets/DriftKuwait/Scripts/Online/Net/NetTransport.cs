using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace DriftKuwait
{
    /// How players' packets travel. GameKitTransport is the real thing on iPhone (Game Center, peer to peer);
    /// LoopbackTransport is a fake network inside one process (with lag, jitter and packet loss) so the tests can run
    /// a four-player session on the build machine.
    public interface INetTransport
    {
        string LocalId { get; }
        string LocalName { get; }
        bool Connected { get; }
        IEnumerable<string> Peers { get; }
        void Send(byte[] data, bool reliable);
        void Poll();                                  // deliver queued packets (main thread)
        void Leave();
        event Action<string, byte[]> Received;        // from peer id
        event Action<string, string> PeerJoined;      // id, display name
        event Action<string> PeerLeft;
    }

    // ------------------------------------------------------------------------------------------------ Game Center
    public class GameKitTransport : INetTransport
    {
        public static event Action<int> MatchState;   // 1 found, 0 cancelled, <0 failed
        static GameKitTransport current;

        delegate void MatchCb(int state);
        delegate void DataCb(IntPtr player, IntPtr data, int len);
        delegate void PeerCb(IntPtr player, IntPtr name, int connected);

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void dk_gc_callbacks(MatchCb a, DataCb b, PeerCb c);
        [DllImport("__Internal")] static extern void dk_gc_find_match(int minPlayers, int maxPlayers);
        [DllImport("__Internal")] static extern int dk_gc_send(byte[] data, int len, int reliable);
        [DllImport("__Internal")] static extern string dk_gc_local_id();
        [DllImport("__Internal")] static extern string dk_gc_local_name();
        [DllImport("__Internal")] static extern void dk_gc_leave();
#else
        static void dk_gc_callbacks(MatchCb a, DataCb b, PeerCb c) { }
        static void dk_gc_find_match(int minPlayers, int maxPlayers) { }
        static int dk_gc_send(byte[] data, int len, int reliable) => 0;
        static string dk_gc_local_id() => "editor";
        static string dk_gc_local_name() => "Editor";
        static void dk_gc_leave() { }
#endif

        readonly Dictionary<string, string> peers = new Dictionary<string, string>();
        readonly Queue<Action> inbox = new Queue<Action>();
        public string LocalId { get; private set; }
        public string LocalName { get; private set; }
        public bool Connected { get; private set; }
        public IEnumerable<string> Peers => peers.Keys;
        public event Action<string, byte[]> Received;
        public event Action<string, string> PeerJoined;
        public event Action<string> PeerLeft;

        // kept alive for as long as the native side holds them
        static readonly MatchCb matchCb = OnMatch;
        static readonly DataCb dataCb = OnData;
        static readonly PeerCb peerCb = OnPeer;

        public static bool Available => Application.platform == RuntimePlatform.IPhonePlayer && GameCenter.SignedIn;

        /// Opens Apple's matchmaker (invite friends or auto-match). The transport is usable once MatchState reports 1.
        public static GameKitTransport FindMatch(int maxPlayers = 4)
        {
            current = new GameKitTransport { LocalId = dk_gc_local_id(), LocalName = dk_gc_local_name() };
            dk_gc_callbacks(matchCb, dataCb, peerCb);
            dk_gc_find_match(2, Mathf.Clamp(maxPlayers, 2, 4));
            return current;
        }

        [AOT.MonoPInvokeCallback(typeof(MatchCb))]
        static void OnMatch(int state)
        {
            var c = current; if (c == null) return;
            lock (c.inbox) c.inbox.Enqueue(() => { c.Connected = state == 1; MatchState?.Invoke(state); });
        }

        [AOT.MonoPInvokeCallback(typeof(DataCb))]
        static void OnData(IntPtr player, IntPtr data, int len)
        {
            var c = current; if (c == null || len <= 0) return;
            string id = Marshal.PtrToStringAnsi(player);
            var buf = new byte[len]; Marshal.Copy(data, buf, 0, len);
            lock (c.inbox) c.inbox.Enqueue(() => c.Received?.Invoke(id, buf));
        }

        [AOT.MonoPInvokeCallback(typeof(PeerCb))]
        static void OnPeer(IntPtr player, IntPtr name, int connected)
        {
            var c = current; if (c == null) return;
            string id = Marshal.PtrToStringAnsi(player);
            string nm = name != IntPtr.Zero ? Marshal.PtrToStringUTF8(name) : id;
            lock (c.inbox) c.inbox.Enqueue(() =>
            {
                if (connected == 1) { if (!c.peers.ContainsKey(id)) { c.peers[id] = nm; c.PeerJoined?.Invoke(id, nm); } }
                else if (c.peers.Remove(id)) c.PeerLeft?.Invoke(id);
            });
        }

        public void Send(byte[] data, bool reliable) { if (Connected) dk_gc_send(data, data.Length, reliable ? 1 : 0); }

        public void Poll()
        {
            while (true)
            {
                Action a;
                lock (inbox) { if (inbox.Count == 0) break; a = inbox.Dequeue(); }
                a();
            }
        }

        public void Leave() { dk_gc_leave(); Connected = false; peers.Clear(); if (current == this) current = null; }
    }

    // ------------------------------------------------------------------------------------------------ test network
    /// A fake network for tests: every endpoint in one hub, packets delivered after latency + jitter, unreliable ones
    /// sometimes dropped.
    public class LoopbackHub
    {
        public float latency = 0.08f, jitter = 0.03f, loss = 0.02f;
        readonly List<LoopbackTransport> ends = new List<LoopbackTransport>();
        readonly List<(float at, LoopbackTransport to, string from, byte[] data)> flying = new List<(float, LoopbackTransport, string, byte[])>();
        readonly System.Random rnd = new System.Random(42);

        public LoopbackTransport Join(string id, string name)
        {
            var t = new LoopbackTransport(this, id, name);
            foreach (var e in ends) { e.Add(id, name); t.Add(e.LocalId, e.LocalName); }
            ends.Add(t);
            return t;
        }

        internal void Leave(LoopbackTransport t)
        {
            ends.Remove(t);
            foreach (var e in ends) e.Remove(t.LocalId);
        }

        internal void Send(LoopbackTransport from, byte[] data, bool reliable)
        {
            foreach (var e in ends)
            {
                if (e == from) continue;
                if (!reliable && rnd.NextDouble() < loss) continue;
                float delay = latency + (float)(rnd.NextDouble() * 2 - 1) * jitter;
                flying.Add((Time.unscaledTime + delay, e, from.LocalId, (byte[])data.Clone()));
            }
        }

        public void Pump()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < flying.Count; i++)
                if (flying[i].at <= now) { var f = flying[i]; flying.RemoveAt(i--); if (ends.Contains(f.to)) f.to.Deliver(f.from, f.data); }
        }
    }

    public class LoopbackTransport : INetTransport
    {
        readonly LoopbackHub hub;
        readonly Dictionary<string, string> peers = new Dictionary<string, string>();
        public string LocalId { get; }
        public string LocalName { get; }
        public bool Connected { get; private set; } = true;
        public IEnumerable<string> Peers => peers.Keys;
        public event Action<string, byte[]> Received;
        public event Action<string, string> PeerJoined;
        public event Action<string> PeerLeft;

        internal LoopbackTransport(LoopbackHub h, string id, string name) { hub = h; LocalId = id; LocalName = name; }
        internal void Add(string id, string name) { peers[id] = name; PeerJoined?.Invoke(id, name); }
        internal void Remove(string id) { if (peers.Remove(id)) PeerLeft?.Invoke(id); }
        internal void Deliver(string from, byte[] data) { if (Connected) Received?.Invoke(from, data); }
        public void Send(byte[] data, bool reliable) { if (Connected) hub.Send(this, data, reliable); }
        public void Poll() { }
        public void Leave() { Connected = false; hub.Leave(this); peers.Clear(); }
    }
}

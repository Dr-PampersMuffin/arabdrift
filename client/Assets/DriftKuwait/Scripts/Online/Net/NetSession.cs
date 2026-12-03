using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DriftKuwait
{
    /// One car's state on the wire (~60 bytes, sent 15 times a second, unreliable).
    public struct NetState
    {
        public float t;
        public Vector3 pos, vel;
        public Quaternion rot;
        public float steer, throttle, rpm, drift, rearSkid, frontSkid, boost, body;
        public int gear;
        public byte flags;          // 1 lights, 2 braking, 4 nitro
        public ushort tyres;        // four 4-bit tyre stages

        public void Write(BinaryWriter w)
        {
            w.Write(t); w.Write(pos.x); w.Write(pos.y); w.Write(pos.z);
            w.Write((short)(rot.x * 32767f)); w.Write((short)(rot.y * 32767f)); w.Write((short)(rot.z * 32767f)); w.Write((short)(rot.w * 32767f));
            w.Write(vel.x); w.Write(vel.y); w.Write(vel.z);
            w.Write((sbyte)Mathf.Clamp(steer, -127f, 127f)); w.Write((byte)(Mathf.Clamp01(throttle) * 255f));
            w.Write((ushort)Mathf.Clamp(rpm, 0f, 65535f)); w.Write((sbyte)gear); w.Write((short)(Mathf.Clamp(drift, -300f, 300f) * 100f));
            w.Write((byte)(Mathf.Clamp01(rearSkid) * 255f)); w.Write((byte)(Mathf.Clamp01(frontSkid) * 255f)); w.Write((byte)(Mathf.Clamp01(boost) * 255f));
            w.Write((byte)(Mathf.Clamp01(body) * 255f)); w.Write(flags); w.Write(tyres);
        }

        public static NetState Read(BinaryReader r)
        {
            var s = new NetState { t = r.ReadSingle(), pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
            s.rot = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f).normalized;
            s.vel = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            s.steer = r.ReadSByte(); s.throttle = r.ReadByte() / 255f; s.rpm = r.ReadUInt16(); s.gear = r.ReadSByte(); s.drift = r.ReadInt16() / 100f;
            s.rearSkid = r.ReadByte() / 255f; s.frontSkid = r.ReadByte() / 255f; s.boost = r.ReadByte() / 255f; s.body = r.ReadByte() / 255f;
            s.flags = r.ReadByte(); s.tyres = r.ReadUInt16();
            return s;
        }

        public bool Drifting => Mathf.Abs(drift) > 18f && vel.magnitude * 3.6f > 28f;
    }

    /// Where a session's own car state comes from: the player's car, or (tests) a scripted car.
    public interface INetCarSource
    {
        string CarId { get; }
        Color Paint { get; }
        NetState Sample();
    }

    public class PlayerCarSource : INetCarSource
    {
        readonly DriftCarController car;
        public PlayerCarSource(DriftCarController c) { car = c; }
        public string CarId => car != null && car.GetComponent<CarSpecTag>() is CarSpecTag t ? t.id : "shaheen";
        public Color Paint => car != null && car.GetComponent<CarSpecTag>() is CarSpecTag t ? t.paint : Color.white;
        public NetState Sample()
        {
            var s = new NetState { t = Time.time, pos = car.transform.position, rot = car.transform.rotation, vel = car.Body.linearVelocity,
                                   throttle = car.ThrottleInput, rpm = car.Rpm, gear = car.Gear, drift = car.DriftAngle, boost = car.Boost };
            float rs = 0f, fs = 0f; int rn = 0, fn = 0;
            foreach (var w in car.wheels) { if (w.front) { fs += w.skid; fn++; } else { rs += w.skid; rn++; } }
            s.rearSkid = rn > 0 ? rs / rn : 0f; s.frontSkid = fn > 0 ? fs / fn : 0f;
            s.steer = car.wheels.Length > 0 && car.wheels[0].visual != null ? Mathf.DeltaAngle(0f, car.wheels[0].visual.localEulerAngles.y) : 0f;
            var tw = car.GetComponent<TyreWear>(); if (tw != null) for (int i = 0; i < 4; i++) s.tyres |= (ushort)(tw.Stage(i) << (i * 4));
            var dm = car.GetComponent<VehicleDamage>(); s.body = dm != null ? dm.Body : 1f;
            if (CarLights.NightMode) s.flags |= 1;
            return s;
        }
    }

    /// An online session for 2-4 players at the dallah roundabout: everyone drives their own car with full local
    /// physics and sends its state; the others are drawn from those states (RemoteCar, smoothed). The host (the
    /// player whose id sorts first) starts the session, keeps time, checks every score against what that player's
    /// car was actually seen doing, and publishes the standings. Chasing someone close in the same slide is a tandem
    /// (x1.5 for the chaser, x1.2 for the leader). Players can leave and rejoin; a replay of the last 60 s is kept.
    public class NetSession : MonoBehaviour
    {
        public enum Phase { Lobby, Countdown, Running, Results }
        enum Msg : byte { Hello = 1, State = 2, Score = 3, Start = 4, Standings = 5, End = 6, Bye = 7 }

        public class Peer
        {
            public string id, name, crew = "", carId = "shaheen";
            public Color paint = Color.white;
            public readonly List<NetState> buf = new List<NetState>();
            public RemoteCar car;
            public float reported, validated, allowance, lastScoreT;
            public float claimed;
            public float lastSenderT = float.MinValue, clockOffset; public bool hasOffset;                                  // what the player said, before the host's check
            public bool tandem, flagged;
            public NetState last; public bool hasState;
        }

        public static NetSession Main { get; private set; }     // the session the player sees (null when offline)
        public INetTransport transport;
        public INetCarSource source;
        public bool headless;                                   // tests: a simulated player (no visuals)
        public string crew = "";
        public Phase phase = Phase.Lobby;
        public float duration = 180f, timeLeft;
        public readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
        public float myScore; public bool myTandem;
        public readonly List<(string id, string name, float score)> standings = new List<(string, string, float)>();
        public ReplayRecorder replay;
        public int RejectedScores { get; private set; }
        /// Tests only: a cheating player adds this to every score it reports.
        public float cheatAdd;
        public event Action<Phase> PhaseChanged;

        float sendT, scoreT, standT, countdown, combo = 1f, comboT;
        public float Countdown => countdown;
        public bool IsHost
        {
            get
            {
                foreach (var id in peers.Keys) if (string.CompareOrdinal(id, transport.LocalId) < 0) return false;
                return true;
            }
        }

        public static NetSession Create(INetTransport t, INetCarSource src, bool headless, Transform parent = null)
        {
            var go = new GameObject(headless ? "NetSession_Sim_" + t.LocalId : "NetSession");
            if (parent != null) go.transform.SetParent(parent, false);
            var s = go.AddComponent<NetSession>();
            s.transport = t; s.source = src; s.headless = headless;
            t.Received += s.OnReceived; t.PeerJoined += s.OnPeerJoined; t.PeerLeft += s.OnPeerLeft;
            foreach (var p in t.Peers) s.OnPeerJoined(p, p);
            if (!headless) { Main = s; s.replay = go.AddComponent<ReplayRecorder>(); s.replay.session = s; }
            s.SendHello();
            return s;
        }

        void OnDestroy()
        {
            if (Main == this) Main = null;
            if (transport != null) { transport.Received -= OnReceived; transport.PeerJoined -= OnPeerJoined; transport.PeerLeft -= OnPeerLeft; }
            foreach (var p in peers.Values) if (p.car != null) Destroy(p.car.gameObject);
        }

        public void Leave()
        {
            Send(Msg.Bye, w => { }, true);
            transport.Leave();
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------ sending
        void Send(Msg m, Action<BinaryWriter> body, bool reliable)
        {
            using (var ms = new MemoryStream(96))
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)m); body(w); w.Flush();
                transport.Send(ms.ToArray(), reliable);
            }
        }

        void SendHello()
        {
            var c = source.Paint;
            Send(Msg.Hello, w => { w.Write(transport.LocalName ?? ""); w.Write(crew ?? ""); w.Write(source.CarId); w.Write(c.r); w.Write(c.g); w.Write(c.b); }, true);
        }

        /// Host: everyone to the roundabout, countdown, go.
        public void HostStart(float seconds = 180f)
        {
            if (!IsHost) return;
            var order = new List<string>(peers.Keys) { transport.LocalId };
            order.Sort(string.CompareOrdinal);
            Send(Msg.Start, w => { w.Write(seconds); w.Write(order.Count); foreach (var id in order) w.Write(id); }, true);
            BeginCountdown(seconds, order);
        }

        void BeginCountdown(float seconds, List<string> order)
        {
            duration = seconds; timeLeft = seconds; countdown = 3f; myScore = 0f; combo = 1f;
            foreach (var p in peers.Values) { p.reported = p.validated = p.allowance = 0f; p.flagged = false; }
            phase = Phase.Countdown; PhaseChanged?.Invoke(phase);
            int slot = Mathf.Max(0, order.IndexOf(transport.LocalId));
            if (!headless && GameFlow.I != null && GameFlow.I.car != null)
            {
                // four starting slots round the ring road, nose along the circle
                float a = slot * Mathf.PI * 0.5f + 0.4f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 23f + Vector3.up * 0.6f;
                Vector3 fwd = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                var car = GameFlow.I.car.GetComponent<DriftCarController>();
                car.transform.SetPositionAndRotation(p, Quaternion.LookRotation(fwd));
                car.Body.linearVelocity = Vector3.zero; car.Body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
            }
        }

        // ------------------------------------------------------------------ receiving
        void OnPeerJoined(string id, string name)
        {
            if (id == transport.LocalId || peers.ContainsKey(id)) return;
            peers[id] = new Peer { id = id, name = name };
            SendHello();                                         // so the newcomer learns who we are
        }

        void OnPeerLeft(string id)
        {
            if (!peers.TryGetValue(id, out var p)) return;
            if (p.car != null) Destroy(p.car.gameObject);
            peers.Remove(id);
            if (!headless && GameFlow.I != null) GameFlow.I.Toast(p.name + " طلع");
        }

        void OnReceived(string from, byte[] data)
        {
            if (data == null || data.Length < 1) return;
            if (!peers.TryGetValue(from, out var p))
            {
                // only a Hello introduces a player; late packets from someone who just left must not bring them back
                if ((Msg)data[0] != Msg.Hello) return;
                OnPeerJoined(from, from); p = peers[from];
            }
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                var m = (Msg)r.ReadByte();
                switch (m)
                {
                    case Msg.Hello:
                        p.name = r.ReadString(); p.crew = r.ReadString(); p.carId = r.ReadString();
                        p.paint = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        if (!headless && p.car == null) p.car = RemoteCar.Spawn(p, transform);
                        else if (p.car != null) p.car.SetLabel(p.name, p.crew);
                        break;
                    case Msg.State:
                    {
                        var s = NetState.Read(r);
                        if (s.t <= p.lastSenderT) break;                       // late and out of order: a newer state is already here
                        p.lastSenderT = s.t;
                        // Our clock for that moment: the sender's time plus the smallest offset seen (clocks differ; the
                        // smallest offset is the fastest delivery), so states keep their real spacing despite jitter.
                        float off = Time.time - s.t;
                        p.clockOffset = !p.hasOffset ? off : Mathf.Min(off, p.clockOffset + 0.004f);
                        p.hasOffset = true;
                        s.t = s.t + p.clockOffset;
                        if (p.hasState && phase == Phase.Running)
                        {
                            // what this car could honestly have scored since its last state (host check)
                            float dt = Mathf.Clamp(s.t - p.last.t, 0f, 0.5f);
                            p.allowance += dt * MaxRate(s) * 1.35f;
                        }
                        p.last = s; p.hasState = true;
                        p.buf.Add(s); if (p.buf.Count > 40) p.buf.RemoveAt(0);
                        break;
                    }
                    case Msg.Score:
                    {
                        float sc = r.ReadSingle(); p.tandem = r.ReadBoolean(); p.claimed = sc;
                        if (IsHost)
                        {
                            // a jump bigger than the car's driving allows is refused and capped
                            float allowedNow = p.validated + p.allowance + 200f;
                            if (sc > allowedNow) { p.flagged = true; RejectedScores++; sc = allowedNow; }
                            p.validated = Mathf.Max(p.validated, sc); p.allowance = 0f;
                        }
                        p.reported = sc; p.lastScoreT = Time.time;
                        break;
                    }
                    case Msg.Start:
                    {
                        float secs = r.ReadSingle(); int n = r.ReadInt32(); var order = new List<string>();
                        for (int i = 0; i < n; i++) order.Add(r.ReadString());
                        BeginCountdown(secs, order);
                        break;
                    }
                    case Msg.Standings:
                    {
                        int n = r.ReadInt32(); standings.Clear();
                        for (int i = 0; i < n; i++) standings.Add((r.ReadString(), r.ReadString(), r.ReadSingle()));
                        break;
                    }
                    case Msg.End:
                        phase = Phase.Results; PhaseChanged?.Invoke(phase);
                        break;
                    case Msg.Bye:
                        OnPeerLeft(from);
                        break;
                }
            }
        }

        /// The most points per second a car in this state can earn (same formula as our own scoring, combo maxed).
        public static float MaxRate(NetState s) => s.Drifting ? Rate(Mathf.Abs(s.drift), s.vel.magnitude * 3.6f) * 4f * 1.5f : 0f;
        static float Rate(float angle, float kmh) => Mathf.Clamp(angle, 0f, 75f) * 1.6f + Mathf.Clamp(kmh, 0f, 160f) * 0.9f;

        // ------------------------------------------------------------------ the loop
        void Update()
        {
            transport.Poll();
            float dt = Time.deltaTime;
            var me = source.Sample();

            sendT -= dt;
            if (sendT <= 0f) { sendT = 1f / 15f; Send(Msg.State, w => me.Write(w), false); }

            if (phase == Phase.Countdown)
            {
                countdown -= dt;
                if (countdown <= 0f) { phase = Phase.Running; PhaseChanged?.Invoke(phase); }
            }
            else if (phase == Phase.Running)
            {
                timeLeft -= dt;
                // own score: angle and speed while sliding, a combo that builds, tandem bonuses
                myTandem = false; bool chased = false;
                if (me.Drifting)
                    foreach (var p in peers.Values)
                    {
                        if (!p.hasState || !p.last.Drifting || Time.time - p.last.t > 0.6f) continue;
                        Vector3 lp = p.last.pos + p.last.vel * Mathf.Min(0.3f, Time.time - p.last.t + 0.05f);   // where they are now, not when they sent it
                        Vector3 d = me.pos - lp; float dist = d.magnitude;
                        if (dist < 1.5f || dist > 9f || Mathf.Sign(me.drift) != Mathf.Sign(p.last.drift)) continue;
                        if (Vector3.Dot(d, p.last.vel.normalized) < 0f) myTandem = true; else chased = true;
                    }
                if (me.Drifting)
                {
                    comboT += dt; if (comboT > 2f) { combo = Mathf.Min(4f, combo + 0.5f); comboT = 0f; }
                    myScore += dt * Rate(Mathf.Abs(me.drift), me.vel.magnitude * 3.6f) * combo * (myTandem ? 1.5f : chased ? 1.2f : 1f);
                }
                else { comboT = 0f; combo = Mathf.Max(1f, combo - dt * 1.5f); }

                scoreT -= dt;
                if (scoreT <= 0f) { scoreT = 0.5f; myScore += cheatAdd; float s = myScore; bool tnd = myTandem; Send(Msg.Score, w => { w.Write(s); w.Write(tnd); }, false); }

                if (IsHost)
                {
                    standT -= dt;
                    if (standT <= 0f) { standT = 1f; PublishStandings(); }
                    if (timeLeft <= 0f) { PublishStandings(); Send(Msg.End, w => { }, true); phase = Phase.Results; PhaseChanged?.Invoke(phase); }
                }
            }

            if (!headless)
                foreach (var p in peers.Values) if (p.car != null) p.car.Tick(p);
        }

        void PublishStandings()
        {
            standings.Clear();
            standings.Add((transport.LocalId, transport.LocalName, myScore));
            foreach (var p in peers.Values) standings.Add((p.id, p.name, p.validated));
            standings.Sort((a, b) => b.score.CompareTo(a.score));
            var copy = new List<(string, string, float)>(standings);
            Send(Msg.Standings, w => { w.Write(copy.Count); foreach (var s in copy) { w.Write(s.Item1); w.Write(s.Item2 ?? ""); w.Write(s.Item3); } }, true);
        }
    }

    /// Tests: a scripted car drifting round the dallah roundabout (radius, speed, phase), optionally sitting a few
    /// metres behind another one to make a tandem.
    public class SimCarSource : INetCarSource
    {
        public float radius = 23f, speedKmh = 62f, phase, drift = 32f;
        public string CarId { get; set; } = "faris";
        public Color Paint { get; set; } = new Color(0.2f, 0.3f, 0.7f);
        public NetState Sample()
        {
            float v = speedKmh / 3.6f, w = v / radius, a = phase + Time.time * w;
            Vector3 pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius + Vector3.up * 0.1f;
            Vector3 vel = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * v;
            Quaternion rot = Quaternion.LookRotation(Quaternion.Euler(0f, -drift, 0f) * vel.normalized);   // nose pointing in, tail out
            return new NetState { t = Time.time, pos = pos, vel = vel, rot = rot, drift = drift, rearSkid = 0.85f, frontSkid = 0.2f, rpm = 6200f, throttle = 1f, gear = 3, body = 1f };
        }
    }

    /// Which car spec a built car is (for the online Hello).
    public class CarSpecTag : MonoBehaviour { public string id; public Color paint = Color.white; }
}

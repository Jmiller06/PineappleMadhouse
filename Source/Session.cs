using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using LiteNetLib;
using LiteNetLib.Utils;
using Microsoft.Xna.Framework;

namespace PineappleMadhouse
{
    enum Msg : byte { Hello = 1, State, Fire, Swing, Welcome = 10, Snapshot, Event }

    static class NetX
    {
        public const string Key = "pineapple-madhouse-1";
        public static void Put(this NetDataWriter w, Vector3 v) { w.Put(v.X); w.Put(v.Y); w.Put(v.Z); }
        public static Vector3 GetV3(this NetDataReader r) => new Vector3(r.GetFloat(), r.GetFloat(), r.GetFloat());
        public static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
        public static string CleanName(string n)
        {
            n = (n ?? "").Trim().ToUpperInvariant();
            var sb = new System.Text.StringBuilder();
            foreach (char c in n) if (c >= 32 && c < 96 && sb.Length < 14) sb.Append(c);
            return sb.Length == 0 ? "PLAYER" : sb.ToString();
        }
        public static string CleanMapName(string n)
        {
            n = (n ?? "").Trim().ToUpperInvariant();
            var sb = new System.Text.StringBuilder();
            foreach (char c in n) if (c >= 32 && c < 96 && sb.Length < 24) sb.Append(c);
            return sb.Length == 0 ? "UNTITLED" : sb.ToString();
        }
    }

    /// <summary>What the game talks to. The host and a joining client look the same from the outside.</summary>
    public abstract class Session
    {
        public Level Level { get; protected set; }
        public readonly Queue<GameEvent> Events = new Queue<GameEvent>();
        public int LocalId = -1;
        public string Error;          // set when the session is dead
        public string Notice;         // non-fatal info for the HUD
        public float NoticeLeft = float.PositiveInfinity; // seconds the notice stays up
        public bool ShowNotice => Notice != null && NoticeLeft > 0;
        /// <summary>One bit per level pickup, set while it is there to grab.</summary>
        public ulong PickupsUp = ulong.MaxValue;
        /// <summary>Items players dropped when they died.</summary>
        public List<Drop> Drops = new List<Drop>();
        /// <summary>Rockets in flight.</summary>
        public List<Rocket> Rockets = new List<Rocket>();
        protected void Say(string notice, float seconds) { Notice = notice; NoticeLeft = seconds; }
        public abstract bool IsHost { get; }
        public abstract IList<Player> Players { get; }
        public abstract bool Ended { get; }
        public Player Local { get { var ps = Players; for (int i = 0; i < ps.Count; i++) if (ps[i].Id == LocalId) return ps[i]; return null; } }
        public Player Find(int id) { var ps = Players; for (int i = 0; i < ps.Count; i++) if (ps[i].Id == id) return ps[i]; return null; }
        public abstract void Update(float dt);
        public abstract void Fire(Vector3 from, Vector3 to, int victimId, HitZone zone, Weapon weapon = Weapon.Rifle);
        public abstract void Swing(int victimId);
        public abstract void Close();
        public virtual void AddBot() { }
        public virtual void RemoveBot() { }
        public virtual void EndGame() { }
        public virtual void Restart() { }
    }

    public class HostSession : Session
    {
        public readonly Match Match;
        readonly NetManager net;
        readonly NetDataWriter w = new NetDataWriter();
        float sendTimer;

        public override bool IsHost => true;
        public override IList<Player> Players => Match.Players;
        public override bool Ended => Match.Ended;

        public readonly string Version;

        readonly byte[] packedMap;

        /// <summary>The router port opening, when this host asked for it (null otherwise).</summary>
        public PortForward Forward { get; private set; }

        public HostSession(string name, int port, bool networked = true, int seed = 0, string version = null, MapData map = null, bool upnp = false)
        {
            Version = version ?? GameVersion.Current;
            map = map ?? MapData.Madhouse();
            Level = new Level(map);
            packedMap = map.Pack();
            Match = new Match(Level, seed);
            Drops = Match.Drops; Rockets = Match.Rockets;
            LocalId = Match.AddPlayer(NetX.CleanName(name), false).Id;
            if (!networked) return;
            var l = new EventBasedNetListener();
            l.ConnectionRequestEvent += req =>
            {
                // A host only lets in players on the same version, and tells the others which one it has.
                string key = null, theirs = null;
                try { key = req.Data.GetString(64); theirs = req.Data.GetString(32); } catch (Exception) { }
                int humans = Match.Players.Count - Match.BotCount;
                var no = new NetDataWriter();
                if (key != NetX.Key) req.Reject();
                else if (theirs != Version)
                {
                    // Old guests read this reply too, so its layout must never change.
                    no.Put((byte)2); no.Put(Version); req.Reject(no);
                    string who = theirs == null ? "UNKNOWN" : NetX.CleanMapName(theirs);
                    Say(GameVersion.Compare(theirs, Version) < 0
                        ? "A PLAYER ON OLD VERSION " + who + " TRIED TO JOIN. THEY NEED TO RESTART TO UPDATE."
                        : "A PLAYER ON NEWER VERSION " + who + " TRIED TO JOIN. RESTART YOUR GAME TO UPDATE.", 8);
                }
                else if (humans >= Tuning.MaxPlayers) { no.Put((byte)1); req.Reject(no); }
                else req.Accept();
            };
            l.PeerDisconnectedEvent += (peer, info) => { if (peer.Tag is Player p) Match.RemovePlayer(p); };
            l.NetworkReceiveEvent += (peer, r, ch, dm) => { try { Receive(peer, r); } catch (Exception) { peer.Disconnect(); } };
            net = new NetManager(l) { AutoRecycle = true, DisconnectTimeout = 8000 };
            if (!net.Start(port)) { net = null; Notice = "PORT " + port + " IS BUSY - NOBODY CAN JOIN"; }
            else if (upnp) Forward = new PortForward(port);
        }

        void Receive(NetPeer peer, NetDataReader r)
        {
            Msg m = (Msg)r.GetByte();
            Player p = peer.Tag as Player;
            if (m == Msg.Hello)
            {
                if (p != null) return;
                // Bots only fill empty slots, so one makes way for a real player.
                if (Match.Players.Count >= Tuning.MaxPlayers) Match.RemoveBot();
                p = Match.AddPlayer(NetX.CleanName(r.GetString(32)), false);
                if (p == null) { peer.Disconnect(); return; }
                p.Peer = peer; peer.Tag = p;
                w.Reset(); w.Put((byte)Msg.Welcome); w.Put((byte)p.Id); w.PutBytesWithLength(packedMap);
                peer.Send(w, DeliveryMethod.ReliableOrdered);
                return;
            }
            if (p == null) return;
            switch (m)
            {
                case Msg.State:
                {
                    byte seq = r.GetByte(); Vector3 pos = r.GetV3(); float yaw = r.GetFloat(), pitch = r.GetFloat(); byte wpn = r.GetByte(); byte bits = r.GetByte();
                    if (seq != p.SpawnSeq || !p.Alive || !NetX.Finite(pos) || !float.IsFinite(yaw) || !float.IsFinite(pitch)) break;
                    p.Pos = pos; p.Yaw = yaw; p.Pitch = pitch;
                    p.Weapon = wpn == 1 ? Weapon.Shillelagh : wpn == 2 && p.SmgAmmo > 0 ? Weapon.Smg : wpn == 3 && p.RocketAmmo > 0 ? Weapon.Rocket : Weapon.Rifle;
                    p.Thrust = (bits & 1) != 0 && p.Boots;
                    break;
                }
                case Msg.Fire:
                {
                    Vector3 from = r.GetV3(), to = r.GetV3(); int victim = r.GetSByte(); HitZone zone = (HitZone)r.GetByte();
                    byte wb = r.GetByte();
                    Weapon wpn = wb == (byte)Weapon.Smg ? Weapon.Smg : wb == (byte)Weapon.Rocket ? Weapon.Rocket : Weapon.Rifle;
                    if (NetX.Finite(from) && NetX.Finite(to) && zone <= HitZone.Limb) Match.HandleShot(p, from, to, victim, zone, wpn);
                    break;
                }
                case Msg.Swing:
                    Match.HandleSwing(p, r.GetSByte());
                    break;
            }
        }

        public override void Update(float dt)
        {
            net?.PollEvents();
            NoticeLeft -= dt;
            Match.Tick(dt);
            PickupsUp = Match.PickupsUp;
            foreach (var e in Match.Events)
            {
                Events.Enqueue(e);
                if (net == null) continue;
                w.Reset(); w.Put((byte)Msg.Event); w.Put((byte)e.Type); w.Put((sbyte)e.A); w.Put((sbyte)e.B); w.Put(e.Kind); w.Put(e.P1); w.Put(e.P2);
                net.SendToAll(w, DeliveryMethod.ReliableOrdered);
            }
            Match.Events.Clear();

            sendTimer -= dt;
            if (net != null && sendTimer <= 0 && net.ConnectedPeersCount > 0)
            {
                sendTimer = 1f / 30f;
                w.Reset(); w.Put((byte)Msg.Snapshot); w.Put(Match.Ended); w.Put((byte)Match.Players.Count);
                foreach (var p in Match.Players)
                {
                    w.Put((byte)p.Id); w.Put((byte)((p.Alive ? 1 : 0) | (p.IsBot ? 2 : 0) | ((int)p.Weapon << 2) | (p.Boots ? 16 : 0) | (p.Thrust ? 32 : 0)));
                    w.Put((byte)p.Health); w.Put((byte)p.Armor); w.Put((short)p.Kills); w.Put((short)p.Deaths); w.Put(p.SpawnSeq);
                    w.Put(p.Pos); w.Put(p.Yaw); w.Put(p.Pitch); w.Put(p.Name, 16);
                }
                w.Put(PickupsUp);
                w.Put((byte)Match.Drops.Count);
                foreach (var d in Match.Drops) { w.Put((byte)d.Kind); w.Put(d.Pos); w.Put(d.TimeLeft); }
                w.Put((byte)Math.Min(255, Match.Rockets.Count));
                for (int i = 0; i < Match.Rockets.Count && i < 255; i++) { w.Put(Match.Rockets[i].Pos); w.Put(Match.Rockets[i].Vel); }
                w.Put(Match.BarrelsUp);
                net.SendToAll(w, DeliveryMethod.Sequenced);
            }
        }

        public override void Fire(Vector3 from, Vector3 to, int victimId, HitZone zone, Weapon weapon = Weapon.Rifle) => Match.HandleShot(Local, from, to, victimId, zone, weapon);
        public override void Swing(int victimId) => Match.HandleSwing(Local, victimId);
        public override void AddBot() { Match.AddBot(); }
        public override void RemoveBot() { Match.RemoveBot(); }
        public override void EndGame() { Match.EndGame(); }
        public override void Restart() { Match.Restart(); }
        public override void Close() { net?.Stop(); Forward?.Dispose(); Forward = null; }

        /// <summary>Addresses other players on the same network can type in to join.</summary>
        public static string LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var a in Dns.GetHostAddresses(Dns.GetHostName()))
                    if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) list.Add(a.ToString());
            }
            catch (Exception) { }
            return list.Count == 0 ? "UNKNOWN" : string.Join("  ", list);
        }
    }

    public class ClientSession : Session
    {
        readonly NetManager net;
        readonly NetDataWriter w = new NetDataWriter();
        readonly List<Player> players = new List<Player>();
        readonly string name;
        NetPeer server;
        bool ended;
        float sendTimer, waited;

        public override bool IsHost => false;
        public override IList<Player> Players => players;
        public override bool Ended => ended;
        public bool Ready => LocalId >= 0 && Level != null && Local != null;
        /// <summary>The host answered and let us in; we're waiting for the map and the first snapshot.</summary>
        public bool Connected => server != null;

        public static readonly string Unreachable = "COULD NOT REACH THE HOST. CHECK THE ADDRESS, AND THAT THE HOST LET PINEAPPLE MADHOUSE THROUGH THEIR FIREWALL (UDP PORT " + Tuning.Port + ").";

        public ClientSession(string name, string address, int port, string version = null)
        {
            version = version ?? GameVersion.Current;
            this.name = NetX.CleanName(name);
            var l = new EventBasedNetListener();
            l.PeerConnectedEvent += peer =>
            {
                server = peer;
                w.Reset(); w.Put((byte)Msg.Hello); w.Put(this.name, 32);
                peer.Send(w, DeliveryMethod.ReliableOrdered);
            };
            l.PeerDisconnectedEvent += (peer, info) =>
            {
                string refusal = null;
                try
                {
                    if (info.Reason == DisconnectReason.ConnectionRejected && info.AdditionalData != null && info.AdditionalData.AvailableBytes > 0)
                    {
                        byte why = info.AdditionalData.GetByte();
                        refusal = why == 2 ? GameVersion.MismatchMessage(info.AdditionalData.GetString(32), version)
                                : "THE GAME IS FULL";
                    }
                }
                catch (Exception) { }
                Error = refusal != null ? refusal
                      : info.Reason == DisconnectReason.ConnectionRejected ? "THE HOST TURNED YOU AWAY"
                      : info.Reason == DisconnectReason.ConnectionFailed ? Unreachable
                      : !Ready ? "LOST THE HOST WHILE JOINING (" + info.Reason.ToString().ToUpperInvariant() + ")"
                      : info.Reason == DisconnectReason.RemoteConnectionClose ? "THE HOST CLOSED THE GAME"
                      : "LOST CONNECTION (" + info.Reason.ToString().ToUpperInvariant() + ")";
            };
            l.NetworkReceiveEvent += (peer, r, ch, dm) => { try { Receive(r); } catch (Exception) { } };
            net = new NetManager(l) { AutoRecycle = true, DisconnectTimeout = 8000 };
            try
            {
                if (!net.Start()) { Error = "COULD NOT OPEN A SOCKET"; return; }
                var hello = new NetDataWriter(); hello.Put(NetX.Key); hello.Put(version);
                net.Connect(address.Trim(), port, hello);
            }
            catch (Exception) { Error = "THAT ADDRESS DOES NOT LOOK RIGHT"; }
        }

        void Receive(NetDataReader r)
        {
            switch ((Msg)r.GetByte())
            {
                case Msg.Welcome:
                {
                    // The host sends its map, so everyone plays on it without needing the file.
                    int id = r.GetByte();
                    try { Level = new Level(MapData.Unpack(r.GetBytesWithLength())); }
                    catch (Exception) { Error = "THE HOST SENT A MAP WE COULD NOT READ"; break; }
                    LocalId = id;
                    break;
                }
                case Msg.Event:
                    Events.Enqueue(new GameEvent { Type = (EvType)r.GetByte(), A = r.GetSByte(), B = r.GetSByte(), Kind = r.GetByte(), P1 = r.GetV3(), P2 = r.GetV3() });
                    break;
                case Msg.Snapshot:
                {
                    ended = r.GetBool();
                    int n = r.GetByte();
                    foreach (var p in players) p.Seen = false;
                    for (int i = 0; i < n; i++)
                    {
                        int id = r.GetByte(); int flags = r.GetByte(); int health = r.GetByte(); int armor = r.GetByte(); int kills = r.GetShort(), deaths = r.GetShort();
                        byte seq = r.GetByte(); Vector3 pos = r.GetV3(); float yaw = r.GetFloat(), pitch = r.GetFloat(); string nm = r.GetString(16);
                        Player p = Find(id);
                        bool fresh = p == null;
                        if (fresh) { p = new Player { Id = id, SpawnSeq = (byte)(seq - 1), RenderPos = pos, RenderYaw = yaw }; players.Add(p); }
                        p.Seen = true; p.Name = nm; p.Alive = (flags & 1) != 0; p.IsBot = (flags & 2) != 0; p.Health = health; p.Armor = armor; p.Kills = kills; p.Deaths = deaths;
                        if (id == LocalId)
                        {
                            // We own our own movement. The host only places us when we (re)spawn.
                            if (seq != p.SpawnSeq) { p.Pos = pos; p.Yaw = yaw; p.Pitch = 0; p.Weapon = Weapon.Rifle; }
                        }
                        else
                        {
                            if (seq != p.SpawnSeq) p.RenderPos = pos;
                            p.Pos = pos; p.Yaw = yaw; p.Pitch = pitch; p.Weapon = (Weapon)((flags >> 2) & 3);
                            p.Boots = (flags & 16) != 0; p.Thrust = (flags & 32) != 0;
                        }
                        p.SpawnSeq = seq;
                    }
                    players.RemoveAll(p => !p.Seen);
                    PickupsUp = r.GetULong();
                    int drops = r.GetByte();
                    Drops.Clear();
                    for (int i = 0; i < drops; i++) Drops.Add(new Drop { Kind = r.GetByte(), Pos = r.GetV3(), TimeLeft = r.GetFloat() });
                    int rockets = r.GetByte();
                    Rockets.Clear();
                    for (int i = 0; i < rockets; i++) Rockets.Add(new Rocket { Pos = r.GetV3(), Vel = r.GetV3(), Life = 1 });
                    ulong barrels = r.GetULong();
                    if (Level != null) for (int i = 0; i < Level.BarrelUp.Length; i++) Level.BarrelUp[i] = (barrels >> i & 1) != 0;
                    break;
                }
            }
        }

        public override void Update(float dt)
        {
            net.PollEvents();
            // Fly rockets on between snapshots so they move smoothly.
            foreach (var rk in Rockets) rk.Pos += rk.Vel * dt;
            // Reaching the host gets 8 seconds. Once it lets us in, a big map over a slow link gets longer.
            if (!Ready && Error == null)
            {
                waited += dt;
                if (server == null && waited > 8f) Error = Unreachable;
                else if (server != null && waited > 30f) Error = "THE HOST LET US IN BUT NEVER SENT THE MAP";
            }
            sendTimer -= dt;
            Player me = Local;
            if (server != null && me != null && sendTimer <= 0)
            {
                sendTimer = 1f / 30f;
                w.Reset(); w.Put((byte)Msg.State); w.Put(me.SpawnSeq); w.Put(me.Pos); w.Put(me.Yaw); w.Put(me.Pitch); w.Put((byte)me.Weapon); w.Put((byte)(me.Thrust ? 1 : 0));
                server.Send(w, DeliveryMethod.Sequenced);
            }
        }

        public override void Fire(Vector3 from, Vector3 to, int victimId, HitZone zone, Weapon weapon = Weapon.Rifle)
        {
            if (server == null) return;
            w.Reset(); w.Put((byte)Msg.Fire); w.Put(from); w.Put(to); w.Put((sbyte)victimId); w.Put((byte)zone); w.Put((byte)weapon);
            server.Send(w, DeliveryMethod.ReliableOrdered);
        }

        public override void Swing(int victimId)
        {
            if (server == null) return;
            w.Reset(); w.Put((byte)Msg.Swing); w.Put((sbyte)victimId);
            server.Send(w, DeliveryMethod.ReliableOrdered);
        }

        public override void Close() { net.Stop(); }
    }
}

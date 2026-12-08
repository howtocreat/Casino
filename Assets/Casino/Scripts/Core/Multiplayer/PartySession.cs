using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Xml;

namespace Casino
{
    public enum PartyMessageKind
    {
        Join, Ready, Configure, Kick, Start, Next, Act, Heartbeat, Snapshot, HandResult, Error,
        Prop, Phrase, Vote, StepAway, ReturnToRoom, Social, Honor,
        Chat, AvatarUpload, AvatarBlob
    }

    public sealed class PartyMessage
    {
        public PartyMessageKind Kind;
        public int Protocol;
        public PartyCard Card;
        public string HostKey;
        public PartySettings Settings;
        public bool Ready;
        public int Seat;
        public int Hand;
        public int Match;
        public int VoteRound;
        public int Revision;
        public int Action;
        public long RaiseTo;
        public string Text;
        public PartyAvatarBlob Avatar;
    }

    public sealed class PartyReply
    {
        public PartyMessageKind Kind;
        public int Protocol = PartyWire.Version;
        public PartySnapshot Snapshot;
        public PartyHandRecord Record;
        public PartySocialEvent Social;
        public PartyHonorProgress Honor;
        public PartyChatEvent Chat;
        public PartyAvatarBlob Avatar;
        public string Error;
    }

    internal static class PartyWire
    {
        [DataContract]
        private sealed class Header
        {
            [DataMember]
            public PartyMessageKind Kind { get; set; }
            [DataMember]
            public int Protocol { get; set; }
        }

        internal const int Version = 4;
        internal const double HeartbeatSeconds = 2;
        internal const double PeerTimeout = 9;

        internal static void Send(this IMultiplayerTransport transport, int peer, PartyMessage message)
        {
            message.Protocol = Version;
            transport.Send(peer, PartyJson.Encode(message));
        }

        internal static void Send(this IMultiplayerTransport transport, int peer, PartyReply reply) =>
            transport.Send(peer, PartyJson.Encode(reply));

        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        internal static bool IsAvatarFrame(byte[] data, PartyMessageKind kind) =>
            TryDecode(data, out Header header) && header.Protocol == Version && header.Kind == kind;


        internal static bool ValidCards(int[] cards, int min, int max) =>
            cards != null && cards.Length >= min && cards.Length <= max &&
            cards.All(card => card >= 0 && card < 52) && cards.Distinct().Count() == cards.Length;

        internal static bool TryDecode<T>(byte[] data, out T message) where T : class
        {
            message = null;
            try { message = PartyJson.Decode<T>(data); }
            catch (Exception error) when (error is SerializationException || error is XmlException ||
                error is ArgumentException || error is FormatException || error is OverflowException) { }
            return message != null;
        }
    }

    internal sealed class PartyHost : IDisposable
    {
        private readonly IMultiplayerTransport transport;
        private readonly Dictionary<int, double> alive = new Dictionary<int, double>();
        private readonly Dictionary<int, HashSet<string>> seated = new Dictionary<int, HashSet<string>>();
        private readonly HoldemPartyServer server;
        private readonly string ownerKey = Guid.NewGuid().ToString("N");
        private double lastHeartbeat;
        internal int Port { get; }
        internal string OwnerKey => ownerKey;
        internal LanRoomSummary Summary => server.Summary(Port);
        internal string Error { get; private set; }

        internal PartyHost(IMultiplayerTransport transport, int port, HoldemPartyServer server = null)
        {
            this.transport = transport;
            this.server = server ?? new HoldemPartyServer();
            Port = transport.Listen(port);
            this.server.HandSettled += SendResult;
            this.server.Social += SendSocial;
            this.server.Chat += SendChat;
            this.server.Honor += SendHonor;
        }

        internal void Pump(double now)
        {
            bool changed = server.Tick(now);
            for (int count = 0; count < 128 && transport.Receive(out TransportEvent received); count++)
            {
                int peer = received.Peer;
                switch (received.Kind)
                {
                    case TransportEventKind.Connected:
                        alive[peer] = now;
                        break;
                    case TransportEventKind.Closed:
                        alive.Remove(peer);
                        seated.Remove(peer);
                        changed |= server.Disconnect(peer, now);
                        break;
                    case TransportEventKind.Failed:
                        Error = received.Error;
                        break;
                    case TransportEventKind.Data when alive.ContainsKey(peer):
                        if (!seated.ContainsKey(peer) && now - alive[peer] >= PartyWire.PeerTimeout)
                            break;
                        bool decoded = PartyWire.TryDecode(received.Data, out PartyMessage message);
                        // A bad image body is optional data even when deserialization cannot read it.
                        if (!decoded && PartyWire.IsAvatarFrame(received.Data, PartyMessageKind.AvatarUpload))
                        {
                            server.UploadAvatar(peer, null);
                            break;
                        }
                        if (!decoded || message.Protocol != PartyWire.Version)
                        {
                            Reject(peer, "协议版本不兼容。");
                            changed |= server.Disconnect(peer, now);
                            break;
                        }
                        if (seated.ContainsKey(peer))
                            alive[peer] = now;
                        changed |= Accept(peer, message, now);
                        break;
                }
            }

            foreach (int peer in alive.Where(entry => now - entry.Value >= PartyWire.PeerTimeout).Select(entry => entry.Key).ToArray())
            {
                alive.Remove(peer);
                seated.Remove(peer);
                transport.Close(peer);
                changed |= server.Disconnect(peer, now);
            }

            if (changed)
                foreach (int peer in server.ConnectedPeers)
                    SendState(peer, now);

            if (now - lastHeartbeat >= PartyWire.HeartbeatSeconds)
            {
                lastHeartbeat = now;
                foreach (int peer in server.ConnectedPeers)
                    transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Heartbeat });
            }
        }

        private bool Accept(int peer, PartyMessage message, double now)
        {
            if (message.Kind == PartyMessageKind.Join)
            {
                if (server.Join(peer, message.Card, message.HostKey == ownerKey))
                {
                    seated.Add(peer, new HashSet<string>());
                    alive[peer] = now;
                    return true;
                }

                Reject(peer, "无法加入。房间可能已满、已开局，或此账号已入座。");
                return server.Disconnect(peer, now);
            }
            if (!seated.ContainsKey(peer) || message.Kind == PartyMessageKind.Heartbeat)
                return false;

            if (message.Kind == PartyMessageKind.AvatarUpload)
                return server.UploadAvatar(peer, message.Avatar);
            if (message.Kind == PartyMessageKind.Chat)
            {
                server.SendChat(peer, message.Text, now);
                return false;
            }
            if (message.Kind == PartyMessageKind.Prop || message.Kind == PartyMessageKind.Phrase)
            {
                if (!server.Interact(peer, message.Kind == PartyMessageKind.Phrase, message.Action, message.Seat, now))
                    RejectAction(peer, "互动发送失败。请间隔两秒并选择仍在房间内的玩家。");
                return false;
            }
            bool changed = message.Kind switch
            {
                PartyMessageKind.Ready => server.SetReady(peer, message.Ready),
                PartyMessageKind.Configure => server.Configure(peer, message.Settings),
                PartyMessageKind.Start => server.Start(peer, now),
                PartyMessageKind.Next => server.NextHand(peer, message.Match, message.Hand, now),
                PartyMessageKind.Act => server.Act(peer, message.Match, message.Hand, message.Revision, (HoldemAction)message.Action, message.RaiseTo, now),
                PartyMessageKind.Kick => Kick(peer, message.Seat),
                PartyMessageKind.Vote => server.Vote(peer, message.Match, message.Hand, message.VoteRound, message.Ready, now),
                PartyMessageKind.StepAway => server.StepAway(peer, message.Match, message.Hand, message.VoteRound, now),
                PartyMessageKind.ReturnToRoom => server.ReturnToRoom(peer, message.Match, message.Hand),
                _ => false
            };
            if (!changed)
                RejectAction(peer, "此操作当前不可用。请检查准备状态、轮次或下注额。");
            return changed;
        }

        private void SendState(int peer, double now)
        {
            PartySnapshot snapshot = server.Snapshot(peer, now);
            transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Snapshot, Snapshot = snapshot });

            HashSet<string> sentAvatars = seated[peer];
            sentAvatars.IntersectWith(server.Avatars.Select(blob => blob.AvatarHash));
            string ownHash = snapshot.Seats[snapshot.Me].Profile.AvatarHash;
            foreach (PartyAvatarBlob blob in server.Avatars)
                if (blob.AvatarHash != ownHash && sentAvatars.Add(blob.AvatarHash))
                    transport.Send(peer, new PartyReply { Kind = PartyMessageKind.AvatarBlob, Avatar = blob });
        }

        private bool Kick(int host, int seat)
        {
            int removed = server.Kick(host, seat);
            if (removed <= 0)
                return false;
            Reject(removed, "房主已将你移出房间。");
            return true;
        }

        private void Reject(int peer, string error)
        {
            alive.Remove(peer);
            seated.Remove(peer);
            transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Error, Error = error });
            transport.Close(peer, flush: true);
        }

        private void SendResult(int peer, PartyHandRecord record) =>
            transport.Send(peer, new PartyReply { Kind = PartyMessageKind.HandResult, Record = record });

        private void SendSocial(PartySocialEvent social)
        {
            foreach (int peer in server.ConnectedPeers)
                transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Social, Social = social });
        }

        private void SendChat(PartyChatEvent chat)
        {
            foreach (int peer in server.ConnectedPeers)
                transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Chat, Chat = chat });
        }

        private void SendHonor(int peer, PartyHonorProgress honor) =>
            transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Honor, Honor = honor });

        private void RejectAction(int peer, string error) =>
            transport.Send(peer, new PartyReply { Kind = PartyMessageKind.Error, Error = error });

        public void Dispose()
        {
            server.HandSettled -= SendResult;
            server.Social -= SendSocial;
            server.Chat -= SendChat;
            server.Honor -= SendHonor;
            transport.Dispose();
        }
    }

    internal sealed class PartyClient : IDisposable
    {
        private readonly IMultiplayerTransport transport;
        private readonly PartyProfile profile;
        private readonly string ownerKey;
        private readonly IReadOnlyDictionary<CosmeticCategory, string> equipped;
        private readonly Dictionary<string, byte[]> avatars = new Dictionary<string, byte[]>();
        private readonly byte[] localAvatar;
        private readonly string localAvatarHash;
        private PartyAvatarBlob pendingAvatar;
        private int peer;
        private double lastHeartbeat;
        private double lastReceived;

        internal PartySnapshot Snapshot { get; private set; }
        internal double SnapshotAt { get; private set; }
        internal bool Closed { get; private set; }
        internal string Error { get; private set; }
        internal event Action<PartyHandRecord> Result;
        internal event Action<PartySocialEvent> Social;
        internal event Action<PartyChatEvent> Chat;
        internal event Action<string, byte[]> AvatarReceived;
        internal event Action<PartyHonorProgress> Honor;

        internal PartyClient(IMultiplayerTransport transport, PartyProfile profile, string ownerKey = null,
            IReadOnlyDictionary<CosmeticCategory, string> equipped = null, byte[] avatarPng = null)
        {
            this.transport = transport;
            this.profile = profile;
            this.ownerKey = ownerKey;
            this.equipped = equipped;
            if (avatarPng != null && avatarPng.Length <= PartyAvatar.MaxBytes)
            {
                byte[] png = (byte[])avatarPng.Clone();
                pendingAvatar = PartyAvatar.Create(png);
                if (pendingAvatar != null)
                {
                    localAvatar = png;
                    localAvatarHash = pendingAvatar.AvatarHash;
                }
            }
        }

        internal void Connect(string address, int port, double now)
        {
            lastReceived = now;
            transport.Connect(address, port);
        }

        internal bool Pump(double now)
        {
            bool changed = false;
            for (int count = 0; count < 128 && transport.Receive(out TransportEvent received); count++)
            {
                switch (received.Kind)
                {
                    case TransportEventKind.Connected:
                        peer = received.Peer;
                        PartyCard card = profile.Card(equipped);
                        card.AvatarHash = localAvatarHash;
                        Send(new PartyMessage { Kind = PartyMessageKind.Join, Card = card, HostKey = ownerKey });
                        break;
                    case TransportEventKind.Data:
                        bool decoded = PartyWire.TryDecode(received.Data, out PartyReply message);
                        if (!decoded && PartyWire.IsAvatarFrame(received.Data, PartyMessageKind.AvatarBlob))
                            break;
                        if (!decoded || message.Protocol != PartyWire.Version)
                        {
                            Error = "房主的协议版本不兼容。";
                            Closed = true;
                            return true;
                        }
                        if (message.Kind == PartyMessageKind.AvatarBlob)
                        {
                            lastReceived = now;
                            ReceiveAvatar(message.Avatar);
                            break;
                        }
                        if (!ValidReply(message))
                        {
                            Error = "房主发送了无效的牌桌数据。";
                            Closed = true;
                            transport.Close(peer);
                            return true;
                        }
                        lastReceived = now;
                        if (message.Kind == PartyMessageKind.Snapshot && message.Snapshot != null)
                        {
                            Snapshot = message.Snapshot;
                            SnapshotAt = now;
                            foreach (string hash in avatars.Keys.Where(hash => !HasAvatarSeat(hash)).ToArray())
                                avatars.Remove(hash);
                            if (pendingAvatar != null)
                            {
                                Send(new PartyMessage { Kind = PartyMessageKind.AvatarUpload, Avatar = pendingAvatar });
                                pendingAvatar = null;
                            }
                            Error = null;
                            changed = true;
                        }
                        else if (message.Kind == PartyMessageKind.HandResult && message.Record != null)
                            Result?.Invoke(message.Record);
                        else if (message.Kind == PartyMessageKind.Social && message.Social != null)
                        {
                            Social?.Invoke(message.Social);
                            if (Error != null)
                            {
                                Error = null;
                                changed = true;
                            }
                        }
                        else if (message.Kind == PartyMessageKind.Honor && message.Honor != null)
                            Honor?.Invoke(message.Honor);
                        else if (message.Kind == PartyMessageKind.Chat)
                            Chat?.Invoke(message.Chat);
                        else if (message.Kind == PartyMessageKind.Error)
                        {
                            Error = message.Error;
                            changed = true;
                        }
                        break;
                    case TransportEventKind.Closed:
                    case TransportEventKind.Failed:
                        Error = received.Error ?? Error ?? "已与房主断开。";
                        Closed = true;
                        return true;
                }
            }

            if (now - lastReceived >= PartyWire.PeerTimeout)
            {
                Error = "房主连接超时。";
                Closed = true;
                return true;
            }
            if (peer != 0 && now - lastHeartbeat >= PartyWire.HeartbeatSeconds)
            {
                lastHeartbeat = now;
                Send(new PartyMessage { Kind = PartyMessageKind.Heartbeat });
            }
            return changed;
        }

        internal void Send(PartyMessage message)
        {
            if (peer != 0 && !Closed)
                transport.Send(peer, message);
        }

        internal void SendChat(string text) => Send(new PartyMessage { Kind = PartyMessageKind.Chat, Text = text });

        private void ReceiveAvatar(PartyAvatarBlob blob)
        {
            string hash = blob?.AvatarHash;
            if (hash == null || avatars.ContainsKey(hash) || !HasAvatarSeat(hash) || !PartyAvatar.TryRead(blob, out byte[] png))
                return;
            avatars.Add(hash, png);
            AvatarReceived?.Invoke(hash, (byte[])png.Clone());
        }

        internal bool TryGetAvatar(string avatarHash, out byte[] png)
        {
            png = null;
            if (avatarHash == null)
                return false;
            if (localAvatarHash == avatarHash && Snapshot?.Seats[Snapshot.Me].Profile.AvatarHash == avatarHash)
                png = (byte[])localAvatar.Clone();
            else if (avatars.TryGetValue(avatarHash, out byte[] avatar))
                png = (byte[])avatar.Clone();
            return png != null;
        }

        internal bool HasAvatarSeat(string hash) =>
            Snapshot?.Seats.Any(seat => seat.Connected && seat.Profile?.AvatarHash == hash) == true;

        private bool ValidReply(PartyReply message) => message.Kind switch
        {
            PartyMessageKind.Snapshot => message.Snapshot?.IsValidFor(profile.PlayerId) == true,
            PartyMessageKind.HandResult => message.Record != null && !string.IsNullOrEmpty(message.Record.Id) &&
                PartyWire.ValidCards(message.Record.Hole, 2, 2) && PartyWire.ValidCards(message.Record.Board, 0, 5),
            PartyMessageKind.Social => message.Social != null && message.Social.From >= 0 &&
                message.Social.From < HoldemPartyServer.MaxPlayers && message.Social.Value >= 0 &&
                (message.Social.Phrase
                    ? message.Social.Value < PartySocial.Phrases.Length && message.Social.Target == -1
                    : message.Social.Value < PartySocial.Props.Length && message.Social.Target >= 0 &&
                        message.Social.Target < HoldemPartyServer.MaxPlayers),
            PartyMessageKind.Honor => message.Honor != null && message.Honor.Value > 0 &&
                Enum.IsDefined(typeof(PartyHonor), message.Honor.Honor),
            PartyMessageKind.Chat => message.Chat?.IsValid == true,
            PartyMessageKind.Error => !string.IsNullOrEmpty(message.Error),
            PartyMessageKind.Heartbeat => true,
            _ => false
        };

        internal void Act(HoldemAction action, long raiseTo = 0) =>
            Send(new PartyMessage
            {
                Kind = PartyMessageKind.Act, Match = Snapshot.Match, Hand = Snapshot.Hand, Revision = Snapshot.Revision,
                Action = (int)action, RaiseTo = raiseTo
            });

        public void Dispose() => transport.Dispose();
    }
}

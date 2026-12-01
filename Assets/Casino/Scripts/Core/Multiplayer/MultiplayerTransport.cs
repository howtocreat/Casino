using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Casino
{
    internal enum TransportEventKind { Connected, Data, Closed, Failed }

    internal readonly struct TransportEvent
    {
        internal readonly TransportEventKind Kind;
        internal readonly int Peer;
        internal readonly byte[] Data;
        internal readonly string Error;

        internal TransportEvent(TransportEventKind kind, int peer, byte[] data = null, string error = null)
        {
            Kind = kind;
            Peer = peer;
            Data = data;
            Error = error;
        }
    }

    // One endpoint listens or connects. Peer handles are local to the endpoint and frames are reliable and ordered.
    internal interface IMultiplayerTransport : IDisposable
    {
        int Listen(int port);
        void Connect(string address, int port);
        void Send(int peer, byte[] data);
        void Close(int peer, bool flush = false);
        bool Receive(out TransportEvent received);
    }

    internal sealed class LoopbackTransport : IMultiplayerTransport
    {
        internal sealed class Network
        {
            internal readonly Dictionary<int, LoopbackTransport> Listeners = new Dictionary<int, LoopbackTransport>();
            internal int NextPeer;
        }

        private readonly Network network;
        private readonly ConcurrentQueue<TransportEvent> events = new ConcurrentQueue<TransportEvent>();
        private readonly Dictionary<int, LoopbackTransport> connections = new Dictionary<int, LoopbackTransport>();
        private int listenPort;
        private bool disposed;

        internal LoopbackTransport(Network network) => this.network = network;

        public int Listen(int port)
        {
            lock (network)
            {
                if (port == 0)
                    port = Enumerable.Range(27777, 65535 - 27777).First(candidate => !network.Listeners.ContainsKey(candidate));
                network.Listeners.Add(port, this);
                listenPort = port;
                return port;
            }
        }

        public void Connect(string address, int port)
        {
            lock (network)
            {
                if (!network.Listeners.TryGetValue(port, out LoopbackTransport destination))
                {
                    events.Enqueue(new TransportEvent(TransportEventKind.Failed, 0, error: "房间无法连接。"));
                    return;
                }

                int peer = ++network.NextPeer;
                connections.Add(peer, destination);
                destination.connections.Add(peer, this);
                events.Enqueue(new TransportEvent(TransportEventKind.Connected, peer));
                destination.events.Enqueue(new TransportEvent(TransportEventKind.Connected, peer));
            }
        }

        public void Send(int peer, byte[] data)
        {
            lock (network)
                if (connections.TryGetValue(peer, out LoopbackTransport other))
                    other.events.Enqueue(new TransportEvent(TransportEventKind.Data, peer, (byte[])data.Clone()));
        }

        public void Close(int peer, bool flush = false)
        {
            lock (network)
            {
                if (!connections.TryGetValue(peer, out LoopbackTransport other))
                    return;
                connections.Remove(peer);
                other.connections.Remove(peer);
                events.Enqueue(new TransportEvent(TransportEventKind.Closed, peer));
                other.events.Enqueue(new TransportEvent(TransportEventKind.Closed, peer));
            }
        }

        public bool Receive(out TransportEvent received) => events.TryDequeue(out received);

        public void Dispose()
        {
            lock (network)
            {
                if (disposed)
                    return;
                disposed = true;
                if (listenPort != 0)
                    network.Listeners.Remove(listenPort);
                foreach (int peer in connections.Keys.ToArray())
                    Close(peer);
            }
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Casino
{
    internal sealed class LanSocketTransport : IMultiplayerTransport
    {
        internal const int DefaultPort = 27777;
        private const int MaxFrame = 32768;
        private const int MaxWaitingFrames = 128;
        private const int MaxUnreadFramesPerPeer = 32;
        private const int MaxEvents = 1024;

        private readonly ConcurrentQueue<TransportEvent> events = new ConcurrentQueue<TransportEvent>();
        private readonly ConcurrentDictionary<int, Link> links = new ConcurrentDictionary<int, Link>();
        private readonly object gate = new object();
        private TcpListener listener;
        private TcpClient connecting;
        private int nextPeer;
        private int queuedEvents;
        private volatile bool disposed;

        public int Listen(int port)
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.Server.ExclusiveAddressUse = true;
            listener.Start(16);
            _ = Accept();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        public void Connect(string address, int port)
        {
            lock (gate)
            {
                connecting = new TcpClient(AddressFamily.InterNetwork);
                _ = Connect(connecting, address, port);
            }
        }

        public void Send(int peer, byte[] data)
        {
            if (data == null || data.Length == 0 || data.Length > MaxFrame)
                throw new ArgumentException("Invalid TCP frame.", nameof(data));
            if (links.TryGetValue(peer, out Link link))
                link.Send(data);
        }

        public void Close(int peer, bool flush = false)
        {
            if (!links.TryGetValue(peer, out Link link))
                return;
            if (flush)
                link.FinishSending();
            else
                link.Stop();
        }

        public bool Receive(out TransportEvent received)
        {
            if (!events.TryDequeue(out received))
                return false;
            Interlocked.Decrement(ref queuedEvents);
            if (received.Kind == TransportEventKind.Data && links.TryGetValue(received.Peer, out Link link))
                link.FrameDequeued();
            return true;
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;
                disposed = true;
                listener?.Stop();
                connecting?.Close();
                foreach (Link link in links.Values)
                    link.Stop();
            }
        }

        private async Task Accept()
        {
            try
            {
                while (!disposed)
                {
                    TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    Attach(client);
                }
            }
            catch (Exception error) when (error is SocketException || error is ObjectDisposedException)
            {
                if (!disposed)
                    Enqueue(new TransportEvent(TransportEventKind.Failed, 0, error: error.Message));
            }
        }

        private async Task Connect(TcpClient client, string address, int port)
        {
            try
            {
                Task attempt = client.ConnectAsync(address, port);
                if (await Task.WhenAny(attempt, Task.Delay(5000)).ConfigureAwait(false) != attempt)
                {
                    client.Close();
                    try { await attempt.ConfigureAwait(false); }
                    catch (Exception error) when (error is SocketException || error is ObjectDisposedException) { }
                    if (!disposed)
                        Enqueue(new TransportEvent(TransportEventKind.Failed, 0, error: "连接超时。"));
                    return;
                }
                await attempt.ConfigureAwait(false);
                Attach(client);
            }
            catch (Exception error) when (error is SocketException || error is ArgumentException || error is ObjectDisposedException)
            {
                client.Close();
                if (!disposed)
                    Enqueue(new TransportEvent(TransportEventKind.Failed, 0, error: error.Message));
            }
            finally
            {
                lock (gate)
                    if (connecting == client)
                        connecting = null;
            }
        }

        private void Attach(TcpClient client)
        {
            lock (gate)
            {
                if (disposed || links.Count >= 16 || Volatile.Read(ref queuedEvents) >= MaxEvents)
                {
                    client.Close();
                    return;
                }
                int peer = ++nextPeer;
                var link = new Link(this, peer, client);
                links.TryAdd(peer, link);
                Enqueue(new TransportEvent(TransportEventKind.Connected, peer));
                link.Start();
            }
        }

        private void Enqueue(TransportEvent message)
        {
            Interlocked.Increment(ref queuedEvents);
            events.Enqueue(message);
        }

        private sealed class Link
        {
            private readonly LanSocketTransport owner;
            private readonly int peer;
            private readonly TcpClient client;
            private readonly NetworkStream stream;
            private readonly CancellationTokenSource stop = new CancellationTokenSource();
            private readonly SemaphoreSlim wake = new SemaphoreSlim(0);
            private readonly ConcurrentQueue<byte[]> outgoing = new ConcurrentQueue<byte[]>();
            private int waiting;
            private int ending;
            private int closed;
            private int unread;

            internal Link(LanSocketTransport owner, int peer, TcpClient client)
            {
                this.owner = owner;
                this.peer = peer;
                this.client = client;
                client.NoDelay = true;
                stream = client.GetStream();
            }

            internal void Start()
            {
                _ = Read();
                _ = Write();
            }

            internal void Send(byte[] data)
            {
                if (Volatile.Read(ref ending) != 0 || Volatile.Read(ref closed) != 0)
                    return;
                if (Interlocked.Increment(ref waiting) > MaxWaitingFrames)
                {
                    Stop();
                    return;
                }
                outgoing.Enqueue(data);
                wake.Release();
            }

            internal void FinishSending()
            {
                if (Interlocked.Exchange(ref ending, 1) == 0)
                {
                    stop.CancelAfter(1000);
                    wake.Release();
                }
            }

            internal void FrameDequeued() => Interlocked.Decrement(ref unread);

            internal void Stop()
            {
                if (Interlocked.Exchange(ref closed, 1) != 0)
                    return;
                stop.Cancel();
                client.Close();
                owner.links.TryRemove(peer, out _);
                if (!owner.disposed)
                    owner.Enqueue(new TransportEvent(TransportEventKind.Closed, peer));
            }

            private async Task Read()
            {
                try
                {
                    var header = new byte[4];
                    while (await ReadExact(header).ConfigureAwait(false))
                    {
                        int size = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
                        if (size <= 0 || size > MaxFrame || Volatile.Read(ref owner.queuedEvents) >= MaxEvents)
                            break;

                        var frame = new byte[size];
                        if (!await ReadExact(frame).ConfigureAwait(false))
                            break;
                        if (Interlocked.Increment(ref unread) > MaxUnreadFramesPerPeer)
                            break;
                        owner.Enqueue(new TransportEvent(TransportEventKind.Data, peer, frame));
                    }
                }
                catch (Exception error) when (error is IOException || error is SocketException ||
                    error is OperationCanceledException || error is ObjectDisposedException) { }
                finally { Stop(); }
            }

            private async Task<bool> ReadExact(byte[] buffer)
            {
                int offset = 0;
                while (offset < buffer.Length)
                {
                    int length = await stream.ReadAsync(buffer, offset, buffer.Length - offset, stop.Token).ConfigureAwait(false);
                    if (length == 0)
                        return false;
                    offset += length;
                }
                return true;
            }

            private async Task Write()
            {
                try
                {
                    while (true)
                    {
                        await wake.WaitAsync(stop.Token).ConfigureAwait(false);
                        if (outgoing.TryDequeue(out byte[] data))
                        {
                            Interlocked.Decrement(ref waiting);
                            int n = data.Length;
                            var frame = new byte[n + 4];
                            frame[0] = (byte)(n >> 24);
                            frame[1] = (byte)(n >> 16);
                            frame[2] = (byte)(n >> 8);
                            frame[3] = (byte)n;
                            Buffer.BlockCopy(data, 0, frame, 4, n);
                            await stream.WriteAsync(frame, 0, frame.Length, stop.Token).ConfigureAwait(false);
                        }
                        else if (Volatile.Read(ref ending) != 0)
                            break;
                    }
                }
                catch (Exception error) when (error is IOException || error is SocketException ||
                    error is OperationCanceledException || error is ObjectDisposedException) { }
                finally { Stop(); }
            }
        }
    }
}

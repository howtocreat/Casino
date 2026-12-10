using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Casino
{
    internal sealed class LanDiscovery : IDisposable
    {
        internal const int DiscoveryPort = 27778;
        private const int MaxRooms = 64;

        internal sealed class Room
        {
            internal LanRoomSummary Summary;
            internal string Address;
            internal double SeenAt;
        }

        private readonly UdpClient udp;
        private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        private readonly IPAddress[] destinations;
        private double nextBroadcast;

        internal LanDiscovery(bool advertise, int port = DiscoveryPort)
        {
            udp = new UdpClient(AddressFamily.InterNetwork);
            try
            {
                if (advertise)
                {
                    udp.EnableBroadcast = true;
                    destinations = BroadcastAddresses();
                }
                else
                {
                    udp.ExclusiveAddressUse = false;
                    udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, port));
                }
            }
            catch
            {
                udp.Dispose();
                throw;
            }
        }

        internal IReadOnlyList<Room> Rooms => rooms.Values.OrderBy(room => room.Summary.Name, StringComparer.CurrentCulture)
            .ThenBy(room => room.Summary.Id, StringComparer.Ordinal).ToArray();

        internal void Advertise(LanRoomSummary summary, double now, int port = DiscoveryPort)
        {
            if (summary == null || now < nextBroadcast)
                return;
            nextBroadcast = now + 1;
            byte[] packet = PartyJson.Encode(summary);
            foreach (IPAddress address in destinations)
                try { udp.Send(packet, packet.Length, new IPEndPoint(address, port)); }
                catch (SocketException) { }
        }

        internal bool Poll(double now)
        {
            bool changed = false;
            for (int i = 0; i < 64 && udp.Available > 0; i++)
            {
                var source = new IPEndPoint(IPAddress.Any, 0);
                byte[] packet;
                try { packet = udp.Receive(ref source); }
                catch (SocketException) { break; }
                if (packet.Length > 2048 || !PartyWire.TryDecode(packet, out LanRoomSummary summary) ||
                    summary.Protocol != PartyWire.Version || summary.Port <= 0 || summary.Port > 65535 ||
                    !Guid.TryParse(summary.Id, out _) || summary.Settings?.IsValid != true ||
                    summary.Players < 1 || summary.Players > HoldemPartyServer.MaxPlayers ||
                    summary.Spectators < 0 || summary.Spectators > HoldemPartyServer.MaxMembers - HoldemPartyServer.MaxPlayers ||
                    !Enum.IsDefined(typeof(PartyPhase), summary.Phase))
                    continue;

                summary.Name = PartyCard.Clean(summary.Name, 20);
                string address = source.Address.ToString();
                if (!rooms.TryGetValue(summary.Id, out Room room))
                {
                    if (rooms.Count >= MaxRooms)
                        continue;
                    room = new Room { Address = address };
                    rooms[summary.Id] = room;
                    changed = true;
                }
                else
                {
                    if (room.Address != address)
                        continue;
                    changed |= !PartyJson.Encode(room.Summary).SequenceEqual(PartyJson.Encode(summary));
                }

                room.Summary = summary;
                room.SeenAt = now;
            }

            foreach (string id in rooms.Where(entry => now - entry.Value.SeenAt > 3.5).Select(entry => entry.Key).ToArray())
                changed |= rooms.Remove(id);
            return changed;
        }

        internal static bool TryEndpoint(string input, out string address, out int port)
        {
            address = null;
            port = 0;
            string endpoint = input?.Trim() ?? string.Empty;
            int colon = endpoint.LastIndexOf(':');
            if (colon <= 0 || !IPAddress.TryParse(endpoint.Substring(0, colon), out IPAddress ip) ||
                ip.AddressFamily != AddressFamily.InterNetwork || !int.TryParse(endpoint.Substring(colon + 1), out port) ||
                port <= 0 || port > 65535)
                return false;
            address = ip.ToString();
            return true;
        }

        internal static string LocalAddresses() => string.Join(" / ", NetworkInterface.GetAllNetworkInterfaces()
            .Where(nic => nic.OperationalStatus == OperationalStatus.Up)
            .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
            .Select(entry => entry.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
            .Distinct());

        private static IPAddress[] BroadcastAddresses()
        {
            var addresses = new HashSet<IPAddress> { IPAddress.Broadcast };
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;
                foreach (UnicastIPAddressInformation entry in nic.GetIPProperties().UnicastAddresses)
                {
                    if (entry.Address.AddressFamily != AddressFamily.InterNetwork || entry.IPv4Mask == null)
                        continue;
                    byte[] ip = entry.Address.GetAddressBytes();
                    byte[] mask = entry.IPv4Mask.GetAddressBytes();
                    for (int i = 0; i < ip.Length; i++)
                        ip[i] |= (byte)~mask[i];
                    addresses.Add(new IPAddress(ip));
                }
            }
            return addresses.ToArray();
        }

        public void Dispose() => udp.Dispose();
    }
}

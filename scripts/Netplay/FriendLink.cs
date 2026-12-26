using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Godot;
using NewKOF.BattleCore.Netplay;

namespace NewKOF.Netplay;

/// <summary>Godot low-level ENet only. A single ordered channel makes round barriers cover
/// all earlier input and hash messages, including retransmissions. No scene RPCs or Variant decoding.</summary>
internal sealed class FriendLink : IDisposable
{
    private readonly ENetConnection _host = new();
    private readonly string _local;
    private readonly string? _target;
    private ENetPacketPeer? _peer;
    private bool _disposed;
    public bool Connected => _peer != null;
    public double Rtt => _peer?.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime) ?? 0;
    public long Sent { get; private set; }
    public long Received { get; private set; }

    public FriendLink(bool host, string address, int port)
    {
        if (port is < 1024 or > 65535) throw new ArgumentException("Port must be 1024–65535.");
        _local = LocalAddress(address, host);
        _target = host ? null : address;
        Error status = _host.CreateHostBound(_local, host ? port : 0, 1, 1);
        if (status != Error.Ok) throw new IOException($"ENet bind failed ({status}).");
        if (!host && _host.ConnectToHost(address, port, 1) is null)
        {
            Dispose();
            throw new IOException("ENet connection failed.");
        }
    }

    // Never bind a wildcard, resolve a hostname, use an Internet fallback or change firewall rules.
    private static string LocalAddress(string address, bool host)
    {
        if (address == "127.0.0.1") return address;
        if (!IPAddress.TryParse(address, out var target) || target.AddressFamily != AddressFamily.InterNetwork
            || target.ToString() != address) throw new ArgumentException("Use a numeric local IPv4 address.");
        var ip = target.GetAddressBytes();
        if (!(ip[0] == 10 || ip[0] == 172 && ip[1] is >= 16 and <= 31 || ip[0] == 192 && ip[1] == 168))
            throw new ArgumentException("Only loopback and private LAN addresses are allowed.");
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up) continue;
            foreach (var local in adapter.GetIPProperties().UnicastAddresses)
            {
                if (local.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                if (host && !target.Equals(local.Address)) continue;
                var bytes = local.Address.GetAddressBytes();
                var mask = local.IPv4Mask.GetAddressBytes();
                if (local.PrefixLength is < 8 or > 30 ||
                    !Enumerable.Range(0, 4).All(i => (bytes[i] & mask[i]) == (ip[i] & mask[i]))) continue;
                if (Enumerable.Range(0, 4).All(i => (ip[i] & ~mask[i]) == 0) ||
                    Enumerable.Range(0, 4).All(i => (ip[i] | mask[i]) == 255)) continue;
                return local.Address.ToString();
            }
        }
        throw new ArgumentException("Choose your LAN IP to host, or a host on the same LAN to join.");
    }

    public void Poll(Action connected, Func<DuelPacket, bool> received)
    {
        for (int count = 0; count < 256; count++)
        {
            using var ev = _host.Service(0);
            var kind = (ENetConnection.EventType)ev[0].AsInt32();
            if (kind == ENetConnection.EventType.None) return;
            if (kind == ENetConnection.EventType.Error) throw new IOException("ENet service failed.");
            if (kind == ENetConnection.EventType.Disconnect) throw new IOException("Peer disconnected.");
            var peer = ev[1].As<ENetPacketPeer>();
            if (kind == ENetConnection.EventType.Connect)
            {
                string remote = IPAddress.Parse(peer.GetRemoteAddress()).MapToIPv4().ToString();
                if (Connected || (_target != null && remote != _target) || LocalAddress(remote, false) != _local)
                    throw new InvalidDataException("Unexpected peer.");
                _peer = peer;
                _host.RefuseNewConnections(true);
                connected();
            }
            else if (kind == ENetConnection.EventType.Receive && peer == _peer && ev[3].AsInt32() == 0)
            {
                if (!received(DuelPacket.Decode(peer.GetPacket()))) return;
            }
            else throw new InvalidDataException("Unexpected ENet event.");
        }
        throw new InvalidDataException("Packet budget exceeded.");
    }

    public void Send(DuelPacket message)
    {
        if (_peer?.Send(0, message.Encode(), (int)ENetPacketPeer.FlagReliable) != Error.Ok)
            throw new IOException("ENet send failed.");
    }

    public void Flush()
    {
        _host.Flush();
        Sent += (long)_host.PopStatistic(ENetConnection.HostStatistic.SentData);
        Received += (long)_host.PopStatistic(ENetConnection.HostStatistic.ReceivedData);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_peer?.GetState() == ENetPacketPeer.PeerState.Connected)
        {
            _peer.Send(0, new DuelPacket(DuelOp.Leave).Encode(), (int)ENetPacketPeer.FlagReliable);
            _host.Flush();
            _peer.PeerDisconnectNow();
        }
        _peer = null;
        _host.Destroy();
        _host.Dispose();
    }
}

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Godot;
using NewKOF.BattleCore.Netplay;

namespace NewKOF.Netplay;

/// <summary>Low-level Godot ENet, one peer. DuelChannels owns input redundancy and repairs.</summary>
internal sealed class FriendLink : IDisposable
{
    private readonly DuelChannels _channels;
    public DuelTransport Transport => _channels.Transport;
    public DuelDelivery Delivery => _channels.Delivery;
    public int UnreliableSent => _channels.UnreliableSent;
    public int RefreshSent => _channels.RefreshSent;
    public int RepairsSent => _channels.RepairsSent;
    public int ReconciliationYields { get; private set; }
    public int RepairsReceived => _channels.RepairsReceived;
    public int RedundantReceived => _channels.RedundantReceived;
    public int StaleBundles => _channels.StaleBundles;
    public int BufferedBundles => _channels.BufferedBundles;
    private readonly ENetConnection _host = new();
    private readonly string _local;
    private readonly string? _target;
    private ENetPacketPeer? _peer;
    private int _queuedUnsequenced, _deferredRetryEnd = -1;
    private int _restoredEnd = -1, _displacedEnd = -1;
    private readonly FriendThrottle _coverage = new();
    private (int Limit, int Counter)? _throttle;
    private bool _disposed;
    // Application handoff only. UDP datagrams, ACKs and retries are ENet internals.
    public Action<bool, int, DuelPacket>? Trace { get; set; }
    public bool Connected => _peer != null;
    public double Rtt => _peer?.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime) ?? 0;
    public long Sent { get; private set; }
    public long Received { get; private set; }

    // Called only by the optional trace, after Flush. ENet may retire a
    // queued unsequenced command before sending the UDP datagram.
    internal (int Value, int Counter, int Interval, int DeferredEnd, int RestoredEnd, int DisplacedEnd)
        ThrottleSample() => _peer == null ? (0, 0, 0, -1, -1, -1) :
        ((int)_peer.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottle),
         (int)_peer.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottleCounter),
         (int)_peer.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottleInterval),
         _deferredRetryEnd, _restoredEnd, _displacedEnd);

    // Channel 1 is queued after Poll, then flushed once. Read these stats
    // only once per batch, and skip the counter at unrestricted throttle.
    private bool? NextAllowed()
    {
        if (_peer == null) return null;
        if (_throttle == null)
        {
            int limit = (int)_peer.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottle);
            int counter = limit >= 31 ? 0 : (int)_peer.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottleCounter);
            _throttle = (limit, counter);
        }
        var sample = _throttle.Value;
        return FriendThrottle.Predict(sample.Limit, sample.Counter, _queuedUnsequenced);
    }

    private bool RecoverRetiredRefresh(int end, int displaced)
    {
        if (!_coverage.AllRetired(end) || NextAllowed() != true) return false;
        _restoredEnd = end;
        _displacedEnd = displaced;
        return true;
    }

    private bool CanPrioritizeRefresh(int end)
    {
        if (NextAllowed() != false) return true;
        _deferredRetryEnd = end;
        return false;
    }

    public FriendLink(bool host, string address, int port, DuelTransport transport = DuelTransport.Reliable)
    {
        if (port is < 1024 or > 65535) throw new ArgumentException("Port must be 1024–65535.");
        _channels = new DuelChannels(transport, SendWire)
        {
            CanPrioritizeRefresh = CanPrioritizeRefresh,
            RecoverRetiredRefresh = RecoverRetiredRefresh
        };
        int channelCount = transport == DuelTransport.Redundant ? 2 : 1;
        _local = LocalAddress(address, host);
        _target = host ? null : address;
        Error status = _host.CreateHostBound(_local, host ? port : 0, 1, channelCount);
        if (status != Error.Ok) throw new IOException($"ENet bind failed ({status}).");
        if (!host && _host.ConnectToHost(address, port, channelCount) is null)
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
        var batch = new FriendPollBatch(_channels, received);
        while (batch.Next())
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
                // Every frame's reliable Hash generates ACKs. After an RTT
                // increase they can drive ENet's throttle to zero long before
                // its default 5 s reference refreshes, starving channel 1.
                // Retain congestion feedback and the same send cadence. Update
                // the RTT reference sooner and lower by one per slow ACK.
                if (Transport == DuelTransport.Redundant)
                    peer.ThrottleConfigure(interval: 250, acceleration: 2, deceleration: 1);
                _host.RefuseNewConnections(true);
                connected();
            }
            else if (kind == ENetConnection.EventType.Receive && peer == _peer)
            {
                int channel = ev[3].AsInt32();
                var packet = DuelPacket.Decode(peer.GetPacket());
                Trace?.Invoke(false, channel, packet);
                if (!batch.Receive(channel, packet)) return;
            }
            else throw new InvalidDataException("Unexpected ENet event.");
        }
        // ENet retains the rest in order until the next update.
        ReconciliationYields++;
    }

    public int ReliableHashFrame => _channels.ReliableHashFrame;
    public void OpenRound(DuelPacket opening, RollbackSession session)
    {
        _coverage.Open();
        _channels.OpenRound(opening, session);
    }

    public void Send(DuelPacket message) => _channels.Send(message, (long)Time.GetTicksMsec());

    // Local diagnostic injection for the out-of-range frame check.
    public void SendProbe(DuelPacket message) => SendWire(DuelChannels.Control, message);

    private void SendWire(int channel, DuelPacket message)
    {
        Trace?.Invoke(true, channel, message);
        int flags = channel == DuelChannels.Control
            ? (int)ENetPacketPeer.FlagReliable : (int)ENetPacketPeer.FlagUnsequenced;
        if (_peer?.Send(channel, message.Encode(), flags) != Error.Ok)
            throw new IOException("ENet send failed.");
        if (channel == DuelChannels.Inputs)
        {
            if (message.Op == DuelOp.InputBundle) _coverage.Submitted(message.Frame, NextAllowed());
            _queuedUnsequenced++;
        }
    }

    public void Flush()
    {
        _deferredRetryEnd = _restoredEnd = _displacedEnd = -1;
        if (Transport == DuelTransport.Redundant && Connected)
            _channels.Repair((long)Time.GetTicksMsec(), Rtt);
        _host.Flush();
        _queuedUnsequenced = 0;
        _throttle = null;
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

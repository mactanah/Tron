using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace Tron.Services;

public class DiscoveryService
{
    private const int Port = 45678;
    private readonly string _localId = Guid.NewGuid().ToString("N");
    private CancellationTokenSource? _listenCts;

    public void StartListening()
    {
        if (_listenCts != null)
            return;

        _listenCts = new CancellationTokenSource();

        Task.Run(async () =>
        {
            using var udp = new UdpClient(Port);
            udp.EnableBroadcast = true;

            while (!_listenCts.Token.IsCancellationRequested)
            {
                try
                {
                    var result = await udp.ReceiveAsync(_listenCts.Token);
                    var text = Encoding.UTF8.GetString(result.Buffer);

                    if (text.StartsWith("TRON_HELLO:") && !text.EndsWith(_localId))
                    {
                        var reply = Encoding.UTF8.GetBytes($"TRON_HERE:{_localId}");
                        await udp.SendAsync(reply, result.RemoteEndPoint);
                    }
                }
                catch
                {
                    break;
                }
            }
        });
    }

    public void StopListening()
    {
        _listenCts?.Cancel();
        _listenCts = null;
    }

    public async Task<string?> DiscoverPeerIpAsync(string? groupOwnerIp, bool isGroupOwner)
    {
        StartListening();

        using var udp = new UdpClient(0);
        udp.EnableBroadcast = true;

        var hello = Encoding.UTF8.GetBytes($"TRON_HELLO:{_localId}");

        if (!isGroupOwner && !string.IsNullOrWhiteSpace(groupOwnerIp))
        {
            await udp.SendAsync(hello, new IPEndPoint(IPAddress.Parse(groupOwnerIp), Port));
            return groupOwnerIp;
        }

        await udp.SendAsync(hello, new IPEndPoint(IPAddress.Broadcast, Port));

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));

        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                var result = await udp.ReceiveAsync(cts.Token);
                var text = Encoding.UTF8.GetString(result.Buffer);

                if (text.StartsWith("TRON_HERE:") && !text.EndsWith(_localId))
                    return result.RemoteEndPoint.Address.ToString();
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    public string? GetLocalIpAddress()
    {
        foreach (var networkInterface in NetworkInformation.GetAllNetworkInterfaces())
        {
            if (networkInterface.OperationalStatus != OperationalStatus.Up)
                continue;

            foreach (var address in networkInterface.GetIPProperties().UnicastAddresses)
            {
                if (address.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.IsLoopback(address.Address))
                {
                    return address.Address.ToString();
                }
            }
        }

        return null;
    }
}

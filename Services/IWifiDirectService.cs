using Tron.Models;

namespace Tron.Services;

public interface IWifiDirectService
{
    event Action<List<TronDevice>>? PeersChanged;
    event Action? Connected;
    event Action<string>? StatusChanged;

    bool IsConnected { get; }
    bool IsGroupOwner { get; }
    string? GroupOwnerIp { get; }

    Task<bool> IsWifiEnabledAsync();
    Task<bool> EnsureWifiEnabledAsync();
    Task StartScanningAsync();
    Task StopScanningAsync();
    Task ConnectAsync(TronDevice device);
    Task DisconnectAsync();
}

public class UnsupportedWifiDirectService : IWifiDirectService
{
    public event Action<List<TronDevice>>? PeersChanged;
    public event Action? Connected;
    public event Action<string>? StatusChanged;

    public bool IsConnected => false;
    public bool IsGroupOwner => false;
    public string? GroupOwnerIp => null;

    public Task<bool> IsWifiEnabledAsync() => Task.FromResult(true);
    public Task<bool> EnsureWifiEnabledAsync() => Task.FromResult(true);

    public Task StartScanningAsync()
    {
        StatusChanged?.Invoke("Wi-Fi Direct scanning is supported on Android. Use QR backup for manual connection.");
        PeersChanged?.Invoke(new List<TronDevice>());
        return Task.CompletedTask;
    }

    public Task StopScanningAsync() => Task.CompletedTask;
    public Task ConnectAsync(TronDevice device) => Task.CompletedTask;
    public Task DisconnectAsync() => Task.CompletedTask;
}

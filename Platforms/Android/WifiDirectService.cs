using Android.App;
using Android.Content;
using Android.Net.Wifi;
using Android.Net.Wifi.P2p;
using Android.OS;
using Android.Provider;
using Tron.Models;
using Tron.Services;

namespace Tron.Platforms.Android;

public class WifiDirectService : Java.Lang.Object, IWifiDirectService
{
    private readonly WifiP2pManager _manager;
    private readonly WifiP2pManager.Channel _channel;
    private readonly WifiDirectReceiver _receiver;

    public event Action<List<TronDevice>>? PeersChanged;
    public event Action? Connected;
    public event Action<string>? StatusChanged;

    public bool IsConnected { get; private set; }
    public bool IsGroupOwner { get; private set; }
    public string? GroupOwnerIp { get; private set; }

    public WifiDirectService()
    {
        var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;

        _manager = (WifiP2pManager)context.GetSystemService(Context.WifiP2pService)!;
        _channel = _manager.Initialize(context, Looper.MainLooper, null)!;

        _receiver = new WifiDirectReceiver(_manager, _channel, this);

        var filter = new IntentFilter();
        filter.AddAction(WifiP2pManager.WifiP2pStateChangedAction);
        filter.AddAction(WifiP2pManager.WifiP2pPeersChangedAction);
        filter.AddAction(WifiP2pManager.WifiP2pConnectionChangedAction);
        filter.AddAction(WifiP2pManager.WifiP2pThisDeviceChangedAction);

        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
        {
            context.RegisterReceiver(_receiver, filter, ReceiverFlags.NotExported);
        }
        else
        {
            context.RegisterReceiver(_receiver, filter);
        }
    }

    public Task<bool> IsWifiEnabledAsync()
    {
        var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;
        var wifiManager = (WifiManager)context.GetSystemService(Context.WifiService)!;
        return Task.FromResult(wifiManager.IsWifiEnabled);
    }

    public async Task<bool> EnsureWifiEnabledAsync()
    {
        if (await IsWifiEnabledAsync())
            return true;

        var openSettings = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            return await Shell.Current.DisplayAlert(
                "Turn On Wi-Fi",
                "Tron needs Wi-Fi turned on to scan for nearby Tron devices.",
                "Turn On Wi-Fi",
                "Cancel");
        });

        if (!openSettings)
            return false;

        var intent = new Intent(Settings.ActionWifiSettings);
        intent.AddFlags(ActivityFlags.NewTask);

        var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;
        context.StartActivity(intent);

        return false;
    }

    public Task StartScanningAsync()
    {
        var tcs = new TaskCompletionSource();

        _manager.DiscoverPeers(_channel, new ActionListener(
            () =>
            {
                StatusChanged?.Invoke("Scanning for nearby Tron devices...");
                tcs.TrySetResult();
            },
            reason =>
            {
                StatusChanged?.Invoke($"Scan failed: {reason}");
                tcs.TrySetException(new Exception($"Wi-Fi Direct scan failed: {reason}"));
            }));

        return tcs.Task;
    }

    public Task StopScanningAsync()
    {
        var tcs = new TaskCompletionSource();

        _manager.StopPeerDiscovery(_channel, new ActionListener(
            () =>
            {
                StatusChanged?.Invoke("Scan stopped.");
                tcs.TrySetResult();
            },
            _ => tcs.TrySetResult()));

        return tcs.Task;
    }

    public Task ConnectAsync(TronDevice device)
    {
        var tcs = new TaskCompletionSource();

        var config = new WifiP2pConfig
        {
            DeviceAddress = device.DeviceAddress,
            GroupOwnerIntent = 0
        };

        _manager.Connect(_channel, config, new ActionListener(
            () =>
            {
                StatusChanged?.Invoke($"Connecting to {device.Name}...");
                tcs.TrySetResult();
            },
            reason =>
            {
                StatusChanged?.Invoke($"Connection failed: {reason}");
                tcs.TrySetException(new Exception($"Wi-Fi Direct connection failed: {reason}"));
            }));

        return tcs.Task;
    }

    public Task DisconnectAsync()
    {
        var tcs = new TaskCompletionSource();

        _manager.RemoveGroup(_channel, new ActionListener(
            () =>
            {
                IsConnected = false;
                IsGroupOwner = false;
                GroupOwnerIp = null;
                StatusChanged?.Invoke("Disconnected.");
                tcs.TrySetResult();
            },
            _ =>
            {
                IsConnected = false;
                IsGroupOwner = false;
                GroupOwnerIp = null;
                tcs.TrySetResult();
            }));

        return tcs.Task;
    }

    internal void OnPeersAvailable(WifiP2pDeviceList peers)
    {
        var devices = peers.DeviceList
            .Select(p => new TronDevice
            {
                Name = string.IsNullOrWhiteSpace(p.DeviceName) ? "Nearby Tron" : p.DeviceName,
                Platform = "Android Wi-Fi Direct",
                DeviceAddress = p.DeviceAddress,
                LastSeen = DateTime.Now
            })
            .ToList();

        PeersChanged?.Invoke(devices);
    }

    internal void OnConnectionInfo(WifiP2pInfo info)
    {
        if (!info.GroupFormed)
            return;

        IsConnected = true;
        IsGroupOwner = info.IsGroupOwner;
        GroupOwnerIp = info.GroupOwnerAddress?.HostAddress;

        StatusChanged?.Invoke("Connected directly. Finding peer...");
        Connected?.Invoke();
    }

    private class ActionListener : Java.Lang.Object, WifiP2pManager.IActionListener
    {
        private readonly Action _onSuccess;
        private readonly Action<int> _onFailure;

        public ActionListener(Action onSuccess, Action<int> onFailure)
        {
            _onSuccess = onSuccess;
            _onFailure = onFailure;
        }

        public void OnSuccess() => _onSuccess();
        public void OnFailure(WifiP2pFailureReason reason) => _onFailure((int)reason);
    }
}

using System.Collections.ObjectModel;
using Tron.Models;
using Tron.Services;

namespace Tron.Pages;

public partial class HomePage : ContentPage
{
    private readonly AppState _state;
    private readonly SettingsService _settings;
    private readonly IPermissionService _permissions;
    private readonly IWifiDirectService _wifiDirect;
    private readonly DiscoveryService _discovery;
    private readonly TransferService _transfer;

    public ObservableCollection<TronDevice> Devices { get; } = new();

    public HomePage(
        AppState state,
        SettingsService settings,
        IPermissionService permissions,
        IWifiDirectService wifiDirect,
        DiscoveryService discovery,
        TransferService transfer)
    {
        InitializeComponent();

        _state = state;
        _settings = settings;
        _permissions = permissions;
        _wifiDirect = wifiDirect;
        _discovery = discovery;
        _transfer = transfer;

        DevicesView.ItemsSource = Devices;

        _wifiDirect.PeersChanged += OnPeersChanged;
        _wifiDirect.StatusChanged += OnStatusChanged;
        _wifiDirect.Connected += OnConnected;

        _transfer.ApprovalHandler = OnApprovalRequested;
        _transfer.ProgressChanged += OnProgressChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);

        if (!_settings.HasSeenOnboarding)
        {
            await Shell.Current.GoToAsync("OnboardingPage");
            return;
        }

        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
        {
            StatusLabel.Text = "Tron needs nearby Wi-Fi permission to scan and receive.";
            return;
        }

        if (_settings.IsVisibleToNearby)
        {
            _discovery.StartListening();
            await _transfer.StartReceivingAsync();
        }
        else
        {
            StatusLabel.Text = "Tron is hidden. Turn visibility on in Settings to receive.";
        }

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
        {
            StatusLabel.Text = "Turn Wi-Fi on, then tap Scan Nearby Trons.";
            return;
        }

        await StartScanAsync();
    }

    private async void OnScanClicked(object sender, EventArgs e)
    {
        await AnimationHelper.PulseAsync(ScanButton);
        await StartScanAsync();
    }

    private async Task StartScanAsync()
    {
        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
        {
            StatusLabel.Text = "Nearby Wi-Fi permission is needed to scan.";
            return;
        }

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
            return;

        Devices.Clear();
        StatusLabel.Text = "Scanning for nearby Tron devices...";

        try
        {
            await _wifiDirect.StartScanningAsync();
        }
        catch (Exception ex)
        {
            StatusLabel.Text = ex.Message;
        }
    }

    private void OnPeersChanged(List<TronDevice> peers)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Devices.Clear();

            foreach (var peer in peers.OrderByDescending(p => _settings.IsFavorite(p.DeviceAddress)))
            {
                peer.IsTrusted = _settings.IsTrusted(peer.DeviceAddress);
                peer.IsFavorite = _settings.IsFavorite(peer.DeviceAddress);
                Devices.Add(peer);
            }

            StatusLabel.Text = peers.Count == 0
                ? "No nearby Tron devices found yet. QR backup is available if scanning fails."
                : $"Found {peers.Count} nearby Tron device(s).";
        });
    }

    private void OnStatusChanged(string message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            StatusLabel.Text = message;
        });
    }

    private void OnDeviceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _state.SelectedDevices = e.CurrentSelection.Cast<TronDevice>().ToList();
        _state.SelectedDevice = _state.SelectedDevices.FirstOrDefault();

        StatusLabel.Text = _state.SelectedDevices.Count == 0
            ? "Select a nearby Tron."
            : $"Selected {_state.SelectedDevices.Count} Tron device(s). Tap Group Send to continue.";
    }

    private async void OnGroupSendClicked(object sender, EventArgs e)
    {
        if (_state.SelectedDevices.Count == 0)
        {
            await DisplayAlert("No Devices", "Select one or more nearby Trons first.", "OK");
            return;
        }

        await Shell.Current.GoToAsync("//SendPage");
    }

    private void OnFavoriteClicked(object sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        var deviceAddress = button.CommandParameter?.ToString();
        if (string.IsNullOrWhiteSpace(deviceAddress))
            return;

        _settings.ToggleFavorite(deviceAddress);

        foreach (var device in Devices)
        {
            device.IsFavorite = _settings.IsFavorite(device.DeviceAddress);
        }

        DevicesView.ItemsSource = null;
        DevicesView.ItemsSource = Devices;
    }

    private async void OnConnected()
    {
        StatusLabel.Text = "Connected. Finding receiver...";

        var peerIp = await _discovery.DiscoverPeerIpAsync(
            _wifiDirect.GroupOwnerIp,
            _wifiDirect.IsGroupOwner);

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (string.IsNullOrWhiteSpace(peerIp))
            {
                StatusLabel.Text = "Connected, but receiver IP was not found. Try scanning again or use QR backup.";
                return;
            }

            if (_state.SelectedDevice != null)
                _state.SelectedDevice.IpAddress = peerIp;

            StatusLabel.Text = $"Connected to {peerIp}.";
            await Shell.Current.GoToAsync("//SendPage");
        });
    }

    private async Task<bool> OnApprovalRequested(string senderIp, string fileName, long fileSize)
    {
        return await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var sizeMb = fileSize / 1024d / 1024d;

            var action = await Shell.Current.DisplayActionSheet(
                $"Incoming file: {Path.GetFileName(fileName)} ({sizeMb:0.00} MB) from {senderIp}",
                "Reject",
                null,
                "Accept",
                "Block Sender");

            if (action == "Block Sender")
            {
                _settings.BlockDevice(senderIp);
                return false;
            }

            if (action == "Accept")
            {
                _settings.TrustDevice(senderIp);
                return true;
            }

            return false;
        });
    }

    private void OnProgressChanged(TransferProgressInfo info)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            StatusLabel.Text = $"{info.Message} {info.PercentText} {info.SpeedText}";
        });
    }

    private async void OnQrBackupClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("QrBackupPage");
    }

    private async void OnShareTronClicked(object sender, EventArgs e)
    {
        try
        {
#if ANDROID
            var context = Platform.CurrentActivity ?? Android.App.Application.Context;
            var apkPath = context.ApplicationInfo!.SourceDir;
            var sharePath = Path.Combine(FileSystem.CacheDirectory, "Tron.apk");

            File.Copy(apkPath, sharePath, true);

            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Share Tron App",
                File = new ShareFile(sharePath)
            });
#else
            await DisplayAlert(
                "Share Tron",
                "Tron app sharing is supported on Android. On iOS, share the App Store link instead.",
                "OK");
#endif
        }
        catch (Exception ex)
        {
            await DisplayAlert("Share Failed", ex.Message, "OK");
        }
    }
}

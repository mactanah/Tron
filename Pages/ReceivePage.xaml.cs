using Tron.Services;

namespace Tron.Pages;

public partial class ReceivePage : ContentPage
{
    private readonly SettingsService _settings;
    private readonly IPermissionService _permissions;
    private readonly IWifiDirectService _wifiDirect;
    private readonly DiscoveryService _discovery;
    private readonly TransferService _transfer;

    public ReceivePage(
        SettingsService settings,
        IPermissionService permissions,
        IWifiDirectService wifiDirect,
        DiscoveryService discovery,
        TransferService transfer)
    {
        InitializeComponent();

        _settings = settings;
        _permissions = permissions;
        _wifiDirect = wifiDirect;
        _discovery = discovery;
        _transfer = transfer;

        _transfer.ApprovalHandler = OnApprovalRequested;
        _transfer.ProgressChanged += OnProgressChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);

        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
        {
            StatusLabel.Text = "Tron needs nearby Wi-Fi permission to receive.";
            return;
        }

        if (!_settings.IsVisibleToNearby)
        {
            StatusLabel.Text = "Tron is hidden. Turn visibility on in Settings to receive.";
            return;
        }

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
        {
            StatusLabel.Text = "Turn Wi-Fi on to receive files.";
            return;
        }

        await StartReceivingAsync();
    }

    private async void OnStartReceivingClicked(object sender, EventArgs e)
    {
        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
            return;

        if (!_settings.IsVisibleToNearby)
        {
            StatusLabel.Text = "Tron is hidden. Turn visibility on in Settings to receive.";
            return;
        }

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
            return;

        await StartReceivingAsync();
    }

    private async Task StartReceivingAsync()
    {
        _discovery.StartListening();
        await _transfer.StartReceivingAsync();
        await _wifiDirect.StartScanningAsync();

        StatusLabel.Text = "Ready to receive. Background transfer is active.";
    }

    private void OnStopReceivingClicked(object sender, EventArgs e)
    {
        _transfer.StopReceiving();
        _discovery.StopListening();
        StatusLabel.Text = "Receiving stopped.";
    }

    private void OnPauseClicked(object sender, EventArgs e)
    {
        _transfer.Pause();
        StatusLabel.Text = "Receiving paused.";
    }

    private void OnResumeClicked(object sender, EventArgs e)
    {
        _transfer.Resume();
        StatusLabel.Text = "Receiving resumed.";
    }

    private void OnCancelClicked(object sender, EventArgs e)
    {
        _transfer.CancelReceiving();
        _discovery.StopListening();
        StatusLabel.Text = "Receiving cancelled.";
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

    private void OnProgressChanged(Tron.Models.TransferProgressInfo info)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            ProgressBar.Progress = info.Percent;
            StatusLabel.Text = $"{info.Message} {info.PercentText}";
            SpeedLabel.Text = $"Speed: {info.SpeedText}";
            EtaLabel.Text = $"Time left: {info.EtaText}";
        });
    }
}

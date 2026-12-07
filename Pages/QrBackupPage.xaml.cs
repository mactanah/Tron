using Tron.Models;
using Tron.Services;
using ZXing.Net.Maui;

namespace Tron.Pages;

public partial class QrBackupPage : ContentPage
{
    private readonly AppState _state;
    private readonly SettingsService _settings;
    private readonly IPermissionService _permissions;
    private readonly DiscoveryService _discovery;

    public QrBackupPage(
        AppState state,
        SettingsService settings,
        IPermissionService permissions,
        DiscoveryService discovery)
    {
        InitializeComponent();

        _state = state;
        _settings = settings;
        _permissions = permissions;
        _discovery = discovery;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);

        var ip = _discovery.GetLocalIpAddress();

        if (string.IsNullOrWhiteSpace(ip))
        {
            MyIpLabel.Text = "Local IP not found. Connect Wi-Fi Direct first, then return here.";
            return;
        }

        var name = Uri.EscapeDataString(_settings.DisplayName);
        QrView.Value = $"tron://connect?ip={ip}&name={name}";
        MyIpLabel.Text = $"Receiver IP: {ip}";
    }

    private async void OnScanClicked(object sender, EventArgs e)
    {
        var granted = await _permissions.RequestCameraPermissionAsync();
        if (!granted)
        {
            StatusLabel.Text = "Camera permission is needed for QR backup.";
            return;
        }

        CameraView.IsVisible = true;
        StatusLabel.Text = "Scan the receiver QR code.";
    }

    private async void OnBarcodesDetected(object sender, BarcodeDetectionEventArgs e)
    {
        var value = e.Results.FirstOrDefault()?.Value;
        if (string.IsNullOrWhiteSpace(value))
            return;

        if (!value.StartsWith("tron://connect"))
            return;

        CameraView.IsVisible = false;

        var query = ParseQuery(value);
        query.TryGetValue("ip", out var ip);
        query.TryGetValue("name", out var name);

        if (string.IsNullOrWhiteSpace(ip))
            return;

        name = string.IsNullOrWhiteSpace(name) ? "Tron Receiver" : Uri.UnescapeDataString(name);

        var device = new TronDevice
        {
            Name = name,
            Platform = "QR Backup",
            IpAddress = ip,
            DeviceAddress = ip
        };

        _state.SelectedDevice = device;
        _state.SelectedDevices = new List<TronDevice> { device };

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            StatusLabel.Text = $"QR backup connected to {name}.";
            await Shell.Current.GoToAsync("//SendPage");
        });
    }

    private static Dictionary<string, string> ParseQuery(string value)
    {
        var result = new Dictionary<string, string>();
        var questionIndex = value.IndexOf('?');

        if (questionIndex < 0)
            return result;

        var query = value.Substring(questionIndex + 1);

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);

            if (parts.Length == 2)
                result[parts[0]] = parts[1];
        }

        return result;
    }
}

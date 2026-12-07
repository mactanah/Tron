using Tron.Services;

namespace Tron.Pages;

public partial class SettingsPage : ContentPage
{
    private readonly SettingsService _settings;
    private readonly IWifiDirectService _wifiDirect;

    public SettingsPage(SettingsService settings, IWifiDirectService wifiDirect)
    {
        InitializeComponent();

        _settings = settings;
        _wifiDirect = wifiDirect;

        NameEntry.Text = _settings.DisplayName;
        VersionLabel.Text = $"Version {AppInfo.Current.VersionString}";

        ThemePicker.SelectedItem = _settings.Theme;
        VisibilitySwitch.IsToggled = _settings.IsVisibleToNearby;
        AutoAcceptSwitch.IsToggled = _settings.AutoAcceptTrusted;
        EncryptionSwitch.IsToggled = _settings.EncryptionEnabled;
        DuplicatePicker.SelectedItem = _settings.DuplicateMode;
        StoragePicker.SelectedItem = _settings.StorageLocation;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);
    }

    private void OnSaveNameClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameEntry.Text))
        {
            StatusLabel.Text = "Enter a display name first.";
            return;
        }

        _settings.DisplayName = NameEntry.Text.Trim();
        StatusLabel.Text = "Display name saved.";
    }

    private void OnThemeChanged(object sender, EventArgs e)
    {
        var theme = ThemePicker.SelectedItem?.ToString() ?? "System";
        _settings.Theme = theme;

        Application.Current!.UserAppTheme = theme switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };

        StatusLabel.Text = $"Theme set to {theme}.";
    }

    private void OnVisibilityToggled(object sender, ToggledEventArgs e)
    {
        _settings.IsVisibleToNearby = e.Value;
        StatusLabel.Text = e.Value
            ? "Tron is visible to nearby devices."
            : "Tron is hidden from nearby devices.";
    }

    private void OnAutoAcceptToggled(object sender, ToggledEventArgs e)
    {
        _settings.AutoAcceptTrusted = e.Value;
        StatusLabel.Text = e.Value
            ? "Trusted devices can send without approval."
            : "Trusted devices will still ask for approval.";
    }

    private void OnEncryptionToggled(object sender, ToggledEventArgs e)
    {
        _settings.EncryptionEnabled = e.Value;
        StatusLabel.Text = e.Value
            ? "Transfer encryption is on."
            : "Transfer encryption is off.";
    }

    private void OnDuplicateChanged(object sender, EventArgs e)
    {
        var mode = DuplicatePicker.SelectedItem?.ToString() ?? "Rename";
        _settings.DuplicateMode = mode;
        StatusLabel.Text = $"Duplicate files will use: {mode}.";
    }

    private void OnStorageChanged(object sender, EventArgs e)
    {
        var location = StoragePicker.SelectedItem?.ToString() ?? "Internal";
        _settings.StorageLocation = location;
        StatusLabel.Text = $"Storage location set to {location}.";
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

    private void OnEnableNotificationsClicked(object sender, EventArgs e)
    {
#if ANDROID
        var context = Platform.CurrentActivity ?? Android.App.Application.Context;

        var intent = new Android.Content.Intent(
            Android.Provider.Settings.ActionAppNotificationSettings);

        intent.PutExtra(
            Android.Provider.Settings.ExtraAppPackage,
            context.PackageName);

        intent.AddFlags(Android.Content.ActivityFlags.NewTask);
        context.StartActivity(intent);
#else
        StatusLabel.Text = "Notification settings are handled by Android for Tron background transfers.";
#endif
    }

    private void OnAllowBackgroundClicked(object sender, EventArgs e)
    {
#if ANDROID
        var context = Platform.CurrentActivity ?? Android.App.Application.Context;

        var powerManager = (Android.OS.PowerManager)context.GetSystemService(
            Android.Content.Context.PowerService)!;

        if (powerManager.IsIgnoringBatteryOptimizations(context.PackageName))
        {
            StatusLabel.Text = "Background transfers are already allowed.";
            return;
        }

        var intent = new Android.Content.Intent(
            Android.Provider.Settings.ActionRequestIgnoreBatteryOptimizations);

        intent.SetData(Android.Net.Uri.Parse($"package:{context.PackageName}"));
        intent.AddFlags(Android.Content.ActivityFlags.NewTask);

        context.StartActivity(intent);
#else
        StatusLabel.Text = "Battery optimization settings are Android-specific.";
#endif
    }

    private void OnClearTrustedClicked(object sender, EventArgs e)
    {
        _settings.ClearTrustedDevices();
        StatusLabel.Text = "Trusted devices cleared.";
    }

    private void OnClearBlockedClicked(object sender, EventArgs e)
    {
        _settings.ClearBlockedDevices();
        StatusLabel.Text = "Blocked devices cleared.";
    }

    private void OnClearFavoritesClicked(object sender, EventArgs e)
    {
        _settings.ClearFavoriteDevices();
        StatusLabel.Text = "Favorite devices cleared.";
    }

    private async void OnCheckUpdatesClicked(object sender, EventArgs e)
    {
        await DisplayAlert(
            "Check for Updates",
            $"You are using Tron {AppInfo.Current.VersionString}. This test build is up to date.",
            "OK");
    }

    private async void OnDisconnectClicked(object sender, EventArgs e)
    {
        await _wifiDirect.DisconnectAsync();
        StatusLabel.Text = "Wi-Fi Direct disconnected.";
    }
}

using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Tron.Pages;
using Tron.Services;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace Tron;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiCommunityToolkitMediaElement()
            //.UseBarcodeReader()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton<AppState>();
        builder.Services.AddSingleton<SettingsService>();
        builder.Services.AddSingleton<HistoryService>();
        builder.Services.AddSingleton<DiscoveryService>();
        builder.Services.AddSingleton<TransferService>();

#if ANDROID
        builder.Services.AddSingleton<IPermissionService, Tron.Platforms.Android.PermissionService>();
        builder.Services.AddSingleton<IBackgroundTransferService, Tron.Platforms.Android.BackgroundTransferService>();
        builder.Services.AddSingleton<IWifiDirectService, Tron.Platforms.Android.WifiDirectService>();
#else
        builder.Services.AddSingleton<IPermissionService, UnsupportedPermissionService>();
        builder.Services.AddSingleton<IBackgroundTransferService, UnsupportedBackgroundTransferService>();
        builder.Services.AddSingleton<IWifiDirectService, UnsupportedWifiDirectService>();
#endif

        builder.Services.AddSingleton<HomePage>();
        builder.Services.AddSingleton<SendPage>();
        builder.Services.AddSingleton<ReceivePage>();
        builder.Services.AddSingleton<FilesPage>();
        builder.Services.AddSingleton<HistoryPage>();
        builder.Services.AddSingleton<SettingsPage>();
        builder.Services.AddSingleton<OnboardingPage>();
        builder.Services.AddSingleton<QrBackupPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}

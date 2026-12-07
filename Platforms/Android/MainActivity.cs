using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Net;
using Android.OS;
using Android.Provider;
using Android.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Tron.Models;
using Tron.Platforms.Android;
using Tron.Services;

namespace Tron;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(
    new[] { Intent.ActionSend },
    Categories = new[] { Intent.CategoryDefault },
    DataMimeType = "*/*")]
[IntentFilter(
    new[] { Intent.ActionSendMultiple },
    Categories = new[] { Intent.CategoryDefault },
    DataMimeType = "*/*")]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        HandleShareIntent(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        HandleShareIntent(intent);
    }

    public override void OnRequestPermissionsResult(
        int requestCode,
        string[] permissions,
        [GeneratedEnum] Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
        PermissionService.OnRequestPermissionsResult(requestCode, permissions, grantResults);
    }

    private void HandleShareIntent(Intent? intent)
    {
        if (intent == null)
            return;

        var uris = new List<global::Android.Net.Uri>();

        if (intent.Action == Intent.ActionSend)
        {
            var uri = intent.GetParcelableExtra(Intent.ExtraStream) as global::Android.Net.Uri;
            if (uri != null)
                uris.Add(uri);
        }
        else if (intent.Action == Intent.ActionSendMultiple)
        {
            var list = intent.GetParcelableArrayListExtra(Intent.ExtraStream);

            if (list != null)
            {
                foreach (var item in list)
                {
                    if (item is global::Android.Net.Uri uri)
                        uris.Add(uri);
                }
            }
        }

        if (uris.Count == 0)
            return;

        var services = IPlatformApplication.Current?.Services;
        var state = services?.GetService<AppState>();
        var settings = services?.GetService<SettingsService>();

        if (state == null || settings == null)
            return;

        state.SelectedFiles.Clear();

        foreach (var uri in uris)
        {
            var fileName = GetDisplayName(uri) ?? "shared-file";
            var safeName = Path.GetFileName(fileName);
            var targetPath = Path.Combine(settings.OutgoingFolder, safeName);

            using var input = ContentResolver?.OpenInputStream(uri);
            if (input == null)
                continue;

            using var output = new FileStream(targetPath, FileMode.Create, FileAccess.Write);
            input.CopyTo(output);

            var info = new FileInfo(targetPath);

            state.SelectedFiles.Add(new SelectedTransferFile
            {
                FullPath = targetPath,
                TransferName = safeName,
                SizeText = $"{info.Length / 1024d / 1024d:0.00} MB"
            });
        }

        MainThread.BeginInvokeOnMainThread(async () =>
        {
            await Shell.Current.GoToAsync("//SendPage");
        });
    }

    private string? GetDisplayName(global::Android.Net.Uri uri)
    {
        using var cursor = ContentResolver?.Query(uri, null, null, null, null);

        if (cursor != null && cursor.MoveToFirst())
        {
            var index = cursor.GetColumnIndex(OpenableColumns.DisplayName);
            if (index >= 0)
                return cursor.GetString(index);
        }

        return uri.LastPathSegment;
    }
}

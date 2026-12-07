using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Maui.Views;
using Tron.Models;
using Tron.Services;

namespace Tron.Pages;

public partial class SendPage : ContentPage
{
    private readonly AppState _state;
    private readonly SettingsService _settings;
    private readonly IPermissionService _permissions;
    private readonly IWifiDirectService _wifiDirect;
    private readonly DiscoveryService _discovery;
    private readonly TransferService _transfer;
    private CancellationTokenSource? _cts;

    public ObservableCollection<SelectedTransferFile> SelectedFiles { get; } = new();

    public SendPage(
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

        FilesView.ItemsSource = SelectedFiles;
        _transfer.ProgressChanged += OnProgressChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        SelectedFiles.Clear();

        foreach (var file in _state.SelectedFiles)
            SelectedFiles.Add(file);

        ReceiverLabel.Text = _state.SelectedDevices.Count > 0
            ? $"Receivers: {string.Join(", ", _state.SelectedDevices.Select(d => d.Name))}"
            : _state.SelectedDevice == null
                ? "No receiver selected. Go to Home and scan."
                : $"Receiver: {_state.SelectedDevice.Name} ({_state.SelectedDevice.IpAddress})";

        SendButton.IsEnabled =
            (_state.SelectedDevice != null || _state.SelectedDevices.Count > 0) &&
            _state.SelectedFiles.Count > 0;

        StatusLabel.Text = $"{_state.SelectedFiles.Count} file(s) selected.";
    }

    private async void OnChooseFilesClicked(object sender, EventArgs e)
    {
        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
            return;

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
            return;

        var results = await FilePicker.Default.PickMultipleAsync(new PickOptions
        {
            PickerTitle = "Choose files to send with Tron"
        });

        if (results == null)
            return;

        _state.SelectedFiles.Clear();
        StatusLabel.Text = "Preparing files...";

        foreach (var file in results)
        {
            var preparedPath = await PreparePickedFileAsync(file);
            var info = new FileInfo(preparedPath);

            _state.SelectedFiles.Add(new SelectedTransferFile
            {
                FullPath = preparedPath,
                TransferName = file.FileName,
                SizeText = $"{info.Length / 1024d / 1024d:0.00} MB"
            });
        }

        RefreshSelection();
    }

    private async void OnChooseFolderClicked(object sender, EventArgs e)
    {
        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
            return;

        var result = await FolderPicker.Default.PickAsync();

        if (!result.IsSuccessful || result.Folder == null)
            return;

        var folderPath = result.Folder.Path;

        if (!Directory.Exists(folderPath))
        {
            await DisplayAlert("Folder Not Available", "This folder cannot be read as a local folder on this device.", "OK");
            return;
        }

        _state.SelectedFiles.Clear();

        var folderName = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var files = Directory.GetFiles(folderPath, "*", SearchOption.AllDirectories);

        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(folderPath, file).Replace('\\', '/');
            var info = new FileInfo(file);

            _state.SelectedFiles.Add(new SelectedTransferFile
            {
                FullPath = file,
                TransferName = $"{folderName}/{relative}",
                SizeText = $"{info.Length / 1024d / 1024d:0.00} MB"
            });
        }

        RefreshSelection();
    }

    private async Task<string> PreparePickedFileAsync(FileResult file)
    {
        var safeName = Path.GetFileName(file.FileName);
        var targetPath = Path.Combine(_settings.OutgoingFolder, safeName);

        if (File.Exists(targetPath))
        {
            var name = Path.GetFileNameWithoutExtension(safeName);
            var extension = Path.GetExtension(safeName);
            targetPath = Path.Combine(_settings.OutgoingFolder, $"{name}_{DateTime.Now:yyyyMMddHHmmss}{extension}");
        }

        await using var input = await file.OpenReadAsync();
        await using var output = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 128, true);

        await input.CopyToAsync(output);
        return targetPath;
    }

    private void OnPlayPreviewClicked(object sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        var path = button.CommandParameter?.ToString();
        if (string.IsNullOrWhiteSpace(path))
            return;

        var extension = Path.GetExtension(path).ToLowerInvariant();

        var mediaExtensions = new[]
        {
            ".mp3", ".wav", ".m4a", ".aac", ".ogg",
            ".mp4", ".mov", ".mkv", ".webm"
        };

        if (!mediaExtensions.Contains(extension))
        {
            StatusLabel.Text = "Preview is available for audio and video files.";
            return;
        }

        PreviewPlayer.Source = MediaSource.FromFile(path);
        PreviewPlayer.Play();
        StatusLabel.Text = $"Previewing {Path.GetFileName(path)}";
    }

    private void OnRemoveFileClicked(object sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        var path = button.CommandParameter?.ToString();
        if (string.IsNullOrWhiteSpace(path))
            return;

        var item = _state.SelectedFiles.FirstOrDefault(f => f.FullPath == path);
        if (item != null)
            _state.SelectedFiles.Remove(item);

        RefreshSelection();
    }

    private async void OnSendClicked(object sender, EventArgs e)
    {
        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
            return;

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
            return;

        var receivers = _state.SelectedDevices.Count > 0
            ? _state.SelectedDevices
            : _state.SelectedDevice != null
                ? new List<TronDevice> { _state.SelectedDevice }
                : new List<TronDevice>();

        if (receivers.Count == 0)
        {
            await DisplayAlert("No Receiver", "Go to Home, scan, and select a nearby Tron first.", "OK");
            return;
        }

        if (_state.SelectedFiles.Count == 0)
        {
            await DisplayAlert("No Files", "Choose files or a folder first.", "OK");
            return;
        }

        try
        {
            PreviewPlayer.Stop();

            _cts = new CancellationTokenSource();
            SendButton.IsEnabled = false;
            StatusLabel.Text = "Sending in background...";

            foreach (var receiver in receivers)
            {
                var ip = await ConnectAndResolveAsync(receiver, _cts.Token);

                if (string.IsNullOrWhiteSpace(ip))
                    throw new Exception($"Could not connect to {receiver.Name}.");

                await _transfer.SendFilesAsync(ip, _state.SelectedFiles, _cts.Token);
            }

            StatusLabel.Text = "All files sent.";
        }
        catch (OperationCanceledException)
        {
            StatusLabel.Text = "Transfer cancelled.";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = ex.Message;
        }
        finally
        {
            SendButton.IsEnabled = true;
        }
    }

    private async Task<string?> ConnectAndResolveAsync(TronDevice receiver, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(receiver.IpAddress) && _wifiDirect.IsConnected)
            return receiver.IpAddress;

        if (!string.IsNullOrWhiteSpace(receiver.IpAddress) && receiver.Platform == "QR Backup")
            return receiver.IpAddress;

        var connectedTcs = new TaskCompletionSource<bool>();

        void Handler()
        {
            connectedTcs.TrySetResult(true);
        }

        _wifiDirect.Connected += Handler;

        try
        {
            await _wifiDirect.ConnectAsync(receiver);

            var completed = await Task.WhenAny(
                connectedTcs.Task,
                Task.Delay(TimeSpan.FromSeconds(25), cancellationToken));

            if (completed != connectedTcs.Task)
                return null;

            var ip = await _discovery.DiscoverPeerIpAsync(
                _wifiDirect.GroupOwnerIp,
                _wifiDirect.IsGroupOwner);

            receiver.IpAddress = ip ?? string.Empty;
            return ip;
        }
        finally
        {
            _wifiDirect.Connected -= Handler;
        }
    }

    private async void OnSendTronAppClicked(object sender, EventArgs e)
    {
        var permissionsGranted = await _permissions.RequestTronPermissionsAsync();
        if (!permissionsGranted)
            return;

        var wifiReady = await _wifiDirect.EnsureWifiEnabledAsync();
        if (!wifiReady)
            return;

        var receiver = _state.SelectedDevice ?? _state.SelectedDevices.FirstOrDefault();

        if (receiver == null)
        {
            await DisplayAlert("No Receiver", "Connect to a nearby Tron first.", "OK");
            return;
        }

        try
        {
#if ANDROID
            PreviewPlayer.Stop();

            var context = Platform.CurrentActivity ?? Android.App.Application.Context;
            var apkPath = context.ApplicationInfo!.SourceDir;
            var info = new FileInfo(apkPath);

            _cts = new CancellationTokenSource();
            StatusLabel.Text = "Sending Tron app in background...";

            var ip = await ConnectAndResolveAsync(receiver, _cts.Token);

            if (string.IsNullOrWhiteSpace(ip))
                throw new Exception("Could not connect to receiver.");

            await _transfer.SendFilesAsync(
                ip,
                new[]
                {
                    new SelectedTransferFile
                    {
                        FullPath = apkPath,
                        TransferName = "Tron.apk",
                        SizeText = $"{info.Length / 1024d / 1024d:0.00} MB"
                    }
                },
                _cts.Token);

            StatusLabel.Text = "Tron app sent.";
#else
            await DisplayAlert("Not Supported", "Sending the Tron app file is supported on Android.", "OK");
#endif
        }
        catch (Exception ex)
        {
            StatusLabel.Text = ex.Message;
        }
    }

    private void OnPauseClicked(object sender, EventArgs e)
    {
        _transfer.Pause();
        StatusLabel.Text = "Transfer paused.";
    }

    private void OnResumeClicked(object sender, EventArgs e)
    {
        _transfer.Resume();
        StatusLabel.Text = "Transfer resumed.";
    }

    private void OnCancelClicked(object sender, EventArgs e)
    {
        _cts?.Cancel();
        _transfer.Resume();
        StatusLabel.Text = "Cancelling transfer...";
    }

    private void OnProgressChanged(TransferProgressInfo info)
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

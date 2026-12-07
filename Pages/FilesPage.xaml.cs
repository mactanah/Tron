using System.Collections.ObjectModel;
using CommunityToolkit.Maui.Views;
using Tron.Services;

namespace Tron.Pages;

public partial class FilesPage : ContentPage
{
    private readonly SettingsService _settings;
    private readonly HistoryService _history;
    private readonly IBackgroundTransferService _background;

    private readonly List<ReceivedFileItem> _allFiles = new();
    private readonly List<ReceivedFileItem> _playlist = new();
    private readonly List<ReceivedFileItem> _imageFiles = new();
    private int _playlistIndex;
    private int _imageIndex;
    private double _imageScale = 1;

    public ObservableCollection<ReceivedFileItem> Files { get; } = new();

    public FilesPage(SettingsService settings, HistoryService history, IBackgroundTransferService background)
    {
        InitializeComponent();

        _settings = settings;
        _history = history;
        _background = background;

        FilesView.ItemsSource = Files;
        FilterPicker.SelectedIndex = 0;
        SortPicker.SelectedIndex = 0;

        Player.MediaEnded += async (sender, e) => await OnMediaEndedAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimateInAsync(RootLayout);
        LoadFiles();
    }

    private void OnRefreshClicked(object sender, EventArgs e)
    {
        LoadFiles();
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilters();
    }

    private void OnFilterChanged(object sender, EventArgs e)
    {
        ApplyFilters();
    }

    private void LoadFiles()
    {
        _allFiles.Clear();

        var files = Directory.GetFiles(_settings.FilesFolder, "*", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".part", StringComparison.OrdinalIgnoreCase));

        foreach (var file in files)
        {
            var info = new FileInfo(file);

            _allFiles.Add(new ReceivedFileItem
            {
                FileName = info.Name,
                FullPath = info.FullName,
                Size = info.Length,
                SizeText = $"{info.Length / 1024d / 1024d:0.00} MB",
                LastWriteTime = info.LastWriteTime
            });
        }

        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var query = _allFiles.AsEnumerable();

        var search = SearchBar.Text?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(f => f.FileName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var filter = FilterPicker.SelectedItem?.ToString() ?? "All";

        query = filter switch
        {
            "Audio" => query.Where(f => IsAudio(f.FullPath)),
            "Video" => query.Where(f => IsVideo(f.FullPath)),
            "Images" => query.Where(f => IsImage(f.FullPath)),
            "Documents" => query.Where(f => IsDocument(f.FullPath)),
            "Apps" => query.Where(f => f.FullPath.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)),
            "Recent" => query.OrderByDescending(f => f.LastWriteTime).Take(20),
            _ => query
        };

        var sort = SortPicker.SelectedItem?.ToString() ?? "Newest";

        query = sort switch
        {
            "Name" => query.OrderBy(f => f.FileName),
            "Size" => query.OrderByDescending(f => f.Size),
            _ => query.OrderByDescending(f => f.LastWriteTime)
        };

        Files.Clear();

        foreach (var file in query)
            Files.Add(file);

        _playlist.Clear();
        _playlist.AddRange(_allFiles.Where(f => IsAudio(f.FullPath) || IsVideo(f.FullPath)).OrderBy(f => f.FileName));

        _imageFiles.Clear();
        _imageFiles.AddRange(_allFiles.Where(f => IsImage(f.FullPath)).OrderBy(f => f.FileName));
    }

    private async void OnFileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not ReceivedFileItem item)
            return;

        if (IsAudio(item.FullPath) || IsVideo(item.FullPath))
        {
            _playlistIndex = _playlist.FindIndex(f => f.FullPath == item.FullPath);
            await PlayPlaylistItemAsync();
            return;
        }

        if (IsImage(item.FullPath))
        {
            _imageIndex = _imageFiles.FindIndex(f => f.FullPath == item.FullPath);
            ShowImage();
            return;
        }

        await Launcher.Default.OpenAsync(new OpenFileRequest
        {
            File = new ReadOnlyFile(item.FullPath)
        });
    }

    private async Task PlayPlaylistItemAsync()
    {
        if (_playlistIndex < 0 || _playlistIndex >= _playlist.Count)
            return;

        var item = _playlist[_playlistIndex];

        ImagePreview.IsVisible = false;
        Player.IsVisible = true;
        Player.Source = MediaSource.FromFile(item.FullPath);
        Player.Play();

        await _background.StartAsync($"Tron is playing {item.FileName}.");
    }

    private async Task OnMediaEndedAsync()
    {
        _playlistIndex++;

        if (_playlistIndex >= _playlist.Count)
        {
            await _background.StopAsync();
            return;
        }

        await PlayPlaylistItemAsync();
    }

    private async void OnPreviousClicked(object sender, EventArgs e)
    {
        _playlistIndex = Math.Max(_playlistIndex - 1, 0);
        await PlayPlaylistItemAsync();
    }

    private async void OnNextClicked(object sender, EventArgs e)
    {
        _playlistIndex = Math.Min(_playlistIndex + 1, _playlist.Count - 1);
        await PlayPlaylistItemAsync();
    }

    private async void OnStopPlayerClicked(object sender, EventArgs e)
    {
        Player.Stop();
        await _background.StopAsync();
    }

    private void ShowImage()
    {
        if (_imageIndex < 0 || _imageIndex >= _imageFiles.Count)
            return;

        Player.Stop();
        Player.IsVisible = false;
        ImagePreview.IsVisible = true;
        ImagePreview.Scale = 1;
        _imageScale = 1;
        ImagePreview.Source = ImageSource.FromFile(_imageFiles[_imageIndex].FullPath);
    }

    private void OnPreviousImageClicked(object sender, EventArgs e)
    {
        _imageIndex = Math.Max(_imageIndex - 1, 0);
        ShowImage();
    }

    private void OnNextImageClicked(object sender, EventArgs e)
    {
        _imageIndex = Math.Min(_imageIndex + 1, _imageFiles.Count - 1);
        ShowImage();
    }

    private void OnPinchUpdated(object sender, PinchGestureUpdatedEventArgs e)
    {
        if (e.Status == GestureStatus.Running)
        {
            _imageScale *= e.Scale;
            _imageScale = Math.Clamp(_imageScale, 1, 4);
            ImagePreview.Scale = _imageScale;
        }
    }

    private async void OnDetailsClicked(object sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        var path = button.CommandParameter?.ToString();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;

        var info = new FileInfo(path);
        var history = _history.FindByPath(path);

        var message =
            $"Name: {info.Name}\n" +
            $"Size: {info.Length / 1024d / 1024d:0.00} MB\n" +
            $"Type: {info.Extension}\n" +
            $"Date: {info.LastWriteTime:dd MMM yyyy, HH:mm}\n" +
            $"Sender: {history?.Device ?? "Unknown"}\n" +
            $"Path: {info.FullName}";

        await DisplayAlert("File Details", message, "OK");
    }

    private async void OnShareFileClicked(object sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        var path = button.CommandParameter?.ToString();
        if (string.IsNullOrWhiteSpace(path))
            return;

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Share file",
            File = new ShareFile(path)
        });
    }

    private async void OnDeleteFileClicked(object sender, EventArgs e)
    {
        if (sender is not Button button)
            return;

        var path = button.CommandParameter?.ToString();
        if (string.IsNullOrWhiteSpace(path))
            return;

        var confirmed = await DisplayAlert(
            "Delete File",
            $"Delete {Path.GetFileName(path)}?",
            "Delete",
            "Cancel");

        if (!confirmed)
            return;

        Player.Stop();
        await _background.StopAsync();

        if (File.Exists(path))
            File.Delete(path);

        LoadFiles();
    }

    private static bool IsAudio(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return new[] { ".mp3", ".wav", ".m4a", ".aac", ".ogg" }.Contains(extension);
    }

    private static bool IsVideo(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return new[] { ".mp4", ".mov", ".mkv", ".webm" }.Contains(extension);
    }

    private static bool IsImage(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" }.Contains(extension);
    }

    private static bool IsDocument(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt" }.Contains(extension);
    }

    public class ReceivedFileItem
    {
        public string FileName { get; set; } = string.Empty;
        public string FullPath { get; set; } = string.Empty;
        public long Size { get; set; }
        public string SizeText { get; set; } = string.Empty;
        public DateTime LastWriteTime { get; set; }
    }
}

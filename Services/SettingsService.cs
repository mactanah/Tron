using System.Text.Json;

namespace Tron.Services;

public class SettingsService
{
    private const string DisplayNameKey = "DisplayName";
    private const string TrustedDevicesKey = "TrustedDevices";
    private const string BlockedDevicesKey = "BlockedDevices";
    private const string FavoriteDevicesKey = "FavoriteDevices";

    public string DisplayName
    {
        get => Preferences.Get(DisplayNameKey, DeviceInfo.Name);
        set => Preferences.Set(DisplayNameKey, value);
    }

    public string Theme
    {
        get => Preferences.Get("Theme", "System");
        set => Preferences.Set("Theme", value);
    }

    public bool HasSeenOnboarding
    {
        get => Preferences.Get("HasSeenOnboarding", false);
        set => Preferences.Set("HasSeenOnboarding", value);
    }

    public bool IsVisibleToNearby
    {
        get => Preferences.Get("IsVisibleToNearby", true);
        set => Preferences.Set("IsVisibleToNearby", value);
    }

    public bool AutoAcceptTrusted
    {
        get => Preferences.Get("AutoAcceptTrusted", true);
        set => Preferences.Set("AutoAcceptTrusted", value);
    }

    public bool EncryptionEnabled
    {
        get => Preferences.Get("EncryptionEnabled", true);
        set => Preferences.Set("EncryptionEnabled", value);
    }

    public string DuplicateMode
    {
        get => Preferences.Get("DuplicateMode", "Rename");
        set => Preferences.Set("DuplicateMode", value);
    }

    public string StorageLocation
    {
        get => Preferences.Get("StorageLocation", "Internal");
        set => Preferences.Set("StorageLocation", value);
    }

    public HashSet<string> TrustedDevices => ReadSet(TrustedDevicesKey);
    public HashSet<string> BlockedDevices => ReadSet(BlockedDevicesKey);
    public HashSet<string> FavoriteDevices => ReadSet(FavoriteDevicesKey);

    public bool IsTrusted(string deviceKey) => TrustedDevices.Contains(deviceKey);
    public bool IsBlocked(string deviceKey) => BlockedDevices.Contains(deviceKey);
    public bool IsFavorite(string deviceKey) => FavoriteDevices.Contains(deviceKey);

    public void TrustDevice(string deviceKey)
    {
        var set = TrustedDevices;
        set.Add(deviceKey);
        WriteSet(TrustedDevicesKey, set);
    }

    public void BlockDevice(string deviceKey)
    {
        var set = BlockedDevices;
        set.Add(deviceKey);
        WriteSet(BlockedDevicesKey, set);
    }

    public void ToggleFavorite(string deviceKey)
    {
        var set = FavoriteDevices;

        if (set.Contains(deviceKey))
            set.Remove(deviceKey);
        else
            set.Add(deviceKey);

        WriteSet(FavoriteDevicesKey, set);
    }

    public void ClearTrustedDevices() => WriteSet(TrustedDevicesKey, new HashSet<string>());
    public void ClearBlockedDevices() => WriteSet(BlockedDevicesKey, new HashSet<string>());
    public void ClearFavoriteDevices() => WriteSet(FavoriteDevicesKey, new HashSet<string>());

    public string FilesFolder
    {
        get
        {
            string folder;

#if ANDROID
            if (StorageLocation == "External")
            {
                var external = Android.App.Application.Context.GetExternalFilesDir(Android.OS.Environment.DirectoryDownloads);
                folder = Path.Combine(external?.AbsolutePath ?? FileSystem.AppDataDirectory, "Tron");
            }
            else
            {
                folder = Path.Combine(FileSystem.AppDataDirectory, "TronFiles");
            }
#else
            folder = Path.Combine(FileSystem.AppDataDirectory, "TronFiles");
#endif

            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    public string OutgoingFolder
    {
        get
        {
            var folder = Path.Combine(FileSystem.CacheDirectory, "TronOutgoing");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    private static HashSet<string> ReadSet(string key)
    {
        var json = Preferences.Get(key, "[]");
        return JsonSerializer.Deserialize<HashSet<string>>(json) ?? new HashSet<string>();
    }

    private static void WriteSet(string key, HashSet<string> value)
    {
        Preferences.Set(key, JsonSerializer.Serialize(value));
    }
}

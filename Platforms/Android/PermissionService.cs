using Android;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Tron.Services;

namespace Tron.Platforms.Android;

public class PermissionService : IPermissionService
{
    private const int RequestCode = 1001;
    private const int CameraRequestCode = 1002;
    private static TaskCompletionSource<bool>? _permissionTcs;
    private static TaskCompletionSource<bool>? _cameraTcs;

    public async Task<bool> RequestTronPermissionsAsync()
    {
        var activity = Platform.CurrentActivity;
        if (activity == null)
            return false;

        var permissions = new List<string>();

        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
        {
            permissions.Add(Manifest.Permission.NearbyWifiDevices);
            permissions.Add(Manifest.Permission.PostNotifications);
        }
        else
        {
            permissions.Add(Manifest.Permission.AccessFineLocation);
        }

        var missing = permissions
            .Where(p => ContextCompat.CheckSelfPermission(activity, p) != Permission.Granted)
            .ToArray();

        if (missing.Length == 0)
            return HasWifiPermission(activity);

        _permissionTcs = new TaskCompletionSource<bool>();
        ActivityCompat.RequestPermissions(activity, missing, RequestCode);

        return await _permissionTcs.Task;
    }

    public async Task<bool> RequestCameraPermissionAsync()
    {
        var activity = Platform.CurrentActivity;
        if (activity == null)
            return false;

        if (ContextCompat.CheckSelfPermission(activity, Manifest.Permission.Camera) == Permission.Granted)
            return true;

        _cameraTcs = new TaskCompletionSource<bool>();
        ActivityCompat.RequestPermissions(activity, new[] { Manifest.Permission.Camera }, CameraRequestCode);

        return await _cameraTcs.Task;
    }

    public static void OnRequestPermissionsResult(
        int requestCode,
        string[] permissions,
        Permission[] grantResults)
    {
        var activity = Platform.CurrentActivity;

        if (requestCode == RequestCode)
        {
            var granted = activity != null && HasWifiPermission(activity);
            _permissionTcs?.TrySetResult(granted);
            _permissionTcs = null;
        }

        if (requestCode == CameraRequestCode)
        {
            var granted = activity != null &&
                ContextCompat.CheckSelfPermission(activity, Manifest.Permission.Camera) == Permission.Granted;

            _cameraTcs?.TrySetResult(granted);
            _cameraTcs = null;
        }
    }

    private static bool HasWifiPermission(global::Android.App.Activity activity)
    {
        if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
        {
            return ContextCompat.CheckSelfPermission(activity, Manifest.Permission.NearbyWifiDevices) == Permission.Granted;
        }

        return ContextCompat.CheckSelfPermission(activity, Manifest.Permission.AccessFineLocation) == Permission.Granted;
    }
}

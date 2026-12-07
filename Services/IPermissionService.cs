namespace Tron.Services;

public interface IPermissionService
{
    Task<bool> RequestTronPermissionsAsync();
    Task<bool> RequestCameraPermissionAsync();
}

public class UnsupportedPermissionService : IPermissionService
{
    public async Task<bool> RequestTronPermissionsAsync()
    {
        var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        return status == PermissionStatus.Granted;
    }

    public async Task<bool> RequestCameraPermissionAsync()
    {
        var status = await Permissions.RequestAsync<Permissions.Camera>();
        return status == PermissionStatus.Granted;
    }
}

namespace Tron.Models;

public class TronDevice
{
    public string Name { get; set; } = string.Empty;
    public string Platform { get; set; } = string.Empty;
    public string DeviceAddress { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public bool IsTrusted { get; set; }
    public bool IsFavorite { get; set; }
    public string FavoriteText => IsFavorite ? "Favorite" : "Add Favorite";
    public DateTime LastSeen { get; set; } = DateTime.Now;
}

using Tron.Models;

namespace Tron.Services;

public class AppState
{
    public TronDevice? SelectedDevice { get; set; }
    public List<TronDevice> SelectedDevices { get; set; } = new();
    public List<SelectedTransferFile> SelectedFiles { get; set; } = new();
}

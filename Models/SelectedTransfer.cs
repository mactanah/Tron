namespace Tron.Models;

public class SelectedTransferFile
{
    public string FullPath { get; set; } = string.Empty;
    public string TransferName { get; set; } = string.Empty;
    public string FileName => Path.GetFileName(TransferName);
    public string SizeText { get; set; } = string.Empty;
}

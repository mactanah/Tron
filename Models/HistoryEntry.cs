namespace Tron.Models;

public class HistoryEntry
{
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public long Size { get; set; }
    public string Device { get; set; } = string.Empty;
    public string Direction { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.Now;

    public string SizeText => $"{Size / 1024d / 1024d:0.00} MB";
    public string DateText => Date.ToString("dd MMM yyyy, HH:mm");
}

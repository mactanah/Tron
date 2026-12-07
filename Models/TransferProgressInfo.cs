namespace Tron.Models;

public class TransferProgressInfo
{
    public string FileName { get; set; } = string.Empty;
    public long BytesTransferred { get; set; }
    public long TotalBytes { get; set; }
    public bool IsSending { get; set; }
    public bool IsCompleted { get; set; }
    public string Message { get; set; } = string.Empty;
    public double SpeedBytesPerSecond { get; set; }
    public double EtaSeconds { get; set; }

    public double Percent => TotalBytes <= 0 ? 0 : (double)BytesTransferred / TotalBytes;
    public string PercentText => $"{Percent:P0}";
    public string SpeedText => SpeedBytesPerSecond <= 0 ? "0 MB/s" : $"{SpeedBytesPerSecond / 1024d / 1024d:0.00} MB/s";
    public string EtaText => EtaSeconds <= 0 || double.IsInfinity(EtaSeconds) ? "Calculating..." : TimeSpan.FromSeconds(EtaSeconds).ToString(@"hh\:mm\:ss");
}

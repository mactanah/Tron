using System.Text.Json;
using Tron.Models;

namespace Tron.Services;

public class HistoryService
{
    private readonly string _historyPath = Path.Combine(FileSystem.AppDataDirectory, "tron-history.json");
    private readonly object _lock = new();

    public List<HistoryEntry> GetHistory()
    {
        lock (_lock)
        {
            if (!File.Exists(_historyPath))
                return new List<HistoryEntry>();

            var json = File.ReadAllText(_historyPath);
            return JsonSerializer.Deserialize<List<HistoryEntry>>(json) ?? new List<HistoryEntry>();
        }
    }

    public void Add(HistoryEntry entry)
    {
        lock (_lock)
        {
            var history = GetHistory();
            history.Insert(0, entry);

            var json = JsonSerializer.Serialize(history);
            File.WriteAllText(_historyPath, json);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            if (File.Exists(_historyPath))
                File.Delete(_historyPath);
        }
    }

    public HistoryEntry? FindByPath(string path)
    {
        return GetHistory().FirstOrDefault(h => h.FilePath == path);
    }
}

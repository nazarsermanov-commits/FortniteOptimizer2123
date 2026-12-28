using System.IO;
using System.Text.Json;

namespace FortniteOptimizer2.Services;

public sealed class HistoryService
{
    private readonly string _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FortniteOptimizer2");
    private string PathName => Path.Combine(_folder, "history.json");
    public List<string> Load()
    {
        try { return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(PathName)) ?? new(); }
        catch { return new(); }
    }
    public void Add(string item)
    {
        var list = Load();
        list.Insert(0, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} — {item}");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(PathName, JsonSerializer.Serialize(list.Take(200), new JsonSerializerOptions { WriteIndented = true }));
    }
}
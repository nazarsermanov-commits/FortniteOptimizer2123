using System.IO;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace FortniteOptimizer2.Services;

public sealed class PresentMonService
{
    private Process? _process;
    public string? CsvPath { get; private set; }

    public bool IsRunning => _process is { HasExited: false };

    public void Start(string executablePath, string processName = "FortniteClient-Win64-Shipping.exe")
    {
        if (!File.Exists(executablePath)) throw new FileNotFoundException("PresentMon.exe не найден.", executablePath);
        if (IsRunning) throw new InvalidOperationException("Сбор уже выполняется.");
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FortniteOptimizer2", "Captures");
        Directory.CreateDirectory(folder);
        CsvPath = Path.Combine(folder, $"capture-{DateTime.Now:yyyyMMdd-HHmmss}.csv");
        // PresentMon CLI 2.x syntax. Some releases use different option names; see README compatibility notes.
        var args = $"--process_name \"{processName}\" --output_file \"{CsvPath}\" --timed 60 --terminate_after_timed --no_console_stats";
        _process = Process.Start(new ProcessStartInfo(executablePath, args)
        {
            UseShellExecute = false, CreateNoWindow = true
        });
        if (_process == null) throw new InvalidOperationException("Не удалось запустить PresentMon.");
    }

    public async Task StopAsync()
    {
        if (_process is { HasExited: false })
        {
            _process.Kill(true);
            await _process.WaitForExitAsync();
        }
    }

    public static PresentMonSummary? ReadSummary(string csvPath)
    {
        if (!File.Exists(csvPath)) return null;
        using var reader = new StreamReader(csvPath);
        var header = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(header)) return null;
        var columns = header.Split(',').Select((name, index) => (name: name.Trim().Trim('"'), index))
            .ToDictionary(x => x.name, x => x.index, StringComparer.OrdinalIgnoreCase);
        string? frameColumn = columns.Keys.FirstOrDefault(x => x.Equals("MsBetweenPresents", StringComparison.OrdinalIgnoreCase))
            ?? columns.Keys.FirstOrDefault(x => x.Equals("MsBetweenDisplayChange", StringComparison.OrdinalIgnoreCase));
        if (frameColumn == null) return null;
        var values = new List<double>();
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            var cells = line.Split(',');
            if (columns[frameColumn] >= cells.Length) continue;
            if (double.TryParse(cells[columns[frameColumn]].Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var ms)
                && ms > 0 && ms < 1000) values.Add(ms);
        }
        if (values.Count == 0) return null;
        var fps = values.Select(x => 1000d / x).ToArray();
        var sorted = fps.OrderBy(x => x).ToArray();
        int lowCount = Math.Max(1, (int)Math.Ceiling(sorted.Length * 0.01));
        double onePercentLow = sorted.Take(lowCount).Average();
        return new(values.Count, fps.Average(), onePercentLow, values.Average(), values.OrderBy(x => x).ElementAt(Math.Clamp((int)(values.Count * .99), 0, values.Count - 1)));
    }
}

public sealed record PresentMonSummary(int Frames, double AverageFps, double OnePercentLow, double AverageFrameMs, double P99FrameMs);
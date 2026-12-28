using Microsoft.Win32;
using System.Diagnostics;
using System.Text.Json;

namespace FortniteOptimizer2.Services;

public sealed class TweakService
{
    private readonly string _folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FortniteOptimizer2", "Backups");

    private string GameDvrBackupPath => Path.Combine(_folder, "game-dvr-backup.json");
    private string PowerBackupPath => Path.Combine(_folder, "power-plan-backup.json");

    private sealed record RegistryBackup(string SubKey, string Name, bool KeyExisted,
        bool ValueExisted, string? Value, RegistryValueKind Kind);
    private sealed record PowerBackup(string OriginalScheme);

    public bool IsGameDvrBackupAvailable => File.Exists(GameDvrBackupPath);
    public bool IsPowerBackupAvailable => File.Exists(PowerBackupPath);

    public string ApplyGameDvrTweak()
    {
        Directory.CreateDirectory(_folder);
        if (!File.Exists(GameDvrBackupPath))
        {
            var backups = new[]
            {
                Capture(@"System\GameConfigStore", "GameDVR_Enabled"),
                Capture(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled")
            };
            File.WriteAllText(GameDvrBackupPath, JsonSerializer.Serialize(backups, new JsonSerializerOptions { WriteIndented = true }));
        }

        SetDword(@"System\GameConfigStore", "GameDVR_Enabled", 0);
        SetDword(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
        return "Фоновая запись Game DVR отключена для текущего пользователя. Исходные значения сохранены для отката.";
    }

    public string RestoreGameDvrTweak()
    {
        if (!File.Exists(GameDvrBackupPath)) return "Резервная копия Game DVR не найдена — восстанавливать нечего.";
        var backups = JsonSerializer.Deserialize<List<RegistryBackup>>(File.ReadAllText(GameDvrBackupPath)) ?? new();
        foreach (var item in backups) Restore(item);
        File.Delete(GameDvrBackupPath);
        return "Исходные параметры Game DVR восстановлены.";
    }

    public string ApplyHighPerformancePlan()
    {
        Directory.CreateDirectory(_folder);
        if (!File.Exists(PowerBackupPath))
        {
            var current = RunPowerCfg("/getactivescheme");
            var match = System.Text.RegularExpressions.Regex.Match(current, @"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}");
            if (!match.Success) throw new InvalidOperationException("Не удалось определить текущую схему электропитания. Ничего не изменено.");
            File.WriteAllText(PowerBackupPath, JsonSerializer.Serialize(new PowerBackup(match.Value)));
        }

        var result = RunPowerCfg("/setactive SCHEME_MIN");
        if (!string.IsNullOrWhiteSpace(result) && result.Contains("unable", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(result);
        return "Включена схема «Высокая производительность». Она может увеличить энергопотребление и нагрев. Исходная схема сохранена для отката.";
    }

    public string RestorePowerPlan()
    {
        if (!File.Exists(PowerBackupPath)) return "Резервная копия схемы питания не найдена.";
        var backup = JsonSerializer.Deserialize<PowerBackup>(File.ReadAllText(PowerBackupPath));
        if (backup == null || string.IsNullOrWhiteSpace(backup.OriginalScheme))
            throw new InvalidOperationException("Файл резервной копии схемы питания повреждён.");
        RunPowerCfg($"/setactive {backup.OriginalScheme}");
        File.Delete(PowerBackupPath);
        return "Исходная схема электропитания восстановлена.";
    }

    private static RegistryBackup Capture(string subKey, string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(subKey, writable: false);
        if (key == null) return new(subKey, name, false, false, null, RegistryValueKind.DWord);
        var value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value == null) return new(subKey, name, true, false, null, RegistryValueKind.DWord);
        var kind = key.GetValueKind(name);
        return new(subKey, name, true, true, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), kind);
    }

    private static void SetDword(string subKey, string name, int value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(subKey, writable: true)
            ?? throw new InvalidOperationException($"Не удалось открыть раздел реестра HKCU\\{subKey}.");
        key.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void Restore(RegistryBackup item)
    {
        using var key = Registry.CurrentUser.OpenSubKey(item.SubKey, writable: true);
        if (item.ValueExisted)
        {
            using var writable = key ?? Registry.CurrentUser.CreateSubKey(item.SubKey, writable: true);
            if (writable == null) throw new InvalidOperationException($"Не удалось восстановить {item.Name}.");
            object value = item.Kind switch
            {
                RegistryValueKind.DWord => int.TryParse(item.Value, out var i) ? i : 0,
                RegistryValueKind.QWord => long.TryParse(item.Value, out var l) ? l : 0L,
                RegistryValueKind.String => item.Value ?? string.Empty,
                RegistryValueKind.ExpandString => item.Value ?? string.Empty,
                _ => item.Value ?? string.Empty
            };
            writable.SetValue(item.Name, value, item.Kind);
        }
        else if (key != null && key.GetValue(item.Name, null) != null)
        {
            key.DeleteValue(item.Name, throwOnMissingValue: false);
        }

        if (!item.KeyExisted)
        {
            try { Registry.CurrentUser.DeleteSubKey(item.SubKey, throwOnMissingSubKey: false); } catch { }
        }
    }

    private static string RunPowerCfg(string arguments)
    {
        var start = new ProcessStartInfo("powercfg.exe", arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Не удалось запустить powercfg.exe.");
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? stdout : stderr);
        return stdout;
    }
}

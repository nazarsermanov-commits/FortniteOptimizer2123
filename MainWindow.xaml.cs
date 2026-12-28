using FortniteOptimizer2.Models;
using FortniteOptimizer2.Services;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FortniteOptimizer2;

public partial class MainWindow : Window
{
    private readonly HardwareMonitorService _hardware = new();
    private readonly NetworkAnalyzerService _network = new();
    private readonly HistoryService _history = new();
    private readonly TweakService _tweaks = new();
    private readonly DispatcherTimer _hardwareTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly ObservableCollection<MetricSnapshot> _snapshots = new();
    private string? _presentMonExe;
    private PresentMonService? _presentMon;
    private string? _capturePath;

    public MainWindow()
    {
        InitializeComponent();
        HardwareGrid.ItemsSource = _snapshots;
        HardwareChart.SizeChanged += (_, _) => RenderHardwareChart();
        LoadSystemInfo();
        HistoryList.ItemsSource = _history.Load();
        GameDvrStatus.Text = _tweaks.IsGameDvrBackupAvailable ? "Статус: есть резервная копия; можно откатить." : "Статус: исходные настройки не менялись приложением.";
        PowerPlanStatus.Text = _tweaks.IsPowerBackupAvailable ? "Статус: есть резервная копия исходной схемы питания; можно откатить." : "Статус: текущая схема питания не изменялась приложением.";
        _hardwareTimer.Tick += (_, _) => ReadHardware();
    }

    private void LoadSystemInfo()
    {
        CpuInfo.Text = Wmi("SELECT Name FROM Win32_Processor", "Name");
        GpuInfo.Text = Wmi("SELECT Name FROM Win32_VideoController", "Name");
        var mem = Wmi("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem", "TotalPhysicalMemory");
        if (ulong.TryParse(mem, out var bytes)) RamInfo.Text = $"{bytes / 1024d / 1024 / 1024:0.0} GB";
        else RamInfo.Text = "Не удалось определить";
        try
        {
            using var ramSearcher = new ManagementObjectSearcher("SELECT Speed, ConfiguredClockSpeed, Capacity FROM Win32_PhysicalMemory");
            var modules = ramSearcher.Get().Cast<ManagementObject>().ToList();
            var speeds = modules.Select(m => Convert.ToUInt32(m["ConfiguredClockSpeed"] ?? m["Speed"] ?? 0)).Where(v => v > 0).Distinct().ToList();
            var totalModulesGb = modules.Sum(m => Convert.ToDouble(m["Capacity"] ?? 0)) / 1024d / 1024 / 1024;
            RamSpeedInfo.Text = modules.Count == 0 ? "Частота модулей: недоступна" :
                $"Модулей: {modules.Count} • Объём по модулям: {totalModulesGb:0.#} GB • Скорость: {(speeds.Count == 1 ? speeds[0] + " MHz" : speeds.Count > 1 ? string.Join("/", speeds) + " MHz" : "не определена")}";
        }
        catch { RamSpeedInfo.Text = "Частота модулей: недоступна через WMI"; }
        WindowsInfo.Text = $"{RuntimeInformation.OSDescription} • {(Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit")}";
    }

    private static string Wmi(string query, string field)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            return string.Join(", ", searcher.Get().Cast<ManagementObject>().Select(x => x[field]?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)));
        }
        catch { return "Недоступно"; }
    }

    private void StartHardware_Click(object sender, RoutedEventArgs e)
    {
        _hardwareTimer.Start();
        _history.Add("Запущен мониторинг датчиков оборудования.");
        RefreshHistory();
    }
    private void StopHardware_Click(object sender, RoutedEventArgs e) => _hardwareTimer.Stop();

    private void ReadHardware()
    {
        try
        {
            var snapshot = _hardware.Read();
            _snapshots.Add(snapshot);
            while (_snapshots.Count > 120) _snapshots.RemoveAt(0);
            RenderHardwareChart();
        }
        catch (Exception ex) { _hardwareTimer.Stop(); MessageBox.Show($"Ошибка датчиков: {ex.Message}", "Hardware Monitor", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private void RenderHardwareChart()
    {
        if (HardwareChart.ActualWidth < 10 || HardwareChart.ActualHeight < 10) return;
        HardwareChart.Children.Clear();
        double width = HardwareChart.ActualWidth;
        double height = HardwareChart.ActualHeight;
        foreach (double level in new[] { 0d, 25d, 50d, 75d, 100d })
        {
            double y = height - (level / 100d * (height - 18)) - 9;
            var gridLine = new System.Windows.Shapes.Line { X1 = 0, X2 = width, Y1 = y, Y2 = y, Stroke = new SolidColorBrush(Color.FromRgb(43, 58, 78)), StrokeThickness = 1 };
            HardwareChart.Children.Add(gridLine);
        }
        DrawLoadLine(_snapshots.Select(x => (double?)x.CpuLoad).ToList(), width, height, Brushes.DodgerBlue);
        DrawLoadLine(_snapshots.Select(x => x.GpuLoad is float v ? (double?)v : null).ToList(), width, height, Brushes.Orange);
    }

    private void DrawLoadLine(List<double?> values, double width, double height, Brush brush)
    {
        var valid = values.Select((v, i) => (v, i)).Where(x => x.v.HasValue).ToList();
        if (valid.Count < 2) return;
        var points = new PointCollection();
        foreach (var item in valid)
        {
            double x = values.Count <= 1 ? 0 : item.i * width / (values.Count - 1);
            double y = height - (Math.Clamp(item.v!.Value, 0, 100) / 100d * (height - 18)) - 9;
            points.Add(new Point(x, y));
        }
        HardwareChart.Children.Add(new Polyline { Points = points, Stroke = brush, StrokeThickness = 2 });
    }

    private void SelectPresentMon_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "PresentMon executable|PresentMon*.exe|Executable files|*.exe", Title = "Выберите PresentMon.exe" };
        if (dialog.ShowDialog() == true)
        {
            _presentMonExe = dialog.FileName;
            PresentMonPathText.Text = _presentMonExe;
        }
    }

    private void StartCapture_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_presentMonExe))
        {
            MessageBox.Show("Сначала выберите официальный PresentMon.exe.", "PresentMon", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            _presentMon = new PresentMonService();
            _presentMon.Start(_presentMonExe);
            _capturePath = _presentMon.CsvPath;
            CaptureStatus.Text = $"Захват запущен. CSV: {_capturePath}";
            _history.Add("Запущен сбор PresentMon (до 60 секунд).");
            RefreshHistory();
        }
        catch (Exception ex) { CaptureStatus.Text = $"Не удалось запустить: {ex.Message}"; }
    }

    private async void StopCapture_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_presentMon != null) await _presentMon.StopAsync();
            if (!string.IsNullOrWhiteSpace(_capturePath))
            {
                await Task.Delay(500);
                var summary = PresentMonService.ReadSummary(_capturePath);
                if (summary == null) CaptureStatus.Text = $"CSV создан: {_capturePath}, но не удалось распознать столбец времени кадра. Проверьте совместимость PresentMon.";
                else
                {
                    AvgFpsText.Text = $"{summary.AverageFps:0.0}";
                    LowFpsText.Text = $"{summary.OnePercentLow:0.0}";
                    FrameMsText.Text = $"{summary.AverageFrameMs:0.00} ms";
                    P99Text.Text = $"{summary.P99FrameMs:0.00} ms";
                    CaptureStatus.Text = $"Готово. Кадров: {summary.Frames}. Файл: {_capturePath}";
                    _history.Add($"PresentMon: avg FPS {summary.AverageFps:0.0}; 1% low estimate {summary.OnePercentLow:0.0}; avg frametime {summary.AverageFrameMs:0.00} ms.");
                    RefreshHistory();
                }
            }
        }
        catch (Exception ex) { CaptureStatus.Text = $"Ошибка остановки/анализа: {ex.Message}"; }
    }

    private async void Ping_Click(object sender, RoutedEventArgs e)
    {
        NetworkOutput.Text = "Проверка ping...";
        try { NetworkOutput.Text = await _network.PingAsync(HostBox.Text.Trim()); _history.Add($"Ping: {HostBox.Text.Trim()}"); RefreshHistory(); }
        catch (Exception ex) { NetworkOutput.Text = ex.Message; }
    }

    private async void Trace_Click(object sender, RoutedEventArgs e)
    {
        NetworkOutput.Text = "Трассировка выполняется...";
        try { NetworkOutput.Text = await _network.TraceAsync(HostBox.Text.Trim()); _history.Add($"Tracert: {HostBox.Text.Trim()}"); RefreshHistory(); }
        catch (Exception ex) { NetworkOutput.Text = ex.Message; }
    }


    private void ApplyGameDvr_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            "Отключить фоновую запись Xbox Game DVR для текущего пользователя?\n\nЭто может отключить фоновую запись клипов Game Bar. Исходные значения реестра будут сохранены, действие можно откатить.",
            "Подтверждение безопасного твика", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            var result = _tweaks.ApplyGameDvrTweak();
            GameDvrStatus.Text = "Статус: применено; резервная копия сохранена.";
            _history.Add("Твик: отключена фоновая запись Game DVR (HKCU), резервная копия создана.");
            RefreshHistory();
            MessageBox.Show(result, "Fortnite Optimizer", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось применить твик: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void RestoreGameDvr_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Восстановить исходные параметры Game DVR из локальной резервной копии?",
            "Подтверждение отката", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var result = _tweaks.RestoreGameDvrTweak();
            GameDvrStatus.Text = "Статус: исходные значения восстановлены.";
            _history.Add("Откат: восстановлены исходные параметры Game DVR.");
            RefreshHistory();
            MessageBox.Show(result, "Fortnite Optimizer", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось выполнить откат: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void ApplyPowerPlan_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(
            "Переключить Windows на схему «Высокая производительность»?\n\nОна может увеличить энергопотребление и нагрев, а прирост FPS не гарантирован. Исходная схема будет сохранена для отката.",
            "Подтверждение схемы питания", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            var result = _tweaks.ApplyHighPerformancePlan();
            PowerPlanStatus.Text = "Статус: высокая производительность; исходная схема сохранена.";
            _history.Add("Твик: включена схема питания High Performance; исходная схема сохранена.");
            RefreshHistory();
            MessageBox.Show(result, "Fortnite Optimizer", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось переключить схему питания: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void RestorePowerPlan_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Вернуть схему электропитания, которая была активна до применения твика?",
            "Подтверждение отката", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var result = _tweaks.RestorePowerPlan();
            PowerPlanStatus.Text = "Статус: исходная схема питания восстановлена.";
            _history.Add("Откат: восстановлена исходная схема электропитания.");
            RefreshHistory();
            MessageBox.Show(result, "Fortnite Optimizer", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Не удалось выполнить откат: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void RefreshHistory() => HistoryList.ItemsSource = _history.Load();

    protected override void OnClosed(EventArgs e)
    {
        _hardwareTimer.Stop();
        _hardware.Dispose();
        try { if (_presentMon is { IsRunning: true }) _presentMon.StopAsync().GetAwaiter().GetResult(); } catch { }
        base.OnClosed(e);
    }
}
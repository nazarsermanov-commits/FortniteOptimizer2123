using LibreHardwareMonitor.Hardware;
using FortniteOptimizer2.Models;
using System.Management;

namespace FortniteOptimizer2.Services;

public sealed class HardwareMonitorService : IDisposable
{
    private readonly Computer _computer = new()
    {
        IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true,
        IsMotherboardEnabled = true, IsControllerEnabled = true, IsStorageEnabled = false
    };
    private readonly UpdateVisitor _visitor = new();

    public HardwareMonitorService() => _computer.Open();

    public MetricSnapshot Read()
    {
        _computer.Accept(_visitor);
        float? cpuTemp = null, gpuTemp = null, cpuClock = null, gpuClock = null, cpuPower = null, gpuPower = null, gpuLoad = null, gpuMemoryUsed = null, gpuMemoryTotal = null;
        foreach (var hardware in EnumerateHardware(_computer.Hardware))
        {
            foreach (var sensor in hardware.Sensors)
            {
                if (sensor.Value is not float value) continue;
                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    if (sensor.SensorType == SensorType.Temperature && sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)) cpuTemp ??= value;
                    if (sensor.SensorType == SensorType.Temperature) cpuTemp ??= value;
                    if (sensor.SensorType == SensorType.Clock && sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)) cpuClock ??= value;
                    if (sensor.SensorType == SensorType.Power) cpuPower ??= value;
                }
                if (hardware.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
                {
                    if (sensor.SensorType == SensorType.Temperature && (sensor.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase) || sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))) gpuTemp ??= value;
                    if (sensor.SensorType == SensorType.Temperature) gpuTemp ??= value;
                    if (sensor.SensorType == SensorType.Load && (sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) || sensor.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase))) gpuLoad ??= value;
                    if (sensor.SensorType == SensorType.Clock && sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)) gpuClock ??= value;
                    if (sensor.SensorType == SensorType.Power) gpuPower ??= value;
                    if (sensor.SensorType == SensorType.SmallData && sensor.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase)) gpuMemoryUsed ??= value;
                    if (sensor.SensorType == SensorType.SmallData && sensor.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase) && sensor.Name.Contains("Total", StringComparison.OrdinalIgnoreCase)) gpuMemoryTotal ??= value;
                }
            }
        }

        float cpuLoad = QueryCpuLoad();
        var (used, total) = GetMemory();
        return new(DateTime.Now, cpuLoad, gpuLoad, cpuTemp, gpuTemp, cpuClock, gpuClock, cpuPower, gpuPower, gpuMemoryUsed, gpuMemoryTotal, used, total);
    }

    private static IEnumerable<IHardware> EnumerateHardware(IEnumerable<IHardware> roots)
    {
        foreach (var hardware in roots)
        {
            yield return hardware;
            foreach (var child in EnumerateHardware(hardware.SubHardware))
                yield return child;
        }
    }

    private static float QueryCpuLoad()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT LoadPercentage FROM Win32_Processor");
            var values = searcher.Get().Cast<ManagementObject>().Select(x => Convert.ToSingle(x["LoadPercentage"])).ToArray();
            return values.Length == 0 ? 0 : values.Average();
        }
        catch { return 0; }
    }

    private static (float Used, float Total) GetMemory()
    {
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory,FreePhysicalMemory FROM Win32_OperatingSystem");
            var os = searcher.Get().Cast<ManagementObject>().First();
            double total = Convert.ToDouble(os["TotalPhysicalMemory"]) / 1024 / 1024 / 1024;
            double freeKb = Convert.ToDouble(os["FreePhysicalMemory"]);
            double free = freeKb / 1024 / 1024;
            return ((float)(total - free), (float)total);
        }
        catch { return (0, 0); }
    }

    public void Dispose() => _computer.Close();

    private sealed class UpdateVisitor : IVisitor
    {
        public void VisitComputer(IComputer computer) { computer.Traverse(this); }
        public void VisitHardware(IHardware hardware) { hardware.Update(); foreach (var sub in hardware.SubHardware) sub.Accept(this); }
        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }
}
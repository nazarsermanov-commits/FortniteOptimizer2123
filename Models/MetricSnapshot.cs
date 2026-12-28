namespace FortniteOptimizer2.Models;

public sealed record MetricSnapshot(DateTime Time, float CpuLoad, float? GpuLoad, float? CpuTemp, float? GpuTemp,
    float? CpuClock, float? GpuClock, float? CpuPower, float? GpuPower, float? GpuMemoryUsedMb, float? GpuMemoryTotalMb, float MemoryUsedGb, float MemoryTotalGb);
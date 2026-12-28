using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;

namespace FortniteOptimizer2.Services;

public sealed class NetworkAnalyzerService
{
    public async Task<string> PingAsync(string host, int count = 20, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(host)) return "Укажите хост или IP.";
        IPAddress[] addresses;
        try { addresses = await Dns.GetHostAddressesAsync(host, token); }
        catch (Exception ex) { return $"DNS не разрешил имя: {ex.Message}"; }

        var samples = new List<long>();
        int lost = 0;
        using var ping = new Ping();
        for (int i = 0; i < count; i++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var reply = await ping.SendPingAsync(addresses[0], 1500);
                if (reply.Status == IPStatus.Success) samples.Add(reply.RoundtripTime);
                else lost++;
            }
            catch { lost++; }
            await Task.Delay(250, token);
        }
        if (samples.Count == 0) return $"Узел: {addresses[0]}\nНет успешных ICMP-ответов. Потери: {lost}/{count}. Возможно, ICMP блокируется.";
        double avg = samples.Average();
        double jitter = samples.Count > 1 ? samples.Zip(samples.Skip(1), (a,b) => Math.Abs(a-b)).Average() : 0;
        double variance = Math.Sqrt(samples.Average(x => Math.Pow(x - avg, 2)));
        return $"Узел: {host} ({addresses[0]})\nОтветы: {samples.Count}/{count} • Потери: {lost}/{count} ({lost * 100d / count:0.#}%)\n" +
               $"Среднее: {avg:0.0} мс • Min/Max: {samples.Min()}/{samples.Max()} мс\nJitter (средняя разница соседних ответов): {jitter:0.0} мс • StdDev: {variance:0.0} мс";
    }

    public async Task<string> TraceAsync(string host, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(host)) return "Укажите хост или IP.";
        var psi = new ProcessStartInfo("tracert.exe", $"-d -h 12 -w 900 \"{host}\"")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true
        };
        try
        {
            using var process = Process.Start(psi);
            if (process == null) return "Не удалось запустить tracert.";
            string output = await process.StandardOutput.ReadToEndAsync(token);
            await process.WaitForExitAsync(token);
            return output;
        }
        catch (Exception ex) { return $"Ошибка трассировки: {ex.Message}"; }
    }
}
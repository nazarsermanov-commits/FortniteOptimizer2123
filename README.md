# Fortnite Optimizer 2.0

Windows 10/11 x64 desktop app: hardware sensor polling, PresentMon CSV capture integration, ping/jitter/loss and traceroute, safe recommendations, local history.

## Requirements
- Windows 10/11 x64
- .NET 8 SDK or Visual Studio 2022 (.NET desktop development)
- Internet connection for NuGet restore
- Optional: official Intel PresentMon 2.x executable for frame telemetry

## Run
```powershell
dotnet restore
dotnet run
```

## Publish
```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```
Output: `bin\Release\net8.0-windows\win-x64\publish\FortniteOptimizer2.exe`

## FPS capture / PresentMon
1. Download PresentMon only from its official Intel PresentMon GitHub release page.
2. Extract it locally; select the downloaded `PresentMon-*-x64.exe` (or `PresentMon.exe`) in the FPS Monitor tab.
3. Start Fortnite, enter a repeatable scene, then start a capture.
4. Stop the capture and inspect the summary/CSV in `%LOCALAPPDATA%\\FortniteOptimizer2\\Captures`.

PresentMon CLI options differ between versions. This project uses the documented 2.x `--process_name`, `--output_file`, `--timed`, `--terminate_after_timed`, and `--no_console_stats` arguments. If your release rejects them, use the matching command syntax from that release's `PresentMon.exe --help` and export a CSV. The parser recognizes `MsBetweenPresents` or `MsBetweenDisplayChange`. CSV parsing currently expects standard comma-separated output; locale-specific delimiters or quoted comma fields may require parser adaptation. The 1% low estimate is the average FPS of the slowest 1% of per-frame FPS samples; other tools may use different aggregation conventions.

## Hardware monitoring
LibreHardwareMonitor provides sensor values where supported. Sensor names and availability vary by motherboard, CPU, GPU and driver. On a desktop RTX 4060, GPU temperature/load/clock/power and VRAM usage are displayed only when LibreHardwareMonitor exposes those sensor values; unsupported sensors remain blank. Some sensors may require elevated access or a driver. The app intentionally runs asInvoker and does not request administrator rights automatically. Missing sensors are left blank; no synthetic values are generated. CPU load and RAM are read from Windows WMI.

## Network
Ping performs 20 ICMP probes to the resolved first address. Jitter is the mean absolute difference between consecutive successful replies; loss is calculated from unsuccessful probes. Tracert runs `tracert.exe -d -h 12 -w 900`. Firewalls/routers may block ICMP; a public DNS endpoint is not a Fortnite game server. No network settings or game traffic are modified.

## Verification checklist
- Overview: compare CPU/GPU/RAM with Task Manager and `msinfo32`.
- Hardware: start polling; compare supported sensor values with the motherboard/GPU vendor utility. Missing values are expected on unsupported hardware.
- FPS: test in a repeatable scene; compare identical capture durations and conditions. Check CSV contents if the summary is empty.
- Network: compare router gateway and two independent public hosts; repeat tests at different times.
- History: inspect `%LOCALAPPDATA%\\FortniteOptimizer2\\history.json`.

## Safety and limitations
- No Fortnite/Easy Anti-Cheat files or processes are modified.
- No registry tweaks, service disabling, Defender/firewall changes, packet interception or telemetry upload.
- FPS/frametime requires an external compatible PresentMon build and an active game capture.
- Input latency is not measured. A frame presentation metric is not mouse-to-photon latency.
- The app does not promise improved FPS or ping; it measures and guides only.
- Hardware monitor lifetime is local to the app. No admin elevation is requested by the manifest.

## RTX 4060 Desktop notes
- Use NVIDIA's official driver package and avoid third-party driver tweak packs.
- In Fortnite, compare Performance Mode and DirectX 12 with the same map, view and duration.
- Test NVIDIA Reflex On first; compare On + Boost separately if desired. Boost can increase power/heat and is not universally better.
- DLSS is an image reconstruction option; it may help GPU-limited FPS but does not guarantee lower end-to-end input latency.
- Avoid global forced settings in NVIDIA Control Panel. If testing a setting, create a per-game profile and change one variable at a time.
- Desktop GPU temperature and power limits depend on the exact board model, case airflow and fan curve; the app does not impose universal "safe temperature" thresholds.

## User hardware profile: Intel Core i5-12400F + GeForce RTX 4060 Desktop
- The i5-12400F has 6 performance cores / 12 threads and no integrated GPU. The display cable should normally connect to the RTX 4060 outputs.
- Do not infer a CPU bottleneck from total CPU utilization alone. A game thread can be limiting while total CPU load remains moderate.
- Compare repeatable Fortnite scenes while recording GPU utilization, CPU per-core activity (using a trusted external monitor if needed), temperatures, frametime and 1% low.
- The application does not apply CPU affinity, process priority, overclocking, undervolting or BIOS changes.

## User RAM profile: 16 GB DDR4-3200 (reported)
- The overview now queries installed memory module count, capacity and configured clock through `Win32_PhysicalMemory`. Firmware/WMI reporting can differ from the effective memory clock or omit configured speed.
- The user-reported profile is 16 GB at 3200 MHz; the app must still display detected hardware values independently and must not silently overwrite the reported profile.
- For Fortnite, watch committed/physical memory during a real match. Do not disable the Windows page file. Check dual-channel operation in BIOS/UEFI or a trusted hardware utility; do not enable XMP blindly without verifying motherboard and memory support and stability.

## Confirmed user memory configuration
- User confirmed 2 × 8 GB DDR4 modules, Dual Channel, rated/reported at 3200 MHz.
- Keep this as the reported profile. Runtime WMI values are diagnostic and may not reliably identify channel mode; the app must not claim to detect Dual Channel unless a reliable source is added.
- Recommended checks: confirm effective speed in BIOS/UEFI or CPU-Z (DRAM Frequency around 1600 MHz corresponds to DDR4-3200), and verify dual-channel mode in CPU-Z Memory tab. Do not change timings/voltage or enable XMP blindly.

## Confirmed motherboard profile
- User reports MSI PRO H610M-E (DDR4 model assumed from the stated DDR4-3200 memory).
- Official board specification: 2 DDR4 DIMM slots, dual-channel support, up to 3200 MHz; Intel H610 chipset.
- User-reported system profile: Intel Core i5-12400F, GeForce RTX 4060 Desktop, 16 GB (2 × 8 GB) DDR4-3200 Dual Channel.
- Do not apply BIOS changes automatically. If checking BIOS, only inspect the current memory setting; avoid changing voltage/timings. Verify the exact board suffix printed on the PCB/box because MSI also has a similarly named DDR5 model.

## Confirmed display profile
- User reports a 240 Hz monitor.
- Add no forced refresh-rate or FPS-cap changes. In Windows Advanced display settings and the GPU control panel, verify the monitor is actually set to 240 Hz.
- If VRR (G-SYNC Compatible / Adaptive-Sync) is enabled and stable, 237 FPS can be a sensible initial cap for testing below 240 Hz; compare frametime and responsiveness. Without VRR, compare a 240 FPS cap and Unlimited in the same repeatable game scenario. The best setting depends on GPU/CPU headroom and display behavior.
- Keep NVIDIA Reflex On in Fortnite if available; test On + Boost only if desired and compare consistently. Do not promise lower latency without measurement.

## Confirmed monitor sync profile
- User reports a 240 Hz monitor with FreeSync / Adaptive-Sync and an NVIDIA RTX 4060.
- Enable Adaptive-Sync in the monitor OSD. Prefer a direct DisplayPort connection from the RTX 4060; VRR support over HDMI depends on the monitor.
- In NVIDIA Control Panel, check Display > Set up G-SYNC. If available, enable G-SYNC Compatible for the display. An unvalidated FreeSync panel may work, partially work, or show flicker/blanking; disable it if unstable.
- Suggested comparison baseline for this user's stated low-latency Fortnite goal: VRR on, in-game V-Sync off, NVIDIA Reflex On, 237 FPS cap. Compare against VRR off / uncapped or other caps in the same repeatable scenario. This is a test preset, not a universal optimum.


## Portable EXE build (Windows x64)
This project includes a GitHub Actions workflow at `.github/workflows/build-exe.yml`.
It builds a self-contained, single-file Windows x64 application, so the target PC does not need a separately installed .NET runtime.

### Build without installing .NET on your PC
1. Create a new GitHub repository.
2. Upload the complete contents of this project folder to the repository (keep the `.github/workflows/build-exe.yml` path).
3. Open the repository's **Actions** tab.
4. Select **Build Fortnite Optimizer EXE** and click **Run workflow** (or push the files to `main`/`master`).
5. Wait for the run to finish successfully.
6. Open the completed run and download the artifact named `FortniteOptimizer2-portable-win-x64`.
7. Extract the ZIP and run `FortniteOptimizer2.exe`.

### Build locally (optional)
On a Windows PC with .NET 8 SDK and working NuGet access, run `.\build-exe.ps1` in PowerShell.
The output is in `publish\FortniteOptimizer2.exe`.

Note: this repository workflow creates the EXE on a clean Windows GitHub runner. The EXE has not been compiled or runtime-tested in this authoring environment. GitHub Actions must complete successfully before treating the artifact as ready to use. Windows SmartScreen may show an unknown-publisher warning because the app is not code-signed; only run builds from a repository you control.


## Build dependency fix
- `System.Management` is pinned to 10.0.2 to satisfy `LibreHardwareMonitorLib 0.9.6` (which requires `System.Management >= 10.0.2`) and avoid NU1605 package downgrade errors during GitHub Actions restore.


## UI refresh and safe reversible tweaks
- Refreshed WPF styling with explicit high-contrast TabItem templates, readable tab labels, neon-cyan accents, dark panels, and consistent button/text/data-grid styles.
- Added a dedicated "ТВИКИ" tab.
- Game DVR background capture: writes two current-user DWORD settings only after confirmation and saves the previous values to `%LOCALAPPDATA%\FortniteOptimizer2\Backups\game-dvr-backup.json`. The Restore button replays the saved values.
- High Performance power plan: saves the currently active power scheme GUID, then attempts `powercfg /setactive SCHEME_MIN`. The Restore button switches back to the saved scheme.
- Each tweak has a confirmation dialog and is logged locally. Neither tweak edits Fortnite files, anti-cheat, Windows Defender, Firewall, or Windows services.
- High Performance can increase power use and temperature; FPS improvement is not guaranteed. Game DVR tweak disables background capture and may affect Game Bar recording.
- Build/test status: XAML XML is parsed and all XAML Click handlers have matching code-behind methods. A Windows .NET build has not yet been run in this environment.

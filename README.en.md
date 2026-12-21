# Slate

[简体中文](README.md) · **English** · [Release notes](RELEASE-v0.7.3.md)

Slate is a Windows 11 control center for the COLORFUL G15 24. Track temperatures and fan speeds, edit two fan curves, save CPU power profiles, and share live readings with local tools over a read-only MCP interface.

[Compatibility](#compatibility) · [Quick start](#quick-start) · [Build from source](#build-from-source) · [Architecture in Chinese](ARCHITECTURE.md)

![Slate overview in English](docs/images/overview-en.png)

**Version 0.7.3 · Experimental hardware controls.** Hardware writes are restricted to the supported model and firmware below. Other machines may show monitoring data. EC fan control, CPU limits, operating modes and GPU switching remain unavailable on unmatched devices.

## Compatibility

| Laptop | Configuration or generation | Slate support |
| --- | --- | --- |
| COLORFUL G15 24 (隐星) | 2024, Core i7-13620H, RTX 4060 Laptop, BIOS DQ121 | Only supported development model |
| Hasee ZhanShen S8 (神舟战神 S8) | 2023 models reviewed with RTX 4050 or 4060 | Related chassis, untested with Slate, controls disabled |
| Thunderobot 911X (雷神 911X 猎荒者) | 2023 generation compared with the S8 | Related chassis, untested with Slate, controls disabled |

Check **Settings → Compatibility** before using hardware controls. Slate checks for manufacturer COLORFUL, model G15 24, a CPU name containing 13620H, BIOS DQ121, RW_GMWMI protocol 010D and SKU 48. Individual operations also check permissions, power, drivers and device state. A shared enclosure or similar OEM software cannot establish EC compatibility.

The [COLORFUL product page](https://www.colorful.com.cn/home/product?id=2387bc1a-afdb-4fe6-a095-ea91a54573cc&mid=158) describes the CPU and GPU. A [2024 G15 comparison](https://post.smzdm.com/p/awo9pp3p/) relates the three chassis designs, and a [2023 S8 and 911X comparison](https://www.toutiao.com/zixun/7527905829794908200/) identifies Quanta as the manufacturer. Neither comparison verifies interchangeable firmware.

## Quick start

1. Exit any previous version from the tray. Extract the entire Windows x64 portable package into a trusted local folder.
2. Install .NET Framework 4.8 and the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). Direct EC and Intel register access also requires [PawnIO](https://pawnio.eu/).
3. Run **Slate.exe** and approve the administrator prompt. The application is unsigned. Run only builds you trust. Slate.Read.exe is a separate optional client.
4. The default language is Simplified Chinese. Open **设置 → 语言 / Language → English**. Slate remembers your choice locally and updates the dashboard, dialogs and tray menu. Profile names stay unchanged. Windows and drivers may use the system language.
5. Verify the model, temperatures and fan RPM. The first manual launch leaves the fans with the EC. Sharing starts off.

### Tray and confirmations

Closing the window keeps the backend running. Double-click the tray icon to reopen Slate. Right-click to release the fans to the EC, stop sharing or exit. A normal tray exit attempts to restore CPU limits and release the fans.

The mode dialog shows the current mode, fan control and CPU limits. Take as long as you need. Press Esc to cancel. Monitoring continues during confirmation. A six-second backend heartbeat warning indicates an interruption in fan control. Check temperatures and RPM if it appears.

## Features

| Page | What you can do |
| --- | --- |
| Overview | Inspect hardware and switch between Office, Gaming and Performance using the installed OEM plans. |
| Monitoring | Check temperatures, frequencies, power, memory, VRAM and EC telemetry. A dash indicates missing data. |
| Performance | Manage PL1 and PL2, reveal processor scheduling options and open Windows power settings. |
| Fan control | Compare temperature and RPM charts and edit individual or weighted curves. |
| Graphics | Switch between hybrid, discrete and integrated graphics. Save work first, disconnect external displays when prompted and choose whether to restart now or later. |
| Battery | Inspect capacity, health and charge rate. Low battery alerts appear only on battery power. |
| Settings | Change language, theme, startup page, chart history, sign-in behavior and sharing. |

### Launch at sign-in

Choose **Settings → Launch at sign-in** and select **Open dashboard** or **Tray only**. The first manual launch on supported hardware offers tray startup. Confirm to register the Windows task. Startup occurs about ten seconds after sign-in. Confirm the task update on upgrade. Settings lets you restore the tray icon or open Windows taskbar settings. In tray mode, double-click the icon or launch Slate.exe again. Startup does not apply CPU profiles or enable sharing.

**Fan control at sign-in is on by default** and requires launch at sign-in. Select the built-in curves or a saved independent or weighted profile. Deleting the selected profile or changing both channels to EC auto disables this option. A new startup profile applies at the next sign-in.

**Sleep and resume**　Slate saves applied fan settings and the operating mode. It attempts to release the fans to the EC before sleep. On wake or relaunch it resumes fan control once AC power, sensors and drivers are ready. Switch off pending control or choose **Stop control and return fans to EC** in the tray to cancel automatic recovery across restarts. Enable control again or reselect a sign-in profile to resume.

You can keep the OEM Control Center installed. When it is running, Slate checks both the registry and firmware for inactive OEM fan control. Unknown or conflicting states block or stop takeover. Avoid concurrent mode changes or fan control from multiple apps.

Slate creates an elevated interactive scheduled task for the current user. Keep all files in a protected folder where other users cannot replace them. Select the startup option again after moving the program or changing its installation path. Choose Off before removing Slate.

### Profiles

Save up to ten CPU profiles and ten fan profiles. Select a profile to edit it. Reuse its name to update it or enter a new name to save a copy. Deleting a profile leaves the draft and active hardware settings unchanged.

Each fan profile includes both curves, manual caps, individual control modes, a linked curve and temperature weights. Slate imports the previous single saved setup. To activate a draft, enable **Software control** or select **Apply changes**.

### CPU limits

PL1 sets sustained power and PL2 sets short bursts. Use the sliders or enter watts. PL1 accepts 15–45 W. PL2 must be at least PL1 and at most 115 W. The current mode can impose lower ceilings.

- **Save profile** only stores a local copy. Older profiles retain the name and CPU values.
- **Apply to CPU** requires confirmation. Slate reads the result back. Firmware and Intel DTT can still affect actual power.
- **Restore** uses the baseline recorded before the current adjustments while the mode and limits still match. Apply is disabled when the values already match live readings.
- **Switching modes in Slate** keeps the active fan policy. Slate briefly restores the previous CPU baseline, reads the new mode limits and tries to reapply the active pair. Restore then uses the new baseline. Check readings if firmware locks the limits, lowers the ceiling or changes the result. While control is enabled, Slate can revert external mode changes to the saved mode.
- **Exiting from the tray** attempts restoration while on AC. Other utilities, external changes and forced termination can invalidate the saved baseline.

If old 20 / 30 W values persist after upgrading, exit the old backend, restart Windows, reconnect AC and check for other utilities applying limits at startup. Slider maxima are not factory defaults. GPU power is monitored only.

### Dual fans

![Dual fan controls in English](docs/images/fans-en.png)

Drag nodes or use the arrow keys. Double-click empty space to add a node and right-click or press Delete to remove one. Each curve accepts 2–16 nodes with fixed endpoints. Independent control lets each fan follow its sensor, a manual duty cap or EC control. Weighted mode uses one curve for both fans, initially 70% CPU and 30% GPU.

Disable OEM custom fans, exit other fan controllers and connect AC before enabling software control. Duty caps do not guarantee specific RPM. Thermal protection raises the minimum cap as temperatures rise. Temperature alerts appear in the panel without interrupting active fan control. At 85°C or above on either sensor, Slate sets the cap on each software-controlled channel to 100%. The selected profile continues as temperatures fall.

**Stop heavy workloads if control becomes unreliable.** Check for competing controllers. Use the EC recovery action only after closing other fan utilities. If release cannot be verified, check fan speed and temperature and restart if necessary. Driver failures or forced process termination may prevent restoration.

### Read-only telemetry

Enable **Settings → Data sharing** for the current session. Processes running as the same Windows user can read the latest snapshot. Sharing continues after the window closes and stops when disabled or when the backend exits. Connected clients may forward readings to external services.

Run this from the Slate folder in PowerShell.

```powershell
.\Slate.Read.exe --json | ConvertFrom-Json
```

For MCP, choose stdio, set the command to `python` and pass the full path to `mcp_server.py` as a single argument. Use **Copy MCP script path** in Settings. Python 3.10+ is required with no third-party Python packages. The `read_telemetry` tool rejects snapshots older than ten seconds and exposes no write operations.

## Build from source

Use Windows 11 x64, PowerShell 7 and the 64-bit C# compiler included with .NET Framework 4.8. The first build downloads pinned WebView2 SDK and PawnIO.Modules packages and verifies SHA-256 hashes. The OEM installer and local research files are unnecessary.

```powershell
./build.ps1
./tests/run.ps1
./tests/run.ps1 -UI
```

Output goes to `Slate-v0.7.3`. Tests additionally require Node.js 18+ and Python 3.10+. UI tests require an interactive Windows desktop with WebView2. They capture screenshots and logs without testing real hardware writes.

## Contributing

Read the [architecture notes in Chinese](ARCHITECTURE.md) and [third-party notices](THIRD_PARTY.md). For compatibility reports include the exact model, BIOS, steps and error messages. Remove serial numbers, usernames and personal paths.

Thanks to [buglyz/ecc](https://github.com/buglyz/ecc) and [ShanyJin/ECC-Fan-control](https://github.com/ShanyJin/ECC-Fan-control) for the fan control references.


## License

Slate’s original code is available under the [MIT License](LICENSE). Commercial use, modification and redistribution are permitted. Retain the copyright and license notices. [Third-party terms](THIRD_PARTY.md) apply separately.

# Slate v0.7.3

## 唤醒后自动恢复风扇和性能档位

修复了电脑从睡眠或休眠中唤醒后，风扇一直由 EC 控制、需要手动重新开启托管的问题。

- **保留已应用的设置**。Slate 记住双路风扇曲线、手动上限、EC 自动通道、联动权重，以及办公、游戏或高性能档位。未应用的草稿不会生效。
- **自动恢复**。休眠前尝试交还 EC。唤醒或重新启动 Slate 后，接入交流电时会核对档位和电源计划。风扇在温度、驱动及控制器检查通过后重新接管。使用电池时会等待，接电后自动重试。
- **手动停止**。在风扇页关闭开关，或从托盘选择「停止托管并交还 EC」，即可取消托管和后续恢复。关闭窗口不会停止托管。只退出程序会释放风扇并保留设置。
- **故障保护**。如果无法确认 EC 已释放，请先检查散热和其他控制软件，再按面板提示手动恢复。CPU 的 PL1、PL2 方案不会随启动自动应用。

### 升级

从托盘退出旧版，将 `Slate-G15-v0.7.3-x64.zip` 完整解压到固定目录，运行 `Slate.exe`。路径变化时请确认更新登录启动任务。升级后首次使用，请确认并应用希望保留的风扇方案和档位。硬件控制仅适用于已适配的七彩虹隐星 G15 24（DQ121，SKU 48）。

自动化测试覆盖配置保存与读取、恢复条件、手动停止和界面交互。尚未实机验证休眠唤醒及 EC 写入。

## Fan control and operating mode resume after sleep

Slate now restores fan control after sleep or hibernation without requiring you to enable it again.

- Slate remembers applied fan curves, manual caps, EC-managed channels, linked temperature weights and the selected Office, Gaming or Performance mode.
- Before sleep, Slate attempts to return the fans to the EC. On wake or relaunch, it checks the operating mode and Windows power plan on AC. Fan control resumes after sensor, driver and controller checks pass. Plugging in after a battery start triggers another attempt.
- Switch off fan control or choose **Stop control and return fans to EC** in the tray to cancel future recovery. Closing the window leaves control active. Exiting Slate releases the fans and keeps the settings.
- If fan release cannot be verified, check cooling and other controllers before following the recovery prompt. Startup does not apply CPU PL1 or PL2 profiles.

### Upgrading

Exit the previous version from the tray, extract the entire `Slate-G15-v0.7.3-x64.zip` archive to a permanent folder and run `Slate.exe`. Confirm the sign-in task update if the path changed. Apply the fan settings and operating mode you want to keep after upgrading. Hardware control requires the supported COLORFUL G15 24 (DQ121, SKU 48).

Automated tests cover saved settings, recovery conditions, manual cancellation and UI interactions. Physical sleep cycles and EC writes remain unverified.

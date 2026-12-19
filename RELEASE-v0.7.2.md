# Slate v0.7.2

## 高温时保持风扇接管

修复了游戏或渲染过程中，CPU 达到 90°C 或 GPU 达到 84°C 时，Slate 弹出保护提示并将风扇交还 EC 的问题。现在，已开启的软件接管会继续运行，降温后无需手动重新开启。

- **温度提醒**仍显示在面板内。达到提醒值不会中断当前风扇方案。
- **风扇上限**随温度升高而提高。CPU 或 GPU 任一温度达到 85°C 时，所有已接管通道的占空比上限升至 100%。实际转速由固件决定。设为 EC 自动的通道保持不变。
- **故障保护**仍然有效。断开交流电、温度读数无效、高温时风扇停转或后台失联时，Slate 仍会尝试交还 EC。登录时自动接管的温度检查保持不变。

### 升级

硬件控制仅适用于已适配的七彩虹隐星 G15 24（DQ121，SKU 48）。从托盘完整退出旧版，将 `Slate-G15-v0.7.2-x64.zip` 完整解压到固定目录，运行 `Slate.exe`。如已开启登录启动且安装路径发生变化，请确认更新启动任务。

自动化测试覆盖了原温度阈值、EC 自动通道和无效读数。本次修复尚未经过实机高温负载验证。

## Fan control stays active at high temperatures

Slate previously displayed a warning and released fan control to the EC when the CPU reached 90°C or the GPU reached 84°C. Active profiles now continue through these temperatures without requiring you to re-enable control after cooling down.

- Temperature alerts still appear in the panel without interrupting fan control.
- When either sensor reaches 85°C, Slate raises the duty cap to 100% on each software-controlled channel. Firmware determines actual RPM. Channels set to EC auto stay under firmware control.
- Slate still attempts to release control on AC loss, invalid temperature readings, a stalled fan at high temperatures or a lost backend connection. Temperature checks at sign-in are unchanged.

### Upgrading

Hardware control is limited to the supported COLORFUL G15 24 (DQ121, SKU 48). Exit the old version from the tray, extract the entire `Slate-G15-v0.7.2-x64.zip` archive to a permanent folder and run `Slate.exe`. If the path changed, confirm the sign-in task update when prompted.

Automated tests cover the previous thresholds, EC-managed channels and invalid readings. This fix has yet to be verified under high thermal load on physical hardware.

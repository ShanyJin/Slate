# Slate v0.7.0

## 登录后自动接管风扇

本版新增登录风扇方案，移除接电高电量提醒，并调整原厂控制中心运行时的接管判断。

### 升级与设置

1. 从托盘完全退出旧版。解压 `Slate-G15-v0.7.0-x64.zip` 到固定目录，运行 `Slate.exe`。
2. 首次手动启动时，如当前版本没有有效的启动任务，已适配设备会询问是否启用托盘启动。确认后才会注册任务。也可在「设置 → 开机启动」选择登录后打开面板或仅驻留托盘。升级后请核对启动路径。
3. 「登录后自动接管风扇」默认开启。可选择内置双风扇曲线，或在风扇页保存独立、手动或加权方案后将其选为启动方案。删除指定方案或将两路都改成 EC 自动会关闭登录接管。
4. 接通电源后重新登录，检查托盘状态和风扇页的转速、温度及上限读数。需暂停本次控制时，右键托盘选择「交还 EC 自动控制」。要长期关闭，请关掉登录接管开关。

手动打开程序不会自动接管。登录时若使用电池则跳过，当次登录插回电源也不会重试。温度读数或驱动未就绪时最多等待约 30 秒。CPU 功耗方案与数据共享不会自动开启。低电量提醒仅在电池供电时出现，温度保护不变。

### 与原厂控制中心共存

原厂控制中心可保留安装。先关闭原厂自定义风扇，再使用 Slate。检测到原厂进程时，Slate 需要确认注册表和固件均报告原厂自定义风扇已关闭。启用或无法确认时将拒绝或停止接管。不要同时在两个面板调速或切换运行模式。

硬件控制仍限七彩虹隐星 G15 24 开发配置（i7-13620H、RTX 4060 Laptop、BIOS DQ121、SKU 48、协议 010D）。同模具的其他机型尚未适配。请阅读[完整说明](README.md)。

## Fan control at sign-in

Slate can now load a fan profile at Windows sign-in. High charge alerts on AC have been removed. Low battery alerts and thermal protection remain.

### Upgrade and setup

1. Exit the old version from the tray. Extract `Slate-G15-v0.7.0-x64.zip` to a permanent folder and run `Slate.exe`.
2. Confirm the tray startup offer on supported hardware or select **Settings → Launch at sign-in**. Both dashboard and tray startup work. Check the task path after moving Slate.
3. **Fan control at sign-in** defaults to on. Choose built-in curves or a saved independent, manual or weighted profile. Deleting the chosen profile or changing both channels to EC auto disables the option.
4. Sign in on AC and check fan speed, temperature and cap readback. Use **Return fans to EC** in the tray for the current session. Disable the sign-in option to prevent future takeover.

Manual launch never requests automatic control. Starting on battery skips the attempt until the next sign-in. Slate waits up to about 30 seconds for sensor and driver readiness. CPU limits and sharing stay off at startup.

### OEM coexistence

Keep the OEM panel installed with its custom fans disabled. When it runs, Slate checks the registry and firmware. Active or unknown OEM fan control blocks or stops takeover. Avoid changing modes or adjusting fans in both apps at once.

Hardware controls remain limited to the supported COLORFUL G15 24 configuration. See the [English guide](README.en.md).

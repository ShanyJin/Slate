# Slate v0.7.1

## 显卡切换与托盘修复

- 适配隐星 G15 24、DQ121、SKU 48。独显直连和从独显启动切回混合模式时，不再因一次回读仍显示旧值就写回旧模式。未确认的请求会明确标注，重启后同时对照固件设置和开机模式。Windows 主屏输出可辅助核对，外接屏为主屏时不能代表内屏。
- 切换前保存工作，确认后会停止软件风扇接管。提交后可选择「立即重启」或「稍后重启」。后者可在显卡页重新打开重启选项。仅核显仍要求拔掉外接屏并从混合模式进入。
- 登录任务延迟约 10 秒，等待任务栏可用后注册托盘图标。后台监测任务栏重建，设置页增加「恢复托盘图标」与「任务栏设置」。
- 升级前从托盘完整退出旧版。若图标缺失，再次运行原路径 Slate.exe 可唤起窗口。将新版完整解压到固定目录，运行并确认更新登录任务。Windows 可将图标放入隐藏区，请在「个性化 → 任务栏 → 其他系统托盘图标」中选择 Slate。

## Graphics switching and tray recovery

- On G15 24 DQ121, requests involving discrete boot no longer roll back on a single stale read. Slate compares both firmware fields after restart. The Windows primary adapter can refer to an external monitor. An unverified request does not guarantee success.
- Save your work first. Switching releases software fan control. Choose Restart now or Later. Disconnect external displays and boot in Hybrid before selecting integrated graphics.
- Sign-in launches after about ten seconds. Slate waits for the taskbar and registers its icon again after Explorer restarts. Settings includes tray repair and taskbar shortcuts.
- Exit the old backend, extract the full package and confirm the sign-in task update. Check the Windows hidden icons menu if necessary.

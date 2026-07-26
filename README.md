# Win Audio Switcher

一个面向 Windows 10/11 的轻量托盘工具。把全局快捷键绑定到指定播放设备，按键后同时切换普通播放和通信播放设备。

## 当前功能

- `Ctrl+F2`、`Ctrl+F3` 等系统级快捷键；
- 每个快捷键独立配置主设备和备用设备；
- 主设备不可用时使用指定备用设备；
- 主备均不可用时，按“设备名称、设备 ID”排序选择第一个可用设备；
- 同时设置 `Console`、`Multimedia`、`Communications` 三个播放角色；
- 设置后读回验证，部分失败时尽力恢复切换前的设备；
- 托盘通知、JSON 配置、本地日志；
- 导出当前可用播放设备及其 ID；
- 当前用户登录自启；
- 单实例运行；
- x64 和 ARM64 发布配置。

## 环境要求

- Windows 11（优先支持）或 Windows 10；
- 开发环境使用 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)；
- 运行发布后的自包含版本不需要另外安装 .NET。

## 构建

```powershell
dotnet restore .\WinAudioSwitcher.slnx
dotnet build .\WinAudioSwitcher.slnx -c Release
dotnet run --project .\tests\WinAudioSwitcher.Core.Tests
```

发布 Windows x64 单文件版本：

```powershell
dotnet publish .\src\WinAudioSwitcher\WinAudioSwitcher.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -o .\artifacts\win-x64
```

ARM64 使用 `-r win-arm64`。

## 首次使用

1. 启动 `WinAudioSwitcher.exe`，系统托盘会出现应用图标。
2. 右键图标，选择“导出可用设备列表”。
3. 应用会打开：

   ```text
   %LOCALAPPDATA%\WinAudioSwitcher\devices.json
   ```

4. 记录所需设备的 `id` 和 `friendlyName`。
5. 双击托盘图标或选择“打开配置文件”，编辑：

   ```text
   %LOCALAPPDATA%\WinAudioSwitcher\config.json
   ```

6. 保存后选择“重新加载配置”。
7. 按配置的快捷键验证切换。

也可以从命令行导出到指定路径：

```powershell
.\WinAudioSwitcher.exe --export-devices .\devices.json
```

## 配置示例

```json
{
  "schemaVersion": 1,
  "startWithWindows": true,
  "showSuccessNotifications": true,
  "bindings": [
    {
      "name": "桌面音箱",
      "hotkey": "Ctrl+F2",
      "primaryDevice": {
        "id": "{0.0.0.00000000}.{实际主设备ID}",
        "name": "Speakers (Realtek(R) Audio)"
      },
      "backupDevice": {
        "id": "{0.0.0.00000000}.{实际备用设备ID}",
        "name": "DELL Display Audio"
      }
    }
  ]
}
```

设备首先按 ID 精确匹配。如果 ID 因驱动重装而失效，应用会尝试按完整名称匹配；存在多个同名设备时不会猜测。

支持的快捷键：

- 修饰键：`Ctrl`、`Alt`、`Shift`、`Win`；
- 普通键：`A-Z`、`0-9`、`F1-F24`、方向键、`Home`、`End`、`PageUp`、`PageDown`、`Insert`、`Delete`、`Space`；
- 必须包含至少一个修饰键；
- `F12` 被 Windows 调试器保留，不支持注册。

## 日志

日志目录：

```text
%LOCALAPPDATA%\WinAudioSwitcher\logs
```

日志按天滚动，默认保留 7 天。出现无法切换、设备 ID 变化或快捷键冲突时，请先查看当天日志。

## Win11 验证清单

- 在应用没有焦点时按快捷键；
- 查看 Windows“设置 → 系统 → 声音”中的默认输出设备；
- 检查音乐/浏览器播放；
- 检查 Teams、微信或其他通信软件；
- 断开主设备，确认切换到指定备用；
- 再断开备用，确认切换到排序后的第一个可用设备；
- 测试蓝牙断开重连；
- 测试睡眠和唤醒；
- 测试快捷键被其他应用占用时的通知；
- 测试登录自启和单实例。

部分应用固定使用自己的音频设备，或者只在启动时读取系统默认设备。此时应把该应用的音频输出设置为“系统默认”，必要时重启应用。

## 实现说明与风险

设备枚举、状态读取和默认端点验证使用 Windows Core Audio/MMDevice API。Windows 没有为普通桌面应用公开稳定的“设置默认音频端点”API，因此本工具与常见音频切换工具一样，通过未公开的 `IPolicyConfig::SetDefaultEndpoint` COM 接口实现设置。

该接口在 Windows 10/11 中被广泛使用，但 Windows 大版本更新后仍需回归测试。项目将它隔离在单独的基础设施适配器中；失败时不会尝试直接修改 MMDevices 注册表。

完整技术方案见 [docs/windows-audio-hotkey-switcher-design.md](docs/windows-audio-hotkey-switcher-design.md)。

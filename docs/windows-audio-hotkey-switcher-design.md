# Windows 全局快捷键切换播放设备方案

> 状态：技术方案草案
> 日期：2026-07-26
> 目标平台：Windows 11 优先，兼容 Windows 10

## 1. 结论

该需求可以实现。

推荐开发一个运行在当前登录用户会话中的轻量托盘应用：

- 使用全局快捷键，例如 `Ctrl+F2`、`Ctrl+F3`；
- 每个快捷键绑定一个主播放设备和一个指定备用设备；
- 按键时将目标设备同时设置为普通播放、影音播放和通信播放的默认设备；
- 主设备不可用时切换到指定备用设备；
- 备用设备也不可用时，切换到确定性排序后的第一个可用播放设备；
- 设备全部不可用、快捷键冲突或切换失败时，通过托盘通知告知用户；
- 支持开机登录后自启，但不注册为 Windows Service。

推荐技术栈为 **C# + .NET 10 LTS + WinForms**。音频设备枚举使用 Windows Core Audio/MMDevice API；默认设备设置通过应用内部封装的 `IPolicyConfig` COM 互操作层完成。

这里有一个需要接受的工程约束：Windows 正式公开的 Core Audio API 完整支持设备枚举、状态查询、默认设备读取和变化通知，但没有面向普通桌面应用公开、稳定的“设置系统默认播放设备”接口。常见工具实际使用的是未公开的 `IPolicyConfig::SetDefaultEndpoint` COM 接口。因此，此功能可以稳定地做成实用工具，但每次 Windows 大版本升级后都应执行回归测试，并把该 COM 层隔离为可替换适配器。

## 2. 已确认需求

| 项目 | 决定 |
|---|---|
| 操作系统 | Windows 11 优先，兼容 Windows 10 |
| 操作方式 | 全局快捷键直接选择指定设备 |
| 示例 | `Ctrl+F2` → 设备 A，`Ctrl+F3` → 设备 B |
| 切换角色 | 同时修改默认播放设备和默认通信播放设备 |
| 第一回退 | 每个映射指定的备用设备 |
| 最终回退 | 备用设备也断开时，选择第一个可用播放设备 |
| 运行方式 | 当前用户会话中的后台托盘进程 |

## 3. 暂定范围

用户尚未明确是否需要配置界面。为了让首版既可用又不过度开发，建议按两阶段交付。

### MVP

- 托盘后台运行；
- JSON 配置；
- 启动时注册全部全局快捷键；
- 托盘菜单提供“重新加载配置”“打开配置文件”“查看设备”“退出”；
- 执行主设备、备用设备、首个可用设备三级选择；
- 切换全部三个播放角色；
- 成功和失败通知；
- 单实例运行；
- 可选的当前用户登录自启；
- 本地滚动日志。

### 后续增强

- 图形化设备和快捷键配置页；
- 托盘菜单直接切换设备；
- 自动监听设备插拔并刷新显示；
- 配置导入、导出；
- 静默成功模式；
- 安装包和自动更新。

不建议在 MVP 中加入：

- 麦克风输入设备切换；
- 对某个应用单独指定播放设备；
- 音量、均衡器或音效控制；
- Windows Service；
- 云同步。

这些功能与本需求可以共存，但会明显增加范围。

## 4. 技术栈比较

| 技术栈 | 优点 | 缺点 | 适用结论 |
|---|---|---|---|
| **C# + .NET 10 + WinForms** | Win32/COM 互操作成熟；托盘、消息循环、JSON、日志和安装均容易；开发与维护成本低；可发布为自包含单文件 | 设置默认设备仍需声明未公开 COM 接口；体积比原生 C++ 大；需处理 COM 生命周期 | **推荐用于正式版本** |
| C++ + Win32 | 与 Core Audio、COM、`RegisterHotKey` 的模型最直接；产物小；依赖少；控制力最高 | COM、资源释放、字符串和 UI 代码繁琐；开发测试成本最高；配置与日志需自行搭建 | 对二进制体积或原生依赖有强约束时选择 |
| Rust + `windows` crate | 内存安全；可生成原生小型程序；官方 Windows crate 可访问大部分 Win32 API | 未公开 COM 接口仍需手写声明；托盘和桌面 UI 生态不如 C#；团队学习和调试成本较高 | 团队已经熟悉 Rust 时可选 |
| AutoHotkey + PowerShell/外部命令 | 原型最快；快捷键表达简单；少量脚本即可验证交互 | 依赖脚本运行时或第三方模块；错误处理、设备事件、部署、签名和长期维护较弱；企业策略可能拦截脚本 | 仅推荐做概念验证或个人临时脚本 |
| C# + .NET Framework 4.8 | Windows 内置程度高；WinForms 成熟 | 新项目技术基线较旧；部署和现代 C# 能力不如当前 .NET；后续跨版本演进较弱 | 仅在企业环境明确禁止安装/自带现代运行时时考虑 |

### 为什么选择 .NET 10，而不是 .NET 8

截至本方案日期，.NET 10 是活跃支持的 LTS，支持到 2028-11-14；.NET 8 已进入维护阶段，将于 2026-11-10 结束支持。新项目没有理由建立在即将结束支持的基线上。

WinForms 的隐藏窗口和消息循环很适合接收 `WM_HOTKEY`，`NotifyIcon` 也直接覆盖托盘图标、菜单和通知需求。此工具不需要 WinUI 3 的界面能力，采用 WinUI 反而会增加打包和生命周期复杂度。

## 5. Windows API 选择

### 5.1 全局快捷键

使用 User32 的：

- `RegisterHotKey` 注册系统级快捷键；
- 隐藏窗口接收 `WM_HOTKEY`；
- `UnregisterHotKey` 在退出或重新加载配置时释放注册；
- 修饰键加入 `MOD_NOREPEAT`，避免按住快捷键时连续切换。

如果快捷键已被其他应用占用，`RegisterHotKey` 会失败。应用必须逐条报告冲突，不能静默认为注册成功。

`F12` 被调试器保留，不允许作为配置键。包含 Windows 徽标键的组合也应谨慎使用，因为部分组合由系统保留。`Ctrl+F2` 一般可注册，但仍需以运行时结果为准。

### 5.2 枚举和识别播放设备

使用 Core Audio MMDevice API：

- `IMMDeviceEnumerator::EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE)` 枚举当前可用播放端点；
- `IMMDevice::GetId` 获取端点 ID；
- `IPropertyStore` + `PKEY_Device_FriendlyName` 获取显示名称；
- `IMMNotificationClient` 接收设备添加、移除、状态变化和默认设备变化通知。

设备只有处于 `DEVICE_STATE_ACTIVE` 才视为可切换目标。`UNPLUGGED`、`DISABLED` 和 `NOTPRESENT` 都进入回退流程。

### 5.3 设置默认播放设备

通过独立接口 `IDefaultAudioEndpointSetter` 隔离具体实现。Windows 10/11 的首选实现为：

```text
PolicyConfigEndpointSetter
  └─ IPolicyConfig::SetDefaultEndpoint(endpointId, role)
```

每次切换依次设置：

1. `eConsole`：游戏、系统通知等；
2. `eMultimedia`：音乐、电影等；
3. `eCommunications`：语音通信。

虽然用户界面通常只展示“默认设备”和“默认通信设备”两个概念，内部设置三个角色可以避免部分程序读取 `eConsole`、另一些程序读取 `eMultimedia` 时出现不一致。

不得把 `IPolicyConfig` 声明散落在业务代码里。COM GUID、接口布局、HRESULT 处理和兼容性探测全部封装在 `Infrastructure/Audio/PolicyConfig` 下，并以集成测试保护。

## 6. 推荐架构

```mermaid
flowchart LR
    User["用户按下 Ctrl+F2"] --> Hotkey["GlobalHotkeyService"]
    Hotkey --> Orchestrator["AudioSwitchOrchestrator"]
    Config["JSON 配置"] --> Hotkey
    Config --> Orchestrator
    Orchestrator --> Resolver["EndpointResolver"]
    Resolver --> CoreAudio["Core Audio 设备目录"]
    Resolver --> Target{"主设备可用？"}
    Target -->|是| Setter["DefaultEndpointSetter"]
    Target -->|否| Backup{"备用设备可用？"}
    Backup -->|是| Setter
    Backup -->|否| First["确定性选择首个 ACTIVE 设备"]
    First --> Setter
    Setter --> Roles["设置 Console / Multimedia / Communications"]
    Roles --> Verify["读回并验证"]
    Verify --> Notify["托盘通知与日志"]
```

### 组件职责

| 组件 | 职责 |
|---|---|
| `AppHost` | 生命周期、单实例、异常兜底、退出清理 |
| `TrayService` | 托盘图标、菜单、用户通知 |
| `GlobalHotkeyService` | 注册、注销、分发 `WM_HOTKEY` |
| `ConfigurationService` | 加载、校验、原子重载 JSON |
| `AudioEndpointCatalog` | 枚举端点、读取 ID/名称/状态、监听变化 |
| `EndpointResolver` | 按主设备 → 备用设备 → 首个可用设备选择 |
| `DefaultEndpointSetter` | 隔离非公开 COM 调用 |
| `AudioSwitchOrchestrator` | 串行化切换、设置三个角色、验证与回滚 |
| `StartupService` | 当前用户登录自启开关 |
| `AuditLogger` | 本地结构化日志及滚动清理 |

## 7. 配置设计

建议将配置保存在：

```text
%LOCALAPPDATA%\AudioHotkeySwitcher\config.json
```

示例：

```json
{
  "schemaVersion": 1,
  "startWithWindows": true,
  "showSuccessNotification": true,
  "bindings": [
    {
      "name": "桌面音箱",
      "hotkey": "Ctrl+F2",
      "primary": {
        "endpointId": "{0.0.0.00000000}.{PRIMARY-GUID}",
        "friendlyName": "Speakers (Realtek(R) Audio)"
      },
      "backup": {
        "endpointId": "{0.0.0.00000000}.{BACKUP-GUID}",
        "friendlyName": "DELL U2723QE (Intel(R) Display Audio)"
      }
    },
    {
      "name": "USB 耳机",
      "hotkey": "Ctrl+F3",
      "primary": {
        "endpointId": "{0.0.0.00000000}.{USB-GUID}",
        "friendlyName": "Headphones (USB Audio Device)"
      },
      "backup": {
        "endpointId": "{0.0.0.00000000}.{PRIMARY-GUID}",
        "friendlyName": "Speakers (Realtek(R) Audio)"
      }
    }
  ]
}
```

### 设备匹配规则

1. 首先精确匹配 `endpointId`；
2. ID 找不到时，可以用 `friendlyName` 做一次辅助恢复；
3. 名称匹配必须忽略大小写但要求完整相等；
4. 同名设备超过一个时不得猜测，视为未解析并记录警告；
5. 用户在配置界面或设备列表命令中重新选择后，回写新的 ID 和名称。

端点 ID 比名称可靠，但驱动重装、蓝牙配置档变化或某些硬件端口变化后仍可能改变。保留名称只用于帮助恢复和向用户展示，不能把名称作为唯一长期主键。

## 8. 切换与回退算法

### 8.1 目标解析

每次按键时实时执行，不使用启动时的陈旧状态：

```text
active = 枚举所有 eRender + DEVICE_STATE_ACTIVE 端点

if primary.endpointId 位于 active:
    target = primary
    reason = Primary
else if backup.endpointId 位于 active:
    target = backup
    reason = ConfiguredBackup
else if active 非空:
    target = 对 active 确定性排序后的第一项
    reason = FirstAvailable
else:
    返回 NoActiveEndpoint
```

“第一个可用设备”不能直接依赖 COM 枚举返回顺序，因为该顺序不应被当作稳定契约。为了使行为可测试、可复现，定义排序为：

1. `friendlyName`，使用不区分大小写的序号排序；
2. 名称相同时按 `endpointId` 序号排序。

如果用户期待的是 Windows 自己认为优先级最高的设备，可在后续版本增加 `finalFallbackMode: "WindowsPreferred"`；MVP 先严格实现“排序后的第一个”。

### 8.2 设置、验证和回滚

1. 进入进程内异步互斥锁，避免同时按多个快捷键导致角色交叉；
2. 读取三个角色当前的默认端点 ID，用于失败回滚；
3. 对目标端点依次设置 `eConsole`、`eMultimedia`、`eCommunications`；
4. 全部调用完成后，通过 `GetDefaultAudioEndpoint` 读回三个角色；
5. 若三者均为目标端点，切换成功；
6. 若部分失败，尽最大努力恢复切换前各角色的端点；
7. 记录 HRESULT、目标、选择原因和耗时，并显示失败通知。

为了应对设备恰好在切换过程中断开的竞态，可以在首次失败后重新枚举一次，并重新执行一次完整解析。最多重试一次，避免无限循环。

### 8.3 通知文案示例

- 主设备成功：`已切换到：USB 耳机`
- 使用指定备用：`USB 耳机不可用，已切换到备用设备：桌面音箱`
- 使用最终兜底：`主设备和备用设备不可用，已切换到：显示器音频`
- 无可用设备：`切换失败：当前没有可用的播放设备`
- 快捷键冲突：`Ctrl+F2 注册失败，可能已被其他程序占用`

## 9. 运行模型与开机自启

本工具应是托盘桌面应用，不是 Windows Service。

原因：

- `RegisterHotKey` 依赖当前交互会话的窗口或线程消息队列；
- 托盘图标和通知属于交互桌面；
- Windows 服务运行在隔离的 Session 0，不适合直接与当前用户桌面交互；
- 音频默认设置本质上也是每个登录用户的偏好。

MVP 建议使用当前用户注册表：

```text
HKCU\Software\Microsoft\Windows\CurrentVersion\Run
```

只在用户明确开启“登录时启动”后写入，并允许随时关闭。应用本身不需要管理员权限。若未来采用 MSIX，则可以改用 `windows.startupTask`，让启动项更完整地显示在任务管理器中。

必须使用命名互斥量保证同一用户会话只运行一个实例。第二个实例应唤醒或通知已有实例，然后退出。

## 10. 项目结构建议

```text
src/
  AudioHotkeySwitcher/
    AudioHotkeySwitcher.csproj
    Program.cs
    AppHost.cs
    ApplicationContext.cs
    Domain/
      AudioEndpoint.cs
      AudioRole.cs
      HotkeyBinding.cs
      SwitchResult.cs
    Application/
      AudioSwitchOrchestrator.cs
      EndpointResolver.cs
    Infrastructure/
      Audio/
        CoreAudioEndpointCatalog.cs
        DefaultEndpointSetter.cs
        PolicyConfig/
          IPolicyConfig.cs
          PolicyConfigEndpointSetter.cs
      Hotkeys/
        GlobalHotkeyService.cs
        NativeMethods.cs
      Configuration/
        JsonConfigurationService.cs
      Startup/
        RegistryStartupService.cs
      Logging/
        RollingFileLogger.cs
    Presentation/
      TrayApplicationContext.cs
      TrayMenuFactory.cs
tests/
  AudioHotkeySwitcher.UnitTests/
  AudioHotkeySwitcher.WindowsIntegrationTests/
docs/
  windows-audio-hotkey-switcher-design.md
```

建议目标框架：

```xml
<TargetFramework>net10.0-windows</TargetFramework>
<UseWindowsForms>true</UseWindowsForms>
<Nullable>enable</Nullable>
<PublishSingleFile>true</PublishSingleFile>
<SelfContained>true</SelfContained>
```

发布至少提供 `win-x64`；如果目标电脑包含 Windows on ARM，再增加 `win-arm64`。不要默认发布 `AnyCPU`，因为 COM 互操作和单文件原生依赖的行为更容易通过明确架构验证。

## 11. 错误处理与安全

### 配置

- 启动时对 schema、快捷键、重复绑定、主备相同、空设备 ID 做完整校验；
- 新配置必须全部验证通过后再替换内存中的旧配置；
- 重新加载失败时继续使用上一份有效配置；
- 保存采用临时文件加原子替换，避免断电留下半个 JSON；
- 不允许配置任意命令、脚本或 DLL 路径，避免把快捷键工具变成代码执行入口。

### 快捷键

- 配置内重复快捷键直接拒绝；
- 系统级冲突逐项通知；
- 重载时先注册一套新映射，成功后再提交；若平台限制无法并行注册，则失败时恢复旧映射；
- 退出时确保注销所有快捷键。

### COM 和线程

- 明确初始化 COM apartment；
- COM 对象只在约定线程使用或正确封送；
- 所有 HRESULT 转换为带上下文的内部错误；
- 不吞掉 `COMException`；
- 音频设备变化回调中只入队，不执行阻塞切换；
- 进程退出前注销 `IMMNotificationClient`。

### 日志

日志默认写入：

```text
%LOCALAPPDATA%\AudioHotkeySwitcher\logs\
```

记录：

- 版本、Windows build、进程架构；
- 配置加载结果；
- 快捷键注册结果；
- 设备状态变化；
- 每次选择的映射、目标和回退原因；
- 三个角色设置和验证结果；
- HRESULT 和异常类型。

不记录用户名、音频内容或其他无关隐私信息。建议按天滚动，最多保留 7 天。

## 12. Windows 行为边界

### 已经播放的应用不一定立即迁移

切换“系统默认设备”并不保证所有正在播放的应用立刻把已有音频流迁移到新设备：

- 有些应用会监听默认设备变化并自动重建音频流；
- 有些应用只在下次播放或重启应用时读取默认设备；
- 有些应用固定使用自己选择的设备；
- Windows 10/11 支持每个应用的输出设备偏好，它可能优先于系统默认选择。

因此验收必须覆盖浏览器、系统声音、常用播放器和实际通信软件，不能只检查 Windows 设置页面。

### 通信软件可能有自己的设置

Teams、Discord、微信等软件可能配置为具体设备而不是“系统默认/默认通信设备”。本工具能够切换 Windows 的通信角色，但无法覆盖应用自己的固定设备选择。建议把此类软件设置为使用系统默认设备。

### 蓝牙设备可能暴露多个端点

同一个蓝牙耳机可能出现立体声播放和免提通话等不同端点。配置时需要绑定准确的播放端点，而不是只凭品牌名称判断。驱动或蓝牙配置变化后，端点 ID 可能发生变化，需要重新绑定。

## 13. 测试方案

### 单元测试

- 主设备在线时选择主设备；
- 主设备离线、备用在线时选择备用；
- 主备都离线时选择排序后的第一个 ACTIVE 设备；
- 没有 ACTIVE 设备时返回明确失败；
- 同名设备的二级 ID 排序；
- 名称辅助匹配唯一、重复和不存在三种情况；
- 三角色全部成功；
- 第二或第三角色失败时执行回滚；
- 设备在切换中断开时只重试一次；
- 重复热键、非法热键和主备相同的配置校验；
- 连续快速按不同快捷键时操作严格串行。

### Windows 集成测试

至少准备：

- 内置声卡或扬声器；
- USB 播放设备；
- 蓝牙耳机或 HDMI/DisplayPort 显示器音频；
- Windows 10 最新可用补丁环境；
- Windows 11 当前支持版本。

测试场景：

1. 注册 `Ctrl+F2`、`Ctrl+F3` 并在应用失去焦点时触发；
2. 切换后验证三个角色的默认端点 ID；
3. 拔掉主设备，快捷键落到指定备用；
4. 再断开备用，落到排序后的首个 ACTIVE 设备；
5. 所有外设断开时仍可选择内置扬声器；
6. 模拟无任何 ACTIVE 设备，显示失败且进程不退出；
7. 快捷键被其他程序占用；
8. 睡眠、唤醒、锁屏和解锁；
9. 蓝牙连接、断开和 profile 切换；
10. 驱动更新或设备重新枚举；
11. Windows 登录自启；
12. 两次启动只保留一个实例；
13. 配置文件损坏时保留上一份有效配置；
14. 在浏览器、播放器、系统声音和通信软件中观察实际迁移行为。

### 兼容性门槛

由于默认端点设置使用非公开 COM 接口，每个待支持的 Windows 功能更新都必须运行以下冒烟测试：

```text
枚举设备 → 设置三个角色 → 读回验证 → 恢复原设备
```

若 COM 激活或接口调用失败，应用不得尝试修改注册表中的 MMDevices 数据。直接写这些系统音频注册表项风险高、行为不稳定，不应作为回退实现。

## 14. 验收标准

MVP 完成需要同时满足：

- Windows 11 上 `Ctrl+F2` 等快捷键在应用无焦点时可用；
- Windows 10 上核心功能通过测试；
- 单次按键在正常环境下 500 ms 内完成并通知结果；
- 主设备在线时三个播放角色全部指向主设备；
- 主设备离线时三个角色全部指向配置的备用设备；
- 主备均离线时三个角色全部指向确定性排序后的首个可用设备；
- 无可用设备时不崩溃、不留下角色部分修改；
- 快捷键冲突可见；
- 切换失败可回滚并有日志；
- 不要求管理员权限；
- 登录自启可开启和关闭；
- 单实例、休眠唤醒和设备插拔后仍正常工作。

## 15. 实施顺序

### 阶段 0：技术探针

先写一个无托盘的最小控制台程序，在目标 Windows 10/11 机器上验证：

1. 枚举所有播放端点及状态；
2. 输出 endpoint ID 和 friendly name；
3. 使用 `IPolicyConfig` 设置三个角色；
4. 读回验证；
5. 恢复原默认设备。

这是最高风险点，应在 UI 和安装工作之前完成。

### 阶段 1：MVP 核心

1. 建立领域模型和 JSON schema；
2. 完成端点目录与解析算法；
3. 完成设置、验证、重试和回滚；
4. 完成全局快捷键；
5. 完成托盘菜单、通知和日志；
6. 完成单实例和登录自启；
7. 发布自包含 `win-x64` 版本。

### 阶段 2：产品化

1. 增加图形化配置；
2. 设备变化实时刷新；
3. 安装、卸载和代码签名；
4. 增加 `win-arm64`；
5. 建立 Windows 版本兼容性测试矩阵。

## 16. 风险清单

| 风险 | 概率 | 影响 | 应对 |
|---|---:|---:|---|
| Windows 更新改变未公开 COM 接口行为 | 中 | 高 | 隔离适配器；版本冒烟测试；失败时只报告，不改注册表 |
| 应用不跟随默认设备变化 | 中 | 中 | 明确产品边界；测试常用软件；提示应用使用“系统默认” |
| 端点 ID 因驱动或 profile 变化 | 中 | 中 | ID + 名称辅助恢复；提供重新绑定 |
| 快捷键被占用 | 中 | 低 | 启动时报错；允许换键 |
| 设备在切换过程中断开 | 低 | 中 | 串行执行；重新枚举并只重试一次 |
| 三个角色只修改一部分 | 低 | 高 | 读回验证；失败后恢复原角色 |
| 蓝牙设备连接慢或状态滞后 | 中 | 中 | 只认可 ACTIVE；设备事件刷新；清晰回退通知 |
| 杀毒软件对无签名工具告警 | 中 | 中 | 正式发布做代码签名；不下载/执行外部脚本 |

## 17. 仍需产品确认的选项

这些问题不阻塞 MVP 技术实现，可以先使用建议默认值：

| 选项 | 建议默认值 |
|---|---|
| 是否需要图形配置页 | MVP 不做，先用 JSON + 托盘菜单 |
| 成功时是否通知 | 默认开启，可配置关闭 |
| 是否登录自启 | 安装/首次运行时由用户选择，不强制 |
| 备用设备是每个快捷键独立还是全局统一 | 每个快捷键独立 |
| 最终“第一个”的排序 | 名称忽略大小写，再按端点 ID |
| 是否自动切回刚恢复连接的主设备 | 不自动；只在用户再次按快捷键时切换 |
| 是否支持 ARM64 | MVP 视目标电脑决定，架构已预留 |

## 18. 参考资料

- Microsoft Learn：[RegisterHotKey function](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey)
- Microsoft Learn：[Core Audio APIs](https://learn.microsoft.com/en-us/windows/win32/api/_coreaudio/)
- Microsoft Learn：[ERole enumeration](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/ne-mmdeviceapi-erole)
- Microsoft Learn：[IMMNotificationClient interface](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nn-mmdeviceapi-immnotificationclient)
- Microsoft Learn：[OnDeviceStateChanged](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-immnotificationclient-ondevicestatechanged)
- Microsoft Learn：[Default Audio Endpoint Selection Starting in Windows 10](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/default-audio-endpoint-selection)
- Microsoft Learn：[Interactive Services](https://learn.microsoft.com/en-us/windows/win32/services/interactive-services)
- Microsoft Learn：[NotifyIcon Component Overview](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/notifyicon-component-overview-windows-forms)
- Microsoft Learn：[Integrate desktop apps with Windows using packaging extensions](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/desktop-to-uwp-extensions)
- Microsoft：[.NET Support Policy](https://dotnet.microsoft.com/en-us/platform/support/policy)
- NAudio 项目：[NAudio GitHub repository](https://github.com/naudio/NAudio)

## 19. 最终建议

先完成“阶段 0 技术探针”，并在一台实际 Windows 11 电脑以及一台 Windows 10 电脑上验证 `IPolicyConfig` 设置和读回。探针通过后，再建设托盘、配置和自启功能。

正式实现采用 C#/.NET 10/WinForms；Core Audio 用于设备目录与验证；`IPolicyConfig` 只存在于单一基础设施适配器中。这样在满足快捷切换体验的同时，把 Windows 非公开设置接口带来的长期兼容风险控制在最小范围。

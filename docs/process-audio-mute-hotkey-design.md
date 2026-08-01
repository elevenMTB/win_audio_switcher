# 按 EXE 路径绑定快捷键静音/恢复应用音量方案

> 状态：首版已实现。已覆盖 schema v2 配置、跨播放端点会话枚举、EXE 完整路径匹配、内存快照、静音/恢复、正常退出恢复、会话导出和统一快捷键冲突检测；会话事件监听与崩溃恢复快照留待后续版本。
>
> 日期：2026-08-01
>
> 目标平台：Windows 11 优先，兼容 Windows 10

## 1. 结论

该功能可以在现有 Win Audio Switcher 中实现，并且可以复用已有的托盘进程、全局快捷键、JSON 配置、通知和日志体系。

推荐行为：

- 用户为某个 EXE 完整路径绑定一个快捷键；
- 第一次按下时，找到该 EXE 的所有进程及其全部音频会话，保存原音量和原静音状态，然后静音；
- 第二次按下时，恢复静音前保存的音量和静音状态；
- 同一 EXE 的多个进程、多个音频会话、多个播放设备都统一处理；
- 软件正常退出时自动恢复由本软件静音的会话；
- 软件异常退出后，下次启动尝试从状态文件恢复，避免应用永久保持静音。

实现时优先调用 `ISimpleAudioVolume::SetMute`，而不是把音量设置为 `0`。静音标志本身不会破坏应用原来的音量；额外保存音量值是为了满足精确恢复、故障恢复和处理外部音量变化。

## 2. 功能范围

### 2.1 MVP

- 按 EXE 完整路径匹配目标应用；
- 全局快捷键切换“静音 / 恢复”；
- 匹配同一路径启动的全部进程实例；
- 枚举所有活动播放设备上的全部音频会话；
- 保存并恢复每个会话的原音量与原静音状态；
- 支持程序运行期间新创建的音频会话；
- 无会话、权限不足、会话消失时给出通知；
- 导出当前活动音频会话，帮助用户获取 EXE 路径；
- 状态持久化、启动恢复、退出恢复；
- 与播放设备切换快捷键统一检测冲突。

### 2.2 暂不包含

- 启动或关闭目标 EXE；
- 对浏览器的单个标签页静音；
- 对某个应用指定固定音量百分比；
- 麦克风输入会话控制；
- 绕过管理员权限控制高权限进程；
- 控制使用独占模式且不接受 Windows 会话音量的应用。

## 3. 用户体验

假设配置：

```text
Ctrl+Alt+M → C:\Program Files\Example\Player.exe
```

行为：

1. Player 正在播放，按 `Ctrl+Alt+M`；
2. 本软件保存 Player 所有会话的音量和静音状态；
3. 所有 Player 会话静音；
4. 通知：`Player 已静音（2 个进程，3 个音频会话）`；
5. 再次按 `Ctrl+Alt+M`；
6. 所有仍存在的会话恢复到各自原来的音量和静音状态；
7. 通知：`Player 已恢复（3 个音频会话）`。

如果目标进程正在运行但还没有播放过声音，Windows 可能尚未为它创建音频会话。此时提示：

```text
未找到 Player 的活动音频会话；请在应用开始播放后重试。
```

## 4. 配置设计

在现有 `config.json` 中增加 `processBindings`：

```json
{
  "schemaVersion": 2,
  "startWithWindows": true,
  "showSuccessNotifications": true,
  "bindings": [],
  "processBindings": [
    {
      "name": "播放器静音",
      "hotkey": "Ctrl+Alt+M",
      "executablePath": "C:\\Program Files\\Example\\Player.exe",
      "matchAllInstances": true,
      "restoreOnExit": true
    },
    {
      "name": "游戏静音",
      "hotkey": "Ctrl+Alt+G",
      "executablePath": "%LOCALAPPDATA%\\Game\\Game.exe",
      "matchAllInstances": true,
      "restoreOnExit": true
    }
  ]
}
```

字段说明：

| 字段 | 必填 | 含义 |
|---|---:|---|
| `name` | 是 | 通知、菜单和日志中的显示名称 |
| `hotkey` | 是 | 复用现有快捷键语法 |
| `executablePath` | 是 | EXE 完整路径，可包含环境变量 |
| `matchAllInstances` | 否 | 是否控制同一路径的所有进程，MVP 固定为 `true` |
| `restoreOnExit` | 否 | 软件正常退出时是否恢复，默认 `true` |

配置校验规则：

- 展开环境变量后必须是绝对路径；
- 扩展名必须为 `.exe`；
- 路径匹配不区分大小写；
- 不要求配置加载时文件一定存在，允许可移动磁盘或暂时未安装；
- 同一规范化 EXE 路径不允许重复绑定；
- `bindings` 与 `processBindings` 中的快捷键不得冲突；
- 配置只用于识别进程，软件不得启动或执行该路径。

## 5. Windows API 方案

首版使用稳定版 `NAudio.Wasapi 2.3.0` 封装 Core Audio 会话 COM 接口，减少手写 COM 声明、引用计数和 ABI 错误；进程路径查询仍直接使用 `OpenProcess` / `QueryFullProcessImageNameW`。默认播放设备切换继续复用项目已有的手写互操作层。这样会增加一个约 1 MB 以内的托管依赖，但明显降低首版实现和维护风险；后续若对依赖体积有严格要求，可以在接口边界不变的情况下替换为手写 COM。

### 5.1 枚举播放设备

复用现有 MMDevice 层：

```text
IMMDeviceEnumerator::EnumAudioEndpoints(
    eRender,
    DEVICE_STATE_ACTIVE)
```

不能只检查当前默认播放设备。目标应用可能仍在旧设备、通信设备、显示器音频或手工指定的设备上保留会话。

### 5.2 枚举音频会话

对每个活动播放端点：

1. 调用 `IMMDevice::Activate` 获取 `IAudioSessionManager2`；
2. 调用 `IAudioSessionManager2::GetSessionEnumerator`；
3. 使用 `IAudioSessionEnumerator` 枚举会话；
4. 将 `IAudioSessionControl` 查询为 `IAudioSessionControl2`；
5. 调用 `GetProcessId` 获取会话所属 PID；
6. 调用 `GetSessionInstanceIdentifier` 获取唯一会话实例 ID；
7. 将会话查询为 `ISimpleAudioVolume`；
8. 调用 `GetMasterVolume` 和 `GetMute` 获取快照；
9. 调用 `SetMute` 执行静音或恢复。

会话唯一键定义为：

```text
endpointId + sessionInstanceIdentifier
```

不能只使用 PID：同一进程可以创建多个音频会话，PID 也可能在进程退出后被系统复用。

### 5.3 获取进程 EXE 路径

根据 `GetProcessId` 返回的 PID：

1. 使用 `OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION)` 打开进程；
2. 使用 `QueryFullProcessImageNameW` 取得完整 Win32 路径；
3. 展开环境变量并执行路径规范化；
4. 使用 `StringComparison.OrdinalIgnoreCase` 与配置路径比较。

不建议仅按进程名匹配，因为不同目录可能存在同名 EXE。

## 6. 静音状态机

每个 `processBinding` 独立维护状态：

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Muting: 第一次按快捷键
    Muting --> Muted: 快照持久化且静音成功
    Muting --> Idle: 未找到会话或全部失败
    Muted --> Restoring: 再次按快捷键
    Restoring --> Idle: 恢复完成
    Restoring --> Muted: 部分恢复失败，保留剩余快照
    Muted --> Muted: 新会话出现，追加快照并静音
```

### 6.1 第一次按键：静音

1. 获取该绑定的进程内互斥锁；
2. 枚举所有活动播放设备和音频会话；
3. 解析 PID 的 EXE 路径并筛选匹配会话；
4. 读取每个会话的音量和静音状态；
5. 将快照原子写入状态文件；
6. 对全部匹配会话调用 `SetMute(true)`；
7. 读回 `GetMute` 验证；
8. 成功后状态进入 `Muted`；
9. 部分失败时恢复已经修改的会话，并报告失败。

### 6.2 第二次按键：恢复

1. 重新枚举当前会话，不保存 COM 对象引用；
2. 按端点 ID 和会话实例 ID 查找快照对应会话；
3. 调用 `SetMasterVolume(originalVolume)`；
4. 调用 `SetMute(originalMute)`；
5. 读回验证；
6. 会话已经消失时记录为“跳过”，不视为整体失败；
7. 删除已经成功恢复或确认消失的快照；
8. 快照清空后状态回到 `Idle`。

恢复顺序先音量、后静音，避免原音量恢复前短暂放出错误音量。

### 6.3 为什么同时保存音量和静音状态

正常情况下 `SetMute(true)` 不会修改 `GetMasterVolume` 返回的音量值，但保存两者仍有价值：

- 精确满足“恢复原有音量”；
- 目标应用或其他工具可能在静音期间调整音量；
- 原会话可能本来就处于静音状态；
- 软件异常退出后可以执行确定性恢复。

如果原状态为“音量 35%、已静音”，恢复后仍应是“音量 35%、已静音”，不能擅自取消用户原有静音。

## 7. 新会话与程序重启

仅在按键瞬间枚举会话会产生一个问题：目标应用在静音后重启或新建会话时，新会话可能重新发声。

推荐在 MVP 中实现会话监听：

- 对所有活动播放端点注册 `IAudioSessionNotification`；
- 使用专用 MTA 音频工作线程接收新会话通知；
- 某个绑定处于 `Muted` 时，对新会话解析 PID 和 EXE 路径；
- 路径匹配后，先保存新会话的原状态，再立即静音；
- 播放设备新增或状态变为 ACTIVE 时，为新端点注册监听；
- 端点移除时释放对应监听器。

Windows 文档说明，会话创建通知要求正确初始化 MTA。通知回调中只应入队，具体路径查询、配置匹配和 COM 修改在音频工作线程串行执行。

## 8. 状态持久化与故障恢复

状态文件建议保存到：

```text
%LOCALAPPDATA%\WinAudioSwitcher\state.json
```

示例：

```json
{
  "schemaVersion": 1,
  "activeMuteLeases": [
    {
      "bindingName": "播放器静音",
      "executablePath": "C:\\Program Files\\Example\\Player.exe",
      "sessions": [
        {
          "endpointId": "{endpoint-id}",
          "sessionInstanceId": "{session-instance-id}",
          "processId": 1234,
          "originalVolume": 0.35,
          "originalMute": false
        }
      ]
    }
  ]
}
```

要求：

- 写入采用临时文件加原子替换；
- 静音之前先持久化快照；
- 正常恢复后删除对应快照；
- 正常退出时恢复 `restoreOnExit=true` 的绑定；
- 启动发现遗留快照时，默认先尝试恢复，而不是继续保持静音；
- 只恢复会话实例 ID、EXE 路径均一致的会话，避免 PID 复用误伤其他进程；
- 状态文件不得保存 COM 指针或句柄。

## 9. 与现有功能的集成

### 9.1 快捷键

扩展 `GlobalHotkeyService` 的目标类型：

```text
HotkeyTarget
├── PlaybackDeviceBinding
└── ProcessMuteBinding
```

注册前将两类绑定统一解析、统一检查重复，`WM_HOTKEY` 到达后再分发到对应执行器。

### 9.2 音频操作串行化

播放设备切换和会话静音都需要操作 Core Audio COM 对象。新增统一的：

```text
AudioOperationCoordinator
```

职责：

- 所有音频写操作在专用 MTA 工作线程执行；
- 防止设备切换和进程静音同时修改状态；
- 快捷键连续触发时按顺序处理；
- 不在 WinForms UI 线程执行耗时的会话枚举。

### 9.3 托盘菜单

新增菜单：

```text
导出活动音频会话
恢复全部由本软件静音的应用
当前静音应用
  ├── 播放器静音（恢复）
  └── 游戏静音（恢复）
```

“导出活动音频会话”输出：

```json
[
  {
    "processId": 1234,
    "executablePath": "C:\\Program Files\\Example\\Player.exe",
    "displayName": "Player",
    "endpointName": "Speakers",
    "sessionInstanceId": "...",
    "volume": 0.35,
    "muted": false
  }
]
```

## 10. 推荐代码结构

```text
src/WinAudioSwitcher.Core/
  Models/
    ProcessMuteBinding.cs
    ProcessMuteSnapshot.cs
    AudioSessionSnapshot.cs
  Configuration/
    ConfigurationValidator.cs

src/WinAudioSwitcher/
  Application/
    ProcessMuteOrchestrator.cs
    AudioOperationCoordinator.cs
  Infrastructure/Audio/
    AudioSessionCatalog.cs
    AudioSessionMonitor.cs
    AudioSessionVolumeController.cs
    AudioSessionInterop.cs
  Infrastructure/Processes/
    ProcessPathResolver.cs
  Infrastructure/State/
    MuteStateStore.cs
  Presentation/
    TrayApplicationContext.cs
```

主要接口：

```csharp
internal interface IAudioSessionCatalog
{
    IReadOnlyList<AudioSession> GetActiveSessions();
}

internal interface IProcessPathResolver
{
    ProcessPathResult Resolve(uint processId);
}

internal interface IAudioSessionVolumeController
{
    AudioSessionVolume Read(AudioSession session);
    void SetMute(AudioSession session, bool muted);
    void SetVolume(AudioSession session, float volume);
}
```

## 11. 错误与边界情况

| 场景 | 行为 |
|---|---|
| EXE 未运行 | 通知“目标程序未运行或没有音频会话” |
| EXE 运行但尚未播放 | 通知“尚未创建音频会话” |
| 同一路径多个进程 | 全部控制 |
| 一个进程多个会话 | 全部控制并分别保存快照 |
| 会话位于多个播放设备 | 全部控制 |
| 会话在恢复前消失 | 跳过并清理对应快照 |
| 静音期间创建新会话 | 监听、追加快照并静音 |
| 目标程序重启 | 新 PID 仍按 EXE 路径匹配 |
| 目标进程以管理员运行 | 路径查询可能被拒绝；报告权限不足，不自动提权 |
| 系统声音会话 PID 为 0 | 不允许绑定 EXE，导出时标记为系统会话 |
| UWP/打包应用由宿主承载 | EXE 路径可能是宿主进程，MVP 不保证精确识别 |
| 浏览器多个标签页 | 通常共享浏览器进程，不能保证按标签页区分 |
| 独占模式音频 | 可能不接受会话级音量控制，明确提示限制 |
| 软件被强制结束 | 下次启动读取遗留状态并尝试恢复 |
| 用户在静音期间手工调音量 | 恢复时按静音前快照恢复 |

## 12. 日志与通知

每次操作记录：

- 绑定名称、快捷键和规范化 EXE 路径；
- 匹配的 PID、端点 ID、会话实例 ID；
- 原音量、原静音状态；
- 静音或恢复结果；
- 路径查询失败的 Win32 错误码；
- COM HRESULT；
- 状态文件写入和启动恢复结果。

通知示例：

- `Player 已静音（2 个进程，3 个会话）`
- `Player 已恢复（3 个会话）`
- `未找到 Player 的活动音频会话`
- `无法读取 Player 的进程路径；目标进程可能以管理员身份运行`
- `Player 部分恢复失败，详情请查看日志`

日志中不得记录命令行参数、窗口内容或其他与音频控制无关的信息。

## 13. 测试方案

### 13.1 单元测试

- 环境变量展开与 Windows 路径规范化；
- 路径大小写不敏感匹配；
- 同名不同目录 EXE 不误匹配；
- 两类快捷键跨集合冲突；
- 同一路径多进程、多会话聚合；
- 快照序列化和原子状态更新；
- 原音量和原静音状态恢复；
- 原本已静音的会话恢复后仍静音；
- 会话消失时正确清理；
- PID 复用但路径或会话 ID 不同时拒绝恢复；
- 部分静音失败时回滚；
- 重复快速按键串行执行。

### 13.2 Windows 集成测试

至少使用一个播放器、一个浏览器和一个多进程应用：

1. 单进程单会话静音/恢复；
2. 同一 EXE 启动两个实例；
3. 应用同时在两个播放设备上存在会话；
4. 静音前音量为 35%，恢复后仍为 35%；
5. 静音前已经静音，恢复后仍保持静音；
6. 静音期间应用创建新会话；
7. 静音期间应用退出并重启；
8. 静音后正常退出 Win Audio Switcher；
9. 静音后强制结束 Win Audio Switcher，再次启动恢复；
10. 目标应用以管理员身份启动；
11. 切换默认播放设备后继续保持目标应用静音；
12. 快捷键与播放设备绑定冲突；
13. Windows 睡眠和唤醒；
14. 音频设备拔出和重新连接。

## 14. 验收标准

- 用户可通过 EXE 完整路径和快捷键配置目标应用；
- 第一次按键在正常环境下 500 ms 内完成现有会话静音；
- 第二次按键恢复每个会话原有音量和原静音状态；
- 同一路径的所有进程、所有会话、所有活动播放端点均被处理；
- 新会话在绑定保持静音期间不会意外发声；
- 目标应用退出、会话消失不会导致本软件崩溃；
- 软件正常退出会恢复由它静音的应用；
- 异常退出后再次启动可安全处理遗留快照；
- 不需要管理员权限控制普通权限进程；
- 无权限时不自动提权、不误控其他进程；
- 与现有设备切换快捷键无冲突且可以同时使用。

## 15. 实施顺序

### 阶段 0：Windows 技术探针

先实现控制台探针：

1. 枚举所有活动播放端点；
2. 枚举每个端点上的会话；
3. 输出 PID、EXE 路径、会话 ID、音量和静音状态；
4. 对指定 EXE 执行静音；
5. 恢复原音量和静音状态。

该探针需要在 Win11 实机验证后，再接入托盘和快捷键。

### 阶段 1：按键切换 MVP

1. 扩展配置 schema；
2. 实现会话枚举和路径解析；
3. 实现快照、静音、恢复与验证；
4. 接入统一快捷键分发；
5. 增加活动会话导出和通知；
6. 完成单元测试和 Win11 集成测试。

### 阶段 2：持续静音与故障恢复

1. 新会话监听；
2. 播放端点变化监听；
3. 状态持久化；
4. 正常退出恢复；
5. 异常退出后的启动恢复；
6. 托盘中的“恢复全部”入口。

建议阶段 1 和阶段 2 在同一正式版本中交付；阶段 0 单独用于降低 COM 接口实现风险。

## 16. 参考资料

- Microsoft Learn：[IAudioSessionManager2](https://learn.microsoft.com/en-us/windows/win32/api/audiopolicy/nn-audiopolicy-iaudiosessionmanager2)
- Microsoft Learn：[IAudioSessionManager2::GetSessionEnumerator](https://learn.microsoft.com/en-us/windows/win32/api/audiopolicy/nf-audiopolicy-iaudiosessionmanager2-getsessionenumerator)
- Microsoft Learn：[IAudioSessionEnumerator](https://learn.microsoft.com/en-us/windows/win32/api/audiopolicy/nn-audiopolicy-iaudiosessionenumerator)
- Microsoft Learn：[IAudioSessionControl2::GetSessionIdentifier](https://learn.microsoft.com/en-us/windows/win32/api/audiopolicy/nf-audiopolicy-iaudiosessioncontrol2-getsessionidentifier)
- Microsoft Learn：[ISimpleAudioVolume::SetMasterVolume](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-isimpleaudiovolume-setmastervolume)
- Microsoft Learn：[QueryFullProcessImageNameW](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-queryfullprocessimagenamew)

## 17. 最终建议

采用“EXE 完整路径 + 全部进程实例 + 全部播放端点会话”的匹配策略。静音使用 `SetMute(true)`，同时保存每个会话的原音量和原静音状态；恢复时先恢复音量，再恢复静音状态。

为避免应用重启、新建会话或本软件异常退出后产生不可预测行为，正式功能应包含会话创建监听和持久化恢复，而不应只做一次性的“把当前音量设为 0”。

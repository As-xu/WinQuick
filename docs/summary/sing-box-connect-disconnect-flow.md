# sing-box 连接 / 断开流程分析

## 概览

```
┌──────────────────────────────────────────────────────────┐
│ ProxySettingsCard.xaml.cs                                │
│   连接按钮 Click → ViewModel.Connect()                     │
│   断开按钮 Click → ViewModel.Disconnect()                  │
└──────────────────┬───────────────────────────────────────┘
                   │
┌──────────────────▼───────────────────────────────────────┐
│ ProxyViewModel.cs                                        │
│   Connect():  取 SelectedNode + SelectedMode             │
│               → _proxyService.Connect(...)               │
│   Disconnect(): → _proxyService.Disconnect()             │
└──────────────────┬───────────────────────────────────────┘
                   │
┌──────────────────▼───────────────────────────────────────┐
│ ProxyService.cs                                          │
│   Connect():   生成配置 → 启动 sing-box.exe → 视模式设代理  │
│   Disconnect(): 杀进程 → 清代理 → 删临时文件               │
└──────────────────────────────────────────────────────────┘
```

---

## 一、连接流程

### 入口：`ProxyViewModel.Connect()` (ViewModels/ProxyViewModel.cs:117-144)

```
Connect()
  ├─ 检查 SelectedNode 是否为空
  ├─ 读取持久化设置（端口号等）
  ├─ 调用 _proxyService.Connect(node, mode, httpPort, socksPort)
  └─ 成功后：保存状态（节点名、模式）到持久化存储，刷新最近连接
```

### 核心：`ProxyService.Connect()` (Services/ProxyService.cs:36-103)

#### Step 1 — 生成 sing-box 临时配置文件

调用 `GenerateSingBoxConfig(node, mixedPort)`（第 133-164 行），生成 `%TEMP%\WinQuick\sing-box\config.json`：

```jsonProcessStartInfo
{
  "log": { "level": "warn" },
  "inbounds": [
    {
      "type": "mixed",
      "tag": "mixed-in",
      "listen": "127.0.0.1",
      "listen_port": 7890
    }
  ],
  "outbounds": [
    { /* Trojan 出站，由 TrojanParser 根据节点信息生成 */ },
    { "type": "direct", "tag": "direct" }
  ],
  "route": {
    "rules": [],
    "final": "proxy"
  }
}
```

- `type: "mixed"` 表示 sing-box 的 **mixed 入站**，单端口同时支持 HTTP 代理和 SOCKS5 代理
- 端口默认 7890，可通过设置调整
- 出站为 Trojan 协议，目标服务器由 `SelectedNode` 决定

#### Step 2 — 启动 sing-box 进程

```csharp
_process = new Process
{
    StartInfo = new ProcessStartInfo
    {
        FileName  = "Tools/sing-box.exe",
        Arguments = $"run -c \"{configPath}\"",
        UseShellExecute        = false,
        CreateNoWindow         = true,
        RedirectStandardOutput = true,
        RedirectStandardError  = true
    },
    EnableRaisingEvents = true
};
_process.Start();
await Task.Delay(1500);  // 等待启动完成
```

- 进程以**无窗口**模式运行，stdout/stderr 被重定向
- 注册 `Exited` 事件：进程意外退出时，通过 DispatcherQueue 回到 UI 线程更新连接状态

#### Step 3 — 视模式设置系统代理

```csharp
if (mode == ProxyMode.System)
{
    SetSystemProxy(true, httpPort);
}
```

**仅 System 模式**会修改注册表 `HKCU\Software\Microsoft\Windows\CurrentVersion\Internet Settings`：

| 键 | 连接时 | 断开时 |
|---|---|---|
| `ProxyEnable` | 1 | 0 |
| `ProxyServer` | `127.0.0.1:7890` | (空) |

然后调用 `InternetSetOption(REFRESH)` + `InternetSetOption(SETTINGS_CHANGED)` 通知 Windows 刷新代理设置，使 IE/WinINet 应用立即生效。

Local 和 App 模式**不设置系统代理**，仅启动 sing-box 监听本地端口。

#### Step 4 — 更新状态

```
IsConnected = true
CurrentMode = mode
触发 ConnectionStateChanged 事件 → ViewModel 更新 StatusText = "已连接"
写入最近连接记录
```

---

## 二、断开流程

### 入口：`ProxyViewModel.Disconnect()` (ViewModels/ProxyViewModel.cs:147-152)

直接调用 `_proxyService.Disconnect()`，无额外逻辑。

### 核心：`ProxyService.Disconnect()` (Services/ProxyService.cs:106-130)

```
Disconnect()
  ├─ Kill sing-box 进程 (Process.Kill())
  ├─ await Task.Delay(300)  // 等待进程完全退出
  ├─ if (CurrentMode == System)
  │     SetSystemProxy(false)  // 清除注册表代理设置
  ├─ IsConnected = false
  ├─ 清理临时目录 %TEMP%\WinQuick\sing-box\
  ├─ 重新创建空的临时目录
  └─ 触发 ConnectionStateChanged 事件
```

---

## 三、关键设计细节

### 3.1 sing-box 生命周期

- **启动**：每次连接都启动全新的 sing-box 进程
- **停止**：`Process.Kill()` 强杀（没有优雅退出信号）
- **守护**：`Exited` 事件监听意外退出，自动更新 UI 状态
- **清理**：断开后删除临时配置文件，避免残留

### 3.2 系统代理设置方式

通过 `wininet.dll` 的 `InternetSetOption` + 注册表写入，影响的是 **Windows IE/WinINet 代理设置**。这意味着：
- Edge、Chrome（使用系统代理时）等浏览器会受影响
- 不使用 WinINet 的应用（如 Firefox 独立代理配置）不受影响
- Local/App 模式下，sing-box 端口照常开放，其他应用可手动指向 `127.0.0.1:7890`

### 3.3 线程安全

`Exited` 事件在进程退出线程触发，通过 `App.MainWindow.DispatcherQueue.TryEnqueue` 封送回 UI 线程更新 `IsConnected`：

```csharp
_process.Exited += (_, _) =>
{
    var dispatcher = App.MainWindow?.DispatcherQueue;
    if (dispatcher != null)
    {
        dispatcher.TryEnqueue(() =>
        {
            IsConnected = false;
            ConnectionStateChanged?.Invoke(false);
        });
    }
};
```

### 3.4 端口号来源

端口号从 `ISettingsStore<AppSettings>` 持久化设置中读取，默认值定义在 `Connect()` 方法签名的可选参数中：

```csharp
public async Task<bool> Connect(ProxyNode node, ProxyMode mode,
    int httpPort = 7890, int socksPort = 7891)
```

当前实现中 `socksPort` 未使用（mixed 入站单端口处理），预留扩展。

---

## 四、文件索引

| 文件 | 职责 |
|---|---|
| `Views/Cards/ProxySettingsCard.xaml` | 连接/断开按钮 UI 绑定 |
| `Views/Cards/ProxySettingsCard.xaml.cs` | 按钮 Click 事件 → ViewModel |
| `ViewModels/ProxyViewModel.cs` | Connect/Disconnect 命令，状态管理 |
| `Services/ProxyService.cs` | sing-box 进程生命周期、系统代理操作 |
| `Services/Parsers/TrojanParser.cs` | 将 ProxyNode 转为 sing-box 出站 JSON |
| `Models/ProxyMode.cs` | System / Local / App 枚举 |

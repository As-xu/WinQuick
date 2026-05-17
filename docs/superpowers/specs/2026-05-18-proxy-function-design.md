# 代理功能设计文档

## 概述

在 MainPanelPage 中实现类似 Clash 的代理管理功能，支持 Trojan 协议（后续可扩展 SS、VMess 等）。用户导入 Clash 兼容 YAML 配置文件后，可浏览、搜索、选择代理节点，一键连接/断开。

---

## 1. UI 布局

自上而下四张卡片，Win11 设置风格（白底圆角，`#0078d4` 强调色）：

1. **代理设置** — 模式切换（系统代理 / 本地端口 / 应用内）+ 连接 / 断开按钮
2. **最近连接** — 最近使用过的节点标签（最多 10 个），点击直接选中该节点并立即发起连接；当前已连接的节点高亮显示
3. **全部节点** — 按国家/地区分组（从国旗 emoji 识别归属），支持搜索过滤，折叠/展开；首次加载默认展开当前选中节点所在组
4. **导入配置** — 底部虚线卡片，拖拽或点击选择 .yaml 文件

---

## 2. 架构分层

```
┌────────────────────────────────────┐
│  UI 层 — MainPanelPage.xaml/.cs    │  ← 数据绑定 + 事件
├────────────────────────────────────┤
│  ViewModel 层 — ProxyViewModel     │  ← Observable 属性 + ICommand
├────────────────────────────────────┤
│  Service 层                        │
│  ├ YamlConfigService               │  ← 解析 / 分组 / 持久化
│  └ ProxyService                    │  ← 进程管理 / 系统代理
├────────────────────────────────────┤
│  外部进程 — sing-box               │  ← Trojan TLS 连接 / 数据转发
└────────────────────────────────────┘
```

### 2.1 UI 层

- 纯展示 + 控件事件绑定，不含业务逻辑
- 通过数据绑定与 ViewModel 交互

### 2.2 ViewModel 层（ProxyViewModel）

- Observable 属性：代理模式、选中节点、连接状态、延迟、节点列表、搜索词
- ICommand：ConnectCommand、DisconnectCommand、ImportCommand、SelectModeCommand
- 持有 Service 引用，响应用户操作，驱动 UI 状态

### 2.3 Service 层

#### YamlConfigService

- 解析 Clash 兼容 YAML → 类型化 `ProxyNode` 列表
- 过滤非代理条目（账号信息、联系方式等）
- 按国旗 emoji 识别国家 → 分组
- YAML 原始文件持久化读写（`%LocalAppData%\WinQuick\configs\`）

#### ProxyService

- sing-box 进程生命周期管理（启动 / 监控 / 停止）
- 根据选中节点 + 代理模式生成 sing-box 临时配置
- Windows 系统代理设置 / 清除（WinAPI）
- 连接状态事件通知

### 2.4 协议扩展机制

通过 `IProxyParser` 接口实现协议扩展：

```
interface IProxyParser {
    string ProtocolType { get; }
    ProxyNode Parse(YamlNode node);
    string GenerateSingBoxConfig(ProxyNode node, int localPort);
}
```

- 每个协议一个 Parser 实现（TrojanParser、SSParser、VMessParser）
- 新增协议只需实现该接口，UI / ViewModel / ProxyService 无需改动

### 2.5 数据模型

```csharp
class ProxyNode {
    string Name;                              // 节点名称
    string Type;                              // "trojan" | "ss" | "vmess"
    string Server;                            // IP 或域名
    int Port;                                 // 端口
    string Country;                           // 从国旗 emoji 提取
    string CountryFlag;                       // 国旗 emoji
    IReadOnlyDictionary<string,string> Extra; // 协议特有字段
}
```

`Extra` 字典存放协议特有字段：
- Trojan: `password`, `sni`, `skip-cert-verify`
- SS: `cipher`, `password`
- VMess: `uuid`, `alterId`, `security`

---

## 3. 持久化

```
%LocalAppData%\WinQuick\
├── configs\                     ← 导入的 YAML 原始文件（可多个）
│   └── Falemon-RZIJDJK.yaml
├── settings.json                ← 用户偏好
└── recent.json                  ← 最近连接历史（最多 10 条）
```

### settings.json

```json
{
  "lastSelectedNode": "🇭🇰 香港 I1 | IEPL、豪华专享 | 3x",
  "proxyMode": "local",
  "localHttpPort": 7890,
  "localSocksPort": 7891,
  "activeConfigFile": "Falemon-RZIJDJK.yaml",
  "autoConnect": false
}
```

### recent.json

```json
[
  {
    "name": "🇭🇰 香港 I1 | IEPL、豪华专享 | 3x",
    "lastConnected": "2026-05-18T15:30:00",
    "connectCount": 12
  }
]
```

---

## 4. 连接流程

```
用户点击「连接」
  → ViewModel.ConnectCommand 执行
  → ProxyService.Connect(selectedNode, proxyMode)
  → YamlConfigService 根据节点生成 sing-box 入站 + 出站配置
  → 写入临时配置文件
  → Process.Start("sing-box.exe", "run -c temp_config.json")
  → 等待 sing-box 启动完成（轮询本地端口）
  → 若 proxyMode == "system" → 调用 WinAPI 设置系统代理为 127.0.0.1:port
  → ViewModel.IsConnected = true
  → 将该节点加入「最近连接」并持久化
```

断开时：
```
用户点击「断开」
  → ProxyService.Disconnect()
  → Kill sing-box 进程
  → 清除系统代理（若之前设置）
  → 清理临时配置文件
  → ViewModel.IsConnected = false
```

---

## 5. sing-box 集成

- sing-box 可执行文件随应用发布，放在安装目录 `Tools\sing-box.exe`
- 每次连接时，WinQuick 生成临时配置文件（含入站端口 + 出站 Trojan 节点），写入 `%Temp%\WinQuick\sing-box\`
- sing-box 以 `run` 子命令启动，进程由 ProxyService 管理
- 断开时 Kill 进程并清理临时配置；异常退出时自动清理

## 6. 文件清单

| 文件 | 说明 |
|------|------|
| `MainPanelPage.xaml` | 代理管理 UI（修改已有） |
| `MainPanelPage.xaml.cs` | 代码后置（修改已有） |
| `ViewModels/ProxyViewModel.cs` | ViewModel，持有状态和命令 |
| `Services/YamlConfigService.cs` | YAML 解析 / 分组 / 持久化 |
| `Services/ProxyService.cs` | sing-box 进程管理 / 系统代理 |
| `Services/IProxyParser.cs` | 协议解析器接口 |
| `Services/Parsers/TrojanParser.cs` | Trojan 协议解析 |
| `Models/ProxyNode.cs` | 代理节点数据模型 |
| `Models/ProxyGroup.cs` | 代理组数据模型 |
| `Models/ProxyMode.cs` | 代理模式枚举 |

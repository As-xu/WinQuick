# 代理功能实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 MainPanelPage 实现可导入 Clash 兼容 YAML、按国家分组选择 Trojan 节点、一键连接/断开的代理管理功能。

**Architecture:** 分层架构 — Models（数据）/ Services（业务 + sing-box 进程管理）/ ViewModels（MVVM 状态+命令）/ UI（WinUI 3 XAML）。通过 `IProxyParser` 接口实现协议扩展，sing-box 作为外部进程处理实际代理连接。

**Tech Stack:** .NET 8, WinUI 3 (Windows App SDK 1.8), YamlDotNet, sing-box, CommunityToolkit.Mvvm

---

### Task 1: 添加 NuGet 包

**Files:**
- Modify: `WinQuick.csproj`

- [ ] **Step 1: 添加 YamlDotNet 和 CommunityToolkit.Mvvm**

编辑 `WinQuick.csproj`，在 `<ItemGroup>` 中添加：

```xml
<PackageReference Include="YamlDotNet" Version="16.3.0" />
<PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.0" />
```

- [ ] **Step 2: 还原包并验证构建**

```bash
dotnet restore && dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add WinQuick.csproj
git commit -m "chore: add YamlDotNet and CommunityToolkit.Mvvm packages"
```

---

### Task 2: 创建数据模型

**Files:**
- Create: `Models/ProxyMode.cs`
- Create: `Models/ProxyNode.cs`
- Create: `Models/ProxyGroup.cs`
- Create: `Helpers/CountryFlagHelper.cs`

- [ ] **Step 1: 创建目录结构**

```bash
mkdir -p Models Services/Parsers ViewModels Helpers
```

- [ ] **Step 2: 创建 ProxyMode 枚举 — `Models/ProxyMode.cs`**

```csharp
namespace WinQuick.Models
{
    public enum ProxyMode
    {
        System,  // 系统代理
        Local,   // 本地端口转发
        App      // 应用内代理
    }
}
```

- [ ] **Step 3: 创建 ProxyNode 模型 — `Models/ProxyNode.cs`**

```csharp
using System.Collections.Generic;

namespace WinQuick.Models
{
    public class ProxyNode
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public int Port { get; set; }
        public string Country { get; set; } = string.Empty;
        public string CountryFlag { get; set; } = string.Empty;
        public Dictionary<string, string> Extra { get; set; } = new();
    }
}
```

- [ ] **Step 4: 创建 ProxyGroup 模型 — `Models/ProxyGroup.cs`**

```csharp
using System.Collections.Generic;

namespace WinQuick.Models
{
    public class ProxyGroup
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public List<string> ProxyNames { get; set; } = new();
    }
}
```

- [ ] **Step 5: 创建 CountryFlagHelper — `Helpers/CountryFlagHelper.cs`**

```csharp
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WinQuick.Helpers
{
    public static class CountryFlagHelper
    {
        private static readonly Dictionary<string, string> FlagToCountry = new()
        {
            ["🇭🇰"] = "香港", ["🇨🇳"] = "台湾", ["🇯🇵"] = "日本",
            ["🇰🇷"] = "韩国", ["🇸🇬"] = "新加坡", ["🇺🇸"] = "美国",
            ["🇬🇧"] = "英国", ["🇫🇷"] = "法国", ["🇩🇪"] = "德国",
            ["🇦🇺"] = "澳洲", ["🇳🇱"] = "荷兰", ["🇮🇳"] = "印度",
            ["🇹🇷"] = "土耳其", ["🇨🇦"] = "加拿大", ["🇷🇺"] = "俄罗斯",
            ["🇲🇾"] = "马来西亚", ["🇹🇭"] = "泰国", ["🇻🇳"] = "越南",
            ["🇵🇭"] = "菲律宾", ["🇦🇷"] = "阿根廷", ["🇲🇽"] = "墨西哥",
            ["🇮🇩"] = "印尼",
        };

        public static (string country, string flag) Extract(string name)
        {
            foreach (var kv in FlagToCountry)
            {
                if (name.Contains(kv.Key))
                    return (kv.Value, kv.Key);
            }
            return ("其他地区", "🌏");
        }
    }
}
```

- [ ] **Step 6: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 7: Commit**

```bash
git add Models/ Helpers/
git commit -m "feat: add proxy data models and country flag helper"
```

---

### Task 3: 创建协议解析器接口和 Trojan 实现

**Files:**
- Create: `Services/IProxyParser.cs`
- Create: `Services/Parsers/TrojanParser.cs`

- [ ] **Step 1: 创建 IProxyParser 接口 — `Services/IProxyParser.cs`**

```csharp
using WinQuick.Models;
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services
{
    public interface IProxyParser
    {
        string ProtocolType { get; }
        ProxyNode Parse(YamlMappingNode yamlNode);
        string GenerateSingBoxOutbound(ProxyNode node, string tag);
    }
}
```

- [ ] **Step 2: 创建 TrojanParser — `Services/Parsers/TrojanParser.cs`**

```csharp
using System.Collections.Generic;
using WinQuick.Helpers;
using WinQuick.Models;
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services.Parsers
{
    public class TrojanParser : IProxyParser
    {
        public string ProtocolType => "trojan";

        public ProxyNode Parse(YamlMappingNode yamlNode)
        {
            var name = yamlNode.GetString("name");
            var (country, flag) = CountryFlagHelper.Extract(name);
            var extra = new Dictionary<string, string>();

            foreach (var key in new[] { "password", "sni", "skip-cert-verify", "udp", "network" })
            {
                var val = yamlNode.GetString(key);
                if (val != null) extra[key] = val;
            }

            return new ProxyNode
            {
                Name = name,
                Type = "trojan",
                Server = yamlNode.GetString("server"),
                Port = int.Parse(yamlNode.GetString("port") ?? "443"),
                Country = country,
                CountryFlag = flag,
                Extra = extra
            };
        }

        public string GenerateSingBoxOutbound(ProxyNode node, string tag)
        {
            var password = node.Extra.GetValueOrDefault("password", "");
            var sni = node.Extra.GetValueOrDefault("sni", node.Server);
            var skipCert = node.Extra.GetValueOrDefault("skip-cert-verify", "false");

            return $@"{{
      ""type"": ""trojan"",
      ""tag"": ""{tag}"",
      ""server"": ""{node.Server}"",
      ""server_port"": {node.Port},
      ""password"": ""{password}"",
      ""tls"": {{
        ""enabled"": true,
        ""server_name"": ""{sni}"",
        ""insecure"": {skipCert.ToLower()}
      }}
    }}";
        }
    }
}
```

需要添加一个 YAML 辅助扩展方法 — 在 `Services/YamlExtensions.cs`：

- [ ] **Step 3: 创建 YAML 扩展方法 — `Services/YamlExtensions.cs`**

```csharp
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services
{
    internal static class YamlExtensions
    {
        public static string? GetString(this YamlMappingNode node, string key)
        {
            return node.Children.TryGetValue(new YamlScalarNode(key), out var value)
                ? ((YamlScalarNode)value).Value
                : null;
        }
    }
}
```

- [ ] **Step 4: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 5: Commit**

```bash
git add Services/
git commit -m "feat: add IProxyParser interface and TrojanParser implementation"
```

---

### Task 4: 创建 YamlConfigService

**Files:**
- Create: `Services/YamlConfigService.cs`

YamlConfigService 负责：解析 Clash YAML → ProxyNode 列表 + ProxyGroup 列表、按国家分组、JSON 持久化。

- [ ] **Step 1: 创建 YamlConfigService — `Services/YamlConfigService.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WinQuick.Models;
using WinQuick.Services.Parsers;
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services
{
    public class YamlConfigService
    {
        private readonly List<IProxyParser> _parsers;
        private readonly string _configDir;
        private readonly string _settingsPath;
        private readonly string _recentPath;

        public List<ProxyNode> Nodes { get; private set; } = new();
        public List<ProxyGroup> Groups { get; private set; } = new();

        public YamlConfigService()
        {
            _parsers = new List<IProxyParser> { new TrojanParser() };
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick");
            _configDir = Path.Combine(appData, "configs");
            _settingsPath = Path.Combine(appData, "settings.json");
            _recentPath = Path.Combine(appData, "recent.json");
            Directory.CreateDirectory(_configDir);
        }

        private IProxyParser? GetParser(string type) =>
            _parsers.FirstOrDefault(p => p.ProtocolType == type);

        public void ImportYaml(string sourcePath)
        {
            var yamlText = File.ReadAllText(sourcePath);
            var yamlStream = new YamlStream();
            yamlStream.Load(new StringReader(yamlText));

            var root = (YamlMappingNode)yamlStream.Documents[0].RootNode;

            // 解析 proxies
            Nodes.Clear();
            if (root.Children.TryGetValue(new YamlScalarNode("proxies"), out var proxiesNode)
                && proxiesNode is YamlSequenceNode proxySeq)
            {
                foreach (var item in proxySeq)
                {
                    if (item is not YamlMappingNode mapping) continue;
                    var type = mapping.GetString("type") ?? "";
                    var name = mapping.GetString("name") ?? "";

                    // 过滤非代理条目（账号信息、联系方式等）
                    if (name.Contains("消息:") || name.Contains("登录账号") ||
                        name.Contains("套餐") || name.Contains("流量") ||
                        name.Contains("联系我们") || name.Contains("电报") ||
                        name.Contains("邮箱") || name.Contains("官网") ||
                        name.Contains("时间") || name.StartsWith("-----"))
                        continue;

                    var parser = GetParser(type);
                    if (parser != null)
                        Nodes.Add(parser.Parse(mapping));
                }
            }

            // 解析 proxy-groups
            Groups.Clear();
            if (root.Children.TryGetValue(new YamlScalarNode("proxy-groups"), out var groupsNode)
                && groupsNode is YamlSequenceNode groupSeq)
            {
                foreach (var item in groupSeq)
                {
                    if (item is not YamlMappingNode gMap) continue;
                    var group = new ProxyGroup
                    {
                        Name = gMap.GetString("name") ?? "",
                        Type = gMap.GetString("type") ?? "",
                        ProxyNames = new List<string>()
                    };
                    if (gMap.Children.TryGetValue(new YamlScalarNode("proxies"), out var pnNode)
                        && pnNode is YamlSequenceNode pnSeq)
                    {
                        group.ProxyNames.AddRange(
                            pnSeq.Select(p => ((YamlScalarNode)p).Value ?? ""));
                    }
                    Groups.Add(group);
                }
            }

            // 持久化原始文件
            var destPath = Path.Combine(_configDir, Path.GetFileName(sourcePath));
            File.Copy(sourcePath, destPath, overwrite: true);
        }

        public Dictionary<string, List<ProxyNode>> GetNodesByCountry()
        {
            return Nodes
                .GroupBy(n => n.Country)
                .OrderBy(g => g.Key == "其他地区" ? 1 : 0)
                .ThenBy(g => g.Key)
                .ToDictionary(g => g.Key, g => g.OrderBy(n => n.Name).ToList());
        }

        public ProxyNode? FindNode(string name) =>
            Nodes.FirstOrDefault(n => n.Name == name);

        // --- 持久化: 设置 ---

        public AppSettings LoadSettings()
        {
            if (!File.Exists(_settingsPath)) return new AppSettings();
            var json = File.ReadAllText(_settingsPath);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }

        public void SaveSettings(AppSettings settings)
        {
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_settingsPath, json);
        }

        // --- 持久化: 最近连接 ---

        public List<RecentEntry> LoadRecent()
        {
            if (!File.Exists(_recentPath)) return new List<RecentEntry>();
            var json = File.ReadAllText(_recentPath);
            return JsonSerializer.Deserialize<List<RecentEntry>>(json) ?? new List<RecentEntry>();
        }

        public void SaveRecent(List<RecentEntry> recent)
        {
            var json = JsonSerializer.Serialize(recent, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_recentPath, json);
        }

        public void AddRecent(string nodeName)
        {
            var recent = LoadRecent();
            var existing = recent.FirstOrDefault(r => r.Name == nodeName);
            if (existing != null)
            {
                existing.LastConnected = DateTime.Now;
                existing.ConnectCount++;
            }
            else
            {
                recent.Insert(0, new RecentEntry { Name = nodeName, LastConnected = DateTime.Now, ConnectCount = 1 });
            }
            // 保持最新在前的顺序，最多 10 条
            recent = recent.OrderByDescending(r => r.LastConnected).Take(10).ToList();
            SaveRecent(recent);
        }
    }

    // 内嵌辅助类型（后续可移到 Models）

    public class AppSettings
    {
        public string LastSelectedNode { get; set; } = string.Empty;
        public string ProxyMode { get; set; } = "local";
        public int LocalHttpPort { get; set; } = 7890;
        public int LocalSocksPort { get; set; } = 7891;
        public string ActiveConfigFile { get; set; } = string.Empty;
        public bool AutoConnect { get; set; } = false;
    }

    public class RecentEntry
    {
        public string Name { get; set; } = string.Empty;
        public DateTime LastConnected { get; set; }
        public int ConnectCount { get; set; }
    }
}
```

- [ ] **Step 2: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Services/
git commit -m "feat: add YamlConfigService with YAML parsing and persistence"
```

---

### Task 5: 创建 ProxyService

**Files:**
- Create: `Services/ProxyService.cs`

ProxyService 负责：管理 sing-box 进程生命周期、生成临时配置、设置/清除系统代理。

- [ ] **Step 1: 创建 ProxyService — `Services/ProxyService.cs`**

```csharp
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WinQuick.Models;

namespace WinQuick.Services
{
    public class ProxyService : IDisposable
    {
        private readonly string _singBoxPath;
        private readonly string _tempDir;
        private Process? _process;
        private readonly YamlConfigService _configService;

        public bool IsConnected { get; private set; }
        public ProxyMode CurrentMode { get; private set; }
        public event Action<bool>? ConnectionStateChanged;

        public ProxyService(YamlConfigService configService)
        {
            _configService = configService;
            _singBoxPath = Path.Combine(AppContext.BaseDirectory, "Tools", "sing-box.exe");
            _tempDir = Path.Combine(Path.GetTempPath(), "WinQuick", "sing-box");
            Directory.CreateDirectory(_tempDir);
        }

        public async Task<bool> Connect(ProxyNode node, ProxyMode mode, int httpPort = 7890, int socksPort = 7891)
        {
            if (IsConnected) await Disconnect();

            try
            {
                var configPath = GenerateSingBoxConfig(node, mode, httpPort, socksPort);

                _process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = _singBoxPath,
                        Arguments = $"run -c \"{configPath}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    },
                    EnableRaisingEvents = true
                };

                _process.Exited += (_, _) =>
                {
                    IsConnected = false;
                    ConnectionStateChanged?.Invoke(false);
                };

                _process.Start();

                // 等待 sing-box 启动完成（简单延迟 + 检查进程是否存活）
                await Task.Delay(1500);
                if (_process.HasExited)
                {
                    var error = await _process.StandardError.ReadToEndAsync();
                    throw new Exception($"sing-box 启动失败: {error}");
                }

                CurrentMode = mode;
                IsConnected = true;

                if (mode == ProxyMode.System)
                    SetSystemProxy(true, httpPort);

                _configService.AddRecent(node.Name);
                ConnectionStateChanged?.Invoke(true);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Connect failed: {ex.Message}");
                await Disconnect();
                return false;
            }
        }

        public async Task Disconnect()
        {
            if (_process is { HasExited: false })
            {
                _process.Kill();
                await Task.Delay(300); // 等待进程退出
            }

            if (CurrentMode == ProxyMode.System)
                SetSystemProxy(false);

            IsConnected = false;
            CurrentMode = ProxyMode.System;
            _process?.Dispose();
            _process = null;

            // 清理临时配置
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
            Directory.CreateDirectory(_tempDir);

            ConnectionStateChanged?.Invoke(false);
        }

        private string GenerateSingBoxConfig(ProxyNode node, ProxyMode mode, int httpPort, int socksPort)
        {
            var parser = new Parsers.TrojanParser(); // 先硬编码，后续改为从注册表查找
            var outbound = parser.GenerateSingBoxOutbound(node, "proxy");

            var config = $@"{{
  ""log"": {{ ""level"": ""warn"" }},
  ""inbounds"": [
    {{
      ""type"": ""mixed"",
      ""tag"": ""mixed-in"",
      ""listen"": ""127.0.0.1"",
      ""listen_port"": {httpPort},
      ""set_system_proxy"": {(mode == ProxyMode.System ? "true" : "false")}
    }}
  ],
  ""outbounds"": [
    {outbound},
    {{
      ""type"": ""direct"",
      ""tag"": ""direct""
    }}
  ],
  ""route"": {{
    ""rules"": [],
    ""final"": ""proxy""
  }}
}}";

            var configPath = Path.Combine(_tempDir, "config.json");
            File.WriteAllText(configPath, config);
            return configPath;
        }

        // --- 系统代理 WinAPI ---

        [DllImport("wininet.dll", SetLastError = true)]
        private static extern bool InternetSetOption(
            IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

        private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        private const int INTERNET_OPTION_REFRESH = 37;

        private void SetSystemProxy(bool enable, int port = 7890)
        {
            // 通过修改注册表设置系统代理
            var keyPath = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
            var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            if (key == null) return;

            if (enable)
            {
                key.SetValue("ProxyEnable", 1);
                key.SetValue("ProxyServer", $"127.0.0.1:{port}");
            }
            else
            {
                key.SetValue("ProxyEnable", 0);
                key.SetValue("ProxyServer", "");
            }
            key.Close();

            // 通知系统刷新代理设置
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }

        public void Dispose()
        {
            _process?.Kill();
            _process?.Dispose();
        }
    }
}
```

- [ ] **Step 2: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add Services/
git commit -m "feat: add ProxyService with sing-box process management and system proxy"
```

---

### Task 6: 创建 ProxyViewModel

**Files:**
- Create: `ViewModels/ProxyViewModel.cs`

- [ ] **Step 1: 创建 ProxyViewModel — `ViewModels/ProxyViewModel.cs`**

```csharp
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinQuick.Models;
using WinQuick.Services;

namespace WinQuick.ViewModels
{
    public partial class ProxyViewModel : ObservableObject
    {
        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;

        // --- Observable 属性 ---

        [ObservableProperty]
        private ObservableCollection<RecentEntry> _recentNodes = new();

        [ObservableProperty]
        private ObservableCollection<CountryGroup> _countryGroups = new();

        [ObservableProperty]
        private ObservableCollection<CountryGroup> _filteredGroups = new();

        [ObservableProperty]
        private ProxyMode _selectedMode = ProxyMode.Local;

        [ObservableProperty]
        private ProxyNode? _selectedNode;

        [ObservableProperty]
        private bool _isConnected;

        [ObservableProperty]
        private string _statusText = "未连接";

        [ObservableProperty]
        private string _searchText = string.Empty;

        [ObservableProperty]
        private string _currentConfigFile = string.Empty;

        [ObservableProperty]
        private bool _hasConfig;

        [ObservableProperty]
        private int _nodeCount;

        public ProxyViewModel(YamlConfigService configService, ProxyService proxyService)
        {
            _configService = configService;
            _proxyService = proxyService;

            _proxyService.ConnectionStateChanged += state =>
            {
                IsConnected = state;
                StatusText = state ? "已连接" : "未连接";
            };

            // 加载历史设置
            var settings = _configService.LoadSettings();
            SelectedMode = Enum.TryParse<ProxyMode>(settings.ProxyMode, out var mode) ? mode : ProxyMode.Local;

            RecentNodes = new ObservableCollection<RecentEntry>(_configService.LoadRecent());
        }

        // --- 公开方法（供 code-behind 和 x:Bind 调用）---

        public async Task ImportYamlFile(string filePath)
        {
            _configService.ImportYaml(filePath);
            CurrentConfigFile = System.IO.Path.GetFileName(filePath);
            HasConfig = true;
            NodeCount = _configService.Nodes.Count;

            RefreshGroupedNodes();
            RefreshRecent();

            var settings = _configService.LoadSettings();
            if (!string.IsNullOrEmpty(settings.LastSelectedNode))
            {
                SelectedNode = _configService.FindNode(settings.LastSelectedNode);
            }
        }

        [RelayCommand]
        public async Task Connect()
        {
            if (SelectedNode == null) return;

            var settings = _configService.LoadSettings();
            var success = await _proxyService.Connect(
                SelectedNode, SelectedMode, settings.LocalHttpPort, settings.LocalSocksPort);

            if (success)
            {
                settings.LastSelectedNode = SelectedNode.Name;
                settings.ProxyMode = SelectedMode.ToString().ToLower();
                _configService.SaveSettings(settings);
                RefreshRecent();
            }
        }

        [RelayCommand]
        public async Task Disconnect()
        {
            await _proxyService.Disconnect();
        }

        [RelayCommand]
        public async Task QuickConnect(RecentEntry entry)
        {
            var node = _configService.FindNode(entry.Name);
            if (node == null) return;
            SelectedNode = node;
            await Connect();
        }

        partial void OnSearchTextChanged(string value)
        {
            FilterGroups();
        }

        // --- 辅助 ---

        private void RefreshGroupedNodes()
        {
            var groups = _configService.GetNodesByCountry()
                .Select(kv => new CountryGroup(kv.Key, kv.Value))
                .ToList();
            CountryGroups = new ObservableCollection<CountryGroup>(groups);
            FilterGroups();
        }

        private void FilterGroups()
        {
            if (string.IsNullOrWhiteSpace(SearchText))
            {
                FilteredGroups = new ObservableCollection<CountryGroup>(CountryGroups);
                return;
            }

            var filtered = CountryGroups
                .Select(g => new CountryGroup(g.Country,
                    g.Nodes.Where(n => n.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList()))
                .Where(g => g.Nodes.Count > 0)
                .ToList();
            FilteredGroups = new ObservableCollection<CountryGroup>(filtered);
        }

        private void RefreshRecent()
        {
            RecentNodes = new ObservableCollection<RecentEntry>(_configService.LoadRecent());
        }
    }

    // 辅助 UI 模型
    public class CountryGroup
    {
        public string Country { get; }
        public string Flag => Nodes.FirstOrDefault()?.CountryFlag ?? "🌏";
        public List<ProxyNode> Nodes { get; }
        public int NodeCount => Nodes.Count;
        public bool IsExpanded { get; set; } = false;

        public CountryGroup(string country, List<ProxyNode> nodes)
        {
            Country = country;
            Nodes = nodes;
        }
    }
}
```

- [ ] **Step 2: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add ViewModels/
git commit -m "feat: add ProxyViewModel with commands and observable state"
```

---

### Task 7: 更新 MainPanelPage UI

**Files:**
- Modify: `MainPanelPage.xaml`
- Modify: `MainPanelPage.xaml.cs`

- [ ] **Step 1: 替换 MainPanelPage.xaml 内容**

添加 xmlns 引用（`helpers`、`viewmodels`、`models`）并在 Page.Resources 中注册 EnumToBoolConverter：

```xml
<?xml version="1.0" encoding="utf-8" ?>
<Page
    mc:Ignorable="d"
    x:Class="WinQuick.MainPanelPage"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
    xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:helpers="using:WinQuick.Helpers"
    xmlns:viewmodels="using:WinQuick.ViewModels"
    xmlns:models="using:WinQuick.Models"
    xmlns:services="using:WinQuick.Services">

    <Page.Resources>
        <helpers:EnumToBoolConverter x:Key="EnumToBoolConverter" />
    </Page.Resources>

    <!--  三列居中布局  -->
    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*" />
            <ColumnDefinition Width="10000*" MaxWidth="1048" />
            <ColumnDefinition Width="*" />
        </Grid.ColumnDefinitions>

        <ScrollViewer Grid.Column="1" HorizontalScrollBarVisibility="Disabled">
            <StackPanel Margin="24,36,24,0">

                <!--  页面标题  -->
                <TextBlock
                    Margin="0,0,0,24"
                    Style="{StaticResource TitleTextBlockStyle}"
                    Text="主面板" />

                <!--  卡片 1: 代理设置  -->
                <Grid
                    Margin="0,0,0,12"
                    Padding="16,16"
                    Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                    BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                    BorderThickness="1"
                    CornerRadius="8">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="Auto" />
                    </Grid.RowDefinitions>
                    <TextBlock
                        Grid.Row="0"
                        Margin="0,0,0,12"
                        Text="代理设置"
                        Style="{StaticResource BodyStrongTextBlockStyle}" />
                    <Grid Grid.Row="1">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="Auto" />
                        </Grid.ColumnDefinitions>
                        <!--  模式切换 RadioButton 组  -->
                        <StackPanel Orientation="Horizontal" Spacing="6">
                            <RadioButton Content="系统代理" Tag="System" Click="OnModeChanged"
                                         IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=System, Mode=TwoWay}" />
                            <RadioButton Content="本地端口" Tag="Local" Click="OnModeChanged"
                                         IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=Local, Mode=TwoWay}" />
                            <RadioButton Content="应用内" Tag="App" Click="OnModeChanged"
                                         IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=App, Mode=TwoWay}" />
                        </StackPanel>
                        <!--  连接 / 断开按钮  -->
                        <StackPanel Grid.Column="1" Orientation="Horizontal" Spacing="8">
                            <Button Content="连接" Click="OnConnectClick"
                                    IsEnabled="{x:Bind ViewModel.HasConfig, Mode=OneWay}" />
                            <Button Content="断开" Click="OnDisconnectClick"
                                    IsEnabled="{x:Bind ViewModel.IsConnected, Mode=OneWay}" />
                        </StackPanel>
                    </Grid>
                </Grid>

                <!--  状态提示条  -->
                <Border
                    Margin="0,0,0,12" Padding="12,8" CornerRadius="6"
                    Background="{ThemeResource AccentFillColorDefaultBrush}">
                    <TextBlock
                        Text="{x:Bind ViewModel.StatusText, Mode=OneWay}"
                        Foreground="{ThemeResource TextOnAccentFillColorPrimaryBrush}" />
                </Border>

                <!--  卡片 2: 最近连接  -->
                <Grid
                    Margin="0,0,0,12"
                    Padding="16,16"
                    Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                    BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                    BorderThickness="1"
                    CornerRadius="8">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="Auto" />
                    </Grid.RowDefinitions>
                    <TextBlock
                        Grid.Row="0"
                        Margin="0,0,0,8"
                        Text="最近连接"
                        Style="{StaticResource BodyStrongTextBlockStyle}" />
                    <!--  最近连接标签列表：水平排列，点击触发 OnRecentClick  -->
                    <ListView
                        Grid.Row="1"
                        ItemsSource="{x:Bind ViewModel.RecentNodes, Mode=OneWay}"
                        SelectionMode="None"
                        ScrollViewer.HorizontalScrollBarVisibility="Auto">
                        <ListView.ItemsPanel>
                            <ItemsPanelTemplate>
                                <StackPanel Orientation="Horizontal" Spacing="8" />
                            </ItemsPanelTemplate>
                        </ListView.ItemsPanel>
                        <ListView.ItemTemplate>
                            <DataTemplate x:DataType="services:RecentEntry">
                                <Button Content="{x:Bind Name}" Click="OnRecentClick"
                                        Padding="10,6" />
                            </DataTemplate>
                        </ListView.ItemTemplate>
                    </ListView>
                </Grid>

                <!--  卡片 3: 全部节点  -->
                <Grid
                    Margin="0,0,0,12"
                    Padding="16,16"
                    Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                    BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                    BorderThickness="1"
                    CornerRadius="8">
                    <Grid.RowDefinitions>
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="Auto" />
                        <RowDefinition Height="*" MaxHeight="400" />
                    </Grid.RowDefinitions>
                    <StackPanel Grid.Row="0" Orientation="Horizontal" Spacing="12" Margin="0,0,0,12">
                        <TextBlock Text="全部节点" Style="{StaticResource BodyStrongTextBlockStyle}" />
                        <TextBlock
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                            Style="{StaticResource CaptionTextBlockStyle}">
                            <Run Text="{x:Bind ViewModel.NodeCount, Mode=OneWay}" />
                            <Run Text=" 个节点" />
                        </TextBlock>
                    </StackPanel>
                    <TextBox
                        Grid.Row="1"
                        PlaceholderText="搜索节点..."
                        Text="{x:Bind ViewModel.SearchText, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"
                        Margin="0,0,0,12" />
                    <!--  分组节点列表  -->
                    <ListView
                        Grid.Row="2"
                        ItemsSource="{x:Bind ViewModel.FilteredGroups, Mode=OneWay}"
                        SelectionMode="None">
                        <ListView.ItemTemplate>
                            <DataTemplate x:DataType="viewmodels:CountryGroup">
                                <StackPanel>
                                    <!--  国家组标题  -->
                                    <TextBlock
                                        Style="{StaticResource BodyStrongTextBlockStyle}"
                                        Margin="0,8,0,4">
                                        <Run Text="{x:Bind Flag}" />
                                        <Run Text="  " />
                                        <Run Text="{x:Bind Country}" />
                                        <Run Text=" (" />
                                        <Run Text="{x:Bind NodeCount}" />
                                        <Run Text=")" />
                                    </TextBlock>
                                    <!--  组内节点  -->
                                    <ListView
                                        ItemsSource="{x:Bind Nodes}"
                                        SelectionMode="Single"
                                        SelectionChanged="OnNodeSelected">
                                        <ListView.ItemTemplate>
                                            <DataTemplate x:DataType="models:ProxyNode">
                                                <Grid Padding="12,8" ColumnSpacing="12">
                                                    <Grid.ColumnDefinitions>
                                                        <ColumnDefinition Width="*" />
                                                        <ColumnDefinition Width="Auto" />
                                                    </Grid.ColumnDefinitions>
                                                    <StackPanel Grid.Column="0">
                                                        <TextBlock Text="{x:Bind Name}" />
                                                        <TextBlock
                                                            Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                                                            Style="{StaticResource CaptionTextBlockStyle}">
                                                            <Run Text="{x:Bind Type}" />
                                                            <Run Text=" · " />
                                                            <Run Text="{x:Bind Server}" />
                                                            <Run Text=":" />
                                                            <Run Text="{x:Bind Port}" />
                                                        </TextBlock>
                                                    </StackPanel>
                                                    <TextBlock
                                                        Grid.Column="1"
                                                        Text="{x:Bind CountryFlag}"
                                                        VerticalAlignment="Center" />
                                                </Grid>
                                            </DataTemplate>
                                        </ListView.ItemTemplate>
                                    </ListView>
                                </StackPanel>
                            </DataTemplate>
                        </ListView.ItemTemplate>
                    </ListView>
                </Grid>

                <!--  卡片 4: 导入配置（底部虚线卡片）  -->
                <Grid
                    Margin="0,0,0,12"
                    Padding="16,20"
                    Background="{ThemeResource CardBackgroundFillColorDefaultBrush}"
                    BorderBrush="{ThemeResource CardStrokeColorDefaultBrush}"
                    BorderThickness="1"
                    CornerRadius="8">
                    <StackPanel HorizontalAlignment="Center" Spacing="8">
                        <TextBlock
                            Text="导入配置"
                            Style="{StaticResource BodyStrongTextBlockStyle}"
                            HorizontalAlignment="Center" />
                        <TextBlock
                            Text="点击选择 Clash 兼容 .yaml 文件"
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                            Style="{StaticResource CaptionTextBlockStyle}"
                            HorizontalAlignment="Center" />
                        <Button Content="选择文件" Click="OnImportClick" HorizontalAlignment="Center" />
                        <TextBlock
                            Text="{x:Bind ViewModel.CurrentConfigFile, Mode=OneWay}"
                            Foreground="{ThemeResource TextFillColorTertiaryBrush}"
                            Style="{StaticResource CaptionTextBlockStyle}"
                            HorizontalAlignment="Center" />
                    </StackPanel>
                </Grid>

            </StackPanel>
        </ScrollViewer>
    </Grid>
</Page>
```

- [ ] **Step 2: 创建 EnumToBoolConverter — `Helpers/EnumToBoolConverter.cs`**

RadioButton IsChecked 绑定到枚举值需要转换器：

```csharp
using System;
using Microsoft.UI.Xaml.Data;

namespace WinQuick.Helpers
{
    public class EnumToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
        {
            return value?.ToString() == parameter?.ToString();
        }

        public object ConvertBack(object value, Type targetType, object parameter, string language)
        {
            if (value is true && parameter is string s)
                return Enum.Parse(targetType, s);
            return null!;
        }
    }
}
```

- [ ] **Step 3: 更新 MainPanelPage.xaml.cs**

```csharp
using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Helpers;
using WinQuick.Services;
using WinQuick.ViewModels;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace WinQuick
{
    public sealed partial class MainPanelPage : Page
    {
        public ProxyViewModel ViewModel { get; }

        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;

        public MainPanelPage()
        {
            InitializeComponent();

            _configService = new YamlConfigService();
            _proxyService = new ProxyService(_configService);
            ViewModel = new ProxyViewModel(_configService, _proxyService);

            // 启动时加载已有配置
            var settings = _configService.LoadSettings();
            if (!string.IsNullOrEmpty(settings.ActiveConfigFile))
            {
                var configPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WinQuick", "configs", settings.ActiveConfigFile);
                if (System.IO.File.Exists(configPath))
                    _ = ViewModel.ImportYamlFile(configPath);
            }
        }

        // 模式切换 RadioButton 事件
        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
                ViewModel.SelectedMode = Enum.Parse<Models.ProxyMode>(tag);
        }

        // 导入 YAML 文件选择器
        private async void OnImportClick(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();
            var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
            InitializeWithWindow.Initialize(picker, hwnd);
            picker.FileTypeFilter.Add(".yaml");
            picker.FileTypeFilter.Add(".yml");
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            var file = await picker.PickSingleFileAsync();
            if (file != null)
                await ViewModel.ImportYamlFile(file.Path);
        }

        // 点击「最近连接」标签
        private async void OnRecentClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is RecentEntry entry)
                await ViewModel.QuickConnect(entry);
        }

        // 节点选中变化
        private void OnNodeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ListView lv && lv.SelectedItem is Models.ProxyNode node)
                ViewModel.SelectedNode = node;
        }

        // 连接按钮
        private async void OnConnectClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.Connect();
        }

        // 断开按钮
        private async void OnDisconnectClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.Disconnect();
        }

        // 保留原有的占位对话框
        private async void OnModifyProxyClick(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = "提示",
                Content = "helloworld",
                CloseButtonText = "确定",
                XamlRoot = Content.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }
}
```

- [ ] **Step 4: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 5: Commit**

```bash
git add MainPanelPage.xaml MainPanelPage.xaml.cs Helpers/
git commit -m "feat: update MainPanelPage with proxy UI and ViewModel wiring"
```

---

### Task 8: 暴露 MainWindow 静态引用（供文件选择器使用）

**Files:**
- Modify: `App.xaml.cs`

文件选择器 `FileOpenPicker` 需要窗口句柄，在 `App.xaml.cs` 中暴露静态引用。

- [ ] **Step 1: 修改 App.xaml.cs**

```csharp
using Microsoft.UI.Xaml;

namespace WinQuick
{
    public partial class App : Application
    {
        private Window? _window;
        public static Window? MainWindow { get; private set; }

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            MainWindow = new MainWindow();
            _window = MainWindow;
            MainWindow.Activate();
        }
    }
}
```

- [ ] **Step 2: 验证构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors

- [ ] **Step 3: Commit**

```bash
git add App.xaml.cs
git commit -m "feat: expose MainWindow static reference for file picker"
```

---

### Task 9: 最终验证和提交

- [ ] **Step 1: 完整构建**

```bash
dotnet build -c Debug
```
Expected: 0 errors, 0 warnings

- [ ] **Step 2: 验证所有新文件存在**

```bash
ls -la Models/ Services/ ViewModels/ Helpers/
```

- [ ] **Step 3: Commit**

```bash
git add -A
git commit -m "feat: complete proxy function implementation"
```

---

## 依赖关系图

```
Task 1 (NuGet)
   ↓
Task 2 (Models + Helpers)
   ↓
Task 3 (IProxyParser + TrojanParser)
   ↓
Task 4 (YamlConfigService)
   ↓
Task 5 (ProxyService)
   ↓
Task 6 (ProxyViewModel)
   ↓
Task 7 (MainPanelPage UI)
   ↓
Task 8 (File picker wiring)
   ↓
Task 9 (Final verification)
```

## 注意事项

1. **sing-box 可执行文件** 需要手动放置到 `Tools/sing-box.exe`（相对于输出目录），本计划不包含下载逻辑
2. **CountryGroup 的展开/折叠** 在 Task 7 的 XAML 中是静态的，后续可优化为交互式折叠
3. **应用内代理模式** 的连接行为与本地端口模式相同（启动 sing-box 但不设置系统代理），差异仅在于谁使用代理端口
4. **Extra 字段解析** 已覆盖 Trojan 的核心字段（password、sni、skip-cert-verify），后续协议扩展在对应 Parser 中解析各自字段

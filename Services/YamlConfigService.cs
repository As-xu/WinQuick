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
    // YAML 配置服务：解析 Clash 兼容配置、按国家分组节点、JSON 持久化（设置 + 最近连接）
    public class YamlConfigService
    {
        private readonly List<IProxyParser> _parsers;       // 已注册的协议解析器（后续可添加 SSParser 等）
        private readonly string _configDir;                  // YAML 原始文件存储目录
        private readonly string _settingsPath;               // 用户设置 JSON 路径
        private readonly string _recentPath;                 // 最近连接历史 JSON 路径

        public List<ProxyNode> Nodes { get; private set; } = new();
        public List<ProxyGroup> Groups { get; private set; } = new();

        public YamlConfigService()
        {
            // 注册所有协议解析器（新增协议在此添加）
            _parsers = new List<IProxyParser> { new TrojanParser() };
            var appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick");
            _configDir = Path.Combine(appData, "configs");
            _settingsPath = Path.Combine(appData, "settings.json");
            _recentPath = Path.Combine(appData, "recent.json");
            Directory.CreateDirectory(_configDir);
        }

        // 根据协议类型字符串查找对应的解析器
        private IProxyParser? GetParser(string type) =>
            _parsers.FirstOrDefault(p => p.ProtocolType == type);

        // 导入 Clash 兼容 YAML：解析节点 + 代理组 → 过滤无效条目 → 持久化原始文件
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

        // 按国家分组节点，"其他地区"排最后，其余按字母序
        public Dictionary<string, List<ProxyNode>> GetNodesByCountry()
        {
            return Nodes
                .GroupBy(n => n.Country)
                .OrderBy(g => g.Key == "其他地区" ? 1 : 0)
                .ThenBy(g => g.Key)
                .ToDictionary(g => g.Key, g => g.OrderBy(n => n.Name).ToList());
        }

        // 根据名称查找节点
        public ProxyNode? FindNode(string name) =>
            Nodes.FirstOrDefault(n => n.Name == name);

        // ==================== 持久化: 用户设置 ====================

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

        // ==================== 持久化: 最近连接 ====================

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

        // 将节点加入最近连接列表（已存在则更新计数和时间，最多保留 10 条）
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

    // 用户设置（持久化到 %LocalAppData%\WinQuick\settings.json）
    public class AppSettings
    {
        public string LastSelectedNode { get; set; } = string.Empty;   // 上次选中节点
        public string ProxyMode { get; set; } = "local";              // 代理模式: system / local / app
        public int LocalHttpPort { get; set; } = 7890;               // 本地 HTTP 代理端口
        public int LocalSocksPort { get; set; } = 7891;              // 本地 SOCKS5 代理端口
        public string ActiveConfigFile { get; set; } = string.Empty;  // 当前使用的 YAML 文件名
        public bool AutoConnect { get; set; } = false;               // 启动时是否自动连接
    }

    // 最近连接历史条目（持久化到 %LocalAppData%\WinQuick\recent.json）
    public class RecentEntry
    {
        public string Name { get; set; } = string.Empty;              // 节点名称
        public DateTime LastConnected { get; set; }                   // 最后连接时间
        public int ConnectCount { get; set; }                         // 累计连接次数
    }
}

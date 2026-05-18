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

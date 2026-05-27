using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WinQuick.Models;
using WinQuick.Services.Logging;
using WinQuick.Services.Parsers;
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services
{
    // YAML 配置服务：解析 Clash 兼容配置、按国家分组节点、持久化原始文件
    public class YamlConfigService
    {
        private readonly List<IProxyParser> _parsers;
        private readonly string _configDir;
        private readonly ILogger? _logger;

        public List<ProxyNode> Nodes { get; private set; } = new();
        public List<ProxyGroup> Groups { get; private set; } = new();

        public YamlConfigService(ILogger? logger = null)
        {
            _logger = logger;
            _parsers = new List<IProxyParser> { new TrojanParser() };
            _configDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick", "configs");
            Directory.CreateDirectory(_configDir);
        }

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
            int filteredCount = 0;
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
                    {
                        filteredCount++;
                        continue;
                    }

                    var parser = GetParser(type);
                    if (parser != null)
                        Nodes.Add(parser.Parse(mapping));
                    else
                        _logger?.Warn($"Unknown protocol type '{type}' for node '{name}'");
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

            _logger?.Info($"YAML parsed: {Nodes.Count} nodes, {Groups.Count} groups, {filteredCount} filtered");

            // 持久化原始文件（跳过同路径复制，避免 IOException）
            var destPath = Path.Combine(_configDir, Path.GetFileName(sourcePath));
            if (!string.Equals(sourcePath, destPath, StringComparison.OrdinalIgnoreCase))
                File.Copy(sourcePath, destPath, overwrite: true);
        }

        // 按国家分组节点：香港排第一，其他国家排最后，其余按字母序
        public Dictionary<string, List<ProxyNode>> GetNodesByCountry()
        {
            return Nodes
                .GroupBy(n => n.Country)
                .OrderBy(g => g.Key == "香港" ? 0 : g.Key == "其他国家" ? 2 : 1)
                .ThenBy(g => g.Key)
                .ToDictionary(g => g.Key, g => g.OrderBy(n => n.Name).ToList());
        }

        // 根据名称查找节点
        public ProxyNode? FindNode(string name) =>
            Nodes.FirstOrDefault(n => n.Name == name);
    }
}

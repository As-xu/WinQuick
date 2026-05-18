using System.Collections.Generic;
using WinQuick.Helpers;
using WinQuick.Models;
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services.Parsers
{
    // Trojan 协议解析器：解析 YAML 中的 Trojan 节点 → ProxyNode，并生成 sing-box 出站配置
    public class TrojanParser : IProxyParser
    {
        public string ProtocolType => "trojan";

        public ProxyNode Parse(YamlMappingNode yamlNode)
        {
            // 必填字段：name, server, port
            var name = yamlNode.GetString("name")!;
            var (country, flag) = CountryFlagHelper.Extract(name);
            var extra = new Dictionary<string, string>();

            // 提取 Trojan 特有字段，存入 Extra 字典
            foreach (var key in new[] { "password", "sni", "skip-cert-verify", "udp", "network" })
            {
                var val = yamlNode.GetString(key);
                if (val != null) extra[key] = val;
            }

            return new ProxyNode
            {
                Name = name,
                Type = "trojan",
                Server = yamlNode.GetString("server")!,
                Port = int.Parse(yamlNode.GetString("port") ?? "443"),
                Country = country,
                CountryFlag = flag,
                Extra = extra
            };
        }

        // 生成 sing-box Trojan 出站配置 JSON（TLS 加密 + 密码认证）
        public string GenerateSingBoxOutbound(ProxyNode node, string tag)
        {
            var password = node.Extra.GetValueOrDefault("password", "");
            var sni = node.Extra.GetValueOrDefault("sni", node.Server);     // TLS SNI，若无则用服务器地址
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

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
            var name = yamlNode.GetString("name")!;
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
                Server = yamlNode.GetString("server")!,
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

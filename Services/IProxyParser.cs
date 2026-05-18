using WinQuick.Models;
using YamlDotNet.RepresentationModel;

namespace WinQuick.Services
{
    // 协议解析器接口（策略模式），新增协议只需实现此接口，UI / ViewModel / ProxyService 无需改动
    public interface IProxyParser
    {
        string ProtocolType { get; }                                  // 协议标识，如 "trojan"
        ProxyNode Parse(YamlMappingNode yamlNode);                    // 从 YAML 节点解析为统一 ProxyNode
        string GenerateSingBoxOutbound(ProxyNode node, string tag);   // 生成 sing-box 出站 JSON 配置
    }
}

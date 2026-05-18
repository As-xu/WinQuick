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

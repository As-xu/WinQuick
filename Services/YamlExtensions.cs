using YamlDotNet.RepresentationModel;

namespace WinQuick.Services
{
    // YAML 辅助扩展：从 YamlMappingNode 安全提取字符串值，key 不存在时返回 null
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

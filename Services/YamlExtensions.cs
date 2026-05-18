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

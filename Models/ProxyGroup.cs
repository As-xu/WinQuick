using System.Collections.Generic;

namespace WinQuick.Models
{
    // 代理组（对应 YAML proxy-groups），Name 为组名，ProxyNames 为该组包含的节点名列表
    public class ProxyGroup
    {
        public string Name { get; set; } = string.Empty;           // 组名，如 "🚀 节点选择"
        public string Type { get; set; } = string.Empty;           // 组类型，如 "select" / "url-test"
        public List<string> ProxyNames { get; set; } = new();      // 该组包含的节点名称列表
    }
}

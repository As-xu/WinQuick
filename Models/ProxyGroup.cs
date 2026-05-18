using System.Collections.Generic;

namespace WinQuick.Models
{
    public class ProxyGroup
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public List<string> ProxyNames { get; set; } = new();
    }
}

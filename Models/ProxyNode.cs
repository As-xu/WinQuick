using System.Collections.Generic;

namespace WinQuick.Models
{
    public class ProxyNode
    {
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Server { get; set; } = string.Empty;
        public int Port { get; set; }
        public string Country { get; set; } = string.Empty;
        public string CountryFlag { get; set; } = string.Empty;
        public Dictionary<string, string> Extra { get; set; } = new();
    }
}

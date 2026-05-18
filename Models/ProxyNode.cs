using System.Collections.Generic;

namespace WinQuick.Models
{
    // 代理节点（协议无关），Extra 字典存放协议特有字段以实现可扩展
    public class ProxyNode
    {
        public string Name { get; set; } = string.Empty;           // 节点名称，如 "🇭🇰 香港 I1 | IEPL"
        public string Type { get; set; } = string.Empty;           // 协议类型，如 "trojan" / "ss" / "vmess"
        public string Server { get; set; } = string.Empty;         // 服务器 IP 或域名
        public int Port { get; set; }                              // 端口
        public string Country { get; set; } = string.Empty;        // 从国旗 emoji 提取的国家名
        public string CountryFlag { get; set; } = string.Empty;    // 国旗 emoji
        // 协议特有字段：Trojan → password / sni / skip-cert-verify；SS → cipher / password
        public Dictionary<string, string> Extra { get; set; } = new();
    }
}

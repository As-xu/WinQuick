namespace WinQuick.Models
{
    // 用户设置模型，持久化到 %LocalAppData%\WinQuick\settings.json
    public class AppSettings
    {
        public string LastSelectedNode { get; set; } = string.Empty;   // 上次选中节点名称
        public string ProxyMode { get; set; } = "local";               // 代理模式：system / local / app
        public int LocalHttpPort { get; set; } = 7890;                // 本地 HTTP 代理端口
        public int LocalSocksPort { get; set; } = 7891;              // 本地 SOCKS5 代理端口
        public string ActiveConfigFile { get; set; } = string.Empty;   // 当前使用的 YAML 配置文件名
        public bool AutoConnect { get; set; } = false;                 // 启动时是否自动连接
    }
}

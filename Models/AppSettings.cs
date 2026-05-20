namespace WinQuick.Models
{
    public class AppSettings
    {
        public string LastSelectedNode { get; set; } = string.Empty;
        public string ProxyMode { get; set; } = "local";
        public int LocalHttpPort { get; set; } = 7890;
        public int LocalSocksPort { get; set; } = 7891;
        public string ActiveConfigFile { get; set; } = string.Empty;
        public bool AutoConnect { get; set; } = false;
    }
}

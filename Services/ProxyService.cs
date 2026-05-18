using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WinQuick.Models;
using WinQuick.Services.Parsers;

namespace WinQuick.Services
{
    // 代理服务：管理 sing-box 进程生命周期、生成临时配置、设置/清除 Windows 系统代理
    public class ProxyService : IDisposable
    {
        private readonly string _singBoxPath;           // sing-box.exe 路径（输出目录 Tools\）
        private readonly string _tempDir;               // 临时配置目录（%Temp%\WinQuick\sing-box\）
        private Process? _process;                      // sing-box 进程实例
        private readonly YamlConfigService _configService;

        public bool IsConnected { get; private set; }                     // 是否已连接
        public ProxyMode CurrentMode { get; private set; }                // 当前代理模式
        public event Action<bool>? ConnectionStateChanged;                // 连接状态变化事件

        public ProxyService(YamlConfigService configService)
        {
            _configService = configService;
            _singBoxPath = Path.Combine(AppContext.BaseDirectory, "Tools", "sing-box.exe");
            _tempDir = Path.Combine(Path.GetTempPath(), "WinQuick", "sing-box");
            Directory.CreateDirectory(_tempDir);
        }

        // 连接指定节点：生成 sing-box 配置 → 启动进程 → 视模式设置系统代理
        public async Task<bool> Connect(ProxyNode node, ProxyMode mode, int httpPort = 7890, int socksPort = 7891)
        {
            if (IsConnected) await Disconnect();

            try
            {
                var configPath = GenerateSingBoxConfig(node, httpPort);

                _process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = _singBoxPath,
                        Arguments = $"run -c \"{configPath}\"",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    },
                    EnableRaisingEvents = true
                };

                _process.Exited += (_, _) =>
                {
                    IsConnected = false;
                    ConnectionStateChanged?.Invoke(false);
                };

                _process.Start();

                // 等待 sing-box 启动完成
                await Task.Delay(1500);
                if (_process.HasExited)
                {
                    var error = await _process.StandardError.ReadToEndAsync();
                    throw new Exception($"sing-box 启动失败: {error}");
                }

                CurrentMode = mode;
                IsConnected = true;

                if (mode == ProxyMode.System)
                    SetSystemProxy(true, httpPort);

                _configService.AddRecent(node.Name);
                ConnectionStateChanged?.Invoke(true);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Connect failed: {ex.Message}");
                await Disconnect();
                return false;
            }
        }

        // 断开连接：杀死 sing-box 进程 → 清除系统代理 → 清理临时配置
        public async Task Disconnect()
        {
            if (_process is { HasExited: false })
            {
                _process.Kill();
                await Task.Delay(300);
            }

            if (CurrentMode == ProxyMode.System)
                SetSystemProxy(false);

            IsConnected = false;
            CurrentMode = ProxyMode.System;
            _process?.Dispose();
            _process = null;

            try { Directory.Delete(_tempDir, recursive: true); } catch { }
            Directory.CreateDirectory(_tempDir);

            ConnectionStateChanged?.Invoke(false);
        }

        // 生成 sing-box 临时配置文件：mixed 入站（SOCKS5 + HTTP 单端口）+ Trojan 出站 + direct 兜底
        private string GenerateSingBoxConfig(ProxyNode node, int mixedPort)
        {
            var parser = new TrojanParser();
            var outbound = parser.GenerateSingBoxOutbound(node, "proxy");

            var config = $@"{{
  ""log"": {{ ""level"": ""warn"" }},
  ""inbounds"": [
    {{
      ""type"": ""mixed"",
      ""tag"": ""mixed-in"",
      ""listen"": ""127.0.0.1"",
      ""listen_port"": {mixedPort}
    }}
  ],
  ""outbounds"": [
    {outbound},
    {{
      ""type"": ""direct"",
      ""tag"": ""direct""
    }}
  ],
  ""route"": {{
    ""rules"": [],
    ""final"": ""proxy""
  }}
}}";

            var configPath = Path.Combine(_tempDir, "config.json");
            File.WriteAllText(configPath, config);
            return configPath;
        }

        // ==================== 系统代理：注册表写入 + WinAPI 刷新 ====================

        [DllImport("wininet.dll", SetLastError = true)]
        private static extern bool InternetSetOption(
            IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

        private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        private const int INTERNET_OPTION_REFRESH = 37;

        private static void SetSystemProxy(bool enable, int port = 7890)
        {
            var keyPath = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            if (key == null) return;

            if (enable)
            {
                key.SetValue("ProxyEnable", 1);
                key.SetValue("ProxyServer", $"127.0.0.1:{port}");
            }
            else
            {
                key.SetValue("ProxyEnable", 0);
                key.SetValue("ProxyServer", "");
            }

            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }

        public void Dispose()
        {
            _process?.Kill();
            _process?.Dispose();
        }
    }
}

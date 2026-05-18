using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WinQuick.Models;
using WinQuick.Services.Parsers;

namespace WinQuick.Services
{
    public class ProxyService : IDisposable
    {
        private readonly string _singBoxPath;
        private readonly string _tempDir;
        private Process? _process;
        private readonly YamlConfigService _configService;

        public bool IsConnected { get; private set; }
        public ProxyMode CurrentMode { get; private set; }
        public event Action<bool>? ConnectionStateChanged;

        public ProxyService(YamlConfigService configService)
        {
            _configService = configService;
            _singBoxPath = Path.Combine(AppContext.BaseDirectory, "Tools", "sing-box.exe");
            _tempDir = Path.Combine(Path.GetTempPath(), "WinQuick", "sing-box");
            Directory.CreateDirectory(_tempDir);
        }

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

        // --- 系统代理（注册表 + WinAPI 刷新）---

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

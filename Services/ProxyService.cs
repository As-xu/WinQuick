using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using WinQuick.Models;
using WinQuick.Services.Logging;
using WinQuick.Services.Parsers;

namespace WinQuick.Services
{
    // 代理服务：管理 sing-box 进程生命周期、生成临时配置、设置/清除 Windows 系统代理
    public class ProxyService : IDisposable
    {
        private readonly string _singBoxPath;
        private readonly string _tempDir;
        private Process? _process;
        private readonly ILogger? _logger;
        private int _currentHttpPort;

        public bool IsConnected { get; private set; }
        public ProxyMode CurrentMode { get; private set; }
        public event Action<bool>? ConnectionStateChanged;

        public ProxyService(ILogger? logger = null)
        {
            _logger = logger;
            _singBoxPath = Path.Combine(AppContext.BaseDirectory, "Tools", "sing-box.exe");
            _tempDir = Path.Combine(Path.GetTempPath(), "WinQuick", "sing-box");
            Directory.CreateDirectory(_tempDir);

            // 启动时杀掉残留的 sing-box 进程（上次异常退出未清理）
            KillAllSingBoxProcesses();
        }

        // 强制终止本机所有 sing-box 进程（启动清理 + 退出清理共用）
        public static void KillAllSingBoxProcesses()
        {
            foreach (var proc in Process.GetProcessesByName("sing-box"))
            {
                try { proc.Kill(); } catch { }
            }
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
                    _logger?.Warn($"sing-box process exited unexpectedly (exit code: {_process.ExitCode})");
                    var dispatcher = App.MainWindow?.DispatcherQueue;
                    if (dispatcher != null)
                    {
                        dispatcher.TryEnqueue(() =>
                        {
                            IsConnected = false;
                            ConnectionStateChanged?.Invoke(false);
                        });
                    }
                };

                _process.Start();

                // 等待 sing-box 启动完成
                _logger?.Info($"Starting sing-box for {node.Name}, mode={mode}");
                await Task.Delay(1500);
                if (_process.HasExited)
                {
                    var error = await _process.StandardError.ReadToEndAsync();
                    throw new Exception($"sing-box 启动失败: {error}");
                }

                _logger?.Info("sing-box started successfully");
                CurrentMode = mode;
                _currentHttpPort = httpPort;
                IsConnected = true;

                if (mode == ProxyMode.System)
                {
                    SetSystemProxy(true, httpPort);
                    _logger?.Info($"System proxy enabled on port {httpPort}");
                }

                ConnectionStateChanged?.Invoke(true);
                return true;
            }
            catch (Exception ex)
            {
                _logger?.Error($"Connect failed: {ex.Message}", ex);
                await Disconnect();
                return false;
            }
        }

        // 切换模式时调用：不重启 sing-box，仅更新系统代理设置
        public void UpdateMode(ProxyMode mode)
        {
            System.Diagnostics.Debug.WriteLine($"[ProxyService] UpdateMode: {CurrentMode} → {mode}, IsConnected={IsConnected}");
            if (!IsConnected)
            {
                System.Diagnostics.Debug.WriteLine("[ProxyService] UpdateMode: skipped (not connected)");
                return;
            }

            if (mode == ProxyMode.System)
            {
                SetSystemProxy(true, _currentHttpPort);
                _logger?.Info($"System proxy enabled on port {_currentHttpPort}");
                System.Diagnostics.Debug.WriteLine($"[ProxyService] System proxy enabled, port={_currentHttpPort}");
            }
            else if (CurrentMode == ProxyMode.System)
            {
                SetSystemProxy(false);
                _logger?.Info("System proxy disabled");
                System.Diagnostics.Debug.WriteLine("[ProxyService] System proxy disabled");
            }

            CurrentMode = mode;
        }

        // 断开连接：杀死 sing-box 进程 → 清除系统代理 → 清理临时配置
        public async Task Disconnect()
        {
            _logger?.Info("Disconnecting proxy");
            if (_process is { HasExited: false })
            {
                _process.Kill();
                await Task.Delay(300);
            }

            if (CurrentMode == ProxyMode.System)
            {
                SetSystemProxy(false);
                _logger?.Info("System proxy disabled");
            }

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

        private void SetSystemProxy(bool enable, int port = 7890)
        {
            var keyPath = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            if (key == null)
            {
                _logger?.Error("SetSystemProxy: cannot open registry key");
                return;
            }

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

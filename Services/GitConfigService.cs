using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using WinQuick.Services.Logging;

namespace WinQuick.Services
{
    // Git 全局配置服务：通过 git config --global 命令读写 Windows Git 配置
    public class GitConfigService
    {
        private readonly ILogger? _logger;

        public GitConfigService(ILogger? logger = null)
        {
            _logger = logger;
        }

        // 读取单个全局配置值，不存在返回 null
        public async Task<string?> GetAsync(string key)
        {
            var (exitCode, output) = await RunGitAsync($"config --global {key}");
            if (exitCode != 0) return null;
            return output.Trim();
        }

        // 写入单个全局配置
        public async Task<bool> SetAsync(string key, string value)
        {
            var (exitCode, _) = await RunGitAsync($"config --global {key} \"{value}\"");
            return exitCode == 0;
        }

        // 删除单个全局配置
        public async Task<bool> UnsetAsync(string key)
        {
            var (exitCode, _) = await RunGitAsync($"config --global --unset {key}");
            return exitCode == 0;
        }

        // 读取所有全局配置，返回 key=value 字典
        public async Task<Dictionary<string, string>> ListAllAsync()
        {
            var (exitCode, output) = await RunGitAsync("config --global --list");
            var result = new Dictionary<string, string>();
            if (exitCode != 0 || string.IsNullOrWhiteSpace(output))
                return result;

            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = line.Trim();
                var eqIndex = trimmed.IndexOf('=');
                if (eqIndex > 0)
                {
                    var key = trimmed.Substring(0, eqIndex);
                    var value = trimmed.Substring(eqIndex + 1);
                    result[key] = value;
                }
            }
            return result;
        }

        // 查找所有匹配前缀的键值对（用于别名：alias.*）
        public async Task<Dictionary<string, string>> FindAsync(string prefix)
        {
            var all = await ListAllAsync();
            return all.Where(kv => kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                       .ToDictionary(kv => kv.Key, kv => kv.Value);
        }

        // 检查 git 是否可用
        public async Task<bool> IsGitAvailableAsync()
        {
            var (exitCode, _) = await RunGitAsync("--version");
            return exitCode == 0;
        }

        // 执行 git 命令，返回 (退出码, stdout)
        private async Task<(int ExitCode, string Output)> RunGitAsync(string arguments)
        {
            try
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "git",
                        Arguments = arguments,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    }
                };

                process.Start();
                var output = await process.StandardOutput.ReadToEndAsync();
                var error = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                if (process.ExitCode != 0 && !string.IsNullOrWhiteSpace(error))
                    _logger?.Warn($"git {arguments} failed: {error.Trim()}");

                return (process.ExitCode, output);
            }
            catch (Exception ex)
            {
                _logger?.Error($"git {arguments} error: {ex.Message}", ex);
                return (-1, string.Empty);
            }
        }
    }
}

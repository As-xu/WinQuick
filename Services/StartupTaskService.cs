using System;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using WinQuick.Services.Logging;

namespace WinQuick.Services
{
    // Windows 启动自启服务：封装 StartupTask API，管理开机自启状态
    public class StartupTaskService
    {
        private readonly ILogger? _logger;
        private StartupTask? _task;

        public bool IsEnabled => _task?.State == StartupTaskState.Enabled;

        public StartupTaskService(ILogger? logger = null)
        {
            _logger = logger;
            _ = LoadTaskAsync();
        }

        private async Task LoadTaskAsync()
        {
            _task = await StartupTask.GetAsync("WinQuickStartup");
            _logger?.Info($"StartupTask state: {_task.State}");
        }

        // 请求启用自启（首次调用会弹出系统授权对话框）
        public async Task<bool> RequestEnableAsync()
        {
            if (_task == null)
            {
                _logger?.Warn("StartupTask not loaded yet, loading now");
                await LoadTaskAsync();
            }

            if (_task == null)
            {
                _logger?.Error("StartupTask failed to load");
                return false;
            }

            var result = await _task.RequestEnableAsync();
            _logger?.Info($"StartupTask enable requested: {result}");

            return result == StartupTaskState.Enabled;
        }

        // 禁用自启
        public void Disable()
        {
            _task?.Disable();
            _logger?.Info("StartupTask disabled");
        }
    }
}

using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Services;

namespace WinQuick.Views.Pages
{
    // 主面板页面：组合代理设置、状态提示、最近连接、节点列表、导入配置等卡片
    public sealed partial class MainPanelPage : Page
    {
        private readonly StartupTaskService? _startupTaskService;

        public MainPanelPage()
        {
            InitializeComponent();
            _startupTaskService = Ioc.Default.GetService<StartupTaskService>();
            Loaded += OnLoaded;
        }

        // 页面加载后同步当前自启状态到开关
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_startupTaskService != null)
                AutoStartToggle.IsOn = _startupTaskService.IsEnabled;
        }

        // 用户切换自启开关
        private async void OnAutoStartToggled(object sender, RoutedEventArgs e)
        {
            if (_startupTaskService == null) return;

            if (AutoStartToggle.IsOn)
            {
                var enabled = await _startupTaskService.RequestEnableAsync();
                if (!enabled)
                    AutoStartToggle.IsOn = false;
            }
            else
            {
                _startupTaskService.Disable();
            }
        }
    }
}

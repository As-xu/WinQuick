using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Services;

namespace WinQuick.Views.Pages
{
    // 代理管理页面：代理设置、状态提示、最近连接、节点列表、端口配置、导入配置
    public sealed partial class ProxyManagementPage : Page
    {
        private readonly StartupTaskService? _startupTaskService;

        public ProxyManagementPage()
        {
            InitializeComponent();
            _startupTaskService = Ioc.Default.GetService<StartupTaskService>();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_startupTaskService != null)
                AutoStartToggle.IsOn = _startupTaskService.IsEnabled;
        }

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

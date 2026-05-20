using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 状态提示条：显示当前连接状态（未连接 / 已连接）
    public sealed partial class ProxyStatusBanner : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public ProxyStatusBanner()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }
    }
}

using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 本地端口设置卡片：修改 HTTP / SOCKS5 代理端口号，变更自动持久化
    public sealed partial class LocalPortCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public LocalPortCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }
    }
}

using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 最近连接卡片：水平列表展示最近 10 条连接记录，点击标签直接重连
    public sealed partial class RecentConnectionsCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public RecentConnectionsCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        // 从按钮的 DataContext 获取 RecentEntry，委托 ViewModel 发起快捷连接
        private async void OnRecentClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is RecentEntry entry)
                await ViewModel.QuickConnect(entry);
        }
    }
}

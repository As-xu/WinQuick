using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 全部节点卡片：按国家分组展示节点列表，支持搜索过滤
    public sealed partial class NodeListCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public NodeListCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        private void OnNodeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ListView lv && lv.SelectedItem is ProxyNode node)
                ViewModel.SelectedNode = node;
        }
    }
}

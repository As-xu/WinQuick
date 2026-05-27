using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 全部节点卡片：按国家分组展示节点列表，支持搜索过滤
    public sealed partial class NodeListCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        private bool _isCollapsed;

        public NodeListCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        private void OnGroupHeaderClick(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            if (VisualTreeHelper.GetParent(btn) is not StackPanel root) return;

            // 找到同级的 ListView 并切换显隐
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                if (VisualTreeHelper.GetChild(root, i) is ListView innerList)
                {
                    innerList.Visibility = innerList.Visibility == Visibility.Collapsed
                        ? Visibility.Visible : Visibility.Collapsed;

                    // 更新 Button 中的箭头
                    if (btn.Content is StackPanel header)
                    {
                        for (int j = 0; j < VisualTreeHelper.GetChildrenCount(header); j++)
                        {
                            if (VisualTreeHelper.GetChild(header, j) is TextBlock chevron &&
                                (chevron.Text == "▲" || chevron.Text == "▼"))
                            {
                                chevron.Text = innerList.Visibility == Visibility.Collapsed ? "▼" : "▲";
                                break;
                            }
                        }
                    }
                    break;
                }
            }
        }

        private void OnToggleCollapse(object sender, RoutedEventArgs e)
        {
            _isCollapsed = !_isCollapsed;
            ContentArea.Visibility = _isCollapsed ? Visibility.Collapsed : Visibility.Visible;
            Chevron.Text = _isCollapsed ? "▼" : "▲";
        }

        private void OnNodeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (sender is not ListView currentList || currentList.SelectedItem is not ProxyNode node)
                return;

            ViewModel.SelectedNode = node;

            // 清除其他内层 ListView 的选中
            foreach (var item in OuterList.Items)
            {
                var container = OuterList.ContainerFromItem(item) as ListViewItem;
                if (container != null)
                {
                    var innerList = FindFirstListView(container);
                    if (innerList != null && innerList != currentList)
                        innerList.SelectedItem = null;
                }
            }
        }

        private static ListView? FindFirstListView(DependencyObject parent)
        {
            var count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is ListView lv)
                    return lv;
                var found = FindFirstListView(child);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}

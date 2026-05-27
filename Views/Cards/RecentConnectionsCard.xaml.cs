using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 最近连接卡片：可折叠，垂直列表展示最近 10 条去重连接
    public sealed partial class RecentConnectionsCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        private bool _syncing;
        private bool _isCollapsed;

        public RecentConnectionsCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
            ViewModel.PropertyChanged += OnViewModelPropertyChanged;
            SyncSelection();
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ProxyViewModel.SelectedNode) ||
                e.PropertyName == nameof(ProxyViewModel.RecentNodes))
                SyncSelection();
        }

        private void SyncSelection()
        {
            _syncing = true;
            var selectedName = ViewModel.SelectedNode?.Name;
            RecentList.SelectedItem = ViewModel.RecentNodes.FirstOrDefault(r => r.Name == selectedName);
            _syncing = false;
        }

        private void OnToggleCollapse(object sender, RoutedEventArgs e)
        {
            _isCollapsed = !_isCollapsed;
            RecentList.Visibility = _isCollapsed ? Visibility.Collapsed : Visibility.Visible;
            Chevron.Text = _isCollapsed ? "▼" : "▲";
        }

        private void OnRecentSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncing) return;
            if (e.AddedItems.FirstOrDefault() is RecentEntry entry)
                ViewModel.SelectNodeByName(entry.Name);
        }
    }
}

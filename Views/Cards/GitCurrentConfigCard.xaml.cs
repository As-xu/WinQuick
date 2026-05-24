using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 当前生效 Git 配置卡片：可折叠展开，显示当前匹配的配置方案名
    public sealed partial class GitCurrentConfigCard : UserControl
    {
        public GitConfigViewModel ViewModel { get; }
        private bool _isExpanded;

        public GitCurrentConfigCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<GitConfigViewModel>();
            ViewModel.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(ViewModel.ActiveProfileName))
                    UpdateProfileNameLabel();
            };
        }

        private void UpdateProfileNameLabel()
        {
            var name = ViewModel.ActiveProfileName;
            if (string.IsNullOrEmpty(name))
            {
                ProfileNameLabel.Visibility = Visibility.Collapsed;
            }
            else
            {
                ProfileNameLabel.Text = $"|  {name}";
                ProfileNameLabel.Visibility = Visibility.Visible;
            }
        }

        private void OnToggleExpand(object sender, RoutedEventArgs e)
        {
            _isExpanded = !_isExpanded;
            ContentArea.Visibility = _isExpanded ? Visibility.Visible : Visibility.Collapsed;
            ExpandIcon.Text = _isExpanded ? "\xE70D" : "\xE76C";  // 向下 / 向右箭头
        }

        private async void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.RefreshCurrent();
        }
    }
}

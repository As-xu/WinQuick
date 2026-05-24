using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.ViewModels;

namespace WinQuick.Views.Pages
{
    // Git 配置页面：Git 用户管理、基础设置、代理、别名
    public sealed partial class GitConfigPage : Page
    {
        private readonly GitConfigViewModel? _viewModel;

        public GitConfigPage()
        {
            InitializeComponent();
            _viewModel = Ioc.Default.GetService<GitConfigViewModel>();
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_viewModel != null)
                await _viewModel.LoadAsync();
        }
    }
}

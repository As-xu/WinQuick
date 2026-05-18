using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Helpers;
using WinQuick.Models;
using WinQuick.Services;
using WinQuick.ViewModels;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace WinQuick
{
    public sealed partial class MainPanelPage : Page
    {
        public ProxyViewModel ViewModel { get; }

        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;

        public MainPanelPage()
        {
            InitializeComponent();

            _configService = new YamlConfigService();
            _proxyService = new ProxyService(_configService);
            ViewModel = new ProxyViewModel(_configService, _proxyService);

            // 启动时加载已有配置
            var settings = _configService.LoadSettings();
            if (!string.IsNullOrEmpty(settings.ActiveConfigFile))
            {
                var configPath = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WinQuick", "configs", settings.ActiveConfigFile);
                if (System.IO.File.Exists(configPath))
                    _ = ViewModel.ImportYamlFile(configPath);
            }
        }

        // 模式切换 RadioButton 事件
        private void OnModeChanged(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is string tag)
                ViewModel.SelectedMode = Enum.Parse<ProxyMode>(tag);
        }

        // 导入 YAML 文件选择器
        private async void OnImportClick(object sender, RoutedEventArgs e)
        {
            var picker = new FileOpenPicker();
            var hwnd = WindowNative.GetWindowHandle(App.MainWindow!);
            InitializeWithWindow.Initialize(picker, hwnd);
            picker.FileTypeFilter.Add(".yaml");
            picker.FileTypeFilter.Add(".yml");
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            var file = await picker.PickSingleFileAsync();
            if (file != null)
                await ViewModel.ImportYamlFile(file.Path);
        }

        // 点击「最近连接」标签
        private async void OnRecentClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is RecentEntry entry)
                await ViewModel.QuickConnect(entry);
        }

        // 节点选中变化
        private void OnNodeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ListView lv && lv.SelectedItem is ProxyNode node)
                ViewModel.SelectedNode = node;
        }

        // 连接按钮
        private async void OnConnectClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.Connect();
        }

        // 断开按钮
        private async void OnDisconnectClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.Disconnect();
        }
    }
}

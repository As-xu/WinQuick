using System;
using System.Collections.Generic;
using System.IO;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Services.Logging;
using WinQuick.Views.Pages;

namespace WinQuick
{
    public sealed partial class MainWindow : Window
    {
        // 窗口最小尺寸（WinUI 3 不支持在 XAML Window 上直接设置 MinWidth/MinHeight）
        private const int MinWindowWidth = 600;
        private const int MinWindowHeight = 600;
        private readonly ILogger? _logger;

        // 侧边栏 Tag → 页面类型映射，与 MainWindow.xaml 中 NavigationViewItem 的 Tag 对应
        private readonly Dictionary<string, Type> _pageMap = new()
        {
            ["mainPanel"] = typeof(MainPanelPage),
            ["proxyManagement"] = typeof(ProxyManagementPage),
            ["deploy"] = typeof(DeployPage),
            ["gitConfig"] = typeof(GitConfigPage),
        };

        public MainWindow()
        {
            InitializeComponent();
            _logger = Ioc.Default.GetService<ILogger>();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);

            // 设置窗口/任务栏图标（TitleBar.IconSource 仅控制标题栏，任务栏图标需通过 AppWindow.SetIcon）
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "StoreLogo.ico");
            if (File.Exists(iconPath))
                AppWindow.SetIcon(iconPath);

            // 设置窗口初始尺寸（客户端区域 800×700）
            AppWindow.ResizeClient(new Windows.Graphics.SizeInt32(800, 700));

            // 默认选中第一个菜单项并导航到对应页面
            NavView.SelectedItem = NavView.MenuItems[0];
            NavigateTo("mainPanel", typeof(MainPanelPage));

            // 侧边栏选中项变化时，根据 Tag 切换到对应页面
            NavView.SelectionChanged += (_, args) =>
            {
                if (args.SelectedItem is NavigationViewItem { Tag: string tag } && _pageMap.TryGetValue(tag, out var pageType))
                    NavigateTo(tag, pageType);
            };

            // 监听窗口尺寸变化，强制限制最小宽度和高度
            AppWindow.Changed += (_, args) =>
            {
                if (!args.DidSizeChange)
                    return;

                var size = AppWindow.Size;
                var changed = false;
                if (size.Width < MinWindowWidth) { size.Width = MinWindowWidth; changed = true; }
                if (size.Height < MinWindowHeight) { size.Height = MinWindowHeight; changed = true; }
                if (changed)
                    AppWindow.Resize(size);
            };
        }

        private void NavigateTo(string tag, Type pageType)
        {
            _logger?.Info($"Navigating to: {tag}");
            ContentFrame.Navigate(pageType);
        }
    }
}

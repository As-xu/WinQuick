using System;
using System.Collections.Generic;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinQuick
{
    public sealed partial class MainWindow : Window
    {
        private const int MinWindowWidth = 600;
        private const int MinWindowHeight = 600;

        private readonly Dictionary<string, Type> _pageMap = new()
        {
            ["mainPanel"] = typeof(MainPanelPage),
            ["deploy"] = typeof(DeployPage),
            ["optimize"] = typeof(OptimizePage),
        };

        public MainWindow()
        {
            InitializeComponent();
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            NavView.SelectedItem = NavView.MenuItems[0];
            ContentFrame.Navigate(typeof(MainPanelPage));

            NavView.SelectionChanged += (_, args) =>
            {
                if (args.SelectedItem is NavigationViewItem { Tag: string tag } && _pageMap.TryGetValue(tag, out var pageType))
                    ContentFrame.Navigate(pageType);
            };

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
    }
}

using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinQuick
{
    public sealed partial class MainPanelPage : Page
    {
        public MainPanelPage()
        {
            InitializeComponent();
        }

        private async void OnModifyProxyClick(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = "提示",
                Content = "helloworld",
                CloseButtonText = "确定",
                XamlRoot = Content.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }
}

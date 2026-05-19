using System;
using Microsoft.UI.Xaml.Controls;

namespace WinQuick
{
    public sealed partial class DeployPage : Page
    {
        public DeployPage()
        {
            InitializeComponent();
        }

        private async void ModifyProxyButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = "提示",
                Content = "你好",
                CloseButtonText = "确定",
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }
}

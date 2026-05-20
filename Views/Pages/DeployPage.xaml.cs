using System;
using Microsoft.UI.Xaml.Controls;

namespace WinQuick.Views.Pages
{
    // 开发快速部署页面（占位中，待后续填充功能卡片）
    public sealed partial class DeployPage : Page
    {
        public DeployPage()
        {
            InitializeComponent();
        }

        // 临时示例：点击修改按钮弹出对话框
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

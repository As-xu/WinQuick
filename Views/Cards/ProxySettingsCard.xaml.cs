using System;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 代理设置卡片：模式切换（系统代理 / 本地端口 / 应用内）+ 连接 / 断开按钮
    public sealed partial class ProxySettingsCard : UserControl
    {
        // 从 DI 容器获取跨页面共享的 ProxyViewModel 单例
        public ProxyViewModel ViewModel { get; }

        public ProxySettingsCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        private void OnModeRadioButtonClick(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton radio && radio.Tag is string tag)
            {
                System.Diagnostics.Debug.WriteLine($"[ProxySettingsCard] OnModeRadioButtonClick: Tag={tag}, CurrentMode={ViewModel.SelectedMode}");
                ViewModel.SelectedMode = Enum.Parse<ProxyMode>(tag);
                System.Diagnostics.Debug.WriteLine($"[ProxySettingsCard] OnModeRadioButtonClick: After set, Mode={ViewModel.SelectedMode}");
            }
        }

        private async void OnConnectClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.Connect();
        }

        private async void OnDisconnectClick(object sender, RoutedEventArgs e)
        {
            await ViewModel.Disconnect();
        }
    }
}

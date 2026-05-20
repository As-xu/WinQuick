using System;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // 导入配置卡片：调用系统文件选择器，选择 Clash 兼容 .yaml/.yml 文件导入
    public sealed partial class ImportConfigCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public ImportConfigCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        // 注意：FileOpenPicker 需要 Window 句柄，通过 App.MainWindow 获取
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
    }
}

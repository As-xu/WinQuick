using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    // Git 配置方案列表卡片：展示所有方案，支持带动态键值对的编辑弹窗
    public sealed partial class GitProfileListCard : UserControl
    {
        public GitConfigViewModel ViewModel { get; }

        public GitProfileListCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<GitConfigViewModel>();
        }

        private async void OnSwitchClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is GitProfile profile)
                await ViewModel.SwitchProfile(profile);
        }

        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            ViewModel.OpenAddDialog();
            _ = ShowEditDialogAsync();
        }

        private void OnCopyClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is GitProfile profile)
            {
                ViewModel.OpenCopyDialog(profile);
                _ = ShowEditDialogAsync();
            }
        }

        private void OnEditClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is GitProfile profile)
            {
                ViewModel.OpenEditDialog(profile);
                _ = ShowEditDialogAsync();
            }
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is GitProfile profile)
                ViewModel.DeleteProfile(profile);
        }

        // 动态构建编辑弹窗：方案名 + 键值对列表（支持新增/删除行）
        private async System.Threading.Tasks.Task ShowEditDialogAsync()
        {
            var panel = new StackPanel { Spacing = 8 };

            // -- 方案名 --
            var nameBox = new TextBox
            {
                PlaceholderText = "方案名，如 '工作' / '开源'",
                Text = ViewModel.EditProfileName
            };
            nameBox.TextChanged += (_, _) => ViewModel.EditProfileName = nameBox.Text;

            panel.Children.Add(new TextBlock { Text = "方案名", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            panel.Children.Add(nameBox);

            // -- 键值对表头 --
            panel.Children.Add(new TextBlock { Text = "配置项", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });

            // -- 键值对表体容器 --
            var entryPanel = new StackPanel { Spacing = 6, Tag = "entryContainer" };

            // 根据 ViewModel.EditEntries 动态生成行
            RebuildEntryRows(entryPanel);

            panel.Children.Add(entryPanel);

            // -- 新增行按钮 --
            var addBtn = new Button { Content = "+ 添加配置项", HorizontalAlignment = HorizontalAlignment.Left };
            addBtn.Click += (_, _) =>
            {
                ViewModel.AddEditEntry();
                RebuildEntryRows(entryPanel);
            };
            panel.Children.Add(addBtn);

            var dialog = new ContentDialog
            {
                Title = ViewModel.EditingProfile == null ? "新建配置方案" : "编辑配置方案",
                Content = panel,
                PrimaryButtonText = "保存",
                SecondaryButtonText = "取消",
                XamlRoot = this.XamlRoot,
                MaxWidth = 520
            };

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
                ViewModel.SaveProfile();
        }

        private void RebuildEntryRows(StackPanel container)
        {
            container.Children.Clear();
            for (int i = 0; i < ViewModel.EditEntries.Count; i++)
            {
                var entry = ViewModel.EditEntries[i];
                var row = new Grid { ColumnSpacing = 6 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 120 });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var keyBox = new TextBox { PlaceholderText = "key", Text = entry.Key };
                keyBox.TextChanged += (_, _) => entry.Key = keyBox.Text;

                var valBox = new TextBox { PlaceholderText = "value", Text = entry.Value };
                valBox.TextChanged += (_, _) => entry.Value = valBox.Text;

                var delBtn = new Button
                {
                    Content = "\xE74D",
                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"),
                    Padding = new Thickness(4),
                    MinWidth = 28
                };
                var captured = entry;
                delBtn.Click += (_, _) =>
                {
                    ViewModel.RemoveEditEntry(captured);
                    RebuildEntryRows(container);
                };

                Grid.SetColumn(keyBox, 0);
                Grid.SetColumn(valBox, 1);
                Grid.SetColumn(delBtn, 2);
                row.Children.Add(keyBox);
                row.Children.Add(valBox);
                row.Children.Add(delBtn);

                container.Children.Add(row);
            }
        }
    }
}

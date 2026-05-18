using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinQuick.Models;
using WinQuick.Services;

namespace WinQuick.ViewModels
{
    // MVVM ViewModel：持有所有 UI 状态 + 命令，通过 CommunityToolkit.Mvvm 源生成器暴露 Observable 属性和 RelayCommand
    public partial class ProxyViewModel : ObservableObject
    {
        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;

        // -- 绑定到 UI 的 Observable 属性（[ObservableProperty] 自动生成大写属性名） --

        [ObservableProperty]
        private ObservableCollection<RecentEntry> _recentNodes = new();

        [ObservableProperty]
        private ObservableCollection<CountryGroup> _countryGroups = new();        // 全部节点（按国家分组）

        [ObservableProperty]
        private ObservableCollection<CountryGroup> _filteredGroups = new();       // 搜索过滤后的节点组

        [ObservableProperty]
        private ProxyMode _selectedMode = ProxyMode.Local;

        [ObservableProperty]
        private ProxyNode? _selectedNode;

        [ObservableProperty]
        private bool _isConnected;

        [ObservableProperty]
        private string _statusText = "未连接";

        [ObservableProperty]
        private string _searchText = string.Empty;                               // 搜索框文本

        [ObservableProperty]
        private string _currentConfigFile = string.Empty;

        [ObservableProperty]
        private bool _hasConfig;                                                  // 是否已导入 YAML

        [ObservableProperty]
        private int _nodeCount;

        public ProxyViewModel(YamlConfigService configService, ProxyService proxyService)
        {
            _configService = configService;
            _proxyService = proxyService;

            _proxyService.ConnectionStateChanged += state =>
            {
                IsConnected = state;
                StatusText = state ? "已连接" : "未连接";
            };

            var settings = _configService.LoadSettings();
            SelectedMode = Enum.TryParse<ProxyMode>(settings.ProxyMode, out var mode) ? mode : ProxyMode.Local;

            RecentNodes = new ObservableCollection<RecentEntry>(_configService.LoadRecent());
        }

        // 由 code-behind 文件选择器调用：导入 → 刷新分组/最近连接 → 恢复上次选中节点
        public async Task ImportYamlFile(string filePath)
        {
            _configService.ImportYaml(filePath);
            CurrentConfigFile = System.IO.Path.GetFileName(filePath);
            HasConfig = true;
            NodeCount = _configService.Nodes.Count;

            RefreshGroupedNodes();
            RefreshRecent();

            var settings = _configService.LoadSettings();
            if (!string.IsNullOrEmpty(settings.LastSelectedNode))
            {
                SelectedNode = _configService.FindNode(settings.LastSelectedNode);
            }
        }

        // 连接：启动 sing-box → 设置系统代理 → 保存设置
        [RelayCommand]
        public async Task Connect()
        {
            if (SelectedNode == null) return;

            var settings = _configService.LoadSettings();
            var success = await _proxyService.Connect(
                SelectedNode, SelectedMode, settings.LocalHttpPort, settings.LocalSocksPort);

            if (success)
            {
                settings.LastSelectedNode = SelectedNode.Name;
                settings.ProxyMode = SelectedMode.ToString().ToLower();
                _configService.SaveSettings(settings);
                RefreshRecent();
            }
        }

        // 断开：停止 sing-box → 清除系统代理
        [RelayCommand]
        public async Task Disconnect()
        {
            await _proxyService.Disconnect();
        }

        // 最近连接快捷入口：点击标签直接选中节点并发起连接
        [RelayCommand]
        public async Task QuickConnect(RecentEntry entry)
        {
            var node = _configService.FindNode(entry.Name);
            if (node == null) return;
            SelectedNode = node;
            await Connect();
        }

        // 搜索文本变化时触发过滤（由 CommunityToolkit.Mvvm 源生成器调用）
        partial void OnSearchTextChanged(string value)
        {
            _ = value; // value 由源生成器强制要求，实际过滤通过 SearchText 属性完成
            FilterGroups();
        }

        // 从 YamlConfigService 重新加载节点并按国家分组
        private void RefreshGroupedNodes()
        {
            var groups = _configService.GetNodesByCountry()
                .Select(kv => new CountryGroup(kv.Key, kv.Value))
                .ToList();
            CountryGroups = new ObservableCollection<CountryGroup>(groups);
            FilterGroups();
        }

        // 根据搜索文本过滤节点组：空时显示全部，否则按节点名模糊匹配
        private void FilterGroups()
        {
            if (string.IsNullOrWhiteSpace(SearchText))
            {
                FilteredGroups = new ObservableCollection<CountryGroup>(CountryGroups);
                return;
            }

            var filtered = CountryGroups
                .Select(g => new CountryGroup(g.Country,
                    g.Nodes.Where(n => n.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList()))
                .Where(g => g.Nodes.Count > 0)
                .ToList();
            FilteredGroups = new ObservableCollection<CountryGroup>(filtered);
        }

        // 从持久化重新加载最近连接
        private void RefreshRecent()
        {
            RecentNodes = new ObservableCollection<RecentEntry>(_configService.LoadRecent());
        }
    }

    // UI 辅助模型：一个国家的节点分组，用于绑定 ListView 数据源
    public class CountryGroup
    {
        public string Country { get; }
        public string Flag => Nodes.FirstOrDefault()?.CountryFlag ?? "🌏";
        public List<ProxyNode> Nodes { get; }
        public int NodeCount => Nodes.Count;

        public CountryGroup(string country, List<ProxyNode> nodes)
        {
            Country = country;
            Nodes = nodes;
        }
    }
}

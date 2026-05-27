using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinQuick.Models;
using WinQuick.Services;
using WinQuick.Services.Logging;
using WinQuick.Services.Persistence;

namespace WinQuick.ViewModels
{
    // 主面板 ViewModel：持有所有 UI 状态和命令，通过 DI 容器注入为跨页面单例
    public partial class ProxyViewModel : ObservableObject
    {
        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;
        private readonly ISettingsStore<AppSettings> _settingsStore;
        private readonly IRecentStore _recentStore;
        private readonly ILogger? _logger;

        // -- 绑定到 UI 的 Observable 属性（[ObservableProperty] 由源生成器生成大写属性名） --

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
        private string _searchText = string.Empty;

        [ObservableProperty]
        private string _currentConfigFile = string.Empty;

        [ObservableProperty]
        private bool _hasConfig;                                                  // 是否已导入 YAML 配置

        [ObservableProperty]
        private int _nodeCount;

        [ObservableProperty]
        private int _localHttpPort = 7890;

        [ObservableProperty]
        private int _localSocksPort = 7891;

        [ObservableProperty]
        private bool _isConnecting;

        [ObservableProperty]
        private string _connectButtonText = "连接";

        public bool CanConnect => HasConfig && !IsConnecting;

        partial void OnIsConnectingChanged(bool value)
        {
            ConnectButtonText = value ? "连接中..." : "连接";
            OnPropertyChanged(nameof(CanConnect));
        }

        partial void OnHasConfigChanged(bool value)
        {
            OnPropertyChanged(nameof(CanConnect));
        }

        // 构造函数由 DI 容器调用，注入所有依赖；启动时自动恢复上次状态
        public ProxyViewModel(
            YamlConfigService configService,
            ProxyService proxyService,
            ISettingsStore<AppSettings> settingsStore,
            IRecentStore recentStore,
            ILogger? logger = null)
        {
            _configService = configService;
            _proxyService = proxyService;
            _settingsStore = settingsStore;
            _recentStore = recentStore;
            _logger = logger;

            _proxyService.ConnectionStateChanged += state =>
            {
                IsConnected = state;
                RefreshStatusText();
            };

            var settings = _settingsStore.Load();
            SelectedMode = Enum.TryParse<ProxyMode>(settings.ProxyMode, out var mode) ? mode : ProxyMode.Local;
            LocalHttpPort = settings.LocalHttpPort > 0 ? settings.LocalHttpPort : 7890;
            LocalSocksPort = settings.LocalSocksPort > 0 ? settings.LocalSocksPort : 7891;
            RecentNodes = new ObservableCollection<RecentEntry>(_recentStore.LoadRecent());

            // 启动时自动加载上次使用的配置文件
            if (!string.IsNullOrEmpty(settings.ActiveConfigFile))
            {
                try
                {
                    var configPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "WinQuick", "configs", settings.ActiveConfigFile);
                    if (File.Exists(configPath))
                        ImportYamlFile(configPath).GetAwaiter().GetResult();
                }
                catch (Exception ex)
                {
                    _logger?.Error($"Failed to load config on startup: {ex.Message}", ex);
                }
            }
        }

        // 由 file picker 调用：导入 → 刷新分组/最近连接 → 恢复上次选中节点
        public async Task ImportYamlFile(string filePath)
        {
            _logger?.Info($"Importing YAML: {filePath}");
            _configService.ImportYaml(filePath);
            CurrentConfigFile = Path.GetFileName(filePath);
            HasConfig = true;
            NodeCount = _configService.Nodes.Count;
            _logger?.Info($"YAML import complete: {NodeCount} nodes, {_configService.Groups.Count} groups");

            RefreshGroupedNodes();
            RefreshRecent();

            var settings = _settingsStore.Load();
            settings.ActiveConfigFile = CurrentConfigFile;
            _settingsStore.Save(settings);

            if (!string.IsNullOrEmpty(settings.LastSelectedNode))
                SelectedNode = _configService.FindNode(settings.LastSelectedNode);
        }

        // 连接选中节点：启动 sing-box → 视模式设置系统代理 → 持久化状态
        [RelayCommand]
        public async Task Connect()
        {
            if (SelectedNode == null)
            {
                _logger?.Warn("Connect called with no node selected");
                return;
            }

            _logger?.Info($"Connecting to {SelectedNode.Name} ({SelectedNode.Type}, mode={SelectedMode})");
            IsConnecting = true;

            try
            {
                var settings = _settingsStore.Load();
                var success = await _proxyService.Connect(
                    SelectedNode, SelectedMode, LocalHttpPort, LocalSocksPort);

                if (success)
                {
                    _logger?.Info($"Connected to {SelectedNode.Name}");
                    _recentStore.AddRecent(SelectedNode.Name);
                    System.Diagnostics.Debug.WriteLine($"[ProxyViewModel] AddRecent: {SelectedNode.Name}, recent count after add: {_recentStore.LoadRecent().Count}");
                    settings.LastSelectedNode = SelectedNode.Name;
                    settings.ProxyMode = SelectedMode.ToString().ToLower();
                    _settingsStore.Save(settings);
                    RefreshRecent();
                }
                else
                {
                    _logger?.Error($"Failed to connect to {SelectedNode.Name}");
                }
            }
            finally
            {
                IsConnecting = false;
            }
        }

        // 断开连接：停止 sing-box → 清除系统代理
        [RelayCommand]
        public async Task Disconnect()
        {
            _logger?.Info("User requested disconnect");
            await _proxyService.Disconnect();
        }

        // 最近连接快捷入口：根据最近条目查找节点并选中（不自动连接）
        public void SelectNodeByName(string name)
        {
            _logger?.Info($"SelectNodeByName: {name}");
            var node = _configService.FindNode(name);
            if (node != null)
                SelectedNode = node;
            else
                _logger?.Warn($"SelectNodeByName: node not found: {name}");
        }

        // 最近连接快捷入口：根据最近条目查找节点并直接发起连接
        [RelayCommand]
        public async Task QuickConnect(RecentEntry entry)
        {
            _logger?.Info($"QuickConnect: {entry.Name}");
            var node = _configService.FindNode(entry.Name);
            if (node == null)
            {
                _logger?.Warn($"QuickConnect: node not found: {entry.Name}");
                return;
            }
            SelectedNode = node;
            await Connect();
        }

        // 搜索文本变化时触发（由 CommunityToolkit.Mvvm 源生成器调用）
        partial void OnSearchTextChanged(string value)
        {
            _ = value;
            FilterGroups();
        }

        partial void OnSelectedModeChanged(ProxyMode value)
        {
            _logger?.Debug($"SelectedMode changed to: {value}");
            if (IsConnected)
                _proxyService.UpdateMode(value);
        }

        partial void OnSelectedNodeChanged(ProxyNode? value)
        {
            _logger?.Debug($"SelectedNode changed to: {value?.Name ?? "null"}");
            RefreshStatusText();
        }

        partial void OnLocalHttpPortChanged(int value)
        {
            _logger?.Debug($"LocalHttpPort changed to: {value}");
            var settings = _settingsStore.Load();
            settings.LocalHttpPort = value;
            _settingsStore.Save(settings);
            if (IsConnected)
                RefreshStatusText();
        }

        partial void OnLocalSocksPortChanged(int value)
        {
            _logger?.Debug($"LocalSocksPort changed to: {value}");
            var settings = _settingsStore.Load();
            settings.LocalSocksPort = value;
            _settingsStore.Save(settings);
        }

        private void RefreshStatusText()
        {
            if (IsConnected && SelectedNode != null)
                StatusText = $"已连接 · {SelectedNode.Name} · 端口 {LocalHttpPort}";
            else if (SelectedNode != null)
                StatusText = $"未连接 · {SelectedNode.Name}";
            else
                StatusText = "未连接";
        }

        private void RefreshGroupedNodes()
        {
            var groups = _configService.GetNodesByCountry()
                .Select(kv => new CountryGroup(kv.Key, kv.Value))
                .ToList();
            CountryGroups = new ObservableCollection<CountryGroup>(groups);
            FilterGroups();
        }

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

        private void RefreshRecent()
        {
            var list = _recentStore.LoadRecent();
            System.Diagnostics.Debug.WriteLine($"[ProxyViewModel] RefreshRecent: loaded {list.Count} entries, first: {(list.FirstOrDefault()?.Name ?? "none")}");
            RecentNodes = new ObservableCollection<RecentEntry>(list);
        }
    }

    // UI 分组模型：按国家聚合节点，用于 ListView 分组展示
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

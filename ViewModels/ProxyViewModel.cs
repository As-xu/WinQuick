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
    public partial class ProxyViewModel : ObservableObject
    {
        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;

        [ObservableProperty]
        private ObservableCollection<RecentEntry> _recentNodes = new();

        [ObservableProperty]
        private ObservableCollection<CountryGroup> _countryGroups = new();

        [ObservableProperty]
        private ObservableCollection<CountryGroup> _filteredGroups = new();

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
        private bool _hasConfig;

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

        [RelayCommand]
        public async Task Disconnect()
        {
            await _proxyService.Disconnect();
        }

        [RelayCommand]
        public async Task QuickConnect(RecentEntry entry)
        {
            var node = _configService.FindNode(entry.Name);
            if (node == null) return;
            SelectedNode = node;
            await Connect();
        }

        partial void OnSearchTextChanged(string value)
        {
            FilterGroups();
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
            RecentNodes = new ObservableCollection<RecentEntry>(_configService.LoadRecent());
        }
    }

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

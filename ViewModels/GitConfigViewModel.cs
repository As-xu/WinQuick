using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    // Git 配置页面 ViewModel：当前全部生效配置展示 + 配置方案列表（包含完整键值对）
    public partial class GitConfigViewModel : ObservableObject
    {
        private readonly GitConfigService _gitConfig;
        private readonly JsonGitProfileStore _profileStore;
        private readonly ILogger? _logger;

        // -- 当前生效配置 --
        [ObservableProperty]
        private string _activeProfileName = string.Empty;

        [ObservableProperty]
        private ObservableCollection<GitConfigEntry> _currentConfig = new();

        // -- 配置方案列表 --
        [ObservableProperty]
        private ObservableCollection<GitProfile> _profiles = new();

        // -- 编辑弹窗状态 --
        [ObservableProperty]
        private GitProfile? _editingProfile;

        [ObservableProperty]
        private string _editProfileName = string.Empty;

        [ObservableProperty]
        private ObservableCollection<GitConfigEntry> _editEntries = new();

        public GitConfigViewModel(
            GitConfigService gitConfig,
            JsonGitProfileStore profileStore,
            ILogger? logger = null)
        {
            _gitConfig = gitConfig;
            _profileStore = profileStore;
            _logger = logger;
        }

        // 页面加载时：读取全部当前配置 + 加载方案列表
        public async Task LoadAsync()
        {
            await RefreshCurrentAsync();
            LoadProfiles();
        }

        // ==================== 当前生效配置 ====================

        [RelayCommand]
        public async Task RefreshCurrent()
        {
            await RefreshCurrentAsync();
        }

        private async Task RefreshCurrentAsync()
        {
            var all = await _gitConfig.ListAllAsync();
            CurrentConfig.Clear();
            foreach (var (key, value) in all)
                CurrentConfig.Add(new GitConfigEntry { Key = key, Value = value });

            // 尝试匹配已保存的方案，识别当前使用的配置名
            DetectActiveProfile();
        }

        // 比较当前 git config 与已保存方案，找出匹配的方案名
        private void DetectActiveProfile()
        {
            ActiveProfileName = "";
            if (CurrentConfig.Count == 0) return;

            foreach (var profile in Profiles)
            {
                if (profile.Config.Count == 0) continue;
                var match = profile.Config.All(kv =>
                {
                    var entry = CurrentConfig.FirstOrDefault(e => e.Key == kv.Key);
                    return entry != null && entry.Value == kv.Value;
                });
                if (match)
                {
                    ActiveProfileName = profile.Name;
                    return;
                }
            }
        }

        // ==================== 配置方案管理 ====================

        private void LoadProfiles()
        {
            Profiles = new ObservableCollection<GitProfile>(_profileStore.Load());
        }

        private void SaveProfiles()
        {
            _profileStore.Save(Profiles.ToList());
        }

        // 切换：将选中方案的所有键值对写入 git config --global
        [RelayCommand]
        public async Task SwitchProfile(GitProfile profile)
        {
            foreach (var (key, value) in profile.Config)
                await _gitConfig.SetAsync(key, value);

            ActiveProfileName = profile.Name;
            _logger?.Info($"Switched to git profile: {profile.Name} ({profile.Config.Count} keys)");
            await RefreshCurrentAsync();
        }

        // 打开新增对话框
        [RelayCommand]
        public void OpenAddDialog()
        {
            EditingProfile = null;
            EditProfileName = string.Empty;
            EditEntries = new ObservableCollection<GitConfigEntry>();
        }

        // 复制方案：深拷贝 Config 并打开编辑弹窗，名称加" - 副本"后缀
        [RelayCommand]
        public void OpenCopyDialog(GitProfile profile)
        {
            EditingProfile = null;
            EditProfileName = profile.Name + " - 副本";
            var entries = profile.Config
                .Select(kv => new GitConfigEntry { Key = kv.Key, Value = kv.Value })
                .ToList();
            EditEntries = new ObservableCollection<GitConfigEntry>(entries);
        }

        // 打开编辑对话框（预填现有键值对）
        [RelayCommand]
        public void OpenEditDialog(GitProfile profile)
        {
            EditingProfile = profile;
            EditProfileName = profile.Name;
            var entries = profile.Config
                .Select(kv => new GitConfigEntry { Key = kv.Key, Value = kv.Value })
                .ToList();
            EditEntries = new ObservableCollection<GitConfigEntry>(entries);
        }

        // 编辑弹窗中新增一行空键值对
        [RelayCommand]
        public void AddEditEntry()
        {
            EditEntries.Add(new GitConfigEntry());
        }

        // 编辑弹窗中移除一行
        [RelayCommand]
        public void RemoveEditEntry(GitConfigEntry entry)
        {
            EditEntries.Remove(entry);
        }

        // 确认保存（新增或编辑）
        [RelayCommand]
        public void SaveProfile()
        {
            if (string.IsNullOrWhiteSpace(EditProfileName) || EditEntries.Count == 0)
                return;

            // 从编辑列表构建 Config 字典
            var config = new Dictionary<string, string>();
            foreach (var entry in EditEntries)
            {
                if (!string.IsNullOrWhiteSpace(entry.Key))
                    config[entry.Key] = entry.Value ?? "";
            }

            if (config.Count == 0) return;

            if (EditingProfile != null)
            {
                EditingProfile.Name = EditProfileName;
                EditingProfile.Config = config;
                _logger?.Info($"Git profile updated: {EditProfileName} ({config.Count} keys)");
            }
            else
            {
                Profiles.Add(new GitProfile { Name = EditProfileName, Config = config });
                _logger?.Info($"Git profile added: {EditProfileName} ({config.Count} keys)");
            }

            SaveProfiles();
        }

        // 删除方案
        [RelayCommand]
        public void DeleteProfile(GitProfile profile)
        {
            Profiles.Remove(profile);
            _logger?.Info($"Git profile deleted: {profile.Name}");
            SaveProfiles();
        }
    }
}

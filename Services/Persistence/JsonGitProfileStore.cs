using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using WinQuick.Models;
using WinQuick.Services.Logging;

namespace WinQuick.Services.Persistence
{
    // Git 配置方案持久化：保存/加载方案列表到 %LocalAppData%\WinQuick\git-profiles.json
    public class JsonGitProfileStore
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _options = new() { WriteIndented = true };
        private readonly ILogger? _logger;

        public JsonGitProfileStore(ILogger? logger = null)
        {
            _logger = logger;
            _filePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick", "git-profiles.json");
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        }

        public List<GitProfile> Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return new List<GitProfile>();
                var json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<List<GitProfile>>(json) ?? new List<GitProfile>();
            }
            catch (Exception ex)
            {
                _logger?.Error($"JsonGitProfileStore.Load failed: {ex.Message}", ex);
                return new List<GitProfile>();
            }
        }

        public void Save(List<GitProfile> profiles)
        {
            try
            {
                var json = JsonSerializer.Serialize(profiles, _options);
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                _logger?.Error($"JsonGitProfileStore.Save failed: {ex.Message}", ex);
            }
        }
    }
}

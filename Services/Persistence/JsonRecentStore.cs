using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using WinQuick.Models;
using WinQuick.Services.Logging;

namespace WinQuick.Services.Persistence
{
    public class JsonRecentStore : IRecentStore
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _options = new() { WriteIndented = true };
        private readonly ILogger? _logger;

        public JsonRecentStore(ILogger? logger = null)
        {
            _logger = logger;
            _filePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick", "recent.json");
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        }

        public List<RecentEntry> LoadRecent()
        {
            try
            {
                if (!File.Exists(_filePath)) return new List<RecentEntry>();
                var json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<List<RecentEntry>>(json) ?? new List<RecentEntry>();
            }
            catch (Exception ex)
            {
                _logger?.Error($"JsonRecentStore.LoadRecent failed: {ex.Message}", ex);
                return new List<RecentEntry>();
            }
        }

        public void SaveRecent(List<RecentEntry> recent)
        {
            try
            {
                var json = JsonSerializer.Serialize(recent, _options);
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                _logger?.Error($"JsonRecentStore.SaveRecent failed: {ex.Message}", ex);
            }
        }

        public void AddRecent(string nodeName)
        {
            System.Diagnostics.Debug.WriteLine($"[JsonRecentStore] AddRecent: {nodeName}, file: {_filePath}");
            var recent = LoadRecent();
            System.Diagnostics.Debug.WriteLine($"[JsonRecentStore] LoadRecent returned {recent.Count} entries");
            var existing = recent.FirstOrDefault(r => r.Name == nodeName);
            if (existing != null)
            {
                existing.LastConnected = DateTime.Now;
                existing.ConnectCount++;
                System.Diagnostics.Debug.WriteLine($"[JsonRecentStore] Updated existing entry, ConnectCount: {existing.ConnectCount}");
            }
            else
            {
                recent.Insert(0, new RecentEntry { Name = nodeName, LastConnected = DateTime.Now, ConnectCount = 1 });
                System.Diagnostics.Debug.WriteLine($"[JsonRecentStore] Inserted new entry");
            }
            recent = recent.OrderByDescending(r => r.LastConnected).Take(10).ToList();
            System.Diagnostics.Debug.WriteLine($"[JsonRecentStore] After ordering and Take(10): {recent.Count} entries");
            SaveRecent(recent);
            System.Diagnostics.Debug.WriteLine($"[JsonRecentStore] Saved to {_filePath}");
        }
    }
}

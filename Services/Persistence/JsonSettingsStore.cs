using System;
using System.IO;
using System.Text.Json;
using WinQuick.Services.Logging;

namespace WinQuick.Services.Persistence
{
    public class JsonSettingsStore<T> : ISettingsStore<T> where T : class, new()
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _options = new() { WriteIndented = true };
        private readonly ILogger? _logger;

        public JsonSettingsStore(string filePath = "", ILogger? logger = null)
        {
            _logger = logger;
            _filePath = string.IsNullOrEmpty(filePath)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "WinQuick", "settings.json")
                : filePath;

            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        }

        public T Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return new T();
                var json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<T>(json) ?? new T();
            }
            catch (Exception ex)
            {
                _logger?.Error($"JsonSettingsStore.Load failed: {ex.Message}", ex);
                return new T();
            }
        }

        public void Save(T settings)
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, _options);
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                _logger?.Error($"JsonSettingsStore.Save failed: {ex.Message}", ex);
            }
        }
    }
}

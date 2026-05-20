# Architecture Refactoring Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Refactor WinQuick from a monolithic MainPanelPage with inline cards and manual service instantiation into a decoupled architecture with DI, reusable UserControl cards, logging abstraction, and split persistence.

**Architecture:** Add Microsoft.Extensions.DependencyInjection for DI. Split YamlConfigService into pure YAML parsing + separate persistence stores. Extract 5 inline cards from MainPanelPage into UserControls. Add ILogger abstraction with FileLogger implementation. Each phase leaves the app building and functional.

**Tech Stack:** WinUI 3, .NET 8, CommunityToolkit.Mvvm, Microsoft.Extensions.DependencyInjection

---

## Phase 1: DI Infrastructure + Logging + Persistence

### Task 1.1: Add NuGet packages

**Files:**
- Modify: `WinQuick.csproj`

- [ ] **Step 1: Add Microsoft.Extensions.DependencyInjection package**

Run:
```bash
cd D:/Project/TeaBag/WinQuick && dotnet add package Microsoft.Extensions.DependencyInjection
```

- [ ] **Step 2: Build to verify**

Run: `dotnet build -c Debug`
Expected: 0 errors.

---

### Task 1.2: Create ILogger interface

**Files:**
- Create: `Services/Logging/ILogger.cs`

- [ ] **Step 1: Write ILogger.cs**

```csharp
using System;

namespace WinQuick.Services.Logging
{
    public enum LogLevel
    {
        Debug,
        Info,
        Warn,
        Error
    }

    public interface ILogger
    {
        void Log(LogLevel level, string message, Exception? ex = null);
        void Debug(string message);
        void Info(string message);
        void Warn(string message);
        void Error(string message, Exception? ex = null);
    }
}
```

- [ ] **Step 2: Build to verify**

Run: `dotnet build -c Debug`
Expected: 0 errors.

---

### Task 1.3: Create FileLogger

**Files:**
- Create: `Services/Logging/FileLogger.cs`

- [ ] **Step 1: Write FileLogger.cs**

```csharp
using System;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace WinQuick.Services.Logging
{
    public class FileLogger : ILogger, IDisposable
    {
        private readonly string _logDir;
        private readonly Channel<string> _channel;
        private readonly CancellationTokenSource _cts;
        private readonly Task _writeTask;
        private long _currentSize;

        public FileLogger()
        {
            _logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick", "logs");
            Directory.CreateDirectory(_logDir);

            _channel = Channel.CreateBounded<string>(new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });
            _cts = new CancellationTokenSource();
            _writeTask = Task.Run(() => ProcessQueue(_cts.Token));
        }

        public void Log(LogLevel level, string message, Exception? ex = null)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
            if (ex != null)
                line += $"\n{ex}";

            // 非阻塞写入 channel
            _channel.Writer.TryWrite(line);
        }

        public void Debug(string message) => Log(LogLevel.Debug, message);
        public void Info(string message) => Log(LogLevel.Info, message);
        public void Warn(string message) => Log(LogLevel.Warn, message);
        public void Error(string message, Exception? ex = null) => Log(LogLevel.Error, message, ex);

        private async Task ProcessQueue(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var line = await _channel.Reader.ReadAsync(ct);
                    var filePath = GetLogFilePath();

                    // 轮转：超过 5MB 切新文件
                    if (_currentSize > 5 * 1024 * 1024)
                    {
                        _currentSize = 0;
                        filePath = GetLogFilePath(); // 新文件名（含时间戳）
                        filePath = filePath.Replace(".log", $"_{DateTime.Now:HHmmss}.log");
                    }

                    File.AppendAllText(filePath, line + Environment.NewLine);
                    _currentSize += line.Length;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    System.Diagnostics.Debug.WriteLine("FileLogger: write failed");
                }
            }
        }

        private string GetLogFilePath()
        {
            CleanOldLogs();
            return Path.Combine(_logDir, $"{DateTime.Now:yyyy-MM-dd}.log");
        }

        private void CleanOldLogs()
        {
            try
            {
                var cutoff = DateTime.Now.AddDays(-7);
                foreach (var file in Directory.GetFiles(_logDir, "*.log"))
                {
                    if (File.GetCreationTime(file) < cutoff)
                        File.Delete(file);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _channel.Writer.Complete();
            try { _writeTask.Wait(2000); } catch { }
            _cts.Dispose();
        }
    }
}
```

- [ ] **Step 2: Build to verify**

Run: `dotnet build -c Debug`
Expected: 0 errors.

---

### Task 1.4: Create CompositeLogger

**Files:**
- Create: `Services/Logging/CompositeLogger.cs`

- [ ] **Step 1: Write CompositeLogger.cs**

```csharp
using System;
using System.Collections.Generic;

namespace WinQuick.Services.Logging
{
    public class CompositeLogger : ILogger
    {
        private readonly List<ILogger> _sinks;

        public CompositeLogger() { _sinks = new List<ILogger>(); }
        public CompositeLogger(IEnumerable<ILogger> sinks) { _sinks = new List<ILogger>(sinks); }

        public void AddSink(ILogger sink) => _sinks.Add(sink);

        public void Log(LogLevel level, string message, Exception? ex = null)
        {
            foreach (var sink in _sinks)
                sink.Log(level, message, ex);
        }

        public void Debug(string message) => Log(LogLevel.Debug, message);
        public void Info(string message) => Log(LogLevel.Info, message);
        public void Warn(string message) => Log(LogLevel.Warn, message);
        public void Error(string message, Exception? ex = null) => Log(LogLevel.Error, message, ex);
    }
}
```

- [ ] **Step 2: Build to verify**

Run: `dotnet build -c Debug`
Expected: 0 errors.

---

### Task 1.5: Create ISettingsStore

**Files:**
- Create: `Services/Persistence/ISettingsStore.cs`

- [ ] **Step 1: Write ISettingsStore.cs**

```csharp
namespace WinQuick.Services.Persistence
{
    public interface ISettingsStore<T> where T : class, new()
    {
        T Load();
        void Save(T settings);
    }
}
```

---

### Task 1.6: Create JsonSettingsStore

**Files:**
- Create: `Services/Persistence/JsonSettingsStore.cs`

- [ ] **Step 1: Write JsonSettingsStore.cs**

```csharp
using System;
using System.IO;
using System.Text.Json;

namespace WinQuick.Services.Persistence
{
    public class JsonSettingsStore<T> : ISettingsStore<T> where T : class, new()
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _options = new() { WriteIndented = true };

        public JsonSettingsStore(string filePath = "")
        {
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
                System.Diagnostics.Debug.WriteLine($"JsonSettingsStore.Load failed: {ex.Message}");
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
                System.Diagnostics.Debug.WriteLine($"JsonSettingsStore.Save failed: {ex.Message}");
            }
        }
    }
}
```

---

### Task 1.7: Create IRecentStore

**Files:**
- Create: `Services/Persistence/IRecentStore.cs`

- [ ] **Step 1: Write IRecentStore.cs**

```csharp
using System.Collections.Generic;

namespace WinQuick.Services.Persistence
{
    public interface IRecentStore
    {
        List<RecentEntry> LoadRecent();
        void SaveRecent(List<RecentEntry> recent);
        void AddRecent(string nodeName);
    }
}
```

---

### Task 1.8: Create JsonRecentStore

**Files:**
- Create: `Services/Persistence/JsonRecentStore.cs`

- [ ] **Step 1: Write JsonRecentStore.cs**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WinQuick.Services.Persistence
{
    public class JsonRecentStore : IRecentStore
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _options = new() { WriteIndented = true };

        public JsonRecentStore()
        {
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
                System.Diagnostics.Debug.WriteLine($"JsonRecentStore.LoadRecent failed: {ex.Message}");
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
                System.Diagnostics.Debug.WriteLine($"JsonRecentStore.SaveRecent failed: {ex.Message}");
            }
        }

        public void AddRecent(string nodeName)
        {
            var recent = LoadRecent();
            var existing = recent.FirstOrDefault(r => r.Name == nodeName);
            if (existing != null)
            {
                existing.LastConnected = DateTime.Now;
                existing.ConnectCount++;
            }
            else
            {
                recent.Insert(0, new RecentEntry { Name = nodeName, LastConnected = DateTime.Now, ConnectCount = 1 });
            }
            recent = recent.OrderByDescending(r => r.LastConnected).Take(10).ToList();
            SaveRecent(recent);
        }
    }
}
```

---

### Task 1.9: Refactor YamlConfigService — remove persistence methods

**Files:**
- Modify: `Services/YamlConfigService.cs`

- [ ] **Step 1: Remove persistence methods and inner types from YamlConfigService.cs**

Remove the following methods:
- `LoadSettings()`
- `SaveSettings(AppSettings settings)`
- `LoadRecent()`
- `SaveRecent(List<RecentEntry> recent)`
- `AddRecent(string nodeName)`

Remove the inner types:
- `AppSettings` class → move to `Models/AppSettings.cs`
- `RecentEntry` class → move to `Models/RecentEntry.cs`

- [ ] **Step 2: Create Models/AppSettings.cs**

```csharp
namespace WinQuick.Models
{
    public class AppSettings
    {
        public string LastSelectedNode { get; set; } = string.Empty;
        public string ProxyMode { get; set; } = "local";
        public int LocalHttpPort { get; set; } = 7890;
        public int LocalSocksPort { get; set; } = 7891;
        public string ActiveConfigFile { get; set; } = string.Empty;
        public bool AutoConnect { get; set; } = false;
    }
}
```

- [ ] **Step 3: Create Models/RecentEntry.cs**

```csharp
using System;

namespace WinQuick.Models
{
    public class RecentEntry
    {
        public string Name { get; set; } = string.Empty;
        public DateTime LastConnected { get; set; }
        public int ConnectCount { get; set; }
    }
}
```

- [ ] **Step 4: Verify YamlConfigService builds**

Run: `dotnet build -c Debug`
Expected: 0 errors.

---

### Task 1.10: Update ProxyService to accept ILogger

**Files:**
- Modify: `Services/ProxyService.cs`

- [ ] **Step 1: Add ILogger field and update constructor**

```csharp
// Add using WinQuick.Services.Logging; at top
// Add field:
private readonly ILogger? _logger;

// Update constructor:
public ProxyService(YamlConfigService configService, ILogger? logger = null)
{
    _configService = configService;
    _logger = logger;
    _singBoxPath = Path.Combine(AppContext.BaseDirectory, "Tools", "sing-box.exe");
    _tempDir = Path.Combine(Path.GetTempPath(), "WinQuick", "sing-box");
    Directory.CreateDirectory(_tempDir);
}
```

- [ ] **Step 2: Add log calls at key points**

In `Connect()`:
```csharp
// Before starting:
_logger?.Info($"Connecting to {node.Name} ({node.Server}:{node.Port}), mode={mode}");

// After start:
_logger?.Info("sing-box started successfully");

// In catch:
_logger?.Error($"Connect failed: {ex.Message}", ex);
```

In `Disconnect()`:
```csharp
_logger?.Info("Disconnecting proxy");
```

In `SetSystemProxy()`:
```csharp
// After setting:
_logger?.Info($"System proxy {(enable ? "enabled" : "disabled")} on port {port}");
```

---

### Task 1.11: Configure DI in App.xaml.cs

**Files:**
- Modify: `App.xaml.cs`

- [ ] **Step 1: Add DI registration in App constructor**

```csharp
using System;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using WinQuick.Models;
using WinQuick.Services;
using WinQuick.Services.Logging;
using WinQuick.Services.Persistence;
using WinQuick.ViewModels;

namespace WinQuick
{
    public partial class App : Application
    {
        public static MainWindow? MainWindow { get; private set; }
        private Window? _window;

        public App()
        {
            InitializeComponent();
            ConfigureServices();
        }

        private void ConfigureServices()
        {
            var services = new ServiceCollection();

            // Logging
            var fileLogger = new FileLogger();
            var compositeLogger = new CompositeLogger();
            compositeLogger.AddSink(fileLogger);
            services.AddSingleton<ILogger>(compositeLogger);
            services.AddSingleton(compositeLogger);

            // Persistence
            services.AddSingleton<ISettingsStore<AppSettings>>(
                new JsonSettingsStore<AppSettings>());
            services.AddSingleton<IRecentStore, JsonRecentStore>();

            // Core services
            services.AddSingleton<YamlConfigService>();
            services.AddSingleton<ProxyService>();

            // ViewModels
            services.AddSingleton<ProxyViewModel>();

            var provider = services.BuildServiceProvider();
            Ioc.Default.ConfigureServices(provider);
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            _window = new MainWindow();
            MainWindow = _window as MainWindow;
            _window.Activate();
        }
    }
}
```

---

## Phase 2: Extract Cards

### Task 2.1: Add CardStyle to App.xaml

**Files:**
- Modify: `App.xaml`

- [ ] **Step 1: Add CardStyle resource**

Replace the current placeholder `<Application.Resources>` content with:

```xml
    <Application.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <XamlControlsResources xmlns="using:Microsoft.UI.Xaml.Controls" />
            </ResourceDictionary.MergedDictionaries>

            <Style x:Key="CardStyle" TargetType="Grid">
                <Setter Property="Background" Value="{ThemeResource CardBackgroundFillColorDefaultBrush}" />
                <Setter Property="BorderBrush" Value="{ThemeResource CardStrokeColorDefaultBrush}" />
                <Setter Property="BorderThickness" Value="1" />
                <Setter Property="CornerRadius" Value="8" />
                <Setter Property="Padding" Value="16" />
                <Setter Property="Margin" Value="0,0,0,12" />
            </Style>
        </ResourceDictionary>
    </Application.Resources>
```

---

### Task 2.2: Extract ProxySettingsCard

**Files:**
- Create: `Views/Cards/ProxySettingsCard.xaml`
- Create: `Views/Cards/ProxySettingsCard.xaml.cs`

- [ ] **Step 1: Write ProxySettingsCard.xaml**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<UserControl
    x:Class="WinQuick.Views.Cards.ProxySettingsCard"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:helpers="using:WinQuick.Helpers">

    <UserControl.Resources>
        <helpers:EnumToBoolConverter x:Key="EnumToBoolConverter" />
    </UserControl.Resources>

    <Grid Style="{StaticResource CardStyle}" Padding="16,16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock
            Grid.Row="0"
            Margin="0,0,0,12"
            Text="代理设置"
            Style="{StaticResource BodyStrongTextBlockStyle}" />
        <Grid Grid.Row="1">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="*" />
                <ColumnDefinition Width="Auto" />
            </Grid.ColumnDefinitions>
            <StackPanel Orientation="Horizontal" Spacing="6">
                <RadioButton Content="系统代理" Tag="System"
                             IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=System, Mode=TwoWay}" />
                <RadioButton Content="本地端口" Tag="Local"
                             IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=Local, Mode=TwoWay}" />
                <RadioButton Content="应用内" Tag="App"
                             IsChecked="{x:Bind ViewModel.SelectedMode, Converter={StaticResource EnumToBoolConverter}, ConverterParameter=App, Mode=TwoWay}" />
            </StackPanel>
            <StackPanel Grid.Column="1" Orientation="Horizontal" Spacing="8">
                <Button Content="连接" Click="OnConnectClick"
                        IsEnabled="{x:Bind ViewModel.HasConfig, Mode=OneWay}" />
                <Button Content="断开" Click="OnDisconnectClick"
                        IsEnabled="{x:Bind ViewModel.IsConnected, Mode=OneWay}" />
            </StackPanel>
        </Grid>
    </Grid>
</UserControl>
```

- [ ] **Step 2: Write ProxySettingsCard.xaml.cs**

```csharp
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    public sealed partial class ProxySettingsCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public ProxySettingsCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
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
```

---

### Task 2.3: Extract ProxyStatusBanner

**Files:**
- Create: `Views/Cards/ProxyStatusBanner.xaml`
- Create: `Views/Cards/ProxyStatusBanner.xaml.cs`

- [ ] **Step 1: Write ProxyStatusBanner.xaml**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<UserControl
    x:Class="WinQuick.Views.Cards.ProxyStatusBanner"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

    <Border Padding="12,8" CornerRadius="6"
            Background="{ThemeResource AccentFillColorDefaultBrush}">
        <TextBlock
            Text="{x:Bind ViewModel.StatusText, Mode=OneWay}"
            Foreground="{ThemeResource TextOnAccentFillColorPrimaryBrush}" />
    </Border>
</UserControl>
```

- [ ] **Step 2: Write ProxyStatusBanner.xaml.cs**

```csharp
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    public sealed partial class ProxyStatusBanner : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public ProxyStatusBanner()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }
    }
}
```

---

### Task 2.4: Extract RecentConnectionsCard

**Files:**
- Create: `Views/Cards/RecentConnectionsCard.xaml`
- Create: `Views/Cards/RecentConnectionsCard.xaml.cs`

- [ ] **Step 1: Write RecentConnectionsCard.xaml**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<UserControl
    x:Class="WinQuick.Views.Cards.RecentConnectionsCard"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:services="using:WinQuick.Services">

    <Grid Style="{StaticResource CardStyle}" Padding="16,16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock
            Grid.Row="0"
            Margin="0,0,0,8"
            Text="最近连接"
            Style="{StaticResource BodyStrongTextBlockStyle}" />
        <ListView
            Grid.Row="1"
            ItemsSource="{x:Bind ViewModel.RecentNodes, Mode=OneWay}"
            SelectionMode="None"
            ScrollViewer.HorizontalScrollBarVisibility="Auto">
            <ListView.ItemsPanel>
                <ItemsPanelTemplate>
                    <StackPanel Orientation="Horizontal" Spacing="8" />
                </ItemsPanelTemplate>
            </ListView.ItemsPanel>
            <ListView.ItemTemplate>
                <DataTemplate x:DataType="services:RecentEntry">
                    <Button Content="{x:Bind Name}" Click="OnRecentClick"
                            Padding="10,6" />
                </DataTemplate>
            </ListView.ItemTemplate>
        </ListView>
    </Grid>
</UserControl>
```

- [ ] **Step 2: Write RecentConnectionsCard.xaml.cs**

```csharp
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    public sealed partial class RecentConnectionsCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public RecentConnectionsCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        private async void OnRecentClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is RecentEntry entry)
                await ViewModel.QuickConnect(entry);
        }
    }
}
```

---

### Task 2.5: Extract NodeListCard

**Files:**
- Create: `Views/Cards/NodeListCard.xaml`
- Create: `Views/Cards/NodeListCard.xaml.cs`

- [ ] **Step 1: Write NodeListCard.xaml**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<UserControl
    x:Class="WinQuick.Views.Cards.NodeListCard"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:viewmodels="using:WinQuick.ViewModels"
    xmlns:models="using:WinQuick.Models">

    <Grid Style="{StaticResource CardStyle}" Padding="16,16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" MaxHeight="400" />
        </Grid.RowDefinitions>
        <StackPanel Grid.Row="0" Orientation="Horizontal" Spacing="12" Margin="0,0,0,12">
            <TextBlock Text="全部节点" Style="{StaticResource BodyStrongTextBlockStyle}" />
            <TextBlock
                Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                Style="{StaticResource CaptionTextBlockStyle}">
                <Run Text="{x:Bind ViewModel.NodeCount, Mode=OneWay}" />
                <Run Text=" 个节点" />
            </TextBlock>
        </StackPanel>
        <TextBox
            Grid.Row="1"
            PlaceholderText="搜索节点..."
            Text="{x:Bind ViewModel.SearchText, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"
            Margin="0,0,0,12" />
        <ListView
            Grid.Row="2"
            ItemsSource="{x:Bind ViewModel.FilteredGroups, Mode=OneWay}"
            SelectionMode="None">
            <ListView.ItemTemplate>
                <DataTemplate x:DataType="viewmodels:CountryGroup">
                    <StackPanel>
                        <TextBlock
                            Style="{StaticResource BodyStrongTextBlockStyle}"
                            Margin="0,8,0,4">
                            <Run Text="{x:Bind Flag}" />
                            <Run Text="  " />
                            <Run Text="{x:Bind Country}" />
                            <Run Text=" (" />
                            <Run Text="{x:Bind NodeCount}" />
                            <Run Text=")" />
                        </TextBlock>
                        <ListView
                            ItemsSource="{x:Bind Nodes}"
                            SelectionMode="Single"
                            SelectionChanged="OnNodeSelected">
                            <ListView.ItemTemplate>
                                <DataTemplate x:DataType="models:ProxyNode">
                                    <Grid Padding="12,8" ColumnSpacing="12">
                                        <Grid.ColumnDefinitions>
                                            <ColumnDefinition Width="*" />
                                            <ColumnDefinition Width="Auto" />
                                        </Grid.ColumnDefinitions>
                                        <StackPanel Grid.Column="0">
                                            <TextBlock Text="{x:Bind Name}" />
                                            <TextBlock
                                                Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                                                Style="{StaticResource CaptionTextBlockStyle}">
                                                <Run Text="{x:Bind Type}" />
                                                <Run Text=" · " />
                                                <Run Text="{x:Bind Server}" />
                                                <Run Text=":" />
                                                <Run Text="{x:Bind Port}" />
                                            </TextBlock>
                                        </StackPanel>
                                        <TextBlock
                                            Grid.Column="1"
                                            Text="{x:Bind CountryFlag}"
                                            VerticalAlignment="Center" />
                                    </Grid>
                                </DataTemplate>
                            </ListView.ItemTemplate>
                        </ListView>
                    </StackPanel>
                </DataTemplate>
            </ListView.ItemTemplate>
        </ListView>
    </Grid>
</UserControl>
```

- [ ] **Step 2: Write NodeListCard.xaml.cs**

```csharp
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using WinQuick.Models;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    public sealed partial class NodeListCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public NodeListCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

        private void OnNodeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (sender is ListView lv && lv.SelectedItem is ProxyNode node)
                ViewModel.SelectedNode = node;
        }
    }
}
```

---

### Task 2.6: Extract ImportConfigCard

**Files:**
- Create: `Views/Cards/ImportConfigCard.xaml`
- Create: `Views/Cards/ImportConfigCard.xaml.cs`

- [ ] **Step 1: Write ImportConfigCard.xaml**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<UserControl
    x:Class="WinQuick.Views.Cards.ImportConfigCard"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">

    <Grid Style="{StaticResource CardStyle}" Padding="16,20">
        <StackPanel HorizontalAlignment="Center" Spacing="8">
            <TextBlock
                Text="导入配置"
                Style="{StaticResource BodyStrongTextBlockStyle}"
                HorizontalAlignment="Center" />
            <TextBlock
                Text="点击选择 Clash 兼容 .yaml 文件"
                Foreground="{ThemeResource TextFillColorSecondaryBrush}"
                Style="{StaticResource CaptionTextBlockStyle}"
                HorizontalAlignment="Center" />
            <Button Content="选择文件" Click="OnImportClick" HorizontalAlignment="Center" />
            <TextBlock
                Text="{x:Bind ViewModel.CurrentConfigFile, Mode=OneWay}"
                Foreground="{ThemeResource TextFillColorTertiaryBrush}"
                Style="{StaticResource CaptionTextBlockStyle}"
                HorizontalAlignment="Center" />
        </StackPanel>
    </Grid>
</UserControl>
```

- [ ] **Step 2: Write ImportConfigCard.xaml.cs**

```csharp
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;
using WinQuick.ViewModels;

namespace WinQuick.Views.Cards
{
    public sealed partial class ImportConfigCard : UserControl
    {
        public ProxyViewModel ViewModel { get; }

        public ImportConfigCard()
        {
            InitializeComponent();
            ViewModel = Ioc.Default.GetRequiredService<ProxyViewModel>();
        }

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
```

---

## Phase 3: Wire Through DI

### Task 3.1: Update ProxyViewModel to use DI persistence stores

**Files:**
- Modify: `ViewModels/ProxyViewModel.cs`

- [ ] **Step 1: Update constructor and references**

Replace the direct `_configService.LoadSettings()` / `_configService.SaveSettings()` / `_configService.LoadRecent()` / `_configService.AddRecent()` calls with the new persistence interfaces:

```csharp
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinQuick.Models;
using WinQuick.Services;
using WinQuick.Services.Persistence;

namespace WinQuick.ViewModels
{
    public partial class ProxyViewModel : ObservableObject
    {
        private readonly YamlConfigService _configService;
        private readonly ProxyService _proxyService;
        private readonly ISettingsStore<AppSettings> _settingsStore;
        private readonly IRecentStore _recentStore;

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

        public ProxyViewModel(
            YamlConfigService configService,
            ProxyService proxyService,
            ISettingsStore<AppSettings> settingsStore,
            IRecentStore recentStore)
        {
            _configService = configService;
            _proxyService = proxyService;
            _settingsStore = settingsStore;
            _recentStore = recentStore;

            _proxyService.ConnectionStateChanged += state =>
            {
                IsConnected = state;
                StatusText = state ? "已连接" : "未连接";
            };

            var settings = _settingsStore.Load();
            SelectedMode = Enum.TryParse<ProxyMode>(settings.ProxyMode, out var mode) ? mode : ProxyMode.Local;
            RecentNodes = new ObservableCollection<RecentEntry>(_recentStore.LoadRecent());
        }

        public async Task ImportYamlFile(string filePath)
        {
            _configService.ImportYaml(filePath);
            CurrentConfigFile = System.IO.Path.GetFileName(filePath);
            HasConfig = true;
            NodeCount = _configService.Nodes.Count;

            RefreshGroupedNodes();
            RefreshRecent();

            var settings = _settingsStore.Load();
            if (!string.IsNullOrEmpty(settings.LastSelectedNode))
            {
                SelectedNode = _configService.FindNode(settings.LastSelectedNode);
            }
        }

        [RelayCommand]
        public async Task Connect()
        {
            if (SelectedNode == null) return;

            var settings = _settingsStore.Load();
            var success = await _proxyService.Connect(
                SelectedNode, SelectedMode, settings.LocalHttpPort, settings.LocalSocksPort);

            if (success)
            {
                settings.LastSelectedNode = SelectedNode.Name;
                settings.ProxyMode = SelectedMode.ToString().ToLower();
                _settingsStore.Save(settings);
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
            _ = value;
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
            RecentNodes = new ObservableCollection<RecentEntry>(_recentStore.LoadRecent());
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
```

---

### Task 3.2: Update MainPanelPage.xaml to compose cards

**Files:**
- Modify: `Views/Pages/MainPanelPage.xaml` (MOVED from `MainPanelPage.xaml`)

Wait — we need to decide: keep pages at the root level or move to `Views/Pages/`?

**Decision: Keep existing file locations for Phase 3** to minimize risk. Only new card files go in `Views/Cards/`. Move of existing page files can happen later as a separate cleanup step.

- [ ] **Step 1: Rewrite MainPanelPage.xaml to compose cards**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<Page
    mc:Ignorable="d"
    x:Class="WinQuick.MainPanelPage"
    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
    xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
    xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:cards="using:WinQuick.Views.Cards"
    xmlns:helpers="using:WinQuick.Helpers"
    xmlns:viewmodels="using:WinQuick.ViewModels"
    xmlns:models="using:WinQuick.Models"
    xmlns:services="using:WinQuick.Services">

    <Page.Resources>
        <helpers:EnumToBoolConverter x:Key="EnumToBoolConverter" />
    </Page.Resources>

    <Grid>
        <Grid.ColumnDefinitions>
            <ColumnDefinition Width="*" />
            <ColumnDefinition Width="10000*" MaxWidth="1048" />
            <ColumnDefinition Width="*" />
        </Grid.ColumnDefinitions>

        <ScrollViewer Grid.Column="1" HorizontalScrollBarVisibility="Disabled">
            <StackPanel Margin="24,36,24,0">
                <TextBlock
                    Margin="0,0,0,24"
                    Style="{StaticResource TitleTextBlockStyle}"
                    Text="主面板" />
                <cards:ProxySettingsCard />
                <cards:ProxyStatusBanner Margin="0,0,0,12" />
                <cards:RecentConnectionsCard />
                <cards:NodeListCard />
                <cards:ImportConfigCard />
            </StackPanel>
        </ScrollViewer>
    </Grid>
</Page>
```

---

### Task 3.3: Update MainPanelPage code-behind to remove service instantiation

**Files:**
- Modify: `MainPanelPage.xaml.cs`

- [ ] **Step 1: Simplify MainPanelPage.xaml.cs**

```csharp
using Microsoft.UI.Xaml.Controls;

namespace WinQuick
{
    public sealed partial class MainPanelPage : Page
    {
        public MainPanelPage()
        {
            InitializeComponent();
        }
    }
}
```

Note: Remove all using directives that are no longer needed. All service logic moves to the DI container and card UserControls.

The initial config loading logic (lines 29-37 in the original) that loads settings on startup should move to `ProxyViewModel` constructor. Let's verify it's there — yes, it's already handled in the updated `ProxyViewModel` constructor via `_recentStore.LoadRecent()` and `_settingsStore.Load()`.

The `ActiveConfigFile` auto-load is lost. Add it to `ProxyViewModel`:

In `ProxyViewModel` constructor, add after `RecentNodes` line:
```csharp
var settings = _settingsStore.Load();
// ... existing SelectedMode line ...
if (!string.IsNullOrEmpty(settings.ActiveConfigFile))
{
    var configPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinQuick", "configs", settings.ActiveConfigFile);
    if (System.IO.File.Exists(configPath))
        _ = ImportYamlFile(configPath);
}
```

Also need to update the `ActiveConfigFile` persistence: in `ImportYamlFile`, save:

After `CurrentConfigFile = ...`:
```csharp
var settings = _settingsStore.Load();
settings.ActiveConfigFile = CurrentConfigFile;
_settingsStore.Save(settings);
```

---

### Task 3.4: Update DeployPage.xaml.cs to use DI (remove broken code)

**Files:**
- Modify: `DeployPage.xaml.cs`

No changes needed. The DeployPage already just shows a ContentDialog. But the `using System;` is fine.

---

## Phase 4: Cleanup

### Task 4.1: Final build verification

- [ ] **Step 1: Build entire project**

Run: `dotnet build -c Debug`
Expected: 0 errors.

- [ ] **Step 2: Verify no regression in file structure**

Run: `git status`
Expected: New files in Services/Logging/, Services/Persistence/, Views/Cards/, Models/AppSettings.cs, Models/RecentEntry.cs. Modified: WinQuick.csproj, App.xaml, App.xaml.cs, MainPanelPage.xaml, MainPanelPage.xaml.cs, ProxyViewModel.cs, YamlConfigService.cs, ProxyService.cs.

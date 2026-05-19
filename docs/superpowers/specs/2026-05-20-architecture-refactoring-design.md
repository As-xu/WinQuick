# WinQuick Architecture Refactoring Design

**Date**: 2026-05-20
**Status**: Approved

## Context

WinQuick is a WinUI 3 desktop app with frame-based navigation. Currently, all proxy functionality lives in a single `MainPanelPage.xaml` (233 lines) with inline card layouts, and services are manually instantiated in page code-behind. The app will grow to include more menus and feature cards. This design establishes a scalable architecture with proper decoupling.

## Goals

1. **Decouple feature cards** from pages so cards can be composed and reused across pages
2. **Introduce DI** so shared services (ProxyService, settings, logging) are accessible across pages
3. **Extract logging** and **persistence** into their own abstractions
4. **Keep existing functionality working** throughout the refactoring
5. **Minimize ceremony** — no excessive abstraction for a small-but-growing project

## Non-Goals

- MVVM toolkit migration (already using CommunityToolkit.Mvvm, staying with it)
- Navigation framework replacement (keeping the NavigationView + Frame pattern)
- Test infrastructure (can add later when needed)

## Architecture Overview

```
WinQuick
├── App.xaml.cs                    # DI container setup
├── Services/
│   ├── Logging/
│   │   ├── ILogger.cs             # Logging interface
│   │   ├── FileLogger.cs          # File-based logger with rotation
│   │   └── CompositeLogger.cs     # Multi-sink logger
│   ├── Persistence/
│   │   ├── ISettingsStore.cs      # Generic settings store interface
│   │   ├── JsonSettingsStore.cs   # JSON file implementation
│   │   ├── IRecentStore.cs        # Recent connections store interface
│   │   └── JsonRecentStore.cs     # JSON file implementation
│   ├── Parsers/
│   │   ├── IProxyParser.cs        # Protocol parser interface (unchanged)
│   │   └── TrojanParser.cs        # Trojan protocol parser (unchanged)
│   ├── YamlConfigService.cs       # YAML parsing only (refactored)
│   └── ProxyService.cs            # sing-box process + system proxy (refactored)
├── ViewModels/
│   ├── ProxyViewModel.cs          # Main proxy state (unchanged logic, DI-aware)
│   └── ...                        # Future page ViewModels
├── Views/
│   ├── Pages/                     # Page-level compositions
│   │   ├── MainPanelPage.xaml     # Composes cards, ~50 lines
│   │   ├── DeployPage.xaml        # Placeholder, grows with cards
│   │   └── OptimizePage.xaml      # Placeholder, grows with cards
│   └── Cards/                     # Reusable UserControl cards
│       ├── ProxySettingsCard.xaml # Mode toggle + connect/disconnect buttons
│       ├── ProxyStatusBanner.xaml # Connection status indicator
│       ├── RecentConnectionsCard.xaml # Recent connections horizontal list
│       ├── NodeListCard.xaml      # All nodes with search + grouped list
│       └── ImportConfigCard.xaml  # YAML import file picker
├── Models/                        # Data models (unchanged)
├── Helpers/                       # Converters, utilities (unchanged)
└── MainWindow.xaml.cs             # Navigation (minor refactoring)
```

## Layer Details

### 1. Logging (`Services/Logging/`)

Interface:
```csharp
interface ILogger {
    void Log(LogLevel level, string message, Exception? ex = null);
    void Debug(string msg);
    void Info(string msg);
    void Warn(string msg);
    void Error(string msg, Exception? ex = null);
}
```

Implementations:
- **FileLogger**: Writes to `%LocalAppData%\WinQuick\logs\{yyyy-MM-dd}.log`. Auto-rotates when file exceeds 5MB. Keeps last 7 days of logs. Background writes via a bounded channel to avoid blocking callers.
- **CompositeLogger**: Holds multiple `ILogger` instances. Sends each log entry to all sinks. Registered as singleton, so future sinks (e.g., in-memory for log viewer UI) can be added without changing consumers.

Fallback strategy: Before DI container is ready (early startup), use `Debug.WriteLine`. After DI is built, switch to `FileLogger`. `AppSettings.LogLevel` controls minimum level.

### 2. Persistence (`Services/Persistence/`)

Split `YamlConfigService` responsibilities:

- **`YamlConfigService`** → pure YAML parsing. Reads a file, produces `List<ProxyNode>` and `List<ProxyGroup>`. No persistence logic.
- **`ISettingsStore<T>`** `/ `JsonSettingsStore<T>`** → generic settings storage. `AppSettings` is the concrete type. Loads on app start, writes on change. Errors are logged, not thrown.
- **`IRecentStore`** / `JsonRecentStore`** → recent connections CRUD. Same log-and-continue error handling.

Backward compatibility: If a pre-existing `settings.json` is detected, it migrates seamlessly (same file path, same schema).

### 3. Cards (`Views/Cards/`)

Each card is a **UserControl** that:
- Uses `Ioc.Default.GetRequiredService<T>()` to access shared ViewModels
- Applies the shared `CardStyle` from App.xaml resources for visual consistency
- Maintains zero code-behind logic beyond ViewModel resolution

Shared card style (App.xaml):
```xml
<Style x:Key="CardStyle" TargetType="Grid">
    <Setter Property="Background" Value="{ThemeResource CardBackgroundFillColorDefaultBrush}" />
    <Setter Property="BorderBrush" Value="{ThemeResource CardStrokeColorDefaultBrush}" />
    <Setter Property="BorderThickness" Value="1" />
    <Setter Property="CornerRadius" Value="8" />
    <Setter Property="Padding" Value="16" />
    <Setter Property="Margin" Value="0,0,0,12" />
</Style>
```

### 4. Pages (`Views/Pages/`)

Pages become thin composition layers. `MainPanelPage` shrinks from 233 lines to ~50 lines:

```xml
<ScrollViewer ...>
    <StackPanel Margin="24,36,24,0">
        <TextBlock Text="主面板" Style="{StaticResource TitleTextBlockStyle}" Margin="0,0,0,24" />
        <cards:ProxySettingsCard />
        <cards:ProxyStatusBanner />
        <cards:RecentConnectionsCard />
        <cards:NodeListCard />
        <cards:ImportConfigCard />
    </StackPanel>
</ScrollViewer>
```

Page code-behind keeps only page-specific logic. Event handlers that involve file pickers or Window handle operations stay in the page (they need the Window HWND).

### 5. Dependency Injection (`App.xaml.cs`)

Registration order:
1. Logging (needed by everything)
2. Persistence (needed by services)
3. Core services
4. ViewModels (singleton, shared across pages)

```csharp
private void ConfigureServices()
{
    var services = new ServiceCollection();
    services.AddSingleton<ILogger, FileLogger>();
    services.AddSingleton<CompositeLogger>();
    services.AddSingleton(typeof(ISettingsStore<>), typeof(JsonSettingsStore<>));
    services.AddSingleton<IRecentStore, JsonRecentStore>();
    services.AddSingleton<YamlConfigService>();
    services.AddSingleton<ProxyService>();
    services.AddSingleton<ProxyViewModel>();
    var provider = services.BuildServiceProvider();
    Ioc.Default.ConfigureServices(provider);
}
```

Pages and cards access services through `Ioc.Default` — no constructor injection at the Page level (WinUI Page construction is controlled by the Frame, not DI).

### 6. Navigation

Keep the existing NavigationView + Frame pattern. The `_pageMap` dictionary in `MainWindow.xaml.cs` stays as-is — adding a new menu item requires editing XAML (NavigationViewItem) and adding one line to `_pageMap`. This is acceptable for the current number of pages. If menus grow past ~10, a `[NavigationTag]` attribute + reflection scan can replace the dictionary.

## Data Flow

```
User clicks "Connect"
  → ProxySettingsCard Button Click
    → ProxyViewModel.Connect() (via x:Bind to RelayCommand)
      → ProxyService.Connect(node, mode)
        → Process.Start("sing-box.exe")
        → SetSystemProxy(enable, port) [if mode == System]
        → YamlConfigService.AddRecent(nodeName)
        → IRecentStore.Save(recent)
        → ConnectionStateChanged event [dispatched to UI thread]
      → ProxyViewModel.IsConnected = true
    → UI updates via binding
```

## Error Handling

- **Logging failures**: Fail silently — if the log file can't be written, use `Debug.WriteLine` as fallback. Log failures must never crash the app.
- **Persistence failures**: All write operations are try-catch. Failures are logged at Error level and re-thrown only for critical data loss scenarios (never for settings/recent).
- **Process failures**: Already handled in ProxyService.Connect() catch block. Add structured logging via ILogger.
- **Cross-thread UI updates**: ProxyService.Exited handler dispatches to UI thread via `DispatcherQueue.TryEnqueue()` (fixed in prior bugfix).

## Migration Strategy

Phases (each phase leaves the app fully functional):

1. **Phase 1**: Add DI infrastructure, logging, persistence abstractions. No behavior change.
2. **Phase 2**: Extract cards from MainPanelPage one at a time. After each extraction, verify the UI is identical.
3. **Phase 3**: Wire newly extracted cards + services through DI.
4. **Phase 4**: Remove old code (inline card Grids, manual service instantiation).

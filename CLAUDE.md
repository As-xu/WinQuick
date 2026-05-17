# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Run

```bash
# Build (Debug, x64)
dotnet build -c Debug

# Build for specific platform
dotnet build -c Debug -r win-x64

# Run (unpackaged)
dotnet run -c Debug

# Publish (creates MSIX package)
dotnet publish -c Release
```

## Architecture

WinQuick is a **WinUI 3 desktop app** (.NET 8, Windows App SDK 1.8) with MSIX packaging.

**Navigation**: Frame-based. `MainWindow` hosts a `Frame` (`rootFrame`), and pages like `NotePage` are navigated into it. This follows the classic WinUI/UWP navigation pattern — call `rootFrame.Navigate(typeof(NotePage))` to switch pages.

**Key files**:
- `App.xaml.cs` — Entry point. Creates `MainWindow` and activates it on launch.
- `MainWindow.xaml` — Shell window with Mica backdrop, custom `TitleBar`, and a `Frame` for page navigation.
- `NotePage.xaml` — Navigation page (currently a blank `Grid`). Additional pages follow this same `Page` subclass pattern.

**Capabilities**: `runFullTrust` (full trust desktop app) and `systemAIModels` (access to Windows AI models).

**Platform targets**: x86, x64, ARM64. Minimum Windows version 10.0.17763.0.

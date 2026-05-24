# Release 编译产物无法运行问题修复

## 问题现象

- `dotnet build -c Debug` / `dotnet build -c Release` 编译成功，但直接运行 exe 崩溃
- `dotnet publish -c Release` 编译成功，但发布产物双击后无声退出（无任何异常提示）

## 根因分析

三个独立问题叠加，排查过程如下。

### 问题一：Windows App SDK 框架包未加载

**错误信息**：
```
System.TypeInitializationException: The type initializer for '<Module>' threw an exception.
 ---> System.Runtime.InteropServices.COMException (0x80040154): 类没有注册 (REGDB_E_CLASSNOTREG)
   at WinRT.ActivationFactory.Get(String typeName)
   at Microsoft.Windows.ApplicationModel.WindowsAppRuntime.DeploymentInitializeOptions..ctor()
```

**排查过程**：

1. 定位到 module constructor（`.cctor()`）中 Windows App SDK 的自动初始化逻辑，位于 `WindowsAppRuntimeAutoInitializer.cs`
2. 发现在同一 NuGet 缓存目录中存在两条互斥的初始化路径，通过 MSBuild 属性开关控制：

`BootstrapCommon.targets`（非打包应用）:
```xml
<PropertyGroup Condition="... '$(WindowsPackageType)'=='None' ...">
    <WindowsAppSdkBootstrapInitialize>true</WindowsAppSdkBootstrapInitialize>
</PropertyGroup>
```

`DeploymentManagerCommon.targets`（打包应用）:
```xml
<PropertyGroup Condition="... '$(WindowsPackageType)'=='MSIX' ...">
    <WindowsAppSdkDeploymentManagerInitialize>true</WindowsAppSdkDeploymentManagerInitialize>
</PropertyGroup>
```

3. 在 `MSIX.Packaging.targets` 中发现 `WindowsPackageType` 的设定规则：
```xml
<WindowsPackageType Condition="... Exists('Package.appxmanifest')">MSIX</WindowsPackageType>
```

**根因**：项目存在 `Package.appxmanifest` 且 `<EnableMsixTooling>true</EnableMsixTooling>`，导致 `WindowsPackageType=MSIX`。Bootstrap 自动初始化代码（负责动态查找并加载已安装的框架包）未被编入二进制文件。直接运行 exe（非 MSIX 部署）时框架包未加载，COM 类 `DeploymentInitializeOptions` 注册缺失。

**修复**：`WinQuick.csproj` 中显式启用 Bootstrap：
```xml
<WindowsAppSdkBootstrapInitialize>true</WindowsAppSdkBootstrapInitialize>
```

### 问题二：DeploymentManager 要求包标识

**错误信息**（修复问题一后出现）：
```
System.InvalidOperationException: 该进程没有程序包标识。
   at Microsoft.Windows.ApplicationModel.WindowsAppRuntime.DeploymentManager.Initialize(DeploymentInitializeOptions)
```

**根因**：Bootstrap 成功加载了框架包（修复一已生效），但 `DeploymentManager.Initialize()` 在 module constructor 中也被调用。该方法要求进程具有 MSIX 包标识，非打包 exe 无包标识，调用必然失败。

`DeploymentManagerAutoInitializer.cs` 中无条件调用 `DeploymentManager.Initialize()`，失败后直接 `Environment.Exit()` 终止进程。

**修复**：`WinQuick.csproj` 中禁用 DeploymentManager 自动初始化：
```xml
<WindowsAppSdkDeploymentManagerInitialize>false</WindowsAppSdkDeploymentManagerInitialize>
```

Bootstrap 足以覆盖非打包场景；打包场景下框架包已由 MSIX 依赖自动加载。

### 问题三：IL 裁剪移除关键代码

**现象**：`dotnet publish -c Release` 产物启动后无声退出（exit code 127），无异常栈，无日志。

**排查过程**：

1. `dotnet build -c Release` 产物可正常运行 → 问题出在 publish 环节
2. 对比发现 Release publish 配置了 `PublishTrimmed=true`，而 Debug 为 `false`
3. 执行 `dotnet publish -c Release -p:PublishTrimmed=false` → 产物正常

**根因**：.NET ILLink 裁剪器静态分析无法覆盖以下运行时依赖：

- **WinUI 3 XAML**：XAML 标记中的类型仅通过 `x:Class`、`x:DataType`、`{x:Bind}` 等在编译后引用，裁剪器将它们视为"未使用"而移除
- **WinRT 投影**：CsWinRT 源生成器产出的 COM 互操作代码依赖 `System.Reflection` 和动态激活
- **JSON 序列化**：`System.Text.Json` 使用反射访问属性，裁剪模式下需要 `JsonTypeInfo` 或 `JsonSerializerContext`（项目中的 `JsonSettingsStore`、`JsonRecentStore`、`JsonGitProfileStore` 均存在 IL2026 警告）
- **CommunityToolkit.Mvvm**：源生成器产生的 `[ObservableProperty]`、`[RelayCommand]` 依赖运行时代码发现

这些类型的缺失不会触发硬崩溃（不同于问题一/二的 COM 异常），而是导致应用在初始化阶段静默退出。

**修复**：`WinQuick.csproj` 中关闭裁剪：
```xml
<PublishTrimmed>False</PublishTrimmed>
```

## 涉及文件

| 文件 | 修改内容 |
|---|---|
| `WinQuick.csproj` | 新增 `WindowsAppSdkBootstrapInitialize`、`WindowsAppSdkDeploymentManagerInitialize`；将 `PublishTrimmed` 改为 `False` |

## 验证

| 场景 | 状态 |
|---|---|
| `dotnet build -c Debug` + 直接运行 exe | ✅ |
| `dotnet build -c Release` + 直接运行 exe | ✅ |
| `dotnet publish -c Release` 产物 | ✅ |
| `dotnet run -c Debug` | ✅ |

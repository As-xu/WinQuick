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
    // 应用程序入口：初始化 DI 容器、创建主窗口并激活
    public partial class App : Application
    {
        // 全局静态引用，供各页面/卡片获取 Window 句柄（如文件选择器）
        public static MainWindow? MainWindow { get; private set; }
        private Window? _window;

        public App()
        {
            InitializeComponent();
            ConfigureServices();  // 在启动阶段注册所有服务和 ViewModel
        } 

        // DI 容器配置：按依赖顺序注册 日志 → 持久化 → 服务 → ViewModel
        private void ConfigureServices()
        {
            var services = new ServiceCollection();

            // --- 日志：FileLogger 写入文件，CompositeLogger 作为多 sink 组合 ---
            var fileLogger = new FileLogger();
            var compositeLogger = new CompositeLogger();
            compositeLogger.AddSink(fileLogger);
            services.AddSingleton<ILogger>(compositeLogger);
            services.AddSingleton(compositeLogger);

            // --- 持久化：设置和最近连接分别使用独立的 JSON 存储实现 ---
            services.AddSingleton<ISettingsStore<AppSettings>>(
                new JsonSettingsStore<AppSettings>(logger: compositeLogger));
            services.AddSingleton<IRecentStore>(
                new JsonRecentStore(logger: compositeLogger));

            // --- 核心服务：YAML 配置解析、sing-box 进程管理、开机自启、Git 配置 ---
            services.AddSingleton<YamlConfigService>();
            services.AddSingleton<ProxyService>();
            services.AddSingleton<StartupTaskService>();
            services.AddSingleton<GitConfigService>();
            services.AddSingleton<JsonGitProfileStore>();

            // --- ViewModel：跨页面共享单例，通过 Ioc.Default 获取 ---
            services.AddSingleton<ProxyViewModel>();
            services.AddSingleton<GitConfigViewModel>();

            // 构建容器并交给 CommunityToolkit.Mvvm 的 Ioc 托管
            var provider = services.BuildServiceProvider();
            Ioc.Default.ConfigureServices(provider);

            compositeLogger.Info("App services configured");
        }

        // WinUI 3 启动入口：创建主窗口、赋值静态引用、显示窗口
        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            var logger = Ioc.Default.GetRequiredService<ILogger>();
            logger.Info("App launching");
            _window = new MainWindow();
            MainWindow = _window as MainWindow;

            // 窗口关闭时清理 sing-box 进程和系统代理
            _window.Closed += (_, _) =>
            {
                logger.Info("Window closed, cleaning up sing-box");
                ProxyService.KillAllSingBoxProcesses();
            };

            _window.Activate();
            logger.Info("MainWindow activated");
        }
    }
}

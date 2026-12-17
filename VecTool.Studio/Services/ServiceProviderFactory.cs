using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using LogCtxShared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using VecTool.Configuration;
using VecTool.Configuration.Logging;
using VecTool.Configuration.Services;
using VecTool.Core.Configuration;
using VecTool.Handlers;
using VecTool.Handlers.Traversal;
using VecTool.RecentFiles;
using VecTool.Studio.Versioning;
using System.Configuration;
using VecTool.Studio.ViewModels;
using VecTool.Studio.ViewModels.RecentFiles;
using VecTool.Studio.ViewModels.RecentFiles.IO;
using VecTool.Studio.ViewModels.Settings;
using VecTool.Studio.ViewModels.Seams;

namespace VecTool.Studio.Services;

public static class ServiceProviderFactory
{
    //  Static logger via AppLogger
    private static readonly ILogger logger = AppLogger.Create("VecTool.Studio.Services.ServiceProviderFactory");

    public static IServiceProvider CreateServiceProvider()
    {
        Console.WriteLine("[ServiceProviderFactory] Starting DI configuration...");

        // Log with LogCtx
        using (Props p = logger.SetContext()
            .Add("Operation", "CreateServiceProvider")
            .Add("Framework", "Avalonia"))
        {
            logger.LogInformation("DI bootstrapping started");
        }

        var services = new ServiceCollection();

        // 1. Configure NLog
        ConfigureLogging(services);
        Console.WriteLine("[ServiceProviderFactory] NLog configured");

        // 2. Register core services
        RegisterCoreServices(services);
        Console.WriteLine("[ServiceProviderFactory] Core services registered");

        // 3. Register Avalonia-specific UI services and ViewModels
        RegisterUiServices(services);
        Console.WriteLine("[ServiceProviderFactory] UI services registered");

        var provider = services.BuildServiceProvider();
        Console.WriteLine("[ServiceProviderFactory] ServiceProvider built successfully");

        SeedPresets(provider);

        // ✅ MODIFIED: Use LogCtx for structured logging
        using (Props p = logger.SetContext()
            .Add("ServiceCount", services.Count))
        {
            logger.LogInformation("ServiceProvider initialized successfully");
        }

        return provider;
    }

    /// <summary>Copies the built-in presets the user does not have yet; a failure is logged and the app starts anyway.</summary>
    private static void SeedPresets(IServiceProvider provider)
    {
        try
        {
            provider.GetRequiredService<IPresetStore>().SeedBuiltIns();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not seed the built-in exclusion presets");
        }
    }

    private static void ConfigureLogging(IServiceCollection services)
    {
        var configPath = Path.Combine(AppContext.BaseDirectory, "nlog.config");
        Console.WriteLine($"[ServiceProviderFactory] Looking for NLog config at: {configPath}");

        // Log with LogCtx
        using (Props p = logger.SetContext()
            .Add("ConfigPath", configPath)
            .Add("FileExists", File.Exists(configPath)))
        {
            logger.LogDebug("NLog config path resolved");
        }

        if (!File.Exists(configPath))
        {
            throw new FileNotFoundException($"NLog config not found: {configPath}");
        }

        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Trace);
            builder.AddNLog(configPath);
        });

        Console.WriteLine("[ServiceProviderFactory] NLog provider added to IServiceCollection");
        logger.LogInformation("NLog logging configured successfully");
    }

    private static void RegisterCoreServices(IServiceCollection services)
    {
        services.AddSingleton<IVersionProvider, AssemblyVersionProvider>();

        // ✅ NEW: Traversal
        services.AddSingleton<IFileMarkerExtractor, FileMarkerExtractor>();
        services.AddSingleton<IFileSystemTraverser>(sp =>
            new FileSystemTraverser(
                ui: sp.GetRequiredService<IUserInterface>(),
                markerExtractor: sp.GetRequiredService<IFileMarkerExtractor>()));

        services.AddSingleton<ILastSelectionService>(_ => new LastSelectionService());

        // Real recent files manager, as OaiUI (MainForm.Core)
        // One config instance, shared by the manager and the watched-folder service.
        services.AddSingleton(_ => RecentFilesConfig.FromAppConfig());
        services.AddSingleton<IRecentFilesManager>(sp =>
        {
            var config = sp.GetRequiredService<RecentFilesConfig>();
            Directory.CreateDirectory(config.OutputPath);
            var manager = new RecentFilesManager(config, new FileRecentFilesStore(config));
            manager.Load();
            return manager;
        });

        services.AddSingleton<IProfileStore, ProfileStore>();

        // Layered exclusions: presets in %APPDATA%\VecTool\presets, seeded from the built-ins next to the exe.
        services.AddSingleton<IPresetStore>(_ => new FilePresetStore(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VecTool", "presets"),
            Path.Combine(AppContext.BaseDirectory, "Presets")));
        services.AddSingleton<IEffectiveExclusions>(sp => new EffectiveExclusions(sp.GetRequiredService<IPresetStore>()));
        services.AddSingleton<IVtIgnoreFiles, VtIgnoreFiles>();
        services.AddSingleton<IOutputPathSuggester, OutputPathSuggester>();
        services.AddSingleton<IHandlerFactory, HandlerFactory>();
        services.AddSingleton<ISolutionFinder, SolutionFinder>();
        services.AddSingleton<IAppShell, AvaloniaAppShell>();

        // Recent files + watched folders (S4)
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IWatchedFileSystem, WatchedFileSystem>();
        services.AddSingleton<IFolderWatcher>(sp => new FileSystemFolderWatcher(sp.GetRequiredService<ILogger<FileSystemFolderWatcher>>()));
        services.AddSingleton(_ => new WatchedFileFilter(ConfigurationManager.AppSettings["watchedFilePatterns"]));
    }

    private static void RegisterUiServices(IServiceCollection services)
    {
        // The window does not exist yet while the container is built: resolve it lazily.
        services.AddSingleton<Func<TopLevel?>>(_ => () =>
            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow);
        services.AddSingleton<IDialogService, AvaloniaDialogService>();

        services.AddSingleton<ShellState>();
        services.AddSingleton<ShellUiSink>();
        services.AddSingleton<IUserInterface, AvaloniaUserInterface>();

        services.AddSingleton<IFileShellService, AvaloniaFileShellService>();
        services.AddSingleton<IRecentFilesLayoutStore, UiStateLayoutStore>();
        services.AddSingleton<IUiDispatcher, AvaloniaUiDispatcher>();
        services.AddSingleton<IBackgroundRunner, ThreadPoolBackgroundRunner>();

        services.AddSingleton<FolderProfileViewModel>();
        services.AddSingleton<WatchedFolderService>();
        services.AddSingleton<RecentFilesViewModel>();
        services.AddSingleton<ActionRunner>();
        services.AddSingleton<ActionsViewModel>();
        services.AddSingleton<ExclusionSettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
    }
}
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using XiaomuVideo.Core.Services;
using XiaomuVideo.Core.ViewModels;

namespace XiaomuVideo.App;

public partial class App : Application
{
    public static ServiceProvider? Services { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "XiaomuVideo");
        Directory.CreateDirectory(logDir);
        Log.Logger = new LoggerConfiguration()
            .WriteTo.File(Path.Combine(logDir, "app-.log"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        var services = new ServiceCollection();
        services.AddSingleton(_ =>
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(15),
            };
            return new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(10) };
        });
        services.AddSingleton<IAppSettingsService, AppSettingsService>();
        services.AddSingleton<IVideoSliceService, VideoSliceService>();
        services.AddSingleton<IOcrApiService, OcrApiService>();
        services.AddSingleton<IPptMergeService, PptMergeService>();
        services.AddSingleton<IPdfMergeService, PdfMergeService>();
        services.AddSingleton<IWordExportService, WordExportService>();
        services.AddSingleton<ISlideLibraryService, SlideLibraryService>();
        services.AddTransient<VideoConvertViewModel>();
        services.AddTransient<SettingsViewModel>();
        Services = services.BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var main = new MainWindow();
            main.Initialize(Services);
            desktop.MainWindow = main;
        }

        base.OnFrameworkInitializationCompleted();
    }
}

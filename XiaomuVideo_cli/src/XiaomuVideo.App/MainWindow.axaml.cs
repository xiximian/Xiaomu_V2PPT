using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Microsoft.Extensions.DependencyInjection;
using XiaomuVideo.Core.ViewModels;
using XiaomuVideo.Views.Views;

namespace XiaomuVideo.App;

public partial class MainWindow : Window
{
    private ServiceProvider? _services;
    private VideoConvertViewModel? _convertVm;
    private SettingsViewModel? _settingsVm;
    private bool _statusHooked;

    public MainWindow()
    {
        InitializeComponent();
    }

    public void Initialize(ServiceProvider services)
    {
        _services = services;
        ShowConvert();
    }

    private void OnConvertClick(object? sender, RoutedEventArgs e) => ShowConvert();

    private void OnSettingsClick(object? sender, RoutedEventArgs e) => ShowSettings();

    private void ShowConvert()
    {
        if (_services == null) return;
        _convertVm ??= _services.GetRequiredService<VideoConvertViewModel>();
        _convertVm.AttachWindow(this);
        var view = new VideoConvertView { DataContext = _convertVm };
        ShowShellContent(view);
        Highlight(BtnConvert);
        StatusBarText.Text = "视频转换";
        if (!_statusHooked)
        {
            _statusHooked = true;
            _convertVm.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(VideoConvertViewModel.StatusText))
                    StatusBarText.Text = _convertVm.StatusText;
            };
        }
    }

    private void ShowSettings()
    {
        if (_services == null) return;
        _settingsVm ??= _services.GetRequiredService<SettingsViewModel>();
        ShowShellContent(new SettingsView { DataContext = _settingsVm });
        Highlight(BtnSettings);
        StatusBarText.Text = "设置";
    }

    private void ShowShellContent(Control content) => ContentArea.Content = content;

    private void Highlight(Button active)
    {
        foreach (var btn in new[] { BtnConvert, BtnSettings })
        {
            btn.Foreground = Brush.Parse("#B8C5B0");
            btn.Background = Brushes.Transparent;
        }
        active.Foreground = Brushes.White;
        active.Background = Brush.Parse("#3A4A38");
    }
}

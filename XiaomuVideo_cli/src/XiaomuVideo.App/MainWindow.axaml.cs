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

    private void OnSettingsClick(object? sender, RoutedEventArgs e) => ShowPlaceholder(
        "设置", "设置页保留空白，参数暂用内置默认值。");

    private void ShowConvert()
    {
        if (_services == null) return;
        _convertVm ??= _services.GetRequiredService<VideoConvertViewModel>();
        _convertVm.AttachWindow(this);
        var view = new VideoConvertView { DataContext = _convertVm };
        ShowShellContent(view);
        Highlight(BtnConvert);
        StatusBarText.Text = "视频转换";
        _convertVm.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(VideoConvertViewModel.StatusText))
                StatusBarText.Text = _convertVm.StatusText;
        };
    }

    private void ShowPlaceholder(string title, string message)
    {
        var vm = new PlaceholderViewModel(title, message);
        ShowShellContent(new PlaceholderView { DataContext = vm });
        Highlight(BtnSettings);
        StatusBarText.Text = title;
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

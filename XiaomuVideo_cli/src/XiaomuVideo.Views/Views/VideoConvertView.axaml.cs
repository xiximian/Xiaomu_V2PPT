using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using XiaomuVideo.Core.Models;
using XiaomuVideo.Core.ViewModels;

namespace XiaomuVideo.Views.Views;

public partial class VideoConvertView : UserControl
{
    public VideoConvertView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is VideoConvertViewModel vm)
            {
                vm.WhenAnyValueSafe(v => v.ColumnCount, ApplyColumns);
            }
        };
    }

    private void ApplyColumns(int columns)
    {
        var grid = this.FindDescendantOfType<UniformGrid>();
        if (grid != null)
            grid.Columns = columns;
    }

    private void OnColumns1(object? sender, RoutedEventArgs e) => SetColumns(1);
    private void OnColumns2(object? sender, RoutedEventArgs e) => SetColumns(2);
    private void OnColumns3(object? sender, RoutedEventArgs e) => SetColumns(3);

    private void SetColumns(int n)
    {
        if (DataContext is VideoConvertViewModel vm)
            vm.ColumnCount = n;
        ApplyColumns(n);
    }

    private void OnSlidePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Border { Tag: SlideItem slide } && DataContext is VideoConvertViewModel vm)
            vm.SelectedSlide = slide;
    }
}

internal static class VmExtensions
{
    public static void WhenAnyValueSafe(this VideoConvertViewModel vm, Func<VideoConvertViewModel, int> selector, Action<int> action)
    {
        action(selector(vm));
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VideoConvertViewModel.ColumnCount))
                action(selector(vm));
        };
    }
}

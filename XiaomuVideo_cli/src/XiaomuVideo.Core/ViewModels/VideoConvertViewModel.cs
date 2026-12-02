using System.Collections.ObjectModel;
using System.Reactive;
using System.Reactive.Linq;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ReactiveUI;
using XiaomuVideo.Core.Models;
using XiaomuVideo.Core.Services;

namespace XiaomuVideo.Core.ViewModels;

public sealed class VideoConvertViewModel : ViewModelBase
{
    private readonly IVideoSliceService _slice;
    private readonly IOcrApiService _ocr;
    private readonly IPptMergeService _ppt;
    private readonly IPdfMergeService _pdf;
    private readonly IWordExportService _word;
    private readonly ISlideLibraryService _library;

    private VideoItem? _selectedVideo;
    private SlideItem? _selectedSlide;
    private string _statusText = "就绪";
    private string _ocrText = "选择切片以查看 OCR 结果";
    private double _progress;
    private bool _isBusy;
    private bool _includeImagesInWord;
    private int _columnCount = 2;
    private Window? _hostWindow;

    public VideoConvertViewModel(
        IVideoSliceService slice,
        IOcrApiService ocr,
        IPptMergeService ppt,
        IPdfMergeService pdf,
        IWordExportService word,
        ISlideLibraryService library)
    {
        _slice = slice;
        _ocr = ocr;
        _ppt = ppt;
        _pdf = pdf;
        _word = word;
        _library = library;

        Videos = new ObservableCollection<VideoItem>();

        SelectVideosCommand = ReactiveCommand.CreateFromTask(SelectVideosAsync);
        StartSliceCommand = ReactiveCommand.CreateFromTask(StartSliceAsync, this.WhenAnyValue(x => x.IsBusy).Select(b => !b));
        MergePptCommand = ReactiveCommand.CreateFromTask(MergeSelectedPptAsync, this.WhenAnyValue(x => x.IsBusy).Select(b => !b));
        MergeAllPptCommand = ReactiveCommand.CreateFromTask(MergeAllPptAsync, this.WhenAnyValue(x => x.IsBusy).Select(b => !b));
        MergePdfCommand = ReactiveCommand.CreateFromTask(MergeSelectedPdfAsync, this.WhenAnyValue(x => x.IsBusy).Select(b => !b));
        OcrCommand = ReactiveCommand.CreateFromTask(RunOcrAsync, this.WhenAnyValue(x => x.IsBusy).Select(b => !b));
        ExportWordCommand = ReactiveCommand.CreateFromTask(ExportWordAsync, this.WhenAnyValue(x => x.IsBusy).Select(b => !b));
        SelectAllCommand = ReactiveCommand.Create(SelectAllSlides);
        ClearSelectCommand = ReactiveCommand.Create(ClearSlideSelection);
        DeleteSlidesCommand = ReactiveCommand.Create(DeleteCheckedSlides);
        SetColumnsCommand = ReactiveCommand.Create<int>(n => ColumnCount = n);

        this.WhenAnyValue(x => x.SelectedVideo).Subscribe(v =>
        {
            if (v != null)
                _library.RefreshVideo(v);
        });

        this.WhenAnyValue(x => x.SelectedSlide).Subscribe(s =>
        {
            if (s == null)
            {
                OcrText = "选择切片以查看 OCR 结果";
                return;
            }

            var text = _ocr.ExtractTextFromJson(s.JsonPath);
            OcrText = string.IsNullOrWhiteSpace(text) ? "（尚未 OCR 或无文本）" : text;
        });
    }

    public void AttachWindow(Window window) => _hostWindow = window;

    public ObservableCollection<VideoItem> Videos { get; }

    public VideoItem? SelectedVideo
    {
        get => _selectedVideo;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedVideo, value);
            if (value != null)
            {
                foreach (var v in Videos)
                    v.IsSelected = ReferenceEquals(v, value);
            }
        }
    }

    public SlideItem? SelectedSlide
    {
        get => _selectedSlide;
        set
        {
            if (_selectedSlide != null)
                _selectedSlide.IsSelected = false;
            this.RaiseAndSetIfChanged(ref _selectedSlide, value);
            if (value != null)
                value.IsSelected = true;
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    public string OcrText
    {
        get => _ocrText;
        set => this.RaiseAndSetIfChanged(ref _ocrText, value);
    }

    public double Progress
    {
        get => _progress;
        set => this.RaiseAndSetIfChanged(ref _progress, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    public int ColumnCount
    {
        get => _columnCount;
        set => this.RaiseAndSetIfChanged(ref _columnCount, Math.Clamp(value, 1, 3));
    }

    public bool IncludeImagesInWord
    {
        get => _includeImagesInWord;
        set => this.RaiseAndSetIfChanged(ref _includeImagesInWord, value);
    }

    public ReactiveCommand<Unit, Unit> SelectVideosCommand { get; }
    public ReactiveCommand<Unit, Unit> StartSliceCommand { get; }
    public ReactiveCommand<Unit, Unit> MergePptCommand { get; }
    public ReactiveCommand<Unit, Unit> MergeAllPptCommand { get; }
    public ReactiveCommand<Unit, Unit> MergePdfCommand { get; }
    public ReactiveCommand<Unit, Unit> OcrCommand { get; }
    public ReactiveCommand<Unit, Unit> ExportWordCommand { get; }
    public ReactiveCommand<Unit, Unit> SelectAllCommand { get; }
    public ReactiveCommand<Unit, Unit> ClearSelectCommand { get; }
    public ReactiveCommand<Unit, Unit> DeleteSlidesCommand { get; }
    public ReactiveCommand<int, Unit> SetColumnsCommand { get; }

    private async Task SelectVideosAsync()
    {
        if (_hostWindow == null) return;
        var files = await _hostWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择视频",
            AllowMultiple = true,
            FileTypeFilter =
            [
                new FilePickerFileType("视频")
                {
                    Patterns = AppConstants.VideoExtensions.Select(e => $"*{e}").ToList(),
                },
            ],
        });

        foreach (var file in files)
        {
            var path = file.TryGetLocalPath();
            if (string.IsNullOrEmpty(path)) continue;
            if (Videos.Any(v => string.Equals(v.VideoPath, path, StringComparison.OrdinalIgnoreCase)))
                continue;
            var item = _library.CreateVideoItem(path);
            Videos.Add(item);
        }

        if (SelectedVideo == null && Videos.Count > 0)
            SelectedVideo = Videos[0];

        StatusText = $"已选择 {Videos.Count} 个视频";
    }

    private async Task StartSliceAsync()
    {
        if (Videos.Count == 0)
        {
            StatusText = "请先选择视频";
            return;
        }

        var needOverwrite = Videos
            .Where(v => Directory.Exists(v.SlidesDirectory) &&
                        Directory.EnumerateFiles(v.SlidesDirectory)
                            .Any(f => AppConstants.ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())))
            .ToList();

        var overwrite = false;
        if (needOverwrite.Count > 0)
        {
            var choice = await AskAsync(
                "切片已存在",
                $"有 {needOverwrite.Count} 个视频已有切片。是否覆盖？\n覆盖将清空对应 slides 子目录。",
                "覆盖", "取消");
            if (choice != true) return;
            overwrite = true;
        }

        IsBusy = true;
        try
        {
            var i = 0;
            foreach (var video in Videos)
            {
                i++;
                video.Status = "切片中…";
                StatusText = $"切片 {i}/{Videos.Count}: {video.DisplayName}";
                var progress = new Progress<string>(msg => StatusText = msg);
                try
                {
                    var (sampled, kept) = await _slice.SliceAsync(video.VideoPath, overwrite, progress);
                    _library.RefreshVideo(video);
                    video.Status = $"完成 采样{sampled}/保留{kept}";
                }
                catch (Exception ex)
                {
                    video.Status = $"失败: {ex.Message}";
                }
                Progress = 100.0 * i / Videos.Count;
            }
            StatusText = "切片完成";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task MergeSelectedPptAsync()
    {
        var video = SelectedVideo;
        if (video == null)
        {
            StatusText = "请先选择视频";
            return;
        }

        var images = video.Slides.Where(s => s.IsChecked).Select(s => s.ImagePath).ToList();
        if (images.Count == 0)
        {
            StatusText = "请勾选要合并的切片";
            return;
        }

        IsBusy = true;
        try
        {
            var outPath = GetExportPath(video, video.Stem + "_selected.pptx");
            await _ppt.MergeImagesToPptAsync(images, outPath);
            StatusText = $"已导出 PPT: {outPath}";
        }
        catch (Exception ex)
        {
            StatusText = $"合并 PPT 失败: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task MergeAllPptAsync()
    {
        if (Videos.Count == 0)
        {
            StatusText = "请先选择视频";
            return;
        }

        IsBusy = true;
        try
        {
            var n = 0;
            foreach (var video in Videos)
            {
                _library.RefreshVideo(video);
                if (video.Slides.Count == 0) continue;
                var outPath = GetExportPath(video, video.Stem + ".pptx");
                await _ppt.MergeImagesToPptAsync(video.Slides.Select(s => s.ImagePath).ToList(), outPath);
                n++;
                StatusText = $"已合并 {n}: {Path.GetFileName(outPath)}";
            }
            StatusText = $"全部合并完成，共 {n} 个 PPT（视频同目录）";
        }
        catch (Exception ex)
        {
            StatusText = $"全部合并失败: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task MergeSelectedPdfAsync()
    {
        var video = SelectedVideo;
        if (video == null)
        {
            StatusText = "请先选择视频";
            return;
        }

        var images = video.Slides.Where(s => s.IsChecked).Select(s => s.ImagePath).ToList();
        if (images.Count == 0)
        {
            StatusText = "请勾选要合并的切片";
            return;
        }

        IsBusy = true;
        try
        {
            var outPath = GetExportPath(video, video.Stem + "_selected.pdf");
            await _pdf.MergeImagesToPdfAsync(images, outPath);
            StatusText = $"已导出 PDF: {outPath}";
        }
        catch (Exception ex)
        {
            StatusText = $"合并 PDF 失败: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunOcrAsync()
    {
        var video = SelectedVideo;
        if (video == null)
        {
            StatusText = "请先选择视频";
            return;
        }

        _library.RefreshVideo(video);
        var images = video.Slides.Where(s => s.IsChecked).Select(s => s.ImagePath).ToList();
        if (images.Count == 0)
            images = video.Slides.Select(s => s.ImagePath).ToList();
        if (images.Count == 0)
        {
            StatusText = "没有可识别的切片";
            return;
        }

        var existing = images.Count(p =>
        {
            var j = Path.ChangeExtension(p, ".json");
            return File.Exists(j) && new FileInfo(j).Length > 0;
        });

        var mode = OcrExistingMode.SkipExisting;
        if (existing > 0)
        {
            var choice = await AskThreeAsync(
                "OCR 结果已存在",
                $"有 {existing} 张已有 OCR 结果。",
                "继续(跳过已有)", "全部重跑", "取消");
            if (choice == null) return;
            mode = choice == true ? OcrExistingMode.SkipExisting : OcrExistingMode.OverwriteAll;
        }

        IsBusy = true;
        try
        {
            var progress = new Progress<string>(msg =>
                Dispatcher.UIThread.Post(() => StatusText = msg));
            var (ok, skipped, failed) = await _ocr.OcrImagesAsync(images, mode, progress);
            _library.RefreshVideo(video);
            if (SelectedSlide != null)
            {
                var text = _ocr.ExtractTextFromJson(SelectedSlide.JsonPath);
                OcrText = string.IsNullOrWhiteSpace(text) ? "（尚未 OCR 或无文本）" : text;
            }
            StatusText = $"OCR 完成 ok={ok} skipped={skipped} failed={failed}";
        }
        catch (Exception ex)
        {
            StatusText = $"OCR 失败: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ExportWordAsync()
    {
        if (Videos.Count == 0)
        {
            StatusText = "请先选择视频";
            return;
        }

        IsBusy = true;
        try
        {
            var n = 0;
            foreach (var video in Videos)
            {
                _library.RefreshVideo(video);
                if (video.Slides.Count == 0) continue;
                var outPath = GetExportPath(video, video.Stem + ".docx");
                await _word.ExportVideoOcrToWordAsync(
                    video.DisplayName,
                    video.Slides.Select(s => s.ImagePath).ToList(),
                    outPath,
                    IncludeImagesInWord);
                n++;
                StatusText = $"已导出 Word {n}: {Path.GetFileName(outPath)}";
            }
            StatusText = $"Word 导出完成，共 {n} 个文件";
        }
        catch (Exception ex)
        {
            StatusText = $"导出 Word 失败: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Export PPT/Word next to the video file, not under slides/.</summary>
    private static string GetExportPath(VideoItem video, string fileName)
    {
        var videoDir = Path.GetDirectoryName(video.VideoPath)
                       ?? throw new InvalidOperationException("无法解析视频目录");
        return Path.Combine(videoDir, fileName);
    }

    private void SelectAllSlides()
    {
        if (SelectedVideo == null) return;
        foreach (var s in SelectedVideo.Slides)
            s.IsChecked = true;
    }


    private void ClearSlideSelection()
    {
        if (SelectedVideo == null) return;
        foreach (var s in SelectedVideo.Slides)
            s.IsChecked = false;
    }

    private void DeleteCheckedSlides()
    {
        if (SelectedVideo == null) return;
        var checkedSlides = SelectedVideo.Slides.Where(s => s.IsChecked).ToList();
        if (checkedSlides.Count == 0)
        {
            StatusText = "未勾选切片";
            return;
        }

        _library.DeleteSlides(checkedSlides);
        _library.RefreshVideo(SelectedVideo);
        SelectedSlide = null;
        StatusText = $"已删除 {checkedSlides.Count} 张切片";
    }

    private async Task<bool?> AskAsync(string title, string message, string yes, string no)
    {
        if (_hostWindow == null) return false;
        var dlg = new Window
        {
            Title = title,
            Width = 420,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Avalonia.Media.Brush.Parse("#D4E5D9"),
            Content = BuildAskContent(message, yes, no, null, out var tcs),
        };
        await dlg.ShowDialog(_hostWindow);
        return await tcs.Task;
    }

    private async Task<bool?> AskThreeAsync(string title, string message, string a, string b, string cancel)
    {
        if (_hostWindow == null) return null;
        var dlg = new Window
        {
            Title = title,
            Width = 480,
            Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Avalonia.Media.Brush.Parse("#D4E5D9"),
            Content = BuildAskContent(message, a, cancel, b, out var tcs),
        };
        await dlg.ShowDialog(_hostWindow);
        return await tcs.Task;
    }

    private static Control BuildAskContent(
        string message,
        string primary,
        string cancel,
        string? secondary,
        out TaskCompletionSource<bool?> tcs)
    {
        var source = new TaskCompletionSource<bool?>();
        tcs = source;

        var panel = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 12 };
        panel.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Foreground = Avalonia.Media.Brush.Parse("#2D3A2C"),
        });

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
        };

        Button Make(string text, Avalonia.Media.IBrush bg, Avalonia.Media.IBrush fg, bool? result)
        {
            var btn = new Button
            {
                Content = text,
                Background = bg,
                Foreground = fg,
                Padding = new Avalonia.Thickness(12, 6),
                CornerRadius = new Avalonia.CornerRadius(6),
            };
            btn.Click += (_, _) =>
            {
                source.TrySetResult(result);
                if (TopLevel.GetTopLevel(btn) is Window w)
                    w.Close();
            };
            return btn;
        }

        buttons.Children.Add(Make(primary, Avalonia.Media.Brush.Parse("#4A7C59"), Avalonia.Media.Brushes.White, true));
        if (secondary != null)
            buttons.Children.Add(Make(secondary, Avalonia.Media.Brush.Parse("#9B722E"), Avalonia.Media.Brushes.White, false));
        buttons.Children.Add(Make(cancel, Avalonia.Media.Brush.Parse("#D4E5D9"), Avalonia.Media.Brush.Parse("#3D4A3E"), null));

        panel.Children.Add(buttons);
        return new Border
        {
            Background = Avalonia.Media.Brush.Parse("#FDFBF7"),
            CornerRadius = new Avalonia.CornerRadius(8),
            Padding = new Avalonia.Thickness(12),
            Margin = new Avalonia.Thickness(12),
            Child = panel,
        };
    }
}

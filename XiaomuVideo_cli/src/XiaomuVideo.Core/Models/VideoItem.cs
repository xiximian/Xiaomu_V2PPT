using System.Collections.ObjectModel;
using ReactiveUI;

namespace XiaomuVideo.Core.Models;

public class VideoItem : ReactiveObject
{
    private string _status = "待处理";
    private int _slideCount;
    private bool _isSelected;

    public required string VideoPath { get; init; }
    public required string DisplayName { get; init; }
    public string Stem => Path.GetFileNameWithoutExtension(VideoPath);
    public string SlidesDirectory =>
        Path.Combine(Path.GetDirectoryName(VideoPath)!, AppConstants.SlidesDirName, Stem);

    public string Status
    {
        get => _status;
        set => this.RaiseAndSetIfChanged(ref _status, value);
    }

    public int SlideCount
    {
        get => _slideCount;
        set => this.RaiseAndSetIfChanged(ref _slideCount, value);
    }

    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged(ref _isSelected, value);
    }

    public ObservableCollection<SlideItem> Slides { get; } = new();

    public void RefreshSlides()
    {
        Slides.Clear();
        if (!Directory.Exists(SlidesDirectory))
        {
            SlideCount = 0;
            return;
        }

        var files = Directory.EnumerateFiles(SlidesDirectory)
            .Where(f => AppConstants.ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var file in files)
        {
            Slides.Add(new SlideItem
            {
                ImagePath = file,
                FileName = Path.GetFileName(file),
            });
        }

        SlideCount = Slides.Count;
    }
}

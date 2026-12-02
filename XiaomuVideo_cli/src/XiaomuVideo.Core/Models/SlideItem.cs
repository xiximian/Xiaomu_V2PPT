using ReactiveUI;

namespace XiaomuVideo.Core.Models;

public class SlideItem : ReactiveObject
{
    private bool _isSelected;
    private bool _isChecked;
    private string? _ocrPreview;

    public required string ImagePath { get; init; }
    public required string FileName { get; init; }
    public string JsonPath => Path.ChangeExtension(ImagePath, ".json");
    public bool HasOcr => File.Exists(JsonPath) && new FileInfo(JsonPath).Length > 0;

    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged(ref _isSelected, value);
    }

    public bool IsChecked
    {
        get => _isChecked;
        set => this.RaiseAndSetIfChanged(ref _isChecked, value);
    }

    public string? OcrPreview
    {
        get => _ocrPreview;
        set => this.RaiseAndSetIfChanged(ref _ocrPreview, value);
    }
}

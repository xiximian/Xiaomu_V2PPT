using System.Reactive;
using ReactiveUI;
using XiaomuVideo.Core.Services;

namespace XiaomuVideo.Core.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly IAppSettingsService _settingsService;
    private string _intervalSecText = "7";
    private string _diffThresholdText = "0.10";
    private string _subtitleCropRatioText = "0.15";
    private string _ocrWorkersText = "5";
    private string _jobUrl = "";
    private string _ocrToken = "";
    private string _ocrModel = "";
    private bool _useDocOrientationClassify;
    private bool _useDocUnwarping;
    private bool _useChartRecognition;
    private string _statusText = "修改后点击保存生效。";
    private bool _statusIsError;

    public SettingsViewModel(IAppSettingsService settingsService)
    {
        _settingsService = settingsService;
        LoadFromService();

        SaveCommand = ReactiveCommand.Create(Save);
        ResetCommand = ReactiveCommand.Create(ResetToDefaults);
        ReloadCommand = ReactiveCommand.Create(LoadFromService);
    }

    public ReactiveCommand<Unit, Unit> SaveCommand { get; }
    public ReactiveCommand<Unit, Unit> ResetCommand { get; }
    public ReactiveCommand<Unit, Unit> ReloadCommand { get; }

    public string IntervalSecText
    {
        get => _intervalSecText;
        set => this.RaiseAndSetIfChanged(ref _intervalSecText, value);
    }

    public string DiffThresholdText
    {
        get => _diffThresholdText;
        set => this.RaiseAndSetIfChanged(ref _diffThresholdText, value);
    }

    public string SubtitleCropRatioText
    {
        get => _subtitleCropRatioText;
        set => this.RaiseAndSetIfChanged(ref _subtitleCropRatioText, value);
    }

    public string OcrWorkersText
    {
        get => _ocrWorkersText;
        set => this.RaiseAndSetIfChanged(ref _ocrWorkersText, value);
    }

    public string JobUrl
    {
        get => _jobUrl;
        set => this.RaiseAndSetIfChanged(ref _jobUrl, value);
    }

    public string OcrToken
    {
        get => _ocrToken;
        set => this.RaiseAndSetIfChanged(ref _ocrToken, value);
    }

    public string OcrModel
    {
        get => _ocrModel;
        set => this.RaiseAndSetIfChanged(ref _ocrModel, value);
    }

    public bool UseDocOrientationClassify
    {
        get => _useDocOrientationClassify;
        set => this.RaiseAndSetIfChanged(ref _useDocOrientationClassify, value);
    }

    public bool UseDocUnwarping
    {
        get => _useDocUnwarping;
        set => this.RaiseAndSetIfChanged(ref _useDocUnwarping, value);
    }

    public bool UseChartRecognition
    {
        get => _useChartRecognition;
        set => this.RaiseAndSetIfChanged(ref _useChartRecognition, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        set => this.RaiseAndSetIfChanged(ref _statusIsError, value);
    }

    private void LoadFromService()
    {
        var s = _settingsService.Current;
        IntervalSecText = s.IntervalSec.ToString("0.##");
        DiffThresholdText = s.DiffThreshold.ToString("0.##");
        SubtitleCropRatioText = s.SubtitleCropRatio.ToString("0.##");
        OcrWorkersText = s.OcrWorkers.ToString();
        JobUrl = s.JobUrl;
        OcrToken = s.OcrToken;
        OcrModel = s.OcrModel;
        UseDocOrientationClassify = s.UseDocOrientationClassify;
        UseDocUnwarping = s.UseDocUnwarping;
        UseChartRecognition = s.UseChartRecognition;
        SetStatus("已载入当前配置。", error: false);
    }

    private void Save()
    {
        if (!double.TryParse(IntervalSecText.Trim(), out var interval) || interval <= 0)
        {
            SetStatus("切片间隔须为正数（秒）。", error: true);
            return;
        }

        if (!double.TryParse(DiffThresholdText.Trim(), out var diff) || diff <= 0 || diff > 1)
        {
            SetStatus("差异阈值须在 (0, 1] 之间，例如 0.10。", error: true);
            return;
        }

        if (!double.TryParse(SubtitleCropRatioText.Trim(), out var crop) || crop <= 0 || crop >= 1)
        {
            SetStatus("字幕裁剪比例须在 (0, 1) 之间，例如 0.15。", error: true);
            return;
        }

        if (!int.TryParse(OcrWorkersText.Trim(), out var workers) || workers < 1 || workers > 32)
        {
            SetStatus("OCR 并发数须为 1–32 的整数。", error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(JobUrl))
        {
            SetStatus("请填写 OCR API 网址。", error: true);
            return;
        }

        if (string.IsNullOrWhiteSpace(OcrModel))
        {
            SetStatus("请填写 OCR 模型名。", error: true);
            return;
        }

        _settingsService.Save(new Models.AppSettings
        {
            IntervalSec = interval,
            DiffThreshold = diff,
            SubtitleCropRatio = crop,
            OcrWorkers = workers,
            JobUrl = JobUrl.Trim(),
            OcrToken = OcrToken?.Trim() ?? "",
            OcrModel = OcrModel.Trim(),
            UseDocOrientationClassify = UseDocOrientationClassify,
            UseDocUnwarping = UseDocUnwarping,
            UseChartRecognition = UseChartRecognition,
        });

        LoadFromService();
        SetStatus("已保存。切片与 OCR 将使用新参数。", error: false);
    }

    private void ResetToDefaults()
    {
        var d = _settingsService.CreateDefaults();
        // Keep current token when resetting numeric/API defaults if defaults seed empty.
        if (string.IsNullOrWhiteSpace(d.OcrToken) && !string.IsNullOrWhiteSpace(OcrToken))
            d.OcrToken = OcrToken;

        IntervalSecText = d.IntervalSec.ToString("0.##");
        DiffThresholdText = d.DiffThreshold.ToString("0.##");
        SubtitleCropRatioText = d.SubtitleCropRatio.ToString("0.##");
        OcrWorkersText = d.OcrWorkers.ToString();
        JobUrl = d.JobUrl;
        OcrToken = d.OcrToken;
        OcrModel = d.OcrModel;
        UseDocOrientationClassify = d.UseDocOrientationClassify;
        UseDocUnwarping = d.UseDocUnwarping;
        UseChartRecognition = d.UseChartRecognition;
        SetStatus("已恢复默认值（尚未保存）。", error: false);
    }

    private void SetStatus(string text, bool error)
    {
        StatusIsError = error;
        StatusText = text;
    }
}

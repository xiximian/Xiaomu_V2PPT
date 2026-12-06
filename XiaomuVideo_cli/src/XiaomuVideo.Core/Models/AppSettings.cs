namespace XiaomuVideo.Core.Models;

public sealed class AppSettings
{
    public double IntervalSec { get; set; } = 7;
    public double DiffThreshold { get; set; } = 0.10;
    public double SubtitleCropRatio { get; set; } = 0.15;
    public int OcrWorkers { get; set; } = 5;
    public string JobUrl { get; set; } = AppConstants.DefaultJobUrl;
    public string OcrToken { get; set; } = "";
    public string OcrModel { get; set; } = AppConstants.DefaultOcrModel;
    public bool UseDocOrientationClassify { get; set; }
    public bool UseDocUnwarping { get; set; }
    public bool UseChartRecognition { get; set; }

    public AppSettings Clone() => new()
    {
        IntervalSec = IntervalSec,
        DiffThreshold = DiffThreshold,
        SubtitleCropRatio = SubtitleCropRatio,
        OcrWorkers = OcrWorkers,
        JobUrl = JobUrl,
        OcrToken = OcrToken,
        OcrModel = OcrModel,
        UseDocOrientationClassify = UseDocOrientationClassify,
        UseDocUnwarping = UseDocUnwarping,
        UseChartRecognition = UseChartRecognition,
    };
}

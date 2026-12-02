using System.Text.RegularExpressions;

namespace XiaomuVideo.Core.Models;

public static class AppConstants
{
    public const double IntervalSec = 7;
    public const double DiffThreshold = 0.10;
    public const double SubtitleCropRatio = 0.15;
    public const int OcrWorkers = 5;
    public const string SlidesDirName = "slides";
    public const string JobUrl = "https://paddleocr.aistudio-app.com/api/v2/ocr/jobs";
    public const string OcrModel = "PaddleOCR-VL-1.6";
    public static readonly string[] VideoExtensions =
        [".mp4", ".mkv", ".avi", ".flv", ".wmv", ".mov", ".webm", ".m4v"];
    public static readonly string[] ImageExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".bmp"];

    /// <summary>
    /// Token 不入库：优先环境变量 XIAOMU_OCR_TOKEN，其次工作目录旁的 OCR API.txt。
    /// </summary>
    public static string OcrToken => ResolveOcrToken();

    private static string? _cachedToken;

    private static string ResolveOcrToken()
    {
        if (_cachedToken != null) return _cachedToken;

        var fromEnv = Environment.GetEnvironmentVariable("XIAOMU_OCR_TOKEN");
        if (!string.IsNullOrWhiteSpace(fromEnv))
            return _cachedToken = fromEnv.Trim();

        foreach (var dir in CandidateDirs())
        {
            var path = Path.Combine(dir, "OCR API.txt");
            if (!File.Exists(path)) continue;
            var text = File.ReadAllText(path);
            var m = Regex.Match(text, @"TOKEN\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
            if (m.Success)
                return _cachedToken = m.Groups[1].Value.Trim();
        }

        return _cachedToken = "";
    }

    private static IEnumerable<string> CandidateDirs()
    {
        yield return AppContext.BaseDirectory;
        yield return Directory.GetCurrentDirectory();
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var i = 0; i < 6 && dir != null; i++, dir = dir.Parent!)
            yield return dir.FullName;
    }
}

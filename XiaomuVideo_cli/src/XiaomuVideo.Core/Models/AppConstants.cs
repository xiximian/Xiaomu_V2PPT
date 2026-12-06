namespace XiaomuVideo.Core.Models;

public static class AppConstants
{
    public const string SlidesDirName = "slides";
    public const string DefaultJobUrl = "https://paddleocr.aistudio-app.com/api/v2/ocr/jobs";
    public const string DefaultOcrModel = "PaddleOCR-VL-1.6";
    public static readonly string[] VideoExtensions =
        [".mp4", ".mkv", ".avi", ".flv", ".wmv", ".mov", ".webm", ".m4v"];
    public static readonly string[] ImageExtensions =
        [".jpg", ".jpeg", ".png", ".webp", ".bmp"];
}

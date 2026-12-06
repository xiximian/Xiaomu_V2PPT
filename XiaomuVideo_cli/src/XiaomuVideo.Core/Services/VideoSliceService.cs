using OpenCvSharp;
using XiaomuVideo.Core.Models;

namespace XiaomuVideo.Core.Services;

public sealed class VideoSliceService : IVideoSliceService
{
    private readonly IAppSettingsService _settings;

    public VideoSliceService(IAppSettingsService settings)
    {
        _settings = settings;
    }

    public Task<(int Sampled, int Kept)> SliceAsync(
        string videoPath,
        bool overwrite,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var cfg = _settings.Current;
        return Task.Run(() => SliceCore(videoPath, overwrite, cfg, progress, cancellationToken), cancellationToken);
    }

    private static (int Sampled, int Kept) SliceCore(
        string videoPath,
        bool overwrite,
        AppSettings cfg,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(videoPath))
            throw new FileNotFoundException("视频不存在", videoPath);

        var stem = Path.GetFileNameWithoutExtension(videoPath);
        var videoDir = Path.GetDirectoryName(videoPath)!;
        var outDir = Path.Combine(videoDir, AppConstants.SlidesDirName, stem);

        if (Directory.Exists(outDir))
        {
            var existing = Directory.EnumerateFiles(outDir)
                .Any(f => AppConstants.ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
            if (existing && !overwrite)
                throw new InvalidOperationException("切片已存在且未选择覆盖");
            if (overwrite)
            {
                foreach (var f in Directory.EnumerateFiles(outDir))
                    File.Delete(f);
            }
        }
        else
        {
            Directory.CreateDirectory(outDir);
        }

        using var capture = new VideoCapture(videoPath);
        if (!capture.IsOpened())
            throw new InvalidOperationException($"无法打开视频: {Path.GetFileName(videoPath)}");

        var fps = capture.Fps;
        var frameCount = capture.FrameCount;
        double durationSec = fps > 0 && frameCount > 0 ? frameCount / fps : 0;
        if (durationSec <= 0)
            durationSec = 3600; // fallback upper bound; loop breaks on read fail

        Mat? lastKept = null;
        var sampled = 0;
        var kept = 0;

        try
        {
            for (double t = 0; t <= durationSec + 1e-6; t += cfg.IntervalSec)
            {
                cancellationToken.ThrowIfCancellationRequested();
                capture.Set(VideoCaptureProperties.PosMsec, t * 1000.0);
                using var frame = new Mat();
                if (!capture.Read(frame) || frame.Empty())
                    continue;

                sampled++;
                var shouldKeep = false;
                var ratio = 0.0;

                if (lastKept is null)
                {
                    shouldKeep = true;
                }
                else
                {
                    ratio = DiffRatio(frame, lastKept, cfg.SubtitleCropRatio);
                    shouldKeep = ratio > cfg.DiffThreshold;
                }

                if (shouldKeep)
                {
                    kept++;
                    var outFile = Path.Combine(outDir, $"{kept:D4}.jpg");
                    SaveJpg(outFile, frame);
                    lastKept?.Dispose();
                    lastKept = frame.Clone();
                    progress?.Report($"keep t={t:F1}s diff={ratio:F3} -> {Path.GetFileName(outFile)}");
                }
                else
                {
                    progress?.Report($"drop t={t:F1}s diff={ratio:F3}");
                }
            }
        }
        finally
        {
            lastKept?.Dispose();
        }

        return (sampled, kept);
    }

    private static Mat CropForCompare(Mat frame, double subtitleCropRatio)
    {
        var h = frame.Rows;
        var cut = (int)(h * (1.0 - subtitleCropRatio));
        cut = Math.Clamp(cut, 1, h);
        return new Mat(frame, new Rect(0, 0, frame.Cols, cut));
    }

    private static double DiffRatio(Mat a, Mat b, double subtitleCropRatio)
    {
        using var cropA = CropForCompare(a, subtitleCropRatio);
        using var cropB = CropForCompare(b, subtitleCropRatio);
        using var grayA = new Mat();
        using var grayB = new Mat();
        Cv2.CvtColor(cropA, grayA, ColorConversionCodes.BGR2GRAY);
        Cv2.CvtColor(cropB, grayB, ColorConversionCodes.BGR2GRAY);

        Mat workB = grayB;
        Mat? resized = null;
        if (grayA.Size() != grayB.Size())
        {
            resized = new Mat();
            Cv2.Resize(grayB, resized, grayA.Size(), 0, 0, InterpolationFlags.Area);
            workB = resized;
        }

        try
        {
            using var diff = new Mat();
            Cv2.Absdiff(grayA, workB, diff);
            diff.ConvertTo(diff, MatType.CV_32F);
            var mean = Cv2.Mean(diff);
            return mean.Val0 / 255.0;
        }
        finally
        {
            resized?.Dispose();
        }
    }

    private static void SaveJpg(string path, Mat frame)
    {
        Cv2.ImEncode(".jpg", frame, out var buf, new ImageEncodingParam(ImwriteFlags.JpegQuality, 92));
        File.WriteAllBytes(path, buf);
    }
}

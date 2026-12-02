namespace XiaomuVideo.Core.Services;

public enum OcrExistingMode
{
    SkipExisting,
    OverwriteAll,
}

public interface IOcrApiService
{
    Task<(int Ok, int Skipped, int Failed)> OcrImagesAsync(
        IEnumerable<string> imagePaths,
        OcrExistingMode mode,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);

    string? ExtractTextFromJson(string jsonPath);
}

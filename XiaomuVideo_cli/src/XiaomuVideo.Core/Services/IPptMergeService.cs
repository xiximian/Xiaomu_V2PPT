namespace XiaomuVideo.Core.Services;

public interface IPptMergeService
{
    Task<string> MergeImagesToPptAsync(
        IReadOnlyList<string> imagePaths,
        string outputPptxPath,
        CancellationToken cancellationToken = default);
}

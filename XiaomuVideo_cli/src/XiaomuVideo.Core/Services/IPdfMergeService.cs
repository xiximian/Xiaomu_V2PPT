namespace XiaomuVideo.Core.Services;

public interface IPdfMergeService
{
    Task<string> MergeImagesToPdfAsync(
        IReadOnlyList<string> imagePaths,
        string outputPdfPath,
        CancellationToken cancellationToken = default);
}

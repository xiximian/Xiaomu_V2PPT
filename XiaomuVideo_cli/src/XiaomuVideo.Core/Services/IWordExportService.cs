namespace XiaomuVideo.Core.Services;

public interface IWordExportService
{
    Task<string> ExportVideoOcrToWordAsync(
        string videoDisplayName,
        IReadOnlyList<string> imagePathsInOrder,
        string outputDocxPath,
        bool includeSlideImages = false,
        CancellationToken cancellationToken = default);
}

namespace XiaomuVideo.Core.Services;

public interface IVideoSliceService
{
    Task<(int Sampled, int Kept)> SliceAsync(
        string videoPath,
        bool overwrite,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
}

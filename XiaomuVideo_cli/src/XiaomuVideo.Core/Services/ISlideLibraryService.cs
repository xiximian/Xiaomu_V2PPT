using XiaomuVideo.Core.Models;

namespace XiaomuVideo.Core.Services;

public interface ISlideLibraryService
{
    VideoItem CreateVideoItem(string videoPath);
    void RefreshVideo(VideoItem video);
    void DeleteSlides(IEnumerable<SlideItem> slides);
}

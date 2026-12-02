using XiaomuVideo.Core.Models;

namespace XiaomuVideo.Core.Services;

public sealed class SlideLibraryService : ISlideLibraryService
{
    public VideoItem CreateVideoItem(string videoPath)
    {
        var item = new VideoItem
        {
            VideoPath = videoPath,
            DisplayName = Path.GetFileName(videoPath),
        };
        RefreshVideo(item);
        return item;
    }

    public void RefreshVideo(VideoItem video)
    {
        video.RefreshSlides();
        if (video.SlideCount > 0)
            video.Status = $"已有 {video.SlideCount} 张切片";
    }

    public void DeleteSlides(IEnumerable<SlideItem> slides)
    {
        foreach (var slide in slides.ToList())
        {
            try
            {
                if (File.Exists(slide.ImagePath))
                    File.Delete(slide.ImagePath);
                if (File.Exists(slide.JsonPath))
                    File.Delete(slide.JsonPath);
            }
            catch
            {
                // ignore single-file failures
            }
        }
    }
}

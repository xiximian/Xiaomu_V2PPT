using XiaomuVideo.Core.Models;

namespace XiaomuVideo.Core.Services;

public interface IAppSettingsService
{
    AppSettings Current { get; }
    event EventHandler? Changed;
    void Reload();
    void Save(AppSettings settings);
    AppSettings CreateDefaults();
}

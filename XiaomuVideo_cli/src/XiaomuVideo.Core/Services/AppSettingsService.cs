using System.Text.Json;
using System.Text.RegularExpressions;
using XiaomuVideo.Core.Models;

namespace XiaomuVideo.Core.Services;

public sealed class AppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _settingsPath;
    private AppSettings _current;

    public AppSettingsService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "XiaomuVideo");
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");
        _current = LoadFromDiskOrDefault();
    }

    public AppSettings Current => _current.Clone();

    public event EventHandler? Changed;

    public void Reload()
    {
        _current = LoadFromDiskOrDefault();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Save(AppSettings settings)
    {
        var next = Normalize(settings.Clone());
        File.WriteAllText(_settingsPath, JsonSerializer.Serialize(next, JsonOptions));
        _current = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public AppSettings CreateDefaults()
    {
        var defaults = new AppSettings();
        SeedTokenIfEmpty(defaults);
        return defaults;
    }

    private AppSettings LoadFromDiskOrDefault()
    {
        if (File.Exists(_settingsPath))
        {
            try
            {
                var text = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(text, JsonOptions);
                if (loaded != null)
                {
                    SeedTokenIfEmpty(loaded);
                    return Normalize(loaded);
                }
            }
            catch
            {
                // fall through to defaults
            }
        }

        return CreateDefaults();
    }

    private static AppSettings Normalize(AppSettings s)
    {
        if (s.IntervalSec <= 0) s.IntervalSec = 7;
        if (s.DiffThreshold <= 0) s.DiffThreshold = 0.10;
        if (s.SubtitleCropRatio is <= 0 or >= 1) s.SubtitleCropRatio = 0.15;
        if (s.OcrWorkers < 1) s.OcrWorkers = 5;
        if (string.IsNullOrWhiteSpace(s.JobUrl)) s.JobUrl = AppConstants.DefaultJobUrl;
        if (string.IsNullOrWhiteSpace(s.OcrModel)) s.OcrModel = AppConstants.DefaultOcrModel;
        s.JobUrl = s.JobUrl.Trim().TrimEnd('/');
        s.OcrToken = s.OcrToken?.Trim() ?? "";
        s.OcrModel = s.OcrModel.Trim();
        return s;
    }

    private static void SeedTokenIfEmpty(AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.OcrToken)) return;

        var fromEnv = Environment.GetEnvironmentVariable("XIAOMU_OCR_TOKEN");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            settings.OcrToken = fromEnv.Trim();
            return;
        }

        foreach (var dir in CandidateDirs())
        {
            var path = Path.Combine(dir, "OCR API.txt");
            if (!File.Exists(path)) continue;
            var text = File.ReadAllText(path);
            var m = Regex.Match(text, @"TOKEN\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                settings.OcrToken = m.Groups[1].Value.Trim();
                return;
            }
        }
    }

    private static IEnumerable<string> CandidateDirs()
    {
        yield return AppContext.BaseDirectory;
        yield return Directory.GetCurrentDirectory();
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var i = 0; i < 6 && dir != null; i++, dir = dir.Parent!)
            yield return dir.FullName;
    }
}

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using XiaomuVideo.Core.Models;

namespace XiaomuVideo.Core.Services;

public sealed class OcrApiService : IOcrApiService
{
    private readonly HttpClient _http;
    private readonly IAppSettingsService _settings;

    public OcrApiService(HttpClient http, IAppSettingsService settings)
    {
        // Do not set DefaultRequestHeaders.Authorization — result CDN URLs reject it (400).
        _http = http;
        _settings = settings;
    }

    private HttpRequestMessage Auth(HttpMethod method, string url)
    {
        var token = _settings.Current.OcrToken;
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("未配置 PaddleOCR 密钥，请到「设置」填写。");

        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("bearer", token);
        return req;
    }

    public async Task<(int Ok, int Skipped, int Failed)> OcrImagesAsync(
        IEnumerable<string> imagePaths,
        OcrExistingMode mode,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var list = imagePaths.ToList();
        var ok = 0;
        var skipped = 0;
        var failed = 0;
        var workers = Math.Max(1, _settings.Current.OcrWorkers);
        using var gate = new SemaphoreSlim(workers);
        var tasks = list.Select(async path =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var jsonPath = Path.ChangeExtension(path, ".json");
                if (mode == OcrExistingMode.SkipExisting &&
                    File.Exists(jsonPath) &&
                    new FileInfo(jsonPath).Length > 0)
                {
                    Interlocked.Increment(ref skipped);
                    progress?.Report($"skip {Path.GetFileName(path)}");
                    return;
                }

                progress?.Report($"OCR {Path.GetFileName(path)}");
                await OcrOneAsync(path, jsonPath, progress, cancellationToken).ConfigureAwait(false);
                Interlocked.Increment(ref ok);
                progress?.Report($"saved {Path.GetFileName(jsonPath)}");
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref failed);
                progress?.Report($"FAIL {Path.GetFileName(path)}: {ex.Message}");
            }
            finally
            {
                gate.Release();
            }
        });

        await Task.WhenAll(tasks).ConfigureAwait(false);
        return (ok, skipped, failed);
    }

    private async Task OcrOneAsync(
        string imagePath,
        string jsonPath,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var jobId = await SubmitJobAsync(imagePath, cancellationToken).ConfigureAwait(false);
        progress?.Report($"jobId={jobId}");
        var jsonUrl = await PollResultUrlAsync(jobId, progress, cancellationToken).ConfigureAwait(false);
        var result = await FetchResultJsonAsync(jsonUrl, cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(
            jsonPath,
            JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }),
            Encoding.UTF8,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> SubmitJobAsync(string imagePath, CancellationToken cancellationToken)
    {
        var cfg = _settings.Current;
        await using var fs = File.OpenRead(imagePath);
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(cfg.OcrModel), "model");
        content.Add(
            new StringContent(JsonSerializer.Serialize(new
            {
                useDocOrientationClassify = cfg.UseDocOrientationClassify,
                useDocUnwarping = cfg.UseDocUnwarping,
                useChartRecognition = cfg.UseChartRecognition,
            })),
            "optionalPayload");
        var fileContent = new StreamContent(fs);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(fileContent, "file", Path.GetFileName(imagePath));

        using var req = Auth(HttpMethod.Post, cfg.JobUrl);
        req.Content = content;
        using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"submit failed [{(int)resp.StatusCode}]: {body}");

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("data").GetProperty("jobId").GetString()
               ?? throw new InvalidOperationException("missing jobId");
    }

    private async Task<string> PollResultUrlAsync(
        string jobId,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var jobUrl = _settings.Current.JobUrl;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var req = Auth(HttpMethod.Get, $"{jobUrl}/{jobId}");
            using var resp = await _http.SendAsync(req, cancellationToken).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException($"poll failed [{(int)resp.StatusCode}]: {body}");

            using var doc = JsonDocument.Parse(body);
            var data = doc.RootElement.GetProperty("data");
            var state = data.GetProperty("state").GetString();
            if (state == "done")
            {
                return data.GetProperty("resultUrl").GetProperty("jsonUrl").GetString()
                       ?? throw new InvalidOperationException("missing jsonUrl");
            }

            if (state == "failed")
            {
                var msg = data.TryGetProperty("errorMsg", out var e) ? e.GetString() : "unknown";
                throw new InvalidOperationException($"job failed: {msg}");
            }

            progress?.Report($"status: {state}");
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<object> FetchResultJsonAsync(string jsonUrl, CancellationToken cancellationToken)
    {
        var text = await _http.GetStringAsync(jsonUrl, cancellationToken).ConfigureAwait(false);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 0)
            return new { raw = text, items = Array.Empty<object>() };

        var items = lines.Select(l => JsonSerializer.Deserialize<JsonElement>(l)).ToList();
        if (items.Count == 1)
            return items[0];
        return new { items };
    }

    public string? ExtractTextFromJson(string jsonPath)
    {
        if (!File.Exists(jsonPath) || new FileInfo(jsonPath).Length == 0)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath, Encoding.UTF8));
            var root = doc.RootElement;

            if (root.TryGetProperty("items", out var itemsArr) && itemsArr.ValueKind == JsonValueKind.Array)
            {
                var sb = new StringBuilder();
                foreach (var item in itemsArr.EnumerateArray())
                {
                    var part = ExtractFromResultObject(item);
                    if (!string.IsNullOrWhiteSpace(part))
                    {
                        if (sb.Length > 0) sb.AppendLine().AppendLine();
                        sb.Append(part);
                    }
                }
                return sb.Length > 0 ? sb.ToString() : null;
            }

            return ExtractFromResultObject(root);
        }
        catch
        {
            return null;
        }
    }

    private static string? ExtractFromResultObject(JsonElement root)
    {
        if (!root.TryGetProperty("result", out var result))
            return null;
        if (!result.TryGetProperty("layoutParsingResults", out var layouts) ||
            layouts.ValueKind != JsonValueKind.Array)
            return null;

        var sb = new StringBuilder();
        foreach (var layout in layouts.EnumerateArray())
        {
            if (layout.TryGetProperty("markdown", out var md) &&
                md.TryGetProperty("text", out var textEl))
            {
                var t = textEl.GetString();
                if (!string.IsNullOrWhiteSpace(t))
                {
                    if (sb.Length > 0) sb.AppendLine().AppendLine();
                    sb.Append(t.Trim());
                    continue;
                }
            }

            if (layout.TryGetProperty("prunedResult", out var pruned))
            {
                var fallback = pruned.ToString();
                if (!string.IsNullOrWhiteSpace(fallback))
                {
                    if (sb.Length > 0) sb.AppendLine().AppendLine();
                    sb.Append(fallback);
                }
            }
        }

        return sb.Length > 0 ? sb.ToString() : null;
    }
}

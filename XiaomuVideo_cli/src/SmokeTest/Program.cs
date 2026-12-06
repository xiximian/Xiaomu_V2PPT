using XiaomuVideo.Core.Services;

var sample = """
## arc 弓弧形

<div style="text-align: center;"><img src="imgs/img_in_image_box_647_119_833_300.jpg" alt="Image" width="21%" /></div>

正文一行
""";

var lines = WordExportService.ParseContentLines(sample);
foreach (var l in lines)
    Console.WriteLine($"{(l.IsHeading ? "H" : "B")}: [{l.Text}]");

if (lines.Any(l => l.Text.Contains("<div") || l.Text.Contains("<img")))
    throw new Exception("html not stripped");
if (!lines.Any(l => l.IsHeading && l.Text == "arc 弓弧形"))
    throw new Exception("heading not parsed");

var root = @"D:\Program Files\JiJiDown\Download\【全22集】词根+字母起源课 溯源记单词  告别死记硬背";
var stem = Directory.GetDirectories(Path.Combine(root, "slides"))
    .Select(Path.GetFileName)
    .First(n => n!.Contains("P10"))!;
var slides = Path.Combine(root, "slides", stem);
var imgs = Directory.GetFiles(slides, "*.jpg").OrderBy(f => f).Take(3).ToList();

var pdfPath = Path.Combine(root, stem + "_selected_smoke.pdf");
await new PdfMergeService().MergeImagesToPdfAsync(imgs, pdfPath);
Console.WriteLine("PDF size=" + new FileInfo(pdfPath).Length);

var http = new HttpClient();
var ocr = new OcrApiService(http, new AppSettingsService());
var docx = Path.Combine(root, stem + "_smoke.docx");
await new WordExportService(ocr).ExportVideoOcrToWordAsync(stem, imgs, docx, includeSlideImages: false);
Console.WriteLine("DOCX size=" + new FileInfo(docx).Length);
Console.WriteLine("SMOKE PASS");

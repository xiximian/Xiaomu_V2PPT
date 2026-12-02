using System.Text.RegularExpressions;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace XiaomuVideo.Core.Services;

public sealed class WordExportService : IWordExportService
{
    private static readonly Regex HtmlBlockRegex = new(
        @"<div\b[^>]*>[\s\S]*?</div>|<img\b[^>]*/?>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HeadingRegex = new(
        @"^(#{1,6})\s+(.+?)\s*$",
        RegexOptions.Compiled);

    private readonly IOcrApiService _ocr;

    public WordExportService(IOcrApiService ocr) => _ocr = ocr;

    public Task<string> ExportVideoOcrToWordAsync(
        string videoDisplayName,
        IReadOnlyList<string> imagePathsInOrder,
        string outputDocxPath,
        bool includeSlideImages = false,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var dir = Path.GetDirectoryName(outputDocxPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            if (File.Exists(outputDocxPath))
                File.Delete(outputDocxPath);

            using var doc = WordprocessingDocument.Create(outputDocxPath, WordprocessingDocumentType.Document);
            var main = doc.AddMainDocumentPart();
            main.Document = new Document(new Body());
            var body = main.Document.Body!;

            // 文档标题：宋体四号加粗
            body.Append(CreateTextParagraph(videoDisplayName, "28", bold: true));

            var pageBlocks = new List<(string ImagePath, List<ContentLine> Lines)>();
            foreach (var imagePath in imagePathsInOrder)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var jsonPath = Path.ChangeExtension(imagePath, ".json");
                var raw = _ocr.ExtractTextFromJson(jsonPath);
                var lines = ParseContentLines(raw);
                if (lines.Count == 0 && !includeSlideImages)
                    continue;
                pageBlocks.Add((imagePath, lines));
            }

            for (var i = 0; i < pageBlocks.Count; i++)
            {
                var (imagePath, lines) = pageBlocks[i];

                if (includeSlideImages && File.Exists(imagePath))
                    body.Append(CreateImageParagraph(main, imagePath));

                foreach (var line in lines)
                {
                    // 正文小四；Markdown 标题去 # 后四号加粗
                    if (line.IsHeading)
                        body.Append(CreateTextParagraph(line.Text, "28", bold: true));
                    else
                        body.Append(CreateTextParagraph(line.Text, "24", bold: false));
                }

                if (i < pageBlocks.Count - 1)
                {
                    body.Append(CreateTextParagraph("", "24", bold: false));
                    body.Append(CreateTextParagraph("", "24", bold: false));
                }
            }

            main.Document.Save();
            return outputDocxPath;
        }, cancellationToken);
    }

    public static List<ContentLine> ParseContentLines(string? raw)
    {
        var result = new List<ContentLine>();
        if (string.IsNullOrWhiteSpace(raw))
            return result;

        // 去掉 OCR markdown 里的 HTML 图片块
        var cleaned = HtmlBlockRegex.Replace(raw, "");
        cleaned = cleaned.Replace("\r\n", "\n").Replace('\r', '\n');

        foreach (var rawLine in cleaned.Split('\n'))
        {
            var line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
                continue;

            // 清理残留纯 HTML 行
            if (line.Contains('<') && line.Contains('>') &&
                (line.Contains("<img", StringComparison.OrdinalIgnoreCase) ||
                 line.Contains("<div", StringComparison.OrdinalIgnoreCase)))
                continue;

            var m = HeadingRegex.Match(line.Trim());
            if (m.Success)
            {
                result.Add(new ContentLine(m.Groups[2].Value.Trim(), IsHeading: true));
            }
            else
            {
                result.Add(new ContentLine(line.Trim(), IsHeading: false));
            }
        }

        return result;
    }

    private static Paragraph CreateTextParagraph(string text, string fontSizeHalfPoints, bool bold)
    {
        var runProps = new RunProperties(
            new RunFonts { Ascii = "宋体", HighAnsi = "宋体", EastAsia = "宋体" },
            new FontSize { Val = fontSizeHalfPoints },
            new FontSizeComplexScript { Val = fontSizeHalfPoints });
        if (bold)
            runProps.Append(new Bold());

        return new Paragraph(new Run(runProps, new Text(text)));
    }

    private static Paragraph CreateImageParagraph(MainDocumentPart main, string imagePath)
    {
        var ext = Path.GetExtension(imagePath).ToLowerInvariant();
        var imagePartType = ext switch
        {
            ".png" => ImagePartType.Png,
            ".bmp" => ImagePartType.Bmp,
            ".gif" => ImagePartType.Gif,
            _ => ImagePartType.Jpeg,
        };

        var imagePart = main.AddImagePart(imagePartType);
        using (var stream = File.OpenRead(imagePath))
            imagePart.FeedData(stream);

        // 默认按约 5.5 英寸宽插入（保持可读）
        const long widthEmu = 5029200L; // 5.5"
        long heightEmu = 2834640L; // ~3.1" fallback 16:9-ish
        try
        {
            using var img = SixLabors.ImageSharp.Image.Load(imagePath);
            if (img.Width > 0)
                heightEmu = widthEmu * img.Height / img.Width;
        }
        catch
        {
            // keep fallback
        }

        var relId = main.GetIdOfPart(imagePart);
        var element = new Drawing(
            new DW.Inline(
                new DW.Extent { Cx = widthEmu, Cy = heightEmu },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = 1U, Name = Path.GetFileName(imagePath) },
                new DW.NonVisualGraphicFrameDrawingProperties(
                    new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties { Id = 0U, Name = Path.GetFileName(imagePath) },
                                new PIC.NonVisualPictureDrawingProperties()),
                            new PIC.BlipFill(
                                new A.Blip { Embed = relId },
                                new A.Stretch(new A.FillRectangle())),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = widthEmu, Cy = heightEmu }),
                                new A.PresetGeometry(new A.AdjustValueList())
                                { Preset = A.ShapeTypeValues.Rectangle })))
                    { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            {
                DistanceFromTop = 0U,
                DistanceFromBottom = 0U,
                DistanceFromLeft = 0U,
                DistanceFromRight = 0U,
            });

        return new Paragraph(new Run(element));
    }

    public readonly record struct ContentLine(string Text, bool IsHeading);
}

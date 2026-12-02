using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace XiaomuVideo.Core.Services;

public sealed class PdfMergeService : IPdfMergeService
{
    public Task<string> MergeImagesToPdfAsync(
        IReadOnlyList<string> imagePaths,
        string outputPdfPath,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var images = imagePaths.Where(File.Exists).ToList();
            if (images.Count == 0)
                throw new InvalidOperationException("没有可合并的图片");

            var dir = Path.GetDirectoryName(outputPdfPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            if (File.Exists(outputPdfPath))
                File.Delete(outputPdfPath);

            using var document = new PdfDocument();
            document.Info.Title = Path.GetFileNameWithoutExtension(outputPdfPath);

            foreach (var imagePath in images)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var xImage = XImage.FromFile(imagePath);
                var page = document.AddPage();

                // Fit page to image pixel size in points (72 dpi assumption if DPI missing)
                var dpiX = xImage.HorizontalResolution > 1 ? xImage.HorizontalResolution : 96.0;
                var dpiY = xImage.VerticalResolution > 1 ? xImage.VerticalResolution : 96.0;
                page.Width = XUnit.FromPoint(xImage.PixelWidth * 72.0 / dpiX);
                page.Height = XUnit.FromPoint(xImage.PixelHeight * 72.0 / dpiY);

                using var gfx = XGraphics.FromPdfPage(page);
                gfx.DrawImage(xImage, 0, 0, page.Width.Point, page.Height.Point);
            }

            document.Save(outputPdfPath);
            return outputPdfPath;
        }, cancellationToken);
    }
}

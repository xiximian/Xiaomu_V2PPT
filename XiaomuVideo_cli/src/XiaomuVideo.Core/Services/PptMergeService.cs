using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Presentation;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace XiaomuVideo.Core.Services;

/// <summary>
/// Build a minimal but Office/WPS-valid PPTX (blank layout + full-bleed pictures).
/// </summary>
public sealed class PptMergeService : IPptMergeService
{
    // 16:9 in EMUs
    private const long SlideWidth = 12192000L;
    private const long SlideHeight = 6858000L;

    public Task<string> MergeImagesToPptAsync(
        IReadOnlyList<string> imagePaths,
        string outputPptxPath,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var images = imagePaths.Where(File.Exists).ToList();
            if (images.Count == 0)
                throw new InvalidOperationException("没有可合并的图片");

            var dir = Path.GetDirectoryName(outputPptxPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            if (File.Exists(outputPptxPath))
                File.Delete(outputPptxPath);

            using (var doc = PresentationDocument.Create(outputPptxPath, PresentationDocumentType.Presentation))
            {
                var presentationPart = doc.AddPresentationPart();
                presentationPart.Presentation = new Presentation();

                CreatePresentationStructure(presentationPart);

                uint slideId = 256;
                var slideIdList = presentationPart.Presentation.SlideIdList
                    ?? presentationPart.Presentation.AppendChild(new SlideIdList());

                var layoutPart = presentationPart.SlideMasterParts.First().SlideLayoutParts.First();

                foreach (var imagePath in images)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var slidePart = CreatePictureSlide(presentationPart, layoutPart, imagePath);
                    slideIdList.AppendChild(new SlideId
                    {
                        Id = slideId++,
                        RelationshipId = presentationPart.GetIdOfPart(slidePart),
                    });
                }

                presentationPart.Presentation.Save();
            }

            return outputPptxPath;
        }, cancellationToken);
    }

    private static void CreatePresentationStructure(PresentationPart presentationPart)
    {
        var slideMasterPart = presentationPart.AddNewPart<SlideMasterPart>("rId1");
        var themePart = presentationPart.AddNewPart<ThemePart>("rId2");
        themePart.Theme = CreateTheme();

        var slideLayoutPart = slideMasterPart.AddNewPart<SlideLayoutPart>("rId1");
        slideLayoutPart.SlideLayout = CreateBlankSlideLayout();

        slideMasterPart.SlideMaster = CreateSlideMaster(slideMasterPart.GetIdOfPart(slideLayoutPart));
        slideMasterPart.AddPart(themePart, "rId2");
        slideLayoutPart.AddPart(slideMasterPart, "rId1");

        presentationPart.Presentation.AppendChild(new SlideMasterIdList(
            new SlideMasterId
            {
                Id = 2147483648U,
                RelationshipId = presentationPart.GetIdOfPart(slideMasterPart),
            }));
        presentationPart.Presentation.AppendChild(new SlideIdList());
        presentationPart.Presentation.AppendChild(new SlideSize
        {
            Cx = (Int32Value)(int)SlideWidth,
            Cy = (Int32Value)(int)SlideHeight,
        });
        presentationPart.Presentation.AppendChild(new NotesSize
        {
            Cx = (Int64Value)SlideWidth,
            Cy = (Int64Value)SlideHeight,
        });
        presentationPart.Presentation.AppendChild(new DefaultTextStyle());
    }

    private static SlidePart CreatePictureSlide(
        PresentationPart presentationPart,
        SlideLayoutPart layoutPart,
        string imagePath)
    {
        var slidePart = presentationPart.AddNewPart<SlidePart>();
        slidePart.AddPart(layoutPart);

        var imagePartType = GuessImagePartType(imagePath);
        var imagePart = slidePart.AddImagePart(imagePartType);
        using (var stream = File.OpenRead(imagePath))
            imagePart.FeedData(stream);

        var relId = slidePart.GetIdOfPart(imagePart);
        slidePart.Slide = new Slide(
            new CommonSlideData(CreatePictureShapeTree(relId)),
            new ColorMapOverride(new A.MasterColorMapping()));
        slidePart.Slide.Save();
        return slidePart;
    }

    private static PartTypeInfo GuessImagePartType(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".png" => ImagePartType.Png,
            ".bmp" => ImagePartType.Bmp,
            ".gif" => ImagePartType.Gif,
            ".tif" or ".tiff" => ImagePartType.Tiff,
            _ => ImagePartType.Jpeg,
        };
    }

    private static ShapeTree CreatePictureShapeTree(string imageRelId)
    {
        var tree = new ShapeTree();
        tree.AppendChild(new P.NonVisualGroupShapeProperties(
            new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
            new P.NonVisualGroupShapeDrawingProperties(),
            new ApplicationNonVisualDrawingProperties()));
        tree.AppendChild(new GroupShapeProperties(
            new A.TransformGroup(
                new A.Offset { X = 0L, Y = 0L },
                new A.Extents { Cx = 0L, Cy = 0L },
                new A.ChildOffset { X = 0L, Y = 0L },
                new A.ChildExtents { Cx = 0L, Cy = 0L })));

        tree.AppendChild(new P.Picture(
            new P.NonVisualPictureProperties(
                new P.NonVisualDrawingProperties { Id = 2U, Name = "Picture 1" },
                new P.NonVisualPictureDrawingProperties(new A.PictureLocks { NoChangeAspect = true }),
                new ApplicationNonVisualDrawingProperties()),
            new P.BlipFill(
                new A.Blip { Embed = imageRelId },
                new A.Stretch(new A.FillRectangle())),
            new P.ShapeProperties(
                new A.Transform2D(
                    new A.Offset { X = 0L, Y = 0L },
                    new A.Extents { Cx = SlideWidth, Cy = SlideHeight }),
                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })));

        return tree;
    }

    private static ShapeTree CreateEmptyShapeTree()
    {
        var tree = new ShapeTree();
        tree.AppendChild(new P.NonVisualGroupShapeProperties(
            new P.NonVisualDrawingProperties { Id = 1U, Name = "" },
            new P.NonVisualGroupShapeDrawingProperties(),
            new ApplicationNonVisualDrawingProperties()));
        tree.AppendChild(new GroupShapeProperties(
            new A.TransformGroup(
                new A.Offset { X = 0L, Y = 0L },
                new A.Extents { Cx = 0L, Cy = 0L },
                new A.ChildOffset { X = 0L, Y = 0L },
                new A.ChildExtents { Cx = 0L, Cy = 0L })));
        return tree;
    }

    private static SlideLayout CreateBlankSlideLayout()
    {
        return new SlideLayout(
            new CommonSlideData(CreateEmptyShapeTree()) { Name = "Blank" },
            new ColorMapOverride(new A.MasterColorMapping()))
        {
            Type = SlideLayoutValues.Blank,
        };
    }

    private static SlideMaster CreateSlideMaster(string layoutRelId)
    {
        var master = new SlideMaster(
            new CommonSlideData(CreateEmptyShapeTree()),
            new P.ColorMap
            {
                Background1 = A.ColorSchemeIndexValues.Light1,
                Text1 = A.ColorSchemeIndexValues.Dark1,
                Background2 = A.ColorSchemeIndexValues.Light2,
                Text2 = A.ColorSchemeIndexValues.Dark2,
                Accent1 = A.ColorSchemeIndexValues.Accent1,
                Accent2 = A.ColorSchemeIndexValues.Accent2,
                Accent3 = A.ColorSchemeIndexValues.Accent3,
                Accent4 = A.ColorSchemeIndexValues.Accent4,
                Accent5 = A.ColorSchemeIndexValues.Accent5,
                Accent6 = A.ColorSchemeIndexValues.Accent6,
                Hyperlink = A.ColorSchemeIndexValues.Hyperlink,
                FollowedHyperlink = A.ColorSchemeIndexValues.FollowedHyperlink,
            });

        master.AppendChild(new SlideLayoutIdList(
            new SlideLayoutId { Id = 2147483649U, RelationshipId = layoutRelId }));
        return master;
    }

    private static A.Theme CreateTheme()
    {
        // Minimal Office-compatible theme (required by PowerPoint/WPS).
        var theme = new A.Theme { Name = "Office Theme" };
        var themeElements = new A.ThemeElements(
            new A.ColorScheme(
                new A.Dark1Color(new A.SystemColor { Val = A.SystemColorValues.WindowText, LastColor = "000000" }),
                new A.Light1Color(new A.SystemColor { Val = A.SystemColorValues.Window, LastColor = "FFFFFF" }),
                new A.Dark2Color(new A.RgbColorModelHex { Val = "44546A" }),
                new A.Light2Color(new A.RgbColorModelHex { Val = "E7E6E6" }),
                new A.Accent1Color(new A.RgbColorModelHex { Val = "4472C4" }),
                new A.Accent2Color(new A.RgbColorModelHex { Val = "ED7D31" }),
                new A.Accent3Color(new A.RgbColorModelHex { Val = "A5A5A5" }),
                new A.Accent4Color(new A.RgbColorModelHex { Val = "FFC000" }),
                new A.Accent5Color(new A.RgbColorModelHex { Val = "5B9BD5" }),
                new A.Accent6Color(new A.RgbColorModelHex { Val = "70AD47" }),
                new A.Hyperlink(new A.RgbColorModelHex { Val = "0563C1" }),
                new A.FollowedHyperlinkColor(new A.RgbColorModelHex { Val = "954F72" }))
            { Name = "Office" },
            new A.FontScheme(
                new A.MajorFont(
                    new A.LatinFont { Typeface = "Calibri Light" },
                    new A.EastAsianFont { Typeface = "" },
                    new A.ComplexScriptFont { Typeface = "" }),
                new A.MinorFont(
                    new A.LatinFont { Typeface = "Calibri" },
                    new A.EastAsianFont { Typeface = "" },
                    new A.ComplexScriptFont { Typeface = "" }))
            { Name = "Office" },
            new A.FormatScheme(
                new A.FillStyleList(
                    new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                    new A.GradientFill(
                        new A.GradientStopList(
                            new A.GradientStop(new A.SchemeColor(
                                new A.LuminanceModulation { Val = 110000 },
                                new A.SaturationModulation { Val = 105000 })
                            { Val = A.SchemeColorValues.PhColor })
                            { Position = 0 },
                            new A.GradientStop(new A.SchemeColor(
                                new A.LuminanceModulation { Val = 105000 },
                                new A.SaturationModulation { Val = 103000 })
                            { Val = A.SchemeColorValues.PhColor })
                            { Position = 50000 },
                            new A.GradientStop(new A.SchemeColor(
                                new A.LuminanceModulation { Val = 105000 },
                                new A.SaturationModulation { Val = 109000 })
                            { Val = A.SchemeColorValues.PhColor })
                            { Position = 100000 }),
                        new A.LinearGradientFill { Angle = 5400000, Scaled = false })
                    { Flip = A.TileFlipValues.None, RotateWithShape = true },
                    new A.GradientFill(
                        new A.GradientStopList(
                            new A.GradientStop(new A.SchemeColor(
                                new A.SaturationModulation { Val = 103000 },
                                new A.LuminanceModulation { Val = 102000 },
                                new A.Tint { Val = 94000 })
                            { Val = A.SchemeColorValues.PhColor })
                            { Position = 0 },
                            new A.GradientStop(new A.SchemeColor(
                                new A.SaturationModulation { Val = 110000 },
                                new A.LuminanceModulation { Val = 100000 },
                                new A.Shade { Val = 100000 })
                            { Val = A.SchemeColorValues.PhColor })
                            { Position = 50000 },
                            new A.GradientStop(new A.SchemeColor(
                                new A.LuminanceModulation { Val = 99000 },
                                new A.SaturationModulation { Val = 120000 },
                                new A.Shade { Val = 78000 })
                            { Val = A.SchemeColorValues.PhColor })
                            { Position = 100000 }),
                        new A.LinearGradientFill { Angle = 5400000, Scaled = false })
                    { Flip = A.TileFlipValues.None, RotateWithShape = true }),
                new A.LineStyleList(
                    CreateThemeLine(9525, 95000, 105000),
                    CreateThemeLine(25400, 100000, 100000),
                    CreateThemeLine(38100, 100000, 100000)),
                new A.EffectStyleList(
                    new A.EffectStyle(new A.EffectList()),
                    new A.EffectStyle(new A.EffectList()),
                    new A.EffectStyle(
                        new A.EffectList(
                            new A.OuterShadow(
                                new A.RgbColorModelHex(new A.Alpha { Val = 40000 }) { Val = "000000" })
                            {
                                BlurRadius = 40000L,
                                Distance = 23000L,
                                Direction = 5400000,
                                Alignment = A.RectangleAlignmentValues.Center,
                                RotateWithShape = false,
                            }))),
                new A.BackgroundFillStyleList(
                    new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                    new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor }),
                    new A.SolidFill(new A.SchemeColor { Val = A.SchemeColorValues.PhColor })))
            { Name = "Office" });

        theme.Append(themeElements);
        theme.Append(new A.ObjectDefaults());
        theme.Append(new A.ExtraColorSchemeList());
        return theme;
    }

    private static A.Outline CreateThemeLine(int width, int satMod, int lumMod)
    {
        return new A.Outline(
            new A.SolidFill(
                new A.SchemeColor(
                    new A.SaturationModulation { Val = satMod },
                    new A.LuminanceModulation { Val = lumMod })
                { Val = A.SchemeColorValues.PhColor }))
        {
            Width = width,
            CapType = A.LineCapValues.Flat,
            CompoundLineType = A.CompoundLineValues.Single,
            Alignment = A.PenAlignmentValues.Center,
        };
    }
}

using System.Globalization;
using ImageMagick;
using ImageMagick.Drawing;
using RazorBlogGenerator.Models;
using RazorBlogGenerator.Models.CV;

namespace RazorBlogGenerator;

internal static class SocialImageGenerator
{
    public const string ImagePath = "/og-image.png";

    public static void Generate(string dataDir, string distDir, SiteConfig site, IReadOnlyList<ContentPage> pages)
    {
        if (!string.Equals(site.DefaultOgImage, ImagePath, StringComparison.Ordinal))
        {
            return;
        }

        var destination = Path.Combine(distDir, "og-image.png");
        if (File.Exists(destination))
        {
            throw new InvalidOperationException($"Generated social image conflicts with an existing asset: {destination}");
        }

        var title = string.IsNullOrWhiteSpace(site.FooterText) ? site.SiteName : site.FooterText;
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new InvalidOperationException("A site name or footer text is required to generate the social image.");
        }

        var resume = pages.OfType<ResumeModel>().FirstOrDefault();
        var subtitle = string.IsNullOrWhiteSpace(resume?.Tagline) ? site.SiteName : resume.Tagline;
        var initial = StringInfo.GetNextTextElement(title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1]).ToUpperInvariant();
        var regularFont = Path.Combine(dataDir, "fonts", "Geist", "Geist-Regular.ttf");
        var boldFont = Path.Combine(dataDir, "fonts", "Geist", "Geist-Bold.ttf");

        using var image = new MagickImage(new MagickColor("#f8f9fa"), 1200, 630);
        new Drawables()
            .FillColor(new MagickColor("#212529"))
            .RoundRectangle(48, 48, 1152, 582, 24, 24)
            .FillColor(MagickColors.White)
            .Circle(210, 315, 318, 315)
            .Draw(image);

        DrawText(image, initial, boldFont, "#212529", 112, 140, 210, 355, TextAlignment.Center);
        DrawText(image, title, boldFont, "#ffffff", 72, 710, 390, 300, TextAlignment.Left);
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            DrawText(image, subtitle, regularFont, "#adb5bd", 34, 710, 390, 365, TextAlignment.Left);
        }

        image.Write(destination, MagickFormat.Png);
    }

    private static void DrawText(
        MagickImage image, string text, string font, string color,
        double pointSize, double maxWidth, double x, double y, TextAlignment alignment)
    {
        text = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var metrics = new Drawables().Font(font).FontPointSize(pointSize).FontTypeMetrics(text)
            ?? throw new InvalidOperationException($"Could not measure text using font: {font}");
        var fittedSize = pointSize * Math.Min(1, maxWidth / Math.Max(1, metrics.TextWidth));
        new Drawables()
            .Font(font)
            .FontPointSize(fittedSize)
            .FillColor(new MagickColor(color))
            .TextAlignment(alignment)
            .Text(x, y, text)
            .Draw(image);
    }
}

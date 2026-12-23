using YamlDotNet.Serialization;

namespace RazorBlogGenerator.Models;

public class ContentPage
{
    public string Model { get; set; } = string.Empty;
    public string Template { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? OgImage { get; set; }
    public Dictionary<string, string> Vars { get; set; } = [];
    public PdfOptions? Pdf { get; set; }

    [YamlIgnore]
    public string Route { get; set; } = "/";
}

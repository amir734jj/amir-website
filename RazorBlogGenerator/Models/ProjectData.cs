namespace RazorBlogGenerator.Models;

public class ProjectData
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Image { get; set; }
    public string? GithubUrl { get; set; }
    public List<string> GithubUrls { get; set; } = [];
    public List<string> Languages { get; set; } = [];
    public string? WebsiteUrl { get; set; }
    public string? BlogUrl { get; set; }
}

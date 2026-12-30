namespace RazorBlogGenerator.Models;

public class LibraryData
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string GithubUrl { get; set; } = string.Empty;
    public List<string> GithubUrls { get; set; } = [];
    public List<string> Languages { get; set; } = [];
    public string? CodeExample { get; set; }
    public string? CodeLanguage { get; set; }
}

namespace RazorBlogGenerator.Models;

public class GitHubRepositoryStats
{
    public int? Commits { get; set; }
    public string? StartedOn { get; set; }
    public string? LastPushedOn { get; set; }
    public string? Language { get; set; }
}

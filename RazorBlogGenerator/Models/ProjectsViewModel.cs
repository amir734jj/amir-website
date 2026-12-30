namespace RazorBlogGenerator.Models;

public sealed class ProjectsViewModel
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<RepositoryRow> Projects { get; init; }
    public required IReadOnlyList<RepositoryRow> Libraries { get; init; }
    public int TotalCommits { get; init; }
    public int LibraryCommits { get; init; }
    public int RepositoryCount { get; init; }
    public string Summary { get; init; } = string.Empty;

    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public bool HasSummary => !string.IsNullOrEmpty(Summary);
    public string DescriptionHtml => Description.Replace(Environment.NewLine, "<br />");
    public string DescriptionClass => HasSummary ? "lead text-secondary mb-3" : "lead text-secondary mb-5";
    public bool HasProjects => Projects.Count > 0;
    public bool HasLibraries => Libraries.Count > 0;
    public bool HasLibraryCommits => LibraryCommits > 0;
    public string LibraryCommitLabel => SiteHelpers.FormatCommitCount(LibraryCommits);

    public static ProjectsViewModel Create(ProjectsModel page, RenderContext context)
    {
        var projectRows = page.Projects
            .Select(project =>
            {
                var githubUrls = GitHubStatsStore.GetUrls(project.GithubUrl, project.GithubUrls);
                return RepositoryRow.Create(
                    name: project.Name,
                    description: project.Description,
                    image: project.Image,
                    githubUrl: project.GithubUrl,
                    websiteUrl: project.WebsiteUrl,
                    blogUrl: project.BlogUrl,
                    codeExample: null,
                    codeLanguage: null,
                    languages: project.Languages,
                    stats: AggregateStats(context, githubUrls),
                    repositoryCount: githubUrls.Count);
            })
            .ToList();
        var libraryRows = page.Libraries
            .Select(library =>
            {
                var githubUrls = GitHubStatsStore.GetUrls(library.GithubUrl, library.GithubUrls);
                return RepositoryRow.Create(
                    name: library.Name,
                    description: library.Description,
                    image: null,
                    githubUrl: library.GithubUrl,
                    websiteUrl: null,
                    blogUrl: null,
                    codeExample: library.CodeExample,
                    codeLanguage: library.CodeLanguage,
                    languages: library.Languages,
                    stats: AggregateStats(context, githubUrls),
                    repositoryCount: githubUrls.Count);
            })
            .ToList();

        var availableStats = projectRows
            .Concat(libraryRows)
            .Select(row => row.Stats)
            .Where(stats => stats is not null)
            .Cast<GitHubRepositoryStats>()
            .ToList();
        var libraryCommits = libraryRows.Sum(row => row.Stats?.Commits ?? 0);
        var totalCommits = projectRows.Sum(row => row.Stats?.Commits ?? 0) + libraryCommits;
        var repositoryCount = page.Projects
            .SelectMany(project => GitHubStatsStore.GetUrls(project.GithubUrl, project.GithubUrls))
            .Concat(page.Libraries.SelectMany(library => GitHubStatsStore.GetUrls(library.GithubUrl, library.GithubUrls)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        var earliestStart = availableStats
            .Where(stats => !string.IsNullOrWhiteSpace(stats.StartedOn))
            .Select(stats => stats.StartedOn!)
            .OrderBy(date => date, StringComparer.Ordinal)
            .FirstOrDefault();

        var summary = totalCommits > 0
            ? $"{SiteHelpers.FormatCommitCount(totalCommits)} across {repositoryCount} open-source repositories"
                + (string.IsNullOrWhiteSpace(earliestStart)
                    ? string.Empty
                    : $" since {SiteHelpers.FormatMonthYear(earliestStart)}")
            : string.Empty;

        return new ProjectsViewModel
        {
            Title = page.Title,
            Description = page.Description,
            Projects = projectRows,
            Libraries = libraryRows,
            TotalCommits = totalCommits,
            LibraryCommits = libraryCommits,
            RepositoryCount = repositoryCount,
            Summary = summary
        };
    }

    private static GitHubRepositoryStats? AggregateStats(RenderContext context, IReadOnlyList<string> githubUrls)
    {
        var stats = githubUrls
            .Select(context.GetRepositoryStats)
            .Where(repositoryStats => repositoryStats is not null)
            .Cast<GitHubRepositoryStats>()
            .ToList();
        if (stats.Count == 0)
        {
            return null;
        }

        var languages = stats
            .Where(repositoryStats => !string.IsNullOrWhiteSpace(repositoryStats.Language))
            .Select(repositoryStats => repositoryStats.Language!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(language => language, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new GitHubRepositoryStats
        {
            Commits = stats.Any(repositoryStats => repositoryStats.Commits is not null)
                ? stats.Sum(repositoryStats => repositoryStats.Commits ?? 0)
                : null,
            StartedOn = stats
                .Where(repositoryStats => !string.IsNullOrWhiteSpace(repositoryStats.StartedOn))
                .Select(repositoryStats => repositoryStats.StartedOn!)
                .OrderBy(date => date, StringComparer.Ordinal)
                .FirstOrDefault(),
            LastPushedOn = stats
                .Where(repositoryStats => !string.IsNullOrWhiteSpace(repositoryStats.LastPushedOn))
                .Select(repositoryStats => repositoryStats.LastPushedOn!)
                .OrderByDescending(date => date, StringComparer.Ordinal)
                .FirstOrDefault(),
            Language = languages.Count > 0 ? string.Join(", ", languages) : null
        };
    }
}

public sealed class RepositoryRow
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public string? Image { get; init; }
    public string? GithubUrl { get; init; }
    public string? WebsiteUrl { get; init; }
    public string? BlogUrl { get; init; }
    public string? CodeExample { get; init; }
    public string? CodeLanguage { get; init; }
    public IReadOnlyList<string> Languages { get; init; } = [];
    public GitHubRepositoryStats? Stats { get; init; }
    public int RepositoryCount { get; init; } = 1;

    public bool HasImage => !string.IsNullOrWhiteSpace(Image);
    public bool HasGithubUrl => !string.IsNullOrWhiteSpace(GithubUrl);
    public bool HasWebsiteUrl => !string.IsNullOrWhiteSpace(WebsiteUrl);
    public bool HasBlogUrl => !string.IsNullOrWhiteSpace(BlogUrl);
    public bool HasCodeExample => !string.IsNullOrWhiteSpace(CodeExample);
    public string CodeLanguageClass => string.IsNullOrWhiteSpace(CodeLanguage) ? "plaintext" : CodeLanguage;

    public string? Language => Languages.Count > 0
        ? string.Join(", ", Languages)
        : string.IsNullOrWhiteSpace(Stats?.Language) ? null : Stats.Language;
    public string? CommitLabel => Stats?.Commits is int commits ? SiteHelpers.FormatCommitCount(commits) : null;

    public string CommitTitle => RepositoryCount > 1
        ? "Commits across linked repositories"
        : "Commits on the default branch";

    public string? StartedLabel => string.IsNullOrWhiteSpace(Stats?.StartedOn)
        ? null
        : $"Started {SiteHelpers.FormatMonthYear(Stats.StartedOn)}";

    public string? StartedTitle => string.IsNullOrWhiteSpace(Stats?.StartedOn)
        ? null
        : $"Started {SiteHelpers.FormatDate(Stats.StartedOn)}";

    public bool HasStats => CommitLabel is not null || StartedLabel is not null;

    public static RepositoryRow Create(
        string name,
        string description,
        string? image,
        string? githubUrl,
        string? websiteUrl,
        string? blogUrl,
        string? codeExample,
        string? codeLanguage,
        IReadOnlyList<string> languages,
        GitHubRepositoryStats? stats,
        int repositoryCount) => new()
    {
        Name = name,
        Description = description,
        Image = image,
        GithubUrl = githubUrl,
        WebsiteUrl = websiteUrl,
        BlogUrl = blogUrl,
        CodeExample = codeExample,
        CodeLanguage = codeLanguage,
        Languages = languages.Where(language => !string.IsNullOrWhiteSpace(language)).ToList(),
        Stats = stats,
        RepositoryCount = repositoryCount
    };
}

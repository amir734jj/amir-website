namespace RazorBlogGenerator.Models;

public class RenderContext
{
    public required ContentPage Page { get; init; }
    public required IReadOnlyList<ContentPage> AllPages { get; init; }
    public required SiteConfig Site { get; init; }
    public string BodyHtml { get; init; } = string.Empty;
    public bool IsPdf { get; init; }
    public IReadOnlyDictionary<string, GitHubRepositoryStats> GitHubStats { get; init; } =
        new Dictionary<string, GitHubRepositoryStats>(StringComparer.OrdinalIgnoreCase);

    private ProjectsViewModel? _projectsViewModel;
    public ProjectsViewModel ProjectsPage => _projectsViewModel ??= ProjectsViewModel.Create(
        Page as ProjectsModel ?? throw new InvalidOperationException("ProjectsPage is only available for ProjectsModel pages."),
        this);

    private IndexViewModel? _indexViewModel;
    public IndexViewModel IndexPage => _indexViewModel ??= IndexViewModel.Create(
        Page as IndexModel ?? throw new InvalidOperationException("IndexPage is only available for IndexModel pages."),
        this);

    public GitHubRepositoryStats? GetRepositoryStats(string? githubUrl) =>
        GitHubStatsStore.Find(GitHubStats, githubUrl);

    public IReadOnlyList<PostModel> GetAllDescendants()
    {
        var currentRoute = Page.Route.TrimEnd('/') + "/";
        var hiddenIndexRoutes = AllPages
            .OfType<IndexModel>()
            .Where(p => p.Hidden && p.Route != Page.Route)
            .Select(p => p.Route.TrimEnd('/') + "/")
            .ToHashSet();

        return AllPages
            .OfType<PostModel>()
            .Where(p => !p.Hidden
                && p.Route != Page.Route
                && p.Route.StartsWith(currentRoute)
                && !hiddenIndexRoutes.Any(hr => p.Route.StartsWith(hr)))
            .OrderByDescending(p => p.PublishedOn)
            .ToList();
    }

    public IReadOnlyList<(string Label, string Href)> GetBreadcrumbs()
    {
        var crumbs = new List<(string Label, string Href)>();
        var segments = Page.Route.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var path = "/";

        crumbs.Add(("Home", "/"));

        foreach (var segment in segments)
        {
            path += segment + "/";
            var matchedPage = AllPages.FirstOrDefault(p => p.Route == path);
            var label = matchedPage?.Title ?? segment;
            crumbs.Add((label, path));
        }

        return crumbs;
    }
}

namespace RazorBlogGenerator.Models;

public sealed class IndexViewModel
{
    public required string Title { get; init; }
    public string? Description { get; init; }
    public required IReadOnlyList<PostSummaryViewModel> Posts { get; init; }
    public required IReadOnlyList<string> Tags { get; init; }

    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public string DescriptionHtml => (Description ?? string.Empty).Replace(Environment.NewLine, "<br />");
    public bool HasPosts => Posts.Count > 0;
    public bool HasTags => Tags.Count > 0;

    public static IndexViewModel Create(IndexModel page, RenderContext context)
    {
        var posts = context.GetAllDescendants();
        var basePath = page.Route;
        var tagCounts = posts
            .SelectMany(post => post.Tags)
            .GroupBy(tag => tag, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Name: group.First(), Count: group.Count()))
            .OrderByDescending(tag => tag.Count)
            .ThenBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase);
        var tags = (page.MaxTags > 0 ? tagCounts.Take(page.MaxTags) : tagCounts)
            .Select(tag => tag.Name)
            .ToList();

        return new IndexViewModel
        {
            Title = page.Title,
            Description = page.Description,
            Tags = tags,
            Posts = posts
                .Select(post => new PostSummaryViewModel
                {
                    Title = post.Title,
                    Excerpt = post.Excerpt,
                    Route = post.Route,
                    PublishedOn = post.PublishedOn,
                    PublishedLabel = SiteHelpers.FormatDate(post.PublishedOn),
                    ReadTimeLabel = $"{SiteHelpers.ReadTimeMinutes(post.RenderedHtml)} min read",
                    Tags = post.Tags
                        .Select(tag => new TagLinkViewModel
                        {
                            Name = tag,
                            Href = SiteHelpers.TagHref(basePath, tag)
                        })
                        .ToList()
                })
                .ToList()
        };
    }
}

public sealed class PostSummaryViewModel
{
    public required string Title { get; init; }
    public required string Excerpt { get; init; }
    public required string Route { get; init; }
    public required string PublishedOn { get; init; }
    public required string PublishedLabel { get; init; }
    public required string ReadTimeLabel { get; init; }
    public required IReadOnlyList<TagLinkViewModel> Tags { get; init; }

    public bool HasTags => Tags.Count > 0;
    public string DataTags => string.Join("|", Tags.Select(tag => tag.Name));
}

public sealed class TagLinkViewModel
{
    public required string Name { get; init; }
    public required string Href { get; init; }
}

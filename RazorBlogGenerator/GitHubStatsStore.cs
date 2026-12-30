using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Octokit;
using RazorBlogGenerator.Models;
using Serilog;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace RazorBlogGenerator;

public static partial class GitHubStatsStore
{
    public const string FileName = "github-stats.json";

    private static readonly TimeSpan DefaultCacheMaxAge = TimeSpan.FromHours(12);
    private static readonly ConcurrentDictionary<string, DateTimeOffset> LastRefreshAttempts =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private sealed class GitHubStatsCache
    {
        public string? FetchedOn { get; set; }
        public Dictionary<string, GitHubRepositoryStats> Repositories { get; set; } = [];
    }

    public static IReadOnlyDictionary<string, GitHubRepositoryStats> Load(string path)
    {
        if (!File.Exists(path))
        {
            return new Dictionary<string, GitHubRepositoryStats>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var cache = JsonSerializer.Deserialize<GitHubStatsCache>(File.ReadAllText(path), JsonOptions);
            return (cache?.Repositories ?? [])
                .GroupBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key.ToLowerInvariant(), g => g.First().Value, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not read GitHub stats cache {Path}", path);
            return new Dictionary<string, GitHubRepositoryStats>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static string? GetRepositoryKey(string? githubUrl)
    {
        if (string.IsNullOrWhiteSpace(githubUrl) || !Uri.TryCreate(githubUrl, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) &&
            !uri.Host.Equals("www.github.com", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var segments = uri.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
        {
            return null;
        }

        var repo = segments[1];
        if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
        {
            repo = repo[..^4];
        }

        return $"{segments[0]}/{repo}".ToLowerInvariant();
    }

    public static GitHubRepositoryStats? Find(
        IReadOnlyDictionary<string, GitHubRepositoryStats> stats,
        string? githubUrl)
    {
        var key = GetRepositoryKey(githubUrl);
        return key is not null && stats.TryGetValue(key, out var repositoryStats)
            ? repositoryStats
            : null;
    }

    public static IReadOnlyList<string> GetUrls(string? primaryUrl, IEnumerable<string> additionalUrls)
    {
        var urls = new List<string>();
        if (!string.IsNullOrWhiteSpace(primaryUrl))
        {
            urls.Add(primaryUrl);
        }

        urls.AddRange(additionalUrls.Where(url => !string.IsNullOrWhiteSpace(url)));
        return urls.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static async Task EnsureFreshAsync(string dataDir, string cachePath, TimeSpan? maxAge = null)
    {
        var fullCachePath = Path.GetFullPath(cachePath);
        var ttl = maxAge ?? DefaultCacheMaxAge;

        try
        {
            var githubUrls = await ReadGithubUrlsAsync(dataDir);
            if (githubUrls is null || githubUrls.Count == 0)
            {
                return;
            }

            var existing = Load(fullCachePath);
            var missingRepository = githubUrls
                .Select(GetRepositoryKey)
                .Where(key => key is not null)
                .Any(key => !existing.ContainsKey(key!));
            var lastAttempt = LastRefreshAttempts.TryGetValue(fullCachePath, out var attempt)
                ? attempt
                : File.Exists(fullCachePath)
                    ? File.GetLastWriteTimeUtc(fullCachePath)
                    : DateTimeOffset.MinValue;

            var isFresh = File.Exists(fullCachePath)
                && !missingRepository
                && DateTimeOffset.UtcNow - lastAttempt < ttl;
            if (isFresh || DateTimeOffset.UtcNow - lastAttempt < TimeSpan.FromMinutes(5))
            {
                return;
            }

            LastRefreshAttempts[fullCachePath] = DateTimeOffset.UtcNow;
            var failures = await RefreshAsync(dataDir, fullCachePath);
            if (failures > 0)
            {
                Log.Warning("Continuing with cached GitHub stats after {Count} refresh failure(s)", failures);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not refresh GitHub stats; continuing with cached values if available");
        }
    }

    public static async Task<int> RefreshAsync(string dataDir, string cachePath)
    {
        var githubUrls = await ReadGithubUrlsAsync(dataDir);
        if (githubUrls is null)
        {
            return 1;
        }

        var existing = Load(cachePath);
        var repositories = new Dictionary<string, GitHubRepositoryStats>(existing, StringComparer.OrdinalIgnoreCase);

        var client = CreateClient();
        var failures = 0;

        foreach (var githubUrl in githubUrls)
        {
            var key = GetRepositoryKey(githubUrl);
            if (key is null)
            {
                Log.Warning("Skipping unsupported GitHub URL: {Url}", githubUrl);
                failures++;
                continue;
            }

            var parts = key.Split('/');
            var stats = await FetchRepositoryAsync(client, parts[0], parts[1], existing.GetValueOrDefault(key));
            if (stats is null)
            {
                failures++;
                continue;
            }

            repositories[key] = stats;
            Log.Information(
                "{Repository}: {Commits} commits, started {StartedOn}",
                key,
                stats.Commits,
                stats.StartedOn);
        }

        var cache = new GitHubStatsCache
        {
            FetchedOn = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Repositories = repositories
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .ToDictionary(kv => kv.Key, kv => kv.Value)
        };

        Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
        await File.WriteAllTextAsync(cachePath, JsonSerializer.Serialize(cache, JsonOptions) + Environment.NewLine);

        if (failures > 0)
        {
            Log.Warning("Failed to refresh {Count} of {Total} repositories", failures, githubUrls.Count);
        }
        else
        {
            Log.Information("Updated GitHub stats for {Count} repositories in {Path}", githubUrls.Count, cachePath);
        }

        return failures;
    }

    private static async Task<List<string>?> ReadGithubUrlsAsync(string dataDir)
    {
        var projectsFile = Path.Combine(dataDir, "projects", "index.yaml");
        if (!File.Exists(projectsFile))
        {
            Log.Error("Could not find the projects file at {Path}", projectsFile);
            return null;
        }

        var deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();
        var projects = deserializer.Deserialize<ProjectsModel>(await File.ReadAllTextAsync(projectsFile));

        return projects.Projects
            .SelectMany(project => GetUrls(project.GithubUrl, project.GithubUrls))
            .Concat(projects.Libraries.SelectMany(library => GetUrls(library.GithubUrl, library.GithubUrls)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static GitHubClient CreateClient()
    {
        var client = new GitHubClient(new ProductHeaderValue("amir-website-stats"));
        client.Connection.SetRequestTimeout(TimeSpan.FromSeconds(30));

        var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN")
            ?? Environment.GetEnvironmentVariable("GH_TOKEN");
        if (!string.IsNullOrWhiteSpace(token))
        {
            client.Credentials = new Credentials(token);
        }

        return client;
    }

    private static async Task<GitHubRepositoryStats?> FetchRepositoryAsync(
        GitHubClient client,
        string owner,
        string repo,
        GitHubRepositoryStats? existing)
    {
        Repository repository;
        try
        {
            repository = await client.Repository.Get(owner, repo);
        }
        catch (NotFoundException)
        {
            Log.Warning("GitHub repository {Owner}/{Repo} was not found", owner, repo);
            return null;
        }
        catch (ApiException ex)
        {
            Log.Warning(
                "GitHub API returned {StatusCode} for {Owner}/{Repo}",
                (int)ex.StatusCode,
                owner,
                repo);
            return null;
        }

        var stats = new GitHubRepositoryStats
        {
            Commits = existing?.Commits,
            StartedOn = FormatDate(repository.CreatedAt),
            LastPushedOn = repository.PushedAt is { } pushedAt ? FormatDate(pushedAt) : null,
            Language = repository.Language
        };

        try
        {
            stats.Commits = await ReadCommitCountAsync(client, owner, repo);
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            // GitHub returns 409 for repositories without commits.
            stats.Commits = 0;
        }
        catch (ApiException ex)
        {
            Log.Warning(
                "GitHub API returned {StatusCode} for commits in {Owner}/{Repo}",
                (int)ex.StatusCode,
                owner,
                repo);
        }

        return stats;
    }

    private static async Task<int> ReadCommitCountAsync(GitHubClient client, string owner, string repo)
    {
        var commitsUri = new Uri(
            client.Connection.BaseAddress,
            $"repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/commits");
        var parameters = new Dictionary<string, string> { ["per_page"] = "1" };
        var response = await client.Connection.Get<IReadOnlyList<GitHubCommit>>(commitsUri, parameters);

        var link = response.HttpResponse.Headers
            .FirstOrDefault(header => header.Key.Equals("Link", StringComparison.OrdinalIgnoreCase))
            .Value;
        if (!string.IsNullOrEmpty(link))
        {
            var match = LastPageRegex().Match(link);
            if (match.Success && int.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out var lastPage))
            {
                return lastPage;
            }
        }

        return response.Body.Count;
    }

    private static string FormatDate(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"<[^>]*[?&]page=(\d+)[^>]*>;\s*rel=""last""")]
    private static partial Regex LastPageRegex();
}

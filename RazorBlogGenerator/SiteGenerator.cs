using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Text;
using System.Xml.Linq;
using AngleSharp.Html;
using AngleSharp.Html.Parser;
using Markdig;
using ImageMagick;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;
using PeachPDF;
using RazorBlogGenerator.MarkdownExtensions;
using RazorBlogGenerator.Models;
using RazorBlogGenerator.Models.CV;
using RazorLight;
using Serilog;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;
using static System.Text.RegularExpressions.Regex;

namespace RazorBlogGenerator;

public static partial class SiteGenerator
{
    private static readonly Dictionary<string, Type> ModelRegistry = BuildModelRegistry();

    private static Dictionary<string, Type> BuildModelRegistry()
    {
        return typeof(ContentPage).Assembly
            .GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ContentPage)) && !t.IsAbstract)
            .ToDictionary(t => t.Name, t => t);
    }

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    private static readonly string[] YamlExtensions = [".yaml", ".yml"];
    private static readonly string[] ContentExtensions = [".md", ".markdown"];
    private static readonly string[] SiteConfigNames = ["site.yaml", "site.yml"];

    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Use(new ImgFluidExtension())
        .Build();

    private static readonly ConcurrentDictionary<string, Lazy<RazorLightEngine>> EngineCache = new();

    private static RazorLightEngine GetEngine(string templatesDir)
    {
        return EngineCache.GetOrAdd(templatesDir, dir => new Lazy<RazorLightEngine>(() =>
            new RazorLightEngineBuilder()
                .UseFileSystemProject(dir)
                .UseMemoryCachingProvider()
                .Build())).Value;
    }

    public static async Task GenerateAsync(
        string dataDir,
        string templatesDir,
        string distDir)
    {
        var engine = GetEngine(templatesDir);
        var githubStatsPath = Path.Combine(dataDir, "projects", GitHubStatsStore.FileName);
        await GitHubStatsStore.EnsureFreshAsync(dataDir, githubStatsPath);
        var githubStats = GitHubStatsStore.Load(githubStatsPath);

        if (Directory.Exists(distDir))
        {
            Directory.Delete(distDir, true);
        }

        Directory.CreateDirectory(distDir);

        var siteConfigPath = SiteConfigNames
            .Select(n => Path.Combine(dataDir, n))
            .FirstOrDefault(File.Exists);
        var siteConfig = siteConfigPath is not null
            ? Deserializer.Deserialize<SiteConfig>(await File.ReadAllTextAsync(siteConfigPath))
            : new SiteConfig();

        var pages = Directory.GetFiles(dataDir, "*.*", SearchOption.AllDirectories)
            .Where(f => YamlExtensions.Any(ext => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))
            .Select(yamlFile => new { yamlFile, fileName = Path.GetFileName(yamlFile) })
            .Where(tuple => !SiteConfigNames.Any(n => tuple.fileName.Equals(n, StringComparison.OrdinalIgnoreCase)))
            .Select(tuple => LoadPage(tuple.yamlFile, dataDir, MarkdownPipeline))
            .Where(x => x is not null)
            .Cast<ContentPage>()
            .ToList();

        // Render all pages, then write in parallel
        var renderTasks = pages.Select(async page =>
        {
            var context = new RenderContext
            {
                Page = page,
                AllPages = pages,
                Site = siteConfig,
                GitHubStats = githubStats
            };
            var bodyHtml = await engine.CompileRenderAsync(page.Template, context);

            var layoutContext = new RenderContext
            {
                Page = page,
                AllPages = pages,
                Site = siteConfig,
                GitHubStats = githubStats,
                BodyHtml = bodyHtml
            };
            var fullHtml = await engine.CompileRenderAsync("Layout.cshtml", layoutContext);

            var outputPath = page.Route.Trim('/') is ""
                ? Path.Combine(distDir, "index.html")
                : Path.Combine(distDir, page.Route.Trim('/'), "index.html");

            return (outputPath, fullHtml);
        });

        var rendered = await Task.WhenAll(renderTasks);

        var writeTasks = rendered.Select(async r =>
        {
            var dir = Path.GetDirectoryName(r.outputPath)!;
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(r.outputPath, await FormatHtmlAsync(r.fullHtml));
        });

        await Task.WhenAll(writeTasks);

        var pdfTasks = pages
            .Where(page => page.Pdf is not null)
            .Select(async page =>
            {
                var pdf = page.Pdf!;
                if (Path.GetFileName(pdf.Output) != pdf.Output)
                {
                    throw new InvalidOperationException($"PDF output must be a file name: {pdf.Output}");
                }

                var context = new RenderContext
                {
                    Page = page,
                    AllPages = pages,
                    Site = siteConfig,
                    GitHubStats = githubStats,
                    IsPdf = true
                };
                var bodyHtml = await engine.CompileRenderAsync(page.Template, context);
                var layoutContext = new RenderContext
                {
                    Page = page,
                    AllPages = pages,
                    Site = siteConfig,
                    GitHubStats = githubStats,
                    BodyHtml = bodyHtml,
                    IsPdf = true
                };
                var html = await engine.CompileRenderAsync("Layout.cshtml", layoutContext);
                var config = new PdfGenerateConfig
                {
                    PageSize = PageSize.Letter,
                    PageOrientation = PageOrientation.Portrait,
                    EnableTaggedPdf = true,
                    AllowLocalFileAccess = false,
                    DefaultLanguage = "en-US",
                    EnableXmpMetadata = true,
                    Metadata = CreatePdfMetadata(page, siteConfig)
                };

                if (page is ResumeModel resume)
                {
                    var json = JsonConvert.SerializeObject(new
                    {
                        resume.Name,
                        resume.Description,
                        resume.Tagline,
                        resume.Contact,
                        resume.Education,
                        resume.Skills,
                        resume.Experience,
                        resume.Honors,
                        resume.Activities,
                        resume.WorkAuthorization
                    }, new JsonSerializerSettings
                    {
                        Formatting = Formatting.Indented,
                        NullValueHandling = NullValueHandling.Ignore,
                        ContractResolver = new CamelCasePropertyNamesContractResolver(),
                        Converters = { new StringEnumConverter() }
                    });
                    config.Attachments.Add(new PdfAttachment
                    {
                        FileName = Path.GetFileNameWithoutExtension(pdf.Output) + ".json",
                        Data = Encoding.UTF8.GetBytes(json),
                        MimeType = "application/json",
                        Description = "Machine-readable CV data"
                    });
                }

                var generator = new PdfGenerator();
                foreach (var fontFile in pdf.FontFiles)
                {
                    await using var fontStream = File.OpenRead(ResolvePageAssetPath(dataDir, page, fontFile));
                    await generator.AddFontFromStream(fontStream);
                }

                var document = await generator.GeneratePdf(html, config);
                var outputDir = Path.Combine(distDir, page.Route.Trim('/'));
                Directory.CreateDirectory(outputDir);
                await using var stream = File.Create(Path.Combine(outputDir, pdf.Output));
                document.Save(stream);

                Log.Information("Generated PDF {Output} for {Route}", pdf.Output, page.Route);
            });

        await Task.WhenAll(pdfTasks);

        CopyColocatedAssets(dataDir, distDir);
        SocialImageGenerator.Generate(dataDir, distDir, siteConfig, pages);
        await WriteDiscoveryFilesAsync(distDir, pages, siteConfig);

        Log.Information("Generated {Count} pages to {DistDir}", pages.Count, distDir);
    }

    private static async Task WriteDiscoveryFilesAsync(
        string distDir,
        IReadOnlyList<ContentPage> pages,
        SiteConfig siteConfig)
    {
        XNamespace sitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var visiblePages = pages
            .Where(page => page switch
            {
                PostModel post => !post.Hidden,
                IndexModel index => !index.Hidden,
                _ => true
            })
            .OrderBy(page => page.Route, StringComparer.Ordinal)
            .ToList();

        var sitemap = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                sitemapNamespace + "urlset",
                visiblePages.Select(page =>
                {
                    var url = new Uri(new Uri(siteConfig.SiteUrl, UriKind.Absolute), page.Route).AbsoluteUri;
                    var element = new XElement(
                        sitemapNamespace + "url",
                        new XElement(sitemapNamespace + "loc", url));

                    if (page is PostModel post &&
                        DateTime.TryParse(post.PublishedOn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var published))
                    {
                        element.Add(new XElement(
                            sitemapNamespace + "lastmod",
                            published.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                    }

                    return element;
                })));

        await File.WriteAllTextAsync(
            Path.Combine(distDir, "sitemap.xml"),
            sitemap.ToString(SaveOptions.DisableFormatting),
            new UTF8Encoding(false));

        var posts = pages
            .OfType<PostModel>()
            .Where(post => !post.Hidden)
            .OrderByDescending(post => post.PublishedOn, StringComparer.Ordinal)
            .ToList();

        var rss = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                "rss",
                new XAttribute("version", "2.0"),
                new XAttribute(XNamespace.Xmlns + "atom", "http://www.w3.org/2005/Atom"),
                new XElement(
                    "channel",
                    new XElement("title", siteConfig.SiteName),
                    new XElement("link", siteConfig.SiteUrl),
                    new XElement("description", "Posts from " + siteConfig.SiteName),
                    new XElement("language", "en-us"),
                    new XElement(
                        XNamespace.Get("http://www.w3.org/2005/Atom") + "link",
                        new XAttribute("href", siteConfig.SiteUrl.TrimEnd('/') + "/feed.xml"),
                        new XAttribute("rel", "self"),
                        new XAttribute("type", "application/rss+xml")),
                    posts.Select(post =>
                    {
                        var postUrl = new Uri(new Uri(siteConfig.SiteUrl, UriKind.Absolute), post.Route).AbsoluteUri;
                        var item = new XElement(
                            "item",
                            new XElement("title", post.Title),
                            new XElement("link", postUrl),
                            new XElement("guid", new XAttribute("isPermaLink", "true"), postUrl),
                            new XElement("description", post.Excerpt));

                        if (DateTime.TryParse(post.PublishedOn, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var published))
                        {
                            item.Add(new XElement("pubDate", published.ToUniversalTime().ToString("R", CultureInfo.InvariantCulture)));
                        }

                        foreach (var tag in post.Tags)
                        {
                            item.Add(new XElement("category", tag));
                        }

                        return item;
                    }))));

        var rssXml = rss.ToString(SaveOptions.DisableFormatting);
        await File.WriteAllTextAsync(
            Path.Combine(distDir, "feed.xml"),
            rssXml,
            new UTF8Encoding(false));
        await File.WriteAllTextAsync(
            Path.Combine(distDir, "rss.xml"),
            rssXml,
            new UTF8Encoding(false));
    }

    private static PdfDocumentMetadata CreatePdfMetadata(ContentPage page, SiteConfig siteConfig)
    {
        var metadata = new PdfDocumentMetadata
        {
            Title = page.Title,
            Author = siteConfig.FooterText,
            Creator = "RazorBlogGenerator",
            CreationDate = DateTimeOffset.UtcNow
        };

        if (page is ResumeModel resume)
        {
            metadata.Author = resume.Name;
            metadata.Subject = resume.Description;
            metadata.Keywords = BuildResumeKeywords(resume);
        }

        return metadata;
    }

    private static string BuildResumeKeywords(ResumeModel resume)
    {
        var terms = new List<string> { "CV", "Resume", resume.Name };
        terms.AddRange(resume.Tagline.Split('·', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        terms.AddRange(resume.Skills
            .SelectMany(skill => skill.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(value => value.StartsWith("and ", StringComparison.OrdinalIgnoreCase) ? value[4..] : value)
            .Select(value => value.TrimEnd('.'))
            .Where(value => value.Length > 0));
        return string.Join(", ", terms.Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static string ResolvePageAssetPath(string dataDir, ContentPage page, string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
        {
            throw new InvalidOperationException($"PDF asset path must be relative: {relativePath}");
        }

        var pageDir = Path.GetFullPath(Path.Combine(
            dataDir,
            page.Route.Trim('/').Replace('/', Path.DirectorySeparatorChar)));
        var fullPath = Path.GetFullPath(Path.Combine(pageDir, relativePath));
        var pageDirPrefix = pageDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fontsDirPrefix = Path.GetFullPath(Path.Combine(dataDir, "fonts"))
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (!fullPath.StartsWith(pageDirPrefix, comparison) && !fullPath.StartsWith(fontsDirPrefix, comparison))
        {
            throw new InvalidOperationException($"PDF asset path must stay within the page or shared fonts directory: {relativePath}");
        }

        return fullPath;
    }

    // Extracts <pre> blocks from HTML into a list and replaces them with
    // placeholder <div>s so AngleSharp's PrettyMarkupFormatter won't touch them.
    internal static (string Html, List<string> PreBlocks) ExtractPreBlocks(string html)
    {
        var preBlocks = new List<string>();
        var htmlWithPlaceholders = ExtractPreTagRegex().Replace(html, m =>
            {
                preBlocks.Add(m.Value);
                return $"<div data-pre-block=\"{preBlocks.Count - 1}\"></div>";
            });
        return (htmlWithPlaceholders, preBlocks);
    }

    // Restores <pre> blocks that were extracted by ExtractPreBlocks.
    internal static string RestorePreBlocks(string html, List<string> preBlocks) =>
        RestorePreTagRegex().Replace(html, m => preBlocks[int.Parse(m.Groups[1].Value)]);

    private static async Task<string> FormatHtmlAsync(string html)
    {
        var (htmlNoPre, preBlocks) = ExtractPreBlocks(html);

        var parser = new HtmlParser();
        var document = await parser.ParseDocumentAsync(htmlNoPre);
        await using var writer = new StringWriter();
        document.ToHtml(writer, new PrettyMarkupFormatter());

        return RestorePreBlocks(writer.ToString(), preBlocks);
    }

    private static ContentPage? LoadPage(string filePath, string dataDir, MarkdownPipeline markdownPipeline)
    {
        var yaml = File.ReadAllText(filePath);

        var meta = Deserializer.Deserialize<ContentPage>(yaml);

        if (string.IsNullOrWhiteSpace(meta.Model) || string.IsNullOrWhiteSpace(meta.Template))
        {
            Log.Warning("Skipping {FilePath}: missing 'model' or 'template'", filePath);
            return null;
        }

        if (!ModelRegistry.TryGetValue(meta.Model, out var modelType))
        {
            Log.Warning("Skipping {FilePath}: unknown model '{Model}'", filePath, meta.Model);
            return null;
        }

        var page = (ContentPage)Deserializer.Deserialize(yaml, modelType)!;
        page.Route = DeriveRoute(filePath, dataDir);

        if (page is PostModel post)
        {
            var contentDir = Path.GetDirectoryName(filePath)!;
            var mdFile = ContentExtensions
                .Select(ext => Path.Combine(contentDir, "content" + ext))
                .FirstOrDefault(File.Exists)
                ?? ContentExtensions
                    .Select(ext => Path.ChangeExtension(filePath, ext))
                    .FirstOrDefault(File.Exists);

            if (mdFile != null)
            {
                var markdown = File.ReadAllText(mdFile);
                var pipeline = page.Vars.Count > 0
                    ? new MarkdownPipelineBuilder()
                        .UseAdvancedExtensions()
                        .Use(new ImgFluidExtension())
                        .Use(new VarsExtension(page.Vars))
                        .Build()
                    : markdownPipeline;
                post.RenderedHtml = Markdown.ToHtml(markdown, pipeline);
            }
        }

        return page;
    }

    private static string DeriveRoute(string filePath, string dataDir)
    {
        var dir = Path.GetDirectoryName(filePath)!;
        var relative = Path.GetRelativePath(dataDir, dir).Replace('\\', '/').ToLowerInvariant();
        return relative == "." ? "/" : "/" + relative + "/";
    }

    private static void CopyColocatedAssets(string dataDir, string distDir)
    {
        foreach (var file in Directory.GetFiles(dataDir, "*", SearchOption.AllDirectories))
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (YamlExtensions.Contains(ext) || ContentExtensions.Contains(ext) ||
                Path.GetFileName(file).Equals(GitHubStatsStore.FileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var relative = Path.GetRelativePath(dataDir, file).Replace('\\', '/').ToLowerInvariant();
            var dest = Path.Combine(distDir, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            var formatInfo = MagickFormatInfo.Create(file);
            // A codec module can also handle formats that are not interchangeable.
            if (formatInfo is not null
                && formatInfo.ModuleFormat is MagickFormat.Jpeg or MagickFormat.Png
                && !string.IsNullOrEmpty(formatInfo.MimeType)
                && formatInfo.MimeType == MagickFormatInfo.Create(formatInfo.ModuleFormat)?.MimeType)
            {
                OptimizeImage(file, dest, formatInfo.ModuleFormat);
            }
            else
            {
                File.Copy(file, dest, overwrite: true);
            }
        }
    }

    private static void OptimizeImage(string source, string destination, MagickFormat format)
    {
        using var images = new MagickImageCollection(source);
        // The PNG decoder reads only the default frame; acTL identifies animated PNGs.
        if (images.Count != 1 || (format == MagickFormat.Png && images[0].GetAttribute("png:acTL") is not null))
        {
            Log.Information("Copying animated image without optimization: {Path}", source);
            File.Copy(source, destination, overwrite: true);
            return;
        }

        var image = images[0];
        if (format == MagickFormat.Png)
        {
            image.Settings.SetDefine(MagickFormat.Png, "compression-level", "9");
        }
        else
        {
            image.Quality = 85;
        }

        using var optimized = new MemoryStream();
        image.Write(optimized, format);
        if (optimized.Length < new FileInfo(source).Length)
        {
            File.WriteAllBytes(destination, optimized.ToArray());
        }
        else
        {
            File.Copy(source, destination, overwrite: true);
        }
    }

    [GeneratedRegex("""<div data-pre-block="(\d+)"></div>""")]
    private static partial Regex RestorePreTagRegex();
    
    [GeneratedRegex(@"<pre\b[^>]*>.*?</pre>", RegexOptions.IgnoreCase | RegexOptions.Singleline, "en-US")]
    private static partial Regex ExtractPreTagRegex();
}

using Microsoft.Extensions.FileProviders;
using Newtonsoft.Json;
using Serilog;

namespace RazorBlogGenerator;

public static class StaticServer
{
    public static async Task RunAsync(string distDir, int port)
    {
        var fullPath = Path.GetFullPath(distDir);
        if (!Directory.Exists(fullPath) || !Directory.EnumerateFiles(fullPath, "*", SearchOption.AllDirectories).Any())
        {
            Log.Error("Directory not found or empty: {Path}", fullPath);
            Environment.ExitCode = 1;
            return;
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();

        var app = builder.Build();

        var healthResponse = JsonConvert.SerializeObject(new { status = "healthy" });
        app.MapGet("/health", () => Results.Content(healthResponse, "application/json; charset=utf-8"));
        ConfigureStaticServing(app, fullPath);

        Log.Information("Serving {Path} at http://localhost:{Port}", fullPath, port);
        await app.RunAsync($"http://0.0.0.0:{port}");
    }

    public static void ConfigureStaticServing(WebApplication app, string fullPath, bool cacheFiles = true)
    {
        var fileProvider = new PhysicalFileProvider(fullPath);

        // Lowercase all paths + rewrite directory requests to index.html
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? "/";
            var lower = path.ToLowerInvariant();
            if (path != lower)
            {
                context.Request.Path = lower;
                path = lower;
            }

            if (!path.EndsWith('/') && !Path.HasExtension(path))
            {
                var candidate = path + "/index.html";
                if (fileProvider.GetFileInfo(candidate.TrimStart('/')).Exists)
                {
                    context.Response.Redirect(path + "/", permanent: false);
                    return;
                }
            }

            if (path.EndsWith('/'))
            {
                var indexPath = path + "index.html";
                if (fileProvider.GetFileInfo(indexPath.TrimStart('/')).Exists)
                {
                    context.Request.Path = indexPath;
                }
            }

            await next();
        });

        app.UseRouting();
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = fileProvider,
            ServeUnknownFileTypes = true,
            OnPrepareResponse = context =>
                context.Context.Response.Headers.CacheControl = cacheFiles ? "public, max-age=86400" : "no-store"
        });

        app.MapFallback(async context =>
        {
            context.Response.StatusCode = 404;
            context.Response.ContentType = "text/plain";
            await context.Response.WriteAsync($"404 - Not Found: {context.Request.Path}");
        });
    }
}

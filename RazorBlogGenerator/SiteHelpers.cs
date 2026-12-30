using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace RazorBlogGenerator;

public static partial class SiteHelpers
{
    public static string FormatDate(string date) =>
        DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
            : date;

    public static int ReadTimeMinutes(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return 1;
        }

        var plain = WebUtility.HtmlDecode(TagRegex().Replace(html, " "));
        var words = plain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return Math.Max(1, (int)Math.Ceiling(words / 200.0));
    }

    public static string TagHref(string basePath, string tag) =>
        $"{basePath}?tag={Uri.EscapeDataString(tag)}";

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();
}

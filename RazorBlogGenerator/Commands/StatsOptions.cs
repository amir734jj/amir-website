using CommandLine;

namespace RazorBlogGenerator.Commands;

[Verb("stats", HelpText = "Fetch GitHub repository stats (commit count, start date) for the projects page.")]
public class StatsOptions
{
    [Option('o', "output", HelpText = "Output path for the stats cache file.")]
    public string? Output { get; set; }
}

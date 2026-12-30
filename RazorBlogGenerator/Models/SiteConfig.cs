using RazorBlogGenerator.Models.Attributes;

namespace RazorBlogGenerator.Models;

[ContentSchema]
public class SiteConfig
{
    public string SiteName { get; set; } = string.Empty;
    public string SiteUrl { get; set; } = string.Empty;
    public string FooterText { get; set; } = string.Empty;
    public string DefaultOgImage { get; set; } = SocialImageGenerator.ImagePath;
    public List<NavLink> Navbar { get; set; } = [];
    public List<NavLink> Social { get; set; } = [];
}
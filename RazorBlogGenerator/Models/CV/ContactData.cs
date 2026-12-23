namespace RazorBlogGenerator.Models.CV;

public class ContactData
{
    public AddressData? Address { get; set; }
    public string Email { get; set; } = null!;
    public string GithubLabel { get; set; } = null!;
    public string GithubUrl { get; set; } = null!;
    public string LinkedinLabel { get; set; } = null!;
    public string LinkedinUrl { get; set; } = null!;
    public string? Phone { get; set; }
    public string? PhoneRegion { get; set; }
}
using System.ComponentModel.DataAnnotations;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace RazorBlogGenerator.Models.CV;

[JsonConverter(typeof(StringEnumConverter))]
public enum EmploymentStatus
{
    Current,
    Former
}

public class ExperienceData
{
    public string Company { get; set; } = null!;
    public string Location { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Period { get; set; } = null!;
    [Required]
    public EmploymentStatus? Status { get; set; }
    public bool PageBreakBefore { get; set; }
    public List<RoleData> Roles { get; set; } = [];
}
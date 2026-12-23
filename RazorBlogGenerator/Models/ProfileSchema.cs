using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using RazorBlogGenerator.Models.CV;

namespace RazorBlogGenerator.Models;

[JsonConverter(typeof(StringEnumConverter))]
public enum ProfileSchemaType
{
    ProfilePage,
    Person,
    CollegeOrUniversity,
    Organization
}

public sealed record ProfileSchema(
    [property: JsonProperty("@context")] string Context,
    [property: JsonProperty("@type")] ProfileSchemaType Type,
    [property: JsonProperty("url")] string Url,
    [property: JsonProperty("mainEntity")] ProfilePerson MainEntity);

public sealed record ProfilePerson(
    [property: JsonProperty("@type")] ProfileSchemaType Type,
    [property: JsonProperty("name")] string Name,
    [property: JsonProperty("sameAs")] string[] SameAs,
    [property: JsonProperty("alumniOf")] ProfileOrganization[] AlumniOf,
    [property: JsonProperty("jobTitle", NullValueHandling = NullValueHandling.Ignore)] string? JobTitle,
    [property: JsonProperty("worksFor", NullValueHandling = NullValueHandling.Ignore)] ProfileOrganization? WorksFor);

public sealed record ProfileOrganization(
    [property: JsonProperty("@type")] ProfileSchemaType Type,
    [property: JsonProperty("name")] string Name);

public static class ProfileSchemaService
{
    private static readonly JsonSerializerSettings Settings = new()
    {
        StringEscapeHandling = StringEscapeHandling.EscapeHtml
    };

    public static string Serialize(ResumeModel cv, string siteUrl)
    {
        var pageUrl = string.IsNullOrWhiteSpace(siteUrl)
            ? cv.Route
            : new Uri(new Uri(siteUrl, UriKind.Absolute), cv.Route).AbsoluteUri;
        if (cv.Experience.Any(e => e.Status is null || !Enum.IsDefined(e.Status.Value)))
        {
            throw new InvalidOperationException("Each CV experience entry must specify a valid employment status.");
        }

        var currentJob = cv.Experience.FirstOrDefault(e => e.Status == EmploymentStatus.Current);
        var person = new ProfilePerson(
            ProfileSchemaType.Person,
            cv.Name,
            [cv.Contact.GithubUrl, cv.Contact.LinkedinUrl],
            cv.Education.Select(e => e.School).Distinct().Select(s => new ProfileOrganization(ProfileSchemaType.CollegeOrUniversity, s)).ToArray(),
            currentJob?.Title,
            currentJob is null ? null : new ProfileOrganization(ProfileSchemaType.Organization, currentJob.Company));
        var profile = new ProfileSchema("https://schema.org", ProfileSchemaType.ProfilePage, pageUrl, person);
        return JsonConvert.SerializeObject(profile, Settings);
    }
}

using AddressFormatter.Core.Configuration;
using System.ComponentModel.DataAnnotations;

namespace RazorBlogGenerator.Models.CV;

public class AddressData
{
    public string? HouseNumber { get; set; }
    public string? Road { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? Postcode { get; set; }
    [Required]
    public string CountryCode { get; set; } = null!;
}

public static class AddressFormatterService
{
    public static string[] FormatLines(AddressData address)
    {
        if (address is null || string.IsNullOrWhiteSpace(address.CountryCode))
        {
            throw new InvalidOperationException("The CV address must specify a country code.");
        }

        var lines = AddressFormatter.Core.AddressFormatter.FormatAddressLines(new Address
        {
            HouseNumber = address.HouseNumber,
            Road = address.Road,
            City = address.City,
            State = address.State,
            Postcode = address.Postcode,
            CountryCode = address.CountryCode
        });
        if (lines.Length == 0)
        {
            throw new InvalidOperationException("The CV address must contain address details.");
        }

        return lines;
    }
}

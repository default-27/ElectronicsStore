using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Addresses;
using OnlineShop.Modules.Accounts.Domain.Common;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.UnitTests;

public sealed class ValueObjectTests
{
    [Fact] // FR-AUTH-002, FR-AUTH-003 (canonical form used for uniqueness)
    public void Email_is_trimmed_and_normalized_to_lower_case()
    {
        var email = EmailAddress.Create("  Jane.Doe@Example.COM ");

        Assert.Equal("Jane.Doe@Example.COM", email.Value);
        Assert.Equal("jane.doe@example.com", email.Normalized);
    }

    [Theory] // FR-AUTH-002 mandatory, valid email
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("two@@example.com")]
    [InlineData("user@nodot")]
    [InlineData("user name@example.com")]
    [InlineData("user@example.com.")]
    public void Invalid_emails_are_rejected(string? input)
    {
        var exception = Assert.Throws<DomainException>(() => EmailAddress.Create(input));
        Assert.Equal("email", exception.Field);
    }

    [Fact]
    public void Email_longer_than_320_characters_is_rejected()
    {
        var input = new string('a', 310) + "@example.com";
        Assert.Equal("email_too_long", Assert.Throws<DomainException>(() => EmailAddress.Create(input)).Code);
    }

    [Theory] // FR-PHONE-004, FR-PHONE-005
    [InlineData("+1 (415) 555-2671", "+14155552671")]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    [InlineData(" +962.79.123.4567 ", "+962791234567")]
    [InlineData("+123456789012345", "+123456789012345")]
    public void Phone_numbers_are_normalized_to_E164(string input, string expected) =>
        Assert.Equal(expected, PhoneNumber.Create(input).E164);

    [Theory]
    [InlineData("4155552671")]          // missing +
    [InlineData("+0123456789")]         // leading zero country code
    [InlineData("+1234567")]            // too short
    [InlineData("+1234567890123456")]   // too long
    [InlineData("+1415abc2671")]        // letters
    [InlineData("")]
    public void Invalid_phone_numbers_are_rejected(string input) =>
        Assert.Throws<DomainException>(() => PhoneNumber.Create(input));

    [Fact] // FR-AUTH-002A
    public void First_and_last_name_are_required()
    {
        Assert.Equal("firstName_required", Assert.Throws<DomainException>(() => PersonName.Create(" ", "Doe")).Code);
        Assert.Equal("lastName_required", Assert.Throws<DomainException>(() => PersonName.Create("Jane", null)).Code);
        Assert.Equal("Jane", PersonName.Create(" Jane ", "Doe").FirstName);
    }

    [Fact] // FR-ADDR-001 validation
    public void Address_requires_recipient_line1_city_and_a_two_letter_country()
    {
        var address = AddressDetails.Create(" Home ", "Jane Doe", "+1 415 555 2671", "1 Main St", null, "Springfield", null, "12345", "us");
        Assert.Equal("US", address.CountryCode);
        Assert.Equal("+14155552671", address.ContactPhoneE164);
        Assert.Equal("Home", address.Label);

        Assert.Equal("country_code_invalid", Assert.Throws<DomainException>(() =>
            AddressDetails.Create(null, "Jane", null, "1 Main St", null, "City", null, null, "USA")).Code);
        Assert.Equal("recipientName_required", Assert.Throws<DomainException>(() =>
            AddressDetails.Create(null, " ", null, "1 Main St", null, "City", null, null, "US")).Code);
        Assert.Equal("city_required", Assert.Throws<DomainException>(() =>
            AddressDetails.Create(null, "Jane", null, "1 Main St", null, null, null, null, "US")).Code);
    }

    [Theory]
    [InlineData(null, null, 1, 20)]
    [InlineData(0, 0, 1, 20)]
    [InlineData(3, 10, 3, 10)]
    [InlineData(2, 500, 2, 50)]
    public void Page_requests_default_to_20_and_cap_at_50(int? page, int? size, int expectedPage, int expectedSize)
    {
        var request = new PageRequest(page, size);
        Assert.Equal(expectedPage, request.Page);
        Assert.Equal(expectedSize, request.PageSize);
    }

    [Theory]
    [InlineData(null, "password_required")]
    [InlineData("short", "password_length")]
    public void Password_policy_rejects_missing_or_short_passwords(string? password, string code) =>
        Assert.Equal(code, PasswordPolicy.Validate(password, 8)!.Code);
}

using System.Net;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;
using OnlineShop.Modules.Accounts.Contracts;
using OnlineShop.Modules.Accounts.IntegrationTests.Infrastructure;

namespace OnlineShop.Modules.Accounts.IntegrationTests;

public sealed class ProfileAndAddressTests(AccountsTestApp app)
{
    private static object Address(string line1, bool isDefault = false) => new
    {
        label = "Home",
        recipientName = "Jane Doe",
        contactPhone = "+1 415 555 2671",
        addressLine1 = line1,
        city = "Springfield",
        postalCode = "12345",
        countryCode = "us",
        isDefault,
    };

    [Fact] // FR-CUST-001, 002, 003
    public async Task Profile_can_be_viewed_and_updated_only_for_the_signed_in_user()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);

        using (var update = await account.Browser.PutAsync("/api/accounts/profile", new { firstName = " Janet ", lastName = "Smith" }))
        {
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        }

        using var profile = await account.Browser.GetAsync("/api/accounts/profile");
        using var json = await Browser.ReadJsonAsync(profile);
        Assert.Equal(account.UserId, json.RootElement.GetProperty("userId").GetGuid());
        Assert.Equal("Janet", json.RootElement.GetProperty("firstName").GetString());

        using var invalid = await account.Browser.PutAsync("/api/accounts/profile", new { firstName = "", lastName = "Smith" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact] // FR-PHONE-001..006, 010, 011, 012, FR-AUTH-002B
    public async Task Phone_is_normalized_unique_and_rate_limited()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);
        var other = await Flows.CreateSignedInAccountAsync(app);
        var phone = $"+1 (415) 555-{Random.Shared.Next(1000, 9999)}";
        var normalized = new string(phone.Where(c => c == '+' || char.IsAsciiDigit(c)).ToArray());

        using (var set = await account.Browser.PutAsync("/api/accounts/profile/phone", new { phone }))
        {
            using var json = await Browser.ReadJsonAsync(set);
            Assert.Equal(normalized, json.RootElement.GetProperty("phone").GetString());
        }

        using (var taken = await other.Browser.PutAsync("/api/accounts/profile/phone", new { phone = normalized }))
        {
            Assert.Equal("phone_taken", await Browser.ProblemCodeAsync(taken));
        }

        using (var tooSoon = await account.Browser.PutAsync("/api/accounts/profile/phone", new { phone = "+442079460958" }))
        {
            Assert.Equal("phone_change_cooldown", await Browser.ProblemCodeAsync(tooSoon));
        }

        using (var invalid = await other.Browser.PutAsync("/api/accounts/profile/phone", new { phone = "0791234567" }))
        {
            Assert.Equal("phone_invalid", await Browser.ProblemCodeAsync(invalid));
        }

        using (var remove = await account.Browser.DeleteAsync("/api/accounts/profile/phone"))
        {
            Assert.Equal(HttpStatusCode.OK, remove.StatusCode);
        }

        Assert.Null(await app.Database.ScalarAsync<string>("SELECT phone_e164 FROM accounts.users WHERE id = $1", account.UserId));

        using var registerWithPhone = app.NewBrowser();
        using var duplicate = await Flows.RegisterAsync(registerWithPhone, Flows.NewEmail(), phone: phone);
        Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode); // freed after removal
    }

    [Fact] // FR-ADDR-001..004
    public async Task Addresses_support_crud_and_a_single_default()
    {
        var account = await Flows.CreateSignedInAccountAsync(app);

        using var first = await account.Browser.PostAsync("/api/accounts/addresses", Address("1 First St"));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        using var firstJson = await Browser.ReadJsonAsync(first);
        Assert.True(firstJson.RootElement.GetProperty("isDefault").GetBoolean()); // first address becomes the default
        Assert.Equal("US", firstJson.RootElement.GetProperty("countryCode").GetString());
        var firstId = firstJson.RootElement.GetProperty("addressId").GetGuid();

        using var second = await account.Browser.PostAsync("/api/accounts/addresses", Address("2 Second St", isDefault: true));
        using var secondJson = await Browser.ReadJsonAsync(second);
        var secondId = secondJson.RootElement.GetProperty("addressId").GetGuid();

        Assert.Equal(1L, await app.Database.ScalarAsync<long>("SELECT count(*) FROM accounts.user_addresses WHERE user_id = $1 AND is_default", account.UserId));

        using (var makeDefault = await account.Browser.PostAsync($"/api/accounts/addresses/{firstId}/default"))
        {
            Assert.Equal(HttpStatusCode.OK, makeDefault.StatusCode);
        }

        Assert.True(await app.Database.ScalarAsync<bool>("SELECT is_default FROM accounts.user_addresses WHERE id = $1", firstId));

        using (var update = await account.Browser.PutAsync($"/api/accounts/addresses/{secondId}", Address("22 Second St")))
        {
            using var json = await Browser.ReadJsonAsync(update);
            Assert.Equal("22 Second St", json.RootElement.GetProperty("addressLine1").GetString());
        }

        using (var delete = await account.Browser.DeleteAsync($"/api/accounts/addresses/{secondId}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        }

        using var list = await account.Browser.GetAsync("/api/accounts/addresses");
        using var listJson = await Browser.ReadJsonAsync(list);
        Assert.Equal(1, listJson.RootElement.GetProperty("totalCount").GetInt32());

        using var invalid = await account.Browser.PostAsync("/api/accounts/addresses", new { recipientName = "X", addressLine1 = "Y", city = "Z", countryCode = "USA" });
        Assert.Equal("country_code_invalid", await Browser.ProblemCodeAsync(invalid));
    }

    [Fact] // FR-ADDR-005, FR-ADDR-006: ownership enforced over HTTP and through the public contract
    public async Task Another_users_address_is_never_accessible()
    {
        var owner = await Flows.CreateSignedInAccountAsync(app);
        var intruder = await Flows.CreateSignedInAccountAsync(app);
        using var created = await owner.Browser.PostAsync("/api/accounts/addresses", Address("9 Private Rd"));
        using var json = await Browser.ReadJsonAsync(created);
        var addressId = json.RootElement.GetProperty("addressId").GetGuid();

        using var get = await intruder.Browser.GetAsync($"/api/accounts/addresses/{addressId}");
        using var put = await intruder.Browser.PutAsync($"/api/accounts/addresses/{addressId}", Address("hijack"));
        using var delete = await intruder.Browser.DeleteAsync($"/api/accounts/addresses/{addressId}");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);

        using var scope = app.Factory.Services.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<IRequestClient<GetUserAddress>>();
        var mine = await client.GetResponse<UserAddressFound, UserAddressNotFound>(new GetUserAddress(owner.UserId, addressId), TestContext.Current.CancellationToken);
        var theirs = await client.GetResponse<UserAddressFound, UserAddressNotFound>(new GetUserAddress(intruder.UserId, addressId), TestContext.Current.CancellationToken);

        Assert.True(mine.Is(out Response<UserAddressFound>? found));
        Assert.Equal("9 Private Rd", found!.Message.Address.AddressLine1);
        Assert.True(theirs.Is(out Response<UserAddressNotFound>? _));
    }
}

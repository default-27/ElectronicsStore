using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Contracts;
using OnlineShop.Modules.Accounts.Domain.Addresses;

namespace OnlineShop.Modules.Accounts.Application.Addresses;

public sealed record AddressInput(
    string? Label,
    string? RecipientName,
    string? ContactPhone,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? Region,
    string? PostalCode,
    string? CountryCode,
    bool IsDefault);

public sealed record AddressView(
    Guid AddressId,
    string? Label,
    string RecipientName,
    string? ContactPhone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string? Region,
    string? PostalCode,
    string CountryCode,
    bool IsDefault,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Saved addresses (FR-ADDR-001..005). Every operation is scoped to the authenticated user: another
/// user's address is reported as not found. Default changes lock the user row so at most one default exists.
/// </summary>
public sealed class AddressService(
    IUserRepository users,
    IUserAddressRepository addresses,
    IAccountsUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<PagedResult<AddressView>> ListAsync(Guid userId, PageRequest page, CancellationToken cancellationToken)
    {
        var result = await addresses.ListAsync(userId, page, cancellationToken).ConfigureAwait(false);
        return new PagedResult<AddressView>(result.Items.Select(ToView).ToList(), result.Page, result.PageSize, result.TotalCount);
    }

    public async Task<Result<AddressView>> GetAsync(Guid userId, Guid addressId, CancellationToken cancellationToken)
    {
        var address = await addresses.GetAsync(userId, addressId, cancellationToken).ConfigureAwait(false);
        return address is null ? AccountsErrors.AddressNotFound : ToView(address);
    }

    public Task<Result<AddressView>> CreateAsync(Guid userId, AddressInput input, CancellationToken cancellationToken) =>
        UseCase.Run<AddressView>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var details = ToDetails(input);
            var now = clock.GetUtcNow();

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false) is not { IsActive: true })
            {
                return AccountsErrors.UserNotFound;
            }

            var makeDefault = input.IsDefault || !await addresses.AnyAsync(userId, cancellationToken).ConfigureAwait(false);
            var address = UserAddress.Create(Guid.CreateVersion7(now), userId, details, makeDefault, now);
            if (makeDefault)
            {
                await addresses.ClearDefaultAsync(userId, address.Id, cancellationToken).ConfigureAwait(false);
            }

            addresses.Add(address);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ToView(address);
        });

    public Task<Result<AddressView>> UpdateAsync(Guid userId, Guid addressId, AddressInput input, CancellationToken cancellationToken) =>
        UseCase.Run<AddressView>(async () =>
        {
            ArgumentNullException.ThrowIfNull(input);
            var details = ToDetails(input);
            var now = clock.GetUtcNow();

            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false) is not { IsActive: true })
            {
                return AccountsErrors.UserNotFound;
            }

            var address = await addresses.GetAsync(userId, addressId, cancellationToken).ConfigureAwait(false);
            if (address is null)
            {
                return AccountsErrors.AddressNotFound;
            }

            address.Update(details, now);
            if (input.IsDefault && !address.IsDefault)
            {
                await addresses.ClearDefaultAsync(userId, address.Id, cancellationToken).ConfigureAwait(false);
                address.MakeDefault(now);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ToView(address);
        });

    public Task<Result<AddressView>> SetDefaultAsync(Guid userId, Guid addressId, CancellationToken cancellationToken) =>
        UseCase.Run<AddressView>(async () =>
        {
            var now = clock.GetUtcNow();
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            if (await users.GetByIdForUpdateAsync(userId, cancellationToken).ConfigureAwait(false) is not { IsActive: true })
            {
                return AccountsErrors.UserNotFound;
            }

            var address = await addresses.GetAsync(userId, addressId, cancellationToken).ConfigureAwait(false);
            if (address is null)
            {
                return AccountsErrors.AddressNotFound;
            }

            await addresses.ClearDefaultAsync(userId, address.Id, cancellationToken).ConfigureAwait(false);
            address.MakeDefault(now);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return ToView(address);
        });

    /// <summary>Deletes a saved address. Orders already hold their own address snapshot (FR-ADDR-007).</summary>
    public Task<Result> DeleteAsync(Guid userId, Guid addressId, CancellationToken cancellationToken) =>
        UseCase.Run(async () =>
        {
            var address = await addresses.GetAsync(userId, addressId, cancellationToken).ConfigureAwait(false);
            if (address is null)
            {
                return AccountsErrors.AddressNotFound;
            }

            addresses.Remove(address);
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        });

    /// <summary>Ownership-checked snapshot for other modules (Checkout/Orders, FR-ADDR-005/006).</summary>
    public async Task<UserAddressSnapshot?> GetSnapshotAsync(Guid userId, Guid addressId, CancellationToken cancellationToken)
    {
        if (await users.GetByIdAsync(userId, cancellationToken).ConfigureAwait(false) is not { IsActive: true })
        {
            return null;
        }

        var a = await addresses.GetAsync(userId, addressId, cancellationToken).ConfigureAwait(false);
        return a is null
            ? null
            : new UserAddressSnapshot(a.Id, a.Label, a.RecipientName, a.ContactPhoneE164, a.AddressLine1, a.AddressLine2, a.City, a.Region, a.PostalCode, a.CountryCode);
    }

    private static AddressDetails ToDetails(AddressInput input) =>
        AddressDetails.Create(
            input.Label,
            input.RecipientName,
            input.ContactPhone,
            input.AddressLine1,
            input.AddressLine2,
            input.City,
            input.Region,
            input.PostalCode,
            input.CountryCode);

    private static AddressView ToView(UserAddress a) =>
        new(a.Id, a.Label, a.RecipientName, a.ContactPhoneE164, a.AddressLine1, a.AddressLine2, a.City, a.Region, a.PostalCode, a.CountryCode, a.IsDefault, a.CreatedAt, a.UpdatedAt);
}

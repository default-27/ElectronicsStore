using MassTransit;
using OnlineShop.Modules.Accounts.Application.Addresses;
using OnlineShop.Modules.Accounts.Contracts;

namespace OnlineShop.Modules.Accounts.Infrastructure.Messaging;

/// <summary>Answers <see cref="GetUserAddress"/> with an ownership-checked snapshot (read-only, no outbox needed).</summary>
public sealed class GetUserAddressConsumer(AddressService addresses) : IConsumer<GetUserAddress>
{
    public async Task Consume(ConsumeContext<GetUserAddress> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var request = context.Message;
        var snapshot = await addresses.GetSnapshotAsync(request.UserId, request.AddressId, context.CancellationToken).ConfigureAwait(false);
        if (snapshot is null)
        {
            await context.RespondAsync(new UserAddressNotFound(request.UserId, request.AddressId)).ConfigureAwait(false);
        }
        else
        {
            await context.RespondAsync(new UserAddressFound(request.UserId, snapshot)).ConfigureAwait(false);
        }
    }
}

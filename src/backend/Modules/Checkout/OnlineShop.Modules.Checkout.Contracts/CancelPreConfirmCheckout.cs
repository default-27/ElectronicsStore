namespace OnlineShop.Modules.Checkout.Contracts;

/// <summary>
/// Command: cancel the customer's pre-confirm Checkout (RESERVATION_PENDING or ACTIVE) and
/// release its reservation. Checkout applies the owner-device rule: with
/// <see cref="CheckoutCancellationScope.Device"/> it cancels only when
/// <see cref="RequestingSessionId"/> owns the checkout; with
/// <see cref="CheckoutCancellationScope.AllDevices"/> it cancels any pre-confirm checkout.
/// CONFIRMING/CONFIRMED checkouts and payment-protected stock are never released by this command.
/// </summary>
public sealed record CancelPreConfirmCheckout(
    Guid UserId,
    Guid? RequestingSessionId,
    CheckoutCancellationScope Scope,
    string Reason,
    DateTimeOffset RequestedAt);

public enum CheckoutCancellationScope
{
    Device = 1,
    AllDevices = 2,
}

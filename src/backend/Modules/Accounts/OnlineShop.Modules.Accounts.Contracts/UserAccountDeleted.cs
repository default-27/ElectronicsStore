namespace OnlineShop.Modules.Accounts.Contracts;

/// <summary>
/// Event: a customer account was deleted and anonymized. The UserId is retained; historical
/// orders keep referencing it. Payment-protected inventory must not be released because of this event.
/// </summary>
public sealed record UserAccountDeleted(Guid UserId, DateTimeOffset DeletedAt);

namespace OnlineShop.Modules.Accounts.Domain.Users;

/// <summary>Per-account failed-login limit: <see cref="MaxFailures"/> failures within <see cref="Window"/> block login until the window ends.</summary>
public sealed record FailedLoginPolicy(int MaxFailures, TimeSpan Window);

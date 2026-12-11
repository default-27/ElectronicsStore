using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OnlineShop.Modules.Accounts.Application;
using OnlineShop.Modules.Accounts.Application.Addresses;
using OnlineShop.Modules.Accounts.Application.Administration;
using OnlineShop.Modules.Accounts.Application.Authentication;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Application.Passwords;
using OnlineShop.Modules.Accounts.Application.Profile;
using OnlineShop.Modules.Accounts.Application.Registration;
using OnlineShop.Modules.Accounts.Application.Sessions;
using OnlineShop.Modules.Accounts.Presentation.Http;
using OnlineShop.Modules.Accounts.Presentation.Security;

namespace OnlineShop.Modules.Accounts.Presentation;

/// <summary>Accounts HTTP API under <c>/api/accounts</c>. Endpoints map HTTP to use cases only.</summary>
public static class AccountsEndpoints
{
    public static IEndpointRouteBuilder MapAccountsEndpoints(this IEndpointRouteBuilder api)
    {
        var accounts = api.MapGroup("/accounts").WithTags("Accounts").AddEndpointFilter<CsrfProtectionFilter>();

        MapAnonymous     (accounts);
        MapSession       (accounts.MapGroup(string.Empty).RequireAuthorization());
        MapProfile       (accounts.MapGroup(string.Empty).RequireAuthorization());
        MapAddresses     (accounts.MapGroup("/addresses").RequireAuthorization());
        MapAdministration(accounts.MapGroup("/admin/users/{userId:guid}").RequireAuthorization(AccountsAuthentication.AdminPolicy));

        return api;
    }

    private static void MapAnonymous(RouteGroupBuilder accounts)
    {
        accounts.MapGet("/csrf", (HttpContext http, IAntiforgery antiforgery) =>
            TypedResults.Ok(new CsrfTokenResponse(antiforgery.GetAndStoreTokens(http).RequestToken!)));

        accounts.MapPost("/register", async (RegisterRequest request, RegistrationService registration, CancellationToken ct) =>
            (
                await registration.RegisterAsync(
                    new RegisterCommand(request.Email, request.Password, request.FirstName, request.LastName, request.Phone), 
                    ct
                )
            )
            .ToHttp(user => TypedResults.Created("/api/accounts/profile", user)))
            .RequireRateLimiting(AccountsRateLimitPolicies.VerificationSend);

        accounts.MapPost("/verify-email", async (VerifyEmailRequest request, RegistrationService registration, CancellationToken ct) =>
            (await registration.VerifyEmailAsync(request.Email, request.Code, ct)).ToHttp(TypedResults.NoContent))
            .RequireRateLimiting(AccountsRateLimitPolicies.VerificationGuess);

        accounts.MapPost("/verification/resend", async (EmailRequest request, RegistrationService registration, CancellationToken ct) =>
            (await registration.ResendVerificationAsync(request.Email, ct)).ToHttp(() => TypedResults.Accepted((string?)null)))
            .RequireRateLimiting(AccountsRateLimitPolicies.VerificationSend);

        accounts.MapPost("/login", async (
                LoginRequest request,
                HttpContext http,
                AccountAuthenticationService authentication,
                IOptions<AccountsOptions> options,
                CancellationToken ct) =>
            {
                var result = await authentication.LoginAsync(
                    new LoginCommand(request.Email, request.Password, request.DeviceName, http.Request.Headers.UserAgent.ToString(), http.Connection.RemoteIpAddress),
                    ct);
                if (!result.IsSuccess)
                {
                    return result.Error!.ToProblem();
                }

                var session = result.Value;
                SetSessionCookie(http, session.Principal.SessionId, session.SessionSecret, session.SessionExpiresAt);
                return await SignInAsync(http, session.Principal, options.Value);
            })
            .RequireRateLimiting(AccountsRateLimitPolicies.Login);

        // The device-session cookie is SameSite=Strict and sent only to this path, so the
        // CSRF header is not required (the access credential may already have expired).
        accounts.MapPost("/refresh", async (
                HttpContext http,
                AccountAuthenticationService authentication,
                IOptions<AccountsOptions> options,
                CancellationToken ct) =>
            {
                if (!TryReadSessionCookie(http, out var sessionId, out var secret))
                {
                    return AccountsErrors.SessionInvalid.ToProblem();
                }

                var current = await http.AuthenticateAsync(AccountsAuthentication.Scheme);
                var hasValidAccess = current.Succeeded
                    && AccountsAuthentication.TryGetIds(current.Principal, out _, out var accessSessionId)
                    && accessSessionId == sessionId;

                var result = await authentication.RefreshAsync(sessionId, secret, hasValidAccess, ct);
                if (!result.IsSuccess)
                {
                    if (result.Error!.Kind == ErrorKind.Unauthorized)
                    {
                        DeleteSessionCookie(http);
                    }

                    return result.Error.ToProblem();
                }

                return await SignInAsync(http, result.Value, options.Value);
            })
            .WithMetadata(new SkipCsrfMetadata());

        accounts.MapPost("/password/forgot", async (EmailRequest request, PasswordService passwords, CancellationToken ct) =>
            (await passwords.ForgotAsync(request.Email, ct)).ToHttp(() => TypedResults.Accepted((string?)null)))
            .RequireRateLimiting(AccountsRateLimitPolicies.PasswordResetRequest);

        accounts.MapPost("/password/reset", async (ResetPasswordRequest request, PasswordService passwords, CancellationToken ct) =>
            (await passwords.ResetAsync(request.Email, request.Token, request.NewPassword, ct)).ToHttp(TypedResults.NoContent))
            .RequireRateLimiting(AccountsRateLimitPolicies.PasswordResetSubmit);

        accounts.MapPost("/email/confirm", async (ConfirmEmailChangeRequest request, EmailChangeService emailChange, CancellationToken ct) =>
            (await emailChange.ConfirmAsync(request.CurrentEmail, request.Code, ct)).ToHttp(TypedResults.NoContent))
            .RequireRateLimiting(AccountsRateLimitPolicies.VerificationGuess);
    }

    private static void MapSession(RouteGroupBuilder group)
    {
        group.MapPost("/logout", async (HttpContext http, AccountAuthenticationService authentication, CancellationToken ct) =>
        {
            var (userId, sessionId) = CurrentIds(http);
            var result = await authentication.LogoutAsync(userId, sessionId, ct);
            await SignOutAsync(http);
            return result.ToHttp(TypedResults.NoContent);
        });

        group.MapPost("/logout-all", async (HttpContext http, AccountAuthenticationService authentication, CancellationToken ct) =>
        {
            var (userId, _) = CurrentIds(http);
            var result = await authentication.LogoutAllAsync(userId, ct);
            await SignOutAsync(http);
            return result.ToHttp(TypedResults.NoContent);
        });

        group.MapGet("/sessions", async (HttpContext http, int? page, int? pageSize, SessionService sessions, CancellationToken ct) =>
        {
            var (userId, sessionId) = CurrentIds(http);
            return TypedResults.Ok(await sessions.ListAsync(userId, sessionId, new PageRequest(page, pageSize), ct));
        });

        group.MapDelete("/sessions/{sessionId:guid}", async (Guid sessionId, HttpContext http, SessionService sessions, CancellationToken ct) =>
        {
            var (userId, currentSessionId) = CurrentIds(http);
            var result = await sessions.RevokeAsync(userId, sessionId, ct);
            if (result.IsSuccess && sessionId == currentSessionId)
            {
                await SignOutAsync(http);
            }

            return result.ToHttp(TypedResults.NoContent);
        });

        group.MapPost("/password/change", async (ChangePasswordRequest request, HttpContext http, PasswordService passwords, CancellationToken ct) =>
        {
            var (userId, _) = CurrentIds(http);
            var result = await passwords.ChangeAsync(userId, request.CurrentPassword, request.NewPassword, ct);
            if (result.IsSuccess)
            {
                // All device sessions, including this one, were revoked (FR-PASS-011).
                await SignOutAsync(http);
            }

            return result.ToHttp(TypedResults.NoContent);
        });

        group.MapPost("/email/change", async (ChangeEmailRequest request, HttpContext http, EmailChangeService emailChange, CancellationToken ct) =>
        {
            var (userId, _) = CurrentIds(http);
            var result = await emailChange.RequestAsync(userId, request.NewEmail, request.CurrentPassword, ct);
            if (result.IsSuccess)
            {
                await SignOutAsync(http);
            }

            return result.ToHttp(() => TypedResults.Accepted((string?)null));
        })
        .RequireRateLimiting(AccountsRateLimitPolicies.VerificationSend);
    }

    private static void MapProfile(RouteGroupBuilder group)
    {
        group.MapGet("/profile", async (HttpContext http, ProfileService profiles, CancellationToken ct) =>
            (await profiles.GetAsync(CurrentIds(http).UserId, ct)).ToHttp(TypedResults.Ok));

        group.MapPut("/profile", async (UpdateProfileRequest request, HttpContext http, ProfileService profiles, CancellationToken ct) =>
            (await profiles.UpdateNameAsync(CurrentIds(http).UserId, request.FirstName, request.LastName, ct)).ToHttp(TypedResults.Ok));

        group.MapPut("/profile/phone", async (PhoneRequest request, HttpContext http, ProfileService profiles, CancellationToken ct) =>
            (await profiles.SetPhoneAsync(CurrentIds(http).UserId, request.Phone, ct)).ToHttp(TypedResults.Ok));

        group.MapDelete("/profile/phone", async (HttpContext http, ProfileService profiles, CancellationToken ct) =>
            (await profiles.RemovePhoneAsync(CurrentIds(http).UserId, ct)).ToHttp(TypedResults.Ok));

        group.MapPost("/account/delete", async (DeleteAccountRequest request, HttpContext http, ProfileService profiles, CancellationToken ct) =>
        {
            var result = await profiles.DeleteAccountAsync(CurrentIds(http).UserId, request.CurrentPassword, ct);
            if (result.IsSuccess)
            {
                await SignOutAsync(http);
            }

            return result.ToHttp(TypedResults.NoContent);
        });
    }

    private static void MapAddresses(RouteGroupBuilder group)
    {
        group.MapGet(string.Empty, async (HttpContext http, int? page, int? pageSize, AddressService addresses, CancellationToken ct) =>
            TypedResults.Ok(await addresses.ListAsync(CurrentIds(http).UserId, new PageRequest(page, pageSize), ct)));

        group.MapGet("/{addressId:guid}", async (Guid addressId, HttpContext http, AddressService addresses, CancellationToken ct) =>
            (await addresses.GetAsync(CurrentIds(http).UserId, addressId, ct)).ToHttp(TypedResults.Ok));

        group.MapPost(string.Empty, async (AddressRequest request, HttpContext http, AddressService addresses, CancellationToken ct) =>
            (await addresses.CreateAsync(CurrentIds(http).UserId, ToInput(request), ct))
            .ToHttp(address => TypedResults.Created($"/api/accounts/addresses/{address.AddressId}", address)));

        group.MapPut("/{addressId:guid}", async (Guid addressId, AddressRequest request, HttpContext http, AddressService addresses, CancellationToken ct) =>
            (await addresses.UpdateAsync(CurrentIds(http).UserId, addressId, ToInput(request), ct)).ToHttp(TypedResults.Ok));

        group.MapPost("/{addressId:guid}/default", async (Guid addressId, HttpContext http, AddressService addresses, CancellationToken ct) =>
            (await addresses.SetDefaultAsync(CurrentIds(http).UserId, addressId, ct)).ToHttp(TypedResults.Ok));

        group.MapDelete("/{addressId:guid}", async (Guid addressId, HttpContext http, AddressService addresses, CancellationToken ct) =>
            (await addresses.DeleteAsync(CurrentIds(http).UserId, addressId, ct)).ToHttp(TypedResults.NoContent));
    }

    private static void MapAdministration(RouteGroupBuilder group)
    {
        group.MapPost("/roles/{role}", async (Guid userId, string role, UserAdministrationService admin, CancellationToken ct) =>
            (await admin.GrantRoleAsync(userId, role, ct)).ToHttp(TypedResults.NoContent));

        group.MapDelete("/roles/{role}", async (Guid userId, string role, UserAdministrationService admin, CancellationToken ct) =>
            (await admin.RevokeRoleAsync(userId, role, ct)).ToHttp(TypedResults.NoContent));

        group.MapPost("/suspend", async (Guid userId, UserAdministrationService admin, CancellationToken ct) =>
            (await admin.SuspendAsync(userId, ct)).ToHttp(TypedResults.NoContent));

        group.MapPost("/reactivate", async (Guid userId, UserAdministrationService admin, CancellationToken ct) =>
            (await admin.ReactivateAsync(userId, ct)).ToHttp(TypedResults.NoContent));
    }

    private static (Guid UserId, Guid SessionId) CurrentIds(HttpContext http) =>
        AccountsAuthentication.TryGetIds(http.User, out var userId, out var sessionId)
            ? (userId, sessionId)
            : throw new InvalidOperationException("Endpoint requires an authenticated Accounts principal.");

    private static async Task<IResult> SignInAsync(HttpContext http, SessionPrincipal principal, AccountsOptions options)
    {
        var clock = http.RequestServices.GetRequiredService<TimeProvider>();
        var expiresAt = clock.GetUtcNow() + options.AccessSessionLifetime;
        await http.SignInAsync(
            AccountsAuthentication.Scheme,
            AccountsAuthentication.CreatePrincipal(principal),
            new AuthenticationProperties { IsPersistent = true, AllowRefresh = false, ExpiresUtc = expiresAt });
        return TypedResults.Ok(new SignedInResponse(principal.UserId, principal.Roles, expiresAt));
    }

    private static async Task SignOutAsync(HttpContext http)
    {
        await http.SignOutAsync(AccountsAuthentication.Scheme);
        DeleteSessionCookie(http);
    }

    private static CookieOptions SessionCookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = AccountsAuthentication.RefreshPath,
        Expires = expires,
        IsEssential = true,
    };

    private static void SetSessionCookie(HttpContext http, Guid sessionId, string secret, DateTimeOffset expiresAt) =>
        http.Response.Cookies.Append(AccountsAuthentication.SessionCookieName, $"{sessionId:N}.{secret}", SessionCookieOptions(expiresAt));

    private static void DeleteSessionCookie(HttpContext http) =>
        http.Response.Cookies.Delete(AccountsAuthentication.SessionCookieName, SessionCookieOptions(null));

    private static bool TryReadSessionCookie(HttpContext http, out Guid sessionId, out string secret)
    {
        secret = string.Empty;
        sessionId = Guid.Empty;
        var value = http.Request.Cookies[AccountsAuthentication.SessionCookieName];
        var separator = value?.IndexOf('.', StringComparison.Ordinal) ?? -1;
        if (value is null || separator <= 0 || !Guid.TryParseExact(value[..separator], "N", out sessionId))
        {
            return false;
        }

        secret = value[(separator + 1)..];
        return secret.Length > 0;
    }

    private static AddressInput ToInput(AddressRequest r) =>
        new(r.Label, r.RecipientName, r.ContactPhone, r.AddressLine1, r.AddressLine2, r.City, r.Region, r.PostalCode, r.CountryCode, r.IsDefault);
}

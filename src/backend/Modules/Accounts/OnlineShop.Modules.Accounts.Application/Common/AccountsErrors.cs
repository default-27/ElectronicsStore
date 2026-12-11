using OnlineShop.Modules.Accounts.Domain.Common;

namespace OnlineShop.Modules.Accounts.Application.Common;

public static class AccountsErrors
{
    public static readonly UseCaseError InvalidCredentials =
        new("invalid_credentials", "Email or password is incorrect.", ErrorKind.Unauthorized);

    public static readonly UseCaseError EmailNotVerified =
        new("email_not_verified", "Verify your email address before signing in.", ErrorKind.Forbidden);

    public static readonly UseCaseError AccountInactive =
        new("account_inactive", "This account cannot sign in.", ErrorKind.Forbidden);

    public static readonly UseCaseError SessionInvalid =
        new("session_invalid", "The session has expired or was revoked. Sign in again.", ErrorKind.Unauthorized);

    public static readonly UseCaseError SessionStillValid =
        new("session_still_valid", "The current session has not expired yet.", ErrorKind.Conflict);

    public static readonly UseCaseError CodeInvalid =
        new("code_invalid", "The code is invalid.", ErrorKind.Validation, "code");

    public static readonly UseCaseError CodeExpired =
        new("code_expired", "The code has expired. Request a new one.", ErrorKind.Validation, "code");

    public static readonly UseCaseError CodeLocked =
        new("code_locked", "Too many incorrect attempts. Request a new code.", ErrorKind.Validation, "code");

    public static readonly UseCaseError ResetTokenInvalid =
        new("reset_token_invalid", "The password reset link is invalid or has expired.", ErrorKind.Validation, "token");

    public static readonly UseCaseError CurrentPasswordInvalid =
        new("current_password_invalid", "The current password is incorrect.", ErrorKind.Validation, "currentPassword");

    public static readonly UseCaseError EmailTaken =
        new("email_taken", "An account with this email already exists.", ErrorKind.Conflict, "email");

    public static readonly UseCaseError PhoneTaken =
        new("phone_taken", "This phone number is already used by another account.", ErrorKind.Conflict, "phone");

    public static readonly UseCaseError ConcurrentChange =
        new("concurrent_change", "The request conflicts with another change. Try again.", ErrorKind.Conflict);

    public static readonly UseCaseError UserNotFound = new("user_not_found", "User not found.", ErrorKind.NotFound);

    public static readonly UseCaseError AddressNotFound = new("address_not_found", "Address not found.", ErrorKind.NotFound);

    public static readonly UseCaseError SessionNotFound = new("session_not_found", "Session not found.", ErrorKind.NotFound);

    public static readonly UseCaseError RoleUnknown = new("role_unknown", "Unknown role.", ErrorKind.Validation, "role");

    public static UseCaseError FromDomain(DomainException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var kind = exception.Kind == DomainErrorKind.Conflict ? ErrorKind.Conflict : ErrorKind.Validation;
        return new UseCaseError(exception.Code, exception.Message, kind, exception.Field);
    }

    /// <summary>Maps a unique index violation to the error for the value it protects.</summary>
    public static UseCaseError FromUniqueViolation(UniqueConstraintViolationException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.ConstraintName switch
        {
            AccountsConstraints.UsersEmailNormalized => EmailTaken,
            AccountsConstraints.UsersPhone => PhoneTaken,
            _ => ConcurrentChange,
        };
    }
}

/// <summary>Database constraint names the Application relies on.</summary>
public static class AccountsConstraints
{
    public const string UsersEmailNormalized = "ux_users_email_normalized";
    public const string UsersPhone = "ux_users_phone_e164";
    public const string ChallengesOnePending = "ux_verification_challenges_one_pending";
    public const string AddressesOneDefault = "ux_user_addresses_one_default";
}

/// <summary>Raised by persistence when a unique constraint rejects a write.</summary>
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException(string? constraintName, Exception innerException)
        : base($"Unique constraint '{constraintName}' was violated.", innerException) => ConstraintName = constraintName;

    public UniqueConstraintViolationException()
    {
    }

    public UniqueConstraintViolationException(string message)
        : base(message)
    {
    }

    public string? ConstraintName { get; }
}

/// <summary>Runs a use case body and converts domain and unique-constraint failures into <see cref="Error"/>s.</summary>
public static class UseCase
{
    public static async Task<Result<T>> Run<T>(Func<Task<Result<T>>> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            return await body().ConfigureAwait(false);
        }
        catch (DomainException exception)
        {
            return AccountsErrors.FromDomain(exception);
        }
        catch (UniqueConstraintViolationException exception)
        {
            return AccountsErrors.FromUniqueViolation(exception);
        }
    }

    public static async Task<Result> Run(Func<Task<Result>> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        try
        {
            return await body().ConfigureAwait(false);
        }
        catch (DomainException exception)
        {
            return AccountsErrors.FromDomain(exception);
        }
        catch (UniqueConstraintViolationException exception)
        {
            return AccountsErrors.FromUniqueViolation(exception);
        }
    }
}

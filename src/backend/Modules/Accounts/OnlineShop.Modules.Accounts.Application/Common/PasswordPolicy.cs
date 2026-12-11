namespace OnlineShop.Modules.Accounts.Application.Common;

public static class PasswordPolicy
{
    public const int MaxLength = 128;

    public static UseCaseError? Validate(string? password, int minLength, string field = "password")
    {
        if (string.IsNullOrEmpty(password))
        {
            return new UseCaseError("password_required", "Password is required.", ErrorKind.Validation, field);
        }

        if (password.Length < minLength || password.Length > MaxLength)
        {
            return new UseCaseError(
                "password_length",
                $"Password must be between {minLength} and {MaxLength} characters.",
                ErrorKind.Validation,
                field);
        }

        return null;
    }
}

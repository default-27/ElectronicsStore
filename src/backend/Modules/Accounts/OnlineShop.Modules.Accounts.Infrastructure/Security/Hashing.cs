using System.Buffers.Text;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OnlineShop.Modules.Accounts.Application;
using OnlineShop.Modules.Accounts.Application.Abstractions;
using OnlineShop.Modules.Accounts.Domain.Challenges;

namespace OnlineShop.Modules.Accounts.Infrastructure.Security;

/// <summary>Section <c>Accounts:PasswordHashing</c>. Iterations default to OWASP's PBKDF2-HMAC-SHA256 guidance.</summary>
public sealed class PasswordHashingOptions
{
    public const string SectionName = "Accounts:PasswordHashing";

    [Range(1_000, 10_000_000)]
    public int Iterations { get; set; } = 600_000;
}

/// <summary>
/// PBKDF2-HMAC-SHA256 with a per-password random salt, using only the .NET base library.
/// Format: <c>pbkdf2-sha256$iterations$salt$hash</c> (Base64), so the cost can be raised later.
/// </summary>
internal sealed class Pbkdf2PasswordHasher(IOptions<PasswordHashingOptions> options) : IPasswordHasher
{
    private const string Prefix = "pbkdf2-sha256";
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var iterations = options.Value.Iterations;
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashSize);
        return string.Join('$', Prefix, iterations.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public bool Verify(string password, string passwordHash)
    {
        ArgumentNullException.ThrowIfNull(password);
        var parts = passwordHash?.Split('$');
        if (parts is not { Length: 4 } || parts[0] != Prefix
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations) || iterations < 1)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public string CreateUnusableHash() => "disabled$" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}

/// <summary>
/// Session secrets (256-bit random) are stored as SHA-256. Short verification codes are stored as
/// HMAC-SHA256 with a server-side key so a leaked table cannot be brute-forced offline.
/// </summary>
internal sealed class SecretHasher(AccountsOptions options) : ISecretHasher
{
    private readonly byte[] key = Encoding.UTF8.GetBytes(options.ChallengeHmacKey);

    public string HashSessionSecret(string secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    }

    public bool SessionSecretMatches(string storedHash, string secret) => FixedTimeEquals(storedHash, HashSessionSecret(secret));

    public string HashChallengeToken(Guid userId, ChallengePurpose purpose, string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        var input = Encoding.UTF8.GetBytes($"{ChallengeCodes.PurposeCode(purpose)}:{userId:N}:{token}");
        return Convert.ToHexStringLower(HMACSHA256.HashData(key, input));
    }

    public bool ChallengeTokenMatches(string storedHash, Guid userId, ChallengePurpose purpose, string token) =>
        FixedTimeEquals(storedHash, HashChallengeToken(userId, purpose, token));

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a ?? string.Empty), Encoding.ASCII.GetBytes(b));
}

internal sealed class SecretGenerator : ISecretGenerator
{
    public string NewSessionSecret() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public string NewUrlToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public string NewNumericCode(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 4);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 9);
        var max = (int)Math.Pow(10, digits);
        return RandomNumberGenerator.GetInt32(0, max).ToString(new string('0', digits), CultureInfo.InvariantCulture);
    }
}

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OnlineShop.Modules.Accounts.Application;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Infrastructure.Security;
using OnlineShop.Modules.Notifications.Application;
using OnlineShop.Modules.Notifications.Infrastructure.Email;

namespace OnlineShop.Modules.Accounts.UnitTests;

public sealed class SecurityAndEmailTests
{
    private static readonly AccountsOptions Options = new() { ChallengeHmacKey = "unit-test-key-0123456789abcdefghijklmnop" };

    [Fact] // FR-AUTH-004: only a salted hash is stored
    public void Password_hashes_verify_the_right_password_only_and_never_contain_it()
    {
        var hasher = new Pbkdf2PasswordHasher(Microsoft.Extensions.Options.Options.Create(new PasswordHashingOptions { Iterations = 1_000 }));

        var hash = hasher.Hash("correct horse battery");

        Assert.StartsWith("pbkdf2-sha256$1000$", hash, StringComparison.Ordinal);
        Assert.DoesNotContain("correct horse battery", hash, StringComparison.Ordinal);
        Assert.NotEqual(hash, hasher.Hash("correct horse battery"));
        Assert.True(hasher.Verify("correct horse battery", hash));
        Assert.False(hasher.Verify("Correct horse battery", hash));
        Assert.False(hasher.Verify("anything", hasher.CreateUnusableHash()));
        Assert.False(hasher.Verify("anything", "garbage"));
    }

    [Fact]
    public void Challenge_hashes_are_bound_to_user_and_purpose()
    {
        var hasher = new SecretHasher(Options);
        var userId = Guid.CreateVersion7();
        var hash = hasher.HashChallengeToken(userId, ChallengePurpose.EmailVerify, "123456");

        Assert.True(hasher.ChallengeTokenMatches(hash, userId, ChallengePurpose.EmailVerify, "123456"));
        Assert.False(hasher.ChallengeTokenMatches(hash, userId, ChallengePurpose.PasswordReset, "123456"));
        Assert.False(hasher.ChallengeTokenMatches(hash, Guid.CreateVersion7(), ChallengePurpose.EmailVerify, "123456"));
        Assert.False(hasher.ChallengeTokenMatches(hash, userId, ChallengePurpose.EmailVerify, "123457"));
        Assert.DoesNotContain("123456", hash, StringComparison.Ordinal);
    }

    [Fact]
    public void Session_secrets_are_stored_as_hashes()
    {
        var generator = new SecretGenerator();
        var hasher = new SecretHasher(Options);
        var secret = generator.NewSessionSecret();

        var hash = hasher.HashSessionSecret(secret);

        Assert.NotEqual(secret, hash);
        Assert.True(hasher.SessionSecretMatches(hash, secret));
        Assert.False(hasher.SessionSecretMatches(hash, generator.NewSessionSecret()));
    }

    [Fact]
    public void Numeric_codes_have_the_requested_number_of_digits()
    {
        var generator = new SecretGenerator();
        for (var i = 0; i < 200; i++)
        {
            var code = generator.NewNumericCode(6);
            Assert.Equal(6, code.Length);
            Assert.All(code, c => Assert.True(char.IsAsciiDigit(c)));
        }
    }

    [Fact] // resend-sandbox-email: sandbox mode never sends to the real customer
    public void Sandbox_mode_reroutes_every_email_to_the_sandbox_recipient()
    {
        var message = new EmailMessage(Guid.CreateVersion7(), "email-verification", "customer@example.com", "Subject", "text", "<p>html</p>");

        var sandbox = Sender(new ResendOptions { ApiToken = "x", Sandbox = new ResendSandboxOptions { Enabled = true, Recipient = "delivered@resend.dev" } });
        Assert.Equal("delivered@resend.dev", sandbox.Prepare(message).To);
        Assert.Equal("Online Shop <onboarding@resend.dev>", sandbox.Prepare(message).From);

        var live = Sender(new ResendOptions { ApiToken = "x", Sandbox = new ResendSandboxOptions { Enabled = false } });
        Assert.Equal("customer@example.com", live.Prepare(message).To);
    }

    [Fact] // FR-NOTIF-001/002 content: the code and the reset link reach the composed email
    public async Task Account_emails_carry_the_code_and_a_fragment_reset_link()
    {
        var sender = new CapturingSender();
        var service = new AccountEmailService(sender, new FrontendLinkOptions { FrontendBaseUrl = "http://localhost:5173/" });

        await service.SendAsync(
            new Notifications.Contracts.SendEmailVerificationEmail(Guid.CreateVersion7(), Guid.CreateVersion7(), "a@example.com", "<Jane>", "654321", DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);
        await service.SendAsync(
            new Notifications.Contracts.SendPasswordResetEmail(Guid.CreateVersion7(), Guid.CreateVersion7(), "a+b@example.com", "Jane", "tok_en", DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Contains("654321", sender.Messages[0].TextBody, StringComparison.Ordinal);
        Assert.Contains("&lt;Jane&gt;", sender.Messages[0].HtmlBody, StringComparison.Ordinal);
        Assert.Contains("http://localhost:5173/#/reset-password?email=a%2Bb%40example.com&token=tok_en", sender.Messages[1].TextBody, StringComparison.Ordinal);
    }

    private static ResendSandboxEmailSender Sender(ResendOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options), NullLogger<ResendSandboxEmailSender>.Instance);

    private sealed class CapturingSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}

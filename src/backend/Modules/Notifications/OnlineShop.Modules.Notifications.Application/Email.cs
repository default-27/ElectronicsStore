using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using OnlineShop.Modules.Notifications.Contracts;

namespace OnlineShop.Modules.Notifications.Application;

/// <summary>A composed email. Bodies may contain one-time codes: never log them.</summary>
public sealed record EmailMessage(Guid NotificationId, string Template, string To, string Subject, string TextBody, string HtmlBody);

/// <summary>Email-provider port (Resend adapter in Notifications.Infrastructure).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>Section <c>App</c>: public URLs used in email links.</summary>
public sealed class FrontendLinkOptions
{
    public const string SectionName = "App";

    [Required]
    [Url]
    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";
}

/// <summary>
/// Essential account/security emails (FR-NOTIF-001/002). They are not subject to marketing preferences.
/// Delivery records, deduplication and bounded retries arrive with Phase 07.
/// </summary>
public sealed class AccountEmailService(IEmailSender sender, FrontendLinkOptions links)
{
    public const string EmailVerificationTemplate = "email-verification";
    public const string EmailChangeTemplate = "email-change-verification";
    public const string PasswordResetTemplate = "password-reset";

    public Task SendAsync(SendEmailVerificationEmail command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var text = $"Hi {command.RecipientFirstName},\n\nYour Electronics Store verification code is {command.VerificationCode}.\n"
            + $"It expires at {Format(command.ExpiresAt)}. If you did not create an account, ignore this email.";
        var html = $"<p>Hi {Html(command.RecipientFirstName)},</p><p>Your Electronics Store verification code is "
            + $"<strong>{Html(command.VerificationCode)}</strong>.</p><p>It expires at {Html(Format(command.ExpiresAt))}. "
            + "If you did not create an account, ignore this email.</p>";
        return sender.SendAsync(
            new EmailMessage(command.NotificationId, EmailVerificationTemplate, command.RecipientEmail, "Verify your email address", text, html),
            cancellationToken);
    }

    public Task SendAsync(SendEmailChangeVerificationEmail command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var text = $"Hi {command.RecipientFirstName},\n\nUse code {command.VerificationCode} to confirm this as your new Electronics Store email address.\n"
            + $"It expires at {Format(command.ExpiresAt)}. If you did not request this change, contact support.";
        var html = $"<p>Hi {Html(command.RecipientFirstName)},</p><p>Use code <strong>{Html(command.VerificationCode)}</strong> "
            + $"to confirm this as your new Electronics Store email address.</p><p>It expires at {Html(Format(command.ExpiresAt))}. "
            + "If you did not request this change, contact support.</p>";
        return sender.SendAsync(
            new EmailMessage(command.NotificationId, EmailChangeTemplate, command.RecipientEmail, "Confirm your new email address", text, html),
            cancellationToken);
    }

    public Task SendAsync(SendPasswordResetEmail command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        // The token travels in the URL fragment, which browsers never send to a server.
        var link = $"{links.FrontendBaseUrl.TrimEnd('/')}/#/reset-password?email={Uri.EscapeDataString(command.RecipientEmail)}"
            + $"&token={Uri.EscapeDataString(command.ResetToken)}";
        var text = $"Hi {command.RecipientFirstName},\n\nReset your Electronics Store password: {link}\n"
            + $"The link expires at {Format(command.ExpiresAt)} and can be used once. If you did not ask for this, ignore this email.";
        var html = $"<p>Hi {Html(command.RecipientFirstName)},</p><p><a href=\"{Html(link)}\">Reset your password</a></p>"
            + $"<p>The link expires at {Html(Format(command.ExpiresAt))} and can be used once. If you did not ask for this, ignore this email.</p>";
        return sender.SendAsync(
            new EmailMessage(command.NotificationId, PasswordResetTemplate, command.RecipientEmail, "Reset your password", text, html),
            cancellationToken);
    }

    private static string Format(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    private static string Html(string value) => WebUtility.HtmlEncode(value);
}

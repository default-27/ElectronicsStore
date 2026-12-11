using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OnlineShop.Modules.Notifications.Application;

namespace OnlineShop.Modules.Notifications.Infrastructure.Email;

/// <summary>Section <c>Resend</c>. <see cref="ApiToken"/> is a secret: set it with .NET User Secrets.</summary>
public sealed class ResendOptions
{
    public const string SectionName = "Resend";

    [Required(ErrorMessage = "Resend:ApiToken is not configured. Set it with .NET User Secrets.")]
    public string ApiToken { get; set; } = string.Empty;

    [Required]
    public string From { get; set; } = "Online Shop <onboarding@resend.dev>";

    [Required]
    public ResendSandboxOptions Sandbox { get; set; } = new();
}

public sealed class ResendSandboxOptions
{
    /// <summary>When enabled, every send goes to <see cref="Recipient"/>, never to the customer.</summary>
    public bool Enabled { get; set; } = true;

    [Required]
    [EmailAddress]
    public string Recipient { get; set; } = "delivered@resend.dev";
}

/// <summary>What would be sent to Resend (after sandbox routing).</summary>
public sealed record ResendRequestDraft(string From, string To, string Subject, string TextBody, string HtmlBody);

/// <summary>
/// Resend sandbox email adapter. PLACEHOLDER: the real Resend SDK call is commented out, so nothing is
/// sent yet; everything else (composition, sandbox routing, configuration) runs normally. Real delivery,
/// delivery records and retries arrive with Phase 07 (see the resend-sandbox-email skill).
/// </summary>
public sealed partial class ResendSandboxEmailSender(IOptions<ResendOptions> options, ILogger<ResendSandboxEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var draft = Prepare(message);

        // --- Resend .NET SDK call (disabled placeholder; requires the Resend package and approval to send) ---
        // var resend = ResendClient.Create(options.Value.ApiToken);
        // await resend.EmailSendAsync(
        //     new Resend.EmailMessage
        //     {
        //         From = draft.From,
        //         To = draft.To,
        //         Subject = draft.Subject,
        //         TextBody = draft.TextBody,
        //         HtmlBody = draft.HtmlBody,
        //     },
        //     cancellationToken);
        _ = draft;

        // Never log recipients, codes or tokens.
        LogSendSkipped(logger, message.NotificationId, message.Template);
        return Task.CompletedTask;
    }

    /// <summary>Builds the provider request, rerouting to the sandbox recipient when sandbox mode is enabled.</summary>
    public ResendRequestDraft Prepare(EmailMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var settings = options.Value;
        var to = settings.Sandbox.Enabled ? settings.Sandbox.Recipient : message.To;
        return new ResendRequestDraft(settings.From, to, message.Subject, message.TextBody, message.HtmlBody);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Resend sandbox send skipped (placeholder): notification {NotificationId}, template {Template}.")]
    private static partial void LogSendSkipped(ILogger logger, Guid notificationId, string template);
}

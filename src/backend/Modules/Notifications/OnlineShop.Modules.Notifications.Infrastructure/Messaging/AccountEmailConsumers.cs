using MassTransit;
using OnlineShop.Modules.Notifications.Application;
using OnlineShop.Modules.Notifications.Contracts;

namespace OnlineShop.Modules.Notifications.Infrastructure.Messaging;

public sealed class SendEmailVerificationEmailConsumer(AccountEmailService emails) : IConsumer<SendEmailVerificationEmail>
{
    public Task Consume(ConsumeContext<SendEmailVerificationEmail> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return emails.SendAsync(context.Message, context.CancellationToken);
    }
}

public sealed class SendEmailChangeVerificationEmailConsumer(AccountEmailService emails) : IConsumer<SendEmailChangeVerificationEmail>
{
    public Task Consume(ConsumeContext<SendEmailChangeVerificationEmail> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return emails.SendAsync(context.Message, context.CancellationToken);
    }
}

public sealed class SendPasswordResetEmailConsumer(AccountEmailService emails) : IConsumer<SendPasswordResetEmail>
{
    public Task Consume(ConsumeContext<SendPasswordResetEmail> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return emails.SendAsync(context.Message, context.CancellationToken);
    }
}

using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace OnlineShop.BuildingBlocks.Infrastructure.Messaging;

public static class OutboxModelBuilderExtensions
{
    /// <summary>
    /// Maps a module's own MassTransit Outbox/Inbox table set into the shared <c>messaging</c>
    /// schema, prefixed with the module schema (e.g. <c>messaging.accounts_outbox_message</c>).
    /// </summary>
    public static ModelBuilder AddModuleOutboxTables(this ModelBuilder modelBuilder, string moduleSchema)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleSchema);

        modelBuilder.AddInboxStateEntity(e => e.ToTable($"{moduleSchema}_inbox_state", MessagingExtensions.MessagingSchema));
        modelBuilder.AddOutboxMessageEntity(e => e.ToTable($"{moduleSchema}_outbox_message", MessagingExtensions.MessagingSchema));
        modelBuilder.AddOutboxStateEntity(e => e.ToTable($"{moduleSchema}_outbox_state", MessagingExtensions.MessagingSchema));

        return modelBuilder;
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Media;
using OnlineShop.Modules.Catalog.Domain.Products;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence.Configurations;

internal sealed class ProductMediaConfiguration : IEntityTypeConfiguration<ProductMedia>
{
    public void Configure(EntityTypeBuilder<ProductMedia> builder)
    {
        builder.ToTable("product_media", table =>
        {
            table.HasCheckConstraint(
                "ck_product_media_status", "status IN ('PENDING_UPLOAD', 'ACTIVE', 'DELETION_PENDING', 'DELETED')");
            table.HasCheckConstraint("ck_product_media_file_size_positive", "file_size_bytes > 0");
            table.HasCheckConstraint("ck_product_media_display_order_non_negative", "display_order >= 0");
            table.HasCheckConstraint("ck_product_media_deleted_at", "(status = 'DELETED') = (deleted_at IS NOT NULL)");
        });

        builder.HasKey(m => m.Id).HasName("pk_product_media");
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.StorageKey).HasMaxLength(ProductMedia.StorageKeyMaxLength).IsRequired();
        builder.Property(m => m.MimeType).HasMaxLength(ProductMedia.MimeTypeMaxLength).IsRequired();
        builder.Property(m => m.FileSizeBytes).IsRequired();
        builder.Property(m => m.AltText).HasMaxLength(ProductMedia.AltTextMaxLength);
        builder.Property(m => m.DisplayOrder).HasDefaultValue(0).IsRequired();
        builder.Property(m => m.IsPrimary).HasDefaultValue(false).IsRequired();
        builder.Property(m => m.Status)
            .HasMaxLength(20)
            .HasConversion(status => MediaStatusCodes.ToCode(status), code => MediaStatusCodes.FromCode(code))
            .IsRequired();
        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.UpdatedAt).IsRequired();
        builder.Ignore(m => m.IsActive);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(m => m.ProductId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_product_media_products_product_id");

        // (product_id, variant_id) → product_variants (product_id, id); MATCH SIMPLE ignores rows with a null variant_id.
        builder.HasOne<ProductVariant>()
            .WithMany()
            .HasForeignKey(m => new { m.ProductId, m.VariantId })
            .HasPrincipalKey(v => new { v.ProductId, v.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_product_media_product_variants_product_id_variant_id");

        builder.HasIndex(m => m.StorageKey).IsUnique().HasDatabaseName(CatalogConstraints.MediaStorageKey);
        builder.HasIndex(m => new { m.ProductId, m.VariantId, m.DisplayOrder })
            .HasDatabaseName("ix_product_media_product_id_variant_id_display_order");
        builder.HasIndex(m => m.ProductId, CatalogConstraints.MediaProductPrimary)
            .IsUnique()
            .HasFilter("is_primary AND status = 'ACTIVE' AND variant_id IS NULL");
        builder.HasIndex(m => m.VariantId, CatalogConstraints.MediaVariantPrimary)
            .IsUnique()
            .HasFilter("is_primary AND status = 'ACTIVE' AND variant_id IS NOT NULL");
    }
}

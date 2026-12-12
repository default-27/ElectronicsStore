using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Categories;
using OnlineShop.Modules.Catalog.Domain.Products;
using OnlineShop.Modules.Catalog.Domain.ProductTypes;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence.Configurations;

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    /// <summary>Shadow property for the generated <c>search_vector</c> column (not part of the domain model).</summary>
    public const string SearchVector = "SearchVector";

    public const string TextSearchConfiguration = "english";

    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", table =>
        {
            table.HasCheckConstraint("ck_products_status", "status IN ('DRAFT', 'PUBLISHED', 'ARCHIVED')");
            table.HasCheckConstraint("ck_products_specifications_object", "jsonb_typeof(specifications) = 'object'");
            table.HasCheckConstraint("ck_products_published_at", "status <> 'PUBLISHED' OR published_at IS NOT NULL");
        });

        builder.HasKey(p => p.Id).HasName("pk_products");
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.Property(p => p.ProductTypeCode).HasMaxLength(ProductTypeRegistry.CodeMaxLength).IsRequired();
        builder.Property(p => p.Name).HasMaxLength(ProductDetails.NameMaxLength).IsRequired();
        builder.Property(p => p.Slug).HasMaxLength(ProductDetails.SlugMaxLength).IsRequired();
        builder.Property(p => p.Description).HasColumnType("text");
        builder.Property(p => p.ModelName).HasMaxLength(ProductDetails.ModelMaxLength);
        builder.Property(p => p.ModelNumber).HasMaxLength(ProductDetails.ModelMaxLength);
        builder.Property(p => p.Specifications).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
        builder.Property(p => p.Status)
            .HasMaxLength(16)
            .HasConversion(status => ProductStatusCodes.ToCode(status), code => ProductStatusCodes.FromCode(code))
            .IsRequired();
        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.UpdatedAt).IsRequired();
        builder.Ignore(p => p.IsPublished);
        builder.Ignore(p => p.ProductType);

        builder.Property<NpgsqlTsVector>(SearchVector)
            .HasComputedColumnSql(
                $"to_tsvector('{TextSearchConfiguration}'::regconfig, coalesce(name, '') || ' ' || coalesce(description, ''))",
                stored: true);

        builder.HasOne<Brand>()
            .WithMany()
            .HasForeignKey(p => p.BrandId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_products_brands_brand_id");

        builder.HasIndex(p => p.Slug).IsUnique().HasDatabaseName(CatalogConstraints.ProductsSlug);
        builder.HasIndex(p => p.BrandId).HasDatabaseName("ix_products_brand_id");
        builder.HasIndex(p => new { p.Status, p.CreatedAt }).IsDescending(false, true).HasDatabaseName("ix_products_status_created_at");
        builder.HasIndex(SearchVector).HasMethod("gin").HasDatabaseName("ix_products_search_vector");
        builder.HasIndex(p => p.Specifications)
            .HasMethod("gin")
            .HasOperators("jsonb_path_ops")
            .HasDatabaseName("ix_products_specifications");
    }
}

internal sealed class ProductCategoryConfiguration : IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<ProductCategory> builder)
    {
        builder.ToTable("product_categories");
        builder.HasKey(pc => new { pc.ProductId, pc.CategoryId }).HasName("pk_product_categories");
        builder.Property(pc => pc.CreatedAt).IsRequired();

        // Cascade only matters for an unreferenced draft hard-delete; products are otherwise archived, not deleted.
        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(pc => pc.ProductId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_product_categories_products_product_id");
        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(pc => pc.CategoryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_product_categories_categories_category_id");

        builder.HasIndex(pc => pc.CategoryId).HasDatabaseName("ix_product_categories_category_id");
    }
}

internal sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariant>
{
    public void Configure(EntityTypeBuilder<ProductVariant> builder)
    {
        builder.ToTable("product_variants", table =>
        {
            table.HasCheckConstraint("ck_product_variants_status", "status IN ('DRAFT', 'ACTIVE', 'ARCHIVED')");
            table.HasCheckConstraint("ck_product_variants_price_positive", "price > 0");
            table.HasCheckConstraint("ck_product_variants_max_per_checkout_quantity_positive", "max_per_checkout_quantity > 0");
            table.HasCheckConstraint("ck_product_variants_option_values_object", "jsonb_typeof(option_values) = 'object'");
            table.HasCheckConstraint("ck_product_variants_sku_normalized", "sku = upper(btrim(sku)) AND sku <> ''");
        });

        builder.HasKey(v => v.Id).HasName("pk_product_variants");
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Sku).HasMaxLength(ProductVariant.SkuMaxLength).IsRequired();
        builder.Property(v => v.DisplayName).HasMaxLength(ProductVariant.DisplayNameMaxLength).IsRequired();
        builder.Property(v => v.OptionValues).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb").IsRequired();
        builder.Property(v => v.Price).HasPrecision(18, 2).IsRequired();
        builder.Property(v => v.MaxPerCheckoutQuantity).HasDefaultValue(ProductVariant.DefaultMaxPerCheckoutQuantity).IsRequired();
        builder.Property(v => v.Status)
            .HasMaxLength(16)
            .HasConversion(status => VariantStatusCodes.ToCode(status), code => VariantStatusCodes.FromCode(code))
            .IsRequired();
        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.UpdatedAt).IsRequired();
        builder.Ignore(v => v.IsActive);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(v => v.ProductId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_product_variants_products_product_id");

        // Target of the composite ProductMedia FK: a variant image must belong to the same product.
        builder.HasAlternateKey(v => new { v.ProductId, v.Id }).HasName("ux_product_variants_product_id_id");

        builder.HasIndex(v => v.Sku).IsUnique().HasDatabaseName(CatalogConstraints.VariantsSku);
        builder.HasIndex(v => new { v.ProductId, v.OptionValues }).IsUnique().HasDatabaseName(CatalogConstraints.VariantsProductOptions);
        builder.HasIndex(v => new { v.ProductId, v.Status }).HasDatabaseName("ix_product_variants_product_id_status");
        builder.HasIndex(v => v.OptionValues)
            .HasMethod("gin")
            .HasOperators("jsonb_path_ops")
            .HasDatabaseName("ix_product_variants_option_values");
    }
}

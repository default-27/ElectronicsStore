using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OnlineShop.Modules.Catalog.Application.Common;
using OnlineShop.Modules.Catalog.Domain.Brands;
using OnlineShop.Modules.Catalog.Domain.Categories;

namespace OnlineShop.Modules.Catalog.Infrastructure.Persistence.Configurations;

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("brands", table =>
        {
            table.HasCheckConstraint("ck_brands_status", "status IN ('ACTIVE', 'ARCHIVED')");
            table.HasCheckConstraint("ck_brands_archived_at", "(status = 'ARCHIVED') = (archived_at IS NOT NULL)");
        });

        builder.HasKey(b => b.Id).HasName("pk_brands");
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.Name).HasMaxLength(Brand.NameMaxLength).IsRequired();
        builder.Property(b => b.NameNormalized).HasMaxLength(Brand.NameMaxLength).IsRequired();
        builder.Property(b => b.Slug).HasMaxLength(Brand.SlugMaxLength).IsRequired();
        builder.Property(b => b.Status)
            .HasMaxLength(12)
            .HasConversion(status => BrandStatusCodes.ToCode(status), code => BrandStatusCodes.FromCode(code))
            .IsRequired();
        builder.Property(b => b.CreatedAt).IsRequired();
        builder.Property(b => b.UpdatedAt).IsRequired();
        builder.Ignore(b => b.IsActive);

        builder.HasIndex(b => b.NameNormalized).IsUnique().HasDatabaseName(CatalogConstraints.BrandsNameNormalized);
        builder.HasIndex(b => b.Slug).IsUnique().HasDatabaseName(CatalogConstraints.BrandsSlug);
    }
}

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("categories", table =>
        {
            table.HasCheckConstraint("ck_categories_status", "status IN ('ACTIVE', 'HIDDEN', 'ARCHIVED')");
            table.HasCheckConstraint("ck_categories_not_own_parent", "parent_category_id IS NULL OR parent_category_id <> id");
        });

        builder.HasKey(c => c.Id).HasName("pk_categories");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(Category.NameMaxLength).IsRequired();
        builder.Property(c => c.Slug).HasMaxLength(Category.SlugMaxLength).IsRequired();
        builder.Property(c => c.Description).HasColumnType("text");
        builder.Property(c => c.DisplayOrder).HasDefaultValue(0).IsRequired();
        builder.Property(c => c.Status)
            .HasMaxLength(16)
            .HasConversion(status => CategoryStatusCodes.ToCode(status), code => CategoryStatusCodes.FromCode(code))
            .IsRequired();
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.UpdatedAt).IsRequired();

        builder.HasOne<Category>()
            .WithMany()
            .HasForeignKey(c => c.ParentCategoryId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_categories_categories_parent_category_id");

        builder.HasIndex(c => c.Slug).IsUnique().HasDatabaseName(CatalogConstraints.CategoriesSlug);
        builder.HasIndex(c => new { c.ParentCategoryId, c.DisplayOrder }).HasDatabaseName("ix_categories_parent_category_id_display_order");
    }
}

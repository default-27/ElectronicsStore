using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint(
                "ck_users_account_status",
                "account_status IN ('PENDING_EMAIL_VERIFICATION', 'ACTIVE', 'SUSPENDED', 'DELETED')");
            table.HasCheckConstraint("ck_users_failed_login_count_non_negative", "failed_login_count >= 0");
            table.HasCheckConstraint(
                "ck_users_active_requires_verified_email",
                "account_status <> 'ACTIVE' OR email_verified_at IS NOT NULL");
        });

        builder.HasKey(u => u.Id).HasName("pk_users");
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(EmailAddress.MaxLength).IsRequired();
        builder.Property(u => u.EmailNormalized).HasMaxLength(EmailAddress.MaxLength).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(User.MaxPasswordHashLength).IsRequired();
        builder.Property(u => u.FirstName).HasMaxLength(PersonName.MaxLength).IsRequired();
        builder.Property(u => u.LastName).HasMaxLength(PersonName.MaxLength).IsRequired();
        builder.Property(u => u.PhoneE164).HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(u => u.Status)
            .HasColumnName("account_status")
            .HasMaxLength(32)
            .HasConversion(status => AccountStatusCodes.ToCode(status), code => AccountStatusCodes.FromCode(code))
            .IsRequired();
        builder.Property(u => u.FailedLoginCount).HasDefaultValue(0).IsRequired();

        builder.HasIndex(u => u.EmailNormalized).IsUnique().HasDatabaseName(AccountsConstraints.UsersEmailNormalized);
        builder.HasIndex(u => u.PhoneE164)
            .IsUnique()
            .HasFilter("phone_e164 IS NOT NULL")
            .HasDatabaseName(AccountsConstraints.UsersPhone);

        builder.HasMany(u => u.Roles)
            .WithOne()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_user_roles_users_user_id");
        builder.Navigation(u => u.Roles).AutoInclude();
    }
}

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");
        builder.HasKey(r => r.Id).HasName("pk_roles");
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Code).HasMaxLength(40).IsRequired();
        builder.Property(r => r.Name).HasMaxLength(80).IsRequired();
        builder.HasIndex(r => r.Code).IsUnique().HasDatabaseName("ux_roles_code");
        builder.HasData(Role.Seeded.Select(r => new Role(r.Id, r.Code, r.Name)));
    }
}

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("user_roles");
        builder.HasKey(r => new { r.UserId, r.RoleId }).HasName("pk_user_roles");
        builder.Property(r => r.CreatedAt).IsRequired();
        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(r => r.RoleId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_user_roles_roles_role_id");
        builder.HasIndex(r => r.RoleId).HasDatabaseName("ix_user_roles_role_id");
    }
}

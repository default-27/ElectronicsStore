using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OnlineShop.Modules.Accounts.Application.Common;
using OnlineShop.Modules.Accounts.Domain.Addresses;
using OnlineShop.Modules.Accounts.Domain.Challenges;
using OnlineShop.Modules.Accounts.Domain.Sessions;
using OnlineShop.Modules.Accounts.Domain.Users;

namespace OnlineShop.Modules.Accounts.Infrastructure.Persistence.Configurations;

internal sealed class UserSessionConfiguration : IEntityTypeConfiguration<UserSession>
{
    public void Configure(EntityTypeBuilder<UserSession> builder)
    {
        builder.ToTable("user_sessions");
        builder.HasKey(s => s.Id).HasName("pk_user_sessions");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.SecretHash).HasMaxLength(200).IsRequired();
        builder.Property(s => s.DeviceName).HasMaxLength(UserSession.MaxDeviceNameLength);
        builder.Property(s => s.UserAgent).HasMaxLength(UserSession.MaxUserAgentLength);
        builder.Property(s => s.IpAddress).HasColumnType("inet");
        builder.Property(s => s.RevokeReason).HasMaxLength(40);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_user_sessions_users_user_id");
        builder.HasIndex(s => s.SecretHash).IsUnique().HasDatabaseName("ux_user_sessions_secret_hash");

        // Leading user_id column also serves as the FK index.
        builder.HasIndex(s => new { s.UserId, s.RevokedAt, s.ExpiresAt })
            .HasDatabaseName("ix_user_sessions_user_id_revoked_at_expires_at");
    }
}

internal sealed class VerificationChallengeConfiguration : IEntityTypeConfiguration<VerificationChallenge>
{
    public void Configure(EntityTypeBuilder<VerificationChallenge> builder)
    {
        builder.ToTable("verification_challenges", table =>
        {
            table.HasCheckConstraint(
                "ck_verification_challenges_purpose",
                "purpose IN ('EMAIL_VERIFY', 'EMAIL_CHANGE', 'PASSWORD_RESET')");
            table.HasCheckConstraint(
                "ck_verification_challenges_status",
                "status IN ('PENDING', 'CONSUMED', 'EXPIRED', 'REVOKED', 'LOCKED')");
            table.HasCheckConstraint("ck_verification_challenges_attempt_count", "attempt_count >= 0");
            table.HasCheckConstraint("ck_verification_challenges_max_attempts", "max_attempts >= 1");
        });

        builder.HasKey(c => c.Id).HasName("pk_verification_challenges");
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Purpose)
            .HasMaxLength(32)
            .HasConversion(p => ChallengeCodes.PurposeCode(p), code => ChallengeCodes.PurposeFromCode(code))
            .IsRequired();
        builder.Property(c => c.Status)
            .HasMaxLength(16)
            .HasConversion(s => ChallengeCodes.StatusCode(s), code => ChallengeCodes.StatusFromCode(code))
            .IsRequired();
        builder.Property(c => c.DestinationNormalized).HasMaxLength(EmailAddress.MaxLength).IsRequired();
        builder.Property(c => c.TokenHash).HasMaxLength(200).IsRequired();
        builder.Property(c => c.AttemptCount).HasDefaultValue(0).IsRequired();
        builder.Property(c => c.MaxAttempts).HasDefaultValue(5).IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_verification_challenges_users_user_id");
        builder.HasIndex(c => c.UserId).HasDatabaseName("ix_verification_challenges_user_id");
        builder.HasIndex(c => new { c.UserId, c.Purpose })
            .IsUnique()
            .HasFilter("status = 'PENDING'")
            .HasDatabaseName(AccountsConstraints.ChallengesOnePending);
    }
}

internal sealed class UserAddressConfiguration : IEntityTypeConfiguration<UserAddress>
{
    public void Configure(EntityTypeBuilder<UserAddress> builder)
    {
        builder.ToTable("user_addresses", table =>
            table.HasCheckConstraint("ck_user_addresses_country_code", "country_code ~ '^[A-Z]{2}$'"));

        builder.HasKey(a => a.Id).HasName("pk_user_addresses");
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Label).HasMaxLength(50);
        builder.Property(a => a.RecipientName).HasMaxLength(160).IsRequired();
        builder.Property(a => a.ContactPhoneE164).HasMaxLength(PhoneNumber.MaxLength);
        builder.Property(a => a.AddressLine1).HasMaxLength(200).IsRequired();
        builder.Property(a => a.AddressLine2).HasMaxLength(200);
        builder.Property(a => a.City).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Region).HasMaxLength(100);
        builder.Property(a => a.PostalCode).HasMaxLength(30);
        builder.Property(a => a.CountryCode).HasColumnType("char(2)").IsRequired();
        builder.Property(a => a.IsDefault).HasDefaultValue(false).IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_user_addresses_users_user_id");
        builder.HasIndex(a => a.UserId, "ix_user_addresses_user_id");
        builder.HasIndex(a => a.UserId, AccountsConstraints.AddressesOneDefault)
            .IsUnique()
            .HasFilter("is_default");
    }
}

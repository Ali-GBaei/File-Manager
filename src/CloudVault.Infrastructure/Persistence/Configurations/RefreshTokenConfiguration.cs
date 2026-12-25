using CloudVault.Domain.Common;
using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CloudVault.Infrastructure.Persistence.Configurations;

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.UserId).IsRequired();

        builder.Property(t => t.TokenHash)
            .HasMaxLength(DomainConstants.MaxTokenHashLength)
            .IsRequired();

        builder.Property(t => t.JwtId)
            .HasMaxLength(DomainConstants.MaxTokenHashLength);

        builder.Property(t => t.ReplacedByTokenHash)
            .HasMaxLength(DomainConstants.MaxTokenHashLength);

        builder.Property(t => t.CreatedByIp)
            .HasMaxLength(DomainConstants.MaxIpAddressLength);

        builder.Property(t => t.RevokedByIp)
            .HasMaxLength(DomainConstants.MaxIpAddressLength);

        builder.Property(t => t.RevocationReason)
            .HasMaxLength(DomainConstants.MaxRevocationReasonLength);

        builder.Property(t => t.UserAgent)
            .HasMaxLength(DomainConstants.MaxUserAgentLength);

        builder.Property(t => t.CreatedAtUtc).IsRequired();
        builder.Property(t => t.ExpiresAtUtc).IsRequired();

        builder.Ignore(t => t.IsRevoked);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(t => t.TokenHash)
            .IsUnique()
            .HasDatabaseName("IX_RefreshTokens_TokenHash");

        builder.HasIndex(t => new { t.UserId, t.RevokedAtUtc, t.ExpiresAtUtc })
            .HasDatabaseName("IX_RefreshTokens_UserId_RevokedAtUtc_ExpiresAtUtc");
    }
}

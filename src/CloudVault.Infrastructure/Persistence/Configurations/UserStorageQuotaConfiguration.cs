using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CloudVault.Infrastructure.Persistence.Configurations;

internal sealed class UserStorageQuotaConfiguration : IEntityTypeConfiguration<UserStorageQuota>
{
    public void Configure(EntityTypeBuilder<UserStorageQuota> builder)
    {
        builder.ToTable("UserStorageQuotas", table =>
        {
            table.HasCheckConstraint("CK_UserStorageQuotas_QuotaBytes_Positive", "[QuotaBytes] > 0");
            table.HasCheckConstraint("CK_UserStorageQuotas_UsedBytes_NonNegative", "[UsedBytes] >= 0");
        });

        builder.HasKey(q => q.Id);

        builder.Property(q => q.UserId).IsRequired();
        builder.Property(q => q.QuotaBytes).IsRequired();
        builder.Property(q => q.UsedBytes).IsRequired();
        builder.Property(q => q.CreatedAtUtc).IsRequired();
        builder.Property(q => q.UpdatedAtUtc).IsRequired();

        // Shadow concurrency token kept out of the Domain layer to stay persistence-agnostic.
        builder.Property<byte[]>("RowVersion")
            .IsRowVersion()
            .IsRequired();

        builder.Ignore(q => q.AvailableBytes);
        builder.Ignore(q => q.UsagePercentage);

        builder.HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<UserStorageQuota>(q => q.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(q => q.UserId)
            .IsUnique()
            .HasDatabaseName("IX_UserStorageQuotas_UserId");
    }
}

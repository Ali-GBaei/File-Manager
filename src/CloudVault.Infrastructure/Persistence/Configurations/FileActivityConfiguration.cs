using CloudVault.Domain.Common;
using CloudVault.Domain.Entities;
using CloudVault.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CloudVault.Infrastructure.Persistence.Configurations;

internal sealed class FileActivityConfiguration : IEntityTypeConfiguration<FileActivity>
{
    public void Configure(EntityTypeBuilder<FileActivity> builder)
    {
        builder.ToTable("FileActivities");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.UserId).IsRequired();

        builder.Property(a => a.ActivityType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(a => a.TargetType)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(a => a.TargetId).IsRequired();

        builder.Property(a => a.TargetName)
            .HasMaxLength(DomainConstants.MaxFileNameLength)
            .IsRequired();

        builder.Property(a => a.Details)
            .HasMaxLength(DomainConstants.MaxActivityDetailsLength);

        builder.Property(a => a.IpAddress)
            .HasMaxLength(DomainConstants.MaxIpAddressLength);

        builder.Property(a => a.OccurredAtUtc).IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(a => new { a.UserId, a.OccurredAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_FileActivities_UserId_OccurredAtUtc");

        builder.HasIndex(a => new { a.TargetType, a.TargetId, a.OccurredAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_FileActivities_TargetType_TargetId_OccurredAtUtc");
    }
}

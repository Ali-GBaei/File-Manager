using CloudVault.Domain.Common;
using CloudVault.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using DomainFileShare = CloudVault.Domain.Entities.FileShare;

namespace CloudVault.Infrastructure.Persistence.Configurations;

internal sealed class FileShareConfiguration : IEntityTypeConfiguration<DomainFileShare>
{
    public void Configure(EntityTypeBuilder<DomainFileShare> builder)
    {
        builder.ToTable("FileShares", table =>
        {
            table.HasCheckConstraint("CK_FileShares_AccessCount_NonNegative", "[AccessCount] >= 0");
            table.HasCheckConstraint("CK_FileShares_MaxAccessCount_Positive", "[MaxAccessCount] IS NULL OR [MaxAccessCount] > 0");
        });

        builder.HasKey(s => s.Id);

        builder.Property(s => s.TokenHash)
            .HasMaxLength(DomainConstants.MaxTokenHashLength)
            .IsRequired();

        builder.Property(s => s.TokenPrefix)
            .HasMaxLength(DomainConstants.MaxTokenPrefixLength)
            .IsRequired();

        builder.Property(s => s.Permission)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(s => s.PasswordHash)
            .HasMaxLength(512);

        builder.Property(s => s.AccessCount).IsRequired();
        builder.Property(s => s.IsRevoked).IsRequired();
        builder.Property(s => s.CreatedAtUtc).IsRequired();
        builder.Property(s => s.UpdatedAtUtc).IsRequired();

        builder.Ignore(s => s.RequiresPassword);

        builder.HasOne(s => s.FileItem)
            .WithMany(f => f.Shares)
            .HasForeignKey(s => s.FileItemId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Matches FileItem soft-delete query filter to prevent inconsistent required-navigation queries.
        builder.HasQueryFilter(s => !s.FileItem.IsDeleted);

        builder.HasIndex(s => s.TokenHash)
            .IsUnique()
            .HasDatabaseName("IX_FileShares_TokenHash");

        builder.HasIndex(s => new { s.FileItemId, s.IsRevoked })
            .HasDatabaseName("IX_FileShares_FileItemId_IsRevoked");

        builder.HasIndex(s => new { s.OwnerId, s.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_FileShares_OwnerId_CreatedAtUtc");
    }
}

using CloudVault.Domain.Common;
using CloudVault.Domain.Entities;
using CloudVault.Domain.ValueObjects;
using CloudVault.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CloudVault.Infrastructure.Persistence.Configurations;

internal sealed class FileItemConfiguration : IEntityTypeConfiguration<FileItem>
{
    public void Configure(EntityTypeBuilder<FileItem> builder)
    {
        builder.ToTable("Files", table =>
            table.HasCheckConstraint("CK_Files_SizeBytes_NonNegative", "[SizeBytes] >= 0"));

        builder.HasKey(f => f.Id);

        builder.Property(f => f.OriginalName)
            .HasMaxLength(DomainConstants.MaxFileNameLength)
            .IsRequired();

        builder.Property(f => f.NormalizedName)
            .HasMaxLength(DomainConstants.MaxFileNameLength)
            .IsRequired();

        builder.Property(f => f.StoredName)
            .HasMaxLength(DomainConstants.MaxStoredNameLength)
            .IsRequired();

        builder.Property(f => f.Extension)
            .HasMaxLength(DomainConstants.MaxExtensionLength)
            .IsRequired();

        builder.Property(f => f.ContentType)
            .HasMaxLength(DomainConstants.MaxContentTypeLength)
            .IsRequired();

        builder.Property(f => f.Category)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(f => f.SizeBytes).IsRequired();

        builder.Property(f => f.StorageProvider)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(f => f.StorageKey)
            .HasConversion(
                key => key.Value,
                value => StorageKey.FromRelativePath(value))
            .HasMaxLength(DomainConstants.MaxStorageKeyLength)
            .IsRequired();

        builder.Property(f => f.Checksum)
            .HasMaxLength(DomainConstants.MaxChecksumLength)
            .IsRequired();

        builder.Property(f => f.OwnerId).IsRequired();
        builder.Property(f => f.IsStarred).IsRequired();
        builder.Property(f => f.IsDeleted).IsRequired();
        builder.Property(f => f.CreatedAtUtc).IsRequired();
        builder.Property(f => f.UpdatedAtUtc).IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(f => f.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.Folder)
            .WithMany(folder => folder.Files)
            .HasForeignKey(f => f.FolderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(f => f.Shares).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasQueryFilter(f => !f.IsDeleted);

        builder.HasIndex(f => f.StorageKey)
            .IsUnique()
            .HasDatabaseName("IX_Files_StorageKey");

        builder.HasIndex(f => new { f.OwnerId, f.FolderId, f.IsDeleted, f.NormalizedName })
            .HasDatabaseName("IX_Files_OwnerId_FolderId_IsDeleted_NormalizedName");

        builder.HasIndex(f => new { f.OwnerId, f.IsDeleted, f.Category })
            .HasDatabaseName("IX_Files_OwnerId_IsDeleted_Category");

        builder.HasIndex(f => new { f.OwnerId, f.IsDeleted, f.CreatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_Files_OwnerId_IsDeleted_CreatedAtUtc");

        builder.HasIndex(f => new { f.OwnerId, f.IsDeleted, f.IsStarred })
            .HasDatabaseName("IX_Files_OwnerId_IsDeleted_IsStarred");

        builder.HasIndex(f => new { f.IsDeleted, f.DeletedAtUtc })
            .HasDatabaseName("IX_Files_IsDeleted_DeletedAtUtc");

        builder.HasIndex(f => f.DeletedBatchId)
            .HasDatabaseName("IX_Files_DeletedBatchId");
    }
}

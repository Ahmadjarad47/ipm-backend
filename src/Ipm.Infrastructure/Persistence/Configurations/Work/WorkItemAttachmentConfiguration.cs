using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class WorkItemAttachmentConfiguration : IEntityTypeConfiguration<WorkItemAttachment>
{
    public void Configure(EntityTypeBuilder<WorkItemAttachment> builder)
    {
        builder.ToTable("work_item_attachments", Schemas.Work, t =>
        {
            t.HasCheckConstraint("ck_work_item_attachments_size", "size_bytes > 0");
            t.HasCheckConstraint("ck_work_item_attachments_file_name", "char_length(file_name) BETWEEN 1 AND 255");
            t.HasCheckConstraint("ck_work_item_attachments_sha256", "char_length(sha256) = 64");
        });

        builder.HasKey(a => a.Id);
        builder.Ignore(a => a.ServedContentType);
        builder.Ignore(a => a.IsInlineImage);
        builder.Ignore(a => a.IsVideo);
        builder.Ignore(a => a.IsDeleted);
        builder.Property(a => a.FileName).HasMaxLength(CommentAttachment.FileNameMaxLength);
        builder.Property(a => a.ContentType).HasMaxLength(150);
        builder.Property(a => a.Sha256).HasMaxLength(64).IsFixedLength();
        builder.Property(a => a.StorageKey).HasMaxLength(200);
        builder.Property(a => a.Description).HasMaxLength(WorkItemAttachment.DescriptionMaxLength);
        builder.HasIndex(a => a.StorageKey).IsUnique();
        builder.HasIndex(a => a.WorkItemId).HasFilter("deleted_at IS NULL");

        // No cascade: an item is never removed, only archived, and a removed file stays in the store (R9).
        builder.HasOne<WorkItem>().WithMany().HasForeignKey(a => a.WorkItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(a => a.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UploadedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Projects;

internal sealed class DocumentAttachmentConfiguration : IEntityTypeConfiguration<DocumentAttachment>
{
    public void Configure(EntityTypeBuilder<DocumentAttachment> builder)
    {
        builder.ToTable("document_attachments", Schemas.Projects, t =>
        {
            t.HasCheckConstraint("ck_document_attachments_size", "size_bytes > 0");
            t.HasCheckConstraint("ck_document_attachments_file_name", "char_length(file_name) BETWEEN 1 AND 255");
            t.HasCheckConstraint("ck_document_attachments_sha256", "char_length(sha256) = 64");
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
        builder.HasIndex(a => a.DocumentId).HasFilter("deleted_at IS NULL");

        builder.HasOne<Document>().WithMany().HasForeignKey(a => a.DocumentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Project>().WithMany().HasForeignKey(a => a.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UploadedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

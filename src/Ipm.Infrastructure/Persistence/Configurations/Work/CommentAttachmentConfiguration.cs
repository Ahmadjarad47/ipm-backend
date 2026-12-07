using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class CommentAttachmentConfiguration : IEntityTypeConfiguration<CommentAttachment>
{
    public void Configure(EntityTypeBuilder<CommentAttachment> builder)
    {
        builder.ToTable("comment_attachments", Schemas.Work, t =>
        {
            t.HasCheckConstraint("ck_comment_attachments_size", "size_bytes > 0");
            t.HasCheckConstraint("ck_comment_attachments_file_name", "char_length(file_name) BETWEEN 1 AND 255");
            t.HasCheckConstraint("ck_comment_attachments_sha256", "char_length(sha256) = 64");
        });
        builder.HasKey(a => a.Id);
        builder.Ignore(a => a.ServedContentType);
        builder.Ignore(a => a.IsInlineImage);
        builder.Property(a => a.FileName).HasMaxLength(CommentAttachment.FileNameMaxLength);
        builder.Property(a => a.ContentType).HasMaxLength(150);
        builder.Property(a => a.Sha256).HasMaxLength(64).IsFixedLength();
        builder.Property(a => a.StorageKey).HasMaxLength(200);

        builder.HasIndex(a => a.StorageKey).IsUnique();
        builder.HasIndex(a => a.CommentId);

        // No cascade: a comment is never removed, only marked (05b R15), and its files stay in the store (05d R11).
        builder.HasOne<Comment>().WithMany().HasForeignKey(a => a.CommentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(a => a.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UploadedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

using Ipm.Domain.Config;
using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Projects;

internal sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("documents", Schemas.Projects, t => t.HasCheckConstraint("ck_documents_body", $"char_length(body) <= {Document.BodyMaxLength}"));
        builder.HasKey(d => d.Id);
        builder.Ignore(d => d.IsDeleted);
        builder.Property(d => d.Title).HasMaxLength(Document.TitleMaxLength);
        builder.HasIndex(d => d.ProjectId).HasFilter("deleted_at IS NULL");
        builder.HasOne<Project>().WithMany().HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DocumentType>().WithMany().HasForeignKey(d => d.TypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(d => d.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

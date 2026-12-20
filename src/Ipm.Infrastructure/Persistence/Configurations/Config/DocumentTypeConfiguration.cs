using Ipm.Domain.Config;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Config;

internal sealed class DocumentTypeConfiguration : IEntityTypeConfiguration<DocumentType>
{
    public void Configure(EntityTypeBuilder<DocumentType> builder)
    {
        builder.ToTable("document_types", Schemas.Config, t => t.HasCheckConstraint("ck_document_types_sort_order", "sort_order >= 0"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Name).HasMaxLength(DocumentType.NameMaxLength);
        builder.Property(t => t.NormalizedName).HasMaxLength(DocumentType.NameMaxLength);
        builder.HasIndex(t => t.NormalizedName).IsUnique();
        builder.HasIndex(t => t.IsDefault).IsUnique().HasFilter("is_default");
    }
}

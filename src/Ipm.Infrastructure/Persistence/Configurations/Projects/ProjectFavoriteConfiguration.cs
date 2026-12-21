using Ipm.Domain.Identity;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Projects;

internal sealed class ProjectFavoriteConfiguration : IEntityTypeConfiguration<ProjectFavorite>
{
    public void Configure(EntityTypeBuilder<ProjectFavorite> builder)
    {
        builder.ToTable("project_favorites", Schemas.Projects);
        builder.HasKey(f => new { f.UserId, f.ProjectId }); // R10: once per user and project
        builder.HasIndex(f => f.ProjectId);
        builder.HasOne<User>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Project>().WithMany().HasForeignKey(f => f.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}

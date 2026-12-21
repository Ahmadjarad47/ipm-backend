using Ipm.Domain.Identity;
using Ipm.Domain.Organization;
using Ipm.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Projects;

internal sealed class ProjectDepartmentConfiguration : IEntityTypeConfiguration<ProjectDepartment>
{
    public void Configure(EntityTypeBuilder<ProjectDepartment> builder)
    {
        builder.ToTable("project_departments", Schemas.Projects);
        builder.HasKey(d => d.Id);
        builder.HasIndex(d => new { d.ProjectId, d.DepartmentId }).IsUnique();
        builder.HasIndex(d => d.DepartmentId);
        builder.HasOne<Department>().WithMany().HasForeignKey(d => d.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Role>().WithMany().HasForeignKey(d => d.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

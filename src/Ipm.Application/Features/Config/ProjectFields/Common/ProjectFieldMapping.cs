using Ipm.Domain.Config;

namespace Ipm.Application.Features.Config.ProjectFields.Common;

internal static class ProjectFieldMapping
{
    public static ProjectFieldResponse ToResponse(this ProjectField field) => new(
        field.Id, field.Key, field.Label, field.Type, field.IsMultiple, field.IsRequired, field.SectionId, field.SortOrder,
        field.Options, field.Hint, field.Min, field.Max, field.IsActive, field.Version, field.GrantsRoleId);

    public static ProjectFieldSectionResponse ToResponse(this ProjectFieldSection section) =>
        new(section.Id, section.Name, section.SortOrder, section.IsActive, section.Version);
}

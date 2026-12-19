using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.UpdateProjectFieldSection;

public sealed record UpdateProjectFieldSectionCommand(Guid Id, string Name, int SortOrder, bool Active, uint ExpectedVersion)
    : ICommand<ProjectFieldSectionResponse>;

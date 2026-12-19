using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Config.ProjectFields.Common;

namespace Ipm.Application.Features.Config.ProjectFields.Commands.CreateProjectFieldSection;

public sealed record CreateProjectFieldSectionCommand(string Name, int SortOrder, bool Active) : ICommand<ProjectFieldSectionResponse>;

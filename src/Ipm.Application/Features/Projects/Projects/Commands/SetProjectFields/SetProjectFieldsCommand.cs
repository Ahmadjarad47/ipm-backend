using System.Text.Json;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Projects.Projects.Common;

namespace Ipm.Application.Features.Projects.Projects.Commands.SetProjectFields;

/// <summary>Spec 14 R4: replaces every project field value of the project.</summary>
public sealed record SetProjectFieldsCommand(Guid Id, IReadOnlyDictionary<string, JsonElement>? Fields, uint ExpectedVersion) : ICommand<ProjectResponse>;

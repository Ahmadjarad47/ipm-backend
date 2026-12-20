using System.Text.Json;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.SavedViews.Common;

namespace Ipm.Application.Features.Work.SavedViews.Commands.CreateSavedView;

/// <summary>Spec 16 R9: a new view of the caller, private or public (views.publish in its scope).</summary>
public sealed record CreateSavedViewCommand(string Name, Guid? ProjectId, bool IsPublic, JsonElement State) : ICommand<SavedViewResponse>;

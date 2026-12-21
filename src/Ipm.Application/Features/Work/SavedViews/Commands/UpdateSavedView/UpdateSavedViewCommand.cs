using System.Text.Json;
using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.SavedViews.Common;

namespace Ipm.Application.Features.Work.SavedViews.Commands.UpdateSavedView;

/// <summary>Spec 16 R9 (If-Match): the owner, or (a public view) whoever may publish in its scope.</summary>
public sealed record UpdateSavedViewCommand(Guid Id, string Name, Guid? ProjectId, bool IsPublic, JsonElement State, uint ExpectedVersion) : ICommand<SavedViewResponse>;

using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.SavedViews.Commands.DeleteSavedView;

/// <summary>Spec 16 R9 (If-Match): the owner, or (a public view) whoever may publish in its scope.</summary>
public sealed record DeleteSavedViewCommand(Guid Id, uint ExpectedVersion) : ICommand;

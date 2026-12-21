using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Projects.Favorites.Commands.RemoveProjectFavorite;

/// <summary>Spec 16 R10: unstars a project the caller sees. Removing a star that is not there is still a success.</summary>
public sealed record RemoveProjectFavoriteCommand(Guid ProjectId) : ICommand;

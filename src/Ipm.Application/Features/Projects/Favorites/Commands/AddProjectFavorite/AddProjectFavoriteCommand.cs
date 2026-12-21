using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Projects.Favorites.Commands.AddProjectFavorite;

/// <summary>Spec 16 R10: stars a project the caller sees. Starring it twice is still a success.</summary>
public sealed record AddProjectFavoriteCommand(Guid ProjectId) : ICommand;

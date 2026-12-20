using Ipm.Application.Abstractions.Messaging;

namespace Ipm.Application.Features.Work.Comments.Commands.ReactToComment;

/// <summary>Spec 15 R7, R8: adds (<paramref name="Add"/>) or removes the caller's emoji on a comment. Doing it twice is a success.</summary>
public sealed record ReactToCommentCommand(Guid CommentId, string Emoji, bool Add) : ICommand;

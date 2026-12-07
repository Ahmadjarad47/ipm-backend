using Ipm.Application.Abstractions.Messaging;
using Ipm.Application.Features.Work.Comments.Common;
using Ipm.Domain.Work;

namespace Ipm.Application.Features.Work.Comments.Commands.CreateCommentWithFiles;

/// <summary>Adds a comment with one to five files in one request (05d R1 to R7). The text is optional when there are files.</summary>
public sealed record CreateCommentWithFilesCommand(CommentSubjectType SubjectType, Guid SubjectId, string? Body, IReadOnlyList<FileUpload> Files) : ICommand<CommentResponse>;

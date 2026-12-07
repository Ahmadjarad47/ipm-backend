using FluentValidation;

namespace Ipm.Application.Features.Work.Comments.Commands.CreateCommentWithFiles;

/// <summary>Only the shape of the request; the text and the files are rules of the handler (they carry their own error codes).</summary>
internal sealed class CreateCommentWithFilesCommandValidator : AbstractValidator<CreateCommentWithFilesCommand>
{
    public CreateCommentWithFilesCommandValidator()
    {
        RuleFor(c => c.SubjectType).IsInEnum();
        RuleFor(c => c.SubjectId).NotEmpty();
    }
}

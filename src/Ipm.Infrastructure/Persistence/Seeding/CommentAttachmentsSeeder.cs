using System.Security.Cryptography;
using System.Text;
using Ipm.Application.Abstractions.Storage;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ipm.Infrastructure.Persistence.Seeding;

/// <summary>
/// Spec 05d §6. Development only (<c>Seed:Demo</c>): one small text file on the first comment of the ERP demo project, so the front end shows a file and a
/// download can be tried. The file goes to the store, so a store that is not there makes this seeder log and skip; it never fails the start.
/// </summary>
public static class CommentAttachmentsSeeder
{
    private static readonly Guid CommentId = new("01970000-0000-7000-8011-000000000001");
    private static readonly Guid AttachmentId = new("01970000-0000-7000-8012-000000000001");

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (!configuration.GetValue<bool>("Seed:Demo"))
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(CommentAttachmentsSeeder));
        try
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (await db.Set<CommentAttachment>().AnyAsync(a => a.Id == AttachmentId, cancellationToken))
            {
                return;
            }

            var comment = await db.Set<Comment>().AsNoTracking().Where(c => c.Id == CommentId && c.SubjectType == CommentSubjectType.WorkItem)
                .Select(c => new { c.AuthorId, c.SubjectId, c.CreatedAt })
                .SingleOrDefaultAsync(cancellationToken);
            if (comment is null)
            {
                return;
            }

            var projectId = await db.Set<WorkItem>().Where(i => i.Id == comment.SubjectId).Select(i => i.ProjectId).SingleAsync(cancellationToken);
            var bytes = Encoding.UTF8.GetBytes("ملف تجريبي مرفق بتعليق (بيانات التطوير).\n");
            var key = CommentAttachment.StorageKeyFor(AttachmentId, comment.CreatedAt);

            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            using var content = new MemoryStream(bytes);
            var put = await storage.PutAsync(key, content, CommentAttachment.ContentTypeOf("txt"), cancellationToken);
            if (put.IsFailure)
            {
                logger.LogWarning("The demo comment file was not seeded: {Code}. Start the file store and seed again.", put.Error.Code);
                return;
            }

            db.Add(CommentAttachment.Create(
                AttachmentId, CommentId, projectId, 0, "ملاحظات-الاجتماع.txt", bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)), key, comment.AuthorId));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The demo comment file was not seeded.");
        }
    }
}

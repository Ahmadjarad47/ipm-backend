using Ipm.Domain.Identity;
using Ipm.Domain.Work;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ipm.Infrastructure.Persistence.Configurations.Work;

internal sealed class CommentReactionConfiguration : IEntityTypeConfiguration<CommentReaction>
{
    public void Configure(EntityTypeBuilder<CommentReaction> builder)
    {
        var allowed = string.Join(", ", CommentReaction.Allowed.Select(e => $"'{e}'"));
        builder.ToTable("comment_reactions", Schemas.Work, t => t.HasCheckConstraint("ck_comment_reactions_emoji", $"emoji IN ({allowed})"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Emoji).HasMaxLength(32);
        builder.HasIndex(r => new { r.CommentId, r.UserId, r.Emoji }).IsUnique();
        builder.HasOne<Comment>().WithMany().HasForeignKey(r => r.CommentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

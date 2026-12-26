using LabDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabDesk.Infrastructure.Persistence.Configurations;

public sealed class TicketCommentConfiguration : IEntityTypeConfiguration<TicketComment>
{
    public void Configure(EntityTypeBuilder<TicketComment> builder)
    {
        builder.HasKey(comment => comment.Id);
        builder.Property(comment => comment.Id).ValueGeneratedNever();
        builder.Property(comment => comment.TicketId).IsRequired();
        builder.Property(comment => comment.AuthorId).IsRequired();
        builder.Property(comment => comment.Content).IsRequired().HasMaxLength(TicketComment.MaxContentLength);
        builder.Property(comment => comment.CreatedAt).IsRequired();

        builder.HasOne<Ticket>()
            .WithMany()
            .HasForeignKey(comment => comment.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(comment => new { comment.TicketId, comment.CreatedAt });
    }
}

using LabDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabDesk.Infrastructure.Persistence.Configurations;

public sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("tickets");
        builder.HasKey(ticket => ticket.Id);
        builder.Property(ticket => ticket.Id).ValueGeneratedNever();
        builder.Property(ticket => ticket.Code).IsRequired().HasMaxLength(30);
        builder.Property(ticket => ticket.MachineId).IsRequired();
        builder.Property(ticket => ticket.ReporterId).IsRequired();
        builder.Property(ticket => ticket.AssigneeId);
        builder.Property(ticket => ticket.Category).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(ticket => ticket.Priority).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(ticket => ticket.Title).IsRequired().HasMaxLength(150);
        builder.Property(ticket => ticket.Description).IsRequired().HasColumnType("text");
        builder.Property(ticket => ticket.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(ticket => ticket.CreatedAtUtc).IsRequired();
        builder.Property(ticket => ticket.DueAtUtc).IsRequired();
        builder.Property(ticket => ticket.ResolvedAtUtc);
        builder.Property(ticket => ticket.IsOverdue).IsRequired();
        builder.Property(ticket => ticket.OverdueAtUtc);
        builder.Property(ticket => ticket.ReopenCount).IsRequired();
        builder.Ignore(ticket => ticket.IsOpen);

        builder.HasOne<Machine>()
            .WithMany()
            .HasForeignKey(ticket => ticket.MachineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(ticket => ticket.History)
            .WithOne()
            .HasForeignKey(history => history.TicketId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(ticket => ticket.History)
            .HasField("_history")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(ticket => ticket.Code).IsUnique();
        builder.HasIndex(ticket => ticket.Status);
        builder.HasIndex(ticket => new { ticket.Status, ticket.DueAtUtc });
        builder.HasIndex(ticket => new { ticket.MachineId, ticket.Category })
            .IsUnique()
            .HasFilter("\"Status\" IN ('New', 'Assigned', 'InProgress')");
        builder.HasIndex(ticket => ticket.ReporterId);
        builder.HasIndex(ticket => ticket.AssigneeId);
        builder.HasIndex(ticket => ticket.MachineId);
    }
}

using LabDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabDesk.Infrastructure.Persistence.Configurations;

public sealed class MachineConfiguration : IEntityTypeConfiguration<Machine>
{
    public void Configure(EntityTypeBuilder<Machine> builder)
    {
        builder.ToTable("machines");
        builder.HasKey(machine => machine.Id);
        builder.Property(machine => machine.Id).ValueGeneratedNever();
        builder.Property(machine => machine.Code).IsRequired().HasMaxLength(30);
        builder.Property(machine => machine.LabId).IsRequired();
        builder.Property(machine => machine.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(machine => machine.QrVersion).IsRequired();

        builder.HasOne<Lab>()
            .WithMany()
            .HasForeignKey(machine => machine.LabId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(machine => machine.Code).IsUnique();
        builder.HasIndex(machine => machine.LabId);
    }
}

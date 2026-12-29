using LabDesk.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LabDesk.Infrastructure.Persistence.Configurations;

public sealed class LabConfiguration : IEntityTypeConfiguration<Lab>
{
    public void Configure(EntityTypeBuilder<Lab> builder)
    {
        builder.ToTable("labs");
        builder.HasKey(lab => lab.Id);
        builder.Property(lab => lab.Id).ValueGeneratedNever();
        builder.Property(lab => lab.Name).IsRequired().HasMaxLength(100);
        builder.Property(lab => lab.Location).IsRequired().HasMaxLength(200);
        builder.HasIndex(lab => lab.Name).IsUnique();
    }
}

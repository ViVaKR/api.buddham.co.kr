using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Pitaka;

public class EditionConfiguration : IEntityTypeConfiguration<Edition>, IPitakaConfiguration
{
    public void Configure(EntityTypeBuilder<Edition> builder)
    {
        builder.ToTable("editions", SchemaTypes.Pitaka);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Language).IsRequired().HasMaxLength(35);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(500);
        builder.Property(x => x.Contributor).HasMaxLength(300);
        builder.Property(x => x.Source).HasColumnType(PgTypes.Text);
        builder.Property(x => x.License).HasMaxLength(300);

        builder.HasOne(x => x.Scripture).WithMany(x => x.Editions)
            .HasForeignKey(x => x.ScriptureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.BaseEdition).WithMany()
            .HasForeignKey(x => x.BaseEditionId).OnDelete(DeleteBehavior.Restrict);
    }
}

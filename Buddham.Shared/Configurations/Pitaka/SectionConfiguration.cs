using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Pitaka;

public class SectionConfiguration : IEntityTypeConfiguration<Section>, IPitakaConfiguration
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.ToTable("sections", SchemaTypes.Pitaka);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Title).IsRequired().HasMaxLength(500);

        builder.HasOne(x => x.Scripture).WithMany(x => x.Sections)
            .HasForeignKey(x => x.ScriptureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Parent).WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ScriptureId, x.ParentId, x.SortOrder });
    }
}

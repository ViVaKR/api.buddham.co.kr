using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Pitaka;

public class SegmentConfiguration : IEntityTypeConfiguration<Segment>, IPitakaConfiguration
{
    public void Configure(EntityTypeBuilder<Segment> builder)
    {
        builder.ToTable("segments", SchemaTypes.Pitaka);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();

        builder.HasOne(x => x.Scripture).WithMany(x => x.Segments)
            .HasForeignKey(x => x.ScriptureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Section).WithMany()
            .HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ScriptureId, x.SortOrder, x.Id });
    }
}
